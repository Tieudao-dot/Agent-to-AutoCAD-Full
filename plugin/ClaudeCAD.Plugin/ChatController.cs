using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Autodesk.AutoCAD.ApplicationServices;
using ClaudeCAD.Plugin.Core;
using ClaudeCAD.Plugin.Drawing;
using ClaudeCAD.Plugin.Ipc;
using ClaudeCAD.Plugin.Sidecar;
using ClaudeCAD.Plugin.UI;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
using static ClaudeCAD.Plugin.Core.L;


namespace ClaudeCAD.Plugin
{
    /// <summary>
    /// Wires the palette, the IPC server, the sidecar supervisor, the tool
    /// dispatcher and the per-turn undo group together, plus the palette features:
    /// per-drawing history, attachments, context, activity log, result zoom,
    /// undo / edit / retry, confirmation cards, usage, notifications and theme.
    /// One instance per AutoCAD session.
    /// </summary>
    public sealed partial class ChatController : ITurnHost, IDisposable
    {
        private static readonly TimeSpan CancelGrace = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan NotifyAfter = TimeSpan.FromSeconds(8);

        private readonly ChatPalette _palette = new ChatPalette();
        private readonly IpcServer _ipc;
        private readonly SidecarManager _sidecar;
        private readonly ToolDispatcher _dispatcher;
        private readonly object _gate = new object();
        private readonly ChatStore _store = new ChatStore(ChatStore.DefaultDirectory);
        /// <summary>Nâng cấp đợt H9: no settings file yet (first start after installing): the installer's language is used.</summary>
        private readonly bool _firstRun = !File.Exists(PaletteSettings.DefaultPath);
        private readonly PaletteSettings _settings = PaletteSettings.Load();
        private readonly HashSet<Document> _watchedDocs = new HashSet<Document>();
        private SkillStore _skillStore;
        private FileSystemWatcher _skillWatcher;
        private System.Threading.Timer _skillDebounce;

        private bool _started;
        private volatile bool _busy;
        private int _turnSeq;
        private Document _turnDoc;
        private string _turnInvalidReason;
        private DateTime _turnStarted;

        // per-drawing transcript (feature 17)
        private ChatTranscript _transcript;
        private Document _transcriptDoc;
        private bool _pendingSwitch;

        // current turn
        private ChatEntry _assistant;
        private StringBuilder _assistantText = new StringBuilder();
        private bool _textBreak;
        private readonly HashSet<string> _turnHandles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, object> _lastPayload;   // retry (feature 13)
        private ChatEntry _lastUserEntry;
        private string _lastError;

        // drawing interaction
        private PickedSelection _selection;                 // feature 1
        private bool _undoAvailable;                        // feature 5
        private bool _editing;                              // feature 20
        private ComposedMessage _afterUndo;
        private bool _foreignChangeDuringTurn;              // user ran commands while Claude worked
        private int _chatGen;                               // bumped by NewChat / drawing switch
        private (string id, bool yes)? _pendingConfirm;     // feature 11

        // v0.6: macros, change summary, suggestions, plans
        private readonly MacroRecorder _recorder = new MacroRecorder();
        private readonly ChangeTracker _changes = new ChangeTracker();
        private readonly System.Runtime.CompilerServices.ConditionalWeakTable<ChatEntry, List<MacroCall>> _turnMacros =
            new System.Runtime.CompilerServices.ConditionalWeakTable<ChatEntry, List<MacroCall>>();
        private MacroStore _macroStore;
        private Autodesk.AutoCAD.DatabaseServices.Database _turnDb;
        private bool _macroRunning;
        // F1: the work mode the last message was sent with (the running turn keeps it when the user switches)
        private string _turnWorkMode;
        private volatile bool _macroCancel;
        private readonly List<string> _turnSuggestions = new List<string>();
        private (string id, string kind)? _pendingPlan;

        // v0.9.2: usage limit + toasts
        private string _rateStatus = "";
        private double _rateUtil = -1;
        private string _rateKind = "";
        private DateTime? _rateResetsAt;
        private string _rateWarnedKey;
        private int _limitCardTurn = -1;
        private System.Threading.Timer _autoRetryTimer;
        private bool _autoRetryOn;
        private bool _wasDisconnected;

        // v0.7: manual edits, snapshot, version history
        private DrawingHistory History => DrawingHistory.Instance;
        private Document _turnStartDoc;
        private string _turnLabel = "";
        private bool _versionChecked;
        private readonly Dictionary<Document, (Document original, VersionInfo info)> _versionDocs = new Dictionary<Document, (Document, VersionInfo)>();
        private (Document original, VersionInfo info)? _openingVersion;

        // usage (feature 14)
        private string _usageText = "";

        public UndoScope Undo { get; } = new UndoScope();
        private string _readyInfo = "";

        /// <summary>CLAUDECHATSELFTEST: state of the palette, the assistant process and the paths.</summary>
        public List<(string name, bool ok, string detail)> Diagnostics()
        {
            var list = new List<(string, bool, string)>
            {
                (Tr("Kích hoạt (key + trạng thái thiết bị)"), Activation.IsAllowed, Activation.StatusText),
                (Tr("Khung chat đã mở trong phiên này"), _started, _started ? Tr("có") : Tr("chưa (gõ CLAUDECHAT để khởi động trợ lý)")),
                (Tr("Tiến trình trợ lý (Node)"), _sidecar.State == SidecarState.Running, _sidecar.State.ToString()),
                (Tr("Kết nối plugin ↔ trợ lý (named pipe)"), _ipc.IsConnected, _ipc.IsConnected ? _ipc.PipeName : Tr("chưa kết nối")),
                (Tr("Phiên Claude (model · đăng nhập)"), _readyInfo.Contains("·"), string.IsNullOrEmpty(_readyInfo) ? Tr("chưa có — gửi một tin nhắn thử") : _readyInfo),
                ("node.exe", PluginPaths.NodeExecutable != null, PluginPaths.NodeExecutable ?? Tr("không tìm thấy Node.js 18+")),
                (Tr("Thư mục trợ lý (agent)"), PluginPaths.AgentEntry != null, PluginPaths.AgentEntry ?? Tr("không thấy agent\\dist\\index.js")),
                (Tr("Thư mục skill"), _skillStore != null || PluginPaths.SkillsDirectory != null, _skillStore?.Root ?? PluginPaths.SkillsDirectory ?? Tr("không thấy")),
            };
            return list;
        }
        public ToolDispatcher Dispatcher => _dispatcher;
        public bool Busy => _busy;

        public ChatController()
        {
            // nâng cấp đợt H9: the language comes first, every text below is shown in it
            // Test & sửa H9: also a settings file of an older version (no "language" yet): an upgrade takes the installer's choice;
            // a language picked in ⚙ is kept by every later install
            if (_firstRun || !_settings.LanguageSaved) _settings.Language = InstallerLanguage();
            L.Lang = _settings.Language;
            _ipc = new IpcServer(IpcServer.DefaultPipeName());
            _sidecar = new SidecarManager(_ipc.PipeName);
            _dispatcher = new ToolDispatcher(this);
            DrawingService.RegisterAll(_dispatcher, this);

            _ipc.MessageReceived += OnMessage;
            _ipc.Connected += OnConnected;
            _ipc.Disconnected += OnDisconnected;
            _sidecar.StateChanged += OnSidecarState;

            var ui = _palette.Control;
            ui.SendRequested += m => Guard("send", () => SendComposed(m));
            ui.StopRequested += () => Guard("stop", Cancel);
            ui.QueueCancelRequested += () => Guard("queue", ReturnQueuedToInput);
            ui.NewChatRequested += () => Guard("new chat", NewChat);
            ui.PickSelectionRequested += () => Guard("pick", () => MainThread.Post(() => Interaction.Start(Interaction.PickCommand)));
            ui.PickPointRequested += () => Guard("point", () => MainThread.Post(() => Interaction.Start(Interaction.PointCommand)));
            ui.ZoomRequested += h => Guard("zoom", () => Zoom(h));
            ui.UndoTurnRequested += () => Guard("undo", UndoTurn);
            ui.EditLastRequested += () => Guard("edit", EditLast);
            ui.RetryRequested += () => Guard("retry", Retry);
            ui.ConfirmAnswered += (id, yes) => Guard("confirm", () => AnswerConfirm(id, yes));
            ui.ExportRequested += () => Guard("export", () => MainThread.Post(Export));
            ui.SettingsChanged += s => Guard("settings", () => OnSettingsChanged(s));
            ui.WorkModeChanged += m => Guard("work mode", () => OnWorkModeChanged(m));
            ui.AddSkillRequested += () => Guard("add skill", () => MainThread.Post(AddSkill));
            ui.SkillToggled += (n, on) => Guard("toggle skill", () => ToggleSkill(n, on));
            ui.SkillEditRequested += n => Guard("edit skill", () => EditSkill(n));
            ui.CaptureScreenRequested += () => Guard("capture", () => MainThread.Post(CaptureScreen));
            ui.ReadOnlyToggled += on => Guard("read-only", () => SetReadOnly(on));
            ui.NotesRequested += () => Guard("notes", OpenNotes);
            ui.NotesSaved += (f, d) => Guard("notes", () => SaveNotes(f, d));
            ui.MacroSaveRequested += (e, n) => Guard("save macro", () => MainThread.Post(() => SaveMacro(e, n)));
            ui.MacroRunRequested += (n, at) => Guard("run macro", () => MainThread.Post(() => RunMacro(n, at)));
            ui.MacroDeleteRequested += n => Guard("delete macro", () => MainThread.Post(() => DeleteMacro(n)));
            ui.OpenMacrosFolderRequested += () => Guard("macros folder", OpenMacrosFolder);
            ui.TemplateSaveRequested += (t, x) => Guard("save template", () => SaveTemplate(t, x));
            ui.SkillDraftOpenRequested += f => Guard("open draft", () => OpenFile(f));
            ui.SkillDraftAddRequested += f => Guard("add draft", () => MainThread.Post(() => ImportSkillFiles(new[] { f })));
            ui.PlanAnswered += (id, kind) => Guard("plan", () => AnswerPlan(id, kind));
            // nâng cấp đợt I1: the review card of company numbers (company_numbers propose / import); saved only by "Lưu"
            ui.NumberReviewAnswered += (id, decisions, use) => Guard("number review", () => MainThread.Post(() => AnswerNumberReview(id, decisions, use)));
            ui.CompanyStandardsSource = () => (CompanyStandardLogic.List(Drawing.DrawingService.CompanyRoot).Select(x => x.Name).ToList(), CompanyNumbers.Active?.Name);
            ui.CompanyStandardChosen += n => Guard("company standard", () => MainThread.Post(() => ChooseCompanyStandard(n)));
            CompanyNumbers.ReviewRequested -= ShowNumberReview;
            CompanyNumbers.ReviewRequested += ShowNumberReview;
            CompanyNumbers.ChosenByChat -= NoteChosenByChat; // Sửa KTI phần I1 (KTI-27)
            CompanyNumbers.ChosenByChat += NoteChosenByChat;
            ui.MentionSource = () => Interaction.DrawingNames(AcApp.DocumentManager.MdiActiveDocument);
            ui.LayerSource = () => Interaction.LayerRows(AcApp.DocumentManager.MdiActiveDocument);
            ui.VersionOpenRequested += id => Guard("open version", () => MainThread.Post(() => OpenVersion(id)));
            ui.VersionCloseRequested += () => Guard("close version", () => MainThread.Post(CloseVersions));
            ui.OpenVersionsFolderRequested += () => Guard("versions folder", OpenVersionsFolder);
            ui.LoginRequested += () => Guard("login", Login);
            ui.SelfTestRequested += () => Guard("self-test", () => MainThread.Post(() => AcApp.DocumentManager.MdiActiveDocument?.SendStringToExecute("_CLAUDECHATSELFTEST ", true, false, false)));
            ui.WelcomeRequested += () => Guard("welcome", ShowWelcome);
            ui.SettingsOpened += () => Guard("account status", RefreshAccountStatus);
            ui.SwitchAccountRequested += () => Guard("switch account", SwitchAccount);
            ui.LogoutRequested += () => Guard("logout", Logout);
            ui.ApiKeySaveRequested += k => Guard("api key", () => SaveApiKey(k));
            ui.ApiKeyClearRequested += () => Guard("api key", ClearApiKey);
            ui.ReportRequested += () => Guard("report", ReportBug);
            ui.LimitAutoRetryToggled += on => Guard("auto retry", () => SetAutoRetry(on));
            ui.ActivationRequestRequested += () => Guard("activation request", RequestActivation);
            ui.ActivationKeySubmitted += k => Guard("activation", () => SubmitActivation(k));
            ui.ActivationCheckRequested += () => Guard("activation check", () => CheckDeviceStatus(manual: true));
            ui.OfflineCodeSubmitted += k => Guard("offline code", () => SubmitOfflineCode(k));
            ui.ApiKeyMask = () => ApiKeyStore.HasKey ? ApiKeyStore.Mask(ApiKeyStore.Load()) : null;

            Interaction.SelectionPicked += OnSelectionPicked;
            Interaction.ImpliedSelectionChanged += OnImpliedSelection;
            Interaction.PointsPicked += OnPointsPicked;

            var dm = AcApp.DocumentManager;
            dm.DocumentToBeDestroyed += OnDocumentToBeDestroyed;
            dm.DocumentActivated += OnDocumentActivated;
            dm.DocumentCreated += OnDocumentCreated;
            DrawingHistory.Instance.ObjectChanged += OnDbChanged; // one subscription to the database events for the whole plugin
            AcApp.SystemVariableChanged += OnSystemVariableChanged;
            // AutoCAD's own theme notification; COLORTHEME above still covers the versions without it.
            AcadTheme.Subscribe(() => Quiet("acad theme", OnAcadThemeChanged));
        }

        private void OnAcadThemeChanged()
        {
            if (_disposed) return;
            Ui.Dispatcher.BeginInvoke((Action)(() => Quiet("acad theme", ApplyTheme)));
        }

        private ChatControl Ui => _palette.Control;

        // ================================================================= palette lifecycle

        /// <summary>CLAUDECHAT: show the palette, start IPC + sidecar the first time.</summary>
        public void ShowPalette()
        {
            _palette.Show();
            if (!_started)
            {
                _started = true;
                Ui.ApplySettings(_settings);
                ApplyTheme();
                Ui.SetTemplates(QuickTemplates.LoadAll(PluginPaths.TemplatesFile, QuickTemplates.UserFile));
                var skillNote = SyncShippedSkills(); // nâng cấp đợt H1: the new version's skills, the user's own kept
                InitSkills();
                _macroStore = new MacroStore(MacrosRoot);
                Ui.SetMacros(_macroStore.List());
                foreach (Document d in AcApp.DocumentManager) WatchDoc(d);
                LoadTranscriptFor(AcApp.DocumentManager.MdiActiveDocument);
                // Test & sửa H1: said after the drawing's chat is shown (loading it clears the chat, the note was never seen)
                if (skillNote != null) Ui.AddNote(skillNote);
                _ipc.Start();
                UpdateService.CheckInBackground(msg => { Ui.AddNote(msg); Ui.ShowToast(msg, ChatControl.ToastKind.Info, 10); }); // phase 3: daily update check
            }
            // no Node / Claude Code process on a machine without a licence (or one the owner locked): it would run for nothing
            if (!Activation.IsActivated) ShowActivationCard();
            else if (Activation.DeviceAllowed) _sidecar.EnsureStarted();
            else ShowLockedCard();
            ShowPlan();
            // the owner's Active/Disabled decision: checked now and every ~6 hours — also on a machine still waiting
            // for approval, so a machine the owner set Active unlocks by itself at the next AutoCAD start
            StartDeviceWatch();
        }

        /// <summary>CLAUDECHATUPDATE: check now and stage the update if there is one.</summary>
        public void RunUpdate()
        {
            _palette.Show();
            Ui.AddNote(Tr("Đang kiểm tra cập nhật..."));
            UpdateService.DownloadAndStageAsync().ContinueWith(t =>
            {
                if (t.Exception != null)
                {
                    Logger.Error("update failed", t.Exception.GetBaseException());
                    Ui.AddNote(Tr("Cập nhật thất bại: ") + t.Exception.GetBaseException().Message, true);
                }
                else Ui.AddNote(t.Result);
            });
        }

        /// <summary>CC / Ctrl+Shift+Space: show the palette and put the caret in the input box.</summary>
        public void FocusInput()
        {
            ShowPalette();
            _palette.FocusInput();
        }

        public void RestartSidecar()
        {
            ShowPalette();
            RestartSidecarQuietly();
        }

        private void WatchDoc(Document d)
        {
            if (d == null || !_watchedDocs.Add(d)) return;
            Interaction.Watch(d);
            d.CommandEnded += OnCommandEnded;
            d.CommandCancelled += OnCommandEnded;
            d.CommandFailed += OnCommandEnded;
            DrawingHistory.Instance.Watch(d); // database events come from DrawingHistory.ObjectChanged
        }

        /// <summary>Any drawing change outside a chat turn (Properties palette, grips...) makes "Hoàn tác lượt này" unsafe.</summary>
        private void OnDbChanged(Autodesk.AutoCAD.DatabaseServices.Database db, Autodesk.AutoCAD.DatabaseServices.DBObject obj, string kind, bool erased) =>
            Quiet("database event", () => OnDbChangedCore(db, obj, kind, erased));

        private void OnDbChangedCore(Autodesk.AutoCAD.DatabaseServices.Database db, Autodesk.AutoCAD.DatabaseServices.DBObject obj, string kind, bool erased)
        {
            if (_busy)
            {
                // "Thêm · Sửa · Xóa" card of the turn: entities of the turn's drawing only
                if (!(obj is Autodesk.AutoCAD.DatabaseServices.Entity) || !ReferenceEquals(db, _turnDb)) return;
                string h;
                try { h = obj.Handle.ToString(); } catch { return; }
                if (kind == "added") _changes.Appended(h);
                else if (kind == "modified") _changes.Modified(h);
                else _changes.Erased(h, erased);
                return;
            }
            if (!_undoAvailable) return;
            _undoAvailable = false;
            Ui.SetUndoAvailable(false);
        }

        // ================================================================= settings / theme (9, 14, 19)

        private void OnSettingsChanged(PaletteSettings s)
        {
            string oldModel = _settings.Model, oldEffort = _settings.Effort, oldTheme = _settings.Theme, oldLang = L.Normalize(_settings.Language);
            bool oldDefer = _settings.DeferTools;
            _settings.Scale = s.Scale;
            _settings.Model = s.Model;
            _settings.Effort = s.Effort;
            _settings.Theme = s.Theme;
            _settings.Language = L.Normalize(s.Language);
            _settings.Notify = s.Notify;
            _settings.FontSize = s.FontSize;
            _settings.VisualCheck = s.VisualCheck;
            _settings.DeferTools = s.DeferTools;
            _settings.PlanFirst = s.PlanFirst;
            _settings.ParamPlan = s.ParamPlan;
            _settings.Suggestions = s.Suggestions;
            _settings.Hotkey = s.Hotkey;
            PluginApp.HotkeyEnabled = s.Hotkey;
            _settings.Versions = s.Versions;
            _settings.SnapshotNextToDrawing = s.SnapshotNextToDrawing;
            History.NextToDrawing = s.SnapshotNextToDrawing;
            _settings.Save();
            if (oldModel != s.Model || oldEffort != s.Effort) SendOptions();
            if (oldTheme != s.Theme) ApplyTheme();
            // nâng cấp đợt F5 / bản chốt đợt F: "Nạp gọn lệnh" applies to a chat with no message yet (Claude waits ready with
            // it); a chat that had a message keeps its own way until "Chat mới" (ChatDeferLogic)
            if (oldDefer != s.DeferTools && !_busy) SchedulePrewarm();
            if (oldLang != _settings.Language) OnLanguageChanged(oldLang, _settings.Language);
        }

        /// <summary>
        /// Nâng cấp đợt H9: the palette shows the new language at once (fixed texts swapped, the chat drawn again, the plan
        /// badge and the connection line written again); Claude answers in it from the next message (the language is part
        /// of every message, a waiting prewarmed process is started again with the new instruction).
        /// </summary>
        private void OnLanguageChanged(string from, string to)
        {
            L.Lang = to;
            Ui.Relabel(from, to);
            if (_transcript != null) Ui.LoadTranscript(_transcript, false);
            ShowPlan();
            Ui.SetConnection(_ipc.IsConnected ? (string.IsNullOrEmpty(_readyInfo) ? Tr("Đã kết nối") : Tr("Đã kết nối · ") + Tr(_readyInfo)) : Tr("Mất kết nối với trợ lý..."), _ipc.IsConnected);
            if (!_busy) SchedulePrewarm();
        }

        /// <summary>
        /// Nâng cấp đợt H9: the language picked in the installer (Contents\language.txt: "vi" / "en"); Vietnamese when there
        /// is none (an older installer, a dev layout).
        /// </summary>
        internal static string InstallerLanguage()
        {
            try
            {
                var dir = PluginPaths.ContentsDirectory;
                var file = dir == null ? null : Path.Combine(dir, "language.txt");
                if (file != null && File.Exists(file)) return L.Normalize(File.ReadAllText(file).Trim());
            }
            catch (Exception ex)
            {
                Logger.Warn("installer language not read: " + ex.Message);
            }
            return L.Vi;
        }

        /// <summary>F1: the user picked "Cả hai" / "2D" / "3D" (Full machines): kept in the settings, used from the next message.</summary>
        private void OnWorkModeChanged(string mode)
        {
            var m = WorkModeLogic.Normalize(mode);
            if (!WorkModeLogic.ShowsSwitch(Activation.Plan)) { ShowPlan(); return; } // a stale switch on a 2D / 3D machine: hide it
            if (m == WorkModeLogic.Normalize(_settings.WorkMode)) return;
            _settings.WorkMode = m;
            _settings.Save();
            Logger.Info("work mode: " + m);
            ShowPlan();
            Ui.AddNote(WorkModeLogic.ChangedNote(m, _busy));
            if (!_busy) SchedulePrewarm(); // F4: the next message finds Claude ready with the new mode
        }

        private void SendOptions()
        {
            // "default" = back to the sidecar's model / the model's default effort
            _ipc.Send(new Dictionary<string, object>
            {
                ["type"] = "set_options",
                ["model"] = string.IsNullOrEmpty(_settings.Model) ? "default" : _settings.Model,
                ["effort"] = string.IsNullOrEmpty(_settings.Effort) ? "default" : _settings.Effort,
            });
        }

        private void ApplyTheme()
        {
            // Colors and font come from AutoCAD's own palette theme; COLORTHEME (and our built-in set)
            // are the fallback when that API is not reachable.
            var acad = AcadTheme.Read();
            bool dark = _settings.Theme == "dark"
                || (_settings.Theme != "light" && (acad?.IsDark ?? Theme.AutoCadIsDark()));
            // AutoCAD's colors only fit the theme they came from; its font fits either way.
            var paint = acad == null || acad.IsDark == null || acad.IsDark == dark ? acad : acad.FontOnly();
            Ui.SetDark(dark, paint);
            StatusTray.OnThemeChanged();
        }

        private void OnSystemVariableChanged(object sender, Autodesk.AutoCAD.ApplicationServices.SystemVariableChangedEventArgs e) =>
            Quiet("system variable", () => OnSystemVariableChangedCore(sender, e));

        private void OnSystemVariableChangedCore(object sender, Autodesk.AutoCAD.ApplicationServices.SystemVariableChangedEventArgs e)
        {
            if (e.Name.Equals("COLORTHEME", StringComparison.OrdinalIgnoreCase) && _settings.Theme == "auto") ApplyTheme();
        }

        // ================================================================= skills (+ Add skill)

        /// <summary>Skill folder of the plugin (Contents\skills in the bundle, repo\skills in dev).</summary>
        private string SkillsRoot => PluginPaths.SkillsDirectory ?? Path.Combine(PluginPaths.DllDirectory, "skills");

        /// <summary>
        /// Nâng cấp đợt H1: on an upgraded machine, skills the user never changed get the new version; for the changed ones the new
        /// version is put next to them and the chat names them once (Core/SkillSync.cs).
        /// </summary>
        private string SyncShippedSkills()
        {
            try
            {
                var parent = Path.GetDirectoryName(SkillsRoot.TrimEnd('\\', '/'));
                if (string.IsNullOrEmpty(parent)) return null;
                var r = SkillSync.Sync(Path.Combine(parent, SkillSync.StagedFolder), SkillsRoot, SkillSync.KnownShipped);
                if (r.Added.Count + r.Replaced.Count + r.KeptWithNew.Count > 0)
                    Logger.Info($"skills: {r.Added.Count} added, {r.Replaced.Count} updated, {r.KeptWithNew.Count} kept (user's) with the new one next to them");
                return SkillSync.NoticeText(r.Notice); // shown by the caller once the chat is loaded
            }
            catch (Exception ex) { Logger.Warn("skills: sync failed: " + ex.Message); return null; }
        }

        private void InitSkills()
        {
            _skillStore = new SkillStore(SkillsRoot);
            RefreshSkills();
            try
            {
                Directory.CreateDirectory(_skillStore.Root);
                // edits made with "Sửa" (or in Explorer) are picked up automatically
                _skillWatcher = new FileSystemWatcher(_skillStore.Root, "*.md") { IncludeSubdirectories = true, NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.DirectoryName };
                FileSystemEventHandler h = (s, e) => ScheduleSkillReload();
                _skillWatcher.Changed += h;
                _skillWatcher.Created += h;
                _skillWatcher.Deleted += h;
                _skillWatcher.Renamed += (s, e) => ScheduleSkillReload();
                _skillWatcher.EnableRaisingEvents = true;
            }
            catch (Exception ex)
            {
                Logger.Warn("skills watcher unavailable: " + ex.Message);
            }
        }

        private readonly object _skillDebounceLock = new object();

        /// <summary>
        /// File watcher events come on several threads at once: one timer, pushed back 1.5 s by every event,
        /// so one save = one reload (two unlocked timers both fired before: two toasts, two restarts).
        /// </summary>
        private bool _disposed;

        private void ScheduleSkillReload()
        {
            lock (_skillDebounceLock)
            {
                if (_disposed) return; // a watcher event still in flight while AutoCAD closes
                if (_skillDebounce == null)
                    _skillDebounce = new System.Threading.Timer(_ => Ui.Enqueue(() =>
                    {
                        RefreshSkills();
                        ReloadSkillsInAgent();
                        Ui.ShowToast(Tr("Skill đã thay đổi — Claude dùng bản mới từ tin nhắn tiếp theo."), ChatControl.ToastKind.Info);
                    }), null, System.Threading.Timeout.Infinite, System.Threading.Timeout.Infinite);
                try { _skillDebounce.Change(1500, System.Threading.Timeout.Infinite); }
                catch (ObjectDisposedException) { }
            }
        }

        private List<SkillInfo> _library = new List<SkillInfo>();

        /// <summary>Re-reads the library (skill folder) and shows it with the skills of the current chat.</summary>
        private List<SkillInfo> RefreshSkills()
        {
            _library = _skillStore?.Scan() ?? new List<SkillInfo>();
            Ui.SetSkills(_library, ChatSkills());
            return _library;
        }

        /// <summary>
        /// Skills of the current chat: its own list ("−" / "+"), else those of the most recent chat (first time:
        /// the skills the user had added and enabled before; never the shipped samples). Missing skills are dropped.
        /// </summary>
        private List<string> ChatSkills() => SkillSelection.ForChat(_transcript?.Skills, _settings.LastSkills, _library);

        /// <summary>
        /// The chat's choice as the user made it, before dropping skills that are missing or broken right now
        /// (a SKILL.md being edited must not fall out of the chat for good). Stored on send / − / + / import only,
        /// so a drawing without a chat of its own keeps following the most recent chat until it is used.
        /// </summary>
        private List<string> ChatSkillChoice() => SkillSelection.Choice(_transcript?.Skills, _settings.LastSkills, _library);

        /// <summary>The chat's skill list changed (or a message was sent): it is the "most recent chat" for new chats.</summary>
        private void RememberChatSkills(List<string> list)
        {
            if (_transcript != null) _transcript.Skills = list.ToList();
            if (_settings.LastSkills == null || !_settings.LastSkills.SequenceEqual(list))
            {
                _settings.LastSkills = list.ToList();
                _settings.Save();
            }
        }

        private void ReloadSkillsInAgent() => _ipc.Send(new Dictionary<string, object> { ["type"] = "reload_skills" });

        /// <summary>"+ Add skill": pick .md files (default: the plugin's skill folder), copy, register, report.</summary>
        private void AddSkill()
        {
            if (_skillStore == null) InitSkills();
            if (!_skillStore.IsWritable())
            {
                Ui.AddErrorCard(Tr("Không ghi được vào thư mục skill của plugin ({0}). Nếu cậu cài cho mọi người dùng (ProgramData), hãy cài lại cho riêng tài khoản của cậu bằng Setup.exe.", _skillStore.Root), false);
                return;
            }
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = Tr("Chọn file skill (.md)"),
                Filter = "Skill Markdown (*.md)|*.md",
                Multiselect = true,
                InitialDirectory = _skillStore.Root,
            };
            if (dlg.ShowDialog() != true) return;
            ImportSkillFiles(dlg.FileNames);
        }

        /// <summary>Imports skill files (+ Add skill, or a draft Claude wrote): conflict prompt, status notes, reload.</summary>
        private void ImportSkillFiles(IEnumerable<string> files)
        {
            if (_skillStore == null) InitSkills();
            if (!_skillStore.IsWritable())
            {
                Ui.AddErrorCard(Tr("Không ghi được vào thư mục skill của plugin ({0}).", _skillStore.Root), false);
                return;
            }
            if (_skillWatcher != null) _skillWatcher.EnableRaisingEvents = false; // our own copies are not "edits"
            var added = new List<string>();
            try
            {
                foreach (var file in files)
                {
                    var r = _skillStore.Import(file, false);
                    if (r.Status == SkillImportStatus.Conflict)
                    {
                        var answer = System.Windows.MessageBox.Show(
                            Tr("Plugin đã có skill \"{0}\".\n\nThay bằng nội dung của file:\n{1} ?", r.Name, file),
                            Tr("ClaudeCAD — skill đã tồn tại"), System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Question);
                        if (answer != System.Windows.MessageBoxResult.Yes) { Ui.AddNote(Tr("Giữ nguyên skill \"{0}\" (không thay).", r.Name)); continue; }
                        r = _skillStore.Import(file, true);
                    }
                    switch (r.Status)
                    {
                        case SkillImportStatus.Invalid:
                            Ui.AddErrorCard(r.Message + Tr("\n\nFile skill cần bắt đầu bằng:\n---\nname: ten-skill\ndescription: Khi nào dùng skill, các từ khóa...\n---"), false);
                            break;
                        default:
                            added.Add(r.Name);
                            Ui.AddNote("✓ " + r.Message + Tr(" Đã dùng trong đoạn chat này; Claude áp dụng từ tin nhắn tiếp theo (vẫn nhớ cuộc chat)."));
                            break;
                    }
                }
            }
            finally
            {
                if (_skillWatcher != null) _skillWatcher.EnableRaisingEvents = true;
            }
            if (added.Count == 0) return;
            _library = _skillStore.Scan();
            // a skill added with "+ Add skill" is used in the current chat right away
            var list = ChatSkillChoice();
            foreach (var n in added) list = SkillSelection.Toggle(list, n, true);
            RememberChatSkills(list);
            SaveTranscript();
            RefreshSkills();
            ReloadSkillsInAgent();
        }

        /// <summary>"+" / "−" in the skill list: use the skill in this chat or not (the library keeps it).</summary>
        private void ToggleSkill(string name, bool use)
        {
            if (_transcript == null) { Ui.SetToolStatus(Tr("Mở một bản vẽ trước.")); return; }
            var list = SkillSelection.Toggle(ChatSkillChoice(), name, use);
            RememberChatSkills(list);
            SaveTranscript();
            RefreshSkills();
            Ui.SetToolStatus(use
                ? Tr("Đoạn chat này dùng skill {0} từ tin nhắn tiếp theo.", name)
                : Tr("Đoạn chat này không dùng skill {0} nữa (vẫn còn trong thư viện, bấm + để dùng lại).", name));
        }

        private void EditSkill(string name)
        {
            var file = _skillStore?.SkillFile(name);
            if (file == null || !File.Exists(file)) return;
            try { Process.Start(new ProcessStartInfo(file) { UseShellExecute = true }); }
            catch { Process.Start("notepad.exe", "\"" + file + "\""); } // no .md editor associated
            Ui.SetToolStatus(Tr("Đang mở {0}\\SKILL.md — lưu file là xong, plugin tự nạp lại.", name));
        }

        // ================================================================= per-drawing history (17)

        private static string KeyFor(Document doc)
        {
            if (doc == null) return "(none)";
            try
            {
                // unsaved drawings ("Drawing1.dwg") must not share history across AutoCAD sessions
                return doc.IsNamedDrawing
                    ? ChatTranscript.KeyFor(doc.Name)
                    : "unsaved:" + Process.GetCurrentProcess().StartTime.Ticks.ToString(CultureInfo.InvariantCulture) + ":" + doc.Name.ToLowerInvariant();
            }
            catch
            {
                return "(none)";
            }
        }

        private void LoadTranscriptFor(Document doc)
        {
            SaveTranscript();
            // the request waiting for the usage limit belongs to the drawing we leave: never resend it into another one
            if (doc != _transcriptDoc)
            {
                if (CancelAutoRetry()) Ui.ShowToast(Tr("Đã hủy tự gửi lại vì cậu chuyển sang bản vẽ khác."), ChatControl.ToastKind.Info, 6);
                _lastPayload = null;
                _lastUserEntry = null;
            }
            _activationCardShown = false; // the card (if any) went away with the old conversation
            _chatGen++;
            _pendingConfirm = null;
            _pendingPlan = null;
            ParamPlan.SetChat(KeyFor(doc)); // Test & sửa I3: plans are kept per chat; this drawing's chat is the one compared now
            CompanyNumbers.ForgetUserMessages(); // Test & sửa I3: "the user said it" only from this chat's messages
            UI.ChatAttachments.ForgetUserFiles(); // Sửa KTJ-08: files dragged in another chat are not this chat's
            ParamPlan.ForgetTexts(); // KTI-28
            ForgetPlanCards(); // KTI-36
            _transcriptDoc = doc;
            _transcript = _store.Load(KeyFor(doc), SafeDocName(doc));
            _undoAvailable = false;
            _selection = null;
            Ui.SetSelectionChip(null, false);
            Ui.LoadTranscript(_transcript, false);
            Ui.SetReadOnly(_transcript.ReadOnly);
            Ui.ClearSuggestions();
            Ui.CloseDrawingPanels(); // notes / layer picker belong to the previous drawing
            UpdateNotesIndicator();
            RefreshVersions();
            if (_skillStore != null) RefreshSkills(); // this drawing's chat has its own skills
            SendSwitchSession();
        }

        private void SaveTranscript()
        {
            var t = _transcript;
            if (t != null) _store.Save(t);
        }

        // ================================================================= nâng cấp đợt F4: prewarm

        /// <summary>Delay after the assistant is ready before the Claude process is started (AutoCAD finishes opening first).</summary>
        internal const int PrewarmDelayMs = 3000;
        private System.Threading.Timer _prewarmTimer;

        /// <summary>
        /// Starts the Claude process ahead of the first message (the assistant only starts it, nothing is sent to Claude, no
        /// tokens), with the plan / work mode / skills the next message carries. Only on an activated, allowed machine.
        /// </summary>
        private void SchedulePrewarm()
        {
            try
            {
                _prewarmTimer?.Dispose();
                _prewarmTimer = new System.Threading.Timer(_ => MainThread.Post(() => Guard("prewarm", SendPrewarm)), null, PrewarmDelayMs, System.Threading.Timeout.Infinite);
            }
            catch (Exception ex) { Logger.Warn("prewarm not scheduled: " + ex.Message); }
        }

        private void SendPrewarm()
        {
            if (_busy || !Activation.IsAllowed) return;
            var mode = WorkModeLogic.Normalize(_settings.WorkMode);
            var plan = WorkModeLogic.EffectivePlan(Activation.Plan, mode);
            _ipc.Send(new Dictionary<string, object>
            {
                ["type"] = "prewarm",
                ["context"] = PlanContext(plan, WorkModeLogic.Limiting(Activation.Plan, mode)),
                ["skills"] = ChatSkills().Cast<object>().ToList(),
            });
        }

        /// <summary>service_plan / plan_tools / work_mode as a message carries them (F1); shared by Send and the prewarm.</summary>
        private Dictionary<string, object> PlanContext(string servicePlan, string limitingMode)
        {
            var ctx = new Dictionary<string, object>();
            if (!ChatDefer()) ctx["defer_tools"] = false; // nâng cấp đợt F5: ⚙ Nạp gọn lệnh off (of this chat)
            if (limitingMode != null) ctx["work_mode"] = limitingMode;
            if (L.IsEnglish) ctx["language"] = L.En; // nâng cấp đợt H9: no key = Vietnamese (an older assistant ignores it)
            ctx["service_plan"] = servicePlan;
            if (servicePlan != PlanLogic.PlanFull) ctx["plan_tools"] = PlanLogic.AllowedTools(servicePlan).Cast<object>().ToList();
            return ctx;
        }

        /// <summary>Bản chốt đợt F: "Nạp gọn lệnh" of the current chat (fixed at its first message, ChatDeferLogic).</summary>
        private bool ChatDefer() =>
            ChatDeferLogic.Effective(_transcript?.DeferTools, !string.IsNullOrEmpty(_transcript?.SessionId), _settings.DeferTools);

        private void SendSwitchSession()
        {
            var m = new Dictionary<string, object> { ["type"] = "switch_session" };
            if (!string.IsNullOrEmpty(_transcript?.SessionId)) m["session_id"] = _transcript.SessionId;
            _ipc.Send(m);
            SchedulePrewarm(); // KTF (nghi vấn F4): the other drawing's chat waits ready with its own skills
        }

        // ================================================================= sending

        /// <summary>Why the status bar icon should ask for attention when the running turn ends (null = no reason).</summary>
        private string _trayAttention;

        /// <summary>
        /// End of a turn on the status bar: the state dot, and a bubble when the chat is not in view
        /// (palette closed or rolled up) — with the palette open the news is already on screen.
        /// </summary>
        private void ReportTurnOnTray(ChatEntry assistant, string errorNote, bool limitHit)
        {
            string attention = _trayAttention;
            _trayAttention = null;
            if (!string.IsNullOrEmpty(errorNote) || limitHit) attention = limitHit ? Tr("đã hết hạn mức sử dụng") : Tr("lượt vừa rồi bị lỗi");
            StatusTray.Set(attention != null ? StatusTray.State.Attention
                : _ipc.IsConnected ? StatusTray.State.Ready : StatusTray.State.Offline, attention);
            if (!_settings.Notify || _palette.InView) return;
            string text = attention != null
                ? "Claude " + attention + "."
                : Tr("Claude đã xong: ") + (MarkdownLite.ToPlainText(assistant?.Text ?? "").Split('\n').FirstOrDefault(l => l.Trim().Length > 0)?.Trim() ?? Tr("xem kết quả trong khung chat."));
            if (text.Length > 140) text = text.Substring(0, 140).TrimEnd() + "…";
            StatusTray.Bubble("ClaudeCAD", text);
        }

        /// <summary>Typed while a turn was running: sent as the next message when that turn ends cleanly.</summary>
        private ComposedMessage _queued;
        /// <summary>The running turn showed a confirmation / plan card: a queued message must not answer it.</summary>
        private bool _turnAsked;

        private void QueueWhileBusy(ComposedMessage m)
        {
            if (_macroRunning)
            {
                Ui.SetInputText(m.Text);
                Ui.SetToolStatus(Tr("Đợi macro chạy xong rồi gửi."));
                return;
            }
            if (_queued == null) _queued = m;
            else
            {
                // more ideas while waiting: one message, in the order they were typed
                _queued.Text = _queued.Text + "\n" + m.Text;
                _queued.Images.AddRange(m.Images);
            }
            Ui.SetQueued(_queued.Text);
        }

        /// <summary>Gives the queued message back to the input box (stop, error, a question to answer first).</summary>
        private void ReturnQueuedToInput()
        {
            var q = _queued;
            _queued = null;
            Ui.SetQueued(null);
            if (q != null && !string.IsNullOrWhiteSpace(q.Text)) Ui.SetInputText(q.Text);
        }

        private void SendComposed(ComposedMessage m)
        {
            if (_busy) { QueueWhileBusy(m); return; }
            if (!RequireActivation()) { Ui.SetInputText(m.Text); return; }
            if (DateTime.UtcNow < _restartingUntil)
            {
                // the old assistant is being stopped: a message now would start a turn that dies with it
                Ui.SetInputText(m.Text);
                Ui.SetToolStatus(Tr("Trợ lý đang khởi động lại — đợi vài giây rồi gửi lại."));
                return;
            }
            if (IsVersionDoc(AcApp.DocumentManager.MdiActiveDocument))
            {
                Ui.SetInputText(m.Text);
                Ui.SetToolStatus(Tr("Đang xem phiên bản cũ (chỉ xem) — bấm \"Đóng — về bản hiện tại\" rồi chat."));
                return;
            }
            if (!_ipc.IsConnected)
            {
                Ui.AddErrorCard(Tr("Chưa kết nối được với trợ lý. Đợi vài giây rồi bấm Thử lại, hoặc gõ lệnh CLAUDECHATRESTART."), false);
                Ui.SetInputText(m.Text);
                _sidecar.EnsureStarted();
                return;
            }
            if (_editing)
            {
                _editing = false;
                if (_undoAvailable)
                {
                    // feature 20: undo the previous turn first, send once AutoCAD finished the U
                    var refused = Interaction.UndoOnce();
                    if (refused != null)
                    {
                        _editing = true;
                        Ui.SetInputText(m.Text);
                        Ui.SetToolStatus(Tr("Chưa hoàn tác được lượt trước: ") + refused);
                        return;
                    }
                    _afterUndo = m;
                    _undoAvailable = false;
                    Ui.SetUndoAvailable(false);
                    Ui.AddNote(Tr("Đang hoàn tác lượt trước để làm lại theo yêu cầu đã sửa..."));
                    Task.Delay(8000).ContinueWith(_ => MainThread.Post(() =>
                    {
                        // U never ran (AutoCAD busy / focus elsewhere): do not send as if it had
                        var p = System.Threading.Interlocked.Exchange(ref _afterUndo, null);
                        if (p == null) return;
                        _editing = true;
                        Ui.SetInputText(p.Text);
                        Ui.AddErrorCard(Tr("AutoCAD chưa chạy lệnh U để hoàn tác lượt trước. Bấm vào bản vẽ rồi gửi lại, hoặc tự gõ U trước."), false);
                    }));
                    return;
                }
            }
            // Sửa KTJ-08 / KTJ-16: only a message the user wrote commits the documents dragged into it (a card button's text never does)
            UI.ChatAttachments.CommitStaged(m.Text);
            // Sửa KTJ-17: a typed "không" to an open "Cho phép đọc file" card refuses its files like the Không button
            RefuseOpenFileCard(m.Text);
            Send(m, false);
        }

        /// <summary>Sửa KTJ-17: the user typed a refusal while a card with files to read was the last one asked.</summary>
        private void RefuseOpenFileCard(string text)
        {
            string id;
            lock (_gate) { id = _openConfirmId; _openConfirmId = null; }
            if (id == null || !DocumentAccess.IsTypedRefusal(text)) return;
            List<string> hs;
            lock (_gate) _confirmHandles.TryGetValue(id, out hs);
            foreach (var shown in DocumentAccess.RefuseCard(hs))
                Ui.AddNote(Tr("Cậu không cho đọc file {0}: trong đoạn chat này plugin không đọc file đó bằng lệnh nào.", shown));
        }

        /// <summary>Builds and sends the user_message (main thread).</summary>
        private void Send(ComposedMessage m, bool edited, string confirm = null, string plan = null, string confirmId = null)
        {
            if (_busy) return;
            if (!RequireActivation()) return; // retry / edit / plan answers come here without SendComposed
            CancelAutoRetry(); // a new request replaces the one waiting for the limit
            Document doc = AcApp.DocumentManager.MdiActiveDocument;
            if (RefuseOnVersionTab(doc, m.Text)) return;
            if (doc != _transcriptDoc) LoadTranscriptFor(doc);
            ParamPlan.OnUserMessage(KeyFor(doc), plan == ParamPlan.ApprovedNumbers); // KTI-19; Test & sửa I3: a new request drops an older plan card of this chat

            var payload = new Dictionary<string, object> { ["type"] = "user_message", ["text"] = m.Text };
            if (doc != null) payload["drawing"] = SafeDocName(doc);
            // the skills of this chat: the assistant loads exactly these (and tells Claude about "−" / "+")
            payload["skills"] = ChatSkills().Cast<object>().ToList();
            RememberChatSkills(ChatSkillChoice()); // this chat is now the most recent one
            var attachments = new Dictionary<string, object>();
            int selCount = 0;
            if (m.IncludeSelection && _selection != null && _selection.Count > 0)
            {
                // layers unticked under the selection chip are left out
                var kept = LayerSelection.Filter(_selection.Handles, _selection.HandleLayers, m.ExcludedLayers);
                var keptSet = new HashSet<string>(kept, StringComparer.OrdinalIgnoreCase);
                var keptLayers = _selection.HandleLayers.Count == _selection.Handles.Count
                    ? LayerSelection.CountByLayer(_selection.Handles.Select((h, i) => keptSet.Contains(h) ? _selection.HandleLayers[i] : null).Where(l => l != null))
                    : new Dictionary<string, int>();
                selCount = kept.Count;
                var selDict = new Dictionary<string, object>
                {
                    ["handles"] = kept.Cast<object>().ToList(),
                    ["count"] = kept.Count,
                    ["summary"] = kept.Count == _selection.Count ? _selection.Summary : Tr("{0} đối tượng", kept.Count),
                };
                if (keptLayers.Count > 0) selDict["layers"] = keptLayers.ToDictionary(kv => kv.Key, kv => (object)kv.Value);
                if (kept.Count > 0) attachments["selection"] = selDict;
            }
            if (m.Layers.Count > 0)
            {
                attachments["layers"] = new Dictionary<string, object>
                {
                    ["names"] = m.Layers.Cast<object>().ToList(),
                    ["counts"] = m.Layers.ToDictionary(l => l, l => (object)(m.LayerCounts.TryGetValue(l, out var n) ? n : 0)),
                    ["total"] = m.Layers.Sum(l => m.LayerCounts.TryGetValue(l, out var n) ? n : 0),
                };
            }
            // Sửa KFG-13: the files of the pictures only where trace_image exists (2D / Full, work mode 2D / Cả hai)
            bool tracePaths = m.Images.Count > 0 && PlanLogic.Allowed(WorkModeLogic.EffectivePlan(Activation.Plan, WorkModeLogic.Normalize(_settings.WorkMode)), "trace_image");
            if (m.Images.Count > 0)
                attachments["images"] = m.Images.Select(i =>
                {
                    var d = new Dictionary<string, object> { ["media_type"] = i.MediaType, ["data"] = i.Base64 };
                    // nâng cấp đợt G5: the file of the picture, so Claude can attach it under the drawing (trace_image)
                    var path = tracePaths ? (i.SourcePath != null ? UI.ChatAttachments.UserFile(i.SourcePath) : UI.ChatAttachments.Save(i.Base64, i.MediaType)) : null; // KFG-40: nothing read here; a network file is copied at attach
                    if (path != null) d["path"] = path;
                    return (object)d;
                }).ToList();
            if (attachments.Count > 0) payload["attachments"] = attachments;
            var ctx = new Dictionary<string, object>();
            if (!string.IsNullOrEmpty(_settings.Scale)) ctx["scale"] = _settings.Scale;
            if (_transcript?.ReadOnly == true) ctx["read_only"] = true;
            if (CompanyNumbers.Active != null) ctx["company_numbers"] = CompanyNumbers.Active.Name; // I1: the standard whose numbers the tools use
            // service plan: the assistant loads only the tools of the plan (the dispatcher refuses the others anyway)
            // F1: on a Full machine the work mode of the palette narrows the plan of this turn (2D / 3D tools only);
            // it is taken here, once per message, so a switch during a running turn applies from the next message
            _turnWorkMode = WorkModeLogic.Normalize(_settings.WorkMode);
            var servicePlan = WorkModeLogic.EffectivePlan(Activation.Plan, _turnWorkMode);
            var limitingMode = WorkModeLogic.Limiting(Activation.Plan, _turnWorkMode);
            // bản chốt đợt F: the first message fixes "Nạp gọn lệnh" for this chat until "Chat mới" (saved with the chat)
            if (_transcript != null && _transcript.DeferTools == null) _transcript.DeferTools = ChatDefer();
            foreach (var kv in PlanContext(servicePlan, limitingMode)) ctx[kv.Key] = kv.Value; // F4: the same as the prewarm
            var notes = NotesFor(doc);
            if (notes != null) ctx["notes"] = notes;
            if (!_settings.VisualCheck) ctx["visual_check"] = false;
            if (!_settings.PlanFirst) ctx["plan_first"] = false;
            if (!_settings.ParamPlan) ctx["param_plan"] = false; // nâng cấp đợt I3
            if (!_settings.Suggestions) ctx["suggestions"] = false;
            Dictionary<string, object> manual = null;
            string manualShort = null;
            try
            {
                bool hasConversation = _transcript != null && _transcript.Entries.Any(x => x.Role == "assistant");
                manual = History.TakeManualChanges(doc, KeyFor(doc), DrawingPathOf(doc), hasConversation, out manualShort);
            }
            catch (Exception ex) { Logger.Warn("manual changes not collected: " + ex.Message); }
            if (manual != null) ctx["manual_changes"] = manual;
            if (ctx.Count > 0) payload["context"] = ctx;
            if (edited) payload["edited"] = true;
            if (confirm != null) payload["confirm"] = confirm;
            if (confirmId != null) payload["confirm_id"] = confirmId;
            if (plan != null) payload["plan"] = plan;

            var entry = new ChatEntry { Role = "user", Text = m.Text, SelectionCount = selCount, ImageCount = m.Images.Count, Layers = m.Layers.ToList() };
            _lastPayload = payload;
            _lastUserEntry = entry;
            // Test & sửa I1: a "from_user" number must quote what the user typed (not the plugin's own "[Bảng duyệt số: …]" lines)
            if (!(m.Text ?? "").TrimStart().StartsWith("[", StringComparison.Ordinal)) CompanyNumbers.NoteUserMessage(m.Text);
            CompanyNumbers.NotePictures(m.Images.Count); // KTI-11
            if (!(m.Text ?? "").TrimStart().StartsWith("[", StringComparison.Ordinal)) ParamPlan.NoteText(m.Text); // KTI-28: the card shows the words around the number
            _settings.AddHistory(m.Text);
            _settings.Save();
            if (selCount > 0) { _selection = null; Ui.SetSelectionChip(null, false); }
            if (manualShort != null)
            {
                var since = (manual.TryGetValue("since", out var sv) ? sv as string : "") == "previous" ? Tr("từ lần chat trước") : Tr("từ lượt chat trước");
                var note = Tr("Bản vẽ đã được sửa ngoài khung chat {0}: {1} — Claude sẽ đọc lại các đối tượng này trước khi làm.", since, manualShort);
                Ui.AddNote(note);
                _transcript?.Entries.Add(new ChatEntry { Role = "note", Text = note });
            }
            StartTurn(doc, payload, entry);
        }

        /// <summary>An old version (read-only copy) is the active drawing: chatting there would lose the conversation.</summary>
        private bool RefuseOnVersionTab(Document doc, string text)
        {
            if (!IsVersionDoc(doc)) return false;
            if (!string.IsNullOrEmpty(text)) Ui.SetInputText(text);
            Ui.SetToolStatus(Tr("Đang xem phiên bản cũ (chỉ xem) — bấm \"Đóng — về bản hiện tại\" rồi làm tiếp."));
            return true;
        }

        private void StartTurn(Document doc, Dictionary<string, object> payload, ChatEntry userEntry, bool toAgent = true)
        {
            if (RefuseOnVersionTab(doc, null)) return;
            lock (_gate)
            {
                // two Retry() posts in one pump cycle (auto-retry timer + "Thử lại") would start the same turn twice
                if (_busy) return;
                _busy = true;
                _turnCancelled = false;
                _turnSeq++;
                if (payload != null) payload["turn_id"] = "t-" + _turnSeq.ToString(CultureInfo.InvariantCulture);
                _turnDoc = doc;
                _turnInvalidReason = null;
                _turnStarted = DateTime.UtcNow;
                _assistant = new ChatEntry { Role = "assistant", Text = "" };
                _assistantText = new StringBuilder();
                _textBreak = false;
                _turnHandles.Clear();
                _lastError = null;
                _foreignChangeDuringTurn = false;
                _turnDb = doc?.Database;
                _turnStartDoc = doc;
                _turnLabel = userEntry?.Text ?? "";
                _versionChecked = false;
                _turnSuggestions.Clear();
                _transcript?.Entries.Add(userEntry);
            }
            _recorder.Clear();
            _changes.Clear();
            // a slow (Wblock) version copy is prepared now, before any tool call can time out waiting for it
            if (_settings.Versions && doc != null)
            {
                try { History.PrepareVersion(doc, KeyFor(doc)); }
                catch (Exception ex) { Logger.Warn("version copy not prepared: " + ex.Message); }
            }
            History.TurnDb = doc?.Database; // changes from now on are Claude's, not manual
            Ui.ClearSuggestions();
            _undoAvailable = false;
            Ui.SetUndoAvailable(false);
            SaveTranscript();
            Ui.AddUserMessage(userEntry);
            Ui.SetBusy(true);
            _turnAsked = false;
            _trayAttention = null;
            StatusTray.Set(StatusTray.State.Busy);
            Ui.SetToolStatus(toAgent ? Tr("Claude đang suy nghĩ...") : Tr("Đang chạy macro..."));
            Ui.BeginAssistant();
            if (!toAgent) return;
            _ipc.SendAsync(payload).ContinueWith(t =>
            {
                if (t.IsFaulted) Logger.Error("send user_message failed", t.Exception?.GetBaseException());
                if (t.IsFaulted || !t.Result) EndTurn(Tr("Gửi tin nhắn thất bại: mất kết nối với trợ lý."), true);
            });
        }

        private void Retry()
        {
            if (_busy || _lastPayload == null) return;
            if (!RequireActivation()) return; // no assistant (re)start on a machine without the owner's permission
            if (AcApp.DocumentManager.MdiActiveDocument != _transcriptDoc)
            {
                // the last request was made in another drawing (or that drawing was closed)
                Ui.SetToolStatus(Tr("Yêu cầu trước thuộc bản vẽ khác — gõ lại yêu cầu cho bản vẽ này."));
                return;
            }
            var copy = new ChatEntry { Role = "user", Text = _lastUserEntry?.Text ?? "", SelectionCount = _lastUserEntry?.SelectionCount ?? 0, ImageCount = _lastUserEntry?.ImageCount ?? 0, Layers = _lastUserEntry?.Layers?.ToList() ?? new List<string>() };
            if (!_ipc.IsConnected)
            {
                Ui.AddErrorCard(Tr("Vẫn chưa kết nối được với trợ lý."), true);
                _sidecar.EnsureStarted();
                return;
            }
            MainThread.Post(() => StartTurn(AcApp.DocumentManager.MdiActiveDocument, _lastPayload, copy));
        }

        private void EditLast()
        {
            if (_busy) return;
            var last = _transcript?.Entries.LastOrDefault(e => e.Role == "user");
            if (last == null) return;
            _editing = true;
            Ui.SetInputText(last.Text);
            Ui.SetToolStatus(_undoAvailable
                ? Tr("Đang sửa yêu cầu trước: khi gửi, lượt trước sẽ được hoàn tác rồi làm lại.")
                : Tr("Đang sửa yêu cầu trước (lượt trước không thay đổi bản vẽ hoặc không còn hoàn tác được)."));
        }

        // Sửa KTJ-09: the handles of each confirmation card (a "Cho phép đọc file" card refused: those files are not read in this chat)
        private readonly Dictionary<string, List<string>> _confirmHandles = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        private string _openConfirmId; // Sửa KTJ-17: the card asked last and not answered by a button yet

        private void AnswerConfirm(string id, bool yes)
        {
            if (_busy) { _pendingConfirm = (id, yes); return; } // the card arrived before the turn ended
            lock (_gate) if (_openConfirmId == id) _openConfirmId = null; // KTJ-17: answered by its button
            if (!yes)
            {
                List<string> hs;
                lock (_gate) _confirmHandles.TryGetValue(id ?? "", out hs);
                foreach (var shown in DocumentAccess.RefuseCard(hs))
                    Ui.AddNote(Tr("Cậu không cho đọc file {0}: trong đoạn chat này plugin không đọc file đó bằng lệnh nào.", shown));
            }
            // confirm_id: the card the button belongs to; the assistant unlocks exactly that card's handles (C2, 12/11/2026)
            MainThread.Post(() => Send(new ComposedMessage { Text = yes ? Tr("Đồng ý") : Tr("Không, hủy thao tác đó.") }, false, yes ? "yes" : "no", null, id));
        }

        private void Cancel()
        {
            if (!_busy) return;
            if (_macroRunning) { _macroCancel = true; Ui.SetToolStatus(Tr("Đang dừng macro...")); return; }
            int seq = _turnSeq;
            ReturnQueuedToInput(); // stopping means rethinking: do not fire the queued message on its own
            Ui.SetToolStatus(Tr("Đang dừng..."));
            _ipc.Send(new Dictionary<string, object> { ["type"] = "cancel" });
            MainThread.Post(() => Drawing.DrawingService.StopRender()); // nâng cấp đợt G4: Dừng also stops a running render
            Task.Delay(CancelGrace).ContinueWith(_ =>
            {
                if (_busy && seq == _turnSeq) EndTurn(Tr("Đã dừng lượt (trợ lý không phản hồi lệnh dừng)."), false);
            });
        }

        private void NewChat()
        {
            if (_busy)
            {
                _ipc.Send(new Dictionary<string, object> { ["type"] = "cancel" });
                EndTurn(null, false);
            }
            _chatGen++;
            _pendingConfirm = null;
            _pendingPlan = null;
            ReturnQueuedToInput();
            if (_macroRunning) { _macroCancel = true; _macroRunning = false; }
            CancelAutoRetry();
            _lastPayload = null; // "Thử lại" must not resend the old request into the new chat
            _lastUserEntry = null;
            _activationCardShown = false;
            ParamPlan.ForgetPlan(KeyFor(_transcriptDoc)); // nâng cấp đợt I3 / Test & sửa I3: a new chat has no parameter plan
            CompanyNumbers.ForgetUserMessages();
            UI.ChatAttachments.ForgetUserFiles(); // Sửa KTJ-08
            ParamPlan.ForgetTexts(); // KTI-28
            ForgetPlanCards(); // KTI-36
            try { History.Reset(_transcriptDoc, KeyFor(_transcriptDoc), DrawingPathOf(_transcriptDoc)); }
            catch (Exception ex) { Logger.Warn("snapshot reset failed: " + ex.Message); }
            if (_transcript != null)
            {
                _transcript.Entries.Clear();
                _transcript.SessionId = null;
                _transcript.Skills = null; // a new chat starts with the skills of the most recent chat (LastSkills)
                _transcript.DeferTools = null; // bản chốt đợt F: a new chat takes ⚙ "Nạp gọn lệnh" as it is now
                SaveTranscript();
                Ui.LoadTranscript(_transcript, false);
            }
            _undoAvailable = false;
            if (_sidecar.State == SidecarState.Failed) { if (Activation.IsAllowed) _sidecar.Restart(); }
            else
            {
                _ipc.Send(new Dictionary<string, object> { ["type"] = "new_session" });
                SchedulePrewarm(); // KTF (nghi vấn F4): the new chat waits ready with its skills
            }
        }

        /// <summary>Ends the current turn: closes the undo group, saves the transcript, unlocks the UI. Thread-safe.</summary>
        private void EndTurn(string errorNote, bool canRetry, Dictionary<string, object> usage = null)
        {
            ChatEntry assistant;
            HashSet<string> handles;
            DateTime started;
            int gen;
            Autodesk.AutoCAD.DatabaseServices.Database turnDb;
            Document turnStartDoc;
            List<string> suggestions;
            lock (_gate)
            {
                if (!_busy) return;
                _busy = false;
                // KTJ-15: the user typed something else (not a yes) while the plan card had changed numbers: it is still open for its button
                if (Ui.PlanCardEdited(_planCards.Latest)) Ui.AddNote(Tr("Cậu đã sửa số trên thẻ: bấm Làm theo kế hoạch để dùng số đã sửa."));
                turnDb = _turnDb;
                _turnDb = null;
                turnStartDoc = _turnStartDoc;
                _turnStartDoc = null;
                suggestions = _turnSuggestions.ToList();
                _turnSuggestions.Clear();
                assistant = _assistant;
                _assistant = null;
                handles = new HashSet<string>(_turnHandles, StringComparer.OrdinalIgnoreCase);
                started = _turnStarted;
                gen = _chatGen;
                if (assistant != null)
                {
                    assistant.Text = _assistantText.ToString().Trim();
                    assistant.Handles = handles.ToList();
                }
            }
            // same Dispatcher queue as the streamed text/tool rows → runs after them
            Ui.Enqueue(() => MainThread.RunInAppContext(() =>
            {
                bool wrote = Undo.IsOpen && !_foreignChangeDuringTurn;
                Undo.End();
                var macroCalls = _recorder.Take();
                var changes = BuildChangeSummary(turnDb);
                History.TurnDb = null;
                History.DiscardPendingVersion(); // prepared for a turn that did not change the drawing
                try
                {
                    // the "biên bản": what the drawing looks like after this turn
                    if (turnStartDoc != null && !turnStartDoc.IsDisposed && gen == _chatGen)
                        History.AfterTurn(turnStartDoc, KeyFor(turnStartDoc), DrawingPathOf(turnStartDoc));
                }
                catch (Exception ex) { Logger.Warn("snapshot after turn failed: " + ex.Message); }
                if (gen != _chatGen)
                {
                    // New chat / drawing switch happened meanwhile: the old reply belongs nowhere
                    lock (_gate) { _turnDoc = null; _turnInvalidReason = null; }
                    Ui.DiscardAssistant();
                    Ui.SetBusy(false);
                    ReturnQueuedToInput(); // it was written for the other chat
                    _turnAsked = false;
                    _trayAttention = null;
                    StatusTray.Set(_ipc.IsConnected ? StatusTray.State.Ready : StatusTray.State.Offline);
                    return;
                }
                lock (_gate)
                {
                    _turnDoc = null;
                    _turnInvalidReason = null;
                }
                _undoAvailable = wrote;
                bool empty = assistant == null || (assistant.Text.Length == 0 && assistant.Tools.Count == 0);
                if (!empty)
                {
                    assistant.Changes = changes;
                    bool canMacro = macroCalls != null;
                    if (canMacro) { _turnMacros.Remove(assistant); _turnMacros.Add(assistant, macroCalls); }
                    _transcript?.Entries.Add(assistant);
                    Ui.EndProgress(string.IsNullOrEmpty(errorNote) && !_turnCancelled);
                    Ui.EndAssistant(assistant, wrote, canMacro);
                }
                else Ui.DiscardAssistant();
                // an agent error without any reply (login, rate limit, crash) becomes a retry card
                if (string.IsNullOrEmpty(errorNote) && empty && !string.IsNullOrEmpty(_lastError)) errorNote = _lastError;
                // the usage limit already has its own card for this turn: no second, generic "Lượt bị lỗi" card
                bool limitHit = _limitHitTurn == _turnSeq;
                if (limitHit) errorNote = null;
                else _rearmAutoRetry = false; // the resent request went through
                if (!string.IsNullOrEmpty(errorNote))
                {
                    _transcript?.Entries.Add(new ChatEntry { Role = "error", Text = errorNote });
                    Ui.AddErrorCard(errorNote, canRetry && _lastPayload != null);
                }
                SaveTranscript();
                Ui.SetBusy(false);
                if (_settings.Suggestions && suggestions.Count > 0 && string.IsNullOrEmpty(errorNote) && !limitHit) Ui.AddSuggestions(suggestions);
                if (usage != null) ShowUsage(usage);
                if (!limitHit) MaybeNotify(assistant, errorNote, started); // a turn stopped by the limit is not "xong"
                ReportTurnOnTray(assistant, errorNote, limitHit);
                if (_pendingSwitch)
                {
                    _pendingSwitch = false;
                    var active = AcApp.DocumentManager.MdiActiveDocument;
                    if (!IsVersionDoc(active) && active != _transcriptDoc) LoadTranscriptFor(active);
                }
                bool answering = _pendingConfirm.HasValue || _pendingPlan.HasValue;
                if (_pendingConfirm.HasValue) { var c = _pendingConfirm.Value; _pendingConfirm = null; AnswerConfirm(c.id, c.yes); }
                if (_pendingPlan.HasValue) { var pp = _pendingPlan.Value; _pendingPlan = null; AnswerPlan(pp.id, pp.kind); }
                if (_pendingReviewText != null && !answering) { var rt = _pendingReviewText; _pendingReviewText = null; answering = true; MainThread.Post(() => Send(new ComposedMessage { Text = rt }, false)); }
                if (_queued != null && !answering)
                {
                    // Send it only after a clean turn that asked nothing: after an error, a usage limit or a
                    // "đồng ý?" card the text goes back to the input box and the user decides.
                    bool clean = string.IsNullOrEmpty(errorNote) && !limitHit && !_turnAsked;
                    if (clean)
                    {
                        var q = _queued;
                        _queued = null;
                        Ui.SetQueued(null);
                        MainThread.Post(() => SendComposed(q));
                    }
                    else ReturnQueuedToInput();
                }
                _turnAsked = false;
            }));
        }

        private void MaybeNotify(ChatEntry assistant, string error, DateTime started)
        {
            if (!_settings.Notify || DateTime.UtcNow - started < NotifyAfter || !Notifier.AutoCadInBackground()) return;
            string text = error ?? MarkdownLite.ToPlainText(assistant?.Text ?? "").Split('\n').FirstOrDefault() ?? Tr("Đã xong.");
            Notifier.Show(error != null ? Tr("ClaudeCAD: lượt bị lỗi") : Tr("ClaudeCAD đã xong"), string.IsNullOrWhiteSpace(text) ? Tr("Đã xong.") : text);
        }

        private void ShowUsage(Dictionary<string, object> u)
        {
            double inT = u.TryGetValue("input_tokens", out var a) && a is double x ? x : 0;
            double outT = u.TryGetValue("output_tokens", out var b) && b is double y ? y : 0;
            string cost = u.TryGetValue("session_cost_usd", out var c) && c is double z ? Tr(" · phiên ≈ ${0}", z.ToString("0.00", CultureInfo.InvariantCulture)) : "";
            _usageText = Tr("Lượt vừa rồi: ↑{0} ↓{1} token{2}", Kilo(inT), Kilo(outT), cost);
            Ui.SetUsage(_usageText);
        }

        private static string Kilo(double n) => n >= 1000 ? (n / 1000).ToString("0.0", CultureInfo.InvariantCulture) + "k" : n.ToString("0", CultureInfo.InvariantCulture);

        // ================================================================= drawing interaction (3, 4, 5)

        private void Zoom(List<string> handles)
        {
            if (handles == null || handles.Count == 0) return;
            MainThread.Post(() =>
            {
                int n = Interaction.ZoomAndHighlight(handles);
                if (n == 0) Ui.SetToolStatus(Tr("Các đối tượng này không còn trong bản vẽ đang mở."));
            });
        }

        private void UndoTurn()
        {
            if (_busy || !_undoAvailable) return;
            _undoAvailable = false;
            Ui.SetUndoAvailable(false);
            MainThread.Post(() =>
            {
                var refused = Interaction.UndoOnce();
                if (refused == null) Ui.AddNote(Tr("Đã hoàn tác lượt vừa rồi (một lệnh U)."));
                else
                {
                    _undoAvailable = true;
                    Ui.SetUndoAvailable(true);
                    Ui.SetToolStatus(refused);
                }
            });
        }

        private void OnCommandEnded(object sender, CommandEventArgs e) => Quiet("command ended", () => OnCommandEndedCore(sender, e));

        private void OnCommandEndedCore(object sender, CommandEventArgs e)
        {
            var name = e.GlobalCommandName ?? "";
            if (name.StartsWith("CLAUDECAD_", StringComparison.OrdinalIgnoreCase)) return;
            if (name.Equals("U", StringComparison.OrdinalIgnoreCase))
            {
                var p = System.Threading.Interlocked.Exchange(ref _afterUndo, null);
                if (p != null) { Send(p, true); return; }
            }
            if (_busy)
            {
                // a command run while Claude works lands inside the turn's undo group
                _foreignChangeDuringTurn = true;
                return;
            }
            if (_undoAvailable)
            {
                // any other command (or the user's own U) makes "Hoàn tác lượt này" unsafe
                _undoAvailable = false;
                Ui.SetUndoAvailable(false);
            }
        }

        // ================================================================= v0.6: look at the drawing, read-only, notes

        /// <summary>"Chụp": the current view as an image attachment of the next message.</summary>
        private void CaptureScreen()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc == null) { Ui.SetToolStatus(Tr("Không có bản vẽ nào đang mở.")); return; }
            try
            {
                var r = Capture.Render(doc, null, null, 1280, null);
                Ui.AddImagePng(r.Png);
            }
            catch (Exception ex)
            {
                Logger.Error("capture failed", ex);
                Ui.AddNote(Tr("Không chụp được bản vẽ: ") + ex.Message, true);
            }
        }

        private void SetReadOnly(bool on)
        {
            if (_transcript == null) return;
            if (_transcript.ReadOnly == on) return;
            _transcript.ReadOnly = on;
            SaveTranscript();
            var name = string.IsNullOrEmpty(_transcript.DrawingName) ? Tr("bản vẽ này") : _transcript.DrawingName;
            Ui.AddNote(on
                ? Tr("Đã bật Chỉ xem cho {0}: Claude chỉ đọc, đo, hỏi đáp — mọi lệnh sửa bản vẽ đều bị chặn.", name)
                : Tr("Đã tắt Chỉ xem: Claude được sửa {0}.", name));
        }

        private string DrawingPathOf(Document d)
        {
            try { return d != null && d.IsNamedDrawing ? d.Name : null; } catch { return null; }
        }

        private Document _notesDoc;

        private void OpenNotes()
        {
            _notesDoc = _transcriptDoc;
            var path = DrawingPathOf(_transcriptDoc);
            Ui.ShowNotes(ProjectNotes.LoadFolder(path), _transcript?.Notes ?? "", ProjectNotes.FolderFile(path));
        }

        private void SaveNotes(string folderText, string drawingText)
        {
            if (_notesDoc != _transcriptDoc)
            {
                Ui.AddNote(Tr("Ghi chú này được mở cho bản vẽ khác — không lưu. Mở lại Ghi chú cho bản vẽ đang mở."), true);
                return;
            }
            var path = DrawingPathOf(_transcriptDoc);
            if (folderText != null && path != null)
            {
                try { ProjectNotes.SaveFolder(path, folderText); }
                catch (Exception ex)
                {
                    Ui.AddErrorCard(Tr("Không ghi được ghi chú dự án cạnh bản vẽ ({0}): {1}. Ghi chú riêng bản vẽ vẫn được lưu.", ProjectNotes.FolderFile(path), ex.Message), false);
                }
            }
            if (_transcript != null)
            {
                _transcript.Notes = ProjectNotes.Clip(drawingText);
                SaveTranscript();
            }
            UpdateNotesIndicator();
            Ui.ShowToast(Tr("Đã lưu ghi chú — Claude nhận kèm từ tin nhắn tiếp theo."), ChatControl.ToastKind.Success);
        }

        private string NotesFor(Document doc) =>
            ProjectNotes.Combine(ProjectNotes.LoadFolder(DrawingPathOf(doc)), doc == _transcriptDoc ? _transcript?.Notes : null);

        private void UpdateNotesIndicator() => Ui.SetNotesIndicator(NotesFor(_transcriptDoc) != null);

        // ================================================================= v0.6: change summary ("Thêm · Sửa · Xóa")

        private ChangeSummary BuildChangeSummary(Autodesk.AutoCAD.DatabaseServices.Database db)
        {
            var snap = _changes.Snapshot();
            _changes.Clear();
            if (snap.Count == 0 || db == null || db.IsDisposed) return null;
            var items = new List<(string, string, string)>();
            var layoutOwner = new Dictionary<Autodesk.AutoCAD.DatabaseServices.ObjectId, bool>();
            try
            {
                using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    foreach (var (kind, h) in snap)
                    {
                        try
                        {
                            var id = Acad.IdFromHandle(db, h, true);
                            if (!(tr.GetObject(id, Autodesk.AutoCAD.DatabaseServices.OpenMode.ForRead, true) is Autodesk.AutoCAD.DatabaseServices.Entity ent)) continue;
                            if (!layoutOwner.TryGetValue(ent.OwnerId, out var isLayout))
                            {
                                isLayout = tr.GetObject(ent.OwnerId, Autodesk.AutoCAD.DatabaseServices.OpenMode.ForRead, true) is Autodesk.AutoCAD.DatabaseServices.BlockTableRecord btr && btr.IsLayout;
                                layoutOwner[ent.OwnerId] = isLayout;
                            }
                            if (isLayout) items.Add((kind, ent.Layer, h)); // not entities inside block definitions
                        }
                        catch { /* purged or never committed */ }
                    }
                    tr.Commit();
                }
            }
            catch (Exception ex)
            {
                Logger.Warn("change summary failed: " + ex.Message);
                return null;
            }
            var s = ChangeSummary.Build(items);
            return s.IsEmpty ? null : s;
        }

        // ================================================================= v0.6: macros

        /// <summary>%AppData%\ClaudeCAD\macros: per user, survives plugin updates.</summary>
        private static string MacrosRoot =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ClaudeCAD", "macros");

        private void SaveMacro(ChatEntry entry, string name)
        {
            if (_macroStore == null) _macroStore = new MacroStore(MacrosRoot);
            if (entry == null || !_turnMacros.TryGetValue(entry, out var calls))
            {
                Ui.AddNote(Tr("Không còn dữ liệu thao tác của lượt này để lưu macro (chỉ lưu được các lượt từ khi mở khung chat)."), true);
                return;
            }
            var m = new Macro
            {
                Name = name.Trim(),
                Description = UserTextBefore(entry),
                Drawing = _transcript?.DrawingName ?? "",
                Calls = calls.Select(c => new MacroCall { Tool = c.Tool, Params = (Dictionary<string, object>)MacroLogic.DeepCopy(c.Params), ResultHandles = c.ResultHandles.ToList() }).ToList(),
            };
            m.BasePoint = BasePointOf(AcApp.DocumentManager.MdiActiveDocument, MacroLogic.CreatedHandles(m));
            if (_macroStore.Exists(m.Name))
            {
                var answer = System.Windows.MessageBox.Show(Tr("Đã có macro \"{0}\". Thay bằng lượt này?", m.Name), "ClaudeCAD — macro", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Question);
                if (answer != System.Windows.MessageBoxResult.Yes) { Ui.SetToolStatus(Tr("Giữ nguyên macro cũ.")); return; }
            }
            try { _macroStore.Save(m); }
            catch (Exception ex) { Ui.AddErrorCard(Tr("Không lưu được macro: ") + ex.Message, false); return; }
            var external = MacroLogic.ExternalHandles(m);
            Ui.AddNote(Tr("✓ Đã lưu macro \"{0}\" ({1}). Bấm Macro ▸ Chạy để vẽ lại mà không cần Claude", m.Name, MacroLogic.Describe(m))
                + (m.BasePoint != null ? Tr(", hoặc Tại điểm để đặt ở chỗ khác.") : ".")
                + (external.Count > 0 ? Tr(" Lưu ý: macro dùng {0} đối tượng có sẵn trong bản vẽ này; ở bản vẽ khác các lệnh đó sẽ báo lỗi.", external.Count) : ""));
            Ui.SetMacros(_macroStore.List());
            Ui.ShowToast(Tr("Đã lưu macro \"{0}\".", m.Name), ChatControl.ToastKind.Success);
        }

        private string UserTextBefore(ChatEntry entry)
        {
            var list = _transcript?.Entries;
            if (list == null) return "";
            int i = list.IndexOf(entry);
            for (int k = (i < 0 ? list.Count : i) - 1; k >= 0; k--)
                if (list[k].Role == "user") return list[k].Text ?? "";
            return "";
        }

        /// <summary>Lower-left corner of the entities among the handles (null if none is a visible entity).</summary>
        private static double[] BasePointOf(Document doc, IEnumerable<string> handles)
        {
            if (doc == null) return null;
            Autodesk.AutoCAD.DatabaseServices.Extents3d? ext = null;
            using (var tr = doc.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (var h in handles)
                {
                    try
                    {
                        var id = Acad.IdFromHandle(doc.Database, h);
                        if (!(tr.GetObject(id, Autodesk.AutoCAD.DatabaseServices.OpenMode.ForRead) is Autodesk.AutoCAD.DatabaseServices.Entity e)) continue;
                        var x = EntityInfo.Extents(e);
                        if (!x.HasValue) continue;
                        if (ext.HasValue) { var a = ext.Value; a.AddExtents(x.Value); ext = a; } else ext = x;
                    }
                    catch { }
                }
                tr.Commit();
            }
            return ext.HasValue ? new[] { Math.Round(ext.Value.MinPoint.X, 3), Math.Round(ext.Value.MinPoint.Y, 3) } : null;
        }

        private static List<string> EntityHandlesOnly(Document doc, IEnumerable<string> handles)
        {
            var list = new List<string>();
            using (var tr = doc.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (var h in handles)
                {
                    try
                    {
                        var id = Acad.IdFromHandle(doc.Database, h);
                        if (tr.GetObject(id, Autodesk.AutoCAD.DatabaseServices.OpenMode.ForRead) is Autodesk.AutoCAD.DatabaseServices.Entity) list.Add(h);
                    }
                    catch { }
                }
                tr.Commit();
            }
            return list;
        }

        private void RunMacro(string name, bool atPoint)
        {
            if (!RequireActivation()) return;
            if (_busy) { Ui.SetToolStatus(Tr("Đợi lượt hiện tại xong rồi chạy macro.")); return; }
            if (_macroStore == null) _macroStore = new MacroStore(MacrosRoot);
            Macro m;
            try { m = _macroStore.Load(name); }
            catch (Exception ex) { Ui.AddErrorCard(Tr("Không đọc được macro \"{0}\": {1}", name, ex.Message), false); return; }
            if (m == null || m.Calls.Count == 0) { Ui.AddNote(Tr("Macro \"{0}\" không còn hoặc trống.", name), true); Ui.SetMacros(_macroStore.List()); return; }
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc == null) { Ui.SetToolStatus(Tr("Không có bản vẽ nào đang mở.")); return; }
            if (doc != _transcriptDoc) LoadTranscriptFor(doc);
            if (_transcript?.ReadOnly == true)
            {
                Ui.AddErrorCard(Tr("Bản vẽ này đang bật Chỉ xem — tắt Chỉ xem rồi chạy macro."), false);
                return;
            }
            // a macro recorded on another plan (e.g. Full) is checked whole before it runs: never half a drawing
            var blocked = MacroLogic.BlockedCalls(m, Activation.Plan);
            if (blocked.Count > 0)
            {
                Ui.AddErrorCard(PlanLogic.MacroBlockedText(m.Name, Activation.Plan, blocked, Activation.Contact), false);
                return;
            }
            // KT-10: a macro runs without a confirmation card, so it never changes 3D solids it did not build itself
            // (checked before the point pick too, like the plan check above)
            var external = MacroLogic.ExternalSolidEdits(m);
            if (external.Count > 0)
            {
                Ui.AddErrorCard(MacroLogic.ExternalSolidEditsMessage(external), false);
                return;
            }
            if (atPoint)
            {
                if (m.BasePoint == null) return;
                Interaction.PickOnePoint(pt => MainThread.Post(() => StartMacro(m, pt)));
                return;
            }
            StartMacro(m, null);
        }

        /// <summary>Replays a macro as one turn (one undo group) without Claude: handles created by earlier calls are remapped.</summary>
        private async void StartMacro(Macro m, Autodesk.AutoCAD.Geometry.Point3d? at)
        {
            try
            {
                if (_busy) return;
                var doc = AcApp.DocumentManager.MdiActiveDocument;
                if (doc == null) return;
                if (doc != _transcriptDoc) LoadTranscriptFor(doc);
                var entry = new ChatEntry { Role = "user", Text = Tr("▶ Chạy macro \"{0}\"", m.Name) + (at.HasValue ? Tr(" tại ") + Interaction.FormatPoints(new[] { at.Value }) : "") };
                if (RefuseOnVersionTab(doc, null)) return;
                _macroRunning = true;
                _macroCancel = false;
                StartTurn(doc, null, entry, toAgent: false);
                int seq = _turnSeq;
                bool Alive() => _busy && _turnSeq == seq && !_macroCancel;
                var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                int ok = 0, failed = 0, n = 0;
                string firstError = null;
                // independent calls run together as one batch_execute (one transaction, one screen update)
                var groups = MacroLogic.PlanBatches(m.Calls, t => _dispatcher.TryGet(t, out var def) && !def.BatchForbidden, ToolDispatcher.MaxBatchCalls);
                var createdByMacro = new HashSet<string>(MacroLogic.CreatedHandles(m), StringComparer.OrdinalIgnoreCase);
                foreach (var group in groups)
                {
                    if (!Alive()) break;
                    // 1: a call that uses an object an earlier (failed) call should have created is skipped,
                    // never sent with the old handle (it could hit the user's own object)
                    var runnable = new List<int>();
                    foreach (var i in group)
                    {
                        var missing = MacroLogic.Unresolved(m.Calls[i].Params, createdByMacro, map);
                        if (missing.Count == 0) { runnable.Add(i); continue; }
                        failed++;
                        if (firstError == null) firstError = Tr("{0}: bỏ qua vì đối tượng {1} của bước trước không vẽ được", m.Calls[i].Tool, string.Join(", ", missing));
                        AddToolLog(new ToolLogEntry { Tool = m.Calls[i].Tool, State = "error", Error = Tr("bỏ qua: bước tạo đối tượng trước đó bị lỗi") });
                    }
                    var g = runnable;
                    if (g.Count == 0) continue;
                    if (g.Count == 1)
                    {
                        var c = m.Calls[g[0]];
                        var resp = await RunMacroCall(c.Tool, MacroLogic.Remap(c.Params, map) as Dictionary<string, object>, ++n);
                        if (resp.ok) { ok++; MacroLogic.Learn(map, c, resp.handles); }
                        else { failed++; if (firstError == null) firstError = $"{c.Tool}: {resp.error}"; }
                        continue;
                    }
                    var calls = g.Select(i => (object)new Dictionary<string, object>
                    {
                        ["tool"] = m.Calls[i].Tool,
                        ["params"] = UcsLogic.MarkReplay(MacroLogic.Remap(m.Calls[i].Params, map) as Dictionary<string, object>),
                    }).ToList();
                    var batch = await RunMacroBatch(calls, ++n);
                    if (batch.error != null)
                    {
                        failed += g.Count;
                        if (firstError == null) firstError = "batch_execute: " + batch.error;
                        continue;
                    }
                    for (int k = 0; k < g.Count && k < batch.results.Count; k++)
                    {
                        var c = m.Calls[g[k]];
                        var r = batch.results[k];
                        if (r.ok) { ok++; MacroLogic.Learn(map, c, r.handles); }
                        else { failed++; if (firstError == null) firstError = $"{c.Tool}: {r.error}"; }
                    }
                }
                string moved = "";
                if (at.HasValue && m.BasePoint != null && ok > 0 && Alive())
                {
                    var created = MacroLogic.CreatedHandles(m).Select(h => map.TryGetValue(h, out var nh) ? nh : null).Where(h => h != null).ToList();
                    var ents = EntityHandlesOnly(doc, created);
                    if (ents.Count > 0)
                    {
                        var disp = new List<object> { at.Value.X - m.BasePoint[0], at.Value.Y - m.BasePoint[1] };
                        var mv = await RunMacroCall("move_entities", new Dictionary<string, object> { ["handles"] = ents.Cast<object>().ToList(), ["displacement"] = disp }, ++n);
                        moved = mv.ok ? Tr(", đã dời tới ") + Interaction.FormatPoints(new[] { at.Value }) : Tr(", không dời được: ") + mv.error;
                    }
                }
                var text = Tr("Đã chạy macro **{0}**: {1}/{2} lệnh OK", m.Name, ok, m.Calls.Count)
                    + (failed > 0 ? Tr(", {0} lỗi (lỗi đầu: {1})", failed, firstError) : "")
                    + moved
                    + (_macroCancel ? Tr(" — đã dừng giữa chừng") : "")
                    + Tr(". Không dùng Claude, không tốn token. Gõ U một lần nếu cậu muốn hoàn tác cả macro.");
                if (_busy && _turnSeq == seq)
                {
                    lock (_gate) { _assistantText.Append(text); }
                    Ui.AppendAssistant(text);
                    EndTurn(null, false);
                }
            }
            catch (Exception ex)
            {
                Logger.Error("macro replay failed", ex);
                EndTurn(Tr("Macro bị lỗi: ") + ex.Message, false);
            }
            finally
            {
                _macroRunning = false;
                _macroCancel = false;
            }
        }

        /// <summary>Runs several macro calls as one batch_execute; per-call results in order (error = the whole batch failed).</summary>
        private async Task<(List<(bool ok, List<string> handles, string error)> results, string error)> RunMacroBatch(List<object> calls, int n)
        {
            AddToolLog(new ToolLogEntry { Tool = "batch_execute", State = "running" });
            var sw = Stopwatch.StartNew();
            var resp = await _dispatcher.HandleAsync(new Dictionary<string, object> { ["id"] = "macro-" + n, ["tool"] = "batch_execute", ["params"] = new Dictionary<string, object> { ["calls"] = calls } });
            var log = new ToolLogEntry { Tool = "batch_execute", Ms = sw.ElapsedMilliseconds };
            var list = new List<(bool, List<string>, string)>();
            if (!(resp.TryGetValue("ok", out var okv) && okv is bool b && b))
            {
                var err = resp.TryGetValue("error", out var ev) ? ev as Dictionary<string, object> : null;
                var msg = err != null && err.TryGetValue("message", out var mv) ? mv as string : Tr("lỗi");
                log.State = "error";
                log.Error = msg?.Length > 300 ? msg.Substring(0, 300) : msg;
                AddToolLog(log);
                return (list, msg ?? Tr("lỗi"));
            }
            var result = resp.TryGetValue("result", out var rv) ? rv as Dictionary<string, object> : null;
            var items = result != null && result.TryGetValue("results", out var rl) ? rl as List<object> : null;
            int okCount = 0, all = 0;
            foreach (var o in items ?? new List<object>())
            {
                var d = o as Dictionary<string, object>;
                bool callOk = d != null && d.TryGetValue("ok", out var co) && co is bool cb && cb;
                var hs = callOk ? MacroLogic.ResultHandles(d.TryGetValue("result", out var cr) ? cr : null) : new List<string>();
                string error = null;
                if (!callOk && d != null && d.TryGetValue("error", out var ce) && ce is Dictionary<string, object> ced && ced.TryGetValue("message", out var cm)) error = cm as string;
                if (callOk) { okCount++; lock (_gate) foreach (var h in hs) _turnHandles.Add(h); }
                all++;
                list.Add((callOk, hs, error ?? (callOk ? null : Tr("lỗi"))));
            }
            log.State = okCount == all ? "done" : "error";
            log.Summary = Tr("{0}/{1} lệnh OK", okCount, all);
            if (okCount != all) log.Error = Tr("{0} lệnh lỗi", all - okCount);
            AddToolLog(log);
            return (list, null);
        }

        private async Task<(bool ok, List<string> handles, string error)> RunMacroCall(string tool, Dictionary<string, object> p, int n)
        {
            var running = new ToolLogEntry { Tool = tool, State = "running" };
            AddToolLog(running);
            var sw = Stopwatch.StartNew();
            // F1: a recorded call runs in the UCS it was recorded in (older macros: World), whatever the UCS is now
            var resp = await _dispatcher.HandleAsync(new Dictionary<string, object> { ["id"] = "macro-" + n, ["tool"] = tool, ["params"] = UcsLogic.MarkReplay(p) });
            bool ok = resp.TryGetValue("ok", out var okv) && okv is bool b && b;
            var log = new ToolLogEntry { Tool = tool, State = ok ? "done" : "error", Ms = sw.ElapsedMilliseconds };
            var handles = new List<string>();
            string error = null;
            if (ok)
            {
                handles = MacroLogic.ResultHandles(resp.TryGetValue("result", out var r) ? r : null);
                lock (_gate) foreach (var h in handles) _turnHandles.Add(h);
                if (handles.Count > 0) log.Summary = handles.Count + Tr(" đối tượng");
            }
            else
            {
                var err = resp.TryGetValue("error", out var ev) ? ev as Dictionary<string, object> : null;
                error = err != null && err.TryGetValue("message", out var mv) ? mv as string : Tr("lỗi");
                log.Error = error?.Length > 300 ? error.Substring(0, 300) : error;
            }
            AddToolLog(log);
            return (ok, handles, error);
        }

        private void AddToolLog(ToolLogEntry entry)
        {
            lock (_gate)
            {
                var a = _assistant;
                if (a != null)
                {
                    int idx = entry.State == "running" ? -1 : a.Tools.FindIndex(x => x.State == "running" && x.Tool == entry.Tool);
                    if (idx >= 0) a.Tools[idx] = entry; else a.Tools.Add(entry);
                }
            }
            Ui.UpdateTool(entry);
        }

        private void DeleteMacro(string name)
        {
            var answer = System.Windows.MessageBox.Show(Tr("Xóa macro \"{0}\"?", name), "ClaudeCAD — macro", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Warning);
            if (answer != System.Windows.MessageBoxResult.Yes) return;
            if (_macroStore == null) _macroStore = new MacroStore(MacrosRoot);
            _macroStore.Delete(name);
            Ui.SetMacros(_macroStore.List());
            Ui.SetToolStatus(Tr("Đã xóa macro \"{0}\".", name));
        }

        private void OpenMacrosFolder()
        {
            Directory.CreateDirectory(MacrosRoot);
            Process.Start("explorer.exe", "\"" + MacrosRoot + "\"");
        }

        // ================================================================= v0.6: templates, skill drafts, plans

        private void SaveTemplate(string title, string text)
        {
            try
            {
                var shipped = QuickTemplates.LoadAll(PluginPaths.TemplatesFile, null).Select(x => x.Name);
                var t = QuickTemplates.SaveUser(QuickTemplates.UserFile, title, text, false, shipped);
                Ui.SetTemplates(QuickTemplates.LoadAll(PluginPaths.TemplatesFile, QuickTemplates.UserFile));
                Ui.ShowToast(Tr("Đã lưu mẫu lệnh /{0} — gõ / để dùng lại.", t.Name), ChatControl.ToastKind.Success);
            }
            catch (Exception ex)
            {
                Ui.AddErrorCard(Tr("Không lưu được mẫu lệnh: ") + ex.Message, false);
            }
        }

        private static string SkillDraftsRoot =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClaudeCAD", "skill-drafts");

        private void ShowSkillDraft(string name, string description, string content)
        {
            var slug = SkillStore.Slugify(name);
            if (slug.Length == 0) slug = "skill-moi";
            if (string.IsNullOrWhiteSpace(content)) { Ui.AddNote(Tr("Claude gửi bản nháp skill trống."), true); return; }
            var dir = Path.Combine(SkillDraftsRoot, slug);
            Directory.CreateDirectory(dir);
            var file = Path.Combine(dir, "SKILL.md");
            File.WriteAllText(file, content.Replace("\r\n", "\n"), new UTF8Encoding(false));
            Ui.AddSkillDraftCard(slug, description, file);
            _transcript?.Entries.Add(new ChatEntry { Role = "note", Text = Tr("Bản nháp skill {0}: {1}", slug, file) });
            SaveTranscript();
        }

        private static void OpenFile(string file)
        {
            if (string.IsNullOrEmpty(file) || !File.Exists(file)) return;
            try { Process.Start(new ProcessStartInfo(file) { UseShellExecute = true }); }
            catch { Process.Start("notepad.exe", "\"" + file + "\""); }
        }

        /// <summary>Steps of each plan card (by id), and the steps report_progress refers to (the approved plan).</summary>
        private readonly Dictionary<string, List<string>> _planSteps = new Dictionary<string, List<string>>();
        private List<string> _progressSteps;
        private bool _turnCancelled;

        /// <summary>Nâng cấp đợt I3: plan cards that carry a parameter table ("Sửa" then asks for the numbers to change).</summary>
        private readonly PlanCards _planCards = new PlanCards(); // KTI-36: which cards have a parameter table, the newest card

        /// <summary>The newest plan card of this palette: an older card's "Làm" does nothing (nghi vấn 3 of the check of đợt I).</summary>

        /// <summary>KTI-36: the cards' ids may start again (new chat, other drawing, restarted assistant): no old card keeps "has a table" or "newest".</summary>
        private void ForgetPlanCards()
        {
            _planCards.Forget();
        }

        /// <summary>Nâng cấp đợt I3: the rows of a plan card's parameter table, each source checked by the plugin.</summary>
        internal static List<ParamPlan.CardRow> PlanRows(Dictionary<string, object> msg, string plan = null)
        {
            var list = new List<ParamPlan.CardRow>();
            if (!(msg.TryGetValue("parameters", out var pv) && pv is List<object> items)) return list;
            foreach (var o in items.OfType<Dictionary<string, object>>())
            {
                string S(string k) => o.TryGetValue(k, out var v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : "";
                int.TryParse(S("source_kind"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int kind);
                var value = S("value");
                if (S("unit").Length > 0 && value.Length > 0) value += " " + S("unit");
                var row = ParamPlan.Resolve(new ParamPlan.CardRow { Code = S("code"), Name = S("name"), Value = value, Kind = kind, Source = S("source_note") }, L.IsEnglish, plan);
                // a plan of several tools (stair + railing + roof): one row per catalog number
                if (row.Code.Length > 0 && list.Any(x => x.Code == row.Code)) continue;
                list.Add(row);
            }
            return list;
        }

        /// <summary>
        /// A plan card (Claude's propose_plan, or the one the plugin made for a stopped call, nâng cấp đợt I4): the table's rows are kept
        /// as this chat's plan; a card without a table drops the older table.
        /// </summary>
        private void ShowPlanCard(string id, string summary, List<string> steps, List<ParamPlan.CardRow> rows)
        {
            var shownRows = ParamPlan.Cap(rows, out int hiddenRows);
            _turnAsked = true;
            lock (_gate) { _planSteps[id] = steps; _planChat[id] = ParamPlan.CurrentChat; }
            _planCards.Shown(id, rows.Count > 0); // KTI-36: a card without a table never keeps an old card's mark; nghi vấn 3: only the newest card's buttons count
            // KTJ-07: only the rows the card shows can be approved; a hidden row is asked by the gate on a later card
            if (rows.Count > 0) ParamPlan.NotePlan(shownRows); // the tools' results compare their numbers with it
            else ParamPlan.ForgetPlan(); // KTI-19: a card without a table replaces the older table
            // the step plan off (⚙ "Kế hoạch trước việc lớn") and the parameter plan on: the card has only the table and its buttons
            Ui.AddPlanCard(id, summary, rows.Count > 0 && !_settings.PlanFirst ? new List<string>() : steps, shownRows, ParamPlan.HiddenLine(hiddenRows, L.IsEnglish));
            _trayAttention = Tr("có kế hoạch chờ cậu duyệt");
            var table = shownRows.Select(r => $"- {r.Name} = {r.Value} — {r.Source}" + (r.Note.Length > 0 ? " (" + Tr("ghi chú của Claude: ") + r.Note + ")" : "")).ToList();
            if (hiddenRows > 0) table.Add(ParamPlan.HiddenLine(hiddenRows, L.IsEnglish));
            Ui.Enqueue(() => _transcript?.Entries.Add(new ChatEntry { Role = "note", Text = Tr("Kế hoạch: ") + summary + (steps.Count > 0 ? "\n" + string.Join("\n", steps.Select((x, i) => $"{i + 1}. {x}")) : "") + (table.Count > 0 ? "\n" + Tr("Thông số") + ":\n" + string.Join("\n", table) : "") }));
        }

        /// <summary>Nâng cấp đợt I4: ⚙ "Luôn hỏi kế hoạch thông số" (the tool gate reads it on the main thread).</summary>
        public bool ParamPlanOn => _settings.ParamPlan;

        private int _autoPlanSeq;

        /// <summary>Người rà I4, điểm 8: the chat each plan card was shown in (its buttons do nothing from another drawing's chat).</summary>
        private readonly Dictionary<string, string> _planChat = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>Nâng cấp đợt I4 (D): the card the plugin made for a call it stopped (Claude did not show one).</summary>
        public void ShowParamPlan(string tool, List<ParamPlan.CardRow> rows)
        {
            var id = "auto-plan-" + (++_autoPlanSeq).ToString(CultureInfo.InvariantCulture);
            ShowPlanCard(id, Tr("số cho lệnh {0}", ToolLabels.Describe(tool)), new List<string>(), rows ?? new List<ParamPlan.CardRow>());
        }

        private void AnswerPlan(string id, string kind)
        {
            if (_busy) { _pendingPlan = (id, kind); return; } // the card arrived before the turn ended
            switch (kind)
            {
                case "go":
                    {
                        bool stale, withNumbers;
                        stale = _planCards.Stale(id); withNumbers = _planCards.HasTable(id);
                        if (stale) // nghi vấn 3: a newer plan card replaced this one
                        {
                            Ui.AddNote(Tr("Đã có kế hoạch mới hơn: bấm nút trên thẻ kế hoạch mới nhất."));
                            break;
                        }
                        string cardChat;
                        lock (_gate) _planChat.TryGetValue(id, out cardChat);
                        if (withNumbers && cardChat != null && cardChat != KeyFor(AcApp.DocumentManager.MdiActiveDocument))
                        {
                            Ui.AddNote(Tr("Thẻ này thuộc bản vẽ khác: mở lại bản vẽ đó rồi bấm."));
                            break;
                        }
                        lock (_gate) _progressSteps = _planSteps.TryGetValue(id, out var approved) ? approved : null;
                        // KTI-19: only a card with a parameter table approves the numbers
                        var how = withNumbers ? ParamPlan.ApprovedNumbers : "approved";
                        // nâng cấp đợt I4: the values the user changed on the card are this chat's plan now (the tools run them), the
                        // ticked ones are saved for later; Claude is told which ones changed
                        var text = Tr("Làm theo kế hoạch.");
                        if (withNumbers)
                        {
                            var edits = Ui.TakePlanEdits(id);
                            var changed = ParamPlan.ApplyEdits(edits);
                            if (changed.Count > 0)
                                text += "\n" + Tr("Cậu đã sửa trên thẻ: ") + string.Join("; ", changed.Select(e => e.Name + " = " + e.Text)) + ".";
                            SaveEditsForLater(edits);
                        }
                        MainThread.Post(() => Send(new ComposedMessage { Text = text }, false, null, how));
                        break;
                    }
                case "edit":
                    bool numbers;
                    numbers = _planCards.HasTable(id);
                    if (numbers) // nâng cấp đợt I3
                    {
                        Ui.SetInputText(Tr("Sửa thông số: "));
                        Ui.SetToolStatus(Tr("Gõ số cần đổi rồi gửi — Claude sửa bảng thông số và hỏi lại."));
                        break;
                    }
                    Ui.SetInputText(Tr("Sửa kế hoạch: "));
                    Ui.SetToolStatus(Tr("Gõ điều cần đổi trong kế hoạch rồi gửi — Claude lập lại kế hoạch."));
                    break;
                default:
                    ParamPlan.ForgetPlan(); // Test & sửa I3: a skipped plan is not compared with later calls
                    if (id.StartsWith("auto-plan-", StringComparison.Ordinal))
                    {
                        // nâng cấp đợt I4: the card of a stopped call: Claude is told it was skipped and draws nothing of it
                        MainThread.Post(() => Send(new ComposedMessage { Text = Tr("Bỏ thẻ thông số: đừng vẽ lệnh đó.") }, false));
                        break;
                    }
                    Ui.AddNote(Tr("Đã bỏ kế hoạch — Claude không làm gì thêm."));
                    _transcript?.Entries.Add(new ChatEntry { Role = "note", Text = Tr("Người dùng bỏ kế hoạch.") });
                    SaveTranscript();
                    break;
            }
        }

        /// <summary>Nâng cấp đợt I4 (C): "Dùng số này cho các lần sau" ticked on the card: into the chosen standard, or the user's own.</summary>
        private void SaveEditsForLater(List<ParamPlan.CardEdit> edits)
        {
            if (edits == null || !edits.Any(e => e.SaveForLater && e.Changed)) return;
            try
            {
                var (name, saved, refused) = ParamPlan.SaveForLater(DrawingService.CompanyRoot, edits, WorkModeLogic.EffectivePlan(Activation.Plan, _turnWorkMode), DateTime.Now, L.IsEnglish);
                if (saved > 0) Ui.AddNote(Tr("Đã lưu {0} số vào bộ chuẩn \"{1}\": lần sau dùng số này.", saved, name));
                foreach (var r in refused) Ui.AddNote(Tr("Không lưu: ") + r);
            }
            catch (Exception ex) // e.g. 20 standards already: the numbers are still used for this time
            {
                Ui.AddNote(Tr("Không lưu được số cho lần sau: ") + ex.Message);
            }
        }

        // ================================================================= nâng cấp đợt I1: company numbers

        private string _pendingReviewText;

        private bool ShowNumberReview(CompanyNumbers.Draft d)
        {
            _turnAsked = true;
            Ui.AddNumberReviewCard(d);
            _trayAttention = Tr("có bảng số chờ cậu duyệt");
            Ui.Enqueue(() => _transcript?.Entries.Add(new ChatEntry { Role = "note", Text = Tr("Bảng duyệt số cho bộ chuẩn \"{0}\": {1} dòng", d.Standard, d.Rows.Count) }));
            return true;
        }

        /// <summary>"Lưu" (decisions) or "Bỏ" (null) on the review card: the numbers are saved here, in the plugin, never by Claude.</summary>
        private void AnswerNumberReview(string id, List<CompanyNumbers.Decision> decisions, bool use)
        {
            var d = CompanyNumbers.FindDraft(id);
            string text;
            if (decisions == null)
            {
                CompanyNumbers.ForgetDraft(id);
                Ui.AddNote(Tr("Đã bỏ bảng số: không số nào được lưu."));
                text = Tr("[Bảng duyệt số: người dùng bấm Bỏ, không lưu số nào.]");
            }
            else if (d == null)
            {
                Ui.AddNote(Tr("Bảng số này đã cũ (AutoCAD đã mở lại hoặc quá 24 giờ): nhờ Claude đọc lại tài liệu."), true);
                return;
            }
            else
            {
                try
                {
                    var refused = new List<string>(); // Test & sửa I1: numbers beyond the plugin's hard limits are not saved
                    var (s, saved) = CompanyNumbers.Save(Drawing.DrawingService.CompanyRoot, d, decisions, use, DateTime.Now, refused);
                    var inUse = CompanyNumbers.Active != null && CompanyStandardLogic.SameName(CompanyNumbers.Active.Name, s.Name);
                    Ui.AddNote(Tr("Đã lưu {0} số vào bộ chuẩn \"{1}\".", saved, s.Name) + (inUse ? Tr(" Các lệnh đang dùng bộ này.") : ""));
                    if (refused.Count > 0) Ui.AddNote(Tr("Không lưu (vượt giới hạn plugin): {0}", string.Join("; ", refused)), true);
                    text = Tr("[Bảng duyệt số: người dùng bấm Lưu: {0} số vào bộ chuẩn \"{1}\"{2}.]", saved, s.Name, inUse ? Tr(", đang dùng bộ này") : Tr(", chưa chọn dùng")) +
                        (refused.Count > 0 ? " [Not saved, beyond the plugin's hard limits: " + string.Join("; ", refused) + "]" : "");
                }
                catch (ToolException ex)
                {
                    Ui.AddNote(Tr("Chưa lưu được bảng số: {0}", ex.Message), true);
                    text = Tr("[Bảng duyệt số: chưa lưu được: {0}]", ex.Message); // KTI-39: Claude is told too
                }
            }
            _transcript?.Entries.Add(new ChatEntry { Role = "note", Text = text });
            SaveTranscript();
            if (_busy) { _pendingReviewText = text; return; } // told to Claude when the turn ends
            Send(new ComposedMessage { Text = text }, false);
        }

        /// <summary>Sửa KTI phần I1 (KTI-27): Claude changed the standard in use: a line the user sees in the chat and its history.</summary>
        private void NoteChosenByChat(string name)
        {
            var text = name == null ? Tr("Claude đã quay về số mặc định của plugin.") : Tr("Claude đã chuyển sang bộ chuẩn \"{0}\": các lệnh dùng số của bộ này.", name);
            Ui.Enqueue(() =>
            {
                Ui.AddNote(text);
                _transcript?.Entries.Add(new ChatEntry { Role = "note", Text = text });
            });
        }

        private void ChooseCompanyStandard(string name)
        {
            try
            {
                var s = CompanyNumbers.Choose(Drawing.DrawingService.CompanyRoot, name);
                Ui.SetToolStatus(s == null ? Tr("Các lệnh dùng số mặc định của plugin.") : Tr("Các lệnh dùng số của bộ chuẩn \"{0}\".", s.Name));
            }
            catch (ToolException ex) { Ui.AddNote(ex.Message, true); }
        }

        // ================================================================= v0.9.1: sign-in and first start

        private bool _loginRunning;

        /// <summary>"Đăng nhập Claude": the bundled Claude Code opens the browser; afterwards the assistant restarts with the new credentials.</summary>
        private void Login()
        {
            if (_loginRunning) { Ui.SetToolStatus(Tr("Cửa sổ đăng nhập Claude đang mở — làm theo hướng dẫn trên trình duyệt.")); return; }
            bool started;
            try
            {
                started = ClaudeAuth.StartLogin(status => Ui.Enqueue(() =>
                {
                    _loginRunning = false;
                    if (status.LoggedIn == true)
                    {
                        if (ApiKeyStore.HasKey)
                            Ui.AddNote(Tr("✓ Đã đăng nhập Claude, nhưng plugin vẫn dùng API key đã lưu (được ưu tiên hơn tài khoản). Muốn dùng tài khoản Claude: Cài đặt ▸ Dùng API key ▸ Xóa key đã lưu."), true);
                        else if (ClaudeAuth.ApiKeyInUse)
                            Ui.AddNote(Tr("✓ Đã đăng nhập Claude, nhưng máy đang đặt biến môi trường ANTHROPIC_API_KEY (được ưu tiên hơn tài khoản). Muốn dùng tài khoản Claude: xóa biến đó trong Windows rồi mở lại AutoCAD."), true);
                        else
                            Ui.AddNote(Tr("✓ Đã đăng nhập Claude. Trợ lý khởi động lại với tài khoản này — cậu gõ yêu cầu được rồi."));
                        Ui.ShowToast(Tr("Đã đăng nhập Claude."), ChatControl.ToastKind.Success);
                        RestartSidecarQuietly();
                    }
                    else Ui.AddLoginCard(Tr("Chưa đăng nhập xong ({0}). Bấm lại để thử lần nữa.", status.Label));
                }));
            }
            catch (Exception ex)
            {
                Logger.Error("login failed to start", ex);
                started = false;
            }
            if (!started)
            {
                Ui.AddErrorCard(Tr("Không tìm thấy Claude Code đi kèm plugin (thư mục agent\\node_modules). Cài lại ClaudeCAD bằng Setup.exe, hoặc đặt biến môi trường ANTHROPIC_API_KEY."), false);
                return;
            }
            _loginRunning = true;
            Ui.AddNote(Tr("Đang mở cửa sổ đăng nhập Claude: trình duyệt sẽ mở trang đăng nhập — chọn tài khoản Pro/Max, đồng ý, rồi quay lại AutoCAD. Cửa sổ đen tự đóng khi xong."));
        }

        // ================================================================= v0.9.2: usage limit

        private static string LimitLabel(string kind) =>
            kind == "five_hour" ? Tr("hạn mức 5 giờ") : kind != null && kind.StartsWith("seven_day") ? Tr("hạn mức tuần") : Tr("hạn mức sử dụng");

        /// <summary>Limit reached: one card per turn in the conversation, plus a toast.</summary>
        private int _limitHitTurn = -1;
        private bool _rearmAutoRetry;
        private int _rearmCount;

        private void ShowLimitCard(string code, int turn)
        {
            if (_limitCardTurn == turn) return; // one card per turn (agent_error + rate_limit event)
            _limitCardTurn = turn;
            if (code == "billing_error")
            {
                Ui.AddLimitCard(Tr("Tài khoản Claude hết hạn mức thanh toán"), Tr("Gói đã hết hạn hoặc thanh toán bị lỗi. Kiểm tra trên claude.ai (Settings ▸ Billing), hoặc dùng API key."), null, false, false);
                Ui.ShowToast(Tr("Tài khoản Claude gặp lỗi thanh toán / hết hạn gói."), ChatControl.ToastKind.Error, 8);
                return;
            }
            var label = LimitLabel(_rateKind);
            var when = _rateResetsAt.HasValue ? Tr(" Được dùng lại lúc {0:HH:mm dd/MM}.", _rateResetsAt.Value) : Tr(" Đợi một lúc rồi thử lại.");
            var detail = Tr("Gói Claude đã dùng hết {0}.{1} Yêu cầu vừa rồi chưa được thực hiện", label, when) +
                         (_lastPayload != null ? Tr(" — bấm \"Tự gửi lại\" để plugin gửi lại khi có hạn mức.") : ".") +
                         Tr(" Muốn dùng ngay: dùng API key Anthropic (trả theo lượng dùng).");
            if (_rearmAutoRetry)
            {
                _rearmAutoRetry = false;
                // only for a real, future reset time (else it would resend every 5 s), at most 3 times in a row, and
                // only when the resent turn did nothing yet (no objects changed: resending would do the work twice)
                if (_rateResetsAt.HasValue && _rateResetsAt.Value > DateTime.Now.AddMinutes(1) && _lastPayload != null
                    && _turnHandles.Count == 0 && _rearmCount < 3)
                {
                    _rearmCount++;
                    SetAutoRetry(true);
                }
            }
            else _rearmCount = 0;
            Ui.AddLimitCard(Tr("Đã chạm giới hạn sử dụng Claude"), detail, _rateResetsAt, _lastPayload != null && _rateResetsAt.HasValue, _autoRetryOn);
            Ui.ShowToast(Tr("Hết {0}", label) + (_rateResetsAt.HasValue ? Tr(" — dùng lại lúc {0:HH:mm}", _rateResetsAt.Value) : ""), ChatControl.ToastKind.Error, 8);
            _transcript?.Entries.Add(new ChatEntry { Role = "error", Text = Tr("Hết {0}.{1}", label, when) });
        }

        /// <summary>"Tự gửi lại lúc …": resend the last request about a minute after the limit resets.</summary>
        private void SetAutoRetry(bool on)
        {
            _autoRetryTimer?.Dispose();
            _autoRetryTimer = null;
            _autoRetryOn = on && _rateResetsAt.HasValue && _lastPayload != null;
            if (!_autoRetryOn)
            {
                Ui.ShowToast(on ? Tr("Chưa biết giờ làm mới hạn mức (hoặc không còn yêu cầu để gửi lại) — gửi lại tay khi có hạn mức.") : Tr("Đã hủy tự gửi lại."), ChatControl.ToastKind.Info, 6);
                return;
            }
            var due = _rateResetsAt.Value.AddSeconds(60) - DateTime.Now;
            if (due < TimeSpan.FromSeconds(5)) due = TimeSpan.FromSeconds(5);
            _autoRetryTimer = new System.Threading.Timer(_ => Ui.Enqueue(() =>
            {
                if (!_autoRetryOn) return;
                _autoRetryOn = false;
                if (_busy || _lastPayload == null) { Ui.ShowToast(Tr("Hạn mức đã làm mới — gửi lại yêu cầu khi cậu sẵn sàng."), ChatControl.ToastKind.Info, 8); return; }
                Ui.ShowToast(Tr("Hạn mức đã được làm mới — đang gửi lại yêu cầu vừa rồi."), ChatControl.ToastKind.Success, 6);
                _rearmAutoRetry = true; // hits the (next) limit again → wait for that one too
                Retry();
            }), null, due, System.Threading.Timeout.InfiniteTimeSpan);
            Ui.ShowToast(Tr("Sẽ tự gửi lại lúc {0:HH:mm} (cứ để AutoCAD mở).", _rateResetsAt.Value.AddSeconds(60)), ChatControl.ToastKind.Success, 5);
        }

        /// <summary>Turns "Tự gửi lại" off; true when it was on.</summary>
        private bool CancelAutoRetry()
        {
            _autoRetryTimer?.Dispose();
            _autoRetryTimer = null;
            if (!_autoRetryOn) return false;
            _autoRetryOn = false;
            return true;
        }

        // ================================================================= v0.9.2: account, bug report

        // "claude auth status" starts a process (up to 20 s): opening ⚙ again within 30 s reuses the answer.
        // Sign-in, sign-out and API key changes clear it.
        private string _accountText;
        private DateTime _accountAt = DateTime.MinValue;
        private int _accountGen;
        private void ForgetAccountStatus() { _accountAt = DateTime.MinValue; _accountGen++; }

        private void RefreshAccountStatus()
        {
            if (_accountText != null && DateTime.UtcNow - _accountAt < TimeSpan.FromSeconds(30))
            {
                Ui.SetAccountStatus(_accountText);
                return;
            }
            Ui.SetAccountStatus(Tr("Đang kiểm tra..."));
            int gen = _accountGen;
            ClaudeAuth.StatusAsync().ContinueWith(t =>
            {
                var a = t.IsFaulted ? new AuthStatus { Error = t.Exception?.GetBaseException().Message } : t.Result;
                var extra = a.Method == "api_key_saved" ? " (" + ApiKeyStore.Mask(ApiKeyStore.Load()) + ")" : "";
                var text = Tr("Đang dùng: ") + a.Label + extra + (string.IsNullOrEmpty(_readyInfo) ? "" : " · " + Tr(_readyInfo));
                if (gen != _accountGen) return; // signed in / out or key changed meanwhile: this answer is stale
                if (a.Error == null) { _accountText = text; _accountAt = DateTime.UtcNow; }
                Ui.SetAccountStatus(text);
            });
        }

        /// <summary>"Đổi tài khoản": sign out, then the normal sign-in (browser) for another account.</summary>
        private void SwitchAccount()
        {
            if (ApiKeyStore.HasKey)
            {
                Ui.AddNote(Tr("Đang dùng API key đã lưu — bấm Cài đặt ▸ Dùng API key ▸ Xóa key đã lưu nếu cậu muốn dùng tài khoản Claude."), true);
                return;
            }
            Ui.AddNote(Tr("Đang đăng xuất tài khoản hiện tại..."));
            ClaudeAuth.LogoutAsync().ContinueWith(t => Ui.Enqueue(() =>
            {
                if (!t.Result) Ui.AddNote(Tr("Không đăng xuất được bằng Claude Code đi kèm; vẫn mở đăng nhập — chọn tài khoản khác trên trình duyệt."), true);
                Login();
            }));
        }

        private void Logout()
        {
            ClaudeAuth.LogoutAsync().ContinueWith(t => Ui.Enqueue(() =>
            {
                if (t.Result)
                {
                    Ui.AddNote(ApiKeyStore.HasKey
                        ? Tr("Đã đăng xuất tài khoản Claude trên máy này. Trợ lý vẫn chạy bằng API key đã lưu (Cài đặt ▸ Dùng API key ▸ Xóa key đã lưu để ngừng).")
                        : ClaudeAuth.ApiKeyInUse
                            ? Tr("Đã đăng xuất tài khoản Claude trên máy này. Trợ lý vẫn chạy bằng biến môi trường ANTHROPIC_API_KEY (xóa biến đó trong Windows để ngừng).")
                            : Tr("Đã đăng xuất tài khoản Claude trên máy này. Bấm Cài đặt ▸ Đăng nhập Claude để đăng nhập lại."));
                    RestartSidecarQuietly();
                }
                else Ui.AddErrorCard(Tr("Không đăng xuất được (không thấy Claude Code đi kèm plugin hoặc lệnh bị lỗi). Xóa tay file %USERPROFILE%\\.claude\\.credentials.json nếu cần."), false);
            }));
        }

        private void SaveApiKey(string key)
        {
            try { ApiKeyStore.Save(key); }
            catch (Exception ex) { Ui.AddErrorCard(Tr("Không lưu được API key: ") + ex.Message, false); return; }
            Ui.AddNote(Tr("✓ Đã lưu API key {0} (mã hóa cho tài khoản Windows này). Trợ lý khởi động lại và dùng key này thay cho tài khoản Claude.", ApiKeyStore.Mask(key)));
            Ui.ShowToast(Tr("Đã lưu API key — trợ lý đang khởi động lại."), ChatControl.ToastKind.Success);
            RestartSidecarQuietly();
        }

        private void ClearApiKey()
        {
            if (!ApiKeyStore.HasKey) { Ui.SetToolStatus(Tr("Chưa có API key nào được lưu.")); return; }
            ApiKeyStore.Clear();
            Ui.AddNote(Tr("Đã xóa API key đã lưu. Trợ lý khởi động lại và dùng tài khoản Claude đã đăng nhập") +
                       (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY")) ? "." : Tr(" — lưu ý: biến môi trường ANTHROPIC_API_KEY vẫn đang được đặt và vẫn được ưu tiên.")));
            RestartSidecarQuietly();
        }

        /// <summary>"Gửi báo cáo lỗi": zip on the Desktop, then Explorer shows it.</summary>
        private void ReportBug()
        {
            Ui.SetToolStatus(Tr("Đang gom thông tin báo cáo lỗi..."));
            ClaudeAuth.StatusAsync().ContinueWith(t =>
            {
                var auth = t.IsFaulted ? new AuthStatus { Error = t.Exception?.GetBaseException().Message } : t.Result;
                MainThread.Post(() =>
                {
                    string info;
                    try { info = DiagnosticsBundle.Info(this, auth); }
                    catch (Exception ex) { info = Tr("Không lấy được thông tin: ") + ex.Message; }
                    System.Threading.Tasks.Task.Run(() =>
                    {
                        try
                        {
                            var zip = DiagnosticsBundle.Create(info);
                            Ui.AddNote(Tr("✓ Đã tạo báo cáo lỗi: {0}\nGửi file này cho người hỗ trợ (Zalo, email...). File gồm thông tin máy, log 3 ngày gần đây, kết quả tự kiểm tra và log cài đặt — không có lịch sử chat, bản vẽ hay API key. Muốn kèm kết quả tự kiểm tra mới nhất: gõ CLAUDECHATSELFTEST trước rồi bấm lại.", zip));
                            Ui.ShowToast(Tr("Đã tạo báo cáo lỗi trên Desktop."), ChatControl.ToastKind.Success, 6);
                            try { Process.Start("explorer.exe", "/select,\"" + zip + "\""); } catch { }
                        }
                        catch (Exception ex)
                        {
                            Logger.Error("bug report failed", ex);
                            Ui.AddErrorCard(Tr("Không tạo được báo cáo lỗi: ") + ex.Message + Tr(". Gõ CLAUDECHATLOG để mở thư mục log và gửi tay."), false);
                        }
                    });
                });
            });
        }

        /// <summary>
        /// The "Bắt đầu" card: node, assistant, Claude sign-in, skills — with Login / Self-test buttons.
        /// autoLogin (first AutoCAD start after installing): when this Windows user is not signed in yet, the
        /// browser sign-in opens by itself, so the user only confirms there.
        /// </summary>
        public void ShowWelcome() => ShowWelcome(false);

        public void ShowWelcome(bool autoLogin)
        {
            ShowPalette();
            if (!Activation.IsActivated) { ShowActivationCard(); return; } // sign-in comes after the key
            if (!Activation.DeviceAllowed) { ShowLockedCard(); return; } // the owner locked / has not approved this machine
            ClaudeAuth.StatusAsync().ContinueWith(t =>
            {
                var auth = t.IsFaulted ? new AuthStatus { Error = t.Exception?.GetBaseException().Message } : t.Result;
                var node = PluginPaths.NodeExecutable;
                var checks = new List<(string, bool?, string)>
                {
                    ("Node.js", node != null, node == null ? Tr("không thấy — cài lại bằng Setup.exe") : (node.IndexOf("ClaudeCAD.bundle", StringComparison.OrdinalIgnoreCase) >= 0 ? Tr("đi kèm plugin") : node)),
                    (Tr("Trợ lý (sidecar)"), PluginPaths.AgentEntry != null, PluginPaths.AgentEntry == null ? Tr("không thấy thư mục agent") : Tr("sẵn sàng")),
                    ("Kích hoạt", true, Tr("mã máy ") + Activation.MachineCode), // vi: the name is an id (ChatControl shows it through Tr)
                    ("Tài khoản Claude", auth.LoggedIn, auth.Label), // vi: id
                    ("Skill", _skillStore != null, _skillStore == null ? "" : $"{_skillStore.Scan().Count} skill trong plugin"),
                };
                Ui.AddWelcomeCard(checks, auth.LoggedIn != true);
                if (autoLogin && auth.LoggedIn == false) Ui.Enqueue(Login); // not when the state is unknown
            });
        }

        // ================================================================= v0.9.4: activation

        private bool _activationCardShown;
        private bool _activating;
        private bool _autoRequested; // the automatic request is sent once per AutoCAD session at most

        /// <summary>False (and the matching 🔒 card is shown) while this machine may not use the plugin:
        /// no valid licence, or the owner's device list says Disabled / Chờ duyệt / unreachable too long.</summary>
        private bool RequireActivation()
        {
            if (Activation.IsAllowed) return true;
            if (!Activation.IsActivated)
            {
                ShowActivationCard(force: true); // the palette reuses the live card (brings it into view)
                Ui.SetToolStatus(Tr("Cần kích hoạt ClaudeCAD trên máy này trước. ") + Activation.Contact + ".");
            }
            else
            {
                ShowLockedCard();
                Ui.SetToolStatus(Activation.BlockedMessage);
            }
            return false;
        }

        /// <summary>
        /// The activation card. The first time per day on a machine without a licence the request (machine code +
        /// device name) is emailed to the owner by itself — like the installer does — so a copied or .zip install
        /// still reaches the owner.
        /// </summary>
        private void ShowActivationCard(bool force = false)
        {
            if (_activationCardShown && !force) return;
            _activationCardShown = true;
            bool auto = !_autoRequested && Activation.ShouldAutoRequest && Activation.ServiceUrl != null;
            if (auto) _autoRequested = true;
            Ui.AddActivationCard(Activation.MachineCode, Activation.DeviceName, Activation.Contact,
                auto ? Tr("Đang gửi yêu cầu kích hoạt cho chủ plugin...") : Tr("Bấm \"Gửi yêu cầu kích hoạt\" để chủ plugin nhận mã máy qua email, hoặc nhắn mã máy qua Zalo."),
                canCheck: Activation.ServiceUrl != null);
            if (auto) RequestActivation();
        }

        private void RequestActivation()
        {
            Activation.RequestAsync().ContinueWith(t =>
            {
                var (ok, msg) = t.IsFaulted ? (false, Tr("Không gửi được yêu cầu: ") + t.Exception?.GetBaseException().Message) : t.Result;
                Ui.SetActivationStatus(msg, !ok);
                if (ok) Ui.ShowToast(Tr("Đã gửi yêu cầu kích hoạt"), ChatControl.ToastKind.Info, 5);
            });
        }

        private void SubmitActivation(string input)
        {
            if (_activating) return;
            _activating = true;
            Activation.ActivateAsync(input).ContinueWith(t =>
            {
                _activating = false;
                var (ok, msg) = t.IsFaulted ? (false, Tr("Kích hoạt lỗi: ") + t.Exception?.GetBaseException().Message) : t.Result;
                Ui.SetActivationStatus(msg, !ok, ok);
                if (!ok) return;
                Ui.ShowToast(Tr("Đã kích hoạt ClaudeCAD"), ChatControl.ToastKind.Success, 6);
                Ui.Enqueue(() =>
                {
                    StartDeviceWatch();
                    ShowPlan();
                    if (Activation.IsAllowed)
                    {
                        _sidecar.EnsureStarted(); // not started while the machine had no licence
                        ShowWelcome(autoLogin: true); // next step: Claude sign-in (opens by itself when needed)
                    }
                    else
                    {
                        ShowLockedCard();
                        CheckDeviceStatus(manual: false); // an old status.txt may hide a fresh approval
                    }
                });
            });
        }

        /// <summary>
        /// KT-41 (12/11/2026): codes pasted on the 🔒 card or in ⚙ "Dán mã của chủ plugin" by a machine that has a licence
        /// (the CCS1 / CCF1 lines of the owner's no-network email, or all three lines; a key works too). Same path as the
        /// activation card (Activation.ActivateAsync); the answer goes to the box used, and the palette unlocks when the
        /// machine is allowed now.
        /// </summary>
        private void SubmitOfflineCode(string input)
        {
            if (_activating) return;
            _activating = true;
            bool before = Activation.IsAllowed;
            string planBefore = Activation.Plan;
            Activation.ActivateAsync(input).ContinueWith(t =>
            {
                _activating = false;
                var (ok, msg) = t.IsFaulted ? (false, Tr("Không dùng được mã: ") + t.Exception?.GetBaseException().Message) : t.Result;
                NotePlanChange(planBefore);
                bool after = Activation.IsAllowed;
                if (!ok) { Ui.SetCodeStatus(msg, true); return; }
                if (after && !before)
                {
                    Ui.Enqueue(() =>
                    {
                        Ui.RemoveLockedCard();
                        Ui.SetCodeStatus(msg, false);
                        Ui.ShowToast(Tr("ClaudeCAD đã được mở khóa"), ChatControl.ToastKind.Success, 6);
                        StartDeviceWatch();
                        _sidecar.EnsureStarted();
                        ShowWelcome(autoLogin: true);
                    });
                    return;
                }
                Ui.SetCodeStatus(after ? msg : msg + Tr(" Máy vẫn tạm khóa: ") + Activation.BlockedMessage, !after);
            });
        }

        // ================================================================= v0.9.4: device list (Google Sheet of the owner)

        private System.Threading.Timer _deviceTimer;
        private int _deviceChecking;

        /// <summary>🔒 card for a licensed machine the owner locked / has not approved; one live card.</summary>
        private void ShowLockedCard() => Ui.AddLockedCard(Activation.BlockedMessage);

        /// <summary>
        /// Checks the owner's decision now and then every ~6 hours (plus at every AutoCAD start), for activated
        /// machines (lock / unlock) and for machines waiting for approval (Active in the sheet → licence, no key).
        /// </summary>
        private void StartDeviceWatch()
        {
            if (Activation.ServiceUrl == null || _deviceTimer != null) return;
            _deviceTimer = new System.Threading.Timer(_ => CheckDeviceStatus(manual: false), null,
                TimeSpan.FromSeconds(2), TimeSpan.FromHours(6));
        }

        /// <summary>
        /// Asks the activation service for this machine's signed status and locks / unlocks the palette when the
        /// owner's decision changed. manual = the user pressed "Kiểm tra lại" (always report the outcome).
        /// </summary>
        private void CheckDeviceStatus(bool manual)
        {
            if (Activation.ServiceUrl == null) return;
            if (System.Threading.Interlocked.Exchange(ref _deviceChecking, 1) == 1) return;
            bool before = Activation.IsAllowed;
            string planBefore = Activation.Plan;
            Activation.CheckStatusAsync().ContinueWith(t =>
            {
                System.Threading.Interlocked.Exchange(ref _deviceChecking, 0);
                var (ok, msg) = t.IsFaulted
                    ? (false, Tr("Không kiểm tra được trạng thái: ") + t.Exception?.GetBaseException().Message)
                    : t.Result;
                NotePlanChange(planBefore);
                bool after = Activation.IsAllowed;
                if (after == before)
                {
                    if (manual) ShowGateStatus(msg, !ok);
                    return;
                }
                Ui.Enqueue(() =>
                {
                    if (after)
                    {
                        Ui.RemoveLockedCard();
                        Ui.SetActivationStatus(Tr("Chủ plugin đã duyệt máy này — đã kích hoạt."), false, done: true);
                        Ui.ShowToast(Tr("ClaudeCAD đã được mở khóa"), ChatControl.ToastKind.Success, 6);
                        _sidecar.EnsureStarted();
                        ShowWelcome(autoLogin: true);
                    }
                    else
                    {
                        _sidecar.Stop(); // no assistant for a machine the owner locked
                        ShowLockedCard();
                        Ui.SetToolStatus(Activation.BlockedMessage);
                        Ui.ShowToast(Tr("ClaudeCAD đã bị chủ plugin tạm khóa"), ChatControl.ToastKind.Warning, 8);
                    }
                });
            });
        }

        /// <summary>"Gói: …" in the palette; hidden for a build without an activation service (every tool, no plans).</summary>
        private void ShowPlan()
        {
#if BAN_THU_NOI_BO
            bool shown = true; // bản thử nội bộ: always Full, so the plan and the F1 work mode switch always show
#else
            bool shown = !(Activation.ServiceUrl == null || !Activation.IsActivated);
#endif
            Ui.SetPlan(shown ? Activation.PlanLabel : null);
            // F1: the work mode switch, on a Full machine only
            Ui.SetWorkMode(shown && WorkModeLogic.ShowsSwitch(Activation.Plan), WorkModeLogic.Normalize(_settings.WorkMode));
        }

        /// <summary>
        /// After a status check: the owner may have changed the plan in the device list. The palette shows it and the
        /// next message carries the new plan (the assistant restarts with the tools of that plan, same conversation).
        /// </summary>
        private void NotePlanChange(string planBefore)
        {
            var now = Activation.Plan;
            ShowPlan();
            if (now == planBefore || !Activation.IsActivated) return;
            Logger.Info($"service plan changed: {planBefore} -> {now}");
            Ui.ShowToast(Tr("Gói đã đổi sang ") + PlanLogic.Label(now), ChatControl.ToastKind.Info, 8);
            if (!_busy) SchedulePrewarm(); // F4: Claude waits ready with the tools of the new plan
        }

        /// <summary>The answer of a manual check, on whichever 🔒 card is live.</summary>
        private void ShowGateStatus(string msg, bool error)
        {
            if (!Activation.IsActivated) Ui.SetActivationStatus(msg, error);
            // ⚙ "Kiểm tra lại" on a machine in use (KT-41): there is no 🔒 card, the answer is a toast
            else if (Activation.IsAllowed) Ui.ShowToast(msg, error ? ChatControl.ToastKind.Warning : ChatControl.ToastKind.Info, 8);
            else Ui.SetLockedStatus(msg, error);
        }

        // ================================================================= v0.7: version history

        private bool IsVersionDoc(Document d) => d != null && _versionDocs.ContainsKey(d);

        private void RefreshVersions()
        {
            try
            {
                var doc = _transcriptDoc;
                Ui.SetVersions(doc == null ? new List<VersionInfo>() : History.Versions(KeyFor(doc)).List());
            }
            catch (Exception ex) { Logger.Warn("versions list failed: " + ex.Message); }
        }

        private static string VersionBannerText(Document original, VersionInfo v)
        {
            string name = "";
            try { name = Path.GetFileName(original?.Name ?? ""); } catch { }
            return Tr("Đang xem phiên bản lúc {0:HH:mm dd/MM} của {1} — trước lượt \"{2}\". Chỉ xem: sửa ở đây không ảnh hưởng bản vẽ thật.", v.Time, name, v.Label);
        }

        /// <summary>Opens a version copy read-only in its own tab; the real drawing stays as it is.</summary>
        private void OpenVersion(string id)
        {
            var original = _transcriptDoc ?? AcApp.DocumentManager.MdiActiveDocument;
            if (original == null) return;
            if (_busy) { Ui.SetToolStatus(Tr("Đợi lượt hiện tại xong rồi mở phiên bản.")); return; }
            var store = History.Versions(KeyFor(original));
            var v = store.List().FirstOrDefault(x => x.Id == id);
            if (v == null) { Ui.AddNote(Tr("Phiên bản này không còn (đã bị xóa khi vượt quá 10 bản)."), true); RefreshVersions(); return; }
            var file = store.FileOf(v);
            // already open → just switch to it
            foreach (var kv in _versionDocs)
                if (kv.Value.info.Id == id && !kv.Key.IsDisposed) { AcApp.DocumentManager.MdiActiveDocument = kv.Key; return; }
            _openingVersion = (original, v);
            try
            {
                var vdoc = DocumentCollectionExtension.Open(AcApp.DocumentManager, file, true);
                if (vdoc != null && !_versionDocs.ContainsKey(vdoc)) _versionDocs[vdoc] = (original, v);
                if (vdoc != null) Ui.ShowVersionBanner(VersionBannerText(original, v));
            }
            catch (Exception ex)
            {
                Logger.Error("open version failed", ex);
                Ui.AddErrorCard(Tr("Không mở được phiên bản: ") + ex.Message, false);
            }
            finally
            {
                _openingVersion = null;
            }
        }

        /// <summary>"Đóng — về bản hiện tại": closes every version tab (discarding) and returns to the drawing.</summary>
        private void CloseVersions()
        {
            Document back = null;
            foreach (var kv in _versionDocs.ToList())
            {
                back = back ?? kv.Value.original;
                try { if (!kv.Key.IsDisposed) kv.Key.CloseAndDiscard(); }
                catch (Exception ex) { Logger.Warn("closing version tab failed: " + ex.Message); }
            }
            _versionDocs.Clear();
            Ui.HideVersionBanner();
            try { if (back != null && !back.IsDisposed) AcApp.DocumentManager.MdiActiveDocument = back; } catch { }
        }

        private void OpenVersionsFolder()
        {
            var doc = _transcriptDoc;
            var dir = doc == null ? DrawingHistory.VersionsRoot : History.Versions(KeyFor(doc)).Dir;
            Directory.CreateDirectory(dir);
            Process.Start("explorer.exe", "\"" + dir + "\"");
        }

        // ================================================================= export (18)

        private void Export()
        {
            if (_transcript == null || _transcript.Entries.Count == 0) { Ui.SetToolStatus(Tr("Chưa có gì để xuất.")); return; }
            var name = Path.GetFileNameWithoutExtension(string.IsNullOrEmpty(_transcript.DrawingName) ? "ClaudeCAD" : _transcript.DrawingName);
            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Title = Tr("Xuất cuộc chat"),
                FileName = name + "-chat.md",
                Filter = Tr("Markdown (*.md)|*.md|Văn bản (*.txt)|*.txt"),
                InitialDirectory = SafeDir(_transcriptDoc),
            };
            if (dlg.ShowDialog() != true) return;
            File.WriteAllText(dlg.FileName, _transcript.ToMarkdown(), new UTF8Encoding(false));
            Ui.SetToolStatus(Tr("Đã xuất: ") + dlg.FileName);
        }

        private static string SafeDir(Document d)
        {
            try
            {
                if (d != null && d.IsNamedDrawing) return Path.GetDirectoryName(d.Name);
            }
            catch { }
            return Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        }

        // ================================================================= ITurnHost

        public Document ResolveDocument()
        {
            lock (_gate)
            {
                if (!_busy)
                    throw new FatalToolException("This chat turn has already ended (stopped, timed out or disconnected). Do not continue; wait for the user's next message.");
                if (_turnInvalidReason != null) throw new FatalToolException(_turnInvalidReason);
                var active = AcApp.DocumentManager.MdiActiveDocument;
                if (_turnDoc == null) _turnDoc = active;
                if (_turnDoc == null || _turnDoc.IsDisposed)
                    throw new FatalToolException("No drawing is open in AutoCAD. Stop and ask the user to open or create a drawing.");
                if (active != _turnDoc)
                    throw new FatalToolException("The user switched to another drawing during this turn. Stop now and tell the user; do not retry.");
                return _turnDoc;
            }
        }

        /// <summary>"Chỉ xem" of the drawing whose chat is shown (the turn's drawing).</summary>
        public bool ReadOnly => _transcript?.ReadOnly == true;

        public void RecordCall(string tool, Dictionary<string, object> parameters, object result) => _recorder.Record(tool, parameters, result);

        /// <summary>
        /// Service plan the tools are checked against: the machine's plan (Activation.Plan), narrowed on a Full machine to
        /// the work mode the running turn was sent with (F1). A macro does not use Claude: it runs with the whole plan.
        /// </summary>
        public string Plan => _macroRunning ? Activation.Plan : WorkModeLogic.EffectivePlan(Activation.Plan, _turnWorkMode ?? _settings.WorkMode);

        /// <summary>F1: "2d" / "3d" while a Full machine's chat is limited to that mode, else null (ITurnHost.WorkMode).</summary>
        /// <summary>Nâng cấp đợt F5 (ITurnHost): a macro replay runs (the overwrite cards are not shown there).</summary>
        public bool MacroRunning => _macroRunning;

        public string WorkMode => _macroRunning ? null : WorkModeLogic.Limiting(Activation.Plan, _turnWorkMode ?? _settings.WorkMode);

        public string PlanContact => Activation.Contact;

        /// <summary>Added during this turn / macro run, from the "Thêm · Sửa · Xóa" tracker (entities of the turn's drawing).</summary>
        public bool CreatedThisTurn(string handle) => _busy && _changes.WasAdded(handle);

        /// <summary>First change of a chat turn: keep a copy of the drawing as it was (every 30 min max).</summary>
        public void BeforeWrite(Document doc)
        {
            if (_versionChecked || !_settings.Versions || doc == null) return;
            _versionChecked = true;
            try
            {
                var v = History.MaybeSaveVersion(doc, KeyFor(doc), _turnLabel);
                if (v != null)
                {
                    Ui.ShowToast(Tr("Đã lưu phiên bản {0:HH:mm} trước khi sửa — xem bằng nút Phiên bản.", v.Time), ChatControl.ToastKind.Success);
                    if (doc == _transcriptDoc) RefreshVersions();
                }
            }
            catch (Exception ex)
            {
                Logger.Error("version copy failed", ex);
                Ui.ShowToast(Tr("Không lưu được phiên bản trước khi sửa: ") + ex.Message, ChatControl.ToastKind.Warning, 8); // the status line is cleared when the turn ends
            }
        }

        // ================================================================= IPC events

        private void OnConnected()
        {
            _restartExpected = false;
            _restartingUntil = DateTime.MinValue;
            if (_wasDisconnected) Ui.ShowToast(Tr("Đã kết nối lại với trợ lý."), ChatControl.ToastKind.Success);
            _wasDisconnected = false;
            Ui.SetConnection(Tr("Đã kết nối, đang khởi tạo phiên..."), true);
            if (!_busy) StatusTray.Set(StatusTray.State.Ready);
            // a (re)started sidecar knows nothing: restore this drawing's conversation and the chosen model
            SendSwitchSession();
            SendOptions();
        }

        private void OnMessage(Dictionary<string, object> msg)
        {
            string type = msg.TryGetValue("type", out var t) ? t as string : null;
            switch (type)
            {
                case "tool_call":
                    HandleToolCall(msg);
                    break;
                case "agent_text":
                    if (_busy)
                    {
                        var d = msg.TryGetValue("delta", out var dv) ? dv as string : "";
                        if (string.IsNullOrEmpty(d)) break;
                        string toUi;
                        lock (_gate)
                        {
                            if (!_busy) break;
                            // a new text block after a tool call starts a new paragraph
                            toUi = _textBreak && _assistantText.Length > 0 ? "\n\n" + d : d;
                            _textBreak = false;
                            _assistantText.Append(toUi);
                        }
                        Ui.AppendAssistant(toUi);
                    }
                    break;
                case "agent_text_end":
                    _textBreak = true;
                    break;
                case "tool_status":
                    HandleToolStatus(msg);
                    break;
                case "turn_end":
                    {
                        string tid = msg.TryGetValue("turn_id", out var tv0) ? tv0 as string : null;
                        if (_macroRunning) { Logger.Info("turn_end ignored: a macro is running"); break; }
                        if (tid != null && tid != "t-" + _turnSeq.ToString(CultureInfo.InvariantCulture)) { Logger.Info($"late turn_end {tid} ignored"); break; }
                        string err = msg.TryGetValue("error", out var e) ? e as string : null;
                        var usage = msg.TryGetValue("usage", out var u) ? u as Dictionary<string, object> : null;
                        bool cancelled = msg.TryGetValue("cancelled", out var c) && c is bool cb && cb;
                        _turnCancelled = cancelled;
                        if (cancelled && string.IsNullOrEmpty(err)) Ui.AddNote(Tr("Đã dừng lượt."));
                        EndTurn(string.IsNullOrEmpty(err) ? null : Tr("Lượt bị lỗi: ") + err, true, usage);
                        break;
                    }
                case "agent_error":
                    {
                        var m = msg.TryGetValue("message", out var mv) ? mv as string : "?";
                        var code = msg.TryGetValue("code", out var cv0) ? cv0 as string : null;
                        if (code == "rate_limit" || code == "billing_error")
                        {
                            _limitHitTurn = _turnSeq;
                            int turn = _turnSeq;
                            // the SDK's rate_limit event (with the reset time) often comes right after this error:
                            // wait a moment so the one card shows the time and offers "Tự gửi lại"
                            int gen = _chatGen;
                            if (code == "rate_limit") Task.Delay(700).ContinueWith(_ => Ui.Enqueue(() => { if (gen == _chatGen) ShowLimitCard(code, turn); }));
                            else Ui.Enqueue(() => { if (gen == _chatGen) ShowLimitCard(code, turn); });
                            if (_busy) _lastError = null; // the limit card replaces the generic error card
                            break;
                        }
                        if (code == "authentication_failed" || code == "oauth_org_not_allowed")
                        {
                            Ui.AddLoginCard(m); // one button instead of terminal instructions
                            _trayAttention = Tr("chưa đăng nhập Claude");
                            if (_busy) _lastError = null;
                            break;
                        }
                        if (_busy)
                        {
                            _lastError = m; // becomes a "Thử lại" card if the turn ends without a reply
                            Ui.AddNote(m, true);
                        }
                        else Ui.AddErrorCard(m, _lastPayload != null);
                        break;
                    }
                case "confirm_request":
                    {
                        string id = msg.TryGetValue("id", out var iv) ? iv as string : "";
                        string text = msg.TryGetValue("text", out var tv) ? tv as string : "";
                        int? count = msg.TryGetValue("count", out var cv) && cv is double cd ? (int)cd : (int?)null;
                        var hs = msg.TryGetValue("handles", out var hv) && hv is List<object> hl ? hl.OfType<string>().ToList() : null;
                        _turnAsked = true;
                        lock (_gate) { _confirmHandles[id ?? ""] = hs ?? new List<string>(); _openConfirmId = id ?? ""; } // Sửa KTJ-09 / 17: the files of a card the user refuses
                        Ui.AddConfirmCard(id, text, count, hs);
                        _trayAttention = Tr("cần cậu xác nhận");
                        Ui.Enqueue(() => _transcript?.Entries.Add(new ChatEntry { Role = "note", Text = Tr("Xác nhận: ") + text }));
                        break;
                    }
                case "session_info":
                    {
                        var sid = msg.TryGetValue("session_id", out var sv) ? sv as string : null;
                        Ui.Enqueue(() =>
                        {
                            if (_transcript != null && !string.IsNullOrEmpty(sid) && sid != _transcript.SessionId)
                            {
                                _transcript.SessionId = sid;
                                SaveTranscript();
                            }
                        });
                        break;
                    }
                case "rate_limit":
                    {
                        string status = msg.TryGetValue("status", out var st) ? st as string : "";
                        double util = msg.TryGetValue("utilization", out var uv) && uv is double ud ? ud : -1;
                        string kind = msg.TryGetValue("limit_type", out var kv) ? kv as string : "";
                        string reset = msg.TryGetValue("resets_at", out var rv) && rv is double rd
                            ? DateTimeOffset.FromUnixTimeSeconds((long)rd).LocalDateTime.ToString("HH:mm dd/MM", CultureInfo.InvariantCulture) : "";
                        string label = LimitLabel(kind);
                        // the allowance has its own row now (the meter): the token line stays short
                        // The bar only appears once there is something worth watching (half the allowance used).
                        Ui.SetUsageMeter(label, status == "allowed" && util < 0.5 ? -1 : util, reset);
                        _rateStatus = status ?? "";
                        _rateUtil = util;
                        _rateKind = kind ?? "";
                        _rateResetsAt = msg.TryGetValue("resets_at", out var rv2) && rv2 is double rd2 ? DateTimeOffset.FromUnixTimeSeconds((long)rd2).LocalDateTime : (DateTime?)null;
                        if (status == "rejected")
                        {
                            if (_busy) _limitHitTurn = _turnSeq;
                            int turn = _turnSeq;
                            int gen = _chatGen;
                            Ui.Enqueue(() => { if (gen == _chatGen) ShowLimitCard(null, turn); });
                        }
                        else if (status == "allowed_warning" || util >= 0.8)
                        {
                            // once per limit window: "sắp hết hạn mức"
                            var key = (kind ?? "") + "|" + reset;
                            if (key != _rateWarnedKey)
                            {
                                _rateWarnedKey = key;
                                Ui.ShowToast(Tr("Sắp hết {0}: đã dùng {1}{2}. Ưu tiên việc quan trọng, hoặc chọn model nhẹ hơn trong Cài đặt.", label, (util >= 0 ? $"{util * 100:0}%" : Tr("phần lớn")), (reset.Length > 0 ? Tr(", làm mới lúc {0}", reset) : "")), ChatControl.ToastKind.Warning, 9);
                            }
                        }
                        break;
                    }
                case "options":
                    {
                        var model = msg.TryGetValue("model", out var mv) ? mv as string : null;
                        if (!string.IsNullOrEmpty(model)) Ui.SetConnection(Tr("Đã kết nối · ") + PaletteSettings.ModelLabel(model), true);
                        break;
                    }
                case "ready":
                    {
                        string info = msg.TryGetValue("info", out var i) ? i as string : null;
                        if (!string.IsNullOrEmpty(info)) _readyInfo = info;
                        Ui.SetConnection(Tr("Đã kết nối") + (string.IsNullOrEmpty(info) ? "" : " · " + Tr(info)), true); // KTP-06: "sidecar sẵn sàng" is sent before the assistant knows the language
                        SchedulePrewarm(); // F4: the assistant (re)started: have Claude ready for the first message
                        ForgetPlanCards(); // KTI-36: a restarted assistant counts its card ids from 1 again
                        break;
                    }
                case "skills_reloaded":
                    {
                        var names = msg.TryGetValue("skills", out var sk) && sk is List<object> sl ? sl.OfType<string>().ToList() : new List<string>();
                        Logger.Info("sidecar skills: " + string.Join(", ", names));
                        Ui.SetToolStatus(Tr("Claude sẽ dùng {0} skill: {1}", names.Count, string.Join(", ", names)));
                        break;
                    }
                case "session_reset":
                    Ui.SetConnection(Tr("Đã kết nối · phiên mới"), true);
                    break;
                case "suggestions":
                    {
                        var items = msg.TryGetValue("items", out var iv) && iv is List<object> il ? il.OfType<string>().ToList() : new List<string>();
                        string source = msg.TryGetValue("source", out var sv) ? sv as string : "tool";
                        if (!_settings.Suggestions || items.Count == 0) break;
                        lock (_gate)
                        {
                            if (_busy)
                            {
                                // shown when the turn ends; a late SDK prediction of an older turn is dropped
                                if (source != "sdk") _turnSuggestions.AddRange(items);
                                break;
                            }
                        }
                        Ui.AddSuggestions(items);
                        break;
                    }
                case "plan_request":
                    {
                        string id = msg.TryGetValue("id", out var iv) ? iv as string : "";
                        string summary = msg.TryGetValue("summary", out var sv) ? sv as string : "";
                        var steps = msg.TryGetValue("steps", out var stv) && stv is List<object> sl ? sl.OfType<string>().ToList() : new List<string>();
                        // nâng cấp đợt I3: the parameter table; the plugin fills the source of each catalog number (ParamPlan.Resolve)
                        var rows = PlanRows(msg, WorkModeLogic.EffectivePlan(Activation.Plan, _turnWorkMode)); // Test & sửa I3: only this plan's numbers
                        ShowPlanCard(id, summary, steps, rows);
                        break;
                    }
                case "param_plan_approved":
                    // nâng cấp đợt I4: the assistant found the user's typed answer a yes to the parameter plan card (its typed-confirmation rules).
                    // KTJ-06: a card whose boxes the user changed is approved only by its button (a typed yes would run the old numbers)
                    // KTJ-15: the card's boxes were changed: the typed yes takes the changed numbers, as the button would
                    if (Ui.PlanCardEdited(_planCards.Latest))
                    {
                        var typedEdits = Ui.TakeTypedEdits(_planCards.Latest);
                        if (typedEdits == null)
                        {
                            Ui.AddNote(Tr("Có số trên thẻ không dùng được: sửa ô tô đỏ rồi bấm Làm theo kế hoạch."));
                            break;
                        }
                        var changedTyped = ParamPlan.ApplyEdits(typedEdits);
                        SaveEditsForLater(typedEdits);
                        if (changedTyped.Count > 0) Ui.AddNote(Tr("Dùng số cậu đã sửa trên thẻ: ") + string.Join("; ", changedTyped.Select(e => e.Name + " = " + e.Text)) + ".");
                    }
                    ParamPlan.ApproveTyped();
                    break;
                case "progress":
                    {
                        // report_progress: the step Claude starts now; the steps are those of the approved plan unless sent
                        int step = msg.TryGetValue("step", out var stv) ? Convert.ToInt32(stv, CultureInfo.InvariantCulture) : 0;
                        var sent = msg.TryGetValue("steps", out var slv) && slv is List<object> sl2 ? sl2.OfType<string>().ToList() : null;
                        string note = msg.TryGetValue("note", out var nv2) ? nv2 as string : null;
                        List<string> steps;
                        lock (_gate)
                        {
                            if (!_busy) break;
                            if (sent != null && sent.Count > 0) _progressSteps = sent;
                            steps = _progressSteps;
                        }
                        if (steps != null && step > 0) Ui.SetProgress(steps, step, note);
                        break;
                    }
                case "skill_draft":
                    {
                        string name = msg.TryGetValue("name", out var nv) ? nv as string : "";
                        string description = msg.TryGetValue("description", out var dv) ? dv as string : "";
                        string content = msg.TryGetValue("content", out var cv) ? cv as string : "";
                        Ui.Enqueue(() => Guard("skill draft", () => ShowSkillDraft(name, description, content)));
                        break;
                    }
                default:
                    Logger.Warn("IPC unknown message type: " + (type ?? "(none)"));
                    break;
            }
        }

        private async void HandleToolCall(Dictionary<string, object> msg)
        {
            try
            {
                var response = await _dispatcher.HandleAsync(msg).ConfigureAwait(false);
                await _ipc.SendAsync(response).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                Logger.Error("HandleToolCall crashed", ex); // HandleAsync never throws; belt and braces
            }
        }

        private void HandleToolStatus(Dictionary<string, object> msg)
        {
            if (!_busy) return; // late status after Stop / New chat
            string tool = msg.TryGetValue("tool", out var t) ? t as string : "";
            string state = msg.TryGetValue("state", out var s) ? s as string : "";
            var entry = new ToolLogEntry
            {
                Tool = tool,
                State = state,
                Ms = msg.TryGetValue("ms", out var ms) && ms is double d ? (long)d : 0,
                Summary = msg.TryGetValue("summary", out var sm) ? sm as string : null,
                Error = msg.TryGetValue("error", out var er) ? er as string : null,
            };
            if (msg.TryGetValue("handles", out var hv) && hv is List<object> hl && state == "done")
                lock (_gate) foreach (var h in hl.OfType<string>()) _turnHandles.Add(h);
            lock (_gate)
            {
                var a = _assistant;
                if (a != null)
                {
                    // nâng cấp đợt G4: a running status with a summary (render progress) updates the running row
                    int idx = state == "running" && entry.Summary == null ? -1 : a.Tools.FindIndex(x => x.State == "running" && x.Tool == tool);
                    if (idx >= 0) a.Tools[idx] = entry; else a.Tools.Add(entry);
                }
            }
            Ui.UpdateTool(entry);
            string label = ToolLabels.Describe(tool);
            switch (state)
            {
                case "running": Ui.SetToolStatus(label + (string.IsNullOrEmpty(entry.Summary) ? "..." : ": " + entry.Summary)); break;
                case "done": Ui.SetToolStatus("✓ " + label); break;
                case "error": Ui.SetToolStatus("⚠ " + label + Tr(" lỗi")); break;
            }
        }

        private volatile bool _restartExpected;

        /// <summary>Restart asked by the user (sign-in, API key, CLAUDECHATRESTART): no "Mất kết nối" warning for it.</summary>
        private DateTime _restartingUntil = DateTime.MinValue;

        private void RestartSidecarQuietly()
        {
            ForgetAccountStatus(); // every restart follows a sign-in / sign-out / API key change
            // no assistant on a machine without a licence, or one the owner has not allowed (it starts on activation / unlock)
            if (!Activation.IsAllowed) return;
            _restartExpected = true;
            _restartingUntil = DateTime.UtcNow.AddSeconds(20); // until the new assistant connects (OnConnected)
            // stopping the old processes waits up to a few seconds: not on AutoCAD's / the palette's thread
            Task.Run(() =>
            {
                try { _sidecar.Restart(); }
                catch (Exception ex) { Logger.Error("sidecar restart failed", ex); }
            });
        }

        private void OnDisconnected(string reason)
        {
            bool expected = _restartExpected;
            _restartExpected = false;
            if (!_wasDisconnected && !expected) Ui.ShowToast(Tr("Mất kết nối với trợ lý — đang thử kết nối lại..."), ChatControl.ToastKind.Warning, 6);
            _wasDisconnected = true;
            if (_busy && !_macroRunning) EndTurn(Tr("Mất kết nối với trợ lý giữa lượt; lượt này đã dừng. Lịch sử chat vẫn giữ nguyên."), true);
            Ui.SetConnection(Tr("Mất kết nối với trợ lý..."), false);
            StatusTray.Set(StatusTray.State.Offline, Tr("mất kết nối với trợ lý"));
        }

        private void OnSidecarState(SidecarState state, string message)
        {
            bool ok = state == SidecarState.Running || state == SidecarState.Starting;
            if (!_ipc.IsConnected || !ok) Ui.SetConnection(message, ok);
            if (state == SidecarState.Restarting || state == SidecarState.Failed) Ui.AddNote(message, state == SidecarState.Failed);
        }

        // ================================================================= document events

        private void OnDocumentToBeDestroyed(object sender, DocumentCollectionEventArgs e) => Quiet("drawing closing", () => OnDocumentToBeDestroyedCore(sender, e));

        private void OnDocumentToBeDestroyedCore(object sender, DocumentCollectionEventArgs e)
        {
            bool cancel = false;
            lock (_gate)
            {
                if (_busy && e.Document == _turnDoc)
                {
                    _turnInvalidReason = "The drawing was closed during this turn. Stop now and tell the user.";
                    cancel = true;
                }
            }
            Undo.Abandon(e.Document);
            Interaction.Unwatch(e.Document);
            if (_versionDocs.Remove(e.Document) && _versionDocs.Count == 0) Ui.HideVersionBanner();
            _watchedDocs.Remove(e.Document);
            if (e.Document == _transcriptDoc) { SaveTranscript(); _transcriptDoc = null; }
            if (cancel)
            {
                _ipc.Send(new Dictionary<string, object> { ["type"] = "cancel" });
                Ui.AddNote(Tr("Bản vẽ bị đóng giữa lượt — đã dừng."), true);
            }
        }

        private void OnDocumentActivated(object sender, DocumentCollectionEventArgs e) => Quiet("drawing activated", () => OnDocumentActivatedCore(sender, e));

        private void OnDocumentActivatedCore(object sender, DocumentCollectionEventArgs e)
        {
            // Test & sửa H5: batch_files brings each drawing it prints to the front, then back: not the user switching drawings
            if (_busy && e.Document != null && BatchDocSwitches.IsRuns(e.Document, DocPath(e.Document))) return;
            // an old version opened from the palette: no chat of its own
            if (_openingVersion.HasValue && e.Document != null && !_versionDocs.ContainsKey(e.Document) && e.Document != _transcriptDoc)
            {
                _versionDocs[e.Document] = _openingVersion.Value;
                _openingVersion = null;
            }
            bool isVersion = e.Document != null && _versionDocs.ContainsKey(e.Document);
            if (isVersion) { var vd = _versionDocs[e.Document]; Ui.ShowVersionBanner(VersionBannerText(vd.original, vd.info)); }
            else if (_versionDocs.Count > 0) Ui.HideVersionBanner();
            bool cancel = false;
            lock (_gate)
            {
                if (_busy && _turnDoc != null && e.Document != _turnDoc && _turnInvalidReason == null)
                {
                    _turnInvalidReason = "The user switched to another drawing during this turn. Stop now and tell the user; do not retry.";
                    cancel = true;
                }
            }
            if (cancel)
            {
                _ipc.Send(new Dictionary<string, object> { ["type"] = "cancel" });
                Ui.AddNote(Tr("Cậu đã chuyển sang bản vẽ khác giữa lượt — đã dừng lượt để an toàn."), true);
                _pendingSwitch = true;
                return;
            }
            if (isVersion || !_started || e.Document == _transcriptDoc) return; // a version tab has no chat of its own
            if (_busy) { _pendingSwitch = true; return; }
            WatchDoc(e.Document);
            LoadTranscriptFor(e.Document);
        }

        // ================================================================= helpers

        // AutoCAD events (drawing switched / closed, command ended, object changed, variable changed, selection):
        // an exception escaping into AutoCAD's native caller shows "Fatal error" and closes AutoCAD. Logged only
        // (no note: some of them fire hundreds of times per command).
        private void Quiet(string what, Action a)
        {
            try { a(); }
            catch (Exception ex) { Logger.Error("AutoCAD event handler failed: " + what, ex); }
        }

        private void OnDocumentCreated(object sender, DocumentCollectionEventArgs e) => Quiet("drawing created", () => WatchDoc(e.Document));
        private void OnSelectionPicked(PickedSelection sel) => Quiet("selection", () => { _selection = sel; Ui.SetSelectionChip(sel, true); _palette.FocusInput(); });
        private void OnImpliedSelection(PickedSelection sel) => Quiet("implied selection", () => { if (!_busy) { _selection = sel; Ui.SetSelectionChip(sel, false); } });
        private void OnPointsPicked(List<Autodesk.AutoCAD.Geometry.Point3d> pts) => Quiet("points", () => { Ui.InsertAtCaret(Interaction.FormatPoints(pts)); _palette.FocusInput(); });

        private void Guard(string what, Action a)
        {
            try
            {
                a();
            }
            catch (Exception ex)
            {
                Logger.Error("palette action failed: " + what, ex);
                try { Ui.AddNote(Tr("Lỗi nội bộ ({0}): {1}. Xem log bằng lệnh CLAUDECHATLOG.", what, ex.Message), true); } catch { }
            }
        }

        private static string DocPath(Document d)
        {
            try { return d?.Name; } catch { return null; }
        }

        private static string SafeDocName(Document d)
        {
            try { return d == null ? "" : Path.GetFileName(d.Name); } catch { return ""; }
        }

        public void Dispose()
        {
            try
            {
                _prewarmTimer?.Dispose();
                SaveTranscript();
                _settings.Save();
                var dm = AcApp.DocumentManager;
                dm.DocumentToBeDestroyed -= OnDocumentToBeDestroyed;
                dm.DocumentActivated -= OnDocumentActivated;
                dm.DocumentCreated -= OnDocumentCreated;
                AcApp.SystemVariableChanged -= OnSystemVariableChanged;
                AcadTheme.Unsubscribe();
                Interaction.SelectionPicked -= OnSelectionPicked;
                Interaction.ImpliedSelectionChanged -= OnImpliedSelection;
                Interaction.PointsPicked -= OnPointsPicked;
                foreach (var d in _watchedDocs.ToList())
                {
                    try { d.CommandEnded -= OnCommandEnded; d.CommandCancelled -= OnCommandEnded; d.CommandFailed -= OnCommandEnded; } catch { }
                    Interaction.Unwatch(d);
                }
                DrawingHistory.Instance.ObjectChanged -= OnDbChanged;
                Notifier.Dispose();
                _skillWatcher?.Dispose();
                lock (_skillDebounceLock)
                {
                    _disposed = true;
                    _skillDebounce?.Dispose();
                    _skillDebounce = null;
                }
                _autoRetryTimer?.Dispose();
                _deviceTimer?.Dispose();
            }
            catch { }
            _sidecar.Dispose();
            _ipc.Dispose();
        }
    }
}

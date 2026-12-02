using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using ClaudeCAD.Plugin.Core;
using AcException = Autodesk.AutoCAD.Runtime.Exception;
using AcErrorStatus = Autodesk.AutoCAD.Runtime.ErrorStatus;

namespace ClaudeCAD.Plugin.Drawing
{
    public delegate object ToolHandler(ToolContext ctx, Params p);

    public sealed class ToolDef
    {
        public string Name { get; }
        /// <summary>Writes need DocumentLock + undo group; reads run lock-free.</summary>
        public bool Writes { get; }
        public ToolHandler Handler { get; }
        /// <summary>Handlers that drive AutoCAD outside a transaction (zoom, save, undo...).</summary>
        public bool NoTransaction { get; }
        /// <summary>Not allowed inside batch_execute.</summary>
        public bool BatchForbidden { get; }
        /// <summary>Runs without a document or turn (diagnostics); the handler receives ctx = null.</summary>
        public bool NoDocument { get; }
        /// <summary>A write tool that only reads with these params (build_3d_from_plan dry_run): no version copy, no undo group, not recorded.</summary>
        public Func<Params, bool> ReadsWhen { get; }

        /// <summary>Whether this call changes the drawing (Writes, unless ReadsWhen says this call only reads).</summary>
        public bool WritesFor(Params p) => Writes && !(ReadsWhen != null && p != null && ReadsWhen(p));

        public ToolDef(string name, bool writes, ToolHandler handler, bool noTransaction = false, bool batchForbidden = false, bool noDocument = false, Func<Params, bool> readsWhen = null)
        {
            ReadsWhen = readsWhen;
            Name = name;
            Writes = writes;
            Handler = handler;
            NoTransaction = noTransaction || noDocument;
            BatchForbidden = batchForbidden || noTransaction || noDocument;
            NoDocument = noDocument;
        }
    }

    /// <summary>Supplied by the chat controller: which drawing the current turn works on.</summary>
    public interface ITurnHost
    {
        /// <summary>Returns the drawing of the current turn or throws ToolException (ACAD_ERROR).</summary>
        Document ResolveDocument();
        UndoScope Undo { get; }
        /// <summary>"Chỉ xem" is on for the drawing of the turn: every write is refused.</summary>
        bool ReadOnly { get; }
        /// <summary>A successful drawing call of the turn (for "Lưu thành macro").</summary>
        void RecordCall(string tool, Dictionary<string, object> parameters, object result);
        /// <summary>Right before the first change of the turn (version history copy).</summary>
        void BeforeWrite(Document doc);
        /// <summary>Service plan of this machine: "2d", "3d" or "2d3d" (PlanLogic). Tools outside it are refused.</summary>
        string Plan { get; }
        /// <summary>Who opens a bigger plan (shown to Claude in the NOT_IN_PLAN error).</summary>
        string PlanContact { get; }
        /// <summary>
        /// Nâng cấp đợt F1: the work mode ("2d" / "3d") a Full machine's chat is limited to, null when nothing is limited.
        /// Plan is then that mode's plan, and a refused tool says "switch the mode", never "buy a plan".
        /// </summary>
        string WorkMode { get; }
        /// <summary>Nâng cấp đợt F5: a macro is being replayed (no card can be answered: the old overwrite rules apply).</summary>
        bool MacroRunning { get; }
        /// <summary>The entity was added during the running turn or macro (explode_entities: such a 3D solid needs no yes).</summary>
        bool CreatedThisTurn(string handle);
        /// <summary>Nâng cấp đợt I4: ⚙ "Luôn hỏi kế hoạch thông số" is on (a call with unapproved default numbers is stopped).</summary>
        bool ParamPlanOn { get; }
        /// <summary>Nâng cấp đợt I4: shows the parameter plan card the plugin made for a stopped call (main thread).</summary>
        void ShowParamPlan(string tool, List<ParamPlan.CardRow> rows);
    }

    /// <summary>
    /// Maps tool names to handlers (spec §4). Validates, marshals to the main
    /// thread, wraps each request in exactly one transaction, converts every
    /// exception into an error envelope — nothing may escape into AutoCAD.
    /// </summary>
    public sealed class ToolDispatcher
    {
        public const int MaxBatchCalls = 500;

        /// <summary>Writes still allowed in "Chỉ xem" mode (they only change the view).</summary>
        public static readonly HashSet<string> ReadOnlyAllowed = new HashSet<string>(StringComparer.Ordinal) { "zoom_extents", "zoom_window", "set_view_3d", "set_visual_style" };

        public const string ReadOnlyMessage =
            "The user turned on \"Chỉ xem\" (read-only) for this drawing: you may only read, measure, look at and explain it. " +
            "Do not try other tools to change it; tell the user in the user\'s language that you did not change anything and that they can turn off \"Chỉ xem\" (🔒 in the palette) if they want changes.";

        // batch calls that succeeded; recorded only when the whole batch committed (main thread only)
        private readonly List<(string tool, Dictionary<string, object> p, object result)> _pendingRecords = new List<(string, Dictionary<string, object>, object)>();

        private readonly Dictionary<string, ToolDef> _tools = new Dictionary<string, ToolDef>(StringComparer.Ordinal);
        private readonly ITurnHost _host;

        public ToolDispatcher(ITurnHost host)
        {
            _host = host;
        }

        public void Register(string name, bool writes, ToolHandler handler) =>
            _tools[name] = new ToolDef(name, writes, handler);

        public void Register(ToolDef def) => _tools[def.Name] = def;

        public bool TryGet(string name, out ToolDef def) => _tools.TryGetValue(name, out def);

        public IReadOnlyCollection<string> ToolNames => _tools.Keys.ToList();

        /// <summary>Service plan of this machine (match_properties leaves text / dimension properties out without 2D).</summary>
        public string Plan => _host?.Plan;
        /// <summary>F1 (Test & sửa): "2d" / "3d" while a Full machine's chat is limited to that work mode, else null.</summary>
        public string WorkMode => _host?.WorkMode;
        /// <summary>Nâng cấp đợt F5: a macro is being replayed (ITurnHost.MacroRunning).</summary>
        public bool MacroRunning => _host?.MacroRunning == true;

        /// <summary>Nâng cấp đợt G4: "Chỉ xem" is on for the drawing of the turn (a render then changes no setting of the drawing).</summary>
        public bool ReadOnlyTurn => _host?.ReadOnly == true;

        // -------------------------------------------------------------- entry point

        /// <summary>Handles one tool_call message and returns the response envelope. Never throws.</summary>
        public async Task<Dictionary<string, object>> HandleAsync(Dictionary<string, object> msg)
        {
            string id = msg.TryGetValue("id", out var idv) ? idv as string : null;
            string tool = msg.TryGetValue("tool", out var tv) ? tv as string : null;
            var sw = Stopwatch.StartNew();
            try
            {
                if (string.IsNullOrEmpty(id)) throw ToolException.Invalid("tool_call without 'id'.");
                if (string.IsNullOrEmpty(tool)) throw ToolException.Invalid("tool_call without 'tool' name.");
                if (!_tools.TryGetValue(tool, out var def))
                    throw ToolException.Invalid($"Unknown tool '{tool}'. Available tools: {string.Join(", ", _tools.Keys.OrderBy(k => k))}.");
                RequireInPlan(tool);

                var paramsObj = msg.TryGetValue("params", out var pv) ? pv : null;
                if (paramsObj != null && !(paramsObj is Dictionary<string, object>))
                    throw ToolException.Invalid($"{tool}: 'params' must be a JSON object.");
                RequireParamsInPlan(tool, paramsObj as Dictionary<string, object>);
                // nâng cấp đợt F1: a macro call carries the UCS it was recorded in ("world" for older macros)
                var pd = paramsObj as Dictionary<string, object>;
                ParamPlan.RefuseMacroKeys(MacroRunning, pd, tool); // KTI-10
                UcsFrame fixedFrame = null;
                CompanyStandard macroNumbers = null;
                if (pd != null && (pd.ContainsKey(UcsLogic.MacroKey) || pd.ContainsKey(CompanyNumbers.MacroKey)))
                {
                    pd = new Dictionary<string, object>(pd);
                    fixedFrame = UcsLogic.TakeMacroFrame(pd);
                    macroNumbers = CompanyNumbers.TakeMacroNumbers(pd); // Test & sửa I3: a macro call replays its recorded numbers
                }
                var p = new Params(tool, pd);

                // nâng cấp đợt I1 / Test & sửa I1: the company standard is taken once for the call (CompanyNumbers.Pin), and the
                // "theo bộ chuẩn …" note of the tools whose numbers it sets is made from that same standard
                var result = await MainThread.InvokeAsync(() =>
                {
                    // nâng cấp đợt I4: an approved plan card's numbers are read through an overlay of the standard in use (a macro replays its own)
                    var overlay = macroNumbers == null && !MacroRunning ? ParamPlan.Overlay() : null; // a replay keeps its recorded numbers (người rà I4, điểm 2)
                    using (macroNumbers != null ? CompanyNumbers.PinWith(macroNumbers) : overlay != null ? CompanyNumbers.PinWith(overlay) : CompanyNumbers.Pin())
                    {
                        GateParamPlan(def, tool, p); // nâng cấp đợt I4: default numbers nobody approved: the card first, nothing drawn
                        var (runParams, forced) = macroNumbers == null && !MacroRunning ? ParamPlan.Enforce(tool, p.Raw, false) : (p.Raw, new List<string>());
                        var run = forced.Count > 0 ? new Params(tool, runParams) : p;
                        var r = DrawingService.WithNumbersUsed(DrawingService.WithNumbersNote(ExecuteOnMain(def, run, fixedFrame), tool), tool, run, def.WritesFor(run)); // I3: numbers_used
                        if (forced.Count > 0 && r is Dictionary<string, object> rd) rd["plan_numbers_applied"] = rd.TryGetValue("plan_numbers_applied", out var own) && own is List<string> ol ? ol.Concat(forced).ToList() : forced; // I4: the card's numbers won over the call's (KTJ-03: with the tool's own)
                        return r;
                    }
                }).ConfigureAwait(false);
                Logger.Info($"tool {tool} ok in {sw.ElapsedMilliseconds} ms");
                return Ok(id, result);
            }
            catch (Exception ex)
            {
                var env = ErrorEnvelope(id, tool, ex);
                Logger.Info($"tool {tool} failed in {sw.ElapsedMilliseconds} ms: {JsonCodec.Serialize(env["error"])}");
                return env;
            }
        }

        /// <summary>
        /// The real gate of the service plans: the assistant only hides tools outside the plan, this refuses them
        /// (one tool_call, every call of a batch, and macros, which run through HandleAsync).
        /// </summary>
        /// <summary>
        /// Nâng cấp đợt I4 (D): a drawing call that would take default numbers (a parameter left out) not held by a plan the user approved in
        /// this turn is stopped: the plugin shows the parameter plan card made from the call's own numbers and sources, and Claude is told
        /// to end the turn; after "Làm theo kế hoạch" the same call runs with the card's numbers. Not for: ⚙ off, a macro replay, a read-only
        /// call, a tool without catalog numbers, every number given. A batch is checked as a whole: one card for all its calls.
        /// </summary>
        private void GateParamPlan(ToolDef def, string tool, Params p)
        {
            if (_host == null) return;
            var calls = new List<(string tool, IDictionary<string, object> call, bool writes)>();
            if (def.Name == "batch_execute")
            {
                if (p.Get("calls") is List<object> list)
                    foreach (var c in list)
                        if (c is Dictionary<string, object> d && d.TryGetValue("tool", out var t) && t is string name && _tools.TryGetValue(name, out var cd))
                        {
                            var cp = new Params(name, d.TryGetValue("params", out var pv) ? pv as Dictionary<string, object> : null);
                            calls.Add((name, cp.Raw, cd.WritesFor(cp))); // a call that only reads never asks
                        }
            }
            else calls.Add((tool, p.Raw, def.WritesFor(p)));
            // KTJ-11: the decision is ParamPlan.GateCalls (⚙ off, macro replay, read only, numbers given / approved: no card)
            var rows = ParamPlan.GateCalls(_host.ParamPlanOn, MacroRunning, calls, _host.Plan, L.IsEnglish);
            if (rows == null) return;
            _host.ShowParamPlan(tool, rows);
            throw ToolException.Invalid(ParamPlan.GateRefusal);
        }

        /// <summary>See ITurnHost.CreatedThisTurn; false without a host (self-test handlers): the safe side.</summary>
        internal bool CreatedThisTurn(string handle) => _host != null && _host.CreatedThisTurn(handle);

        /// <summary>Nâng cấp đợt H5: "Chỉ xem" is on for the drawing of the turn (batch_files refuses its writing task).</summary>
        internal bool ViewOnly => _host != null && _host.ReadOnly;

        /// <summary>Nâng cấp đợt H5: the plan / work-mode gate of a tool a batch task runs for each file.</summary>
        internal void RequireToolInPlan(string subTool) { if (_host != null) RequireInPlan(subTool); }

        private void RequireInPlan(string tool)
        {
            var plan = _host.Plan;
            if (!PlanLogic.Allowed(plan, tool))
                throw new ToolException(ErrorCodes.NotInPlan, _host.WorkMode != null
                    ? WorkModeLogic.BlockedMessage(tool, _host.WorkMode)
                    : PlanLogic.BlockedMessage(tool, plan, _host.PlanContact));
        }

        /// <summary>Block attributes are text: refused on a plan without 2D (decided 12/11/2026, C3); the block itself is not.</summary>
        private void RequireParamsInPlan(string tool, Dictionary<string, object> p)
        {
            var plan = _host.Plan;
            var param = PlanLogic.BlockedParam(plan, tool, p);
            if (param != null)
                throw new ToolException(ErrorCodes.NotInPlan, _host.WorkMode != null
                    ? WorkModeLogic.BlockedParamMessage(tool, param, _host.WorkMode)
                    : PlanLogic.BlockedParamMessage(tool, param, plan, _host.PlanContact));
        }

        public static Dictionary<string, object> Ok(string id, object result) => new Dictionary<string, object>
        {
            ["id"] = id,
            ["ok"] = true,
            ["result"] = result ?? new Dictionary<string, object>(),
        };

        public static Dictionary<string, object> Error(string id, string code, string message) => new Dictionary<string, object>
        {
            ["id"] = id,
            ["ok"] = false,
            ["error"] = new Dictionary<string, object> { ["code"] = code, ["message"] = message },
        };

        public static Dictionary<string, object> ErrorEnvelope(string id, string tool, Exception ex)
        {
            var (code, message) = Classify(tool, ex);
            return Error(id, code, message);
        }

        /// <summary>Exception -> (code, message Claude can act on).</summary>
        public static (string, string) Classify(string tool, Exception ex)
        {
            ex = Unwrap(ex);
            switch (ex)
            {
                case ToolException te:
                    return (te.Code, te.Message);
                case AcException ae:
                    switch (ae.ErrorStatus)
                    {
                        case AcErrorStatus.OnLockedLayer:
                            return (ErrorCodes.Locked, $"{tool}: the entity is on a locked layer. Unlock it with set_layer_props {{\"name\": ..., \"locked\": false}} (ask the user first) or skip it.");
                        case AcErrorStatus.WasErased:
                        case AcErrorStatus.NullObjectId:
                        case AcErrorStatus.InvalidKey:
                        case AcErrorStatus.UnknownHandle:
                            return (ErrorCodes.EntityNotFound, $"{tool}: entity not found or already erased. Call list_entities to get current handles.");
                        case AcErrorStatus.LockViolation:
                            return (ErrorCodes.Locked, $"{tool}: the drawing is locked by another operation. Ask the user to finish/cancel the running AutoCAD command (Esc) and retry.");
                        case AcErrorStatus.NotApplicable:
                        case AcErrorStatus.InvalidInput:
                        case AcErrorStatus.DegenerateGeometry:
                            return (ErrorCodes.InvalidParams, $"{tool}: AutoCAD rejected the geometry ({ae.ErrorStatus}). Check the points/dimensions (degenerate or out of range) and retry.");
                        default:
                            Logger.Error($"{tool}: AutoCAD exception", ae);
                            return (ErrorCodes.AcadError, $"{tool}: AutoCAD error {ae.ErrorStatus}: {ae.Message}");
                    }
                case ArgumentException ae2:
                    return (ErrorCodes.InvalidParams, $"{tool}: {ae2.Message}");
                default:
                    Logger.Error($"{tool}: unexpected exception", ex);
                    return (ErrorCodes.AcadError, $"{tool}: internal plugin error {ex.GetType().Name}: {ex.Message}");
            }
        }

        private static Exception Unwrap(Exception ex)
        {
            while ((ex is AggregateException || ex is System.Reflection.TargetInvocationException) && ex.InnerException != null)
                ex = ex.InnerException;
            return ex;
        }

        // -------------------------------------------------------------- main thread

        // UCS of the running request (main thread only): the drawing's current UCS, or the one stored with a macro call
        private UcsFrame _frame = UcsFrame.World;

        /// <summary>The UCS of the request running now (World outside a request).</summary>
        internal UcsFrame CurrentFrame => _frame ?? UcsFrame.World;

        private object ExecuteOnMain(ToolDef def, Params p, UcsFrame fixedFrame)
        {
            if (def.NoDocument) return def.Handler(null, p);
            var doc = _host.ResolveDocument();
            _frame = fixedFrame ?? Acad.UcsOf(doc);
            try
            {
                return ExecuteOnMainIn(def, p, doc);
            }
            finally
            {
                _frame = UcsFrame.World;
            }
        }

        private object ExecuteOnMainIn(ToolDef def, Params p, Document doc)
        {
            bool writes = def.WritesFor(p) || (def.Name == "batch_execute" && BatchWrites(p));
            // undo_last_turn is registered as a read (it only queues U) but it changes the drawing
            // save_drawing writes the DWG on disk (with a path it also renames the drawing): a change too, even
            // without a path — it would store the user's unsaved manual edits while "Chỉ xem" is on
            bool changes = writes || def.Name == "undo_last_turn" || def.Name == "save_drawing";
            if (changes && _host.ReadOnly && !ReadOnlyAllowed.Contains(def.Name))
                throw new ToolException(ErrorCodes.ReadOnly, $"{def.Name}: {ReadOnlyMessage}");

            // A zoom changes only the view: it neither takes the version copy nor opens the turn's undo group.
            // (Before, a zoom first opened the undo group and the version copy of the real change that followed
            // was skipped; a zoom-only turn also offered "Hoàn tác lượt này".) BeforeWrite runs once per turn.
            bool viewOnly = ReadOnlyAllowed.Contains(def.Name);
            if (writes && !viewOnly) _host.BeforeWrite(doc);
            if (def.NoTransaction)
            {
                if (writes && !viewOnly) _host.Undo.EnsureStarted(doc);
                var ctx0 = new ToolContext(doc, null, writes, this);
                var r0 = RunHandler(def, ctx0, p, _frame);
                if (MacroLogic.ShouldRecord(def.Name, writes)) _host.RecordCall(def.Name, CompanyNumbers.ForMacro(def.Name, UcsLogic.ForMacro(p.Raw, _frame)), r0);
                return r0;
            }

            if (!writes) return RunInTransaction(doc, def, p, false);

            _host.Undo.EnsureStarted(doc);
            _pendingRecords.Clear();
            object result;
            using (doc.LockDocument())
            {
                result = RunInTransaction(doc, def, p, true);
            }
            if (def.Name == "batch_execute")
                foreach (var (t, bp, br) in _pendingRecords) _host.RecordCall(t, bp, br);
            else if (MacroLogic.ShouldRecord(def.Name, true))
                _host.RecordCall(def.Name, CompanyNumbers.ForMacro(def.Name, UcsLogic.ForMacro(p.Raw, _frame)), result);
            _pendingRecords.Clear();
            return result;
        }

        private object RunInTransaction(Document doc, ToolDef def, Params p, bool writable)
        {
            var tm = doc.TransactionManager;
            using (var tr = tm.StartTransaction())
            {
                var ctx = new ToolContext(doc, tr, writable, this);
                var result = RunHandler(def, ctx, p, _frame);
                if (writable)
                {
                    tm.QueueForGraphicsFlush();
                    tr.Commit();
                }
                else
                {
                    tr.Abort();
                }
                if (writable)
                {
                    try
                    {
                        if (ctx.NeedsRegen) doc.Editor.Regen();
                        doc.Editor.UpdateScreen();
                    }
                    catch (Exception ex) { Logger.Warn("screen update failed: " + ex.Message); }
                }
                return result;
            }
            // Dispose without Commit == rollback when the handler threw.
        }

        /// <summary>
        /// Nâng cấp đợt F1: runs one handler in the UCS of the call (UcsLogic.ModeOf). World, or a tool that stays WCS: the
        /// handler alone, exactly as before. Create: the handler builds as if the UCS were World, then its new model-space
        /// objects are carried into the UCS. Ref: point params are converted to WCS as they are read and result points back.
        /// </summary>
        internal object RunHandler(ToolDef def, ToolContext ctx, Params p, UcsFrame frame)
        {
            var mode = UcsLogic.ModeOf(def.Name, p.Raw);
            if (frame == null || frame.IsWorld || mode == UcsMode.Wcs) return def.Handler(ctx, p);
            if (mode == UcsMode.Ref)
            {
                object r;
                double mmPerUnit = 1;
                try { mmPerUnit = FloorPlanLogic.MmPerUnit(Convert.ToInt32(ctx.Db.Insunits), out _); } catch (Exception) { }
                using (UcsScope.Enter(frame, UcsMode.Ref, def.Name, mmPerUnit)) r = def.Handler(ctx, p); // KTF-04: heights are mm
                return UcsLogic.FixResult(r, frame);
            }
            // a Create tool called only to read (insert_library_block without a name lists the library): nothing to place
            if (!ctx.Writable) return def.Handler(ctx, p);
            if (ctx.Tr == null)
            {
                // a Create tool always writes in a transaction; refuse rather than draw in the wrong place
                throw new ToolException(ErrorCodes.AcadError, def.Name + ": cannot place new objects in the UCS without a transaction (plugin bug).");
            }
            var appended = new List<ObjectId>();
            ObjectEventHandler onAppend = (s, e) => { try { appended.Add(e.DBObject.ObjectId); } catch (Exception) { } };
            object result;
            ctx.Db.ObjectAppended += onAppend;
            try
            {
                using (UcsScope.Enter(frame, UcsMode.Create, def.Name)) result = def.Handler(ctx, p);
            }
            finally
            {
                ctx.Db.ObjectAppended -= onAppend;
            }
            var m = Acad.ToWcsMatrix(frame);
            var ms = ctx.ModelSpace.ObjectId;
            var done = new HashSet<ObjectId>();
            foreach (var id in appended)
            {
                if (id.IsNull || id.IsErased || !done.Add(id)) continue;
                if (!(ctx.Tr.GetObject(id, OpenMode.ForRead) is Entity e0) || e0.OwnerId != ms) continue;
                // a new object on a locked layer is still placed (like the drawing commands)
                var e = (Entity)ctx.Tr.GetObject(id, OpenMode.ForWrite, false, true);
                e.TransformBy(m);
            }
            if (result is Dictionary<string, object> d && !d.ContainsKey("coordinates"))
                d["coordinates"] = UcsLogic.CoordinatesNote(frame);
            return result;
        }

        private bool BatchWrites(Params p)
        {
            if (!(p.Get("calls") is List<object> calls)) return false;
            foreach (var c in calls)
            {
                if (c is Dictionary<string, object> d && d.TryGetValue("tool", out var t) && t is string name
                    && _tools.TryGetValue(name, out var def) && def.WritesFor(new Params(name, d.TryGetValue("params", out var cp) ? cp as Dictionary<string, object> : null)))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Runs batch_execute calls sequentially inside the caller's (single) top
        /// transaction. Each call gets a nested transaction so a failing call is
        /// rolled back on its own and the following calls still run (spec §7.8).
        /// </summary>
        /// <summary>Nghi vấn 1 (đợt I): the numbers the calls of the running batch took (BatchAndInfoTools writes them into its result).</summary>
        internal ParamPlan.BatchCollector BatchNumbers { get; private set; }

        internal List<object> ExecuteBatch(ToolContext ctx, List<object> calls)
        {
            var results = new List<object>(calls.Count);
            BatchNumbers = new ParamPlan.BatchCollector();
            ctx.InBatch = true;
            try
            {
                for (int i = 0; i < calls.Count; i++)
                {
                    string tool = null;
                    var outer = ctx.Tr;
                    try
                    {
                        if (!(calls[i] is Dictionary<string, object> call))
                            throw ToolException.Invalid($"batch_execute: calls[{i}] must be an object {{\"tool\": ..., \"params\": {{...}}}}.");
                        tool = call.TryGetValue("tool", out var tv) ? tv as string : null;
                        if (string.IsNullOrEmpty(tool)) throw ToolException.Invalid($"batch_execute: calls[{i}] has no 'tool'.");
                        if (tool == "batch_execute") throw ToolException.Invalid("batch_execute cannot be nested.");
                        if (!_tools.TryGetValue(tool, out var def))
                            throw ToolException.Invalid($"batch_execute: calls[{i}] unknown tool '{tool}'.");
                        RequireInPlan(tool);
                        if (def.BatchForbidden)
                            throw ToolException.Invalid($"batch_execute: '{tool}' cannot run inside a batch; call it on its own.");
                        var pobj = call.TryGetValue("params", out var pv) ? pv as Dictionary<string, object> : null;
                        RequireParamsInPlan(tool, pobj);
                        ParamPlan.RefuseMacroKeys(MacroRunning, pobj, $"batch_execute calls[{i}] {tool}"); // KTI-10
                        if (!MacroRunning)
                        {
                            // I4 / KTJ-01: the approved card's numbers win in a batch too (whatever the type Claude wrote them in)
                            var (enforced, forcedHere) = ParamPlan.Enforce(tool, pobj, false);
                            pobj = enforced;
                            BatchNumbers.Forced(forcedHere);
                        }
                        // F1: a macro call of the batch carries its own UCS
                        var callFrame = _frame;
                        CompanyStandard callNumbers = null;
                        if (pobj != null && (pobj.ContainsKey(UcsLogic.MacroKey) || pobj.ContainsKey(CompanyNumbers.MacroKey)))
                        {
                            pobj = new Dictionary<string, object>(pobj);
                            if (pobj.ContainsKey(UcsLogic.MacroKey)) callFrame = UcsLogic.TakeMacroFrame(pobj);
                            callNumbers = CompanyNumbers.TakeMacroNumbers(pobj); // Test & sửa I3
                        }
                        var p = new Params(tool, pobj);
                        if (def.WritesFor(p) && !ctx.Writable) ctx.RequireWritable(tool);

                        using (callNumbers != null ? CompanyNumbers.PinWith(callNumbers) : null)
                        using (var nested = ctx.Doc.TransactionManager.StartTransaction())
                        {
                            ctx.Tr = nested;
                            ctx.ResetCache();
                            object r;
                            try
                            {
                                r = RunHandler(def, ctx, p, callFrame);
                            }
                            finally
                            {
                                ctx.Tr = outer;
                                ctx.ResetCache();
                            }
                            nested.Commit();
                            if (def.WritesFor(p)) BatchNumbers.Add(tool, p.Raw); // nghi vấn 1: numbers of a batch call, inside its own standard
                            if (MacroLogic.ShouldRecord(tool, def.WritesFor(p))) _pendingRecords.Add((tool, CompanyNumbers.ForMacro(tool, UcsLogic.ForMacro(p.Raw, callFrame)), r));
                            results.Add(new Dictionary<string, object> { ["index"] = i, ["tool"] = tool, ["ok"] = true, ["result"] = r });
                        }
                    }
                    catch (Exception ex)
                    {
                        ctx.Tr = outer;
                        ctx.ResetCache();
                        var (code, message) = Classify(tool ?? "batch_execute", ex);
                        results.Add(new Dictionary<string, object>
                        {
                            ["index"] = i,
                            ["tool"] = tool,
                            ["ok"] = false,
                            ["error"] = new Dictionary<string, object> { ["code"] = code, ["message"] = message },
                        });
                        // "system" errors (lost document, out of memory) abort the whole batch
                        if (ex is FatalToolException || ex is OutOfMemoryException) throw;
                    }
                }
            }
            finally
            {
                ctx.InBatch = false;
            }
            return results;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using ClaudeCAD.Plugin.Core;

namespace ClaudeCAD.Plugin.Drawing
{
    /// <summary>
    /// Nâng cấp đợt I1: company_numbers — "bộ chuẩn công ty học số từ tài liệu". The numbers of the structure / MEP /
    /// infrastructure tools read from the company's documents (PDF / Word / Excel / a picture), always with the sentence and page
    /// they come from, reviewed by the user on a card: nothing is used before "Lưu". They live in the same store as the company
    /// standards learnt from a template (H4): one company standard = layers / styles + numbers. Every plan (each sees the numbers
    /// of its own tools). The drawing is never changed.
    /// </summary>
    public static partial class DrawingService
    {
        /// <summary>The text of documents read in this AutoCAD session (full path → text), for checking the quotes of a proposal.</summary>

        private static void RegisterCompanyNumbers(ToolDispatcher d)
        {
            // the drawing is never changed (the standards' own files only): allowed in "Chỉ xem", never recorded in a macro
            d.Register(new ToolDef("company_numbers", false, CompanyNumbersTool, noTransaction: true));
            d.Register(new ToolDef("parameter_plan", false, ParameterPlanTool, noTransaction: true)); // nâng cấp đợt I3
        }

        /// <summary>
        /// Nâng cấp đợt I3: "tool X will use which numbers, from which source" (read only). params = what Claude plans to pass:
        /// a number the call gives is marked given; the others come with the value and the source the plugin knows.
        /// </summary>
        internal static object ParameterPlanTool(ToolContext ctx, Params p)
        {
            var tool = p.Str("tool").Trim();
            var plan = ctx.Dispatcher?.Plan ?? PlanLogic.PlanFull;
            // the tool must exist and be in this machine's plan / work mode: no numbers of a tool the user cannot run
            if (ctx.Dispatcher != null && !ctx.Dispatcher.TryGet(tool, out _)) throw ToolException.Invalid($"parameter_plan: unknown tool '{ParamPlan.Clean(tool, 60)}'.");
            if (!PlanLogic.Allowed(plan, tool)) throw new ToolException(ErrorCodes.NotInPlan, $"parameter_plan: {ParamPlan.Clean(tool, 60)} is not in this machine's plan / work mode.");
            var call = p.Has("params") ? p.Obj("params").Raw : new Dictionary<string, object>();
            var rows = ParamPlan.For(tool, call, L.Lang == "en").Where(r => NumberCatalog.Visible(NumberCatalog.Get(r.Code), plan)).ToList();
            var r = new Dictionary<string, object> { ["tool"] = tool };
            if (rows.Count == 0)
            {
                r["rows"] = new List<object>();
                r["note"] = "This tool has no default number in the catalog: its numbers come from the user, the drawing or the skill. " +
                            "Give each its source yourself (1 user said it, 4 read from the drawing, 6 your choice or \"gợi ý của skill <name>\").";
                return r;
            }
            var shown = ParamPlan.Cap(rows, out int hidden);
            r["rows"] = shown.Select(x => (object)new Dictionary<string, object>
            {
                ["code"] = x.Code, ["name"] = x.Name, ["value"] = x.Value, ["param"] = x.Param, ["given"] = x.Given,
                ["source_kind"] = x.Kind, ["source"] = x.Source,
            }).ToList();
            if (hidden > 0) r["more"] = ParamPlan.HiddenLine(hidden, L.Lang == "en");
            r["note"] = "Sources of kinds 2 / 3 / 5 are the plugin's: copy them, never write a file or a page yourself. For propose_plan pass the code of each catalog " +
                        "number (the card fills its source); a number taken from a skill is kind 6 \"gợi ý của skill <name>\". Numbers the call gives (given) need their source from you.";
            return r;
        }

        /// <summary>
        /// Nâng cấp đợt I3: a call that changes the drawing with a tool that sets numbers of the catalog says which numbers it took itself and
        /// from where ("numbers_used"); "defaults_left_out" when a parameter of such a number was left out (the assistant may then remind Claude
        /// of the parameter plan). Read-only calls and batch_execute carry nothing.
        /// </summary>
        internal static object WithNumbersUsed(object result, string tool, Params p, bool writes)
        {
            if (!writes || !(result is Dictionary<string, object> d) || d.ContainsKey("numbers_used")) return result;
            var diff = ParamPlan.Mismatch(tool, p.Raw, false); // also when the call gives every number itself
            var used = ParamPlan.UsedList(tool, p.Raw);
            if (used != null) d["numbers_used"] = used;
            if (used != null && ParamPlan.LeftOut(tool, p.Raw)) d["defaults_left_out"] = true;
            if (diff.Count > 0)
                d["plan_mismatch"] = "These numbers differ from the parameter plan card: " + string.Join("; ", diff) + ". Tell the user which numbers were used and why (the company standard changed, or another value was passed).";
            return result;
        }

        internal static object CompanyNumbersTool(ToolContext ctx, Params p)
        {
            const string tool = CompanyNumbers.Tool;
            var action = p.Str("action", "show").Trim().ToLowerInvariant();
            if (!CompanyNumbers.Actions.Contains(action))
                throw ToolException.Invalid($"{tool}: action must be one of {string.Join(", ", CompanyNumbers.Actions)}.");
            var root = CompanyRoot;
            var plan = ctx.Dispatcher?.Plan ?? PlanLogic.PlanFull;
            bool en = L.Lang == "en";
            switch (action)
            {
                case "catalog":
                    return new Dictionary<string, object>
                    {
                        ["items"] = NumberCatalog.ForPlan(plan).Select(i => (object)new Dictionary<string, object>
                        {
                            ["code"] = i.Code, ["group"] = NumberCatalog.GroupNames[i.Group].vi, ["name"] = i.NameVi, ["unit"] = i.Unit,
                            ["default"] = CompanyNumbers.Show(i.Default, i.Unit), ["range"] = $"{CompanyNumbers.Show(i.Min, i.Unit)} – {CompanyNumbers.Show(i.Max, i.Unit)}",
                            ["look_for"] = i.Hint,
                        }).ToList(),
                        ["note"] = "Look in the document only for these items. Propose a number only with the sentence it is written in (quote, exactly as read_document gave it) and its page / sheet; " +
                            "give the value and unit as the document writes them (\"3 cm\", \"30d\", \"1:100\", \"1,5%\"): the plugin converts units and checks the range.",
                    };
                case "read_document":
                    return ReadDocument(ctx, p, tool);
                case "propose":
                    return Propose(ctx, p, tool, root, plan);
                case "use":
                {
                    if (p.Bool("default", false) || string.IsNullOrWhiteSpace(p.Str("name")))
                    {
                        CompanyNumbers.Choose(root, null);
                        CompanyNumbers.RaiseChosenByChat(null); // Sửa KTI phần I1 (KTI-27): a line in the chat and its history
                        return new Dictionary<string, object> { ["in_use"] = "(plugin defaults)", ["note"] = "Back to the plugin's default numbers (Quay về mặc định). The saved standards are kept." };
                    }
                    var s = CompanyNumbers.Choose(root, p.Str("name"));
                    CompanyNumbers.RaiseChosenByChat(s.Name);
                    return new Dictionary<string, object>
                    {
                        // KTI-40: numbers waiting for review are counted apart: the tools do not use them
                        ["in_use"] = s.Name, ["numbers"] = CompanyNumbers.UsedCount(s), ["numbers_pending"] = CompanyNumbers.PendingCount(s),
                        ["note"] = CompanyNumbers.UsedCount(s) == 0
                            ? (CompanyNumbers.PendingCount(s) > 0
                                ? $"No number of this standard is used yet: its {CompanyNumbers.PendingCount(s)} numbers wait for the user's review (review_pending, on a machine / work mode that has their tools); the tools keep the plugin's defaults."
                                : "This standard has no numbers from documents yet: the tools keep the plugin's defaults.")
                            : "The structure / MEP / infrastructure / 3D architecture tools now use its numbers; the others keep the defaults." + (CompanyNumbers.PendingCount(s) > 0 ? $" {CompanyNumbers.PendingCount(s)} more wait for review and are not used." : ""),
                    };
                }
                case "show":
                {
                    CompanyStandard s = string.IsNullOrWhiteSpace(p.Str("name")) ? CompanyNumbers.Active : CompanyStandardLogic.Require(root, p.Str("name"), tool);
                    var r = new Dictionary<string, object>
                    {
                        ["standard"] = s?.Name ?? "(plugin defaults)",
                        ["in_use"] = CompanyNumbers.Active?.Name ?? "(plugin defaults)",
                        ["numbers"] = CompanyNumbers.Listing(plan, s, en),
                        ["standards"] = CompanyStandardLogic.List(root).Select(x => (object)($"{x.Name} ({CompanyNumbers.UsedCount(x)} số" + (CompanyNumbers.PendingCount(x) > 0 ? $", {CompanyNumbers.PendingCount(x)} số chờ duyệt" : "") + ")")).ToList(),
                    };
                    int hidden = s == null ? 0 : s.Numbers.Keys.Count(k => NumberCatalog.Find(k) is NumberItem i && !NumberCatalog.Visible(i, plan));
                    if (hidden > 0) r["not_shown"] = $"{hidden} numbers of tools outside this machine's plan are kept in the standard but not shown.";
                    // Sửa KTI phần I1: numbers imported where their tools were not on the machine / in the work mode: never used until reviewed
                    int pend = s == null ? 0 : s.Numbers.Count(kv => kv.Value.Pending && NumberCatalog.Find(kv.Key) is NumberItem pi && NumberCatalog.Visible(pi, plan));
                    if (pend > 0) r["pending"] = $"{pend} imported numbers of this machine's tools were never reviewed (imported in another work mode / plan): they are NOT used. " +
                        "Offer the user company_numbers {action: review_pending, name} to see them on a review card.";
                    return r;
                }
                case "export":
                {
                    var s = string.IsNullOrWhiteSpace(p.Str("name")) ? CompanyNumbers.Active : CompanyStandardLogic.Require(root, p.Str("name"), tool);
                    if (s == null) throw ToolException.Invalid($"{tool}: give the name of the standard to export (none is in use).");
                    var path = ExportPath(ctx, p.Str("output"), s.Name);
                    RequireOverwriteCard(ctx, p, tool, path, File.Exists(path), $"{tool}: the file exists.");
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    File.WriteAllText(path, CompanyNumbers.ExportJson(s), new UTF8Encoding(false));
                    return new Dictionary<string, object>
                    {
                        ["file"] = path, ["standard"] = s.Name, ["numbers"] = s.Numbers.Count, ["layers"] = s.Layers.Count,
                        ["note"] = "Send this file to a colleague: on their computer \"nhập bộ chuẩn từ file này\" (company_numbers import) shows the numbers on a card to save. " +
                            (s.TemplateKept ? "The copy of the template drawing is not in the file: title blocks need the template learnt again there (company_standard learn)." : ""),
                    };
                }
                case "import":
                {
                    var path = InputPath(ctx, p.Str("file"), tool);
                    RequireRead(ctx, p, tool, path); // nâng cấp đợt I5
                    var isize = new FileInfo(path).Length; // Sửa KTI phần I1 (KTI-34h)
                    if (isize > (long)I1Numbers.MaxImportKb * 1024)
                        throw ToolException.Invalid($"{tool}: the file is {isize / 1024} KB; a company standard file is at most {I1Numbers.MaxImportKb} KB: it is not one.");
                    var imported = CompanyNumbers.ImportJson(File.ReadAllText(path, Encoding.UTF8));
                    var asName = string.IsNullOrWhiteSpace(p.Str("as_name")) ? imported.Name : CompanyStandardLogic.ValidName(p.Str("as_name"), tool);
                    var rejected = new List<string>();
                    var draft = CompanyNumbers.ImportReview(imported, path, plan, asName, rejected);
                    var existing = CompanyStandardLogic.Load(root, asName, tool);
                    if (existing == null) { var room = CompanyStandardLogic.RoomRefusal(root, asName); if (room != null) throw ToolException.Invalid(room); }
                    draft.NewStandard = existing == null;
                    if (draft.Rows.Count == 0 && !imported.HasDrawingPart && draft.PendingCount == 0)
                        throw ToolException.Invalid($"{tool}: nothing to import for this machine ({string.Join("; ", rejected.Take(5))}).");
                    // Sửa KTI phần I1: the card says what happens to the standard's own layers / styles / title blocks
                    CompanyNumbers.MarkImport(draft, existing, imported);
                    var notes = new List<string>();
                    if (draft.ReplacesDrawingPart) notes.Add($"The standard '{existing.Name}' exists: saving puts the file's layers / styles / title blocks in place of its own (the card says so).");
                    else if (draft.KeepsDrawingPart) notes.Add($"The file has numbers only: the layers / styles / title blocks of '{existing.Name}' are kept.");
                    if (existing != null) notes.Add("The ticked numbers go over the standard's numbers.");
                    if (draft.PendingCount > 0) notes.Add($"{draft.PendingCount} numbers of tools outside this machine's plan / work mode are kept unreviewed and NOT used until shown on a card where those tools exist (review_pending): tell the user.");
                    return ShowCard(draft, rejected, notes.Count > 0 ? string.Join(" ", notes) : null);
                }
                case "delete":
                {
                    // Sửa KTI phần I1 (KTI-18): every plan can delete a standard (company_standard is 2D only), through the card; KTI-30: the card
                    // says the saved numbers go too
                    string dname = CompanyStandardLogic.ValidName(p.Str("name"), tool);
                    var found = CompanyStandardLogic.IsDamaged(root, dname) ? null : CompanyStandardLogic.Require(root, dname, tool);
                    string shown = found?.Name ?? dname;
                    RequireCard(ctx, p, tool, CompanyStandardLogic.DeleteCardText(found, shown), new[] { CompanyStandardLogic.Token("delete", shown) });
                    CompanyStandardLogic.Delete(root, shown);
                    CompanyNumbers.LoadActive(root);
                    return new Dictionary<string, object> { ["deleted"] = shown, ["in_use"] = CompanyNumbers.Active?.Name ?? "(plugin defaults)" };
                }
                case "review_pending":
                {
                    // Sửa KTI phần I1: the pending numbers this machine / work mode has the tools of, on a review card
                    var s = string.IsNullOrWhiteSpace(p.Str("name")) ? CompanyNumbers.Active : CompanyStandardLogic.Require(root, p.Str("name"), tool);
                    if (s == null) throw ToolException.Invalid($"{tool}: give the name of the standard (none is in use).");
                    var rejected = new List<string>();
                    var draft = CompanyNumbers.PendingReview(s, plan, rejected);
                    if (draft.Rows.Count == 0)
                        throw ToolException.Invalid($"{tool}: '{s.Name}' has no unreviewed numbers of this machine's tools" +
                            (draft.PendingCount > 0 ? $" ({draft.PendingCount} belong to tools outside this plan / work mode: switch the work mode to show them)." : "."));
                    draft.PendingCount = 0; // the ones left are already pending in the standard
                    return ShowCard(draft, new List<string>(), "Numbers imported earlier for tools this machine did not have in that work mode; none is used until the user presses Lưu.");
                }
            }
            return null;
        }

        /// <summary>
        /// Nâng cấp đợt I5: a file dragged into the chat or next to the saved drawing is read at once; any other needs the user's
        /// Đồng ý on a card (the same card as overwriting a file: Claude repeats the handle, a typed "ok" does not count), shown in
        /// "Chỉ xem" too (reading changes nothing). Đồng ý allows that file until the chat ends.
        /// </summary>
        private static void RequireRead(ToolContext ctx, Params p, string tool, string path)
        {
            if (MayRead(ctx, p, path)) return;
            throw new ToolException(ErrorCodes.InvalidParams, DocumentAccess.CardMessage(tool, path));
        }

        private static bool MayRead(ToolContext ctx, Params p, string path)
        {
            string drawing = null;
            try { drawing = ctx.Doc.IsNamedDrawing ? ctx.Doc.Name : null; } catch (Exception) { }
            // Sửa KTJ-08: only the files sent in this chat (and the local copies made of them), not the whole chat folder
            bool attached = UI.ChatAttachments.IsUserFile(path) || UI.ChatAttachments.IsUserFile(DocumentAccess.Normalize(path));
            string stamp = "";
            try { var fi = new FileInfo(path); stamp = DocumentAccess.Stamp(fi.LastWriteTimeUtc, fi.Length); } catch (Exception) { }
            if (DocumentAccess.Decide(path, attached, drawing, ThroughLink(path), stamp) != DocumentAccess.Reason.Ask) return true;
            // only the card's Đồng ý (its handle, set by the assistant from the button) allows; nothing a document or a result says
            if (F5Confirm.Missing(new[] { DocumentAccess.Token(path) }, p.Get(SolidLogic.UserConfirmedParam)).Count > 0) return false;
            DocumentAccess.Allow(path, stamp); // this file as it is now, until the chat ends (changed: asked again)
            return true;
        }

        /// <summary>I5: the file or one of its folders is a junction / symbolic link (its real place is elsewhere): never "next to the drawing".</summary>
        private static bool ThroughLink(string path)
        {
            try
            {
                for (var f = new FileInfo(path).FullName; !string.IsNullOrEmpty(f); f = Path.GetDirectoryName(f))
                {
                    // Test & sửa I5 (I5T-01): only a junction / symbolic link moves the path; a OneDrive file is a reparse point too
                    if (Path.GetPathRoot(f) != f && (File.GetAttributes(f) & FileAttributes.ReparsePoint) != 0 && DocumentAccess.IsRedirectTag(ReparseTag(f))) return true;
                    if (Path.GetPathRoot(f) == f) break;
                }
                return false;
            }
            catch (Exception) { return true; }
        }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential, CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private struct FindData
        {
            public uint Attributes; public System.Runtime.InteropServices.ComTypes.FILETIME Created, Accessed, Written;
            public uint SizeHigh, SizeLow, Reserved0, Reserved1;
            [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.ByValTStr, SizeConst = 260)] public string Name;
            [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.ByValTStr, SizeConst = 14)] public string ShortName;
        }

        [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr FindFirstFileW(string name, out FindData data);

        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        private static extern bool FindClose(IntPtr handle);

        /// <summary>Test & sửa I5 (I5T-01): the reparse tag of a file / folder (WIN32_FIND_DATA.dwReserved0), 0 when it cannot be read.</summary>
        private static uint ReparseTag(string path)
        {
            try
            {
                var h = FindFirstFileW(path, out var d);
                if (h == IntPtr.Zero || h == new IntPtr(-1)) return 0;
                FindClose(h);
                return d.Reserved0;
            }
            catch (Exception) { return 0; }
        }

        /// <summary>
        /// Test & sửa I5 (I5T-02): a document the user dragged from a network folder is copied to this computer and the copy is
        /// read (as trace_image does, KFG-29 / 40; the copy is the same for the same file version); the network rule still holds
        /// for a path Claude only typed.
        /// </summary>
        private static string LocalCopyOfDragged(string path, string tool)
        {
            bool onNetworkDrive = false;
            try { var pl = TraceLogic.PlainPath(path); onNetworkDrive = pl != null && TraceLogic.IsAbsoluteDrivePath(pl) && new DriveInfo(pl.Substring(0, 1)).DriveType == DriveType.Network; } catch (Exception) { }
            if (!UI.ChatAttachments.IsUserFile(path) || !TraceLogic.NeedsLocalCopy(path, onNetworkDrive)) return path;
            try { return UI.ChatAttachments.UserFile(UI.ChatAttachments.CopyForTrace(path)); } // KTJ-08: the copy is this chat's file too
            catch (Exception ex) { throw ToolException.Invalid($"{tool}: the document the user dragged from the network could not be copied to this computer: {ex.Message}. Tell the user, and ask them to copy it to this computer (e.g. Desktop) and drag it in again."); }
        }

        private static string InputPath(ToolContext ctx, string file, string tool)
        {
            var path = (file ?? "").Trim().Trim('"');
            if (path.Length == 0) throw ToolException.Invalid($"{tool}: give the file (the path the user attached or typed).");
            path = LocalCopyOfDragged(path, tool);
            CheckPathAllowed(ctx, path, AttachmentFolder(), tool);
            path = Path.GetFullPath(TraceLogic.PlainPath(path) ?? path);
            if (!File.Exists(path)) throw ToolException.Invalid($"{tool}: the file '{path}' does not exist.");
            return path;
        }

        private static string ExportPath(ToolContext ctx, string output, string name)
        {
            string dir = null;
            try { var f = ctx.Db?.Filename; if (!string.IsNullOrEmpty(f) && Path.IsPathRooted(f) && !f.EndsWith(".dwt", StringComparison.OrdinalIgnoreCase)) dir = Path.GetDirectoryName(f); } catch (Exception) { }
            if (dir == null) dir = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            var o = (output ?? "").Trim().Trim('"');
            if (o.Length == 0) o = CompanyStandardLogic.Slug(name) + ".chuan-cong-ty.json";
            if (!o.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) o += ".json";
            return Path.GetFullPath(Path.IsPathRooted(o) ? o : Path.Combine(dir, o));
        }

        private static object ReadDocument(ToolContext ctx, Params p, string tool)
        {
            var path = InputPath(ctx, p.Str("file"), tool);
            RequireRead(ctx, p, tool, path); // nâng cấp đợt I5
            var size = new FileInfo(path).Length;
            if (size > (long)I1Numbers.MaxDocumentMb * 1024 * 1024)
                throw ToolException.Invalid($"{tool}: the file is {size / 1048576.0:0.#} MB (at most {I1Numbers.MaxDocumentMb} MB). Ask the user for the part with the numbers (a few pages).");
            var doc = DocumentText.Read(path, File.ReadAllBytes(path));
            Remember(path, doc);
            int from = Math.Max(1, (int)p.Num("from_page", 1));
            int fromPart = Math.Max(1, (int)p.Num("from_part", 1));
            var pages = new List<object>();
            int chars = 0, next = 0, nextPart = 1;
            // Sửa KTI phần I1 (KTI-04): a page longer than one read goes in parts ("tr. 1 (phần 2)"), each read once
            foreach (var pg in doc.Pages.Where(x => x.Number >= from))
            {
                var parts = CompanyNumbers.SplitPage(pg.Text, I1Numbers.PagePartChars);
                bool stop = false;
                for (int i = pg.Number == from ? fromPart - 1 : 0; i < parts.Count; i++)
                {
                    if (pages.Count >= I1Numbers.MaxPages || (pages.Count > 0 && chars + parts[i].Length > I1Numbers.MaxDocumentChars)) { next = pg.Number; nextPart = i + 1; stop = true; break; }
                    var label = parts.Count == 1 ? pg.Label : $"{pg.Label} (phần {i + 1}/{parts.Count})";
                    pages.Add(new Dictionary<string, object> { ["page"] = label, ["text"] = parts[i] });
                    chars += parts[i].Length;
                }
                if (stop) break;
            }
            var r = new Dictionary<string, object>
            {
                ["file"] = path, ["kind"] = doc.Kind, ["pages_total"] = doc.PageCount, ["pages"] = pages,
                ["next"] = "Find the items of company_numbers action catalog; then company_numbers action propose with each number, its exact quote, page and file. " +
                    "No quote = no proposal. The user saves on the card.",
            };
            if (next > 0) r["more"] = $"Long document: call again with from_page {next}{(nextPart > 1 ? $" and from_part {nextPart}" : "")} for the rest (the quotes of every part read are checked). Quote a page as \"{doc.Pages.First(x => x.Number == next).Label}\" (no part number).";
            if (doc.Notes.Count > 0) r["notes"] = doc.Notes.Cast<object>().ToList();
            if (doc.ScanPages.Count > 0)
            {
                r["scan_pages"] = doc.ScanPages.Cast<object>().ToList();
                // a scan: the first pages as pictures for Claude to read (from_image: the card says "đọc từ ảnh, kiểm kỹ")
                var images = new List<object>();
                string why = null;
                var scans = doc.ScanPages.Where(n => n >= from).Take(I1Numbers.MaxScanPages).ToList(); // Sửa KTI phần I1 (KTI-22): from_page too
                foreach (var n in scans)
                {
                    var png = PdfPageImage.Render(path, n, 1600, out why);
                    if (png == null) break;
                    try { images.Add(new Dictionary<string, object> { ["page"] = $"tr. {n}", ["png_base64"] = Convert.ToBase64String(File.ReadAllBytes(png)) }); } catch (Exception) { }
                }
                if (images.Count > 0) r["page_images"] = images;
                r["scan_note"] = images.Count > 0
                    ? $"Pages {string.Join(", ", scans.Take(images.Count))} have no text (a scan): their pictures follow. A number read from them is proposed with from_image: true, this file, the page (\"tr. n\") and the words you read as the quote." +
                      (doc.ScanPages.Count(n => n >= from) > images.Count ? $" More scanned pages were not sent ({string.Join(", ", doc.ScanPages.Where(n => n >= from).Skip(images.Count).Take(20))}): ask the user which have the numbers, then from_page." : "")
                    : $"Pages {string.Join(", ", doc.ScanPages.Take(20))} have no text (a scan) and their pictures could not be made ({why}): ask the user to attach photos / screenshots of those pages to the chat.";
            }
            return r;
        }

        private static object Propose(ToolContext ctx, Params p, string tool, string root, string plan)
        {
            var name = CompanyStandardLogic.ValidName(p.Str("name"), tool);
            var existing = CompanyStandardLogic.Load(root, name, tool);
            if (existing == null) { var room = CompanyStandardLogic.RoomRefusal(root, name); if (room != null) throw ToolException.Invalid(room); }
            var list = new List<CompanyNumbers.Proposal>();
            if (p.Get("numbers") is List<object> items)
                foreach (var o in items.OfType<Dictionary<string, object>>())
                {
                    string S(string k) => o.TryGetValue(k, out var v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : "";
                    bool B(string k) => o.TryGetValue(k, out var v) && v is bool b && b;
                    double val = o.TryGetValue("value", out var vv) && vv is double dv ? dv : double.NaN;
                    var file = S("file");
                    if (file.Length > 0 && !B("from_user"))
                    {
                        file = LocalCopyOfDragged(file, tool); // I5T-02: the copy read_document read
                        try { CheckPathAllowed(ctx, file, AttachmentFolder(), tool); file = Path.GetFullPath(TraceLogic.PlainPath(file) ?? file); } catch (ToolException) { throw; } catch (Exception) { }
                    }
                    list.Add(new CompanyNumbers.Proposal { Code = S("code"), Value = val, Unit = S("unit"), Quote = S("quote"), Page = S("page"), File = file, FromImage = B("from_image"), FromUser = B("from_user") });
                }
            if (list.Count == 0) throw ToolException.Invalid($"{tool}: numbers is a list of {{code, value, unit, quote, page, file}} (from_image / from_user when so).");
            // the documents' text: those read in this session, else read now (the quotes are checked against the file itself)
            // Sửa KTI phần I1 (KTI-24 / 34g): the text kept by read_document while the file is unchanged, else read now (same size limit)
            var texts = new Dictionary<string, CompanyNumbers.DocText>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in list.Where(x => !x.FromUser && x.File.Length > 0).Select(x => x.File).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (!File.Exists(f)) continue;
                var fi = new FileInfo(f);
                var t = CompanyNumbers.FindDocument(f, fi.LastWriteTimeUtc, fi.Length);
                if (t == null && fi.Length <= (long)I1Numbers.MaxDocumentMb * 1024 * 1024 && MayRead(ctx, p, f)) // I5: never read a file the user did not allow
                {
                    try { t = Remember(f, DocumentText.Read(f, File.ReadAllBytes(f))); } catch (ToolException) { } catch (IOException) { }
                }
                if (t != null) texts[f] = t;
            }
            var rejected = new List<string>();
            var draft = CompanyNumbers.BuildReviewOf(name, existing == null, plan, list, texts, rejected);
            if (draft.Rows.Count == 0)
                throw ToolException.Invalid($"{tool}: no number could be proposed: {string.Join("; ", rejected.Take(10))}.");
            return ShowCard(draft, rejected, null);
        }

        /// <summary>Nâng cấp đợt I1: a result of a structure / MEP / infrastructure tool says which numbers came from the chosen company standard.</summary>
        /// <summary>Sửa KTI phần I1: keeps a document's text by page (quote keys made once) while the file is unchanged.</summary>
        private static CompanyNumbers.DocText Remember(string path, DocumentText.Result doc)
        {
            var fi = new FileInfo(path);
            var t = CompanyNumbers.DocText.Of(path, doc.Pages.Select(x => (x.Label, x.Text)), doc.ScanPages, fi.LastWriteTimeUtc, fi.Length);
            CompanyNumbers.RememberDocument(t);
            return t;
        }

        internal static object WithNumbersNote(object result, string tool)
        {
            if (CompanyNumbers.Active == null || !(result is Dictionary<string, object>)) return result;
            // Sửa KTI phần I1 (KTI-16): only the numbers this tool reads (never those of a tool outside the plan / work mode)
            var note = CompanyNumbers.UsedNoteFor(tool);
            if (note != null && result is Dictionary<string, object> d && !d.ContainsKey("company_numbers")) d["company_numbers"] = note;
            return result;
        }

        /// <summary>Keeps the draft and shows the review card in the chat; nothing is saved until the user presses "Lưu".</summary>
        private static object ShowCard(CompanyNumbers.Draft draft, List<string> rejected, string note)
        {
            CompanyNumbers.Keep(draft);
            bool shown = CompanyNumbers.RequestReview(draft);
            var r = new Dictionary<string, object>
            {
                ["review"] = draft.Id, ["standard"] = draft.Standard, ["new_standard"] = draft.NewStandard,
                ["rows"] = CompanyNumbers.RowsForClaude(draft),
                ["card"] = shown
                    ? "The review card is shown in the chat (Lưu / Bỏ). NOTHING is used until the user presses Lưu on it. End your turn now: tell the user in one or two sentences to check each row " +
                      "(the red ones are outside the usual range and not ticked; a row with two numbers needs a choice; read-from-picture rows need a careful check) and press Lưu. The answer comes as the next message."
                    : "The card could not be shown here (no chat palette): nothing was saved.",
            };
            if (rejected.Count > 0) r["left_out"] = rejected.Cast<object>().ToList();
            if (note != null) r["note"] = note;
            return r;
        }
    }
}

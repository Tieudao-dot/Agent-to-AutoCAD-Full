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
        private static readonly Dictionary<string, string> _documentText = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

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
                        return new Dictionary<string, object> { ["in_use"] = "(plugin defaults)", ["note"] = "Back to the plugin's default numbers (Quay về mặc định). The saved standards are kept." };
                    }
                    var s = CompanyNumbers.Choose(root, p.Str("name"));
                    return new Dictionary<string, object>
                    {
                        ["in_use"] = s.Name, ["numbers"] = s.Numbers.Count,
                        ["note"] = s.Numbers.Count == 0 ? "This standard has no numbers from documents yet: the tools keep the plugin's defaults." : "The structure / MEP / infrastructure tools now use its numbers; the others keep the defaults.",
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
                        ["standards"] = CompanyStandardLogic.List(root).Select(x => (object)$"{x.Name} ({x.Numbers.Count} số)").ToList(),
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

        private static string InputPath(ToolContext ctx, string file, string tool)
        {
            var path = (file ?? "").Trim().Trim('"');
            if (path.Length == 0) throw ToolException.Invalid($"{tool}: give the file (the path the user attached or typed).");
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
            var size = new FileInfo(path).Length;
            if (size > (long)I1Numbers.MaxDocumentMb * 1024 * 1024)
                throw ToolException.Invalid($"{tool}: the file is {size / 1048576.0:0.#} MB (at most {I1Numbers.MaxDocumentMb} MB). Ask the user for the part with the numbers (a few pages).");
            var doc = DocumentText.Read(path, File.ReadAllBytes(path));
            lock (_documentText) _documentText[path] = doc.AllText;
            int from = Math.Max(1, (int)p.Num("from_page", 1));
            var pages = new List<object>();
            int chars = 0, next = 0;
            foreach (var pg in doc.Pages.Where(x => x.Number >= from))
            {
                if (pages.Count >= I1Numbers.MaxPages || chars + pg.Text.Length > I1Numbers.MaxDocumentChars) { next = pg.Number; break; }
                pages.Add(new Dictionary<string, object> { ["page"] = pg.Label, ["text"] = pg.Text });
                chars += pg.Text.Length;
            }
            var r = new Dictionary<string, object>
            {
                ["file"] = path, ["kind"] = doc.Kind, ["pages_total"] = doc.PageCount, ["pages"] = pages,
                ["next"] = "Find the items of company_numbers action catalog; then company_numbers action propose with each number, its exact quote, page and file. " +
                    "No quote = no proposal. The user saves on the card.",
            };
            if (next > 0) r["more"] = $"Long document: call again with from_page {next} for the rest (the quotes of every part read are checked).";
            if (doc.Notes.Count > 0) r["notes"] = doc.Notes.Cast<object>().ToList();
            if (doc.ScanPages.Count > 0)
            {
                r["scan_pages"] = doc.ScanPages.Cast<object>().ToList();
                // a scan: the first pages as pictures for Claude to read (from_image: the card says "đọc từ ảnh, kiểm kỹ")
                var images = new List<object>();
                string why = null;
                foreach (var n in doc.ScanPages.Take(I1Numbers.MaxScanPages))
                {
                    var png = PdfPageImage.Render(path, n, 1600, out why);
                    if (png == null) break;
                    try { images.Add(new Dictionary<string, object> { ["page"] = $"tr. {n}", ["png_base64"] = Convert.ToBase64String(File.ReadAllBytes(png)) }); } catch (Exception) { }
                }
                if (images.Count > 0) r["page_images"] = images;
                r["scan_note"] = images.Count > 0
                    ? $"Pages {string.Join(", ", doc.ScanPages.Take(I1Numbers.MaxScanPages))} have no text (a scan): their pictures follow. A number read from them is proposed with from_image: true and the words you read as the quote." +
                      (doc.ScanPages.Count > I1Numbers.MaxScanPages ? $" {doc.ScanPages.Count - I1Numbers.MaxScanPages} more scanned pages were not sent: ask the user which pages have the numbers." : "")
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
                        try { CheckPathAllowed(ctx, file, AttachmentFolder(), tool); file = Path.GetFullPath(TraceLogic.PlainPath(file) ?? file); } catch (ToolException) { throw; } catch (Exception) { }
                    }
                    list.Add(new CompanyNumbers.Proposal { Code = S("code"), Value = val, Unit = S("unit"), Quote = S("quote"), Page = S("page"), File = file, FromImage = B("from_image"), FromUser = B("from_user") });
                }
            if (list.Count == 0) throw ToolException.Invalid($"{tool}: numbers is a list of {{code, value, unit, quote, page, file}} (from_image / from_user when so).");
            // the documents' text: those read in this session, else read now (the quotes are checked against the file itself)
            var texts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in list.Where(x => !x.FromUser && !x.FromImage && x.File.Length > 0).Select(x => x.File).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                string t;
                lock (_documentText) _documentText.TryGetValue(f, out t);
                if (t == null && File.Exists(f))
                {
                    try { t = DocumentText.Read(f, File.ReadAllBytes(f)).AllText; lock (_documentText) _documentText[f] = t; } catch (ToolException) { } catch (IOException) { }
                }
                if (t != null) texts[f] = t;
            }
            var rejected = new List<string>();
            var draft = CompanyNumbers.BuildReview(name, existing == null, plan, list, texts, rejected);
            if (draft.Rows.Count == 0)
                throw ToolException.Invalid($"{tool}: no number could be proposed: {string.Join("; ", rejected.Take(10))}.");
            return ShowCard(draft, rejected, null);
        }

        /// <summary>Nâng cấp đợt I1: a result of a structure / MEP / infrastructure tool says which numbers came from the chosen company standard.</summary>
        internal static object WithNumbersNote(object result, string tool)
        {
            if (CompanyNumbers.Active == null || !(result is Dictionary<string, object>)) return result;
            var groups = NumberCatalog.Items.Where(i => i.Tools.Contains(tool)).Select(i => i.Group).Distinct().ToArray();
            if (groups.Length == 0) return result;
            var note = CompanyNumbers.UsedNote(groups);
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

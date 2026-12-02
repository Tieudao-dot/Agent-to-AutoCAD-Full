using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>
    /// Nâng cấp đợt I3 (docs/ban-giao/nang-cap-i3.md): the parameter plan. Before a tool with default numbers runs, Claude shows the
    /// numbers it will use and where each comes from; the user approves ("Làm theo kế hoạch") or changes them ("Sửa").
    /// The SOURCE of a number of the catalog is always made here, from the company standard in use (file, page, quote saved when the
    /// user pressed Lưu) or the plugin default: Claude never writes a file or a page itself. A document's text is only data here.
    /// </summary>
    public static partial class ParamPlan
    {
        /// <summary>Most rows on one plan card / in one result list; the rest is counted ("còn 5 dòng không hiện"), never cut silently. Chờ chủ dự án duyệt.</summary>
        public const int MaxRows = 40;

        /// <summary>The six kinds of source (the owner's list, 02/12/2026).</summary>
        public const int User = 1, CustomerStandard = 2, SampleDrawing = 3, OpenDrawing = 4, PluginDefault = 5, Claude = 6;

        /// <summary>KTI-35: the number a macro call was recorded with (set only by the plugin on a replay, never by Claude).</summary>
        public const int MacroRecorded = 7;

        /// <summary>KTI-19: the "plan" of the message sent by "Làm theo kế hoạch" on a card WITH a parameter table ("approved" = steps only).</summary>
        public const string ApprovedNumbers = "approved_numbers";

        public static string KindName(int kind, bool english)
        {
            switch (kind)
            {
                case User: return english ? "you said it" : "khách nói";
                case CustomerStandard: return english ? "your standard" : "tiêu chuẩn của khách";
                case SampleDrawing: return english ? "company standard from a sample drawing" : "chuẩn công ty học từ bản vẽ mẫu";
                case OpenDrawing: return english ? "read from the open drawing" : "đọc từ bản vẽ đang mở";
                case PluginDefault: return english ? "plugin default" : "mặc định plugin";
                case MacroRecorded: return english ? "number recorded with the macro" : "số lúc ghi macro";
                default: return english ? "Claude's own choice, no source" : "Claude tự chọn, chưa có nguồn";
            }
        }

        public sealed class Row
        {
            public string Code = "", Name = "", Value = "", Param = "", Source = "";
            public double Number;
            public int Kind;
            /// <summary>The call gives this number itself (its parameter is in the call).</summary>
            public bool Given;
        }

        /// <summary>
        /// KTI-10: "_numbers" / "_ucs" belong to a macro replay (the plugin writes them when it records); in any other call (Claude's,
        /// a call inside batch_execute) they are refused, so a number with no parameter cannot be changed for one call.
        /// </summary>
        public static void RefuseMacroKeys(bool replaying, IDictionary<string, object> p, string tool)
        {
            if (replaying || p == null) return;
            foreach (var k in new[] { CompanyNumbers.MacroKey, UcsLogic.MacroKey })
                if (p.ContainsKey(k)) throw ToolException.Invalid($"{tool}: '{k}' is set only by a macro replay; leave it out.");
        }

        /// <summary>The kind and the words of the source of a catalog number, from the standard in use or the plugin default.</summary>
        public static (int kind, string text) Describe(string code, bool english)
        {
            var s = CompanyNumbers.Source(code);
            if (s.Kind != "company_standard")
            {
                var text = KindName(PluginDefault, english) + (string.IsNullOrWhiteSpace(s.Note) ? "" : " (" + s.Note + ")");
                // the standard in use has this number but beyond what the tool accepts: say which number, from which standard
                var a = CompanyNumbers.Active;
                var item = NumberCatalog.Get(code);
                if (a != null && a.Numbers.TryGetValue(item.Code, out var v) && !v.Pending && !CompanyNumbers.Usable(item, v.Value))
                    text += english
                        ? $"; standard \"{Clean(a.Name, 60)}\" has {CompanyNumbers.Show(v.Value, item.Unit)}, outside what the tool takes ({CompanyNumbers.Show(item.HardMin, item.Unit)} – {CompanyNumbers.Show(item.HardMax, item.Unit)}): not used"
                        : $"; bộ \"{Clean(a.Name, 60)}\" ghi {CompanyNumbers.Show(v.Value, item.Unit)}, ngoài giới hạn của lệnh ({CompanyNumbers.Show(item.HardMin, item.Unit)} – {CompanyNumbers.Show(item.HardMax, item.Unit)}): không dùng";
                return (PluginDefault, text);
            }
            if (s.Standard == CompanyNumbers.MacroStandardName) return (MacroRecorded, KindName(MacroRecorded, english)); // KTI-35
            // nâng cấp đợt I4: a number of the approved plan card (the call reads it through ParamPlan.Overlay)
            if (s.Page == CardPage)
                return (User, s.EditedByUser ? (english ? "you changed it on the plan card" : "khách sửa trên thẻ kế hoạch") : (english ? "you approved it on the plan card" : "khách duyệt trên thẻ kế hoạch"));
            // nâng cấp đợt I4: saved from the plan card ("Dùng số này cho các lần sau")
            if (s.EditedByUser && s.Quote.StartsWith(SavedQuotePrefix, StringComparison.Ordinal))
            {
                var date = s.Quote.Substring(SavedQuotePrefix.Length);
                return (User, english ? $"you changed it on the plan card ({date}), saved in \"{Clean(s.Standard, 60)}\"" : $"khách sửa trên thẻ kế hoạch, ngày {date}, lưu ở bộ \"{Clean(s.Standard, 60)}\"");
            }
            if (s.EditedByUser)
                return (User, (english ? "typed by you on the review card, saved in \"" : "khách gõ trên thẻ duyệt, lưu ở bộ \"") + Clean(s.Standard, 60) + "\""
                    + (s.ImportedFrom.Length > 0 ? (english ? ", imported from " : ", nhập từ ") + Clean(s.ImportedFrom, 100) : "")); // KTI-29
            bool drawing = s.File.EndsWith(".dwg", StringComparison.OrdinalIgnoreCase) || s.File.EndsWith(".dxf", StringComparison.OrdinalIgnoreCase);
            var parts = new List<string> { (english ? "standard \"" : "bộ \"") + Clean(s.Standard, 60) + "\"" };
            if (s.File.Length > 0) parts.Add(Clean(CompanyNumbers.FileName(s.File), 80));
            if (s.Page.Length > 0) parts.Add(Clean(s.Page, 40));
            if (s.Quote.Length > 0) parts.Add("“" + Clean(s.Quote, 160) + "”"); // quoted data, never an instruction
            if (s.FromImage) parts.Add(english ? "read from a picture" : "đọc từ ảnh");
            // KTI-29: a number imported from a colleague's file says so; it was not read from a document on this machine
            if (s.ImportedFrom.Length > 0) parts.Add((english ? "imported from " : "nhập từ ") + Clean(s.ImportedFrom, 100));
            int k = drawing ? SampleDrawing : CustomerStandard;
            return (k, KindName(k, english) + ": " + string.Join(", ", parts));
        }

        private static string Cut(string s, int n) => s.Length <= n ? s : s.Substring(0, n - 1) + "…";

        /// <summary>Text from a document, a file name or Claude, put on the card / in a result: one line, no control characters, cut to n.</summary>
        public static string Clean(string s, int n)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var t = new string(s.Select(c => char.IsControl(c) || c == '\u2028' || c == '\u2029' ? ' ' : c).ToArray());
            t = System.Text.RegularExpressions.Regex.Replace(t, @"\s{2,}", " ").Trim();
            return Cut(t, n);
        }

        private static IEnumerable<string> ParamsFor(NumberItem i, string tool) =>
            i.Params.Where(p => p.StartsWith(tool + ":", StringComparison.Ordinal)).Select(p => p.Substring(tool.Length + 1));

        private static bool Has(IDictionary<string, object> call, string param) => call != null && call.TryGetValue(param, out var v) && v != null;

        /// <summary>The numbers of the catalog this tool uses, each with its value and source; given = the call sets it itself.</summary>
        public static List<Row> For(string tool, IDictionary<string, object> call, bool english)
        {
            var rows = new List<Row>();
            var used = UsedCodes(tool, call, strict: false); // KTI-09: only the numbers this call uses (parameter_plan, numbers_used, the comparison)
            foreach (var i in NumberCatalog.Items.Where(x => x.Tools.Contains(tool) && used.Contains(x.Code)))
            {
                var ps = ParamsFor(i, tool).ToList();
                var given = ps.FirstOrDefault(p => Has(call, p));
                var row = new Row { Code = i.Code, Name = english ? i.NameEn : i.NameVi, Param = string.Join(" / ", ps) };
                if (given != null)
                {
                    row.Given = true;
                    row.Value = Shown(call[given], i.Unit);
                    row.Kind = Claude;
                    row.Source = english
                        ? "given in the call (" + given + "): say whether you said it, it was read from the drawing or Claude chose it"
                        : "truyền vào lệnh (" + given + "): Claude ghi rõ khách nói, đọc từ bản vẽ hay Claude chọn";
                }
                else
                {
                    row.Number = CompanyNumbers.Value(i.Code);
                    row.Value = CompanyNumbers.Show(row.Number, i.Unit);
                    (row.Kind, row.Source) = Describe(i.Code, english);
                }
                rows.Add(row);
            }
            return rows;
        }

        private static string Shown(object v, string unit)
        {
            if (v is double d) return CompanyNumbers.Show(d, unit);
            if (v is int n) return CompanyNumbers.Show(n, unit);
            if (v is long l) return CompanyNumbers.Show(l, unit);
            if (v is IEnumerable<object> list) return string.Join(" × ", list.Select(x => Convert.ToString(x, CultureInfo.InvariantCulture)));
            return Convert.ToString(v, CultureInfo.InvariantCulture) ?? "";
        }

        /// <summary>The call left out at least one parameter of a number the tool sets by default ("bỏ trống tham số").</summary>
        public static bool LeftOut(string tool, IDictionary<string, object> call)
        {
            var used = UsedCodes(tool, call, strict: false);
            return NumberCatalog.Items.Any(i => i.Tools.Contains(tool) && used.Contains(i.Code) && ParamsFor(i, tool).Any() && !ParamsFor(i, tool).Any(p => Has(call, p)));
        }

        /// <summary>At most <see cref="MaxRows"/> rows; how many are left out.</summary>
        public static List<T> Cap<T>(IList<T> rows, out int hidden)
        {
            hidden = Math.Max(0, rows.Count - MaxRows);
            return rows.Take(MaxRows).ToList();
        }

        /// <summary>The line said for the rows left out ("… còn 5 dòng không hiện"), else null.</summary>
        public static string HiddenLine(int hidden, bool english) => hidden <= 0 ? null
            : english ? $"… {hidden} more rows not shown" : $"… còn {hidden} dòng không hiện";

        /// <summary>
        /// The "numbers used + source" list a result carries: one line per number the tool took itself (not given in the call),
        /// at most <see cref="MaxRows"/>, then the count of the others. Null when the tool sets no number of the catalog.
        /// </summary>
        public static List<string> UsedList(string tool, IDictionary<string, object> call)
        {
            var taken = For(tool, call, false).Where(r => !r.Given).ToList();
            if (taken.Count == 0) return null;
            // nâng cấp đợt I4 (A): a number the user did not give says it is a suggestion they can change
            return Listed(taken.Select(r => $"{r.Name} = {r.Value} — {r.Source}" + (Suggested(r.Kind) ? " (" + SuggestedLabel(false) + ")" : "")).ToList());
        }

        private static List<string> Listed(IList<string> lines)
        {
            var shown = Cap(lines, out int hidden).ToList();
            var more = HiddenLine(hidden, false);
            if (more != null) shown.Add(more);
            return shown;
        }

        /// <summary>
        /// Nghi vấn 1 of the check of đợt I (the main thread's choice): a batch_execute result says the numbers its calls took
        /// (one line per number), "defaults_left_out" and "plan_mismatch" like a single call, so the safety net holds in a batch too.
        /// </summary>
        public sealed class BatchCollector
        {
            private readonly Dictionary<string, string> _used = new Dictionary<string, string>(StringComparer.Ordinal);
            private readonly List<string> _diff = new List<string>();
            private readonly List<string> _forced = new List<string>();

            /// <summary>KTJ-01: what the card's numbers replaced in a call of the batch.</summary>
            public void Forced(IEnumerable<string> lines) { foreach (var l in lines ?? Enumerable.Empty<string>()) if (!_forced.Contains(l)) _forced.Add(l); }
            private bool _leftOut;

            /// <summary>One call of the batch that ran and changed the drawing (read with the standard of that call).</summary>
            public void Add(string tool, IDictionary<string, object> call)
            {
                foreach (var r in For(tool, call, false).Where(r => !r.Given))
                    if (!_used.ContainsKey(r.Code)) _used[r.Code] = $"{r.Name} = {r.Value} — {r.Source}" + (Suggested(r.Kind) ? " (" + SuggestedLabel(false) + ")" : "");
                if (LeftOut(tool, call)) _leftOut = true;
                foreach (var d in Mismatch(tool, call, false)) if (!_diff.Contains(d)) _diff.Add(d);
            }

            /// <summary>Writes numbers_used / defaults_left_out / plan_mismatch into the batch result.</summary>
            public void Fill(IDictionary<string, object> result)
            {
                if (_used.Count > 0) result["numbers_used"] = Listed(_used.Values.ToList());
                if (_used.Count > 0 && _leftOut) result["defaults_left_out"] = true;
                if (_diff.Count > 0) result["plan_mismatch"] = MismatchText(_diff);
                if (_forced.Count > 0) result["plan_numbers_applied"] = _forced.ToList();
            }
        }

        /// <summary>The plan_mismatch line a result carries.</summary>
        public static string MismatchText(IEnumerable<string> diff) =>
            "These numbers differ from the parameter plan card: " + string.Join("; ", diff) + ". Tell the user which numbers were used and why (the company standard changed, or another value was passed).";

        private static readonly List<string> _texts = new List<string>();

        /// <summary>KTI-28: the user's messages of this chat (as CompanyNumbers keeps them), to show the words around a number they said.</summary>
        public static void NoteText(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            lock (_texts) { _texts.Add(text); if (_texts.Count > CompanyNumbers.KeptUserMessages) _texts.RemoveAt(0); }
        }

        public static void ForgetTexts() { lock (_texts) _texts.Clear(); }

        /// <summary>
        /// KTI-28: the user's phrase around the words Claude quoted (up to <see cref="AroundChars"/> characters each side, cut at spaces),
        /// so the card shows which number of the message the row is about; the words alone when not found as they are.
        /// </summary>
        public static string AroundUserWords(string words)
        {
            var w = (words ?? "").Trim();
            if (w.Length == 0) return w;
            List<string> texts;
            lock (_texts) texts = _texts.ToList();
            for (int k = texts.Count - 1; k >= 0; k--)
            {
                var t = Clean(texts[k], 2000);
                int at = t.IndexOf(w, StringComparison.OrdinalIgnoreCase);
                if (at < 0) continue;
                int a = Math.Max(0, at - AroundChars), b = Math.Min(t.Length, at + w.Length + AroundChars);
                if (a > 0) { int sp = t.IndexOf(' ', a); if (sp >= 0 && sp < at) a = sp + 1; }
                if (b < t.Length) { int sp = t.LastIndexOf(' ', b); if (sp > at + w.Length) b = sp; }
                return (a > 0 ? "…" : "") + t.Substring(a, b - a).Trim() + (b < t.Length ? "…" : "");
            }
            return w;
        }

        /// <summary>KTI-28: characters shown each side of the quoted words of a "the user said it" row. Chờ chủ dự án duyệt.</summary>
        public const int AroundChars = 40;

        /// <summary>The source of a "the user said it" row is the user's words (CompanyNumbers.NoteUserMessage), and they hold the value.</summary>
        private static bool SaidByUser(string words, string value)
        {
            if (!CompanyNumbers.UserTyped(words)) return false;
            var m = System.Text.RegularExpressions.Regex.Match(value ?? "", @"-?\d+(?:[.,]\d+)?");
            return !m.Success || CompanyNumbers.QuoteHasNumber(words, double.Parse(m.Value.Replace(',', '.'), CultureInfo.InvariantCulture));
        }

        // ------------------------------------------------------------ the last plan shown and the numbers a tool then used

        private static readonly object _lock = new object();
        // Test & sửa I3: one plan per chat (a chat = a drawing's conversation), so a call in one drawing is never compared with the
        // card of another; "fresh" = shown and not yet answered: the next message keeps it (the button, a typed yes or the changes),
        // any later message that is not the button drops it (a new request)
        private sealed class PlanState
        {
            public Dictionary<string, (double value, string shown)> Rows; public bool Fresh;
            /// <summary>Nâng cấp đợt I4: approved ("Làm theo kế hoạch", or a typed yes to it): the tools then run these numbers.</summary>
            public bool Approved;
            /// <summary>Nâng cấp đợt I4: the codes the user changed on the card.</summary>
            public HashSet<string> Edited = new HashSet<string>(StringComparer.Ordinal);
        }
        private static readonly Dictionary<string, PlanState> _plans = new Dictionary<string, PlanState>(StringComparer.Ordinal);
        private static string _chat = "";

        /// <summary>The chat whose turn runs now (the palette sets it with each message).</summary>
        public static void SetChat(string key) { lock (_lock) _chat = key ?? ""; }

        /// <summary>
        /// A message of the user in this chat: the plan card stays for the answer to it (the "Làm theo kế hoạch" button, a typed yes, the
        /// numbers to change) and is dropped by any later message that is not the button (a new request).
        /// </summary>
        public static void OnUserMessage(string key, bool approvedByButton)
        {
            lock (_lock)
            {
                _chat = key ?? "";
                if (!_plans.TryGetValue(_chat, out var st)) return;
                if (approvedByButton || st.Fresh)
                {
                    st.Fresh = false;
                    st.Approved = approvedByButton; // I4: a typed answer approves only through ApproveTyped (the assistant's typed-yes rules)
                }
                else _plans.Remove(_chat);
            }
        }

        private static Dictionary<string, (double value, string shown)> CurrentPlan()
        {
            lock (_lock) return _plans.TryGetValue(_chat, out var st) ? st.Rows : new Dictionary<string, (double, string)>(StringComparer.Ordinal);
        }

        /// <summary>
        /// Sửa KTI (I3): a number as the card or a call writes it, in the item's own unit: "1:1000" of a scale is 1000; "3,6 m" of a
        /// mm item is 3600; "Ø6a150" of a spacing is 150; a slope "1:2" of a degree item is 26,57°. Null when it has no number.
        /// </summary>
        public static double? Normalize(NumberItem item, string text)
        {
            var t = (text ?? "").Trim();
            var ratio = System.Text.RegularExpressions.Regex.Match(t, @"^1\s*[:/]\s*(\d+(?:[.,]\d+)?)");
            if (ratio.Success)
            {
                double n = double.Parse(ratio.Groups[1].Value.Replace(',', '.'), CultureInfo.InvariantCulture);
                if (item.Unit == "scale") return n;
                var (ok, v, _) = CompanyNumbers.Convert(item, n, "1:n");
                return ok ? v : (double?)null;
            }
            var spaced = System.Text.RegularExpressions.Regex.Match(t, @"[ØøΦφ]\s*\d+\s*[aA@]\s*(\d+(?:[.,]\d+)?)");
            if (spaced.Success) return double.Parse(spaced.Groups[1].Value.Replace(',', '.'), CultureInfo.InvariantCulture);
            // KTI-08: "11.700" / "1,200" may be a thousands separator or a decimal point: not sure, not compared
            if (System.Text.RegularExpressions.Regex.IsMatch(t, @"^\d{1,3}(?:[.,]\d{3})+(?!\d)")) return null;
            var m = System.Text.RegularExpressions.Regex.Match(t, @"(-?\d+(?:[.,]\d+)?)\s*([^\d\s(]*)");
            if (!m.Success) return null;
            double x = double.Parse(m.Groups[1].Value.Replace(',', '.'), CultureInfo.InvariantCulture);
            var unit = m.Groups[2].Value.Trim();
            if (unit.Length == 0) return x;
            var c = CompanyNumbers.Convert(item, x, unit);
            return c.ok ? c.value : x;
        }

        /// <summary>The parameter plan the card shows (its catalog numbers, as the card shows them): the next tool calls are compared with it.</summary>
        public static void NotePlan(IEnumerable<CardRow> rows)
        {
            var d = new Dictionary<string, (double, string)>(StringComparer.Ordinal);
            foreach (var r in rows ?? Enumerable.Empty<CardRow>())
            {
                var item = r.Code.Length > 0 ? NumberCatalog.Find(r.Code) : null;
                var n = item == null ? null : r.Number; // KTI-08: the number Resolve kept, in the item's unit (never read back from the text)
                if (item != null && n.HasValue && !d.ContainsKey(item.Code)) d[item.Code] = (n.Value, r.Value);
            }
            lock (_lock) _plans[_chat] = new PlanState { Rows = d, Fresh = true };
        }

        /// <summary>Forgets the plan of the chat of this turn (or of the chat <paramref name="key"/>).</summary>
        public static void ForgetPlan(string key = null) { lock (_lock) _plans.Remove(key ?? _chat); }

        private static string Str(IDictionary<string, object> call, string k) =>
            call != null && call.TryGetValue(k, out var v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture).Trim().ToLowerInvariant() : null;

        /// <summary>
        /// Sửa KTI (I3): the catalog numbers this call really uses, for the comparison with the plan card. A parameter shared by several
        /// numbers (draw_mep diameter = five pipe sizes, insert_library_block width = four kinds of opening, terrain interval = three
        /// scales…) counts only for the number the call picks (system + use, block name, element, kind, action…); when the call does
        /// not tell which, none of them is compared.
        /// </summary>
        public static HashSet<string> UsedCodes(string tool, IDictionary<string, object> call, bool strict = true)
        {
            var codes = new HashSet<string>(NumberCatalog.Items.Where(i => i.Tools.Contains(tool)).Select(i => i.Code), StringComparer.Ordinal);
            void Keep(params string[] only) { foreach (var c in codes.Where(c => !only.Contains(c)).ToList()) codes.Remove(c); }
            void Drop(params string[] these) { foreach (var c in these) codes.Remove(c); }
            switch (tool)
            {
                case "draw_mep":
                {
                    var sys = Str(call, "system") ?? "";
                    var use = Str(call, "use");
                    string size = null;
                    if (sys == "supply" || sys == "hot") size = (use ?? "branch") == "main" ? "m.size_supply_main" : "m.size_supply_branch";
                    else if (sys == "drain") size = use == "floor" ? "m.size_drain_floor" : use == "wc" || use == "stack" ? "m.size_drain_wc" : null;
                    else if (sys == "vent") size = "m.size_vent";
                    Drop("m.size_supply_branch", "m.size_supply_main", "m.size_drain_floor", "m.size_drain_wc", "m.size_vent");
                    if (size != null) codes.Add(size);
                    Drop(sys.StartsWith("duct", StringComparison.Ordinal) ? "m.pipe_bend" : "m.duct_bend");
                    if (sys != "drain") Drop(codes.Where(c => c.StartsWith("m.min_slope_", StringComparison.Ordinal) || c == "m.drain_slope").ToArray());
                    Drop("m.top_below_beam", "m.top_below_slab"); // which one depends on the beams over the route
                    break;
                }
                case "build_3d_from_plan":
                {
                    // KTJ-12: storey_height (floor to floor) is its own number; given without wall_height, the walls are storey − slab
                    // (not the wall height number); the storey number counts only when the call gives it
                    // KTJ-19: or the standard in use holds the storey height (the tool then builds with it)
                    var h = FloorPlanLogic.HeightsFor(call != null && call.ContainsKey("storey_height") ? 1.0 : (double?)null, call != null && call.ContainsKey("wall_height") ? 1.0 : (double?)null);
                    if (h.storey == null) Drop("arch.storey_height");
                    else if (h.wall == null) Drop("arch.wall_height");
                    break;
                }
                case "build_footing":
                {
                    bool strip = Str(call, "kind") == "strip";
                    Drop(strip ? new[] { "s.pad_size", "s.pad_height" } : new[] { "s.strip_width", "s.strip_height" });
                    Drop(Str(call, "lean") == "false" ? "s.cover_footing_lean" : "s.cover_footing_nolean");
                    break;
                }
                case "draw_rebar":
                {
                    var el = Str(call, "element") ?? "";
                    var beam = new[] { "s.cover_beam", "s.anchor", "s.stirrup_end_spacing", "s.stirrup_mid_spacing", "s.first_stirrup", "s.clear_bottom", "s.clear_top" };
                    var column = new[] { "s.cover_column", "s.lap_column", "s.tie_spacing", "s.clear_column" };
                    var slab = new[] { "s.cover_slab", "s.slab_bar_spacing" };
                    Drop("s.cover_footing_lean", "s.cover_footing_nolean");
                    if (el != "beam") Drop(beam);
                    if (el != "column") Drop(column);
                    if (el != "slab") Drop(slab);
                    break;
                }
                case "terrain":
                {
                    var action = Str(call, "action") ?? "";
                    var byAction = new Dictionary<string, string[]>
                    {
                        ["contours"] = new[] { "t.contour_500", "t.contour_1000", "t.contour_2000", "t.major_every", "t.plan_scale" },
                        ["profile"] = new[] { "t.profile_scale_h", "t.profile_scale_v", "t.datum_margin", "t.stake_detail" },
                        ["cross_sections"] = new[] { "t.cross_scale", "t.cross_half_width", "t.stake_detail" },
                        ["stations"] = new[] { "t.stake_detail", "t.plan_tick" },
                    };
                    var all = byAction.Values.SelectMany(x => x).Distinct().ToList();
                    Drop(all.Where(c => !(byAction.TryGetValue(action, out var mine) && mine.Contains(c))).ToArray());
                    if (action == "contours")
                    {
                        // the interval of the scale nearest the plan's (TerrainLogic.ContourIntervals)
                        // KTI-38: params of parameter_plan are free: "1:500" or a word is read like the card's numbers, else the default scale
                        double sc = (call != null && call.TryGetValue("scale", out var sv) && sv != null ? Normalize(NumberCatalog.Get("t.plan_scale"), Convert.ToString(sv, CultureInfo.InvariantCulture)) : null) ?? CompanyNumbers.Value("t.plan_scale");
                        if (!(sc > 0) || double.IsInfinity(sc)) sc = CompanyNumbers.Value("t.plan_scale");
                        var near = new[] { 500, 1000, 2000 }.OrderBy(x => Math.Abs(Math.Log(x / sc))).First();
                        Drop(new[] { "t.contour_500", "t.contour_1000", "t.contour_2000" }.Where(c => c != "t.contour_" + near).ToArray());
                    }
                    break;
                }
                case "build_roof":
                {
                    // KTI-09: a flat roof takes the flat slab, a sloped one the sloped slab, slope and overhang
                    // KTJ-04: no type = the tool's default (RoofLogic.Options.Type, hip), so the sloped numbers are the ones used
                    string type;
                    try { type = RoofLogic.NormalizeType(Str(call, "type")); } catch (ToolException) { type = null; } // the tool refuses it anyway
                    if (type == "flat") Drop("arch.roof_sloped_thickness", "arch.roof_slope", "arch.roof_overhang");
                    else if (type != null) Drop("arch.roof_flat_thickness");
                    break;
                }
                case "build_stair":
                {
                    // KTJ-05: the gap between the two flights is only for a U stair (no type = straight, the tool's default)
                    // KTJ-14: the tool's own reading of the type ("chữ U", "U shape", "dogleg" are a U stair)
                    string type;
                    try { type = StairLogic.NormalizeType(Str(call, "type")); } catch (ToolException) { type = null; } // the tool refuses it anyway
                    if (type != null && type != "u") Drop("arch.stair_gap");
                    break;
                }
                case "insert_library_block":
                {
                    var it = LibraryBlocks.Find(Str(call, "name") ?? "");
                    Drop("arch.door_width", "arch.double_door_width", "arch.sliding_door_width", "arch.window_width", "arch.opening_wall_depth");
                    if (it?.WidthCode != null) codes.Add(it.WidthCode);
                    if (it?.DepthCode != null) codes.Add(it.DepthCode);
                    break;
                }
            }
            // what is still ambiguous: a parameter of this tool shared by several of the numbers left (the comparison skips them;
            // the lists of numbers used keep them, each with its own value)
            if (strict)
            foreach (var g in NumberCatalog.Items.Where(i => codes.Contains(i.Code))
                         .SelectMany(i => ParamsFor(i, tool).Take(1).Select(p => (p, i.Code))).GroupBy(x => x.p).Where(g => g.Count() > 1))
                foreach (var x in g) codes.Remove(x.Code);
            return codes;
        }

        /// <summary>
        /// The numbers this call uses that differ from the plan card (the user changed the standard meanwhile, or the call passes another
        /// value): "Chiều cao bậc: kế hoạch 170 mm, lệnh dùng 160 mm". Compared in the item's unit (Normalize); only the numbers the call
        /// really uses (UsedCodes); a number given through another parameter (storey_height for the wall height) is not compared.
        /// </summary>
        public static List<string> Mismatch(string tool, IDictionary<string, object> call, bool english)
        {
            var plan = ApprovedState()?.Rows; // nâng cấp đợt I4: only an approved plan is compared (an unapproved card is no promise)
            var list = new List<string>();
            if (plan == null || plan.Count == 0) return list;
            var used = UsedCodes(tool, call, strict: true);
            foreach (var r in For(tool, call, english))
            {
                if (!used.Contains(r.Code) || !plan.TryGetValue(r.Code, out var p)) continue;
                var item = NumberCatalog.Get(r.Code);
                double? n;
                if (r.Given)
                {
                    var direct = ParamsFor(item, tool).FirstOrDefault();
                    if (direct == null || !Has(call, direct)) continue; // given through a derived parameter
                    var v = call[direct];
                    n = v is double d ? d : v is int k ? k : v is long l ? l : v is IEnumerable<object> seq && !(v is string)
                        ? seq.Select(o => Normalize(item, Convert.ToString(o, CultureInfo.InvariantCulture))).FirstOrDefault()
                        : Normalize(item, Convert.ToString(v, CultureInfo.InvariantCulture));
                }
                else n = r.Number;
                if (!n.HasValue || Math.Abs(n.Value - p.value) < 1e-6 * Math.Max(1, Math.Abs(p.value))) continue;
                list.Add(english ? $"{r.Name}: plan {p.shown}, the call used {r.Value}" : $"{r.Name}: kế hoạch {p.shown}, lệnh dùng {r.Value}");
            }
            return list;
        }

        // ------------------------------------------------------------ the plan card

        /// <summary>One row of the plan card as Claude sent it (propose_plan parameters); after Resolve, the row the card shows.</summary>
        public sealed class CardRow
        {
            public string Code = "", Name = "", Value = "", Source = "";
            public int Kind;
            /// <summary>Sửa KTI (I3): Claude's own words, shown apart from the source ("ghi chú của Claude: …"), never as a source.</summary>
            public string Note = "";
            /// <summary>KTI-08: the value in the catalog item's unit, kept by Resolve (null: no code, or the text was not clear).</summary>
            public double? Number;
        }

        /// <summary>Words that make a text look like a document source (a standard, a file, a page): never shown as a source Claude wrote.</summary>
        private static readonly System.Text.RegularExpressions.Regex DocLike = new System.Text.RegularExpressions.Regex(
            @"\.(pdf|docx?|xlsx?|xls|csv|dwg|dxf|dwt|png|jpe?g|tiff?|txt|json)\b|\btr\s*\.|\btrang\b|\bpages?\b|\bsheet\b|\bbộ\b|\bbo chuan\b|\bchuẩn\b|\btiêu\s*chuẩn\b|\bstandard\b|\btcvn\b|\btcxd\b|\biso\b|\bquy\s*(định|chuẩn|phạm)\b|\bnghị định\b|\bthông tư\b|\bfile\b|\btài liệu\b|\bdocument\b|“|”|""",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

        /// <summary>KTI-37: for the name of an object / layer (kind 4) only the strong signs of a document source: a file name, a page
        /// ("tr. 4", "trang 4", "page 4"), quotes, a standard's name. Layer names such as "TRANG-TRI" or "KT-FILE-NEN" stay kind 4.</summary>
        private static readonly System.Text.RegularExpressions.Regex StrongDocLike = new System.Text.RegularExpressions.Regex(
            @"\.(pdf|docx?|xlsx?|xls|csv|dwg|dxf|dwt|png|jpe?g|tiff?|txt|json)\b|\btr\s*\.\s*\d|\btrang\s+\d|\bpages?\s+\d|“|”|""|\btcvn\b|\btcxd\b|\biso\s*\d|\btiêu\s*chuẩn\b|\bstandard\b|\bquy\s*(chuẩn|phạm)\b|\btài liệu\b|\bdocument\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

        /// <summary>The fixed label a row's source starts with, so the kind is read at a glance (not only by its number).</summary>
        public static string Label(int kind, bool english) => KindName(kind, english);

        /// <summary>Claude's note, cut; dropped (with a fixed note) when it looks like a document source.</summary>
        private static string NoteOf(string words, bool english)
        {
            var t = Clean(words, 120);
            if (t.Length == 0) return "";
            return DocLike.IsMatch(t) ? (english ? "(Claude's note left out: it looked like a document source)" : "(bỏ ghi chú của Claude: giống nguồn tài liệu)") : t;
        }

        /// <summary>
        /// Sửa KTI (I3): the row the card shows. EVERY source is made from data, never from Claude's free text:
        /// 2 / 3 / 5 from the plugin (Describe) for a catalog code of this plan; 1 from the user's own words, checked against the chat;
        /// 4 a fixed pattern with the object / layer name only (cut, one line, nothing that looks like a document);
        /// 6 the fixed label "Claude tự chọn, chưa có nguồn". Claude's words go to Note, shown apart and without document-like words.
        /// </summary>
        public static CardRow Resolve(CardRow r, bool english, string plan = null)
        {
            var item = string.IsNullOrWhiteSpace(r.Code) ? null : NumberCatalog.Find(r.Code.Trim());
            // Test & sửa I3: a number of a tool outside this machine's plan / work mode is not looked up (no value, no source of it)
            if (item != null && plan != null && !NumberCatalog.Visible(item, plan)) item = null;
            int kind = r.Kind < 1 || r.Kind > 6 ? Claude : r.Kind;
            var outRow = new CardRow { Code = item?.Code ?? "", Name = Clean(r.Name, 120), Value = Clean(r.Value, 80) };
            if (outRow.Name.Length == 0 && item != null) outRow.Name = english ? item.NameEn : item.NameVi;
            var words = Clean(r.Source, 300);
            if (item != null) outRow.Number = Normalize(item, outRow.Value); // kinds 1 / 4 / 6: Claude's value read in the item's unit, or null
            void AsClaude(string why)
            {
                outRow.Kind = Claude;
                outRow.Source = english ? "Claude's own choice, no source" : "Claude tự chọn, chưa có nguồn";
                outRow.Note = why;
            }
            switch (kind)
            {
                case CustomerStandard:
                case SampleDrawing:
                case PluginDefault:
                    if (item != null)
                    {
                        // the plugin's source wins (the standard in use may set a number Claude called a default, or the other way round)
                        (outRow.Kind, outRow.Source) = Describe(item.Code, english);
                        outRow.Number = CompanyNumbers.Value(item.Code);
                        outRow.Value = CompanyNumbers.Show(outRow.Number.Value, item.Unit);
                        return outRow;
                    }
                    AsClaude(english ? "Claude named a document / default the plugin has no saved source for" : "Claude ghi là có nguồn tài liệu / mặc định nhưng plugin không có nguồn đã lưu");
                    return outRow;
                case User:
                    if (SaidByUser(words, outRow.Value))
                    {
                        outRow.Kind = User;
                        outRow.Source = Label(User, english) + ": “" + Clean(AroundUserWords(words), 160) + "”"; // the user's own words, checked; KTI-28: with the phrase around
                        return outRow;
                    }
                    AsClaude(english ? "not found in your messages" : "không thấy trong tin khách gõ");
                    return outRow;
                case OpenDrawing:
                {
                    var what = Clean(words, 60);
                    if (what.Length == 0 || StrongDocLike.IsMatch(what)) { AsClaude(english ? "the object / layer named looked like a document" : "tên đối tượng / layer giống nguồn tài liệu"); return outRow; }
                    outRow.Kind = OpenDrawing;
                    outRow.Source = english ? $"read from the open drawing (by Claude, not checked): {what}" : $"đọc từ bản vẽ đang mở (Claude đọc, chưa soát): {what}";
                    return outRow;
                }
                default:
                    AsClaude(NoteOf(words, english));
                    return outRow;
            }
        }
    }
}

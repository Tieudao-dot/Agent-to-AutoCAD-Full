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
    public static class ParamPlan
    {
        /// <summary>Most rows on one plan card / in one result list; the rest is counted ("còn 5 dòng không hiện"), never cut silently. Chờ chủ dự án duyệt.</summary>
        public const int MaxRows = 40;

        /// <summary>The six kinds of source (the owner's list, 02/12/2026).</summary>
        public const int User = 1, CustomerStandard = 2, SampleDrawing = 3, OpenDrawing = 4, PluginDefault = 5, Claude = 6;

        public static string KindName(int kind, bool english)
        {
            switch (kind)
            {
                case User: return english ? "you said it" : "khách nói";
                case CustomerStandard: return english ? "your standard" : "tiêu chuẩn của khách";
                case SampleDrawing: return english ? "company standard from a sample drawing" : "chuẩn công ty học từ bản vẽ mẫu";
                case OpenDrawing: return english ? "read from the open drawing" : "đọc từ bản vẽ đang mở";
                case PluginDefault: return english ? "plugin default" : "mặc định plugin";
                default: return english ? "chosen by Claude, check it" : "Claude chọn / suy ra, cần kiểm";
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
            if (s.EditedByUser)
                return (User, (english ? "typed by you on the review card, saved in \"" : "khách gõ trên thẻ duyệt, lưu ở bộ \"") + Clean(s.Standard, 60) + "\"");
            bool drawing = s.File.EndsWith(".dwg", StringComparison.OrdinalIgnoreCase) || s.File.EndsWith(".dxf", StringComparison.OrdinalIgnoreCase);
            var parts = new List<string> { (english ? "standard \"" : "bộ \"") + Clean(s.Standard, 60) + "\"" };
            if (s.File.Length > 0) parts.Add(Clean(CompanyNumbers.FileName(s.File), 80));
            if (s.Page.Length > 0) parts.Add(Clean(s.Page, 40));
            if (s.Quote.Length > 0) parts.Add("“" + Clean(s.Quote, 160) + "”"); // quoted data, never an instruction
            if (s.FromImage) parts.Add(english ? "read from a picture" : "đọc từ ảnh");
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
            foreach (var i in NumberCatalog.Items.Where(x => x.Tools.Contains(tool)))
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
        public static bool LeftOut(string tool, IDictionary<string, object> call) =>
            NumberCatalog.Items.Any(i => i.Tools.Contains(tool) && ParamsFor(i, tool).Any() && !ParamsFor(i, tool).Any(p => Has(call, p)));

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
            var shown = Cap(taken, out int hidden).Select(r => $"{r.Name} = {r.Value} — {r.Source}").ToList();
            var more = HiddenLine(hidden, false);
            if (more != null) shown.Add(more);
            return shown;
        }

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
        private sealed class PlanState { public Dictionary<string, (double value, string shown)> Rows; public bool Fresh; }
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
                if (approvedByButton || st.Fresh) st.Fresh = false;
                else _plans.Remove(_chat);
            }
        }

        private static Dictionary<string, (double value, string shown)> CurrentPlan()
        {
            lock (_lock) return _plans.TryGetValue(_chat, out var st) ? st.Rows : new Dictionary<string, (double, string)>(StringComparer.Ordinal);
        }

        private static double? FirstNumber(string s)
        {
            var m = System.Text.RegularExpressions.Regex.Match(s ?? "", @"-?\d+(?:[.,]\d+)?");
            return m.Success ? double.Parse(m.Value.Replace(',', '.'), CultureInfo.InvariantCulture) : (double?)null;
        }

        /// <summary>The parameter plan the card shows (its catalog numbers, as the card shows them): the next tool calls are compared with it.</summary>
        public static void NotePlan(IEnumerable<CardRow> rows)
        {
            var d = new Dictionary<string, (double, string)>(StringComparer.Ordinal);
            foreach (var r in rows ?? Enumerable.Empty<CardRow>())
            {
                var n = FirstNumber(r.Value);
                if (r.Code.Length > 0 && n.HasValue && !d.ContainsKey(r.Code)) d[r.Code] = (n.Value, r.Value);
            }
            lock (_lock) _plans[_chat] = new PlanState { Rows = d, Fresh = true };
        }

        /// <summary>Forgets the plan of the chat of this turn (or of the chat <paramref name="key"/>).</summary>
        public static void ForgetPlan(string key = null) { lock (_lock) _plans.Remove(key ?? _chat); }

        /// <summary>
        /// The numbers this call uses that differ from the plan card (the user changed the standard meanwhile, or the call passes another
        /// value): "Chiều cao bậc: kế hoạch 170 mm, lệnh dùng 160 mm". Empty when no plan has the tool's numbers.
        /// </summary>
        public static List<string> Mismatch(string tool, IDictionary<string, object> call, bool english)
        {
            Dictionary<string, (double value, string shown)> plan;
            plan = CurrentPlan();
            var list = new List<string>();
            if (plan.Count == 0) return list;
            foreach (var r in For(tool, call, english))
            {
                if (!plan.TryGetValue(r.Code, out var p)) continue;
                var used = r.Given ? FirstNumber(r.Value) : r.Number;
                if (!used.HasValue || Math.Abs(used.Value - p.value) < 1e-6) continue;
                list.Add(english ? $"{r.Name}: plan {p.shown}, the call used {r.Value}" : $"{r.Name}: kế hoạch {p.shown}, lệnh dùng {r.Value}");
            }
            return list;
        }

        // ------------------------------------------------------------ the plan card

        /// <summary>One row of the plan card as Claude sent it (propose_plan parameters).</summary>
        public sealed class CardRow
        {
            public string Code = "", Name = "", Value = "", Source = "";
            public int Kind;
        }

        /// <summary>
        /// The row the card shows. A number of the catalog with a document / default source (kinds 2, 3, 5) gets its value and source from
        /// the plugin, whatever Claude wrote. A kind 2 / 3 / 5 without a catalog code becomes
        /// kind 6 ("Claude chọn / suy ra") with Claude's words kept as a note: the card never shows a file or a page the plugin did not save.
        /// </summary>
        public static CardRow Resolve(CardRow r, bool english, string plan = null)
        {
            var item = string.IsNullOrWhiteSpace(r.Code) ? null : NumberCatalog.Find(r.Code.Trim());
            // Test & sửa I3: a number of a tool outside this machine's plan / work mode is not looked up (no value, no source of it)
            if (item != null && plan != null && !NumberCatalog.Visible(item, plan)) item = null;
            var outRow = new CardRow { Code = item?.Code ?? "", Name = Clean(r.Name, 120), Value = Clean(r.Value, 80), Kind = r.Kind < 1 || r.Kind > 6 ? Claude : r.Kind, Source = Clean(r.Source, 300) };
            if (outRow.Name.Length == 0 && item != null) outRow.Name = english ? item.NameEn : item.NameVi;
            if (outRow.Kind == CustomerStandard || outRow.Kind == SampleDrawing || outRow.Kind == PluginDefault)
            {
                if (item != null)
                {
                    // the plugin's source wins (the standard in use may set a number Claude called a default, or the other way round)
                    (outRow.Kind, outRow.Source) = Describe(item.Code, english);
                    outRow.Value = CompanyNumbers.Show(CompanyNumbers.Value(item.Code), item.Unit);
                    return outRow;
                }
                outRow.Source = (english ? "the plugin has no saved source for this; Claude wrote: " : "plugin không có nguồn đã lưu cho số này; Claude ghi: ") + Cut(outRow.Source, 160);
                outRow.Kind = Claude;
            }
            else if (outRow.Kind == User && !SaidByUser(outRow.Source, outRow.Value))
            {
                // "the user said it" only when the user's own messages in this chat have those words with that number
                outRow.Source = (english ? "not found in your messages; Claude wrote: " : "không thấy trong tin khách gõ; Claude ghi: ") + Cut(outRow.Source, 160);
                outRow.Kind = Claude;
            }
            else if (outRow.Kind == OpenDrawing)
                outRow.Source = (english ? "read by Claude, not checked: " : "Claude đọc, chưa soát: ") + outRow.Source;
            return outRow;
        }
    }
}

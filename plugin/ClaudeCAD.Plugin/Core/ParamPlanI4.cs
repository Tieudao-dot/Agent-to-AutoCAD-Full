using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>
    /// Nâng cấp đợt I4 (docs/ban-giao/nang-cap-i4.md): the parameter plan card the user edits. The numbers the plugin suggests stand
    /// out; each value can be changed on the card (checked like the review card of company_numbers); "Làm theo kế hoạch" makes the
    /// tools run exactly the card's numbers (the plugin keeps and enforces them, whatever Claude passes); a changed number can be saved
    /// for later into the chosen standard (or a new standard of the user's own); and a drawing tool that would use default numbers
    /// without an approved plan is stopped and the plugin shows the card itself (the gate).
    /// </summary>
    public static partial class ParamPlan
    {
        // ------------------------------------------------------------ A. suggested numbers

        /// <summary>A row the user did not give (plugin default, Claude's choice, read by Claude, a call's value): shown as a suggestion.</summary>
        public static bool Suggested(int kind) => kind == PluginDefault || kind == Claude || kind == OpenDrawing;

        /// <summary>The words a suggested row carries, on the card and in numbers_used.</summary>
        public static string SuggestedLabel(bool english) => english ? "suggested, you can change it" : "số đề xuất, cậu sửa được";

        // ------------------------------------------------------------ B. edits on the card

        /// <summary>One value of the card as the user left it (changed or not), with "use it next time" ticked or not.</summary>
        public sealed class CardEdit
        {
            public string Code = "", Name = "", Text = "";
            /// <summary>In the item's unit (null: a row without a catalog code, or not read).</summary>
            public double? Number;
            public bool Changed, SaveForLater;
        }

        /// <summary>How a value typed on the card reads: the number in the item's unit, and why it cannot be used / looks odd.</summary>
        public sealed class Check
        {
            public double? Number;
            /// <summary>Not a number of this item's unit, or beyond the hard limits: "Làm theo kế hoạch" stays off.</summary>
            public bool Blocks;
            /// <summary>Outside the usual range (red), still allowed.</summary>
            public bool OutOfRange;
            public string Why = "";
        }

        /// <summary>Checks a value typed on the card for a catalog number (the review card's rules: unit, usual range, hard limits).</summary>
        public static Check CheckValue(string code, string text, bool english)
        {
            var item = NumberCatalog.Find(code ?? "");
            var c = new Check();
            if (item == null) return c; // a row without a code: free text, nothing enforced
            var n = Normalize(item, text);
            if (!n.HasValue || double.IsNaN(n.Value) || double.IsInfinity(n.Value) || n.Value < 0)
            {
                c.Blocks = true;
                c.Why = english ? $"not a number ({item.Unit})" : $"không đọc được số ({item.Unit})";
                return c;
            }
            var v = item.Integer ? Math.Round(n.Value) : n.Value;
            c.Number = v;
            if (!item.WithinHardLimits(v))
            {
                c.Blocks = true;
                c.Why = english
                    ? $"beyond what the tool takes ({CompanyNumbers.Show(item.HardMin, item.Unit)} – {CompanyNumbers.Show(item.HardMax, item.Unit)})"
                    : $"ngoài giới hạn của lệnh ({CompanyNumbers.Show(item.HardMin, item.Unit)} – {CompanyNumbers.Show(item.HardMax, item.Unit)})";
                return c;
            }
            if (!item.InRange(v))
            {
                c.OutOfRange = true;
                c.Why = english
                    ? $"outside the usual range {CompanyNumbers.Show(item.Min, item.Unit)} – {CompanyNumbers.Show(item.Max, item.Unit)}"
                    : $"ngoài khoảng hợp lý {CompanyNumbers.Show(item.Min, item.Unit)} – {CompanyNumbers.Show(item.Max, item.Unit)}";
            }
            return c;
        }

        /// <summary>
        /// KTJ-15: the card's values as edits (the button and a typed yes both use this): each row with the text in its box and its "use
        /// it next time" tick. blocked = a changed value the tools cannot take (not a number of its unit, beyond the limits): not applied.
        /// </summary>
        public static (List<CardEdit> edits, bool blocked) EditsFromCard(IEnumerable<(CardRow row, string text, bool save)> boxes, bool english)
        {
            var list = new List<CardEdit>();
            bool blocked = false;
            foreach (var (row, text, save) in boxes ?? Enumerable.Empty<(CardRow, string, bool)>())
            {
                var t = (text ?? "").Trim();
                bool changed = t != (row.Value ?? "").Trim();
                var check = changed ? CheckValue(row.Code, t, english) : new Check { Number = row.Number };
                if (changed && check.Blocks) blocked = true;
                list.Add(new CardEdit { Code = row.Code, Name = row.Name, Text = t, Number = check.Number ?? row.Number, Changed = changed, SaveForLater = changed && save });
            }
            return (list, blocked);
        }

        /// <summary>
        /// "Làm theo kế hoạch" with the card's values: the plan of this chat takes the user's numbers (changed rows marked as such);
        /// a value that does not pass CheckValue is ignored (the card never lets it through). Returns the changed rows.
        /// </summary>
        public static List<CardEdit> ApplyEdits(IEnumerable<CardEdit> edits)
        {
            var changed = new List<CardEdit>();
            lock (_lock)
            {
                if (!_plans.TryGetValue(_chat, out var st)) st = _plans[_chat] = new PlanState { Rows = new Dictionary<string, (double, string)>(StringComparer.Ordinal) };
                foreach (var e in edits ?? Enumerable.Empty<CardEdit>())
                {
                    if (!e.Changed) continue;
                    changed.Add(e);
                    var item = NumberCatalog.Find(e.Code ?? "");
                    if (item == null || !e.Number.HasValue || !item.WithinHardLimits(e.Number.Value)) continue;
                    st.Rows[item.Code] = (e.Number.Value, CompanyNumbers.Show(e.Number.Value, item.Unit));
                    st.Edited.Add(item.Code);
                }
            }
            return changed;
        }

        /// <summary>The assistant found a typed yes to the parameter plan card (its typed-confirmation rules): the plan is approved.</summary>
        public static void ApproveTyped() { lock (_lock) if (_plans.TryGetValue(_chat, out var st)) st.Approved = true; }

        /// <summary>The approved plan of this chat (null: none approved in this turn).</summary>
        private static PlanState ApprovedState() { lock (_lock) return _plans.TryGetValue(_chat, out var st) && st.Approved ? st : null; }

        public static bool HasApprovedPlan => ApprovedState() != null;

        /// <summary>
        /// KTJ-12: the numbers of an approved card that cannot build together (wall + slab higher than the storey): the tool's refusal
        /// says so, so Claude shows the card again for the user to fix one (Enforce keeps the card's numbers, so passing others loops).
        /// </summary>
        /// <summary>KTJ-24: the number of the approved plan card for this code (the user's edit or the card's suggestion), else null.</summary>
        public static double? ApprovedValue(string code)
        {
            var st = ApprovedState();
            return st != null && st.Rows.TryGetValue(code, out var v) ? v.value : (double?)null;
        }

        public static string ContradictionHint(bool english) => HasApprovedPlan
            ? (english ? " The approved plan card has these numbers: show the card again (propose_plan) so the user changes one of them; other numbers in the call are replaced by the card's."
                       : " The approved plan card has these numbers: show the card again (propose_plan) so the user changes one of them; other numbers in the call are replaced by the card's.")
            : "";

        /// <summary>The chat whose turn runs now (a card belongs to the chat it was shown in).</summary>
        public static string CurrentChat { get { lock (_lock) return _chat; } }

        /// <summary>The page mark of a number the overlay takes from the approved card.</summary>
        public const string CardPage = "<thẻ kế hoạch>";

        /// <summary>
        /// The standard a call reads while an approved plan holds numbers that differ from the standard in use: the standard in use with
        /// the card's numbers over it (their source: "khách sửa trên thẻ kế hoạch" or "khách duyệt trên thẻ kế hoạch"). Null when nothing differs.
        /// </summary>
        public static CompanyStandard Overlay()
        {
            var st = ApprovedState();
            if (st == null) return null;
            CompanyStandard over = null;
            foreach (var kv in st.Rows)
            {
                var item = NumberCatalog.Find(kv.Key);
                if (item == null || !item.WithinHardLimits(kv.Value.value) || Math.Abs(CompanyNumbers.Value(item.Code) - kv.Value.value) < 1e-9) continue;
                if (over == null)
                {
                    var a = CompanyNumbers.Active;
                    over = new CompanyStandard { Name = a?.Name ?? CardPage };
                    if (a != null) foreach (var n in a.Numbers) over.Numbers[n.Key] = n.Value;
                }
                over.Numbers[item.Code] = new NumberValue { Value = kv.Value.value, Page = CardPage, EditedByUser = st.Edited.Contains(item.Code) };
            }
            return over;
        }

        /// <summary>
        /// The call's own parameters for the approved numbers: a numeric parameter Claude passes with another value than the card's is set
        /// to the card's (only for the number the call really uses, UsedCodes strict). Returns the parameters to run (a copy when changed)
        /// and what was set, for the result.
        /// </summary>
        public static (Dictionary<string, object> call, List<string> forced) Enforce(string tool, Dictionary<string, object> call, bool english)
        {
            var st = ApprovedState();
            var forced = new List<string>();
            if (st == null || call == null) return (call, forced);
            Dictionary<string, object> outCall = call;
            foreach (var code in UsedCodes(tool, call, strict: true))
            {
                if (!st.Rows.TryGetValue(code, out var want)) continue;
                var item = NumberCatalog.Get(code);
                var direct = ParamsFor(item, tool).FirstOrDefault();
                if (direct == null || !Has(call, direct)) continue; // left out: the overlay gives the card's number
                // KTJ-01: by the parameter, whatever the type of its value ("190", "190mm", "1,9 m", [1500, 1500], "Ø6a190")
                var (ok, replaced, given) = WithCardNumber(item, call[direct], want.value);
                if (ok) continue; // already the card's number
                if (ReferenceEquals(outCall, call)) outCall = new Dictionary<string, object>(call);
                outCall[direct] = replaced;
                forced.Add(english ? $"{item.NameEn}: {given} → {want.shown} (the plan card)" : $"{item.NameVi}: {given} → {want.shown} (thẻ kế hoạch)");
            }
            return (outCall, forced);
        }

        /// <summary>
        /// KTJ-01: a parameter value set to the card's number, kept in the form the tool reads: a number stays a number; "Ø6a190" keeps its
        /// bar and takes the card's spacing ("Ø6a150"); a list of numbers ([B, L] of a pad) takes the card's number in every place; any
        /// other value (a string "190", "190mm", "1,9 m", something unreadable) becomes the card's number. Returns whether it already was.
        /// </summary>
        private static (bool same, object value, string shown) WithCardNumber(NumberItem item, object v, double want)
        {
            bool Same(double? x) => x.HasValue && Math.Abs(x.Value - want) < 1e-9;
            switch (v)
            {
                case double d: return (Same(d), want, CompanyNumbers.Show(d, item.Unit));
                case int n: return (Same(n), want, CompanyNumbers.Show(n, item.Unit));
                case long l: return (Same(l), want, CompanyNumbers.Show(l, item.Unit));
                case string str:
                {
                    var spec = System.Text.RegularExpressions.Regex.Match(str, @"^(\s*\d*\s*[ØøΦφ]\s*\d+\s*[aA@]\s*)(\d+(?:[.,]\d+)?)(.*)$");
                    if (spec.Success)
                    {
                        var sp = double.Parse(spec.Groups[2].Value.Replace(',', '.'), CultureInfo.InvariantCulture);
                        return (Same(sp), spec.Groups[1].Value + want.ToString("0.###", CultureInfo.InvariantCulture) + spec.Groups[3].Value, str.Trim());
                    }
                    return (Same(Normalize(item, str)), want, Clean(str, 40));
                }
                case IEnumerable<object> list:
                {
                    var items = list.ToList();
                    var nums = items.Select(o => o is string os ? Normalize(item, os) : o is double || o is int || o is long ? System.Convert.ToDouble(o, CultureInfo.InvariantCulture) : (double?)null).ToList();
                    bool all = nums.Count > 0 && nums.All(Same);
                    return (all, items.Select(_ => (object)want).ToList(), "[" + string.Join(", ", items.Select(o => System.Convert.ToString(o, CultureInfo.InvariantCulture))) + "]");
                }
                default:
                    return (false, want, System.Convert.ToString(v, CultureInfo.InvariantCulture) ?? "");
            }
        }

        // ------------------------------------------------------------ C. save for later

        /// <summary>The name of the user's own standard made when none is chosen ("Số riêng 02-12-2026").</summary>
        public static string OwnStandardName(DateTime now, bool english) =>
            (english ? "My numbers " : "Số riêng ") + now.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture);

        /// <summary>The quote a number saved from the plan card keeps ("khách sửa trên thẻ kế hoạch, ngày 02/12/2026").</summary>
        public static string SavedQuote(DateTime now) => SavedQuotePrefix + now.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

        /// <summary>The start of that quote (stored data, in Vietnamese in every language; Describe shows it in the UI language).</summary>
        public const string SavedQuotePrefix = "khách sửa trên thẻ kế hoạch, ngày "; // vi-data

        /// <summary>
        /// "Dùng số này cho các lần sau": the ticked rows go into the standard in use, or a new standard of the user's own (then chosen),
        /// through the save of company_numbers (hard limits, 20 standards). Returns (standard name, how many saved, refused rows).
        /// </summary>
        public static (string standard, int saved, List<string> refused) SaveForLater(string root, IEnumerable<CardEdit> edits, string plan, DateTime now, bool english)
        {
            var refused = new List<string>();
            var rows = new List<CompanyNumbers.ReviewRow>();
            var decisions = new List<CompanyNumbers.Decision>();
            foreach (var e in edits ?? Enumerable.Empty<CardEdit>())
            {
                if (!e.SaveForLater || !e.Changed || !e.Number.HasValue) continue;
                var item = NumberCatalog.Find(e.Code ?? "");
                if (item == null || (plan != null && !NumberCatalog.Visible(item, plan))) continue;
                if (CompanyNumbers.Active != null && Math.Abs(CompanyNumbers.Value(item.Code) - e.Number.Value) < 1e-9) continue; // I4T-03: "120" retyped as "120": nothing to save
                rows.Add(new CompanyNumbers.ReviewRow
                {
                    Item = item, Current = CompanyNumbers.Value(item.Code),
                    Candidates = { new CompanyNumbers.Candidate { Value = e.Number.Value, Quote = SavedQuote(now), FromUser = true, Original = CompanyNumbers.Show(e.Number.Value, item.Unit) } },
                });
                decisions.Add(new CompanyNumbers.Decision { Code = item.Code, Accept = true, Value = e.Number.Value });
            }
            if (rows.Count == 0) return (null, 0, refused);
            var name = CompanyNumbers.Active?.Name ?? OwnStandardName(now, english);
            var d = new CompanyNumbers.Draft { Standard = name, NewStandard = CompanyNumbers.Active == null, Rows = rows };
            var (s, saved) = CompanyNumbers.Save(root, d, decisions, use: CompanyNumbers.Active == null, now: now, refused: refused);
            return (s?.Name, saved, refused);
        }

        // ------------------------------------------------------------ D. the gate

        /// <summary>
        /// The numbers this call would take by default (parameter left out) that no approved plan of this turn holds. Empty: the call runs
        /// (every number given, a read-only call, a tool without catalog numbers, or all of them approved).
        /// </summary>
        public static List<string> Uncovered(string tool, IDictionary<string, object> call)
        {
            var st = ApprovedState();
            var used = UsedCodes(tool, call, strict: false);
            var list = new List<string>();
            foreach (var i in NumberCatalog.Items.Where(x => x.Tools.Contains(tool) && used.Contains(x.Code)))
            {
                var ps = ParamsFor(i, tool).ToList();
                if (ps.Count == 0) continue;
                // người rà I4, điểm 4: a number given in the call counts as the user's only when the user's messages of this chat hold it
                var given = ps.FirstOrDefault(p => Has(call, p));
                if (given != null && UserGave(i, call[given])) continue;
                if (st != null && st.Rows.ContainsKey(i.Code)) continue;
                list.Add(i.Code);
            }
            return list;
        }

        /// <summary>
        /// Người rà I4, điểm 4: the user wrote this value in a message of this chat (whole number match, CompanyNumbers.QuoteHasNumber; a
        /// mm item also as m / cm, "3,3 m" for 3300); a text value ("Ø6a150") as words of the user's message (UserTyped, ≥ 4 characters).
        /// Messages of another chat never count (ForgetTexts when the chat changes).
        /// </summary>
        public static bool UserGave(NumberItem item, object value)
        {
            List<string> texts;
            lock (_texts) texts = _texts.ToList();
            if (texts.Count == 0 || value == null) return false;
            if (value is double || value is int || value is long)
            {
                double x = System.Convert.ToDouble(value, CultureInfo.InvariantCulture);
                // Test & sửa I4 (I4T-01): the number as the user wrote it, with its unit: 3300 as "3300" / "3300 mm" / "3,3 m" / "330 cm".
                // A bare small number ("nhà 3 tầng", "trục 12") is not the user giving 3000 mm or 120 mm: then the card asks.
                var forms = new List<(double v, string unit)> { (x, item.Unit) };
                if (item.Unit == "mm") { forms.Add((x / 1000, "m")); forms.Add((x / 10, "cm")); }
                // KTJ-02: a file path / name is not the user giving a number ("QD-180.pdf"); a number counts only for the item the user
                // names right before it in the same clause ("bậc cao 150 mm" is the riser, never the tread)
                foreach (var t in texts)
                    foreach (var clause in Clauses(StripPaths(t)))
                    {
                        // KTJ-20: "dầm 220x400" (beam B × H): the first is the width, the second the height
                        if (item.Code == "arch.beam_width" || item.Code == "arch.beam_height")
                            foreach (System.Text.RegularExpressions.Match bh in BeamSize.Matches(clause))
                            {
                                var g = bh.Groups[item.Code == "arch.beam_width" ? 1 : 2].Value.Replace(',', '.');
                                if (double.TryParse(g, NumberStyles.Float, CultureInfo.InvariantCulture, out var bv) && Math.Abs(bv - x) < 1e-9) return true;
                            }
                        // KTJ-20: a number belongs to the words since the previous size in the clause ("cửa sổ rộng 1200 cao 1500": 1500
                        // is "cao" of the same "cửa sổ", not "rộng"); a bare small count ("tầng 1 cao 3600") does not cut the words
                        var cut = 0;
                        var said = SizeForms(clause);
                        foreach (System.Text.RegularExpressions.Match m in NumberInText.Matches(said))
                        {
                            if (!double.TryParse(m.Value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var n)) continue;
                            var after = System.Text.RegularExpressions.Regex.Match(said.Substring(m.Index + m.Length), @"^\s*([\p{L}%‰°]+)");
                            var unit = after.Success ? after.Groups[1].Value.ToLowerInvariant() : "";
                            if (forms.Any(f => Math.Abs(f.v - n) < 1e-9 && WrittenWith(unit, f.unit, f.v, f.unit == item.Unit))
                                && !Denied(said.Substring(0, m.Index), said.Substring(m.Index + m.Length))
                                && NamedBefore(item, Subject(said.Substring(0, cut)) + " " + said.Substring(cut, m.Index - cut))) return true;
                            var isUnit = Units.Contains(unit);
                            if (isUnit || Math.Abs(n) >= 10) cut = m.Index + m.Length + (isUnit ? after.Length : 0);
                        }
                    }
                return false;
            }
            var s = System.Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
            return s.Trim().Length >= 4 && CompanyNumbers.UserTyped(s);
        }

        /// <summary>
        /// KTJ-22: the size forms people write with a letter stuck to the number, as plain sizes: a spacing "a150" / "@150" (the bar "Ø6"
        /// before it left out) and a pipe "D25" / "DN25" as "150 mm" / "25 mm"; "1500x1500" as two numbers. "40d", "1.5D", "1:500", "2%"
        /// already read as a number and its unit.
        /// </summary>
        public static string SizeForms(string clause)
        {
            var t = clause ?? "";
            t = System.Text.RegularExpressions.Regex.Replace(t, @"[ØøφΦ]\s?\d+(?:[.,]\d+)?\s?(?=[a@]\s?\d)", " ");
            // KTJ-23: a loose "a 150" is not read as a spacing, nor as a bare size
            t = System.Text.RegularExpressions.Regex.Replace(t, @"(?<![\p{L}\d])[a@]\s+\d+(?:[.,]\d+)?", " ");
            // KTJ-23: only stuck to the number ("a150", not "a 150"), not part of a code ("KT-D25", "D25-01") nor after "mã" / "code"
            t = System.Text.RegularExpressions.Regex.Replace(t, @"(?<![\p{L}\-_/])[a@](\d+)(?![\d.,\-_/\p{L}])", m => CodeBefore(t, m.Index) ? m.Value : " " + m.Groups[1].Value + " mm");
            t = System.Text.RegularExpressions.Regex.Replace(t, @"(?<![\p{L}\d.,\-_/])(?:DN|D)(\d+)(?![\d.,\-_/\p{L}])", m => CodeBefore(t, m.Index) ? m.Value : " " + m.Groups[1].Value + " mm", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            t = System.Text.RegularExpressions.Regex.Replace(t, @"(\d)\s*[x×*]\s*(?=\d)", "$1 x ");
            return t;
        }

        /// <summary>KTJ-23: the word right before is "mã" / "ký hiệu" / "code" / "ref" / "số hiệu": a name of a part, not a size.</summary>
        private static bool CodeBefore(string text, int at)
        {
            var w = System.Text.RegularExpressions.Regex.Matches(text.Substring(0, at).ToLowerInvariant(), @"\p{L}+").Cast<System.Text.RegularExpressions.Match>().Select(x => x.Value).ToList();
            if (w.Count == 0) return false;
            var last = w[w.Count - 1];
            return last == "mã" || last == "code" || last == "ref" || last == "hiệu" || last == "id" || last == "no";
        }

        /// <summary>KTJ-23: a number the user says is wrong ("a150 sai", "không phải 150", "150 nhầm") is not the one they give.</summary>
        private static bool Denied(string before, string after)
        {
            var b = " " + System.Text.RegularExpressions.Regex.Replace((before ?? "").ToLowerInvariant(), @"[^\p{L}\d]+", " ").Trim() + " ";
            var a = System.Text.RegularExpressions.Regex.Replace((after ?? "").ToLowerInvariant(), @"[^\p{L}\d]+", " ").Trim();
            var nextNumber = System.Text.RegularExpressions.Regex.Match(a, @"\d");
            if (nextNumber.Success) a = a.Substring(0, nextNumber.Index);
            var aw = a.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (aw.Take(3).Any(x => x == "sai" || x == "nhầm" || x == "wrong" || x == "bỏ" || x == "cũ" || x == "old")) return true;
            return b.EndsWith(" không phải ") || b.EndsWith(" chứ không phải ") || b.EndsWith(" không ") || b.EndsWith(" not ") || b.EndsWith(" instead of ") || b.EndsWith(" thay vì ");
        }

        /// <summary>KTJ-20: the words of a clause before the previous size, without the measure words ("cửa sổ rộng" → "cửa sổ"): the thing the next size is of.</summary>
        private static string Subject(string earlier) => string.Join(" ",
            System.Text.RegularExpressions.Regex.Split((earlier ?? "").ToLowerInvariant(), @"[^\p{L}]+").Where(w => w.Length > 0 && !MeasureWords.Contains(w) && !Units.Contains(w)));

        private static readonly HashSet<string> MeasureWords = new HashSet<string>(StringComparer.Ordinal)
        {
            "cao", "rộng", "dày", "dài", "sâu", "cách", "độ", "height", "high", "width", "wide", "thick", "thickness", "depth", "deep", "length", "long",
        };

        private static readonly System.Text.RegularExpressions.Regex BeamSize = new System.Text.RegularExpressions.Regex(@"(?:dầm|beam)[^\d]{0,12}?(\d+(?:[.,]\d+)?)\s*[x×*]\s*(\d+(?:[.,]\d+)?)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        private static readonly System.Text.RegularExpressions.Regex NumberInText = new System.Text.RegularExpressions.Regex(@"(?<![\p{L}\d.,])\d+(?:[.,]\d+)?(?![\d])");

        /// <summary>KTJ-02: a message without its file paths and file names (a dropped "D:\DuAn\QD-180.pdf" gives no number).</summary>
        public static string StripPaths(string text)
        {
            var t = text ?? "";
            t = System.Text.RegularExpressions.Regex.Replace(t, @"""[^""]*\\[^""]*""", " ");
            // KTJ-13: only real paths (a "\\", a drive "X:" or a file name below); "1/100" or "1/2" is a number, not a path
            t = System.Text.RegularExpressions.Regex.Replace(t, @"(?:[A-Za-z]:[\\/]|\\\\)[^\s""]*|[^\s""]*\\[^\s""]*", " ");
            t = System.Text.RegularExpressions.Regex.Replace(t, @"[^\s""]+\.(?:pdf|docx?|xlsx?|xls|csv|txt|dwg|dxf|dwt|png|jpe?g|tiff?|json|zip)\b", " ", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            return t;
        }

        /// <summary>The clauses of a message: a number belongs to the words of its own clause ("3,3 m" keeps its decimal comma).</summary>
        private static IEnumerable<string> Clauses(string text) =>
            System.Text.RegularExpressions.Regex.Split(text ?? "", @",\s|;|\.\s|\.$|\n|\r").Where(c => c.Trim().Length > 0);

        private static readonly HashSet<string> NameStopWords = new HashSet<string>(StringComparer.Ordinal)
        {
            "chiều", "bề", "của", "mặc", "định", "khi", "không", "cho", "có", "thì", "quá", "và", "một", "mẫu", "lớn", "nhất", "nhỏ", "các", "từ", "trong", "ghi",
            // KTJ-20: English names count whatever the interface language
            "of", "the", "a", "an", "when", "to", "this", "many", "in", "on", "it", "not", "from", "above", "below", "between", "max", "min",
        };

        /// <summary>
        /// KTJ-02 / 13 / 20: the user names this item in the words right before the number (since the previous size of the clause): one name
        /// of the item (its catalog name in Vietnamese or English, or a short name below; never the document-search keywords) with all its
        /// words there and no word that names a neighbour. Another item of the same group that the same words name just as well (a different
        /// tool parameter, not a more specific name of this one) makes it ambiguous: then it does not count (the card asks).
        /// </summary>
        public static bool NamedBefore(NumberItem item, string before)
        {
            var said = System.Text.RegularExpressions.Regex.Split((before ?? "").ToLowerInvariant(), @"[^\p{L}\d]+").Where(w => w.Length > 0).ToList();
            if (said.Count == 0) return false;
            var mine = BestName(item, said);
            if (mine == null) return false;
            var myParams = new HashSet<string>(item.Params ?? new string[0]);
            foreach (var other in NumberCatalog.Items)
            {
                if (other.Code == item.Code || other.Group != item.Group || other.Params == null || other.Params.Length == 0) continue;
                if (other.Params.Any(myParams.Contains)) continue; // the same parameter (flat / sloped roof thickness, door / window width)
                var theirs = BestName(other, said);
                if (theirs == null) continue;
                if (!(mine.Count > theirs.Count && theirs.All(mine.Contains))) return false; // ambiguous
            }
            return true;
        }

        /// <summary>The longest name of the item whose words are all said (no "not" word said), without filler words; null when none.</summary>
        private static List<string> BestName(NumberItem item, List<string> said)
        {
            List<string> best = null;
            foreach (var name in NamesOf(item))
            {
                var words = name.words.Where(w => !NameStopWords.Contains(w)).ToList();
                if (words.Count == 0 || !words.All(w => said.Contains(w))) continue;
                if (name.not.Any(w => said.Contains(w))) continue;
                if (best == null || words.Count > best.Count) best = words;
            }
            return best;
        }

        /// <summary>KTJ-13 / 20: short names people write (words all present, none of "not" present), Vietnamese and English, by catalog code.</summary>
        private static readonly Dictionary<string, (string say, string not)[]> ShortNames = new Dictionary<string, (string, string)[]>(StringComparer.Ordinal)
        {
            ["arch.stair_riser"] = new[] { ("bậc cao", ""), ("cổ bậc", ""), ("bậc", "rộng mặt vế bản tầng số khe"), ("riser", ""), ("step height", "") },
            ["arch.stair_tread"] = new[] { ("rộng bậc", ""), ("mặt bậc", ""), ("bước thang", ""), ("tread", ""), ("going", "") },
            ["arch.stair_width"] = new[] { ("vế", "bản khe giữa hở giếng số"), ("rộng thang", "bậc"), ("stair width", ""), ("flight width", ""), ("stair wide", "") },
            ["arch.stair_waist"] = new[] { ("bản thang", ""), ("chiếu nghỉ dày", ""), ("dày chiếu nghỉ", ""), ("waist", ""), ("landing thickness", "") },
            ["arch.stair_gap"] = new[] { ("khe", "dưới chân lan can"), ("giếng thang", ""), ("khoảng hở", "lan can"), ("stair gap", ""), ("flight gap", ""), ("stairwell", "") },
            ["arch.slab_thickness"] = new[] { ("sàn", "mái tới cách bậu bệ cửa cao lớp bảo vệ thép ống thoát cấp đai"), ("slab", "roof sill"), ("floor thickness", "") },
            ["arch.wall_height"] = new[] { ("tường cao", "dày"), ("cao tường", "dày"), ("wall height", "thick thickness"), ("walls high", ""), ("wall high", "") },
            ["arch.storey_height"] = new[] { ("tầng cao", "tường"), ("cao tầng", "tường"), ("tầng", "tường sàn bậc cửa mái dầm lan"), ("sàn tới sàn", ""),
                ("storey height", ""), ("story height", ""), ("floor height", ""), ("floor to floor", ""), ("storey", "wall slab"), ("story", "wall slab") },
            ["arch.railing_height"] = new[] { ("lan can cao", "trụ"), ("cao lan can", "trụ"), ("railing height", ""), ("railing high", "") },
            ["arch.beam_width"] = new[] { ("dầm rộng", "cao"), ("rộng dầm", ""), ("beam width", ""), ("beam wide", "") },
            ["arch.beam_height"] = new[] { ("dầm cao", "rộng"), ("cao dầm", ""), ("beam height", ""), ("beam depth", ""), ("beam deep", "") },
            ["arch.door_height"] = new[] { ("cửa đi cao", ""), ("cửa cao", "sổ bậu bệ"), ("door height", ""), ("door high", "") },
            ["arch.door_width"] = new[] { ("cửa đi rộng", ""), ("cửa rộng", "sổ trượt lùa"), ("rộng cửa", "sổ trượt lùa"), ("door width", "double sliding"), ("door wide", "double sliding") },
            ["arch.double_door_width"] = new[] { ("cửa hai cánh rộng", ""), ("cửa cánh rộng", "một trượt lùa"), ("double door", "") },
            ["arch.sliding_door_width"] = new[] { ("cửa trượt rộng", ""), ("cửa lùa", ""), ("sliding door", "") },
            ["arch.window_width"] = new[] { ("cửa sổ rộng", ""), ("window width", ""), ("window wide", "") },
            ["arch.window_height"] = new[] { ("cửa sổ cao", "bậu bệ cách độ"), ("window height", "sill"), ("window high", "sill") },
            ["arch.window_sill"] = new[] { ("bậu", ""), ("bệ cửa", ""), ("cửa sổ cách sàn", ""), ("cách sàn", ""), ("sill", "") },
            ["arch.roof_flat_thickness"] = new[] { ("mái bằng dày", ""), ("mái dày", "dốc"), ("sàn mái", ""), ("roof thickness", ""), ("roof slab", ""), ("flat roof", "") },
            ["arch.roof_sloped_thickness"] = new[] { ("mái dốc dày", ""), ("bản mái", ""), ("mái dày", "bằng"), ("roof thickness", ""), ("roof slab", "") },
            ["arch.roof_slope"] = new[] { ("dốc mái", "dày"), ("mái dốc", "dày bản"), ("pitch", ""), ("roof slope", "thick thickness") },
            ["arch.roof_overhang"] = new[] { ("mái chìa", ""), ("mái đua", ""), ("chìa", ""), ("overhang", ""), ("eaves", "") },

            // KTJ-22: structure, MEP, infrastructure (Vietnamese + English)
            ["s.cover_slab"] = new[] { ("bảo vệ sàn", ""), ("slab cover", "") },
            ["s.cover_beam"] = new[] { ("bảo vệ dầm", ""), ("beam cover", "") },
            ["s.cover_column"] = new[] { ("bảo vệ cột", ""), ("column cover", "") },
            ["s.cover_footing_lean"] = new[] { ("bảo vệ móng lót", "không"), ("footing cover lean", "without") },
            ["s.cover_footing_nolean"] = new[] { ("bảo vệ móng không lót", ""), ("footing cover without lean", "") },
            ["s.anchor"] = new[] { ("neo", ""), ("anchor", ""), ("anchorage", "") },
            ["s.lap_beam_slab"] = new[] { ("nối dầm", "cột"), ("nối sàn", "cột"), ("lap beam", "column"), ("lap slab", "column") },
            ["s.lap_column"] = new[] { ("nối cột", ""), ("nối chồng cột", ""), ("lap column", "") },
            ["s.stirrup_end_spacing"] = new[] { ("đai đầu dầm", ""), ("đai gối", ""), ("đai đoạn đầu", ""), ("đai đầu", "tiên cột giữa"), ("stirrup end", ""), ("stirrup support", ""), ("stirrups near supports", "") },
            ["s.stirrup_mid_spacing"] = new[] { ("đai giữa nhịp", ""), ("đai giữa dầm", ""), ("đai đoạn giữa", ""), ("đai giữa", "cột"), ("stirrup mid", ""), ("stirrup middle", "") },
            ["s.tie_spacing"] = new[] { ("đai cột", ""), ("column tie", ""), ("column stirrup", "") },
            ["s.slab_bar_spacing"] = new[] { ("thép sàn", "bảo vệ nối"), ("slab bar", "cover lap"), ("slab bars", "cover lap") },
            ["s.pad_size"] = new[] { ("móng đơn", "cao dày sâu lót bảo vệ"), ("móng", "cao dày sâu băng lót bảo vệ neo"), ("pad footing", "height thick"), ("footing size", "") },
            ["s.pad_height"] = new[] { ("móng đơn cao", ""), ("móng cao", "băng"), ("cao móng", "băng"), ("pad height", ""), ("footing height", "strip") },
            ["s.strip_width"] = new[] { ("móng băng rộng", ""), ("móng băng", "cao dày sâu lót bảo vệ"), ("strip footing width", ""), ("strip width", "") },
            ["s.strip_height"] = new[] { ("móng băng cao", ""), ("cao móng băng", ""), ("strip height", ""), ("strip footing height", "") },
            ["m.drain_slope"] = new[] { ("dốc thoát", "nhỏ"), ("độ dốc ống", "nhỏ"), ("dốc ống thoát", "nhỏ"), ("drain slope", "least"), ("pipe slope", "least") },
            ["m.size_supply_branch"] = new[] { ("ống cấp nhánh", ""), ("ống nhánh", "thoát"), ("supply branch", ""), ("branch pipe", "drain") },
            ["m.size_supply_main"] = new[] { ("ống cấp chính", ""), ("ống chính", "thoát"), ("supply main", ""), ("main pipe", "drain") },
            ["m.size_drain_floor"] = new[] { ("ống thoát sàn", ""), ("thoát sàn", ""), ("floor drain", ""), ("thoát lavabo", "") },
            ["m.size_drain_wc"] = new[] { ("ống thoát xí", ""), ("thoát xí", ""), ("ống đứng", ""), ("wc drain", ""), ("stack", "") },
            ["m.size_vent"] = new[] { ("thông hơi", ""), ("vent", "") },
            ["m.pipe_bend"] = new[] { ("bán kính co", "gió"), ("co ống", "gió"), ("bend radius", "duct"), ("pipe bend", "") },
            ["m.duct_bend"] = new[] { ("co ống gió", ""), ("co gió", ""), ("duct bend", "") },
            ["m.top_below_beam"] = new[] { ("cách đáy dầm", ""), ("below beam", "") },
            ["m.top_below_slab"] = new[] { ("cách đáy sàn", ""), ("below slab", "") },
            ["m.clearance"] = new[] { ("khoảng hở", "thép dầm cột"), ("va chạm", ""), ("clearance", "") },
            ["t.plan_scale"] = new[] { ("tỉ lệ", "ngang đứng trắc dọc"), ("tỷ lệ", "ngang đứng trắc dọc"), ("bình đồ", "đồng mức"), ("plan scale", ""), ("scale", "section profile horizontal vertical") },
            ["t.profile_scale_h"] = new[] { ("tỉ lệ ngang trắc dọc", ""), ("tỷ lệ ngang trắc dọc", ""), ("profile horizontal scale", "") },
            ["t.profile_scale_v"] = new[] { ("tỉ lệ đứng", ""), ("tỷ lệ đứng", ""), ("profile vertical scale", ""), ("vertical scale", "") },
            ["t.cross_scale"] = new[] { ("tỉ lệ trắc ngang", ""), ("tỷ lệ trắc ngang", ""), ("cross section scale", ""), ("cross scale", "") },
            ["t.stake_detail"] = new[] { ("cọc chi tiết", ""), ("khoảng cọc", ""), ("stake spacing", ""), ("stakes every", "") },
            ["t.cross_half_width"] = new[] { ("trắc ngang rộng", "tỉ tỷ"), ("rộng trắc ngang", "tỉ tỷ"), ("cross section width", ""), ("cross width", "") },
            ["t.contour_500"] = new[] { ("đồng mức", "cái đậm cứ mấy"), ("cao đều", ""), ("contour interval", ""), ("contours every", ""), ("contour", "major every") },
            ["t.contour_1000"] = new[] { ("đồng mức", "cái đậm cứ mấy"), ("cao đều", ""), ("contour interval", ""), ("contours every", ""), ("contour", "major every") },
            ["t.contour_2000"] = new[] { ("đồng mức", "cái đậm cứ mấy"), ("cao đều", ""), ("contour interval", ""), ("contours every", ""), ("contour", "major every") },
            ["t.datum_margin"] = new[] { ("mức so sánh", ""), ("mss", ""), ("datum", "") },
        };

        /// <summary>KTJ-20: words that rule out every name of the item (its catalog names included): they name a neighbour.</summary>
        private static readonly Dictionary<string, string> NameNot = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["arch.storey_height"] = "tường wall",
            ["arch.wall_height"] = "dày thick thickness",
            ["arch.window_height"] = "bậu bệ cách độ sill",
            ["arch.stair_width"] = "khe giữa hở giếng gap",
        };

        private static IEnumerable<(List<string> words, List<string> not)> NamesOf(NumberItem item)
        {
            List<string> Words(string s) => System.Text.RegularExpressions.Regex.Replace(s ?? "", @"\([^)]*\)", " ").ToLowerInvariant()
                .Split(new[] { ' ', ',', ':', '/', '-', '×', '·' }, StringSplitOptions.RemoveEmptyEntries).Where(w => w.Any(char.IsLetter)).Distinct().ToList();
            var never = NameNot.TryGetValue(item.Code, out var nn) ? Words(nn) : new List<string>();
            // KTJ-20: no document-search keywords (Hint): their common words ("cửa sổ", "sàn", "chiếu nghỉ", "tường") named neighbours
            yield return (Words(item.NameVi), never);
            if (!string.IsNullOrWhiteSpace(item.NameEn)) yield return (Words(item.NameEn), never);
            if (ShortNames.TryGetValue(item.Code, out var shorts))
                foreach (var (say, not) in shorts) yield return (Words(say), Words(not).Concat(never).ToList());
        }

        /// <summary>
        /// Test &amp; sửa I4 (I4T-01): a number the user wrote counts as this value when the unit after it is the one asked; with no unit only
        /// in the item's own unit and from 10 up (a bare "3" or "2" is a count, a storey, an axis, far more often than a size).
        /// </summary>
        private static readonly HashSet<string> Units = new HashSet<string>(StringComparer.Ordinal) { "mm", "cm", "m", "km", "mét", "met", "%", "‰", "°", "độ", "do", "deg", "d", "dn" };

        public static bool WrittenWith(string unitAfter, string unit, double v, bool itemUnit)
        {
            var u = (unitAfter ?? "").Trim().ToLowerInvariant();
            // KTJ-22: × the pipe size, written "1.5D" / "1,0W" / "1.5x"
            if ((unit ?? "").Trim().ToLowerInvariant() == "x" && (u == "d" || u == "w" || u == "x")) return true;
            if (!Units.Contains(u)) u = ""; // a word after the number ("170 nhé", "3 tầng") is not a unit
            if (u.Length == 0) return itemUnit && Math.Abs(v) >= 10;
            var want = (unit ?? "").Trim().ToLowerInvariant();
            if (want == "deg") return u == "°" || u == "độ" || u == "deg" || u == "do";
            if (want == "m") return u == "m" || u == "mét" || u == "met";
            return u == want;
        }

        /// <summary>
        /// The card the plugin shows for a call it stopped: every catalog number of the call (given ones as Claude's suggestion), each with
        /// value and source from the plugin, only numbers of this machine's plan. Rows of several calls (a batch) are merged, one per number.
        /// </summary>
        public static List<CardRow> GateRows(IEnumerable<(string tool, IDictionary<string, object> call)> calls, string plan, bool english)
        {
            var rows = new List<CardRow>();
            foreach (var (tool, call) in calls)
                foreach (var r in For(tool, call, english))
                {
                    if (rows.Any(x => x.Code == r.Code)) continue;
                    var item = NumberCatalog.Get(r.Code);
                    if (plan != null && !NumberCatalog.Visible(item, plan)) continue;
                    if (r.Given && UserGave(item, call.TryGetValue(ParamsFor(item, tool).FirstOrDefault(p => Has(call, p)) ?? "", out var gv) ? gv : null))
                        rows.Add(new CardRow { Code = r.Code, Name = r.Name, Value = r.Value, Kind = User, Number = Normalize(item, r.Value), Source = KindName(User, english) });
                    else if (r.Given)
                        rows.Add(new CardRow
                        {
                            Code = r.Code, Name = r.Name, Value = r.Value, Kind = Claude, Number = Normalize(item, r.Value),
                            // KTJ-13: not found in the user's messages is not "Claude chose it": the user may have said it another way
                            Source = english ? "passed by Claude in the call (you may have said it)" : "Claude truyền vào lệnh (khách có thể đã nói)",
                        });
                    else
                        rows.Add(new CardRow { Code = r.Code, Name = r.Name, Value = r.Value, Kind = r.Kind, Source = r.Source, Number = r.Number });
                }
            return rows;
        }

        /// <summary>
        /// KTJ-11: the decision of the tool gate (ToolDispatcher.GateParamPlan), testable without AutoCAD. The card's rows when the call(s)
        /// must wait for the user, else null: ⚙ off, a macro replay, nothing that writes, or every default number given by the user / approved.
        /// calls: each call with whether it changes the drawing (a batch: every call of it; read-only ones never ask).
        /// </summary>
        public static List<CardRow> GateCalls(bool paramPlanOn, bool replaying, IEnumerable<(string tool, IDictionary<string, object> call, bool writes)> calls, string plan, bool english)
        {
            if (!paramPlanOn || replaying || calls == null) return null;
            var writing = calls.Where(c => c.writes).Select(c => (c.tool, c.call)).ToList();
            if (writing.Count == 0 || !writing.Any(c => Uncovered(c.tool, c.call).Count > 0)) return null;
            return GateRows(writing, plan, english);
        }

        /// <summary>The refusal a stopped call returns to Claude (starts like the other confirmations, so a typed yes answers it).</summary>
        public const string GateRefusal =
            "Confirmation required (parameter plan): this call would use default numbers the user has not approved. The plugin showed the parameter " +
            "plan card for it (numbers + sources, editable). Nothing was drawn. End your turn now; when the user presses \"Làm theo kế hoạch\" " +
            "(or agrees), run the same call(s) again: the plugin applies the numbers of the card. If they press \"Bỏ\", do not draw it.";
    }
}

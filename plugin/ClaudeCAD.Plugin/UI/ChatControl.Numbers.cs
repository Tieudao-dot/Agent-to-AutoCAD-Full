using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using ClaudeCAD.Plugin.Core;
using static ClaudeCAD.Plugin.Core.L;

namespace ClaudeCAD.Plugin.UI
{
    /// <summary>
    /// Nâng cấp đợt I1: the review card of company numbers (one row per number: tick, the number in use, the number of the
    /// document with its sentence and page, red when outside the usual range, a choice when the document gives two) and the
    /// "Bộ chuẩn công ty" list in ⚙. Nothing is saved until "Lưu"; the controller saves, never Claude.
    /// </summary>
    public sealed partial class ChatControl
    {
        /// <summary>id, the decisions (null = "Bỏ"), use the standard now.</summary>
        public event Action<string, List<CompanyNumbers.Decision>, bool> NumberReviewAnswered;
        /// <summary>The standards on this computer and the one in use (null: the plugin's defaults), for the ⚙ list.</summary>
        public Func<(List<string> names, string active)> CompanyStandardsSource;
        /// <summary>A standard chosen in ⚙ (null: the plugin's defaults).</summary>
        public event Action<string> CompanyStandardChosen;

        private ComboBox _company;
        private List<string> _companyNames = new List<string>();

        // KTI-33: the same decimal point as the numbers shown on the card ("2.5 mm"); TryNum takes "2,5" too
        private static string Num(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);

        /// <summary>KTI-33: the unit next to the number box as the customer reads it, not the catalog's code (deg / count / d / x).</summary>
        internal static string UnitLabel(string unit)
        {
            switch (unit)
            {
                case "scale": return "(1:n)";
                case "deg": return "°";
                case "count": return "";
                case "d": return Tr("× đường kính thép (d)");
                case "x": return Tr("× đường kính ống");
                default: return unit;
            }
        }

        /// <summary>KTI-39: the same rule as CompanyNumbers.Save (a new standard with no ticked row and nothing imported is not made).</summary>
        internal static bool NothingToSave(CompanyNumbers.Draft d) =>
            d.NewStandard && !(d.Imported != null && (d.Imported.HasDrawingPart || d.Imported.Numbers.Count > 0));

        private static bool TryNum(string s, out double v) =>
            double.TryParse((s ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v) && !double.IsNaN(v) && !double.IsInfinity(v) && v >= 0;

        /// <summary>The ⚙ row: which company standard the numbers come from.</summary>
        private void AddCompanyRow(Grid work, Action<Grid, string, FrameworkElement, string> row)
        {
            _company = MakeCombo(new[] { Tr("Mặc định plugin") }, double.NaN);
            row(work, Tr("Bộ chuẩn công ty"), _company, Tr("Số mặc định của lệnh kết cấu / ống / hạ tầng / kiến trúc 3D lấy từ bộ chuẩn này (học từ tài liệu công ty, đã bấm Lưu). \"Mặc định plugin\": số có sẵn."));
            _company.SelectionChanged += (s, e) =>
            {
                if (_suppressSettingsEvents || _company.SelectedIndex < 0) return;
                CompanyStandardChosen?.Invoke(_company.SelectedIndex == 0 ? null : _companyNames[_company.SelectedIndex - 1]);
            };
        }

        /// <summary>Fills the ⚙ list when ⚙ opens.</summary>
        private void RefreshCompanyList()
        {
            if (_company == null || CompanyStandardsSource == null) return;
            (List<string> names, string active) src;
            try { src = CompanyStandardsSource(); } catch (Exception) { return; }
            _suppressSettingsEvents = true;
            try
            {
                _companyNames = src.names ?? new List<string>();
                _company.Items.Clear();
                _company.Items.Add(Tr("Mặc định plugin"));
                foreach (var n in _companyNames) _company.Items.Add(n);
                int i = src.active == null ? -1 : _companyNames.FindIndex(n => CompanyStandardLogic.SameName(n, src.active));
                _company.SelectedIndex = i + 1;
            }
            finally { _suppressSettingsEvents = false; }
        }

        public void AddNumberReviewCard(CompanyNumbers.Draft d) => Ui(() =>
        {
            ExpandForDecision();
            var stack = new StackPanel();
            var title = new TextBlock
            {
                Text = Tr("Bảng duyệt số cho bộ chuẩn \"{0}\"", d.Standard) + (d.NewStandard ? Tr(" (bộ mới)") : ""),
                FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap,
            };
            Theme.Ref(title, TextBlock.ForegroundProperty, Theme.Fg);
            stack.Children.Add(title);
            var hint = MutedText(Tr("Tích dòng muốn nhận, sửa số nếu cần, rồi bấm Lưu. Chưa bấm Lưu thì chưa số nào được dùng."));
            hint.TextWrapping = TextWrapping.Wrap;
            stack.Children.Add(hint);
            // Sửa KTI phần I1: what an import does to the standard's own layers / styles / title blocks, and the numbers left unreviewed
            if (d.ReplacesDrawingPart)
            {
                var rep = new TextBlock { Text = Tr("Lưu sẽ thay layer / kiểu chữ / khung tên của bộ \"{0}\" bằng phần trong file.", d.Standard), TextWrapping = TextWrapping.Wrap, FontWeight = FontWeights.SemiBold };
                Theme.Ref(rep, TextBlock.ForegroundProperty, Theme.ErrorFg);
                stack.Children.Add(rep);
            }
            if (d.KeepsDrawingPart)
            {
                var keep = MutedText(Tr("File chỉ có số: layer / kiểu chữ / khung tên của bộ \"{0}\" giữ nguyên.", d.Standard));
                keep.TextWrapping = TextWrapping.Wrap;
                stack.Children.Add(keep);
            }
            if (d.PendingCount > 0)
            {
                var pend = MutedText(Tr("Còn {0} số của lệnh ngoài gói / chế độ đang dùng: giữ lại nhưng chưa áp, tới khi cậu duyệt ở chế độ có lệnh đó.", d.PendingCount));
                pend.TextWrapping = TextWrapping.Wrap;
                stack.Children.Add(pend);
            }

            var controls = new List<(CompanyNumbers.ReviewRow row, CheckBox tick, ComboBox pick, TextBox value)>();
            foreach (var r in d.Rows)
            {
                var box = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
                var name = L.Lang == "en" ? r.Item.NameEn : r.Item.NameVi;
                var tick = new CheckBox { IsChecked = r.Ticked, Content = name, FontWeight = FontWeights.SemiBold };
                Theme.Ref(tick, ForegroundProperty, Theme.Fg);
                box.Children.Add(tick);
                // Test & sửa I1: the source in the palette language (the row's CurrentSource is the Vietnamese kept for Claude)
                var curSrc = r.CurrentStandard.Length > 0 ? Tr("bộ chuẩn \"{0}\"", r.CurrentStandard) : Tr("mặc định plugin");
                var cur = MutedText(Tr("Đang dùng: {0} ({1})", CompanyNumbers.Show(r.Current, r.Item.Unit), curSrc));
                cur.Margin = new Thickness(20, 0, 0, 0);
                box.Children.Add(cur);

                var line = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(20, 2, 0, 0) };
                var label = MutedText(Tr("Số mới: "));
                line.Children.Add(label);
                ComboBox pick = null;
                if (r.Candidates.Count > 1)
                {
                    pick = MakeCombo(r.Candidates.Select(c => CompanyNumbers.Show(c.Value, r.Item.Unit)).ToArray(), double.NaN);
                    pick.SelectedIndex = 0;
                    pick.Margin = new Thickness(0, 0, 6, 0);
                    line.Children.Add(pick);
                }
                var value = new TextBox { Text = Num(r.Candidates[0].Value), MinWidth = 60, Margin = new Thickness(0, 0, 4, 0) };
                Theme.Ref(value, TextBox.ForegroundProperty, Theme.Fg);
                Theme.Ref(value, TextBox.BackgroundProperty, Theme.InputBg);
                line.Children.Add(value);
                line.Children.Add(MutedText(UnitLabel(r.Item.Unit)));
                box.Children.Add(line);

                var warn = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(20, 1, 0, 0) };
                Theme.Ref(warn, TextBlock.ForegroundProperty, Theme.ErrorFg);
                box.Children.Add(warn);
                var src = MutedText("");
                src.TextWrapping = TextWrapping.Wrap;
                src.Margin = new Thickness(20, 1, 0, 0);
                box.Children.Add(src);

                void Refresh()
                {
                    var c = r.Candidates[pick?.SelectedIndex >= 0 ? pick.SelectedIndex : 0];
                    var w = new List<string>();
                    if (!TryNum(value.Text, out var v)) w.Add(Tr("Số không đọc được."));
                    else if (!r.Item.WithinHardLimits(v)) w.Add(Tr("Vượt giới hạn plugin nhận {0} – {1}: không lưu được, sửa số hoặc bỏ tích.", CompanyNumbers.Show(r.Item.HardMin, r.Item.Unit), CompanyNumbers.Show(r.Item.HardMax, r.Item.Unit)));
                    else if (!r.Item.InRange(v)) w.Add(Tr("Ngoài khoảng hợp lý {0} – {1}: kiểm kỹ trước khi nhận.", CompanyNumbers.Show(r.Item.Min, r.Item.Unit), CompanyNumbers.Show(r.Item.Max, r.Item.Unit)));
                    if (r.Candidates.Count > 1) w.Add(Tr("Tài liệu có {0} số khác nhau cho mục này: chọn một.", r.Candidates.Count));
                    if (c.FromImage) w.Add(Tr("Đọc từ ảnh, kiểm kỹ."));
                    // Sửa KTI phần I1: the unit of the quote (KTI-13), numbers that do not fit together (KTI-26)
                    if (c.UnitWarning.Length > 0) w.Add(Tr("Đơn vị trong câu gốc khác đề xuất hoặc không ghi: kiểm lại số."));
                    if (r.CrossWarning) w.Add(Tr("Số này không khớp với số khác (vd bậu + cửa sổ cao hơn tường): lệnh sẽ báo lỗi, kiểm lại."));
                    warn.Text = string.Join(" ", w);
                    warn.Visibility = w.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
                    var shown = CompanyNumbers.Show(c.Value, r.Item.Unit);
                    var conv = c.Original.Length > 0 && CompanyNumbers.QuoteKey(c.Original) != CompanyNumbers.QuoteKey(shown) ? Tr("Tài liệu ghi {0} → {1}. ", c.Original, shown) : "";
                    src.Text = conv + (c.FromUser ? Tr("Cậu gõ: “{0}”", c.Quote)
                        : Tr("“{0}” — {1}{2}", c.Quote, c.File == CompanyNumbers.ChatPicture ? Tr("ảnh gửi trong chat") : c.File, c.Page.Length > 0 ? ", " + c.Page : ""))
                        + (c.ImportedFrom.Length > 0 ? " " + Tr("(nhập từ {0})", c.ImportedFrom) : ""); // Sửa KTI phần I1 (KTI-29)
                }
                if (pick != null)
                    pick.SelectionChanged += (s, e) => { if (pick.SelectedIndex >= 0) value.Text = Num(r.Candidates[pick.SelectedIndex].Value); Refresh(); };
                value.TextChanged += (s, e) => Refresh();
                Refresh();
                controls.Add((r, tick, pick, value));
                stack.Children.Add(box);
            }

            var use = new CheckBox { IsChecked = true, Content = Tr("Dùng bộ này ngay sau khi lưu"), Margin = new Thickness(0, 8, 0, 0) };
            Theme.Ref(use, ForegroundProperty, Theme.Fg);
            stack.Children.Add(use);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
            var save = new Button { Content = Tr("Lưu"), Padding = new Thickness(14, 2, 14, 2), Margin = new Thickness(0, 0, 6, 0), FontWeight = FontWeights.SemiBold, ToolTip = Tr("Lưu các dòng đã tích vào bộ chuẩn") };
            var drop = new Button { Content = Tr("Bỏ"), Padding = new Thickness(10, 2, 10, 2), ToolTip = Tr("Không lưu số nào") };
            var answer = MutedText("");
            void Done(List<CompanyNumbers.Decision> decisions, string text)
            {
                save.IsEnabled = drop.IsEnabled = false;
                foreach (var c in controls) { c.tick.IsEnabled = false; c.value.IsEnabled = false; if (c.pick != null) c.pick.IsEnabled = false; }
                use.IsEnabled = false;
                _openConfirmButtons.Remove(save);
                _openConfirmButtons.Remove(drop);
                answer.Text = "  → " + text;
                NumberReviewAnswered?.Invoke(d.Id, decisions, use.IsChecked == true);
            }
            save.Click += (s, e) =>
            {
                var list = new List<CompanyNumbers.Decision>();
                foreach (var c in controls)
                {
                    bool ok = TryNum(c.value.Text, out var v);
                    var rowName = L.Lang == "en" ? c.row.Item.NameEn : c.row.Item.NameVi;
                    if (c.tick.IsChecked == true && !ok) { answer.Text = "  " + Tr("Dòng \"{0}\" có số không đọc được: sửa hoặc bỏ tích.", rowName); return; }
                    // Test & sửa I1: a number beyond the plugin's hard limits is not saved (the plugin refuses it again on saving)
                    if (c.tick.IsChecked == true && !c.row.Item.WithinHardLimits(v)) { answer.Text = "  " + Tr("Dòng \"{0}\" vượt giới hạn plugin nhận: sửa số hoặc bỏ tích.", rowName); return; }
                    // Sửa KTI phần I1 (KTI-15): the number as shown (rounded to 3 decimals) is the document's own, not one the user typed
                    int ci = c.pick?.SelectedIndex ?? 0;
                    var cand = c.row.Candidates[Math.Max(0, Math.Min(c.row.Candidates.Count - 1, ci))];
                    bool same = c.value.Text.Trim() == Num(cand.Value);
                    list.Add(new CompanyNumbers.Decision { Code = c.row.Item.Code, Accept = c.tick.IsChecked == true, Candidate = ci, Value = ok && !same ? v : (double?)null });
                }
                // KTI-39: nothing ticked on a new standard (nothing imported with it): say so here, the card stays open
                if (!list.Any(x => x.Accept) && NothingToSave(d)) { answer.Text = "  " + Tr("Chưa tích dòng nào: tích ít nhất một dòng rồi bấm Lưu, hoặc bấm Bỏ."); return; }
                Done(list, Tr("đã lưu {0} số", list.Count(x => x.Accept)));
            };
            drop.Click += (s, e) => Done(null, Tr("đã bỏ"));
            _openConfirmButtons.Add(save);
            _openConfirmButtons.Add(drop);
            buttons.Children.Add(save);
            buttons.Children.Add(drop);
            buttons.Children.Add(answer);
            stack.Children.Add(buttons);
            PlaceCard(Card(stack, "number-review"));
        });
    }
}

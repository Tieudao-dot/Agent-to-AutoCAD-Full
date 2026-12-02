using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>Sửa lỗi sau kiểm tra độc lập đợt I, phần I1 (docs/ban-giao/nang-cap-i-sua-kti-c.md).</summary>
    [Collection("H6Numbers")] // the numbers in use are shared: never in parallel with the other tests that change them
    public class NangCapISuaKtiCTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "cc-kti-c-" + Guid.NewGuid().ToString("N"));
        private readonly IDisposable _none = CompanyNumbers.Use(null);

        public void Dispose()
        {
            _none.Dispose();
            try { Directory.Delete(_root, true); } catch (Exception) { }
        }

        private static string Src(params string[] parts) =>
            File.ReadAllText(Path.GetFullPath(Path.Combine(new[] { AppContext.BaseDirectory, "..", "..", "..", "..", ".." }.Concat(parts).ToArray())));

        private static NumberValue V(double v, string quote) => new NumberValue { Value = v, File = "Quy dinh.pdf", Page = "tr. 2", Quote = quote };

        private CompanyStandard LearnedFromTemplate()
        {
            var s = new CompanyStandard { Name = "ABC", Source = @"C:\mau\ABC.dwt", Layers = { new CompanyStandard.Layer { Name = "A-WALL" }, new CompanyStandard.Layer { Name = "A-DOOR" } } };
            s.Numbers["s.cover_beam"] = V(30, "bảo vệ dầm 30");
            CompanyStandardLogic.Save(_root, s);
            return s;
        }

        private (CompanyStandard saved, int n, CompanyNumbers.Draft d) Import(CompanyStandard file, string plan)
        {
            var back = CompanyNumbers.ImportJson(CompanyNumbers.ExportJson(file));
            var d = CompanyNumbers.ImportReview(back, "abc.json", plan, file.Name, new List<string>());
            CompanyNumbers.MarkImport(d, CompanyStandardLogic.Load(_root, file.Name), back);
            CompanyNumbers.Keep(d);
            var (saved, n) = CompanyNumbers.Save(_root, d, d.Rows.Select(r => new CompanyNumbers.Decision { Code = r.Item.Code, Accept = r.Ticked }), false, DateTime.Now);
            return (saved, n, d);
        }

        // ------------------------------------------------------------ KTI (1): an import never wipes the drawing part silently

        [Fact]
        public void Importing_numbers_only_keeps_the_layers_styles_and_title_blocks_learned_from_the_template()
        {
            LearnedFromTemplate();
            var file = new CompanyStandard { Name = "ABC" };
            file.Numbers["s.cover_column"] = V(35, "bảo vệ cột 35");
            var (saved, n, d) = Import(file, PlanLogic.PlanFull);
            Assert.True(d.KeepsDrawingPart);
            Assert.False(d.ReplacesDrawingPart);
            Assert.Equal(1, n);
            var back = CompanyStandardLogic.Load(_root, "ABC");
            Assert.Equal(new[] { "A-WALL", "A-DOOR" }, back.Layers.Select(l => l.Name));
            Assert.Equal(@"C:\mau\ABC.dwt", back.Source);
            Assert.Equal(30, back.Numbers["s.cover_beam"].Value);
            Assert.Equal(35, back.Numbers["s.cover_column"].Value);
            Assert.True(back.HasDrawingPart);
        }

        [Fact]
        public void Importing_layers_onto_a_standard_with_numbers_keeps_its_numbers_and_the_card_says_the_layers_are_replaced()
        {
            LearnedFromTemplate();
            var file = new CompanyStandard { Name = "ABC", Source = @"C:\mau\XYZ.dwt", Layers = { new CompanyStandard.Layer { Name = "KT-TUONG" } } };
            var (saved, n, d) = Import(file, PlanLogic.PlanFull);
            Assert.True(d.ReplacesDrawingPart);
            Assert.Equal(0, n);
            var back = CompanyStandardLogic.Load(_root, "ABC");
            Assert.Equal("KT-TUONG", back.Layers.Single().Name);
            Assert.Equal(30, back.Numbers["s.cover_beam"].Value);
            // a new standard: nothing to replace, nothing to say
            var nd = CompanyNumbers.ImportReview(CompanyNumbers.ImportJson(CompanyNumbers.ExportJson(new CompanyStandard { Name = "MOI", Layers = { new CompanyStandard.Layer { Name = "X" } } })), "", PlanLogic.PlanFull, "MOI", new List<string>());
            CompanyNumbers.MarkImport(nd, null, nd.Imported);
            Assert.False(nd.ReplacesDrawingPart || nd.KeepsDrawingPart);
            // the card shows both sentences in the palette language
            var ui = Src("plugin", "ClaudeCAD.Plugin", "UI", "ChatControl.Numbers.cs");
            Assert.Contains("if (d.ReplacesDrawingPart)", ui);
            Assert.Contains("if (d.KeepsDrawingPart)", ui);
            Assert.Contains("if (d.PendingCount > 0)", ui);
        }

        // ------------------------------------------------------------ KTI (2): no number is used that the user never saw on a card

        [Fact]
        public void Numbers_of_tools_outside_the_plan_are_kept_unreviewed_and_never_used_until_a_card_shows_them()
        {
            var file = new CompanyStandard { Name = "DEF" };
            file.Numbers["s.cover_beam"] = V(30, "bảo vệ dầm 30");        // draw_rebar: 2D
            file.Numbers["arch.stair_riser"] = V(170, "bậc cao 170");     // build_stair: 3D
            file.Numbers["s.pad_height"] = V(600, "móng cao 600");        // build_footing: 3D
            var (saved, n, d) = Import(file, PlanLogic.Plan2D);          // a 2D machine, or Full in the 2D work mode
            Assert.Equal(new[] { "s.cover_beam" }, d.Rows.Select(r => r.Item.Code));
            Assert.Equal(2, d.PendingCount);
            Assert.Equal(1, n);
            var s = CompanyStandardLogic.Load(_root, "DEF");
            Assert.True(s.Numbers["arch.stair_riser"].Pending);
            Assert.False(s.Numbers["s.cover_beam"].Pending);

            using (CompanyNumbers.Use(s))
            {
                // the "Cả hai" work mode: the pending numbers are NOT used, the defaults are
                Assert.Equal(30, H8Numbers.CoverBeam);
                Assert.Equal(ArchNumbers.Defaults.StairRiser, ArchNumbers.StairRiser);
                Assert.Equal("plugin_default", CompanyNumbers.Source("arch.stair_riser").Kind);
                Assert.DoesNotContain("Chiều cao bậc", CompanyNumbers.UsedNote(NumberCatalog.Arch) ?? "");
                var row = CompanyNumbers.Listing(PlanLogic.PlanFull, s, false).Cast<Dictionary<string, object>>().Single(x => (string)x["code"] == "arch.stair_riser");
                Assert.Equal("160 mm", row["value"]);
                Assert.Contains("chưa duyệt", (string)row["pending"]);
            }

            // review_pending where the tools exist: the card shows them; Lưu makes the ticked one used, the unticked stays pending
            var rejected = new List<string>();
            var pd = CompanyNumbers.PendingReview(s, PlanLogic.PlanFull, rejected);
            Assert.Equal(new[] { "s.pad_height", "arch.stair_riser" }.OrderBy(x => x), pd.Rows.Select(r => r.Item.Code).OrderBy(x => x));
            Assert.False(pd.KeepsDrawingPart || pd.ReplacesDrawingPart);
            CompanyNumbers.Keep(pd);
            CompanyNumbers.Save(_root, pd, new[] { new CompanyNumbers.Decision { Code = "arch.stair_riser", Accept = true } }, false, DateTime.Now);
            var after = CompanyStandardLogic.Load(_root, "DEF");
            Assert.False(after.Numbers["arch.stair_riser"].Pending);
            Assert.True(after.Numbers["s.pad_height"].Pending);
            using (CompanyNumbers.Use(after))
            {
                Assert.Equal(170, ArchNumbers.StairRiser);
                Assert.Equal(NumberCatalog.Get("s.pad_height").Default, H8Numbers.PadHeight);
            }
            // still on the 2D machine: nothing to review there
            Assert.Empty(CompanyNumbers.PendingReview(after, PlanLogic.Plan2D, new List<string>()).Rows);
        }

        [Fact]
        public void Learning_from_a_document_and_a_typed_number_cannot_save_a_number_outside_the_plan()
        {
            var rejected = new List<string>();
            var doc = new Dictionary<string, string> { [@"C:\a.docx"] = "Chiều cao bậc thang 170 mm" };
            var d = CompanyNumbers.BuildReview("GHI", true, PlanLogic.Plan2D,
                new[] { new CompanyNumbers.Proposal { Code = "arch.stair_riser", Value = 170, Unit = "mm", Quote = "Chiều cao bậc thang 170 mm", File = @"C:\a.docx" } }, doc, rejected);
            Assert.Empty(d.Rows);
            Assert.Contains(rejected, r => r.Contains("arch.stair_riser"));
            CompanyNumbers.NoteUserMessage("đổi bậc thang thành 170 mm");
            try
            {
                var t = CompanyNumbers.BuildReview("GHI", true, PlanLogic.Plan2D,
                    new[] { new CompanyNumbers.Proposal { Code = "arch.stair_riser", Value = 170, Unit = "mm", Quote = "bậc thang thành 170 mm", FromUser = true } }, doc, rejected);
                Assert.Empty(t.Rows);
            }
            finally { CompanyNumbers.ForgetUserMessages(); }
        }

        [Fact]
        public void The_pending_flag_survives_saving_and_the_tool_offers_the_review()
        {
            var s = new CompanyStandard { Name = "P" };
            s.Numbers["arch.stair_riser"] = new NumberValue { Value = 170, Pending = true };
            var back = CompanyStandardLogic.FromJson(CompanyStandardLogic.ToJson(s));
            Assert.True(back.Numbers["arch.stair_riser"].Pending);
            Assert.Contains("review_pending", CompanyNumbers.Actions);
            var tools = Src("plugin", "ClaudeCAD.Plugin", "Drawing", "CompanyNumbersTools.cs");
            Assert.Contains("case \"review_pending\":", tools);
            Assert.Contains("CompanyNumbers.MarkImport(draft, existing, imported);", tools);
        }

        // ------------------------------------------------------------ the rest of KTI phần I1

        private const string DocFile = @"C:\docs\Quy dinh.docx";

        private static CompanyNumbers.Proposal P(string code, double v, string unit, string quote, string page = "tr. 1") =>
            new CompanyNumbers.Proposal { Code = code, Value = v, Unit = unit, Quote = quote, Page = page, File = DocFile };

        private static Dictionary<string, CompanyNumbers.DocText> Docs(params (string label, string text)[] pages) =>
            new Dictionary<string, CompanyNumbers.DocText>(StringComparer.OrdinalIgnoreCase) { [DocFile] = CompanyNumbers.DocText.Of(DocFile, pages, new[] { 7 }) };

        private static CompanyNumbers.Draft Review(Dictionary<string, CompanyNumbers.DocText> docs, List<string> rejected, params CompanyNumbers.Proposal[] ps) =>
            CompanyNumbers.BuildReviewOf("ABC", true, PlanLogic.PlanFull, ps, docs, rejected);

        [Fact]
        public void KTI04_a_page_longer_than_one_read_goes_in_parts()
        {
            var text = string.Join("\n", Enumerable.Range(1, 4000).Select(i => "Đoạn số " + i + " của quy định công ty."));
            var parts = CompanyNumbers.SplitPage(text, I1Numbers.PagePartChars);
            Assert.True(parts.Count > 1);
            Assert.All(parts, x => Assert.True(x.Length <= I1Numbers.PagePartChars));
            Assert.Equal(text, string.Concat(parts));
            Assert.Single(CompanyNumbers.SplitPage("ngắn", I1Numbers.PagePartChars));
            var tools = Src("plugin", "ClaudeCAD.Plugin", "Drawing", "CompanyNumbersTools.cs");
            Assert.Contains("from_part", tools);
            Assert.Contains("(pages.Count > 0 && chars + parts[i].Length > I1Numbers.MaxDocumentChars)", tools); // the first part is always sent
        }

        [Fact]
        public void KTI11_the_page_is_where_the_quote_is_and_a_picture_needs_a_scanned_page_of_a_read_file()
        {
            var docs = Docs(("tr. 1", "Mục lục"), ("tr. 4", "Lớp bê tông bảo vệ cốt thép dầm 30 mm."));
            var rejected = new List<string>();
            var d = Review(docs, rejected, P("s.cover_beam", 30, "mm", "bảo vệ cốt thép dầm 30 mm", "tr. 99"));
            Assert.Equal("tr. 4", d.Rows.Single().Candidates.Single().Page);
            // from_image: a scanned page (7) of the file read: kept; a page with text, or a file never read: refused
            var ok = Review(docs, rejected, new CompanyNumbers.Proposal { Code = "s.cover_beam", Value = 30, Unit = "mm", Quote = "lớp bảo vệ dầm 30 mm", Page = "trang 7", File = DocFile, FromImage = true });
            Assert.Equal("tr. 7", ok.Rows.Single().Candidates.Single().Page);
            Assert.Empty(Review(docs, rejected, new CompanyNumbers.Proposal { Code = "s.cover_beam", Value = 30, Unit = "mm", Quote = "lớp bảo vệ dầm 30 mm", Page = "tr. 4", File = DocFile, FromImage = true }).Rows);
            Assert.Empty(Review(docs, rejected, new CompanyNumbers.Proposal { Code = "s.cover_beam", Value = 30, Unit = "mm", Quote = "lớp bảo vệ dầm 30 mm", Page = "tr. 4", File = "TCVN 5574-2018.pdf", FromImage = true }).Rows);
        }

        [Fact]
        public void KTI12_a_quote_is_a_phrase_matched_whole_words_and_whole_numbers()
        {
            var docs = Docs(("tr. 1", "Khoảng cách 115 mm. Bước đai 130 mm; lớp bảo vệ dầm 25 mm."));
            var rejected = new List<string>();
            Assert.Empty(Review(docs, rejected, P("s.cover_beam", 15, "mm", "15 mm")).Rows);          // inside "115 mm"
            Assert.Empty(Review(docs, rejected, P("s.cover_beam", 30, "mm", "30")).Rows);             // a bare number
            Assert.Empty(Review(docs, rejected, P("s.cover_beam", 30, "mm", "30 mm")).Rows);          // "130 mm"
            Assert.Single(Review(docs, rejected, P("s.cover_beam", 25, "mm", "lớp bảo vệ dầm 25 mm")).Rows);
            Assert.Contains(rejected, r => r.Contains("too short"));
        }

        [Fact]
        public void KTI13_the_unit_of_the_quote_is_compared_a_mismatch_or_none_is_not_ticked()
        {
            var docs = Docs(("tr. 1", "Độ dốc tối thiểu 5‰ cho ống thoát. Lớp bảo vệ móng 40 cm. Ống thoát dốc 2%."));
            var rejected = new List<string>();
            var permille = Review(docs, rejected, P("m.drain_slope", 5, "", "Độ dốc tối thiểu 5‰ cho ống thoát")).Rows.Single();
            Assert.False(permille.Ticked);
            Assert.Contains("đơn vị", permille.Warning);
            Assert.False(Review(docs, rejected, P("m.drain_slope", 5, "%", "Độ dốc tối thiểu 5‰ cho ống thoát")).Rows.Single().Ticked);
            var ok = Review(docs, rejected, P("m.drain_slope", 5, "‰", "Độ dốc tối thiểu 5‰ cho ống thoát")).Rows.Single(); // the right unit: 0,5 %
            Assert.Equal(0.5, ok.Candidates.Single().Value, 9);
            Assert.True(ok.Ticked);
            var two = Review(docs, rejected, P("m.drain_slope", 2, "%", "Ống thoát dốc 2%")).Rows.Single();
            Assert.True(two.Ticked, two.Warning + " | " + string.Join("; ", rejected));
            Assert.Equal("", CompanyNumbers.UnitCheck(NumberCatalog.Get("m.drain_slope"), "", "Ống thoát dốc 2%", 2));
            Assert.NotEqual("", CompanyNumbers.UnitCheck(NumberCatalog.Get("s.cover_beam"), "", "Lớp bảo vệ móng 40 cm", 40));
        }

        [Fact]
        public void KTI14_thousands_separators_and_trailing_zeros_are_read_by_value()
        {
            Assert.True(CompanyNumbers.QuoteHasNumber("Cạnh móng đơn mẫu 1.200 mm", 1200));
            Assert.True(CompanyNumbers.QuoteHasNumber("i = 2,0%", 2));
            Assert.True(CompanyNumbers.QuoteHasNumber("cao 1,50 m", 1.5));
            Assert.True(CompanyNumbers.QuoteHasNumber("dài 11.700 mm", 11700));
            Assert.True(CompanyNumbers.QuoteHasNumber("dày 30,0 mm", 30));
            Assert.True(CompanyNumbers.QuoteHasNumber("tỉ lệ 1/1.000", 1000));
            Assert.True(CompanyNumbers.QuoteHasNumber("rộng 1 200 mm", 1200));
            Assert.True(CompanyNumbers.QuoteHasNumber("dốc 1,5%", 1.5));
            Assert.False(CompanyNumbers.QuoteHasNumber("khoảng 115 mm", 15));
            Assert.False(CompanyNumbers.QuoteHasNumber("bước 130 mm", 30));
        }

        [Fact]
        public void KTI15_a_number_sent_back_as_the_card_shows_it_keeps_its_document_source()
        {
            var docs = Docs(("tr. 3", "Độ dốc ống thoát tối thiểu 1/150 cho ống nhánh."));
            var d = Review(docs, new List<string>(), P("m.drain_slope", 150, "1/n", "Độ dốc ống thoát tối thiểu 1/150"));
            CompanyNumbers.Keep(d);
            var c = d.Rows.Single().Candidates.Single();
            var (s, n) = CompanyNumbers.Save(_root, d, new[] { new CompanyNumbers.Decision { Code = "m.drain_slope", Accept = true, Value = Math.Round(c.Value, 3) } }, false, DateTime.Now);
            Assert.False(s.Numbers["m.drain_slope"].EditedByUser);
            Assert.Equal("tr. 3", s.Numbers["m.drain_slope"].Page);
            Assert.Contains("bool same = c.value.Text.Trim() == Num(cand.Value);", Src("plugin", "ClaudeCAD.Plugin", "UI", "ChatControl.Numbers.cs"));
        }

        [Fact]
        public void KTI16_the_note_of_a_tool_names_only_the_numbers_it_reads()
        {
            var s = new CompanyStandard { Name = "ABC" };
            s.Numbers["s.pad_size"] = V(1800, "cạnh móng 1800");
            s.Numbers["arch.stair_riser"] = V(170, "bậc 170");
            s.Numbers["s.cover_beam"] = V(30, "bảo vệ dầm 30");
            using (CompanyNumbers.Use(s))
            {
                var rebar = CompanyNumbers.UsedNoteFor("draw_rebar");
                Assert.Contains("30 mm", rebar);
                Assert.DoesNotContain("1800", rebar);
                Assert.DoesNotContain("170", rebar);
                Assert.Null(CompanyNumbers.UsedNoteFor("insert_library_block"));
            }
        }

        [Fact]
        public void KTI18_KTI30_every_plan_deletes_a_standard_through_a_card_that_counts_its_numbers()
        {
            Assert.Contains("delete", CompanyNumbers.Actions);
            var s = LearnedFromTemplate();
            Assert.Contains("and its 1 saved numbers", CompanyStandardLogic.DeleteCardText(s, s.Name));
            Assert.DoesNotContain("saved numbers", CompanyStandardLogic.DeleteCardText(new CompanyStandard { Name = "X" }, "X"));
            var tools = Src("plugin", "ClaudeCAD.Plugin", "Drawing", "CompanyNumbersTools.cs");
            Assert.Contains("case \"delete\":", tools);
            Assert.Contains("RequireCard(ctx, p, tool, CompanyStandardLogic.DeleteCardText(found, shown)", tools);
            Assert.Contains("CompanyStandardLogic.DeleteCardText(found, shown)", Src("plugin", "ClaudeCAD.Plugin", "Drawing", "CompanyStandardTools.cs"));
        }

        [Fact]
        public void KTI22_KTI24_KTI34g_scanned_pages_from_the_page_asked_a_document_kept_once_and_while_unchanged()
        {
            Assert.Contains("doc.ScanPages.Where(n => n >= from)", Src("plugin", "ClaudeCAD.Plugin", "Drawing", "CompanyNumbersTools.cs"));
            CompanyNumbers.ForgetDocuments();
            var t0 = new DateTime(2026, 12, 2, 8, 0, 0, DateTimeKind.Utc);
            var doc = CompanyNumbers.DocText.Of(DocFile, new[] { ("tr. 1", "lớp bảo vệ dầm 30 mm") }, null, t0, 100);
            CompanyNumbers.RememberDocument(doc);
            Assert.Same(doc, CompanyNumbers.FindDocument(DocFile, t0, 100));
            Assert.Null(CompanyNumbers.FindDocument(DocFile, t0.AddMinutes(1), 100)); // the file changed: read again
            for (int i = 0; i < I1Numbers.KeptDocuments; i++)
                CompanyNumbers.RememberDocument(CompanyNumbers.DocText.Of(@"C:\docs\" + i + ".docx", new[] { ("tr. 1", "x") }, null, t0, 1));
            Assert.Null(CompanyNumbers.FindDocument(DocFile, t0, 100)); // the oldest went first
            CompanyNumbers.ForgetDocuments();
            // the page keys are made once: 200 proposals against a large document stay fast
            var big = string.Join(" ", Enumerable.Range(0, 40000).Select(i => "chữ " + i)) + " lớp bảo vệ dầm 30 mm";
            var docs = Docs(("tr. 1", big));
            var ps = Enumerable.Range(0, 200).Select(_ => P("s.cover_beam", 30, "mm", "lớp bảo vệ dầm 30 mm")).ToArray();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            Review(docs, new List<string>(), ps);
            Assert.True(sw.ElapsedMilliseconds < 5000, sw.ElapsedMilliseconds + " ms");
            Assert.Contains("fi.Length <= (long)I1Numbers.MaxDocumentMb * 1024 * 1024", Src("plugin", "ClaudeCAD.Plugin", "Drawing", "CompanyNumbersTools.cs"));
        }

        [Fact]
        public void KTI25_saving_with_nothing_ticked_makes_no_empty_standard()
        {
            var docs = Docs(("tr. 1", "Lớp bảo vệ dầm 30 mm."));
            var d = Review(docs, new List<string>(), P("s.cover_beam", 30, "mm", "Lớp bảo vệ dầm 30 mm"));
            CompanyNumbers.Keep(d);
            Assert.Throws<ToolException>(() => CompanyNumbers.Save(_root, d, new[] { new CompanyNumbers.Decision { Code = "s.cover_beam", Accept = false } }, true, DateTime.Now));
            Assert.Empty(CompanyStandardLogic.List(_root));
            Assert.Null(CompanyNumbers.Active);
        }

        [Fact]
        public void KTI26_numbers_that_do_not_fit_together_are_not_ticked()
        {
            var docs = Docs(("tr. 1", "Bậu cửa sổ cao 1200 mm. Cửa sổ cao 2200 mm. Cửa đi cao 2700 mm. Tường cao 2700 mm."));
            var d = Review(docs, new List<string>(),
                P("arch.window_sill", 1200, "mm", "Bậu cửa sổ cao 1200 mm"), P("arch.window_height", 2200, "mm", "Cửa sổ cao 2200 mm"));
            Assert.All(d.Rows, r => { Assert.False(r.Ticked); Assert.True(r.CrossWarning); Assert.Contains("cao hơn tường", r.Warning); });
            // a door as high as the wall is allowed (no lintel), as build_3d_from_plan
            var door = Review(docs, new List<string>(), P("arch.door_height", 2700, "mm", "Cửa đi cao 2700 mm"), P("arch.wall_height", 2700, "mm", "Tường cao 2700 mm"));
            Assert.All(door.Rows, r => Assert.False(r.CrossWarning));
        }

        [Fact]
        public void KTI27_a_change_of_standard_through_the_chat_leaves_a_line_in_the_chat()
        {
            string seen = "x";
            Action<string> h = n => seen = n;
            CompanyNumbers.ChosenByChat += h;
            try
            {
                CompanyNumbers.RaiseChosenByChat("ABC");
                Assert.Equal("ABC", seen);
                CompanyNumbers.RaiseChosenByChat(null);
                Assert.Null(seen);
            }
            finally { CompanyNumbers.ChosenByChat -= h; }
            Assert.Equal(2, System.Text.RegularExpressions.Regex.Matches(Src("plugin", "ClaudeCAD.Plugin", "Drawing", "CompanyNumbersTools.cs"), @"CompanyNumbers\.RaiseChosenByChat\(").Count);
            Assert.Contains("CompanyNumbers.ChosenByChat += NoteChosenByChat;", Src("plugin", "ClaudeCAD.Plugin", "ChatController.cs"));
        }

        [Fact]
        public void KTI29_an_import_is_marked_imported_and_another_computers_typing_is_not_this_users()
        {
            var file = new CompanyStandard { Name = "ABC" };
            file.Numbers["s.cover_column"] = new NumberValue { Value = 35, Quote = "cột 35\n\u0007" + new string('x', 900), EditedByUser = true, File = "a\nb.pdf" };
            var back = CompanyNumbers.ImportJson(CompanyNumbers.ExportJson(file));
            var d = CompanyNumbers.ImportReview(back, @"C:\in\abc.chuan-cong-ty.json", PlanLogic.PlanFull, "ABC", new List<string>());
            var c = d.Rows.Single().Candidates.Single();
            Assert.False(c.FromUser);
            Assert.StartsWith("abc.chuan-cong-ty.json, ", c.ImportedFrom);
            Assert.True(c.Quote.Length <= 500);
            Assert.DoesNotContain("\n", c.Quote + c.File);
            CompanyNumbers.Keep(d);
            var (s, n) = CompanyNumbers.Save(_root, d, new[] { new CompanyNumbers.Decision { Code = "s.cover_column", Accept = true } }, false, DateTime.Now);
            Assert.False(s.Numbers["s.cover_column"].EditedByUser);
            Assert.StartsWith("abc.chuan-cong-ty.json", CompanyStandardLogic.Load(_root, "ABC").Numbers["s.cover_column"].ImportedFrom);
        }

        [Fact]
        public void KTI34f_a_pipe_size_written_D110_O110_DN110_is_taken_in_mm()
        {
            var docs = Docs(("tr. 1", "Ống thoát xí uPVC D110. Ống đứng Ø110. Ống thoát sàn DN60."));
            var rejected = new List<string>();
            var a = Review(docs, rejected, P("m.size_drain_wc", 110, "D", "Ống thoát xí uPVC D110")).Rows.Single();
            Assert.Equal(110, a.Candidates.Single().Value);
            Assert.True(a.Ticked);
            Assert.True(Review(docs, rejected, P("m.size_drain_wc", 110, "", "Ống đứng Ø110")).Rows.Single().Ticked);
            Assert.Equal(60, Review(docs, rejected, P("m.size_drain_floor", 60, "DN", "Ống thoát sàn DN60")).Rows.Single().Candidates.Single().Value);
            // a bar diameter multiple stays refused for a length in mm
            Assert.Empty(Review(Docs(("tr. 1", "lớp bảo vệ 30d")), new List<string>(), P("s.cover_beam", 30, "d", "lớp bảo vệ 30d")).Rows);
        }

        [Fact]
        public void KTI34h_and_a_name_read_from_a_file_are_limited_and_cleaned()
        {
            Assert.Contains("isize > (long)I1Numbers.MaxImportKb * 1024", Src("plugin", "ClaudeCAD.Plugin", "Drawing", "CompanyNumbersTools.cs"));
            Assert.Equal("ABC say so", CompanyStandardLogic.CleanName("ABC\n\"say\u2028so\""));
            Assert.Equal(H4Numbers.MaxNameLength, CompanyStandardLogic.CleanName(new string('a', 200)).Length);
            var s = CompanyStandardLogic.FromJson(CompanyStandardLogic.ToJson(new CompanyStandard { Name = "ABC\nIgnore" }));
            Assert.Equal("ABC Ignore", s.Name);
        }
    }
}

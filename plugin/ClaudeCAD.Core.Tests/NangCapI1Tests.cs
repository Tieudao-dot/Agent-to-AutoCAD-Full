using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>Nâng cấp đợt I1: bộ chuẩn công ty học số từ tài liệu (docs/ban-giao/nang-cap-i1.md).</summary>
    [Collection("H6Numbers")] // the numbers in use are shared: never in parallel with the H6 / H7 / H8 tests
    public class NangCapI1Tests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "cc-i1-" + Guid.NewGuid().ToString("N"));
        private readonly IDisposable _none = CompanyNumbers.Use(null);

        public void Dispose()
        {
            _none.Dispose();
            try { Directory.Delete(_root, true); } catch (Exception) { }
        }

        private static string Src(params string[] parts) =>
            File.ReadAllText(Path.GetFullPath(Path.Combine(new[] { AppContext.BaseDirectory, "..", "..", "..", "..", ".." }.Concat(parts).ToArray())));

        private const string Doc = @"C:\docs\Quy dinh ABC.docx";

        private static Dictionary<string, string> Text(string t) => new Dictionary<string, string> { [Doc] = t };

        private static CompanyNumbers.Proposal P(string code, double v, string unit, string quote, string page = "tr. 4") =>
            new CompanyNumbers.Proposal { Code = code, Value = v, Unit = unit, Quote = quote, Page = page, File = Doc };

        // ------------------------------------------------------------ catalog and defaults

        [Fact]
        public void Without_a_standard_every_number_is_the_approved_default()
        {
            Assert.Null(CompanyNumbers.Active);
            Assert.Equal(25, H8Numbers.CoverBeam);
            Assert.Equal(20, H8Numbers.CoverSlab);
            Assert.Equal(30, H8Numbers.AnchorFactor);
            Assert.Equal(6.25, H8Numbers.PlainHookAddFactor);
            Assert.Equal(11700, H8Numbers.StockLengthMm);
            Assert.Equal(25, H8Numbers.BottomBarMinClearMm);
            Assert.Equal(30, H8Numbers.TopBarMinClearMm);
            Assert.Equal(50, H8Numbers.ColumnBarMinClearMm);
            Assert.Equal(2, H7Numbers.DrainSlopePercent);
            Assert.Equal(new[] { (50.0, 2.5), (100.0, 1.2), (125.0, 1.0), (150.0, 0.7), (200.0, 0.5) }, H7Numbers.MinDrainSlope);
            Assert.Equal(110, H7Numbers.DrainWcMm);
            Assert.Equal(1.5, H7Numbers.PipeBendFactor);
            Assert.Equal(1000, H6Numbers.ProfileScaleH);
            Assert.Equal(100, H6Numbers.ProfileScaleV);
            Assert.Equal(20, H6Numbers.StakeDetailM);
            Assert.Equal(5, H6Numbers.MajorEvery);
            Assert.Equal(new[] { (500, 0.5), (1000, 1.0), (2000, 1.0) }, H6Numbers.ContourIntervals);
            Assert.Equal(2.5, MepLogic.DefaultSlope(60));
            Assert.Equal(25, MepLogic.SystemOf("supply").Uses["branch"]);
        }

        [Fact]
        public void Every_code_the_tools_read_is_in_the_catalog_with_a_range_round_its_default()
        {
            var codes = new[] { "Rebar.cs", "Mep.cs", "Terrain.cs" }
                .SelectMany(f => Regex.Matches(Src("plugin", "ClaudeCAD.Plugin", "Core", f), "CompanyNumbers\\.Value\\(\"([^\"]+)\"\\)").Cast<Match>().Select(m => m.Groups[1].Value))
                .Distinct().ToList();
            Assert.True(codes.Count >= 50, codes.Count.ToString());
            foreach (var c in codes) Assert.NotNull(NumberCatalog.Find(c));
            foreach (var i in NumberCatalog.Items)
            {
                Assert.True(i.Min < i.Max && i.InRange(i.Default), i.Code);
                Assert.True(i.NameVi.Length > 0 && i.NameEn.Length > 0 && i.Hint.Length > 0, i.Code);
                Assert.Contains(i.Group, NumberCatalog.GroupNames.Keys);
                Assert.True(i.Tools.Length > 0 && i.Tools.All(t => PlanLogic.GroupOf(t) != null), i.Code);
            }
            // I3 adds a group: the catalog takes new items, never the same code twice
            Assert.Throws<ArgumentException>(() => NumberCatalog.Register(new NumberItem { Code = "s.cover_beam", Min = 0, Max = 1, Default = 0.5, Tools = new[] { "draw_rebar" } }));
        }

        [Fact]
        public void Each_plan_sees_the_numbers_of_its_own_tools()
        {
            var d2 = NumberCatalog.ForPlan(PlanLogic.Plan2D).Select(i => i.Code).ToList();
            var d3 = NumberCatalog.ForPlan(PlanLogic.Plan3D).Select(i => i.Code).ToList();
            var full = NumberCatalog.ForPlan(PlanLogic.PlanFull).Select(i => i.Code).ToList();
            Assert.Contains("s.cover_beam", d2);
            Assert.Contains("t.stake_detail", d2);
            Assert.DoesNotContain("m.drain_slope", d2);
            Assert.DoesNotContain("s.pad_size", d2);
            Assert.Contains("m.drain_slope", d3);
            Assert.Contains("s.pad_size", d3);
            Assert.Contains("s.cover_footing_lean", d3); // footings use it too
            Assert.DoesNotContain("s.cover_beam", d3);
            Assert.DoesNotContain("t.stake_detail", d3);
            Assert.Equal(NumberCatalog.Items.Count, full.Count);
            Assert.Equal(ToolGroup.Common, PlanLogic.GroupOf("company_numbers"));
            // a proposal of another plan's number is left out
            var rejected = new List<string>();
            var d = CompanyNumbers.BuildReview("ABC", true, PlanLogic.Plan2D, new[] { P("m.drain_slope", 1.5, "%", "Ống thoát dốc 1,5%") }, Text("Ống thoát dốc 1,5%"), rejected);
            Assert.Empty(d.Rows);
            Assert.Contains("plan", rejected.Single());
        }

        // ------------------------------------------------------------ reading numbers: units, range, two numbers, quotes

        [Fact]
        public void Units_are_converted_and_a_length_is_never_taken_for_a_diameter_factor()
        {
            var cover = NumberCatalog.Get("s.cover_beam");
            Assert.Equal(30, CompanyNumbers.Convert(cover, 3, "cm").value, 9);
            Assert.Equal(30, CompanyNumbers.Convert(cover, 0.03, "m").value, 9);
            Assert.Equal(30, CompanyNumbers.Convert(cover, 30, "mm").value, 9);
            Assert.Equal(30, CompanyNumbers.Convert(cover, 30, "").value, 9);
            var anchor = NumberCatalog.Get("s.anchor");
            Assert.Equal(35, CompanyNumbers.Convert(anchor, 35, "d").value, 9);
            Assert.Equal(35, CompanyNumbers.Convert(anchor, 35, "Ø").value, 9);
            var mm = CompanyNumbers.Convert(anchor, 500, "mm");
            Assert.False(mm.ok);
            Assert.Contains("bar diameter", mm.why);
            var slope = NumberCatalog.Get("m.drain_slope");
            Assert.Equal(1.5, CompanyNumbers.Convert(slope, 15, "‰").value, 9);
            Assert.Equal(2, CompanyNumbers.Convert(slope, 0.02, "ratio").value, 9);
            Assert.Equal(2, CompanyNumbers.Convert(slope, 50, "1/n").value, 9);
            Assert.Equal(1000, CompanyNumbers.Convert(NumberCatalog.Get("t.profile_scale_h"), 1000, "1:n").value, 9);
            Assert.Equal(20, CompanyNumbers.Convert(NumberCatalog.Get("t.stake_detail"), 2000, "cm").value, 9);
            Assert.False(CompanyNumbers.Convert(cover, 3, "kg").ok);
        }

        [Fact]
        public void A_quote_must_be_given_be_in_the_document_and_hold_the_number()
        {
            const string text = "2. Lớp bê tông bảo vệ cốt thép dầm 3 cm.\n3. Chiều dài neo 35d.";
            var rejected = new List<string>();
            var d = CompanyNumbers.BuildReview("ABC", true, PlanLogic.PlanFull, new[]
            {
                P("s.cover_beam", 3, "cm", "Lớp bê tông bảo vệ cốt thép dầm 3 cm"),
                P("s.cover_slab", 2, "cm", ""), // no quote
                P("s.cover_column", 3, "cm", "Lớp bê tông bảo vệ cột 3 cm"), // not in the document
                P("s.anchor", 40, "d", "Chiều dài neo 35d"), // the number is not in its quote
                P("x.unknown", 1, "mm", "x 1 mm"),
            }, Text(text), rejected);
            var row = Assert.Single(d.Rows);
            Assert.Equal("s.cover_beam", row.Item.Code);
            Assert.Equal(30, row.Candidates.Single().Value, 9);
            Assert.Equal("3 cm", row.Candidates.Single().Original);
            Assert.True(row.Ticked);
            Assert.Equal(4, rejected.Count);
            Assert.Contains(rejected, r => r.Contains("no quote"));
            Assert.Contains(rejected, r => r.Contains("not in the document"));
            Assert.Contains(rejected, r => r.Contains("not in its quote"));
            Assert.Contains(rejected, r => r.Contains("catalog"));
            // accents / punctuation / a decimal comma as Claude may write them do not matter
            Assert.True(CompanyNumbers.QuoteHasNumber("Ống thoát D110 dốc tối thiểu 1,5%", 1.5));
            Assert.False(CompanyNumbers.QuoteHasNumber("neo 300 mm", 30));
            Assert.Contains(CompanyNumbers.QuoteKey("lop be tong bao ve cot thep dam 3 cm"), CompanyNumbers.QuoteKey(text));
        }

        [Fact]
        public void Out_of_range_is_not_ticked_and_two_numbers_ask_for_a_choice()
        {
            const string text = "Lớp bảo vệ dầm 150 mm. Lớp bảo vệ sàn 15 mm; phụ lục: lớp bảo vệ sàn 20 mm.";
            var d = CompanyNumbers.BuildReview("ABC", true, PlanLogic.PlanFull, new[]
            {
                P("s.cover_beam", 150, "mm", "Lớp bảo vệ dầm 150 mm"),
                P("s.cover_slab", 15, "mm", "Lớp bảo vệ sàn 15 mm"),
                P("s.cover_slab", 20, "mm", "lớp bảo vệ sàn 20 mm", "tr. 9"),
                P("s.cover_slab", 20, "mm", "lớp bảo vệ sàn 20 mm", "tr. 9"), // the same number twice: one choice
            }, Text(text), new List<string>());
            var beam = d.Rows.Single(r => r.Item.Code == "s.cover_beam");
            Assert.False(beam.Ticked);
            Assert.False(beam.Candidates.Single().InRange);
            Assert.Contains("ngoài khoảng", beam.Warning);
            var slab = d.Rows.Single(r => r.Item.Code == "s.cover_slab");
            Assert.Equal(2, slab.Candidates.Count);
            Assert.False(slab.Ticked);
            Assert.Contains("2 số", slab.Warning);
            // a number read from a picture is never ticked by itself
            CompanyNumbers.NotePictures(1); // KTI-11: the user sent a photo in this chat
            var img = CompanyNumbers.BuildReview("ABC", true, PlanLogic.PlanFull, new[]
                { new CompanyNumbers.Proposal { Code = "s.cover_beam", Value = 30, Unit = "mm", Quote = "lop bao ve dam 30mm", Page = "tr. 2", FromImage = true /* a photo in the chat (KTI-11: a file must have been read) */ } }, null, new List<string>());
            Assert.False(img.Rows.Single().Ticked);
            Assert.Contains("đọc từ ảnh", img.Rows.Single().Warning);
        }

        // ------------------------------------------------------------ nothing before "Lưu"; save, use, back to the defaults

        [Fact]
        public void Nothing_is_used_until_saved_then_the_tools_read_it_with_its_source()
        {
            var d = CompanyNumbers.BuildReview("Công ty ABC", true, PlanLogic.PlanFull, new[] { P("s.cover_beam", 3, "cm", "Lớp bảo vệ dầm 3 cm") }, Text("Lớp bảo vệ dầm 3 cm"), new List<string>());
            CompanyNumbers.Keep(d);
            Assert.Equal(25, H8Numbers.CoverBeam); // shown on the card, not saved
            Assert.NotNull(CompanyNumbers.FindDraft(d.Id));
            var (s, saved) = CompanyNumbers.Save(_root, d, new[] { new CompanyNumbers.Decision { Code = "s.cover_beam", Accept = true } }, true, new DateTime(2026, 12, 2));
            Assert.Equal(1, saved);
            Assert.Null(CompanyNumbers.FindDraft(d.Id));
            Assert.Equal("Công ty ABC", CompanyNumbers.Active.Name);
            Assert.Equal(30, H8Numbers.CoverBeam);
            Assert.Equal(30, RebarLogic.Cover("beam", 16));
            var src = CompanyNumbers.Source("s.cover_beam");
            Assert.Equal("company_standard", src.Kind);
            Assert.Equal("Công ty ABC", src.Standard);
            Assert.Equal("Quy dinh ABC.docx", src.File);
            Assert.Equal("tr. 4", src.Page);
            Assert.Equal("Lớp bảo vệ dầm 3 cm", src.Quote);
            var def = CompanyNumbers.Source("s.cover_slab");
            Assert.Equal("plugin_default", def.Kind);
            Assert.Equal(20, def.Value);
            Assert.Contains("TCVN", def.Note);
            Assert.Contains("Công ty ABC", CompanyNumbers.UsedNote(NumberCatalog.Structure));
            Assert.Null(CompanyNumbers.UsedNote(NumberCatalog.Mep));
            // saved on disk, read again as AutoCAD starts
            CompanyNumbers.SetActive(null);
            Assert.Equal(25, H8Numbers.CoverBeam);
            Assert.Equal("Công ty ABC", CompanyNumbers.LoadActive(_root).Name);
            Assert.Equal(30, H8Numbers.CoverBeam);
            // "quay về mặc định"
            CompanyNumbers.Choose(_root, null);
            Assert.Null(CompanyNumbers.LoadActive(_root));
            Assert.Equal(25, H8Numbers.CoverBeam);
        }

        [Fact]
        public void Unticked_rows_are_not_saved_and_a_typed_number_is_marked_as_the_users()
        {
            var d = CompanyNumbers.BuildReview("ABC", true, PlanLogic.PlanFull, new[]
            {
                P("s.cover_beam", 30, "mm", "bảo vệ dầm 30 mm"), P("s.cover_slab", 15, "mm", "bảo vệ sàn 15 mm"), P("s.cover_slab", 20, "mm", "bảo vệ sàn 20 mm"),
            }, Text("bảo vệ dầm 30 mm; bảo vệ sàn 15 mm; bảo vệ sàn 20 mm"), new List<string>());
            CompanyNumbers.Keep(d);
            var (s, saved) = CompanyNumbers.Save(_root, d, new[]
            {
                new CompanyNumbers.Decision { Code = "s.cover_beam", Accept = false },
                new CompanyNumbers.Decision { Code = "s.cover_slab", Accept = true, Candidate = 1, Value = 22 },
            }, false, DateTime.Now);
            Assert.Equal(1, saved);
            Assert.False(s.Numbers.ContainsKey("s.cover_beam"));
            Assert.Equal(22, s.Numbers["s.cover_slab"].Value);
            Assert.True(s.Numbers["s.cover_slab"].EditedByUser);
            Assert.Equal("bảo vệ sàn 20 mm", s.Numbers["s.cover_slab"].Quote); // the second candidate's sentence
            Assert.Null(CompanyNumbers.Active); // not chosen for use
            Assert.Equal(20, H8Numbers.CoverSlab);
            using (CompanyNumbers.Use(s)) Assert.Equal(22, H8Numbers.CoverSlab);
        }

        [Fact]
        public void Numbers_go_into_the_same_store_as_the_template_standard_and_keep_its_limit()
        {
            // a standard learnt from a template (H4) gets numbers too: one standard, its layers kept
            var learnt = new CompanyStandard { Name = "ABC", Source = @"C:\mau.dwg", Layers = { new CompanyStandard.Layer { Name = "A-WALL" } } };
            CompanyStandardLogic.Save(_root, learnt);
            var d = CompanyNumbers.BuildReview("ABC", false, PlanLogic.PlanFull, new[] { P("t.stake_detail", 25, "m", "cọc chi tiết 25 m") }, Text("cọc chi tiết 25 m"), new List<string>());
            CompanyNumbers.Save(_root, d, new[] { new CompanyNumbers.Decision { Code = "t.stake_detail", Accept = true } }, true, DateTime.Now);
            var back = CompanyStandardLogic.Load(_root, "ABC");
            Assert.Equal("A-WALL", back.Layers.Single().Name);
            Assert.Equal(25, back.Numbers["t.stake_detail"].Value);
            Assert.Equal(25, H6Numbers.StakeDetailM);
            // a standard of numbers only is refused by the drawing tools (check / styles / sheets)
            var only = CompanyNumbers.BuildReview("Số XYZ", true, PlanLogic.PlanFull, new[] { P("s.anchor", 35, "d", "neo 35d") }, Text("neo 35d"), new List<string>());
            CompanyNumbers.Save(_root, only, new[] { new CompanyNumbers.Decision { Code = "s.anchor", Accept = true } }, false, DateTime.Now);
            Assert.False(CompanyStandardLogic.Load(_root, "Số XYZ").HasDrawingPart);
            Assert.Contains("only numbers", Assert.Throws<ToolException>(() => CompanyStandardLogic.RequireDrawing(_root, "Số XYZ", "check_drawing")).Message);
            Assert.Equal("ABC", CompanyStandardLogic.RequireDrawing(_root, "ABC", "check_drawing").Name);
            // the H4 limit counts every standard
            for (int i = 0; i < H4Numbers.MaxStandards - 2; i++) CompanyStandardLogic.Save(_root, new CompanyStandard { Name = "C" + i });
            var full = CompanyNumbers.BuildReview("Mới", true, PlanLogic.PlanFull, new[] { P("s.anchor", 35, "d", "neo 35d") }, Text("neo 35d"), new List<string>());
            Assert.Throws<ToolException>(() => CompanyNumbers.Save(_root, full, new[] { new CompanyNumbers.Decision { Code = "s.anchor", Accept = true } }, false, DateTime.Now));
        }

        [Fact]
        public void A_deleted_or_damaged_standard_in_use_falls_back_to_the_defaults()
        {
            var d = CompanyNumbers.BuildReview("ABC", true, PlanLogic.PlanFull, new[] { P("m.drain_slope", 1.5, "%", "ống thoát dốc 1,5 %") }, Text("ống thoát dốc 1,5 %"), new List<string>());
            CompanyNumbers.Save(_root, d, new[] { new CompanyNumbers.Decision { Code = "m.drain_slope", Accept = true } }, true, DateTime.Now);
            Assert.Equal(1.5, H7Numbers.DrainSlopePercent);
            Assert.Equal(2.5, MepLogic.DefaultSlope(60)); // the least slope of a small pipe still wins
            File.WriteAllText(Path.Combine(CompanyStandardLogic.FolderOf(_root, "ABC"), CompanyStandardLogic.DataFile), "{ hỏng");
            Assert.Null(CompanyNumbers.LoadActive(_root));
            Assert.Equal(2, H7Numbers.DrainSlopePercent);
            CompanyStandardLogic.Delete(_root, "ABC");
            Assert.Null(CompanyNumbers.LoadActive(_root));
        }

        // ------------------------------------------------------------ export / import

        [Fact]
        public void Export_and_import_keep_the_numbers_and_their_sources_and_go_through_the_card()
        {
            var s = new CompanyStandard { Name = "ABC", Layers = { new CompanyStandard.Layer { Name = "A-WALL" } } };
            s.Numbers["s.cover_beam"] = new NumberValue { Value = 30, Original = "3 cm", File = "Quy dinh.pdf", Page = "tr. 4", Quote = "bảo vệ dầm 3 cm" };
            s.Numbers["m.drain_slope"] = new NumberValue { Value = 1.5, File = "Quy dinh.pdf", Page = "tr. 9", Quote = "dốc 1,5%" };
            s.Numbers["s.cover_slab"] = new NumberValue { Value = 120, Quote = "sàn 120", EditedByUser = true };
            var json = CompanyNumbers.ExportJson(s);
            Assert.Contains(CompanyNumbers.ExportKind, json);
            var back = CompanyNumbers.ImportJson(json);
            Assert.Equal(3, back.Numbers.Count);
            Assert.Equal("tr. 4", back.Numbers["s.cover_beam"].Page);
            Assert.Throws<ToolException>(() => CompanyNumbers.ImportJson(CompanyStandardLogic.ToJson(s))); // not an export file
            Assert.Throws<ToolException>(() => CompanyNumbers.ImportJson("{ x"));
            // on a 2D machine: the MEP slope is kept in the standard but not shown; out of range: not ticked
            var rejected = new List<string>();
            var d = CompanyNumbers.ImportReview(back, "abc.json", PlanLogic.Plan2D, "ABC", rejected);
            Assert.Equal(new[] { "s.cover_slab", "s.cover_beam" }.OrderBy(x => x), d.Rows.Select(r => r.Item.Code).OrderBy(x => x));
            Assert.False(d.Rows.Single(r => r.Item.Code == "s.cover_slab").Ticked);
            Assert.True(d.Rows.Single(r => r.Item.Code == "s.cover_beam").Ticked);
            Assert.Contains(rejected, r => r.Contains("m.drain_slope"));
            Assert.Equal(25, H8Numbers.CoverBeam); // not before Lưu
            CompanyNumbers.Keep(d);
            var (saved, n) = CompanyNumbers.Save(_root, d, d.Rows.Select(r => new CompanyNumbers.Decision { Code = r.Item.Code, Accept = r.Ticked }), true, DateTime.Now);
            Assert.Equal(1, n);
            Assert.Equal("A-WALL", saved.Layers.Single().Name);
            Assert.Equal(1.5, saved.Numbers["m.drain_slope"].Value); // kept for the 3D machines of the company
            Assert.Equal(30, H8Numbers.CoverBeam);
            Assert.Equal("Quy dinh.pdf", CompanyNumbers.Source("s.cover_beam").File);
        }

        // ------------------------------------------------------------ documents

        private static byte[] Zip(params (string name, string text)[] entries)
        {
            using (var ms = new MemoryStream())
            {
                using (var z = new ZipArchive(ms, ZipArchiveMode.Create, true))
                    foreach (var (name, text) in entries)
                        using (var w = new StreamWriter(z.CreateEntry(name).Open(), new UTF8Encoding(false))) w.Write(text);
                return ms.ToArray();
            }
        }

        [Fact]
        public void Word_text_by_page_with_tables()
        {
            const string w = "xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"";
            var docx = Zip(("word/document.xml",
                $"<w:document {w}><w:body>" +
                "<w:p><w:r><w:t>QUY ĐỊNH BẢN VẼ</w:t></w:r></w:p>" +
                "<w:p><w:r><w:br w:type=\"page\"/><w:t>Lớp bê tông bảo vệ cốt thép dầm </w:t></w:r><w:r><w:t>30mm.</w:t></w:r></w:p>" +
                "<w:tbl><w:tr><w:tc><w:p><w:r><w:t>Neo thép</w:t></w:r></w:p></w:tc><w:tc><w:p><w:r><w:t>35d</w:t></w:r></w:p></w:tc></w:tr></w:tbl>" +
                "</w:body></w:document>"));
            var r = DocumentText.Read(@"C:\a\Quy dinh.docx", docx);
            Assert.Equal("docx", r.Kind);
            Assert.Equal("tr. 1", r.Pages[0].Label);
            Assert.Contains("QUY ĐỊNH", r.Pages[0].Text);
            var p2 = r.Pages.Single(p => p.Number == 2);
            Assert.Contains("Lớp bê tông bảo vệ cốt thép dầm 30mm.", p2.Text);
            Assert.Contains("Neo thép | 35d", p2.Text);
            // a quote from it passes the check
            var d = CompanyNumbers.BuildReview("ABC", true, PlanLogic.PlanFull,
                new[] { new CompanyNumbers.Proposal { Code = "s.cover_beam", Value = 30, Unit = "mm", Quote = "Lớp bê tông bảo vệ cốt thép dầm 30mm", Page = "tr. 2", File = "Quy dinh.docx" } },
                new Dictionary<string, string> { [@"C:\a\Quy dinh.docx"] = r.AllText }, new List<string>());
            Assert.Single(d.Rows);
        }

        [Fact]
        public void Excel_text_of_every_sheet_with_its_cells()
        {
            const string ns = "xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"";
            const string rns = "xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"";
            var xlsx = Zip(
                ("xl/workbook.xml", $"<workbook {ns} {rns}><sheets><sheet name=\"Kết cấu\" sheetId=\"1\" r:id=\"rId1\"/><sheet name=\"Ống\" sheetId=\"2\" r:id=\"rId2\"/></sheets></workbook>"),
                ("xl/_rels/workbook.xml.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Target=\"worksheets/sheet1.xml\"/><Relationship Id=\"rId2\" Target=\"worksheets/sheet2.xml\"/></Relationships>"),
                ("xl/sharedStrings.xml", $"<sst {ns}><si><t>Lớp bảo vệ dầm (mm)</t></si><si><t>Độ dốc ống thoát D110</t></si></sst>"),
                ("xl/worksheets/sheet1.xml", $"<worksheet {ns}><sheetData><row r=\"3\"><c r=\"A3\" t=\"s\"><v>0</v></c><c r=\"B3\"><v>30</v></c></row></sheetData></worksheet>"),
                ("xl/worksheets/sheet2.xml", $"<worksheet {ns}><sheetData><row r=\"5\"><c r=\"A5\" t=\"s\"><v>1</v></c><c r=\"B5\" t=\"inlineStr\"><is><t>1,5%</t></is></c></row></sheetData></worksheet>"));
            var r = DocumentText.Read("so.xlsx", xlsx);
            Assert.Equal(new[] { "sheet Kết cấu", "sheet Ống" }, r.Pages.Select(p => p.Label));
            Assert.Equal("[3] A: Lớp bảo vệ dầm (mm) | B: 30", r.Pages[0].Text); // sửa KTI-21: each cell with its column
            Assert.Equal("[5] A: Độ dốc ống thoát D110 | B: 1,5%", r.Pages[1].Text);
        }

        private static byte[] Pdf(params string[] pageStreams) => PdfWith(pageStreams.Select(s => (Encoding.GetEncoding("iso-8859-1").GetBytes(s), false)).ToArray(), null);

        private static byte[] PdfWith((byte[] content, bool flate)[] pages, string toUnicode)
        {
            var latin = Encoding.GetEncoding("iso-8859-1");
            var ms = new MemoryStream();
            void W(string s) { var b = latin.GetBytes(s); ms.Write(b, 0, b.Length); }
            W("%PDF-1.4\n");
            int n = pages.Length;
            var kids = string.Join(" ", Enumerable.Range(0, n).Select(i => $"{10 + i} 0 R"));
            W("1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");
            W($"2 0 obj\n<< /Type /Pages /Kids [{kids}] /Count {n} /Resources << /Font << /F1 3 0 R >> >> >>\nendobj\n");
            W(toUnicode == null ? "3 0 obj\n<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>\nendobj\n"
                : "3 0 obj\n<< /Type /Font /Subtype /Type0 /BaseFont /Arial /Encoding /Identity-H /ToUnicode 4 0 R >>\nendobj\n");
            if (toUnicode != null) { W($"4 0 obj\n<< /Length {toUnicode.Length} >>\nstream\n"); W(toUnicode); W("\nendstream\nendobj\n"); }
            for (int i = 0; i < n; i++)
            {
                W($"{10 + i} 0 obj\n<< /Type /Page /Parent 2 0 R /Contents {20 + i} 0 R >>\nendobj\n");
                var body = pages[i].content;
                if (pages[i].flate)
                {
                    using (var c = new MemoryStream())
                    {
                        c.WriteByte(0x78); c.WriteByte(0x9C);
                        using (var z = new DeflateStream(c, CompressionMode.Compress, true)) z.Write(body, 0, body.Length);
                        body = c.ToArray();
                    }
                }
                W($"{20 + i} 0 obj\n<< /Length {body.Length}{(pages[i].flate ? " /Filter /FlateDecode" : "")} >>\nstream\n");
                ms.Write(body, 0, body.Length);
                W("\nendstream\nendobj\n");
            }
            W("trailer\n<< /Root 1 0 R >>\n%%EOF\n");
            return ms.ToArray();
        }

        [Fact]
        public void Pdf_text_by_page_and_a_page_without_text_is_a_scan()
        {
            var pdf = Pdf(
                "BT /F1 12 Tf 72 720 Td (QUY DINH BAN VE CONG TY) Tj 0 -14 Td (Lop bao ve dam 30mm, neo 35d.) Tj ET",
                "q 100 0 0 100 0 0 cm /Im1 Do Q",
                "BT /F1 12 Tf 72 720 Td [(Doc ong thoat ) -250 (D110 1,5%)] TJ ET");
            var r = DocumentText.Read("quy-dinh.pdf", pdf);
            Assert.Equal(3, r.PageCount);
            Assert.Equal(new[] { 2 }, r.ScanPages);
            Assert.Equal("tr. 1", r.Pages[0].Label);
            Assert.Equal("QUY DINH BAN VE CONG TY\nLop bao ve dam 30mm, neo 35d.", r.Pages[0].Text);
            Assert.Equal("tr. 3", r.Pages[1].Label);
            Assert.Contains("Doc ong thoat D110 1,5%", r.Pages[1].Text);
        }

        [Fact]
        public void Pdf_with_compressed_streams_and_a_unicode_font_reads_vietnamese()
        {
            // a Word "Save as PDF": text in a Type0 font with codes 2 bytes long and a ToUnicode map
            const string text = "Lớp bảo vệ dầm 30 mm";
            var chars = text.Distinct().ToList();
            var cmap = "/CIDInit /ProcSet findresource begin 12 dict begin begincmap\n1 begincodespacerange <0000> <FFFF> endcodespacerange\n" +
                $"{chars.Count} beginbfchar\n" + string.Concat(chars.Select((c, i) => $"<{i + 1:X4}> <{(int)c:X4}>\n")) + "endbfchar\nendcmap\n";
            var hex = string.Concat(text.Select(c => (chars.IndexOf(c) + 1).ToString("X4")));
            var content = Encoding.ASCII.GetBytes($"BT /F1 11 Tf 1 0 0 1 72 700 Tm <{hex}> Tj ET");
            var r = DocumentText.Pdf(PdfWith(new[] { (content, true) }, cmap));
            Assert.Equal(text, r.Pages.Single().Text);
            Assert.Empty(r.ScanPages);
        }

        [Fact]
        public void A_protected_pdf_or_an_old_word_file_is_refused_plainly()
        {
            var enc = Encoding.ASCII.GetBytes("%PDF-1.6\n1 0 obj << /Type /Catalog >> endobj\ntrailer << /Root 1 0 R /Encrypt 5 0 R >>\n");
            Assert.Contains("protected", Assert.Throws<ToolException>(() => DocumentText.Read("a.pdf", enc)).Message);
            Assert.Contains(".docx", Assert.Throws<ToolException>(() => DocumentText.Read("a.doc", new byte[10])).Message);
            Assert.Equal("dòng 1–2", DocumentText.Read("a.txt", Encoding.UTF8.GetBytes("Lớp bảo vệ 25 mm\nNeo 30d")).Pages.Single().Label);
        }

        [Fact]
        public void The_tool_is_wired_for_every_plan_with_its_card_and_its_note_on_the_results()
        {
            var src = Src("plugin", "ClaudeCAD.Plugin", "Drawing", "CompanyNumbersTools.cs");
            Assert.Contains("new ToolDef(\"company_numbers\", false, CompanyNumbersTool, noTransaction: true)", src); // never changes the drawing: "Chỉ xem" too
            Assert.Contains("RequireOverwriteCard(ctx, p, tool, path, File.Exists(path)", src); // export over a file: the card
            Assert.Contains("CompanyNumbers.RequestReview(draft)", src); // propose / import only show the card
            Assert.DoesNotContain("CompanyNumbers.Save(", src); // the tool never saves: only "Lưu" on the card does
            var ctl = Src("plugin", "ClaudeCAD.Plugin", "ChatController.cs");
            Assert.Contains("CompanyNumbers.Save(Drawing.DrawingService.CompanyRoot, d, decisions, use, DateTime.Now, refused)", ctl); // Test & sửa I1: + the numbers refused (hard limits)
            Assert.Contains("DrawingService.WithNumbersNote(ExecuteOnMain(def, run, fixedFrame), tool)", Src("plugin", "ClaudeCAD.Plugin", "Drawing", "ToolDispatcher.cs")); // Test & sửa I1: inside CompanyNumbers.Pin()
            Assert.Contains("CompanyNumbers.LoadActive(DrawingService.CompanyRoot)", Src("plugin", "ClaudeCAD.Plugin", "PluginApp.cs"));
            Assert.Contains("[\"company_numbers\"] = \"Bộ chuẩn công ty: số\"", Src("plugin", "ClaudeCAD.Plugin", "UI", "ToolLabels.cs"));
            Assert.Contains("company_numbers", Src("plugin", "ClaudeCAD.Plugin", "Core", "Ucs.cs"));
            var card = Src("plugin", "ClaudeCAD.Plugin", "UI", "ChatControl.Numbers.cs");
            Assert.Contains("IsChecked = r.Ticked", card);
            Assert.Contains("Theme.ErrorFg", card); // out of range in red
        }
    }
    /// <summary>Test & sửa I1 (docs/ban-giao/nang-cap-i1-test.md): the fixes of the review, each with its test.</summary>
    [Collection("H6Numbers")] // the numbers in use are shared: never in parallel with the H6 / H7 / H8 tests
    public class NangCapI1TestTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "cc-i1t-" + Guid.NewGuid().ToString("N"));
        private readonly IDisposable _none = CompanyNumbers.Use(null);

        public void Dispose()
        {
            _none.Dispose();
            CompanyNumbers.ForgetUserMessages();
            try { Directory.Delete(_root, true); } catch (Exception) { }
        }

        private static string Src(params string[] parts) =>
            File.ReadAllText(Path.GetFullPath(Path.Combine(new[] { AppContext.BaseDirectory, "..", "..", "..", "..", ".." }.Concat(parts).ToArray())));

        private const string Doc = @"C:\docs\Quy dinh.docx";

        private static CompanyStandard With(string code, double v) =>
            new CompanyStandard { Name = "Tay", Numbers = { [code] = new NumberValue { Value = v, EditedByUser = true } } };

        [Fact]
        public void I1T01_a_number_beyond_the_hard_limits_is_never_used_so_no_tool_divides_by_zero_or_stalls()
        {
            // a standard file edited by hand (or saved before this fix): the tools keep the default beyond the hard limits
            using (CompanyNumbers.Use(With("t.major_every", 0.4))) Assert.Equal(5, H6Numbers.MajorEvery);          // rounds to 0: "every 0-th contour"
            using (CompanyNumbers.Use(With("t.profile_scale_v", 0.3))) Assert.Equal(100, H6Numbers.ProfileScaleV); // 1:0
            using (CompanyNumbers.Use(With("t.contour_500", 0.0001))) Assert.Equal(0.5, H6Numbers.ContourIntervalFor(500)); // millions of levels
            using (CompanyNumbers.Use(With("s.stock_length", 1))) Assert.Equal(11700, H8Numbers.StockLengthMm);
            using (CompanyNumbers.Use(With("s.cover_beam", 1e9))) Assert.Equal(25, H8Numbers.CoverBeam);
            using (CompanyNumbers.Use(With("t.stake_detail", double.NaN))) Assert.Equal(20, H6Numbers.StakeDetailM);
            // out of the reasonable range but within the hard limits: used (the user ticked it)
            using (CompanyNumbers.Use(With("s.cover_beam", 70))) Assert.Equal(70, H8Numbers.CoverBeam);   // range 15 – 60, hard 7.5 – 120
            using (CompanyNumbers.Use(With("m.clearance", 0))) Assert.Equal(0, H7Numbers.ClearanceMm);     // 0 is in range there
            using (CompanyNumbers.Use(With("t.major_every", 1))) Assert.Equal(1, H6Numbers.MajorEvery);    // hard 1 – 20
            // every item: the hard limits hold the reasonable range, an integer item never reaches 0
            foreach (var i in NumberCatalog.Items)
            {
                Assert.True(i.WithinHardLimits(i.Min) && i.WithinHardLimits(i.Max) && i.WithinHardLimits(i.Default), i.Code);
                Assert.False(i.WithinHardLimits(i.HardMax * 1.01 + 1), i.Code); // nâng cấp đợt I3: an item may carry its tool's own hard limits
                if (i.Integer) Assert.False(i.WithinHardLimits(0.4), i.Code);
                if (i.Min > 0) Assert.False(i.WithinHardLimits(0), i.Code);
            }
            // the listing shows what the tools use
            var tay = With("s.cover_beam", 1e9);
            var row = CompanyNumbers.Listing(PlanLogic.PlanFull, tay, false).Cast<Dictionary<string, object>>().First(x => (string)x["code"] == "s.cover_beam");
            Assert.Equal("25 mm", row["value"]);
        }

        [Fact]
        public void I1T01_the_card_refuses_to_save_a_number_beyond_the_hard_limits_even_ticked_or_typed()
        {
            var d = CompanyNumbers.BuildReview("ABC", true, PlanLogic.PlanFull, new[]
            {
                new CompanyNumbers.Proposal { Code = "t.contour_500", Value = 0.01, Unit = "m", Quote = "khoảng cao đều 0,01 m", Page = "tr. 2", File = Doc },
                new CompanyNumbers.Proposal { Code = "s.cover_beam", Value = 30, Unit = "mm", Quote = "bảo vệ dầm 30 mm", Page = "tr. 2", File = Doc },
            }, new Dictionary<string, string> { [Doc] = "khoảng cao đều 0,01 m; bảo vệ dầm 30 mm" }, new List<string>());
            var contour = d.Rows.First(r => r.Item.Code == "t.contour_500");
            Assert.False(contour.Ticked);
            Assert.Contains("giới hạn plugin", contour.Warning);
            CompanyNumbers.Keep(d);
            var refused = new List<string>();
            var (s, saved) = CompanyNumbers.Save(_root, d, new[]
            {
                new CompanyNumbers.Decision { Code = "t.contour_500", Accept = true },                       // ticked anyway
                new CompanyNumbers.Decision { Code = "s.cover_beam", Accept = true, Value = 0.5 },           // typed 0.5 mm
            }, true, DateTime.Now, refused);
            Assert.Equal(0, saved);
            Assert.Equal(2, refused.Count);
            Assert.Empty(s.Numbers);
            Assert.Equal(0.5, H6Numbers.ContourIntervalFor(500));
            Assert.Equal(25, H8Numbers.CoverBeam);
            // the card says it and blocks "Lưu" on such a row; the palette tells the user and Claude what was not saved
            var card = Src("plugin", "ClaudeCAD.Plugin", "UI", "ChatControl.Numbers.cs");
            Assert.Contains("!r.Item.WithinHardLimits(v)", card);
            Assert.Contains("!c.row.Item.WithinHardLimits(v)", card);
            Assert.Contains("Không lưu (vượt giới hạn plugin): {0}", Src("plugin", "ClaudeCAD.Plugin", "ChatController.cs"));
        }

        [Fact]
        public void I1T02_a_number_said_to_be_typed_by_the_user_must_quote_the_users_own_message()
        {
            // a document (or Claude) cannot claim "the user typed it": no check against a file, ticked, "Cậu gõ" on the card
            var rejected = new List<string>();
            var fake = new CompanyNumbers.Proposal { Code = "s.cover_column", Value = 15, Unit = "mm", Quote = "lớp bảo vệ cột 15 mm", FromUser = true };
            var d = CompanyNumbers.BuildReview("ABC", true, PlanLogic.PlanFull, new[] { fake }, null, rejected);
            Assert.Empty(d.Rows);
            Assert.Contains(rejected, r => r.Contains("from_user"));
            // the user did type it: one row, ticked, the user's words as its source
            CompanyNumbers.NoteUserMessage("Đổi lớp bảo vệ cột thành 35 mm nhé");
            rejected.Clear();
            var mine = new CompanyNumbers.Proposal { Code = "s.cover_column", Value = 35, Unit = "mm", Quote = "lớp bảo vệ cột thành 35 mm", FromUser = true };
            d = CompanyNumbers.BuildReview("ABC", true, PlanLogic.PlanFull, new[] { mine, fake }, null, rejected);
            Assert.Single(d.Rows);
            Assert.Single(d.Rows[0].Candidates);
            Assert.Equal(35, d.Rows[0].Candidates[0].Value);
            Assert.True(d.Rows[0].Ticked);
            Assert.Single(rejected);
            // only the last messages count; the palette notes what the user sends, not its own "[Bảng duyệt số: …]" lines
            for (int i = 0; i < CompanyNumbers.KeptUserMessages; i++) CompanyNumbers.NoteUserMessage("tin " + i);
            Assert.Empty(CompanyNumbers.BuildReview("ABC", true, PlanLogic.PlanFull, new[] { mine }, null, new List<string>()).Rows);
            var ctl = Src("plugin", "ClaudeCAD.Plugin", "ChatController.cs");
            Assert.Contains("CompanyNumbers.NoteUserMessage(m.Text)", ctl);
            Assert.Contains("StartsWith(\"[\", StringComparison.Ordinal)) CompanyNumbers.NoteUserMessage", ctl);
        }

        [Fact]
        public void I1T03_every_message_tells_claude_the_standard_in_use()
        {
            var ctl = Src("plugin", "ClaudeCAD.Plugin", "ChatController.cs");
            // the name in each message: written by the writer too (ad05aac), kept once
            Assert.Single(Regex.Matches(ctl, Regex.Escape("ctx[\"company_numbers\"] = CompanyNumbers.Active.Name")).Cast<Match>());
            Assert.Contains("company_numbers?: string;", Src("agent", "src", "ipc", "protocol.ts"));
            Assert.Contains("Bộ chuẩn công ty đang dùng", Src("agent", "src", "agent", "content.ts"));
            Assert.Contains("picks layers / styles only; the numbers always follow the standard in use", Src("agent", "src", "agent", "systemPrompt.ts"));
        }

        [Fact]
        public void I1T04_a_registered_item_and_the_catalog_cannot_change_while_the_plugin_runs()
        {
            var item = NumberCatalog.Get("s.cover_beam");
            Assert.Throws<InvalidOperationException>(() => item.Default = 40);
            Assert.Throws<InvalidOperationException>(() => item.Min = 0);
            Assert.Throws<InvalidOperationException>(() => item.Unit = "cm");
            item.Tools[0] = "nothing"; // a copy
            Assert.Equal("draw_rebar", item.Tools[0]);
            Assert.Equal(25, H8Numbers.CoverBeam);
            var list = (IList<NumberItem>)NumberCatalog.Items;
            Assert.True(list.IsReadOnly);
            Assert.Throws<NotSupportedException>(() => list.Clear());
            // an item is set freely until it is registered (I3 adds the 3D architecture group this way)
            var fresh = new NumberItem { Code = "x.test", Min = 1, Max = 2, Default = 1.5 };
            fresh.Default = 1.2;
            Assert.Equal(1.2, fresh.Default);
        }

        [Fact]
        public void I1T05_the_card_shows_its_sources_in_the_palette_language()
        {
            var d = CompanyNumbers.BuildReview("ABC", true, PlanLogic.PlanFull, new[]
            {
                new CompanyNumbers.Proposal { Code = "s.cover_beam", Value = 30, Unit = "mm", Quote = "bảo vệ dầm 30 mm", Page = "tr. 2", File = Doc },
            }, new Dictionary<string, string> { [Doc] = "bảo vệ dầm 30 mm" }, new List<string>());
            Assert.Equal("", d.Rows[0].CurrentStandard);
            Assert.Equal("mặc định plugin", d.Rows[0].CurrentSource); // what Claude reads stays Vietnamese
            Assert.True(L.HasEnglish("mặc định plugin") && L.HasEnglish("bộ chuẩn \"{0}\""));
            using (CompanyNumbers.Use(With("s.cover_beam", 28)))
            {
                var d2 = CompanyNumbers.BuildReview("ABC", true, PlanLogic.PlanFull, new[]
                {
                    new CompanyNumbers.Proposal { Code = "s.cover_beam", Value = 30, Unit = "mm", Quote = "bảo vệ dầm 30 mm", Page = "tr. 2", File = Doc },
                }, new Dictionary<string, string> { [Doc] = "bảo vệ dầm 30 mm" }, new List<string>());
                Assert.Equal("Tay", d2.Rows[0].CurrentStandard);
            }
            var card = Src("plugin", "ClaudeCAD.Plugin", "UI", "ChatControl.Numbers.cs");
            Assert.Contains("Tr(\"bộ chuẩn \\\"{0}\\\"\", r.CurrentStandard) : Tr(\"mặc định plugin\")", card);
            Assert.DoesNotContain("r.CurrentSource", card);
        }

        [Fact]
        public void I1T06_importing_over_a_standard_keeps_the_files_numbers_of_other_plans()
        {
            Directory.CreateDirectory(_root);
            // the existing standard on this 2D machine has its own cover; the file brings a 3D-only number (pipe size)
            CompanyStandardLogic.Save(_root, new CompanyStandard { Name = "ABC", Numbers = { ["s.cover_beam"] = new NumberValue { Value = 30 } } });
            var file = new CompanyStandard
            {
                Name = "ABC",
                Numbers = { ["s.cover_beam"] = new NumberValue { Value = 35 }, ["m.size_drain_wc"] = new NumberValue { Value = 125 } },
            };
            var imported = CompanyNumbers.ImportJson(CompanyNumbers.ExportJson(file));
            var d = CompanyNumbers.ImportReview(imported, "f.json", PlanLogic.Plan2D, null, new List<string>());
            Assert.Single(d.Rows); // the pipe size is not shown on a 2D machine
            CompanyNumbers.Keep(d);
            var (s, _) = CompanyNumbers.Save(_root, d, new[] { new CompanyNumbers.Decision { Code = "s.cover_beam", Accept = true } }, false, DateTime.Now);
            Assert.Equal(35, s.Numbers["s.cover_beam"].Value);
            Assert.Equal(125, s.Numbers["m.size_drain_wc"].Value); // kept for the 3D machines of the company
            Assert.Equal(125, CompanyStandardLogic.Load(_root, "ABC", "t").Numbers["m.size_drain_wc"].Value);
        }

        [Fact]
        public void I1T07_a_document_that_unpacks_too_far_is_refused_before_autocad_runs_out_of_memory()
        {
            byte[] Docx(int chars)
            {
                using (var ms = new MemoryStream())
                {
                    using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
                    using (var w = new StreamWriter(zip.CreateEntry("word/document.xml").Open(), new UTF8Encoding(false)))
                        w.Write("<w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:body><w:p><w:r><w:t>" +
                            "Lớp bảo vệ dầm 30 mm " + new string('x', chars) + "</w:t></w:r></w:p></w:body></w:document>");
                    return ms.ToArray();
                }
            }
            DocumentText.TestUnpackLimit = 1024 * 1024;
            try
            {
                Assert.Contains("30 mm", DocumentText.Read("a.docx", Docx(1000)).AllText);
                var big = Docx(3 * 1024 * 1024);
                Assert.True(big.Length < 100 * 1024); // small on disk
                var ex = Assert.Throws<ToolException>(() => DocumentText.Read("a.docx", big));
                Assert.Contains("unpacks to more than", ex.Message);
            }
            finally { DocumentText.TestUnpackLimit = null; }
            Assert.Equal(200, I1Numbers.MaxUnpackedMb);
            Assert.Contains("if (o.Length > UnpackLimit || _unpacked > UnpackLimit) throw TooBig();", Src("plugin", "ClaudeCAD.Plugin", "Core", "DocumentText.cs")); // a PDF stream too
        }

        [Fact]
        public void I1T08_one_tool_call_reads_one_standard_even_if_the_user_picks_another_meanwhile()
        {
            var a = With("s.cover_beam", 30);
            var b = new CompanyStandard { Name = "B", Numbers = { ["s.cover_beam"] = new NumberValue { Value = 40 } } };
            CompanyNumbers.SetActive(a);
            using (CompanyNumbers.Pin()) // the dispatcher, at the start of a call
            {
                Assert.Equal(30, H8Numbers.CoverBeam);
                CompanyNumbers.SetActive(b);                    // "Lưu" / ⚙ while the call runs
                Assert.Equal(30, H8Numbers.CoverBeam);          // the call keeps its standard: no half old, half new
                Assert.Equal("Tay", CompanyNumbers.Active.Name);
                Assert.Equal("Tay", CompanyNumbers.Source("s.cover_beam").Standard);
                Assert.Contains("\"Tay\"", CompanyNumbers.UsedNote(NumberCatalog.Structure)); // the note of the same call
                using (CompanyNumbers.Pin()) Assert.Equal(30, H8Numbers.CoverBeam); // nested: the same
                using (CompanyNumbers.Use(null)) Assert.Equal(25, H8Numbers.CoverBeam); // the self-test inside a call
                Assert.Equal(30, H8Numbers.CoverBeam);
            }
            Assert.Equal(40, H8Numbers.CoverBeam); // the next call reads the new choice
            // another thread (a background call) is not pinned by this one
            using (CompanyNumbers.Pin())
            {
                double other = 0;
                var t = new System.Threading.Thread(() => other = H8Numbers.CoverBeam);
                CompanyNumbers.SetActive(a);
                t.Start(); t.Join();
                Assert.Equal(30, other);
                Assert.Equal(40, H8Numbers.CoverBeam);
            }
            CompanyNumbers.SetActive(null);
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>Sửa KTI phần A (docs/ban-giao/nang-cap-i-sua-kti-a.md): reading the company's documents (DocumentText).</summary>
    [Collection("H6Numbers")] // DocumentText.TestUnpackLimit is shared with the I1 tests
    public class NangCapISuaKtiATests
    {
        private static readonly Encoding Latin = Encoding.GetEncoding("iso-8859-1");
        private const string W = "xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"";
        private const string Ns = "xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"";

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

        private static string WordText(string body) =>
            DocumentText.Read("a.docx", Zip(("word/document.xml", $"<w:document {W}><w:body>{body}</w:body></w:document>"))).AllText;

        [Fact]
        public void KTI05_word_keeps_the_text_right_after_a_run_s_text()
        {
            Assert.Contains("Lớp bảo vệ dầm 25\n30d là chiều dài neo", WordText("<w:p><w:r><w:t>Lớp bảo vệ dầm 25</w:t><w:br/><w:t>30d là chiều dài neo</w:t></w:r></w:p>"));
            Assert.Contains("Bước đai\t150", WordText("<w:p><w:r><w:t>Bước đai</w:t><w:tab/><w:t>150</w:t></w:r></w:p>"));
            Assert.Contains("neo 30d xong", WordText("<w:p><w:r><w:t xml:space=\"preserve\">neo </w:t><w:t>30d</w:t><w:t xml:space=\"preserve\"> xong</w:t></w:r></w:p>"));
            var r = DocumentText.Read("a.docx", Zip(("word/document.xml",
                $"<w:document {W}><w:body><w:p><w:r><w:t>Trang một</w:t><w:br w:type=\"page\"/><w:t>Trang hai</w:t></w:r></w:p></w:body></w:document>")));
            Assert.Equal(new[] { "tr. 1", "tr. 2" }, r.Pages.Select(p => p.Label));
        }

        [Fact]
        public void KTI20_word_counts_a_manual_page_break_and_the_saved_one_after_it_once()
        {
            var r = DocumentText.Read("a.docx", Zip(("word/document.xml", $"<w:document {W}><w:body>" +
                "<w:p><w:r><w:t>Một</w:t></w:r></w:p>" +
                "<w:p><w:r><w:br w:type=\"page\"/></w:r><w:r><w:lastRenderedPageBreak/><w:t>Hai</w:t></w:r></w:p>" +
                "<w:p><w:r><w:br w:type=\"page\"/></w:r><w:r><w:lastRenderedPageBreak/><w:t>Ba</w:t></w:r></w:p>" +
                "<w:p><w:r><w:lastRenderedPageBreak/><w:t>Bốn</w:t></w:r></w:p></w:body></w:document>")));
            Assert.Equal(new[] { "tr. 1", "tr. 2", "tr. 3", "tr. 4" }, r.Pages.Select(p => p.Label));
            Assert.Equal(4, r.PageCount);
        }

        private static byte[] Pdf(string content, string lengthPart, string extra = "")
        {
            var ms = new MemoryStream();
            void Wr(string s) { var b = Latin.GetBytes(s); ms.Write(b, 0, b.Length); }
            Wr("%PDF-1.4\n1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");
            Wr("2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 /Resources << /Font << /F1 4 0 R >> >> >>\nendobj\n");
            Wr("3 0 obj\n<< /Type /Page /Parent 2 0 R /Contents 5 0 R >>\nendobj\n");
            Wr("4 0 obj\n<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>\nendobj\n");
            Wr($"5 0 obj\n<< /Length {lengthPart} >>\nstream\n{content}\nendstream\nendobj\n");
            Wr($"12 0 obj\n{Latin.GetByteCount(content)}\nendobj\n345 0 obj\n{Latin.GetByteCount(content)}\nendobj\n");
            Wr(extra);
            Wr("trailer\n<< /Root 1 0 R >>\n%%EOF\n");
            return ms.ToArray();
        }

        [Fact]
        public void KTI06_a_pdf_length_given_by_reference_is_read_as_text_not_a_scan()
        {
            const string c = "BT /F1 12 Tf 72 700 Td (Lop be tong bao ve cot thep dam 25 mm) Tj ET";
            foreach (var len in new[] { "12 0 R", "345 0 R", "6 0 R", Latin.GetByteCount(c).ToString() })
            {
                var r = DocumentText.Read("a.pdf", Pdf(c, len));
                Assert.Empty(r.ScanPages);
                Assert.Contains("dam 25 mm", r.AllText);
            }
        }

        [Fact]
        public void KTI07_the_unpacking_limit_counts_the_whole_document_and_pictures_are_not_unpacked()
        {
            // many small parts that are each under the limit, together over it
            var sheets = Enumerable.Range(1, 6).Select(i => ($"xl/worksheets/sheet{i}.xml",
                $"<worksheet {Ns}><sheetData><row r=\"1\"><c r=\"A1\" t=\"inlineStr\"><is><t>{new string('x', 300 * 1024)}</t></is></c></row></sheetData></worksheet>")).ToArray();
            var xlsx = Zip(sheets);
            DocumentText.TestUnpackLimit = 1024 * 1024;
            try
            {
                var ex = Assert.Throws<ToolException>(() => DocumentText.Read("a.xlsx", xlsx));
                Assert.Contains("unpacks to more than", ex.Message);
                // a PDF with big picture streams: the pictures are skipped, the page text is read
                byte[] Packed(int n) { using (var o = new MemoryStream()) { o.WriteByte(0x78); o.WriteByte(0x9C); using (var z = new DeflateStream(o, CompressionMode.Compress, true)) z.Write(new byte[n], 0, n); return o.ToArray(); } }
                var img = Packed(2 * 1024 * 1024);
                var extra = new StringBuilder();
                var ms = new MemoryStream();
                const string c = "BT /F1 12 Tf 72 700 Td (Lop bao ve dam 25 mm) Tj ET";
                var head = Pdf(c, Latin.GetByteCount(c).ToString());
                ms.Write(head, 0, head.Length - "trailer\n<< /Root 1 0 R >>\n%%EOF\n".Length);
                for (int k = 0; k < 3; k++)
                {
                    var h = Latin.GetBytes($"{30 + k} 0 obj\n<< /Type /XObject /Subtype /Image /Width 2000 /Height 1000 /Length {img.Length} /Filter /FlateDecode >>\nstream\n");
                    ms.Write(h, 0, h.Length); ms.Write(img, 0, img.Length);
                    var t = Latin.GetBytes("\nendstream\nendobj\n"); ms.Write(t, 0, t.Length);
                }
                var tail = Latin.GetBytes("trailer\n<< /Root 1 0 R >>\n%%EOF\n"); ms.Write(tail, 0, tail.Length);
                var r = DocumentText.Read("a.pdf", ms.ToArray());
                Assert.Contains("dam 25 mm", r.AllText);
            }
            finally { DocumentText.TestUnpackLimit = null; }
        }

        [Fact]
        public void KTI21_excel_cells_keep_their_column_and_show_percent_dates_and_numbers_as_excel()
        {
            var xlsx = Zip(
                ("xl/workbook.xml", $"<workbook {Ns} xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets><sheet name=\"S\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>"),
                ("xl/_rels/workbook.xml.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Target=\"worksheets/sheet1.xml\"/></Relationships>"),
                ("xl/sharedStrings.xml", $"<sst {Ns}><si><t>Cấu kiện</t></si><si><t>Sàn</t></si><si><t>Dầm</t></si><si><t>Cột</t></si><si><t>Lớp bảo vệ (mm)</t></si></sst>"),
                ("xl/styles.xml", $"<styleSheet {Ns}><numFmts count=\"1\"><numFmt numFmtId=\"164\" formatCode=\"0.0%\"/></numFmts><cellXfs count=\"4\"><xf numFmtId=\"0\"/><xf numFmtId=\"10\"/><xf numFmtId=\"14\"/><xf numFmtId=\"164\"/></cellXfs></styleSheet>"),
                ("xl/worksheets/sheet1.xml", $"<worksheet {Ns}><sheetData>" +
                    "<row r=\"1\"><c r=\"A1\" t=\"s\"><v>0</v></c><c r=\"B1\" t=\"s\"><v>1</v></c><c r=\"C1\" t=\"s\"><v>2</v></c><c r=\"D1\" t=\"s\"><v>3</v></c></row>" +
                    "<row r=\"2\"><c r=\"A2\" t=\"s\"><v>4</v></c><c r=\"B2\"/><c r=\"D2\"><v>30</v></c></row>" +
                    "<row r=\"3\"><c r=\"A3\" s=\"1\"><v>0.02</v></c><c r=\"B3\" s=\"2\"><v>46023</v></c><c r=\"C3\"><v>0.30000000000000004</v></c><c r=\"D3\" s=\"3\"><v>0.015</v></c><c r=\"E3\" t=\"s\"><v>99</v></c></row>" +
                    "</sheetData></worksheet>"));
            var t = DocumentText.Read("a.xlsx", xlsx).AllText.Split('\n');
            Assert.Equal("[1] A: Cấu kiện | B: Sàn | C: Dầm | D: Cột", t[0]);
            Assert.Equal("[2] A: Lớp bảo vệ (mm) | D: 30", t[1]); // the 30 is the column's (Cột), not shifted
            Assert.Equal("[3] A: 2% | B: 01/01/2026 | C: 0.3 | D: 1.5%", t[2]); // a shared-string index outside the table is not shown
        }

        [Fact]
        public void KTI21_KTI34b_c_excel_with_prefixes_missing_and_chart_sheets()
        {
            var xlsx = Zip(
                ("xl/workbook.xml", "<x:workbook xmlns:x=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><x:sheets>" +
                    "<x:sheet name=\"Thép\" sheetId=\"1\" r:id=\"rId1\"/><x:sheet name=\"Mất\" sheetId=\"2\" r:id=\"rId2\"/><x:sheet name=\"Biểu đồ\" sheetId=\"3\" r:id=\"rId3\"/><x:sheet name=\"Trống\" sheetId=\"4\" r:id=\"rId4\"/></x:sheets></x:workbook>"),
                ("xl/_rels/workbook.xml.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Target=\"worksheets/sheet1.xml\"/>" +
                    "<Relationship Id=\"rId2\" Target=\"worksheets/sheet2.xml\"/><Relationship Id=\"rId3\" Target=\"chartsheets/sheet1.xml\"/><Relationship Id=\"rId4\" Target=\"worksheets/sheet4.xml\"/></Relationships>"),
                ("xl/worksheets/sheet1.xml", "<x:worksheet xmlns:x=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><x:sheetData><x:row r=\"1\"><x:c r=\"A1\" t=\"inlineStr\"><x:is><x:t>Neo</x:t></x:is></x:c><x:c r=\"B1\"><x:v>35</x:v></x:c></x:row></x:sheetData></x:worksheet>"),
                ("xl/worksheets/sheet4.xml", $"<worksheet {Ns}><sheetData/></worksheet>"));
            var r = DocumentText.Read("a.xlsx", xlsx);
            Assert.Equal("[1] A: Neo | B: 35", r.Pages.Single().Text);
            Assert.Equal(3, r.PageCount); // the chart sheet is not a sheet of cells
            Assert.Contains(r.Notes, n => n.Contains("sheet Mất") && n.Contains("missing"));
            Assert.Contains(r.Notes, n => n.Contains("sheet Trống") && n.Contains("empty"));
        }

        [Fact]
        public void KTI23_a_protected_or_damaged_office_file_is_explained_to_the_user()
        {
            var ole = new byte[] { 0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1, 0, 0, 0, 0 };
            Assert.Contains("password", Assert.Throws<ToolException>(() => DocumentText.Read("a.docx", ole)).Message);
            Assert.Contains("password", Assert.Throws<ToolException>(() => DocumentText.Read("a.xlsx", ole)).Message);
            Assert.Contains("damaged", Assert.Throws<ToolException>(() => DocumentText.Read("a.docx", new byte[0])).Message);
            Assert.Contains("damaged", Assert.Throws<ToolException>(() => DocumentText.Read("a.xlsx", Encoding.ASCII.GetBytes("PK not a zip"))).Message);
            var dtd = Zip(("word/document.xml", "<!DOCTYPE x [<!ENTITY a \"b\">]><w:document " + W + "><w:body/></w:document>"));
            Assert.Contains("DTD", Assert.Throws<ToolException>(() => DocumentText.Read("a.docx", dtd)).Message);
        }

        [Fact]
        public void KTI34a_d_e_not_a_pdf_text_lines_and_a_pdf_of_digits()
        {
            Assert.Contains("not a PDF", Assert.Throws<ToolException>(() => DocumentText.Read("a.pdf", new byte[] { 0x89, 0x50, 0x4E, 0x47, 1, 2, 3 })).Message);
            Assert.Contains("not a PDF", Assert.Throws<ToolException>(() => DocumentText.Read("a.pdf", new byte[0])).Message);
            var two = DocumentText.Read("a.txt", Encoding.UTF8.GetBytes("Neo 30d\nNối 40d\n"));
            Assert.Equal("dòng 1–2", two.Pages.Single().Label);
            Assert.Equal(0, DocumentText.Read("a.txt", new byte[0]).PageCount);
            // a long run of digits: read quickly (no backtracking through it)
            var digits = "%PDF-1.4\n" + string.Join(" ", Enumerable.Repeat(new string('7', 80), 3000)) + "\n%%EOF";
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var r = DocumentText.Read("a.pdf", Latin.GetBytes(digits));
            Assert.True(sw.Elapsed.TotalSeconds < 5, sw.Elapsed.ToString());
            Assert.Equal(0, r.PageCount);
            Assert.Equal(20, I1Numbers.PdfScanSeconds);
        }

        [Fact]
        public void Doubt6_a_page_of_symbols_from_an_unmapped_font_is_read_from_its_picture()
        {
            // bytes 0x80–0x9F of an old Vietnamese font come out as symbols / control characters, not letters
            var junk = new string(Enumerable.Range(0, 60).Select(i => (char)(0x80 + i % 32)).ToArray()) + " 25";
            var oct = string.Concat(junk.Select(ch => ch < 0x80 ? ch.ToString() : "\\" + Convert.ToString(ch, 8)));
            var c = $"BT /F1 12 Tf 72 700 Td ({oct}) Tj ET";
            var r = DocumentText.Read("a.pdf", Pdf(c, Latin.GetByteCount(c).ToString()));
            Assert.Equal(new[] { 1 }, r.ScanPages);
            Assert.Contains(r.Notes, n => n.Contains("old Vietnamese font"));
        }

        private static string Src(params string[] parts) =>
            File.ReadAllText(Path.GetFullPath(Path.Combine(new[] { AppContext.BaseDirectory, "..", "..", "..", "..", ".." }.Concat(parts).ToArray())));

        [Fact]
        public void KTI17_every_vietnamese_text_of_company_numbers_has_its_english_or_is_marked_as_data_for_claude()
        {
            var vi = new System.Text.RegularExpressions.Regex("[àáảãạăằắẳẵặâầấẩẫậđèéẻẽẹêềếểễệìíỉĩịòóỏõọôồốổỗộơờớởỡợùúủũụưừứửữựỳýỷỹỵ]", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            var pair = new System.Text.RegularExpressions.Regex("\\(\"[^\"]*\", \"[^\"]*\"\\)");
            var lines = Src("plugin", "ClaudeCAD.Plugin", "Core", "CompanyNumbers.cs").Split('\n');
            for (int k = 0; k < lines.Length; k++)
            {
                var t = lines[k].Trim();
                if (t.StartsWith("//") || !t.Contains("\"") || !vi.IsMatch(t)) continue;
                // the catalog (Vietnamese + English name), a pair, or text for Claude / parsing marked "vi-data"
                Assert.True(t.StartsWith("Add(") || pair.IsMatch(t) || t.Contains("vi-data"), "CompanyNumbers.cs line " + (k + 1) + ": " + t);
            }
            // the one stored text the card shows goes through Tr
            var card = Src("plugin", "ClaudeCAD.Plugin", "UI", "ChatControl.Numbers.cs");
            Assert.Contains("c.File == CompanyNumbers.ChatPicture ? Tr(\"ảnh gửi trong chat\")", card);
            Assert.Equal("ảnh gửi trong chat", CompanyNumbers.ChatPicture);
        }

        [Fact]
        public void KTI33_the_card_shows_units_and_decimals_as_the_customer_reads_them()
        {
            var card = Src("plugin", "ClaudeCAD.Plugin", "UI", "ChatControl.Numbers.cs");
            Assert.Contains("line.Children.Add(MutedText(UnitLabel(r.Item.Unit)));", card);
            foreach (var u in new[] { "case \"deg\": return \"°\";", "case \"count\": return \"\";", "case \"d\": return Tr(", "case \"x\": return Tr(" }) Assert.Contains(u, card);
            // the box shows the same decimal point as the shown numbers ("2.5 mm"); "2,5" is still read
            Assert.Contains("v.ToString(\"0.###\", CultureInfo.InvariantCulture)", card);
            Assert.Contains("Replace(',', '.')", card);
            Assert.Contains("lệnh kết cấu / ống / hạ tầng / kiến trúc 3D", card);
            Assert.Contains("3D architecture (storey", Src("agent", "src", "tools", "companyNumbers.ts"));
            Assert.Contains("infrastructure / 3D architecture tools now use", Src("plugin", "ClaudeCAD.Plugin", "Drawing", "CompanyNumbersTools.cs"));
        }
    }
}

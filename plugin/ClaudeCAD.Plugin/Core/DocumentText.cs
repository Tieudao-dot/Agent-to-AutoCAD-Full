using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>
    /// Nâng cấp đợt I1, AutoCAD-free: the text of a company document by page / sheet, for Claude to find numbers in and for the
    /// plugin to check the quotes: Word (.docx), Excel (.xlsx), text (.txt / .csv) and PDF with text (a small reader of the PDF's
    /// own text: no library added). A PDF page without text is a scan: its picture is read instead ("đọc từ ảnh, kiểm kỹ").
    /// </summary>
    public static class DocumentText
    {
        public sealed class Page
        {
            /// <summary>"tr. 3", "sheet Thép", "đoạn 12–40".</summary>
            public string Label = "";
            public int Number;
            public string Text = "";
        }

        public sealed class Result
        {
            public string Kind = "", File = "";
            public List<Page> Pages = new List<Page>();
            /// <summary>PDF pages (1-based) with no text: scans.</summary>
            public List<int> ScanPages = new List<int>();
            public int PageCount;
            public List<string> Notes = new List<string>();
            public string AllText => string.Join("\n", Pages.Select(p => p.Text));
        }

        public static readonly string[] Extensions = { ".pdf", ".docx", ".xlsx", ".txt", ".csv" };

        public static Result Read(string path, byte[] data)
        {
            var ext = Path.GetExtension(path ?? "").ToLowerInvariant();
            Result r;
            _unpacked = 0; // sửa KTI-07: one budget for the whole document
            try
            {
                r = ReadKind(ext, path, data ?? new byte[0]);
            }
            catch (ToolException) { throw; }
            // sửa KTI-23: a damaged / protected file is the user's to fix, said plainly (not "internal plugin error")
            catch (Exception ex) when (ex is InvalidDataException || ex is XmlException || ex is IOException || ex is FormatException ||
                                       ex is ArgumentException || ex is IndexOutOfRangeException || ex is OverflowException || ex is NotSupportedException)
            {
                throw Unreadable(ext, data, ex);
            }
            r.File = Path.GetFileName(path ?? "");
            return r;
        }

        /// <summary>Sửa KTI-23: why a Word / Excel / PDF file cannot be read, in words the user can act on.</summary>
        private static ToolException Unreadable(string ext, byte[] data, Exception ex)
        {
            var kind = ext == ".docx" ? "Word" : ext == ".xlsx" ? "Excel" : ext == ".pdf" ? "PDF" : "text";
            bool ole = data != null && data.Length >= 8 && data[0] == 0xD0 && data[1] == 0xCF && data[2] == 0x11 && data[3] == 0xE0;
            if (ole)
                return ToolException.Invalid($"{CompanyNumbers.Tool}: the {kind} file is protected by a password, or is an old .doc / .xls renamed: ask the user to open it and save a copy without a password as .{(ext == ".xlsx" ? "xlsx" : "docx")}.");
            if (ex is XmlException && ex.Message.IndexOf("DTD", StringComparison.OrdinalIgnoreCase) >= 0)
                return ToolException.Invalid($"{CompanyNumbers.Tool}: the {kind} file holds content the plugin does not read for safety (a DTD): ask the user to save it again from Word / Excel.");
            return ToolException.Invalid($"{CompanyNumbers.Tool}: the {kind} file is damaged or not a real {kind} file ({ex.GetType().Name}): ask the user to open it in {(kind == "text" ? "a text editor" : kind)} and save it again, or to send the pages with the numbers.");
        }

        private static Result ReadKind(string ext, string path, byte[] data)
        {
            Result r;
            switch (ext)
            {
                case ".docx": r = Docx(data); break;
                case ".xlsx": r = Xlsx(data); break;
                case ".pdf": r = Pdf(data); break;
                case ".txt": case ".csv": r = Plain(SurveyReader.DecodeText(data)); break;
                default:
                    throw ToolException.Invalid($"{CompanyNumbers.Tool}: cannot read '{Path.GetExtension(path)}' files. Read: PDF, Word (.docx), Excel (.xlsx), .txt; " +
                        "a photo / scan picture: the user attaches it to the chat and you read it yourself (from_image). An old .doc / .xls: ask the user to save it as .docx / .xlsx.");
            }
            return r;
        }

        // ------------------------------------------------------------ text

        public static Result Plain(string text)
        {
            var r = new Result { Kind = "txt" };
            var all = (text ?? "").Replace("\r\n", "\n");
            if (all.EndsWith("\n", StringComparison.Ordinal)) all = all.Substring(0, all.Length - 1); // sửa KTI-34d: the last line break is not a line
            var lines = all.Length == 0 ? new string[0] : all.Split('\n');
            const int per = 60;
            for (int i = 0; i < lines.Length; i += per)
                r.Pages.Add(new Page { Number = i / per + 1, Label = $"dòng {i + 1}–{Math.Min(lines.Length, i + per)}", Text = string.Join("\n", lines.Skip(i).Take(per)) });
            r.PageCount = r.Pages.Count;
            return r;
        }

        // ------------------------------------------------------------ Word

        public static Result Docx(byte[] data)
        {
            var r = new Result { Kind = "docx" };
            using (var zip = new ZipArchive(new MemoryStream(data), ZipArchiveMode.Read))
            {
                var e = zip.GetEntry("word/document.xml") ?? throw ToolException.Invalid($"{CompanyNumbers.Tool}: the Word file has no document part (damaged?).");
                int page = 1;
                var sb = new StringBuilder();
                int inCell = 0;
                bool justBroke = false; // sửa KTI-20: no text since a manual page break
                void Flush()
                {
                    var t = sb.ToString().Trim();
                    if (t.Length > 0) r.Pages.Add(new Page { Number = page, Label = $"tr. {page}", Text = t });
                    sb.Clear();
                }
                using (var s = Capped(e.Open()))
                using (var x = XmlReader.Create(s, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
                {
                    // sửa KTI-05: ReadElementContentAsString leaves the reader on the next node, which must be looked at too
                    bool more = x.Read();
                    while (more)
                    {
                        if (x.NodeType == XmlNodeType.Element && x.LocalName == "t")
                        {
                            var t = x.ReadElementContentAsString();
                            if (t.Length > 0) { sb.Append(t); justBroke = false; }
                            more = !x.EOF;
                            continue;
                        }
                        if (x.NodeType == XmlNodeType.Element)
                        {
                            switch (x.LocalName)
                            {
                                case "tab": sb.Append('\t'); break;
                                case "br":
                                    if (x.GetAttribute("type", x.NamespaceURI) == "page" || x.GetAttribute("w:type") == "page") { Flush(); page++; justBroke = true; }
                                    else sb.Append('\n');
                                    break;
                                // the page break Word saved right after a manual one is the same page break (sửa KTI-20)
                                case "lastRenderedPageBreak": if (!justBroke) { Flush(); page++; } justBroke = false; break;
                                case "tc": if (!x.IsEmptyElement) inCell++; break;
                            }
                        }
                        else if (x.NodeType == XmlNodeType.EndElement)
                        {
                            // a table: the cells of a row on one line, "a | b"
                            if (x.LocalName == "p") sb.Append(inCell > 0 ? ' ' : '\n');
                            else if (x.LocalName == "tc") { inCell = Math.Max(0, inCell - 1); while (sb.Length > 0 && sb[sb.Length - 1] == ' ') sb.Length--; sb.Append(" | "); }
                            else if (x.LocalName == "tr") { if (sb.Length >= 3 && sb.ToString(sb.Length - 3, 3) == " | ") sb.Length -= 3; sb.Append('\n'); }
                        }
                        more = x.Read();
                    }
                }
                Flush();
            }
            // pages split by Word's breaks can repeat a number when one page has several parts: join them
            r.Pages = r.Pages.GroupBy(p => p.Number).Select(g => new Page { Number = g.Key, Label = $"tr. {g.Key}", Text = string.Join("\n", g.Select(p => p.Text)) }).ToList();
            r.PageCount = r.Pages.Count == 0 ? 0 : r.Pages.Max(p => p.Number);
            r.Notes.Add("Word pages are counted from the page breaks Word saved (tr. n); they match the printed pages when the file was last saved by Word.");
            return r;
        }

        // ------------------------------------------------------------ Excel

        /// <summary>
        /// Excel: every worksheet, one line per row, each cell with its column ("[2] A: Lớp bảo vệ | D: 30") so an empty cell does not
        /// shift the others (sửa KTI-21). Read as a stream (sửa KTI-07: a big sheet is not loaded whole); XML prefixes ("x:row") are
        /// ignored (sửa KTI-34b); percent / date cells are written as Excel shows them, other numbers rounded to 12 significant digits.
        /// </summary>
        public static Result Xlsx(byte[] data)
        {
            var r = new Result { Kind = "xlsx" };
            using (var zip = new ZipArchive(new MemoryStream(data), ZipArchiveMode.Read))
            {
                var shared = new List<string>();
                var ss = zip.GetEntry("xl/sharedStrings.xml");
                if (ss != null)
                    using (var x = Reader(ss))
                    {
                        StringBuilder si = null;
                        bool more = x.Read();
                        while (more)
                        {
                            if (x.NodeType == XmlNodeType.Element && x.LocalName == "t" && si != null)
                            {
                                si.Append(x.ReadElementContentAsString()); // already on the next node (as in Word, sửa KTI-05)
                                more = !x.EOF;
                                continue;
                            }
                            if (x.NodeType == XmlNodeType.Element && x.LocalName == "si") { si = new StringBuilder(); if (x.IsEmptyElement) { shared.Add(""); si = null; } }
                            else if (x.NodeType == XmlNodeType.EndElement && x.LocalName == "si" && si != null) { shared.Add(si.ToString()); si = null; }
                            more = x.Read();
                        }
                    }
                var styles = CellStyles(zip.GetEntry("xl/styles.xml"));
                var sheets = new List<(string name, string path)>();
                var wb = zip.GetEntry("xl/workbook.xml");
                var rels = zip.GetEntry("xl/_rels/workbook.xml.rels");
                if (wb != null && rels != null)
                {
                    var relMap = new Dictionary<string, string>();
                    foreach (XmlElement rel in Load(rels).GetElementsByTagName("*").OfType<XmlElement>().Where(e => e.LocalName == "Relationship")) relMap[rel.GetAttribute("Id")] = rel.GetAttribute("Target");
                    foreach (XmlElement sh in Load(wb).GetElementsByTagName("*").OfType<XmlElement>().Where(e => e.LocalName == "sheet"))
                    {
                        var id = sh.Attributes.Cast<XmlAttribute>().FirstOrDefault(a => a.LocalName == "id")?.Value;
                        if (id != null && relMap.TryGetValue(id, out var target))
                            sheets.Add((sh.GetAttribute("name"), target.StartsWith("/") ? target.TrimStart('/') : "xl/" + target));
                    }
                }
                if (sheets.Count == 0)
                    sheets = zip.Entries.Where(x => Regex.IsMatch(x.FullName, @"^xl/worksheets/sheet\d+\.xml$", RegexOptions.IgnoreCase)).Select(x => (Path.GetFileNameWithoutExtension(x.Name), x.FullName)).ToList();
                int n = 0;
                foreach (var (name, path) in sheets)
                {
                    // sửa KTI-34c: a chart sheet has no cells; a sheet missing from the file is said, not skipped silently
                    if (path.IndexOf("chartsheets/", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    n++;
                    var e = zip.GetEntry(path);
                    if (e == null) { r.Notes.Add($"sheet {name}: missing from the file (damaged?), not read."); continue; }
                    var text = SheetText(e, shared, styles);
                    if (text.Length == 0) { r.Notes.Add($"sheet {name}: empty."); continue; }
                    r.Pages.Add(new Page { Number = n, Label = $"sheet {name}", Text = text });
                }
                r.PageCount = n;
            }
            return r;
        }

        private static XmlReader Reader(ZipArchiveEntry e) =>
            XmlReader.Create(Capped(e.Open()), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, CloseInput = true });

        /// <summary>Style index → 'p' (percent), 'd' (date) or '\0', from the number format of each cell style (cellXfs).</summary>
        private static List<char> CellStyles(ZipArchiveEntry e)
        {
            var kinds = new List<char>();
            if (e == null) return kinds;
            var custom = new Dictionary<int, string>();
            bool inXfs = false;
            using (var x = Reader(e))
                while (x.Read())
                {
                    if (x.NodeType == XmlNodeType.Element && x.LocalName == "numFmt" && int.TryParse(x.GetAttribute("numFmtId"), out var fid)) custom[fid] = x.GetAttribute("formatCode") ?? "";
                    else if (x.NodeType == XmlNodeType.Element && x.LocalName == "cellXfs") inXfs = !x.IsEmptyElement;
                    else if (x.NodeType == XmlNodeType.EndElement && x.LocalName == "cellXfs") inXfs = false;
                    else if (inXfs && x.NodeType == XmlNodeType.Element && x.LocalName == "xf")
                    {
                        int.TryParse(x.GetAttribute("numFmtId"), out var id);
                        char k = '\0';
                        if (id == 9 || id == 10) k = 'p';
                        else if ((id >= 14 && id <= 22) || (id >= 45 && id <= 47)) k = 'd';
                        else if (custom.TryGetValue(id, out var code))
                        {
                            var bare = Regex.Replace(code, "\"[^\"]*\"|\\[[^\\]]*\\]", "");
                            if (bare.Contains("%")) k = 'p';
                            else if (Regex.IsMatch(bare, "[dy]", RegexOptions.IgnoreCase)) k = 'd';
                        }
                        kinds.Add(k);
                    }
                }
            return kinds;
        }

        private static string SheetText(ZipArchiveEntry e, List<string> shared, List<char> styles)
        {
            var sb = new StringBuilder();
            var cells = new List<string>();
            string rowRef = "", col = "", type = "", value = null, inline = null;
            int style = -1;
            bool inCell = false;
            void EndCell()
            {
                if (!inCell) return;
                var v = CellValue(type, value, inline, style, shared, styles);
                if (v.Length > 0) cells.Add((col.Length > 0 ? col + ": " : "") + v);
                inCell = false;
            }
            void EndRow()
            {
                EndCell();
                if (cells.Count > 0) sb.Append($"[{rowRef}] ").Append(string.Join(" | ", cells)).Append('\n');
                cells.Clear();
            }
            using (var x = Reader(e))
            {
                // as in Word (sửa KTI-05): after ReadElementContentAsString the reader is already on the next node
                bool more = x.Read();
                while (more)
                {
                    if (x.NodeType == XmlNodeType.Element)
                    {
                        switch (x.LocalName)
                        {
                            case "row":
                                rowRef = x.GetAttribute("r") ?? ""; cells.Clear();
                                if (x.IsEmptyElement) EndRow();
                                break;
                            case "c":
                                EndCell();
                                col = Regex.Match(x.GetAttribute("r") ?? "", "^[A-Za-z]+").Value.ToUpperInvariant();
                                type = x.GetAttribute("t") ?? ""; value = null; inline = null;
                                style = int.TryParse(x.GetAttribute("s"), out var st) ? st : -1;
                                inCell = !x.IsEmptyElement;
                                break;
                            case "v":
                                if (inCell) { value = x.ReadElementContentAsString(); more = !x.EOF; continue; }
                                break;
                            case "t":
                                if (inCell) { inline = (inline ?? "") + x.ReadElementContentAsString(); more = !x.EOF; continue; }
                                break;
                        }
                    }
                    else if (x.NodeType == XmlNodeType.EndElement)
                    {
                        if (x.LocalName == "c") EndCell();
                        else if (x.LocalName == "row") EndRow();
                    }
                    more = x.Read();
                }
            }
            return sb.ToString().TrimEnd();
        }

        private static string CellValue(string type, string value, string inline, int style, List<string> shared, List<char> styles)
        {
            if (type == "inlineStr") return (inline ?? "").Trim();
            var v = (value ?? "").Trim();
            if (v.Length == 0) return "";
            if (type == "s") return int.TryParse(v, out var i) && i >= 0 && i < shared.Count ? shared[i].Trim() : ""; // an index outside the table is not a number of the sheet
            if (type == "str" || type == "e") return v;
            if (type == "b") return v == "1" ? "TRUE" : "FALSE";
            if (!double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var d)) return v;
            char k = style >= 0 && style < styles.Count ? styles[style] : '\0';
            if (k == 'p') return Num(d * 100) + "%";
            if (k == 'd' && d > 0 && d < 2958466)
            {
                try { var dt = DateTime.FromOADate(d); return dt.TimeOfDay.TotalSeconds < 1 ? dt.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) : dt.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture); }
                catch (ArgumentException) { }
            }
            return Num(d);
        }

        /// <summary>A number as Excel shows it: no float noise (0.30000000000000004 → 0.3).</summary>
        private static string Num(double d) => double.Parse(d.ToString("G12", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture).ToString("0.############", CultureInfo.InvariantCulture);

        private static XmlDocument Load(ZipArchiveEntry e)
        {
            var doc = new XmlDocument { XmlResolver = null };
            using (var s = Capped(e.Open()))
            using (var x = XmlReader.Create(s, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
                doc.Load(x);
            return doc;
        }

        // ------------------------------------------------------------ PDF (text only)

        private sealed class PdfObj
        {
            public string Dict = "";
            public byte[] Stream;
        }

        private static readonly Encoding Latin1 = Encoding.GetEncoding("iso-8859-1");
        private static Encoding _winAnsi;
        private static Encoding WinAnsi
        {
            get
            {
                if (_winAnsi != null) return _winAnsi;
#if NETCOREAPP
                try { Encoding.RegisterProvider(CodePagesEncodingProvider.Instance); } catch (Exception) { }
#endif
                try { _winAnsi = Encoding.GetEncoding(1252); } catch (Exception) { _winAnsi = Latin1; }
                return _winAnsi;
            }
        }

        public static Result Pdf(byte[] data)
        {
            var r = new Result { Kind = "pdf" };
            // sửa KTI-34a: a picture or an empty file named .pdf is not read as "a PDF with 0 pages"
            var head = Latin1.GetString(data, 0, Math.Min(data.Length, 1024));
            if (head.IndexOf("%PDF-", StringComparison.Ordinal) < 0)
                throw ToolException.Invalid($"{CompanyNumbers.Tool}: the file is not a PDF (empty, or another kind of file renamed .pdf): ask the user for the real file; a photo goes into the chat as a picture.");
            var raw = Latin1.GetString(data);
            if (Regex.IsMatch(raw, @"/Encrypt\s+\d+\s+\d+\s+R|/Encrypt\s*<<"))
                throw ToolException.Invalid($"{CompanyNumbers.Tool}: the PDF is protected (encrypted): ask the user for a copy without a password, or to export it again.");
            var objs = Objects(data, raw);
            var catalog = objs.Values.FirstOrDefault(o => Regex.IsMatch(o.Dict, @"/Type\s*/Catalog\b"));
            var pages = new List<PdfObj>();
            if (catalog != null && Ref(catalog.Dict, "Pages") is int root && objs.TryGetValue(root, out var rootObj)) Kids(objs, rootObj, pages, 0);
            if (pages.Count == 0) pages = objs.Values.Where(o => Regex.IsMatch(o.Dict, @"/Type\s*/Page\b(?!s)")).ToList();
            r.PageCount = pages.Count;
            var garbled = new List<int>();
            for (int i = 0; i < pages.Count; i++)
            {
                string text;
                try { text = PageText(objs, pages[i]); }
                catch (ToolException) { throw; } // Test & sửa I1: unpacks too far
                catch (Exception) { text = ""; }
                text = Regex.Replace(text, @"[ \t]+\n", "\n").Trim();
                if (text.Count(char.IsLetterOrDigit) < I1Numbers.ScanPageChars) { r.ScanPages.Add(i + 1); continue; }
                // nghi vấn 6: an old Vietnamese font with no ToUnicode map gives symbols, not words: read that page from its picture
                if (Garbled(text)) { r.ScanPages.Add(i + 1); garbled.Add(i + 1); continue; }
                r.Pages.Add(new Page { Number = i + 1, Label = $"tr. {i + 1}", Text = text });
            }
            if (garbled.Count > 0)
                r.Notes.Add($"Pages {string.Join(", ", garbled.Take(20))} have text in a font the plugin cannot turn into letters (an old Vietnamese font): they are read from their pictures like scans; check those numbers carefully.");
            return r;
        }

        /// <summary>Nghi vấn 6: most of the "letters" are symbols / private-use / unassigned characters (an unmapped legacy font).</summary>
        private static bool Garbled(string text)
        {
            int odd = 0, all = 0;
            foreach (var ch in text)
            {
                if (char.IsWhiteSpace(ch)) continue;
                all++;
                var cat = CharUnicodeInfo.GetUnicodeCategory(ch);
                // unreadable: control / private-use / unassigned, or a symbol / punctuation outside ASCII (letters with marks are fine)
                if (cat == UnicodeCategory.PrivateUse || cat == UnicodeCategory.OtherNotAssigned || cat == UnicodeCategory.Control || cat == UnicodeCategory.Surrogate || ch == '\uFFFD'
                    || (ch >= '\u0080' && !char.IsLetterOrDigit(ch))) odd++;
            }
            return all >= 20 && odd * 10 > all * 3; // more than 30 %
        }

        private static void Kids(Dictionary<int, PdfObj> objs, PdfObj node, List<PdfObj> pages, int depth)
        {
            if (depth > 50) return;
            if (Regex.IsMatch(node.Dict, @"/Type\s*/Page\b(?!s)")) { pages.Add(node); return; }
            var m = Regex.Match(node.Dict, @"/Kids\s*\[([^\]]*)\]");
            if (!m.Success) return;
            foreach (Match k in Regex.Matches(m.Groups[1].Value, @"(\d+)\s+\d+\s+R"))
                if (objs.TryGetValue(int.Parse(k.Groups[1].Value, CultureInfo.InvariantCulture), out var kid)) Kids(objs, kid, pages, depth + 1);
        }

        private static int? Ref(string dict, string key)
        {
            var m = Regex.Match(dict ?? "", "/" + key + @"\s+(\d+)\s+\d+\s+R");
            return m.Success ? int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : (int?)null;
        }

        /// <summary>Every object of the file (later ones win), streams decoded; the objects inside object streams too.</summary>
        private static Dictionary<int, PdfObj> Objects(byte[] data, string raw)
        {
            var objs = new Dictionary<int, PdfObj>();
            // sửa KTI-34e: no backtracking through long digit runs (a file of digits took minutes), and a time limit
            MatchCollection found;
            try
            {
                found = new Regex(@"(?<!\d)(\d+)\s+(\d+)\s+obj\b", RegexOptions.None, TimeSpan.FromSeconds(I1Numbers.PdfScanSeconds)).Matches(raw);
                _ = found.Count; // evaluate now, inside the time limit
            }
            catch (RegexMatchTimeoutException)
            {
                throw ToolException.Invalid($"{CompanyNumbers.Tool}: the PDF takes too long to read (over {I1Numbers.PdfScanSeconds} s; an unusual file): ask the user for the pages with the numbers, or to print them to a new PDF.");
            }
            foreach (Match m in found)
            {
                int num = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                int start = m.Index + m.Length;
                int end = raw.IndexOf("endobj", start, StringComparison.Ordinal);
                if (end < 0) end = raw.Length;
                var body = raw.Substring(start, end - start);
                var o = new PdfObj();
                int si = body.IndexOf("stream", StringComparison.Ordinal);
                if (si >= 0 && body.IndexOf("endstream", si, StringComparison.Ordinal) > si && body.Substring(0, si).Contains("<<"))
                {
                    o.Dict = body.Substring(0, si);
                    int ds = start + si + 6;
                    if (ds < raw.Length && raw[ds] == '\r') ds++;
                    if (ds < raw.Length && raw[ds] == '\n') ds++;
                    int len = -1;
                    // sửa KTI-06: "/Length 12 0 R" is a reference (not the length 1): the whole number, then not "0 R"
                    var lm = Regex.Match(o.Dict, @"/Length\s+(\d+)(?!\d)(?!\s+\d+\s+R)");
                    if (lm.Success) len = int.Parse(lm.Groups[1].Value, CultureInfo.InvariantCulture);
                    int es = raw.IndexOf("endstream", ds, StringComparison.Ordinal);
                    if (len < 0 || ds + len > raw.Length || ds + len > es + 2) len = Math.Max(0, es - ds);
                    // sửa KTI-07: pictures are never unpacked (only page text, fonts' maps and object streams are read)
                    if (!Regex.IsMatch(o.Dict, @"/Subtype\s*/Image\b"))
                    {
                        var bytes = new byte[len];
                        Array.Copy(data, ds, bytes, 0, len);
                        o.Stream = Decode(o.Dict, bytes);
                    }
                }
                else o.Dict = body;
                objs[num] = o;
            }
            // object streams (PDF 1.5): "num offset" pairs, then the objects
            foreach (var os in objs.Values.Where(o => o.Stream != null && Regex.IsMatch(o.Dict, @"/Type\s*/ObjStm\b")).ToList())
            {
                try
                {
                    int n = int.Parse(Regex.Match(os.Dict, @"/N\s+(\d+)").Groups[1].Value, CultureInfo.InvariantCulture);
                    int first = int.Parse(Regex.Match(os.Dict, @"/First\s+(\d+)").Groups[1].Value, CultureInfo.InvariantCulture);
                    var s = Latin1.GetString(os.Stream);
                    var head = s.Substring(0, Math.Min(first, s.Length)).Split(new[] { ' ', '\r', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                    for (int i = 0; i + 1 < head.Length && i / 2 < n; i += 2)
                    {
                        int num = int.Parse(head[i], CultureInfo.InvariantCulture), off = int.Parse(head[i + 1], CultureInfo.InvariantCulture);
                        int next = i + 3 < head.Length ? int.Parse(head[i + 3], CultureInfo.InvariantCulture) : s.Length - first;
                        int a = first + off, b = Math.Min(s.Length, first + next);
                        if (a < s.Length && b > a && !objs.ContainsKey(num)) objs[num] = new PdfObj { Dict = s.Substring(a, b - a) };
                    }
                }
                catch (ToolException) { throw; } // Test & sửa I1: unpacks too far
                catch (Exception) { }
            }
            return objs;
        }

        private static byte[] Decode(string dict, byte[] bytes)
        {
            if (!dict.Contains("/Filter")) return bytes;
            if (!Regex.IsMatch(dict, @"/Filter\s*(\[\s*)?/FlateDecode\s*\]?(?!\s*/)") && !Regex.IsMatch(dict, @"/Filter\s*/FlateDecode\b")) return null;
            try
            {
                using (var ms = new MemoryStream(bytes, 2, Math.Max(0, bytes.Length - 2)))
                using (var z = new DeflateStream(ms, CompressionMode.Decompress))
                using (var o = new MemoryStream())
                {
                    var buf = new byte[8192];
                    int k;
                    try
                    {
                        while ((k = z.Read(buf, 0, buf.Length)) > 0)
                        {
                            o.Write(buf, 0, k);
                            _unpacked += k; // sửa KTI-07: counted for the whole document
                            if (o.Length > UnpackLimit || _unpacked > UnpackLimit) throw TooBig(); // Test & sửa I1: a "zip bomb" stream
                        }
                    }
                    catch (InvalidDataException) { } // a stream cut short: keep what was read
                    return o.ToArray();
                }
            }
            catch (ToolException) { throw; } // Test & sửa I1: unpacks too far
            catch (Exception) { return null; }
        }

        private sealed class Font
        {
            public Dictionary<int, string> Map = new Dictionary<int, string>();
            public int Bytes = 1;
        }

        private static string Resolve(Dictionary<int, PdfObj> objs, string dict, string key, int depth = 0)
        {
            // a key's value: a dictionary written in place, or a reference to one
            var r = Ref(dict, key);
            if (r.HasValue) return objs.TryGetValue(r.Value, out var o) ? o.Dict : "";
            int i = Regex.Match(dict ?? "", "/" + key + @"\s*<<").Index;
            if (!Regex.IsMatch(dict ?? "", "/" + key + @"\s*<<")) return "";
            int start = dict.IndexOf("<<", i, StringComparison.Ordinal);
            int level = 0;
            for (int k = start; k < dict.Length - 1; k++)
            {
                if (dict[k] == '<' && dict[k + 1] == '<') { level++; k++; }
                else if (dict[k] == '>' && dict[k + 1] == '>') { level--; k++; if (level == 0) return dict.Substring(start, k - start + 1); }
            }
            return dict.Substring(start);
        }

        private static string PageText(Dictionary<int, PdfObj> objs, PdfObj page)
        {
            // resources may sit on a parent Pages node
            string res = Resolve(objs, page.Dict, "Resources");
            var node = page;
            for (int d = 0; res.Length == 0 && d < 20; d++)
            {
                var parent = Ref(node.Dict, "Parent");
                if (!parent.HasValue || !objs.TryGetValue(parent.Value, out node)) break;
                res = Resolve(objs, node.Dict, "Resources");
            }
            var fonts = new Dictionary<string, Font>();
            var fd = Resolve(objs, res, "Font");
            foreach (Match fm in Regex.Matches(fd, @"/([^\s/<>\[\]()]+)\s+(\d+)\s+\d+\s+R"))
            {
                if (!objs.TryGetValue(int.Parse(fm.Groups[2].Value, CultureInfo.InvariantCulture), out var fo)) continue;
                var f = new Font { Bytes = Regex.IsMatch(fo.Dict, @"/Subtype\s*/Type0") ? 2 : 1 };
                var tu = Ref(fo.Dict, "ToUnicode");
                if (tu.HasValue && objs.TryGetValue(tu.Value, out var cm) && cm.Stream != null) CMap(Latin1.GetString(cm.Stream), f);
                fonts[fm.Groups[1].Value] = f;
            }
            var content = new StringBuilder();
            var cr = Regex.Match(page.Dict, @"/Contents\s*(\[[^\]]*\]|\d+\s+\d+\s+R)");
            if (cr.Success)
                foreach (Match rm in Regex.Matches(cr.Groups[1].Value, @"(\d+)\s+\d+\s+R"))
                    if (objs.TryGetValue(int.Parse(rm.Groups[1].Value, CultureInfo.InvariantCulture), out var co) && co.Stream != null) content.Append(Latin1.GetString(co.Stream)).Append('\n');
            return Run(content.ToString(), fonts);
        }

        private static void CMap(string text, Font f)
        {
            foreach (Match b in Regex.Matches(text, @"beginbfchar(.*?)endbfchar", RegexOptions.Singleline))
                foreach (Match m in Regex.Matches(b.Groups[1].Value, @"<([0-9A-Fa-f]+)>\s*<([0-9A-Fa-f]+)>"))
                {
                    if (m.Groups[1].Value.Length >= 4) f.Bytes = 2;
                    f.Map[Convert.ToInt32(m.Groups[1].Value, 16)] = Utf16(m.Groups[2].Value);
                }
            foreach (Match b in Regex.Matches(text, @"beginbfrange(.*?)endbfrange", RegexOptions.Singleline))
                foreach (Match m in Regex.Matches(b.Groups[1].Value, @"<([0-9A-Fa-f]+)>\s*<([0-9A-Fa-f]+)>\s*(<[0-9A-Fa-f]+>|\[[^\]]*\])"))
                {
                    int lo = Convert.ToInt32(m.Groups[1].Value, 16), hi = Convert.ToInt32(m.Groups[2].Value, 16);
                    if (m.Groups[1].Value.Length >= 4) f.Bytes = 2;
                    if (hi - lo > 65535 || hi < lo) continue;
                    if (m.Groups[3].Value.StartsWith("["))
                    {
                        var items = Regex.Matches(m.Groups[3].Value, @"<([0-9A-Fa-f]+)>").Cast<Match>().ToList();
                        for (int i = 0; i < items.Count && lo + i <= hi; i++) f.Map[lo + i] = Utf16(items[i].Groups[1].Value);
                    }
                    else
                    {
                        var hex = m.Groups[3].Value.Trim('<', '>');
                        int baseCode = Convert.ToInt32(hex.Substring(Math.Max(0, hex.Length - 4)), 16);
                        string prefix = Utf16(hex.Substring(0, Math.Max(0, hex.Length - 4)));
                        for (int c = lo; c <= hi; c++) f.Map[c] = prefix + char.ConvertFromUtf32(Math.Min(0x10FFFF, baseCode + (c - lo)));
                    }
                }
        }

        private static string Utf16(string hex)
        {
            var sb = new StringBuilder();
            for (int i = 0; i + 3 < hex.Length + 0 && i + 4 <= hex.Length; i += 4) sb.Append((char)Convert.ToInt32(hex.Substring(i, 4), 16));
            if (hex.Length == 2) sb.Append((char)Convert.ToInt32(hex, 16));
            return sb.ToString();
        }

        /// <summary>Runs a content stream: the text of Tj / TJ / ' / " with line breaks where the text moves down.</summary>
        private static string Run(string cs, Dictionary<string, Font> fonts)
        {
            var sb = new StringBuilder();
            var stack = new List<object>();
            Font font = null;
            double lastY = double.NaN, lineY = double.NaN;
            int i = 0;
            void Text(byte[] bytes)
            {
                if (font != null && font.Map.Count > 0)
                {
                    for (int k = 0; k + font.Bytes <= bytes.Length; k += font.Bytes)
                    {
                        int code = font.Bytes == 2 ? (bytes[k] << 8) | bytes[k + 1] : bytes[k];
                        if (font.Map.TryGetValue(code, out var u)) sb.Append(u);
                        else if (font.Bytes == 1) sb.Append((char)code);
                    }
                }
                else if (font != null && font.Bytes == 2) { } // a CID font without its map: unreadable
                else sb.Append(WinAnsi.GetString(bytes));
            }
            void NewLine() { if (sb.Length > 0 && sb[sb.Length - 1] != '\n') sb.Append('\n'); }
            while (i < cs.Length)
            {
                char c = cs[i];
                if (char.IsWhiteSpace(c)) { i++; continue; }
                if (c == '%') { while (i < cs.Length && cs[i] != '\n' && cs[i] != '\r') i++; continue; }
                if (c == '(') { stack.Add(LiteralString(cs, ref i)); continue; }
                if (c == '<' && i + 1 < cs.Length && cs[i + 1] == '<') { int e = cs.IndexOf(">>", i, StringComparison.Ordinal); i = e < 0 ? cs.Length : e + 2; continue; }
                if (c == '<') { int e = cs.IndexOf('>', i); var hex = Regex.Replace(cs.Substring(i + 1, (e < 0 ? cs.Length : e) - i - 1), @"\s", ""); if (hex.Length % 2 == 1) hex += "0"; var b = new byte[hex.Length / 2]; for (int k = 0; k < b.Length; k++) b[k] = byte.Parse(hex.Substring(2 * k, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture); stack.Add(b); i = e < 0 ? cs.Length : e + 1; continue; }
                if (c == '[') { stack.Add("["); i++; continue; }
                if (c == ']')
                {
                    var arr = new List<object>();
                    int k = stack.Count - 1;
                    while (k >= 0 && !(stack[k] is string s0 && s0 == "[")) k--;
                    if (k >= 0) { arr = stack.Skip(k + 1).ToList(); stack.RemoveRange(k, stack.Count - k); }
                    stack.Add(arr);
                    i++;
                    continue;
                }
                if (c == '/') { int s1 = ++i; while (i < cs.Length && !char.IsWhiteSpace(cs[i]) && "/[]()<>{}".IndexOf(cs[i]) < 0) i++; stack.Add("/" + cs.Substring(s1, i - s1)); continue; }
                int st = i;
                while (i < cs.Length && !char.IsWhiteSpace(cs[i]) && "/[]()<>{}%".IndexOf(cs[i]) < 0) i++;
                if (i == st) { i++; continue; }
                var tok = cs.Substring(st, i - st);
                if (double.TryParse(tok, NumberStyles.Float, CultureInfo.InvariantCulture, out var num)) { stack.Add(num); continue; }
                switch (tok)
                {
                    case "BT": break;
                    case "ET": break;
                    case "Tf":
                        if (stack.Count >= 2 && stack[stack.Count - 2] is string fname && fname.StartsWith("/")) fonts.TryGetValue(fname.Substring(1), out font);
                        break;
                    case "Td": case "TD":
                        if (stack.Count >= 2 && stack[stack.Count - 1] is double ty && stack[stack.Count - 2] is double tx)
                        {
                            if (Math.Abs(ty) > 0.01) NewLine();
                            else if (tx > 1 && sb.Length > 0 && sb[sb.Length - 1] != ' ' && sb[sb.Length - 1] != '\n') sb.Append(' ');
                        }
                        break;
                    case "Tm":
                        if (stack.Count >= 6 && stack[stack.Count - 1] is double y)
                        {
                            if (!double.IsNaN(lastY) && Math.Abs(y - lastY) > 0.5) NewLine();
                            else if (sb.Length > 0 && sb[sb.Length - 1] != ' ' && sb[sb.Length - 1] != '\n') sb.Append(' ');
                            lastY = y;
                        }
                        break;
                    case "T*": NewLine(); break;
                    case "Tj": if (stack.Count > 0 && stack[stack.Count - 1] is byte[] tj) Text(tj); break;
                    case "'": case "\"": NewLine(); if (stack.Count > 0 && stack[stack.Count - 1] is byte[] tq) Text(tq); break;
                    case "TJ":
                        if (stack.Count > 0 && stack[stack.Count - 1] is List<object> items)
                            foreach (var it in items)
                            {
                                if (it is byte[] bs) Text(bs);
                                else if (it is double kern && kern < -200 && sb.Length > 0 && sb[sb.Length - 1] != ' ') sb.Append(' ');
                            }
                        break;
                }
                stack.Clear();
                _ = lineY;
            }
            return sb.ToString();
        }

        private static byte[] LiteralString(string cs, ref int i)
        {
            var o = new List<byte>();
            int depth = 0;
            i++; // (
            while (i < cs.Length)
            {
                char c = cs[i++];
                if (c == '\\' && i < cs.Length)
                {
                    char n = cs[i++];
                    switch (n)
                    {
                        case 'n': o.Add(10); break;
                        case 'r': o.Add(13); break;
                        case 't': o.Add(9); break;
                        case 'b': o.Add(8); break;
                        case 'f': o.Add(12); break;
                        case '\r': if (i < cs.Length && cs[i] == '\n') i++; break;
                        case '\n': break;
                        default:
                            if (n >= '0' && n <= '7')
                            {
                                int v = n - '0';
                                for (int k = 0; k < 2 && i < cs.Length && cs[i] >= '0' && cs[i] <= '7'; k++) v = v * 8 + (cs[i++] - '0');
                                o.Add((byte)v);
                            }
                            else o.Add((byte)n);
                            break;
                    }
                    continue;
                }
                if (c == '(') depth++;
                else if (c == ')') { if (depth == 0) break; depth--; }
                o.Add((byte)c);
            }
            return o.ToArray();
        }

        // ------------------------------------------------------------ Test & sửa I1: unpacking limit

        /// <summary>Bytes one part of a document may unpack to (a 30 MB file can hold gigabytes of packed text: AutoCAD would run out of memory).</summary>
        private static long UnpackLimit => TestUnpackLimit ?? (long)I1Numbers.MaxUnpackedMb * 1024 * 1024;
        /// <summary>Tests only (a small limit instead of building 200 MB): never set by the plugin.</summary>
        internal static long? TestUnpackLimit;
        /// <summary>Sửa KTI-07: bytes unpacked so far for the document being read (all its parts together; one read at a time per thread).</summary>
        [ThreadStatic] private static long _unpacked;

        private static ToolException TooBig() =>
            ToolException.Invalid($"{CompanyNumbers.Tool}: the document unpacks to more than {I1Numbers.MaxUnpackedMb} MB (damaged, or not a normal document). Ask the user for the pages with the numbers (a smaller file, or a PDF of those pages).");

        private static Stream Capped(Stream s) => new CappedStream(s, UnpackLimit);

        private sealed class CappedStream : Stream
        {
            private readonly Stream _s;
            private readonly long _cap;
            private long _read;
            public CappedStream(Stream s, long cap) { _s = s; _cap = cap; }
            public override int Read(byte[] buffer, int offset, int count)
            {
                int n = _s.Read(buffer, offset, count);
                _read += n;
                _unpacked += n; // sửa KTI-07: every part of the document together
                if (_read > _cap || _unpacked > _cap) throw TooBig();
                return n;
            }
            public override bool CanRead => true;
            public override bool CanSeek => false;
            public override bool CanWrite => false;
            public override long Length => throw new NotSupportedException();
            public override long Position { get => _read; set => throw new NotSupportedException(); }
            public override void Flush() { }
            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();
            public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
            protected override void Dispose(bool disposing) { if (disposing) _s.Dispose(); base.Dispose(disposing); }
        }
    }
}

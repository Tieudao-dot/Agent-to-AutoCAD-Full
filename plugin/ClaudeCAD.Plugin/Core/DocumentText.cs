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
            r.File = Path.GetFileName(path ?? "");
            return r;
        }

        // ------------------------------------------------------------ text

        public static Result Plain(string text)
        {
            var r = new Result { Kind = "txt" };
            var lines = (text ?? "").Replace("\r\n", "\n").Split('\n');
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
                void Flush()
                {
                    var t = sb.ToString().Trim();
                    if (t.Length > 0) r.Pages.Add(new Page { Number = page, Label = $"tr. {page}", Text = t });
                    sb.Clear();
                }
                using (var s = Capped(e.Open()))
                using (var x = XmlReader.Create(s, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
                {
                    while (x.Read())
                    {
                        if (x.NodeType == XmlNodeType.Element)
                        {
                            switch (x.LocalName)
                            {
                                case "t": sb.Append(x.ReadElementContentAsString()); break;
                                case "tab": sb.Append('\t'); break;
                                case "br":
                                    if (x.GetAttribute("type", x.NamespaceURI) == "page" || x.GetAttribute("w:type") == "page") { Flush(); page++; }
                                    else sb.Append('\n');
                                    break;
                                case "lastRenderedPageBreak": Flush(); page++; break;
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

        public static Result Xlsx(byte[] data)
        {
            var r = new Result { Kind = "xlsx" };
            using (var zip = new ZipArchive(new MemoryStream(data), ZipArchiveMode.Read))
            {
                var shared = new List<string>();
                var ss = zip.GetEntry("xl/sharedStrings.xml");
                if (ss != null)
                {
                    var doc = Load(ss);
                    foreach (XmlNode si in doc.GetElementsByTagName("si"))
                        shared.Add(string.Concat(((XmlElement)si).GetElementsByTagName("t").Cast<XmlNode>().Select(t => t.InnerText)));
                }
                var sheets = new List<(string name, string path)>();
                var wb = zip.GetEntry("xl/workbook.xml");
                var rels = zip.GetEntry("xl/_rels/workbook.xml.rels");
                if (wb != null && rels != null)
                {
                    var relMap = new Dictionary<string, string>();
                    foreach (XmlElement rel in Load(rels).GetElementsByTagName("Relationship")) relMap[rel.GetAttribute("Id")] = rel.GetAttribute("Target");
                    foreach (XmlElement sh in Load(wb).GetElementsByTagName("sheet"))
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
                    var e = zip.GetEntry(path);
                    if (e == null) continue;
                    n++;
                    var sb = new StringBuilder();
                    foreach (XmlElement row in Load(e).GetElementsByTagName("row"))
                    {
                        var cells = new List<string>();
                        foreach (XmlElement c in row.GetElementsByTagName("c"))
                        {
                            string t = c.GetAttribute("t"), v = c.GetElementsByTagName("v").Cast<XmlNode>().FirstOrDefault()?.InnerText ?? "";
                            if (t == "s" && int.TryParse(v, out var i) && i >= 0 && i < shared.Count) v = shared[i];
                            else if (t == "inlineStr") v = string.Concat(c.GetElementsByTagName("t").Cast<XmlNode>().Select(x => x.InnerText));
                            if (v.Trim().Length > 0) cells.Add(v.Trim());
                        }
                        if (cells.Count > 0) sb.Append($"[{row.GetAttribute("r")}] ").Append(string.Join(" | ", cells)).Append('\n');
                    }
                    r.Pages.Add(new Page { Number = n, Label = $"sheet {name}", Text = sb.ToString().TrimEnd() });
                }
                r.PageCount = n;
            }
            return r;
        }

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
            var raw = Latin1.GetString(data);
            if (Regex.IsMatch(raw, @"/Encrypt\s+\d+\s+\d+\s+R|/Encrypt\s*<<"))
                throw ToolException.Invalid($"{CompanyNumbers.Tool}: the PDF is protected (encrypted): ask the user for a copy without a password, or to export it again.");
            var objs = Objects(data, raw);
            var catalog = objs.Values.FirstOrDefault(o => Regex.IsMatch(o.Dict, @"/Type\s*/Catalog\b"));
            var pages = new List<PdfObj>();
            if (catalog != null && Ref(catalog.Dict, "Pages") is int root && objs.TryGetValue(root, out var rootObj)) Kids(objs, rootObj, pages, 0);
            if (pages.Count == 0) pages = objs.Values.Where(o => Regex.IsMatch(o.Dict, @"/Type\s*/Page\b(?!s)")).ToList();
            r.PageCount = pages.Count;
            for (int i = 0; i < pages.Count; i++)
            {
                string text;
                try { text = PageText(objs, pages[i]); }
                catch (ToolException) { throw; } // Test & sửa I1: unpacks too far
                catch (Exception) { text = ""; }
                text = Regex.Replace(text, @"[ \t]+\n", "\n").Trim();
                if (text.Count(char.IsLetterOrDigit) < I1Numbers.ScanPageChars) { r.ScanPages.Add(i + 1); continue; }
                r.Pages.Add(new Page { Number = i + 1, Label = $"tr. {i + 1}", Text = text });
            }
            return r;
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
            foreach (Match m in Regex.Matches(raw, @"(\d+)\s+(\d+)\s+obj\b"))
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
                    var lm = Regex.Match(o.Dict, @"/Length\s+(\d+)(?!\s+\d+\s+R)");
                    if (lm.Success) len = int.Parse(lm.Groups[1].Value, CultureInfo.InvariantCulture);
                    int es = raw.IndexOf("endstream", ds, StringComparison.Ordinal);
                    if (len < 0 || ds + len > raw.Length || ds + len > es + 2) len = Math.Max(0, es - ds);
                    var bytes = new byte[len];
                    Array.Copy(data, ds, bytes, 0, len);
                    o.Stream = Decode(o.Dict, bytes);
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
                            if (o.Length > UnpackLimit) throw TooBig(); // Test & sửa I1: a "zip bomb" stream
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
                if (_read > _cap) throw TooBig();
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

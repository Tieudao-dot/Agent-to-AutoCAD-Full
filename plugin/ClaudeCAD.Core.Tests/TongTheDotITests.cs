using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>Test tổng thể đợt I (docs/ban-giao/test-tong-the-dot-i.md): the numbers waiting for the owner are the code's.</summary>
    public class TongTheDotITests
    {
        private static string Src(params string[] parts) =>
            File.ReadAllText(Path.GetFullPath(Path.Combine(new[] { AppContext.BaseDirectory, "..", "..", "..", "..", ".." }.Concat(parts).ToArray())));

        [Fact]
        public void Dot_i_cho_duyet_matches_the_code()
        {
            var doc = Src("docs", "dot-i-cho-duyet.md");
            // every catalog item has its row, with the default, the range and the hard limits the plugin uses
            Assert.Equal(98, NumberCatalog.Items.Count); // KTJ-12: + arch.storey_height
            foreach (var i in NumberCatalog.Items)
            {
                var row = doc.Split('\n').FirstOrDefault(l => l.Contains("| `" + i.Code + "` |"));
                Assert.True(row != null, i.Code + " has its row");
                var cells = row.Split('|').Select(c => c.Trim()).ToArray();
                Assert.Equal(CompanyNumbers.Show(i.Default, i.Unit), cells[4]);
                Assert.Equal($"{CompanyNumbers.Show(i.Min, i.Unit)} – {CompanyNumbers.Show(i.Max, i.Unit)}", cells[5]);
                Assert.StartsWith($"{CompanyNumbers.Show(i.HardMin, i.Unit)} – {CompanyNumbers.Show(i.HardMax, i.Unit)}", cells[6]);
            }
            Assert.Equal(NumberCatalog.Items.Count, Regex.Matches(doc, @"\| `[a-z]+\.[a-z0-9_]+` \|").Count);
            // the ordinary numbers
            Assert.Contains("| 60 000 ký tự | `I1Numbers.MaxDocumentChars`", doc); Assert.Equal(60000, I1Numbers.MaxDocumentChars);
            Assert.Contains("| 60 trang | `I1Numbers.MaxPages`", doc); Assert.Equal(60, I1Numbers.MaxPages);
            Assert.Contains("| 30 MB | `I1Numbers.MaxDocumentMb`", doc); Assert.Equal(30, I1Numbers.MaxDocumentMb);
            Assert.Contains("| 200 MB | `I1Numbers.MaxUnpackedMb`", doc); Assert.Equal(200, I1Numbers.MaxUnpackedMb);
            Assert.Contains("| 10 ký tự | `I1Numbers.ScanPageChars`", doc); Assert.Equal(10, I1Numbers.ScanPageChars);
            Assert.Contains("| 5 trang | `I1Numbers.MaxScanPages`", doc); Assert.Equal(5, I1Numbers.MaxScanPages);
            Assert.Contains("| 200 dòng | `I1Numbers.MaxProposals`", doc); Assert.Equal(200, I1Numbers.MaxProposals);
            Assert.Contains("| 2 (½ – 2×) | `I1Numbers.HardLimitFactor`", doc); Assert.Equal(2, I1Numbers.HardLimitFactor);
            Assert.Contains("| 20 giây | `I1Numbers.PdfScanSeconds`", doc); Assert.Equal(20, I1Numbers.PdfScanSeconds);
            Assert.Contains("| 20 tin | `CompanyNumbers.KeptUserMessages`", doc); Assert.Equal(20, CompanyNumbers.KeptUserMessages);
            Assert.Contains("| 40 dòng | `ParamPlan.MaxRows`", doc); Assert.Equal(40, ParamPlan.MaxRows);
            // I4: the name of the standard made on the plan card
            Assert.Contains("| \"Số riêng dd-MM-yyyy\" / \"My numbers dd-MM-yyyy\" | `ParamPlan.OwnStandardName`", doc);
            Assert.Equal("Số riêng 02-12-2026", ParamPlan.OwnStandardName(new DateTime(2026, 12, 2), false));
            Assert.Equal("My numbers 02-12-2026", ParamPlan.OwnStandardName(new DateTime(2026, 12, 2), true));
            Assert.Equal(120.0, NumberCatalog.Get("arch.slab_thickness").Default); // điểm 6
            Assert.Contains("| 20 bộ | `H4Numbers.MaxStandards`", doc); Assert.Equal(20, H4Numbers.MaxStandards);
            // KTI-32: the cut lengths the customer meets, and whole-number limits for counts
            Assert.Contains("| 160 / 80 / 60 ký tự | `ParamPlan.Describe`", doc);
            var plan = Src("plugin", "ClaudeCAD.Plugin", "Core", "ParamPlan.cs");
            Assert.Contains("Clean(s.Quote, 160)", plan); Assert.Contains("FileName(s.File), 80)", plan); Assert.Contains("Clean(s.Standard, 60)", plan);
            Assert.Contains("| 4 ký tự | `I1Numbers.MinQuoteChars`", doc); Assert.Equal(4, I1Numbers.MinQuoteChars);
            Assert.Contains("| 30 000 ký tự | `I1Numbers.PagePartChars`", doc); Assert.Equal(30000, I1Numbers.PagePartChars);
            Assert.Contains("| 8 tài liệu | `I1Numbers.KeptDocuments`", doc); Assert.Equal(8, I1Numbers.KeptDocuments);
            Assert.Contains("| 2 048 KB | `I1Numbers.MaxImportKb`", doc); Assert.Equal(2048, I1Numbers.MaxImportKb);
            foreach (var i in NumberCatalog.Items.Where(i => i.Unit == "count"))
                Assert.True(i.HardMin == Math.Floor(i.HardMin) && i.HardMax == Math.Floor(i.HardMax), i.Code + " limits are whole numbers");
            var risers = NumberCatalog.Get("arch.stair_max_risers");
            Assert.Equal((8.0, 40.0), (risers.HardMin, risers.HardMax));
            var trace = NumberCatalog.Get("arch.trace_wall_thickness");
            Assert.Equal((200.0, 100.0, 400.0), (trace.Default, trace.Min, trace.Max));
        }
    }
}

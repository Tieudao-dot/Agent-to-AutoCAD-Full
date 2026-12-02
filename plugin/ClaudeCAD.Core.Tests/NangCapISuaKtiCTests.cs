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
    }
}

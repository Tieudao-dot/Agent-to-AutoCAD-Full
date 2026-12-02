using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>Nâng cấp đợt I3 (docs/ban-giao/nang-cap-i3.md): the 3D architecture numbers in the company standard; the parameter plan.</summary>
    [Collection("H6Numbers")] // the numbers in use are shared: never in parallel with the other tests that change them
    public class NangCapI3Tests
    {
        private static string Src(params string[] parts) =>
            File.ReadAllText(Path.GetFullPath(Path.Combine(new[] { AppContext.BaseDirectory, "..", "..", "..", "..", ".." }.Concat(parts).ToArray())));

        private static CompanyStandard With(params (string code, double v)[] numbers)
        {
            var s = new CompanyStandard { Name = "ABC 2026" };
            foreach (var (c, v) in numbers) s.Numbers[c] = new NumberValue { Value = v, File = "QuyDinh.pdf", Page = "trang 3", Quote = "Chiều cao bậc thang " + v + " mm" };
            return s;
        }

        // ------------------------------------------------------------ A. the 41 arch.* numbers in the company standard

        [Fact]
        public void Every_arch_number_is_a_catalog_item_of_the_3d_architecture_group_with_the_same_default()
        {
            var arch = NumberCatalog.Items.Where(i => i.Group == NumberCatalog.Arch).ToList();
            Assert.Equal(ArchNumbers.Items.Count, arch.Count);
            Assert.Equal(41, arch.Count);
            foreach (var a in ArchNumbers.Items)
            {
                var i = NumberCatalog.Get(a.Code);
                Assert.Equal(a.Default, i.Default);
                Assert.Equal(a.Min, i.Min);
                Assert.Equal(a.Max, i.Max);
                Assert.NotEmpty(i.Tools);
                Assert.False(string.IsNullOrWhiteSpace(i.NameEn), a.Code);
                Assert.True(i.WithinHardLimits(i.Min) && i.WithinHardLimits(i.Max), a.Code);
            }
            Assert.Equal(("Kiến trúc 3D", "3D architecture"), NumberCatalog.GroupNames[NumberCatalog.Arch]);
            Assert.Equal("deg", NumberCatalog.Get("arch.roof_slope").Unit);
            Assert.Equal("count", NumberCatalog.Get("arch.stair_max_risers").Unit);
            Assert.True(NumberCatalog.Get("arch.stair_max_risers").Integer);
            // the tools' own hard limits: a saved riser beyond build_stair's 250 would make the stair refuse
            Assert.Equal(StairLogic.MaxRiser, NumberCatalog.Get("arch.stair_riser").HardMax);
            Assert.Equal(RoofLogic.MaxSlopeDeg, NumberCatalog.Get("arch.roof_slope").HardMax);
        }

        [Fact]
        public void No_standard_chosen_the_tools_get_the_same_numbers_as_before()
        {
            using (CompanyNumbers.Use(null))
            {
                Assert.Equal(3300, FloorPlanLogic.DefaultWallHeight);
                Assert.Equal(160, StairLogic.DefaultRiser);
                Assert.Equal(120, RoofLogic.DefaultSlopedThickness);
                Assert.Equal(1100, RailingLogic.DefaultHeight);
                Assert.Equal(220, Solid3Logic.DefaultBeamWidth);
                Assert.Equal(900, LibraryBlocks.Find("cua_di").Width);
                Assert.Equal(220, LibraryBlocks.Find("cua_so").Depth);
                Assert.Equal(200, G5Numbers.DefaultWallMm);
                Assert.Equal(18, StairLogic.MaxRisersPerFlightHint);
                Assert.Equal(new PlanOptions().MinThickness, 50);
                Assert.Equal("plugin_default", CompanyNumbers.Source("arch.stair_riser").Kind);
            }
        }

        [Fact]
        public void A_chosen_standard_sets_the_3d_architecture_numbers_and_tells_where_they_come_from()
        {
            var s = With(("arch.stair_riser", 170), ("arch.wall_height", 3600), ("arch.door_width", 1000), ("arch.roof_slope", 35),
                ("arch.trace_wall_thickness", 220), ("arch.stair_max_risers", 16), ("arch.opening_wall_depth", 200));
            using (CompanyNumbers.Use(s))
            {
                Assert.Equal(170, StairLogic.DefaultRiser);
                Assert.Equal(170, new StairLogic.Options().Riser);
                Assert.Equal(3600, FloorPlanLogic.DefaultWallHeight);
                Assert.Equal(1000, LibraryBlocks.Find("cua_di").Width);
                Assert.Equal(200, LibraryBlocks.Find("cua_so").Depth);
                Assert.Equal(35, RoofLogic.DefaultSlopeDeg);
                Assert.Equal(220, G5Numbers.DefaultWallMm);
                Assert.Equal(16, StairLogic.MaxRisersPerFlightHint);
                // what the standard does not set stays the plugin's
                Assert.Equal(280, StairLogic.DefaultTread);
                var src = CompanyNumbers.Source("arch.stair_riser");
                Assert.Equal("company_standard", src.Kind);
                Assert.Equal("ABC 2026", src.Standard);
                Assert.Equal("QuyDinh.pdf", src.File);
                Assert.Equal("trang 3", src.Page);
                var note = CompanyNumbers.UsedNote(NumberCatalog.Arch);
                Assert.Contains("ABC 2026", note);
                Assert.Contains("Chiều cao bậc 170 mm", note);
                Assert.Contains("Độ dốc mái 35°", note);
            }
            // a riser beyond build_stair's own limit is never used (the stair would refuse)
            using (CompanyNumbers.Use(With(("arch.stair_riser", 260)))) Assert.Equal(160, StairLogic.DefaultRiser);
            using (CompanyNumbers.Use(null)) Assert.Equal(160, StairLogic.DefaultRiser);
        }

        [Fact]
        public void The_3d_numbers_show_on_3d_machines_the_door_widths_and_the_trace_wall_on_2d_ones()
        {
            var two = NumberCatalog.ForPlan(PlanLogic.Plan2D).Select(i => i.Code).ToList();
            var three = NumberCatalog.ForPlan(PlanLogic.Plan3D).Select(i => i.Code).ToList();
            Assert.Contains("arch.door_width", two);
            Assert.Contains("arch.trace_wall_thickness", two);
            Assert.DoesNotContain("arch.stair_riser", two);
            Assert.Contains("arch.stair_riser", three);
            Assert.Contains("arch.beam_width", three);
            Assert.Equal(NumberCatalog.Items.Count, NumberCatalog.ForPlan(PlanLogic.PlanFull).Count);
        }

        [Fact]
        public void Degrees_and_risers_are_read_from_documents_the_wall_thresholds_only_from_the_user()
        {
            Assert.Equal((true, 35.0, (string)null), CompanyNumbers.Convert(NumberCatalog.Get("arch.roof_slope"), 35, "°"));
            Assert.Equal((true, 35.0, (string)null), CompanyNumbers.Convert(NumberCatalog.Get("arch.roof_slope"), 35, "độ"));
            Assert.True(CompanyNumbers.Convert(NumberCatalog.Get("arch.stair_max_risers"), 16, "bậc").ok);
            Assert.False(CompanyNumbers.Convert(NumberCatalog.Get("arch.roof_slope"), 35, "mm").ok);
            Assert.Equal("35°", CompanyNumbers.Show(35, "deg"));
            Assert.Equal(3000, CompanyNumbers.Convert(NumberCatalog.Get("arch.wall_height"), 3, "m").value);
            // a recognition threshold is never read from a document
            var rejected = new List<string>();
            var text = new Dictionary<string, string> { ["QuyDinh.docx"] = "Tường mỏng nhất 80 mm. Chiều cao bậc thang 170 mm." };
            var d = CompanyNumbers.BuildReview("ABC", true, PlanLogic.PlanFull, new[]
            {
                new CompanyNumbers.Proposal { Code = "arch.wall_min_thickness", Value = 80, Unit = "mm", Quote = "Tường mỏng nhất 80 mm", File = "QuyDinh.docx", Page = "1" },
                new CompanyNumbers.Proposal { Code = "arch.stair_riser", Value = 170, Unit = "mm", Quote = "Chiều cao bậc thang 170 mm", File = "QuyDinh.docx", Page = "1" },
            }, text, rejected);
            Assert.Contains(rejected, r => r.StartsWith("arch.wall_min_thickness") && r.Contains("only by the user"));
            Assert.Single(d.Rows);
            Assert.Equal("arch.stair_riser", d.Rows[0].Item.Code);
            Assert.True(NumberCatalog.Get("arch.wall_min_thickness").NoDocument);
            Assert.False(NumberCatalog.Get("arch.stair_riser").NoDocument);
        }

        [Fact]
        public void Each_tool_parameter_that_sets_an_arch_number_is_known()
        {
            Assert.Contains("build_stair:riser", NumberCatalog.Get("arch.stair_riser").Params);
            Assert.Contains("build_3d_from_plan:wall_height", NumberCatalog.Get("arch.wall_height").Params);
            Assert.Contains("build_roof:thickness", NumberCatalog.Get("arch.roof_sloped_thickness").Params);
            Assert.Empty(NumberCatalog.Get("arch.stair_top_ledge").Params); // no parameter: always the standard's / default
            // every parameter names a tool the item lists
            foreach (var i in NumberCatalog.Items)
                foreach (var p in i.Params)
                    Assert.Contains(p.Split(':')[0], i.Tools);
        }
    }
}

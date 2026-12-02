using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>
    /// Nâng cấp đợt I2 (docs/ban-giao/nang-cap-i2.md): the default sizes of the 3D architecture tools gathered in ArchNumbers,
    /// with no change to what the user gets. The literals below are the values at f94e2e2 (before đợt I2), written by hand.
    /// </summary>
    public class NangCapI2Tests
    {
        private static string Src(params string[] parts) =>
            File.ReadAllText(Path.GetFullPath(Path.Combine(new[] { AppContext.BaseDirectory, "..", "..", "..", "..", ".." }.Concat(parts).ToArray())));

        /// <summary>code → (value at f94e2e2, the value the tool reads now through its old name).</summary>
        private static readonly (string code, double before, double now)[] Before =
        {
            ("arch.wall_height", 3300, FloorPlanLogic.DefaultWallHeight),
            ("arch.slab_thickness", 150, FloorPlanLogic.DefaultSlabThickness),
            ("arch.wall_min_thickness", 50, FloorPlanLogic.DefaultMinThickness),
            ("arch.wall_max_thickness", 600, FloorPlanLogic.DefaultMaxThickness),
            ("arch.door_height", 2200, FloorPlanLogic.DefaultDoorHeight),
            ("arch.window_sill", 900, FloorPlanLogic.DefaultSill),
            ("arch.window_height", 1500, FloorPlanLogic.DefaultWindowHeight),
            ("arch.door_width", 900, LibraryBlocks.Find("cua_di").Width),
            ("arch.double_door_width", 1400, LibraryBlocks.Find("cua_di_2_canh").Width),
            ("arch.sliding_door_width", 1800, LibraryBlocks.Find("cua_truot").Width),
            ("arch.window_width", 1200, LibraryBlocks.Find("cua_so").Width),
            ("arch.opening_wall_depth", 220, LibraryBlocks.Find("cua_so").Depth),
            ("arch.stair_riser", 160, StairLogic.DefaultRiser),
            ("arch.stair_tread", 280, StairLogic.DefaultTread),
            ("arch.stair_width", 1000, StairLogic.DefaultWidth),
            ("arch.stair_waist", 120, StairLogic.DefaultWaist),
            ("arch.stair_gap", 100, StairLogic.DefaultGap),
            ("arch.stair_top_ledge", 100, StairLogic.TopLedge),
            ("arch.stair_rail_height", 900, StairLogic.RailHeight),
            ("arch.stair_rail_size", 50, StairLogic.RailSize),
            ("arch.stair_post_size", 50, StairLogic.PostSize),
            ("arch.stair_post_spacing", 1500, StairLogic.MaxPostSpacing),
            ("arch.stair_step_rule_warn_min", 550, ArchNumbers.StairStepRuleWarnMin),
            ("arch.stair_step_rule_warn_max", 700, ArchNumbers.StairStepRuleWarnMax),
            ("arch.stair_step_rule_comfort_min", 600, ArchNumbers.StairStepRuleComfortMin),
            ("arch.stair_step_rule_comfort_max", 650, ArchNumbers.StairStepRuleComfortMax),
            ("arch.stair_max_risers", 18, StairLogic.MaxRisersPerFlightHint),
            ("arch.railing_height", 1100, RailingLogic.DefaultHeight),
            ("arch.railing_post_spacing", 1500, RailingLogic.DefaultPostSpacing),
            ("arch.railing_rail_size", 50, RailingLogic.RailSize),
            ("arch.railing_post_size", 50, RailingLogic.PostSize),
            ("arch.railing_bar_size", 20, RailingLogic.BarSize),
            ("arch.railing_bottom_gap", 100, RailingLogic.BottomGap),
            ("arch.railing_panel_thickness", 20, RailingLogic.PanelThickness),
            ("arch.roof_flat_thickness", 150, RoofLogic.DefaultFlatThickness),
            ("arch.roof_sloped_thickness", 120, RoofLogic.DefaultSlopedThickness),
            ("arch.roof_slope", 30, RoofLogic.DefaultSlopeDeg),
            ("arch.roof_overhang", 600, RoofLogic.DefaultOverhang),
            ("arch.beam_width", 220, Solid3Logic.DefaultBeamWidth),
            ("arch.beam_height", 400, Solid3Logic.DefaultBeamHeight),
        };

        [Fact]
        public void Every_default_the_tools_read_is_the_same_as_before_and_comes_from_the_catalogue()
        {
            foreach (var (code, before, now) in Before)
            {
                Assert.True(before == now, $"{code}: {now}, was {before}");
                var item = ArchNumbers.Find(code);
                Assert.True(item != null, code + " is in the catalogue");
                Assert.Equal(before, item.Default);
            }
            // the catalogue holds exactly these (a new number needs its line above, with its value before)
            Assert.Equal(Before.Select(b => b.code).OrderBy(c => c), ArchNumbers.Items.Select(i => i.Code).OrderBy(c => c));
            // the plan reading options start from the same wall thicknesses
            var o = new PlanOptions();
            Assert.Equal(50, o.MinThickness);
            Assert.Equal(600, o.MaxThickness);
        }

        [Fact]
        public void Each_catalogue_entry_is_complete_and_its_range_holds_the_default()
        {
            Assert.Equal(ArchNumbers.Items.Count, ArchNumbers.Items.Select(i => i.Code).Distinct().Count());
            foreach (var i in ArchNumbers.Items)
            {
                Assert.StartsWith("arch.", i.Code);
                Assert.Matches("^arch\\.[a-z0-9_]+$", i.Code);
                foreach (var t in new[] { i.Group, i.Name, i.Unit, i.Description, i.UsedIn }) Assert.False(string.IsNullOrWhiteSpace(t), i.Code);
                Assert.True(i.Min <= i.Default && i.Default <= i.Max, $"{i.Code}: {i.Min} ≤ {i.Default} ≤ {i.Max}");
            }
            Assert.Null(ArchNumbers.Find("arch.nothing"));
        }

        [Fact]
        public void The_old_names_read_ArchNumbers_so_the_numbers_live_in_one_place()
        {
            string Core(string f) => Src("plugin", "ClaudeCAD.Plugin", "Core", f);
            Assert.Contains("DefaultWallHeight = ArchNumbers.WallHeight", Core("FloorPlan.cs"));
            Assert.Contains("MinThickness = ArchNumbers.WallMinThickness, MaxThickness = ArchNumbers.WallMaxThickness", Core("FloorPlan.cs"));
            Assert.Contains("DefaultRiser = ArchNumbers.StairRiser", Core("StairRoof.cs"));
            Assert.Contains("DefaultFlatThickness = ArchNumbers.RoofFlatThickness", Core("StairRoof.cs"));
            Assert.Contains("blondel < ArchNumbers.StairStepRuleWarnMin || blondel > ArchNumbers.StairStepRuleWarnMax", Core("StairRoof.cs"));
            Assert.Contains("DefaultHeight = ArchNumbers.RailingHeight", Core("Railing.cs"));
            Assert.Contains("DefaultBeamWidth = ArchNumbers.BeamWidth", Core("Solids3.cs"));
            Assert.Contains("Width = ArchNumbers.DoorWidth", Core("Standards2D.cs"));
            // no number of the catalogue is written as a literal default in those classes any more
            var stair = Core("StairRoof.cs");
            Assert.DoesNotMatch(new Regex(@"DefaultRiser = 160|DefaultWaist = 120|DefaultOverhang = 600"), stair);
            Assert.DoesNotMatch(new Regex(@"DefaultHeight = 1100"), Core("Railing.cs"));
        }

        [Fact]
        public void A_stair_still_warns_with_the_same_words()
        {
            // 3300 / 20 risers = 165, tread 200: 2 × 165 + 200 = 530 < 550
            var l = StairLogic.Build(new StairLogic.Options { Type = "straight", Height = 3300, Tread = 200 });
            Assert.Contains(l.Warnings, w => w.Contains("(comfortable stairs: 600–650 mm)"));
            // 3300 straight: 21 risers > 18 in one flight
            var many = StairLogic.Build(new StairLogic.Options { Type = "straight", Height = 3300 });
            Assert.Contains(many.Warnings, w => w.Contains("more than 18 in a row"));
        }

        [Fact]
        public void The_assistant_still_gives_the_same_defaults()
        {
            // the assistant's own tables (agent/src/tools) keep the numbers; this ties them to ArchNumbers
            var plan = Src("agent", "src", "tools", "plan3d.ts");
            Assert.Contains($"DefaultWallHeight: {ArchNumbers.WallHeight},", plan);
            Assert.Contains($"DefaultSill: {ArchNumbers.WindowSill},", plan);
            Assert.Contains($"DefaultHeight: {ArchNumbers.RailingHeight},", plan);
            var s3 = Src("agent", "src", "tools", "solids3.ts");
            Assert.Contains($"DefaultRiser: {ArchNumbers.StairRiser},", s3);
            Assert.Contains($"DefaultOverhang: {ArchNumbers.RoofOverhang},", s3);
            Assert.Contains($"DefaultBeamWidth: {ArchNumbers.BeamWidth},", s3);
        }
    }
}

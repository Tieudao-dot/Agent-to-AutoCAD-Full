using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>Gộp I4 + I5 (docs/ban-giao/test-tong-the-dot-i.md, mục "I4 + I5"): the point the I4 reviewer left, fixed at the merge.</summary>
    [Collection("H6Numbers")] // the plan of the chat and the numbers in use are shared
    public class NangCapIGopI4I5Tests : IDisposable
    {
        public void Dispose() { ParamPlan.ForgetPlan(); ParamPlan.ForgetTexts(); }

        private static Dictionary<string, object> Call(params (string k, object v)[] kv) => kv.ToDictionary(x => x.k, x => x.v);

        private static ParamPlan.CardRow Row(string code, string value) =>
            ParamPlan.Resolve(new ParamPlan.CardRow { Code = code, Name = code, Value = value, Kind = ParamPlan.PluginDefault, Source = "x" }, false);

        private static string Src(params string[] parts) =>
            File.ReadAllText(Path.GetFullPath(Path.Combine(new[] { AppContext.BaseDirectory, "..", "..", "..", "..", ".." }.Concat(parts).ToArray())));

        [Fact]
        public void The_cards_wall_height_wins_when_Claude_gives_only_the_storey_height()
        {
            using (CompanyNumbers.Use(null))
            {
                ParamPlan.OnUserMessage("A", false);
                ParamPlan.NotePlan(new[] { Row("arch.wall_height", "3300 mm") });
                // the user changes it on the card to 3000
                var c = ParamPlan.CheckValue("arch.wall_height", "3000", false);
                ParamPlan.ApplyEdits(new[] { new ParamPlan.CardEdit { Code = "arch.wall_height", Name = "Chiều cao tường", Text = "3000", Number = c.Number, Changed = true } });
                // not approved yet: nothing taken from the card
                Assert.Null(ParamPlan.CardWallHeight(Call(("storey_height", 3600.0))));
                ParamPlan.OnUserMessage("A", true); // "Làm theo kế hoạch"
                Assert.Equal(3000.0, ParamPlan.CardWallHeight(Call(("storey_height", 3600.0))));
                // walls of the card's height, storeys 3600 apart (not walls of 3600 − slab)
                var levels = FloorPlanLogic.Storeys(2, 3600, ParamPlan.CardWallHeight(Call(("storey_height", 3600.0))), 120, 0, false);
                Assert.All(levels, l => Assert.Equal(3000, l.WallHeight));
                Assert.Equal(3600, levels[1].BaseZ - levels[0].BaseZ);
                // the card's wall + slab higher than the storey: refused, nothing built (Claude asks the user)
                Assert.Throws<ToolException>(() => FloorPlanLogic.Storeys(1, 3000, ParamPlan.CardWallHeight(Call(("storey_height", 3000.0))), 120, 0, false));
                // wall_height given: Enforce puts the card's number there (nothing added here); no storey_height: the overlay gives it
                Assert.Null(ParamPlan.CardWallHeight(Call(("storey_height", 3600.0), ("wall_height", 2800.0))));
                Assert.Null(ParamPlan.CardWallHeight(Call(("storeys", 2.0))));
            }
        }

        [Fact]
        public void A_card_without_the_wall_height_changes_nothing()
        {
            using (CompanyNumbers.Use(null))
            {
                ParamPlan.OnUserMessage("A", false);
                ParamPlan.NotePlan(new[] { Row("arch.stair_riser", "170 mm") });
                ParamPlan.OnUserMessage("A", true);
                Assert.Null(ParamPlan.CardWallHeight(Call(("storey_height", 3600.0))));
            }
        }

        [Fact]
        public void Build_3d_from_plan_uses_it_and_says_so()
        {
            var t = Src("plugin", "ClaudeCAD.Plugin", "Drawing", "PlanTo3dTools.cs");
            Assert.Contains("double? cardWall = ParamPlan.CardWallHeight(p.Raw);", t);
            Assert.Contains("p.NumOpt(\"wall_height\") ?? cardWall,", t);
            Assert.Contains("p.Has(\"storey_height\") && !p.Has(\"wall_height\") && cardWall == null", t);
            Assert.Contains("report[\"wall_height_from_plan_card\"]", t);
        }

        [Fact]
        public void KTJ03_the_reported_case_storey_4000_without_wall_height_builds_the_cards_3300_walls()
        {
            using (CompanyNumbers.Use(null))
            {
                ParamPlan.OnUserMessage("A", false);
                // the card the plugin itself shows for a build_3d_from_plan call that gives no number (wall 3300, slab 120…)
                ParamPlan.NotePlan(ParamPlan.GateRows(new[] { ("build_3d_from_plan", (IDictionary<string, object>)Call()) }, PlanLogic.PlanFull, false));
                ParamPlan.OnUserMessage("A", true);
                var call = Call(("storey_height", 4000.0));
                var wall = ParamPlan.CardWallHeight(call);
                Assert.Equal(NumberCatalog.Get("arch.wall_height").Default, wall);
                var levels = FloorPlanLogic.Storeys(1, 4000, wall, 120, 0, false);
                Assert.Equal(wall.Value, levels[0].WallHeight); // not 4000 − 120 = 3880
            }
            // the result tells Claude (plan_numbers_applied), also next to numbers Enforce changed in the same call
            Assert.Contains("report[\"plan_numbers_applied\"] = new List<string> {", Src("plugin", "ClaudeCAD.Plugin", "Drawing", "PlanTo3dTools.cs"));
            Assert.Contains("rd.TryGetValue(\"plan_numbers_applied\", out var own) && own is List<string> ol ? ol.Concat(forced).ToList() : forced", Src("plugin", "ClaudeCAD.Plugin", "Drawing", "ToolDispatcher.cs"));
        }

        [Fact]
        public void KTJ03_no_other_catalog_number_is_reached_through_two_parameters_of_one_tool()
        {
            foreach (var i in NumberCatalog.Items)
            {
                var tools = i.Params.Select(p => p.Split(':')[0]).ToList();
                var twice = tools.GroupBy(t => t).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
                if (i.Code == "arch.wall_height") Assert.Equal(new[] { "build_3d_from_plan" }, twice); // wall_height + storey_height: handled above
                else Assert.True(twice.Count == 0, i.Code + " has two parameters in " + string.Join(", ", twice));
            }
        }
    }
}

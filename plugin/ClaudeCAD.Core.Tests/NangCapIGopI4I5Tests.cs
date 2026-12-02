using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>
    /// Gộp I4 + I5 / sửa KTJ-03 + KTJ-12 (docs/ban-giao/nang-cap-i-sua-ktj-a.md): the floor-to-floor height is its own number
    /// (arch.storey_height); the card shows and enforces the number the call really uses, and never two numbers that cannot build.
    /// </summary>
    [Collection("H6Numbers")] // the plan of the chat, the user's messages and the numbers in use are shared
    public class NangCapIGopI4I5Tests : IDisposable
    {
        public void Dispose() { ParamPlan.ForgetPlan(); ParamPlan.ForgetTexts(); }

        private static Dictionary<string, object> Call(params (string k, object v)[] kv) => kv.ToDictionary(x => x.k, x => x.v);

        private static string Src(params string[] parts) =>
            File.ReadAllText(Path.GetFullPath(Path.Combine(new[] { AppContext.BaseDirectory, "..", "..", "..", "..", ".." }.Concat(parts).ToArray())));

        private static List<ParamPlan.CardRow> Card(Dictionary<string, object> call) =>
            ParamPlan.GateRows(new[] { ("build_3d_from_plan", (IDictionary<string, object>)call) }, PlanLogic.PlanFull, false);

        [Fact]
        public void KTJ12_each_storey_3_3_m_is_the_users_storey_height_and_the_house_builds()
        {
            using (CompanyNumbers.Use(null))
            {
                ParamPlan.ForgetTexts();
                ParamPlan.NoteText("dựng 3D 2 tầng, mỗi tầng cao 3,3 m");
                var call = Call(("storeys", 2.0), ("storey_height", 3300.0));
                Assert.Contains("arch.storey_height", ParamPlan.UsedCodes("build_3d_from_plan", call));
                Assert.DoesNotContain("arch.wall_height", ParamPlan.UsedCodes("build_3d_from_plan", call)); // walls = storey − slab
                Assert.True(ParamPlan.UserGave(NumberCatalog.Get("arch.storey_height"), 3300.0));
                Assert.False(ParamPlan.UserGave(NumberCatalog.Get("arch.wall_height"), 3300.0)); // never the wall height
                var rows = Card(call);
                Assert.DoesNotContain(rows, r => r.Code == "arch.wall_height");
                // approved: nothing forced against the user's number, the storeys build (walls 3300 − 120)
                ParamPlan.OnUserMessage("A", false);
                ParamPlan.NotePlan(rows);
                ParamPlan.OnUserMessage("A", true);
                Assert.Empty(ParamPlan.Enforce("build_3d_from_plan", call, false).forced);
                var levels = FloorPlanLogic.Storeys(2, 3300, null, 120, 0, false);
                Assert.All(levels, l => Assert.Equal(3180, l.WallHeight));
            }
        }

        [Fact]
        public void KTJ12_the_other_ways_of_writing_it_name_the_storey_height()
        {
            var storey = NumberCatalog.Get("arch.storey_height");
            foreach (var said in new[] { "tầng cao 3300", "cao tầng 3,3m", "nhà 3 tầng, mỗi tầng cao 3,3 m", "Tầng cao 3300 mm" })
            {
                ParamPlan.ForgetTexts();
                ParamPlan.NoteText(said);
                Assert.True(ParamPlan.UserGave(storey, 3300.0), said);
            }
            ParamPlan.ForgetTexts();
            ParamPlan.NoteText("tường cao 3300"); // the wall, not the storey
            Assert.False(ParamPlan.UserGave(storey, 3300.0));
            ParamPlan.ForgetTexts();
            ParamPlan.NoteText("nhà 3 tầng"); // a count, not a height
            Assert.False(ParamPlan.UserGave(storey, 3.0));
        }

        [Fact]
        public void KTJ03_the_storey_height_on_the_card_is_the_one_the_tool_runs()
        {
            using (CompanyNumbers.Use(null))
            {
                // Claude chose 4000 itself: the card shows the storey height (not the wall height); the user changes it to 3600
                ParamPlan.ForgetTexts();
                var call = Call(("storey_height", 4000.0));
                var rows = Card(call);
                Assert.Contains(rows, r => r.Code == "arch.storey_height");
                Assert.DoesNotContain(rows, r => r.Code == "arch.wall_height");
                ParamPlan.OnUserMessage("A", false);
                ParamPlan.NotePlan(rows);
                var c = ParamPlan.CheckValue("arch.storey_height", "3600", false);
                ParamPlan.ApplyEdits(new[] { new ParamPlan.CardEdit { Code = "arch.storey_height", Name = "Chiều cao tầng", Text = "3600", Number = c.Number, Changed = true } });
                ParamPlan.OnUserMessage("A", true);
                var (run, forced) = ParamPlan.Enforce("build_3d_from_plan", call, false);
                Assert.Equal(3600.0, Convert.ToDouble(run["storey_height"]));
                Assert.Single(forced); // plan_numbers_applied tells Claude
                Assert.All(FloorPlanLogic.Storeys(1, 3600, null, 120, 0, false), l => Assert.Equal(3480, l.WallHeight));
            }
        }

        [Fact]
        public void KTJ12_only_wall_height_shows_the_wall_and_both_show_both()
        {
            using (CompanyNumbers.Use(null))
            {
                ParamPlan.ForgetTexts();
                var wallOnly = Card(Call(("wall_height", 3000.0)));
                Assert.Contains(wallOnly, r => r.Code == "arch.wall_height");
                Assert.DoesNotContain(wallOnly, r => r.Code == "arch.storey_height");
                var none = Card(Call());
                Assert.Contains(none, r => r.Code == "arch.wall_height"); // the tool's default wall height
                Assert.DoesNotContain(none, r => r.Code == "arch.storey_height");
                var both = Card(Call(("wall_height", 3000.0), ("storey_height", 3300.0)));
                Assert.Contains(both, r => r.Code == "arch.wall_height");
                Assert.Contains(both, r => r.Code == "arch.storey_height");
            }
        }

        [Fact]
        public void KTJ12_numbers_that_cannot_build_together_say_so_instead_of_looping()
        {
            using (CompanyNumbers.Use(null))
            {
                // wall 3300 + slab 120 > storey 3300: the tool refuses; with an approved card the refusal asks for the card again
                Assert.Throws<ToolException>(() => FloorPlanLogic.Storeys(1, 3300, 3300, 120, 0, false));
                ParamPlan.ForgetPlan();
                Assert.Equal("", ParamPlan.ContradictionHint(false));
                ParamPlan.OnUserMessage("A", false);
                ParamPlan.NotePlan(Card(Call(("wall_height", 3300.0), ("storey_height", 3300.0))));
                ParamPlan.OnUserMessage("A", true);
                Assert.Contains("show the card again (propose_plan)", ParamPlan.ContradictionHint(false));
            }
            var t = Src("plugin", "ClaudeCAD.Plugin", "Drawing", "PlanTo3dTools.cs");
            Assert.Contains("catch (ToolException ex) when (ParamPlan.HasApprovedPlan || heights.fromStandard)", t);
            Assert.Contains("throw ToolException.Invalid(ex.Message + ParamPlan.ContradictionHint(false) +", t);
        }

        [Fact]
        public void KTJ12_no_catalog_number_is_reached_through_two_parameters_of_one_tool()
        {
            foreach (var i in NumberCatalog.Items)
            {
                var twice = i.Params.Select(p => p.Split(':')[0]).GroupBy(x => x).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
                Assert.True(twice.Count == 0, i.Code + " has two parameters in " + string.Join(", ", twice));
            }
            var storey = NumberCatalog.Get("arch.storey_height");
            Assert.Equal(new[] { "build_3d_from_plan:storey_height" }, storey.Params);
            Assert.Equal(new[] { "build_3d_from_plan:wall_height" }, NumberCatalog.Get("arch.wall_height").Params);
            // its sensible range: wall + slab
            var wall = NumberCatalog.Get("arch.wall_height"); var slab = NumberCatalog.Get("arch.slab_thickness");
            Assert.Equal((wall.Default + slab.Default, wall.Min + slab.Min, wall.Max + slab.Max), (storey.Default, storey.Min, storey.Max));
        }

        private static bool Gave(string said, string code, double v)
        {
            ParamPlan.ForgetTexts();
            ParamPlan.NoteText(said);
            return ParamPlan.UserGave(NumberCatalog.Get(code), v);
        }

        [Fact]
        public void KTJ13_one_name_of_the_item_is_enough_short_names_included()
        {
            Assert.True(Gave("tường cao 3300", "arch.wall_height", 3300));
            Assert.True(Gave("sàn 150", "arch.slab_thickness", 150));
            Assert.True(Gave("thang rộng 1200", "arch.stair_width", 1200));
            Assert.True(Gave("mỗi tầng cao 3,3 m", "arch.storey_height", 3300));
            // checklist C5: every number of the sentence is the user's, each for its own item
            const string c5 = "Dựng thang cao 3300, bậc 150, rộng bậc 280, vế 1100, bản thang 120";
            Assert.True(Gave(c5, "arch.stair_riser", 150));
            Assert.True(Gave(c5, "arch.stair_tread", 280));
            Assert.True(Gave(c5, "arch.stair_width", 1100));
            Assert.True(Gave(c5, "arch.stair_waist", 120));
            // never for the neighbour item
            Assert.False(Gave(c5, "arch.stair_riser", 280)); // "rộng bậc 280" is the tread
            Assert.False(Gave(c5, "arch.stair_width", 120)); // "bản thang" is the waist
            Assert.False(Gave("tường dày 220", "arch.wall_height", 220));
            Assert.False(Gave("tường cao 3300", "arch.storey_height", 3300));
            Assert.False(Gave("bậc cao 150", "arch.stair_tread", 150));
        }

        [Fact]
        public void KTJ13_a_fraction_is_a_number_and_only_real_paths_are_left_out()
        {
            Assert.Contains("1/100", ParamPlan.StripPaths("tỉ lệ 1/100"));
            Assert.Contains("1/2", ParamPlan.StripPaths("độ dốc 1/2"));
            Assert.DoesNotContain("180", ParamPlan.StripPaths(@"đọc D:\DuAn\QD-180.pdf giúp"));
            Assert.DoesNotContain("180", ParamPlan.StripPaths(@"\\maychu\DuAn\180\a.pdf"));
            Assert.DoesNotContain("180", ParamPlan.StripPaths("QD-180.pdf"));
            Assert.False(Gave(@"đọc D:\DuAn\bac-150.pdf", "arch.stair_riser", 150));
        }

        [Fact]
        public void KTJ13_a_number_not_found_in_the_users_words_is_labelled_as_passed_by_Claude_not_chosen_by_Claude()
        {
            using (CompanyNumbers.Use(null))
            {
                ParamPlan.ForgetTexts();
                ParamPlan.NoteText("dựng cầu thang cho nhà");
                var rows = ParamPlan.GateRows(new[] { ("build_stair", (IDictionary<string, object>)Call(("riser", 170.0))) }, PlanLogic.PlanFull, false);
                var riser = rows.Single(r => r.Code == "arch.stair_riser");
                Assert.Equal("Claude truyền vào lệnh (khách có thể đã nói)", riser.Source);
                Assert.Equal(ParamPlan.Claude, riser.Kind); // still a suggestion to check, highlighted
                var en = ParamPlan.GateRows(new[] { ("build_stair", (IDictionary<string, object>)Call(("riser", 170.0))) }, PlanLogic.PlanFull, true);
                Assert.Equal("passed by Claude in the call (you may have said it)", en.Single(r => r.Code == "arch.stair_riser").Source);
            }
        }

        private static CompanyStandard Std(params (string code, double v)[] numbers)
        {
            var s = new CompanyStandard { Name = "ABC" };
            foreach (var (c, v) in numbers) s.Numbers[c] = new NumberValue { Value = v, File = "QD.pdf", Page = "tr. 1", Quote = "chiều cao tầng " + v };
            return s;
        }

        [Fact]
        public void KTJ19_the_standards_storey_height_spaces_the_storeys_when_the_call_gives_none()
        {
            using (CompanyNumbers.Use(Std(("arch.storey_height", 3600))))
            {
                var h = FloorPlanLogic.HeightsFor(null, null);
                Assert.Equal((3600.0, (double?)null, true), (h.storey.Value, h.wall, h.fromStandard));
                var levels = FloorPlanLogic.Storeys(2, h.storey, h.wall, 120, 0, false);
                Assert.Equal(3600, levels[1].BaseZ - levels[0].BaseZ);
                Assert.All(levels, l => Assert.Equal(3480, l.WallHeight)); // walls = storey − slab
                // the card shows the storey height (the tool uses it), not the wall height
                Assert.Contains("arch.storey_height", ParamPlan.UsedCodes("build_3d_from_plan", Call(("storeys", 2.0))));
                Assert.DoesNotContain("arch.wall_height", ParamPlan.UsedCodes("build_3d_from_plan", Call(("storeys", 2.0))));
                // the call's numbers win over the standard
                Assert.Equal(3300.0, FloorPlanLogic.HeightsFor(3300, null).storey);
                Assert.False(FloorPlanLogic.HeightsFor(3300, null).fromStandard);
            }
        }

        [Fact]
        public void KTJ19_KTJ21_both_heights_in_the_standard_the_storey_height_wins_and_a_different_wall_height_is_reported()
        {
            using (CompanyNumbers.Use(Std(("arch.storey_height", 3600), ("arch.wall_height", 3000))))
            {
                var h = FloorPlanLogic.HeightsFor(null, null);
                Assert.Equal((3600.0, (double?)null, true, (double?)3000.0), (h.storey.Value, h.wall, h.fromStandard, h.standardWall));
                var levels = FloorPlanLogic.Storeys(2, h.storey, h.wall, 120, 0, false);
                Assert.All(levels, l => Assert.Equal(3480, l.WallHeight)); // no 480 mm gap under the slab above
                Assert.Equal(3600, levels[1].BaseZ - levels[0].BaseZ);
                Assert.Equal("bộ chuẩn có chiều cao tường 3000 mm khác tầng − sàn = 3480 mm; đã dựng tường 3480 mm (theo chiều cao tầng)", FloorPlanLogic.StandardWallNote(3600, h.standardWall, 120));
                Assert.DoesNotContain("arch.wall_height", ParamPlan.UsedCodes("build_3d_from_plan", Call())); // the card shows the storey height
            }
            using (CompanyNumbers.Use(Std(("arch.storey_height", 3000), ("arch.wall_height", 3300))))
            {
                var h = FloorPlanLogic.HeightsFor(null, null);
                Assert.All(FloorPlanLogic.Storeys(1, h.storey, h.wall, 120, 0, false), l => Assert.Equal(2880, l.WallHeight)); // no overlap
                Assert.NotNull(FloorPlanLogic.StandardWallNote(3000, h.standardWall, 120));
            }
            using (CompanyNumbers.Use(Std(("arch.storey_height", 3420), ("arch.wall_height", 3300))))
                Assert.Null(FloorPlanLogic.StandardWallNote(3420, FloorPlanLogic.HeightsFor(null, null).standardWall, 120)); // they agree: no note
            var t = Src("plugin", "ClaudeCAD.Plugin", "Drawing", "PlanTo3dTools.cs");
            Assert.Contains("report[\"standard_wall_height_note\"] = wn;", t);
            Assert.Contains("The storey / wall heights come from the company standard in use", t);
        }

        [Fact]
        public void KTJ24_the_wall_height_the_user_changed_on_the_card_wins_over_the_standards_storey_height()
        {
            using (CompanyNumbers.Use(Std(("arch.storey_height", 3600))))
            {
                // Claude's propose_plan has the wall height; the user changes it to 3000 and presses "Làm theo kế hoạch"
                ParamPlan.OnUserMessage("A", false);
                ParamPlan.NotePlan(new[] { ParamPlan.Resolve(new ParamPlan.CardRow { Code = "arch.wall_height", Name = "Chiều cao tường", Value = "3300 mm", Kind = ParamPlan.PluginDefault, Source = "x" }, false) });
                var c = ParamPlan.CheckValue("arch.wall_height", "3000", false);
                ParamPlan.ApplyEdits(new[] { new ParamPlan.CardEdit { Code = "arch.wall_height", Name = "Chiều cao tường", Text = "3000", Number = c.Number, Changed = true } });
                ParamPlan.OnUserMessage("A", true);
                // the call gives neither height: the card's wall height counts as given
                var h = FloorPlanLogic.HeightsFor(null, null);
                Assert.Equal(((double?)null, (double?)3000.0, false, (double?)null), (h.storey, h.wall, h.fromStandard, h.standardWall));
                var levels = FloorPlanLogic.Storeys(2, h.storey, h.wall, 120, 0, false);
                Assert.All(levels, l => Assert.Equal(3000, l.WallHeight)); // the user's number, not 3600 − 120
                Assert.Equal(3120, levels[1].BaseZ - levels[0].BaseZ);
                // no note blaming the standard
                Assert.False(h.fromStandard);
            }
            ParamPlan.ForgetPlan();
            using (CompanyNumbers.Use(Std(("arch.storey_height", 3600))))
            {
                // a card with both: both, the tool refuses numbers that cannot build together (the card hint)
                ParamPlan.OnUserMessage("A", false);
                ParamPlan.NotePlan(new[]
                {
                    ParamPlan.Resolve(new ParamPlan.CardRow { Code = "arch.wall_height", Name = "Chiều cao tường", Value = "3300 mm", Kind = ParamPlan.PluginDefault, Source = "x" }, false),
                    ParamPlan.Resolve(new ParamPlan.CardRow { Code = "arch.storey_height", Name = "Chiều cao tầng", Value = "3420 mm", Kind = ParamPlan.PluginDefault, Source = "x" }, false),
                });
                ParamPlan.OnUserMessage("A", true);
                var h = FloorPlanLogic.HeightsFor(null, null);
                Assert.NotNull(h.storey); Assert.NotNull(h.wall); Assert.False(h.fromStandard);
                // no card: the standard's storey height again
            }
            ParamPlan.ForgetPlan();
            using (CompanyNumbers.Use(Std(("arch.storey_height", 3600))))
                Assert.Equal(3600.0, FloorPlanLogic.HeightsFor(null, null).storey);
        }

        [Fact]
        public void KTJ21_a_call_with_the_wall_height_and_no_storey_height_never_takes_the_standards_storey_height()
        {
            using (CompanyNumbers.Use(Std(("arch.storey_height", 3600))))
            {
                var h = FloorPlanLogic.HeightsFor(null, 3000);
                Assert.Equal(((double?)null, (double?)3000.0, false), (h.storey, h.wall, h.fromStandard));
                var levels = FloorPlanLogic.Storeys(2, h.storey, h.wall, 120, 0, false);
                Assert.Equal(3120, levels[1].BaseZ - levels[0].BaseZ); // wall + slab, as before: no gap
                Assert.All(levels, l => Assert.Equal(3000, l.WallHeight));
                // the card: the wall height the call uses, not the storey height
                Assert.Contains("arch.wall_height", ParamPlan.UsedCodes("build_3d_from_plan", Call(("storeys", 2.0), ("wall_height", 3000.0))));
                Assert.DoesNotContain("arch.storey_height", ParamPlan.UsedCodes("build_3d_from_plan", Call(("storeys", 2.0), ("wall_height", 3000.0))));
            }
        }

        [Fact]
        public void KTJ19_without_the_storey_height_in_the_standard_nothing_changes()
        {
            using (CompanyNumbers.Use(Std(("arch.wall_height", 3000))))
            {
                var h = FloorPlanLogic.HeightsFor(null, null);
                Assert.Null(h.storey); Assert.Null(h.wall); Assert.False(h.fromStandard); // the tool's own defaults: wall 3000 from the standard
                Assert.All(FloorPlanLogic.Storeys(2, h.storey, h.wall, 120, 0, false), l => Assert.Equal(3000, l.WallHeight));
            }
            using (CompanyNumbers.Use(null))
            {
                var h = FloorPlanLogic.HeightsFor(null, null);
                Assert.Null(h.storey); // plugin default: storeys are wall + slab as before
                var levels = FloorPlanLogic.Storeys(2, h.storey, h.wall, 120, 0, false);
                Assert.Equal(3420, levels[1].BaseZ - levels[0].BaseZ);
            }
        }

        // ------------------------------------------------------------ Sửa KTJ-20 (soát lại lượt 2): tên mục trước số

        [Theory]
        // the reviewer's mistakes: each sentence names one item, never its neighbour
        [InlineData("cửa sổ cao 1500", "arch.window_height", 1500, "arch.window_width")]
        [InlineData("cửa sổ cách sàn 900", "arch.window_sill", 900, "arch.slab_thickness arch.window_width arch.window_height")]
        [InlineData("khe giữa hai vế 100", "arch.stair_gap", 100, "arch.stair_width")]
        [InlineData("chiếu nghỉ dày 120", "arch.stair_waist", 120, "arch.stair_max_risers arch.slab_thickness")]
        [InlineData("tường cao 3300", "arch.wall_height", 3300, "arch.opening_wall_depth arch.trace_wall_thickness arch.storey_height")]
        // the ones it missed
        [InlineData("cửa đi rộng 900", "arch.door_width", 900, "arch.door_height")]
        [InlineData("cửa rộng 900", "arch.door_width", 900, "arch.door_height")]
        [InlineData("cửa sổ rộng 1200", "arch.window_width", 1200, "arch.window_height arch.window_sill")]
        [InlineData("bệ cửa 900", "arch.window_sill", 900, "arch.door_height arch.window_height")]
        [InlineData("bậu cửa sổ 900", "arch.window_sill", 900, "arch.window_height")]
        [InlineData("tầng 3600", "arch.storey_height", 3600, "arch.wall_height arch.slab_thickness")]
        [InlineData("tầng 1 cao 3600", "arch.storey_height", 3600, "arch.wall_height")]
        [InlineData("mái dày 120", "arch.roof_flat_thickness", 120, "arch.roof_slope arch.slab_thickness")]
        [InlineData("mái dày 120", "arch.roof_sloped_thickness", 120, "arch.roof_overhang")]
        [InlineData("mái dốc dày 120", "arch.roof_sloped_thickness", 120, "arch.roof_slope")]
        [InlineData("dầm 220x400", "arch.beam_width", 220, "arch.beam_height")]
        [InlineData("dầm 220x400", "arch.beam_height", 400, "arch.beam_width")]
        [InlineData("khe 100", "arch.stair_gap", 100, "arch.stair_width arch.stair_riser")]
        [InlineData("cửa sổ rộng 1200 cao 1500", "arch.window_height", 1500, "arch.window_width")]
        // English, whatever the interface language
        [InlineData("riser 170", "arch.stair_riser", 170, "arch.stair_tread")]
        [InlineData("tread 280", "arch.stair_tread", 280, "arch.stair_riser")]
        [InlineData("wall height 3300", "arch.wall_height", 3300, "arch.storey_height")]
        [InlineData("slab 150", "arch.slab_thickness", 150, "arch.roof_flat_thickness")]
        [InlineData("storey height 3420", "arch.storey_height", 3420, "arch.wall_height")]
        [InlineData("stair width 1200", "arch.stair_width", 1200, "arch.stair_tread arch.stair_gap")]
        [InlineData("window sill 900", "arch.window_sill", 900, "arch.window_height")]
        [InlineData("beam 220x400", "arch.beam_height", 400, "arch.beam_width")]
        public void KTJ20_a_sentence_gives_its_own_item_and_never_the_neighbour(string said, string code, double v, string notCodes)
        {
            Assert.True(Gave(said, code, v), said + " → " + code);
            foreach (var other in notCodes.Split(' '))
                Assert.False(Gave(said, other, v), said + " must not give " + other);
        }

        [Fact]
        public void KTJ20_ambiguous_words_do_not_count_and_the_hint_keywords_are_no_name()
        {
            // "chiếu nghỉ" / "cửa sổ" / "sàn" alone were document-search keywords: not a name of the waist / window width / slab
            Assert.False(Gave("chiếu nghỉ rộng 1200", "arch.stair_waist", 1200));
            Assert.False(Gave("chiếu nghỉ rộng 1200", "arch.stair_max_risers", 1200));
            Assert.False(Gave("cửa sổ 1200", "arch.window_width", 1200));
            Assert.False(Gave("tường 220", "arch.opening_wall_depth", 220));
            // both items named by the same words: neither counts
            Assert.False(Gave("bậu cửa sổ cao 900", "arch.window_height", 900));
            // a count does not cut the words; a size does
            Assert.False(Gave("cửa sổ cao 1500 rộng 1200", "arch.window_width", 1500));
            Assert.True(Gave("cửa sổ cao 1500 rộng 1200", "arch.window_width", 1200)); // the same "cửa sổ"
            Assert.True(Gave("bậc cao 150 rộng 280", "arch.stair_tread", 280));
            Assert.False(Gave("bậc cao 150 rộng 280", "arch.stair_riser", 280));
            Assert.Equal(0, Src("plugin", "ClaudeCAD.Plugin", "Core", "ParamPlanI4.cs").Split('\n').Count(l => l.Contains("item.Hint") && !l.TrimStart().StartsWith("//")));
            ParamPlan.ForgetTexts();
        }

        // ------------------------------------------------------------ Sửa KTJ-22 (soát lại lượt 3): thép / ống / hạ tầng

        [Theory]
        [InlineData("lớp bảo vệ dầm 25", "s.cover_beam", 25, "s.cover_column s.cover_slab arch.beam_width")]
        [InlineData("lớp bảo vệ cột 30", "s.cover_column", 30, "s.cover_beam")]
        [InlineData("lớp bảo vệ sàn 15", "s.cover_slab", 15, "arch.slab_thickness s.slab_bar_spacing")]
        [InlineData("bảo vệ dầm 25", "s.cover_beam", 25, "s.cover_slab")]
        [InlineData("neo 40d", "s.anchor", 40, "s.lap_column s.lap_beam_slab")]
        [InlineData("đai đầu dầm a100", "s.stirrup_end_spacing", 100, "s.stirrup_mid_spacing s.tie_spacing s.first_stirrup")]
        [InlineData("đai đầu dầm Ø6a100", "s.stirrup_end_spacing", 100, "s.stirrup_mid_spacing")]
        [InlineData("đai giữa nhịp 200", "s.stirrup_mid_spacing", 200, "s.stirrup_end_spacing s.tie_spacing")]
        [InlineData("thép sàn a150", "s.slab_bar_spacing", 150, "arch.slab_thickness s.cover_slab")]
        [InlineData("móng 1500x1500", "s.pad_size", 1500, "s.pad_height s.strip_width")]
        [InlineData("móng cao 500", "s.pad_height", 500, "s.pad_size")]
        [InlineData("ống cấp nhánh D25", "m.size_supply_branch", 25, "m.size_supply_main")]
        [InlineData("ống thoát sàn D90", "m.size_drain_floor", 90, "arch.slab_thickness m.size_drain_wc")]
        [InlineData("độ dốc thoát 2%", "m.drain_slope", 2, "arch.roof_slope")]
        [InlineData("bán kính co 1.5D", "m.pipe_bend", 1.5, "m.size_supply_branch")]
        [InlineData("đồng mức 0,5 m", "t.contour_500", 0.5, "t.major_every t.plan_scale")]
        [InlineData("tỉ lệ 1/500", "t.plan_scale", 500, "t.cross_scale t.profile_scale_h t.profile_scale_v")]
        [InlineData("tỉ lệ 1:500", "t.plan_scale", 500, "t.cross_scale")]
        [InlineData("cọc chi tiết 20 m", "t.stake_detail", 20, "t.cross_half_width t.plan_tick")]
        [InlineData("trắc ngang rộng 15 m", "t.cross_half_width", 15, "t.cross_scale t.stake_detail")]
        [InlineData("tỉ lệ trắc ngang 1:200", "t.cross_scale", 200, "t.plan_scale")]
        // English
        [InlineData("beam cover 25", "s.cover_beam", 25, "s.cover_slab")]
        [InlineData("anchorage 40d", "s.anchor", 40, "s.lap_column")]
        [InlineData("drain slope 2%", "m.drain_slope", 2, "arch.roof_slope")]
        [InlineData("contour interval 0.5 m", "t.contour_500", 0.5, "t.plan_scale")]
        [InlineData("scale 1:500", "t.plan_scale", 500, "t.cross_scale")]
        public void KTJ22_structure_mep_and_infrastructure_sentences_give_their_own_item(string said, string code, double v, string notCodes)
        {
            Assert.True(Gave(said, code, v), said + " → " + code);
            foreach (var other in notCodes.Split(' '))
                Assert.False(Gave(said, other, v), said + " must not give " + other);
            ParamPlan.ForgetTexts();
        }

        [Fact]
        public void KTJ22_the_stuck_letter_forms_read_as_sizes()
        {
            Assert.Contains("100 mm", ParamPlan.SizeForms("đai Ø6a100"));
            Assert.DoesNotContain("6", ParamPlan.SizeForms("đai Ø6a100"));
            Assert.Contains("25 mm", ParamPlan.SizeForms("ống D25"));
            Assert.Contains("1500 x 1500", ParamPlan.SizeForms("móng 1500x1500"));
            Assert.Equal("bán kính co 1.5D", ParamPlan.SizeForms("bán kính co 1.5D")); // × the pipe size stays as written
            Assert.True(ParamPlan.WrittenWith("d", "x", 1.5, true));
            Assert.False(Gave("ống cấp nhánh D25", "m.size_supply_branch", 250));
            ParamPlan.ForgetTexts();
        }

        // ------------------------------------------------------------ Sửa KTJ-23 (soát lại lượt 4): số không phải cỡ

        [Theory]
        [InlineData("ống cấp nhánh theo bản vẽ KT-D25", "m.size_supply_branch", 25)]
        [InlineData("ống cấp nhánh mã D25-01", "m.size_supply_branch", 25)]
        [InlineData("ống cấp nhánh mã D25", "m.size_supply_branch", 25)]
        [InlineData("thép sàn ghi chú a150 sai, dùng a200", "s.slab_bar_spacing", 150)]
        [InlineData("thép sàn như tầng a 150", "s.slab_bar_spacing", 150)]
        [InlineData("thép sàn không phải a150", "s.slab_bar_spacing", 150)]
        [InlineData("móng sâu 1500", "s.pad_size", 1500)]
        [InlineData("móng sâu 1500", "s.strip_width", 1500)]
        [InlineData("đai đầu dầm a100 nhầm", "s.stirrup_end_spacing", 100)]
        public void KTJ23_a_code_a_loose_letter_a_denied_number_or_a_depth_is_not_a_size_given(string said, string code, double v)
        {
            Assert.False(Gave(said, code, v), said + " must not give " + code + " " + v);
            ParamPlan.ForgetTexts();
        }

        [Fact]
        public void KTJ23_the_number_said_instead_still_counts()
        {
            Assert.True(Gave("thép sàn a150 sai; thép sàn a200", "s.slab_bar_spacing", 200));
            Assert.True(Gave("thép sàn a200 chứ không phải a150", "s.slab_bar_spacing", 200));
            Assert.False(Gave("thép sàn a200 chứ không phải a150", "s.slab_bar_spacing", 150));
            Assert.True(Gave("ống cấp nhánh D25", "m.size_supply_branch", 25));
            Assert.True(Gave("đai đầu dầm Ø6a100", "s.stirrup_end_spacing", 100));
            ParamPlan.ForgetTexts();
        }
    }
}

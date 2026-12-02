using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>Nâng cấp đợt I4 (docs/ban-giao/nang-cap-i4.md): the editable parameter plan card, saved numbers, the plugin's own card.</summary>
    [Collection("H6Numbers")] // the numbers in use and the plan of the chat are shared: never in parallel with the other tests that change them
    public class NangCapI4Tests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "cc-i4-" + Guid.NewGuid().ToString("N"));

        public void Dispose()
        {
            ParamPlan.ForgetPlan();
            ParamPlan.SetChat("");
            try { Directory.Delete(_root, true); } catch { }
        }

        private static string Src(params string[] parts) =>
            File.ReadAllText(Path.GetFullPath(Path.Combine(new[] { AppContext.BaseDirectory, "..", "..", "..", "..", ".." }.Concat(parts).ToArray())));

        private static Dictionary<string, object> Call(params (string k, object v)[] kv) => kv.ToDictionary(x => x.k, x => x.v);

        private static ParamPlan.CardRow Row(string code, string value, int kind = ParamPlan.PluginDefault) =>
            ParamPlan.Resolve(new ParamPlan.CardRow { Code = code, Name = code, Value = value, Kind = kind, Source = "x" }, false);

        private static ParamPlan.CardEdit Edit(string code, string text, bool save = false)
        {
            var c = ParamPlan.CheckValue(code, text, false);
            return new ParamPlan.CardEdit { Code = code, Name = NumberCatalog.Get(code).NameVi, Text = text, Number = c.Number, Changed = true, SaveForLater = save };
        }

        // ------------------------------------------------------------ A. suggested numbers

        [Fact]
        public void A_numbers_the_user_did_not_give_are_marked_as_suggestions_on_the_card_and_in_numbers_used()
        {
            Assert.True(ParamPlan.Suggested(ParamPlan.PluginDefault));
            Assert.True(ParamPlan.Suggested(ParamPlan.Claude));
            Assert.True(ParamPlan.Suggested(ParamPlan.OpenDrawing));
            Assert.False(ParamPlan.Suggested(ParamPlan.User));
            Assert.False(ParamPlan.Suggested(ParamPlan.CustomerStandard));
            Assert.False(ParamPlan.Suggested(ParamPlan.SampleDrawing));
            Assert.Equal("số đề xuất, cậu sửa được", ParamPlan.SuggestedLabel(false));
            Assert.Equal("suggested, you can change it", ParamPlan.SuggestedLabel(true));
            using (CompanyNumbers.Use(null))
            {
                Assert.All(ParamPlan.UsedList("build_stair", Call()), u => Assert.EndsWith("(số đề xuất, cậu sửa được)", u));
                var std = new CompanyStandard { Name = "ABC" };
                std.Numbers["arch.stair_riser"] = new NumberValue { Value = 170, File = "QD.pdf", Page = "tr. 2", Quote = "bậc 170 mm" };
                using (CompanyNumbers.Use(std))
                    Assert.Contains(ParamPlan.UsedList("build_stair", Call()), u => u.StartsWith("Chiều cao bậc = 170 mm") && !u.Contains("số đề xuất"));
            }
            var ui = Src("plugin", "ClaudeCAD.Plugin", "UI", "ChatControl.cs");
            Assert.Contains("if (suggested) src.Children.Add(Text(ParamPlan.SuggestedLabel(L.IsEnglish), Theme.Accent, bold: true));", ui);
            Assert.Contains("FontWeight = suggested ? FontWeights.Bold : FontWeights.Normal", ui);
        }

        // ------------------------------------------------------------ B. edits on the card

        [Fact]
        public void B_a_value_typed_on_the_card_is_checked_like_the_review_card()
        {
            var ok = ParamPlan.CheckValue("arch.stair_riser", "170", false);
            Assert.Equal(170, ok.Number);
            Assert.False(ok.Blocks);
            Assert.False(ok.OutOfRange);
            Assert.Equal(3600, ParamPlan.CheckValue("arch.wall_height", "3,6 m", false).Number);
            var odd = ParamPlan.CheckValue("arch.stair_riser", "200", false); // usual 150 – 180, the stair takes ≤ 250
            Assert.True(odd.OutOfRange);
            Assert.False(odd.Blocks);
            Assert.Contains("ngoài khoảng hợp lý", odd.Why);
            var beyond = ParamPlan.CheckValue("arch.stair_riser", "260", false);
            Assert.True(beyond.Blocks);
            Assert.Contains("ngoài giới hạn của lệnh", beyond.Why);
            Assert.Contains("beyond what the tool takes", ParamPlan.CheckValue("arch.stair_riser", "260", true).Why);
            Assert.True(ParamPlan.CheckValue("arch.stair_riser", "cao vừa", false).Blocks);
            Assert.True(ParamPlan.CheckValue("arch.stair_riser", "-5", false).Blocks);
            Assert.False(ParamPlan.CheckValue("", "bất kỳ", false).Blocks); // a row without a code: free text
            Assert.Equal(16, ParamPlan.CheckValue("arch.stair_max_risers", "15,6", false).Number); // a count is a whole number
            var ui = Src("plugin", "ClaudeCAD.Plugin", "UI", "ChatControl.cs");
            Assert.Contains("bool blocked = editRows.Any(e => e.Check.Blocks);", ui);
            Assert.Contains("go.IsEnabled = !blocked;", ui);
        }

        [Fact]
        public void B_after_Lam_theo_ke_hoach_the_tools_run_the_cards_numbers_whatever_Claude_passes()
        {
            using (CompanyNumbers.Use(null))
            {
                ParamPlan.OnUserMessage("A", false);
                ParamPlan.NotePlan(new[] { Row("arch.stair_riser", "160 mm"), Row("arch.stair_tread", "280 mm") });
                var changed = ParamPlan.ApplyEdits(new[] { Edit("arch.stair_riser", "170"), new ParamPlan.CardEdit { Code = "arch.stair_tread", Text = "280 mm", Number = 280 } });
                Assert.Single(changed);
                // not approved yet: nothing applied
                Assert.Null(ParamPlan.Overlay());
                Assert.Empty(ParamPlan.Enforce("build_stair", Call(("riser", 150.0)), false).forced);
                ParamPlan.OnUserMessage("A", true); // "Làm theo kế hoạch"
                Assert.True(ParamPlan.HasApprovedPlan);
                // left out: the overlay gives the card's number, with its source
                var over = ParamPlan.Overlay();
                Assert.NotNull(over);
                using (CompanyNumbers.PinWith(over))
                {
                    Assert.Equal(170, StairLogic.DefaultRiser);
                    Assert.Equal(280, StairLogic.DefaultTread);
                    var (k, text) = ParamPlan.Describe("arch.stair_riser", false);
                    Assert.Equal(ParamPlan.User, k);
                    Assert.Equal("khách sửa trên thẻ kế hoạch", text);
                    Assert.Equal("you changed it on the plan card", ParamPlan.Describe("arch.stair_riser", true).text);
                }
                // passed with another value: set to the card's
                var (run, forced) = ParamPlan.Enforce("build_stair", Call(("riser", 150.0), ("tread", 280.0)), false);
                Assert.Equal(170.0, run["riser"]);
                Assert.Equal(280.0, run["tread"]);
                Assert.Equal(new[] { "Chiều cao bậc: 150 mm → 170 mm (thẻ kế hoạch)" }, forced);
                // the same value: nothing forced
                Assert.Empty(ParamPlan.Enforce("build_stair", Call(("riser", 170.0)), false).forced);
                // the next request (not the button): the plan is dropped
                ParamPlan.OnUserMessage("A", false);
                Assert.Null(ParamPlan.Overlay());
            }
            var disp = Src("plugin", "ClaudeCAD.Plugin", "Drawing", "ToolDispatcher.cs");
            Assert.Contains("var overlay = macroNumbers == null && !MacroRunning ? ParamPlan.Overlay() : null;", disp);
            Assert.Contains("ParamPlan.Enforce(tool, p.Raw, false)", disp);
            Assert.Contains("var (enforced, forcedHere) = ParamPlan.Enforce(tool, pobj, false);", disp); // KTJ-01: the batch path
        }

        [Fact]
        public void B_a_typed_yes_approves_only_through_the_assistant_and_a_value_beyond_the_limits_is_never_applied()
        {
            using (CompanyNumbers.Use(null))
            {
                ParamPlan.OnUserMessage("A", false);
                ParamPlan.NotePlan(new[] { Row("arch.stair_riser", "160 mm") });
                ParamPlan.OnUserMessage("A", false); // a typed answer: kept, not approved
                Assert.False(ParamPlan.HasApprovedPlan);
                ParamPlan.ApproveTyped(); // the assistant's param_plan_approved
                Assert.True(ParamPlan.HasApprovedPlan);
                ParamPlan.ApplyEdits(new[] { new ParamPlan.CardEdit { Code = "arch.stair_riser", Text = "260", Number = 260, Changed = true } });
                Assert.Null(ParamPlan.Overlay()); // 260 is beyond build_stair's limit: kept at 160 (= the default, nothing to overlay)
            }
            var ctl = Src("plugin", "ClaudeCAD.Plugin", "ChatController.cs");
            Assert.Contains("case \"param_plan_approved\":", ctl);
            Assert.Contains("ParamPlan.ApproveTyped();", ctl);
            Assert.Contains("var changed = ParamPlan.ApplyEdits(edits);", ctl);
        }

        // ------------------------------------------------------------ C. save for later

        [Fact]
        public void C_a_ticked_number_goes_into_the_chosen_standard_or_a_new_one_of_the_users_own_and_is_suggested_next_time()
        {
            var now = new DateTime(2026, 12, 2, 17, 30, 0);
            using (CompanyNumbers.Use(null))
            {
                var (name, saved, refused) = ParamPlan.SaveForLater(_root, new[] { Edit("arch.stair_riser", "170", save: true), Edit("arch.stair_tread", "300", save: false) }, PlanLogic.PlanFull, now, false);
                Assert.Equal("Số riêng 02-12-2026", name);
                Assert.Equal(1, saved);
                Assert.Empty(refused);
                Assert.Equal("Số riêng 02-12-2026", CompanyNumbers.Active?.Name); // made and chosen
                Assert.Equal(170, StairLogic.DefaultRiser); // next time: the saved number
                Assert.Equal(280, StairLogic.DefaultTread); // not ticked: not saved
                var (k, text) = ParamPlan.Describe("arch.stair_riser", false);
                Assert.Equal(ParamPlan.User, k);
                Assert.Equal("khách sửa trên thẻ kế hoạch, ngày 02/12/2026, lưu ở bộ \"Số riêng 02-12-2026\"", text);
                Assert.Contains("you changed it on the plan card (02/12/2026)", ParamPlan.Describe("arch.stair_riser", true).text);
                // a standard is chosen: into it
                var (name2, saved2, _) = ParamPlan.SaveForLater(_root, new[] { Edit("arch.stair_width", "1100", save: true) }, PlanLogic.PlanFull, now, false);
                Assert.Equal("Số riêng 02-12-2026", name2);
                Assert.Equal(1, saved2);
                Assert.Equal(1100, StairLogic.DefaultWidth);
                Assert.Equal(170, StairLogic.DefaultRiser);
                // beyond the limits / outside this machine's plan / not ticked: nothing saved
                Assert.Equal(0, ParamPlan.SaveForLater(_root, new[] { Edit("arch.stair_riser", "175", save: false) }, PlanLogic.PlanFull, now, false).saved);
                Assert.Equal(0, ParamPlan.SaveForLater(_root, new[] { Edit("arch.stair_riser", "175", save: true) }, PlanLogic.Plan2D, now, false).saved);
                var far = new ParamPlan.CardEdit { Code = "arch.stair_riser", Name = "Chiều cao bậc", Text = "600", Number = 600, Changed = true, SaveForLater = true };
                var (_, s3, ref3) = ParamPlan.SaveForLater(_root, new[] { far }, PlanLogic.PlanFull, now, false);
                Assert.Equal(0, s3);
                Assert.Single(ref3);
            }
            Assert.Equal("My numbers 02-12-2026", ParamPlan.OwnStandardName(now, true));
        }

        // ------------------------------------------------------------ D. the gate

        [Fact]
        public void D_a_call_with_unapproved_default_numbers_is_stopped_the_skips_are_kept()
        {
            using (CompanyNumbers.Use(null))
            {
                ParamPlan.OnUserMessage("A", false);
                Assert.Contains("arch.stair_riser", ParamPlan.Uncovered("build_stair", Call()));
                // every number given by Claude alone: still stopped (người rà I4, điểm 4); given by the user in this chat: runs
                var names = NumberCatalog.Items.Where(i => i.Tools.Contains("build_stair")).SelectMany(i => i.Params)
                    .Where(p => p.StartsWith("build_stair:")).Select(p => p.Substring("build_stair:".Length)).Distinct().ToList();
                var values = new Dictionary<string, double> { ["riser"] = 150, ["tread"] = 280, ["width"] = 1100, ["waist"] = 120, ["gap"] = 100 };
                var all = names.Select(n => (n, (object)(values.TryGetValue(n, out var v) ? v : 1234.0))).ToArray();
                Assert.NotEmpty(ParamPlan.Uncovered("build_stair", Call(all)));
                ParamPlan.ForgetTexts();
                // KTJ-02: each number with the name of its item right before it (as the user would write it)
                ParamPlan.NoteText(string.Join("; ", names.Select(n => NumberCatalog.Items.First(i => i.Params.Contains("build_stair:" + n)))
                    .Select(i => i.NameVi + " " + (values.TryGetValue(i.Params.First(x => x.StartsWith("build_stair:")).Substring("build_stair:".Length), out var v) ? v : 1234.0) + " mm")));
                try { Assert.Empty(ParamPlan.Uncovered("build_stair", Call(all))); }
                finally { ParamPlan.ForgetTexts(); }
                Assert.NotEmpty(ParamPlan.Uncovered("build_stair", Call(all))); // another chat (texts forgotten): not the user's
                // a tool without catalog numbers
                Assert.Empty(ParamPlan.Uncovered("draw_line", Call()));
                // an approved plan holding the numbers: runs
                ParamPlan.NotePlan(ParamPlan.GateRows(new[] { ("build_stair", (IDictionary<string, object>)Call()) }, PlanLogic.PlanFull, false));
                ParamPlan.OnUserMessage("A", true);
                Assert.Empty(ParamPlan.Uncovered("build_stair", Call()));
                // the same numbers in the next call of the turn: no second card; another tool's numbers: a card
                Assert.Empty(ParamPlan.Uncovered("build_stair", Call(("riser", 170.0))));
                Assert.NotEmpty(ParamPlan.Uncovered("build_roof", Call(("type", "gable"))));
            }
            // KTJ-11: the gate's decision itself (ParamPlan.GateCalls), not lines of code
            using (CompanyNumbers.Use(null))
            {
                ParamPlan.OnUserMessage("B", false);
                var stair = (tool: "build_stair", call: (IDictionary<string, object>)Call(), writes: true);
                Assert.NotNull(ParamPlan.GateCalls(true, false, new[] { stair }, PlanLogic.PlanFull, false));
                Assert.Null(ParamPlan.GateCalls(false, false, new[] { stair }, PlanLogic.PlanFull, false)); // ⚙ off
                Assert.Null(ParamPlan.GateCalls(true, true, new[] { stair }, PlanLogic.PlanFull, false));  // a macro replay
                Assert.Null(ParamPlan.GateCalls(true, false, new[] { (stair.tool, stair.call, false) }, PlanLogic.PlanFull, false)); // read only
                // a batch: a read-only call never asks; the writing ones make ONE card, one row per number
                var rows = ParamPlan.GateCalls(true, false, new[]
                {
                    ("get_drawing_info", (IDictionary<string, object>)Call(), false),
                    ("build_stair", (IDictionary<string, object>)Call(), true),
                    ("build_stair", (IDictionary<string, object>)Call(("type", "u")), true),
                    ("build_roof", (IDictionary<string, object>)Call(("type", "gable")), true),
                }, PlanLogic.PlanFull, false);
                Assert.Equal(rows.Count, rows.Select(r => r.Code).Distinct().Count());
                Assert.Contains(rows, r => r.Code == "arch.stair_gap"); // the U stair's
                Assert.Contains(rows, r => r.Code == "arch.roof_slope");
                Assert.Null(ParamPlan.GateCalls(true, false, new[] { ("draw_line", (IDictionary<string, object>)Call(), true) }, PlanLogic.PlanFull, false));
            }
            Assert.StartsWith("Confirmation required (parameter plan)", ParamPlan.GateRefusal);
            Assert.Contains("var rows = ParamPlan.GateCalls(_host.ParamPlanOn, MacroRunning, calls, _host.Plan, L.IsEnglish);", Src("plugin", "ClaudeCAD.Plugin", "Drawing", "ToolDispatcher.cs"));
        }

        [Fact]
        public void D_the_plugins_card_has_every_number_of_the_calls_once_with_its_source_and_only_this_plans_numbers()
        {
            using (CompanyNumbers.Use(null))
            {
                var rows = ParamPlan.GateRows(new[]
                {
                    ("build_stair", (IDictionary<string, object>)Call(("riser", 170.0))),
                    ("build_stair", (IDictionary<string, object>)Call()),
                    ("build_roof", (IDictionary<string, object>)Call(("type", "flat"))),
                }, PlanLogic.PlanFull, false);
                Assert.Equal(rows.Count, rows.Select(r => r.Code).Distinct().Count());
                var riser = rows.Single(r => r.Code == "arch.stair_riser");
                Assert.Equal(ParamPlan.Claude, riser.Kind); // passed by Claude: a suggestion, with its own label
                Assert.Equal("Claude truyền vào lệnh (khách có thể đã nói)", riser.Source); // KTJ-13: not "Claude chose it" (the user may have said it)
                Assert.Equal(170, riser.Number);
                var tread = rows.Single(r => r.Code == "arch.stair_tread");
                Assert.Equal(ParamPlan.PluginDefault, tread.Kind);
                Assert.Equal(280, tread.Number);
                Assert.Contains(rows, r => r.Code == "arch.roof_flat_thickness");
                Assert.DoesNotContain(rows, r => r.Code == "arch.roof_slope"); // a flat roof
                // a 2D machine: no 3D numbers on the card
                Assert.Empty(ParamPlan.GateRows(new[] { ("build_stair", (IDictionary<string, object>)Call()) }, PlanLogic.Plan2D, false));
            }
            var ctl = Src("plugin", "ClaudeCAD.Plugin", "ChatController.cs");
            Assert.Contains("ShowPlanCard(id, Tr(\"số cho lệnh {0}\", ToolLabels.Describe(tool)), new List<string>(), rows ?? new List<ParamPlan.CardRow>());", ctl);
            Assert.Contains("if (id.StartsWith(\"auto-plan-\", StringComparison.Ordinal))", ctl); // Bỏ: Claude is told, nothing drawn
        }

        // ------------------------------------------------------------ E. slab 120

        [Fact]
        public void E_the_slab_is_120_without_a_standard_and_follows_one()
        {
            using (CompanyNumbers.Use(null))
            {
                Assert.Equal(120, FloorPlanLogic.DefaultSlabThickness);
                Assert.Equal(120, NumberCatalog.Get("arch.slab_thickness").Default);
                Assert.Equal(100, NumberCatalog.Get("arch.slab_thickness").Min); // the usual range kept
                Assert.Equal(250, NumberCatalog.Get("arch.slab_thickness").Max);
            }
            var std = new CompanyStandard { Name = "ABC" };
            std.Numbers["arch.slab_thickness"] = new NumberValue { Value = 150, File = "QD.pdf", Page = "1", Quote = "sàn dày 150" };
            using (CompanyNumbers.Use(std)) Assert.Equal(150, FloorPlanLogic.DefaultSlabThickness);
        }

        // ------------------------------------------------------------ the reviewer's points (người rà I4)

        [Fact]
        public void Reviewer_2_a_macro_replay_keeps_its_recorded_numbers_the_card_never_overrides_it()
        {
            var disp = Src("plugin", "ClaudeCAD.Plugin", "Drawing", "ToolDispatcher.cs");
            Assert.Contains("var overlay = macroNumbers == null && !MacroRunning ? ParamPlan.Overlay() : null;", disp);
            Assert.Contains("macroNumbers == null && !MacroRunning ? ParamPlan.Enforce(tool, p.Raw, false)", disp);
            Assert.Contains("var (enforced, forcedHere) = ParamPlan.Enforce(tool, pobj, false);", disp); // KTJ-01: the batch path
            // the pin of a call is released when it ends, also on an error (using)
            Assert.Contains("using (macroNumbers != null ? CompanyNumbers.PinWith(macroNumbers) : overlay != null ? CompanyNumbers.PinWith(overlay) : CompanyNumbers.Pin())", disp);
        }

        [Fact]
        public void Reviewer_4_a_number_counts_as_the_users_only_from_this_chats_messages()
        {
            var riser = NumberCatalog.Get("arch.stair_riser");
            var wall = NumberCatalog.Get("arch.wall_height");
            ParamPlan.ForgetTexts();
            Assert.False(ParamPlan.UserGave(riser, 170.0));
            ParamPlan.NoteText("mỗi tầng tường cao 3,3 m, bậc cao 170 nhé"); // KTJ-02: each number after the name of its item
            try
            {
                Assert.True(ParamPlan.UserGave(riser, 170.0));
                Assert.False(ParamPlan.UserGave(riser, 17.0)); // a whole number match, not a part of 170
                Assert.True(ParamPlan.UserGave(wall, 3300.0)); // "3,3 m" for 3300 mm
                Assert.False(ParamPlan.UserGave(riser, null));
            }
            finally { ParamPlan.ForgetTexts(); }
        }

        [Fact]
        public void Reviewer_7_what_the_user_types_in_a_box()
        {
            Assert.Equal(1.5, ParamPlan.CheckValue("m.pipe_bend", "1,5", false).Number); // decimal comma
            Assert.Equal(120, ParamPlan.CheckValue("arch.slab_thickness", "120mm", false).Number);
            Assert.Equal(120, ParamPlan.CheckValue("arch.slab_thickness", "12 cm", false).Number);
            Assert.Equal(100, ParamPlan.CheckValue("t.profile_scale_v", "1:100", false).Number);
            Assert.Equal(2, ParamPlan.CheckValue("m.drain_slope", "2%", false).Number);
            foreach (var bad in new[] { "", "   ", "-5", "0", "dày vừa", "1.200" }) // "1.200": a thousands point or a decimal one: not sure
                Assert.True(ParamPlan.CheckValue("arch.slab_thickness", bad, false).Blocks, "'" + bad + "'");
            // a value left as it was is not "changed" (nothing applied, nothing saved)
            using (CompanyNumbers.Use(null))
            {
                ParamPlan.OnUserMessage("A", false);
                ParamPlan.NotePlan(new[] { Row("arch.slab_thickness", "120 mm") });
                Assert.Empty(ParamPlan.ApplyEdits(new[] { new ParamPlan.CardEdit { Code = "arch.slab_thickness", Text = "120 mm", Number = 120, Changed = false } }));
            }
            var ui = Src("plugin", "ClaudeCAD.Plugin", "UI", "ChatControl.cs");
            Assert.Contains("public bool Changed => Box.Text.Trim() != (Row.Value ?? \"\").Trim();", ui);
            Assert.Contains("SaveForLater = x.Changed && x.Save.IsChecked == true", ui);
        }

        [Fact]
        public void Reviewer_8_a_card_of_another_drawing_does_nothing()
        {
            var ctl = Src("plugin", "ClaudeCAD.Plugin", "ChatController.cs");
            Assert.Contains("_planChat[id] = ParamPlan.CurrentChat;", ctl);
            Assert.Contains("if (withNumbers && cardChat != null && cardChat != KeyFor(AcApp.DocumentManager.MdiActiveDocument))", ctl);
            ParamPlan.SetChat("drawing-A");
            Assert.Equal("drawing-A", ParamPlan.CurrentChat);
        }

        // ------------------------------------------------------------ Sửa KTJ-01 (kiểm tra độc lập đợt I4)

        [Fact]
        public void KTJ01_the_card_number_wins_whatever_the_type_Claude_writes_it_in()
        {
            using (CompanyNumbers.Use(null))
            {
                ParamPlan.OnUserMessage("A", false);
                ParamPlan.NotePlan(new[]
                {
                    Row("arch.stair_riser", "170 mm", ParamPlan.Claude), Row("s.pad_size", "1200 mm", ParamPlan.Claude), Row("s.stirrup_end_spacing", "150 mm", ParamPlan.Claude),
                });
                ParamPlan.OnUserMessage("A", true); // "Làm theo kế hoạch"
                foreach (var v in new object[] { "190", "190mm", "190 mm", "1,9 m", "19 cm", 190, 190L, 190.0, "cao vừa" })
                {
                    var (run, forced) = ParamPlan.Enforce("build_stair", Call(("riser", v)), false);
                    Assert.Equal(170.0, run["riser"]);
                    Assert.Single(forced);
                    Assert.Equal(170, new Params("build_stair", run).Num("riser")); // what the tool reads
                }
                // the card's number written another way: nothing to force
                foreach (var v in new object[] { "170", "170 mm", "17 cm", 170, 170.0 })
                    Assert.Empty(ParamPlan.Enforce("build_stair", Call(("riser", v)), false).forced);
                // a list ([B, L] of a pad): every place takes the card's number
                var (pad, padForced) = ParamPlan.Enforce("build_footing", Call(("kind", "pad"), ("size", new List<object> { 1500.0, "1500" })), false);
                Assert.Equal(new List<object> { 1200.0, 1200.0 }, pad["size"]);
                Assert.Single(padForced);
                Assert.Empty(ParamPlan.Enforce("build_footing", Call(("kind", "pad"), ("size", new List<object> { 1200.0, 1200.0 })), false).forced);
                // a spacing written with its bar: the bar kept, the spacing from the card
                var (beam, beamForced) = ParamPlan.Enforce("draw_rebar", Call(("element", "beam"), ("stirrup", "Ø6a190")), false);
                Assert.Equal("Ø6a150", beam["stirrup"]);
                Assert.Single(beamForced);
                Assert.Empty(ParamPlan.Enforce("draw_rebar", Call(("element", "beam"), ("stirrup", "Ø6a150")), false).forced);
                // the batch path writes what it replaced into the batch result
                var c = new ParamPlan.BatchCollector();
                c.Forced(ParamPlan.Enforce("build_stair", Call(("riser", "190")), false).forced);
                var r = new Dictionary<string, object>();
                c.Fill(r);
                Assert.Single((List<string>)r["plan_numbers_applied"]);
                // not approved: nothing forced (the gate asks first)
                ParamPlan.OnUserMessage("A", false);
                Assert.Empty(ParamPlan.Enforce("build_stair", Call(("riser", "190")), false).forced);
            }
            var disp = Src("plugin", "ClaudeCAD.Plugin", "Drawing", "ToolDispatcher.cs");
            // every way into a tool: a single call and every call of a batch_execute go through Enforce (a macro replay keeps its recorded numbers)
            Assert.Contains("macroNumbers == null && !MacroRunning ? ParamPlan.Enforce(tool, p.Raw, false)", disp);
            Assert.Contains("var (enforced, forcedHere) = ParamPlan.Enforce(tool, pobj, false);", disp);
            Assert.Contains("BatchNumbers.Forced(forcedHere);", disp);
        }

        // ------------------------------------------------------------ Sửa KTJ-02 … 07

        [Fact]
        public void KTJ02_a_number_counts_only_for_the_item_named_before_it_and_never_from_a_file_path()
        {
            var riser = NumberCatalog.Get("arch.stair_riser");
            var tread = NumberCatalog.Get("arch.stair_tread");
            ParamPlan.ForgetTexts();
            ParamPlan.NoteText("bậc cao 150 mm nhé");
            ParamPlan.NoteText("theo file \"D:\\DuAn\\QD-180.pdf\" và D:/DuAn/TC-280.docx");
            try
            {
                Assert.True(ParamPlan.UserGave(riser, 150.0));
                Assert.False(ParamPlan.UserGave(tread, 150.0)); // (a) the riser's number is not the tread's
                Assert.False(ParamPlan.UserGave(riser, 180.0)); // (b) a number in a path / file name
                Assert.False(ParamPlan.UserGave(tread, 280.0));
            }
            finally { ParamPlan.ForgetTexts(); }
            Assert.DoesNotContain("180", ParamPlan.StripPaths("xem D:\\DuAn\\QD-180.pdf"));
            Assert.DoesNotContain("280", ParamPlan.StripPaths("xem QD-280.pdf giúp"));
            Assert.True(ParamPlan.NamedBefore(riser, "cầu thang có bậc cao "));
            Assert.False(ParamPlan.NamedBefore(tread, "cầu thang có bậc cao "));
        }

        [Fact]
        public void KTJ04_05_a_roof_without_type_is_the_tools_hip_and_a_straight_stair_has_no_gap()
        {
            using (CompanyNumbers.Use(null))
            {
                var roof = ParamPlan.UsedCodes("build_roof", Call());
                Assert.Contains("arch.roof_sloped_thickness", roof);
                Assert.DoesNotContain("arch.roof_flat_thickness", roof);
                Assert.Contains("arch.roof_flat_thickness", ParamPlan.UsedCodes("build_roof", Call(("type", "mái bằng"))));
                // the card's sloped thickness is enforced on a roof without type
                ParamPlan.OnUserMessage("C", false);
                ParamPlan.NotePlan(new[] { Row("arch.roof_sloped_thickness", "100 mm", ParamPlan.Claude) });
                ParamPlan.OnUserMessage("C", true);
                Assert.Equal(100.0, ParamPlan.Enforce("build_roof", Call(("thickness", 150.0)), false).call["thickness"]);
                Assert.DoesNotContain("arch.stair_gap", ParamPlan.UsedCodes("build_stair", Call()));
                Assert.DoesNotContain("arch.stair_gap", ParamPlan.UsedCodes("build_stair", Call(("type", "l"))));
                Assert.Contains("arch.stair_gap", ParamPlan.UsedCodes("build_stair", Call(("type", "u"))));
                Assert.DoesNotContain("arch.stair_gap", ParamPlan.Uncovered("build_stair", Call()));
            }
        }

        [Fact]
        public void KTJ06_07_a_typed_yes_never_approves_changed_boxes_and_only_shown_rows_are_approved()
        {
            var ctl = Src("plugin", "ClaudeCAD.Plugin", "ChatController.cs");
            Assert.Contains("if (Ui.PlanCardEdited(_planCards.Latest))", ctl); // KTJ-15: a typed yes then takes the changed numbers
            Assert.Contains("ParamPlan.NotePlan(shownRows)", ctl);
            var ui = Src("plugin", "ClaudeCAD.Plugin", "UI", "ChatControl.cs");
            Assert.Contains("foreach (var x in editRows) { x.Box.IsReadOnly = true; x.Save.IsEnabled = false; }\n                lock (_openPlanEdits) { _openPlanEdits.Remove(id); _planCardButtons.Remove(id); }", ui.Replace("\r\n", "\n"));
            var cards = new PlanCards();
            cards.Shown("p1", true);
            cards.Shown("p2", false);
            Assert.Equal("p2", cards.Latest);
            // KTJ-07: 45 rows, 40 shown: only those 40 are the plan
            using (CompanyNumbers.Use(null))
            {
                var many = NumberCatalog.Items.Where(i => i.Tools.Contains("draw_rebar") || i.Tools.Contains("build_stair") || i.Tools.Contains("draw_mep"))
                    .Select(i => Row(i.Code, CompanyNumbers.Show(i.Default, i.Unit), ParamPlan.Claude)).ToList();
                Assert.True(many.Count > ParamPlan.MaxRows);
                ParamPlan.OnUserMessage("D", false);
                ParamPlan.NotePlan(ParamPlan.Cap(many, out _));
                ParamPlan.OnUserMessage("D", true);
                var hidden = many.Skip(ParamPlan.MaxRows).Select(r => r.Code).ToList();
                // a hidden row is not part of the approved plan: never forced (the gate asks for it on a later card)
                var h = hidden.First(c => c != "arch.stair_gap" && NumberCatalog.Get(c).Params.Any(p => p.StartsWith("build_stair:")));
                var param = NumberCatalog.Get(h).Params.First(p => p.StartsWith("build_stair:")).Substring("build_stair:".Length);
                Assert.Empty(ParamPlan.Enforce("build_stair", Call((param, 9.0)), false).forced);
                Assert.Contains(h, ParamPlan.Uncovered("build_stair", Call()));
                // a shown row is forced
                var shown = many.Take(ParamPlan.MaxRows).First(r => NumberCatalog.Get(r.Code).Params.Any(p => p.StartsWith("draw_rebar:anchor")));
                Assert.NotEmpty(ParamPlan.Enforce("draw_rebar", Call(("element", "beam"), ("anchor", 9.0)), false).forced);
            }
        }

        // ------------------------------------------------------------ Sửa KTJ-14, 15 (soát lại lượt 1)

        [Fact]
        public void KTJ14_a_U_stair_written_any_way_the_tool_reads_keeps_its_gap()
        {
            foreach (var t in new[] { "u", "U", "chữ U", "chu u", "U shape", "u-shaped", "dogleg", "dog leg" })
                Assert.Contains("arch.stair_gap", ParamPlan.UsedCodes("build_stair", Call(("type", t)), strict: false));
            foreach (var t in new[] { "straight", "1 vế", "chữ L", "l shape" })
                Assert.DoesNotContain("arch.stair_gap", ParamPlan.UsedCodes("build_stair", Call(("type", t)), strict: false));
            Assert.Contains("arch.stair_gap", ParamPlan.UsedCodes("build_stair", Call(("type", "xoắn ốc")), strict: false)); // the tool refuses it: not dropped
        }

        [Fact]
        public void KTJ15_a_typed_yes_on_a_card_with_changed_boxes_takes_the_changed_numbers()
        {
            using (CompanyNumbers.Use(null))
            {
                var riser = Row("arch.stair_riser", "160 mm");
                var tread = Row("arch.stair_tread", "280 mm");
                ParamPlan.OnUserMessage("E", false);
                ParamPlan.NotePlan(new[] { riser, tread });
                // the user changed the riser to 170 and typed "ok": the same edits as the button
                var (edits, blocked) = ParamPlan.EditsFromCard(new[] { (riser, "170", false), (tread, "280 mm", false) }, false);
                Assert.False(blocked);
                Assert.Single(edits, e => e.Changed);
                ParamPlan.OnUserMessage("E", false); // the typed message
                ParamPlan.ApplyEdits(edits);
                ParamPlan.ApproveTyped();           // the assistant's param_plan_approved
                using (CompanyNumbers.PinWith(ParamPlan.Overlay())) Assert.Equal(170, StairLogic.DefaultRiser);
                Assert.Equal(170.0, ParamPlan.Enforce("build_stair", Call(("riser", 160.0)), false).call["riser"]);
                // a value the tools cannot take: not applied, the card stays open for its button
                Assert.True(ParamPlan.EditsFromCard(new[] { (riser, "300", false) }, false).blocked);
                Assert.True(ParamPlan.EditsFromCard(new[] { (riser, "cao", false) }, false).blocked);
                // the tick goes with a changed value only
                Assert.False(ParamPlan.EditsFromCard(new[] { (tread, "280 mm", true) }, false).edits[0].SaveForLater);
                Assert.True(ParamPlan.EditsFromCard(new[] { (tread, "300", true) }, false).edits[0].SaveForLater);
            }
            var ctl = Src("plugin", "ClaudeCAD.Plugin", "ChatController.cs");
            Assert.Contains("var typedEdits = Ui.TakeTypedEdits(_planCards.Latest);", ctl);
            Assert.Contains("var changedTyped = ParamPlan.ApplyEdits(typedEdits);", ctl);
            var ui = Src("plugin", "ClaudeCAD.Plugin", "UI", "ChatControl.cs");
            // typing does not disable the buttons of a card with changed boxes
            Assert.Contains("foreach (var b in _openConfirmButtons) if (!keep.Contains(b)) b.IsEnabled = false;", ui);
            Assert.Contains("var (edits, blocked) = ParamPlan.EditsFromCard(rows.Select(r => (r.Row, r.TextNow, r.SaveNow)), L.IsEnglish);", ui);
        }
    }
}

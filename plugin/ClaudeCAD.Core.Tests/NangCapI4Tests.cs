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
                ParamPlan.NoteText("dựng thang bậc 150, rộng bậc 280, vế 1100, bản thang 120, khe 100, và 1234");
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
            var disp = Src("plugin", "ClaudeCAD.Plugin", "Drawing", "ToolDispatcher.cs");
            // skipped: ⚙ off, a macro replay, a read-only call (and batch calls that only read)
            Assert.Contains("if (_host == null || !_host.ParamPlanOn || MacroRunning) return;", disp);
            Assert.Contains("bool writes = def.WritesFor(p) || (def.Name == \"batch_execute\" && BatchWrites(p));", disp);
            Assert.Contains("if (!writes) return;", disp);
            Assert.Contains("if (cd.WritesFor(cp)) calls.Add((name, cp.Raw));", disp);
            Assert.Contains("_host.ShowParamPlan(tool, rows);", disp);
            Assert.Contains("throw ToolException.Invalid(ParamPlan.GateRefusal);", disp);
            Assert.StartsWith("Confirmation required (parameter plan)", ParamPlan.GateRefusal);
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
                Assert.Equal("Claude truyền vào lệnh", riser.Note);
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
            ParamPlan.NoteText("tầng cao 3,3 m, bậc 170 nhé");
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
    }
}

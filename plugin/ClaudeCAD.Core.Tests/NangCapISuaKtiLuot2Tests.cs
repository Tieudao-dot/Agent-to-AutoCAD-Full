using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>Sửa KTI lượt 2 (docs/ban-giao/nang-cap-i-sua-kti-a.md, mục lượt 2): KTI-36 → 40, nửa còn lại KTI-11 / 25 / 29.</summary>
    [Collection("H6Numbers")] // the numbers in use and the user's messages are shared
    public class NangCapISuaKtiLuot2Tests : IDisposable
    {
        public void Dispose() => CompanyNumbers.ForgetUserMessages();

        private static string Src(params string[] parts) =>
            File.ReadAllText(Path.GetFullPath(Path.Combine(new[] { AppContext.BaseDirectory, "..", "..", "..", "..", ".." }.Concat(parts).ToArray())));

        [Fact]
        public void KTI36_a_card_without_a_table_and_a_restarted_assistant_never_reuse_an_old_card_s_table()
        {
            // behaviour (Core/PlanCards.cs, what the chat controller keeps)
            var cards = new PlanCards();
            cards.Shown("plan-1", true);
            Assert.True(cards.HasTable("plan-1"));
            Assert.False(cards.Stale("plan-1"));
            cards.Shown("plan-1", false); // same id, no table: "Làm" must not approve numbers
            Assert.False(cards.HasTable("plan-1"));
            cards.Shown("plan-1", true);
            cards.Shown("plan-2", false);
            Assert.True(cards.Stale("plan-1")); // nghi vấn 3: only the newest card's buttons count
            Assert.False(cards.Stale("plan-2"));
            cards.Forget(); // assistant restarted / new chat / other drawing
            Assert.False(cards.HasTable("plan-1"));
            Assert.False(cards.Stale("plan-1"));
            // the controller uses it, and forgets at each point the ids may start again
            var c = Src("plugin", "ClaudeCAD.Plugin", "ChatController.cs");
            Assert.Contains("_planCards.Shown(id, rows.Count > 0);", c);
            Assert.Contains("stale = _planCards.Stale(id); withNumbers = _planCards.HasTable(id);", c);
            Assert.Contains("numbers = _planCards.HasTable(id);", c);
            Assert.DoesNotContain("_paramPlans", c);
            Assert.Contains("_planCards.Forget();", c);
            // new chat and other drawing; counted per line so a CRLF checkout (Windows CI) reads the same
            Assert.Equal(2, c.Split('\n').Count(l => l.Trim() == "ForgetPlanCards(); // KTI-36"));
            var ready = c.Substring(c.IndexOf("case \"ready\":", StringComparison.Ordinal), 900);
            Assert.Contains("ForgetPlanCards();", ready);
            // the assistant's ids carry the run they were made in
            var a = Src("agent", "src", "tools", "interaction.ts");
            Assert.Contains("const run = Date.now().toString(36);", a);
            Assert.Contains("const id = `plan-${run}-${++seq}`;", a);
            Assert.DoesNotContain("const id = `plan-${++seq}`;", a);
        }

        [Fact]
        public void KTI37_a_layer_name_with_common_words_stays_read_from_the_drawing_and_a_fake_source_does_not()
        {
            using (CompanyNumbers.Use(null))
            {
                foreach (var layer in new[] { "polyline layer TRANG-TRI", "layer KT-FILE-NEN", "layer BO-VIA", "layer A-WALL", "layer CHUAN-TRUC" })
                {
                    var r = ParamPlan.Resolve(new ParamPlan.CardRow { Name = "Dày tường", Value = "220", Kind = ParamPlan.OpenDrawing, Source = layer }, false);
                    Assert.Equal(ParamPlan.OpenDrawing, r.Kind);
                    Assert.StartsWith("đọc từ bản vẽ đang mở (Claude đọc, chưa soát): ", r.Source);
                }
                foreach (var fake in new[] { "QuyDinh.pdf", "bộ ABC, tr. 4", "tiêu chuẩn của khách ABC", "TCVN 5574", "layer \"ABC\"", "Standard ABC, page 4", "trang 4 của tài liệu" })
                {
                    var r = ParamPlan.Resolve(new ParamPlan.CardRow { Name = "Dày tường", Value = "220", Kind = ParamPlan.OpenDrawing, Source = fake }, false);
                    Assert.Equal(ParamPlan.Claude, r.Kind);
                }
            }
        }

        [Fact]
        public void KTI38_a_terrain_scale_written_as_text_is_read_or_left_to_the_default()
        {
            using (CompanyNumbers.Use(null))
            {
                Dictionary<string, object> Call(object scale) => new Dictionary<string, object> { ["action"] = "contours", ["scale"] = scale };
                var at500 = ParamPlan.For("terrain", Call("1:500"), false).Select(r => r.Code).ToList();
                Assert.Contains("t.contour_500", at500);
                Assert.DoesNotContain("t.contour_2000", at500);
                var at2000 = ParamPlan.For("terrain", Call("1/2000"), false).Select(r => r.Code).ToList();
                Assert.Contains("t.contour_2000", at2000);
                // unreadable: the default scale (1:500), no error
                Assert.Contains("t.contour_500", ParamPlan.For("terrain", Call("lớn"), false).Select(r => r.Code));
                Assert.Contains("t.contour_500", ParamPlan.For("terrain", Call(0.0), false).Select(r => r.Code));
                Assert.Contains("t.contour_1000", ParamPlan.For("terrain", Call(1000.0), false).Select(r => r.Code));
            }
            Assert.DoesNotContain("Convert.ToDouble(", Src("plugin", "ClaudeCAD.Plugin", "Core", "ParamPlan.cs"));
        }

        [Fact]
        public void KTI39_saving_with_no_row_ticked_is_refused_on_the_card_which_stays_open_and_says_so_in_both_languages()
        {
            var card = Src("plugin", "ClaudeCAD.Plugin", "UI", "ChatControl.Numbers.cs");
            int check = card.IndexOf("if (!list.Any(x => x.Accept) && NothingToSave(d)) { answer.Text = \"  \" + Tr(\"Chưa tích dòng nào", StringComparison.Ordinal);
            int done = card.IndexOf("Done(list, Tr(\"đã lưu {0} số\"", StringComparison.Ordinal);
            Assert.True(check > 0 && check < done, "the check is made before the card is locked");
            // the same rule as Save
            Assert.Contains("d.NewStandard && !(d.Imported != null && (d.Imported.HasDrawingPart || d.Imported.Numbers.Count > 0))", card);
            Assert.Contains("!(d.Imported != null && (d.Imported.HasDrawingPart || d.Imported.Numbers.Count > 0))", Src("plugin", "ClaudeCAD.Plugin", "Core", "CompanyNumbers.cs"));
            var en = Src("plugin", "ClaudeCAD.Plugin", "Core", "LangEn.cs");
            Assert.Contains("[\"Chưa tích dòng nào: tích ít nhất một dòng rồi bấm Lưu, hoặc bấm Bỏ.\"] = \"No row is ticked", en);
            // a refusal on saving still reaches Claude
            var c = Src("plugin", "ClaudeCAD.Plugin", "ChatController.cs");
            Assert.Contains("text = Tr(\"[Bảng duyệt số: chưa lưu được: {0}]\", ex.Message);", c);
        }

        [Fact]
        public void KTI40_numbers_waiting_for_review_are_counted_apart_from_the_used_ones()
        {
            var s = new CompanyStandard { Name = "ABC" };
            s.Numbers["s.cover_beam"] = new NumberValue { Value = 30 };
            s.Numbers["arch.stair_riser"] = new NumberValue { Value = 170, Pending = true };
            s.Numbers["arch.stair_tread"] = new NumberValue { Value = 290, Pending = true };
            Assert.Equal(1, CompanyNumbers.UsedCount(s));
            Assert.Equal(2, CompanyNumbers.PendingCount(s));
            Assert.Equal(0, CompanyNumbers.UsedCount(null));
            var tools = Src("plugin", "ClaudeCAD.Plugin", "Drawing", "CompanyNumbersTools.cs");
            Assert.Contains("[\"numbers\"] = CompanyNumbers.UsedCount(s), [\"numbers_pending\"] = CompanyNumbers.PendingCount(s),", tools);
            Assert.Contains("No number of this standard is used yet", tools);
            Assert.Contains("{CompanyNumbers.UsedCount(x)} số", tools);
            Assert.DoesNotContain("s.Numbers.Count == 0 ?", tools);
            Assert.Contains("[\"numbers\"] = CompanyNumbers.UsedCount(s), [\"numbers_pending\"] = CompanyNumbers.PendingCount(s),", Src("plugin", "ClaudeCAD.Plugin", "Drawing", "CompanyStandardTools.cs"));
        }

        [Fact]
        public void KTI29_an_imported_number_says_where_it_came_from_on_the_plan_card_and_in_show()
        {
            var s = new CompanyStandard { Name = "ABC" };
            s.Numbers["arch.stair_riser"] = new NumberValue { Value = 170, File = "QuyDinh.pdf", Page = "tr. 3", Quote = "Chiều cao bậc thang 170 mm", ImportedFrom = "abc.json, 2026-12-02" };
            s.Numbers["arch.stair_tread"] = new NumberValue { Value = 290, EditedByUser = true, ImportedFrom = "abc.json, 2026-12-02" };
            s.Numbers["arch.stair_width"] = new NumberValue { Value = 1100, File = "QuyDinh.pdf", Page = "tr. 3", Quote = "Vế thang rộng 1100 mm" };
            using (CompanyNumbers.Use(s))
            {
                Assert.Contains("nhập từ abc.json, 2026-12-02", ParamPlan.Describe("arch.stair_riser", false).text);
                Assert.Contains("imported from abc.json, 2026-12-02", ParamPlan.Describe("arch.stair_riser", true).text);
                Assert.Contains("nhập từ abc.json", ParamPlan.Describe("arch.stair_tread", false).text);
                Assert.DoesNotContain("nhập từ", ParamPlan.Describe("arch.stair_width", false).text); // made on this machine
                Assert.Equal("abc.json, 2026-12-02", CompanyNumbers.Source("arch.stair_riser").ImportedFrom);
                var show = CompanyNumbers.Listing(PlanLogic.PlanFull, s, false).Cast<Dictionary<string, object>>().ToDictionary(d => (string)d["code"]);
                Assert.Contains("(nhập từ abc.json, 2026-12-02)", (string)show["arch.stair_riser"]["source"]);
                Assert.DoesNotContain("nhập từ", (string)show["arch.stair_width"]["source"]);
            }
        }

        [Fact]
        public void KTI11_a_number_read_from_a_picture_without_a_file_needs_a_picture_the_user_sent_in_this_chat()
        {
            CompanyNumbers.ForgetUserMessages();
            var p = new[] { new CompanyNumbers.Proposal { Code = "s.cover_beam", Value = 30, Unit = "mm", Quote = "lop bao ve dam 30mm", Page = "tr. 2", FromImage = true } };
            var rejected = new List<string>();
            var none = CompanyNumbers.BuildReview("ABC", true, PlanLogic.PlanFull, p, null, rejected);
            Assert.Empty(none.Rows);
            Assert.Contains(rejected, r => r.Contains("no picture"));
            CompanyNumbers.NotePictures(1);
            rejected.Clear();
            var one = CompanyNumbers.BuildReview("ABC", true, PlanLogic.PlanFull, p, null, rejected);
            Assert.Single(one.Rows);
            Assert.Equal(CompanyNumbers.ChatPicture, one.Rows[0].Candidates[0].File);
            Assert.False(one.Rows[0].Ticked); // read from a picture: never ticked by itself
            // a new chat forgets the pictures
            CompanyNumbers.ForgetUserMessages();
            Assert.Equal(0, CompanyNumbers.ChatPictures);
            Assert.Contains("CompanyNumbers.NotePictures(m.Images.Count);", Src("plugin", "ClaudeCAD.Plugin", "ChatController.cs"));
        }
    }
}

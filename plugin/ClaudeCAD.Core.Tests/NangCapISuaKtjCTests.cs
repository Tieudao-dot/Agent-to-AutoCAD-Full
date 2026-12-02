using System;
using System.IO;
using System.Linq;
using ClaudeCAD.Plugin.Core;
using ClaudeCAD.Plugin.UI;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>Sửa KTJ phần I5 (docs/ban-giao/nang-cap-i-sua-ktj-c.md).</summary>
    [Collection("H6Numbers")] // DocumentAccess / ChatAttachments are shared
    public class NangCapISuaKtjCTests : IDisposable
    {
        public void Dispose() { CompanyNumbers.ForgetUserMessages(); ChatAttachments.ForgetUserFiles(); }

        private static string Src(params string[] parts) =>
            File.ReadAllText(Path.GetFullPath(Path.Combine(new[] { AppContext.BaseDirectory, "..", "..", "..", "..", ".." }.Concat(parts).ToArray())));

        [Fact]
        public void KTJ08_a_dragged_document_is_the_users_only_once_sent_and_only_in_that_chat()
        {
            const string f = @"D:\Khac\QD.pdf";
            ChatAttachments.ForgetUserFiles();
            // dragged, then deleted from the message (or never sent): not the user's file
            ChatAttachments.StageUserFile(f);
            Assert.False(ChatAttachments.IsUserFile(f));
            ChatAttachments.CommitStaged("học số từ tài liệu nhé");
            Assert.False(ChatAttachments.IsUserFile(f));
            // dragged and sent
            ChatAttachments.StageUserFile(f);
            ChatAttachments.CommitStaged("học số từ \"D:\\Khac\\QD.pdf\" nhé");
            Assert.True(ChatAttachments.IsUserFile(f));
            Assert.True(ChatAttachments.IsUserFile(@"d:/khac/qd.pdf")); // the same file written otherwise
            // Chat mới / another drawing's chat
            ChatAttachments.ForgetUserFiles();
            Assert.False(ChatAttachments.IsUserFile(f));
            Assert.Equal(DocumentAccess.Reason.Ask, DocumentAccess.Decide(f, ChatAttachments.IsUserFile(f), @"C:\DuAn\B.dwg", false));

            var ctl = Src("plugin", "ClaudeCAD.Plugin", "ChatController.cs");
            Assert.Contains("UI.ChatAttachments.CommitStaged(m.Text);", ctl);
            Assert.Equal(2, ctl.Split(new[] { "UI.ChatAttachments.ForgetUserFiles();" }, StringSplitOptions.None).Length - 1); // drawing change + Chat mới
            var tools = Src("plugin", "ClaudeCAD.Plugin", "Drawing", "CompanyNumbersTools.cs");
            Assert.DoesNotContain("IsInside(path, AttachmentFolder())", tools); // the shared chat folder is not "attached" any more
        }

        [Fact]
        public void KTJ09_a_file_refused_on_the_card_is_read_by_no_other_tool_in_that_chat()
        {
            const string f = @"D:\Khac\Tieu chuan\khao-sat.xlsx";
            CompanyNumbers.ForgetUserMessages();
            DocumentAccess.CardMessage("company_numbers", f); // the card was asked
            var token = DocumentAccess.Token(f);
            Assert.False(DocumentAccess.IsRefused(f));
            var shown = DocumentAccess.RefuseCard(new[] { token.ToLowerInvariant(), "2A1F" }); // "Không"; a drawing handle is ignored
            Assert.Equal(new[] { @"D:\Khac\Tieu chuan\khao-sat.xlsx" }, shown);
            Assert.True(DocumentAccess.IsRefused(f));
            Assert.True(DocumentAccess.IsRefused(@"d:/khac/TIEU CHUAN/./khao-sat.xlsx"));
            Assert.False(DocumentAccess.IsRefused(@"D:\Khac\Tieu chuan\khac.xlsx"));
            Assert.Contains("refused", DocumentAccess.RefusedMessage("terrain", f));
            Assert.Contains("Nothing was read", DocumentAccess.RefusedMessage("terrain", f));
            // a later Đồng ý on a new card undoes it; Chat mới forgets it
            DocumentAccess.Allow(f);
            Assert.False(DocumentAccess.IsRefused(f));
            DocumentAccess.RefuseCard(new[] { token });
            CompanyNumbers.ForgetUserMessages();
            Assert.False(DocumentAccess.IsRefused(f));

            // the rule sits in the path check of trace_image, terrain, compare_drawings (OtherDrawing.Open) and company_numbers' own reads
            var check = Src("plugin", "ClaudeCAD.Plugin", "Drawing", "TraceTools.cs");
            Assert.Contains("if (tool != \"company_numbers\" && DocumentAccess.IsRefused(path)) throw ToolException.Invalid(DocumentAccess.RefusedMessage(tool, path));", check);
            Assert.Contains("CheckPathAllowed(ctx, path, AttachmentFolder(), tool);", Src("plugin", "ClaudeCAD.Plugin", "Drawing", "TerrainTools.cs"));
            Assert.Contains("DrawingService.CheckPathAllowed(ctx, path, DrawingService.AttachmentFolder(), tool);", Src("plugin", "ClaudeCAD.Plugin", "Drawing", "OtherDrawing.cs"));
            var ctl = Src("plugin", "ClaudeCAD.Plugin", "ChatController.cs");
            Assert.Contains("foreach (var shown in DocumentAccess.RefuseCard(hs))", ctl);
            Assert.Contains("[\"Cậu không cho đọc file {0}: trong đoạn chat này plugin không đọc file đó bằng lệnh nào.\"]", Src("plugin", "ClaudeCAD.Plugin", "Core", "LangEn.cs"));
        }
        [Fact]
        public void KTJ16_a_card_button_does_not_drop_the_documents_still_in_the_message_box()
        {
            const string a = @"D:\Khac\A.pdf", b = @"D:\Khac\B.pdf";
            ChatAttachments.ForgetUserFiles();
            ChatAttachments.StageUserFile(a);
            ChatAttachments.StageUserFile(b);
            // the user's message holds only A: B stays staged (still in the box), A is the user's
            ChatAttachments.CommitStaged("đọc \"D:\\Khac\\A.pdf\"");
            Assert.True(ChatAttachments.IsUserFile(a));
            Assert.False(ChatAttachments.IsUserFile(b));
            ChatAttachments.CommitStaged("và \"D:\\Khac\\B.pdf\"");
            Assert.True(ChatAttachments.IsUserFile(b));
            // only the message the user wrote commits: not inside Send (which also sends "Làm theo kế hoạch.", "Đồng ý"…)
            var ctl = Src("plugin", "ClaudeCAD.Plugin", "ChatController.cs");
            int send = ctl.IndexOf("private void Send(ComposedMessage m", StringComparison.Ordinal);
            int commit = ctl.IndexOf("UI.ChatAttachments.CommitStaged(m.Text);", StringComparison.Ordinal);
            Assert.True(commit > 0 && commit < send);
            Assert.Equal(1, ctl.Split(new[] { "CommitStaged(" }, StringSplitOptions.None).Length - 1);
            Assert.Contains("UI.ChatAttachments.CommitStaged(m.Text);\n            // Sửa KTJ-17", ctl.Replace("\r\n", "\n"));
        }

        [Fact]
        public void KTJ17_a_typed_no_to_the_file_card_refuses_the_file_like_the_button()
        {
            // KTJ-18: plain refusals
            foreach (var no in new[] { "không", "Không.", "ko đọc", "thôi khỏi", "hủy", "no", "don't read it", "Don’t read it", "Không, đừng đọc file đó", "đừng đọc nhé", "cancel" })
                Assert.True(DocumentAccess.IsTypedRefusal(no), no);
            // KTJ-18: yeses and anything unsure are never a refusal
            foreach (var yes in new[] { "ok đọc đi, t cần số", "đọc đi k sao", "ok dung file do", "thôi được, đọc đi", "không sao, đọc đi",
                "no problem, read it", "don't worry, go ahead", "đọc file kia không cần hỏi", "ok", "đợi chút", "đọc đi",
                "không, đọc file khác trong thư mục dự án mới nhé" })
                Assert.False(DocumentAccess.IsTypedRefusal(yes), yes);
            var ctl = Src("plugin", "ClaudeCAD.Plugin", "ChatController.cs");
            Assert.Contains("if (id == null || !DocumentAccess.IsTypedRefusal(text)) return;", ctl);
            Assert.Contains("RefuseOpenFileCard(m.Text);", ctl);
            Assert.Contains("lock (_gate) if (_openConfirmId == id) _openConfirmId = null; // KTJ-17", ctl);
        }
    }
}

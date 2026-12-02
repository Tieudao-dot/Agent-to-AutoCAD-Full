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
    }
}

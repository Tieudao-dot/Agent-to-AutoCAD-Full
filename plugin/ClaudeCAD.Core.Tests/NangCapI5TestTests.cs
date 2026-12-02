using System;
using System.IO;
using System.Linq;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>Test &amp; sửa đợt I5 (docs/ban-giao/nang-cap-i5-test.md).</summary>
    [Collection("H6Numbers")] // DocumentAccess is shared (files allowed in this chat, the files of the cards)
    public class NangCapI5TestTests : IDisposable
    {
        public void Dispose() => CompanyNumbers.ForgetUserMessages();

        private static string Src(params string[] parts) =>
            File.ReadAllText(Path.GetFullPath(Path.Combine(new[] { AppContext.BaseDirectory, "..", "..", "..", "..", ".." }.Concat(parts).ToArray())));

        [Fact]
        public void I5T01_a_onedrive_file_next_to_the_drawing_is_not_a_link_but_a_junction_or_symbolic_link_is()
        {
            Assert.True(DocumentAccess.IsRedirectTag(0xA0000003u));  // junction / mount point
            Assert.True(DocumentAccess.IsRedirectTag(0xA000000Cu));  // symbolic link
            Assert.True(DocumentAccess.IsRedirectTag(0));            // the tag could not be read: asked
            Assert.False(DocumentAccess.IsRedirectTag(0x9000001Au)); // OneDrive (cloud file, Desktop kept by OneDrive)
            Assert.False(DocumentAccess.IsRedirectTag(0x9000601Au)); // cloud, another flag
            Assert.False(DocumentAccess.IsRedirectTag(0x80000013u)); // deduplicated file
            var tools = Src("plugin", "ClaudeCAD.Plugin", "Drawing", "CompanyNumbersTools.cs");
            Assert.Contains("(File.GetAttributes(f) & FileAttributes.ReparsePoint) != 0 && DocumentAccess.IsRedirectTag(ReparseTag(f))", tools);
            Assert.Contains("FindFirstFileW(path, out var d)", tools);
        }

        [Fact]
        public void I5T02_a_document_dragged_from_a_network_folder_is_read_from_its_local_copy()
        {
            var tools = Src("plugin", "ClaudeCAD.Plugin", "Drawing", "CompanyNumbersTools.cs");
            // read_document / import: the copy is made before the network rule looks at the path
            Assert.Contains("path = LocalCopyOfDragged(path, tool);\n            CheckPathAllowed(ctx, path, AttachmentFolder(), tool);", tools.Replace("\r\n", "\n"));
            Assert.Contains("if (!UI.ChatAttachments.IsUserFile(path) || !TraceLogic.NeedsLocalCopy(path, onNetworkDrive)) return path;", tools);
            // propose with the dragged path finds the same copy
            Assert.Contains("file = LocalCopyOfDragged(file, tool); // I5T-02", tools);
            // the copy is in the chat's own folder: read without a card
            // Sửa KTJ-08: the copy is registered as this chat's file (not the whole chat folder)
            Assert.Contains("return UI.ChatAttachments.UserFile(UI.ChatAttachments.CopyForTrace(path));", tools);
            // a path Claude only typed keeps the network rule (KFG)
            Assert.NotNull(TraceLogic.PathRefusal(@"\\server\share\QuyDinh.pdf", @"C:\DuAn\a.dwg", false, false, "company_numbers"));
        }

        [Fact]
        public void I5T03_the_card_lists_the_file_it_allows_not_only_claudes_sentence()
        {
            const string file = @"D:\Khac\Tieu chuan\QuyDinh.pdf";
            var msg = DocumentAccess.CardMessage("company_numbers", file);
            var token = DocumentAccess.Token(file);
            Assert.Contains(token, msg);
            Assert.Equal(@"D:\Khac\Tieu chuan\QuyDinh.pdf", DocumentAccess.FileOfHandle(token));
            Assert.Equal(@"D:\Khac\Tieu chuan\QuyDinh.pdf", DocumentAccess.FileOfHandle(token.ToLowerInvariant())); // the assistant upper-cases handles
            Assert.Null(DocumentAccess.FileOfHandle("2A1F"));   // a drawing object
            // a direction mark cannot disguise the name on the card
            var rtl = DocumentAccess.CardMessage("company_numbers", "D:\\Khac\\bao\u202Efdp.exe");
            Assert.False(DocumentAccess.FileOfHandle(DocumentAccess.Token("D:\\Khac\\bao\u202Efdp.exe")).Contains('\u202E')); // ordinal: a culture compare skips the mark
            var card = Src("plugin", "ClaudeCAD.Plugin", "UI", "ChatControl.cs");
            Assert.Contains("Select(Core.DocumentAccess.FileOfHandle)", card);
            Assert.Contains("Tr(\"Đọc file: {0}\", f)", card);
            Assert.Contains("[\"Đọc file: {0}\"]", Src("plugin", "ClaudeCAD.Plugin", "Core", "LangEn.cs"));
            // Chat mới forgets them
            CompanyNumbers.ForgetUserMessages();
            Assert.Null(DocumentAccess.FileOfHandle(token));
        }
    }
}

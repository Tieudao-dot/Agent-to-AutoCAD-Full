using System;
using System.IO;
using System.Linq;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>
    /// BẢN THỬ NỘI BỘ (branch full/ban-thu-noi-bo only, decided 13/11/2026): no expiry date (bản 8), the name people see,
    /// and the source checks that keep this build from calling an activation service, updating or being published.
    /// These tests compile Core without BAN_THU_NOI_BO (like the integration branch); the plugin build defines it.
    /// </summary>
    public class InternalBuildTests
    {
        private static string Root => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        private static string Src(params string[] parts) => File.ReadAllText(Path.Combine(new[] { Root }.Concat(parts).ToArray()));
        private static string Plugin(params string[] parts) => Src(new[] { "plugin", "ClaudeCAD.Plugin" }.Concat(parts).ToArray());

        [Fact]
        public void Label_and_messages_read_as_decided()
        {
            Assert.Equal("Agent to AutoCAD Full: BẢN THỬ NỘI BỘ nâng cấp 8", InternalBuild.Label);
            Assert.StartsWith("Agent to AutoCAD Full", InternalBuild.Label);
            Assert.Contains("BẢN THỬ NỘI BỘ", InternalBuild.Label);
        }

        [Fact]
        public void Has_no_expiry_date_from_ban_8()
        {
            // owner, 02/12/2026: "tạm thời để hạn vĩnh viễn" — no date anywhere in the name or the status line
            Assert.DoesNotContain("hết hạn", InternalBuild.Label);
            Assert.DoesNotContain("2026", InternalBuild.Label);
            Assert.Contains("không có hạn dùng", InternalBuild.StatusText);
            Assert.Contains("gói Full", InternalBuild.StatusText);
            Assert.Contains("no expiry date", InternalBuild.StatusTextEn);
            Assert.Contains("Full plan", InternalBuild.StatusTextEn);
            // the expiry members are gone, not just unused
            var t = typeof(InternalBuild);
            foreach (var name in new[] { "IsExpired", "DaysLeft", "ExpiresUtc", "ExpiredMessage", "LastDayText", "EffectiveUtc" })
                Assert.Empty(t.GetMember(name));
        }

        [Fact]
        public void Plugin_never_locks_on_a_date()
        {
            var act = Plugin("Sidecar", "Activation.cs").Replace("\r\n", "\n");
            var internalPart = act.Substring(act.IndexOf("#if BAN_THU_NOI_BO", StringComparison.Ordinal));
            Assert.DoesNotContain("InternalExpired", act);
            Assert.DoesNotContain("IsExpired", act);
            Assert.Contains("#if BAN_THU_NOI_BO\n                return true; // bản 8: no expiry date", act);
            Assert.Contains("return L.IsEnglish ? InternalBuild.StatusTextEn : InternalBuild.StatusText;", act);
            Assert.DoesNotContain("10/12/2026", Plugin("Core", "LangEn.cs"));
        }

        [Fact]
        public void Installer_says_no_expiry_date()
        {
            var iss = Src("installer", "ClaudeCAD.iss");
            Assert.DoesNotContain("10/12/2026", iss);
            Assert.DoesNotContain("11/12/2026", iss);
            Assert.Contains("vietnamese.WelcomeLabel2=ĐÂY LÀ BẢN THỬ NỘI BỘ (nâng cấp 8", iss);
            Assert.Contains("- Không có hạn dùng.%n", iss);
            Assert.Contains("- No expiry date.%n", iss);
            Assert.Contains("vietnamese.BtnbMsg01=Bản thử nội bộ không cần kích hoạt và không có hạn dùng.", iss);
        }

        [Fact]
        public void Plugin_is_built_with_BAN_THU_NOI_BO_and_no_run_time_switch()
        {
            Assert.Contains("<DefineConstants>$(DefineConstants);BAN_THU_NOI_BO</DefineConstants>", Plugin("ClaudeCAD.Plugin.csproj"));
            var ed = Plugin("Core", "Edition.cs");
            Assert.Contains("#if BAN_THU_NOI_BO\n        /// <summary>Bản thử nội bộ (branch full/ban-thu-noi-bo only): the name says so everywhere people read it.</summary>\n        public const string DisplayName = InternalBuild.Label;", ed.Replace("\r\n", "\n"));
            var act = Plugin("Sidecar", "Activation.cs").Replace("\r\n", "\n");
            Assert.Contains("#if BAN_THU_NOI_BO\n        public static string Plan => PlanLogic.PlanFull;", act);
            Assert.Contains("public static string ServiceUrl => null;", act);
            Assert.Contains("public static bool IsActivated => true;", act);
            // the internal path of Activation reads no environment variable (CLAUDECAD_ACTIVATION_URL is never used)
            var internalPart = act.Substring(act.IndexOf("#if BAN_THU_NOI_BO", StringComparison.Ordinal));
            internalPart = internalPart.Substring(0, internalPart.IndexOf("#else", StringComparison.Ordinal));
            Assert.DoesNotContain("GetEnvironmentVariable", internalPart);
            // no update: the manifest link is never read
            var upd = Plugin("Sidecar", "UpdateService.cs").Replace("\r\n", "\n");
            Assert.Contains("#if BAN_THU_NOI_BO\n                return null; // bản thử nội bộ: no automatic update", upd);
            Assert.Contains("Bản thử nội bộ không tự cập nhật.", upd);
        }

        [Fact]
        public void No_activation_service_url_on_this_branch()
        {
            var json = Src("activation", "activation.json");
            Assert.Contains("\"url\": \"\"", json);
            Assert.DoesNotContain("script.google.com", json);
        }

        [Fact]
        public void Installer_has_the_label_its_own_file_name_and_no_activation_page()
        {
            var iss = Src("installer", "ClaudeCAD.iss").Replace("\r\n", "\n");
            Assert.Contains("#define BanThuNoiBo\n", iss);
            Assert.Contains($"#define AppDisplayName \"{InternalBuild.Label}\"", iss);
            Assert.Contains("OutputBaseFilename=AgentToAutoCADFull-ThuNoiBo-Setup", iss);
            Assert.Contains("#ifdef BanThuNoiBo\n  { bản thử nội bộ: no activation page at all (nothing is requested or sent) }\n  Result := (KeyPage <> nil) and (PageID = KeyPage.ID);", iss);
            Assert.Contains("#ifdef BanThuNoiBo\n  ; never an activation service in the bản thử nội bộ, whatever activation.json says\n  #ifdef ActivationUrl\n    #undef ActivationUrl", iss);
            Assert.Contains("WelcomeLabel2=ĐÂY LÀ BẢN THỬ NỘI BỘ", iss);
            // the technical identity stays the Full edition's (a real installer installs over it later)
            Assert.Contains("AppId={{8D3C1A52-6E4B-4F0A-9C27-3B5E7A1D9F40}", iss);
            Assert.Contains("DefaultDirName={userappdata}\\Autodesk\\ApplicationPlugins\\ClaudeCAD.bundle", iss);
        }

        [Fact]
        public void CI_refuses_to_publish_and_ships_no_update_link()
        {
            var yml = Src(".github", "workflows", "build.yml");
            Assert.Contains("name: Refuse to publish the bản thử nội bộ", yml);
            Assert.Contains("if ($csproj -match 'BAN_THU_NOI_BO' -or '${{ github.ref_name }}' -eq 'full/ban-thu-noi-bo')", yml);
            Assert.Contains("&& github.ref_name != 'full/ban-thu-noi-bo'", yml);
            Assert.Contains("bundle/out/AgentToAutoCADFull-ThuNoiBo-Setup.exe", yml);
            Assert.DoesNotContain("--update-url", yml);
            // the refusal comes before the release step
            Assert.True(yml.IndexOf("name: Refuse to publish", StringComparison.Ordinal) < yml.IndexOf("uses: softprops/action-gh-release", StringComparison.Ordinal));
        }
    }
}

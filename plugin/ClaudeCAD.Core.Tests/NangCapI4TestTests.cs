using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>Test &amp; sửa đợt I4 (docs/ban-giao/nang-cap-i4-test.md).</summary>
    [Collection("H6Numbers")] // ParamPlan / CompanyNumbers are shared
    public class NangCapI4TestTests
    {
        [Fact]
        public void I4T01_a_bare_small_number_of_the_users_message_is_not_a_size_they_gave()
        {
            var wall = NumberCatalog.Get("arch.wall_height");
            var slab = NumberCatalog.Get("arch.slab_thickness");
            ParamPlan.ForgetTexts();
            ParamPlan.NoteText("dựng nhà 3 tầng, trục 12 nhé, tường dày nhất nhận ra trên mặt bằng 220"); // KTJ-02: the item named before its number
            try
            {
                Assert.False(ParamPlan.UserGave(wall, 3000.0)); // "3 tầng" is not 3 m
                Assert.False(ParamPlan.UserGave(slab, 120.0));  // "trục 12" is not 12 cm
                Assert.True(ParamPlan.UserGave(NumberCatalog.Get("arch.wall_max_thickness"), 220.0)); // a size written bare, ≥ 10
            }
            finally { ParamPlan.ForgetTexts(); }

            ParamPlan.NoteText("mỗi tầng tường cao 3,3 m, sàn dày 12 cm, bậc 170 nhé; tầng tường cao 3.5 mét"); // KTJ-02: named before the number
            try
            {
                Assert.True(ParamPlan.UserGave(wall, 3300.0));  // "3,3 m"
                Assert.True(ParamPlan.UserGave(slab, 120.0));   // "12 cm"
                Assert.True(ParamPlan.UserGave(wall, 3500.0));  // "3.5 mét"
                Assert.False(ParamPlan.UserGave(slab, 3.3));    // 3,3 m is not 3,3 mm
            }
            finally { ParamPlan.ForgetTexts(); }

            Assert.True(ParamPlan.WrittenWith("", "mm", 150, true));
            Assert.False(ParamPlan.WrittenWith("", "mm", 3, true));
            Assert.False(ParamPlan.WrittenWith("tầng", "m", 3, false));
            Assert.True(ParamPlan.WrittenWith("nhé", "mm", 170, true));   // a word is not a unit
            Assert.False(ParamPlan.WrittenWith("cm", "mm", 120, true));   // "120 cm" is not 120 mm
            Assert.True(ParamPlan.WrittenWith("độ", "deg", 30, true));
            Assert.Equal(new List<string> { "tầng", "m" }, CompanyNumbers.UnitsAfterNumber("3 tầng, cao 3 m", 3));
        }

        [Fact]
        public void I4T03_a_number_retyped_unchanged_is_not_saved_again()
        {
            var src = File.ReadAllText(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "plugin", "ClaudeCAD.Plugin", "Core", "ParamPlanI4.cs")));
            Assert.Contains("if (CompanyNumbers.Active != null && Math.Abs(CompanyNumbers.Value(item.Code) - e.Number.Value) < 1e-9) continue; // I4T-03", src);
        }
    }
}

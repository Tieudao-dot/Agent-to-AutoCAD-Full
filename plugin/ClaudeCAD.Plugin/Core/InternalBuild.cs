namespace ClaudeCAD.Plugin.Core
{
    /// <summary>
    /// BẢN THỬ NỘI BỘ (branch full/ban-thu-noi-bo only, decided 13/11/2026; never merged anywhere): an installer for the
    /// owner alone, to try 2D + 3D in AutoCAD before the Full edition has its own activation service. The plugin built
    /// with the compile-time constant BAN_THU_NOI_BO skips activation, opens every tool (plan Full) and never calls an
    /// activation service or the update link.
    ///
    /// From bản 8 (owner's decision, 02/12/2026: "tạm thời để hạn vĩnh viễn") the build has no expiry date: the owner
    /// will set a validity period for the plugin later. Because it neither expires nor asks for activation, it is for
    /// internal use only and must not be given to anyone.
    ///
    /// There is deliberately no switch at run time (file, registry, environment variable): a build without the constant
    /// cannot be turned into this one. This class is plain data so it is unit-tested.
    /// </summary>
    public static class InternalBuild
    {
        /// <summary>The name people see everywhere in this build (palette title, ⚙, self-test, Windows app list).</summary>
        public const string Label = "Agent to AutoCAD Full: BẢN THỬ NỘI BỘ nâng cấp 9";

        /// <summary>The line on the ⚙ / self-test "Kích hoạt" row.</summary>
        public const string StatusText = "bản thử nội bộ — bỏ qua kích hoạt, gói Full, không có hạn dùng";

        /// <summary>StatusText in English (the palette in English, nâng cấp đợt H9).</summary>
        public const string StatusTextEn = "internal test build — no activation, Full plan, no expiry date";
    }
}

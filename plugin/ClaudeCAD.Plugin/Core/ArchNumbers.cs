using System;
using System.Collections.Generic;
using System.Linq;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>
    /// Nâng cấp đợt I2 (02/12/2026, docs/ban-giao/nang-cap-i2.md): every default size of the 3D architecture tools a user meets
    /// (walls / storeys / slabs, doors / windows, stairs, railings, roofs, beams) in one place, like H8Numbers. The tools keep their
    /// own names (FloorPlanLogic.DefaultWallHeight…), which now read these, so no result changes. Each number also has a catalogue
    /// entry (code, name, unit, a proposed sensible range, a short description) for the company standard of đợt I to look for in a
    /// user's documents. The ranges are proposals waiting for the owner (bảng "Con số chờ chủ dự án duyệt" in the handover); the
    /// hard limits the tools refuse beyond (MinRiser, MaxWallHeight…) stay where they are and are not these ranges.
    /// </summary>
    public static class ArchNumbers
    {
        // ------------------------------------------------------------ storey, walls, slabs (build_3d_from_plan)

        /// <summary>Wall height of a storey (mm); FloorPlanLogic.DefaultWallHeight.</summary>
        public const double WallHeight = 3300;
        /// <summary>Floor slab thickness (mm); FloorPlanLogic.DefaultSlabThickness.</summary>
        public const double SlabThickness = 150;
        /// <summary>The thinnest pair of parallel lines read as a wall in plan (mm); FloorPlanLogic.DefaultMinThickness.</summary>
        public const double WallMinThickness = 50;
        /// <summary>The thickest pair of parallel lines read as a wall in plan (mm); FloorPlanLogic.DefaultMaxThickness.</summary>
        public const double WallMaxThickness = 600;

        // ------------------------------------------------------------ doors, windows

        /// <summary>Door opening height (mm); FloorPlanLogic.DefaultDoorHeight.</summary>
        public const double DoorHeight = 2200;
        /// <summary>Window sill height above the floor (mm); FloorPlanLogic.DefaultSill.</summary>
        public const double WindowSill = 900;
        /// <summary>Window opening height (mm); FloorPlanLogic.DefaultWindowHeight.</summary>
        public const double WindowHeight = 1500;
        /// <summary>Single door width (mm), block CUA-DI; LibraryBlocks "cua_di".</summary>
        public const double DoorWidth = 900;
        /// <summary>Double door width (mm), block CUA-DI-2C; "cua_di_2_canh".</summary>
        public const double DoubleDoorWidth = 1400;
        /// <summary>Sliding door width (mm), block CUA-DI-TRUOT; "cua_truot".</summary>
        public const double SlidingDoorWidth = 1800;
        /// <summary>Window width (mm), block CUA-SO; "cua_so".</summary>
        public const double WindowWidth = 1200;
        /// <summary>Wall thickness drawn by the sliding door and window blocks (mm); "cua_truot", "cua_so" Depth.</summary>
        public const double OpeningWallDepth = 220;

        // ------------------------------------------------------------ stairs (build_stair; chủ dự án chốt 13/11, bản thang 120 chốt 25/11)

        public const double StairRiser = 160;
        public const double StairTread = 280;
        public const double StairWidth = 1000;
        /// <summary>Waist (bản thang) and landing slab thickness (mm).</summary>
        public const double StairWaist = 120;
        /// <summary>Gap between the two flights of a U stair (mm).</summary>
        public const double StairGap = 100;
        /// <summary>How far the top step runs onto the upper floor (mm).</summary>
        public const double StairTopLedge = 100;
        public const double StairRailHeight = 900;
        public const double StairRailSize = 50;
        public const double StairPostSize = 50;
        /// <summary>Stair railing posts at most this far apart (mm).</summary>
        public const double StairPostSpacing = 1500;
        /// <summary>2 × riser + tread outside StairStepRuleWarnMin – Max warns; the warning names the comfortable range (mm).</summary>
        public const double StairStepRuleWarnMin = 550, StairStepRuleWarnMax = 700, StairStepRuleComfortMin = 600, StairStepRuleComfortMax = 650;
        /// <summary>More risers in one flight warns (consider an L or U stair).</summary>
        public const int StairMaxRisersPerFlight = 18;

        // ------------------------------------------------------------ railings (build_railing, đợt A)

        public const double RailingHeight = 1100;
        public const double RailingPostSpacing = 1500;
        public const double RailingRailSize = 50;
        public const double RailingPostSize = 50;
        public const double RailingBarSize = 20;
        /// <summary>The bottom rail / panel starts this far above the floor (mm).</summary>
        public const double RailingBottomGap = 100;
        public const double RailingPanelThickness = 20;

        // ------------------------------------------------------------ roofs (build_roof; chủ dự án chốt 13/11, mái dốc 120 chốt 25/11)

        public const double RoofFlatThickness = 150;
        public const double RoofSlopedThickness = 120;
        /// <summary>Roof pitch (degrees).</summary>
        public const double RoofSlopeDeg = 30;
        public const double RoofOverhang = 600;

        // ------------------------------------------------------------ beams (build_beam, đợt D)

        public const double BeamWidth = 220;
        public const double BeamHeight = 400;

        // ------------------------------------------------------------ the catalogue

        /// <summary>
        /// One catalogue entry. Test & sửa I2: read-only (fields set once in the constructor), so nothing can change a default or a
        /// range while the plugin runs; the tools read the constants above, đợt I3 reads these.
        /// </summary>
        public sealed class Item
        {
            /// <summary>Stable code ("arch.wall_height"), the key of a company standard.</summary>
            public readonly string Code;
            /// <summary>Vietnamese, as kept in a company standard; shown through Tr (ShownGroup, ShownName, ShownUnit).</summary>
            public readonly string Group, Name, Unit;
            /// <summary>Words to look for in a user's (Vietnamese) documents; not shown, not translated.</summary>
            public readonly string Description;
            public readonly double Default, Min, Max;
            /// <summary>Where the tools read it (the old name kept for them).</summary>
            public readonly string UsedIn;

            internal Item(string code, string group, string name, string unit, double def, double min, double max, string used, string desc)
            {
                Code = code; Group = group; Name = name; Unit = unit; Default = def; Min = min; Max = max; UsedIn = used; Description = desc;
            }

            /// <summary>The texts the palette shows, in the palette language (nâng cấp đợt H9).</summary>
            public string ShownGroup => L.Tr(Group);
            public string ShownName => L.Tr(Name);
            public string ShownUnit => L.Tr(Unit);
        }

        private static Item I(string code, string group, string name, string unit, double def, double min, double max, string used, string desc) =>
            new Item(code, group, name, unit, def, min, max, used, desc);

        /// <summary>Every number above with its proposed sensible range (min – max, waiting for the owner).</summary>
        public static readonly IReadOnlyList<Item> Items = Array.AsReadOnly(new[]
        {
            I("arch.wall_height", "Tầng, tường, sàn", "Chiều cao tường một tầng", "mm", WallHeight, 2700, 4500, "FloorPlanLogic.DefaultWallHeight (build_3d_from_plan)", "chiều cao tầng, chiều cao thông thủy, cao độ tầng"),
            I("arch.slab_thickness", "Tầng, tường, sàn", "Chiều dày sàn", "mm", SlabThickness, 100, 250, "FloorPlanLogic.DefaultSlabThickness (build_3d_from_plan)", "chiều dày sàn bê tông cốt thép, bản sàn"),
            I("arch.wall_min_thickness", "Tầng, tường, sàn", "Tường mỏng nhất nhận ra trên mặt bằng", "mm", WallMinThickness, 30, 100, "FloorPlanLogic.DefaultMinThickness (build_3d_from_plan)", "tường ngăn mỏng nhất, vách"),
            I("arch.wall_max_thickness", "Tầng, tường, sàn", "Tường dày nhất nhận ra trên mặt bằng", "mm", WallMaxThickness, 300, 1000, "FloorPlanLogic.DefaultMaxThickness (build_3d_from_plan)", "tường dày nhất, tường chịu lực, tường móng"),

            I("arch.door_height", "Cửa", "Chiều cao cửa đi", "mm", DoorHeight, 2000, 2700, "FloorPlanLogic.DefaultDoorHeight (build_3d_from_plan)", "chiều cao lỗ cửa đi, cao độ đỉnh cửa"),
            I("arch.window_sill", "Cửa", "Cao độ bậu cửa sổ", "mm", WindowSill, 600, 1200, "FloorPlanLogic.DefaultSill (build_3d_from_plan)", "bậu cửa sổ, chiều cao bậu tính từ sàn"),
            I("arch.window_height", "Cửa", "Chiều cao cửa sổ", "mm", WindowHeight, 1000, 2200, "FloorPlanLogic.DefaultWindowHeight (build_3d_from_plan)", "chiều cao lỗ cửa sổ"),
            I("arch.door_width", "Cửa", "Bề rộng cửa đi 1 cánh", "mm", DoorWidth, 700, 1200, "LibraryBlocks \"cua_di\" (insert_library_block)", "cửa đi một cánh, cửa phòng"),
            I("arch.double_door_width", "Cửa", "Bề rộng cửa đi 2 cánh", "mm", DoubleDoorWidth, 1200, 1800, "LibraryBlocks \"cua_di_2_canh\" (insert_library_block)", "cửa đi hai cánh, cửa chính"),
            I("arch.sliding_door_width", "Cửa", "Bề rộng cửa trượt 2 cánh", "mm", SlidingDoorWidth, 1400, 3000, "LibraryBlocks \"cua_truot\" (insert_library_block)", "cửa trượt, cửa lùa"),
            I("arch.window_width", "Cửa", "Bề rộng cửa sổ", "mm", WindowWidth, 600, 2400, "LibraryBlocks \"cua_so\" (insert_library_block)", "cửa sổ"),
            I("arch.opening_wall_depth", "Cửa", "Chiều dày tường của block cửa trượt / cửa sổ", "mm", OpeningWallDepth, 100, 300, "LibraryBlocks \"cua_truot\", \"cua_so\" Depth (insert_library_block)", "chiều dày tường bao, tường 220"),

            I("arch.stair_riser", "Cầu thang", "Chiều cao bậc", "mm", StairRiser, 150, 180, "StairLogic.DefaultRiser (build_stair)", "chiều cao cổ bậc, chiều cao bậc thang"),
            I("arch.stair_tread", "Cầu thang", "Chiều rộng bậc", "mm", StairTread, 250, 320, "StairLogic.DefaultTread (build_stair)", "chiều rộng mặt bậc, bề rộng bậc"),
            I("arch.stair_width", "Cầu thang", "Bề rộng vế thang", "mm", StairWidth, 900, 1400, "StairLogic.DefaultWidth (build_stair)", "chiều rộng vế thang, chiều rộng thang"),
            I("arch.stair_waist", "Cầu thang", "Chiều dày bản thang và chiếu nghỉ", "mm", StairWaist, 100, 180, "StairLogic.DefaultWaist (build_stair)", "bản thang, chiều dày bản thang, chiếu nghỉ"),
            I("arch.stair_gap", "Cầu thang", "Khe giữa hai vế thang chữ U", "mm", StairGap, 50, 300, "StairLogic.DefaultGap (build_stair)", "khoảng hở giữa hai vế, giếng thang"),
            I("arch.stair_top_ledge", "Cầu thang", "Đoạn bậc trên cùng chạy lên sàn trên", "mm", StairTopLedge, 50, 200, "StairLogic.TopLedge (build_stair)", "bậc trên cùng, mép sàn tầng trên"),
            I("arch.stair_rail_height", "Cầu thang", "Chiều cao tay vịn thang", "mm", StairRailHeight, 900, 1100, "StairLogic.RailHeight (build_stair)", "chiều cao tay vịn cầu thang"),
            I("arch.stair_rail_size", "Cầu thang", "Tiết diện tay vịn thang", "mm", StairRailSize, 40, 60, "StairLogic.RailSize (build_stair)", "tay vịn"),
            I("arch.stair_post_size", "Cầu thang", "Tiết diện trụ lan can thang", "mm", StairPostSize, 40, 60, "StairLogic.PostSize (build_stair)", "trụ lan can, con tiện"),
            I("arch.stair_post_spacing", "Cầu thang", "Khoảng cách trụ lan can thang (lớn nhất)", "mm", StairPostSpacing, 1000, 2000, "StairLogic.MaxPostSpacing (build_stair)", "khoảng cách trụ lan can"),

            I("arch.stair_step_rule_warn_min", "Cầu thang", "Cảnh báo khi 2 × cao bậc + rộng bậc dưới", "mm", StairStepRuleWarnMin, 540, 600, "StairLogic.Plan (cảnh báo build_stair)", "công thức bước chân 2h + b"),
            I("arch.stair_step_rule_warn_max", "Cầu thang", "Cảnh báo khi 2 × cao bậc + rộng bậc trên", "mm", StairStepRuleWarnMax, 650, 720, "StairLogic.Plan (cảnh báo build_stair)", "công thức bước chân 2h + b"),
            I("arch.stair_step_rule_comfort_min", "Cầu thang", "Bước chân thoải mái, cận dưới (ghi trong cảnh báo)", "mm", StairStepRuleComfortMin, 580, 620, "StairLogic.Plan (lời cảnh báo build_stair)", "2h + b = 600 – 650"),
            I("arch.stair_step_rule_comfort_max", "Cầu thang", "Bước chân thoải mái, cận trên (ghi trong cảnh báo)", "mm", StairStepRuleComfortMax, 630, 660, "StairLogic.Plan (lời cảnh báo build_stair)", "2h + b = 600 – 650"),
            I("arch.stair_max_risers", "Cầu thang", "Số bậc một vế quá thì cảnh báo", "bậc", StairMaxRisersPerFlight, 15, 20, "StairLogic.MaxRisersPerFlightHint (cảnh báo build_stair)", "số bậc tối đa một vế, chiếu nghỉ"),

            I("arch.railing_height", "Lan can", "Chiều cao lan can", "mm", RailingHeight, 900, 1200, "RailingLogic.DefaultHeight (build_railing)", "chiều cao lan can, lan can ban công"),
            I("arch.railing_post_spacing", "Lan can", "Khoảng cách trụ lan can", "mm", RailingPostSpacing, 1000, 2000, "RailingLogic.DefaultPostSpacing (build_railing)", "khoảng cách trụ"),
            I("arch.railing_rail_size", "Lan can", "Tiết diện tay vịn / thanh ngang", "mm", RailingRailSize, 40, 60, "RailingLogic.RailSize (build_railing)", "tay vịn lan can"),
            I("arch.railing_post_size", "Lan can", "Tiết diện trụ lan can", "mm", RailingPostSize, 40, 80, "RailingLogic.PostSize (build_railing)", "trụ lan can"),
            I("arch.railing_bar_size", "Lan can", "Tiết diện song lan can", "mm", RailingBarSize, 12, 25, "RailingLogic.BarSize (build_railing)", "song chắn, nan lan can"),
            I("arch.railing_bottom_gap", "Lan can", "Khe dưới lan can (từ sàn)", "mm", RailingBottomGap, 50, 100, "RailingLogic.BottomGap (build_railing)", "khe hở chân lan can"),
            I("arch.railing_panel_thickness", "Lan can", "Chiều dày tấm lan can (kính)", "mm", RailingPanelThickness, 10, 30, "RailingLogic.PanelThickness (build_railing)", "kính lan can, tấm lan can"),

            I("arch.roof_flat_thickness", "Mái", "Chiều dày mái bằng", "mm", RoofFlatThickness, 100, 200, "RoofLogic.DefaultFlatThickness (build_roof)", "sàn mái, mái bằng"),
            I("arch.roof_sloped_thickness", "Mái", "Chiều dày bản mái dốc", "mm", RoofSlopedThickness, 80, 150, "RoofLogic.DefaultSlopedThickness (build_roof)", "bản mái dốc, mái bê tông"),
            I("arch.roof_slope", "Mái", "Độ dốc mái", "°", RoofSlopeDeg, 15, 45, "RoofLogic.DefaultSlopeDeg (build_roof)", "độ dốc mái, góc dốc mái"),
            I("arch.roof_overhang", "Mái", "Chiều dài mái chìa", "mm", RoofOverhang, 300, 1000, "RoofLogic.DefaultOverhang (build_roof)", "mái chìa, mái đua, sênô"),

            I("arch.beam_width", "Dầm", "Bề rộng dầm", "mm", BeamWidth, 200, 400, "Solid3Logic.DefaultBeamWidth (build_beam)", "bề rộng dầm, tiết diện dầm"),
            I("arch.beam_height", "Dầm", "Chiều cao dầm", "mm", BeamHeight, 300, 800, "Solid3Logic.DefaultBeamHeight (build_beam)", "chiều cao dầm, tiết diện dầm"),
        });

        /// <summary>The catalogue entry of a code, null when there is none.</summary>
        public static Item Find(string code) => Items.FirstOrDefault(x => string.Equals(x.Code, code, StringComparison.Ordinal));
    }
}

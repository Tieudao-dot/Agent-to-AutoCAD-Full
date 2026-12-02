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
        /// <summary>
        /// Nâng cấp đợt I3: the plugin's defaults (đợt I2, approved earlier). The tools read the properties below, which give the company
        /// standard's number when the chosen standard sets it (CompanyNumbers), else these.
        /// </summary>
        public static class Defaults
        {
            // ------------------------------------------------------------ storey, walls, slabs (build_3d_from_plan)

            /// <summary>Wall height of a storey (mm); FloorPlanLogic.DefaultWallHeight.</summary>
            public const double WallHeight = 3300;
            /// <summary>Floor slab thickness (mm); FloorPlanLogic.DefaultSlabThickness.</summary>
            // nâng cấp đợt I4 (E): 150 → 120, like the skill ve-3d-kien-truc (luồng chính đề xuất 02/12/2026; chờ chủ dự án duyệt)
            public const double SlabThickness = 120;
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

            /// <summary>Wall thickness (mm) trace_image takes when the scan does not show it (đợt G5; gathered in đợt I3).</summary>
            public const double TraceWallThickness = 200;
        }

        // nâng cấp đợt I3: the numbers in use (the chosen company standard, else Defaults); read once per call by the tools
        public static double WallHeight => CompanyNumbers.Value("arch.wall_height");
        public static double SlabThickness => CompanyNumbers.Value("arch.slab_thickness");
        public static double WallMinThickness => CompanyNumbers.Value("arch.wall_min_thickness");
        public static double WallMaxThickness => CompanyNumbers.Value("arch.wall_max_thickness");
        public static double DoorHeight => CompanyNumbers.Value("arch.door_height");
        public static double WindowSill => CompanyNumbers.Value("arch.window_sill");
        public static double WindowHeight => CompanyNumbers.Value("arch.window_height");
        public static double DoorWidth => CompanyNumbers.Value("arch.door_width");
        public static double DoubleDoorWidth => CompanyNumbers.Value("arch.double_door_width");
        public static double SlidingDoorWidth => CompanyNumbers.Value("arch.sliding_door_width");
        public static double WindowWidth => CompanyNumbers.Value("arch.window_width");
        public static double OpeningWallDepth => CompanyNumbers.Value("arch.opening_wall_depth");
        public static double StairRiser => CompanyNumbers.Value("arch.stair_riser");
        public static double StairTread => CompanyNumbers.Value("arch.stair_tread");
        public static double StairWidth => CompanyNumbers.Value("arch.stair_width");
        public static double StairWaist => CompanyNumbers.Value("arch.stair_waist");
        public static double StairGap => CompanyNumbers.Value("arch.stair_gap");
        public static double StairTopLedge => CompanyNumbers.Value("arch.stair_top_ledge");
        public static double StairRailHeight => CompanyNumbers.Value("arch.stair_rail_height");
        public static double StairRailSize => CompanyNumbers.Value("arch.stair_rail_size");
        public static double StairPostSize => CompanyNumbers.Value("arch.stair_post_size");
        public static double StairPostSpacing => CompanyNumbers.Value("arch.stair_post_spacing");
        public static double StairStepRuleWarnMin => CompanyNumbers.Value("arch.stair_step_rule_warn_min");
        public static double StairStepRuleWarnMax => CompanyNumbers.Value("arch.stair_step_rule_warn_max");
        public static double StairStepRuleComfortMin => CompanyNumbers.Value("arch.stair_step_rule_comfort_min");
        public static double StairStepRuleComfortMax => CompanyNumbers.Value("arch.stair_step_rule_comfort_max");
        public static int StairMaxRisersPerFlight => (int)CompanyNumbers.Value("arch.stair_max_risers");
        public static double RailingHeight => CompanyNumbers.Value("arch.railing_height");
        public static double RailingPostSpacing => CompanyNumbers.Value("arch.railing_post_spacing");
        public static double RailingRailSize => CompanyNumbers.Value("arch.railing_rail_size");
        public static double RailingPostSize => CompanyNumbers.Value("arch.railing_post_size");
        public static double RailingBarSize => CompanyNumbers.Value("arch.railing_bar_size");
        public static double RailingBottomGap => CompanyNumbers.Value("arch.railing_bottom_gap");
        public static double RailingPanelThickness => CompanyNumbers.Value("arch.railing_panel_thickness");
        public static double RoofFlatThickness => CompanyNumbers.Value("arch.roof_flat_thickness");
        public static double RoofSlopedThickness => CompanyNumbers.Value("arch.roof_sloped_thickness");
        public static double RoofSlopeDeg => CompanyNumbers.Value("arch.roof_slope");
        public static double RoofOverhang => CompanyNumbers.Value("arch.roof_overhang");
        public static double BeamWidth => CompanyNumbers.Value("arch.beam_width");
        public static double BeamHeight => CompanyNumbers.Value("arch.beam_height");
        public static double TraceWallThickness => CompanyNumbers.Value("arch.trace_wall_thickness");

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
            I("arch.wall_height", "Tầng, tường, sàn", "Chiều cao tường một tầng", "mm", Defaults.WallHeight, 2700, 4500, "FloorPlanLogic.DefaultWallHeight (build_3d_from_plan)", "chiều cao tường, chiều cao thông thủy"), // KTJ-12: "chiều cao tầng" is arch.storey_height
            // KTJ-12: the floor-to-floor height has its own number (it was read through arch.wall_height, a different meaning)
            I("arch.storey_height", "Tầng, tường, sàn", "Chiều cao tầng (sàn tới sàn)", "mm", Defaults.WallHeight + Defaults.SlabThickness, 2800, 4750, "build_3d_from_plan storey_height (để trống: tường + sàn)", "chiều cao tầng, tầng cao, cao tầng, sàn tới sàn, cao độ tầng"),
            I("arch.slab_thickness", "Tầng, tường, sàn", "Chiều dày sàn", "mm", Defaults.SlabThickness, 100, 250, "FloorPlanLogic.DefaultSlabThickness (build_3d_from_plan)", "chiều dày sàn bê tông cốt thép, bản sàn"),
            I("arch.wall_min_thickness", "Tầng, tường, sàn", "Tường mỏng nhất nhận ra trên mặt bằng", "mm", Defaults.WallMinThickness, 30, 100, "FloorPlanLogic.DefaultMinThickness (build_3d_from_plan)", "tường ngăn mỏng nhất, vách"),
            I("arch.wall_max_thickness", "Tầng, tường, sàn", "Tường dày nhất nhận ra trên mặt bằng", "mm", Defaults.WallMaxThickness, 300, 1000, "FloorPlanLogic.DefaultMaxThickness (build_3d_from_plan)", "tường dày nhất, tường chịu lực, tường móng"),

            I("arch.door_height", "Cửa", "Chiều cao cửa đi", "mm", Defaults.DoorHeight, 2000, 2700, "FloorPlanLogic.DefaultDoorHeight (build_3d_from_plan)", "chiều cao lỗ cửa đi, cao độ đỉnh cửa"),
            I("arch.window_sill", "Cửa", "Cao độ bậu cửa sổ", "mm", Defaults.WindowSill, 600, 1200, "FloorPlanLogic.DefaultSill (build_3d_from_plan)", "bậu cửa sổ, chiều cao bậu tính từ sàn"),
            I("arch.window_height", "Cửa", "Chiều cao cửa sổ", "mm", Defaults.WindowHeight, 1000, 2200, "FloorPlanLogic.DefaultWindowHeight (build_3d_from_plan)", "chiều cao lỗ cửa sổ"),
            I("arch.door_width", "Cửa", "Bề rộng cửa đi 1 cánh", "mm", Defaults.DoorWidth, 700, 1200, "LibraryBlocks \"cua_di\" (insert_library_block)", "cửa đi một cánh, cửa phòng"),
            I("arch.double_door_width", "Cửa", "Bề rộng cửa đi 2 cánh", "mm", Defaults.DoubleDoorWidth, 1200, 1800, "LibraryBlocks \"cua_di_2_canh\" (insert_library_block)", "cửa đi hai cánh, cửa chính"),
            I("arch.sliding_door_width", "Cửa", "Bề rộng cửa trượt 2 cánh", "mm", Defaults.SlidingDoorWidth, 1400, 3000, "LibraryBlocks \"cua_truot\" (insert_library_block)", "cửa trượt, cửa lùa"),
            I("arch.window_width", "Cửa", "Bề rộng cửa sổ", "mm", Defaults.WindowWidth, 600, 2400, "LibraryBlocks \"cua_so\" (insert_library_block)", "cửa sổ"),
            I("arch.opening_wall_depth", "Cửa", "Chiều dày tường của block cửa trượt / cửa sổ", "mm", Defaults.OpeningWallDepth, 100, 300, "LibraryBlocks \"cua_truot\", \"cua_so\" Depth (insert_library_block)", "chiều dày tường bao, tường 220"),

            I("arch.stair_riser", "Cầu thang", "Chiều cao bậc", "mm", Defaults.StairRiser, 150, 180, "StairLogic.DefaultRiser (build_stair)", "chiều cao cổ bậc, chiều cao bậc thang"),
            I("arch.stair_tread", "Cầu thang", "Chiều rộng bậc", "mm", Defaults.StairTread, 250, 320, "StairLogic.DefaultTread (build_stair)", "chiều rộng mặt bậc, bề rộng bậc"),
            I("arch.stair_width", "Cầu thang", "Bề rộng vế thang", "mm", Defaults.StairWidth, 900, 1400, "StairLogic.DefaultWidth (build_stair)", "chiều rộng vế thang, chiều rộng thang"),
            I("arch.stair_waist", "Cầu thang", "Chiều dày bản thang và chiếu nghỉ", "mm", Defaults.StairWaist, 100, 180, "StairLogic.DefaultWaist (build_stair)", "bản thang, chiều dày bản thang, chiếu nghỉ"),
            I("arch.stair_gap", "Cầu thang", "Khe giữa hai vế thang chữ U", "mm", Defaults.StairGap, 50, 300, "StairLogic.DefaultGap (build_stair)", "khoảng hở giữa hai vế, giếng thang"),
            I("arch.stair_top_ledge", "Cầu thang", "Đoạn bậc trên cùng chạy lên sàn trên", "mm", Defaults.StairTopLedge, 50, 200, "StairLogic.TopLedge (build_stair)", "bậc trên cùng, mép sàn tầng trên"),
            I("arch.stair_rail_height", "Cầu thang", "Chiều cao tay vịn thang", "mm", Defaults.StairRailHeight, 900, 1100, "StairLogic.RailHeight (build_stair)", "chiều cao tay vịn cầu thang"),
            I("arch.stair_rail_size", "Cầu thang", "Tiết diện tay vịn thang", "mm", Defaults.StairRailSize, 40, 60, "StairLogic.RailSize (build_stair)", "tay vịn"),
            I("arch.stair_post_size", "Cầu thang", "Tiết diện trụ lan can thang", "mm", Defaults.StairPostSize, 40, 60, "StairLogic.PostSize (build_stair)", "trụ lan can, con tiện"),
            I("arch.stair_post_spacing", "Cầu thang", "Khoảng cách trụ lan can thang (lớn nhất)", "mm", Defaults.StairPostSpacing, 1000, 2000, "StairLogic.MaxPostSpacing (build_stair)", "khoảng cách trụ lan can"),

            I("arch.stair_step_rule_warn_min", "Cầu thang", "Cảnh báo khi 2 × cao bậc + rộng bậc dưới", "mm", Defaults.StairStepRuleWarnMin, 540, 600, "StairLogic.Plan (cảnh báo build_stair)", "công thức bước chân 2h + b"),
            I("arch.stair_step_rule_warn_max", "Cầu thang", "Cảnh báo khi 2 × cao bậc + rộng bậc trên", "mm", Defaults.StairStepRuleWarnMax, 650, 720, "StairLogic.Plan (cảnh báo build_stair)", "công thức bước chân 2h + b"),
            I("arch.stair_step_rule_comfort_min", "Cầu thang", "Bước chân thoải mái, cận dưới (ghi trong cảnh báo)", "mm", Defaults.StairStepRuleComfortMin, 580, 620, "StairLogic.Plan (lời cảnh báo build_stair)", "2h + b = 600 – 650"),
            I("arch.stair_step_rule_comfort_max", "Cầu thang", "Bước chân thoải mái, cận trên (ghi trong cảnh báo)", "mm", Defaults.StairStepRuleComfortMax, 630, 660, "StairLogic.Plan (lời cảnh báo build_stair)", "2h + b = 600 – 650"),
            I("arch.stair_max_risers", "Cầu thang", "Số bậc một vế quá thì cảnh báo", "bậc", Defaults.StairMaxRisersPerFlight, 15, 20, "StairLogic.MaxRisersPerFlightHint (cảnh báo build_stair)", "số bậc tối đa một vế, chiếu nghỉ"),

            I("arch.railing_height", "Lan can", "Chiều cao lan can", "mm", Defaults.RailingHeight, 900, 1200, "RailingLogic.DefaultHeight (build_railing)", "chiều cao lan can, lan can ban công"),
            I("arch.railing_post_spacing", "Lan can", "Khoảng cách trụ lan can", "mm", Defaults.RailingPostSpacing, 1000, 2000, "RailingLogic.DefaultPostSpacing (build_railing)", "khoảng cách trụ"),
            I("arch.railing_rail_size", "Lan can", "Tiết diện tay vịn / thanh ngang", "mm", Defaults.RailingRailSize, 40, 60, "RailingLogic.RailSize (build_railing)", "tay vịn lan can"),
            I("arch.railing_post_size", "Lan can", "Tiết diện trụ lan can", "mm", Defaults.RailingPostSize, 40, 80, "RailingLogic.PostSize (build_railing)", "trụ lan can"),
            I("arch.railing_bar_size", "Lan can", "Tiết diện song lan can", "mm", Defaults.RailingBarSize, 12, 25, "RailingLogic.BarSize (build_railing)", "song chắn, nan lan can"),
            I("arch.railing_bottom_gap", "Lan can", "Khe dưới lan can (từ sàn)", "mm", Defaults.RailingBottomGap, 50, 100, "RailingLogic.BottomGap (build_railing)", "khe hở chân lan can"),
            I("arch.railing_panel_thickness", "Lan can", "Chiều dày tấm lan can (kính)", "mm", Defaults.RailingPanelThickness, 10, 30, "RailingLogic.PanelThickness (build_railing)", "kính lan can, tấm lan can"),

            I("arch.roof_flat_thickness", "Mái", "Chiều dày mái bằng", "mm", Defaults.RoofFlatThickness, 100, 200, "RoofLogic.DefaultFlatThickness (build_roof)", "sàn mái, mái bằng"),
            I("arch.roof_sloped_thickness", "Mái", "Chiều dày bản mái dốc", "mm", Defaults.RoofSlopedThickness, 80, 150, "RoofLogic.DefaultSlopedThickness (build_roof)", "bản mái dốc, mái bê tông"),
            I("arch.roof_slope", "Mái", "Độ dốc mái", "°", Defaults.RoofSlopeDeg, 15, 45, "RoofLogic.DefaultSlopeDeg (build_roof)", "độ dốc mái, góc dốc mái"),
            I("arch.roof_overhang", "Mái", "Chiều dài mái chìa", "mm", Defaults.RoofOverhang, 300, 1000, "RoofLogic.DefaultOverhang (build_roof)", "mái chìa, mái đua, sênô"),

            I("arch.beam_width", "Dầm", "Bề rộng dầm", "mm", Defaults.BeamWidth, 200, 400, "Solid3Logic.DefaultBeamWidth (build_beam)", "bề rộng dầm, tiết diện dầm"),
            I("arch.beam_height", "Dầm", "Chiều cao dầm", "mm", Defaults.BeamHeight, 300, 800, "Solid3Logic.DefaultBeamHeight (build_beam)", "chiều cao dầm, tiết diện dầm"),

            // nâng cấp đợt I3: the wall thickness trace_image takes when the scan does not show it (đợt G5)
            I("arch.trace_wall_thickness", "Tầng, tường, sàn", "Dày tường khi vẽ lại từ ảnh (ảnh không cho thấy)", "mm", Defaults.TraceWallThickness, 100, 400, "TraceNumbers.DefaultWallMm (trace_image)", "chiều dày tường, tường 200, tường 220"),
        });

        // ------------------------------------------------------------ nâng cấp đợt I3: into the company standard (NumberCatalog)

        /// <summary>The parameters that set a number in one call (tool:param): given, the user's number wins.</summary>
        private static readonly Dictionary<string, string> ParamsOf = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["arch.wall_height"] = "build_3d_from_plan:wall_height", ["arch.storey_height"] = "build_3d_from_plan:storey_height", // KTJ-12: two numbers
            ["arch.slab_thickness"] = "build_3d_from_plan:slab_thickness",
            ["arch.wall_min_thickness"] = "build_3d_from_plan:min_thickness",
            ["arch.wall_max_thickness"] = "build_3d_from_plan:max_thickness",
            ["arch.door_height"] = "build_3d_from_plan:door_height",
            ["arch.window_sill"] = "build_3d_from_plan:window_sill",
            ["arch.window_height"] = "build_3d_from_plan:window_height",
            ["arch.door_width"] = "insert_library_block:width", ["arch.double_door_width"] = "insert_library_block:width",
            ["arch.sliding_door_width"] = "insert_library_block:width", ["arch.window_width"] = "insert_library_block:width",
            ["arch.opening_wall_depth"] = "insert_library_block:depth",
            ["arch.stair_riser"] = "build_stair:riser", ["arch.stair_tread"] = "build_stair:tread", ["arch.stair_width"] = "build_stair:width",
            ["arch.stair_waist"] = "build_stair:waist", ["arch.stair_gap"] = "build_stair:gap",
            ["arch.railing_height"] = "build_railing:height", ["arch.railing_post_spacing"] = "build_railing:post_spacing",
            ["arch.roof_flat_thickness"] = "build_roof:thickness", ["arch.roof_sloped_thickness"] = "build_roof:thickness",
            ["arch.roof_slope"] = "build_roof:slope", ["arch.roof_overhang"] = "build_roof:overhang",
            ["arch.beam_width"] = "build_beam:width", ["arch.beam_height"] = "build_beam:height",
        };

        /// <summary>The tools' own hard limits (a saved number beyond them would make the tool refuse); the rest: I1's rule.</summary>
        private static readonly Dictionary<string, (double min, double max)> LimitsOf = new Dictionary<string, (double, double)>(StringComparer.Ordinal)
        {
            ["arch.wall_height"] = (FloorPlanLogic.MinWallHeight, FloorPlanLogic.MaxWallHeight),
            ["arch.door_width"] = (500, 1500), ["arch.double_door_width"] = (1000, 3000), ["arch.sliding_door_width"] = (1000, 4000),
            ["arch.window_width"] = (300, 4000), ["arch.opening_wall_depth"] = (100, 400),
            ["arch.stair_riser"] = (StairLogic.MinRiser, StairLogic.MaxRiser), ["arch.stair_tread"] = (StairLogic.MinTread, StairLogic.MaxTread),
            ["arch.stair_width"] = (StairLogic.MinWidth, StairLogic.MaxWidth), ["arch.stair_waist"] = (StairLogic.MinWaist, StairLogic.MaxWaist),
            ["arch.railing_height"] = (RailingLogic.MinHeight, RailingLogic.MaxHeight),
            ["arch.railing_post_spacing"] = (RailingLogic.MinPostSpacing, RailingLogic.MaxPostSpacing),
            ["arch.roof_flat_thickness"] = (RoofLogic.MinThickness, RoofLogic.MaxThickness), ["arch.roof_sloped_thickness"] = (RoofLogic.MinThickness, RoofLogic.MaxThickness),
            ["arch.roof_slope"] = (RoofLogic.MinSlopeDeg, RoofLogic.MaxSlopeDeg),
        };

        /// <summary>Recognition thresholds, not sizes a document gives: typed by the user only (người rà I2 góp ý, luồng chính chốt 02/12).</summary>
        private static readonly HashSet<string> UserOnly = new HashSet<string>(StringComparer.Ordinal) { "arch.wall_min_thickness", "arch.wall_max_thickness" };

        private static readonly System.Text.RegularExpressions.Regex ToolName = new System.Text.RegularExpressions.Regex(@"\b(build_[a-z0-9_]+|insert_library_block|trace_image)\b");

        /// <summary>The company-standard item of an entry (group "arch", the same code, default, range; tools from UsedIn).</summary>
        internal static NumberItem ToNumberItem(this Item a)
        {
            var tools = ToolName.Matches(a.UsedIn).Cast<System.Text.RegularExpressions.Match>().Select(m => m.Value).Distinct().ToArray();
            var item = new NumberItem
            {
                Group = NumberCatalog.Arch, Code = a.Code, NameVi = a.Name, NameEn = L.English(a.Name) ?? a.Name,
                Unit = a.Unit == "°" ? "deg" : a.Unit == "bậc" ? "count" : a.Unit, Integer = a.Unit == "bậc",
                Default = a.Default, Min = a.Min, Max = a.Max, Tools = tools,
                Hint = a.Group + ": " + a.Description, NoDocument = UserOnly.Contains(a.Code),
                // Sửa KTI-17: no standard behind these defaults (stairs / roofs approved 13/11/2026, stair / sloped roof slabs 120 on 25/11/2026)
                Standard = "",
            };
            if (ParamsOf.TryGetValue(a.Code, out var ps)) item.Params = ps.Split(' ');
            if (LimitsOf.TryGetValue(a.Code, out var lim)) { item.LimitMin = lim.min; item.LimitMax = lim.max; }
            return item;
        }

        /// <summary>The catalogue entry of a code, null when there is none.</summary>
        public static Item Find(string code) => Items.FirstOrDefault(x => string.Equals(x.Code, code, StringComparison.Ordinal));
    }
}

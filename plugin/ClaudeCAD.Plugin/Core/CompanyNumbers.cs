using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>
    /// Nâng cấp đợt I1: the ordinary numbers of "bộ chuẩn công ty học số từ tài liệu" (company_numbers), one place each
    /// (docs/ban-giao/nang-cap-i1.md, "Con số chờ chủ dự án duyệt"). The reasonable range of each item is in the catalog.
    /// </summary>
    public static class I1Numbers
    {
        /// <summary>Most characters of a document sent to Claude in one read (a longer one: read it by pages).</summary>
        public const int MaxDocumentChars = 60000;
        /// <summary>Most pages / sheets read from one document in one call.</summary>
        public const int MaxPages = 60;
        /// <summary>Largest document read (MB).</summary>
        public const int MaxDocumentMb = 30;
        /// <summary>Test & sửa I1: the most one part of a document (a Word / Excel part, a PDF stream) may unpack to (MB).</summary>
        public const int MaxUnpackedMb = 200;
        /// <summary>Sửa KTI-34e: the longest a PDF may take to be scanned for its objects (seconds); longer: refused plainly.</summary>
        public const int PdfScanSeconds = 20;
        /// <summary>A PDF page with fewer characters of text than this is taken as a scan (read it from its picture).</summary>
        public const int ScanPageChars = 10;
        /// <summary>Most proposals in one review card.</summary>
        public const int MaxProposals = 200;
        /// <summary>Most PDF pages made into pictures for Claude in one call (a scan).</summary>
        public const int MaxScanPages = 5;
        /// <summary>
        /// Test & sửa I1: the hard limits of every item are its reasonable range widened this many times (half the lowest, twice the
        /// highest): a number beyond them is never saved nor used (chờ chủ dự án duyệt).
        /// </summary>
        public const double HardLimitFactor = 2;
        /// <summary>Internal: a review card not saved within this many hours is forgotten.</summary>
        public const int DraftKeepHours = 24;
        /// <summary>Sửa KTI phần I1 (KTI-12): a quote has at least this many characters (letters and the number), as a typed one (I3T-01).</summary>
        public const int MinQuoteChars = 4;
        /// <summary>Sửa KTI phần I1 (KTI-04): a page longer than one read is sent in parts of this many characters ("tr. 1 (phần 2)").</summary>
        public const int PagePartChars = 30000;
        /// <summary>Sửa KTI phần I1 (KTI-34g): documents whose text is kept to check quotes (the oldest goes first).</summary>
        public const int KeptDocuments = 8;
        /// <summary>Sửa KTI phần I1 (KTI-34h): the largest company standard file import reads (KB).</summary>
        public const int MaxImportKb = 2048;
    }

    /// <summary>Nâng cấp đợt I1: one number a company may set (its code, names, unit, reasonable range, the plugin's default).</summary>
    public sealed class NumberItem
    {
        // Test & sửa I1: set once, before NumberCatalog.Register; after it every setter refuses, so nothing can change a default,
        // a range or a unit while the plugin runs (the tools read these through CompanyNumbers.Value)
        private bool _frozen;
        private string _code = "", _nameVi = "", _nameEn = "", _group = "", _unit = "mm", _hint = "", _standard = "";
        private double _min, _max, _default;
        private bool _integer;
        private string[] _tools = new string[0];
        // nâng cấp đợt I3: hard limits of a tool (NaN = from the range), numbers read only from the user, the tool parameters
        private double _limitMin = double.NaN, _limitMax = double.NaN;
        private bool _noDocument;
        private string[] _params = new string[0];
        private T Set<T>(T v) { if (_frozen) throw new InvalidOperationException("number item " + _code + " is registered: it cannot change"); return v; }
        internal void Freeze() { _tools = (string[])_tools.Clone(); _params = (string[])_params.Clone(); _frozen = true; }

        public string Code { get => _code; set => _code = Set(value ?? ""); }
        public string NameVi { get => _nameVi; set => _nameVi = Set(value ?? ""); }
        public string NameEn { get => _nameEn; set => _nameEn = Set(value ?? ""); }
        public string Group { get => _group; set => _group = Set(value ?? ""); }
        /// <summary>mm, m, %, d (× bar diameter), x (× pipe size), scale (1 : n), count.</summary>
        public string Unit { get => _unit; set => _unit = Set(value ?? ""); }
        public double Min { get => _min; set => _min = Set(value); }
        public double Max { get => _max; set => _max = Set(value); }
        public double Default { get => _default; set => _default = Set(value); }
        /// <summary>The tools that use it (a plan sees the item when it has one of them). A copy: the item's own list cannot change.</summary>
        public string[] Tools { get => (string[])_tools.Clone(); set => _tools = Set(value ?? new string[0]); }
        /// <summary>What to look for in a document (English for Claude, with the Vietnamese words a document uses).</summary>
        public string Hint { get => _hint; set => _hint = Set(value ?? ""); }
        /// <summary>The standard / approval the plugin's default follows ("" when none).</summary>
        public string Standard { get => _standard; set => _standard = Set(value ?? ""); }
        public bool Integer { get => _integer; set => _integer = Set(value); }
        /// <summary>
        /// Nâng cấp đợt I3: the hard limits when the tool has its own (a stair riser 100 – 250 mm: build_stair refuses beyond them);
        /// NaN: half the lowest / twice the highest reasonable value (I1).
        /// </summary>
        public double LimitMin { get => _limitMin; set => _limitMin = Set(value); }
        public double LimitMax { get => _limitMax; set => _limitMax = Set(value); }
        /// <summary>Nâng cấp đợt I3: never read from a document, only typed by the user (a recognition threshold, not a size a document gives).</summary>
        public bool NoDocument { get => _noDocument; set => _noDocument = Set(value); }
        /// <summary>
        /// Nâng cấp đợt I3: the tool parameters that set this number in one call ("build_stair:riser"): given, the user's number is
        /// used; left out, this item's value is (parameter_plan and the "numbers used" of a result tell which). A copy.
        /// </summary>
        public string[] Params { get => (string[])_params.Clone(); set => _params = Set(value ?? new string[0]); }
        public bool InRange(double v) => v >= Min - 1e-9 && v <= Max + 1e-9;
        /// <summary>
        /// Test & sửa I1: the plugin's hard limits. A number outside the reasonable range may still be saved when the user ticks it,
        /// but never beyond half the lowest / twice the highest reasonable value (a contour interval of 0.0001 m or "every 0-th
        /// contour" would stall or break the tool). Beyond these the card refuses to save it and the tools keep the default.
        /// </summary>
        // KTI-32: a count (số bậc) is a whole number, so its limits are too ("8 – 40", not "7.5 – 40")
        public double HardMin => !double.IsNaN(LimitMin) ? LimitMin : Unit == "count" ? Math.Ceiling(Min / I1Numbers.HardLimitFactor) : Min / I1Numbers.HardLimitFactor;
        public double HardMax => !double.IsNaN(LimitMax) ? LimitMax : Unit == "count" ? Math.Floor(Max * I1Numbers.HardLimitFactor) : Max * I1Numbers.HardLimitFactor;
        public bool WithinHardLimits(double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return false;
            if (Integer) v = Math.Round(v);
            if (Integer && v < 1) return false;
            return v >= HardMin - 1e-9 && v <= HardMax + 1e-9 && (v > 0 || Min <= 0);
        }
    }

    /// <summary>Nâng cấp đợt I1: a number saved in a company standard, with where it was read.</summary>
    public sealed class NumberValue
    {
        public double Value;
        /// <summary>As the document wrote it ("3 cm", "1,5%"); empty when typed by the user.</summary>
        public string Original = "";
        public string File = "", Page = "", Quote = "";
        public bool FromImage, EditedByUser;
        public string SavedAt = "";
        /// <summary>
        /// Sửa KTI phần I1: imported for tools this machine / work mode did not have, so the user never saw it on a card: kept, never used,
        /// until a review card shows it where the tool exists and the user presses Lưu (company_numbers review_pending).
        /// </summary>
        public bool Pending;
        /// <summary>Sửa KTI phần I1 (KTI-29): the file it was imported from and when ("abc.json, 2026-12-02"); empty when read here.</summary>
        public string ImportedFrom = "";
    }

    /// <summary>Nâng cấp đợt I1 (for I3: "kế hoạch thông số + nguồn"): a number and where it comes from.</summary>
    public sealed class NumberSource
    {
        public string Code = "", Unit = "";
        public double Value;
        /// <summary>"plugin_default" or "company_standard".</summary>
        public string Kind = "plugin_default";
        public string Standard = "", File = "", Page = "", Quote = "";
        public bool FromImage, EditedByUser;
        /// <summary>KTI-29: "file, date" of an imported number (made on another machine), else empty.</summary>
        public string ImportedFrom = "";
        /// <summary>For a default: the standard / approval it follows.</summary>
        public string Note = "";
    }

    /// <summary>Nâng cấp đợt I1: the catalog of numbers a company standard may set. I3 adds the 3D architecture group with <see cref="Register"/>.</summary>
    public static class NumberCatalog
    {
        public const string Structure = "structure", Mep = "mep", Infra = "infra", Arch = "arch";
        private static readonly List<NumberItem> _items = new List<NumberItem>();
        private static readonly Dictionary<string, NumberItem> _byCode = new Dictionary<string, NumberItem>(StringComparer.Ordinal);
        public static readonly Dictionary<string, (string vi, string en)> GroupNames = new Dictionary<string, (string, string)>(StringComparer.Ordinal)
        {
            [Structure] = ("Kết cấu", "Structure"), [Mep] = ("Ống MEP", "MEP pipes"), [Infra] = ("Hạ tầng", "Infrastructure"),
            [Arch] = ("Kiến trúc 3D", "3D architecture"), // nâng cấp đợt I3
        };

        public static IReadOnlyList<NumberItem> Items => _items.AsReadOnly(); // Test & sửa I1: a cast back to List cannot add or remove

        public static void Register(NumberItem item)
        {
            if (item == null || string.IsNullOrWhiteSpace(item.Code)) throw new ArgumentException("number item without a code");
            if (_byCode.ContainsKey(item.Code)) throw new ArgumentException("number item registered twice: " + item.Code);
            if (!(item.Min <= item.Default && item.Default <= item.Max)) throw new ArgumentException("default outside the range: " + item.Code);
            item.Freeze();
            _items.Add(item);
            _byCode[item.Code] = item;
        }

        public static NumberItem Find(string code) => code != null && _byCode.TryGetValue(code.Trim(), out var i) ? i : null;

        public static NumberItem Get(string code) => Find(code) ?? throw new KeyNotFoundException("no number item " + code);

        /// <summary>The items a plan sees: those used by a tool of the plan.</summary>
        public static List<NumberItem> ForPlan(string plan) => _items.Where(i => i.Tools.Any(t => PlanLogic.Allowed(plan, t))).ToList();

        public static bool Visible(NumberItem i, string plan) => i.Tools.Any(t => PlanLogic.Allowed(plan, t));

        private static void Add(string group, string code, string vi, string en, string unit, double def, double min, double max, string tools, string hint, string standard = "", bool integer = false) =>
            Register(new NumberItem
            {
                Group = group, Code = code, NameVi = vi, NameEn = en, Unit = unit, Default = def, Min = min, Max = max,
                Tools = tools.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries), Hint = hint, Standard = standard, Integer = integer,
                Params = ParamsOf.TryGetValue(code, out var ps) ? ps.Split(' ') : new string[0],
            });

        /// <summary>
        /// Nâng cấp đợt I3: the tool parameter that replaces each number for one call ("tool:param"); the parameter plan and the
        /// "numbers used" list of a result tell from it whether the call gave the number or the tool took its default.
        /// A number without one is always the standard's / the default (a rule, e.g. the concrete cover).
        /// </summary>
        private static readonly Dictionary<string, string> ParamsOf = new Dictionary<string, string>
        {
            ["s.anchor"] = "draw_rebar:anchor", ["s.lap_column"] = "draw_rebar:lap",
            ["s.stirrup_end_spacing"] = "draw_rebar:stirrup", ["s.stirrup_mid_spacing"] = "draw_rebar:stirrup_middle",
            ["s.tie_spacing"] = "draw_rebar:tie", ["s.slab_bar_spacing"] = "draw_rebar:bars_x",
            ["s.pad_size"] = "build_footing:size", ["s.pad_height"] = "build_footing:height",
            ["s.strip_width"] = "build_footing:width", ["s.strip_height"] = "build_footing:height",
            ["m.drain_slope"] = "draw_mep:slope", ["m.pipe_bend"] = "draw_mep:bend_radius", ["m.duct_bend"] = "draw_mep:bend_radius",
            ["m.size_supply_branch"] = "draw_mep:diameter", ["m.size_supply_main"] = "draw_mep:diameter", ["m.size_drain_floor"] = "draw_mep:diameter",
            ["m.size_drain_wc"] = "draw_mep:diameter", ["m.size_vent"] = "draw_mep:diameter",
            ["m.top_below_beam"] = "draw_mep:elevation", ["m.top_below_slab"] = "draw_mep:elevation", ["m.clearance"] = "mep_report:clearance",
            ["t.profile_scale_h"] = "terrain:scale_h", ["t.profile_scale_v"] = "terrain:scale_v", ["t.cross_scale"] = "terrain:scale_cross",
            ["t.plan_scale"] = "terrain:scale", ["t.stake_detail"] = "terrain:step", ["t.cross_half_width"] = "terrain:half_width",
            ["t.contour_500"] = "terrain:interval", ["t.contour_1000"] = "terrain:interval", ["t.contour_2000"] = "terrain:interval", ["t.major_every"] = "terrain:major_every", ["t.datum_margin"] = "terrain:datum",
        };

        static NumberCatalog()
        {
            const string rebar = "draw_rebar rebar_schedule", footing = "build_footing", mep = "draw_mep mep_report", terrain = "terrain";
            // Sửa KTI-17: Standard = only what the customer may read (a standard's name); the approvals stay here: H8 numbers approved 26/11/2026 (TCVN 5574),
            // H7 26/11/2026 (the engineer checks the TCVN in force), H6 26/11/2026; sample sizes "cỡ mẫu, kỹ sư quyết" 26/11; clear gaps 27/11
            const string h8 = "TCVN 5574";
            // ---- structure (H8Numbers): defaults approved 26/11 / 27/11
            Add(Structure, "s.cover_slab", "Lớp bê tông bảo vệ sàn", "Concrete cover, slab", "mm", 20, 10, 50, rebar, "lớp bê tông bảo vệ cốt thép sàn / bản (concrete cover of slab bars)", h8);
            Add(Structure, "s.cover_beam", "Lớp bê tông bảo vệ dầm", "Concrete cover, beam", "mm", 25, 15, 60, rebar, "lớp bê tông bảo vệ cốt thép dầm (concrete cover of beam bars)", h8);
            Add(Structure, "s.cover_column", "Lớp bê tông bảo vệ cột", "Concrete cover, column", "mm", 25, 15, 60, rebar, "lớp bê tông bảo vệ cốt thép cột", h8);
            Add(Structure, "s.cover_footing_lean", "Lớp bảo vệ móng có bê tông lót", "Cover, footing on lean concrete", "mm", 40, 25, 100, rebar + " " + footing, "lớp bảo vệ cốt thép móng khi có lớp bê tông lót", h8);
            Add(Structure, "s.cover_footing_nolean", "Lớp bảo vệ móng không có bê tông lót", "Cover, footing without lean concrete", "mm", 70, 40, 150, rebar + " " + footing, "lớp bảo vệ cốt thép móng khi không có bê tông lót", h8);
            Add(Structure, "s.anchor", "Chiều dài neo thép", "Anchorage length", "d", 30, 15, 80, rebar, "chiều dài neo cốt thép, viết như 30d / 30Ø (anchorage length × bar diameter)", h8);
            Add(Structure, "s.lap_beam_slab", "Nối chồng thép dầm, sàn", "Lap length, beams and slabs", "d", 40, 20, 80, rebar, "chiều dài nối chồng (nối buộc) cốt thép dầm, sàn, viết như 40d", h8);
            Add(Structure, "s.lap_column", "Nối chồng thép cột", "Lap length, columns", "d", 35, 20, 80, rebar, "chiều dài nối chồng cốt thép cột, viết như 35d", h8);
            Add(Structure, "s.ribbed_bend", "Đoạn bẻ L thép gân", "L bend of ribbed bars", "d", 10, 4, 20, rebar, "đoạn bẻ móc / bẻ L ở đầu thanh thép gân (CB400), viết như 10d", h8);
            Add(Structure, "s.plain_hook", "Móc 180° thép trơn (cộng vào chiều dài)", "180° hook of plain bars (added length)", "d", 6.25, 3, 15, rebar, "chiều dài móc 180° (móc tròn) thép trơn CB240, thường 6,25d", "");
            Add(Structure, "s.stirrup_hook", "Móc đai 135° (đoạn thẳng)", "Stirrup 135° hook (straight)", "d", 6, 4, 15, rebar, "đoạn thẳng móc đai 135°, viết như 6d hoặc 10d", h8);
            Add(Structure, "s.stirrup_hook_min", "Móc đai 135°, ngắn nhất", "Stirrup hook, least length", "mm", 75, 40, 150, rebar, "đoạn thẳng móc đai ít nhất (mm), vd 75 mm", h8);
            Add(Structure, "s.stock_length", "Chiều dài cây thép", "Stock bar length", "mm", 11700, 6000, 12000, rebar, "chiều dài một cây thép thương phẩm (11,7 m)", h8);
            Add(Structure, "s.first_stirrup", "Đai đầu tiên cách mép gối", "First stirrup from the support", "mm", 50, 20, 150, rebar, "khoảng cách đai đầu tiên tới mép cột / gối", "");
            Add(Structure, "s.stirrup_end_spacing", "Bước đai đoạn đầu dầm", "Stirrup spacing near supports", "mm", 150, 50, 300, rebar, "bước đai (khoảng cách đai) ở đoạn gần gối dầm, vd Ø6a150", "");
            Add(Structure, "s.stirrup_mid_spacing", "Bước đai đoạn giữa dầm", "Stirrup spacing at mid span", "mm", 200, 100, 400, rebar, "bước đai ở đoạn giữa nhịp dầm, vd Ø6a200", "");
            Add(Structure, "s.tie_spacing", "Bước đai cột", "Column tie spacing", "mm", 200, 50, 400, rebar, "bước đai cột", "");
            Add(Structure, "s.slab_bar_spacing", "Bước thép sàn mẫu", "Sample slab bar spacing", "mm", 200, 70, 400, rebar, "khoảng cách thép sàn khi bản vẽ không ghi, vd Ø8a200", "");
            Add(Structure, "s.clear_bottom", "Khe hở thép dưới dầm", "Clear gap, bottom beam bars", "mm", 25, 10, 60, rebar, "khoảng hở thông thủy giữa hai thanh thép dưới của dầm (lấy max(d, số này))", "TCVN 5574:2018");
            Add(Structure, "s.clear_top", "Khe hở thép trên dầm", "Clear gap, top beam bars", "mm", 30, 10, 60, rebar, "khoảng hở thông thủy giữa hai thanh thép trên của dầm", "TCVN 5574:2018");
            Add(Structure, "s.clear_column", "Khe hở thép dọc cột", "Clear gap, column bars", "mm", 50, 20, 100, rebar, "khoảng hở thông thủy giữa hai thanh thép dọc cột", "TCVN 5574");
            Add(Structure, "s.pad_size", "Móng đơn mẫu: cạnh", "Sample pad footing: side", "mm", 1200, 500, 5000, footing, "cạnh móng đơn khi không ghi kích thước", "");
            Add(Structure, "s.pad_height", "Móng đơn mẫu: chiều cao", "Sample pad footing: height", "mm", 350, 200, 1500, footing, "chiều cao móng đơn khi không ghi", "");
            Add(Structure, "s.strip_width", "Móng băng mẫu: bề rộng", "Sample strip footing: width", "mm", 1000, 400, 4000, footing, "bề rộng móng băng khi không ghi", "");
            Add(Structure, "s.strip_height", "Móng băng mẫu: chiều cao bản", "Sample strip footing: height", "mm", 300, 200, 1500, footing, "chiều cao bản móng băng khi không ghi", "");
            Add(Structure, "s.lean_thickness", "Bê tông lót móng: dày", "Lean concrete thickness", "mm", 100, 50, 200, footing, "chiều dày lớp bê tông lót móng", "");
            Add(Structure, "s.lean_margin", "Bê tông lót móng: rộng hơn móng mỗi bên", "Lean concrete margin", "mm", 100, 0, 300, footing, "bê tông lót rộng hơn đáy móng mỗi bên", "");

            // ---- MEP (H7Numbers): defaults approved 26/11
            const string h7 = "";
            Add(Mep, "m.drain_slope", "Độ dốc ống thoát mặc định", "Default drain slope", "%", 2, 0.3, 10, mep, "độ dốc ống thoát nước (i = 2%)", h7);
            Add(Mep, "m.min_slope_50", "Độ dốc nhỏ nhất ống thoát D50–D90", "Least drain slope, D50–D90", "%", 2.5, 0.3, 10, mep, "độ dốc tối thiểu ống thoát cỡ nhỏ (D50, D60, D75, D90)", h7);
            Add(Mep, "m.min_slope_100", "Độ dốc nhỏ nhất ống thoát D100–D110", "Least drain slope, D100–D110", "%", 1.2, 0.3, 10, mep, "độ dốc tối thiểu ống thoát D100 / D110", h7);
            Add(Mep, "m.min_slope_125", "Độ dốc nhỏ nhất ống thoát D125", "Least drain slope, D125", "%", 1.0, 0.3, 10, mep, "độ dốc tối thiểu ống thoát D125", h7);
            Add(Mep, "m.min_slope_150", "Độ dốc nhỏ nhất ống thoát D150", "Least drain slope, D150", "%", 0.7, 0.3, 10, mep, "độ dốc tối thiểu ống thoát D150", h7);
            Add(Mep, "m.min_slope_200", "Độ dốc nhỏ nhất ống thoát D200 trở lên", "Least drain slope, D200 and up", "%", 0.5, 0.3, 10, mep, "độ dốc tối thiểu ống thoát D200 trở lên", h7);
            Add(Mep, "m.size_supply_branch", "Ống cấp nhánh mặc định", "Default supply branch pipe", "mm", 25, 15, 63, mep, "đường kính ống cấp nước nhánh (PPR D25)", h7);
            Add(Mep, "m.size_supply_main", "Ống cấp chính mặc định", "Default supply main pipe", "mm", 32, 20, 110, mep, "đường kính ống cấp nước chính (PPR D32)", h7);
            Add(Mep, "m.size_drain_floor", "Ống thoát sàn mặc định", "Default floor drain pipe", "mm", 60, 40, 125, mep, "đường kính ống thoát sàn / lavabo (uPVC D60)", h7);
            Add(Mep, "m.size_drain_wc", "Ống thoát xí / ống đứng mặc định", "Default WC drain / stack", "mm", 110, 75, 160, mep, "đường kính ống thoát xí, ống đứng (uPVC D110)", h7);
            Add(Mep, "m.size_vent", "Ống thông hơi mặc định", "Default vent pipe", "mm", 60, 40, 125, mep, "đường kính ống thông hơi (D60)", h7);
            Add(Mep, "m.top_below_beam", "Đỉnh ống cách đáy dầm", "Pipe top below the beam", "mm", 100, 0, 1000, mep, "khoảng cách từ đỉnh ống tới đáy dầm", h7);
            Add(Mep, "m.top_below_slab", "Đỉnh ống cách đáy sàn (không có dầm)", "Pipe top below the slab", "mm", 300, 0, 1500, mep, "khoảng cách từ đỉnh ống tới đáy sàn khi không có dầm", h7);
            Add(Mep, "m.pipe_bend", "Bán kính co ống tròn", "Bend radius, round pipe", "x", 1.5, 1, 5, mep, "bán kính cong co ống, viết như 1,5D (× đường kính ống)", h7);
            Add(Mep, "m.duct_bend", "Bán kính co ống gió", "Bend radius, duct", "x", 1, 0.5, 3, mep, "bán kính cong co ống gió, viết như 1,0W (× bề rộng ống gió)", h7);
            Add(Mep, "m.clearance", "Khoảng hở tối thiểu khi soát va chạm", "Least clearance in the clash check", "mm", 50, 0, 500, mep, "khoảng hở tối thiểu giữa ống và kết cấu / ống khác", h7);

            // ---- infrastructure (H6Numbers): defaults approved 26/11
            const string h6 = "";
            Add(Infra, "t.profile_scale_h", "Tỉ lệ ngang trắc dọc", "Long section horizontal scale", "scale", 1000, 100, 10000, terrain, "tỉ lệ ngang của trắc dọc, viết như 1:1000", h6, true);
            Add(Infra, "t.profile_scale_v", "Tỉ lệ đứng trắc dọc", "Long section vertical scale", "scale", 100, 10, 2000, terrain, "tỉ lệ đứng của trắc dọc, viết như 1:100", h6, true);
            Add(Infra, "t.cross_scale", "Tỉ lệ trắc ngang", "Cross section scale", "scale", 200, 50, 1000, terrain, "tỉ lệ trắc ngang, viết như 1:200", h6, true);
            Add(Infra, "t.plan_scale", "Tỉ lệ in mặt bằng tuyến", "Plan print scale", "scale", 500, 100, 5000, terrain, "tỉ lệ in mặt bằng tuyến / bình đồ, viết như 1:500", "", true);
            Add(Infra, "t.datum_margin", "Mức so sánh thấp hơn cao độ nhỏ nhất", "Datum below the lowest level", "m", 2, 0.5, 10, terrain, "mức so sánh (MSS) thấp hơn cao độ tự nhiên nhỏ nhất ít nhất bao nhiêu mét", h6);
            Add(Infra, "t.stake_detail", "Khoảng cọc chi tiết", "Detail stake spacing", "m", 20, 5, 100, terrain, "khoảng cách cọc chi tiết (cọc 20 m) dùng cho trắc dọc / trắc ngang", h6);
            Add(Infra, "t.plan_tick", "Vạch lý trình mặt bằng", "Chainage ticks on the plan", "m", 50, 10, 200, terrain, "khoảng cách vạch lý trình (cọc chẵn) trên mặt bằng tuyến", h6);
            Add(Infra, "t.cross_half_width", "Bề rộng trắc ngang mỗi bên", "Cross section width each side", "m", 15, 2, 100, terrain, "bề rộng trắc ngang mỗi bên tim tuyến", h6);
            Add(Infra, "t.contour_500", "Khoảng cao đều 1:500", "Contour interval at 1:500", "m", 0.5, 0.1, 5, terrain, "khoảng cao đều đường đồng mức cho bình đồ 1:500", h6);
            Add(Infra, "t.contour_1000", "Khoảng cao đều 1:1000", "Contour interval at 1:1000", "m", 1, 0.2, 10, terrain, "khoảng cao đều đường đồng mức cho bình đồ 1:1000", h6);
            Add(Infra, "t.contour_2000", "Khoảng cao đều 1:2000", "Contour interval at 1:2000", "m", 1, 0.25, 10, terrain, "khoảng cao đều đường đồng mức cho bình đồ 1:2000", h6);
            Add(Infra, "t.major_every", "Cứ mấy đường đồng mức có một đường cái", "Every n-th contour is a major one", "count", 5, 2, 10, terrain, "đường đồng mức cái (đậm, có ghi số) cứ mấy đường con", h6, true);
            Add(Infra, "t.text_mm", "Cỡ chữ trên giấy (hạ tầng)", "Text height on paper (infrastructure)", "mm", 2.5, 1.5, 7, terrain, "chiều cao chữ ghi chú trên bản vẽ in (mm trên giấy)", h6);
            // nâng cấp đợt I3: the 3D architecture numbers gathered in đợt I2 (ArchNumbers), same codes arch.*, same defaults
            foreach (var a in ArchNumbers.Items) Register(a.ToNumberItem());
        }
    }

    /// <summary>
    /// Nâng cấp đợt I1, AutoCAD-free: the numbers in use (the chosen company standard, else the plugin's defaults), units,
    /// the review of numbers read from a document, the draft until "Lưu", export / import.
    /// </summary>
    public static class CompanyNumbers
    {
        public const string Tool = "company_numbers";
        public const string ActiveFile = "active.json";
        public static readonly string[] Actions = { "catalog", "read_document", "propose", "show", "use", "export", "import", "review_pending", "delete" };

        /// <summary>
        /// Sửa KTI phần I1 (KTI-27): the standard in use was changed through the chat (company_numbers use): the palette adds a line to the chat
        /// and its history (null: back to the plugin's defaults).
        /// </summary>
        public static event Action<string> ChosenByChat;
        public static void RaiseChosenByChat(string name) { try { ChosenByChat?.Invoke(name); } catch (Exception) { } }

        /// <summary>Sửa KTI phần I1 (KTI-04): a page's text in parts of at most n characters, cut at a line break or a space when there is one.</summary>
        public static List<string> SplitPage(string text, int n)
        {
            var parts = new List<string>();
            var t = text ?? "";
            int i = 0;
            while (t.Length - i > n)
            {
                int cut = t.LastIndexOf('\n', i + n - 1, n / 2);
                if (cut < 0) cut = t.LastIndexOf(' ', i + n - 1, n / 2);
                if (cut <= i) cut = i + n - 1;
                parts.Add(t.Substring(i, cut - i + 1));
                i = cut + 1;
            }
            parts.Add(t.Substring(i));
            return parts;
        }

        private static CompanyStandard _active;

        /// <summary>The standard whose numbers are in use (null: the plugin's defaults).</summary>
        public static CompanyStandard Active => Current;

        // ------------------------------------------------------------ Test & sửa I1: one standard for the whole of one tool call

        /// <summary>The standard taken at the start of the tool call running on this thread (null holder: no call pinned).</summary>
        [ThreadStatic] private static Holder _pin;
        private sealed class Holder { public CompanyStandard Standard; }

        /// <summary>The standard whose numbers are read now: the one pinned for this tool call, else the chosen one.</summary>
        private static CompanyStandard Current => _pin != null ? _pin.Standard : _active;

        /// <summary>
        /// Test & sửa I1 (for I3 too): takes the standard in use once, at the start of a tool call; every number the call reads
        /// (and the "theo bộ chuẩn …" note of its result) comes from it, even if the user saves a card or picks another standard
        /// while the call runs. The tool dispatcher wraps every call in it; nothing else needs to.
        /// </summary>
        public static IDisposable Pin()
        {
            var keep = _pin;
            _pin = new Holder { Standard = Current };
            return new Restore(() => _pin = keep);
        }

        // ------------------------------------------------------------ Test & sửa I3: macros replay the numbers they were recorded with

        /// <summary>The key of a recorded macro call that keeps the numbers the call used (code → value).</summary>
        public const string MacroKey = "_numbers";
        /// <summary>The name a replayed call's numbers go under ("theo bộ chuẩn …" of its result).</summary>
        public const string MacroStandardName = "số lúc ghi macro"; // vi-data: a stored name, said to Claude; the card shows its own label (ParamPlan kind 7)
        /// <summary>KTI-17: the "file" of a number read from a picture in the chat; the card translates it.</summary>
        public const string ChatPicture = "ảnh gửi trong chat"; // vi-data: stored; the card translates it

        /// <summary>
        /// The params a macro records for a call of a tool with catalog numbers: a copy with every number of the tool as the call used
        /// it (the standard pinned for the call, else the default), so a replay draws the same even after the user picks another standard.
        /// </summary>
        public static Dictionary<string, object> ForMacro(string tool, Dictionary<string, object> p)
        {
            var items = NumberCatalog.Items.Where(i => i.Tools.Contains(tool)).ToList();
            if (items.Count == 0) return p;
            var copy = p == null ? new Dictionary<string, object>() : new Dictionary<string, object>(p);
            copy[MacroKey] = items.ToDictionary(i => i.Code, i => (object)Value(i.Code), StringComparer.Ordinal);
            return copy;
        }

        /// <summary>
        /// Takes the recorded numbers out of a macro call's params: a standard holding them (null: an older macro, the call reads the standard
        /// in use). Unknown codes are skipped; a number beyond the hard limits falls back to the default as everywhere.
        /// </summary>
        public static CompanyStandard TakeMacroNumbers(Dictionary<string, object> p)
        {
            if (p == null || !p.TryGetValue(MacroKey, out var v)) return null;
            p.Remove(MacroKey);
            if (!(v is IDictionary<string, object> d)) throw ToolException.Invalid($"'{MacroKey}' must be an object {{code: number}}.");
            var s = new CompanyStandard { Name = MacroStandardName };
            foreach (var kv in d)
            {
                var item = NumberCatalog.Find(kv.Key);
                if (item == null || kv.Value == null) continue;
                double x;
                try { x = System.Convert.ToDouble(kv.Value, CultureInfo.InvariantCulture); } catch { continue; }
                s.Numbers[item.Code] = new NumberValue { Value = x }; // KTI-35: no quote (it is not a document)
            }
            return s;
        }

        /// <summary>Like <see cref="Pin"/>, with the given standard (a macro call's recorded numbers).</summary>
        public static IDisposable PinWith(CompanyStandard s)
        {
            var keep = _pin;
            _pin = new Holder { Standard = s };
            return new Restore(() => _pin = keep);
        }

        // ------------------------------------------------------------ values

        /// <summary>The number in use for a code: the chosen standard's, else the plugin's default.</summary>
        public static double Value(string code)
        {
            var item = NumberCatalog.Get(code);
            var a = Current;
            if (a != null && a.Numbers.TryGetValue(item.Code, out var v) && InUse(item, v)) return item.Integer ? Math.Round(v.Value) : v.Value;
            return item.Default;
        }

        /// <summary>
        /// A number the user saved is used, out of the reasonable range too (the user ticked it), but only within the plugin's hard
        /// limits (Test & sửa I1: a file edited by hand or an old save beyond them falls back to the default).
        /// </summary>
        public static bool Usable(NumberItem item, double v) => item.WithinHardLimits(v);

        /// <summary>Sửa KTI phần I1: a saved number the tools use: reviewed (not pending) and within the hard limits.</summary>
        public static bool InUse(NumberItem item, NumberValue v) => v != null && !v.Pending && Usable(item, v.Value);

        /// <summary>For I3 ("kế hoạch thông số + nguồn"): the value and where it comes from.</summary>
        public static NumberSource Source(string code)
        {
            var item = NumberCatalog.Get(code);
            var a = Current;
            if (a != null && a.Numbers.TryGetValue(item.Code, out var v) && InUse(item, v))
                return new NumberSource
                {
                    Code = item.Code, Unit = item.Unit, Value = item.Integer ? Math.Round(v.Value) : v.Value, Kind = "company_standard", Standard = a.Name,
                    File = v.File, Page = v.Page, Quote = v.Quote, FromImage = v.FromImage, EditedByUser = v.EditedByUser, ImportedFrom = v.ImportedFrom ?? "",
                };
            return new NumberSource { Code = item.Code, Unit = item.Unit, Value = item.Default, Kind = "plugin_default", Note = item.Standard };
        }

        /// <summary>KTI-40: the numbers of a standard the tools use (reviewed), and those still waiting for review (never used).</summary>
        public static int UsedCount(CompanyStandard s) => s?.Numbers.Count(kv => !kv.Value.Pending) ?? 0;
        public static int PendingCount(CompanyStandard s) => s?.Numbers.Count(kv => kv.Value.Pending) ?? 0;

        /// <summary>The note a result carries when the chosen standard sets numbers of these groups ("theo bộ chuẩn ABC: …"), else null.</summary>
        public static string UsedNote(params string[] groups) => UsedNote(i => groups.Contains(i.Group));

        /// <summary>Sửa KTI phần I1 (KTI-16): the note of one tool: only the numbers that tool reads (so only numbers of the plan it runs in).</summary>
        public static string UsedNoteFor(string tool) => UsedNote(i => i.Tools.Contains(tool));

        private static string UsedNote(Func<NumberItem, bool> which)
        {
            var a = Current;
            if (a == null) return null;
            var used = NumberCatalog.Items.Where(i => which(i) && a.Numbers.ContainsKey(i.Code) && InUse(i, a.Numbers[i.Code])).ToList();
            if (used.Count == 0) return null;
            return $"Numbers from the company standard \"{a.Name}\" (bộ chuẩn công ty): " + string.Join("; ", used.Select(i => $"{i.NameVi} {Show(Value(i.Code), i.Unit)}")) + // vi-data: for Claude / parsing, not shown by the palette
                ". Say so to the user (theo bộ chuẩn \"" + a.Name + "\")."; // vi-data: for Claude / parsing, not shown by the palette
        }

        /// <summary>Uses a standard's numbers (null: the plugin's defaults) until disposed (tests, and one call with another standard).</summary>
        public static IDisposable Use(CompanyStandard s)
        {
            var keep = _active;
            var pin = _pin;
            var keepPin = pin?.Standard;
            _active = s;
            if (pin != null) pin.Standard = s; // inside a pinned call (the self-test): this call reads it too
            return new Restore(() => { _active = keep; if (pin != null) pin.Standard = keepPin; });
        }

        /// <summary>Sets the standard in use (null: defaults), as AutoCAD starts or the user chooses.</summary>
        public static void SetActive(CompanyStandard s) => _active = s;

        private sealed class Restore : IDisposable
        {
            private Action _a;
            public Restore(Action a) { _a = a; }
            public void Dispose() { _a?.Invoke(); _a = null; }
        }

        /// <summary>Test & sửa I1: the words of a number beyond the hard limits (card, refusal).</summary>
        public static string HardLimitText(NumberItem i) =>
            $"ngoài giới hạn plugin nhận {Show(i.HardMin, i.Unit)} – {Show(i.HardMax, i.Unit)}: không lưu, lệnh giữ số mặc định"; // vi-data: for Claude / parsing, not shown by the palette

        public static string Show(double v, string unit)
        {
            var n = v.ToString("0.###", CultureInfo.InvariantCulture);
            switch (unit)
            {
                case "scale": return "1:" + n;
                case "d": return n + "d";
                case "x": return n + " ×";
                case "count": return n;
                case "deg": return n + "°";
                default: return n + " " + unit;
            }
        }

        // ------------------------------------------------------------ the chosen standard on this computer

        public static string ActiveName(string root)
        {
            try
            {
                var f = Path.Combine(root ?? "", ActiveFile);
                if (!File.Exists(f)) return null;
                var d = JsonCodec.ParseObject(File.ReadAllText(f, Encoding.UTF8));
                return d.TryGetValue("name", out var n) && n is string s && s.Trim().Length > 0 ? s.Trim() : null;
            }
            catch (Exception) { return null; }
        }

        /// <summary>Writes the chosen standard (null: the plugin's defaults) and loads it.</summary>
        public static CompanyStandard Choose(string root, string name)
        {
            Directory.CreateDirectory(root);
            CompanyStandard s = null;
            if (!string.IsNullOrWhiteSpace(name)) s = CompanyStandardLogic.Require(root, name, Tool);
            File.WriteAllText(Path.Combine(root, ActiveFile), JsonCodec.Serialize(new Dictionary<string, object> { ["name"] = s?.Name }), new UTF8Encoding(false));
            _active = s;
            return s;
        }

        /// <summary>Loads the chosen standard (a deleted / damaged one: the defaults).</summary>
        public static CompanyStandard LoadActive(string root)
        {
            var n = ActiveName(root);
            CompanyStandard s = null;
            if (n != null) { try { s = CompanyStandardLogic.Load(root, n, Tool); } catch (Exception) { s = null; } }
            _active = s;
            return s;
        }

        // ------------------------------------------------------------ units

        private static string UnitKey(string unit)
        {
            var u = EstimateLogic.Key(unit ?? "").Replace(" ", "");
            switch (u)
            {
                case "": return "";
                case "mm": case "milimet": case "millimeter": case "millimetre": case "ly": return "mm";
                case "cm": case "centimet": case "phan": return "cm";
                case "m": case "met": case "metre": case "meter": return "m";
                case "km": return "km";
                case "%": case "phantram": case "percent": return "%";
                case "‰": case "phannghin": case "permille": return "‰";
                case "ratio": case "tile": return "ratio";
                case "1/n": case "1:n": return "1/n";
                case "d": case "ø": case "φ": case "phi": case "landuongkinh": case "xd": case "xø": return "d";
                case "dn": return "dn";
                case "x": case "lan": case "w": case "xw": return "x";
                case "scale": case "1:": return "scale";
                case "count": case "duong": case "bac": case "risers": case "steps": return "count";
                case "°": case "deg": case "do": case "degree": case "degrees": return "deg"; // nâng cấp đợt I3 (độ dốc mái) (vi-data: for Claude / parsing, not shown by the palette)
            }
            return u;
        }

        /// <summary>A number as the document wrote it, in the item's unit: (ok, value, why not).</summary>
        public static (bool ok, double value, string why) Convert(NumberItem item, double v, string unit)
        {
            var u = UnitKey(unit);
            if (u.Length == 0) u = item.Unit == "scale" ? "scale" : item.Unit == "count" ? "count" : item.Unit == "d" ? "d" : item.Unit == "x" ? "x" : item.Unit;
            switch (item.Unit)
            {
                case "mm":
                    if (u == "mm") return (true, v, null);
                    if ((u == "d" || u == "dn") && IsPipeSize(item)) return (true, v, null); // Sửa KTI phần I1 (KTI-34f): D110, Ø110, DN110 (vi-data: for Claude / parsing, not shown by the palette)
                    if (u == "cm") return (true, v * 10, null);
                    if (u == "m") return (true, v * 1000, null);
                    break;
                case "m":
                    if (u == "m") return (true, v, null);
                    if (u == "cm") return (true, v / 100, null);
                    if (u == "mm") return (true, v / 1000, null);
                    if (u == "km") return (true, v * 1000, null);
                    break;
                case "%":
                    if (u == "%") return (true, v, null);
                    if (u == "‰") return (true, v / 10, null);
                    if (u == "ratio") return (true, v * 100, null);
                    if (u == "1/n") return v > 0 ? (true, 100 / v, null) : (false, 0, "a slope 1/0");
                    break;
                case "d":
                    if (u == "d") return (true, v, null);
                    if (u == "mm" || u == "cm" || u == "m") return (false, 0, $"the document gives a length ({unit}); this item is × the bar diameter (d): the user must decide");
                    break;
                case "x":
                    if (u == "x" || u == "d") return (true, v, null);
                    break;
                case "scale":
                    if (u == "scale" || u == "1/n" || u == "count") return (true, v, null);
                    break;
                case "count":
                    if (u == "count") return (true, v, null);
                    break;
                case "deg":
                    if (u == "deg") return (true, v, null);
                    // nâng cấp đợt I3: a slope written as % / 1:n / a ratio becomes degrees; the card shows both ("35 % → 19,29°")
                    if (u == "%") return (true, Math.Round(Math.Atan(v / 100) * 180 / Math.PI, 2), null);
                    if (u == "ratio") return (true, Math.Round(Math.Atan(v) * 180 / Math.PI, 2), null);
                    if (u == "1/n") return v > 0 ? (true, Math.Round(Math.Atan(1 / v) * 180 / Math.PI, 2), null) : (false, 0, "a slope 1/0");
                    break;
            }
            return (false, 0, $"unit '{unit}' cannot be turned into {item.Unit}");
        }

        // ------------------------------------------------------------ the review card (nothing is used before "Lưu")

        public sealed class Proposal
        {
            public string Code = "", Unit = "", Quote = "", Page = "", File = "";
            public double Value;
            /// <summary>Read from a picture (a scan / photo): the quote cannot be checked against text.</summary>
            public bool FromImage;
            /// <summary>Typed by the user in the chat ("đổi lớp bảo vệ cột thành 35"): no document.</summary>
            public bool FromUser;
        }

        public sealed class Candidate
        {
            public double Value;
            public string Original = "", Quote = "", Page = "", File = "";
            public bool FromImage, FromUser, InRange = true;
            /// <summary>Sửa KTI phần I1 (KTI-13): the unit of the quote differs from the proposal's, or is unknown: not ticked, said on the card.</summary>
            public string UnitWarning = "";
            /// <summary>Sửa KTI phần I1 (KTI-29): imported from a file ("nhập từ abc.json, 2026-12-02").</summary>
            public string ImportedFrom = "";
        }

        public sealed class ReviewRow
        {
            public NumberItem Item;
            public double Current;
            public string CurrentSource = "";
            /// <summary>Test & sửa I1: the standard the current number comes from ("" = the plugin's default), for the card in either language.</summary>
            public string CurrentStandard = "";
            public List<Candidate> Candidates = new List<Candidate>();
            /// <summary>Ticked by default: one number, in range, not read from a picture.</summary>
            public bool Ticked;
            public string Warning = "";
            /// <summary>Sửa KTI phần I1 (KTI-26): this number does not fit with another (window over the wall…): not ticked, the card says so.</summary>
            public bool CrossWarning;
        }

        public sealed class Draft
        {
            public string Id = "", Standard = "";
            public bool NewStandard;
            public List<ReviewRow> Rows = new List<ReviewRow>();
            /// <summary>Import: the drawing part of the imported standard (layers, styles…), saved with the numbers.</summary>
            public CompanyStandard Imported;
            public DateTime CreatedUtc = DateTime.UtcNow;
            /// <summary>Sửa KTI phần I1 (import): numbers of tools outside the plan / work mode, kept unreviewed (pending), never used yet.</summary>
            public int PendingCount;
            /// <summary>Sửa KTI phần I1 (import over an existing standard): the file's layers / styles / title blocks will replace the standard's own.</summary>
            public bool ReplacesDrawingPart;
            /// <summary>Sửa KTI phần I1 (import over an existing standard): the file has no drawing part: the standard's own is kept.</summary>
            public bool KeepsDrawingPart;
        }

        // ------------------------------------------------------------ Test & sửa I1: what the user typed in the chat

        private static readonly List<string> _userMessages = new List<string>();
        /// <summary>The last messages the user typed that are kept to check a "from_user" proposal (Claude cannot write them).</summary>
        public const int KeptUserMessages = 20;

        /// <summary>The chat palette notes each message the user sends (a proposal "the user typed it" must quote one of them).</summary>
        public static void NoteUserMessage(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            lock (_userMessages)
            {
                _userMessages.Add(text);
                if (_userMessages.Count > KeptUserMessages) _userMessages.RemoveAt(0);
            }
        }

        public static void ForgetUserMessages() { lock (_userMessages) { _userMessages.Clear(); _chatPictures = 0; } DocumentAccess.Forget(); } // I5: files allowed on cards, for this chat only

        private static int _chatPictures;
        /// <summary>KTI-11: pictures the user sent in this chat (a number "read from a picture" without a file needs one).</summary>
        public static int ChatPictures { get { lock (_userMessages) return _chatPictures; } }
        public static void NotePictures(int count) { if (count > 0) lock (_userMessages) _chatPictures += count; }

        public static bool UserTyped(string quote)
        {
            var k = QuoteKey(quote);
            // Test & sửa I3: whole words, and more than a bare number ("3" is in almost any message): at least a word with the number
            if (!QuoteLongEnough(k)) return false;
            lock (_userMessages) return _userMessages.Any(m => (" " + QuoteKey(m) + " ").Contains(" " + k + " "));
        }

        private static readonly Dictionary<string, Draft> _drafts = new Dictionary<string, Draft>(StringComparer.Ordinal);
        private static int _seq;

        public static Draft FindDraft(string id)
        {
            lock (_drafts)
            {
                foreach (var k in _drafts.Where(x => (DateTime.UtcNow - x.Value.CreatedUtc).TotalHours > I1Numbers.DraftKeepHours).Select(x => x.Key).ToList()) _drafts.Remove(k);
                return id != null && _drafts.TryGetValue(id, out var d) ? d : null;
            }
        }

        public static void ForgetDraft(string id) { lock (_drafts) _drafts.Remove(id ?? ""); }

        /// <summary>The chat palette shows the review card of a draft (true when shown).</summary>
        public static event Func<Draft, bool> ReviewRequested;

        public static bool RequestReview(Draft d) => ReviewRequested?.Invoke(d) ?? false;

        /// <summary>Lower case, no marks, no punctuation, one space: for finding a quote in a document's text.</summary>
        public static string QuoteKey(string s)
        {
            var d = (s ?? "").Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD); // vi-data: for Claude / parsing, not shown by the palette
            var sb = new StringBuilder(d.Length);
            foreach (var ch in d)
                if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark) sb.Append(char.ToLowerInvariant(ch));
            var k = Regex.Replace(sb.ToString(), @"(\d)[.,](\d)", "$1#$2");
            k = Regex.Replace(k, @"[^\p{L}\p{N}#%‰]+", " ");
            return Regex.Replace(k, @"\s+", " ").Trim();
        }

        /// <summary>The number appears in the quote ("1,5" or "1.5"; "30" not in "300").</summary>
        public static bool QuoteHasNumber(string quote, double v) => NumberInQuote(quote, v, out _, out _);

        /// <summary>Sửa KTI phần I1 (KTI-12): a quote key (QuoteKey) long enough and with a word, not a bare number.</summary>
        public static bool QuoteLongEnough(string key) => key != null && key.Length >= I1Numbers.MinQuoteChars && key.Any(char.IsLetter);

        // a number as documents write it: 1.200 / 11.700 / 1 200 (thousands), 1,5 / 2,0 / 1.5 (decimals)
        private static readonly Regex NumberToken = new Regex(@"(?<![\d.,])(\d{1,3}(?:[.  ]\d{3})+(?:,\d+)?|\d{1,3}(?:,\d{3})+(?:\.\d+)?|\d+(?:[.,]\d+)?)(?![\d])");

        /// <summary>The values a number written in a document may mean ("1.200": 1200 or 1.2; "2,0": 2).</summary>
        public static List<double> ReadingsOf(string token)
        {
            var t = token.Replace(" ", "").Replace(" ", "");
            var list = new List<double>();
            void Add(string s) { if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var x)) list.Add(x); }
            bool dot = t.Contains('.'), comma = t.Contains(',');
            if (dot && comma)
            {
                if (t.LastIndexOf(',') > t.LastIndexOf('.')) Add(t.Replace(".", "").Replace(',', '.')); // 1.200,5
                else Add(t.Replace(",", ""));                                                        // 1,200.5
            }
            else if (dot || comma)
            {
                char c = dot ? '.' : ',';
                if (t.Count(x => x == c) == 1) Add(t.Replace(c, '.'));                                   // 1,5 / 1.5
                if (Regex.IsMatch(t, @"^\d{1,3}(?:[.,]\d{3})+$")) Add(t.Replace(c.ToString(), ""));       // 1.200 / 11.700
            }
            else Add(t);
            return list;
        }

        private static bool Near(double x, double v) => Math.Abs(x - v) <= 1e-9 * Math.Max(1, Math.Abs(v));

        /// <summary>
        /// Sửa KTI phần I1 (KTI-14 / 13): the quote has the number by value (thousands separators, trailing zeros), with the unit written
        /// right after it ("mm", "%", "‰", "d"…; "" when none) and a diameter mark right before it ("Ø16", "D110", "DN110").
        /// </summary>
        public static bool NumberInQuote(string quote, double v, out string unitAfter, out bool diameterBefore)
        {
            unitAfter = ""; diameterBefore = false;
            var q = quote ?? "";
            foreach (Match m in NumberToken.Matches(q))
            {
                bool hit = ReadingsOf(m.Value).Any(x => Near(x, v));
                // "1 200 mm" read as one number; its parts are numbers too ("2 300" may be two)
                if (!hit && m.Value.IndexOfAny(new[] { ' ', ' ' }) >= 0) hit = m.Value.Split(' ', ' ').Any(part => ReadingsOf(part).Any(x => Near(x, v)));
                if (!hit) continue;
                var after = Regex.Match(q.Substring(m.Index + m.Length), @"^\s*([\p{L}%‰°]+)");
                unitAfter = after.Success ? after.Groups[1].Value : "";
                diameterBefore = Regex.IsMatch(q.Substring(0, m.Index), @"(?:[ØøΦφ]|\b[Dd][Nn]?)\s*$");
                return true;
            }
            return false;
        }

        /// <summary>
        /// Test &amp; sửa I4 (I4T-01): the unit written after EVERY place the quote has this number ("" when none), so a caller can ask
        /// for a number written with its unit ("3,3 m", "12 cm") and not count a bare "3" of "nhà 3 tầng".
        /// </summary>
        public static List<string> UnitsAfterNumber(string quote, double v)
        {
            var list = new List<string>();
            var q = quote ?? "";
            foreach (Match m in NumberToken.Matches(q))
            {
                bool hit = ReadingsOf(m.Value).Any(x => Near(x, v));
                if (!hit && m.Value.IndexOfAny(new[] { ' ', ' ' }) >= 0) hit = m.Value.Split(' ', ' ').Any(part => ReadingsOf(part).Any(x => Near(x, v)));
                if (!hit) continue;
                var after = Regex.Match(q.Substring(m.Index + m.Length), @"^\s*([\p{L}%‰°]+)");
                list.Add(after.Success ? after.Groups[1].Value.ToLowerInvariant() : "");
            }
            return list;
        }

        private static readonly HashSet<string> ComparableUnits = new HashSet<string>(StringComparer.Ordinal) { "mm", "cm", "m", "km", "%", "‰", "deg", "d" };

        /// <summary>Sửa KTI phần I1 (KTI-34f): a pipe size item ("uPVC D110", "Ø110", "DN110": the size in mm).</summary>
        private static bool IsPipeSize(NumberItem item) => item.Unit == "mm" && item.Code.StartsWith("m.size_", StringComparison.Ordinal);

        /// <summary>
        /// Sửa KTI phần I1 (KTI-13): the unit the quote writes against the one proposed (or the item's when none was given). "" when they agree
        /// or the quote writes none it can be compared with; else the words for the card (the row is then not ticked).
        /// </summary>
        public static string UnitCheck(NumberItem item, string proposedUnit, string quote, double v)
        {
            if (!NumberInQuote(quote, v, out var after, out var dia)) return "";
            var q = UnitKey(after);
            var given = UnitKey(proposedUnit);
            if (IsPipeSize(item) && (dia || q == "d" || q == "dn") && (given == "" || given == "mm" || given == "d" || given == "dn")) return "";
            var expect = given.Length > 0 ? given : UnitKey(item.Unit);
            if (ComparableUnits.Contains(q) && ComparableUnits.Contains(expect) && q != expect)
                return $"câu gốc ghi đơn vị \"{after}\", đề xuất tính theo {(given.Length > 0 ? proposedUnit.Trim() : item.Unit)}: kiểm lại"; // vi-data: for Claude / parsing, not shown by the palette
            if (given.Length == 0 && !ComparableUnits.Contains(q) && ComparableUnits.Contains(expect))
                return $"câu gốc không ghi đơn vị, đề xuất không nêu: tính theo {item.Unit}, kiểm lại"; // vi-data: for Claude / parsing, not shown by the palette
            return "";
        }

        /// <summary>
        /// The review rows of proposals (rejected ones go to <paramref name="rejected"/> with the reason, for Claude). A quote must be
        /// given; for a document with text it must be found in that text (<paramref name="documentText"/>: file → its text).
        /// </summary>
        public static Draft BuildReview(string standard, bool newStandard, string plan, IEnumerable<Proposal> proposals, IDictionary<string, string> documentText, List<string> rejected) =>
            BuildReviewOf(standard, newStandard, plan, proposals,
                documentText?.ToDictionary(kv => kv.Key, kv => DocText.Of(kv.Key, new[] { ("", kv.Value) }, null), StringComparer.OrdinalIgnoreCase), rejected);

        /// <summary>
        /// Sửa KTI phần I1: a document's text as the quotes are checked against it: the key of each page (QuoteKey, made once, KTI-24), the
        /// pages that are scans (a number read from their picture, KTI-11), and when the file was read (KTI-34g).
        /// </summary>
        public sealed class DocText
        {
            public string File = "";
            public DateTime Stamp;
            public long Size;
            public List<(string label, string key)> Pages = new List<(string, string)>();
            public HashSet<int> ScanPages = new HashSet<int>();

            public static DocText Of(string file, IEnumerable<(string label, string text)> pages, IEnumerable<int> scanPages, DateTime stamp = default, long size = 0)
            {
                var d = new DocText { File = file ?? "", Stamp = stamp, Size = size };
                foreach (var (label, text) in pages) d.Pages.Add((label ?? "", " " + QuoteKey(text) + " "));
                if (scanPages != null) foreach (var n in scanPages) d.ScanPages.Add(n);
                return d;
            }

            /// <summary>The labels of the pages the quote (its key) is on, whole words.</summary>
            public List<string> PagesWith(string key) => Pages.Where(p => p.key.Contains(" " + key + " ")).Select(p => p.label).ToList();
        }

        private static readonly List<DocText> _documents = new List<DocText>();

        /// <summary>Keeps a document read by read_document (the newest last; at most I1Numbers.KeptDocuments).</summary>
        public static void RememberDocument(DocText d)
        {
            lock (_documents)
            {
                _documents.RemoveAll(x => string.Equals(x.File, d.File, StringComparison.OrdinalIgnoreCase));
                _documents.Add(d);
                while (_documents.Count > I1Numbers.KeptDocuments) _documents.RemoveAt(0);
            }
        }

        /// <summary>The document kept for this file, when the file has not changed since (same time and size); else null.</summary>
        public static DocText FindDocument(string file, DateTime stamp, long size)
        {
            lock (_documents)
                return _documents.LastOrDefault(x => string.Equals(x.File, file, StringComparison.OrdinalIgnoreCase) && x.Stamp == stamp && x.Size == size);
        }

        public static void ForgetDocuments() { lock (_documents) _documents.Clear(); }

        private static int? PageNumber(string page)
        {
            var m = Regex.Match(page ?? "", @"\d+");
            return m.Success && int.TryParse(m.Value, out var n) ? n : (int?)null;
        }

        public static Draft BuildReviewOf(string standard, bool newStandard, string plan, IEnumerable<Proposal> proposals, IDictionary<string, DocText> documents, List<string> rejected)
        {
            var d = new Draft { Standard = standard, NewStandard = newStandard };
            var rows = new Dictionary<string, ReviewRow>(StringComparer.Ordinal);
            int n = 0;
            foreach (var p in proposals ?? Enumerable.Empty<Proposal>())
            {
                if (++n > I1Numbers.MaxProposals) { rejected.Add($"more than {I1Numbers.MaxProposals} proposals: the rest were left out"); break; }
                var item = NumberCatalog.Find(p.Code);
                if (item == null) { rejected.Add($"{p.Code}: not an item of the catalog (company_numbers action catalog lists them)"); continue; }
                if (!NumberCatalog.Visible(item, plan)) { rejected.Add($"{p.Code}: its tools are not in this machine's plan"); continue; }
                if (string.IsNullOrWhiteSpace(p.Quote)) { rejected.Add($"{p.Code}: no quote: a number is proposed only with the sentence it was read from"); continue; }
                if (double.IsNaN(p.Value) || double.IsInfinity(p.Value) || p.Value < 0) { rejected.Add($"{p.Code}: the value is not a number ≥ 0"); continue; }
                // Test & sửa I1: "the user typed it" only when the quote is the user's own words in this chat (a document cannot claim it)
                if (p.FromUser && !UserTyped(p.Quote)) { rejected.Add($"{p.Code}: from_user needs the quote to be the user's own words in this chat, copied exactly; a number from a document needs its file and sentence"); continue; }
                var page = (p.Page ?? "").Trim();
                if (!p.FromUser)
                {
                    // Sửa KTI phần I1 (KTI-12): a quote is a phrase with words, matched whole words / whole numbers (not "15 mm" in "115 mm")
                    var k = QuoteKey(p.Quote);
                    if (!QuoteLongEnough(k)) { rejected.Add($"{p.Code}: the quote \"{Short(p.Quote)}\" is too short: copy the whole phrase with its words, not only the number"); continue; }
                    DocText doc = null;
                    if (!string.IsNullOrWhiteSpace(p.File) && documents != null)
                    {
                        documents.TryGetValue(p.File, out doc);
                        if (doc == null) doc = documents.Where(x => string.Equals(FileName(x.Key), FileName(p.File), StringComparison.OrdinalIgnoreCase)).Select(x => x.Value).FirstOrDefault();
                    }
                    if (!p.FromImage)
                    {
                        if (string.IsNullOrWhiteSpace(p.File)) { rejected.Add($"{p.Code}: give the file the quote is from"); continue; }
                        if (doc == null) { rejected.Add($"{p.Code}: read the document first (company_numbers action read_document with that file), then propose with its exact sentence"); continue; }
                        var on = doc.PagesWith(k);
                        if (on.Count == 0) { rejected.Add($"{p.Code}: the quote \"{Short(p.Quote)}\" is not in the document's text: copy the sentence exactly as read_document gave it"); continue; }
                        // Sửa KTI phần I1 (KTI-11): the page is the plugin's: where the quote is (Claude's page kept when the quote is on it)
                        var labelled = on.Where(x => x.Length > 0).ToList();
                        if (labelled.Count > 0 && !labelled.Any(x => SameText(x, page))) page = labelled[0];
                    }
                    else if (!string.IsNullOrWhiteSpace(p.File))
                    {
                        // Sửa KTI phần I1 (KTI-11): "read from a picture" of a file: a scanned page of a document read_document gave as a picture
                        var pageNo = PageNumber(page);
                        if (doc == null) { rejected.Add($"{p.Code}: from_image with a file needs that file read first (read_document), and the page one of its scanned pages"); continue; }
                        if (pageNo == null || !doc.ScanPages.Contains(pageNo.Value)) { rejected.Add($"{p.Code}: page \"{Short(page)}\" of {FileName(p.File)} is not one of its scanned pages ({string.Join(", ", doc.ScanPages.OrderBy(x => x).Take(10))}): a number on a page with text is quoted from its text"); continue; }
                        page = $"tr. {pageNo.Value}";
                    }
                    else if (ChatPictures == 0)
                    {
                        // KTI-11: "read from a picture the user sent" only when this chat has a picture the user sent
                        rejected.Add($"{p.Code}: from_image without a file, but the user sent no picture in this chat: give the file (read_document) or ask the user for the picture");
                        continue;
                    }
                }
                // nâng cấp đợt I3: a recognition threshold is never read from a document (only typed by the user)
                if (item.NoDocument && !p.FromUser) { rejected.Add($"{p.Code}: this number is set only by the user (typed in the chat), not read from a document"); continue; }
                if (!QuoteHasNumber(p.Quote, p.Value)) { rejected.Add($"{p.Code}: the number {p.Value.ToString("0.###", CultureInfo.InvariantCulture)} is not in its quote"); continue; }
                var (ok, value, why) = Convert(item, p.Value, p.Unit);
                if (!ok) { rejected.Add($"{p.Code}: {why}"); continue; }
                if (item.Integer) value = Math.Round(value);
                if (!rows.TryGetValue(item.Code, out var row))
                {
                    var src = Source(item.Code);
                    row = new ReviewRow
                    {
                        Item = item, Current = src.Value,
                        CurrentSource = src.Kind == "company_standard" ? $"bộ chuẩn \"{src.Standard}\"" : "mặc định plugin", // vi-data: for Claude / parsing, not shown by the palette
                        CurrentStandard = src.Kind == "company_standard" ? src.Standard : "",
                    };
                    rows[item.Code] = row;
                }
                var orig = $"{p.Value.ToString("0.###", CultureInfo.InvariantCulture)} {p.Unit}".Trim();
                if (row.Candidates.Any(c => Math.Abs(c.Value - value) < 1e-9)) continue; // the same number twice: one candidate
                row.Candidates.Add(new Candidate
                {
                    Value = value, Original = orig, Quote = p.Quote.Trim(), Page = page,
                    File = p.FromUser ? "" : p.FromImage && string.IsNullOrWhiteSpace(p.File) ? ChatPicture : FileName(p.File),
                    FromImage = p.FromImage, FromUser = p.FromUser, InRange = item.InRange(value),
                    UnitWarning = UnitCheck(item, p.Unit, p.Quote, p.Value), // Sửa KTI phần I1 (KTI-13)
                });
            }
            foreach (var r in rows.Values)
            {
                var c = r.Candidates[0];
                r.Ticked = r.Candidates.Count == 1 && c.InRange && !c.FromImage && c.UnitWarning.Length == 0;
                var w = new List<string>();
                if (r.Candidates.Count > 1) w.Add("tài liệu có " + r.Candidates.Count + " số khác nhau: chọn một"); // vi-data: for Claude / parsing, not shown by the palette
                if (r.Candidates.Any(x => !x.InRange)) w.Add($"ngoài khoảng hợp lý {Show(r.Item.Min, r.Item.Unit)} – {Show(r.Item.Max, r.Item.Unit)}"); // vi-data: for Claude / parsing, not shown by the palette
                if (r.Candidates.Any(x => !r.Item.WithinHardLimits(x.Value))) w.Add(HardLimitText(r.Item));
                if (r.Candidates.Any(x => x.FromImage)) w.Add("đọc từ ảnh, kiểm kỹ"); // vi-data: for Claude / parsing, not shown by the palette
                foreach (var u in r.Candidates.Select(x => x.UnitWarning).Where(x => x.Length > 0).Distinct()) w.Add(u);
                r.Warning = string.Join("; ", w);
            }
            d.Rows = NumberCatalog.Items.Where(i => rows.ContainsKey(i.Code)).Select(i => rows[i.Code]).ToList();
            CrossCheck(d.Rows);
            return d;
        }

        /// <summary>
        /// Sửa KTI phần I1 (KTI-26): numbers that must fit together (each in its range, together not): sill + window ≤ wall, door ≤ wall,
        /// thinnest wall &lt; thickest, the step-rule bounds in order. A row of the card in such a pair is not ticked and says why.
        /// </summary>
        public static void CrossCheck(List<ReviewRow> rows)
        {
            double V(string code)
            {
                var r = rows.FirstOrDefault(x => x.Item.Code == code);
                return r != null && r.Candidates.Count > 0 ? r.Candidates[0].Value : Value(code);
            }
            void Flag(string why, params string[] codes)
            {
                foreach (var r in rows.Where(x => codes.Contains(x.Item.Code)))
                {
                    r.Ticked = false;
                    r.CrossWarning = true;
                    r.Warning = (r.Warning.Length > 0 ? r.Warning + "; " : "") + why;
                }
            }
            if (!rows.Any(r => r.Item.Group == NumberCatalog.Arch)) return;
            double wall = V("arch.wall_height");
            if (V("arch.window_sill") + V("arch.window_height") > wall)
                Flag($"bậu {Show(V("arch.window_sill"), "mm")} + cửa sổ {Show(V("arch.window_height"), "mm")} cao hơn tường {Show(wall, "mm")}: lệnh dựng 3D sẽ báo lỗi", "arch.window_sill", "arch.window_height", "arch.wall_height"); // vi-data: for Claude / parsing, not shown by the palette
            if (V("arch.door_height") > wall)
                Flag($"cửa đi {Show(V("arch.door_height"), "mm")} cao hơn tường {Show(wall, "mm")}: lệnh dựng 3D sẽ báo lỗi", "arch.door_height", "arch.wall_height"); // vi-data: for Claude / parsing, not shown by the palette
            if (V("arch.wall_min_thickness") >= V("arch.wall_max_thickness"))
                Flag("tường mỏng nhất phải nhỏ hơn tường dày nhất", "arch.wall_min_thickness", "arch.wall_max_thickness"); // vi-data: for Claude / parsing, not shown by the palette
            if (V("arch.stair_step_rule_warn_min") >= V("arch.stair_step_rule_warn_max"))
                Flag("cận dưới / cận trên cảnh báo bước chân đảo nhau", "arch.stair_step_rule_warn_min", "arch.stair_step_rule_warn_max"); // vi-data: for Claude / parsing, not shown by the palette
            if (V("arch.stair_step_rule_comfort_min") >= V("arch.stair_step_rule_comfort_max"))
                Flag("cận dưới / cận trên bước chân thoải mái đảo nhau", "arch.stair_step_rule_comfort_min", "arch.stair_step_rule_comfort_max"); // vi-data: for Claude / parsing, not shown by the palette
        }

        /// <summary>The file name of a path written with \ or / (a Windows path read anywhere).</summary>
        public static string FileName(string path)
        {
            var t = (path ?? "").Trim();
            int i = Math.Max(t.LastIndexOf('\\'), t.LastIndexOf('/'));
            return i >= 0 ? t.Substring(i + 1) : t;
        }

        public static string Short(string s) => (s ?? "").Length > 80 ? s.Substring(0, 77) + "…" : s ?? "";

        /// <summary>Keeps a draft until the card answers; returns its id.</summary>
        public static string Keep(Draft d)
        {
            lock (_drafts)
            {
                d.Id = "num-" + (++_seq).ToString(CultureInfo.InvariantCulture) + "-" + DateTime.UtcNow.Ticks.ToString("x", CultureInfo.InvariantCulture);
                _drafts[d.Id] = d;
            }
            return d.Id;
        }

        /// <summary>One answer of the card: the row's item, ticked, the candidate chosen, and the value (the user may have typed another).</summary>
        public sealed class Decision
        {
            public string Code = "";
            public bool Accept;
            public int Candidate;
            public double? Value;
        }

        /// <summary>
        /// "Lưu" on the card: the ticked rows go into the standard (created when new), which is saved; nothing else changes.
        /// Returns the saved standard and how many numbers it took.
        /// </summary>
        public static (CompanyStandard standard, int saved) Save(string root, Draft d, IEnumerable<Decision> decisions, bool use, DateTime now, List<string> refused = null)
        {
            var name = CompanyStandardLogic.ValidName(d.Standard, Tool);
            var s = CompanyStandardLogic.Load(root, name, Tool);
            if (s == null)
            {
                var room = CompanyStandardLogic.RoomRefusal(root, name);
                if (room != null) throw ToolException.Invalid(room);
                s = d.Imported ?? new CompanyStandard { Name = name, LearnedAt = now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) };
                s.Name = name;
            }
            else if (d.Imported != null)
            {
                var keep = s.Numbers;
                // Test & sửa I1: the file's numbers of tools outside this machine's plan (kept in d.Imported.Numbers, not shown) are
                // kept as well, where the standard has none of its own (before, they were lost when the name existed); Sửa KTI phần I1:
                // they stay pending (never used) until a card shows them
                foreach (var kv in d.Imported.Numbers) if (!keep.TryGetValue(kv.Key, out var old) || old.Pending) keep[kv.Key] = kv.Value;
                // Sửa KTI phần I1: the drawing part (layers, styles, title blocks…) comes from the file only when the file has one (the card
                // said so); a file of numbers only keeps the standard's own layers / styles / title blocks
                if (d.Imported.HasDrawingPart)
                {
                    s = d.Imported;
                    s.Name = name;
                }
                s.Numbers = keep;
            }
            // Sửa KTI phần I1 (KTI-25): no row ticked: a new standard is not made (nothing in it), an existing one is left as it is
            bool anyTicked = (decisions ?? Enumerable.Empty<Decision>()).Any(x => x.Accept && d.Rows.Any(r => r.Item.Code == x.Code));
            if (!anyTicked && CompanyStandardLogic.Load(root, name, Tool) == null && !(d.Imported != null && (d.Imported.HasDrawingPart || d.Imported.Numbers.Count > 0)))
                throw ToolException.Invalid("chưa tích dòng nào: bộ mới chưa được tạo"); // vi-data: for Claude / parsing, not shown by the palette
            int saved = 0;
            foreach (var dec in decisions ?? Enumerable.Empty<Decision>())
            {
                if (!dec.Accept) continue;
                var row = d.Rows.FirstOrDefault(r => r.Item.Code == dec.Code);
                if (row == null) continue;
                var c = row.Candidates[Math.Max(0, Math.Min(row.Candidates.Count - 1, dec.Candidate))];
                double v = dec.Value ?? c.Value;
                if (double.IsNaN(v) || double.IsInfinity(v) || v < 0) continue;
                if (row.Item.Integer) v = Math.Round(v);
                // Test & sửa I1: the plugin refuses a number beyond its hard limits, whatever was ticked or typed
                if (!row.Item.WithinHardLimits(v)) { refused?.Add($"{row.Item.NameVi} {Show(v, row.Item.Unit)}: {HardLimitText(row.Item)}"); continue; }
                s.Numbers[row.Item.Code] = new NumberValue
                {
                    Value = v, Original = c.Original, File = c.File, Page = c.Page, Quote = c.Quote, FromImage = c.FromImage,
                    // Sửa KTI phần I1 (KTI-15): the card shows 3 decimals; a number sent back as shown is not "typed by the user"
                    EditedByUser = c.FromUser || (dec.Value.HasValue && Show(dec.Value.Value, row.Item.Unit) != Show(c.Value, row.Item.Unit)),
                    ImportedFrom = c.ImportedFrom,
                    SavedAt = now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
                };
                saved++;
            }
            CompanyStandardLogic.Save(root, s);
            if (use) Choose(root, s.Name);
            else if (_active != null && CompanyStandardLogic.SameName(_active.Name, s.Name)) _active = s; // the standard in use was changed
            ForgetDraft(d.Id);
            return (s, saved);
        }

        /// <summary>What Claude sees of a draft (the card shows the same).</summary>
        public static List<object> RowsForClaude(Draft d) => d.Rows.Select(r => (object)new Dictionary<string, object>
        {
            ["code"] = r.Item.Code, ["name"] = r.Item.NameVi, ["current"] = Show(r.Current, r.Item.Unit) + " (" + r.CurrentSource + ")",
            ["proposed"] = r.Candidates.Select(c => (object)(Show(c.Value, r.Item.Unit) + (c.Original.Length > 0 && !SameText(c.Original, Show(c.Value, r.Item.Unit)) ? $" (tài liệu: {c.Original})" : "") + // vi-data: for Claude / parsing, not shown by the palette
                (c.FromUser ? " — khách gõ" : $" — {c.File}{(c.Page.Length > 0 ? ", " + c.Page : "")}"))).ToList(), // vi-data: for Claude / parsing, not shown by the palette
            ["ticked"] = r.Ticked, ["warning"] = r.Warning,
        }).ToList();

        private static bool SameText(string a, string b) => QuoteKey(a) == QuoteKey(b);

        /// <summary>The numbers a plan sees, with the value in use and its source (show).</summary>
        public static List<object> Listing(string plan, CompanyStandard s, bool english)
        {
            var list = new List<object>();
            foreach (var i in NumberCatalog.ForPlan(plan))
            {
                NumberValue v = null;
                bool has = s != null && s.Numbers.TryGetValue(i.Code, out v) && InUse(i, v); // Test & sửa I1: a number beyond the hard limits is not used; KTI: nor a pending one
                var d = new Dictionary<string, object>
                {
                    ["code"] = i.Code, ["group"] = english ? NumberCatalog.GroupNames[i.Group].en : NumberCatalog.GroupNames[i.Group].vi,
                    ["name"] = english ? i.NameEn : i.NameVi, ["value"] = Show(has ? v.Value : i.Default, i.Unit),
                    ["source"] = has ? $"{s.Name}: {(v.EditedByUser ? "sửa tay" : v.File + (v.Page.Length > 0 ? ", " + v.Page : ""))}{(string.IsNullOrEmpty(v.ImportedFrom) ? "" : " (nhập từ " + v.ImportedFrom + ")")}" : "mặc định plugin" + (i.Standard.Length > 0 ? " (" + i.Standard + ")" : ""), // vi-data: for Claude / parsing, not shown by the palette
                    ["range"] = $"{Show(i.Min, i.Unit)} – {Show(i.Max, i.Unit)}",
                };
                if (has && v.Quote.Length > 0) d["quote"] = Short(v.Quote);
                if (has && v.FromImage) d["from_image"] = true;
                if (!has && v != null && v.Pending) d["pending"] = $"{Show(v.Value, i.Unit)} chưa duyệt (nhập khi máy chưa có lệnh này): chưa dùng"; // Sửa KTI phần I1 (vi-data: for Claude / parsing, not shown by the palette)
                list.Add(d);
            }
            return list;
        }

        // ------------------------------------------------------------ export / import

        public const string ExportKind = "claudecad-company-standard";

        /// <summary>The file of a standard to send a colleague (numbers + layers / styles; not the template drawing).</summary>
        public static string ExportJson(CompanyStandard s)
        {
            var d = JsonCodec.ParseObject(CompanyStandardLogic.ToJson(s));
            d["kind"] = ExportKind;
            d["template_kept"] = false;
            return JsonCodec.Serialize(d);
        }

        /// <summary>The standard in an export file, or a refusal.</summary>
        public static CompanyStandard ImportJson(string json)
        {
            Dictionary<string, object> d;
            try { d = JsonCodec.ParseObject(json); }
            catch (Exception ex) { throw ToolException.Invalid($"{Tool}: the file is not a company standard file ({ex.Message})."); }
            if (!(d.TryGetValue("kind", out var k) && k as string == ExportKind))
                throw ToolException.Invalid($"{Tool}: the file is not a company standard exported by the plugin (company_numbers action export).");
            var s = CompanyStandardLogic.FromJson(json);
            s.TemplateKept = false;
            CompanyStandardLogic.ValidName(s.Name, Tool);
            return s;
        }

        /// <summary>An import as a review card: the imported numbers (known items, visible to the plan) ticked as read from the file.</summary>
        /// <summary>
        /// Sửa KTI phần I1: the review card of a standard's pending numbers (imported where their tools were not on the machine / in the work
        /// mode): the ones this plan has come as rows; Lưu makes the ticked ones used. The standard's layers / styles are kept.
        /// </summary>
        public static Draft PendingReview(CompanyStandard s, string plan, List<string> rejected)
        {
            var pending = new CompanyStandard { Name = s.Name };
            foreach (var kv in s.Numbers.Where(kv => kv.Value.Pending))
                pending.Numbers[kv.Key] = new NumberValue
                {
                    Value = kv.Value.Value, Original = kv.Value.Original, File = kv.Value.File, Page = kv.Value.Page, Quote = kv.Value.Quote,
                    FromImage = kv.Value.FromImage, EditedByUser = kv.Value.EditedByUser, SavedAt = kv.Value.SavedAt, ImportedFrom = kv.Value.ImportedFrom,
                };
            var d = ImportReview(pending, "", plan, s.Name, rejected);
            d.NewStandard = false;
            return d;
        }

        /// <summary>Sửa KTI phần I1: what an import does to an existing standard's own drawing part, for the card.</summary>
        public static void MarkImport(Draft d, CompanyStandard existing, CompanyStandard imported)
        {
            d.ReplacesDrawingPart = existing != null && existing.HasDrawingPart && imported.HasDrawingPart;
            d.KeepsDrawingPart = existing != null && existing.HasDrawingPart && !imported.HasDrawingPart;
        }

        public static Draft ImportReview(CompanyStandard imported, string file, string plan, string asName, List<string> rejected)
        {
            var d = new Draft { Standard = string.IsNullOrWhiteSpace(asName) ? imported.Name : asName, Imported = imported };
            foreach (var kv in imported.Numbers)
            {
                var item = NumberCatalog.Find(kv.Key);
                if (item == null) { rejected.Add($"{kv.Key}: not an item of this plugin's catalog (a newer plugin?): left out"); continue; }
                if (!NumberCatalog.Visible(item, plan)) { rejected.Add($"{kv.Key}: not in this machine's plan: kept in the file, not shown"); continue; }
                var src = Source(item.Code);
                var v = kv.Value;
                d.Rows.Add(new ReviewRow
                {
                    Item = item, Current = src.Value, CurrentSource = src.Kind == "company_standard" ? $"bộ chuẩn \"{src.Standard}\"" : "mặc định plugin", // vi-data: for Claude / parsing, not shown by the palette
                    CurrentStandard = src.Kind == "company_standard" ? src.Standard : "",
                    // Sửa KTI phần I1 (KTI-29): the file's source, cleaned and cut, marked "imported from"; "typed by the user" on another computer
                    // is not this user's typing
                    Candidates = { new Candidate
                    {
                        Value = v.Value, Original = ParamPlan.Clean(v.Original, 40), Quote = ParamPlan.Clean(v.Quote, 500), Page = ParamPlan.Clean(v.Page, 40),
                        File = ParamPlan.Clean(v.File, 120), FromImage = v.FromImage, FromUser = false, InRange = item.InRange(v.Value),
                        ImportedFrom = string.IsNullOrEmpty(file) ? ParamPlan.Clean(v.ImportedFrom, 120) : $"{FileName(file)}, {DateTime.Now:yyyy-MM-dd}",
                    } },
                    Ticked = item.InRange(v.Value),
                    Warning = item.InRange(v.Value) ? (v.FromImage ? "đọc từ ảnh, kiểm kỹ" : "") : $"ngoài khoảng hợp lý {Show(item.Min, item.Unit)} – {Show(item.Max, item.Unit)}" + // vi-data: for Claude / parsing, not shown by the palette
                        (item.WithinHardLimits(v.Value) ? "" : "; " + HardLimitText(item)),
                });
            }
            // numbers of tools outside the plan stay in the standard (another machine of the company may use them)
            d.Rows = NumberCatalog.Items.Select(i => d.Rows.FirstOrDefault(r => r.Item.Code == i.Code)).Where(r => r != null).ToList();
            // Sửa KTI phần I1: not shown = not reviewed: kept as pending, never used until a card shows them where the tool exists
            imported.Numbers = imported.Numbers.Where(kv => NumberCatalog.Find(kv.Key) != null && !NumberCatalog.Visible(NumberCatalog.Find(kv.Key), plan))
                .ToDictionary(kv => kv.Key, kv => new NumberValue
                {
                    Value = kv.Value.Value, Original = kv.Value.Original, File = kv.Value.File, Page = kv.Value.Page, Quote = kv.Value.Quote,
                    FromImage = kv.Value.FromImage, EditedByUser = false, SavedAt = kv.Value.SavedAt, Pending = true,
                    ImportedFrom = string.IsNullOrEmpty(file) ? kv.Value.ImportedFrom : $"{FileName(file)}, {DateTime.Now:yyyy-MM-dd}",
                }, StringComparer.Ordinal);
            d.PendingCount = imported.Numbers.Count;
            CrossCheck(d.Rows);
            return d;
        }
    }
}

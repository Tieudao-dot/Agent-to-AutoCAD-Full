using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>A straight 2D piece of a wall line (drawing units) and the handles it came from.</summary>
    public sealed class PlanSeg
    {
        public double X1, Y1, X2, Y2;
        public List<string> Sources = new List<string>();
        /// <summary>Wall thickness for centreline pieces (wide polylines / centerline_handles); 0 = a face line.</summary>
        public double Thickness;

        public PlanSeg() { }
        public PlanSeg(double x1, double y1, double x2, double y2, params string[] sources)
        {
            X1 = x1; Y1 = y1; X2 = x2; Y2 = y2;
            Sources.AddRange(sources);
        }

        public double Length => Math.Sqrt((X2 - X1) * (X2 - X1) + (Y2 - Y1) * (Y2 - Y1));
    }

    /// <summary>A door / window symbol (block, or loose lines and arcs) by its bounding box.</summary>
    public sealed class PlanSymbol
    {
        public string Kind; // "door" / "window"
        public double[] Min, Max;
        public List<string> Sources = new List<string>();
    }

    /// <summary>One straight wall: centreline from Origin along Dir, thickness, and the solid / open parts along it.</summary>
    public sealed class PlanWall
    {
        public double[] Origin; // a point of the centreline (s = 0)
        public double[] Dir;    // unit direction
        public double Thickness;
        /// <summary>Parts that are wall over the full height, [s0, s1] along Dir, sorted, disjoint.</summary>
        public List<double[]> Solid = new List<double[]>();
        public List<string> Sources = new List<string>();
        public string Mode; // "pair" (two face lines), "centerline", "width" (wide polyline)

        public double Start => Solid.Count > 0 ? Solid[0][0] : 0;
        public double End => Solid.Count > 0 ? Solid[Solid.Count - 1][1] : 0;
        public double[] At(double s) => new[] { Origin[0] + Dir[0] * s, Origin[1] + Dir[1] * s };
        public double AngleDeg => Math.Atan2(Dir[1], Dir[0]) * 180 / Math.PI;
    }

    /// <summary>A door or window in a wall: [S0, S1] along the wall, the wall kept below Bottom and above Top.</summary>
    public sealed class PlanOpening
    {
        public int Wall;
        public double S0, S1;
        public string Kind;  // "door" / "window"
        public string From;  // "gap" (both wall lines stop), "symbol" (symbol over a continuous wall), "given" (openings parameter)
        public double Bottom, Top; // relative to the floor
        public List<string> Sources = new List<string>();
        public double Width => S1 - S0;
    }

    public sealed class PlanSkip
    {
        public string Handle, Type, Reason;
        public PlanSkip(string handle, string type, string reason) { Handle = handle; Type = type; Reason = reason; }
    }

    /// <summary>A box of the result: centre (z relative to the floor), length along the wall, thickness, height, angle.</summary>
    public sealed class PlanBox
    {
        public double[] Center;
        public double Length, Width, Height, RotationDeg;
        public int Wall;
        public double Volume => Length * Width * Height;
    }

    /// <summary>Recognition settings, all in drawing units.</summary>
    public sealed class PlanOptions
    {
        public double MinThickness = ArchNumbers.WallMinThickness, MaxThickness = ArchNumbers.WallMaxThickness; // nâng cấp đợt I2
        /// <summary>Two points closer than this are the same point (gaps / overlaps of sloppy drawings).</summary>
        public double JoinTol = 5;
        /// <summary>Lines closer than this to each other's line are collinear.</summary>
        public double LineTol = 1;
        public double MinOpening = 300, MaxOpening = 6000;
        public double AngleTolDeg = 0.5;

        public static PlanOptions ForUnits(double mmPerUnit, double minThicknessMm, double maxThicknessMm)
        {
            double k = 1 / mmPerUnit;
            return new PlanOptions
            {
                MinThickness = minThicknessMm * k, MaxThickness = maxThicknessMm * k, JoinTol = 5 * k, LineTol = 1 * k,
                MinOpening = 300 * k, MaxOpening = 6000 * k,
            };
        }
    }

    public sealed class PlanResult
    {
        public List<PlanWall> Walls = new List<PlanWall>();
        public List<PlanOpening> Openings = new List<PlanOpening>();
        public List<PlanSkip> Skipped = new List<PlanSkip>();
        /// <summary>Gaps between two parts of one wall with no door / window symbol: left open, full height.</summary>
        public List<(int wall, double s0, double s1)> OpenGaps = new List<(int, double, double)>();
        /// <summary>Short end lines of the wall lines (door jambs, wall ends): used, not walls themselves.</summary>
        public int Caps;
        /// <summary>Gaps filled because another wall crosses them (a + junction drawn with broken lines).</summary>
        public int JunctionsFilled;
        /// <summary>
        /// Gaps beyond a wall's end, up to the wall it faces (a door next to a room corner, a door between a 220 and a
        /// 110 wall in line): [s0, s1] outside the wall's solid parts. Also in the gap list of AssignSymbols / OpenGaps.
        /// </summary>
        public List<(int wall, double s0, double s1)> EndGaps = new List<(int, double, double)>();
    }

    /// <summary>A solid of an earlier run on the result layers (rerun check of build_3d_from_plan).</summary>
    public sealed class Existing3d
    {
        public string Handle;
        public bool IsSlab;
        /// <summary>A solid on the column layer (nâng cấp đợt A): only compared with this run's columns.</summary>
        public bool IsColumn;
        public double[] Min, Max; // 3D box
    }

    public sealed class RerunCheck
    {
        /// <summary>Solids of an earlier run at this level over this plan: building again would double them.</summary>
        public List<string> Rerun = new List<string>();
        /// <summary>Walls of the storey below that this storey's slab cuts into (wall_height = storey height − slab).</summary>
        public List<string> SlabIntoWallsBelow = new List<string>();
        public double SlabIntoWallsBy;
    }

    /// <summary>
    /// 3D phase 3, AutoCAD-free part of build_3d_from_plan: recognises walls from the 2D lines of a floor plan
    /// (pairs of parallel face lines t apart like the ve-kien-truc skill draws them, centrelines with a thickness,
    /// wide polylines), the door / window openings (gaps between two parts of a wall, symbols over a wall, or given
    /// points) and splits every wall into boxes. Nothing is guessed: what is not understood goes to Skipped with a reason.
    /// </summary>
    public static class FloorPlanLogic
    {
        // limits shared with the assistant (agent/src/tools/plan3d.ts, PLAN3D_LIMITS)
        public const int MaxSourceEntities = 5000;
        public const int MaxSegments = 3000;
        public const int MaxSymbols = 1000;
        public const int MaxOpeningsGiven = 500;
        public const int MaxBoxes = 5000;
        public const int MaxReportItems = 100;
        public const double MinWallHeight = 100, MaxWallHeight = 100000;   // mm
        public const double MaxThicknessLimit = 3000;                       // mm
        public const double MaxSlabThickness = 5000;                        // mm

        // nâng cấp đợt I2: the default sizes live in ArchNumbers (one place); the names stay for the tools
        public static double DefaultWallHeight => ArchNumbers.WallHeight;
        public static double DefaultDoorHeight => ArchNumbers.DoorHeight;
        public static double DefaultSill => ArchNumbers.WindowSill;
        public static double DefaultWindowHeight => ArchNumbers.WindowHeight;
        public static double DefaultSlabThickness => ArchNumbers.SlabThickness;
        public static double DefaultMinThickness => ArchNumbers.WallMinThickness;
        public static double DefaultMaxThickness => ArchNumbers.WallMaxThickness;

        public static readonly string[] DefaultWallLayers = { "A-WALL" };
        public static readonly string[] DefaultDoorLayers = { "A-DOOR" };
        public static readonly string[] DefaultWindowLayers = { "A-WIND" };
        public static readonly string[] DefaultSlabLayers = { "A-SLAB", "A-FLOR" };

        /// <summary>Layers of the result (the "3D kiến trúc" skill uses the same names).</summary>
        public const string WallLayer3d = "A-WALL-3D", SlabLayer3d = "A-SLAB-3D";

        // ------------------------------------------------------------------ units, layers

        /// <summary>mm per drawing unit from INSUNITS (UnitsValue as int): 0 undefined → mm.</summary>
        public static double MmPerUnit(int insunits, out string name)
        {
            switch (insunits)
            {
                case 1: name = "inches"; return 25.4;
                case 2: name = "feet"; return 304.8;
                case 4: name = "millimeters"; return 1;
                case 5: name = "centimeters"; return 10;
                case 6: name = "meters"; return 1000;
                case 14: name = "decimeters"; return 100;
                case 0: name = "unitless (taken as millimeters)"; return 1;
                default: name = "unit " + insunits.ToString(CultureInfo.InvariantCulture) + " (taken as millimeters)"; return 1;
            }
        }

        /// <summary>Layer name matches one of the patterns (exact, case-insensitive; '*' and '?' wildcards).</summary>
        public static bool LayerMatches(string layer, IEnumerable<string> patterns)
        {
            if (layer == null) return false;
            foreach (var p in patterns)
            {
                if (string.IsNullOrEmpty(p)) continue;
                if (p.IndexOf('*') < 0 && p.IndexOf('?') < 0) { if (string.Equals(layer, p, StringComparison.OrdinalIgnoreCase)) return true; continue; }
                if (Glob(layer.ToUpperInvariant(), 0, p.ToUpperInvariant(), 0)) return true;
            }
            return false;
        }

        private static bool Glob(string s, int i, string p, int j)
        {
            while (j < p.Length)
            {
                if (p[j] == '*')
                {
                    for (int k = i; k <= s.Length; k++) if (Glob(s, k, p, j + 1)) return true;
                    return false;
                }
                if (i >= s.Length || (p[j] != '?' && p[j] != s[i])) return false;
                i++; j++;
            }
            return i == s.Length;
        }

        /// <summary>Door / window blocks of the ve-kien-truc skill by name (CUA-DI-900, CUA-SO-1200), on any layer.</summary>
        public static string KindOfBlockName(string name)
        {
            var n = (name ?? "").ToUpperInvariant();
            if (n.StartsWith("CUA-DI", StringComparison.Ordinal)) return "door";
            if (n.StartsWith("CUA-SO", StringComparison.Ordinal)) return "window";
            return null;
        }

        // ------------------------------------------------------------------ nâng cấp đợt A: layer guess, columns, storeys

        public static readonly string[] DefaultColumnLayers = { "A-COLS", "A-COL" };
        public const string ColumnLayer3d = "A-COLS-3D";
        /// <summary>A closed outline on a column layer bigger than this (mm, either side) is not a column (a room, a grid frame).</summary>
        public const double MaxColumnSize = 3000;
        public const int MaxColumns = 2000;
        public const int MaxStoreys = 50;
        public const int MaxLayerGuesses = 30;

        /// <summary>Upper case, Vietnamese marks removed (TƯỜNG → TUONG, Đ → D).</summary>
        public static string Fold(string s)
        {
            var d = (s ?? "").Replace('đ', 'd').Replace('Đ', 'D').Normalize(System.Text.NormalizationForm.FormD);
            var sb = new System.Text.StringBuilder(d.Length);
            foreach (var ch in d)
                if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark) sb.Append(ch);
            return sb.ToString().Normalize(System.Text.NormalizationForm.FormC).ToUpperInvariant();
        }

        /// <summary>
        /// What a layer name most likely holds on a floor plan drawn without the A-WALL / A-DOOR... convention:
        /// "wall", "door", "window", "slab", "column", "railing", or null. Only a guess for Claude to ASK the user about
        /// (never built from without their yes); result layers (…3D) and section / text layers are never guessed.
        /// </summary>
        public static string GuessLayerKind(string layer)
        {
            var f = Fold(layer);
            if (f.Length == 0 || f == "0" || f == "DEFPOINTS") return null;
            var tokens = System.Text.RegularExpressions.Regex.Split(f, "[^A-Z0-9]+").Where(t => t.Length > 0).ToList();
            var joined = string.Concat(tokens);
            bool Tok(params string[] w) => tokens.Any(t => w.Contains(t));
            // a word of the name starts with one of these (WALLS, TUONG220, DOORS…): "SIDEWALK" is not a wall, "OUTDOOR" not a door
            bool Starts(params string[] w) => tokens.Any(t => w.Any(x => t.StartsWith(x, StringComparison.Ordinal)));
            // words written apart or together (CUA SO, CUA_SO, CUASO)
            bool Joined(params string[] w) => w.Any(x => joined.Contains(x));
            // results of a 3D tool, text, dimensions, hatch patterns, axis / centre lines: not the outlines the tool reads
            if (Tok("3D") || joined.EndsWith("3D", StringComparison.Ordinal) ||
                Tok("TEXT", "TXT", "DIM", "DIMS", "CHU", "HATCH", "PATT", "PAT", "HAT", "SECT", "ELEV", "ANNO", "IDEN", "TAG", "TRUC", "TIM", "AXIS", "GRID", "CEN", "CENTER", "CL"))
                return null;
            if (Joined("LANCAN") || Tok("RAIL", "RAILS", "RAILING", "RAILINGS", "HANDRAIL", "HANDRAILS", "GUARDRAIL")) return "railing";
            if (Joined("CUASO") || Starts("WIND", "GLAZ") || Tok("WIN")) return "window";
            if (Joined("CUADI") || Starts("DOOR") || Tok("CUA", "DR")) return "door";
            if (Starts("COLUMN") || Tok("COT", "COL", "COLS")) return "column";
            if (Starts("SLAB", "FLOR", "FLOOR") || Tok("SAN")) return "slab";
            if (Starts("WALL", "TUONG") || Tok("XAY", "TG")) return "wall";
            return null;
        }

        /// <summary>A closed outline on a column layer: kept when no side is longer than MaxColumnSize mm.</summary>
        public static string ColumnSkipReason(double dxMm, double dyMm)
        {
            if (!(dxMm > 0) || !(dyMm > 0)) return "has no area in plan: not a column";
            if (dxMm > MaxColumnSize || dyMm > MaxColumnSize)
                return $"{Math.Round(dxMm)} × {Math.Round(dyMm)} mm is larger than a column ({MaxColumnSize} mm per side): not built; pass it in column_handles only if it really is one column";
            return null;
        }

        /// <summary>Column sizes in plan (mm, bounding box, smaller side first) with their counts, most frequent first: for the report.</summary>
        public static List<(double a, double b, int count)> ColumnSizeSummary(IEnumerable<(double dx, double dy)> sizesMm, int max = 20) =>
            sizesMm
                .Select(x => (a: Math.Round(Math.Min(x.dx, x.dy)), b: Math.Round(Math.Max(x.dx, x.dy))))
                .GroupBy(x => x)
                .Select(g => (g.Key.a, g.Key.b, count: g.Count()))
                .OrderByDescending(x => x.count).ThenBy(x => x.a).ThenBy(x => x.b)
                .Take(max)
                .ToList();

        /// <summary>
        /// Rerun check of the columns (all in drawing units): an earlier solid on the column layer that really overlaps one
        /// of this run's column outlines in plan and covers more than half of the column height [baseZ, baseZ + height]
        /// is the same column built again. Columns are only compared with columns: a column the user built inside a wall
        /// (same place in plan as the wall) is not a rerun of the wall, and the storey below never counts.
        /// </summary>
        public static List<string> ColumnRerun(IEnumerable<Existing3d> existing, IList<(double[] min, double[] max)> columns, double baseZ, double height, double tol)
        {
            var list = new List<string>();
            if (columns.Count == 0 || !(height > 0)) return list;
            foreach (var e in existing)
            {
                if (!e.IsColumn) continue;
                var emin = new[] { e.Min[0], e.Min[1] }; var emax = new[] { e.Max[0], e.Max[1] };
                if (!columns.Any(c => BoxesOverlapStrict(emin, emax, c.min, c.max, tol))) continue;
                if (ZOverlap(e.Min[2], e.Max[2], baseZ, baseZ + height) > 0.5 * height) list.Add(e.Handle);
            }
            return list;
        }

        /// <summary>One storey of a multi-storey build: its floor level (slab top) and wall height (mm).</summary>
        public sealed class Storey
        {
            public int Number;   // 1-based
            public double BaseZ; // mm
            public double WallHeight; // mm
            public bool RoofOnly; // the roof slab above the last storey
        }

        /// <summary>
        /// Levels of "dựng 3 tầng, mỗi tầng cao 3,3 m": storey k (0-based) starts at baseZ + k × storeyHeight; its walls
        /// are storeyHeight − slab high so the slab of the storey above sits on them (checklist L24). wallHeight
        /// given: it must fit (wall + slab ≤ storey). storeyHeight missing: wall + slab (wall default 3300).
        /// A roof slab (top at baseZ + n × storeyHeight) is added when roof is true.
        /// </summary>
        /// <summary>
        /// KTJ-19: the storey / wall heights a call builds with. Given in the call: those. Left out: the company standard in use (or the
        /// approved plan card, read through the same numbers) may hold the floor-to-floor height (arch.storey_height): then walls are
        /// storey − slab, unless the standard also holds its own wall height (then both, and Storeys refuses numbers that cannot build
        /// together). A plugin default never counts here (walls keep their default, storeys are wall + slab as before).
        /// </summary>
        public static (double? storey, double? wall, bool fromStandard, double? standardWall) HeightsFor(double? callStorey, double? callWall)
        {
            bool Std(string code) => CompanyNumbers.Source(code).Kind == "company_standard";
            // KTJ-21 (1): a call that gives the wall height and not the storey: storeys are wall + slab as before (never the standard's
            // storey, which would leave a gap or an overlap under the slab above)
            if (callStorey != null || callWall != null) return (callStorey, callWall, false, null);
            // KTJ-24: the approved plan card's heights count as the call's (the user may have changed them on the card); a card with the
            // wall height and no storey height: storeys are wall + slab, never the standard's storey height
            double? cardStorey = ParamPlan.ApprovedValue("arch.storey_height"), cardWall = ParamPlan.ApprovedValue("arch.wall_height");
            if (cardStorey != null || cardWall != null) return (cardStorey, cardWall, false, null);
            if (!Std("arch.storey_height")) return (null, null, false, null);
            // KTJ-21 (2): from the standard the storey height wins: walls = storey − slab; its own wall height is only reported when it differs
            return (CompanyNumbers.Value("arch.storey_height"), null, true, Std("arch.wall_height") ? CompanyNumbers.Value("arch.wall_height") : (double?)null);
        }

        /// <summary>KTJ-21: the note when the standard's wall height is not storey − slab (the walls follow the storey height).</summary>
        public static string StandardWallNote(double storey, double? standardWall, double slab) =>
            standardWall.HasValue && Math.Abs(standardWall.Value + slab - storey) > 0.5
                ? $"bộ chuẩn có chiều cao tường {standardWall.Value:0.#} mm khác tầng − sàn = {storey - slab:0.#} mm; đã dựng tường {storey - slab:0.#} mm (theo chiều cao tầng)"
                : null;

        public static List<Storey> Storeys(int count, double? storeyHeight, double? wallHeight, double slab, double baseZ, bool roof, string tool = "build_3d_from_plan")
        {
            if (count < 1 || count > MaxStoreys) throw ToolException.Invalid($"{tool}: storeys must be 1–{MaxStoreys} (got {count}).");
            double sh, wh;
            if (storeyHeight.HasValue)
            {
                sh = storeyHeight.Value;
                if (!(sh > slab + MinWallHeight - 1e-9) || sh > MaxWallHeight)
                    throw ToolException.Invalid($"{tool}: storey_height must be more than slab_thickness + {MinWallHeight} mm and at most {MaxWallHeight} mm (got {sh}, slab {slab}).");
                wh = wallHeight ?? sh - slab;
                if (wh + slab > sh + 1e-6)
                    throw ToolException.Invalid($"{tool}: wall_height {wh} + slab_thickness {slab} is more than storey_height {sh}: the slab above would cut into the walls. Leave wall_height out (it becomes storey_height − slab_thickness = {sh - slab}).");
            }
            else
            {
                wh = wallHeight ?? DefaultWallHeight;
                sh = wh + slab;
            }
            var list = new List<Storey>();
            for (int k = 0; k < count; k++) list.Add(new Storey { Number = k + 1, BaseZ = baseZ + k * sh, WallHeight = wh });
            if (roof) list.Add(new Storey { Number = count + 1, BaseZ = baseZ + count * sh, WallHeight = wh, RoofOnly = true });
            return list;
        }

        /// <summary>
        /// Several levels (storeys, or one storey + roof slab) with slab "auto" but no slab outline on the plan: the walls
        /// are storey − slab high, so without slabs every storey would stand slab_thickness above the walls below (a gap
        /// all around), and a second call would be refused as "already built". Asked before building: the message, or null.
        /// </summary>
        public static string StoreysWithoutSlab(int levels, string slabMode, int slabOutlines, double slabMm, string tool = "build_3d_from_plan")
        {
            if (levels < 2 || slabMode != "auto" || slabOutlines > 0 || !(slabMm > 0)) return null;
            return $"{tool}: several levels (storeys / roof slab), but no closed slab outline on the slab layers and no slab_handles: without slabs the walls of each storey " +
                   $"(storey_height − slab_thickness) would stop {slabMm} mm below the storey above. Ask the user, then call again with slab \"bbox\" " +
                   "(one slab under the walls' bounding box per storey), slab_handles (the slab outline), or slab \"none\" (no slabs: the walls fill the whole storey height).";
        }

        /// <summary>
        /// One storey whose wall height comes from storey_height (storey − slab) with slab "auto" but no slab outline on
        /// the plan (KT2-21): the walls would be slab_thickness lower with no slab on them, and the next storey would stand
        /// that much above them. Asked before building, like StoreysWithoutSlab: the message, or null.
        /// </summary>
        public static string StoreyWithoutSlab(bool wallFromStoreyHeight, string slabMode, int slabOutlines, double slabMm, string tool = "build_3d_from_plan")
        {
            if (!wallFromStoreyHeight || slabMode != "auto" || slabOutlines > 0 || !(slabMm > 0)) return null;
            return $"{tool}: storey_height is given (walls = storey_height − slab_thickness), but there is no closed slab outline on the slab layers and no slab_handles: " +
                   $"the walls would stop {slabMm} mm below the next storey with no slab on them. Ask the user, then call again with slab \"bbox\" " +
                   "(one slab under the walls' bounding box), slab_handles (the slab outline), or slab \"none\" (no slab: the walls fill the whole storey height).";
        }

        /// <summary>mm → drawing units by INSUNITS, like the heights of the 3D tools (KT2-10: the level spacing of array_rect).</summary>
        public static double ToDrawingUnits(double mm, int insunits) => mm / MmPerUnit(insunits, out _);

        /// <summary>
        /// The same closed outline drawn twice (KT2-11, columns): the same box in plan (within tol, drawing units) and the
        /// same area, like SameRegion of the slabs. An area that could not be read (≤ 0) never matches.
        /// </summary>
        public static bool SameOutline(double[] minA, double[] maxA, double areaA, double[] minB, double[] maxB, double areaB, double tol)
        {
            if (minA == null || maxA == null || minB == null || maxB == null) return false;
            if (!(areaA > 0) || !(areaB > 0) || Math.Abs(areaA - areaB) > 1e-6 * Math.Max(areaA, areaB)) return false;
            return Math.Abs(minA[0] - minB[0]) <= tol && Math.Abs(minA[1] - minB[1]) <= tol &&
                   Math.Abs(maxA[0] - maxB[0]) <= tol && Math.Abs(maxA[1] - maxB[1]) <= tol;
        }

        /// <summary>
        /// How a guessed layer may be used, for the report (KT2-22): the plan layers go into their *_layers parameter after
        /// the user's yes (the assistant refuses the build before); a layer guessed as a railing has no such gate, so the
        /// hint itself says to ask first.
        /// </summary>
        public static string GuessUse(string kind) =>
            kind == "railing"
                ? "ask the user first (request_confirmation naming this layer); build_railing along its lines only after their yes"
                : kind + "_layers";

        // ------------------------------------------------------------------ heights

        public sealed class Heights
        {
            public double Wall = DefaultWallHeight, Door = DefaultDoorHeight, Sill = DefaultSill, Window = DefaultWindowHeight, Slab = DefaultSlabThickness;
        }

        /// <summary>Checks the heights (mm) for Claude; a door as high as the wall leaves no lintel (allowed).</summary>
        public static void CheckHeights(Heights h, string tool = "build_3d_from_plan")
        {
            if (h.Wall < MinWallHeight || h.Wall > MaxWallHeight)
                throw ToolException.Invalid($"{tool}: wall_height must be {MinWallHeight}–{MaxWallHeight} mm (got {h.Wall}).");
            if (h.Door <= 0 || h.Door > h.Wall)
                throw ToolException.Invalid($"{tool}: door_height must be > 0 and at most wall_height ({h.Wall}); got {h.Door}.");
            if (h.Sill < 0 || h.Window <= 0 || h.Sill + h.Window > h.Wall)
                throw ToolException.Invalid($"{tool}: window_sill + window_height must fit in the wall (0 ≤ sill, sill + height ≤ {h.Wall}); got {h.Sill} + {h.Window}.");
            if (h.Slab < 0 || h.Slab > MaxSlabThickness)
                throw ToolException.Invalid($"{tool}: slab_thickness must be 0–{MaxSlabThickness} mm (0 = no slab); got {h.Slab}.");
        }

        // ------------------------------------------------------------------ geometry helpers

        private static double Angle(PlanSeg s)
        {
            double a = Math.Atan2(s.Y2 - s.Y1, s.X2 - s.X1);
            if (a < 0) a += Math.PI;
            if (a >= Math.PI) a -= Math.PI;
            return a;
        }

        private static bool Parallel(double a, double b, double tolRad)
        {
            double d = Math.Abs(a - b);
            return d < tolRad || Math.PI - d < tolRad;
        }

        private static double[] Unit(PlanSeg s)
        {
            double l = s.Length;
            return new[] { (s.X2 - s.X1) / l, (s.Y2 - s.Y1) / l };
        }

        private static double Dist(double ax, double ay, double bx, double by) => Math.Sqrt((ax - bx) * (ax - bx) + (ay - by) * (ay - by));

        /// <summary>Point of the wall frame: s along the wall from its origin, p across (left of Dir positive).</summary>
        private static (double s, double p) ToFrame(PlanWall w, double x, double y)
        {
            double dx = x - w.Origin[0], dy = y - w.Origin[1];
            return (dx * w.Dir[0] + dy * w.Dir[1], -dx * w.Dir[1] + dy * w.Dir[0]);
        }

        // ------------------------------------------------------------------ clean / merge lines

        /// <summary>
        /// Drops tiny pieces and merges collinear pieces that overlap or nearly touch (duplicated lines, lines broken
        /// in several pieces, small gaps of a sloppy drawing).
        /// </summary>
        public static List<PlanSeg> MergeCollinear(IEnumerable<PlanSeg> input, PlanOptions o)
        {
            var segs = input.Where(s => s.Length > o.JoinTol).ToList();
            double tolRad = o.AngleTolDeg * Math.PI / 180;
            var used = new bool[segs.Count];
            var result = new List<PlanSeg>();
            // group by direction + offset of the line: sort by angle so groups stay small
            var order = Enumerable.Range(0, segs.Count).OrderBy(i => Angle(segs[i])).ToList();
            for (int oi = 0; oi < order.Count; oi++)
            {
                int i = order[oi];
                if (used[i]) continue;
                var baseSeg = segs[i];
                var u = Unit(baseSeg);
                double ai = Angle(baseSeg);
                var members = new List<int> { i };
                used[i] = true;
                for (int oj = 0; oj < order.Count; oj++)
                {
                    int j = order[oj];
                    if (used[j]) continue;
                    var sj = segs[j];
                    if (sj.Thickness != baseSeg.Thickness) continue;
                    if (!Parallel(ai, Angle(sj), tolRad)) continue;
                    double p1 = -(sj.X1 - baseSeg.X1) * u[1] + (sj.Y1 - baseSeg.Y1) * u[0];
                    double p2 = -(sj.X2 - baseSeg.X1) * u[1] + (sj.Y2 - baseSeg.Y1) * u[0];
                    if (Math.Abs(p1) > o.LineTol || Math.Abs(p2) > o.LineTol) continue;
                    members.Add(j);
                    used[j] = true;
                }
                // intervals along u
                var iv = members.Select(m =>
                {
                    var s = segs[m];
                    double t1 = (s.X1 - baseSeg.X1) * u[0] + (s.Y1 - baseSeg.Y1) * u[1];
                    double t2 = (s.X2 - baseSeg.X1) * u[0] + (s.Y2 - baseSeg.Y1) * u[1];
                    return (a: Math.Min(t1, t2), b: Math.Max(t1, t2), src: s.Sources);
                }).OrderBy(x => x.a).ToList();
                double ca = iv[0].a, cb = iv[0].b;
                var csrc = new List<string>(iv[0].src);
                void Flush()
                {
                    result.Add(new PlanSeg
                    {
                        X1 = baseSeg.X1 + u[0] * ca, Y1 = baseSeg.Y1 + u[1] * ca,
                        X2 = baseSeg.X1 + u[0] * cb, Y2 = baseSeg.Y1 + u[1] * cb,
                        Sources = csrc.Distinct().ToList(), Thickness = baseSeg.Thickness,
                    });
                }
                for (int k = 1; k < iv.Count; k++)
                {
                    if (iv[k].a <= cb + o.JoinTol) { cb = Math.Max(cb, iv[k].b); csrc.AddRange(iv[k].src); }
                    else { Flush(); ca = iv[k].a; cb = iv[k].b; csrc = new List<string>(iv[k].src); }
                }
                Flush();
            }
            return result;
        }

        // ------------------------------------------------------------------ walls from face-line pairs

        private sealed class Rect
        {
            public double[] C0, C1; // centreline ends
            public double T;
            public List<string> Src = new List<string>();
            public string Mode;
        }

        /// <summary>A segment k joins the ends (x1,y1) and (x2,y2) (an end cap / door jamb), either way round.</summary>
        private static bool Joins(PlanSeg k, double x1, double y1, double x2, double y2, double tol) =>
            (Dist(k.X1, k.Y1, x1, y1) <= tol && Dist(k.X2, k.Y2, x2, y2) <= tol) ||
            (Dist(k.X2, k.Y2, x1, y1) <= tol && Dist(k.X1, k.Y1, x2, y2) <= tol);

        /// <summary>
        /// Wall rectangles from pairs of parallel face lines MinThickness–MaxThickness apart. A pair counts when the
        /// lines overlap by at least the thickness, or by less when a cap (jamb line) closes an end — so the two jambs
        /// of an opening never become a wall. A line between the two lines blocks the pair (only nearest neighbours).
        /// The longer line's overhang (up to the thickness) is added at each end: that fills L corners and T joints.
        /// </summary>
        private static List<Rect> PairRects(List<PlanSeg> segs, PlanOptions o, bool[] usedOut, List<PlanSkip> skips = null)
        {
            double tolRad = o.AngleTolDeg * Math.PI / 180;
            var cands = new List<(int i, int j, Rect r, List<int> caps)>();
            var ang = segs.Select(Angle).ToArray();
            for (int i = 0; i < segs.Count; i++)
            {
                var si = segs[i];
                var u = Unit(si);
                double li = si.Length;
                for (int j = i + 1; j < segs.Count; j++)
                {
                    if (!Parallel(ang[i], ang[j], tolRad)) continue;
                    var sj = segs[j];
                    double p1 = -(sj.X1 - si.X1) * u[1] + (sj.Y1 - si.Y1) * u[0];
                    double p2 = -(sj.X2 - si.X1) * u[1] + (sj.Y2 - si.Y1) * u[0];
                    if (Math.Abs(p1 - p2) > 2 * o.LineTol + li * Math.Sin(tolRad)) continue;
                    double off = (p1 + p2) / 2, d = Math.Abs(off);
                    if (d < o.MinThickness - o.LineTol || d > o.MaxThickness + o.LineTol) continue;
                    double t1 = (sj.X1 - si.X1) * u[0] + (sj.Y1 - si.Y1) * u[1];
                    double t2 = (sj.X2 - si.X1) * u[0] + (sj.Y2 - si.Y1) * u[1];
                    double ja = Math.Min(t1, t2), jb = Math.Max(t1, t2);
                    double o0 = Math.Max(0, ja), o1 = Math.Min(li, jb);
                    double ov = o1 - o0;
                    if (ov <= o.JoinTol) continue;
                    var caps = new List<int>();
                    if (ov < d - o.LineTol)
                    {
                        // short piece: only with a cap at an end (a pier between two openings), never two jambs facing each other.
                        // The longer line may run past by at most the thickness (a pier at a room corner): a jamb line next to
                        // a long face of the wall across is not a 330 / 420 "wall" (KT-17)
                        double over0 = o0 - Math.Min(0, ja), over1 = Math.Max(li, jb) - o1;
                        if (over0 > d + o.JoinTol || over1 > d + o.JoinTol) continue;
                        foreach (var end in new[] { o0, o1 })
                        {
                            double ax = si.X1 + u[0] * end, ay = si.Y1 + u[1] * end;
                            double bx = ax - u[1] * off, by = ay + u[0] * off;
                            for (int k = 0; k < segs.Count; k++)
                                if (k != i && k != j && Joins(segs[k], ax, ay, bx, by, 2 * o.JoinTol)) caps.Add(k);
                        }
                        if (caps.Count == 0) continue;
                    }
                    // nearest neighbours only: another parallel line between them over most of the overlap blocks the pair
                    bool blocked = false;
                    for (int k = 0; k < segs.Count && !blocked; k++)
                    {
                        if (k == i || k == j || !Parallel(ang[i], ang[k], tolRad)) continue;
                        var sk = segs[k];
                        double q1 = -(sk.X1 - si.X1) * u[1] + (sk.Y1 - si.Y1) * u[0];
                        double q2 = -(sk.X2 - si.X1) * u[1] + (sk.Y2 - si.Y1) * u[0];
                        double q = (q1 + q2) / 2;
                        if (Math.Abs(q1 - q2) > 2 * o.LineTol + li * Math.Sin(tolRad)) continue;
                        if (!(Math.Abs(q) > o.LineTol && Math.Abs(q - off) > o.LineTol && Math.Sign(q) == Math.Sign(off) && Math.Abs(q) < d)) continue;
                        double r1 = (sk.X1 - si.X1) * u[0] + (sk.Y1 - si.Y1) * u[1];
                        double r2 = (sk.X2 - si.X1) * u[0] + (sk.Y2 - si.Y1) * u[1];
                        double kov = Math.Min(o1, Math.Max(r1, r2)) - Math.Max(o0, Math.Min(r1, r2));
                        if (kov > 0.5 * ov) blocked = true;
                    }
                    if (blocked) continue;
                    double e0 = Math.Min(o0 - Math.Min(0, ja), d), e1 = Math.Min(Math.Max(li, jb) - o1, d);
                    // the overhang fills an L corner / T joint; where a line closes the shorter line's end towards the
                    // longer one (a thickness step, a jamb) the wall stops there: no bump outside the drawn faces
                    if (e0 > o.JoinTol && EndClosed(segs, i, j, si, u, off, o0, ja > 0 ? off : 0, ja > 0 ? 0 : off, o)) e0 = 0;
                    if (e1 > o.JoinTol && EndClosed(segs, i, j, si, u, off, o1, jb < li ? off : 0, jb < li ? 0 : off, o)) e1 = 0;
                    double c = off / 2;
                    var nx = -u[1]; var ny = u[0];
                    cands.Add((i, j, new Rect
                    {
                        C0 = new[] { si.X1 + u[0] * (o0 - e0) + nx * c, si.Y1 + u[1] * (o0 - e0) + ny * c },
                        C1 = new[] { si.X1 + u[0] * (o1 + e1) + nx * c, si.Y1 + u[1] * (o1 + e1) + ny * c },
                        T = d,
                        Src = si.Sources.Concat(sj.Sources).Distinct().ToList(),
                        Mode = "pair",
                    }, caps));
                }
            }
            // the jambs that close a short pier are its caps, not a wall across it
            var capOf = new HashSet<int>(cands.SelectMany(c => c.caps));
            cands = cands.Where(c => !(capOf.Contains(c.i) && capOf.Contains(c.j))).ToList();
            // the space between two walls side by side (a shaft, a joint 50–600 wide) is no wall: a pair whose two lines
            // both have a wall on their other side too is dropped and reported (a face line has wall on one side only)
            var middle = new HashSet<int>();
            for (int a = 0; a < cands.Count; a++)
            {
                var c = cands[a];
                bool OtherSide(int line)
                {
                    var s = segs[line];
                    var n = Unit(s);
                    double Side(Rect r) => -((r.C0[0] + r.C1[0]) / 2 - s.X1) * n[1] + ((r.C0[1] + r.C1[1]) / 2 - s.Y1) * n[0];
                    double mine = Side(c.r);
                    for (int b = 0; b < cands.Count; b++)
                    {
                        if (b == a || (cands[b].i != line && cands[b].j != line)) continue;
                        if (Math.Sign(Side(cands[b].r)) == Math.Sign(mine)) continue;
                        if (OverlapAlong(c.r, cands[b].r) > 0.5 * Math.Min(RectLength(c.r), RectLength(cands[b].r))) return true;
                    }
                    return false;
                }
                if (OtherSide(c.i) && OtherSide(c.j)) middle.Add(a);
            }
            var rects = new List<Rect>();
            for (int a = 0; a < cands.Count; a++)
            {
                var c = cands[a];
                if (middle.Contains(a))
                {
                    skips?.Add(new PlanSkip(string.Join(", ", c.r.Src.Take(4)), "LINE PAIR",
                        $"the {Fmt(c.r.T)} space between two walls side by side (both lines are faces of other walls): not built as a wall; pass the lines in wall_handles if it is one"));
                    continue;
                }
                rects.Add(c.r);
                usedOut[c.i] = true;
                usedOut[c.j] = true;
            }
            return rects;
        }

        private static double RectLength(Rect r) => Dist(r.C0[0], r.C0[1], r.C1[0], r.C1[1]);

        /// <summary>Length along a's axis where the parallel rectangle b lies beside a.</summary>
        private static double OverlapAlong(Rect a, Rect b)
        {
            double l = RectLength(a);
            if (l < 1e-12) return 0;
            double ux = (a.C1[0] - a.C0[0]) / l, uy = (a.C1[1] - a.C0[1]) / l;
            double t0 = (b.C0[0] - a.C0[0]) * ux + (b.C0[1] - a.C0[1]) * uy;
            double t1 = (b.C1[0] - a.C0[0]) * ux + (b.C1[1] - a.C0[1]) * uy;
            return Math.Min(l, Math.Max(t0, t1)) - Math.Max(0, Math.Min(t0, t1));
        }

        /// <summary>
        /// A line other than i / j starts at the shorter face line's end (at t along si, across pShort) and goes
        /// towards the longer line (pLong) — a thickness step or a jamb: that end of the wall is closed.
        /// </summary>
        private static bool EndClosed(List<PlanSeg> segs, int i, int j, PlanSeg si, double[] u, double off, double t, double pShort, double pLong, PlanOptions o)
        {
            double ex = si.X1 + u[0] * t - u[1] * pShort, ey = si.Y1 + u[1] * t + u[0] * pShort;
            double d = Math.Abs(off), dir = Math.Sign(pLong - pShort);
            for (int k = 0; k < segs.Count; k++)
            {
                if (k == i || k == j) continue;
                var sk = segs[k];
                foreach (var (ax, ay, bx, by) in new[] { (sk.X1, sk.Y1, sk.X2, sk.Y2), (sk.X2, sk.Y2, sk.X1, sk.Y1) })
                {
                    if (Dist(ax, ay, ex, ey) > 2 * o.JoinTol) continue;
                    double bt = (bx - si.X1) * u[0] + (by - si.Y1) * u[1];
                    double bp = -(bx - si.X1) * u[1] + (by - si.Y1) * u[0];
                    double q = (bp - pShort) * dir;
                    if (Math.Abs(bt - t) <= 2 * o.JoinTol && q > o.LineTol && q <= d + o.LineTol) return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Wall rectangles from centrelines with a thickness (centerline_handles, wide polylines): an end that meets
        /// another centreline's end is extended by half the thickness so L corners close.
        /// </summary>
        private static List<Rect> CenterRects(List<PlanSeg> segs, PlanOptions o)
        {
            var rects = new List<Rect>();
            for (int i = 0; i < segs.Count; i++)
            {
                var s = segs[i];
                var u = Unit(s);
                // extended by half the thickness of the wall it meets (its outer face), not its own: an L of a 100
                // and a 300 wall closes without the thin wall sticking out of the thick one
                // (a straight continuation with another thickness is a step: not extended)
                double Meets(double x, double y) => segs.Where((k, j) => j != i && !Parallel(Angle(k), Angle(s), o.AngleTolDeg * Math.PI / 180) &&
                        (Dist(k.X1, k.Y1, x, y) <= o.JoinTol || Dist(k.X2, k.Y2, x, y) <= o.JoinTol))
                    .Select(k => k.Thickness / 2).DefaultIfEmpty(0).Max();
                double e0 = Meets(s.X1, s.Y1), e1 = Meets(s.X2, s.Y2);
                rects.Add(new Rect
                {
                    C0 = new[] { s.X1 - u[0] * e0, s.Y1 - u[1] * e0 },
                    C1 = new[] { s.X2 + u[0] * e1, s.Y2 + u[1] * e1 },
                    T = s.Thickness,
                    Src = new List<string>(s.Sources),
                    Mode = "centerline",
                });
            }
            return rects;
        }

        /// <summary>Rectangles on one line with the same thickness become one wall; the space between two parts is a gap.</summary>
        private static List<PlanWall> MergeRects(List<Rect> rects, PlanOptions o)
        {
            double tolRad = o.AngleTolDeg * Math.PI / 180;
            var used = new bool[rects.Count];
            var walls = new List<PlanWall>();
            for (int i = 0; i < rects.Count; i++)
            {
                if (used[i]) continue;
                var r = rects[i];
                var seg = new PlanSeg(r.C0[0], r.C0[1], r.C1[0], r.C1[1]);
                if (seg.Length <= o.JoinTol) { used[i] = true; continue; }
                var u = Unit(seg);
                double ai = Angle(seg);
                var w = new PlanWall { Origin = r.C0, Dir = u, Thickness = r.T, Mode = r.Mode };
                var iv = new List<double[]>();
                for (int j = i; j < rects.Count; j++)
                {
                    if (used[j]) continue;
                    var q = rects[j];
                    var qs = new PlanSeg(q.C0[0], q.C0[1], q.C1[0], q.C1[1]);
                    if (qs.Length <= o.JoinTol) continue;
                    if (Math.Abs(q.T - r.T) > 2 * o.LineTol || !Parallel(ai, Angle(qs), tolRad)) continue;
                    var (s0, p0) = ToFrame(w, q.C0[0], q.C0[1]);
                    var (s1, p1) = ToFrame(w, q.C1[0], q.C1[1]);
                    if (Math.Abs(p0) > 2 * o.LineTol || Math.Abs(p1) > 2 * o.LineTol) continue;
                    used[j] = true;
                    iv.Add(new[] { Math.Min(s0, s1), Math.Max(s0, s1) });
                    w.Sources.AddRange(q.Src);
                    if (q.Mode != w.Mode) w.Mode = "mixed";
                }
                iv.Sort((a, b) => a[0].CompareTo(b[0]));
                foreach (var x in iv)
                {
                    if (w.Solid.Count > 0 && x[0] <= w.Solid[w.Solid.Count - 1][1] + o.JoinTol)
                        w.Solid[w.Solid.Count - 1][1] = Math.Max(w.Solid[w.Solid.Count - 1][1], x[1]);
                    else w.Solid.Add(new[] { x[0], x[1] });
                }
                w.Sources = w.Sources.Distinct().ToList();
                walls.Add(w);
            }
            return walls;
        }

        // ------------------------------------------------------------------ recognition

        /// <summary>
        /// Walls from face lines (pairs) and centreline pieces (Thickness > 0), the openings from the gaps and the
        /// symbols, and what was skipped. Lines are in drawing units; o too.
        /// </summary>
        public static PlanResult Recognize(IList<PlanSeg> faceLines, IList<PlanSeg> centerLines, IList<PlanSymbol> symbols, PlanOptions o)
        {
            var res = new PlanResult();
            var faces = MergeCollinear(faceLines ?? new List<PlanSeg>(), o);
            var centers = MergeCollinear(centerLines ?? new List<PlanSeg>(), o);
            var usedFace = new bool[faces.Count];
            var rects = PairRects(faces, o, usedFace, res.Skipped);
            rects.AddRange(CenterRects(centers, o));
            res.Walls = MergeRects(rects, o);
            DropWallsInsideWalls(res, o);
            FindEndGaps(res, o);

            // face lines without a partner: a short end line between paired lines is a cap (door jamb / wall end)
            var pairedEnds = new List<double[]>();
            for (int i = 0; i < faces.Count; i++)
                if (usedFace[i]) { pairedEnds.Add(new[] { faces[i].X1, faces[i].Y1 }); pairedEnds.Add(new[] { faces[i].X2, faces[i].Y2 }); }
            bool NearEnd(double x, double y) => pairedEnds.Any(e => Dist(e[0], e[1], x, y) <= 2 * o.JoinTol) || res.Walls.Any(w => InsideWall(w, x, y, o.JoinTol * 2));
            for (int i = 0; i < faces.Count; i++)
            {
                if (usedFace[i]) continue;
                var s = faces[i];
                if (s.Length <= o.MaxThickness + o.LineTol && NearEnd(s.X1, s.Y1) && NearEnd(s.X2, s.Y2)) { res.Caps++; continue; }
                foreach (var h in s.Sources.Distinct())
                    res.Skipped.Add(new PlanSkip(h, "LINE", $"no parallel wall line {Fmt(o.MinThickness)}–{Fmt(o.MaxThickness)} away (a single line, or a wall thickness outside min_thickness–max_thickness): not a wall"));
            }

            AssignSymbols(res, symbols ?? new List<PlanSymbol>(), o);
            FillJunctions(res, o);
            return res;
        }

        private static string Fmt(double v) => Math.Round(v, 2).ToString(CultureInfo.InvariantCulture);

        /// <summary>
        /// A "wall" lying wholly inside a thicker parallel wall is made of lines drawn inside that wall (window panes,
        /// hatch-like lines on the wall layer): not built, reported, so a window drawn that way is not lost silently.
        /// </summary>
        private static void DropWallsInsideWalls(PlanResult res, PlanOptions o)
        {
            double tolRad = o.AngleTolDeg * Math.PI / 180;
            var drop = new List<int>();
            var reported = new HashSet<string>();
            for (int i = 0; i < res.Walls.Count; i++)
            {
                var w = res.Walls[i];
                for (int k = 0; k < res.Walls.Count; k++)
                {
                    if (k == i || drop.Contains(k)) continue;
                    var x = res.Walls[k];
                    if (x.Thickness <= w.Thickness + o.LineTol) continue;
                    double cross = Math.Abs(x.Dir[0] * w.Dir[1] - x.Dir[1] * w.Dir[0]);
                    if (cross > Math.Sin(tolRad)) continue;
                    bool inside = w.Solid.All(iv =>
                    {
                        var a = w.At(iv[0]); var b = w.At(iv[1]);
                        var (sa, pa) = ToFrame(x, a[0], a[1]);
                        var (sb, pb) = ToFrame(x, b[0], b[1]);
                        double half = x.Thickness / 2 + o.LineTol;
                        return Math.Abs(pa) + w.Thickness / 2 <= half && Math.Abs(pb) + w.Thickness / 2 <= half &&
                               x.Solid.Any(xv => Math.Min(sa, sb) >= xv[0] - o.JoinTol && Math.Max(sa, sb) <= xv[1] + o.JoinTol);
                    });
                    if (!inside) continue;
                    drop.Add(i);
                    var own = w.Sources.Except(x.Sources).ToList();
                    foreach (var h in own.Count > 0 ? own : w.Sources)
                        if (reported.Add(h)) res.Skipped.Add(new PlanSkip(h, "LINE", $"lines {Fmt(w.Thickness)} apart lying inside wall {k} ({Fmt(x.Thickness)} thick): not a wall of its own — a window or other symbol drawn on the wall layer? Put it on the window / door layer, or pass it in 'openings'"));
                    break;
                }
            }
            if (drop.Count == 0) return;
            res.Walls = res.Walls.Where((w, i) => !drop.Contains(i)).ToList();
        }

        /// <summary>
        /// The τ range (along w's direction dir from w's point at sEnd, offset p across) inside the solid part [a, b]
        /// of wall x; null when the ray misses it.
        /// </summary>
        private static (double t0, double t1)? RayInPart(PlanWall w, double sEnd, int dir, double p, PlanWall x, double a, double b)
        {
            var n = new[] { -w.Dir[1], w.Dir[0] };
            var start = w.At(sEnd);
            double ox = start[0] + n[0] * p, oy = start[1] + n[1] * p;
            double dx = w.Dir[0] * dir, dy = w.Dir[1] * dir;
            var (s0, p0) = ToFrame(x, ox, oy);
            // derivatives of (s, p) of x per unit τ
            double ds = dx * x.Dir[0] + dy * x.Dir[1], dp = -dx * x.Dir[1] + dy * x.Dir[0];
            double lo = double.NegativeInfinity, hi = double.PositiveInfinity;
            bool Range(double v0, double dv, double min, double max)
            {
                if (Math.Abs(dv) < 1e-12) return v0 >= min && v0 <= max;
                double ta = (min - v0) / dv, tb = (max - v0) / dv;
                lo = Math.Max(lo, Math.Min(ta, tb)); hi = Math.Min(hi, Math.Max(ta, tb));
                return true;
            }
            if (!Range(s0, ds, a, b) || !Range(p0, dp, -x.Thickness / 2, x.Thickness / 2) || hi < lo) return null;
            return (lo, hi);
        }

        /// <summary>
        /// Gaps at wall ends (KT-11, KT-18): beyond a wall's end, the distance to the wall it faces — a wall across it
        /// that blocks its whole width (a door next to a room corner: the jamb is the wall's end, the other side is the
        /// face of the wall across), or a wall in line with another thickness (220 | door | 110: the gap goes to the
        /// thinner one). MinOpening–MaxOpening long → an end gap (then a door / window gap, or an open gap).
        /// </summary>
        private static void FindEndGaps(PlanResult res, PlanOptions o)
        {
            double tolRad = o.AngleTolDeg * Math.PI / 180;
            for (int wi = 0; wi < res.Walls.Count; wi++)
            {
                var w = res.Walls[wi];
                if (w.Solid.Count == 0) continue;
                double half = w.Thickness / 2;
                foreach (var (sEnd, dir) in new[] { (w.End, 1), (w.Start, -1) })
                {
                    double best = double.PositiveInfinity;
                    bool mine = true;
                    for (int k = 0; k < res.Walls.Count; k++)
                    {
                        if (k == wi) continue;
                        var x = res.Walls[k];
                        double cross = Math.Abs(x.Dir[0] * w.Dir[1] - x.Dir[1] * w.Dir[0]);
                        if (cross < Math.Sin(tolRad))
                        {
                            // in line: its strip covers this wall's middle, its near part starts beyond this end
                            var c = x.At(0);
                            var (_, px) = ToFrame(w, c[0], c[1]);
                            double pov = Math.Min(half, px + x.Thickness / 2) - Math.Max(-half, px - x.Thickness / 2);
                            if (pov < 0.5 * Math.Min(w.Thickness, x.Thickness)) continue;
                            foreach (var iv in x.Solid)
                            {
                                var a = x.At(iv[0]); var b = x.At(iv[1]);
                                double sa = ToFrame(w, a[0], a[1]).s, sb = ToFrame(w, b[0], b[1]).s;
                                double near = dir > 0 ? Math.Min(sa, sb) - sEnd : sEnd - Math.Max(sa, sb);
                                if (near < -o.JoinTol) continue;
                                if (near < best)
                                {
                                    best = near;
                                    // one gap for the pair: the thinner wall (the same thickness: the lower index) owns it
                                    mine = w.Thickness < x.Thickness - o.LineTol || (Math.Abs(w.Thickness - x.Thickness) <= o.LineTol && wi < k);
                                }
                            }
                            continue;
                        }
                        // across: every ray over this wall's width must hit the same part of x
                        foreach (var iv in x.Solid)
                        {
                            double hit = double.NegativeInfinity;
                            bool all = true;
                            foreach (var p in new[] { -0.9 * half, 0, 0.9 * half })
                            {
                                var r = RayInPart(w, sEnd, dir, p, x, iv[0], iv[1]);
                                if (r == null || r.Value.t1 < -o.JoinTol) { all = false; break; }
                                hit = Math.Max(hit, r.Value.t0);
                            }
                            if (!all) continue;
                            hit = Math.Max(hit, 0);
                            if (hit < best) { best = hit; mine = true; }
                        }
                    }
                    if (!mine || double.IsInfinity(best) || best < o.MinOpening - o.LineTol || best > o.MaxOpening + o.LineTol) continue;
                    res.EndGaps.Add(dir > 0 ? (wi, sEnd, sEnd + best) : (wi, sEnd - best, sEnd));
                }
            }
        }

        /// <summary>
        /// What a polyline with a constant width on a wall layer is: "wall" (a wall drawn by its centreline, width =
        /// thickness), "line" (a width below min_thickness is a print line weight: an ordinary face line) or "skip".
        /// </summary>
        public static string WidePolylineRole(double width, PlanOptions o)
        {
            if (width <= 0 || width < o.MinThickness - o.LineTol) return "line";
            if (width > o.MaxThickness + o.LineTol) return "skip";
            return "wall";
        }

        private static bool InsideWall(PlanWall w, double x, double y, double tol)
        {
            var (s, p) = ToFrame(w, x, y);
            if (Math.Abs(p) > w.Thickness / 2 + tol) return false;
            return w.Solid.Any(iv => s >= iv[0] - tol && s <= iv[1] + tol);
        }

        /// <summary>The s / p ranges of a world box in the wall's frame (its four corners).</summary>
        private static (double s0, double s1, double p0, double p1) BoxInFrame(PlanWall w, double[] min, double[] max)
        {
            double s0 = double.MaxValue, s1 = double.MinValue, p0 = double.MaxValue, p1 = double.MinValue;
            foreach (var (x, y) in new[] { (min[0], min[1]), (max[0], min[1]), (max[0], max[1]), (min[0], max[1]) })
            {
                var (s, p) = ToFrame(w, x, y);
                s0 = Math.Min(s0, s); s1 = Math.Max(s1, s); p0 = Math.Min(p0, p); p1 = Math.Max(p1, p);
            }
            return (s0, s1, p0, p1);
        }

        /// <summary>Symbols of one kind whose boxes touch are one symbol (a door leaf line + its swing arc).</summary>
        public static List<PlanSymbol> ClusterSymbols(IEnumerable<PlanSymbol> symbols, double tol)
        {
            var list = symbols.Select(s => new PlanSymbol { Kind = s.Kind, Min = (double[])s.Min.Clone(), Max = (double[])s.Max.Clone(), Sources = new List<string>(s.Sources) }).ToList();
            bool merged = true;
            while (merged)
            {
                merged = false;
                for (int i = 0; i < list.Count && !merged; i++)
                    for (int j = i + 1; j < list.Count && !merged; j++)
                    {
                        var a = list[i]; var b = list[j];
                        if (a.Kind != b.Kind) continue;
                        if (a.Min[0] > b.Max[0] + tol || b.Min[0] > a.Max[0] + tol || a.Min[1] > b.Max[1] + tol || b.Min[1] > a.Max[1] + tol) continue;
                        a.Min = new[] { Math.Min(a.Min[0], b.Min[0]), Math.Min(a.Min[1], b.Min[1]) };
                        a.Max = new[] { Math.Max(a.Max[0], b.Max[0]), Math.Max(a.Max[1], b.Max[1]) };
                        a.Sources.AddRange(b.Sources);
                        list.RemoveAt(j);
                        merged = true;
                    }
            }
            return list;
        }

        private static void AssignSymbols(PlanResult res, IList<PlanSymbol> symbols, PlanOptions o)
        {
            var clusters = ClusterSymbols(symbols, o.JoinTol);
            // gaps of every wall
            var gaps = new List<(int wall, double s0, double s1)>();
            for (int wi = 0; wi < res.Walls.Count; wi++)
            {
                var w = res.Walls[wi];
                for (int k = 1; k < w.Solid.Count; k++) gaps.Add((wi, w.Solid[k - 1][1], w.Solid[k][0]));
            }
            gaps.AddRange(res.EndGaps);
            var gapTaken = new Dictionary<int, PlanOpening>();
            foreach (var sym in clusters)
            {
                // 1. a gap the symbol overlaps (both wall lines stop: the skill's way to draw an opening)
                int best = -1; double bestScore = 0;
                for (int gi = 0; gi < gaps.Count; gi++)
                {
                    var g = gaps[gi]; var w = res.Walls[g.wall];
                    var (s0, s1, p0, p1) = BoxInFrame(w, sym.Min, sym.Max);
                    double half = w.Thickness / 2 + Math.Max(o.JoinTol, w.Thickness / 2);
                    if (p1 < -half || p0 > half) continue;
                    double ov = Math.Min(s1, g.s1) - Math.Max(s0, g.s0);
                    if (ov <= o.JoinTol) continue;
                    if (ov > bestScore) { bestScore = ov; best = gi; }
                }
                if (best >= 0)
                {
                    var g = gaps[best];
                    double width = g.s1 - g.s0;
                    if (width > o.MaxOpening || width < o.MinOpening)
                    {
                        foreach (var h in sym.Sources.Distinct()) res.Skipped.Add(new PlanSkip(h, sym.Kind, $"the gap it sits in is {Fmt(width)} wide (opening must be {Fmt(o.MinOpening)}–{Fmt(o.MaxOpening)}): left as drawn, no {sym.Kind}"));
                        continue;
                    }
                    if (gapTaken.TryGetValue(best, out var taken))
                    {
                        if (taken.Kind == sym.Kind) { taken.Sources.AddRange(sym.Sources); continue; }
                        foreach (var h in sym.Sources.Distinct()) res.Skipped.Add(new PlanSkip(h, sym.Kind, $"the opening already has a {taken.Kind} symbol ({string.Join(", ", taken.Sources.Take(3))}): not used"));
                        continue;
                    }
                    var op = new PlanOpening { Wall = g.wall, S0 = g.s0, S1 = g.s1, Kind = sym.Kind, From = "gap", Sources = new List<string>(sym.Sources) };
                    gapTaken[best] = op;
                    res.Openings.Add(op);
                    continue;
                }
                // 2. over a continuous wall: the wall part under the symbol. Only a symbol drawn INTO the wall's
                // strip counts (a door block with its frame in the wall): a swing arc that only touches a face
                // (a door next to a corner touching the wall across) is never cut into that wall (KT-11)
                int bw = -1; double bestArea = 0, secondArea = 0; double bs0 = 0, bs1 = 0;
                bool touches = false;
                for (int wi = 0; wi < res.Walls.Count; wi++)
                {
                    var w = res.Walls[wi];
                    var (s0, s1, p0, p1) = BoxInFrame(w, sym.Min, sym.Max);
                    double pov = Math.Min(p1, w.Thickness / 2) - Math.Max(p0, -w.Thickness / 2);
                    if (pov < -o.JoinTol) continue;
                    if (pov <= o.JoinTol)
                    {
                        if (w.Solid.Any(iv => Math.Min(s1, iv[1]) - Math.Max(s0, iv[0]) > o.JoinTol)) touches = true;
                        continue;
                    }
                    double wBest = 0, wa = 0, wb = 0;
                    foreach (var iv in w.Solid)
                    {
                        double a = Math.Max(s0, iv[0]), b = Math.Min(s1, iv[1]);
                        if (b - a <= o.JoinTol) continue;
                        double score = (b - a) * pov;
                        if (score > wBest) { wBest = score; wa = a; wb = b; }
                    }
                    if (wBest <= 0) continue;
                    if (wBest > bestArea) { secondArea = bestArea; bestArea = wBest; bw = wi; bs0 = wa; bs1 = wb; }
                    else if (wBest > secondArea) secondArea = wBest;
                }
                if (bw >= 0 && secondArea > 0.9 * bestArea)
                {
                    foreach (var h in sym.Sources.Distinct()) res.Skipped.Add(new PlanSkip(h, sym.Kind, "touches two walls equally (e.g. at a corner): not guessed; pass it in 'openings' with its point and width"));
                    continue;
                }
                if (bw >= 0)
                {
                    double width = bs1 - bs0;
                    if (width < o.MinOpening || width > o.MaxOpening)
                    {
                        foreach (var h in sym.Sources.Distinct()) res.Skipped.Add(new PlanSkip(h, sym.Kind, $"over a continuous wall, but its width along the wall is {Fmt(width)} (opening must be {Fmt(o.MinOpening)}–{Fmt(o.MaxOpening)}): no opening cut"));
                        continue;
                    }
                    if (res.Openings.Any(x => x.Wall == bw && x.S0 < bs1 && x.S1 > bs0))
                    {
                        foreach (var h in sym.Sources.Distinct()) res.Skipped.Add(new PlanSkip(h, sym.Kind, "overlaps another opening of the same wall: not used"));
                        continue;
                    }
                    res.Openings.Add(new PlanOpening { Wall = bw, S0 = bs0, S1 = bs1, Kind = sym.Kind, From = "symbol", Sources = new List<string>(sym.Sources) });
                    continue;
                }
                foreach (var h in sym.Sources.Distinct()) res.Skipped.Add(new PlanSkip(h, sym.Kind, touches
                    ? "only touches the face of a wall (not in a gap, not drawn over the wall): not guessed; pass it in 'openings' with its point and width"
                    : "not on or next to any recognised wall: no opening"));
            }
            for (int gi = 0; gi < gaps.Count; gi++)
                if (!gapTaken.ContainsKey(gi)) res.OpenGaps.Add(gaps[gi]);
        }

        /// <summary>
        /// A gap without symbol that another wall runs into or through (a + junction drawn with every line broken)
        /// is a junction, not an opening: the gap becomes wall again.
        /// </summary>
        private static void FillJunctions(PlanResult res, PlanOptions o)
        {
            var keep = new List<(int wall, double s0, double s1)>();
            foreach (var g in res.OpenGaps)
            {
                var w = res.Walls[g.wall];
                double width = g.s1 - g.s0;
                bool junction = false;
                bool between = res.EndGaps.IndexOf(g) < 0;
                if (between && width <= o.MaxThickness + 2 * o.JoinTol)
                {
                    var mid = w.At((g.s0 + g.s1) / 2);
                    for (int k = 0; k < res.Walls.Count && !junction; k++)
                    {
                        if (k == g.wall) continue;
                        var x = res.Walls[k];
                        double cross = Math.Abs(x.Dir[0] * w.Dir[1] - x.Dir[1] * w.Dir[0]);
                        if (cross < 0.5) continue; // only walls across this one
                        // the other wall reaches into the gap: one of its ends (or its body) within the gap square
                        var (s, p) = ToFrame(x, mid[0], mid[1]);
                        if (Math.Abs(p) <= x.Thickness / 2 + o.JoinTol && s >= x.Start - w.Thickness / 2 - 2 * o.JoinTol && s <= x.End + w.Thickness / 2 + 2 * o.JoinTol) junction = true;
                    }
                }
                if (junction)
                {
                    res.JunctionsFilled++;
                    for (int k = 1; k < w.Solid.Count; k++)
                    {
                        if (Math.Abs(w.Solid[k - 1][1] - g.s0) < 1e-9 && Math.Abs(w.Solid[k][0] - g.s1) < 1e-9)
                        {
                            w.Solid[k - 1][1] = w.Solid[k][1];
                            w.Solid.RemoveAt(k);
                            // openings found later in this wall still refer to s, which did not change
                            break;
                        }
                    }
                }
                else keep.Add(g);
            }
            res.OpenGaps = keep;
        }

        /// <summary>
        /// An opening the caller gives by a point (openings parameter): the gap the point is in, or a width centred
        /// on the point along the wall that contains it. Returns the error text when no wall fits.
        /// </summary>
        public static string AddGivenOpening(PlanResult res, string kind, double[] at, double width, double? bottom, double? top, PlanOptions o)
        {
            var hits = new List<int>();
            for (int wi = 0; wi < res.Walls.Count; wi++)
            {
                var w = res.Walls[wi];
                var (s, p) = ToFrame(w, at[0], at[1]);
                if (Math.Abs(p) > w.Thickness / 2 + o.JoinTol) continue;
                bool inWall = s >= w.Start - o.JoinTol && s <= w.End + o.JoinTol;
                // also in a gap at the wall's end or an opening already found there (a door next to a corner)
                bool inGap = res.OpenGaps.Any(g => g.wall == wi && s >= g.s0 - o.JoinTol && s <= g.s1 + o.JoinTol) ||
                             res.Openings.Any(x => x.Wall == wi && s >= x.S0 - o.JoinTol && s <= x.S1 + o.JoinTol);
                if (!inWall && !inGap) continue;
                hits.Add(wi);
            }
            // at a corner / junction the point is in two walls: not guessed
            if (hits.Count > 1)
                return $"the point [{Fmt(at[0])}, {Fmt(at[1])}] is where walls {string.Join(" and ", hits)} meet: move it to the middle of the opening in one wall";
            foreach (var wi in hits)
            {
                var w = res.Walls[wi];
                var (s, _) = ToFrame(w, at[0], at[1]);
                double s0, s1;
                var gap = res.OpenGaps.FindIndex(g => g.wall == wi && s >= g.s0 - o.JoinTol && s <= g.s1 + o.JoinTol);
                // no width at an opening already recognised (to change its heights / kind): its own width (KT-19)
                var known = res.Openings.FirstOrDefault(x => x.Wall == wi && s >= x.S0 - o.JoinTol && s <= x.S1 + o.JoinTol);
                // the wall's own length, plus a gap at its end the point lies in
                double lo = w.Start, hi = w.End;
                foreach (var g in res.EndGaps.Where(g => g.wall == wi && s >= g.s0 - o.JoinTol && s <= g.s1 + o.JoinTol)) { lo = Math.Min(lo, g.s0); hi = Math.Max(hi, g.s1); }
                if (gap >= 0 && width <= 0) { s0 = res.OpenGaps[gap].s0; s1 = res.OpenGaps[gap].s1; res.OpenGaps.RemoveAt(gap); }
                else if (known != null && width <= 0) { s0 = known.S0; s1 = known.S1; }
                else
                {
                    if (width <= 0) return $"the point [{Fmt(at[0])}, {Fmt(at[1])}] is on a continuous wall: give the opening width";
                    s0 = s - width / 2; s1 = s + width / 2;
                    // never past the wall's ends: that would put a lintel / sill in the air beyond the wall
                    if (s0 < lo - o.JoinTol || s1 > hi + o.JoinTol)
                        return $"the opening {Fmt(width)} wide at [{Fmt(at[0])}, {Fmt(at[1])}] runs past the end of wall {wi}: move the point or give a smaller width";
                    s0 = Math.Max(s0, lo); s1 = Math.Min(s1, hi);
                    if (gap >= 0) res.OpenGaps.RemoveAt(gap);
                }
                // the given opening replaces the recognised ones it overlaps
                res.Openings.RemoveAll(x => x.Wall == wi && x.S0 < s1 - o.JoinTol && x.S1 > s0 + o.JoinTol);
                res.Openings.Add(new PlanOpening { Wall = wi, S0 = s0, S1 = s1, Kind = kind, From = "given", Bottom = bottom ?? double.NaN, Top = top ?? double.NaN });
                return null;
            }
            return $"no recognised wall at [{Fmt(at[0])}, {Fmt(at[1])}]";
        }

        // ------------------------------------------------------------------ boxes

        /// <summary>The z ranges (relative to the floor) where wall remains at an opening.</summary>
        public static List<double[]> WallAround(PlanOpening op, Heights h)
        {
            double bottom = !double.IsNaN(op.Bottom) && op.From == "given" ? op.Bottom : op.Kind == "door" ? 0 : h.Sill;
            double top = !double.IsNaN(op.Top) && op.From == "given" ? op.Top : op.Kind == "door" ? h.Door : h.Sill + h.Window;
            var z = new List<double[]>();
            if (bottom > 1e-9) z.Add(new[] { 0.0, Math.Min(bottom, h.Wall) });
            if (top < h.Wall - 1e-9) z.Add(new[] { Math.Max(top, 0), h.Wall });
            return z.Where(r => r[1] - r[0] > 1e-9).ToList();
        }

        /// <summary>Fills the resolved bottom / top of every opening (for the report).</summary>
        public static void ResolveHeights(PlanResult res, Heights h)
        {
            foreach (var op in res.Openings)
            {
                if (op.From != "given" || double.IsNaN(op.Bottom)) op.Bottom = op.Kind == "door" ? 0 : h.Sill;
                if (op.From != "given" || double.IsNaN(op.Top)) op.Top = op.Kind == "door" ? h.Door : h.Sill + h.Window;
            }
        }

        /// <summary>
        /// Every wall split into boxes: full height on its solid parts, the wall below / above each opening. Heights in
        /// drawing units (scale h before), z relative to the floor.
        /// </summary>
        public static List<PlanBox> Boxes(PlanResult res, Heights h)
        {
            var boxes = new List<PlanBox>();
            for (int wi = 0; wi < res.Walls.Count; wi++)
            {
                var w = res.Walls[wi];
                // pieces along the wall: (s0, s1, z ranges)
                var parts = w.Solid.Select(iv => (s0: iv[0], s1: iv[1], z: new List<double[]> { new[] { 0.0, h.Wall } })).ToList();
                foreach (var op in res.Openings.Where(x => x.Wall == wi).OrderBy(x => x.S0))
                {
                    var around = WallAround(op, h);
                    var next = new List<(double s0, double s1, List<double[]> z)>();
                    foreach (var pt in parts)
                    {
                        if (pt.s1 <= op.S0 || pt.s0 >= op.S1) { next.Add(pt); continue; }
                        if (pt.s0 < op.S0) next.Add((pt.s0, op.S0, pt.z));
                        next.Add((Math.Max(pt.s0, op.S0), Math.Min(pt.s1, op.S1), around));
                        if (pt.s1 > op.S1) next.Add((op.S1, pt.s1, pt.z));
                    }
                    // an opening in a gap: nothing there yet
                    if (op.From != "symbol" && !parts.Any(pt => pt.s0 < op.S1 && pt.s1 > op.S0)) next.Add((op.S0, op.S1, around));
                    else if (op.From != "symbol")
                    {
                        // a given opening partly over a gap: add the gap part
                        double covered = parts.Where(pt => pt.s0 < op.S1 && pt.s1 > op.S0).Sum(pt => Math.Min(pt.s1, op.S1) - Math.Max(pt.s0, op.S0));
                        if (covered < op.S1 - op.S0 - 1e-9)
                        {
                            var holes = new List<(double, double)>();
                            double cur = op.S0;
                            foreach (var pt in parts.Where(pt => pt.s0 < op.S1 && pt.s1 > op.S0).OrderBy(pt => pt.s0))
                            {
                                if (pt.s0 > cur) holes.Add((cur, pt.s0));
                                cur = Math.Max(cur, pt.s1);
                            }
                            if (cur < op.S1) holes.Add((cur, op.S1));
                            foreach (var (a, b) in holes) next.Add((a, b, around));
                        }
                    }
                    parts = next.OrderBy(x => x.s0).ToList();
                }
                foreach (var pt in parts)
                {
                    if (pt.s1 - pt.s0 <= 1e-9) continue;
                    foreach (var z in pt.z)
                    {
                        var c = w.At((pt.s0 + pt.s1) / 2);
                        boxes.Add(new PlanBox
                        {
                            Center = new[] { c[0], c[1], (z[0] + z[1]) / 2 },
                            Length = pt.s1 - pt.s0, Width = w.Thickness, Height = z[1] - z[0],
                            RotationDeg = w.AngleDeg, Wall = wi,
                        });
                    }
                }
            }
            return boxes;
        }

        /// <summary>Total centreline length (mm) per thickness (mm, rounded), longest first: "tường 220: 42 m".</summary>
        public static List<(double thickness, double length)> ThicknessSummary(PlanResult res, double mmPerUnit = 1)
        {
            return res.Walls
                .GroupBy(w => Math.Round(w.Thickness * mmPerUnit))
                .Select(g => (g.Key, g.Sum(w => w.Solid.Sum(iv => iv[1] - iv[0])) * mmPerUnit))
                .OrderByDescending(x => x.Item2)
                .ToList();
        }

        /// <summary>Bounding box of the walls' footprint (xy).</summary>
        public static (double[] min, double[] max)? Footprint(PlanResult res)
        {
            double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
            foreach (var w in res.Walls)
            {
                var n = new[] { -w.Dir[1], w.Dir[0] };
                foreach (var s in new[] { w.Start, w.End })
                    foreach (var sg in new[] { -1, 1 })
                    {
                        var c = w.At(s);
                        double x = c[0] + n[0] * sg * w.Thickness / 2, y = c[1] + n[1] * sg * w.Thickness / 2;
                        x0 = Math.Min(x0, x); y0 = Math.Min(y0, y); x1 = Math.Max(x1, x); y1 = Math.Max(y1, y);
                    }
            }
            return res.Walls.Count == 0 ? ((double[], double[])?)null : (new[] { x0, y0 }, new[] { x1, y1 });
        }

        /// <summary>xy box of a box of the result (rotated about Z).</summary>
        public static (double[] min, double[] max) BoxXY(PlanBox b)
        {
            double a = b.RotationDeg * Math.PI / 180, c = Math.Abs(Math.Cos(a)), sn = Math.Abs(Math.Sin(a));
            double hx = c * b.Length / 2 + sn * b.Width / 2, hy = sn * b.Length / 2 + c * b.Width / 2;
            return (new[] { b.Center[0] - hx, b.Center[1] - hy }, new[] { b.Center[0] + hx, b.Center[1] + hy });
        }

        /// <summary>Two xy boxes really overlap: by more than tol both ways (boxes that only touch do not, KT-23).</summary>
        public static bool BoxesOverlapStrict(double[] amin, double[] amax, double[] bmin, double[] bmax, double tol) =>
            Math.Min(amax[0], bmax[0]) - Math.Max(amin[0], bmin[0]) > tol && Math.Min(amax[1], bmax[1]) - Math.Max(amin[1], bmin[1]) > tol;

        private static double ZOverlap(double a0, double a1, double b0, double b1) => Math.Min(a1, b1) - Math.Max(a0, b0);

        /// <summary>
        /// Rerun check of build_3d_from_plan (KT-14, KT-23), all in drawing units: an earlier WALL solid that really
        /// overlaps a new wall box in plan and covers more than half of the new walls' height [baseZ, baseZ + wallH] is
        /// the same storey built again; an earlier SLAB that overlaps a new slab outline and more than half of its
        /// thickness likewise. The storey below (touching, or cut into a little by this storey's slab) is not a rerun:
        /// it is listed in SlabIntoWallsBelow when the new slab sinks into its walls.
        /// </summary>
        public static RerunCheck CheckRerun(IEnumerable<Existing3d> existing, IList<PlanBox> boxes, IList<(double[] min, double[] max)> slabs,
            double baseZ, double wallH, double slabT, double tol)
        {
            var r = new RerunCheck();
            var wallBoxes = boxes.Select(BoxXY).ToList();
            foreach (var e in existing)
            {
                if (e.IsColumn) continue; // columns are compared with columns only (ColumnRerun)
                var emin = new[] { e.Min[0], e.Min[1] }; var emax = new[] { e.Max[0], e.Max[1] };
                double ez0 = e.Min[2], ez1 = e.Max[2];
                if (e.IsSlab)
                {
                    if (slabT <= 0) continue;
                    var over = slabs.Any(b => BoxesOverlapStrict(emin, emax, b.min, b.max, tol));
                    if (over && ZOverlap(ez0, ez1, baseZ - slabT, baseZ) > 0.5 * slabT) r.Rerun.Add(e.Handle);
                    continue;
                }
                bool inPlan = wallBoxes.Any(b => BoxesOverlapStrict(emin, emax, b.min, b.max, tol)) ||
                              (slabT > 0 && slabs.Any(b => BoxesOverlapStrict(emin, emax, b.min, b.max, tol)));
                if (!inPlan) continue;
                if (wallBoxes.Count > 0 && ZOverlap(ez0, ez1, baseZ, baseZ + wallH) > 0.5 * wallH) { r.Rerun.Add(e.Handle); continue; }
                // the storey below: this slab (baseZ − slabT … baseZ) cuts into its walls
                double into = ZOverlap(ez0, ez1, baseZ - slabT, baseZ);
                if (slabT > 0 && slabs.Count > 0 && into > tol && ez1 <= baseZ + tol)
                {
                    r.SlabIntoWallsBelow.Add(e.Handle);
                    r.SlabIntoWallsBy = Math.Max(r.SlabIntoWallsBy, into);
                }
            }
            return r;
        }

        /// <summary>
        /// Nesting of slab outlines (KT-22): parent = the smallest outline containing it, depth = number of outlines
        /// around it. Even depth = a slab (the outer outline, an island in a hole...), odd depth = a hole of its parent.
        /// inside(i, j) says outline i lies inside outline j.
        /// </summary>
        public static (int[] depth, int[] parent) SlabNesting(IList<double> areas, Func<int, int, bool> inside)
        {
            int n = areas.Count;
            var parent = Enumerable.Repeat(-1, n).ToArray();
            for (int i = 0; i < n; i++)
            {
                double bestArea = double.MaxValue;
                for (int j = 0; j < n; j++)
                {
                    if (j == i || areas[j] <= areas[i] || areas[j] >= bestArea) continue;
                    if (inside(i, j)) { parent[i] = j; bestArea = areas[j]; }
                }
            }
            var depth = new int[n];
            for (int i = 0; i < n; i++)
            {
                int d = 0, k = parent[i];
                while (k >= 0 && d <= n) { d++; k = parent[k]; }
                depth[i] = d;
            }
            return (depth, parent);
        }

        /// <summary>Two xy boxes overlap (touching counts).</summary>
        public static bool BoxesOverlap(double[] amin, double[] amax, double[] bmin, double[] bmax, double tol = 0) =>
            !(amin[0] > bmax[0] + tol || bmin[0] > amax[0] + tol || amin[1] > bmax[1] + tol || bmin[1] > amax[1] + tol);
    }

    /// <summary>
    /// 3D phase 3, AutoCAD-free part of section_view / projection_view: the frame of the 2D result (a point P of the
    /// model lands at position + ((P − origin)·u, (P − origin)·v)), the plane of a plan section line, where to place the
    /// result so it does not cover the model, and the joining of exploded pieces into closed loops.
    /// </summary>
    public static class SectionLogic
    {
        public const int MaxSolids = 500;
        public const int MaxResultEntities = 20000;
        public const string OutlineLayer = "A-SECT", HatchLayer = "A-SECT-PAT", BehindLayer = "A-SECT-BACK", ElevationLayer = "A-ELEV";
        public const double DefaultHatchScale = 10;

        /// <summary>
        /// Right (u) and up (v) of a viewer who looks along −n (n points from the plane towards the viewer):
        /// up is +Z for a vertical plane, +Y for a plan (n = +Z) and its mirror from below.
        /// </summary>
        public static (double[] u, double[] v) Frame(double[] n)
        {
            var nn = SolidLogic.Unit(n, "the plane normal must not be [0, 0, 0]");
            var up = Math.Abs(nn[2]) > 0.99 ? new double[] { 0, nn[2] > 0 ? 1 : -1, 0 } : new double[] { 0, 0, 1 };
            if (Math.Abs(nn[2]) > 0.99)
            {
                // looking down (n = +Z): right = X, up = Y; looking up (n = −Z): right = −X... keep Y up, X mirrored
                var u0 = SolidLogic.Unit(SolidLogic.Cross(new double[] { 0, 1, 0 }, nn), "frame");
                var v0 = SolidLogic.Cross(nn, u0);
                return (Clean(u0), Clean(v0));
            }
            var u = SolidLogic.Unit(SolidLogic.Cross(up, nn), "frame");
            var v = SolidLogic.Cross(nn, u);
            return (Clean(u), Clean(v));
        }

        private static double[] Clean(double[] a) => a.Select(x => Math.Abs(x) < 1e-12 ? 0 : x).ToArray();

        /// <summary>
        /// The vertical cutting plane of a section line drawn in plan from a to b: the viewer stands on the left of
        /// a → b and looks to the right (flip: the other way). Normal points to the viewer.
        /// </summary>
        public static PlaneDef PlaneFromLine(double[] a, double[] b, bool flip, string tool)
        {
            double dx = b[0] - a[0], dy = b[1] - a[1];
            double l = Math.Sqrt(dx * dx + dy * dy);
            if (l < 1e-9) throw ToolException.Invalid($"{tool}: the two points of 'line' must differ (in plan).");
            var n = new[] { -dy / l, dx / l, 0 };
            if (flip) n = new[] { -n[0], -n[1], 0.0 };
            return new PlaneDef { Point = new[] { a[0], a[1], SolidLogic.Z3(a) }, Normal = Clean(n) };
        }

        /// <summary>Maps a model point into the result's 2D frame (before placing).</summary>
        public static double[] ToFrame(double[] p, double[] origin, double[] u, double[] v)
        {
            var d = SolidLogic.Sub(p, origin);
            return new[] { SolidLogic.Dot(d, u), SolidLogic.Dot(d, v) };
        }

        /// <summary>
        /// The projection plane of an elevation: outside the model's box on the viewer's side, so nothing is cut
        /// and the whole model is "behind" it. viewDir points from the model to the viewer (like set_view_3d).
        /// </summary>
        public static PlaneDef ProjectionPlane(double[] min, double[] max, double[] viewDir)
        {
            var n = SolidLogic.Unit(viewDir, "the view direction must not be [0, 0, 0]");
            var c = new[] { (min[0] + max[0]) / 2, (min[1] + max[1]) / 2, (SolidLogic.Z3(min) + SolidLogic.Z3(max)) / 2 };
            double r = SolidLogic.Len(SolidLogic.Sub(max, min)) / 2;
            double margin = Math.Max(r * 0.1, 10);
            var k = r + margin;
            return new PlaneDef { Point = new[] { c[0] + n[0] * k, c[1] + n[1] * k, c[2] + n[2] * k }, Normal = n };
        }

        /// <summary>
        /// Lower-left corner of a w × h result placed to the right of the model (its xy box), a gap of 10 % of the
        /// model width (at least minGap) away, bottom aligned with the model: never on top of it.
        /// </summary>
        public static double[] AutoPosition(double[] modelMin, double[] modelMax, double minGap)
        {
            double width = modelMax[0] - modelMin[0];
            double gap = Math.Max(minGap, width * 0.1);
            return new[] { modelMax[0] + gap, modelMin[1] };
        }

        /// <summary>Bulge of an arc piece from start to end angle (radians, counter-clockwise), reversed when walked backwards.</summary>
        public static double Bulge(double startAngle, double endAngle, bool reversed)
        {
            double sweep = endAngle - startAngle;
            while (sweep <= 0) sweep += 2 * Math.PI;
            while (sweep > 2 * Math.PI) sweep -= 2 * Math.PI;
            double b = Math.Tan(sweep / 4);
            return reversed ? -b : b;
        }

        /// <summary>A piece of an exploded outline: its ends in the 2D frame.</summary>
        public sealed class Piece
        {
            public double[] A, B;
            public int Index;
        }

        /// <summary>
        /// Joins pieces end to end into closed loops (index list, true = walked backwards). Pieces that close by
        /// themselves (a circle) are loops of one. Leftovers (open chains) are returned apart.
        /// </summary>
        public static (List<List<(int index, bool reversed)>> loops, List<int> open) ChainLoops(IList<Piece> pieces, double tol)
        {
            var loops = new List<List<(int, bool)>>();
            var open = new List<int>();
            var used = new bool[pieces.Count];
            bool Same(double[] a, double[] b) => Math.Abs(a[0] - b[0]) <= tol && Math.Abs(a[1] - b[1]) <= tol;
            for (int i = 0; i < pieces.Count; i++)
            {
                if (used[i]) continue;
                used[i] = true;
                var loop = new List<(int, bool)> { (i, false) };
                if (Same(pieces[i].A, pieces[i].B)) { loops.Add(loop); continue; }
                var start = pieces[i].A;
                var cur = pieces[i].B;
                bool closed = false;
                while (true)
                {
                    if (Same(cur, start)) { closed = true; break; }
                    int next = -1; bool rev = false;
                    for (int j = 0; j < pieces.Count; j++)
                    {
                        if (used[j]) continue;
                        if (Same(pieces[j].A, cur)) { next = j; rev = false; break; }
                        if (Same(pieces[j].B, cur)) { next = j; rev = true; break; }
                    }
                    if (next < 0) break;
                    used[next] = true;
                    loop.Add((next, rev));
                    cur = rev ? pieces[next].A : pieces[next].B;
                }
                if (closed) loops.Add(loop);
                else open.AddRange(loop.Select(x => x.Item1));
            }
            return (loops, open);
        }

        /// <summary>The visual check of a placed result: its box must not overlap the model's xy box.</summary>
        public static bool CoversModel(double[] resMin, double[] resMax, double[] modelMin, double[] modelMax) =>
            FloorPlanLogic.BoxesOverlap(resMin, resMax, modelMin, modelMax);
    }
}

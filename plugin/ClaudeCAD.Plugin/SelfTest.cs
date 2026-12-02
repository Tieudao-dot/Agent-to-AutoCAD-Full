using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Versioning;
using System.Text;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using ClaudeCAD.Plugin.Core;
using ClaudeCAD.Plugin.Drawing;
using ClaudeCAD.Plugin.UI;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace ClaudeCAD.Plugin
{
    /// <summary>
    /// CLAUDECHATSELFTEST: exercises, inside the real AutoCAD, the parts that cannot be tested on CI
    /// (off-screen picture, undo group, database events, snapshot, version copy, read-only tab,
    /// layer / name lists, assistant connection, AutoCAD's palette theme, status bar icon, compact mode,
    /// the right build for this AutoCAD) on a NEW temporary drawing — the user's drawings are not touched,
    /// and the last step checks exactly that. Writes a ✓/✗ report to the log folder and opens it.
    /// Every step is isolated: one that fails (or throws) never stops the ones after it.
    /// </summary>
    public static class SelfTest
    {
        private sealed class Step
        {
            public string Name;
            public bool Ok;
            public string Detail;
            public long Ms;
        }

        public static string Run()
        {
            var steps = new List<Step>();
            var dm = AcApp.DocumentManager;
            var original = dm.MdiActiveDocument;
            CleanOldRuns();
            var dir = Path.Combine(Path.GetTempPath(), "ClaudeCAD-selftest-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture));
            Directory.CreateDirectory(dir);
            var dwg = Path.Combine(dir, "selftest.dwg");
            Document doc = null;
            Document versionDoc = null;
            var handles = new List<string>();

            // what the user's drawing looks like before anything happens (compared again at the very end)
            DrawingState before = null;
            try { before = DrawingState.Of(original); } catch (Exception ex) { Logger.Warn("selftest: drawing state not read: " + ex.Message); }

            // a step whose verdict (✓ / ✗ + why) comes from a rule instead of an exception
            void Check(string name, Func<SelfTestRules.Verdict> check)
            {
                var sw = Stopwatch.StartNew();
                var st = new Step { Name = name };
                try
                {
                    var v = check();
                    st.Ok = v.Ok;
                    st.Detail = v.Detail;
                }
                catch (Exception ex)
                {
                    st.Ok = false;
                    st.Detail = ex.GetType().Name + ": " + ex.Message;
                    Logger.Error("selftest: " + name, ex);
                }
                st.Ms = sw.ElapsedMilliseconds;
                steps.Add(st);
            }

            // steps taken from the controller: a throw there must not lose the steps already done
            void Collect(string what, Func<List<(string name, bool ok, string detail)>> source)
            {
                try
                {
                    foreach (var (name, ok, detail) in source())
                        steps.Add(new Step { Name = name, Ok = ok, Detail = detail });
                }
                catch (Exception ex)
                {
                    Logger.Error("selftest: " + what, ex);
                    steps.Add(new Step { Name = what, Ok = false, Detail = ex.GetType().Name + ": " + ex.Message });
                }
            }

            void Do(string name, Func<string> action)
            {
                var sw = Stopwatch.StartNew();
                var st = new Step { Name = name };
                try
                {
                    st.Detail = action() ?? "";
                    st.Ok = true;
                }
                catch (Exception ex)
                {
                    st.Ok = false;
                    st.Detail = ex.GetType().Name + ": " + ex.Message;
                    Logger.Error("selftest: " + name, ex);
                }
                st.Ms = sw.ElapsedMilliseconds;
                steps.Add(st);
            }

            Do("Phiên bản AutoCAD / plugin", () => DrawingService.BuildInfo);

            Do("Tạo bản vẽ thử (không đụng bản vẽ của cậu)", () =>
            {
                try { doc = DocumentCollectionExtension.Add(dm, "acadiso.dwt"); }
                catch { doc = DocumentCollectionExtension.Add(dm, "acad.dwt"); }
                dm.MdiActiveDocument = doc;
                return Path.GetFileName(doc.Name);
            });
            if (doc == null)
            {
                // no test drawing: the checks that need none still run
                UiChecks(Check, Collect);
                return Report(steps, dir);
            }

            Do("Vẽ bằng API (khóa bản vẽ + transaction)", () =>
            {
                using (doc.LockDocument())
                using (var tr = doc.TransactionManager.StartTransaction())
                {
                    var db = doc.Database;
                    var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForWrite);
                    var layer = new LayerTableRecord { Name = "CC-SELFTEST" };
                    lt.Add(layer);
                    tr.AddNewlyCreatedDBObject(layer, true);
                    var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
                    var ents = new Entity[]
                    {
                        new Line(new Point3d(0, 0, 0), new Point3d(4000, 0, 0)) { Layer = "CC-SELFTEST" },
                        new Circle(new Point3d(2000, 1500, 0), Vector3d.ZAxis, 500) { Layer = "CC-SELFTEST" },
                        new DBText { Position = new Point3d(0, 2500, 0), Height = 250, TextString = "ClaudeCAD self-test", Layer = "CC-SELFTEST" },
                    };
                    foreach (var e in ents)
                    {
                        ms.AppendEntity(e);
                        tr.AddNewlyCreatedDBObject(e, true);
                        handles.Add(e.Handle.ToString());
                    }
                    tr.Commit();
                }
                return $"3 đối tượng: {string.Join(", ", handles)}";
            });

            Do("Lưu bản vẽ thử", () =>
            {
                using (doc.LockDocument()) doc.Database.SaveAs(dwg, DwgVersion.Current);
                return dwg;
            });

            Do("Nhóm hoàn tác theo lượt (StartUndoMark / EndUndoMark)", () =>
            {
                var undo = new UndoScope();
                undo.EnsureStarted(doc);
                bool opened = undo.IsOpen;
                undo.End();
                if (!opened) throw new InvalidOperationException("không mở được nhóm hoàn tác (lượt chat sẽ cần nhiều lệnh U)");
                return "mở và đóng được";
            });

            Do("Sự kiện bản vẽ (ghi nhận sửa tay)", () =>
            {
                var key = DrawingHistory.KeyOf(doc) ?? ChatTranscript.KeyFor(dwg);
                DrawingHistory.Instance.Watch(doc);
                DrawingHistory.Instance.TakeManualChanges(doc, key, dwg, false, out _); // reset
                using (doc.LockDocument())
                using (var tr = doc.TransactionManager.StartTransaction())
                {
                    var id = Acad.IdFromHandle(doc.Database, handles[0]);
                    var line = (Line)tr.GetObject(id, OpenMode.ForWrite);
                    line.EndPoint = new Point3d(5000, 0, 0);
                    tr.Commit();
                }
                var report = DrawingHistory.Instance.TakeManualChanges(doc, key, dwg, true, out var shortText);
                if (report == null) throw new InvalidOperationException("sửa một đường thẳng nhưng không ghi nhận được");
                return shortText + " — " + report["text"];
            });

            Do("Biên bản (snapshot) sau lượt", () =>
            {
                var key = DrawingHistory.KeyOf(doc) ?? ChatTranscript.KeyFor(dwg);
                var sw = Stopwatch.StartNew();
                DrawingHistory.Instance.AfterTurn(doc, key, dwg);
                var file = DrawingHistory.LocalFile(key);
                if (!File.Exists(file)) throw new FileNotFoundException("không thấy file biên bản", file);
                var snap = DrawingSnapshot.FromBytes(File.ReadAllBytes(file));
                DrawingHistory.Instance.Reset(doc, key, dwg); // do not leave the test snapshot behind
                return $"{snap.Entries.Count} đối tượng, {new FileInfo(file).Length / 1024.0:0.0} KB trước khi xóa, {sw.ElapsedMilliseconds} ms";
            });

            Do("Chụp ảnh bản vẽ ẩn (capture_view)", () =>
            {
                var r = Capture.Render(doc, new Point3d(-500, -500, 0), new Point3d(5500, 3500, 0), 800, "window");
                if (r.Png == null || r.Png.Length < 500) throw new InvalidOperationException("ảnh rỗng");
                File.WriteAllBytes(Path.Combine(dir, "capture.png"), r.Png);
                return $"{r.Width}×{r.Height}, {r.Png.Length / 1024.0:0.0} KB (ảnh: dòng «Ảnh chụp thử» bên dưới, hoặc capture.png trong thư mục thử)";
            });

            Do("Danh sách layer / tên cho @", () =>
            {
                var rows = Interaction.LayerRows(doc);
                var names = Interaction.DrawingNames(doc);
                var test = rows.FirstOrDefault(r => r.Name == "CC-SELFTEST");
                if (test == null || test.Count != 3) throw new InvalidOperationException($"layer CC-SELFTEST đếm {(test == null ? "không thấy" : test.Count.ToString())}, cần 3");
                return $"{rows.Count} layer, {names.Count} tên";
            });

            // 3D phase 1: the same code paths as draw_box / draw_cylinder / solid_subtract / set_view_3d / capture_view
            string solidHandle = null;
            Check("Khối 3D: dựng hộp, trừ trụ, kiểm thể tích", () =>
            {
                double l = 1000, w = 800, h = 600, r = 200;
                double volume;
                using (doc.LockDocument())
                using (var tr = doc.TransactionManager.StartTransaction())
                {
                    var db = doc.Database;
                    var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
                    var box = DrawingService.MakeBox(l, w, h, new double[] { 6000, 0, 0 }, null, 0);
                    box.SetDatabaseDefaults(db);
                    ms.AppendEntity(box);
                    tr.AddNewlyCreatedDBObject(box, true);
                    var cyl = DrawingService.MakeFrustum(new double[] { 6500, 400, 0 }, new Vector3d(0, 0, h), r, r);
                    cyl.SetDatabaseDefaults(db);
                    ms.AppendEntity(cyl);
                    tr.AddNewlyCreatedDBObject(cyl, true);
                    DrawingService.BooleanInto(box, cyl, BooleanOperationType.BoolSubtract);
                    if (!cyl.IsErased) cyl.Erase();
                    volume = box.MassProperties.Volume;
                    solidHandle = box.Handle.ToString();
                    tr.Commit();
                }
                return SelfTestRules.CheckVolume("hộp 1000×800×600 trừ trụ R200", volume,
                    SolidLogic.BoxVolume(l, w, h) - SolidLogic.FrustumVolume(r, r, h));
            });

            Do("Góc nhìn 3D (SW iso) + kiểu Conceptual + ảnh 3D", () =>
            {
                if (solidHandle == null) throw new InvalidOperationException("bước dựng khối 3D chưa chạy được");
                var iso = SolidLogic.Preset("sw_iso");
                var ext = Capture.ModelExtents(doc);
                DrawingService.ApplyView3d(doc, iso, ext?.MinPoint, ext?.MaxPoint);
                DrawingService.ApplyVisualStyle(doc, SolidLogic.VisualStyleName("conceptual"), "selftest");
                var r = Capture.Render(doc, null, null, 800, null, iso, SolidLogic.VisualStyleName("conceptual"));
                if (r.Png == null || r.Png.Length < 500) throw new InvalidOperationException("ảnh 3D rỗng");
                File.WriteAllBytes(Path.Combine(dir, "capture-3d.png"), r.Png);
                return $"{r.Width}×{r.Height}, {r.Png.Length / 1024.0:0.0} KB (capture-3d.png trong thư mục thử)";
            });

            // 3D phase 2: the same code paths as get_solid_info (edges), fillet_edges, slice_solid, check_interference
            Solid3d AddBox(Transaction tr, double l, double w, double h, double[] corner)
            {
                var db = doc.Database;
                var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
                var box = DrawingService.MakeBox(l, w, h, corner, null, 0);
                box.SetDatabaseDefaults(db);
                ms.AppendEntity(box);
                tr.AddNewlyCreatedDBObject(box, true);
                return box;
            }
            Check("Khối 3D đợt 2: bo 4 cạnh đứng R100, kiểm thể tích", () =>
            {
                double l = 1000, w = 800, h = 600, r = 100;
                double volume;
                int picked;
                using (doc.LockDocument())
                using (var tr = doc.TransactionManager.StartTransaction())
                {
                    var box = AddBox(tr, l, w, h, new double[] { 9000, 0, 0 });
                    var t = DrawingService.ReadTopology(box);
                    var edges = Solid2Logic.FilterEdges(t.Edges, new[] { "parallel_z" }, t.Min, t.Max, "selftest");
                    picked = edges.Count;
                    if (picked != 4) throw new InvalidOperationException($"bộ lọc parallel_z chọn {picked} cạnh, cần 4 (hộp có {t.Edges.Count} cạnh)");
                    DrawingService.FilletSolid(box, edges.Select(i => t.EdgeIds[i]).ToList(), r, "selftest");
                    volume = box.MassProperties.Volume;
                    tr.Commit();
                }
                return SelfTestRules.CheckVolume($"hộp 1000×800×600 bo {picked} cạnh đứng R100", volume, Solid2Logic.FilletedBoxVolume(l, w, h, r, 4));
            });

            Check("Khối 3D đợt 2: cắt đôi bằng mặt phẳng, mỗi nửa ~½", () =>
            {
                double l = 1000, w = 800, h = 600;
                double v1, v2;
                using (doc.LockDocument())
                using (var tr = doc.TransactionManager.StartTransaction())
                {
                    var box = AddBox(tr, l, w, h, new double[] { 12000, 0, 0 });
                    var plane = new PlaneDef { Point = new double[] { 12000 + l / 2, 0, 0 }, Normal = new double[] { 1, 0, 0 } };
                    using (var other = DrawingService.SliceSolid(box, plane, "both", "selftest"))
                    {
                        v1 = box.MassProperties.Volume;
                        v2 = other?.MassProperties.Volume ?? 0;
                    }
                    tr.Commit();
                }
                var half = SolidLogic.BoxVolume(l, w, h) / 2;
                var verdict = SelfTestRules.CheckVolume("nửa dương", v1, half);
                if (!SolidLogic.VolumeMatches(v2, half)) return new SelfTestRules.Verdict(false, verdict.Detail + $"; nửa âm {v2 / 1e9:0.######} m³, cần {half / 1e9:0.######} m³");
                return verdict;
            });

            Check("Khối 3D đợt 2: hai hộp chồng nhau, check_interference thấy va chạm", () =>
            {
                double overlap;
                bool hit;
                using (doc.LockDocument())
                using (var tr = doc.TransactionManager.StartTransaction())
                {
                    var a = AddBox(tr, 1000, 1000, 1000, new double[] { 15000, 0, 0 });
                    var b = AddBox(tr, 1000, 1000, 1000, new double[] { 15500, 0, 0 });
                    hit = a.CheckInterference(b);
                    overlap = DrawingService.OverlapVolume(a, b) ?? double.NaN;
                    tr.Commit();
                }
                if (!hit) return new SelfTestRules.Verdict(false, "CheckInterference báo không va chạm");
                return SelfTestRules.CheckVolume("phần chồng 500×1000×1000", overlap, 500.0 * 1000 * 1000);
            });

            // 3D phase 3: the same code paths as build_3d_from_plan and section_view (handlers called directly)
            string planWalls = null;
            List<object> planWallLines = null, planDoorLines = null; // the plan of the room, read again by the đợt A step
            const double px = 20000; // a 4000 × 3000 room by its axes, wall 200, a 900 door gap in the bottom wall
            Check("3D đợt 3: dựng 3D phòng 4×3 m có cửa đi, kiểm thể tích tường", () =>
            {
                Dictionary<string, object> r;
                using (doc.LockDocument())
                using (var tr = doc.TransactionManager.StartTransaction())
                {
                    var db = doc.Database;
                    db.Insunits = UnitsValue.Millimeters; // the test drawing only: the plan is drawn in mm
                    var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
                    string Add(Entity e) { e.SetDatabaseDefaults(db); ms.AppendEntity(e); tr.AddNewlyCreatedDBObject(e, true); return e.Handle.ToString(); }
                    Polyline Pl(params double[] xy)
                    {
                        var pl = new Polyline();
                        for (int i = 0; i < xy.Length; i += 2) pl.AddVertexAt(i / 2, new Point2d(px + xy[i], xy[i + 1]), 0, 0, 0);
                        return pl;
                    }
                    var walls = new List<object>
                    {
                        Add(Pl(2450, -100, 4100, -100, 4100, 3100, -100, 3100, -100, -100, 1550, -100)),
                        Add(Pl(2450, 100, 3900, 100, 3900, 2900, 100, 2900, 100, 100, 1550, 100)),
                        Add(new Line(new Point3d(px + 1550, -100, 0), new Point3d(px + 1550, 100, 0))),
                        Add(new Line(new Point3d(px + 2450, -100, 0), new Point3d(px + 2450, 100, 0))),
                    };
                    var door = new List<object>
                    {
                        Add(new Line(new Point3d(px + 1550, 100, 0), new Point3d(px + 1550, 1000, 0))),
                        Add(new Arc(new Point3d(px + 1550, 100, 0), 900, 0, Math.PI / 2)),
                    };
                    planWallLines = walls;
                    planDoorLines = door;
                    var ctx = new ToolContext(doc, tr, true, null);
                    var p = new Params("build_3d_from_plan", new Dictionary<string, object>
                    {
                        ["wall_handles"] = walls, ["door_handles"] = door, ["wall_height"] = 3000.0, ["door_height"] = 2100.0,
                        ["slab"] = "none", ["wall_layer_3d"] = "0", ["on_existing"] = "add",
                    });
                    r = (Dictionary<string, object>)DrawingService.Build3dFromPlan(ctx, p);
                    tr.Commit();
                }
                var ws = (Dictionary<string, object>)r["wall_solid"];
                planWalls = (string)ws["handle"];
                if (Convert.ToInt32(r["walls_count"]) != 4 || Convert.ToInt32(r["openings_count"]) != 1)
                    return new SelfTestRules.Verdict(false, $"nhận {r["walls_count"]} tường, {r["openings_count"]} cửa (cần 4 tường, 1 cửa)");
                // footprint 4200×3200 − 3800×2800 − door 200×900, × 3000, + lintel 200×900×900
                double expected = (4200.0 * 3200 - 3800.0 * 2800 - 200 * 900) * 3000 + 200.0 * 900 * 900;
                return SelfTestRules.CheckVolume("tường phòng 4×3 m, 1 cửa đi", Convert.ToDouble(ws["volume_m3"]) * 1e9, expected);
            });

            Check("3D đợt 3: cắt ngang tường ở cao 1 m, có đường bao vết cắt + hatch", () =>
            {
                if (planWalls == null) return new SelfTestRules.Verdict(false, "bước dựng 3D từ mặt bằng chưa chạy được");
                Dictionary<string, object> r;
                using (doc.LockDocument())
                using (var tr = doc.TransactionManager.StartTransaction())
                {
                    var ctx = new ToolContext(doc, tr, true, null);
                    var p = new Params("section_view", new Dictionary<string, object>
                    {
                        ["handles"] = new List<object> { planWalls }, ["point"] = new List<object> { px, 0.0, 1000.0 }, ["plane"] = "xy",
                    });
                    r = (Dictionary<string, object>)DrawingService.SectionView(ctx, p);
                    tr.Commit();
                }
                int outline = ((System.Collections.ICollection)r["outline_handles"]).Count, hatch = ((System.Collections.ICollection)r["hatch_handles"]).Count;
                double area = Convert.ToDouble(r["cut_area_m2"]), want = (4200.0 * 3200 - 3800.0 * 2800 - 200 * 900) / 1e6;
                var detail = string.Format(CultureInfo.InvariantCulture, "{0} đường bao, {1} hatch, diện tích cắt {2:0.####} m² (cần {3:0.####} m²)", outline, hatch, area, want);
                return new SelfTestRules.Verdict(outline > 0 && hatch == 1 && Math.Abs(area - want) <= 1e-3 * want, detail);
            });

            // nâng cấp đợt A: the same code paths as build_3d_from_plan with storeys + columns (the storeys above are copies
            // of the first one moved up) and build_railing
            Check("Nâng cấp đợt A: dựng 2 tầng + sàn mái + 2 cột từ mặt bằng, kiểm cao độ và thể tích", () =>
            {
                if (planWallLines == null) return new SelfTestRules.Verdict(false, "bước dựng 3D từ mặt bằng chưa chạy được");
                Dictionary<string, object> r;
                using (doc.LockDocument())
                using (var tr = doc.TransactionManager.StartTransaction())
                {
                    var db = doc.Database;
                    var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
                    string Add(Entity e) { e.SetDatabaseDefaults(db); ms.AppendEntity(e); tr.AddNewlyCreatedDBObject(e, true); return e.Handle.ToString(); }
                    // a 300 × 300 column and a round D300 column inside the room
                    var sq = new Polyline();
                    sq.AddVertexAt(0, new Point2d(px + 1000, 1000), 0, 0, 0);
                    sq.AddVertexAt(1, new Point2d(px + 1300, 1000), 0, 0, 0);
                    sq.AddVertexAt(2, new Point2d(px + 1300, 1300), 0, 0, 0);
                    sq.AddVertexAt(3, new Point2d(px + 1000, 1300), 0, 0, 0);
                    sq.Closed = true;
                    var cols = new List<object> { Add(sq), Add(new Circle(new Point3d(px + 3000, 2000, 0), Vector3d.ZAxis, 150)) };
                    var ctx = new ToolContext(doc, tr, true, null);
                    var p = new Params("build_3d_from_plan", new Dictionary<string, object>
                    {
                        ["wall_handles"] = planWallLines, ["door_handles"] = planDoorLines, ["column_handles"] = cols,
                        ["storeys"] = 2.0, ["storey_height"] = 3000.0, ["slab_thickness"] = 150.0, ["door_height"] = 2100.0, ["roof_slab"] = true,
                        ["slab"] = "bbox", ["base_z"] = 10000.0,
                        ["wall_layer_3d"] = "0", ["slab_layer_3d"] = "0", ["column_layer_3d"] = "0", ["on_existing"] = "add",
                    });
                    r = (Dictionary<string, object>)DrawingService.Build3dFromPlan(ctx, p);
                    tr.Commit();
                }
                var levels = (List<object>)r["levels"];
                if (levels.Count != 3) return new SelfTestRules.Verdict(false, $"{levels.Count} mức (cần 3: tầng 1, tầng 2, sàn mái)");
                var wall2 = (Dictionary<string, object>)((Dictionary<string, object>)levels[1])["wall_solid"];
                double z2 = Convert.ToDouble(((List<object>)wall2["min"])[2]), top2 = Convert.ToDouble(((List<object>)wall2["max"])[2]);
                // storey 2 starts 3000 above storey 1 (base 10000); its walls are storey height − slab = 2850 high
                if (Math.Abs(z2 - 13000) > 0.01 || Math.Abs(top2 - 15850) > 0.01)
                    return new SelfTestRules.Verdict(false, string.Format(CultureInfo.InvariantCulture, "tường tầng 2 từ z {0:0.###} tới {1:0.###} (cần 13000 tới 15850)", z2, top2));
                var total = (Dictionary<string, object>)r["total_volume_m3"];
                double wallOne = (4200.0 * 3200 - 3800.0 * 2800 - 200 * 900) * 2850 + 200.0 * 900 * 750; // lintel 2850 − 2100
                double colOne = (300.0 * 300 + Math.PI * 150 * 150) * 2850;
                double slabOne = 4200.0 * 3200 * 150;
                var vw = SelfTestRules.CheckVolume("tường 2 tầng", Convert.ToDouble(total["walls"]) * 1e9, 2 * wallOne);
                var vc = SelfTestRules.CheckVolume("2 cột × 2 tầng", Convert.ToDouble(total["columns"]) * 1e9, 2 * colOne);
                var vs = SelfTestRules.CheckVolume("2 sàn + sàn mái", Convert.ToDouble(total["slabs"]) * 1e9, 3 * slabOne);
                return new SelfTestRules.Verdict(vw.Ok && vc.Ok && vs.Ok, vw.Detail + "; " + vc.Detail + "; " + vs.Detail);
            });

            Check("Nâng cấp đợt A: lan can thẳng 3 m, kiểm số trụ và thể tích", () =>
            {
                Dictionary<string, object> r;
                using (doc.LockDocument())
                using (var tr = doc.TransactionManager.StartTransaction())
                {
                    var ctx = new ToolContext(doc, tr, true, null);
                    var p = new Params("build_railing", new Dictionary<string, object>
                    {
                        ["path_points"] = new List<object> { new List<object> { px + 6000.0, 0.0 }, new List<object> { px + 9000.0, 0.0 } },
                        ["layer"] = "0",
                    });
                    r = (Dictionary<string, object>)DrawingService.BuildRailing(ctx, p);
                    tr.Commit();
                }
                if (Convert.ToInt32(r["posts"]) != 3) return new SelfTestRules.Verdict(false, $"{r["posts"]} trụ (cần 3: hai đầu và giữa)");
                // a straight railing: its pieces only touch, so the united solid's volume is the sum of the pieces
                var lay = RailingLogic.Build(new List<double[]> { new[] { 0.0, 0.0 }, new[] { 3000.0, 0.0 } }, false, new RailingLogic.Options());
                return SelfTestRules.CheckVolume("lan can 3 m cao 1100, song đứng", Convert.ToDouble(r["volume_m3"]) * 1e9, lay.Boxes.Sum(b => b.Volume));
            });

            Check("Nâng cấp đợt B: bo 4 góc polyline, kéo dài, bẻ gãy, chia đều, nối có dung sai, kéo giãn", () =>
            {
                const double bx = 40000;
                var errs = new List<string>();
                var db = doc.Database;
                // each edit in its own transaction, like the dispatcher runs each call (objects are opened afresh)
                T Run<T>(Func<ToolContext, Transaction, T> f)
                {
                    using (doc.LockDocument())
                    using (var tr = doc.TransactionManager.StartTransaction())
                    {
                        var r = f(new ToolContext(doc, tr, true, null), tr);
                        tr.Commit();
                        return r;
                    }
                }
                Dictionary<string, object> Call(Func<ToolContext, Params, object> h, string tool, Dictionary<string, object> d) =>
                    Run((ctx, tr) => (Dictionary<string, object>)h(ctx, new Params(tool, d)));
                List<object> Pt(double x, double y) => new List<object> { x, y };
                double Len(string h) => Run((ctx, tr) => { var c = (Curve)tr.GetObject(Acad.IdFromHandle(db, h), OpenMode.ForRead); return c.GetDistanceAtParameter(c.EndParam); });
                void Near(string what, double actual, double expected) { if (Math.Abs(actual - expected) > 1e-3) errs.Add($"{what} = {actual:0.###} (cần {expected:0.###})"); }

                var made = Run((ctx, tr) =>
                {
                    var ms = (BlockTableRecord)tr.GetObject(db.CurrentSpaceId, OpenMode.ForWrite);
                    string Add(Entity e) { e.SetDatabaseDefaults(db); ms.AppendEntity(e); tr.AddNewlyCreatedDBObject(e, true); return e.Handle.ToString(); }
                    return new[]
                    {
                        Add(Acad.MakePolyline(new List<double[]> { new[] { bx, 0.0 }, new[] { bx + 100, 0.0 }, new[] { bx + 100, 50.0 }, new[] { bx, 50.0 } }, true)),
                        Add(new Line(new Point3d(bx, 100, 0), new Point3d(bx + 100, 100, 0))),
                        Add(new Line(new Point3d(bx, 200, 0), new Point3d(bx + 100, 200, 0))),
                        Add(new Line(new Point3d(bx + 100.5, 200, 0), new Point3d(bx + 200, 200, 0))),
                        Add(Acad.MakePolyline(new List<double[]> { new[] { bx, 300.0 }, new[] { bx + 100, 300.0 }, new[] { bx + 100, 350.0 }, new[] { bx, 350.0 } }, true)),
                    };
                });
                string hr = made[0], hl = made[1], j1 = made[2], j2 = made[3], hs = made[4];

                // fillet r10 on a closed 100 × 50 rectangle: 300 − 8·10 + 2π·10
                var fr = Call(DrawingService.FilletEntities, "fillet_entities", new Dictionary<string, object> { ["handle1"] = hr, ["radius"] = 10.0 });
                Near("bo góc: số góc", Convert.ToDouble(fr["corners"]), 4);
                Near("bo góc: chu vi", Len(hr), 220 + 20 * Math.PI);
                // lengthen a 100 line by 20, then break out 30..50
                Call(DrawingService.LengthenEntity, "lengthen_entity", new Dictionary<string, object> { ["handle"] = hl, ["value"] = 20.0 });
                Near("kéo dài: chiều dài", Len(hl), 120);
                var br = Call(DrawingService.BreakEntity, "break_entity", new Dictionary<string, object> { ["handle"] = hl, ["point"] = Pt(bx + 30, 100), ["point2"] = Pt(bx + 50, 100) });
                var pieces = ((List<object>)br["handles"]).Cast<string>().ToList();
                Near("bẻ gãy: số đoạn", pieces.Count, 2);
                Near("bẻ gãy: tổng chiều dài", pieces.Sum(Len), 100);
                // divide the first piece (30) in 3: 2 points
                var dv = Call(DrawingService.DivideEntity, "divide_entity", new Dictionary<string, object> { ["handle"] = pieces[0], ["count"] = 3L });
                Near("chia đều: số điểm", Convert.ToDouble(dv["marks"]), 2);
                // join two lines 0.5 apart with tolerance 1
                var jr = Call(DrawingService.JoinForSelfTest, "join_entities", new Dictionary<string, object> { ["handles"] = new List<object> { j1, j2 }, ["tolerance"] = 1.0 });
                Near("nối có dung sai: số đối tượng nối", Convert.ToDouble(jr["joined"]), 2);
                Near("nối có dung sai: chiều dài", Len((string)((List<object>)jr["handles"])[0]), 200);
                // stretch the right side of a 100 × 50 rectangle by 50
                Call(DrawingService.StretchEntities, "stretch_entities", new Dictionary<string, object>
                {
                    ["handles"] = new List<object> { hs }, ["corner1"] = Pt(bx + 80, 290), ["corner2"] = Pt(bx + 120, 360), ["displacement"] = Pt(50, 0),
                });
                Near("kéo giãn: chu vi", Len(hs), 400);
                return errs.Count == 0 ? new SelfTestRules.Verdict(true, $"chu vi bo góc {Len(hr):0.###}; kéo dài / bẻ gãy / chia / nối / kéo giãn đúng số")
                                       : new SelfTestRules.Verdict(false, string.Join("; ", errs));
            });

            // Test tổng thể nâng cấp: đợt C had no step (find & replace with the card's approval, room area schedule)
            Check("Nâng cấp đợt C: tìm & thay chữ (TEXT + MTEXT, chỉ đổi khi đã duyệt), bảng diện tích phòng", () =>
            {
                const double cx = 32000;
                var errs = new List<string>();
                var db = doc.Database;
                T Run<T>(Func<ToolContext, Transaction, T> f)
                {
                    using (doc.LockDocument())
                    using (var tr = doc.TransactionManager.StartTransaction())
                    {
                        var r = f(new ToolContext(doc, tr, true, null), tr);
                        tr.Commit();
                        return r;
                    }
                }
                // a 4000 × 3000 room with its name (TEXT) and a note (MTEXT) inside
                var made = Run((ctx, tr) =>
                {
                    var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
                    string Add(Entity e) { e.SetDatabaseDefaults(db); ms.AppendEntity(e); tr.AddNewlyCreatedDBObject(e, true); return e.Handle.ToString(); }
                    return new[]
                    {
                        Add(Acad.MakePolyline(new List<double[]> { new[] { cx, 0.0 }, new[] { cx + 4000, 0.0 }, new[] { cx + 4000, 3000.0 }, new[] { cx, 3000.0 } }, true)),
                        Add(new DBText { Position = new Point3d(cx + 1000, 1500, 0), Height = 200, TextString = "ZQX NGU" }),
                        Add(new MText { Location = new Point3d(cx + 1000, 1000, 0), TextHeight = 100, Contents = "ZQX ghi chu, zqx" }),
                    };
                });
                string room = made[0], text = made[1], mtext = made[2];
                Dictionary<string, object> Replace(Dictionary<string, object> d) =>
                    Run((ctx, tr) => (Dictionary<string, object>)DrawingService.FindReplaceText(ctx, new Params("find_replace_text", d)));
                var preview = Replace(new Dictionary<string, object> { ["find"] = "ZQX", ["replace"] = "PHONG" });
                if (Convert.ToInt32(preview["objects"]) != 2 || Convert.ToInt32(preview["replacements"]) != 3)
                    errs.Add($"xem trước: {preview["objects"]} đối tượng, {preview["replacements"]} chỗ (cần 2, 3)");
                // without the card's approval nothing changes
                try
                {
                    Replace(new Dictionary<string, object> { ["find"] = "ZQX", ["replace"] = "PHONG", ["handles"] = new List<object> { text, mtext } });
                    errs.Add("thay khi chưa duyệt thẻ: không bị từ chối");
                }
                catch (ToolException) { }
                var done = Replace(new Dictionary<string, object>
                {
                    ["find"] = "ZQX", ["replace"] = "PHONG", ["handles"] = new List<object> { text, mtext },
                    [SolidLogic.UserConfirmedParam] = new List<object> { text, mtext },
                });
                if (Convert.ToInt32(done["replacements"]) != 3) errs.Add($"thay: {done["replacements"]} chỗ (cần 3)");
                var (t1, t2) = Run((ctx, tr) => (((DBText)tr.GetObject(Acad.IdFromHandle(db, text), OpenMode.ForRead)).TextString,
                                                 ((MText)tr.GetObject(Acad.IdFromHandle(db, mtext), OpenMode.ForRead)).Contents));
                if (t1 != "PHONG NGU" || t2 != "PHONG ghi chu, PHONG") errs.Add($"chữ sau khi thay: \"{t1}\", \"{t2}\"");
                // the room's area, named by the text inside it
                var area = Run((ctx, tr) => (Dictionary<string, object>)DrawingService.AreaSchedule(ctx, new Params("area_schedule", new Dictionary<string, object>
                {
                    ["group_by"] = "room", ["handles"] = new List<object> { room },
                })));
                var row = (Dictionary<string, object>)((List<object>)area["rows"])[0];
                if (Math.Abs(Convert.ToDouble(area["total_m2"]) - 12) > 1e-6) errs.Add($"diện tích phòng {area["total_m2"]} m² (cần 12)");
                if (!Convert.ToString(row["name"]).Contains("PHONG NGU")) errs.Add($"tên phòng \"{row["name"]}\" (cần PHONG NGU)");
                return errs.Count == 0
                    ? new SelfTestRules.Verdict(true, "xem trước 2 đối tượng / 3 chỗ, chưa duyệt thì không đổi, thay đúng; phòng PHONG NGU 12 m²")
                    : new SelfTestRules.Verdict(false, string.Join("; ", errs));
            });

            // Test & sửa đợt D: the same code paths as build_beam, build_3d_from_plan (curved wall), presspull and export_stl
            Check("Nâng cấp đợt D: dầm chữ L, tường cong, kéo mặt trên (PRESSPULL), xuất STL", () =>
            {
                const double dx = 50000;
                var errs = new List<string>();
                var db = doc.Database;
                T Run<T>(Func<ToolContext, Transaction, T> f)
                {
                    using (doc.LockDocument())
                    using (var tr = doc.TransactionManager.StartTransaction())
                    {
                        var r = f(new ToolContext(doc, tr, true, null), tr);
                        tr.Commit();
                        return r;
                    }
                }
                List<object> Pt(double x, double y) => new List<object> { x, y };
                void Vol(string what, double actual, double expected)
                {
                    var v = SelfTestRules.CheckVolume(what, actual, expected);
                    if (!v.Ok) errs.Add(v.Detail);
                }

                // L beam 4000 + 3000 on its axis, 220 × 400: mitred corner = axis length × width × height
                var beam = Run((ctx, tr) => (Dictionary<string, object>)DrawingService.BuildBeam(ctx, new Params("build_beam", new Dictionary<string, object>
                {
                    ["path_points"] = new List<object> { Pt(dx, 0), Pt(dx + 4000, 0), Pt(dx + 4000, 3000) }, ["top_z"] = 3000.0, ["layer"] = "0",
                })));
                Vol("dầm chữ L 220×400", Convert.ToDouble(beam["total_volume_m3"]) * 1e9, 7000.0 * 220 * 400);
                string beamHandle = (string)((List<object>)beam["handles"])[0];

                // a quarter of a curved wall: arcs R3000 and R3200, wall 3000 high
                var wall = Run((ctx, tr) =>
                {
                    var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
                    string Add(Entity e) { e.SetDatabaseDefaults(db); ms.AppendEntity(e); tr.AddNewlyCreatedDBObject(e, true); return e.Handle.ToString(); }
                    var arcs = new List<object>
                    {
                        Add(new Arc(new Point3d(dx + 10000, 0, 0), 3000, 0, Math.PI / 2)),
                        Add(new Arc(new Point3d(dx + 10000, 0, 0), 3200, 0, Math.PI / 2)),
                    };
                    return (Dictionary<string, object>)DrawingService.Build3dFromPlan(ctx, new Params("build_3d_from_plan", new Dictionary<string, object>
                    {
                        ["wall_handles"] = arcs, ["wall_height"] = 3000.0, ["slab"] = "none", ["wall_layer_3d"] = "0", ["on_existing"] = "add",
                    }));
                });
                if (!wall.ContainsKey("curved_walls") || !wall.ContainsKey("wall_solid")) errs.Add("tường cong: không nhận được hai cung đồng tâm");
                else Vol("¼ tường cong R3000–3200 cao 3000", Convert.ToDouble(((Dictionary<string, object>)wall["wall_solid"])["volume_m3"]) * 1e9,
                    Math.PI / 4 * (3200.0 * 3200 - 3000.0 * 3000) * 3000);

                // PRESSPULL: the top face of a 1000 box out by 200 (positive = out, the solid grows)
                string box = Run((ctx, tr) =>
                {
                    var b = AddBox(tr, 1000, 1000, 1000, new double[] { dx + 20000, 0, 0 });
                    return b.Handle.ToString();
                });
                Run((ctx, tr) => DrawingService.Presspull(ctx, new Params("presspull", new Dictionary<string, object>
                {
                    ["handle"] = box, ["face_filter"] = new List<object> { "top" }, ["distance"] = 200.0,
                })));
                double pulled = Run((ctx, tr) => ((Solid3d)tr.GetObject(Acad.IdFromHandle(db, box), OpenMode.ForRead)).MassProperties.Volume);
                Vol("hộp 1000 kéo mặt trên +200", pulled, 1000.0 * 1000 * 1200);

                // STL of the beam: a file with triangles, the drawing unchanged
                string stl = Path.Combine(dir, "selftest-dam.stl");
                var st = Run((ctx, tr) => (Dictionary<string, object>)DrawingService.ExportStl(ctx, new Params("export_stl", new Dictionary<string, object>
                {
                    ["handles"] = new List<object> { beamHandle }, ["output"] = stl, ["overwrite"] = true,
                })));
                int tris = File.Exists(stl) ? Solid3Logic.ReadStl(File.ReadAllBytes(stl)).Count : 0;
                if (tris == 0 || tris != Convert.ToInt32(st["triangles"])) errs.Add($"STL: {tris} tam giác trong file, lệnh báo {st["triangles"]}");
                return errs.Count == 0
                    ? new SelfTestRules.Verdict(true, $"dầm, tường cong, PRESSPULL đúng thể tích; STL {tris} tam giác (selftest-dam.stl trong thư mục thử)")
                    : new SelfTestRules.Verdict(false, string.Join("; ", errs));
            });

            // Nâng cấp đợt E: the same code paths as build_stair and build_roof
            Check("Nâng cấp đợt E: cầu thang 1 vế + chữ U (chia bậc theo cao tầng), mái 4 dốc", () =>
            {
                const double dx = 90000;
                var errs = new List<string>();
                T Run<T>(Func<ToolContext, Transaction, T> f)
                {
                    using (doc.LockDocument())
                    using (var tr = doc.TransactionManager.StartTransaction())
                    {
                        var r = f(new ToolContext(doc, tr, true, null), tr);
                        tr.Commit();
                        return r;
                    }
                }
                List<object> Pt(double x, double y) => new List<object> { x, y };

                // straight stair 3000 high: 19 risers of 157.9; one prism, so the solid volume is the layout volume
                var s1 = Run((ctx, tr) => (Dictionary<string, object>)DrawingService.BuildStair(ctx, new Params("build_stair", new Dictionary<string, object>
                {
                    ["type"] = "straight", ["height"] = 3000.0, ["start"] = Pt(dx, 0), ["direction"] = 90.0, ["layer"] = "0",
                })));
                if (Convert.ToInt32(s1["risers"]) != 19) errs.Add($"thang 1 vế cao 3000: {s1["risers"]} bậc (cần 19)");
                var v1 = SelfTestRules.CheckVolume("thang 1 vế", Convert.ToDouble(s1["volume_m3"]) * 1e9,
                    StairLogic.Build(new StairLogic.Options { Type = "straight", Height = 3000 }).Volume);
                if (!v1.Ok) errs.Add(v1.Detail);
                var mx = (List<object>)s1["max"];
                if (Math.Abs(Convert.ToDouble(mx[2]) - 3000) > 1) errs.Add($"thang 1 vế: đỉnh z {mx[2]} (cần 3000)");

                // U stair 3300 with railings on both sides: one stair solid (flights + landing united), landing at 11 risers
                var s2 = Run((ctx, tr) => (Dictionary<string, object>)DrawingService.BuildStair(ctx, new Params("build_stair", new Dictionary<string, object>
                {
                    ["type"] = "u", ["height"] = 3300.0, ["start"] = Pt(dx + 5000, 0), ["railing"] = "both", ["layer"] = "0", ["rail_layer"] = "0",
                })));
                if (s2.ContainsKey("separate_pieces")) errs.Add("thang chữ U: vế và chiếu nghỉ không cộng thành một khối");
                if (Math.Abs(Convert.ToDouble(s2["landing_z_mm"]) - 11 * 3300.0 / 21) > 0.1) errs.Add($"thang chữ U: chiếu nghỉ ở {s2["landing_z_mm"]}");
                if (!s2.ContainsKey("railing")) errs.Add("thang chữ U: thiếu lan can");

                // hip roof over a 10 × 6 m house, wall top 3000: eaves 600, 30°, slab 150
                var roof = Run((ctx, tr) => (Dictionary<string, object>)DrawingService.BuildRoof(ctx, new Params("build_roof", new Dictionary<string, object>
                {
                    ["type"] = "hip", ["outline_points"] = new List<object> { Pt(dx + 10000, 0), Pt(dx + 20000, 0), Pt(dx + 20000, 6000), Pt(dx + 10000, 6000) },
                    ["wall_top_z"] = 3000.0, ["layer"] = "0",
                })));
                var lay = RoofLogic.Build(new List<double[]> { new[] { 0.0, 0 }, new[] { 10000.0, 0 }, new[] { 10000.0, 6000 }, new[] { 0.0, 6000 } }, 3000, new RoofLogic.Options { Type = "hip" });
                var rmin = (List<object>)roof["min"]; var rmax = (List<object>)roof["max"];
                if (Math.Abs(Convert.ToDouble(rmin[2]) - lay.EaveZ) > 1 || Math.Abs(Convert.ToDouble(rmax[2]) - lay.TopZ) > 1)
                    errs.Add($"mái 4 dốc: z {rmin[2]}–{rmax[2]} (cần {lay.EaveZ:0}–{lay.TopZ:0})");
                // the default slab over the sloped area (120 since nâng cấp đợt F3), give or take the eave cuts and the hips
                double approx = lay.RoofArea * RoofLogic.DefaultSlopedThickness, got = Convert.ToDouble(roof["volume_m3"]) * 1e9;
                if (Math.Abs(got - approx) > 0.1 * approx) errs.Add($"mái 4 dốc: thể tích {got / 1e9:0.###} m³ (khoảng {approx / 1e9:0.###})");
                return errs.Count == 0
                    ? new SelfTestRules.Verdict(true, $"thang 1 vế 19 bậc, thang chữ U một khối + lan can, mái 4 dốc {got / 1e9:0.###} m³")
                    : new SelfTestRules.Verdict(false, string.Join("; ", errs));
            });

            // Nâng cấp đợt F3: the same code paths as build_roof over an L house, set_material and named_view (not run on CI)
            Check("Nâng cấp đợt F3: mái 4 dốc nhà chữ L một khối, vật liệu, góc nhìn đã lưu + ảnh PNG", () =>
            {
                const double dx = 130000;
                var errs = new List<string>();
                T Run<T>(Func<ToolContext, Transaction, T> f)
                {
                    using (doc.LockDocument())
                    using (var tr = doc.TransactionManager.StartTransaction())
                    {
                        var r = f(new ToolContext(doc, tr, true, null), tr);
                        tr.Commit();
                        return r;
                    }
                }
                List<object> Pt(double x, double y) => new List<object> { x, y };
                var ell = new List<double[]> { new[] { 0.0, 0 }, new[] { 8000.0, 0 }, new[] { 8000.0, 4000 }, new[] { 4000.0, 4000 }, new[] { 4000.0, 8000 }, new[] { 0.0, 8000 } };
                var roof = Run((ctx, tr) => (Dictionary<string, object>)DrawingService.BuildRoof(ctx, new Params("build_roof", new Dictionary<string, object>
                {
                    ["type"] = "hip", ["outline_points"] = ell.Select(q => (object)Pt(dx + q[0], q[1])).ToList(), ["wall_top_z"] = 3000.0, ["layer"] = "0",
                })));
                var lay = RoofLogic.Build(ell, 3000, new RoofLogic.Options { Type = "hip" });
                // one slab everywhere (no overlap): volume = eave area × vertical thickness
                double want = lay.PlanArea * RoofLogic.DefaultSlopedThickness / Math.Cos(Math.PI / 6), got = Convert.ToDouble(roof["volume_m3"]) * 1e9;
                if (Math.Abs(got - want) > 0.02 * want) errs.Add($"mái chữ L: thể tích {got / 1e9:0.###} m³ (cần {want / 1e9:0.###})");
                var rh = ((List<object>)roof["handles"])[0].ToString();
                if (((List<object>)roof["handles"]).Count != 1) errs.Add("mái chữ L: không phải một khối");
                // material: a preset made once and given to the roof
                var m = Run((ctx, tr) => (Dictionary<string, object>)DrawingService.SetMaterial(ctx, new Params("set_material", new Dictionary<string, object>
                {
                    ["material"] = "roof_tile", ["handles"] = new List<object> { rh },
                })));
                if (((List<object>)m["handles"]).Count != 1) errs.Add("vật liệu: không gán được cho mái");
                Run((ctx, tr) =>
                {
                    var e = (Entity)tr.GetObject(Acad.IdFromHandle(ctx.Db, rh), OpenMode.ForRead);
                    if (e.Material != "Ngói") errs.Add($"vật liệu: mái mang '{e.Material}' (cần Ngói)");
                    return 0;
                });
                // named view: save, list, restore, image, delete
                string vname = "CCAD-SELFTEST-" + DateTime.Now.ToString("HHmmss");
                var sv = (Dictionary<string, object>)DrawingService.NamedView(new ToolContext(doc, null, true, null), new Params("named_view", new Dictionary<string, object> { ["action"] = "save", ["name"] = vname }));
                var lv = (Dictionary<string, object>)DrawingService.NamedView(new ToolContext(doc, null, false, null), new Params("named_view", new Dictionary<string, object> { ["action"] = "list" }));
                if (!((List<object>)lv["views"]).Any(o => ((Dictionary<string, object>)o)["name"].ToString() == vname)) errs.Add("góc nhìn: không thấy trong danh sách sau khi lưu");
                DrawingService.NamedView(new ToolContext(doc, null, true, null), new Params("named_view", new Dictionary<string, object> { ["action"] = "restore", ["name"] = vname }));
                string png = Path.Combine(dir, "f3-view.png");
                if (File.Exists(png)) File.Delete(png);
                var im = (Dictionary<string, object>)DrawingService.NamedView(new ToolContext(doc, null, false, null), new Params("named_view", new Dictionary<string, object>
                {
                    ["action"] = "image", ["name"] = vname, ["output"] = png, ["handles"] = new List<object> { rh },
                }));
                if (!File.Exists(png) || new FileInfo(png).Length < 1000) errs.Add("ảnh PNG: không có file hoặc file rỗng");
                DrawingService.NamedView(new ToolContext(doc, null, true, null), new Params("named_view", new Dictionary<string, object> { ["action"] = "delete", ["name"] = vname }));
                return errs.Count == 0
                    ? new SelfTestRules.Verdict(true, $"mái chữ L {got / 1e9:0.###} m³ một khối, vật liệu Ngói, góc nhìn lưu / gọi / xóa, ảnh {im["width"]}×{im["height"]}")
                    : new SelfTestRules.Verdict(false, string.Join("; ", errs));
            });

            // Nâng cấp đợt F2: the same code paths as setup_standards, insert_library_block, layer_state and create_sheet
            Check("Nâng cấp đợt F2: style chuẩn 1:100 (chạy lại không trùng), cửa đi thư viện, trạng thái layer, trang in A3 có khung tên", () =>
            {
                var errs = new List<string>();
                T Run<T>(Func<ToolContext, T> f)
                {
                    using (doc.LockDocument())
                    using (var tr = doc.TransactionManager.StartTransaction())
                    {
                        var r = f(new ToolContext(doc, tr, true, null));
                        tr.Commit();
                        return r;
                    }
                }
                Dictionary<string, object> P(params (string k, object v)[] kv) => kv.ToDictionary(x => x.k, x => x.v);

                // styles: created on the first run, unchanged on the second (no duplicate), dimension style sized for 1:100
                var s1 = Run(ctx => (Dictionary<string, object>)DrawingService.SetupStandards(ctx, new Params("setup_standards", P(("scale", "1:100")))));
                var s2 = Run(ctx => (Dictionary<string, object>)DrawingService.SetupStandards(ctx, new Params("setup_standards", P(("scale", "1:100")))));
                string St(Dictionary<string, object> r, string k) => (string)((Dictionary<string, object>)r[k])["status"];
                if (St(s1, "dim_style") != "created" && St(s1, "dim_style") != "unchanged") errs.Add($"dim style lần 1: {St(s1, "dim_style")}");
                if (St(s2, "text_style") != "unchanged" || St(s2, "dim_style") != "unchanged") errs.Add($"chạy lại: {St(s2, "text_style")} / {St(s2, "dim_style")} (cần unchanged)");
                Run(ctx =>
                {
                    var dst = (DimStyleTable)ctx.Tr.GetObject(ctx.Db.DimStyleTableId, OpenMode.ForRead);
                    string dn = (string)((Dictionary<string, object>)s1["dim_style"])["name"];
                    if (!dst.Has(dn)) errs.Add("thiếu dim style " + dn);
                    else if (Math.Abs(((DimStyleTableRecord)ctx.Tr.GetObject(dst[dn], OpenMode.ForRead)).Dimscale - 100.0 / FloorPlanLogic.MmPerUnit(Convert.ToInt32(ctx.Db.Insunits), out _)) > 1e-6) errs.Add("DIMSCALE sai");
                    return 0;
                });

                // library door 900: one block CUA-DI-900, 900 wide
                var door = Run(ctx => (Dictionary<string, object>)DrawingService.InsertLibraryBlock(ctx, new Params("insert_library_block", P(("name", "cửa đi"), ("position", new List<object> { 120000.0, 0.0 })))));
                if ((string)door["block"] != "CUA-DI-900") errs.Add("tên block cửa: " + door["block"]);
                Run(ctx =>
                {
                    var e = Acad.GetEntity(ctx, (string)((List<object>)door["handles"])[0], false);
                    var x = e.GeometricExtents;
                    double f = FloorPlanLogic.MmPerUnit(Convert.ToInt32(ctx.Db.Insunits), out _);
                    if (Math.Abs((x.MaxPoint.X - x.MinPoint.X) * f - 900) > 1) errs.Add($"cửa rộng {(x.MaxPoint.X - x.MinPoint.X) * f:0.#} mm (cần 900)");
                    return 0;
                });

                // layer state: save, change a layer, restore → back; deleting without the card is refused
                Run(ctx => DrawingService.LayerState(ctx, new Params("layer_state", P(("action", "save"), ("name", "selftest-f2")))));
                Run(ctx =>
                {
                    var lt = (LayerTable)ctx.Tr.GetObject(ctx.Db.LayerTableId, OpenMode.ForRead);
                    var l0 = (LayerTableRecord)ctx.Tr.GetObject(lt["0"], OpenMode.ForWrite);
                    l0.Color = Autodesk.AutoCAD.Colors.Color.FromColorIndex(Autodesk.AutoCAD.Colors.ColorMethod.ByAci, 1);
                    return 0;
                });
                var rs = Run(ctx => (Dictionary<string, object>)DrawingService.LayerState(ctx, new Params("layer_state", P(("action", "restore"), ("name", "selftest-f2")))));
                Run(ctx =>
                {
                    var lt = (LayerTable)ctx.Tr.GetObject(ctx.Db.LayerTableId, OpenMode.ForRead);
                    var l0 = (LayerTableRecord)ctx.Tr.GetObject(lt["0"], OpenMode.ForRead);
                    if (l0.Color.ColorIndex == 1) errs.Add("gọi lại trạng thái layer: layer 0 vẫn màu đỏ");
                    return 0;
                });
                bool refused = false;
                try { Run(ctx => DrawingService.LayerState(ctx, new Params("layer_state", P(("action", "delete"), ("name", "selftest-f2"))))); }
                catch (ToolException ex) { refused = ex.Message.StartsWith("Confirmation required", StringComparison.Ordinal); }
                if (!refused) errs.Add("xóa trạng thái layer không qua thẻ mà không bị chặn");

                // A3 sheet: layout with frame, title block (fields) and a 1:100 viewport
                var sh = (Dictionary<string, object>)DrawingService.CreateSheet(new ToolContext(doc, null, true, null), new Params("create_sheet", P(
                    ("name", "SELFTEST-F2"), ("paper", "A3"), ("scale", "1:100"), ("fields", P(("project", "THỬ"), ("title", "MẶT BẰNG"))))));
                Run(ctx =>
                {
                    var br = Acad.GetEntity(ctx, (string)sh["title_block_handle"], false) as BlockReference;
                    int atts = br == null ? 0 : br.AttributeCollection.Count;
                    if (atts != SheetLogic.Fields.Length) errs.Add($"khung tên có {atts} ô (cần {SheetLogic.Fields.Length})");
                    var vp = Acad.GetEntity(ctx, (string)sh["viewport_handle"], false) as Viewport;
                    double f = FloorPlanLogic.MmPerUnit(Convert.ToInt32(ctx.Db.Insunits), out _);
                    if (vp == null || Math.Abs(vp.CustomScale - f / 100) > 1e-9) errs.Add("khung nhìn không đúng 1:100");
                    return 0;
                });
                return errs.Count == 0
                    ? new SelfTestRules.Verdict(true, $"style {((Dictionary<string, object>)s1["dim_style"])["name"]} (chạy lại: unchanged), CUA-DI-900, trạng thái layer gọi lại {rs["changed_layers"]} layer, trang SELFTEST-F2 {sh["media"]}")
                    : new SelfTestRules.Verdict(false, string.Join("; ", errs));
            });

            // Nâng cấp đợt F4: block_schedule with excel writes an .xlsx (the F2 step above inserted CUA-DI-900); it is read back
            Check("Nâng cấp đợt F4: thống kê block xuất file Excel (.xlsx) đọc lại được", () =>
            {
                string xlsx = Path.Combine(dir, "selftest-f4.xlsx");
                // test tổng thể đợt F: its own block (not the door block of the F2 step), so this step needs no other step
                const string blockName = "SELFTEST-F4";
                using (doc.LockDocument())
                using (var tr = doc.TransactionManager.StartTransaction())
                {
                    var bt = (BlockTable)tr.GetObject(doc.Database.BlockTableId, OpenMode.ForRead);
                    ObjectId bid;
                    if (bt.Has(blockName)) bid = bt[blockName];
                    else
                    {
                        var btr = new BlockTableRecord { Name = blockName };
                        bt.UpgradeOpen();
                        bid = bt.Add(btr);
                        tr.AddNewlyCreatedDBObject(btr, true);
                        var ln = new Line(Point3d.Origin, new Point3d(500, 0, 0));
                        btr.AppendEntity(ln);
                        tr.AddNewlyCreatedDBObject(ln, true);
                    }
                    var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(doc.Database), OpenMode.ForWrite);
                    var br = new BlockReference(new Point3d(160000, 0, 0), bid);
                    ms.AppendEntity(br);
                    tr.AddNewlyCreatedDBObject(br, true);
                    tr.Commit();
                }
                Dictionary<string, object> r;
                using (doc.LockDocument())
                using (var tr = doc.TransactionManager.StartTransaction())
                {
                    r = (Dictionary<string, object>)DrawingService.BlockSchedule(new ToolContext(doc, tr, false, null),
                        new Params("block_schedule", new Dictionary<string, object> { ["excel"] = xlsx, ["overwrite"] = true }));
                    tr.Abort();
                }
                if (!File.Exists(xlsx)) return new SelfTestRules.Verdict(false, "không có file " + xlsx);
                string sheet;
                using (var zip = System.IO.Compression.ZipFile.OpenRead(xlsx))
                using (var rd = new StreamReader(zip.GetEntry("xl/worksheets/sheet1.xml").Open(), Encoding.UTF8)) sheet = rd.ReadToEnd();
                bool ok = sheet.Contains("Tên block") && sheet.Contains(blockName);
                var ex = (Dictionary<string, object>)r["excel"];
                return ok ? new SelfTestRules.Verdict(true, $"{ex["rows"]} dòng → {Path.GetFileName(xlsx)}")
                          : new SelfTestRules.Verdict(false, "file Excel thiếu tiêu đề cột hoặc block " + blockName);
            });

            // Nâng cấp đợt F5: multileader style of the standard + add_mleader on it; the overwrite card of a saved view (not run on CI)
            Check("Nâng cấp đợt F5: kiểu ghi chú mũi tên của bộ chuẩn, thẻ xác nhận ghi đè góc nhìn", () =>
            {
                var errs = new List<string>();
                T Run<T>(Func<ToolContext, Transaction, T> f)
                {
                    using (doc.LockDocument())
                    using (var tr = doc.TransactionManager.StartTransaction())
                    {
                        var r = f(new ToolContext(doc, tr, true, null), tr);
                        tr.Commit();
                        return r;
                    }
                }
                var st = Run((ctx, tr) => (Dictionary<string, object>)DrawingService.SetupStandards(ctx, new Params("setup_standards", new Dictionary<string, object> { ["standard"] = "ve-kien-truc", ["scale"] = "1:100" })));
                var mls = st.TryGetValue("mleader_style", out var o) ? o as Dictionary<string, object> : null;
                if (mls == null) errs.Add("setup_standards: thiếu mleader_style");
                double f = FloorPlanLogic.MmPerUnit(Convert.ToInt32(doc.Database.Insunits), out _);
                double want = MLeaderStyleLogic.DrawingHeight(F5Numbers.MLeaderTextHeight, 100 / f);
                var ml = Run((ctx, tr) => (Dictionary<string, object>)DrawingService.AddMLeader(ctx, new Params("add_mleader", new Dictionary<string, object>
                {
                    ["arrow_point"] = new List<object> { 160000.0, 0.0 }, ["text_point"] = new List<object> { 161000.0, 1000.0 }, ["text"] = "D110", ["layer"] = "0",
                })));
                Run((ctx, tr) =>
                {
                    var e = (MLeader)tr.GetObject(Acad.IdFromHandle(ctx.Db, ((List<object>)ml["handles"])[0].ToString()), OpenMode.ForRead);
                    var name = ((MLeaderStyle)tr.GetObject(e.MLeaderStyle, OpenMode.ForRead)).Name;
                    if (!MLeaderStyleLogic.IsStandardName(name)) errs.Add($"add_mleader: kiểu {name} (cần KT-ML-…)");
                    if (Math.Abs(e.MText.TextHeight - want) > 1e-6 * Math.Max(1, want)) errs.Add($"add_mleader: chữ cao {e.MText.TextHeight:0.###} (cần {want:0.###})");
                    return 0;
                });
                // a saved view saved again: refused until the card's Đồng ý (its handle), then replaced
                string vname = "CCAD-F5-" + DateTime.Now.ToString("HHmmss");
                var p0 = new Dictionary<string, object> { ["action"] = "save", ["name"] = vname };
                var sv = (Dictionary<string, object>)DrawingService.NamedView(new ToolContext(doc, null, true, null), new Params("named_view", p0));
                string vh = null;
                try { DrawingService.NamedView(new ToolContext(doc, null, true, null), new Params("named_view", p0)); errs.Add("góc nhìn: ghi đè không cần thẻ"); }
                catch (ToolException ex)
                {
                    if (!ex.Message.StartsWith("Confirmation required")) errs.Add("góc nhìn: lỗi khác thẻ: " + ex.Message);
                    var m = System.Text.RegularExpressions.Regex.Match(ex.Message, "\\[\"([0-9A-F]+)\"");
                    vh = m.Success ? m.Groups[1].Value : null;
                }
                if (vh != null)
                    DrawingService.NamedView(new ToolContext(doc, null, true, null), new Params("named_view", new Dictionary<string, object>
                    {
                        ["action"] = "save", ["name"] = vname, [SolidLogic.UserConfirmedParam] = new List<object> { vh },
                    }));
                else errs.Add("góc nhìn: thẻ không ghi handle");
                try
                {
                    DrawingService.NamedView(new ToolContext(doc, null, true, null), new Params("named_view", new Dictionary<string, object>
                    {
                        ["action"] = "delete", ["name"] = vname, [SolidLogic.UserConfirmedParam] = new List<object> { vh ?? "0" },
                    }));
                }
                catch (ToolException ex) { errs.Add("góc nhìn: xóa sau Đồng ý lỗi: " + ex.Message); }
                return errs.Count == 0
                    ? new SelfTestRules.Verdict(true, $"kiểu {mls?["name"]}, ghi chú chữ cao {want:0.###}, ghi đè / xóa góc nhìn qua thẻ")
                    : new SelfTestRules.Verdict(false, string.Join("; ", errs));
            });

            // Nâng cấp đợt G1: a drawing set of a box (one elevation + the perspective), then again: refused until the card, replaced after it (not run on CI)
            Check("Nâng cấp đợt G1: ra bộ hồ sơ (mặt đứng + phối cảnh), chạy lại cần thẻ", () =>
            {
                var errs = new List<string>();
                using (doc.LockDocument())
                using (var tr = doc.TransactionManager.StartTransaction())
                {
                    var box = new Solid3d();
                    box.CreateBox(3000, 2000, 2500);
                    box.TransformBy(Matrix3d.Displacement(new Vector3d(300000, 0, 1250)));
                    var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(doc.Database), OpenMode.ForWrite);
                    ms.AppendEntity(box);
                    tr.AddNewlyCreatedDBObject(box, true);
                    tr.Commit();
                }
                var args = new Dictionary<string, object>
                {
                    ["kinds"] = new List<object> { "elevation", "perspective" }, ["elevations"] = new List<object> { "front" }, ["prefix"] = "STG1",
                };
                var r1 = (Dictionary<string, object>)DrawingService.CreateDrawingSet(new ToolContext(doc, null, true, null), new Params("create_drawing_set", new Dictionary<string, object>(args)));
                var sheets = (List<object>)r1["sheets"];
                if (sheets.Count != 2) errs.Add($"lần 1: {sheets.Count} tờ (cần 2)");
                if (!LayoutManager.Current.LayoutExists("STG1-01") || !LayoutManager.Current.LayoutExists("STG1-02")) errs.Add("thiếu layout STG1-01 / STG1-02");
                string token = null;
                try { DrawingService.CreateDrawingSet(new ToolContext(doc, null, true, null), new Params("create_drawing_set", new Dictionary<string, object>(args))); errs.Add("lần 2: thay bộ cũ không cần thẻ"); }
                catch (ToolException ex)
                {
                    var m = System.Text.RegularExpressions.Regex.Match(ex.Message, "\\[\"([0-9A-F]+)\"");
                    token = m.Success ? m.Groups[1].Value : null;
                    if (token == null) errs.Add("lần 2: thẻ không ghi mã: " + ex.Message);
                }
                if (token != null)
                {
                    var a2 = new Dictionary<string, object>(args) { [SolidLogic.UserConfirmedParam] = new List<object> { token } };
                    var r2 = (Dictionary<string, object>)DrawingService.CreateDrawingSet(new ToolContext(doc, null, true, null), new Params("create_drawing_set", a2));
                    if (!r2.ContainsKey("replaced")) errs.Add("lần 3: không báo replaced");
                    if (((List<object>)r2["sheets"]).Count != 2) errs.Add("lần 3: số tờ khác 2");
                }
                return errs.Count == 0 ? new SelfTestRules.Verdict(true, "STG1-01 mặt đứng, STG1-02 phối cảnh; chạy lại qua thẻ") : new SelfTestRules.Verdict(false, string.Join("; ", errs));
            });

            // Nâng cấp đợt G2: check_drawing finds a copy, a zero-length line and an empty text; fix_drawing only after the card
            Check("Nâng cấp đợt G2: soát bản vẽ (hình trùng, đường dài 0, chữ rỗng), sửa chỉ sau thẻ Đồng ý", () =>
            {
                const double cx = 52000;
                var errs = new List<string>();
                var db = doc.Database;
                T Run<T>(Func<ToolContext, Transaction, T> f)
                {
                    using (doc.LockDocument())
                    using (var tr = doc.TransactionManager.StartTransaction())
                    {
                        var r = f(new ToolContext(doc, tr, true, null), tr);
                        tr.Commit();
                        return r;
                    }
                }
                var made = Run((ctx, tr) =>
                {
                    var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
                    string Add(Entity e) { e.SetDatabaseDefaults(db); ms.AppendEntity(e); tr.AddNewlyCreatedDBObject(e, true); return e.Handle.ToString(); }
                    return new[]
                    {
                        Add(new Line(new Point3d(cx, 0, 0), new Point3d(cx + 3000, 0, 0))),
                        Add(new Line(new Point3d(cx + 3000, 0, 0), new Point3d(cx, 0, 0))), // the same line drawn backwards
                        Add(new Line(new Point3d(cx, 500, 0), new Point3d(cx, 500, 0))),
                        Add(new DBText { Position = new Point3d(cx, 1000, 0), Height = 250, TextString = " " }),
                    };
                });
                string copy = made[1], zero = made[2], empty = made[3];
                var chk = Run((ctx, tr) => (Dictionary<string, object>)DrawingService.CheckDrawing(ctx, new Params("check_drawing", new Dictionary<string, object>
                {
                    ["groups"] = new List<object> { "duplicates", "zero_length", "empty_text" }, ["examples"] = 50,
                })));
                bool Has(string g, string h) => ((List<Dictionary<string, object>>)chk["groups"]).Any(x => (string)x["id"] == g && ((List<object>)x["examples"]).Contains(h));
                if (!Has("duplicates", copy)) errs.Add("không thấy hình trùng");
                if (!Has("zero_length", zero)) errs.Add("không thấy đường dài 0");
                if (!Has("empty_text", empty)) errs.Add("không thấy chữ rỗng");
                if (Has("duplicates", made[0])) errs.Add("hình gốc bị coi là bản thừa");
                var fixP = new Dictionary<string, object> { ["fix"] = "zero_length", ["handles"] = new List<object> { zero } };
                string token = null;
                try { Run((ctx, tr) => DrawingService.FixDrawing(ctx, new Params("fix_drawing", fixP))); errs.Add("sửa khi chưa có thẻ: không bị từ chối"); }
                catch (ToolException ex)
                {
                    var m = System.Text.RegularExpressions.Regex.Match(ex.Message, "\\[\"([0-9A-F]+)\"");
                    token = m.Success ? m.Groups[1].Value : null;
                    if (token == null) errs.Add("thẻ không ghi mã: " + ex.Message);
                }
                bool zeroLeft = Run((ctx, tr) => !Acad.IdFromHandle(db, zero, true).IsErased);
                if (!zeroLeft) errs.Add("đã xóa trước khi Đồng ý");
                if (token != null)
                {
                    fixP[SolidLogic.UserConfirmedParam] = new List<object> { token };
                    var done = Run((ctx, tr) => (Dictionary<string, object>)DrawingService.FixDrawing(ctx, new Params("fix_drawing", fixP)));
                    if (Convert.ToInt32(done["fixed"]) != 1) errs.Add($"sửa {done["fixed"]} đối tượng (cần 1)");
                    if (!Run((ctx, tr) => Acad.IdFromHandle(db, zero, true).IsErased)) errs.Add("đường dài 0 vẫn còn sau Đồng ý");
                }
                // leave the test drawing as before for the next steps
                Run((ctx, tr) => { foreach (var h in made) { var id = Acad.IdFromHandle(db, h, true); if (!id.IsErased) tr.GetObject(id, OpenMode.ForWrite).Erase(); } return 0; });
                return errs.Count == 0
                    ? new SelfTestRules.Verdict(true, $"quét {chk["scanned"]} / {chk["total"]} đối tượng; thấy hình trùng, đường dài 0, chữ rỗng; chưa Đồng ý thì không sửa, Đồng ý thì xóa đúng 1")
                    : new SelfTestRules.Verdict(false, string.Join("; ", errs));
            });

            // Nâng cấp đợt G3: an estimate of the 3D volumes with one price given and one missing, into an .xlsx with formulas (not run on CI)
            Check("Nâng cấp đợt G3: lập dự toán (dòng thiếu đơn giá để trống, Excel có công thức)", () =>
            {
                string la = "SELFTEST-G3-A", lb = "SELFTEST-G3-B";
                using (doc.LockDocument())
                using (var tr = doc.TransactionManager.StartTransaction())
                {
                    var c = new ToolContext(doc, tr, true, null);
                    var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(doc.Database), OpenMode.ForWrite);
                    var lt = (LayerTable)tr.GetObject(doc.Database.LayerTableId, OpenMode.ForWrite);
                    foreach (var (ln, x) in new[] { (la, 400000.0), (lb, 410000.0) })
                    {
                        if (!lt.Has(ln)) { var l = new LayerTableRecord { Name = ln }; lt.Add(l); tr.AddNewlyCreatedDBObject(l, true); }
                        var s = new Solid3d();
                        s.CreateBox(1000, 1000, 1000);
                        s.TransformBy(Matrix3d.Displacement(new Vector3d(x, 0, 500)));
                        s.Layer = ln;
                        ms.AppendEntity(s);
                        tr.AddNewlyCreatedDBObject(s, true);
                    }
                    tr.Commit();
                }
                string xlsx = Path.Combine(dir, "selftest-du-toan.xlsx");
                if (File.Exists(xlsx)) File.Delete(xlsx);
                Dictionary<string, object> r;
                using (doc.LockDocument())
                using (var tr = doc.TransactionManager.StartTransaction())
                {
                    r = (Dictionary<string, object>)DrawingService.CostEstimate(new ToolContext(doc, tr, false, null), new Params("cost_estimate", new Dictionary<string, object>
                    {
                        ["quantities"] = "volume",
                        ["quantities_params"] = new Dictionary<string, object> { ["layers"] = new List<object> { la, lb } },
                        ["prices"] = new List<object> { new Dictionary<string, object> { ["item"] = la, ["unit_price"] = 1000000.0 } },
                        ["excel"] = xlsx,
                    }));
                    tr.Abort();
                }
                var errs = new List<string>();
                if (Math.Abs(Convert.ToDouble(r["total"]) - 1000000) > 1) errs.Add($"tổng {r["total"]} (cần 1.000.000)");
                if (!(r.TryGetValue("missing_prices", out var mp) && ((List<object>)mp).Contains(lb))) errs.Add("không báo dòng thiếu đơn giá");
                if (!File.Exists(xlsx)) errs.Add("không có file Excel");
                else
                {
                    string sheet;
                    using (var zip = System.IO.Compression.ZipFile.OpenRead(xlsx))
                    using (var rd = new StreamReader(zip.GetEntry("xl/worksheets/sheet1.xml").Open(), Encoding.UTF8)) sheet = rd.ReadToEnd();
                    if (!sheet.Contains("<f>SUM(")) errs.Add("file Excel không có công thức tổng");
                }
                return errs.Count == 0 ? new SelfTestRules.Verdict(true, "1 dòng có giá, 1 dòng thiếu; Excel có công thức") : new SelfTestRules.Verdict(false, string.Join("; ", errs));
            });

            // Nâng cấp đợt G4: the scene of a render set and put back, the way back (a capture), a library material taken
            Check("Nâng cấp đợt G4: render (nền trắng + đèn mặc định đặt tạm rồi trả lại), đường lui ảnh chụp, vật liệu thư viện có sẵn", () =>
            {
                var errs = DrawingService.SelfTestRenderScene(doc, Path.Combine(dir, "g4-render.png"), out string info);
                const string libName = "Masonry - Brick - SelfTest";
                using (doc.LockDocument())
                using (var tr = doc.TransactionManager.StartTransaction())
                {
                    var md = (DBDictionary)tr.GetObject(doc.Database.MaterialDictionaryId, OpenMode.ForWrite);
                    if (!md.Contains(libName))
                    {
                        var mat = new Autodesk.AutoCAD.DatabaseServices.Material { Name = libName };
                        md.SetAt(libName, mat);
                        tr.AddNewlyCreatedDBObject(mat, true);
                    }
                    var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(doc.Database), OpenMode.ForWrite);
                    var box = new Solid3d();
                    box.CreateBox(1000, 1000, 1000);
                    box.TransformBy(Matrix3d.Displacement(new Vector3d(160000, 0, 500)));
                    box.SetDatabaseDefaults(doc.Database);
                    ms.AppendEntity(box);
                    tr.AddNewlyCreatedDBObject(box, true);
                    var r = (Dictionary<string, object>)DrawingService.SetMaterial(new ToolContext(doc, tr, true, null), new Params("set_material", new Dictionary<string, object>
                    {
                        ["material"] = "gạch", ["handles"] = new List<object> { box.Handle.ToString() },
                    }));
                    if ((string)r["source"] != "library" || box.Material != libName) errs.Add($"vật liệu thư viện: dùng '{box.Material}' ({r["source"]})");
                    box.Erase();
                    tr.Commit();
                }
                return errs.Count == 0
                    ? new SelfTestRules.Verdict(true, info + "; gạch → " + libName)
                    : new SelfTestRules.Verdict(false, string.Join("; ", errs));
            });

            // Nâng cấp đợt G5: a picture attached under the drawing, scaled from a known length, looked at with a grid, erased
            Check("Nâng cấp đợt G5: vẽ lại từ ảnh (gắn ảnh nền khóa không in, đặt tỉ lệ 8 m, xem có lưới)", () =>
            {
                var errs = DrawingService.SelfTestTrace(doc, dir, out string info);
                return errs.Count == 0 ? new SelfTestRules.Verdict(true, info) : new SelfTestRules.Verdict(false, string.Join("; ", errs) + " (" + info + ")");
            });

            // Nâng cấp đợt H2: a DWG 2010 copy (read back: its version, the open drawing unchanged), a DXF, an FBX of one box
            Check("Nâng cấp đợt H2: xuất DWG 2010 (đọc lại đúng đời, bản vẽ đang mở không đổi), DXF, FBX một khối hộp", () =>
            {
                var errs = new List<string>();
                string before = doc.Name;
                var ctx0 = new ToolContext(doc, null, false, null);
                Dictionary<string, object> Ex(Dictionary<string, object> q) => (Dictionary<string, object>)DrawingService.ExportDrawing(ctx0, new Params("export_drawing", q));
                string dwg = Path.Combine(dir, "h2-acad2010.dwg"), dxf = Path.Combine(dir, "h2.dxf"), fbx = Path.Combine(dir, "h2.fbx");
                foreach (var f in new[] { dwg, dxf, fbx }) if (File.Exists(f)) File.Delete(f);
                Ex(new Dictionary<string, object> { ["format"] = "dwg", ["version"] = "2010", ["output"] = dwg });
                using (var side = new Database(false, true))
                {
                    side.ReadDwgFile(dwg, FileOpenMode.OpenForReadAndAllShare, true, "");
                    if (side.OriginalFileVersion != DwgVersion.AC1024) errs.Add($"DWG đọc lại là {side.OriginalFileVersion} (cần AC1024 = 2010)");
                }
                if (doc.Name != before) errs.Add("bản vẽ đang mở bị đổi tên");
                Ex(new Dictionary<string, object> { ["format"] = "dxf", ["output"] = dxf });
                if (!File.Exists(dxf) || !File.ReadAllText(dxf).Contains("AC1027")) errs.Add("DXF không có hoặc không phải đời 2013");
                string boxHandle;
                using (doc.LockDocument())
                using (var tr = doc.TransactionManager.StartTransaction())
                {
                    var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(doc.Database), OpenMode.ForWrite);
                    var box = new Solid3d();
                    box.CreateBox(1000, 1000, 1000);
                    box.TransformBy(Matrix3d.Displacement(new Vector3d(170000, 0, 500)));
                    box.SetDatabaseDefaults(doc.Database);
                    ms.AppendEntity(box);
                    tr.AddNewlyCreatedDBObject(box, true);
                    boxHandle = box.Handle.ToString();
                    tr.Commit();
                }
                var fr = Ex(new Dictionary<string, object> { ["format"] = "fbx", ["output"] = fbx, ["handles"] = new List<object> { boxHandle } });
                var head = File.ReadAllBytes(fbx);
                if (head.Length < 200 || Encoding.ASCII.GetString(head, 0, 18) != "Kaydara FBX Binary") errs.Add("FBX không đúng dạng");
                if (Convert.ToInt32(fr["triangles"]) < 12) errs.Add($"FBX chỉ có {fr["triangles"]} tam giác");
                using (doc.LockDocument())
                using (var tr = doc.TransactionManager.StartTransaction())
                {
                    tr.GetObject(Acad.IdFromHandle(doc.Database, boxHandle), OpenMode.ForWrite).Erase();
                    tr.Commit();
                }
                return errs.Count == 0
                    ? new SelfTestRules.Verdict(true, $"DWG 2010 đọc lại đúng đời, DXF 2013, FBX {fr["triangles"]} tam giác; bản vẽ đang mở vẫn là {Path.GetFileName(before)}")
                    : new SelfTestRules.Verdict(false, string.Join("; ", errs));
            });

            // Nâng cấp đợt H3 (shared with H4): another drawing read next to the open one (side database, released at once):
            // a DWG and a DXF copy of this drawing give the same number of objects; the file can be deleted right after (not locked)
            Check("Nâng cấp đợt H3: đọc bản vẽ khác chỉ để đọc (DWG + DXF, không khóa file, bản vẽ đang mở không đổi)", () =>
            {
                var errs = new List<string>();
                string before = doc.Name;
                var ctx0 = new ToolContext(doc, null, false, null);
                string dwg = Path.Combine(dir, "h3-doc-cung.dwg"), dxf = Path.Combine(dir, "h3-doc-cung.dxf");
                foreach (var f in new[] { dwg, dxf }) if (File.Exists(f)) File.Delete(f);
                DrawingService.ExportDrawing(ctx0, new Params("export_drawing", new Dictionary<string, object> { ["format"] = "dwg", ["output"] = dwg }));
                DrawingService.ExportDrawing(ctx0, new Params("export_drawing", new Dictionary<string, object> { ["format"] = "dxf", ["output"] = dxf }));
                int CountOf(string f, out string fmt)
                {
                    using (var od = OtherDrawing.Open(ctx0, f, "selftest"))
                    using (var tr = od.Db.TransactionManager.StartTransaction())
                    {
                        od.ModelEntities(tr, 1000000, out int total);
                        fmt = (string)od.Info()["format"];
                        tr.Commit();
                        return total;
                    }
                }
                int nDwg = CountOf(dwg, out string f1), nDxf = CountOf(dxf, out string f2);
                if (nDwg <= 0) errs.Add("DWG đọc được 0 đối tượng");
                if (nDwg != nDxf) errs.Add($"DWG {nDwg} đối tượng, DXF {nDxf}");
                try { File.Delete(dwg); File.Delete(dxf); } catch (Exception ex) { errs.Add("file còn bị khóa sau khi đọc: " + ex.Message); }
                try { OtherDrawing.Open(ctx0, Path.Combine(dir, "khong-co.dwg"), "selftest").Dispose(); errs.Add("file không có mà không báo lỗi"); }
                catch (ToolException) { }
                if (doc.Name != before) errs.Add("bản vẽ đang mở bị đổi tên");
                return errs.Count == 0 ? new SelfTestRules.Verdict(true, $"{nDwg} đối tượng, {f1}; DXF {f2}") : new SelfTestRules.Verdict(false, string.Join("; ", errs));
            });

            // Nâng cấp đợt H4: learn a company standard from a copy of this drawing (into a test folder, never the user's
            // standards), read it back, delete it with its card token; the template file is unchanged
            Check("Nâng cấp đợt H4: học chuẩn công ty từ bản vẽ mẫu (layer, kiểu chữ, file mẫu không đổi), xem, xóa", () =>
            {
                var errs = new List<string>();
                var ctx0 = new ToolContext(doc, null, false, null);
                string mau = Path.Combine(dir, "h4-mau.dwg");
                if (File.Exists(mau)) File.Delete(mau);
                DrawingService.ExportDrawing(ctx0, new Params("export_drawing", new Dictionary<string, object> { ["format"] = "dwg", ["output"] = mau }));
                var stamp = File.GetLastWriteTimeUtc(mau);
                long size = new FileInfo(mau).Length;
                string keep = DrawingService.CompanyRoot;
                DrawingService.CompanyRoot = Path.Combine(dir, "chuan-cong-ty");
                try
                {
                    var r = (Dictionary<string, object>)DrawingService.CompanyStandardTool(ctx0, new Params("company_standard", new Dictionary<string, object> { ["action"] = "learn", ["file"] = mau, ["name"] = "Tự kiểm H4" }));
                    int layers = Convert.ToInt32(r["layers"]);
                    if (layers <= 0) errs.Add("không học được layer nào");
                    if (!(r["template_kept"] is bool kept && kept)) errs.Add("không giữ được bản chép file mẫu");
                    var shown = (Dictionary<string, object>)DrawingService.CompanyStandardTool(ctx0, new Params("company_standard", new Dictionary<string, object> { ["action"] = "show", ["name"] = "tu kiem h4" }));
                    if (Convert.ToInt32(shown["layers"]) != layers) errs.Add("xem lại không ra cùng số layer");
                    try
                    {
                        DrawingService.CompanyStandardTool(ctx0, new Params("company_standard", new Dictionary<string, object> { ["action"] = "delete", ["name"] = "Tự kiểm H4" }));
                        errs.Add("xóa mà không hỏi thẻ");
                    }
                    catch (ToolException) { }
                    DrawingService.CompanyStandardTool(ctx0, new Params("company_standard", new Dictionary<string, object>
                    {
                        ["action"] = "delete", ["name"] = "Tự kiểm H4",
                        [SolidLogic.UserConfirmedParam] = new List<object> { CompanyStandardLogic.Token("delete", "Tự kiểm H4") },
                    }));
                    if (CompanyStandardLogic.List(DrawingService.CompanyRoot).Count != 0) errs.Add("xóa rồi vẫn còn");
                    if (File.GetLastWriteTimeUtc(mau) != stamp || new FileInfo(mau).Length != size) errs.Add("file mẫu bị đổi");
                    try { File.Delete(mau); } catch (Exception ex) { errs.Add("file mẫu còn bị khóa: " + ex.Message); }
                    return errs.Count == 0 ? new SelfTestRules.Verdict(true, $"{layers} layer, {((List<object>)r["text_styles"]).Count} kiểu chữ; xóa có thẻ; file mẫu không đổi")
                        : new SelfTestRules.Verdict(false, string.Join("; ", errs));
                }
                finally { DrawingService.CompanyRoot = keep; }
            });

            // Nâng cấp đợt H3: compare with a saved copy: one line drawn after the copy is "added", matched by handle
            Check("Nâng cấp đợt H3: so sánh hai bản vẽ (bản sao đã lưu + 1 đường mới = 1 thêm, 0 bớt)", () =>
            {
                var errs = new List<string>();
                var ctx0 = new ToolContext(doc, null, false, null);
                string copy = Path.Combine(dir, "h3-ban-cu.dwg");
                if (File.Exists(copy)) File.Delete(copy);
                DrawingService.ExportDrawing(ctx0, new Params("export_drawing", new Dictionary<string, object> { ["format"] = "dwg", ["output"] = copy }));
                string lineHandle;
                using (doc.LockDocument())
                using (var tr = doc.TransactionManager.StartTransaction())
                {
                    var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(doc.Database), OpenMode.ForWrite);
                    var ln = new Line(new Point3d(180000, 0, 0), new Point3d(183000, 0, 0));
                    ln.SetDatabaseDefaults(doc.Database);
                    ms.AppendEntity(ln);
                    tr.AddNewlyCreatedDBObject(ln, true);
                    lineHandle = ln.Handle.ToString();
                    tr.Commit();
                }
                Dictionary<string, object> r;
                using (var tr = doc.TransactionManager.StartTransaction())
                {
                    r = (Dictionary<string, object>)DrawingService.CompareDrawings(new ToolContext(doc, tr, false, null),
                        new Params("compare_drawings", new Dictionary<string, object> { ["file"] = copy }));
                    tr.Abort();
                }
                // a whole-drawing Wblock copy normally keeps the handles (match handle); geometry still finds the new line
                var diffs = ((List<object>)r["differences"]).Cast<Dictionary<string, object>>().ToList();
                if (!diffs.Any(d => (string)d["change"] == "added" && (string)d["handle"] == lineHandle)) errs.Add("đường mới không được báo là thêm");
                if (Convert.ToInt32(r["removed"]) != 0) errs.Add($"báo {r["removed"]} bớt (cần 0)");
                using (doc.LockDocument())
                using (var tr = doc.TransactionManager.StartTransaction())
                {
                    var id = doc.Database.GetObjectId(false, new Handle(Convert.ToInt64(lineHandle, 16)), 0);
                    tr.GetObject(id, OpenMode.ForWrite).Erase();
                    tr.Commit();
                }
                try { File.Delete(copy); } catch (Exception ex) { errs.Add("file so sánh còn bị khóa: " + ex.Message); }
                return errs.Count == 0
                    ? new SelfTestRules.Verdict(true, $"thêm {r["added"]}, bớt {r["removed"]}, đổi {r["changed"]} ({r["match"]})")
                    : new SelfTestRules.Verdict(false, string.Join("; ", errs));
            });

            // Nâng cấp đợt H8: a pad + a strip footing, a beam's bars (2Ø18 / 2Ø16), the schedule (weight = 0.00617·d²·L), all erased
            Check("Nâng cấp đợt H8: kết cấu (móng đơn + móng băng, thép dầm 2Ø18 / 2Ø16, bảng thống kê thép)", () =>
            {
                var errs = new List<string>();
                var made = new List<string>();
                Dictionary<string, object> Run(Func<ToolContext, Params, object> h, string tool, Dictionary<string, object> d, bool write)
                {
                    using (doc.LockDocument())
                    using (var tr = doc.TransactionManager.StartTransaction())
                    {
                        var r = (Dictionary<string, object>)h(new ToolContext(doc, tr, write, null), new Params(tool, d));
                        tr.Commit();
                        return r;
                    }
                }
                List<object> Pt(double x, double y) => new List<object> { x, y };
                try
                {
                    var pad = Run(DrawingService.BuildFooting, "build_footing", new Dictionary<string, object> { ["kind"] = "pad", ["positions"] = new List<object> { Pt(400000, 0) } }, true);
                    made.AddRange(((List<object>)pad["handles"]).Cast<string>());
                    var strip = Run(DrawingService.BuildFooting, "build_footing", new Dictionary<string, object> { ["kind"] = "strip", ["path_points"] = new List<object> { Pt(405000, 0), Pt(410000, 0), Pt(410000, 4000) } }, true);
                    made.AddRange(((List<object>)strip["handles"]).Cast<string>());
                    if (Convert.ToDouble(pad["volume_m3"]) <= 0 || Convert.ToDouble(strip["volume_m3"]) <= 0) errs.Add("móng không có thể tích");
                    if (!pad.ContainsKey("sample_sizes")) errs.Add("không báo cỡ mẫu");
                    var beam = Run(DrawingService.DrawRebar, "draw_rebar", new Dictionary<string, object>
                        { ["element"] = "beam", ["position"] = Pt(400000, 10000), ["width"] = 220.0, ["height"] = 400.0, ["span"] = 5000.0, ["bottom"] = "2Ø18", ["top"] = "2Ø16", ["start_mark"] = 901 }, true);
                    made.AddRange(((List<object>)beam["handles"]).Cast<string>());
                    var s = Run(DrawingService.RebarSchedule, "rebar_schedule", new Dictionary<string, object> { ["handles"] = new List<object>(((List<object>)beam["handles"]).Cast<object>()) }, false);
                    var rows = ((List<object>)s["rows"]).Cast<Dictionary<string, object>>().ToList();
                    var b18 = rows.FirstOrDefault(r => Convert.ToInt32(r["mark"]) == 901);
                    if (b18 == null) errs.Add("bảng thiếu thanh 901 (2Ø18)");
                    else
                    {
                        double want = Math.Round(Convert.ToDouble(b18["length_mm"]) / 1000 * Convert.ToInt32(b18["count"]) * RebarLogic.KgPerM(18), 2);
                        if (Math.Abs(Convert.ToDouble(b18["kg"]) - want) > 0.011) errs.Add($"khối lượng 2Ø18 {b18["kg"]} kg (cần {want})");
                    }
                    if (rows.Count != 3) errs.Add($"bảng có {rows.Count} dòng (cần 3: dưới, trên, đai)");
                    return errs.Count == 0
                        ? new SelfTestRules.Verdict(true, $"móng {pad["volume_m3"]} + {strip["volume_m3"]} m³; {rows.Count} loại thanh, {s["total_kg"]} kg")
                        : new SelfTestRules.Verdict(false, string.Join("; ", errs));
                }
                finally
                {
                    using (doc.LockDocument())
                    using (var tr = doc.TransactionManager.StartTransaction())
                    {
                        foreach (var h in made)
                        {
                            try { tr.GetObject(doc.Database.GetObjectId(false, new Handle(Convert.ToInt64(h, 16)), 0), OpenMode.ForWrite).Erase(); } catch (Exception) { }
                        }
                        tr.Commit();
                    }
                }
            });

            // Nâng cấp đợt H7: an L drain route (one elbow), a branch from it (a tee), the schedule, the check against a beam
            Check("Nâng cấp đợt H7: ống MEP 3D (tuyến chữ L có co, nhánh có tê, thống kê, soát va chạm với dầm)", () =>
            {
                var errs = new List<string>();
                var made = new List<string>();
                Dictionary<string, object> Run(Func<ToolContext, Params, object> h, string tool, Dictionary<string, object> d, bool write)
                {
                    using (doc.LockDocument())
                    using (var tr = doc.TransactionManager.StartTransaction())
                    {
                        var r = (Dictionary<string, object>)h(new ToolContext(doc, tr, write, null), new Params(tool, d));
                        tr.Commit();
                        return r;
                    }
                }
                List<object> Pts(params double[] xy) { var l = new List<object>(); for (int i = 0; i + 1 < xy.Length; i += 2) l.Add(new List<object> { xy[i], xy[i + 1] }); return l; }
                try
                {
                    // a beam across the route (300 wide, 500 deep, its centre at the pipe height)
                    using (doc.LockDocument())
                    using (var tr = doc.TransactionManager.StartTransaction())
                    {
                        var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(doc.Database), OpenMode.ForWrite);
                        var bm = new Solid3d();
                        bm.SetDatabaseDefaults(doc.Database);
                        bm.CreateBox(300, 4000, 500);
                        bm.TransformBy(Matrix3d.Displacement(new Vector3d(302000, 0, 3000)));
                        ms.AppendEntity(bm);
                        tr.AddNewlyCreatedDBObject(bm, true);
                        made.Add(bm.Handle.ToString());
                        tr.Commit();
                    }
                    var a = Run(DrawingService.DrawMep, "draw_mep", new Dictionary<string, object>
                        { ["system"] = "drain", ["use"] = "wc", ["points"] = Pts(300000, 0, 304000, 0, 304000, 2000), ["elevation"] = 3000.0 }, true);
                    var ha = ((List<object>)a["handles"]).Cast<string>().ToList();
                    made.AddRange(ha);
                    if (Convert.ToInt32(a["elbows"]) != 1) errs.Add($"tuyến chữ L có {a["elbows"]} co (cần 1)");
                    var b = Run(DrawingService.DrawMep, "draw_mep", new Dictionary<string, object>
                        { ["system"] = "drain", ["use"] = "floor", ["points"] = Pts(300500, 0, 300500, -1500), ["elevation"] = 2990.0, ["connect_to"] = ha[0] }, true);
                    made.AddRange(((List<object>)b["handles"]).Cast<string>());
                    if (!b.ContainsKey("tee")) errs.Add("nhánh không có tê");
                    var s = Run(DrawingService.MepReport, "mep_report", new Dictionary<string, object> { ["action"] = "schedule" }, false);
                    var rows = ((List<object>)s["rows"]).Cast<Dictionary<string, object>>().ToList();
                    if (!rows.Any(r => (string)r["size"] == "D" + MepLogic.Num(H7Numbers.DrainWcMm) && Convert.ToInt32(r["elbows"]) == 1)) errs.Add("thống kê thiếu dòng ống chính có 1 co");
                    if (rows.Sum(r => Convert.ToInt32(r["tees"])) != 1) errs.Add("thống kê không đếm được 1 tê");
                    var c = Run(DrawingService.MepReport, "mep_report", new Dictionary<string, object> { ["action"] = "clash", ["other_handles"] = new List<object> { made[0] } }, false);
                    if (Convert.ToInt32(c["clashes"]) < 1) errs.Add("không thấy ống chạm dầm");
                    return errs.Count == 0
                        ? new SelfTestRules.Verdict(true, $"ống chính {a["length_m"]} m, {a["elbows"]} co; nhánh có tê; {rows.Count} dòng thống kê; {c["clashes"]} chỗ chạm dầm, {c["close"]} chỗ sát")
                        : new SelfTestRules.Verdict(false, string.Join("; ", errs));
                }
                finally
                {
                    using (doc.LockDocument())
                    using (var tr = doc.TransactionManager.StartTransaction())
                    {
                        foreach (var h in made)
                        {
                            try { tr.GetObject(doc.Database.GetObjectId(false, new Handle(Convert.ToInt64(h, 16)), 0), OpenMode.ForWrite).Erase(); } catch (Exception) { }
                        }
                        tr.Commit();
                    }
                }
            });

            // Nâng cấp đợt H5: two copies of this drawing in a folder: plan, check both (read only), set up the standard in
            // both (a backup first, then the file written); the card token is needed; the open drawing is unchanged
            Check("Nâng cấp đợt H5: làm nhiều file (soát 2 file, áp chuẩn 2 file có sao lưu, cần thẻ)", () =>
            {
                var errs = new List<string>();
                string before = doc.Name;
                var ctx0 = new ToolContext(doc, null, false, null);
                string folder = Path.Combine(dir, "h5-thu-muc");
                Directory.CreateDirectory(folder);
                foreach (var n in new[] { "a.dwg", "b.dwg" })
                    DrawingService.ExportDrawing(ctx0, new Params("export_drawing", new Dictionary<string, object> { ["format"] = "dwg", ["output"] = Path.Combine(folder, n), ["overwrite"] = true }));
                Dictionary<string, object> B(Dictionary<string, object> q) => (Dictionary<string, object>)DrawingService.BatchFiles(ctx0, new Params("batch_files", q));
                var plan = B(new Dictionary<string, object> { ["action"] = "plan", ["task"] = "check", ["folder"] = folder });
                if (Convert.ToInt32(plan["count"]) != 2) errs.Add($"kế hoạch có {plan["count"]} file (cần 2)");
                string stamp = (string)plan["stamp"];
                try { B(new Dictionary<string, object> { ["action"] = "run", ["task"] = "check", ["folder"] = folder, ["index"] = 0, ["stamp"] = stamp }); errs.Add("chạy mà không cần thẻ"); }
                catch (ToolException) { }
                var ok = new List<object> { plan["confirm_token"] };
                for (int i = 0; i < 2; i++)
                {
                    var r = B(new Dictionary<string, object> { ["action"] = "run", ["task"] = "check", ["folder"] = folder, ["index"] = i, ["stamp"] = stamp, [SolidLogic.UserConfirmedParam] = ok });
                    if ((string)r["status"] != "ok") errs.Add($"soát {r["file"]}: {r["status"]} {(r.TryGetValue("reason", out var why) ? why : "")}");
                }
                var sp = B(new Dictionary<string, object> { ["action"] = "plan", ["task"] = "standards", ["folder"] = folder, ["scale"] = "1:100" });
                var sok = new List<object> { sp["confirm_token"] };
                for (int i = 0; i < 2; i++)
                {
                    var r = B(new Dictionary<string, object> { ["action"] = "run", ["task"] = "standards", ["folder"] = folder, ["scale"] = "1:100", ["index"] = i, ["stamp"] = (string)sp["stamp"], [SolidLogic.UserConfirmedParam] = sok });
                    if ((string)r["status"] != "ok") errs.Add($"áp chuẩn {r["file"]}: {r["status"]} {(r.TryGetValue("reason", out var why) ? why : "")}");
                    else if (!File.Exists((string)r["backup"])) errs.Add("không có bản sao lưu");
                }
                using (var side = new Database(false, true))
                {
                    side.ReadDwgFile(Path.Combine(folder, "a.dwg"), FileOpenMode.OpenForReadAndAllShare, true, "");
                    using (var tr = side.TransactionManager.StartTransaction())
                    {
                        if (!((TextStyleTable)tr.GetObject(side.TextStyleTableId, OpenMode.ForRead)).Has("VN-ARIAL")) errs.Add("file a.dwg chưa có kiểu VN-ARIAL sau khi áp chuẩn");
                        tr.Commit();
                    }
                }
                if (Directory.GetFiles(folder, ".claudecad-tam-*").Length > 0) errs.Add("còn file tạm");
                if (doc.Name != before) errs.Add("bản vẽ đang mở bị đổi tên");
                try { Directory.Delete(folder, true); } catch (Exception ex) { errs.Add("thư mục còn bị khóa: " + ex.Message); }
                return errs.Count == 0 ? new SelfTestRules.Verdict(true, "soát 2 file, áp chuẩn 2 file (có sao lưu), cần thẻ") : new SelfTestRules.Verdict(false, string.Join("; ", errs));
            });

            // Nâng cấp đợt H6: a survey sheet (CSV, VN-2000 axes, a sloping ground) → points, contours, an alignment,
            // chainage ticks, a long section with a design line, cross sections (test drawing only)
            Check("Nâng cấp đợt H6: hạ tầng (nhập điểm CSV, đồng mức, lý trình, trắc dọc, trắc ngang)", () =>
            {
                var errs = new List<string>();
                string csv = Path.Combine(dir, "h6-diem.csv");
                var sb = new System.Text.StringBuilder("Tên;X;Y;Cao độ\r\n");
                int n = 0;
                for (int i = 0; i <= 10; i++)
                    for (int j = 0; j <= 10; j++)
                        sb.Append($"P{++n};{(1000 + i * 10).ToString(CultureInfo.InvariantCulture)};{(2000 + j * 10).ToString(CultureInfo.InvariantCulture)};{(10 + j * 0.1 + i * 0.05).ToString("0.000", CultureInfo.InvariantCulture).Replace('.', ',')}\r\n");
                File.WriteAllText(csv, sb.ToString());
                Dictionary<string, object> T(Dictionary<string, object> q)
                {
                    using (doc.LockDocument())
                    using (var tr = doc.TransactionManager.StartTransaction())
                    {
                        var r = (Dictionary<string, object>)DrawingService.TerrainTool(new ToolContext(doc, tr, true, null), new Params("terrain", q));
                        tr.Commit();
                        return r;
                    }
                }
                var imp = T(new Dictionary<string, object> { ["action"] = "import_points", ["file"] = csv, ["origin"] = new List<object> { 1000.0, 2000.0 } });
                if (Convert.ToInt32(imp["points"]) != 121) errs.Add($"nhập {imp["points"]} điểm (cần 121)");
                var con = T(new Dictionary<string, object> { ["action"] = "contours", ["interval"] = 0.5 });
                if (Convert.ToInt32(con["minor"]) + Convert.ToInt32(con["major"]) < 3) errs.Add($"đồng mức: {con["minor"]} + {con["major"]} đường");
                string align;
                using (doc.LockDocument())
                using (var tr = doc.TransactionManager.StartTransaction())
                {
                    var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(doc.Database), OpenMode.ForWrite);
                    var pl = new Polyline();
                    pl.AddVertexAt(0, new Point2d(5000, 50000), 0, 0, 0);
                    pl.AddVertexAt(1, new Point2d(50000, 60000), 0, 0, 0);
                    pl.AddVertexAt(2, new Point2d(95000, 50000), 0, 0, 0);
                    pl.SetDatabaseDefaults(doc.Database);
                    ms.AppendEntity(pl); tr.AddNewlyCreatedDBObject(pl, true);
                    align = pl.Handle.ToString();
                    tr.Commit();
                }
                var sta = T(new Dictionary<string, object> { ["action"] = "stations", ["alignment_handle"] = align });
                if (Convert.ToInt32(sta["stakes"]) < 3) errs.Add($"lý trình: {sta["stakes"]} cọc");
                // Sửa KTP lượt 2 (KTP-47b): in a mm drawing the stakes run the whole alignment and the last one sits on its end
                using (doc.LockDocument())
                using (var tr = doc.TransactionManager.StartTransaction())
                {
                    var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(doc.Database), OpenMode.ForRead);
                    var mids = new List<Point3d>();
                    foreach (ObjectId id in ms)
                        if (tr.GetObject(id, OpenMode.ForRead) is Line ln && ln.Layer == H6Numbers.LayerStation.name)
                            mids.Add(new Point3d((ln.StartPoint.X + ln.EndPoint.X) / 2, (ln.StartPoint.Y + ln.EndPoint.Y) / 2, 0));
                    var end = new Point3d(95000, 50000, 0);
                    double toEnd = mids.Count == 0 ? double.MaxValue : mids.Min(m => m.DistanceTo(end));
                    if (toEnd >= 1) errs.Add($"lý trình: cọc cuối cách điểm cuối tuyến {toEnd:0.###} mm (cần < 1 mm)");
                    tr.Commit();
                }
                var pro = T(new Dictionary<string, object>
                {
                    ["action"] = "profile", ["alignment_handle"] = align, ["position"] = new List<object> { 0.0, -200000.0 },
                    ["design"] = new List<object> { new List<object> { 0.0, 10.5 }, new List<object> { 92.0, 11.0 } },
                });
                if (Convert.ToInt32(pro["stakes"]) < 6) errs.Add($"trắc dọc: {pro["stakes"]} cọc");
                if (pro.ContainsKey("off_surface")) errs.Add("trắc dọc: có cọc ngoài mặt địa hình");
                var crs = T(new Dictionary<string, object> { ["action"] = "cross_sections", ["alignment_handle"] = align, ["half_width"] = 8.0, ["position"] = new List<object> { 0.0, -400000.0 } });
                if (Convert.ToInt32(crs["sections"]) < 5) errs.Add($"trắc ngang: {crs["sections"]} mặt cắt");
                try { File.Delete(csv); } catch (Exception) { }
                return errs.Count == 0
                    ? new SelfTestRules.Verdict(true, $"121 điểm, {Convert.ToInt32(con["minor"]) + Convert.ToInt32(con["major"])} đồng mức, {pro["stakes"]} cọc, {crs["sections"]} trắc ngang")
                    : new SelfTestRules.Verdict(false, string.Join("; ", errs));
            });

            // Nâng cấp đợt I1: the company numbers: with no standard the tools keep the approved defaults; a standard used for one
            // call changes them and the source says where the number came from (nothing is written on this computer)
            Check("Nâng cấp đợt I1: bộ chuẩn công ty học số từ tài liệu", () =>
            {
                var errs = new List<string>();
                using (CompanyNumbers.Use(null))
                {
                    if (H8Numbers.CoverBeam != 25 || H7Numbers.DrainSlopePercent != 2 || H6Numbers.StakeDetailM != 20) errs.Add("số mặc định đổi khi chưa chọn bộ chuẩn");
                    var s = new CompanyStandard { Name = "Tự kiểm tra" };
                    s.Numbers["s.cover_beam"] = new NumberValue { Value = 30, File = "quy-dinh.pdf", Page = "tr. 4", Quote = "lớp bảo vệ dầm 30 mm" };
                    using (CompanyNumbers.Use(s))
                    {
                        if (H8Numbers.CoverBeam != 30) errs.Add("lệnh không đọc số của bộ chuẩn đang dùng");
                        if (CompanyNumbers.Source("s.cover_beam").Page != "tr. 4") errs.Add("thiếu nguồn của số");
                    }
                    if (H8Numbers.CoverBeam != 25) errs.Add("không trả về số mặc định sau khi bỏ bộ chuẩn");
                }
                var catalog = NumberCatalog.ForPlan(Sidecar.Activation.Plan).Count;
                return errs.Count == 0
                    ? new SelfTestRules.Verdict(true, $"{catalog} mục số cho gói của máy; đang dùng: {CompanyNumbers.Active?.Name ?? "mặc định plugin"}")
                    : new SelfTestRules.Verdict(false, string.Join("; ", errs));
            });

            string versionFile = Path.Combine(dir, "version-copy.dwg");
            Do("Bản sao phiên bản (Wblock + SaveAs)", () =>
            {
                using (doc.LockDocument())
                using (var copy = doc.Database.Wblock())
                    copy.SaveAs(versionFile, DwgVersion.Current);
                return $"{new FileInfo(versionFile).Length / 1024.0:0.0} KB";
            });

            Do("Mở phiên bản trong tab chỉ xem rồi đóng", () =>
            {
                versionDoc = DocumentCollectionExtension.Open(dm, versionFile, true);
                bool readOnly = versionDoc.IsReadOnly;
                DocumentExtension.CloseAndDiscard(versionDoc);
                versionDoc = null;
                dm.MdiActiveDocument = doc;
                return readOnly ? "mở chỉ xem, đóng được" : "mở được nhưng không ở chế độ chỉ xem";
            });

            Do("Phím tắt Ctrl+Shift+Space", () => PluginApp.HotkeyEnabled ? "đã bật (thử bấm sau khi test xong)" : "đang tắt trong Cài đặt");

            UiChecks(Check, Collect);

            // clean up: close the test drawing, back to the user's drawing
            try { if (versionDoc != null && !versionDoc.IsDisposed) DocumentExtension.CloseAndDiscard(versionDoc); } catch { }
            try { if (doc != null && !doc.IsDisposed) DocumentExtension.CloseAndDiscard(doc); } catch (Exception ex) { Logger.Warn("selftest: close failed: " + ex.Message); }
            try { if (original != null && !original.IsDisposed) dm.MdiActiveDocument = original; } catch { }

            if (before != null)
            {
                var testDoc = doc;
                Check("Bản vẽ của cậu không bị đụng tới", () =>
                {
                    if (testDoc != null && !testDoc.IsDisposed)
                        return new SelfTestRules.Verdict(false, "bản vẽ tạm chưa đóng được — đóng tab đó, chọn không lưu");
                    if (original == null || original.IsDisposed)
                        return new SelfTestRules.Verdict(false, "bản vẽ đang mở lúc bắt đầu đã bị đóng trong lúc kiểm tra");
                    var after = DrawingState.Of(original);
                    return SelfTestRules.CheckUntouched(before.Name, before.Handseed, after.Handseed, before.Count, after.Count, before.Dbmod, after.Dbmod);
                });
            }
            return Report(steps, dir);
        }

        /// <summary>
        /// The checks that need no drawing: the right build for this AutoCAD, AutoCAD's palette theme, the
        /// status bar icon, then what the controller knows (styles, compact mode, queue, skills, connection).
        /// </summary>
        private static void UiChecks(Action<string, Func<SelfTestRules.Verdict>> check,
            Action<string, Func<List<(string name, bool ok, string detail)>>> collect)
        {
            check("Bản plugin đúng với đời AutoCAD", () =>
            {
                var asm = typeof(SelfTest).Assembly;
                string framework = asm.GetCustomAttribute<TargetFrameworkAttribute>()?.FrameworkName;
                string path = "";
                try { path = asm.Location; } catch { }
                var acad = AcApp.Version;
                return SelfTestRules.CheckBuild(acad.Major, acad.Minor, framework, Environment.Version.Major, path);
            });

            check("Theme palette của AutoCAD (màu + font cho khung chat)", () =>
            {
                var info = AcadTheme.Read();
                bool variableDark = Theme.AutoCadIsDark();
                if (info == null)
                    return SelfTestRules.CheckTheme(false, null, variableDark, 0, AcadTheme.ColorCount, null, 0, 0, AcadTheme.IsSubscribed);
                double contrast = 0;
                if (info.Brushes.TryGetValue(Theme.Fg, out var fg) && info.Brushes.TryGetValue(Theme.PanelBg, out var bg)
                    && fg is System.Windows.Media.SolidColorBrush f && bg is System.Windows.Media.SolidColorBrush b)
                    contrast = SelfTestRules.Contrast(f.Color.R, f.Color.G, f.Color.B, b.Color.R, b.Color.G, b.Color.B);
                return SelfTestRules.CheckTheme(true, info.IsDark, variableDark, info.Brushes.Count, AcadTheme.ColorCount,
                    info.Font?.Source, info.FontSize, contrast, AcadTheme.IsSubscribed);
            });

            check("Icon ClaudeCAD trên thanh trạng thái", StatusTray.SelfCheck);

            collect("Kiểm tra khung chat", () => PluginApp.Controller.UiSelfChecks());
            collect("Kiểm tra kết nối", () => PluginApp.Controller.Diagnostics());
        }

        /// <summary>What must not change in the user's drawing while the test runs on another one.</summary>
        private sealed class DrawingState
        {
            public string Name;
            public string Handseed;
            public long Count = -1;
            public int Dbmod = -1;

            public static DrawingState Of(Document d)
            {
                if (d == null || d.IsDisposed) return null;
                var db = d.Database;
                var s = new DrawingState { Name = d.Name, Handseed = db.Handseed.ToString() };
                try
                {
                    // ids only, nothing is opened for write: model space and every layout
                    long n = 0;
                    using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                    {
                        var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                        foreach (ObjectId id in bt)
                        {
                            var btr = (BlockTableRecord)tr.GetObject(id, OpenMode.ForRead);
                            if (!btr.IsLayout) continue;
                            foreach (ObjectId _ in btr) n++;
                        }
                        tr.Commit();
                    }
                    s.Count = n;
                }
                catch (Exception ex) { Logger.Warn("selftest: objects not counted: " + ex.Message); }
                try
                {
                    // DBMOD belongs to the active drawing: only readable while this one is in front
                    if (AcApp.DocumentManager.MdiActiveDocument == d) s.Dbmod = Convert.ToInt32(AcApp.GetSystemVariable("DBMOD"), CultureInfo.InvariantCulture);
                }
                catch { }
                return s;
            }
        }

        /// <summary>Test folders of earlier runs (kept when something failed) older than a week.</summary>
        private static void CleanOldRuns()
        {
            try
            {
                foreach (var d in Directory.GetDirectories(Path.GetTempPath(), "ClaudeCAD-selftest-*"))
                    if (DateTime.Now - Directory.GetLastWriteTime(d) > TimeSpan.FromDays(7))
                        try { Directory.Delete(d, true); } catch { }
            }
            catch { }
        }

        private static string Report(List<Step> steps, string dir)
        {
            var sb = new StringBuilder();
            sb.AppendLine(ProductInfo.DisplayName + L.Tr(" — tự kiểm tra ") + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
            sb.AppendLine(new string('=', 60));
            foreach (var s in steps)
                sb.AppendLine($"{(s.Ok ? "✓" : "✗")} {L.Tr(s.Name)}{(s.Ms > 0 ? $" ({s.Ms} ms)" : "")}: {s.Detail}");
            int bad = steps.Count(s => !s.Ok);
            var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            sb.AppendLine(new string('=', 60));
            sb.AppendLine(bad == 0 ? L.Tr("Tất cả đều đạt.") : L.Tr("{0} mục chưa đạt — gửi file này (và log CLAUDECHATLOG) cho người phát triển.", bad));
            if (bad == 0)
            {
                // nothing to investigate: keep only the picture (next to the report), drop the test drawings
                try
                {
                    var png = Path.Combine(dir, "capture.png");
                    if (File.Exists(png))
                    {
                        Directory.CreateDirectory(Logger.LogDirectory);
                        var keep = Path.Combine(Logger.LogDirectory, "selftest-" + stamp + ".png");
                        File.Copy(png, keep, true);
                        sb.AppendLine(L.Tr("Ảnh chụp thử: ") + keep);
                    }
                    Directory.Delete(dir, true);
                }
                catch (Exception ex) { Logger.Warn("selftest folder not removed: " + ex.Message); sb.AppendLine(L.Tr("Thư mục thử: ") + dir); }
            }
            else sb.AppendLine(L.Tr("Thư mục thử (giữ lại để kiểm tra): ") + dir);
            var file = Path.Combine(Logger.LogDirectory, "selftest-" + stamp + ".txt");
            try
            {
                Directory.CreateDirectory(Logger.LogDirectory);
                File.WriteAllText(file, sb.ToString(), new UTF8Encoding(true));
                Process.Start("notepad.exe", "\"" + file + "\"");
            }
            catch (Exception ex) { Logger.Warn("selftest report not written: " + ex.Message); }
            return L.Tr("{0}/{1} mục đạt. Báo cáo: {2}", steps.Count - bad, steps.Count, file);
        }
    }
}

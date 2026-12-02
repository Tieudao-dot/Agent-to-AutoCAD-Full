# Bàn giao: Nâng cấp đợt I2: gom số kích thước 3D kiến trúc (02/12/2026)

Thread `session_01D56HmFrL65iF9oJokvqXw5` (người viết). Nhánh `full/nang-cap-i2`, tách từ `full/nang-cap-h-tong-the-2` @ `f94e2e2`,
chạy cùng lúc với I1 (`full/nang-cap-i1`, thread đợt F2). Bước I3 gộp hai nhánh.

**Không đổi gì khách thấy.** Không đổi số mặc định nào, không đổi lời báo nào. Chưa thử trên AutoCAD thật (không cần: chỉ dời chỗ
khai báo số).

## 1. Đã làm

- File mới `plugin/ClaudeCAD.Plugin/Core/ArchNumbers.cs`:
  - mọi số mặc định khách gặp của nhóm 3D kiến trúc (cùng kiểu `H8Numbers`);
  - danh mục `ArchNumbers.Items`: mỗi số có **mã** (`arch.…`), nhóm, tên tiếng Việt, đơn vị, mặc định, **khoảng hợp lý đề
    xuất**, mô tả ngắn (các từ khóa để Claude tìm trong tài liệu ở đợt I), chỗ dùng cũ; `ArchNumbers.Find(code)`.
- Tên cũ các lệnh đang đọc **giữ nguyên**, nay lấy giá trị từ `ArchNumbers` (vd `FloorPlanLogic.DefaultWallHeight =
  ArchNumbers.WallHeight`):
  - `FloorPlanLogic` (`build_3d_from_plan`) và `PlanOptions`;
  - `StairLogic` (`build_stair`), cả hai ngưỡng cảnh báo bước chân và số bậc một vế;
  - `RoofLogic` (`build_roof`);
  - `RailingLogic` (`build_railing`);
  - `Solid3Logic` (`build_beam`);
  - `LibraryBlocks` (`insert_library_block`): bề rộng cửa đi / cửa sổ, chiều dày tường của block.
- Không đụng `H6Numbers` / `H7Numbers` / `H8Numbers`, phần chuẩn công ty (H4), giao diện ⚙ (I1 làm).
- Bảng số của trợ lý (`agent/src/tools/plan3d.ts`, `solids3.ts`) giữ nguyên; test mới buộc chúng khớp `ArchNumbers`.

## 2. Bảng số đã gom (mặc định = giá trị ở `f94e2e2`, test chứng minh)

| Mã | Tên | Mặc định | Khoảng đề xuất | Chỗ dùng cũ |
| --- | --- | --- | --- | --- |
| `arch.wall_height` | Chiều cao tường một tầng | 3300 mm | 2700 – 4500 | `FloorPlanLogic.DefaultWallHeight` |
| `arch.slab_thickness` | Chiều dày sàn | 150 mm | 100 – 250 | `FloorPlanLogic.DefaultSlabThickness` |
| `arch.wall_min_thickness` | Tường mỏng nhất nhận ra trên mặt bằng | 50 mm | 30 – 100 | `FloorPlanLogic.DefaultMinThickness`, `PlanOptions.MinThickness` |
| `arch.wall_max_thickness` | Tường dày nhất nhận ra trên mặt bằng | 600 mm | 300 – 1000 | `FloorPlanLogic.DefaultMaxThickness`, `PlanOptions.MaxThickness` |
| `arch.door_height` | Chiều cao cửa đi | 2200 mm | 2000 – 2700 | `FloorPlanLogic.DefaultDoorHeight` |
| `arch.window_sill` | Cao độ bậu cửa sổ | 900 mm | 600 – 1200 | `FloorPlanLogic.DefaultSill` |
| `arch.window_height` | Chiều cao cửa sổ | 1500 mm | 1000 – 2200 | `FloorPlanLogic.DefaultWindowHeight` |
| `arch.door_width` | Bề rộng cửa đi 1 cánh | 900 mm | 700 – 1200 | `LibraryBlocks` "cua_di" |
| `arch.double_door_width` | Bề rộng cửa đi 2 cánh | 1400 mm | 1200 – 1800 | `LibraryBlocks` "cua_di_2_canh" |
| `arch.sliding_door_width` | Bề rộng cửa trượt 2 cánh | 1800 mm | 1400 – 3000 | `LibraryBlocks` "cua_truot" |
| `arch.window_width` | Bề rộng cửa sổ | 1200 mm | 600 – 2400 | `LibraryBlocks` "cua_so" |
| `arch.opening_wall_depth` | Chiều dày tường của block cửa trượt / cửa sổ | 220 mm | 100 – 300 | `LibraryBlocks` "cua_truot", "cua_so" (Depth) |
| `arch.stair_riser` | Chiều cao bậc | 160 mm | 150 – 180 | `StairLogic.DefaultRiser` |
| `arch.stair_tread` | Chiều rộng bậc | 280 mm | 250 – 320 | `StairLogic.DefaultTread` |
| `arch.stair_width` | Bề rộng vế thang | 1000 mm | 900 – 1400 | `StairLogic.DefaultWidth` |
| `arch.stair_waist` | Chiều dày bản thang và chiếu nghỉ | 120 mm | 100 – 180 | `StairLogic.DefaultWaist` |
| `arch.stair_gap` | Khe giữa hai vế thang chữ U | 100 mm | 50 – 300 | `StairLogic.DefaultGap` |
| `arch.stair_top_ledge` | Đoạn bậc trên cùng chạy lên sàn trên | 100 mm | 50 – 200 | `StairLogic.TopLedge` |
| `arch.stair_rail_height` | Chiều cao tay vịn thang | 900 mm | 900 – 1100 | `StairLogic.RailHeight` |
| `arch.stair_rail_size` | Tiết diện tay vịn thang | 50 mm | 40 – 60 | `StairLogic.RailSize` |
| `arch.stair_post_size` | Tiết diện trụ lan can thang | 50 mm | 40 – 60 | `StairLogic.PostSize` |
| `arch.stair_post_spacing` | Khoảng cách trụ lan can thang (lớn nhất) | 1500 mm | 1000 – 2000 | `StairLogic.MaxPostSpacing` |
| `arch.stair_step_rule_warn_min` | Cảnh báo khi 2 × cao bậc + rộng bậc dưới | 550 mm | 540 – 600 | `StairLogic` (lời cảnh báo, trước là số viết thẳng) |
| `arch.stair_step_rule_warn_max` | Cảnh báo khi 2 × cao bậc + rộng bậc trên | 700 mm | 650 – 720 | như trên |
| `arch.stair_step_rule_comfort_min` | Bước chân thoải mái, cận dưới (ghi trong cảnh báo) | 600 mm | 580 – 620 | như trên |
| `arch.stair_step_rule_comfort_max` | Bước chân thoải mái, cận trên | 650 mm | 630 – 660 | như trên |
| `arch.stair_max_risers` | Số bậc một vế quá thì cảnh báo | 18 bậc | 15 – 20 | `StairLogic.MaxRisersPerFlightHint` |
| `arch.railing_height` | Chiều cao lan can | 1100 mm | 900 – 1200 | `RailingLogic.DefaultHeight` |
| `arch.railing_post_spacing` | Khoảng cách trụ lan can | 1500 mm | 1000 – 2000 | `RailingLogic.DefaultPostSpacing` |
| `arch.railing_rail_size` | Tiết diện tay vịn / thanh ngang | 50 mm | 40 – 60 | `RailingLogic.RailSize` |
| `arch.railing_post_size` | Tiết diện trụ lan can | 50 mm | 40 – 80 | `RailingLogic.PostSize` |
| `arch.railing_bar_size` | Tiết diện song lan can | 20 mm | 12 – 25 | `RailingLogic.BarSize` |
| `arch.railing_bottom_gap` | Khe dưới lan can (từ sàn) | 100 mm | 50 – 100 | `RailingLogic.BottomGap` |
| `arch.railing_panel_thickness` | Chiều dày tấm lan can (kính) | 20 mm | 10 – 30 | `RailingLogic.PanelThickness` |
| `arch.roof_flat_thickness` | Chiều dày mái bằng | 150 mm | 100 – 200 | `RoofLogic.DefaultFlatThickness` |
| `arch.roof_sloped_thickness` | Chiều dày bản mái dốc | 120 mm | 80 – 150 | `RoofLogic.DefaultSlopedThickness` |
| `arch.roof_slope` | Độ dốc mái | 30° | 15 – 45 | `RoofLogic.DefaultSlopeDeg` |
| `arch.roof_overhang` | Chiều dài mái chìa | 600 mm | 300 – 1000 | `RoofLogic.DefaultOverhang` |
| `arch.beam_width` | Bề rộng dầm | 220 mm | 200 – 400 | `Solid3Logic.DefaultBeamWidth` |
| `arch.beam_height` | Chiều cao dầm | 400 mm | 300 – 800 | `Solid3Logic.DefaultBeamHeight` |

Cột: lấy cỡ từ mặt bằng, chiều cao theo tầng; **không có số mặc định riêng**. Chiếu nghỉ: sâu bằng bề rộng vế thang (không có số
riêng).

## 3. Con số chờ chủ dự án duyệt

**Khoảng đề xuất** ở cột "Khoảng đề xuất" mục 2 (40 dòng). Dùng cho bước I3 khi khách đưa bộ chuẩn: số đọc được từ tài liệu nằm
ngoài khoảng thì Claude hỏi lại. Khoảng này **không** chặn khách nhập số khác trong chat: giới hạn cứng các lệnh đang có (mục 4) giữ
nguyên. Căn cứ: thông lệ nhà ở / văn phòng Việt Nam, giới hạn cứng hiện có của từng lệnh (khoảng đề xuất luôn nằm trong đó).

## 4. Số không gom và lý do

- **Giới hạn cứng** (lệnh từ chối khi vượt), giữ nguyên chỗ cũ vì đề xuất đợt I ghi "giới hạn kỹ thuật không cho khách đổi":
  - `FloorPlanLogic`: `MinWallHeight` 100, `MaxWallHeight` 100000, `MaxThicknessLimit` 3000, `MaxSlabThickness` 5000, `MaxColumnSize`
    3000, `MaxStoreys` 50 và các số đếm (`MaxSegments`, `MaxBoxes`…);
  - `StairLogic`: `Min/MaxRiser` 100 / 250, `Min/MaxTread` 150 / 500, `Min/MaxWidth` 500 / 5000, `Min/MaxHeight`, `Min/MaxWaist`
    50 / 500, `MaxGap` 5000, `Min/MaxLanding` 600 / 10000;
  - `RoofLogic`: `Min/MaxThickness` 30 / 1000, `Min/MaxSlopeDeg` 5 / 60, `MaxOverhang` 3000, `MaxPoints`;
  - `RailingLogic`: `Min/MaxHeight` 300 / 3000, `Min/MaxPostSpacing` 200 / 6000;
  - `Solid3Logic`: `MinBeamSize` 50, `MaxBeamWidth` 3000, `MaxBeamHeight` 5000, số đường / đoạn tối đa;
  - `LibraryBlocks`: `MinWidth` / `MaxWidth` / `MinDepth` / `MaxDepth` từng block.
- **Quy tắc an toàn:** `RailingLogic.MaxBarGap` 100 (khe song lan can, an toàn trẻ em).
- **Số nội bộ, khách không thấy** (dung sai, mối nối khối): `PlanOptions.JoinTol` 5 và các dung sai nhận dạng mặt bằng,
  `StairLogic.LandingOverlap` 100 (vế thang chồng vào chiếu nghỉ để hợp khối), `StairLogic.SquareTol`, `RoofLogic.SlabOnWallTolMm` 1,
  `RoofLogic.JogTol`, `RoofRightAngled` (`WidthTieMm` 50, `SnapMinMm` 5, `MaxRightAngledCorners`, `MaxRoofPieces`), `Solid3Logic`
  (`JointTolDeg`, `MaxMitreDeg`, `MaxFillerDeg`), số đếm tối đa.
- **Nhóm bản vẽ 2D** (thuộc phần chuẩn công ty H4 / I1, không phải 3D kiến trúc): `SectionLogic.DefaultHatchScale` 10, tên / màu
  layer (`A-WALL-3D`, `RoofLogic.Layer3dColor` 30…), `F2Numbers` (cỡ chữ, khung tên…).
- **Thiết bị vệ sinh và block khác của thư viện** (bồn cầu, lavabo…): là ký hiệu 2D, không thuộc 3D kiến trúc. Đề nghị bước I3
  xét có đưa vào bộ chuẩn hay không.

## 5. Quan sát (không sửa, chỉ ghi)

- Chiều cao tay vịn **cầu thang 900** khác chiều cao **lan can 1100**. Hai số đã duyệt riêng (13/11 và đợt A), hợp lý (tay vịn thang
  thường thấp hơn lan can ban công), nhưng nên để chủ dự án xem lại cùng lúc khi duyệt khoảng.
- Ngưỡng cảnh báo bước chân là 550 / 700 trong khi câu cảnh báo nói "thoải mái 600 – 650": cố ý (chỉ cảnh báo khi lệch nhiều), giữ.

## 5a. Chỗ còn ghi cứng số kích thước 3D (cho I3; I2 không đổi chữ khách thấy)

Theo ghi chú của người rà I1 (luồng chính chuyển 02/12):

- **Kiểu dữ liệu:** `ArchNumbers` là `const` (số mặc định cố định) kèm danh mục `Items` (mã, tên, đơn vị, khoảng). Không có biến
  tĩnh để sửa lúc chạy. I3 truyền bộ chuẩn đang chọn vào từng lần gọi lệnh (vd tham số mặc định đọc từ bộ chuẩn rồi mới tới
  `ArchNumbers`), không sửa hằng.
- **Bảng số của trợ lý** (chép tay từ C#, test buộc khớp): `agent/src/tools/plan3d.ts` (`PLAN3D_LIMITS`: DefaultWallHeight,
  DefaultDoorHeight, DefaultSill, DefaultWindowHeight, DefaultSlabThickness, DefaultMin / MaxThickness; `RAILING`),
  `agent/src/tools/solids3.ts` (`STAIR_ROOF`, `SOLID3`). Mô tả lệnh đọc từ các bảng này.
- **Số ví dụ trong mô tả lệnh:** `plan3d.ts` dòng `base_z` ("e.g. 3300 for storey 2"), `solids3.ts` mô tả `build_stair` ("e.g. the
  storey height 3300"), `standards2d.ts` mô tả `insert_library_block` ("block CUA-DI-900").
- **Skill `skills/ve-3d-kien-truc/SKILL.md`:**
  - §1 bảng thông số tầng: cao tầng 3300, dày sàn "120 (nhà ở), 150 (khung BTCT nhịp lớn)", tường = 3300 − 120 = 3180, cửa đi 2200
    (cửa chính 2400), bậu 900 (WC 1500), cửa sổ 1500 (WC 600), tường nhận diện "dày 100–330 / `min_thickness` 80, `max_thickness`
    400";
  - đoạn lan can (1100, 50 × 50, trụ ≤ 1500, song 20 × 20 khe ≤ 100, kính 20), dầm, cầu thang (160, 280, 1000), mái (30°, bản mái
    120, đua 600), bảng tổng hợp ("Lan can … mặc định 1100") và các ví dụ (phòng 4 × 6 m, tường 220, cửa 900, tầng 3300, sàn 120).
- **Skill `skills/ve-kien-truc/SKILL.md`** (2D, nhóm bản vẽ 2D): tường 220 / 110, cột mặc định 220 × 220, cửa đi 900.
- **Lời dặn Claude** (`agent/src/agent/systemPrompt.ts`): không có số kích thước 3D viết cứng (chỉ đổi m → mm).

**Quan sát cho I3 (không sửa):** skill `ve-3d-kien-truc` gợi ý **sàn 120** cho nhà ở và `min_thickness` **80** / `max_thickness`
**400** khi gọi lệnh, trong khi số mặc định của lệnh là **150** và **50 / 600**. Không sai (skill bảo Claude truyền số), nhưng khi nối
bộ chuẩn nên thống nhất một nguồn.

## 5b. Quyết định tự chọn

- **Bốn test cũ của trợ lý đổi cách đọc file C#, không đổi phép so sánh** (cần người rà xem kỹ, vì tin giao việc dặn "không sửa
  test cũ để cho qua"):
  - `nangcapa.test.ts` (lan can), `nangcapd.test.ts` (dầm), `nangcape.test.ts` (thang, mái), `plan3d.test.ts` (tầng, cửa);
  - các test này so bảng số của trợ lý với **dòng khai báo** trong file C# (vd tìm đúng chữ `DefaultRiser = 160, …;`). Số dời sang
    `ArchNumbers` thì dòng đó thành `DefaultRiser = ArchNumbers.StairRiser, …;` nên test hỏng dù giá trị không đổi;
  - sửa: đọc file qua `test/archSource.ts` (`withArchNumbers`), thay mỗi `ArchNumbers.Tên` bằng số của nó rồi chạy **nguyên các
    phép so sánh cũ** (một dòng mỗi test, không bỏ, không nới phép so sánh nào). Số trong `ArchNumbers` đổi thì các test này vẫn bắt;
  - cách khác (giữ số viết thẳng ở chỗ cũ và cả ở `ArchNumbers`) làm số nằm hai nơi, trái mục tiêu gom một chỗ.
- Bề rộng cửa của thư viện block (2D, đợt F2) được gom vì đây là "cửa đi / cửa sổ: rộng" khách gặp và `build_3d_from_plan` nhận
  các block đó; các block khác của thư viện (thiết bị vệ sinh…) để lại.
- Ngưỡng cảnh báo cầu thang (2h + b, số bậc một vế) được gom vì khách thấy trong lời cảnh báo; chữ cảnh báo giữ nguyên.

## 6. Test

- `plugin/ClaudeCAD.Core.Tests/NangCapI2Tests.cs` (5):
  - **số trước = sau:** từng mã so với giá trị viết tay ở `f94e2e2`, đọc qua tên cũ các lệnh dùng;
  - danh mục đủ mã, đủ chữ, khoảng chứa mặc định;
  - tên cũ đọc `ArchNumbers` (không còn số viết thẳng);
  - lời cảnh báo cầu thang giữ nguyên chữ ("comfortable stairs: 600–650 mm", "more than 18 in a row");
  - bảng số của trợ lý khớp `ArchNumbers`.
- Test cũ: lõi giữ nguyên hết; trợ lý đổi cách đọc file ở 4 test (mục 5b), phép so sánh giữ nguyên.
- Thêm `agent/test/archSource.ts` (hàm đọc dùng chung, không phải test).

## 7. Kết quả chạy lại và CI

- Sau lần sửa cuối: lõi **1728 / 1728**, trợ lý **467 / 467** (`# fail 0`, như trước I2), build `net48` / `net8.0-windows` /
  `net10.0-windows` 0 lỗi.
- CI lượt 1: run **46809235307** trên `6b49622` (code I2): xanh, trợ lý `# pass 467 / # fail 0`, lõi `Failed: 0, Passed: 1728`,
  UI test WPF 41 / 41. Dùng 1 / 2 lượt. Commit sau đó chỉ thêm tài liệu.

## 8. Chưa kiểm được

- AutoCAD thật (chỉ dời chỗ khai báo; các lệnh đọc đúng số đã có test).

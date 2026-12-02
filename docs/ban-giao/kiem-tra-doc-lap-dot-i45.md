# Kiểm tra độc lập đợt I4 + I5 (02/12/2026)

*Thread: Kiểm tra độc lập I4 + I5 (`session_01D56HmJMzasyU3qsUWh7kei`), agent chưa viết hay rà phần này. Rà
`full/nang-cap-i-tong-the` @ `1ca83b1` (gộp I4-test + I5-test), soát thêm `51f239b`. Chỉ ghi lỗi, không sửa / commit / CI.
Luồng chính lưu báo cáo, chia việc sửa ở mục "Phân việc sửa".*

## 1. Đã chạy

- Lõi `dotnet test plugin/ClaudeCAD.Core.Tests`: 1866 / 1866 xanh. Trợ lý `npm ci && npm test`: 482 / 482, `# fail 0`.
- Build plugin `net48`, `net8.0-windows`, `net10.0-windows` (Release, EnableWindowsTargeting, xóa obj/bin giữa các lần): 0 lỗi.
- Test tạm `KtjTempTests.cs` (5 test, chạy xong đã xóa, không commit) chứng minh KTJ-01 → 05; nội dung dán dưới từng lỗi.

## 2. Lỗi (11: 1 nặng, 5 vừa, 5 nhẹ)

### KTJ-01 — NẶNG — I4 thẻ (ép số)

- File: `plugin/ClaudeCAD.Plugin/Core/ParamPlanI4.cs` (`Enforce`, dòng `if (!(v is double || v is int || v is long)) continue;`),
  `ParamPlan.Uncovered` (đường `UserGave` cho chữ).
- Tái hiện: khách bấm "Làm theo kế hoạch" với Chiều cao bậc 160. Claude gọi `batch_execute` với
  `{"tool":"build_stair","params":{"riser":"190"}}` (số viết dạng chữ). `Uncovered` cho qua, `Enforce` bỏ qua vì không phải
  double; `Params.Num("riser")` đọc chuỗi ra 190.
- Hậu quả: cầu thang dựng bậc 190 trong khi thẻ đã duyệt ghi 160; không có `plan_numbers_applied`. Trái điểm B.
- Test tạm:

```csharp
ParamPlan.OnUserMessage("A", false);
ParamPlan.NotePlan(ParamPlan.GateRows(new[] { ("build_stair", (IDictionary<string, object>)Call()) }, PlanLogic.PlanFull, false));
ParamPlan.OnUserMessage("A", true); // Làm theo kế hoạch
Assert.Empty(ParamPlan.Uncovered("build_stair", Call(("riser", "190"))));
var (run, forced) = ParamPlan.Enforce("build_stair", Call(("riser", "190")), false);
Assert.Empty(forced);
Assert.Equal(190, new Params("build_stair", run).Num("riser"));   // ĐẠT = lỗi có thật
```

- Gợi ý: số dạng chữ đọc được cũng ép về số trên thẻ; chữ không đọc được thì đặt lại giá trị trên thẻ hoặc từ chối lệnh.

### KTJ-02 — VỪA — I4 thẻ (cổng)

- File: `ParamPlanI4.cs` `UserGave` (gọi từ `Uncovered`, `GateRows`).
- `UserGave` chỉ xem con số có xuất hiện ở đâu đó trong tin khách, không xem số đó nói về cỡ nào:
  (a) khách viết "bậc cao 150 mm", Claude tự đặt rộng bậc 150 → coi như khách đưa, không có thẻ cho rộng bậc;
  (b) số nằm trong đường dẫn file khách kéo vào (I5 chèn `"D:\DuAn\QD-180.pdf"`): số 180 bị coi là "khách đưa 180 mm".
- Hậu quả: lệnh chạy số do Claude chọn mà không có thẻ dù ô ⚙ bật (trái D); nếu thẻ vẫn hiện vì số khác, dòng đó ghi nguồn
  "khách nói", không tô nổi (trái A).
- Test tạm (cả hai ĐẠT = lỗi có thật):

```csharp
ParamPlan.NoteText("vẽ cầu thang, bậc cao 150 mm");
Assert.DoesNotContain("arch.stair_tread", ParamPlan.Uncovered("build_stair", Call(("riser", 150.0), ("tread", 150.0))));
// ---
ParamPlan.NoteText("\"D:\\DuAn\\QD-180.pdf\" học số giúp tớ rồi vẽ cầu thang");
Assert.DoesNotContain("arch.stair_riser", ParamPlan.Uncovered("build_stair", Call(("riser", 180.0))));
```

- Gợi ý: bỏ phần đường dẫn trước khi so; số không kèm đơn vị và không có tên mục ở gần thì hiện thẻ.

### KTJ-03 — VỪA (gần nặng) — I4 thẻ (ép số)

- File: `ParamPlanI4.cs` `Enforce` (chỉ lấy `ParamsFor(item, tool).FirstOrDefault()`), `ArchNumbers.cs`
  (`arch.wall_height` = `wall_height` + `storey_height`), `FloorPlanLogic.Storeys`.
- Tái hiện: thẻ đã duyệt tường 3300, sàn 120. Claude gọi `build_3d_from_plan` với `storey_height: 4000`, không có
  `wall_height` → tường 4000 − 120 = 3880. `Uncovered`, `Enforce`, `Mismatch` đều không bắt.
- Hậu quả: nhà dựng tường 3880 mà khách đã duyệt 3300, Claude không được báo lệch. (Cùng điểm người rà I4 để lại.)
- Test tạm (ĐẠT = lỗi có thật):

```csharp
ParamPlan.NotePlan(ParamPlan.GateRows(new[] { ("build_3d_from_plan", (IDictionary<string, object>)Call()) }, PlanLogic.PlanFull, false));
ParamPlan.OnUserMessage("A", true);
var call = Call(("storey_height", 4000.0));
Assert.Empty(ParamPlan.Uncovered("build_3d_from_plan", call));
Assert.Empty(ParamPlan.Enforce("build_3d_from_plan", call, false).forced);
Assert.Empty(ParamPlan.Mismatch("build_3d_from_plan", call, false));
Assert.Equal(3880, FloorPlanLogic.Storeys(1, 4000, null, 120, 0, false)[0].WallHeight);
```

- Gợi ý: thẻ có `arch.wall_height` mà lệnh truyền `storey_height` không có `wall_height` thì đặt `wall_height` = số trên thẻ
  (hoặc từ chối). Rà mọi mục có nhiều tham số trong `ArchNumbers` / `NumberCatalog.Params`.

### KTJ-04 — VỪA — I4 thẻ (ép số)

- File: `ParamPlan.cs` `UsedCodes` (`build_roof` không có `type` → `arch.roof_flat_thickness` và
  `arch.roof_sloped_thickness` dùng chung `thickness`; `strict` bỏ cả hai), `Enforce`.
- Tái hiện: thẻ `build_roof` không ghi kiểu mái, đã duyệt (mái dốc 120 / mái bằng 150). Claude gọi
  `build_roof {thickness: 300}` không có `type` (lệnh tự lấy mái 4 dốc) → mái dày 300.
- Hậu quả: mái khác thẻ; thẻ còn hiện dòng "Chiều dày mái bằng" cho mái 4 dốc.
- Test tạm (ĐẠT = lỗi có thật):

```csharp
ParamPlan.NotePlan(ParamPlan.GateRows(new[] { ("build_roof", (IDictionary<string, object>)Call()) }, PlanLogic.PlanFull, false));
ParamPlan.OnUserMessage("A", true);
var call = Call(("thickness", 300.0)); // không có "type"
Assert.Empty(ParamPlan.Uncovered("build_roof", call));
Assert.Empty(ParamPlan.Enforce("build_roof", call, false).forced);
```

- Gợi ý: thiếu `type` thì lấy kiểu mặc định của lệnh (`hip`, `StairRoofTools.cs`). Rà các mục dùng chung tham số khác
  (`draw_mep`, `terrain`, `insert_library_block`).

### KTJ-05 — VỪA — I4 thẻ (hỏi thừa) + tài liệu

- File: `ParamPlan.cs` `UsedCodes`: không có nhánh `build_stair`, nên `arch.stair_gap` (khe giữa hai vế) luôn tính là được dùng.
- Tái hiện: khách gõ "Dựng thang cao 3300, bậc 150, rộng bậc 280, vế 1100, bản thang 120" (thang 1 vế, đủ số) → vẫn hiện thẻ
  hỏi số khe.
- Hậu quả: hỏi thừa; checklist `checklist-dot-i4.md` C5 và `checklist-tong-the.md` I4-C5 sẽ trượt khi thử tay.
- Test tạm (THẤT BẠI = lỗi có thật: `Actual: "arch.stair_gap"`):

```csharp
ParamPlan.NoteText("Dựng thang cao 3300, bậc 150, rộng bậc 280, vế 1100, bản thang 120");
var u = ParamPlan.Uncovered("build_stair", Call(("height", 3300.0), ("riser", 150.0), ("tread", 280.0), ("width", 1100.0), ("waist", 120.0)));
Assert.Equal("", string.Join(",", u));
```

- Gợi ý: nhánh `build_stair` trong `UsedCodes`: kiểu `straight` (mặc định) thì bỏ `arch.stair_gap`.

### KTJ-06 — VỪA — I4 thẻ (giao diện)

- File: `UI/ChatControl.cs` `AddUserCore` (gõ tin thì chỉ tắt nút), `ChatController.AnswerPlan` (chỉ lấy số đã sửa qua
  `TakePlanEdits` khi bấm nút), agent `param_plan_approved`.
- Tái hiện: khách sửa ô "Chiều cao bậc" thành 170 rồi gõ "ok" thay vì bấm nút (checklist C3 hướng dẫn gõ "ok") → duyệt số
  cũ, số 170 bị bỏ, không thông báo; ô vẫn sửa được nhưng không còn tác dụng.
- Hậu quả: khách tưởng đã sửa mà lệnh chạy số cũ, plugin còn ép số cũ.
- Gợi ý: gõ tin khi thẻ có ô đã sửa thì lấy luôn số đã sửa, hoặc không coi là duyệt và nhắc bấm nút; khóa ô khi thẻ đã được
  trả lời. Mức chắc chắn: đọc code (UI WPF không chạy được trên Linux).

### KTJ-07 — NHẸ — I4 thẻ

- File: `ChatController.ShowPlanCard`: `ParamPlan.NotePlan(rows)` ghi mọi dòng, thẻ chỉ hiện và cho sửa 40 dòng (`MaxRows`).
- Hậu quả: thẻ trên 40 dòng thì "Làm theo kế hoạch" duyệt và ép cả số khách không thấy (trái A).
- Gợi ý: chỉ ghi vào kế hoạch các dòng đã hiện, hoặc cho thẻ cuộn để hiện đủ.

### KTJ-08 — NHẸ — I5 đọc file

- File: `UI/ChatAttachments.cs` (`UserFiles` nhớ suốt phiên AutoCAD), `CompanyNumbersTools.MayRead` (cả thư mục
  `AttachmentFolder` dùng chung mọi đoạn chat coi như "đính kèm").
- Tái hiện: kéo `D:\Khac\QD.pdf` vào chat của bản vẽ A (kể cả kéo vào rồi xóa, không gửi), bấm Chat mới hoặc sang bản vẽ B,
  nhờ đọc file đó → đọc ngay, không có thẻ.
- Hậu quả: quyền đọc dính sang đoạn chat / bản vẽ khác; lệch `dot-i-cho-duyet.md` điểm 11 và checklist I5-A8.
- Gợi ý: nhớ file kéo vào theo từng đoạn chat (xóa trong `ForgetUserMessages`), chỉ ghi nhớ khi tin có đường dẫn đó được gửi.

### KTJ-09 — NHẸ (ghi nhận) — I5 đọc file

- Sau khi khách bấm Không trên thẻ "Cho phép đọc file …?", plugin không chặn đọc cùng file qua `trace_image` (trang PDF
  thành ảnh) hay `terrain` (Excel / CSV); chỉ có câu dặn Claude "không thử đường khác". `dot-i-cho-duyet.md` điểm 11 không
  nhắc, nên dễ hiểu là mọi đường đọc file đã có thẻ.
- Gợi ý: ghi rõ vào điểm 11, hoặc plugin nhớ file khách bấm Không trong đoạn chat và cho `trace_image` / `terrain` /
  `compare_drawings` từ chối đúng các file đó.

### KTJ-10 — NHẸ — tài liệu

- `docs/dot-i-cho-duyet.md` dòng 204 (`51f239b`) vẫn ghi "Không chặn cứng (mục 1 điểm 3)".
- Checklist C5 / I4-C5: sai kỳ vọng (KTJ-05). Checklist C3: nên ghi "chưa sửa ô nào" (KTJ-06).

### KTJ-11 — NHẸ — test

- `NangCapI4Tests`: 26 chỗ `Assert.Contains("<dòng code>")` trên `ToolDispatcher.cs` / `ChatControl.cs`. Đường cổng
  `GateParamPlan` (lọc lệnh ghi trong batch, gộp một thẻ, bỏ qua macro) chỉ kiểm bằng chuỗi code. Phần lõi tách được
  (`GateRows` nhiều lệnh, lệnh chỉ đọc trong batch, ô ⚙ tắt) nên có test hành vi.
- Không thấy test nào bị bỏ hay yếu đi so với `2d1a6c3`.

## 3. Đã kiểm, không thấy lỗi

- Thẻ của đoạn chat / bản vẽ khác, bấm thẻ cũ, câu gõ có sửa số không tính là duyệt, macro (không phủ, không ép, xóa
  `user_confirmed` khi phát lại), đổi bộ chuẩn giữa chừng, lỗi giữa chừng gỡ ghim (`using`).
- Lưu số: giới hạn cứng (chặn nút + `Save` từ chối), 20 bộ, số của gói máy không có bị bỏ qua, nguồn "khách sửa trên thẻ kế
  hoạch, ngày …", lưu vào bộ có sẵn giữ phần bản vẽ.
- Đọc file: `..`, thư mục anh em, `\\?\`, `\\?\UNC\`, UNC khác máy chủ, 8.3, junction / symlink (cả thư mục cha), `.lnk` /
  `.url`, OneDrive, bản vẽ chưa lưu, file đổi sau khi cho phép thì hỏi lại; mã thẻ chỉ tới plugin khi khách bấm Đồng ý, kể cả
  trong batch; dòng "Đọc file: <đường dẫn>" do plugin viết, đã lọc ký tự điều khiển / RTL.
- Sàn 120: `ArchNumbers.Defaults.SlabThickness`, `PLAN3D_LIMITS`, skill, bảng duyệt khớp. Mái bằng vẫn 150 (chốt từ F3).

## 4. Chưa kiểm được

AutoCAD thật, Windows thật (junction / OneDrive / ổ mạng, kéo thả), giao diện WPF thật (KTJ-06 suy từ code), Claude thật.

## 5. Thời gian / chi phí

Khoảng 1 giờ. Tốn nhất: đọc `ParamPlan*`, `ChatController`, `ChatControl`, chạy test lõi nhiều lần.

## Phân việc sửa (luồng chính, 02/12 ~20h50)

| Thread | Nhánh | Lỗi |
| --- | --- | --- |
| Test & sửa F1 `session_01D56HmFrL65iF9oJokvqXw5` (người viết I4) | `full/nang-cap-i-sua-ktj-b` | KTJ-01 (đã sửa `e64954c` trước khi có báo cáo), 02, 04, 05, 06, 07, 11 |
| Đợt F2 `session_01D56HmFcYrzsme7GoBm8tNC` (người rà I5) | `full/nang-cap-i-sua-ktj-c` | KTJ-08, 09 |
| Đợt F1 `session_01D56HmFAo4dZ7c8sbeNB9eh` (giữ nhánh tích hợp) | `full/nang-cap-i-tong-the` | KTJ-03 (gộp với việc `storey_height` đã giao), 10; gộp hai nhánh kia, CI |

Cách sửa luồng chính chọn hộ (chạy liền; ghi vào "Quyết định tự chọn"): KTJ-02 chọn cách an toàn nhất (số không kèm đơn vị
và không có tên mục ở gần thì hiện thẻ; bỏ phần đường dẫn trước khi so); KTJ-06 khách gõ tin khi thẻ có ô đã sửa thì không
coi là duyệt, nhắc bấm nút, khóa ô khi thẻ đã được trả lời; KTJ-07 chỉ duyệt / ép các dòng đã hiện; KTJ-09 plugin nhớ file
khách bấm Không trong đoạn chat và các lệnh đọc file khác từ chối đúng file đó, đồng thời ghi rõ vào điểm 11.

## Soát lại lượt 1 (02/12 ~21h00, trên `207841b`)

Lõi 1877 / 1877, trợ lý 482 (`# fail 0`), build 3 target 0 lỗi. Test tạm 8 bài (kỳ vọng = hành vi đúng): 5 đạt, 3 trượt.

| KTJ | Kết quả |
| --- | --- |
| 01 | Sửa đúng ("190", "190mm", "1,9 m", "19 cm" đều bị ép; batch ghi `plan_numbers_applied`) |
| 02 | Sửa đúng phần lọt (số của mục khác, số trong đường dẫn), nhưng gây hỏi thừa → KTJ-13 |
| 03 | Sửa đúng ca trong báo cáo, nhưng cộng với 02 gây lỗi nặng → KTJ-12 |
| 04 | Sửa đúng |
| 05 | Sửa đúng phần khe; còn KTJ-14 |
| 06 | Chưa đúng → KTJ-15 |
| 07, 10, 11 | Sửa đúng |
| 08 | Sửa đúng; còn KTJ-16 |
| 09 | Sửa đúng; còn KTJ-17 |

Lỗi mới do bản sửa:

- **KTJ-12 — NẶNG** (KTJ-02 + KTJ-03): khách gõ "dựng 3D 2 tầng, mỗi tầng cao 3,3 m", Claude gọi
  `build_3d_from_plan {storeys:2, storey_height:3300}` → cách bắt số mới không nhận 3300 là của khách (tên mục đòi chữ
  "tường") → thẻ ghi "Chiều cao tường một tầng = 3300 (Claude tự chọn)" → duyệt → `CardWallHeight` = 3300 → `Storeys` từ
  chối "wall 3300 + slab 120 > storey 3300"; Claude truyền `wall_height` khác thì `Enforce` ép lại 3300 → nhà không dựng được.
- **KTJ-13 — VỪA**: `NamedBefore` đòi mọi từ của tên mục trước số → "tường cao 3300", "sàn 150", "thang rộng 1200", câu
  checklist C5 không tính là khách đưa → hỏi thừa, nguồn ghi "Claude tự chọn"; `StripPaths` xóa cả "1/100".
- **KTJ-14 — NHẸ**: `UsedCodes` nhánh `build_stair` không qua `StairLogic.NormalizeType` → "chữ U", "U shape", "dogleg"
  trong batch bị bỏ khe.
- **KTJ-15 — VỪA** (KTJ-06 chưa đúng): sửa ô rồi gõ "ok" → plugin nhắc bấm "Làm theo kế hoạch" nhưng `AddUserCore` đã tắt
  nút đó; ô vẫn sửa được vô tác dụng; trợ lý coi "ok" là đồng ý → Claude chạy lại → thẻ mới số cũ. (Suy từ code.)
- **KTJ-16 — NHẸ**: `ChatAttachments.CommitStaged` xóa danh sách chờ cả khi plugin tự gửi tin (bấm nút thẻ) → hỏi thừa.
- **KTJ-17 — NHẸ (nghi vấn)**: lệnh cấm đọc chỉ ghi khi bấm nút Không; khách gõ "không" thì không ghi. Tên 8.3 không khớp
  khóa (hiếm).

`plan_numbers_applied` nối hai nguồn (KTJ-01 + KTJ-03) đúng, không mất dòng.

### Phân việc sửa lượt 2 (luồng chính, 02/12 ~21h02)

| Thread | Nhánh | Lỗi | Cách chọn |
| --- | --- | --- | --- |
| Đợt F1 | `full/nang-cap-i-tong-the` | KTJ-12, 13 | Chiều cao tầng có dòng / mã riêng trên thẻ, tường = tầng − sàn, không để số trên thẻ tự mâu thuẫn làm lệnh kẹt; bắt số theo từ khóa phân biệt của mục, khớp một tên gọi là đủ; `StripPaths` chỉ bỏ đường dẫn thật; không chắc thì nguồn "Claude truyền vào lệnh (khách có thể đã nói)" |
| Test & sửa F1 | `full/nang-cap-i-sua-ktj-b` | KTJ-14, 15 | `NormalizeType`; gõ câu đồng ý khi thẻ có ô đã sửa thì lấy luôn số đã sửa, gõ câu khác thì giữ nút + ô mở và nhắc |
| Đợt F2 | `full/nang-cap-i-sua-ktj-c` | KTJ-16, 17 | `CommitStaged` chỉ cho tin khách gõ; gõ "không" cho thẻ đọc file cũng ghi lệnh cấm; tên 8.3 bỏ qua |

## Soát lại lượt 2 (02/12 ~21h17, trên `307b5ac`)

Lõi 1885 / 1885, trợ lý 482 (`# fail 0`), build 3 target 0 lỗi. Test tạm lượt 2 (9 bài): KTJ-01, 02, 03, 04, 12, 13 (câu
C5), 14 đạt hết theo hành vi đúng.

| KTJ | Kết quả |
| --- | --- |
| 12 | Sửa đúng ("mỗi tầng cao 3,3 m" tính là khách đưa; tường = tầng − sàn; mâu thuẫn thì báo hiện lại thẻ) |
| 13 | Sửa đúng phần đã báo; còn sót / bắt nhầm → KTJ-20 |
| 14, 16 | Sửa đúng |
| 15 | Sửa đúng (đọc code) |
| 17 | Sửa phần đã báo nhưng bắt quá rộng → KTJ-18 |
| 01 → 11 | Không bị bản sửa lượt 2 làm hỏng (KTJ-03 nay: thẻ cũ không có chiều cao tầng thì cổng hỏi lại) |

Lỗi mới (đều vừa, không có lỗi nặng mới):

- **KTJ-18** (I5, bản sửa KTJ-17): `DocumentAccess.IsTypedRefusal` chỉ cần một từ ("k", "t", "dung", "thôi", "no", "not",
  "don"…) trong câu ≤ 12 từ → câu đồng ý như "ok đọc đi, t cần số", "không sao, đọc đi", "no problem, read it" bị coi là từ
  chối; file bị cấm đọc tới hết đoạn chat, ghi chú nói ngược ý khách.
- **KTJ-19** (I4 / bộ chuẩn, mục mới `arch.storey_height`): học / lưu được vào bộ chuẩn nhưng lệnh không đọc → dựng 2 tầng
  vẫn cách 3420 dù bộ chuẩn ghi 3600; ô "Dùng số này cho các lần sau" trên dòng này vô tác dụng. Tài liệu còn ghi "41 số
  kiến trúc" (nay 42).
- **KTJ-20** (I4 thẻ, bản sửa KTJ-13): `NamedBefore` lấy từng cụm của gợi ý tìm tài liệu làm tên → bắt nhầm mục bên cạnh
  ("cửa sổ cao 1500" tính cả bề rộng cửa sổ; "khe giữa hai vế 100" tính cho bề rộng vế…) và sót cách nói phổ biến ("cửa
  rộng 900", "mái dày 120", "dầm 220x400") cùng mọi câu tiếng Anh.

### Phân việc sửa lượt 3 (luồng chính, 02/12 ~21h20)

| Thread | Nhánh | Lỗi | Cách chọn |
| --- | --- | --- | --- |
| Test & sửa F1 | `full/nang-cap-i-sua-ktj-b` | KTJ-20 | Không dùng gợi ý tìm tài liệu để bắt số; tên chính + tên ngắn có từ loại trừ; thêm tên cửa / khe / mái / dầm / chiều cao tầng và tên tiếng Anh (nhận cả hai ngôn ngữ); mơ hồ thì không tính là khách đưa |
| Đợt F2 | `full/nang-cap-i-sua-ktj-c` | KTJ-18 | Dùng kết quả từ chối của trợ lý báo về plugin; nếu làm ở plugin thì câu phải LÀ câu từ chối; mơ hồ thì không cấm |
| Đợt F1 | `full/nang-cap-i-tong-the` | KTJ-19 + tài liệu; gộp, CI | Lệnh đọc `arch.storey_height` của bộ chuẩn (tường = tầng − sàn); bộ cũ lưu "chiều cao tầng" vào `arch.wall_height` giữ cách hiểu cũ |

## Soát lại lượt 3 (02/12 ~21h33, trên `fd87955`)

Lõi 1916 / 1916, trợ lý 482 (`# fail 0`), build 3 target 0 lỗi. Test tạm lượt 3 (KTJ-01, 02, 05, 12, 13, 14, 19) đạt hết;
bảng 50 câu bắt số khách đưa, 7 tình huống chiều cao tầng / tường, 23 câu gõ đồng ý / từ chối.

- KTJ-18, 19, 20: **sửa đúng**. KTJ-01 → 17 không bị hỏng. Không còn lỗi nặng.
- Vài câu từ chối không được nhận ("không cần", "không cho đọc"): an toàn, thẻ vẫn là câu hỏi.

Lỗi mới:

- **KTJ-21 — VỪA** (`FloorPlan.cs` `HeightsFor`): lệnh có `wall_height` mà không có `storey_height` vẫn lấy chiều cao tầng
  của bộ chuẩn → bộ có tầng 3600, Claude gọi `{storeys:2, wall_height:3000}` → tường hở 480 mm dưới sàn tầng trên. Bộ có cả
  tầng 3600 và tường 3300 → hở 180 mm.
- **KTJ-22 — NHẸ**: sau khi bỏ `Hint`, nhóm thép / ống / hạ tầng hầu như luôn hiện thẻ dù khách đã nói đủ số ("lớp bảo vệ
  dầm 25", "neo 40d", "thép sàn a150", "ống cấp nhánh D25", "tỉ lệ 1:500"…). An toàn nhưng hỏi thừa.

### Phân việc sửa lượt 4 (luồng chính, 02/12 ~21h36)

| Thread | Lỗi | Cách chọn |
| --- | --- | --- |
| Đợt F1 (nhánh tích hợp) | KTJ-21; gộp, CI lượt cuối | Lệnh có `wall_height` không có `storey_height` thì tầng = tường + sàn như cũ, không lấy tầng của bộ chuẩn; cả hai từ bộ chuẩn mà lệch thì ưu tiên chiều cao tầng, tường = tầng − sàn, ghi rõ trong kết quả |
| Test & sửa F1 (`ktj-b`) | KTJ-22 | Thêm tên ngắn (Việt + Anh) có từ loại trừ cho các cách nói hay gặp của thép / ống / hạ tầng; mơ hồ thì không tính |

## Soát lại lượt 4 (02/12 ~21h47, trên `a6b2e1c`)

Lõi 1944 / 1944, trợ lý 482 (`# fail 0`), build 3 target 0 lỗi. Bảng 28 câu kiến trúc + 19 câu thép / ống / hạ tầng, 9
tình huống chiều cao tầng / tường, 23 câu gõ đồng ý / từ chối, 20 câu thử đọc cỡ dính chữ.

- KTJ-21: **sửa đúng** (cả hai ca hở nay 0 mm). KTJ-22: **sửa đúng** (19 / 19 câu). KTJ-01 → 20 không hỏng.
- Kết luận của thread kiểm tra: **đạt, có thể build**; còn 2 lỗi nhẹ:
  - **KTJ-23 — NHẸ**: đọc cỡ dính chữ bắt cả số không phải cỡ ("bản vẽ KT-D25", "mã D25-01", "a150 sai, dùng a200",
    "a 150", "móng sâu 1500"). Lệnh vẫn chạy số khách viết, chỉ không hỏi lại.
  - **KTJ-24 — NHẸ (nghi vấn)**: bộ chuẩn có chiều cao tầng, khách sửa dòng "Chiều cao tường" trên thẻ Claude tự lập rồi duyệt,
    lệnh không có `wall_height` → tường theo tầng − sàn, số khách sửa bị bỏ; ghi chú gọi nhầm là "bộ chuẩn".

Luồng chính cho sửa nốt hai lỗi trước khi build (KTJ-24 đụng yêu cầu "lệnh chạy đúng số khách sửa trên thẻ"): KTJ-24 thread
đợt F1 (thẻ đã duyệt có chiều cao tường thì coi như lệnh có `wall_height`), KTJ-23 thread Test & sửa F1 (chỉ đọc "D…" / "a…"
ngay sau tên mục, bỏ số bị phủ định, thêm "sâu" vào từ loại trừ của móng); rồi CI lượt 5 và soát lại lượt 5 ngắn.

## Soát lại lượt 5 — cuối (02/12 ~22h00, trên `e27ceab`)

Lõi 1955 / 1955, trợ lý 482 (`# fail 0`), build 3 target 0 lỗi. KTJ-23, 24 **sửa đúng**; các bảng câu (28 kiến trúc, 19 thép /
ống / hạ tầng, 23 đồng ý / từ chối), 9 tình huống tầng / tường và test hành vi 01 / 02 / 05 / 12 / 13 / 14 / 19 / 21 giữ
nguyên kết quả đạt.

Ghi nhận nhẹ để lại (không đánh số, chỉ làm hỏi thừa, an toàn):

- "bỏ" / "cũ" ngay sau số làm số đó không được tính ("tường cao 3300 bỏ trống phần mái" → thẻ vẫn hỏi).
- Số ở vế sau dấu phẩy không có tên mục không được tính ("a150 sai, dùng a200" → 200 cũng hỏi).
- Nghi vấn rất nhỏ (đọc code): `HeightsFor` dùng chiều cao trên thẻ đã duyệt cả lúc phát lại macro, trong khi phủ / ép số bỏ
  qua khi phát lại; chỉ xảy ra khi phát lại macro dựng nhà không ghi `storey_height` / `wall_height` ngay sau lượt duyệt thẻ.

## Tổng kết

- 24 lỗi KTJ: 2 nặng (KTJ-01, 12), 13 vừa, 9 nhẹ. **24 / 24 sửa đúng** qua 5 lượt soát (KTJ-17 sửa lần đầu sinh KTJ-18).
- Lỗi do chính bản sửa sinh ra (đều đã sửa): KTJ-12, 13, 15, 18, 21, 22, 23.
- Chưa kiểm được: AutoCAD / Windows / WPF / Claude thật (gõ "ok" khi đã sửa ô, thẻ "Cho phép đọc file", kéo thả file,
  junction / OneDrive, ổ mạng): các mục trong checklist I4 / I5.
- Kết luận của thread kiểm tra: **đạt, có thể build** trên `e27ceab`. Thời gian cả chuỗi khoảng 3 giờ (20h34 → 22h00).

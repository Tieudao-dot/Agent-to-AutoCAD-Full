# Bàn giao: Test & sửa đợt I4 — thẻ kế hoạch thông số sửa được, ép số, lưu cho lần sau, plugin tự dựng thẻ, sàn 120 (02/12/2026)

- **Người rà:** thread đợt F2 (`session_01D56HmFcYrzsme7GoBm8tNC`).
- **Nhánh:** `full/nang-cap-i4-test`, tách từ `full/nang-cap-i4` @ `c52a780` (code `ba8591e`, CI 46887257846 xanh).
- **Người viết:** thread Test & sửa F1. Bàn giao người viết: `docs/ban-giao/nang-cap-i4.md`. Thử tay: `docs/checklist-dot-i4.md`.

## Đang dở (cập nhật mỗi lần push)

- Đã soát: 11 điểm bước 0 và các điểm (a)–(d) luồng chính dặn (mục 2).
- Đã sửa, có test: I4T-01, I4T-03 (mục 1). Lõi 1846/1846.
- Build 3 target: 0 lỗi. Trợ lý 479 `# fail 0`.
- CI lượt 1: run 46890148394 trên `b99eae5` **xanh**. Xong. Sau `b99eae5` chỉ đổi tài liệu.

**Kết luận:** người viết làm đủ 11 điểm. Cơ chế dừng lệnh (D) đúng: lệnh bị dừng trước khi mở transaction, nên không vẽ dở. Số trên
thẻ thắng số Claude truyền, cả khi gọi qua `batch_execute`. Phát lại macro giữ số lúc ghi. Lượt rà sửa 1 lỗi làm thủng cổng dừng
lệnh và 1 lỗi nhẹ khi lưu.

## 1. Lỗi đã sửa

| # | Mức | Lỗi | Sửa | Test (`NangCapI4TestTests`) |
| --- | --- | --- | --- | --- |
| I4T-01 | vừa | **Cổng dừng lệnh (D) bị thủng khi khách gõ một số nhỏ bất kỳ.** Số Claude truyền được tính là "khách đưa" khi số đó xuất hiện trong tin của khách, kể cả dạng chia 1000 (m) và chia 10 (cm), mà không xem đơn vị. Khách gõ "nhà 3 tầng" thì chiều cao tường 3000 mm tính là khách đưa (3 m). Gõ "trục 12" thì sàn 120 mm tính là khách đưa (12 cm). Lệnh chạy luôn, không có thẻ. Cũng là lỗi I3T-01 (số trần), xuất hiện lại ở chỗ mới. | Số phải được viết kèm đúng đơn vị của dạng đó: "3,3 m" / "3.5 mét" cho 3300 / 3500 mm, "12 cm" cho 120 mm. Số không có đơn vị chỉ tính theo đơn vị của mục và từ 10 trở lên. Chữ thường theo sau số ("170 nhé", "3 tầng") không coi là đơn vị. `CompanyNumbers.UnitsAfterNumber` đọc đơn vị sau **mọi** chỗ có số đó. | `I4T01_…` |
| I4T-03 | nhẹ | **Gõ lại đúng số cũ trên thẻ ("120" thay "120 mm") rồi tích "dùng cho các lần sau"** thì vẫn lưu một số y hệt vào bộ, và báo "Đã lưu 1 số". | Số bằng số bộ đang dùng thì không lưu lại. | `I4T03_…` |

## 2. Soát trên code thật

| Điểm | Kết quả |
| --- | --- |
| 1. Ép số (B) | `ParamPlan.Enforce`: tham số số Claude truyền khác số thẻ thì được thay, kết quả có `plan_numbers_applied`. Tham số Claude bỏ trống thì đọc số thẻ qua lớp phủ (`Overlay` + `PinWith`). Hết lượt thì gỡ: `using` của Pin, và `Approved` chỉ giữ một lượt (`OnUserMessage`). Lệnh lỗi vẫn ra khỏi `using`. |
| 2. Nhiều lệnh / batch / macro | `batch_execute`: một thẻ cho cả lô (`GateRows` gộp theo mã), mỗi lệnh con đều ép số. Phát lại macro: không dừng, không ép, dùng `_numbers` lúc ghi. |
| 3. Dừng lệnh (D) | `GateParamPlan` chạy trước `ExecuteOnMain`, chưa mở transaction. Bỏ qua khi ô ⚙ tắt, khi phát lại macro, khi lệnh chỉ đọc (`WritesFor`), khi lệnh không có số trong danh mục, khi khách đã đưa đủ số. |
| 4. "Khách đưa đủ số" | Có soát bằng tin khách của đoạn chat này, nhưng bắt nhầm số nhỏ: lỗi I4T-01, đã sửa. |
| 5. Ô ⚙ tắt | Không dừng lệnh, không dựng thẻ. Thẻ xác nhận xóa / sửa nhiều đối tượng không đổi. |
| 6. Lưu (C) | Đi qua `CompanyNumbers.Save`: giới hạn cứng, tối đa 20 bộ (lỗi thì báo "Không lưu được số cho lần sau", số vẫn dùng cho lần này), lọc theo gói / chế độ (`Visible`). Chưa chọn bộ thì tạo "Số riêng dd-MM-yyyy" và chọn luôn; lưu lần hai trong ngày thì gộp vào bộ đó. Nguồn ghi "khách sửa trên thẻ kế hoạch, ngày …". Ô tích mặc định tắt, chỉ hiện khi số đã sửa. Gõ lại số cũ: lỗi I4T-03, đã sửa. |
| 7. Ô nhập | `CheckValue`: số âm, chữ, quá giới hạn cứng thì khóa nút "Làm theo kế hoạch". Ngoài khoảng hợp lý thì tô đỏ nhưng vẫn cho. Đơn vị gõ kèm và dấu phẩy đọc qua `Normalize`. |
| 8. Thẻ cũ / thẻ chat khác | Thẻ của chat khác: nút báo "Thẻ này thuộc bản vẽ khác". Bỏ thì quên bảng. So `plan_mismatch` chỉ khi kế hoạch đã duyệt. |
| 9. Đổi ngôn ngữ | Chữ thẻ mới có trong `LangEn`. Nhãn "số đề xuất" có hai thứ tiếng. |
| 10. Sàn 120 (E) | `ArchNumbers.Defaults.SlabThickness`, `plan3d.ts` (mô tả lệnh) và skill `ve-3d-kien-truc` (120 nhà ở) khớp nhau. Mái bằng giữ 150 (chốt 13/11). `SelfTest` truyền 150 tường minh, không đổi. Không ghi đè skill khách đã sửa: chỉ đổi số mặc định trong plugin. |
| 11. Token | Theo người viết: prompt hệ thống thêm một câu. Lượt rà không thêm chữ vào prompt. |

**Các điểm luồng chính dặn soi thêm:**

- (a) Claude gọi lại với số khác: số thẻ thắng. Khách bấm "Bỏ" trên thẻ plugin tự dựng: plugin gửi tin "Bỏ thẻ thông số: đừng vẽ
  lệnh đó." và quên bảng. Lần gọi sau vẫn bị dừng và có thẻ mới. Việc Claude vẽ bằng lệnh cơ bản (polyline, extrude) để lách thì chỉ
  chặn được bằng lời dặn, plugin không chặn được.
- (b) Ba test trợ lý cũ thay bằng hai test mới. Hành vi lọc `plan_mismatch` chuyển từ trợ lý sang plugin (`Mismatch` chỉ so khi đã
  duyệt). Câu nhắc bỏ vì cổng dừng lệnh thay thế. Không mất hành vi nào chưa có test. Riêng chỗ cổng bị thủng thì đã sửa ở I4T-01.
- (c), (d): xem điểm 6 và điểm 10.

**Đã soát, không sửa:**

- `arch.wall_height` của `build_3d_from_plan` gắn với hai tham số: `wall_height` và `storey_height`. Claude truyền `storey_height`
  (chiều cao tầng, sàn tới sàn) thì `Enforce` không thay, vì hai tham số khác nghĩa: thay `storey_height` bằng chiều cao tường sẽ
  sai. Khi đó kết quả vẫn báo lệch qua `plan_mismatch`. Ghi lại để đợt sau cân nhắc tách mã riêng cho chiều cao tầng.

## 3. Quyết định tự chọn

- I4T-01: số không đơn vị chỉ tính từ 10 trở lên. Đây là ngưỡng kỹ thuật bên trong: khách không thấy, chỉ quyết định có hiện thẻ
  hay không, và sai thì nghiêng về phía hỏi thêm.

Không có con số mới chờ chủ dự án duyệt. Sàn 120 vẫn chờ duyệt như người viết ghi.

## 4. Test

- Lõi: 1846/1846 (thêm 2 test). Trợ lý: 479, `# fail 0`. Build net48 / net8.0-windows / net10.0-windows: 0 lỗi. CI: run 46890148394 trên `b99eae5` **xanh**: trợ lý 479 `# fail 0`, lõi 1846 `Failed: 0`. Commit sau chỉ là tài liệu.

## 5. Chưa kiểm

- Chạy trên AutoCAD thật: thẻ sửa số, ô tích, thẻ plugin tự dựng, nút trên thẻ của bản vẽ khác.
- Hành vi Claude thật sau khi lệnh bị dừng: có dừng lượt và gọi lại đúng lệnh không.

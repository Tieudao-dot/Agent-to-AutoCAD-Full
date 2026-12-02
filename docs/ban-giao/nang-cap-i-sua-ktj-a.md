# Bàn giao: Sửa KTJ phần A (sau kiểm tra độc lập I4 + I5) và gộp (02/12/2026)

*Thread đợt F1 (`session_01D56HmFAo4dZ7c8sbeNB9eh`), giữ nhánh tích hợp `full/nang-cap-i-tong-the`. Báo cáo kiểm tra độc lập:
`docs/ban-giao/kiem-tra-doc-lap-dot-i45.md` (nhánh luồng chính).*

## Đang dở

- Xong KTJ-03, KTJ-10; đã gộp KTJ-01 (`e64954c`). Chờ thread Test & sửa F1 (`full/nang-cap-i-sua-ktj-b`: KTJ-02, 04–07, 11) và
  thread đợt F2 (`full/nang-cap-i-sua-ktj-c`: KTJ-08, 09) báo commit → gộp → CI (≤ 2 lượt) → báo luồng chính.

## 1. Phần A

| Mã | Mức | Cách sửa | Test |
| --- | --- | --- | --- |
| KTJ-03 | vừa | `build_3d_from_plan` có `storey_height` mà không có `wall_height`: lệnh dựng tường = tầng − sàn, bỏ qua chiều cao tường trên thẻ đã duyệt. Sửa ngoài `Enforce` (thread kia đang sửa): `ParamPlan.CardWallHeight` lấy `arch.wall_height` của thẻ đã duyệt làm `wall_height`; `storey_height` vẫn là sàn tới sàn; tường + sàn cao hơn tầng thì lệnh từ chối. Kết quả ghi `wall_height_from_plan_card` và một dòng trong `plan_numbers_applied` (dispatcher nối với các dòng `Enforce`, không ghi đè). Rà mọi mục: chỉ `arch.wall_height` đi qua hai tham số của một lệnh (có test giữ) | `NangCapIGopI4I5Tests` (5 test, gồm đúng ca của báo cáo: tầng 4000 → tường 3300, không phải 3880); `NangCapAKt2Tests.KT2_21` đổi theo dòng code mới |
| KTJ-10 | nhẹ | `dot-i-cho-duyet.md`: dòng "Không chặn cứng" ghi đã thay ở I4; điểm 11 thêm câu KTJ-09 (file bị bấm Không thì các lệnh đọc file khác cũng từ chối). Checklist I4 C3 ghi "chưa sửa ô nào", thêm C3b (sửa ô rồi gõ "ok": không tính duyệt, KTJ-06); C5 ghi rõ thang 1 vế (KTJ-05). Cả `checklist-dot-i4.md` và khối I-4 của `checklist-tong-the.md` | `TongTheDotITests` (bảng chờ duyệt khớp code) |

Trong `batch_execute`, dòng `plan_numbers_applied` của chính lệnh `build_3d_from_plan` có thể không lên kết quả gộp của batch;
tường vẫn theo thẻ.

## 2. Gộp

| Nhánh | Commit | Lỗi | Commit gộp | Ghi chú |
| --- | --- | --- | --- | --- |
| `full/nang-cap-i-sua-ktj-b` (lần 1) | `e64954c` | KTJ-01 | `0755c3b` | Không xung đột. Lõi 1870, trợ lý 482 |

## 3. Con số chờ chủ dự án duyệt

Không có số mới.

## 4. CI

- Lượt 1 của lượt gộp I4 + I5: run 46894223094 trên `51f239b`.
- Lượt 2: run 46895458284 trên `0755c3b`.
- Sau khi gộp hai nhánh KTJ: *(ghi khi có)*

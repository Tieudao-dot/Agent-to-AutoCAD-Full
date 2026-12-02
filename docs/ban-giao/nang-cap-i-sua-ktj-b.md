# Bàn giao: Sửa KTJ phần của thread Test & sửa F1 (thẻ kế hoạch thông số, ép số)

*Thread Test & sửa đợt F1 (`session_01D56HmFrL65iF9oJokvqXw5`). Nhánh `full/nang-cap-i-sua-ktj-b`, tách từ `full/nang-cap-i-tong-the`
@ `1ca83b1`. Không đụng `build_3d_from_plan` / `storey_height` hay tài liệu thread đợt F1 đang sửa.*

## Đang dở

- KTJ-01 đã sửa, có test. Lõi 1867 / 1867, trợ lý 482, build 3 target 0 lỗi.
- Chờ báo cáo đầy đủ của kiểm tra độc lập (có thể thêm lỗi). Không chạy CI riêng: thread đợt F1 gộp và chạy CI.

## Lỗi đã sửa

| Mã | Lỗi | Cách sửa | Test |
| --- | --- | --- | --- |
| KTJ-01 (nặng) | Sau "Làm theo kế hoạch" (vd bậc 170), Claude gửi `"riser": "190"` (chuỗi) trong `batch_execute`: cổng cho qua, `Enforce` chỉ ép kiểu double / int / long, `Params.Num` đọc 190 → thang 190, khác thẻ | `ParamPlan.Enforce` ép **theo tên tham số** của số có trên thẻ đã duyệt, mọi kiểu giá trị (`WithCardNumber`). Số thì đặt số của thẻ. Chuỗi số ("190", "190mm", "1,9 m", "19 cm") hoặc chữ không đọc được thì đặt số của thẻ. Danh sách ([B, L] của móng) thì mọi phần tử theo thẻ. Kiểu "Ø6a190" giữ thanh, đổi bước theo thẻ ("Ø6a150"). Giá trị đã bằng số thẻ (viết kiểu khác) thì không đổi | `KTJ01_the_card_number_wins_whatever_the_type_Claude_writes_it_in` |

**Soát các đường vào lệnh:**

| Đường | Kết quả |
| --- | --- |
| Gọi thẳng (`HandleAsync`) | `Enforce` trước khi chạy, kết quả có `plan_numbers_applied` |
| Lệnh con của `batch_execute` | `Enforce` từng lệnh con; kết quả batch có `plan_numbers_applied` (`BatchCollector.Forced`) |
| `batch_files` | Chỉ chạy các việc soát / chuẩn / block / PDF / bảng trên file khác, không có số trong danh mục; không đi qua lệnh vẽ có số |
| Phát lại macro | Dùng số lúc ghi (`_numbers`), thẻ không ép (đã chốt ở I4, người rà điểm 2) |
| Các lệnh gọi handler bên trong (`insert_library_block` dựng lại tham số, `trace_image` tự gọi) | Cùng lệnh, đã qua `Enforce` ở đầu |

Test hành vi chạy ở lõi (`Enforce`, `BatchCollector`, `Params.Num` sau khi ép). Đường dispatcher (gọi thẳng / batch) kiểm bằng dòng
code, vì dispatcher cần AutoCAD.

## Con số chờ chủ dự án duyệt

Không có số mới.

## Đã kiểm

- Lõi **1867 / 1867** (thêm 1 test KTJ-01 nhiều trường hợp; sửa 2 dòng kiểm code cũ theo dòng batch mới).
- Trợ lý **482 / 482**, `# fail 0`. Build `net48`, `net8.0-windows`, `net10.0-windows`: 0 lỗi.

## Chưa kiểm

- AutoCAD thật, Claude thật.

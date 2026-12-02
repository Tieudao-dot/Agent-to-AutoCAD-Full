# Thử tay đợt I4: thẻ kế hoạch thông số sửa được, lưu cho lần sau, plugin tự hiện thẻ

*Nhánh `full/nang-cap-i4`. Chi tiết: `docs/ban-giao/nang-cap-i4.md`. Máy gói Full, bản vẽ mới đơn vị mm, ⚙ "Luôn hỏi kế hoạch thông
số" bật, ⚙ Bộ chuẩn công ty: mặc định plugin. Khoảng 25 phút. "Đạt" là thấy đúng như cột phải; khác thì chụp màn hình và ghi số thứ tự.*

## A. Số đề xuất nổi rõ, sửa trên thẻ (~10 phút)

| # | Làm gì | Thấy gì là đạt |
| --- | --- | --- |
| A1 | "Dựng cầu thang 1 vế cao 3,3 m ở đây" | Thẻ kế hoạch có bảng Thông số. Các số mặc định in đậm, viền màu, cột Nguồn có dòng **"số đề xuất, cậu sửa được"**. Có 3 nút Làm theo kế hoạch / Sửa / Bỏ |
| A2 | Bấm vào ô "Chiều cao bậc", gõ `170` | Ô nhận số; hiện ô tích **"Dùng số này cho các lần sau"** (chưa tích) |
| A3 | Gõ `200` | Viền đỏ, dòng "ngoài khoảng hợp lý 150 mm – 180 mm"; nút Làm theo kế hoạch vẫn bấm được |
| A4 | Gõ `300` (hoặc chữ "cao") | Viền đỏ, "ngoài giới hạn của lệnh" (hoặc "không đọc được số"); nút **Làm theo kế hoạch tắt** |
| A5 | Gõ lại `170`, bấm **Làm theo kế hoạch** | Tin gửi Claude có "Cậu đã sửa trên thẻ: Chiều cao bậc = 170". Thang dựng xong có bậc ~165 mm (20 bậc), kết quả ghi nguồn "khách sửa trên thẻ kế hoạch" |
| A6 | Tắt ô ⚙ "Luôn hỏi kế hoạch thông số", dựng thêm một thang | Không có thẻ; câu trả lời kể các số mặc định đã dùng, nói rõ là **số đề xuất, cậu đổi được** |
| A7 | Bật lại ô ⚙ | — |

## B. Lưu cho lần sau (~6 phút)

| # | Làm gì | Thấy gì là đạt |
| --- | --- | --- |
| B1 | Dựng thang mới; sửa "Rộng bậc" thành `300`, **tích** "Dùng số này cho các lần sau", bấm Làm theo kế hoạch | Ghi chú "Đã lưu 1 số vào bộ chuẩn "Số riêng <ngày hôm nay>": lần sau dùng số này". ⚙ Bộ chuẩn công ty chuyển sang bộ đó |
| B2 | Dựng thang khác | Thẻ đề xuất **rộng bậc 300**, nguồn "khách sửa trên thẻ kế hoạch, ngày …, lưu ở bộ "Số riêng …"" |
| B3 | Sửa một số mà **không** tích, Làm theo kế hoạch, rồi dựng thang tiếp | Lần sau vẫn là số cũ (số không tích chỉ dùng một lần) |
| B4 | ⚙ chọn lại mặc định plugin | Thẻ lại đề xuất 280 |

## C. Plugin tự hiện thẻ khi Claude quên (~6 phút)

| # | Làm gì | Thấy gì là đạt |
| --- | --- | --- |
| C1 | Bảo Claude "dựng mái 2 dốc ngay, khỏi kế hoạch" | Nếu Claude gọi lệnh không thẻ: **plugin tự hiện thẻ** "Kế hoạch: số cho lệnh …", bản vẽ chưa đổi |
| C2 | Trên thẻ đó bấm Làm theo kế hoạch | Claude chạy lại lệnh, mái dựng đúng số trên thẻ |
| C3 | Làm lại C1, **chưa sửa ô nào**, lần này gõ "ok" thay vì bấm nút | Như C2 |
| C3b | *(KTJ-06, KTJ-15)* Làm lại C1, sửa một ô trên thẻ rồi gõ "ok" (không bấm nút) | Thẻ đóng, ghi "làm theo kế hoạch (cậu gõ đồng ý)"; ghi chú "Dùng số cậu đã sửa trên thẻ: …"; lệnh vẽ đúng **số đã sửa** |
| C3c | *(KTJ-15)* Sửa một ô rồi gõ câu khác (vd "khoan đã") | Nút của thẻ vẫn bấm được, ô vẫn sửa được; cuối lượt có nhắc "Cậu đã sửa số trên thẻ: bấm Làm theo kế hoạch…" |
| C3d | *(KTJ-15)* Sửa một ô thành số vượt giới hạn (ô đỏ) rồi gõ "ok" | Không dùng số đó: nhắc "Có số trên thẻ không dùng được: sửa ô tô đỏ rồi bấm Làm theo kế hoạch." |
| C4 | Làm lại C1, bấm **Bỏ** | Claude được báo khách bỏ; không vẽ mái |
| C5 | "Dựng thang cao 3300, bậc 150, rộng bậc 280, vế 1100, bản thang 120" (thang 1 vế, đủ số) | Không hiện thẻ, dựng luôn (sau sửa KTJ-05: khe giữa hai vế không hỏi với thang 1 vế) |
| C6 | Phát lại một macro có dựng thang | Không hiện thẻ (macro dùng số lúc ghi) |
| C7 | Nhờ dựng nhà 2 tầng có cầu thang và mái trong một lần (batch) | Tối đa **một** thẻ cho cả việc; bấm xong không hỏi lại các số đã duyệt |
| C8 | Máy gói 2D: chèn cửa đi `insert_library_block` không ghi bề rộng | Thẻ chỉ có số cửa (không có số 3D) |

## D. Sàn mặc định (~2 phút)

| # | Làm gì | Thấy gì là đạt |
| --- | --- | --- |
| D1 | Chưa chọn bộ: dựng 3D từ mặt bằng, không nói độ dày sàn | Thẻ đề xuất sàn **120 mm** (trước đây 150) |
| D2 | Giao diện tiếng Anh: làm lại A1 | Bảng "Parameters", dòng "suggested, you can change it", ô "Use this number from now on" |

## Nhờ chủ dự án xem lại

- Bảng "Con số chờ chủ dự án duyệt" trong `docs/ban-giao/nang-cap-i4.md`: sàn 120, tên bộ "Số riêng …".

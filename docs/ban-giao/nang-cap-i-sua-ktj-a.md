# Bàn giao: Sửa KTJ phần A (sau kiểm tra độc lập I4 + I5) và gộp (02/12/2026)

*Thread đợt F1 (`session_01D56HmFAo4dZ7c8sbeNB9eh`), giữ nhánh tích hợp `full/nang-cap-i-tong-the`. Báo cáo kiểm tra độc lập:
`docs/ban-giao/kiem-tra-doc-lap-dot-i45.md` (nhánh luồng chính).*

## Đang dở

- Không còn: KTJ-01 → 24 đã sửa và gộp, CI chốt xanh (run 46908352329 trên `e27ceab`). Chờ luồng chính.

## 1. Phần A

| Mã | Mức | Cách sửa | Test |
| --- | --- | --- | --- |
| KTJ-03 + KTJ-12 | vừa + **nặng** | KTJ-03: thẻ duyệt tường 3300, Claude gọi `build_3d_from_plan` với `storey_height: 4000` không có `wall_height` → tường 3880. Bản sửa đầu (`cb7a897`, lấy tường của thẻ) gây KTJ-12: khách nói "mỗi tầng cao 3,3 m" → thẻ hiện "Chiều cao tường = 3300" → tường 3300 + sàn 120 > tầng 3300 → lệnh kẹt. **Cách làm cuối:** chiều cao tầng (sàn tới sàn) là mục riêng `arch.storey_height` (mặc định 3420 = tường + sàn, khoảng 2800 – 4750 = khoảng tường + khoảng sàn, chờ duyệt). `arch.wall_height` chỉ còn `wall_height`. `UsedCodes` của `build_3d_from_plan`: có `storey_height` mà không có `wall_height` thì thẻ hiện / ép chiều cao tầng (tường = tầng − sàn), không hiện chiều cao tường; có cả hai thì hiện cả hai. Cách bắt số khách đưa nhận "mỗi tầng cao 3,3 m", "tầng cao 3300", "cao tầng 3,3m" cho chiều cao tầng (không cho tường). Số trên thẻ đã duyệt không dựng được cùng nhau: lệnh báo "show the card again (propose_plan)" để khách sửa trên thẻ, không ép vòng (`ParamPlan.ContradictionHint`). Bỏ `CardWallHeight`. Rà mọi mục: nay không mục nào đi qua hai tham số của một lệnh (test giữ) | `NangCapIGopI4I5Tests` (6 test: đúng ca KTJ-12, các cách viết, ca KTJ-03 sửa trên thẻ → ép 3600, chỉ tường / chỉ tầng / cả hai, mâu thuẫn không ép vòng, không mục hai tham số); `NangCapI2Tests` / `NangCapI3Tests` / `TongTheDotITests` thêm mục mới (41 → 42 kiến trúc, 97 → 98) |
| KTJ-13 | vừa | Bản sửa KTJ-02 quá chặt: `NamedBefore` đòi mọi từ của tên mục trước số, nên "tường cao 3300", "sàn 150", "thang rộng 1200", câu C5 không tính là khách đưa (hỏi thừa, nguồn ghi "Claude tự chọn"); `StripPaths` xóa "1/100". Sửa: khớp **một** tên gọi là đủ: tên mục, các từ khóa tìm tài liệu của mục (`Hint`, bỏ tên nhóm), hoặc tên ngắn (`ShortNames`: bậc / cổ bậc; rộng bậc / mặt bậc; vế / rộng thang; bản thang; sàn; tường cao; tầng cao / cao tầng; lan can, dầm, cửa đi, dốc mái), có danh sách từ loại trừ để không lấy số của mục bên cạnh ("rộng bậc 280" không phải cao bậc). `StripPaths` chỉ bỏ đường dẫn thật (`\`, ổ `X:`, tên file có đuôi). Số Claude truyền mà không thấy trong lời khách: nguồn "Claude truyền vào lệnh (khách có thể đã nói)" (vẫn tô màu đề xuất) | `NangCapIGopI4I5Tests` (3 test: các câu trên + C5 + "mỗi tầng cao 3,3 m", phân số / đường dẫn, nhãn nguồn hai ngôn ngữ); `NangCapI4Tests.D_…` đổi theo nhãn mới |
| KTJ-19 | vừa | `arch.storey_height` học / lưu được nhưng lệnh không đọc. Sửa: `FloorPlanLogic.HeightsFor` (lõi): lệnh không đưa `storey_height` mà bộ chuẩn đang dùng (hoặc thẻ đã duyệt) có chiều cao tầng thì dựng theo đó, tường = tầng − sàn; bộ có cả chiều cao tường thì dùng cả hai; mâu thuẫn thì lệnh báo rõ (bộ chuẩn / thẻ) để khách sửa, không ép vòng. Số mặc định plugin không tính (như cũ: tầng = tường + sàn). `UsedCodes` dùng cùng hàm nên thẻ hiện đúng dòng lệnh dùng. Bộ chuẩn lưu trước KTJ-12 có "chiều cao tầng" ở `arch.wall_height`: giữ cách hiểu cũ (chiều cao tường), không đổi dữ liệu của khách | `NangCapIGopI4I5Tests.KTJ19_…` (3 test: bộ có 3600 → tầng cách 3600, tường 3480; có cả hai; không có thì như cũ); `NangCapAKt2Tests.KT2_21` theo dòng code mới |
| KTJ-21 | vừa | `HeightsFor`: (1) lệnh có `wall_height` mà không có `storey_height` thì không lấy chiều cao tầng của bộ (tầng = tường + sàn như cũ; trước đó bộ tầng 3600 + lệnh tường 3000 → hở 480 mm); (2) cả hai từ bộ chuẩn: ưu tiên chiều cao tầng, tường = tầng − sàn, kết quả ghi `standard_wall_height_note` khi chiều cao tường của bộ khác | `NangCapIGopI4I5Tests.KTJ19_KTJ21_…`, `KTJ21_…` |
| KTJ-24 | nhẹ | Bộ có chiều cao tầng; khách sửa "Chiều cao tường" trên thẻ thành 3000, lệnh không đưa chiều cao nào → tường = tầng của bộ − sàn, số khách sửa bị bỏ, ghi chú đổ cho bộ chuẩn. Sửa: `ParamPlan.ApprovedValue`; `HeightsFor` lấy chiều cao tường / tầng của thẻ đã duyệt như số của lệnh (thẻ chỉ có tường → tầng = tường + sàn); ghi chú "bộ chuẩn …" chỉ khi số đến từ bộ | `NangCapIGopI4I5Tests.KTJ24_…` |
| KTJ-10 | nhẹ | `dot-i-cho-duyet.md`: dòng "Không chặn cứng" ghi đã thay ở I4; điểm 11 thêm câu KTJ-09 (file bị bấm Không thì các lệnh đọc file khác cũng từ chối). Checklist I4 C3 ghi "chưa sửa ô nào", thêm C3b (sửa ô rồi gõ "ok": không tính duyệt, KTJ-06); C5 ghi rõ thang 1 vế (KTJ-05). Cả `checklist-dot-i4.md` và khối I-4 của `checklist-tong-the.md` | `TongTheDotITests` (bảng chờ duyệt khớp code) |


## 2. Gộp

| Nhánh | Commit | Lỗi | Commit gộp | Ghi chú |
| --- | --- | --- | --- | --- |
| `full/nang-cap-i-sua-ktj-b` (lần 1) | `e64954c` | KTJ-01 | `0755c3b` | Không xung đột. Lõi 1870, trợ lý 482 |
| `full/nang-cap-i-sua-ktj-c` | `5d0a919` | KTJ-08, 09 | `2db4af1` | Không xung đột. Lõi 1874 |
| `full/nang-cap-i-sua-ktj-b` (lần 2) | `b7d9a14` | KTJ-02, 04, 05, 06, 07, 11 | `207841b` | Không xung đột; `plan_numbers_applied` nối đúng. Lõi 1877, trợ lý 482 |
| `full/nang-cap-i-sua-ktj-c` (lần 2) | `f435636` | KTJ-16, 17 | `2a6e777` | Không xung đột. Lõi 1883 |
| `full/nang-cap-i-sua-ktj-b` (lần 3) | `ad541a2` | KTJ-14, 15 | `307b5ac` | Không xung đột. Lõi 1885, trợ lý 482, build 3 target 0 lỗi |
| `full/nang-cap-i-sua-ktj-c` (lần 3) | `3cfcbea` | KTJ-18 | `f5fa321` | Không xung đột |
| `full/nang-cap-i-sua-ktj-b` (lần 4) | `dc0dddb` | KTJ-20 | `fd87955` | Xung đột ở `NangCapIGopI4I5Tests.cs` (hai bên cùng thêm test cuối file): giữ cả hai. Lõi 1916 |
| `full/nang-cap-i-sua-ktj-b` (lần 5) | `812b801` | KTJ-22 | `a6b2e1c` | Không xung đột. Lõi 1944, trợ lý 482, build 3 target 0 lỗi |
| `full/nang-cap-i-sua-ktj-b` (lần 6) | `548ea74` | KTJ-23 | (commit gộp lượt 5) | Không xung đột. Lõi 1955, trợ lý 482, build 3 target 0 lỗi |

## 3. Con số chờ chủ dự án duyệt

| Số | Ở đâu | Khách thấy gì |
| --- | --- | --- |
| Chiều cao tầng 3420 mm (khoảng 2800 – 4750) | `arch.storey_height` (mục mới, KTJ-12) | Thẻ kế hoạch có dòng "Chiều cao tầng (sàn tới sàn)" khi lệnh dựng 3D dùng chiều cao tầng; học được từ tài liệu như các số khác |

## 4. CI

- Lượt 1 của lượt gộp I4 + I5: run 46894223094 trên `51f239b`.
- Lượt 2: run 46895458284 trên `0755c3b`.
- Lượt chung sau gộp đủ: run 46896881570 trên `207841b`.
- Sau sửa KTJ-12: run 46898818764 trên `098eea7`.
- Lượt chung sau gộp KTJ-13 → 17: run 46900086385 trên `307b5ac`.
- Sau KTJ-19 + gộp KTJ-18, 20: run 46903070345 trên `fd87955`.
- Lượt 4: run 46905862206 trên `a6b2e1c`, xanh.
- Lượt 5 (KTJ-24 + KTJ-23, chốt): run 46908352329 trên **`e27ceab`**, **xanh**: trợ lý `# pass 482` / `# fail 0`, lõi `Failed: 0, Passed: 1955`. Build `net48` / `net8.0-windows` / `net10.0-windows` 0 lỗi.

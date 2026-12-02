# Đề xuất: khách đưa tài liệu, plugin lấy số làm mặc định ("bộ số công ty")

*Luồng chính, 02/12/2026. Đây mới là đề xuất để chủ dự án xem, chưa giao thread nào làm.*

## 1. Khách dùng thế nào

1. **Đưa tài liệu.** Khách gõ, ví dụ: "Học số mặc định từ file `Quy dinh ban ve cong ty ABC.pdf`". Plugin đọc được:
   - PDF có chữ, Word, Excel;
   - PDF scan / ảnh chụp: đọc được nhưng dễ nhầm hơn, nên plugin ghi rõ "đọc từ ảnh, kiểm kỹ".
2. **Claude tìm số.** Claude không lấy mọi con số trong tài liệu. Plugin giữ một **danh sách mục đã biết** (mục 2: lớp bê tông
   bảo vệ, độ dốc ống, chiều cao tầng…), và Claude tìm trong tài liệu số cho từng mục đó.
3. **Khách duyệt bằng bảng.** Plugin hiện một bảng, mỗi mục một dòng (số dưới đây chỉ là ví dụ):

   | Mục | Số đang dùng | Số trong tài liệu | Câu gốc (trang) | Nhận? |
   | --- | --- | --- | --- | --- |
   | Lớp bảo vệ dầm | 25 mm | 30 mm | "Lớp bê tông bảo vệ cốt thép dầm 30mm" (tr. 4) | ☑ |
   | Độ dốc ống thoát D110 | 2 % | 1,5 % | "Ống thoát D110 dốc tối thiểu 1,5%" (tr. 9) | ☑ |
   | Chiều cao tầng | 3300 mm | *(không thấy)* | | giữ số cũ |

   Khách tích, sửa tay hoặc bỏ từng dòng rồi bấm **Lưu**. **Chưa bấm thì chưa số nào được dùng.**
4. **Lưu thành "bộ số" có tên**, vd "ABC 2026". Một máy có thể có nhiều bộ, chọn bộ đang dùng trong ⚙ hoặc nói với Claude
   ("dùng bộ số ABC"). Luôn có nút **"Quay về mặc định"**.
5. **Các lệnh dùng bộ số đang chọn.** Vẽ thép thì lấy lớp bảo vệ 30, vẽ ống thoát thì lấy dốc 1,5 %… Kết quả có ghi
   "theo bộ số ABC 2026" để kỹ sư biết số lấy từ đâu.
6. **Chia sẻ:** xuất bộ số ra một file nhỏ để gửi đồng nghiệp; máy kia nhập vào là dùng được, không phải đọc lại tài liệu.
7. **Sửa sau:** khách xem hoặc sửa từng số bất cứ lúc nào ("cho tớ xem bộ số ABC", "đổi lớp bảo vệ cột thành 35").

## 2. Phạm vi: số nào khách quản lý được

| Nhóm | Ví dụ số | Gói | Hiện nằm ở đâu |
| --- | --- | --- | --- |
| **Kết cấu** | lớp bảo vệ (dầm / cột / sàn / móng), neo 30d, bẻ L 10d, móc 6,25d, nối chồng, chiều dài cây thép 11,7 m, khe hở thép 25 / 30 / 50, đai đầu cách gối 50, mác thép, trọng lượng riêng | Thép: 2D / Full. Móng: 3D / Full | Gom sẵn ở `H8Numbers`: **dễ làm** |
| **Ống MEP** | độ dốc ống thoát (D60 2,5 %, D110 2 %), cỡ ống mặc định, khe tối thiểu tới dầm, bán kính co, màu / layer theo hệ | 3D / Full | Gom sẵn ở `H7Numbers`: **dễ làm** |
| **Hạ tầng** | khoảng cọc, khoảng đồng mức con / cái, tỉ lệ đứng / ngang trắc dọc, tỉ lệ in, layer | 2D / Full | Gom sẵn ở `H6Numbers`: **dễ làm** |
| **Kích thước 3D kiến trúc** | tường dày, cao tầng, sàn dày, cửa đi / cửa sổ, bậc thang (cao / rộng), lan can, mái (dốc, dày, chìa) | 3D / Full | Rải ở nhiều chỗ (đợt A → F): **phải gom trước**, tốn hơn |
| **Bản vẽ 2D** | cỡ chữ, tỉ lệ, kiểu kích thước, layer | 2D / Full | Đã có "học chuẩn công ty từ bản vẽ mẫu" (H4); chỉ cần gộp vào cùng bộ |
| **Dự toán** | đơn giá | Theo lệnh | Đã có: khách đưa bảng đơn giá (G3) |

**Không cho khách đổi** (giữ cố định để plugin an toàn và chạy ổn):
- giới hạn kỹ thuật: số điểm / file / khối tối đa, dung lượng file, thời gian chờ;
- quy tắc an toàn: thẻ xác nhận, sao lưu trước khi sửa file, xác nhận gõ tay;
- gói dịch vụ, kích hoạt, hạn dùng;
- chữ giao diện.

## 3. Chống đọc nhầm số

- **Luôn có câu gốc và số trang** để khách đối chiếu; không có câu gốc thì không đề xuất số.
- **Mỗi mục có khoảng hợp lý**, vd lớp bảo vệ 10–100 mm, độ dốc ống 0,3–10 %. Số ngoài khoảng bị đánh dấu đỏ, không tự nhận.
- **Đổi đơn vị rõ ràng:** tài liệu ghi cm / m / "d" thì bảng hiện cả số gốc và số đã đổi ra mm.
- **Tài liệu ghi hai số khác nhau cho một mục:** hiện cả hai, khách chọn.
- **Trách nhiệm:** số do khách duyệt. Plugin ghi bộ số nào đã dùng trên kết quả (bảng thép, bảng ống…) để truy lại.

## 4. Cần chủ dự án chốt trước khi làm

1. Làm nhóm nào trước. Đề xuất: **kết cấu + ống + hạ tầng** (số đã gom sẵn, khách kỹ thuật cần nhất).
2. Có gộp với "chuẩn công ty" (H4) thành **một bộ chuẩn công ty** gồm cả layer / kiểu chữ (học từ bản vẽ) lẫn số (học từ tài
   liệu) không. Đề xuất: **gộp**, khách chỉ quản lý một thứ.
3. Gói nào được dùng. Đề xuất: **mọi gói**, mỗi gói chỉ thấy nhóm số của lệnh mình có.
4. Số tối đa bộ số mỗi máy; khoảng hợp lý của từng mục. Thread sẽ đưa danh sách để cậu duyệt.

## 5. Ước công

| Bước | Việc | Ước |
| --- | --- | --- |
| 1 | Bộ số + bảng duyệt + đọc tài liệu cho **kết cấu, ống, hạ tầng**; gộp với chuẩn công ty H4 | khoảng 2 giờ, $40–60 (viết + rà + kiểm tra độc lập) |
| 2 | Gom và đưa **kích thước 3D kiến trúc** (đợt A → F) vào bộ số | khoảng 1,5–2 giờ, $30–50 |

Chưa thử trên AutoCAD thật thì vẫn chỉ là bản thử, như các đợt trước.

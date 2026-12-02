# Đề xuất: khách đưa tài liệu, plugin lấy số làm mặc định ("bộ số công ty")

*Luồng chính, 02/12/2026. **Chủ dự án đồng ý làm 02/12** ("làm cách 2"). Các điểm chốt và các bước: `ke-hoach-nang-cap-lenh.md`, mục "Đợt I".*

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

## 3b. Quy tắc: kế hoạch thông số trước khi làm (chủ dự án yêu cầu 02/12/2026)

Khi khách giao một việc, Claude suy nghĩ xong thì **chưa vẽ ngay**. Claude đưa ra **kế hoạch thông số** để khách xác nhận, rồi
mới làm.

**Kế hoạch gồm:**
- việc sẽ làm, tóm tắt 1–2 dòng;
- mọi thông số sẽ dùng. Mỗi số ghi **nguồn**: lấy từ đâu, tài liệu nào, trang nào.

Ví dụ khi khách gõ "vẽ thép dầm D1 220 × 400, nhịp 5 m, 2Ø16 dưới, 2Ø14 trên":

| Thông số | Giá trị | Nguồn |
| --- | --- | --- |
| Tiết diện dầm | 220 × 400 | Khách nói trong chat |
| Nhịp | 5000 mm | Khách nói trong chat |
| Thép dưới / trên | 2Ø16 / 2Ø14 | Khách nói trong chat |
| Lớp bảo vệ | 30 mm | Bộ số "ABC 2026" ← `Quy dinh cong ty ABC.pdf`, tr. 4: "Lớp bê tông bảo vệ cốt thép dầm 30mm" |
| Neo thép gân | 30d | Mặc định plugin (chủ dự án duyệt 26/11, TCVN 5574) |
| Đai | Ø6a150 hai đầu, a200 giữa | Claude chọn vì khách chưa nói (mặc định plugin) |
| Khe hở thép dưới | ≥ max(d, 25 mm) | Mặc định plugin (TCVN 5574:2018, duyệt 27/11) |

**Các loại nguồn:**
1. **Khách nói trong chat.**
2. **Bộ số của khách:** ghi tên bộ, tên file tài liệu, số trang, câu gốc.
3. **Chuẩn công ty học từ bản vẽ mẫu:** ghi tên bộ chuẩn, tên file bản vẽ mẫu.
4. **Đọc từ bản vẽ đang mở:** vd cao độ sàn, kích thước phòng; ghi đọc từ đối tượng nào, layer nào.
5. **Mặc định plugin:** ghi nếu theo tiêu chuẩn (vd TCVN 5574).
6. **Claude tự chọn hoặc tự suy ra** khi không nguồn nào nói tới: đánh dấu rõ, để khách soát kỹ dòng đó trước.

**Xác nhận:**
- Kế hoạch hiện như thẻ xác nhận, có hai nút **Làm theo kế hoạch** / **Sửa**.
- Khách đổi số bằng cách gõ ("lớp bảo vệ 25"). Claude cập nhật bảng, hỏi lại một lần rồi mới làm.
- Gõ tay để đồng ý vẫn theo luật xác nhận gõ tay đã có: chỉ câu đồng ý ngắn, rõ mới tính.

**Sau khi làm:** kết quả (bảng thép, bảng ống, ghi chú trên bản vẽ) ghi kèm nguồn chính, vd "Lớp bảo vệ 30 mm theo bộ số ABC
2026", để kỹ sư truy lại được.

**Khi nào được bỏ qua bước hỏi** (đề xuất, chờ chủ dự án chốt ở mục 4):
- việc không dùng số mặc định nào: mọi số đều do khách nói, hoặc là lệnh không có thông số như xóa, đổi layer, phóng to;
- việc chỉ đọc: soát lỗi, thống kê, đo;
- khách tắt trong ⚙ ("Luôn hỏi kế hoạch thông số": **bật mặc định**).

Lệnh có sửa / xóa nhiều đối tượng vẫn qua thẻ xác nhận như hiện nay.

**Chi phí cho khách:** thêm một lượt hỏi đáp mỗi việc, chậm vài giây, tốn thêm ít token. Đổi lại, khách không bị vẽ sai số mà
không biết.

## 4. Cần chủ dự án chốt trước khi làm

1. Làm nhóm nào trước. Đề xuất: **kết cấu + ống + hạ tầng** (số đã gom sẵn, khách kỹ thuật cần nhất).
2. Có gộp với "chuẩn công ty" (H4) thành **một bộ chuẩn công ty** gồm cả layer / kiểu chữ (học từ bản vẽ) lẫn số (học từ tài
   liệu) không. Đề xuất: **gộp**, khách chỉ quản lý một thứ.
3. Gói nào được dùng. Đề xuất: **mọi gói**, mỗi gói chỉ thấy nhóm số của lệnh mình có.
4. Số tối đa bộ số mỗi máy; khoảng hợp lý của từng mục. Thread sẽ đưa danh sách để cậu duyệt.
5. Quy tắc kế hoạch thông số (mục 3b):
   - áp cho **mọi lệnh có số mặc định**, kể cả khi khách chưa có bộ số nào (đề xuất), hay chỉ khi đang dùng bộ số;
   - danh sách trường hợp được bỏ qua bước hỏi;
   - có cho khách tắt trong ⚙ không (đề xuất: cho tắt, mặc định bật).

## 5. Ước công

| Bước | Việc | Ước |
| --- | --- | --- |
| 1 | Bộ số + bảng duyệt + đọc tài liệu cho **kết cấu, ống, hạ tầng**; gộp với chuẩn công ty H4 | khoảng 2 giờ, $40–60 (viết + rà + kiểm tra độc lập) |
| 2 | Gom và đưa **kích thước 3D kiến trúc** (đợt A → F) vào bộ số | khoảng 1,5–2 giờ, $30–50 |
| Cùng bước 1 | **Kế hoạch thông số + nguồn** (mục 3b): lời dặn Claude, thẻ kế hoạch, ghi nguồn trên kết quả, ô bật / tắt trong ⚙. Mỗi lệnh có số mặc định khai báo số nào lấy nguồn nào; bước 1 làm cho kết cấu, ống, hạ tầng, bước 2 làm tiếp cho 3D kiến trúc | thêm khoảng 1 giờ, $20–30 |

Tổng ước cả hai bước: khoảng 4,5–5 giờ, $90–140.

Chưa thử trên AutoCAD thật thì vẫn chỉ là bản thử, như các đợt trước.

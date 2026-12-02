# Thử tay đợt I1: bộ chuẩn công ty học số từ tài liệu

*Nhánh `full/nang-cap-i1`. Chi tiết: `docs/ban-giao/nang-cap-i1.md`. Máy gói Full (mục E thử thêm máy 2D / 3D), bản vẽ mới
đơn vị mm. Chuẩn bị:*
- *một file Word `.docx` có vài câu như "Lớp bê tông bảo vệ cốt thép dầm 3 cm", "Chiều dài neo cốt thép 35d", "Ống thoát D110 dốc
  tối thiểu 1,5%", "Khoảng cọc chi tiết 25 m";*
- *cùng nội dung lưu thành PDF (Word ▸ Save as PDF);*
- *một trang của tài liệu đó in ra rồi chụp ảnh hoặc scan thành PDF.*

*Khoảng 35 phút. "Đạt" là thấy đúng như cột phải; khác thì chụp màn hình và ghi số thứ tự.*

## A. Đọc tài liệu, thẻ duyệt (~12 phút)

| # | Làm gì | Thấy gì là đạt |
| --- | --- | --- |
| A1 | Gõ `CLAUDECHATSELFTEST` | Dòng "Nâng cấp đợt I1: bộ chuẩn công ty học số từ tài liệu" **đạt** |
| A2 | Kéo file Word vào chat (hoặc gõ đường dẫn): "học số mặc định từ file này, lưu thành bộ ABC" | Claude đọc file, hiện **thẻ duyệt**: mỗi số một dòng có số đang dùng (vd 25 mm, mặc định plugin), số mới, câu gốc + trang. Dòng lớp bảo vệ ghi "Tài liệu ghi 3 cm → 30 mm" |
| A3 | Chưa bấm gì, nhờ "vẽ thép dầm 220x400 nhịp 5 m, 2Ø16 dưới, 2Ø14 trên" | Thép vẽ với lớp bảo vệ **25** (số cũ): chưa Lưu thì chưa dùng |
| A4 | Trên thẻ, bỏ tích một dòng, sửa số một dòng khác, bấm **Lưu** | Ghi chú "Đã lưu … số vào bộ chuẩn ABC. Các lệnh đang dùng bộ này"; Claude xác nhận. Dòng bỏ tích không được lưu |
| A5 | Vẽ lại thép dầm như A3 | Lớp bảo vệ **30**; kết quả của Claude có câu "theo bộ chuẩn ABC" |
| A6 | "Cho tớ xem bộ số ABC" | Danh sách số với nguồn: tên file + trang, hoặc "sửa tay"; số chưa có trong bộ ghi "mặc định plugin" |
| A7 | Tài liệu có một số lạ nhưng chưa quá giới hạn (vd "lớp bảo vệ dầm 80 mm") | Dòng đó **tô đỏ** "ngoài khoảng hợp lý", **không tự tích** (số quá giới hạn như 150 mm thì báo "Vượt giới hạn plugin nhận…", không lưu được) |
| A8 | Tài liệu ghi hai số khác nhau cho cùng một mục (vd lớp bảo vệ sàn 15 mm ở tr. 2, 20 mm ở tr. 9) | Dòng có ô chọn hai số, không tự tích; chọn một rồi tích mới lưu |
| A9 | Tài liệu ghi neo bằng mm ("neo 500 mm") | Claude nói mục neo tính theo d, không đổi được từ mm; không đề xuất số đó |
| A10 | Bấm **Bỏ** trên một thẻ khác | "Đã bỏ bảng số: không số nào được lưu"; số đang dùng không đổi |

## B. PDF, Excel, ảnh (~8 phút)

| # | Làm gì | Thấy gì là đạt |
| --- | --- | --- |
| B1 | Cùng nội dung bằng PDF có chữ (Save as PDF từ Word) | Như A2; câu gốc có số trang "tr. n" đúng với trang in |
| B2 | File Excel có các dòng "Lớp bảo vệ dầm (mm) / 30" ở vài sheet | Thẻ ghi "sheet <tên>" làm nguồn |
| B3 | PDF scan (trang chụp) | Claude nói đọc từ ảnh; dòng trên thẻ ghi **"Đọc từ ảnh, kiểm kỹ"** và không tự tích |
| B4 | Ảnh chụp trang tài liệu dán thẳng vào chat | Như B3 |
| B5 | PDF có mật khẩu, hoặc file `.doc` cũ | Claude nói không đọc được, nhờ bản không mật khẩu / lưu lại thành `.docx` |

## C. Chọn bộ, quay về mặc định, xuất / nhập (~8 phút)

| # | Làm gì | Thấy gì là đạt |
| --- | --- | --- |
| C1 | ⚙ ▸ **Bộ chuẩn công ty**: chọn "Mặc định plugin" | Thanh trạng thái "Các lệnh dùng số mặc định của plugin"; vẽ thép dầm: lớp bảo vệ 25 |
| C2 | Gõ "dùng bộ số ABC" | Claude chọn bộ ABC; mở ⚙ thấy ABC đang chọn |
| C3 | "Quay về mặc định" | Như C1 |
| C4 | "Đổi lớp bảo vệ cột thành 35 trong bộ ABC" | Thẻ duyệt một dòng, nguồn "Cậu gõ"; Lưu rồi mới dùng |
| C5 | "Xuất bộ ABC ra file" | File `abc.chuan-cong-ty.json` cạnh bản vẽ (bản vẽ mới chưa lưu: thư mục Documents); xuất lần nữa cùng tên: hiện thẻ ghi đè |
| C6 | Trên máy khác (hoặc xóa bộ ABC trước): "nhập bộ chuẩn từ file này" | Thẻ duyệt hiện các số kèm nguồn gốc; Lưu rồi mới dùng |
| C7 | Đóng AutoCAD, mở lại, vẽ thép dầm | Vẫn dùng bộ đang chọn (lớp bảo vệ theo bộ) |

## D. Cùng chuẩn công ty H4 (~4 phút)

| # | Làm gì | Thấy gì là đạt |
| --- | --- | --- |
| D1 | Bộ ABC đã có số; "học chuẩn công ty từ file mẫu `…dwt`, tên ABC" | Học layer / kiểu chữ **không hỏi thẻ thay thế** (bộ chưa có phần bản vẽ); các số đã lưu vẫn còn |
| D2 | "Soát bản vẽ theo chuẩn XYZ" với XYZ là bộ chỉ có số | Claude nói bộ này chỉ có số, chưa học layer / kiểu chữ từ bản vẽ mẫu |
| D3 | "Danh sách chuẩn công ty" | Mỗi bộ ghi số layer, khung tên và số lượng số đã lưu |

## E. Gói, Chỉ xem (~3 phút)

| # | Làm gì | Thấy gì là đạt |
| --- | --- | --- |
| E1 | *(máy gói 2D)* "Học số từ file này" | Thẻ chỉ có số thép / hạ tầng; số ống MEP, móng 3D bị bỏ qua (Claude nói không thuộc gói máy) |
| E2 | *(máy gói 3D)* Như E1 | Thẻ chỉ có số ống MEP, móng; không có số thép dầm / hạ tầng |
| E3 | Bật **Chỉ xem**, "học số từ file này" | Vẫn đọc và hiện thẻ được (không sửa bản vẽ) |

## F. Sau Test & sửa I1 (~3 phút)

| # | Làm gì | Thấy gì là đạt |
| --- | --- | --- |
| F1 | Trên thẻ duyệt, gõ "0,01" vào ô số của "Khoảng cao đều 1:500", tích, bấm **Lưu** | Dòng đó báo đỏ "Vượt giới hạn plugin nhận 0.05 m – 10 m" (số trên thẻ dùng dấu chấm thập phân; ô nhập nhận cả "0,05"); bấm Lưu thì thẻ nhắc sửa số hoặc bỏ tích, không lưu |
| F2 | Gửi tin "lớp bảo vệ cột lấy 35 mm" | Thẻ một dòng, nguồn "Cậu gõ: …" đúng câu cậu vừa gõ |
| F3 | Có bộ đang dùng, hỏi "lớp bảo vệ dầm đang là bao nhiêu?" | Claude trả lời số của bộ đang dùng và nêu tên bộ (không nói số mặc định 25 mm nếu bộ đặt số khác) |
| F4 | Giao diện English, mở lại một thẻ duyệt | Dòng "Đang dùng" ghi "plugin default" / "company standard "…"", không còn chữ tiếng Việt |

## G. Sau sửa kiểm tra độc lập (~6 phút)

| # | Làm gì | Thấy gì là đạt |
| --- | --- | --- |
| G1 | *(KTI-01)* Bộ ABC học từ bản vẽ mẫu (có layer). Nhập một file bộ chuẩn chỉ có số, đặt tên ABC | Thẻ ghi "File chỉ có số: layer / kiểu chữ / khung tên của bộ "ABC" giữ nguyên"; Lưu xong, áp chuẩn ABC vẫn đổi layer như trước |
| G2 | *(KTI-02)* Máy Full ở chế độ **2D**, nhập file có cả số thang / móng | Thẻ chỉ hiện số của lệnh 2D, có dòng "Còn N số của lệnh ngoài gói / chế độ đang dùng: giữ lại nhưng chưa áp"; đổi sang **Cả hai**, nhờ "duyệt các số còn chờ" thì thẻ hiện các số đó |
| G3 | *(KTI-18, 30)* Máy gói 3D, nhờ "xóa bộ ABC" | Thẻ xác nhận ghi "và N số đã lưu"; bấm Đồng ý thì bộ mất khỏi ⚙ |
| G4 | *(KTI-04)* Đọc một file Word / `.csv` rất dài (một trang trên 60 000 ký tự) | Claude đọc được, nguồn ghi "tr. 1 (phần 2/3)" |
| G5 | *(KTI-05, 21)* File Word có "Lớp bảo vệ dầm 25" rồi xuống dòng "30d là chiều dài neo"; file Excel có cột Sàn / Dầm / Cột và ô 2 % | Thẻ đề xuất 25 mm (không dính "2530"); số Excel gán đúng cột; ô phần trăm hiện "2%" |
| G6 | *(KTI-23)* Đọc file Word có mật khẩu | Claude báo file có mật khẩu (hoặc là .doc cũ đổi đuôi), nhờ lưu bản không mật khẩu; không có "lỗi nội bộ plugin" |
| G7 | *(KTI-27)* Nhờ "dùng bộ ABC" | Khung chat có dòng "Claude đã chuyển sang bộ chuẩn …"; ⚙ đổi theo |
| G8 | *(KTI-33)* Thẻ duyệt có dòng chiều dài neo (30d) và độ dốc mái | Cạnh ô số ghi "× đường kính thép (d)", "°"; không còn chữ `deg` / `count` / `x` |

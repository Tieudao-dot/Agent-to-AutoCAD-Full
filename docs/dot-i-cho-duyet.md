# Đợt I: số và quyết định chờ chủ dự án duyệt (02/12/2026)

*Thread "Test tổng thể đợt I", nhánh `full/nang-cap-i-tong-the`.*

- *Gom các bảng "Con số chờ chủ dự án duyệt" và "Quyết định tự chọn" của I1, I2, I3 và các bản rà.*
- *Mỗi số đã soát với code:*
  - *bảng 98 mục (mục 3) dựng từ chính danh mục trong plugin;*
  - *test `Dot_i_cho_duyet_matches_the_code` đỏ khi bảng lệch code.*
- *Nguồn: `docs/ban-giao/nang-cap-i1.md`, `nang-cap-i1-test.md`, `nang-cap-i2.md`, `nang-cap-i2-test.md`, `nang-cap-i3.md`,
  `nang-cap-i3-test.md`.*

**Đợt I không đổi số mặc định nào đã duyệt trước đây.** Khi chưa chọn bộ chuẩn công ty, mọi lệnh cho kết quả y như cuối đợt H (có
test so từng số). Phần chờ duyệt dưới đây là các ngưỡng mới và các lựa chọn cách làm.

## 1. Cần cậu chốt (đề xuất ở cột "Đề xuất")

| # | Điểm | Khách thấy gì | Đề xuất | Nguồn |
| --- | --- | --- | --- | --- |
| 1 | **Khoảng hợp lý** của 98 mục (56 kết cấu / ống / hạ tầng + 42 kiến trúc), mục 3 | Số đọc từ tài liệu nằm ngoài khoảng: tô đỏ trên thẻ duyệt, không tự tích; khách vẫn tích được | Như bảng | I1, I2 |
| 2 | **Giới hạn cứng** = nửa cận dưới – gấp đôi cận trên của khoảng; riêng mục kiến trúc có giới hạn của lệnh thì lấy giới hạn của lệnh | Số ngoài giới hạn: thẻ không cho lưu; số trong file nhập / sửa tay vượt giới hạn thì lệnh dùng mặc định | ½ – 2× | I1-test, I3 |
| 3 | **Claude quên đưa kế hoạch thông số** *(chủ dự án chốt 02/12 ~17h20, điểm 1 của báo cáo)*: plugin tự hiện thẻ, khách duyệt hoặc sửa xong mới vẽ. Đã làm ở **I4**: lệnh có số mặc định chưa duyệt bị từ chối, thẻ hiện, Claude chạy lại sau khi khách duyệt; batch một thẻ cho cả batch | Số Claude đề xuất in đậm, ghi "số đề xuất, cậu sửa được"; khách sửa ngay trên thẻ, tích "Dùng số này cho các lần sau" thì lưu vào bộ chuẩn | Đã chốt | I3 §5, I4 |
| 4 | **Block cửa đã có trong bản vẽ giữ nguyên**, block mới mang tên theo cỡ (vd `CUA-SO-1200x200`) | Bảng thống kê block / dự toán có hai dòng cho hai cỡ cửa | Giữ nguyên (định nghĩa lại sẽ đổi cả cửa đã vẽ, không đảo được) | I3-test I3T-07 |
| 5 | **Hai ô ⚙ độc lập:** "Kế hoạch trước việc lớn" và "Luôn hỏi kế hoạch thông số" (mặc định bật) | Tắt ô mới: không có thẻ, Claude vẫn kể số + nguồn; thẻ xác nhận xóa / sửa nhiều không đổi | Hai ô độc lập, ô mới bật | I3 |
| 6 | **Sàn 120 mm cho cả skill và lệnh** *(chủ dự án chốt 02/12 ~17h20 hướng làm "sửa ngay trên thẻ + lưu cho lần sau"; số 120 vẫn chờ duyệt)*. I4 đổi mặc định lệnh 150 → 120 (`arch.slab_thickness`) | Lệnh dựng 3D để trống độ dày sàn ra 120; khách sửa trên thẻ được. Chọn bộ có số: theo bộ | Duyệt 120 hoặc chọn số khác | I2-test, I3, I4 |
| 7 | **Ngưỡng nhận tường: skill 80–400, lệnh 50–600** | Như trên; hai số này chỉ nhận khi khách gõ, không đọc từ tài liệu | Giữ (ngưỡng nhận dạng, không phải kích thước) | I2-test, I3 |
| 8 | **200 MB** giải nén tối đa cho cả tài liệu | File nén nở quá: Claude nhờ gửi trang có số | 200 MB | I1-test |
| 9 | **40 dòng** tối đa của bảng Thông số / `numbers_used` | Dài hơn: "… còn N dòng không hiện" | 40 | I3 |
| 10 | **100–400 mm**: khoảng hợp lý dày tường khi vẽ lại từ ảnh (`arch.trace_wall_thickness`, mặc định 200) | Như mục 1 | 100–400 | I3 |
| 11 | **Đọc tài liệu ở đâu** *(chủ dự án chốt 02/12 ~17h20: "file đính kèm hoặc cạnh bản vẽ; chỗ khác thì hỏi", điểm 3 của báo cáo)*. Đã làm ở **I5**: file kéo vào chat hoặc cùng thư mục bản vẽ đã lưu (không tính thư mục con) đọc ngay; chỗ khác thẻ "Cho phép đọc file …?" có dòng "Đọc file: <đường dẫn>" do plugin viết; Đồng ý cho đúng file đó tới hết đoạn chat (file đổi thì hỏi lại); cả khi bật "Chỉ xem"; `read_document`, `import`, `propose` cùng luật. Khách bấm **Không** thì plugin nhớ file đó trong đoạn chat và các lệnh đọc file khác (`trace_image`, `terrain`, `compare_drawings`…) cũng từ chối đúng file đó (sửa KTJ-09); các lệnh đó vẫn chưa có thẻ hỏi riêng (`docs/ban-giao/nang-cap-i5.md` mục 3) | Khách kéo file vào chat là đọc ngay; file khác hỏi một lần | Đã chốt | Kiểm tra độc lập nghi vấn 7, I5 |

## 2. Số thường của đợt I (đã soát với code)

| Số | Ở đâu (code) | Khách thấy gì | Nguồn |
| --- | --- | --- | --- |
| 60 000 ký tự | `I1Numbers.MaxDocumentChars` | Chữ gửi Claude mỗi lần đọc; tài liệu dài hơn đọc tiếp từ trang sau | I1 |
| 60 trang | `I1Numbers.MaxPages` | Số trang / sheet mỗi lần đọc | I1 |
| 30 MB | `I1Numbers.MaxDocumentMb` | File lớn hơn: Claude nhờ gửi phần có số | I1 |
| 200 MB | `I1Numbers.MaxUnpackedMb` | Mục 1 điểm 8; tính **tổng cả tài liệu** (sửa KTI-07), ảnh trong PDF không giải nén | I1-test, sửa KTI |
| 20 giây | `I1Numbers.PdfScanSeconds` | PDF quét quá 20 giây (file lạ): Claude nhờ gửi trang có số / in lại PDF | sửa KTI-34e |
| 10 ký tự | `I1Numbers.ScanPageChars` | Trang PDF ít chữ hơn là trang scan, đọc từ ảnh | I1 |
| 5 trang | `I1Numbers.MaxScanPages` | Trang scan gửi Claude dạng ảnh mỗi lần; nhiều hơn Claude hỏi trang nào | I1 |
| 200 dòng | `I1Numbers.MaxProposals` | Số đề xuất mỗi thẻ duyệt | I1 |
| 2 (½ – 2×) | `I1Numbers.HardLimitFactor` | Mục 1 điểm 2 | I1-test |
| 20 tin | `CompanyNumbers.KeptUserMessages` | Số tin khách gửi gần nhất dùng để kiểm "khách gõ / khách nói" (xóa khi chat mới) | I1-test, I3-test |
| 40 dòng | `ParamPlan.MaxRows` | Mục 1 điểm 9 | I3 |
| "Số riêng dd-MM-yyyy" / "My numbers dd-MM-yyyy" | `ParamPlan.OwnStandardName` | Tên bộ chuẩn tự tạo khi chưa chọn bộ mà khách tích "Dùng số này cho các lần sau" trên thẻ kế hoạch (đổi tên được ở ⚙). Ô đó mặc định không tích | I4 |
| 160 / 80 / 60 ký tự | `ParamPlan.Describe` (`Clean`) | Trên thẻ / kết quả lệnh: câu gốc tài liệu cắt 160 ký tự, tên file 80, tên bộ 60, có "…" | I3, sửa KTI-32 |
| 4 ký tự | `I1Numbers.MinQuoteChars` | Câu gốc tài liệu, câu "khách gõ" và nguồn "khách nói" phải dài ít nhất 4 ký tự và có chữ (không chỉ một con số), khớp trọn từ | I3-test, sửa KTI-12, 32 |
| 30 000 ký tự | `I1Numbers.PagePartChars` | Trang quá dài đọc thành nhiều phần, nhãn "tr. 1 (phần 2/3)" | sửa KTI-04 |
| 8 tài liệu | `I1Numbers.KeptDocuments` | Bộ nhớ chữ tài liệu để soát câu gốc; đọc tài liệu thứ 9 thì tài liệu cũ nhất phải đọc lại | sửa KTI |
| 2 048 KB | `I1Numbers.MaxImportKb` | File bộ chuẩn nhập (`company_numbers import`) lớn hơn bị từ chối | sửa KTI-34h |
| 120 ký tự | `ParamPlan.Resolve` (`CardRow.Note`) | Ghi chú của Claude trên bảng Thông số, dài hơn bị cắt "…" | sửa KTI-03 |
| 60 ký tự | `ParamPlan.Resolve` (loại 4) | Tên đối tượng / layer của nguồn "đọc từ bản vẽ", dài hơn bị cắt "…" | sửa KTI-03 |
| 40 ký tự mỗi bên | `ParamPlan.AroundUserWords` | Nguồn "khách nói" hiện cả cụm chữ quanh câu trích | sửa KTI-28 |
| 20 bộ | `H4Numbers.MaxStandards` (dùng chung với H4, không đổi) | | I1 |

Số kỹ thuật bên trong (không cần duyệt): thẻ duyệt nhớ 24 giờ (`DraftKeepHours`), ảnh trang scan rộng 1 600 px.

## 3. 98 mục của bộ chuẩn công ty (dựng từ code)

Mặc định = số đã duyệt trước đợt I (không đổi). "Giới hạn cứng" = mục 1 điểm 2; "(giới hạn lệnh)" = lấy đúng giới hạn lệnh đang có. Đây cũng là số khách thấy trong câu "Vượt giới hạn plugin nhận X – Y" (sửa KTI-32: đủ 42 số kiến trúc; số đếm như số bậc làm tròn thành số nguyên, vd 8 – 40).

| Nhóm | Mã | Mục | Mặc định | Khoảng hợp lý | Giới hạn cứng |
| --- | --- | --- | --- | --- | --- |
| Kết cấu | `s.cover_slab` | Lớp bê tông bảo vệ sàn | 20 mm | 10 mm – 50 mm | 5 mm – 100 mm |
| Kết cấu | `s.cover_beam` | Lớp bê tông bảo vệ dầm | 25 mm | 15 mm – 60 mm | 7.5 mm – 120 mm |
| Kết cấu | `s.cover_column` | Lớp bê tông bảo vệ cột | 25 mm | 15 mm – 60 mm | 7.5 mm – 120 mm |
| Kết cấu | `s.cover_footing_lean` | Lớp bảo vệ móng có bê tông lót | 40 mm | 25 mm – 100 mm | 12.5 mm – 200 mm |
| Kết cấu | `s.cover_footing_nolean` | Lớp bảo vệ móng không có bê tông lót | 70 mm | 40 mm – 150 mm | 20 mm – 300 mm |
| Kết cấu | `s.anchor` | Chiều dài neo thép | 30d | 15d – 80d | 7.5d – 160d |
| Kết cấu | `s.lap_beam_slab` | Nối chồng thép dầm, sàn | 40d | 20d – 80d | 10d – 160d |
| Kết cấu | `s.lap_column` | Nối chồng thép cột | 35d | 20d – 80d | 10d – 160d |
| Kết cấu | `s.ribbed_bend` | Đoạn bẻ L thép gân | 10d | 4d – 20d | 2d – 40d |
| Kết cấu | `s.plain_hook` | Móc 180° thép trơn (cộng vào chiều dài) | 6.25d | 3d – 15d | 1.5d – 30d |
| Kết cấu | `s.stirrup_hook` | Móc đai 135° (đoạn thẳng) | 6d | 4d – 15d | 2d – 30d |
| Kết cấu | `s.stirrup_hook_min` | Móc đai 135°, ngắn nhất | 75 mm | 40 mm – 150 mm | 20 mm – 300 mm |
| Kết cấu | `s.stock_length` | Chiều dài cây thép | 11700 mm | 6000 mm – 12000 mm | 3000 mm – 24000 mm |
| Kết cấu | `s.first_stirrup` | Đai đầu tiên cách mép gối | 50 mm | 20 mm – 150 mm | 10 mm – 300 mm |
| Kết cấu | `s.stirrup_end_spacing` | Bước đai đoạn đầu dầm | 150 mm | 50 mm – 300 mm | 25 mm – 600 mm |
| Kết cấu | `s.stirrup_mid_spacing` | Bước đai đoạn giữa dầm | 200 mm | 100 mm – 400 mm | 50 mm – 800 mm |
| Kết cấu | `s.tie_spacing` | Bước đai cột | 200 mm | 50 mm – 400 mm | 25 mm – 800 mm |
| Kết cấu | `s.slab_bar_spacing` | Bước thép sàn mẫu | 200 mm | 70 mm – 400 mm | 35 mm – 800 mm |
| Kết cấu | `s.clear_bottom` | Khe hở thép dưới dầm | 25 mm | 10 mm – 60 mm | 5 mm – 120 mm |
| Kết cấu | `s.clear_top` | Khe hở thép trên dầm | 30 mm | 10 mm – 60 mm | 5 mm – 120 mm |
| Kết cấu | `s.clear_column` | Khe hở thép dọc cột | 50 mm | 20 mm – 100 mm | 10 mm – 200 mm |
| Kết cấu | `s.pad_size` | Móng đơn mẫu: cạnh | 1200 mm | 500 mm – 5000 mm | 250 mm – 10000 mm |
| Kết cấu | `s.pad_height` | Móng đơn mẫu: chiều cao | 350 mm | 200 mm – 1500 mm | 100 mm – 3000 mm |
| Kết cấu | `s.strip_width` | Móng băng mẫu: bề rộng | 1000 mm | 400 mm – 4000 mm | 200 mm – 8000 mm |
| Kết cấu | `s.strip_height` | Móng băng mẫu: chiều cao bản | 300 mm | 200 mm – 1500 mm | 100 mm – 3000 mm |
| Kết cấu | `s.lean_thickness` | Bê tông lót móng: dày | 100 mm | 50 mm – 200 mm | 25 mm – 400 mm |
| Kết cấu | `s.lean_margin` | Bê tông lót móng: rộng hơn móng mỗi bên | 100 mm | 0 mm – 300 mm | 0 mm – 600 mm |
| Ống MEP | `m.drain_slope` | Độ dốc ống thoát mặc định | 2 % | 0.3 % – 10 % | 0.15 % – 20 % |
| Ống MEP | `m.min_slope_50` | Độ dốc nhỏ nhất ống thoát D50–D90 | 2.5 % | 0.3 % – 10 % | 0.15 % – 20 % |
| Ống MEP | `m.min_slope_100` | Độ dốc nhỏ nhất ống thoát D100–D110 | 1.2 % | 0.3 % – 10 % | 0.15 % – 20 % |
| Ống MEP | `m.min_slope_125` | Độ dốc nhỏ nhất ống thoát D125 | 1 % | 0.3 % – 10 % | 0.15 % – 20 % |
| Ống MEP | `m.min_slope_150` | Độ dốc nhỏ nhất ống thoát D150 | 0.7 % | 0.3 % – 10 % | 0.15 % – 20 % |
| Ống MEP | `m.min_slope_200` | Độ dốc nhỏ nhất ống thoát D200 trở lên | 0.5 % | 0.3 % – 10 % | 0.15 % – 20 % |
| Ống MEP | `m.size_supply_branch` | Ống cấp nhánh mặc định | 25 mm | 15 mm – 63 mm | 7.5 mm – 126 mm |
| Ống MEP | `m.size_supply_main` | Ống cấp chính mặc định | 32 mm | 20 mm – 110 mm | 10 mm – 220 mm |
| Ống MEP | `m.size_drain_floor` | Ống thoát sàn mặc định | 60 mm | 40 mm – 125 mm | 20 mm – 250 mm |
| Ống MEP | `m.size_drain_wc` | Ống thoát xí / ống đứng mặc định | 110 mm | 75 mm – 160 mm | 37.5 mm – 320 mm |
| Ống MEP | `m.size_vent` | Ống thông hơi mặc định | 60 mm | 40 mm – 125 mm | 20 mm – 250 mm |
| Ống MEP | `m.top_below_beam` | Đỉnh ống cách đáy dầm | 100 mm | 0 mm – 1000 mm | 0 mm – 2000 mm |
| Ống MEP | `m.top_below_slab` | Đỉnh ống cách đáy sàn (không có dầm) | 300 mm | 0 mm – 1500 mm | 0 mm – 3000 mm |
| Ống MEP | `m.pipe_bend` | Bán kính co ống tròn | 1.5 × | 1 × – 5 × | 0.5 × – 10 × |
| Ống MEP | `m.duct_bend` | Bán kính co ống gió | 1 × | 0.5 × – 3 × | 0.25 × – 6 × |
| Ống MEP | `m.clearance` | Khoảng hở tối thiểu khi soát va chạm | 50 mm | 0 mm – 500 mm | 0 mm – 1000 mm |
| Hạ tầng | `t.profile_scale_h` | Tỉ lệ ngang trắc dọc | 1:1000 | 1:100 – 1:10000 | 1:50 – 1:20000 |
| Hạ tầng | `t.profile_scale_v` | Tỉ lệ đứng trắc dọc | 1:100 | 1:10 – 1:2000 | 1:5 – 1:4000 |
| Hạ tầng | `t.cross_scale` | Tỉ lệ trắc ngang | 1:200 | 1:50 – 1:1000 | 1:25 – 1:2000 |
| Hạ tầng | `t.plan_scale` | Tỉ lệ in mặt bằng tuyến | 1:500 | 1:100 – 1:5000 | 1:50 – 1:10000 |
| Hạ tầng | `t.datum_margin` | Mức so sánh thấp hơn cao độ nhỏ nhất | 2 m | 0.5 m – 10 m | 0.25 m – 20 m |
| Hạ tầng | `t.stake_detail` | Khoảng cọc chi tiết | 20 m | 5 m – 100 m | 2.5 m – 200 m |
| Hạ tầng | `t.plan_tick` | Vạch lý trình mặt bằng | 50 m | 10 m – 200 m | 5 m – 400 m |
| Hạ tầng | `t.cross_half_width` | Bề rộng trắc ngang mỗi bên | 15 m | 2 m – 100 m | 1 m – 200 m |
| Hạ tầng | `t.contour_500` | Khoảng cao đều 1:500 | 0.5 m | 0.1 m – 5 m | 0.05 m – 10 m |
| Hạ tầng | `t.contour_1000` | Khoảng cao đều 1:1000 | 1 m | 0.2 m – 10 m | 0.1 m – 20 m |
| Hạ tầng | `t.contour_2000` | Khoảng cao đều 1:2000 | 1 m | 0.25 m – 10 m | 0.125 m – 20 m |
| Hạ tầng | `t.major_every` | Cứ mấy đường đồng mức có một đường cái | 5 | 2 – 10 | 1 – 20 |
| Hạ tầng | `t.text_mm` | Cỡ chữ trên giấy (hạ tầng) | 2.5 mm | 1.5 mm – 7 mm | 0.75 mm – 14 mm |
| Kiến trúc 3D | `arch.wall_height` | Chiều cao tường một tầng | 3300 mm | 2700 mm – 4500 mm | 100 mm – 100000 mm (giới hạn lệnh) |
| Kiến trúc 3D | `arch.storey_height` | Chiều cao tầng (sàn tới sàn) | 3420 mm | 2800 mm – 4750 mm | 1400 mm – 9500 mm *(mục mới, sửa KTJ-12: trước đây đi chung mã với chiều cao tường; mặc định = tường + sàn, khoảng = khoảng tường + khoảng sàn; chờ duyệt)* |
| Kiến trúc 3D | `arch.slab_thickness` | Chiều dày sàn | 120 mm | 100 mm – 250 mm | 50 mm – 500 mm |
| Kiến trúc 3D | `arch.wall_min_thickness` | Tường mỏng nhất nhận ra trên mặt bằng | 50 mm | 30 mm – 100 mm | 15 mm – 200 mm; chỉ khách gõ |
| Kiến trúc 3D | `arch.wall_max_thickness` | Tường dày nhất nhận ra trên mặt bằng | 600 mm | 300 mm – 1000 mm | 150 mm – 2000 mm; chỉ khách gõ |
| Kiến trúc 3D | `arch.door_height` | Chiều cao cửa đi | 2200 mm | 2000 mm – 2700 mm | 1000 mm – 5400 mm |
| Kiến trúc 3D | `arch.window_sill` | Cao độ bậu cửa sổ | 900 mm | 600 mm – 1200 mm | 300 mm – 2400 mm |
| Kiến trúc 3D | `arch.window_height` | Chiều cao cửa sổ | 1500 mm | 1000 mm – 2200 mm | 500 mm – 4400 mm |
| Kiến trúc 3D | `arch.door_width` | Bề rộng cửa đi 1 cánh | 900 mm | 700 mm – 1200 mm | 500 mm – 1500 mm (giới hạn lệnh) |
| Kiến trúc 3D | `arch.double_door_width` | Bề rộng cửa đi 2 cánh | 1400 mm | 1200 mm – 1800 mm | 1000 mm – 3000 mm (giới hạn lệnh) |
| Kiến trúc 3D | `arch.sliding_door_width` | Bề rộng cửa trượt 2 cánh | 1800 mm | 1400 mm – 3000 mm | 1000 mm – 4000 mm (giới hạn lệnh) |
| Kiến trúc 3D | `arch.window_width` | Bề rộng cửa sổ | 1200 mm | 600 mm – 2400 mm | 300 mm – 4000 mm (giới hạn lệnh) |
| Kiến trúc 3D | `arch.opening_wall_depth` | Chiều dày tường của block cửa trượt / cửa sổ | 220 mm | 100 mm – 300 mm | 100 mm – 400 mm (giới hạn lệnh) |
| Kiến trúc 3D | `arch.stair_riser` | Chiều cao bậc | 160 mm | 150 mm – 180 mm | 100 mm – 250 mm (giới hạn lệnh) |
| Kiến trúc 3D | `arch.stair_tread` | Chiều rộng bậc | 280 mm | 250 mm – 320 mm | 150 mm – 500 mm (giới hạn lệnh) |
| Kiến trúc 3D | `arch.stair_width` | Bề rộng vế thang | 1000 mm | 900 mm – 1400 mm | 500 mm – 5000 mm (giới hạn lệnh) |
| Kiến trúc 3D | `arch.stair_waist` | Chiều dày bản thang và chiếu nghỉ | 120 mm | 100 mm – 180 mm | 50 mm – 500 mm (giới hạn lệnh) |
| Kiến trúc 3D | `arch.stair_gap` | Khe giữa hai vế thang chữ U | 100 mm | 50 mm – 300 mm | 25 mm – 600 mm |
| Kiến trúc 3D | `arch.stair_top_ledge` | Đoạn bậc trên cùng chạy lên sàn trên | 100 mm | 50 mm – 200 mm | 25 mm – 400 mm |
| Kiến trúc 3D | `arch.stair_rail_height` | Chiều cao tay vịn thang | 900 mm | 900 mm – 1100 mm | 450 mm – 2200 mm |
| Kiến trúc 3D | `arch.stair_rail_size` | Tiết diện tay vịn thang | 50 mm | 40 mm – 60 mm | 20 mm – 120 mm |
| Kiến trúc 3D | `arch.stair_post_size` | Tiết diện trụ lan can thang | 50 mm | 40 mm – 60 mm | 20 mm – 120 mm |
| Kiến trúc 3D | `arch.stair_post_spacing` | Khoảng cách trụ lan can thang (lớn nhất) | 1500 mm | 1000 mm – 2000 mm | 500 mm – 4000 mm |
| Kiến trúc 3D | `arch.stair_step_rule_warn_min` | Cảnh báo khi 2 × cao bậc + rộng bậc dưới | 550 mm | 540 mm – 600 mm | 270 mm – 1200 mm |
| Kiến trúc 3D | `arch.stair_step_rule_warn_max` | Cảnh báo khi 2 × cao bậc + rộng bậc trên | 700 mm | 650 mm – 720 mm | 325 mm – 1440 mm |
| Kiến trúc 3D | `arch.stair_step_rule_comfort_min` | Bước chân thoải mái, cận dưới (ghi trong cảnh báo) | 600 mm | 580 mm – 620 mm | 290 mm – 1240 mm |
| Kiến trúc 3D | `arch.stair_step_rule_comfort_max` | Bước chân thoải mái, cận trên (ghi trong cảnh báo) | 650 mm | 630 mm – 660 mm | 315 mm – 1320 mm |
| Kiến trúc 3D | `arch.stair_max_risers` | Số bậc một vế quá thì cảnh báo | 18 | 15 – 20 | 8 – 40 |
| Kiến trúc 3D | `arch.railing_height` | Chiều cao lan can | 1100 mm | 900 mm – 1200 mm | 300 mm – 3000 mm (giới hạn lệnh) |
| Kiến trúc 3D | `arch.railing_post_spacing` | Khoảng cách trụ lan can | 1500 mm | 1000 mm – 2000 mm | 200 mm – 6000 mm (giới hạn lệnh) |
| Kiến trúc 3D | `arch.railing_rail_size` | Tiết diện tay vịn / thanh ngang | 50 mm | 40 mm – 60 mm | 20 mm – 120 mm |
| Kiến trúc 3D | `arch.railing_post_size` | Tiết diện trụ lan can | 50 mm | 40 mm – 80 mm | 20 mm – 160 mm |
| Kiến trúc 3D | `arch.railing_bar_size` | Tiết diện song lan can | 20 mm | 12 mm – 25 mm | 6 mm – 50 mm |
| Kiến trúc 3D | `arch.railing_bottom_gap` | Khe dưới lan can (từ sàn) | 100 mm | 50 mm – 100 mm | 25 mm – 200 mm |
| Kiến trúc 3D | `arch.railing_panel_thickness` | Chiều dày tấm lan can (kính) | 20 mm | 10 mm – 30 mm | 5 mm – 60 mm |
| Kiến trúc 3D | `arch.roof_flat_thickness` | Chiều dày mái bằng | 150 mm | 100 mm – 200 mm | 30 mm – 1000 mm (giới hạn lệnh) |
| Kiến trúc 3D | `arch.roof_sloped_thickness` | Chiều dày bản mái dốc | 120 mm | 80 mm – 150 mm | 30 mm – 1000 mm (giới hạn lệnh) |
| Kiến trúc 3D | `arch.roof_slope` | Độ dốc mái | 30° | 15° – 45° | 5° – 60° (giới hạn lệnh) |
| Kiến trúc 3D | `arch.roof_overhang` | Chiều dài mái chìa | 600 mm | 300 mm – 1000 mm | 150 mm – 2000 mm |
| Kiến trúc 3D | `arch.beam_width` | Bề rộng dầm | 220 mm | 200 mm – 400 mm | 100 mm – 800 mm |
| Kiến trúc 3D | `arch.beam_height` | Chiều cao dầm | 400 mm | 300 mm – 800 mm | 150 mm – 1600 mm |
| Kiến trúc 3D | `arch.trace_wall_thickness` | Dày tường khi vẽ lại từ ảnh (ảnh không cho thấy) | 200 mm | 100 mm – 400 mm | 50 mm – 800 mm |

## 4. Quyết định tự chọn (gom)

**I1 (bộ chuẩn học số):**

- Lệnh riêng `company_numbers` cho mọi gói, cùng kho với `company_standard` (H4).
- Đọc PDF:
  - bằng bộ đọc nhỏ trong plugin, không thêm thư viện;
  - trang scan thì dựng ảnh, tối đa 5 trang.
- Số đọc từ ảnh không tự tích. Nhập file thì hiện thẻ duyệt, không lưu thẳng; số của lệnh ngoài gói / chế độ giữ chờ duyệt (sửa KTI-02). Sửa một số qua chat cũng qua thẻ.
- Ô "Dùng bộ này ngay sau khi lưu" bật sẵn.
- Bộ đang chọn bị xóa / hỏng thì dùng mặc định.
- Trang Word đếm theo ngắt trang đã lưu; ngắt trang tay ngay trước dấu ngắt đã lưu chỉ tính một lần (sửa KTI-20).
- Lớp bảo vệ móng hiện ở cả gói 2D và 3D.

**Test & sửa I1:**

- Số ngoài khoảng hợp lý: khách vẫn tích được, nhưng không vượt giới hạn cứng.
- "Khách gõ" được kiểm với 20 tin gần nhất.
- `from_image` *(đổi ở sửa KTI-11)*: kèm file thì file đó phải đã đọc (`read_document`) và trang là trang scan của nó (plugin điền trang); không kèm file thì chỉ nhận khi đoạn chat có ảnh khách gửi, ghi "ảnh gửi trong chat".
- Giới hạn giải nén: từ chối cả file; tính tổng cả tài liệu, ảnh trong PDF không giải nén (sửa KTI-07).
- Tên bộ đang dùng gửi kèm mỗi tin, không ở khởi động sẵn.
- Mỗi lệnh chụp bộ một lần (`CompanyNumbers.Pin`).

**I2 (gom số kiến trúc):**

- 4 test trợ lý đọc file C# qua `withArchNumbers`, phép so sánh giữ nguyên.
- Gom bề rộng cửa thư viện block và ngưỡng cảnh báo cầu thang.

**Test & sửa I2:**

- Danh mục chỉ đọc.
- Tên hiển thị dịch lúc đọc (`ShownName`); khóa lưu giữ tiếng Việt.
- `ArchNumbers.cs` được gọi `Tr` (chỉ tên hiển thị).

**I3 (số kiến trúc theo bộ + kế hoạch thông số):**

- `batch_execute` *(đổi ở sửa KTI, nghi vấn 1)*: gộp `numbers_used` (mỗi mã một dòng), `defaults_left_out`, `plan_mismatch` của các lệnh con có ghi bản vẽ; mỗi lệnh con đọc số theo bộ của chính nó; câu nhắc như lệnh đơn.
- Chỉ nhắc với số có tham số lệnh.
- Nguồn do plugin dựng từ dữ liệu cho **mọi** loại *(đổi ở sửa KTI-03)*: 2 / 3 / 5 theo mã; 1 chỉ khi câu có trong tin khách; 4 mẫu cố định + tên đối tượng / layer; 6 nhãn cố định. Chữ Claude viết thành "ghi chú của Claude".
- Trường `source` đổi tên thành `source_note`.
- `parameter_plan` nạp khi cần.
- Không chặn cứng *(đã thay ở I4 theo chốt 02/12 ~17h20, mục 1 điểm 3)*: Claude quên kế hoạch thì plugin tự hiện thẻ, khách duyệt / sửa xong mới vẽ; sau khi duyệt, lệnh chạy đúng số trên thẻ (chiều cao tầng sàn-tới-sàn là mục riêng `arch.storey_height`: lệnh dùng `storey_height` thì thẻ hiện và ép chiều cao tầng, tường = tầng − sàn; số trên thẻ không dựng được cùng nhau thì lệnh báo để khách sửa trên thẻ, không ép vòng: KTJ-03, KTJ-12).
- *(KTJ-19, KTJ-21)* Chiều cao tầng học / lưu vào bộ chuẩn (`arch.storey_height`) được lệnh dựng 3D dùng khi lệnh không đưa cả chiều cao tầng lẫn chiều cao tường: tầng cách nhau đúng số đó, tường = tầng − sàn. **(1)** Lệnh có chiều cao tường (khách / Claude / thẻ) mà không có chiều cao tầng thì không lấy chiều cao tầng của bộ: tầng = tường + sàn như cũ (không hở / chồng dưới sàn tầng trên). Chiều cao tường / tầng trên thẻ kế hoạch đã duyệt (khách sửa hoặc Claude đề xuất) tính như lệnh có đưa số đó (KTJ-24). **(2)** Bộ có cả hai mà tường + sàn ≠ tầng thì ưu tiên chiều cao tầng (tường = tầng − sàn) và kết quả lệnh ghi rõ ("bộ chuẩn có chiều cao tường 3000 mm khác tầng − sàn = 3480 mm; đã dựng tường 3480 mm"). Số trên thẻ / lệnh không dựng được cùng nhau thì lệnh báo khách sửa (không ép vòng). Bộ chuẩn lưu trước KTJ-12, "chiều cao tầng" đã nằm ở `arch.wall_height`: giữ cách hiểu cũ (là chiều cao tường).
- *(KTJ-13, KTJ-20)* Plugin nhận "số khách đã nói" theo tên gọi của mục (tên mục, tên ngắn quen dùng, cả tiếng Anh) đứng trước số trong cùng vế câu. Nhóm kiến trúc 3D có danh sách tên ngắn; nhóm thép / ống / hạ tầng chỉ nhận theo tên gọi đã liệt kê (tên mục): khách nói cách khác thì thẻ vẫn hỏi, nguồn ghi "Claude truyền vào lệnh (khách có thể đã nói)".
- *(KTJ-22)* Khách nói "tỉ lệ 1:500" mà không nói trắc dọc / trắc ngang thì tính là tỉ lệ mặt bằng tuyến; "đồng mức 0,5 m" tính cho cả ba khoảng cao đều (1:500, 1:1000, 1:2000).
- *(KTJ-23)* Chữ "a" đứng riêng trước số luôn bỏ qua khi tìm tên mục ("Ø6a150"); số có dấu hiệu "sai / nhầm / không phải / thay vì…" trong vế câu không tính là khách đưa (thẻ vẫn hỏi).

**Test & sửa I3:**

- Macro lưu số đã dùng (`_numbers`), phát lại đúng như lúc ghi; nguồn là loại riêng "số lúc ghi macro" (sửa KTI-35); `_numbers` / `_ucs` chỉ nhận khi đang phát lại macro (sửa KTI-10).
- Bảng kế hoạch giữ theo đoạn chat, một lượt sau thẻ.
- Block cửa đặt tên theo cỡ, không định nghĩa lại (mục 1 điểm 4).

**Test tổng thể đợt I:**

- Mã của mọi skill đang có thêm vào danh sách skill đã phát hành (`SkillSync.KnownShipped`) ngay, kèm test, không đợi lúc phát
  hành. Thêm 13 mã: các skill H6 / H7 / H8 và bản I3 sửa.

**Sửa sau kiểm tra độc lập (KTI, bàn giao `docs/ban-giao/nang-cap-i-sua-kti-{a,b,c}.md`):**

- Phần A (đọc tài liệu): file hỏng / có mật khẩu / có DTD báo lỗi cho khách ngay trong `DocumentText`, không sửa phân loại lỗi
  chung. Excel: phần trăm "2%", ngày dd/MM/yyyy. Trang chữ rác (font cũ) coi là trang scan, không thử giải mã font.
- Phần A: giới hạn cứng của số đếm làm tròn thành số nguyên (số bậc 8 – 40). Thẻ duyệt: đơn vị dễ đọc (°, × đường kính thép
  (d), × đường kính ống), ô số dùng dấu chấm như số trên thẻ, vẫn nhận "2,5". Chữ tiếng Việt của `CompanyNumbers.cs` gửi Claude
  được đánh dấu `vi-data` và có test quét; "ảnh gửi trong chat" trên thẻ đi qua bản dịch.
- Phần B (bảng Thông số): danh sách chữ "giống nguồn tài liệu" cố ý rộng (mất ghi chú vô hại hơn để lọt nguồn giả). Ô ⚙ tắt
  mà Claude vẫn gửi bảng thì thẻ vẫn hiện. Loại 1 không đối chiếu được thì bỏ hẳn chữ Claude viết.
- Phần C (bộ chuẩn): số ngoài gói khi nhập **giữ ở trạng thái chờ**, chỉ dùng sau khi khách duyệt bằng `review_pending` (không
  tự hiện thẻ khi đổi chế độ). Lệch đơn vị / mâu thuẫn giữa các số: bỏ tích + báo, không chặn. Số "đọc từ ảnh" không có file là
  "ảnh gửi trong chat". Thêm `delete` cho `company_numbers` (mọi gói, thẻ xác nhận). Nhập đè giữ phần bản vẽ khi file chỉ có số.

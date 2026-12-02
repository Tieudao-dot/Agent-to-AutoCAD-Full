# Bàn giao: Test & sửa đợt I1 — bộ chuẩn công ty học số từ tài liệu (02/12/2026)

- **Người rà:** thread `session_01D56HmFAo4dZ7c8sbeNB9eh`.
- **Nhánh:** `full/nang-cap-i1-test`, tách từ `full/nang-cap-i1` @ `93ad903`, gộp thêm `ad05aac` (người viết đẩy sau).
- **Người viết:** thread đợt F2. Bàn giao người viết: `docs/ban-giao/nang-cap-i1.md`.
- **Thử tay:** `docs/checklist-dot-i1.md`, thêm mục F.

**Kết luận:** khi chưa chọn bộ, mọi lệnh H6 / H7 / H8 cho kết quả y như trước: test của người viết so từng số với số đã duyệt, test vẫn
xanh. Đã sửa 8 lỗi, mỗi lỗi có test; 3 lỗi nặng: số lưu vượt xa làm lệnh hỏng, đề xuất "khách gõ" không bị kiểm, file nén nở quá lớn.

## 1. Lỗi đã sửa

| # | Mức | Lỗi | Sửa | Test (`NangCapI1TestTests`) |
| --- | --- | --- | --- | --- |
| I1T-01 | nặng | **Plugin không chặn số vượt xa khoảng.** Số khách tích / gõ / sửa tay trong file chỉ bị loại khi âm hoặc không phải số. "Đường cái cứ 0,4 đường" làm tròn thành 0 → chia cho 0; tỉ lệ đứng 0,3 → 1:0; khoảng cao đều 0,0001 m → lệnh báo hàng triệu đường; cây thép 1 mm… | Mỗi mục có **giới hạn cứng** = nửa cận dưới – gấp đôi cận trên của khoảng hợp lý (`I1Numbers.HardLimitFactor` = 2), mục số nguyên không dưới 1. Ngoài giới hạn: thẻ báo đỏ và chặn nút Lưu; `Save` từ chối lại lần nữa, báo khách và Claude số nào không lưu; lệnh đọc số (`Value` / `Source` / `UsedNote` / `show`) bỏ qua số đó, dùng mặc định. Trong giới hạn mà ngoài khoảng hợp lý: vẫn như người viết làm (đỏ, không tự tích, khách tích được). | `I1T01_a_number_beyond_the_hard_limits_is_never_used…`, `I1T01_the_card_refuses_to_save…` |
| I1T-02 | nặng | **Đề xuất "khách gõ" (`from_user`) không bị kiểm.** Không kiểm câu gốc, được **tích sẵn**, thẻ ghi "Cậu gõ". Một tài liệu (hay Claude đọc nhầm) có thể đưa số vào thẻ trông như chính khách gõ. | Khung chat ghi lại 20 tin khách gửi gần nhất (`CompanyNumbers.NoteUserMessage`, bỏ các dòng "[…]" plugin tự gửi). Đề xuất `from_user` chỉ nhận khi câu gốc có trong một tin đó. Mô tả lệnh của trợ lý nói rõ. | `I1T02_a_number_said_to_be_typed_by_the_user_must_quote_the_users_own_message` |
| I1T-03 | vừa | **Claude không biết bộ nào đang dùng** khi chưa gọi lệnh: mô tả lệnh vẫn ghi số mặc định (30d, 25 mm…), Claude dễ nói số cũ. Thứ tự với tham số `company` (H4) chưa ghi. | Người viết cũng làm phần này song song (`ad05aac`: tên bộ trong mỗi tin, mô tả lệnh nói số theo bộ). Khi gộp, lấy bản của người viết, bỏ dòng trùng. Phần của người rà: prompt chung ghi tham số `company` chỉ chọn layer / kiểu chữ, số luôn theo bộ đang dùng; test kiểm tên bộ chỉ gửi một lần. | `I1T03_every_message_tells_claude_the_standard_in_use` + test trợ lý mới trong `nangcapi1.test.ts` |
| I1T-04 | vừa | **Danh mục đổi được lúc chạy.** `NumberItem` có trường public ghi được (`Default`, `Min`…); `Items` ép về `List` là thêm / xóa được. Một chỗ code lỡ gán là đổi số mặc định cho cả phiên (cùng loại I2T-01). | Mục bị khóa khi `Register` (setter báo lỗi; `Tools` trả bản sao). `Items` chỉ đọc. Trước khi đăng ký vẫn gán tự do (I3 thêm nhóm 3D theo cách đó). | `I1T04_a_registered_item_and_the_catalog_cannot_change…` |
| I1T-05 | nhẹ | **Thẻ tiếng Anh còn chữ Việt:** dòng "Đang dùng" ghi "mặc định plugin" / "bộ chuẩn …" nguyên văn; lời nhắc "Dòng … có số không đọc được" dùng tên tiếng Việt. | Hàng có thêm `CurrentStandard`; thẻ hiện qua `Tr`, có tiếng Anh. Tên dòng theo ngôn ngữ. Chữ gửi Claude giữ tiếng Việt. | `I1T05_the_card_shows_its_sources_in_the_palette_language` |
| I1T-06 | nhẹ | **Nhập file trùng tên bộ làm mất số của gói khác:** số trong file thuộc lệnh ngoài gói máy (vd cỡ ống trên máy 2D) bị bỏ khi bộ cùng tên đã có. Nhập vào bộ mới thì giữ. | Giữ các số đó khi bộ hiện có chưa có số cùng mã. | `I1T06_importing_over_a_standard_keeps_the_files_numbers_of_other_plans` |
| I1T-07 | nặng | **File nén nở quá lớn:** `.docx` / `.xlsx` / luồng PDF nén có thể nhỏ trên đĩa (dưới 30 MB) mà giải nén ra hàng GB, làm AutoCAD hết bộ nhớ. | Mỗi phần của tài liệu giải nén tối đa `I1Numbers.MaxUnpackedMb` = 200 MB; quá thì từ chối rõ ràng, Claude nhờ khách gửi phần có số. | `I1T07_a_document_that_unpacks_too_far_is_refused…` |
| I1T-08 | vừa | **Một lệnh có thể đọc hai bộ.** Số đọc lại từ biến tĩnh `_active` mỗi lần lấy; dòng "theo bộ chuẩn …" tính **sau** khi lệnh chạy xong, ở luồng khác. Khách bấm Lưu / đổi bộ ở ⚙ đúng lúc lệnh đang chạy (lệnh dài, `batch_files` mở bản vẽ khác) thì có thể nửa số cũ nửa số mới, hoặc ghi sai tên bộ. | `CompanyNumbers.Pin()`: chụp bộ đang dùng **một lần ở đầu mỗi lệnh** (theo luồng chạy lệnh). Mọi số và dòng ghi nguồn của lệnh đó đọc từ bản chụp. Bộ dispatcher bọc mọi lệnh trong `Pin()`, kể cả dòng ghi chú. | `I1T08_one_tool_call_reads_one_standard_even_if_the_user_picks_another_meanwhile` |

Đổi 1 test cũ: `The_tool_is_wired…` tìm lời gọi `Save(…)` nay có thêm tham số `refused`. Phép kiểm giữ nguyên.

## 2. Đã soát theo 10 điểm

1. **Không chọn bộ = kết quả cũ:** đúng.
   - Test người viết so từng số với `f94e2e2`.
   - Số đọc lúc gọi, không sửa biến tĩnh. Bộ dùng tạm `Use()` trả lại khi xong.
   - `H6Numbers.ForDrawing` (đổi `UnitsPerMetre`) có từ H6, vẫn trả lại sau mỗi lệnh.
   - Bộ đang chọn áp cho mọi bản vẽ; đổi bộ đi qua `MainThread.Post` nên không đổi giữa một lệnh đang chạy.
2. **Chữ tài liệu là dữ liệu:**
   - Claude không có hành động lưu; chỉ nút Lưu trên thẻ mới lưu.
   - Câu gốc kiểm với chữ của file.
   - Hai lối tắt: `from_user` (đã sửa, I1T-02) và `from_image`. Số đọc từ ảnh không tự tích, ghi "đọc từ ảnh, kiểm kỹ"; giữ như người viết.
   - Plugin tự chặn số vượt giới hạn (I1T-01).
3. **Đơn vị:**
   - Đổi được cm / m / km / ‰ / tỉ số / 1:n; số mm cho mục tính theo d bị từ chối; "1,5" = "1.5".
   - Thẻ hiện số gốc → số đã đổi.
   - Dốc ống theo 5 cỡ, mỗi cỡ một dòng.
4. **Đọc tài liệu:**
   - Đường dẫn qua `CheckPathAllowed`. File lớn nhất 30 MB. PDF có mật khẩu và `.doc` cũ bị từ chối (test người viết).
   - PDF scan thành ảnh, tối đa 5 trang. Thêm giới hạn giải nén (I1T-07).
5. **H4 cũ / giới hạn / xuất nhập:**
   - `standard.json` không có `numbers` mở được.
   - Dùng chung 20 bộ.
   - Xuất qua thẻ ghi đè; nhập qua thẻ duyệt (I1T-06 sửa một chỗ mất số).
   - "Quay về mặc định" ghi `active.json` rỗng.
6. **Gói:** lọc theo gói hiệu lực của lượt (`ChatController.Plan` tính cả chế độ 2D / 3D của máy Full). Số gói khác giữ trong bộ, không hiện.
7. **Bộ đang chọn so với `company`:** hai việc tách nhau, nay ghi trong prompt. Tên bộ có trong kết quả (`company_numbers` note) và mỗi tin (I1T-03).
8. **Nguồn cho I3:** `CompanyNumbers.Source(code)` trả số, đơn vị, loại nguồn, tên bộ, file, trang, câu gốc, đọc từ ảnh, khách sửa. Đủ cho "kế hoạch thông số + nguồn". Ghi chú cho I3 ở mục 6.
9. **Chữ:** thẻ / ⚙ qua `Tr` (sửa I1T-05). Câu gốc giữ nguyên văn. Chữ vẽ vào bản vẽ và Excel không đổi (lệnh H6 / H7 / H8 chỉ đổi số).
10. **56 mục:**
    - mã không trùng, mặc định nằm trong khoảng (`Register` tự kiểm);
    - không mục nào thuộc nhóm "không cho khách đổi" (giới hạn kỹ thuật, đường kính thép tiêu chuẩn, layer, gói, kích hoạt vẫn là hằng);
    - các giới hạn cũ của H6 (`MaxStakes`, `MaxLevels`…) vẫn là biến tĩnh sửa được từ H6, khách không chạm tới được; ghi lại, không sửa ở đây.

## 2b. Bộ đang chọn trong biến tĩnh (luồng chính hỏi cho I3)

- **(a) Chụp một lần hay đọc lại:** trước khi sửa, đọc lại mỗi lần lấy số (I1T-08). Nay dispatcher gọi `CompanyNumbers.Pin()` ở đầu
  mỗi lệnh: cả lệnh dùng một bộ, kể cả dòng "theo bộ chuẩn …". Đổi bộ lúc lệnh đang chạy thì có hiệu lực từ lệnh sau.
- **(b) Hai bản vẽ, lệnh nền, khởi động sẵn:**
  - bộ đang chọn là của **máy** (ghi `chuan-cong-ty\active.json`), dùng cho mọi bản vẽ, như người viết thiết kế (đề xuất đợt I: chọn
    bộ ở ⚙);
  - mọi lệnh chạy trên luồng chính AutoCAD, mỗi lệnh có bản chụp riêng;
  - `batch_files` (mở nhiều bản vẽ) nằm trong một lệnh nên dùng một bộ suốt lượt;
  - khởi động sẵn trợ lý không đọc số;
  - không lẫn bộ.
- **(c) Test song song:**
  - mọi test đổi bộ nằm trong collection `H6Numbers` (`DisableParallelization`), xUnit chạy riêng, không song song với test nào;
  - test H7 / H8 chỉ đọc số mặc định nên không giẫm nhau;
  - `Pin()` theo luồng, nên luồng khác không bị ghim theo (có test).
- **(d) Cách đọc chuẩn cho I3:**
  - đổi hằng `ArchNumbers.X` thành thuộc tính `=> CompanyNumbers.Value("arch.x")`, như `H8Numbers`;
  - không cần truyền bản chụp xuống: dispatcher đã ghim bộ cho cả lệnh;
  - không tự sửa biến tĩnh, không cache số ra biến tĩnh khác;
  - code chạy ngoài dispatcher mà cần một bộ cố định (SelfTest, test) dùng `using (CompanyNumbers.Use(bộ))`;
  - nguồn từng số: `CompanyNumbers.Source(mã)`.
- **Chặn lúc đọc:** `Value` / `Source` / `UsedNote` / `show` chỉ dùng số trong giới hạn cứng (I1T-01). Số vượt giới hạn trong file
  nhập hoặc file sửa tay không bao giờ tới lệnh: lệnh dùng mặc định.

## 3. Con số chờ chủ dự án duyệt

**Mới (Test & sửa I1):**

| Số | Dùng ở đâu | Khách thấy gì | Vì sao đề xuất |
| --- | --- | --- | --- |
| Giới hạn cứng = nửa cận dưới – gấp đôi cận trên của khoảng hợp lý (`HardLimitFactor` 2) | Mỗi mục, cột cuối bảng dưới | Số ngoài giới hạn: thẻ chặn Lưu, lệnh giữ mặc định | Đủ rộng cho quy định riêng của công ty, vẫn chặn số gõ nhầm làm lệnh hỏng |
| 200 MB (`MaxUnpackedMb`) | Mỗi phần tài liệu sau khi giải nén | File quá: Claude nhờ gửi trang có số | File quy định thật chỉ vài MB chữ; 200 MB vẫn an toàn bộ nhớ |
| 20 tin (`KeptUserMessages`) | Số tin khách gửi gần nhất dùng để kiểm "khách gõ" | Khách gõ số rồi chat thêm hơn 20 tin mới bảo lưu: Claude nhờ gõ lại | Đủ cho một cuộc trao đổi; số kỹ thuật bên trong, ghi để biết |

**Khoảng hợp lý của 56 mục** (người viết đề xuất, người rà giữ nguyên) và giới hạn cứng mới:

| Nhóm | Mã | Mục | Mặc định | Khoảng hợp lý (tô đỏ, không tự tích) | Giới hạn cứng mới (không lưu, lệnh giữ mặc định) |
| --- | --- | --- | --- | --- | --- |
| Kết cấu | `s.cover_slab` | Lớp bê tông bảo vệ sàn | 20 mm | 10 mm – 50 mm | 5 mm – 100 mm |
| Kết cấu | `s.cover_beam` | Lớp bê tông bảo vệ dầm | 25 mm | 15 mm – 60 mm | 7,5 mm – 120 mm |
| Kết cấu | `s.cover_column` | Lớp bê tông bảo vệ cột | 25 mm | 15 mm – 60 mm | 7,5 mm – 120 mm |
| Kết cấu | `s.cover_footing_lean` | Lớp bảo vệ móng có bê tông lót | 40 mm | 25 mm – 100 mm | 12,5 mm – 200 mm |
| Kết cấu | `s.cover_footing_nolean` | Lớp bảo vệ móng không có bê tông lót | 70 mm | 40 mm – 150 mm | 20 mm – 300 mm |
| Kết cấu | `s.anchor` | Chiều dài neo thép | 30d | 15d – 80d | 7,5d – 160d |
| Kết cấu | `s.lap_beam_slab` | Nối chồng thép dầm, sàn | 40d | 20d – 80d | 10d – 160d |
| Kết cấu | `s.lap_column` | Nối chồng thép cột | 35d | 20d – 80d | 10d – 160d |
| Kết cấu | `s.ribbed_bend` | Đoạn bẻ L thép gân | 10d | 4d – 20d | 2d – 40d |
| Kết cấu | `s.plain_hook` | Móc 180° thép trơn (cộng vào chiều dài) | 6,25d | 3d – 15d | 1,5d – 30d |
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
| Ống MEP | `m.drain_slope` | Độ dốc ống thoát mặc định | 2 % | 0,3 % – 10 % | 0,15 % – 20 % |
| Ống MEP | `m.min_slope_50` | Độ dốc nhỏ nhất ống thoát D50–D90 | 2,5 % | 0,3 % – 10 % | 0,15 % – 20 % |
| Ống MEP | `m.min_slope_100` | Độ dốc nhỏ nhất ống thoát D100–D110 | 1,2 % | 0,3 % – 10 % | 0,15 % – 20 % |
| Ống MEP | `m.min_slope_125` | Độ dốc nhỏ nhất ống thoát D125 | 1 % | 0,3 % – 10 % | 0,15 % – 20 % |
| Ống MEP | `m.min_slope_150` | Độ dốc nhỏ nhất ống thoát D150 | 0,7 % | 0,3 % – 10 % | 0,15 % – 20 % |
| Ống MEP | `m.min_slope_200` | Độ dốc nhỏ nhất ống thoát D200 trở lên | 0,5 % | 0,3 % – 10 % | 0,15 % – 20 % |
| Ống MEP | `m.size_supply_branch` | Ống cấp nhánh mặc định | 25 mm | 15 mm – 63 mm | 7,5 mm – 126 mm |
| Ống MEP | `m.size_supply_main` | Ống cấp chính mặc định | 32 mm | 20 mm – 110 mm | 10 mm – 220 mm |
| Ống MEP | `m.size_drain_floor` | Ống thoát sàn mặc định | 60 mm | 40 mm – 125 mm | 20 mm – 250 mm |
| Ống MEP | `m.size_drain_wc` | Ống thoát xí / ống đứng mặc định | 110 mm | 75 mm – 160 mm | 37,5 mm – 320 mm |
| Ống MEP | `m.size_vent` | Ống thông hơi mặc định | 60 mm | 40 mm – 125 mm | 20 mm – 250 mm |
| Ống MEP | `m.top_below_beam` | Đỉnh ống cách đáy dầm | 100 mm | 0 mm – 1000 mm | 0 mm – 2000 mm |
| Ống MEP | `m.top_below_slab` | Đỉnh ống cách đáy sàn (không có dầm) | 300 mm | 0 mm – 1500 mm | 0 mm – 3000 mm |
| Ống MEP | `m.pipe_bend` | Bán kính co ống tròn | 1,5 × | 1 × – 5 × | 0,5 × – 10 × |
| Ống MEP | `m.duct_bend` | Bán kính co ống gió | 1 × | 0,5 × – 3 × | 0,25 × – 6 × |
| Ống MEP | `m.clearance` | Khoảng hở tối thiểu khi soát va chạm | 50 mm | 0 mm – 500 mm | 0 mm – 1000 mm |
| Hạ tầng | `t.profile_scale_h` | Tỉ lệ ngang trắc dọc | 1:1000 | 1:100 – 1:10000 | 1:50 – 1:20000 |
| Hạ tầng | `t.profile_scale_v` | Tỉ lệ đứng trắc dọc | 1:100 | 1:10 – 1:2000 | 1:5 – 1:4000 |
| Hạ tầng | `t.cross_scale` | Tỉ lệ trắc ngang | 1:200 | 1:50 – 1:1000 | 1:25 – 1:2000 |
| Hạ tầng | `t.plan_scale` | Tỉ lệ in mặt bằng tuyến | 1:500 | 1:100 – 1:5000 | 1:50 – 1:10000 |
| Hạ tầng | `t.datum_margin` | Mức so sánh thấp hơn cao độ nhỏ nhất | 2 m | 0,5 m – 10 m | 0,25 m – 20 m |
| Hạ tầng | `t.stake_detail` | Khoảng cọc chi tiết | 20 m | 5 m – 100 m | 2,5 m – 200 m |
| Hạ tầng | `t.plan_tick` | Vạch lý trình mặt bằng | 50 m | 10 m – 200 m | 5 m – 400 m |
| Hạ tầng | `t.cross_half_width` | Bề rộng trắc ngang mỗi bên | 15 m | 2 m – 100 m | 1 m – 200 m |
| Hạ tầng | `t.contour_500` | Khoảng cao đều 1:500 | 0,5 m | 0,1 m – 5 m | 0,05 m – 10 m |
| Hạ tầng | `t.contour_1000` | Khoảng cao đều 1:1000 | 1 m | 0,2 m – 10 m | 0,1 m – 20 m |
| Hạ tầng | `t.contour_2000` | Khoảng cao đều 1:2000 | 1 m | 0,25 m – 10 m | 0,125 m – 20 m |
| Hạ tầng | `t.major_every` | Cứ mấy đường đồng mức có một đường cái | 5 | 2 – 10 | 1 – 20 |
| Hạ tầng | `t.text_mm` | Cỡ chữ trên giấy (hạ tầng) | 2,5 mm | 1,5 mm – 7 mm | 0,75 mm – 14 mm |

Số thường của người viết (60 000 ký tự, 60 trang, 30 MB, 10 ký tự, 5 trang scan, 200 dòng): giữ nguyên, xem `nang-cap-i1.md` §5.

## 4. Quyết định tự chọn

| Tình huống | Đã chọn | Muốn đổi thì |
| --- | --- | --- |
| Số ngoài khoảng hợp lý | Giữ cách người viết: đỏ, không tự tích, khách tích được; thêm giới hạn cứng không vượt được | Chặn cứng ngay ở khoảng hợp lý |
| Kiểm "khách gõ" | Đối chiếu 20 tin khách gửi gần nhất trong phiên AutoCAD (mở lại AutoCAD thì bắt đầu lại) | Lưu kèm đoạn chat |
| `from_image` | Giữ như người viết (không kiểm được với chữ; không tự tích, ghi "đọc từ ảnh") | Chỉ nhận khi file đã đọc có trang scan |
| Giới hạn giải nén | 200 MB mỗi phần, báo từ chối cả file | Bỏ qua phần lớn, đọc phần còn lại |
| Tên bộ trong tin gửi Claude | Gửi mỗi tin khi có bộ đang dùng; không thêm vào khởi động sẵn (đổi bộ không phải khởi động lại trợ lý) | |
| Biến giới hạn cho test (`DocumentText.TestUnpackLimit`) | `internal`, chỉ test đặt | |

## 5. Đã kiểm

- **Test sau lần sửa cuối:** lõi **1749 / 1749** (mới: 9 test của người rà); trợ lý **472 / 472**, `# fail 0` (mới: 1 test của người rà, 1 test của người viết ở `ad05aac`).
- **Build:** `net48` / `net8.0-windows` / `net10.0-windows` 0 lỗi (xóa `obj` / `bin` giữa các lần).
- **CI:** ghi ở mục 7.

## 6. Ghi chú cho I3

- **Mã:** I2 dùng `arch.*` (`ArchNumbers.Items`), I1 dùng `s.` / `m.` / `t.`. Khi đăng ký 40 số kiến trúc vào `NumberCatalog`, giữ mã `arch.*` của I2 (đã có test số trước = sau).
- **Đơn vị:** I2 dùng `mm`, `°`, `bậc`. `CompanyNumbers.Convert` / `Show` chưa có `°` và `bậc`: cần thêm (độ dốc mái "30°", "18 bậc"), nếu không thì mọi đề xuất số mái / bậc bị từ chối "unit cannot be turned".
- **Nhập cho `NumberItem`:** tên Việt / Anh có sẵn ở I2 (`Name` + bản dịch `LangEn`; `ShownName`). Khoảng `Min` / `Max` có sẵn. Giới hạn cứng tự tính.
- **Cách đọc số:** đổi hằng `ArchNumbers` thành thuộc tính đọc `CompanyNumbers.Value(mã)` như H8 (test I2 so số trước = sau vẫn chạy khi chưa chọn bộ). Kiểm 4 test trợ lý đọc dòng khai báo C# (`withArchNumbers`): khi hằng thành thuộc tính, các dòng `= ArchNumbers.X` có thể đổi dạng.
- **Lọc gói:** nhóm 3D kiến trúc thuộc gói 3D (`Tools` = `build_3d_from_plan`, `build_stair`…). Cửa thư viện block 2D (`insert_library_block`) thuộc gói 2D.
- **Kế hoạch thông số + nguồn:** đọc `CompanyNumbers.Source(code)` cho từng số của lệnh, ghi tên bộ, file, trang, câu gốc. Số mặc định có `Note` (tiêu chuẩn / lần duyệt).

## 7. CI

- **CI người viết:** run 46813694473 trên `93ad903`, kết quả luồng chính theo dõi.
- **CI nhánh rà, lượt 1:** run 46815643772 trên `4d011a9`, **xanh**.
- **CI nhánh rà, lượt 2:** run 46816634186 trên `ccc0c8f` (sau I1T-08), **xanh**. Log: `# pass 472` / `# fail 0`, lõi `Failed: 0, Passed: 1749`.
- Commit sau đó chỉ thêm dòng này.

## 8. Chưa kiểm được

- **AutoCAD thật:** thẻ duyệt (dòng đỏ, chặn Lưu), ⚙, dòng tên bộ trong tin gửi Claude. UI test WPF chỉ chạy trên CI Windows.
- **Tài liệu thật của khách:** PDF từ Word / phần mềm khác, PDF scan thật, Excel / Word thật (người viết cũng ghi).

# Bàn giao: sửa lỗi sau kiểm tra độc lập đợt I — phần I1 (02/12/2026)

- **Người sửa:** thread đợt F2 (`session_01D56HmFcYrzsme7GoBm8tNC`).
- **Nhánh:** `full/nang-cap-i-sua-kti-c`, tách từ `full/nang-cap-i3-test` @ `9776927`. Thread Test tổng thể đợt I gộp vào
  `full/nang-cap-i-tong-the` và chạy CI.
- Phần I1 của báo cáo `docs/ban-giao/kiem-tra-doc-lap-dot-i.md`: KTI-01, 02, 04, 11 → 16, 18, 22, 24 → 27, 29, 30, 34f / g / h, nghi vấn 5.
  Hai lỗi nặng đầu sửa ở commit `ab6c6df`, phần còn lại ở commit sau.

## 1. Lỗi đã sửa

| Mã | Lỗi | Sửa | Test (`NangCapISuaKtiCTests`) |
| --- | --- | --- | --- |
| KTI-01 | **Nhập bộ chỉ có số làm mất phần bản vẽ.** Nhập file bộ chuẩn chỉ có số đè lên bộ cùng tên đã học từ bản vẽ mẫu (H4) thì xóa sạch layer / kiểu chữ / khung tên / file mẫu của bộ đó, thẻ không báo. | `CompanyNumbers.Save`: phần bản vẽ chỉ lấy từ file khi **file có phần bản vẽ**. File chỉ có số thì giữ nguyên layer / kiểu chữ / khung tên của bộ, chỉ thêm các số được tích. Thẻ nhập nói rõ (qua `Tr`, có tiếng Anh): **đỏ** "Lưu sẽ thay layer / kiểu chữ / khung tên của bộ … bằng phần trong file" khi file có phần bản vẽ và bộ đã có, hoặc "File chỉ có số: layer / kiểu chữ / khung tên của bộ … giữ nguyên". Chiều ngược lại (file chỉ có layer, đè lên bộ đã có số): số của bộ giữ nguyên. | `Importing_numbers_only_keeps_the_layers…`, `Importing_layers_onto_a_standard_with_numbers_keeps_its_numbers…` |
| KTI-02 | **Số ngoài gói được dùng mà khách chưa thấy.** Nhập bộ trên máy gói 2D, hoặc máy Full ở chế độ 2D: số của lệnh ngoài gói (bậc thang, móng…) không hiện trên thẻ nhưng vẫn được lưu như số đã duyệt. Đổi sang chế độ "Cả hai" là dùng luôn. | Số không hiện trên thẻ được lưu với cờ **`pending`** (chưa duyệt): giữ trong bộ (máy khác của công ty có thể cần), **không lệnh nào dùng**. Áp dụng cho `Value`, `Source`, ghi chú "theo bộ chuẩn…", danh sách `show`, nguồn trên thẻ kế hoạch. Thẻ nhập ghi "Còn N số của lệnh ngoài gói / chế độ đang dùng: giữ lại nhưng chưa áp…". Hành động mới **`company_numbers {action: review_pending, name}`** hiện các số chờ duyệt lên thẻ khi máy / chế độ có lệnh đó. Lưu thì số được tích mới dùng; số không tích vẫn chờ. `show` nhắc Claude khi bộ còn số chờ duyệt. Cờ lưu trong `standard.json` (`"pending"`); file cũ không có cờ thì đọc như cũ. | `Numbers_of_tools_outside_the_plan_are_kept_unreviewed…`, `The_pending_flag_survives_saving…` |
| KTI-04 | Trang dài hơn 60 000 ký tự (Word lưu từ LibreOffice, sheet lớn, `.csv` dài) không bao giờ đọc được. | Trang dài được cắt thành nhiều phần, mỗi phần tối đa `PagePartChars` ký tự, cắt ở chỗ xuống dòng / dấu cách; nhãn "tr. 1 (phần 2/3)". Phần đầu luôn được gửi; "more" chỉ `from_page` + `from_part` mới (thêm vào lược đồ trợ lý). | `KTI04_a_page_longer_than_one_read_goes_in_parts` |
| KTI-11 | Số trang và file "đọc từ ảnh" do Claude ghi, không đối chiếu. | Chữ tài liệu giữ theo trang; plugin tự điền trang nơi tìm thấy câu gốc (giữ trang Claude ghi nếu câu gốc có ở trang đó). `from_image` có file: file phải đã `read_document` và trang phải là trang scan của file đó; không có file = ảnh khách gửi trong chat (ghi "ảnh gửi trong chat"). | `KTI11_the_page_is_where_the_quote_is…` |
| KTI-12 | Câu gốc so theo chuỗi con, nhận câu gốc chỉ là con số. | Câu gốc phải có chữ, tối thiểu `MinQuoteChars` ký tự, khớp trọn từ / trọn số (không lấy "15 mm" trong "115 mm"); dùng chung luật với "khách gõ". | `KTI12_a_quote_is_a_phrase…` |
| KTI-13 | Đơn vị không đối chiếu với câu gốc. | Plugin đọc đơn vị đứng sau số trong câu gốc (mm, cm, m, %, ‰, °, d…). Khác đơn vị đề xuất, hoặc đề xuất bỏ trống mà câu gốc không ghi đơn vị: không tự tích, thẻ báo "đơn vị cần kiểm". | `KTI13_the_unit_of_the_quote_is_compared…` |
| KTI-14 | Số có dấu ngăn nghìn / số 0 cuối không đề xuất được. | So theo giá trị: "1.200", "11.700", "1 200", "2,0", "1,50", "30,0", "1/1.000" đều nhận. | `KTI14_thousands_separators…` |
| KTI-15 | Thẻ làm tròn 3 số lẻ rồi coi là "khách sửa tay". | Thẻ gửi số gốc khi ô số còn đúng như lúc hiện; lõi chỉ coi là sửa khi số hiện ra khác. Nguồn file / trang giữ nguyên. | `KTI15_a_number_sent_back_as_the_card_shows_it…` |
| KTI-16 | Câu `company_numbers` trong kết quả kể cả số của lệnh ngoài gói / không liên quan. | Chỉ kể số **lệnh vừa chạy** đọc (`UsedNoteFor(tool)`); lệnh đã chạy được thì thuộc gói. | `KTI16_the_note_of_a_tool…` |
| KTI-18 | Máy gói 3D tạo được bộ số nhưng không xóa được. | `company_numbers {action: delete, name}` qua thẻ xác nhận, mọi gói; câu báo đầy 20 bộ nói cả cách này. | `KTI18_KTI30_every_plan_deletes…` |
| KTI-22 | `from_page` không áp cho ảnh trang scan. | Chỉ gửi ảnh các trang scan từ `from_page`; câu dặn nêu các trang scan chưa gửi. | `KTI22_KTI24_KTI34g…` |
| KTI-24 | Kiểm câu gốc chậm với tài liệu lớn; `propose` tự đọc file không giới hạn. | Khóa chữ của từng trang tính một lần khi đọc (`DocText`); `propose` đọc file mới cũng theo giới hạn 30 MB. 200 đề xuất × tài liệu lớn: dưới 5 giây trong test. | như trên |
| KTI-25 | Bấm Lưu không tích dòng nào vẫn tạo bộ rỗng và chọn dùng. | Bộ mới không có dòng nào được tích (và không phải nhập có phần bản vẽ / số chờ): không tạo, báo "chưa tích dòng nào". | `KTI25_saving_with_nothing_ticked…` |
| KTI-26 | Các số trong khoảng có thể mâu thuẫn nhau. | Thẻ kiểm: bậu + cửa sổ ≤ tường, cửa đi ≤ tường, tường mỏng nhất < dày nhất, cận cảnh báo bước chân theo thứ tự. Mâu thuẫn: không tự tích, thẻ báo. | `KTI26_numbers_that_do_not_fit_together…` |
| KTI-27 | `use` qua chat không để dấu trong khung chat. | Plugin tự thêm dòng "Claude đã chuyển sang bộ chuẩn …" / "… quay về số mặc định" vào khung chat và lịch sử. | `KTI27_a_change_of_standard…` |
| KTI-29 | Bộ nhập mang nguyên nguồn máy khác; "khách gõ" máy khác thành "khách gõ" ở máy này; chữ không giới hạn. | Số nhập ghi "nhập từ <file>, ngày" (lưu kèm, hiện trên thẻ); không bao giờ là "khách gõ" ở máy này; câu gốc / file / trang được cắt và bỏ ký tự điều khiển. | `KTI29_an_import_is_marked_imported…` |
| KTI-30 | Thẻ xóa không nói các số cũng mất. | Thẻ xóa (cả `company_standard` và `company_numbers`) ghi "và N số đã lưu". | `KTI18_KTI30_…` |
| KTI-34f | "D110", "Ø110", "DN110" cho cỡ ống bị từ chối. | Mục cỡ ống nhận D / Ø / DN là mm; mục tính theo bội d vẫn từ chối mm. | `KTI34f_a_pipe_size…` |
| KTI-34g | Bộ nhớ đệm chữ tài liệu không xét ngày sửa, không giới hạn. | Giữ theo đường dẫn + ngày sửa + cỡ file; tối đa `KeptDocuments` tài liệu, bỏ cái cũ nhất. | `KTI22_KTI24_KTI34g…` |
| KTI-34h | `import` đọc file không giới hạn. | Tối đa `MaxImportKb` KB. | `KTI34h_and_a_name…` |
| Nghi vấn 5 | Tên bộ đi vào câu dặn Claude và context. | Tên qua `ValidName` khi đặt / nhập (vốn đã cấm ký tự điều khiển, ngoặc kép); thêm: tên đọc từ `standard.json` (có thể bị sửa tay) được làm sạch (`CleanName`: bỏ ký tự điều khiển, xuống dòng, ngoặc kép, cắt 60 ký tự). | `KTI34h_and_a_name…` |

**Đã soát cùng lỗ:** "học từ tài liệu" và "sửa tay" (đề xuất `from_user`) đều qua `BuildReview`, vốn đã loại mã của lệnh ngoài gói
hiệu lực (kể cả máy Full ở chế độ 2D / 3D), nên không lưu được số khách chưa thấy. Đã thêm test cho cả hai đường
(`Learning_from_a_document_and_a_typed_number_cannot_save_a_number_outside_the_plan`).

## 2. Con số chờ chủ dự án duyệt

| Số | Giá trị đề xuất | Dùng ở đâu | Khách thấy gì |
| --- | --- | --- | --- |
| `I1Numbers.MinQuoteChars` | 4 ký tự, phải có chữ | câu gốc tài liệu, câu "khách gõ", nguồn "khách nói" | Claude phải trích cả cụm có chữ ("dầm 30 mm"), không chỉ con số |
| `I1Numbers.PagePartChars` | 30 000 ký tự | cắt trang quá dài khi đọc tài liệu | Trang rất dài được đọc thành nhiều phần |
| `I1Numbers.KeptDocuments` | 8 tài liệu | bộ nhớ chữ tài liệu để soát câu gốc | Đọc tài liệu thứ 9 thì tài liệu cũ nhất phải đọc lại |
| `I1Numbers.MaxImportKb` | 2 048 KB | `company_numbers import` | File lớn hơn bị từ chối (file bộ chuẩn thật chỉ vài chục KB) |

## 3. Quyết định tự chọn

- KTI-02: **giữ số ngoài gói ở trạng thái chờ duyệt** thay vì bỏ hẳn khi nhập. Lý do: máy 3D của cùng công ty vẫn cần số đó; giữ
  thì không mất dữ liệu, chờ duyệt thì không số nào được dùng khi khách chưa thấy. Đổi lại được: xóa cờ hoặc nhập lại file.
- KTI-02: duyệt số chờ bằng **hành động riêng `review_pending`** (dựng lại thẻ duyệt sẵn có), không tự hiện thẻ khi đổi chế độ.
  Đây là cách rẻ, không thêm luồng giao diện mới. Claude được nhắc qua kết quả `show`.
- KTI-13: lệch đơn vị **không chặn**, chỉ bỏ tích + báo (khách vẫn tích được nếu đúng). KTI-26 cũng vậy.
- KTI-11: số "đọc từ ảnh" không có file được nhận là ảnh khách gửi trong chat (không tự tích, ghi "ảnh gửi trong chat").
- KTI-18: thêm hành động `delete` vào `company_numbers` (một dòng trong lược đồ trợ lý `agent/src/tools/companyNumbers.ts`, cùng
  `from_part` của KTI-04 và `review_pending`); không đổi gì khác trong `agent/src`.
- KTI-01: nhập đè **luôn giữ số của bộ** khi file chỉ có layer (như trước); file có phần bản vẽ thì thay phần bản vẽ, thẻ báo đỏ
  trước khi Lưu (không hỏi thêm thẻ khác).

## 4. Test

- Lõi: 1803/1803 (`NangCapISuaKtiCTests`: 20 test). Trợ lý: 479, `# fail 0` (`nangcapi1.test.ts` thêm `review_pending`, `delete` vào danh sách hành động).
- Sửa test cũ theo luật mới: `NangCapI1Tests` (số đọc từ ảnh không có file = ảnh trong chat), `NangCapH4TestSuaTests` (thẻ xóa đếm số đã lưu).
- Build net48 / net8.0-windows / net10.0-windows: 0 lỗi.
- CI: chưa chạy riêng; thread Test tổng thể đợt I gộp và chạy CI.

## 5. Chưa kiểm

- Trên AutoCAD thật: thẻ nhập (dòng đỏ / xám mới), nhập trên máy gói 2D rồi đổi chế độ "Cả hai", `review_pending`, `delete`, dòng "Claude đã chuyển sang bộ…", đọc trang Word rất dài thành nhiều phần, ảnh trang scan theo `from_page`.
- File Word / PDF thật có "1.200 mm", "5‰", "D110".

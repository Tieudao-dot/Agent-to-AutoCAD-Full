# Bàn giao: Sửa KTI phần A (đọc tài liệu + tài liệu đợt I) và gộp hai nhánh sửa (02/12/2026)

*Thread Test tổng thể đợt I (`session_01D56HmFAo4dZ7c8sbeNB9eh`). Sửa ngay trên nhánh tích hợp `full/nang-cap-i-tong-the`
(từ `8034bcd`, gộp báo cáo kiểm tra độc lập `docs/ban-giao/kiem-tra-doc-lap-dot-i.md` @ `aad0f09`).*

## 1. Lỗi phần A (đọc tài liệu, `Core/DocumentText.cs`)

Test ở `plugin/ClaudeCAD.Core.Tests/NangCapISuaKtiATests.cs`.

| Mã | Mức | Cách sửa | Test |
| --- | --- | --- | --- |
| KTI-05 | nặng | Word đọc bằng vòng tự tiến (`more = x.Read()`): sau `ReadElementContentAsString()` không gọi `Read()` lần nữa, nên `<w:br/>`, `<w:tab/>`, chữ kế tiếp không bị nhảy. Cùng lỗi đã sửa ở `sharedStrings` và sheet Excel | `KTI05_word_keeps_the_text_right_after_a_run_s_text` |
| KTI-06 | nặng | Regex độ dài luồng PDF `/Length\s+(\d+)(?!\d)(?!\s+\d+\s+R)`: không lùi lấy một phần của "12 0 R"; độ dài gián tiếp thì tìm `endstream` như cũ | `KTI06_a_pdf_length_given_by_reference_is_read_as_text_not_a_scan` (12 / 345 / 6 0 R, ghi thẳng) |
| KTI-07 | nặng | Giới hạn giải nén 200 MB tính **tổng cả tài liệu** (`_unpacked`, đặt lại mỗi lần `Read`; mọi luồng Flate và mọi phần zip đều cộng vào). PDF không giải nén luồng `/Subtype /Image`. Excel đọc sheet tuần tự bằng `XmlReader` (không nạp DOM) | `KTI07_the_unpacking_limit_counts_the_whole_document_and_pictures_are_not_unpacked` (6 sheet × 300 KB với giới hạn thử 1 MB bị từ chối; PDF có 3 ảnh × 2 MB vẫn đọc chữ) |
| KTI-20 | vừa | `lastRenderedPageBreak` đến ngay sau ngắt trang tay (chưa có chữ ở giữa) thì không đếm | `KTI20_word_counts_a_manual_page_break_and_the_saved_one_after_it_once` |
| KTI-21 | vừa | Excel ghi cột: "[hàng] A: v \| D: v" (ô trống không làm lệch cột). Ô kiểu phần trăm (định dạng 9 / 10 hoặc có `%`) hiện "2%"; ô ngày (14–22, 45–47 hoặc định dạng có d / y) hiện "dd/MM/yyyy"; số hiện 12 chữ số có nghĩa ("0.3", không "0.30000000000000004"); chỉ số chuỗi dùng chung ngoài bảng thì ô rỗng | `KTI21_excel_cells_keep_their_column_and_show_percent_dates_and_numbers_as_excel` |
| KTI-23 | vừa | `Read` bắt lỗi zip / XML / định dạng và ném `ToolException` (lỗi cho khách, không phải "internal plugin error"): đầu file OLE → "có mật khẩu, hoặc là .doc / .xls cũ đổi đuôi"; XML có DTD → "có nội dung plugin không đọc vì an toàn (DTD)"; còn lại → "hỏng hoặc không phải file Word / Excel thật". **Không sửa `ToolDispatcher.cs`** | `KTI23_a_protected_or_damaged_office_file_is_explained_to_the_user` |
| KTI-34a | nhẹ | Không có "%PDF-" trong 1 024 byte đầu → báo "không phải PDF" | `KTI34a_d_e_…` |
| KTI-34b | nhẹ | Excel so theo `LocalName` mọi chỗ, nên `<x:row>` đọc được | `KTI21_KTI34b_c_…` |
| KTI-34c | nhẹ | Sheet thiếu file, sheet trống: ghi chú cho Claude; chart sheet bỏ qua, không tính trang | `KTI21_KTI34b_c_…` (PageCount 3) |
| KTI-34d | nhẹ | `.txt` bỏ dòng trống cuối: 2 dòng ra "dòng 1–2"; file rỗng 0 trang | `KTI34a_d_e_…` |
| KTI-34e | nhẹ | Regex quét đối tượng PDF có giới hạn thời gian `I1Numbers.PdfScanSeconds` = 20 giây (số mới, mục 3); quá thì báo khách nhờ gửi trang / in lại PDF | `KTI34a_d_e_…` (PDF toàn chữ số đọc dưới 5 giây) |
| Nghi vấn 6 | — | Không sửa mò cách đọc font. Rẻ: trang ra toàn ký tự rác (trên 30 % ký tự điều khiển / vùng riêng / ký hiệu ngoài chữ-số, từ 20 ký tự) thì coi là trang scan, gửi ảnh, kèm ghi chú "font tiếng Việt cũ". Checklist I-0-9: thử 2–3 PDF thật của công ty, so vài số trên thẻ với file | `Doubt6_a_page_of_symbols_from_an_unmapped_font_is_read_from_its_picture` |
| Nghi vấn 7 | — | Không đổi hành vi; ghi `docs/dot-i-cho-duyet.md` mục 1 điểm 11 | — |
| Nghi vấn 8 | — | Không làm gì (theo giao việc) | — |

## 2. Tài liệu (KTI-31, 32, 33)

| Mã | Cách sửa | Test |
| --- | --- | --- |
| KTI-31 | Thẻ có bảng có ba nút (nhánh kti-b thêm nút Bỏ): README + checklist B2, thêm B2a (bấm Bỏ), B2b (nguồn giả không lọt, KTI-03). I3-A2 không nhắc tên nhóm khi duyệt. Skill `ve-3d-kien-truc` bỏ "nhóm Kiến trúc 3D" trong ⚙ (thêm mã skill mới vào `SkillSync.KnownShipped`). I1-A7 ví dụ 80 mm; I1-C5 bản vẽ chưa lưu thì file ra Documents | `NangCapH1Tests.Every_skill_file_…` (mã skill mới) |
| KTI-32 | Giới hạn cứng của số đếm (đơn vị `count`) làm tròn thành số nguyên: số bậc một vế 8 – 40 (trước "7.5 – 40"). Bảng 97 mục (mục 3 `dot-i-cho-duyet.md`) đã có giới hạn cứng của cả 41 số `arch.*`, ghi rõ đó là số khách thấy trong "Vượt giới hạn plugin nhận X – Y". Mục 2 thêm: cắt 160 / 80 / 60 ký tự (câu gốc / tên file / tên bộ), câu trích "khách nói" tối thiểu 4 ký tự, và ba số mới của kti-b (120 / 60 / 40) | `TongTheDotITests.Dot_i_cho_duyet_matches_the_code` |
| KTI-33 | Thẻ duyệt: cạnh ô số ghi đơn vị dễ đọc (`UnitLabel`: `deg` → °, `count` → không ghi, `d` → "× đường kính thép (d)", `x` → "× đường kính ống", `scale` → (1:n)); ô số dùng dấu chấm như số trên thẻ ("2.5"), vẫn nhận "2,5". Tooltip ⚙ Bộ chuẩn công ty, mô tả lệnh `company_numbers` (trợ lý) và `note` của `use` nhắc nhóm kiến trúc 3D (cả bản Anh). Checklist I1-F1 ghi "0.05 m – 10 m" | `KTI33_the_card_shows_units_and_decimals_as_the_customer_reads_them` |
| KTI-17 (nửa còn lại) | Mọi dòng có chữ tiếng Việt trong `CompanyNumbers.cs` phải là danh mục (`Add(` có tên Anh), cặp Việt / Anh, hoặc đánh dấu `vi-data` (chữ gửi Claude / dùng để đọc đơn vị, không hiện trên khung chat). Chữ duy nhất thẻ hiện thẳng ("ảnh gửi trong chat", `CompanyNumbers.ChatPicture`) nay qua `Tr` | `KTI17_every_vietnamese_text_of_company_numbers_has_its_english_or_is_marked_as_data_for_claude` |

## 3. Gộp

| Nhánh | Commit | Lỗi | Gộp vào | Chỗ chồng |
| --- | --- | --- | --- | --- |
| `full/nang-cap-i-sua-kti-b` (thread Test & sửa F1) | `62d5502` | KTI-03, 08, 09, 10, 17 (một nửa), 19, 28, 31 (nút Bỏ), 35, nghi vấn 1–4 | `328f2a9` | Không xung đột. Lõi 1803, trợ lý 480 |
| `full/nang-cap-i-sua-kti-c` (thread đợt F2) | `8221bc0` | KTI-01, 02, 04, 11 → 16, 18, 22, 24 → 27, 29, 30, 34f / g / h, nghi vấn 5 | `8abd248` | Không xung đột. Một test của phần A (`TongTheDotITests`) đổi theo: câu trích tối thiểu nay là `I1Numbers.MinQuoteChars`. KTI-04 (cắt trang 30 000 ký tự) nằm trên kết quả `DocumentText` của phần A: số trang, nhãn "tr. 1 (phần 2/3)" khớp, test hai phần đều xanh |

## 4. Con số chờ chủ dự án duyệt (phần A)

| Số | Ở đâu | Khách thấy gì |
| --- | --- | --- |
| 20 giây | `I1Numbers.PdfScanSeconds` | PDF lạ quét quá 20 giây: Claude nhờ gửi trang có số / in lại PDF |
| 30 % ký tự rác, từ 20 ký tự | `DocumentText.Garbled` | Trang như vậy đọc từ ảnh (tối đa 5 trang scan như cũ) + câu nhắc font cũ |
| 8 – 40 | giới hạn cứng số bậc một vế (làm tròn) | "Vượt giới hạn plugin nhận 8 – 40" |

## 5. Quyết định tự chọn

- KTI-23: ném `ToolException` ngay trong `DocumentText.Read`, không đụng `ToolDispatcher.cs`.
- Excel: phần trăm nhân 100 kèm "%", ngày theo kiểu Việt Nam dd/MM/yyyy (cả khi giao diện tiếng Anh: đây là dữ liệu gửi Claude).
- Nghi vấn 6: dùng cách đếm ký tự rác, không thử giải mã font (không có file thật để kiểm).

## 6. Đã kiểm / CI

- Sau lần sửa cuối (`4cf42ee`): lõi **1825 / 1825**, trợ lý **480 / 480** (`# fail 0`), build `net48` / `net8.0-windows` / `net10.0-windows` 0 lỗi.
- Lệnh mới của kti-c (`delete`, `review_pending`, `from_part`): có trong lược đồ trợ lý (`NUMBERS_ACTIONS`), test trợ lý xanh; lọc gói / thẻ xác nhận / tiếng Anh có test của thread đó (`NangCapISuaKtiCTests`).
- CI lượt 1: run 46841332695 trên `4cf42ee`, **xanh**: trợ lý `# pass 480` / `# fail 0`, lõi `Failed: 0, Passed: 1825`.
- CI lượt 2: run 46844690329 trên `db5291c`, **đỏ** (lõi 1831 / 1832): lỗi test CRLF, mục 6b.
- CI lượt 3 (chốt): run 46846218025 trên **`cfea555`**, **xanh**: trợ lý `# pass 480` / `# fail 0`, lõi `Failed: 0, Passed: 1832`. Sau lần sửa cuối: lõi 1832 / 1832, trợ lý 480 / 480, build 3 target 0 lỗi. `cfea555` là commit nguồn của bản 8. Thread kiểm tra độc lập soát lượt 2 (8 / 8 đúng) và diff `db5291c..cfea555` (4 / 4 đúng).

## 6b. Lượt sửa 2 (sau soát lại `4cf42ee`: 33 / 35 đúng, KTI-25 / 29 một nửa, 5 lỗi mới)

Một thread sửa hết, thẳng trên nhánh tích hợp. Test ở `plugin/ClaudeCAD.Core.Tests/NangCapISuaKtiLuot2Tests.cs`.

| Mã | Cách sửa | Test |
| --- | --- | --- |
| KTI-36 (vừa) | Thẻ kế hoạch không có bảng thì bỏ dấu "có bảng" của mã đó (`_paramPlans.Remove`). `ForgetPlanCards()` xóa `_paramPlans` / `_latestPlanId` khi Chat mới, đổi bản vẽ và khi trợ lý (khởi động lại) báo `ready`. Trợ lý: mã thẻ mang dấu lần chạy (`plan-<run>-N`), không trùng sau khi khởi động lại | `KTI36_…`; trợ lý `v06` (dạng mã mới) |
| KTI-37 | Nguồn loại 4 (tên đối tượng / layer) chỉ bị hạ khi có dấu hiệu mạnh (`StrongDocLike`: đuôi file, "tr. 4" / "trang 4" / "page 4", ngoặc kép, TCVN / TCXD / ISO số, "tiêu chuẩn", "standard", "quy chuẩn / quy phạm", "tài liệu", "document"). "TRANG-TRI", "KT-FILE-NEN", "BO-VIA", "CHUAN-TRUC" giữ loại 4. Ghi chú của Claude vẫn dùng danh sách rộng | `KTI37_…` (hai chiều) |
| KTI-38 | `UsedCodes` nhánh `terrain`: tỉ lệ đọc bằng `Normalize` của mục tỉ lệ ("1:500", "1/2000", số); không đọc được hoặc ≤ 0 thì lấy tỉ lệ mặc định. `ParamPlan.cs` không còn `Convert.ToDouble` | `KTI38_…` |
| KTI-39 + KTI-25 | Nút Lưu của thẻ duyệt kiểm "chưa tích dòng nào" trước khi khóa thẻ (`NothingToSave`, cùng luật với `CompanyNumbers.Save`): thẻ vẫn mở, câu báo qua `Tr` (có bản Anh). Lưu vẫn bị từ chối vì lý do khác thì Claude được báo ("[Bảng duyệt số: chưa lưu được: …]") | `KTI39_…` |
| KTI-40 | `CompanyNumbers.UsedCount` / `PendingCount`: `use` trả `numbers` (đang dùng) + `numbers_pending`; bộ chỉ toàn số chờ thì `use` nói chưa số nào được dùng; `show` ghi "(N số, M số chờ duyệt)"; `company_standard list` có `numbers_pending` | `KTI40_…` |
| KTI-29 (nửa còn lại) | `NumberSource.ImportedFrom`; nguồn trên bảng Thông số / `numbers_used` (`ParamPlan.Describe`) thêm "nhập từ <file>, ngày" (cả số khách gõ ở máy khác); `show` (`Listing`) thêm "(nhập từ …)" | `KTI29_…` |
| KTI-11 (phần còn lại) | Plugin đếm ảnh khách gửi trong đoạn chat (`NotePictures`, xóa khi Chat mới). Số "đọc từ ảnh" không kèm file chỉ được nhận khi đoạn chat có ảnh; không có thì từ chối, nhắc Claude đưa file hoặc xin ảnh. Test I1 cũ có ảnh trong chat thì gửi ảnh trước (`NotePictures(1)`), phép so không đổi | `KTI11_…` |

**CI lượt 2 đỏ (run 46844690329 trên `db5291c`), lỗi của TEST, không phải code:** test KTI-36 đếm dòng `ForgetPlanCards(); // KTI-36` bằng cách tách chuỗi có `"\n"` ngay sau chú thích. Bản checkout trên CI Windows xuống dòng CRLF nên sau chú thích là `"\r\n"`, đếm ra 0 (Linux ra 2). Code KTI-36 chạy giống nhau trên hai hệ (không đọc xuống dòng). Sửa: đếm theo từng dòng đã `Trim()`; thêm test **hành vi**: phần nhớ thẻ tách ra lớp lõi `Core/PlanCards.cs` (`Shown`, `Stale`, `HasTable`, `Forget`), `ChatController` dùng lớp đó thay cho `_paramPlans` / `_latestPlanId` (không đổi luật), test chạy thẳng trên lớp. Đã soát các test đợt I khác có đọc file nguồn: đều tách theo dòng rồi `Trim()` hoặc so trong một dòng, và đã xanh trên CI Windows ở lượt 1; chỉ test này dính.

Không có số mới khách gặp ở lượt 2. Nghi vấn 6 (PDF đặt chữ bằng `Tm` / `Td` tách số) chờ file PDF thật, đã có ở checklist I-0-9.

## 6c. Tồn đọng

- Nghi vấn 6: PDF đặt chữ bằng `Tm` / `Td` tách số, và PDF font tiếng Việt cũ: chờ 2–3 file PDF thật của công ty (checklist I-0-9).
- Trang Word / Excel đọc được nhưng chưa thử với file thật do khách tạo (LibreOffice, Excel nhiều định dạng tự đặt).

## 7. Chưa kiểm được

- File PDF / Word / Excel thật của công ty (checklist I-0-9), nhất là PDF font tiếng Việt cũ (TCVN3 / VNI).

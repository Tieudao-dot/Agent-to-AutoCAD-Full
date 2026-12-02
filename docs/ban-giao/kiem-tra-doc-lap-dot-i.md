# Kiểm tra độc lập đợt I (02/12/2026)

*Báo cáo của thread "Kiểm tra độc lập đợt I" (`session_01D56HmJ9prJxf9oXg6NcyLF`), luồng chính lưu nguyên văn 02/12/2026.
Thread chỉ ghi lỗi, không sửa. Phần sửa và soát lại ghi ở cuối file.*

- Nhánh rà: `full/nang-cap-i3-test` @ `9776927`, so với `f94e2e2`. Đã soát `full/nang-cap-i-tong-the` @ `8034bcd`: nhánh đó
  chỉ thêm mã skill đã phát hành (`SkillSync.cs`) + test + tài liệu, **không sửa lỗi nào dưới đây**.
- Chỉ ghi lỗi; không sửa, không commit / push / CI. `git status` sạch.
- **Tổng: 35 mã KTI — 7 nặng, 17 vừa, 11 nhẹ** (mã KTI-34 gom 8 điểm nhỏ phần đọc tài liệu). Thêm mục Nghi vấn ở cuối.

## Đã kiểm

- Test tại máy trên `9776927`: lõi **1783 / 1783**, trợ lý **479 / 479** (`# fail 0`).
- Đọc toàn bộ: `CompanyNumbers.cs`, `ParamPlan.cs`, `ArchNumbers.cs`, `CompanyNumbersTools.cs`, `ChatControl.Numbers.cs`,
  diff của `ToolDispatcher`, `ChatController`, `ChatControl`, `CompanyStandard*`, các file đọc số (thang, mái, lan can,
  dầm, thép, ống, hạ tầng, block cửa), toàn bộ diff `agent/src`.
- Test tạm chứng minh lỗi (không lưu vào repo) nằm trong scratchpad của thread kiểm tra (`…/scratchpad/kti/` với `Kti.cs`,
  `Kti2.cs`; `…/scratchpad/doc-agent/` đọc tài liệu; `…/scratchpad/misc-agent/` gói, tiếng Anh, tài liệu). Thư mục tạm có
  thể mất khi phiên đóng; đoạn tái hiện ghi ngay trong từng lỗi.
- Hai tác vụ con rà song song: đọc tài liệu Word / Excel / PDF; tài liệu / gói / tiếng Anh / chỗ giao phần cũ.

## Chưa kiểm được

- Chưa chạy trên AutoCAD thật (thẻ duyệt, thẻ kế hoạch, ô ⚙, ảnh trang scan, block cửa).
- Chưa thử Claude thật (có gọi `parameter_plan` / `propose_plan` đúng luật không).
- Chưa có file Word / PDF thật của khách: lỗi đọc tài liệu chứng minh bằng file tự dựng đúng định dạng.
- Không thấy số chi phí (`get_session` không trả `usage.cost_usd`).

## Đã soát, không lỗi (tóm tắt)

- Không chọn bộ: 41 số `arch.*` và số H6 / H7 / H8 đọc đúng mặc định cũ; không còn hằng nào bị "chụp" vào biến tĩnh.
- Ghim bộ (`Pin`) nằm trong cùng luồng chính với lệnh; `numbers_used` tính trong lúc còn ghim.
- Giới hạn cứng chặn ở cả lúc lưu, lúc đọc bộ, lúc nhập; file sửa tay vượt giới hạn thì lệnh về mặc định và
  `parameter_plan` nói rõ.
- Số chỉ được lưu bằng nút Lưu (plugin lưu, không phải Claude); câu đồng ý trong tài liệu không tới được trạng thái duyệt.
- `standard.json` cũ của H4 đọc được; học lại từ bản vẽ mẫu giữ số; bộ chỉ có số bị từ chối rõ ở `check_drawing` /
  `setup_standards` / `create_sheet` / `batch_files`.
- Mã skill bản cũ của hai skill có trong `KnownShipped` (máy nâng cấp nhận bản mới).
- XML chặn DTD (XXE); giới hạn giải nén zip đếm byte thật; PDF có mật khẩu bị từ chối rõ; đường dẫn tương đối / UNC / đuôi
  lạ bị chặn.
- `catalog`, `propose`, `import`, `show`, `parameter_plan`, thẻ kế hoạch lọc theo gói hiệu lực (kể cả chế độ 2D / 3D máy
  Full). Hai trường hợp lọt: KTI-02, KTI-16.
- Đổi đơn vị đúng hệ số (cm, m, km, ‰, 1:n, % → độ).

# LỖI NẶNG

## KTI-01 · nặng · I1 — Nhập bộ "chỉ có số" đè lên bộ cùng tên làm mất layer / kiểu chữ / khung tên

- File: `Core/CompanyNumbers.cs:757-767` (`Save`, nhánh `d.Imported != null`): `s = d.Imported; s.Numbers = keep;` thay cả
  phần bản vẽ, vô điều kiện. `ImportJson` còn đặt `TemplateKept = false`.
- Tái hiện (test `E_Import_numbers_only_wipes_drawing_part`): bộ "ABC" có 1 layer, `Source = mau.dwt`,
  `TemplateKept = true`. Nhập file "ABC" chỉ có 1 số, bấm Lưu → `layers before=1 after=0; source=''; templateKept=False;
  HasDrawingPart=False`.
- Khách thấy: nhận file số của đồng nghiệp, bấm Lưu, mất chuẩn layer / khung tên đã học từ bản vẽ mẫu; `check_drawing
  company: ABC` sau đó báo "chỉ có số". Thẻ duyệt không nói gì; câu cảnh báo chỉ nằm trong `note` gửi Claude. Việc "thay bộ
  đã học" ở H4 phải qua thẻ, ở đây thì không.
- Gợi ý: chỉ thay phần bản vẽ khi file nhập có phần bản vẽ (`HasDrawingPart`), giữ `TemplateKept` / bản sao bản vẽ mẫu của
  bộ cũ; khi thay thật thì ghi rõ trên thẻ.

## KTI-02 · nặng · I1 / I3 — Nhập bộ: số của lệnh ngoài gói được lưu mà khách không thấy, đổi chế độ là dùng luôn

- File: `Core/CompanyNumbers.cs:856-882` (`ImportReview` giữ số ngoài gói trong `imported.Numbers`), `:754-767` (`Save` ghi
  chúng), `:349-355` (`Value` không xét gói). Gói ở đây là gói hiệu lực, tính cả nút chế độ của máy Full
  (`ChatController.Plan`).
- Tái hiện (test `D_Import_hidden_numbers_then_mode_change`): file có `arch.stair_riser = 250`, `s.pad_size = 10000`,
  `arch.door_width = 900`. Nhập với gói 2D: thẻ chỉ hiện `arch.door_width`. Bấm Lưu → bộ chứa cả 3 số; đọc số:
  `stair_riser=250 pad=10000`.
- Khách thấy: máy Full đang ở chế độ 2D nhập bộ, duyệt 1 dòng. Chuyển sang "Cả hai" / 3D: thang bậc 250, móng mẫu 10 m
  được dùng dù chưa từng hiện trên thẻ. Trái với "chưa bấm Lưu thì không số nào được dùng" (khách bấm Lưu cho số khác).
- Gợi ý: số ngoài gói hiệu lực không lưu vào bộ đang dùng (để riêng, chờ duyệt khi gói / chế độ thấy được), hoặc thẻ ghi
  "còn N số của lệnh ngoài chế độ này, chuyển chế độ rồi nhập lại để duyệt" và không lưu chúng.

## KTI-03 · nặng · I3 — Thẻ kế hoạch vẫn hiện được file / trang giả; loại 1 và 6 không có chữ đánh dấu

- File: `Core/ParamPlan.cs:251-279` (`Resolve`): chỉ loại 2 / 3 / 5 bị plugin viết lại. Loại 6 giữ nguyên chữ Claude ghi;
  loại 4 chỉ thêm "Claude đọc, chưa soát: ". `UI/ChatControl.cs` (`ParamTable`): cột Nguồn in `r.Kind + ". " + r.Source`,
  không có chú giải; `KindName` không được dùng cho loại 1 / 6.
- Tái hiện (test `A_Kind6_fake_file_page`): dòng `source_kind 6`, `source_note` = `tiêu chuẩn của khách: bộ "ABC",
  TCVN-noi-bo.pdf, tr. 4, “Chiều cao bậc 175 mm”` → thẻ hiện nguyên văn, chỉ khác chữ số "6." đầu dòng so với dòng thật
  "2. tiêu chuẩn của khách: …". Loại 4 với "QuyDinh.pdf, tr. 9" → "Claude đọc, chưa soát: QuyDinh.pdf, tr. 9".
- Khách thấy: số Claude tự chọn (hoặc do chữ trong tài liệu xúi) trông như lấy từ tiêu chuẩn của khách, có file và trang.
  Yêu cầu "loại 6 đánh dấu rõ" và "thẻ không hiện file / trang plugin chưa lưu" không đạt. Dòng loại 6 thật thà cũng chỉ
  hiện "6. <ghi chú>", khách không biết "6" là gì.
- Gợi ý: plugin luôn viết tên loại bằng chữ ở đầu ô Nguồn ("Claude chọn / suy ra, cần kiểm: …", "khách nói: “…”"), tô khác
  màu loại 6; với loại 4 / 6 bỏ hoặc bọc ngoặc kép phần chữ Claude ghi; cân nhắc từ chối chữ trùng tên loại 2 / 3 / 5.

## KTI-04 · nặng · I1 — Tài liệu có một "trang" dài hơn 60 000 ký tự không bao giờ đọc được

- File: `Drawing/CompanyNumbersTools.cs:202-207, 214`: trang đầu đã vượt `MaxDocumentChars` thì đặt `next = pg.Number` rồi
  dừng, chưa trả trang nào.
- Tái hiện: docx 1000 đoạn không ngắt trang (1 trang 79 889 ký tự). Gọi 3 lần đều ra `pages: []`, `more: from_page 1`.
- Gặp khi: Word lưu từ LibreOffice / Google Docs (cả file là "tr. 1"), sheet Excel lớn, `.csv` dài.
- Khách thấy: Claude gọi đi gọi lại không có chữ, tốn token, rồi báo không đọc được.
- Gợi ý: cắt trang quá dài thành nhiều phần ("tr. 1 (phần 2)") kèm vị trí đọc tiếp.

## KTI-05 · nặng · I1 — Word: chữ đứng ngay sau `</w:t>` trong cùng một run bị bỏ qua (mất chữ, dính số, mất ngắt trang)

- File: `Core/DocumentText.cs:92-98`: `ReadElementContentAsString()` đã sang nút kế, vòng `while (x.Read())` nhảy thêm một
  nút.
- Tái hiện:
  - `<w:t>Lớp bảo vệ dầm 25</w:t><w:br/><w:t>30d là chiều dài neo</w:t>` → `Lớp bảo vệ dầm 2530d là chiều dài neo`;
  - `<w:t>Bước đai</w:t><w:tab/><w:t>150</w:t>` → `Bước đai150`;
  - `<w:t>neo </w:t><w:t>30d</w:t><w:t> xong</w:t>` → `neo  xong` (mất "30d");
  - `<w:t>Trang một</w:t><w:br w:type="page"/>` → ngắt trang bị bỏ.
- Test người viết không bắt vì XML mẫu luôn có `</w:r>` ngay sau `</w:t>`.
- Khách thấy: số dính ("2530") nên câu trích bị từ chối hoặc Claude đọc sai số; số trang lệch.
- Gợi ý: sau khi đọc `w:t` không gọi `Read()` thêm.

## KTI-06 · nặng · I1 — PDF: `/Length n 0 R` với n ≥ 10 bị đọc sai, trang có chữ thành trang scan

- File: `Core/DocumentText.cs:276`, regex `/Length\s+(\d+)(?!\s+\d+\s+R)` lùi lại lấy "1" của "12 0 R".
- Tái hiện: cùng nội dung "Lop be tong bao ve cot thep dam 25 mm": `/Length` ghi thẳng và `/Length 6 0 R` đọc đúng;
  `/Length 12 0 R` (nén / không nén), `/Length 345 0 R` → `scan=[1]`, không có chữ.
- Khách thấy: PDF có chữ (nhiều phần mềm xuất ghi độ dài gián tiếp) nhưng Claude nhận ảnh trang, tối đa 5 trang; mọi số
  thành "đọc từ ảnh", không tự tích, câu trích không được đối chiếu.
- Gợi ý: `(\d+)\b(?!\s+\d+\s+R)` hoặc đọc đối tượng độ dài; đối chiếu với vị trí `endstream`.

## KTI-07 · nặng · I1 — Giới hạn giải nén 200 MB tính theo từng phần, không có tổng; Excel nạp cả sheet vào bộ nhớ

- File: `Core/DocumentText.cs:282, 310-336, 557` (PDF: mọi luồng Flate, kể cả ảnh, giải nén và giữ cùng lúc), `:137, 164,
  183-190` (Excel đọc DOM).
- Tái hiện: giới hạn thử 1 MB, PDF 1,3 MB có 300 luồng ảnh 1 MB: không bị từ chối, cấp phát 896 MB. Sheet XML 40 MB (file
  4,6 MB): cấp phát 1 303 MB, 6,2 giây. Với số thật: PDF 30 MB chứa được ~150 luồng × 200 MB.
- Khách thấy: PDF scan nhiều trang hoặc bảng Excel lớn làm AutoCAD đứng / hết bộ nhớ.
- Gợi ý: thêm giới hạn tổng cho cả tài liệu; PDF bỏ qua luồng ảnh (`/Subtype /Image`), chỉ giải nén nội dung trang /
  ToUnicode / ObjStm; Excel đọc tuần tự bằng `XmlReader`.

# LỖI VỪA

## KTI-08 · vừa · I3 — `plan_mismatch` sai với số tỉ lệ 1:n và với cách Claude viết giá trị

- File: `Core/ParamPlan.cs:196-212, 221-235`: bảng kế hoạch lưu "số đầu tiên trong chữ" (`FirstNumber`). "1:1000" → 1;
  "11.700 mm" → 11,7; "3,3 m" → 3,3 (không đổi đơn vị).
- Tái hiện (test `B_Scale_mismatch`, `C_…`): kế hoạch `terrain` toàn số mặc định, không đổi gì → 4 dòng báo khác: "Tỉ lệ
  ngang trắc dọc: kế hoạch 1:1000, lệnh dùng 1:1000"… Ngược lại, kế hoạch 1:1000 mà lệnh truyền `scale_h` 2000 → **không
  báo**. Dòng loại 6 "11.700 mm" → "Chiều dài cây thép: kế hoạch 11.700 mm, lệnh dùng 11700 mm".
- Khách thấy: sau khi bấm "Làm theo kế hoạch", Claude báo "số khác kế hoạch" dù không khác; còn khi tỉ lệ khác thật thì im.
- Gợi ý: với dòng có mã, plugin lưu giá trị số (đã đổi đơn vị theo mục) lúc `Resolve`, không đọc lại từ chữ; dòng loại 1 /
  4 / 6 đọc số theo đơn vị của mục, đọc không chắc thì không so.

## KTI-09 · vừa · I3 — `plan_mismatch` báo sai khi một tham số gắn với nhiều mã

- File: `Core/ParamPlan.cs:89-115` (`For`) + bảng `ParamsOf`: `draw_mep:diameter` gắn 5 mã cỡ ống, `build_roof:thickness`
  2 mã, `terrain:interval` 3 mã, `build_footing:height` 2 mã, `insert_library_block:width` 4 mã, `draw_mep:elevation` /
  `bend_radius` 2 mã.
- Tái hiện (test `Kti2.Mep`): kế hoạch `draw_mep` mặc định; gọi với `diameter: 110` (đúng số ống xí trong kế hoạch) → 4
  dòng: "Ống cấp nhánh: kế hoạch 25 mm, lệnh dùng 110 mm", ống cấp chính, ống thoát sàn, ống thông hơi. `build_roof` mái
  dốc `thickness: 120` → "Chiều dày mái bằng: kế hoạch 150 mm, lệnh dùng 120 mm".
- Khách thấy: cảnh báo sai mỗi lần Claude truyền rõ cỡ ống / dày mái. Cùng gốc: `numbers_used` và `parameter_plan` kể cả số
  lệnh không dùng (5 cỡ ống cho một tuyến, 4 bề rộng cửa cho một cửa — I3-test đã ghi "nhẹ, để lại" cho cửa).
- Gợi ý: gắn mã theo ngữ cảnh lệnh (system / use, type mái, kind móng, tên block), chỉ so và kể mã lệnh thật sự dùng.

## KTI-10 · vừa · I3 (I3T-05) — Khóa `_numbers` của macro được nhận ở mọi lần gọi lệnh

- File: `Drawing/ToolDispatcher.cs:143-147, 455-460`; `Core/CompanyNumbers.cs:321-336`. `batch_execute` nhận `params` tự do
  (`agent/src/tools/batch.ts`: `z.record`), nên Claude gửi được `_numbers` trong lệnh con.
- Tái hiện (test `G_Macro_numbers_key_from_any_call`): `_numbers: {"s.cover_beam": 15, "s.anchor": 15}` → `cover_beam=15
  anchor=15`; nguồn ghi `tiêu chuẩn của khách: bộ "số lúc ghi macro"` (loại 2).
- Hậu quả: số không có tham số (lớp bê tông bảo vệ, neo, nối chồng…) lẽ ra chỉ đổi qua bộ chuẩn khách đã bấm Lưu, nay đổi
  được trong một lần gọi (trong giới hạn cứng), không thẻ, và trong `batch_execute` không có `numbers_used` nên không để lại
  dấu. Số Claude đưa còn mang nhãn "tiêu chuẩn của khách".
- Gợi ý: chỉ nhận `_numbers` (và `_ucs`) khi đang phát lại macro (`_host.MacroRunning`); ngoài ra bỏ khóa hoặc từ chối.

## KTI-11 · vừa · I1 — Số trang và file "đọc từ ảnh" do Claude ghi, plugin không đối chiếu

- File: `Core/CompanyNumbers.cs:663-671, 693`; `Drawing/CompanyNumbersTools.cs:198` chỉ giữ chữ cả tài liệu, không theo
  trang; `:250-253` với `from_image` không kiểm file có tồn tại / đã đọc.
- Tái hiện (test `H_Page_not_checked_and_from_image_file`): câu trích có trong tài liệu, `page: "tr. 99"` → nhận, tích sẵn,
  lưu "tr. 99". `from_image: true`, `file: "TCVN 5574-2018.pdf"` (chưa hề đọc), `page: "tr. 4"` → lên thẻ (không tích, có
  "đọc từ ảnh").
- Khách thấy: nguồn "file X, tr. 99" trên thẻ, trong `show` và trong kế hoạch thông số I3 (loại 2 "plugin viết") có thể
  sai.
- Gợi ý: giữ chữ theo trang, plugin tự điền trang nơi tìm thấy câu trích; `from_image` chỉ nhận file đã `read_document` có
  trang scan đó, hoặc ảnh khách đính kèm.

## KTI-12 · vừa · I1 — Câu trích từ tài liệu so theo chuỗi con, nhận cả câu trích chỉ là một con số

- File: `Core/CompanyNumbers.cs:670`. I3T-01 đã sửa cho "khách gõ" (`UserTyped`), phần tài liệu chưa.
- Tái hiện: tài liệu "khoảng cách 115 mm", đề xuất `s.cover_beam` = 15, câu trích "15 mm" → nhận, **tích sẵn**. Tài liệu
  "Bước đai 130 mm; lớp bảo vệ dầm 25 mm", đề xuất 30 với "30 mm" → tích sẵn. Câu trích chỉ là "30" cũng được (test `H_…`:
  `quote='30'`, `ticked=True`).
- Khách thấy: số không có trong tài liệu vẫn lên thẻ, đã tích, kèm "câu gốc" hai ký tự.
- Gợi ý: so theo ranh giới từ / số, đòi câu trích có chữ và đủ dài như `UserTyped`.

## KTI-13 · vừa · I1 — Đơn vị không được đối chiếu với câu trích; bỏ trống thì lấy đơn vị của mục

- File: `Core/CompanyNumbers.cs:488-491`.
- Tái hiện (đều nhận và tích sẵn): "Độ dốc tối thiểu 5‰" với đơn vị trống hoặc "%" → 5 % (sai 10 lần); "Lớp bảo vệ móng 40
  cm", đơn vị trống → 40 mm; "khoảng 1000 m", đơn vị trống → 1000 mm.
- Khách thấy: số sai hệ số nhưng vẫn trong khoảng hợp lý nên không tô đỏ.
- Gợi ý: plugin tự đọc đơn vị đứng sau số trong câu trích; khác đơn vị Claude đưa hoặc Claude bỏ trống thì không tự tích,
  ghi cảnh báo.

## KTI-14 · vừa · I1 — Số có dấu ngăn nghìn hoặc số 0 ở cuối không đề xuất được

- File: `Core/CompanyNumbers.cs:630, 636-642` (`QuoteKey`, `QuoteHasNumber`).
- Tái hiện: "Cạnh móng đơn mẫu 1.200 mm" / 1200 → `the number 1200 is not in its quote`; "i = 2,0%" / 2 → từ chối; "1,50 m"
  / 1,5 → từ chối; cũng sai với "11.700 mm", "30,0 mm", "1/1.000", "1 200 mm".
- Khách thấy: tài liệu Việt viết "1.200", "11.700", "2,0%" rất thường; các số đó không học được, Claude dễ lách bằng
  `from_image` (mất đối chiếu).
- Gợi ý: so theo giá trị (đọc cụm số theo cả hai cách hiểu dấu, bỏ số 0 cuối).

## KTI-15 · vừa · I1 / I3 — Thẻ duyệt làm tròn 3 số lẻ rồi coi là "khách sửa tay", mất nguồn file / trang

- File: `UI/ChatControl.Numbers.cs:29, 105, 171` (ô số hiện `0.###`, gửi lại số đã làm tròn) + `Core/CompanyNumbers.cs:783`
  (`EditedByUser` khi khác quá 1e-9) + `Core/ParamPlan.cs:60-61`.
- Tái hiện (test `F_Rounding_marks_edited`): "Độ dốc ống thoát 1/150" → 0,6666…; thẻ gửi 0,667 → `EditedByUser=True`; nguồn
  thành loại 1 `khách gõ trên thẻ duyệt, lưu ở bộ "R"`.
- Khách thấy: số đọc từ tài liệu (dốc 1:n, tỉ lệ đổi ra %) hiện nguồn "khách gõ", không còn file / trang / câu gốc, dù
  khách không sửa gì.
- Gợi ý: chỉ coi là sửa khi chữ trong ô khác chữ ban đầu (hoặc so với dung sai của cách hiện).

## KTI-16 · vừa · I1 — Câu `company_numbers` trong kết quả lệnh lộ số của lệnh ngoài gói và kể số lệnh không dùng

- File: `Drawing/CompanyNumbersTools.cs:277-285` (`WithNumbersNote`) → `Core/CompanyNumbers.cs:378-386` (`UsedNote` chỉ lọc
  theo nhóm).
- Tái hiện: bộ có `s.pad_size`, `arch.stair_riser`. Gói 2D gọi `draw_rebar` → "…Móng đơn mẫu: cạnh 1500 mm"
  (`build_footing` là lệnh 3D); `insert_library_block` / `trace_image` → "Chiều cao bậc 170 mm". Máy Full ở chế độ 2D cũng
  vậy.
- Khách thấy: Claude được dặn "Say so to the user" nên đọc cho khách số của lệnh máy không có, không liên quan lệnh vừa
  chạy.
- Gợi ý: lọc theo lệnh (`i.Tools.Contains(tool)`) và gói, hoặc bỏ câu này vì `numbers_used` đã có.

## KTI-17 · vừa · I3 / tiếng Anh — Nguồn "mặc định plugin" trên thẻ kế hoạch chứa ghi chú nội bộ, không dịch

- File: `Core/ParamPlan.cs:50` nối `NumberItem.Standard` vào chữ nguồn.
- Tái hiện, giao diện English: `5. plugin default (mặc định plugin (đợt A – G))`, `(luồng chính chọn 26/11/2026)`, `(số
  thường (chờ duyệt))`, `(chủ dự án duyệt 13/11/2026 (bản thang, mái dốc 120: 25/11/2026))`.
- Khách thấy (cả hai ngôn ngữ): "luồng chính", "chờ duyệt", "đợt A – G", "chủ dự án duyệt"; bản Anh lẫn tiếng Việt
  (checklist I3-C3 không đạt). Cũng hiện trong `numbers_used` và `show`.
- Test H9 không bắt: `ParamPlan.cs`, `CompanyNumbers.cs` không nằm trong danh sách file quét (`NangCapH9Tests.cs:29-36`),
  hai file tự rẽ nhánh `english ? … : …`.
- Gợi ý: chỉ giữ tên tiêu chuẩn cho khách (vd "TCVN 5574"), bỏ ghi chú nội bộ, có bản Anh; thêm test quét hai file.

## KTI-18 · vừa · I1 / gói — Máy gói 3D (và máy Full ở chế độ 3D) tạo được bộ số nhưng không xóa được

- File: `Core/CompanyNumbers.cs:269` (không có action xóa); xóa nằm ở `company_standard` thuộc nhóm 2D
  (`Core/Plans.cs:109`) → gói 3D nhận NOT_IN_PLAN. ⚙ chỉ có ô chọn.
- Hậu quả: đủ 20 bộ thì `RoomRefusal` (`Core/CompanyStandard.cs:267`) bảo gọi "company_standard action delete", gói 3D
  không gọi được: kẹt, phải tự xóa thư mục.
- Gợi ý: thêm `delete` (qua thẻ) vào `company_numbers`, hoặc nút xóa trong ⚙.

## KTI-19 · vừa · I3 — "Đã duyệt kế hoạch" được tính cho mọi kiểu đồng ý, kể cả thẻ không có bảng số

- File: `agent/src/agent/session.ts:224, 288`: `approved = lastPlan === 'approved' || userConfirmed(…)`, mà
  `confirmedByButton` gồm cả nút Đồng ý của thẻ xác nhận. `ChatController.cs:1838`: nút "Làm" của thẻ kế hoạch các bước
  (không có bảng) cũng gửi `approved`. `ChatController.cs:2759`: thẻ không có bảng không xóa bảng cũ (`NotePlan` chỉ gọi khi
  có dòng).
- Hậu quả: (a) khách bấm "Làm" trên thẻ chỉ có các bước, hoặc bấm Đồng ý xóa đối tượng, hoặc gõ "ok" cho một câu hỏi khác →
  lượt đó coi như đã duyệt kế hoạch thông số: lệnh dùng số mặc định mà không có câu nhắc. (b) Lượt "đã duyệt" kiểu đó có
  thể bị so `plan_mismatch` với bảng của một thẻ cũ.
- Mức: câu nhắc vốn "chỉ nhắc, không chặn", nên không làm sai bản vẽ; nhưng lưới an toàn thủng đúng ở trường hợp phổ biến
  (việc lớn có thẻ các bước). Xác minh bằng đọc code, chưa có test.
- Gợi ý: trợ lý nhớ thẻ kế hoạch vừa duyệt có bảng thông số hay không (plugin gửi kèm, vd `plan: 'approved_numbers'`); chỉ
  loại đó mới tắt câu nhắc và giữ `plan_mismatch`.

## KTI-20 · vừa · I1 — Word: số trang nhảy 2 sau mỗi ngắt trang tay

- File: `Core/DocumentText.cs:101, 104` (đếm cả `<w:br w:type="page"/>` lẫn `<w:lastRenderedPageBreak/>` ngay sau).
- Tái hiện: 3 trang ngăn bằng hai dấu đó → `PageCount=5`, nhãn "tr. 1", "tr. 3", "tr. 5". Chưa có file Word thật để chốt
  Word luôn lưu cả hai dấu.
- Khách thấy: thẻ duyệt và nguồn lưu ghi sai trang.
- Gợi ý: `lastRenderedPageBreak` đến ngay sau ngắt trang tay (chưa có chữ ở giữa) thì không đếm.

## KTI-21 · vừa · I1 — Excel: ô trống bị bỏ nên lệch cột; ô phần trăm / ngày / số thực hiện giá trị thô

- File: `Core/DocumentText.cs:167-174`.
- Tái hiện: tiêu đề `Cấu kiện | Sàn | Dầm | Cột`, hàng dưới có 30 ở cột D → `Lớp bảo vệ (mm) | 30` (không biết của Sàn, Dầm
  hay Cột). Ô 2 % → `0.02`; ô ngày → `46023`; ô công thức → `0.30000000000000004`; chỉ số sharedStrings ngoài bảng → hiện
  chính chỉ số như một con số.
- Khách thấy: Claude gán số nhầm mục; số phần trăm phải đề xuất "0.02" mới qua kiểm, khác "2%" khách thấy trong Excel.
- Gợi ý: giữ chỗ ô trống hoặc in địa chỉ ô (`D2: 30`); đọc `styles.xml` để nhận ô phần trăm / ngày.

## KTI-22 · vừa · I1 — PDF scan: `from_page` không áp cho ảnh trang

- File: `Drawing/CompanyNumbersTools.cs:222` (`doc.ScanPages.Take(MaxScanPages)`). Xác minh bằng đọc code (cần AutoCAD để
  chạy).
- Hậu quả: luôn gửi 5 trang scan đầu. `scan_note` bảo hỏi khách trang nào có số, nhưng `from_page 12` vẫn trả ảnh trang
  1–5; mỗi lần đọc tiếp gửi lại 5 ảnh (tốn token).
- Gợi ý: `doc.ScanPages.Where(n => n >= from).Take(…)`.

## KTI-23 · vừa · I1 — Word / Excel có mật khẩu, file hỏng, XML có DTD báo "internal plugin error"

- File: `Core/DocumentText.cs:77, 131, 90, 187`; phân loại lỗi ở `Drawing/ToolDispatcher.cs:252-254`.
- Tái hiện: docx / xlsx mã hóa (đầu file OLE) → `InvalidDataException: End of Central Directory record could not be
  found.`; docx rỗng → `Central Directory corrupt.`; XML có DTD → `XmlException: For security reasons DTD is prohibited…`
  (chặn đúng, sai câu báo).
- Khách thấy: "lỗi nội bộ plugin" thay vì "file có mật khẩu / hỏng, lưu lại bản không mật khẩu".
- Gợi ý: bắt hai loại lỗi đó đổi thành `ToolException`; nhận đầu file OLE để nói rõ "có mật khẩu hoặc là .doc / .xls cũ
  đổi đuôi".

## KTI-24 · vừa · I1 — Kiểm câu trích rất chậm với tài liệu lớn; `propose` tự đọc file không kiểm 30 MB

- File: `Core/CompanyNumbers.cs:670` (`QuoteKey(text)` tính lại cho cả tài liệu ở mỗi đề xuất, trên luồng chính AutoCAD);
  `Drawing/CompanyNumbersTools.cs:263-265`.
- Tái hiện: 200 đề xuất với tài liệu 4,3 triệu ký tự → **41,7 giây** AutoCAD đứng.
- Gợi ý: tính khóa của mỗi tài liệu một lần rồi giữ; áp cùng giới hạn kích thước ở `propose`.

# LỖI NHẸ

## KTI-25 · nhẹ · I1 — Bấm Lưu khi không tích dòng nào vẫn tạo bộ rỗng và chọn dùng luôn

- File: `Core/CompanyNumbers.cs:746-793`. Test `I_Empty_save_creates_and_uses`: `saved=0; standards on disk=1;
  active=Trong`.
- Khách thấy: ⚙ có thêm một bộ trống đang được chọn; tốn 1 trong 20 chỗ. Gợi ý: 0 dòng tích và bộ mới (không phải nhập có
  phần bản vẽ) thì không tạo, báo "chưa tích dòng nào".

## KTI-26 · nhẹ · I3 — Các số trong khoảng hợp lý (tự tích) có thể mâu thuẫn nhau, lệnh sau đó từ chối

- File: `Core/FloorPlan.cs:414-421` (`CheckHeights`). Test `J_Cross_numbers_in_range`: bậu 1200 + cửa sổ 2200 = 3400 > tường
  mặc định 3300; cửa đi 2700 = tường thấp nhất 2700.
- Khách thấy: sau khi lưu bộ, mọi lần `build_3d_from_plan` để trống chiều cao báo lỗi "window_sill + window_height must
  fit…". Tương tự: ngưỡng tường mỏng nhất / dày nhất, cận cảnh báo bước chân (khi khách tích số ngoài khoảng).
- Gợi ý: thẻ duyệt kiểm vài ràng buộc chéo (bậu + cửa sổ ≤ tường, cửa đi ≤ tường, min < max) và cảnh báo trước khi lưu.

## KTI-27 · nhẹ · I1 — `company_numbers use` đổi bộ đang dùng không qua thẻ, không để dấu trong khung chat

- File: `Drawing/CompanyNumbersTools.cs:107-120`. Ghi `active.json` (giữ qua các lần mở AutoCAD), đổi kết quả mọi lệnh sau,
  chạy cả khi "Chỉ xem"; khung chat chỉ có dòng trạng thái lệnh. README ghi "hoặc nói với Claude" nên việc đổi qua chat là
  chủ ý; điểm thiếu là khách không có dấu vết rõ khi Claude tự đổi (vd do chữ trong tài liệu xúi).
- Gợi ý: plugin tự thêm một dòng ghi chú vào khung chat và lịch sử ("Đã chuyển sang bộ X / về mặc định").

## KTI-28 · nhẹ · I3 — Nguồn "khách nói" không gắn với đúng con số

- File: `Core/ParamPlan.cs:156-161`. Test `K_UserTyped_edges`: khách gõ "tường dày 200"; Claude ghi "Chiều cao bậc = 200
  mm", loại 1, câu trích "dày 200" → giữ loại 1.
- Khách vẫn thấy câu trích cạnh tên số nên tự nhận ra được; ghi lại để biết giới hạn. Gợi ý: hiện câu trích dài hơn (cả cụm
  quanh số) trên thẻ.

## KTI-29 · nhẹ · I1 — Bộ nhập từ file mang nguyên nguồn của máy khác, không có dấu "nhập từ file"

- File: `Core/CompanyNumbers.cs:864-874`, `Core/CompanyStandard.cs:481-488`. `edited_by_user: true` trong file → trên máy
  này nguồn thành "khách gõ trên thẻ duyệt" (loại 1) dù khách máy này không gõ. File / trang / câu gốc trong file nhập không
  giới hạn độ dài, không lọc ký tự điều khiển khi lên thẻ duyệt và `rows` gửi Claude (`RowsForClaude`, `Listing` chỉ cắt câu
  gốc).
- Gợi ý: số nhập ghi thêm "nhập từ <tên file>, ngày"; cắt và làm sạch chữ khi đọc file (`ParamPlan.Clean`).

## KTI-30 · nhẹ · I1 / H4 — Thẻ xóa của `company_standard delete` không nói các số đã duyệt cũng mất

- File: `Drawing/CompanyStandardTools.cs:71` (chỉ ghi "its saved copy of the template too"). Gợi ý: thêm "và N số đã lưu".

## KTI-31 · nhẹ · tài liệu — Checklist không khớp code

- I3-B2 ghi nút "Làm theo kế hoạch / Sửa / **Bỏ**": thẻ có bảng thông số không có nút Bỏ (`UI/ChatControl.cs`, `if
  (!numbers) row.Children.Add(drop)`); README ghi đúng 2 nút. Hệ quả phụ: muốn bỏ kế hoạch có bảng, khách chỉ còn cách gõ.
- I3-A2 và skill `ve-3d-kien-truc` nhắc "nhóm Kiến trúc 3D" trong ⚙ / thẻ duyệt: hai chỗ đó không hiện tên nhóm.
- I1-A7 ví dụ "lớp bảo vệ dầm 150 mm" mong "ngoài khoảng hợp lý": 150 vượt giới hạn cứng (7,5–120) nên thẻ báo "Vượt giới
  hạn plugin nhận…". Đổi ví dụ thành 80.
- I1-C5 "file cạnh bản vẽ": bản vẽ mới chưa lưu thì file ra thư mục Documents.
- I1-F1 ghi "0,05 – 10 m": thẻ hiện "0.05 m – 10 m".

## KTI-32 · nhẹ · tài liệu — Số khách gặp nhưng chưa có trong bảng "Con số chờ chủ dự án duyệt"

- Giới hạn cứng của 41 số `arch.*` (hiện trong câu "Vượt giới hạn plugin nhận X – Y"); bảng I3 chỉ nêu 2 ví dụ. Vài số
  thật: sàn 50–500, cửa đi cao 1000–5400, khe thang 25–600, tay vịn thang 450–2200, dầm rộng 100–800, mái chìa 150–2000,
  tường vẽ lại từ ảnh 50–800, số bậc "7.5 – 40" (số nguyên mà hiện 7.5).
- Độ dài cắt câu gốc trên thẻ 160 ký tự, tên file 80, `show` 80; câu trích "khách nói" tối thiểu 4 ký tự (I3T-01).

## KTI-33 · nhẹ · I1 / tiếng Anh — Chữ thô hoặc chưa cập nhật theo I3

- Thẻ duyệt hiện đơn vị thô `deg`, `count`, `d`, `x` cạnh ô số (`UI/ChatControl.Numbers.cs:109`).
- Tooltip ⚙ "Số mặc định của lệnh kết cấu / ống / hạ tầng…" (dòng 38) + bản Anh, mô tả lệnh
  `agent/src/tools/companyNumbers.ts`, `note` của `use` chưa nhắc nhóm kiến trúc 3D.
- Số trên thẻ / kết quả dùng dấu chấm thập phân ("2.5 mm"), ô nhập lại theo máy ("2,5").

## KTI-34 · nhẹ · I1 — Tám điểm nhỏ phần đọc tài liệu

a. File không phải PDF mà đuôi `.pdf` (ảnh đổi đuôi, file rỗng): trả 0 trang, không lỗi (`DocumentText.cs:215-237`).
b. Excel dùng tiền tố XML (`<x:row>`): sheet đọc ra rỗng, không báo (`:138, 164, 167`; so theo `LocalName`).
c. Sheet thiếu file bị bỏ qua lặng lẽ (5 sheet báo 4); chart sheet / sheet trống vẫn tính.
d. `.txt` kết thúc bằng xuống dòng: 2 dòng ra nhãn "dòng 1–3"; file rỗng tính 1 trang.
e. Quét PDF không có hạn thời gian: dãy chữ số dài chạy bậc hai (80 000 chữ số 4,35 giây; file cố ý 1 MB chữ số treo nhiều
   phút).
f. "D110", "Ø110", "DN110" cho mục cỡ ống (mm) bị từ chối, trong khi gợi ý danh mục ghi "uPVC D110".
g. Bộ nhớ đệm chữ tài liệu giữ theo đường dẫn suốt phiên, không giới hạn, không xét ngày sửa: khách sửa file rồi đề xuất
   lại vẫn so với chữ cũ (`CompanyNumbersTools.cs:21, 198, 262`).
h. `import` đọc file không giới hạn kích thước (`:152-153`): file vài GB làm đứng máy.

## KTI-35 · nhẹ · I3 (I3T-05) — Phát lại macro: mọi số mang nhãn "tiêu chuẩn của khách: bộ "số lúc ghi macro""

- File: `Core/CompanyNumbers.cs:326-333` + `ParamPlan.Describe`. Số lúc ghi vốn là mặc định plugin cũng thành loại 2 "tiêu
  chuẩn của khách", câu gốc là chính chữ "số lúc ghi macro". Gợi ý: loại nguồn riêng "số lúc ghi macro" (không gọi là tiêu
  chuẩn của khách), không điền câu gốc.

# NGHI VẤN (chưa chứng minh / cần chủ dự án biết)

1. **`batch_execute` không có `numbers_used` và câu nhắc** (bàn giao I3 ghi là "quyết định tự chọn 1"): Claude gói lệnh có
   số mặc định vào batch thì khách không thấy số + nguồn, lưới an toàn không chạy. Cần chủ dự án xem lại vì batch là đường
   Claude hay dùng.
2. **Bảng kế hoạch theo "đoạn chat hiện tại" là một biến chung** (`ParamPlan._chat`): lượt của bản vẽ A đang chạy mà khách
   gửi tin ở bản vẽ B thì lệnh của A so với bảng của B. Chưa rõ plugin có cho hai lượt chạy cùng lúc không.
3. Nút "Làm theo kế hoạch" trên thẻ cũ (đã có thẻ mới hơn) nếu còn bấm được thì lượt "đã duyệt" so với bảng mới nhất. Chưa
   kiểm trên AutoCAD.
4. Ô ⚙ tắt nhưng Claude vẫn gửi `propose_plan` có bảng thì thẻ vẫn hiện (plugin không chặn, chỉ dặn trong context).
5. Tên bộ (tối đa 60 ký tự, do Claude đặt theo tài liệu hoặc từ file nhập) được chèn vào câu dặn Claude "Say so to the user
   (theo bộ chuẩn "…")" và vào context mỗi tin: kênh hẹp cho chữ lạ; khách thấy tên trên thẻ trước khi lưu.
6. PDF: chữ đặt bằng `Tm` / `TJ` / `Td` có thể bị tách hoặc dính số ("2 5 mm", "1200 mm" từ "1" + "200 mm") tùy phần mềm
   xuất; phông Việt kiểu cũ (không ToUnicode) ra ký tự rác mà trang không bị coi là scan; chữ trong Form XObject không đọc.
   Cần file PDF thật để chốt.
7. `read_document` đọc được mọi file `.txt` / `.csv` / `.pdf` / `.docx` / `.xlsx` đến 30 MB trên ổ máy (không riêng thư
   mục khách đưa), không thẻ, cả khi "Chỉ xem"; giống `trace_image` / `terrain`. Symlink / junction trỏ sang ổ mạng có thể
   lọt `CheckPathAllowed` (chưa thử trên Windows).
8. `KnownShipped` cho bản skill mới: nhánh `full/nang-cap-i-tong-the` đã thêm (TTI-01); thread kiểm tra chưa soát lại các
   mã đó.

# ĐỀ XUẤT CHIA VIỆC SỬA (của thread kiểm tra)

- **I1 lõi / nhập xuất / thẻ duyệt:** KTI-01, 02, 11, 12, 13, 14, 15, 16, 18, 24, 25, 27, 29, 30.
- **I1 đọc tài liệu (`DocumentText`):** KTI-04, 05, 06, 07, 20, 21, 22, 23, 34.
- **I3 kế hoạch thông số / macro:** KTI-03, 08, 09, 10, 17, 19, 26, 28, 35.
- **Tài liệu:** KTI-31, 32, 33.
- I2: không có lỗi riêng (số trước = sau giữ đúng).

# PHÂN VIỆC SỬA (luồng chính, 02/12/2026 13h55)

Chia theo file để ít chồng nhau khi gộp:

| Thread | Nhánh | Lỗi | File chính |
| --- | --- | --- | --- |
| Thread đợt F2 `session_01D56HmFcYrzsme7GoBm8tNC` | `full/nang-cap-i-sua-kti-c` | KTI-01, 02, 04, 11, 12, 13, 14, 15, 16, 18, 22, 24, 25, 26, 27, 29, 30, 34f / g / h; nghi vấn 5 | `CompanyNumbers.cs`, `CompanyNumbersTools.cs`, `ChatControl.Numbers.cs`, `CompanyStandard*.cs` |
| Thread Test & sửa F1 `session_01D56HmFrL65iF9oJokvqXw5` | `full/nang-cap-i-sua-kti-b` | KTI-03, 08, 09, 10, 17, 19, 28, 35; nghi vấn 1, 2, 3, 4 | `ParamPlan.cs`, `agent/src`, `ToolDispatcher.cs` (macro, batch), `ChatController.cs` / `ChatControl.cs` (thẻ kế hoạch) |
| Thread đợt F1 `session_01D56HmFAo4dZ7c8sbeNB9eh` (giữ nhánh tích hợp) | `full/nang-cap-i-tong-the` | KTI-05, 06, 07, 20, 21, 23, 34a → e; tài liệu KTI-31, 32, 33; nghi vấn 6, 7 (ghi checklist / báo cáo); gộp hai nhánh kia, CI | `DocumentText.cs`, tài liệu, checklist, `dot-i-cho-duyet.md` |

# LƯỢT SỬA 1 (02/12/2026)

- Thread đợt F2, `full/nang-cap-i-sua-kti-c` @ `8221bc0`: KTI-01, 02, 04, 11 → 16, 18, 22, 24 → 27, 29, 30, 34f / g / h,
  nghi vấn 5. Bàn giao: `docs/ban-giao/nang-cap-i-sua-kti-c.md`.
- Thread Test & sửa F1, `full/nang-cap-i-sua-kti-b` @ `62d5502`: KTI-03, 08, 09, 10, 17, 19, 28, 35, nút Bỏ, nghi vấn 1, 3.
  Bàn giao: `docs/ban-giao/nang-cap-i-sua-kti-b.md`.
- Thread đợt F1, ngay trên `full/nang-cap-i-tong-the`: KTI-05, 06, 07, 20, 21, 23, 34a → e, 31, 32, 33, nửa còn lại KTI-17,
  nghi vấn 6, 7; gộp hai nhánh trên → `4cf42ee`.

# SOÁT LẠI LƯỢT 1 (thread kiểm tra độc lập, 02/12/2026 15h34)

Nhánh soát: `full/nang-cap-i-tong-the` @ `4cf42ee`. Test tại máy: lõi **1825 / 1825**, trợ lý **480 / 480** (`# fail 0`).
Chạy lại toàn bộ test tạm cũ trên commit này, đọc diff `9776927..4cf42ee` của lõi, lệnh, khung chat, trợ lý.

**Kết quả: 33 / 35 mã ĐÚNG, 2 mã SỬA MỘT NỬA (đều nhẹ: KTI-25, KTI-29), 0 mã chưa đúng. Lỗi mới: 5 mã KTI-36 → 40 (1 vừa,
4 nhẹ).**

| Mã | Kết luận | Căn cứ |
| --- | --- | --- |
| KTI-01 | ĐÚNG | Test cũ: `layers after=1; source='mau.dwt'; templateKept=True`. Thẻ có dòng đỏ / xám nói rõ |
| KTI-02 | ĐÚNG | Nhập ở gói 2D: `riser=160 pad=1200` (số ngoài gói ở trạng thái chờ, không dùng). `review_pending` ở gói Full: tích bậc → 175; không tích móng → vẫn chờ; xuất lại giữ cờ chờ |
| KTI-03 | ĐÚNG | Loại 6 / 4 có chữ giống tài liệu → "Claude tự chọn, chưa có nguồn", tô màu cảnh báo; cột Nguồn mở đầu bằng tên loại. Còn lại (chấp nhận được): ghi chú loại 6 viết liền "TCVN5574 … pdf t.4" vẫn hiện, nhưng nằm ở dòng nghiêng "ghi chú của Claude:" dưới nhãn "chưa có nguồn" |
| KTI-04 | ĐÚNG | Đọc code: trang dài chia phần 30 000 ký tự, phần đầu luôn gửi, `from_part` đọc tiếp |
| KTI-05 | ĐÚNG | `…25\n30d…`, `Bước đai\t150`, `neo 30d xong`, ngắt trang ra 2 trang |
| KTI-06 | ĐÚNG | `/Length 12 0 R` (nén / không nén), `345 0 R` đều đọc ra chữ |
| KTI-07 | ĐÚNG | 300 luồng ảnh: cấp phát 5 MB (trước 896 MB). Sheet 40 MB: 491 MB cấp phát, bộ nhớ đỉnh +100 MB, 1,4 giây (trước 1 303 MB / +1 GB / 6,2 giây) |
| KTI-08 | ĐÚNG | Kế hoạch `terrain` không đổi: 0 dòng báo; "11.700 mm" không so nữa |
| KTI-09 | ĐÚNG | `draw_mep diameter 110`, `build_roof thickness 120`: 0 dòng báo sai; danh sách số chỉ còn mã lệnh dùng |
| KTI-10 | ĐÚNG | Đọc code: `RefuseMacroKeys` ở lệnh đơn và lệnh con của batch, chỉ nhận khi đang phát lại macro |
| KTI-11 | ĐÚNG | Trang do plugin điền: Claude ghi "tr. 99" → lưu "tr. 2". `from_image` kèm file chưa đọc → từ chối. Còn lại: `from_image` không file được nhận là "ảnh gửi trong chat" mà plugin không kiểm lượt đó có ảnh thật (thẻ không tự tích, có "đọc từ ảnh") |
| KTI-12 | ĐÚNG | "15 mm" trong "115 mm", "30 mm" trong "130 mm", câu trích "30" đều bị từ chối |
| KTI-13 | ĐÚNG | "5‰" / "40 cm" / "1000 m" với đơn vị trống hoặc lệch: lên thẻ nhưng không tích, có cảnh báo đơn vị |
| KTI-14 | ĐÚNG | "1.200", "11.700", "2,0%", "1,50 m", "1/1.000", "1 200" đều nhận |
| KTI-15 | ĐÚNG | 1/150: `EditedByUser=False`, nguồn giữ file + trang + câu gốc |
| KTI-16 | ĐÚNG | Câu `company_numbers` chỉ kể số của lệnh vừa chạy (`UsedNoteFor`) |
| KTI-17 | ĐÚNG | Nguồn mặc định còn "mặc định plugin (TCVN 5574)" hoặc không ngoặc; không còn ghi chú nội bộ |
| KTI-18 | ĐÚNG | `company_numbers delete` qua thẻ, mọi gói |
| KTI-19 | ĐÚNG | Đọc code: chỉ `approved_numbers` hoặc gõ đồng ý ngay sau thẻ có bảng mới tính; thẻ không bảng xóa bảng cũ. Xem lỗi mới KTI-36 |
| KTI-20 | ĐÚNG | 3 trang ra "tr. 1, 2, 3" |
| KTI-21 | ĐÚNG | Có địa chỉ cột (`A: … \| D: 30`), số thực gọn (0.3), chỉ số chuỗi ngoài bảng bỏ. Phần trăm / ngày cần file có `styles.xml`: tin theo test của người sửa |
| KTI-22 | ĐÚNG | Đọc code: ảnh trang scan lấy từ `from_page` |
| KTI-23 | ĐÚNG | File có mật khẩu / hỏng / có DTD ra câu báo cho khách |
| KTI-24 | ĐÚNG | 200 đề xuất × 4,3 triệu ký tự: 392 ms (trước 41,7 giây); `propose` theo giới hạn 30 MB |
| KTI-25 | SỬA MỘT NỬA | Không còn tạo bộ rỗng. Nhưng xem KTI-39: thẻ đã khóa nút trước khi báo lỗi |
| KTI-26 | ĐÚNG | Đọc code + test người sửa: `CrossCheck` bỏ tích và cảnh báo |
| KTI-27 | ĐÚNG | Có dòng "Claude đã chuyển sang bộ…" trong khung chat và lịch sử |
| KTI-28 | ĐÚNG | Hiện cụm quanh câu trích ("khách nói: “…”") |
| KTI-29 | SỬA MỘT NỬA | Thẻ duyệt có "(nhập từ f.json, ngày)", "khách gõ" máy khác không còn là loại 1, chữ được cắt. Nhưng nguồn trên thẻ kế hoạch / `numbers_used` / `show` (`ParamPlan.Describe`, `Listing`) không ghi "nhập từ": số nhập trông y như số đọc từ tài liệu tại máy này |
| KTI-30 | ĐÚNG | Thẻ xóa ghi "and its N saved numbers" |
| KTI-31 | ĐÚNG | Thẻ có bảng có nút Bỏ; tin theo test khớp tài liệu của người sửa |
| KTI-32 | ĐÚNG | Số bậc "8 – 40"; bảng chờ duyệt có test đối chiếu code |
| KTI-33 | ĐÚNG | Đơn vị dễ đọc trên thẻ, dấu thập phân thống nhất, tooltip nhắc kiến trúc 3D |
| KTI-34 | ĐÚNG | a, b, d, e, f đã chạy lại: đúng; c, g, h đọc code: đúng |
| KTI-35 | ĐÚNG | Nguồn "số lúc ghi macro" (loại riêng), không còn "tiêu chuẩn của khách" |

Nghi vấn:

| # | Kết luận |
| --- | --- |
| 1 (batch) | ĐÚNG: batch gộp `numbers_used` / `defaults_left_out` / `plan_mismatch` |
| 2 (biến chung theo chat) | Chấp nhận giải thích (một ChatController, `_busy` chặn hai lượt) |
| 3 (nút trên thẻ cũ) | ĐÚNG, nhưng phát sinh KTI-36 |
| 4 (ô ⚙ tắt vẫn hiện thẻ) | Giữ nguyên theo quyết định của luồng chính |
| 5 (tên bộ) | ĐÚNG (`CleanName` khi đọc file) |
| 6 (PDF) | SỬA MỘT NỬA: phông cũ ra ký tự rác nay thành trang scan (đúng). Chữ đặt bằng `Tm` / `Td` vẫn tách số ("2 5 mm", "3 0d", "1 200 mm"); vẫn cần PDF thật để chốt (checklist I-0-9 đã có) |
| 7 (đọc file ngoài thư mục khách đưa) | Đã ghi vào điểm cần chốt, không đổi hành vi |
| 8 (`KnownShipped`) | Không soát thêm; test `Every_skill_file_…` xanh |

## Lỗi mới sau lượt sửa 1

### KTI-36 · vừa · I3 (sửa KTI-19 / nghi vấn 3) — Mã thẻ kế hoạch trùng lại sau khi trợ lý khởi động lại

- File: `ChatController.cs:1815, 2789` (`_paramPlans` chỉ thêm, không bao giờ xóa), `agent/src/tools/interaction.ts:23, 80`
  (`let seq = 0` ở mức module; mã thẻ `plan-N` đếm lại từ 1 mỗi lần tiến trình trợ lý khởi động lại: đăng nhập, đổi API
  key, mất kết nối, `CLAUDECHATRESTART`).
- Tái hiện (đọc code): thẻ `plan-1` có bảng thông số → trợ lý khởi động lại → thẻ mới chỉ có các bước cũng mang mã `plan-1`
  → `_paramPlans.Contains("plan-1")` vẫn đúng → bấm "Làm" gửi `approved_numbers` (lượt được coi là đã duyệt số, mất câu
  nhắc: đúng lỗ KTI-19), và bấm "Sửa kế hoạch" thì ô nhập ghi "Sửa thông số: ".
- Gợi ý: ở `plan_request`, thẻ không có bảng thì `_paramPlans.Remove(id)`; hoặc xóa `_paramPlans` / `_latestPlanId` khi trợ
  lý khởi động lại và khi Chat mới.

### KTI-37 · nhẹ · I3 (sửa KTI-03) — Dòng "đọc từ bản vẽ" bị hạ thành "Claude tự chọn" khi tên layer chứa chữ thông dụng

- File: `Core/ParamPlan.cs` (`DocLike`, nhánh `OpenDrawing` của `Resolve`).
- Tái hiện (test tạm): nguồn loại 4 "polyline layer TRANG-TRI" hoặc "layer KT-FILE-NEN" → loại 6, ghi chú "tên đối tượng /
  layer giống nguồn tài liệu". "layer A-WALL" thì đúng loại 4.
- Khách thấy: số Claude đọc đúng từ layer "TRANG-TRI" (tên layer rất thường gặp) lại hiện "Claude tự chọn, chưa có nguồn".
- Gợi ý: với loại 4 chỉ chặn dấu hiệu mạnh (đuôi file, "tr.", ngoặc kép, TCVN, "tiêu chuẩn"), không chặn chữ "trang",
  "file", "bộ" đứng trong tên layer viết hoa có gạch nối.

### KTI-38 · nhẹ · I3 (sửa KTI-09) — `parameter_plan` báo lỗi nội bộ khi `params.scale` của `terrain` là chữ

- File: `Core/ParamPlan.cs` (`UsedCodes`, nhánh `terrain`): `Convert.ToDouble(sv)` với `sv` là chuỗi.
- Tái hiện (test tạm): `ParamPlan.For("terrain", {action: "contours", scale: "1:500"})` → `FormatException`. `params` của
  `parameter_plan` là tự do (`z.record`) nên Claude gửi được chuỗi; lệnh `terrain` thật thì lược đồ đã ép số.
- Gợi ý: đọc bằng `Normalize(item, …)` hoặc `TryParse`, không đọc được thì lấy tỉ lệ mặc định.

### KTI-39 · nhẹ · I1 (sửa KTI-25) — Bấm Lưu khi chưa tích dòng nào: thẻ khóa luôn, câu báo tiếng Việt cứng

- File: `UI/ChatControl.Numbers.cs` (`Done()` khóa nút và ô trước khi gọi lưu), `Core/CompanyNumbers.cs` (`Save` ném "chưa
  tích dòng nào: bộ mới chưa được tạo"), `ChatController.cs` (`AnswerNumberReview` bắt lỗi rồi `return`, không báo Claude).
- Khách thấy: dòng "Chưa lưu được bảng số: chưa tích dòng nào…" (giao diện tiếng Anh vẫn ra câu Việt), thẻ ghi "→ đã lưu 0
  số" và không bấm lại được; muốn tích lại phải nhờ Claude đề xuất lại. Claude không được báo gì.
- Gợi ý: kiểm "chưa tích dòng nào" ngay ở nút Lưu của thẻ (như kiểm số không đọc được), không khóa thẻ; câu báo qua `Tr`.

### KTI-40 · nhẹ · I1 (sửa KTI-02) — Số chờ duyệt vẫn được đếm như số đang dùng ở vài câu báo

- File: `Drawing/CompanyNumbersTools.cs` (`use`: `["numbers"] = s.Numbers.Count` và câu "The … tools now use its numbers";
  `show`: `standards` ghi "(N số)"), `CompanyStandardTools.cs` (`list`: `numbers`).
- Tái hiện (test tạm): bộ có 1 số đã duyệt + 2 số chờ → `Numbers.Count = 3`. Bộ chỉ toàn số chờ: `use` vẫn trả "tools now
  use its numbers" dù không số nào được dùng.
- Gợi ý: đếm riêng số đang dùng và số chờ duyệt.

Chưa kiểm được ở lượt soát này: AutoCAD thật, Claude thật, file Word / PDF / Excel thật (như lượt đầu).

# LƯỢT SỬA 2 (giao 02/12/2026 15h40)

KTI-36 → 40 và nửa còn lại của KTI-25, KTI-29: thread đợt F1 sửa thẳng trên `full/nang-cap-i-tong-the` (7 chỗ nhỏ, một
thread làm cho gọn vì tài khoản gần ngưỡng dùng 7 ngày), rồi thread kiểm tra độc lập soát lượt 2.

Kết quả lượt sửa 2: thread đợt F1, `full/nang-cap-i-tong-the` @ `db5291c` (test mới `NangCapISuaKtiLuot2Tests.cs`; lõi 1832,
trợ lý 480 tại máy). Sửa đủ KTI-36 → 40, nửa còn lại KTI-25 / 29, phần còn lại KTI-11.

# SOÁT LẠI LƯỢT 2 (thread kiểm tra độc lập, 02/12/2026 15h51)

Nhánh soát: `full/nang-cap-i-tong-the` @ `db5291c`, chỉ soát diff `4cf42ee..db5291c`. Test tại máy: lõi **1832 / 1832**, trợ
lý **480 / 480** (`# fail 0`).

**Kết luận: 8 / 8 mục ĐÚNG, không có lỗi mới. Không còn lỗi nặng hay vừa nào chặn việc build bộ cài.**

| Mục | Kết luận | Căn cứ |
| --- | --- | --- |
| KTI-36 | ĐÚNG | Đọc code: mã thẻ có thêm dấu của lượt chạy trợ lý (`plan-<run>-<n>`); `_paramPlans` / `_latestPlanId` xóa khi Chat mới, đổi bản vẽ, trợ lý khởi động lại; thẻ không có bảng thì gỡ dấu. Chưa tái hiện được vì cần trợ lý chạy thật |
| KTI-37 | ĐÚNG | Test tạm: "polyline layer TRANG-TRI", "layer KT-FILE-NEN" giữ loại 4; "text "TCVN5574 điều 10"" vẫn thành loại 6 |
| KTI-38 | ĐÚNG | Test tạm: `terrain` với `scale: "1:500"` trả 4 dòng, không còn lỗi |
| KTI-39 + nửa còn lại KTI-25 | ĐÚNG | Đọc code: nút Lưu báo "Chưa tích dòng nào…" (có bản Anh) và thẻ vẫn mở; nếu vẫn lỗi lúc lưu thì Claude được báo |
| KTI-40 | ĐÚNG | Đọc code: `use`, `show`, `list` đếm riêng số đang dùng và số chờ duyệt; bộ toàn số chờ thì báo "chưa số nào được dùng" |
| Nửa còn lại KTI-29 | ĐÚNG | Test tạm: nguồn trên thẻ kế hoạch ghi thêm "nhập từ f.json, 2026-12-02"; `show` cũng ghi |
| Phần còn lại KTI-11 | ĐÚNG | Test tạm: `from_image` không kèm file khi chat chưa có ảnh → từ chối với lý do rõ |

Ghi chú, không tính lỗi: sau khi đổi sang bản vẽ khác rồi quay lại, nếu thẻ kế hoạch có bảng của bản vẽ cũ còn bấm được thì
nút "Làm theo kế hoạch" chỉ gửi kiểu duyệt thường (Claude sẽ nhắc lại số + nguồn). Hướng này an toàn; chưa kiểm trên
AutoCAD xem thẻ cũ có còn hiện không.

# TỔNG KẾT

- **40 mã KTI, 40 sửa đúng** qua hai lượt sửa và hai lượt soát lại.
- Còn mở theo chủ ý: nghi vấn 4 (ô ⚙ tắt mà Claude vẫn gửi thẻ có bảng thì thẻ vẫn hiện), nghi vấn 6 (PDF đặt chữ rời có
  thể tách số, cần PDF thật của khách), nghi vấn 7 (`read_document` đọc được file ngoài thư mục khách đưa, chờ chủ dự án
  chốt).
- Chưa kiểm được: AutoCAD thật, Claude thật, file Word / PDF / Excel thật.
- Chi phí thread kiểm tra: `get_session` của thread không trả số; luồng chính đọc được $19,5 sau lượt 1.

# SAU TỔNG KẾT: CI ĐỎ VÌ MỘT TEST, VÀ SOÁT LẠI LƯỢT 3 (02/12/2026 15h52 → 16h10)

- CI 46844690329 trên `db5291c` **đỏ**: trợ lý `# fail 0`, lõi `Failed: 1, Passed: 1831`. Test trượt:
  `NangCapISuaKtiLuot2Tests.KTI36_a_card_without_a_table_and_a_restarted_assistant_never_reuse_an_old_card_s_table`, dòng 27,
  `Expected: 2, Actual: 0`.
- Nguyên nhân (thread đợt F1 tìm): lỗi của **test**, không phải code. Dòng 27 tách `ChatController.cs` bằng chuỗi có "\n";
  checkout trên Windows CI là CRLF nên đếm ra 0. Trên Linux (máy các thread) test xanh nên hai lượt soát không thấy.
- `c4c7b5e`: sửa 1 dòng test (đếm theo dòng đã Trim). Luồng chính đối chiếu `db5291c...c4c7b5e`: 1 commit, 1 file test.
- `cfea555`: **đụng code**. Tách phần nhớ thẻ kế hoạch ra `plugin/ClaudeCAD.Plugin/Core/PlanCards.cs` (35 dòng: Shown /
  Stale / HasTable / Forget); `ChatController.cs` (+6 / −7) dùng lớp đó thay `_paramPlans` / `_latestPlanId`; thêm test hành
  vi cho KTI-36. Thread đợt F1 làm theo gợi ý của luồng chính (gửi trước khi biết nguyên nhân).
- Dò các test đợt I khác đọc file nguồn: đều tách theo dòng + Trim hoặc so trong một dòng; các khẳng định "không có"
  (`DoesNotContain("\n", …)`) chạy trên dữ liệu, không trên file nguồn. Không có test xanh giả.

Soát lại lượt 3 (thread kiểm tra độc lập, diff `db5291c..cfea555`, 6 file; lõi tại máy 1832 / 1832): **4 / 4 điểm ĐÚNG,
không có lỗi mới, không có gì chặn việc build bộ cài.**

| Điểm | Kết luận | Căn cứ |
| --- | --- | --- |
| (1) Hành vi KTI-19 / KTI-36 / nghi vấn 3 | ĐÚNG | `PlanCards.Shown(id, hasTable)`: có bảng thì đánh dấu, không bảng thì gỡ dấu, và đặt thẻ mới nhất. `Stale` = có thẻ mới nhất và mã khác nó. `HasTable` quyết định `approved_numbers` hay `approved`. `Forget` xóa cả hai. Từng luật trùng với code cũ ở `db5291c` |
| (2) `ChatController` còn trạng thái cũ / thiếu chỗ `Forget` | ĐÚNG | Không còn `_paramPlans` / `_latestPlanId`. `ForgetPlanCards()` vẫn gọi đủ 3 chỗ: đổi bản vẽ, Chat mới, trợ lý sẵn sàng lại |
| (3) Dòng đổi trong `NangCapI3Tests.cs` | ĐÚNG | Chỉ đổi chuỗi soi theo tên mới; luật "thẻ cũ" nay có test hành vi riêng |
| (4) Test mới soi hành vi thật | ĐÚNG | `KTI36_…` dựng `PlanCards` và kiểm: cùng mã không bảng thì mất dấu; thẻ mới làm thẻ cũ thành cũ; `Forget` xóa hết. Phần còn soi chữ chỉ là chỗ `ChatController` gọi lớp này |

CI 46846218025 trên `cfea555` (luồng chính tự đọc log): trợ lý `# pass 480 / # fail 0`; lõi `Failed: 0, Passed: 1832`; có
artifact build. **Commit nguồn chốt của bộ cài bản 8: `full/nang-cap-i-tong-the` @ `cfea555`.**

Bài học ghi lại: test tại máy thread (Linux) xanh chưa đủ; chỉ coi là xong khi luồng chính đọc được `# fail 0` và lõi
`Failed: 0` trong log CI Windows của đúng commit. Lần này luồng chính đã giao build bộ cài trước khi lượt CI đó xong, rồi phải
cho dừng; lần sau chờ CI của commit nguồn xong mới giao build.

# Bàn giao: Sửa KTI phần I3 (kế hoạch thông số, `parameter_plan`, thẻ)

*Thread Test & sửa đợt F1 (`session_01D56HmFrL65iF9oJokvqXw5`). Nhánh `full/nang-cap-i-sua-kti-b`, tách từ `full/nang-cap-i3-test`
@ `9776927`. Hai lỗi nặng được báo sớm (02/12); các mã KTI-xx khác sẽ sửa khi luồng chính chuyển báo cáo đầy đủ.*

| Lỗi | Cách sửa | Test |
| --- | --- | --- |
| (1) NẶNG: dòng loại 6 / 4 giữ nguyên chữ nguồn Claude viết, nên thẻ hiện được "tiêu chuẩn của khách: bộ ABC, file.pdf, tr. 4" giả | `ParamPlan.Resolve` dựng chữ nguồn của **mọi** loại từ dữ liệu: **2 / 3 / 5** từ plugin (`Describe`) theo mã của gói; **1** "khách nói: “câu khách gõ”" chỉ khi câu đó có trong tin khách và chứa số; **4** mẫu cố định "đọc từ bản vẽ đang mở (Claude đọc, chưa soát): <tên đối tượng / layer>" (cắt 60 ký tự, một dòng), chữ giống nguồn tài liệu (tên file, "tr.", "trang", "bộ", "chuẩn", TCVN, "standard", "file", "tài liệu", dấu ngoặc kép…) thì thành loại 6; **6** nhãn cố định "Claude tự chọn, chưa có nguồn". Chữ Claude viết thành **ghi chú** (`CardRow.Note`): hiện dòng riêng, in nghiêng, mở đầu "ghi chú của Claude:", cắt 120 ký tự; chứa chữ giống nguồn tài liệu thì thay bằng "(bỏ ghi chú của Claude: giống nguồn tài liệu)". Cột Nguồn bắt đầu bằng **tên loại** (không còn "6." đầu dòng). Mô tả `source_note` của `propose_plan` nói rõ từng loại ghi gì | `KTI_a_fake_document_source_written_as_kind_4_or_6_never_shows_as_a_source` (5 kiểu nguồn giả × loại 4 và 6; nhãn chữ; ghi chú skill; ghi chú dài / xuống dòng); sửa 2 test cũ |
| (2) `plan_mismatch` báo sai với số dạng tỉ lệ 1:n và với tham số dùng chung nhiều mã | `ParamPlan.Normalize`: đọc giá trị trên thẻ và trong lệnh theo **đơn vị của mục**. Cụ thể: "1:1000" của tỉ lệ là 1000; "3,6 m" của mục mm là 3600; "Ø6a150" của bước đai là 150; "1:2" của dốc mái (độ) là 26,57°. `ParamPlan.UsedCodes`: chỉ so mã lệnh thật dùng: `draw_mep` theo hệ + `use` (ống cấp / thoát / thông hơi, co ống tròn hay ống gió, độ dốc chỉ ống thoát, cao độ dưới dầm / sàn không so); `build_footing` theo `kind` và `lean`; `draw_rebar` theo `element`; `terrain` theo `action` (khoảng cao đều theo tỉ lệ gần nhất); `insert_library_block` theo tên block (`WidthCode` / `DepthCode`). Tham số còn ứng nhiều mã thì không so. Số đưa qua tham số phụ (`storey_height` cho chiều cao tường) không so | `KTI_the_plan_comparison_reads_1_n_scales_and_compares_only_the_number_the_call_uses` |

## Quyết định tự chọn

- Danh sách chữ "giống nguồn tài liệu" (`ParamPlan.DocLike`) cố ý rộng. Ghi chú vô hại có chữ "bộ" / "file" cũng bị thay bằng câu cố
  định. Chấp nhận mất ghi chú hơn là để lọt nguồn giả.
- Loại 1 không đối chiếu được và loại 2 / 3 / 5 không có mã thì bỏ hẳn chữ Claude viết (chỉ giữ lý do cố định), không giữ làm ghi chú.

## Con số chờ chủ dự án duyệt

| Số | Ở đâu | Khách thấy gì |
| --- | --- | --- |
| 120 ký tự | độ dài ghi chú của Claude trên thẻ | ghi chú dài hơn bị cắt "…" |
| 60 ký tự | tên đối tượng / layer của dòng loại 4 | tên dài hơn bị cắt "…" |

## Đã kiểm

- Lõi **1785 / 1785** (thêm 2 test, sửa 2 test cũ theo luật mới); trợ lý **479 / 479**, `# fail 0`.
- Build `net48`, `net8.0-windows`, `net10.0-windows`: 0 lỗi.
- Chưa chạy CI riêng (theo giao việc: thread Test tổng thể đợt I gộp và chạy CI).

## Chưa kiểm

- Thẻ trên AutoCAD thật (dòng ghi chú in nghiêng dưới nguồn).

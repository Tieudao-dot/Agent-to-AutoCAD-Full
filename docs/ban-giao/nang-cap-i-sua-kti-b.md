# Bàn giao: Sửa KTI phần I3 (kế hoạch thông số, `parameter_plan`, thẻ)

*Thread Test & sửa đợt F1 (`session_01D56HmFrL65iF9oJokvqXw5`). Nhánh `full/nang-cap-i-sua-kti-b`, tách từ `full/nang-cap-i3-test`
@ `9776927`. Lượt 1: hai lỗi nặng báo sớm (02/12, commit `8e8d6c1`). Lượt 2: phần của thread này trong báo cáo đầy đủ
`docs/ban-giao/kiem-tra-doc-lap-dot-i.md`.*

| Lỗi | Cách sửa | Test |
| --- | --- | --- |
| (1) = KTI-03, NẶNG: dòng loại 6 / 4 giữ nguyên chữ nguồn Claude viết, nên thẻ hiện được "tiêu chuẩn của khách: bộ ABC, file.pdf, tr. 4" giả | `ParamPlan.Resolve` dựng chữ nguồn của **mọi** loại từ dữ liệu: **2 / 3 / 5** từ plugin (`Describe`) theo mã của gói; **1** "khách nói: “câu khách gõ”" chỉ khi câu đó có trong tin khách và chứa số; **4** mẫu cố định "đọc từ bản vẽ đang mở (Claude đọc, chưa soát): <tên đối tượng / layer>" (cắt 60 ký tự, một dòng), chữ giống nguồn tài liệu (tên file, "tr.", "trang", "bộ", "chuẩn", TCVN, "standard", "file", "tài liệu", dấu ngoặc kép…) thì thành loại 6; **6** nhãn cố định "Claude tự chọn, chưa có nguồn". Chữ Claude viết thành **ghi chú** (`CardRow.Note`): hiện dòng riêng, in nghiêng, mở đầu "ghi chú của Claude:", cắt 120 ký tự; chứa chữ giống nguồn tài liệu thì thay bằng "(bỏ ghi chú của Claude: giống nguồn tài liệu)". Cột Nguồn bắt đầu bằng **tên loại** (không còn "6." đầu dòng). Mô tả `source_note` của `propose_plan` nói rõ từng loại ghi gì | `KTI_a_fake_document_source_written_as_kind_4_or_6_never_shows_as_a_source` (5 kiểu nguồn giả × loại 4 và 6; nhãn chữ; ghi chú skill; ghi chú dài / xuống dòng); sửa 2 test cũ |
| (2) = KTI-08 (phần 1:n) + KTI-09 (phần so): `plan_mismatch` báo sai với số dạng tỉ lệ 1:n và với tham số dùng chung nhiều mã | `ParamPlan.Normalize`: đọc giá trị trên thẻ và trong lệnh theo **đơn vị của mục**. Cụ thể: "1:1000" của tỉ lệ là 1000; "3,6 m" của mục mm là 3600; "Ø6a150" của bước đai là 150; "1:2" của dốc mái (độ) là 26,57°. `ParamPlan.UsedCodes`: chỉ so mã lệnh thật dùng: `draw_mep` theo hệ + `use` (ống cấp / thoát / thông hơi, co ống tròn hay ống gió, độ dốc chỉ ống thoát, cao độ dưới dầm / sàn không so); `build_footing` theo `kind` và `lean`; `draw_rebar` theo `element`; `terrain` theo `action` (khoảng cao đều theo tỉ lệ gần nhất); `insert_library_block` theo tên block (`WidthCode` / `DepthCode`). Tham số còn ứng nhiều mã thì không so. Số đưa qua tham số phụ (`storey_height` cho chiều cao tường) không so | `KTI_the_plan_comparison_reads_1_n_scales_and_compares_only_the_number_the_call_uses` |

### Lượt 2 (báo cáo đầy đủ)

| Mã | Cách sửa | Test |
| --- | --- | --- |
| KTI-03 (thêm) | Dòng loại 6 tô màu cảnh báo (`Theme.WarnFg`); loại 1 hiện "khách nói: “…”" | `KTI_a_fake_document_source…` (kiểm dòng code tô màu) |
| KTI-08 | `Resolve` giữ số đã đổi đơn vị (`CardRow.Number`). `NotePlan` lấy số đó, không đọc lại chữ. Chữ như "11.700" / "1,200" (không biết là phần nghìn hay thập phân) thì không so | `KTI08_09_kept_numbers…` |
| KTI-09 | `UsedCodes` dùng cho cả `parameter_plan`, `numbers_used` và câu nhắc: chỉ kể mã lệnh dùng. Thêm `build_roof` theo `type` (mái bằng: dày mái bằng; 2 / 4 dốc: dày bản dốc, độ dốc, mái chìa). Lúc so (`strict`): tham số còn ứng nhiều mã thì không so | `KTI08_09_kept_numbers…` |
| KTI-10 | `ParamPlan.RefuseMacroKeys`: `_numbers` / `_ucs` chỉ nhận khi đang phát lại macro (`MacroRunning`); ngoài ra từ chối (`INVALID_PARAMS`), cả lệnh đơn lẫn lệnh con của `batch_execute` | `KTI10_macro_keys…` |
| KTI-17 | Chuỗi `Standard` của mục chỉ còn tên tiêu chuẩn ("TCVN 5574", "TCVN 5574:2018") hoặc rỗng. Ghi chú duyệt nội bộ chuyển vào chú thích code. Nguồn mặc định: "mặc định plugin (TCVN 5574)" / "plugin default (TCVN 5574)"; `numbers_used` và `show` dùng cùng chuỗi đó | `KTI17_…` (quét mọi mục cả hai ngôn ngữ, quét `ParamPlan.cs`) |
| KTI-19 | Plugin gửi `plan: 'approved_numbers'` chỉ khi bấm "Làm theo kế hoạch" trên thẻ CÓ bảng; thẻ chỉ có các bước vẫn gửi `'approved'`. Trợ lý chỉ coi là đã duyệt số khi: (a) có `approved_numbers`; hoặc (b) khách gõ đồng ý, lượt trước kết thúc bằng thẻ có bảng, và tin không đến từ nút nào. Thẻ không có bảng xóa bảng cũ | trợ lý `KTI-19: only the parameter plan…`; lõi `KTI19_…` |
| KTI-28 | Nguồn "khách nói" hiện cả cụm quanh câu trích, tối đa 40 ký tự mỗi bên (`ParamPlan.AroundUserWords`, tin khách của đoạn chat này) | `KTI28_…` |
| KTI-31 | Thẻ có bảng có lại nút **Bỏ** (ba nút) | `KTI19_…` (kiểm code) |
| KTI-35 | Số lúc ghi macro: loại nguồn riêng 7 "số lúc ghi macro" / "number recorded with the macro", không có câu gốc | `KTI35_…` |
| Nghi vấn 1 | `batch_execute`: `ParamPlan.BatchCollector` gộp `numbers_used` (mỗi mã một dòng), `defaults_left_out`, `plan_mismatch` của các lệnh con có ghi bản vẽ. Mỗi lệnh con đọc số theo bộ của chính nó. Câu nhắc của trợ lý chạy như lệnh đơn | `Batch_results_list…` |
| Nghi vấn 2 | Đã kiểm: chỉ có một `ChatController` (`PluginApp`), và `_busy` chặn tin mới khi một lượt đang chạy, nên không có hai lượt chạy cùng lúc. Biến chung `ParamPlan._chat` an toàn; không đổi | (đọc code) |
| Nghi vấn 3 | Nút "Làm" trên thẻ cũ khi đã có thẻ mới: không làm gì, ghi "Đã có kế hoạch mới hơn: bấm nút trên thẻ kế hoạch mới nhất." (`_latestPlanId`) | `KTI19_…` (kiểm code) |
| Nghi vấn 4 | Ô ⚙ tắt mà Claude vẫn gửi bảng: thẻ vẫn hiện (vô hại). Xem "Quyết định tự chọn" | — |

Chưa làm: test quét H9 cho cả `CompanyNumbers.cs`. File đó nhiều chữ tiếng Việt gửi Claude / thẻ duyệt, và phần lớn là phạm vi thread đợt F2 (KTI-01…). Thay vào đó: test quét `ParamPlan.cs`, và kiểm nguồn mặc định của mọi mục ở cả hai ngôn ngữ.

## Quyết định tự chọn

- Danh sách chữ "giống nguồn tài liệu" (`ParamPlan.DocLike`) cố ý rộng. Ghi chú vô hại có chữ "bộ" / "file" cũng bị thay bằng câu cố
  định. Chấp nhận mất ghi chú hơn là để lọt nguồn giả.
- Nghi vấn 4 (luồng chính chọn): ô ⚙ "Luôn hỏi kế hoạch thông số" tắt mà Claude vẫn gửi `propose_plan` có bảng thì thẻ vẫn hiện.
- Loại 1 không đối chiếu được và loại 2 / 3 / 5 không có mã thì bỏ hẳn chữ Claude viết (chỉ giữ lý do cố định), không giữ làm ghi chú.

## Con số chờ chủ dự án duyệt

| Số | Ở đâu | Khách thấy gì |
| --- | --- | --- |
| 120 ký tự | độ dài ghi chú của Claude trên thẻ | ghi chú dài hơn bị cắt "…" |
| 60 ký tự | tên đối tượng / layer của dòng loại 4 | tên dài hơn bị cắt "…" |
| 40 ký tự | mỗi bên câu trích "khách nói" (KTI-28) | thẻ hiện cụm chữ quanh con số khách nói |

## Đã kiểm

- Lõi **1792 / 1792** (lượt 1: thêm 2 test; lượt 2: thêm 7 test; sửa các test cũ theo luật mới). Trợ lý **480 / 480**, `# fail 0`.
- Build `net48`, `net8.0-windows`, `net10.0-windows`: 0 lỗi.
- Chưa chạy CI riêng (theo giao việc: thread Test tổng thể đợt I gộp và chạy CI).

## Chưa kiểm

- Thẻ trên AutoCAD thật (dòng ghi chú in nghiêng dưới nguồn).

# Bàn giao: Sửa KTJ phần của thread Test & sửa F1 (thẻ kế hoạch thông số, ép số)

*Thread Test & sửa đợt F1 (`session_01D56HmFrL65iF9oJokvqXw5`). Nhánh `full/nang-cap-i-sua-ktj-b`, tách từ `full/nang-cap-i-tong-the`
@ `1ca83b1`. Không đụng `build_3d_from_plan` / `storey_height` hay tài liệu thread đợt F1 đang sửa.*

## Đang dở

- KTJ-01, 02, 04, 05, 06, 07, 11, 14, 15, 20, 22, 23 đã sửa, có test (14, 15 sau khi gộp `207841b`; 20 sau `307b5ac`; 22 sau `fd87955`; 23 sau `a6b2e1c`). Lõi 1954 / 1954.
- Không chạy CI riêng: thread đợt F1 gộp và chạy CI.

## Lỗi đã sửa

| Mã | Lỗi | Cách sửa | Test |
| --- | --- | --- | --- |
| KTJ-01 (nặng) | Sau "Làm theo kế hoạch" (vd bậc 170), Claude gửi `"riser": "190"` (chuỗi) trong `batch_execute`: cổng cho qua, `Enforce` chỉ ép kiểu double / int / long, `Params.Num` đọc 190 → thang 190, khác thẻ | `ParamPlan.Enforce` ép **theo tên tham số** của số có trên thẻ đã duyệt, mọi kiểu giá trị (`WithCardNumber`). Số thì đặt số của thẻ. Chuỗi số ("190", "190mm", "1,9 m", "19 cm") hoặc chữ không đọc được thì đặt số của thẻ. Danh sách ([B, L] của móng) thì mọi phần tử theo thẻ. Kiểu "Ø6a190" giữ thanh, đổi bước theo thẻ ("Ø6a150"). Giá trị đã bằng số thẻ (viết kiểu khác) thì không đổi | `KTJ01_the_card_number_wins_whatever_the_type_Claude_writes_it_in` |

| KTJ-02 (vừa) | `UserGave` chỉ xem số có trong tin khách: "bậc cao 150 mm" làm rộng bậc 150 thành "khách đưa"; số trong đường dẫn file ("QD-180.pdf") cũng tính | Bỏ đường dẫn / tên file trước khi so (`StripPaths`). Tách tin thành từng vế (dấu phẩy + cách, chấm phẩy, chấm, xuống dòng); một số chỉ tính cho mục mà **mọi từ trong tên mục** (bỏ từ đệm) đứng trước số trong cùng vế (`NamedBefore`). Số không kèm đơn vị vẫn theo luật I4T-01 | `KTJ02_…`; sửa câu thử trong `I4T01_…`, `Reviewer_4_…`, `D_a_call…` cho có tên mục |
| KTJ-04 (vừa) | `build_roof` không có `type` → bỏ cả hai mã chiều dày mái → không ép | Thiếu `type` thì theo kiểu mặc định của lệnh (`RoofLogic.NormalizeType` → hip): dùng bản mái dốc, độ dốc, mái chìa. Kiểu lạ thì lệnh từ chối, mã để mơ hồ. Đã rà `draw_mep` (thiếu `use` ống thoát → mơ hồ, không so), `terrain` (theo `action`), `insert_library_block` (theo tên block) | `KTJ04_05_…` |
| KTJ-05 (vừa) | `UsedCodes` không có nhánh `build_stair`: thang 1 vế vẫn hỏi `arch.stair_gap` | Nhánh `build_stair`: khe giữa hai vế chỉ cho thang chữ U (thiếu `type` = 1 vế) | `KTJ04_05_…` |
| KTJ-06 (vừa) | Khách sửa ô trên thẻ rồi gõ "ok": duyệt số cũ | Thẻ còn ô đã sửa thì câu gõ đồng ý **không** duyệt; hiện "Cậu đã sửa số trên thẻ: bấm Làm theo kế hoạch để dùng số đã sửa." (có bản Anh). Thẻ đã trả lời (bất kỳ nút nào) thì khóa ô (`IsReadOnly`). Cờ đã sửa đọc không cần chạm ô (an toàn khác luồng) | `KTJ06_07_…` (kiểm code: phần thẻ cần WPF) |
| KTJ-07 (nhẹ) | `NotePlan` ghi mọi dòng, thẻ chỉ hiện 40 | Chỉ các dòng đã hiện là kế hoạch; dòng ẩn không duyệt, không ép, cổng hỏi ở thẻ sau | `KTJ06_07_…` (hành vi: dòng ẩn không bị ép, cổng vẫn hỏi) |
| KTJ-14 (nhẹ) | Nhánh `build_stair` của `UsedCodes` chỉ so `type == "u"`: "chữ U", "U shape", "dogleg" (lệnh hiểu là thang chữ U) bị bỏ khe giữa hai vế | Đọc kiểu bằng `StairLogic.NormalizeType` (như nhánh mái); kiểu lạ thì lệnh từ chối, mã để mơ hồ | `KTJ14_…` |
| KTJ-15 (vừa, KTJ-06 chưa đúng) | Khách sửa ô rồi gõ "ok": `AddUserCore` tắt nút thẻ, trợ lý vẫn coi "ok" là đồng ý → Claude chạy lại → thẻ mới số cũ, mất số đã sửa | Thẻ có ô đã sửa mà câu gõ là đồng ý: **lấy luôn số đã sửa** như bấm Làm theo kế hoạch (`EditsFromCard` ở lõi, `TakeTypedEdits` ở thẻ: áp số, lưu số đã tích, đóng thẻ "làm theo kế hoạch (cậu gõ đồng ý)", ghi chú "Dùng số cậu đã sửa trên thẻ: …"). Có ô không dùng được (ô đỏ chặn) thì không duyệt, nhắc sửa ô rồi bấm nút. Câu gõ không phải đồng ý: thẻ có ô đã sửa **giữ nút + ô mở**, cuối lượt nhắc bấm Làm theo kế hoạch. Phía trợ lý không đổi (vẫn gửi `param_plan_approved` khi gõ đồng ý); plugin quyết lấy số nào | `KTJ15_…`; checklist C3b, C3c, C3d |
| KTJ-20 (vừa) | `NamedBefore` lấy mỗi cụm trong `Hint` (từ khóa tra tài liệu) làm một tên: từ chung ("cửa sổ", "sàn", "chiếu nghỉ", "tường") bắt nhầm mục bên cạnh ("cửa sổ cao 1500" thành cả bề rộng cửa sổ; "khe giữa hai vế 100" thành bề rộng vế…); sót "cửa rộng 900", "tầng 3600", "mái dày 120", "dầm 220x400", "bệ cửa 900", "khe 100" và mọi câu tiếng Anh | Bỏ `Hint`. Tên của mục: tên danh mục tiếng Việt, tên tiếng Anh (`NameEn`) và tên ngắn (`ShortNames`, Việt + Anh) có từ loại trừ; thêm `NameNot` (từ loại trừ mọi tên của mục). Số chỉ thuộc các từ từ cỡ trước đó trong vế tới số (số đếm nhỏ không cắt), cộng chủ ngữ của vế bỏ từ đo ("cửa sổ rộng 1200 cao 1500": 1500 là cao cửa sổ). "dầm / beam BxH": số đầu là rộng, số sau là cao. Mơ hồ: một mục khác cùng nhóm (khác tham số lệnh) cũng được gọi tên bằng các từ đó, mà tên của mục này không cụ thể hơn, thì không tính là khách đưa (thẻ hỏi). Nhận cả hai ngôn ngữ, giao diện nào cũng vậy | `KTJ20_…` (bảng 27 câu: câu nhận đúng mục, mục bên cạnh không nhận) + câu mơ hồ; test KTJ-02 / 12 / 13 / C5 giữ nguyên, vẫn qua |
| KTJ-22 (nhẹ) | Sau khi bỏ `Hint`, nhóm thép / ống / hạ tầng gần như luôn hỏi: không nhận "lớp bảo vệ dầm 25", "neo 40d", "đai đầu dầm a100", "thép sàn a150", "móng 1500x1500", "ống cấp nhánh D25", "độ dốc thoát 2%", "bán kính co 1.5D", "đồng mức 0,5 m", "tỉ lệ 1:500", "cọc chi tiết 20 m", "trắc ngang rộng 15 m"… | Thêm `ShortNames` (Việt + Anh, có từ loại trừ) cho thép, ống, hạ tầng. `SizeForms`: "a150" / "@150" (bỏ "Ø6" đứng trước) và "D25" / "DN25" đọc là số mm; "1500x1500" là hai số. "40d", "1:500", "2%" đọc như cũ; "1.5D" / "1,0W" nhận cho số "× cỡ ống". "lớp bảo vệ sàn", "ống thoát sàn", "thép sàn" không khớp chiều dày sàn | `KTJ22_…` (bảng 26 câu) + `KTJ22_the_stuck_letter_forms…`; bảng 27 câu KTJ-20 giữ nguyên, vẫn qua |
| KTJ-23 (nhẹ) | Số không phải cỡ vẫn tính là khách đưa: "theo bản vẽ KT-D25", "mã D25-01", "a150 sai, dùng a200", "như tầng a 150", "móng sâu 1500" | `SizeForms` chỉ đọc "a…" / "D…" khi dính liền số, không dính "-" / "_" / "/" / chữ trước hay sau, và từ ngay trước không phải "mã" / "ký hiệu" / "code" / "ref". "a 150" (chữ "a" đứng riêng) bỏ hẳn, không đọc cả là số trơn. Số khách chê trong cùng vế ("… sai", "nhầm", "bỏ", "cũ" ngay sau; "không phải", "chứ không phải", "thay vì" ngay trước) không tính; số nói thay vẫn tính. Móng: thêm "sâu" vào từ loại trừ | `KTJ23_…` (9 câu không được nhận + câu số nói thay vẫn nhận); bảng KTJ-20 / 22 giữ nguyên, vẫn qua |
| KTJ-11 (nhẹ) | Nhiều chỗ chỉ kiểm dòng code | Quyết định của cổng tách thành `ParamPlan.GateCalls` (lõi). Test hành vi: ô ⚙ tắt, phát lại macro, lệnh chỉ đọc, batch có lệnh chỉ đọc + nhiều lệnh ghi (một thẻ, mỗi số một dòng), lệnh không có số | `D_a_call…` |

**Soát các đường vào lệnh:**

| Đường | Kết quả |
| --- | --- |
| Gọi thẳng (`HandleAsync`) | `Enforce` trước khi chạy, kết quả có `plan_numbers_applied` |
| Lệnh con của `batch_execute` | `Enforce` từng lệnh con; kết quả batch có `plan_numbers_applied` (`BatchCollector.Forced`) |
| `batch_files` | Chỉ chạy các việc soát / chuẩn / block / PDF / bảng trên file khác, không có số trong danh mục; không đi qua lệnh vẽ có số |
| Phát lại macro | Dùng số lúc ghi (`_numbers`), thẻ không ép (đã chốt ở I4, người rà điểm 2) |
| Các lệnh gọi handler bên trong (`insert_library_block` dựng lại tham số, `trace_image` tự gọi) | Cùng lệnh, đã qua `Enforce` ở đầu |

Test hành vi chạy ở lõi (`Enforce`, `BatchCollector`, `Params.Num` sau khi ép). Đường dispatcher (gọi thẳng / batch) kiểm bằng dòng
code, vì dispatcher cần AutoCAD.

## Quyết định tự chọn (theo cách chọn của luồng chính, 02/12)

- KTJ-02: bỏ đường dẫn / tên file; số chỉ tính cho mục được gọi tên ngay trước nó trong cùng vế. Tên mục phải đủ các từ chính (vd
  "bậc cao 150" là chiều cao bậc, không phải rộng bậc). Khách viết khác tên mục thì thẻ hỏi (an toàn hơn đoán).
- KTJ-04: thiếu `type` mái thì theo kiểu mặc định của lệnh (4 dốc).
- KTJ-06 → KTJ-15 (theo cách luồng chính chọn): thẻ có ô đã sửa mà khách gõ đồng ý thì dùng số đã sửa; gõ câu khác thì giữ thẻ mở và nhắc.
- KTJ-20: mơ hồ thì không tính là khách đưa (hỏi thừa còn hơn lọt). "mái dày 120" tính cho cả mái bằng lẫn bản mái dốc (cùng tham số `thickness`); "cửa rộng 900" là cửa đi (không phải cửa sổ / cửa trượt). Nhóm thép / ống / hạ tầng: có tên ngắn từ KTJ-22; "tỉ lệ 1:500" không nói trắc dọc / trắc ngang thì là tỉ lệ in mặt bằng tuyến; "đồng mức 0,5 m" tính cho cả ba khoảng cao đều (cùng tham số `interval`).
- KTJ-07: chỉ duyệt / ép các dòng đã hiện; dòng ẩn để cổng hỏi ở thẻ sau.

## Con số chờ chủ dự án duyệt

Không có số mới.

## Đã kiểm

- Lõi **1954 / 1954** sau KTJ-23 (1943 sau KTJ-22; 1913 sau KTJ-20; 1879 sau KTJ-14, 15; 1870 trước đó): thêm test KTJ-01, 02, 04 / 05, 06 / 07; test D đổi từ kiểm dòng code sang hành vi `GateCalls`; sửa câu thử của các test số khách đưa theo luật KTJ-02.
- Trợ lý **482 / 482**, `# fail 0`. Build `net48`, `net8.0-windows`, `net10.0-windows`: 0 lỗi.

## Chưa kiểm

- AutoCAD thật, Claude thật.

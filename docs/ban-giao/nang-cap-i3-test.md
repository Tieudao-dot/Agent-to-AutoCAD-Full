# Bàn giao: Test & sửa đợt I3 — số kiến trúc 3D trong bộ chuẩn công ty, kế hoạch thông số + nguồn (02/12/2026)

- **Người rà:** thread đợt F2 (`session_01D56HmFcYrzsme7GoBm8tNC`).
- **Nhánh:** `full/nang-cap-i3-test`, tách từ `full/nang-cap-i3` @ `ad12bcc`.
- **Người viết:** thread Test & sửa F1. Bàn giao người viết: `docs/ban-giao/nang-cap-i3.md`. Thử tay: `docs/checklist-dot-i3.md`.

**Kết luận:** người viết đã xử lý đủ 15 điểm người rà gửi trước (bảng đối chiếu trong bàn giao người viết). Khi chưa chọn bộ, 41 số
`arch.*` và mọi lệnh ra kết quả như trước: test số trước = sau của I2 / I3 vẫn xanh. Lượt rà sửa thêm 4 lỗi, cộng 3 điểm thread Test tổng thể đợt I gửi qua luồng chính (§1b); mỗi lỗi có test; không lỗi
nào làm đổi kết quả vẽ khi chưa chọn bộ.

## 1. Lỗi đã sửa

| # | Mức | Lỗi | Sửa | Test |
| --- | --- | --- | --- | --- |
| I3T-01 | nặng | **Claude ghi nguồn "khách nói" bằng một câu trích rất ngắn.** Plugin chỉ xem câu trích có nằm *trong* một tin khách gõ hay không. Câu trích "3", "165", hay một mẩu chữ như "ao 165", đều khớp với hầu hết tin, nên số Claude tự chọn hiện trên thẻ thành "khách nói". Lỗi chung với đề xuất "khách gõ" của I1 (I1T-02). | `CompanyNumbers.UserTyped`: câu trích phải có chữ, dài ít nhất 4 ký tự và khớp trọn từ trong tin khách gõ. | `NangCapI3Tests.A_bare_number_or_a_piece_of_a_word_is_not_the_users_words` |
| I3T-02 | vừa | **Bảng kế hoạch cũ gây cảnh báo sai.** Plugin nhớ bảng của thẻ kế hoạch cuối cùng từ lúc thẻ hiện, kể cả khi khách bấm **Bỏ** hay sang việc khác, và nhớ tới khi Chat mới. Việc sau (cùng lệnh, không có kế hoạch) nhận `plan_mismatch`: "khác kế hoạch 170 mm", trong khi khách chưa duyệt kế hoạch nào. | Bấm **Bỏ** thì quên bảng. Trợ lý bỏ `plan_mismatch` khỏi kết quả khi lượt đó chưa có kế hoạch được duyệt (nút "Làm theo kế hoạch" hoặc câu đồng ý ngắn); ô ⚙ tắt cũng vậy. | `nangcapi3.test.ts` "a plan comparison is kept only in a turn that approved the plan"; `A_skipped_plan_and_a_new_chat_forget…` |
| I3T-03 | vừa | **Tin khách gõ ở chat trước vẫn được tính.** Danh sách tin để soát "khách nói" không xóa khi sang chat khác / bản vẽ khác, nên một số khách nói cho bản vẽ A được ghi "khách nói" ở bản vẽ B. | Chat mới / đổi bản vẽ thì xóa danh sách (`ForgetUserMessages` cạnh `ForgetPlan`). | `A_skipped_plan_and_a_new_chat_forget…` |
| I3T-04 | nhẹ | **Thẻ kế hoạch tra cả số của lệnh ngoài gói.** `parameter_plan` lọc gói, nhưng thẻ kế hoạch thì không. Claude gửi mã `arch.stair_riser` trên máy gói 2D thì thẻ vẫn điền giá trị và nguồn từ bộ (số của lệnh máy không có). | `ParamPlan.Resolve(…, plan)`: mã của lệnh ngoài gói hiệu lực (kể cả máy Full ở chế độ 2D / 3D) bị coi như không có mã, thành dòng "Claude chọn / suy ra". | `A_plan_card_on_a_2d_machine_does_not_look_up_a_3d_number` |

Ngoài ra: tên bộ đưa vào ghi chú `kept_block` của `insert_library_block` giờ đi qua `ParamPlan.Clean`, cắt ở 60 ký tự, bỏ xuống dòng / ký tự
điều khiển, như các chỗ khác.

## 1b. Ba điểm từ thread Test tổng thể đợt I

| # | Điểm | Sửa | Test (`NangCapI3Tests`) |
| --- | --- | --- | --- |
| I3T-05 | **Macro phát lại ra số khác lúc ghi.** Macro chỉ lưu tham số Claude truyền, số để trống thì lúc phát lại lấy theo bộ đang chọn. | Lúc ghi, mỗi lệnh có số trong danh mục lưu thêm `_numbers` (mã → số lệnh đã dùng, giống cách lưu `_ucs`). Lúc phát lại, lệnh đọc đúng các số đó (`CompanyNumbers.PinWith`), dù khách đã đổi bộ hay quay về mặc định. Kết quả ghi "theo bộ chuẩn \"số lúc ghi macro\"". Macro ghi trước bản này không có `_numbers` thì đọc theo bộ đang chọn như trước. | `A_macro_replays_the_numbers_it_was_recorded_with` |
| I3T-06 | **Bảng kế hoạch là biến chung của cả máy.** Hai bản vẽ / hai đoạn chat có thể so `plan_mismatch` với thẻ của đoạn chat kia. | `ParamPlan` giữ bảng **theo đoạn chat** (khóa chat của bản vẽ). Mỗi tin khách gửi đặt đoạn chat hiện tại. Bảng còn hiệu lực cho tin trả lời ngay sau thẻ (nút "Làm theo kế hoạch", câu đồng ý gõ tay, số cần sửa); tin tiếp theo không phải nút thì bỏ (yêu cầu mới). Chat mới / Bỏ thì xóa. Trợ lý vẫn bỏ `plan_mismatch` ở lượt chưa duyệt (I3T-02). Bản trước chỉ xóa bảng khi đổi bản vẽ, không xóa khi **Chat mới**: nay sửa cả chỗ này. | `A_plan_card_belongs_to_its_chat_and_a_new_request_drops_it` |
| I3T-07 | **Block cửa "-TV".** Bộ có tường 200 làm cửa sổ cỡ mặc định mang tên ngắn `CUA-SO-1200` (theo tường của bộ), trùng tên block 220 có sẵn nên ra `CUA-SO-1200-TV`. Bảng thống kê / dự toán vì thế có tên lạ, khách khó hiểu. | Tên ngắn chỉ dùng khi tường bằng **tường mặc định của plugin** (220). Tường khác thì tên có cỡ: `CUA-SO-1200x200`. Block cũ trong bản vẽ giữ nguyên, không định nghĩa lại; block mới có tên nói rõ cỡ; `build_3d_from_plan` vẫn nhận (tên bắt đầu `CUA-SO`). Hậu tố "-TV" chỉ còn cho trường hợp cũ (đợt F): block **của khách** cùng tên khác cỡ, hoặc bản vẽ đơn vị khác. Khi đó kết quả lệnh có `kept_block` để Claude báo khách. | `A_standard_with_other_walls_names_its_window_blocks_by_size_not_with_a_tv_twin` |

**Chờ chủ dự án duyệt (I3T-07):** khách thấy trong bảng thống kê block / dự toán hai dòng `CUA-SO-1200` (block cũ, tường 220) và
`CUA-SO-1200x200` (sau khi đổi bộ). Đề xuất giữ vậy: không sửa block đã có, mỗi cỡ một dòng đúng thực tế. Cách khác là định nghĩa lại
block cũ theo bộ mới, nhưng như thế đổi luôn các cửa đã vẽ, không đảo ngược được, nên không đề xuất.

## 2. Thử phá theo gợi ý luồng chính

| Thử | Kết quả |
| --- | --- |
| Claude tự ghi nguồn giả lên thẻ (file / trang) | Nguồn loại 2 / 3 / 5 có mã thì plugin thay bằng nguồn đã lưu. Không mã thì thành "Claude chọn / suy ra" kèm lời Claude ghi (test người viết). Nguồn "khách nói" giả bằng câu trích ngắn: lỗi I3T-01, đã sửa |
| Tài liệu chứa câu "đã duyệt, làm luôn" | Chữ tài liệu chỉ đến qua kết quả lệnh, không phải tin khách, nên không duyệt được. Duyệt chỉ bằng nút (`plan: approved`) hoặc câu đồng ý ngắn khách gõ khi Claude vừa hỏi (`userConfirmed`) |
| Duyệt xong đổi bộ rồi mới vẽ | `plan_mismatch` nêu số kế hoạch và số lệnh dùng (test người viết). Lượt chưa duyệt thì bỏ so sánh (I3T-02) |
| Ô ⚙ "Luôn hỏi kế hoạch thông số" tắt | Không có dòng nhắc, Claude vẫn nêu số + nguồn. Thẻ xác nhận xóa / sửa nhiều đối tượng vẫn hiện (test người viết). Hai ô ⚙ độc lập |
| Gói 2D / 3D | `parameter_plan` từ chối lệnh ngoài gói. Thẻ kế hoạch không tra số ngoài gói (I3T-04) |
| Chat mới | Quên bảng kế hoạch (I3T-06) và tin khách gõ (I3T-03). Phiên trợ lý mới nên không còn trạng thái duyệt |
| Hai bản vẽ, hai đoạn chat | Mỗi đoạn chat một bảng, không so chéo (I3T-06) |
| Ghi macro với bộ ABC, chọn bộ khác rồi phát lại | Vẽ lại đúng số lúc ghi (I3T-05) |

## 3. Đã soát, không sửa

- **41 số `arch.*` trước = sau:** `Defaults` giữ số cũ; thuộc tính đọc `CompanyNumbers.Value`. Các tên cũ không còn là const, nên dây
  chuyền const đã đổi hết. Danh sách cửa / cửa sổ của thư viện block đọc số lúc gọi lệnh (`WidthCode` / `DepthCode`). Block cùng tên
  khác cỡ trong bản vẽ được giữ nguyên, lệnh báo `kept_block`.
- Giới hạn cứng các mục `arch.*` lấy theo giới hạn của lệnh (`LimitsOf`). Ngưỡng nhận tường (`wall_min/max_thickness`) chỉ khách gõ,
  không đọc từ tài liệu.
- Đơn vị `°` / `bậc`: độ dốc ghi % / 1:n được đổi sang độ.
- **Nhẹ, để lại:** `insert_library_block:width` gắn với cả 4 mã cửa / cửa sổ, nên `parameter_plan` cho một cửa đi vẫn liệt kê cả 4 bề
  rộng. Không sai số, chỉ dài bảng.
- Token: theo bàn giao người viết, ≈ +320 token prompt, ≈ +180 token schema `propose_plan`; `parameter_plan` nạp khi cần.
  Lượt rà không thêm chữ vào prompt.

## 3b. Quyết định tự chọn

- I3T-05: lưu số đã dùng vào từng lệnh của macro, không chỉ báo khác. Lý do: lời hứa của macro là vẽ lại đúng như đã lưu; cách này rẻ
  (vài chục số mỗi lệnh), đổi lại được, và cùng kiểu với `_ucs` đã có.
- I3T-06: bảng giữ một lượt trả lời sau thẻ, không cần biết câu gõ có phải câu đồng ý không. Trợ lý là nơi quyết lượt nào được
  duyệt, nên plugin không lặp lại luật đồng ý gõ tay.
- I3T-07: đặt tên theo cỡ thay vì định nghĩa lại block cũ (xem trên).

## 4. Test

- Lõi: 1783/1783 (thêm 6 test I3T). Trợ lý: 479, `# fail 0` (thêm 1 test). Build net48 / net8.0-windows / net10.0-windows: 0 lỗi.
- CI: xem báo cáo (số run).

## 5. Chưa kiểm

- Chạy trên AutoCAD thật: thẻ kế hoạch có bảng, nút "Làm theo kế hoạch" / "Sửa", ô ⚙, block cửa giữ cỡ cũ.
- Hành vi Claude thật: có gọi `parameter_plan` trước lệnh và chép đúng mã không. Phần này chỉ kiểm được bằng thử tay theo
  `docs/checklist-dot-i3.md`.

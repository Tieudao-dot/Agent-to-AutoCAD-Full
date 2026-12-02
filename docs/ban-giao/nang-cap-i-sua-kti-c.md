# Bàn giao: sửa lỗi sau kiểm tra độc lập đợt I — phần I1 (02/12/2026)

- **Người sửa:** thread đợt F2 (`session_01D56HmFcYrzsme7GoBm8tNC`).
- **Nhánh:** `full/nang-cap-i-sua-kti-c`, tách từ `full/nang-cap-i3-test` @ `9776927`. Thread Test tổng thể đợt I gộp vào
  `full/nang-cap-i-tong-the` và chạy CI.
- Hai lỗi nặng thread kiểm tra độc lập báo sớm (chưa có mã KTI; tạm ghi KTI-I1-a / b, đổi theo báo cáo đầy đủ khi có).

## 1. Lỗi đã sửa

| Mã | Lỗi | Sửa | Test (`NangCapISuaKtiCTests`) |
| --- | --- | --- | --- |
| KTI-I1-a | **Nhập bộ chỉ có số làm mất phần bản vẽ.** Nhập file bộ chuẩn chỉ có số đè lên bộ cùng tên đã học từ bản vẽ mẫu (H4) thì xóa sạch layer / kiểu chữ / khung tên / file mẫu của bộ đó, thẻ không báo. | `CompanyNumbers.Save`: phần bản vẽ chỉ lấy từ file khi **file có phần bản vẽ**. File chỉ có số thì giữ nguyên layer / kiểu chữ / khung tên của bộ, chỉ thêm các số được tích. Thẻ nhập nói rõ (qua `Tr`, có tiếng Anh): **đỏ** "Lưu sẽ thay layer / kiểu chữ / khung tên của bộ … bằng phần trong file" khi file có phần bản vẽ và bộ đã có, hoặc "File chỉ có số: layer / kiểu chữ / khung tên của bộ … giữ nguyên". Chiều ngược lại (file chỉ có layer, đè lên bộ đã có số): số của bộ giữ nguyên. | `Importing_numbers_only_keeps_the_layers…`, `Importing_layers_onto_a_standard_with_numbers_keeps_its_numbers…` |
| KTI-I1-b | **Số ngoài gói được dùng mà khách chưa thấy.** Nhập bộ trên máy gói 2D, hoặc máy Full ở chế độ 2D: số của lệnh ngoài gói (bậc thang, móng…) không hiện trên thẻ nhưng vẫn được lưu như số đã duyệt. Đổi sang chế độ "Cả hai" là dùng luôn. | Số không hiện trên thẻ được lưu với cờ **`pending`** (chưa duyệt): giữ trong bộ (máy khác của công ty có thể cần), **không lệnh nào dùng**. Áp dụng cho `Value`, `Source`, ghi chú "theo bộ chuẩn…", danh sách `show`, nguồn trên thẻ kế hoạch. Thẻ nhập ghi "Còn N số của lệnh ngoài gói / chế độ đang dùng: giữ lại nhưng chưa áp…". Hành động mới **`company_numbers {action: review_pending, name}`** hiện các số chờ duyệt lên thẻ khi máy / chế độ có lệnh đó. Lưu thì số được tích mới dùng; số không tích vẫn chờ. `show` nhắc Claude khi bộ còn số chờ duyệt. Cờ lưu trong `standard.json` (`"pending"`); file cũ không có cờ thì đọc như cũ. | `Numbers_of_tools_outside_the_plan_are_kept_unreviewed…`, `The_pending_flag_survives_saving…` |

**Đã soát cùng lỗ:** "học từ tài liệu" và "sửa tay" (đề xuất `from_user`) đều qua `BuildReview`, vốn đã loại mã của lệnh ngoài gói
hiệu lực (kể cả máy Full ở chế độ 2D / 3D), nên không lưu được số khách chưa thấy. Đã thêm test cho cả hai đường
(`Learning_from_a_document_and_a_typed_number_cannot_save_a_number_outside_the_plan`).

## 2. Quyết định tự chọn

- KTI-I1-b: **giữ số ngoài gói ở trạng thái chờ duyệt** thay vì bỏ hẳn khi nhập. Lý do: máy 3D của cùng công ty vẫn cần số đó; giữ
  thì không mất dữ liệu, chờ duyệt thì không số nào được dùng khi khách chưa thấy. Đổi lại được: xóa cờ hoặc nhập lại file.
- KTI-I1-b: duyệt số chờ bằng **hành động riêng `review_pending`** (dựng lại thẻ duyệt sẵn có), không tự hiện thẻ khi đổi chế độ.
  Đây là cách rẻ, không thêm luồng giao diện mới. Claude được nhắc qua kết quả `show`.
- KTI-I1-a: nhập đè **luôn giữ số của bộ** khi file chỉ có layer (như trước); file có phần bản vẽ thì thay phần bản vẽ, thẻ báo đỏ
  trước khi Lưu (không hỏi thêm thẻ khác).

## 3. Test

- Lõi: 1788/1788 (thêm 5 test). Trợ lý: 479, `# fail 0` (`nangcapi1.test.ts` thêm `review_pending` vào danh sách hành động).
- Build net48 / net8.0-windows / net10.0-windows: 0 lỗi.
- CI: chưa chạy riêng; thread Test tổng thể đợt I gộp và chạy CI.

## 4. Chưa kiểm

- Thẻ nhập trên AutoCAD thật: dòng đỏ / dòng xám mới, nhập trên máy gói 2D rồi đổi chế độ "Cả hai", `review_pending`.

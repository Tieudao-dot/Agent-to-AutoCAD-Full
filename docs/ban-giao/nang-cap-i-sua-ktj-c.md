# Bàn giao: Sửa KTJ phần I5, sau kiểm tra độc lập đợt I4 + I5 (02/12/2026)

- **Thread:** đợt F2 (`session_01D56HmFcYrzsme7GoBm8tNC`), người đã rà I5.
- **Nhánh:** `full/nang-cap-i-sua-ktj-c`, tách từ `full/nang-cap-i-tong-the` @ `35fa9da`.
- **Không chạy CI riêng:** thread đợt F1 gộp nhánh này vào nhánh tích hợp rồi chạy CI.

## Đang dở

- Lượt 1: KTJ-08, KTJ-09. Lượt 2 (sau soát lại, đã gộp `full/nang-cap-i-tong-the` @ `207841b`): KTJ-16, KTJ-17. Mỗi lỗi có test.
- Lượt 3 (gộp `full/nang-cap-i-tong-the` @ `307b5ac`): KTJ-18.
- Đã chạy sau lượt 3: lõi 1885/1885, trợ lý 482 `# fail 0`, build 3 target không lỗi.
- Đã push, đã báo commit cho luồng chính.

## 1. Lỗi đã sửa

| Mã | Mức | Lỗi | Cách sửa | Test (`NangCapISuaKtjCTests`) |
| --- | --- | --- | --- | --- |
| KTJ-08 | nhẹ | **File kéo vào chat được nhớ suốt phiên AutoCAD, và mọi file trong thư mục khung chat đều tính là "đính kèm".** Kéo `D:\Khac\QD.pdf` vào chat của bản vẽ A thì từ đó file này được đọc ngay, không hỏi. Vẫn vậy khi khách đã xóa đường dẫn khỏi ô nhập, khi bấm Chat mới, hay khi sang bản vẽ B. | Kéo file vào ô nhập chỉ chèn đường dẫn và ghi nhận tạm (`StageUserFile`). Khi tin được gửi, file nào có đường dẫn trong tin mới tính là file của khách (`CommitStaged`). Chat mới hay đổi bản vẽ thì xóa danh sách (`ForgetUserFiles`, gọi cùng chỗ `ForgetUserMessages`). `MayRead` thôi coi cả thư mục khung chat (dùng chung mọi đoạn chat) là đính kèm. Bản chép về máy của file khách kéo từ mạng được ghi nhận riêng cho đoạn chat đã gửi file đó. | `KTJ08_…`. Sửa hai test cũ cho khớp: `NangCapI5Tests` (dòng kéo file) và `NangCapI5TestTests.I5T02` (bản chép) |
| KTJ-09 | nhẹ | **Khách bấm Không trên thẻ "Cho phép đọc file …?" nhưng lệnh khác vẫn đọc được file đó:** `trace_image` (trang PDF thành ảnh), `terrain` (Excel / CSV), `compare_drawings`. | Plugin nhớ các file trên thẻ mà khách bấm Không, trong đoạn chat đó (`DocumentAccess.RefuseCard`). Ba lệnh trên đều kiểm đường dẫn qua `CheckPathAllowed`, nên chỗ này từ chối đúng các file đó, lời từ chối rõ cho Claude (`RefusedMessage`). Riêng `company_numbers` thì hỏi lại bằng thẻ: khách bấm Đồng ý ở thẻ sau thì bỏ lệnh cấm. Khung chat ghi một dòng "Cậu không cho đọc file …: trong đoạn chat này plugin không đọc file đó bằng lệnh nào.", có bản tiếng Anh. Chat mới thì quên. Không thêm thẻ mới cho ba lệnh kia. | `KTJ09_…` |
| KTJ-16 | nhẹ | **Bấm nút trên một thẻ làm mất file đang chờ trong ô nhập.** `CommitStaged` chạy trong `Send`, nên chạy cả với tin plugin tự soạn ("Làm theo kế hoạch.", "Đồng ý", "Bỏ thẻ thông số…"), và mỗi lần chạy xóa hết danh sách chờ. Khách kéo PDF vào ô nhập (chưa gửi), bấm nút một thẻ, rồi gửi tin có đường dẫn đó: file không còn tính là kéo vào, nên plugin hỏi thừa. | `CommitStaged` chỉ chạy cho tin khách tự gõ và gửi (trước `Send(m, false)` trong đường gửi của ô nhập). Hàm chỉ bỏ khỏi danh sách chờ những file có đường dẫn trong tin; file còn lại vẫn chờ. | `KTJ16_…` |
| KTJ-17 | nhẹ (nghi vấn) | **Khách gõ "không" để trả lời thẻ đọc file thì lệnh cấm không được ghi**, chỉ nút Không mới ghi. `trace_image` / `terrain` vẫn đọc được file đó nếu Claude thử. | Plugin nhớ thẻ hỏi gần nhất chưa trả lời bằng nút (`_openConfirmId`). Tin gõ tiếp theo được coi là từ chối nếu ngắn (≤ 12 từ) và có từ từ chối ("không", "ko", "đừng", "thôi", "khỏi", "hủy", "no", "don't", "cancel", "stop"…; `DocumentAccess.IsTypedRefusal`). Khi đó plugin gọi `RefuseCard` cho các file của thẻ, giống nút Không, và hiện cùng dòng ghi chú. Tin dài hoặc không có từ từ chối thì không cấm gì. | `KTJ17_…` |
| KTJ-18 | vừa | **Luật ở KTJ-17 bắt quá rộng.** Chỉ cần một từ trong danh sách ("k", "t", "dung", "thôi", "no", "not", "don"…) là câu ≤ 12 từ bị coi là từ chối. Các câu đồng ý như "ok đọc đi, t cần số", "thôi được, đọc đi", "không sao, đọc đi", "no problem, read it", "don't worry, go ahead" bị ghi là từ chối, ghi chú nói ngược ý khách, và ba lệnh đọc file từ chối tới hết đoạn chat. | Câu chỉ là từ chối khi **chính nó** là câu từ chối: tối đa 8 từ, từ đầu là từ từ chối ("không", "ko", "thôi", "hủy", "khỏi", "đừng", "no", "don't", "cancel", "stop"). Mọi từ khác phải là từ từ chối hoặc từ nói về việc đọc file đó ("đọc", "file", "đó", "nhé", "read", "it"…). Có bất kỳ từ nào khác ("ok", "đi", "được", "sao", "cần", "go", "k", "t"…) thì không ghi lệnh cấm; thẻ vẫn là câu hỏi. Bỏ hẳn "k", "t", "dung", "not", "don". | `KTJ17_…` (thêm đủ các câu trên: các câu đồng ý / mơ hồ ra không-từ-chối; "không", "ko đọc", "thôi khỏi", "hủy", "no", "don't read it", "Không, đừng đọc file đó" ra từ chối) |

**Bỏ qua, ghi lại:** đường dẫn viết bằng tên ngắn 8.3 (`PROGRA~1`) không khớp khóa của file bị cấm. Đường dẫn như vậy luôn bị hỏi
bằng thẻ đọc file (I5), nhưng ba lệnh kia so theo chữ, nên một tên ngắn của file đã bị cấm vẫn qua được. Chỉ xảy ra khi Claude tự
đổi sang tên ngắn, nên để lại.

## 2. Quyết định tự chọn

- KTJ-08: một file kéo vào được tính là đã gửi khi chữ của tin có đúng đường dẫn đó. Khách sửa đường dẫn trong ô nhập (ví dụ đổi
  tên file) thì file đó không tính là đính kèm: plugin hỏi bằng thẻ. Như vậy an toàn hơn.
- KTJ-08: ảnh dán / kéo vào chat vẫn được ghi nhận lúc gửi, như trước (KFG-40). Nay ảnh cũng chỉ thuộc đoạn chat đã gửi nó.
- KTJ-09: lời từ chối gửi Claude viết bằng tiếng Anh như mọi lời từ chối khác của lệnh; Claude nói lại với khách bằng ngôn ngữ của
  khách. Dòng khách thấy trong khung chat đi qua `Tr`, có trong `LangEn`.
- KTJ-17 / 18: luật nằm ở plugin, không lấy kết quả từ trợ lý. Lý do: trợ lý chỉ có luật cho câu đồng ý gõ tay, chưa có luật cho câu
  từ chối; tách hướng ngược lại sang trợ lý thì phải sửa thêm giao thức. Luật plugin chỉ nhận câu chắc chắn là từ chối. Không chắc thì
  không cấm: thẻ vẫn là câu hỏi, và Claude vẫn không đọc được file khi chưa có nút Đồng ý.

Không có con số mới chờ chủ dự án duyệt.

## 3. Test

- Lõi 1885/1885 (thêm 4 test, mở rộng test KTJ-17 cho KTJ-18, sửa 2 test cũ cho khớp cách mới). Trợ lý 482, `# fail 0`.
- Build net48 / net8.0-windows / net10.0-windows: 0 lỗi.
- CI: chưa chạy riêng; thread đợt F1 chạy sau khi gộp.

## 4. Chưa kiểm

- Chạy trên AutoCAD thật:
  - kéo file vào rồi xóa đường dẫn, gửi tin khác: có thẻ hỏi;
  - Chat mới rồi nhờ đọc file đã kéo ở chat trước: có thẻ hỏi;
  - bấm Không rồi nhờ `terrain` đọc cùng file: bị từ chối, có dòng ghi chú.

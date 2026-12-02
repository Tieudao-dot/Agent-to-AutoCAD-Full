# Báo cáo đợt I: bộ chuẩn công ty học số từ tài liệu + kế hoạch thông số (02/12/2026)

*Luồng chính viết. Đợt I làm theo yêu cầu "làm cách 2" và quy tắc cậu thêm ngày 02/12: nhận việc xong phải đưa kế hoạch thông
số để khách xác nhận rồi mới làm, và nêu rõ số lấy từ tài liệu nào.*

## 1. Kết quả

| Việc | Trạng thái |
| --- | --- |
| I1: bộ chuẩn công ty học số từ tài liệu (kết cấu, ống, hạ tầng), gộp với chuẩn công ty học từ bản vẽ mẫu | Xong, có thread khác rà |
| I2: gom 40 số kích thước 3D kiến trúc về một chỗ, không đổi kết quả | Xong, có thread khác rà |
| I3: 41 số 3D kiến trúc theo bộ chuẩn; kế hoạch thông số + nguồn cho mọi lệnh có số mặc định | Xong, có thread khác rà |
| Test tổng thể | Xong, sửa 1 lỗi chéo |
| Kiểm tra độc lập bằng agent mới | 40 lỗi, 40 sửa đúng; soát lại 3 lượt |
| Bộ cài thử bản 8, không hết hạn | Xong, CI xanh |

- Nhánh tích hợp: `full/nang-cap-i-tong-the`, commit nguồn chốt `cfea555`.
- CI trên `cfea555` (run 46846218025), luồng chính tự đọc log: trợ lý 480 đạt / 0 lỗi; lõi 1832 đạt / 0 lỗi; build đủ ba
  phiên bản AutoCAD.
- Khi khách chưa chọn bộ chuẩn nào, mọi lệnh cho kết quả y như cuối đợt H. Có test so từng số.

## 2. Bộ cài thử bản 8

- File: `AgentToAutoCADFull-ThuNoiBo-nang-cap-8-0.9.4` (141,7 MB), GitHub giữ tới 02/03/2027.
- Tải (cần đăng nhập GitHub): <https://github.com/Tieudao-dot/Agent-to-AutoCAD-Full/actions/runs/46848852490>, kéo xuống mục
  **Artifacts**. Thread "Lưu trữ bộ cài" giữ link và hướng dẫn cài.
- Nhánh `full/ban-thu-noi-bo` @ `01aa293`, gồm đúng commit nguồn chốt `cfea555` và phần bỏ hạn dùng.
- CI run 46848852490, luồng chính tự đọc log: trợ lý 480 đạt / 0 lỗi; lõi 1840 đạt / 0 lỗi (1832 của nguồn + 8 test của bản
  thử, trong đó có test "không có hạn").
- Đã kiểm file: GitHub có file, chưa hết hạn lưu, và cấp được link tải. Tớ không tự tải thử được 141 MB từ máy của tớ vì mạng
  ở đây chặn máy chủ lưu file của GitHub; cậu tải mà lỗi thì báo tớ.
- Một lượt CI trước đó của nhánh bộ cài (run 46846263556) đỏ và không dùng: nó build từ commit nguồn cũ `db5291c`, xem mục 9.

**Lưu ý:** từ bản 8 bộ cài thử không hết hạn và vẫn bỏ qua kích hoạt (cậu chốt 02/12). Ai có file là dùng được mãi, nên chỉ
giữ nội bộ, không gửi ra ngoài.

## 3. Khách dùng thế nào

1. Khách gõ, ví dụ: "học số mặc định từ file `Quy dinh ABC.pdf`, lưu bộ ABC". Plugin đọc được PDF có chữ, Word `.docx`,
   Excel `.xlsx`, `.txt`, `.csv`. Trang scan thì Claude đọc từ ảnh và thẻ ghi rõ "đọc từ ảnh, kiểm kỹ".
2. Plugin hiện thẻ duyệt: mỗi số một dòng, kèm số đang dùng, số trong tài liệu, câu gốc và số trang. Số ngoài khoảng hợp
   lý tô đỏ và không tự tích. Chưa bấm **Lưu** thì chưa số nào được dùng.
3. Bộ chuẩn có tên, chọn trong ⚙ hoặc nói với Claude. Xuất ra file để gửi đồng nghiệp, máy kia nhập vào là dùng. Xóa bộ làm
   được ở mọi gói, qua thẻ xác nhận.
4. Khi khách giao việc có dùng số mặc định, Claude đưa thẻ kế hoạch có bảng **Thông số** (số, giá trị, nguồn) với ba nút
   **Làm theo kế hoạch / Sửa / Bỏ**. Bản vẽ chưa đổi cho tới khi khách bấm.
5. Kết quả lệnh kèm danh sách số đã dùng và nguồn, ví dụ "lớp bảo vệ 30 mm theo bộ chuẩn ABC".

Sáu loại nguồn trên thẻ: khách nói trong chat; bộ chuẩn của khách (file, trang, câu gốc); chuẩn công ty học từ bản vẽ mẫu;
đọc từ bản vẽ đang mở; mặc định plugin (kèm tên tiêu chuẩn nếu có); Claude tự chọn (tô màu cảnh báo, nhãn "chưa có nguồn").
Chữ nguồn do plugin dựng, Claude không tự ghi được tên file hay số trang.

## 4. Việc cậu cần làm

### 4a. Thử trước (khoảng 25 phút)

Mục I-0 của khối "Đợt I" trong `docs/checklist-tong-the.md` trên nhánh tích hợp. Ba mục tớ đề nghị thử đầu tiên, vì đây là
ba chỗ chưa ai kiểm được:

| Mục | Làm gì | Vì sao |
| --- | --- | --- |
| I-0-9, I-0-1, I-0-2 | Đưa 2–3 file thật của công ty (PDF xuất từ Word, từ AutoCAD, từ phần mềm dự toán; một file Word; một file Excel) và nhờ "học số từ file này". So vài con số trên thẻ với file | Bộ đọc tài liệu mới chỉ thử với file dựng trong test. Lượt kiểm tra độc lập tìm ra 4 lỗi nặng ở đây (đã sửa); còn một nghi vấn chưa chốt được nếu không có file thật: vài phần mềm xuất PDF đặt chữ rời, số có thể bị tách ("2 5 mm") hoặc dính |
| I-0-5, I-0-6 | Chọn một bộ chuẩn rồi nhờ "dựng cầu thang chữ L", "vẽ thép dầm 220×400 nhịp 5 m" | Chưa ai thử với Claude thật: Claude có đưa thẻ kế hoạch trước khi vẽ không, nguồn ghi có đúng không |
| I-0-3, I-0-4 | PDF scan; PDF có mật khẩu; file `.doc` cũ; file rất lớn | Xem Claude có báo rõ và AutoCAD có bị treo không |

### 4b. Điểm cần cậu chốt

Bảng đầy đủ: `docs/dot-i-cho-duyet.md` mục 1 (nhánh tích hợp). Tớ viết lại bằng lời thường; cậu không nói gì thì giữ theo
cột "Đang làm".

| # | Điểm | Đang làm | Lựa chọn khác |
| --- | --- | --- | --- |
| 1 | Claude quên đưa kế hoạch thì sao | Lệnh vẫn chạy; plugin nhắc Claude kể lại số đã dùng + nguồn và hỏi khách có đổi không | Chặn cứng: lệnh có số mặc định mà chưa duyệt kế hoạch thì không chạy. Khoảng nửa ngày làm; rủi ro chặn nhầm khi chạy nhiều lệnh một lần hoặc phát lại macro |
| 2 | Sàn dày mặc định | Chưa chọn bộ chuẩn: Claude theo hướng dẫn nội bộ dùng 120; lệnh gọi trực tiếp để trống thì 150. Có bộ chuẩn thì cả hai theo bộ | Chốt một số cho cả hai (thread đề xuất 120 cho nhà ở) |
| 3 | Plugin đọc file ở đâu | Đọc được mọi file PDF / Word / Excel / `.txt` / `.csv` tới 30 MB ở bất kỳ thư mục nào khi khách nhờ, không hỏi thẻ. Chỉ đọc, không sửa file | Chỉ đọc file khách đính kèm hoặc nằm cạnh bản vẽ. Khoảng nửa giờ sửa |
| 4 | Đổi bộ chuẩn làm đổi cỡ cửa | Block cửa đã vẽ giữ nguyên; cửa mới mang tên theo cỡ (ví dụ `CUA-SO-1200x200`), nên bảng thống kê và dự toán có hai dòng cho hai cỡ | Định nghĩa lại block cũ: mọi cửa đã vẽ đổi cỡ theo, không đảo lại được |
| 5 | Số nhập trên máy gói 2D | Số của lệnh 3D trong file nhập được giữ ở trạng thái "chờ duyệt", không lệnh nào dùng. Khi máy có lệnh đó, khách nhờ "duyệt các số còn chờ" rồi bấm Lưu mới dùng | Bỏ hẳn các số đó khi nhập |
| 6 | Hai ô trong ⚙ | "Kế hoạch trước việc lớn" (đã có) và "Luôn hỏi kế hoạch thông số" (mới, bật sẵn) độc lập nhau. Tắt ô mới: không có thẻ, Claude vẫn kể số + nguồn | Gộp thành một ô |
| 7 | Giới hạn cứng | Số ngoài khoảng từ nửa cận dưới đến gấp đôi cận trên của khoảng hợp lý thì thẻ không cho lưu | Rộng hơn hoặc hẹp hơn |

**Cập nhật 02/12 ~17h20, cậu đã chốt ba điểm (đang làm ở đợt I4 + I5, sẽ có trong bản 9):**

- Điểm 1: Claude quên đưa kế hoạch thì plugin tự hiện thẻ, khách duyệt hoặc sửa xong mới vẽ.
- Điểm 2: cậu yêu cầu mọi số Claude đề xuất phải hiện rõ là đề xuất và khách sửa được; chọn "sửa ngay trên thẻ + lưu cho
  lần sau". Số đề xuất cho sàn tớ để 120 mm ở cả hai chỗ, chờ cậu duyệt.
- Điểm 3: file đính kèm hoặc nằm cạnh bản vẽ thì đọc ngay; file ở chỗ khác hiện thẻ hỏi trước.

Điểm 4–7 giữ theo cột "Đang làm" trừ khi cậu nói khác.

### 4c. Con số chờ cậu duyệt

`docs/dot-i-cho-duyet.md` (nhánh tích hợp) có test giữ bảng khớp code:

- mục 2: 20 số thường của đợt I (giới hạn file 30 MB, 60 trang mỗi lần đọc, giải nén tối đa 200 MB, 5 trang scan mỗi lần,
  bảng kế hoạch tối đa 40 dòng, câu gốc tối thiểu 4 ký tự, tối đa 20 bộ chuẩn mỗi máy…);
- mục 3: khoảng hợp lý của 97 mục số (56 kết cấu / ống / hạ tầng, 41 kiến trúc).

Đợt I không đổi số mặc định nào cậu đã duyệt trước đây. Không có số theo tiêu chuẩn kỹ thuật mới.

## 5. Quyết định tớ chọn hộ trong lúc chạy liền

Cậu dặn chạy liền, nên các điểm sau tớ chọn cách rẻ, đổi lại được:

- Không chặn cứng lệnh (điểm 1 ở bảng trên), nhưng trạng thái "đã duyệt" và chữ nguồn do plugin giữ, không tin lời Claude.
- Không tự đổi số khách đang nhận: sàn 120 / 150 giữ nguyên, đưa cậu chốt (điểm 2).
- Chạy nhiều lệnh một lần (batch) cũng phải kèm số đã dùng, nguồn và cảnh báo lệch kế hoạch. Thread viết ban đầu bỏ qua
  batch; tớ đổi lại sau khi thread kiểm tra độc lập nêu.
- Block cửa có sẵn giữ nguyên (điểm 4).
- Lượt sửa 2 giao cho một thread thay vì ba, vì toàn chỗ nhỏ và tài khoản gần ngưỡng dùng 7 ngày.

Danh sách đầy đủ của các thread: `docs/dot-i-cho-duyet.md` mục 4.

## 6. Đã kiểm gì

| Bước | Ai | Kết quả |
| --- | --- | --- |
| Rà I1 | Thread đợt F1 | Sửa 8 lỗi, 3 nặng |
| Rà I2 | Thread đợt F1 | Sửa 2 lỗi |
| Rà I3 | Thread đợt F2 | Sửa 7 lỗi, 1 nặng |
| Test tổng thể | Thread đợt F1 | Sửa 1 lỗi: danh sách nhận diện skill đã phát hành thiếu 13 mã |
| Kiểm tra độc lập lượt 1 | Thread mới | 35 lỗi: 7 nặng, 17 vừa, 11 nhẹ |
| Soát lại lượt 1 | Thread mới | 33 đúng, 2 sửa một nửa, 5 lỗi mới (1 vừa, 4 nhẹ) |
| Soát lại lượt 2 | Thread mới | 8 / 8 đúng, không lỗi mới |
| Soát lại lượt 3 | Thread mới | 4 / 4 đúng (phần code đổi sau lượt 2) |

Mỗi bước có CI riêng; luồng chính đọc log từng lượt, chỉ tính xanh khi trợ lý 0 lỗi và lõi 0 lỗi. Báo cáo kiểm tra độc lập
đầy đủ: `docs/ban-giao/kiem-tra-doc-lap-dot-i.md`.

Bảy lỗi nặng của lượt kiểm tra độc lập, đều đã sửa và soát lại đúng: nhập bộ chỉ có số làm mất layer / khung tên của bộ
cùng tên; số của lệnh ngoài gói được lưu ngầm; thẻ kế hoạch hiện được tên file và trang giả; trang dài không đọc được; Word
mất chữ và dính số; PDF có chữ bị coi là bản scan; PDF scan nhiều trang hoặc Excel lớn làm AutoCAD hết bộ nhớ.

## 7. Chưa kiểm được

- Chưa chạy trên AutoCAD thật: thẻ duyệt, thẻ kế hoạch, ô ⚙, ảnh trang scan, block cửa.
- Chưa thử với Claude thật: Claude có gọi lệnh lấy số + nguồn và đưa thẻ kế hoạch đúng luật không.
- Chưa có file Word / PDF / Excel thật của khách.

## 8. Tồn đọng

| Điểm | Mức | Ghi chú |
| --- | --- | --- |
| PDF đặt chữ rời có thể tách hoặc dính số | Chưa rõ | Cần PDF thật để chốt; mục I-0-9. Trang ra ký tự rác (phông Việt kiểu cũ) đã được coi là trang scan |
| Ô ⚙ "Luôn hỏi kế hoạch thông số" tắt mà Claude vẫn gửi thẻ có bảng thì thẻ vẫn hiện | Nhẹ, cố ý | Vô hại: khách chỉ thấy thêm thông tin |
| Ghi chú của Claude ở dòng "Claude tự chọn" vẫn có thể nhắc tên một tiêu chuẩn | Nhẹ | Nằm ở dòng nghiêng "ghi chú của Claude", dưới nhãn "chưa có nguồn" |
| Sau khi đổi bản vẽ rồi quay lại, thẻ kế hoạch cũ nếu còn bấm được chỉ tính là duyệt thường | Nhẹ | Hướng an toàn: Claude sẽ nhắc lại số + nguồn. Chưa xem trên AutoCAD |

## 9. Chỗ tớ làm chưa tốt

- **Giao build bộ cài sớm một bước.** Sau lượt soát 2 sạch, tớ giao thread bộ cài build ngay trong lúc CI của commit đó còn
  chạy. CI đỏ (1 bài test trượt trên Windows), tớ phải cho dừng; thread bộ cài đã lỡ chạy một lượt CI không dùng được.
  Nguyên nhân CI đỏ là lỗi của bài test (đếm dòng theo kiểu xuống dòng của Linux), code không lỗi. Từ giờ tớ chờ CI của commit
  nguồn xong rồi mới giao build.
- **Báo sai một lần rồi phải sửa.** Tớ báo cậu "bản sửa chỉ đổi 1 dòng test, không đụng code", vài phút sau thread đẩy thêm
  commit có đụng code (làm theo gợi ý tớ gửi trước đó). Tớ đã báo lại và cho soát thêm lượt 3.
- **Hai thread dừng khoảng một tiếng** (14h00 → 15h00) vì hết hạn mức sử dụng 5 giờ; tớ không phát hiện cho tới khi cậu nhắc.

## 10. Thời gian và chi phí

**Thời gian:** khoảng 5 giờ 45 phút, từ lúc giao I1 / I2 (khoảng 10h35) tới lúc CI bản 8 xanh (16h17). Trong đó khoảng 1
giờ hai thread đứng vì hết hạn mức 5 giờ. Ước ban đầu: 4,5–5 giờ. Khâu tốn nhất: kiểm tra độc lập và hai lượt sửa sau đó
(khoảng 2 giờ 30 phút).

**Chi phí** (chi phí cộng dồn của từng thread trừ mốc đầu đợt I; mốc đầu của ba thread cũ là số tớ ghi được gần nhất nên có
thể lệch vài đô):

| Thread | Việc trong đợt I | Khoảng |
| --- | --- | --- |
| Thread đợt F1 | Rà I1, rà I2, test tổng thể, sửa phần đọc tài liệu, gộp, lượt sửa 2 | $48 |
| Thread đợt F2 | Viết I1, rà I3, sửa phần lõi bộ chuẩn | $41 |
| Thread Test & sửa F1 | Viết I2, viết I3, sửa phần kế hoạch thông số | $39 |
| Kiểm tra độc lập đợt I | 1 lượt kiểm + 3 lượt soát | $31 |
| Bộ cài thử nội bộ | Bỏ hạn dùng, bản 8 (2 lượt CI, 1 lượt không dùng) | $8 |
| **Cộng các thread** | | **khoảng $167** |
| Luồng chính | Đề xuất, kế hoạch, điều phối, báo cáo trong ngày 02/12 | khoảng $34 |

Ước ban đầu cho các thread: $90–140. Vượt khoảng $30–75. Lý do chính: lượt kiểm tra độc lập ra 40 lỗi nên cần hai lượt sửa
và ba lượt soát (tớ ước một lượt sửa); phần kế hoạch thông số lớn hơn ước (phải dựng nguồn ở phía plugin thay vì để Claude
ghi).

**Hạn mức tài khoản:** giới hạn dùng 7 ngày đang ở mức cảnh báo; theo số hệ thống trả về thì mở lại lúc 00h00 ngày 03/12
(giờ Việt Nam). Việc nặng tiếp theo nên để sau mốc đó.

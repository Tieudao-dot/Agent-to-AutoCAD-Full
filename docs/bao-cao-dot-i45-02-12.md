# Báo cáo đợt I4 + I5 (02/12/2026): thẻ thông số sửa được + hỏi trước khi đọc file

*Luồng chính viết. Code chốt `full/nang-cap-i-tong-the` @ `e27ceab` (đầu nhánh `3870526` chỉ thêm tài liệu). Bộ cài thử
bản 9: `full/ban-thu-noi-bo` @ `7d04be6`, CI 46911488487.*

## 1. Kết quả

Cậu xem lại 7 điểm của báo cáo đợt I lúc ~17h20 và yêu cầu: *"Hiển thị con số đề xuất, khách có thể sửa lại và update.
Mọi thông số mà Claude suggest cho khách hàng đều phải nhấn rõ để khác có thể tùy chỉnh theo cá nhân họ"*. Đã làm:

- **Thẻ kế hoạch thông số (I4).**
  - Số Claude đề xuất in đậm, ghi "số đề xuất, cậu sửa được".
  - Khách sửa ngay trên ô của thẻ; số ngoài giới hạn thì ô đỏ và nút bị khóa.
  - Bấm "Làm theo kế hoạch" thì plugin **ép lệnh chạy đúng số trên thẻ**, Claude truyền số khác cũng không ăn.
  - Ô tích "Dùng số này cho các lần sau" lưu số vào bộ chuẩn đang chọn, hoặc bộ "Số riêng <ngày>" nếu chưa chọn bộ nào.
  - **Claude quên đưa thẻ thì plugin tự hiện thẻ**, khách duyệt hoặc sửa xong mới vẽ. Bỏ qua khi khách đã đưa đủ số, phát
    lại macro, lệnh chỉ đọc, hoặc ô ⚙ tắt.
  - Sàn mặc định một số: 120 mm.
  - Chiều cao tầng (sàn tới sàn) thành mục riêng. Khách nói "mỗi tầng cao 3,3 m" thì tường = tầng − sàn.
- **Đọc tài liệu (I5).**
  - File kéo vào chat, hoặc nằm cùng thư mục với bản vẽ đã lưu, thì đọc ngay.
  - File ở chỗ khác hiện thẻ "Cho phép đọc file …?", có dòng đường dẫn do plugin tự ghi.
  - Khách bấm hoặc gõ "Không" thì các lệnh đọc file khác cũng từ chối đúng file đó tới hết đoạn chat.
- Điểm 4 → 7 của báo cáo đợt I giữ như cũ.

## 2. Bộ cài thử bản 9

- Tải (cần đăng nhập GitHub): [trang CI bản 9](https://github.com/Tieudao-dot/Agent-to-AutoCAD-Full/actions/runs/46911488487),
  mục **Artifacts**, file `AgentToAutoCADFull-ThuNoiBo-nang-cap-9-0.9.4` (141,7 MB, GitHub giữ tới 02/03/2027). Thread
  Lưu trữ bộ cài cũng có link và cách cài.
- Nguồn: `full/ban-thu-noi-bo` @ `7d04be6` (gộp `full/nang-cap-i-tong-the` @ `3870526`, code `e27ceab`).
- CI 46911488487 xanh, tớ tự đọc log: trợ lý `# pass 482 / # fail 0`, lõi `Failed: 0, Passed: 1963`. GitHub cấp được
  link tải (đã thử: trả về chuyển hướng tới máy chủ lưu file). Tớ không tự tải file về được vì mạng ở máy tớ chặn máy chủ đó.
- Giữ như bản 8: bỏ qua kích hoạt, gói Full, **không hết hạn**, chỉ dùng nội bộ.

## 3. Việc cậu cần làm

**Thử trước (~35 phút)**, theo khối "Đợt I" trong `docs/checklist-tong-the.md` (nhánh `full/nang-cap-i-tong-the`):

1. **I-4**, thử trước I4-A1, I4-C1, I4-D1:
   - "Dựng cầu thang 1 vế cao 3,3 m": số đề xuất in đậm, sửa ô "Chiều cao bậc" thành 170, bấm Làm theo kế hoạch → bậc
     đúng số đã sửa;
   - tích "Dùng số này cho các lần sau" → lần sau thẻ đề xuất đúng số đó;
   - bảo Claude "dựng mái ngay, khỏi kế hoạch" → plugin tự hiện thẻ trước khi vẽ;
   - sửa một ô rồi gõ "ok" thay vì bấm nút → dùng số đã sửa (KTJ-15).
2. **I-5**, thử trước I5-A1, A2, A4, A5, A7:
   - kéo một PDF vào chat → đọc ngay;
   - gõ đường dẫn file ở thư mục khác → thẻ "Cho phép đọc file …?" → Đồng ý / Không.
3. **I-X2**: thẻ đọc file và thẻ kế hoạch cùng xuất hiện trong một lượt.

**Duyệt số mới** (bảng trong `docs/dot-i-cho-duyet.md`, nhánh tích hợp):

| Số | Đề xuất | Khách thấy gì |
| --- | --- | --- |
| Sàn dày mặc định (cả skill và lệnh) | 120 mm (trước: lệnh để trống ra 150) | Dựng 3D không nói độ dày sàn → 120 |
| Chiều cao tầng mặc định | 3420 mm = tường 3300 + sàn 120; khoảng hợp lý 2800–4750 | Dựng nhiều tầng không nói chiều cao → tầng cách 3420 |
| Tên bộ tự tạo | "Số riêng dd-MM-yyyy" | Tên bộ chuẩn tạo ra khi khách lưu số mà chưa chọn bộ nào (đổi tên được ở ⚙) |

**Quyết định tớ / các thread chọn hộ** (chạy liền; đổi lại được, xem `dot-i-cho-duyet.md` mục 4):

- Plugin nhận "số khách đã nói" theo tên gọi của mục đứng trước số, cả tiếng Anh. Câu mơ hồ thì vẫn hiện thẻ (hỏi thừa
  còn hơn để lọt). Số có chữ "sai / nhầm / không phải / thay vì…" thì không tính.
- Khách sửa ô trên thẻ rồi gõ câu đồng ý → dùng số đã sửa; gõ câu khác → nút và ô vẫn mở, plugin nhắc.
- Thẻ dài quá 40 dòng thì chỉ duyệt các dòng khách thấy.
- Chiều cao tường / tầng:
  - lệnh có chiều cao tường mà không có tầng → tầng = tường + sàn;
  - bộ chuẩn có cả hai mà lệch nhau → theo chiều cao tầng, kết quả ghi rõ;
  - bộ chuẩn cũ lưu "chiều cao tầng" vào mục chiều cao tường → giữ cách hiểu cũ.
- Cách hiểu một số câu nói:
  - "mái dày 120" áp cho cả mái bằng lẫn mái dốc;
  - "cửa rộng 900" là cửa đi;
  - "tỉ lệ 1:500" không nói trắc dọc / ngang là tỉ lệ mặt bằng tuyến;
  - "đồng mức 0,5 m" áp cho cả ba khoảng cao đều.
- File cùng thư mục bản vẽ không tính thư mục con; tên file dạng 8.3 hay shortcut `.lnk` thì luôn hỏi.
- Gõ "không" chỉ tính là từ chối đọc file khi cả câu là câu từ chối.

## 4. Đã kiểm

- Viết I4 / I5 song song, mỗi phần có thread khác rà lại (I5: 3 lỗi, I4: 2 lỗi).
- Gộp, rồi kiểm tra độc lập bằng agent mới qua **5 lượt soát**: **24 lỗi (2 nặng), 24 / 24 sửa đúng.**
  - Nặng 1: Claude viết số dạng chữ ("190") thì lệnh không bị ép theo thẻ.
  - Nặng 2: "mỗi tầng cao 3,3 m" làm nhà không dựng được.
  - 7 trong 24 lỗi do chính bản sửa trước sinh ra; lượt soát sau đều bắt được.
- CI chốt **46908352329** trên `e27ceab` xanh, tớ tự đọc log: trợ lý `# pass 482 / # fail 0`, lõi
  `Failed: 0, Passed: 1955`; build 3 bản plugin 0 lỗi (thread báo).
- Báo cáo kiểm tra độc lập: `docs/ban-giao/kiem-tra-doc-lap-dot-i45.md`.

## 5. Chưa kiểm được

- AutoCAD thật; giao diện WPF thật (ô sửa trên thẻ, gõ "ok" khi đã sửa ô); Claude thật (có tự chạy lại lệnh sau khi thẻ
  của plugin được duyệt không).
- Windows thật cho phần đọc file: kéo thả, OneDrive, junction, ổ mạng.

## 6. Để lại (nhẹ, an toàn)

- Một số câu vẫn bị hỏi thừa, ví dụ "tường cao 3300 bỏ trống phần mái", "a150 sai, dùng a200" (số 200 cũng bị hỏi lại).
- Nghi vấn rất nhỏ: phát lại macro dựng nhà ngay sau lượt duyệt thẻ có thể dùng chiều cao trên thẻ thay vì chiều cao lúc
  ghi macro.
- Các lệnh đọc file khác (`trace_image`, `terrain`, `compare_drawings`, `batch_files`) chưa có thẻ hỏi riêng. Chúng chỉ
  từ chối file khách đã bấm Không (`docs/ban-giao/nang-cap-i5.md` mục 3).

## 7. Thời gian và chi phí

- 17h25 giao việc → ~22h05 chốt code → 22h16 có bộ cài bản 9. Có ~2 giờ 15 phút đứng vì hết hạn mức ngày (17h45 → 20h00), nên thời gian làm thật
  khoảng 2 giờ 25 phút. Ước lượng ban đầu 5–6 giờ.
- Chi phí các thread (từ mốc đầu đợt, theo `get_session`): thread đợt F1 ~$45, Test & sửa F1 ~$39, đợt F2 ~$16 (mốc
  đầu là số thread tự báo), kiểm tra độc lập ~$14, bộ cài ~$8 (ước) → **~$122** (ước $100–150). Luồng chính ~$32.
- Tốn nhất: kiểm tra độc lập ra 24 lỗi nên cần 5 lượt sửa / soát (~3 giờ của đợt).

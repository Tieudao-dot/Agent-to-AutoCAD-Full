# Kế hoạch nâng cấp lệnh vẽ (2D + 3D)

*13/11/2026 · thread QnA soạn theo yêu cầu của chủ dự án, luồng chính lưu lại. **Chủ dự án đã chốt 5 điểm (13/11, cuối
file).** Sau đó (13/11, qua QnA, luồng chính xác nhận lại) chủ dự án cho **chạy liền A → E, bắt đầu ngay**, không duyệt
từng đợt; kiểu cầu thang / mái đợt E đã chốt; chỉ dừng hỏi trước phát hành.*

## Hiện trạng

- 89 lệnh 2D và lệnh chung, có từ bản gốc v0.9.3, đã dùng thật.
- 29 lệnh 3D (3 đợt), qua kiểm tra tự động và kiểm tra độc lập, **chưa thử trên AutoCAD thật**.
- Code đọc ở `full/test-tong-the` @ `19944df` (`agent/src/tools/*.ts`, `plugin/ClaudeCAD.Plugin/Core/Plans.cs`).

## Nguyên tắc

- Thử thật trước: bộ cài thử nội bộ đã có.
- Mỗi đợt một thread viết, kèm thread con "Test & sửa", mỗi thread 1 lượt CI.
- Cuối chuỗi: kiểm tra độc lập và test tổng thể.
- Giữ tên lệnh cũ, để macro khách đã ghi không hỏng.
- Đo lại token theo gói sau mỗi đợt.

## Các đợt (đề xuất)

| Đợt | Nội dung | Gói |
| --- | --- | --- |
| 0 | Chủ dự án thử theo `docs/checklist-tong-the.md` (bộ cài thử nội bộ); lỗi chuyển về thread phụ trách | — |
| A (3D, rẻ) | `build_3d_from_plan` tự nhận layer tên khác (hỏi lại người dùng); cột; nhiều tầng một lần; lan can; `array_rect` thêm số tầng; gộp 6 lệnh dựng khối (`draw_box`, `draw_cylinder`, `draw_sphere`, `draw_wedge`, `draw_torus`, `draw_pyramid`) thành 1 | 3D / Full |
| B (sửa hình 2D) | Lệnh mới: STRETCH, BREAK, LENGTHEN, DIVIDE / MEASURE, GROUP. Nâng cấp: bo / vát góc cho polyline và cung (hiện chỉ cho 2 đoạn thẳng), offset hai phía, MATCHPROP, nối đường có dung sai | GROUP, MATCHPROP: mọi gói. Còn lại: 2D / Full |
| C (2D) | Hatch bấm một điểm; tự ghi kích thước cả mặt bằng; thống kê block ra bảng, đếm theo thuộc tính; tổng diện tích phòng / layer ra bảng; tìm & thay chữ (có thẻ xác nhận); in nhiều layout vào một PDF | 2D / Full |
| D (3D) | Dầm; tường cong; PRESSPULL; xuất STL; bảng khối lượng theo layer; va chạm ra bảng | 3D / Full |
| E (lớn) | Cầu thang (1 vế / chữ L / chữ U); mái bằng / 2 mái / 4 mái. Số mặc định: điểm 6 | 3D / Full |
| F (ban đầu để sau phát hành; 25/11 chốt làm ngay, xem mục "Đợt F") | Mọi lệnh hiểu UCS (hiện theo WCS); vật liệu / render; block từ thư viện; bộ layout khung tên; layer state; lưu góc nhìn; bộ style chuẩn Việt Nam; nút chọn chế độ "Cả hai / 2D / 3D" cho máy gói Full (mặc định Cả hai; chọn riêng thì bớt ~1/3 token mỗi lần mở chat), quyết sau khi thử thật (chốt 14/11) | — |

## Chi phí ước

**Số thật của chuỗi 3D** (hệ thống ghi cho từng thread, quy ra giá API, xem lúc 13/11 14h; có thể chưa gồm hết tác vụ con):

| Đợt | Thread viết (gồm sửa sau kiểm tra độc lập) | Test & sửa | Cộng |
| --- | --- | --- | --- |
| 3D đợt 1 | $12,3 | $4,7 | ~$17 |
| 3D đợt 2 | $13,7 | $5,0 | ~$19 |
| 3D đợt 3 | $20,8 | $6,2 | ~$27 |

Kiểm tra độc lập $22; test tổng thể $65 (gồm bộ cài, 3 vòng gộp, nhiều lượt CI); luồng chính $66 tới 13/11.

Ước lại cho nâng cấp:
- mỗi đợt (viết + test & sửa): khoảng $15–30;
- cả chuỗi A–E, kèm kiểm tra độc lập và test tổng thể cuối chuỗi: khoảng $150–230 (QnA ước cũ $50–120 là thấp);
- thử tay trên AutoCAD: thêm 20–40 phút mỗi đợt.
- Số thật đợt A: $35,7 (cao hơn ước vì lượt tự rà chạy ở mức suy nghĩ cao nhất). Nếu các đợt sau cũng vậy thì ~$35–45
  mỗi đợt; ở mức thường thì giữ được $15–30.

## Chủ dự án đã chốt (13/11/2026)

1. **Gộp 6 lệnh dựng khối thành 1** (bớt khoảng 2k token mỗi phiên), làm trong đợt A, trước khi phát hành: sau khi
   phát hành, đổi tên lệnh sẽ làm hỏng macro khách đã ghi.
2. **Nâng cấp xong mới phát hành:** không phát hành bản hiện tại trước. Phát hành sau đợt E (và kiểm tra độc lập, test
   tổng thể cuối chuỗi).
3. **Gói của lệnh mới theo đúng phương án A:**
   - sửa hình 2D mới (STRETCH, BREAK, LENGTHEN, DIVIDE / MEASURE) và các nâng cấp sửa hình 2D: 2D / Full;
   - GROUP, MATCHPROP: mọi gói;
   - chữ / kích thước / bảng / hatch / in: 2D / Full;
   - cột, dầm, cầu thang, mái, STL: 3D / Full.
4. **Thứ tự** A → B → C → D → E. F để sau phát hành.
5. ~~Duyệt chi theo từng đợt~~ → **thay bằng (13/11): chạy liền A → B → C → D → E, bắt đầu ngay**, không chờ chủ dự
   án thử 3D (thử song song bằng bộ cài thử nội bộ; lỗi thử thật do thread "Test tổng thể" sửa trên `full/test-tong-the`,
   các đợt gộp bản sửa vào). Xong mỗi đợt luồng chính báo thời gian + chi phí, không chờ duyệt. Cả chuỗi ước $150–230.
   Cuối chuỗi: kiểm tra độc lập, test tổng thể. **Dừng trước phát hành** (merge `main`, CI `release: true`, nâng
   phiên bản hỏi riêng).
6. **Đợt E (chốt 13/11):** đủ 3 kiểu cầu thang (1 vế thẳng, chữ L, chữ U) và 3 kiểu mái (bằng, 2 mái, 4 mái). Số mặc
   định khi khách không nói số: cao bậc 160 mm, rộng bậc 280 mm, vế rộng 1000 mm, chiếu nghỉ rộng bằng vế; mái bằng dày
   150 mm; mái dốc nghiêng 30°, đua ra khỏi tường 600 mm. Khách nói số thì theo số của khách.

## Tiến độ chuỗi nâng cấp

| Đợt | Thread viết | Thread con Test & sửa | Nhánh | Trạng thái |
| --- | --- | --- | --- | --- |
| A | `session_01D56HmEZnPtpeS5RWXPVPYD` (14h28 → 16h17) | `session_01D56HmExJjYYvbztLiiRbdx` (4 lỗi sửa) | `full/nang-cap-a` @ `fc68469` → `full/nang-cap-a-test` @ `33acb5f`, CI 43390204331 + 43398072331 xanh | **Xong** ~1 giờ 50 phút, $35,7 (viết $27,6, vượt mềm $2,6 do lượt tự rà chạy ở mức suy nghĩ cao nhất ~$19; test $8,1) |
| B | `session_01D56HmERJAiGtKizUeoMK7s` (16h18 → 19h31; nghỉ ~1 giờ 40 phút vì giới hạn dùng 5 giờ + đứng chờ CI) | `session_01D56HmJLL8fUhKMHs8VaPJm` (2 lỗi sửa) | `full/nang-cap-b` @ `81eaf7c` → `full/nang-cap-b-test` @ `265b66e`, CI 43408010489 + 43423428390 xanh | **Xong**, ~$21 (đợt $15,8 + test $5,2); token 2D / Full +2,2k, 3D +0,5k |
| C | `session_01D56HmJra3trN7XwA1QApZ6` (19h34 → 21h40; đứng chờ CI 19h58–20h24) | `session_01D56HmJVjAwoMYD2HCjBwLe` (6 lỗi sửa; đứng chờ CI 20h38–21h39) | `full/nang-cap-c` @ `1305053` → `full/nang-cap-c-test` @ `f4f27fe`, CI 43429577551 + 43435421710 xanh | **Xong**, ~$12 (đợt $8,6 + test ~$3,3, số hệ thống ghi lúc 21h38); token 2D / Full +2,1k, 3D không đổi |
| D | `session_01D56HmEVecDKB1j1iGf8vNc` (21h41 → 22h50, không bị đứng) | `session_01D56HmFm4aVWGEgb2v8hWTB` (6 lỗi sửa) | `full/nang-cap-d` @ `809ad78` → `full/nang-cap-d-test` @ `db34801`, CI 43451219212 + 43454839792 xanh | **Xong** ~1 giờ 10 phút, ~$15 (đợt $10,8 + test $4,5); token 3D +1,9k, Full +2,1k |
| E | `session_01D56HmJ3WbDQRkUMc3aJjvF` (22h51 → 23h50, không bị đứng) | `session_01D56HmEVcsHK1xiof9qua9w` (3 lỗi sửa) | `full/nang-cap-e` @ `3e8a67c` → `full/nang-cap-e-test` @ `cdaa29b`, CI 43461186495 + 43465289107 xanh | **Xong** ~1 giờ, ~$12,1 (đợt $7,3 + test $4,8); token 3D / Full +1,4k. Tự chọn 3 số chờ chủ dự án xem: bản thang 150, khe 2 vế chữ U 100, bản mái dốc 150 (mm) |
| Test tổng thể nâng cấp | `session_01D56HmGm85zfmxQqdNwrF2N` (23h51 → 0h13) | — | `full/nang-cap-tong-the` @ `f1e7123`, CI 43468951145 xanh | **Xong**, 3 lỗi chéo sửa; token 2D 34,4k → 38,7k, 3D 35,7k → 39,7k, Full 49,7k → 57,5k; giữ nhánh tích hợp |
| Kiểm tra độc lập nâng cấp | `session_01D56HmHmd7iAXreWAFzYLX4` (0h14 → 1h17, ~$16, 3 lượt) | — | `full/kiem-tra-doc-lap-2` @ `e21e61a` | **Xong**: 32 lỗi (0 nặng), 30 sửa đúng, 2 chấp nhận (KT2-11 phần cân nhắc, KT2-22), 0 mở. Nhánh tích hợp cuối `full/nang-cap-tong-the` @ `f7f32ad`, CI 43478782014 xanh |

Lịch sử duyệt: 13/11 chủ dự án duyệt đợt A, ban đầu chờ thử 3D thật; cùng ngày đổi sang chạy liền A → E, bắt đầu ngay.

Quyết định luồng chính chọn theo đề xuất của kiểm tra độc lập (14/11 0h35, chủ dự án đã cho chạy liền không dừng hỏi;
cách rẻ, đổi lại được, chủ dự án xem trong báo cáo cuối):
- bản vẽ đơn vị mét: các lệnh 2D mới + `array_rect` số tầng + PRESSPULL tự quy đổi đơn vị như lệnh 3D (KT2-04, 10, 13);
- mái nhà chữ L / T: Claude báo trước chỗ nối hai mái sẽ chồng, cần sửa tay (KT2-08); mái liền để đợt F.

**Chuỗi xong 14/11 ~1h40.** Bộ cài thử nội bộ build lại có đủ nâng cấp (CI 43481896536). Báo cáo:
[`bao-cao-nang-cap-14-11.md`](bao-cao-nang-cap-14-11.md). Dừng trước phát hành.

## Đợt F (chốt 25/11/2026)

Chủ dự án đã thử thật bộ cài thử bản 3 (chạy ổn) và chốt **làm đợt F ngay, trước khi phát hành**, cả 4 nhóm. Chạy nối
tiếp; đợt sau xuất phát từ commit cuối của bước Test & sửa đợt trước.

| Đợt | Nội dung | Gói | Ước |
| --- | --- | --- | --- |
| F1 | Mọi lệnh vẽ hiểu UCS (UCS World thì y như cũ); nút chế độ "Cả hai / 2D / 3D" cho máy gói Full | UCS: mọi gói. Nút: chỉ gói Full | $25–45 |
| F2 | Bộ style chuẩn Việt Nam; layout có khung tên; block từ thư viện; lưu / gọi layer state | 2D / Full | $25–40 |
| F3 | Mái liền khối nhà chữ L / T; vật liệu + render; lưu góc nhìn; đổi số mặc định bản thang + chiếu nghỉ và bản mái dốc từ 150 xuống 120 mm (chốt 25/11) | 3D / Full | $25–40 |
| F4 | Mở chat nhanh hơn (trợ lý khởi động sẵn, chỉ nạp mô tả lệnh cần dùng); xuất bảng khối lượng / thống kê ra Excel | Theo gói của bảng nguồn | $20–35 |
| Cuối | Test tổng thể đợt F; kiểm tra độc lập (agent mới); bộ cài thử bản 4 | — | $30–40 |

- Tổng ước $125–200, khoảng 12–14 giờ. Ước theo số thật của chuỗi A → E; các thread đợt F chạy cùng cấu hình với chuỗi đó.
- F1 trước vì đụng nhiều lệnh nhất: lệnh mới ở các đợt sau theo UCS ngay từ đầu. F4 sau cùng để đo token trên đủ bộ lệnh.
- **Cách chạy (chốt 25/11 15h50):** sau F1, **F2 và F3 chạy cùng lúc** (2D và 3D là hai mảng khác nhau), mỗi đợt có
  thread con Test & sửa riêng. Xong cả hai, thread F4 gộp hai nhánh, gỡ chỗ chồng nhau, CI xanh rồi mới làm F4. Nhanh hơn
  khoảng 1,5 giờ, thêm khoảng $5–10 cho bước gộp. Phần thử tay của F2 / F3 viết vào `docs/checklist-dot-f2.md` /
  `docs/checklist-dot-f3.md`; test tổng thể cuối chuỗi gộp vào checklist tổng.
- Nhánh gốc: `full/nang-cap-f-goc` @ `2dbeee2` (nhánh tích hợp `012ed29` + file quyền `.claude/settings.json`).
- **Kiểm tra trước khi báo hoàn thành** (chủ dự án yêu cầu 25/11):
  - mỗi đợt có thread viết + thread con Test & sửa, mỗi thread CI xanh;
  - cuối chuỗi: test tổng thể + kiểm tra độc lập, lỗi sửa xong và được soát lại;
  - luồng chính tự kiểm CI và file bộ cài rồi mới báo chủ dự án.
- F4 (mở chat nhanh, xuất Excel) là ý của luồng chính, chủ dự án chọn 25/11. Còn để sau: vẽ lại từ ảnh / PDF scan.
- **Con số phải được chủ dự án xác nhận** (yêu cầu 25/11): thread đợt F gom các số khách sẽ gặp (cỡ chữ, kích thước
  khung tên, độ dày, góc…) thành bảng "Con số chờ chủ dự án duyệt".
- **Chạy liền, không hỏi lại (chủ dự án dặn 25/11 ~15h52):** chuỗi không dừng để hỏi. Thread dùng số đề xuất, để ở một
  chỗ dễ đổi; điểm cần chọn thì chọn cách rẻ, an toàn, đổi lại được và ghi "Quyết định tự chọn". Luồng chính gom bảng
  con số và các quyết định, đưa chủ dự án duyệt một lần ở báo cáo cuối chuỗi. Vẫn dừng trước phát hành.

### Tiến độ đợt F

| Đợt | Thread viết | Thread con Test & sửa | Nhánh | Trạng thái |
| --- | --- | --- | --- | --- |
| F1 | `session_01D56HmFAo4dZ7c8sbeNB9eh` (25/11 14h27 → 15h19, $14,8) | `session_01D56HmFrL65iF9oJokvqXw5` (15h19 → 15h51, $6,3; 4 lỗi sửa) | `full/nang-cap-f1` @ `8110e45`, CI 45573567269 xanh → `full/nang-cap-f1-test` @ `b2e6431`, CI 45578496260 xanh (lõi 973, trợ lý 311) | **Xong**, ~$21, 1 giờ 24 phút. Token mở chat Full 58k → 39k (2D) / 40k (3D) khi chọn chế độ riêng. Không có con số nào cần duyệt |
| F2 | `session_01D56HmFcYrzsme7GoBm8tNC` (25/11 15h53 → 16h36, $11,3) | Thread đợt F1 `session_01D56HmFAo4dZ7c8sbeNB9eh` (16h39 → 17h08, ~$7,3; 7 lỗi sửa). Thread con `session_01D56HmJDwuCnKRDvTAFHFXr` bị chặn lưu, đã dừng (~$4), 7 phát hiện của nó đã được đối chiếu | `full/nang-cap-f2` @ `bae8262`, CI 45584939266 xanh → `full/nang-cap-f2-test` @ `c9fdc08` (code `6e9f622`), CI 45590233177 xanh (lõi 1048, trợ lý 322) | **Xong**, ~$23, 1 giờ 15 phút. 4 lệnh mới (`setup_standards`, `create_sheet`, `insert_library_block`, `layer_state`); token mở chat 2D +1,5k, 3D +0,7k, Full +1,5k. Con số chờ duyệt: `docs/dot-f-cho-duyet.md` |
| F3 | `session_01D56HmFrL65iF9oJokvqXw5` (thread Test & sửa F1 nhận viết, 25/11 16h26 → 17h12, ~$10; hai thread mở riêng cho F3 bị chặn lưu, đã dừng) | Thread đợt F2 `session_01D56HmFcYrzsme7GoBm8tNC` (17h14 → 17h35, ~$4; 2 lỗi sửa) | `full/nang-cap-f3` @ `09ae953` (code `4a26989`, lõi 1001, trợ lý 317), CI 45590903520 xanh → `full/nang-cap-f3-test` @ `53e18b5` (code `d3484f6`), CI 45595009744 xanh (lõi 1012, trợ lý 317) | **Xong**, ~$14, 1 giờ 9 phút. Mái liền khối chữ L / T / U, `set_material`, `named_view` (kèm xuất ảnh PNG), bản thang và bản mái dốc 120 mm; token mở chat 3D và Full +1,0k. Con số chờ duyệt: `docs/dot-f-cho-duyet.md` |
| F4 | Thread đợt F1 `session_01D56HmFAo4dZ7c8sbeNB9eh` (25/11 17h40 → 18h20, $14,6) | Thread Test & sửa F1 `session_01D56HmFrL65iF9oJokvqXw5` (18h22 → 19h17, có 30 phút dừng vì chạm giới hạn sử dụng; ~$10; 3 lỗi sửa) | `full/nang-cap-f4` @ `d6c15d6`: gộp F2 + F3 ở `c67bc79` (CI 45597564054 xanh, lõi 1087, trợ lý 328), code F4 `587f7ce` (CI 45601966332 xanh, lõi 1113, trợ lý 347) → `full/nang-cap-f4-test` @ `1cdf8d4` (code `9278808`), CI 45610810220 xanh (lõi 1126, trợ lý 355) | **Xong**, ~$25, 1 giờ 37 phút. Trợ lý khởi động sẵn, 25 lệnh nạp sẵn + lệnh khác tìm khi cần (token mở chat ước tính Full 60,5k → 20,6k, 2D 40,5k → 13,4k, 3D 41,8k → 18,8k), có công tắc tắt nạp gọn, 4 bảng xuất `.xlsx`. Con số chờ duyệt: `docs/dot-f-cho-duyet.md` |
| Cuối | Test tổng thể đợt F: thread đợt F2 `session_01D56HmFcYrzsme7GoBm8tNC` (25/11 19h20 → 19h44, ~$10; 3 lỗi nhẹ sửa) | Kiểm tra độc lập: thread mới `session_01D56HmHz4EXXJceBgkmjcap` (mở 19h45; chỉ ghi lỗi, gửi báo cáo về luồng chính) | `full/nang-cap-f-tong-the` @ `afdaa68` (code `7aa74c0`), CI 45614706040 xanh (lõi 1132, trợ lý 355) | Test tổng thể **xong**: checklist khối "Đợt F" (~2 giờ thử tay) ở cuối `docs/checklist-tong-the.md`; token mở chat ước tính trước → sau: 2D 38,8k → 13,4k, 3D 39,8k → 18,8k, Full 57,7k → 20,6k (tắt nạp gọn: 40,8k / 42,0k / 61,0k). Kiểm tra độc lập 19h45 → 19h57 (~$10): 8 lỗi (1 nặng, 3 vừa, 4 nhẹ), báo cáo `docs/ban-giao/kiem-tra-doc-lap-dot-f.md`; sửa ở `f037b79` (CI 45620825504 xanh), soát lại 7/8 đúng; lỗi mái KTF-01 sửa lần 2 ở `03bf163`, soát lượt cuối đúng (0 / 1680 ca sai); thêm KTF-09 (nhẹ) sửa ở bản chốt. **Nhánh tích hợp đợt F chốt 21h15: `full/nang-cap-f-tong-the` @ `a6da118` (code `7fe215c`, CI 45630097088 xanh, lõi 1217, trợ lý 364), có đủ F1 → F5; kiểm tra độc lập: 9 lỗi, 9 đã sửa và soát lại đúng, 0 lỗi mở.** Bộ cài thử bản 4 build xong 21h28: `full/ban-thu-noi-bo` @ `2a68813` (code `5c75b77`), CI 45632787564 xanh, artifact `AgentToAutoCADFull-ThuNoiBo-nang-cap-4-0.9.4` (id 15031114800, 134 MB, tải được tới 23/02/2027); là mốc kiểm nội bộ, không gửi chủ dự án (cậu ấy chọn nhận một lần ở bản 5) |
| F5 | Thread Test & sửa F1 `session_01D56HmFrL65iF9oJokvqXw5` (25/11 20h05 → 20h32, $11,6) | Thread đợt F1 `session_01D56HmFAo4dZ7c8sbeNB9eh` (20h35 → 21h00, ~$9; 2 lỗi thẻ sửa; gộp luôn nhánh tích hợp @ `03bf163`) | `full/nang-cap-f5` @ `1dc03b9` (code `99f1bf6`), CI 45622402883 xanh (lõi 1148, trợ lý 364) → `full/nang-cap-f5-test` @ `c14c8d7` (code `fc92cd6`), CI 45627464838 xanh (lõi 1212, trợ lý 364) | **Xong**, ~$21, 55 phút; đã gộp vào nhánh tích hợp đợt F. Ba việc nhỏ còn sót của đợt F, chủ dự án chọn 25/11 ~20h: ô bật / tắt nạp gọn lệnh trong ⚙; thẻ xác nhận đồng bộ (ghi đè file PDF / STL / PNG / Excel, ghi đè / xóa góc nhìn, gán vật liệu cả layer); ghi chú có mũi tên (multileader). Rà xong thì gộp vào nhánh tích hợp đợt F, kịp bộ cài thử bản 4 |

## Đợt G (chốt 25/11/2026 ~20h)

Chủ dự án chọn làm tiếp cả 5 tính năng mới luồng chính đề xuất, **chạy liền như đợt F**: không dừng để hỏi, thread dùng số
đề xuất, luồng chính gom con số và quyết định tự chọn cho chủ dự án duyệt một lần ở cuối; dừng trước phát hành.

| Đợt | Nội dung | Gói | Ước |
| --- | --- | --- | --- |
| G1 | Ra bộ hồ sơ một lệnh: từ mô hình 3D tự xếp mặt bằng, mặt đứng, mặt cắt, phối cảnh lên các tờ có khung tên, in một PDF | Theo gói của từng phần (đủ bộ: Full) | $25–40 |
| G2 | Soát lỗi bản vẽ trước khi xuất: layer sai tên, chữ sai cỡ, thiếu kích thước, đối tượng lệch layer; báo cáo kèm đề xuất sửa | 2D / Full | $20–30 |
| G3 | Bảng dự toán: từ bảng khối lượng, thêm đơn giá do khách nhập, tính thành tiền, xuất Excel | Theo gói của bảng nguồn | $20–30 |
| G4 | Render thật: lệnh RENDER và thư viện vật liệu của Autodesk, có đường lui về ảnh chụp hiện tại | 3D / Full | $20–30 |
| G5 | Vẽ lại từ ảnh / PDF scan (phần lớn và khó chính xác nhất; tốn token của khách mỗi lần dùng) | 2D / Full | $35–45 |
| Cuối | Test tổng thể đợt G; kiểm tra độc lập (agent mới); bộ cài thử bản 5 | — | $30–40 |

- Tổng ước $150–200, khoảng 8–12 giờ chạy; có thể ngắt quãng khi chạm giới hạn sử dụng 5 giờ (luồng chính đặt lịch tự
  cho chạy lại sau khi giới hạn đặt lại).
- **Chạy cùng lúc (chủ dự án đồng ý 25/11 ~20h):** G1 với G2; G3 với G4. Mỗi đợt vẫn có thread viết và thread khác rà.
  G5 chạy riêng sau cùng. Sau mỗi cặp, thread kế tiếp gộp hai nhánh, CI xanh rồi mới làm tiếp.
- **Bắt đầu sau khi đợt F xong hẳn** (kiểm tra độc lập + sửa + F5 + bộ cài thử bản 4), xuất phát từ commit cuối của nhánh
  tích hợp đợt F. Lý do: ưu tiên bộ cài thử bản 4 trước, và giới hạn sử dụng dùng chung cho mọi thread.
- Thread: dùng lại ba thread đã lưu được lên GitHub (thread F1, Test & sửa F1, F2); thread mới chỉ dùng cho kiểm tra độc lập
  (không cần lưu).
- Con số và quyết định tự chọn của đợt G gom vào một file riêng `docs/dot-g-cho-duyet.md`.
- **Giao bộ cài (chủ dự án chốt 25/11 ~21h35):** chỉ gửi **một lần khi xong hết**. Bộ cài thử bản 4 (đợt F + F5) vẫn build
  làm mốc kiểm nội bộ nhưng không gửi. Cuối đợt G: **một agent khác test lại toàn bộ tính năng đợt F và đợt G một lượt**
  (chủ dự án yêu cầu), lỗi sửa xong và được soát lại, rồi build bộ cài thử bản 5; sau đó mới tạo thread **"Lưu trữ bộ
  cài"** và gửi link / file bộ cài vào đó, rồi báo chủ dự án. Con số đợt F (`docs/dot-f-cho-duyet.md`) và đợt G đưa duyệt
  chung một lần ở báo cáo cuối.
- **Đã bắt đầu 25/11 21h25** (chủ dự án dặn "triển khai cho hoàn thành"): G1 và G2 xuất phát từ nhánh tích hợp đợt F đã
  chốt `full/nang-cap-f-tong-the` @ `a6da118`, chạy cùng lúc với bước build bộ cài thử bản 4.

### Tiến độ đợt G

| Đợt | Thread viết | Thread rà | Nhánh | Trạng thái |
| --- | --- | --- | --- | --- |
| G1 | Thread đợt F2 `session_01D56HmFcYrzsme7GoBm8tNC` (giao 25/11 21h25) | Thread đợt F1 `session_01D56HmFAo4dZ7c8sbeNB9eh` (giao 25/11 22h02), nhánh `full/nang-cap-g1-test` | `full/nang-cap-g1` (từ `a6da118`) | Viết xong 22h00: `dd29c9b` (code `28ca6c2`), CI 45638049687 xanh, lõi 1228, trợ lý 367, ≈ $10–15. **Rà xong 22h23:** sửa 4 lỗi, `full/nang-cap-g1-test` @ `99aaab7` (code `9c7c95f`), CI 45642708237 xanh, lõi 1237, trợ lý 367, ≈ $6 |
| G2 | Thread đợt F1 `session_01D56HmFAo4dZ7c8sbeNB9eh` (giao 25/11 21h27) | Thread Test & sửa F1 `session_01D56HmFrL65iF9oJokvqXw5` (giao 25/11 21h50), nhánh `full/nang-cap-g2-test` | `full/nang-cap-g2` (từ `a6da118`) | Viết xong 21h48: `8bbc27c` (code `aa91157`), CI 45636296067 xanh, lõi 1240, trợ lý 369, ≈ $7. **Rà xong 22h13:** sửa 4 lỗi, `full/nang-cap-g2-test` @ `f49e717` (code `7b9be8f`), CI 45640452138 xanh, lõi 1255, trợ lý 373, ≈ $6–9 |
| G3 | Thread đợt F2 `session_01D56HmFcYrzsme7GoBm8tNC` (giao 25/11 22h17): gộp G1 + G2 trước, CI xanh rồi viết | Thread đợt F1 `session_01D56HmFAo4dZ7c8sbeNB9eh` (giao 25/11 22h48), nhánh `full/nang-cap-g3-test` | `full/nang-cap-g3` (từ `full/nang-cap-g1-test`, gộp `full/nang-cap-g2-test` @ `f49e717`) | Gộp xong 22h31 ở `395c313`, CI 45643804481 xanh, lõi 1275, trợ lý 376. Viết xong 22h46: `6c7c650` (code `ec03a77`), CI 45646666421 xanh, lõi 1282, trợ lý 379, ≈ $12–18 (cả gộp). **Rà xong 23h00:** sửa 3 lỗi, `full/nang-cap-g3-test` @ `4061a6c` (code `d6b4a60`), CI 45649649749 xanh, lõi 1292, trợ lý 379, ≈ $5 |
| G4 | Thread Test & sửa F1 `session_01D56HmFrL65iF9oJokvqXw5` (giao 25/11 22h33) | Thread đợt F2 `session_01D56HmFcYrzsme7GoBm8tNC` (giao 25/11 23h59), nhánh `full/nang-cap-g4-test` | `full/nang-cap-g4` (từ `full/nang-cap-g3` @ `395c313`) | Viết xong 23h57 (dừng 23h00–23h50 vì chạm giới hạn sử dụng): `7641203` (code `7ddbf12`), CI 45649202227 xanh, lõi 1294, trợ lý 385. **Rà xong 00h21 (26/11):** sửa 6 lỗi (1 nặng), `full/nang-cap-g4-test` @ `29a2e6c` (code `fdeb306`), CI 45661671404 xanh, lõi 1299, trợ lý 387, ≈ $8–12 |
| G5 | Thread Test & sửa F1 `session_01D56HmFrL65iF9oJokvqXw5` (giao 26/11 00h11): gộp G3 + G4 trước, CI xanh rồi viết | Thread đợt F1 `session_01D56HmFAo4dZ7c8sbeNB9eh` (giao 26/11 00h42), nhánh `full/nang-cap-g5-test` | `full/nang-cap-g5` (từ `full/nang-cap-g3-test` @ `4061a6c`, gộp `full/nang-cap-g4-test`) | Gộp xong 00h25 (26/11) ở `1c2a1c1`, CI 45662682522 xanh, lõi 1316, trợ lý 390. Viết xong 00h40: `1cc438f` (code `8a2515c`), CI 45665170098 xanh, lõi 1356, trợ lý 398. **Rà xong 01h11 (26/11):** sửa 5 lỗi (1 nặng), `full/nang-cap-g5-test` @ `e3eda7b` (code `464b6e5`), CI 45670027419 xanh, lõi 1364, trợ lý 400, ≈ $9 |
| Test tổng thể G | Thread đợt F2 `session_01D56HmFcYrzsme7GoBm8tNC` (giao 26/11 00h58) | — | `full/nang-cap-g-tong-the` (từ `full/nang-cap-g5-test`, gộp tài liệu luồng chính) | Xong 01h19 (26/11): sửa 2 lỗi chéo, `881b12e` (code `4fbb2a2`), CI 45671817871 xanh, lõi 1368, trợ lý 400, ≈ $12–15. Token mở chat (nạp gọn) cuối F → cuối G: 2D 13,4k → 13,7k, 3D 18,8k → 19,0k, Full 20,7k → 21,0k |
| Test lại F + G bằng agent khác | Thread mới `session_01D56HmFjDhopvJD3nN6ZMUa` (mở 26/11 01h20), chỉ ghi lỗi, không sửa, không lưu lên GitHub | — | đọc `full/nang-cap-g-tong-the` | Xong 05h06 (26/11) sau lượt đầu + 3 lượt soát lại: 43 lỗi đã ghi (1 nặng khả năng cao, 11 vừa, 31 nhẹ), 42 sửa đúng, còn 1 lỗi nhẹ chấp nhận (KFG-43), ≈ $35. Báo cáo: `docs/ban-giao/kiem-tra-doc-lap-dot-fg.md` |
| Sửa lỗi KFG | Ba thread song song (giao 26/11 01h47): thread đợt F1 (G2) `full/nang-cap-g-sua-kfg-a`; thread Test & sửa F1 (G4, G5, F5) `full/nang-cap-g-sua-kfg-b`; thread đợt F2 (G1, G3, F2, prompt) sửa trên nhánh tích hợp rồi gộp hai nhánh kia + CI | Thread kiểm tra độc lập soát lại | `full/nang-cap-g-tong-the` | Xong 05h24 (26/11) sau 3 lượt sửa: **nhánh chốt `547d6af`** (code `e1455fb`), CI 45710924398 xanh, lõi 1445, trợ lý 407. Thread đợt F2 ≈ $24, thread đợt F1 ≈ $15, thread Test & sửa F1 không đọc được số |
| Bộ cài thử bản 5 | Thread Bộ cài thử nội bộ `session_01D56HmEzAMRB7RXVJqoQPnD` (giao 26/11 05h26) | — | `full/ban-thu-noi-bo` (gộp `full/nang-cap-g-tong-the` @ `547d6af`) | Xong 05h36 (26/11): `c901952` (bàn giao `39ca53b`, chỉ thêm tài liệu), CI 45713707097 xanh, lõi 1455, trợ lý 407, artifact `AgentToAutoCADFull-ThuNoiBo-nang-cap-5-0.9.4` ([tải](https://github.com/Tieudao-dot/Agent-to-AutoCAD-Full/actions/runs/45713707097/artifacts/15069481207), 135 MB, tới 23/02/2027), ≈ $0,5. Cài đè lên bản 3 phải xóa 4 thư mục skill cũ trước |
| Cuối | Thread "Lưu trữ bộ cài" `session_01D56HmJdn7RASaJtfgMQp5x` (mở 26/11 05h38): giữ link bộ cài và hướng dẫn cài cho chủ dự án | — | đọc `full/ban-thu-noi-bo` | Báo cáo cuối: [`bao-cao-dot-f-g-26-11.md`](bao-cao-dot-f-g-26-11.md). Chờ chủ dự án: thử tay, duyệt con số ([`dot-f-cho-duyet.md`](dot-f-cho-duyet.md), [`dot-g-cho-duyet.md`](dot-g-cho-duyet.md)) |

### Số mặc định chủ dự án xác nhận 25/11/2026

Hai nhóm số thread tự chọn hôm 13/11, nay hỏi lại theo quy tắc "con số phải xác nhận trước":

| Nhóm | Số (mm) | Kết quả |
| --- | --- | --- |
| Cầu thang, mái dốc | Bản thang + chiếu nghỉ 150 → **120**; bản mái dốc 150 → **120**; khe giữa 2 vế thang chữ U **100** | Đổi 2 số, giữ 1 số; sửa trong đợt F3 |
| Lan can | Cao 1100; khe song ≤ 100; trụ cách nhau ≤ 1500; tay vịn và trụ 50 × 50; song 20 × 20; thanh dưới cách sàn 100; tấm kín dày 20 | Giữ nguyên |

Các số đợt E chốt 13/11 giữ nguyên: cao bậc 160, rộng bậc 280, vế rộng 1000, mái bằng dày 150, mái dốc 30°, đua 600.

## Đợt H (chốt 26/11/2026)

Chủ dự án chọn 26/11 làm tiếp **nhóm 1** (việc nhỏ còn sót) và **nhóm 3** (tính năng mới cho khách) trong danh sách luồng
chính đưa. Nhóm 2 (tự cập nhật, thống kê mức dùng, bản dùng thử cho khách) chưa làm vì cần máy chủ kích hoạt.

**Chủ dự án chốt 26/11/2026 (3 câu hỏi):**

1. **Chia hai phần.** Phần 1 (H1 → H5) làm ngay, xong ra bộ cài thử bản 6. Phần 2 (H6 → H9) chạy tiếp ngay sau, ra bản 7.
2. **Chạy liền, số tiêu chuẩn hỏi trước.** Chuỗi không dừng để hỏi, như đợt G; các cặp chạy cùng lúc H1 với H2, H3 với
   H4, H6 với H7 được đồng ý. Số thường dùng số đề xuất, duyệt một lần ở báo cáo cuối mỗi phần. Riêng số theo tiêu chuẩn
   ở phần 2 (lớp bê tông bảo vệ thép, chiều dài neo / nối thép, tỉ lệ trắc dọc, độ dốc ống…) thread gom thành danh sách,
   luồng chính hỏi chủ dự án **trước khi viết**; trong lúc chờ, thread làm phần không dính số.
3. **Skill trên máy nâng cấp: cập nhật, giữ bản khách đã sửa.** Skill khách chưa sửa thì thay bằng bản mới; skill khách đã
   sửa thì giữ nguyên, đặt bản mới cạnh nó và khung chat báo một dòng để khách tự gộp. Làm trong H1.

| Đợt | Nội dung | Gói | Ước |
| --- | --- | --- | --- |
| H1 | Nhóm 1: máy nâng cấp từ bản cũ nhận skill mới (cách làm chờ chủ dự án chọn); vẽ lại từ PDF scan đọc thẳng trang PDF, không còn dựa vào ảnh chụp của AutoCAD; sửa KFG-43 (soát lỗi chậm khi nhiều điểm / block trùng x, y); lấy thêm test từ bản vá cũ của đợt F2 (`docs/ban-giao/f2-test-thread-con-ban-va.md`) và soát lại điểm 1 trong đó | Mọi gói | $15–25 |
| H2 | Xuất định dạng khác: DXF, DWG đời cũ (gửi đối tác dùng AutoCAD cũ), FBX cho 3ds Max / SketchUp | Theo nội dung (FBX: 3D / Full) | $10–20 |
| H3 | So sánh hai bản vẽ (bản cũ và bản sửa): khoanh chỗ thêm / bớt / đổi bằng đám mây, kèm bảng liệt kê | 2D / Full | $20–35 |
| H4 | Học chuẩn công ty từ bản vẽ mẫu: đọc layer, kiểu chữ, kiểu kích thước, khung tên từ file mẫu, lưu thành bộ chuẩn công ty; dùng cho áp chuẩn, soát lỗi và tạo tờ có khung tên | 2D / Full | $25–35 |
| H5 | Làm nhiều file một lúc: chọn thư mục, chạy soát lỗi / áp chuẩn / in PDF / xuất bảng cho từng file, báo cáo chung; thẻ xác nhận trước khi sửa file, có bản sao lưu | Theo lệnh dùng | $30–45 |
| H6 | Hạ tầng: nhập điểm khảo sát từ Excel / CSV (đổi trục VN-2000), ghi cao độ, đường đồng mức, trắc dọc theo tuyến, trắc ngang tại các cọc | 2D / Full | $40–60 |
| H7 | MEP 3D: đi ống tròn và ống gió chữ nhật theo tuyến (cỡ ống, độ dốc, cao độ), co / tê ở chỗ rẽ, layer theo hệ, thống kê chiều dài theo hệ và cỡ ống, soát va chạm với dầm / cột (dùng lại lệnh có sẵn) | 3D / Full | $35–50 |
| H8 | Kết cấu: móng đơn / móng băng; bản vẽ thép dầm, cột, sàn (mặt cắt, ký hiệu thanh); bảng thống kê thép (đường kính, chiều dài, số thanh, khối lượng) | Móng 3D: 3D / Full; thép: 2D / Full | $45–60 |
| H9 | Giao diện tiếng Anh: chọn ngôn ngữ trong ⚙; chữ trên khung chat, thẻ xác nhận, thông báo, bộ cài; Claude trả lời theo ngôn ngữ chọn | Mọi gói | $30–45 |
| Cuối | Test tổng thể; kiểm tra độc lập (agent mới); bộ cài thử | — | $35–55 mỗi lần |

- **Chi phí và thời gian (ước theo số thật đợt F, G):**
  - chia hai phần: phần 1 (H1 → H5 + cuối, ra bộ cài bản 6) $135–205, khoảng 7–10 giờ; phần 2 (H6 → H9 + cuối, ra bản 7)
    $190–270, khoảng 10–14 giờ. Tổng $325–475, đắt hơn làm một mạch khoảng $30–40 vì thêm một lượt kiểm cuối;
  - làm một mạch: $295–435, khoảng 17–23 giờ, một bộ cài khi xong hết;
  - chưa tính lúc dừng vì chạm giới hạn sử dụng 5 giờ (dùng chung mọi thread; đợt G dừng khoảng 3 giờ).
- **Thứ tự và các cặp chạy cùng lúc (chủ dự án đồng ý 26/11):**
  - phần 1: H1 với H2 (bộ cài, PDF, soát lỗi / xuất file: khác mảng); rồi H3 với H4 (cả hai đọc file bản vẽ khác, thread
    gộp đưa phần đọc file về một chỗ); rồi H5 riêng (dùng chuẩn công ty của H4, soát lỗi và in PDF đã có);
  - phần 2: H6 với H7 (hạ tầng 2D, ống 3D); rồi H8 riêng; H9 sau cùng, riêng, vì đụng mọi chữ trên giao diện và phải dịch
    cả chữ của các đợt trước.
- **Thread:** dùng lại ba thread lưu được lên GitHub (đợt F1, Test & sửa F1, đợt F2), viết và rà là hai thread khác nhau;
  kiểm tra độc lập mở thread mới (không cần lưu). Xuất phát từ nhánh chốt `full/nang-cap-g-tong-the` @ `547d6af`.
- **Con số:** mỗi thread ghi bảng "Con số chờ chủ dự án duyệt" và "Quyết định tự chọn" trong bàn giao của đợt mình
  (`docs/ban-giao/nang-cap-hN.md`), phần thử tay trong `docs/checklist-dot-hN.md`; test tổng thể mỗi phần gom vào
  `docs/dot-h-cho-duyet.md` và `docs/checklist-tong-the.md`.
- **Nhánh:** H1, H2 tách từ `547d6af` (`full/nang-cap-h1`, `full/nang-cap-h2`, rà ở `…-test`); thread viết H3 gộp hai
  nhánh rà, CI xanh rồi báo commit gộp cho H4 tách nhánh; thread viết H5 gộp H3 + H4; test tổng thể phần 1 ở
  `full/nang-cap-h-tong-the`.
- **Giới hạn nêu rõ cho khách:**
  - bảng thép là thống kê từ bản vẽ, không phải tính toán kết cấu (không tính cần bao nhiêu thép);
  - MEP chỉ vẽ theo cỡ ống khách đưa, không tính thủy lực / lưu lượng;
  - trắc dọc, trắc ngang, móng, thép theo TCVN; kết quả là bản vẽ hỗ trợ, kỹ sư vẫn kiểm.
- **Số tiêu chuẩn phần 2 (H6, H7, H8):** thread Test & sửa F1 gom xong 26/11 16h13 (18 nhóm, 6 chỗ cần đối chiếu bản TCVN chính thức):
  [`dot-h-so-tieu-chuan.md`](dot-h-so-tieu-chuan.md). **Chủ dự án duyệt 26/11 ~19h20: "Dùng hết số đề xuất"** (vạch lý trình 50 m mặt bằng / 20 m trắc; không cộng hao hụt; 6 chỗ chưa chắc ghi "kỹ sư đối chiếu TCVN"). Đã chuyển xuống H6, H7; H8 dùng khi giao.
- **Bản 5 chưa chạy trên AutoCAD thật.** Lỗi chủ dự án báo khi thử bản 5 được sửa trước và gộp vào chuỗi đợt H.
- Lệnh mới làm tăng token mở chat; nạp gọn lệnh (đợt F4) giữ mức tăng nhỏ, đo lại ở test tổng thể.

### Tiến độ đợt H

| Đợt | Thread viết | Thread rà | Nhánh | Trạng thái |
| --- | --- | --- | --- | --- |
| H1 | Thread đợt F1 `session_01D56HmFAo4dZ7c8sbeNB9eh` (giao 26/11 14h05) | Thread Test & sửa F1 `session_01D56HmFrL65iF9oJokvqXw5` (giao 26/11 14h48), nhánh `full/nang-cap-h1-test` | `full/nang-cap-h1` (từ `547d6af`) | Viết xong 14h43: skill nâng cấp giữ bản khách đã sửa (bản mới đặt cạnh, tên `SKILL.ban-moi.md`), đọc trang PDF bằng bộ đọc có sẵn của Windows (bộ cài +0 MB), KFG-43, 14 test lõi + 5 test trợ lý từ bản vá F2 (điểm 1 đúng, không cần sửa). `8ad7d9d` (code `2fb37b7`), CI 45775374409 đỏ (test so `\n` hỏng vì CRLF, đã sửa) → 45776040553 xanh, lõi 1472, trợ lý 412 (log Windows: 409 qua, 3 lỗi cũ). Số chờ duyệt: chờ dựng trang 30 s, rộng trang 1024–6000 px, tên `.ban-moi`. **Rà xong 15h12:** sửa 4 lỗi (1 nặng H1T-01: dòng báo "skill có bản mới" bị xóa ngay khi khung chat nạp lịch sử nên khách không thấy; bản mới thứ hai ghi đè bản `.ban-moi` khách đã sửa; ảnh PDF dựng dở bị dùng lại; thư mục tạm không dọn), `24aaa41` (code `67ac8e0`), CI 45779651447 xanh (UI 38, log còn đúng 3 lỗi test cũ), lõi 1478, trợ lý 412, ≈ $7. Số mới chờ duyệt: hậu tố `-2`, `-3`… cho bản mới thứ hai trở đi |
| Sửa CI | Thread đợt F1 `session_01D56HmFAo4dZ7c8sbeNB9eh` (giao 26/11 14h48) | Thread viết H3 xem lại khi gộp | `full/nang-cap-h-sua-ci` (từ `547d6af`) | Thread H1 phát hiện: bước test trợ lý trên CI Windows bỏ qua mã lỗi của `npm test`. Log có `# fail 3` từ bản chốt G (run 45710924398) và bản 5 (45713707097): F5 multileader, G5 xem ảnh vẽ lại, KT-42. Xong 14h58: **cả 3 là lỗi của test** (đường dẫn file kiểu Linux, xuống dòng CRLF), sản phẩm và bản 5 không bị ảnh hưởng; bước test trợ lý và bước bộ cài giờ kiểm mã lỗi sau từng lệnh, thêm test giữ cho lỗi không quay lại. `c29fb9e` (code `554307b`), CI 45778275884 xanh, log `# fail 0` (409 qua). `full/ban-thu-noi-bo` có `build.yml` riêng cùng lỗi: lần build bộ cài thử sau chép 5 dòng kiểm sang |
| H2 | Thread Test & sửa F1 `session_01D56HmFrL65iF9oJokvqXw5` (giao 26/11 14h05) | Thread đợt F2 `session_01D56HmFcYrzsme7GoBm8tNC` (giao 26/11 14h35), nhánh `full/nang-cap-h2-test` | `full/nang-cap-h2` (từ `547d6af`) | Viết xong 14h31: `export_drawing` (DXF, DWG 2018 → 2000, mặc định 2013; FBX 7.4 plugin tự ghi, gói 3D / Full), `21c6d90` (code `3d64e75`), CI 45774685657 xanh, lõi 1466, trợ lý 411. Số chờ duyệt: đời mặc định 2013, danh sách đời, tối đa 2 000 khối mỗi FBX. Chưa mở FBX bằng Blender / 3ds Max. **Rà xong 14h59:** sửa 6 lỗi (1 vừa: FBX thiếu pháp tuyến, khối có thể bị tô bóng tròn; 5 nhẹ), `e3d395b` (code `7ef0740`), CI 45778398891 xanh (log còn đúng 3 lỗi test cũ, đã sửa ở nhánh Sửa CI), lõi 1471, trợ lý 412, ≈ $6,7 |
| H3 | Thread đợt F1 `session_01D56HmFAo4dZ7c8sbeNB9eh` (giao 26/11 15h00): gộp H1-test + H2-test + Sửa CI, thêm phần dùng chung "mở bản vẽ khác chỉ để đọc", CI xanh, báo commit gộp, rồi viết | Thread Test & sửa F1 `session_01D56HmFrL65iF9oJokvqXw5` (giao 26/11 15h50), nhánh `full/nang-cap-h3-test` | `full/nang-cap-h3` | **Gộp xong 15h29:** `98eecf1` (H1-test + H2-test + Sửa CI, thêm `OtherDrawing.Open` dùng chung), CI 45782279919 xanh, log `# fail 0`, lõi 1520, trợ lý 419. **Viết xong 15h49:** `compare_drawings` (mọi gói; khối 3D ở gói 3D / Full): khớp theo handle khi cùng gốc, theo hình học khi khác gốc; đám mây trên layer `X-SO-SANH`, xuất Excel; không dùng lệnh COMPARE có sẵn (không có API). `738612f` (code `d5b74a0`), CI 45784702090 xanh, log `# fail 0`, lõi 1530, trợ lý 423, ≈ $22 cả bước gộp. Số chờ duyệt: dung sai 1 mm, thể tích 0,1 %, 20 000 đối tượng, ngưỡng cùng gốc 50 %, 100 dòng trong chat, 50 / 500 mây, lề mây 5 % (≥ 100 mm), màu 3 / 1 / 2, tên layer, file ≤ 200 MB. **Rà xong 16h09:** sửa 4 lỗi (1 nặng H3T-01: hai bản vẽ khác nhau tạo từ cùng file mẫu bị khớp nhầm theo handle, báo "đổi" tràn lan; file không đặt đơn vị bị đổi đơn vị sai 1000 lần; số làm tròn bị báo "đổi"; khoanh lần hai không báo mây cũ), `12e3848` (code `e418b55`), CI 45787556240 xanh, log `# fail 0`, lõi 1536, trợ lý 423, ≈ $6 |
| H4 | Thread đợt F2 `session_01D56HmFcYrzsme7GoBm8tNC` (giao 26/11 15h01) | Thread đợt F1 `session_01D56HmFAo4dZ7c8sbeNB9eh` (giao 26/11 16h04), nhánh `full/nang-cap-h4-test` | `full/nang-cap-h4` (từ `98eecf1`) | Thiết kế xong: lệnh `company_standard` (học / xem / xóa), lưu ở `%LOCALAPPDATA%\ClaudeCAD\chuan-cong-ty\`, tham số `company` cho áp chuẩn / soát lỗi / tạo tờ. **Viết xong 16h03:** học từ `.dwg` / `.dwt` / `.dxf` (layer, kiểu chữ / kích thước / ghi chú, khung tên, khổ giấy, khung nhìn, đơn vị), lưu JSON + bản chép file mẫu; `7d0a8a5` (code `8e72fe6`), CI 45786657864 xanh, log `# fail 0`, lõi 1530, trợ lý 422, ≈ $9,3. Token mở chat gần như không đổi (Full 21,0k → 21,1k). Số chờ duyệt: 20 bộ / máy, 1 000 layer, 100 kiểu mỗi loại, 10 khung tên / khổ giấy, 12 cỡ chữ, bản chép ≤ 50 MB, tên ≤ 60 ký tự, sai số khổ giấy 2 mm. **Rà xong 16h24:** sửa 9 lỗi (JSON hỏng không xóa được; tên bộ chuẩn trùng tên thiết bị Windows; file mẫu đang mở ở máy khác làm mất khung tên; layer khác chuẩn bị thay cả layer, nay chỉ đặt lại màu / nét; khung tên nằm sai layer; khổ giấy khác mẫu không báo; `fix_drawing` áp nhầm kiểu VN; file mẫu đơn vị mét không báo…), `94314f6` (code `2c1b44a`), CI 45790012533 xanh, log `# fail 0`, lõi 1548, trợ lý 425, ≈ $10 |
| H5 | Thread đợt F2 `session_01D56HmFcYrzsme7GoBm8tNC` (giao 26/11 16h04): chờ rà H3 + H4 xong, gộp `full/nang-cap-h4-test` + `full/nang-cap-h3-test`, CI xanh, rồi viết | Thread Test & sửa F1 `session_01D56HmFrL65iF9oJokvqXw5` (giao 26/11 17h00), nhánh `full/nang-cap-h5-test` | `full/nang-cap-h5` | Thiết kế xong: lệnh `batch_files` (soát / đếm block / áp chuẩn / in PDF), một file mỗi lần gọi, sao lưu vào `<thư mục>\_sao-luu-claudecad\<giờ>\` rồi ghi qua file tạm. Gộp xong 16h41: `5184962`, CI 45792384874 xanh, `# fail 0`. **Viết xong 16h59:** `batch_files` (gói 2D / Full): soát lỗi (cả chuẩn công ty), đếm block, áp chuẩn, in PDF cho cả thư mục; chưa có thẻ thì chỉ lập kế hoạch; mỗi lần một file; bỏ qua file chỉ đọc / đang mở. `5acde3b` (code `a6ac65d`), CI 45795177430 xanh, `# fail 0`, lõi 1572, trợ lý 434, ≈ $8,9. Số chờ duyệt: 200 file / lượt, 5 cấp thư mục con, kể 30 tên file, 3 nhóm lỗi / file, 200 MB / file, tên thư mục sao lưu. Chưa làm sửa lỗi / so sánh hàng loạt. **Rà xong 17h21:** sửa 4 lỗi (1 nặng H5T-01: in PDF hàng loạt dừng sau file đầu vì khung chat tưởng khách chuyển bản vẽ; file tạm sót lại bị lấy như bản vẽ khách; lượt bị chặn giữa chừng không kể file đã áp chuẩn; file lỗi thiếu tên), `9c0c39a` (code `46b93f2`), CI 45798656330 xanh, `# fail 0`, lõi 1576, trợ lý 436, ≈ $8 |
| Test tổng thể phần 1 | Thread đợt F1 `session_01D56HmFAo4dZ7c8sbeNB9eh` (giao 26/11 17h00): chờ rà H5 xong, tạo `full/nang-cap-h-tong-the`, rà chéo H1 → H5, đo token, gộp checklist, lập `docs/dot-h-cho-duyet.md` | — | `full/nang-cap-h-tong-the` | 17h22: rà H5 xong, bắt đầu (từ `9c0c39a`). **Xong 17h33:** sửa 2 lỗi chéo (TTH-1: áp chuẩn hàng loạt sao lưu trước khi biết file đọc được; TTH-2: ba lệnh file chạy theo UCS) + 1 lỗi tài liệu (tên lệnh tự kiểm); gộp checklist đợt H vào checklist tổng (H0 rủi ro cao ~40 phút); lập `docs/dot-h-cho-duyet.md`; token mở chat tăng ~0,1–0,2k. `aa5753c` (code `9612510`), CI 45802392263 xanh, `# fail 0`, lõi 1581, trợ lý 436 |
| Kiểm tra độc lập phần 1 | Thread mới `session_01D56HmH63NM9pSxbHQh6Ckv` (mở 26/11 17h46), chỉ ghi lỗi (KTH-xx) | — | đọc `full/nang-cap-h-tong-the` @ `aa5753c` | **Xong 18h05: 27 lỗi KTH** (2 nặng ở H5: bấm Đồng ý xong `batch_files` không chạy file nào; mỗi file chỉ có 30 giây), 13 vừa, 12 nhẹ; ~$13. Báo cáo: [`ban-giao/kiem-tra-doc-lap-dot-h-phan-1.md`](ban-giao/kiem-tra-doc-lap-dot-h-phan-1.md) |
| Sửa KTH | Thread đợt F2: H5 (KTH-01 → 08, `full/nang-cap-h-sua-kth-c`); thread Test & sửa F1: H1 / H2 / H3 (KTH-15 → 26, `full/nang-cap-h-sua-kth-b`); thread đợt F1: H4 + prompt (KTH-09 → 14, 27) ngay trên nhánh tích hợp, rồi gộp hai nhánh kia, CI | Thread kiểm tra độc lập soát lại | `full/nang-cap-h-tong-the` | Giao 26/11 18h10. **Sửa xong 18h33:** phần H5 `kth-c` @ `5ce5296` (cả 2 nghi vấn đúng là lỗi: macro chạy `batch_files` không thẻ, thời gian chờ 30 s của các lệnh file); phần H1 / H2 / H3 `kth-b` @ `bf21eee`; phần H4 + prompt `b2e7549`; gộp `b7e408f` (code `0275e38`), CI 45810078065 xanh, `# fail 0`, lõi 1605, trợ lý 441. Số mới vào `dot-h-cho-duyet.md` mục "Sau kiểm tra độc lập". 18h35 nhờ thread kiểm tra độc lập soát lại |
| Bộ cài thử bản 6 | Thread Bộ cài thử nội bộ `session_01D56HmEzAMRB7RXVJqoQPnD` | — | `full/ban-thu-noi-bo` | 18h36 giao bước 0 (thử gộp, `build.yml` giữ kiểm `$LASTEXITCODE`). 19h01 soát lại lượt 2: 28 / 28 lỗi KTH sửa đúng, 0 lỗi mở. **Bản 6 xong 19h05:** `5ab2fab` (CI trên `bd65f07`), CI 45815996979 xanh, `# fail 0`, UI 38, artifact `AgentToAutoCADFull-ThuNoiBo-nang-cap-6-0.9.4` (141 MB, id 15114863910). Báo cáo: [`bao-cao-dot-h-phan-1-26-11.md`](bao-cao-dot-h-phan-1-26-11.md) |
| **Phần 2** H6 hạ tầng | Thread đợt F2 `session_01D56HmFcYrzsme7GoBm8tNC` (giao 26/11 19h03) | — | `full/nang-cap-h6` (từ `76ecfae`) | Viết xong 19h42: lệnh `terrain`, `71f861d` (code `6d71e40`), CI 45820831569 xanh, `# fail 0`. **Rà xong 20h07** (thread đợt F1, `full/nang-cap-h6-test`): sửa 5 lỗi (1 nặng H6T-3: bản vẽ đơn vị mét to gấp 1000 lần), `e606e52` (code `c9f2c6b`), CI 45824175827 xanh, `# fail 0` |
| **Phần 2** H7 MEP 3D | Thread Test & sửa F1 `session_01D56HmFrL65iF9oJokvqXw5` (giao 26/11 19h03) | — | `full/nang-cap-h7` (từ `76ecfae`) | Viết xong 20h03: `draw_mep`, `mep_report`; độ dốc D60 2,5 % (chủ dự án chốt thêm 26/11), 3 lỗi người rà báo trước đã sửa; `3d81e0f` (code `d545308`), CI 45823603185 xanh, `# fail 0` (3 lượt CI, quá 1). **Rà xong 20h35** (thread đợt F2, `full/nang-cap-h7-test`): sửa 6 lỗi (1 nặng H7T-01: ống gió X → lên → Y đặt sai hướng đoạn trên; H7T-06: `check_drawing` không báo layer MEP ngoài chuẩn), `811a63b` (code `4ebdf21`), CI 45829061569 xanh, `# fail 0` |
| **Phần 2** H8 kết cấu | Thread Test & sửa F1 (giao bước 0 26/11 20h00) | — | `full/nang-cap-h8` (từ H6-test, gộp H7-test) | Bước 0 xong: `build_footing`, `draw_rebar`, `rebar_schedule`, skill `ve-ket-cau`. 20h36 cho "đi": gộp H6-test + H7-test (`7d023db`, CI 45831302439 xanh). **Viết xong 21h30:** `build_footing`, `draw_rebar`, `rebar_schedule`, skill `ve-ket-cau`; 3 lỗi người rà báo trước đã sửa (số hiệu trùng, cộng nối chồng, bẻ L 10d); `872ad6b` (code `ca89b95`), CI 45837703644 xanh, `# fail 0`. **Rà xong 21h40** (thread đợt F2, `full/nang-cap-h8-test`): sửa 3 lỗi (mặt cắt dầm ghi 1:20 nhưng vẽ 1:50; nhãn đai thiếu a200; cột chưa kiểm khe hở thanh), L = 6440 tính lại khớp; commit cuối `e7990a2` (code `886e699`), CI 45840644593 xanh, `# fail 0`, lõi 1671, trợ lý 457, ~$8. Để lại (nhẹ, ghi vào báo cáo phần 2): lớp bảo vệ móng 40/70 chưa lệnh nào dùng (chưa vẽ thép móng); skill `ve-ket-cau` là `plan: 2d` nên máy gói 3D không có phần móng của skill; bảng tiêu chuẩn ghi Ø32 6,31 kg/m, code ra 6,32 (làm tròn đúng). Bàn giao: `docs/ban-giao/nang-cap-h8-test.md` |
| **Phần 2** H9 tiếng Anh | Thread đợt F1 (giao bước 0 26/11 20h37) | — | `full/nang-cap-h9` (từ H8-test) | Bước 0 xong: khoảng 1 300 chuỗi; bọc `Tr("…")`, bảng dịch một chỗ (C# / TS), tiếng Việt làm khóa, test bắt chuỗi thiếu; Claude trả lời tiếng Anh (skill không dịch); đổi ngôn ngữ trong ⚙ (chữ khung chat đổi ngay, câu trả lời của Claude từ chat mới); bộ cài có bước chọn ngôn ngữ. **Chủ dự án chốt 26/11 ~20h45: chữ vẽ vào bản vẽ giữ tiếng Việt.** Ước $35–45, 3–4 giờ. **21h42 cho "đi" từ `886e699`**; thread Test & sửa F1 đọc trước, nêu 9 chỗ dễ sót (câu dặn "trả lời tiếng Việt" viết cứng, tên nút trong lời dặn Claude, nhận xác nhận gõ tay có từ phủ định, chữ bản vẽ / Excel, chuỗi làm mã so sánh, câu ghép, chữ do trợ lý sinh, bộ cài, chữ H6 → H8). Luồng chính tự chọn: file Excel giữ tiếng Việt như bảng trên bản vẽ; xuất chat Markdown theo ngôn ngữ giao diện. **Viết xong 22h40:** bảng tiếng Anh ~940 câu, ô "Ngôn ngữ / Language" trong ⚙, bộ cài hỏi ngôn ngữ, test bắt câu thiếu bản dịch, 2 UI test English; Claude trả lời tiếng Anh từ tin nhắn kế tiếp. CI lượt 1 (45848503474) đỏ: 1 test bộ cài không chịu xuống dòng CRLF trên Windows, đã sửa; **lượt 2 `60a2047`, CI 45850823367 xanh**, `# fail 0`, lõi 1681, trợ lý 464. **Rà xong 23h01** (thread Test & sửa F1, `full/nang-cap-h9-test`): sửa 3 lỗi, 2 nặng ở xác nhận gõ tay (dấu nháy cong "don’t" và câu có điều kiện "đồng ý nhưng giữ tường" bị tính là đồng ý; nay là không), máy nâng cấp lấy ngôn ngữ của bộ cài khi ⚙ chưa chọn; commit cuối `7834e43`, CI 45854163617 xanh, `# fail 0`, lõi 1682, trợ lý 466. Bàn giao: `docs/ban-giao/nang-cap-h9-test.md` |
| **Phần 2** Test tổng thể | Thread đợt F2 (bước 0 26/11 22h48) | — | `full/nang-cap-h-tong-the-2` (từ H9-test) | 23h05 bắt đầu từ `7834e43`. **Xong 23h28:** không lỗi chéo nặng, sửa 1 nhẹ (câu "kỹ sư đối chiếu TCVN" trong mô tả `draw_mep`), thêm 5 test chéo; số tiêu chuẩn trong code khớp bản duyệt; giữ skill `ve-mep` / `ve-ket-cau` `plan: 2d` (quyết định 12/11, ghi "Quyết định tự chọn"); token nạp gọn 2D 13,9k → 14,1k, 3D 19,2k → 19,3k, Full 21,2k → 21,5k, English +0,4k; checklist khối "Đợt H phần 2" + `dot-h-cho-duyet.md` phần 2. `6bcd5b5` (code `8c46a8e`), CI 45857510577 xanh, `# fail 0`, lõi 1687, ~$10. Bàn giao: `docs/ban-giao/test-tong-the-dot-h-phan-2.md` |
| **Phần 2** Kiểm tra độc lập | Thread mới `session_01D56HmJCdGyyQVo7VxMC1g4` (mở 23h10) | — | đọc `full/nang-cap-h9-test` @ `7834e43`, rồi soát thêm `tong-the-2` | **Xong 23h28 (~$15): 36 lỗi KTP** (3 nặng: chọn English trong ⚙ không có tác dụng; "ko đồng ý" / câu có điều kiện bị tính là đồng ý). Báo cáo: `docs/ban-giao/kiem-tra-doc-lap-dot-h-phan-2.md` |
| **Phần 2** Sửa KTP | Ba thread, giao 23h30 | — | A `full/nang-cap-h-sua-ktp-a` (H9), B `full/nang-cap-h-sua-ktp-b` (H7 / H8), C ngay trên `full/nang-cap-h-tong-the-2` (H6 + gộp + CI) | Xong 27/11 00h08: A `06c3fb6`, B `bca2b36`, C `0ed7562`; gộp `0d5da4c`, CI 45863381169 xanh (lõi 1708, trợ lý 467), commit cuối `5611f3f`. Soát lại lượt 1: 31 đúng, 5 chưa đủ, 12 lỗi mới → sửa lượt 2 `83508ee` (CI 45869276807); soát lượt 2: 14 đúng, 6 lỗi mới → sửa lượt 3 `f94e2e2` (CI 45873682917 xanh, lõi 1723, trợ lý 467); soát lượt 3 (cuối, chủ dự án chốt): 8 / 8 đúng, còn 1 lỗi nhẹ KTP-55. Tổng 55 lỗi, 54 sửa đúng. Chủ dự án chốt thêm 27/11: khe thép dầm 25 / 30 mm, thép cột 50 mm |
| **Phần 2** Bộ cài thử bản 7 | Thread Bộ cài thử nội bộ `session_01D56HmEzAMRB7RXVJqoQPnD` (giao 27/11 01h22) | — | `full/ban-thu-noi-bo` (gộp `f94e2e2`) | **Xong 01h38:** `24f3b0d`, CI 45876397319 xanh (lõi 1733, trợ lý `# fail 0`), artifact `AgentToAutoCADFull-ThuNoiBo-nang-cap-7-0.9.4` ([tải](https://github.com/Tieudao-dot/Agent-to-AutoCAD-Full/actions/runs/45876397319/artifacts/15146375314), 142 MB, id 15146375314, tới 24/02/2027), ≈ $6,6. Báo cáo: [`bao-cao-dot-h-phan-2-26-11.md`](bao-cao-dot-h-phan-2-26-11.md) |

## Đợt I: bộ chuẩn công ty học từ tài liệu + kế hoạch thông số (chốt 02/12/2026)

Đề xuất chi tiết: [`de-xuat-hoc-so-tu-tai-lieu.md`](de-xuat-hoc-so-tu-tai-lieu.md).

**Chủ dự án chốt 02/12/2026:**
1. **Phạm vi:** cả hai bước, chạy liền.
   - Bước 1: kết cấu, ống MEP, hạ tầng.
   - Bước 2: kích thước 3D kiến trúc.
2. **Gộp với "chuẩn công ty" (H4)** thành **một bộ chuẩn công ty**: layer / kiểu chữ / khung tên học từ bản vẽ mẫu, cộng số học
   từ tài liệu (PDF / Word / Excel / ảnh).
3. **Mọi gói đều dùng được**; mỗi gói chỉ thấy nhóm số của lệnh mình có.
4. **Kế hoạch thông số + nguồn trước khi làm** (quy tắc chủ dự án thêm 02/12): áp cho mọi lệnh có số mặc định, kể cả khi khách
   chưa có bộ chuẩn.
   - Claude hiện bảng số sẽ dùng, ghi nguồn từng số (khách nói / tài liệu nào, trang nào, câu gốc / bản vẽ mẫu / bản vẽ đang
     mở / mặc định plugin, có tiêu chuẩn thì ghi / Claude tự chọn). Khách xác nhận rồi mới làm.
   - Bỏ qua khi: mọi số do khách nói; lệnh không có thông số; việc chỉ đọc.
   - Có ô tắt trong ⚙, bật sẵn.
5. **Chạy liền như đợt H.**
   - Khoảng hợp lý từng mục và số thường (vd số bộ chuẩn tối đa) dùng số đề xuất, để ở một chỗ, lập bảng chờ duyệt; duyệt một
     lần ở báo cáo cuối.
   - Phát sinh số theo tiêu chuẩn mới thì vẫn hỏi chủ dự án trước.
6. **Chạy song song I1 với I2** (đồng ý 02/12).
7. **Bộ cài thử nội bộ:** tạm để **không hết hạn** (chủ dự án chốt 02/12; sau này chủ dự án tự đặt thời hạn hiệu lực cho plugin).

**Các bước:**

| Bước | Việc | Người viết / rà | Nhánh |
| --- | --- | --- | --- |
| I1 | **Bộ chuẩn công ty mở rộng:**<br>• danh mục mục số + khoảng hợp lý cho nhóm kết cấu / ống / hạ tầng (`H6Numbers`, `H7Numbers`, `H8Numbers`);<br>• đọc tài liệu (PDF / Word / Excel / ảnh), Claude tìm số theo danh mục kèm câu gốc + trang;<br>• bảng duyệt (thẻ), lưu / chọn / xuất / nhập / quay về mặc định;<br>• gộp với bộ chuẩn H4; lọc theo gói;<br>• các lệnh H6 / H7 / H8 đọc số từ bộ đang chọn | Thread đợt F2 viết (đã viết H4); thread khác rà | `full/nang-cap-i1` (từ `full/nang-cap-h-tong-the-2` @ `f94e2e2`) |
| I2 | **Gom số kích thước 3D kiến trúc** (tường, cao tầng, sàn, cửa, thang, lan can, mái, dầm, cột… đợt A → F) về một chỗ `ArchNumbers`, **không đổi kết quả khách thấy**; test chứng minh số trước = sau | Thread Test & sửa F1 viết; thread khác rà | `full/nang-cap-i2` (từ `f94e2e2`), song song I1 |
| I3 | Gộp I1 + I2, CI xanh. Rồi:<br>• nối nhóm 3D kiến trúc vào bộ chuẩn;<br>• **kế hoạch thông số + nguồn** cho mọi lệnh có số mặc định: lời dặn Claude, thẻ kế hoạch, ghi nguồn trên kết quả, ô ⚙ | Viết / rà theo thread rảnh | `full/nang-cap-i3` |
| Cuối | Test tổng thể → kiểm tra độc lập (agent mới) → sửa / soát → **bộ cài thử bản 8** (không hết hạn) → báo cáo | | `full/nang-cap-i-tong-the` |

**Tiến độ đợt I:**

| Bước | Thread | Nhánh | Trạng thái |
| --- | --- | --- | --- |
| I1 viết | Thread đợt F2 `session_01D56HmFcYrzsme7GoBm8tNC` | `full/nang-cap-i1` | **Xong 02/12 12h21:** lệnh `company_numbers`, danh mục 56 số (kết cấu 27, ống 16, hạ tầng 13), đọc Word / Excel / PDF, thẻ duyệt, ⚙ chọn bộ, H6 / H7 / H8 đọc số theo bộ; `ad05aac`, CI 46813694473 + 46815094841 xanh (`# fail 0`, lõi 1740). Chưa thử file thật của khách. Bàn giao: `docs/ban-giao/nang-cap-i1.md` |
| I1 rà | Thread đợt F1 `session_01D56HmFAo4dZ7c8sbeNB9eh` | `full/nang-cap-i1-test` | **Xong 02/12 12h26:** sửa 8 lỗi (3 nặng: số lưu vượt xa khoảng làm lệnh hỏng, đề xuất "khách gõ" không bị kiểm, file nén nở quá lớn; I1T-08: mỗi lệnh ghim một bộ bằng `CompanyNumbers.Pin()`); code `ccc0c8f`, CI 46815643772 + 46816634186 xanh (`# fail 0`, lõi 1749, trợ lý 472). Bàn giao: `docs/ban-giao/nang-cap-i1-test.md` |
| I2 viết | Thread Test & sửa F1 `session_01D56HmFrL65iF9oJokvqXw5` | `full/nang-cap-i2` | **Xong 02/12 11h34:** `ArchNumbers` 40 số, số trước = sau; code `6b49622`, CI 46809235307 xanh (`# fail 0`, lõi 1728, trợ lý 467). Bàn giao: `docs/ban-giao/nang-cap-i2.md` |
| I2 rà | Thread đợt F1 `session_01D56HmFAo4dZ7c8sbeNB9eh` | `full/nang-cap-i2-test` | **Xong 02/12 11h35:** 40 số khớp `f94e2e2`; sửa 2 lỗi (danh mục đổi được lúc chạy, tên số chưa có tiếng Anh), thêm 4 test; `9b8a198`, CI 46810219258 xanh (`# fail 0`, lõi 1732, trợ lý 467). Để lại cho I3: skill gợi ý sàn 120, tường 80–400, khác mặc định lệnh (150, 50–600) |
| I3 viết | Thread Test & sửa F1 `session_01D56HmFrL65iF9oJokvqXw5` | `full/nang-cap-i3` | Gộp I1-test + I2-test `a7a24f9`, CI 46816138428 xanh (`# fail 0`, lõi 1757, trợ lý 472); gộp thêm `ccc0c8f` → `0b73691`. **Xong 02/12 13h24:** code `ad12bcc`, CI 46821328451 + 46822804921 xanh (`# fail 0`, lõi 1777, trợ lý 478); xử lý 15 điểm bước 0 của người rà; prompt +~320 token. Chưa thử Claude thật. Bàn giao: `docs/ban-giao/nang-cap-i3.md`. Luồng chính chọn hộ (chờ duyệt ở báo cáo cuối): kế hoạch thông số là lời dặn + thẻ + lệnh chỉ đọc `parameter_plan`, không chặn cứng, có dòng nhắc khi dùng số mặc định mà chưa có kế hoạch; không đổi số khách đang nhận (sàn 120 của skill / 150 của lệnh giữ nguyên, đưa vào bảng chờ duyệt) |
| I3 rà | Thread đợt F2 `session_01D56HmFcYrzsme7GoBm8tNC` | `full/nang-cap-i3-test` | Rà từ 02/12 13h10: lượt đầu sửa 4 lỗi (nặng nhất: Claude ghi được nguồn "khách nói" bằng câu trích chỉ có con số), `c7a9ef7`, CI 46823253610 xanh; thêm `9776927`, CI 46824785264 xanh (`# fail 0`, lõi 1783, trợ lý 479) |
| Test tổng thể | Thread đợt F1 `session_01D56HmFAo4dZ7c8sbeNB9eh` | `full/nang-cap-i-tong-the` | **Xong 02/12 13h47:** sửa TTI-01 (13 mã skill đã phát hành thiếu trong `KnownShipped`), `dot-i-cho-duyet.md`, khối "Đợt I" của checklist; `8034bcd`, CI 46827414251 xanh (`# fail 0`, lõi 1785, trợ lý 479). Prompt +0,8–0,9 nghìn token mỗi tin. Bàn giao: `docs/ban-giao/test-tong-the-dot-i.md` |
| Kiểm tra độc lập | Thread mới `session_01D56HmJ9prJxf9oXg6NcyLF` | đọc `full/nang-cap-i3-test` @ `9776927` | **Xong 02/12 15h59:** 40 lỗi KTI (lượt 1: 35, 7 nặng; lỗi mới sau lượt sửa 1: 5), 40 sửa đúng; soát lại 3 lượt. Báo cáo: `docs/ban-giao/kiem-tra-doc-lap-dot-i.md`. Khoảng $31 |
| Sửa lỗi KTI | Thread đợt F2 (`full/nang-cap-i-sua-kti-c` @ `8221bc0`), thread Test & sửa F1 (`full/nang-cap-i-sua-kti-b` @ `62d5502`), thread đợt F1 (đọc tài liệu + gộp + lượt sửa 2) | `full/nang-cap-i-tong-the` | **Chốt code `cfea555` 02/12 16h05** (đầu nhánh `2d1a6c3` chỉ thêm tài liệu): CI 46841332695 (`4cf42ee`) xanh; 46844690329 (`db5291c`) đỏ vì 1 test nhạy CRLF (lỗi test); 46846218025 (`cfea555`) xanh (`# fail 0`, lõi 1832, trợ lý 480). Bàn giao: `docs/ban-giao/nang-cap-i-sua-kti-{a,b,c}.md` |
| Bộ cài thử bản 8 | Thread Bộ cài thử nội bộ `session_01D56HmEzAMRB7RXVJqoQPnD` | `full/ban-thu-noi-bo` | **Xong 02/12 16h17:** `01aa293` (gộp `cfea555`, bỏ hạn dùng), CI 46848852490 xanh (`# fail 0`, lõi 1840, trợ lý 480), artifact `AgentToAutoCADFull-ThuNoiBo-nang-cap-8-0.9.4` (141,7 MB). Run 46846263556 (`173e48a`, nguồn `db5291c`) đỏ, không dùng. Link đã gửi thread Lưu trữ bộ cài |
| Báo cáo | Luồng chính | `claude/inspiring-cray-58xsmt` | [`bao-cao-dot-i-02-12.md`](bao-cao-dot-i-02-12.md). **Chờ chủ dự án:** thử bản 8 (mục I-0), duyệt con số trong `dot-i-cho-duyet.md`. 7 điểm ở mục 4b: điểm 1, 2, 3 đã chốt 02/12 ~17h20 (xem "Đợt I4 + I5" bên dưới); điểm 4–7 giữ như đang làm trừ khi chủ dự án nói khác |

### Đợt I4 + I5: thẻ kế hoạch thông số sửa được + hỏi trước khi đọc file (chốt 02/12/2026 ~17h20)

Chủ dự án xem lại 7 điểm của báo cáo đợt I, nói (nguyên văn): "Hiển thị con số đề xuất, khách có thể sửa lại và update. Mọi
thông số mà Claude suggest cho khách hàng đều phải nhấn rõ để khác có thể tùy chỉnh theo cá nhân họ", và bảo làm tiếp luôn
(hạn mức tuần còn).

**Đã chốt (02/12):**

| Điểm | Chủ dự án chọn |
| --- | --- |
| Mức sửa số trên thẻ kế hoạch | Sửa ngay trên thẻ + ô tích "dùng số này cho các lần sau" (thành mặc định riêng của khách) |
| Claude quên đưa thẻ | Plugin tự hiện thẻ, khách duyệt / sửa xong mới vẽ. Bỏ qua khi khách đưa đủ số, lệnh chỉ đọc, phát lại macro, ô ⚙ tắt |
| Plugin đọc file ở đâu | File đính kèm hoặc cạnh bản vẽ thì đọc ngay; chỗ khác hiện thẻ hỏi trước |
| Cách chạy | I4 và I5 viết cùng lúc; chạy liền, số và lựa chọn nhỏ duyệt ở báo cáo cuối; có rà chéo và kiểm tra độc lập bằng agent mới trước khi build bản 9 |

**Số chờ duyệt:** sàn dày mặc định 120 mm cho cả skill và lệnh (trước: lệnh để trống ra 150). Luồng chính đề xuất, chủ dự
án chưa nói khác.

**Ước lượng (luồng chính, 02/12):** 5–6 giờ, khoảng $100–150.

**Khi hết hạn mức (chủ dự án dặn 02/12 ~17h35):** mỗi thread push từng phần nhỏ và giữ mục "Đang dở" ở đầu file bàn giao
của mình; luồng chính có lịch kiểm mỗi giờ (`trig_01G1bdZMSfWkwVVDhmfbciPo`) và lịch 20h02 ngày 02/12
(`trig_0118gYpquEggsjW4HbuC9Bsh`) để cho các thread chạy tiếp từ mục đó và báo chủ dự án. Chủ dự án không phải vào thread con.

| Bước | Thread | Nhánh | Trạng thái |
| --- | --- | --- | --- |
| I4 viết (thẻ kế hoạch: số đề xuất nổi rõ, sửa trên thẻ, lưu cho lần sau, plugin tự hiện thẻ, sàn 120) | Thread Test & sửa F1 `session_01D56HmFrL65iF9oJokvqXw5` | `full/nang-cap-i4` (từ `full/nang-cap-i-tong-the` @ `2d1a6c3`) | **Xong:** code `c13c88f`, CI 46862767933 (`1976cea`) + 46887257846 (`ba8591e`) xanh (`# fail 0`, lõi 1844, trợ lý 479; 3 test trợ lý cũ thay bằng 2 test mới + test lõi). Đủ 11 điểm bước 0 của người rà. Chờ duyệt: sàn 120, tên bộ "Số riêng dd-MM-yyyy". Bàn giao: `docs/ban-giao/nang-cap-i4.md` |
| I5 viết (hỏi trước khi đọc tài liệu ở thư mục khác) | Thread đợt F1 `session_01D56HmFAo4dZ7c8sbeNB9eh` | `full/nang-cap-i5` (từ `2d1a6c3`) | **Xong:** code `aee3529`, CI 46861488496 + 46863698054 xanh (`# fail 0`, lõi 1849, trợ lý 483). Đủ 9 điểm bước 0. Không số mới. Bàn giao: `docs/ban-giao/nang-cap-i5.md` |
| I5 rà, I4 rà | Thread đợt F2 `session_01D56HmFcYrzsme7GoBm8tNC` | `full/nang-cap-i5-test`, `full/nang-cap-i4-test` | **Xong 02/12 20h25** (từ 20h, sau khi hạn mức mở lại). I5: 3 lỗi (OneDrive, file kéo từ thư mục mạng, thẻ thêm dòng đường dẫn do plugin ghi), code `f533c29`, CI 46888542360 xanh (lõi 1852, trợ lý 483). I4: 2 lỗi (số không kèm đơn vị bị tính là khách đã đưa; lưu lại số không đổi), code `b99eae5`, CI 46890148394 xanh (lõi 1846, trợ lý 479). Để lại: `storey_height` không bị ép theo thẻ (giao xử lý ở bước gộp). Bàn giao: `docs/ban-giao/nang-cap-i{4,5}-test.md` |
| Gộp + CI | Thread đợt F1 | `full/nang-cap-i-tong-the` | Gộp `1ca83b1` 20h33; sửa `storey_height`; gộp các lượt sửa KTJ. **Chốt code `e27ceab` 22h05** (đầu nhánh `3870526` chỉ tài liệu), CI 46908352329 xanh (`# fail 0`, lõi 1955, trợ lý 482); 6 lượt CI đều xanh. Bàn giao: `docs/ban-giao/test-tong-the-dot-i.md` mục "I4 + I5", `nang-cap-i-sua-ktj-{a,b,c}.md` |
| Kiểm tra độc lập (agent mới) → sửa / soát | Thread mới `session_01D56HmJMzasyU3qsUWh7kei` | đọc `full/nang-cap-i-tong-the` | **Xong 22h00:** 24 lỗi KTJ (2 nặng), 24 / 24 sửa đúng qua 5 lượt soát (7 lỗi do chính bản sửa sinh ra, đều bắt được). Sửa: thread Test & sửa F1 (`ktj-b`), thread đợt F2 (`ktj-c`), thread đợt F1 (nhánh tích hợp). Báo cáo: `docs/ban-giao/kiem-tra-doc-lap-dot-i45.md`. ~$14 |
| Bộ cài thử bản 9 → báo cáo | Thread Bộ cài thử nội bộ `session_01D56HmEzAMRB7RXVJqoQPnD`, luồng chính | `full/ban-thu-noi-bo` | **Xong 22h16:** `7d04be6` (gộp `3870526`), CI 46911488487 xanh (`# fail 0`, lõi 1963, trợ lý 482), artifact `AgentToAutoCADFull-ThuNoiBo-nang-cap-9-0.9.4` (141,7 MB, không hết hạn). Link gửi thread Lưu trữ bộ cài. Báo cáo [`bao-cao-dot-i45-02-12.md`](bao-cao-dot-i45-02-12.md). **Chờ chủ dự án:** thử I-4 / I-5 / I-X2, duyệt sàn 120, chiều cao tầng 3420, tên bộ "Số riêng dd-MM-yyyy" |

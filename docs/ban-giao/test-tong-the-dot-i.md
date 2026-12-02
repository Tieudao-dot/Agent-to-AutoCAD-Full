# Bàn giao: Test tổng thể đợt I (02/12/2026)

*Thread `session_01D56HmFAo4dZ7c8sbeNB9eh`.*

- *Nhánh tích hợp `full/nang-cap-i-tong-the`, tách từ `full/nang-cap-i3-test` @ `9776927` (= I1-test + I2-test + I3 + I3-test), gộp
  tài liệu luồng chính `claude/inspiring-cray-58xsmt` @ `6b5d52a`.*
- *Giữ nhánh này để gộp bản sửa sau kiểm tra độc lập (KTI-xx).*

## 1. Đã làm

- **Rà chéo** 12 điểm giao giữa I1 / I2 / I3 và phần cũ (mục 2). Một lỗi chéo đã sửa: TTI-01.
- **Ba điểm của bước 0:** người rà I3 đã sửa cả ba.
  - Macro lưu số đã dùng: I3T-05.
  - Bảng kế hoạch theo đoạn chat: I3T-06.
  - Block cửa đặt tên theo cỡ thay cho "-TV": I3T-07.

  Đã kiểm lại bằng test của người rà và đọc code.
- **Đo token** cuối đợt H phần 2 (`f94e2e2`) so với cuối đợt I (mục 3).
- **Checklist:** thêm khối **"Đợt I"** vào `docs/checklist-tong-the.md`.
  - **I-0. Thử trước:** các việc dễ hỏng nhất, ghi rõ hai phần chưa kiểm được: đọc PDF / Word / Excel / scan THẬT, và Claude THẬT
    có đưa bảng Thông số trước khi làm và ghi nguồn đúng không.
  - **I-1 / I-3:** gộp từ `checklist-dot-i1.md`, `checklist-dot-i3.md`. I2 không có mục riêng vì không đổi kết quả.
  - **I-X:** 6 mục chéo.
- **`docs/dot-i-cho-duyet.md`:**
  - gom mọi bảng "Con số chờ chủ dự án duyệt" và "Quyết định tự chọn" của I1, I2, I3 và các bản rà; 10 điểm cần chốt ở đầu;
  - bảng 97 mục dựng từ chính danh mục trong plugin;
  - test `TongTheDotITests.Dot_i_cho_duyet_matches_the_code` đỏ khi tài liệu lệch code (mặc định, khoảng, giới hạn cứng, 11 số thường).

## 2. Rà chéo

| # | Điểm giao | Kết quả |
| --- | --- | --- |
| 1 | Không chọn bộ = như cuối đợt H | Đúng: test "trước = sau" của I1 (56 số) và I2 / I3 (41 số) |
| 2 | Bộ chuẩn học số × H4 (bản vẽ mẫu) | Một kho, 20 bộ. Học lại từ bản vẽ mẫu giữ số. Bộ chỉ có số bị lệnh soát / style / tờ / `batch_files` từ chối rõ ràng. `company` chỉ chọn layer, số theo bộ đang dùng (prompt) |
| 3 | H5 `batch_files` | Cả lượt nằm trong một lệnh nên dùng một bộ (`Pin`). Không có `numbers_used`. Thẻ sao lưu không đổi |
| 4 | G1 bộ hồ sơ / G3 dự toán / bảng block | Block cửa đặt tên theo cỡ (I3T-07). `build_3d_from_plan` nhận `CUA-DI…` / `CUA-SO…` theo tiền tố |
| 5 | Macro | Phát lại đúng số lúc ghi (I3T-05) |
| 6 | H9 tiếng Anh | Thẻ duyệt số, bảng Thông số, tên loại nguồn, hai ô ⚙: test thiếu bản dịch / khóa thừa / tiếng Anh trùng xanh |
| 7 | Gói 2D / 3D / Full + chế độ F1 | Danh mục và `parameter_plan` lọc theo gói hiệu lực. Thẻ kế hoạch không tra số ngoài gói (I3T-04) |
| 8 | F4 nạp gọn | `company_numbers` / `parameter_plan` nạp khi cần. `propose_plan` luôn nạp nên schema dài hơn. Đo ở mục 3 |
| 9 | F5 thẻ xác nhận + gõ đồng ý H9 | Duyệt kế hoạch bằng nút hoặc gõ đồng ý (`userConfirmed`). Thẻ xóa / sửa nhiều không đổi khi tắt ô mới (test I3) |
| 10 | Bảng kế hoạch, tin khách gõ | Theo đoạn chat, quên khi Chat mới / đổi bản vẽ (I3T-03, I3T-06) |
| 11 | Chữ tài liệu là dữ liệu | Câu gốc kiểm với file. "Khách gõ / khách nói" kiểm với tin thật, câu trích phải là từ trọn (I1T-02, I3T-01). Nguồn 2 / 3 / 5 do plugin viết |
| 12 | Giới hạn | ½ – 2× cho số thường; mục kiến trúc có giới hạn lệnh thì dùng giới hạn lệnh |
| 13 | **Nâng cấp skill (H1)** | **Lỗi TTI-01**, mục 4 |

## 3. Token (ký tự ÷ 3,5)

Gồm prompt hệ thống + định nghĩa lệnh gửi mỗi lượt. Đo bằng `systemPromptFor` + schema lệnh của `dist-test`, cùng cách đo các đợt
trước.

| Gói | Nạp gọn bật (mặc định): cuối H phần 2 → cuối I | Nạp đủ: cuối H phần 2 → cuối I |
| --- | --- | --- |
| 2D | 14,1k → **15,0k** (+0,9k) | 51,1k → 53,5k (+2,4k) |
| 3D | 19,4k → **20,2k** (+0,8k) | 48,6k → 51,0k (+2,4k) |
| Full · Cả hai | 21,5k → **22,4k** (+0,9k) | 74,5k → 77,0k (+2,5k) |
| Full · 2D | 14,2k → **15,1k** | 51,2k → 53,6k |
| Full · 3D | 19,4k → **20,3k** | 48,7k → 51,1k |

Prompt hệ thống riêng: 2D 13 903 → 15 629, 3D 21 079 → 22 805, Full 21 437 → 23 163 ký tự (+1 726, ≈ +490 token). Phần còn lại là
schema `propose_plan` (luôn nạp). `company_numbers` / `parameter_plan` chỉ thêm tên khi nạp gọn.

## 4. Lỗi đã sửa

| # | Mức | Lỗi | Sửa | Test |
| --- | --- | --- | --- | --- |
| TTI-01 | vừa | **Danh sách mã skill đã phát hành (`SkillSync.KnownShipped`, H1) thiếu 5 skill hiện tại (13 phiên bản):** các skill có từ H6 / H7 / H8 và bản I3 sửa. Máy cài bản có các skill này mà **chưa mở khung chat lần nào** (chưa có `.ban-da-cai.json`), khi nâng lên bản sau sẽ coi skill là "khách đã sửa": giữ bản cũ, bản mới chỉ nằm cạnh (`SKILL.ban-moi.md`). Máy đã mở chat (có `.ban-da-cai.json`) thì không bị, kể cả bản 7 → bản 8. | Thêm 13 mã (cùng script `installer/skill-hashes.sh`). Ghi chú script: thêm mã **mỗi lần sửa skill**, không đợi lúc phát hành. | `NangCapH1Tests.Every_skill_file_of_this_version_is_known_so_the_next_upgrade_replaces_it`: mọi file trong `skills/` phải có mã trong danh sách |

## 5. Đã kiểm

- Lõi **1785 / 1785** (người rà I3: 1783; thêm 2 test). Trợ lý **479 / 479**, `# fail 0`.
- Build `net48` / `net8.0-windows` / `net10.0-windows`: 0 lỗi.
- CI: mục 6.

## 6. CI

- Lượt 1: run 46827414251 trên `8034bcd`, **xanh**: trợ lý `# pass 479` / `# fail 0`, lõi `Failed: 0, Passed: 1785`.
- Sửa sau kiểm tra độc lập (KTI): xem `docs/ban-giao/nang-cap-i-sua-kti-a.md`.

## 7. Chưa kiểm được

- **Chạy trên AutoCAD thật** (mục I-0 checklist):
  - đọc file PDF / Word / Excel / scan thật;
  - Claude thật đưa bảng Thông số và ghi nguồn đúng không;
  - thẻ duyệt, bảng Thông số, ô ⚙.
- **Nâng bản thật** (bản 7 → bản mới) với skill đã sửa / chưa sửa: mục I-X-5.

## I4 + I5 (gộp 02/12/2026)

### Đang dở

- Gộp xong (`1ca83b1`), tài liệu xong (`51f239b`, CI lượt 1 run 46894223094). Điểm `storey_height` của người rà I4 đã sửa (mục dưới).
- Kế tiếp: chờ thread Test & sửa F1 báo commit sửa KTJ-01 (`full/nang-cap-i-sua-ktj-b`), gộp, chạy CI lượt 2 chung, báo luồng chính.

### Đã làm

- Gộp `full/nang-cap-i5-test` @ `428f2da` (fast-forward; code `f533c29`, CI 46888542360) và `full/nang-cap-i4-test` @ `ba6ac88`
  (CI 46890148394) vào nhánh này: commit gộp `1ca83b1`, **không xung đột**. Hai bên cùng đụng `UI/ChatControl.cs` (I5: kéo tài liệu
  vào chat; I4: thẻ kế hoạch), `bo-cai/README.md` (mỗi bên một dòng), `ClaudeCAD.Core.Tests.csproj` (`PlanCards.cs`,
  `DocumentAccess.cs`): kiểm lại đủ cả hai.
- `docs/dot-i-cho-duyet.md`: điểm 3, 6, 11 ghi chủ dự án chốt 02/12 ~17h20 + cách đã làm. *(Luồng chính gọi là "điểm 1, 6, 11": điểm 1
  của báo cáo `bao-cao-dot-i-02-12.md` — plugin tự hiện thẻ khi Claude quên — là điểm 3 trong bảng này.)* Số mới: sàn 120 (điểm 6, đã
  trong bảng 97 mục), tên bộ "Số riêng dd-MM-yyyy" (mục 2). Test `Dot_i_cho_duyet_matches_the_code` kiểm thêm tên bộ và sàn 120.
- `docs/checklist-tong-the.md` khối "Đợt I": thêm I-4 (từ `checklist-dot-i4.md`), I-5 (từ `checklist-dot-i5.md`), mỗi mục có dòng
  **Thử trước**, và I-X2 (chéo I4 × I5: thẻ đọc file + thẻ kế hoạch cùng việc; đổi ngôn ngữ giữa chừng; bấm Không ở thẻ đọc file).

### Rà chéo I4 × I5

| Điểm | Kết quả |
| --- | --- |
| Thẻ đọc file (F5, `request_confirmation`) và thẻ kế hoạch của plugin (I4) trong cùng lượt | Hai cơ chế độc lập: thẻ đọc file mở khóa bằng mã riêng `DocumentAccess.Token` (qua `confirm_handles` → `user_confirmed`), thẻ kế hoạch I4 bằng `PlanCards` / `approved_numbers`. Bấm thẻ này không duyệt thẻ kia. `company_numbers` không ghi bản vẽ nên không bị I4 chặn chờ kế hoạch |
| Đổi ngôn ngữ | Dòng "Đọc file: …" (I5-test) và bảng "Thông số" / "số đề xuất" (I4) đều qua `Tr` + `LangEn`; test H9 (thiếu bản dịch, khóa thừa) xanh sau gộp |
| `ChatControl.cs` dùng chung | Gộp tự động; phần kéo tài liệu (I5) và thẻ kế hoạch (I4) ở chỗ khác nhau; lõi 1866 / 1866, trợ lý 482 sau gộp |

### Điểm người rà I4 để lại: `storey_height` (sửa ở lượt gộp)

- Trước: `build_3d_from_plan` có `storey_height` mà không có `wall_height` thì dựng tường = tầng − sàn; số "Chiều cao tường" trên thẻ
  đã duyệt không được dùng (chỉ báo lệch).
- Sửa: `ParamPlan.CardWallHeight` (`Core/ParamPlanI4.cs`, ngoài `Enforce`): có thẻ đã duyệt chứa `arch.wall_height` và lệnh chỉ có
  `storey_height` thì lệnh lấy chiều cao tường của thẻ làm `wall_height`; `storey_height` vẫn là khoảng cách sàn tới sàn; tường + sàn
  cao hơn tầng thì lệnh từ chối (như khi Claude tự đưa cả hai). Kết quả ghi `wall_height_from_plan_card`. Không thêm mã số mới (không
  có số mới chờ duyệt).
- Test: `NangCapIGopI4I5Tests` (3 test); `NangCapAKt2Tests.KT2_21` đổi theo dòng code mới (câu hỏi "không có sàn" vẫn hỏi khi tường lấy từ
  `storey_height`, không hỏi khi tường lấy từ thẻ).

### Token (ký tự ÷ 3,5; cùng cách đo mục 3)

| Gói | Nạp gọn: `2d1a6c3` → `1ca83b1` | Nạp đủ |
| --- | --- | --- |
| 2D | 15,1k → **15,2k** | 53,7k → 54,0k |
| 3D | 20,3k → **20,4k** | 51,2k → 51,5k |
| Full · Cả hai | 22,4k → **22,6k** | 77,2k → 77,4k |

Tăng ~620 ký tự: luật đọc file trong mô tả `company_numbers` (I5) và luật thẻ kế hoạch (I4).

### Đã kiểm / CI

- Lõi 1866 / 1866 (sau thêm kiểm tài liệu: xem dòng CI), trợ lý 482 / 482 `# fail 0`.
- CI lượt 1: *(ghi khi có)*

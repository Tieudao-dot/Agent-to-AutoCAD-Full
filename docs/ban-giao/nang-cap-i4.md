# Bàn giao: Nâng cấp đợt I4: thẻ kế hoạch thông số sửa được, lưu cho lần sau, plugin tự hiện thẻ

*Người viết: thread Test & sửa đợt F1 (`session_01D56HmFrL65iF9oJokvqXw5`). Nhánh `full/nang-cap-i4`, tách từ `full/nang-cap-i-tong-the`
@ `2d1a6c3`. Người rà: thread đợt F2. Chạy cùng lúc với I5. Thử tay: `docs/checklist-dot-i4.md`.*

## Đang dở (cập nhật mỗi lần push)

- A–E đã viết, commit 1976cea; CI lượt 1 run 46862767933 đang chạy trên 1976cea.
- Đang làm: 11 điểm của người rà (tin 02/12 ~17h20): 2 (macro không bị thẻ ghim), 4 (số "khách đưa" phải có trong tin khách),
  7 (test ô nhập), 8 (thẻ của bản vẽ khác không có hiệu lực).
- Bước kế: test lõi + trợ lý + build 3 target, push, CI lượt 2 (lượt cuối), báo cáo.

**Lời chủ dự án (02/12):** "Hiển thị con số đề xuất, khách có thể sửa lại và update. Mọi thông số mà Claude suggest cho khách hàng đều
phải nhấn rõ để khác có thể tùy chỉnh theo cá nhân họ".

**Chủ dự án đã chốt (02/12):**
1. Sửa trên thẻ và lưu cho lần sau.
2. Claude quên thẻ thì plugin tự hiện thẻ rồi mới vẽ.
3. Chạy liền, không dừng hỏi.

## 1. Đã làm

### A. Số đề xuất nổi rõ

- Dòng có số khách **không** đưa thì ô giá trị in đậm, viền màu nhấn, và cột Nguồn thêm dòng **"số đề xuất, cậu sửa được"** /
  "suggested, you can change it". Các loại đó là: mặc định plugin, Claude tự chọn, Claude đọc từ bản vẽ chưa soát.
  (`ParamPlan.Suggested`, `SuggestedLabel`.)
- Dòng theo bộ chuẩn khách đã lưu hoặc khách nói trong chat hiện như cũ, nhưng vẫn sửa được.
- Khi ô ⚙ tắt (không có thẻ):
  - mỗi dòng `numbers_used` là số đề xuất thì có thêm "(số đề xuất, cậu sửa được)";
  - luật prompt và câu context bảo Claude nói rõ đâu là số đề xuất, khách đổi được.

### B. Sửa ngay trên thẻ

- Ô giá trị là ô nhập, bấm vào là sửa được.
- Kiểm như thẻ duyệt của `company_numbers` (`ParamPlan.CheckValue`):
  - đọc số theo đơn vị của mục ("3,6 m" → 3600 mm; số đếm làm tròn);
  - ngoài khoảng hợp lý: viền đỏ, ghi lý do, vẫn cho bấm;
  - không đọc được số, hoặc ngoài giới hạn cứng của lệnh: viền đỏ, **nút "Làm theo kế hoạch" tắt**.
- Bấm **"Làm theo kế hoạch"**:
  - thẻ đưa mọi giá trị cho plugin;
  - plugin giữ bảng đã duyệt của đoạn chat (`ParamPlan.ApplyEdits`);
  - tin gửi Claude kể các số khách đã sửa.
- Plugin **ép** số của thẻ:
  - lệnh để trống tham số: lệnh đọc số qua một lớp phủ lên bộ chuẩn đang dùng (`ParamPlan.Overlay`, ghim cho cả lệnh / batch);
  - Claude truyền số khác: plugin đặt lại tham số số về số của thẻ (`ParamPlan.Enforce`, kể cả lệnh con của batch), kết quả có
    `plan_numbers_applied`;
  - nguồn của số đó: "khách sửa trên thẻ kế hoạch" (sửa) hoặc "khách duyệt trên thẻ kế hoạch" (không sửa).
- Nút **"Sửa"** (gõ lời) vẫn giữ cho thay đổi không phải con số.

### C. Lưu cho lần sau

- Dòng khách đã sửa (số hợp lệ, có mã) hiện ô **"Dùng số này cho các lần sau"**, mặc định **không tích**.
- Tích rồi bấm "Làm theo kế hoạch" (`ParamPlan.SaveForLater`):
  - số vào **bộ chuẩn đang chọn**;
  - chưa chọn bộ nào thì tạo bộ **"Số riêng dd-MM-yyyy"** / "My numbers dd-MM-yyyy" và chọn nó;
  - đi đúng đường lưu của `company_numbers` (`CompanyNumbers.Save`): giới hạn cứng, tối đa 20 bộ, mỗi gói chỉ lưu số của lệnh mình có;
  - nguồn lưu "khách sửa trên thẻ kế hoạch, ngày dd/MM/yyyy", thẻ / kết quả hiện "… lưu ở bộ "X"".
- Hết chỗ (20 bộ) hoặc số bị từ chối: ghi chú trong chat; số vẫn dùng cho lần này.
- Lần sau, `parameter_plan` / thẻ / lệnh đều lấy số đã lưu.

### D. Plugin tự hiện thẻ khi Claude quên

- Trong `ToolDispatcher.GateParamPlan`, lệnh ghi bản vẽ bị **dừng** khi đủ hai điều kiện:
  - còn số trong danh mục bị để trống (`ParamPlan.Uncovered`);
  - lượt này chưa có kế hoạch được duyệt chứa các số đó.
- Khi dừng:
  - plugin tự dựng thẻ từ số + nguồn của chính lệnh (`ParamPlan.GateRows`): số Claude truyền ghi "Claude tự chọn" kèm ghi chú
    "Claude truyền vào lệnh"; chỉ số của gói đang dùng; batch gộp mọi lệnh con, mỗi số một dòng;
  - không vẽ gì; Claude nhận lời từ chối bắt đầu bằng "Confirmation required (parameter plan)" và kết thúc lượt.
- Khách trả lời thẻ:
  - **"Làm theo kế hoạch"** hoặc gõ đồng ý: Claude chạy lại đúng lệnh, plugin áp số của thẻ. Với câu gõ, trợ lý gửi
    `param_plan_approved` cho plugin theo luật gõ xác nhận có sẵn;
  - **"Bỏ"**: gửi Claude "Bỏ thẻ thông số: đừng vẽ lệnh đó.".
- **Bỏ qua** khi:
  - ô ⚙ tắt;
  - đang phát lại macro (số lúc ghi);
  - lệnh chỉ đọc (cả batch chỉ đọc);
  - lệnh không có số trong danh mục;
  - khách / Claude đã đưa đủ tham số;
  - số đã có trong kế hoạch đã duyệt của lượt. Lệnh sau dùng cùng số thì không hỏi lại.
- Câu nhắc `parameter_plan_reminder` của I3 bỏ: ô bật thì lệnh không chạy khi chưa duyệt; ô tắt thì không nhắc.
- `plan_mismatch` chỉ so khi kế hoạch đã duyệt; trợ lý không còn tự lọc.

### E. Sàn mặc định 120

- `arch.slab_thickness` mặc định 150 → **120** (`ArchNumbers.Defaults.SlabThickness`; bảng trợ lý `plan3d.ts`), khớp skill.
  Khoảng hợp lý giữ 100–250. Chọn bộ có số thì theo bộ.
- Đã sửa test "trước = sau" của I2 và dòng tương ứng trong `docs/dot-i-cho-duyet.md`.

## 2. Con số chờ chủ dự án duyệt

| Số | Ở đâu | Khách thấy gì | Vì sao đề xuất |
| --- | --- | --- | --- |
| Sàn 120 mm (trước 150) | `ArchNumbers.Defaults.SlabThickness`, `agent/src/tools/plan3d.ts` | Lệnh dựng 3D từ mặt bằng để trống độ dày sàn ra 120 | Luồng chính đề xuất 02/12, khớp skill (nhà ở) |
| Tên bộ tự tạo "Số riêng dd-MM-yyyy" / "My numbers dd-MM-yyyy" | `ParamPlan.OwnStandardName` | Bộ chuẩn mới khi chưa chọn bộ mà khách tích "Dùng số này cho các lần sau" | Ngắn, có ngày, đổi tên được ở ⚙ |
| Ô "Dùng số này cho các lần sau" mặc định không tích | thẻ kế hoạch | Không tích thì số chỉ dùng lần này | Theo giao việc |

## 3. Quyết định tự chọn

1. **Cách "tạm dừng" lệnh.** Từ chối lệnh, hiện thẻ, Claude kết thúc lượt; Claude chạy lại sau khi khách duyệt. Không giữ lệnh chờ
   trong pipe, vì lệnh chờ khách lâu sẽ quá thời gian chờ của trợ lý. Đây là cách các cổng xác nhận sẵn có (F5, phá khối) đang làm.
2. **Chỉ ép tham số dạng số.** Tham số dạng chữ (vd bước đai "Ø6a150") không bị viết lại; khác bảng thì `plan_mismatch` báo.
3. **Tham số dùng chung nhiều mã** (vd `diameter` cho 5 cỡ ống) chỉ ép khi biết lệnh dùng mã nào (`UsedCodes` strict).
4. **Gom thẻ.** Batch: một thẻ cho cả batch. Nhiều lệnh rời trong một lượt: luật prompt bảo Claude đưa MỘT `propose_plan` cho mọi
   lệnh. Nếu Claude vẫn quên thì mỗi lệnh có số mới hiện một thẻ; số đã duyệt không hỏi lại.
5. **Gõ đồng ý.** Plugin không tự đoán câu gõ; trợ lý (đã có luật gõ xác nhận) báo `param_plan_approved`.
6. **Thẻ của plugin có nút "Bỏ".** Bấm thì gửi Claude một tin ngắn (một lượt mới) để Claude biết không vẽ.
7. **Ghi chú của Claude và nhãn loại nguồn** giữ như sửa KTI (I3): chữ nguồn do plugin dựng.

## 4. Token

- Luật prompt thêm khoảng 560 ký tự (≈ +140 token mỗi lượt).
- Câu context khi tắt ô ⚙ thêm ≈ 20 token (chỉ khi tắt).
- `numbers_used` thêm "(số đề xuất, cậu sửa được)" mỗi dòng đề xuất (chỉ ở kết quả lệnh có số).

## 5. Đã kiểm

- Lõi **1840 / 1840**: thêm `NangCapI4Tests` 9 test (A, B ×3, C, D ×2, E); sửa test I1 / I3 / I2 theo luật mới.
- Trợ lý **479 / 479**, `# fail 0`:
  - bỏ test câu nhắc cũ;
  - thêm test `param_plan_approved` (gõ đồng ý sau thẻ của plugin / của Claude; nút; gõ sửa số; đồng ý cho câu hỏi khác);
  - test prompt.
- Build `net48`, `net8.0-windows`, `net10.0-windows`: 0 lỗi.
- CI: ghi ở báo cáo cuối.

## 6. Chưa kiểm

- AutoCAD thật: thẻ có ô nhập (viền, màu, ô tích), cổng dừng lệnh và thẻ tự hiện, lưu bộ "Số riêng", batch.
- Claude thật: có kết thúc lượt và chạy lại đúng lệnh sau thẻ của plugin không.
- Đổi ngôn ngữ giữa chừng khi thẻ đang mở: nhãn đọc ngôn ngữ lúc dựng thẻ, giống các thẻ khác.

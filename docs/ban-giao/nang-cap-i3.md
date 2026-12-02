# Bàn giao: Nâng cấp đợt I3: số 3D kiến trúc theo bộ chuẩn + kế hoạch thông số có nguồn

*Người viết: thread Test & sửa đợt F1 (`session_01D56HmFrL65iF9oJokvqXw5`). Nhánh `full/nang-cap-i3`. Người rà: thread đợt F2.
Thử tay: `docs/checklist-dot-i3.md`.*

## 1. Xuất phát

- Tách từ `full/nang-cap-i1-test` @ `4d011a9`, gộp `full/nang-cap-i2-test` @ `7eb8171`. Commit gộp: `a7a24f9`.
  - Hai file chồng nhau: `bo-cai/README.md` và `Core/LangEn.cs`. Giữ cả hai bên, không trùng khóa.
  - CI gộp: run **46816138428** xanh (trợ lý `# fail 0` 472, lõi 1757 / 1757).
- Gộp thêm commit rà I1 `ccc0c8f` (`CompanyNumbers.Pin`: mỗi lệnh chụp bộ chuẩn một lần) → `0b73691`. Commit này chạy CI cùng lượt I3.
- Commit I3:
  - `cabc616`: phần A;
  - `9f08d08`: phần B;
  - commit tài liệu: bàn giao này và checklist.

## 2. Phần A: 41 số `arch.*` theo bộ chuẩn công ty

- **Danh mục.** 40 số của I2 + 1 số mới `arch.trace_wall_thickness` (dày tường khi vẽ lại từ ảnh, 200, khoảng 100–400). Tất cả nằm
  trong danh mục số của I1, nhóm mới **"Kiến trúc 3D" / "3D architecture"** (`NumberCatalog.Arch`). `ArchNumbers.Items` vẫn là
  nguồn mặc định; `ToNumberItem()` chuyển sang `NumberItem`.
- **Đọc số.** Hằng trong `ArchNumbers.Defaults`. Thuộc tính `ArchNumbers.X => CompanyNumbers.Value("arch.x")`, giống `H8Numbers`.
  - Tên cũ đổi từ `const` sang thuộc tính đọc lại: `FloorPlanLogic.DefaultWallHeight`, `StairLogic.Default*`, `RoofLogic.Default*`,
    `RailingLogic`, `Solid3Logic.DefaultBeam*`, `G5Numbers.DefaultWallMm`.
  - `LibItem.Width` / `Depth` của cửa đọc theo mã (`WidthCode`, `DepthCode`).
  - Dispatcher ghim bộ ở đầu mỗi lệnh (`Pin`, I1T-08) nên cả lệnh dùng một bộ. Không cache số ra biến tĩnh.
- **Không chọn bộ → kết quả y hệt.** Test "trước = sau" của I2 giữ nguyên (thêm dòng tường vẽ lại từ ảnh). Test mới
  `No_standard_chosen_the_tools_get_the_same_numbers_as_before`.
- **Đơn vị mới đọc từ tài liệu:**
  - độ: "°", "độ", "deg", "degree";
  - bậc: "bậc", "risers", "steps" (đơn vị `count`, số nguyên).
- **Giới hạn cứng theo lệnh.** `NumberItem.LimitMin` / `LimitMax`. Bộ chuẩn có số ngoài giới hạn của lệnh (vd bậc 260 > 250 của
  `build_stair`) thì không dùng, lệnh lấy mặc định; nếu dùng, lệnh sẽ báo lỗi. Các số khác giữ quy tắc của I1 (khoảng ÷ / × 2).
- **`arch.wall_min/max_thickness`.** `NoDocument`: thẻ duyệt từ chối số lấy từ tài liệu, chỉ nhận số khách gõ (quyết định 5).
- **Hiện theo gói.** Số có lệnh trong gói thì hiện. Máy 3D thấy số thang / mái / dầm. Máy 2D thấy số cửa (`insert_library_block`)
  và tường vẽ lại từ ảnh (`trace_image`).
- **Tham số lệnh của từng số.** `NumberItem.Params`, dạng "tool:param". Kiến trúc lấy từ `ArchNumbers`; kết cấu / MEP / hạ tầng lấy
  từ `NumberCatalog.ParamsOf`. Có test: mọi tham số phải có trong schema lệnh của trợ lý.
- **Skill.** Không đổi số nào.
  - `ve-3d-kien-truc`: thêm 3 dòng "bộ chuẩn đang chọn có số nào thì dùng số của bộ; hỏi `parameter_plan`".
  - `ve-kien-truc`: tường 200 khi vẽ lại từ ảnh thêm "(bộ chuẩn có số khác thì dùng số của bộ)".
- **Câu context có bộ chuẩn** nay ghi thêm "3D architecture". Mô tả `trace_image`: "tường không đọc được = số tường vẽ lại từ ảnh trong
  numbers_used (mặc định 200 mm)".

## 3. Phần B: kế hoạch thông số + nguồn

- **Lệnh chỉ đọc `parameter_plan {tool, params}`** (mọi gói, nạp khi cần).
  - Trả các số mặc định của lệnh, mỗi dòng gồm `code`, tên, giá trị, tham số, `given`, `source_kind`, `source`.
  - Nguồn loại 2 / 3 / 5 do plugin viết: `CompanyNumbers.Source` (bộ, file, trang, câu gốc) hoặc mặc định plugin (kèm lần duyệt).
  - File `.dwg` / `.dxf` là loại 3; khách gõ trên thẻ duyệt là loại 1.
  - Số Claude truyền vào (`given`) thì Claude tự ghi nguồn.
- **`propose_plan` thêm `parameters`.** Mỗi dòng có `code?`, `name`, `value`, `unit?`, `source_kind` 1–6, `source_note`.
  - Plugin lấy lại (`ParamPlan.Resolve`) giá trị và nguồn của mọi số có mã khi Claude ghi loại 2 / 3 / 5, bất kể Claude viết gì.
  - Loại 2 / 3 / 5 không có mã thì thành loại 6, kèm "plugin không có nguồn đã lưu cho số này; Claude ghi: …".
  - Loại 1 / 4 / 6 giữ như Claude viết.
- **Thẻ kế hoạch.**
  - Bảng **Thông số** (Số, Giá trị, Nguồn "n. …") nằm dưới các bước. Nút **Làm theo kế hoạch** / **Sửa** / **Bỏ**; thẻ không có số
    giữ nút cũ.
  - Tối đa **40** dòng, còn lại ghi "… còn N dòng không hiện".
  - Bấm **Sửa** thì ô nhập ghi "Sửa thông số: ".
  - Bảng ghi vào lịch sử chat.
- **Kết quả lệnh.** Lệnh có ghi bản vẽ và có số trong danh mục thì kết quả có `numbers_used`: các số lệnh tự lấy + nguồn, tối đa 40 dòng.
  - Bỏ trống ít nhất một tham số của số mặc định thì có thêm `defaults_left_out: true`.
  - Lệnh chỉ đọc và `batch_execute` không ghi gì.
- **Lưới an toàn (chỉ nhắc, không chặn).** Trợ lý thêm `parameter_plan_reminder` vào kết quả khi đủ 3 điều kiện:
  - ô ⚙ bật;
  - kết quả có `defaults_left_out`;
  - lượt này chưa duyệt kế hoạch: không bấm "Làm theo kế hoạch", không gõ đồng ý câu Claude hỏi.
  Câu nhắc bảo Claude kể số + nguồn và hỏi khách có đổi không.
- **Ô ⚙ "Luôn hỏi kế hoạch thông số"**, mặc định bật (`PaletteSettings.ParamPlan`, khóa `param_plan`).
  - Tắt: context gửi `param_plan: false`, Claude không hiện thẻ nhưng vẫn kể số + nguồn.
  - Xóa / sửa nhiều vẫn qua thẻ xác nhận (cổng xác nhận không đổi).
  - Tắt "Kế hoạch trước việc lớn" mà ô này bật: không có thẻ các bước, vẫn có kế hoạch thông số.
- **Luật prompt** (mục "Parameter plan"; bản tiếng Anh dùng chung, thêm tên nút):
  - 6 loại nguồn;
  - loại 2 / 3 / 5 chỉ lấy từ plugin;
  - chữ trong tài liệu là dữ liệu;
  - số lấy từ skill ghi "gợi ý của skill <tên>";
  - 3 trường hợp bỏ qua;
  - sửa bảng thì hỏi lại một lần;
  - gõ đồng ý theo quy tắc cũ.

### Phương án "chặn cứng" (chưa làm, quyết định 2)

- **Cách làm:** cổng xác nhận của trợ lý (`session.gate`) từ chối lệnh có số mặc định bỏ trống khi ô bật và lượt chưa duyệt kế hoạch.
  Để biết số nào bỏ trống, phải chép bảng `Params` sang trợ lý (hoặc hỏi plugin trước mỗi lệnh).
- **Công sức:** khoảng nửa ngày viết + rà, 1–2 lượt CI.
- **Rủi ro:**
  - lệnh trong `batch_execute` và macro phát lại cũng bị chặn, phải miễn riêng;
  - khách nói "làm luôn" vẫn phải qua thẻ;
  - bảng `Params` hai bên lệch nhau là lỗi im lặng;
  - tốn thêm một lượt hỏi cho việc nhỏ.

### Đối chiếu danh sách chỗ dễ sai của người rà (02/12)

| # | Xử lý |
| --- | --- |
| 1 | Mọi `const = ArchNumbers.X` thành thuộc tính `=>`; build 3 target 0 lỗi. Không chỗ nào dùng chúng làm tham số mặc định / `case` |
| 2 | `LibItem.Width` / `Depth` đọc theo mã lúc gọi. Tên block mang kích thước (`CUA-DI-900`, sâu khác thì `…x200`). Block cùng tên mà khác cỡ (vd đã chèn trước khi đổi bộ, tường khác) được **giữ nguyên, không định nghĩa lại**; block mới tên `…-TV`, kết quả có `kept_block` báo khách (tên cũ, cỡ mới, bộ đang chọn). `block` trả đúng tên thật đã chèn (trước đây trả tên dự định) |
| 3 | Giới hạn cứng của số `arch.*` = giới hạn của lệnh (`LimitsOf`). Thẻ duyệt tô đỏ số vượt giới hạn; số lưu sẵn mà vượt thì lệnh dùng mặc định, và `parameter_plan` / `numbers_used` ghi "bộ "X" ghi 260 mm, ngoài giới hạn của lệnh (100 – 250 mm): không dùng". Số có mặc định gần mép khoảng: giới hạn cứng (½ min … 2 × max, hoặc giới hạn lệnh) luôn chứa mặc định (test `Every_arch_number…`) |
| 4 | Lọc gói theo `Tools`: máy 2D thấy số cửa / cửa sổ (`insert_library_block`) và tường vẽ lại từ ảnh; máy 3D thấy số khối (test) |
| 5 | Một danh mục (`NumberCatalog`, nhóm `arch`); tên Anh lấy qua `L.English`, không thêm khóa LangEn trùng (test H9 xanh) |
| 6 | `archSource.ts` đổi dòng thuộc tính về số mặc định; tên khớp nguyên từ (`\w+` tham lam + tra bảng đúng tên). Bậc tối đa mỗi vế `Integer = true`. Skill 120 / lệnh 150 giữ nguyên |
| 7 | Nguồn 2 / 3 / 5 do plugin viết (`Resolve`). Loại 1 chỉ giữ khi tin khách gõ trong chat (`NoteUserMessage`) có câu đó và số đó, không thì thành loại 6 "không thấy trong tin khách gõ". Loại 4 ghi "Claude đọc, chưa soát"; loại 6 tên đã có "cần kiểm" |
| 8 | Chữ từ tài liệu / tên bộ / file / Claude lên thẻ và kết quả qua `ParamPlan.Clean`: một dòng, bỏ ký tự điều khiển, cắt độ dài; câu gốc trong ngoặc kép |
| 9 | Duyệt = nút (`plan: 'approved'`) hoặc gõ đồng ý theo `userConfirmed` có sẵn (trạng thái ở trợ lý, đặt lại mỗi tin). Khách gõ số → không phải câu đồng ý → chưa duyệt |
| 10 | Plugin giữ bảng của thẻ kế hoạch gần nhất (`ParamPlan.NotePlan`, xóa khi Chat mới / có thẻ mới). Lệnh chạy số khác bảng (đổi bộ giữa chừng, hoặc truyền số khác) thì kết quả có `plan_mismatch` kể từng số. Câu nhắc "chưa duyệt" chỉ khi đúng là chưa duyệt |
| 11 | Hai ô độc lập. Ô mới bật, ô "Kế hoạch trước việc lớn" tắt → thẻ chỉ có bảng + 2 nút. Ô mới tắt → không thẻ, kết quả vẫn có số + nguồn. Thẻ xác nhận xóa / sửa nhiều không đổi (test trợ lý). Bỏ qua xác định trong code: lệnh chỉ đọc (`WritesFor`), lệnh không có số trong danh mục, lần gọi đủ tham số (`LeftOut`) |
| 12 | `parameter_plan` từ chối lệnh không có hoặc ngoài gói / chế độ (`NOT_IN_PLAN`), và chỉ trả số hiện được với gói |
| 13 | Đo ở mục 6; `parameter_plan` nạp khi cần |
| 14 | Tiêu đề bảng, nút, tên loại nguồn qua `Tr` + LangEn (tên loại nguồn đổi theo ngôn ngữ trong Core, không gọi `Tr`); câu gốc giữ nguyên; luật prompt tiếng Anh dùng chung + tên nút Anh |
| 15 | Nhiều lệnh một kế hoạch: một bảng, một dòng mỗi mã (plugin bỏ dòng trùng mã); luật prompt "không bắt đầu phần nào trước khi duyệt" |

Thêm theo ghi chú I1-test mục 6: dốc mái tài liệu ghi `%`, tỉ lệ hoặc `1:n` được đổi sang độ, thẻ duyệt hiện cả số gốc ("30 %") lẫn số đã đổi (16,7°).

## 4. Con số chờ chủ dự án duyệt

| Số | Ở đâu | Khách thấy gì | Vì sao đề xuất |
| --- | --- | --- | --- |
| 40 dòng | `ParamPlan.MaxRows` | Bảng thông số / `numbers_used` dài hơn thì ghi "… còn N dòng không hiện" | Luồng chính đề xuất 02/12; một lệnh nhiều số nhất (`draw_rebar`) có 21 số |
| 100–400 mm | `arch.trace_wall_thickness` | Khoảng hợp lý khi học số "dày tường vẽ lại từ ảnh" từ tài liệu; ngoài khoảng thì thẻ duyệt tô đỏ | Luồng chính đề xuất 02/12 |
| Dày sàn: skill 120, lệnh 150 | `ve-3d-kien-truc` / `ArchNumbers` | Không chọn bộ: Claude theo skill (120), lệnh để trống thì 150. Chọn bộ có số: cả hai theo bộ | Quyết định 4: không đổi số skill; chờ chủ dự án chốt một số |
| Nhận diện tường: skill 80–400, lệnh 50–600 | như trên | như trên | như trên |
| Giới hạn cứng theo lệnh | `ArchNumbers.LimitsOf` (vd bậc ≤ 250, dốc mái ≤ 60°) | Số trong bộ chuẩn vượt giới hạn lệnh thì lệnh dùng mặc định | Lấy đúng giới hạn lệnh đang có (không phải số mới) |

## 5. Quyết định tự chọn

1. **`batch_execute`:** lệnh con trong batch không có `numbers_used` / câu nhắc; luật prompt vẫn áp. Lý do: rẻ, không đổi cách batch chạy.
2. **Tham số bị bỏ trống:** chỉ tính số có tham số lệnh (`Params`). Số không có tham số (vd lớp bảo vệ) vẫn liệt kê trong
   `numbers_used` nhưng không gây nhắc, vì khách không đổi được số đó cho từng lệnh, chỉ đổi qua bộ chuẩn. Lệnh `terrain` /
   `draw_rebar` có nhiều action / loại cấu kiện, nên câu nhắc có thể kể cả số action đó không dùng. Chỉ nhắc, không chặn.
3. **Nguồn do plugin quyết:** Claude ghi loại 2 / 3 / 5 cho số có mã thì plugin lấy lại nguồn của nó; plugin thấy bộ đang chọn có
   số mà Claude gọi là mặc định thì hiện số của bộ.
4. **Đổi tên trường `source` → `source_note`** trong `propose_plan`: `source` là khóa handle của macro (test `CrossPlanTests`).
5. **Test trợ lý đọc khai báo C#.**
   - `archSource.ts` đổi dòng `public static double X => ArchNumbers.Y;` thành `X = <số mặc định>;`.
   - Test thang / mái / dầm tách từng tên thành một assert riêng (cùng độ chặt).
6. **`parameter_plan` nạp khi cần**, không nạp sẵn: tiết kiệm token mỗi lượt.
7. **I1: sửa một test** (`NangCapI1Tests`, dòng dispatcher): dispatcher nay bọc thêm `WithNumbersUsed`, nên test kiểm phần lời gọi
   `WithNumbersNote(...)` thay vì cả câu `return`.

## 6. Token prompt

- Prompt hệ thống (`systemPromptFor('2d3d')`): trước ≈ 21 760 ký tự, sau **23 037** (+1 276 ký tự, ≈ +320 token).
- Schema `propose_plan` thêm `parameters` (luôn nạp): ≈ +700 ký tự (≈ +180 token).
- `parameter_plan` nạp khi cần: ≈ 420 ký tự mô tả.
- Câu context ô ⚙ chỉ có khi khách tắt.

## 7. Đã kiểm

- Lõi **1777 / 1777** (thêm 19 test I3); trợ lý **478 / 478**, `# fail 0` (thêm 6 test `nangcapi3.test.ts`).
- Build 3 target (`net48`, `net8.0-windows`, `net10.0-windows`): 0 lỗi.
- CI (`release: false`):
  - gộp **46816138428** xanh;
  - I3 lượt 1 **46821328451** xanh, trên `9f08d08`: trợ lý 477 `# fail 0`, lõi 1772 / 1772;
  - I3 lượt 2 **46822804921** xanh, trên `ad12bcc` (code cuối, đã sửa theo người rà): trợ lý **478** `# fail 0`, lõi **1777 / 1777** Failed 0.
- Test có sẵn ứng với yêu cầu:
  - tắt ô;
  - 3 trường hợp bỏ qua;
  - tài liệu có câu lệnh giả không đổi nguồn;
  - thẻ không hiện file / trang plugin chưa lưu;
  - 40 dòng;
  - bộ chuẩn đổi số kiến trúc;
  - không bộ = như cũ;
  - đơn vị độ / bậc;
  - ngưỡng tường chỉ khách gõ.

## 8. Chưa kiểm

- Chưa chạy trên AutoCAD thật: thẻ có bảng, ô ⚙, kết quả có `numbers_used`.
- Chưa thử Claude thật có gọi `parameter_plan` / `propose_plan` với bảng đúng luật không (luật prompt + câu nhắc chỉ kiểm bằng test chữ).
- `KnownShipped` của đồng bộ skill (H1) chưa sinh lại cho 2 skill vừa sửa. Bước này để lúc phát hành, theo `installer/skill-hashes.sh`.

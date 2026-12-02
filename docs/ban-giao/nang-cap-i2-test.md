# Bàn giao: Test & sửa đợt I2: gom số kích thước 3D kiến trúc (02/12/2026)

Thread `session_01D56HmFAo4dZ7c8sbeNB9eh` (người rà). Nhánh `full/nang-cap-i2-test`, tách từ `full/nang-cap-i2` @ `6b49622`
(người viết: thread Test & sửa F1, bàn giao `docs/ban-giao/nang-cap-i2.md`).

**Kết luận:** I2 **không đổi kết quả lệnh nào**. Cả 40 số bằng đúng số cũ ở `f94e2e2`, ở mọi chỗ dùng. Đã sửa 2 lỗi (không lỗi
nào làm đổi kết quả lệnh), thêm 4 test. Lỗi đã sửa không đổi gì khách thấy hôm nay.

## 1. Lỗi đã sửa

| # | Mức | Lỗi | Sửa | Test |
| --- | --- | --- | --- | --- |
| I2T-01 | vừa | **Danh mục số đổi được lúc chạy.** `ArchNumbers.Item` có trường public ghi được (`Default`, `Min`, `Max`, `Name`…). `Items` là `List` nên ép kiểu về `IList` là thêm / xóa / thay mục được. Các lệnh đọc `const` nên chưa sai kết quả, nhưng I3 sẽ đọc `Items` (mặc định, khoảng): một chỗ code lỡ gán là đổi số cho cả phiên. | Trường `readonly`, gán một lần trong constructor `internal`. `Items` = `Array.AsReadOnly(...)`. | `Nothing_in_ArchNumbers_can_be_changed_while_the_plugin_runs` (mọi trường của `ArchNumbers` là `const` / `readonly`; `Item` không có setter, không có constructor public; ghi vào `Items` báo `NotSupportedException`) |
| I2T-02 | nhẹ | **Tên số chưa có tiếng Anh.** Nhóm, tên và đơn vị (khách sẽ thấy ở thẻ I3) chỉ có tiếng Việt, không qua `Tr`. | Thêm `ShownGroup` / `ShownName` / `ShownUnit` (= `L.Tr(...)`, đọc lúc hiển thị nên đổi ngôn ngữ giữa chừng vẫn đúng). Giữ `Group` / `Name` / `Unit` tiếng Việt làm khóa lưu trong bộ chuẩn. Thêm 47 dòng tiếng Anh vào `Core/LangEn.cs`. Thêm `Core/ArchNumbers.cs` vào danh sách file được gọi `Tr` của test H9 (chỉ tên hiển thị; không có chữ nào vẽ vào bản vẽ). | `The_shown_names_follow_the_palette_language_and_the_stored_ones_stay_vietnamese`; các test H9 cũ (thiếu bản dịch, khóa thừa, tiếng Anh trùng) vẫn xanh |

## 2. Đã soát theo 6 điểm được giao

1. **Từng số so với `f94e2e2`:** đối chiếu cả 40 số và cả hai chỗ đọc của `PlanOptions` với diff. Đúng hết, kể cả lời cảnh báo
   cầu thang (550 / 700, chữ "600–650"). Không có số nào bị gộp nhầm:
   - tay vịn thang 900 / lan can 1100 để riêng;
   - trụ thang 1500 / trụ lan can 1500 để riêng;
   - `TopLedge` 100 / `LandingOverlap` 100 (nội bộ, không gom) để riêng;
   - `BottomGap` 100 / `MaxBarGap` 100 (an toàn, không gom) để riêng;
   - dày tường block 220 / bề rộng dầm 220 để riêng.
2. **Số còn sót** (ở mục 3).
3. **4 test trợ lý bị đổi (mục 5b bàn giao I2):** thử đổi sai rồi trả lại, test vẫn bắt đủ:
   - đổi giá trị trong `ArchNumbers` (cao bậc 161, lan can 1101, dầm 401, bậu 901): đỏ đủ 4 test (lan can, dầm, thang, tầng);
   - nối nhầm tên (`DefaultRiser = ArchNumbers.StairTread`): test thang đỏ;
   - nối nhầm tên (`DefaultBeamHeight = ArchNumbers.BeamWidth`): test dầm đỏ.

   `withArchNumbers` chỉ thay tên bằng số đọc từ file `ArchNumbers.cs`. Phép so sánh vẫn là bảng của trợ lý với dòng khai báo
   C#, không tự so với chính nó. Tên không tìm thấy thì giữ nguyên chữ `ArchNumbers.X` nên test đỏ. Test không bị yếu đi.
4. **Mã / đơn vị / khoảng:**
   - mã `arch.*` không trùng (`H6` / `H7` / `H8Numbers` chưa có mã nào; tiền tố `arch.` giữ chỗ riêng);
   - đơn vị chỉ là `mm`, `°`, `bậc`, có test;
   - khoảng đều chứa mặc định, có test của người viết;
   - dạng khai báo dùng được cho I3: tra `Find(code)`, đọc `Default` / `Min` / `Max`, mã ổn định, mục không đổi được.
5. **`const` / `static`:** 40 số là `const`. Danh mục nay chỉ đọc (I2T-01).
6. **`Tr`:** xử lý ở I2T-02. `Description` (từ khóa tìm trong tài liệu tiếng Việt của khách) **không** dịch, không hiện cho khách.

Thêm test `The_3d_skill_quotes_the_same_defaults`: skill `ve-3d-kien-truc` nhắc số mặc định bằng chữ (lan can 1100, dầm 220 × 400,
thang 160 / 280 / 1000 / 120 / 100 / 900, mái 150 / 30° / 120 / 600, cửa 900). Đổi số trong `ArchNumbers` mà quên sửa skill thì
test đỏ.

## 3. Số còn sót (để lại cho I3, không gom ở đây)

| Chỗ | Số | Vì sao để lại |
| --- | --- | --- |
| `Core/Trace.cs` `DefaultWallMm` | 200 (dày tường khi vẽ lại từ ảnh, đợt G5) | Lệnh 2D (`trace_image`), không thuộc 3D kiến trúc. Khác với tường block 220. I3 xét có đưa vào bộ chuẩn không |
| `skills/ve-3d-kien-truc/SKILL.md` mục số tầng | sàn 120 (nhà ở) / 150, tường nhận diện `min_thickness` 80 / `max_thickness` 400, cửa chính 2400, WC bậu 1500 / cao 600 | Lời khuyên cho Claude truyền số rõ ràng, **khác** mặc định lệnh (150 / 50 / 600) là cố ý. Khi khách chọn bộ chuẩn ở I3, skill vẫn nói số cũ: I3 cần câu "theo bộ chuẩn đang chọn thì dùng số của bộ" trong prompt / skill. Skill là file khách sửa được (H1 giữ bản khách sửa) nên không viết số tự động vào skill |
| `skills/ve-kien-truc/SKILL.md` | cửa đi 900, tường 220 / 110 | Như trên (chuẩn vẽ 2D) |
| Mô tả lệnh trợ lý (`plan3d.ts`, `solids3.ts`) | ghép từ bảng số của trợ lý | Đã có test khớp `ArchNumbers`. Khi áp bộ chuẩn, mô tả lệnh vẫn nói số mặc định: I3 cần trả "số đã dùng + tên bộ" trong kết quả (điểm 3 danh sách bước 0 rà I1) |
| `LibraryBlocks` thiết bị vệ sinh, giường, bàn… | 400 × 700, 1700… | Người viết đã ghi (ký hiệu 2D). Giữ |

Không còn số kích thước 3D kiến trúc nào viết thẳng trong `*.cs` lệnh (đã grep `Core/`, `Drawing/`; `SelfTest.cs` chỉ có số của
bài thử).

## 4. Con số chờ chủ dự án duyệt

**Khoảng đề xuất của 40 số**: giữ nguyên bảng mục 2 của `docs/ban-giao/nang-cap-i2.md`, người rà không đổi số nào. Người rà góp ý
để chủ dự án xem khi duyệt (không sửa code):

- `arch.stair_rail_height` 900 – 1100 và `arch.railing_bottom_gap` 50 – 100: mặc định nằm **đúng mép** khoảng. Tài liệu khách ghi
  1000 / 120 thì Claude sẽ hỏi lại. Hợp lý nếu chủ dự án muốn chặt; nới thì 850 – 1100 và 50 – 150.
- `arch.wall_min_thickness` 30 – 100 và `arch.wall_max_thickness` 300 – 1000: đây là ngưỡng **nhận dạng** nét tường, không phải
  chiều dày tường; tài liệu khách hiếm khi ghi. Đề nghị I3 không tìm hai số này trong tài liệu (chỉ cho sửa tay).
- Mặc định 40 số: đã duyệt từ trước (13/11, 25/11, đợt A / D / F2), không đổi.

## 5. Quyết định tự chọn

- Danh mục chỉ đọc bằng `readonly` + `Array.AsReadOnly`, không đổi dạng khai báo `const` của 40 số. Rẻ, các lệnh không đổi.
- Tên hiển thị dịch lúc đọc (`ShownName`), không dịch lúc tạo danh mục: tạo danh mục chạy một lần khi nạp plugin, dịch lúc đó sẽ
  giữ mãi ngôn ngữ lúc nạp. Khóa lưu giữ tiếng Việt như bộ chuẩn H4.
- `ArchNumbers.cs` được thêm vào danh sách file được gọi `Tr` của test H9 (`Only_the_palette_files_translate…`), vì chỉ tên hiển
  thị đi qua `Tr`, không có chữ nào vẽ vào bản vẽ.
- Thêm bản dịch tay vào `LangEn.cs` (bảng sinh một lần rồi giữ tay, như ghi đầu file).

## 6. Đã kiểm

- Lõi **1732 / 1732** (1728 + 4 test mới). Trợ lý **467 / 467** (`# fail 0`). Build `net48` / `net8.0-windows` / `net10.0-windows`
  0 lỗi (xóa `obj` / `bin` giữa các lần).
- Thử đổi sai số để chắc 4 test trợ lý còn bắt lỗi (mục 2, điểm 3).
- CI: xem mục 7.

## 7. CI

- CI của người viết: run 46809235307 trên `6b49622`, **xanh**.
- CI nhánh rà, lượt 1: run 46810219258 trên `9b8a198`, **xanh**. Log có `# pass 467` / `# fail 0` và lõi `Failed: 0, Passed: 1732`.
  Commit này chỉ thêm dòng kết quả CI vào tài liệu, không chạy CI lại.

## 8. Chưa kiểm được

- AutoCAD thật: không cần cho phần sửa này (chỉ đọc / dịch danh mục; lệnh không đổi). UI test WPF chạy trên CI Windows.
- Thẻ hiển thị tên số (I3 làm) chưa có nên `ShownName` mới có test lõi, chưa có test giao diện.

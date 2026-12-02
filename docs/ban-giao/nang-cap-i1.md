# Bàn giao: Nâng cấp đợt I1 — bộ chuẩn công ty học số từ tài liệu (02/12/2026)

- **Thread:** `session_01D56HmFcYrzsme7GoBm8tNC` (thread đợt F2).
- **Nhánh:** `full/nang-cap-i1`, tách từ `full/nang-cap-h-tong-the-2` @ `f94e2e2`. Chạy song song I2 (`full/nang-cap-i2`, gom số 3D
  kiến trúc); I1 không đụng số 3D kiến trúc.
- **Đề xuất / chốt:** `docs/de-xuat-hoc-so-tu-tai-lieu.md`, `docs/ke-hoach-nang-cap-lenh.md` mục "Đợt I" (chủ dự án chốt 02/12).
- **Thử tay:** `docs/checklist-dot-i1.md`.

## 1. Đã làm

| Phần | Ở đâu | Ghi chú |
| --- | --- | --- |
| Danh mục mục số (56 mục: kết cấu 27, ống MEP 16, hạ tầng 13) | `Core/CompanyNumbers.cs` (`NumberCatalog`) | Mỗi mục: mã, tên Việt / Anh, nhóm, đơn vị, khoảng hợp lý, số mặc định, lệnh dùng nó (để lọc theo gói), mô tả để Claude tìm, ghi chú tiêu chuẩn. `Register` mở rộng được (I3 thêm nhóm 3D kiến trúc) |
| Lệnh H6 / H7 / H8 đọc số từ bộ đang chọn | `H6Numbers`, `H7Numbers`, `H8Numbers` | Các số khách quản được đổi từ hằng sang thuộc tính đọc `CompanyNumbers.Value(mã)`; **số mặc định giữ nguyên** (test so từng số). Số không cho khách đổi (giới hạn kỹ thuật, layer, màu, đường kính thép tiêu chuẩn…) vẫn là hằng |
| Đọc tài liệu | `Core/DocumentText.cs` | Word `.docx` (trang theo ngắt trang Word đã lưu; bảng thành "a \| b"), Excel `.xlsx` (mọi sheet, "[ô hàng] a \| b"), `.txt` / `.csv`, PDF có chữ (bộ đọc nhỏ: luồng nén Flate, object stream, phông ToUnicode 1–2 byte). Trang PDF không có chữ = scan: plugin dựng ảnh trang (bộ đọc PDF của Windows, như H1) gửi Claude đọc, ghi "đọc từ ảnh" |
| Thẻ duyệt | `UI/ChatControl.Numbers.cs`, `ChatController.cs` | Mỗi dòng: tích, số đang dùng + nguồn, ô số mới (sửa được), ô chọn khi tài liệu có hai số, chữ đỏ khi ngoài khoảng / hai số / đọc từ ảnh, câu gốc + file + trang, "Tài liệu ghi 3 cm → 30 mm". Nút **Lưu** / **Bỏ**, ô "Dùng bộ này ngay sau khi lưu". **Plugin lưu khi bấm Lưu; Claude không có lệnh nào tự lưu số** |
| Quản lý bộ | lệnh `company_numbers` (`Drawing/CompanyNumbersTools.cs`), ⚙ ▸ **Bộ chuẩn công ty** | `catalog`, `read_document`, `propose` (→ thẻ), `show`, `use` (chọn bộ / `default` = quay về mặc định), `export` (file `.json`, ghi đè có thẻ), `import` (→ thẻ). Bộ đang chọn ghi ở `chuan-cong-ty\active.json`, nạp lại khi mở AutoCAD |
| Gộp với chuẩn công ty H4 | `Core/CompanyStandard.cs` | Một bộ chuẩn = layer / kiểu chữ / khung tên (H4) + `numbers`. Cùng kho, cùng giới hạn 20 bộ. Học lại từ bản vẽ mẫu giữ các số; bộ chỉ có số được học thêm phần bản vẽ không cần thẻ thay thế. `check_drawing` / `setup_standards` / `create_sheet` / `batch_files` với bộ chỉ có số: từ chối rõ ràng (`RequireDrawing`) |
| Lọc theo gói | `NumberCatalog.ForPlan` | Gói 2D: thép + hạ tầng; gói 3D: ống MEP + móng (lớp bảo vệ móng có ở cả hai); Full: tất cả. Số của gói khác trong file nhập vẫn giữ trong bộ (máy khác trong công ty dùng), không hiện |
| Ghi nguồn trên kết quả | `ToolDispatcher` → `WithNumbersNote` | Kết quả `terrain`, `draw_mep`, `mep_report`, `draw_rebar`, `rebar_schedule`, `build_footing` có `company_numbers: "Numbers from the company standard …"` khi bộ đang chọn đặt số của nhóm đó; Claude nói lại cho khách |
| Trợ lý | `agent/src/tools/companyNumbers.ts`, `systemPrompt.ts` | Lệnh hoãn nạp, mọi gói, có trong `F5_CARD_TOOLS` (thẻ ghi đè file xuất), chậm 2 phút (`SLOW_TOOLS`); một dòng dặn trong phần chung |
| Chữ giao diện | `LangEn.cs` | Mọi chữ thẻ / ⚙ qua `Tr` có tiếng Anh; chữ vẽ vào bản vẽ không đổi |
| SelfTest | `SelfTest.cs` | "Nâng cấp đợt I1": số mặc định khi chưa chọn bộ, bộ dùng tạm đổi số + nguồn, trả lại mặc định |

## 2. Chống đọc nhầm (mục 3 đề xuất)

- **Câu gốc bắt buộc**; với tài liệu có chữ, plugin **tự tìm câu đó trong chữ của file** (bỏ dấu, chữ hoa / thường, dấu câu, "1,5" =
  "1.5"); không thấy thì loại, báo Claude chép đúng câu. Số phải có trong câu gốc ("30" không khớp "300").
- **Khoảng hợp lý** từng mục (bảng §5): ngoài khoảng thì tô đỏ, không tự tích; khách vẫn tích được nếu chắc.
- **Đơn vị:** plugin đổi (cm / m / km / ‰ / tỉ số / "1/n" / "1:n"); mục tính theo d không nhận số mm (không đổi được nếu không biết
  cỡ thép). Thẻ hiện cả số gốc và số đã đổi.
- **Hai số cho một mục:** một dòng có ô chọn, không tự tích. Cùng một số nhắc lại: một lựa chọn.
- **Đọc từ ảnh:** không tự tích, ghi "Đọc từ ảnh, kiểm kỹ".

## 3. Giao diện cho I3 (kế hoạch thông số + nguồn)

```csharp
NumberSource src = CompanyNumbers.Source("s.cover_beam");
// src.Value, src.Unit
// src.Kind = "plugin_default" | "company_standard"
// company_standard: src.Standard (tên bộ), src.File, src.Page, src.Quote, src.FromImage, src.EditedByUser (khách sửa / gõ)
// plugin_default: src.Note (tiêu chuẩn / lần duyệt, vd "TCVN 5574 (chủ dự án duyệt 26/11/2026)")
double v = CompanyNumbers.Value("s.cover_beam");           // số đang dùng
string note = CompanyNumbers.UsedNote(NumberCatalog.Structure); // câu "theo bộ chuẩn …" cho một nhóm, null khi không có
NumberCatalog.Register(new NumberItem { Group = "arch", Code = "a.wall_thickness", … }); // thêm nhóm 3D kiến trúc
NumberCatalog.GroupNames["arch"] = ("Kiến trúc 3D", "3D architecture");
```

- Thêm nhóm ở I3: đăng ký mục trong `NumberCatalog` (khoảng hợp lý quanh số mặc định, `Tools` để lọc gói), đổi số trong
  `ArchNumbers` thành thuộc tính đọc `CompanyNumbers.Value(mã)`; thẻ, lưu, xuất / nhập, ⚙ và ghi nguồn tự có.
- `CompanyNumbers.Use(standard)` (IDisposable) dùng một bộ trong một khối mã / test.

## 4. Quyết định tự chọn

| Tình huống | Đã chọn | Muốn đổi thì |
| --- | --- | --- |
| Tên lệnh | lệnh mới `company_numbers` (mọi gói), không gộp vào `company_standard` (gói 2D, vì phần học bản vẽ là layer / kiểu chữ 2D). Cùng kho, cùng bộ | gộp hai lệnh và chặn theo tham số |
| Đọc PDF | bộ đọc chữ PDF nhỏ viết trong plugin (không thêm thư viện, chạy cả net48 / net8 / net10); trang không có chữ: dựng ảnh trang bằng bộ đọc PDF của Windows (H1) và Claude đọc ảnh | thêm thư viện PDF (vd PdfPig) nếu gặp PDF đọc sai |
| PDF scan | gửi tối đa 5 trang đầu không có chữ dạng ảnh; còn lại Claude hỏi khách trang nào có số | tăng số trang (tốn token: ~1,5k / ảnh) |
| Thẻ duyệt | thẻ riêng trong khung chat; plugin lưu khi bấm Lưu, gửi Claude một dòng "[Bảng duyệt số: người dùng bấm Lưu …]" để Claude báo lại | |
| Số đọc từ ảnh | không tự tích | tự tích khi trong khoảng |
| Nhập file | không lưu thẳng: các số trong file hiện lên thẻ duyệt (đã tích sẵn khi trong khoảng), bấm Lưu mới dùng | lưu thẳng khi khách nói "nhập" |
| Sửa một số qua chat ("đổi lớp bảo vệ cột thành 35") | cũng qua thẻ một dòng, nguồn "Cậu gõ" | sửa thẳng không thẻ |
| Mặc định của ô "Dùng bộ này ngay sau khi lưu" | bật | tắt |
| Bộ đang chọn bị xóa / hỏng | dùng số mặc định plugin, không báo lỗi lệnh | |
| Số ngoài khoảng mà khách đã tích và lưu | lệnh dùng đúng số đó (khách duyệt); chỉ bỏ số âm / không phải số | chặn cứng ngoài khoảng |
| Trang Word | đếm theo ngắt trang Word đã lưu (`lastRenderedPageBreak`, ngắt trang tay) | |
| Danh mục ống MEP | độ dốc nhỏ nhất theo 5 nhóm cỡ ống (D50, D100, D125, D150, D200) như `H7Numbers` | |
| Lớp bảo vệ móng | hiện ở cả gói 2D (thép móng) và 3D (móng) | |

## 5. Con số chờ chủ dự án duyệt

Không có số theo tiêu chuẩn mới: số mặc định giữ nguyên (đã duyệt 26/11, 27/11). Chờ duyệt là **khoảng hợp lý** của từng mục
(chỉ để tô đỏ / không tự tích; khách vẫn chọn được số ngoài khoảng) và các số thường dưới đây.

**Số thường (`I1Numbers`):**

| Số | Dùng ở đâu | Khách thấy gì | Vì sao đề xuất |
| --- | --- | --- | --- |
| 60 000 ký tự | `MaxDocumentChars`: chữ gửi Claude mỗi lần đọc | Tài liệu dài hơn: Claude đọc tiếp từ trang sau (`from_page`) | Khoảng 15–20 nghìn token, đủ 20–40 trang quy định |
| 60 trang | `MaxPages`: số trang / sheet mỗi lần đọc | Như trên | |
| 30 MB | `MaxDocumentMb`: file lớn nhất | File lớn hơn: Claude nhờ gửi phần có số | |
| 10 ký tự | `ScanPageChars`: trang PDF ít chữ hơn là trang scan | Trang đó đọc từ ảnh | Trang quy định thật có hàng trăm ký tự; trang scan thường không có hoặc chỉ số trang |
| 5 trang | `MaxScanPages`: trang scan gửi Claude dạng ảnh mỗi lần | Nhiều hơn: Claude hỏi trang nào có số | Mỗi ảnh ~1,5k token |
| 200 dòng | `MaxProposals`: số đề xuất mỗi thẻ | | Danh mục có 56 mục |
| 20 bộ | `H4Numbers.MaxStandards` (dùng chung với H4, không đổi) | | |

Số kỹ thuật bên trong (không phải duyệt): thẻ nhớ 24 giờ (`DraftKeepHours`), ảnh trang scan rộng 1 600 px.

**Khoảng hợp lý từng mục:**

| Nhóm | Mã | Mục | Mặc định (giữ nguyên) | Khoảng hợp lý đề xuất |
| --- | --- | --- | --- | --- |
| Kết cấu | `s.cover_slab` | Lớp bê tông bảo vệ sàn | 20 mm | 10 mm – 50 mm |
| Kết cấu | `s.cover_beam` | Lớp bê tông bảo vệ dầm | 25 mm | 15 mm – 60 mm |
| Kết cấu | `s.cover_column` | Lớp bê tông bảo vệ cột | 25 mm | 15 mm – 60 mm |
| Kết cấu | `s.cover_footing_lean` | Lớp bảo vệ móng có bê tông lót | 40 mm | 25 mm – 100 mm |
| Kết cấu | `s.cover_footing_nolean` | Lớp bảo vệ móng không có bê tông lót | 70 mm | 40 mm – 150 mm |
| Kết cấu | `s.anchor` | Chiều dài neo thép | 30d | 15d – 80d |
| Kết cấu | `s.lap_beam_slab` | Nối chồng thép dầm, sàn | 40d | 20d – 80d |
| Kết cấu | `s.lap_column` | Nối chồng thép cột | 35d | 20d – 80d |
| Kết cấu | `s.ribbed_bend` | Đoạn bẻ L thép gân | 10d | 4d – 20d |
| Kết cấu | `s.plain_hook` | Móc 180° thép trơn (cộng vào chiều dài) | 6,25d | 3d – 15d |
| Kết cấu | `s.stirrup_hook` | Móc đai 135° (đoạn thẳng) | 6d | 4d – 15d |
| Kết cấu | `s.stirrup_hook_min` | Móc đai 135°, ngắn nhất | 75 mm | 40 mm – 150 mm |
| Kết cấu | `s.stock_length` | Chiều dài cây thép | 11700 mm | 6000 mm – 12000 mm |
| Kết cấu | `s.first_stirrup` | Đai đầu tiên cách mép gối | 50 mm | 20 mm – 150 mm |
| Kết cấu | `s.stirrup_end_spacing` | Bước đai đoạn đầu dầm | 150 mm | 50 mm – 300 mm |
| Kết cấu | `s.stirrup_mid_spacing` | Bước đai đoạn giữa dầm | 200 mm | 100 mm – 400 mm |
| Kết cấu | `s.tie_spacing` | Bước đai cột | 200 mm | 50 mm – 400 mm |
| Kết cấu | `s.slab_bar_spacing` | Bước thép sàn mẫu | 200 mm | 70 mm – 400 mm |
| Kết cấu | `s.clear_bottom` | Khe hở thép dưới dầm | 25 mm | 10 mm – 60 mm |
| Kết cấu | `s.clear_top` | Khe hở thép trên dầm | 30 mm | 10 mm – 60 mm |
| Kết cấu | `s.clear_column` | Khe hở thép dọc cột | 50 mm | 20 mm – 100 mm |
| Kết cấu | `s.pad_size` | Móng đơn mẫu: cạnh | 1200 mm | 500 mm – 5000 mm |
| Kết cấu | `s.pad_height` | Móng đơn mẫu: chiều cao | 350 mm | 200 mm – 1500 mm |
| Kết cấu | `s.strip_width` | Móng băng mẫu: bề rộng | 1000 mm | 400 mm – 4000 mm |
| Kết cấu | `s.strip_height` | Móng băng mẫu: chiều cao bản | 300 mm | 200 mm – 1500 mm |
| Kết cấu | `s.lean_thickness` | Bê tông lót móng: dày | 100 mm | 50 mm – 200 mm |
| Kết cấu | `s.lean_margin` | Bê tông lót móng: rộng hơn móng mỗi bên | 100 mm | 0 mm – 300 mm |
| Ống MEP | `m.drain_slope` | Độ dốc ống thoát mặc định | 2 % | 0,3 % – 10 % |
| Ống MEP | `m.min_slope_50` | Độ dốc nhỏ nhất ống thoát D50–D90 | 2,5 % | 0,3 % – 10 % |
| Ống MEP | `m.min_slope_100` | Độ dốc nhỏ nhất ống thoát D100–D110 | 1,2 % | 0,3 % – 10 % |
| Ống MEP | `m.min_slope_125` | Độ dốc nhỏ nhất ống thoát D125 | 1 % | 0,3 % – 10 % |
| Ống MEP | `m.min_slope_150` | Độ dốc nhỏ nhất ống thoát D150 | 0,7 % | 0,3 % – 10 % |
| Ống MEP | `m.min_slope_200` | Độ dốc nhỏ nhất ống thoát D200 trở lên | 0,5 % | 0,3 % – 10 % |
| Ống MEP | `m.size_supply_branch` | Ống cấp nhánh mặc định | 25 mm | 15 mm – 63 mm |
| Ống MEP | `m.size_supply_main` | Ống cấp chính mặc định | 32 mm | 20 mm – 110 mm |
| Ống MEP | `m.size_drain_floor` | Ống thoát sàn mặc định | 60 mm | 40 mm – 125 mm |
| Ống MEP | `m.size_drain_wc` | Ống thoát xí / ống đứng mặc định | 110 mm | 75 mm – 160 mm |
| Ống MEP | `m.size_vent` | Ống thông hơi mặc định | 60 mm | 40 mm – 125 mm |
| Ống MEP | `m.top_below_beam` | Đỉnh ống cách đáy dầm | 100 mm | 0 mm – 1000 mm |
| Ống MEP | `m.top_below_slab` | Đỉnh ống cách đáy sàn (không có dầm) | 300 mm | 0 mm – 1500 mm |
| Ống MEP | `m.pipe_bend` | Bán kính co ống tròn | 1,5 × | 1 × – 5 × |
| Ống MEP | `m.duct_bend` | Bán kính co ống gió | 1 × | 0,5 × – 3 × |
| Ống MEP | `m.clearance` | Khoảng hở tối thiểu khi soát va chạm | 50 mm | 0 mm – 500 mm |
| Hạ tầng | `t.profile_scale_h` | Tỉ lệ ngang trắc dọc | 1:1000 | 1:100 – 1:10000 |
| Hạ tầng | `t.profile_scale_v` | Tỉ lệ đứng trắc dọc | 1:100 | 1:10 – 1:2000 |
| Hạ tầng | `t.cross_scale` | Tỉ lệ trắc ngang | 1:200 | 1:50 – 1:1000 |
| Hạ tầng | `t.plan_scale` | Tỉ lệ in mặt bằng tuyến | 1:500 | 1:100 – 1:5000 |
| Hạ tầng | `t.datum_margin` | Mức so sánh thấp hơn cao độ nhỏ nhất | 2 m | 0,5 m – 10 m |
| Hạ tầng | `t.stake_detail` | Khoảng cọc chi tiết | 20 m | 5 m – 100 m |
| Hạ tầng | `t.plan_tick` | Vạch lý trình mặt bằng | 50 m | 10 m – 200 m |
| Hạ tầng | `t.cross_half_width` | Bề rộng trắc ngang mỗi bên | 15 m | 2 m – 100 m |
| Hạ tầng | `t.contour_500` | Khoảng cao đều 1:500 | 0,5 m | 0,1 m – 5 m |
| Hạ tầng | `t.contour_1000` | Khoảng cao đều 1:1000 | 1 m | 0,2 m – 10 m |
| Hạ tầng | `t.contour_2000` | Khoảng cao đều 1:2000 | 1 m | 0,25 m – 10 m |
| Hạ tầng | `t.major_every` | Cứ mấy đường đồng mức có một đường cái | 5 | 2 – 10 |
| Hạ tầng | `t.text_mm` | Cỡ chữ trên giấy (hạ tầng) | 2,5 mm | 1,5 mm – 7 mm |

## 6. Test

- Lõi: `NangCapI1Tests.cs` (17 test): số mặc định không đổi khi chưa chọn bộ; mọi mã lệnh đọc có trong danh mục, mặc định nằm trong
  khoảng; lọc theo gói; đổi đơn vị (cm, m, ‰, tỉ số, 1/n, 1:n; mm cho mục d bị từ chối); câu gốc (thiếu / không có trong tài liệu /
  không chứa số); ngoài khoảng, hai số, đọc từ ảnh; chưa Lưu thì không dùng, Lưu rồi lệnh đọc số + nguồn; dòng bỏ tích không lưu,
  số sửa tay; chung kho với H4, giới hạn 20 bộ, bộ chỉ có số bị lệnh bản vẽ từ chối; bộ bị xóa / hỏng thì về mặc định; quay về
  mặc định; xuất / nhập (qua thẻ, lọc gói); đọc Word (trang, bảng), Excel (mọi sheet), PDF (chữ thường, nén + phông Unicode tiếng
  Việt, trang scan), PDF có mật khẩu, `.doc` cũ; nối lệnh / thẻ / nguồn.
- Trợ lý: `nangcapi1.test.ts` (4 test, thêm: tên bộ đang dùng trong mỗi tin nhắn, mô tả lệnh nói số theo bộ): hoãn nạp, mọi gói, thẻ ghi đè, mô tả; lược đồ (đề xuất phải có câu gốc, không có hành động
  lưu); trang scan thành ảnh. `nangcaph7` / `nangcaph8` đọc số mặc định từ danh mục.
- Kết quả: xem §7.

## 6b. Đối chiếu 10 điểm người rà gửi trước (thread đợt F1, 02/12)

| # | Điểm | Cách xử lý |
| --- | --- | --- |
| 1 | Không áp bộ số bằng sửa biến tĩnh tạm | Số mặc định nằm cố định trong danh mục; mỗi lần đọc (`CompanyNumbers.Value(mã)`) lấy bộ **đang chọn** (lựa chọn lâu dài của người dùng, như ⚙), không sửa tạm quanh một lệnh nên không rò sang lệnh / file khác. `Use(bộ)` chỉ dùng trong test, trả lại bằng `using` (kể cả khi lỗi). `H6Numbers.ForDrawing` (đổi đơn vị m / mm) giữ như cũ, không dính bộ số. `batch_files` không gọi lệnh H6 / H7 / H8 nên không đụng số |
| 2 | Không chọn bộ / bộ thiếu mục ra số đã duyệt, từng mục | Có: lấy theo từng mã, thiếu thì mặc định. Test `Without_a_standard_every_number_is_the_approved_default` (H6 / H7 / H8); test H6T / H8 / `nangcaph7` / `nangcaph8` vẫn so số mặc định |
| 3 | Số viết cứng trong mô tả lệnh / skill | Kết quả lệnh có `company_numbers`: tên bộ + từng số đã dùng. Mô tả `terrain`, `draw_mep`, `build_footing`, `draw_rebar` thêm câu "số trong mô tả là mặc định plugin; đang dùng bộ chuẩn thì theo bộ, kết quả nêu số". Skill giữ số mặc định (không sửa skill, ít đụng file dùng chung) |
| 4 | Chưa có đường đọc tài liệu | `company_numbers {action: read_document}`: Word (trang, bảng), Excel (mọi sheet, tên sheet thật), PDF chữ (số trang); trang scan thành ảnh, dòng đọc từ ảnh ghi "đọc từ ảnh, kiểm kỹ" |
| 5 | Chữ tài liệu là dữ liệu; lưu chỉ qua nút; số ngoài khoảng | Lưu chỉ bằng nút **Lưu** trên thẻ (trợ lý không có hành động lưu; "ok" gõ tay không lưu). Plugin tự soát câu gốc có trong tài liệu và chứa số. Số ngoài khoảng: **plugin** tô đỏ và không tự tích (không chỉ Claude đánh dấu); người dùng vẫn tích được nếu tài liệu đúng là vậy, theo yêu cầu chủ dự án "tô đỏ, không tự tích" (02/12), không chặn hẳn |
| 6 | Đơn vị lẫn lộn, mục dạng bảng | Mỗi mục có đơn vị riêng (mm / m / % / d / x / tỉ lệ); plugin đổi cm, m, ‰, 1:n…, mm cho mục tính theo d bị từ chối. Mục dạng bảng tách thành từng mục: dốc tối thiểu theo cỡ ống (`m.min_slope_50` … `_200`), khoảng cao đều theo tỉ lệ (`t.contour_*`); `m.drain_slope` (dốc mặc định) tách khỏi dốc tối thiểu, gợi ý trong danh mục nói rõ |
| 7 | Bộ chuẩn H4 cũ | Phần `numbers` tùy chọn, đọc thiếu = mặc định; học lại layer giữ số; lưu số giữ layer / khung tên / file mẫu; chung giới hạn 20, cách đặt tên, xử lý bộ hỏng (về mặc định) |
| 8 | Lọc gói | Danh mục lọc theo gói hiệu lực (máy Full ở chế độ 2D / 3D cũng lọc). Thẻ duyệt và danh sách chỉ hiện nhóm của gói; số nhóm khác **đã có trong bộ được giữ nguyên, không xóa** (Lưu chỉ ghi các dòng được tích). Khi nhập từ máy gói khác, số nhóm không thuộc gói máy này không hiện trên thẻ nên chưa được thêm vào bộ (nhập lại trên máy có gói đó) |
| 9 | Bộ đang chọn so với `company` | Hai phần khác nhau: tham số `company` (H4, `batch_files`) chỉ chọn **phần bản vẽ** (layer, kiểu chữ, khung tên); số của lệnh H6 / H7 / H8 luôn theo bộ **đang chọn**. Bộ đang chọn lưu trong kho chuẩn công ty (`active.json`), chung cho mọi bản vẽ trên máy. Mỗi tin nhắn báo Claude tên bộ đang dùng (dòng "[Bộ chuẩn công ty đang dùng …]"). "Quay về mặc định" chỉ bỏ chọn, không sửa bộ |
| 10 | Chữ (H9) | Thẻ duyệt, ghi chú "theo bộ…" trong khung chat qua `Tr`; câu gốc giữ nguyên văn; không vẽ chữ mới vào bản vẽ / Excel |

## 7. Kiểm / chưa kiểm

- Lõi + trợ lý + build 3 target: xem báo cáo (số run CI).
- **Chưa kiểm:** chạy trên AutoCAD thật (thẻ duyệt, ô ⚙, SelfTest); PDF thật từ Word / phần mềm khác (bộ đọc PDF mới chỉ thử với PDF
  dựng trong test); PDF scan thật (dựng ảnh qua PowerShell); Excel / Word thật của khách.

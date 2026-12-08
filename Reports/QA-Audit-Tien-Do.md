# Theo dõi tiến độ sửa lỗi audit QA (Claude × Codex)

Cập nhật lần cuối: 2026-12-08. Đối chiếu các commit sau `49c9c159` đến `a5ae4365` và bằng chứng đã có của các lô trước.

File này là bảng theo dõi sống cho hai báo cáo audit, mỗi phát hiện có đúng một dòng. Hai báo cáo gốc giữ nguyên làm hồ sơ lịch sử:

- [Vòng 1](QA-Audit-Claude-Codex-2026-12-04.md): top 10 (`R1-1`…`R1-10`) và backlog (`R1-B1`…`R1-B8`, đánh số theo thứ tự dòng trong mục 5 của báo cáo).
- [Vòng 2](QA-Audit-Toan-Dien-2026-12-04.md): điều kiện chặn G1–G4 và tám miền D1–D8.

Cột "Cách giải" lấy từ cột "Hướng sửa" của báo cáo gốc nếu có. Riêng backlog vòng 1 chưa có hướng sửa, nên cột này là đề xuất mới. Mọi cách giải ở đây chỉ là **đề xuất**: mục nào đổi gameplay, UI hay nội dung vẫn cần spec và được duyệt trước khi làm.

**Trạng thái:**

| Trạng thái | Nghĩa |
| --- | --- |
| Xong | Đã commit và đạt kiểm tra tự động liên quan. Hạng mục tài liệu dùng bằng chứng dựng hoặc kiểm nội dung |
| Chờ playtest | Đã commit, còn ca dùng người kiểm trên host và client |
| Cần người | Cần quyết định của người dùng, người chơi thật, dữ liệu thực chiến hoặc phiên benchmark |
| Mở | Phần việc còn thiếu chưa có commit giải quyết. Ghi rõ phần đã làm nếu có |
| Tranh chấp | Chưa thống nhất mức độ hoặc ý đồ thiết kế |
| Bỏ | Đã quyết định loại khỏi phạm vi |

## 1. Tổng quan tiến độ

Có 100 dòng. Bốn cặp trùng nhau (D7-01 = G1, D8-01 = G2, R1-B2 = D2-09, R1-B7 = D4-05), nên còn **96 việc riêng**. Bảng dưới đếm mỗi cặp một lần. Số dòng Checklist host + client tính theo tệp Markdown, kể cả dòng trống. Các ca bổ sung dùng số dòng của báo cáo tương ứng.

| Nhóm | Số việc | Xong | Chờ playtest | Cần người | Mở | Tranh chấp | Bỏ |
| --- | --- | --- | --- | --- | --- | --- | --- |
| P0 | 1 | 1 | 0 | 0 | 0 | 0 | 0 |
| P1 (gồm P1/P2) | 18 | 10 | 5 | 2 | 0 | 1 | 0 |
| Điều kiện chặn G1–G4 | 4 | 1 | 0 | 1 | 2 | 0 | 0 |
| P2 | 55 | 17 | 27 | 7 | 3 | 1 | 0 |
| P3 | 18 | 14 | 4 | 0 | 0 | 0 | 0 |
| **Tổng** | **96** | **43** | **36** | **10** | **5** | **2** | **0** |

- **Theo số việc:** 43/96 việc đã xong (≈ 45%).
- **Theo mức nghiêm trọng:** P0 D3-01 đã xong. P1 có 10/18 mục xong. Trong bốn điều kiện chặn, G2 đã xong phần khóa luận. G1, G3 và G4 còn mở hoặc cần người.

## 2. Thứ tự làm tiếp

1. G1: xác minh quyền phân phối và chốt asset thay thế. Theo G1 xử lý ghi công (D7-02) và art (D7-10).
2. Trước bảo vệ: G2 và tài liệu công nghệ D8-05 đã xong. Chốt sao lưu (D8-09), chuẩn bị thử DDA với người chơi (D8-04) và đo bốn peer (D8-06).
3. Chạy các ca menu, Settings, Factory → B2, âm thanh và debrief trên host/client. Ghi riêng các ca thoát phiên, retry và phục hồi slot còn mở. [Checklist host + client](QA-Playtest-Checklist-2026-12-08.md) · [Báo cáo QA](QA-Pass-PlayMode-2026-12-08.md)
4. Hoàn tất các phần campaign còn thiếu: mở trực tiếp FILE_09, cập nhật Radio Log đang mở, chọn asset cầu chì và đối chiếu hai nguồn ở câu đố.
5. Thu trace trận thật để đánh giá Tank, frag, nhiễm, chỉ hướng sát thương và DDA. Kiểm thực địa các đoạn NavMesh còn PathPartial.
6. Làm gói demo có build ID và smoke trên hai máy (G3), sau đó chơi trọn campaign với người thật (G4).

## 3. Hồ sơ các mục đã xong

### D3-01: Factory kẹt ở radio cuối (P0)

- **Nguyên nhân:** commit `f0ac7c6b` (01/12) dời radio `OBJ_ExtractionRadio` nhưng giữ nguyên box `FactoryPreparation`. Server bắt người giữ F phải đứng trong box. Không có vị trí nào vừa trong box vừa trong tầm 2,5 m của radio, nên lượt giữ luôn bị hủy.
- **Sửa (commit `d183ac89`):** dời tâm `FactoryPreparation` tới (124; 1,5; 102,2) để box bao quanh radio. Diff scene chỉ có một dòng `m_LocalPosition`.
- **Test giữ lại:** `Assets/Tests/CampaignRadio/Editor/CampaignEncounterReachTests.cs`. Test kiểm cả ba encounter (Factory, Asylum, Lab) đều có điểm đứng vừa trong vùng chuẩn bị vừa với tới thiết bị. Kết quả 3/3 pass; chạy lại ngày 2026-12-07 vẫn 3/3.
- **Play Mode host và client (2026-12-05):**
  - Client giữ F ở (129,60; 0,02; 94,45) và server chuyển sang Preparing.
  - Host giữ F lại và cũng sang Preparing.
  - Cả hai bấm ready và Encounter bắt đầu trên cả hai peer. Lượt chạy pass, 84,6 giây. Script kiểm tạm đã xóa sau khi chạy.

### D1-01: Finale mất crescendo (P1)

- **Nguyên nhân:** khi Encounter bắt đầu, Director mở nhịp mới bằng `Reset`, và `Reset` xóa yêu cầu crescendo mà finale vừa gửi. Kể cả khi Peak được kích hoạt, sau 15 giây Director vẫn vào Relax 0 spawn ngay giữa finale.
- **Sửa (commit `456b6549`):**
  - Nhịp mới giữ lại yêu cầu crescendo chưa hết hạn.
  - Finale mở một cửa sổ kéo dài tới hết Encounter. Trong cửa sổ đó, hết Peak thì sang Combat, và chỉ vào Relax khi có Protection.
- **Test giữ lại:** `Assets/Tests/Director/Editor/DirectorFinaleCrescendoTests.cs`, 10/10 pass.
- **Play Mode host và client ở Factory:** Peak từ giây 0, Combat từ giây 15,1 (giờ game), không có Relax, tối đa 30 zombie. Chi tiết trong [FinaleCrescendo-2026-12-07.md](FinaleCrescendo-2026-12-07.md).

### D1-02: Người chết hoặc spectate vẫn làm kẻ địch trâu hơn (P1)

- **Nguyên nhân:** ba snapshot phía server đếm mọi client đang kết nối, gồm cả người chết và người spectate. Ba snapshot đó là nhịp spawn của Director, HP/sát thương zombie thường, và HP special/Tank.
- **Sửa (commit `e137bd56`):**
  - Thêm `CombatRoster`. Một người được tính khi còn sống và điều khiển được nhân vật, hoặc khi đang Downed. Số đếm kẹp 1–4.
  - Cả ba snapshot dùng quy tắc này. Quy tắc trùng với quy tắc Director vẫn dùng để lấy mẫu áp lực.
- **Test giữ lại:** `Assets/Tests/Director/Editor/CombatRosterTests.cs`, 13/13 pass.
- **Play Mode host và client:** cả hai sống thì mọi snapshot là 2. Client spectate thì cả bốn giá trị là 1, HP special giảm từ 200 xuống 150. Client hồi sinh thì trở lại 2. Chi tiết trong [CombatRoster-2026-12-07.md](CombatRoster-2026-12-07.md).

### Lô phiên co-op: R1-1, R1-4, R1-5 (P1), phần server của R1-2 và D6-01

- **Sửa (commit `0f624f62`):**
  - Người đang tham chiến, kể cả người vào muộn, được ghi hồ sơ.
  - Client chậm xác nhận chuyển cảnh thì chuyển sang Spectating, đội không Failed.
  - Người bị bỏ lại ngoài xe được đưa tới chương sau.
  - Checkpoint giữ owner đã xác minh.
  - Lỗi validate khi lưu không còn làm kẹt chuyển pha.
- **Test giữ lại:** `Assets/Tests/CampaignRadio/Editor/SessionFlowRulesTests.cs`, 14/14 pass.
- **Play Mode host và client (một lượt, 193 s):**
  - Người vào muộn ghi `FactoryProcedure` khi host đã chết.
  - Client bị bỏ lại tới Northbridge đúng điểm đến.
  - Client không xác nhận chuyển cảnh thì được miễn sau 26,8 s, và host vào Lab.
  - Chi tiết trong [SessionFlowBatch1-2026-12-07.md](SessionFlowBatch1-2026-12-07.md).

### Lô Director: D1-03, D1-04 (P1), D1-06, D1-07, D1-08 (P2), phần pool của D1-09

- **Sửa (commit `3826b2b9`):**
  - Người hỗ trợ được tính điểm trung tính.
  - Server ghi trace DDA ra CSV.
  - Relax tối đa 45 s, sau đó có cooldown bảo vệ 20 s.
  - Medium tắt rubber-banding; warp theo chương.
  - Anchor tách theo pha và loại địch.
  - Telemetry không cấp phát mỗi tick.
- **Test giữ lại:** `Assets/Tests/Director/Editor/DirectorBatchTests.cs`, 16/16 pass.
- **Play Mode host và client:**
  - Relax do bảo vệ kéo dài 45,0 s rồi sang BuildUp, và 15 s sau đó không quay lại Relax.
  - File CSV được ghi.
  - Common luôn spawn ở anchor Common. Special dùng fallback ở khu xuất phát Factory, vì 6 anchor Special ở đó đều không hợp lệ.
  - Chi tiết trong [DirectorBatch1-2026-12-07.md](DirectorBatch1-2026-12-07.md).

### R1-6: Giữ F ngoài vùng chuẩn bị bị hủy im lặng (P2)

- **Sửa:**
  - Commit `63281d51`: server từ chối ngay khi bắt đầu giữ, trả kết quả `OutsidePreparation`, và HUD hiện lý do.
  - Từ `f2d131ec` tới `c430234e`: test Play Mode host/client và báo cáo [PrepAreaHold-2026-12-05.md](PrepAreaHold-2026-12-05.md), kèm ảnh 1080p và 4K.
- **Test:** `CampaignPreparationHoldTests` 6/6 pass; chạy lại ngày 2026-12-07 vẫn 6/6.

### Khóa luận và đối chiếu mã (G2, D8-01, D8-02, D8-03, D8-05)

- `ca6d3dba`, `c85a258d`, `6a46431a` thay nội dung mẫu, mô tả Director/DDA và cập nhật chương công nghệ. Tectonic/Biber dựng 104 trang, kiểm văn bản và tham chiếu đạt. Thử nghiệm với người chơi và sao lưu theo dõi riêng ở D8-04 và D8-09. [Báo cáo khóa luận](QA-KhoaLuan-2026-12-08.md)

## 4. Điều kiện chặn

| ID | Mức | Vấn đề | Cách giải | Trạng thái | Commit / bằng chứng / ghi chú |
| --- | --- | --- | --- | --- | --- |
| G1 | Chặn | Repo từng công khai trong khi chứa model, hoạt ảnh, âm thanh của bên thứ ba chưa có quyền phát hành | Chuyển repo sang private; thay bộ nhân vật, súng và voice trước khi công khai hay demo ngoài; giữ hồ sơ nguồn gốc ngoài repo công khai | Mở | `813b5f44` đổi tên súng và lập kiểm kê. Quyền phân phối model, hoạt ảnh, giọng và âm thanh chưa được xác lập. Trạng thái private chưa được xác minh · [Kiểm kê quyền](QA-IP-Credits-Inventory.md) |
| G2 | Chặn | Khóa luận chương 4–7 và phụ lục còn nội dung mẫu; chưa mô tả AI Director/DDA; chưa ghi nguồn asset | Viết chương Director/DDA từ code (mục 4 vòng 2); thêm chương thực nghiệm; ghi nguồn asset; sao lưu bản nộp ngoài máy | Xong | `ca6d3dba`, `c85a258d`, `6a46431a`; chương 4–7 và phụ lục đã thay nội dung mẫu, có Director/DDA và hồ sơ nguồn. Tectonic/Biber dựng 104 trang, kiểm văn bản và tham chiếu đạt. Sao lưu theo D8-09, quyền asset theo G1 · [Báo cáo khóa luận](QA-KhoaLuan-2026-12-08.md) |
| G3 | Chặn | Build demo không định danh được (không build ID, bundleVersion "0.1") | Build lại có ghi commit và protocol vào log; smoke test hai máy cùng gói | Mở | `3a1e1cf5` đã thêm ID. Smoke loopback xác nhận ID/protocol trên bản Development có cờ `-dirty`; còn gói demo định danh từ bản sạch và smoke hai máy bằng chính gói đó · [Báo cáo QA](QA-Pass-PlayMode-2026-12-08.md) |
| G4 | Chặn | Chưa có playtest người thật trọn campaign sau các thay đổi gần đây | Một người mới chơi host và client tới hết Factory, rồi trọn campaign | Cần người | Cần người chơi thật chạy trọn campaign trên gói demo. Lượt loopback dùng fixture, checklist mới chưa có kết quả · [Checklist host + client](QA-Playtest-Checklist-2026-12-08.md), dòng 22–42 |

## 5. D1 — AI Director và DDA

| ID | Mức | Vấn đề | Cách giải | Trạng thái | Commit / bằng chứng / ghi chú |
| --- | --- | --- | --- | --- | --- |
| D1-01 | P1 | Crescendo của finale bị `Reset` xóa; Peak chỉ 15 giây rồi Relax 0 spawn giữa finale | Giữ request qua lần mở nhịp mới; thêm cửa sổ finale: hết Peak thì sang Combat, chỉ Relax khi Protection | Xong | `456b6549`; Edit Mode 10/10; Play Mode host và client pass; [FinaleCrescendo-2026-12-07.md](FinaleCrescendo-2026-12-07.md) |
| D1-02 | P1 | Người chết hoặc spectate vẫn được tính vào scaling common, special và Tank | Dùng chung một snapshot số người đang tham chiến | Xong | `e137bd56`; Edit Mode 13/13; Play Mode host và client pass; [CombatRoster-2026-12-07.md](CombatRoster-2026-12-07.md) |
| D1-03 | P1 | Ngưỡng 20 phát / 8 kill loại người hỗ trợ khỏi điểm đội | Điểm mặc định cho người thiếu dữ liệu; tính hiệu quả theo damage/phát | Xong | `3826b2b9`; người hỗ trợ có từ 20 s giao tranh tính điểm trung tính; công thức hiệu quả theo damage/phát để lại cho D1-05; Edit Mode; [DirectorBatch1-2026-12-07.md](DirectorBatch1-2026-12-07.md) |
| D1-04 | P1 | Không có trace DDA đầu–cuối; test Director đã bị xóa | Xuất `DirectorEvaluationRecord` ra CSV/JSON phía server; overlay debug; khôi phục test trọng yếu | Xong | `3826b2b9`; CSV `DirectorTrace/<runId>.csv` phía server, đã ghi trong Play Mode; không làm overlay; [DirectorBatch1-2026-12-07.md](DirectorBatch1-2026-12-07.md) |
| D1-05 | P1/P2 | DDA lệch về phía giảm: tăng tối đa khoảng 1,05–1,15, distress kéo xuống sàn | Chuẩn hóa ammo theo số phát cần để hạ; distress theo tỉ lệ thời gian; thêm đường hồi phục đi lên | Tranh chấp | `57d795a8` chỉnh tỷ lệ trúng, distress và đường hồi. Quy tắc có test nhưng cần trace trận thật để đánh giá độ ổn định · [Báo cáo Balance 1](BalanceBatch1-2026-12-07.md) · [Checklist host + client](QA-Playtest-Checklist-2026-12-08.md), dòng 28 |
| D1-06 | P2 | Giữ một người ở HP thấp có zombie nhắm sẽ giữ Relax vô thời hạn | Đặt thời gian Relax tối đa rồi spawn lại ở mức nhẹ | Xong | `3826b2b9`; Relax tối đa 45 s rồi BuildUp, cooldown bảo vệ 20 s; Play Mode: Relax 45,0 s; [DirectorBatch1-2026-12-07.md](DirectorBatch1-2026-12-07.md) |
| D1-07 | P2 | Rubber-banding trên Medium luôn ×1,5; warp không biết chương | Tắt ở Medium hoặc tăng dần có giới hạn; warp qua anchor của chương hiện tại | Xong | `3826b2b9`; Medium tắt rubber-banding; warp trong campaign qua anchor của chương; [DirectorBatch1-2026-12-07.md](DirectorBatch1-2026-12-07.md) |
| D1-08 | P2 | Bộ lọc OR cho common dùng anchor Finale ngoài Encounter, special dùng anchor Common | Tách điều kiện theo pha và loại địch | Xong | `3826b2b9`; tách loại anchor theo pha và loại địch, có fallback. Play Mode: ở khu xuất phát Factory, 6 anchor Special đều không hợp lệ nên special vẫn dùng fallback; cần thêm anchor Special (level design); [DirectorBatch1-2026-12-07.md](DirectorBatch1-2026-12-07.md) |
| D1-09 | P3 | Magic number ngoài policy; field legacy; telemetry cấp phát mỗi tick | Đưa hằng số vào policy asset; dùng pool | Xong | `3826b2b9` (pool), `ee36b16e` (policy, gỡ field UI cũ, sắp xếp chèn thay `List.Sort`), [báo cáo](TechBatch3-2026-12-07.md). Phép đo "0 byte" của `3826b2b9` sai vì bộ đếm GC luôn trả 0 trong Editor; đo lại bằng `AllocatingGCMemory` mới thấy `List.Sort` cấp phát |
## 6. D2 — Quest flow, lời thoại, text, hỗ trợ

| ID | Mức | Vấn đề | Cách giải | Trạng thái | Commit / bằng chứng / ghi chú |
| --- | --- | --- | --- | --- | --- |
| D2-01 | P2 | Hint đầu Factory bảo đi theo waypoint nhưng chưa dạy phím V | Dạy phím theo binding thật ngay lúc đáp | Chờ playtest | `4246c78f`, `c3656e59`, `96964cb9`; thẻ và Journal dùng binding thật. Ca theo asset hiện hành đạt 1/1; còn mốc hướng dẫn tự nhiên, rebind và lúc vào giao tranh · [Checklist host + client](QA-Playtest-Checklist-2026-12-08.md), dòng 20, 26 · [Báo cáo QA](QA-Pass-PlayMode-2026-12-08.md), dòng 266 |
| D2-02 | P2 | Reader khóa di chuyển, ngắm, bắn; không đóng khi trúng đòn | Hạ tờ giấy khi trúng đòn, giữ vị trí đọc; đưa summary lên đầu | Chờ playtest | `4246c78f`, `e830ccce`; hồi quy host/client xác nhận đi, ngắm, bắn và hạ giấy khi trúng đòn. Còn kiểm mở lại đúng vị trí cuộn khi chơi liền mạch · [Checklist host + client](QA-Playtest-Checklist-2026-12-08.md), dòng 26 · [Báo cáo QA](QA-Pass-PlayMode-2026-12-08.md), dòng 266 |
| D2-03 | P2 | Radio lặp lại chỉ dẫn, kéo dài đúng lúc cần hành động | Bỏ câu xác nhận, giữ phản ứng và thông tin mới | Chờ playtest | `4e95bee4`; đã viết lại D01–D23, dùng cue chung cho solo và co-op. Các suite campaign đạt 51/51; còn nghe độ dài, câu lặp và lúc cảnh báo chen vào · [Checklist host + client](QA-Playtest-Checklist-2026-12-08.md), dòng 27 · [Báo cáo campaign](QA-NoiDung-Campaign-2026-12-08.md) |
| D2-04 | P2 | Đối đáp D22–D23 đến sau khi đã truyền xong | Dời lên lúc lấy kiện E-02 | Chờ playtest | `4e95bee4`; xếp D14 → D22 → D23 khi lấy E-02. Các suite campaign đạt 51/51; còn nghe ba cue đúng thứ tự và đúng mốc · [Checklist host + client](QA-Playtest-Checklist-2026-12-08.md), dòng 27 · [Báo cáo campaign](QA-NoiDung-Campaign-2026-12-08.md) |
| D2-05 | P2 | D21 bảo đi tới thang khi chức năng quét đích còn khóa | Mở quét đích ngay khi BRT xác nhận | Chờ playtest | `4246c78f`; marker trỏ đúng sàn boarding trong fixture. Còn kiểm tuyến từ BRT receipt tới thang khi chơi tự nhiên · [Checklist host + client](QA-Playtest-Checklist-2026-12-08.md), dòng 26 · [Báo cáo QA](QA-Pass-PlayMode-2026-12-08.md), dòng 266 |
| D2-06 | P2 | Lab bước 15 "Trace" thừa | Gộp bước 15 với 16 | Xong | `4e95bee4`; bỏ bước Lab Trace, FILE_07 hoàn thành Archive Index. Suite nội dung 16/16, các suite campaign 51/51 · [Báo cáo campaign](QA-NoiDung-Campaign-2026-12-08.md) · [Báo cáo QA](QA-Pass-PlayMode-2026-12-08.md) |
| D2-07 | P2 | Bộ đếm hint reset sai, tầng 3 tự lộ đáp án ở giây 75, `[F]` ghi cứng | Chỉ đếm giờ khi đứng gần câu đố; tầng 3 bật bằng phím; tên phím động | Chờ playtest | `4246c78f`; bộ đếm theo khoảng cách và phím lấy binding thật. Ở giây 75 HUD giữ gợi ý cấp hai, đáp án chuyển vào Missions. Hud Guidance 21/21; còn kiểm diễn tiến tự nhiên · [Checklist host + client](QA-Playtest-Checklist-2026-12-08.md), dòng 26 · [Báo cáo QA](QA-Pass-PlayMode-2026-12-08.md), dòng 266 |
| D2-08 | P2 | FILE_09 hé lộ kết cục ba nhân vật trước khi xác minh | Chỉ mở toàn văn sau khi xác minh | Mở | `4e95bee4` chặn ghi nhận sớm và lọc bit trong checkpoint. Còn chặn đường mở giấy trực tiếp trước xác minh; hunk bàn giao còn mở · [Báo cáo campaign](QA-NoiDung-Campaign-2026-12-08.md) |
| D2-09 | P2 | Journal lưu câu tiêu đề Canon thay vì cue đã phát; không lưu D22–D23 | Ghi đúng các cue đã phát | Chờ playtest | `690b34fe`, `4e95bee4`; Journal ghi cue đã phát, fixture xác nhận trên hai peer. Còn đi hết D22–D23 và kiểm retry. Việc tự cập nhật khi trang Radio Log đang mở còn hunk bàn giao · [Checklist host + client](QA-Playtest-Checklist-2026-12-08.md), dòng 27 · [Báo cáo campaign](QA-NoiDung-Campaign-2026-12-08.md) |
| D2-10 | P3 | Hai lần giữ phím ở cùng hộp điện Northbridge; mask B2 có thể lệch giữa hai peer | Gộp thao tác; đồng bộ panel | Chờ playtest | `4e95bee4`, `690b34fe`; gộp thao tác cầu chì, fixture thấy client nhận mask 5. Còn kiểm panel client thực sự vẽ mask và một lần giữ ở Northbridge · [Checklist host + client](QA-Playtest-Checklist-2026-12-08.md), dòng 27 · [Báo cáo campaign](QA-NoiDung-Campaign-2026-12-08.md), dòng 37 |
| D2-11 | P3 | FILE_20 lộ mã biên tập; 21 hồ sơ dài như nhau, nhiều câu răn | Độ dài theo thể loại; bỏ câu răn | Xong | `4e95bee4`; viết lại hồ sơ theo thể loại và bỏ phần lời kết đã chỉ định. Suite nội dung 16/16 và các bộ campaign 51/51 · [Báo cáo campaign](QA-NoiDung-Campaign-2026-12-08.md) · [Báo cáo QA](QA-Pass-PlayMode-2026-12-08.md) |

## 7. D3 — UI, vật phẩm, map

| ID | Mức | Vấn đề | Cách giải | Trạng thái | Commit / bằng chứng / ghi chú |
| --- | --- | --- | --- | --- | --- |
| D3-01 | P0 | Radio cuối Factory nằm ngoài vùng chuẩn bị nên Factory bị kẹt | Dời box vùng chuẩn bị tới radio; test cấu hình cho cả ba encounter | Xong | `d183ac89`; test 3/3; Play Mode host và client pass (mục 3) |
| D3-02 | P1/P2 | Bản standalone mặc định Very Low; Settings thiếu độ phân giải, cửa sổ, FOV, độ sáng | Đặt mặc định Medium/High; thêm các control còn thiếu | Chờ playtest | `83916453`, `d2eef0c6`; Settings Access 12/12, đủ ảnh. Còn host/client thử FOV/ADS, độ sáng, chế độ hiển thị và kiểm mặc định Medium khi mở Windows lần đầu · [Checklist host + client](QA-Playtest-Checklist-2026-12-08.md), dòng 19–20 · [Báo cáo lô D](QA-UI-Settings-Access-2026-12-08.md), dòng 32–34 |
| D3-03 | P2 | Cầu chì và hộp chứng cứ vẫn nằm trên map sau khi nhặt | Ẩn/hiện theo trạng thái key item do server phát | Cần người | `ee36b16e`; phần ẩn và khôi phục nhặt được đã qua ca host/client. Cần người dùng chọn asset cầu chì đặt trong tủ Northbridge · [Báo cáo campaign](QA-NoiDung-Campaign-2026-12-08.md) |
| D3-04 | P2 | Cụm vũ khí/túi đồ chiếm khoảng 1/3 bề ngang màn hình | Thu gọn; chỉ hiện đạn dự trữ khi cần | Xong | `ed7a5de9`, `3b7cec1b`, `bd40b711`, `003edccc`, `262f1f5b`; Hud Layout 57/57. Đã đối chiếu bốn trạng thái đạn trên host và client ở 1080p/4K, nhãn quick-use có ca hồi quy riêng · [Báo cáo lô C](QA-UI-LoC-HUD-2026-12-08.md) · [Báo cáo QA](QA-Pass-PlayMode-2026-12-08.md) |
| D3-05 | P2 | Màu và cỡ chữ lệch quy tắc dự án | Gợi ý dùng trắng/xám trên plate 9-slice; gom về 3 bậc cỡ chữ | Xong | `3b7cec1b`; màu và ba bậc chữ theo theme, kiểm quy tắc trong Hud Layout 57/57 và ma trận ảnh hai peer · [Báo cáo lô C](QA-UI-LoC-HUD-2026-12-08.md) · [Báo cáo QA](QA-Pass-PlayMode-2026-12-08.md) |
| D3-06 | P2 | Gamepad chỉ có Move, Look, Fire; focus mất sau khi đóng popup | Bổ sung binding nếu cam kết tay cầm; khôi phục focus | Chờ playtest | `83916453`, `7763f60d`; phạm vi bàn phím/chuột đã chốt, đã thêm trả focus. Settings Access 12/12; còn thử focus sau Settings, Keep/Revert và Cancel của hộp thoại · [Báo cáo lô D](QA-UI-Settings-Access-2026-12-08.md), dòng 32 · [Báo cáo lô A](QA-UI-LoA-2026-12-08.md), dòng 37 |
| D3-07 | P3 | Độ nhạy hiện 0,1 do migration nhân sai | Chỉ migrate khi key cũ do build cũ ghi | Xong | `175df893`, [báo cáo](TechBatch1-2026-12-07.md): migrate theo hai đoạn (0,1–2 → 0,1–0,35; 2–10 → 0,35–2), xóa key cũ. Nguyên nhân khác audit: build hiện tại không ghi key cũ |
| D3-08 | P3 | Tiêu đề cửa sổ "FPS"; màu cũ còn serialized; Enter click hai lần; host rời lobby không hỏi | productName "Outbreak Protocol" kèm migrate đường dẫn save; dọn token màu; hỏi xác nhận khi host rời | Chờ playtest | `7763f60d`, `8d775766`, `c5965c41`, `60051422`; Menu Story 11/11 trước bản sửa Windows Player. Còn nghe Enter, thử Leave của host, xác nhận tiêu đề và chạy migration trên bản Windows sau sửa · [Checklist host + client](QA-Playtest-Checklist-2026-12-08.md), dòng 13–15 · [Báo cáo lô A](QA-UI-LoA-2026-12-08.md), dòng 37 · [Báo cáo lô E](QA-Menu-Story-2026-12-08.md), dòng 56, 69 |

## 8. D4 — Hoạt ảnh, camera, âm thanh

| ID | Mức | Vấn đề | Cách giải | Trạng thái | Commit / bằng chứng / ghi chú |
| --- | --- | --- | --- | --- | --- |
| D4-01 | P2 | Trên peer, Tank có thể phát lại động tác lấy đà sau impact | Khởi tạo đúng pha khi nhận state | Xong | `1c62ebe7`, [báo cáo](TechBatch2-2026-12-07.md): client nhận muộn vào `Slam` đúng thời điểm đã trôi qua, không phát tiếng lấy đà. Chưa thử với jitter mạng thật |
| D4-02 | P2 | Spectator để hai AudioListener cùng bật; camera không tránh tường | Chuyển listener theo camera; SphereCast; cho xem người gục | Chờ playtest | `175df893`; Tech 1 đạt 18/18, fixture xác nhận một listener. Còn xem đồng đội đang Downed bằng host và client · [Tech Batch 1](TechBatch1-2026-12-07.md), dòng 134 |
| D4-03 | P2 | Flash và tracer của người khác dùng socket góc nhìn thứ nhất; Warden thiếu hoạt ảnh bắn | Dùng socket góc nhìn thứ ba; thêm Fire theo mẫu Bucky | Chờ playtest | `1c62ebe7`; Tech 2 đạt 69/69 và đo đúng socket góc nhìn thứ ba. Còn quan sát hoạt ảnh Fire của Warden trên peer · [Tech Batch 2](TechBatch2-2026-12-07.md), dòng 102 |
| D4-04 | P2 | Screamer và Infector dùng chung clip; client không nhận báo sớm của Infector | Mỗi special một bộ clip; đồng bộ cue | Chờ playtest | `87da2f62`, `9479358e`; cue và bộ clip riêng Infector/Screamer, QA Audio 6/6. Còn nghe trên hai peer · [Checklist host + client](QA-Playtest-Checklist-2026-12-08.md), dòng 32 · [Báo cáo âm thanh](QA-Audio-Cue-2026-12-08.md) |
| D4-05 | P2 | Tiếng ho phát 2D trên bus UI, clip ho còn trống | Phát 3D tại vị trí lấy từ RPC; gắn clip ho | Chờ playtest | `87da2f62`, `9479358e`; bốn prefab có clip Critical/Sepsis, RPC phát theo vị trí. QA Audio 6/6; còn nghe và đổi vai trên hai peer · [Checklist host + client](QA-Playtest-Checklist-2026-12-08.md), dòng 33 · [Báo cáo âm thanh](QA-Audio-Cue-2026-12-08.md) |
| D4-06 | P2 | Radio chỉ có phụ đề, không có tiếng | Phát squelch radio mỗi khi có caption | Chờ playtest | `87da2f62`, `9479358e`; squelch và lớp nền radio, QA Audio 6/6. Còn nghe khi caption bị cảnh báo chen · [Checklist host + client](QA-Playtest-Checklist-2026-12-08.md), dòng 34 · [Báo cáo âm thanh](QA-Audio-Cue-2026-12-08.md) |
| D4-07 | P2 | Cảnh insertion không có tiếng rotor và tiếng cửa | Gắn cue theo timeline của cảnh | Chờ playtest | `87da2f62`, `9479358e`; rotor và cue cửa, QA Audio 6/6. Còn nghe timing trong insertion trên hai peer · [Checklist host + client](QA-Playtest-Checklist-2026-12-08.md), dòng 37 · [Báo cáo âm thanh](QA-Audio-Cue-2026-12-08.md) |
| D4-08 | P3 | Tốc độ quay bằng gamepad phụ thuộc FPS | Nhân theo thời gian | Xong | `175df893`, [báo cáo](TechBatch1-2026-12-07.md): stick nhân theo thời gian, giữ cảm giác 60 FPS |
| D4-09 | P3 | Sepsis tick dùng cue giống khi bị đánh | Tách cue cho Sepsis | Xong | `175df893`, [báo cáo](TechBatch1-2026-12-07.md): `DamageType.Infection`, flash 0,08, không rung camera, không tiếng rên |
| D4-10 | P3 | Hitmarker không tiếng; một impact cho mọi súng; bước chân không theo bề mặt | Bổ sung theo thứ tự: hit-tick, ambience theo chương, limiter | Chờ playtest | `87da2f62`, `9479358e`, `430bd830`; QA Audio 6/6. Còn nghe tick, impact và các mặt sàn; chọn sỏi cho nền phủ cỏ dựa trên suy luận từ collider và vật liệu · [Checklist host + client](QA-Playtest-Checklist-2026-12-08.md), dòng 35–36 · [Báo cáo âm thanh](QA-Audio-Cue-2026-12-08.md) |
| D4-11 | P3 | Client vào muộn có thể thấy hoạt ảnh chết phát lại | Nhảy thẳng tới khung cuối Death | Chờ playtest | `175df893`; harness gọi đường client trên host. Còn cho một client thật vào muộn và kiểm xác chết ở khung cuối, im tiếng · [Tech Batch 1](TechBatch1-2026-12-07.md), dòng 130 |

## 9. D5 — Chiến đấu và sinh tồn

| ID | Mức | Vấn đề | Cách giải | Trạng thái | Commit / bằng chứng / ghi chú |
| --- | --- | --- | --- | --- | --- |
| D5-01 | P2 | Trận mới chỉ có Vandal và Classic; bốn súng còn lại không xuất hiện | Chốt phạm vi loadout; nâng P1 nếu demo cam kết sáu súng | Chờ playtest | `57d795a8`, `30453220`, `9ff231f2`; đủ sáu súng, đổi Odin đã qua hồi quy hai peer. Còn lượt đổi giá, đạn và checkpoint trong phiên tự nhiên · [Checklist host + client](QA-Playtest-Checklist-2026-12-08.md), dòng 24–25, 28 · [Báo cáo Balance 1](BalanceBatch1-2026-12-07.md) · [Báo cáo QA](QA-Pass-PlayMode-2026-12-08.md) |
| D5-02 | P2 | Đạn để hạ Tank Factory rất sát (89–120 viên mỗi người, mang tối đa 100) | Cân lại theo telemetry; đặt thùng đạn trong arena | Tranh chấp | `30453220`, `8192d485`, `e27c8b86`; có thùng Tank và trace đạn/hit. Cần lượt đánh Tank thật cho đội 1–4 để quyết định ngưỡng HP · [Checklist host + client](QA-Playtest-Checklist-2026-12-08.md), dòng 28 · [Báo cáo Balance 1](BalanceBatch1-2026-12-07.md) |
| D5-03 | P2 | Friendly fire full damage, có hitmarker, trừ bleedout người gục | Chốt chính sách; nếu giữ thì ×0,1, bỏ hitmarker, miễn cho người gục | Xong | `1c62ebe7`, [báo cáo](TechBatch2-2026-12-07.md): tắt hẳn friendly fire, kể cả tự gây sát thương; máu và hạn gục giữ nguyên, không có hitmarker. Play Mode: bắn, lựu đạn, người gục đều không trừ; zombie vẫn trừ |
| D5-04 | P2 | Đội 3 người ít thùng đạn nhất; kho dự phòng không có đạn | Thêm thùng cho đội 3; kho dự phòng có đạn; nạp cho súng chính | Chờ playtest | `30453220`, `e27c8b86`; test và fixture xác nhận số thùng 3/6/9/12, RPC ưu tiên súng chính. Còn refill kho dự phòng và theo dõi thùng trong trận thật · [Checklist host + client](QA-Playtest-Checklist-2026-12-08.md), dòng 28 · [Báo cáo Balance 1](BalanceBatch1-2026-12-07.md) · [Báo cáo QA](QA-Pass-PlayMode-2026-12-08.md) |
| D5-05 | P2 | Frag không hạ được zombie đầy máu khi đội từ 2 người | Chốt vai trò frag; nhân theo hệ số HP | Chờ playtest | `57d795a8`; damage tâm frag scale theo đội đã qua test. Còn đo vụ nổ trên zombie sống trong trận host/client · [Checklist host + client](QA-Playtest-Checklist-2026-12-08.md), dòng 28 · [Báo cáo Balance 1](BalanceBatch1-2026-12-07.md) · [Báo cáo QA](QA-Pass-PlayMode-2026-12-08.md) |
| D5-06 | P2 | Cơ chế nhiễm hầu như không tạo áp lực | Đo áp lực nhiễm, rồi chỉnh liều và số antidote | Cần người | `57d795a8`; thêm tiến triển nhiễm, chỉnh thuốc và log sự kiện. Fixture xác nhận tốc độ cơ bản; cần lượt chơi thật để đo áp lực và mức dùng thuốc · [Checklist host + client](QA-Playtest-Checklist-2026-12-08.md), dòng 28 · [Báo cáo Balance 1](BalanceBatch1-2026-12-07.md) · [Báo cáo QA](QA-Pass-PlayMode-2026-12-08.md) |
| D5-07 | P2 | Co-op không có chỉ hướng sát thương; người gục không có tín hiệu | Đo khả năng định hướng ở co-op trước khi đổi HUD | Cần người | `57d795a8` ghi sát thương ngoài nón nhìn 90°. Cần dữ liệu co-op thật để quyết định có thêm chỉ hướng và tín hiệu người gục · [Báo cáo Balance 1](BalanceBatch1-2026-12-07.md) |
| D5-08 | P2 | Zombie mất đường tiếp cận ở gờ cao và đường đứt | Sửa các điểm tái hiện được | Cần người | `3a1e1cf5`; probe đạt 22/26 hướng, bốn hướng PathPartial ở Workshop Annex và Hangar còn cần zombie chạy thực địa để chốt chỗ sửa · [Checklist host + client](QA-Playtest-Checklist-2026-12-08.md), dòng 46 · [Báo cáo Tech 4](TechBatch4-2026-12-07.md) · [Báo cáo QA](QA-Pass-PlayMode-2026-12-08.md) |
| D5-09 | P3 | Trường spread trong WeaponData không được dùng | Ẩn trường hoặc ghi rõ | Xong | `175df893`, [báo cáo](TechBatch1-2026-12-07.md): tooltip ghi rõ là giá trị dự phòng |

## 10. D6 — Netcode, kỹ thuật, build

| ID | Mức | Vấn đề | Cách giải | Trạng thái | Commit / bằng chứng / ghi chú |
| --- | --- | --- | --- | --- | --- |
| D6-01 | P2 | Ghi checkpoint lỗi chỉ hiện trong log | Hiện mốc đã lưu, cho thử lại | Chờ playtest | `0f624f62`, `7763f60d`, `bc865bbc`; server đã nối báo lưu lỗi, retry và số slot thiếu, các suite campaign 51/51. Còn gây lỗi lưu, Retry save và resume thiếu slot trên host/client · [Báo cáo QA](QA-Pass-PlayMode-2026-12-08.md), dòng 265 · [Báo cáo campaign](QA-NoiDung-Campaign-2026-12-08.md), dòng 38 |
| D6-02 | P2 | Build QA không có định danh commit | Ghi build ID và protocol vào log | Xong | `3a1e1cf5`; Tech 4 đạt 18/18. Host và peer Development ghi đúng build ID và protocol 17 khi duyệt kết nối. Gói phát hành theo G3 · [Báo cáo Tech 4](TechBatch4-2026-12-07.md) · [Báo cáo QA](QA-Pass-PlayMode-2026-12-08.md) |
| D6-03 | P2 | Host thoát thì client chờ reconnect 30 giây không có UI | Thống nhất một đường thoát chủ động | Chờ playtest | `7763f60d`, `2222af67`; lần sửa qua ca đóng cửa host và báo lý do client, fixture thấy overlay. Còn Relay nối lại, Esc và popup lý do trên bộ build cuối · [Báo cáo QA](QA-Pass-PlayMode-2026-12-08.md), dòng 265 · [Báo cáo lô A](QA-UI-LoA-2026-12-08.md), dòng 37–38 |
| D6-04 | P2 | Thiếu test parser kết nối, pickup ledger, party gate, quyền RPC | Bổ sung ca biên; lưu XML | Xong | `1c62ebe7`, [báo cáo](TechBatch2-2026-12-07.md): thêm test Edit Mode cho parser kết nối (15), party gate (12), pickup ledger (8), quyền RPC (5) |
| D6-05 | P3 | Hai RPC để quyền gọi Everyone; ba RPC lobby không kiểm pha | `InvokePermission.Server`; thêm guard pha | Xong | `175df893`, [báo cáo](TechBatch1-2026-12-07.md): hai RPC feedback chỉ server gọi; ba RPC lobby bỏ qua ngoài trạng thái Lobby |
| D6-06 | P3 | Hai fixture đã xóa vẫn trong danh sách prefab mạng | Gỡ các mục treo | Xong | `175df893`, [báo cáo](TechBatch1-2026-12-07.md): gỡ hai mục treo; 19 mục còn lại đều hợp lệ |
| D6-07 | P3 | Nội suy người chơi chờ nạp lại buffer khi cạn | Chỉnh đệm theo số đo | Xong | `1c62ebe7`, [báo cáo](TechBatch2-2026-12-07.md): hết snapshot thì giữ tư thế cuối, chạy tiếp ngay khi có snapshot mới. Chỉ kiểm bằng Edit Mode, chưa đo với mạng thật |
| D6-08 | P3 | LINQ và cấp phát trong pha campaign; code Factory cũ đã chết | Cache danh sách; dọn nhánh cũ sau khi xác minh | Xong | `1c62ebe7`, `3a1e1cf5`; giảm cấp phát, bỏ nhánh Factory chết. Tech 2 đạt 69/69, Tech 4 đạt 18/18 và compile sạch. Cinemachine giữ cho Unity Skills theo `689db0ea` · [Báo cáo Tech 4](TechBatch4-2026-12-07.md) |
| D6-09 | P3 | Mỗi nấc kéo thanh độ nhạy ghi PlayerPrefs | Chỉ ghi khi kéo xong | Xong | `175df893`, [báo cáo](TechBatch1-2026-12-07.md): lúc kéo chỉ áp dụng; ghi khi đóng Settings và khi thoát |

## 11. D7 — Front-end, bản sắc, art

| ID | Mức | Vấn đề | Cách giải | Trạng thái | Commit / bằng chứng / ghi chú |
| --- | --- | --- | --- | --- | --- |
| D7-01 | G1 | Xem G1 | Xem G1 | Mở | Trùng G1; `813b5f44` chỉ đổi nhãn và kiểm kê, chưa xác lập quyền phân phối · [Kiểm kê quyền](QA-IP-Credits-Inventory.md) |
| D7-02 | P1 | Không hiện credit bắt buộc; một số model giấy phép NC hoặc không có file nguồn | Màn Credits sinh từ các file SOURCE; bổ sung hồ sơ quyền | Cần người | `813b5f44` lập kiểm kê, có ứng viên thay. Cần quyết định bộ thay, xác minh giấy phép và chốt ghi công trước khi làm màn Credits · [Kiểm kê quyền](QA-IP-Credits-Inventory.md) |
| D7-03 | P1 | Màn thua của host là ngõ cụt, Esc bị chặn | Thêm End session có xác nhận | Chờ playtest | `7763f60d`, `c5965c41`, `9a7b375e`; End session khi thua đã đưa cả đội về menu, Session Exit 41/41 sau cập nhật kỳ vọng thắng. Còn Retry, Esc/Cancel và thao tác thắng trên hai peer · [Checklist host + client](QA-Playtest-Checklist-2026-12-08.md), dòng 41–42 · [Báo cáo QA](QA-Pass-PlayMode-2026-12-08.md), dòng 265 · [Báo cáo lô E](QA-Menu-Story-2026-12-08.md) |
| D7-04 | P1 | Không có lớp dạy điều khiển | Thẻ phím theo binding thật trong 60 giây đầu Factory; xem lại trong Journal | Chờ playtest | `4246c78f`, `c3656e59`, `96964cb9`; thẻ và Journal dùng binding thật. Ca theo asset hiện hành đạt 1/1; còn mốc hướng dẫn tự nhiên, rebind và lúc vào giao tranh · [Checklist host + client](QA-Playtest-Checklist-2026-12-08.md), dòng 20, 26 · [Báo cáo QA](QA-Pass-PlayMode-2026-12-08.md), dòng 266 |
| D7-05 | P2 | Menu không có premise, không nói "1–4 người, solo được" | Thêm một dòng premise và "1–4 players" | Chờ playtest | `8d775766`; premise và câu hỗ trợ solo đã có. Menu Story 11/11 và ảnh hai độ phân giải; còn kiểm hiển thị trong lượt vào phòng và triển khai · [Checklist host + client](QA-Playtest-Checklist-2026-12-08.md), dòng 13–14 · [Báo cáo lô E](QA-Menu-Story-2026-12-08.md) |
| D7-06 | P2 | Bốn operator chỉ có codename; độ khó không mô tả | Thêm ảnh và một dòng mô tả; sửa GDD cho khớp | Chờ playtest | `8d775766`; đã thêm mô tả operator và từng độ khó theo phạm vi lô E. Menu Story 11/11 và ảnh hai độ phân giải; còn kiểm trên hai peer. Chưa có commit bổ sung chân dung hoặc sửa GDD cho mục này · [Checklist host + client](QA-Playtest-Checklist-2026-12-08.md), dòng 13–14 · [Báo cáo lô E](QA-Menu-Story-2026-12-08.md) |
| D7-07 | P2 | Tên súng hiển thị trùng tên thương mại; icon phụ thuộc tên | Đổi tên hiển thị; nối icon bằng asset | Chờ playtest | `813b5f44`, `75e48793`; IP Credits 12/12, host đã thử đủ sáu nhãn. Còn xác nhận icon, prompt và checkpoint cũ trên cả host/client · [Checklist host + client](QA-Playtest-Checklist-2026-12-08.md), dòng 24–25 · [Kiểm kê quyền](QA-IP-Credits-Inventory.md) |
| D7-08 | P2 | Loading dùng nền B2 trước Factory; biển tên Asylum lệch HUD | Đồng bộ nền, briefing và biển tên | Mở | `cacbfe7d` chỉ có ảnh nền Factory trong output. Chưa có commit gắn nền vào loading hoặc đồng bộ biển Asylum với HUD |
| D7-09 | P2 | Debrief không bàn giao truyện; muốn chơi lại phải lập phòng mới | Thêm 2–3 dòng epilogue theo Canon; "Return to lobby" | Chờ playtest | `c5965c41`, `9a7b375e`; ba dòng kết, Return to lobby và footer theo vai. Menu Story 11/11, Session Exit 41/41; còn thắng, về lobby và deploy lại với hai peer · [Checklist host + client](QA-Playtest-Checklist-2026-12-08.md), dòng 41–42 · [Báo cáo lô E](QA-Menu-Story-2026-12-08.md) |
| D7-10 | P2 | Art direction trộn nhiều nguồn | Khi thay nhân vật cho G1, chọn bộ cùng phong cách với prop | Cần người | Cần chọn bộ art thay thế sau khi xác minh quyền và thống nhất phong cách, theo G1 · [Kiểm kê quyền](QA-IP-Credits-Inventory.md) |
| D7-11 | P3 | Lời giải cố định, ít giá trị chơi lại | Hiện danh sách hồ sơ còn thiếu theo chương | Xong | `4246c78f`; Journal Evidence đếm theo chương và liệt kê hồ sơ thiếu của các chương đã qua. Hud Guidance 21/21, fixture kiểm Evidence trên hai peer · [Báo cáo lô B](QA-UI-LoB-HUD-Guidance-2026-12-08.md) · [Báo cáo QA](QA-Pass-PlayMode-2026-12-08.md) |

## 12. D8 — Khóa luận so với code

| ID | Mức | Vấn đề | Cách giải | Trạng thái | Commit / bằng chứng / ghi chú |
| --- | --- | --- | --- | --- | --- |
| D8-01 | G2 | Chương 4–7 và phụ lục còn nội dung mẫu | Hoàn thiện bản nộp | Xong | Trùng G2; `ca6d3dba`, `c85a258d`, `6a46431a`; PDF 104 trang, kiểm văn bản và tham chiếu đạt · [Báo cáo khóa luận](QA-KhoaLuan-2026-12-08.md) |
| D8-02 | P1 | Thiếu phần đóng góp Director/DDA | Mô tả năm pha, input thực tế (kể cả 0/0/999), Protection, công thức | Xong | `6a46431a`; đối chiếu chương Director với mã hiện hành, ghi pha, Protection, trọng số và biên tier; dựng PDF và kiểm tham chiếu đạt · [Báo cáo khóa luận](QA-KhoaLuan-2026-12-08.md) |
| D8-03 | P1 | GDD lệch evaluator; dải ±15% chỉ là dải đích | Ghi đúng công thức, biên tier và distress | Xong | `6a46431a`; đối chiếu chương Director với mã hiện hành, ghi pha, Protection, trọng số và biên tier; dựng PDF và kiểm tham chiếu đạt · [Báo cáo khóa luận](QA-KhoaLuan-2026-12-08.md) |
| D8-04 | P1 | Chưa có thí nghiệm DDA với người chơi | So m thích nghi với m cố định = 1, đảo thứ tự giữa các đội, báo cáo mô tả kèm khoảng tin cậy | Cần người | `6a46431a` ghi đề cương AB/BA. Cần bản thử khóa hệ số và các đội chơi thật để lấy kết quả · [Báo cáo khóa luận](QA-KhoaLuan-2026-12-08.md) |
| D8-05 | P1 | Chương 3 khai sai camera, rig và post-processing | Sửa thành camera tự viết, PP chỉ ở menu, bỏ Animation Rigging | Xong | `6a46431a`; cập nhật chương công nghệ theo camera tự viết, Animator và hậu kỳ menu/lobby. Cinemachine còn là phụ thuộc Editor. Dựng PDF và kiểm tham chiếu đạt · [Báo cáo khóa luận](QA-KhoaLuan-2026-12-08.md) |
| D8-06 | P2 | Không tái lập được benchmark | Gắn số đo với build và fixture | Cần người | `3a1e1cf5`; có runner, manifest có ID/fixture, Benchmark Config 9/9 và analyzer self-test đạt. Cần chạy workload Relay bốn peer, chín lượt · [Checklist host + client](QA-Playtest-Checklist-2026-12-08.md), dòng 46 · [Báo cáo Tech 4](TechBatch4-2026-12-07.md) |
| D8-07 | P2 | Không có regression test Director | Khôi phục các ca trọng yếu, lưu XML | Xong | `ee36b16e`, [báo cáo](TechBatch3-2026-12-07.md): khôi phục `DirectorPressureTests` (26), `AdaptivePacingTests` (21), `AdaptiveEvidenceTests` (18), `AdaptiveTelemetryTests` (8), thêm `DirectorPolicyAssetTests` (18); cùng `DirectorFinaleCrescendoTests`, `CombatRosterTests`, `DirectorBatchTests` |
| D8-08 | P2 | Thiếu kiến trúc mạng thật | Thêm sơ đồ server-authoritative, UGS, tối đa 4 người | Xong | `ca6d3dba`, `c85a258d`, `6a46431a`; sơ đồ và dẫn chứng NGO/Relay, host quyết định trạng thái, tối đa bốn người. Dựng PDF và kiểm tham chiếu đạt · [Báo cáo khóa luận](QA-KhoaLuan-2026-12-08.md) |
| D8-09 | P2 | Thư mục khóa luận và `Reports/FINAL` không nằm trong Git | Sao lưu bản nộp và gói bằng chứng có manifest | Cần người | Nguồn và PDF đã vào Git (`ca6d3dba`, `6a46431a`). Cần người dùng chọn chỗ sao lưu bản nộp và gói bằng chứng có manifest · [Báo cáo khóa luận](QA-KhoaLuan-2026-12-08.md) |
| D8-10 | P3 | Viết tắt và tham khảo còn mẫu; L4D2 chưa cite Booth 2009 | Dọn bib | Xong | `c85a258d`, `6a46431a`; danh mục và BibTeX có Booth 2009, Valve và UTP. Dựng PDF và kiểm tham chiếu đạt · [Báo cáo khóa luận](QA-KhoaLuan-2026-12-08.md) |

## 13. Vòng 1 — Top 10

| ID | Mức | Vấn đề | Cách giải | Trạng thái | Commit / bằng chứng / ghi chú |
| --- | --- | --- | --- | --- | --- |
| R1-1 | P1 | Người vào muộn bị Spectating, rồi không được ghi hồ sơ; có thể chặn Northbridge ở P046 | Dùng roster đang tham chiến cho quyền ghi hồ sơ và thống kê, giữ kiểm tầm với phía server | Xong | `0f624f62`; Play Mode host và client pass; [SessionFlowBatch1-2026-12-07.md](SessionFlowBatch1-2026-12-07.md) |
| R1-2 | P1 | Xác minh danh tính hết hạn trước khi lưu thì checkpoint ghi owner rỗng | Xác minh lại trước khi lưu; báo slot nào chưa khôi phục được | Chờ playtest | `0f624f62`, `7763f60d`, `bc865bbc`; server đã nối báo lưu lỗi, retry và số slot thiếu, các suite campaign 51/51. Còn gây lỗi lưu, Retry save và resume thiếu slot trên host/client · [Báo cáo QA](QA-Pass-PlayMode-2026-12-08.md), dòng 265 · [Báo cáo campaign](QA-NoiDung-Campaign-2026-12-08.md), dòng 38 |
| R1-3 | P1 | Cao trào Factory và B2 chỉ là đồng hồ đếm giờ; mốc 55 giây ghi cứng | Cho vị trí và việc chia vai tạo lợi thế thật; đưa mốc 55 giây vào settings | Chờ playtest | `1c62ebe7`, `4e95bee4`; 55 s đưa vào settings, fixture hai peer xác nhận đồng hồ Factory/B2 dừng rồi chạy. Còn thử tự nhiên khi người giữ bị hạ hoặc rời phiên · [Checklist host + client](QA-Playtest-Checklist-2026-12-08.md), dòng 26–27 · [Báo cáo campaign](QA-NoiDung-Campaign-2026-12-08.md), dòng 36 · [Báo cáo QA](QA-Pass-PlayMode-2026-12-08.md) |
| R1-4 | P1 | Một client chậm xác nhận relocate quá 26 giây làm cả đội Failed | Báo peer nào đang được chờ; cho peer chậm spectate hoặc vào sau | Xong | `0f624f62`; Play Mode host và client pass (client được miễn sau 26,8 s, đội không Failed); [SessionFlowBatch1-2026-12-07.md](SessionFlowBatch1-2026-12-07.md) |
| R1-5 | P1 | Hết giờ boarding, người sống ngoài vùng không được dịch chuyển | Luôn có lối đi bộ để nhập đội, hoặc relocate người ở lại kèm chỉ đường | Xong | `0f624f62`; Play Mode host và client pass; [SessionFlowBatch1-2026-12-07.md](SessionFlowBatch1-2026-12-07.md) |
| R1-6 | P2 | Giữ F ngoài vùng chuẩn bị bị hủy im lặng | Kiểm vùng ngay khi bắt đầu giữ và báo lý do | Xong | `63281d51`, `c430234e`; test 6/6; [PrepAreaHold-2026-12-05.md](PrepAreaHold-2026-12-05.md) |
| R1-7 | P2 | Giải đố thực chất là so chuỗi; đáp án lộ ở mô tả và nhãn | Yêu cầu đối chiếu hai nguồn ở bước điều tra; bỏ chỗ lặp đáp án | Mở | `4e95bee4` đã giảm lộ đáp án, test nội dung 16/16. Còn thiết kế buộc đối chiếu hai nguồn. Suy luận từ nội dung đã duyệt: FILE_06 và FILE_08 vẫn có thể tự đủ dữ kiện · [Báo cáo campaign](QA-NoiDung-Campaign-2026-12-08.md) |
| R1-8 | P2 | Đòn vung tay của Tank không kiểm vật cản | Linecast che chắn tại thời điểm đòn trúng | Xong | `175df893`, [báo cáo](TechBatch1-2026-12-07.md): đòn vung tay chỉ trúng người Tank nhìn thấy; Play Mode: có tường giữ 100 HP, gỡ tường còn 46 |
| R1-9 | P2 | Không đổi được phím di chuyển; không có tùy chọn giảm chuyển động, FOV, colorblind | Rebind di chuyển, tùy chọn giảm chuyển động và FOV; action riêng cho reader | Chờ playtest | `83916453`, `90805337`, `a447d3cb`; rebind, FOV, Reduce motion, High contrast và Read key data. Settings Access 12/12; còn thử trong trận trên hai peer · [Checklist host + client](QA-Playtest-Checklist-2026-12-08.md), dòng 19–20 · [Báo cáo lô D](QA-UI-Settings-Access-2026-12-08.md) |
| R1-10 | P2 | Prompt chỉ hiện "Hold" sau khi đã bắt đầu giữ | Hiện yêu cầu giữ ngay khi nhìn vào thiết bị | Chờ playtest | `4246c78f`, `01065c53`; fixture thấy prompt Hold trước khi nhấn trên hai peer. Còn kiểm trong chuỗi Factory → B2 tự nhiên · [Checklist host + client](QA-Playtest-Checklist-2026-12-08.md), dòng 26 · [Báo cáo QA](QA-Pass-PlayMode-2026-12-08.md), dòng 266 |

## 14. Vòng 1 — Backlog

| ID | Mức | Vấn đề | Cách giải | Trạng thái | Commit / bằng chứng / ghi chú |
| --- | --- | --- | --- | --- | --- |
| R1-B1 | P2 | D05 bản hai người vẫn dặn kiểm Logistics; câu "Sending…" gán cho operative ngay khi mới giữ nút | Chọn biến thể D05 theo nhánh còn mở; chỉ phát "Sending…" khi server xác nhận giữ xong | Chờ playtest | `4e95bee4` viết lại D05 dùng chung cho solo/co-op và bỏ “Sending…” khi mới giữ; lượt QA xác nhận yêu cầu ngoài tầm bị từ chối. Còn nghe D05 và kiểm cue khi truyền thật trong lượt hai người · [Checklist host + client](QA-Playtest-Checklist-2026-12-08.md), dòng 26–27 · [Báo cáo campaign](QA-NoiDung-Campaign-2026-12-08.md) · [Báo cáo QA](QA-Pass-PlayMode-2026-12-08.md) |
| R1-B2 | P2 | Radio Log không ghi D22–D23 | Xem D2-09 | Chờ playtest | `690b34fe`, `4e95bee4`; Journal ghi cue đã phát, fixture xác nhận trên hai peer. Còn đi hết D22–D23 và kiểm retry. Việc tự cập nhật khi trang Radio Log đang mở còn hunk bàn giao · [Checklist host + client](QA-Playtest-Checklist-2026-12-08.md), dòng 27 · [Báo cáo campaign](QA-NoiDung-Campaign-2026-12-08.md) |
| R1-B3 | P2 | FILE_06 và FILE_09 nói thẳng thông điệp với người đọc | Viết lại theo giọng người viết trong truyện, bỏ câu nói với người đọc | Xong | `4e95bee4`; viết lại hồ sơ theo thể loại và bỏ phần lời kết đã chỉ định. Suite nội dung 16/16 và các bộ campaign 51/51 · [Báo cáo campaign](QA-NoiDung-Campaign-2026-12-08.md) · [Báo cáo QA](QA-Pass-PlayMode-2026-12-08.md) |
| R1-B4 | P2 | Thoại operative gắn với vị trí trong đội, không gắn cá tính | Viết biến thể theo người nói, giữ ý của từng cue | Chờ playtest | `4e95bee4`; 21 cue operative có 84 biến thể tiếng Anh và CampaignRadioTests 4/4. Còn nghe biến thể đúng người nói và đúng thứ tự · [Checklist host + client](QA-Playtest-Checklist-2026-12-08.md), dòng 27 · [Báo cáo campaign](QA-NoiDung-Campaign-2026-12-08.md) |
| R1-B5 | P2 | Chấm waypoint Factory sát tracker biến mất ở ca host (test fail) | Tái hiện bằng test host, sửa điều kiện hiển thị, chạy lại cả ca host lẫn client | Xong | `ed7a5de9`, `3b7cec1b`; Hud Layout 57/57 và ca waypoint host 1/1, chấm Factory Power sai số 0,00 px tại ca tái hiện · [Báo cáo lô C](QA-UI-LoC-HUD-2026-12-08.md) · [Báo cáo QA](QA-Pass-PlayMode-2026-12-08.md) |
| R1-B6 | P2 | Zombie Factory chuyển sang Chase xuyên vách ở 19 m | Thêm kiểm tầm nhìn hoặc đường đi khi chuyển Idle sang Chase | Xong | `175df893`, [báo cáo](TechBatch1-2026-12-07.md): Idle chỉ chuyển Chase khi trong tầm và nhìn thấy; Play Mode: có tường vẫn Idle ở 12 m, gỡ tường thì Chase |
| R1-B7 | P2 | Clip ho ở mức nhiễm Critical/Sepsis để trống trên 4 prefab | Xem D4-05 | Chờ playtest | `87da2f62`, `9479358e`; bốn prefab có clip Critical/Sepsis, RPC phát theo vị trí. QA Audio 6/6; còn nghe và đổi vai trên hai peer · [Checklist host + client](QA-Playtest-Checklist-2026-12-08.md), dòng 33 · [Báo cáo âm thanh](QA-Audio-Cue-2026-12-08.md) |
| R1-B8 | P3 | Fallback chống softlock Tank đặt `factoryTankDefeated` như đã hạ | Thêm trạng thái hoặc telemetry riêng cho "bỏ qua" | Xong | `ee36b16e`, [báo cáo](TechBatch3-2026-12-07.md): `factoryTankSkipped` tách khỏi `factoryTankDefeated`, tiến độ dùng `FactoryTankResolved`; Play Mode host+client pass |

## 15. Cách cập nhật

- Khi một mục được sửa: đổi trạng thái, ghi commit (dạng `abc1234`) và test hoặc báo cáo, sửa bảng tổng ở mục 1, và thêm hồ sơ vào mục 3 nếu là P0 hoặc P1.
- Mục ở trạng thái Xong phải có ít nhất một commit tồn tại trong repo.
- Thêm phát hiện mới bằng ID mới, không sửa hai báo cáo audit gốc.

# Theo dõi tiến độ sửa lỗi audit QA (Claude × Codex)

Cập nhật lần cuối: 2026-12-07, mốc Git `456b6549`.

File này là bảng theo dõi sống cho hai báo cáo audit, mỗi phát hiện có đúng một dòng. Hai báo cáo gốc giữ nguyên làm hồ sơ lịch sử:

- [Vòng 1](QA-Audit-Claude-Codex-2026-12-04.md): top 10 (`R1-1`…`R1-10`) và backlog (`R1-B1`…`R1-B8`, đánh số theo thứ tự dòng trong mục 5 của báo cáo).
- [Vòng 2](QA-Audit-Toan-Dien-2026-12-04.md): điều kiện chặn G1–G4 và tám miền D1–D8.

Cột "Cách giải" lấy từ cột "Hướng sửa" của báo cáo gốc nếu có. Riêng backlog vòng 1 chưa có hướng sửa, nên cột này là đề xuất mới. Mọi cách giải ở đây chỉ là **đề xuất**: mục nào đổi gameplay, UI hay nội dung vẫn cần spec và được duyệt trước khi làm.

**Trạng thái:**

| Trạng thái | Nghĩa |
| --- | --- |
| Xong | Đã sửa, đã kiểm chứng, có commit |
| Đang làm | Có người đang làm nhưng chưa commit |
| Chờ duyệt | Đã có spec, đang chờ người dùng duyệt |
| Chờ người dùng | Cần chính người dùng làm hoặc quyết định |
| Mở | Chưa bắt đầu |
| Tranh chấp | Hai bên audit chưa thống nhất mức độ hoặc ý đồ thiết kế; cần đo hoặc quyết định trước |

## 1. Tổng quan tiến độ

Có 100 dòng. Bốn cặp là cùng một việc (D7-01 = G1, D8-01 = G2, R1-B2 = D2-09, R1-B7 = D4-05), nên còn **96 việc riêng**.

| Nhóm | Số việc | Xong | Chờ duyệt | Đang làm hoặc chờ người dùng | Còn mở hoặc tranh chấp |
| --- | --- | --- | --- | --- | --- |
| P0 | 1 | 1 | 0 | 0 | 0 |
| P1 (gồm P1/P2) | 18 | 7 | 0 | 2 | 9 |
| Điều kiện chặn G1–G4 | 4 | 0 | 0 | 2 | 2 |
| P2 | 55 | 11 | 0 | 2 | 42 |
| P3 | 18 | 9 | 0 | 2 | 7 |
| **Tổng** | **96** | **28 (≈ 29%)** | **0** | **8** | **60** |

- **Theo số việc:** xong khoảng 29%.
- **Theo mức nghiêm trọng:** lỗi duy nhất làm kẹt tiến trình (P0, D3-01) đã sửa và kiểm trên host lẫn client. Đã đóng 7/18 mục P1 (D1-01, D1-02, D1-03, D1-04, R1-1, R1-4, R1-5); R1-2 xong phần server; R1-3 xong phần giá trị 55 s. Chưa đóng được điều kiện chặn nào.

## 2. Thứ tự làm tiếp

Theo mục 16 của báo cáo vòng 2, cập nhật trạng thái:

1. ~~D3-01~~ xong. G1: người dùng chuyển repo sang private; một phiên khác đang gỡ các tham chiếu tới asset bên thứ ba (chưa commit).
2. Trước buổi bảo vệ: G2, D1-04 (log CSV của Director), D8-05.
3. Gameplay cốt lõi: ~~D1-01~~ xong, ~~D1-02~~ xong, ~~R1-1~~, ~~R1-4~~, ~~R1-5~~ xong (lô phiên co-op), ~~lô Director (D1-03, D1-04, D1-06, D1-07, D1-08)~~ xong, rồi lô UI (D7-03, D6-03, phần UI của R1-2, R1-4, D6-01) cần mockup, D3-02.
4. Ấn tượng đầu: D7-04, D2-01, productName (D3-08), mặc định đồ họa (D3-02), D7-05.
5. Nội dung: viết lại thoại theo mục 5.2 vòng 2, D2-04, D2-06.
6. Cân bằng (cần log ở bước 2): D1-05, D5-02, ~~D5-03~~ xong (tắt friendly fire), D5-05.
7. Polish: các mục P3.
8. Cuối cùng: build có build ID (G3), rồi playtest người thật trọn campaign (G4).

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

## 4. Điều kiện chặn

| ID | Mức | Vấn đề | Cách giải | Trạng thái | Commit / bằng chứng / ghi chú |
| --- | --- | --- | --- | --- | --- |
| G1 | Chặn | Repo từng công khai trong khi chứa model, hoạt ảnh, âm thanh của bên thứ ba chưa có quyền phát hành | Chuyển repo sang private; thay bộ nhân vật, súng và voice trước khi công khai hay demo ngoài; giữ hồ sơ nguồn gốc ngoài repo công khai | Chờ người dùng | 04/12 người dùng nói sẽ chuyển private, chưa kiểm lại. Một phiên khác đang gỡ tham chiếu khỏi báo cáo và hồ sơ nguồn (chưa commit) |
| G2 | Chặn | Khóa luận chương 4–7 và phụ lục còn nội dung mẫu; chưa mô tả AI Director/DDA; chưa ghi nguồn asset | Viết chương Director/DDA từ code (mục 4 vòng 2); thêm chương thực nghiệm; ghi nguồn asset; sao lưu bản nộp ngoài máy | Mở | Ngày 07/12, `GameThesisDoc` vẫn chưa được Git track, chương 4 và phụ lục B còn chữ mẫu, không chương nào nhắc Director |
| G3 | Chặn | Build demo không định danh được (không build ID, bundleVersion "0.1") | Build lại có ghi commit và protocol vào log; smoke test hai máy cùng gói | Mở | Làm cuối, sau các bản sửa gameplay |
| G4 | Chặn | Chưa có playtest người thật trọn campaign sau các thay đổi gần đây | Một người mới chơi host và client tới hết Factory, rồi trọn campaign | Chờ người dùng | Cần người chơi thật; làm sau G3 |

## 5. D1 — AI Director và DDA

| ID | Mức | Vấn đề | Cách giải | Trạng thái | Commit / bằng chứng / ghi chú |
| --- | --- | --- | --- | --- | --- |
| D1-01 | P1 | Crescendo của finale bị `Reset` xóa; Peak chỉ 15 giây rồi Relax 0 spawn giữa finale | Giữ request qua lần mở nhịp mới; thêm cửa sổ finale: hết Peak thì sang Combat, chỉ Relax khi Protection | Xong | `456b6549`; Edit Mode 10/10; Play Mode host và client pass; [FinaleCrescendo-2026-12-07.md](FinaleCrescendo-2026-12-07.md) |
| D1-02 | P1 | Người chết hoặc spectate vẫn được tính vào scaling common, special và Tank | Dùng chung một snapshot số người đang tham chiến | Xong | `e137bd56`; Edit Mode 13/13; Play Mode host và client pass; [CombatRoster-2026-12-07.md](CombatRoster-2026-12-07.md) |
| D1-03 | P1 | Ngưỡng 20 phát / 8 kill loại người hỗ trợ khỏi điểm đội | Điểm mặc định cho người thiếu dữ liệu; tính hiệu quả theo damage/phát | Xong | `3826b2b9`; người hỗ trợ có từ 20 s giao tranh tính điểm trung tính; công thức hiệu quả theo damage/phát để lại cho D1-05; Edit Mode; [DirectorBatch1-2026-12-07.md](DirectorBatch1-2026-12-07.md) |
| D1-04 | P1 | Không có trace DDA đầu–cuối; test Director đã bị xóa | Xuất `DirectorEvaluationRecord` ra CSV/JSON phía server; overlay debug; khôi phục test trọng yếu | Xong | `3826b2b9`; CSV `DirectorTrace/<runId>.csv` phía server, đã ghi trong Play Mode; không làm overlay; [DirectorBatch1-2026-12-07.md](DirectorBatch1-2026-12-07.md) |
| D1-05 | P1/P2 | DDA lệch về phía giảm: tăng tối đa khoảng 1,05–1,15, distress kéo xuống sàn | Chuẩn hóa ammo theo số phát cần để hạ; distress theo tỉ lệ thời gian; thêm đường hồi phục đi lên | Tranh chấp | Cần telemetry trận thật (D1-04) để phân xử |
| D1-06 | P2 | Giữ một người ở HP thấp có zombie nhắm sẽ giữ Relax vô thời hạn | Đặt thời gian Relax tối đa rồi spawn lại ở mức nhẹ | Xong | `3826b2b9`; Relax tối đa 45 s rồi BuildUp, cooldown bảo vệ 20 s; Play Mode: Relax 45,0 s; [DirectorBatch1-2026-12-07.md](DirectorBatch1-2026-12-07.md) |
| D1-07 | P2 | Rubber-banding trên Medium luôn ×1,5; warp không biết chương | Tắt ở Medium hoặc tăng dần có giới hạn; warp qua anchor của chương hiện tại | Xong | `3826b2b9`; Medium tắt rubber-banding; warp trong campaign qua anchor của chương; [DirectorBatch1-2026-12-07.md](DirectorBatch1-2026-12-07.md) |
| D1-08 | P2 | Bộ lọc OR cho common dùng anchor Finale ngoài Encounter, special dùng anchor Common | Tách điều kiện theo pha và loại địch | Xong | `3826b2b9`; tách loại anchor theo pha và loại địch, có fallback. Play Mode: ở khu xuất phát Factory, 6 anchor Special đều không hợp lệ nên special vẫn dùng fallback; cần thêm anchor Special (level design); [DirectorBatch1-2026-12-07.md](DirectorBatch1-2026-12-07.md) |
| D1-09 | P3 | Magic number ngoài policy; field legacy; telemetry cấp phát mỗi tick | Đưa hằng số vào policy asset; dùng pool | Xong | `3826b2b9` (pool), `ee36b16e` (policy, gỡ field UI cũ, sắp xếp chèn thay `List.Sort`), [báo cáo](TechBatch3-2026-12-07.md). Phép đo "0 byte" của `3826b2b9` sai vì bộ đếm GC luôn trả 0 trong Editor; đo lại bằng `AllocatingGCMemory` mới thấy `List.Sort` cấp phát |
## 6. D2 — Quest flow, lời thoại, text, hỗ trợ

| ID | Mức | Vấn đề | Cách giải | Trạng thái | Commit / bằng chứng / ghi chú |
| --- | --- | --- | --- | --- | --- |
| D2-01 | P2 | Hint đầu Factory bảo đi theo waypoint nhưng chưa dạy phím V | Dạy phím theo binding thật ngay lúc đáp | Tranh chấp | Claude P1, Codex P2; gộp chung với D7-04 |
| D2-02 | P2 | Reader khóa di chuyển, ngắm, bắn; không đóng khi trúng đòn | Hạ tờ giấy khi trúng đòn, giữ vị trí đọc; đưa summary lên đầu | Mở | |
| D2-03 | P2 | Radio lặp lại chỉ dẫn, kéo dài đúng lúc cần hành động | Bỏ câu xác nhận, giữ phản ứng và thông tin mới | Tranh chấp | Claude P1, Codex P2 |
| D2-04 | P2 | Đối đáp D22–D23 đến sau khi đã truyền xong | Dời lên lúc lấy kiện E-02 | Mở | |
| D2-05 | P2 | D21 bảo đi tới thang khi chức năng quét đích còn khóa | Mở quét đích ngay khi BRT xác nhận | Mở | |
| D2-06 | P2 | Lab bước 15 "Trace" thừa | Gộp bước 15 với 16 | Mở | |
| D2-07 | P2 | Bộ đếm hint reset sai, tầng 3 tự lộ đáp án ở giây 75, `[F]` ghi cứng | Chỉ đếm giờ khi đứng gần câu đố; tầng 3 bật bằng phím; tên phím động | Mở | |
| D2-08 | P2 | FILE_09 hé lộ kết cục ba nhân vật trước khi xác minh | Chỉ mở toàn văn sau khi xác minh | Mở | |
| D2-09 | P2 | Journal lưu câu tiêu đề Canon thay vì cue đã phát; không lưu D22–D23 | Ghi đúng các cue đã phát | Mở | Trùng R1-B2 |
| D2-10 | P3 | Hai lần giữ phím ở cùng hộp điện Northbridge; mask B2 có thể lệch giữa hai peer | Gộp thao tác; đồng bộ panel | Mở | |
| D2-11 | P3 | FILE_20 lộ mã biên tập; 21 hồ sơ dài như nhau, nhiều câu răn | Độ dài theo thể loại; bỏ câu răn | Mở | |

## 7. D3 — UI, vật phẩm, map

| ID | Mức | Vấn đề | Cách giải | Trạng thái | Commit / bằng chứng / ghi chú |
| --- | --- | --- | --- | --- | --- |
| D3-01 | P0 | Radio cuối Factory nằm ngoài vùng chuẩn bị nên Factory bị kẹt | Dời box vùng chuẩn bị tới radio; test cấu hình cho cả ba encounter | Xong | `d183ac89`; test 3/3; Play Mode host và client pass (mục 3) |
| D3-02 | P1/P2 | Bản standalone mặc định Very Low; Settings thiếu độ phân giải, cửa sổ, FOV, độ sáng | Đặt mặc định Medium/High; thêm các control còn thiếu | Tranh chấp | Đổi UI Settings cần mockup và duyệt |
| D3-03 | P2 | Cầu chì và hộp chứng cứ vẫn nằm trên map sau khi nhặt | Ẩn/hiện theo trạng thái key item do server phát | Đang làm | Phần ẩn xong (`ee36b16e`, [báo cáo](TechBatch3-2026-12-07.md)): vali Factory, cầu chì, vali Lab ẩn trên mọi peer, hiện lại khi khôi phục checkpoint; Play Mode host+client pass. Còn hiện cầu chì trong tủ Northbridge (qa-content, chờ chọn asset) |
| D3-04 | P2 | Cụm vũ khí/túi đồ chiếm khoảng 1/3 bề ngang màn hình | Thu gọn; chỉ hiện đạn dự trữ khi cần | Mở | Cần mockup |
| D3-05 | P2 | Màu và cỡ chữ lệch quy tắc dự án | Gợi ý dùng trắng/xám trên plate 9-slice; gom về 3 bậc cỡ chữ | Mở | Cần mockup |
| D3-06 | P2 | Gamepad chỉ có Move, Look, Fire; focus mất sau khi đóng popup | Bổ sung binding nếu cam kết tay cầm; khôi phục focus | Mở | Cần chốt có hỗ trợ tay cầm hay không. 07/12: người dùng chốt chỉ hỗ trợ bàn phím và chuột. Còn phần khôi phục focus sau khi đóng popup |
| D3-07 | P3 | Độ nhạy hiện 0,1 do migration nhân sai | Chỉ migrate khi key cũ do build cũ ghi | Xong | `175df893`, [báo cáo](TechBatch1-2026-12-07.md): migrate theo hai đoạn (0,1–2 → 0,1–0,35; 2–10 → 0,35–2), xóa key cũ. Nguyên nhân khác audit: build hiện tại không ghi key cũ |
| D3-08 | P3 | Tiêu đề cửa sổ "FPS"; màu cũ còn serialized; Enter click hai lần; host rời lobby không hỏi | productName "Outbreak Protocol" kèm migrate đường dẫn save; dọn token màu; hỏi xác nhận khi host rời | Đang làm | Phần lobby xong (`7763f60d`): host có đồng đội phải xác nhận khi rời (ConfirmDialog.prefab). Còn productName kèm migrate save, dọn token màu, Enter click hai lần (lô E). Chưa playtest |

## 8. D4 — Hoạt ảnh, camera, âm thanh

| ID | Mức | Vấn đề | Cách giải | Trạng thái | Commit / bằng chứng / ghi chú |
| --- | --- | --- | --- | --- | --- |
| D4-01 | P2 | Trên peer, Tank có thể phát lại động tác lấy đà sau impact | Khởi tạo đúng pha khi nhận state | Xong | `1c62ebe7`, [báo cáo](TechBatch2-2026-12-07.md): client nhận muộn vào `Slam` đúng thời điểm đã trôi qua, không phát tiếng lấy đà. Chưa thử với jitter mạng thật |
| D4-02 | P2 | Spectator để hai AudioListener cùng bật; camera không tránh tường | Chuyển listener theo camera; SphereCast; cho xem người gục | Xong | `175df893`, [báo cáo](TechBatch1-2026-12-07.md): một listener, camera dừng trước tường, xem được người gục; Play Mode chưa kiểm cảnh xem người gục |
| D4-03 | P2 | Flash và tracer của người khác dùng socket góc nhìn thứ nhất; Warden thiếu hoạt ảnh bắn | Dùng socket góc nhìn thứ ba; thêm Fire theo mẫu Bucky | Xong | `1c62ebe7`, [báo cáo](TechBatch2-2026-12-07.md): flash và tracer của người khác ra từ `MuzzlePoint` súng góc nhìn thứ ba (lệch 0,000 m, trước là 0,403 m); Warden có trigger `Fire`. Chưa xem chuyển động bắn bằng mắt |
| D4-04 | P2 | Screamer và Infector dùng chung clip; client không nhận báo sớm của Infector | Mỗi special một bộ clip; đồng bộ cue | Mở | |
| D4-05 | P2 | Tiếng ho phát 2D trên bus UI, clip ho còn trống | Phát 3D tại vị trí lấy từ RPC; gắn clip ho | Mở | Trùng R1-B7. 07/12: người dùng chọn chờ clip ho có license; slot clip đang trống trên cả 4 prefab. Phần phát 3D để làm cùng lúc gắn clip |
| D4-06 | P2 | Radio chỉ có phụ đề, không có tiếng | Phát squelch radio mỗi khi có caption | Mở | 07/12: chờ clip squelch có license. `dialogueAudio` chưa đi qua mixer (làm cùng lúc gắn clip) |
| D4-07 | P2 | Cảnh insertion không có tiếng rotor và tiếng cửa | Gắn cue theo timeline của cảnh | Mở | Task `helicopter-rappel-sequence` đang sửa chuyển động cảnh này nhưng không gồm âm thanh |
| D4-08 | P3 | Tốc độ quay bằng gamepad phụ thuộc FPS | Nhân theo thời gian | Xong | `175df893`, [báo cáo](TechBatch1-2026-12-07.md): stick nhân theo thời gian, giữ cảm giác 60 FPS |
| D4-09 | P3 | Sepsis tick dùng cue giống khi bị đánh | Tách cue cho Sepsis | Xong | `175df893`, [báo cáo](TechBatch1-2026-12-07.md): `DamageType.Infection`, flash 0,08, không rung camera, không tiếng rên |
| D4-10 | P3 | Hitmarker không tiếng; một impact cho mọi súng; bước chân không theo bề mặt | Bổ sung theo thứ tự: hit-tick, ambience theo chương, limiter | Mở | 07/12: chờ clip hit-tick có license |
| D4-11 | P3 | Client vào muộn có thể thấy hoạt ảnh chết phát lại | Nhảy thẳng tới khung cuối Death | Xong | `175df893`, [báo cáo](TechBatch1-2026-12-07.md): client vào muộn nhảy thẳng tới khung cuối Death, không phát tiếng; chưa thử với client vào muộn thật |

## 9. D5 — Chiến đấu và sinh tồn

| ID | Mức | Vấn đề | Cách giải | Trạng thái | Commit / bằng chứng / ghi chú |
| --- | --- | --- | --- | --- | --- |
| D5-01 | P2 | Trận mới chỉ có Vandal và Classic; bốn súng còn lại không xuất hiện | Chốt phạm vi loadout; nâng P1 nếu demo cam kết sáu súng | Tranh chấp | Cần người dùng chốt phạm vi. 07/12: người dùng chốt đủ 6 súng. Cả 6 đã có dữ liệu bắn và recoil; scene chưa có pickup súng. Còn chờ chốt lượng đạn |
| D5-02 | P2 | Đạn để hạ Tank Factory rất sát (89–120 viên mỗi người, mang tối đa 100) | Cân lại theo telemetry; đặt thùng đạn trong arena | Tranh chấp | Cần telemetry Factory 1–4 người |
| D5-03 | P2 | Friendly fire full damage, có hitmarker, trừ bleedout người gục | Chốt chính sách; nếu giữ thì ×0,1, bỏ hitmarker, miễn cho người gục | Xong | `1c62ebe7`, [báo cáo](TechBatch2-2026-12-07.md): tắt hẳn friendly fire, kể cả tự gây sát thương; máu và hạn gục giữ nguyên, không có hitmarker. Play Mode: bắn, lựu đạn, người gục đều không trừ; zombie vẫn trừ |
| D5-04 | P2 | Đội 3 người ít thùng đạn nhất; kho dự phòng không có đạn | Thêm thùng cho đội 3; kho dự phòng có đạn; nạp cho súng chính | Mở | |
| D5-05 | P2 | Frag không hạ được zombie đầy máu khi đội từ 2 người | Chốt vai trò frag; nhân theo hệ số HP | Mở | |
| D5-06 | P2 | Cơ chế nhiễm hầu như không tạo áp lực | Đo áp lực nhiễm, rồi chỉnh liều và số antidote | Mở | |
| D5-07 | P2 | Co-op không có chỉ hướng sát thương; người gục không có tín hiệu | Đo khả năng định hướng ở co-op trước khi đổi HUD | Mở | |
| D5-08 | P2 | Zombie mất đường tiếp cận ở gờ cao và đường đứt | Sửa các điểm tái hiện được | Mở | |
| D5-09 | P3 | Trường spread trong WeaponData không được dùng | Ẩn trường hoặc ghi rõ | Xong | `175df893`, [báo cáo](TechBatch1-2026-12-07.md): tooltip ghi rõ là giá trị dự phòng |

## 10. D6 — Netcode, kỹ thuật, build

| ID | Mức | Vấn đề | Cách giải | Trạng thái | Commit / bằng chứng / ghi chú |
| --- | --- | --- | --- | --- | --- |
| D6-01 | P2 | Ghi checkpoint lỗi chỉ hiện trong log | Hiện mốc đã lưu, cho thử lại | Đang làm | Phần server xong (`0f624f62`): bắt lỗi validate để không kẹt chuyển pha. Phần UI xong (`7763f60d`): toast mốc đã lưu khi lỗi, nút Retry save trong menu Pause. Chờ qa-content gọi `CampaignSaveNotice` từ server, rồi playtest |
| D6-02 | P2 | Build QA không có định danh commit | Ghi build ID và protocol vào log | Tranh chấp | Chưa thống nhất có gây Overflow hay không; làm cùng G3 |
| D6-03 | P2 | Host thoát thì client chờ reconnect 30 giây không có UI | Thống nhất một đường thoát chủ động | Đang làm | Khảo sát 07/12: thời gian chờ thực tế 60 s, không phải 30; "Leave match" đã báo client đúng, chỉ đóng cửa sổ host mới bị chờ. Mã xong (`7763f60d`): overlay đếm ngược reconnect kèm Esc về menu, popup menu ghi lý do, host đóng cửa sổ báo HostEndedSession rồi mới thoát. Còn Play Mode và build standalone |
| D6-04 | P2 | Thiếu test parser kết nối, pickup ledger, party gate, quyền RPC | Bổ sung ca biên; lưu XML | Xong | `1c62ebe7`, [báo cáo](TechBatch2-2026-12-07.md): thêm test Edit Mode cho parser kết nối (15), party gate (12), pickup ledger (8), quyền RPC (5) |
| D6-05 | P3 | Hai RPC để quyền gọi Everyone; ba RPC lobby không kiểm pha | `InvokePermission.Server`; thêm guard pha | Xong | `175df893`, [báo cáo](TechBatch1-2026-12-07.md): hai RPC feedback chỉ server gọi; ba RPC lobby bỏ qua ngoài trạng thái Lobby |
| D6-06 | P3 | Hai fixture đã xóa vẫn trong danh sách prefab mạng | Gỡ các mục treo | Xong | `175df893`, [báo cáo](TechBatch1-2026-12-07.md): gỡ hai mục treo; 19 mục còn lại đều hợp lệ |
| D6-07 | P3 | Nội suy người chơi chờ nạp lại buffer khi cạn | Chỉnh đệm theo số đo | Xong | `1c62ebe7`, [báo cáo](TechBatch2-2026-12-07.md): hết snapshot thì giữ tư thế cuối, chạy tiếp ngay khi có snapshot mới. Chỉ kiểm bằng Edit Mode, chưa đo với mạng thật |
| D6-08 | P3 | LINQ và cấp phát trong pha campaign; code Factory cũ đã chết | Cache danh sách; dọn nhánh cũ sau khi xác minh | Đang làm | `1c62ebe7`, [báo cáo](TechBatch2-2026-12-07.md): phần cấp phát xong (vòng đếm thay LINQ, dùng lại list). Còn dọn code Factory cũ |
| D6-09 | P3 | Mỗi nấc kéo thanh độ nhạy ghi PlayerPrefs | Chỉ ghi khi kéo xong | Xong | `175df893`, [báo cáo](TechBatch1-2026-12-07.md): lúc kéo chỉ áp dụng; ghi khi đóng Settings và khi thoát |

## 11. D7 — Front-end, bản sắc, art

| ID | Mức | Vấn đề | Cách giải | Trạng thái | Commit / bằng chứng / ghi chú |
| --- | --- | --- | --- | --- | --- |
| D7-01 | G1 | Xem G1 | Xem G1 | Chờ người dùng | Trùng G1 |
| D7-02 | P1 | Không hiện credit bắt buộc; một số model giấy phép NC hoặc không có file nguồn | Màn Credits sinh từ các file SOURCE; bổ sung hồ sơ quyền | Mở | Một phiên khác đang xóa vài file SOURCE.md trong `Assets/FPS/Features/Audio` (chưa commit); cần đối chiếu trước khi làm |
| D7-03 | P1 | Màn thua của host là ngõ cụt, Esc bị chặn | Thêm End session có xác nhận | Đang làm | Mã xong (`7763f60d`): host thua có Retry và End session (đỏ, Esc), luôn hỏi lại; host thắng End session, hỏi khi còn đồng đội; client chỉ Return to menu. Edit Mode pass. Còn Play Mode host+client và ảnh 1080p/4K. Báo cáo `QA-UI-LoA-2026-12-08.md` |
| D7-04 | P1 | Không có lớp dạy điều khiển | Thẻ phím theo binding thật trong 60 giây đầu Factory; xem lại trong Journal | Mở | Cần mockup |
| D7-05 | P2 | Menu không có premise, không nói "1–4 người, solo được" | Thêm một dòng premise và "1–4 players" | Tranh chấp | Nâng P1 nếu người mới không tự Deploy solo được |
| D7-06 | P2 | Bốn operator chỉ có codename; độ khó không mô tả | Thêm ảnh và một dòng mô tả; sửa GDD cho khớp | Mở | |
| D7-07 | P2 | Tên súng hiển thị trùng tên thương mại; icon phụ thuộc tên | Đổi tên hiển thị; nối icon bằng asset | Mở | Làm cùng G1 |
| D7-08 | P2 | Loading dùng nền B2 trước Factory; biển tên Asylum lệch HUD | Đồng bộ nền, briefing và biển tên | Mở | Commit `cacbfe7d` (phiên khác) đã tạo ảnh nền loading Factory trong `output/`, chưa gắn vào game |
| D7-09 | P2 | Debrief không bàn giao truyện; muốn chơi lại phải lập phòng mới | Thêm 2–3 dòng epilogue theo Canon; "Return to lobby" | Mở | |
| D7-10 | P2 | Art direction trộn nhiều nguồn | Khi thay nhân vật cho G1, chọn bộ cùng phong cách với prop | Mở | Làm cùng G1 |
| D7-11 | P3 | Lời giải cố định, ít giá trị chơi lại | Hiện danh sách hồ sơ còn thiếu theo chương | Mở | |

## 12. D8 — Khóa luận so với code

| ID | Mức | Vấn đề | Cách giải | Trạng thái | Commit / bằng chứng / ghi chú |
| --- | --- | --- | --- | --- | --- |
| D8-01 | G2 | Chương 4–7 và phụ lục còn nội dung mẫu | Hoàn thiện bản nộp | Mở | Trùng G2 |
| D8-02 | P1 | Thiếu phần đóng góp Director/DDA | Mô tả năm pha, input thực tế (kể cả 0/0/999), Protection, công thức | Mở | |
| D8-03 | P1 | GDD lệch evaluator; dải ±15% chỉ là dải đích | Ghi đúng công thức, biên tier và distress | Tranh chấp | |
| D8-04 | P1 | Chưa có thí nghiệm DDA với người chơi | So m thích nghi với m cố định = 1, đảo thứ tự giữa các đội, báo cáo mô tả kèm khoảng tin cậy | Tranh chấp | Cần D1-04 trước |
| D8-05 | P1 | Chương 3 khai sai camera, rig và post-processing | Sửa thành camera tự viết, PP chỉ ở menu, bỏ Animation Rigging | Mở | Ngày 07/12, `3_Cong_nghe.tex` vẫn mô tả Cinemachine |
| D8-06 | P2 | Không tái lập được benchmark | Gắn số đo với build và fixture | Mở | |
| D8-07 | P2 | Không có regression test Director | Khôi phục các ca trọng yếu, lưu XML | Xong | `ee36b16e`, [báo cáo](TechBatch3-2026-12-07.md): khôi phục `DirectorPressureTests` (26), `AdaptivePacingTests` (21), `AdaptiveEvidenceTests` (18), `AdaptiveTelemetryTests` (8), thêm `DirectorPolicyAssetTests` (18); cùng `DirectorFinaleCrescendoTests`, `CombatRosterTests`, `DirectorBatchTests` |
| D8-08 | P2 | Thiếu kiến trúc mạng thật | Thêm sơ đồ server-authoritative, UGS, tối đa 4 người | Mở | |
| D8-09 | P2 | Thư mục khóa luận và `Reports/FINAL` không nằm trong Git | Sao lưu bản nộp và gói bằng chứng có manifest | Chờ người dùng | Người dùng quyết nơi sao lưu |
| D8-10 | P3 | Viết tắt và tham khảo còn mẫu; L4D2 chưa cite Booth 2009 | Dọn bib | Mở | |

## 13. Vòng 1 — Top 10

| ID | Mức | Vấn đề | Cách giải | Trạng thái | Commit / bằng chứng / ghi chú |
| --- | --- | --- | --- | --- | --- |
| R1-1 | P1 | Người vào muộn bị Spectating, rồi không được ghi hồ sơ; có thể chặn Northbridge ở P046 | Dùng roster đang tham chiến cho quyền ghi hồ sơ và thống kê, giữ kiểm tầm với phía server | Xong | `0f624f62`; Play Mode host và client pass; [SessionFlowBatch1-2026-12-07.md](SessionFlowBatch1-2026-12-07.md) |
| R1-2 | P1 | Xác minh danh tính hết hạn trước khi lưu thì checkpoint ghi owner rỗng | Xác minh lại trước khi lưu; báo slot nào chưa khôi phục được | Đang làm | Phần server xong (`0f624f62`): giữ owner đã xác minh, log slot không khớp. Phần UI xong (`7763f60d`): toast số slot chưa khôi phục; chờ qa-content gọi từ server. Audit sai ở chỗ "hết hạn": xác minh chỉ chạy một lần |
| R1-3 | P1 | Cao trào Factory và B2 chỉ là đồng hồ đếm giờ; mốc 55 giây ghi cứng | Cho vị trí và việc chia vai tạo lợi thế thật; đưa mốc 55 giây vào settings | Đang làm | `1c62ebe7`, [báo cáo](TechBatch2-2026-12-07.md): mốc 55 s thành `CampaignSettings.labEvidenceTransmitSeconds`. Còn thiết kế cao trào, cần người dùng duyệt |
| R1-4 | P1 | Một client chậm xác nhận relocate quá 26 giây làm cả đội Failed | Báo peer nào đang được chờ; cho peer chậm spectate hoặc vào sau | Xong | `0f624f62`; Play Mode host và client pass (client được miễn sau 26,8 s, đội không Failed); [SessionFlowBatch1-2026-12-07.md](SessionFlowBatch1-2026-12-07.md) |
| R1-5 | P1 | Hết giờ boarding, người sống ngoài vùng không được dịch chuyển | Luôn có lối đi bộ để nhập đội, hoặc relocate người ở lại kèm chỉ đường | Xong | `0f624f62`; Play Mode host và client pass; [SessionFlowBatch1-2026-12-07.md](SessionFlowBatch1-2026-12-07.md) |
| R1-6 | P2 | Giữ F ngoài vùng chuẩn bị bị hủy im lặng | Kiểm vùng ngay khi bắt đầu giữ và báo lý do | Xong | `63281d51`, `c430234e`; test 6/6; [PrepAreaHold-2026-12-05.md](PrepAreaHold-2026-12-05.md) |
| R1-7 | P2 | Giải đố thực chất là so chuỗi; đáp án lộ ở mô tả và nhãn | Yêu cầu đối chiếu hai nguồn ở bước điều tra; bỏ chỗ lặp đáp án | Mở | Đổi nội dung câu đố cần duyệt |
| R1-8 | P2 | Đòn vung tay của Tank không kiểm vật cản | Linecast che chắn tại thời điểm đòn trúng | Xong | `175df893`, [báo cáo](TechBatch1-2026-12-07.md): đòn vung tay chỉ trúng người Tank nhìn thấy; Play Mode: có tường giữ 100 HP, gỡ tường còn 46 |
| R1-9 | P2 | Không đổi được phím di chuyển; không có tùy chọn giảm chuyển động, FOV, colorblind | Rebind di chuyển, tùy chọn giảm chuyển động và FOV; action riêng cho reader | Mở | Một phần trùng D3-02 (FOV) và D3-06 |
| R1-10 | P2 | Prompt chỉ hiện "Hold" sau khi đã bắt đầu giữ | Hiện yêu cầu giữ ngay khi nhìn vào thiết bị | Mở | |

## 14. Vòng 1 — Backlog

| ID | Mức | Vấn đề | Cách giải | Trạng thái | Commit / bằng chứng / ghi chú |
| --- | --- | --- | --- | --- | --- |
| R1-B1 | P2 | D05 bản hai người vẫn dặn kiểm Logistics; câu "Sending…" gán cho operative ngay khi mới giữ nút | Chọn biến thể D05 theo nhánh còn mở; chỉ phát "Sending…" khi server xác nhận giữ xong | Mở | Đề xuất mới |
| R1-B2 | P2 | Radio Log không ghi D22–D23 | Xem D2-09 | Mở | Trùng D2-09 |
| R1-B3 | P2 | FILE_06 và FILE_09 nói thẳng thông điệp với người đọc | Viết lại theo giọng người viết trong truyện, bỏ câu nói với người đọc | Mở | Đề xuất mới; đổi nội dung cần duyệt |
| R1-B4 | P2 | Thoại operative gắn với vị trí trong đội, không gắn cá tính | Viết biến thể theo người nói, giữ ý của từng cue | Mở | Đề xuất mới; gần mục 5.2 #4 của vòng 2 |
| R1-B5 | P2 | Chấm waypoint Factory sát tracker biến mất ở ca host (test fail) | Tái hiện bằng test host, sửa điều kiện hiển thị, chạy lại cả ca host lẫn client | Mở | Đề xuất mới |
| R1-B6 | P2 | Zombie Factory chuyển sang Chase xuyên vách ở 19 m | Thêm kiểm tầm nhìn hoặc đường đi khi chuyển Idle sang Chase | Xong | `175df893`, [báo cáo](TechBatch1-2026-12-07.md): Idle chỉ chuyển Chase khi trong tầm và nhìn thấy; Play Mode: có tường vẫn Idle ở 12 m, gỡ tường thì Chase |
| R1-B7 | P2 | Clip ho ở mức nhiễm Critical/Sepsis để trống trên 4 prefab | Xem D4-05 | Mở | Trùng D4-05 |
| R1-B8 | P3 | Fallback chống softlock Tank đặt `factoryTankDefeated` như đã hạ | Thêm trạng thái hoặc telemetry riêng cho "bỏ qua" | Xong | `ee36b16e`, [báo cáo](TechBatch3-2026-12-07.md): `factoryTankSkipped` tách khỏi `factoryTankDefeated`, tiến độ dùng `FactoryTankResolved`; Play Mode host+client pass |

## 15. Cách cập nhật

- Khi một mục được sửa: đổi trạng thái, ghi commit (dạng `abc1234`) và test hoặc báo cáo, sửa bảng tổng ở mục 1, và thêm hồ sơ vào mục 3 nếu là P0 hoặc P1.
- Mục ở trạng thái Xong phải có ít nhất một commit tồn tại trong repo.
- Thêm phát hiện mới bằng ID mới, không sửa hai báo cáo audit gốc.

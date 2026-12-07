# Lô sửa AI Director (QA D1-03, D1-04, D1-06, D1-07, D1-08, D1-09, D8-07) — 2026-12-07

## Kết quả

| Mục | Trước khi sửa | Sau khi sửa | Kiểm bằng |
| --- | --- | --- | --- |
| D1-03 (P1) | Người chưa đủ 20 phát bắn và 8 kill bị loại khỏi điểm đội. | Người hỗ trợ đã giao tranh từ 20 s được tính điểm trung tính (0,5). Phải có ít nhất một người có đủ bằng chứng; người hỗ trợ không tự tạo bằng chứng. | Edit Mode |
| D1-04 (P1) | Không có trace DDA. Sự kiện `EvaluationCompleted` không có ai nghe. | Server ghi CSV mỗi lần đánh giá vào `persistentDataPath/DirectorTrace/<runId>.csv`, mỗi người một dòng, số thập phân dùng dấu chấm. | Edit Mode và Play Mode |
| D1-06 (P2) | Một người giữ HP thấp, có sát thương liên tục, làm Director đứng ở Relax mãi (0 spawn). | Relax kéo dài tối đa 45 s, sau đó sang BuildUp (×0,5, hoặc Combat khi đang trong finale). Trong 20 s tiếp theo bỏ qua bảo vệ do HP thấp hoặc intensity cao; có người gục thì vẫn bảo vệ. | Edit Mode và Play Mode |
| D1-07 (P2) | Medium bật rubber-banding (tăng tốc ×1,5). Warp không biết chương. | `MediumSmartProfile.asset` tắt rubber-banding. Trong campaign, warp chỉ tới anchor của chương hiện tại. | Edit Mode (asset); warp kiểm bằng đọc code |
| D1-08 (P2) | Common dùng anchor Finale ngoài Encounter; special dùng anchor Common. | Special xin anchor Special; common xin Common, và thêm Horde/Finale chỉ trong Encounter. Không có anchor hợp lệ thì quay về cách chọn cũ. | Edit Mode và Play Mode |
| D1-09 (P3, một phần) | Mỗi tick telemetry cấp phát dictionary và accumulator mới. Rubber-banding cấp phát một list mỗi 2 s. | Dùng pool cho cả hai. Sau warm-up, gom và đóng telemetry không cấp phát byte nào. | Edit Mode |
| D8-07 (P2, một phần) | Thiếu regression test cho Director. | Thêm 16 test cho các mục trên. | — |

## Thay đổi

[CODE]

- `AdaptiveDifficultyDomain.cs`:
  - `DirectorPolicy` thêm `MaxRelaxSeconds` (45) và `ProtectionCooldownSeconds` (20). Giá trị 0 nghĩa là tắt.
  - `DirectorStateMachine` thêm cap cho Relax và cooldown. `ShouldProtectTeam` xét "vừa có người gục" trước, rồi tới cooldown.
  - `DynamicDifficultyPolicy` thêm `MinimumExposureSeconds` (20). `Evaluate` thêm điểm trung tính cho người hỗ trợ.
- `AdaptiveDirectorPolicyAsset.cs` và `AdaptiveDifficultyPolicyAsset.cs` có field mới, mặc định giống code. Asset hiện có không bị sửa; Unity dùng giá trị mặc định cho field mới.
- File mới `DirectorEvaluationCsv.cs` (thuần C#) và `AIDirector.Trace.cs`. Bộ ghi trace chỉ đăng ký khi là server. Nếu lỗi IO thì ghi log một lần rồi tắt trace, không ảnh hưởng trận.
- `DirectorSpawnService.cs`: thêm `ResolveAnchorTypes` và `TryGetCampaignSpawnPosition`. Spawn common (`ZombieFactory`) và special (`AIDirector`) thử loại anchor chính xác trước, rồi mới quay về cách chọn cũ.
- `RubberBandingSystem.cs`: warp trong campaign dùng anchor của chương; list dùng lại. `MediumSmartProfile.asset`: `enableRubberBanding: 0`.
- `ServerTelemetryAggregator.cs`: thay `SortedDictionary` bằng danh sách tick đã sắp xếp cộng với pool. `SortedDictionary` cấp phát mỗi lần thêm phần tử và mỗi lần duyệt.
- Asmdef test `FPS.Director.Tests.Editor` thêm `Unity.Netcode.Runtime` để test được bộ gom telemetry.

## Kiểm chứng

### Edit Mode

[TEST] `FPS.Tests.DirectorBatchTests`: 16/16 pass.

- **D1-03:** điểm đội giảm khi thêm người hỗ trợ có 30 s giao tranh. Người dưới 20 s vẫn bị bỏ qua. Chỉ có người hỗ trợ thì không có bằng chứng.
- **D1-06:** giữ bảo vệ suốt 120 s, Director rời Relax ở khoảng 45 s, rồi trong 20 s sau không quay lại Relax, có spawn (×0,5) và không bảo vệ. Có người gục trong cooldown thì vào Relax ngay.
- **D1-04:**
  - Mỗi người một dòng, số cột khớp header.
  - Locale vi-VN vẫn ghi `0.5`.
  - Không có mẫu nào vẫn ghi một dòng, kèm lý do `insufficient-evidence`.
  - Tên file được làm sạch.
- **D1-08:** bảng bốn tổ hợp (Encounter hay không, special hay common).
- **D1-07:** asset Medium có `enableRubberBanding = false`.
- **D1-09:**
  - Thứ tự đóng tick đúng (ghi tick 5 trước tick 3 vẫn ra 3, rồi 5).
  - Accumulator lấy lại từ pool bắt đầu từ 0.
  - Sau warm-up, 300 tick cấp phát 0 byte.

Các test cũ vẫn pass: `DirectorFinaleCrescendoTests` 10/10, `CombatRosterTests` 13/13.

### Play Mode host và client (Factory)

[PLAYTEST] Host chạy trong Editor, client là bản build `Builds/CampaignPeer/FPS.exe`. Script kiểm tạm, xóa sau khi chạy. Lượt cuối **Passed** (151 s).

- **D1-08:**
  - Factory có 58 anchor, 6 anchor có cờ Special.
  - Tại khu xuất phát, cả 6 anchor Special đều không hợp lệ: gần người chơi, hoặc zone không cho spawn.
  - Vì vậy 40/40 lần tra cứu chính xác cho special đều không ra vị trí, và đường special của Director dùng fallback cả 40/40 lần.
  - 40/40 vị trí common đều nằm trên anchor Common.
- **D1-06:**
  - Host bị giữ ở 15% HP và nhận sát thương nhỏ mỗi 0,5 s. Director vào Relax với lý do Protection.
  - Relax kéo dài **45,0 s** giờ game, sau đó sang BuildUp (×0,5, không bảo vệ, spawn không bị chặn).
  - Trong 15 s sau đó không quay lại Relax. Director lên Combat và có 4 zombie sống.
- **D1-04:** file `DirectorTrace/<runId>.csv` có header và một dòng cho lần đánh giá lúc vào Relax:
  `…,Protection,Relax,1,1,1,0.5,0,0,0,1,insufficient-evidence,1,0,0,0,0,0,0,0,0.1358,0,0`
  Dòng này cho thấy chưa ai bắn nên DDA giữ nguyên ×1.

Lượt đầu không tính: script đòi mọi vị trí special phải nằm trên anchor Special. Nhưng spec cho phép fallback khi không có anchor hợp lệ, nên assertion đó sai. Script được sửa để kiểm riêng phần tra cứu chính xác và đếm số lần fallback.

Sau lượt chạy, GameScene sạch (`isDirty: false`), không còn tiến trình client. File checkpoint đã được khôi phục.

## Ghi chú và giới hạn

- **D1-08 chưa có tác dụng thực tế ở Factory.** [PLAYTEST] Tại khu xuất phát, không anchor Special nào hợp lệ, nên special vẫn spawn ở anchor Common qua fallback. Logic đã tách đúng. Muốn special xuất hiện ở anchor Special thì Factory cần thêm anchor Special ở vị trí hợp lệ. Đây là việc level design, phải sửa scene và cần duyệt riêng. Chưa đo ở Northbridge (4 anchor chỉ Special, 8 anchor Common|Special) và Lab (16 anchor Common|Special).
- **D1-03:** người hỗ trợ chỉ được tính khi có ít nhất một người đủ bằng chứng. Nếu cả đội đều không đủ bằng chứng thì giữ hành vi cũ (không cập nhật), để hệ số không trôi về 1 chỉ vì chưa ai giết được. Spec không nói rõ trường hợp này.
- **D1-04:** lượt Play Mode chỉ ghi một dòng cho host. Bộ metrics chỉ tạo mẫu cho người đã có telemetry trong cửa sổ, và client chưa bắn hay nhận sát thương.
- **D1-06:** cap đếm bằng giờ game (`Time.deltaTime`), còn cooldown đếm bằng giờ server. Khi FPS thấp hai đồng hồ lệch nhau; vấn đề này có từ trước, đã ghi ở báo cáo D1-01.
- **D1-07:** warp trong campaign chưa có test riêng. Trên Medium, warp chỉ chạy nếu profile khác bật rubber-banding.
- **Còn mở trong D1-09:** đưa magic number vào policy, gỡ các field legacy.
- **D1-05 (cân bằng DDA, đang tranh chấp)** giờ có dữ liệu để phân xử, nhưng cần chơi thật để có trace.

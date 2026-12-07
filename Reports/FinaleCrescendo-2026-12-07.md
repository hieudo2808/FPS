# Sửa cao trào finale của AI Director (QA D1-01) — 2026-12-07

## Kết quả

Finale của cả ba chương giờ mở bằng Peak. Nếu không có Protection, Director không còn rơi vào Relax 0 spawn giữa finale. Protection, tức bảo vệ người sắp chết, vẫn được ưu tiên như thiết kế cũ.

| Chương | Thời lượng finale | Trước khi sửa | Sau khi sửa (không Protection) |
| --- | --- | --- | --- |
| Factory | 60 s | Calm 3 s → BuildUp 15 s → Combat | Peak 0–15 s → Combat 15–60 s |
| Asylum | 35 s | Calm 3 s → BuildUp 15 s → Combat | Peak 0–15 s → Combat 15–35 s |
| Lab | 90 s | Calm 3 s → BuildUp 15 s → Combat 60 s → Peak | Peak 0–15 s → Combat 15–75 s → Peak 75–90 s |

Hệ số spawn theo pha (không đổi): Calm ×0,05, BuildUp ×0,5, Combat ×1, Peak ×1,5, Relax ×0.

## Nguyên nhân

[CODE] Chuỗi lời gọi trước khi sửa:

1. Vào Preparing, `CampaignMissionController.SetPhase` gọi `AIDirector.EndCampaignEncounter()`. Hàm này kết thúc state machine (`End()`) và bật `needsFreshWindow`.
2. Encounter bắt đầu, `UpdatePreparing` gọi `RequestCrescendo("campaign finale", Duration(chapter))`.
3. Frame Active đầu tiên, `UpdateOperatingContext` mở nhịp mới bằng `adaptiveStateMachine.Reset(now)`. Hàm này xóa `crescendoExpiresAt`, nên finale bắt đầu ở Calm.
4. Kể cả khi crescendo được nhận, Peak chỉ kéo dài `PeakDurationSeconds` (15 s), sau đó Director vào Relax ít nhất 20 s với 0 spawn.

Ngoài ra còn một đường xóa thứ hai: trong `Advance`, khi state machine còn ở trạng thái Ended, một frame Suspended (ví dụ trong thời gian đọc hồ sơ) cũng xóa yêu cầu crescendo vừa gửi.

## Thay đổi

- `AdaptiveDifficultyDomain.cs` (`DirectorStateMachine`):
  - `Reset(serverTime, keepPendingCrescendo)`: chỉ khi `keepPendingCrescendo` là true mới giữ lại crescendo và cửa sổ finale chưa hết hạn.
  - `RequestCrescendo(expiresAt, sustain)`: yêu cầu kiểu `sustain` mở thêm cửa sổ finale tới `expiresAt`. Trong cửa sổ này, hết Peak thì sang Combat thay vì Relax. Relax do Protection, khi kết thúc, chuyển sang Combat thay vì Calm.
  - Bỏ dòng xóa crescendo trong nhánh Ended của `Advance`. `End()` vẫn xóa mọi yêu cầu có trước nó, vì `End()` gọi `Reset`.
- `AIDirector.cs`: `RequestCrescendo(reason, minimumDurationSeconds, sustainUntilExpiry = false)`.
- `AIDirector.AdaptiveBridge.cs`: khi mở nhịp mới cho lượt Active, gọi `Reset(now, keepPendingCrescendo: true)`.
- `CampaignMissionController.cs`: chỉ lời gọi finale truyền `sustainUntilExpiry: true`. Crescendo của Screamer (12 s), mốc nhiệm vụ (15 s) và `FactoryMissionController` giữ nguyên.

Không đổi: giá trị policy (Peak 15 s, Combat 60 s, Relax tối thiểu 20 s, phục hồi 3 s), DDA, hệ số spawn, scene, prefab. Logic chỉ chạy ở server; client không nhận state mới, chỉ thấy nhịp spawn thay đổi.

## Kiểm chứng

### Edit Mode

[TEST] `FPS.Tests.DirectorFinaleCrescendoTests` (`Assets/Tests/Director/Editor/`): 10/10 pass.

- Nhịp mới giữ yêu cầu finale và mở bằng Peak.
- Frame Suspended khi còn Ended không xóa yêu cầu finale.
- `Reset` thường và `End()` vẫn bỏ yêu cầu cũ.
- Timeline Factory 60 s, Asylum 35 s, Lab 90 s.
- Protection vẫn thắng; Relax tối thiểu 20 s và 3 s an toàn, sau đó về Combat khi cửa sổ còn mở.
- Cửa sổ hết hạn thì Peak → Relax như cũ.
- Crescendo ngắn (không `sustain`) giữ Peak 15 s rồi Relax như cũ.

### Play Mode host và client (Factory)

[PLAYTEST] Host chạy trong Editor, client là bản build `Builds/CampaignPeer/FPS.exe` (build 05/12 14:23; bản sửa chỉ chạy ở server nên client không cần build lại). Script kiểm tạm, xóa sau khi chạy, thực hiện theo thứ tự:

1. Đăng ký hai người chơi vào session registry như bước duyệt kết nối thật.
2. Đánh dấu xong các bước Factory, cho Tank Resolved, đặt cả hai người chơi vào vùng chuẩn bị.
3. Chuyển sang Preparing, cả hai ready, để luồng thật của game tự chuyển sang Encounter và gửi yêu cầu crescendo.

Kết quả lượt chạy cuối: **Passed** (183 s). Thời gian tính bằng giờ game:

| Giờ game | Giờ thực | Pha Director | Lý do | Zombie sống |
| --- | --- | --- | --- | --- |
| 0,0 s | 0,0 s | Peak | Crescendo | 0 |
| 10,0 s | 13,5 s | Peak | Pacing | 8 |
| 15,1 s | 19,2 s | Peak → Combat | Pacing | 12 |
| 30,3 s | 36,6 s | Combat | Pacing | 20 |
| 45,2 s | 57,0 s | Combat | Pacing | 29 |

- Không lần nào vào Relax. Cả lượt không có Protection, vì hai người chơi được bật bảo vệ trong test nên không mất máu.
- Có tối đa 30 zombie sống cùng lúc. Client nhận được pha Encounter. Hết finale, campaign chuyển sang AwaitingParty.
- GameScene vẫn sạch (`isDirty: false`) sau lượt chạy.

Có ba lượt chạy trước không tính, vì lỗi nằm ở khung test:

- **Lượt 1:** Director báo `NoActors`. Khung test spawn người chơi mà không đăng ký vào session registry, nên Director không đếm được ai. [SUY LUẬN] Test Play Mode nào spawn người chơi theo cùng cách (bỏ qua bước duyệt kết nối) thì nhiều khả năng cũng chạy mà Director không hoạt động. Chưa kiểm từng test.
- **Lượt 2:** sự kiện tải scene báo xong trước khi `NetworkSpawnManager` tồn tại.
- **Lượt 3:** đã đúng Peak → Combat, không có Relax, 30 zombie. Nhưng mốc chuyển được đo bằng giờ thực (24 s), nên assertion trượt.

## Ghi chú và giới hạn

- **[SUY LUẬN] Lệch giữa hai đồng hồ:** Director đếm thời lượng pha bằng `Time.deltaTime`. Hạn crescendo và đồng hồ Encounter lại dùng giờ server.
  - Khi FPS thấp, `deltaTime` bị kẹp ở `maximumDeltaTime`, nên giờ game trôi chậm hơn giờ thực. Trong Editor, 60 s finale chỉ tương ứng 48 s giờ game.
  - Ở FPS bình thường, hai đồng hồ gần như trùng nhau.
  - Lỗi này có từ trước bản sửa và nằm ngoài phạm vi D1-01.
- **Chưa đo trong Play Mode:** Asylum, Lab, và một finale có Protection thật. Các nhịp này mới được kiểm bằng test Edit Mode.
- **Chưa có playtest người thật:** cảm giác độ khó của finale mới cần một lượt chơi thật (G4). Đạn hạ Tank vốn đã sát (D5-02), mà Combat giờ duy trì spawn suốt finale.

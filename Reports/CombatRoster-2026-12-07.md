# Scaling kẻ địch chỉ tính người đang tham chiến (QA D1-02) — 2026-12-07

## Kết quả

Trước đây server đếm mọi client đang kết nối khi tính độ trâu của kẻ địch. Người chết hẳn và người spectate (kể cả người vào muộn bị đặt Spectating) cũng được tính. Một người sống cùng ba người spectate vì thế phải đánh kẻ địch mức 4 người.

Giờ server chỉ đếm người đang tham chiến. Quy tắc này giống hệt quy tắc Director vẫn dùng để lấy mẫu áp lực:

| Trạng thái người chơi | Được tính |
| --- | --- |
| Alive và đã điều khiển được nhân vật | Có |
| Downed (còn cứu được) | Có |
| Dead | Không |
| Spectating hoặc bị đánh dấu `IsDead` (người vào muộn) | Không |
| Alive nhưng chưa điều khiển được (đang tải hoặc đang chuyển cảnh) | Không |

Số đếm được kẹp trong khoảng 1–4, như trước. Không ai tham chiến thì tính là 1.

## Thay đổi

[CODE]

- File mới `Assets/FPS/Features/AI/Runtime/CombatRoster.cs`:
  - `IsParticipating(isDead, lifeState, inputReady)` và `IsParticipating(PlayerHealth)`: quy tắc trong bảng trên.
  - `CountParticipants(NetworkManager)`: số player object đang tham chiến trên server. Trả về -1 khi không chạy ở vai trò server, để nơi gọi giữ đường fallback cũ.
  - `ScalingPlayerCount(int)`: kẹp 1–4 qua `EnemyScalingResolver.ClampPlayerCount`.
- Ba snapshot phía server dùng `CountParticipants` thay cho số client kết nối:
  - `AIDirector.GetOrCaptureSpawnRequestPlayerCount`: nhịp spawn và quyết định spawn thích ứng.
  - `ZombieFactory.GetPlayerCountSnapshot`: HP và sát thương zombie thường lúc spawn.
  - `SpecialInfectedBase.ResolvePlayerCountForSpawn`: HP của special lúc spawn. `SI_Tank` kế thừa lớp này và không override hàm, nên Tank cũng đi qua đường mới.
- `AIDirector.AdaptiveBridge.cs`: phần lấy mẫu áp lực gọi `CombatRoster.IsParticipating(health)` thay cho biểu thức viết tay. Hành vi không đổi.

**Lệch so với spec:** spec mô tả một hàm `ScalingPlayerCount()` không tham số, tự chứa cả fallback. Code tách làm hai: `CountParticipants` trả -1 ngoài server, còn fallback cũ (`PlayerProfiler`, rồi 1) vẫn nằm ở từng nơi gọi. Kết quả trên server và ngoài server giống spec. Cách tách này giữ nguyên fallback hiện có của từng nơi gọi.

Không đổi:

- Bảng scaling trong `EnemyScalingProfile`.
- Số tiếp tế theo cỡ đội. `supplyPartySize` vẫn đếm người không Spectating.
- Chính sách người vào muộn (R1-1).
- Số người hiện trong menu.
- Snapshot vẫn chụp một lần lúc spawn. Kẻ địch đã spawn giữ nguyên chỉ số khi có người chết hoặc vào sau.

## Kiểm chứng

### Edit Mode

[TEST] `FPS.Tests.CombatRosterTests` (`Assets/Tests/Director/Editor/`): 13/13 pass. Test gồm:

- 7 ca cho quy tắc tham chiến (các dòng của bảng trên, và Downed khi cờ input đang bật).
- 5 ca kẹp: 0→1, 1→1, 3→3, 4→4, 6→4.
- 1 ca `PlayerHealth` null thì không tham chiến.

Asmdef `FPS.Director.Tests.Editor` không tham chiếu Netcode, nên `CountParticipants` không có test Edit Mode. Hàm này được kiểm trong Play Mode bên dưới.

### Play Mode host và client

[PLAYTEST] Host chạy trong Editor, client là bản build `Builds/CampaignPeer/FPS.exe`. Bản sửa chỉ chạy trên server nên client không cần build lại. Script kiểm tạm làm các bước sau, và đã xóa sau khi chạy:

1. Đưa hai người chơi vào GameScene và đăng ký họ vào session registry.
2. Chờ campaign sang Exploring.
3. Ở mỗi mốc, đọc bốn giá trị:
   - snapshot của Director;
   - snapshot của `ZombieFactory`;
   - `CapturedSpawnPlayerCount` của một special spawn thật (prefab `BookHeadMonster_withBlood`, sau đó despawn);
   - `CombatRoster`.

Kết quả: **Passed** (76,6 s).

| Mốc | Trạng thái client | Director | Zombie thường | Special | Roster | HP tối đa của special |
| --- | --- | --- | --- | --- | --- | --- |
| Cả hai sống | Alive | 2 | 2 | 2 | 2 | 200 |
| Client spectate (`SetCampaignSpectating`) | Spectating, `IsDead` | 1 | 1 | 1 | 1 | 150 |
| Client hồi sinh (`ReviveCampaign`) | Alive | 2 | 2 | 2 | 2 | 200 |

- Client tự thấy mình ở trạng thái Spectating qua file status.
- Sau lượt chạy, GameScene vẫn sạch (`isDirty: false`) và không còn tiến trình client nào.

## Ghi chú và giới hạn

- **Zombie thường chỉ được đo ở snapshot.** Test gọi thẳng `GetPlayerCountSnapshot`, không spawn zombie thật. `SpawnZombie` trả về null khi Director chưa Active, mà lượt test đứng ở Exploring. HP lúc spawn tính trực tiếp từ snapshot này ([CODE] `ZombieFactory`, dòng `spawnPlayerCount`).
- **Tank:** [SUY LUẬN từ CODE] Tank dùng cùng đường `ResolvePlayerCountForSpawn` như special. Chưa spawn Tank trong Play Mode.
- **Kẻ địch đã spawn giữ chỉ số:** phần này không bị sửa. Kết luận dựa trên code, chưa có test riêng.
- **Hệ quả cần biết:** người đang tải hoặc đang chuyển cảnh (chưa điều khiển được) không được tính. Kẻ địch spawn đúng lúc đó sẽ theo số người thấp hơn. Director vốn đã áp dụng quy tắc này cho áp lực.
- **Chưa có playtest người thật** với đội 3–4 người có người spectate (G4).

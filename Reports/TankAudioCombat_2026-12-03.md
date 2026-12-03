# Âm thanh chiến đấu của Tank

[SCENE] Prefab `Tank` dùng một `Tank_CombatAudio` profile. Bốn `SoundEvent` trong profile phát âm 3D qua bus `Enemies`. Các WAV được chọn từ bộ đã import ở `E:/tank/`. [Tank.prefab](E:/Unity/Project/FPS/Assets/FPS/Features/Characters/Content/Enemies/Tanker/Prefabs/Tank.prefab:4629) · [Tank_CombatAudio.asset](E:/Unity/Project/FPS/Assets/FPS/Features/Audio/Content/Events/Tank_CombatAudio.asset)

| Thời điểm | WAV |
| --- | --- |
| Bắt đầu vung tay hoặc đập đất | `tank_attack_05.wav`, `tank_attack_06.wav` |
| Cú đập chạm đất | `pound_victim_1.wav` |
| Tank bị choáng | `tank_yell_01.wav` |
| Tank chết | `tank_death_01.wav` |

[CODE] Hai đòn dùng cùng một cue đầu đòn. Bộ chọn của `GameAudio` luân phiên hai take để tránh lặp ngay. Server gửi RPC tại thời điểm va chạm thực sự của cú đập. Tank dùng luồng chết của `EnemyAI` để phát tiếng chết. [SI_Tank.cs](E:/Unity/Project/FPS/Assets/FPS/Features/Characters/Enemies/Runtime/SpecialInfected/SI_Tank.cs:324) · [EnemyAI.cs](E:/Unity/Project/FPS/Assets/FPS/Features/Characters/Enemies/Runtime/EnemyAI.cs:737)

## Kết quả kiểm tra

- [CODE] Edit Mode `FPS.Tests.TankAudioContentTests` qua **1/1** trên Editor chính. Job `9b1a411b` xác nhận đủ năm WAV, bốn cue 3D trên bus `Enemies`, tiếng đau và track nhạc Tank. [TankAudioContentTests.cs](E:/Unity/Project/FPS/Assets/Tests/Audio/Editor/TankAudioContentTests.cs:15)
- Bản Windows Development build bằng Unity `6000.5.6f1` qua trong 164 giây với 0 lỗi và 23 cảnh báo. Host và peer của lượt Play Mode dùng cùng mã âm thanh. [Build result](E:/Unity/Project/FPS/Builds/CampaignPeer/build-result.txt)
- [CODE] Play Mode `TankCombatCuesPlayOnceAcrossPeers` qua **1/1** trong 103,53 giây. Unity Editor chạy nền từ checkout kiểm thử riêng, host thật qua Netcode và kết nối một Windows Development client qua loopback. Save Gate lưu scene có đường dẫn trong `Assets/` và gọi `AssetDatabase.SaveAssets()` trước và sau lượt chạy. [NUnit XML](E:/Unity/Project/FPS-TankAudio-Verify/tank-audio-peer-results.xml)

```text
[72.5s] GameScene loaded: completed=[0,1] timedOut=[]
[94.4s] Tank_AttackWindup: host=1, client=1
[97.0s] Tank_AttackWindup: host=2, client=2
[98.2s] Tank_SlamImpact: host=1, client=1
[99.6s] Tank_Stagger: host=1, client=1
[101.2s] Tank_AttackWindup: host=3, client=3
[101.2s] Cancelled slam: no additional impact on either peer
[101.2s] Tank_Death: host=1, client=1
[101.3s] Host playback order and attack take variation verified
```

Host xác nhận thứ tự phát, hai take xen kẽ và thông số âm 3D. Client xác nhận số lần phát ở các mốc của test. Đánh giá bằng tai về âm lượng, độ rõ khi có tiếng súng và thử client vào giữa trận vẫn chưa thực hiện. Lượt test có cảnh báo hai `AudioListener` trong lúc tải scene. [Log test](E:/Unity/Project/FPS-TankAudio-Verify/Reports/TankAudio-2026-12-03/TankCombatCuesPlayOnceAcrossPeers.txt)

## Các sự cố khi kiểm thử

- Runtime mặc định tắt audio trong batch mode. Fixture Tank truyền `-enableTestAudio` trên build Development, và host batch truyền cùng cờ. `OnDeath()` đã gọi `base.OnDeath()` ngay từ trước khi sửa cách chạy test. [GameAudio.cs](E:/Unity/Project/FPS/Assets/FPS/Features/Audio/Runtime/GameAudio.cs:92) · [SI_Tank.cs](E:/Unity/Project/FPS/Assets/FPS/Features/Characters/Enemies/Runtime/SpecialInfected/SI_Tank.cs:205)
- Lượt thử từ Editor chính bị ngắt khi Unity nạp lại assembly. Test runner dùng assembly cũ ở lượt đó, làm thư mục `exchange` của bài audio trước bị ghi đè. Fixture hiện ghi log Tank vào thư mục riêng.
- Lượt Universal Dev Kit `verify` ngày 03/12 dừng vì tính các mục xoá chưa commit trong `Assets/_Recovery` và `Assets/Temp.meta` vào task Tank. Ngày 04/12, người dùng cho phép chạy lại với `--allow-dirty`. Lượt đầu với cờ này gặp lỗi kết nối vì Unity Skills chuyển từ cổng `8090` sang `8091`.

## Skill áp dụng

- `audio-design`, `game-feel` và `fps-shooter` dùng bus địch hiện có, biến thể đầu đòn và mốc va chạm để người chơi phân biệt các hành động.
- `gameplay-programmer` và `netcode-programmer` dùng các coroutine và đường phát hiện có. Server quyết định va chạm, client phát âm theo trạng thái và RPC.
- `unity-engine-specialist`, `unity-skills`, `unity-prefab` và `unity-scene` dùng API Editor cho liên kết prefab và Save Gate để lưu scene đã đặt tên cùng project assets.
- `game-qa-tester` và `unity-test` dùng kiểm tra tham chiếu ở Edit Mode và xác nhận số lần phát trên cả hai peer ở Play Mode. `unity-build-pipeline` dùng bản Development Player mới từ menu build peer của dự án.
- `universal-dev-kit` thực hiện theo Fast Track đã duyệt và chỉ commit các đường dẫn của task.

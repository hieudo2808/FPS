# Audio QA · 08/12/2026

Phần 1 đưa các ô âm thanh tùy chọn vào runtime. Phần 2 nhập và gán các đoạn cắt CC0 đã được duyệt. Phần 3 hoàn tất cấu hình collider và ghi kết quả kiểm chứng Unity. Lượt nghe host/client còn mở.

## Phần 1 · Kết quả theo hạng mục

- **1.1 · D4-04.** Hai bước Search → Stalk và Stalk → Approach phát RPC một lần trên từng lần chuyển trạng thái. Host nhận cùng đường RPC như client. Khi chạy offline, Infector vẫn phát tại chỗ. Hai prefab có ô thay thế riêng và giữ đường fallback cũ. Cả hai dùng chung roar/scream `4a03b58a`, đòn thường `ac3946f1` và một phần âm implant/death `71afa108` trước khi có clip thay thế. [Mã [`SI_Infector.BroadcastWarning`](../Assets/FPS/Features/Characters/Enemies/Runtime/SpecialInfected/SI_Infector.cs#L187), `SI_Screamer.ScreamClip`, `EnemyAI.PlayAttackVoice` và hai prefab.]
- **1.2 · D4-05 / R1-B7.** Vị trí tại thời điểm ho, stage và bán kính được gửi trong RPC hiện hữu. Mỗi máy phát clip stage ở vị trí đó qua Player. Bốn prefab có ô Critical và Sepsis trống. Khi thiếu clip stage, đường phát dùng `coughSound` nếu có. [Mã `PlayerInfectionController.EmitNoiseServer`, [`PlayCoughClientRpc`](../Assets/FPS/Features/Characters/Player/Runtime/PlayerInfectionController.cs#L333) và `ResolveCoughClip`.]
- **1.3 · D4-06.** `CampaignRadioAudio` chọn tiếng mở kênh và lời thoại đã thu hoặc lớp nền lặp nhỏ. Khi có caption mới hoặc rỗng, lớp trước dừng ngay. HUD gọi đường phát mới khi caption đổi và dừng audio khi reset hoặc disable. [Mã `CampaignRadioAudio` và [`CampaignHUD.UpdateSubtitles`](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.cs#L562).]
- **1.4 · D4-07.** Audio bám vị trí aircraft sau khi lấy mẫu, dùng đúng mốc `ApproachSeconds` và `RappelSchedule.DepartureStart`. Listener trên `InsertionCamera` được lưu ở trạng thái tắt và chỉ tiếp quản trong cảnh quay có audio. Cửa trễ và chỉnh clock được kiểm tra bằng logic dùng chung với runtime. [Mã [`HelicopterInsertionRappel.Evaluate`](../Assets/FPS/Features/Missions/Runtime/HelicopterInsertionRappel.cs#L228), `InsertionAudio`, `MouseMovement.ActivateAudioListener`. Cảnh `GameScene`, `InsertionCamera`.]
- **1.5 · D4-10.** Tick qua UI chỉ phát khi HUD thực sự bật hitmarker theo xác nhận đã nhắm tới shooter. Sáu `WeaponData` có ô World impact trống. `SurfaceImpactAudio` chọn tiếp xúc World đầu tiên trong mỗi phát. Vòng đạn trực quan gọi bộ chọn trên cả đường dự đoán của owner và đường phát cho observer. [Mã `Weapon.SpawnVisualProjectiles` dòng 814.] [Mã [`HUDManager.ShowHitConfirmed`](../Assets/FPS/Features/UI/Runtime/HUDManager.cs#L854), `WeaponFireHandler.FireEffectsClientRpc`, `SurfaceImpactAudio`.]
- **1.6 · D4-10.** Raycast chọn collider hợp lệ gần nhất, bỏ collider của chính người chơi và trigger. Kim loại/sỏi có đường chọn clip riêng cho người chơi và đồng đội, với âm bước chân cũ khi thiếu take. Marker kim loại nằm trên collider container mở ở `NorthLoadingLanes/LaneB_02`. Hai dốc Workshop và nền đất ngoài Asylum đã được gắn marker trong lượt bổ sung ở phần 3. [Mã [`PlayerAudio.ProbeGround`](../Assets/FPS/Features/Characters/Player/Runtime/PlayerAudio.cs#L125) và `ResolveFootstep`. Cảnh `GameScene`. Suy luận về phân loại sỏi dựa trên tên, vật liệu và collider hiện có.]

## Phần 1 · Kiểm chứng

- Save Gate xác nhận GameScene sạch sau khi author listener và marker. Unity Skills đọc lại được listener tắt và component `FootstepSurface`. Tệp scene lưu `surface: 1` cho kim loại. Save Gate trước và sau lần lưu tiếp theo xác nhận cảnh sạch và trường `dialogueAudio` đã được bỏ.
- Bản build Unity `FPS.dll` lúc 07:59:47 UTC, sau tích hợp `Weapon.cs`, có `Tundra build success` trong `Logs/Editor.log`. Một job Edit Mode của batch song song lúc 07:39:33 UTC chạy `FPS.Tests` đạt **650/651**, riêng `FPS.Tests.QaAudio.QaAudioTests` **6/6**. Lỗi ngoài phạm vi là `AudioContentTests.EveryEventHasClipsAndEveryClipFolderHasASourceNote`. Kết quả XML này có trước hunk cuối trong `Weapon.cs`. Bước compile và test theo lệnh riêng của QA Audio gặp REST timeout trước khi test chạy. Editor tạo lại `FPS.dll` lúc 08:09:38 UTC. Khi batch lấy được khóa lần cuối, cổng 8091 từ chối kết nối và không có job Edit Mode mới.
- UDK `verify --task qa-audio --allow-dirty` trả mã thoát `1`, dừng trước bước Unity do các mục 1.6, 2.1, 2.2, 3.2 và 3.3 còn mở. `host-client-listen` chờ clip được duyệt.
- Sau khi có clip được duyệt, chạy `host-client-listen` với hai vai, đổi bên bắn và bên ho. Kiểm tra Infector khi vào muộn, lời radio khi bị ngắt và tiếp tục, một listener khi bàn giao camera, impact Bucky nhiều viên, và fallback khi để trống clip. Phiên này không chạy Play Mode, peer build hoặc standalone.

## Phần 2 · Clip CC0 và đoạn cắt

Người dùng duyệt danh sách CC0 ngày 08/12/2026 và cho phép dùng bản Freesound HQ preview MP3. Dùng 16 nguồn trong 18 preview đã có để xuất 25 WAV mono PCM 16-bit ở 44,1 hoặc 48 kHz, với fade 5 ms hai đầu. Đối chiếu ID, URL trang và giấy phép với bảng của điều phối viên. Hồ sơ nguồn liệt kê tiêu đề, tác giả, giấy phép CC0 1.0, thời lượng bản gốc và URL preview cho từng clip. [Hồ sơ nguồn](../Assets/FPS/Features/Audio/Content/SFX/QaAudio/SOURCE.md)

| Cue | ID Freesound | Đoạn cắt từ preview (giây) |
| --- | ---: | --- |
| Screamer scream | 546507 | 0,000–2,390 |
| Screamer đánh thường và chết | 398802 | 0,000–0,380 và 1,930–3,870 |
| Infector phát hiện và tiếp cận | 377337 | 0,820–2,630 và 6,080–6,840 |
| Infector chết | 463721 | 0,100–2,560 |
| Critical ho | 258256 | 0,000–0,410 |
| Sepsis ho | 494839 | 2,065–3,125 |
| Radio mở kênh và lớp nền | 524205, 245660 | 0,000–0,280 và 1,060–5,100 |
| Rotor | 187681 | 0,004–6,314 |
| Cửa mở và đóng | 383830 | 0,660–1,965 và 20,240–21,430 |
| Xác nhận trúng | 321083 | 0,000–0,086 |
| Impact nhẹ, vừa và nặng | 148840, 30932, 445775 | 0,000–0,340, 0,942–1,475 và 2,656–3,190 |
| Bốn bước kim loại | 398937 | 0,577–1,061, 1,179–1,670, 1,784–2,235 và 2,374–2,875 |
| Bốn bước sỏi | 521588 | 0,080–0,490, 0,825–1,190, 1,535–1,930 và 2,175–2,605 |

Chọn **Horrible Female Cough** của NyxLurvig vì cụm 1,06 giây có nhiều xung ho gần nhau và có khoảng lặng ở rìa cắt. Suy luận từ biên độ. Giữ event bê tông hiện hành. Bộ nhận dạng giọng nói ngoại tuyến en-US trả 0 kết quả cho đoạn nền từ **Unintelligible Radio Chatter**. Kết quả này cần đối chiếu bằng tai cùng lời thoại và rotor trong game. [Các nguồn 494839 và 245660](../Assets/FPS/Features/Audio/Content/SFX/QaAudio/SOURCE.md)

## Phần 2 · Gán slot và đối chiếu

- **D4-04.** Sáu ô override của hai special trỏ tới sáu WAV riêng. Các đường fallback vẫn có cấu hình, gồm roar, hiss, đòn thường và hai âm implant của Infector. Mã ưu tiên override cho cảnh báo, đòn thường và khi chết. [Infector](../Assets/FPS/Features/Characters/Content/Enemies/Infector/Prefabs/Infector.prefab) · [Screamer](../Assets/FPS/Features/Characters/Content/Enemies/Screamer/Prefabs/BookHeadMonster_withBlood.prefab) · [EnemyAI](../Assets/FPS/Features/Characters/Enemies/Runtime/EnemyAI.cs#L850)
- **D4-05.** Cả Brimstone, Clove, Gekko và Sage tham chiếu hai WAV Critical và Sepsis riêng. Đường nhận RPC tiếp tục dùng vị trí server gửi và bus Player. [PlayerInfectionController](../Assets/FPS/Features/Characters/Player/Runtime/PlayerInfectionController.cs#L333)
- **D4-06.** Gán squelch và lớp nền 2D trên World. Mã ưu tiên lời đã thu, chỉ loop lớp nền khi thiếu lời, áp dụng hệ số âm lượng 0,25 và dừng lớp cũ trước mỗi caption mới. [GameAudioSettings](../Assets/FPS/Features/Audio/Content/Resources/GameAudioSettings.asset) · [CampaignRadioAudio](../Assets/FPS/Features/Audio/Runtime/CampaignRadioAudio.cs)
- **D4-07.** Gán rotor theo aircraft và hai one-shot theo cửa trên `HelicopterInsertionRappel` trong GameScene. Mã gọi bộ theo dõi mốc cửa từ mẫu live, dùng `ApproachSeconds` và `RappelSchedule.DepartureStart`. Đã khóa GameScene khi ghi ba trường. [GameScene](../Assets/FPS/Scenes/GameScene.unity#L537219) · [InsertionAudio](../Assets/FPS/Features/Audio/Runtime/InsertionAudio.cs)
- **D4-10.** Tick đi qua UI. Impact World nhẹ cho Classic, vừa cho Vandal và Warden, nặng cho Bucky, Odin và Operator. Metal và Gravel mỗi event có bốn take, cùng bus Player và cấu hình falloff với event bê tông. Có marker kim loại ở `NorthLoadingLanes/LaneB_02`. Cấu hình nền đất và hai dốc ở Workshop được xác nhận trong phần 3. [PlayerAudio](../Assets/FPS/Features/Characters/Player/Runtime/PlayerAudio.cs#L125) · [SoundEvent](../Assets/FPS/Features/Audio/Runtime/SoundEvent.cs)

## Phần 2 · Kiểm chứng

- Kiểm tra ngoại tuyến đạt **25/25 WAV** về số mẫu của đoạn cắt, PCM 16-bit mono, tần số, hai đầu fade và peak dưới full scale. Đã đối chiếu 36 GUID riêng, 11 SoundEvent, các ô trên sáu prefab nhân vật, sáu cấu hình vũ khí, cấu hình audio chung và ba trường trong GameScene. Importer khớp profile clip special hiện có. `Logs/Editor.log` ghi hoạt động `AudioImporter` cho 25/25 đường dẫn QA ở lần import đầu. Bản PCM cuối đã cắt bỏ phần dư của bộ export theo đúng số mẫu. Đoạn log mới có 0 dòng `error CS`, chưa có lượt refresh theo Save Gate.
- **3.2 còn chờ Unity REST ở lượt gán clip.** Kết quả 650/651 và 6/6 ở phần 1 là bằng chứng lịch sử. Kết quả mới của suite QA Audio nằm ở phần 3.
- **3.3 chờ `host-client-listen`.** Harness audio hiện có yêu cầu client Development riêng và kiểm các cue cũ. `Builds/CampaignPeer/FPS.exe` hiện có từ 11/11/2026 nên không chứa clip của đợt này. [AudioHostClientTests](../Assets/Tests/Audio/PlayMode/AudioHostClientTests.cs)
- Dev Kit `verify --task qa-audio --allow-dirty` trả mã `1` trong lượt trước commit. Cổng xác minh dừng ở ba mục mở 1.6, 3.2 và 3.3 trước khi gọi Unity.

## Phần 3 · Collider bước chân

- **1.6 · Metal.** Hai collider dạng hộp `Collision_Ramp` tại `Factory_GroundReview/WorkshopEntrySteps/IndustrialStairs_MainWorkshop` và `IndustrialStairs_WorkshopAnnex` dùng chung kiểu cầu thang với render material `IndustrialStairs`. Unity Skills raycast thẳng xuống lần lượt tại X/Z (−51,4 / −49,35) và (−55,6 / −45,12) chạm chính collider dốc ở Y ≈ 0,825 m. Cả hai đọc lại `FootstepSurface.surface = Metal`. [GameScene](../Assets/FPS/Scenes/GameScene.unity) · [Prefab IndustrialStairs](../Assets/ThirdParty/IndustrialStairs/Prefabs/IndustrialStairs.prefab)
- **1.6 · Gravel.** Suy luận từ GameScene và vật liệu cho thấy nền ngoài trời `FactoryAsylumConnection/GroundedCompound` là ứng viên đất gần nhất trong các collider đã rà. `TerrainCollider` dùng `CompoundGround` với lớp `CompoundGrass`, không có Physic Material riêng. Raycast xuống X/Z (110 / 205) chạm terrain ở Y ≈ 0,01 m. Gán cue Gravel cho collider nền đất phủ cỏ này và đọc lại `FootstepSurface.surface = Gravel`. Marker áp dụng trên toàn phần địa hình do collider này đỡ chân. Bê tông giữ vai trò fallback ở collider không có marker hoặc khi variant thiếu take. [GameScene](../Assets/FPS/Scenes/GameScene.unity) · [CompoundGrass](../Assets/FPS/Features/World/Content/Campaign/Terrain/CompoundGrass.terrainlayer) · [PlayerAudio](../Assets/FPS/Features/Characters/Player/Runtime/PlayerAudio.cs#L155)

### Kiểm chứng lượt tiếp tục

- **1.6.** Unity Skills mở lại GameScene từ đĩa và đọc `FPS.FootstepSurface.surface` trên cả ba collider. Hai dốc Workshop trả `Metal` và `GroundedCompound` trả `Gravel`. Save Gate trước và sau xác nhận scene sạch. Commit `430bd830` chứa bốn hunk marker. Ba hunk có sẵn của phiên khác còn trong working tree. [GameScene](../Assets/FPS/Scenes/GameScene.unity)
- **3.2.** Dưới `fps-unity.lock`, Save Gate trước và sau xác nhận GameScene sạch. Lượt compile đầu gặp năm lỗi `CS0117` riêng biệt trong `IpCreditsCapture.cs` do tên `SessionState` trỏ vào enum của FPS. Batch sở hữu tệp đã sửa tham chiếu thành `UnityEditor.SessionState`. Lượt kiểm lại ghi `Tundra build success`, 0 dòng `error CS` trong phần log mới kể từ byte 296410 của `Logs/Editor.log`.
- **Edit Mode 6/6.** Chạy với filter `FPS.Tests.QaAudio` theo quyết định ngày 08/12/2026. Job Unity Skills `86b4e0d3` mất 35 giây. XML mới `TestResults.xml` kết thúc lúc 11:43:15 UTC, khớp tổng số và kết quả của REST. Sáu ca đạt kiểm tra cảnh báo Infector, ho theo stage, mốc cửa insertion, ưu tiên radio, một impact trên mỗi phát và chọn bề mặt bước chân. Điều phối viên phụ trách lượt `FPS.Tests` toàn dự án và Dev Kit `verify`. [QaAudioTests](../Assets/Tests/QaAudio/Editor/QaAudioTests.cs)
- **3.3 còn mở.** Cần nghe thực tế trên host và client với cả hai cấu hình slot. Phân loại `GroundedCompound` là suy luận từ collider và vật liệu. Cần nghe khi đi qua ranh giới với bê tông để đánh giá cue sỏi trên nền đất phủ cỏ.

### Phiên nghe host/client

1. Tạo client Development từ cùng revision bằng `Tools/FPS/Campaign/Build Peer Client`. Vào `MainMenu` bằng Editor host, tạo party, dùng `Builds/CampaignPeer/FPS.exe` vào cùng party rồi để host bắt đầu Factory từ đầu. Nghe riêng đầu ra từng máy ở mức âm lượng gameplay mặc định.
2. Cùng đi qua insertion. So tiếng cửa với đầu chuyển động mở và đóng, nghe rotor trong các góc approach và hover, kiểm radio vẫn rõ, rồi xác nhận chỉ có một listener và vòng rotor tắt khi bàn giao camera. Trong bản sao scene ở Edit Mode, gọi `HelicopterInsertionRappel.Evaluate(float)` với các mốc 0, 6, 27 rồi 4 giây và kiểm tra preview im lặng. Gọi `StopPresentation()` sau khi lấy mẫu, rồi chạy lại insertion với hai peer để kiểm tra không còn tiếng từ lượt trước.
3. Đứng gần Screamer và Infector. Nghe từng tiếng đặc trưng, quan sát Infector phát hiện, tiếp cận rồi implant. Cho client vào lại sau một lần phát hiện và xác nhận lần phát hiện tiếp theo có cue. Lần lượt để host và client vào Critical rồi Sepsis, đổi vị trí người nghe từ gần sang xa và từ trái sang phải.
4. Để caption truyện đang chạy và kích hoạt alert ưu tiên. Nghe squelch và lời đã thu hoặc lớp nền. Kiểm caption truyện tiếp tục, lời cũ không phát lại và lớp nền tắt khi caption kết thúc hoặc reset. Nghe riêng radio bed để kiểm có từ nào hiểu được.
5. Đổi lượt bắn host/client. Bắn trượt, bắn trúng enemy, rồi bắn tường bằng Classic, Vandal và Bucky. Kiểm tick chỉ ở máy bắn, impact nghe ở cả hai máy, một cue khi nhiều viên Bucky chạm tường và decal xuất hiện. Đi từ sân bê tông lên dốc vào Main Workshop rồi thử dốc Workshop Annex ở Factory. Đi tiếp đến nền đất ngoài Asylum theo các vị trí ở phần 3. Tại mỗi điểm, một người đi qua ranh giới giữa hai bề mặt và người còn lại đứng gần để nghe bước chân 3D. Đổi vai host và client, rồi lặp lại trên cả ba bề mặt.
6. Trong bản thử riêng với cùng cấu hình trên host và client, để trống sáu override special, hai trường ho trên operator thử, các event radio, hit-confirm, Metal/Gravel trong GameAudioSettings, ba trường audio insertion và các event impact trên vũ khí thử. Giữ âm cũ và event bước bê tông, rồi lặp lại các mục 2–5. Kiểm tiếng cũ hoặc im lặng theo fallback, AI vẫn nhận noise khi ho, radio vẫn cập nhật caption, decal và bước bê tông vẫn hoạt động. Ghi kết quả từng cue, vai phát, vai nghe, cấu hình và mốc thời gian nếu có lỗi.

# Làm lại hit flinch của kẻ địch trên xương, không đụng root

Ngày: 2026-12-11. Tiếp nối báo cáo `Reports/2026-12-11-zombie-bi-ghim-tai-cho-va-test-canh-bao-sau-lung.md`. Báo cáo đó đã
bỏ curve root khỏi `Enemy_HitFlinch.anim` để zombie hết bị ghim tại điểm spawn, nhưng vì vậy kẻ địch mất phản ứng khi trúng đạn.

## Kết luận

- Mọi kẻ địch lại giật người ra sau mỗi khi trúng đạn. Chuyển động chỉ nằm trên xương (hoặc muscle humanoid), **không có curve
  nào ghi vào transform root**, nên zombie vẫn tiến tới và tấn công bình thường.
- Thiết kế người dùng đã duyệt: "Authored recoil-back". Cú giật giống nhau với mọi hướng đạn: lưng khoảng 8°, ngực khoảng 4°,
  đầu khoảng 6°, lên đỉnh sau 0.05 s, về 0 sau 0.33 s.
- Chỉ sửa asset, **không sửa code gameplay**. Code mới chỉ có 2 file test.
- Một điểm vượt kế hoạch: rig humanoid cần thêm curve **nghiêng thân `RootQ` 8° ra sau**. Lý do nằm ở mục 2.
- Có một test EditMode chặn việc clip của kẻ địch ghi vào root transform lần nữa.

## Thay đổi

| File | Thay đổi |
|---|---|
| `Assets/FPS/Features/Characters/Content/Enemies/Enemy_HitFlinch.anim` | Clip humanoid (giữ GUID, nên `ZombieHumanoid.controller` và `Screamer.controller` không phải nối lại): muscle `Spine Front-Back` 0.2, `Chest Front-Back` 0.1, `Head Nod Down-Up` 0.15, cộng `RootQ` nghiêng 8° ra sau. |
| `…/Tanker/Animations/Enemy_HitFlinch_Tank.anim` (mới) | `m_LocalRotation` trên `Bip01_Spine1` 8°, `Bip01_Spine2` 4°, `Bip01_Head` 6°. |
| `…/Infector/Enemy_HitFlinch_Infector.anim` (mới) | Như trên, trên `Character1_Spine1/Spine2/Head`. |
| `…/ZombieAnimation/Prefabs/Enemy_HitFlinch_Mixamo.anim` (mới) | Như trên, trên `mixamorig:Spine1/Spine2/Head`. Copzombie và Zombiegirl dùng chung clip này. |
| `TankAnimatorController`, `InfectorAnim`, `ZombieAnim` (.controller) | Mỗi file chỉ đổi 1 dòng: motion của state `Flinch` trên layer `HitReaction` trỏ sang clip mới. |
| `Assets/Tests/HitReaction/Editor/EnemyAnimatorRootTests.cs` (mới) | Test chặn hồi quy (mục 3). |
| `Assets/Tests/Audio/PlayMode/AudioVisualCapture.Flinch.cs` (mới) | Test chụp `CaptureEnemyFlinchSolo` (`Explicit`) dùng để lấy bằng chứng 1080p/4K. |

Trục nghiêng ra sau của từng xương được tính từ hướng `right` của root trong không gian xương. Sau khi tạo, tôi đo độ nghiêng
thực tế trên prefab: đúng -8.00°, -4.00°, -6.00° cho cả 3 rig generic. Mọi binding trỏ tới xương có thật trong prefab.

`copzombie_l_actisdato.controller` không được prefab, scene hay asset nào dùng, nên tôi không sửa. File này vẫn trỏ tới clip
humanoid; clip đó đã sạch root nên vô hại.

## 1. Rig generic: đạt ngay lần đầu

Đo bằng `CaptureEnemyFlinchSolo` trong Play Mode thật (host solo, `GameScene`). Kẻ địch đứng nghiêng 90° so với camera ở cách
4–6 m. Chụp lúc nghỉ rồi chụp lúc đỉnh cú giật (0.09 s sau trigger). Độ dịch của xương đầu tính trong khung của chính kẻ địch:

| Kẻ địch | Đầu lùi ra sau (1080p / 4K) | Đầu nâng lên | Root dịch chuyển |
|---|---|---|---|
| Zombie Mixamo (Zombiegirl) | 7.5 / 7.3 cm | 2.8 cm | 0 |
| Infector | 11.2 / 11.2 cm | 3.9–4.2 cm | 0 |
| Tank | 5.2 / 4.2 cm | 6.5–8.1 cm | 0 |

## 2. Rig humanoid: lần đầu gần như không thấy, đã sửa

Lần chụp đầu, chỉ có muscle lưng, ngực và đầu: đầu ZombieRig **tiến** 0.6 cm thay vì lùi, còn Screamer gần 0.

Nguyên nhân (đã đo bằng PlayableGraph trên prefab, base là clip idle, flinch là layer additive): Humanoid của Unity giữ hướng
"body" (trung bình theo khối lượng của thân) cố định. Khi cong lưng ra sau mà không đổi `RootQ`, hông xoay tới trước để bù,
nên thân gần như không nghiêng.

| Phương án (ZombieRig, lúc đỉnh) | Đỉnh đầu lùi | Thân nghiêng | Bàn chân dịch |
|---|---|---|---|
| Chỉ muscle (bản đầu) | 2.4 cm | +0.4° | 0 |
| Muscle ngực/ngực trên/đầu 0.3 | 7.8 cm | -0.1° | 0 |
| Chỉ `RootQ` 8° | 0 | 0 | 0 |
| **Muscle + `RootQ` 8° (đã chọn)** | **12.7 cm** | **-7.6°** | **0** |

`RootQ` là curve của Animator (hướng body humanoid), **không phải** transform của GameObject. Cả 3 prefab humanoid đều có
`m_ApplyRootMotion: 0`, và test Play Mode cho thấy root đứng yên (mục 4).

Kiểm tra clip cuối trên cả 3 rig humanoid, xương đầu theo thời gian:

| Rig | t = 0.05 s | 0.12 s | 0.20 s | 0.33 s |
|---|---|---|---|---|
| ZombieRig | 6.9 cm, thân -7.6° | 4.1 cm | 1.7 cm | 0 |
| ZombieMale_AAB | 8.4 cm, thân -9.0° | 5.1 cm | 2.1 cm | 0 |
| Screamer | 9.2 cm, thân -9.1° | 5.5 cm | 2.3 cm | 0 |

Bàn chân không dịch ở mọi thời điểm. Play Mode thật (lần chạy 8db264db):

| Kẻ địch | Đầu lùi ra sau (1080p / 4K) | Root dịch chuyển |
|---|---|---|
| ZombieRig | 6.1 / 6.2 cm | 0 |
| Screamer | 7.6 / 8.4 cm | 0 |

## 3. Test chặn hồi quy

`FPS.Tests.EnemyAnimatorRootTests`, trong assembly `FPS.HitReaction.Tests.Editor`:

- `NoEnemyClipAnimatesTheRootTransform`: duyệt mọi prefab có `EnemyAI` dưới `Content/Enemies`. Mọi clip mà controller của
  prefab tham chiếu không được có binding `Transform` với path `""`.
- `EveryEnemyHitFlinchBendsBonesOnTheHitReactionLayer`: state `Flinch` của layer `HitReaction` phải có clip, và clip đó phải
  thật sự uốn được rig. Với humanoid thì cần muscle `…Front-Back`. Với generic thì cần curve xương có path tồn tại trong prefab.

Kết quả:

- Clip mới: 2/2 pass (job 6505d8bb).
- **Thử đột biến:** tạm đặt lại clip gốc có curve root thì 0/2 pass. Test nêu đúng `Enemy_HitFlinch.anim animates root
  localEulerAnglesRaw.x/y/z` trên Screamer, ZombieRig, ZombieMale_AAB… Sau đó tôi trả clip mới về (so khớp byte).
- Toàn bộ EditMode `FPS.Tests`: 663/664 pass (job a5f73213). Test hỏng duy nhất là
  `AudioContentTests.EveryEventHasClipsAndEveryClipFolderHasASourceNote`, do thiếu `Assets/FPS/Features/Audio/Content/Weapons/SOURCE.md`.
  File này bị xóa trong commit c5766b3f (2026-12-10), không liên quan tới thay đổi này.

## 4. Play Mode: cú giật hiện ra và zombie vẫn áp sát

- **`CaptureEnemyFlinchSolo`**, job 8db264db, 1/1 pass. Một phát đạn thật (`DamageType.Bullet`, vùng ngực) bắn vào zombie
  đang sống đã đẩy layer `HitReaction` vào state `Flinch`, đúng đường `EnemyAI.HitReaction` → trigger `HitFlinch`. Ảnh nghỉ và
  ảnh đỉnh của 5 rig ở 1080p và 4K nằm trong `Reports/2026-12-11-enemy-flinch-capture/`, kèm 2 ảnh ghép so sánh:
  - `so-sanh-humanoid-rest-vs-flinch-1080p.jpg`
  - `so-sanh-generic-rest-vs-flinch-1080p.jpg`
- **`CaptureThreatCuesSolo`**, job ef7eb3f4, 1/1 pass. Lần này chạy với cả 4 clip mới. Cue cảnh báo bật ở cả 1080p và 4K.
  Zombie ở 2.5 m (đang tấn công), 3.7 m, 4.1–4.2 m và 7.0 m; con ở 7.0 m đứng chờ theo hàng đợi lượt tấn công. Ảnh và log
  nằm trong `Reports/2026-12-11-threat-cue-verify/after-humanoid-flinch/`.
- Trước khi chạy, tôi sao lưu `Reports/SA-A2-2026-12-09/*.png` và `Reports/Audio-2026-11-14/CaptureThreatCuesSolo.txt`,
  rồi khôi phục sau khi chạy (so khớp byte).

**Giới hạn của bằng chứng:** đo ở 4 m thì 6–11 cm chỉ là vài chục pixel ở 1080p. Trên ảnh tĩnh, cú giật nhìn khá nhẹ; độ dịch
đo được mới là bằng chứng chính. Tôi chưa xem cú giật ở tốc độ thật hay trong trận đông zombie. Biên độ chỉ cần chỉnh trong asset
nếu người dùng muốn mạnh hơn.

## Chưa kiểm chứng

- Phía client: cú giật chạy qua `PresentReplicatedHit` → cùng trigger `HitFlinch`. Tôi chỉ chạy host solo, chưa chạy
  host + client. Thay đổi chỉ nằm trong asset animation và không đụng tới netcode, nhưng theo `AGENTS.md`, phần này vẫn cần
  chạy 2 vai.
- Cú giật không theo hướng đạn và không mạnh hơn với headshot. Đây là lựa chọn trong thiết kế đã duyệt, khác với
  `EnemyHitReactionPresenter` cũ (bị xóa trong c5766b3f).

## Quy tắc đã áp dụng

- `AGENTS.md`:
  - Người dùng đã duyệt thiết kế trước khi làm.
  - Người dùng cho phép vào Play Mode.
  - Save Gate: `GameScene` sạch trước và sau, đã gọi `AssetDatabase.SaveAssets()`.
  - Dùng lại asset có sẵn: clip humanoid giữ GUID.
  - Có ảnh 1080p và 4K.
  - Báo cáo tiếng Việt, đặt ngoài `Assets/`.
- Bộ nhớ "authoring over code": chỉ sửa asset, không thêm code runtime.
- Script Editor tạm (`Assets/Editor/TempFlinchAuthoring.cs`, `TempFlinchProbe.cs`) chỉ dùng để tạo và đo clip, đã xóa cùng
  thư mục `Assets/Editor`. Biên dịch sạch.
- Không commit, vì working tree có các thay đổi chưa commit của người dùng.

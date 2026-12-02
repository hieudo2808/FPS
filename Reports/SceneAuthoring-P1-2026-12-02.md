# Đợt 1/5: Chuyển dựng-bằng-code sang đặt sẵn trong scene/prefab

Task UDK: `scene-authoring-p1-components` (refactor, risk normal, duyệt mã C5524A).

## Skill đã đọc và quy tắc đã áp dụng
- `universal-dev-kit`: phân loại Full, spec OpenSpec, duyệt trong chat rồi mới sửa. Spec được sửa và duyệt lại khi phát hiện `CampaignPeerProbe` đang được test dùng.
- `unity-skills`: thao tác Editor qua REST (`editor_execute_menu`, `scene_get_info`, `editor_play`/`editor_stop`). Script Editor tạm đã xoá sau khi dùng.
- AGENTS.md Save Gate: lưu scene và `AssetDatabase.SaveAssets()` trước và sau mỗi bước; cả 3 scene `isDirty=false` khi kết thúc.

## Đã thay đổi
| Trước (code tự dựng) | Sau (đặt sẵn) | Bằng chứng |
|---|---|---|
| `Singleton<T>` tự tạo `new GameObject` khi thiếu | Báo lỗi một lần; services nằm trong prefab | [CODE Core/Runtime/Lifecycle/Singleton.cs] |
| `SettingsManager` không có trong scene nào | Prefab `CoreServices` (AudioManager + SettingsManager + GameAudio) đặt sẵn ở MainMenu, LobbyScene, GameScene | [SCENE] Features/Audio/Content/Prefabs/CoreServices.prefab |
| `GameAudio` tự bootstrap + tạo 16 voice, 2 nguồn nhạc, 2 ambience | 16 voice + 1 voice mẫu (pool tăng tới 48 bằng `Instantiate` từ mẫu), Music 0/1, Ambience Bed/Wind là object con | [CODE Audio/Runtime/GameAudio*.cs, GameMusic.cs] |
| `AudioManager` tự tạo AudioSource và listener dự phòng | Child `AudioListenerFallback` được gán sẵn | [CODE Audio/Runtime/AudioManager.cs] |
| `SurvivalEffects` tự tạo pool và AudioSource | Pool `SurvivalEffects` + `Survival Audio Template` trong GameScene; 4 prefab hiệu ứng có AudioSource sẵn | [SCENE] GameScene |
| Camera spectator tạo lúc chạy | Child `SpectatorCamera` của `CampaignSystems` | [SCENE] |
| Enemy tự thêm hit reaction / spatial audio | 8 prefab enemy có sẵn; `[RequireComponent]` trên `EnemyAI`, `SpecialSpatialAudio` | [CODE] + 8 prefab |
| Player tự thêm `WeaponAudio`, AudioSource treatment, `CampaignViewFocus` | Có sẵn trên 4 prefab player (child `TreatmentAudio`, camera thân) | 4 prefab |
| Animator trực thăng / rappeller thêm lúc chạy | Animator có sẵn (cửa Mi24 + 4/4 rappeller) | [SCENE] |
| Viền pickup dựng mesh shell lúc chạy | Shell được bake sẵn: 4 prefab pickup + 110 supply trong GameScene (220 shell); công cụ chuột phải **Bake Outline Shells** trên component | [CODE Missions/Editor/PickupOutlineBaker.cs] |
| Đèn beacon mục tiêu Factory tạo lúc chạy | 7 đèn `CampaignTargetLight` gán sẵn, màu chọn trong Inspector | [SCENE] |
| `UiButtonSelectionResetter.Attach`, CanvasGroup lobby, chỉnh dropdown lúc chạy | Component đặt sẵn trên nút (MainMenu, LobbyScene, SettingsPanel.prefab); dropdown đã chỉnh trong Editor; `DropdownTemplateUtility` chuyển vào Editor | [SCENE] |
| Harness test tự spawn | Đã xoá `DirectorAcceptanceHarness`, `DirectorBenchmark`, `HudAssetPlayerSmoke`, `DirectorBenchmarkBuild`. **Giữ** `CampaignPeerProbe` (9 test host+client dùng) | [CODE] |

## Kiểm tra đã chạy
- `compile`: OK. `no-runtime-assembly`: OK (không còn `new GameObject(`/`AddComponent` trong 20 file của đợt này). `harness-removed`: OK. `clean-scene`: OK.
- Kiểm tra Editor: 0 missing script ở cả 3 scene; mỗi scene đúng 1 AudioManager/SettingsManager/GameAudioHost; số shell khớp tham chiếu.
- [PLAYTEST host trong Editor] MainMenu → LobbyScene → GameScene → MainMenu: luôn đúng 1 instance mỗi service (bản trùng tự huỷ), nhạc menu chạy ở menu, GameScene chuyển nhạc Calm + ambience, không exception mới (chỉ log thông tin "Destroying duplicate instance of SettingsManager").

- [PLAYTEST host + client] Build lại `Builds/CampaignPeer` (Succeeded, 0 lỗi, 97 s), rồi chạy PlayMode test với Editor làm host và bản build làm client:
  - `AudioHostClientTests`: 2/2 Passed (114.7 s). Gồm nhạc director, tiếng bắn và reload của người chơi kia, zombie đau/chết, người chơi gục và chết trên cả 2 peer.
  - `EnemyHitReactionHostClientTests`: 1/1 Passed (53.3 s). Client thấy cú trúng của server đúng xương, có máu.
  - `HelicopterInsertionPlayModeTests`: 2/2 Passed (84.4 s). Gồm insertion bằng rappel, host giữ camera cinematic, host và client chuyển sang gameplay.
  - Log của host không có exception hay thông báo lỗi mới nào của đợt này. Chỉ có dòng thông tin "Destroying duplicate instance of SettingsManager".
  - Sau khi test, test runner lưu lại `MainMenu.unity` với các giá trị RectTransform do layout group tính lại. Không có thay đổi chủ đích nên mình đã trả file về bản đã commit.

## Chưa kiểm chứng
- Grenade, medkit, viền pickup khi nhìn vào, đèn beacon Factory: chưa có test tự động nào phủ; mới kiểm tra cấu hình và số lượng trong Editor.
- Chưa ghi playtest "trước khi sửa" (task 1.2): so sánh hiện chỉ dựa trên đọc code cũ (cùng giá trị cấu hình AudioSource, Light, Camera như code đã tạo).
- Ảnh 1080p/4K: đợt này không đổi giao diện nhìn thấy được (chỉ thêm component hành vi lên nút/dropdown), nên chưa chụp.

## Lưu ý
- Check `no-runtime-assembly` vẫn liệt kê đường dẫn cũ `UI/Runtime/DropdownTemplateUtility.cs`; file đã chuyển sang `UI/Editor`, grep chỉ báo "No such file" ra stderr và check vẫn đúng.
- Không đụng `CampaignHUD*.cs` và `CampaignMissionController.cs` (thay đổi chưa commit của task `terminal-reader-focus-hold`).

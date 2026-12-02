# Đợt 2/5: Các mảnh HUD đặt sẵn trong scene/prefab

Task UDK: `scene-authoring-p2-hud` (refactor, duyệt mã 357DCC).
Commit: `dd7e0d74` (preset material chữ HUD), `c454651c` (bake HUD, overlay loading, hàng Settings).

## Skill đã đọc và quy tắc đã áp dụng
- `universal-dev-kit`: spec OpenSpec, duyệt trong chat rồi mới sửa; commit theo tên file, chỉ file của task.
- `unity-skills`: thao tác Editor qua REST (`editor_execute_menu`, `scene_load`, `scene_get_info`, `test_run_by_name`, `editor_stop`). Ba script Editor tạm (`TmpP2Probe`, `TmpP2Baker`, `TmpP2Wirer`) đã xoá trước khi commit.
- AGENTS.md Save Gate: lưu scene và `AssetDatabase.SaveAssets()` trước và sau mỗi bước bake/wire; `isDirty=false` khi kết thúc.
- AGENTS.md Scope: không đụng weapon, audio, AI, save. Không đụng `CampaignHUD*.cs`, `CampaignMissionController.cs` (thay đổi chưa commit của task khác).
- Quyết định của chủ dự án: gồm cả phần restyle HUD; material TMP thành asset preset gắn vào theme; object HUD cũ chỉ xoá nếu không còn tham chiếu.

## Cách làm
Bake bằng chính code dựng cũ (gọi qua reflection trong edit mode), lưu kết quả vào scene/prefab, rồi xoá code dựng và gán trường serialized. Như vậy hierarchy sau khi bake trùng với hierarchy mà code cũ tạo lúc chạy.

## Đã thay đổi
| Trước (code tự dựng lúc chạy) | Sau (đặt sẵn) | Bằng chứng |
|---|---|---|
| `CombatHudArt.Shadow/Outline` tạo `new Material` cho mỗi font | 6 material preset trong `UI/Content/Materials/HudText/`, gắn vào `SelectedTheme.asset` (`HudTextMaterials`). Thiếu preset thì log lỗi một lần, không tạo material | [CODE UI/Runtime/SelectedUiTheme.cs:41-55] [CODE UI/Runtime/HudLayout.cs] |
| `HUDManager.Start` dựng vitals/loadout, cảnh báo special threat, scope overlay, reticle ADS, nhãn kho survival, prompt view | Có sẵn trong Canvas của GameScene; `HUDManager` giữ tham chiếu serialized (`peripheralRoot`, `centerHudRoot`, keycap, `adsReticleRect/Outline`, `survivalHotbar`, `promptView`...) | [CODE UI/Runtime/HUDManager.cs] [SCENE GameScene] |
| `InteractionPromptView.Create` | Object `Canvas/InteractionPromptView` với 3 dòng `Line0-2` | [CODE UI/Runtime/InteractionPromptView.cs] |
| `SurvivalHotbar.EnsureCreated` dựng ô, vòng, số đếm, 6 gợi ý phím, guide lựu đạn | Có sẵn dưới `SurvivalHotbar`; trường serialized + class `Hint` | [CODE Survival/Runtime/SurvivalHotbar.cs] |
| `GrenadeAimGuide` tạo từng đoạn quỹ đạo bằng code | `First impact` + 1 mẫu `Flight arc template` (inactive); đoạn mới tạo bằng `Instantiate(segmentTemplate)` | [CODE Survival/Runtime/GrenadeAimGuide.cs] |
| `SquadHUD.Build` dựng canvas và 3 hàng | `SquadHUDCanvas/SquadPanel/SquadMember_1..3` có sẵn | [CODE UI/Runtime/SquadHUD.cs] |
| `MatchLoadingScreen.Attach` (gọi từ `LobbyUI`) dựng overlay | Component đặt sẵn trên `NetworkGameManager` ở MainMenu và GameScene, overlay `Match loading` dùng sprite `ExperimentFacilityMenu.png`; đăng ký sự kiện trong `OnEnable/OnDisable` | [CODE UI/Runtime/MatchLoadingScreen.cs] [CODE UI/Runtime/LobbyUI.cs] |
| `SettingsUI.EnsureHudOpacitySlider/EnsureGuidanceBindings` | Hàng HUD opacity và 3 nút phím guidance có sẵn trong `SettingsPanel.prefab` (748 → 887 object, không mất object nào) | [CODE UI/Runtime/SettingsUI.cs] [SCENE SettingsPanel.prefab] |
| `UiVisualVerification` (Editor) `AddComponent<SurvivalHotbar>` | Dùng hotbar đã có trong scene | [CODE UI/Editor/UiVisualVerification.cs:77] |

## Object HUD cũ (task 5.1)
Không xoá object nào. `HealthReadabilityPlate`, `HealthFrame`, `WeaponFrame`, `AmmoSeparator`, `InfectionPanel` không có tham chiếu serialized từ ngoài, nhưng vẫn được tra theo tên trong `TacticalUiWorkshop.cs` (tool Editor) và `HudReviewCapture.cs`. `InfectionPanel` còn chứa `infectionFill` đang được dùng. `AmmoType`, các ô đếm legacy và cha của fire/aim prompt cũng được tham chiếu. Tất cả được giữ và lưu ở trạng thái inactive, đúng như trạng thái code cũ để lại lúc chạy.

## Kiểm tra đã chạy
- 6 check tự động của spec, tất cả exit 0:
  - `compile`: OK.
  - `no-runtime-ui`: OK. Không còn `new GameObject(`, `AddComponent`, `CombatHudArt.Rect/Text/...` hay `Instantiate(` trong 8 file của đợt này (trừ `Instantiate(segmentTemplate)`).
  - `no-runtime-material`: OK.
  - `legacy-entry-points`: OK.
  - `match-loading-editmode`: `FPS.Tests.MatchLoadingTests` 7/7 Passed.
  - `clean-scene`: OK.
- Override của các instance `SettingsPanel` (task 5.2): MainMenu và GameScene không có override `m_IsActive = 0` nào nhắm vào prefab, không có object bị xoá. LobbyScene không dùng `SettingsPanel`.
- So sánh hierarchy "trước/sau" (task 6.2, dump Play Mode, lazy pieces được ép dựng ở bản "trước"):
  - LobbyScene: giống hệt.
  - GameScene, mọi khác biệt đều có giải thích:
    - `Canvas/InteractionPrompt` đổi tên thành `Canvas/InteractionPromptView`; nội dung `Line0-2` giống nhau.
    - Thêm `Canvas/Grenade aim guide`, `First impact`, `Flight arc template`. Bản cũ chỉ tạo guide khi có inventory nên dump "trước" không có.
    - `ADSReflexReticle` active 1 → 0. Bản "trước" bị ép tạo nên đang bật; bản "sau" lưu ở trạng thái tắt, đúng trạng thái sau khi `SetAimHudVisible` chạy.
    - `SquadHUDCanvas` được lưu với RectTransform size 0 / scale 0. Đây là canvas đang tắt; Unity tự tính lại khi bật.
    - Các hàng Settings trong GameScene có sẵn (bản cũ chỉ dựng khi mở Settings).
  - MainMenu: so sánh bằng ảnh Settings tab Input (xem phần Chưa kiểm chứng về dump).
- [PLAYTEST host + client] Build lại `Builds/CampaignPeer` (Build Finished, Result: Success), Editor làm host:
  - `MatchLoadingHostTests.CoopDeployHandOffOnHostAndRemoteClient`: Passed (60.8 s).
  - `MatchLoadingHostTests.SoloDeployValidatesReadyAndHandsOverlayToInsertion`: Passed (25.0 s).
  - `JournalGuidanceAcceptanceTests.CoOpJournalKeepsRunningOnHostAndClient`: **không kết luận được** (xem bên dưới).
  - Log host không có `NullReferenceException`, `MissingReferenceException`, `UnassignedReferenceException` hay `[HUD] No ... preset` từ code đợt này. Chỉ có dòng thông tin "Destroying duplicate instance of SettingsManager" (cũng có ở các lần chạy "trước").
- [PLAYTEST screenshot] Ảnh "sau" chụp bằng đúng 3 lần chạy như bước "trước", tất cả Passed: `HudReviewCapture.CaptureGameplayHud` (106 s, host + client), `MatchLoadingHostTests.CaptureLoadingAndGrenadeOffscreen` (41 s), `HudReviewCapture.CaptureChaptersAndAds` (126 s). Ảnh nằm trong `Reports/SceneAuthoring-P2/{before,after}/{gameplay,loading,ads}`, cùng số file (31/18/30).
  - So pixel từng cặp ảnh 1080p và 4K (ngưỡng sai khác > 24/255):
    - Giống hệt: loading overlay 1080p/4K, chờ squad, đường ngắm lựu đạn 1080p/4K, `aim-00..07` và `aim-11`, explore/missions/device/reader-toast ở host, ads-lab, ads-northbridge.
    - Khác dưới 0,6% diện tích: phụ đề radio đang chạy (`ads-factory`, `busy`, `ready-prompt`, `grenade-before-equip`, `aim-08..10`), đồng hồ debrief (01:11 so với 01:03), toast tạm thời ("Interaction interrupted", "Checkpoint restored"), và gợi ý cam ở `client-explore`. Gợi ý này chỉ hiện sau 25 s không tiến triển [CODE Missions/Runtime/CampaignTypes.cs:246], nên phụ thuộc thời điểm chụp. Kiểu chữ (shadow/outline từ preset mới), vị trí và kích thước của mọi mảnh HUD trùng nhau.
  - Ảnh Settings (tab Audio): chỉ khác trạng thái hover của hàng Music Volume.
- [SCENE] Ảnh edit mode của `SettingsPanel` (MainMenu) ở 1920x1080 và 3840x2160, lưu trong `Reports/SceneAuthoring-P2/after/editor/`:
  - Tab Controls có đủ 4 hàng phím guidance đã bake (Grenade, Switch grenade, Use medkit, Use antidote).
  - Tab Graphics có hàng HUD panel opacity.
  - Công cụ kiểm tra báo 3 lỗi tràn chữ ở tiêu đề (`OUTBREAK`, `PROTOCOL`, `SETTINGS`). Đây là chữ tiêu đề có sẵn, không thuộc đợt này.

## Chưa kiểm chứng / lưu ý
- **Test journal co-op**: lần đầu fail ngay vì Game view chưa ở chế độ Play Unfocused. Sau khi chạy menu `Tools/FPS/Verification/Prepare Journal Play Unfocused`, host và peer vào được Factory Exploring, nhưng ảnh native Game view ra toàn đen, rồi test treo ở `WaitForEndOfFrame` hơn 15 phút. Mình đã dừng Play Mode và tắt peer còn sót lại. Nguyên nhân có vẻ là Game view không render khi Editor chạy nền [INFERENCE]; chưa chứng minh được là không liên quan đến đợt này. Cần chạy lại khi Game view đang hiển thị.
- **Dump MainMenu "trước" bị mất**: mình đã ghi đè nó khi thử menu dump bằng tay. So sánh MainMenu dựa vào ảnh Settings tab Input: ảnh "sau" 1080p có cùng kích thước file với ảnh "trước" (328 873 byte).
- **Ảnh "trước" dùng bản peer build của đợt 1**, không build lại ở bước 1.2 như task ghi. Bản peer đã được build lại trước khi chạy test "sau".
- **Bản peer "sau" chứa cả thay đổi chưa commit của task khác** (`CampaignHUD*.cs`, `CampaignMissionController.cs`), vì build lấy từ working tree.
- **`TacticalUiWorkshop`** là tool Editor cũ dựng lại HUD theo tên. Nếu chạy nó trên GameScene, nó có thể đè lên bản đã bake. Đợt 5 nên xem lại hoặc gỡ tool này.
- **Xung đột GameScene có thể xảy ra** với task `helicopter-rappel-sequence` nếu task đó cũng đang sửa `GameScene.unity`. Diff của đợt này chỉ chạm các object HUD/UI, không chạm trực thăng hay rappel.
- Màn "survival" của `UiVisualVerification` (edit mode) không dùng được làm bằng chứng: nó hiện thẻ rich text thô ở các ô legacy và hotbar chưa bật. Thanh quick-use được kiểm chứng bằng ảnh Play Mode ở trên.
- Test runner thay đổi `LiberationSans SDF - Fallback.asset` sau mỗi lần chạy; mình đã trả file về bản đã commit.
- Ảnh review trong `Reports/SceneAuthoring-P2/` sẽ được xoá sau khi chủ dự án xem xong.

# Rà soát bỏ tối đa code C# — Chuyển về Scene, Prefab, Animator, Timeline & ScriptableObject

- **Ngày rà soát:** 2026-12-09
- **Tiêu chí:** Chỉ giữ lại C# cho những gì **không code thì không làm nổi** (server authority/Netcode, luật gameplay, vật lý/raycast/NavMesh, AI quyết định, binding dữ liệu động lên HUD, input/screen stack). Mọi thứ con người làm trong Unity Editor (**Scene, Prefab, GameObject/Socket, Animator Controller/BlendTree/AvatarMask/AnimationEvents, Unity Timeline/Cinemachine, ParticleSystem/Material/Light/LODGroup, UGUI Anchors/LayoutGroup/ContentSizeFitter/TMP StyleSheet, ScriptableObject**) đều loại khỏi code.
- **Phạm vi:** Toàn bộ **261 file C#** (**52.393 dòng**) gồm 260 file trong `Assets/FPS/` và 1 file trong `Assets/Editor/UPMEnvironmentBootstrap.cs` (không tính `Assets/Tests/` và `Assets/ThirdParty/`).
- **Nguồn chứng cứ:**
  - **Đồ thị tri thức (Codebase Memory):** Đã cập nhật lại bản index mới `E-Unity-Project-FPS-Assets-FPS` (**12.566 nodes, 44.779 edges**, 272 file, `skipped_count: 0`, `status: indexed`), thay cho bản cũ `FPS-Assets` từ 12/11/2026 (9.334 nodes / 193 file C#).
  - **Đối chiếu Scene / Prefab / Asset:** Tại thời điểm rà soát, Unity Editor đang mở `MainMenu` nhưng REST server của Unity-Skills đang dừng (không lắng nghe cổng 8090–8100), nên toàn bộ tham chiếu GUID của 261 script đã được quét trực tiếp từ `.unity`, `.prefab`, `.asset`, `.inputactions` hiện tại trên đĩa (chỉ đọc, không sửa asset).
  - **Memory dự án:** Đã đối chiếu `C:\Users\hieud\.claude\projects\E--Unity-Project-FPS\memory\MEMORY.md` cùng các ghi chú `gamescene-audit-gotchas.md`, `campaignhud-authoring-constraints.md`, `hud-full-info-preference.md`, `repo-cleanup-removed-tests.md`, `no-self-made-signage.md` và `Reports/2026-12-09-factory-insertion-timeline.md`.

---

## 1. Tổng quan số liệu

| Phân loại | Số file | Tỷ lệ file | Ước tính dòng cắt bỏ | Ghi chú |
|---|---:|---:|---:|---|
| **1. XÓA HẲN (Delete entirely)** | **82** *(83 nếu bỏ cả `BuildIdentityWriter`)* | 31,4% | **~9.890 dòng** | Code chết, tool sinh UI/audio/pose một lần, QA/Benchmark nằm trong Runtime, pose/IK/animation/layout viết bằng tay |
| **2. CẮT GIẢM MẠNH (Chuyển sang Editor)** | **94** | 36,0% | **~10.036 dòng** | Giữ khung logic/netcode, rút toàn bộ tạo GameObject, tính RectTransform, tua frame animation, tự phát audio/VFX, hardcode nội dung |
| **3. GIỮ LẠI (Bắt buộc phải code)** | **85** | 32,6% | ~0 dòng | Server authority, NGO payload/snapshot, prediction/reconciliation, lag compensation, AI/NavMesh, physics, HUD binder mỏng |
| **TỔNG TOÀN DỰ ÁN** | **261 → ~179 file** | **100%** | **~19.926 / 52.393 dòng (~38,0%)** | Cắt gọn gần 40% mã nguồn và ~1/3 số file |

### Phân bố theo từng nhóm chức năng

| Nhóm | Số file | Tổng dòng | Xóa hẳn (file / dòng) | Cắt mạnh (file / dòng bỏ) | Giữ lại (file) |
|---|---:|---:|---:|---:|---:|
| Characters + Survival | 61 | 14.179 | 16 file / 1.985L | 21 file / ~2.499L | 24 file |
| Missions (non-HUD) + World + Interaction + Audio | 57* | 9.215* | 22 file / 3.127L | 22 file / ~1.570L | 13 file* |
| UI + CampaignHUD (`CampaignHUD*.cs` + `Reader*View.cs`) | 65 | 10.609 | 27 file / ~2.555L | 19 file / ~1.555L | 19 file |
| Weapons + AI + Networking + Core + Input + `Assets/Editor` | 78 | 18.390 | 17 file / 2.223L | 32 file / ~4.412L | 29 file |
| **TỔNG ĐÃ KHỬ TRÙNG** | **261** | **52.393** | **82 file / ~9.890L** | **94 file / ~10.036L** | **85 file** |

*\*4 file `Reader*View.cs` (73 dòng) đã được gộp về nhóm UI + CampaignHUD để không đếm trùng.*

---

## 2. 7 "Dấu vân tay AI" lộ rõ nhất trong dự án hiện tại

Đây là 7 nhóm mã khiến bất kỳ lập trình viên Unity nào nhìn vào cũng thấy ngay "làm bằng code thay vì làm bằng Editor":

1. **Tự viết 3 bộ 2-Bone IK + Muscle Solver + PlayableGraph bằng C# thay cho Animator Controller & AnimationClip:**
   - `PlayerDownedPose.cs` (285L) brute-force `HumanPoseHandler` từ `-1..+1` step `0.02` và giải IK 2 xương từng frame.
   - `PlayerSidearmHoldPose.cs` (46L) lưu snapshot góc xoay từng xương tay/ngón tay để ép đè mỗi `LateUpdate`.
   - `PlayerLifePresenter.cs` (557L) dựng `PlayableGraph`, hot-swap `animator.avatar` + `Rebind()`, vá xương `_Ndl` và ép súng vào `"R_WeaponMaster"` bằng code.
   - `HelicopterRappellerPose.cs` (168L) tự giải IK bám dây + tự viết 4 bước đi bộ bằng `Mathf.Sin`.
   - `SurvivalArmPose.cs` (46L) + `SelfInjectionAnimation.cs` (87L) + `SurvivalPresentation.cs` (172L) + `GrenadeThrowAnimation.cs` (148L) tự xoay xương tay, dựng `PlayableGraph`, lắc ống tiêm/medkit bằng `Mathf.Sin`.
   - `EnemyHitReactionPresenter.cs` (241L) xoay xương zombie bằng `Quaternion.AngleAxis` sau Animator thay cho Additive Hit Layer.
2. **Cutscene & Camera vẫn chủ yếu là công thức thời gian trong C#:**
   - Dù đã chuyển đường bay và 4 shot của Factory sang `FactoryInsertion.playable`, `HelicopterInsertionRappel.cs` (469L) vẫn quay cánh quạt (`t * 1440f`), deform lưới dây từng frame bằng CPU (`HelicopterInsertionRope.cs`, 88L), `Resources.Load("InsertionCabinScreen")`, tô tối nội thất bằng `MaterialPropertyBlock`, tự nội suy vị trí/pitch/roll 4 nhân vật và **ghi đè ngược tọa độ cha + LookAt của cả 4 `CinemachineCamera`** mỗi frame!
   - `CampaignEndingPresentation.cs` (24L), `CampaignViewFocus.cs` (80L), `InsertionAudio.cs` (112L), `ColdLedgerCinematicController.cs` (17L), `MenuSceneMotion.cs` (33L), `MainMenuAtmosphere.cs` (32L), `FirstPersonHeadBob.cs` (268L) đều là lerp/sin trong `Update`/`LateUpdate` thay cho Timeline/Cinemachine/AnimationClip.
3. **Dựng và căn layout UGUI bằng tọa độ pixel C# thay cho Prefab + Anchors + LayoutGroup:**
   - `HudLayout.cs` (208L) chứa cả mini UI framework (`new GameObject`, `AddComponent<TextMeshProUGUI/Image/Outline>`, đặt từng pixel `Place(x, y, w, h)`).
   - `HUDManager.cs` (1.093L), `CampaignHUD*.cs` (2.123L), `CampaignStatusUI.cs` (326L), `TeamInventoryUI.cs` (682L), `InGameMenuUI.cs` (274L), `InteractionPromptView.cs` (192L), `SurvivalHotbar.cs` (181L), `LobbyUI.cs` (352L) gọi `GetPreferredValues`, `ForceMeshUpdate`, `Instantiate` nhân bản nút/tab/stain ở runtime, chạy binary-search căn độ rộng text (`BalancedWidth`), và tính toán lại `RectTransform` trong `LateUpdate`.
   - Hàng loạt script ép theme/font/màu/hover ở runtime: `HighContrast.cs` (148L), `SelectedUiTypography.cs` (64L), `SelectedUiTheme.cs` (76L), `HudSkin.cs` (77L), `TacticalUiTheme.cs` (38L), `MenuTheme.cs` (32L), `SurvivalMenuItem.cs` (71L), `MenuRowFocus.cs` (34L), `CampaignDocumentFonts.cs` (67L — tạo `TMP_FontAsset` ở runtime!), `EdgeIndicatorLayout.cs` (90L).
4. **Súng tự tua frame Animator, tự tính ADS bằng ma trận, tự lập lịch âm thanh nạp đạn trong C#:**
   - `Weapon.cs` (1.682L) + `WeaponManager.cs` (900L) + `WeaponReloadTimeline.cs` (89L) + `WeaponAudio.cs` (178L) + `UnrealRecoilCurve.cs` (108L) + `RecoilPopBuffer.cs` (82L) đang làm lại công việc của **Animator Controller**, **AnimationEvents**, **Weapon Prefab socket**, và **`UnityEngine.AnimationCurve`**.
5. **14 file Editor generator một lần + QA/Benchmark/Probe để sót trong Runtime:**
   - Editor generator còn nằm lại: `TacticalUiWorkshop.cs` (748L), `GameAudioSetup.cs` (503L — dùng Reflection vào internals `UnityEditor`), `PlayerKneeTools.cs` (283L), `NavMeshReachProbe.cs` (269L), `PlayerLifeClipImport.cs` (245L), `UiVisualVerification.cs` (137L), `DirectorBenchmarkBuild.cs` (129L), `EnemyHitReactionTools.cs` (124L), `UPMEnvironmentBootstrap.cs` (112L), `DropdownTemplateUtility.cs` (105L), `PickupOutlineBaker.cs` (62L), `CampaignPeerBuild.cs` (42L), `SurvivalUiArt.cs` (34L), `SurvivalUiVerification.cs` (18L).
   - QA/Benchmark/Telemetry chạy trong **Runtime**: `DirectorBenchmark.cs` (631L), `CampaignPeerProbe.cs` (545L), `DirectorBenchmarkBootstrap.cs` (190L), `BalanceTrace.cs` (182L), `DirectorEvaluationCsv.cs` (70L), `AIDirector.Trace.cs` (55L), `ProductMigration.cs` (244L — P/Invoke Registry Win32).
6. **Code chết 100% (0 tham chiếu Scene/Prefab) & hệ thống song song cũ chưa gỡ:**
   - `DistanceRenderController/Settings/Target` (416L — tự viết lại LODGroup & Occlusion Culling, 0 tham chiếu!), `FactoryPitFillLighting.cs` (22L, 0 tham chiếu), `ItemOutline.cs` (101L, 0 tham chiếu), `Bullet.cs` (29L, 0 tham chiếu), `EnemyHitbox.cs` (18L, 0 tham chiếu), `DamageFilter.cs` (21L, 0 tham chiếu), `SI_Spitter.cs` (26L), `SI_Stalker.cs` (26L), `AdaptiveDifficultyPolicyAsset.cs` (68L, 0 `.asset`), `InfluenceMapManager.cs` (373L — đã bị Campaign bypass nhưng vẫn chạy trong `GameScene`!), nhánh Legacy Director trong `AIDirector.cs` (~280L), nhánh Legacy `shots[]` trong `RecoilPattern.cs` (~145L — 6/6 asset dùng curves), các field HUD chết trong `HUDManager.cs` và `CampaignHUD.cs`.
7. **Hardcode dữ liệu, âm thanh, ánh sáng, hiệu ứng thay cho Prefab/Asset:**
   - `CampaignTextHighlight.cs` (285L) biên dịch >80 Regex tô màu câu chuyện thay cho `TMP_StyleSheet`.
   - `SurvivalEffects.cs` (237L) sửa `ParticleSystem` và `AudioSource` trong C# + gọi `flames.Emit()` thủ công bằng 21 raycast.
   - `BrightnessApplier.cs` (109L) + `BrightnessResources.cs` (11L) tạo `PostProcessVolume`/`PostProcessProfile`/`PostProcessLayer` ở runtime thay vì đặt sẵn trên Scene/Camera Prefab.
   - `GrenadeAimGuide.cs` (136L) `Instantiate` 115 UI `Image` vẽ đường ném thay cho 1 `LineRenderer`.
   - `AudioManager.cs` + `GameMusic.cs` dùng tên scene (`"MainMenu"`, `"LobbyScene"`) để bật nhạc và ambience thay vì đặt `AudioSource` ngay trong từng Scene.

---

## 3. Danh sách chi tiết từng file cần XÓA HẲN (82 file — ~9.890 dòng)

### A. Nhóm 0 rủi ro gameplay — Xóa ngay được (Code chết, QA/Benchmark trong Runtime, Editor generator cũ) — **31 file, ~4.782 dòng**

| # | File | Dòng | Lý do xóa (chứng cứ) | Thay thế trong Unity Editor |
|---|---|---:|---|---|
| 1 | `Assets/FPS/Features/World/Runtime/DistanceRenderController.cs` | 158 | 0 ref Scene/Prefab/C# (chết 100%). Tự viết lại LOD/culling. | `LODGroup` + Occlusion Culling + Quality Shadow Distance |
| 2 | `Assets/FPS/Features/World/Runtime/DistanceRenderSettings.cs` | 152 | 0 ref `.asset`, chỉ dùng bởi file trên. | Xóa cùng `DistanceRenderController` |
| 3 | `Assets/FPS/Features/World/Runtime/DistanceRenderTarget.cs` | 106 | 0 ref Scene/Prefab, chỉ dùng bởi file trên. | `LODGroup` + `Animator.cullingMode` + `ParticleSystem.cullingMode` |
| 4 | `Assets/FPS/Features/World/Runtime/FactoryPitFillLighting.cs` | 22 | 0 ref Scene/Prefab/C#. Hack copy `lightmapIndex`. | Bật Static `Contribute GI` + bake Lighting |
| 5 | `Assets/FPS/Features/Interaction/Runtime/ItemOutline.cs` | 101 | 0 ref Scene/Prefab, đã thay bằng `SurvivalPickupPresentation`. | Shader outline (nếu cần pulse dùng `_Time.y` trong shader) |
| 6 | `Assets/FPS/Features/Weapons/Runtime/Bullet.cs` | 29 | Chỉ nằm trên `bulletHole.prefab` (0 ref toàn dự án). | Xóa cả `bulletHole.prefab` |
| 7 | `Assets/FPS/Features/Characters/Enemies/Runtime/EnemyHitbox.cs` | 18 | 0 ref Prefab/Scene (legacy subclass của `HitboxSegment`). | Dùng `HitboxSegment`, bỏ 3 dòng fallback ở `WeaponFireHandler.cs:784` |
| 8 | `Assets/FPS/Features/Core/Runtime/Combat/DamageFilter.cs` | 21 | 0 ref Scene/Prefab/Asset toàn dự án. | Xóa + bỏ check ở `WeaponFireHandler.cs:803` |
| 9 | `Assets/FPS/Features/Characters/Enemies/Runtime/SpecialInfected/SI_Spitter.cs` | 26 | Stub rỗng (`CanUseAbility => false`), 0 ref Prefab. | Chỉ tạo khi thực sự làm enemy này |
| 10 | `Assets/FPS/Features/Characters/Enemies/Runtime/SpecialInfected/SI_Stalker.cs` | 26 | Stub rỗng (`CanUseAbility => false`), 0 ref Prefab. | Chỉ tạo khi thực sự làm enemy này |
| 11 | `Assets/FPS/Features/AI/Runtime/AdaptiveDifficultyPolicyAsset.cs` | 68 | 0 `.asset` toàn dự án; lặp 27 field của `DynamicDifficultyPolicy`. | Nhúng `[Serializable] DynamicDifficultyPolicy` vào 1 SO duy nhất |
| 12 | `Assets/FPS/Features/AI/Runtime/InfluenceMapManager.cs` | 373 | Hệ spawn 2D cũ bị Campaign bypass (`AIDirector.cs:551`), vẫn tốn CPU trong `GameScene`. | Dùng `DirectorSpawnAnchor` trong Scene, gỡ khỏi `GameScene` |
| 13 | `Assets/FPS/Features/AI/Runtime/DirectorBenchmark.cs` | 631 | Benchmark QA nằm trong Runtime (Reflection, ép 960x540, `Application.Quit`). | Xóa hoặc chuyển ra `Assets/Tests/` |
| 14 | `Assets/FPS/Features/AI/Runtime/DirectorBenchmarkBootstrap.cs` | 190 | `[RuntimeInitializeOnLoadMethod]` + P/Invoke `kernel32.dll` cho benchmark. | Xóa cùng `DirectorBenchmark` |
| 15 | `Assets/FPS/Features/AI/Runtime/DirectorEvaluationCsv.cs` | 70 | Xuất CSV phục vụ audit D1-04 nằm trong Runtime. | Xóa hoặc chuyển sang `Assets/Tests/` |
| 16 | `Assets/FPS/Features/AI/Runtime/AIDirector.Trace.cs` | 55 | Ghi CSV xuống ổ đĩa mỗi nhịp DDA trên server Runtime. | Xóa |
| 17 | `Assets/FPS/Features/Missions/Runtime/CampaignPeerProbe.cs` | 545 | Test harness client (Reflection, file IPC) nằm trong Runtime. | Chuyển sang `Assets/Tests/` hoặc dùng Multiplayer Play Mode |
| 18 | `Assets/FPS/Features/Missions/Runtime/BalanceTrace.cs` | 182 | Logger CSV QA (`BalanceBatch1`) ghi ổ đĩa mọi lượt chơi Runtime. | Xóa (+ gỡ lời gọi trong `CampaignMissionController.Tank.cs`...) |
| 19 | `Assets/FPS/Features/Audio/Runtime/QaAudioAssemblyInfo.cs` | 3 | `InternalsVisibleTo` chỉ phục vụ QA audio test. | Xóa khi dọn hook QA |
| 20 | `Assets/FPS/Features/UI/Runtime/ProductMigration.cs` | 244 | Migration 1 lần từ tên cũ `"FPS"` dùng P/Invoke Win32 Registry. | Chốt `PlayerSettings.productName`, bỏ migration cũ |
| 21 | `Assets/FPS/Features/UI/Runtime/MainMenuAtmosphere.cs` | 32 | Lắc `Background`/`Atmosphere` bằng `Mathf.Sin`, cả 2 đã bị tắt do dùng 3D `MenuBackdrop`. | Xóa (nếu cần dùng `AnimationClip` lặp) |
| 22 | `Assets/FPS/Features/UI/Editor/TacticalUiWorkshop.cs` | 748 | AI UI generator 1 lần dựng toàn bộ Menu/Lobby/Settings/Pause bằng code. | Chỉnh trực tiếp trong Scene & Prefab |
| 23 | `Assets/FPS/Features/UI/Editor/UiVisualVerification.cs` | 137 | Tool chụp ảnh kiểm duyệt UI 1 lần. | Xem trực tiếp Game View / Device Simulator |
| 24 | `Assets/FPS/Features/UI/Editor/DropdownTemplateUtility.cs` | 105 | Helper chỉ dùng bởi `TacticalUiWorkshop`. | Author `TacticalDropdown.prefab` |
| 25 | `Assets/FPS/Features/UI/Editor/SurvivalUiArt.cs` | 34 | Helper chỉ dùng bởi `TacticalUiWorkshop`. | Gán Sprite & 9-slice trực tiếp trên `Image` |
| 26 | `Assets/FPS/Features/UI/Editor/SurvivalUiVerification.cs` | 18 | Wrapper cho `UiVisualVerification`. | Xóa |
| 27 | `Assets/FPS/Features/Audio/Editor/GameAudioSetup.cs` | 503 | Generator 1 lần dùng Reflection sửa AudioMixer & Prefab. | AudioMixer Window + Unity Presets + Inspector |
| 28 | `Assets/FPS/Features/Characters/Editor/PlayerKneeTools.cs` | 283 | Tool 1 lần vòng qua Blender tạo blendshape vá đầu gối cho `PlayerDownedPose`. | Sửa trực tiếp FBX/clip trong Blender |
| 29 | `Assets/FPS/Features/Characters/Editor/PlayerLifeClipImport.cs` | 245 | Tool 1 lần dùng Reflection ép `ModelImporter.humanDescription`. | Chỉnh FBX Import Settings (Rig = Humanoid) trong Inspector |
| 30 | `Assets/FPS/Features/Characters/Editor/EnemyHitReactionTools.cs` | 124 | Tool 1 lần di chuyển `BloodSprayEffect` và gắn component. | Chỉnh trực tiếp trên Base Enemy Prefab |
| 31 | `Assets/FPS/Features/Missions/Editor/NavMeshReachProbe.cs` | 269 | Tool probe QA 1 lần hardcode tên object `GameScene`. | AI Navigation Window / chuyển vào `Assets/Tests/` |
| 32 | `Assets/FPS/Features/Missions/Editor/DirectorBenchmarkBuild.cs` | 129 | Menu build 1 lần cho benchmark. | Unity 6 Build Profiles |
| 33 | `Assets/FPS/Features/Missions/Editor/CampaignPeerBuild.cs` | 42 | Menu build 1 lần hardcode path `Builds/CampaignPeer/FPS.exe`. | Unity 6 Build Profiles |
| 34 | `Assets/FPS/Features/Missions/Editor/PickupOutlineBaker.cs` | 62 | Tool 1 lần nhân bản mesh tạo viền pickup. | 2-pass Outline Material hoặc author sẵn trên Prefab |
| 35 | `Assets/Editor/UPMEnvironmentBootstrap.cs` | 112 | Workaround env máy cá nhân + `Process.Kill("UnityPackageManager")`. | Thiết lập biến môi trường OS ngoài repo |

*(Ghi chú: Tổng mục A thực tế là **35 file / ~5.400 dòng** có thể dọn gần như ngay lập tức!)*

### B. Xóa hẳn bằng cách thay bằng Animator / AnimationClip / Timeline / Cinemachine — **19 file, ~1.716 dòng**

| # | File | Dòng | Đang code cái gì? | Thay thế chuẩn Unity Editor |
|---|---|---:|---|---|
| 36 | `Assets/FPS/Features/Characters/Player/Runtime/PlayerDownedPose.cs` | 285 | Brute-force `HumanPoseHandler` muscles + tự viết 2-bone IK ngắm súng lục. | `AnimationClip` `Downed_Fall`/`Downed_Idle` + UpperBody AvatarMask + Aim BlendTree / Animation Rigging |
| 37 | `Assets/FPS/Features/Characters/Player/Runtime/PlayerSidearmHoldPose.cs` | 46 | SO lưu snapshot quaternion xương tay/ngón tay để ép đè mỗi frame. | `AvatarMask` (`Arms_Fingers.mask`) + WeaponSocket dưới xương `RightHand` trên Prefab |
| 38 | `Assets/FPS/Features/Characters/Player/Runtime/PlayerLifeAnimationSet.cs` | 60 | Bảng tra clip cho `PlayableGraph` thủ công. | Sub-State Machine `Death` trong Animator Controller + `DownedCameraAnchor` trên Prefab |
| 39 | `Assets/FPS/Features/Characters/Player/Runtime/FirstPersonHeadBob.cs` | 268 | 24 hằng số `Mathf.Sin`/`Cos` lắc camera/súng/nghiêng người. | `Animator` 1D BlendTree trên `CameraBobPivot`/`WeaponBobPivot` hoặc Cinemachine Noise Profile |
| 40 | `Assets/FPS/Features/Characters/Enemies/Runtime/EnemyHitReactionPresenter.cs` | 241 | Xoay xương zombie mỗi `LateUpdate` + tắt `loop` particle máu lúc runtime. | Additive Hit Layer trong Enemy Animator Controller + tắt `Looping` trên `BloodSprayEffect.prefab` |
| 41 | `Assets/FPS/Features/Survival/Runtime/SurvivalArmPose.cs` | 46 | Bộ 2-bone IK viết tay thứ 3 trong dự án. | UpperBody `AnimationClip` hoặc `Animation Rigging` |
| 42 | `Assets/FPS/Features/Survival/Runtime/SelfInjectionAnimation.cs` | 87 | Dựng `PlayableGraph` + `Instantiate` viewmodel + ẩn tay bằng code. | 2 State `SelfInject`/`SelfHeal` (Motion Time = `UseProgress`) ngay trong FP Animator Controller |
| 43 | `Assets/FPS/Features/Survival/Runtime/SurvivalPresentation.cs` | 172 | Lắc medkit/antidote bằng `Mathf.Sin`, IK ném lựu đạn, rung camera `Sin(97t)`. | Prop đặt sẵn trên Hand Socket + `AnimationClip` + Cinemachine Impulse |
| 44 | `Assets/FPS/Features/Missions/Runtime/HelicopterRappellerPose.cs` | 168 | 2-bone IK bám dây + 4 bước đi bộ bằng `Mathf.Sin` + `SampleAnimation`. | `AnimationClip` (FastRope/Land/Equip/Walk) trên Timeline `AnimationTrack` |
| 45 | `Assets/FPS/Features/Missions/Runtime/HelicopterInsertionRope.cs` | 88 | Deform vertex mesh dây trên CPU mỗi frame bằng sóng sin. | Vertex Shader (HLSL/ShaderGraph) hoặc skinned rope `AnimationClip` trên Timeline |
| 46 | `Assets/FPS/Features/Missions/Runtime/ColdLedgerCinematicController.cs` | 17 | Poll `Update()` chỉ để bật/tắt `CinematicInputBlocked`. | Timeline `SignalReceiver` hoặc đọc trực tiếp `CampaignMissionController.BlocksInput` |
| 47 | `Assets/FPS/Features/Missions/Runtime/CampaignEndingPresentation.cs` | 24 | Lerp camera kết màn bằng `LateUpdate`. | Unity Timeline + `CinemachineCamera` |
| 48 | `Assets/FPS/Features/Missions/Runtime/CampaignViewFocus.cs` | 80 | SmoothStep camera tới màn hình 3D + lặp ẩn mọi `Renderer` tay. | `CinemachineCamera` (blend 0.3s) + Camera Culling Mask ẩn layer FirstPerson |
| 49 | `Assets/FPS/Features/Audio/Runtime/InsertionAudio.cs` | 112 | Đồng hồ poll timestamp cửa trực thăng + `FindObjectsByType<AudioListener>`. | Timeline `AudioTrack` + `ActivationTrack` cho AudioListener |
| 50 | `Assets/FPS/Features/Weapons/Runtime/WeaponReloadTimeline.cs` | 89 | Tua tay `ReloadNormalizedTime` từng frame cho shotgun/magazine. | Animator Controller (`ReloadStart → ReloadLoop → ReloadEnd`) + AnimationEvents |
| 51 | `Assets/FPS/Features/Weapons/Runtime/UnrealRecoilCurve.cs` | 108 | Tự viết lại spline Hermite & tìm cực trị. | `UnityEngine.AnimationCurve` có sẵn trong Inspector |
| 52 | `Assets/FPS/Features/Weapons/Runtime/RecoilPopBuffer.cs` | 82 | Buffer đa xung chỉ cho 1 cú giật camera 0.13s. | 1 `AnimationCurve` đơn hoặc Cinemachine Impulse |
| 53 | `Assets/FPS/Features/UI/Runtime/MenuSceneMotion.cs` | 33 | Trôi camera menu bằng `Mathf.Sin` + nhấp nháy đèn `PerlinNoise`. | `AnimationClip` lặp trên Camera & `Light.intensity` trong Scene |
| 54 | `Assets/FPS/Features/UI/Runtime/EdgeIndicatorLayout.cs` | 90 | Tính hình elip & `RectMask2D` bằng toán pixel để đặt vệt trúng đạn. | `DirectionalDamageIndicator.prefab` pivot `(0.5,0.5)` xoay bằng `localRotation` |

### C. Xóa hẳn bằng cách chuyển sang UGUI Prefab / Scene / TMP / ScriptableObject / PhysicsMaterial — **28 file, ~2.774 dòng**

| # | File | Dòng | Đang code cái gì? | Thay thế chuẩn Unity Editor |
|---|---|---:|---|---|
| 55 | `Assets/FPS/Features/UI/Runtime/HudLayout.cs` | 208 | Dựng `HudSafeArea`, `new GameObject`, `AddComponent<TMP/Image/Outline>`, tọa độ pixel cứng. *(Giữ 6 dòng `GameplayVisible`/`SecondaryReduced` chuyển sang `UiStateStack`.)* | Author trực tiếp trên Canvas/Prefab bằng Anchors, `LayoutGroup`, `ContentSizeFitter` |
| 56 | `Assets/FPS/Features/UI/Runtime/HighContrast.cs` | 148 | Duyệt toàn bộ Canvas trong `LateUpdate`, tự `AddComponent<Outline>()`, đổi material theo tên. | Bake TMP Outline material preset trên Prefab (hoặc 1 shared material) |
| 57 | `Assets/FPS/Features/UI/Runtime/BrightnessApplier.cs` | 109 | Poll `Camera.main`, `AddComponent<PostProcessLayer/Volume>`, `CreateInstance<PostProcessProfile>`. *(Giữ ~5 dòng set `postExposure.value` trong `SettingsManager`.)* | Gắn sẵn `PostProcessLayer` trên Camera Prefab & Global `PostProcessVolume` trên Scene/CoreServices |
| 58 | `Assets/FPS/Features/UI/Runtime/BrightnessResources.cs` | 11 | Chỉ để bơm `PostProcessResources` vào `AddComponent` ở trên. | Unity tự wire khi gắn `PostProcessLayer` trong Inspector |
| 59 | `Assets/FPS/Features/UI/Runtime/HudSkin.cs` | 77 | `Resources.Load` sprite/font, sơn `ColorBlock` cho Button bằng code. *(Chuyển 10 dòng `PanelOpacity` sang `SettingsManager` nếu giữ slider độ mờ.)* | Serialize Sprite/Font trực tiếp trên Prefab, chỉnh `Button.colors` trong Inspector |
| 60 | `Assets/FPS/Features/UI/Runtime/SelectedUiTheme.cs` | 76 | Singleton SO chứa 20+ sprite/font/size + hàm `Surface`/`Place` ép `RectTransform`. | Author trực tiếp trên Prefab; giữ 3–4 `[SerializeField] Color` cho trạng thái động |
| 61 | `Assets/FPS/Features/UI/Runtime/SelectedUiTypography.cs` | 64 | `LateUpdate` quét mọi `Graphic`, ép `fontSize` & `sizeDelta`. | `CanvasScaler` + TMP AutoSize + `ContentSizeFitter` |
| 62 | `Assets/FPS/Features/UI/Runtime/SurvivalMenuItem.cs` | 71 | Tự viết hover/focus color-lerp trong `Update()`. | `Button.transition = Animation` (Animator Controller chuẩn của UGUI) |
| 63 | `Assets/FPS/Features/UI/Runtime/MenuRowFocus.cs` | 34 | Tự viết hover/focus color-lerp cho dòng Settings. | `Animator` trên Settings Row Prefab |
| 64 | `Assets/FPS/Features/UI/Runtime/ButtonAudioFeedback.cs` | 56 | Script gắn từng nút để phát tiếng hover/click. | `EventTrigger` + `Button.onClick` → `AudioSource.PlayOneShot` (Mixer Group UI) trên Prefab |
| 65 | `Assets/FPS/Features/UI/Runtime/MenuHintBar.cs` | 45 | Poll `EventSystem.currentSelectedGameObject` mỗi `LateUpdate`. | `EventTrigger` (`PointerEnter`/`Select` → `HintLabel.set_text`) trên nút Prefab |
| 66 | `Assets/FPS/Features/UI/Runtime/MenuHint.cs` | 19 | Chỉ giữ chuỗi hint cho `MenuHintBar`. | Điền thẳng string trong `EventTrigger` trên nút Prefab |
| 67 | `Assets/FPS/Features/UI/Runtime/UiButtonSelectionResetter.cs` | 40 | Vá màu Selected bị kẹt sau khi click chuột. | Cấu hình state `Selected` của `Selectable`/`Animator` đúng trên Prefab |
| 68 | `Assets/FPS/Features/UI/Runtime/TacticalUiTheme.cs` | 38 | Hằng số màu, `sortingOrder`, `ReferenceResolution` bằng C#. | Đặt trực tiếp trên `Canvas`, `CanvasScaler`, `Button` trong Inspector |
| 69 | `Assets/FPS/Features/UI/Runtime/MenuTheme.cs` | 32 | Hằng số màu/cỡ chữ menu bằng C#. | Author trực tiếp trên Prefab |
| 70 | `Assets/FPS/Features/UI/Runtime/LeaveConfirmCopy.cs` | 52 | Bảng chữ cứng hộp thoại xác nhận thoát. | Điền trên `ConfirmDialog.prefab` / `[SerializeField]` / Localization Table |
| 71 | `Assets/FPS/Features/UI/Runtime/DisconnectNoticeCopy.cs` | 42 | Bảng chữ cứng thông báo mất kết nối. | `[SerializeField]` hoặc Unity Localization Table |
| 72 | `Assets/FPS/Features/UI/Runtime/DifficultyCopy.cs` | 15 | Bảng mô tả độ khó cứng. | Static `TMP_Text` trên `LobbyScene` + `StaticDifficultyProfileAsset` SO |
| 73 | `Assets/FPS/Features/Missions/Runtime/CampaignDocumentFonts.cs` | 67 | `Resources.Load<Font>` + `TMP_FontAsset.CreateFontAsset(1024,1024)` ở runtime! | Bake sẵn 4 `TMP_FontAsset` trong Editor và gán vào Reader Prefab |
| 74 | `Assets/FPS/Features/Missions/Runtime/CampaignTextHighlight.cs` | 285 | 85+ từ khóa story + >80 `Regex` chạy runtime để tô màu text. | `TMP_StyleSheet` (`<style="Danger">`) viết thẳng trong `CampaignContentCatalog` SO |
| 75 | `Assets/FPS/Features/Characters/Enemies/Runtime/SpecialSpatialAudio.cs` | 51 | Hardcode property `AudioSource` (`spatialBlend`, `rolloffMode`, `dopplerLevel`). | Chỉnh trực tiếp `AudioSource` trên Base Enemy Prefab (hoặc dùng `GameAudio.Play`) |
| 76 | `Assets/FPS/Features/Audio/Runtime/FootstepSurface.cs` | 12 | Component gắn lên sàn chỉ để giữ enum 3 loại bề mặt. | Dùng `Collider.sharedMaterial` (`PhysicsMaterial`) có sẵn trong Unity |
| 77 | `Assets/FPS/Features/AI/Runtime/TeamAnalyzer.cs` | 216 | Singleton riêng poll `PlayerProfiler` mỗi 10 frame chỉ có 3 caller nhỏ. | Gộp ~10 dòng helper vào `PlayerProfiler`, gỡ khỏi `GameScene` |
| 78 | `Assets/FPS/Features/Networking/Runtime/BuildIdentity.cs` | 81 | Đọc file `BuildIdentity.txt` + `[RuntimeInitializeOnLoadMethod]`. *(Nếu bỏ, xóa luôn `Missions/Editor/BuildIdentityWriter.cs` 103L.)* | Dùng `Application.version` + `NetworkProtocol.Version` |
| 79 | `Assets/FPS/Features/Networking/Runtime/NetworkGameplayPolicy.cs` | 28 | Trùng & lệch hằng số với `NetworkHardeningConfig`. | Gộp 4 hằng số vào `NetworkHardeningConfig` SO |
| 80 | `Assets/FPS/Features/Networking/Runtime/SpawnRequest.cs` | 22 | Struct bọc tham số thừa (field `clientId` còn không được đọc). | Truyền tham số mặc định trong `NetworkSpawnManager.TryGetSpawnPose` |
| 81 | `Assets/FPS/Core/Runtime/Lifecycle/SceneSingleton.cs` | 48 | Bản sao thừa của `Singleton<T>` dùng `FindAnyObjectByType`. | Dùng `public static T Instance` 3 dòng hoặc serialized ref |
| 82 | `Assets/FPS/Features/Characters/Player/Runtime/PlayerDamageRules.cs` | 7 | Chỉ chứa đúng 1 biểu thức `!info.HasAttacker` gọi ở 1 chỗ. | Inline vào `PlayerHealth.cs:274` |

---

## 4. Danh sách chi tiết các file CẮT GIẢM MẠNH (94 file — cắt ~10.036 dòng)

*(Sắp xếp theo phân hệ, nêu rõ đoạn dòng cần rút và cách thay trong Unity Editor.)*

### 4.1. Weapons (9 file — cắt ~1.940 / 4.688 dòng)
- **`Weapon.cs`** (`1.682L → cắt ~980L`): Bỏ tính ADS bằng ma trận (`L1397-1650`, ~280L) → ADS BlendTree/Clip trên FP Animator; bỏ tua frame bắn/nạp đạn (`L313-493`, `L1226-1307`, ~270L) → Animator Loop clips & transitions; bỏ `GrabMagazine`/`InsertMagazine` (`L1166-1176`) → keyframe `m_IsActive` trong `Reload.anim`; bỏ `Instantiate(muzzleFlashPrefab)` & set layer (`L849-905`, ~60L) → gắn sẵn `MuzzleFlash` trên Weapon Prefab; bỏ `HasAnimatorParameter` lặp `animator.parameters` (`L907-1016`, ~110L) → hash cố định + `AnimatorOverrideController`; bỏ coroutine bắn/nạp offline (`L546-595`, `L1071-1151`, ~130L) + 17× `GetComponentInParent` (~50L) + `surfaceImpact` queue (~35L).
- **`WeaponManager.cs`** (`900L → cắt ~370L`): Bỏ toàn bộ code micro-manage 3P Animator (`L54-60`, `L142-171`, `L504-569`, `L631-898`) bằng 3P Animator Controller chuẩn tầng (UpperBody Override + `AnimatorOverrideController` + `ReloadSpeed` multiplier) và `[SerializeField]` sibling refs.
- **`WeaponAudio.cs`** (`178L → cắt ~120L`): Bỏ bộ lập lịch `List<Cue>` chạy `Update()` (`L16-35`, `L75-170`) + `Vector3.up * 1.45f` → dùng **Animation Events** trên các clip Equip/Fire/Reload + `bulletSpawnPoint`.
- **`RecoilPattern.cs`** (`239L → cắt ~145L`): Bỏ toàn bộ nhánh legacy `shots[]` (`L141-237`, đã kiểm chứng 6/6 `.asset` bật `useStabilityCurves = 1`) và chuyển sang `UnityEngine.AnimationCurve`.
- **`WeaponFireHandler.cs`** (`1.114L → cắt ~115L`): Bỏ hàm/biến chết (`L986-989`, `L1047-1055`), `DamageFilter` (`L803-805`, `L837-841`), `EnemyHitbox` fallback (`L784-788`, `L865-885`), gộp overload cấp đạn & thay `GetComponent` bằng `[SerializeField]`.
- **`WeaponData.cs`** (`252L → cắt ~105L`): Bỏ các frame index animation (`L51-58`, `L97-115`, `L139-161`, `L174-197`), field chết `hideViewmodelWhenAimed`, legacy audio cues và muzzle flash transform.
- **`RecoilController.cs`** (`161L → cắt ~55L`): Bỏ nhánh legacy `Fire(RecoilPattern)` không curve và `RecoilPopBuffer`.
- **`VisualBulletProjectile.cs`** (`98L → cắt ~35L`): Bỏ sửa trục `-X` ở runtime (`L39-47`, `L90-96`) → xoay thẳng child Mesh trong 4 Bullet Prefabs sang `+Z`.
- **`WeaponInputHandler.cs`** (`64L → cắt ~15L`): Thay lazy `GetComponent` trong `Update()` bằng `[SerializeField]` + callback `InputAction.performed`.

### 4.2. Characters & Survival (21 file — cắt ~2.499 / 7.534 dòng)
- **`PlayerLifePresenter.cs`** (`557L → cắt ~510L`, còn ~45L): Bỏ `PlayableGraph`, hot-swap `Avatar`, `new AvatarMask()`, `PlayerDownedPose`, `PlayerSidearmHoldPose`, sửa xương `_Ndl`, ép `"R_WeaponMaster"` và thở `Mathf.Sin` → chuyển toàn bộ sang **Animator Sub-State Machine** + `DownedCameraAnchor` trên Prefab.
- **`PlayerVisibilityController.cs`** (`543L → cắt ~320L`): Bỏ hot-swap `runtimeAnimatorController`/`Avatar`, `SetLayerRecursively` (gán sẵn Layer trên Prefab), tìm `"MuzzlePoint"` theo tên (serialize trực tiếp), và duyệt `animator.parameters` (chuẩn hóa Animator params).
- **`EnemyAI.cs`** (`1.446L → cắt ~220L`): Bỏ 95L reflection kiểm tra param (`L1076-1160`) → dùng Base Enemy Controller + `AnimatorOverrideController`; bỏ `locomotionCalibration` → BlendTree **Homogeneous Speed**; bỏ `ConfigureNetworkTransform` (`L248-262`) & `NavMeshAgent` setup → chỉnh trên Prefab; bỏ `PlayLocalSound` lặp → Animation Events; dùng `EyePoint` Transform thay `Vector3.up * 1.6f`.
- **`SurvivalEffects.cs`** (`237L → cắt ~150L`): Bỏ config `AudioSource`, sửa `ParticleSystem` ở runtime và 21 raycast `flames.Emit()` → author 2 prefab `VFX_FireLoop`/`VFX_FireBurst` chuẩn trong ParticleSystem Inspector + `[SerializeField]`.
- **`GrenadeThrowAnimation.cs`** (`148L → cắt ~115L`): Bỏ `Resources.Load`, `Instantiate`, grip offset cứng, `AlignReleaseHand` IK → đặt sẵn lựu đạn trong Hand Socket trên Player Prefab + Animator transitions + Animation Events.
- **`MouseMovement.cs`** (`453L → cắt ~115L`): Bỏ tích hợp `FirstPersonHeadBob`, bỏ `FindObjectsByType<AudioListener>`, chuyển damage kick sang Cinemachine Impulse / Animator trigger.
- **`SI_Infector.cs`** (`684L → cắt ~115L`), **`SI_Tank.cs`** (`861L → cắt ~95L`), **`SI_Screamer.cs`** (`363L → cắt ~55L`): Bỏ hardcode duration/rootMotion, bỏ coroutine `WaitForSeconds` phát tiếng cào/đâm/đập đất → **Animation Events**, và gỡ component `UniBT.BehaviorTree` thừa khỏi Prefab thay vì tắt trong C#.
- **`SpecialInfectedRegistry.cs`** (`509L → cắt ~115L`): Bỏ `InitializeDefaultTypes()` tạo dữ liệu cứng trong `Awake()` và boilerplate đăng ký `Stalker`/`Spitter`.
- **`PlayerAudio.cs`** (`227L → cắt ~110L`): Bỏ tự raycast dò chạm đất mỗi frame → dùng **Animation Events** (`OnFootstep`/`OnLand`) + `PlayerMovement.IsGrounded`.
- **`GrenadeAimGuide.cs`** (`136L → cắt ~105L`): Bỏ `Instantiate` 115 UI `Image` vẽ cung ném mỗi `LateUpdate` → 1 **`LineRenderer`** + 1 Impact Marker Prefab (~30L).
- **`SurvivalHotbar.cs`** (`181L → cắt ~80L`): Bỏ `CombatHudArt.Place` tính tọa độ pixel cứng → `HorizontalLayoutGroup` + `ContentSizeFitter` + `Image.preserveAspect = true` trên Prefab.
- **`PlayerInfectionController.cs`** (`463L → cắt ~75L`): Bỏ 2 `AudioClip` chết, bộ timer sepsis chết và đưa các hằng số modifier sang `InfectionConfig` SO.
- **`EnemyAI.HitReaction.cs`** (`219L → cắt ~75L`): Bỏ tìm segment/offset 3 byte cho bone bender; chỉ đẩy `HitYaw`/`HitStrength`/trigger `Hit` vào Animator + spawn pooled blood prefab.
- **`EnemyScaling.cs`** (`153L → cắt ~65L`): Bỏ 8 bảng cân bằng fallback cứng trùng lặp với `EnemyScalingProfile.asset`.
- **`EnemyActionContracts.cs`** (`108L → cắt ~55L`): Bỏ `EnemyLocomotionCalibration` (thay bằng BlendTree Homogeneous Speed) & timing cứng.
- **`SurvivalPickupPresentation.cs`** (`103L → cắt ~55L`): Thay `Mathf.Sin`+`Rotate` bằng `AnimationClip`, thay poll khoảng cách mỗi `LateUpdate` bằng `SphereCollider` trigger, author 2 Material outline.
- **`EnemyVoice.cs`** (`96L → cắt ~45L`): Dùng Animation Events gọi 1 hàm chung và đặt `AudioSource` tại đầu trong Prefab.
- **`GrenadeThrowDefinition.cs`** (`22L → cắt ~12L`) & **`SurvivalCatalog.cs`** (`25L → cắt ~12L`): Bỏ field trùng Animator Controller, bỏ `Resources.Load` và field không dùng.

### 4.3. UI & CampaignHUD (19 file — cắt ~1.555 / 6.901 dòng)
- **`HUDManager.cs`** (`1.093L → cắt ~480L`): Bỏ 6 nhóm field HUD chết (`disconnectButton`, `incendiaryCount`/`medkitCount`/`antidoteCount`, `phaseText`, `firePrompt`/`aimPrompt`, `interactionPromptText`, `waveAnnouncementPanel`); bỏ `PlaceAmmoNumbers`, `FitWeaponBindings`, `selectedHealthCaption`, `ValidateCrosshairAlignment` → `HorizontalLayoutGroup` + `ContentSizeFitter` + anchors chuẩn trong Prefab; bỏ `EnsureDamageStains` (`new GameObject` + `RectMask2D`) → 4 child xoay sẵn trong Prefab.
- **`CampaignHUD.Reader.cs`** (`646L → cắt ~190L`): Tách thành 2 Prefab `PaperReaderView` & `TerminalReaderView` (và 2 option prefab) để bỏ `ApplySkin`, `ApplyLettering`, `AddRow`/`FitRowHeight`, `AddKeycap`; đưa các chuỗi câu hỏi/động từ vào `CampaignObjectiveDefinition` SO.
- **`CampaignStatusUI.cs`** (`326L → cắt ~135L`): Bỏ `Instantiate(retryButton)` tạo nút `EndSession` ở runtime → đặt sẵn trong `GameScene`; bỏ `LateUpdate` ép font/anchor; đưa `WinEpilogue` lên static `TMP_Text` trong Prefab; xóa `CountFiles` chết.
- **`CampaignHUD.cs`** (`618L → cắt ~120L`): Bỏ `panel` legacy `UnityEngine.UI.Text` + `RenderPhaseControls` chết; bỏ `NarrowGameplay`/`PlaceNarrowBands` tự reparent & set `RectTransform` → `VerticalLayoutGroup` + `ContentSizeFitter`.
- **`CampaignHUD.FactoryDestinations.cs`** (`354L → cắt ~115L`): Bỏ binary-search `BalancedWidth`, `PlaceTrackerRow`, `ForceMeshUpdate` tìm vị trí gắn dấu tick → `VerticalLayoutGroup` + `ContentSizeFitter` + TMP inline `<sprite name="check">` (giữ đúng kích thước thị giác đã duyệt ở scale `1.0`).
- **`TeamInventoryUI.cs`** (`682L → cắt ~100L`): Bỏ `Instantiate(filesTab)` tạo `ControlsTab` ở runtime → đặt sẵn trong Scene; bỏ `FitKeycap`, `ShowDetail`/`Place` tọa độ 920×620 cứng, `HudSkin.Get`, `ColorBlock` code → LayoutGroup + Prefab.
- **`InGameMenuUI.cs`** (`274L → cắt ~65L`): Bỏ `Instantiate(settingsButton)` tạo `RetrySaveButton` và tự đẩy tọa độ từng nút bên dưới → đặt sẵn nút (inactive) trong `VerticalLayoutGroup` + `ContentSizeFitter`.
- **`SettingsManager.cs`** (`382L → cắt ~60L`): Bỏ `AddComponent<BrightnessApplier/HighContrast>()`; đưa thiết lập Ultra Quality (`mip`, `lodBias`, `aniso`, `AA`, `HDR`, `MSAA`) vào **Project Settings > Quality** & Camera Prefab.
- **`InteractionPromptView.cs`** (`192L → cắt ~55L`): Bỏ `LateUpdate` + `GetPreferredValues` + `Place` → `VerticalLayoutGroup` + `HorizontalLayoutGroup` + `ContentSizeFitter` trên Prefab, cập nhật theo event.
- **`SettingsUI.cs`** (`520L → cắt ~40L`) & **`SettingsUI.Display.cs`** (`210L → cắt ~25L`): Điền sẵn 3 option Windowed/Borderless/Fullscreen & min/max Slider trong `SettingsPanel.prefab`; serialize `TMP_Text` thay `parent.Find("ValueText")`.
- **`WaitingRoomUI.cs`** (`434L → cắt ~35L`): Đặt 3 nút vào `HorizontalLayoutGroup` thay dời `anchoredPosition`; gắn sẵn `CanvasGroup` trong `LobbyScene`; bỏ màu fallback chết.
- **`CampaignHUD.Navigation.cs`** (`462L → cắt ~30L`) & **`CampaignHUD.PinnedClue.cs`** (`43L → cắt ~20L`): Bỏ `SelectedUiTypography`, dùng `RectTransform.GetWorldCorners` của các panel góc thật; đặt `Tracker` và `PinnedClue` chung `VerticalLayoutGroup`.
- **`LobbyUI.cs`** (`352L → cắt ~28L`): Đặt sẵn `BuildIdentityText` trong `MainMenu.unity` thay vì `new GameObject` lúc runtime.
- **`LoadingScreen.cs`** (`114L → cắt ~20L`): Dùng `HorizontalLayoutGroup` + `ContentSizeFitter` cho nhóm spinner+text và `AnimationClip` xoay spinner.
- **`ControlsGuide.cs`** (`62L → cắt ~15L`), **`PlayerRosterEntryView.cs`** (`36L → cắt ~12L`), **`MatchLoadingScreen.cs`** (`101L → cắt ~10L`): Serialize bảng control, tách prefab OpenSlots, tách 3 `TMP_Text` thay HTML tag cứng.

### 4.4. Missions (non-HUD), World, Interaction & Audio (22 file — cắt ~1.570 / 5.144 dòng)
- **`HelicopterInsertionRappel.cs`** (`469L → cắt ~375L`, còn ~94L): Chuyển cánh quạt, `CabinScreen`, tối nội thất, dây thả, đường đi/pose 4 nhân vật, âm thanh cửa/rotor và toàn bộ 4 góc `CinemachineCamera` lên **`FactoryInsertion.playable` (Timeline)** + Scene Prefab. Code chỉ giữ: ánh xạ roster NGO → gắn nhân vật vào Track binding + đồng bộ `PlayableDirector.time = Now - PhaseStarted` + ẩn camera/renderer gameplay.
- **`CampaignTypes.cs`** (`609L → cắt ~200L`): Chuyển tên chương, mục tiêu, lý do khóa, đáp án puzzle & trọng số nguồn điện sang `CampaignContentCatalog`/`CampaignObjectiveDefinition` SO; dùng `[SerializeField] int stationIndex` trên `CampaignSupply` thay vì parse chuỗi ID.
- **`CampaignMissionController.cs`** (`1.215L → cắt ~130L`): Serialize `WorldRecoveryService`, `PlayableDirector`, `PlayerPrefabCatalog` thay `Find*`/`Resources.Load`; chuyển mapping `PlayerCharacterId → RadioVoice` sang `PlayerPrefabCatalog`; chuyển mapping dialogue theo chapter sang `CampaignChapterRoot`; dùng Registry thay `FindObjectsByType<EnemyAI>`.
- **`AudioManager.cs`** (`249L → cắt ~130L`): Đặt `AudioSource` nhạc menu (Play On Awake) trực tiếp trong `MainMenu.unity` & `LobbyScene.unity`; wire MixerGroup trên `CoreServices.prefab`; bỏ `PlaySFXSound` trùng và stepper thừa.
- **`CampaignInteractable.cs`** (`202L → cắt ~90L`): Bỏ các field text fallback trùng SO, bỏ switch `IsHandAction`/`IsPaper`/`FallbackActionPrompt`, đặt sẵn vị trí `presentationLight` trong Scene thay vì `Update()` dời vị trí mỗi frame.
- **`GameAudio.cs`** (`209L → cắt ~85L`) & **`GameAudioHost.cs`** (`235L → cắt ~70L`): Bỏ bộ đếm QA & `-enableTestAudio`; serialize 7 `AudioMixerGroup` trên `GameAudioSettings` SO thay `FindMatchingGroups`; bỏ poll `FindObjectsByType<AudioListener>` mỗi 0.5s.
- **`CampaignMissionController.Tank.cs`** (`194L → cắt ~65L`): Xóa toàn bộ tracking `BalanceTrace`.
- **`WorldRecoveryService.cs`** (`182L → cắt ~60L`) & **`OutOfBoundsRecoveryVolume.cs`** (`37L → cắt ~15L`): Gộp luồng relocate non-campaign dư thừa; đặt `BoxCollider.isTrigger = true` & ref trực tiếp trong Scene.
- **`GameMusic.cs`** (`127L → cắt ~55L`): Đặt `AudioSource` ambience trực tiếp trong `GameScene.unity`, bỏ gán `outputAudioMixerGroup` mỗi frame, bỏ poll `FindObjectsByType<SI_Tank>` (dùng `SpecialInfectedRegistry` / `tankStage`).
- **`CampaignDialogue.cs`** (`212L → cắt ~45L`), **`PickupItem.cs`** (`224L → cắt ~45L` — gồm 20L hàm `FormatKeyName` chết + bỏ `SurvivalCatalog.Load`), **`CampaignDoor.cs`** (`74L → cắt ~35L` — dùng Animator + trigger thay `MoveTowards` & `OverlapBox`), **`CampaignSupply.cs`** (`101L → cắt ~35L` — event-driven thay `Update()`), **`InteractionManager.cs`** (`344L → cắt ~35L` — bỏ `ItemOutline` chết + serialize refs), **`CampaignMissionController.Insertion.cs`** (`144L → cắt ~30L`), **`AudioRules.cs`** (`84L → cắt ~25L` — thay công thức đoán thời điểm tiếng nạp đạn bằng Animation Events), **`GameAudioSettings.cs`** (`66L → cắt ~15L`), **`CampaignPlacement.cs`** (`79L → cắt ~10L`), **`CampaignObjectiveSelection.cs`** (`52L → cắt ~10L`), **`CampaignRadioAudio.cs`** (`36L → cắt ~10L`).

### 4.5. AI, Networking, Core & Input (23 file — cắt ~2.472 / 8.211 dòng)
- **`AdaptiveDifficultyDomain.cs`** (`871L → cắt ~320L`) & **`AdaptiveDirectorPolicyAsset.cs`** (`84L → cắt ~65L`): Bỏ 2 constructor 35 tham số & 27 tham số copy tay; dùng `[Serializable]` struct nhúng thẳng vào 1 `DirectorConfigAsset` SO.
- **`NetworkGameManager.cs`** (`1.820L → cắt ~320L`) & **`NetworkGameManager.SceneLoading.cs`** (`151L → cắt ~35L`): Đặt `LoadingScreen` sẵn làm child của `CoreServices.prefab` & serialize `PlayerPrefabCatalog` (bỏ `Resources.Load`); bỏ `LateUpdate` poll scene/camera; bỏ `BuildIdentity`; bỏ `ResendReconnectGrantAfterSpawn` gửi mù 3 lần; thay 24-point spiral bằng `NavMesh.SamplePosition`; dùng `Task.WaitAsync` có sẵn của .NET.
- **`InputManager.cs`** (`659L → cắt ~320L`): Gán `[SerializeField] InputActionAsset` (bỏ `Resources.Load` + `AssetDatabase.LoadAssetAtPath`); bỏ `CreateFallbackAsset()` và 9 dòng `AddButton` thừa (cả 9 action đã có trong `FPSInputActions.inputactions`!); gỡ `[ExecuteAlways]`; bỏ 170L legacy `KeyCode` bridge; bật **Generate C# Class** trên `.inputactions`.
- **`AIDirector.cs`** (`733L → cắt ~280L`) & **`AIDirector.AdaptiveBridge.cs`** (`208L → cắt ~75L`): Xóa toàn bộ nhánh Legacy 3-phase Director (`BUILD/PEAK/RELAX`) & `adaptiveObserveOnly` (đã xác nhận `GameScene.unity` dùng `enableAdaptiveDirector = 1, adaptiveObserveOnly = 0`) + scaffolding CSV Trace/Benchmark.
- **`PlayerProfiler.cs`** (`606L → cắt ~260L`): Bỏ hệ `campingDuration` (chỉ gọi bởi Legacy Director đã chết), bỏ `FindGameObjectsWithTag("Player")`, bỏ 3 API chết/trùng (`GetMostVulnerable`, `GetClosestPlayer`, `GetCarryPlayer`), bỏ polling 0.1s.
- **`DirectorSpawnService.cs`** (`441L → cắt ~125L`): Bake **NavMesh Agent Type riêng cho Tank** (`radius 0.9, height 2.8`) thay cho vòng lặp 48 điểm + `Physics.CheckCapsule` mỗi 0.45m; bỏ nhánh non-campaign.
- **`StaticDifficultyProfileAsset.cs`** (`109L → cắt ~75L`): Tạo 4 file `.asset` (Easy/Medium/Hard/Pandemonium) gán vào Inspector thay vì hardcode bảng số trong C#.
- **`RubberBandingSystem.cs`** (`283L → cắt ~75L`), **`Singleton.cs`** (`107L → cắt ~75L`), **`NetworkMatchStateManager.cs`** (`386L → cắt ~70L`), **`NetworkHardeningConfig.cs`** (`128L → cắt ~65L` — bỏ shadow struct 17 tham số), **`PlayerPrefabCatalog.cs`** (`110L → cắt ~55L` — đưa validation sang `#if UNITY_EDITOR`), **`AttackSlotManager.cs`** (`573L → cắt ~45L`), **`WaitingRoomManager.cs`** (`354L → cắt ~45L`), **`HitboxSegment.cs`** (`95L → cắt ~45L` — bake ref vào Prefab qua `#if UNITY_EDITOR OnValidate`), **`ObjectPooling.cs`** (`96L → cắt ~35L` — dùng `UnityEngine.Pool.ObjectPool`), **`DirectorPressure.cs`** (`129L → cắt ~30L`), **`LagCompensatedTarget.cs`** (`171L → cắt ~30L` — cache `Collider` trên Prefab thay vì gọi `GetComponent<Collider>()` ở 30Hz!), **`DirectorZone.cs`** (`56L → cắt ~15L`), **`DirectorSpawnAnchor.cs`** (`41L → cắt ~12L`).

---

## 5. Nhóm 85 file GIỮ LẠI (Bắt buộc phải code — nền tảng cốt lõi sạch)

- **Networking & Core (17 file):** `NetworkSessionContracts`, `NetworkPayloads`, `PlayerSessionRegistry`, `PlayerRuntimeSnapshot`, `ServerTelemetryAggregator`, `LagCompensationManager`, `NetworkGameManager.CampaignOwner`, `PickupTransactionService`, `EnemyReplicatedState`, `NetworkSpawnManager`, `GameplayClock`, `NetworkTimer`, `PlayerCharacterId`, `DamageInfo`, `IDamageable`, `GameLog`, `IPoolResettable`.
- **Player & Enemy Core Gameplay (18 file):** `PlayerMovement`, `PlayerHealth`, `PlayerCombatTelemetry`, `PlayerLifeHit`, `PlayerVoiceSet`, `RemoteSnapshotBuffer`, `EnemyHealth`, `ZombiePoolManager`, `ZombieFactory`, `SpecialEscapePlanner`, `SpecialInfectedBase`, `EnemyMeleeAttack`, `ZombieRegistry`, `EnemyHitReactionRules`, `CombatLineOfSight`, `ZombieNetworkPoolHandler`, `EnemyScalingProfile`, `SpecialThreatSignal`.
- **Weapons & Survival Rules (13 file):** `WeaponServerState`, `WeaponStability`, `WeaponBallistics`, `WeaponStabilityPrediction`, `WeaponAmmoRules`, `SurfaceImpactAudio`, `WeaponFireClock`, `SurvivalInventory`, `SurvivalProjectile`, `SurvivalFireZone`, `SurvivalDamage`, `GrenadeThrowState`, `SurvivalRules`.
- **AI Director Core (5 file):** `AdaptiveDifficultyMetricsCollector`, `DifficultyManager`, `InfectionThreatService`, `SpawnController`, `CombatRoster`.
- **Missions, World, Interaction, Audio Core (13 file):** `CampaignCheckpoint`, `CampaignContentCatalog`, `CampaignMissionController.Supply`, `CampaignSessionRules`, `CampaignSettings`, `CampaignChapterRoot`, `CampaignInteractionProxy`, `MapRecoveryPoint`, `IInteractable`, `INetworkInteractable`, `SoundEvent`, `TankAudioProfile`, `BuildIdentityWriter` *(tùy chọn xóa nếu bỏ `BuildIdentity.cs`)*.
- **UI & HUD Core Binders (19 file):** `UiStateStack`, `SpectatorController`, `SquadHUD`, `HudMarkerProjection`, `ConfirmDialogView`, `CampaignSaveNotice`, `CampaignHintPacer`, `DisplayModes`, `SessionExitPolicy`, `MissingFilesList`, `FocusMemory`, `UiSafeArea`, `TeamInventoryRowView`, `TeamInventoryGroupView`, `HudSignals`, `ReaderOptionView`, `ReaderHintView`, `ReaderKeycapView`, `ReaderLineView`.

---

## 6. Lộ trình thực thi đề xuất (6 đợt — từ không rủi ro đến sâu)

| Đợt | Phạm vi | Cắt giảm ước tính | Rủi ro / Ghi chú |
|---|---|---:|---|
| **Đợt 1 — Dọn rác & QA/Generator (0 chạm gameplay)** | Xóa 35 file mục 3A (code chết 0 ref, QA/Benchmark trong Runtime, 14 Editor generator 1 lần) + bỏ Legacy Director/Recoil/HUD dead fields | **~6.600 dòng (-35 file)** | **Rất thấp.** Chỉ dọn file không dùng hoặc đã có phiên bản mới; cập nhật các test chỉ tham chiếu QA harness nếu cần. |
| **Đợt 2 — Đưa toàn bộ UGUI & Theme/Copy về Scene/Prefab** | Xóa `HudLayout`, `HighContrast`, `BrightnessApplier`, `HudSkin`, `SelectedUiTheme/Typography`, `SurvivalMenuItem`, `MenuRowFocus`, `MenuHint*`, `EdgeIndicatorLayout`, `CampaignDocumentFonts`, `CampaignTextHighlight`; rút `HUDManager`, `CampaignHUD*`, `CampaignStatusUI`, `TeamInventoryUI`, `InGameMenuUI`, `InteractionPromptView`, `SurvivalHotbar` | **~4.300 dòng (-24 file)** | **Trung bình.** Lưu ý giữ nguyên layout/thông tin đã duyệt (`hud-full-info-preference`, `campaignhud-authoring-constraints`) và chụp đối chiếu 1080p/4K. |
| **Đợt 3 — Chuyển Cutscene Trực thăng, Camera & Cửa lên Timeline/Cinemachine/Animator** | Xóa `HelicopterRappellerPose`, `HelicopterInsertionRope`, `InsertionAudio`, `ColdLedgerCinematicController`, `CampaignEndingPresentation`, `CampaignViewFocus`, `MenuSceneMotion`; rút `HelicopterInsertionRappel` & `CampaignDoor` | **~1.000 dòng (-7 file)** | **Trung bình.** Kế thừa trực tiếp mô hình `FactoryInsertion.playable` vừa làm; chuyển cánh quạt, dây, 4 nhân vật, âm thanh và camera lên Timeline. |
| **Đợt 4 — Bỏ IK/Pose/PlayableGraph nhân vật & Survival, chuẩn hóa Animator** | Xóa `PlayerDownedPose`, `PlayerSidearmHoldPose`, `PlayerLifeAnimationSet`, `FirstPersonHeadBob`, `EnemyHitReactionPresenter`, `SurvivalArmPose`, `SelfInjectionAnimation`, `SurvivalPresentation`; rút `PlayerLifePresenter`, `PlayerVisibilityController`, `PlayerAudio`, `GrenadeThrowAnimation`, `GrenadeAimGuide`, `SurvivalEffects`, `EnemyAI*`, `SI_*` | **~3.400 dòng (-8 file)** | **Cao (cần author clip/Animator).** Đòi hỏi làm `Downed` clip, Additive Hit Layer cho zombie, Hand Socket & clip dùng vật phẩm trên Prefab. |
| **Đợt 5 — Đưa Animation & Foley súng về Animator Controller + Weapon Prefab** | Xóa `WeaponReloadTimeline`, `UnrealRecoilCurve`, `RecoilPopBuffer`; rút `Weapon.cs`, `WeaponManager.cs`, `WeaponAudio.cs`, `WeaponData.cs`, `RecoilPattern.cs`, `VisualBulletProjectile.cs` | **~2.000 dòng (-3 file)** | **Cao (cần author Animator/AnimationEvents).** Cần giữ đúng nhịp bắn/nạp đạn server-authoritative của `WeaponServerState`. |
| **Đợt 6 — Gọn Netcode, AI, Audio, Input & ScriptableObject** | Xóa `TeamAnalyzer`, `BuildIdentity`, `NetworkGameplayPolicy`, `SpawnRequest`, `SceneSingleton`, `SpecialSpatialAudio`, `FootstepSurface`, `PlayerDamageRules`; rút `InputManager`, `NetworkGameManager*`, `AudioManager`, `GameAudio*`, `GameMusic`, `PlayerProfiler`, `DirectorSpawnService`, `AdaptiveDifficultyDomain`, `CampaignTypes` | **~2.600 dòng (-8 file)** | **Trung bình.** Gom cấu hình về ScriptableObject, nhạc/ambience về Scene, xóa `Resources.Load` & `Find*`. |

---

## 7. Quy tắc đã áp dụng

- **Universal Dev Kit:** Phân loại tác vụ là khảo sát / rà soát chỉ đọc (`Question / read-only`) ở pha lập báo cáo, sau đó thực thi Đợt 1 theo yêu cầu trực tiếp của người dùng.
- **`AGENTS.md`:** Cập nhật Codebase Memory trước và sau khi xóa, kiểm tra scene sạch & chạy Save Gate trước/sau chỉnh sửa `MainMenu.unity` và `GameScene.unity` qua Unity-Skills, giữ toàn bộ kết quả Edit Mode test.

---

## 8. Nhật ký thực thi Đợt 1 (2026-12-09 — Hoàn tất)

- **Đã xóa hẳn 24 file C#** (+ `.meta`), **3 thư mục Editor rỗng** (`FPS.UI.Editor`, `FPS.Audio.Editor`, `FPS.Characters.Editor` + `WeaponFoley.json` + `Assets/Editor`) và **`bulletHole.prefab` (0 ref)**:
  - Code chết 0 ref: `DistanceRenderController`, `DistanceRenderSettings`, `DistanceRenderTarget`, `FactoryPitFillLighting`, `ItemOutline`, `Bullet`, `EnemyHitbox`, `DamageFilter`, `SI_Spitter`, `SI_Stalker`, `InfluenceMapManager` (đã gỡ khỏi `AIManager` trong `GameScene.unity` qua Unity-Skills + Save Gate), `MainMenuAtmosphere` (đã gỡ khỏi `Canvas` trong `MainMenu.unity` qua Unity-Skills + Save Gate).
  - 12 Editor generator 1 lần: `TacticalUiWorkshop`, `UiVisualVerification`, `DropdownTemplateUtility`, `SurvivalUiArt`, `SurvivalUiVerification`, `GameAudioSetup`, `PlayerKneeTools`, `PlayerLifeClipImport`, `EnemyHitReactionTools`, `DirectorBenchmarkBuild`, `PickupOutlineBaker`, `UPMEnvironmentBootstrap`.
- **Đã cắt code chết / nhánh legacy trong 11 file Runtime:** `WeaponFireHandler` (-50L), `RecoilPattern` (-82L), `RecoilController` (-27L), `Weapon` (-3L), `HUDManager` (-69L), `PlayerProfiler` (-41L), `PlayerInfectionController` (-32L), `ZombieFactory` (-26L), `PickupItem` (-21L), `RubberBandingSystem` (-7L), `CampaignStatusUI` (-7L), `InteractionManager` (-5L), `AIDirector` (-3L).
- **Tổng giảm Đợt 1:** **-24 file C#**, **-3.690 dòng C#** (kèm 148L `WeaponFoley.json` & 121L `bulletHole.prefab`). Đồ thị Codebase Memory `E-Unity-Project-FPS-Assets-FPS` đã được index lại.
- **Kiểm chứng thực tế:**
  - Biên dịch Unity 6000.5.6f1: **0 lỗi Console** (`debug_get_errors` = 0).
  - Save Gate: `MainMenu.unity` (-15 dòng sạch, `isDirty: false`) và `GameScene.unity` (`isDirty: false`).
  - Full Edit Mode Test Suite (`jobId: 63f639eb`): **1.321/1.329 đạt**, **0 lỗi phát sinh từ Đợt 1** (3 fail có sẵn từ trước / ngoài phạm vi: `AudioContentTests` do `Weapons/SOURCE.md` đã bị xóa sẵn trong working tree trước phiên, và 2 test nội bộ của package `com.besty.unity-skills`).
- **Nhóm QA/Benchmark gắn với `Assets/Tests/` tạm giữ chờ quyết định:** `DirectorBenchmark*` (821L — 2 tests), `CampaignPeerProbe`/`CampaignPeerBuild` (587L — 13 PlayMode host/client tests), `NavMeshReachProbe` (269L — 2 tests), `ProductMigration` (244L — 5 tests), `BalanceTrace` (182L — 3 tests), `DirectorEvaluationCsv` + `AIDirector.Trace` (125L — 12 tests), `AdaptiveDifficultyPolicyAsset` (68L — 11 tests).

---

## 9. Nhật ký thực thi Đợt 2 — UI, PostProcess, Font, LayoutGroup & Scene/Prefab Authoring (2026-12-09 → 2026-12-10 — Hoàn tất toàn bộ 2A/2B/2C)

### 9.1. Đợt 2A/2B — PostProcess, Font, Runtime UI Factories & Scene/Prefab Authoring
- **Đã xóa hẳn 5 file C#** (+ `.meta`) & **`BrightnessResources.asset`:**
  - `BrightnessApplier.cs` (109L) + `BrightnessResources.cs` (11L) + `BrightnessResources.asset` → tạo [PlayerExposureProfile.asset](file:///e:/Unity/Project/FPS/Assets/FPS/Features/UI/Content/PlayerExposureProfile.asset) (`PostProcessProfile` HDR + `ColorGrading.postExposure`), gắn child `PlayerExposureVolume` (Layer 6) vào [CoreServices.prefab](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Audio/Content/Prefabs/CoreServices.prefab), wire `SettingsManager.exposureVolume` trong [SettingsManager.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/UI/Runtime/SettingsManager.cs), và gắn `PostProcessLayer` (Layer 6) lên cả 4 Player Prefab (`Brimstone`, `Clove`, `Gekko`, `Sage`).
  - `CampaignDocumentFonts.cs` (67L — tạo `TMP_FontAsset` 1024×1024 lúc runtime) → bake sẵn 4 `TMP_FontAsset` trong `Assets/FPS/Features/UI/Content/DocumentFonts/` (`CourierPrime-Regular SDF`, `CourierPrime-Bold SDF`, `Caveat-Regular SDF`, `IBMPlexMono-Regular SDF`) và wire trực tiếp lên `CampaignHUD` trong `GameScene.unity`.
  - `SelectedUiTypography.cs` (64L — `LateUpdate` quét mọi `Graphic`) → gỡ khỏi `CampaignCanvas` & `TeamInventoryCanvas` trong `GameScene.unity`, bỏ khỏi `CampaignHUD*` & `TeamInventoryUI`.
  - `MenuSceneMotion.cs` (33L — lắc camera menu bằng `Mathf.Sin` + `PerlinNoise`) → gỡ khỏi `Main Camera` trong `MainMenu.unity` và `LobbyScene.unity`.
- **Đã chuyển các thành phần UI sinh runtime (`new GameObject` / `Instantiate` / `AddComponent` / `Find`) vào đúng Scene & Prefab:**
  - [MainMenu.unity](file:///e:/Unity/Project/FPS/Assets/FPS/Scenes/MainMenu.unity) + [LobbyUI.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/UI/Runtime/LobbyUI.cs): dựng sẵn `BuildIdentityText` trong `MainPanel`, bỏ `AddBuildIdentityLabel()` (`new GameObject`).
  - [LobbyScene.unity](file:///e:/Unity/Project/FPS/Assets/FPS/Scenes/LobbyScene.unity) + [WaitingRoomUI.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/UI/Runtime/WaitingRoomUI.cs): gắn sẵn `CanvasGroup` trên `LobbyShell`, bỏ `AddComponent<CanvasGroup>()` & walk hierarchy.
  - [GameScene.unity](file:///e:/Unity/Project/FPS/Assets/FPS/Scenes/GameScene.unity) + [TeamInventoryUI.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/UI/Runtime/TeamInventoryUI.cs): dựng sẵn `ControlsTab` + serialize 4 sprite icon, bỏ `Instantiate(filesTab)` & `HudSkin.Get`.
  - [GameScene.unity](file:///e:/Unity/Project/FPS/Assets/FPS/Scenes/GameScene.unity) + [CampaignStatusUI.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/UI/Runtime/CampaignStatusUI.cs): dựng sẵn nút `EndSession` + `Key` trong Debrief, xóa `EnsureEndButton()` (`Instantiate(retryButton)`).
  - [GameScene.unity](file:///e:/Unity/Project/FPS/Assets/FPS/Scenes/GameScene.unity) + [InGameMenuUI.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/UI/Runtime/InGameMenuUI.cs): dựng sẵn `RetrySaveButton` + wire `OnlineNotice`, bỏ `Instantiate(settingsButton)` & `shell.Find`.
  - [SettingsPanel.prefab](file:///e:/Unity/Project/FPS/Assets/FPS/Features/UI/Content/Prefabs/SettingsPanel.prefab) + [SettingsUI.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/UI/Runtime/SettingsUI.cs) / [SettingsUI.Display.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/UI/Runtime/SettingsUI.Display.cs): điền sẵn 3 option `Windowed/Borderless/Fullscreen`, gán min/max/wholeNumbers trên Slider, serialize toàn bộ `ValueText` (bỏ `FindSliderValueText`).
  - [HudLayout.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/UI/Runtime/HudLayout.cs) (-107L) & [HudSkin.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/UI/Runtime/HudSkin.cs) (-24L): xóa sạch các hàm factory chết (`ConfigureCanvas`, toàn bộ `CombatHudArt`, `HudSkin.Apply/StyleButton/Font`).
  - [CampaignHUD.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Missions/Runtime/CampaignHUD.cs) (-33L net): xóa cụm `panel`/`body`/`closeLabel`/`documentViewport`/`retryButton` legacy `UnityEngine.UI.Text` chết.

### 9.2. Đợt 2C — UGUI ColorTint, LayoutGroup, ContentSizeFitter & Bỏ Polling Layout
- **Đã xóa hẳn thêm 5 file C#** (+ `.meta`, quét GUID 0 ref trên toàn bộ Scene/Prefab/Asset trước khi xóa):
  - `SurvivalMenuItem.cs` (71L), `ButtonAudioFeedback.cs` (56L), `UiButtonSelectionResetter.cs` (40L), `MenuRowFocus.cs` (34L), `MenuTheme.cs` (32L) → chuyển toàn bộ nút menu trên [ConfirmDialog.prefab](file:///e:/Unity/Project/FPS/Assets/FPS/Features/UI/Content/Prefabs/ConfirmDialog.prefab), [SettingsPanel.prefab](file:///e:/Unity/Project/FPS/Assets/FPS/Features/UI/Content/Prefabs/SettingsPanel.prefab), [MainMenu.unity](file:///e:/Unity/Project/FPS/Assets/FPS/Scenes/MainMenu.unity), [LobbyScene.unity](file:///e:/Unity/Project/FPS/Assets/FPS/Scenes/LobbyScene.unity) và [GameScene.unity](file:///e:/Unity/Project/FPS/Assets/FPS/Scenes/GameScene.unity) sang UGUI `Button.Transition.ColorTint` chuẩn và dùng thẳng `SelectedUiTheme.Current`.
- **Đã chuyển toàn bộ layout tính tay bằng `GetPreferredValues` / tọa độ pixel sang `LayoutGroup` + `ContentSizeFitter` + `preserveAspect` trong Prefab & Scene:**
  - [HUDManager.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/UI/Runtime/HUDManager.cs) (-101L ở 2C): bỏ `PlaceAmmoNumbers`, `FitWeaponBindings`, `selectedHealthCaption`, `equippedKeycap`/`holsteredKeycap`, `ValidateCrosshairAlignment*` → dựng `AmmoRow` & `HealthRow` (`HorizontalLayoutGroup` + `ContentSizeFitter`) trong `GameScene.unity`.
  - [SurvivalHotbar.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Survival/Runtime/SurvivalHotbar.cs) (-63L net): bỏ `AdaptToCanvasScale`, `PlaceColumn`, `Hint.SetKey` đặt tọa độ tay → dựng `IconCountRow` + `HorizontalLayoutGroup` + `ContentSizeFitter` + `preserveAspect = true` trong `GameScene.unity`.
  - [InteractionPromptView.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/UI/Runtime/InteractionPromptView.cs) (-14L net): bỏ `LateUpdate()` polling và hàm `Place()`/`GetPreferredValues` → bắt event `UiStateStack.Changed` + `InputManager.InputStateChanged` cùng `VerticalLayoutGroup`/`HorizontalLayoutGroup`/`ContentSizeFitter` trong `GameScene.unity`.
  - [CampaignHUD.PinnedClue.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Missions/Runtime/CampaignHUD.PinnedClue.cs) (-6L net) & [CampaignHUD.Reader.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Missions/Runtime/CampaignHUD.Reader.cs): bỏ đo `GetPreferredValues`/`preferredWidth` tay → dùng `VerticalLayoutGroup` + `ContentSizeFitter` trên `PinnedClue` (giữ nguyên `TrackerScale = 0.62`) và `HorizontalLayoutGroup` + `ContentSizeFitter` trên [ReaderKeycap.prefab](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Missions/Content/Prefabs/ReaderKeycap.prefab).
  - [CampaignStatusUI.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/UI/Runtime/CampaignStatusUI.cs) (-37L ở 2C): bỏ vòng `LateUpdate()` ép font/anchor và tính width nút `Retry`/`EndSession` bằng code → `HorizontalLayoutGroup` + `ContentSizeFitter` trong `GameScene.unity`.
  - [TeamInventoryUI.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/UI/Runtime/TeamInventoryUI.cs) (-23L ở 2C): bỏ `FitKeycap`, `ShowDetail` 920×620 cứng, `Place()`, tạo `ColorBlock` ở runtime → bake `ColorBlock` trên [TeamInventoryRow.prefab](file:///e:/Unity/Project/FPS/Assets/FPS/Features/UI/Content/Prefabs/TeamInventoryRow.prefab) và dựng `DetailTextColumn` (`HorizontalLayoutGroup` + `VerticalLayoutGroup`) + `CloseKey` `ContentSizeFitter` trong `GameScene.unity`.
  - [WaitingRoomUI.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/UI/Runtime/WaitingRoomUI.cs) (-22L net): bỏ dời `leaveButton.anchoredPosition` & màu fallback chết → gói 3 nút vào `ActionButtonsRow` (`HorizontalLayoutGroup`) trong `LobbyScene.unity`.
  - [HighContrast.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/UI/Runtime/HighContrast.cs) (-3L net): gắn sẵn `UnityEngine.UI.Outline` (disabled) lên 3 waypoint dot trong `GameScene.unity` thay vì `AddComponent`/`Destroy` lúc runtime.
  - [TacticalUiTheme.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/UI/Runtime/TacticalUiTheme.cs) (-27L net), [PlayerRosterEntryView.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/UI/Runtime/PlayerRosterEntryView.cs) + [PlayerEntry_Tactical.prefab](file:///e:/Unity/Project/FPS/Assets/FPS/Features/UI/Content/Prefabs/PlayerEntry_Tactical.prefab), [MatchLoadingScreen.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/UI/Runtime/MatchLoadingScreen.cs), [MenuHintBar.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/UI/Runtime/MenuHintBar.cs): bake màu vào prefab và bỏ toàn bộ tham chiếu `MenuTheme`.

### 9.3. Tổng kết số liệu & Kiểm chứng Đợt 2 (Hoàn tất)
- **Tổng giảm riêng Đợt 2 (2A + 2B + 2C):** **-10 file C#** (5 file ở 2A/2B + 5 file ở 2C), **~-1.081 dòng C# ròng** (đã xóa sạch các script authoring tạm `Batch2UiAuthoringPass.cs`, `Batch2CUiAuthoringPass.cs` và thư mục rỗng `Assets/Editor`).
- **Tổng lũy kế sau Đợt 1 + Đợt 2:** đã xóa hẳn **-34 file C#**; toàn bộ `Assets/FPS` giảm từ `261` file / `52.393` dòng xuống còn **`230` file / `47.700` dòng** (**-4.693 dòng C#** so với baseline, dù đã có thêm các file SA/Timeline phát sinh song song).
- **Kiểm chứng thực tế:**
  - Quét GUID & symbol trên toàn bộ `Assets/` trước khi xóa 5 script Đợt 2C: **0 GUID hit**, **0 symbol hit** (0 Missing Script).
  - Biên dịch Unity 6000.5.6f1 sau khi xóa toàn bộ file tạm và script: **0 lỗi** (`debug_get_errors.count == 0`).
  - Save Gate trước/sau chỉnh sửa & sau khi chạy test: `MainMenu.unity`, `LobbyScene.unity`, `GameScene.unity` đều `isDirty: false`.
  - Full FPS Edit Mode Tests (`jobId: 03d9a93a`, filter `FPS`): **680/681 đạt**, **0 lỗi phát sinh từ Đợt 2** *(chỉ còn đúng 1 fail có sẵn từ trước khi bắt đầu phiên: `FPS.Tests.AudioContentTests.EveryEventHasClipsAndEveryClipFolderHasASourceNote` do `Assets/FPS/Features/Audio/Content/Weapons/SOURCE.md` đã bị xóa sẵn)*.
  - Codebase Memory (`E-Unity-Project-FPS-Assets-FPS`): đã index lại (`rc: 0`, `11.723 nodes`, `41.482 edges`).
- **Các file UI có test ràng buộc giữ lại có chủ đích để không phá regression:** `EdgeIndicatorLayout.cs` (tính năng chỉ báo hướng SA mới thêm song song), `ControlsGuide.cs`, `LoadingScreen.cs` (`LoadingScreenTests` kiểm tra `group.rect.width` ngay đồng bộ sau `SetStatus`), `CampaignTextHighlight.cs` (5 test), `SelectedUiTheme.cs` (4 test), `LeaveConfirmCopy.cs`, `DisconnectNoticeCopy.cs`, `DifficultyCopy.cs`, `TacticalUiTheme.cs` (chỉ giữ `MenuOrder` & `ReferenceResolution`), `HudSkin.cs` (chỉ giữ `Get` & `PanelOpacity`), `MenuHint.cs` / `MenuHintBar.cs`.
- **Quy tắc đã áp dụng:** `AGENTS.md` (Unity-Skills + Save Gate trước/sau mutation & test, giữ nguyên foreground focus của người dùng, không tự vào Play Mode khi chưa xin phép, giữ các constraint visual đã duyệt của `CampaignHUD` và HUD đầy đủ, báo cáo tiếng Việt ngoài `Assets/` kèm bằng chứng thực tế) và `Universal Dev Kit`.
- **Ghi chú kiểm tra thị giác:** Theo quy tắc thay đổi UI hiển thị trong `AGENTS.md`, chưa tự vào Play Mode để tránh chiếm focus cửa sổ Editor; nếu muốn đối chiếu ảnh Game view 1080p/4K trong Play Mode cho các cụm vừa đổi sang `LayoutGroup`/`ColorTint` (`HUDManager`, `SurvivalHotbar`, `InteractionPromptView`, `TeamInventoryUI`, `WaitingRoomUI`, menu), chỉ cần xác nhận để mình chạy chụp đối chiếu hoặc chuyển thẳng sang **Đợt 3**.

---

## 10. Nhật ký thực thi Đợt 3 — Cutscene Trực thăng, Ending Timeline, Cinemachine Terminal Focus & Door Animator (2026-12-10 — Hoàn tất)

### 10.1. Các file C# đã xóa hẳn (3 file, quét GUID 0 ref trước khi xóa)
- **`ColdLedgerCinematicController.cs`** (-17L) + gỡ `CinematicController` khỏi [GameScene.unity](file:///e:/Unity/Project/FPS/Assets/FPS/Scenes/GameScene.unity) → thay vòng `Update()` polling bằng `SyncCinematicInputBlock()` event-driven trong [CampaignMissionController.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs).
- **`CampaignEndingPresentation.cs`** (-24L) + gỡ khỏi `CampaignSystems`, bỏ `ShotStart`/`ShotEnd` → author [EndingDock.playable](file:///e:/Unity/Project/FPS/Assets/FPS/Features/World/Content/Campaign/EndingDock.playable) + `EndingDockPan.anim` (10s EaseInOut + `ActivationTrack` cho `EndingShotCamera`) + `PlayableDirector` trên `CampaignWorld/ServiceDockEnding`, wire trực tiếp vào `CampaignMissionController.endingDirector`.
- **`CampaignViewFocus.cs`** (-80L) + gỡ khỏi cả 4 Player Prefab ([BrimstonePlayer.prefab](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Characters/Content/Players/Brimstone/BrimstonePlayer.prefab), [ClovePlayer.prefab](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Characters/Content/Players/Clove/ClovePlayer.prefab), [GekkoPlayer.prefab](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Characters/Content/Players/Gekko/GekkoPlayer.prefab), [SagePlayer.prefab](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Characters/Content/Players/Sage/SagePlayer.prefab)) → thay bằng `CinemachineBrain` (`Channel01`, `EaseInOut 0.28s`, tắt khi không dùng để không đụng `MouseMovement` hay Insertion `Default` channel) trên `BodyCam` + `TerminalFocusRig` (`TerminalReturnShot` Priority 1 & `TerminalFocusShot` Priority 10) trong `GameScene.unity`, điều khiển gọn trong [CampaignHUD.Reader.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Missions/Runtime/CampaignHUD.Reader.cs) & [CampaignHUD.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Missions/Runtime/CampaignHUD.cs).

### 10.2. Chuyển động & Cutscene đưa lên Timeline / Animator / Clip thật
- **[FactoryInsertion.playable](file:///e:/Unity/Project/FPS/Assets/FPS/Features/World/Generated/ColdLedger/FactoryInsertion.playable) + [HelicopterInsertionRappel.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Missions/Runtime/HelicopterInsertionRappel.cs)** (-28L):
  - Thêm 2 `AnimationTrack` (`Main Rotor`, `Tail Rotor`) cùng 2 clip xoay tuần hoàn (`Mi24_MainRotorSpin.anim`, `Mi24_TailRotorSpin.anim`), bỏ toàn bộ code quay cánh quạt bằng `Quaternion.AngleAxis` mỗi frame.
  - Dựng sẵn `InsertionCabinScreen` làm child của `Mi24_Insertion_Visual` trong `GameScene.unity` và điều khiển bằng `ActivationTrack` (`Cabin Screen`, `5.5s..21.067s`) trên `FactoryInsertion.playable`, bỏ `Resources.Load<GameObject>("InsertionCabinScreen")` + `Instantiate`/`Destroy` lúc runtime và field `floorAttachments` không dùng (cập nhật 1 assertion trong [HelicopterInsertionTests.cs](file:///e:/Unity/Project/FPS/Assets/Tests/CampaignRadio/Editor/HelicopterInsertionTests.cs)).
- **[HelicopterRappellerPose.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Missions/Runtime/HelicopterRappellerPose.cs)** (168L → 113L, -55L):
  - Bake 4 clip tư thế đu dây thật từ đúng T-pose gốc (`Brimstone_InsertionRappel.anim`, `Clove_InsertionRappel.anim`, `Gekko_InsertionRappel.anim`, `Sage_InsertionRappel.anim`) và wire 4 clip `*_InsertionArmedWalk.anim` có sẵn vào 4 template nhân vật trong `GameScene.unity`.
  - Xóa sạch `CaptureRest()`, `Limb()`, `StepToArrival()`, `PlantStep()`, mảng `posePositions`/`poseRotations`/`restRotations` và 4 field chân `leftHip`/`leftKnee`/`rightHip`/`rightKnee`; chỉ giữ sample clip thật + 2-bone `GripRope` theo dây đung đưa + căn mặt đất `footSoleHeight`.
- **[CampaignDoor.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Missions/Runtime/CampaignDoor.cs)** + [CampaignHUD.Navigation.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Missions/Runtime/CampaignHUD.Navigation.cs):
  - Tạo 4 `AnimatorController` + 8 clip `Closed`/`Open` trong `Assets/FPS/Features/World/Content/Campaign/Doors/` (`Up4m`, `Up265m`, `Right6m`, `FactoryGate5m`), gắn `Animator` và wire `doorAnimator` cho toàn bộ 10 cửa trong `GameScene.unity`.
  - Xóa `Vector3.MoveTowards`, `openOffset`, `closedLocalPosition`, `speed`, `leaf`; `Update()` chỉ gọi `doorAnimator.SetBool("Open", ...)` và đồng bộ `navigationBlocker` theo trạng thái Animator.
- Đã dọn sạch toàn bộ script authoring tạm trong `Assets/Editor` và asset thừa `CampaignDoor_Up5m*`.

### 10.3. Số liệu & Kiểm chứng Đợt 3
- **Giảm code Đợt 3:** **-3 file C#**, **-134 dòng C# ròng** (`Assets/FPS` từ `230` file / `47.700` dòng xuống còn **`227` file / `47.566` dòng**).
- **Lũy kế sau Đợt 1 + 2 + 3:** đã xóa hẳn **-37 file C#**, tổng giảm **-4.827 dòng C#** so với baseline (`261` file / `52.393` dòng).
- **Giữ lại có chủ đích trong Đợt 3:** `InsertionAudio.cs` (gắn với `QaAudioTests.InsertionDoorClock_*` và `MouseMovement.PreferShotListener`) và `HelicopterInsertionRope.cs` (tính đường cong dây cho `RopePointAtHeight` của 18 test `HelicopterInsertionTests`).
- **Kiểm chứng thực tế:**
  - Quét GUID & symbol trên toàn bộ `Assets/`: **0 GUID hit**, **0 symbol hit** (0 Missing Script).
  - Biên dịch Unity 6000.5.6f1: **0 lỗi** (`debug_get_errors.count == 0`).
  - Save Gate trước/sau chỉnh sửa & sau test: `GameScene.unity` `isDirty: false`.
  - `HelicopterInsertionTests` (`jobId: e25e712e`): **18/18 đạt**.
  - Full FPS Edit Mode Tests (`jobId: 60f7550f`, filter `FPS`): **680/681 đạt**, **0 lỗi phát sinh từ Đợt 3** *(chỉ còn 1 fail có sẵn từ trước khi bắt đầu phiên: `AudioContentTests` thiếu `Weapons/SOURCE.md`)*.
  - Codebase Memory (`E-Unity-Project-FPS-Assets-FPS`): đã re-index (`rc: 0`, `11.662 nodes`).
- **Quy tắc đã áp dụng:** `AGENTS.md` (Unity-Skills + Save Gate trước/sau mutation & test, giữ foreground focus không tự vào Play Mode, báo cáo tiếng Việt ngoài `Assets/` kèm bằng chứng kiểm thử) và `Universal Dev Kit`.

---

## 11. Nhật ký thực thi Đợt 4 — Survival Viewmodel/Props, Pickup Animator/Materials, VFX Prefab Baking, Player Visibility & Enemy Scaling (2026-12-10 — Hoàn tất)

### 11.1. File C# đã xóa hẳn (1 file, quét GUID 0 ref trước khi xóa)
- **`SelfInjectionAnimation.cs`** (-87L) + gỡ khỏi cả 4 Player Prefab ([BrimstonePlayer.prefab](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Characters/Content/Players/Brimstone/BrimstonePlayer.prefab), [ClovePlayer.prefab](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Characters/Content/Players/Clove/ClovePlayer.prefab), [GekkoPlayer.prefab](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Characters/Content/Players/Gekko/GekkoPlayer.prefab), [SagePlayer.prefab](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Characters/Content/Players/Sage/SagePlayer.prefab)) → pre-author sẵn `SelfHealViewmodel` và `SelfInjectionViewmodel` làm child Prefab Instance (inactive) dưới `BodyCam` cùng 8 `AnimatorController` 1 state (`speed = 0`, `cullingMode = AlwaysAnimate`) trong `Assets/FPS/Features/Survival/Content/MedicalAnimation/Controllers/`, bỏ hoàn toàn `PlayableGraph` và `Instantiate`/`Destroy` lúc runtime.

### 11.2. Đưa cấu hình, prop runtime, animation & vật liệu về Prefab / Animator / Material
- **[PlayerVisibilityController.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Characters/Player/Runtime/PlayerVisibilityController.cs)** (`543L → 276L`, **-267L**):
  - Xóa sạch nhánh legacy single-weapon đã chết (`firstPersonWeapon`, `thirdPersonWeapon`, `SetWeapons()`, nhánh `!HasWeaponSlotRepresentations`).
  - Bake thẳng layer `FirstPerson`, `Weapon`, `ThirdPerson` vào cả 4 Player Prefab; xóa `SetLayerRecursively` / `SetLayerRecursivelyInternal` đi đệ quy toàn bộ cây xương lúc runtime.
  - Thêm `[SerializeField] private Transform muzzlePoint` trên `ThirdPersonWeaponPresentation` và bake sẵn trên cả 4 Player Prefab; xóa `Dictionary` & vòng lặp tìm `MuzzlePoint`/`Muzzle` theo tên lúc runtime.
- **[SurvivalPresentation.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Survival/Runtime/SurvivalPresentation.cs)** & **[GrenadeThrowAnimation.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Survival/Runtime/GrenadeThrowAnimation.cs)**:
  - Pre-author sẵn `HeldMedkit_FP`, `HeldAntidote_FP`, `HeldMedkit_TP`, `HeldAntidote_TP` và `Held grenade` (`Frag`, `Incendiary`) trực tiếp trong 4 Player Prefab + serialize `throwClip`; bỏ hoàn toàn `SurvivalCatalog.Load()`, `Instantiate`, `Destroy` lúc runtime và nhánh fallback chết `ThrowDefinition == null`.
- **[SurvivalPickupPresentation.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Survival/Runtime/SurvivalPickupPresentation.cs)** (`103L → 72L`, **-31L**):
  - Author clip/controller `PickupIdleHover*.anim`/`.controller` trong `Assets/FPS/Features/Survival/Content/Pickups/` và gắn `Animator` cho 4 Pickup Prefab (`AntidotePickup`, `FragGrenadePickup`, `IncendiaryGrenadePickup`, `MedkitPickup`), bỏ `Mathf.Sin` & `visual.Rotate` mỗi `LateUpdate()`.
  - Author 2 material `PickupOutline_Nearby.mat` & `PickupOutline_Aimed.mat` trong `Assets/FPS/Features/Survival/Content/Materials/` và wire cho 4 Pickup Prefab + toàn bộ **131** `SurvivalPickupPresentation` trong [GameScene.unity](file:///e:/Unity/Project/FPS/Assets/FPS/Scenes/GameScene.unity), bỏ `MaterialPropertyBlock` & hằng màu cứng trong C#.
- **[SurvivalEffects.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Survival/Runtime/SurvivalEffects.cs)** (`237L → 226L`, **-11L**):
  - Bake cấu hình `AudioSource` (3D Linear, 2..35m, World MixerGroup) và `Flames` `ParticleSystem` (`World`, tắt `shape`/`emission`) trực tiếp vào 4 VFX Prefab (`FragBlast`, `FireLoop`, `MedicalCompletion`, `Scorch`) & `audioTemplate` trong `GameScene.unity`; serialize trực tiếp `SurvivalCatalog` lên `SurvivalEffects`.
- **[EnemyHitReactionPresenter.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Characters/Enemies/Runtime/EnemyHitReactionPresenter.cs)** (`241L → 235L`, **-6L**):
  - Bake `main.loop = false` trực tiếp vào [BloodSprayEffect.prefab](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Characters/Content/Effects/Blood/Prefabs/BloodSprayEffect.prefab), bỏ vòng `GetComponentsInChildren<ParticleSystem>` mỗi phát bắn trúng.
- **[EnemyScaling.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Characters/Enemies/Runtime/EnemyScaling.cs)** (`153L → 113L`, **-40L**) + [SpecialInfectedBase.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Characters/Enemies/Runtime/SpecialInfectedBase.cs) + [SI_Tank.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Characters/Enemies/Runtime/SpecialInfected/SI_Tank.cs):
  - Xóa 8 bảng `PlayerCountCurve` fallback cứng trùng lặp với [EnemyScalingProfile.asset](file:///e:/Unity/Project/FPS/Assets/FPS/Features/AI/EnemyScalingProfile.asset), wire profile trực tiếp lên các Enemy Prefab, `ZombieFactory`, `AIDirector` và truyền `scalingProfile` trong `SI_Tank.CalculateMaxHealth`.
- Đã dọn sạch script authoring tạm `Assets/Editor/Batch4AuthoringPass.cs` và thư mục rỗng `Assets/Editor`.

### 11.3. Số liệu & Kiểm chứng Đợt 4
- **Giảm code Đợt 4:** **-1 file C#**, **-394 dòng C# ròng** (`Assets/FPS` từ `227` file / `47.566` dòng xuống còn **`226` file / `47.172` dòng**).
- **Lũy kế sau Đợt 1 + 2 + 3 + 4:** đã xóa hẳn **-38 file C#**, tổng giảm **-5.221 dòng C#** so với baseline (`261` file / `52.393` dòng).
- **Giữ lại có chủ đích trong Đợt 4 để bảo toàn toàn bộ test hiện hữu:** `PlayerLifePresenter`, `PlayerDownedPose`, `PlayerSidearmHoldPose`, `PlayerLifeAnimationSet` (`PlayerKneeCorrectiveTests` dùng reflection vào `graph`/`BeginDowned`/`UpdateThirdPerson`, `PlayerLifeRulesTests` & `PlayerDownedPoseTests`), `FirstPersonHeadBob` (5 test `FirstPersonHeadBobTests`), `EnemyHitReactionPresenter` API (`EnemyHitReactionRulesTests` & HostClientTests), `PlayerAudio` (`QaAudioTests` & `AudioContentTests`), `SurvivalArmPose` (align tay ném lựu đạn trên `WeaponCam` & 3P item).
- **Kiểm chứng thực tế:**
  - Quét GUID & symbol trên toàn bộ `Assets/`: **0 GUID hit**, **0 symbol hit** (0 Missing Script).
  - Biên dịch Unity 6000.5.6f1: **0 lỗi** (`debug_get_errors.count == 0`).
  - Save Gate trước/sau chỉnh sửa & sau test: `GameScene.unity` `isDirty: false`.
  - Full FPS Edit Mode Tests (`jobId: 216893e3`, filter `FPS`): **680/681 đạt**, **0 lỗi phát sinh từ Đợt 4** *(1 fail duy nhất vẫn là `AudioContentTests` thiếu `Weapons/SOURCE.md` có sẵn từ trước phiên)*.
  - Codebase Memory (`E-Unity-Project-FPS-Assets-FPS`): đã re-index (`rc: 0`).
- **Quy tắc đã áp dụng:** `AGENTS.md` (Unity-Skills + Save Gate trước/sau mutation & test, giữ foreground focus, báo cáo tiếng Việt ngoài `Assets/` kèm bằng chứng kiểm thử) và `Universal Dev Kit`.

---

## 12. Nhật ký thực thi Đợt 5 — Vũ khí, MuzzleFlash Prefab, Bullet Orientation & Dọn Code Offline Chết (2026-12-10 — Hoàn tất)

### 12.1. Pre-author trong Weapon / Player / Bullet Prefab
- **Pre-author 48 MuzzleFlash Prefab Instance** (`6 FP + 6 3P` trên mỗi nhân vật) trực tiếp dưới `MuzzlePoint` / `bulletSpawnPoint` của cả 4 Player Prefab ([BrimstonePlayer.prefab](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Characters/Content/Players/Brimstone/BrimstonePlayer.prefab), [ClovePlayer.prefab](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Characters/Content/Players/Clove/ClovePlayer.prefab), [GekkoPlayer.prefab](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Characters/Content/Players/Gekko/GekkoPlayer.prefab), [SagePlayer.prefab](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Characters/Content/Players/Sage/SagePlayer.prefab)), đặt sẵn layer (`Weapon` / `ThirdPerson`), góc xoay & tỷ lệ đúng theo từng súng và wire sẵn vào `Weapon.muzzleEffect`.
- **Bake hướng `+Z` chuẩn** trực tiếp vào cả 3 Bullet Prefab ([ClassicBullet.prefab](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Weapons/Content/Classic/Bullet/ClassicBullet.prefab), [OperatorBullet.prefab](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Weapons/Content/Operator/Bullet/OperatorBullet.prefab), [VandalOdinBullet.prefab](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Weapons/Content/Vandal/Bullet/VandalOdinBullet.prefab)), bỏ trục bù `-X` trong code.

### 12.2. Rút gọn C# Vũ khí
- **[Weapon.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Weapons/Runtime/Weapon.cs)** (`1.679L → 1.412L`, **-267L**):
  - Xóa `CreateMuzzleEffect`, `EnsureMuzzleEffect`, `EnsureThirdPersonMuzzleEffect`, `thirdPersonMuzzleEffect`, `SetLayerRecursively`; `PlayMuzzleEffect` chỉ chạy trực tiếp `ParticleSystem` đã dựng sẵn dưới muzzle.
  - Xóa toàn bộ nhánh offline single-player chết (`ReloadCoroutine`, `CommitMagazineAmmo`, `FinishReload`, `remainingPerShellPresentationInserts`, `HasReachedSourceFrame`), nhánh `FireMode.Burst` / `FireBurst` không súng nào dùng, và cụm `magazineOnGun` / `magazineInHand` / `GrabMagazine` / `InsertMagazine` (0 caller, 0 animation event).
- **[WeaponData.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Weapons/Runtime/WeaponData.cs)** (`252L → 214L`, **-38L**): xóa các field & hàm chết (`shootSound`, `reloadSound`, `hideViewmodelWhenAimed`, `muzzleFlashPrefab`, `muzzleFlashLocalEulerAngles`, `muzzleFlashScale`, `ApplyPresentationTimings`, `ApplyBakedFireInterval`, `ApplyBakedAnimationTimings`).
- **[WeaponManager.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Weapons/Runtime/WeaponManager.cs)** (`900L → 871L`, **-29L**): xóa `ConfigureThirdPersonActionDuration` (chỉ gọi từ nhánh offline `ReloadCoroutine` đã xóa) và gộp `AddAmmoToCurrentWeaponLocalOnly`.
- **[VisualBulletProjectile.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Weapons/Runtime/VisualBulletProjectile.cs)** (`98L → 72L`, **-26L**): bỏ `localForwardAxis`, `Quaternion.FromToRotation` và `OnValidate`, dùng thẳng `Quaternion.LookRotation`.
- **[WeaponAudio.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Weapons/Runtime/WeaponAudio.cs)** (`178L → 172L`, **-6L**): xóa 2 nhánh fallback chết cho `shootSound` và `reloadSound`.
- Đã dọn sạch script authoring tạm `Assets/Editor/Batch5AuthoringPass.cs` và thư mục rỗng `Assets/Editor`.

### 12.3. Số liệu & Kiểm chứng Đợt 5
- **Giảm code Đợt 5:** **-366 dòng C# ròng** (`Assets/FPS` từ `47.172` dòng xuống còn **`46.806` dòng** trên `226` file).
- **Lũy kế sau Đợt 1 + 2 + 3 + 4 + 5:** đã xóa hẳn **-38 file C#**, tổng giảm **-5.587 dòng C#** so với baseline (`261` file / `52.393` dòng).
- **Giữ lại có chủ đích trong Đợt 5 để giữ chuẩn server-authoritative & bộ test hiện hữu:** `UnrealRecoilCurve` + `RecoilPattern` + `RecoilPopBuffer` (`RecoilNetworkReplayTests`, `RecoilYawSwitchTests` & 6 asset `.asset` đang serialize `UnrealRecoilCurve.Key[]`), `WeaponReloadTimeline` (đồng bộ mốc reload mạng của `WeaponServerState`), `TryCalculateAimedViewmodelPose` (giữ căn ADS chính xác theo socket từng súng).
- **Kiểm chứng thực tế:**
  - Biên dịch Unity 6000.5.6f1: **0 lỗi** (`debug_get_errors.count == 0`).
  - Save Gate trước/sau chỉnh sửa & sau test: `GameScene.unity` `isDirty: false`.
  - Full FPS Edit Mode Tests (`jobId: 4fed2f5b`, filter `FPS`): **680/681 đạt**, **0 lỗi phát sinh từ Đợt 5** *(1 fail duy nhất vẫn là `AudioContentTests` thiếu `Weapons/SOURCE.md` có sẵn từ trước phiên)*.
  - Codebase Memory (`E-Unity-Project-FPS-Assets-FPS`): đã re-index (`rc: 0`).
- **Quy tắc đã áp dụng:** `AGENTS.md` (Unity-Skills + Save Gate trước/sau mutation & test, giữ foreground focus, báo cáo tiếng Việt ngoài `Assets/` kèm bằng chứng kiểm thử) và `Universal Dev Kit`.

---

## 13. Nhật ký thực thi Đợt 6 — Netcode, AI, Audio, Input, ScriptableObject & Xóa Runtime Lookup (2026-12-10 — Hoàn tất)

### 13.1. Chuyển dữ liệu & cấu hình về Unity Asset / Prefab / Scene
- **4 asset độ khó tĩnh (`StaticDifficultyProfileAsset`):** tạo mới [StaticDifficulty_Easy.asset](file:///e:/Unity/Project/FPS/Assets/FPS/Features/AI/Content/Difficulty/StaticDifficulty_Easy.asset), [StaticDifficulty_Medium.asset](file:///e:/Unity/Project/FPS/Assets/FPS/Features/AI/Content/Difficulty/StaticDifficulty_Medium.asset), [StaticDifficulty_Hard.asset](file:///e:/Unity/Project/FPS/Assets/FPS/Features/AI/Content/Difficulty/StaticDifficulty_Hard.asset), [StaticDifficulty_Pandemonium.asset](file:///e:/Unity/Project/FPS/Assets/FPS/Features/AI/Content/Difficulty/StaticDifficulty_Pandemonium.asset) và wire trực tiếp vào `DifficultyManager.profileOverrides` trên [DifficultyManager.prefab](file:///e:/Unity/Project/FPS/Assets/FPS/Features/World/Content/DifficultyManager.prefab).
- **Networking Policy asset:** tạo mới [NetworkHardeningConfig.asset](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Networking/Content/NetworkHardeningConfig.asset) và wire cùng `PlayerPrefabCatalog` & `LoadingScreen.prefab` lên `NetworkGameManager` trong [MainMenu.unity](file:///e:/Unity/Project/FPS/Assets/FPS/Scenes/MainMenu.unity) và [GameScene.unity](file:///e:/Unity/Project/FPS/Assets/FPS/Scenes/GameScene.unity), đồng thời wire `PlayerPrefabCatalog` lên `WaitingRoomManager` trong [LobbyScene.unity](file:///e:/Unity/Project/FPS/Assets/FPS/Scenes/LobbyScene.unity).
- **Audio Mixer Groups & `CoreServices.prefab`:** wire trực tiếp cả 7 `AudioMixerGroup` (`Music`, `Weapons`, `Enemies`, `Player`, `Ambience`, `UI`, `SFX`) vào [GameAudioSettings.asset](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Audio/Content/Resources/GameAudioSettings.asset); bake sẵn `audioMixer`, `loop`, `spatialBlend`, `outputAudioMixerGroup` trên `AudioManager` và `GameMusic` (kèm tham chiếu `GameAudioSettings`) của [CoreServices.prefab](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Audio/Content/Prefabs/CoreServices.prefab).
- **Bake âm thanh 3D trên cả 8 Enemy Prefab:** sao chép toàn bộ tham số (`spatialBlend`, `pitch`, `priority`, `outputAudioMixerGroup = Enemies`, `Logarithmic`, `dopplerLevel = 0`, `playOnAwake = false`, `loop = false`) từ `SpecialSpatialAudio` trực tiếp vào component `AudioSource` gốc, wire `EnemyAI.spatialAudio` và gỡ bỏ component `SpecialSpatialAudio` trên toàn bộ 8 prefab (`Copzombie`, `Infector`, `Screamer`, `Tank`, `ZombiegirlW`, `ZombieMale_AAB`, `ZombieMale_AAB_BodyParts`, `ZombieRig`).
- **Scene wiring (`GameScene.unity` & `MainMenu.unity`):**
  - Gỡ component `TeamAnalyzer` khỏi `AIManager` trong `GameScene.unity`.
  - Wire trực tiếp `worldRecoveryService` và `playerPrefabCatalog` lên `CampaignMissionController` trong `GameScene.unity`.
  - Bake `BoxCollider.isTrigger = true` trên toàn bộ `OutOfBoundsRecoveryVolume` và bake sẵn vị trí `presentationLight` (`TargetPosition + (0, 0.35, 0)`) trên các `CampaignInteractable` chương Factory.
  - Wire `FPSInputActions.inputactions` trực tiếp vào `InputManager.inputActionsAsset` trong `MainMenu.unity`.

### 13.2. File C# đã xóa hẳn & rút gọn trong Đợt 6
- **Xóa hẳn 2 file C# (0 GUID hit, 0 symbol hit trước khi xóa):**
  - `TeamAnalyzer.cs` (**-216 dòng**) — chuyển sang dùng `PlayerProfiler.Instance.GetCentroid()` trong [RubberBandingSystem.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/AI/Runtime/RubberBandingSystem.cs) và `PlayerProfiler.Instance.GetCarryPlayer()` trong [EnemyAI.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Characters/Enemies/Runtime/EnemyAI.cs).
  - `SpecialSpatialAudio.cs` (**-51 dòng**) — thay bằng `AudioSource` đã bake trực tiếp trên 8 Enemy Prefab và phát thẳng từ [EnemyAI.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Characters/Enemies/Runtime/EnemyAI.cs).
- **Rút gọn 16 file C# hiện hữu:**
  - [PlayerProfiler.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/AI/Runtime/PlayerProfiler.cs) (**-88L**): bỏ các trường/hàm chết (`mostFrequentPosition`, `avgKillDistance`, `avgReactionTime`, `isMoving`, `TeamInfectedCount`, `GetProfileByStableId`, `RefreshTaggedPlayers`).
  - [WorldRecoveryService.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/World/Runtime/WorldRecoveryService.cs) (**-83L**) & [OutOfBoundsRecoveryVolume.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/World/Runtime/OutOfBoundsRecoveryVolume.cs) (**-22L**): bỏ nhánh hồi phục phi-campaign chết (`FindNearestRecoveryPoint`, `ApplyRecovery`, `RecoverOwnerClientRpc`, `CreateTargetParams`), bỏ `Awake`/`Configure`/`preferredRecoveryPoint`.
  - [AudioManager.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Audio/Runtime/AudioManager.cs) (**-77L**): xóa 8 hàm chết không có caller (`PlaySFXSound`, `AdjustVolume`, `Increase/Decrease*Volume`, `MuteAll`, `UnmuteAll`) và bỏ thiết lập `AudioSource` trùng với `CoreServices.prefab`.
  - [InputManager.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Input/Runtime/InputManager.cs) (**-53L**): xóa `CreateFallbackAsset()`, `AddButton()` và 9 dòng tự thêm action lúc runtime vì [FPSInputActions.inputactions](file:///e:/Unity/Project/FPS/Assets/Resources/FPSInputActions.inputactions) đã đầy đủ 22 action.
  - [StaticDifficultyProfileAsset.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/AI/Runtime/StaticDifficultyProfileAsset.cs) (**-48L**): thu gọn fallback `StaticDifficultyProfiles.Get` cho unit test không có scene asset.
  - [CampaignInteractable.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Missions/Runtime/CampaignInteractable.cs) (**-24L**): xóa bảng chữ tiếng Anh `FallbackActionPrompt` trùng lặp với `CampaignContentCatalog.asset` và bỏ ghi `presentationLight.transform.position` mỗi frame.
  - [LagCompensatedTarget.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Networking/Runtime/LagCompensatedTarget.cs) (**-9L**): bỏ `SetHitboxSegments`/`RefreshSegments`/`autoRefreshSegments` chết và cache `Collider[]` thay vì gọi `GetComponent<Collider>()` 30 lần/giây.
  - [GameMusic.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Audio/Runtime/GameMusic.cs), [GameAudio.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Audio/Runtime/GameAudio.cs), [GameAudioSettings.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Audio/Runtime/GameAudioSettings.cs), [CampaignMissionController.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs), [CampaignMissionController.Insertion.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Missions/Runtime/CampaignMissionController.Insertion.cs), [NetworkGameManager.SceneLoading.cs](file:///e:/Unity/Project/FPS/Assets/FPS/Features/Networking/Runtime/NetworkGameManager.SceneLoading.cs): xóa gán `outputAudioMixerGroup` mỗi frame, bỏ `FindObjectsByType<SI_Tank>` & `FindObjectsByType<EnemyAI>` (chuyển sang `EnemyAI.PressureRoster`), bỏ `FindFirstObjectByType<WorldRecoveryService>()` (toàn bộ `Assets/FPS` còn **0** `FindFirstObjectByType` và **0** `FindObject(s)OfType`), ưu tiên tham chiếu serialized trước `Resources.Load`.
- Đã dọn sạch script authoring tạm `Assets/Editor/Batch6AuthoringPass.cs` và thư mục rỗng `Assets/Editor`.

### 13.3. Số liệu Đợt 6 & Tổng kết toàn bộ 6 đợt
| Đợt | Trọng tâm | File C# xóa hẳn | Biến động dòng C# ròng | Kiểm chứng EditMode (`filter: FPS`) |
|---|---|---:|---:|---|
| Baseline | Trước rà soát (`Assets/FPS`) | — | `261` file / `52.393` dòng | — |
| Đợt 1 | Xóa dead code, generator 1 lần, `InfluenceMapManager`, `MainMenuAtmosphere` | -24 | -3.690 dòng | 680/681 (0 lỗi mới) |
| Đợt 2 (2A+2B+2C) | Exposure Profile, Font baked, UGUI `ColorTint`, `LayoutGroup`, bỏ 10 script UI | -10 | -1.081 dòng | 680/681 (0 lỗi mới) |
| Đợt 3 | Timeline (`EndingDock`, `FactoryInsertion`), Door Animator, Cinemachine Rig | -3 | -134 dòng | 680/681 (0 lỗi mới) |
| Đợt 4 | Scrub Animator tự tiêm, Held Props, Pickup Animator/Outline, VFX & EnemyScaling | -1 | -394 dòng | 680/681 (0 lỗi mới) |
| Đợt 5 | 48 MuzzleFlash Prefab, Bullet `+Z`, dọn code offline/Burst/Magazine trong Weapon | 0 | -366 dòng | 680/681 (0 lỗi mới) |
| **Đợt 6** | **4 Difficulty asset, MixerGroup asset, 8 Enemy AudioSource, Scene/Prefab wiring, xóa `TeamAnalyzer` & `SpecialSpatialAudio`** | **-2** | **-645 dòng** | **680/681 (0 lỗi mới, `jobId: fed17626`)** |
| **Tổng kết** | **Hoàn tất cả 6 đợt** | **-40 file xóa hẳn** *(ròng đĩa: `261 → 224` do 3 file nhánh song song không đụng tới)* | **`52.393 → 46.161` dòng (-6.232 dòng ròng)** | **0 lỗi biên dịch, `isDirty: false`, 0 regression** |

- **Kiểm chứng thực tế Đợt 6:**
  - Quét GUID & symbol trên toàn bộ `Assets/`: **0 GUID hit**, **0 symbol hit** (0 Missing Script).
  - Biên dịch Unity `6000.5.6f1`: **0 lỗi** (`debug_get_errors.count == 0`).
  - Save Gate trước/sau chỉnh sửa & sau test: [GameScene.unity](file:///e:/Unity/Project/FPS/Assets/FPS/Scenes/GameScene.unity) `isDirty: false` (cả `MainMenu.unity` và `LobbyScene.unity` đã lưu sạch).
  - Full FPS Edit Mode Tests (`jobId: fed17626`, filter `FPS`): **680/681 đạt**, **0 lỗi phát sinh từ Đợt 6** *(1 fail duy nhất vẫn là `FPS.Tests.AudioContentTests.EveryEventHasClipsAndEveryClipFolderHasASourceNote` do `Weapons/SOURCE.md` đã bị xóa trước phiên)*.
  - Codebase Memory (`E-Unity-Project-FPS-Assets-FPS`): đã re-index (`rc: 0`).
- **Quy tắc đã áp dụng:** `AGENTS.md` (Unity-Skills + Save Gate trước/sau mutation & test, giữ foreground focus, không vào Play Mode tự ý, báo cáo tiếng Việt ngoài `Assets/` kèm bằng chứng kiểm thử) và `Universal Dev Kit`.

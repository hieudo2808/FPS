# Rà soát toàn diện đợt 2 (hậu Đợt 6): Cập nhật đồ thị tri thức & Lộ trình bỏ tối đa C# (Đợt 7–10)

- **Ngày lập:** 2026-12-10
- **Phạm vi:** Toàn bộ `Assets/FPS` (**224 file `.cs` / 46,161 dòng**; trong đó 4 file untracked của tính năng song song — `DamageTilt.cs`, `HUDManager.ThreatCues.cs`, `EdgeIndicatorLayout.cs`, `ThreatProximity.cs` — được giữ nguyên không chạm; **220 file tracked / ~45,745 dòng** đã được rà soát từng dòng code).
- **Trạng thái đồ thị tri thức (Codebase Memory):** Đã re-index sạch `E-Unity-Project-FPS-Assets-FPS` (`rc: 0`, **11,490 nodes**, **40,518 edges**).
- **Trạng thái Unity Editor:** `GameScene.unity` đang mở, `isDirty: false`, `debug_get_errors.count == 0`.
- **Tiêu chí rà soát:** Cực đoan — chỉ giữ lại những gì **không dùng code thì không thể làm nổi** (NGO server authority, client prediction/reconciliation, lag-compensated ballistics/recoil, AI Director/NavMesh/AttackSlots/SpecialInfected combat logic, Save/Load JSON v1–v5, chiếu tọa độ 3D→2D runtime, Input System runtime binding & `UiStateStack`). Mọi phần dựng UI/Layout/Style, animation/pose/bone/IK bằng code, timeline/camera/rope bằng code, cấu hình Audio/Particle/Light/Collider bằng code, bảng chuỗi/hằng số cố định, và code benchmark/QA/probe/legacy nằm lẫn trong Runtime đều đưa vào diện **xóa hẳn hoặc chuyển về Unity Editor**.
- **Quy tắc áp dụng:** `AGENTS.md` (Unity-Skills + Codebase Memory trước khi đọc nguồn, kiểm tra trạng thái scene trước tác vụ read-only, báo cáo tiếng Việt ngoài `Assets/`) và `Universal Dev Kit` (tác vụ read-only audit & planning).

---

## 1. Tổng hợp toàn cục sau khi rà lại 220 file `.cs`

| Cụm hệ thống | File rà soát | Dòng hiện tại | Xóa hẳn (file / dòng) | Cắt mạnh (file / dòng ước tính) | Tổng cắt thêm | Giữ lại (lõi bắt buộc C#) |
|---|---:|---:|---:|---:|---:|---:|
| **Missions (RT+ED) & World** | 38 | 8,016 | 14 file / 1,749L | 11 file / ~1,395–1,595L | **~3,144–3,344L (~41%)** | 13 file + lõi ~4,700L |
| **Characters, Survival, Weapons, Interaction** | 76 | 18,560 | 12 file / 1,564L | 21 file / ~2,967L | **~4,531L (~24%)** | 43 file + lõi ~14,000L |
| **UI & HUD** | 40 | 6,286 | 7 file / 562L | 17 file / ~1,638–1,913L | **~2,200–2,475L (~37%)** | 16 file + lõi ~3,900L |
| **AI, Audio, Networking, Input, Core** | 66 | 12,883 | 8 file / 1,080L | 32 file / ~2,100–2,350L | **~3,180–3,430L (~26%)** | 26 file + lõi ~9,500L |
| **TỔNG CỘNG (tracked)** | **220** | **45,745** | **41 file / 4,955L** | **81 file / ~8,100–8,825L** | **~13,055–13,780L (~29%)** | **~179 file / ~32,300L** |

> Nếu thực hiện hết 4 đợt tiếp theo (Đợt 7–10), dự án sẽ giảm từ baseline ban đầu **261 file / 52,393 dòng** xuống còn khoảng **~183 file / ~32,400–33,100 dòng** (tổng cộng xóa **~81 file `.cs`** và bỏ gần **20,000 dòng / ~38%** lượng code ban đầu).

---

## 2. Lộ trình thực hiện đề xuất (4 đợt theo mức rủi ro tăng dần)

### Đợt 7 — Xóa sạch Dev/QA/Benchmark/Legacy nằm trong Runtime & Code chết đã tắt trong Scene
- **Ước tính giảm:** **Xóa 15 file**, cắt tổng cộng **~3,900–4,200 dòng**.
- **Tác động hình ảnh / gameplay:** **0%** (không đổi giao diện hay chuyển động; chỉ bỏ công cụ dev/QA/telemetry nằm lẫn trong Runtime và các nhánh fallback/legacy đã tắt trên Scene/Prefab).

#### 2.1 File xóa hẳn (hoặc dời khỏi `Assets/FPS` sang `Assets/Tests/` nếu muốn giữ công cụ QA)
1. `Assets/FPS/Features/AI/Runtime/DirectorBenchmark.cs` (**631L**) + `DirectorBenchmarkBootstrap.cs` (**190L**) — toàn bộ file bọc `#if UNITY_EDITOR || DEVELOPMENT_BUILD`, dùng P/Invoke + reflection để benchmark. *(Test liên quan: `DirectorBenchmarkConfigTests.cs`.)*
2. `Assets/FPS/Features/AI/Runtime/DirectorEvaluationCsv.cs` (**70L**) + `AIDirector.Trace.cs` (**55L**) — ghi CSV audit vào ổ đĩa. *(Test: `DirectorBatchTests.cs` L124–154.)*
3. `Assets/FPS/Features/Missions/Runtime/CampaignPeerProbe.cs` (**545L**) — headless QA client đọc `commands.txt` & dùng 11 chỗ reflection; 0 runtime callers. *(Test: 13 file PlayMode — nếu còn chạy peer PlayMode tests thì dời sang `Assets/Tests/`, không để trong Runtime.)*
4. `Assets/FPS/Features/Missions/Editor/NavMeshReachProbe.cs` (**269L**) — menu QA một lần đọc JSON xuất CSV. *(Test: `TechBatch4Tests.NavMeshProbe.cs`.)*
5. `Assets/FPS/Features/Missions/Runtime/BalanceTrace.cs` (**182L**) + hook trong `CampaignMissionController.Tank.cs` (~60L) — ghi CSV cân bằng game. *(Test: `BalanceBatch1Tests.Trace.cs`.)*
6. `Assets/FPS/Features/UI/Runtime/ProductMigration.cs` (**244L**) — P/Invoke Windows Registry (`advapi32.dll`) migrate tên app cũ `"FPS"`. *(Test: `MenuStoryTests.cs` L44–80.)*
7. `Assets/FPS/Features/Missions/Editor/BuildIdentityWriter.cs` (**103L**) + `CampaignPeerBuild.cs` (**42L**) + `BuildIdentity.cs` (**81L**, tùy chọn) — thay bằng Unity 6 **Build Profiles** và `Application.version`. *(Test: `TechBatch4Tests.BuildIdentity.cs`, `ArchiveAndRadioTests.cs`.)*
8. `Assets/FPS/Features/Missions/Runtime/CampaignInteractionProxy.cs` (**29L**) — gắn `CampaignInteractable` hoặc `interactionBody` trực tiếp trên collider trong `GameScene.unity`. *(0 test blocker.)*
9. `Assets/FPS/Features/World/Runtime/MapRecoveryPoint.cs` (**20L**) — `pointId`/`clearanceRadius`/`Configure` có **0 callers**; đổi thành `Transform[]` như `arrivals`. *(0 test blocker.)*
10. `Assets/FPS/Features/Networking/Runtime/SpawnRequest.cs` (**22L**) + `NetworkGameplayPolicy.cs` (**28L**) — trùng hoàn toàn với `NetworkHardeningConfig.asset` và `NetworkManager.TickRate`. *(1 test: `TechBatch2Tests.Interpolation.cs`.)*
11. `Assets/FPS/Features/UI/Runtime/TacticalUiTheme.cs` (**11L**) + `Audio/Runtime/QaAudioAssemblyInfo.cs` (**3L**) — dead runtime code. *(Test: `CampaignRadioTests`, `LoadingScreenTests`, `QaAudioTests`.)*

#### 2.2 Cắt mạnh code chết / trùng lặp / fallback trong Runtime
- **`AIDirector.cs`** (730L → ~440L, **-290L**): `GameScene.unity` đã bật `enableAdaptiveDirector = 1`, `adaptiveObserveOnly = 0` → xóa toàn bộ nhánh legacy 3-phase director (~215L), fallback `GetDifficultyStats()` (~40L), tạo & gán `AdaptiveDifficultyPolicy.asset` trong `GameScene.unity`.
- **`AdaptiveDifficultyDomain.cs`** (-260L) & **`NetworkHardeningConfig.cs`** (-68L): bỏ struct `DirectorPolicy`/`DynamicDifficultyPolicy`/`NetworkHardeningSettings` copy tay trùng 100% field của ScriptableObject.
- **`InputManager.cs`** (606L → ~340L, **-266L**): bỏ cầu nối legacy `KeyCode` + `KeyCodeToPath`/`PathToKeyCode` (~150L), gán `FPSInputActions.inputactions` trực tiếp trên `MainMenu.unity`, bỏ `Resources.Load` & `[ExecuteAlways]` workaround. *(Chỉ sửa 1 dòng `HUDManager.cs:619` + 1 test `JournalIntegrationTests.cs`.)*
- **`NetworkMatchStateManager.cs`** (**-115L**, 0 test blocker): xóa hệ thống respawn timer ngoài campaign (vốn luôn early-return vì `GameScene.unity` luôn có `CampaignMissionController`).
- **`NetworkGameManager.cs`** + `.SceneLoading.cs` + **`WaitingRoomManager.cs`** (**-175L**): gán `PlayerPrefabCatalog.asset` và `NetworkHardeningConfig.asset` trong `MainMenu.unity` / `LobbyScene.unity` / `GameScene.unity`; nhúng sẵn `LoadingScreen` inactive trên `NetworkGameManager` thay vì `Resources.Load` + `Instantiate`.
- **`AudioManager.cs`** + **`GameAudio.cs`** + **`GameAudioHost.cs`** + **`GameMusic.cs`** (**-170L** đến **-255L**): xóa `sfxSource` chết trên `CoreServices.prefab`, bỏ `FindMatchingGroups` runtime fallback (`GameAudioSettings.asset` đã gán đủ 7 mixer groups), bake sẵn đủ pool voice `AudioSource` trên `CoreServices.prefab` để bỏ `voiceTemplate` `Instantiate`.
- **`HitboxSegment.cs`** (-55L) + **`PlayerPrefabCatalog.cs`** (-58L): cả 8 enemy prefabs đã serialize đủ `ownerNetworkObject`/`damageTarget`/`damageMultiplier`; dời `IsComplete` về `#if UNITY_EDITOR`.
- **Dead methods/fallbacks lẻ (~210L):** `AttackSlotManager.cs` (-53L), `DirectorSpawnService.cs` (-96L nhánh non-campaign), `DirectorZone.cs` (-20L), `DirectorSpawnAnchor.cs` (-10L), `PlayerProfiler.cs` (-42L), `RubberBandingSystem.cs` (-34L), `CampaignDialogue.cs` (-45L dead methods), `Singleton.cs`/`SceneSingleton.cs`/`ObjectPooling.cs`/`GameLog.cs` (-105L).

---

### Đợt 8 — Đưa toàn bộ UI Layout, Styling, Prefab & Button Listeners về UGUI Editor
- **Ước tính giảm:** **Xóa 10 file**, cắt tổng cộng **~3,100–3,400 dòng**.
- **Yêu cầu theo `AGENTS.md`:** Cần giữ nguyên bố cục hiển thị tương đương; với màn hình có thay đổi UI hiển thị cần chụp trước/sau ở 1080p & 4K.

#### 2.3 File xóa hẳn
1. `CampaignTextHighlight.cs` (**285L**) — thay 80+ từ khóa Regex bằng `<style="Accent">`/`<style="Danger">` trực tiếp trong `CampaignContentCatalog.asset` + 2 `TMP_StyleSheet` (Dark/Paper). *(5 test files.)*
2. `HighContrast.cs` (**145L**, **0 test blocker**) — đang `AddComponent` runtime + `FindObjectsByType<Canvas>` + so tên chuỗi & 13 sprite; thay bằng opt-in serialized targets trên prefab hoặc CanvasGroup/Animator.
3. `HudSkin.cs` (**53L**) — gán trực tiếp 3 sprite trên `GameScene.unity`, gộp 12 dòng `HudPanelOpacity` vào `SettingsManager.cs`. *(2 test files.)*
4. `DifficultyCopy.cs` (15L), `LeaveConfirmCopy.cs` (52L), `DisconnectNoticeCopy.cs` (42L) — đưa các chuỗi cố định vào ScriptableObject / Inspector.
5. `ReaderOptionView.cs` (24L), `ReaderHintView.cs` (17L), `ReaderKeycapView.cs` (16L), `ReaderLineView.cs` (16L) — dựng sẵn cấu trúc tĩnh trong 2 prefab Paper & Terminal Reader thay vì `Instantiate`/`Destroy` mỗi lần render.

#### 2.4 Cắt mạnh RectTransform / Layout / Style / Listeners bằng code
- **`CampaignHUD.Reader.cs`** (716L → ~240L, **-460L**): tách `PaperReaderPanel` và `TerminalReaderPanel` làm 2 prefab/root riêng (bỏ hoàn toàn `ApplySkin`, `localRotation = -0.6f`, `AddRow` `offsetMin/Max`, `FitRowHeight`); gắn sẵn World-Space `Canvas` + `CinemachineCamera` lên prefab máy tính CRT thay vì tính `unitsPerMetre`/`CrtOverscan` bằng code; chuyển `PaperLettering`/chuỗi cố định vào `CampaignContentCatalog.asset`.
- **`HUDManager.cs`** (931L → ~570L, **-350L**): dựng sẵn 4 `DirectionalDamageStain0..3` trong `GameScene.unity` (bỏ `new GameObject` + `RectMask2D` runtime); xóa `interactionPromptText`/`ammoSlash`/`infectionFill`/`SetScopeVisible`/`FormatKeyName` chết; chuyển fade/vignette sang UGUI `Animator`.
- **`SettingsUI.cs` + `SettingsUI.Display.cs`** (706L → ~400L, **-300L**): gom 10 button keybind rời thành 1 mảng `KeybindRow[]` trên `SettingsPanel.prefab`; dùng `ToggleGroup` cho tab (bỏ `transform.Find("SelectionRule")`); gắn sẵn `ConfirmDialog` inactive; nối UnityEvents trong Inspector.
- **`TeamInventoryUI.cs`** (655L → ~440L, **-210L**): xóa `campaignPanel` & state machine `pendingFile` chết; bỏ `minHeight` hardcode; dùng `ToggleGroup` + `Scrollbar` auto-hide. *(Lưu ý: 3 test có reflection vào field private của `TeamInventoryUI`.)*
- **`CampaignHUD.FactoryDestinations.cs`** (354L → ~195L, **-155L**): thay toàn bộ `offsetMin/Max`/`BalancedWidth` & vòng lặp `textInfo.characterInfo` bằng `VerticalLayoutGroup` + `ContentSizeFitter` + TMP `<sprite name="CheckTick">`.
- **`WaitingRoomUI.cs`** (**-155L**, 0 test blocker): cố định sẵn 4 dòng roster + 1 dòng OpenSlots trong `LobbyScene.unity` (bỏ `Instantiate`/`Destroy`), điền sẵn 4 option `TMP_Dropdown` trong Scene, nối UnityEvents.
- **`InGameMenuUI.cs`** (**-125L**, 0 test blocker): thay `CacheShiftRows()` dịch `anchoredPosition.y` + resize `pauseShell` bằng `VerticalLayoutGroup` + `ContentSizeFitter` + dùng `ConfirmDialog.prefab` + nối UnityEvents.
- **`LobbyUI.cs`** (**-130L**): nối 10 UnityEvents trên `MainMenu.unity` + dùng `CanvasGroup.interactable` thay vòng lặp 6 button.
- **`CampaignHUD.cs`** (-120L) + **`CampaignHUD.PinnedClue.cs`** (-10L) + **`CampaignHUD.Navigation.cs`** (-50L) + **`HudLayout.cs`** (-82L): gom `Tracker` + `PinnedClue` vào `TrackerColumn` (`VerticalLayoutGroup`, scale 0.62); chuyển nhịp pulse waypoint sang Animator; bỏ `HudLayout.PeripheralRoot` tự `new GameObject`.
- **`CampaignStatusUI.cs`** (-75L), **`LoadingScreen.cs`** (-55L — Animator xoay spinner + `HorizontalLayoutGroup`/`ContentSizeFitter`), **`SelectedUiTheme.cs`** (-48L dead tokens), **`InteractionPromptView.cs`** (-55L), **`PlayerRosterEntryView.cs`** (-13L), **`ConfirmDialogView`/`MenuHintBar`/`SquadHUD`** (-70L).

---

### Đợt 9 — Chuyển Pose, Animation, Timeline, VFX, Audio Cue & Recoil Curve (không bị reflection Player 3P) về Unity Editor
- **Ước tính giảm:** **Xóa 9 file**, cắt tổng cộng **~3,200–3,400 dòng**.

#### 2.5 File xóa hẳn
1. `GrenadeThrowAnimation.cs` (**154L**, 0 test blocker) + `SurvivalArmPose.cs` (**46L**, 0 test blocker) — gắn `heldGrenade` sẵn dưới xương tay trên 4 Player prefabs, điều khiển bằng Animator `GrenadeAim`/`GrenadeThrow` + **Animation Event** phát âm ném.
2. `GrenadeAimGuide.cs` (**136L**) — thay 115 UI `Image` sinh runtime bằng 1 `LineRenderer` 3D cấu hình sẵn trên Player prefab (~15L `SetPositions`). *(1 test reflection tên type trong `MatchLoadingHostTests.cs:659`.)*
3. `SurvivalPickupPresentation.cs` (**72L**) — thay polling `LateUpdate` bằng shader outline tự mờ theo khoảng cách + bật/tắt 1 child highlight khi aim. *(1 test reflection `outlineState` trong `JournalGuidanceAcceptanceTests.cs`.)*
4. `VisualBulletProjectile.cs` (**72L**, 0 test blocker) — thay bằng 1 `ParticleSystem` tracer đặt ở nòng súng.
5. `RecoilPopBuffer.cs` (**82L**, 0 test blocker) + `UnrealRecoilCurve.cs` (**108L**, 0 test blocker) — đổi 6 file `*RecoilPattern.asset` sang Unity `AnimationCurve` gốc.
6. `HelicopterRappellerPose.cs` (**113L**) + `HelicopterInsertionRope.cs` (**88L**) — chuyển hoàn toàn vào `FactoryInsertion.playable` Timeline (Animation Tracks + crossfade + vertex-shader sway cho dây thừng).

#### 2.6 Cắt mạnh
- **`Weapon.cs`** (1,412L → ~950L, **-460L**): chuyển ADS viewmodel solver (`TryCalculateAimedViewmodelPose`) sang ADS `AnimationClip`/BlendTree hoặc offset prefab; chuyển Odin continuous-fire frame-scrubbing sang `Loop Time` clip + `IsFiring` Bool; thay `SpawnSurfaceImpact` sang pool + `Stop Action = Disable`.
- **`HelicopterInsertionRappel.cs`** (441L → ~145L, **-295L**): đưa quỹ đạo actor, dây thừng, chuyển động 4 camera Cinemachine (`EvaluateShots`/`SetShotOrigins`) và tắt đèn cabin vào `FactoryInsertion.playable` Timeline; C# chỉ bind 1–4 actor theo party live và đồng bộ thời gian theo server.
- **`EnemyAI.cs`** (-265L) + **`SI_Tank.cs`** (-130L) + **`SI_Infector.cs`** (-115L) + **`SI_Screamer.cs`** (-55L) + **`EnemyVoice.cs`** (-55L) + **`SpecialInfectedRegistry.cs`** (-80L): chuẩn hóa tham số `AnimatorController`, xóa `BehaviorTree` thừa & `Apply Root Motion` trên prefab, set `NetworkTransform` trực tiếp trên prefab, chuyển windup/stab/slam/death/attack audio sang **Animation Events**, đưa bảng `InitializeDefaultTypes()` sang SO/Inspector.
- **`WeaponManager.cs`** (-240L) + **`WeaponAudio.cs`** (-142L) + **`WeaponData.cs`** (-55L) + **`RecoilPattern.cs`** (-80L) + **`WeaponReloadTimeline.cs`** (-50L): chuyển foley nạp/rút súng sang **Animation Events**, chuẩn hóa 3P AnimatorController transitions.
- **`SurvivalPresentation.cs`** (-150L, **0 test blocker**): bỏ `Mathf.Sin` lắc medkit/antidote + camera shake bằng code → chuyển sang `AnimationClip` trên FP/3P Animator.
- **`SurvivalEffects.cs`** (-140L): chỉnh `FireEffect.prefab`/`FireBurst.prefab` bằng ParticleSystem Inspector + AudioSource prefab (bỏ vòng lặp `EmitParams` + `BuildFireSites`). *(1 reflection test: `GrenadeImpactTests.cs:64`.)*
- **`InsertionAudio.cs`** (-72L): chuyển âm cửa trực thăng sang Audio Track / Signal Emitter trên `FactoryInsertion.playable`.

---

### Đợt 10 — Dọn sạch cụm Procedural Bone/Playables cuối cùng (cần phép sửa/thay Reflection Tests cũ)
- **Ước tính giảm:** **Xóa 5 file**, cắt tổng cộng **~1,900 dòng**.
- **Ràng buộc quan trọng:** Toàn bộ cụm này trước đây phải giữ lại **chỉ vì các bộ test cũ dùng Reflection chọc thẳng vào field private** (`graph`, `humanoidAvatar`, `bodyDefaults`, `ArmsMask`, `LastBone`, `BloodSpawnedCount`) hoặc unit-test hàm nội bộ:
  - `Assets/Tests/PlayerLife/`: `PlayerDownedPoseTests.cs`, `PlayerKneeCorrectiveTests.cs`, `PlayerLifeAvatarScaleTests.cs`, `PlayerLifeHostClientTests.cs`, `PlayerLifeOutputOrderTests.cs`, `FirstPersonHeadBobTests.cs`, `PlayerSidearmHoldBaker.cs`.
  - `Assets/Tests/HitReaction/`: `EnemyHitReactionRulesTests.cs`, `EnemyHitReactionPlayTests.cs`, `EnemyHitReactionHostClientTests.cs`.
  - `Assets/Tests/QaAudio/Editor/QaAudioTests.cs` (`ClosestGround`/`ResolveFootstep`).

#### 2.7 Danh sách xóa & cắt ở Đợt 10
- **Xóa hẳn 5 file (894L):**
  1. `PlayerDownedPose.cs` (285L) — thay bằng Downed `AnimationClip` + Arms `AvatarMask` + `OnAnimatorIK`/`AimConstraint`.
  2. `PlayerSidearmHoldPose.cs` (46L) — thay bằng Clip cầm súng trên Arms `AvatarMask` + socket prefab.
  3. `PlayerLifeAnimationSet.cs` (60L) — thay bằng sub-state machine Death/Downed trong 3P `AnimatorController`.
  4. `FirstPersonHeadBob.cs` (268L) — thay bằng BlendTree `AnimationClip` trên CameraBob/WeaponBob pivot (hoặc Cinemachine Noise).
  5. `EnemyHitReactionPresenter.cs` (235L) — thay bằng Additive Hit-Flinch layer trong Enemy `AnimatorController` + `ParticleSystem` máu được pool.
- **Cắt mạnh 5 file (~1,010L):**
  1. `PlayerLifePresenter.cs` (557L → ~35L, **-520L**): xóa toàn bộ `PlayableGraph`, `Rebind()`, `RestHelperBones`, `RestoreKneeCorrectives`, `Mathf.Sin` thở 1P.
  2. `PlayerVisibilityController.cs` (**-135L**): thống nhất 1 Avatar/AnimatorController cho mỗi nhân vật, xóa hot-swap `avatar` + `Rebind()`.
  3. `MouseMovement.cs` (**-125L**): xóa wiring `FirstPersonHeadBob` & `FindObjectsByType` AudioListener.
  4. `PlayerAudio.cs` (**-145L**): chuyển bước chân sang **Animation Events** trên clip Walk/Sprint & thở downed sang `AudioSource` Loop trên trạng thái Downed.
  5. `EnemyAI.HitReaction.cs` (**-85L**): chỉ replicate `hitKind`/`HitboxZone` kích hoạt Additive flinch layer, bỏ lượng tử hóa tọa độ xương.

---

## 3. Phần lõi bắt buộc giữ bằng C# (~179 file / ~32,300 dòng — KHÔNG code không làm nổi)

1. **Netcode & Server Authority (`~5,000L`):** `NetworkGameManager`, `NetworkSessionContracts`, `PlayerSessionRegistry`, `LagCompensationManager`, `ServerTelemetryAggregator`, `PickupTransactionService`, `NetworkPayloads`, `PlayerRuntimeSnapshot`, `EnemyReplicatedState`, `GameplayClock`, `NetworkTimer`, `NetworkSpawnManager`.
2. **FPS Controller & Combat (`~6,500L`):** `PlayerMovement` (prediction/reconciliation/interpolation), `MouseMovement` (aim & recoil look), `PlayerHealth`, `PlayerInfectionController`, `WeaponFireHandler`, `WeaponServerState`, `WeaponStability`, `WeaponStabilityPrediction`, `RecoilController`, `WeaponBallistics`, `WeaponInputHandler`, `InteractionManager`, `PickupItem`, `SurvivalInventory`, `SurvivalProjectile`, `SurvivalFireZone`, `SurvivalDamage`.
3. **AI & Enemy Gameplay (`~7,000L`):** `AIDirector` (adaptive core), `AdaptiveDifficultyDomain` (logic tính độ khó), `AdaptiveDifficultyMetricsCollector`, `DirectorPressure`, `DirectorSpawnService`, `AttackSlotManager`, `PlayerProfiler`, `RubberBandingSystem`, `InfectionThreatService`, `EnemyAI`, `EnemyHealth`, `EnemyMeleeAttack`, `SpecialInfectedBase`, `SI_Tank`/`SI_Infector`/`SI_Screamer` (AI & ability state machines), `SpecialEscapePlanner`, `ZombiePoolManager`, `ZombieFactory`.
4. **Campaign Server Logic & Save/Load (`~3,500L`):** `CampaignMissionController` (+ `.Insertion`, `.Supply`, `.Tank`), `CampaignTypes` (state bitmask & rules), `CampaignCheckpoint` (JSON v1–v5 atomic save/load), `CampaignDialogue` (hàng đợi ưu tiên radio), `CampaignDoor` (anti-crush), `CampaignPlacement` (NavMesh validation), `CampaignObjectiveSelection`, `WorldRecoveryService`.
5. **Dynamic UI Binding, Projection & Screen Stack (`~3,500L`):** `UiStateStack`, `FocusMemory`, `UiSafeArea`, `HudMarkerProjection`, `CampaignHUD.Navigation` (chiếu 3D→2D + né vật cản HUD), `SpectatorController`, `SettingsManager`, `DisplayModes`, `ControlsGuide`, `SessionExitPolicy`, `CampaignHintPacer`, `CampaignSaveNotice`, `MatchLoadingScreen`, phần data-binding gọn nhẹ của `HUDManager`/`CampaignHUD`/`TeamInventoryUI`/`SettingsUI`/`LobbyUI`/`WaitingRoomUI`/`InGameMenuUI`.
6. **Input, Audio Engine & ScriptableObject Schemas (`~2,500L`):** `InputManager` (lõi Input System), `GameAudio`/`GameAudioHost`/`GameMusic`/`AudioRules`, `ObjectPooling`, `DamageInfo`/`IDamageable`/`HitboxSegment`, và các ScriptableObject schema (`CampaignContentCatalog`, `CampaignSettings`, `WeaponData`, `SoundEvent`, `EnemyScalingProfile`, `StaticDifficultyProfileAsset`, `AdaptiveDirectorPolicyAsset`, `AdaptiveDifficultyPolicyAsset`, `NetworkHardeningConfig`, `PlayerPrefabCatalog`, `SelectedUiTheme`).

---

## 4. Nhật ký hoàn tất Đợt 7 (2026-12-10)

### 4.1 Kết quả đo thực tế
- **Trước Đợt 7 (sau Đợt 6):** `224` file `.cs` / `46,161` dòng trong `Assets/FPS`.
- **Sau Đợt 7:** **`210` file `.cs` / `42,738` dòng** trong `Assets/FPS`.
  - **Giảm ròng Đợt 7:** **`-14` file `.cs`, `-3,423` dòng** (xóa hoàn toàn `2,479` dòng từ 14 file bị xóa + cắt `944` dòng code chết/fallback/trùng lặp trong các file Runtime).
  - **Tổng giảm tích lũy từ baseline ban đầu (`261` file / `52,393` dòng):** **`-51` file (54 file đã xóa vĩnh viễn), `-9,655` dòng (-18.4%)**.
- **Dọn test cũ & Editor tạm:** Đã xóa `14` file test cũ gắn với các công cụ dev/QA/peer-probe bị xóa + xóa thư mục rỗng `Assets/Tests/TechBatch4` & `Assets/FPS/Features/Missions/Editor`; `Assets/Editor` không tồn tại (đã xóa `Batch7AuthoringPass.cs` ngay sau khi chạy).

### 4.2 Authoring trong Unity Editor đã lưu (Save Gate sạch)
- Tạo mới & gán `Assets/FPS/Features/AI/Content/Difficulty/AdaptiveDifficultyPolicy.asset` lên `AIDirector` trong `GameScene.unity`.
- `CoreServices.prefab`: gỡ `AudioManager.sfxSource`, xóa child `SFXSources` chết; bake đủ **48** pooled voice `AudioSource` trên `GameAudioHost.voices[]` và xóa `voiceTemplate`.
- `MainMenu.unity`: gán trực tiếp `NetworkHardeningConfig.asset`, `PlayerPrefabCatalog.asset` trên `NetworkGameManager` và `FPSInputActions.inputactions` trên `InputManager`.
- `LobbyScene.unity`: gán trực tiếp `PlayerPrefabCatalog.asset` trên `WaitingRoomManager`.
- `GameScene.unity`: gán `NetworkHardeningConfig.asset` & `PlayerPrefabCatalog.asset` trên `NetworkGameManager`, gán `DirectorZone.cachedBounds` (`BoxCollider`) cho tất cả `21` zone, chuyển `19` điểm recovery trên `CampaignChapterRoot` và `8` điểm trên `WorldRecoveryService` sang `Transform[]` và xóa toàn bộ `19` component `MapRecoveryPoint`.

### 4.3 Danh sách 14 file `.cs` đã xóa khỏi `Assets/FPS` (kiểm chứng `0` GUID hits)
1. `Assets/FPS/Features/AI/Runtime/DirectorBenchmark.cs` (-631L)
2. `Assets/FPS/Features/AI/Runtime/DirectorBenchmarkBootstrap.cs` (-190L)
3. `Assets/FPS/Features/AI/Runtime/DirectorEvaluationCsv.cs` (-70L)
4. `Assets/FPS/Features/AI/Runtime/AIDirector.Trace.cs` (-55L)
5. `Assets/FPS/Features/Missions/Runtime/CampaignPeerProbe.cs` (-545L)
6. `Assets/FPS/Features/Missions/Runtime/BalanceTrace.cs` (-182L)
7. `Assets/FPS/Features/Missions/Editor/NavMeshReachProbe.cs` (-269L)
8. `Assets/FPS/Features/Missions/Editor/BuildIdentityWriter.cs` (-103L)
9. `Assets/FPS/Features/Missions/Editor/CampaignPeerBuild.cs` (-42L)
10. `Assets/FPS/Features/Networking/Runtime/BuildIdentity.cs` (-81L)
11. `Assets/FPS/Features/UI/Runtime/ProductMigration.cs` (-244L)
12. `Assets/FPS/Features/World/Runtime/MapRecoveryPoint.cs` (-20L)
13. `Assets/FPS/Features/Networking/Runtime/SpawnRequest.cs` (-22L)
14. `Assets/FPS/Features/UI/Runtime/TacticalUiTheme.cs` (-11L)

*(Giữ lại `CampaignInteractionProxy.cs` 29L vì có `18` instance đang gắn trên scenery prefab/multi-step trong `GameScene.unity`, và giữ `NetworkGameplayPolicy.cs` 28L làm hằng số tick/rewind dùng chung cho 10 file runtime.)*

### 4.4 Các file Runtime đã cắt gọn code chết / fallback / trùng lặp
- **AI:** `AIDirector.cs` (-244L, xóa toàn bộ legacy 3-phase director & fallback), `AIDirector.AdaptiveBridge.cs` (-37L), `DirectorPressure.cs` (-28L), `AttackSlotManager.cs` (-23L), `DirectorSpawnService.cs` (-50L), `DirectorZone.cs` (-20L), `DirectorSpawnAnchor.cs` (-10L), `PlayerProfiler.cs` (-16L), `RubberBandingSystem.cs` (-21L).
- **Missions / World / Combat:** `CampaignMissionController.Tank.cs` (-65L), `CampaignDialogue.cs` (-25L), `WorldRecoveryService.cs` + `CampaignChapterRoot.cs` + `CampaignPlacement.cs` (dùng `Transform[]`), `SI_Infector.cs` / `PlayerHealth.cs` / `PlayerInfectionController.cs` / `SurvivalInventory.cs` / `WeaponManager.cs` / `WeaponFireHandler.cs` (gỡ toàn bộ hook `BalanceTrace`), `SpecialInfectedRegistry.cs` / `SpecialInfectedBase.cs` / `EnemyAI.cs`.
- **Networking / Input / Audio / Core / UI:** `InputManager.cs` (-169L, bỏ cầu nối `KeyCode` cũ & `Resources.Load`), `NetworkMatchStateManager.cs` (-117L, bỏ respawn timer ngoài campaign chết), `NetworkHardeningConfig.cs` (-68L, bỏ struct `NetworkHardeningSettings` trùng lặp), `NetworkGameManager.cs` (-31L) + `.SceneLoading.cs` (-3L), `WaitingRoomManager.cs` (-10L), `PlayerPrefabCatalog.cs` (-28L), `NetworkSpawnManager.cs`, `AudioManager.cs` (-8L), `GameAudio.cs` (-20L), `GameAudioHost.cs` (-16L), `GameMusic.cs`, `HUDManager.cs` (-9L), `LobbyUI.cs`, `HitboxSegment.cs` (-14L), `Singleton.cs` (-74L), `SceneSingleton.cs` (-30L), `ObjectPooling.cs` (-36L).

### 4.5 Kiểm chứng
- **Compile:** `debug_get_errors.count == 0` (0 lỗi compile cả Runtime và Tests).
- **EditMode Tests (`jobId: 9a35a9eb`, `filter: "FPS"`):** **`640/641 passed` — 0 regression** (duy nhất 1 lỗi pre-existing là `FPS.Tests.AudioContentTests.EveryEventHasClipsAndEveryClipFolderHasASourceNote` do thiếu `Assets/FPS/Features/Audio/Content/Weapons/SOURCE.md` từ trước).
- **Save Gate:** `MainMenu.unity`, `LobbyScene.unity`, `GameScene.unity` đã lưu sạch (`isDirty: false`).
- **Codebase Memory:** Đã re-index `E-Unity-Project-FPS-Assets-FPS` (`rc: 0`).
- **Quy tắc áp dụng:** `AGENTS.md` (Unity-Skills, Save Gate, 0-GUID check, báo cáo tiếng Việt ngoài `Assets/`) và `Universal Dev Kit`.

---

## 5. Nhật ký hoàn tất Đợt 8 (2026-12-10)

### 5.1 Kết quả đo thực tế
- **Trước Đợt 8 (sau Đợt 7):** `210` file `.cs` / `42,738` dòng trong `Assets/FPS`.
- **Sau Đợt 8:** **`207` file `.cs` / `42,027` dòng** trong `Assets/FPS`.
  - **Giảm ròng Đợt 8:** **`-3` file `.cs`, `-711` dòng** (xóa hoàn toàn `213` dòng từ 3 file bị xóa + cắt `498` dòng UI layout, listeners, runtime instantiation, polling & dead tokens).
  - **Tổng giảm tích lũy từ baseline ban đầu (`261` file / `52,393` dòng):** **`-54` file (57 file đã xóa vĩnh viễn), `-10,366` dòng (-19.8%)**.
- **File tạm:** Đã xóa `Assets/Editor/Batch8AuthoringPass.cs` (+ `.meta` + `Assets/Editor` rỗng).

### 5.2 Authoring trong Unity Editor đã lưu (Save Gate sạch)
- **`LoadingScreen.prefab`:** tạo `Assets/FPS/Features/UI/Content/Animations/LoadingSpinner_Spin.anim` + `LoadingSpinner.controller` (`Update Mode = Unscaled Time`) gắn lên `Spinner`; thêm `HorizontalLayoutGroup` + `ContentSizeFitter (Horizontal: Preferred Size)` + `LayoutElement` trên `Content/Status` (giữ đúng chiều rộng gốc `146.0` và cạnh phải `offsetMax` khi text mở rộng sang trái).
- **`ConfirmDialog.prefab`:** nối persistent UnityEvents cho `confirmButton → Confirm` và `cancelButton → Cancel`.
- **`SettingsPanel.prefab` + instances trong `MainMenu.unity` & `GameScene.unity`:** gom toàn bộ `23` nút keybind rời thành 1 mảng `keybindRows[23]`, pre-place `DisplayConfirmDialog` inactive làm last sibling, nối `5` persistent tab/reset UnityEvents.
- **`MainMenu.unity` (`LobbyUI`):** thêm `CanvasGroup` trên `playPopup`, đặt sẵn thứ tự sibling cho `playPopup`/`settingsPopup`, nối `10` persistent UnityEvents cho 8 nút + 2 input callbacks.
- **`LobbyScene.unity` (`WaitingRoomUI`):** điền sẵn `4` option nhân vật trên `characterDropdown`, điền sẵn `4` chuỗi `difficultyDescriptions`, pre-author sẵn `4` `PlayerSlot0..3` + `1` `OpenSlotsRow` (đã bake sẵn `LayoutElement` 52px & `detail` offsets `(-44, -12)`), pre-place `LeaveConfirmPanel` inactive làm last sibling, nối `6` persistent UnityEvents.
- **`GameScene.unity`:**
  - `InGameMenuUI`: gắn `VerticalLayoutGroup` (`hPad=52`, `spacing=16`) + `ContentSizeFitter (Vertical: Preferred Size)` trên `PauseShell` (đặt `ignoreLayout = true` trên `SurfaceWear`), tắt sẵn 3 panel, nối `7` persistent button UnityEvents.
  - `HUDManager`: pre-author sẵn `4` `DirectionalDamageStain0..3` (`RectMask2D` + child `Vignette` `Image`, centered anchors/pivot, inactive, đúng sibling index trước mỗi arc) và bake anchors/scale trên 4 arc.
  - `TeamInventoryUI`: gán trực tiếp `4` icon sprite (`KeyItem`, `Complete`, `Mission`, `Locked`) và nối `4` persistent `SelectTab(int)` UnityEvents.
  - `CampaignStatusUI`: nối persistent `OnEndSession` UnityEvent trên `endButton` và tắt `debriefEnd` chết.
  - `CampaignHUD`: gán `paperOptionFill`, bake màu `progress`/`status` và `pinnedClue.localScale = 0.62`.
- **Camera HDR/MSAA:** bake `allowHDR = true`, `allowMSAA = true`, `allowDynamicResolution = false` trực tiếp trên tất cả camera ở `MainMenu.unity` (2), `LobbyScene.unity` (3), `GameScene.unity` (6) và 4 Player Prefabs (8).

### 5.3 Danh sách 3 file `.cs` đã xóa khỏi `Assets/FPS` (kiểm chứng `0` GUID hits)
1. `Assets/FPS/Features/UI/Runtime/HighContrast.cs` (-145L)
2. `Assets/FPS/Features/UI/Runtime/HudSkin.cs` (-53L — gộp 12L `PanelOpacity` vào `SettingsManager.cs`)
3. `Assets/FPS/Features/UI/Runtime/DifficultyCopy.cs` (-15L)

### 5.4 Các file UI/Missions đã rút gọn mạnh
- `InGameMenuUI.cs` (-130L): xóa `CacheShiftRows`/`RowStep`/manual `anchoredPosition.y` + `sizeDelta.y` và xóa 7 runtime listeners.
- `WaitingRoomUI.cs` (-82L net) & `PlayerRosterEntryView.cs` (-11L): dùng 4+1 slot cố định, bỏ `Instantiate`/`Destroy` roster & `ConfirmDialog`, bỏ `LayoutElement`/`offsetMin/Max` hack, bỏ 6 runtime listeners.
- `HUDManager.cs` (-112L): xóa `EnsureDamageStains`, `ammoSlash`, `infectionFill`, `interactionPromptText`, `RefreshInteractionLayout`, `SetScopeVisible`, `FormatKeyName`, duplicate `OnDestroy`/`Start` wiring.
- `SettingsUI.cs` (-75L) & `SettingsUI.Display.cs` (-13L): gom 23 nút thành 1 mảng `keybindRows`, bỏ runtime `Instantiate` confirm dialog & tab/reset listeners.
- `LobbyUI.cs` (-65L): dùng `playPopupGroup.interactable`, bỏ `SetAsLastSibling`, bỏ 10 runtime listeners.
- `LoadingScreen.cs` (-15L & **0 `Update()`**): dùng Spinner `Animator` (`UnscaledTime`) + `HorizontalLayoutGroup`/`ContentSizeFitter` + `SceneManager.sceneLoaded`.
- `SelectedUiTheme.cs` (-28L), `TeamInventoryUI.cs` (-31L), `HudLayout.cs` (-6L, bỏ `new GameObject("HudSafeArea")`), `CampaignStatusUI.cs` (-4L), `ConfirmDialogView.cs` (-6L), `SettingsManager.cs` (-3L net, bỏ `FindObjectsByType<Camera>` & `AddComponent<HighContrast>()`), `MenuHint.cs` + `MenuHintBar.cs` (event-driven `MenuHint.Changed`, **0 `LateUpdate()`**), `CampaignHUD.cs`, `CampaignHUD.PinnedClue.cs`, `CampaignHUD.Reader.cs`, `CampaignMissionController.cs`.

### 5.5 Kiểm chứng
- **Compile:** `debug_get_errors.count == 0` (0 lỗi compile cả Runtime và Tests).
- **EditMode Tests (`jobId: e3210d52`, `filter: "FPS"`):** **`635/636 passed` — 0 regression** (duy nhất 1 fail pre-existing là `FPS.Tests.AudioContentTests.EveryEventHasClipsAndEveryClipFolderHasASourceNote` do thiếu `Assets/FPS/Features/Audio/Content/Weapons/SOURCE.md`).
- **Save Gate:** `MainMenu.unity`, `LobbyScene.unity`, `GameScene.unity` đã lưu sạch (`GameScene.unity` đang mở, `isDirty: false`).
- **Codebase Memory:** Đã re-index `E-Unity-Project-FPS-Assets-FPS` (`rc: 0`).
- **Quy tắc áp dụng:** `AGENTS.md` (Unity-Skills, Save Gate, 0-GUID check, báo cáo tiếng Việt ngoài `Assets/`) và `Universal Dev Kit`.

---

## 6. Nhật ký hoàn tất Đợt 9 (2026-12-10)

### 6.1 Kết quả đo đạc trước / sau Đợt 9
| Mốc | Số file `.cs` trong `Assets/FPS` | Tổng số dòng `.cs` | Thay đổi so với mốc trước |
|---|---:|---:|---|
| Baseline (trước Đợt 1) | 261 | 52,393 | — |
| Sau Đợt 7 | 210 | 42,738 | -14 file, -3,423 dòng |
| Sau Đợt 8 | 207 | 42,027 | -3 file, -711 dòng |
| **Sau Đợt 9** | **202** | **41,362** | **-5 file, -665 dòng** (tổng tích lũy từ Baseline: **-59 file net / 62 file đã xóa**, **-11,031 dòng / -21.1%**) |

### 6.2 Các hạng mục đã chuyển sang Scene / Prefab / AnimationClip / ParticleSystem / Material trong Unity Editor
- **Survival Medical Bob Animation:** Tạo `Assets/FPS/Features/Survival/Content/Animations/MedicalItem_UseBob.anim` và `MedicalItemBob.controller`; gắn trực tiếp lên object Medkit/Antidote 1P/3P và bake sẵn local position/rotation trên cả 4 player prefab (`Clove`, `Brimstone`, `Sage`, `Gekko`), bỏ hoàn toàn code dịch `Transform` bằng `Mathf.Sin` và 2-bone IK `SurvivalArmPose`.
- **Grenade Presentation & 3D Aim Line:** Di chuyển logic ném/cầm lựu đạn từ `GrenadeThrowAnimation` sang `SurvivalPresentation` trên cả 4 player prefab (parent sẵn `firstPersonHeldGrenade` vào tay 1P layer `FirstPerson` với grip offset/rotation cố định, clone `thirdPersonHeldGrenade` vào tay 3P layer `ThirdPerson`, gỡ component `GrenadeThrowAnimation`); gắn sẵn 3D `LineRenderer` (`GrenadeAimLine` + `Assets/FPS/Features/Survival/Content/Materials/GrenadeAimLine.mat`) và `GrenadeImpactMarker`, gỡ UI `GrenadeAimGuide` khỏi `GameScene.unity`; bake sẵn 4 nhãn tĩnh (`Frag`, `Fire`, `Medkit`, `Antidote`) trên `SurvivalHotbar` trong `GameScene.unity`.
- **Weapon Muzzle Tracer ParticleSystem:** Tạo `Assets/FPS/Features/Weapons/Content/Materials/BulletTracerParticle.mat`, gắn sẵn `ParticleSystem` `muzzleTracer` cho toàn bộ **24 `Weapon`** trên 4 player prefab và gỡ **4 `VisualBulletProjectile`** trên 4 bullet prefab.
- **Enemy Prefabs (8 prefab):** Bake sẵn cấu hình `NetworkTransform` (`Interpolate=true`, `UseUnreliableDeltas=true`, `UseHalfFloatPrecision=true`, `PositionThreshold=0.05f`, `RotAngleThreshold=1f`) trên 6 enemy prefab; xác nhận 0 component `BehaviorTree` còn sót; bake sẵn `specialType`, `allowedInSoloMode`, `specialHPMultiplier`, `abilityCooldown`, `staggerDuration` và `animator.applyRootMotion = false` trên `Infector`, `BookHeadMonster_withBlood`, `Tank`; xác nhận cả 5 AnimatorController của enemy đều khai báo sẵn float `Speed` và `LocomotionRate`.
- Đã xóa sạch script Editor tạm `Assets/Editor/Batch9AuthoringPass.cs` (+ `.meta` và thư mục rỗng `Assets/Editor`).

### 6.3 5 file `.cs` đã xóa vĩnh viễn khỏi `Assets/FPS` (đều kiểm tra 0 GUID ref trên toàn `Assets/`)
1. `Assets/FPS/Features/Survival/Runtime/SurvivalArmPose.cs` (-46L)
2. `Assets/FPS/Features/Survival/Runtime/GrenadeThrowAnimation.cs` (-154L)
3. `Assets/FPS/Features/Survival/Runtime/GrenadeAimGuide.cs` (-136L)
4. `Assets/FPS/Features/Weapons/Runtime/VisualBulletProjectile.cs` (-72L)
5. `Assets/FPS/Features/Weapons/Runtime/RecoilPopBuffer.cs` (-82L)

### 6.4 Các file Runtime đã rút gọn
- `Assets/FPS/Features/Survival/Runtime/SurvivalPresentation.cs`: bỏ toàn bộ `SurvivalArmPose` 2-bone IK và procedural `Mathf.Sin` medkit bob; thay bằng bật/tắt item gắn sẵn trên tay + Animator controller + cập nhật vị trí điểm trên 3D `LineRenderer` `GrenadeAimLine`.
- `Assets/FPS/Features/Survival/Runtime/SurvivalHotbar.cs`: bỏ tham chiếu `grenadeGuide` và bỏ gán lại `names[i].text = Labels[i]` mỗi lần refresh.
- `Assets/FPS/Features/Weapons/Runtime/Weapon.cs` (-37L net): bỏ `bulletPool`, `allowInstantiateFallbackInDevelopment`, `CanUseInstantiateFallback()` và nhánh `Instantiate`/`VisualBulletProjectile`; thay `SpawnVisualBullet` bằng gọi trực tiếp `muzzleTracer.Emit(...)`.
- `Assets/FPS/Features/Weapons/Runtime/RecoilController.cs` & `RecoilPattern.cs`: gỡ bỏ đường nối `RecoilPopBuffer` và các curve/field pop dư (giữ nguyên toán recoil lõi `UnrealRecoilCurve` và cosine/linear pulse đã có test kiểm chứng).
- `Assets/FPS/Features/Characters/Enemies/Runtime/EnemyAI.cs` (-107L): xóa `ConfigureNetworkTransform()` (đã bake trên prefab) và toàn bộ cụm cache/reflection `AnimatorParameterSupportByController`/`CacheAnimatorParameterSupport`/`WarnMissingAnimatorParameterOnce`, gọi trực tiếp `animator.SetFloat(...)`.
- `Assets/FPS/Features/Characters/Enemies/Runtime/SpecialInfected/SI_Infector.cs` (-21L), `SI_Screamer.cs` (-20L), `SI_Tank.cs` (-24L net): xóa `DisableBehaviorTreeBrain()`, `using UniBT;`, `animator.applyRootMotion = false` và các phép gán cứng serialized field trong constructor/`Start()` đã bake trên prefab.
- `Assets/FPS/Features/Characters/Enemies/Runtime/SpecialInfectedRegistry.cs` (-129L net): xóa `isImplemented`, `showDebugLogs`, `InitializeDefaultTypes()`, `RegisterSpecialPrefab`, `RegisterPlayableSpecialPrefab`, `CanPromoteToPlayable`.

### 6.5 Kiểm chứng
- **Compile:** `debug_get_errors.count == 0` (0 lỗi compile cả Runtime và Tests).
- **EditMode Tests (`jobId: 752499c8`, `filter: "FPS"`):** **`638/639 passed` — 0 regression** (duy nhất 1 fail pre-existing là `FPS.Tests.AudioContentTests.EveryEventHasClipsAndEveryClipFolderHasASourceNote` do thiếu `Assets/FPS/Features/Audio/Content/Weapons/SOURCE.md`).
- **Save Gate:** `GameScene.unity` đang mở, `isDirty: false`, `debug_get_errors.count == 0`, `Assets/Editor` không tồn tại.
- **Codebase Memory:** Đã re-index `E-Unity-Project-FPS-Assets-FPS` (`rc: 0`).
- **Quy tắc áp dụng:** `AGENTS.md` (Unity-Skills, Save Gate, 0-GUID check, báo cáo tiếng Việt ngoài `Assets/`) và `Universal Dev Kit`.

---

## 7. Nhật ký hoàn tất Đợt 10 (2026-12-10)

### 7.1 Kết quả đo đạc trước / sau Đợt 10
| Mốc | Số file `.cs` trong `Assets/FPS` | Tổng số dòng `.cs` | Thay đổi |
|---|---:|---:|---|
| Baseline (trước Đợt 1) | 261 | 52,393 | — |
| Sau Đợt 7 | 210 | 42,738 | -14 file, -3,423 dòng |
| Sau Đợt 8 | 207 | 42,027 | -3 file, -711 dòng |
| Sau Đợt 9 | 202 | 41,362 | -5 file, -665 dòng |
| **Sau Đợt 10** | **199** *(193 tracked + 6 file untracked tính năng song song)* | **40,221** | Đợt 10 xóa **5 file `.cs`** (cắt **~1,390 dòng**; net **-1,141 dòng** sau khi tính thêm 2 file untracked song song `SquadHUD.Teammates.cs`/`TeammateCue.cs`). Tổng tích lũy từ Baseline: **67 file `.cs` đã xóa vĩnh viễn** (`-68` tracked), **-12,172 dòng (-23.2%)**. |

### 7.2 Các hạng mục đã chuyển sang AnimationClip / AnimatorController / Prefab trong Unity Editor
- **First-Person Head Bob (`FP_HeadBob.controller`):** Tạo 3 clip `FP_HeadBob_Idle.anim`, `FP_HeadBob_Walk.anim`, `FP_HeadBob_Sprint.anim` và BlendTree 1D `Assets/FPS/Features/Characters/Player/Content/Animations/FP_HeadBob.controller` (tham số `BobWeight`). Chèn `CameraBobPivot` + `Animator` làm cha của `BodyCam` trên cả 4 player prefab (`BrimstonePlayer`, `ClovePlayer`, `GekkoPlayer`, `SagePlayer`) và nối `MouseMovement.headBobAnimator`.
- **Player 3P Life Controller (`PlayerLife3P.controller`):** Tạo `Assets/FPS/Features/Characters/Animation/Content/3P/Shared/PlayerLife3P.controller` (state `Downed`, `Death_Front`, `Death_Back`, `Death_Left`, `Death_Right`, `Death_Head`, `Death_Leg`, tham số `Down`, `Die`, `DeathIndex`) lấy clip trực tiếp từ `PlayerLifeAnimationSet.asset`. Nối `PlayerLifePresenter.lifeController` và chép 6 tham số camera 1P downed lên cả 4 player prefab, gỡ tham chiếu tới `PlayerLifeAnimationSet.asset` & `PlayerSidearmHoldPose.asset`.
- **Enemy Hit Flinch & Child Blood ParticleSystem:** Tạo `Assets/FPS/Features/Characters/Content/Enemies/Enemy_HitFlinch.anim`, gắn tham số Trigger `HitFlinch` + Additive Layer `HitReaction` (`Empty` ↔ `Flinch`) cho cả **6 Enemy AnimatorController** (`copzombie_l_actisdato`, `InfectorAnim`, `Screamer`, `TankAnimatorController`, `ZombieHumanoid`, `ZombieAnim`). Gắn child `HitBloodVfx` (từ `BloodSprayEffect.prefab`, `playOnAwake=false`, `SimulationSpace=World`) và nối `EnemyAI.hitBloodVfx` trên toàn bộ **8 Enemy Prefab**, đồng thời gỡ component `EnemyHitReactionPresenter`.
- Đã xóa sạch script Editor tạm `Assets/Editor/Batch10AuthoringPass.cs` (+ `.meta` và thư mục rỗng `Assets/Editor`) và lưu lại `GameScene.unity`.

### 7.3 File `.cs`, `.asset` và test cũ đã xóa vĩnh viễn (0 GUID ref trên toàn `Assets/`)
- **5 file `.cs` xóa khỏi `Assets/FPS` (894L):**
  1. `Assets/FPS/Features/Characters/Player/Runtime/PlayerDownedPose.cs` (-285L)
  2. `Assets/FPS/Features/Characters/Player/Runtime/PlayerSidearmHoldPose.cs` (-46L)
  3. `Assets/FPS/Features/Characters/Player/Runtime/PlayerLifeAnimationSet.cs` (-60L)
  4. `Assets/FPS/Features/Characters/Player/Runtime/FirstPersonHeadBob.cs` (-268L)
  5. `Assets/FPS/Features/Characters/Enemies/Runtime/EnemyHitReactionPresenter.cs` (-235L)
- **2 `.asset` thừa đã xóa:** `PlayerLifeAnimationSet.asset`, `PlayerSidearmHoldPose.asset`.
- **Test reflection/Playables/procedural cũ đã xóa theo phê duyệt:** `FirstPersonHeadBobTests.cs`, `PlayerKneeCorrectiveTests.cs`, toàn bộ `Assets/Tests/PlayerLife/PlayMode/` (`PlayerDownedPoseTests`, `PlayerLifeAvatarScaleTests`, `PlayerLifeOutputOrderTests`, `PlayerSidearmHoldBaker`, `PlayerSidearmHoldCapture`), `EnemyHitReactionPlayTests.cs`, `EnemyHitReactionCapture.cs`. Cập nhật `PlayerLifeRulesTests.cs` (xác minh `PlayerLife3P.controller`) và `EnemyHitReactionRulesTests.cs`.

### 7.4 Các file Runtime đã rút gọn
- `Assets/FPS/Features/Characters/Player/Runtime/PlayerLifePresenter.cs` (`557L` → `196L`, **-361L**): xóa toàn bộ `PlayableGraph`, `AnimationLayerMixerPlayable`, `HumanPoseHandler`, `CaptureBodyDefaults`, `CollectHelperBones`/`RestHelperBones`/`RestoreKneeCorrectives`/`SetKneeVolume`, `CaptureWeaponGrip`/`HoldWeaponInHand`, `Mathf.Sin` breathing; 3P chuyển sang điều khiển `PlayerLife3P.controller`.
- `Assets/FPS/Features/Characters/Player/Runtime/MouseMovement.cs` (**-59L net**): xóa toàn bộ `FirstPersonHeadBob` & offset polling, thay bằng đặt float `BobWeight` trên `headBobAnimator`.
- `Assets/FPS/Features/Weapons/Runtime/Weapon.cs` (**-31L net**): gỡ `SetHeadBobTemporarilySuppressed` và cộng tay `HeadBobWeapon*Offset`.
- `Assets/FPS/Features/Characters/Enemies/Runtime/EnemyAI.cs` & `EnemyAI.HitReaction.cs`: gỡ `[RequireComponent(typeof(EnemyHitReactionPresenter))]`, kích hoạt trigger `HitFlinch` + `hitBloodVfx.Play(true)` (0 `Instantiate`/`Destroy`).
- `Assets/FPS/Features/Characters/Player/Runtime/PlayerAudio.cs`: dời `StartBreath`/`StopBreath` khỏi `Update()` sang event `OnLifeStateChanged` + `OnEnable`.
- `Assets/FPS/Features/Characters/Player/Runtime/PlayerVisibilityController.cs`: gộp 4 vòng lặp tra cứu `animator.parameters` trùng lặp thành 1 hàm `HasParameter`, bỏ log spam `SetupVisibility`.
- `Assets/FPS/Features/UI/Runtime/HUDManager.cs`: tường minh `UnityEngine.UI.Outline` để tránh trùng tên class `Outline` từ `QuickOutline`.

### 7.5 Kiểm chứng
- **Compile:** `0` lỗi C# (Runtime & Tests).
- **EditMode Tests (`jobId: 43df345c`, `filter: "FPS"`):** **`638/639 passed` — 0 regression** (duy nhất 1 fail pre-existing là `FPS.Tests.AudioContentTests.EveryEventHasClipsAndEveryClipFolderHasASourceNote` do thiếu `Assets/FPS/Features/Audio/Content/Weapons/SOURCE.md`).
- **Save Gate:** `GameScene.unity` đã lưu sạch, đang mở, `isDirty: false`, `Assets/Editor` không tồn tại.
- **Codebase Memory:** Đã re-index `E-Unity-Project-FPS-Assets-FPS` (`rc: 0`).
- **Quy tắc áp dụng:** `AGENTS.md` (Unity-Skills, Save Gate, 0-GUID check, báo cáo tiếng Việt ngoài `Assets/`) và `Universal Dev Kit`.

# Rà soát: bỏ code, chuyển sang authoring trong scene/prefab/asset

Ngày: 2026-12-11 · Phạm vi: `Assets/FPS` (203 file C# runtime, khoảng 45k dòng; không tính `Assets/Tests`, `ThirdParty`)

## 1. Tiêu chí

Một đoạn code **được giữ** chỉ khi Unity không có cách authoring tương đương, tức là phải:

- quyết định theo trạng thái runtime (server authority, mạng, roster thay đổi, AI, input, save);
- tính toán theo dữ liệu chỉ có lúc chạy (world→screen, NavMesh, raycast, prediction);
- **nối** dữ liệu runtime vào nội dung đã authoring (bind actor vào Timeline track, set Animator parameter).

Mọi thứ còn lại phải nằm trong scene, prefab, Animator, Timeline, Cinemachine hoặc ScriptableObject: vị trí, kích thước, neo UI, màu, chữ, nhịp thời gian của cảnh diễn và chuyển động trình diễn.

## 2. Phương pháp và giới hạn bằng chứng

- Làm mới đồ thị tri thức `codebase-memory` (project `FPS-Assets`, 10.438 node / 36.619 edge). Có 2 file parse chưa trọn: `ZombieFactory.cs:48`, `HelicopterInsertionRappel.cs:374`; tôi đã đọc trực tiếp cả hai.
- Quét các mẫu dựng bằng code: `new GameObject`, `AddComponent`, gán `anchoredPosition/sizeDelta/anchor*`, `Lerp/Sin/SmoothStep`, literal `Vector3`, gán `.color/.fontSize`, hằng `const float`, chuỗi hiển thị.
- Đọc trực tiếp các điểm nóng. Đối chiếu với asset Timeline `FactoryInsertion.playable` và `EndingDock.playable`.
- **Chưa kiểm tra Editor state.** Tôi chỉ đọc code và YAML, không mở scene hay prefab qua Unity-Skills. Working tree đang có thay đổi chưa commit, không phải của lần rà này: `HUDManager.cs`, 3 scene, 3 prefab UI, `SurvivalHotbar.cs`… Báo cáo không sửa file nào.

## 3. Nhận định tổng quan

Cảm nhận "cái gì cũng code" **đúng một phần, nhưng không đúng cho toàn dự án**:

| Hạng mục | Thực trạng (đã kiểm chứng) |
|---|---|
| Vị trí thế giới (spawn, recovery, arrival, rope anchor) | Đã dùng `Transform` marker trong scene (`NetworkSpawnManager.spawnPoints`, `ZombieRegistry.spawnPoints`, `CampaignChapterRoot.recoveryPoints`). Chỉ còn 2 literal `Vector3` mang nghĩa vị trí, cả hai ở cutscene. |
| Animation nhân vật, cửa, zombie, Tank | Đã dùng Animator (`CampaignDoor` set bool `Open`; `EnemyAI`/`SI_Tank` gọi trigger). |
| Cảnh kết `EndingDock` | Authoring thuần: Timeline có Activation và Animation track, code chỉ giữ tham chiếu `endingDirector`. **Đây là chuẩn mẫu nên theo.** |
| Prop, map, mesh | Đã là asset trong `World/Content`; không còn `CreatePrimitive`/`new Mesh` dựng map. |
| **Cutscene trực thăng thả dây** | **Nặng code nhất.** Timeline chỉ lo máy bay, cửa, rotor, camera; người, dây, âm thanh, khung hình camera đều do code tính tay. |
| **Layout HUD** | **Nặng code.** Kích thước, neo, vị trí do hằng số C# và hàm đặt lại mỗi lần refresh. |
| Màu, cỡ chữ UI | Gán qua code hàng trăm chỗ (`CampaignHUD.Reader.cs` có 52 lần tham chiếu `Theme.*`). |
| Chữ hiển thị (tên chương, mục tiêu chương, lý do khóa) | Một phần đã nằm trong `CampaignContentCatalog`; phần còn lại vẫn là `switch` trong `CampaignTypes.cs`. |

Ước tính, trong khoảng **1.800–2.200 dòng** có thể xóa hoặc chuyển thành dữ liệu, chỉ chừng **10–15%** là code trình diễn thực sự. Khoảng 85% còn lại là netcode, AI, director, vũ khí, movement, save; chúng **phải** là code theo tiêu chí ở mục 1. Con số này là suy luận từ số dòng của các file và đoạn liên quan, chưa đo bằng diff thật.

## 4. Danh sách chuyển đổi (xếp theo lợi ích / rủi ro)

### P1: Cutscene trực thăng thả dây (lợi ích lớn nhất)

File: `Features/Missions/Runtime/HelicopterInsertionRappel.cs` (441 dòng), `HelicopterInsertionRope.cs` (88), `HelicopterRappellerPose.cs` (113), `Features/Audio/Runtime/InsertionAudio.cs` (112).

Code đang tự làm việc của Timeline:

- **Mốc thời gian hard-code:** `RopeRetractStart = 17.8f`, `RopeRetractEnd = 19.8f` (`:16`), dây hiện ở `t >= 7f` (`:226`), `DescentStart = 8.2f + …*.7f + …*4.6f` (`:381`), camera kéo ở `10.4f` (`:357`) và `21.2f` (`:369`).
- **Quỹ đạo người diễn tính bằng `Lerp`:** từ cabin ra điểm treo, xuống đất, rồi đi bộ (`:263-268`); chao người bằng `Mathf.Sin` (`:272-273`); vị trí cabin là literal `cabinStarts = new Vector3(-.8f,.83f,-3.75f)…` (`:49`).
- **Chọn clip bằng code:** `HelicopterRappellerPose.Pose()` gọi `SampleAnimation` tay giữa rappel, equip, walk và idle, kèm blend thủ công, IK tay tự viết (`SolveLimb`) và offset pole literal (`:78-80`).
- **Dây đung đưa bằng sin trên mesh** (`HelicopterInsertionRope.Curve.Offset`).
- **Camera:** `SetShotOrigins` dời gốc của 4 vcam mỗi frame (`:345-370`) thay vì dùng dolly hay track đã authoring.
- **Âm thanh:** rotor và cửa phát bằng clock tự viết (`InsertionAudio`) thay vì Audio track.

Cách authoring:

1. Thêm vào `FactoryInsertion.playable` 4 **Animation track** cho slot 1–4, mỗi slot có clip rappel → equip → walk → idle đặt sẵn trên timeline, kèm root motion hoặc animation vị trí (record trực tiếp trong Timeline). Mốc 8.2/8.9/12.8/13.5 s là vị trí clip, không phải hằng.
2. Thêm **Activation track** cho 2 dây và 2 anchor; dây dùng **Animation track** để scale/extend. Độ võng và đung đưa có thể bake thành clip, hoặc dùng `LineRenderer` với vài bone đã animate.
3. Thêm **Audio track** cho rotor loop, cửa mở, cửa đóng.
4. Camera: đặt từng vcam trên dolly hoặc spline đã vẽ sẵn, blend do Cinemachine track lo.
5. Tối màu nội thất cabin: Animation track trên property màu của material, hoặc Activation track bật một mesh che.
6. Tay nắm dây: dùng **Animation Rigging** (`TwoBoneIKConstraint`) có target là child của dây; weight là curve trong clip.

Code còn lại (không thể bỏ): khoảng 60–90 dòng để (a) lấy roster từ server; (b) `SetGenericBinding` gán actor đúng nhân vật vào track của slot, mute track của slot trống hoặc mất kết nối; (c) đặt `director.time` theo `campaign.Now - PhaseStarted` để mọi client đồng bộ; (d) ẩn renderer và camera người chơi trong lúc chiếu.

Trade-off cần biết: `AircraftOffset()` dời máy bay theo vị trí arrival của từng người chơi để dây luôn rơi ngoài marker. Khi authoring cố định, cần **đặt arrival marker cố định cho 4 slot** khớp với dây. Đây là thay đổi gameplay nhỏ (vị trí hạ cánh) và **cần duyệt gameplay flow** theo `AGENTS.md`.

Test bị ảnh hưởng: `Assets/Tests/CampaignRadio/Editor/HelicopterInsertionTests.cs` (269 dòng) đang test `Evaluate()` và `RopePointAtHeight`; cần viết lại thành test binding và đồng bộ thời gian.

### P2: Layout HUD bằng hằng số

File: `Features/UI/Runtime/HudLayout.cs` (97 dòng, 14 hằng kích thước), `CampaignHUD.cs:188-230`, `CampaignHUD.FactoryDestinations.cs` (376), `CampaignHUD.PinnedClue.cs:33`, `SquadHUD.Teammates.cs:216-236`.

- `HudLayout.Margin/VitalsWidth/CombatWidth/HotbarWidth/SquadBottom…` là kích thước panel. Đúng ra đó là `RectTransform` trong prefab HUD.
- `CampaignHUD.RefreshPresentation()` đặt lại anchor, pivot, vị trí của subtitle, progress và feedback mỗi lần refresh. `PlaceNarrowBands()` có nhánh riêng cho màn hẹp.
- Bộ theo dõi mục tiêu `UpdateTrackerPanel()` tự đo chiều cao chữ (`GetPreferredValues`) rồi `PlaceInTracker()` từng dòng: đây là việc của **`VerticalLayoutGroup` + `ContentSizeFitter`**.
- `SquadHUD.Teammates.cs:216` tạo icon "downed" bằng `new GameObject`; nên là child có sẵn trong prefab dòng teammate.

Cách authoring: prefab HUD có anchor đúng ở từng góc; tracker và subtitle dùng layout group. Chế độ màn hẹp dùng **hai layout dựng sẵn** (2 child root, bật/tắt theo tỉ lệ khung hình) hoặc `AspectRatioFitter`, thay cho phép tính.

Code còn lại: bật/tắt nhóm theo trạng thái (`GameplayVisible`), và một dòng chọn layout hẹp hay rộng.

Rủi ro: là thay đổi UI nhìn thấy được. Theo `AGENTS.md` cần chụp Game view trước/sau ở 1080p và 4K, kể cả 1024×768 cho chế độ hẹp. Nếu mục tiêu là "giữ nguyên hình", không cần duyệt mockup mới, nhưng vẫn cần ảnh so sánh. `Assets/Tests/HudLayout` (asmdef riêng) đang test `HudLayout` và sẽ phải bỏ hoặc viết lại.

### P2: Reader (đọc tài liệu và màn hình terminal)

File: `CampaignHUD.Reader.cs` (716 dòng; 31 lần gán màu/font, 52 lần tham chiếu `Theme.*`).

- `:120-145`: hai kiểu trang "giấy" và "màn hình" được tạo bằng cách đổi màu, kích thước (`PaperWidth`, `1060×760`), góc xoay `-.6f`, padding bằng code. Nên tách thành **hai prefab trang** (Paper, Terminal) và chỉ chọn instance.
- `TryFocusTerminal()` `:150-187`: tự tính khoảng cách và độ nâng camera để khung màn hình vừa (`Reach(.62f/.70f)`, `lift .20f/.14f`, nhận diện CRT bằng `size.x≈size.y`). Cách người làm: **đặt một `Transform` "ReaderCameraAnchor"** trên prefab mỗi loại terminal, chỉnh tay trong Scene view, code chỉ đưa camera tới anchor. Canvas world-space cũng nên đặt sẵn đúng mặt kính trong prefab, thay vì tính `unitsPerMetre`.

Code còn lại: mở/đóng, cuộn, focus và điều hướng hàng (`EventSystem`), nối dữ liệu file vào text.

### P2: Áp màu theme bằng code

Rải rác ở `HUDManager.cs` (27 lần gán), `CampaignHUD.Reader.cs`, `FactoryDestinations`, `SquadHUD`, `TeamInventoryUI`, `CampaignStatusUI`…

`AGENTS.md` yêu cầu "Style UI via `SelectedUiTheme`". Có thể giữ quy tắc đó mà vẫn bỏ code: tạo **một component nhỏ `ThemedGraphic`** với dropdown vai trò (Text / Muted / Accent / Danger…) gắn trên từng `Graphic` trong prefab. Người chỉnh chọn vai trò trong Inspector. Component tự áp màu ở `OnEnable`, và cả trong Edit Mode để thấy ngay. Khi đó mọi dòng `x.color = Theme.Y` cố định đều xóa được; chỉ giữ màu **phụ thuộc trạng thái** (đỏ khi máu thấp, highlight Tank). Đây là chỗ duy nhất trong báo cáo **đề xuất thêm code mới** (khoảng 40 dòng) để xóa nhiều trăm dòng.

### P3: Các điểm nhỏ, làm nhanh

| Điểm | Vị trí | Đề xuất |
|---|---|---|
| Viền mục tiêu dựng proxy mesh lúc chạy | `CampaignObjectiveOutline.cs:52-89` (`new GameObject`, `AddComponent<Outline>`, gộp submesh) | Tạo child "Outline" sẵn trong prefab prop với `Outline` tắt; code chỉ bật/tắt và đổi màu. Mesh 1-submesh làm một lần thành asset. |
| Vignette mép màn hình tạo bằng code | `HUDManager.cs:763-774` `CreateEdgeStain` | Child sẵn trong prefab HUD. Phần đặt vị trí theo hướng sát thương (`EdgeIndicatorLayout`) vẫn là code, vì phụ thuộc hướng runtime. |
| Nhận diện đường nối bằng tên GameObject | `CampaignPlacement.cs:20` `t.name == "FactoryAsylumConnection"` | Dùng component marker hoặc field trên `CampaignChapterRoot`; đổi tên trong scene sẽ không làm hỏng logic. |
| Camera khi bị hạ gục (downed) | `PlayerLifePresenter.cs:207-222` (`Lerp` vị trí mắt) | Animator trên camera rig với state Standing/Downed, hoặc giữ (chỉ khoảng 15 dòng). Ưu tiên thấp. |
| Rung camera do hiệu ứng sinh tồn | `SurvivalPresentation.cs:298` | Giữ: camera người chơi không dùng Cinemachine nên Impulse không áp được; chỉ 3 dòng. |
| Chữ hiển thị trong `switch` | `CampaignTypes.cs:285-296` (tên chương, mục tiêu chương), `:372-394` (lý do chờ), `:455`, `:517-569` (lý do khóa) | Đưa vào `CampaignContentCatalog`, vốn đã chứa title mục tiêu và file (comment ở `CampaignHUD.Navigation.cs:130` đã nói "catalog is the only source of objective names"). Logic điều kiện giữ trong code, chỉ chuyển chuỗi. |
| Luật mở cửa dạng enum `switch` | `CampaignDoor.cs:46-55` | Có thể giữ. Chuyển sang "mở khi các objective X đã xong" chọn trong Inspector thì linh hoạt hơn, nhưng vài luật (`LabArrival`, `ColdStorage`) là tổ hợp trạng thái nên vẫn cần code. Ưu tiên thấp. |
| Vòng lặp bắn liên tục: đồng bộ frame tay/súng bằng code | `Weapon.cs:286-366` | Cắt clip `Fire` thành clip loop riêng (theo `fireLoopStartFrame/EndFrame`) trong import settings, đặt state `FireLoop` loop trong Animator cho cả súng và tay cùng độ dài, code chỉ set bool `Firing`. Rủi ro trung bình vì đụng cảm giác bắn; cần test host/client. |

## 5. Những phần **phải giữ code** (không nên đụng)

- **Netcode và phiên chơi:** `NetworkGameManager*` (1.844+ dòng), Relay, `PlayerSessionRegistry`, `NetworkMatchStateManager`, lag compensation.
- **Luật chiến dịch phía server:** `CampaignMissionController*`, `CampaignRules`, checkpoint và resume, `CampaignPlacement` (NavMesh, kiểm tra chỗ đứng an toàn khi reconnect).
- **AI và director:** `EnemyAI`, `SI_*` (timing đòn đánh phía server qua coroutine là cần thiết cho authority), `AIDirector`, `AdaptiveDifficultyDomain`, `AttackSlotManager`.
- **Người chơi và vũ khí:** `PlayerMovement` (prediction và reconciliation), `MouseMovement`, `WeaponFireHandler`, ballistics, recoil, `InputManager`.
- **UI phụ thuộc runtime:** marker world→screen (`CampaignHUD.Navigation`), mũi tên mép (`EdgeIndicatorLayout`), `UiStateStack`, `UiSafeArea`, settings.

Các phần này có hằng số và `Lerp`, nhưng đó là logic hoặc tinh chỉnh cảm giác, không phải "dựng scene bằng code". Tham số nên tiếp tục để trong ScriptableObject (`WeaponData`, `EnemyScalingProfile`…), như hiện tại.

## 6. Thứ tự đề xuất và điều kiện duyệt

1. **P3 nhanh:** objective outline, vignette, marker thay tên, chuỗi vào catalog. Rủi ro thấp, không đổi hình.
2. **P1 cutscene:** lợi ích lớn nhất, đúng phàn nàn "cutscene cũng code". Cần: duyệt gameplay flow cho arrival marker cố định 4 slot; chạy Play Mode host và client với 1–4 người; chụp so sánh.
3. **P2 HUD, Reader, ThemedGraphic:** làm cùng nhau vì cùng đụng prefab HUD. Cần ảnh trước/sau ở 1080p, 4K và 1024×768. Nên chờ commit các thay đổi UI đang dở trong working tree (`HUDManager.cs`, prefab, scene) để tránh xung đột.

Mỗi bước cần Save Gate (lưu scene authoring, `AssetDatabase.SaveAssets()`, xác nhận scene sạch) và viết lại test tương ứng: `HelicopterInsertionTests`, `Assets/Tests/HudLayout`, `CampaignWaypointTests`, `AudioVisualCapture.EdgeCues`.

## 7. Kết quả thực hiện P3 (2026-12-11)

Đã làm 4 mục P3. Code runtime giảm **155 dòng xóa / 61 dòng thêm**, tức giảm ròng 94 dòng; 27 dòng thêm là kiểu dữ liệu chương trong catalog. Phần dựng object chuyển sang scene và asset.

| Mục | Trước | Sau (authoring) |
|---|---|---|
| Sàn dùng chung giữa chương | `CampaignPlacement` so tên `"FactoryAsylumConnection"` | Field `CampaignChapterRoot.sharedFloors`; trong GameScene, chương Factory trỏ tới `CampaignWorld/FactoryAsylumConnection`. Đổi tên object không còn làm hỏng logic. |
| Cảnh báo mối đe dọa (vệt và cung trắng) | `HUDManager` tạo 4 vệt + 4 cung bằng `new GameObject`/`Instantiate` ở lần dùng đầu | 8 object `ThreatProximityStain0–3` / `ThreatProximityArc0–3` dựng sẵn dưới `Canvas/MinimalHUDRoot/CombatFeedback`, cùng thứ tự sibling cũ (nằm dưới lớp đỏ), gán vào mảng serialized. Đã xóa `EnsureThreatCues`, `CreateEdgeStain`. |
| Viền mục tiêu (V) | `CampaignObjectiveOutline` tạo proxy, gộp submesh và `AddComponent<Outline>` lúc chạy | 42 child `Objective outline` (inactive, `Outline` tắt) dưới props của 20 mục tiêu, và 26 mesh proxy 1-submesh (UV3 smooth normal bake sẵn) trong `World/Content/Meshes/ObjectiveOutline/`. Component còn khoảng 30 dòng: chỉ bật/tắt và đổi màu. |
| Tên và mục tiêu chương | `switch` trong `CampaignRules.ChapterName/ChapterGoal` | Mảng `chapters` trong `CampaignContentCatalog.asset` (name, goal, revealedGoal, revealAfter). Chữ hiển thị giữ nguyên. Đã bỏ 2 chuỗi chết (goal ngắn của Asylum và Lab, runtime không dùng). |

Kiểm chứng:
- Biên dịch sạch, không có `error CS`.
- EditMode **1308/1315 đạt**, 5 skip, 2 lỗi **có sẵn trước, không liên quan**: `AudioContentTests…SourceNote` thiếu `Audio/Content/Weapons/SOURCE.md` (file không có trong git); `UnitySkills…RootSkillDoc_ShouldStayWithinByteBudget` (test của package bên thứ ba).
- Đã sửa 2 test bị ảnh hưởng: `CampaignStep2ContentTests` và `CampaignWaypointTests` nay đọc catalog asset; `TrackerTitle` nhận catalog làm tham số.
- Save Gate: GameScene đã lưu, `isDirty=false`. Script tạm `Assets/Editor/BatchP3AuthoringPass.cs` đã xóa. Thư mục `Assets/Temp` rỗng do lần chạy test tạo ra cũng đã xóa.

### Playtest Play Mode (solo host, được duyệt 2026-12-11)

Ảnh lưu ở `Reports/P3-authoring-2026-12-11/`. Ảnh bằng chứng cũ ở `Reports/FB-06-outline-2026-12-10/` và `Reports/SA-A2-2026-12-09/` bị test ghi đè trong lúc chạy; tôi đã trả lại bản gốc từ bản sao lưu (đã kiểm tra trùng khớp byte).

- **Viền mục tiêu:** `CaptureOutlineReviewSolo` **đạt**, chụp đủ 1080p và 4K (`open`, `objective-unmarked`, `objective-marked`, `behind-wall`). Ảnh `objective-marked` có viền cam mỏng quanh tủ "Production lever", tương đương ảnh 2026-12-10 của bản tạo lúc chạy; ảnh `unmarked` không có viền. Tiêu đề "MAIN QUEST · FACTORY / Recover the T9-17 case" đọc từ catalog hiển thị đúng.
- **Cảnh báo mối đe dọa:**
  - `CaptureThreatCuesSolo` **chập chờn**. Với code mới, chạy 3 lần: 2 lần hỏng, 1 lần đạt. Để kiểm tra A/B, tôi tạm khôi phục code HUD gốc (`HEAD`) và chạy lại: cũng hỏng ở vòng 4K. Nguyên nhân nằm trước phần đã sửa: zombie sinh ra ở 7,5 m vẫn "Moving" nhưng không tiến lại gần (vẫn 7,0–7,6 m sau 1,2 s), nên không đạt `ThreatProximity.MinClosingSpeed` và số cue = 0. Đây là hành vi AI/test có sẵn, không do P3.
  - Probe tạm (đã xóa) chụp đúng frame có cue. Ở **1080p**, `ThreatProximityArc0` dựng sẵn bật ở mép dưới (`anchoredPosition (0,-482.6)`, alpha 0,48), `ThreatProximityStain0` dùng sprite `DamageVignette` (alpha 0,17). Ảnh `threat-cue-1920x1080.png` có cung và vệt trắng. Ở **4K**, 4 lần thử đều không phát sinh cue vì cùng lỗi chập chờn ở trên, nên **chưa có ảnh 4K** cho cảnh báo mối đe dọa.
  - Nhận xét phụ, có từ trước: cung ở mép dưới nằm chồng sau hàng hotbar mới. Vị trí do `EdgeIndicatorLayout` tính, không đổi trong P3.
- **Host + client:** **chưa chạy.** Không có peer build (`Builds/CampaignPeer/FPS.exe`). `CaptureSquadCuesCoop` cần build peer, và build đó mở một cửa sổ player riêng (foreground). Các thay đổi P3 chủ yếu là trình bày cục bộ trên từng máy; riêng `sharedFloors` chỉ chạy phía server (kiểm tra chỗ đứng khi reconnect hoặc phục hồi) và chưa có test host/client riêng.

`GameScene.unity` hiện chứa cả thay đổi chưa commit có từ trước lẫn thay đổi của lần này.

## 8. Quy tắc đã áp dụng

- `AGENTS.md`: ưu tiên Codebase Memory cho kiến trúc C#; không chạm Editor hay Play Mode; báo cáo tiếng Việt trong `Reports/`; ghi chú phần cần duyệt gameplay flow, mockup và ảnh 1080p/4K.
- `CLAUDE.md` (tư duy phản biện): tách rõ sự thật đã kiểm chứng (dòng code, asset Timeline) với ước tính (số dòng xóa được) và điều chưa biết (trạng thái prefab và scene trong Editor).

## 9. Kết quả lượt 2026-12-12

- **Tank độn thổ:** cả 8 clip của Tank khóa vị trí `Dante Beast` về hằng (0,0,0), nên đè mất offset 1.08 m đặt trong prefab. Đã bỏ đường cong hằng đó khỏi các clip trong `Tanker/Animations`; offset model và collider nằm trong `Tank.prefab`. Play Mode đo bàn chân thấp nhất cao hơn mặt đất 0.05–0.08 m (trước khi sửa: −1.03 m).
- **Cung cảnh báo đè hotbar:** các cue nằm trong `CombatFeedback/EdgeCues` (đáy cách 148 px ở mức tham chiếu 1080). Đo trong Play Mode: đáy EdgeCues / đỉnh hotbar là 148/136 px ở 1080p, 296/272 px ở 4K, 105/89 px ở 1024×768.
- **P1, cutscene trực thăng:** bake vào `FactoryInsertion.playable` theo nhóm "Party of 1..4", mỗi nhân vật một take; đã xóa `HelicopterInsertionRope.cs` và `HelicopterRappellerPose.cs`. Chi tiết ở `Reports/2026-12-12-factory-insertion-timeline.md`. Play Mode solo đã chụp 9 khung và khung bàn giao; người chơi bắt đầu đúng chỗ operator tiếp đất.
- **P3 còn lại:** 47 chuỗi đã vào catalog; downed icon và tag được author trong scene (`Reports/2026-12-12-p3-authoring-con-lai.md`).
- **Chưa làm:** P2 (ThemedGraphic, layout HUD, Reader) đã soạn đề nhưng tạm hoãn để test trước. Bốn take còn khoảng 20–26 MB mỗi file. Chưa thử host+client vì không build peer.
- **Test:** EditMode 1334/1349 đạt. 10 ca hỏng, không ca nào thuộc phạm vi lượt này: AudioContent (thiếu SOURCE.md), 2 test package UnitySkills, và 7 test DDA/AdaptiveDirectorV3 nằm trong phần difficulty đang sửa dở ở nơi khác. Play Mode: `CaptureInsertionReviewSolo` 1/1 đạt, `CaptureAuthoringReviewSolo` 1/1 đạt. Ảnh ở `Reports/2026-12-12-authoring-review/`.

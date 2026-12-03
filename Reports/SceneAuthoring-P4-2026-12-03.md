# Đợt 4/5: Campaign HUD đặt sẵn trong scene và prefab

Task UDK: `scene-authoring-p4-campaign-hud` (refactor, duyệt mã 8DA426).
Commit code: `843b25d9`.

## Skill đã đọc và quy tắc đã áp dụng
- `universal-dev-kit`: spec OpenSpec, duyệt trong chat rồi mới sửa; commit theo tên file, chỉ file của task.
- `unity-skills`: thao tác Editor qua REST (`asset_refresh`, `scene_load`, `scene_get_info`, `editor_execute_menu`, `editor_play`/`editor_stop`, `test_run_by_name`). Script Editor tạm `TmpP4Tools` đã xoá trước khi commit.
- AGENTS.md Save Gate: scene sạch trước khi bake; bake và sửa font đều `SaveScene` + `AssetDatabase.SaveAssets()`; `isDirty=false` sau mỗi bước và khi kết thúc.
- AGENTS.md Scope: chỉ đụng 5 file `CampaignHUD*.cs`, 4 view component mới, GameScene và 4 prefab. Không đụng weapon, audio, AI, save, `HudLayout`/`CombatHudArt`, `Find*`, các `Resources.Load` khác (đợt 5).
- Quyết định của chủ dự án: hàng/gợi ý/keycap/dòng của reader là prefab riêng có view component; `TerminalScreen` đặt sẵn, inactive; ảnh 4K lấy từ test HudReview (không dùng test journal co-op vì crash Unity ở 4K).

## Cách làm
Giống đợt 2-3: chạy đúng code dựng cũ (`Build`, `AddRow`, `AddHint`, `AddKeycap`, `AddNote`, `ReaderText`) qua reflection trong edit mode, lưu kết quả vào GameScene và 4 prefab, rồi xoá code dựng và dùng tham chiếu serialized.

## Đã thay đổi
| Trước (code tự dựng lúc chạy) | Sau (đặt sẵn) | Bằng chứng |
|---|---|---|
| `Awake` gọi `Build()`: tạo `CampaignCanvas` (khoảng 70 object: tracker, marker, nhánh Power/Logistics/Next, pinned key data, feedback, hold ring, phụ đề, panel tài liệu, reader) | Có sẵn dưới `CampaignSystems/CampaignCanvas` trong GameScene; `Awake` chỉ còn đăng ký `SelectedUiTypography.Exclude` (danh sách này không serialize) | [CODE Missions/Runtime/CampaignHUD.cs] [SCENE GameScene] |
| `TryFocusTerminal` tạo `TerminalScreen` (Canvas world space + `GraphicRaycaster`) lần đầu đọc terminal | Có sẵn dưới `CampaignSystems`, inactive; code chỉ bật, đặt camera, kích thước, vị trí như cũ | [CODE CampaignHUD.Reader.cs] [SCENE] |
| Mỗi lần render reader: `new GameObject` + `AddComponent` cho dòng lựa chọn, câu hỏi, tổng, gợi ý phím, keycap, ghi chú | `Instantiate` 4 prefab trong `Assets/FPS/Features/Missions/Content/Prefabs/`: `ReaderOption` (có cả phần giấy `Box`/`PenMark` và phần màn hình `State`), `ReaderHint` (`Action`, `HoldTrack`/`HoldFill`), `ReaderKeycap`, `ReaderLine` (kèm material outline HUD cho ghi chú) | [CODE ReaderOptionView.cs, ReaderHintView.cs, ReaderKeycapView.cs, ReaderLineView.cs] |
| `Resources.Load` sprite tờ giấy | Trường `paperSprite` serialized | [CODE CampaignHUD.Reader.cs] |
| `HudLayout.PeripheralRoot(canvas)` để đọc bề rộng safe area cho pinned key data | Trường `safeArea` serialized (`HudSafeArea`) | [CODE CampaignHUD.PinnedClue.cs] |
| Nút Close gắn listener bằng code | Listener lưu trong scene tới `CampaignHUD.Close` | [SCENE] |

Chi tiết khác với spec (cần chủ dự án biết):
- **Nút "Retry checkpoint"**: spec không liệt kê, nhưng code cũ cũng dựng nút này bằng `Button(...)` khi nhiệm vụ thất bại (`CampaignHUD.cs`, nhánh `CampaignPhase.Failed`). Muốn qua check `no-runtime-ui` thì phải đặt sẵn: nút nằm trong `JournalAndDocument/Controls`, inactive, listener lưu trong scene tới hàm mới `RetryCheckpoint()` (gọi `RequestRetry()` rồi `Close()` như lambda cũ). Code chỉ bật nút cho host.
- **Font tài liệu**: `CampaignDocumentFonts` tạo font Caveat/Courier/IBM Plex lúc chạy (`CreateFontAsset`, `HideFlags.DontSave`), nên không lưu vào scene/prefab được. Lần chạy đầu sau khi bake, `Signature` mất font và `SelectedUiTypography` báo `NullReferenceException`. Đã sửa:
  - Chữ đã lưu dùng font body của theme.
  - Code gán lại lettering cho `Signature` mỗi lần render reader, và cho `PenMark` khi tạo dòng giấy.
  - Lần chạy lại không còn lỗi.
- Phần prefab không dùng thì để inactive (`Box`/`PenMark` trên màn hình, `State` trên giấy, `HoldTrack` khi gợi ý không có thanh giữ). Layout group bỏ qua object inactive nên hiển thị như cũ.

## Object cũ (task 4.1)
Builder của CampaignHUD không ẩn hay thay object nào có sẵn trong scene, nên không có gì để xoá hay để inactive. Marker `FactoryNextMarker` mà `Build` tạo rồi `Destroy` ngay đã được xoá khi bake.

## Kiểm tra đã chạy
- Compile: thành công (`Tundra build success`), không `error CS`.
- `no-runtime-ui`: 5 file không còn `new GameObject`, `AddComponent`, `CombatHudArt.*`, `HudLayout.ConfigureCanvas/PeripheralRoot`, `Resources.Load`, `void Build*`; `Instantiate` chỉ còn cho 4 prefab.
- `CampaignWaypointTests` (EditMode, gắn `CampaignHUD` trống): 10/10 Passed. `CampaignRadioTests` (EditMode): 4/4 Passed.
- 76 tham chiếu serialized của `CampaignHUD` đều đã gán, trừ `nextHud.marker/arrow/label` (nhánh Next vốn không có marker).
- 38 GUID mà GameScene và 4 prefab mới tham chiếu đều trỏ tới file có thật. Không có material hay texture nhúng trong scene.
- Dump hierarchy Play Mode trước/sau (chạy thẳng GameScene; gồm dòng/gợi ý reader ở skin giấy và skin màn hình):
  - Không thiếu object nào.
  - Thêm có chủ đích: `TerminalScreen`, nút Retry, các phần prefab inactive, view component, listener Close.
  - `Signature` dùng font body cho tới khi reader mở. Đây là hệ quả của cách sửa font ở trên.
  - `Interaction`, `SubtitleBand`, `Feedback` khác vị trí:
    - Trước: rộng 820, tâm 0. Sau: rộng 632, tâm −170.
    - Theo công thức `HudLayout.CentralBand` với root rộng 1920: left = 40 + 410 + 24 = 474, right = 1920 − 814 = 1106, nên dải rộng 632 và tâm lệch −170. Số "sau" khớp đúng công thức.
    - [INFERENCE] Số "trước" là layout tính ở khung hình đầu, khi canvas tạo bằng code chưa được CanvasScaler scale, và chưa tính lại.
    - Ảnh chụp bên dưới (các test đặt lại độ phân giải nên layout được tính lại) giống hệt nhau.

## Playtest host + client và ảnh trước/sau
Peer `Builds/CampaignPeer` build lại từ code mới (12-03 14:37) trước khi chụp ảnh "sau". Ảnh "trước" chụp với peer build từ code cũ, cùng bộ test.

| Test (Play Mode) | Trước | Sau |
|---|---|---|
| `HudReviewCapture.CaptureGameplayHud` (host + client) | Passed | Passed (171.9 s) |
| `HudReviewCapture.CaptureChaptersAndAds` (host + client) | Passed | Passed (184.0 s) |
| `HudReviewCapture.CaptureTerminalsAndPaper` | Passed | Passed (233.4 s) |
| `HudReviewCapture.CaptureSignature` | Passed | Passed (181.2 s) |
| `CampaignWaypointPlayModeTests.VerifyFactoryWaypointAfterFix` | Failed | Failed, cùng thông báo "A dot whose footprint touches the tracker stays a visible dot." (lỗi có sẵn từ trước đợt này) |
| `CampaignWaypointPlayModeTests.VerifyFactoryWaypointOnClient` | Passed | Passed (128.3 s) |
| `CampaignRadioHostClientTests.BothPeersHearTheSameCastAndCompleteRadioExchanges` | Passed | Lần 1 Failed, lần 2 Passed (215.9 s); xem ghi chú bên dưới |

Ghi chú về test radio lần 1:
- Test chờ host và client cùng hiện một câu của bản tin D01. Host đã sang câu cuối ("Mason: Roger. Both items…"), còn client vẫn ở câu giữa.
- Code điều khiển phụ đề (`UpdateSubtitles`, `radio.Advance`, `GameplayClock`) không bị đợt này sửa.
- Chạy lại cùng build thì pass. [INFERENCE] Đây là lỗi chập chờn do timing giữa 2 tiến trình, không phải hồi quy.

So pixel ảnh trước và sau (ngưỡng chênh > 24/255) [PLAYTEST screenshot]:
- 1080p:
  - Gameplay: 8/10 ảnh giống hệt. 2 ảnh debrief khác ở ô Time (01:13 so với 01:19), là thời gian chơi của lần chạy.
  - Chapters/ADS: 12/13 giống hệt. Ảnh `client-explore-lab` khác 0.02%, do tư thế nhân vật.
  - Terminals/paper: 14/17 giống hệt. 3 ảnh terminal khác ở toast "Checkpoint restored": toast có trong ảnh trước, chưa hiện trong ảnh sau.
  - Signature: 1/2 giống hệt. Ảnh còn lại khác ở cùng toast đó.
- 4K: gameplay 8/8, chapters/ADS 10/10 và terminals/paper 13/13 ảnh giống hệt. Test signature chỉ chụp 1080p (2 ảnh), cả trước lẫn sau.
- Waypoint host:
  - 1440 và 1920: giống hệt.
  - 4K và `cluster`: chỉ khác câu phụ đề đang hiện lúc chụp. Layout tracker, marker và hotbar trùng.
- Waypoint client và radio: giống hệt.
- Log Editor của cả đợt chạy: không có lỗi `[HUD] No ... preset`, không có exception mới.

## 5 hành vi đã duyệt
1. Tracker và pinned key data ở `TrackerScale` 0.62: giữ nguyên hằng số và cách vẽ [CODE CampaignHUD.FactoryDestinations.cs:13, CampaignHUD.PinnedClue.cs]. Ảnh tracker trước/sau giống hệt [PLAYTEST].
2. Khi ngắm chỉ `RouteNote` ẩn, `Location` vẫn hiện, title vẫn ở 48: code không đổi [CODE CampaignHUD.FactoryDestinations.cs:46, 60]. Ảnh `ads-*` giống hệt [PLAYTEST].
3. Reader tắt `deselectOnBackgroundClick` khi mở: không đổi [CODE CampaignHUD.Reader.cs:75-86].
4. Dòng trạng thái reader (dòng giữ chỗ, chữ tiến trình khi giữ F, chữ đỏ khi bị từ chối): code không đổi. Ảnh terminal giống hệt [PLAYTEST].
5. Không có lỗi thiếu preset chữ HUD: 0 dòng `[HUD] No ... preset` trong log [PLAYTEST log].

## Chưa kiểm chứng / lưu ý
- Nút Retry checkpoint trong panel tài liệu thực tế hiếm khi hiện: khi nhiệm vụ thất bại, `CampaignStatusUI` (màn debrief) đóng panel này trước. Không có ảnh riêng cho nút.
- Test journal co-op không chạy (crash Unity ở 4K, quyết định của chủ dự án ngày 12-03).
- Ảnh review nằm trong `Reports/SceneAuthoring-P4/` (gitignore). Sẽ xoá sau khi chủ dự án xem xong.

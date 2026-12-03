# Đợt 3/5: Màn trạng thái/debrief và màn inventory/journal đặt sẵn trong scene

Task UDK: `scene-authoring-p3-campaign-screens` (refactor, risk normal, duyệt mã 20D1AC).
Commit: `78a089b5`.

## Skill đã đọc và quy tắc đã áp dụng
- `universal-dev-kit`: spec OpenSpec, duyệt trong chat rồi mới sửa; commit theo tên file, chỉ file của task.
- `unity-skills`: thao tác Editor qua REST (`editor_execute_menu`, `scene_load`, `scene_get_info`, `editor_play`/`editor_stop`, `test_run_by_name`). Script Editor tạm `TmpP3Tools` đã xoá trước khi commit.
- AGENTS.md Save Gate: lưu scene và `AssetDatabase.SaveAssets()` trước và sau bake/wire; `isDirty=false` khi kết thúc.
- AGENTS.md Scope: không đụng CampaignHUD (đợt 4), weapon, audio, AI, save.
- Quyết định của chủ dự án: hàng danh sách là prefab riêng; object cũ xử lý như đợt 2.

## Cách làm
Giống đợt 2: chạy đúng code dựng cũ (`Build`, `AddRow`, `AddGroup`) qua reflection trong edit mode, lưu kết quả vào GameScene và 2 prefab, rồi xoá code dựng và gán trường serialized bằng đường dẫn.

## Đã thay đổi
| Trước (code tự dựng lúc chạy) | Sau (đặt sẵn) | Bằng chứng |
|---|---|---|
| `CampaignStatusUI.Awake` gọi `Build()`: tạo `CampaignStatusCanvas`, 2 dòng `Phase`/`LifeState` và panel debrief (khoảng 27 object) | Có sẵn dưới `CampaignSystems/CampaignStatusCanvas` trong GameScene; 15 trường serialized; nút `RetryCheckpoint` gọi `OnDebriefAction` qua listener lưu trong scene | [CODE UI/Runtime/CampaignStatusUI.cs] [SCENE GameScene] |
| `TeamInventoryUI.Awake` gọi `Build()`: tạo `TeamInventoryCanvas` và khoảng 55 object (title, Close, tab Q/E, Pin, list, detail, tờ giấy, hint, Resume); `Resources.Load` sprite tờ giấy; `CombatHudArt.Shadow` cho hint | Có sẵn dưới `CampaignSystems/TeamInventoryCanvas`; 37 trường serialized; Close/Pin/Resume dùng listener lưu trong scene; tab vẫn gắn listener bằng code vì mỗi tab mang giá trị riêng | [CODE UI/Runtime/TeamInventoryUI.cs] [SCENE GameScene] |
| Mỗi lần refresh, `AddRow`/`AddGroup` tạo hàng bằng `new GameObject` + 6-8 `AddComponent`; `transform.Find("Content"/"Status"/"Name"/"Icon"/"SelectionFrame")` | `TeamInventoryRow.prefab` và `TeamInventoryGroup.prefab` (bake từ chính `AddRow`/`AddGroup` cũ) với `TeamInventoryRowView`/`TeamInventoryGroupView`; code gọi `Instantiate(prefab)` rồi gán chữ, icon, màu, chiều cao | [CODE UI/Runtime/TeamInventoryRowView.cs, TeamInventoryGroupView.cs] |

Chi tiết nhỏ khác với spec:
- Spec ghi 2 view component "trong một file". Unity yêu cầu mỗi MonoBehaviour nằm trong file cùng tên để gắn được vào prefab, nên tách thành 2 file.
- Nhóm không có số đếm: code cũ không tạo `GroupCount`, giờ prefab có sẵn `GroupCount` và code tắt nó đi. Hiển thị giống nhau.

## Object cũ (task 4.1)
Hai builder này không ẩn hay thay object cũ nào trong scene, nên không có gì để xoá hay để inactive.

## Kiểm tra đã chạy
- 5 check tự động của spec, tất cả exit 0:
  - `compile`: OK.
  - `no-runtime-ui`: OK. 2 file không còn `new GameObject`, `AddComponent`, `CombatHudArt.*`, `HudLayout.ConfigureCanvas/PeripheralRoot`, `Resources.Load` hay `void Build(`; `Instantiate` chỉ còn cho 2 prefab hàng.
  - `row-prefabs`: OK. 2 prefab tồn tại; không còn `Find` trên hàng (chỉ còn `ActiveLine` của tab).
  - `journal-editmode`: `FPS.Tests.JournalIntegrationTests` 9/9 Passed. Test này gắn `TeamInventoryUI` trống (không gán tham chiếu) và gọi `PinFile`/`UnpinFile`; vẫn chạy đúng.
  - `clean-scene`: OK.
- So sánh hierarchy "trước/sau" (dump Play Mode khi chạy thẳng GameScene; 164 object của 2 canvas): không thiếu, không thừa object nào. Chỉ khác:
  - 4 nút Close, Resume, Pin, Retry có listener lưu trong scene (trước là listener gắn bằng code).
  - RectTransform gốc của `CampaignStatusCanvas` (canvas đang tắt khi chưa có campaign) lưu theo giá trị lúc bake. Giống `SquadHUDCanvas` ở đợt 2; Unity tự tính lại khi canvas bật.
- Hàng danh sách: prefab chính là kết quả của `AddRow`/`AddGroup` cũ, nên cấu trúc trùng theo cách tạo. Hàng thật (mission, evidence, tag New, khung chọn) được kiểm bằng ảnh bên dưới.
- Diff của GameScene còn có khoảng 18 dòng ở các chữ TMP có sẵn: Unity ghi lại `m_fontColor32` cho khớp `m_fontColor` (màu thật không đổi) và `m_TextStyleHashCode`. Đây là thay đổi do serialize khi lưu scene, không đổi hiển thị.

## Playtest host + client và ảnh trước/sau
Peer `Builds/CampaignPeer` build lại từ code mới (12-03 11:55) trước khi chụp ảnh "sau". Ảnh "trước" chụp lúc 11:33-11:41 với peer build từ code cũ, cùng bộ test.

| Test (Play Mode) | Kết quả | Nội dung |
|---|---|---|
| `HudReviewCapture.CaptureGameplayHud` | Passed (96.8 s) | Host: explore, missions, debrief thất bại, sepsis, reader, device. Client (peer): explore, debrief thất bại. Ở 1024x768, 1920x1080, 3840x2160 |
| `HudReviewCapture.CaptureChaptersAndAds` | Passed (121.9 s) | Host: 3 chương (factory/lab/northbridge), ngắm (ADS), missions, reader file. Client: explore lab/northbridge, cổng ready factory |
| `JournalGuidanceAcceptanceTests.CoOpJournalKeepsRunningOnHostAndClient` | Unity crash ở bước chụp 4K (xem dưới) | Đã chạy qua: host và peer vào Factory Exploring; mở file trên host, game không pause, đồng hồ host chạy; client mở journal, đồng hồ client chạy; client ghim KEY DATA, ghim không lẫn giữa 2 người; host ghim; ảnh 1080p cùng các kiểm tra chữ trong ảnh. Chưa chạy: ảnh 4K, client đóng journal/bỏ ghim, peer rời phiên |

So pixel ảnh trước và sau (ngưỡng chênh > 24/255) [PLAYTEST screenshot]:
- 1080p, 26 ảnh: 21 ảnh giống hệt (0.00%). Chỗ khác của các ảnh còn lại:
  - `debrief-failed-host` và `client-debrief-failed`: 0.05%, chỉ ô Time (01:02 so với 00:57), là thời gian chơi của lần chạy.
  - `ready-prompt-factory`: 0.58%, phụ đề "Command:" chọn câu khác (phụ đề thuộc CampaignHUD, không nằm trong đợt này).
  - 2 ảnh client: dưới 0.01%, vài pixel.
- 4K, 18 ảnh của gameplay/ads: 13 ảnh giống hệt. Chỗ khác: debrief (ô Time, 0.05%), `ads-factory` và `ready-prompt-factory` (phụ đề "Command:"), `sepsis` (thông báo "Interaction interrupted" có ở ảnh trước, đã tắt ở ảnh sau), `busy` (vài pixel). Không có chỗ khác nào nằm trong layout của 2 màn đợt này.
- Journal co-op 1080p (danh sách file có tag New, nút Pin, tờ giấy, chữ trạng thái): 3 ảnh giống hệt (0.00%).
- Log Editor của các lần chạy: không có exception, không có lỗi `[HUD] No ... preset`.

### Unity crash ở bước chụp journal 4K
Unity crash 3 lần, đúng ở lần render Game view 3840x2160 đầu tiên của test journal (`JournalGuidanceAcceptanceTests.cs:389`): access violation `0xc0000005` trong `d3d11.dll` offset `0x158c32`, stack `SetRenderTargetD3D11` → `D3DKMTOpenResource` trên luồng đồ hoạ.
- Lần 3 chạy với code trước commit `78a089b5` (tạm trả 3 file và bỏ 8 file mới, build lại peer từ code cũ), vẫn crash y hệt. Vậy crash không do đợt này.
- Lần chạy ảnh "trước" lúc 11:41 đi qua đúng bước này mà không crash, log giống hệt tới dòng crash.
- [INFERENCE] Máy có 2 GPU (màn hình chạy Intel UHD, Unity vẽ trên RTX 3050 4 GB); `D3DKMTOpenResource` là hàm mở vùng nhớ dùng chung giữa 2 card. Có thể driver đang ở trạng thái lỗi; chưa có bằng chứng trực tiếp. Không có cập nhật Windows/driver hôm nay, System log không có lỗi display.
- Chủ dự án quyết định bỏ ảnh journal 4K "sau". Ảnh 4K của debrief và các màn khác vẫn có từ 2 test HudReview.
- Unity đã tạo `Assets/_Recovery/0 (2..4).unity` (scene trống của test) khi khôi phục sau crash; không thuộc đợt này, không commit.

## Chưa kiểm chứng / lưu ý
- Hai dump hierarchy chạy GameScene trực tiếp, không có campaign, nên danh sách hàng trống. Hàng thật chỉ được kiểm bằng ảnh.
- Tab Key items (inventory, phím I) chỉ có dòng "No key items yet" trong các lần chụp, vì đội chưa nhặt vật phẩm nào. Hàng có icon vật phẩm chưa được chụp riêng.
- Test journal co-op cần Game view hiển thị và Unity ở foreground (đã làm như đợt 2, có sự cho phép của chủ dự án).
- Chưa có ảnh journal 4K "sau", và phần cuối của test journal co-op (client đóng journal, bỏ ghim, peer rời phiên) chưa chạy lại sau đợt này, do Unity crash (mục trên).
- `TacticalUiWorkshop` (tool Editor cũ) vẫn có thể dựng lại HUD theo tên; không đụng tới các canvas của đợt này.
- Ảnh review trong `Reports/SceneAuthoring-P3/` (135 file) đã xoá sau khi chủ dự án xem xong và xác nhận 5 check thủ công.

# Hoàn tất Factory insertion bằng Timeline — 12/12/2026

Đã hoàn tất wiring trên GameScene và thay test procedural bằng kiểm tra nội dung Timeline. Runtime `HelicopterInsertionRappel.cs` đã được viết lại từ trước; không cần sửa thêm trong lượt này.

## File và nội dung thay đổi

- [GameScene.unity](../Assets/FPS/Scenes/GameScene.unity): điền đủ `parties[4]`, slot mounts, ControlTracks, rope slot indices, template directors, camera/brain, Cabin Door và ba SoundEvents. Xoá bốn missing-script components, lưu VisualRoot inactive.
- [FactoryInsertion.playable](../Assets/FPS/Features/World/Content/Campaign/FactoryInsertion.playable): ActivationTrack của các party và Aircraft Visible kết thúc inactive; cập nhật follow-up P3: Sill Anchor hiện từ 7 đến 28 giây; rope hanging/floor lead vẫn kết thúc ở 19,8 giây.
- [Cabin_InteriorDark_Mi24_Helicopter.anim](../Assets/FPS/Features/World/Content/Campaign/FactoryInsertion/Cabin_InteriorDark_Mi24_Helicopter.anim): material tối từ 0 giây và khôi phục material gốc ở 21,067 giây. Khôi phục track cabin bị thiếu trong asset trên đĩa và material gốc trong scene.
- `Assets/FPS/Features/Missions/Runtime/{CampaignHUD,CampaignDialogue,CampaignContentCatalog}.cs` và catalog asset: bỏ toàn bộ cờ/timestamp radio-to-camera. Giữ các thay đổi có sẵn ngoài phạm vi này.
- [HelicopterInsertionTests.cs](../Assets/Tests/CampaignRadio/Editor/HelicopterInsertionTests.cs): 24 ca cho party 1–4, preview scene, arrival sai số <3 cm, reveal/rifle, rope windows, binding isolation, disconnect, vị trí/rotation deterministic, material và camera handoff. TearDown gọi StopPresentation.
- `Assets/Tests/CampaignRadio/Editor/{CampaignRadioTests.cs,FPS.CampaignRadio.Tests.Editor.asmdef}`: giữ kiểm tra alert/resume, bỏ focus assertions; thêm reference Unity.Timeline.

## Kết quả kiểm chứng

| Suite EditMode | Pass / tổng |
|---|---|
| HelicopterInsertionTests | 24/24 |
| CampaignRadioTests | 5/5 |
| QaAudioTests | 6/6 |
| MatchLoadingTests | 9/9 |

Tổng **44/44 pass**, không fail hoặc skip. XML kết quả được lưu trong [FactoryInsertionTimeline/](FactoryInsertionTimeline/).

- [SceneState.json](FactoryInsertionTimeline/SceneState.json): GameScene được mở lại sau test, `isDirty=false`.
- [Compilation.json](FactoryInsertionTimeline/Compilation.json), [Errors.json](FactoryInsertionTimeline/Errors.json): isCompiling=false, isUpdating=false, 0 errors sau khi xoá script tạm. Logs/Editor.log có lỗi CS lịch sử từ các vòng compile trước; compile cuối sạch.
- `python "D:/Code/dev-kit/devkit.py" check --full`: PASS cả no-temp-editor-scripts, no-reports-in-assets, unity-compile-clean.
- Quét 9.951 text assets trong Assets: không còn tên class/API đã xoá hoặc focusInsertionSquad. Các trường arrivals của chapter và ropes của InsertionPartyCut vẫn là API hợp lệ.
- [SaveGate.txt](FactoryInsertionTimeline/SaveGate.txt): save authored scene và AssetDatabase.SaveAssets; bỏ qua preview/Untitled. Không còn Assets/Editor/Batch*, đã xoá thư mục Assets/Editor rỗng và meta.

## Khác biệt hành vi và giới hạn

Đã kiểm chứng cabin trở về material gốc ở 22 giây; trước sửa, scene lưu sẵn material tối và thiếu track khôi phục. Follow-up P3 đã khôi phục Sill Anchor tới 28 giây như bản procedural; chỉ rope hanging/floor lead tắt ở 19,8 giây. Camera không phụ thuộc radio; push-in dùng Shot Origins đã bake tại touchdown đầu 10,65 giây. Không có so sánh playtest hình ảnh để kết luận tương đương tuyệt đối với bản procedural.

Ở vòng trước, đã chạy ForceReserializeAssets cho cả bốn body clips, rồi thử lưu clip dirty và reserialize lại. Dung lượng khi đó chưa xuống mức ~6 MB dự kiến; không thêm nén hay giảm keyframes để tránh thay đổi take:

- `Brimstone_InsertionTake.anim`: 18,726,991 bytes.
- `Clove_InsertionTake.anim`: 24,732,049 bytes.
- `Gekko_InsertionTake.anim`: 22,559,817 bytes.
- `Sage_InsertionTake.anim`: 21,763,127 bytes.

Follow-up P3 đã đọc và ghi lại mọi editor curve bằng cùng curve; dữ liệu curve giữ nguyên nhưng dung lượng vẫn không giảm. Số byte mới và bằng chứng nằm trong [báo cáo P3 còn lại](2026-12-12-p3-authoring-con-lai.md#dung-lượng-clip-chưa-tái-hiện-mức-57-mb).

Tuân thủ AGENTS.md mới nhất, Universal Dev Kit, Unity-Skills, systematic-debugging và verification-before-completion. Chỉ điều khiển Editor qua REST; không Play Mode, foreground hay commit. Do yêu cầu không vào Play Mode, chưa chạy host/client live hoặc playtest tương tác. Codebase Memory đã được gọi trước khi đọc source nhưng truy vấn graph bị chặn bởi khả năng approval của công cụ; đã đối chiếu file, Git diff và Editor state trực tiếp.

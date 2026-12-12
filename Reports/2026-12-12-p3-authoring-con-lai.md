# P3 authoring còn lại — 12/12/2026

## Phạm vi và dữ liệu hiển thị

- `CampaignContentCatalog.cs` và `CampaignContentCatalog.asset`: 47 entry `ruleTexts`, khóa enum ổn định `CampaignRuleTextId`, gồm lý do chờ/countdown và số người, nhóm đối chiếu shipping, trạng thái Tank, lý do khóa, format hint và khóa original archive. Giữ nguyên tiếng Anh; các đoạn này không có bản tiếng Việt trước chuyển đổi. Logic điều kiện, prerequisite IDs và authority không đổi.
- `CampaignTypes.cs`: chọn khóa theo trạng thái và điền số runtime vào format đã authoring. Không có nội dung fallback hard-code trùng catalog.
- Caller cập nhật: `CampaignHUD.cs`, `CampaignHUD.FactoryDestinations.cs`, `CampaignHUD.Navigation.cs`, `CampaignHUD.Reader.cs`, `CampaignDoor.cs`, `CampaignInteractable.cs`, `CampaignStatusUI.cs`, `TeamInventoryUI.cs`.
- Test caller cập nhật: `CampaignContentQaTests.cs`, `MortuaryTransferTests.cs`, `TechBatch3Tests.TankSkip.cs`. Bổ sung kiểm tra đủ khóa duy nhất, countdown/count/solo giữ nguyên nội dung, và thay chữ trong catalog không làm đổi prerequisite.

## Teammate markers trong GameScene

`SquadHUD.cs` serialize `Image downedIcon` và `TMP_Text tag` trên mỗi row. `SquadHUD.Teammates.cs` bỏ cả `CreateDownedIcon` và `CreateTag`; giữ binding roster, màu tag phụ thuộc life state, visibility và projection/né HUD theo camera runtime.

- 3 child `TeammateDownedIcon`: sprite Health hiện có (GUID `34e4085e1389c6743a3629708d85986d`), 40×40, màu `#F97316`, preserveAspect=true, raycastTarget=false, Image disabled ban đầu.
- 3 child `TeammateTag`: sao chép font/cỡ chữ của name trong row, kích thước 320×40, alignment Bottom, không nhận raycast, disabled ban đầu.
- Marker là child của `SquadMember_1–3`. Các ancestor từ row tới canvas không có mask; layout group nằm trên SquadPanel và chỉ bố trí row trực tiếp. Icon/tag là cháu nên không tham gia layout group này. Projection vẫn gán vị trí screen runtime; footprint đọc width đã authoring thay cho hằng 40.
- Tìm GUID `SquadHUD` trong scene/prefab dưới Assets/FPS chỉ có GameScene. Không sửa prefab nhân vật hoặc dữ liệu Director/difficulty đang do agent khác chỉnh.

## Factory insertion follow-up

- Cả 7 ActivationClip `Rope 1/2 Sill Anchor` trong `FactoryInsertion.playable` bắt đầu 7, kết thúc 28 giây. Diff asset chỉ đổi duration của 7 clip này từ 12,8 lên 21 giây; rope/floor lead giữ nguyên 19,8 giây.
- `HelicopterInsertionTests.PartyRopesFollowTheirAuthoredWindows`: kiểm tra start/end của clip, trước 7 giây, trong cửa sổ dây, sau 19,8 và sát 28 giây. Bổ sung phân biệt anchor và phần dây khi đánh giá activation.
- Báo cáo `2026-12-12-factory-insertion-timeline.md` đã sửa hai chỗ mô tả anchor.

### Dung lượng clip: chưa tái hiện mức 5–7 MB

Đã chạy `GetCurveBindings` → `GetEditorCurve` → `SetEditorCurve` với cùng curve, `SetDirty`, `SaveAssets` cho từng clip. Snapshot toàn bộ curve trước khi ghi; sau khi lưu so sánh toàn bộ key (kể cả tangent/weight) và wrap modes bằng API. Không giảm key, không nén/đổi độ chính xác take.

| Clip | Trước (byte) | Sau (byte) | Curve không đổi |
|---|---:|---:|---:|
| Brimstone | 18.726.991 | 19.887.673 | 9.481 |
| Clove | 24.732.049 | 26.197.522 | 11.651 |
| Gekko | 22.559.817 | 24.060.335 | 9.001 |
| Sage | 21.763.127 | 23.173.092 | 9.001 |

Thử riêng `SetEditorCurves` trên Brimstone để kiểm tra giả thuyết số lần post-processing/cache làm khác kết quả. Tài liệu Unity xác nhận đây là bản batch tương đương gọi `SetEditorCurve` cho từng curve, chỉ post-process một lần. Kết quả **19.887.673 → 19.887.673 byte**, 9.481 curve không đổi. Không tiếp tục thay đổi precision, xóa editor curve hay giảm key để ép dung lượng. **Mục tiêu 5–7 MB chưa đạt; nguyên nhân khác với lần trước chưa xác định.** Đây là giới hạn kết quả thực tế, không phải lỗi compile/test hay bằng chứng lỗi Unity.

Lệnh REST Author chạm timeout 900 giây trong khi pass vẫn chạy; không gửi lại lệnh. Theo dõi log và CPU nền tới khi cả bốn clip lưu, đối chiếu xong và log PASS. Sau đó refresh và poll compile tới khi `isCompiling=false`, `isUpdating=false`.

## Rà soát dựng presentation trong Runtime

Quét mọi C# dưới `Assets/FPS/Features/**/Runtime` bằng mẫu `new GameObject`, `AddComponent` (generic và Type), `CreatePrimitive`, có hỗ trợ whitespace. Hai điểm còn lại:

| Điểm | Kết luận |
|---|---|
| `UI/Runtime/SquadHUD.Teammates.cs:114` — `skin.gameObject.AddComponent<Outline>()` | Có thể chuyển sang authoring ở lượt riêng; không thuộc nhóm ít rủi ro. Outline sửa UV/submesh nên runtime hiện clone mesh theo actor, bỏ first-person arms và bỏ mesh không readable; cần thiết kế ownership/clone và migrate prefab nhân vật. Tank prefab đang có thay đổi ngoài phạm vi. Giữ nguyên lượt này. |
| `UI/Runtime/UiStateStack.cs:121` — fallback `AddComponent<CanvasGroup>()` | Giữ: adapter quản lý input/focus cho root truyền vào stack lúc chạy; không tạo nội dung, geometry hay layout. Bỏ fallback đòi kiểm tra mọi root từ nhiều scene/prefab/caller và các test tạo root động. |

Không còn `new GameObject` hoặc `CreatePrimitive` trong scope quét. Icon/tag cố định ở trên đã chuyển; không thay pooling, network spawn hoặc AI.

## Kiểm chứng và giới hạn

EditMode **136/136 pass**, 0 fail, 0 skip. Chạy toàn bộ class trong ba thư mục test đã sửa (CampaignRadio, QaFinal, TechBatch3), cộng CampaignWaypointTests; không chạy Director hay đổi test ngoài phạm vi.

| Suite | Pass/tổng |
|---|---:|
| CampaignContentQaTests | 20/20 |
| CampaignEncounterReachTests | 3/3 |
| CampaignPreparationHoldTests | 6/6 |
| CampaignRadioTests | 5/5 |
| CampaignSessionRecoveryTests | 17/17 |
| CampaignStep2ContentTests | 5/5 |
| HelicopterInsertionTests | 24/24 |
| SessionFlowRulesTests | 14/14 |
| TechBatch3Tests | 18/18 |
| ArchiveAndRadioTests | 2/2 |
| MortuaryTransferTests | 12/12 |
| CampaignWaypointTests | 10/10 |

Mỗi suite có Save Gate trước/sau: lưu GameScene, `AssetDatabase.SaveAssets()`, đọc lại đủ 47 entry và 6 marker, xác nhận scene sạch. JSON kết quả từ `test_get_result`, log authoring, probe curve và diff scene/Timeline so với lúc bắt đầu được lưu dưới `Reports/RemainingP3-2026-12-12/`. Diff GameScene cuối chỉ có thêm 24 YAML object records của 6 child và đổi 4 component records (SquadHUD + 3 row transforms); không đổi hai camera preview. Diff Timeline chỉ có 7 duration.

Kiểm tra cuối sau khi xóa script tạm: `isCompiling=false`, `isUpdating=false`, `debug_get_errors` có 0 log lỗi, GameScene `isDirty=false`. Đã grep `error CS` trong Logs/Editor.log: chỉ còn lỗi lịch sử của pass trước (cuối ở dòng 28881), không phát sinh lỗi C# trong lượt này. `python "D:/Code/dev-kit/devkit.py" check --full` PASS cả 3 check: no-temp-editor-scripts, no-reports-in-assets, unity-compile-clean. Không còn `Assets/Editor/Batch*`; thư mục Editor tạm rỗng và meta đã xóa.

Không vào Play Mode theo yêu cầu trực tiếp, nên chưa có host/client live, playtest bước downed hay ảnh Game view 1080p/4K. Kiểm tra kích thước/sprite/màu/structure bằng serialized data không thay thế được bằng chứng hình ảnh đó.

Áp dụng AGENTS.md: giữ thay đổi sẵn và phạm vi agent khác; chỉ điều khiển Editor qua Unity-Skills REST, MenuItem tạm, Save Gate; báo cáo ngoài Assets; không focus, commit hoặc Play Mode. Yêu cầu trực tiếp đã duyệt phạm vi giữ nguyên presentation, không thêm thiết kế UI/gameplay. Đã áp dụng Universal Dev Kit, Unity-Skills, systematic-debugging và verification-before-completion. Đã gọi Codebase Memory trước khi đọc kiến trúc/caller; truy vấn graph bị công cụ chặn vì interactive approval không khả dụng trong exec, nên đối chiếu source và Editor state trực tiếp. `rg` không có trong môi trường; dùng Select-String/Python thay thế.

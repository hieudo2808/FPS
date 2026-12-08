# Gộp nhánh màn hình loading và cảnh trực thăng Factory vào main

Ngày 08/12/2026. Task UDK `factory-loading-helicopter-merge`, duyệt mã `16E406`.

## Nguồn và kết quả gộp

- Nhánh `origin/codex/factory-loading-helicopter` gồm 4 commit của Dathazayuki ngày 08/12: `4e8a5d19` màn hình loading, `613cebe2` chuyển động tuột dây, `8742c5c9` che cabin, `4ebac43f` camera tiến về đội. Nhánh tách từ `b867e5b4` (29/11). Lúc gộp, main đi trước nhánh 149 commit.
- Gộp bằng merge commit `f8b8f7bb` để giữ nguyên 4 commit và tác giả. Theo kết quả chạy `git merge-tree`, có 5 file xung đột với 18 đoạn.
- Commit `7dd74c74` nối màn loading của nhánh vào luồng loading của main và cập nhật test.

## Quyết định đã chốt với người dùng

1. **Tuột dây lấy nguyên bản của nhánh** [CODE Assets/FPS/Features/Missions/Runtime/HelicopterInsertionRappel.cs]
   - Giữ dây chéo về điểm đáp, dây võng và đung đưa, tốc độ tuột có easing, thân nghiêng, tay bám dây, đáp đất có nhún, tấm che cabin.
   - Giữ các mốc cố định: thu dây 17,8–19,8 s, đóng cửa 20 s, bay đi 21,2 s.
   - Giữ lại các phần của main: âm thanh cánh quạt và cửa (`InsertionAudio`), báo lỗi khi cửa thiếu Animator, ẩn renderer và camera gameplay mỗi khung, và `NotifyInsertionPresented` để tắt loading.
   - Khi chạy thật (live), camera cảnh trực thăng vẫn bật đến lúc server đổi pha.
   - `DurationForParty` trả về đúng `insertionSeconds`. Lý do: cảnh dùng một mốc cố định 28 s, nên pha Insertion của server kết thúc đúng lúc camera trả lại cho gameplay.
   - Hệ quả [SUY LUẬN]: đội 1–2 người chờ lâu hơn bản main vài giây. Phần dây thẳng đứng của task `helicopter-rappel-sequence` cũng bị thay.
2. **Màn loading** [CODE Assets/FPS/Features/Networking/Runtime/NetworkGameManager.SceneLoading.cs]
   - `LoadingScreen` của nhánh lo các lần tải: vào phòng chờ, vào trận, vào giữa trận, về menu. Khi vào trận, màn này theo `MatchLoadingStage` của main.
   - Dòng trạng thái đổi giữa "Loading..." và "Waiting for squad...".
   - Màn tắt khi cảnh trực thăng (hoặc camera gameplay) hiện trên máy này và trận đã ở trạng thái Playing. Nếu Deploy bị huỷ, màn cũng tắt.
   - Lúc mở trận, main đã chờ một khung để kịp vẽ lớp phủ, nên khung chờ thừa của nhánh đã bị bỏ.
   - Khi đang kết nối lại, màn này không hiện, để không che đồng hồ đếm ngược.
   - `MatchLoadingScreen` chỉ còn giữ đồng hồ đếm ngược khi mất kết nối [CODE Assets/FPS/Features/UI/Runtime/MatchLoadingScreen.cs].
   - Khi chữ dài hơn, nhóm trạng thái tự giãn sang trái, nên vòng xoay vẫn nằm sát chữ ở góc dưới phải [CODE Assets/FPS/Features/UI/Runtime/LoadingScreen.cs].
3. **Camera tiến về đội**
   - Main đã viết lại đoạn thoại mở đầu thành hai câu, nên câu "Command: Bring it with the case." mà nhánh dùng làm mốc không còn nữa. Cờ `focusInsertionSquad` được chuyển sang câu đáp của Vanguard ("Shutters sealed behind us…") [CODE Assets/FPS/Features/World/Content/Campaign/Data/CampaignContentCatalog.asset].
   - Test radio cho thấy câu này hiện ở khoảng giây 3,9, tức trước khi ai rời cabin (8,2 s). Theo phương án dự phòng đã duyệt, camera chờ đến lúc người đầu tiên chạm đất (khoảng 10,65 s) mới tiến vào. Camera lùi lại trong lúc thu dây như bản của nhánh.

## Bản sửa 2 sau khi xem video (duyệt mã `EF2E41`)

Người dùng xem video đầu và nêu bốn lỗi: cabin không tối khi bay, dây nghiêng, tay khi trượt dây, và tay giơ lên sau khi chạm đất. Cả bốn được sửa trong cùng task.

1. **Cabin tối khi bay.** Từ khung đầu đến khi cửa đóng xong, hai ô vật liệu `Interior` và `Cabin` của `HelicopterBody` được làm tối bằng `MaterialPropertyBlock` theo màu của `InsertionCabinScreen`. Khi dừng cảnh, block bị xoá. Vật liệu dùng chung và file scene không đổi [CODE `HelicopterInsertionRappel.SetInteriorDark`].
   - Render từng ô riêng ở 2 s cho thấy `Interior` là buồng lái và khoang mũi, còn `Cabin` là khoang khách nhìn qua cửa sổ hông. Cả hai đều là phần bên trong, nên giữ cả hai [PLAYTEST render Edit Mode, `v2-cabin-slots-2s.png`].
   - Khoang mũi của model có các ô hở. Khi tối, chúng hiện thành mảng đen ở mũi (`v2-cabin-before-after-2s.png`).
2. **Dây thẳng đứng.** Đầu dưới của dây nằm ngay dưới điểm neo, chỉ còn võng và lắc nhẹ. Đã bỏ phần dây vung sang mốc của cặp sau. Người lính chạm đất dưới dây, rồi đi tới mốc của mình trong 1,35 s bằng `StepToArrival` có sẵn của main. Người cuối chạm đất lúc 15,95 s và tới mốc trước khi thu dây lúc 17,8 s [CODE `HelicopterInsertionRappel.Evaluate`].
3. **Tay bám dây khi trượt.** `HelicopterRappellerPose.GripRope` đặt tay trái và tay phải lên hai điểm của đường cong dây, cao hơn xương chậu 0,72 m và 0,42 m. Thân người được dời để dây chạy trước ngực 0,2 m, khuỷu tay chĩa ra và xuống. Tư thế treo cũ có tay trái cao hơn đầu và đã bị thay [CODE `HelicopterRappellerPose`].
4. **Tay sau khi chạm đất.** Không thêm IK cho súng.
   - So sánh file: phía trên thắt lưng, clip `*_InsertionArmedIdle` khớp với tư thế gameplay góc nhìn thứ ba (Idle cộng layer `Vandal Hold` qua mask thân trên). Điểm gắn súng và tư thế tĩnh của súng cũng giống. Gameplay không có IK tay [CODE controller `BrimstoneVandal_GenericPathBound`].
   - Render đặt cạnh nhau `BrimstonePlayer` trong gameplay (Grounded, Speed 0, cầm Vandal) và người rappel đã chạm đất. Vị trí xương trùng nhau, ví dụ tay trái (0,04; 1,63; 0,71), tay phải (0,19; 1,60; 0,39) [PLAYTEST render Edit Mode, `gameplay-vs-rappel-armed.png`].
   - **Nguyên nhân hình "tay không cầm súng" ở +1,85 s trong video đầu là lỗi của cách render, không phải của game.** Khi gọi `camera.Render()` nhiều lần trong một tick của Editor, Unity không skin lại `SkinnedMeshRenderer`. Xương và súng đã đúng vị trí, nhưng lưới thân người vẫn giữ tư thế cũ. Tắt rồi bật lại `SkinnedMeshRenderer` trước mỗi khung thì hình khớp gameplay. Video mới dùng cách này.
   - [SUY LUẬN] Trong Play Mode, Unity skin lại mỗi khung sau `LateUpdate`, nên game thật không bị lỗi này. Điều này chưa được kiểm chứng bằng Play Mode.
   - Clip trang bị súng của gameplay hạ súng xuống trước rồi mới giơ lên ngắm, trong khoảng một giây sau khi chạm đất. Đây là chuyển động của clip gốc và được giữ nguyên.

Test mới trong `HelicopterInsertionTests`:
- dây thẳng đứng (lệch dưới 1°);
- mỗi tay cách dây dưới 8 cm khi đang trượt;
- người lính chạm đất dưới dây, rồi đi về mốc;
- với cả bốn nhân vật, từ 0,3 s sau khi chạm đất súng đã ra và hai tay thấp hơn đầu;
- cabin tối ở 2 s và trở lại bình thường sau khi cửa đóng.

## Kiểm chứng đã chạy

- Unity 6000.5.6f1 biên dịch được qua Unity Skills REST, 0 lỗi `error CS`, ở cả hai lần: sau merge và sau phần nối loading.
- Bộ EditMode của task (lệnh `compile-and-edit-mode`, job `e86ab64b`) đạt **26/26 test** trong `HelicopterInsertionTests`, `LoadingScreenTests`, `MatchLoadingTests`, `CampaignRadioTests`.
  - Toàn bộ `FPS.Tests` đạt 697/698.
  - Test lỗi duy nhất nằm ngoài task: `AudioContentTests.EveryEventHasClipsAndEveryClipFolderHasASourceNote`. Nguyên nhân là một session khác đang xoá `SOURCE.md` trong `Audio/Content/Player` và `Audio/Content/Weapons` mà chưa commit. Task này không đụng tới phần đó.
- Câu thoại tiếng Việt 42 ký tự mà báo cáo của nhánh nêu không còn trên main. Test giới hạn độ dài thoại đạt.
- Scene đang mở (GameScene) không bị đánh dấu dirty sau khi chạy Save Gate.
- Bản sửa 2: biên dịch 0 lỗi; `HelicopterInsertionTests` đạt 15/15 khi chạy riêng. `devkit verify` (lệnh `compile-and-edit-mode`, job `6cb19238`) đạt **32/32 test** trong bốn bộ của task. Toàn bộ `FPS.Tests` đạt 703/704, test lỗi duy nhất vẫn là `AudioContentTests` nêu ở trên.

## Video và ảnh xem lại

Thư mục [QA-Pass-2026-12-08/loading-helicopter-merge](QA-Pass-2026-12-08/loading-helicopter-merge/) [PLAYTEST render Edit Mode]. `.gitignore` bỏ qua các thư mục con của `Reports/` (`/Reports/*/`), nên ảnh và video chỉ nằm trên máy này:

- `loading-to-insertion.mp4` dài 31 s, 1280×720, 20 hình/giây. Video gồm:
  - màn loading: 1,5 s "Loading...", rồi 1,5 s "Waiting for squad...";
  - toàn bộ cảnh trực thăng 0–28 s của đội 4 người, quay bằng camera cảnh trong GameScene. Mốc camera tiến về đội đặt ở 3,9 s.
- Ảnh tĩnh ở 1080p và 4K:
  - `loading` và `waiting-for-squad`;
  - `insertion-cabin-door` (6,8 s);
  - `insertion-descent-push-in` (12,5 s);
  - `insertion-rope-retract` (18,8 s).
- Cách dựng:
  - Một script Editor tạm gọi `Evaluate()` theo thời gian trên rig thật của GameScene, rồi render camera ra ảnh. Không vào Play Mode, không mở cửa sổ game.
  - Sau khi render, GameScene được nạp lại từ đĩa để bỏ mọi thay đổi tạm. Script tạm đã xoá. File scene trên đĩa không bị ghi.
  - Blender 5.2 ghép các khung hình thành MP4.
- Giới hạn của video:
  - không có âm thanh, phụ đề radio, HUD hay mạng;
  - spinner được xoay tay theo khung hình;
  - mẹo trên màn loading là một mẹo ngẫu nhiên.
- Người dùng đã bỏ yêu cầu chạy Play Mode và chơi thử host và client. Họ chỉ cần xem từ màn loading đến hết cảnh.

Bản sửa 2 (cùng thư mục):
- `loading-to-insertion-v2.mp4`: 31 s, 1280×720, 20 hình/giây. Video dùng lại 3 s màn loading của video đầu, rồi render lại toàn bộ cảnh 0–28 s, đội 4 người, mốc camera ở 3,9 s.
  - Các khung được render trong preview scene của GameScene (`EditorSceneManager.OpenPreviewScene`), nên scene đang mở không bị đụng tới.
  - `SkinnedMeshRenderer` được skin lại trước mỗi khung, như mô tả ở mục 4 phía trên.
- Ảnh tĩnh `v2-still-{2.0,9.6,11.5,16.0}s` ở 1080p và 4K, kèm ảnh ghép `v2-stills-montage.png`:
  - 2 s: cabin tối khi bay;
  - 9,6 s và 11,5 s: dây thẳng đứng, người lính bám dây;
  - 16 s: ba người đã cầm súng bằng hai tay. Người cuối vừa chạm đất (15,95 s) và đang buông dây.
- `v2-cabin-before-after-2s.png` (trên: video đầu, dưới: bản sửa 2) và `v2-cabin-slots-2s.png` (cả hai ô, chỉ `Interior`, chỉ `Cabin`).
- Các script Editor tạm dùng để render và so sánh đã xoá.

## Chưa kiểm chứng

- Bộ Play Mode `HelicopterInsertionPlayModeTests` và `MatchLoadingHostTests`, và buổi chơi thử host và client đoạn mở đầu Factory. Người dùng chọn không chạy, cả ở bản gộp lẫn bản sửa 2.
- Tư thế tay sau khi chạm đất trong Play Mode thật. Bằng chứng hiện có là vị trí xương và render Edit Mode có skin lại từng khung.
- Âm thanh cánh quạt và cửa theo mốc mới, và thời điểm thật của câu thoại được đánh dấu khi chạy mạng. Hai điểm này mới chỉ có test EditMode.
- Bằng chứng ảnh trong báo cáo của nhánh trỏ tới máy của tác giả (`C:/Users/trinh/...`), không có trong repo.

## Quy tắc áp dụng

- **Universal Dev Kit:** task Full với spec, `checks.json` riêng, duyệt mã `16E406` cho bản gộp và `EF2E41` cho bản sửa 2. Chỉ `git add` từng file theo tên. Không động tới thay đổi chưa commit của session khác.
- **AGENTS.md:** điều khiển Editor qua REST ở chế độ nền và chạy Save Gate trước và sau khi test. Không sửa file `.unity` trên đĩa. Không vào Play Mode khi chưa được phép.
- **Netcode:** server vẫn quyết định thời lượng pha Insertion. Client chỉ hiển thị.

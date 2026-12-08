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

## Kiểm chứng đã chạy

- Unity 6000.5.6f1 biên dịch được qua Unity Skills REST, 0 lỗi `error CS`, ở cả hai lần: sau merge và sau phần nối loading.
- Bộ EditMode của task (lệnh `compile-and-edit-mode`, job `e86ab64b`) đạt **26/26 test** trong `HelicopterInsertionTests`, `LoadingScreenTests`, `MatchLoadingTests`, `CampaignRadioTests`.
  - Toàn bộ `FPS.Tests` đạt 697/698.
  - Test lỗi duy nhất nằm ngoài task: `AudioContentTests.EveryEventHasClipsAndEveryClipFolderHasASourceNote`. Nguyên nhân là một session khác đang xoá `SOURCE.md` trong `Audio/Content/Player` và `Audio/Content/Weapons` mà chưa commit. Task này không đụng tới phần đó.
- Câu thoại tiếng Việt 42 ký tự mà báo cáo của nhánh nêu không còn trên main. Test giới hạn độ dài thoại đạt.
- Scene đang mở (GameScene) không bị đánh dấu dirty sau khi chạy Save Gate.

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

## Chưa kiểm chứng

- Bộ Play Mode `HelicopterInsertionPlayModeTests` và `MatchLoadingHostTests`, và buổi chơi thử host và client đoạn mở đầu Factory. Người dùng chọn không chạy.
- Âm thanh cánh quạt và cửa theo mốc mới, và thời điểm thật của câu thoại được đánh dấu khi chạy mạng. Hai điểm này mới chỉ có test EditMode.
- Bằng chứng ảnh trong báo cáo của nhánh trỏ tới máy của tác giả (`C:/Users/trinh/...`), không có trong repo.

## Quy tắc áp dụng

- **Universal Dev Kit:** task Full với spec, `checks.json` riêng và duyệt mã `16E406`. Chỉ `git add` từng file theo tên. Không động tới thay đổi chưa commit của session khác.
- **AGENTS.md:** điều khiển Editor qua REST ở chế độ nền và chạy Save Gate trước và sau khi test. Không sửa file `.unity` trên đĩa. Không vào Play Mode khi chưa được phép.
- **Netcode:** server vẫn quyết định thời lượng pha Insertion. Client chỉ hiển thị.

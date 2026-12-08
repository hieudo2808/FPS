# Màn hình loading FPS

## Thay đổi

- [SCENE] Prefab `Assets/FPS/Features/UI/Content/Resources/LoadingScreen.prefab` dùng ảnh Experiment Facility, sprite LoadingIcon và font Teko có sẵn. Mẹo nằm giữa. Spinner và chữ **Loading...** neo ở góc dưới bên phải.
- [CODE Assets/FPS/Features/UI/Runtime/LoadingScreen.cs:25] Mỗi lần hiện chọn một mẹo từ danh sách trong Inspector. Callback lặp trong cùng lần tải giữ nguyên mẹo. Hai lượt liên tiếp không trùng khi danh sách có ít nhất hai mẹo khác nhau. Spinner dùng thời gian thực và lớp phủ chặn tương tác UI bên dưới.
- [CODE Assets/FPS/Features/Networking/Runtime/NetworkGameManager.SceneLoading.cs:56] Dùng một instance dưới `NetworkGameManager`, gắn trạng thái hiển thị vào sự kiện tải và đồng bộ của Netcode. Màn hình trận đấu chờ cả scene cục bộ và trạng thái server. Quay về menu dùng tải bất đồng bộ.

## Kiểm tra trên Unity 6000.0.40f1

- Biên dịch Unity Editor thành công với 0 lỗi. Unity Test Runner ghi `Test run completed: 2/2 passed.` cho bộ `FPS.Tests.LoadingScreenTests`.
- [PLAYTEST screenshot] Ảnh Game View trước và sau có kích thước đúng 1920×1080 và 3840×2160. Ảnh sau chụp prefab đang chạy trong Play Mode và gắn dưới `NetworkGameManager`. [Trước 1080p](<C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/loading-before-1080p.png>) · [Sau 1080p](<C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/loading-after-1080p.png>) · [Trước 4K](<C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/loading-before-2160p.png>) · [Sau 4K](<C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/loading-after-2160p.png>)
- Unity Editor ghi `Host round 1: lobby overlay closed after map load.`, `Host round 1: match overlay closed after Playing.` và `Host round 1: async return to MainMenu cleared the overlay.` Lượt kế tiếp đạt cùng ba bước.
- Bản Development Windows báo `Peer build: Succeeded; errors=0`. Trong lượt kiểm tra qua Relay, client bị giữ lại thêm 3 giây khi nhận lệnh tải trận. Host ghi `scene=GameScene, session=LoadingMatch, match=Loading, visible=True`. Client ghi `client GameScene load event, visible=True`. Khi cả hai sẵn sàng, host và client đều ghi `scene=GameScene, session=InMatch, match=Playing, visible=False`.
- Trong lượt client rời phiên ngay sau sự kiện tải `GameScene`, host báo `The match scene could not be synchronized for every player.`. Cả hai ghi `scene=MainMenu, session=Offline, match=, visible=False` sau khi quay về menu. Editor vẫn mở `MainMenu` với `isDirty=false` sau kiểm tra.
- [INFERENCE] Trong lần chạy đầu, Editor mất khoảng 83 giây để tải `GameScene` rồi quay về menu. Lần chạy tiếp theo tải scene trong khoảng 44 giây và vào được trận. Cấu hình thời gian chờ của phiên không đổi.

## Quy tắc áp dụng

- **Universal Dev Kit** — Đặc tả và chính sách kiểm tra đã qua `validate`. Người dùng duyệt mockup và gói kiểm tra bằng mã `021440` trong chat. Hook của app không ghi lại lời duyệt vào trạng thái CLI.
- **Unity Skills và Game UI/UX** — Xác minh scene và asset qua Editor, dựng prefab bằng uGUI, dùng CanvasScaler, neo góc và giữ tỷ lệ ảnh nền. Lưu asset trước và sau thao tác Editor, giữ scene đang mở sạch và không lưu scene nháp.
- **Netcode for GameObjects, Unity C# Scripting và Ponytail** — Server điều phối tải scene và quyết định trạng thái chơi. Client chỉ quan sát. Dùng lại điểm vào phiên hiện có, gỡ callback khi dọn phiên và thêm hai bài kiểm tra cho prefab cùng quy tắc chọn mẹo.
- **Unity Build Pipeline** — Dùng danh sách scene đang bật trong dự án, kiểm tra kết quả BuildReport và chạy hai bản Development qua luồng phiên thật.

# Lỗi kết nối CampaignPeer ngày 22/11/2026

**Điểm lỗi đã xác nhận.** Client nhận được gói `Synchronize` từ host. Netcode ném `OverflowException: Reading past the end of the buffer` khi đọc dữ liệu đồng bộ scene, trước khi client hoàn tất vào phòng. Cảnh báo `session was never started` xuất hiện sau đó trong lúc dọn phiên kết nối bị lỗi. [LOG Pasted text.txt:34] [LOG Pasted text.txt:55] [CODE Library/PackageCache/com.unity.netcode.gameobjects@d43d28498f17/Runtime/SceneManagement/SceneEventData.cs:775] [CODE Library/PackageCache/com.unity.netcode.gameobjects@d43d28498f17/Runtime/SceneManagement/SceneEventData.cs:825] [CODE Packages/com.unity.services.multiplayer/Runtime/Multiplayer/Modules/Network/Handlers/NetworkHandler/GameObjectsNetcodeNetworkHandler.cs:111]

- Log gửi kèm khớp mã tiến trình và thời điểm thoát của `Player.log` trên máy này. `Player-prev.log` ghi cùng lỗi đồng bộ trong một lượt chạy khác. Lượt trước cũng có `lobby not found` ở lần thử trước khi nhận gói đồng bộ. [LOG Player.log:34] [LOG Player-prev.log:34] [LOG Player-prev.log:207]
- Luồng game tạo phòng bằng Unity Relay và vào phòng bằng mã phiên. Host chỉ gửi gói đồng bộ sau khi Netcode chấp nhận client. Các dòng `Player connection` đầu log thuộc kênh chẩn đoán của Unity Player. [CODE Assets/FPS/Features/Networking/Runtime/NetworkGameManager.cs:256] [CODE Assets/FPS/Features/Networking/Runtime/NetworkGameManager.cs:315] [CODE Library/PackageCache/com.unity.netcode.gameobjects@d43d28498f17/Runtime/Connection/NetworkConnectionManager.cs:1057]
- Bản `Builds/CampaignPeer` hiện có được build ngày 20/11. Tôi đọc các DLL: bản này và Editor hiện tại đều có protocol game `15`, cùng mã IL của các hàm ghi và đọc gói đồng bộ NGO đã đối chiếu, và đều dùng scene handle 64-bit. Kiểm tra tương thích của game so protocol và chuỗi `Application.version`. Hai bản có thể trùng các giá trị này dù được đóng gói từ các snapshot khác nhau. [BUILD Builds/CampaignPeer/build-result.txt] [CODE Assets/FPS/Features/Missions/Editor/CampaignPeerBuild.cs:18] [CODE Assets/FPS/Features/Networking/Runtime/NetworkGameManager.cs:555]
- Bản build này từng chạy qua bài kiểm tra client cho waypoint ngày 20/11. Probe tự gọi `StartClient` trong đường kiểm tra trực tiếp, nên lần pass đó chỉ xác minh được đường kết nối của probe. [PLAYTEST Reports/54-waypoint-tai-dich-factory-2026-11-20.md:28] [CODE Assets/FPS/Features/Missions/Runtime/CampaignPeerProbe.cs:96]

**Nguyên nhân gốc còn mở.** [INFERENCE] Dữ liệu phía nhận đọc đã vượt biên buffer. Log hiện có thiếu phía host và không ghi kích thước gói ở hai đầu. Chưa rõ bản host thực sự chạy, scene host đang ở khi client vào, hoặc lý do dữ liệu đọc vượt biên.

1. Cả hai máy giải nén cùng một gói Windows vào thư mục mới, gồm toàn bộ thư mục build. Một máy tạo phòng mới ngay trong build, chờ vào lobby rồi gửi mã mới để máy còn lại kết nối. Lần thử này kiểm soát chênh lệch Editor với Player và file cũ trong thư mục build.
2. Nếu vẫn lỗi, lấy `%USERPROFILE%\AppData\LocalLow\HieuDHM\FPS\Player.log` từ cả hai máy ngay sau cùng một lần thử. Nếu lần lỗi gốc dùng Editor làm host, lấy `Editor.log` của host và ghi lại thời điểm cùng scene. Các log đó là dữ liệu cần để khoanh vùng phía gửi, đường truyền và bộ đọc.

**Phạm vi kiểm tra.** Tôi đã đối chiếu log, DLL và mã nguồn, chưa chạy lại Relay hai máy. Unity-Skills trả về scene `GameScene` có `isDirty=false` ở lần kiểm tra đầu. [SCENE]

- `debugging-and-error-recovery` áp dụng bước định vị lỗi đầu tiên theo tầng và giữ bằng chứng lỗi gốc.
- `unity-netcode` áp dụng phân biệt vai trò host/client và luồng đồng bộ scene qua `NetworkSceneManager`.
- `unity-skills` và `unity-scene` áp dụng kiểm tra `/health`, đọc `/skills/meta` và dùng `scene_get_loaded` để xác định trạng thái scene.
- `ponytail` áp dụng chọn phép thử nhỏ nhất có thể phân biệt lệch bản với lỗi còn tái hiện khi hai máy chạy cùng build.

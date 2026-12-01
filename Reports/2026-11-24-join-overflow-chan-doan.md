# Chẩn đoán lỗi join: `OverflowException` trong `SceneEventData.CopySceneSynchronizationData`

Ngày: 2026-11-24. Loại việc: chỉ đọc, chưa sửa code, chưa thao tác Editor.

## Log được gửi
- Máy `DESKTOP-FVQM07M` / `192.168.1.114`, chạy `Builds/CampaignPeer/FPS.exe` với vai trò **client**. [CODE log dòng 1-7]
- Mốc thời gian trong log `1795357710904` ms = **2026-11-22 21:28:30 (+07)**, khớp với `LocalLow/HieuDHM/FPS/Player.log` (mtime 22/11 21:28). Đây không phải log của lần bạn kia join hôm nay.
- `Player-prev.log` (21:27) có `[Session] Join failed: lobby not found` trước lần lỗi Overflow. [CODE Player-prev.log:34]

## Lỗi nghĩa là gì
- Host gửi `SceneEventType.Synchronize`. Client đọc header (scene hash, scene handle, active scene hash) rồi đọc mảng `uint[]` và `NetworkSceneHandle[]`, sau đó `int sizeToCopy`. Một trong các lần đọc này vượt cuối buffer. [CODE SceneEventData.cs:769-835]
- Nếu chỉ dữ liệu NetworkObject bên trong bị lệch, lỗi sẽ xảy ra muộn hơn ở bước giải mã object, hoặc ném thông báo `Not enough space…`. Ở đây lỗi xảy ra sớm hơn, nên **byte host ghi ra không khớp với cách client đọc**. [CODE SceneEventData.cs:840-843] [INFERENCE]

## Những gì đã loại trừ
- NGO trong bản build và trong cache package là một: 2.13.1, `d43d28498f17`. DLL của build có MD5 trùng với lần compile player mới nhất. [CODE Library/Bee/PlayerScriptAssemblies]
- Cách serialize scene handle (`ulong` trên Unity 6000.5) ở phía ghi và phía đọc là đối xứng. [CODE NetworkSceneHandle.cs:27-47]
- Topology là ClientServer, game không can thiệp scene sync. [SCENE MainMenu NetworkManager: NetworkTopology 0] [CODE NetworkGameManager.cs:256]
- Editor host + client CampaignPeer qua loopback vẫn chạy đúng: test `VerifyFactoryWaypointAfterFix` Passed lúc 24/11 00:35. [CODE LocalLow TestResults.xml]

## Nguyên nhân khả dĩ nhất [INFERENCE]
- **Host và client không chạy cùng một bản build/phiên bản Unity.** Ví dụ: host chạy từ Editor hoặc từ một bản build khác. Bạn của bạn cũng có thể đang giữ bản cũ, vì `Builds/CampaignPeer` được build lại lúc 24/11 00:48 (FPS.dll).
- `ProtocolVersion: 0` nên không có lớp chặn phiên bản. Config hash chỉ kiểm tra danh sách prefab và một số cờ, nên hai bản khác nhau vẫn kết nối được rồi mới vỡ khi đồng bộ scene. [SCENE MainMenu.unity:6016] [CODE NetworkConfig.cs:328-356]
- `CampaignPeer` là bản **development/QA** có `CampaignPeerProbe`, được thiết kế để chạy client cạnh Editor host. Không nên dùng bản này để gửi bạn bè.

## Cần để kết luận chắc
1. `Player.log` của **cả hai máy** ngay sau lần join lỗi: `%USERPROFILE%\AppData\LocalLow\HieuDHM\FPS\Player.log`.
2. Cho biết ai làm host và host chạy bằng gì (Editor hay build nào).

## Đề xuất (chưa làm)
- Build một bản sạch (không Development), nén cả thư mục rồi gửi. Cả hai bên đều chạy đúng bản này, không host từ Editor.
- Gắn `NetworkConfig.ProtocolVersion` với số build để bản lệch bị từ chối rõ ràng ngay lúc kết nối, thay vì ném Overflow.

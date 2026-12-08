# QA lô E — Menu, phòng chờ và kết chiến dịch

Ngày 8 tháng 12 năm 2026. Phạm vi `qa-ui-menu-story`, duyệt mã `603503`.

| Hạng mục | Trạng thái và bằng chứng |
| --- | --- |
| D7-05 · Menu chính | Đã triển khai trong `8d775766`. [SCENE] `MainMenu.unity` có `Premise` và `SupportedPlayers` dưới `MenuContent`. [CODE] `TacticalUiWorkshop.ApplyMainMenuPremise` giữ hai nhãn khi dựng lại. |
| D7-06 · Phòng chờ | Đã triển khai trong `8d775766`. [SCENE] `LobbyScene.unity` có `OperatorDescription` và `DifficultyDescription` dưới `MissionPanel`. `WaitingRoomUI.difficultyDescription` trỏ tới nhãn mới. [CODE] `WaitingRoomUI.cs:275` cập nhật lựa chọn và mô tả theo độ khó do host đồng bộ. Ảnh bố cục trước sửa cho thấy dropdown được lưu ở Easy. Cấu hình server mặc định là Medium và callback đồng bộ cả dropdown lẫn mô tả khi vào phòng. |
| D7-09 · Kết chiến dịch | Đã triển khai trong `c5965c41`. [CODE] `CampaignStatusUI.cs:12` có ba câu kết về BRT, P046 và khu cách ly. `NetworkGameManager.cs:534` kiểm tra host và trạng thái thắng trước khi yêu cầu NGO nạp phòng chờ. Server tạo lại roster từ các kết nối hiện có và đặt từng người về chưa sẵn sàng. `CampaignCheckpoint.cs:112` lưu bản kết thúc, được gọi từ `CampaignMissionController.cs:297`. Chờ phiên host và client. |
| D3-08 · Tên và dữ liệu cũ | Đã triển khai trong `c5965c41`. [CODE] `ProjectSettings/ProjectSettings.asset:16` đặt tên Outbreak Protocol. `ProductMigration.cs:43` sao chép checkpoint và các lựa chọn cũ khi chưa có dữ liệu mới. Đã kiểm tra chỉ đọc và xác nhận có cả khoá registry lẫn checkpoint của bản FPS trên máy. Chờ xác nhận title và dữ liệu trên bản Windows. |
| D3-08 · Màu và tiếng bấm | Đã triển khai trong `c5965c41` và `8d775766`. Theme và Settings dùng accent RGB (233, 166, 76). [SCENE] MainMenu đổi 5 giá trị, LobbyScene đổi 5, GameScene đổi 3. [CODE] `ButtonAudioFeedback.cs:39` dùng `onClick` cho `Button`. Chờ nghe kiểm tra Enter. |
| GDD · Mật danh và độ khó | Đã triển khai trong `c5965c41`. [CODE] `Documents/basic_gdd.md:46` mô tả trang bị chung và bốn độ khó theo `StaticDifficultyProfileAsset`. |

## Kiểm chứng

- Lần compile kèm script tác giả scene hoàn tất với **0 lỗi C# mới** trong phần log vừa ghi. Sau commit, lần refresh khác ghi `CS0012` và `CS0311` ở `IpCreditsTests.cs` trong lô song song. Assembly Definition của lô đó sau đó đã có tham chiếu `Unity.Netcode.Runtime`. REST vẫn trả `/health` nhưng `editor_get_state` không trả lời trong hạn, nên chưa xác nhận compile cuối hoặc số ca Edit Mode `FPS.Tests`.
- Roslyn biên dịch lại `FPS.UI.Editor` và nhánh Windows của `ProductMigration`, cả hai thoát mã **0**.
- Chạy NUnit ngoài Unity trên phương thức kiểm thử cho kết quả **11/11** MenuStory. Biên dịch lại SessionExit từ mã nguồn hiện tại bằng Roslyn rồi chạy cùng bộ trợ giúp cho kết quả **31/31**. Hai số này là bằng chứng bổ sung, chưa chứng minh phiên host và client.
- Đối chiếu YAML cho thấy bốn nhãn mới màu xám, không nhận raycast, giữ LF và có liên kết mô tả độ khó. Màu salmon cũ xuất hiện trong **0/4** asset thuộc phạm vi. Kiểm tra Project Settings xác nhận `applicationIdentifier` được giữ.

- Bốn ảnh bố cục **trước sửa** được tạo bằng bộ dựng canvas trong Edit Mode, gồm MainMenu và LobbyScene ở **1920 × 1080** và **3840 × 2160**. Ảnh cùng kết quả kiểm tra khung chữ nằm trong `Reports/QA-Pass-2026-12-08/menu-story/`. Chờ ảnh sau sửa và Game View thực tế.

- [SCENE] Save Gate đọc trạng thái scene, chạy Save Authored Scenes và xác nhận GameScene sạch khi kết thúc. Commit `8d775766` có đúng ba hunk màu của GameScene. Các thay đổi đồng thời của lô khác vẫn ở phạm vi của họ.
- `devkit.py verify --task qa-ui-menu-story --allow-dirty` trả mã **1**. UDK dừng trước khi chạy lệnh kiểm thử do các mục **3.1–3.4** còn mở.
- Áp dụng Universal Dev Kit, Unity Skills, Save Gate, theme chung, phân quyền server và kiểm thử theo vai trò. OpenSpec đánh dấu các bước đã xác nhận. Không tìm thấy `cx_uie.md` trong thư mục dự án đã kiểm tra. Phạm vi được đối chiếu với OpenSpec, báo cáo trước và commit `c5965c41`.

## Hunk phối hợp

Không có hunk phối hợp còn chờ từ lô E. Commit `9a7b375e` của lô Session Exit đã cập nhật bốn ca kiểm thử từng chờ phối hợp.

## Lượt kiểm tra Unity ban đầu ngày 8 tháng 12

| Mục | Kết quả |
| --- | --- |
| 3.1 · Compile và Edit Mode | **Bị chặn.** `editor_get_state` hết hạn sau 15 giây (`curl` mã 28). `/health` tại cổng 8091 vẫn phản hồi, nhưng `mainThreadIdleMs` tăng liên tục và đến 09:52 UTC luồng chính đã ngừng xử lý hàng đợi khoảng 20 phút. Kiểm tra cửa sổ ở chế độ chỉ đọc xác nhận Unity đang mở hộp thoại scene đã sửa, có liệt kê `Assets/FPS/Scenes/GameScene.unity`. Save Gate chưa chạy được. Chưa gọi `asset_refresh` hoặc `test_run`, nên lượt này chưa xác nhận số lỗi C# hay số ca đậu trong Unity. `Logs/Editor.log` đứng ở 19.516.223 byte, lần ghi cuối 09:32:37 UTC. Kết quả NUnit ngoài Unity ở trên là từ lượt trước. |
| 3.2 · Host và client | **Chờ chạy.** Các fixture host/client hiện có dùng Development player loopback. Tìm trong `Assets/Tests` không thấy fixture đi hết luồng thắng → về phòng chờ → triển khai lại. Các bước dưới đây dùng phòng online thật. |
| 3.3 · Migration bản Windows | **Đã ghi quy trình, chờ chạy.** Chưa build hay mở standalone trong lượt này. |
| 3.4 · Ảnh Game View | **Bị chặn.** Chưa vào Play Mode vì hộp thoại đang giữ Editor. Thư mục bằng chứng vẫn có bốn ảnh bố cục trước sửa từ Edit Mode. Chưa có ảnh Game View mới. |
| Enter · Tiếng bấm | **Đã đối chiếu liên kết nút, chờ nghe.** `PlayBtn` có một `ButtonAudioFeedback` đang bật và có clip click. Unity UGUI gọi `Press()` một lần trong `Button.OnSubmit`, rồi gọi `onClick`. `ButtonAudioFeedback.Awake` đăng ký một `PlayClick`, còn `ButtonAudioFeedback.OnSubmit` bỏ qua đối tượng có `Button`. [SCENE MainMenu.unity:4950–4964, 5041–5055] [CODE ButtonAudioFeedback.cs:17–38, UGUI Button.cs:65–71,149–152] |

Các mục 3.1–3.4 còn mở tại thời điểm ghi nhận lượt này.

## Quy trình kiểm tra

1. **3.1 · Compile và Edit Mode.** Khi hộp thoại đã được xử lý và scene tác giả sạch, lấy `fps-unity.lock`, ghi vị trí cuối của `Logs/Editor.log`, chạy Save Gate và `asset_refresh`. Poll trạng thái mỗi 10 giây đến khi Editor hết compile, rồi tìm `error CS` từ vị trí đã ghi. Chạy riêng từng job `test_run` với `testMode=EditMode` và filter `FPS.Tests.MenuStory`, `FPS.Tests.SessionExit`. Chờ và ghi pass/total từng job trước khi chạy job tiếp theo. Chạy Save Gate sau kiểm tra và xác nhận scene sạch.
2. **3.2 · Host và client.** Từ Main Menu, host chọn **Play online** → **Create room**, client nhập mã phòng qua **Room code** rồi join. Ghi nhận mã và roster. Host chọn **Hard** và xác nhận hai máy hiển thị cùng mô tả. Cả hai chọn **Ready**, host chọn **Deploy squad**. Hoàn thành đến Laboratory B2, xác minh E-02, giữ đủ hai case, truyền bản đầy đủ cho BRT và đưa cả đội vào vùng lên thang khi được yêu cầu. Khi hiện **Mission complete**, đối chiếu ba dòng kết ở hai phía. Trước khi host bấm **Return to lobby**, client giữ nguyên ở màn kết, nơi có **Return to menu**. Xác nhận cả hai về phòng chờ với cùng mã, đủ hai người và cả hai **Not ready**. Ready và Deploy lần nữa, xác nhận cả hai tải lượt mới. Trên máy host, kiểm tra checkpoint của lượt thắng đã chuyển sang `cold-ledger-campaign-v1.json.completed` và `cold-ledger-campaign-v1.json.previous.completed` nếu bản `.previous` đã tồn tại.
3. **3.3 · Windows.** Dùng tài khoản Windows thử nghiệm có tên sản phẩm mới chưa khởi chạy. Mở bản cũ có product name **FPS**, lưu tên người chơi, một phím đã đổi, âm lượng, chế độ **Windowed** và checkpoint có thể nạp. Thoát bản cũ, ghi giá trị đối chiếu, thời điểm và hash của checkpoint. Build Windows x64 hiện tại qua **File → Build Profiles** với MainMenu, LobbyScene và GameScene. Mở bản mới bằng cùng tài khoản Windows và hồ sơ online để kiểm tra tiêu đề **Outbreak Protocol**, giá trị trong Settings và tên người chơi. Đối chiếu bản sao checkpoint tại `%USERPROFILE%\AppData\LocalLow\HieuDHM\Outbreak Protocol`, rồi làm host và xác nhận nạp được checkpoint. Kiểm tra file nguồn dưới `…\HieuDHM\FPS` và khóa `HKCU\Software\HieuDHM\FPS` vẫn còn, không xuất giá trị xác thực. Đổi một thiết lập trong bản mới, thoát, mở lại và xác nhận giá trị mới còn nguyên.
4. **3.4 · Game View.** Chọn lần lượt hai kích thước cố định **1920 × 1080** và **3840 × 2160**. Ở mỗi kích thước, chụp Main Menu có hai dòng giới thiệu, phòng chờ có mô tả operator và độ khó, rồi màn thắng của host lẫn client trước khi host rời màn kết. Kiểm tra kích thước PNG, chữ không bị cắt và đúng nút theo vai trò. Lưu tám ảnh dưới `Reports/QA-Pass-2026-12-08/menu-story/`. Ở Main Menu, dùng bàn phím đưa focus vào **Play online**, giữ chuột đứng yên, bấm Enter một lần và xác nhận nghe đúng một tiếng click khi hộp thoại mở.

Rủi ro mở gồm client NGO tải chậm khi host trả đội về phòng chờ, bố cục debrief khi render ở hai độ phân giải và cách bản Windows đọc PlayerPrefs do bản FPS lưu. [Suy luận] Kiểm tra mã nguồn của nút chỉ xác nhận đường gọi click cho một sự kiện Submit. Âm lượng và số tiếng nghe được vẫn cần phiên chạy thực.

## Kiểm chứng lại trên Unity 6000.5.6f1

- **3.1 · Đạt.** `asset_refresh` dưới `fps-unity.lock` hoàn tất lúc 11:35:35 UTC. Editor báo hết compile và đoạn mới trong `Logs/Editor.log` (byte 90.662–90.793) có **0 lỗi C#**. Hai job `test_run` Edit Mode trả **11/11** cho `FPS.Tests.MenuStory` (job `385b9828`) và **41/41** cho `FPS.Tests.SessionExit` (job `177fbd0e`). Cả hai job đều không có ca trượt hoặc bỏ qua. Save Gate xác nhận scene sạch trước và sau khi kiểm tra.
- **3.2 · Chờ phiên hai người.** Harness `HudReviewCapture` cần mở Development player. Bản peer có trong `Builds/CampaignPeer` mang mã `6305026d0271-dirty` và được tạo trước commit triển khai `c5965c41`. Dùng quy trình host và client ở trên với hai bản cùng phiên bản.
- **3.3 · Bị chặn ở build Windows x64.** Job `ad7cbb44` kết thúc sau 32,15 giây theo BuildReport, với 3 lỗi được tổng hợp và 7 cảnh báo. Hai vị trí C# được báo là `ProductMigration.cs:177` và `:180` (`CS1069`, tham chiếu `SafeRegistryHandle` từ `Microsoft.Win32.Registry` thiếu trong bộ tham chiếu Player). Kiểm thử Editor và Roslyn ở lượt trước dùng môi trường biên dịch khác. Lần này Unity không tạo `Builds/QA-Menu-Story-Windows/Outbreak Protocol.exe`. Save Gate sau build xác nhận scene sạch. [Kết quả Unity](QA-Pass-2026-12-08/menu-story/unity-checks.txt)
- **3.4 · Đã chụp đủ tám ảnh.** Chụp trực tiếp Game View trong Play Mode. Phòng chờ dùng host NGO loopback và chọn Hard. Debrief dùng cùng mã hiển thị của game với bản tổng kết thắng mẫu. Nhánh host chạy trên host loopback. Nhánh client được mô phỏng trong cùng Editor. Đã kiểm tra kích thước gốc, ba dòng kết và nút theo vai trò. Chữ hiển thị đủ ở cả hai độ phân giải. Việc truyền trạng thái thắng đến client thật thuộc mục 3.2. Save Gate xác nhận scene sạch sau Play Mode và sau khi xóa bộ trợ giúp tạm.
- **Enter · Đạt trong Editor.** Một lần nhấn Enter bằng bàn phím thử nghiệm của Input System kích hoạt nút **Play online** đúng một lần. Đỉnh tín hiệu ở AudioSource SFX là 0,1922 so với 0,1794 khi phát mẫu một click cùng clip và âm lượng. Kết hợp phép đo này với liên kết `onClick` ở trên, kết quả phù hợp với một tiếng click. [Kết quả Unity](QA-Pass-2026-12-08/menu-story/unity-checks.txt)

| Game View | 1920 × 1080 | 3840 × 2160 |
| --- | --- | --- |
| Menu chính | [1080p](QA-Pass-2026-12-08/menu-story/main-menu-playmode-1920x1080.png) | [4K](QA-Pass-2026-12-08/menu-story/main-menu-playmode-3840x2160.png) |
| Phòng chờ · Hard | [1080p](QA-Pass-2026-12-08/menu-story/waiting-room-playmode-1920x1080.png) | [4K](QA-Pass-2026-12-08/menu-story/waiting-room-playmode-3840x2160.png) |
| Debrief · giao diện host | [1080p](QA-Pass-2026-12-08/menu-story/debrief-host-preview-playmode-1920x1080.png) | [4K](QA-Pass-2026-12-08/menu-story/debrief-host-preview-playmode-3840x2160.png) |
| Debrief · giao diện client | [1080p](QA-Pass-2026-12-08/menu-story/debrief-client-preview-playmode-1920x1080.png) | [4K](QA-Pass-2026-12-08/menu-story/debrief-client-preview-playmode-3840x2160.png) |

UDK `verify` do điều phối viên chạy sau lượt kiểm tra này.

Sau khi sửa lỗi build, chạy lại Windows x64 với danh sách scene `MainMenu`, `LobbyScene`, `GameScene` theo thứ tự đó và xuất `Builds/QA-Menu-Story-Windows/Outbreak Protocol.exe`. Khi có file thực thi, dùng tài khoản Windows thử nghiệm và dữ liệu từ bản **FPS** theo mục 3.3 để xác nhận tiêu đề cửa sổ, dữ liệu migration và checkpoint có thể nạp. [CODE ProductMigration.cs:128–190] Nhánh migration registry chỉ có trong Windows Player. [Suy luận] Có thể giữ cấu hình API của game bằng cách đọc khóa cũ chỉ đọc qua Win32 và quản lý vòng đời handle trong lớp migration. Giữ nguyên việc giải mã giá trị và kiểm tra dữ liệu đích trước khi ghi.

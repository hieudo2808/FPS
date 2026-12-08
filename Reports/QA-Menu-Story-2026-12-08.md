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

## Các bước thủ công còn lại

1. **3.2 · Host và client.** Host tạo phòng, client nhập mã. Host chọn Hard và cả hai đọc cùng mô tả. Cả hai Ready rồi Deploy. Sau khi thắng, client đọc phần kết và thấy Return to menu. Host bấm Return to lobby. Đối chiếu mã phòng, hai kết nối và hai trạng thái chưa sẵn sàng. Ready và Deploy lần nữa, rồi kiểm tra `.completed` và `.previous.completed` trong thư mục dữ liệu host.
2. **3.3 · Windows.** Trên tài khoản thử nghiệm, dùng bản FPS đặt tên người chơi, đổi một phím, âm lượng, chế độ cửa sổ và lưu checkpoint. Mở bản Outbreak Protocol ở chế độ cửa sổ. Đối chiếu tiêu đề, lựa chọn, tên, phím và khả năng nạp checkpoint. Kiểm tra thư mục dữ liệu và khoá registry cũ vẫn tồn tại. Đổi một lựa chọn trong bản mới, thoát rồi mở lại để kiểm tra nó được giữ.
3. **3.4 · Game View.** Chụp menu chính, phòng chờ và debrief thắng ở 1920 × 1080 và 3840 × 2160. Chụp debrief cho cả host và client. Kiểm tra Enter trên Play online phát đúng một tiếng.

Rủi ro mở gồm phiên NGO có client tải chậm, cách debrief hiển thị trong trận và việc đọc giá trị PlayerPrefs thực do bản FPS tạo. [Suy luận] Nếu Windows từ chối quyền đọc registry hoặc ghi dữ liệu mới, bootstrap ghi cảnh báo và dữ liệu nguồn vẫn ở vị trí cũ.

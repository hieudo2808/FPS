# Áp dụng mockup Settings, Pause, Dead và hộp thoại rời phòng

Thiết kế được duyệt từ [bộ mockup Overlays](C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/outbreak-uikit-review/overlays-review/index.html). Các màn dùng chung viền kim loại bốn cạnh, PT Sans Pro Narrow Regular cho nút và keycap, PT Sans Pro Regular cho nội dung, Teko cho tiêu đề và số chính.

- **Settings** đổi giao diện tại prefab dùng chung của Title và Pause. Bốn tab dùng nền cam chữ nhật ở tab hiện tại. Các slider, dropdown, công tắc, danh sách gán phím và Reset defaults giữ các tham chiếu hiện có. Tab Audio vẫn là tab mặc định khi mở Settings. [SCENE SettingsPanel.prefab]
- **Pause** dùng khung gọn bên trái, giữ Resume, Settings và Leave match. Nhánh Retry save vẫn dùng nút Settings làm mẫu khi cần. [SCENE GameScene]
- **Downed và Spectating** dùng hai bảng nhỏ ở giữa đáy màn hình. Downed đọc thời hạn mất máu từ trạng thái campaign và giữ HUD súng phụ để người chơi nhìn được đạn. Spectating đọc phím Fire và Aim hiện hành, ẩn HUD chiến đấu của nhân vật đã chết và bỏ camera súng cá nhân khi chuyển sang xem đồng đội. [CODE CampaignStatusUI.cs, HUDManager.cs, SpectatorController.cs]
- **Rời phòng** giữ Cancel là focus đầu tiên. Hộp thoại dùng nội dung đúng cho chủ phòng, người chơi tham gia và màn xác nhận thông số hiển thị. Xác nhận thông số hiển thị dùng nút Keep và Revert. [SCENE ConfirmDialog.prefab, GameScene]

## Hướng dẫn đã áp dụng

- **Universal Dev Kit** ghi phạm vi thay đổi giao diện đã được duyệt và các bước kiểm tra. Hook của app chưa ghi lượt duyệt vào trạng thái của kit.
- **Unity Skills** dùng Editor 6000.0.40f1 nền trên bản sao dự án vì cổng REST của Editor đang mở chưa lắng nghe. Save Gate chạy trước và sau khi sửa và kiểm tra; dữ liệu ngoài phạm vi UI của GameScene được giữ theo phiên bản gốc.
- **Unity C# Scripting** cập nhật giao diện theo các callback và dữ liệu trạng thái sẵn có. Biến thể xác nhận hiển thị vẫn dùng chung prefab.
- **Game UI/UX** neo khung theo canvas và safe area, để focus điều hướng nhất quán và giữ thông tin cần thiết theo trạng thái nhân vật.
- **Ponytail** tái dùng sprite, prefab, controller và đường dẫn kiểm thử hiện có. Các fixture dành cho chụp ảnh chạy trong bản sao dự án.

## Kiểm tra

- **Unity 6000.0.40f1, Play Mode** đạt 3/3 qua hai lượt độc lập. Lượt Settings kiểm tra nạp giá trị cũ, cập nhật độ nhạy và âm lượng, lưu và Reset defaults. Lượt giao diện mở đủ bốn tab từ Title, mở lại từ Pause, di chuyển qua Resume và Cancel, kiểm tra Downed, Spectating, cập nhật keycap khi đổi thiết bị và hồi phục. Một lượt gộp trước đó làm ca Settings dùng chung trạng thái với fixture Lobby, nên ca đó được chạy lại độc lập. [Kết quả giao diện](C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/outbreak-uikit-review/overlays-in-unity/overlays-acceptance.xml) · [Kết quả Settings](C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/outbreak-uikit-review/overlays-in-unity/overlays-calibration.xml)
- Lượt thử dùng host local. Biến thể hộp thoại cho client được kiểm tra bằng nội dung do code hiện hành tạo. Chưa kết nối một client từ xa để kiểm tra giao diện mới.
- [PLAYTEST screenshot] Ảnh sau kết xuất từ Play Mode ở 1920 × 1080 và 3840 × 2160. Ảnh trước của Settings, Downed, Spectating và hộp thoại được đối chiếu với bộ QA ngày 08/12. [Ảnh tổng quan sau khi áp dụng](C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/outbreak-uikit-review/overlays-in-unity/overview.png)
- [PLAYTEST screenshot] Pause được kết xuất lại từ bản trước khi sửa và bản hiện tại. [Trước 1080p](C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/outbreak-uikit-review/overlays-in-unity/before/pause-1080p.png) · [Sau 1080p](C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/outbreak-uikit-review/overlays-in-unity/after/pause-1080p.png) · [Trước 4K](C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/outbreak-uikit-review/overlays-in-unity/before/pause-4k.png) · [Sau 4K](C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/outbreak-uikit-review/overlays-in-unity/after/pause-4k.png)

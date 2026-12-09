# Outbreak Protocol — cập nhật và rà soát giao diện

## Bốn màn đã áp dụng

- **Title** dùng ảnh nền zombie FPS đã duyệt, logo Outbreak Protocol và chỉ dấu Emergency Broadcast. Ba nút hiện có dùng PT Sans Pro Narrow Regular và vệt đỏ theo focus.
- **Play Online** đặt Callsign trên hai cột Host a session và Join a squad. Khung lớn dùng cùng viền kim loại bốn cạnh với HUD súng.
- **Lobby** dùng khung kim loại bốn cạnh, mã phòng và nút Copy ở đầu, danh sách tối đa bốn vị trí cạnh phần Session. Ready, Deploy và Leave vẫn dùng trạng thái phiên hiện có.
- **HUD** dùng PT Sans Pro Regular cho nội dung và Teko cho số chính. Nhiệm vụ chính có tiêu đề san hô và bước đang theo dõi có vệt cam. HP nằm góc trái dưới, hotbar ở giữa dưới với số lượng ở góc phải dưới từng ô. Cụm súng ở góc phải dưới có viền kim loại, hai hàng vũ khí và đạn theo súng đang cầm.

## Phần nên đồng bộ tiếp

| Ưu tiên | UI/HUD | Thay đổi đề xuất |
| --- | --- | --- |
| 1 | Settings, Pause và hộp thoại Leave | Dùng Narrow Regular cho nút và Regular cho mô tả. Dùng chung khung modal kim loại cho Pause và xác nhận. Giữ các nhóm cài đặt, luồng rebind và hành vi xác nhận hiện có. `SettingsPanel.prefab`, `ConfirmDialog.prefab`, `InGameMenuUI.cs` |
| 2 | Loading và Reconnecting | Đồng bộ kiểu chữ, nền tối và độ tương phản của trạng thái. Màn Loading giữ spinner và chữ ở góc cùng tip ở giữa. Màn Reconnecting ưu tiên đồng hồ đếm ngược và lỗi kết nối. `LoadingScreen.prefab`, `LoadingScreen.cs`, `MatchLoadingScreen.cs` |
| 3 | Team Inventory, Missions và tài liệu | Dùng PT Sans Pro Regular cho danh sách và phần mô tả. Lặp màu san hô của nhiệm vụ chính và màu cam cho mục đang theo dõi. Giữ chất liệu giấy riêng của tài liệu trong game. `TeamInventoryUI.cs`, `CampaignHUD.Reader.cs` |
| 4 | Squad HUD, gợi ý tương tác và debrief | Đồng bộ keycap, cỡ chữ, màu cảnh báo và nhãn nút. Dùng viền kim loại cho debrief. Gợi ý giữa màn và chỉ dấu thế giới nên tiếp tục có diện tích nhỏ. `SquadHUD.cs`, `InteractionPromptView.cs`, `CampaignStatusUI.cs` |

Rà soát dựa vào scene, prefab, mã hiển thị và bộ ảnh Play Mode ngày 08/12. Ảnh Controls cho thấy keycap và trạng thái focus còn theo mẫu cũ. Debrief và Reconnecting vẫn dùng thứ bậc chữ riêng. Trang Evidence đã có chất liệu giấy phù hợp, nên ưu tiên đồng bộ cột danh sách và phần điều hướng. [Ảnh rà soát các màn còn lại](C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/outbreak-uikit-review/unity-6000-0/related-screens.png)

## Kiểm tra trong Unity 6000.0.40f1

- Kết xuất từ scene Unity trước và sau thay đổi ở 1920 × 1080 và 3840 × 2160. Ảnh đối chiếu Edit Mode tập trung vào canvas. Ảnh Play Mode của Title, Play Online và Lobby có nền, nút, trạng thái và dữ liệu roster lúc chạy.
- Ảnh Play Mode 1080p và 4K trước đợt sửa được tham chiếu từ [QA menu 08/12](QA-Menu-Story-2026-12-08.md) và [QA HUD 08/12](QA-Pass-PlayMode-2026-12-08.md).
- Play Mode xác nhận mở Play Online, quay lại Title và nút Ready cập nhật ở lobby local. Lượt kiểm tra từ Deploy chạm giới hạn thời gian chuyển cảnh của phiên kiểm định, nên chưa xác nhận đầy đủ bước bàn giao từ Lobby tới Factory.
- Play Mode vào Factory trực tiếp với host local đạt 1/1. Phép thử xác nhận dòng Main quest hiển thị đủ chữ, chuyển Frag/Fire đổi vùng sáng, đổi súng cập nhật đạn và chỉ số nhiễm chuyển đúng trạng thái. Kết xuất từ dữ liệu thật của nhân vật đang chơi ở 1080p và 4K. [Kết quả kiểm tra](C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/outbreak-uikit-review/unity-6000-0/factory-final.xml)
- Unity 6.0 ghi lại cả các đối tượng ánh sáng, renderer và vật liệu khi lưu GameScene. Bản áp dụng chỉ lấy các đối tượng UI đã sửa, giữ lại dữ liệu scene gốc ở ngoài phạm vi đó. `ProjectVersion.txt` và các gói Unity giữ nguyên.
- [Ảnh Play Online và Lobby trong Play Mode](C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/outbreak-uikit-review/unity-6000-0/play-mode/metal-frames.png)
- [HUD Factory 1080p](C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/outbreak-uikit-review/unity-6000-0/play-mode/hud-1080p.png) · [HUD Factory 4K](C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/outbreak-uikit-review/unity-6000-0/play-mode/hud-4k.png)

## Quy tắc áp dụng

- **Universal Dev Kit** ghi lại phạm vi và kiểm tra theo yêu cầu đã duyệt. Hook của ứng dụng không hoạt động trong chat này.
- **Unity Skills** ưu tiên đọc và sửa scene qua Editor. Cổng REST không có listener nên dùng Unity Editor 6000.0.40f1 ở bản sao dự án. Gọi Save Gate trước và sau khi sửa scene và chạy Play Mode.
- **Game UI/UX** dùng canvas tham chiếu 1920 × 1080, neo theo mép và safe area, duy trì focus của menu và các nguồn dữ liệu hiện có cho HUD.
- **Unity C# Scripting** giữ tham chiếu serialized trong scene và tiếp tục cập nhật HUD qua callback của health, inventory, weapon và campaign.
- **Ponytail** tái dùng các component và asset hiện có cho menu, chữ, khung, roster và HUD. Kiểm tra Play Mode bằng fixture triển khai local có sẵn.

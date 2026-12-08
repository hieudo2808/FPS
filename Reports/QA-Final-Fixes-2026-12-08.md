# QA cuối đợt · 08/12/2026

Commit triển khai `2fdedd46d384df1ce2ae32d4ef56cceb189ce5fa`.

## Campaign

- **D2-08.** Reader giấy, probe, Reader gắn với mục tiêu, danh sách Files, Journal và phần ghim kiểm tra quyền đọc FILE_09 từ trạng thái nhận qua mạng. Khi checkpoint về trước bước xác minh kho lưu trữ, Reader đóng và Journal bỏ nội dung đang mở hoặc ghim. Server tiếp tục quyết định việc ghi nhận FILE_09. [CODE `CampaignHUD.Reader.cs:60`, `CampaignHUD.cs:163`, `CampaignHUD.PinnedClue.cs:14`, `TeamInventoryUI.cs:183`, `CampaignTypes.cs:260`]
- **D2-09 / R1-B2.** Radio Log đang mở cập nhật phần nội dung mỗi khi một lời thoại được phát và ghi vào transcript. Giữ transcript khi retry, xóa khi bắt đầu phiên mới. Bài test phát D14 → D22 → D23 qua hàng đợi, chèn cảnh báo trong lúc D14 phát, rồi kiểm thứ tự và việc lưu qua retry. [CODE `CampaignHUD.cs:403`, `CampaignHUD.cs:568`, `TeamInventoryUI.cs:453`]
- **R1-7.** FILE_05 ghi giờ tiếp nhận và vòng tay của P046. FILE_06 ghi riêng mục nhà xác với mã bệnh nhân và mục thang hàng với mã vòng tay. Reader giấy cho đối chiếu hai nguồn và chọn hai câu trả lời. Server kiểm tra đủ hai file và cặp đáp án trước khi cấp quyền gọi thang B2. Checkpoint cũ thiếu FILE_05 có thể ghi nhận lại tại Upper Records. Checkpoint đã hoàn thành mục 13 giữ nguyên kết quả. [CODE `CampaignContentCatalog.asset:133`, `CampaignContentCatalog.asset:2086`, `CampaignHUD.Reader.cs:259`, `CampaignTypes.cs:465`, `CampaignTypes.cs:573`, `CampaignMissionController.cs:825`]
- **D7-08.** `MatchLoadingScreen.background` ở `MainMenu` và `GameScene` trỏ tới sprite Factory nhập từ ảnh 4K có sẵn. Xác nhận hai tham chiếu qua Unity Skills sau khi lưu. Hoãn biển Asylum vì chữ cũ nằm trong albedo của tượng. [SCENE `MainMenu.unity`, `GameScene.unity`]

## Build demo Windows x64

- Build release từ chính working tree đang có thay đổi chưa commit theo quyết định ngày 08/12. SHA `2fdedd46d384df1ce2ae32d4ef56cceb189ce5fa`, build ID `2fdedd46d384-dirty`, phiên bản `0.2.0`, protocol `17`. Các thay đổi chưa commit của lô khác có thể nằm trong player. Cờ `dirty` ghi tình trạng Git tại lúc đóng dấu build và không định danh riêng từng hunk.
- `Builds/QaFinalDemo/build-result.txt` báo `Succeeded` trong 137 giây, 0 lỗi, 23 cảnh báo. Log khi mở cửa sổ xác nhận `development=False`, ID, thời gian UTC `2026-12-08T13:26:48Z` và cùng phiên bản, protocol. Tệp nhận dạng trong `FPS_Data/BuildIdentity.txt`. [CODE `BuildIdentityWriter.cs:18`, `CampaignPeerBuild.cs:17`, `BuildIdentity.cs:17`, `LobbyUI.cs:80`]
- Gói đầy đủ `Builds/QaFinalDemo-2fdedd46d384-dirty-win-x64.zip` (1.164.238.673 byte). SHA-256 `76970d16c33cbb5c37ca113103d4c3a8dbff129a9cbac3643f0fd324b7460138`.
- Menu demo hiển thị `0.2.0 · 2fdedd46d384-dirty · Protocol 17`, khớp log khởi động và `FPS_Data/BuildIdentity.txt`. Lượt đầu dùng `-screen-width 1280 -screen-height 720 -screen-fullscreen 0` và hết thời gian chờ kích thước yêu cầu. Lượt chụp lại dùng cùng tham số, lấy riêng vùng nội dung của cửa sổ bằng Windows Graphics Capture ở kích thước thực tế 1920×1080, rồi đóng player. `SettingsManager.LoadSettings` gọi `ApplyResolution` khi khởi động. Suy luận từ mã và kích thước cửa sổ là cài đặt hiển thị đã ghi đè tham số. Lỗi `NullReferenceException` trong `HighContrast.QueueRefresh` vẫn xuất hiện lúc đóng player. [Ảnh menu Windows](QA-Pass-2026-12-08/final-fixes/windows-demo-menu-1920x1080.png) · [Log chụp cửa sổ](QA-Pass-2026-12-08/final-fixes/windows-demo-window-capture.txt)

## Kiểm chứng và bàn giao

- Unity biên dịch không có dòng `error CS` mới trước khi chạy `FPS.Tests.QaFinal`. Edit Mode **15/15** ở job `ce9c26e8`. Chạy dưới `fps-unity.lock` với Save Gate trước và sau. XML và tóm tắt lưu trong `Reports/QA-Pass-2026-12-08/final-fixes/`. Kiểm nguồn theo gameplay-programmer và netcode-programmer, trình bày theo unity-ui-specialist, kiểm tra theo game-qa-tester và Unity Skills.
- Host NGO loopback chạy Ready → Deploy → LoadingScene → Factory Insertion → Factory Exploring trong Play Unfocused. Harness giữ overlay ở `LoadingScene` để chụp ở hai độ phân giải, sau đó đặt campaign ở Laboratory trước xác minh và mô phỏng squad hai người để Journal chạy theo đồng hồ co-op. Gọi Reader giấy qua `CampaignHUD.OpenPaperFile` cho FILE_09 hiện `Requires: verify the original archive` và không mở tài liệu. Radio Log hiển thị thêm lời của Client trong cùng lần mở Journal. Save Gate trước và sau lượt chụp xác nhận scene sạch. Còn kiểm tra reconnect và các đường đọc trên client thật. [Ghi nhận lượt chụp](QA-Pass-2026-12-08/final-fixes/game-view-capture.txt)
- Còn kiểm thử thủ công host và client cho FILE_09 qua giấy, probe, Journal, ghim và rollback, Radio Log khi có cảnh báo và retry, cùng ba ca thiếu nguồn, sai và đúng ở mục 13. Smoke hai máy dùng cùng ZIP, so SHA-256 và ID, host/join, vào Factory rồi về menu.
- Điều phối viên chạy `verify`. Không có hunk cần giao cho lô khác để triển khai tính năng. Commit triển khai chỉ lấy hunk sprite của mỗi scene. Hai cặp trường TMP do Unity tuần tự hóa lại trong `MainMenu.unity` nằm ngoài commit, cùng với các hunk `GameScene.unity` đã có từ trước.

## Ảnh Game View sau sửa

Theo quyết định ngày 08/12, mục 3.3 dùng ảnh sau sửa. Bảng lưu khung hình Game View ở hai độ phân giải. Hai hàng Radio Log ghi hai thời điểm trong cùng lần mở Journal ở từng độ phân giải. Biển Asylum vẫn được loại khỏi lượt chụp vì chữ cũ nằm trong albedo của tượng.

| Trạng thái | 1920×1080 | 3840×2160 |
| --- | --- | --- |
| Factory đang tải | [Ảnh 1080p](QA-Pass-2026-12-08/final-fixes/factory-gameview-after-1920x1080.png) | [Ảnh 4K](QA-Pass-2026-12-08/final-fixes/factory-gameview-after-3840x2160.png) |
| Menu Editor với `0.2.0 · editor · Protocol 17` | [Ảnh 1080p](QA-Pass-2026-12-08/final-fixes/menu-after-1920x1080.png) | [Ảnh 4K](QA-Pass-2026-12-08/final-fixes/menu-after-3840x2160.png) |
| Reader từ chối mở FILE_09 trước xác minh | [Ảnh 1080p](QA-Pass-2026-12-08/final-fixes/file09-locked-after-1920x1080.png) | [Ảnh 4K](QA-Pass-2026-12-08/final-fixes/file09-locked-after-3840x2160.png) |
| Radio Log sau lời của Mason | [Ảnh 1080p](QA-Pass-2026-12-08/final-fixes/radio-log-first-after-1920x1080.png) | [Ảnh 4K](QA-Pass-2026-12-08/final-fixes/radio-log-first-after-3840x2160.png) |
| Radio Log thêm lời của Client | [Ảnh 1080p](QA-Pass-2026-12-08/final-fixes/radio-log-updated-after-1920x1080.png) | [Ảnh 4K](QA-Pass-2026-12-08/final-fixes/radio-log-updated-after-3840x2160.png) |

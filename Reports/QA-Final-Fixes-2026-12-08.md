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
- Cửa sổ bản Windows đã khởi chạy một lần. Log ghi đúng build ID. Cửa sổ bị che tại thời điểm lấy ảnh nên chưa có bằng chứng hình ảnh từ player. Log cũng ghi `NullReferenceException` trong `HighContrast.QueueRefresh` khi `InputManager.OnDestroy` chạy lúc đóng player. Callback này không thuộc phần thay đổi của lô. [OUTPUT `windows-demo-startup.txt`, `Builds/QaFinalDemo-launch.log`]

## Kiểm chứng và bàn giao

- Unity biên dịch không có dòng `error CS` mới trước khi chạy `FPS.Tests.QaFinal`. Edit Mode **15/15** ở job `ce9c26e8`. Chạy dưới `fps-unity.lock` với Save Gate trước và sau. XML và tóm tắt lưu trong `Reports/QA-Pass-2026-12-08/final-fixes/`. Kiểm nguồn theo gameplay-programmer và netcode-programmer, trình bày theo unity-ui-specialist, kiểm tra theo game-qa-tester và Unity Skills.
- Play Mode hiển thị ảnh Factory cùng “Loading…” và “Waiting for squad…” ở 1920×1080 và 3840×2160. Chụp canvas runtime ngoài màn hình bằng cách đặt các trạng thái tải, đổi về sprite gốc để chụp ảnh trước sửa và xác nhận overlay ẩn sau bước cuối. Menu Editor hiển thị `0.2.0 · editor · Protocol 17`. Còn kiểm tra reconnect, luồng Deploy thật, và ảnh Game View của Reader, Journal và menu ở hai độ phân giải. [PLAYTEST `loading-capture.txt`, `loading-before-*.png`, `loading-after-*.png`, `waiting-after-*.png`]
- Còn kiểm thử thủ công host và client cho FILE_09 qua giấy, probe, Journal, ghim và rollback, Radio Log khi có cảnh báo và retry, cùng ba ca thiếu nguồn, sai và đúng ở mục 13. Smoke hai máy dùng cùng ZIP, so SHA-256 và ID, host/join, vào Factory rồi về menu.
- Điều phối viên chạy `verify`. Không có hunk cần giao cho lô khác để triển khai tính năng. Commit triển khai chỉ lấy hunk sprite của mỗi scene. Hai cặp trường TMP do Unity tuần tự hóa lại trong `MainMenu.unity` nằm ngoài commit, cùng với các hunk `GameScene.unity` đã có từ trước.

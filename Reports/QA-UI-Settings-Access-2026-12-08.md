# QA Settings và Accessibility · Lô D

## Phạm vi

- Graphics có Resolution, Window mode, Quality, Field of view và Brightness. Lựa chọn hiển thị được xem trước ngay và chỉ ghi vào PlayerPrefs khi chọn Keep. Revert, Esc và hết 10 giây đều khôi phục cấu hình trước. Thiết lập cũ chuyển từ Fullscreen sang Window mode. Bản Standalone đặt mặc định Medium, Borderless và độ phân giải màn hình. [SettingsUI.Display.cs](../Assets/FPS/Features/UI/Runtime/SettingsUI.Display.cs), [SettingsManager.cs](../Assets/FPS/Features/UI/Runtime/SettingsManager.cs), [QualitySettings.asset](../ProjectSettings/QualitySettings.asset)
- FOV là góc dọc 50–90°, mặc định 60°. Weapon lấy FOV người chơi làm mốc cho hip và ADS, giữ tỷ lệ ADS đã author trên mốc 60°. Brightness dùng post-exposure của Post Processing Stack trên camera đang hoạt động. [Weapon.cs](../Assets/FPS/Features/Weapons/Runtime/Weapon.cs), [BrightnessApplier.cs](../Assets/FPS/Features/UI/Runtime/BrightnessApplier.cs)
- Accessibility thêm Reduce motion, High contrast và HUD opacity. High contrast dùng màu sáng cho chữ phụ trên plate, preset viền của font và viền tối trên ba marker điểm đến đã author. Reduce motion lưu lựa chọn và áp dụng `MotionScale` vào head bob, damage kick, cosmetic recoil pop và blast shake. [HighContrast.cs](../Assets/FPS/Features/UI/Runtime/HighContrast.cs), [SettingsManager.cs](../Assets/FPS/Features/UI/Runtime/SettingsManager.cs)
- Controls đổi riêng bốn hướng Move, Jump, Sprint, Crouch, Read key data, Inspect và Track. Xung đột giữ binding cũ. Read key data và Jump được phép dùng chung phím. Guide và Journal dùng action asset của InputManager. Suy luận từ mã của commit c3656e59, Crouch hiện tự vào danh sách nhờ có binding. Repo hiện chưa có logic đổi tư thế cúi. [InputManager.cs](../Assets/FPS/Features/Input/Runtime/InputManager.cs), [ControlsGuide.cs](../Assets/FPS/Features/UI/Runtime/ControlsGuide.cs)
- Focus quay lại nút mở Play online và Settings, nút đổi phím, dropdown và trình xác nhận khi đóng. Màn chơi đã dùng UiStateStack để giữ focus khi xếp popup. [FocusMemory.cs](../Assets/FPS/Features/UI/Runtime/FocusMemory.cs), [LobbyUI.cs](../Assets/FPS/Features/UI/Runtime/LobbyUI.cs), [WaitingRoomUI.cs](../Assets/FPS/Features/UI/Runtime/WaitingRoomUI.cs), [ConfirmDialogView.cs](../Assets/FPS/Features/UI/Runtime/ConfirmDialogView.cs)

## Kiểm chứng trước lượt hoàn tất

- Dev Kit verify trả mã 1 vì hai mục kiểm tra thủ công 3.2 và 3.3 còn mở. Runner namespace không xác nhận XML trước timeout. Tệp XML Unity lưu sau đó chứa kết quả bên dưới.
- Compile dưới fps-unity.lock, không có lỗi C# mới. Edit Mode FPS.Tests qua Unity 6000.5.6f1 kết thúc lúc 07:24:21 UTC với 650/651 đạt, riêng SettingsAccess 12/12. Ca lỗi ngoài lô là FPS.Tests.AudioContentTests.EveryEventHasClipsAndEveryClipFolderHasASourceNote do thiếu Assets/FPS/Features/Audio/Content/Weapons/SOURCE.md. Git status lúc nhận lô đã ghi nhận tệp nguồn audio bị xóa. Kết quả lấy từ Unity TestResults.xml.

- Bộ Edit Mode của lô D kiểm tra mặc định và migration, giới hạn giá trị, countdown, độ phân giải, override từng hướng, kiểm tra trùng phím và focus dự phòng. Lượt kiểm tra nền dùng namespace FPS.Tests và đối chiếu kết quả XML theo từng bộ của lô. Dev Kit giữ cấu hình đã duyệt. [SettingsAccessTests.cs](../Assets/Tests/SettingsAccess/Editor/SettingsAccessTests.cs), [checks.json](../openspec/changes/qa-ui-settings-access/checks.json)
- Đã author và lưu SettingsPanel.prefab qua Unity Editor. Kiểm tra các file ID xác nhận giữ 887 đối tượng đã có và thêm 526 đối tượng, gồm control, thành phần và template của dropdown. Script authoring và chụp tạm đã xóa sau khi dùng. Save Gate xác nhận GameScene sạch ở cuối lượt Play Unfocused.
- Đã xem ảnh dựng riêng của bốn tab ở 1920×1080 và 3840×2160. Ảnh dùng giá trị preview để kiểm tra bố cục. Lượt Play Unfocused cho thấy header nhưng thao tác chuyển canvas để chụp làm cảnh nền che các control. Tám ảnh đó đã bị bỏ. [Ảnh bố cục prefab](QA-Settings-Access-Captures/)
- Kiểm tra thủ công còn lại gồm lần chạy đầu Standalone với PlayerPrefs trống và có sẵn Low, host + client với thay đổi FOV/ADS sau nạp đạn, giảm chuyển động, High contrast và Brightness trong trận, đổi Move forward, đổi Read key data, giữ và hoàn tác display, focus bàn phím và ảnh HUD High contrast ở 1080p/4K.
- Quy trình áp dụng gồm Universal Dev Kit, Unity Skills và Save Gate; dùng lại theme và prefab theo Unity UI Specialist; giữ binding ID và JSON override theo Unity Input System; kiểm tra migration theo Save Systems; dùng Edit Mode theo Game QA Tester.

## Tích hợp Reduce motion

- Commit `90805337` áp dụng tùy chọn vào bốn nguồn chuyển động của camera. Head bob khôi phục vị trí nghỉ, damage kick giảm cả pitch/yaw và roll, recoil chỉ giảm xung camera `pop`, blast shake giảm độ lệch vị trí. Phần tách camera recoil dùng khi ngắm vẫn được tính. [MouseMovement.cs](../Assets/FPS/Features/Characters/Player/Runtime/MouseMovement.cs#L325), [RecoilController.cs](../Assets/FPS/Features/Weapons/Runtime/RecoilController.cs#L67), [SurvivalPresentation.cs](../Assets/FPS/Features/Survival/Runtime/SurvivalPresentation.cs#L166)
- Commit `a447d3cb` đã nối phím Read key data với Reader. Phím mới cập nhật gợi ý, chọn hàng đang focus hoặc ghim dữ liệu mà squad đã ghi nhận. InputManager chặn Jump cùng khung hình khi Reader nhận phím chung. [CampaignHUD.Reader.cs](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.Reader.cs)

## Kiểm chứng lượt hoàn tất

- Save Gate trước lúc chụp xác nhận `GameScene` đã lưu và `isDirty=false`. Lượt compile đầu dưới `fps-unity.lock` bị chặn bởi `CS1739` tại `CampaignCheckpoint.cs:117`, trong thay đổi Retire của lô khác. Lô đó đã đổi sang `File.Replace` hoặc `File.Move` hai tham số. `Logs/Editor.log` ghi Unity hoàn tất script compilation ở dòng 176528 và tạo `FPS.dll` lúc 08:09:38 UTC sau khi sửa. Sau reload, Editor vẫn mở nhưng REST `127.0.0.1:8091` từ chối kết nối, nên lần thử chụp tiếp theo dừng trước khi vào Play Mode.
- Lượt Edit Mode `FPS.Tests` dừng ở bước chờ REST trước `test_run`. Kết quả 650/651 ở trên thuộc lượt trước khi áp dụng Reduce motion.
- `devkit.py verify --task qa-ui-settings-access --allow-dirty` trả mã **1** dưới Unity lock vì 3.2 và 3.3 còn mở. Dev Kit dừng trước khi chạy lệnh kiểm tra trong `checks.json`.
- Mục **3.2** còn mở. Cần chạy host và một client từ cùng bản build, mở Settings trong trận trên từng máy, đặt FOV 75° và kiểm tra sau ADS/nạp đạn, bật Reduce motion và kiểm tra head bob, damage kick, cosmetic recoil pop và blast shake. Đặt Brightness +0.5, bật High contrast, kiểm tra HUD, đổi Move forward sang Up Arrow và xác nhận W ngừng di chuyển tới, gợi ý mở màn và Journal hiển thị phím mới. Đổi Read key data sang E, mở giấy có Key Data và kiểm tra E ghim dữ liệu. Thử Keep và Revert, timeout 10 giây và focus về nút mở khi đóng Settings.
- Mục **3.3** còn mở. Trong Play Mode, chụp Game View ở 1920×1080 và 3840×2160 cho Audio, Graphics, Controls, Accessibility và HUD bật High contrast. Lưu 10 ảnh vào `Reports/QA-Pass-2026-12-08/settings-access/`. Người dùng đã miễn ảnh trước thay đổi. Tám ảnh preview prefab ở mục trên chỉ ghi bố cục của prefab.
- Standalone first launch còn mở. Dùng Unity Build Profiles để build Windows x64 với MainMenu, LobbyScene và GameScene, xuất ra thư mục mới dưới `Builds/`. Nếu build xong trong 10 phút dưới khóa, chạy `FPS.exe` bằng tài khoản Windows thử nghiệm mới để có PlayerPrefs trống. Ở **Settings → Graphics**, kiểm tra Medium, Borderless, FOV 60°, Brightness +0.0 và độ phân giải bằng màn hình. Chọn Low, thoát game bình thường rồi mở lại bằng cùng tài khoản. Graphics phải giữ Low.
- Không có hunk cần chuyển tiếp. Quy trình lượt này dùng Universal Dev Kit, Unity UI Specialist, Unity Skills, Save Gate và Game QA Tester. Kiểm tra Git xác nhận commit Reduce motion chỉ chứa các hunk thuộc lô D.

## Kiểm tra lại kết nối Editor ngày 08/12/2026

- Unity Skills tại `127.0.0.1:8091` từ chối kết nối từ 08:40 đến 08:55 UTC. Đã kiểm tra `/health` mỗi 30 giây trong 15 phút. Editor của dự án vẫn mở. Mục 3.3 còn đủ 10 ảnh Game View cần chụp và 3.2 còn kiểm host + client. Người dùng đã miễn ảnh trước thay đổi.
- Biên dịch C# ngoài Editor bằng Roslyn của Unity 6000.5.6f1 với response file của Bee. `FPS`, `FPS.SettingsAccess.Tests.Editor` và helper chụp ảnh tạm đều trả mã 0. Không có lượt Edit Mode mới. Số liệu 650/651 toàn bộ và 12/12 Settings Access thuộc lượt trước.
- `devkit.py verify --task qa-ui-settings-access --allow-dirty` trả mã **1** dưới `fps-unity.lock`. Dev Kit dừng tại mục 3.2 và 3.3 còn mở, trước khi gọi Unity.

### Kiểm tra lần đầu trên Standalone

1. Trong Unity chọn **File → Build Profiles → Windows → Build**. Dùng Windows x64, giữ ba scene đang bật theo thứ tự MainMenu, LobbyScene, GameScene. Xuất ra một thư mục mới, ví dụ `Builds/SettingsFirstLaunch/`. [Danh sách scene](../ProjectSettings/EditorBuildSettings.asset)
2. Dùng một tài khoản Windows thử nghiệm chưa từng chạy FPS. Mở `Builds/SettingsFirstLaunch/Outbreak Protocol.exe`. Vào **Settings → Graphics** và kiểm tra **Quality = Medium**, **Window mode = Borderless**, **Resolution = độ phân giải desktop**, **Field of view = 60°**, **Brightness = +0.0**.
3. Đổi **Quality** thành **Low** và thoát qua menu. Mở lại game bằng cùng tài khoản, vào **Settings → Graphics** và xác nhận **Low** vẫn được giữ.

## Ảnh Game View sau khi REST hoạt động lại

Host vào Factory Exploring trong Play Unfocused. Sau lần đầu đọc được buffer đen, helper gọi bộ render Game View và lưu PNG đúng kích thước. Đã sửa chiều dọc của dữ liệu đọc từ framebuffer, giữ nguyên pixel và độ phân giải. Đã đối chiếu trực quan đủ 10 ảnh, hoàn tất mục 3.3.

| Trạng thái | 1920×1080 | 3840×2160 |
| --- | --- | --- |
| Audio | [Ảnh 1920×1080](QA-Pass-2026-12-08/settings-access/audio-1920x1080.png) | [Ảnh 3840×2160](QA-Pass-2026-12-08/settings-access/audio-3840x2160.png) |
| Graphics | [Ảnh 1920×1080](QA-Pass-2026-12-08/settings-access/graphics-1920x1080.png) | [Ảnh 3840×2160](QA-Pass-2026-12-08/settings-access/graphics-3840x2160.png) |
| Controls | [Ảnh 1920×1080](QA-Pass-2026-12-08/settings-access/controls-1920x1080.png) | [Ảnh 3840×2160](QA-Pass-2026-12-08/settings-access/controls-3840x2160.png) |
| Accessibility | [Ảnh 1920×1080](QA-Pass-2026-12-08/settings-access/accessibility-1920x1080.png) | [Ảnh 3840×2160](QA-Pass-2026-12-08/settings-access/accessibility-3840x2160.png) |
| HUD bật High contrast | [Ảnh 1920×1080](QA-Pass-2026-12-08/settings-access/hud-high-contrast-1920x1080.png) | [Ảnh 3840×2160](QA-Pass-2026-12-08/settings-access/hud-high-contrast-3840x2160.png) |

- Ảnh Graphics 4K vẫn hiện giá trị Resolution đã lưu là 1920×1080. Kích thước ảnh lấy từ Game View. Bốn ảnh Settings 1080p ghi nhận phụ đề Mason bị cắt ở mép phải khi menu mở. Ảnh HUD sau Resume hiện đủ phụ đề.
- Log `[Settings Access Live]` xác nhận host đổi FOV lên 75°, bật High contrast, dùng Brightness +0.5 và bật Reduce motion để kiểm damage kick và head bob. Mục 3.2 còn mở cho lượt host + client cùng bản hiện tại, đổi phím di chuyển và các thao tác ADS, nạp đạn, recoil pop, blast shake. Bản peer Development hiện có được build trước khi Settings Access và Reduce motion được tích hợp. [Mã Reduce motion](../Assets/FPS/Features/UI/Runtime/SettingsManager.cs)
- Compile helper và lần dọn helper đều có 0 lỗi C# mới. Save Gate trước và sau ghi `GameScene isDirty=false`. Trong lượt Edit Mode namespace `FPS.Tests` của Campaign, job `7ed15a67` đạt 657/662 toàn bộ và 12/12 Settings Access.

Sau commit ảnh, `devkit.py verify --task qa-ui-settings-access --allow-dirty` trả mã **1** dưới khóa Unity. Checklist chỉ còn mục 3.2. [Tổng hợp verify](QA-Pass-PlayMode-2026-12-08.md#kết-quả-verify-sau-khi-rest-hoạt-động-lại)

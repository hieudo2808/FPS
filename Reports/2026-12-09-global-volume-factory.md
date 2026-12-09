# Hậu kỳ camera FPS trong Factory

Trước thay đổi, prefab `MenuBackdrop` đã có `PostProcessVolume` toàn cục trên layer Default. `BrightnessApplier` tạo thêm `Player Exposure` lúc chạy khi thanh Brightness khác mức mặc định. Scene `GameScene` chưa có volume hậu kỳ dành riêng cho camera góc nhìn người chơi. [MenuBackdrop.prefab](../Assets/FPS/Features/UI/Content/MenuBackdrop/MenuBackdrop.prefab:315) · [BrightnessApplier.cs](../Assets/FPS/Features/UI/Runtime/BrightnessApplier.cs:45)

Trong `GameScene`, mở `Global Volume - Factory Gameplay` ở gốc Hierarchy. Component `PostProcessVolume` có `Is Global` bật, Weight 1 và Priority 0. Profile dùng layer `GameplayPostFX`. Camera góc nhìn của Brimstone, Clove, Gekko và Sage có `PostProcessLayer` đọc layer đó. [GameScene.unity](../Assets/FPS/Scenes/GameScene.unity:1027190) · [FactoryGameplayPostProfile.asset](../Assets/FPS/Features/World/Content/ExperimentFacility/Data/FactoryGameplayPostProfile.asset)

| Hiệu ứng | Thiết lập |
| --- | --- |
| Color Grading HDR | Tonemapper Neutral, Saturation −12, Contrast +8, Temperature −6 |
| Bloom | Intensity 0,35, Threshold 1,2 |
| Vignette | Intensity 0,15, Smoothness 0,65 |
| Grain | Intensity 0,08, mặc định tắt |

`Post Exposure` để trống trong profile để thanh Brightness tiếp tục điều khiển exposure. Camera súng giữ lượt render riêng. Profile dùng các hiệu ứng được liệt kê trong bảng.

## Kiểm chứng trong game

- Play Mode trên Unity **6000.0.40f1** đạt **1/1**. Host cục bộ vào Factory với Brimstone tới trạng thái có thể chiến đấu. Bài thử đọc các thông số đã trộn từ stack đang render, sau đó tăng Brightness lên `+0,3` và đặt lại `0`. Exposure đổi theo thanh Brightness và giá trị grading vẫn giữ nguyên. [Kết quả NUnit](C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/outbreak-uikit-review/factory-global-volume/factory-postfx-playmode.xml)
- Ảnh trước và sau chụp cùng vị trí trong Factory với Brightness ở `0`. Bên trái là trước khi bật, bên phải là profile mới. [Ảnh đối chiếu](C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/outbreak-uikit-review/factory-global-volume/factory-postfx-comparison.png) · [Trước 1080p](C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/outbreak-uikit-review/factory-global-volume/factory-postfx-before-1080p.png) · [Sau 1080p](C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/outbreak-uikit-review/factory-global-volume/factory-postfx-after-1080p.png) · [Trước 4K](C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/outbreak-uikit-review/factory-global-volume/factory-postfx-before-4k.png) · [Sau 4K](C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/outbreak-uikit-review/factory-global-volume/factory-postfx-after-4k.png)
- Bài thử đọc tham chiếu BodyCam và WeaponCam của cả bốn prefab. Lượt chạy trong game dùng host cục bộ. Chưa chạy ở một client mạng riêng.

## Hướng dẫn đã áp dụng

Universal Dev Kit ghi nhận Fast Track theo bộ giá trị đã yêu cầu. Unity Skills kiểm tra kết nối REST, sau đó dùng bản sao dự án với đúng phiên bản Unity khi REST không hoạt động. Save Gate trước và sau ghi nhận `GameScene` sạch, còn lượt Play Mode ghi nhận scene kiểm thử sạch. Unity C# Scripting được dùng cho tiện ích tạo asset và kiểm chứng trong bản sao. Ponytail tái sử dụng profile của PPv2 và cơ chế Brightness hiện có. [Nhật ký tạo asset trong Unity](C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/outbreak-uikit-review/factory-global-volume/factory-postfx-authoring.log)

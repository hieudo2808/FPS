# Hậu kỳ camera FPS trong Factory

## Preset đang dùng

**Phim 35 mm** là preset đã duyệt cho Factory. Profile dùng HDR ACES, Saturation −24, Contrast +7, Temperature +11 và Tint +4. Bloom có Intensity 0,42 và Threshold 1,12. Vignette có Intensity 0,20 và Smoothness 0,67. Grain đơn sắc bật với Intensity 0,22 và Size 1,22. Các giá trị Lift, Gamma và Gain lấy từ bản thử đã duyệt. Thanh Brightness tiếp tục điều khiển `Post Exposure`. [Profile Factory](../Assets/FPS/Features/World/Content/ExperimentFacility/Data/FactoryGameplayPostProfile.asset) · [Bản Phim 35 mm đã duyệt](C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/outbreak-uikit-review/factory-filter-options/factory-look-02-film-35mm-4k.png)

Play Mode trên Unity **6000.0.40f1** đạt **1/1** với profile đã lưu. Bài thử vào Factory bằng host cục bộ, đọc các giá trị thực tế từ stack của camera và xác nhận Brightness có thể đổi sang `+0,3` rồi trả về `0`. Save Gate ghi nhận scene kiểm thử sạch trước và sau lượt chạy. Universal Dev Kit dùng Fast Track cho đúng preset đã duyệt. Unity Skills kiểm chứng trong bản sao và Ponytail giới hạn thay đổi vào profile có sẵn. [Ảnh sau 1080p](C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/outbreak-uikit-review/factory-film-35mm-applied/factory-film-35mm-applied-1080p.png) · [Ảnh sau 4K](C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/outbreak-uikit-review/factory-film-35mm-applied/factory-film-35mm-applied-4k.png) · [NUnit](C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/outbreak-uikit-review/factory-film-35mm-applied/factory-film-35mm.xml)

## Cấu hình Global Volume ban đầu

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

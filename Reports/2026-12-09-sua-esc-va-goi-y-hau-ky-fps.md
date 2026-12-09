# Sửa phím Esc và gợi ý hậu kỳ trong màn chơi

## Điều hướng Esc

Commit `4a780632` đổi nhãn Title và hiệu ứng bấm. Luồng Esc có sẵn của Title và Pause chỉ đọc action `Pause` của `InputManager`. Scene Title chứa `Core_InputManager`, nên nếu mở thẳng scene gameplay hoặc action map tắt, menu có thể mất phím quay lại. [MainMenu.unity](../Assets/FPS/Scenes/MainMenu.unity:4562) · [FPSInputActions.inputactions](../Assets/Resources/FPSInputActions.inputactions:277)

Các màn hình đã có thao tác quay lại giờ cùng đọc phím Esc từ bàn phím và vẫn nhận action `Pause`. `UiStateStack` tiếp tục xử lý từng màn hình một, còn Settings giữ quyền xử lý Esc của hộp thoại con và thao tác đổi phím. [InputManager.cs](../Assets/FPS/Features/Input/Runtime/InputManager.cs:317) · [InGameMenuUI.cs](../Assets/FPS/Features/UI/Runtime/InGameMenuUI.cs:86) · [UiStateStack.cs](../Assets/FPS/Features/UI/Runtime/UiStateStack.cs:91)

Unity 6000.0.40f1 đạt 2/2 bài Play Mode dùng sự kiện bàn phím của Input System. Trên scene Title thật, Esc đóng Play Online và Settings, trả focus về nút mở và vẫn hoạt động khi tắt action map. Lần bấm đầu khi đang đổi phím chỉ hủy thao tác đổi phím. Bài thử Pause chạy thành phần menu trong môi trường thiếu `InputManager`, xác nhận mỗi lần nhấn tiến đúng một bước từ Settings hoặc hộp thoại rời trận về Pause, rồi từ Pause về gameplay. Phiên chơi mạng và phím vật lý chưa được chạy thử trực tiếp. [Kết quả Play Mode](C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/outbreak-uikit-review/escape-back-verification/escape-back-after.xml)

Universal Dev Kit ghi nhận Fast Track. Unity Skills và Unity C# Scripting được áp dụng qua bản sao vì Editor chính chưa có kết nối REST. Save Gate trước và sau ghi nhận scene kiểm thử sạch. Unity Input System, Game UI/UX và Ponytail được áp dụng khi dùng lại action `Pause` cùng cơ chế back hiện có.

## Bộ lọc đề xuất cho camera FPS

Dự án chạy Built-in Render Pipeline, có Post Processing Stack v2 phiên bản 3.5.4. Điểm đặt bộ lọc là camera người chơi được gắn tag `MainCamera`, tương ứng `BodyCam`. Camera súng render riêng. [GraphicsSettings.asset](../ProjectSettings/GraphicsSettings.asset:49) · [Packages/manifest.json](../Packages/manifest.json:13) · [MouseMovement.cs](../Assets/FPS/Features/Characters/Player/Runtime/MouseMovement.cs:17)

| Hiệu ứng | Giá trị khởi đầu | Mục đích |
| --- | --- | --- |
| Color Grading HDR | Tonemapper Neutral, Saturation −12, Contrast +8, Temperature −6 | Không khí lạnh nhẹ, vật liệu và màu da giữ độ tự nhiên. |
| Bloom | Intensity 0,35, Threshold 1,2 | Đèn mạnh và đèn pin có quầng nhẹ, phần nền tối vẫn dễ đọc. |
| Vignette | Intensity 0,15, Smoothness 0,65 | Viền dịu, vùng tâm ngắm giữ đủ sáng. |
| Grain | Tùy chọn, Intensity 0,08 | Thêm một lớp hạt nhẹ khi muốn chất liệu hình ảnh thô hơn. |

Đặt một `Post-process Volume` toàn cục cho gameplay trên layer riêng. Gắn `Post-process Layer` lên BodyCam và đưa layer đó vào `Volume Layer`. Để ô override `Post Exposure` của profile này trống để thanh Brightness tiếp tục quản lý exposure qua volume ưu tiên 100. Bắt đầu với Motion Blur và Chromatic Aberration tắt để giữ hình rõ khi quay chuột. Các thông số trên là giá trị thử, chưa được áp dụng vào scene hoặc camera. [BrightnessApplier.cs](../Assets/FPS/Features/UI/Runtime/BrightnessApplier.cs:31)

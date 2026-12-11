# Sửa lỗi hai nút cùng sáng đỏ trên menu Title

Khi đóng cửa sổ con, Unity đưa focus về nút đã mở cửa sổ đó. Trước đây, nút dưới con trỏ có thể sáng đỏ cùng lúc vì `SurvivalMenuItem` xử lý rê chuột và focus riêng. Ba nút Title giờ cùng dùng lựa chọn của `EventSystem`. Khi rê sang nút khác, lớp đỏ của nút cũ tắt ngay và nút mới bắt đầu fade. [LobbyUI.cs](../Assets/FPS/Features/UI/Runtime/LobbyUI.cs) · [SurvivalMenuItem.cs](../Assets/FPS/Features/UI/Runtime/SurvivalMenuItem.cs)

## Kiểm chứng

- Play Mode trên Unity 6000.0.40f1 mở scene `MainMenu` và phát sự kiện UI của Unity. Bản cũ tái hiện lỗi sau khi đóng Settings và rê sang Play Online, với alpha của cả hai nút bằng `1.00`. Bản sửa đạt 1/1. Sau khi đóng Settings và rê sang Play Online, alpha lần lượt là `1.00` cho Play Online và `0.00` cho Settings. Sau khi đóng Play Online và rê sang Settings, kết quả đảo lại. Bài thử cũng xác nhận nút cũ tắt ngay và sự kiện điều hướng xuống chọn Quit khi con trỏ vẫn ở Settings. [NUnit trước sửa](C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/outbreak-uikit-review/title-focus-fix/title-focus-before.xml) · [NUnit sau sửa](C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/outbreak-uikit-review/title-focus-fix/title-focus-after.xml)
- Ảnh chụp scene trong Play Mode cho thấy bản cũ có hai nút đỏ và bản sửa chỉ có Play Online sáng sau khi rê chuột. [Trước 1080p](C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/outbreak-uikit-review/title-focus-fix/title-focus-before-1080p.png) · [Sau 1080p](C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/outbreak-uikit-review/title-focus-fix/title-focus-after-1080p.png) · [Trước 4K](C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/outbreak-uikit-review/title-focus-fix/title-focus-before-4k.png) · [Sau 4K](C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/outbreak-uikit-review/title-focus-fix/title-focus-after-4k.png)
- Bài thử dùng sự kiện điều hướng UI. Chuột, bàn phím và tay cầm vật lý chưa được thử trực tiếp.

## Hướng dẫn đã áp dụng

- **Universal Dev Kit** ghi nhận Fast Track cho lỗi rủi ro thấp và phê duyệt qua CLI.
- **Unity Skills** kiểm tra kết nối REST của Editor. Vì REST không phản hồi, bài thử chạy trong bản sao với đúng phiên bản Unity. Save Gate trước và sau chạy thử đều ghi nhận scene kiểm thử sạch.
- **Game UI/UX và Ponytail** dùng chung `EventSystem` và `FocusMemory` cho hover và điều hướng trên ba nút Title, đồng thời tái sử dụng hiệu ứng chữ nhật đã duyệt.

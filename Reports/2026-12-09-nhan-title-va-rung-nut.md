# Nhãn Title và hiệu ứng rung nút

Title hiển thị **Load Game**, **Setting** và **Quit** theo mockup đã duyệt. **Load Game** mở cửa sổ Play Online hiện có. Nhãn được cập nhật cả trong scene và công cụ dựng UI để lần dựng lại tiếp tục dùng đúng chữ hoa và chữ thường. [MainMenu.unity](../Assets/FPS/Scenes/MainMenu.unity) · [TacticalUiWorkshop.Outbreak.cs](../Assets/FPS/Features/UI/Editor/TacticalUiWorkshop.Outbreak.cs)

Các nút dùng hiệu ứng fade của `SurvivalMenuItem` ở Title, Play Online, Lobby, Settings, Pause và hộp thoại xác nhận nhận cùng hiệu ứng rung ngang 0,16 giây. Hiệu ứng bắt đầu khi nhấn chuột chính hoặc gửi sự kiện Submit. Phần hình và chữ dịch chuyển bên trong nút. Nút trở về vị trí cũ khi rung xong hoặc khi menu đóng. Tùy chọn **Reduce motion** tắt hiệu ứng. [SurvivalMenuItem.cs](../Assets/FPS/Features/UI/Runtime/SurvivalMenuItem.cs)

## Kiểm chứng

- Play Mode trên Unity **6000.0.40f1** đạt **2/2**. Bài thử xác nhận đúng ba nhãn, độ dịch ngang ban đầu 5 đơn vị canvas, vị trí khung nhận bấm, việc bấm liên tiếp, nút bị vô hiệu hóa, Reduce motion và hiệu ứng trở về vị trí cũ ở `Time.timeScale = 0`. Bài thử cũng xác nhận Load Game mở Play Online ngay, Submit chuyển tab Settings và Title vẫn chỉ có một nút sáng đỏ sau khi đóng cửa sổ con rồi rê chuột. [Kết quả NUnit](C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/outbreak-uikit-review/title-button-shake-in-unity/title-button-shake-verified.xml)
- Ảnh trước sửa lấy từ lần kiểm chứng ngay trước bản này trên cùng scene Title. Ảnh trong lúc bấm ghi lại khung đầu của hiệu ứng. [Trước 1080p](C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/outbreak-uikit-review/title-button-shake-in-unity/title-button-shake-before-1080p.png) · [Sau 1080p](C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/outbreak-uikit-review/title-button-shake-in-unity/title-button-shake-after-1080p.png) · [Lúc bấm 1080p](C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/outbreak-uikit-review/title-button-shake-in-unity/title-button-shake-pressed-1080p.png)
- Ảnh 4K từ cùng bố cục. [Trước 4K](C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/outbreak-uikit-review/title-button-shake-in-unity/title-button-shake-before-4k.png) · [Sau 4K](C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/outbreak-uikit-review/title-button-shake-in-unity/title-button-shake-after-4k.png) · [Lúc bấm 4K](C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/outbreak-uikit-review/title-button-shake-in-unity/title-button-shake-pressed-4k.png)
- Phạm vi Play Mode là Title, Play Online và Settings. Các nút Lobby, Pause và hộp thoại được rà tham chiếu scene và prefab. Chưa thử bằng tay cầm vật lý.

## Hướng dẫn đã áp dụng

- **Universal Dev Kit** ghi phạm vi Fast Track và mockup. Người dùng duyệt trong chat. Do hook của app chưa hoạt động, trạng thái phê duyệt được ghi qua CLI Fast Track.
- **Unity Skills và Unity C# Scripting** kiểm tra trên bản sao với đúng phiên bản Unity vì REST của Editor hiện tại chưa mở. Save Gate trước và sau lượt Play Mode ghi nhận scene kiểm thử sạch.
- **Game UI/UX, Game Feel và Ponytail** tái sử dụng thành phần fade và tùy chọn Reduce motion, giữ hiệu ứng ngắn và trả artwork về vị trí ban đầu.

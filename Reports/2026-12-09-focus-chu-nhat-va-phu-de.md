# Focus chữ nhật và vị trí phụ đề

- **Focus menu.** Dùng lại bề mặt chữ nhật `Survival/Curated/Controls/MenuFocus.png` làm nguồn texture. Title dùng bản đỏ. Play Online và Lobby dùng bản cam. Hai sprite giữ GUID, nên các nút trong scene tự nhận hình mới qua tham chiếu hiện có. Các bản duyệt Settings, Pause và hộp thoại rời phòng dùng cùng nền focus cam.
- **Phụ đề.** Sau lần chuyển hotbar, đáy vùng phụ đề đã nằm cao hơn đỉnh khay 20 đơn vị canvas ở bố cục rộng. Bản này dành thêm 34 đơn vị cho dòng trạng thái dùng vật phẩm, đặt đáy phụ đề ở 190 đơn vị tính từ đáy canvas. Bố cục hẹp vẫn treo phụ đề dưới bảng nhiệm vụ. [CODE Assets/FPS/Features/UI/Runtime/HudLayout.cs]

## Kiểm tra

- Play Mode trên Unity 6000.0.40f1 đạt **2/2**. Mở Title, Play Online và Lobby, xác nhận các nút dùng sprite chữ nhật 656 × 184 và Ready hoạt động trên host local. [Ảnh menu trước](C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/outbreak-uikit-review/unity-6000-0/play-mode/metal-frames.png) · [Ảnh menu sau](C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/outbreak-uikit-review/rectangular-focus/unity-overview.png)
- Trong Factory, bài thử hiển thị đồng thời phụ đề và dòng `Self: Medkit`. Khoảng cách giữa đáy vùng phụ đề và đỉnh dòng dùng vật phẩm đo được 34,8 px ở 1080p và 69,6 px ở 4K. [PLAYTEST screenshot 1080p](C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/outbreak-uikit-review/rectangular-focus/dialogue-1080p.png) · [4K](C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/outbreak-uikit-review/rectangular-focus/dialogue-4k.png)
- Xuất lại mockup 1080p và 4K, kiểm tra focus ban đầu của tab Controls, nút Resume và nút Cancel. [Bộ mockup để duyệt](C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/outbreak-uikit-review/overlays-review/index.html)

## Hướng dẫn đã áp dụng

- **Universal Dev Kit** ghi phạm vi nhỏ và cấu hình kiểm tra. Hook của app chưa ghi nhận phê duyệt.
- **Unity Skills** dùng Editor 6000.0.40f1 ở bản sao vì REST của Editor hiện tại không có listener. Lượt Play Mode gọi Save Gate trước và sau.
- **Game UI/UX** giữ cách hiển thị focus qua chuột và bàn phím của nút hiện có, đồng thời chừa khoảng trống giữa vùng phụ đề và HUD giữa dưới.

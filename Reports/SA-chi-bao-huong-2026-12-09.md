# Nhận thức tình huống: chỉ báo hướng zombie và hướng bị đánh

Ngày 09/12/2026 · Nhánh `main` · Nguồn: feedback của người chơi thử (chơi solo), các trao đổi trong phiên và mẫu đã duyệt.

## Vấn đề từ người chơi thử

- "Hud vệt máu e chỉ bt là bị ăn đánh thôi, chứ e ko bt đánh ntn."
- "E vẫn đ bt bọn Zombie sau lưng cắn e lúc nào … Đông cái là đ bt lũ này cắn khi nào."
- Người chơi thử chơi **solo**. Trong solo, mũi tên chỉ hướng đã bật, nhưng không được nhận ra.

## Nguyên nhân trong mã hiện tại

- [CODE] Mũi tên bị đánh được đặt ở **4 góc màn hình**, xa tâm ngắm. [HUDManager.cs:966](../Assets/FPS/Features/UI/Runtime/HUDManager.cs:966)
- [CODE] Mỗi mũi tên chỉ tồn tại khoảng 1 giây. Nó rõ trong 0,7 giây rồi mờ dần trong 0,3 giây. [HUDManager.cs:955](../Assets/FPS/Features/UI/Runtime/HUDManager.cs:955)
- [CODE] Khi chơi solo, nếu có mũi tên thì chớp đỏ toàn màn hình bị hạ từ 0,22 xuống 0,08. [HUDManager.cs:988](../Assets/FPS/Features/UI/Runtime/HUDManager.cs:988)
- [CODE] Khi chơi co-op, mũi tên bị tắt hẳn. [HUDManager.cs:941](../Assets/FPS/Features/UI/Runtime/HUDManager.cs:941)
- [CODE] Zombie thường chỉ gầm khi đứng yên. Khi đuổi thì không có tiếng chân hay tiếng thở. [EnemyVoice.cs:17](../Assets/FPS/Features/Characters/Enemies/Runtime/EnemyVoice.cs:17)
- [CODE] Client không biết zombie nào đang đuổi mình, vì trạng thái đồng bộ của zombie không có trường mục tiêu. [EnemyReplicatedState.cs:41](../Assets/FPS/Features/Networking/Runtime/EnemyReplicatedState.cs:41)

## Đã chốt

| Mục | Quyết định |
|---|---|
| Không làm minimap | Thay bằng chỉ báo hướng ở viền màn hình và viền đồng đội. |
| Hình dạng | Dùng asset có sẵn [DamageIndicator.png](../Assets/FPS/Features/UI/Content/Resources/HudSkin/FPSSample/DamageIndicator.png): cung có mũi nhọn ở giữa. Không vẽ asset mới. |
| Vị trí | Cung nằm sát viền màn hình, mũi nhọn chỉ ra ngoài về phía nguồn. Phía sau nằm ở cạnh dưới. |
| Nền | Vết màu từ cung ra tới viền, bám theo hình cung, mép nhòe. |
| Zombie đang đến | Màu trắng, có mũi nhọn, nháy theo nhịp. |
| Vừa bị đánh | Màu đỏ. Thay cho chớp đỏ toàn màn hình và mũi tên ở góc. |
| Khi đông zombie | Gộp theo hướng, tối đa 4 chỉ báo. Hướng có nhiều zombie thì chỉ báo đậm hơn, không thêm chỉ báo. |
| Viền đồng đội | Xanh lá nhạt, xuyên tường. Tên và khoảng cách hiện khi đồng đội ở xa hoặc bị khuất. |

Mẫu đã duyệt: [SA-chi-bao-huong-mockup-2026-12-09.png](SA-chi-bao-huong-mockup-2026-12-09.png). Mẫu được dựng bằng Python từ asset thật trên khung game giả lập, chưa phải ảnh chụp Game view.

## Chốt bổ sung ngày 09/12

Bạn đã đồng ý theo đề xuất ở cả 4 điểm:

1. Chỉ báo đỏ hiện ở cả solo lẫn co-op.
2. Máy người chơi tự ước lượng zombie nào đang đuổi mình. Không sửa trạng thái đồng bộ của zombie.
3. Sát thương không có hướng: 4 cạnh đỏ nhạt, không có mũi nhọn.
4. Chỉ báo đỏ rõ trong 1 giây, sau đó mờ dần trong 0,5 giây.

Kế hoạch triển khai: [SA-ke-hoach-trien-khai-2026-12-09.md](SA-ke-hoach-trien-khai-2026-12-09.md).

## Ngoài phạm vi mẫu này

- Camera nghiêng theo hướng đòn rồi bật về.
- Tiếng chân hoặc tiếng thở của zombie khi đuổi.
- Viền đồng đội.
- Đổi màu chấm nhiệm vụ sang cam.
- Lỗi văng game do Relay. Cần `Player.log` của người chơi thử.
- Màu khu đáp trực thăng.

## Kiểm chứng khi triển khai

- Chụp Game view ở 1080p và 4K cho các tình huống: zombie đến từ sau, bị đánh từ sau, bị đánh từ trái, đông zombie, nền sáng.
- Chạy thử cả host lẫn client.
- Lưu kết quả test của Editor.

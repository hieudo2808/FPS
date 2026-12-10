# Factory · Nét HUD và khoảng trống · 22/11/2026

[Mẫu 60: so trực tiếp với 59](./60-hud-factory.html) · [Bản 59 gốc](./59-hud-factory.html) · [Phạm vi rà soát các giao diện](./55-danh-gia-hud-va-giao-dien-2026-11-21.md).

**Quyết định đang xem:** Khi bỏ nền tối dưới đồng đội, sinh tồn và trang bị, một nét kim loại hở giữa đồ dùng và súng có cho người chơi đủ dấu mốc để đọc góc phải không? Bấm **Xem mẫu 59** để so ở cùng cảnh, súng, lượng đạn, loại lựu đạn và số đồ còn lại. Đây là vòng duyệt thẩm mỹ của HUD; chưa duyệt triển khai.

**Chỗ gây nặng trong 59.** CSS đặt một quầng tối cho từng cụm đội, sinh tồn, trang bị; vùng giữa các phần tử trong mỗi cụm cũng bị tối theo. Không có lớp vignette phủ tâm màn hình desktop. Icon vật phẩm nhỏ gần bằng chữ cộng với số lượng, trong khi khoảng cách tới mép màn hình gần bằng khoảng cách giữa nhóm lựu đạn và hồi phục. [INFERENCE] Điều này làm các nhãn và phím dễ hút mắt ngang với vật phẩm. Chưa có bằng chứng người chơi đọc nhanh hơn sau chỉnh sửa.

**Tham chiếu quan sát trực tiếp.** Trong [khung RE9 khi Leon ngắm](https://interfaceingame.com/screenshots/resident-evil-requiem-hud/), nét cung và hình súng gom cụm đạn sát góc dưới phải; cảnh vẫn thấy ở giữa các nét. Trong [đoạn khi chọn kỹ năng](https://interfaceingame.com/screenshots/valorant-ability/), các nét gãy mảnh chạy cạnh cụm kỹ năng ở đáy, phím nằm sát icon; tâm có bản đồ vì đang chọn vị trí kỹ năng. Đây là hai tình huống cụ thể, không phải kết luận về toàn bộ HUD hai game. [INFERENCE] Áp dụng vào Factory: dùng một chi tiết đồ họa ngay đường phân nhóm, chừa khoảng trống cho cảnh. Không sao chép vòng RE9 hoặc đặt thêm nội dung thường trực ở tâm ngắm.

**Những gì thay đổi.** Ba quầng tối được bỏ; bóng đọc chữ chỉ theo nét chữ. Thanh HP dùng `Survival/Curated/Bars/HealthTrack.png` và `HealthFill.png` (giữ alpha và dấu hao mòn, điều sáng phần đầy). Nét kim loại là mép trên trích từ `HudSkin/Selected/Vitals.png`, không dùng mặt panel đen; đầu nét rõ phía hàng súng và mờ dần trước số đạn. Viền phím dùng `HudSkin/Selected/Keycap.png`. Các tệp nguồn thuộc `Assets/FPS/Features/UI/Content/Sprites/` (Bars) và `Assets/FPS/Features/UI/Content/Resources/` (HudSkin); chỉ dùng bản nhúng trong mockup. Khung xem rất hẹp dùng một lát nền sân Factory phía sau phần HUD dàn lại, thay cho mảng màu đặc. Đó là chế độ đọc của bản minh họa, không mô tả camera gameplay di động.

**Kích thước quan sát được** (CSS px, sân hiển thị 992 × 558 bên trong cửa sổ 1024):

| Thành phần                             |          59 |          60 |
| -------------------------------------- | ----------: | ----------: |
| Chiều cao hộp icon vật phẩm            |        18,9 |        25,2 |
| Tên vật phẩm / chữ phím đổi loại       |     11 / 10 |     12 / 11 |
| Khoảng giữa hai nhóm vật phẩm          |          14 |        15,8 |
| Khoảng từ cụm trang bị tới mép phải    |        14,4 |        21,3 |
| Khung nội dung trang bị (không tô nền) | 270 × 112,4 | 289 × 132,2 |
| Rộng hình súng cầm / cất               |   39 / 31,5 | 43,9 / 35,3 |

Cụm trang bị rộng hơn 19 px và cao hơn gần 20 px tại cỡ xem này. Phần tăng dành cho hình vật phẩm, nhịp đọc và khoảng trống giữa đồ dùng với hàng súng. Khi đổi 1/2, tên hai súng giữ thẳng cột; hình súng cất hẹp hơn khoảng 20% và giảm opacity. Số băng đạn và HP cùng bậc lớn; đạn dự trữ nhỏ hơn. Dòng nhiễm tách riêng cả ở 0%. Đội vẫn gồm ba tên, nhiệm vụ dùng nguyên chữ trên cảnh, hai chấm waypoint giữ vị trí và kích thước (9,4 px ở sân rộng 992). Tên nhiệm vụ và cỡ waypoint kế thừa bản 59 kể cả giới hạn cỡ tối đa.

**Kiểm tra mockup bằng Edge.** Cửa sổ rộng 320, 736, 1024, 1920 và 3840 px; hai cửa sổ cuối là 1920 × 1080 / 3840 × 2160, sân thực trong trang là 1888 × 1062 / 3808 × 2142. So ảnh trước/sau, đo mép/margin, kích thước hình/chữ; kiểm tra bằng mã các vùng chính và các cặp nội dung dễ đè nhau. Không gặp chồng lấn ở các cặp đã kiểm, tràn ngang hay lỗi JS. Ba tình huống: đủ đồ, nhiễm/ít đạn, bị thương/đồng đội gục. Đã thử phím 2, 3, G, ném đến ×0 rồi đổi mẫu: còn đúng số, trạng thái chọn và phím nhóm. Ảnh kiểm tra từ HTML, không phải Unity Game View. [SCENE] Không kết nối được Unity-Skills trong lượt này; không xác nhận trạng thái scene hiện tại. Không có sửa Unity, ảnh Game View mới hoặc playtest. Trước khi chốt runtime cần xem trên nền sáng và khi lia camera.

**Skill và quy tắc đã áp dụng:** `grilling` – chỉ hỏi quyết định còn mở sau khi kiểm tra; `unity-mcp-ui-layout` – giữ vùng đã thống nhất, ưu tiên tái sử dụng hình dự án; `game-ui-ux` – neo lề và kiểm tra ở nhiều kích thước; `visualize` – minh họa tương tác tại chỗ, so cùng trạng thái. Chỉ dẫn trực tiếp của người dùng về HP và infection riêng có ưu tiên hơn quy tắc chung gộp thanh.

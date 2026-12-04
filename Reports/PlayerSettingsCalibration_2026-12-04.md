# Cân độ nhạy chuột và dải âm lượng

## Thiết lập

[CODE] Sensitivity mặc định là **0.35**, dải **0.10–2.00** với bước **0.01**. Mức 0.35 quay **2,45° trên 100 đơn vị delta chuột** khi bắn thường. Nếu mỗi đơn vị là một count, khoảng quay 360° là **46,7 cm ở 800 DPI** hoặc **23,3 cm ở 1600 DPI**. Cần analog dùng tốc độ tham chiếu cũ và cả hai thiết bị đều dùng hệ số ADS của vũ khí. [MouseMovement.cs](E:/Unity/Project/FPS/Assets/FPS/Features/Characters/Player/Runtime/MouseMovement.cs) · [SettingsManager.cs](E:/Unity/Project/FPS/Assets/FPS/Features/UI/Runtime/SettingsManager.cs)

[CODE] Mỗi thanh âm lượng có dải **0.00–1.00**. Gain bằng bình phương giá trị. Master áp gain qua listener. Music và SFX áp qua mixer hoặc qua volume nguồn phát dự phòng. Lần mở đầu chuyển thiết lập cũ sang thang mới để giữ gain. Mặc định và Reset đều đặt gain 0.5, tương ứng vị trí khoảng 0.707 trên thang mới. [AudioManager.cs](E:/Unity/Project/FPS/Assets/FPS/Features/Audio/Runtime/AudioManager.cs)

| Thanh chỉnh | Gain biên độ | Mức mỗi thanh |
| --- | --- | --- |
| 0.00 | 0 | Tắt tiếng ở listener hoặc sàn mixer −80 dB |
| 0.10 | 0.01 | −40 dB |
| 0.25 | 0.0625 | −24,08 dB |
| 0.50 | 0.25 | −12,04 dB |
| 1.00 | 1 | 0 dB |

## Rà các chỉ số gameplay

| Hạng mục | Cấu hình và cách đọc | Đo trước khi chỉnh |
| --- | --- | --- |
| Camera và ADS | [CODE] Vandal dùng FOV ADS 50°, chuyển ngắm 0,12 giây và hệ số độ nhạy 0.80. Bộ head bob mặc định dịch camera dọc 2,2 cm khi đi và 4,2 cm khi chạy. ADS giảm hệ số dịch vị trí xuống 0.15 và xoay xuống 0.10. [Vandal.asset](E:/Unity/Project/FPS/Assets/FPS/Features/Weapons/Content/Vandal/Vandal.asset:54) · [FirstPersonHeadBob.cs](E:/Unity/Project/FPS/Assets/FPS/Features/Characters/Player/Runtime/FirstPersonHeadBob.cs:53) | So độ lệch khi đổi từ lia ngang sang ADS trên từng độ zoom. Chỉ chỉnh hệ số hoặc độ lắc nếu người chơi thường xuyên rê quá mục tiêu hoặc mất dấu mục tiêu. |
| Di chuyển | [CODE] Giá trị khởi tạo của component là chạy 5 m/s và đi 2,5 m/s theo công thức chia hệ số đi 2. Dùng vật phẩm nhân tốc độ với 0.55. Đây là mốc từ code. [PlayerMovement.cs](E:/Unity/Project/FPS/Assets/FPS/Features/Characters/Player/Runtime/PlayerMovement.cs:1020) | Bấm giờ đoạn đường 10 m bằng prefab người chơi, lúc đi, chạy, ADS và dùng vật phẩm. So với thời gian địch áp sát tại chỗ hẹp. |
| Súng và đạn | [CODE] Vandal có 25 sát thương cơ bản, 585 viên/phút, băng 25 viên và tổng đạn khởi tạo 100. Nạp hoàn tất sau 2,5 giây và cộng đạn sau 1,35 giây. Sát thương cơ bản giảm từ 25 xuống 20 trong đoạn 40–70 m. [Vandal.asset](E:/Unity/Project/FPS/Assets/FPS/Features/Weapons/Content/Vandal/Vandal.asset:17) | Đo số đạn trúng, thời gian hạ địch và đạn còn lại ở cự ly gặp thường xuyên. So vũ khí theo vai trò trước khi thay đổi sát thương chung. |
| Tank và hồi phục co-op | [CODE] Tank có 2.500/5.000/7.500/10.000 HP cơ sở theo số người. Campaign cho 30 giây chờ chết, 4 giây cứu, hồi 30 HP khi cứu và 50 HP khi dùng thuốc. [EnemyScalingProfile.asset](E:/Unity/Project/FPS/Assets/FPS/Features/AI/EnemyScalingProfile.asset:45) · [CampaignSettings.asset](E:/Unity/Project/FPS/Assets/FPS/Features/World/Content/Campaign/Data/CampaignSettings.asset:26) | [INFERENCE] Với 5.000 HP và 25 sát thương trên thân trước các hệ số, Tank cần 200 viên trúng. Hai Vandal có tổng 200 viên lúc đầu. Ưu tiên đo mức thiếu đạn, thời gian hạ Tank và số lần cứu bị ngắt ở đội 2 người trước khi đổi HP hay thời gian cứu. |

## Kiểm chứng

[CODE] Unity `6000.5.6f1` chạy Edit Mode **14/14** (job `d82a3153`) và Play Mode **2/2** (job `149ba4dd`). Save Gate đã lưu `GameScene`, lưu project assets và xác nhận scene sạch. Job Play Mode kiểm thử prefab Settings thật và bơm input từ thiết bị ảo.

```text
[SettingsCalibration] 100 mouse units turned 2.45 degrees hip-fire and 1.5925 degrees ADS. Stick rotation stayed at 1.3 degrees with either mouse setting.
[SettingsCalibration] Legacy 2.0 migrated, 0.49 persisted, gain applied once, and Reset restored 0.35 with 0.5 gain.
```

Lượt input đầu tiên nhận delta bằng 0 với sự kiện chuột được xếp hàng trong Editor chạy nền. Đổi sang bơm trực tiếp trạng thái thiết bị ảo giúp kiểm tra cùng action `Look` mà không phụ thuộc focus cửa sổ. Đo chuột vật lý, nghe cân âm trong trận và ảnh Game View 1080p/4K vẫn chưa thực hiện. Các chỉ số gameplay trong bảng là dữ liệu cấu hình và phép tính để lên bài đo.

Lượt verify đầu chạy qua cả 16 bài nhưng bị chặn vì Test Runner làm TextMesh Pro lưu hai glyph mũi tên vào font fallback. Font đã được khôi phục từ bản chụp ngay trước lượt chạy. Fixture tắt nhãn điều hướng trang trí trên instance kiểm thử và tiếp tục dùng thanh chỉnh, nhãn số và nút Reset của prefab thật.

## Skill áp dụng

- `grilling` chốt số hiển thị và phạm vi cân chỉnh trước khi triển khai.
- `audio-design` kiểm tra mức theo dB và áp gain theo bus thay vì chỉnh từng clip.
- `gameplay-programmer` dùng các luồng input, settings và ADS hiện có.
- `game-qa-tester` và `unity-test` kiểm tra biên, migration, Reset và đường chạy trong Unity.
- `universal-dev-kit` triển khai theo đặc tả đã duyệt và chạy check qua mã thoát thực tế.

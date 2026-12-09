# Sửa lỗi tương thích Unity 6000.0.40f1

Dự án đang ở commit `b867e5b4`. Commit này khai báo Unity `6000.5.6f1`, còn Editor trên máy là `6000.0.40f1`.

## Bản sửa

- [CODE Packages/manifest.json:7] Khôi phục các phiên bản NUnit, Test Framework, uGUI và Multiplayer Center từ cấu hình từng chạy trên máy. Bỏ ba module tích hợp mà Editor hiện tại thiếu. Unity Package Manager tạo lại `Packages/packages-lock.json`. Giữ Multiplayer Play Mode `2.0.2` vì `1.3.3` gọi các API Multiplay mà package Services đang dùng không còn cung cấp.
- [CODE Assets/FPS/Features/AI/Runtime/AttackSlotManager.cs:156] Thay các API tìm đối tượng và lấy ID bằng API có trong Unity 6.0. Dùng `Time.timeScale` để kiểm tra tạm dừng và dùng lại cách tính tick trước đó của dự án. Áp dụng tương tự cho các lỗi biên dịch trong Cinemachine, EnemyAI, WeaponFireHandler, HUD, campaign và world.
- Khôi phục đúng 28 tệp nhị phân do `6000.0.40f1` tạo từ các đối tượng Git còn trên máy. Đối chiếu nội dung từng đối tượng và tham chiếu ngoài với dữ liệu ở commit hiện tại trước khi khôi phục. Các tệp gồm 22 NavMesh, 5 LightingData và 1 TerrainData.

## Kiểm tra

- Editor của dự án biên dịch thành công. Log lần biên dịch cuối ghi `*** Tundra build success (4.07 seconds), 16 items updated, 1499 evaluated`. Sau dòng này, log chưa ghi thêm lỗi biên dịch, lỗi dependency hoặc lỗi đọc asset trong danh sách.
- [SCENE] Unity `6000.0.40f1` đã tải các bản asset khôi phục trong dự án kiểm tra riêng. Cả 22 NavMesh đều hợp lệ và có tam giác, TerrainData có chiều cao tại tâm là `3.489471` và độ phân giải `257`. Cả 5 LightingData tải đúng kiểu. Log ghi `[FPS_ASSET] Failures=0`.
- Kiểm tra SHA-256 cho 28 tệp trong dự án cho kết quả 0 khác biệt so với bản khôi phục. `git diff --check` đạt với cấu hình kiểm tra dòng CRLF của dự án.
- Đã dừng lần nhập lại toàn bộ dự án trên bản sao trước khi chạy các bài Play Mode. Phiên Editor đang mở đã biên dịch lại thành công. Sau đó, log ghi nhận kết nối IPC tới Unity Package Manager bị ngắt khi các Editor kiểm tra chạy song song.

## Quy tắc đã áp dụng

- **Universal Dev Kit** — Đọc quy trình trước khi sửa và dùng Python 3.13 được chỉ định để kiểm tra trạng thái. Hook chưa chạy trong app này.
- **Unity Skills** — Kiểm tra registry và cổng của Editor trước. Kết nối Unity Skills không hoạt động lúc dự án lỗi biên dịch, nên kiểm tra bằng Editor cùng phiên bản trên bản sao. Gọi `AssetDatabase.SaveAssets()` trước và sau phép kiểm tra asset.
- **Unity C# Scripting và Ponytail** — Dùng API của phiên bản Unity đích và dùng lại cách tính tick có sẵn trong lịch sử dự án.

# Asset background menu chính và loading — 07-12-2026

## Kết quả

Tạo hai ảnh nền riêng theo bối cảnh FPS sinh tồn của project: hành lang phòng thí nghiệm cho menu chính và cổng dịch vụ nhà máy bị phong tỏa cho loading. Bộ ảnh nằm trong `output/imagegen/menu-loading-backgrounds/`, gồm hai bản xuất 4K, hai bản xuất 1080p, hai file gốc do proxy trả về, prompt và manifest.

| Mục đích | Bản xuất 3840×2160 | Bản xuất 1920×1080 |
| --- | --- | --- |
| Menu chính | [main-menu-laboratory-4k.png](../output/imagegen/menu-loading-backgrounds/main-menu-laboratory-4k.png) | [main-menu-laboratory-1080p.png](../output/imagegen/menu-loading-backgrounds/main-menu-laboratory-1080p.png) |
| Loading | [loading-quarantine-factory-4k.png](../output/imagegen/menu-loading-backgrounds/loading-quarantine-factory-4k.png) | [loading-quarantine-factory-1080p.png](../output/imagegen/menu-loading-backgrounds/loading-quarantine-factory-1080p.png) |

Menu dành khoảng 40% bên trái cho chữ và nút được render riêng. Loading dành dải tối phía dưới cho mẹo chơi và thanh tiến trình. Ảnh không vẽ sẵn giao diện hay tên game.

## Nguồn và độ phân giải thực tế

[API] Gọi `POST /v1/images/generations` qua CLIProxyAPI đang chạy tại `http://127.0.0.1:8317/v1`, model yêu cầu `gpt-image-2`, quality `high`, size `3840x2160`. Công cụ thực thi là CLI đi kèm skill `imagegen`, chế độ `generate-batch`; không dùng công cụ tạo ảnh tích hợp. Hai job hoàn tất sau khoảng 37,1 giây và 33,1 giây theo log CLI.

[FILE] Proxy trả cả hai ảnh ở **1672×941**, định dạng PNG RGB. Vì vậy, bản 4K và 1080p là **bản phóng ảnh Lanczos**, không phải ảnh sinh nguyên bản ở 4K. `ImageOps.fit` chỉ cắt rất nhẹ ở tâm để khớp 16:9. Việc tăng kích thước file không khôi phục chi tiết 4K thật.

Giữ nguyên byte ảnh nguồn tại:

- [Nguồn menu](../output/imagegen/menu-loading-backgrounds/sources/main-menu-laboratory-native.png)
- [Nguồn loading](../output/imagegen/menu-loading-backgrounds/sources/loading-quarantine-factory-native.png)

[FILE] [manifest.json](../output/imagegen/menu-loading-backgrounds/manifest.json) ghi kích thước, dung lượng, SHA-256 của từng file, model yêu cầu, độ phân giải nguồn và cách resample. Không có khóa truy cập trong prompt, ảnh, manifest hay báo cáo. Credential chỉ được đọc từ cấu hình proxy vào bộ nhớ của tiến trình.

Prompt đầy đủ:

- [Menu chính](../output/imagegen/menu-loading-backgrounds/prompts/main-menu.txt)
- [Loading](../output/imagegen/menu-loading-backgrounds/prompts/loading.txt)

## Kiểm chứng và giới hạn

[VISUAL] Đã mở và kiểm tra cả hai ảnh nguồn. Chủ thể, phối cảnh chính, chất liệu công nghiệp, ánh sáng tiết chế và vùng trống phù hợp với mục đích đã chọn. Không thấy chữ đọc được, logo, watermark hay UI được in vào ảnh. Đây là key art tạo bằng AI, không phải render hoặc ảnh chụp các level hiện có.

[CHECK] Smoke check của task kiểm tra giải mã PNG, đúng kích thước của bốn bản xuất, SHA-256 khớp manifest, đủ prompt và báo cáo. Kết quả chạy thực tế được lưu trong evidence của Universal Dev Kit; chỉ báo hoàn thành khi verify và status của task đạt yêu cầu.

[SCOPE] Đây là bộ asset độc lập, chưa gán vào scene hoặc prefab và chưa thay thế nền menu đang dùng. Không thay đổi mã nguồn, importer, thiết lập project hoặc trạng thái Unity Editor. Không chạy Play Mode, test host/client hay chụp Game view: những bước đó thuộc lần tích hợp UI, không thuộc việc xuất tài nguyên ảnh này.

## Quy tắc áp dụng

- Universal Dev Kit: Fast Track rủi ro thấp cho asset mới; tự duyệt trong phạm vi người dùng đã yêu cầu và cho phép gọi proxy; commit riêng và chạy smoke check trước khi complete/archive.
- Imagegen: dùng CLI đi kèm sau khi người dùng chọn đường API; giữ prompt, lưu file cuối trong workspace, mở ảnh kiểm tra và công khai độ phân giải thực tế.
- Project: đối chiếu theme và canon hiện có; báo cáo tiếng Việt trong `Reports/`; làm việc nền, không điều khiển cửa sổ hoặc vào Play Mode; giữ nguyên công việc của các chat khác.

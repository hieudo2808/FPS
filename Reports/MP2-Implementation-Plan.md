# MP2 · Kế hoạch triển khai và điều kiện nghiệm thu

Ngày 12/12/2026 · Mốc mã c8fc6103 · [Hồ sơ ban đầu](MP1-2026-12-12.md) · [Tái hiện qua Relay](MP1-Relay-2026-12-12.md) · [Ma trận](MP2-Test-Matrix.md) · [Kết quả](MP2-Final-Verification.md)

## Thứ tự thực hiện

1. Giữ nguyên 37 tệp TeamLog và bản demo. Đối chiếu SHA-256, vai trò, mốc video, log trước khi suy luận. FeeddbackPlayer1 là host. p1–p3 trong phép đo là máy thử riêng, không gán cho từng người thật. Chốt mốc đầu tiên điều khiển được của từng máy, tránh lấy lúc mở scene làm mốc.
2. Tạo ca thất bại trước khi sửa. Chạy lại bộ đo trên log r5–r7, mô hình bước 60 Hz, chính sách con trỏ, hình học prefab và EditMode. Lưu RED tách từng nguyên nhân. Không chấp nhận lỗi biên dịch thay cho ca thất bại đúng hành vi.
3. Ưu tiên kẹt di chuyển. Theo dõi lệnh gửi, nhận, xử lý và vị trí trên host. Tách tick dự đoán, dấu thời gian mạng và thứ tự snapshot. Đối chiếu ACK với đúng lệnh dự đoán. Khi thiếu lệnh kéo dài, dừng lặp đầu vào và lấy lại mốc hàng đợi. Giữ kiểm tra chủ sở hữu, tuổi lệnh và thứ tự. Xóa dữ liệu cũ qua đổ bộ, hồi sinh và khôi phục. Tăng protocol từ 17 lên 18 khi thêm serial, rồi lên 19 khi tách dấu thời gian thao tác. Cả phòng cần dùng cùng build.
4. Kiểm chứng tranh chấp đặc vụ ở server. Vào phòng chưa chọn, server xử lý yêu cầu hợp lệ đầu tiên, bỏ chọn giải phóng ô và hủy Ready của người đó. Không cho Ready mới hoặc Start khi thiếu lựa chọn. Kiểm tra lại danh sách ngay trước khi triển khai. Thử yêu cầu trùng, bỏ chọn, chọn lại, thoát và quay lại.
5. Kiểm tra thời điểm tạo HUD và biến đồng bộ, tỷ lệ toàn bộ model cầm trên bốn prefab, chuyển trạng thái Equip → Hold sau đổ bộ, Aim theo đầu vào, trả chuột qua menu và tải scene. Phân biệt yêu cầu trạng thái trong C# với con trỏ hệ điều hành và hình thật.
6. Đối chiếu giao diện sau duyệt bố cục. Bốn hàng nằm trên vạch, chọn hoặc bỏ chọn được từ chính dropdown, trạng thái hiển thị theo server. Tên người chơi hiện khi trong hình, kể cả sau vật cản, bỏ mét, chiều cao chữ không quá đầu. Thử tên dài, trùng tên, hai đầu gần nhau, đang gục, sát biên, khuất và ra khỏi khung. Chụp trước/sau Game view 1080p và 4K.
7. Dùng Editor hiện có, kiểm tra scene sạch và Save Gate hai đầu mỗi lượt. Lưu kết quả EditMode, build đích mới. Tạo bốn bản QA tách hồ sơ ngoài dự án. Kiểm tra log của cả bốn máy qua Internet, xác nhận đúng giao thức thực tế. Tách lỗi thời điểm thao tác thành ca hồi quy độc lập. Không nới cửa sổ chấp nhận chỉ để test đạt.
8. Chạy đối chứng và có trễ, vào đồng thời, đổi trễ, mất kết nối rồi vào lại, chạy dài. Đo lại trên chính bản phát hành dự kiến. Sau đó thử bốn đường Internet độc lập với ghi hình từ client. Chỉ đóng từng lỗi khi có chứng cứ đúng cấp. Lưu log đã lọc, chạy UDK và kiểm tra diff trước bàn giao.

## Phạm vi an toàn

Giữ bản demo để quay lại. Không trộn client cũ và mới. Không đổi schema save. Bản sao QA có mã điều khiển riêng, không phát hành. Các bước foreground, Play Mode và thay đổi giao diện tuân theo quy tắc duyệt của dự án.

# MP2 · Ma trận kiểm chứng

[Quy trình](MP2-Implementation-Plan.md) · [Kết quả thực chạy](MP2-Final-Verification.md) · [Dữ liệu từng máy](MP2/Internet/metrics.csv)

| Nhóm | Đầu vào và phép kiểm | Điều kiện đạt |
|---|---|---|
| MOV | Chạy `Tools/MP2/Movement.ps1` trong pwsh mới. Mô hình thẳng 60 Hz dùng phương thức thật và mô phỏng môi trường Unity | 20 ca gồm lệch tick, trễ, đứng khung hình, mất gói, im lặng, sai chủ sở hữu. Không kẹt, dừng khi hết lệnh, loại dữ liệu sai |
| Thời điểm | `ActionClock.ps1` dùng LocalTime 821, lệnh 99/808 chưa được ACK | Lấy đúng cặp 99/808. Không báo đã xác nhận. Sau ACK trả 78/790. Kiểm thêm InvalidTick trên host |
| Vị trí | `Transfer.ps1` kiểm tra mã, EditMode kiểm tra bộ đệm và thứ tự | Mỗi đường đổi vị trí tăng serial, RPC mang serial, gói cũ không ghi đè. Kiểm hồi sinh trong game riêng |
| Lobby | Tranh cùng lựa chọn, bỏ rồi chọn lại, thiếu, trùng và đủ 4 | Server chỉ ghi nhận một chủ, không Ready nếu thiếu, bốn ID và bốn lựa chọn khớp máy điều khiển |
| MPS | `Membership.ps1` trích nhánh xử lý thay đổi phòng từ gói nhúng, mô phỏng callback lặp và phản hồi chậm | Đã là thành viên hoặc là server thì không hỏi lại. Mất tên tạm thời chỉ hỏi một lần, còn trong phòng thì tiếp tục. Bị loại thật hoặc xác nhận lỗi thì dừng. Không dừng lại khi đã thoát |
| UI | `LobbyLayout.ps1`, EditMode, Game view host và client | 1–4 hàng không giao vạch. Tên đúng người, xuyên vật cản, vừa đầu, không mét, không che nhau |
| HUD và vật thể | HUD khởi tạo sớm. Kiểm tỷ lệ 4 nhân vật × 2 góc × 2 model và thời điểm ghi biến mạng | Không null hoặc ghi trước spawn. Tỷ lệ thừa kế mỗi trục 1 ± 5%. Xem lại kích thước thực tế trong game |
| Tư thế | Đọc Animator ba đồng đội trên host trong giây 1–3 và 7–9 | Có mẫu Hold rồi Aim tương ứng input, pending=False. Kiểm dáng thực tế bằng ghi hình |
| Thoát | `Cursor.ps1`, client tự thoát, host đóng, hai client trở về menu | Không khóa lại sau Leave, kết thúc MainMenu. Kiểm chuột thật bằng hover và click |
| Relay cơ sở | DTLS và WSS, mỗi loại 3 lượt đối chứng và 3 lượt thêm trễ. Chạy nối tiếp | Cả bốn Established, Exploring, rồi về menu. Host và từng client dịch chuyển đúng chiều ≥ 9,5 m trên host sau giữ hướng 3 giây, ACK mỗi client tăng |
| Mở rộng | Mỗi giao thức thử 3 lần vào cùng lúc, 3 lần đổi độ trễ, 3 lần rớt rồi nối lại, 1 lần chạy 30 phút | Đúng chủ sở hữu kể cả đảo thứ tự, p2 đổi kết nối nhưng giữ định danh và ACK tiếp tục, ba client còn ACK cuối lượt dài |
| Thực địa | Bốn máy và bốn đường mạng độc lập, cùng bản phát hành | Thu hình host và từng client, khớp mốc, thử đổi người chủ phòng, đối chiếu với ca Relay có kiểm soát |

## Cách đọc

Các tiến trình độc lập dùng phòng riêng qua Unity Relay trên một máy. Chế độ 0 giữ nguyên đường Internet. Chế độ 1 thêm trễ gửi 4/65/190 ms, jitter 2/25/40 ms, mất 0/0/4% ở p1/p2/p3. Đây là tham số cộng thêm. RTT trong CSV là số đo từ transport. Mô phỏng đặt tại Unity Transport trên bản sao QA, không dùng MPPM. Chưa chứng minh mất gói ở tầng vật lý trên WSS.

CSV chọn mẫu gần giây 3,66. Verify.py dùng mẫu cuối từ giây 3,6 tới trước 4,5. Không trộn hai cách lấy mốc. Các cột ahead/behind so với cửa sổ cũ, không phải số gói bị loại ở bản mới. Nhật ký giữ số dòng gốc. Mã [MP1] là tiền tố dùng chung của công cụ. Phân biệt build bằng SOURCE hash.

Từ gốc dự án chạy `python Tools/MP2/Editor.py <tên-kết-quả-mới> [tên-lớp]` khi Editor sạch. Với bản Windows Mono, dùng `pwsh -NoProfile -File Tools/MP2/Prepare.ps1 -Batch qa2 -Build Builds/MP2-Review -Hash <SHA256-của-FPS.dll>` một lần. Chạy `pwsh -NoProfile -File Tools/MP2/Run.ps1 -Batch qa2 -Run qa2a -Protocol WSS -Mode 1`. Mỗi lần dùng tên mới. Thêm `-Burst` hoặc `-Scenario vary`, `rejoin`, `soak`. Đọc lại bằng `python Tools/MP2/Verify.py Reports/MP2/Internet/qa2a WSS`. Không đưa log thô hoặc mã phòng lên Git.

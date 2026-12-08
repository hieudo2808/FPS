# Checklist playtest host + client, 08/12/2026

Mục đích: gom mọi bước kiểm tra còn cần người chơi của đợt QA 08/12 vào một buổi. Mỗi dòng có mã task ở cuối để tôi đánh dấu sau buổi chơi. Khi xong, bạn báo **Đạt** hoặc **Lỗi + mô tả** theo số dòng.

**Chuẩn bị**

- Một máy làm host, một máy hoặc một bản build làm client. Nếu có, dùng bản build Windows mới ở `Builds/QA-Menu-Story-Windows/`.
- Nên giữ một checkpoint tạo **trước** ngày 08/12 để thử dòng 6.
- Bật âm thanh ở mức nghe rõ, vì phần 4 cần nghe.

## 1. Menu và phòng chờ

1. Menu chính hiện dòng giới thiệu cốt truyện và câu "Co-op for 1–4 players. Solo works." Nhấn Enter trên một nút: chỉ nghe **một** tiếng bấm. *(qa-ui-menu-story)*
2. Phòng chờ: dưới phần chọn operator có một dòng mô tả. Đổi qua lại các mức độ khó, mỗi mức có mô tả riêng. Kiểm tra trên cả host và client. *(qa-ui-menu-story)*
3. Tiêu đề cửa sổ game là **Outbreak Protocol**. *(qa-ui-menu-story 3.3, nếu job build chưa xác nhận)*

## 2. Settings, làm trong trận

4. Trên **client**, mở Settings và đổi FOV, rồi ngắm bắn. FOV khi ngắm phải theo mức bạn đặt. *(qa-ui-settings-access)*
5. Bật Reduce motion: camera bớt rung. Bật High contrast: HUD tương phản hơn. Chỉnh Brightness. Đổi phím một hành động (ví dụ Crouch), rồi dùng thử phím mới trong trận. Thẻ hướng dẫn điều khiển phải hiện phím mới. *(qa-ui-settings-access, qa-ui-hud-guidance)*

## 3. Factory đến B2, chơi liền mạch

6. Nạp checkpoint cũ: vẫn ra đúng những khẩu súng đã có, với tên mới. *(qa-ip-credits)*
7. Tên súng mới trên cả hai ô HUD, trên giá súng, trên dòng nhắc nhặt súng và nhặt đạn: Cinder AR, Relay 9, Sable DMR, Longwatch SR, Breakwater LMG, Bulkhead SG. Icon đúng súng, chữ không bị cắt. Kiểm tra trên host và client. *(qa-ip-credits)*
8. Đoạn mở màn: thẻ gợi ý hiện đúng lúc. Gặp một đoạn hold và một gợi ý. Bị đánh trúng khi đang đọc tài liệu. Mở Journal và cuộn: vị trí cuộn được giữ. Điểm chỉ đường tới thang máy hiện đúng. *(qa-ui-hud-guidance)*
9. Panel nguồn B2 trên **client** vẽ đúng mask. Nghe đủ chuỗi radio theo thứ tự, không lặp. *(campaign-content-qa)*
10. Giá súng, thùng đồ, thùng Tank, lựu đạn frag và nhiễm trùng: hoạt động bình thường, cảm giác cân bằng hợp lý. *(balance-batch-1)*

## 4. Nghe âm thanh

11. Infector và Screamer có tiếng riêng. Infector kêu khi phát hiện bạn và khi bắt đầu áp sát. *(qa-audio)*
12. Ở mức Critical và Sepsis có tiếng ho phát đúng vị trí người ho. Đổi vai: người kia ho, người này nghe. *(qa-audio)*
13. Khi phụ đề radio hiện có tiếng rè. Một cảnh báo ưu tiên chen vào thì âm radio cũ dừng. *(qa-audio)*
14. Khi bắn trúng, chỉ người bắn nghe tiếng "tick". Tiếng va chạm phát một lần mỗi phát bắn. Đổi vai người bắn. *(qa-audio)*
15. Tiếng bước chân đổi theo mặt sàn: kim loại trên sàn lưới hoặc dốc, sỏi trên nền đất phủ cỏ. Cho biết tiếng sỏi có hợp với nền đó không. *(qa-audio)*
16. Đoạn trực thăng: nghe tiếng cánh quạt và tiếng cửa đúng lúc. *(qa-audio)*

## 5. Kết thúc chiến dịch

17. Thắng chiến dịch. Debrief hiện 3 dòng kết truyện. Host có nút **Return to lobby**; client thấy "Waiting for the host". *(qa-ui-menu-story)*
18. Host bấm Return to lobby: cả đội về phòng chờ. Triển khai lại thì bắt đầu chiến dịch mới, checkpoint cũ không còn. *(qa-ui-menu-story)*

## 6. Không bắt buộc trong buổi này

19. Benchmark 4 peer và playtest đường đi NavMesh của zombie cần bốn peer. Nếu hôm nay không đủ người, task này để mở. *(tech-batch-4)*

## 7. Lô sửa nốt, làm trong lượt chơi ở phần 3

20. Mục tiêu 13 (nhà xác Northbridge): thử nộp khi chưa đọc đủ FILE_05 và FILE_06, thử nộp sai, rồi nộp đúng. Chỉ lần nộp đúng mới được qua. Thử trên cả host và client. *(qa-final-fixes)*
21. FILE_09 chưa hiện toàn văn cho tới khi hồ sơ được xác minh, kể cả khi mở từ Journal. Mở Radio Log rồi để radio chạy: log tự thêm dòng mới, và sau khi retry vẫn giữ D22–D23. *(qa-final-fixes)*
22. Không bắt buộc, cần hai máy: chạy cùng gói demo trong `Builds/` trên hai máy, so build ID trên menu của hai bên, rồi vào chung một trận. *(qa-final-fixes)*

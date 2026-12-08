# Chuyển động tuột dây trực thăng

## Bản sửa

- [CODE Assets/FPS/Features/Missions/Runtime/HelicopterInsertionRappel.cs:244] Dùng easing cho độ cao và thêm độ nghiêng thân. Độ nghiêng giảm khi nhân vật chạm đất và chuyển sang tư thế hạ cánh có sẵn.
- [CODE Assets/FPS/Features/Missions/Runtime/HelicopterInsertionRope.cs:23] Uốn lưới dây có sẵn theo thời gian cutscene. Thêm độ võng khi chịu tải và dao động nhẹ dọc dây. Biên độ bằng 0 ở hai đầu. Hai tay lấy điểm bám từ cùng đường cong và nhả trước khi chân chạm đất.
- [CODE Assets/FPS/Features/Missions/Runtime/HelicopterInsertionRope.cs:80] Dùng một bản sao lưới cho mỗi dây. Khi dừng cảnh hoặc hủy rig, khôi phục tham chiếu lưới gốc và giải phóng bản sao.
- [CODE Assets/FPS/Features/Missions/Runtime/HelicopterInsertionRappel.cs:285] Lịch tuột dây, điểm đáp và đồng hồ đồng bộ tiếp tục dùng dữ liệu cũ. Thay đổi áp vào bản sao trình diễn của nhân vật.

## Kiểm chứng

- [SCENE] Chạy kiểm tra trong Play Mode với rig thật của `GameScene` trên Unity `6000.0.40f1`. Các đội có 1, 2, 3 và 4 người đều đáp và ổn định ở marker tương ứng.
- Với ba khoảng thời gian lấy mẫu bằng nhau, quãng đường rơi ở đầu, giữa và cuối lần lượt là `0.185 / 1.042 / 0.193 m`. Khung giữa có độ nghiêng `18.6°`, độ uốn dây `0.203 m` và dịch chuyển tại đầu dây `0.0000 m`.
- Log thực tế ghi `PASS: scene rig, eased descent, tilt, animated mesh, repeatability, cleanup.` Phép kiểm tra xác nhận lấy lại cùng mốc cho kết quả giống nhau và rig trả lưới gốc sau khi dừng. Play Mode dùng đội mẫu tại chỗ.
- [PLAYTEST screenshot] [Khung hình giữa đoạn tuột dây](<C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/rappel-motion/mid-descent.png>) · [Clip camera trong GameScene](<C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/rappel-motion/cutscene-rappel.mp4>)

## Quy tắc áp dụng

- **Game Feel** — Tăng và giảm tốc bằng easing, ghép phản hồi của dây với độ nghiêng của nhân vật và áp chuyển động lên phần trình diễn.
- **Unity Skills, Unity Animation và Unity C# Scripting** — Xác nhận mesh hiện hữu có thể đọc bằng Editor. Dùng lại pose rig, lấy mẫu theo thời gian tuyệt đối và quản lý lưới tạm theo vòng đời component. Lưu asset trước và sau khi chạy Editor.
- **Universal Dev Kit và Ponytail** — Xác nhận phạm vi sửa hình ảnh, kiểm chứng trực tiếp rig của scene và giới hạn thay đổi vào hai script runtime. Hook Universal Dev Kit của app chưa chạy.

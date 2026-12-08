# Che cabin trực thăng trong đoạn mở đầu Factory

- [SCENE] Tấm chắn đặt lùi sau khung cửa. Prefab `InsertionCabinScreen` lấy ba mesh của cửa đóng từ `Mi24_Insertion.fbx` và dùng một bản tối, mờ của material `Interior`.
- [CODE Assets/FPS/Features/Missions/Runtime/HelicopterInsertionRappel.cs:199] Tấm chắn hiện trong lúc cửa mở và được ẩn khi cửa đóng xong. Bản sao trình diễn của nhân vật hiện ở đoạn ra khỏi cabin, sau khoảng 0,43 giây tính từ đầu động tác ra cửa. Cảnh vẫn dùng các mốc tuột dây và đáp đất đã có.
- [PLAYTEST screenshot] Khung hình `6,8 s` cho thấy ghế và nền bên kia cửa đã được che. Độ sáng trung bình của phần giữa ô cửa giảm từ `137,1` xuống `10,6` trên thang 8 bit. Ảnh lúc cửa đóng giống hệt ảnh trước thay đổi. [Trước](<C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/rappel-cabin/before-open.png>) · [Sau](<C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/rappel-cabin/after-open.png>) · [Nhân vật bên ngoài](<C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/rappel-cabin/after-descent.png>)
- Unity `6000.0.40f1` biên dịch thành công. Kiểm tra Play Mode trên scene thật ghi `PASS: closed/open screen, cabin exit and unchanged arrivals for four slots.`. Kiểm tra dùng đội mẫu tại chỗ.

## Quy tắc áp dụng

- **Create Game Assets** — Kiểm tra trước bằng camera thật, dùng lại mesh và material phù hợp, rồi so ảnh sau ở đúng góc máy.
- **Unity Skills và Unity C# Scripting** — Xác nhận scene sạch, tạo prefab qua AssetDatabase và lấy mẫu theo đồng hồ cutscene. Lưu asset trước và sau thao tác Editor.
- **Universal Dev Kit và Ponytail** — Xác nhận phạm vi và lưu bằng chứng kiểm tra. Giữ chỉnh sửa runtime trong component trình diễn hiện có. Hook Universal Dev Kit chưa chạy trong app này.

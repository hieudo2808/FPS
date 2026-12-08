# Góc máy trong đoạn mở đầu Factory

## Mốc thoại và camera

- [CODE Assets/FPS/Features/World/Content/Campaign/Data/CampaignContentCatalog.asset:693] “Command: Bring it with the case.” là phụ đề thứ năm trong `InsertionBriefing`. Lượt thoại này hiện dùng phụ đề. Khi phát dữ liệu thoại ở 120 lần lấy mẫu mỗi giây, mốc hiện là 13,442 giây với Doc, 13,542 giây với Vega và 13,658 giây với Mason hoặc Raven, tính từ lúc phát lời mở đầu.
- [CODE Assets/FPS/Features/Missions/Runtime/CampaignHUD.cs:912] HUD đặt mốc theo đồng hồ cutscene ngay khi đưa câu thoại lên màn hình. Nếu một thông báo ngắt phụ đề rồi phụ đề hiện lại, camera tiếp tục chuyển động theo mốc ban đầu.
- [CODE Assets/FPS/Features/Missions/Runtime/HelicopterInsertionRappel.cs:293] Camera tiến dần về đội, chỉnh hướng nhìn theo nhịp xuống dây thứ hai, rồi trở về góc rộng trong khoảng thu dây 17,8–19,8 giây. Góc trực thăng rời bãi bắt đầu tại 21,2 giây.

## Kiểm chứng

- [SCENE] Lấy mẫu rig thật trong `GameScene` trên Unity `6000.0.40f1` với đội mẫu 1–4 người. Với bốn người tại 1080p, các điểm lấy mẫu trên tay, thân và chân nằm trong viewport từ Y = 0,043 đến 0,961 trong khoảng phụ đề bắt đầu đến lúc dây thu xong. Phép đo dùng đội mẫu cục bộ trong Play Mode.
- [PLAYTEST screenshot] Tại 16,8 giây camera tiến 3,131 m. Tại 18,8 giây độ tiến còn 1,565 m. Tại 19,8 giây camera trở về đúng vị trí góc rộng. Log ghi `PASS: authored cue, push-in, and wide shot restored at the end of rope retraction.` [Lúc xuống dây](<C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/command-camera/players-descending.png>) · [Góc cận](<C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/command-camera/players-close.png>) · [Sau khi thu dây](<C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/command-camera/ropes-up.png>)
- [CODE Assets/Tests/CampaignRadio/Editor/CampaignRadioTests.cs:82] EditMode đạt 4/5. Test mới về mốc camera và phụ đề bị ngắt đã đạt. Test giới hạn độ dài thoại phát hiện một dòng tiếng Việt có sẵn dài 42 ký tự, vượt mức 40.

## Quy tắc áp dụng

- **Camera Systems và Unity C# Scripting** — Làm mượt theo thời gian cutscene, bố cục cho nhiều nhân vật và cập nhật camera trong `LateUpdate` sau bước chạy phụ đề.
- **Unity Skills** — Dùng Save Gate để lưu scene có sẵn và gọi `AssetDatabase.SaveAssets()` trước và sau các lượt kiểm tra trong Unity.
- **Universal Dev Kit và Ponytail** — Mô tả phạm vi, dùng lại trình phát radio và rig hiện có, thêm một test hồi quy cho mốc thoại. Hook Universal Dev Kit hiện chưa chạy trong app.

# Khảo sát 8 giao diện ngoài HUD — 2026-11-25

Trang xem ảnh và nhận xét: https://claude.ai/artifact/RnHEe8M7GXmTguHkf8wukZ (đang ở chế độ riêng tư).

## Cách làm

Vào Play mode từ MainMenu.unity, dùng một script Editor tạm để mở lần lượt từng màn, rồi chụp Game View ở 3840×2160. Thứ tự: menu, popup online, settings (tab Audio), host phòng để vào LobbyScene, StartMatch vào GameScene, pause, journal, terminal (OBJ_LogisticsManifest), sau đó ép phase Failed để mở debrief. Host chạy một mình, không có client.

## Kết luận

Menu chính và Pause là hai màn gọn nhất. Lobby, popup Online và Terminal dày vì một ý được nói lại nhiều lớp. Vấn đề hệ thống lớn nhất là có hai bộ màu và hai kiểu tiêu đề song song giữa nhóm màn menu và nhóm màn trong game.

| Ưu tiên | Vấn đề | Màn | Bằng chứng |
| --- | --- | --- | --- |
| P1 | Có hai theme. Nhóm menu dùng đỏ cam nhạt (220,119,105) và đỏ sẫm (135,49,43) cho hành động. Nhóm trong game dùng cam (233,166,76). Chuẩn dự án chỉ cho trắng, cam cho hành động, đỏ cho nguy hiểm, xám. | Tất cả | [CODE TacticalUiTheme.cs:15-18], [CODE SelectedUiTheme.cs:12-15] |
| P1 | CREATE ROOM và READY tô đỏ sẫm, trùng nghĩa với màu nguy hiểm. | 02, 03 | [PLAYTEST screenshot] |
| P1 | Popup Online không che hết wordmark, chữ “OUTBR” ló ra ở mép trái. | 02 | [PLAYTEST screenshot] |
| P1 | Ba ghế trống lặp cùng ba dòng chữ. DEPLOY SQUAD trông như bấm được khi chưa ai Ready. | 03 | [PLAYTEST screenshot] |
| P1 | LEAVE MATCH ngắt kết nối ngay, không hỏi lại. Với host, nó kết thúc phiên của cả đội. | 05 | [CODE InGameMenuUI.cs:105-112] |
| P1 | Journal mở mặc định vào tab Key Items. Đầu chiến dịch tab này rỗng nên cả panel lớn chỉ có thông báo trống. | 06 | [PLAYTEST screenshot] |
| P1 | Terminal có 7 nhãn khung trang trí quanh một tài liệu. | 07 | [PLAYTEST screenshot] |
| P1 | Debrief của host khi thất bại chỉ có RETRY CHECKPOINT, không có đường về menu. | 08 | [CODE CampaignStatusUI.cs:152-158] |
| P2 | Hai kiểu tiêu đề: Teko viết hoa ở màn 01–05, sans ở màn 06–08. | 06–08 | [PLAYTEST screenshot] |
| P2 | Ba kiểu focus: vạch dọc, tô nền cả hàng, gạch chân. | 01, 04, 05, 06 | [PLAYTEST screenshot] |
| P2 | Chữ thừa: nút SAVE (tên đã tự lưu), “ESC / BACK” lặp nút BACK, dòng ghi công trong Settings, “WAITING FOR ACTION”. | 02, 04 | [CODE LobbyUI.cs:221], [PLAYTEST screenshot] |
| P2 | Overview và Archived files trong Terminal trông như tab nhưng không bấm được. | 07 | [CODE CampaignHUD.SelectedLayout.cs] |

Chi tiết từng màn có trong trang artifact.

## Chưa kiểm chứng

- Chưa có góc nhìn client, chưa có tỉ lệ 4:3, chưa có ảnh 1080p gốc (ảnh trên trang là bản 4K thu nhỏ).
- Chưa chụp tab Graphics và Controls của Settings, tab Files và Missions của Journal, terminal loại có nút điều khiển, và debrief khi thắng.
- Số liệu trong ảnh debrief là dữ liệu thử do script ép ra: “Survivors 1/1” và “Optional files 12/12” không phản ánh một lượt chơi thật.

## Skills và quy tắc đã áp dụng

- unity-skills: gọi `/health` trước, chạy Editor qua REST. Vì không có skill chạy code tuỳ ý, tôi dùng script tạm `Assets/Editor/TempSurvey8.cs` và đã xoá sau khi chụp.
- game-ui-ux: kiểm tra focus mặc định, cách thoát từng màn, hành động chính, và hành động nguy hiểm có được tách riêng không.
- AGENTS.md, Save Gate: chạy Tools/FPS/UI/Save Authored Scenes trước và sau phiên. MainMenu.unity cuối phiên có isDirty=false. Không file scene nào bị ghi trong phiên này. Các thay đổi GameScene và lightmap đang có trong git là từ 24–25/11, trước phiên này.
- AGENTS.md, Precedence: đây là khảo sát chỉ đọc. Không sửa UI, scene, prefab hay code gameplay.

Ảnh gốc 4K nằm ở scratchpad của phiên, không đưa vào repo. Tôi giữ chúng cho tới khi bạn xem xong, theo quy tắc xoá ảnh review sau khi duyệt độc lập.

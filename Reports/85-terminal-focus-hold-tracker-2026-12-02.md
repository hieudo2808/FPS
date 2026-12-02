# Terminal: giữ focus, báo kết quả khi giữ F, thu nhỏ tracker (2026-12-02)

Task UDK: `terminal-reader-focus-hold` (Fast Track, bugfix). Commit code: `9027e295`.

## Vấn đề người dùng báo (2026-12-01)

1. Ở terminal Shipping, click chuột ra ngoài làm mất dòng đang chọn; W/S/Space không còn tác dụng.
2. Chọn sai (cố ý) rồi giữ F thì "không được": không thấy hệ thống kiểm tra rồi báo sai.
3. Bắn/ngắm thì mất chữ "FACTORY" trên tracker; tracker quá to.

## Nguyên nhân

1. `InputSystemUIInputModule` trong scene bỏ chọn khi click vào chỗ không có nút (`deselectOnBackgroundClick` mặc định bật). [CODE CampaignHUD.Reader.cs:561-574 trước khi sửa] [SCENE GameScene: module Input System UI]
2. Hold vẫn chạy và server trả "Mismatch", nhưng F đang giữ nên hold mới bắt đầu ngay; khi nhả, câu "Hold cancelled…" đè câu báo sai. Phần bắt nhả F thuộc task `puzzle-hold-release` (chat khác, chưa commit theo lựa chọn của người dùng). [CODE CampaignHUD.cs:386-414] [INFERENCE từ code, xác nhận bằng test bên dưới]
3. Tracker thu gọn khi ngắm/bắn bằng cách ẩn tên chương. Kích thước gốc 750x199 px ở 1080p, tiêu đề 42 px. [CODE CampaignHUD.FactoryDestinations.cs:81,86]

## Thay đổi

- Màn hình đọc tắt `deselectOnBackgroundClick` khi mở, trả lại giá trị cũ khi đóng. [CODE CampaignHUD.Reader.cs:174-194, 291]
- Terminal: khi giữ F, dòng trạng thái hiện "Verifying release…" (động từ theo từng terminal); khi server từ chối, dòng đó đỏ (`Theme.Danger`): "Release rejected: … do not match the manifest." Dòng trạng thái luôn được chừa chỗ nên các dòng chọn không nhảy. [CODE CampaignHUD.Reader.cs:360-372, 457-465, 682-692]
- Tracker và ô Key Data vẽ ở tỉ lệ 0.62; tên chương và tiêu đề không ẩn/không dịch khi ngắm/bắn; chỉ dòng "Route unavailable" còn ẩn. [CODE CampaignHUD.FactoryDestinations.cs:13, 84-90] [CODE CampaignHUD.Navigation.cs:127] [CODE CampaignHUD.PinnedClue.cs:34-42] [CODE CampaignHUD.cs:168-169]

## Kiểm chứng

Compile qua Unity-Skills: `compile: OK`, không có `error CS`.

Playtest tự động (host Editor + peer client, test tạm `TempTerminalFocusAndTracker` trong `HudReviewCapture`, đã gỡ lại sau khi chạy). Kết quả: `Test run completed: 1/1 passed` (85 s). Log thật:

```
1920x1080 after: tracker screen=(0,957)-(465,1080) width=465px height=123px scale=0.62 chapterLabel=True 'Factory' fontPx=17.4
1920x1080 firing/aiming: ... width=465px height=123px scale=0.62 chapterLabel=True 'Factory'
1920x1080 before (scale 1): ... width=750px height=199px scale=1.00 chapterLabel=True fontPx=28.0
3840x2160 after: ... width=930px height=247px scale=0.62 chapterLabel=True fontPx=34.7
3840x2160 before (scale 1): ... width=1500px height=398px scale=1.00
Reader open: skin=Terminal inReach=True
Open: deselectOnBackgroundClick=False
Background click: before=Option:3 after=Option:3
Mid-hold: ... holding=True
Rejected: message='Mismatch: Shipment, seal, destination and receiving time'
F still held 1.5 s later: holding=False message='Mismatch: Shipment, seal, destination and receiving time'
Released: message='Mismatch: …' shippingDone=False
Closed: deselectOnBackgroundClick=True
```

Ảnh (thư mục `Reports/UIUX/TerminalFocusTracker-2026-12-02/`):

- [PLAYTEST screenshot] `tracker-before-scale1-*.png` / `tracker-after-*.png` / `tracker-after-firing-*.png` ở 1920x1080 và 3840x2160.
- [PLAYTEST screenshot] `shipping-after-background-click-1920x1080.png`: sau click nền, dòng North Depot vẫn được chọn.
- [PLAYTEST screenshot] `shipping-hold-mid-1920x1080.png`: "Verifying release…" và thanh giữ đang chạy.
- [PLAYTEST screenshot] `shipping-rejected-1920x1080.png`, `shipping-rejected-3840x2160.png`: dòng đỏ "Release rejected: …", hai câu hỏi đổi đỏ "check this entry".

Ghi chú: dòng `status=''` trong log là do test đọc nhầm một object khác cũng tên "Status"; ảnh chụp cho thấy chữ đúng.

## Chưa kiểm / còn mở

- Peer client là bản build cũ (chưa build lại), nên phía client chưa thấy UI mới; server logic không đổi trong task này. Cần build lại peer để kiểm UI trên client.
- Click nền được giả lập qua Input System (sự kiện chuột thật vào module UI), không phải chuột vật lý.
- Tên chương 17 px, màu xám ở 1080p: đọc được nhưng khá nhạt; nếu thấy mờ có thể tăng tỉ lệ lên 0.66–0.7.
- `verify` của UDK chưa chạy xong: cây làm việc còn thay đổi chưa commit của task khác (`puzzle-hold-release`/`puzzle-esc-leave`) trong `CampaignHUD.Reader.cs` và `CampaignHUD.cs`.

## Skill và quy tắc đã áp dụng

- `universal-dev-kit`: Fast Track, duyệt spec + mockup trước khi code, commit riêng phần của task (không commit phần của chat khác).
- AGENTS.md: mockup trước UI code; ảnh 1080p/4K trước/sau; Save Gate (MainMenu `isDirty=false` trước và sau test); nhãn bằng chứng.
- Không đọc lại các skill UI (`game-ui-ux`, `unity-mcp-ui-layout`, `unity-ui-specialist`) trong phiên này, nên không viện dẫn quy tắc của chúng.

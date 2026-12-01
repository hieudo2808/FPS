# 15. Tài liệu trong game: màn hình máy tính, giấy viết tay và giấy in, bỏ kiểu "A / B"

Ngày: 2026-11-30. Theo yêu cầu: sửa màn hình máy tính lệch nội dung; giấy phải giống người viết hoặc giống giấy in; không dùng kiểu "A / B"; font hợp lý.

## Quyết định của người dùng

- "A / B": **viết thành câu đầy đủ** (giữ đủ thông tin, viết tự nhiên).
- Kiểu giấy: **theo loại giấy**. Biểu mẫu, sổ log, manifest, phiếu là chữ in kiểu máy đánh chữ; thư, ghi chú, bàn giao là chữ viết tay; chữ ký luôn viết tay.
- Font: **cho phép tải** font OFL từ Google Fonts.
- Màn hình: lỗi là **khung lệch khỏi màn hình**.

## Đã sửa

### 1. Màn hình máy tính

Nguyên nhân [PLAYTEST `HudDocuments-2026-11-30/Before/terminal-*-raw-*.png`, đo trong bài test]: code đặt khung đúng theo `screenSurface`, khớp tới từng pixel (`glass screen=(582,162)-(1338,918) page=(582,162)-(1338,918)`). Lỗi nằm ở dữ liệu cảnh:
- Hai màn hình CRT (Factory, Northbridge): `screenSurface` vuông 0,317 m, to hơn mặt kính thật khoảng 7% và lệch xuống dưới, nên khung tràn ra viền nhựa.
- Ba màn hình phẳng ở Lab: `screenSurface` nằm ở tâm thân màn hình, sau mặt kính khoảng 7 cm, còn mặt kính hơi ngả ra sau; khung chữ nhật nằm trên một hình thang.

Sửa [CODE `CampaignHUD.Reader.cs` `TryFocusTerminal`, hằng `TerminalInset = .05f`]: khung nội dung thụt vào 5% mỗi cạnh so với hình chiếu của `screenSurface`, để mặt kính và viền thật luôn bao quanh nội dung ở cả 5 máy. Không sửa cảnh.

Kết quả [PLAYTEST `terminal-*-1920x1080.png`, `terminal-*-1024x768.png`]: cả 5 máy (FactoryShipping, AsylumAccess, LabTrace, LabPower, LabArchive) nằm gọn trong mặt kính ở 1080p và 1024x768. Số đo: CRT `page=(620,200)-(1300,880)` trong mặt kính khoảng (612,178)-(1312,882); Lab `page=(424,208)-(1496,872)`.

### 2. Font tài liệu

- Font tải về (giấy phép SIL OFL, kèm file giấy phép) trong `Assets/FPS/Features/UI/Content/Resources/DocumentFonts/`: Caveat (viết tay), Courier Prime Regular và Bold (máy đánh chữ), IBM Plex Mono (màn hình).
- [CODE `CampaignDocumentFonts.cs`] tạo atlas TMP lúc chạy, dự phòng bằng font thân của theme cho ký tự thiếu. Năm tài liệu viết tay: Unsent Factory Letter, Night Shift Handover, A Letter Never Delivered, B2 Lift Maintenance Card, Calibration Bench Note. Mọi tờ giấy khác là chữ in; máy tính dùng chữ đơn cách.
- [CODE `CampaignHUD.Reader.cs` `ApplyLettering`] áp cho dòng đầu, tiêu đề, thân, câu hỏi và các lựa chọn. Dấu X đánh dấu lựa chọn là nét bút viết tay. Dòng trạng thái và gợi ý phím vẫn là chữ HUD. Lựa chọn dài giờ xuống dòng, hàng tự cao lên thay vì bị cắt.
- Chữ ký: trên dòng `VERIFIED BY`, tên mật danh của người chơi (ví dụ `Mason`) được viết dần bằng chữ viết tay khi giữ phím ký.
- Font tài liệu nằm ngoài quy tắc "1 font chính + 1 font số" của AGENTS.md, vì đây là chữ trên vật thể trong game, không phải HUD. Theo thứ tự ưu tiên, yêu cầu trực tiếp của người dùng đứng trên quy tắc dự án.

### 3. Bỏ kiểu "A / B"

- [CODE `CampaignContentCatalog.asset`] viết lại 27 chỗ thành câu đầy đủ, kể cả lựa chọn câu đố. Ví dụ: `AL-04 / K6` → `Shipment AL-04, seal K6`; `NORTHBRIDGE / 02:40` → `Northbridge at 02:40`; `E-02 / T9-17 / C12 / P046` → `Archive E-02, lot T9-17, group C12, patient P046`; `CONTRADICTION: DEATH 03:05 / LIVE TRANSFER 03:50` → `Contradiction: dead at 03:05, moved alive at 03:50`. Thứ tự lựa chọn giữ nguyên nên đáp án đúng không đổi. Bản tiếng Việt `bodyVietnamese` cũng sửa theo.
- [CODE `CampaignHUD.Reader.cs`] câu hỏi `Shipment / seal` → `Which shipment and seal?`, `Destination / receiving time` → `Where and when is it received?`.
- [CODE `CampaignTypes.cs`] `Shipment / Seal` → `Shipment and seal`; `complete Power / Isolate` → `pull the production lever first`; `complete Power / Backup` → `switch cold store to backup first`.
- [CODE `CampaignTextHighlight.cs`] bỏ 4 cụm tô màu ghép kiểu "A / B"; từng mã riêng (AL-04, K6, 02:40, P046, E-02, T9-17, C12) vẫn được tô.
- Giữ nguyên các phân số đếm như `0/7`, `Total 6 / 6`, vì đó là số đếm chứ không phải hai thứ ghép.

## Nghiệm thu

- Biên dịch 0 lỗi; Console 0 lỗi khi kết thúc.
- `CaptureTerminalsAndPaper` (bài mới): job f9a798c8, `Test run completed: 1/1 passed.` (202 giây). `CaptureSignature` (bài mới): job 4eeeb5eb, `1/1 passed` (149 giây). Ảnh trong `Reports/UIUX/HudDocuments-2026-11-30/` (ảnh trước khi thụt khung trong `Before/`), bảng tổng hợp trong `Reports/UIUX/Summary-2026-11-30/`.
- Chưa chụp 4K cho phần này, và chưa build lại client nên phía client chưa có thay đổi.

## Bổ sung: 4K và client (người dùng: "Yes, do it")

- Build lại client: Succeeded, 0 lỗi, 247 giây.
- [CODE `CampaignPeerProbe.cs`] thêm ba lệnh chỉ có ở bản dev (`open-paper <file>`, `open-objective <id>`, `close-doc`), để bài test mở và đóng tài liệu ngay trên client.
- [CODE `HudReviewCapture.cs` `CaptureTerminalsAndPaper`] 5 máy tính ở 1080p, 4K và 1024x768; giấy ở 1080p và 4K; ba tài liệu chụp trên client. Bài có ghi font, cỡ chữ và số dòng của tiêu đề.
- **Lỗi tìm ra khi chụp 4K, đã sửa:** [CODE `SelectedUiTypography.cs`] bộ giữ cỡ chữ tối thiểu ghi nhớ cỡ chữ đầu tiên của mỗi chữ, rồi trả về cỡ đó mỗi khi tỉ lệ canvas đổi. Tiêu đề tài liệu được tạo ở cỡ 36, nên sau khi đổi độ phân giải, cỡ 28 của tiêu đề giấy in bị trả về 36 và `Delivery Manifest (AL-04)` xuống dòng giữa "AL-" và "04". Người chơi đổi độ phân giải cũng gặp. Sửa: nếu code của chữ đó tự đổi cỡ từ lần chạy trước, bộ giữ lấy cỡ mới làm cỡ gốc. Đo sau khi sửa: `CourierPrime-Bold size=28.0 lines=1` ở cả 1080p và 4K.
- Kết quả: `CaptureTerminalsAndPaper` job d5899522, `1/1 passed` (162 giây). Hồi quy toàn HUD `CaptureGameplayHud` job 10fc98aa, `1/1 passed` (138 giây), không có phát hiện chồng chữ, ra ngoài màn hình hay chữ nhỏ mới. [PLAYTEST `client/client-open-paper-10-1920x1080.png`, `client-open-paper-2-…`, `client-open-objective-5-…`] client hiện thư tay, giấy in và màn hình Factory giống host. Bảng tổng hợp: `Summary-2026-11-30/3-4k-client.png`.
- Client hiện tại chưa có bản sửa `SelectedUiTypography` (build trước khi sửa); chỉ ảnh hưởng khi đổi độ phân giải lúc đang chơi.
- Trong lúc làm, một phiên khác chạy bài `TempInventoryCapture` trên cùng Editor khoảng 40 phút và sửa `CampaignHUD.Reader.cs` lúc 22:47; phần sửa của tôi trong file đó vẫn còn nguyên.

## Bổ sung: màn hình vừa khít mặt kính (người dùng: "kéo cho vừa góc màn hình, thừa bao nhiêu kia kìa")

Bản thụt 5% để lại dải đen giữa nội dung và mép kính; ở Lab, màn hình ngả ra sau nên kính là hình thang. Sửa tận gốc ở dữ liệu cảnh thay vì thụt khung:
- Đo mặt kính thật: màn hình phẳng ở Lab (mesh `Monitor`) có mặt trước 0,480 x 0,308 m, ngả ra sau 6,9°, thấp hơn marker 4 mm và lùi sau 3 mm. CRT (`PC_Monitor`) đo trên ảnh 1080p không có lớp phủ: phần kính tối rộng 95,5% marker, lệch trái 0,7%, cao hơn 2,4%, mặt máy ngả 5°.
- [SCENE `GameScene.unity`] chỉnh 5 transform `ScreenSurface` (LabTrace, LabPower, LabArchive: nghiêng -6,94°, kích thước 0,468 x 0,296; FactoryShipping, AsylumAccess: nghiêng -5°, kích thước 0,303, dời theo số đo). Làm bằng script Editor tạm, chạy một lần rồi xoá; scene đã lưu, `isDirty=false`.
- [CODE `CampaignHUD.Reader.cs`] `TerminalInset` 5% → 1% (chỉ đủ để chữ không chạm mép cong của CRT).
- Gợi ý phím trên trang tài liệu: một phiên khác đã bỏ tấm nền tối sau gợi ý phím (sửa lúc 22:47), nên trên viền nhựa trắng của CRT chữ trắng gần như mất. [CODE `CampaignHUD.Reader.cs` `AddNote`, `AddHint`, `AddKeycap`] đổi bóng mềm thành viền tối đặc (`CombatHudArt.Outline`), cùng cách đã duyệt cho khung máu; khung phím có viền 1,5.
- Kết quả: job 82089b88 `CaptureTerminalsAndPaper` `1/1 passed` (270 giây). Số đo 1080p: CRT `page=(590,170)-(1330,910)`, Lab `page=(377,171)-(1543,909)` trong kính `(365,164)-(1555,916)`. [PLAYTEST `Summary-2026-11-30/4-man-hinh-vua-kinh.png`] nội dung lấp đầy kính tới sát viền ở cả 5 máy, Lab là hình chữ nhật thẳng; gợi ý phím đọc được trên viền trắng. Ảnh trước: `HudDocuments-2026-11-30/Before-inset5/`.
- Bản client hiện tại chưa có thay đổi cảnh và viền gợi ý phím; cần build lại.

## Bổ sung: vẽ nội dung lên chính mặt kính (người dùng: "vẫn chưa đúng sát viền, và độ nghiêng theo màn hình là chưa có")

Lớp phủ 2D phẳng không thể nghiêng theo màn hình, và camera xoay thẳng góc với kính nên độ nghiêng biến mất.
- [CODE `CampaignHUD.Reader.cs` `TryFocusTerminal`] trang tài liệu của máy tính giờ nằm trên một canvas world-space (`TerminalScreen`) đặt ngay trên `ScreenSurface` (1 mm phía trước), cùng góc nghiêng với màn hình. CRT phủ rộng thêm 3% mỗi cạnh để mép nằm dưới viền nhựa. Kích thước chữ giữ như trước (đơn vị canvas trên mét tính theo khoảng cách camera). `ReturnPageToOverlay()` đưa trang về lớp phủ khi đóng hoặc khi mở giấy.
- Camera nghiêng người tới nhưng giữ thăng bằng (không còn xoay theo pháp tuyến kính), và hạ thấp 14% nửa khung hình để màn hình nằm trên dải gợi ý phím. Nhờ vậy màn hình Lab ngả ra sau và nội dung ngả theo.
- [CODE `HudReviewCapture.cs`] bài chụp đo khung trang bằng góc thế giới chiếu qua camera người chơi.
- Kết quả: job 25490bed `CaptureTerminalsAndPaper` `1/1 passed` (307 giây). [PLAYTEST `Summary-2026-11-30/5-man-hinh-tren-kinh.png`, `terminal-*-{1920x1080,3840x2160,1024x768}.png`] nội dung sát viền ở cả 5 máy, nghiêng theo màn hình; gợi ý phím nằm dưới màn hình. Ảnh trước: `HudDocuments-2026-11-30/Before-overlay/`.
- Client: build lại ngày 2026-12-01 (Succeeded, 0 lỗi, 346 giây) sau khi người dùng mở lại Editor. Job d5a6312a `CaptureTerminalsAndPaper` `1/1 passed` (262 giây). [PLAYTEST `HudDocuments-2026-11-30/client/client-open-objective-5-1920x1080.png`] client hiện trang tài liệu trên mặt kính, sát viền, giống host; thư tay và giấy in trên client cũng đúng.

## Lưu ý

- Thư tay vẫn giữ khung `KEY DATA` / `FULL RECORD` như mọi tài liệu khác; tôi không đổi cấu trúc nội dung.
- Lúc bắt đầu, Editor đang chạy một lượt test của tiến trình khác; tôi dừng nó theo yêu cầu của người dùng.
- Không commit.

## Skills đã đọc và quy tắc áp dụng

- Lượt này không mở lại `game-ui-ux` hay `unity-mcp-ui-layout`.
- AGENTS.md: Save Gate trước và sau mỗi thao tác Editor; kiểm tài sản có sẵn trước khi tải (dự án chưa có font viết tay hay máy đánh chữ); chỉ tải sau khi người dùng cho phép; báo cáo tiếng Việt với nhãn bằng chứng.

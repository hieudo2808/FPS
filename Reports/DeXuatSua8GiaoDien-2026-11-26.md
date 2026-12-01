# Đề xuất sửa 8 giao diện ngoài HUD — 2026-11-26

Trạng thái: **chờ duyệt**. Chưa sửa scene, prefab hay code nào.
Mockup trước/sau: https://claude.ai/artifact/KMGPoSn1BxUKRuXBDRosKD (riêng tư).
Dựa trên khảo sát: `Reports/KhaoSat8GiaoDien-2026-11-25.md`.

## Hướng chung

Giữ panel 9-slice và chất liệu SunGraphica / lotus_garden hiện có. Bỏ các lớp chữ lặp. Gộp về một theme. Mockup-v2 cũ trong `Reports/NonHudAudit-2026-11-24/mockup-v2` bỏ hẳn panel, nên trái với quy tắc “9-sliced panels” của AGENTS.md. Đề xuất này không đi theo hướng đó.

Mockup dựng ở 1920×1080 bằng sprite thật: `Surfaces/Panel.png`, `Controls/Control.png`, `Selected/ControlBezel.png`, `Selected/PaperSheet.jpg`, cùng hai font Teko và Liberation Sans. [INFERENCE] Màu của nút trong mockup chỉ là ước lượng. Màu thật phụ thuộc cách tint Image trong Unity.

## Quy tắc chung

| | Quy tắc | Phạm vi code |
| --- | --- | --- |
| S1 | Một theme: trắng cho chữ, cam #E9A64C cho hành động và focus, đỏ #D84B4B cho nguy hiểm, xám #AEB2B2 cho phần phụ. Bỏ đỏ cam nhạt, đỏ sẫm và xanh lá. Viền trên của panel chuyển sang xám. | `TacticalUiTheme.cs:9-32`, nguồn màu chuyển sang `SelectedUiTheme` |
| S2 | Teko viết hoa cho tiêu đề và số, Liberation Sans cho phần còn lại. Ba cỡ chữ: 64, 30, 22 ở 1080p. | `TeamInventoryUI`, `CampaignHUD`, `CampaignStatusUI` |
| S3 | Một kiểu focus: vạch cam bên trái và chữ trắng. Tab dùng gạch chân cam. Nút chính có chữ cam, nút nguy hiểm có chữ đỏ. Mỗi màn chỉ một nút chính. | `TacticalUiTheme.cs:28-32`, `UiStateStack.RefreshFocus` |
| S4 | Một cách thoát: dòng phím và nhãn ở góc dưới trái panel, bấm chuột được. Bỏ nút BACK góc trên và chữ “ESC / BACK”. | `LobbyUI`, `SettingsUI`, `TeamInventoryUI`, `CampaignHUD` |

## Thay đổi flow cần duyệt riêng

| | Thay đổi | Lý do |
| --- | --- | --- |
| F1 | Pause → LEAVE MATCH có hộp xác nhận. Host thấy “End session?”, client thấy “Leave the match?”. Focus mặc định ở Cancel. | Hiện ngắt kết nối ngay, với host là kết thúc phiên của cả đội [CODE InGameMenuUI.cs:105-112] |
| F2 | Debrief host khi thất bại có thêm END SESSION. | Hiện host không có đường về menu [CODE CampaignStatusUI.cs:152-164] |
| F3 | Journal mở vào tab Missions và nhớ tab gần nhất. Thứ tự tab: Missions, Files, Key Items. | Key Items rỗng suốt đầu chiến dịch [PLAYTEST screenshot] |
| F4 | Tab Files ghim Radio log (Campaign Record) lên đầu. | Hiện mục này nằm cuối danh sách [CODE TeamInventoryUI.cs:244-262] |

## Thay đổi trình bày theo từng màn

- **01 Menu**: giữ nguyên bố cục. Focus đổi sang cam. Dòng ghi công chuyển từ Settings về góc dưới phải màn này. Giấy phép SunGraphica yêu cầu ghi công (`Curated/Licenses/SunGraphica-Creepy-UI-FREE.txt`) nên không được bỏ.
- **02 Online**: panel sang nửa phải, không đè lên wordmark. Bỏ hai tiêu đề cột, ba câu mô tả, nút SAVE và dòng “WAITING FOR ACTION”. CREATE ROOM là nút chính. Placeholder đổi thành “Room code”.
- **03 Lobby**: ba ghế trống gộp thành một dòng. Mã phòng lên header. READY là nút chính, DEPLOY tắt cho tới khi mọi người sẵn sàng. Host không thấy ổ khoá. LEAVE ROOM chữ đỏ. Panel co theo nội dung.
- **04 Settings**: bỏ BACK góc trên, “ESC / BACK”, “AUDIO MIX”, câu mô tả và dòng ghi công. Giá trị % đổi sang trắng. Panel vừa nội dung.
- **05 Pause**: tiêu đề “PAUSED”. LEAVE MATCH chữ đỏ, tách bằng đường kẻ. Hộp xác nhận theo F1.
- **06 Journal**: tiêu đề “JOURNAL” bằng Teko. Bỏ nhãn “CAMPAIGN”. Trạng thái rỗng chỉ còn một dòng. CLOSE vào trong panel. Thêm F3 và F4.
- **07 Terminal**: bỏ 7 nhãn bezel và breadcrumb. Bỏ thanh bên giả khi thiết bị chỉ có một hồ sơ. Tiêu đề là tên tài liệu. CLOSE vào trong màn hình thiết bị.
- **08 Debrief**: tiêu đề Teko. Bỏ “CAMPAIGN / DEBRIEF”. Hành động dùng nút có nền. Thêm F2. Client thấy “Waiting for the host to retry.” và nút RETURN TO MENU.

## Thứ tự làm sau khi duyệt

1. S1 và S2 (theme, font), vì ảnh hưởng mọi màn.
2. Từng màn theo thứ tự 01 → 08. Mỗi màn chụp Game View 1080p và 4K trước/sau, và playtest bước đã sửa.
3. F1–F4 cần Editor test và kiểm thử với cả host lẫn client, theo AGENTS.md.

## Skills và quy tắc đã áp dụng

- game-ui-ux: focus mặc định cho từng màn, một kiểu thoát, hành động nguy hiểm tách riêng và có xác nhận.
- AGENTS.md: đi theo thứ tự Flow → Mockup → Code. UI theme tối đa 4 màu. Panel 9-slice. Dùng asset có sẵn trước (đã lấy sprite từ `Assets/FPS/Features/UI/Content`).
- Precedence: thay đổi flow F1–F4 được tách riêng để duyệt, vì chạm tới hành vi phiên mạng và Journal.

---

## Bản 2 — sau vòng chốt hướng (grilling), 26/11/2026

Bản 2 thay thế phần đề xuất cho 01–05 ở trên. Phần 06–08 giữ nguyên, không sửa. F2, F3 và F4 bị bỏ vì thuộc 06–08. F1 vẫn giữ.

**Đã chốt với người dùng**

- **Q1–Q7:** 5 màn 01–05 dùng chung một ngôn ngữ thiết kế. Chỉ học nguyên tắc từ ảnh tham khảo, không chép hình ảnh. Mục đang chọn đảo màu bằng `MenuFocus`. Dòng gợi ý đặt ở đáy màn. Menu giữ 3 mục, không thêm Continue. Logo dùng vật liệu từ asset có sẵn. Tông màu gần đơn sắc.
- **Q8 và Q13:** Nền là một cảnh thể hiện game: hộp T9-17 dưới một đèn rọi.
- **Q9–Q12:** Chỉ dùng một bộ vật liệu là `MenuFocus`, `Paper`, `WornRule` và `Keycap`. Camera menu có giảm màu, tối góc, hạt phim, mờ nền và chuyển động nhẹ. Màn 01 không có panel; 02–05 giữ panel 9-slice. Cỡ chữ 30.
- **Q14–Q15:** Nền cố định. Mockup chụp trong Play mode, không sửa scene.

**Bằng chứng nền** [PLAYTEST screenshot]
- Hộp `EvidenceCase_Factory` nằm trên bàn `LogisticsDesk_Case` thuộc `OBJ_ColdStorageSample`, ở vị trí (114.1, 1.1, 60.8) trong GameScene.
- Ánh sáng gốc của chỗ này phẳng, và bàn đặt sát tường ngoài trời. Vì vậy mockup dùng ánh sáng dàn tạm trong Play mode: tắt lightmap và đèn, để ambient tối, thêm sương, một đèn rọi và một đèn phụ lạnh.
- Mặt bàn bị đen hẳn là do đã tắt lightmap. Khi dựng thật trong MainMenu sẽ phải chiếu sáng lại.

**Còn mở**
- **Q16:** Project dùng Built-in Render Pipeline và chưa có gói post-processing. Đề xuất cài `com.unity.postprocessing` và chỉ bật trên camera menu.
- **Mockup 01–05:** chờ duyệt.

**Dọn dẹp:** Script tạm `Assets/Editor/TempColdStoreShots.cs` đã xoá. Đã chạy Save Gate. MainMenu có isDirty=false và không có thay đổi trong git.
Có một lần tôi lỡ chạy menu tạm khi Editor đang ở edit mode, làm sinh ra object `ColdStoreRunner` trong MainMenu. Scene chưa bị đánh dấu dirty, nên tôi đã nạp lại scene để bỏ object này mà không lưu.

### Chỉnh sau góp ý (26/11/2026): chốt biến thể B cho màn 01

**Góp ý của người dùng:** lúc nào cũng có một mảng nền trắng, và màn 01 vẫn quá đậm.

**Nguyên nhân:**
- Màn 01 có hai mảng sáng: dải giấy sau "PROTOCOL" (là trang trí) và tấm `MenuFocus` (là focus). Vì phải luôn có một mục được chọn sẵn, tấm focus lúc nào cũng hiện.
- Tôi đã đọc sai ảnh tham khảo. Ở đó, mục đang chọn chỉ sáng chữ lên và có một vệt rất nhạt. Mảng sáng đậm duy nhất là logo.

**Đã chốt: biến thể B.**
- Logo: "OUTBREAK" dùng Teko mảnh cỡ 112. "PROTOCOL" in trên một dải giấy nhỏ, và đây là mảng sáng duy nhất trên màn.
- Mục menu viết thường.
- Focus: chữ sáng lên, có một vạch trắng mảnh và một vệt `MenuFocus` mờ khoảng 13%.

**Áp dụng cho 02–05:**
- Nút và hàng cài đặt dùng cùng kiểu focus, không còn khối trắng.
- Nút chính giữ chữ cam, nút nguy hiểm giữ chữ đỏ.
- Tiêu đề dùng Teko mảnh, chữ trên nút viết thường.

**Còn chờ:** duyệt mockup 02–05 và Q16 (gói post-processing).

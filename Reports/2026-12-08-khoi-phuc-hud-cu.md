# Khôi phục HUD chiến đấu cũ và bỏ thẻ phím đầu màn (2026-12-08)

Người dùng thấy HUD mới của lô C vừa mất thông tin vừa thêm chữ thừa, và thẻ phím đầu màn chỉ liệt kê vài nút nên không cần. Người dùng yêu cầu bỏ. Phạm vi đã chốt qua hỏi đáp trong chat.

## Quyết định của người dùng

| Phần | Quyết định |
| --- | --- |
| HUD chiến đấu (lô C, `ed7a5de9`, `3b7cec1b`, `bd40b711`, `003edccc`, `75e48793`) | Khôi phục toàn bộ về bản trước 08/12. Giữ tên súng gốc (`813b5f44`) và chấm waypoint cạnh tracker. |
| Thẻ phím đầu màn Factory (lô B, `4246c78f`, `c3656e59`) | Bỏ. Tab Controls trong Journal giữ nguyên. |
| Gợi ý 25/45/75 s với "Answer in the journal [J]" | Giữ bản mới. |
| Prompt "Hold to …" và "[F] Hold to confirm" | Giữ bản mới. |
| Bị đánh khi đang đọc giấy | Giấy vẫn tự đóng và nhớ vị trí cuộn, chỉ bỏ dòng "Document lowered.". |

Quy tắc "Show contextual HUD information" trong `AGENTS.md` mâu thuẫn với phần HUD chiến đấu. Chỉ thị trực tiếp của người dùng được ưu tiên, theo mục đầu của `AGENTS.md`.

## Thay đổi

- **HUD chiến đấu luôn hiện đủ thông tin như ảnh ngày 05/12** [CODE `HUDManager.cs`, `HudLayout.cs`, `SurvivalHotbar.cs`, `SquadHUD.cs`, `SelectedUiTheme.cs`, `SelectedTheme.asset`]:
  - đạn dự trữ "25 / 75";
  - dòng súng phụ;
  - tiêu đề "Grenades";
  - tên Frag, Fire, Medkit, Antidote;
  - chữ "Equip grenade", "Switch type", "Use".

  Khung HUD trở lại 750×348, cỡ chữ HudSmall 28 và HudReserve 53. Màu thanh máu đồng đội và chỉ số nhiễm trùng trở lại cách tô cũ. Đã xoá `CombatClusterRules` và các test của cơ chế ẩn/hiện. Hai thay đổi sau lô C được áp lại: icon súng lấy từ `Weapon.WeaponIcon`, và âm thanh xác nhận trúng.
- **GameScene:** khôi phục 158 trường layout của commit `3b7cec1b` qua Editor API, bằng một script Editor tạm đã xoá. Trước khi ghi, script kiểm tra từng giá trị hiện tại bằng giá trị của `3b7cec1b`: 158/158 khớp, không trường nào lệch hay thiếu. Diff của scene đúng bằng phần đảo ngược của `3b7cec1b`. File `.unity` không bị sửa trực tiếp trên đĩa. Các thay đổi chưa commit của session khác trong GameScene được để nguyên, ngoài commit này.
- **Thẻ phím đầu màn:** đã xoá `CampaignHUD.Guidance.cs`, `OpeningControls` và `ControlsGuide.OpeningCards`. `ControlsGuide.Cards` vẫn cấp dữ liệu cho tab Controls trong Journal [CODE `ControlsGuide.cs`, `TeamInventoryUI.cs`].
- **Reader:** `OnDamageReceived` vẫn ghi vị trí cuộn và đóng giấy, chỉ không gọi `ShowMessage("Document lowered.")` nữa [CODE `CampaignHUD.cs`].

## Kiểm chứng

- Biên dịch qua Unity Skills REST: 0 lỗi `error CS`.
- Edit Mode `FPS.Tests`, job `d5a70171`: **649/650**.
  - Ca lỗi duy nhất là `AudioContentTests.EveryEventHasClipsAndEveryClipFolderHasASourceNote`. Nguyên nhân là một session khác đang xoá `SOURCE.md` mà chưa commit, không thuộc thay đổi này.
  - Số test giảm từ 704 xuống 650 vì đã xoá các ca kiểm tra cơ chế ẩn/hiện và lịch thẻ đầu màn.
  - Test waypoint cạnh tracker và test danh sách thẻ Controls vẫn chạy.
- Save Gate trước và sau khi sửa scene: scene đang mở không bị đánh dấu dirty.

## Chưa kiểm chứng

- Ảnh Game View 1080p và 4K sau khi sửa, và playtest host và client. Cả hai cần Play Mode, mà Play Mode chiếm cửa sổ của người dùng, nên đang chờ người dùng cho phép. Ảnh tham chiếu bố cục đích là [PrepAreaHold-2026-12-05-before-host-1080p.png](PrepAreaHold-2026-12-05-before-host-1080p.png).

## Quy tắc áp dụng

- **Universal Dev Kit** (bản mới, không còn mã duyệt): hỏi chốt phạm vi trước khi sửa. Chỉ `git add` theo tên file. GameScene chỉ đưa phần thay đổi của task vào index.
- **AGENTS.md:** sửa scene qua Editor API, chạy Save Gate, không vào Play Mode khi chưa được phép.

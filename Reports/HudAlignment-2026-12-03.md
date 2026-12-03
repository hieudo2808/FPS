# Căn lề HUD dưới: hotbar, hàng vũ khí, máu/nhiễm trùng

Task UDK: `hud-alignment-pass` (bugfix, spec duyệt mã B70145, mockup duyệt 2026-12-03).

## Skill đã đọc và quy tắc đã áp dụng
- `universal-dev-kit`: spec OpenSpec, duyệt trong chat, rồi mới sửa. Commit theo tên file, chỉ file của task.
- `unity-mcp-ui-layout` (repair mode, UGUI, layout-only):
  - Sửa cấu trúc và vị trí, không đổi asset.
  - Kiểm tra ở độ phân giải chính và một tỉ lệ khác (1024×768).
- `game-ui-ux`: neo theo cạnh và căn theo cột, không đặt pixel tuyệt đối theo màn hình.
- `unity-ui-specialist`: layout chạy trong `RefreshPresentation` (chỉ khi dữ liệu đổi), không chạy mỗi frame.
- `unity-skills`: điều khiển Editor qua REST (`asset_refresh`, `editor_execute_menu`, `scene_save`, `scene_get_info`, `test_run_by_name`).
- CLAUDE.md:
  - Thứ tự duyệt Flow → Mockup → Code: mockup chụp thật trong Unity được duyệt trước khi sửa code.
  - Save Gate: scene sạch trước và sau. Lần lưu từ menu để lại cờ dirty, nên đã `scene_save` lại; `isDirty=false`.
  - Không đổi màu, font, cỡ chữ, sprite hay chữ hiển thị.

## Đã thay đổi
| Phần | Trước | Sau | Bằng chứng |
|---|---|---|---|
| Cột hotbar | x 0 / 205 / 416 / 590, rộng 160 | 4 cột đều 187.5 | [SCENE GameScene] |
| Icon | Khung 70×68, pivot góc trái trên nên sprite dính góc | Giữ tỉ lệ trong 80×60. Cặp icon + số căn giữa cột, cùng đường tâm y 82 | [CODE SurvivalHotbar.cs `PlaceColumn`] |
| Số đếm "×n" | Cố định +78 so với mép khung | Cách icon 10, cả cặp căn giữa (tính theo bề rộng chữ, số 2 chữ số vẫn giữa) | [CODE SurvivalHotbar.cs] |
| Nhãn Frag/Fire/Medkit/Antidote | Căn trái, lệch +16 hoặc +0 | Căn giữa cột. Dấu "›" cách mép chữ 2 | [SCENE] [CODE] |
| Gợi ý phím | "4 Use"/"5 Use" căn trái; "3 Switch type" giữa đoạn 0..370 | "3 Switch type" giữa nhóm lựu đạn 0..375 có vạch hai bên; "4 Use"/"5 Use" giữa cột; hàng phím cách hàng nhãn 8 (trước là 2) | [SCENE] |
| "G Equip grenade" | Bắt đầu ở x 165 | Kết thúc đúng mép phải nhóm lựu đạn (375). Thêm cờ `alignEnd` cho `Hint` | [CODE SurvivalHotbar.cs] [SCENE] |
| Gợi ý khi ngắm lựu đạn | x 0 và 175 | "Throw"/"Cancel" căn giữa từng cột lựu đạn | [SCENE] |
| Tên vũ khí | `keyWidth + 139`, dính icon súng | `keyWidth + 151` | [CODE HUDManager.cs `FitWeaponBindings`] |
| Icon vũ khí | Tâm lệch 3 so với ô phím | Tâm trùng tâm ô phím | [CODE HUDManager.cs] |
| Icon máu | 56×56, sprite 32×27 bị kéo dọc, tâm lệch 4.4 so với số "100" | 56×47.25, giữ tỉ lệ, tâm trùng tâm chữ số | [SCENE] |
| Icon và chữ nhiễm trùng | Icon tâm x 60, chữ x 88 | Icon tâm x 68 (thẳng icon máu), chữ x 104 (thẳng số "100") | [SCENE] |

Khác với chữ trong spec (cần chủ dự án biết):
- Hai tên vũ khí cùng bắt đầu ở `keyWidth + 151`. Spec ghi "cả hai tên cách icon 12".
  - Khung icon súng phụ chỉ rộng 96 (súng chính 120), nên súng phụ cách 36.
  - Mockup đã duyệt cũng như vậy.
- Medkit/Antidote/Aim hint vốn không có vạch hai bên, nên không có object nào bị tắt hay xoá.

## Kiểm tra đã chạy
- Compile: thành công, không `error CS` từ file của task này.
- Đo rect lúc chạy (script tạm `TmpHudDump`, đã xoá), 43 phép đo đều đạt ở 1024×768, 1920×1080, 3840×2160 [PLAYTEST rect dump]:
  - Khoảng cách cột 187.5.
  - Cặp icon + số và nhãn căn giữa cột (sai số ≤ 1).
  - Tâm số "×n" lệch tâm icon 0.12 hoặc −0.06.
  - Icon cách số 10. Vòng tiến độ ở giữa icon. Dấu "›" cách chữ 2.
  - Hàng nhãn cách hàng phím 8.
  - 5 gợi ý phím căn giữa đúng vùng (kể cả 2 gợi ý khi ngắm, đo khi đang ẩn). "Equip grenade" kết thúc ở 375.
  - Tên súng cách icon 12, icon súng ở giữa ô phím.
  - Icon máu đúng tỉ lệ 32/27, tâm trùng chữ số. Hai icon cùng tâm x, hai chữ cùng mép trái.
  - File: `Reports/UiAudit-2026-12-03/hud-dump-*.txt`.
- Test Play Mode (host + client, peer `Builds/CampaignPeer` build lại từ code mới lúc 16:2x, Succeeded, 0 lỗi):
  - `HudReviewCapture.CaptureGameplayHud`: Passed (166.6 s).
  - `HudReviewCapture.CaptureChaptersAndAds`: Passed (253.4 s).
- Ảnh sau so với mockup đã duyệt: 0 pixel khác trong vùng WeaponPanel và HealthPanel ở 1080p và 4K [PLAYTEST screenshot].
- Ảnh sau so với ảnh trước (ảnh "sau" của đợt 4, cùng code HUD), ngoài vùng WeaponPanel/HealthPanel (ngưỡng > 24/255):
  - Khác biệt chỉ do thời điểm chạy: toast "Interaction interrupted…" (busy 4K), toast "Checkpoint restored" (2 ảnh reader), ô Time debrief (01:19 so với 01:31).
  - Ảnh Northbridge khác vài chục đến vài trăm pixel rải rác trong cảnh.
- Ảnh client (`client-explore-1920x1080`) cũng hiện layout mới.

## Chưa kiểm chứng / lưu ý
- Số 2 chữ số ("×10") và đổi phím sang tên dài chưa chạy thật. Code tính theo bề rộng chữ nên vẫn căn giữa [INFERENCE].
- Playtest tay (đổi lựu đạn, ngắm và huỷ, dùng medkit/antidote xem vòng tiến độ, đổi súng) chưa làm. Bằng chứng host + client hiện có là 2 test chụp ảnh tự động.
- Trong lúc làm, một phiên Codex khác đang sửa nhiều file trong cùng thư mục (task `campaign-session-recovery`, `tank-audio-profile`), gồm cả `HudReviewCapture.cs` (16:37). Bản đó hiện báo lỗi CS0119 ở dòng 455. Task này không đụng các file đó.
- Ảnh review nằm trong `Reports/UiAudit-2026-12-03/` (gitignore). Sẽ xoá sau khi chủ dự án xem xong.

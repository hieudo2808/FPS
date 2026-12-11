# Gộp nhánh Outbreak (`codex/factory-film-35mm-unity`) vào `main` — 11/12/2026

Áp dụng:
- AGENTS.md: dùng Editor sẵn có qua REST; Save Gate trước và sau mỗi lần sửa; dừng khi scene bẩn; báo cáo tiếng Việt trong `Reports/`; ghi rõ nguồn.
- Hướng dẫn chung: chạy nền, không đưa cửa sổ lên trước, không vào Play Mode khi chưa được phép.
- Phương án người dùng đã chốt ngày 10–11/12: giữ Unity 6000.5.6f1; ưu tiên giữ phần việc của nhánh; dựng lại theo kiểu prefab-first của refactor `c5766b3f`; nút menu dùng Animator thay `SurvivalMenuItem`; tạo một merge commit.

## 1. Trước khi merge

Phần WIP trên `main` đã được commit thành 4 commit riêng trước khi merge:

| Commit | Nội dung |
|---|---|
| `d8ef9976` | Kết nối qua Unity Relay, báo lỗi khi không tới được relay (kèm test) |
| `4ccd3b6e` | Viền mục tiêu đang theo dõi, tín hiệu đồng đội |
| `c1b86aac` | Chuyển mesh và timeline insertion, chỉnh rotor Mi24 và helipad |
| `ba70b73a` | Báo cáo FB-02, FB-06/07/09, SA |

Còn để ngoài, không thuộc phần game: thư mục `GameThesisDoc/` (file luận văn và file sinh ra khi build LaTeX) và việc xoá `README.md`.

## 2. Phần lấy và phần bỏ của nhánh

**Bỏ:**
- Toàn bộ commit `d3aa1929` (hạ xuống Unity 6000.0.40f1 cùng package và dữ liệu nướng sẵn).
- Hai báo cáo về việc hạ phiên bản.
- `ThirdParty/UIKit/UI` (42 file, không nơi nào tham chiếu), `Sofa.mat`, đổi shader của `Helipad.mat`.
- Các font Teko và LiberationSans bị lưu lại do khác phiên bản Unity.
- Script dựng tạm `TacticalUiWorkshop*`, `UiVisualVerification`.
- Các class main đã xoá: `SurvivalMenuItem`, `HighContrast`, `CampaignWaypointPlayModeTests`.

**Giữ nguyên của nhánh:**
- 22 sprite `Sprites/Outbreak` và font PT Sans Pro (`Fonts/Outbreak`).
- `FactoryGameplayPostProfile` (phim 35 mm) và layer 12 `GameplayPostFX`.
- 7 báo cáo ngày 09/12, giữ làm lịch sử.

**Code** (chỉ giữ phần dữ liệu và logic, bỏ code đặt vị trí):
- `HUDManager`: thêm `healthMaxCaption`, thanh nhiễm, icon cảnh báo đạn, vệt sáng súng đang cầm; ẩn HUD khi đang xem đồng đội.
- `SurvivalHotbar`: khung chọn cho cả 4 ô; ẩn khi bị hạ; tự thu nhỏ khi màn hẹp.
- `CampaignStatusUI`: bảng Downed và Spectating.
- `ConfirmDialogView`: viền và icon cảnh báo theo `Destructive`.
- `SelectedUiTheme`: thêm 5 màu menu Outbreak.
- `InputManager.MenuBackPressed` cho phím Esc.
- Bảng nhiệm vụ rộng 476 px: thay `CombatHudArt` (main đã xoá) bằng hàm `PlaceInTracker`.
- Lobby: dòng "Open slot" nằm trên 4 dòng đặt sẵn của main.

## 3. Dựng lại giao diện trên cấu trúc của main

Một script Editor tạm (`Assets/Editor/OutbreakAuthoringPass.cs`) được chạy đúng một lần qua REST (`editor_execute_menu`), sau đó đã xoá. Thông số lấy từ ba script dựng tạm của nhánh: `TacticalUiWorkshop.Outbreak`, `.OutbreakHud`, `.OutbreakOverlays`.

| Phần | Nơi sửa | Ghi chú |
|---|---|---|
| Màn hình title, Play Online | `MainMenu.unity` | Backdrop, BroadcastTitle, logo, 3 nút Load Game / Setting / Quit, chọn khi rê chuột (EventTrigger → `Selectable.Select`) |
| Lobby | `LobbyScene.unity`, `PlayerEntry_Tactical.prefab` | Khung 912×488; Ready và Deploy vẫn nằm trong `ActionButtonsRow` (HLG) của main; đã xoá `OpenSlotsRow` |
| Settings | `SettingsPanel.prefab` | Tab có `ActiveTabFill`, slider, dropdown, phím bấm chia 2 cột |
| Hộp xác nhận | `ConfirmDialog.prefab`, `LeaveConfirmPanel` trong `GameScene` | Gắn `confirmOutline` và `warningIcon` |
| Pause | `GameScene.unity` | Giữ `VerticalLayoutGroup` của main; khoảng cách của nhánh chuyển thành padding (35/35/21/33), spacing 9 và chiều cao LayoutElement |
| HUD | `GameScene.unity` | Máu, vũ khí, hotbar giữa đáy màn hình, bảng nhiệm vụ (chi tiết bên dưới) |
| Downed, Spectating | `GameScene.unity` | Gắn 5 field của `CampaignStatusUI` |
| Hậu kỳ | `GameScene.unity`, 4 prefab người chơi | Volume `Global Volume - Factory Gameplay` (layer 12, global, weight 1, priority 0). Mỗi camera chỉ có một `PostProcessLayer`, mask 4160 (FirstPerson + GameplayPostFX) |

Chi tiết phần HUD:
- `HealthRow` (HLG) căn dưới-trái.
- Mỗi dòng vũ khí là một HLG mới.
- `AmmoRow` (HLG) căn phải-dưới.
- Dòng trạng thái đạn là HLG gồm icon cảnh báo và chữ.

Nút menu (thay `SurvivalMenuItem`): Transition = Animation, Animator chạy theo thời gian thực (`UnscaledTime`), dùng 5 controller trong `UI/Content/Animations/Outbreak/`. Các chi tiết sau nhằm giữ đúng hiệu ứng cũ:
- Phần hình được bọc trong con `Visual`, để hiệu ứng rung 0,16 s khi bấm không lệch vị trí nút.
- Trạng thái Pressed chơi hết đoạn rung rồi mới chuyển trạng thái (có exit time).
- Nhãn mà code tự tô màu (Ready, Deploy, nút xác nhận, tab Settings) dùng controller không đụng tới màu chữ.

## 4. Khác so với bản của nhánh (suy luận, chưa xem bằng mắt)

- Vị trí trong hàng HUD do LayoutGroup của main tính, nên có thể lệch vài pixel so với toạ độ tuyệt đối của nhánh. Ví dụ icon loại đạn căn theo đáy hàng thay vì nằm giữa.
- Bên trong ô hotbar, main dùng cột: `IconCountRow` (HLG) và nhãn. Kích thước icon 52×44, số lượng 36×28 và nhãn 88×24 do mình đặt, không lấy từ nhánh.
- Phím tắt trên hotbar: ô phím được đưa vào làm cha của chữ phím, rộng 30×22.
- Theo phương án đã chốt, bật "Reduce motion" sẽ không tắt hiệu ứng rung 0,16 s.

## 5. Kiểm chứng

Kết quả:
- Biên dịch: 0 lỗi, cả sau khi merge code lẫn sau khi xoá script tạm (`debug_get_errors`, `Logs/Editor.log`).
- Script dựng chạy hết, ghi `DONE` vào log tạm `.udk-probe/outbreak-authoring.log`.
- Test Edit Mode: 1308/1315 đạt, 5 bỏ qua, 2 lỗi, cả hai có từ trước merge:
  - `AudioContentTests.EveryEventHasClipsAndEveryClipFolderHasASourceNote`: thiếu `Audio/Content/Weapons/SOURCE.md`, do commit refactor `c5766b3f` trên main đã xoá file này.
  - `SkillDocumentationConsistencyTests.RootSkillDoc_ShouldStayWithinByteBudget`: test nằm trong package UnitySkills, không thuộc dự án.
- Save Gate: `GameScene` không bẩn trước và sau; `MainMenu` và `LobbyScene` được mở thêm, lưu rồi đóng ngay trong script.

Chưa làm (cần Play Mode và lấy foreground, đang chờ người dùng cho phép):
- Ảnh Game view trước và sau ở 1080p và 4K cho title, Play Online, lobby, settings, pause, hộp xác nhận, HUD, Downed và Spectating.
- Test host và client cho lobby, Downed, Spectating và Esc.

Cần mắt người kiểm tra (mục 4): bố cục HUD sau khi chuyển sang LayoutGroup, và hiệu ứng rung khi bấm.

# QA Play Mode và ảnh Game View ngày 08/12/2026

Kiểm tra sáu task đã duyệt trên Unity 6000.5.6f1. Host chạy trong Editor và client chạy bản Development qua loopback với callback duyệt kết nối của game. Harness thiết lập trực tiếp những mốc cần kiểm tra, gồm chương, pha, vị trí, đạn và một số bit nhiệm vụ. Hai peer vẫn chạy logic runtime và truyền trạng thái qua NGO. Những lượt này chưa thay thế lượt chơi campaign liền mạch.

## Kiểm tra chờ người dùng xác nhận

| Task | ID trong `checks.json` | Kết quả | Bằng chứng |
| --- | --- | --- | --- |
| balance-batch-1 | `host-client-balance-playtest` | FAIL | Odin của client hiển thị 100+100 thay vì 100+0 ngay sau đổi giá. Đổi qua Classic rồi về Odin làm client khớp server. RPC thùng ưu tiên súng chính, tỉ lệ tăng nhiễm và số thùng theo cỡ đội đều đạt. |
| balance-batch-1 | `prompt-captures-1080p-4k` | PASS | Ngắm trực tiếp giá Odin và thùng Factory để hiện “Take Odin” và “Primary ammo” ở 1080p và 4K. |
| balance-batch-1 | `telemetry-first-runs` | not automatable trong lượt này | CSV có cặp `tank_active` và `tank_end` cho hai người sau kích hoạt trace từ fixture. Còn lượt đánh Tank thật cho đội 1–4 người, số hit thực và dữ liệu DDA. |
| tech-batch-4 | `host-client-build-id-smoke` | PASS | Editor ghi `id=editor`; client ghi `id=7f04aec2a8c6-dirty`; host ghi `client=1 build=0.1+7f04aec2a8c6-dirty protocol=17 -> Approved`. |
| tech-batch-4 | `director-benchmark-four-peers` | not automatable trong lượt này | Analyzer self-test đạt. Quy trình benchmark mặc định cần chín lượt Relay, mỗi lượt warm-up 30 giây và đo 60 giây. Hướng dẫn yêu cầu đóng Editor để thu số liệu so sánh được. [Quy trình](../Tools/DirectorBenchmark/README.md) |
| tech-batch-4 | `navmesh-zombie-playtest` | not automatable trong lượt này | CSV hiện có ghi 22/26 hướng `PathComplete`. Bốn hướng `PathPartial` ở `workshop-annex-stairs` và `static-hangar-v1-half` còn cần zombie chạy thực địa. [NavMesh probe](NavMeshProbe-2026-12-08.csv) |
| campaign-content-qa | `host-client-playtest-deferred` | not automatable đầy đủ trong lượt này | Đồng hồ Factory/B2 dừng rồi chạy tiếp trên cả hai peer, Journal lưu cue đã hiện và host/client cùng nhận mask B2 bằng 5. Còn xác nhận panel client vẽ đúng mask, chuỗi cue đầy đủ và tuyến chơi từ đầu đến cuối. |
| qa-ui-session-exits | `host-client-playmode` | not automatable đầy đủ trong lượt này | Host dùng End session từ debrief thua, cả hai về MainMenu và client nhận `HostEndedSession`. Overlay hiện khi đứt link thật trong fixture. Còn debrief thắng, Retry, Esc/Cancel, Leave ở lobby, popup lý do, Retry save và phục hồi slot. |
| qa-ui-session-exits | `standalone-host-window-close` | FAIL | Hai player đã kết nối, gửi WM_CLOSE thành công và host thoát. Sau 12 giây client vẫn ở MainMenu của fixture, còn báo kết nối và chưa ghi `HostEndedSession`. Lặp lại hai lượt. |
| qa-ui-session-exits | `captures-1080p-4k` | not automatable đầy đủ trong lượt này | Có cặp ảnh sau thay đổi cho debrief, xác nhận End session, overlay reconnect và toast lỗi lưu. Còn ảnh trước thay đổi, xác nhận Leave ở lobby và Retry save. |
| qa-ui-hud-guidance | `host-client-playmode` | FAIL | Host hiện keycap thật, prompt Hold hiện trước khi giữ, Journal lưu radio và marker B2 trỏ đúng vùng boarding. Reader đang mở chặn đầu vào di chuyển. |
| qa-ui-hud-guidance | `captures-1080p-4k` | not automatable đầy đủ trong lượt này | Có ảnh sau thay đổi của thẻ hướng dẫn, Hold và marker B2. Còn ảnh trước thay đổi và các góc gameplay phía client. |
| qa-ui-hud-layout | `waypoint-play-mode` | PASS | Chấm Factory Power của host hiện đúng vị trí chiếu, sai số 0,00 px. Lượt `CampaignWaypointPlayModeTests.VerifyFactoryWaypointAfterFix` đạt 1/1 và kiểm cả hai nhánh ở 1080p, 4K và 4:3. |
| qa-ui-hud-layout | `host-client-playmode` | FAIL | Khung combat trên host nằm trong màn hình và hai cụm tách nhau. Ảnh hiện chữ quick-use bị rút thành “Equi…” và “Switc…”. Còn chạy đủ các trạng thái trên client. |
| qa-ui-hud-layout | `captures-1080p-4k` | not automatable đầy đủ trong lượt này | Có ảnh sau thay đổi của cụm combat và waypoint host ở hai độ phân giải. Còn ảnh trước và các trạng thái đạn thấp, nạp đạn, đổi súng trên cả hai peer. |

## Bằng chứng cụ thể

- **Đạn giá súng.** Hai lần thử cùng kết quả. Mỗi actor có 10+40 trên sức chứa 100 khi cầm Vandal. Server nhận pickup Odin và giữ 100+0 trên sức chứa 200 cho host lẫn client. Client nhìn thấy 100+100 cho đến khi đổi qua súng phụ rồi quay lại. [Xử lý thay súng](../Assets/FPS/Features/Weapons/Runtime/WeaponManager.cs#L199) · [Áp dụng đạn từ server](../Assets/FPS/Features/Weapons/Runtime/WeaponManager.cs#L488)
- **Thùng và frag.** Khi host cầm Classic, RPC `Factory_2_0` đánh dấu thùng đã nhận và thêm 38 viên cho Vandal, 0 cho Classic. Registry runtime có 3/6/9/12 thùng thường theo đội 1–4 ở cả ba chương, tính cả thùng chọn thưởng B2. Hai thùng Tank hiện khi fixture thiết lập pha Active với đội hai người và cả hai ẩn khi thoát pha. Hàm sát thương ở tâm cho 100/135/170/205 với hệ số zombie thường. Chưa đo một vụ nổ trên zombie đang sống. [RPC cấp đạn](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs#L954) · [Quy tắc supply](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.Supply.cs#L55) · [Frag](../Assets/FPS/Features/Survival/Runtime/SurvivalDamage.cs#L20)
- **Nhiễm và Tank CSV.** Client tăng từ 35,000 lên 35,716 khi giá trị server tăng từ 35,022 lên 35,726 với tốc độ 0,100 điểm/giây. Lượt trace thiết lập sẵn có hai hàng start và hai hàng end. Hàng end chứa tỉ lệ đạn, số hit 0, thời lượng, ID encounter và kết quả `qa-fixture`. [Nguồn tăng nhiễm](../Assets/FPS/Features/Characters/Player/Runtime/PlayerInfectionController.cs) · [Định dạng trace](../Assets/FPS/Features/Missions/Runtime/BalanceTrace.cs)
- **Cao trào và Journal.** Ở Factory, cả hai đồng hồ giữ khoảng 56 giây lúc vắng người và giảm hơn một giây sau khi host quay vào. B2 lượt hai có các mốc 86,91 → 86,87 → 85,56 giây phía server, và 86,96 → 86,87 → 85,87 phía client. Cả hai Journal có cue “Mason: B2. Not on any floor plan. Eyes up. It's too quiet.” sau khi hai peer hiện cùng phụ đề. [Điều kiện dừng đồng hồ](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs#L497) · [Journal](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.cs#L328)
- **Power và Hold.** Panel host cập nhật 3 → 5 và client nhận mask 5. Sau khi seed đủ điều kiện của Lab Transmit, yêu cầu ngoài tầm giữ không mở hold phía server và HUD không xuất hiện “Sending…”. Trước khi bấm ở Factory, prompt hiện “[F] Hold to pull the production lever”, hold 2,0 giây. [Cập nhật panel](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.Reader.cs#L237) · [Tạo prompt](../Assets/FPS/Features/Missions/Runtime/CampaignInteractable.cs#L72)
- **Reader.** Log ghi `reader=True screen=Document GameplayInputBlocked=True` khi mở delivery manifest trên host. Khi cờ này bật, `PlayerMovement` xóa đầu vào di chuyển trước khi đọc input. Cần tách di chuyển khỏi các hành động vẫn bị khóa trong lúc đọc. [UI stack](../Assets/FPS/Features/UI/Runtime/UiStateStack.cs#L127) · [Movement](../Assets/FPS/Features/Characters/Player/Runtime/PlayerMovement.cs#L281)
- **B2 waypoint.** Khi `evidenceTransmitted=true`, marker hiện với đích (149,19, −18,00, 302,89) khớp tâm sàn vùng boarding. Tracker vẫn báo “Route unavailable” ở vị trí test, và marker hiện “B2 freight lift”. Còn kiểm chứng tính liên tục của đường dẫn qua cửa trong lượt chơi tự nhiên. [1080p](QA-Pass-2026-12-08/b2-waypoint-1080.png) · [4K](QA-Pass-2026-12-08/b2-waypoint-2160.png)
- **Reconnect.** Editor đổi vai làm client, fixture dừng process host loopback và client hiện “Connection to the host lost / Reconnecting… 1:00 / [Esc] Return to menu”. Reservation và join code được dựng để kiểm UI khi đứt kết nối. Chưa kiểm việc Relay nối lại thành công. [1080p](QA-Pass-2026-12-08/reconnect-1080.png) · [4K](QA-Pass-2026-12-08/reconnect-2160.png)
- **Cụm combat.** Ở 3840×2160, WeaponPanel có rect (2720, 80, 1040, 500) và HealthPanel (80, 80, 860, 340). Hai rect nằm trong vùng màn hình và không chồng nhau. Chữ “Equi…” và “Switc…” xuất hiện trên ảnh HUD ở dạng cụt. [1080p](QA-Pass-2026-12-08/cluster-1080.png) · [4K](QA-Pass-2026-12-08/cluster-2160.png)

## Ảnh Game View

| Trạng thái sau thay đổi | 1920×1080 | 3840×2160 |
| --- | --- | --- |
| Debrief thua, Retry và End session | [1080p](QA-Pass-2026-12-08/debrief-1080.png) | [4K](QA-Pass-2026-12-08/debrief-2160.png) |
| Hộp xác nhận End session | [1080p](QA-Pass-2026-12-08/leave-confirm-1080.png) | [4K](QA-Pass-2026-12-08/leave-confirm-2160.png) |
| Overlay reconnect của client | [1080p](QA-Pass-2026-12-08/reconnect-1080.png) | [4K](QA-Pass-2026-12-08/reconnect-2160.png) |
| Toast lỗi lưu được kích bằng `CampaignSaveNotice` | [1080p](QA-Pass-2026-12-08/save-toast-1080.png) | [4K](QA-Pass-2026-12-08/save-toast-2160.png) |
| Điều khiển trực tiếp ở đầu Factory | [1080p](QA-Pass-2026-12-08/hints-1080.png) | [4K](QA-Pass-2026-12-08/hints-2160.png) |
| Prompt Hold trước khi nhấn | [1080p](QA-Pass-2026-12-08/hold-1080.png) | [4K](QA-Pass-2026-12-08/hold-2160.png) |
| Cụm combat Factory | [1080p](QA-Pass-2026-12-08/cluster-1080.png) | [4K](QA-Pass-2026-12-08/cluster-2160.png) |
| Chấm Factory Power | [1080p](QA-Pass-2026-12-08/waypoint-1080.png) | [4K](QA-Pass-2026-12-08/waypoint-2160.png) |
| Đích B2 sau khi truyền bằng chứng | [1080p](QA-Pass-2026-12-08/b2-waypoint-1080.png) | [4K](QA-Pass-2026-12-08/b2-waypoint-2160.png) |
| Prompt giá Odin | [1080p](QA-Pass-2026-12-08/rack-prompt-1080.png) | [4K](QA-Pass-2026-12-08/rack-prompt-2160.png) |
| Prompt thùng đạn khi cầm Classic | [1080p](QA-Pass-2026-12-08/crate-prompt-1080.png) | [4K](QA-Pass-2026-12-08/crate-prompt-2160.png) |

## Hunk cho chủ sở hữu Weapon.cs

`Weapon.cs` nằm trong phạm vi `tech-batch-2`. Suy luận từ giá trị client bằng đúng đạn mặc định của Odin và đường khởi tạo tại `Start()`: lần kích hoạt đầu có thể ghi đè gói đạn đã áp dụng từ server. Hunk đề xuất giữ đạn đã áp dụng. Cần tái chạy ca pickup với peer Development sau khi tích hợp để kiểm tra thứ tự cập nhật giữa lựa chọn súng và đạn. [Mã khởi tạo](../Assets/FPS/Features/Weapons/Runtime/Weapon.cs#L127) · [Mã áp dụng đạn](../Assets/FPS/Features/Weapons/Runtime/Weapon.cs#L1187)

```diff
--- a/Assets/FPS/Features/Weapons/Runtime/Weapon.cs
+++ b/Assets/FPS/Features/Weapons/Runtime/Weapon.cs
@@ -73,6 +73,7 @@
         private bool reportedReload;
         private int currentAmmo;
         private int reservedAmmo;
+        private bool hasAuthoritativeAmmoState;

         private bool canShoot = true;
         private double autoNextFireTime;
@@ -135,8 +136,11 @@
                 return;
             }

-            currentAmmo  = weaponData.magazineSize;
-            reservedAmmo = weaponData.totalAmmo - currentAmmo;
+            if (!hasAuthoritativeAmmoState)
+            {
+                currentAmmo = weaponData.magazineSize;
+                reservedAmmo = weaponData.totalAmmo - currentAmmo;
+            }
             ReportCombatTelemetry();
         }

@@ -1186,6 +1190,7 @@

         public void SetLocalAmmoState(int magazineAmmo, int reserveAmmo, bool reloading)
         {
+            hasAuthoritativeAmmoState = true;
             bool canPresentCombat = HasCombatPermission();
             if (!canPresentCombat)
                 SetCombatAvailability(false);
```

## Kiểm thử và dọn dẹp

- Bản peer `7f04aec2a8c6-dirty` có `buildId` trong `build-result.txt`. Unity ghi `Succeeded`, 348 giây, 2 errors và 23 warnings trong báo cáo build. REST hết hạn khi chờ menu, sau đó kết quả build và log khởi động trên peer xác nhận bản mới chạy được.
- Play Mode hai lượt host/client `c36a6106` và `598c1d9f` đều chạy được 1/1 harness. Lượt hai vượt cửa sổ polling 287 giây, truy vấn lại trả `completed`, 1/1. Từng kiểm tra sản phẩm dùng kết quả `[QaPass]` riêng trong bảng.
- Waypoint gốc `5fb100e6` đạt 1/1 trong 141 giây. Lượt đo thùng và Reader `5dd51456` đạt 1/1 trong 165 giây. Lượt chụp prompt theo hướng ngắm thật `c8d04771` đạt 1/1 trong 112 giây. Đã kiểm kích thước và CRC của 22 PNG.
- Self-test của hai analyzer Balance Trace và Director Benchmark đều đạt.
- Sau khi xóa harness, probe và hai tệp meta, Editor refresh với 0 lỗi C# mới. Một lượt Edit Mode filter `FPS.Tests` đạt 624/625, không skip, job `5b3bfd3f`. Ca trượt duy nhất là `AudioContentTests.EveryEventHasClipsAndEveryClipFolderHasASourceNote` do `Assets/FPS/Features/Audio/Content/Weapons/SOURCE.md` đã bị xóa trong working tree trước đợt QA. XML cùng lượt ghi 256/256 ca thuộc 14 suite liên quan, gồm Balance 55/55, Tech 18/18, Benchmark Config 9/9, Hud Guidance 21/21, Hud Layout 55/55 và hai suite Session Exit 38/38.
- Save Gate của Unity Skills chạy trước và sau kiểm thử. Các fixture phục hồi checkpoint, bản `.previous`, `.tmp` và lựa chọn độ phân giải Game View. `GameScene` sạch trong Editor; Git vẫn có đúng hunk 7 dòng xóa đã tồn tại trước đợt QA. `ProjectSettings` và `UserSettings` không có thay đổi Git. Bản peer trong `Builds/` là build kiểm tra có probe opt-in.
- Đã đánh dấu ca waypoint host ở lô C và mục ghi nhận các kiểm tra thủ công ở lô A. Các mục cần lượt chơi thật hoặc ảnh trước thay đổi vẫn mở. Đợt này chỉ commit báo cáo và ảnh QA.

## Lượt sửa

Lượt Play Mode `33b7b66e` đạt **1/1 harness, 4/4 ca hồi quy**. Host dùng bản Windows Development `bd40b711655d-dirty`, build lúc 06:03:16 UTC, client chạy trong Editor. Cả hai ở cùng phiên GameScene qua loopback và dùng callback duyệt kết nối của game. Fixture khởi tạo các vị trí, nhân vật và trạng thái cần thiết cho bốn ca.

| Ca | Kết quả | Commit | Bằng chứng |
| --- | --- | --- | --- |
| Đổi Odin tại giá | PASS | `9ff231f2` | Host thấy 100+0. Server ghi 100+0 cho client. Mẫu client trong Update đầu là 100+100. Khung HUD đầu tiên vẽ Odin đã hiện 100+0, sau đó ổn định ở 100+0, không cần đổi súng lại. |
| D6-03, host đóng cửa sổ | PASS | `2222af67` | `PostMessageW(WM_CLOSE)` thành công. Host ghi “Window close: notifying 1 client(s) before quitting.” Client đóng kết nối, về MainMenu, ghi `HostEndedSession` và hiện “The host ended the session.” mà không đổi sang Reconnecting. Editor lần đầu quan sát tiến trình host đã thoát tại 2,62 giây. Mốc quan sát này có thể gồm thời gian client tải MainMenu. Mã chờ gửi 0,5 giây theo thời gian thực. |
| D2-02, điều khiển khi đọc giấy | PASS | `e830ccce` | Cả hai peer di chuyển, xoay góc nhìn, nhận đầu vào ngắm và bắn giảm đạn trong lúc giấy vẫn mở. Sát thương do server áp dụng đóng giấy và hiện “Document lowered.” trên cả hai peer. Giấy dùng chế độ cho gameplay đi qua. Terminal vận hành giữ focus theo cơ chế của thiết bị. |
| Nhãn quick-use | PASS | `bd40b711` | Cả hai ảnh client cho thấy “Equip” và “Switch” đầy đủ, tách khỏi keycap 8 đơn vị canvas. Ở cả hai độ phân giải, Equip dùng 61,4/65,0 và Switch dùng 70,3/74,0 đơn vị chiều rộng. [1080p](QA-Pass-2026-12-08/quick-use-fixed-1080.png) · [4K](QA-Pass-2026-12-08/quick-use-fixed-2160.png) |

Hai lượt chẩn đoán dùng helper `Process.CloseMainWindow()` thấy host thoát ngay và log thiếu dấu mốc quit gate. Lượt chốt gửi thông điệp Windows trực tiếp và quan sát cả gate lẫn kết quả ở client. Bản cuối chạy đường `Application.wantsToQuit` của game, gửi thông báo tin cậy trong lúc kết nối còn hoạt động và giữ lý do disconnect NGO cho peer còn kết nối. [Xử lý đóng host](../Assets/FPS/Features/Networking/Runtime/NetworkGameManager.cs#L1611) · [Client xử lý thông báo](../Assets/FPS/Features/Networking/Runtime/NetworkGameManager.cs#L987)

### Kiểm chứng và dọn dẹp

| Task | Lỗi C# | Edit Mode `FPS.Tests` | Suite trong phạm vi | Exit của `verify --allow-dirty` |
| --- | ---: | ---: | ---: | --- |
| `qa-ui-session-exits` | 0 | 628/629 (`d2b260b1`) | 50/50 | 0 |
| `qa-ui-hud-guidance` | 0 | 629/630 (`dda94d19`) | 36/36 | 1, còn 3.2 và 3.3 |
| `qa-ui-hud-layout` | 0 | 631/632 (`1d404aaf`) | 57/57 | 1, còn 3.3 |

- Lượt `verify` của lô A chạy lại Edit Mode `c55a8f7f`, đạt 631/632 và 50/50 ca thuộc phạm vi. Ba xác nhận thủ công của lô A vẫn chờ người dùng.
- Ca trượt duy nhất trong các lượt Edit Mode là `AudioContentTests.EveryEventHasClipsAndEveryClipFolderHasASourceNote`, do `Assets/FPS/Features/Audio/Content/Weapons/SOURCE.md` đã bị xóa trước lượt này.
- Bản Development cuối build trong 58 giây với 0 lỗi và 27 warning. Hai PNG đã được xem, kiểm kích thước và CRC. Ảnh chụp sau ca Reader nên súng còn 99+0 sau phát bắn, khác thời điểm đo đổi giá.
- Đã xóa hai tệp harness và probe cùng meta, compile sạch và chạy Save Gate. SHA-256 của GameScene khớp giá trị trước lượt chạy. Fixture khôi phục checkpoint, bản `.previous`, `.tmp` và lựa chọn Game View.
- Các mục thủ công ngoài bốn ca vẫn mở, gồm lượt Relay, các nhánh debrief/lobby và Retry save, chuỗi hướng dẫn/Journal, và toàn bộ ma trận HUD ở hai vai trò khi ít đạn, nạp đạn và đổi súng.
- Quy trình áp dụng gồm Universal Dev Kit, Unity-Skills, Unity Build Pipeline, Netcode Programmer, Game QA Tester, Unity C# Scripting và Unity UI Specialist. Dùng chung khóa Editor, giữ máy chủ quyết định trạng thái, biên dịch và lưu bằng chứng theo từng task.

### Hunk bàn giao cho mã đầu vào

Khi giấy mở, phím Interact thô vẫn điều khiển thao tác trên giấy. Suy luận từ mã: nếu đang nhìn vật thể trong tầm, cùng lần nhấn có thể đến cả tương tác thế giới. Hunk ngoài phạm vi các tệp đã sửa dành phím Interact cho tài liệu trong lúc mở. HUD vẫn đọc action trực tiếp để xử lý đặt giấy xuống. [InputManager](../Assets/FPS/Features/Input/Runtime/InputManager.cs#L302)

```diff
--- a/Assets/FPS/Features/Input/Runtime/InputManager.cs
+++ b/Assets/FPS/Features/Input/Runtime/InputManager.cs
@@ -302,1 +302,2 @@
-        public bool GetInteractInputDown() => !GameplayInputBlocked && WasPressedThisFrame("Interact");
+        public bool GetInteractInputDown() =>
+            !GameplayInputBlocked && !CampaignHUD.IsDocumentOpen && WasPressedThisFrame("Interact");
```


## Lượt kiểm tra host/client cho hai task HUD

Lượt Play Mode `d55fb57c` đạt 1/1 harness. Host chạy trong Editor, client chạy bản Windows Development `6305026d0271-dirty` qua loopback và được callback của game duyệt với protocol 17. Fixture thiết lập vị trí, đạn, mốc đọc gợi ý và mốc chuyển chương. Các yêu cầu nạp đạn, đổi súng, dùng medkit và hoàn tất hold đi qua runtime và NGO. Lượt này đi qua các mốc HUD từ Factory đến B2 bằng fixture. Chuyến chơi liên tục qua cửa, thang và các mốc chuyển chương vẫn chờ kiểm tra.

| Ca | Kết quả | Quan sát |
| --- | --- | --- |
| Thẻ mở đầu Factory và Journal Controls | Một phần | Hai peer hiện W/A/S/D, Mouse và Shift. Mục Controls hiện Interact F và Objective scan V. Crouch hiện `--` và bộ action hiện tại thiếu action đó. Fixture chỉnh `phaseStarted` sau khi bộ thẻ lưu thời điểm ban đầu, nên các mẫu gắn nhãn 12/30/60 giây vẫn là bộ thẻ đầu. Còn kiểm mốc tự nhiên, rebind và ẩn khi combat. [Mốc bộ thẻ](../Assets/FPS/Features/UI/Runtime/ControlsGuide.cs#L65) |
| Prompt Hold và hoàn tất | PASS | Cả hai peer nhìn cần gạt và thấy “[F] Hold to pull the production lever” trước thao tác. Sau khi fixture mở hold, máy chủ ghi hoàn tất mục FactoryIsolate. |
| Gợi ý và đáp án | Một phần | Client hiện gợi ý ở 26 và 46 giây, rồi giữ gợi ý thứ hai và thêm “Answer in the journal [J]” ở 75 giây. Missions hiện hàng Answer trên cả hai peer. Khoảng đo xa giữ bộ đếm ở 0. Mốc gần đặt cạnh cần gạt trong khi HUD theo dõi FactoryManifest, nên chưa chứng minh được nhịp đếm gần đích. Fixture đặt trực tiếp các ngưỡng gợi ý. [Bộ đếm](../Assets/FPS/Features/UI/Runtime/CampaignHintPacer.cs#L15) |
| Giấy, sát thương và vị trí cuộn | Chưa xác nhận | Manifest hiện KEY DATA đầu trang. Khi fixture dùng chung tài liệu, cả hai Reader đã đóng trước thời điểm gây sát thương. Mẫu mở lại ở 1,00 chỉ xác nhận bố cục. Hành vi hạ giấy trên cả hai peer đã có bằng chứng riêng ở lượt sửa `33b7b66e`. Còn kiểm cuộn về vị trí đã đọc trên cùng tài liệu. |
| Journal Evidence | PASS | Hai peer hiện Factory 3/6 và tên ba tài liệu thiếu với “Not recovered · Optional”. Northbridge hiện 0/7 và “7 files not recovered”. Danh sách chưa hiện chương B2. Số lượng lấy từ catalog của build này. |
| Objective scan tới B2 | Một phần | Trong Encounter, marker ẩn trước cờ xác nhận. Sau khi máy chủ đặt cờ, cả hai peer hiện marker và dùng đích `(149.19, -18.00, 302.89)`, trùng tâm chân vùng boarding. Tracker báo “Route unavailable” từ vị trí fixture. Phụ đề và log thu được vẫn đang hiện cue Mason về upload. Còn cần xác nhận BRT, tuyến chỉ đường liên tục và tới thang trong lượt chơi. [Đích boarding](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.Navigation.cs#L227) |
| Đạn đầy, ít đạn, nạp và đổi súng | PASS ở các độ phân giải đã đo | Đạn đầy chỉ hiện 25 sau cửa sổ chờ. Ít đạn hiện 5/50 và “Low ammo”. Khi server nhận reload, cả hai HUD hiện “Reloading” và vẫn hiện 5/50. Đổi sang Classic hiện 12/24 cùng Vandal ở hàng súng cất. Hai trường phụ ẩn sau hơn 4 giây. |
| Grenade và quick-use | FAIL một tiêu chí | HUD ghi nhận đổi loại, hiện Throw/Cancel khi ngắm và “Self: Medkit” khi dùng. Ở trạng thái nghỉ, cả 4 và 5 vẫn có chữ “Use” trên hai peer. Các chữ Equip và Switch hiển thị đủ. Hunk bàn giao ở dưới. |
| Downed và spectating | PASS | Từng người bị downed trong khi đồng đội còn sống. HUD hiện Downed và Classic. Khi chuyển sang Spectating, camera theo đồng đội và HUD hiện chỉ dẫn đổi người theo dõi. Có đủ ảnh hai vai trò và hai độ phân giải. |

Cụm combat đứng ở `(1360, 40, 520, 250)` tại 1080p và `(2720, 80, 1040, 500)` tại 4K, tính từ góc dưới bên trái. Chiều rộng bằng 27,08% khung hình. Cụm sinh tồn ở bên trái, ngoài vùng combat. Các ảnh hợp lệ cho thấy cả hai cụm nằm trong khung. [Quy tắc đạn và hàng súng cất](../Assets/FPS/Features/UI/Runtime/CombatClusterRules.cs#L9) · [Màu và trạng thái đạn](../Assets/FPS/Features/UI/Runtime/HUDManager.cs#L571)

### Ảnh sau thay đổi

Đã mở và kiểm 47 PNG ở đúng kích thước, gồm 28 ảnh host và 19 ảnh client. Client ban đầu giữ 1920×1080 khi được yêu cầu chuyển sang 4K. Từ các mốc Downed/Spectating trở đi, kích thước client thực đạt 3840×2160 sau khi điều chỉnh cửa sổ QA. Ô trống ghi những ảnh còn thiếu.

| Trạng thái | Host 1080p | Host 4K | Client 1080p | Client 4K |
| --- | --- | --- | --- | --- |
| Factory mở đầu | [host](QA-Pass-2026-12-08/hud-manual-host-opening-move-1080.png) | [host](QA-Pass-2026-12-08/hud-manual-host-opening-move-2160.png) | [client](QA-Pass-2026-12-08/hud-manual-client-opening-move-1080.png) | — |
| Hold trước thao tác | [host](QA-Pass-2026-12-08/hud-manual-host-hold-before-press-1080.png) | [host](QA-Pass-2026-12-08/hud-manual-host-hold-before-press-2160.png) | [client](QA-Pass-2026-12-08/hud-manual-client-hold-before-press-1080.png) | — |
| Journal Controls | [host](QA-Pass-2026-12-08/hud-manual-host-journal-controls-1080.png) | [host](QA-Pass-2026-12-08/hud-manual-host-journal-controls-2160.png) | [client](QA-Pass-2026-12-08/hud-manual-client-journal-controls-1080.png) | — |
| Lời nhắc mở đáp án | — | — | [client](QA-Pass-2026-12-08/hud-manual-client-hint-answer-band-1080.png) | — |
| Đáp án trong Missions | [host](QA-Pass-2026-12-08/hud-manual-host-journal-answer-1080.png) | [host](QA-Pass-2026-12-08/hud-manual-host-journal-answer-2160.png) | [client](QA-Pass-2026-12-08/hud-manual-client-journal-answer-1080.png) | — |
| Journal Evidence | [host](QA-Pass-2026-12-08/hud-manual-host-journal-files-1080.png) | [host](QA-Pass-2026-12-08/hud-manual-host-journal-files-2160.png) | [client](QA-Pass-2026-12-08/hud-manual-client-journal-files-1080.png) | [client](QA-Pass-2026-12-08/hud-manual-client-journal-files-2160.png) |
| Marker vùng boarding B2 | [host](QA-Pass-2026-12-08/hud-manual-host-b2-lift-1080.png) | [host](QA-Pass-2026-12-08/hud-manual-host-b2-lift-2160.png) | [client](QA-Pass-2026-12-08/hud-manual-client-b2-lift-1080.png) | [client](QA-Pass-2026-12-08/hud-manual-client-b2-lift-2160.png) |
| Đạn đầy | [host](QA-Pass-2026-12-08/hud-manual-host-combat-full-1080.png) | [host](QA-Pass-2026-12-08/hud-manual-host-combat-full-2160.png) | [client](QA-Pass-2026-12-08/hud-manual-client-combat-full-1080.png) | [client](QA-Pass-2026-12-08/hud-manual-client-combat-full-2160.png) |
| Ít đạn | [host](QA-Pass-2026-12-08/hud-manual-host-combat-low-1080.png) | [host](QA-Pass-2026-12-08/hud-manual-host-combat-low-2160.png) | [client](QA-Pass-2026-12-08/hud-manual-client-combat-low-1080.png) | [client](QA-Pass-2026-12-08/hud-manual-client-combat-low-2160.png) |
| Đang nạp | [host](QA-Pass-2026-12-08/hud-manual-host-combat-reloading-1080.png) | [host](QA-Pass-2026-12-08/hud-manual-host-combat-reloading-2160.png) | [client](QA-Pass-2026-12-08/hud-manual-client-combat-reloading-1080.png) | [client](QA-Pass-2026-12-08/hud-manual-client-combat-reloading-2160.png) |
| Vừa đổi súng | [host](QA-Pass-2026-12-08/hud-manual-host-combat-switch-1080.png) | [host](QA-Pass-2026-12-08/hud-manual-host-combat-switch-2160.png) | [client](QA-Pass-2026-12-08/hud-manual-client-combat-switch-1080.png) | [client](QA-Pass-2026-12-08/hud-manual-client-combat-switch-2160.png) |
| Ngắm grenade | [host](QA-Pass-2026-12-08/hud-manual-host-combat-grenade-1080.png) | [host](QA-Pass-2026-12-08/hud-manual-host-combat-grenade-2160.png) | [client](QA-Pass-2026-12-08/hud-manual-client-combat-grenade-1080.png) | — |
| Đang dùng medkit | [host](QA-Pass-2026-12-08/hud-manual-host-combat-quick-use-1080.png) | [host](QA-Pass-2026-12-08/hud-manual-host-combat-quick-use-2160.png) | [client](QA-Pass-2026-12-08/hud-manual-client-combat-quick-use-1080.png) | — |
| Downed | [host](QA-Pass-2026-12-08/hud-manual-host-combat-downed-1080.png) | [host](QA-Pass-2026-12-08/hud-manual-host-combat-downed-2160.png) | [client](QA-Pass-2026-12-08/hud-manual-client-combat-downed-1080.png) | [client](QA-Pass-2026-12-08/hud-manual-client-combat-downed-2160.png) |
| Spectating | [host](QA-Pass-2026-12-08/hud-manual-host-combat-spectating-1080.png) | [host](QA-Pass-2026-12-08/hud-manual-host-combat-spectating-2160.png) | [client](QA-Pass-2026-12-08/hud-manual-client-combat-spectating-1080.png) | [client](QA-Pass-2026-12-08/hud-manual-client-combat-spectating-2160.png) |

### Hunk bàn giao cho qa-tech

Đề xuất dùng quy tắc bốn giây đã có cho các nhãn Use, giữ keycap, số lượng và điều khiển grenade theo lựa chọn hiện tại. Tên mục được chọn dùng màu chữ chính, chevron giữ màu nhấn. Hunk chưa áp dụng. [Phạm vi bàn giao](../openspec/changes/qa-ui-hud-layout/proposal.md) · [Mã hotbar](../Assets/FPS/Features/Survival/Runtime/SurvivalHotbar.cs#L121)

```diff
--- a/Assets/FPS/Features/Survival/Runtime/SurvivalHotbar.cs
+++ b/Assets/FPS/Features/Survival/Runtime/SurvivalHotbar.cs
@@ -21,6 +21,8 @@
         [SerializeField] private GrenadeAimGuide grenadeGuide;
         private SurvivalInventory inventory;
         private InputManager input;
+        private readonly int[] previousCounts = new int[Labels.Length];
+        private float countChangedAt = float.NegativeInfinity;
         private bool dirty = true, wasUsing;
         private ConsumableKind lastConsumable;

@@ -42,6 +44,7 @@
             [SerializeField] private bool alignEnd;

             public void Show(bool value) => root.gameObject.SetActive(value);
+            public void ShowVerb(bool value) => verb.enabled = value;

             public void SetKey(string value, string actionLabel = null)
             {
@@ -71,6 +74,8 @@
             if (inventory == value) return;
             if (inventory != null) inventory.InventoryChanged -= MarkDirty;
             inventory = value;
+            countChangedAt = float.NegativeInfinity;
+            for (int i = 0; i < previousCounts.Length; i++) previousCounts[i] = -1;
             if (grenadeGuide != null) grenadeGuide.Bind(inventory);
             foreach (var ring in rings) ring.fillAmount = 0;
             if (inventory != null) inventory.InventoryChanged += MarkDirty;
@@ -105,6 +110,9 @@
             { wasUsing = usingItem; lastConsumable = inventory.ActiveConsumable; dirty = true; }
             if (dirty) RefreshPresentation();
             int active = inventory.ActiveConsumable == ConsumableKind.Medkit ? 2 : 3;
+            float sinceCountChange = Time.unscaledTime - countChangedAt;
+            medkitHint.ShowVerb(CombatClusterRules.ShowVerb(usingItem && active == 2, sinceCountChange));
+            antidoteHint.ShowVerb(CombatClusterRules.ShowVerb(usingItem && active == 3, sinceCountChange));
             for (int i = 2; i < 4; i++) rings[i].fillAmount = usingItem && i == active ? inventory.UseProgress : 0;
             prompt.enabled = usingItem && !HudLayout.SecondaryReduced;
         }
@@ -119,11 +127,13 @@
             for (int i = 0; i < Labels.Length; i++)
             {
                 int count = inventory.Count((PickupType)((int)PickupType.FragGrenade + i));
+                if (previousCounts[i] >= 0 && previousCounts[i] != count) countChangedAt = Time.unscaledTime;
+                previousCounts[i] = count;
                 counts[i].SetText("\u00d7{0}", count);
                 counts[i].color = icons[i].color = count > 0 ? Theme.Text : Theme.Muted;
                 bool selected = i < 2 ? throwable == i : usingItem && active == i;
                 names[i].text = Labels[i];
-                names[i].color = selected ? Theme.Accent : count > 0 ? Theme.Text : Theme.Muted;
+                names[i].color = selected || count > 0 ? Theme.Text : Theme.Muted;
                 if (i < 2) selection[i].gameObject.SetActive(selected);
                 PlaceColumn(i);
             }
```

### Kiểm chứng và dọn dẹp

- Bản Windows Development build một lần trong 74 giây, 0 lỗi và 25 cảnh báo. Compile trước Play Mode và sau khi dọn harness đều ghi 0 lỗi C# mới. Lượt này không thay mã sản phẩm, nên số Edit Mode mới nhất vẫn lấy từ lượt sửa được ghi ở trên.
- Đã gỡ hai tệp C# của harness và các tệp meta, kết thúc peer, khôi phục checkpoint và lựa chọn Game View. Save Gate sạch. SHA-256 của GameScene trước và sau đều là `358CDE08EEE4CAD8FE33A9C5FE9B0CCCE82407461B8156109C03E7AB04948CFA`.
- Guidance 3.2 còn mở vì chuỗi Factory → B2 chưa chạy liền mạch và một số trạng thái hướng dẫn chưa xác nhận. Mục 3.3 của cả hai task vẫn mở cho ảnh trước thay đổi. Ảnh combat 4K của client còn thiếu ở các trạng thái trước Downed. Lượt chơi của người dùng vẫn chưa được đánh dấu.

## Lượt chốt hai lỗi HUD

- `c3656e59` kiểm tra action trong asset đầu vào đang dùng trước khi hiện thẻ mở đầu và hàng Journal Controls. Khi asset thiếu Crouch, hàng này được bỏ qua. Batch đầu vào bổ sung Crouch trong lúc chạy QA. Journal hiện phím từ action mới. Ca hồi quy `96964cb9` kiểm cả hai trường hợp. [Kiểm tra action](../Assets/FPS/Features/UI/Runtime/ControlsGuide.cs#L32) · [Asset đầu vào](../Assets/Resources/FPSInputActions.inputactions)
- `003edccc` giữ keycap và số lượng của ô 4/5 ở trạng thái nghỉ. “Use” hiện khi đang dùng ô tương ứng hoặc trong bốn giây kể từ lúc số lượng ô đó đổi. [Hotbar](../Assets/FPS/Features/Survival/Runtime/SurvivalHotbar.cs#L125)
- Ảnh Game View của host đã kiểm kích thước và đọc nội dung. Thẻ mở đầu hiện W/A/S/D, Mouse và Shift [1080p](QA-Pass-2026-12-08/hud-final-host-opening-1080.png) · [4K](QA-Pass-2026-12-08/hud-final-host-opening-2160.png). Journal Controls hiện phím thật của action có trong asset [1080p](QA-Pass-2026-12-08/hud-final-host-journal-controls-1080.png) · [4K](QA-Pass-2026-12-08/hud-final-host-journal-controls-2160.png). Hotbar nghỉ hiện keycap 4/5, số lượng và nhãn Equip/Switch đầy đủ [1080p](QA-Pass-2026-12-08/hud-final-host-quick-use-idle-1080.png) · [4K](QA-Pass-2026-12-08/hud-final-host-quick-use-idle-2160.png). Lượt `afc8ee37` ghi ảnh mở đầu và hotbar trước khi ca Journal dùng giả định cũ về Crouch dừng. Lượt Journal theo asset hiện hành `28d5a1bd` đạt 1/1 và hiện Ctrl.
- Compile sau khi dọn fixture ghi 0 lỗi C# mới, Save Gate sạch. Edit Mode `FPS.Tests`, job `0e0aef9e`, đạt **643/645**. Các suite của sáu task đạt **513/513**. REST hết thời gian chờ khi chạy Save Gate sau test. Lượt chạy lại riêng Save Gate xác nhận scene sạch và XML khớp kết quả. Ca trượt ngoài phạm vi là `FPS.Tests.AudioContentTests.EveryEventHasClipsAndEveryClipFolderHasASourceNote` và `FPS.Tests.SettingsAccess.SettingsAccessTests.SettingsPrefabWiresDisplayAndAccessibility`. Tệp ghi nguồn clip vũ khí đã bị xóa trong cây làm việc trước lượt kiểm tra. Ca Settings Access ghi nhận trường `settingsShell` chưa được gán trong prefab của batch đang làm song song. [Lượt QA trước](#kiểm-thử-và-dọn-dẹp)

### Mục nghiệm thu và bằng chứng còn chờ

| Task và mục | Kết quả đã ghi nhận | Phần còn chờ |
| --- | --- | --- |
| `balance-batch-1` 1.13 | Giá Odin được sửa và kiểm lại với client ở lượt `33b7b66e`. Giá và thùng có ảnh hai độ phân giải. | Chơi Tank với đội 1–4, đo frag trên zombie thật, đánh giá nhịp nhiễm và DDA, rồi thu trace thực chiến. Fixture hiện mới xác nhận dữ liệu và quy tắc. [Ca balance](#bằng-chứng-cụ-thể) · [Lượt sửa](#lượt-sửa) |
| `tech-batch-4` 1.10, benchmark | Host và client ghi đúng build ID và protocol. Analyzer tự kiểm thành công. | Chạy bốn peer theo bộ workload được duyệt, ghi số liệu của chín lượt. [Quy trình benchmark](../Tools/DirectorBenchmark/README.md) |
| `tech-batch-4` 1.10, NavMesh | Probe ghi 22/26 hướng `PathComplete`. | Chạy zombie thực địa qua bốn hướng `PathPartial` ở Workshop Annex và Hangar. [CSV](NavMeshProbe-2026-12-08.csv) |
| `campaign-content-qa` 4.5 | Fixture có đồng hồ Factory và B2 dừng/tiếp tục, log Journal và mask nguồn B2 trên hai peer. | Chơi xuyên campaign, kiểm Panel client vẽ mask và nghe đủ chuỗi radio. [Ca campaign](#bằng-chứng-cụ-thể) |
| `qa-ui-session-exits` 6.3 | Đã ghi nhận bỏ ảnh trước theo yêu cầu “Bỏ ảnh trước” ngày 2026-12-08. End session khi thua, overlay reconnect và host đóng cửa sổ có bằng chứng. | Thử Relay nối lại thành công, debrief thắng, Retry, Esc/Cancel, Leave ở lobby, Retry save và phục hồi slot. Còn ảnh sau của Leave ở lobby và Retry save. [Ca session](#kiểm-tra-chờ-người-dùng-xác-nhận) · [Đóng cửa sổ](#lượt-sửa) |
| `qa-ui-hud-guidance` 3.2 | Hai peer có prompt Hold, đáp án Journal, Evidence và marker B2. Lượt sửa cũng xác nhận Reader hạ khi trúng đòn. | Chơi Factory → B2 liền mạch để kiểm mốc tự nhiên 12/30/60 giây, rebind/combat, đếm gần đích, mở lại đúng vị trí cuộn và đi từ cue xác nhận đến thang. [Ca HUD](#lượt-kiểm-tra-hostclient-cho-hai-task-hud) · [Reader](#lượt-sửa) |
| `qa-ui-hud-guidance` 3.3 | Đã ghi nhận bỏ ảnh trước theo yêu cầu “Bỏ ảnh trước” ngày 2026-12-08. Có đủ ảnh host mới của thẻ mở đầu và Journal. | Đã đối chiếu hai độ phân giải cho trạng thái thay đổi. |
| `qa-ui-hud-layout` 3.3 | Người dùng miễn ảnh trước ngày 2026-12-08. Có đủ bốn trạng thái combat của host ở 1080p và 4K. Bốn ảnh combat client 1080p đã được đối chiếu với ảnh gốc. | Còn bốn ảnh 4K phía client cho đạn đầy, đạn thấp, nạp và đổi súng. [Ma trận ảnh](#ảnh-sau-thay-đổi) |

Ghi các lý do tùy theo mục ở bảng này để Universal Dev Kit giữ nguyên nội dung gói phê duyệt. Unity-Skills chạy trên Editor hiện có, với Save Gate và khóa chung. Lượt Play Mode mới kiểm hai lỗi HUD trên host trong GameScene.

## Chạy lại xác minh Campaign và Session Exits

Cả hai lệnh `verify --allow-dirty` bắt đầu khi Editor ở Edit Mode và đã ngừng biên dịch. Mỗi lượt giữ khóa Unity riêng và chạy một job Edit Mode cho `FPS.Tests`. XML của Unity ghi nhận kết quả bên dưới. Universal Dev Kit hết thời gian chờ khi đối chiếu phản hồi REST với XML, rồi tiếp tục gặp `TimeoutError` khi kiểm tra Save Gate cuối lượt.

| Task | Exit code của `verify` | Job Edit Mode | Kết quả trong XML |
| --- | ---: | --- | --- |
| `campaign-content-qa` | 1 | `72505f46` | 650/651 toàn bộ, 51/51 trong sáu suite của task. Bước compile ghi `compile: OK`. |
| `qa-ui-session-exits` | 1 | `14084de8` | 650/651 toàn bộ, 50/50 trong ba suite của task. Check đã đi qua bước refresh và kiểm tra lỗi C# trước khi chạy test. |

Ca trượt duy nhất ở cả hai lượt là `FPS.Tests.AudioContentTests.EveryEventHasClipsAndEveryClipFolderHasASourceNote`. Assertion kiểm tra tệp ghi nguồn âm thanh, và Git ghi nhận `Assets/FPS/Features/Audio/Content/Weapons/SOURCE.md` đã bị xóa trong cây làm việc từ trước lượt chạy. [Assertion](../Assets/Tests/Audio/Editor/AudioContentTests.cs#L156)

Các lượt chơi tay còn chờ được liệt kê ở bảng nghiệm thu phía trên. Hai lần chạy lại này chỉ xác minh Edit Mode.

### Ảnh client cho HUD 3.3

- Bốn ảnh 1080p đã commit khớp SHA-256 với ảnh gốc từ lượt host/client `d55fb57c`. Đối chiếu ảnh và trạng thái probe cho thấy Vandal đầy hiện `25` và ẩn dự trữ, ít đạn hiện `5 / 50` cùng “Low ammo”, đang nạp hiện `5 / 50` cùng “Reloading”, và đổi sang Classic hiện `12 / 24` cùng hàng Vandal. [Ma trận ảnh](#ảnh-sau-thay-đổi)
- Lượt `590f66f0` hết thời gian chờ trước khi có ảnh mới. Lượt `b6394fa9` vào Factory Exploring với host và client Development `6305026d0271-dirty`, protocol 17. Cả 12 phản hồi của probe sau yêu cầu đặt 3840×2160 đều ghi 1920×1080. Bốn ảnh gốc từng có hậu tố `2160` ở các trạng thái này cũng có kích thước PNG 1920×1080. Mục 3.3 còn mở cho bốn ảnh client 4K.
- Compile trước hai lượt capture ghi 0 lỗi C# mới. Khi dọn fixture lượt hai, một thay đổi đang làm song song phát sinh CS1739 ở `CampaignCheckpoint.cs:117`, do overload của `File.Move` trong Unity thiếu tham số `overwrite`. Batch chỉnh checkpoint sau đó đã thay bằng `File.Replace` khi đích tồn tại và `File.Move` khi chưa có đích. Lượt thử tiếp theo bị chặn trước Play Mode vì REST ở cổng 8091 từ chối kết nối.
- `verify --task qa-ui-hud-layout --allow-dirty` trả mã **1** vì mục 3.3 chưa được đánh dấu. Lệnh dừng trước khi chạy các check Unity. Lần kiểm tra Save Gate kế tiếp cũng bị chặn vì cổng 8091 từ chối kết nối.

### Ảnh combat 4K phía client

- Play Mode `374db4f7` đạt **1/1**. Host chạy Unity 6000.5.6f1. Client Development `6305026d0271-dirty`, protocol 17, kết nối qua loopback và vào Factory Exploring. Probe đưa cửa sổ lên vùng render 3840×2160 rồi xác nhận kích thước trước mỗi ảnh.
- Đã kiểm bốn PNG gốc đều đúng **3840×2160**. Vandal đầy hiện `25` và ẩn dự trữ. Ít đạn hiện `5 / 50` cùng “Low ammo”. Đang nạp hiện `5 / 50` cùng “Reloading”. Vừa đổi sang Classic hiện `12 / 24` và hàng Vandal. Probe ghi vùng combat `(2720, 80, 1040, 500)` trên cả bốn ảnh. [Ma trận ảnh](#ảnh-sau-thay-đổi)
- Bản client cũ hiển thị “Use” trên hai ô nghỉ. Lượt này xác nhận bốn trạng thái đạn và đổi súng. Hành vi hotbar sau commit `003edccc` có bằng chứng riêng trong lượt chốt hai lỗi HUD.
- Compile trước và sau lượt chụp đều có 0 lỗi C# mới. Save Gate sạch sau khi dọn helper. SHA-256 của GameScene trước và sau cùng là `4181db6a152e03225c2dc84065f73b4361e3eefb257720eff84c155cd04c1cf2`. Đã đánh dấu mục 3.3 theo phạm vi ảnh sau thay đổi được người dùng duyệt.

## Kết quả verify sau khi REST hoạt động lại

Unity Skills từ chối kết nối lúc 08:40 UTC. Đã kiểm `/health` mỗi 30 giây trong 15 phút. Dịch vụ hoạt động lại trong thời gian lệnh verify Session Exits chờ Editor. Mỗi lệnh verify giữ khóa `fps-unity.lock`, chạy theo `checks.json` đã duyệt và dùng namespace `FPS.Tests` cho lượt Edit Mode.

| Task | Mã thoát cuối | Kết quả |
| --- | ---: | --- |
| `qa-ui-hud-layout` | 1 | Hai lượt đều đạt 657/662 toàn bộ và 57/57 HUD Layout. XML ghi `47b5b95a` chạy 77,61 giây, `54d6b0e7` chạy 76,58 giây. Cả hai lần hết 12 giây chờ `editor_get_state` ở Save Gate cuối. Lượt Save Gate chạy riêng sau khi Editor rảnh đã đạt và GameScene sạch. |
| `qa-ui-settings-access` | 1 | Dev Kit dừng tại checklist 3.2 trước khi gọi Unity. Settings Access đạt 12/12 trong lượt `7ed15a67` của Campaign. [Ảnh và kiểm tra còn mở](QA-UI-Settings-Access-2026-12-08.md) |
| `campaign-content-qa` | 0 | Lượt đầu dừng ở `editor_get_state` vì REST không kết nối được. Lượt chạy lại khi Editor rảnh ghi `compile: OK`, 657/662 toàn bộ và 51/51 trong các suite của task. XML `7ed15a67` ghi 84,41 giây. |
| `qa-ui-session-exits` | 1 | Check đã qua compile và Save Gate. XML `4513054a` ghi 48,51 giây, 657/662 toàn bộ và 46/50 trong các suite của task. Lần này verify trả mã 1 do bốn assertion, sau 203,9 giây tính cả thời gian chờ REST. |

Bốn ca Session Exits ở `SessionExitPolicyTests` vẫn chờ nút “End session” là hành động chính sau khi thắng và footer cũ của client. Commit `c5965c41` áp dụng thiết kế Menu Story đã duyệt với “Return to lobby” là hành động chính của host, “End session” là hành động phụ và footer client bổ sung “Waiting for the host.” Ca lỗi thứ năm là Audio Content, do thiếu `Weapons/SOURCE.md` trong cây làm việc. [Thiết kế Menu Story](../openspec/changes/qa-ui-menu-story/design.md) · [Assertion âm thanh](../Assets/Tests/Audio/Editor/AudioContentTests.cs#L156)

Kiểm tra tay còn mở gồm chơi xuyên campaign để xem panel điện và chuỗi radio trên client, cùng các ca Session Exits về Relay reconnect, thắng, Retry, Esc/Cancel, Leave ở lobby, popup lý do, Retry save và phục hồi slot. Ảnh Leave ở lobby và Retry save cùng lượt đóng cửa sổ host vẫn còn chờ kiểm lại. [Ma trận nghiệm thu](#mục-nghiệm-thu-và-bằng-chứng-còn-chờ)

### Hunk bàn giao cho batch Menu Story

Cập nhật kỳ vọng test theo luồng thắng đã duyệt. Hunk dưới đây được đối chiếu với mã và XML của `4513054a`.

```diff
--- a/Assets/Tests/SessionExit/Editor/SessionExitPolicyTests.cs
+++ b/Assets/Tests/SessionExit/Editor/SessionExitPolicyTests.cs
@@ -28,7 +28,7 @@
         [TestCase(3, true)]
-        public void CompletedHost_EndsSession_AskingOnlyWithTeammates(int teammates, bool asks)
+        public void CompletedHost_ReturnsToLobby_AndAsksBeforeEndingWithTeammates(int teammates, bool asks)
         {
             var actions = DebriefActions.For(true, false, teammates);
-            Assert.AreEqual("End session", actions.Primary);
-            Assert.IsFalse(actions.ShowEndSession);
+            Assert.AreEqual("Return to lobby", actions.Primary);
+            Assert.IsTrue(actions.ShowEndSession);
             Assert.AreEqual(asks, actions.EndAsksFirst);
@@ -37,3 +37,3 @@
         [TestCase(true, "Wait for the host to retry, or return to menu.")]
-        [TestCase(false, "Return to menu.")]
+        [TestCase(false, "Waiting for the host. Return to menu.")]
         public void Client_OnlyReturnsToMenu(bool failed, string footer)
```

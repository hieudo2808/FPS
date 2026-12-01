# Triển khai HUD Factory theo mẫu 60 — 22/11/2026

Người dùng duyệt triển khai [mẫu 60](./60-hud-factory.html). Phạm vi là HUD khi chơi trong Unity, gồm nhiệm vụ Factory, waypoint, sinh tồn, trang bị và đồng đội.

- [CODE Assets/FPS/Features/Missions/Runtime/CampaignHUD.FactoryDestinations.cs:77] Nhiệm vụ nằm trực tiếp trên cảnh với một lớp bóng chuyển nhẹ. Mỗi nhánh có một hàng tên, bước hiện tại và tiến độ lấy từ catalog/server. Hai chấm dùng khung 20 thay cho 28 đơn vị Canvas, giữ nguyên đích chiếu và chỉ báo `HIGHER`/`LOWER`. Mốc tránh khung HUD, phụ đề và thông báo đang hiện. HUD điều hướng của các pha khác vẫn dùng giao diện và luồng vốn có.
- [CODE Assets/FPS/Features/UI/Runtime/HUDManager.cs:281] Tái dùng icon và thanh HP có texture. HP là số lớn, `INFECTION n%` có icon và dòng riêng kể cả 0%; cảnh báo `SEPSIS` hiện cạnh tỷ lệ nhiễm. Yêu cầu trực tiếp tách HP và nhiễm có ưu tiên hơn quy tắc chung gộp thanh.
- [CODE Assets/FPS/Features/Survival/Runtime/SurvivalHotbar.cs:84] Dùng icon có sẵn; bốn món luôn có số, kể cả `×0`. FRAG và FIRE là hai lựa chọn của một nhóm, dùng chung phím `THROW` và `SWITCH TYPE`. Hai món hồi phục giữ phím `USE` riêng và vòng tiến độ có sẵn. Nhãn phím lấy từ thiết bị/binding hiện hành.
- [CODE Assets/FPS/Features/UI/Runtime/HUDManager.cs:333] Súng đang cầm nằm trên và có một cặp đạn với số trong băng lớn hơn số dự trữ. Súng cất nhỏ và dịu hơn. Dùng mép kim loại cắt từ `Vitals.png` và viền phím trong theme; bỏ các mặt panel đen cạnh dưới. Bóng chữ TMP giúp đọc trên cảnh mà không cần tô một vùng lớn.
- [CODE Assets/FPS/Features/UI/Runtime/SquadHUD.cs:159] Tối đa ba hàng theo danh sách người thật: tên, thanh máu và trạng thái khi cần, không có tiêu đề hoặc thẻ nền. Cảnh báo Screamer nằm trên vùng danh sách.

[SCENE] `GameScene` dùng uGUI; thay đổi dựng và bố trí trong các lớp HUD runtime dưới vùng an toàn. Dữ liệu, điều kiện nhiệm vụ, vũ khí, input, mạng và checkpoint không đổi. Hai sprite HUD lấy từ asset của dự án; không dùng ảnh sinh mới.

[PLAYTEST screenshot] Đối chiếu Game View trước và sau ở 1920×1080 và 3840×2160, kiểm tra thêm 1440×1080 sau sửa. Ở cả ba cỡ sau sửa, hai nhánh đều có hàng riêng, hai chấm nằm ở cùng tọa độ chiếu theo camera, phần trang bị không chạm dải phụ đề và giữ đủ bốn món. Ảnh chỉ dùng để rà soát, lưu ngoài `Assets/` rồi dọn.

```text
Host trước sửa (4a5b1257): 1/1 passed.
Host sau sửa — Unity Test Runner XML: PASSED, 109.747105 s, 2026-11-22 15:18:29Z.
FPS.Tests.CampaignWaypointPlayModeTests.VerifyFactoryWaypointAfterFix
[WaypointQA] 1920x1080 real destinations: Power -> (994.1, 676.2); Logistics -> (1321.2, 684.9)
[WaypointQA] 3840x2160 real destinations: Power -> (1988.2, 1352.3); Logistics -> (2642.4, 1369.9)
[WaypointQA] 1440x1080 real destinations: Power -> (707.6, 676.7); Logistics -> (1028.8, 684.3)
[WaypointQA] Combat HUD: counts and live key labels; frag depleted; fire selected; weapon swap updates both rows and ammo; infection/sepsis and medical progress display independently.
[WaypointQA] Server progress: Isolate -> Backup; Manifest -> Shipping; Power -> COMPLETE. Each update changed only its own destination.
```

Unity-Skills mất callback khi đọc `batch_state.json` ở lượt host sau sửa (job `9d9d5e64`); trạng thái đạt phía trên lấy từ `TestResults.xml` do Unity Test Runner ghi, đối chiếu các dòng `[WaypointQA]` trong `Logs/Editor.log`. Lượt chạy này cũng kiểm tra mốc ẩn khi sau camera, sát mép viewport, sát HUD hoặc gặp dòng prompt; hai nhãn tách khi mốc sát nhau.

Rà soát độc lập và đối chiếu runtime đã xác nhận, xử lý việc bind trước `Awake` khi Canvas ẩn, vị trí cảnh báo Screamer, vùng tránh lúc điều trị và bóng chữ TMP. Test giữ nguyên các kiểm tra hình chiếu, đồng thời bổ sung ca đổi súng, đồ cạn và dùng thuốc qua inventory thật của host.

Các skill đã dùng: `unity-mcp-ui-layout` — lấy tài nguyên và neo uGUI từ HUD hiện có, đối chiếu Game View với mẫu đã duyệt; `game-ui-ux` — phân cấp số và nhãn, dùng vùng an toàn và thử nhiều độ phân giải; `unity-skills` và `unity-test` — lưu scene authored và chạy Play Mode theo tên.

[PLAYTEST screenshot] Client Development mới, 1920×1080: đã xem hai chấm cùng hiện; danh sách đội hiển thị đúng một người đồng đội thật (`MASON`) và thanh máu. Không có hàng giữ chỗ. Chưa có playtest đủ bốn người hoặc thử toàn bộ thiết bị/phím rebind; số hàng tối đa dựa trên mã và thiết kế đã duyệt.

```text
Build Peer Client: Succeeded, errors=0, warnings=22, seconds=65.
4354c76c — FPS.Tests.CampaignWaypointPlayModeTests.VerifyFactoryWaypointOnClient: 1/1 passed.
Unity Test Runner XML: Passed, 106.641531 s, 2026-11-22 15:56:18Z.
[WaypointQA] Remote client 1, server=False, peers=2, feet=(-124.00, 0.08, -137.00): PASS Power and Logistics use real target projections, hide offscreen/behind and return unchanged; both visible together; replicated state unchanged.
```

[SCENE] Đã chạy `Save Authored Scenes` trước/sau kiểm thử và lần build. Editor kết thúc ở Edit Mode, không biên dịch, `GameScene.isDirty=false`. `git diff --check` sạch trong phạm vi HUD và fixture. Ảnh rà soát tạm đã được dọn; giữ log và mẫu HTML đã duyệt.

**23/11 — Căn nền task Factory lên mép trên.** [CODE Assets/FPS/Features/Missions/Runtime/CampaignHUD.FactoryDestinations.cs:79] Bỏ khoảng hở trên 52 đơn vị Canvas; nền và nội dung cùng neo vào góc trên của vùng HUD an toàn, giữ padding bên trong và sprite mờ cũ. Áp dụng `unity-mcp-ui-layout` (sửa đúng widget) và `game-ui-ux` (giữ neo vùng an toàn). `git diff --check` đạt. Unity Editor còn ở scene tạm của bài test trước và Unity-Skills không phản hồi; chưa chạy Play Mode hoặc chụp lại 1080p/4K cho riêng chỉnh sửa này. Không có thao tác ghi/tạo scene qua Editor.

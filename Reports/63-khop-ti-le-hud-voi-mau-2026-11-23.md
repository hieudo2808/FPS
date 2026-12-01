# Khớp tỉ lệ HUD với ảnh mẫu — 23/11/2026

Người dùng yêu cầu sửa kích thước HUD trong game và nét ngăn giữa vật phẩm với súng theo ảnh mẫu đã gửi. Đây là sửa uGUI trong phạm vi thiết kế đã duyệt.

Nguồn: ảnh đính kèm `codex-clipboard-bc685d4d-bc59-4644-88a1-11d651023046.png` (933 × 630), khung gameplay 921 × 518 tại (6,6). Dùng khung gameplay để chuẩn hóa sang Canvas 1920 × 1080, không dùng toàn trang gồm các nút HTML. Mockup HTML cung cấp nhóm nội dung, font số và sprite; ảnh người dùng cung cấp tỉ lệ thực nhìn thấy. Yêu cầu trước đó kéo nền task lên trên vẫn áp dụng.

| Vùng | Trước sửa (đơn vị Canvas) | Mục tiêu theo ảnh |
|---|---:|---:|
| Cụm trang bị | 560 × 246 | 750 × 348 |
| Nét ngăn | 428 × 12, mép khung khác mẫu | 750 × 13, đúng sprite mẫu và mặt nạ mờ dần |
| Ô icon vật phẩm | 51 × 47 | 70 × 68 |
| Phím đổi súng mặc định | 55 × 25 | 39 × 39 |
| Chữ gợi ý / tên vật phẩm | 18 | 28 / 32 |
| Font số | Teko Bold | Teko Regular, trùng SHA-256 font nhúng trong mẫu |

[CODE] Các giá trị chữ của HUD dùng token riêng trong `SelectedUiTheme`; theme của các màn hình khác giữ nguyên. Bố cục dùng root neo vùng an toàn và CanvasScaler theo chiều cao. Nét ngăn tái dùng đúng ảnh 315 × 17 nhúng trong mockup; màu/alpha, phần mờ cuối và tỉ lệ kéo giãn dựa theo CSS của mẫu. Đây là ảnh có sẵn của dự án, không sinh ảnh mới.

[SCENE] Đã xác định `GameScene` trong Unity 6000.5.6f1 qua Unity-Skills cổng 8090. Chạy `Save Authored Scenes` trước và sau bài chụp trước sửa, `isDirty=false`. Bài host trước sửa `0801d66e`: 1/1 passed, có ảnh 1080p, 4K và 1440×1080 ngoài Assets.

Skill áp dụng: `unity-mcp-ui-layout` (repair uGUI, đo khung gameplay, tái dùng asset nguồn, kiểm tra theo ảnh), `game-ui-ux` (neo vùng an toàn, phân cấp chữ và số, thay đổi kích thước cửa sổ), `unity-skills` và `unity-test` (đọc trạng thái, Save Gate, chụp/kiểm thử trong Editor). Codebase Memory đã tìm chủ sở hữu mã; metadata ngày 12/11 cũ nên đối chiếu trực tiếp các tệp đã khoanh vùng.

[PLAYTEST screenshot] Đã xem ảnh Game View mới ở 1920×1080, 3840×2160 và 1440×1080. 1080p và 4K giữ cùng tỉ lệ nội dung theo CanvasScaler. HP và đạn dùng Teko Regular; khối trang bị, ô phím và nét ngăn theo tỉ lệ ảnh gửi. Task giữ tiêu đề trên một dòng và nền sát trên theo yêu cầu mới hơn. Ở 4:3, dải phụ đề/prompt chuyển lên trên các vùng HUD thực sự đang chiếm chỗ (kể cả roster/cảnh báo/điều trị nếu hiện), tránh co thành một cột hẹp.

[CODE Assets/FPS/Features/Missions/Runtime/CampaignHUD.FactoryDestinations.cs:184] Nhãn waypoint tăng cỡ nên vùng tránh phải tính theo bán kính chấm và kích thước chữ. Các nhãn có thể vượt lên trên chấm của nhánh kia khi hai chấm lệch hàng; tâm chấm vẫn giữ đúng hình chiếu. Fixture kiểm thử vùng trống thấp được đặt phía trên footprint HUD mới, đồng thời vẫn xác nhận mốc dưới HUD phải ẩn.

```text
f0d7309c — FPS.Tests.CampaignWaypointPlayModeTests.VerifyFactoryWaypointAfterFix
Unity-Skills: 1/1 passed.
Unity Test Runner XML: Passed, 111.781529 s, end=2026-11-23 14:39:59Z.
[WaypointQA] Combat HUD: counts and live key labels; frag depleted; fire selected; weapon swap updates both rows and ammo; infection/sepsis and medical progress display independently.
[WaypointQA] Server progress: Isolate -> Backup; Manifest -> Shipping; Power -> COMPLETE. Each update changed only its own destination.
Build Peer Client: Succeeded; errors=0; warnings=22; seconds=317.
```

Rà soát mã độc lập nêu nguy cơ phụ đề 4:3 giao cảnh báo Screamer hoặc prompt dùng thuốc; đã xử lý nâng dải theo các vùng đang hiện. Các ô phím đổi súng nới ngang khi tên phím dài, hai tên súng vẫn cùng cột; nhãn số và các gợi ý dùng đồ vẫn lấy dữ liệu/input thật.

Các bài thử trước khi chốt đã bắt được title xuống dòng và nhãn waypoint lớn không có đủ chỗ ở trường hợp hai đích lệch hàng. Đây là lỗi đã sửa trước lượt đạt nêu trên, không bỏ các kiểm tra vị trí hoặc tiến độ để lấy kết quả đạt.

Bài client và rà soát độc lập được bổ sung bên dưới.

[PLAYTEST screenshot] Rà soát hình ảnh độc lập đã mở thực sự ảnh gốc người dùng, Game View 1920×1080 và khung 4:3: không thấy cắt/chồng trong cụm trang bị; phím active/stowed vuông; hình và chữ đã gần tỉ lệ mẫu; nét kim loại đủ chiều dài và mờ dần. Góp ý nhỏ về dấu `/` đã được sửa bằng một nhãn riêng dùng cỡ chữ phụ, không dùng chung cỡ với số dự trữ.

```text
b0e8de02 — FPS.Tests.CampaignWaypointPlayModeTests.VerifyFactoryWaypointAfterFix
Trước khi ép Editor biên dịch lại phần dấu phân cách đạn: 1/1 passed.
Unity Test Runner XML: Passed; duration=152.831259; end=2026-11-23 15:52:09Z.
```

[CODE] Probe client dùng input thật có thể bị nút chuột/ADS làm nhiễu trong khi coroutine nắm camera. Đã tạm tắt riêng action map gameplay khi probe chụp ảnh và khôi phục trong `finally`, đồng thời chờ frame sau khi đổi tracked objective trước khi xét marker. Thay đổi này chỉ nằm trong probe Development, không sửa input hoặc hành vi gameplay. Bài thử vẫn yêu cầu đúng hình chiếu, đủ hai nhánh, ẩn ngoài khung và không thay đổi trạng thái server.


[PLAYTEST screenshot] Bản client mới đã qua kiểm tra `22e6e0bf`: 1/1 passed, hai người thật, không thêm hàng đồng đội giả. Ảnh giao cho người dùng: `Reports/63-hud-factory-trong-game.png`. Phần dấu `/` dùng hình ảnh client này để rà soát; người review xác nhận đã nhỏ/nhẹ hơn, không kéo quá đáy số và không có chồng/cắt mới.

Lưu ý bằng chứng: ảnh host ở một số lượt sau thay đổi cuối còn dùng assembly Editor cũ, dù Player build đã biên dịch đúng. Đã phát hiện bằng đối chiếu ảnh và kiểm tra tên `AmmoSlash` trong DLL, sau đó gọi `debug_force_recompile`. Không dùng ảnh host cũ để chứng minh dấu `/` mới. Bản build cuối: Succeeded, errors=0, warnings=23, seconds=76.


```text
22e6e0bf — FPS.Tests.CampaignWaypointPlayModeTests.VerifyFactoryWaypointOnClient
Unity-Skills: 1/1 passed, Development client, 1920×1080, roster=2.
[WaypointQA] PASS Power and Logistics use real target projections, hide offscreen/behind and return unchanged; both visible together; replicated state unchanged.
fad062a4 — FPS.Tests.CampaignWaypointPlayModeTests.VerifyFactoryWaypointAfterFix
Sau ép biên dịch và xác nhận DLL chứa AmmoSlash: 1/1 passed.
Unity Test Runner XML: Passed; duration=114.409896; end=2026-11-23 16:31:15Z.
```

[PLAYTEST screenshot] Đã mở và xem ảnh host mới sau ép biên dịch tại 1920×1080, 3840×2160 và 1440×1080; xác nhận dấu `/` mới và cùng bố cục ở ba cỡ. Các ảnh kiểm tra tạm được dọn sau rà soát; giữ ảnh giao người dùng `63-hud-factory-trong-game.png` và log. Bản ảnh giao người dùng chụp client thật với một đồng đội.

[SCENE] Kết thúc Editor ở `GameScene`, Edit Mode, không biên dịch; `isDirty=false`, đã SaveAssets qua Save Authored Scenes. `git diff --check` đạt trong phạm vi sửa. Các warning khi build vẫn được ghi trong build-result; không coi warning toàn dự án là chứng minh lỗi HUD.

[INFERENCE] Không có playtest người mới hoặc đánh giá tốc độ đọc. Mục tiêu hoàn thành ở đây là sửa tỉ lệ và hình ngăn theo mẫu, xác nhận hiển thị trong Unity/Player và bảo toàn việc cập nhật số/phím/progress. Không khẳng định khớp từng pixel giữa HTML Segoe UI và font thân bài có sẵn của Unity.

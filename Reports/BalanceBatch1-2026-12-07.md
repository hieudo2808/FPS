# Balance Batch 1 — 07/12/2026

Đối chiếu `57d795a8` với spec đã duyệt. Các số dưới đây là số đã chốt ngày 07/12/2026.

| Mục | Thay đổi và bằng chứng |
| --- | --- |
| D5-01 | Năm giá súng tái sử dụng ở Factory cung cấp Vandal, Operator, Odin, Bucky và Warden. Server thay slot 0 và lưu lựa chọn cùng đạn trong snapshot. `WeaponAmmoRules.CarryOver` làm tròn xuống để tỉ lệ đạn không tăng khi đổi qua lại. Vandal 25+75, Classic 12+24, Warden 15+45, Operator 5+15, Odin 100+100, Bucky 5+25. [Mã quy tắc đạn](../Assets/FPS/Features/Weapons/Runtime/WeaponAmmoRules.cs) · [Snapshot](../Assets/FPS/Features/Networking/Runtime/PlayerRuntimeSnapshot.cs) |
| D5-04 | Mỗi chương có 3/6/9/12 thùng đạn thường theo đội 1–4 người, cộng một thùng đạn dự trữ ở mỗi trạm Director. Mỗi thùng cho một gói đầy vào súng chính nếu còn chỗ, sau đó thử súng đang cầm. Gói theo thứ tự Vandal, Classic, Warden, Operator, Odin, Bucky là 38, 12, 23, 8, 50, 13. [Xử lý đạn phía server](../Assets/FPS/Features/Weapons/Runtime/WeaponFireHandler.cs#L689) |
| D5-05 | Frag gây 100/135/170/205 sát thương ở tâm lên zombie thường theo cỡ đội. Giữ đường giảm sát thương trong 4 m. [Mã sát thương](../Assets/FPS/Features/Survival/Runtime/SurvivalDamage.cs) |
| D5-02 | Factory có một thùng trên mỗi người, hiện trong giai đoạn Tank Active. Server cập nhật ngay ở cả hai chiều của chuyển trạng thái, kể cả khi người chơi đang nhìn thùng. Giữ 2.500 HP mỗi người. Nếu trung vị tỉ lệ đạn còn lại lúc hạ Tank dưới 15% trong các lượt thử đầu tiên với đội 1–4 người, đợt sau giảm xuống 2.000 HP mỗi người. [Mã hiển thị thùng](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.Supply.cs#L55) · [Mã Tank](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.Tank.cs) |
| D5-06 | Implant 35 điểm ở solo, theo đội là 35/37,8/40,25/42. Tiến triển 0,1 điểm/giây đến Sepsis, khoảng 10 phút 50 giây từ 35 đến 100 nếu chưa điều trị. Khởi đầu với 1 thuốc giải, chứa tối đa 2, mỗi liều giảm 40 điểm. [Mã nhiễm](../Assets/FPS/Features/Characters/Player/Runtime/PlayerInfectionController.cs) · [Mã túi đồ](../Assets/FPS/Features/Survival/Runtime/SurvivalInventory.cs) |
| D1-05 | DDA dùng tỉ lệ trúng, ngưỡng distress từ một nửa số mẫu, hồi 0,025 về tối đa 1 ở Relax yên và gain 0,5. [Bộ lấy mẫu](../Assets/FPS/Features/AI/Runtime/AdaptiveDifficultyMetricsCollector.cs) · [Quy tắc DDA](../Assets/FPS/Features/AI/Runtime/AdaptiveDifficultyDomain.cs) |
| D5-07 | Server ghi `tank_active`, `tank_end`, `implant`, `infection_stage`, `antidote`, `weapon_swap` và `chapter_damage` vào CSV, gồm sát thương đến từ ngoài nón nhìn 90°. Công cụ phân tích đã qua `--self-test`. [Mã ghi](../Assets/FPS/Features/Missions/Runtime/BalanceTrace.cs) · [Công cụ](../Tools/BalanceTrace/analyze_balance.py) |

## GameScene và kiểm chứng

- Dùng lại thùng đạn của từng trạm, prefab thùng gỗ và các mẫu súng góc nhìn thứ ba có sẵn. Năm giá súng được đặt thành một hàng ở phía bắc vùng `FactoryPreparation`, tại z = 104,6. Bốn thùng Tank đặt trên nền gần Cold Storage, cách hai anchor đã đặt hơn 5 m. Vị trí đặt được kiểm tra bằng raycast trong Editor. [GameScene](../Assets/FPS/Scenes/GameScene.unity)
- Kiểm tra trực tiếp scene đã lưu cho thấy 130 supply được đăng ký, gồm Factory 46, Asylum 42 và Laboratory 42, đều dưới giới hạn 64 bit mỗi chương. Mỗi chương đủ 3/6/9/12 thùng đạn thường và ba thùng dự trữ Director. Bốn thùng Tank có ngưỡng 1/2/3/4. Năm mã `GlobalObjectIdHash` của giá súng khác nhau và khác 0. `isDirty=false` qua Save Gate. Unity tự bỏ bảy khóa tuần tự hóa cũ khi lưu. Hai hunk đó được giữ ngoài commit scene. [Kiểm thử scene](../Assets/Tests/BalanceBatch1/Editor/BalanceBatch1Tests.Supply.cs#L15)
- Unity 6000.5.6f1 compile qua REST, 0 lỗi C# mới. Edit Mode toàn namespace job `f2f54808` đạt 598/599, 0 bỏ qua. Lỗi duy nhất là `AudioContentTests.EveryEventHasClipsAndEveryClipFolderHasASourceNote`, do `Assets/FPS/Features/Audio/Content/Weapons/SOURCE.md` đã bị xóa trong working tree trước batch.
- Sau khi chỉnh phép đo Tank, compile lại và chạy riêng `FPS.Tests.BalanceBatch1Tests` đạt 50/50, 0 bỏ qua, job `5ddde7b9`. Scene kết thúc sạch.
- Dùng Universal Dev Kit theo spec đã duyệt, Unity Skills với hai khóa khi sửa scene, Save Gate trước và sau kiểm thử, cùng các quy tắc Unity C# và QA của project.

## Các phần còn lại

- Playtest host và client cho đổi súng, refill súng chính khi cầm Classic, refill dự phòng, hiện và ẩn thùng Tank, frag và infection. Chụp hai prompt ở 1080p và 4K rồi lấy telemetry với đội 1–4. Refill qua RPC còn chờ playtest. Bốn ca Edit Mode gọi trực tiếp logic refill với trạng thái Vandal và Classic, kiểm tra ưu tiên, fallback, từ chối khi thiếu chỗ cho cả gói và giữ nguyên số đạn trong băng. [Kiểm thử refill](../Assets/Tests/BalanceBatch1/Editor/BalanceBatch1Tests.Weapons.cs)
- `tank_active` và `tank_end` ghi tỉ lệ tổng đạn cả băng lẫn dự trữ, thời lượng và kết quả. Server ghi vào cột `b` của `tank_end` số viên đã bắn trúng Tank đang được theo dõi. Một phát đã được server chấp nhận tính một lần khi ít nhất một pellet vượt bộ lọc sát thương và chạm Tank còn sống. Bộ đếm cập nhật trước sát thương để ghi cả phát kết liễu. Phát hụt, frag và sát thương theo thời gian không tính. Số đếm theo ID ổn định của người tham gia lúc Tank xuất hiện, kể cả khi họ ngắt kết nối trước lúc kết thúc. [Xử lý phát bắn](../Assets/FPS/Features/Weapons/Runtime/WeaponFireHandler.cs) · [Theo dõi Tank](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.Tank.cs)

## Bổ sung ngày 08/12/2026

- Checkpoint nhận tối đa 192 supply đã nhận, tương ứng 64 vị trí mỗi chương và dư 62 so với 130 supply hiện đăng ký. Giữ schema 5 và chuỗi migration 1–4. [Validator và migration](../Assets/FPS/Features/Missions/Runtime/CampaignCheckpoint.cs#L72)
- Ca Edit Mode mở bản preview của GameScene, đưa toàn bộ ID đăng ký vào checkpoint cuối chiến dịch và gọi validator dùng khi ghi và đọc. Các ca phục hồi sẵn có kiểm tra đọc schema 1–4. [Kiểm thử sức chứa](../Assets/Tests/BalanceBatch1/Editor/BalanceBatch1Tests.Supply.cs) · [Kiểm thử migration](../Assets/Tests/CampaignRadio/Editor/CampaignSessionRecoveryTests.cs#L65)
- Quick-use còn mở ở lô C. Suy luận từ hunk và mã hiện tại, thay đổi chỉ điều khiển khi nào nhãn thao tác xuất hiện, cùng vị trí và màu hiển thị. Hành vi dùng vật phẩm lấy từ inventory và input. [Hunk lô C](QA-UI-LoC-HUD-2026-12-08.md#L630)
- Kiểm chứng qua Unity Skills và Universal Dev Kit dưới khóa Unity, với Save Gate và kiểm thử Edit Mode. Playtest host/client, ảnh prompt 1080p và 4K, cùng các lượt telemetry đầu tiên vẫn chờ.

## Hồi quy đạn khi đổi giá súng

- Server đã công bố đạn sau khi thay súng. Khi Odin được bật lần đầu, bước khởi tạo của vũ khí có thể ghi đè đạn vừa nhận bằng mức mặc định. WeaponManager giữ bản đồng bộ mới nhất cho đúng vũ khí và áp dụng lại sau bước khởi tạo. Quy tắc quy đổi đạn tiếp tục chạy trên server. [Đồng bộ đạn](../Assets/FPS/Features/Weapons/Runtime/WeaponManager.cs) · [Khởi tạo vũ khí](../Assets/FPS/Features/Weapons/Runtime/Weapon.cs#L127)
- Unity 6000.5.6f1 tạo lại hai assembly FPS và FPS.BalanceBatch1.Tests.Editor. Edit Mode job bfa26f73 đạt 625/626 toàn namespace, 305/305 trong nhóm xác minh của task, gồm 56/56 ca Balance. Ca AudioContent trượt vì SOURCE.md của Weapons đã bị xóa trong working tree. Save Gate kết thúc sạch. [Ca hồi quy](../Assets/Tests/BalanceBatch1/Editor/BalanceBatch1Tests.Weapons.cs)
- Mục 1.13 vẫn mở. Cần đo Odin 100+0 ngay sau đổi giá trên host và client, rồi kiểm các ca frag, Tank và telemetry còn lại. Hai prompt 1080p và 4K đã có bằng chứng ở lượt trước. [Lượt Play Mode](QA-Pass-PlayMode-2026-12-08.md)

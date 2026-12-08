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

- Playtest host và client cho đổi súng, refill súng chính khi cầm Classic, refill dự phòng, hiện và ẩn thùng Tank, frag và infection. Chụp hai prompt ở 1080p và 4K rồi lấy telemetry với đội 1–4. Ca refill qua RPC hiện dựa trên rà soát mã và còn chờ playtest.
- `tank_active` và `tank_end` ghi tỉ lệ tổng đạn cả băng lẫn dự trữ, thời lượng và kết quả. Hiện còn thiếu số viên nhắm vào Tank. Trường `b` của `tank_end` còn trống, dành cho số viên đã được bộ đếm phía server xác định. Cần thống nhất cách tính phát trượt trước khi dùng chỉ số đó.

## Hunk cho chủ sở hữu tệp khác

`Assets/FPS/Features/Missions/Runtime/CampaignCheckpoint.cs`. Suy luận từ 130 tham chiếu và giới hạn hiện hành, một lượt chơi gom 129 hoặc 130 supply trước lần ghi checkpoint sẽ bị validator từ chối. Tăng giới hạn đến số slot tối đa của ba chương vì mỗi chương có 64 bit supply.

```diff
@@ public void Validate()
-                || claimedSupplies == null || claimedSupplies.Count > 128)
+                || claimedSupplies == null || claimedSupplies.Count > 3 * 64)
```

`Assets/FPS/Features/Missions/Runtime/BalanceTrace.cs`. Hunk này giữ tương thích với caller cũ. Ghép cùng bộ đếm phía server khi bổ sung số viên nhắm vào Tank.

```diff
@@ public static void TankEnd(ulong stablePlayerId, CampaignChapter chapter, int partySize,
-            float? carriedAmmo, double duration, string outcome, string encounter)
+            float? carriedAmmo, double duration, string outcome, string encounter, int? roundsAtTank = null)
         {
             if (!TryGetContext(out _, out _)) return;
-            Write(chapter, partySize, "tank_end", stablePlayerId, carriedAmmo, c: duration, d: encounter, text: outcome);
+            Write(chapter, partySize, "tank_end", stablePlayerId, carriedAmmo, b: roundsAtTank, c: duration, d: encounter, text: outcome);
         }
```

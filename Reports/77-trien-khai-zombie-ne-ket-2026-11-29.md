# Mục 5 · Zombie né người chơi, lạc hướng và kẹt đường

Triển khai ngày 29/11/2026 trên working tree `main` tại `cdf24b81`, có các thay đổi local của dự án. [Nghiên cứu và phản hồi gốc](76-nghien-cuu-zombie-ne-ket-2026-11-29.md)

## Hành vi đã triển khai

- Server tách suất đánh theo từng actor khỏi điểm tiếp cận. Zombie thường xét điểm trống trên cả vòng, ưu tiên phía đang tiếp cận và chỉ dùng điểm có đường hoàn chỉnh. Đòn đánh yêu cầu suất của đúng mục tiêu. Cap đọc từ cấu hình độ khó, kể cả khi người chơi đổi độ khó giữa trận. [CODE Assets/FPS/Features/AI/Runtime/AttackSlotManager.cs:160] [CODE Assets/FPS/Features/Characters/Enemies/Runtime/EnemyAI.cs:476]
- Khi hết suất, waiter vào tầm có thể đổi với owner xa nhất đang nhắm cùng actor, ở ngoài tầm đánh và xa hơn ít nhất 1 m. Giữa hai lần đổi có 0,25 giây. Đòn đã cam kết giữ suất qua impact và hồi đòn. Waiter gần giữ vị trí hoặc dịch ngang khi chắn đường. Vị trí ở vòng xa giữ độ phân tán và tránh đẩy zombie ra ngoài chỉ để khớp bán kính. [CODE Assets/FPS/Features/AI/Runtime/AttackSlotManager.cs:183] [CODE Assets/FPS/Features/AI/Runtime/AttackSlotManager.cs:457]
- Đích chạy theo `Transform` của actor trên server, nên thứ tự roster thay đổi không chuyển đường chạy sang người khác. Khi mất actor hoặc zombie rời trận, suất và đòn pending được dọn. Zombie đã despawn không cập nhật AI để lấy lại suất. [CODE Assets/FPS/Features/Characters/Enemies/Runtime/EnemyAI.cs:262] [CODE Assets/FPS/Features/Characters/Enemies/Runtime/EnemyAI.cs:1358]
- Đường partial, invalid hoặc mất trước đích được thử lại dù mục tiêu đứng yên. Owner thiếu tiến triển sẽ nhả suất theo `slotTimeout` mặc định 5 giây và xét điểm khác trước. Kiểm vật cản và cự ly 3D lúc impact để xử lý cửa đóng giữa đòn hoặc hai tầng. Tank, Infector và Screamer tiếp tục đi qua brain riêng. [CODE Assets/FPS/Features/AI/Runtime/AttackSlotManager.cs:299] [CODE Assets/FPS/Features/AI/Runtime/AttackSlotManager.cs:511] [CODE Assets/FPS/Features/Characters/Enemies/Runtime/EnemyAI.cs:1161]

## Kết quả Unity

| Job | Ca kiểm thử | Kết quả |
| --- | --- | --- |
| `2f87887a` | EditMode, giới hạn độc lập số điểm và tái sử dụng chỉ số chờ | `Test run completed: 2/2 passed.` |
| `eb8092ef` | PlayMode trên NavMesh dựng cho test | `Test run completed: 10/10 passed.` Hai hướng tiếp cận, giữ gần và đổi lượt, chọn người đủ điều kiện dù có waiter lâu hơn, giữ đòn đã cam kết, giảm cap, mở lại cửa, owner kẹt đổi đường, cửa đóng giữa đòn, hai tầng và pool. |
| `4c35b164` | Một host và hai client NGO loopback | `Test run completed: 1/1 passed.` Roster đánh lại chỉ số, đường và animation vẫn đúng actor, đồng bộ HP, mất mục tiêu giữa đòn, zombie disable/despawn và tái sử dụng. |
| `8860a3ad` | Host solo, Deploy tới Factory và đo tải Editor | `Test run completed: 1/1 passed.` [SCENE] Prefab zombie chạy trên NavMesh Factory từ `(-125,00, 0,05, -133,00)`. Người chơi ở `(-125,00, 0,08, -137,00)` giảm 100 → 90 HP. Cap hiệu lực là 3. |
| `5ad05a62` | Factory co-op, Editor host và Development client headless | `Test run completed: 1/1 passed.` [SCENE] Người chơi client ở `(-124,00, 0,15, -137,00)` giảm 100 → 89,2 HP sau khi zombie tiếp cận từ `(-124,00, 0,05, -133,00)`. Host và client cùng báo 89,2 HP. |

Log PlayMode ghi hai hướng đều gây 10 sát thương. Waiter trong fixture giữ tại mốc 3,20 m tính từ vị trí ban đầu của người chơi, rồi đổi lượt khi bị áp sát vào tầm đánh. Cửa carving mở lại cho phép tìm đường tới mục tiêu đang đứng yên trong cửa sổ 2 giây của fixture. [Suite NavMesh](../Assets/Tests/HitReaction/PlayMode/EnemyAttackSlotPlayTests.cs) · [Suite NGO](../Assets/Tests/HitReaction/PlayMode/EnemyAttackSlotHostClientTests.cs) · [Suite Factory](../Assets/Tests/Interaction/PlayMode/MatchLoadingHostTests.cs)

Build Development Windows lấy từ working tree hiện tại. Build report ghi `Succeeded`, `errors=0`, `warnings=25`, `seconds=142` trước lượt tương thích cuối. Lượt rebuild script-only sau đó cũng ghi `Succeeded`, `errors=0`, `warnings=25`, `seconds=44`. Test Factory dùng checkpoint backup/restore của fixture Deploy và chạy remote player với `-batchmode -nographics`. Ca co-op đã đạt với binary trước lượt rebuild cuối ở job `5ad05a62`. Lượt chạy lại sau rebuild kẹt ở trạng thái `starting` quá 90 giây và bị Test Runner kết thúc không có test result, nên không dùng làm bằng chứng thất bại gameplay. [Build report](../Builds/CampaignPeer/build-result.txt) · [Log peer](Verification-77/peer-abf47564d54c4414949824c420185a48/Player.log)

### Tải Factory trên host solo

Số dưới đây là log từ fixture trên Factory hiện tại. Mỗi mức dùng 90 mẫu sau warmup, giữ vị trí người chơi và số zombie cố định. Marker Director và pressure đo các đoạn tương ứng của Director. Frame time và cấp phát bao gồm Editor. Median threat được tính theo cách Director đang đếm actor threat, có thể gồm zombie đang truy đuổi có đường hoàn chỉnh.

| Zombie sống | Frame p95 | Director p95 | Pressure p95 | GC/frame p95 | Threat median |
| ---: | ---: | ---: | ---: | ---: | ---: |
| 0 | 10,98 ms | 26,90 µs | 13,40 µs | 24.735 B | 0 |
| 10 | 13,04 ms | 34,60 µs | 19,70 µs | 25.023 B | 4 |
| 30 | 15,09 ms | 31,40 µs | 22,80 µs | 24.825 B | 4 |
| 70 | 21,32 ms | 42,20 µs | 32,00 µs | 25.569 B | 4 |

Hai job đối chứng trước khi sửa (`e25c80d9`, `5eae4e5e`) mất trạng thái Test Runner sau domain reload và trả về 0 test. Dữ liệu cũ về bán kính và điểm tiếp cận đến từ đối chiếu code trong báo cáo 76. Bảng trên cho thấy chi phí theo mật độ của bản mới. Chưa có bộ số liệu CPU trước và sau ở cùng mật độ, và chưa có replay của tình huống người chơi gặp hôm 22/11.

## Kỹ năng áp dụng

- `tune-enemy-ai` và `unity-navmesh` dùng để phân biệt mục tiêu, suất, ý định di chuyển và đường hoàn chỉnh. Counter kẹt bỏ qua các khoảng chờ tính đường và đang bị khóa.
- `unity-csharp-scripting` dùng để dọn assignment ở lifecycle của enemy và dùng lại bộ đệm path, raycast. `ponytail` dùng lại cooldown, cap, NavMeshAgent, trạng thái melee và fixture Deploy hiện có.
- `debugging-and-error-recovery`, `unity-skills` và `unity-test` dùng để chạy fixture tái hiện nhỏ, đọc job theo kết quả thực tế và thực hiện Save Gate quanh các lượt chạy Editor.
- `code-review-and-quality` dùng để soát đổi lượt, lifecycle NGO và các ca kẹt trong review độc lập. Đã bổ sung hồi quy cho waiter lâu hơn thiếu cự ly đổi lượt và zombie còn enabled sau `Despawn(false)`.
- `unity-build-pipeline` dùng lại script build Development hiện có, xác nhận `BuildReport` và chạy chính binary mới trong ca đồng bộ HP.

# Audit QA toàn diện — Outbreak Protocol (Claude × Codex, 2026-12-04)

> Vòng 2 đã mở rộng và thay thế báo cáo này: [QA-Audit-Toan-Dien-2026-12-04.md](QA-Audit-Toan-Dien-2026-12-04.md). Đáng chú ý nhất: mục #6 bên dưới nay là cơ chế gây softlock P0 ở Factory, và điểm cộng "radio có phụ đề" ở mục #9 không có giọng đọc đi kèm.

## 1. Phương pháp

- **Người audit:** Claude (Opus 5.5) và Codex (gpt-6.2-sol, reasoning xhigh, sandbox read-only). Hai bên audit độc lập theo *Game Design & Quality Audit Checklist* của người dùng, sau đó phản biện nhau thêm 3 vòng (tổng cộng 4 lượt trao đổi). Codex đã ký duyệt danh sách cuối.
- **Quy tắc:** mỗi phát hiện Codex nêu đều được Claude đọc lại trong code trước khi chấp nhận, và ngược lại. Mỗi dòng ghi loại bằng chứng: [CODE], [DOC], [REPORT] hoặc [SUY LUẬN].
- **Phạm vi:** đọc tĩnh mã nguồn, scene/prefab YAML, Master Canon, todolist, feedback playtest 2026-11-22 và các báo cáo trong `Reports/`. Mốc Git `5d97446f`. **Không** chạy Unity, Play Mode hay build. Không sửa file nào ngoài báo cáo này.
- **Mức ưu tiên:** P0 crash/mất tiến trình/softlock; P1 trải nghiệm cốt lõi; P2 chất lượng trải nghiệm; P3 polish. Một số mục ghi "tác động P0, ưu tiên P1": hậu quả nặng nhưng điều kiện kích hoạt hẹp.
- **Bối cảnh đã chốt:** runtime dùng tiếng Anh xuyên suốt ([todolist mục A](../Documents/todolist.txt)), nên việc chưa có bản tiếng Việt khi chạy game không bị tính là lỗi localization.

## 2. Nhận định chung

Phần server-authoritative và chống softlock được làm kỹ. Rủi ro lớn nằm ở hai nhóm:

1. **Luồng ngoài happy path:** người vào muộn, resume checkpoint, chuyển chương khi mạng chập chờn.
2. **Cao trào chương:** fiction và cơ chế chưa khớp. HUD yêu cầu phòng thủ, nhưng server chỉ đếm giờ.

## 3. Top 10 lỗi đã thống nhất

| # | Mức | Hạng mục | Vấn đề | Bằng chứng | Hướng sửa | Cách kiểm chứng |
|---|---|---|---|---|---|---|
| 1 | **P1, tác động P0** | Quest flow, late join | Chính sách cho người vào muộn không nhất quán. Người vào muộn bị đặt Spectating (`IsDead=true`), rồi được hồi sinh khi sang chương. Họ dùng được thiết bị, nhưng server từ chối cho họ ghi hồ sơ vì không thuộc insertion roster. Debrief cũng không đếm họ. Nếu chỉ người vào muộn còn sống, tuyến Northbridge bị chặn ở P046. Muốn đi tiếp, đội buộc phải wipe rồi retry. | [CODE] [CampaignMissionController.cs:404](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs:404), [:515](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs:515), [:634](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs:634), [:284](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs:284); [PlayerHealth.cs:113](../Assets/FPS/Features/Characters/Player/Runtime/PlayerHealth.cs:113) | Dùng roster đang tham chiến cho cả quyền ghi hồ sơ lẫn thống kê, giữ nguyên kiểm tra tầm với phía server. | Client vào giữa Factory, sang Northbridge, host chết trước khi ghi P046; sau đó đối chiếu debrief. |
| 2 | P1 (rủi ro) | Save/Resume | Nếu xác minh danh tính của client hết hạn trước lúc lưu, checkpoint ghi owner rỗng. Khi resume, server tìm theo ID đã xác minh, không khớp nên chuyển người đó sang Spectating tới hết chương. Tiến trình đội không mất, nhưng người chơi mất quyền chơi. | [CODE] [CampaignMissionController.cs:838](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs:838), [:947](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs:947), [:989](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs:989); [CampaignCheckpoint.cs:179](../Assets/FPS/Features/Missions/Runtime/CampaignCheckpoint.cs:179) | Thử xác minh lại trước khi lưu. Báo rõ slot nào chưa thể khôi phục. | Làm gián đoạn UGS lúc xác minh, lưu, mở phòng mới, đối chiếu HP, đạn và vật tư. |
| 3 | P1 (cần kiểm chứng) | Core loop, ludonarrative | Cao trào Factory và B2 chỉ là đồng hồ đếm giờ. Pha Encounter không kiểm vị trí của đội. "Truyền xong" được đánh dấu ở giây 55 (số viết cứng, không nằm trong `CampaignSettings`). Trong khi đó HUD ghi "Defend the approach" / "Hold the extraction route". Cả đội có thể bỏ máy phát và trốn vào góc 90 giây mà vẫn qua. Northbridge (né Tank, D16) chưa đủ căn cứ để xếp P1. | [CODE] [CampaignMissionController.cs:455-461](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs:455); [CampaignHUD.FactoryDestinations.cs:110](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.FactoryDestinations.cs:110), [:128](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.FactoryDestinations.cs:128); [CampaignSettings.cs:14](../Assets/FPS/Features/Missions/Runtime/CampaignSettings.cs:14) | Cho vị trí và việc chia vai tạo lợi thế thật, ví dụ tiến độ truyền chậm lại khi không ai giữ máy phát. Đưa mốc 55 giây vào settings. | So lượt giữ tuyến với lượt cả đội rút vào chỗ trú: thời gian, sát thương, đạn, số lần gục. |
| 4 | P1 (rủi ro) | Technical, chuyển chương | Khi chuyển chương, nếu một client vẫn kết nối nhưng chưa xác nhận relocate (`CampaignTransferPending` hoặc `!IsInputReady`) quá `transferSeconds + 20` = 26 giây, **cả đội** bị Failed. Client khựng mạng mà chưa rớt hẳn thì không được hưởng disconnect grace. | [CODE] [CampaignMissionController.cs:519-523](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs:519); [PlayerHealth.cs:88](../Assets/FPS/Features/Characters/Player/Runtime/PlayerHealth.cs:88) | Báo rõ peer nào đang được chờ. Cho peer chậm spectate hoặc vào sau thay vì đánh rớt cả đội. | Trì hoãn ack của một client đang kết nối vượt ngưỡng. |
| 5 | P1 (rủi ro) | Level/flow | Hết thời gian chờ boarding ở Factory, một người trong vùng là đủ để chuyển chương. Người còn sống ở ngoài vùng không được dịch chuyển (ở Factory chỉ người chết được relocate). Cơ chế cứu hộ chỉ xử lý người rơi khỏi map. Đồng đội có thể kẹt sau cổng. | [CODE] [CampaignMissionController.cs:462](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs:462), [:513](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs:513); [WorldRecoveryService.cs:27](../Assets/FPS/Features/World/Runtime/WorldRecoveryService.cs:27) | Bảo đảm luôn có lối đi bộ để nhập đội, hoặc relocate người ở lại, kèm chỉ đường. | Client đứng sâu trong kho lúc host chuyển chương, rồi tự tìm đường tới Northbridge. |
| 6 | P2 | UX, feedback | Giữ F để kích hoạt objective encounter (service route, thang B2, máy phát) khi đứng ngoài `preparationArea`: hành động chạy đủ thời gian rồi bị xóa im lặng. Server không gửi feedback, không thêm `releaseRequired`, và heartbeat tiếp theo lại mở hold mới. HUD có thể đứng ở trạng thái "đầy". `HoldRpc` chỉ kiểm tầm với 2,5 m. | [CODE] [CampaignMissionController.cs:680-684](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs:680), [:707-708](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs:707); [CampaignHUD.cs:439](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.cs:439) | Kiểm vùng ngay khi bắt đầu giữ và báo lý do hủy. | Giữ F ở mép vùng chuẩn bị của nút thang Northbridge, đứng ở cả hai phía ranh giới. |
| 7 | P2 | Mechanics, guidance | Giải đố thực chất là so chuỗi. Đáp án nằm nguyên văn trong hồ sơ, có chỗ nằm luôn trong mô tả objective (Obj 17 chính là đáp án mask 13). Nhãn lựa chọn ở nhà xác tự lộ đáp án ("CONTRADICTION: ..."). Chọn sai không mất gì nên thử lần lượt là qua; Power chỉ có 5 mask hợp lệ. Cảm giác làm điều tra viên bị rút còn tra cứu. Quy trình cấp điện trong FILE_08 hợp vai kỹ thuật viên nên giữ, nhưng khiến bước này là thi hành, không phải suy luận. | [CODE] [CampaignTypes.cs:529-558](../Assets/FPS/Features/Missions/Runtime/CampaignTypes.cs:529); [DOC] [Master Canon](../Documents/Outbreak-Protocol-Master-Canon.md) (Objective 12/13/17, FILE_08, câu "Wrong choices only return feedback") | Giữ quy trình hợp bối cảnh, nhưng ở bước điều tra yêu cầu đối chiếu dữ kiện từ hai nguồn trở lên. Bỏ chỗ mô tả objective lặp lại đáp án. | Cho người mới giải: so người giải thích được căn cứ với người thử lần lượt. |
| 8 | P2 | Combat, fairness | Đòn vung tay của Tank (3,5 m, góc 120°) chọn mục tiêu theo bán kính và góc, không kiểm vật cản. Đòn slam AoE 4,5 m xuyên vật cản được coi là lựa chọn thiết kế (shockwave). | [CODE] [SI_Tank.cs:343-399](../Assets/FPS/Features/Characters/Enemies/Runtime/SpecialInfected/SI_Tank.cs:343); [Tank.prefab](../Assets/FPS/Features/Characters/Content/Enemies/Tanker/Prefabs/Tank.prefab) | Linecast che chắn tại thời điểm đòn trúng. | Đóng cửa trong lúc Tank lấy đà, đặt client ở phía bên kia trong tầm. |
| 9 | P2 | Accessibility | Không đổi được phím Move/Jump/Sprint (AZERTY, người thuận tay trái). Không có tùy chọn giảm chuyển động, dù head bob vừa được thêm theo feedback. Không có FOV hay preset colorblind/tương phản cao. Reader đọc thẳng phím Space để chọn dòng, nên nếu gán Interact vào Space sẽ xung đột (P3, ngách). Điểm cộng: radio có phụ đề, HUD chỉnh được opacity. | [CODE] [SettingsUI.cs:27-58](../Assets/FPS/Features/UI/Runtime/SettingsUI.cs:27), [:338-347](../Assets/FPS/Features/UI/Runtime/SettingsUI.cs:338); [CampaignHUD.Reader.cs:582](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.Reader.cs:582) | Thêm rebind cho di chuyển, tùy chọn giảm chuyển động và FOV. Dùng action riêng cho reader và báo khi phím bị trùng. | Đổi phím, mở lại game, hoàn thành terminal Shipping. |
| 10 | P2 | Guidance, UX | Prompt chỉ hiện chữ "Hold" sau khi người chơi đã bắt đầu giữ, nên người mới bấm nhả rồi tưởng không có phản hồi. | [CODE] [CampaignInteractable.cs:115-120](../Assets/FPS/Features/Missions/Runtime/CampaignInteractable.cs:115) | Hiện yêu cầu giữ ngay khi người chơi nhìn vào thiết bị. | Đếm số lần bấm hụt ở cần gạt đầu tiên trong lượt chơi đầu. |

## 4. Điều kiện phát hành (không xếp chung với lỗi)

- **Blind playtest:** chưa có kết quả với người chơi mới, chạy cả host và client trên cùng build, sau các thay đổi HUD và chỉ dẫn gần đây. Báo cáo HUD mới nhất chỉ có test chụp tự động. Cần ghi lại bước đầu tiên người chơi cần trợ giúp, các tín hiệu đọc sai và thời gian đi sai đường. [REPORT] [HudAlignment-2026-12-03.md](HudAlignment-2026-12-03.md)
- Hai bên thống nhất tách mục này khỏi bảng lỗi, vì đây là khoảng trống quy trình. Xếp chung với lỗi sẽ làm sai thứ tự sửa.

## 5. Backlog P2/P3 (đã xác nhận)

| Mức | Vấn đề | Bằng chứng |
|---|---|---|
| P2 | D05 (bản hai người) vẫn dặn kiểm tra Logistics dù nhánh đó có thể xong trước Power. Ở B2, câu "Sending…" gán cho một operative ngay lúc mới giữ nút, kể cả khi người chơi thả tay giữa chừng. | [CODE] [CampaignContentCatalog.asset:865](../Assets/FPS/Features/World/Content/Campaign/Data/CampaignContentCatalog.asset:865); [CampaignHUD.Reader.cs:545](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.Reader.cs:545) |
| P2 | Radio Log (`Journal`) không ghi đối đáp D22–D23. Người bỏ lỡ lúc giao tranh sẽ không biết có lệnh che giấu và lời bác bỏ, tức là mất nút thắt chủ đề. | [CODE] [CampaignDialogue.cs:80-91](../Assets/FPS/Features/Missions/Runtime/CampaignDialogue.cs:80) |
| P2 (biên tập) | FILE_06 và FILE_09 nói thẳng thông điệp với người đọc ("Whoever examines the records must see...", "Removing the identity fields would erase the link..."). FILE_12 và FILE_21 vẫn giữ được giọng riêng của Hale và Maya. | [DOC] [Master Canon](../Documents/Outbreak-Protocol-Master-Canon.md) FILE_06/09/12/21 |
| P2 | Thoại của operative gắn với vị trí trong đội chứ không gắn với cá tính: đổi roster thì câu giữ nguyên. Thử bỏ tên người nói vẫn đoán được vai, nhưng không nhận ra cá tính. | [CODE] [CampaignDialogue.cs:30](../Assets/FPS/Features/Missions/Runtime/CampaignDialogue.cs:30); [CampaignContentCatalog.asset:840](../Assets/FPS/Features/World/Content/Campaign/Data/CampaignContentCatalog.asset:840) |
| P2 | Chấm waypoint Factory sát tracker biến mất ở ca host (test đã fail); ca client đạt. | [REPORT] [SceneAuthoring-P4-2026-12-03.md](SceneAuthoring-P4-2026-12-03.md) |
| P2 | Zombie thường ở Factory chuyển sang Chase xuyên vách ở 19 m: trạng thái Idle chỉ xét cự ly. | [CODE] [EnemyAI.cs:336](../Assets/FPS/Features/Characters/Enemies/Runtime/EnemyAI.cs:336); [REPORT] [84-kiem-chung-muc-10-factory-2026-12-01.md](84-kiem-chung-muc-10-factory-2026-12-01.md) |
| P2 | Ở mức nhiễm Critical/Sepsis, người nhiễm phát tín hiệu hút zombie, nhưng cả 4 prefab người chơi để trống clip ho tương ứng, nên đồng đội không biết ai đang hút địch. | [CODE] [PlayerInfectionController.cs:317](../Assets/FPS/Features/Characters/Player/Runtime/PlayerInfectionController.cs:317); 4 prefab trong `Assets/FPS/Features/Characters/Content/Players/` |
| P3 | Khi mọi cách spawn Tank đều thất bại, fallback chống softlock đặt `factoryTankDefeated = true`. Hành vi này có chủ đích; chỉ cần trạng thái/telemetry riêng để phân biệt "bỏ qua" với "đã hạ". Hiện mới thấy fallback trong ca cố ý tiêm lỗi. | [CODE] [CampaignTypes.cs:396-402](../Assets/FPS/Features/Missions/Runtime/CampaignTypes.cs:396); [REPORT] [11-sua-tank-spawn-2026-11-11.md](11-sua-tank-spawn-2026-11-11.md) |

## 6. Những chỗ hai bên đã sửa nhau

| Mục | Ban đầu | Sau phản biện | Lý do |
|---|---|---|---|
| Late join (CX-01) | P0 | P1, tác động P0 | Điều kiện kích hoạt hẹp; vẫn có lối thoát bằng wipe rồi retry. Gốc lỗi được viết lại là chính sách late-joiner không nhất quán. |
| Resume ID rỗng (CX-02) | P0 | P1 rủi ro | Hậu quả là người chơi bị Spectating cả chương, đội không mất tiến trình. |
| Tank xuyên vật cản (CX-03) | P1 | Swing P2, slam là quyết định thiết kế | Tầm 3,5 m; chưa chỉ ra được vách cụ thể trong arena. |
| Fallback Tank (CX-05) | P1 | P3 | Là anti-softlock canon yêu cầu; chưa có bằng chứng xảy ra trên tuyến chơi thường. |
| Tank 5.000 HP (CX-12) | P2 | Bỏ | Phép tính "200 phát thân" bỏ qua hitbox đầu ×4, vũ khí khác và tiếp tế. |
| Operative không có thoại (Claude CL-10) | P2 "đội không nói" | P2 "thoại theo vị trí, không theo cá tính" | Codex chỉ ra Vega và Raven có câu thoại. |
| FILE_08 ghi sẵn lời giải (Claude CL-09) | Lỗi world logic | Gộp vào giải đố (#7) | Quy trình viết sẵn hợp vai kỹ thuật viên bảo trì. |
| Cao trào chỉ là timer (Claude CL-04) | P2 agency | P1 cho Factory và B2 | Có bằng chứng cơ chế: HUD hứa phòng thủ nhưng server không kiểm vị trí. |
| Encounter Asylum 35 giây (Claude CL-07) | P2 pacing | Cần đo | Tank gây áp lực từ trước pha Encounter. Cần đo từ lúc Tank xuất hiện tới boarding. |

## 7. Chưa kiểm chứng được bằng đọc tĩnh

- Cảm giác bắn và di chuyển, recoil, phản hồi trúng đòn; độ rõ âm thanh khi giao tranh; độ khó thực tế; art direction.
- Hiệu năng (FPS, bộ nhớ, thời gian loading).
- Co-op 4 người thật trên mạng mất gói, đặc biệt là reconnect khi đang chuyển chương hoặc khi xác minh danh tính hết hạn.
- Ca crash khi mở journal ở 4K mới được ghi nhận trong Unity Editor lúc chụp ảnh; cần thử trên bản build Windows trước khi xếp là crash của game. [REPORT] [SceneAuthoring-P3-2026-12-03.md](SceneAuthoring-P3-2026-12-03.md)
- Giá trị chơi lại từ encounter và loot cần đo qua nhiều lượt.

## 8. Điểm mạnh có bằng chứng

1. **Server-authoritative chặt:** client chỉ gửi ID; server tự chọn nguồn hồ sơ trong tầm với và kiểm life state, phase. [CODE] [CampaignMissionController.cs:626-646](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs:626)
2. **Chống softlock có chủ đích:** Tank không spawn được thì sự kiện được bỏ qua; vật phẩm nhiệm vụ không mất khi chết; chọn sai không tiêu vật phẩm. [CODE] [CampaignTypes.cs:396](../Assets/FPS/Features/Missions/Runtime/CampaignTypes.cs:396)
3. **Gợi ý chia 3 tầng** và luôn nói rõ vì sao mục tiêu đang bị khóa ("Requires: ..."). [CODE] [CampaignTypes.cs:250-254](../Assets/FPS/Features/Missions/Runtime/CampaignTypes.cs:250)
4. **Hồ sơ có giọng văn riêng theo thể loại** (quy trình, biên bản, email, thư riêng), và câu chuyện bám chặt vào chuỗi nhiệm vụ AL-04 → P046 → E-02. [DOC] [Master Canon](../Documents/Outbreak-Protocol-Master-Canon.md)
5. **Recovery đã được kiểm trên Relay:** hai client vào phòng theo thứ tự đảo ngược vẫn nhận đúng HP, đạn và medkit. [REPORT] [CampaignSessionRecovery-2026-12-03.md](CampaignSessionRecovery-2026-12-03.md)

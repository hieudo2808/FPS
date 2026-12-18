# Rà soát trận co-op Outbreak Protocol ngày 15/12/2026

**Điểm chính** — Sau khi mở khóa bảng nhiệm vụ, một người bấm F một lần. Đủ đội thì vào phòng thủ ở lần kiểm tra kế tiếp. Từ lúc đồng hồ chạy, cả hai được rời vùng ở cả ba chương. Cổng bệnh viện chỉ cần đi vào đường. Xem mục 2 để đối chiếu từng mốc trong log.

**[Bản trình bày 13 trang có mục lục, ảnh và sơ đồ đúng tỷ lệ](2026-12-16-Outbreak-Protocol-Coop.pdf)** · Tập hợp và chuyển cảnh ở trang 2–7, tương tác và AI ở trang 8–10, nhân vật ở trang 11, kết quả kiểm thử ở trang 12 và ảnh viền sàn ở trang 13.

## Thay đổi đã thực hiện ngày 16/12

[Máy chủ tự đếm người](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs#L515) khoảng 10 lần mỗi giây. Đã bỏ Ready riêng, bỏ giữ F 3 giây ở ba bảng khởi động và bỏ đếm thêm 5 giây. Các thao tác lấy hộp chứng cứ, giải câu đố, cứu đồng đội và nút Ready tại lobby giữ nguyên. Hộp chứng cứ và bảng khởi động là hai mục tiêu khác nhau. Ví dụ ở Factory, hộp tại X 118,6 / Z 58, bảng tại X 129,6 / Z 93,7.

| Tình huống | Hành vi sau sửa |
|---|---|
| Bảng đã mở khóa | Một người bấm rồi thả F ngay tại tủ mở đường, bảng gọi thang hoặc máy truyền Lab. Máy chủ kiểm tra tầm và tầm nhìn. |
| Đủ 2/2 ngay lúc bấm | Vào phòng thủ ở lần kiểm tra tiếp theo. Không cần bấm F lần hai hoặc đứng yên. Ở bệnh viện, Tank đang chờ xuất hiện cũng không giữ đội ở pha chuẩn bị. |
| Mới 1/2 | Tính người còn khả năng hành động trong vùng hoặc với tới bảng. Người thứ hai tới thì vào ngay. Giữ hạn dự phòng 20 giây cho đội thiếu người, sau đó cần ít nhất một người trong vùng. 0/2 không tự chạy. |
| Đang phòng thủ | Factory 60 giây, viện 35 giây, Lab 90 giây. Đi đâu trong khu cũng được. Lab tự xác nhận dữ liệu ở giây 55. |
| Hết giờ | Đi vào đường hoặc cabin. Không giữ F, không có đếm phụ 5 giây. Nhiệm vụ bắt buộc, cửa đang bị người chắn và thời gian thang di chuyển vẫn được xét. |

| Trước · 02:24 ở Lab | Sau · đang chờ | Sau · đã vào phòng thủ |
|---|---|---|
| ![Giữ F ở Lab](Coop-2026-12-16-Truoc-Ready-Lab.jpg) | ![Chờ đồng đội](Coop-2026-12-16-Sau-Factory-1.png) | ![Đồng hồ phòng thủ](Coop-2026-12-16-Sau-Factory-2.png) |

Ảnh sau lấy từ BodyCam trong GameScene Factory, dùng trạng thái thử trên một host để so HUD. Bài mạng chạy riêng. Cả hai máy cần cùng [giao thức 22](../Assets/FPS/Features/Networking/Runtime/NetworkSessionContracts.cs#L11) do thay đổi dữ liệu đồng bộ. Schema snapshot vẫn là 13.

## Dữ liệu và phạm vi

- [H · LogPlayer1, host](../TeamLog/LogPlayer1/Diagnostics/Session-20261215-160553-726-873269ef1e38444d9c1ad72b2554398d.log) và [C · LogPlayer2, client](../TeamLog/LogPlayer2/Diagnostics/Session-20261215-160643-284-4579663b6c834309b0de3f5e514c7ccc.log). H và C bên dưới chỉ số dòng trong hai tệp này. Đồng hồ ghi lệch khoảng 56 giây theo các lần đổi pha, nên ghép theo sự kiện. Không coi độ lệch đó là độ trễ mạng.
- [Build H](../TeamLog/LogPlayer1/Player.log#L32) và [build C](../TeamLog/LogPlayer2/Player.log#L31) cùng `0.2.0 / 52f7ce8f2493-dirty`, protocol 20, schema 13 và cùng GUID ở dòng 1 của hai log. Mã đang đọc cùng commit gốc nhưng có thay đổi chưa commit, chưa chứng minh trùng từng tệp với bản đã đóng gói.
- [Video 05:08](file:///C:/Users/hieud/Videos/Captures/Outbreak%20Protocol%202026-12-15%2023-28-40.mp4) bắt đầu lúc đang xem đồng đội ở Lab. Đã lấy mẫu xuyên suốt và xem dày hơn ở đoạn lửa, cửa và kết phim. Ảnh đính kèm cho thấy túi y tế rời bàn tay.
- Cả 164 mẫu H và 161 mẫu C trong trận đều ghi `errors=0`. [PlayerDiagnostics](../Assets/FPS/Core/Runtime/Diagnostics/PlayerDiagnostics.cs#L89) thường lấy mẫu cách 10 giây và khi đổi trạng thái. Không có bản ghi từng phím, phát bắn, mục tiêu của zombie hay vật chặn cửa. [Host kết thúc phiên](../TeamLog/LogPlayer2/Player.log#L250) khi đã về lobby.
- [TestResults.xml](../TeamLog/LogPlayer1/TestResults.xml#L35) có một test thất bại ở bước “Tank turns to attack” lúc 15:47 UTC, trước trận. Cần kiểm tra riêng khả năng quay người của Tank. Kết quả này không đo phân bổ mục tiêu của zombie thường.

## 1. Factory đầu trận · host bị lỗi, máy join bắn được

**Người chơi đã xác nhận vai trò.** H36–42 và C34–40 cho thấy cả hai đã qua Insertion, hết chặn input toàn cục. RTT 350 ms ở C37–39 là của máy join. H39–41 ghi 135, 141 và 125 ms. Không có căn cứ quy lỗi host cho giá trị 350 ms.

**Đã tái hiện một đường từ chối.** [Đồng hồ di chuyển](../Assets/FPS/Features/Networking/Runtime/NetworkTimer.cs) xử lý tối đa 8 tick mỗi khung hình và có thể lệch giờ máy chủ khi tải cảnh. Mã cũ lấy luôn tick mẫu của host làm thời điểm hành động. [Máy chủ](../Assets/FPS/Features/Weapons/Runtime/WeaponFireHandler.cs#L290) có thể trả InvalidTick với độ lệch vừa phải, còn mẫu quá cũ lại được đưa về hiện tại. Trong [lần thử trước sửa](Coop-2026-12-16-Factory-Truoc.xml), ba lệnh tự nhiên được nhận, lệnh cố tình lùi 13 tick ở 60 Hz bị từ chối, số đạn vẫn 22.

**Đã sửa và kiểm tra** [PlayerMovement.EstimateActionTick](../Assets/FPS/Features/Characters/Player/Runtime/PlayerMovement.cs#L545) lấy giờ server cho host và giữ tick mẫu để tra hướng. Không đổi cách ước tính của client. [Thử lại sau intro Factory](Coop-2026-12-16-Factory-Sau.xml) với mục tiêu EnemyHealth thử cách 2,5 m, cả bốn lệnh đều trừ đạn và giảm HP mỗi mục tiêu từ 100 xuống 75. Lần thứ tư đưa mốc lùi 13 tick qua hàm đã sửa. Đây là bài host riêng, gọi đường xử lý trong game, không mô phỏng thao tác chuột hoặc Relay. Chưa đủ dữ liệu xác nhận nguyên nhân của trận cũ.

[Log mẫu mới](../Assets/FPS/Core/Runtime/Diagnostics/PlayerDiagnostics.cs#L103) thêm số người trong vùng, lý do chờ, trạng thái Tank và kết quả xử lý lệnh bắn gần nhất. Đây vẫn là ảnh chụp theo thời điểm, không ghi toàn bộ lịch sử thao tác.

## 2. Ready, vùng phòng thủ và cửa · P1

### So sánh thời gian chuẩn bị trong bản chơi 15/12

| Mốc | Thời gian từ Preparing đến Encounter phía host | Bằng chứng |
|---|---:|---|
| Factory H76–79 / C74–77 | 25,15 giây | Mẫu đầu cả hai ở gần bảng. Sau khoảng 10 giây H77 ra ngoài. Tới H78 host trở lại nhưng C76 đã ra ngoài. |
| Bệnh viện H100–111 / C98–109 | 107,51 giây | Bốn cặp mẫu đầu đều trong vùng. H100 là (145,06 / −3,76 / 239,69), C98 là (146,27 / −3,76 / 240,31). H104–109 host đã rời vùng. |
| Lab lượt 1 H135–138 | khoảng 25 giây | Hai cặp đầu cùng trong vùng. C135 đã chạy ra. |
| Lab lượt 2 H180–183 | 21,12 giây | Lần sau đã chuyển sang phòng thủ và kết thúc được trận. |

**Điều đã xác minh.** Khi log bắt đầu ghi Preparing, bước kích hoạt thiết bị đã xong. Vì vậy 3 giây vận hành bảng không nằm trong 107,51 giây. Bản cũ còn đòi từng người giữ F để Ready, kiểm tra việc xuất hiện Tank và đủ điều kiện liên tục 5 giây. Sau hạn 20 giây vẫn cần người hợp lệ. Video 02:24 ở Lab hiện 2/2 trong vùng nhưng Ready 0/2. Khoảng 25 giây ở Factory và Lab phù hợp với 20 + 5 giây. Không có log phím, trạng thái Ready và Tank để kết luận chính xác nguyên nhân của 107,51 giây. Bốn mẫu cách nhau 10 giây cũng không chứng minh cả hai đứng yên liên tục.

**Các vùng mới** trong [GameScene](../Assets/FPS/Scenes/GameScene.unity), đơn vị mét, thứ tự X × Z. Sơ đồ trang 3–4 PDF.

| Vị trí | Trước | Sau | Ý nghĩa |
|---|---|---|---|
| Factory | 18 × 18 | 20 × 24 | Tâm X 124 / Z 102,2. Có thêm chỗ phía bàn. |
| Bệnh viện | 4 × 3,5 | 9 × 9 | X 141,8–150,8 và Z 234,285–243,285. Y từ −4,1 đến −0,5 để không nhận tầng trên. |
| Lab | 12 × 16 | 12 × 16 | Chỉ dùng để bắt đầu. Sau đó không cần ai ở lại. |
| Đường vào viện | 5,3 × 8,5 | 10 × 23 | X 120–130, Z 175–198. Dùng tâm người thay vì cả bề ngang capsule. |
| Thang viện | 1,55 × 1,80 hữu dụng với capsule bán kính 0,5 | 2,55 × 2,80 | Vẫn chống kẹp ở cửa. |
| Cabin cuối | 4,40 × 4,10 theo trục cabin | 4,90 × 4,10 | Nới mỗi bên 25 cm theo Z thế giới. |

**Cổng vào viện.** H85 / C83 ghi Z 149,72 / 136,02. Đến H86 / C84 mới ghi Transitioning ở Z 193,49 / 194,87. Khoảng 8,03 giây ở host gồm cả chạy tới cổng. Cổng vốn không yêu cầu giữ F. Vùng cũ bắt đầu ở Z 188,75, sau cánh cổng tại Z 188. [Luật mới](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs#L601) nhận từ ô đường đầu tiên, sớm hơn 13,75 m. Đủ người thì chuyển khu tại chỗ, giữ cổng đầu mở đến khi người cuối vượt qua. Nếu thiếu người, giữ cơ chế dự phòng sau 20 giây từ lần đầu có người vào đường, tìm vị trí đến an toàn rồi đưa cả đội sang.

**Đồng hồ Lab.** H138–177 kéo dài 361 giây rồi thua. Trong 17/20 cặp H138–157 và C136–155, cả hai cùng ngoài vùng. 03:15–03:19 video dừng ở 57 giây. Trước đây, trước mốc truyền xong, vùng trống quá 3 giây sẽ khóa đồng hồ. [Bộ đếm mới](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs#L536) chỉ xét thời gian chơi, tự truyền ở giây 55 và mở bước rút đội ở giây 90.

### Viền vùng tập hợp trong game

[HUD](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.Navigation.cs#L182) lấy viền từ chính BoxCollider dùng để đếm người. Mỗi máy vẽ theo trạng thái nhiệm vụ đã đồng bộ. Ba vùng chuẩn bị hiện sau khi bật bảng và tắt khi phòng thủ bắt đầu. Đường vào viện và hai cabin hiện trong bước tập hợp để đi tiếp rồi tắt khi chuyển cảnh. Người chơi không cần bật waypoint. Viền dùng màu nhấn của SelectedUiTheme và không có va chạm. Người với tới bảng vẫn được tính nếu đứng sát ngoài viền.

| Góc nhìn thử trong GameScene | Tắt viền | Bật viền |
|---|---|---|
| Factory | ![Factory trước](Coop-2026-12-16-Ban-truoc.png) | ![Factory sau](Coop-2026-12-16-Ban-sau.png) |
| Đường vào bệnh viện | ![Đường trước](Coop-2026-12-16-Duong-truoc.png) | ![Đường sau](Coop-2026-12-16-Duong-sau.png) |

[Bài kiểm tra sáu vùng](Coop-2026-12-16-Vien-vung.xml) chạy trên host trong GameScene, đặt pha để kiểm tra hiện, ẩn và đối chiếu tọa độ các điểm viền với cạnh vùng. Ảnh chụp cùng góc máy khi bật và tắt viền, không phải ảnh của trận cũ. [Bài host và client nội bộ](Coop-2026-12-16-Vien-vung-mang.xml) kiểm tra luồng vào vùng, chưa quan sát trực tiếp viền trên máy join.

### Cửa cuối có hai đường hủy khác nhau

**Đã thấy** ở 04:29–04:36, HUD từ 2/2 sang đóng cửa rồi trở lại 1/2. H196–199 và C190–193 cùng ghi `Transitioning → AwaitingParty → Transitioning → Completed`. Client mất máu 45 → 36 → 27. Host đứng nguyên.

**Dấu hiệu mạnh nhất** là client lùi ra mép cabin. [Cabin](../Assets/FPS/Scenes/GameScene.unity#L534473) xoay −90° quanh Y, tâm Z thế giới 302,885 m. [Vùng tập hợp trong cabin](../Assets/FPS/Scenes/GameScene.unity#L262209) trước sửa rộng 4,4 m theo trục tương ứng, mép Z tối đa 305,085 m. C190–191 ghi Z = 305,22 m, vượt khoảng 13,5 cm. C192 ghi 303,35 m khi đóng lại thành công. [Lab xét tâm](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs#L658). Vị trí này do client ghi, chưa có tọa độ server của client đúng khung hình hủy.

**Khả năng thứ hai** là [cảm biến cửa](../Assets/FPS/Features/Missions/Runtime/CampaignDoor.cs#L78) nhận cả collider có Rigidbody ngoài nhân vật. [UpdateTransition](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs#L690) trả về tập hợp khi thiếu người hoặc cửa đang đóng có vật cản. Cả hai đều làm mất thời gian đã đếm. Zombie ở gần chưa đủ để kết luận nó là vật cản.

**Sau sửa** mép mới ở Z 305,335 m nên điểm C1 nằm trong vùng. [Cảm biến](../Assets/FPS/Features/Missions/Runtime/CampaignDoor.cs#L79) bỏ qua Rigidbody thuộc EnemyHealth, vẫn chặn khi người đứng trong khe hay vật cản khác có Rigidbody. Người rời hẳn trước khi khóa cửa vẫn có thể làm hủy chuyển cảnh.

## 3. Đạn và nhặt đồ · P2, đã xác định các giới hạn

- [Thùng chiến dịch](../Assets/FPS/Features/Missions/Runtime/CampaignSupply.cs#L21) đã ưu tiên primary bất kể loại. [Quy tắc tiếp đạn](../Assets/FPS/Features/Missions/Runtime/CampaignTypes.cs#L232) chỉ cho bù đầy khi thiếu ít nhất 1/3 dự trữ. Ví dụ sức chứa 90 thì còn 61 bị từ chối, còn 60 mới được nhận. [Hàm cấp đạn](../Assets/FPS/Features/Weapons/Runtime/WeaponFireHandler.cs#L718) còn thử món đang cầm nếu primary không nhận được. [Nhận thành công](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs#L1114) đánh dấu thùng đã dùng cho cả đội.
- Đó chưa phải kho dự trữ chung. [Nhặt primary khác](../Assets/FPS/Features/Weapons/Runtime/WeaponManager.cs#L210) cấp cả băng lẫn dự trữ đầy. [Hộp rời](../Assets/FPS/Features/Interaction/Runtime/PickupItem.cs#L128) vẫn có nhánh [khớp đúng loại đang sở hữu](../Assets/FPS/Features/Weapons/Runtime/WeaponFireHandler.cs#L638). Chưa có bằng chứng người chơi chạm nhánh hộp rời trong trận này.
- [Chọn vật phẩm](../Assets/FPS/Features/Interaction/Runtime/InteractionManager.cs#L129) trong 4 m, hỗ trợ lệch tâm tối đa 18 cm và khoảng 5°, ưu tiên thứ trỏ trúng trực tiếp. [Kiểm tra lại trên server](../Assets/FPS/Features/Missions/Runtime/CampaignSupply.cs#L59) từ cao độ 1,55 m, khác camera 1,60 m. Một số lần từ chối tầm nhìn, khoảng cách hoặc đã bị lấy không trả lý do. Chưa biết chính xác thùng nào khó nhặt.

**Theo yêu cầu** nên bỏ ngưỡng 1/3 và giới hạn tích trữ đạn primary, giữ một số dự trữ riêng cho từng người qua đổi primary và checkpoint. Tách băng hiện tại và đạn phụ. Việc tái sử dụng cùng một thùng vô hạn là quyết định riêng. Cần tránh tự sinh thêm dự trữ mỗi lần đổi primary. Thử hai người cùng lấy, còn thiếu một viên, đổi primary, nhặt cạnh bàn và sau vật che.

## 4. Shift, đổi lựu đạn và hiệu ứng

- [Shift](../Assets/FPS/Features/Survival/Runtime/SurvivalInventory.cs) không chặn sử dụng thuốc, cầm, đổi hoặc ném. [Tốc độ](../Assets/FPS/Features/Characters/Player/Runtime/PlayerMovement.cs) không còn bị nhân 0,55 vì đang chữa. Chữa đồng đội vẫn cần cách nhau tối đa 3 m và nhìn thấy nhau. Chịu sát thương vẫn có thể ngắt. Không cho thực hiện hai thao tác tay xung đột.
- G bật / tắt cầm, phím 3 đổi loại. Bỏ qua loại hết đạn. Trước đây bấm ném khi chờ máy chủ xác nhận đổi loại bị bỏ qua. Nay hai lệnh dùng cùng kênh tin cậy theo thứ tự.
- Video 03:28 cho thấy các cụm lửa rời. [Hiệu ứng](../Assets/FPS/Features/Survival/Runtime/SurvivalEffects.cs#L151) dùng lại asset, tối đa 38 điểm thay vì 21, vòng ngoài từ 3,2 lên 4,35 m. [Lửa](../Assets/FPS/Features/Survival/Runtime/SurvivalFireZone.cs#L9) tăng bán kính 4 → 5 m, vẫn 6 giây. Diện tích lý thuyết tăng 56,25%, ảnh hưởng cả người chơi. Frag chỉ tăng tỷ lệ hiệu ứng 1,24 → 1,55, bán kính tác dụng vẫn 4 m. Đây là mức cân chỉnh thử, cần xem lại mật độ và hiệu năng trong trận thật.

## 5. Nhân vật, camera và hồi máu 3P · P2

**Ảnh túi y tế lơ lửng có nguyên nhân cụ thể.** [SurvivalPresentation](../Assets/FPS/Features/Survival/Runtime/SurvivalPresentation.cs#L273) chạy clip tự chữa cho chủ nhân, phía đồng đội chỉ bật vật phẩm. Túi 3P gắn ở gốc người chơi với tọa độ cục bộ (0,28, 1,05, 0,30) trên [Sage](../Assets/FPS/Features/Characters/Content/Players/Sage/SagePlayer.prefab#L41861), [Clove](../Assets/FPS/Features/Characters/Content/Players/Clove/ClovePlayer.prefab#L50142), [Gekko](../Assets/FPS/Features/Characters/Content/Players/Gekko/GekkoPlayer.prefab#L42156) và [Brimstone](../Assets/FPS/Features/Characters/Content/Players/Brimstone/BrimstonePlayer.prefab#L31954). Cần gắn theo tay và đồng bộ động tác thân trên với tiến độ dùng, kiểm tra lúc di chuyển, tự chữa, chữa đồng đội và hủy.

Bốn prefab có [capsule cao 2 m, bán kính 0,5 m](../Assets/FPS/Features/Characters/Content/Players/Sage/SagePlayer.prefab#L37825) và [camera 1P cao 1,60 m](../Assets/FPS/Features/Characters/Content/Players/Sage/SagePlayer.prefab#L24487). Đây chưa phải số đo chiều cao mesh. Khoảng 00:56 và 01:12, camera xem đồng đội xuyên vào thân. [SpectatorController](../Assets/FPS/Features/UI/Runtime/SpectatorController.cs#L67) cho phép tiến sát điểm nhìn đến 0,2 m khi vướng tường. Nên kiểm tra góc xem trước khi thu nhỏ model, so tầm mắt 1P với mắt 3P và giữ đồng bộ vị trí nhìn với máy chủ.

## 6. Chuyển tầng và đoạn kết · P2

**Bệnh viện → Lab.** H117–118 cách nhau 7,04 giây, Y từ −3,72 xuống −17,92 m. [Controller](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs#L720) chờ cửa đóng, khóa điều khiển, đợi 6 giây rồi [đặt từng người tại điểm đến](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs#L660). Video không chứa đoạn này. Cảm giác dịch chuyển đột ngột phù hợp với việc thay vị trí và hướng nhìn trong một bước. Nên giữ vị trí tương đối trong cabin, duy trì hướng nhìn và đồng bộ tín hiệu chuyển tầng đến lúc hai máy sẵn sàng mở cửa.

**Kết phim.** Khoảng 04:51–05:01 thấy mặt dưới nền rồi góc máy sát đất nhìn vào tòa nhà, HUD chiến đấu vẫn hiện. Sau đó hiện Mission complete, 2/2. [Thoại kết](../Assets/FPS/Features/World/Content/Campaign/Data/CampaignContentCatalog.asset#L1620) xác nhận BRT nhận đủ hồ sơ, khu vực vẫn phong tỏa, sắp điều tra và P046 chưa rõ tung tích. [Ảnh xem trước](../Assets/FPS/Features/World/Content/Campaign/EndingDock-preview.png) cho thấy cửa khu giao nhận. [Timeline](../Assets/FPS/Features/World/Content/Campaign/EndingDock.playable#L13) chỉ bật và di chuyển camera trong 10 giây, thiếu hình ảnh thể hiện kết quả rút đội.

**Giả thuyết có căn cứ.** [Camera trong scene](../Assets/FPS/Scenes/GameScene.unity#L533761) cao 1,70 m, [gốc cảnh](../Assets/FPS/Scenes/GameScene.unity#L402643) ở Y = 0. [Clip](../Assets/FPS/Features/World/Content/Campaign/EndingDockPan.anim#L47) có Y từ 1,70 đến 1,85 m nhưng [Timeline bỏ offset đầu](../Assets/FPS/Features/World/Content/Campaign/EndingDock.playable#L131) và [track có offset bằng 0](../Assets/FPS/Features/World/Content/Campaign/EndingDock.playable#L241). Điều này phù hợp với góc máy thấp và sai hướng. Cần đo transform sau Evaluate tại giây 0, 5, 10 trên cả hai máy. [Khóa cinematic](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs#L147) chỉ áp dụng cho intro, [màn tổng kết](../Assets/FPS/Features/UI/Runtime/CampaignStatusUI.cs#L159) đợi hết thoại và thời lượng phim. Nên giữ phụ đề, ẩn HUD chơi trong phim và dùng khung hình cửa giao nhận đã có làm mốc đối chiếu.

## 7. Zombie thường bỏ qua người gần

**Trước sửa** tách đội cộng 40 điểm, nạp đạn cộng 35, dưới 30 HP cộng 30, ít đạn cộng 15, mục tiêu hiện tại cộng 20, người gánh đội cộng 10. Cách xa thêm 1 m chỉ trừ 2 điểm. Vì vậy chỉ riêng điểm giữ mục tiêu đã có thể bù khoảng cách 10 m. Director còn có thể chỉ định người đuổi đầu tiên.

**Sau sửa** [EnemyAI.UpdateCommonTarget](../Assets/FPS/Features/Characters/Enemies/Runtime/EnemyAI.cs#L631) xét lại khoảng 0,15 giây một lần. Ưu tiên người đã ở tầm đánh và có đường tiếp cận. Khi đang đuổi, đối thủ mới phải nhìn thấy được. Thành tích chỉ tương đương 0,4 m, độ ổn định mục tiêu 0,25 m, giảm ưu tiên tới 0,6 m nếu nhiều con cùng đuổi. Đòn đã vung không đổi người giữa chừng. Không ép tỷ lệ 50/50. Tank và quái đặc biệt giữ hành vi riêng.

Ở Lab, C140 còn 35 HP khi H142 vẫn 100. Sau đó H158–159 gục rồi chết. C190–192 mất máu trong khi H196–198 giữ nguyên. Log không ghi mục tiêu của từng zombie nên chưa đo được tỷ lệ đuổi trong trận cũ.

## Kiểm thử bản sửa

- [38/38 Edit Mode](Coop-2026-12-16-Ready-EditMode.xml) đạt. Có kiểm tra vùng đường, nội dung hướng dẫn, tầm với, ba bảng không còn yêu cầu giữ và luật tập hợp.
- [5/5 Play Mode](Coop-2026-12-16-Ready-PlayMode.xml) đạt. Bài mạng tạo host và client nội bộ cùng tiến trình, điều khiển vị trí phía server, kiểm tra bấm rồi thả F, 1/2 → 2/2, gọi thang khi hai người đứng sẵn và Tank còn Pending, mốc truyền và kết thúc Lab khi cả hai ở ngoài, cửa gặp zombie hoặc người, cổng Factory và xác nhận chuyển vị trí. Bài Lab đặt lại mốc đồng hồ để kiểm tra ngưỡng, không chạy đủ 90 giây ngoài đời.
- Bài AI cho Director chỉ định người có 100 lượt hạ địch ở xa, xác nhận zombie đổi sang người gần, không chuyển sát thương giữa đòn khi mất kết nối và lấy lại mục tiêu sau khi người chơi quay lại. Lần chạy đầu còn đặt người khác gần hơn khi kiểm tra tái kết nối. Đã tách tình huống bằng cách đưa người đó ra xa ở riêng bước tái kết nối.
- Bài vật phẩm ép trạng thái sprint phía server, kiểm tra hồi máu đủ 4 giây, cầm, đổi, bỏ qua loại trống và ném. Bài vùng cháy kiểm tra mục tiêu ở 4,8 m, tường và vùng chồng lấn. Lần đầu scene thử thiếu SurvivalEffects, đã thêm thành phần vào scene thử và chạy lại. Chưa thử bấm phím trên hai máy qua Relay hoặc đánh giá cảm giác chuyển động và hiệu ứng khi chơi thật.
- [Bài host Factory và chụp HUD sau sửa](Coop-2026-12-16-Factory-Sau.xml) đạt khi chạy riêng. Tìm `FactoryProbe` để xem 4 lần xử lý. Thiết lập scene có cảnh báo hai AudioListener. HUD dùng trạng thái thử, không phải ảnh một phiên có hai máy.
- Unity 6000.5.6f1 chạy nền trong bản sao riêng, đã đối chiếu 21 tệp nguồn, scene, cấu hình và bài thử trùng từng byte với dự án chính. Không thấy lỗi biên dịch hoặc ngoại lệ runtime trong các bài cuối. Sau khi xử lý hộp thoại scene đổi ngoài Editor, dự án chính đã qua kiểm tra Bee và Console bằng Tools/check_unity_compile.py.
- Chưa đóng gói bản phát hành. Đạn chung, giới hạn nhặt, tỷ lệ nhân vật, camera, động tác chữa 3P, cách thể hiện chuyển tầng và phim cuối vẫn là các mục rà soát. Chưa sửa các mục này trong đợt trên.

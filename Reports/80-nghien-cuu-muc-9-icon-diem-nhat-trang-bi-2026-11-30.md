# Nghiên cứu mục 9 · Icon điểm nhặt trang bị

Ngày nghiên cứu 2026-11-30

Phạm vi là codebase hiện tại trong working tree. Chưa sửa runtime, scene, prefab hoặc UI cho mục 9.

## Hướng cập nhật sau khi xem mockup

Người chơi tự khám phá. Khi đến gần, vật phẩm còn trên bàn và nằm trong tầm nhìn nổi viền nhẹ ngay trên model. Món nằm dưới tâm ngắm nổi rõ hơn và đi cùng prompt F hiện có. Phạm vi đổi từ chỉ đường bằng HUD/map sang nhận diện vật phẩm tại chỗ. Các đề xuất V, marker khoảng cách và mũi tên ở phần dưới thuộc phương án cũ.

Hiện InteractionManager bắn tia từ tâm ngắm và mới gọi Highlight khi chọn được vật. SurvivalPickupPresentation có outline và mức glow cho trạng thái thường/được ngắm, trên đối tượng có cấu hình glow. Ưu tiên tái sử dụng hiệu ứng hiện có để bổ sung mức làm nổi nhẹ khi đi ngang qua. [CODE InteractionManager.cs:113](../Assets/FPS/Features/Interaction/Runtime/InteractionManager.cs:113) · [CODE InteractionManager.cs:151](../Assets/FPS/Features/Interaction/Runtime/InteractionManager.cs:151) · [CODE SurvivalPickupPresentation.cs:40](../Assets/FPS/Features/Survival/Runtime/SurvivalPickupPresentation.cs:40)

Ca kiểm trực quan là đi ngang bàn tiếp tế khi tâm ngắm lệch khỏi món đồ, sau đó đưa tâm ngắm lên món. Kiểm thêm đồ bị vật cản che và món đã được đồng đội lấy. [Mockup viền bám theo món đồ trên ảnh Game View](item9-nearby-highlight-comparison.jpg)

## Kết luận ngắn

Bản đầu nên đánh dấu CampaignSupply còn khả dụng trong chapter hiện tại. Nhóm này đã có đủ dữ liệu để hiển thị đúng và đồng bộ giữa host/client.

PickupItem rời nên để ở vòng sau. Nó có cơ chế nhặt server-authoritative và tự despawn sau khi nhận thành công, nhưng hiện chưa có registry HUD để biết toàn bộ vật rời nào đang tồn tại và còn có thể nhận.

## Những gì CampaignSupply đã có

- Mỗi hộp có supplyId, chapter, loại phần thưởng, điều kiện party và cờ chọn phần thưởng. [CODE CampaignSupply.cs:8-24](../Assets/FPS/Features/Missions/Runtime/CampaignSupply.cs:8)
- IsAvailable đọc bit reveal do CampaignMissionController quản lý. CanInteract còn kiểm tra đúng chapter và hộp chưa bị đội claim. [CODE CampaignSupply.cs:26-31](../Assets/FPS/Features/Missions/Runtime/CampaignSupply.cs:26)
- Server duy trì revealedSupplyMask theo chapter, sắp xếp supply theo supplyId để thứ tự bit giống nhau trên các peer. [CODE CampaignMissionController.Supply.cs:20-45](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.Supply.cs:20)
- Server chỉ đổi trạng thái reveal khi điều kiện nhìn thấy cho phép. Việc lấy đồ thêm supplyId vào claimedSupplies, một NetworkList FixedString64Bytes. [CODE CampaignMissionController.Supply.cs:54-83](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.Supply.cs:54)
- Request nhặt đi qua RPC tới server. Server kiểm tra hộp, chapter, trạng thái claim, người gửi, khoảng cách, inventory và phần thưởng trước khi thêm claim. [CODE CampaignMissionController.cs:770-792](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs:770)
- Một hộp chọn ammo hoặc medkit dùng chung một lượt claim. CampaignSupplyOption gọi lại cùng supplyId. [CODE CampaignSupply.cs:45-52](../Assets/FPS/Features/Missions/Runtime/CampaignSupply.cs:45)
- Hiện tại vật thể tự ẩn renderer và collider khi IsAvailable false hoặc đã claim. Prompt và glow/outline chỉ hỗ trợ khi người chơi đã đến gần. [CODE CampaignSupply.cs:67-75](../Assets/FPS/Features/Missions/Runtime/CampaignSupply.cs:67)

## Những gì hệ thống waypoint đã có

- Phím V gọi ShowObjectiveWaypoints, hiện thời hạn hiển thị waypoint là 8 giây. [CODE CampaignHUD.cs:471-472](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.cs:471)
- Waypoint hiện theo objective đang track, Tank hoặc vùng chuẩn bị/boarding. CampaignSupply chưa nằm trong nhánh target này. [CODE CampaignHUD.Navigation.cs:262-283](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.Navigation.cs:262)
- Hệ waypoint đã có chấm giữa màn hình, mũi tên ở mép khi đích ngoài khung, nhãn khoảng cách, safe area và tránh vùng HUD. Có thể tái sử dụng các hàm này cho supply marker. [CODE CampaignHUD.Navigation.cs:361-422](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.Navigation.cs:361)
- Sprite waypoint đang có GoalMarkerCentre và GoalMarker. UI hiện có sprite Medkit, FragGrenade và Antidote. Chưa thấy một bộ icon supply/ammo hoàn chỉnh để biểu diễn chính xác mọi loại hộp.

## Những gì PickupItem rời đã có

- PickupItem có loại đồ, số lượng, prompt và điều kiện nhận. [CODE PickupItem.cs:8-45](../Assets/FPS/Features/Interaction/Runtime/PickupItem.cs:8)
- Server khóa vật trước khi thay đổi inventory, phát feedback, ghi telemetry rồi despawn NetworkObject sau khi nhận thành công. [CODE PickupItem.cs:73-106](../Assets/FPS/Features/Interaction/Runtime/PickupItem.cs:73)
- HUD hiện không có danh sách hoặc tín hiệu chung cho các PickupItem đang tồn tại. Vì vậy không nên tự quét toàn scene trong mỗi frame để dựng marker. Cần một registry event-driven nếu muốn đưa nhóm này vào mục 9.

## Rủi ro thiết kế cần tránh

- Marker không được hiện cho supply chưa reveal, khác chapter, đã claim hoặc đã tự ẩn. Client chỉ được hiển thị từ state đã replicate.
- Marker của hộp choose-reward không nên ghi sẵn medkit hoặc ammo vì lựa chọn phụ thuộc người nhặt. Nhãn an toàn là SUPPLY hoặc CACHE.
- HasCapacity phụ thuộc inventory của người đang nhìn. Nếu marker đại diện cho đồ còn tồn tại trong đội, túi đầy của một người không nên làm marker biến mất cho cả đội.
- Claim là trạng thái chung. Ca quan trọng nhất là host và client cùng thấy marker, một người nhặt, rồi marker biến mất trên cả hai máy sau khi claimedSupplies cập nhật.
- Director reserve có thể được reveal theo tình trạng đội và server có thể mở từng station. Marker phải xuất hiện khi bit reveal bật, không dựa vào khoảng cách cục bộ của từng client.
- Có nhiều CampaignSupply trong scene, còn nhóm vật rời có vòng đời khác. Hiển thị thường trực tất cả supply sẽ tạo nhiều marker và làm loãng mục tiêu hiện tại.

## Phạm vi bản đầu được đề xuất

1. Chỉ CampaignSupply của chapter hiện tại.
2. Chỉ supply đang IsAvailable và chưa IsSupplyClaimed.
3. Hiện theo yêu cầu bằng phím V, dùng chung thời gian 8 giây với objective waypoint hiện có.
4. Dùng một icon SUPPLY chung, có nhãn ngắn và khoảng cách khi marker ở trong hoặc gần khung hình.
5. Khi đích ngoài khung hình, dùng arrow ở mép theo hệ waypoint hiện tại.
6. Marker chỉ là thông tin định hướng. Prompt F và điều kiện túi đầy vẫn do hệ tương tác quyết định.
7. Không đánh dấu PickupItem rời trong bản đầu.

## Ca nghiệm thu cần có

### Solo

- Vào Factory Exploring với supply chapter hiện tại đã reveal.
- Bấm V, thấy marker đúng vị trí, nhãn và khoảng cách.
- Quay camera để marker chuyển sang arrow mép khi supply ra ngoài khung.
- Supply chưa reveal hoặc khác chapter không xuất hiện.
- Nhặt supply, marker biến mất sau claim.

### Host và client

- Hai người cùng thấy một supply marker từ state giống nhau.
- Một người đứng cạnh và nhận supply thành công.
- Marker biến mất trên cả host và client sau khi claimedSupplies replicate.
- Request từ xa hoặc inventory đầy không claim supply và không làm marker biến mất.
- Với choose-reward, cả hai marker vật lý cùng đại diện cho một supplyId, chỉ một lượt claim được dùng.

### Resolution

- Kiểm tra Game view 1920x1080 và 3840x2160 theo quy định UI của project.
- Kiểm tra marker không đè tracker, vitals, loadout, prompt hoặc subtitle. Hệ waypoint hiện tại đã có obstacle rectangles để tái sử dụng.

## Các quyết định cần chốt trước mockup

1. Bản đầu chỉ đánh dấu CampaignSupply, hay đưa cả PickupItem rời vào ngay.
2. Marker xuất hiện thường trực trong chapter, hay chỉ sau khi bấm V. Khuyến nghị dùng V để tránh biến HUD thành radar đồ.
3. Dùng icon supply chung, hay icon theo loại phần thưởng. Khuyến nghị icon chung vì ammo phụ thuộc súng đang cầm và choose-reward có hai lựa chọn.
4. Khi mọi supply đang hiện đều ở ngoài tầm nhìn, có hiện toàn bộ arrow ở mép hay giới hạn một marker gần nhất. Khuyến nghị cho phép nhiều marker nhưng giới hạn theo số lượng để không che HUD.
5. Khi người chơi đầy túi nhưng đồng đội còn chỗ, marker có giữ nguyên không. Khuyến nghị giữ marker vì claim là tài nguyên chung còn capacity là điều kiện của người nhặt.

## Kết luận

Mục 9 chưa được hoàn thành trong code hiện tại. Phần trạng thái supply và đồng bộ claim đã đủ để làm nền tảng đáng tin cậy. Phần còn thiếu là lớp HUD marker gắn với CampaignSupply, input flow cho việc quét, icon/nhãn và acceptance host-client. PickupItem rời cần một registry riêng nếu sau này mở rộng.

## Mẫu HUD trên ảnh Game View

- [Factory 1080p sau khi bấm V](item9-factory-supply-mockup-1920x1080.png). Vòng cam đánh dấu điểm trong khung camera. Vòng cam kèm mũi tên ở mép trái chỉ một điểm ngoài khung. Hai khoảng cách và vị trí dấu là dữ liệu minh họa. [PLAYTEST screenshot gốc](UIUX/HudReview-2026-11-26/explore-1920x1080.png)
- [Lab trước và sau khi lấy tiếp tế](item9-lab-supply-before-after.jpg). Cặp ảnh ghi lại thao tác lấy medkit thật. Dấu Supply ở khung bên trái được ghép để minh họa quy tắc biến mất sau khi server xác nhận. Việc HUD của cả đội cùng cập nhật vẫn là tiêu chí nghiệm thu. [PLAYTEST screenshot trước](TuongTacMoi-2026-11-25/1080p/D1_supply_before_1080p.jpg) · [PLAYTEST screenshot sau](TuongTacMoi-2026-11-25/1080p/D2_supply_after_1080p.jpg)

Áp dụng game-ui-ux để chừa khoảng trống cho HUD có sẵn và dùng tài nguyên waypoint của project. Dùng Unity Skills để kiểm tra Editor ở Edit Mode và scene đang mở sạch trước khi đọc trạng thái. Mẫu dùng ảnh Game View đã có trong Reports. UI runtime của mục 9 chưa triển khai.


# Loading vào trận và lựu đạn trong Outbreak Protocol

Ngày 28/11/2026. Tài liệu phục vụ vòng thiết kế, dựa trên working tree tại HEAD cdf24b81, bản ghi playtest ngày 22/11 và nguồn game công khai. Các giá trị hiện tại được phân biệt với thông số đề xuất cho prototype. Chưa triển khai hoặc playtest hai thay đổi trong lượt khảo sát này.

## Mục 2 · Từ Deploy tới cảnh mở trận

Người chơi thấy hình như đứng lại khi mới vào trận. Bạn muốn một màn loading. Kết quả người chơi cần là biết yêu cầu vào trận đã được nhận, biết mình còn đợi gì và nhìn thấy phần mở đầu ngay khi game có thể trình chiếu.

**Đường đi hiện tại**

1. Host nhấn Deploy. UI gọi StartMatch rồi tự đặt starting và khóa nút. Server có thể trả về sớm vì đội vừa đổi Ready hoặc catalog lỗi. Lỗi cần kiểm là UI kẹt trong trạng thái “đang bắt đầu”. [CODE Assets/FPS/Features/UI/Runtime/WaitingRoomUI.cs:298] [CODE Assets/FPS/Features/Networking/Runtime/WaitingRoomManager.cs:293]
2. NGO bắt đầu tải GameScene theo Single và dỡ MainMenu. Trên client của lần kiểm ngày 26/11, Load GameScene ở 31,8 s, sceneLoaded ở 35,5 s và LoadEventCompleted ở 38,0 s. Chênh lệch 6,2 s thuộc một lần đo. Khoảng 2,5 s từ sceneLoaded đến hoàn tất cho thấy vì sao đóng loading theo callback scene cục bộ có thể để lộ màn trống. [Trace client](UIUX/HudReview-2026-11-26/client/probe-trace.log)
3. Server xử lý danh sách máy tải xong/timeout, spawn và kiểm player object cho từng máy rồi mới chuyển Playing. Timeout đi qua luồng báo lỗi và trả về menu. Client cần quan sát sự kiện tải cục bộ và sự sẵn sàng của chính máy mình. [CODE Assets/FPS/Features/Networking/Runtime/NetworkGameManager.cs:863] [CODE Assets/FPS/Features/Networking/Runtime/NetworkGameManager.cs:932]

4. Ở Factory, Playing có thể đến trước lúc đủ player object và xác nhận input của từng owner. Server lập roster, di chuyển người chơi đến vị trí vào trận, chờ hết CampaignTransferPending rồi mới đặt InsertionReady. Camera trực thăng kiểm InsertionReady, chapter, phase và trạng thái gameplay trong LateUpdate. Mốc nghiệm thu là khung hình trực thăng đầu tiên trên từng máy. Overlay phải tiếp tục cho phép các xác nhận tự động của owner chạy trong nền. [CODE Assets/FPS/Features/Missions/Runtime/CampaignMissionController.Insertion.cs:55] [CODE Assets/FPS/Features/Missions/Runtime/HelicopterInsertionRappel.cs:81]

**Luồng đề xuất để duyệt**

| Tình huống | Người chơi nhìn thấy | Điều kiện kỹ thuật cần bảo đảm |
|---|---|---|
| Host bấm Deploy hợp lệ | Màn loading có mặt trước khi game bắt đầu đợt tải nặng | Kiểm tra điều kiện trước hoặc hoàn tác UI ngay nếu bị từ chối. Cho UI cơ hội trình bày ít nhất một khung hình. Khóa bấm Deploy hai lần trong cùng thao tác. |
| Client nhận chuyển cảnh | Cùng nền và cùng quy ước với host | Một overlay cục bộ sống qua việc dỡ MainMenu; chỉ một bản trên mỗi máy. Spinner thể hiện game còn cập nhật khung hình. Khi main thread bị chặn, nền và chữ đã vẽ vẫn giải thích được tình trạng. |
| Máy này tải xong, cả đội chưa sẵn sàng | “Waiting for squad…” nếu chọn hiển thị pha này | Chuyển chữ theo sự kiện thực. Kiểm trường hợp callback tải cục bộ đến trước spawn hoặc trước đồng bộ state. |
| Cảnh vào trận sẵn sàng để xem | Chuyển trực tiếp sang cảnh mở màn | Có player cục bộ hợp lệ và phần trình chiếu đã sẵn sàng. Đừng đợi tới lúc input được mở nếu camera Insertion đã kể chuyện. Kiểm trường hợp ready xảy ra trước khi overlay đăng ký callback bằng cách đọc cả trạng thái lúc gắn. |
| Ready bị rút, mất kết nối hoặc timeout | Host lấy lại điều khiển khi còn ở lobby; khi phiên thất bại, menu hiển thị lý do theo flow hiện tại | Hủy callback/overlay của phiên cũ, thử Deploy lại. Không tự thêm cơ chế ép cả đội chơi tiếp khi một máy timeout. |

[SCENE] AssetDatabase tìm được nền ExperimentFacilityMenu và các prefab FragBlast, FireLoop. Có thể dùng ảnh nền hiện có cho mockup loading, che các nút cũ, lấy font và độ tương phản từ theme. Một ảnh tĩnh, chữ tiếng Anh và chỉ báo hoạt động nhỏ đủ cho bản đầu. Nếu phát hiện khựng dài trong bản build, dùng log thời gian giữa các frame để biết có cần chia nhỏ phần khởi tạo. Màn loading chỉ giải quyết việc truyền đạt trạng thái. [Nền hiện có](../Assets/FPS/Features/UI/Content/Sprites/Background/ExperimentFacilityMenu.png)

## Mục 4 · Người chơi có thể đoán và đọc kết quả cú ném

Lời gốc có ba ý: đôi khi ném hụt zombie, khó ngắm, và particle giống lửa trong khi người chơi chờ một vụ nổ. Bản ghi không xác định người chơi đã dùng loại nào. Bạn muốn Frag đọc ra cú nổ, còn Fire có cú bùng lúc chạm, ngọn lớn và vùng cháy thực sự rộng hơn. Đây là ba phép thử độc lập.

**Chuỗi hiện tại và điểm dễ hiểu nhầm**

- Hướng camera lấy lúc bấm. Với cấu hình animation hợp lệ, server giữ hướng đó đến khung thả. Vị trí thả lại lấy theo người chơi lúc thả và được hiệu chỉnh nếu có vật cản sát tay. Quay camera khi vung tay, bước sát khung cửa hoặc zombie đi ngang trong khoảng này có thể làm kết quả khác điều người chơi mong đợi. Cần ghi dữ liệu để phân loại từng cú. [CODE Assets/FPS/Features/Weapons/Runtime/WeaponInputHandler.cs:23] [CODE Assets/FPS/Features/Survival/Runtime/SurvivalInventory.cs:123] [CODE Assets/FPS/Features/Survival/Runtime/SurvivalInventory.cs:147]
- Projectile trên server thêm góc nâng vào hướng nhắm. Va vật lý đầu tiên hoặc hết thời gian sẽ kích hoạt hiệu ứng. Frag xét overlap 4 m và đường thông đến tâm từng collider, lấy điểm gần nhất trong số collider nhìn thấy để tính sát thương giảm từ 100 tới 25 ở mép. Ca cần thử là zombie chỉ lộ một phần sau vật che, hoặc projectile đi qua một vùng hitbox dạng trigger. Cảm giác hụt chưa xác định được là do input, va chạm, kiểm vật che hay hiệu ứng. [CODE Assets/FPS/Features/Survival/Runtime/SurvivalProjectile.cs:23] [CODE Assets/FPS/Features/Survival/Runtime/SurvivalDamage.cs:32] [CODE Assets/FPS/Features/Survival/Runtime/SurvivalRules.cs]
- Frag có hiệu ứng nổ riêng. Fire phát tiếng impact, còn vòng lửa bắt đầu khi zone spawn. Zone hiện dùng bán kính 3 m, 6 giây, mỗi 0,5 giây gây 12 lên địch, 4 lên người. Quả mới trong 6 m và có đường thông giữa hai tâm sẽ gia hạn zone cũ tại chỗ. Ví dụ rơi cách tâm cũ 5 m trên nền trống, tiếng ở điểm mới nhưng điểm đó cách mép damage cũ 2 m. Đây là ca tái hiện suy ra từ code. [CODE Assets/FPS/Features/Survival/Runtime/SurvivalEffects.cs:83] [CODE Assets/FPS/Features/Survival/Runtime/SurvivalFireZone.cs:19] [CODE Assets/FPS/Features/Survival/Runtime/SurvivalDamage.cs:44]

**Prototype đề xuất**

| Phần | Điều người chơi nên đọc được | Phạm vi thử |
|---|---|---|
| Ném và ngắm | Hiểu mình chuẩn bị ném loại nào, điểm chạm đầu tiên có bị cửa/tường chắn không | Chọn giữ thao tác hiện tại, thêm giữ-phím-ngắm tùy ý, hay trang bị lựu đạn riêng. Nếu chọn bấm nhanh/giữ G thì bấm nhanh thông thường được nhận khi nhả, phải đo độ trễ so với ném ngay khi nhấn hiện tại. Preview dùng chung quy tắc tính hướng, vị trí thả và va chạm với gameplay. Điểm dự kiến chỉ đúng đối với hình học/mục tiêu tại thời điểm dự đoán. |
| Frag | Thấy tâm nổ và thời điểm nổ ngay cả trong một cụm zombie | Giữ damage làm mốc. Dùng chớp tại chỗ, bụi/khói ngắn, âm có điểm bắt đầu rõ và phản ứng zombie khi server xác nhận trúng. Thử ngay trên nền tối và dưới đèn sáng, nghe trong tiếng súng. Hitmarker cho người ném là lựa chọn về thông tin, gồm cả khả năng vô tình tiết lộ địch khuất. |
| Fire | Nhìn ra lúc bén lửa, rìa vùng còn nguy hiểm và khi lửa tắt | Một cú bùng đúng điểm va; sau đó ngọn phân bố ngang để vẫn thấy silhouette zombie. Thử 4 m thay cho 3 m ở cùng thời gian/damage: diện tích lý thuyết trên nền phẳng tăng khoảng 78%. Đánh giá thêm hành lang hẹp và thiệt hại cho đồng đội. Kiểm lần ném tiếp theo luôn có tác dụng tại điểm mới; có thể cho hai vùng cùng tồn tại và tận dụng chống cộng damage trên cùng tick. |
| Vị trí khó | Người chơi hiểu lửa thực sự nằm ở mặt nào | Khi xác định cách xử lý tường, mặt dốc, bậc thang và trúng thẳng zombie, phải thử cả hình lẫn sát thương. Với sàn trên/sàn dưới cần kiểm che chắn theo chiều đứng. Tránh đặt vòng tròn xuyên tường chỉ vì hình chiếu từ trên xuống đúng khoảng cách. |

## Game tham khảo và giới hạn áp dụng

- **Alien Swarm: Reactive Drop** dùng thành phần ảnh nhiệm vụ, trạng thái tải, chỉ báo hoạt động và progress trong mã màn loading. Đây là tham khảo sát thể loại co-op. Đối với Outbreak Protocol, ảnh nền hiện có và một dòng trạng thái đã đáp ứng mục tiêu ban đầu. [Mã nguồn màn loading của Reactive Drop](https://github.com/ReactiveDrop/reactivedrop_public_src/blob/reactivedrop_beta/src/game/client/swarm/gameui/swarm/vloadingprogress.cpp)
- **Quake III Arena** có ảnh level, chuỗi “Loading...” và trạng thái “Awaiting snapshot...”. Điểm áp dụng là tách việc tải ở máy mình khỏi chờ dữ liệu trận. Câu chữ phù hợp cho người chơi hiện nay là “Waiting for squad…” khi đúng là đang chờ đội. [Mã nguồn do id Software công bố](https://github.com/id-Software/Quake-III-Arena/blob/master/code/cgame/cg_info.c)
- **Counter-Strike 2** trong patch 23/05/2024 chỉnh hiệu ứng nổ và ngọn của Incendiary, giảm diện tích lan và thời gian. Valve cũng cho chiều cao cột lửa giảm dần với cả Molotov và Incendiary. Có thể dùng nhịp hình ảnh “bùng → cháy duy trì → hạ” dù dự án của bạn muốn tăng diện tích. [Valve, bản cập nhật 23/05/2024](https://store.steampowered.com/news/app/730/view/4177730135016140040)
- **Half-Life 2** có các nhánh throw/lob/roll và animation gắn với thao tác nhả nút trong mã Valve công bố. Đây là ví dụ đánh đổi giữa chủ động chọn cách ném và số thao tác cần học. Với yêu cầu hiện tại, nên thử độ dễ ngắm của một cách ném trước khi nhân số chế độ. [Valve Source SDK, weapon_frag.cpp](https://github.com/ValveSoftware/source-sdk-2013/blob/master/src/game/server/hl2/weapon_frag.cpp)

## Nghiệm thu sau khi chốt thiết kế

| Ca | Bằng chứng phải thu |
|---|---|
| Loading solo, host và client có tốc độ tải khác nhau | Ghi mốc Deploy được nhận, overlay vẽ frame đầu, local LoadComplete, squad ready, frame đầu Insertion. Không lộ lobby đã chết, HUD chưa sẵn sàng hoặc bỏ lỡ phần mở trận. |
| Từ chối hoặc lỗi khi tải | Thử đồng đội bỏ Ready sát lúc Deploy và client rời trong lúc tải. Host/client nhận đúng kết quả, chuột/phím hoạt động ở màn đích, vào phiên kế tiếp không còn overlay cũ. |
| Frag trong không gian trống, cửa hẹp, mục tiêu di chuyển và một phần bị che | Đối chiếu nút bấm, hướng nhắm, thời điểm trừ kho, tọa độ va đầu, HP server và FX ở cả hai máy. Ghi phân loại cho từng cú hụt. |
| Fire một quả, hai quả cách nhau 5 m và chồng tâm | Ghi đúng chỗ bùng trên hai máy, mép damage và mép hình, thời điểm hết vùng, số lần damage trên từng tick. Thử người chơi, zombie, phía sau tường và sàn khác tầng. |
| Khả năng đọc | Ảnh Game view trước/sau 1080p và 4K đối với UI. Clip có âm thanh cho cú ném, Frag và Fire; ảnh tĩnh chỉ chứng minh bố cục. Cho người chơi chưa biết thay đổi chỉ vị trí impact và chọn đường an toàn ở mép lửa. |

Khi có câu trả lời vòng đầu, mô tả tiếp các nhánh phụ thuộc (input ngắm/hủy, xử lý Fire chạm bề mặt, lỗi loading và mẫu hình). Sau khi thống nhất flow, duyệt mockup loading rồi mới triển khai UI theo quy định project.

Skill đã đọc và áp dụng gồm grilling (hỏi theo các quyết định phụ thuộc), game-ui-ux (UI theo sự kiện và trạng thái input), unity-mcp-ui-layout (flow và mockup trước khi thay UI), unity-skills (kiểm trạng thái và tìm asset qua Editor), fps-shooter (tách input, projectile và kết quả server), game-feel (tín hiệu gắn với sự kiện va chạm), audio-design (nghe trong bối cảnh chiến đấu khi nghiệm thu).

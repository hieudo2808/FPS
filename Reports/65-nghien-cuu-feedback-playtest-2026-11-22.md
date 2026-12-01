# Người chơi gặp khó ở đâu trong buổi chơi Outbreak Protocol ngày 22/11?

**Đối chiếu ngày 27/11/2026 trên working tree tại E:\Unity\Project\FPS.** HEAD là `37f54d2045dc`. Lobby, hotbar và HUD nhiệm vụ có sửa đổi tại chỗ. Trình đọc giấy `CampaignHUD.Reader.cs` và phần vẽ prompt `InteractionPromptView.cs` là file chưa được Git theo dõi. Các dòng mã dẫn dưới đây lấy trực tiếp từ file trên đĩa. Index C# khai báo thế hệ 12/11 và vẫn liệt kê một partial HUD đã bị xóa, nên chỉ dùng để tìm vị trí ban đầu. Bản ghi của một người chơi thiếu video, mã build thực chạy, vai trò host/client và độ phân giải. [Feedback gốc](../Documents/Feedback/57-feedback-playtest-2026-11-22.md)

## Chi tiết 10 mục feedback

Ý kiến người chơi được trích nguyên văn từ bản ghi ngày 22/11. Ý kiến của bạn lấy từ buổi trao đổi ngày 27/11.

### 1. Giao diện (UI), Font chữ và Nút bấm

**Người chơi viết**

> - UI hiện tại đang khá sơ sài và có cảm giác cứng.
> - Chữ viết / font chữ vẫn còn nhiều lỗi hiển thị.
> - Một số nút bấm (button) không bấm được.

**Ý của bạn.** Bạn đang sửa mục này.

**Đối chiếu với project hiện tại**

[SCENE] Trên `MainMenu/Canvas/LobbyUI`, Unity trả về đủ 8 tham chiếu nút, gồm Play, Settings, Quit, Host, Join, hai nút đóng và Save Name. Lobby đăng ký callback. Đây là bằng chứng về kết nối, chưa phải phép thử click, focus hay raycast. Host chỉ thấy Deploy khả dụng khi cả đội Ready. Theme đã gán LiberationSans SDF cho chữ thân và Teko cho số. Chưa có ký tự hoặc ảnh của lỗi font. Khi tái hiện, ghi nguyên văn chữ, tên màn, cách nhập và trạng thái nút để phân biệt thiếu glyph, cắt chữ, thiếu tương phản và khóa có chủ ý. [CODE Assets/FPS/Features/UI/Runtime/LobbyUI.cs:88] [CODE Assets/FPS/Features/UI/Runtime/WaitingRoomUI.cs:338]

Ở lượt Factory có host và client ngày 26/11, bộ kiểm bố cục ghi hai nhãn `Verify shipping release` và `Scroll for more` giao nhau 40 × 5 px ở 1080p, 80 × 9 px ở 4K. HP và số đạn cũng có vùng glyph vượt khung đo. Giao hai nhãn là ứng viên cụ thể cho lỗi bố cục. Vùng glyph vượt khung tự nó chưa chứng minh chữ bị cắt trên màn hình. Với nút, cần thử cả chuột lẫn bàn phím trên đúng màn có lỗi. [Nhật ký đo 26/11](UIUX/HudReview-2026-11-26/findings.txt)

### 2. Màn hình Loading khi vào trận

**Người chơi viết**

> - Cần bổ sung **màn hình loading** lúc bắt đầu trận vào game để tránh cảm giác bị đơ màn hình trong quá trình tải scene/tài nguyên.

**Ý của bạn.** Bạn muốn bổ sung màn hình loading lúc vào trận.

**Đối chiếu với project hiện tại**

**Có đường dẫn tới trạng thái chờ sai.** Handler của host gọi `StartMatch()` rồi luôn đặt `starting = true` và khóa Deploy. Nếu server thấy có người vừa bỏ Ready hoặc catalog nhân vật không hợp lệ, hàm trả về trước khi gọi tải. UI không nhận kết quả từ hàm này. Khi tải hợp lệ, NGO chuyển sang GameScene và theo dõi hoàn tất/timeout. Dòng `Starting the match...` do handler cục bộ bật, trong luồng đã lần chưa thấy màn chờ tương ứng trên client. [INFERENCE] Một lần bấm có thể khiến host thấy đang tải dù server chưa bắt đầu. Tái hiện nhánh từ chối và nhánh tải thành công riêng. [CODE Assets/FPS/Features/UI/Runtime/WaitingRoomUI.cs:298] [CODE Assets/FPS/Features/Networking/Runtime/WaitingRoomManager.cs:293] [CODE Assets/FPS/Features/Networking/Runtime/NetworkGameManager.cs:488]

**Một số đo đã có cho mục 2.** Trace client của bài kiểm HUD ngày 26/11 ghi bắt đầu tải GameScene ở 31,8 s, sceneLoaded ở 35,5 s và LoadEventCompleted ở 38,0 s. Khoảng cách giữa hai sự kiện mạng là **6,2 s** trong lần chạy này. Bộ đếm frame tăng từ 11837 lên 13389, với hai mốc cách nhau 0,7 s cùng ghi frame 12551. Dữ liệu này có ích để đặt điểm đo cho lần tái hiện. Đây là lần tải qua bài kiểm, chưa phải số đo độ trễ Deploy, thời gian bị treo toàn bộ hay thời điểm client điều khiển được trong buổi chơi ngày 22/11. [Trace client, dòng 7–12](UIUX/HudReview-2026-11-26/client/probe-trace.log)

### 3. Cảm giác di chuyển của Player (Head Bob / Camera Feel)

**Người chơi viết**

> - Player di chuyển hiện đang bị cứng.
> - Cần bổ sung độ rung nhẹ tự nhiên cho camera/tay cầm vũ khí theo nhịp chuyển động khi **đi bộ** và **chạy**.

**Ý của bạn.** Bạn đồng ý nên có chuyển động nhẹ theo bước.

**Đối chiếu với project hiện tại**

Tốc độ ngang chuyển theo input đi/chạy và đã có tiếng bước chân. Nhánh camera tìm thấy tạo nhịp thở/nghiêng đầu khi nằm gục. Trong đường di chuyển của người còn sống chưa tìm thấy nhịp bob theo bước. Chuyển động tay do clip/Animator vẫn cần xem ở góc người chơi. Thử cùng sàn ở lúc xuất phát, đi đều, chạy và dừng, ghi riêng tay, tâm ngắm và camera trước khi quyết định chỉnh phần nào. [CODE Assets/FPS/Features/Characters/Player/Runtime/PlayerMovement.cs:1029] [CODE Assets/FPS/Features/Characters/Player/Runtime/PlayerAudio.cs:121] [CODE Assets/FPS/Features/Characters/Player/Runtime/PlayerLifePresenter.cs:554]

### 4. Cơ chế ném lựu đạn & Hiệu ứng nổ

**Người chơi viết**

> - Phần ném lựu đạn đang bị lỗi: có những lúc ném không trúng zombie và không hỗ trợ ngắm (aim) quỹ đạo ném.
> - Hiệu ứng particle khi kích nổ nên sử dụng kiểu **vụ nổ (explosion)** thay vì hiệu ứng lửa như hiện tại.

**Ý của bạn.** Bạn để mở phương án ngắm ném. Với lựu đạn Fire, bạn muốn ngọn lửa to, cháy có lực và vùng ảnh hưởng lớn. Người chơi chưa xác định loại lựu đạn họ đã ném.

**Đối chiếu với project hiện tại**

Bấm ném lấy hướng camera ngay lúc bấm. Nếu dùng animation, server giữ hướng đó tới khung thả. Đường input này chưa có bước giữ để ngắm hoặc vẽ trước quỹ đạo. Server kiểm điều kiện ném, thêm góc nâng lúc phóng, kích nổ khi va đầu tiên hoặc hết ngòi. Frag xét collider trong 4 m và đường nhìn đến tâm hitbox. Fire tạo vùng cháy. [SCENE] Đã đọc catalog và phụ thuộc prefab qua Unity. Frag gán **FragBlast** (ShockRing, Smoke, SoftEmbers), Fire gán **FireLoop** (có FlameFlipbook). Thử trên host/client với zombie đứng yên, nền trống rồi sát góc tường. Ghi lần bấm, số lượng đã trừ, điểm va đầu, HP server và ảnh hiệu ứng. Nhờ đó có thể xác định lỗi ở thao tác, sát thương hay cách người chơi đọc hình. [CODE Assets/FPS/Features/Weapons/Runtime/WeaponInputHandler.cs:23] [CODE Assets/FPS/Features/Survival/Runtime/SurvivalInventory.cs:125] [CODE Assets/FPS/Features/Survival/Runtime/SurvivalProjectile.cs:53] [CODE Assets/FPS/Features/Survival/Runtime/SurvivalDamage.cs:32]

**4 · Lửa cháy.** Fire hiện gây sát thương trong bán kính 3 m, tồn tại 6 giây, xét trúng mỗi 0,5 giây. Mỗi tick gây 12 lên địch và 4 lên người chơi có đường tác động hợp lệ. Một quả Fire ném trong vòng 6 m của vùng lửa cũ, thông đường nhìn giữa hai tâm, chỉ gia hạn vùng cũ. Vết cháy thứ hai vì thế có thể không mở rộng về phía điểm chạm. Khi chỉnh, cần nhìn được cú bùng tại điểm va, độ cao ngọn lửa và mép vùng nguy hiểm. Tăng riêng kích cỡ particle hoặc riêng bán kính sát thương đều có thể làm tín hiệu nhìn thấy lệch khỏi vùng tác động. [CODE Assets/FPS/Features/Survival/Runtime/SurvivalFireZone.cs:20] [CODE Assets/FPS/Features/Survival/Runtime/SurvivalFireZone.cs:57] [CODE Assets/FPS/Features/Survival/Runtime/SurvivalDamage.cs:44]

Prefab `FireLoop` có lớp `Flames` với bán kính bộ phát 2,5 và kích thước particle ban đầu từ 0,8 đến 1,2 đơn vị. Đây là tham số bộ phát, không phải phép đo chiều cao lửa trên màn hình. Khi va chạm, nhánh Fire phát âm thanh nổ rồi dùng hiệu ứng lửa lặp của vùng cháy. Frag có prefab bùng nổ riêng. Vì vậy phản hồi “không lực” có hai phần có thể kiểm độc lập: cú bùng ở khung hình đầu và độ phủ của lửa trong các giây sau. [CODE Assets/FPS/Features/Survival/Content/Effects/FireLoop.prefab:5158] [CODE Assets/FPS/Features/Survival/Content/Effects/FireLoop.prefab:5624] [CODE Assets/FPS/Features/Survival/Runtime/SurvivalEffects.cs:91]

### 5. Lỗi điều hướng / hành vi của Zombie

**Người chơi viết**

> - Một số zombie bị lạc phương hướng, không tấn công player.
> - Xuất hiện tình trạng zombie bị kẹt hoặc tự chạy ra xa khi player lại gần.

**Ý của bạn.** Bạn nhấn mạnh chi tiết zombie dường như né mình và đặt giả thuyết AttackSlot.

**Đối chiếu với project hiện tại**

Zombie thường có thể chọn đồng đội bị cô lập hoặc đang nạp đạn rồi đi tới vị trí bao quanh mục tiêu. Infector còn có nhánh chủ động rút sau đòn implant. Có một trường hợp đáng đo ở zombie thường: khi đích mới gần như trùng đích cũ, nhánh gửi lại đích bỏ qua mà không kiểm tra tình trạng đường đi ở điều kiện này. [INFERENCE] Nếu đường mất hiệu lực khi mục tiêu đứng yên, cần kiểm tra khả năng tự phục hồi. Ghi loại địch, ID mục tiêu server, đích, tốc độ, `pathStatus` và vị trí vật cản. Chưa tái hiện được điểm kẹt cụ thể của người chơi. [CODE Assets/FPS/Features/Characters/Enemies/Runtime/EnemyAI.cs:391] [CODE Assets/FPS/Features/Characters/Enemies/Runtime/EnemyAI.cs:418] [CODE Assets/FPS/Features/Characters/Enemies/Runtime/EnemyAI.cs:558] [CODE Assets/FPS/Features/Characters/Enemies/Runtime/SpecialInfected/SI_Infector.cs:235]

Khi quanh một người đã hết chỗ áp sát, các vai trò đánh sườn, gây áp lực và dự bị nhận vòng chờ mặc định 4,5 / 6 / 7,5 m. Một zombie ở sát người chơi có thể đi ra để vào chỗ chờ. Nếu không tìm được điểm trên NavMesh quanh vị trí chờ, hàm trả về tọa độ chưa chiếu. Năm prefab thường đã kiểm đều bật Auto Repath. [INFERENCE] Cần so một zombie với cả nhóm tại cùng cửa hẹp. Nếu đường đi hoàn chỉnh và đích là slot, đây là hành vi dàn đội. Nếu đích nằm ngoài vùng đi được, đường đi thiếu và zombie đứng kéo dài, mới có bằng chứng lỗi điều hướng ở đó. [CODE Assets/FPS/Features/AI/Runtime/AttackSlotManager.cs:355] [CODE Assets/FPS/Features/AI/Runtime/AttackSlotManager.cs:386]

**5 · Vì sao có vẻ nó né người chơi?** Khi zombie thường đang Chase và giữ nguyên mục tiêu, đích có thể là vị trí của người đó cộng độ lệch của slot. Khi người chơi tiến lên, chính điểm đích cũng dời. Các vị trí chờ cách người chơi 4,5 / 6 / 7,5 m. Nếu một con đã ở gần hơn vòng được giao, nó có thể có đoạn chạy ra ngoài dù vẫn nhắm chính người này. Scene đặt 10 vị trí quanh người với bán kính slot đánh 2 m. Số vị trí được phép đánh đồng thời còn phụ thuộc độ khó. Một điểm đáng kiểm khác là chỉ số slot khả dụng được xét từ đầu danh sách. Khi chỉ một phần 10 slot được mở, chúng nằm liền nhau trên vòng. Một zombie đơn lẻ tiếp cận từ phía đối diện cũng có thể chạy vòng sang phía của slot mở. [CODE Assets/FPS/Scenes/GameScene.unity:82622] [CODE Assets/FPS/Features/AI/Runtime/AttackSlotManager.cs:115] [CODE Assets/FPS/Features/AI/Runtime/AttackSlotManager.cs:160] [CODE Assets/FPS/Features/AI/Runtime/AttackSlotManager.cs:224] [CODE Assets/FPS/Features/AI/Runtime/AttackSlotManager.cs:424]

Trong phạm vi đánh 2,5 m so với **mục tiêu server đang giữ**, AI thường chuyển Attack và dừng Agent trước khi chạy logic slot của Chase. Nếu đứng sát nhau mà con đó tiếp tục chạy ra xa, cần kiểm đúng mục tiêu server, loại zombie và khoảng cách 3D. Ca phân biệt tốt nhất là cho một zombie thường và một người đứng trên nền phẳng, tiến tới nó từ hai phía đối diện rồi lặp lại khi đã đủ số kẻ tấn công. Ghi state, target ID, assignment, đích Agent, khoảng cách và HP trên host. Chưa có lượt tái hiện mới cho tình huống gốc. [CODE Assets/FPS/Features/Characters/Enemies/Runtime/EnemyAI.cs:315] [CODE Assets/FPS/Features/Characters/Enemies/Runtime/EnemyAI.cs:373] [CODE Assets/FPS/Features/AI/Runtime/AttackSlotManager.cs:355]

### 6. UI Trang bị và Chỉ dẫn nút bấm

**Người chơi viết**

> - UI hiển thị trang bị và các nút bấm điều khiển tương ứng chưa được làm rõ, hơi khó nhìn trong lúc chơi.

**Ý của bạn.** Bạn đang sửa mục này.

**Đối chiếu với project hiện tại**

HUD hiện nối hotbar với kho của người chơi cục bộ. Thanh hiện tên, số lượng, dấu chọn loại và phím theo binding. Đã xem lại ảnh client 1080p ngày 26/11: thấy `G Throw`, `3 Switch type`, `4 Use`, `5 Use`. Số HP nằm trên vạch sơn trắng và một phần tên súng cũng trùng nền sáng. Thử yêu cầu người mới chọn đúng Frag rồi dùng medkit khi bị áp sát, trên nền sáng và tối. Đo lần bấm nhầm và thời gian đến đúng thao tác. [CODE Assets/FPS/Features/UI/Runtime/HUDManager.cs:587] [CODE Assets/FPS/Features/Survival/Runtime/SurvivalHotbar.cs:181] [PLAYTEST screenshot] [Ảnh client 1080p ngày 26/11](UIUX/HudReview-2026-11-26/client/client-explore-1920x1080.png)

### 7. Phản hồi khi Player bị tấn công (Hit / Damage Feedback)

**Người chơi viết**

> - Thiếu animation, dấu hiệu UI (vignette/hit indicator/flash) và độ rung camera khi bị zombie tấn công.
> - Dẫn đến việc người chơi bị tụt máu mà không nhận biết được mình đang bị đánh.

**Ý của bạn.** Bạn muốn phản ứng trúng đòn bổ sung dành cho singleplayer. HUD nên chỉ hướng bị đánh trong cả singleplayer và multiplayer. Người chơi không nêu chế độ chơi trong bản ghi.

**Đối chiếu với project hiện tại**

Đòn cận chiến zombie thường mang vị trí nguồn, owner nhận sự kiện hướng và HUD giữ dấu khoảng 1 giây. Lớp báo nguy theo HP chỉ tăng dưới 45%. Tiếng đau có ngưỡng mặc định 3 HP, cooldown 0,8 giây và cần clip. Chưa xác nhận một phản ứng camera hoặc animation góc thứ nhất cho từng đòn nhẹ. Thử từ 100 HP, cú trước và cú sau lưng khi đang đọc mục tiêu. Ghi lúc HP server đổi, lúc dấu/âm xuất hiện trên máy nạn nhân, và người chơi có chỉ đúng hướng trước cú kế tiếp không. [CODE Assets/FPS/Features/Characters/Enemies/Runtime/EnemyAI.cs:1066] [CODE Assets/FPS/Features/Characters/Player/Runtime/PlayerHealth.cs:322] [CODE Assets/FPS/Features/UI/Runtime/HUDManager.cs:852] [CODE Assets/FPS/Features/UI/Runtime/HUDManager.cs:1236] [CODE Assets/FPS/Features/Characters/Player/Runtime/PlayerAudio.cs:156]

### 8. Spawn Enemy sau lưng & Cảnh báo hướng địch

**Người chơi viết**

> - Việc spawn enemy sau lưng ngay từ giai đoạn đầu trận đang hơi khó và gây bất ngờ thiếu công bằng.
> - Thiếu dấu hiệu nhận biết (âm thanh/UI chỉ hướng) để biết có enemy ở phía sau mà quay lại xử lý.
> - **Đề xuất mở rộng (Optional):** Làm một bản đồ nhỏ kiểu **GPS / radar** ở góc màn hình, đánh dấu màu đỏ cho quân địch để dễ nhận biết enemy có đang spawn và ở hướng nào.

**Ý của bạn.** Bạn tạm gác toàn bộ mục 8. Trong bản gốc, chỉ radar được đánh dấu tùy chọn.

**Đối chiếu với project hiện tại**

Campaign chặn sinh trong pha Insertion. Với điểm sinh campaign thông thường, server loại điểm quá gần hoặc có đường nhìn vật lý từ một người còn sống, rồi đòi đường NavMesh hoàn chỉnh tới ít nhất một người trong tầm. Điều kiện này vẫn cho phép địch đi vòng tới sau lưng khi đã sinh. Tiếng gầm chờ có nhịp ngẫu nhiên mặc định 4–9 giây trong 22 m. HUD có cảnh báo định hướng riêng cho Screamer và dấu sát thương sau đòn. Chưa thấy cảnh báo tiếp cận tương đương cho mọi zombie thường ở đường đã xét. Ghi pha, vị trí sinh, âm đầu tiên và thời điểm mất HP trước khi quyết định làm radar chấm đỏ. [CODE Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs:59] [CODE Assets/FPS/Features/AI/Runtime/DirectorSpawnService.cs:137] [CODE Assets/FPS/Features/Characters/Enemies/Runtime/EnemyVoice.cs:17] [CODE Assets/FPS/Features/UI/Runtime/HUDManager.cs:523]

Có thêm một yếu tố sau khi sinh. Nếu hệ thống tăng tốc địch tụt lại đang hoạt động, nó xét hướng của người chơi gần nhất và việc con địch nằm ngoài tầm nhìn cả đội. Mức trần mặc định là ×1,5. Đây là lý do cần ghi cả **vị trí lúc sinh** lẫn **hướng tới khi tiếp cận**, cùng khoảng từ tiếng báo đầu tiên đến đòn đầu. Chưa có số đo cho thấy cơ chế tăng tốc kích hoạt trong ván của người phản hồi. Radar liên tục sẽ cung cấp cả vị trí địch khuất tường mà âm báo chỉ hướng có thể giữ kín. Hai cách giải quyết tạo trải nghiệm khám phá khác nhau. [CODE Assets/FPS/Features/AI/Runtime/RubberBandingSystem.cs:16] [CODE Assets/FPS/Features/AI/Runtime/RubberBandingSystem.cs:198]

### 9. Icon hiển thị vị trí nhặt trang bị

**Người chơi viết**

> - Bổ sung icon hiển thị vị trí các điểm nhặt trang bị trên map/HUD để người chơi dễ định hướng và tìm đồ.

**Ý của bạn.** Bạn đồng ý nên có icon vị trí nhặt trang bị.

**Đối chiếu với project hiện tại**

Waypoint nhiệm vụ theo đích đang chọn, Tank hoặc khu tập kết. Vật phẩm thường đã có glow/outline trong thế giới và prompt khi ngắm gần. Hộp tiếp tế campaign chỉ khả dụng khi đã mở, đúng chương và chưa nhận. Trong các đường HUD/input đã kiểm chưa thấy lớp biểu tượng bản đồ cho toàn bộ điểm nhặt. Thử cho người mới tìm một hộp thuốc đang khả dụng rồi quay lại sau khi đồng đội nhận. Nếu họ tìm được tuyến nhưng bỏ qua vật ở ngay trước mặt, cần xử lý tín hiệu tại vật. Nếu họ không biết bắt đầu ở đâu, hãy thử ping theo trạng thái đội. [CODE Assets/FPS/Features/Missions/Runtime/CampaignHUD.Navigation.cs:241] [CODE Assets/FPS/Features/Missions/Runtime/CampaignSupply.cs:26] [CODE Assets/FPS/Features/Interaction/Runtime/InteractionManager.cs:125] [CODE Assets/FPS/Features/Survival/Runtime/SurvivalPickupPresentation.cs:42]

### 10. Tầm phát hiện của Enemy giai đoạn đầu

**Người chơi viết**

> - Ở giai đoạn đầu trận, một số enemy nên chuyển sang cơ chế **phải phát hiện player** (trong tầm nhìn / khoảng cách phù hợp) mới bắt đầu tấn công, thay vì phát hiện và lao vào từ rất xa như hiện tại.

**Ý của bạn.** Bạn hỏi liệu game có bắt đầu ngay ở PEAK. Đó là giả thuyết cần đối chiếu với cách phát hiện của từng zombie.

**Đối chiếu với project hiện tại**

Đây là phản hồi có căn cứ trực tiếp trong mã. Zombie thường ở trạng thái chờ chuyển sang đuổi theo khoảng cách. Ngưỡng mặc định là 20 m. Điều kiện chuyển trạng thái chỉ xét khoảng cách. Trong pha PEAK hoặc pha Encounter của một chương, game còn có thể giao mục tiêu ngay lúc sinh. Thử một zombie thường cùng cự ly hai bên vật chắn và ở chỗ trống, ghi pha Director cùng thời điểm bắt đầu đuổi. Cần phân biệt điều kiện *sinh* ở mục 8 với điều kiện *phát hiện* ở đây. [CODE Assets/FPS/Features/Characters/Enemies/Runtime/EnemyAI.cs:42] [CODE Assets/FPS/Features/Characters/Enemies/Runtime/EnemyAI.cs:320] [CODE Assets/FPS/Features/Characters/Enemies/Runtime/ZombieFactory.cs:102]

[SCENE] Unity liệt kê năm prefab zombie thường trong danh sách network. API đọc component chỉ tìm trong scene đang mở, nên sau khi định danh bằng AssetDatabase đã kiểm tra đúng ba trường trên từng prefab ở ổ đĩa. Copzombie, Zombiegirl, hai biến thể ZombieMale_AAB và ZombieRig đều có `detectionRange = 20`, `attackRange = 2.5`, `destinationRepathDistance = 0.75` (mét). `maxTargetDistance` mặc định 30 m thuộc khâu chọn người trong co-op. Trong ca tái hiện, cho một người đứng yên cách địch 19 m sau tường, so với 21 m và lặp lại ngoài tầm che ở cùng pha. Ghi lúc server chuyển Idle → Chase và lúc thực sự gây sát thương. [CODE Assets/FPS/Features/Characters/Content/Enemies/Copzombie/Prefabs/copzombie_l_actisdato.prefab:1107] [CODE Assets/FPS/Features/Characters/Content/Enemies/ZombieRig/Prefabs/ZombieRig.prefab:2806] [CODE Assets/FPS/Features/Characters/Enemies/Runtime/EnemyAI.cs:72]

**10 · Pha vào trận.** GameScene trên đĩa bật Adaptive Director và tắt observe-only. Policy gắn với scene đặt Calm 3 giây, BuildUp cơ sở 15 giây, Combat 60 giây. Trong Insertion, Director tạm dừng. Khi mở đợt gameplay mới sau Insertion, máy trạng thái về Calm và trạng thái công khai là BUILD. Luồng thông thường sau đó là Calm → BuildUp → Combat → Peak. Tổng cơ sở khoảng 78 giây **Director hoạt động** trước Peak, nếu không có yêu cầu đặc biệt hoặc bảo vệ đội. Đây không phải thời gian tính từ khi bấm Deploy. BuildUp có thể kéo dài theo mức đứng yên và tách đội. [CODE Assets/FPS/Scenes/GameScene.unity:767464] [CODE Assets/FPS/Features/AI/Content/AdaptiveDirectorPolicy.asset:15] [CODE Assets/FPS/Features/AI/Runtime/AIDirector.AdaptiveBridge.cs:81] [CODE Assets/FPS/Features/AI/Runtime/AdaptiveDifficultyDomain.cs:264] [CODE Assets/FPS/Features/AI/Runtime/AdaptiveDifficultyDomain.cs:363]

Screamer gọi viện, hoàn thành một số bước như máy phát hoặc xác minh vận đơn, hoặc bắt đầu encounter có thể yêu cầu crescendo. Trong PEAK hoặc encounter, zombie thường vừa sinh có thể được giao thẳng mục tiêu có đường đi. Ngoài trường hợp đó, AI Idle đã có thể đuổi người trong 20 m xuyên qua vật che theo phép đo khoảng cách. Để xác nhận tình huống gốc, cần log pha, lý do chuyển pha, mốc hoàn thành nhiệm vụ và việc zombie cụ thể có nhận lệnh truy đuổi khi sinh. [CODE Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs:695] [CODE Assets/FPS/Features/Characters/Enemies/Runtime/ZombieFactory.cs:102] [CODE Assets/FPS/Features/Characters/Enemies/Runtime/SpecialInfected/SI_Screamer.cs:263] [CODE Assets/FPS/Features/Characters/Enemies/Runtime/EnemyAI.cs:320]

## Đề xuất hoàn thiện Hệ thống Nhiệm vụ, Nhật ký & Hướng dẫn người mới

### A. Một trục lore và bảng từ điển thống nhất

**Người chơi viết**

> - Toàn bộ màn hình (**Menu, Loading, Tracker, Prompt `[F]`, Panel giải đố, Nhật ký, Radio**) cần dùng **cùng 1 bộ ngôn ngữ** (ưu tiên 100% Tiếng Việt hoặc 100% Tiếng Anh, không trộn nửa Anh nửa Việt) và **cùng 1 bộ danh xưng** xuyên suốt.

**Ý của bạn.** Bạn chọn tiếng Anh cho nội dung trong game. Yêu cầu dùng cùng danh xưng xuyên suốt của người chơi vẫn áp dụng.

**Đối chiếu với project hiện tại**

Người chơi nêu đích danh **Menu, Loading, Tracker, prompt [F], panel giải đố, Nhật ký và Radio**. Họ muốn một ngôn ngữ xuyên suốt (toàn Việt hoặc toàn Anh) và một bộ tên dùng chung. Tiêu chí sát nhu cầu là theo một vật qua các màn và vẫn nhận ra nó. Các bề mặt chưa có ảnh hoặc chuỗi thực chạy vẫn cần kiểm, nhất là lúc tải trận.

Canon quy định tiếng Anh cho runtime và duy trì bản Việt trong catalog. Trình đọc tài liệu rời hiện lấy `file.title` và `file.body`. Chưa có ví dụ cụ thể về chuỗi trộn EN/VI trên màn hình. Có một ví dụ xác minh được về danh xưng. Cùng thiết bị đầu Factory, tracker lấy tiêu đề catalog **Isolate production**, waypoint ghi **Power**, prompt tại thiết bị ghi **Pull isolation lever**. Có thể giữ động từ phù hợp từng ngữ cảnh và dùng cùng tên thiết bị để người chơi nối được ba tín hiệu. [CODE Assets/FPS/Features/Missions/Runtime/CampaignHUD.Navigation.cs:176] [CODE Assets/FPS/Features/Missions/Runtime/CampaignInteractable.cs:80] [CODE Assets/FPS/Features/Missions/Runtime/CampaignHUD.Reader.cs:314] [Canon EN/VI](../Documents/Outbreak-Protocol-Master-Canon.md)

Đối chiếu đủ bảy bề mặt người chơi kể ra. Menu và trạng thái chờ dùng chuỗi tiếng Anh trong mã UI. Tracker lấy tên bước từ catalog và lấy mục tiêu chương từ `CampaignRules`. Prompt [F] chọn động từ từ bảng riêng. Panel giải đố ghép nội dung hồ sơ với lựa chọn và hướng dẫn phím. Files đọc `title/body`, còn nhật ký truyền tin và Radio sử dụng bản tiếng Anh. Ví dụ danh xưng truy được qua dữ liệu là Vanguard (tên đội), Mason/Doc/Vega/Raven (biệt danh thành viên), T9-17 (lô/kiện), P046 (bệnh nhân) và E-02 (hồ sơ gốc). Để kiểm trộn ngôn ngữ cần một chuỗi hiển thị cụ thể hoặc ảnh đúng màn. Sự tồn tại của trường bản dịch trong catalog là bằng chứng có dữ liệu song ngữ. [CODE Assets/FPS/Features/UI/Runtime/LobbyUI.cs:155] [CODE Assets/FPS/Features/UI/Runtime/WaitingRoomUI.cs:359] [CODE Assets/FPS/Features/Missions/Runtime/CampaignDialogue.cs:132] [CODE Assets/FPS/Features/UI/Runtime/TeamInventoryUI.cs:302]

### B. Ba tầng trên HUD — mục tiêu chương, bước hành động và vị trí

**Người chơi viết**

> - **Dòng 1 (Mục tiêu chương — Why):** Ngắn gọn 1 ý, gắn trực tiếp cốt truyện:
>   - **Ch.1 Nhà máy:** `THU HỒI KIỆN T9-17`
>   - **Ch.2 Viện Northbridge:** `TRUY DẤU BỆNH NHÂN P046 & XUỐNG TẦNG B2`
>   - **Ch.3 Lab B2:** `TRUYỀN TOÀN BỘ HỒ SƠ GỐC E-02`
> - **Dòng 2–3 (Bước cụ thể — What):** Luôn bắt đầu bằng động từ hành động và khớp 100% tên với Prompt `[F]`:
>   - **Ch.1 (2 nhánh rõ ràng):**
>     - `Nguồn điện (0/3)`: Ngắt cầu dao Sản xuất → Bật dự phòng Kho lạnh → Khởi động máy phát.
>     - `Vận đơn (0/2)`: Đọc Vận đơn giao hàng → Đối chiếu phiếu xuất kho.
>     - *(Sau khi xong 2 nhánh)*: Hạ Tank để tiếp cận Kho lạnh → Thu hồi kiện T9-17 → Mở cửa tuyến kỹ thuật.
> - **Waypoint ngoài cảnh (Where):** Chấm chỉ đường luôn hiển thị cùng nhãn ngắn với dòng bước hiện tại (ví dụ: `Cầu dao Sản xuất · 18m`), không hiện tên chung chung như `Source Document`.

**Ý của bạn.** Bạn muốn nghiên cứu hiện trạng và chỉnh HUD theo hướng này. Cách trình bày khi đích nằm ngoài khung còn chờ chốt.

**Đối chiếu với project hiện tại**

- **Why — mục tiêu chương.** Ba ví dụ gốc là **thu hồi kiện T9-17** ở Nhà máy, **truy dấu bệnh nhân P046 và xuống tầng B2** ở Northbridge, **truyền toàn bộ hồ sơ gốc E-02** ở Lab B2. Ba dòng runtime hiện là `Recover the evidence case`, `Call the B2 lift` và `Transmit the evidence`. Chương 2 diễn đạt đích di chuyển nhưng chưa nói vì sao cần xuống đó. Có thể bổ sung mục đích điều tra và chỉ hiện định danh sau khi đội xác minh. [CODE Assets/FPS/Features/Missions/Runtime/CampaignTypes.cs:271]
- **What — việc cần làm.** Người chơi muốn dòng 2–3 mở đầu bằng động từ và tên khớp 100% với prompt [F]. Factory đã có **Nguồn điện 0/3** (ngắt cầu dao Sản xuất → bật dự phòng Kho lạnh → khởi động máy phát) và **Vận đơn 0/2** (đọc vận đơn → đối chiếu phiếu xuất kho). Hoàn tất cả hai nhánh → hạ Tank → thu hồi kiện T9-17 → mở cửa tuyến kỹ thuật. Các điều kiện mở bước đã có trong mã. Khoảng lệch nằm ngay ở bước đầu giữa `Isolate production` và `Pull isolation lever`. [CODE Assets/FPS/Features/Missions/Runtime/CampaignTypes.cs:286] [CODE Assets/FPS/Features/Missions/Runtime/CampaignTypes.cs:444] [CODE Assets/FPS/Features/Missions/Runtime/CampaignInteractable.cs:80]
- **Where — tìm đúng vật.** Mẫu người chơi đưa ra là **Cầu dao Sản xuất · 18m**, với chấm luôn hiện và nhãn gắn với bước hiện tại. Hai waypoint Factory hiện ghi tên nhánh, có thể kèm chỉ dẫn cao độ. Phép chiếu có thể ẩn chúng khi đích nằm sau lưng hoặc không vừa vùng hiển thị. Ví dụ `Source Document` trong feedback chưa được xác nhận là nhãn của hai waypoint này. Khi thử, bắt đầu quay lưng với thiết bị rồi quan sát người mới có tự tìm đúng cần gạt mà không phải mở Journal hay không. [CODE Assets/FPS/Features/Missions/Runtime/CampaignHUD.FactoryDestinations.cs:222] [CODE Assets/FPS/Features/Missions/Runtime/CampaignHUD.FactoryDestinations.cs:239]

P046 và E-02 xuất hiện trong lựa chọn của hai câu đố. Hiển thị mã ngay khi vào chương có thể trả lời hộ người chơi. [Canon, bước 12 và 18](../Documents/Outbreak-Protocol-Master-Canon.md)

Khi kiểm tra luồng Nhà máy, có hai trường hợp dễ đọc nhầm kết quả.

1. Server có ngoại lệ chống kẹt tiến trình. Nếu các cách đặt Tank đều thất bại và chạm nhánh dự phòng cuối, server có thể giải quyết bước Tank để đội tiếp tục lấy kiện. Vì vậy, khi kiểm mục tiêu “Hạ Tank”, phải phân biệt cờ bước đã thông qua với việc Tank thực sự chết. [CODE Assets/FPS/Features/Missions/Runtime/CampaignMissionController.Tank.cs:95] [CODE Assets/FPS/Features/Missions/Runtime/CampaignTypes.cs:385]
2. Ở hai nhánh đầu Factory, marker chỉ hiện khi đích chiếu vừa màn hình. Trình dẫn đường ở các pha khác có thể vẽ mũi tên mép màn hình và ghi số mét theo quãng đường. Khoảng cách đã có trong một cách hiển thị, nhưng người chơi đề nghị thấy **tên đúng vật + khoảng cách** ngay ở hai nhánh đầu. Ảnh client 26/11 cho thấy tracker đã nêu hai bước và hai bộ đếm ở góc trái. [CODE Assets/FPS/Features/Missions/Runtime/CampaignHUD.Navigation.cs:379] [CODE Assets/FPS/Features/Missions/Runtime/CampaignHUD.FactoryDestinations.cs:239] [PLAYTEST screenshot] [Factory, máy client 1080p](UIUX/HudReview-2026-11-26/client/client-explore-1920x1080.png)

**B · Bản chữ đề xuất để duyệt.** Giữ hai nhánh và điều kiện tiến độ hiện hành. Dòng đầu cho người chơi biết cả chương muốn đạt điều gì. Dòng nhánh dùng động từ và gọi đúng tên vật sẽ thấy khi tới gần. Chấm tại đích ghi tên vật và khoảng cách trực tiếp từ người chơi. Các con số trên bản xem trước chỉ minh họa cách đọc. Mẫu Factory đã duyệt ngày 20/11 từng chủ động bỏ số mét và mũi tên ngoài khung, vì vậy mẫu mới có hai trạng thái để so quyết định này trước khi sửa UI runtime. [Mẫu B trên ảnh Factory](66-hud-nhiem-vu-factory.html) · [Hành vi waypoint đã duyệt trước đây](54-waypoint-tai-dich-factory-2026-11-20.md)

| Màn / thời điểm | Mục tiêu chương đề xuất bằng tiếng Anh |
|---|---|
| Factory | Recover the T9-17 case |
| Northbridge, trước khi xác minh bệnh nhân | Trace the patient transfer to B2 |
| Northbridge, sau khi xác minh | Trace P046’s transfer to B2 |
| Lab, trước khi xác minh hồ sơ gốc | Find and transmit the original archive |
| Lab, sau khi xác minh | Transmit the complete E-02 archive |

Ví dụ cho bước đầu Factory: tracker **Pull the production lever**, waypoint **Production lever · 18 m**, prompt **[F] Pull the production lever**. Nhánh Logistics dùng **Read the delivery manifest** và **Delivery manifest · 32 m**. Khi tới shipping terminal, tracker cần nói mục đích đối chiếu thay vì chỉ bảo mở máy. Câu hướng dẫn ở panel phải tiếp nối việc đó. Nếu chuẩn hóa, tên vật và hành động cần gắn cùng ID mục tiêu để catalog, prompt và waypoint không lệch nhau ở lần biên tập sau. [CODE Assets/FPS/Features/Missions/Runtime/CampaignHUD.Navigation.cs:176] [CODE Assets/FPS/Features/Missions/Runtime/CampaignInteractable.cs:80] [CODE Assets/FPS/Features/Missions/Runtime/CampaignHUD.FactoryDestinations.cs:222]

### C. Tách Nhật ký và Nhiệm vụ khỏi Túi đồ, giảm công đọc lại

**Người chơi viết**

> - **Tách riêng khỏi Túi đồ:** Không gộp Nhật ký/Nhiệm vụ chung trong `Squad Inventory`; gán **1 phím riêng** để mở Nhật ký và hiển thị tracker gọn ở **góc trái màn hình** (kiểu quest tracker của Genshin Impact).
> - **Trình bày Nhật ký dễ đọc lướt:** Viết ngắn gọn hơn và **bôi màu nổi bật (xanh dương)** cho các từ khóa, mã số, ký hiệu đặc biệt để dễ nhận diện ngay.
> - **Pause hoặc Panel tóm tắt gọn trên HUD:**
>   - Khi mở Nhật ký toàn màn hình hoặc mở UI lúc nhặt đồ thì nên **pause game lại** để người chơi yên tâm đọc (hoặc hỗ trợ cơ chế an toàn tương ứng).
>   - Nếu muốn vừa chiến đấu vừa xem manh mối, làm thêm **1 panel nhỏ trên HUD** (ở góc hoặc phía trên màn hình) tóm tắt sẵn đoạn nhật ký kèm các ký hiệu/mã quan trọng.
> - **Hướng dẫn trực quan, không bắt nhớ nhiều:** Hiển thị rõ ràng, trực tiếp dùng màu hoặc HUD nổi bật việc cần làm ngay trên 1 UI nhỏ ở góc/trên đầu màn hình để người chơi mới hiểu ngay cần làm gì, **không bắt người chơi phải ghi nhớ hay mở đi mở lại file nhiều lần**.

**Ý của bạn.** Bạn yêu cầu giải thích rõ. Việc tách màn, tô màu, pause và ghim tóm tắt đều là đề xuất của người chơi, chưa được bạn chốt.

**Đối chiếu với project hiện tại**

- **Truy cập.** Mong muốn gồm màn Nhật ký/Nhiệm vụ riêng, một phím riêng và tracker gọn phía trái theo ví dụ Genshin Impact. Tracker và phím I đã có. Files và Missions vẫn chung giao diện với Key items. Điểm cụ thể cần thử là bấm I ngay lúc đọc một bằng chứng, rồi xem có tới đúng hồ sơ đó không.
- **Đọc lướt.** Người chơi yêu cầu cả *viết ngắn hơn* lẫn tô **xanh dương** cho từ khóa, mã và ký hiệu. Tờ Delivery Manifest có mã lô, dấu niêm phong, điểm đến và giờ nhận xen trong đoạn văn dài. Reader hiển thị toàn bộ nội dung và tắt rich text. Một thử nghiệm nội dung là đặt các trường quan trọng của tài liệu đã thu thập lên đầu, giữ nguyên bản bên dưới. Xanh dương là màu người chơi đề nghị, nằm ngoài bảng trắng/cam/đỏ/xám của project và cần duyệt nếu áp dụng. [CODE Assets/FPS/Features/Missions/Runtime/CampaignHUD.Reader.cs:137] [Vận đơn FILE_02 trong canon](../Documents/Outbreak-Protocol-Master-Canon.md)
- **An toàn khi đọc.** Đề xuất pause hoặc cơ chế bảo vệ áp dụng cả khi mở Journal toàn màn hình và khi UI xuất hiện lúc nhặt đồ. Trong co-op, kiểm riêng người đang đọc, đồng đội và địch đã sinh. Thời gian hoãn sinh sau một số bước không bảo đảm an toàn mỗi khi mở Files.
- **Vừa chiến đấu vừa tra cứu.** Người chơi đề xuất panel nhỏ ở góc hoặc phía trên HUD, ghi tóm tắt cùng ký hiệu/mã. Tracker hiện cho biết bước tiếp theo. Bài thử khác là sau khi đội đã ghi nhận vận đơn, người chơi có đối chiếu được dữ kiện tại terminal mà không phải mở lại Files nhiều lần không. Chỉ đưa lên HUD dữ kiện đội đã khám phá. Số lần phải mở lại và chọn nhầm là hai chỉ số trực tiếp cho nhu cầu giảm ghi nhớ.

Phím **I** đã được gán cho Journal, tracker đã ở góc trái. Lúc khám phá, I mở giao diện chung với ba tab Key items, Files, Missions, mở lại tab gần nhất của instance. Khi đọc một tờ giấy rời, footer ghi **I · Open files**, nhưng nhánh `else if (open) Close()` đóng trình đọc. Lần bấm kế tiếp mới mở giao diện chung, có thể ở tab khác. Đã có `OpenFile(id)` để mở đúng tài liệu đã ghi nhận. Đây là chênh lệch cụ thể có thể xử lý trước khi quyết định tách cả màn hình. Trong co-op, overlay khóa input cục bộ. CampaignSettings đặt `readingGraceSeconds = 25` và một số bước đã hoàn tất tạm hoãn sinh thêm địch. Mở lại Files không tự dừng địch đang sống. Thử người đọc trong lúc đồng đội vẫn chiến đấu, đo số thao tác để tìm lại đúng mã. Trình đọc đang tắt rich text. Việc tô xanh từ khóa và thêm panel tóm tắt là lựa chọn UI mới, cần đối chiếu bảng màu dự án và tránh lộ đáp án. [CODE Assets/Resources/FPSInputActions.inputactions:294] [CODE Assets/FPS/Features/Missions/Runtime/CampaignHUD.Reader.cs:325] [CODE Assets/FPS/Features/Missions/Runtime/CampaignHUD.cs:450] [CODE Assets/FPS/Features/UI/Runtime/TeamInventoryUI.cs:156] [CODE Assets/FPS/Features/UI/Runtime/UiStateStack.cs:125] [CODE Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs:697]

Đã có hỗ trợ đối chiếu nhưng chỉ trên một số bề mặt. Trình đọc xác định tài liệu liên quan ở bước bệnh án, chuyển viện và tra hồ sơ Lab. Phần nối nội dung nguồn kiểm tra cả điều kiện trang là terminal và đội đã phát hiện hồ sơ. Cả hai bước bệnh án/chuyển viện lại được phân loại là giấy. Ở Lab, đường dẫn đủ điều kiện nối **nguyên văn** hồ sơ dưới mục `Cross-reference`. Tab Files cũng ưu tiên toàn văn khi có `body`. Người chơi vẫn có lý do muốn thấy một dòng dữ kiện ngắn trong lúc thao tác. Nên kiểm riêng ba tình huống đọc lần đầu, mở lại và dùng manh mối ở thiết bị kế tiếp. [CODE Assets/FPS/Features/Missions/Runtime/CampaignHUD.Reader.cs:265] [CODE Assets/FPS/Features/Missions/Runtime/CampaignInteractable.cs:74] [CODE Assets/FPS/Features/UI/Runtime/TeamInventoryUI.cs:305]

**C · Một lần đọc vận đơn.** Người chơi đọc Delivery Manifest, đóng tờ giấy, rồi tới Shipping Terminal. Họ cần tìm lại mã lô hàng, dấu niêm phong và giờ nhận đã đọc. Hiện phím I mở chung màn Key items / Files / Missions; lúc đang cầm tờ giấy, I trước hết đóng reader dù footer ghi Open files. Đề xuất dễ kiểm nhất là cho I dẫn tới đúng hồ sơ đang đọc và cho mở lại dữ kiện đã khám phá ngay tại terminal. Tách riêng cả màn Journal, ghim tóm tắt lên HUD và pause khi đọc là ba quyết định riêng. Có thể xử lý việc tra cứu trước khi chốt pause solo hoặc cơ chế đọc khi đồng đội vẫn chiến đấu. Yêu cầu solo của mục 7 nói về phản ứng trúng đòn. [CODE Assets/FPS/Features/Missions/Runtime/CampaignHUD.cs:450] [CODE Assets/FPS/Features/Missions/Runtime/CampaignHUD.Reader.cs:325] [CODE Assets/FPS/Features/UI/Runtime/TeamInventoryUI.cs:162]

### D. Gợi ý ba cấp, màu của hint và quét lại vị trí

**Người chơi viết**

> - **Rút ngắn nhịp gợi ý 3 cấp:** Giảm thời gian chờ gợi ý xuống **`25s / 45s / 75s`** (mức `45s / 90s / 135s` hiện tại quá dài).
> - **Màu sắc gợi ý nổi bật:** Hiển thị các dòng gợi ý bằng 1 màu dễ nhận diện thống nhất (**màu vàng hoặc xanh dương**).
> - **Phím ping/quét lại vật phẩm (ví dụ phím `V`):** Khi bấm sẽ hiện lại các **chấm tròn đánh dấu vị trí nhặt đồ / mục tiêu** trên map để người chơi dễ biết chỗ đi nhặt trang bị.

**Ý của bạn.** Bạn hỏi các mốc có phải thời gian hiển thị waypoint. Trong bản gốc chúng là mốc chờ gợi ý bằng chữ. Quét hiện lại các chấm là ý thứ ba, tách riêng.

**Đối chiếu với project hiện tại**

- Người chơi chỉ định **25 / 45 / 75 giây** cho ba cấp. So với **45 / 90 / 135 giây** hiện tại, cần đo lúc từng gợi ý thực sự tới được người chơi đang bí.
- Họ muốn **một màu nhất quán cho dòng gợi ý**, gợi ý **vàng hoặc xanh dương**. Đây là yêu cầu khác với tô xanh các mã trong Journal ở mục C. Hai màu gợi ý đều ngoài palette hiện hành. Khi thử mockup, kiểm người mới có phân biệt được hint với phụ đề Radio và prompt [F] giữa lúc chúng cùng xuất hiện không.
- Phím **V** là ví dụ cho thao tác chủ động quét **lại**. Kết quả người chơi hình dung là **chấm tròn chỉ cả vị trí nhặt đồ lẫn mục tiêu**. Nhu cầu này bổ sung cho icon ở mục 9. Radar chấm đỏ tại mục 8 phục vụ nhận biết địch. Để kiểm ping trong co-op, xét vật còn lấy được, vật đồng đội vừa lấy, và mục tiêu đã đổi bước.

Hiện các ngưỡng là **45/90/135 giây đủ điều kiện**. Đồng hồ tạm dừng lúc có địch đủ gần và thấy được, khi vừa bắn hoặc nhận sát thương. Prompt tương tác có thể che hint. HUD còn tính sẵn ba nội dung bằng biểu thức `45 + i * 45`. Nếu thử **25/45/75**, cần đồng bộ chỗ chọn nội dung với chỗ chọn tier và kiểm đủ ba câu thực sự hiện. So thời gian thực người mới bị kẹt, thời gian hợp lệ và thời điểm hint giúp họ hành động. Input asset có **T · Track**, **I · Journal**. Chưa thấy action quét loot hoặc binding **V** trong map Gameplay. Nếu thử ping, dùng một hộp tiếp tế còn lấy được và kiểm cả trường hợp đồng đội vừa nhận. Có thể thử cam cho hành động, nét đậm hoặc ký hiệu cho mã trong giới hạn màu hiện hành. [CODE Assets/FPS/Features/Missions/Runtime/CampaignTypes.cs:246] [CODE Assets/FPS/Features/Missions/Runtime/CampaignHUD.cs:126] [CODE Assets/FPS/Features/Missions/Runtime/CampaignHUD.cs:542]

Đồng hồ hint còn về 0 khi đổi đích, đổi chương, danh sách hồ sơ đã tìm thay đổi hoặc đội hoàn thành bước. Trong co-op, một đồng đội có thể làm người đang chờ phải đếm lại. Cần đo riêng lượt đứng yên và lượt đồng đội vừa nhặt hồ sơ. Với các mốc mới, nếu chỉ sửa hàm chọn tier mà giữ cách tính trước nội dung ở 45/90/135, ba câu được truy xuất sẽ tương ứng tier 2/3/3. Dòng gợi ý hiện dùng màu chữ của theme. [CODE Assets/FPS/Features/Missions/Runtime/CampaignTypes.cs:95] [CODE Assets/FPS/Features/Missions/Runtime/CampaignHUD.cs:126] [CODE Assets/FPS/Features/Missions/Runtime/CampaignHUD.cs:238] [CODE Assets/FPS/Features/Missions/Runtime/CampaignHUD.cs:289]

**D · Ba mốc là thời điểm nâng cấp câu gợi ý.** Ví dụ với cần gạt, ba nội dung lần lượt nhắc đọc Utilities Procedure, mở lại mục Files để xem trình tự, rồi hướng người chơi đối chiếu điều khiển cần dùng. Hiện dùng 45 / 90 / 135 giây đủ điều kiện chờ; người chơi đề xuất 25 / 45 / 75. Waypoint đi theo trạng thái mục tiêu và cách chiếu lên màn hình. Phím V trong feedback là ý tưởng chủ động hiện lại chấm loot/mục tiêu. Thời gian chấm tồn tại sau khi nhấn V vẫn để mở. [CODE Assets/FPS/Features/Missions/Runtime/CampaignTypes.cs:246] [CODE Assets/FPS/Features/World/Content/Campaign/Data/CampaignContentCatalog.asset:1873] [CODE Assets/FPS/Features/Missions/Runtime/CampaignHUD.cs:544] [CODE Assets/FPS/Features/Missions/Runtime/CampaignHUD.FactoryDestinations.cs:239]

### Tùy chọn cuối tài liệu — particle khi hồi HP

**Người chơi viết**

> Nên thêm 1 số particle hiệu ứng cho hồi hp

**Ý của bạn.** Bạn chưa phản hồi mục tùy chọn này.

**Đối chiếu với project hiện tại**

Khi dùng medkit thành công, server hồi HP và phát RPC tới client tại vị trí người được chữa cộng 1 m theo chiều cao. Unity xác nhận catalog gán prefab **MedicalCompletion**. Hàm trình diễn dùng prefab này trong 1,5 giây. Thử tự hồi rồi chữa đồng đội, ghi khung hình đầu tiên người dùng biết HP đã tăng ở mỗi góc nhìn. [CODE Assets/FPS/Features/Survival/Runtime/SurvivalInventory.cs:209] [CODE Assets/FPS/Features/Survival/Runtime/SurvivalInventory.cs:234] [CODE Assets/FPS/Features/Survival/Runtime/SurvivalEffects.cs:99]

Cần phân biệt ba thao tác. Nhặt medkit chỉ tăng số túi đang mang. Dùng medkit thành công mới hồi 50 HP trước giới hạn máu tối đa và phát hiệu ứng hoàn tất, dùng chung prefab với thuốc giải. Riêng `PickupType.Health` gọi `Heal(healthAmount)` trực tiếp và không gọi `SurvivalEffects.Medical` trong nhánh cấp máu. Chưa xác nhận một pickup Health trực tiếp xuất hiện trên tuyến người chơi ngày 22/11. [SCENE] `MedicalCompletion` phụ thuộc material `SoftEmbers`. Hình dạng, độ rõ khi tự hồi và khả năng đồng đội thấy hiệu ứng cần xem ở từng góc camera. [CODE Assets/FPS/Features/Interaction/Runtime/PickupItem.cs:140] [CODE Assets/FPS/Features/Interaction/Runtime/PickupItem.cs:162] [CODE Assets/FPS/Features/Survival/Runtime/SurvivalInventory.cs:209]

## Lượt chơi tiếp theo

Cho người mới chơi đoạn **Lobby → vào Factory → nhận đòn đầu → tìm thiết bị và vận đơn** mà không nhắc phím hay chỉ đường. Dùng cùng một build ở hai máy, đổi vai host/client ở lượt sau, ghi hình kèm âm thanh và đánh dấu lần đầu phải trợ giúp. Sau lượt tự chơi mới tái hiện có kiểm soát cú ném Frag/Fire và tình huống zombie sau vật chắn. Hỏi người chơi ngay sau mỗi đoạn “Bạn nghĩ chuyện gì vừa xảy ra?” để đối chiếu cách họ hiểu với HP, mục tiêu AI và trạng thái nhiệm vụ do server ghi nhận. Quan sát thêm người mới để biết những điểm vướng nào lặp lại.

**Phạm vi kiểm chứng.** Đối chiếu trực tiếp mã, cấu hình và binding trên máy, đọc các tham chiếu serialized qua Unity-Skills, kiểm lại ảnh và log đã có. [SCENE] Unity xác nhận MainMenu là scene duy nhất đang mở, isDirty=false lúc bắt đầu và sau Save Gate cuối phiên. Khảo sát chạy nền, không mở GameScene hoặc vào Play Mode. Chưa có phép đo mới về tốc độ khung hình, khả năng nghe, khả năng điều hướng hay cảm giác điều khiển. Các ca trên là bước nghiệm thu đề xuất. Báo cáo là phần cập nhật, chưa thay đổi gameplay. Editor đang dùng phiên bản 6000.5.6f1. Asset campaign hiện đặt Insertion 28 giây và reading grace 25 giây. Mốc 28 giây thuộc phần hạ cánh sau khi vào gameplay. Thời gian tải scene phải đo riêng. [CODE Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs:376] [CODE Assets/FPS/Features/UI/Editor/TacticalUiWorkshop.cs:851]

**Skill và quy tắc đã áp dụng.** `unity-skills` và `unity-scene` dùng health, schema và truy vấn scene hiện hành trước khi đọc cấu hình. `game-ui-ux` kiểm focus, quyền tương tác và binding. `unity-mcp-ui-layout` đối chiếu thông tin hiển thị với ảnh đúng độ phân giải. `fps-shooter` lần từ input tới xử lý trúng đích. `game-feel` tách sự kiện sát thương khỏi dấu hiệu nhìn thấy. `audio-design` chỉ coi độ rõ của tiếng cảnh báo là đã kiểm khi nghe trong ngữ cảnh. `level-design` đối chiếu tuyến đầu Factory và điều kiện để người mới tự tìm đích trước khi tăng áp lực.

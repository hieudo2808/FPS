# Mục 10 — zombie phát hiện người chơi quá xa đầu trận

## Kết luận ngắn

Mục 10 không xuất phát từ việc trận Factory luôn bắt đầu ở PEAK. Luồng campaign bình thường sau Insertion khởi động adaptive Director ở Calm, ánh xạ sang legacy phase BUILD. Có hai cơ chế khiến zombie bắt đầu đuổi mà không cần người chơi nhìn thấy nó.

1. Ambient detection. Zombie thường chọn một player hợp lệ làm target trước, sau đó ở Idle chuyển sang Chase nếu khoảng cách Euclid không quá 20 m. Điều kiện này không kiểm tra tường, góc nhìn hoặc hướng mặt.
2. Directed pursuit. Khi zombie được sinh trong PEAK, hoặc khi campaign đang ở Encounter, ZombieFactory gọi BeginDirectorPursuit. Lệnh này đặt target và chuyển thẳng sang Chase, bỏ qua ngưỡng phát hiện 20 m.

Vì vậy cần ghi riêng target acquired, Idle → Chase và BeginDirectorPursuit. Nếu chỉ nhìn lúc zombie bắt đầu chạy, hai nguyên nhân sẽ trông giống nhau.

## Luồng đầu Factory hiện tại

### Director

- GameScene bật adaptive Director với enableAdaptiveDirector: 1 và adaptiveObserveOnly: 0. [CODE Assets/FPS/Scenes/GameScene.unity:767464-767467]
- Khi bắt đầu attempt, BeginAdaptiveAttempt reset cửa sổ adaptive. Khi có actor hợp lệ, UpdateOperatingContext đặt adaptive phase về Calm và legacy phase về BUILD. [CODE Assets/FPS/Features/AI/Runtime/AIDirector.AdaptiveBridge.cs:76-93]
- Policy đặt Calm = 3 giây, BuildUp = 15 giây, Combat = 60 giây và Peak = 15 giây. BuildUp còn tăng theo thời gian người chơi đứng yên và mức tách đội. [CODE Assets/FPS/Features/AI/Content/AdaptiveDirectorPolicy.asset:12-20] [CODE Assets/FPS/Features/AI/Runtime/AdaptiveDifficultyDomain.cs:262-285]
- Mục tiêu Factory hoàn tất, Screamer gọi viện hoặc campaign Encounter có thể gọi RequestCrescendo, đưa Director lên PEAK sớm hơn chu kỳ bình thường. [CODE Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs:695-699] [CODE Assets/FPS/Features/Characters/Enemies/Runtime/SpecialInfected/SI_Screamer.cs:258-263]

### Ambient zombie

- Các prefab zombie thường đã kiểm tra đều dùng detectionRange = 20, attackRange = 2.5 và maxTargetDistance = 30. Phạm vi này giống nhau ở Copzombie, Zombiegirl, hai biến thể ZombieMale AAB và ZombieRig. [SCENE] [CODE Assets/FPS/Features/Characters/Content/Enemies/*/Prefabs/*.prefab]
- Mỗi tick, EnemyAI gọi FindPlayer nếu target hiện tại không hợp lệ. FindPlayer chọn player hợp lệ gần nhất từ PlayerProfiler, không yêu cầu line of sight. Infection noise có thể ưu tiên target khác trong bán kính pulse. [CODE Assets/FPS/Features/Characters/Enemies/Runtime/EnemyAI.cs:312-325] [CODE Assets/FPS/Features/Characters/Enemies/Runtime/EnemyAI.cs:561-624] [CODE Assets/FPS/Features/AI/Runtime/InfectionThreatService.cs:83-112]
- Sau khi có target, nhánh Idle chỉ xét distToPlayer <= detectionRange rồi gọi SwitchState(Chase). Không có raycast, FOV hoặc kiểm tra hướng mặt. [CODE Assets/FPS/Features/Characters/Enemies/Runtime/EnemyAI.cs:339-350]
- Khi đã ở Chase, code không quay lại kiểm tra 20 m trước mỗi frame. Zombie tiếp tục gửi đích tới target qua ChaseBehavior, miễn target còn hợp lệ và đường đi xử lý được. [CODE Assets/FPS/Features/Characters/Enemies/Runtime/EnemyAI.cs:346-350] [CODE Assets/FPS/Features/Characters/Enemies/Runtime/EnemyAI.cs:407-429]

### Directed pursuit lúc sinh

- Mỗi ZombieFactory.SpawnZombie gọi BeginCampaignEncounterPursuit sau khi áp stats. [CODE Assets/FPS/Features/Characters/Enemies/Runtime/ZombieFactory.cs:83-86]
- Hàm này chỉ bỏ qua khi không có campaign, campaign không phải finale và Director không ở PEAK. Nếu đang finale hoặc PEAK, nó chọn player có đường NavMesh hoàn chỉnh ngắn nhất rồi gọi EnemyAI.BeginDirectorPursuit. [CODE Assets/FPS/Features/Characters/Enemies/Runtime/ZombieFactory.cs:99-117]
- BeginDirectorPursuit gán target và chuyển thẳng sang Chase. Nó không xét detectionRange. [CODE Assets/FPS/Features/Characters/Enemies/Runtime/EnemyAI.cs:157-165]
- Campaign Factory có IsFinale = false trong Exploring. Khi vào Encounter, IsFinale = true, nên zombie mới sinh trong Encounter có thể được giao đuổi ngay. [CODE Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs:59]

## Spawn distance không đồng nghĩa với detection distance

- DirectorSpawnService kiểm tra điểm spawn cách player tối thiểu và không có line of sight. Factory chapter root hiện đặt spawnMinimumDistance: 22 và spawnMaximumDistance: 110. [SCENE] [CODE Assets/FPS/Scenes/GameScene.unity:286698-286787]
- Điều kiện spawn kiểm tra vật chắn và frustum tại thời điểm chọn anchor. Nó không thay đổi perception của EnemyAI sau khi zombie đã được tạo. [CODE Assets/FPS/Features/AI/Runtime/DirectorSpawnService.cs:117-176]
- Vì ambient detection là 20 m, zombie Factory spawn đúng anchor ở 22 m thường sẽ ở Idle lúc đầu. Nếu nó vẫn chạy ngay, ưu tiên nghi ngờ BeginDirectorPursuit, infection threat pulse hoặc khoảng cách thực tế sau NavMesh sampling.
- spawnMinimumDistance của Asylum và Laboratory là 10 m, nên không thể dùng một kết luận chung cho mọi chapter. [SCENE] [CODE Assets/FPS/Scenes/GameScene.unity:139783-139784] [CODE Assets/FPS/Scenes/GameScene.unity:287097-287098]

## Những gì chưa được chứng minh

- Chưa có acceptance test hiện tại đo ambient Idle → Chase ở 19 m và 21 m. Các test AttackSlot/Factory đang gọi BeginDirectorPursuit trực tiếp, nên chúng kiểm tra slot, đường đi và damage chứ không kiểm tra perception. [CODE Assets/Tests/HitReaction/PlayMode/EnemyAttackSlotPlayTests.cs:56-82] [CODE Assets/Tests/Interaction/PlayMode/MatchLoadingHostTests.cs:273-308]
- Chưa có runtime log cho Director.CurrentPhase, campaign.State.phase và cờ zombie có nhận BeginDirectorPursuit trong đúng trận người chơi phản hồi.
- Chưa có bằng chứng ca cụ thể thuộc ambient, infection pulse, zombie sinh trong PEAK hay zombie sinh trong Encounter.
- FindPlayer lấy target trước khi Idle chuyển Chase, nên việc log player != null không chứng minh zombie đã phát hiện player.

## Ma trận tái hiện cần chạy

Giữ một zombie thường, một player, cùng mặt sàn Factory và không gọi BeginDirectorPursuit cho ca ambient. Đặt zombie ở 19 m và 21 m theo khoảng cách Euclid. Lặp ba hình học.

| Ca | Kỳ vọng code hiện tại | Cần ghi |
| --- | --- | --- |
| 19 m, không tường | Idle → Chase ở tick brain kế tiếp | phase Director, campaign phase, khoảng cách, target ID, thời điểm state đổi |
| 21 m, không tường | Giữ Idle | cùng trường trên, thêm vị trí thực sau NavMesh sample |
| 19 m, tường kín | Vẫn Idle → Chase vì Idle không linecast | raycast giữa mắt player và zombie, state đổi, path status |
| 21 m, tường kín | Giữ Idle nếu không có directed pursuit | cùng trường trên |
| 19 m, player sau lưng zombie | Vẫn Idle → Chase vì không kiểm tra hướng mặt | dot product hướng mặt, state đổi |
| 21 m, player sau lưng zombie | Giữ Idle | cùng trường trên |
| 30–70 m, spawn trong PEAK | Có thể Chase ngay khi sinh | spawn phase, direct pursuit, target ID trước tick AI đầu tiên |
| 30–70 m, spawn trong Factory Exploring/BUILD | Không nên direct pursuit từ ZombieFactory | phase, direct pursuit, ambient state đổi ở mốc nào |
| Infection pulse | FindPlayer có thể ưu tiên player phát noise | pulse radius, source ID, state đổi, có direct pursuit hay không |

Ca 19 m và 21 m chỉ có ý nghĩa nếu zombie thật sự bắt đầu ở Idle. Nếu setup gọi BeginDirectorPursuit, phải loại ca đó khỏi kết luận ambient.

## Cách ghi log tối thiểu

Thêm diagnostic chỉ trong fixture hoặc debug build, không đổi gameplay trước khi tái hiện. Ghi một dòng khi các sự kiện xảy ra.

serverTime, zombieNetworkId, prefabName, campaignPhase, directorLegacyPhase, adaptivePhase, spawnPosition, playerPosition, distance, targetId, targetSource, stateBefore, stateAfter, directPursuitAtSpawn, hasLineOfSight, playerInFront, navPathStatus

targetSource hiện chưa tồn tại trong runtime và cần instrument ở fixture nếu muốn phân biệt chắc chắn. Không suy ra source từ việc player != null.

## Tiêu chí chốt hướng sửa sau khi tái hiện

1. Nếu 19 m sau tường chuyển Chase và đây là ambient, thêm line-of-sight vào điều kiện Idle → Chase, không sửa FindPlayer thành null target. Target selection và perception phải là hai lớp riêng.
2. Nếu 21 m hoặc 19 m ngoài PEAK chạy ngay trước tick AI, đó là directed pursuit. Khi đó chỉnh điều kiện giao pursuit lúc sinh, không chỉnh detectionRange để che lỗi.
3. Nếu chỉ infection pulse gây ra, quyết định riêng pulse có được phép đánh thức zombie đầu Factory hay phải giới hạn theo phase/range.
4. Nếu chỉ Encounter/PEAK gây ra, giữ directed pursuit cho wave đã được thiết kế, còn ambient đầu trận mới áp điều kiện tầm nhìn.
5. Không đổi toàn bộ prefab từ 20 m xuống một giá trị mới trước khi có log ba ca. Tất cả prefab thường đang dùng chung 20 m, nên sửa prefab hàng loạt sẽ thay đổi pacing của mọi chapter.

## Trạng thái nghiên cứu

- Đã có bằng chứng code: ambient threshold 20 m, không LOS/FOV; direct pursuit lúc PEAK/Encounter; Factory bắt đầu adaptive ở Calm/BUILD; Factory spawn anchor tối thiểu 22 m và có kiểm tra LOS tại lúc spawn.
- Là suy luận hợp lý: đầu Factory bình thường không vào PEAK ngay; zombie ở 22 m ambient không nên tự Chase chỉ do khoảng cách.
- Chưa biết: ca người chơi phản hồi thuộc ambient, direct pursuit, infection pulse hay một mốc phase đã bị crescendo.
- Chưa sửa code: cần chạy ma trận trên trước khi chọn điều kiện visibility, phase gate hoặc nhóm zombie áp dụng.

## Skills và kiểm tra

- tune-enemy-ai dùng để tách perception, target selection, intent và motion, đồng thời giữ test deterministic.
- fps-shooter dùng để kiểm tra vòng scan → acquire → pursue trong ngữ cảnh FPS.
- debugging-and-error-recovery dùng để giữ bằng chứng, không sửa theo giả thuyết trước khi tái hiện.
- unity-skills dùng để kiểm tra Editor. Unity hiện ở Edit Mode, scene tạm sạch và isDirty == false. Không có thay đổi scene trong lượt nghiên cứu.
- Codebase Memory đã thử nhưng transport đóng, nên các kết luận được đối chiếu bằng source narrowed và Unity Editor state.


# Mục 10 · Kiểm chứng tầm phát hiện ở đầu Factory

> Ở giai đoạn đầu trận, một số enemy nên chuyển sang cơ chế phải phát hiện player (trong tầm nhìn / khoảng cách phù hợp) mới bắt đầu tấn công, thay vì phát hiện và lao vào từ rất xa như hiện tại.

[Feedback gốc, mục 10](../Documents/Feedback/57-feedback-playtest-2026-11-22.md#10-tầm-phát-hiện-của-enemy-giai-đoạn-đầu)

## Kết quả Play Mode

Unity 6000.5.6f1 chạy trên GameScene hiện tại, working tree của HEAD b867e5b4. Host solo vào Factory qua Deploy và Insertion. Bài kiểm giữ người chơi tại điểm đáp trong 10 giây gameplay đầu, rồi dùng cùng một zombie thường cho cả sáu ca trên NavMesh Factory. Fixture đặt khoảng cách và góc ban đầu, giữ tốc độ agent bằng 0 để phép đo tập trung vào lần chuyển trạng thái. Hai ca khuất có vật cản vật lý trên đường nhìn và vẫn có đường NavMesh hoàn chỉnh tới người chơi.

| Vị trí người chơi so với zombie | Khoảng 19 m | Khoảng 21 m |
| --- | --- | --- |
| Trước mặt, đường nhìn trống | 19,00 m. Chase ngay tick đầu | 21,00 m. Idle qua 5 tick |
| Trước mặt, có vật chắn | 19,00 m. Chase ngay tick đầu, QuarantineHall chặn tia | 21,05 m. Idle qua 5 tick, Object085 chặn tia |
| Sau lưng zombie, đường nhìn trống | 19,00 m. Chase ngay tick đầu | 21,00 m. Idle qua 5 tick |

- [SCENE] Factory chuyển sang Exploring và Director hoạt động lần đầu ở Calm / BUILD. Zombie thử bắt đầu từ Idle ở cả sáu ca và chạy brain server bình thường trong BUILD. Fixture dùng ZombieFactory và không gọi BeginDirectorPursuit. [Bài kiểm](../Assets/Tests/Interaction/PlayMode/MatchLoadingHostTests.cs:165)
- [CODE EnemyAI.cs:335] EnemyAI dùng khoảng cách 3D từ zombie đến mục tiêu. Idle vào Chase khi khoảng cách ≤ 20 m. Cự ly đánh cận chiến mặc định là 2,5 m và có bước kiểm tra tiếp cận/đánh riêng. Kết quả trên xác nhận phát hiện và đổi trạng thái, chưa đo thời gian chạy đến hoặc mất HP. [Điều kiện đuổi](../Assets/FPS/Features/Characters/Enemies/Runtime/EnemyAI.cs:335) · [Điều kiện đánh](../Assets/FPS/Features/Characters/Enemies/Runtime/EnemyAI.cs:498)
- [SCENE] Trong 10 giây đứng tại điểm đáp, có một zombie sinh tự nhiên ở 91,63 m trong BuildUp / BUILD. Nó sinh ở Idle và giữ Idle trong thời gian còn lại của cửa sổ quan sát. Lượt batch đầu ghi cùng điểm và khoảng cách với prefab khác. [Log Play Mode](Verification-Item10/Factory-observations.log)
- [SCENE] Tại điểm đáp có 8 anchor vượt qua kiểm tra trong ca đo. Anchor gần nhất cách 50,62 m, vị trí cuối gần nhất cũng 50,62 m. Độ dịch lớn nhất từ anchor tới điểm cuối là 0,031 m. Lần sample thứ hai dịch 0,000 m theo độ chính xác của log. Không anchor nào trong mẫu có vị trí cuối ≤ 20 m. [Log Play Mode](Verification-Item10/Factory-observations.log)

## Diễn giải feedback

[INFERENCE] Đã tái hiện một cơ chế khớp feedback. Chỉ cần người chơi tiến vào bán kính 20 m, zombie thường có thể chuyển sang Chase ngay cả khi giữa hai bên còn vật chắn. Cơ chế này giải thích cảm giác bị phát hiện sớm ở quanh góc hoặc sau tường. Chưa có vị trí và thời điểm trong ván playtest gốc để gán chắc chắn cú đó cho cơ chế vừa đo.

Phép đo tại điểm đáp chưa ủng hộ giả thuyết NavMesh kéo spawn vào vùng 20 m. 22 m là ngưỡng chấp nhận anchor theo cấu hình Factory. Lần sample bán kính 4 m của ZombieFactory nhận một điểm đã qua sample của DirectorSpawnService. Bán kính tìm kiếm không phải khoảng dịch thực tế và không cộng dồn mặc định. Cần đo thêm dọc tuyến nếu muốn đánh giá các anchor sát ngưỡng ở nơi khác. [CODE DirectorSpawnService.cs:106](../Assets/FPS/Features/AI/Runtime/DirectorSpawnService.cs:106) · [CODE ZombieFactory.cs:218](../Assets/FPS/Features/Characters/Enemies/Runtime/ZombieFactory.cs:218)

Ở campaign, kiểm tra anchor dùng đường nhìn vật lý từ người chơi. Phép kiểm frustum nằm ở nhánh ngoài campaign. Lần trước mô tả Factory dùng cả hai là chưa chính xác. [CODE DirectorSpawnService.cs:129](../Assets/FPS/Features/AI/Runtime/DirectorSpawnService.cs:129)

Nếu triển khai mục 10, đề xuất kiểm tra đường nhìn vật lý khi zombie thường tự chuyển từ Idle sang Chase ở đầu Factory. Giữ 20 m ở lượt thử đầu để đo hiệu quả riêng của vật chắn. Nếu vẫn thấy cự ly quá xa ở đường nhìn trống, mới cân nhắc giảm bán kính. Quyết định trước đó về spawn khuất và lệnh truy đuổi ở PEAK/Encounter tiếp tục áp dụng. [CODE ZombieFactory.cs:99](../Assets/FPS/Features/Characters/Enemies/Runtime/ZombieFactory.cs:99)

## Bằng chứng và cách chạy

- Unity Test Runner ghi 1/1 pass, 0 fail cho ObserveEarlyFactoryDetection. Test chạy nền với Play Unfocused. Save Gate trước và sau đều ghi isDirty=False, scene test tạm không được lưu. Một lượt batch trước đó trả thiếu vị trí thử quanh điểm đáp. Lượt kế tiếp dùng cùng fixture nhưng tìm vị trí thử trên NavMesh lân cận. [XML Unity Test Runner](Verification-Item10/PlayMode.xml) · [Log trích nguyên dòng](Verification-Item10/Factory-observations.log)
- Đã đọc tune-enemy-ai để kiểm trạng thái phát hiện độc lập với đường đi và đòn đánh. Đã đọc unity-skills và unity-test để kiểm trạng thái Editor, chạy đúng test Play Mode và xác minh XML. Đã đọc ponytail để dùng lại luồng Deploy và bảo toàn checkpoint của fixture. Codebase Memory khoanh đúng symbol, sau đó đối chiếu source working tree do dấu thời gian chỉ mục cũ.
- Phạm vi kiểm chứng là host solo và khởi đầu Factory. Lượt này thêm ca chẩn đoán Play Mode và báo cáo. Mọi chỉnh sửa gameplay cần một lượt thực thi riêng.

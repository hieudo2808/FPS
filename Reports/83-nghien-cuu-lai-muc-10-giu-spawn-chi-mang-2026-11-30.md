# Nghiên cứu lại mục 10 — giữ spawn chí mạng, sửa cảm giác phát hiện sớm

**Cập nhật 01/12/2026.** Play Mode xác nhận Chase ở 19 m sau vật chắn, còn giả thuyết NavMesh kéo zombie vào tầm chưa xuất hiện ở mẫu tại điểm đáp. Báo cáo kiểm chứng cũng đính chính nhánh kiểm tra frustum của Factory. [Kết quả Play Mode](84-kiem-chung-muc-10-factory-2026-12-01.md)

## Quyết định phạm vi

Giữ nguyên các điểm spawn khuất và các đợt PEAK/Encounter. Đây là ý đồ combat. Mục cần xem lại chỉ là ambient zombie thường ở đầu Factory trước khi cao trào bắt đầu.

## Cơ chế hiện tại tạo ra cảm giác người chơi phản hồi

Có ba lớp đang chồng lên nhau.

### 1. Target được chọn trước khi zombie thực sự phát hiện

EnemyAI.Update gọi FindPlayer khi target hiện tại không hợp lệ. FindPlayer chọn player hợp lệ gần nhất từ PlayerProfiler, không kiểm tra line of sight. Sau đó zombie vẫn có thể ở Idle.

Chuyển sang Chase xảy ra ở nhánh Idle khi khoảng cách Euclid không quá detectionRange, mặc định 20 m. Nhánh này không kiểm tra tường, camera của player hoặc hướng mặt zombie.

[CODE Assets/FPS/Features/Characters/Enemies/Runtime/EnemyAI.cs:312-350]  
[CODE Assets/FPS/Features/Characters/Enemies/Runtime/EnemyAI.cs:561-624]

Điều này giải thích cảm giác “nó biết mình ở đó” sau khi người chơi tiến gần một bức tường. Zombie không cần nhìn thấy player để chuyển sang Chase.

### 2. Khoảng cách 22 m là khoảng cách anchor, không phải luôn là khoảng cách cuối

Factory chapter root đặt spawnMinimumDistance = 22. DirectorSpawnService kiểm tra khoảng cách từ anchor tới player, rồi lấy vị trí NavMesh bằng NavMesh.SamplePosition với bán kính mẫu của service.

Sau khi nhận vị trí đó, ZombieFactory.SpawnZombie lại gọi TryGetNavMeshSpawnPosition, tiếp tục sample với bán kính 4 m. Vị trí cuối của zombie có thể gần player hơn vị trí anchor đã kiểm tra.

[CODE Assets/FPS/Features/AI/Runtime/DirectorSpawnService.cs:106-110]  
[CODE Assets/FPS/Features/AI/Runtime/DirectorSpawnService.cs:123-176]  
[CODE Assets/FPS/Features/Characters/Enemies/Runtime/ZombieFactory.cs:35-58]  
[CODE Assets/FPS/Features/Characters/Enemies/Runtime/ZombieFactory.cs:218-228]

Vì vậy anchor ở 22 m có thể tạo zombie thực tế ở sát hoặc dưới 20 m, tùy hình học NavMesh. Nếu player đang quay lưng và không có vật chắn, zombie có thể bắt đầu Chase gần như ngay sau khi sinh. Đây vẫn là spawn chí mạng hợp lệ, nhưng khoảng thời gian trước khi nó phát hiện ngắn hơn con số 22 m khiến người chơi kỳ vọng.

### 3. Spawn khuất không đồng nghĩa với zombie sẽ chờ người chơi nhìn thấy

DirectorSpawnService loại anchor nằm trong frustum hoặc có line of sight của player tại thời điểm chọn spawn. Điều đó bảo vệ việc spawn kín đáo.

Sau khi sinh, EnemyAI không dùng lại điều kiện frustum này. Nếu zombie thực tế nằm trong 20 m, ambient detection vẫn có thể chuyển sang Chase. Spawn khuất vì thế có thể dẫn tới “spawn kín nhưng đuổi ngay”.

[CODE Assets/FPS/Features/AI/Runtime/DirectorSpawnService.cs:166-169]  
[CODE Assets/FPS/Features/Characters/Enemies/Runtime/EnemyAI.cs:339-350]

## PEAK và Encounter không phải lỗi của feedback này

Khi Director ở PEAK hoặc campaign ở Encounter, ZombieFactory có thể gọi BeginDirectorPursuit. Lệnh này chuyển zombie thẳng sang Chase và bỏ qua detectionRange.

Đó là hành vi đúng của cao trào và giữ nguyên trong phạm vi mục 10 đã chốt.

[CODE Assets/FPS/Features/Characters/Enemies/Runtime/ZombieFactory.cs:99-117]  
[CODE Assets/FPS/Features/Characters/Enemies/Runtime/EnemyAI.cs:157-165]

## Kết luận về cảm giác người chơi

Feedback đầu trận có khả năng là tổ hợp sau.

1. Zombie được spawn ở anchor khuất, đúng thiết kế.
2. Vị trí cuối sau NavMesh sampling gần hơn 22 m, có thể lọt vùng 20 m.
3. FindPlayer đã có target dù chưa có tầm nhìn.
4. Idle → Chase chỉ kiểm khoảng cách, nên zombie đuổi xuyên tường hoặc khi player chưa nhìn thấy nó.

Không cần kết luận rằng Director vào PEAK sớm. Cũng không cần xóa spawn sau lưng.

## Hướng sửa phù hợp với spawn chí mạng

### Nên làm

Thêm một điều kiện perception cho lần chuyển đầu tiên từ Idle sang Chase của ambient zombie thường.

- Giữ chọn target riêng với phát hiện.
- Giữ spawn anchor khuất.
- Giữ zombie có thể xuất hiện sau lưng.
- Giữ PEAK/Encounter directed pursuit.
- Chỉ cho ambient zombie chuyển Idle → Chase khi có đường nhìn vật lý tới player hoặc một tín hiệu đánh thức được chấp nhận.
- Sau khi đã chuyển sang Chase, zombie vẫn được phép vòng qua góc và tiếp tục đuổi khi mất line of sight tạm thời.

Điều này giữ được cú spawn bất ngờ. Zombie sau lưng vẫn có thể đáng sợ khi có đường nhìn, nhưng không còn phản ứng xuyên tường ở đầu trận.

### Không nên làm ở bước này

- Không giảm toàn bộ detectionRange của prefab.
- Không đổi spawnMinimumDistance để né lỗi perception.
- Không thêm FOV của zombie ngay lập tức. Zombie spawn đang nhận Quaternion.identity ở các đường spawn smart, nên hướng mặt ban đầu chưa phải một tín hiệu authored ổn định.
- Không chặn BeginDirectorPursuit trong PEAK/Encounter.
- Không sửa FindPlayer để trả null khi không có line of sight. Target selection cần tiếp tục phục vụ co-op và scoring, còn perception mới quyết định Idle → Chase.

## Ca cần kiểm chứng trước khi code

Chỉ dùng zombie thường và không gọi BeginDirectorPursuit ở ca ambient.

| Ca | Mục đích |
| --- | --- |
| Anchor 22 m, vị trí cuối 22 m, không tường | Đo thời gian từ spawn tới Chase |
| Anchor 22 m, vị trí cuối dưới 20 m, không tường | Xác nhận NavMesh sampling có làm phát hiện ngay không |
| Vị trí cuối 19 m, có tường kín | Xác nhận ambient hiện tại Chase xuyên vật chắn |
| Vị trí cuối 19 m, spawn sau lưng, không tường | Xác nhận spawn chí mạng vẫn có thể gây Chase ngay |
| Vị trí cuối 21 m, có tường kín | Đối chứng ngưỡng khoảng cách |
| PEAK/Encounter, 30–70 m | Đối chứng directed pursuit, giữ nguyên hành vi |

Mỗi ca ghi spawn anchor, spawn position sau sample, khoảng cách thực, phase, target ID, state trước/sau, line of sight và có gọi BeginDirectorPursuit hay không.

## Trạng thái kết luận

- Đã xác nhận bằng code: ambient detection không có line of sight; Factory anchor tối thiểu 22 m; vị trí cuối còn qua một lần sample 4 m; PEAK/Encounter có directed pursuit.
- Khả năng cao giải thích feedback: spawn khuất được đặt gần hơn anchor, rồi ambient detection kích hoạt khi player chưa nhìn thấy zombie.
- Giữ nguyên theo ý đồ: spawn chí mạng, spawn sau lưng, PEAK và Encounter.
- Chưa sửa code: cần đo vị trí cuối và state transition trên runtime trước khi thêm line-of-sight gate.


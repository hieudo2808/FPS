# Cutscene Factory trên Unity Timeline

## Báo cáo thay đổi

| Phần | Đã bỏ khỏi luồng Factory | Đã thêm |
| --- | --- | --- |
| Góc máy | Các nhánh C# chọn góc theo giây và lệnh đặt trực tiếp vị trí, góc xoay của `InsertionCamera`. | `FactoryInsertion.playable` dài 28 giây với bốn clip trên Cinemachine Track. Các điểm cắt ở 5,5 / 8,2 / 21,2 giây. `CinemachineBrain` điều khiển `InsertionCamera` với FOV 48°. |
| Đường bay | Nội suy vị trí và góc xoay trong `SetFlight` cùng phép tính lơ lửng mỗi khung hình. | Keyframe đường vào, lơ lửng và bay đi trên Animation Track `Aircraft Flight`. Transform cha dịch cả thân và neo dây theo đội hình. |
| Cửa và tiếng cửa | Gọi `SampleAnimation()` cho cửa mỗi khung hình và khai báo riêng hai mốc tiếng cửa trong C#. | Animation Track `Cabin Door` dùng lại clip mở và đóng hiện có. `GameAudio` đọc thời điểm bắt đầu của hai clip. |
| Kết thúc cảnh | Hằng `AuthoredDuration`, `DurationForParty()` và phép đổi tỷ lệ giữa thời gian cài đặt với thời gian cutscene. | Server lấy thời lượng Factory từ cùng Timeline với client. Client đánh giá Timeline theo đồng hồ server, cập nhật Brain cùng khung hình và giữ shot cuối đến khi nhận pha `Exploring`. |

C# vẫn xử lý đội hình, điểm bám và khung hình động, tay bám dây, mốc radio và phụ đề, âm thanh 3D, loading và bàn giao camera, AudioListener, input. Phần tích hợp vẫn thêm mã để đồng bộ trạng thái, dây và camera theo giờ server. Các mốc cần dùng khi tua được lấy mẫu từ Timeline và thời gian hiện tại. Đợt này không có hiệu ứng độc lập cần Signal Emitter / Receiver.

## Video solo trước bản sửa dây

[Phát video MP4](FactoryInsertionTimeline-2026-12-09/factory-loading-to-gameplay.mp4) · 1920 × 1080, 30 FPS, 33,23 giây, âm thanh stereo.

| Thời gian trong video | Hình ảnh |
| --- | --- |
| 00:00 | Màn hình tải sau khi bấm Deploy. |
| 00:02,5 | Vào cutscene Factory, có phụ đề và âm thanh lấy từ game. |
| 00:08,0 / 00:10,7 / 00:23,7 | Cắt sang cửa cabin, đội xuống dây và trực thăng rời sân. |
| 00:30,6 | Trả camera góc nhìn thứ nhất, súng và HUD. |

Đây là một lượt host solo trong Unity Play Mode, quay ngoài màn hình. Phần loading được rút từ khoảng 18,8 giây xuống 2,5 giây. Cutscene dài 28 giây, đến lúc tick server chuyển sang gameplay. Video phát với âm thanh GameAudio được căn theo đồng hồ pha. Đã giải mã lại cả hai luồng hình và tiếng và kiểm tra các mốc cắt. Lượt Play Mode dùng để quay đạt 1/1. [XML lượt quay](FactoryInsertionTimeline-2026-12-09/playback-render.xml)

### Sửa bản ghi pose equip 3P

Video đầu đặt khoảng cách cập nhật render thành 60 khung để giảm tải khi quay ngoài màn hình. Điều đó giữ lại hình tay ở pose bám dây trong một số khung, dù súng đã di chuyển. Trong Play Mode tại giây 11,32, khoảng 0,67 giây sau chạm đất, xương bàn tay phải cách điểm cầm súng khoảng 1,5 mm. Animator 3P của Clove ở cùng vị trí trong clip cho ra cùng pose tay và súng.

Bản quay lại cập nhật render mỗi khung. Kiểm tra lại khung 00:14,1 sau khi giải mã MP4 cho thấy tay đã hạ xuống cầm súng. Chỉ thay thiết lập của bộ quay thử trong bản sao Unity. [Ảnh hai lượt quay cùng mốc equip](FactoryInsertionTimeline-2026-12-09/equip-render-comparison.png)

### Dây xuyên qua nhân vật đầu tiên

Kiểm tra mesh dây và mesh Clove đã biến dạng theo xương trong bản sao `GameScene`. Ở giây 13,00 của cutscene solo, tương ứng 00:15,5 trong video, hai bề mặt giao nhau ở đầu và thân sau khi Clove đã bước tới điểm đứng. Cấu hình solo đặt điểm đứng trùng trục ngang của dây. Dây vẫn kéo dài xuống sân cho tới lúc thu. Các chấm hồng đánh dấu giao điểm 3D, chiếu từ hai góc. [Ảnh kiểm tra](FactoryInsertionTimeline-2026-12-09/rope-intersection-clove.jpg)

### Bản sửa dây cho đội 1 đến 4 người

- Tính vị trí trực thăng từ toàn bộ slot trong roster, kể cả slot đang mất kết nối. Hai dây vẫn treo thẳng và nằm về cùng một phía của toàn bộ điểm đứng. Nhân vật đáp cách trục dây 0,77 m rồi đi về mốc đứng có khoảng hở ngang tối thiểu 0,90 m so với hai neo dây tại vị trí lơ lửng.
- Khi rời cabin, giữ thân ở phía ngoài dây, đưa tay tới mặt gần của dây và thu mũi giày về sau khi đu. Camera giữ bốn shot và lịch 28 giây. Điểm đứng khi bàn giao lấy từ roster của server.
- Dùng mesh đã lấy mẫu theo xương để kiểm tra hai dây và đoạn dây ở cửa với 16 cấu hình. Mỗi cỡ đội từ 1 đến 4 dùng bốn lượt đổi vị trí để cả bốn nhân vật đều được kiểm tra ở từng slot. Lấy mẫu 30 Hz từ lúc rời cabin đến đầu đoạn sau chạm đất và 7,5 Hz ở các đoạn còn lại trong lúc dây thả. Các mẫu có giao điểm đều thuộc vùng găng và cổ tay trong lúc bám dây. Không ghi nhận giao điểm với đầu, thân, chân hoặc súng. [Kết quả kiểm tra mesh](FactoryInsertionTimeline-2026-12-09/rope-clearance-mesh.csv)

- Bộ Edit Mode về insertion đạt **18/18**, gồm đường đi tới từng mốc đứng, khoảng hở với cả hai dây và thời điểm thu dây. [XML Edit Mode](FactoryInsertionTimeline-2026-12-09/rope-clearance-editmode.xml)
- Bản Development client build thành công với 0 lỗi. Bài Play Mode host và client đạt **1/1**. Cả hai máy trả camera về nhân vật với Vandal, host chuyển pha ở 28,053 giây. Save Gate đạt trước và sau. [XML host/client](FactoryInsertionTimeline-2026-12-09/rope-clearance-host-client.xml)
- Bản quay đội 4 dài **33 giây**, 1080p ở 30 FPS, có âm thanh stereo. Cutscene bắt đầu ở 00:02,5, thấy cả đội đã xuống sân từ khoảng 00:19 và trả gameplay ở 00:30,57. Lượt quay chạy trong Play Mode với một host và ba thành viên bổ sung vào roster của lượt kiểm tra. Đoạn loading đã được rút còn 2,5 giây. [Video đội 4](FactoryInsertionTimeline-2026-12-09/factory-team-4.mp4) · [XML lượt quay](FactoryInsertionTimeline-2026-12-09/factory-team-4-playmode.xml)

### Dọn cutscene cũ

Đã xóa ba Timeline `Insertion`, `ExtractionApproach` và `ExtractionOutro`, ba clip đường bay đi kèm, rig Extraction và đối tượng diễn viên dự phòng. Gỡ component `ColdLedgerHelicopterRig` đã tắt khỏi trực thăng Factory và xóa script sau khi xác nhận hết nơi dùng. `ColdLedgerCinematicController` còn nhiệm vụ khóa input theo pha `Insertion`. Timeline `FactoryInsertion` vẫn dài 28 giây.

Unity lưu scene qua Save Gate. Đối chiếu bản scene trước và sau cho thấy 29 bản ghi bị gỡ, ba bản ghi liên quan được cập nhật và toàn bộ binding Factory được giữ. Quét GUID xác nhận các asset cũ hết tham chiếu. Development client build thành công với 0 lỗi. Edit Mode đạt 18/18 và Play Mode đạt 3/3, gồm host solo, host/client và kết nối lại giữa cảnh. [Edit Mode](FactoryInsertionTimeline-2026-12-09/legacy-cleanup-editmode.xml) · [Play Mode](FactoryInsertionTimeline-2026-12-09/legacy-cleanup-playmode.xml)

## Cách chỉnh

Trong `GameScene`, chọn `Factory Insertion Timeline` rồi mở **Window > Sequencing > Timeline**. Track `Factory Cameras` giữ bốn góc `Approach`, `Cabin Door`, `Squad Descent` và `Departure`. Có thể kéo biên clip để chỉnh điểm cắt và di chuyển từng `CinemachineCamera` con trong `Factory Shot Anchors`. FOV mặc định là 48°. Đường bay nằm trên `Aircraft Flight`, cửa nằm trên `Cabin Door`. Khi đổi mốc hai clip cửa, `GameAudio` lấy giờ bắt đầu mới từ chính clip.

Scene Editor cho xem góc máy, đường bay và cửa. Bố cục theo đội hình, tay bám dây, radio và chuyển quyền điều khiển cần chạy Play Mode. Server đọc thời lượng từ cùng Timeline asset với máy phát cảnh. Nếu client tới cuối Timeline trước khi nhận `Exploring`, camera giữ shot cuối.

## Đối chiếu trước và sau

- Bản chuẩn lấy từ `GameScene` trên đĩa trước khi sửa, gồm các thay đổi scene có sẵn trong working tree. Dùng bản sao Unity cấu hình riêng để chạy Save Gate, ghi số đo và render ở chế độ nền.
- Lấy 20.172 mẫu ở 60 Hz cho mỗi lượt so. Có bốn cỡ đội và ba trường hợp mốc radio: 3,9 s, 12 s và chưa có mốc. Ở đợt camera và đợt Animation Track, sai lệch camera lớn nhất khoảng **0,093 mm và 0,015°**, FOV luôn 48°. Đường bay lệch tối đa khoảng **0,101 mm**. Các điểm cắt trùng ở 5,5 s, 8,2 s và 21,2 s theo mẫu 60 Hz.
- Render 184 cặp ảnh 1080p/4K mỗi đợt. Đã xem cạnh nhau các khung ngay sát điểm cắt, góc đội xuống dây và góc rời sân. So sánh ảnh dùng cùng đội hình và thời điểm. Ảnh render Edit Mode dùng để đối chiếu hình ảnh. Ảnh bàn giao 1080p/4K lấy từ camera người chơi trong Play Mode.
- Đã thử dời một góc máy 1 m, lùi điểm cắt và dời clip mở cửa trong preview scene. Camera và cửa đổi ở các mốc thử như mong đợi. Các mốc gốc được giữ trong asset bàn giao.

## Kiểm chứng cuối

- Unity 6000.5.6f1 build Development peer thành công, 0 lỗi build. Edit Mode đạt **38/38** trong các bộ insertion, radio, loading và âm thanh. [XML](FactoryInsertionTimeline-2026-12-09/release-editmode.xml)
- Play Mode Factory đạt **3/3** gồm host đơn, host và client, cùng trường hợp client kết nối lại sau giây 6. Ba lượt server bàn giao lần lượt ở 28,065 s, 28,096 s và 28,098 s theo tick hiện có. Client kết nối lại giữ đúng slot và mốc bắt đầu pha. [XML](FactoryInsertionTimeline-2026-12-09/release-playmode.xml)
- Deploy đạt **2/2** gồm solo và co-op. Overlay mở trước khi tải scene một khung. Client qua `LoadingScene` → `WaitingForSquad` → `Hidden`. [Solo](FactoryInsertionTimeline-2026-12-09/final-loading-solo.xml) · [Co-op](FactoryInsertionTimeline-2026-12-09/final-loading-coop.xml)
- Ảnh gameplay 1080p/4K được lấy từ Play Mode trước và sau với cùng đội hai người. Bản chuẩn khôi phục từ bản vá camera có cùng SHA-256 nội dung scene sau chuẩn hoá xuống dòng. [Ảnh đối chiếu cutscene](FactoryInsertionTimeline-2026-12-09/timeline-comparison.jpg) · [Ảnh đối chiếu lúc bàn giao](FactoryInsertionTimeline-2026-12-09/gameplay-comparison.jpg)
- Save Gate chạy thành công trước và sau trên bản sao kiểm chứng. Ảnh được render ngoài màn hình và kiểm tra mạng chạy trên loopback với Development client. Bằng chứng radio xác nhận phụ đề xuất hiện trong pha và mốc âm thanh được kiểm bằng test đồng hồ. Video lượt quay có tín hiệu stereo được kiểm tra bằng bộ giải mã. Chưa có lượt nghe và đối chiếu âm lượng thủ công.

## Bằng chứng

- [Chênh lệch camera](FactoryInsertionTimeline-2026-12-09/camera-comparison.txt) · [Chênh lệch sau đợt Animation Track](FactoryInsertionTimeline-2026-12-09/timeline-comparison.txt) · [Ảnh so camera](FactoryInsertionTimeline-2026-12-09/camera-comparison.jpg)
- [Ảnh bản chuẩn](FactoryInsertionTimeline-2026-12-09/baseline/) · [Ảnh sau chuyển camera](FactoryInsertionTimeline-2026-12-09/camera/) · [Ảnh sau chuyển Animation Track](FactoryInsertionTimeline-2026-12-09/timeline/)
- [Bản vá camera](FactoryInsertionTimeline-2026-12-09/01-camera.patch) · [Bản vá Animation Track](FactoryInsertionTimeline-2026-12-09/02-animation.patch)

## Quy tắc áp dụng

- Universal Dev Kit và OpenSpec cho thiết kế đã chốt và thứ tự mở từng đợt.
- Unity Skills, Cinemachine và Timeline cho authoring. Editor của bản sao chạy nền, dùng Save Gate để lưu scene và asset.
- QA của dự án cho đối chiếu 1080p/4K, Edit Mode, host/client và kết nối lại. Các fixture cũ được cập nhật để kiểm tra `LoadingScreen` đang dùng và asset vũ khí đã trang bị thay vì tên hiển thị cũ.


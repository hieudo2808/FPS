# Giữ F ngoài vùng chuẩn bị: server từ chối và nói lý do

Ngày 05/12/2026. Đây là việc tiếp theo của mục #6 vòng 1 và D3-01 trong [QA-Audit-Toan-Dien-2026-12-04.md](QA-Audit-Toan-Dien-2026-12-04.md). Task UDK là `prep-area-hold-feedback`. Spec và mockup được người dùng duyệt (mã 24892C) trước khi sửa code.

## Vấn đề cũ

[CODE] Ba mục tiêu mở encounter là `FactoryRoute`, `AsylumLift` và `LabTransmit`. Khi người chơi giữ F đủ thời gian mà chân đứng ngoài `preparationArea` của chương, `UpdateHolds` chỉ xóa hold. Server không gửi phản hồi và không bắt nhả phím. Client vẫn gửi heartbeat, server mở hold mới, và vòng giữ lặp lại mà người chơi không biết vì sao.

[PLAYTEST] Lượt chụp "trước" trên code cũ, ở thang máy B2 của Asylum, đứng ngoài vùng:

```text
host 1080p press: no message after 2.01s
host after 4.5s held outside: message='', server hold open=True
host 4K press: no message after 1.04s
```

Phần softlock của D3-01 là radio Factory nằm xa box 8,9 m. Phần này đã được commit `d183ac89` ("Move Factory preparation area to the wall-mounted radio") sửa trước task này. [SCENE] Đọc qua Unity-Skills, `FactoryPreparation` hiện có kích thước 18×4×18 và tâm ở (124; 1,5; 102,2), nên ở Factory hiếm khi đứng trong tầm radio mà vẫn ngoài box. Task này lo phần còn lại: khi người chơi đứng sai chỗ, server phải nói rõ lý do.

## Thay đổi

Server quyết định, client chỉ hiển thị.

- [CODE] [CampaignTypes.cs:28](../Assets/FPS/Features/Missions/Runtime/CampaignTypes.cs:28) thêm `CampaignResult.OutsidePreparation` vào cuối enum, giá trị byte 13. Các giá trị cũ giữ nguyên số nên định dạng RPC của chúng không đổi. Luật thuần nằm ở `CampaignRules.CheckPreparationPosition` ([CampaignTypes.cs:287](../Assets/FPS/Features/Missions/Runtime/CampaignTypes.cs:287)). Luật trả `OutsidePreparation` khi mục tiêu là encounter và người giữ đứng ngoài vùng; mọi trường hợp khác trả `Accepted`.
- [CODE] [CampaignMissionController.cs:682](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs:682): `HoldRpc` kiểm luật ngay ở heartbeat đầu, sau bước kiểm tầm với. Nếu bị từ chối, `RefusePreparation` ([dòng 690](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs:690)) làm ba việc: xóa hold, thêm client vào `releaseRequired`, và gửi kết quả qua đường `ObjectiveFeedback` → `ObjectiveFeedbackRpc` sẵn có. Chỗ xóa im lặng trong `UpdateHolds` ([dòng 717](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs:717)) vẫn kiểm lại lúc hoàn tất, phòng khi người chơi bước ra giữa chừng. Bây giờ nó cũng gọi `RefusePreparation` thay vì chỉ xóa.
- [CODE] [CampaignHUD.cs:344](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.cs:344): HUD xử lý `OutsidePreparation` giống `WrongAnswer`. Vòng giữ bị hủy và phải nhả phím mới giữ lại được. Toast hiện một dòng trong ô `Feedback` sẵn có, cùng vị trí, font, cỡ chữ và thời gian 4 giây. Chuỗi do helper tĩnh `OutsidePreparationMessage` tạo ([dòng 349](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.cs:349)):
  `Not in the preparation area. <color=#E9A64C>Step in, then hold again.</color>`
  Câu hành động lấy màu `SelectedUiTheme.Current.Accent` (cam). Câu lý do giữ màu trắng như mọi thông báo khác.
- Chỉ người giữ nhận toast. `ObjectiveFeedbackRpc` chỉ gửi kết quả không phải `Accepted` tới client đích, giống mọi lần từ chối khác.
- Không thêm phần tử HUD mới và không dùng chữ world-space. Prompt, scene, prefab, vùng, tầm với, cổng squad, Tank, vũ khí, âm thanh, AI và save đều không đổi.

## Kiểm chứng

### Edit Mode

- [CODE] `FPS.Tests.CampaignPreparationHoldTests` qua **6/6** ([CampaignPreparationHoldTests.cs](../Assets/Tests/CampaignRadio/Editor/CampaignPreparationHoldTests.cs)). Các test kiểm:
  - ba encounter bị từ chối khi đứng ngoài vùng và được nhận khi đứng trong;
  - mọi mục tiêu khác không bị vùng ảnh hưởng;
  - số byte của `Interrupted` (10), `AmmoUnavailable` (11), `MissingSelection` (12) và `OutsidePreparation` (13);
  - chuỗi thông báo chính xác, có đúng một span màu, và span đó dùng màu accent của theme.
- [CODE] `FPS.Tests.CampaignEncounterReachTests` qua **3/3**.
- [CODE] Toàn bộ Edit Mode (job `7aa49c2b`): **810/817 qua, 2 lỗi, 5 bỏ qua**. Hai lỗi đều ngoài phạm vi task:
  - `AudioContentTests.EveryEventHasClipsAndEveryClipFolderHasASourceNote` lỗi vì `Weapons/SOURCE.md` đang bị xóa trong working tree chưa commit của một phiên khác ở checkout chính.
  - `SkillDocumentationConsistencyTests.RootSkillDoc_ShouldStayWithinByteBudget` lỗi trong package Unity-Skills: file SKILL.md là 8277 byte, vượt ngân sách 8192.

### Play Mode host và client

[PLAYTEST] Test `CampaignPreparationHoldHostClientTests.HostAndClientAreToldToStepIntoThePreparationArea` ([file](../Assets/Tests/CampaignRadio/PlayMode/CampaignPreparationHoldHostClientTests.cs:49)) qua **1/1** trên code đã commit (`3edab4d6`).

- **Cách chạy.** Host là Editor; client là peer build `Builds/CampaignPeer/FPS.exe`, build bằng `Tools/FPS/Campaign/Build Peer Client` với 0 lỗi và 23 cảnh báo. Test mở khóa `AsylumLift` bằng reflection.
- **Chọn chỗ đứng.** Test chọn chỗ đứng bằng raycast xuống sàn thật. Mỗi chỗ phải nằm trong tầm với panel thang máy, có đường nhìn thông, và cách mặt box ít nhất 0,3 m (ra ngoài hoặc vào trong).

```text
feet rest 0.080 m above the floor collider; AsylumPreparation bottom y=-3.800
13 outside and 38 inside spots in reach of AsylumLift; inside feet y=-3.757; outside feet y=-3.757
host 1080p press: message after 0.00s = 'Not in the preparation area. <color=#E9A64C>Step in, then hold again.</color>'
host after 4.5s held outside: message='Not in the preparation area. Step in, then hold again.', server hold open=False, completed=False
host 4K press: message after 0.00s = 'Not in the preparation area. <color=#E9A64C>Step in, then hold again.</color>'
client command: look 143.0841 -3.756843 238.3127
client command: key F 1
client command: hold 14 0 0 5.5
client message='Not in the preparation area. Step in, then hold again.', completed=False
client held F 5.5s outside: release required in 39/39 samples, server hold open in 0; toast cleared after 4.1s with F still down; completed=False
server sees the client at (145.10, -3.76, 240.13), inside=True, in reach=True
client command: hold 14 0 0 5.0
client inside: completed=True, phase=Preparing
```

Kết luận từ log:

- Khi đứng ngoài vùng, cả host lẫn client đều thấy lý do ngay ở heartbeat đầu.
- Server không mở lại hold suốt thời gian F còn giữ. Toast tự tắt sau khoảng 4 giây và không hiện lại, vì server bỏ qua heartbeat cho tới khi client nhả phím.
- Khi bước vào trong vùng, client hoàn tất mục tiêu và phase chuyển sang `Preparing`.

### Ảnh Game view

| | 1920×1080 | 3840×2160 |
|---|---|---|
| Trước (host) | [before-host-1080p.png](PrepAreaHold-2026-12-05-before-host-1080p.png) – không có thông báo | [before-host-2160p.png](PrepAreaHold-2026-12-05-before-host-2160p.png) – không có thông báo |
| Sau (host) | [after-host-1080p.png](PrepAreaHold-2026-12-05-after-host-1080p.png) | [after-host-2160p.png](PrepAreaHold-2026-12-05-after-host-2160p.png) |
| Sau (client, ảnh peer tự chụp) | [after-client-1080p.png](PrepAreaHold-2026-12-05-after-client-1080p.png) | không chụp |

[PLAYTEST] Ở cả 1080p và 4K, toast nằm đúng chỗ của các thông báo khác. Câu "Step in, then hold again." có màu cam, câu lý do màu trắng. Chữ cỡ 24 px ở 1080p, trên mức sàn 18 px cho PC của game-ui-ux, và được canvas scale lên ở 4K.

### Save Gate

[SCENE] Trước mỗi lượt chạy đều gọi File/Save Project. `scene_get_info` trả `isDirty=false` trong suốt phiên và ở cuối phiên.

## Khác với spec đã duyệt

- **Client không chỉ dùng lệnh probe `hold 14 0 0 <s>`.** Test còn dùng `look` để nhìn xuống sàn và `key F 1/0` để giữ phím F ảo.
  - Lý do giữ F ảo: HUD của client gửi `RequestAid(0,false,false)` mỗi khi không có phím Interact nào được giữ ([CampaignHUD.cs:419](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.cs:419)). Nếu chỉ dùng probe, tín hiệu này xóa `releaseRequired` của server giữa chừng (6/37 mẫu trong lượt thử).
  - Lý do nhìn xuống sàn: nếu nhìn vào cửa thang máy, phím F thật kích hoạt `CampaignDoor`, và toast "Call the B2 freight lift" đè lên lý do.
  - Kết quả vẫn đúng như spec: client thấy thông báo, mục tiêu chưa hoàn tất, và giữ trong vùng thì hoàn tất. Test chặt hơn spec ở chỗ còn kiểm server không mở lại hold khi F vẫn giữ.
- **Client chỉ có ảnh 1080p "sau"**, không có ảnh 4K và không có ảnh "trước". AGENTS.md yêu cầu ảnh trước/sau ở 1080p và 4K; host đủ cả bốn ảnh.

## Rủi ro và việc chưa kiểm

- [INFERENCE] **Box Asylum gần sát sàn.** Đáy box là y = -3,800, còn chân người chơi đứng ở y = -3,757, nên chỉ còn 4,3 cm. Nếu chân tụt xuống thêm (sàn lệch, dốc, hoặc skin width đổi), người chơi đứng đúng chỗ vẫn bị coi là ngoài vùng. Khi đó ít nhất họ sẽ thấy lý do thay vì kẹt im lặng. `CampaignEncounterReachTests` chưa kiểm độ cao sàn đứng được so với box.
- [SCENE] **Chưa có dấu hiệu vùng.** Không box chuẩn bị nào có dấu trên sàn trước phase `Preparing`. Câu "Not in the preparation area" nhắc tên vùng, nhưng người chơi chưa thấy được vùng đó ở đâu.
- [INFERENCE] **Client gian lận hoặc probe.** Một client gửi `held=false` rồi `held=true` liên tục sẽ nhận một RPC từ chối mỗi heartbeat (khoảng 4–5 lần/giây). Mức tải này nhỏ và chỉ tới chính client đó.
- **Chưa kiểm:**
  - Chưa có người thật playtest bằng phím F thật khi nhắm vào panel thang máy.
  - Factory và Lab chưa chạy Play Mode. Luật dùng chung nên đã được Edit Mode phủ, nhưng chưa có lượt chạy thật ở hai chương này.
  - Chưa kiểm với gamepad.

## Quy tắc đã áp dụng

- **AGENTS.md:**
  - Server quyết định, client chỉ hiển thị. Đã test cả host và client.
  - Đã chụp ảnh trước/sau ở 1080p và 4K.
  - Màu: trắng cho thông tin, cam cho hành động.
  - Dùng lại ô toast sẵn có và không dùng chữ world-space.
  - Save Gate.
  - Báo cáo viết bằng tiếng Việt, có nhãn bằng chứng.
- **Universal Dev Kit:** Fast Track; duyệt spec, gameplay flow và mockup trước khi sửa; commit từng file theo tên.
- **game-ui-ux:** HUD cập nhật theo sự kiện từ RPC, không polling. Chữ 24 px ở 1080p, trên mức sàn 18 px cho PC. Đã kiểm ở hai độ phân giải.
- **Skill chưa đọc:** `unity-mcp-ui-layout` không mở vì task không dựng layout mới. `netcode-programmer` đang bị tắt nên không đọc được.

## Đề xuất tiếp theo

1. Thêm dấu sàn cho ba vùng chuẩn bị, hiện trước phase `Preparing`. Việc này cần mockup và asset có sẵn; không tự dựng geometry.
2. Hạ đáy box `AsylumPreparation` khoảng 0,3 m, và thêm vào `CampaignEncounterReachTests` một kiểm tra sàn đứng được phải nằm trong box.
3. Một người thật chơi host và client từ Factory tới Route, rồi tới thang máy Asylum, để xác nhận G4/D3-01.

## Commit

Code: `63281d51`. Test Play Mode và harness: `f2d131ec` tới `3edab4d6`. Báo cáo và ảnh nằm trong commit kèm theo báo cáo này.

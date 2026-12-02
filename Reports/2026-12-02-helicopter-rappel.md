# Sửa cảnh đu dây trực thăng ở Factory

## Thay đổi

- [SCENE] `GameScene` có hai điểm neo và bốn vị trí đáp trên cùng mặt sân. Mỗi dây rủ dọc dưới điểm neo. Tâm hai bàn tay giữ cùng tọa độ ngang với dây khi nhân vật đang xuống. [CODE Assets/FPS/Features/Missions/Runtime/HelicopterInsertionRappel.cs:241]
- Nhân vật nhả dây khi chạm đất, lấy mẫu clip rút súng hiện có từ mốc chạm đất và bước xen kẽ hai chân khi sang vị trí gameplay. Người đáp trước bước ra khỏi vị trí đáp chung để người tiếp theo xuống. [CODE Assets/FPS/Features/Missions/Runtime/HelicopterRappellerPose.cs:47] [CODE Assets/FPS/Features/Missions/Runtime/HelicopterRappellerPose.cs:106]
- Dây thu ngay theo mốc đáp cuối của đội. Trực thăng bắt đầu bay lúc thu xong, giữ vận tốc theo một đường thẳng và chuyển cam sau đoạn bay ngắn. Camera và gameplay cùng lấy mốc kết thúc từ lịch bên server. Khi client nhận phase chậm, cảnh vẫn chạy cho tới khi nhận phase mới để tránh hụt camera. [CODE Assets/FPS/Features/Missions/Runtime/HelicopterInsertionRappel.cs:182] [CODE Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs:359]
- [INFERENCE] Mốc thu dây dựa theo các slot đã xếp từ đầu. Rớt kết nối giữa cảnh có thể để trống một lượt, đổi lại máy bay, camera và người còn kết nối giữ nguyên thời điểm đã thấy. Test Edit Mode kiểm tra lấy mẫu lại với một slot mất kết nối.

## Kiểm chứng

Log đối chiếu trước khi sửa và Edit Mode trên cảnh thật:

```text
The rope aims at the arrival instead of its vertical projection.
Rope retrieval starts at a fixed time instead of the final touchdown.
The existing equip clip remains at frame zero for 0.45 seconds after touchdown.
Departure is a separate eased flight to an endpoint instead of continuous motion through the cut.
The known insertion source defects are absent.
Unity refresh completed with no C# compiler errors.
Test run completed: 6/6 passed.
Save Gate passed. All loaded scenes are clean.
```

Bản Development client mới build thành công với 0 lỗi. Play Mode chạy 2/2 bài, gồm host solo và host có client Development kết nối thật. Bài kiểm tra xác nhận phụ đề briefing xuất hiện, camera cinematic chạy trong phase Insertion và camera nhân vật hoạt động sau khi chuyển Exploring.

```text
[Helicopter test] Factory host (2): insertion ended at 15.647 s (scheduled 15.600 s), departure traveled 31.0 m and the gameplay camera resumed.
[Helicopter test] Factory client switched from the cinematic camera to its player camera after receiving Exploring.
[Helicopter test] Factory host (1): insertion ended at 14.922 s (scheduled 14.900 s), departure traveled 31.0 m and the gameplay camera resumed.
Test run completed: 2/2 passed.
[Helicopter test] Restored original Game View Play Mode settings.
```

[PLAYTEST screenshot] Ba khung hình 1280 × 720 từ camera cutscene cho thấy dây thẳng dưới thân máy bay, hai nhân vật đã chạm đất trong lúc đoạn dây ngắn dần, và trực thăng đã rời sân khi dây thu hết. Một lần chụp trước đó phát hiện model súng gameplay lộ trong shot. Cutscene giờ ẩn các renderer đó sau bước cập nhật của SurvivalPresentation, và khung hình chụp lại không còn súng lơ lửng. [CODE Assets/FPS/Features/Missions/Runtime/HelicopterInsertionRappel.cs:138]

## Hướng dẫn đã áp dụng

- `universal-dev-kit`: đặc tả và bộ kiểm tra trong hồ sơ task, lấy baseline trước khi sửa, chỉ sửa sau khi đã có xác nhận.
- `unity-csharp-scripting`: lấy mẫu bằng giờ của phase thay vì tích lũy trạng thái theo từng frame, dùng API riêng của Unity để kiểm chứng.
- `unity-animation`: giữ chuyển động gốc do script điều khiển và lấy mẫu clip đã có trên rig, sau đó ghép phần chân khi bước.
- `unity-skills` và `unity-test`: dùng API chạy nền, chạy Save Gate, đợi từng job kiểm thử trước khi bắt đầu job tiếp theo.

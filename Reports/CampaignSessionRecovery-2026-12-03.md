# Kiểm chứng sửa lỗi xác thực và khôi phục campaign

Bản sửa nằm trong commit `bdc3cfb7`. Bộ test Edit Mode chạy trên Unity `6000.5.6f1`. Bản Windows kiểm thử Relay được build từ mã sửa trong worktree cô lập, với tên sản phẩm riêng cho dữ liệu lưu của harness.

## Callsign và xác thực Unity

- `[CODE NetworkGameManager.cs:218]` Game chọn profile Unity Authentication từ cấu hình đã lưu. Khi nâng cấp, game thử profile cũ nếu tên hợp lệ và SDK có token đã lưu. Nếu không tìm thấy token theo tên cũ, game dùng `default`. Đổi callsign sau khi đã lưu profile tiếp tục dùng cùng danh tính.
- Bản Windows mở phòng Relay với callsign `Đức Nguyễn`. Hai tiến trình client vào phòng thành công, lần lượt với `Anh!` và `Beta`. Harness đặt callsign qua PlayerPrefs và gọi các entry point Host và Join của game. [Host](E:/Unity/Project/FPS-Campaign-Recovery-Verify-12092836/RecoveryEvidence/first-host-player.log:669) · [Client A](E:/Unity/Project/FPS-Campaign-Recovery-Verify-12092836/RecoveryEvidence/first-a-player.log:478) · [Client B](E:/Unity/Project/FPS-Campaign-Recovery-Verify-12092836/RecoveryEvidence/first-b-player.log:478)

## Resume khi tệp checkpoint hỏng

- Bản Windows trước sửa ghi `RAM-after=null` sau khi đọc cả hai tệp hỏng. Phép thử đó truyền biến đang giữ checkpoint vào tham số `out`. [Log bản trước sửa](C:/Users/hieud/AppData/Local/Temp/outbreak-native-audit-g5khzpes/registered-audit.log:899)
- `[CODE CampaignSessionRecoveryTests.cs:38]` Test dùng thư mục tạm và API checkpoint thật. Tệp chính trả 35 HP. Khi tệp chính hỏng, `.previous` trả 70 HP. Khi cả hai tệp hỏng, API trả `false`, candidate rỗng và có thông báo lỗi. [Test checkpoint](E:/Unity/Project/FPS/Assets/Tests/CampaignRadio/Editor/CampaignSessionRecoveryTests.cs:38)
- `[CODE CampaignMissionController.cs:860]` `RetryRpc` đọc checkpoint vào biến cục bộ. Khi đọc thất bại, RPC báo lỗi và kết thúc trước khi cập nhật checkpoint đang hoạt động. Nhánh Retry trong phiên đọc checkpoint đang giữ ở RAM. Lượt Relay chưa chạy tới thao tác Retry sau khi cả đội gục. [Luồng Retry](E:/Unity/Project/FPS/Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs:860)

## Snapshot khi đảo thứ tự vào phòng

- `[CODE CampaignSessionRecoveryTests.cs:98]` Test ghi A với ID 2, 27 HP, 5 viên và 1 medkit. B có ID 3, 82 HP, 19 viên và 2 medkit. Registry phòng mới cấp ID 2 cho B và ID 3 cho A. Sau khi tra theo Unity player ID đã xác minh, cả hai nhận đúng HP, đạn và medkit với ID mới. Test cũng kiểm tra khách thiếu snapshot và từ chối hai bản ghi dùng chung ID chủ sở hữu. [Test đảo thứ tự](E:/Unity/Project/FPS/Assets/Tests/CampaignRadio/Editor/CampaignSessionRecoveryTests.cs:98)
- `[CODE CampaignSessionRecoveryTests.cs:70]` Test migration v1–v4 giữ tiến độ objective và vật tư đã nhận. Snapshot cá nhân cũ không có danh tính xác minh được. Game áp dụng loadout mặc định khi Resume save cũ. Test xác nhận migration và tệp gốc, còn áp dụng loadout cần kiểm chứng trong trận. [Test migration](E:/Unity/Project/FPS/Assets/Tests/CampaignRadio/Editor/CampaignSessionRecoveryTests.cs:70) · [Luồng Resume](E:/Unity/Project/FPS/Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs:917)

## Kiểm thử và điều kiện đóng task

Trích output của bộ test có Save Gate trước và sau.

```text
Save Gate before: [{"name": "GameScene", "path": "Assets/FPS/Scenes/GameScene.unity", "isLoaded": true, "isDirty": false, "isActive": true, "rootCount": 12}]
Unity job 627de5e1: FPS.Tests.CampaignRadio.Editor.CampaignSessionRecoveryTests
{"success": true, "jobId": "627de5e1", "status": "completed", "totalTests": 14, "passedTests": 14, "failedTests": 0, "skippedTests": 0, "inconclusiveTests": 0, "otherTests": 0, "failedTestNames": [], "failedTestDetails": [], "elapsedSeconds": 28, "resultSummary": "Test run completed: 14/14 passed.", "error": null}
Save Gate after: [{"name": "GameScene", "path": "Assets/FPS/Scenes/GameScene.unity", "isLoaded": true, "isDirty": false, "isActive": true, "rootCount": 12}]
```

Build Windows trả `Success`. Trong cả hai lượt chạy, ba tiến trình vào phòng, host đi vào nhánh xử lý lỗi đồng bộ scene và harness hết thời gian đợi phase `Exploring`. `[INFERENCE]` Harness gọi `StartMatchAsync` ngay sau khi số kết nối đạt ba, nên có thể một client đang đồng bộ lobby tại thời điểm Deploy. Log chưa đủ để kết luận nguyên nhân. [Log build](E:/Unity/Project/FPS-Campaign-Recovery-Verify-12092836/RecoveryEvidence/build2.log:28951) · [Log lỗi đồng bộ](E:/Unity/Project/FPS-Campaign-Recovery-Verify-12092836/RecoveryEvidence/first-host-player.log:1121) · [Log lượt chạy lại](C:/Users/hieud/AppData/Local/Temp/fps-campaign-recovery-relay-627de5e1/first-host-player.log:2565)

Các mục 3.2 và 3.3 còn mở. Cần bằng chứng chạy qua phòng Relay thứ hai, xác nhận quyền cập nhật thuộc tính người chơi MPS, reconnect trong cùng phòng, Retry sau Resume lỗi và Resume save cũ trong trận. [Checklist UDK](E:/Unity/Project/FPS/openspec/changes/campaign-session-recovery/tasks.md:18)

## Hướng dẫn đã áp dụng

- `universal-dev-kit` yêu cầu chạy check trên phạm vi đã duyệt, commit đúng tệp của task và giữ các mục thiếu bằng chứng ở trạng thái mở.
- `unity-csharp-scripting` và `unity-engine-specialist` hướng dẫn dùng API Unity theo vòng đời hiện có và xác nhận các assembly đã được biên dịch trước khi chạy test.
- `netcode-programmer` yêu cầu host quyết định quyền sở hữu trạng thái và kiểm chứng luồng với client.
- `save-systems` hướng dẫn dùng phiên bản schema, ghi an toàn và đọc bản dự phòng.
- `game-qa-tester` hướng dẫn kiểm chứng dữ liệu lỗi, save phiên bản cũ và ca hai người đảo thứ tự bằng kết quả Test Runner.
- `grilling` hướng dẫn làm rõ cách xử lý save cũ và danh tính qua các phòng trong đặc tả đã duyệt.

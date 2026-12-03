# Kiểm chứng sửa lỗi xác thực và khôi phục campaign

Bản sửa nằm trong các commit `bdc3cfb7` và `978c4554`. Bộ test Edit Mode chạy trên Unity `6000.5.6f1`. Bản Windows kiểm thử Relay được build từ bản sao project cô lập với tên sản phẩm riêng cho dữ liệu lưu.

## Callsign và xác thực Unity

- `[CODE NetworkGameManager.cs:218]` Game chọn profile Unity Authentication từ cấu hình đã lưu. Khi nâng cấp, game thử profile cũ nếu tên hợp lệ và SDK có token đã lưu. Nếu không tìm thấy token theo tên cũ, game dùng `default`. Đổi callsign sau khi đã lưu profile tiếp tục dùng cùng danh tính.
- Bản Windows mở phòng Relay với callsign `Đức Nguyễn`. Hai tiến trình client vào phòng thành công với `Anh!` và `Beta`. Harness đặt callsign qua PlayerPrefs, gọi các entry point Host và Join của game, rồi Ready và Deploy qua WaitingRoomManager. Host thử chọn profile khi chưa có thiết lập lưu. Hai client dùng profile audit riêng để giữ hai danh tính khác nhau trên cùng máy. [Host](E:/Unity/Project/FPS-Campaign-Recovery-Audit-Temp-627de5e1/RecoveryEvidence/relay-final/first-host.log:1) · [Client A](E:/Unity/Project/FPS-Campaign-Recovery-Audit-Temp-627de5e1/RecoveryEvidence/relay-final/first-a.log:1) · [Client B](E:/Unity/Project/FPS-Campaign-Recovery-Audit-Temp-627de5e1/RecoveryEvidence/relay-final/first-b.log:1)

## Resume khi tệp checkpoint hỏng

- Bản Windows trước sửa ghi `RAM-after=null` sau khi đọc cả hai tệp hỏng. Phép thử đó truyền biến đang giữ checkpoint vào tham số `out`. [Log bản trước sửa](C:/Users/hieud/AppData/Local/Temp/outbreak-native-audit-g5khzpes/registered-audit.log:899)
- `[CODE CampaignSessionRecoveryTests.cs:38]` Test dùng thư mục tạm và API checkpoint thật. Tệp chính trả 35 HP. Khi tệp chính hỏng, `.previous` trả 70 HP. Khi cả hai tệp hỏng, API trả `false`, candidate rỗng và có thông báo lỗi. [Test checkpoint](E:/Unity/Project/FPS/Assets/Tests/CampaignRadio/Editor/CampaignSessionRecoveryTests.cs:38)
- `[CODE CampaignMissionController.cs:860]` `RetryRpc` đọc checkpoint vào biến cục bộ. Trong trận Relay, harness làm hỏng cả hai tệp trong vùng lưu audit, đặt phase thành `Failed` và gọi đúng entry point Resume. Game báo lỗi JSON và giữ nguyên checkpoint trong RAM, phase và trạng thái hiện tại của A/B. Sau khi gọi Retry, game trả về `Exploring` và khôi phục đúng HP, đạn, medkit từ RAM. Tệp chính hỏng và bản dự phòng còn tốt cũng khôi phục đúng A/B. [Luồng Retry](E:/Unity/Project/FPS/Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs:860) · [Lỗi JSON khi Resume](E:/Unity/Project/FPS-Campaign-Recovery-Audit-Temp-627de5e1/RecoveryEvidence/relay-final/second-host-player.log:1398) · [Kết quả Retry và dự phòng](E:/Unity/Project/FPS-Campaign-Recovery-Audit-Temp-627de5e1/RecoveryEvidence/relay-final/second-host.log:5)

## Snapshot khi đảo thứ tự vào phòng

- `[CODE CampaignSessionRecoveryTests.cs:98]` Test ghi A với ID 2, 27 HP, 5 viên và 1 medkit. B có ID 3, 82 HP, 19 viên và 2 medkit. Registry phòng mới cấp ID 2 cho B và ID 3 cho A. Sau khi tra theo Unity player ID đã xác minh, cả hai nhận đúng HP, đạn và medkit với ID mới. Test cũng kiểm tra khách thiếu snapshot và từ chối hai bản ghi dùng chung ID chủ sở hữu. [Test đảo thứ tự](E:/Unity/Project/FPS/Assets/Tests/CampaignRadio/Editor/CampaignSessionRecoveryTests.cs:98)
- Trong Relay thật, host xác minh ba Unity player ID riêng. Phòng đầu có A=2 và B=3. Phòng mới có A=3 và B=2. Resume từ tệp chính và bản dự phòng trả đúng 27 HP, 5 viên, 1 medkit cho A và 82 HP, 19 viên, 2 medkit cho B. A reconnect trong phòng mới rồi nhận lại đúng snapshot với ID 3. [Phòng đầu](E:/Unity/Project/FPS-Campaign-Recovery-Audit-Temp-627de5e1/RecoveryEvidence/relay-final/first-host.log:3) · [Phòng mới](E:/Unity/Project/FPS-Campaign-Recovery-Audit-Temp-627de5e1/RecoveryEvidence/relay-final/second-host.log:3) · [Reconnect client A](E:/Unity/Project/FPS-Campaign-Recovery-Audit-Temp-627de5e1/RecoveryEvidence/relay-final/second-a-player.log:1279)
- `[CODE CampaignSessionRecoveryTests.cs:70]` Test migration v1–v4 giữ tiến độ objective và vật tư đã nhận. Trong trận Relay, Resume tệp v4 giữ tiến độ `FactoryCase` và đưa cả ba người về HP mặc định. Game khởi tạo loadout từ cấu hình màn hiện tại. [Test migration](E:/Unity/Project/FPS/Assets/Tests/CampaignRadio/Editor/CampaignSessionRecoveryTests.cs:70) · [Luồng Resume](E:/Unity/Project/FPS/Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs:920) · [Log Resume v4](E:/Unity/Project/FPS-Campaign-Recovery-Audit-Temp-627de5e1/RecoveryEvidence/relay-final/second-host-player.log:2295)
- Rà soát độc lập phát hiện việc chờ xác minh bao gồm cả spectator. Sau bản sửa, harness đưa B vào trạng thái spectate và xóa xác minh của B trong registry audit. A vẫn Resume thành công với đúng snapshot. B tiếp tục spectate. [Điều kiện chờ](E:/Unity/Project/FPS/Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs:884) · [Log Relay](E:/Unity/Project/FPS-Campaign-Recovery-Audit-Temp-627de5e1/RecoveryEvidence/relay-final/second-host-player.log:2465)

## Kiểm thử và điều kiện đóng task

Trích output của bộ test có Save Gate trước và sau.

```text
Save Gate before: [{"name": "GameScene", "path": "Assets/FPS/Scenes/GameScene.unity", "isLoaded": true, "isDirty": false, "isActive": true, "rootCount": 12}]
Unity job 86acda71: FPS.Tests.CampaignRadio.Editor.CampaignSessionRecoveryTests
{"success": true, "jobId": "86acda71", "status": "completed", "totalTests": 17, "passedTests": 17, "failedTests": 0, "skippedTests": 0, "inconclusiveTests": 0, "otherTests": 0, "failedTestNames": [], "failedTestDetails": [], "elapsedSeconds": 37, "resultSummary": "Test run completed: 17/17 passed.", "error": null}
Save Gate after: [{"name": "GameScene", "path": "Assets/FPS/Scenes/GameScene.unity", "isLoaded": true, "isDirty": false, "isActive": true, "rootCount": 12}]
```

Hai lượt đầu mở và vào phòng được nhưng dừng ở đồng bộ scene khi harness gọi Deploy ngay khi đủ ba kết nối. Lượt tiếp theo chờ đồng bộ roster và cả ba người Ready rồi gọi Deploy qua WaitingRoomManager. Cả hai phòng đều vào Factory và chạy hết kịch bản. [Log lượt đầu](E:/Unity/Project/FPS-Campaign-Recovery-Verify-12092836/RecoveryEvidence/first-host-player.log:1121) · [Build harness cuối](E:/Unity/Project/FPS-Campaign-Recovery-Audit-Temp-627de5e1/RecoveryEvidence/build-final.log:13585)

Trong phòng Relay riêng với ba tài khoản audit, Unity Lobby chấp nhận cập nhật thuộc tính member trên hồ sơ của chính client A. Cùng thuộc tính trên hồ sơ client B trả `Forbidden`. Đọc lại roster xác nhận thuộc tính trên hồ sơ B chưa xuất hiện. [Log kiểm tra quyền MPS](E:/Unity/Project/FPS-Campaign-Recovery-Audit-Temp-627de5e1/RecoveryEvidence/permissions/permissions-a.log:2)

Các mục 3.2 và 3.3 có bằng chứng kiểm thử trên bản Windows và vùng lưu riêng. Harness dùng API game. Các ca roster chậm, nonce hết hạn và mất kết nối giữa lúc xác minh chưa được mô phỏng. `[INFERENCE]` Nếu quá trình xác minh của một thành viên đang chơi đã hết hạn do gián đoạn UGS, Resume có thể cần người đó reconnect để bắt đầu xác minh lại. [Checklist UDK](E:/Unity/Project/FPS/openspec/changes/campaign-session-recovery/tasks.md:18) · [Vòng đời xác minh](E:/Unity/Project/FPS/Assets/FPS/Features/Networking/Runtime/NetworkGameManager.CampaignOwner.cs:54)

## Hướng dẫn đã áp dụng

- `universal-dev-kit` yêu cầu chạy check trên phạm vi đã duyệt, commit đúng tệp của task và giữ các mục thiếu bằng chứng ở trạng thái mở.
- `unity-csharp-scripting` và `unity-engine-specialist` hướng dẫn dùng API Unity theo vòng đời hiện có và xác nhận các assembly đã được biên dịch trước khi chạy test.
- `netcode-programmer` yêu cầu host quyết định quyền sở hữu trạng thái và kiểm chứng luồng với client.
- `save-systems` hướng dẫn dùng phiên bản schema, ghi an toàn và đọc bản dự phòng.
- `game-qa-tester` hướng dẫn kiểm chứng dữ liệu lỗi, save phiên bản cũ và ca hai người đảo thứ tự bằng kết quả Test Runner.
- `grilling` hướng dẫn làm rõ cách xử lý save cũ và danh tính qua các phòng trong đặc tả đã duyệt.

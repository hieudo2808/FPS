# Mục 7 · Triển khai phản hồi khi người chơi bị đánh

## Đã triển khai

- `PlayerHealth` phát event owner-local sau khi server tính `actualDamage`. Payload gồm lượng damage, source position, cờ có source và `DamageType`. RPC vẫn chỉ gửi tới owner của player bị đánh.
- `HUDManager` dùng event mới để bật flash danger ngắn ở cả Solo và Multiplayer. Flash dùng lớp `DamageVignette` hiện có, decay bằng unscaled time và được dọn khi chết, downed, respawn, reconnect hoặc đổi player.
- `MouseMovement` thêm camera kick cosmetic local. Kick dùng pitch 0,9 độ, yaw tối đa 0,3 độ theo hướng nguồn, giới hạn tổng 1,8 độ và decay bằng unscaled time. Kick không ghi vào `xRotation`, `yRotation`, transform gameplay hoặc NetworkTransform.
- `NetworkMatchStateManager.IsSoloSession` được expose dạng read-only. HUD chỉ nhận và hiển thị directional cue trong Solo. Multiplayer xóa cue đang có và không hiển thị cue mới.
- Giữ nguyên `PlayerAudio` làm hurt voice cho cả Solo và Multiplayer.
- Không thêm hurt animation Alive vì project chưa có clip phù hợp trong `PlayerLifeAnimationSet`.

## Kiểm chứng

- Runtime assembly compile bằng Unity Roslyn smoke check. Kết quả `ROSLYN_OK`.
- Test assembly `FPS.HitReaction.Tests.Editor` compile bằng Unity Roslyn smoke check. Kết quả `TEST_ROSLYN_OK`.
- `git diff --check` không còn lỗi whitespace trong các file mục 7.
- Unity Editor đã đóng trong lúc AssetDatabase refresh, nên chưa chạy được Unity Test Runner cho lượt này. Chưa có PlayMode screenshot hoặc host/client runtime result mới.
- Các test audio hurt và host/client damage có sẵn chưa bị sửa. Cần chạy lại sau khi Unity Editor khởi động ổn định.

## File thay đổi trong lượt này

- `Assets/FPS/Features/Characters/Player/Runtime/PlayerHealth.cs`
- `Assets/FPS/Features/Characters/Player/Runtime/MouseMovement.cs`
- `Assets/FPS/Features/Networking/Runtime/NetworkMatchStateManager.cs`
- `Assets/FPS/Features/UI/Runtime/HUDManager.cs`
- `Assets/Tests/HitReaction/Editor/PlayerDamageFeedbackTests.cs`

Các thay đổi khác đang có trong working tree không thuộc mục 7 và chưa được stage trong lượt này.

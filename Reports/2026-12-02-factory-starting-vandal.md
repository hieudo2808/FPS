# Vandal khi bắt đầu trận Factory

[SCENE] Cả bốn nhân vật trong cutscene đã dùng Vandal_3P. Trước bản sửa, cả bốn prefab gameplay chọn Warden khi spawn mới và client thử nghiệm cũng báo đang cầm Warden sau khi chuyển camera.

[CODE Assets/FPS/Features/Characters/Content/Players/Brimstone/BrimstonePlayer.prefab:496] [CODE Assets/FPS/Features/Characters/Content/Players/Clove/ClovePlayer.prefab:8643] [CODE Assets/FPS/Features/Characters/Content/Players/Gekko/GekkoPlayer.prefab:496] [CODE Assets/FPS/Features/Characters/Content/Players/Sage/SagePlayer.prefab:7759] Đổi súng chính mặc định của Brimstone, Clove, Gekko và Sage sang Vandal.

[CODE Assets/FPS/Features/Characters/Player/Runtime/PlayerHealth.cs:466] Luồng tải save và reconnect tiếp tục đọc súng từ snapshot. Phần này được đối chiếu từ mã nguồn.

## Kiểm chứng

[CODE Assets/Tests/CampaignRadio/PlayMode/HelicopterInsertionPlayModeTests.cs:160] Bài kiểm tra xác nhận súng server cấp và súng client thực sự cầm khi trở lại camera gameplay. Bản Development client được build lại với 0 lỗi. Log phiên kiểm tra:

```text
[Helicopter test] Factory server verified Vandal equipped for all 2 player(s) at camera handoff.
[Helicopter test] Factory client returned to its player camera with Vandal.
[Helicopter test] Factory server verified Vandal equipped for all 1 player(s) at camera handoff.
Test run completed: 2/2 passed.
Save Gate passed.
```

## Hướng dẫn đã áp dụng

- Universal Dev Kit dùng đặc tả Fast Track và cấu hình kiểm tra riêng của task.
- Unity Prefab dùng `prefab_set_property` cho dữ liệu prefab. Kiểm tra diff để loại các thay đổi tuần tự hóa ngoài trường súng mặc định.
- Unity Test dùng fixture hiện có với Play Unfocused và Save Gate trước và sau lượt kiểm tra.

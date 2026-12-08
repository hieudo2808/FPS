# QA Settings và Accessibility · Lô D

## Phạm vi

- Graphics có Resolution, Window mode, Quality, Field of view và Brightness. Lựa chọn hiển thị được xem trước ngay và chỉ ghi vào PlayerPrefs khi chọn Keep. Revert, Esc và hết 10 giây đều khôi phục cấu hình trước. Thiết lập cũ chuyển từ Fullscreen sang Window mode. Bản Standalone đặt mặc định Medium, Borderless và độ phân giải màn hình. [SettingsUI.Display.cs](../Assets/FPS/Features/UI/Runtime/SettingsUI.Display.cs), [SettingsManager.cs](../Assets/FPS/Features/UI/Runtime/SettingsManager.cs), [QualitySettings.asset](../ProjectSettings/QualitySettings.asset)
- FOV là góc dọc 50–90°, mặc định 60°. Weapon lấy FOV người chơi làm mốc cho hip và ADS, giữ tỷ lệ ADS đã author trên mốc 60°. Brightness dùng post-exposure của Post Processing Stack trên camera đang hoạt động. [Weapon.cs](../Assets/FPS/Features/Weapons/Runtime/Weapon.cs), [BrightnessApplier.cs](../Assets/FPS/Features/UI/Runtime/BrightnessApplier.cs)
- Accessibility thêm Reduce motion, High contrast và HUD opacity. High contrast dùng màu sáng cho chữ phụ trên plate, preset viền của font và viền tối trên ba marker điểm đến đã author. Reduce motion đã có giá trị lưu và API MotionScale. Các điểm áp dụng chuyển động thuộc lô khác có bản vá bên dưới. [HighContrast.cs](../Assets/FPS/Features/UI/Runtime/HighContrast.cs), [SettingsManager.cs](../Assets/FPS/Features/UI/Runtime/SettingsManager.cs)
- Controls đổi riêng bốn hướng Move, Jump, Sprint, Crouch, Read key data, Inspect và Track. Xung đột giữ binding cũ. Read key data và Jump được phép dùng chung phím. Guide và Journal dùng action asset của InputManager. Suy luận từ mã của commit c3656e59, Crouch hiện tự vào danh sách nhờ có binding. Repo hiện chưa có logic đổi tư thế cúi. [InputManager.cs](../Assets/FPS/Features/Input/Runtime/InputManager.cs), [ControlsGuide.cs](../Assets/FPS/Features/UI/Runtime/ControlsGuide.cs)
- Focus quay lại nút mở Play online và Settings, nút đổi phím, dropdown và trình xác nhận khi đóng. Màn chơi đã dùng UiStateStack để giữ focus khi xếp popup. [FocusMemory.cs](../Assets/FPS/Features/UI/Runtime/FocusMemory.cs), [LobbyUI.cs](../Assets/FPS/Features/UI/Runtime/LobbyUI.cs), [WaitingRoomUI.cs](../Assets/FPS/Features/UI/Runtime/WaitingRoomUI.cs), [ConfirmDialogView.cs](../Assets/FPS/Features/UI/Runtime/ConfirmDialogView.cs)

## Kiểm chứng

- Dev Kit verify trả mã 1 vì hai mục kiểm tra thủ công 3.2 và 3.3 còn mở. Runner namespace không xác nhận XML trước timeout. Tệp XML Unity lưu sau đó chứa kết quả bên dưới.
- Compile dưới fps-unity.lock, không có lỗi C# mới. Edit Mode FPS.Tests qua Unity 6000.5.6f1 kết thúc lúc 07:24:21 UTC với 650/651 đạt, riêng SettingsAccess 12/12. Ca lỗi ngoài lô là FPS.Tests.AudioContentTests.EveryEventHasClipsAndEveryClipFolderHasASourceNote do thiếu Assets/FPS/Features/Audio/Content/Weapons/SOURCE.md. Git status lúc nhận lô đã ghi nhận tệp nguồn audio bị xóa. Kết quả lấy từ Unity TestResults.xml.

- Bộ Edit Mode của lô D kiểm tra mặc định và migration, giới hạn giá trị, countdown, độ phân giải, override từng hướng, kiểm tra trùng phím và focus dự phòng. Lượt kiểm tra nền dùng namespace FPS.Tests và đối chiếu kết quả XML theo từng bộ của lô. Dev Kit giữ cấu hình đã duyệt. [SettingsAccessTests.cs](../Assets/Tests/SettingsAccess/Editor/SettingsAccessTests.cs), [checks.json](../openspec/changes/qa-ui-settings-access/checks.json)
- Đã author và lưu SettingsPanel.prefab qua Unity Editor. Kiểm tra các file ID xác nhận giữ 887 đối tượng đã có và thêm 526 đối tượng, gồm control, thành phần và template của dropdown. Script authoring và chụp tạm đã xóa sau khi dùng. Save Gate xác nhận GameScene sạch ở cuối lượt Play Unfocused.
- Đã xem ảnh dựng riêng của bốn tab ở 1920×1080 và 3840×2160. Ảnh dùng giá trị preview để kiểm tra bố cục. Lượt Play Unfocused cho thấy header nhưng thao tác chuyển canvas để chụp làm cảnh nền che các control. Tám ảnh đó đã bị bỏ. [Ảnh bố cục prefab](QA-Settings-Access-Captures/)
- Kiểm tra thủ công còn lại gồm lần chạy đầu Standalone với PlayerPrefs trống và có sẵn Low, host + client với thay đổi FOV/ADS sau nạp đạn, giảm chuyển động, High contrast và Brightness trong trận, đổi Move forward, đổi Read key data, giữ và hoàn tác display, focus bàn phím và ảnh HUD High contrast ở 1080p/4K.
- Quy trình áp dụng gồm Universal Dev Kit, Unity Skills và Save Gate; dùng lại theme và prefab theo Unity UI Specialist; giữ binding ID và JSON override theo Unity Input System; kiểm tra migration theo Save Systems; dùng Edit Mode theo Game QA Tester.

## Hunk cần áp dụng ở các tệp được giữ bởi lô khác

Reader đã được nối sau khi cx_final.launch ghi exit=0. Phím mới cập nhật gợi ý, chọn hàng đang focus hoặc ghim dữ liệu của tài liệu đã được squad ghi nhận. InputManager chặn Jump cùng khung hình khi Reader nhận phím chung. [CampaignHUD.Reader.cs](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.Reader.cs)

~~~diff
--- a/Assets/FPS/Features/Characters/Player/Runtime/MouseMovement.cs
+++ b/Assets/FPS/Features/Characters/Player/Runtime/MouseMovement.cs
@@ -334,7 +334,7 @@
                 bodyCamRestCached = true;
             }

-            if (!enableHeadBob)
+            if (!enableHeadBob || SettingsManager.HasInstance && SettingsManager.Instance.MotionScale == 0f)
             {
                 headBob.Reset();
                 headBobOutput = default;
@@ -392,11 +392,12 @@
             if (bodyCam != null)
             {
                 Vector3 bobEuler = HeadBobCameraEulerOffset;
-                Vector2 visualKick = cosmeticRecoil + damageKick;
+                float motionScale = SettingsManager.HasInstance ? SettingsManager.Instance.MotionScale : 1f;
+                Vector2 visualKick = cosmeticRecoil + damageKick * motionScale;
                 bodyCam.transform.localRotation = Quaternion.Euler(
                     Mathf.Clamp(xRotation - visualKick.x, minRotationX, maxRotationX) + lookOffset.x + bobEuler.x,
                     visualKick.y + lookOffset.y + bobEuler.y,
-                    lookOffset.z + bobEuler.z + damageKick.y * .65f);
+                    lookOffset.z + bobEuler.z + damageKick.y * (.65f * motionScale));
             }
             transform.localRotation = Quaternion.Euler(0f, yRotation, 0f);
         }
~~~

~~~diff
--- a/Assets/FPS/Features/Weapons/Runtime/RecoilController.cs
+++ b/Assets/FPS/Features/Weapons/Runtime/RecoilController.cs
@@ -64,7 +64,8 @@
                 float pulse = age < 0.01f ? Mathf.Clamp01(age / 0.01f) : Mathf.Clamp01(1f - (age - 0.01f) / 0.12f);
                 pop = new Vector2(popAmount * pulse, 0f);
             }
-            mouseMovement.SetCosmeticRecoil(pop - cameraSeparation);
+            float motionScale = SettingsManager.HasInstance ? SettingsManager.Instance.MotionScale : 1f;
+            mouseMovement.SetCosmeticRecoil(pop * motionScale - cameraSeparation);
         }

         public void Bind(Weapon weapon, bool aimed) => Bind(weapon, aimed, 0);
~~~

~~~diff
--- a/Assets/FPS/Features/Survival/Runtime/SurvivalPresentation.cs
+++ b/Assets/FPS/Features/Survival/Runtime/SurvivalPresentation.cs
@@ -163,7 +163,8 @@
             }
             if (IsOwner && cameraTransform != null && Time.time < shakeUntil)
             {
-                appliedShake = new Vector3(Mathf.Sin(Time.time * 97f), Mathf.Cos(Time.time * 113f), 0) * .006f;
+                float motionScale = SettingsManager.HasInstance ? SettingsManager.Instance.MotionScale : 1f;
+                appliedShake = new Vector3(Mathf.Sin(Time.time * 97f), Mathf.Cos(Time.time * 113f), 0) * (.006f * motionScale);
                 cameraTransform.localPosition += appliedShake;
             }
         }
~~~

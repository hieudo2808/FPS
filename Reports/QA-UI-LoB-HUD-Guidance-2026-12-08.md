# QA giao diện lô B — Hướng dẫn HUD và Journal

| Mục | Thay đổi | Căn cứ |
| --- | --- | --- |
| D7-04, D2-01 | Factory hiện tối đa ba thẻ trong 60 giây đầu pha Exploring, đổi nhóm ở 12 và 30 giây, tắt khi vào giao tranh. Journal có tab Controls sau Evidence, có thể chọn bằng chuột hoặc Q/E. Hai nơi lấy phím theo binding hiện hành. | CampaignHUD.Guidance.cs:17, ControlsGuide.cs:32, TeamInventoryUI.cs:442 |
| R1-10 | Màn hình thao tác hiện “Hold to confirm” với phím Interact khi đã đủ điều kiện xác nhận. Giấy vẫn dùng động từ của thao tác. Prompt lúc ngắm từ ngoài thiết bị và prompt thao tác tay chờ hai hunk dưới đây. | CampaignHUD.Reader.cs:299, CampaignInteractable.cs:72 |
| D2-07 | Mốc gợi ý 25 và 45 giây đếm trong bán kính 18 m hoặc ở bất cứ đâu nếu mục tiêu không có đích. Bộ đếm tạm dừng khi mở giao diện, gặp địch hoặc giao tranh. Mốc 75 giây giữ gợi ý thứ hai trên HUD và đưa đáp án vào Missions. Phím Interact và Objective scan được thay theo binding hiện hành. | CampaignHintPacer.cs:9, CampaignHUD.cs:146, TeamInventoryUI.cs:512 |
| D2-02 | Sát thương của người chơi cục bộ đóng reader, trả quyền điều khiển và hiện “Document lowered.” trong 2 giây. Mở lại tài liệu cùng mục tiêu khôi phục vị trí cuộn. Reader và Journal cùng dùng định dạng KEY DATA trước FULL RECORD khi file có phần tóm tắt riêng. | CampaignHUD.cs:128, CampaignHUD.Reader.cs:197, TeamInventoryUI.cs:435 |
| D7-11 | Evidence ghi số đã tìm thấy/tổng số theo chương. Chương đã qua hiển thị tên file thiếu ở màu xám với nhãn Evidence hoặc Optional. Chương đang chơi chỉ hiện số còn thiếu. | MissingFilesList.cs:6, TeamInventoryUI.cs:396 |
| D2-05 | Objective scan dùng vùng boarding có sẵn của Laboratory trong pha Encounter ngay khi trạng thái đồng bộ báo đã truyền bằng chứng. Nhãn waypoint là “B2 freight lift”. | CampaignHUD.Navigation.cs:151, CampaignHUD.Navigation.cs:197 |

## Kiểm chứng

- Unity 6000.5.6f1 compile lại qua REST thành công sau khi worktree khôi phục Cinemachine. Đoạn mới của `Logs/Editor.log` có 0 lỗi `error CS`, DLL `FPS` và `FPS.HudGuidance.Tests.Editor` đều cập nhật. Save Gate báo GameScene sạch trước và sau.
- Edit Mode `FPS.Tests`, job `bedafdf1`, đạt **598/599** trong 87 giây. Ca trượt là `AudioContentTests.EveryEventHasClipsAndEveryClipFolderHasASourceNote`, do thiếu `Assets/FPS/Features/Audio/Content/Weapons/SOURCE.md` đã bị xóa trước lô B. Lần chạy này dùng các assembly Editor đang nạp trong lúc có lỗi Cinemachine và chưa có bộ HudGuidance trong XML. JournalIntegration đạt 9/9 và CampaignStep2Content đạt 5/5.
- Sau khi compile sạch, test riêng phát hiện tên thành phần của binding Move có thể dùng chữ hoa. Đã sửa cách đối chiếu tên. Lần chạy lại `FPS.Tests.HudGuidance.HudGuidanceTests`, job `254740e7`, đạt **21/21**. Có test cho lịch thẻ, binding Move, mốc gợi ý, danh sách file thiếu, thứ tự KEY DATA và điều kiện waypoint B2.
- Áp dụng Universal Dev Kit, Unity Skills, Unity UI Specialist, Unity C# Scripting và Game QA Tester. Dùng Save Gate và khóa Editor chung. Tab Controls sao chép kiểu nút Evidence lúc chạy, thẻ mở đầu dùng lại prefab keycap và 9-slice hiện có.

## Kiểm tra thủ công còn lại

- Host và client kiểm tra các mốc mở đầu, đổi binding Objective scan từ V sang B, bấm Q/E qua ba tab, rồi vào giao tranh để xác nhận thẻ không hiện lại trong phiên.
- Host và client ngắm thiết bị giữ phím và thao tác tay, kiểm tra lời nhắc trước khi bấm và tiến độ khi giữ. Sau đó kiểm tra khoảng cách 18 m, mốc 75 giây và phím Journal có mở đúng đáp án của mục tiêu hiện tại.
- Host và client cuộn một tài liệu dài, nhận sát thương, kiểm tra quyền điều khiển và toast 2 giây, rồi mở lại ở cùng mục tiêu. Xác nhận KEY DATA đứng đầu ở reader và Evidence.
- Qua chương với file còn thiếu để kiểm tra tên chỉ xuất hiện sau khi qua chương. Trong Encounter tại B2, quét đường trước và sau khi BRT xác nhận, kiểm tra marker chỉ đường tới vùng vào thang của cả hai vai trò.
- Chụp Game View trước và sau ở 1080p và 4K. Suy luận cần kiểm bằng ảnh là thẻ hướng dẫn còn đủ chỗ khi hint, phụ đề và waypoint xuất hiện đồng thời. Play Mode, bản build peer và standalone được để lại cho phiên kiểm tra thủ công.

## Hunk bàn giao cho chủ CampaignInteractable

Hai hunk qua `git apply --check`. Hunk đầu thêm dòng giữ phím sau dòng mở thiết bị, để hai bước đều đọc được trước khi bấm. Hunk sau dùng thời lượng của thao tác tay để quyết định hiển thị “Hold to …”.

```diff
diff --git a/Assets/FPS/Features/Missions/Runtime/CampaignInteractable.cs b/Assets/FPS/Features/Missions/Runtime/CampaignInteractable.cs
--- a/Assets/FPS/Features/Missions/Runtime/CampaignInteractable.cs
+++ b/Assets/FPS/Features/Missions/Runtime/CampaignInteractable.cs
@@ -72,7 +72,8 @@
         public string GetInteractText() => documentOnly
             ? $"[{Key}] Read {InteractionPromptView.Sentence(Title ?? "document")}"
             : HandAction ? HandActionPrompt()
-            : $"[{Key}] {ActionPrompt(objectiveId)}";
+            : $"[{Key}] {ActionPrompt(objectiveId)}"
+                + (holdSeconds > 0 && !IsPaper(objectiveId) ? $"\n[{Key}] Hold to confirm" : "");
         /// <summary>Physical steps (levers, breakers, cases, fuses, the lift button, the radio) are held in the world with the crosshair ring; no screen.</summary>
         public static bool IsHandAction(CampaignObjectiveId id) => id is CampaignObjectiveId.FactoryIsolate or CampaignObjectiveId.FactoryBackup
             or CampaignObjectiveId.FactoryGenerator or CampaignObjectiveId.FactoryCase or CampaignObjectiveId.FactoryRoute
@@ -116,9 +117,8 @@
         };
         private string HandActionPrompt()
         {
-            bool holding = CampaignHUD.Instance != null && CampaignHUD.Instance.HandHoldProgress(this) >= 0;
             string action = ActionPrompt(objectiveId);
-            return holding ? $"[{Key}] Hold to {char.ToLowerInvariant(action[0])}{action.Substring(1)}" : $"[{Key}] {action}";
+            return holdSeconds > 0 ? $"[{Key}] Hold to {char.ToLowerInvariant(action[0])}{action.Substring(1)}" : $"[{Key}] {action}";
         }
         public string GetLockedText()
         {
```

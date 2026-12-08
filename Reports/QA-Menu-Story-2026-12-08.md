# QA lô E — Menu, phòng chờ và kết chiến dịch

Ngày 8 tháng 12 năm 2026. Phạm vi `qa-ui-menu-story`, duyệt mã `603503`.

| Hạng mục | Trạng thái và bằng chứng |
| --- | --- |
| D7-05 · Menu chính | Một phần. Hai dòng giới thiệu và số người chơi nằm trong `TacticalUiWorkshop.cs:551`. Bước ghi vào `MainMenu.unity` chờ UnitySkills. |
| D7-06 · Phòng chờ | Một phần. `DifficultyCopy.cs` chứa mô tả bốn độ khó và thông tin trang bị chung. `WaitingRoomUI.cs:275` cập nhật mô tả từ giá trị đồng bộ của host. Bước tạo và liên kết hai đối tượng trong `LobbyScene.unity` chờ UnitySkills. `Documents/basic_gdd.md:46` đã cập nhật theo các thông số trong `StaticDifficultyProfileAsset.cs`. |
| D7-09 · Kết chiến dịch | Đã triển khai. `CampaignStatusUI.cs:12` có ba câu kết về BRT, P046 và khu cách ly. `NetworkGameManager.cs:534` kiểm tra host và trạng thái thắng trước khi yêu cầu NGO nạp phòng chờ. Server tạo lại danh sách từ các kết nối hiện có, đặt mọi người về chưa sẵn sàng. `CampaignCheckpoint.cs:112` lưu bản kết thúc, được gọi từ `CampaignMissionController.cs:297`. Chờ kiểm chứng host và client. |
| D3-08 · Tên game | Đã triển khai. `ProjectSettings/ProjectSettings.asset:16` đặt tên Outbreak Protocol. `ProductMigration.cs:43` sao chép checkpoint và các lựa chọn cũ khi chưa có dữ liệu mới. Bước thử bản Windows vẫn chờ. |
| D3-08 · Màu và tiếng bấm | Một phần. `TacticalUiTheme.cs:15`, Workshop và công cụ xem trước dùng màu Accent của theme. `SettingsPanel.prefab` đã đổi bốn chỗ khớp màu cũ. Ba scene còn chờ bước ghi. `ButtonAudioFeedback.cs:39` dùng một đường phát tiếng bấm cho `Button`. |

## Kiểm chứng

- Bộ biên dịch Roslyn đi kèm Unity 6000.5.6f1 trả mã `0` cho `FPS`, `FPS.UI.Editor`, hai bộ kiểm thử cùng nhánh biên dịch Windows của `ProductMigration`. Một lỗi `CS1739` ở lần biên dịch trung gian đã được xử lý bằng `File.Replace` hoặc `File.Move` tùy file đích đã tồn tại.
- Chạy trực tiếp các phương thức kiểm thử từ assembly NUnit bằng .NET ngoài Unity cho kết quả `MenuStoryTests` **11/11** và `SessionExitPolicyTests` **27/31**. Bốn ca cũ vẫn kỳ vọng hành vi kết thúc phiên trước khi có Return to lobby. Hai bộ có thể lặp lại qua Unity Test Runner khi REST hoạt động.
- UnitySkills từ chối kết nối tại `127.0.0.1:8091` trong cả hai lần chạy Save Gate trước khi sửa scene. Endpoint hồi phục ngắn với instance ID cũ rồi ngừng lắng nghe sau reload. [Suy luận] Đổi `productName` làm đổi khoá định danh dùng để khôi phục tự động của UnitySkills vì mã `RegistryService` tạo ID từ `Application.productName` và đường dẫn dự án.
- Unity Test Runner **chưa chạy** lượt `FPS.Tests`. `AudioContentTests.EveryEventHasClipsAndEveryClipFolderHasASourceNote` là lỗi đã được nêu trong chỉ dẫn ban đầu. Chưa có kết quả mới để xác nhận trạng thái lỗi này.
- Quy trình áp dụng gồm Universal Dev Kit, Unity Skills và Save Gate, quy tắc UI theo theme, quyền quyết định của server, kiểm thử QA theo từng vai trò, và giới hạn giữ cửa sổ nền. OpenSpec `tasks.md` đã đánh dấu phần hoàn thành trong bản làm việc. Thư mục `openspec/` nằm trong `.git/info/exclude`.

## Hunk cho người phụ trách Session Exit

Áp dụng vào `Assets/Tests/SessionExit/Editor/SessionExitPolicyTests.cs`. Ba trường hợp host vẫn giữ quy tắc xác nhận theo số đồng đội. Trường hợp client nhận câu chờ host mới.

```diff
@@ -25,10 +25,10 @@ namespace FPS.Tests.SessionExit
         [TestCase(0, false)]
         [TestCase(1, true)]
         [TestCase(3, true)]
-        public void CompletedHost_EndsSession_AskingOnlyWithTeammates(int teammates, bool asks)
+        public void CompletedHost_ReturnsToLobbyOrEndsSession(int teammates, bool asks)
         {
             var actions = DebriefActions.For(true, false, teammates);
-            Assert.AreEqual("End session", actions.Primary);
-            Assert.IsFalse(actions.ShowEndSession);
+            Assert.AreEqual("Return to lobby", actions.Primary);
+            Assert.IsTrue(actions.ShowEndSession);
             Assert.AreEqual(asks, actions.EndAsksFirst);
         }
@@ -36,3 +36,3 @@ namespace FPS.Tests.SessionExit
         [TestCase(true, "Wait for the host to retry, or return to menu.")]
-        [TestCase(false, "Return to menu.")]
+        [TestCase(false, "Waiting for the host. Return to menu.")]
         public void Client_OnlyReturnsToMenu(bool failed, string footer)
```

## Các bước còn lại

1. Bật lại UnitySkills của Editor đang mở ở cổng 8091. Dùng script Editor tạm để gọi hai phương thức Workshop trên đúng canvas, đổi ba màu scene còn lại dưới các khoá và Save Gate, rồi bỏ script khỏi dự án. GameScene vẫn có thay đổi của lô khác, chỉ đưa các hunk màu của lô E vào commit.
2. Chạy Compile và Edit Mode với filter `FPS.Tests`. Mở menu chính, vào phòng chờ, chọn Hard, thắng và chụp menu, phòng chờ và debrief ở 1920 × 1080 và 3840 × 2160. Lưu vào `Reports/QA-Pass-2026-12-08/menu-story/`. Kiểm tra Enter trên Play online phát một lần.
3. Host tạo phòng, cho một client vào, chọn Hard, cả hai Ready và Deploy. Sau khi thắng, client đọc phần kết và thấy Return to menu. Host bấm Return to lobby. Đối chiếu mã phòng, hai kết nối và hai trạng thái chưa sẵn sàng, rồi Ready và Deploy lần nữa. Kiểm tra .completed và .previous.completed trong thư mục dữ liệu host.
4. Trên tài khoản Windows thử nghiệm, dùng bản FPS cũ đặt tên người chơi, đổi một phím, một tuỳ chọn âm lượng, chế độ cửa sổ và lưu checkpoint. Ghi lại giá trị UI và sự hiện diện của checkpoint trong `%USERPROFILE%/AppData/LocalLow/HieuDHM/FPS`. Khởi chạy bản Outbreak Protocol ở chế độ cửa sổ lần đầu trên cùng tài khoản. Đối chiếu tiêu đề, tuỳ chọn, tên, thao tác phím và khả năng nạp checkpoint. Kiểm tra thư mục cũ và khoá `HKCU/Software/HieuDHM/FPS` vẫn tồn tại. Thoát, thay đổi một tuỳ chọn trong bản mới rồi mở lại để kiểm tra giá trị mới được giữ.

Rủi ro chưa đóng gồm đồng bộ lại scene với client, trình bày ở hai độ phân giải, và dữ liệu PlayerPrefs thực tế do bản Windows cũ tạo. Khi quyền đọc registry hoặc quyền ghi checkpoint bị từ chối, bootstrap ghi cảnh báo và giữ dữ liệu gốc tại vị trí cũ.

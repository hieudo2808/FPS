
# QA nội dung và luồng nhiệm vụ campaign

Ngày 2026-12-08. Task `campaign-content-qa` được duyệt với mã E468CD. Báo cáo đối chiếu hai phần triển khai trước đó với đặc tả, catalog, Canon và kết quả kiểm tra Editor.

## Kết quả

| Mục | Trạng thái | Kết quả và bằng chứng |
|---|---|---|
| D2-03, R1-B4 | Xong phần triển khai | D01–D23 dùng danh sách cue chung cho solo và co-op. 21 cue operative có đủ 84 biến thể tiếng Anh. Câu hiển thị theo người thực sự nói. Bản tiếng Việt dùng một bản dịch cho mỗi cue. Đã so từng câu với `content.md`. Header tóm tắt lấy cue Command đầu tiên nếu có, hoặc cue của vai đang nói trong catalog. [CODE `CampaignRadioCue.Format`, `CampaignRadioTests.CatalogHasAllScenesAndFitsBothLanguagesForEveryCast`] |
| D2-04, R1-B1 | Xong phần triển khai | Server xếp D14 → D22 → D23 khi lấy kiện E-02. D17 phát khi cao trào bắt đầu. HUD đã bỏ dòng “Sending…” khi người chơi bắt đầu giữ phím. [CODE `CampaignMissionController.UpdateHolds`, `CampaignDialogue.ForObjective`, `CampaignHUD.EnqueueDialogue`] |
| D2-06 | Xong phần triển khai | Bỏ Lab Trace. Ghi FILE_07 từ nguồn hợp lệ hoàn thành Archive Index. [CODE `CampaignRules.IsRetired`, `CampaignRules.IsObjectiveComplete`] |
| D2-08 | Một phần | Giấy FILE_09 hiện “Requires: verify the original archive”. Server từ chối ghi file trước khi xác minh và tự ghi sau đó. Checkpoint cũ chứa file quá sớm bị xóa bit khi phục hồi. Đường mở giấy trực tiếp của probe vẫn cần chặn ở màn đọc. [CODE `CampaignRules.CanDiscover`, `RestoreCheckpoint`, `CampaignInteractable.CanInteract`, `CampaignMissionController.DiscoverAutomaticFiles`] |
| D2-09, R1-B2 | Một phần | Mỗi peer ghi đúng cue cốt truyện đã hiển thị, giữ thứ tự khi cảnh báo chen ngang và giữ lịch sử khi retry. Radio Log đọc bản ghi khi người chơi mở mục. Màn Log đang mở cần đăng ký sự kiện cue mới để tự cập nhật ngay. [CODE `CampaignRadioPlayback.Advance`, `CampaignHUD.JournalRecordText`, `TeamInventoryUI.SelectCampaignRecord`] |
| D2-10 | Xong phần triển khai | Một lần giữ vừa lắp cầu chì vừa bật điện. Bit Install cũ đánh dấu đã dùng cầu chì. Panel B2 đang mở vẽ lại khi mask nguồn phía server thay đổi. [CODE `CampaignRules.TryComplete`, `CampaignInteractionProxy.Resolve`, `CampaignHUD.PowerSelectionChanged`] |
| D2-11, R1-B3 | Xong phần triển khai | FILE_04–09 theo thể loại hồ sơ. FILE_12, 19, 20 bỏ lời kết đã chỉ định. Canon cùng catalog đã cập nhật. [DATA `CampaignContentCatalog.asset`, `Documents/Outbreak-Protocol-Master-Canon.md`] |
| R1-3 | Xong phần triển khai | Server dừng mốc thời gian ở Factory và B2 sau ba giây vắng người còn khả năng chiến đấu trong vùng chuẩn bị. D29/D30 có cooldown 15 giây. Khi có người quay lại, server tiếp tục đếm và yêu cầu Director duy trì cao trào cho phần thời gian còn lại. B2 thôi yêu cầu người giữ sau khi BRT nhận. [CODE `CampaignMissionController.UpdateEncounterStall`, `CampaignRules.EncounterNeedsHolder`, `CampaignSettings.encounterHolderGraceSeconds`] |
| R1-7 | Một phần | Giữ nguyên lời thoại, nội dung file và các lựa chọn đã duyệt. Hướng dẫn đọc chỉ mục và gợi ý cấp hai của mục 13/17 đã bớt lộ đáp án. Test cụm từ cấm bỏ qua gợi ý cấp ba vì đặc tả dùng cấp đó để cho đáp án. Suy luận từ nội dung duyệt: FILE_06 tự chứa cả hai bản ghi và cùng vòng tay. FILE_08 tự chứa tải và các mạch cần duy trì. Các lựa chọn mục 18 cũng cho phép loại E-01 và E-03 từ chú thích. Điều kiện phải đối chiếu hai nguồn còn thiếu ở các trường hợp này. [DATA `content.md` mục B–C, `CampaignContentQaTests.PuzzleRecords_DoNotGiveAwayTheAnswer`] |
| D6-01, R1-2 | Xong phần triển khai | Host nhận trạng thái lưu thành công, lỗi kèm retry và số slot không khôi phục được. Retry dùng đúng snapshot của lần ghi lỗi. [CODE `CampaignMissionController.WriteCheckpoint`, `RetrySaveCheckpoint`, `ResumeCheckpoint`, API từ `7763f60d`] |
| D3-03 phần 2 | Bị chặn | Cần người dùng chọn asset cầu chì cho tủ Northbridge. |
| D2-05 | Batch UI | Diff `CampaignHUD.FactoryDestinations.cs` chỉnh chiếu và tránh đè HUD của waypoint Factory, thuộc batch UI. |

## Kiểm chứng

- Compile qua Unity-Skills ở Editor đang mở. Assembly FPS được cập nhật sau bản sửa cuối. Log mới không có lỗi `error CS`. Save Gate xác nhận các scene đã soạn đều sạch.
- Edit Mode `FPS.Tests`, job `ac43d567` đạt **597/599**, 2 lỗi, 0 bỏ qua. `AudioContentTests.EveryEventHasClipsAndEveryClipFolderHasASourceNote` thiếu `Assets/FPS/Features/Audio/Content/Weapons/SOURCE.md`. `BalanceBatch1Tests.GameScene_AuthorsAndRegistersBalanceSuppliesAndRacks` nhận danh sách đăng ký rack Factory trống.
- Các suite do batch này sửa đều đạt khi chạy riêng. `CampaignContentQaTests` 16/16 (job `889f0b1b`), `CampaignRadioTests` 4/4 (job `4f8ac972`), `CampaignStep2ContentTests` 5/5 (job `8e915867`).
- Kết quả REST và XML của lượt toàn namespace được lưu trong thư mục tạm `fps-campaign-content-qa`. Script đối chiếu catalog khớp 109 câu và biến thể tiếng Anh. `git diff --check` đạt.

- Policy Dev Kit đã duyệt có vòng lặp sáu suite. Theo yêu cầu của lượt này, kiểm chứng chạy toàn namespace một lần và chỉ chạy riêng suite của batch sau lỗi ngoài phạm vi. Mã thoát thực tế của `devkit.py verify --allow-dirty` được ghi trong bàn giao.

Đã áp dụng Universal Dev Kit, gameplay-programmer, netcode-programmer, unity-ui-specialist, game-qa-tester và Unity Skills. Checklist nằm trong thư mục OpenSpec cục bộ được Git ignore theo cấu hình hiện tại. Tracker thuộc điều phối viên.

## Kiểm tra thủ công còn lại

- Host và client. Giữ rồi rời vùng Factory và B2 trong hơn ba giây. Xác nhận đồng hồ dừng, cảnh báo lặp theo cooldown, tiến độ chạy lại khi có người giữ và đồng hồ tiếp tục sau BRT receipt. Kiểm tra solo và host + client, kể cả người giữ bị hạ hoặc ngắt kết nối.
- Host và client. Lấy kiện E-02, quan sát thứ tự D14 → D22 → D23, cảnh báo chen ngang, lịch sử khi retry, FILE_09 trước/sau xác minh, và mask B2 đổi từ peer kia khi panel đang mở. Kiểm tra hộp cầu chì Northbridge chỉ cần một lần giữ.
- Host. Kiểm tra ghi lỗi, thử lại đúng checkpoint và resume với đội hình thiếu slot. Kiểm tra trường hợp mỗi hồ sơ câu đố được đọc riêng.
- Ảnh Game view trước/sau ở 1080p và 4K, Play Mode host + client, peer build và standalone được hoãn theo yêu cầu.

## Commit

- `690b34fe` · HUD
- `4e95bee4` · Nội dung, luật campaign và test
- `bc865bbc` · Thông báo và retry checkpoint

## Hunk bàn giao cho batch UI

Áp dụng cùng nhau hai hunk đầu để cập nhật ngay Radio Log đang mở. Hunk cuối chặn lệnh mở FILE_09 trực tiếp ở đường đọc giấy dùng chung với probe. Đã chạy `git apply --check` cho bản vá.

```diff
--- a/Assets/FPS/Features/Missions/Runtime/CampaignHUD.cs
+++ b/Assets/FPS/Features/Missions/Runtime/CampaignHUD.cs
@@ -297,6 +297,7 @@
             && Campaign.State.powerSelection != devicePowerSelection;

         // Completion state lives in Missions; this record keeps only received transmissions.
+        public event System.Action JournalRecordChanged;
         public string JournalRecordText() => CampaignDialogue.Journal(Campaign.State, radio.Transcript).TrimStart();
         public void Close()
         {ClearShippingErrors();CancelHold();CancelAid();focused=null;handHold=false;journal=false;SetInteractionText("");panel.gameObject.SetActive(false);UiStateStack.Remove(UiScreen.Document);CloseReader();ClearControls();RefreshHintTarget();}
@@ -370,7 +371,11 @@
         public void ResetDialogue(bool newSession = false)
         {
             radio.Clear();
-            if (newSession) radio.ResetTranscript();
+            if (newSession && radio.Transcript.Count > 0)
+            {
+                radio.ResetTranscript();
+                JournalRecordChanged?.Invoke();
+            }
             if (subtitle != null) subtitle.text = string.Empty;
             RefreshPresentation();
             if (dialogueAudio != null) dialogueAudio.Stop();
@@ -511,9 +516,11 @@
         }
         private void UpdateSubtitles()
         {
+            int previousCueCount = radio.Transcript.Count;
             if (!radio.Advance((float)GameplayClock.Now(), Campaign.State.chapter, Campaign.State.phase, out string text, out var clip)) return;
             subtitle.text = CampaignTextHighlight.Format(text, Theme);
             RefreshPresentation();
+            if (radio.Transcript.Count != previousCueCount) JournalRecordChanged?.Invoke();
             if (dialogueAudio != null && clip != null) dialogueAudio.PlayOneShot(clip);
         }
         private bool readySent;
--- a/Assets/FPS/Features/UI/Runtime/TeamInventoryUI.cs
+++ b/Assets/FPS/Features/UI/Runtime/TeamInventoryUI.cs
@@ -141,7 +141,11 @@
         private void UnbindSources()
         {
             if (campaign != null) campaign.Changed -= OnCampaignChanged;
-            if (trackingHud != null) trackingHud.TrackingChanged -= ForceRefresh;
+            if (trackingHud != null)
+            {
+                trackingHud.TrackingChanged -= ForceRefresh;
+                trackingHud.JournalRecordChanged -= RefreshRadioLog;
+            }
             if (input != null) input.PromptBindingsChanged -= UpdateClosePrompt;
             if (match != null) match.GameplayPauseChanged -= UpdatePauseStatus;
         }
@@ -153,7 +157,11 @@
             match = NetworkMatchStateManager.Instance;
             if (match != null) match.GameplayPauseChanged += UpdatePauseStatus;
             if (campaign != null) campaign.Changed += OnCampaignChanged;
-            if (trackingHud != null) trackingHud.TrackingChanged += ForceRefresh;
+            if (trackingHud != null)
+            {
+                trackingHud.TrackingChanged += ForceRefresh;
+                trackingHud.JournalRecordChanged += RefreshRadioLog;
+            }
             if (input != null) input.PromptBindingsChanged += UpdateClosePrompt;
             UpdateClosePrompt(); forceRefresh = true; OnCampaignChanged();
         }
@@ -381,6 +389,12 @@
             else { selectedRow = selectionRow; StyleRow(selectedRow, true); SelectFile(selection); }
         }

+        private void RefreshRadioLog()
+        {
+            if (IsOpen && tab == Tab.Files && readingRecord && sheet.gameObject.activeSelf && trackingHud != null)
+                sheetBody.text = CampaignTextHighlight.Format(trackingHud.JournalRecordText(), Theme, onPaper: true);
+        }
+
         private void SelectCampaignRecord()
         {
             readingRecord = true;
--- a/Assets/FPS/Features/Missions/Runtime/CampaignHUD.Reader.cs
+++ b/Assets/FPS/Features/Missions/Runtime/CampaignHUD.Reader.cs
@@ -56,6 +56,7 @@
         public void OpenPaperFile(CampaignInteractable document)
         {
             if (document == null || Campaign == null || Campaign.BlocksInput) return;
+            if (!CampaignRules.FileUnlocked(Campaign.State, document.fileId)) return;
             Close();
             readerFile = document.fileId;
             OpenReader(ReaderSkin.Paper, null);
```

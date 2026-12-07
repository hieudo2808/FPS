# Lô sửa luồng phiên co-op (QA R1-1, R1-2, R1-4, R1-5, D6-01) — 2026-12-07

## Kết quả

| Mục | Trước khi sửa | Sau khi sửa | Kiểm bằng |
| --- | --- | --- | --- |
| R1-1 (P1) | Người vào muộn không được ghi hồ sơ. Nếu chỉ còn họ sống thì chương bị chặn. | Ai đang tham chiến (`CombatRoster`) cũng ghi được; server vẫn tự kiểm tầm với. Debrief tính cả người vào muộn đã tham chiến. | Play Mode host + client |
| R1-4 (P1) | Một client không xác nhận chuyển cảnh quá 26 s thì cả đội Failed. | Client đó chuyển sang Spectating và đội vẫn sang chương. Chỉ Failed khi không còn ai sẵn sàng. | Play Mode host + client |
| R1-5 (P1) | Hết giờ lên xe, người sống còn ở ngoài bị bỏ lại sau cánh cửa đã đóng. | Người ở ngoài vùng lên xe được đưa tới điểm đến của chương sau. | Play Mode host + client |
| R1-2 (P1, một phần) | Checkpoint ghi owner rỗng, nên khi resume người đó thành spectator. | Lúc lưu, lấy owner đã xác minh trước đó trong phiên; không có thì lấy owner của chính người chơi đó trong checkpoint trước. Khi resume, số slot không khớp được ghi vào log. | Edit Mode (luật chọn owner) |
| D6-01 (P2, một phần) | Lỗi validate checkpoint không được bắt, có thể làm bỏ qua bước chuyển sang Encounter. | Lỗi validate được bắt và ghi log như lỗi đĩa; luồng pha đi tiếp. | Đọc code |

Phần còn lại của R1-2 và D6-01 cần UI và sẽ làm ở lô UI có mockup: thông báo slot không khôi phục được, thông báo lưu thất bại kèm nút Retry. Cũng thuộc lô đó: hiện tên người đang được chờ (R1-4), D6-03 và D7-03.

## Nguyên nhân

[CODE] `CampaignMissionController.cs` trước khi sửa:

- **R1-1:** `DiscoverFileForClient` truyền `IsInsertionParticipant(actor)` vào `CanDiscover`. Danh sách insertion chỉ gồm người có mặt lúc thả quân. Người vào muộn được hồi sinh ở lần đổi chương nhưng vẫn ngoài danh sách đó. Số sống sót và số lần gục trong debrief cũng chỉ đếm danh sách insertion.
- **R1-4:** trong `UpdateTransition`, nếu bất kỳ ai còn `CampaignTransferPending` hoặc chưa `IsInputReady` sau `transferSeconds + 20` giây thì gọi `SetPhase(Failed)`.
- **R1-5:** lúc đổi chương, chỉ người chết, hoặc mọi người ở chương Asylum (cabin), mới được dịch chuyển. Khi hết giờ chờ lên xe, chỉ cần một người đã vào xe là đội đi tiếp, và cánh cửa đóng lại sau họ.
- **R1-2:**
  - Owner lấy trực tiếp từ `GetVerifiedCampaignOwner` lúc lưu. Owner rỗng khi lần xác minh duy nhất thất bại, hoặc khi người đã rời phiên không còn record.
  - Audit vòng 1 ghi "xác minh hết hạn". Thực tế xác minh không hết hạn: nó chỉ chạy một lần, và nếu thất bại thì owner rỗng từ đó.
- **D6-01:** `CampaignCheckpoint.Validate` ném `InvalidDataException`. Ngoại lệ này không thuộc `IOException`, nên khối `catch` cũ không bắt được.

## Thay đổi

- File mới `Missions/Runtime/CampaignSessionRules.cs` chứa các luật thuần, có test:
  - `ResolveSaveOwner(live, cached, previous)`
  - `RelocateOnTransfer(cabinChapter, dead, insideBoardingArea)`
  - `EvaluateTransferWait(slow, total, timedOut)`, trả về `Proceed`, `Wait`, `ExcuseSlow` hoặc `Fail`
  - `DebriefRosterSize(insertion, tookPart)`
- `CampaignMissionController.cs`:
  - Thêm ba trường: tập `tookPart` (ai đã từng tham chiến), tập `excusedTransfer`, và bộ nhớ `verifiedOwners`.
  - `TrackPlayers` ghi nhận người tham chiến và owner đã xác minh.
  - Quyền ghi hồ sơ dùng `CombatRoster.IsParticipating`.
  - Debrief dùng `rosterSize` là hợp của insertion và `tookPart`; số sống sót và số lần gục tính theo cùng tập đó. Debrief không thêm dòng thành viên mới.
  - Lúc đổi chương, người ở ngoài vùng lên xe được dịch chuyển. Người chậm được miễn và chuyển sang Spectating, và hồi sinh ở lần đổi chương sau như người vào muộn.
  - Owner lúc lưu đi qua `ResolveSaveOwner`. Khi resume, số slot không khớp được ghi log.
  - `catch` bắt thêm `InvalidDataException`.

Không đổi: UI, scene, prefab, thời gian chờ (`transferSeconds`, `boardingTimeoutSeconds`). Logic chỉ chạy ở server.

## Kiểm chứng

### Edit Mode

[TEST]

- `FPS.Tests.SessionFlowRulesTests` (`Assets/Tests/CampaignRadio/Editor/`): 14/14 pass.
- `CampaignSessionRecoveryTests`: 17/17 pass.

### Play Mode host và client

[PLAYTEST] Host chạy trong Editor, client là bản build `Builds/CampaignPeer/FPS.exe`. Bản sửa chỉ chạy trên server nên client không cần build lại. Script kiểm tạm được xóa sau khi chạy. Kết quả: **Passed** (193 s, một lượt).

1. **R1-1:**
   - Xóa client khỏi danh sách insertion, để client giống một người vào muộn còn sống.
   - Cho host chết, rồi đưa client tới cạnh hồ sơ `FactoryProcedure`.
   - Client gửi yêu cầu ghi hồ sơ qua RPC thật của mình, và server chấp nhận.
   - Debrief: 1/2 sống sót. Client được tính vào cả số sống sót lẫn tổng số người.
2. **R1-5:**
   - Đặt Tank Factory là đã hạ, đưa host vào vùng lên xe, còn client ở lại cạnh hồ sơ.
   - Sau 33,9 s đội tới Northbridge. Client còn sống và đứng đúng tại một điểm đến (0,00 m).
3. **R1-4:**
   - Cả hai vào cabin Northbridge.
   - Script tăng serial chuyển cảnh trên server mỗi frame, nên xác nhận của client không bao giờ khớp.
   - Sau 26,8 s client được miễn và chuyển sang Spectating. Log server ghi rõ người chơi và client nào.
   - Host tới Lab ở pha Exploring, đội không Failed. Client tự thấy mình đang Spectating.

Sau lượt chạy, GameScene sạch (`isDirty: false`), không còn tiến trình client. File checkpoint đã được khôi phục về bản trước khi chạy.

## Ghi chú và giới hạn

- **R1-2 và D6-01 chưa chạy Play Mode.** Spec chỉ yêu cầu ba ca trên. Luật chọn owner có test Edit Mode; phần catch dựa trên code.
- **R1-4:** người chậm chỉ quay lại ở lần đổi chương sau. Nếu họ xác nhận muộn vài giây thì vẫn phải xem cho hết chương. Đây là lựa chọn trong spec, đổi được nếu cần.
- **Debrief:** `rosterSize` giờ có thể lớn hơn số dòng thành viên, vì người vào muộn được đếm nhưng chưa có dòng riêng.
- **Chưa có playtest người thật** với người vào muộn và mạng chậm thật (G4).

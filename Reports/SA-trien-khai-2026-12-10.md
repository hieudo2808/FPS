# Triển khai nhận thức tình huống (SA): A1–A4, B1–B2

Ngày 10/12/2026 · Nhánh `main`, chưa commit · Thực hiện theo [kế hoạch cuối](SA-ke-hoach-trien-khai-2026-12-09.md) và [mẫu đã duyệt](SA-chi-bao-huong-mockup-2026-12-09.png).

## Tóm tắt

Cả 6 mục đã có code và test EditMode đạt. Ảnh trong game hiện có cho A1 và A2 khi chơi solo. Phần co-op (A1 khi chơi co-op, B1, B2) chưa có ảnh: test chụp đã viết sẵn, nhưng còn chờ build client phụ (xem mục "Còn lại").

| Mục | Trạng thái | Bằng chứng |
|---|---|---|
| A1. Cung đỏ khi bị đánh | Xong code, test, ảnh solo | [SA-A1-2026-12-09/review-1080p.png](SA-A1-2026-12-09/review-1080p.png), 16/16 test |
| A2. Cung trắng khi zombie đuổi | Xong code, test, ảnh solo | [SA-A2-2026-12-09/review-1080p.png](SA-A2-2026-12-09/review-1080p.png), 7/7 test |
| A3. Âm thanh zombie khi đuổi | Xong code, test | 3/3 test, chưa nghe thử |
| A4. Camera nghiêng theo hướng đòn | Xong code, test | 5/5 test, chưa thử cảm giác |
| B1. Viền đồng đội xuyên tường, tag tên và khoảng cách | Xong code, test | 13/13 test (chung với B2) |
| B2. Icon đồng đội gục | Xong code, test | Như trên |

## Từng mục

### A1. Cung đỏ khi bị đánh

- **Code:** [HUDManager.cs](../Assets/FPS/Features/UI/Runtime/HUDManager.cs) và [EdgeIndicatorLayout.cs](../Assets/FPS/Features/UI/Runtime/EdgeIndicatorLayout.cs).
- **Hành vi:**
  - Hiện cả khi chơi solo lẫn co-op.
  - Cung `DamageIndicator.png` nằm sát mép màn hình theo hướng đòn, có vết đỏ nhòe phía sau.
  - Rõ 1 giây rồi mờ dần 0,5 giây.
  - Các đòn lệch nhau dưới 45° dùng chung một cung, tối đa 4 cung cùng lúc.
- **Kích thước:** theo yêu cầu của bạn ngày 09/12, cung đã thu từ 624 px xuống khoảng 250 px ở 1080p.
- **Sát thương nhiễm trùng:** giữ lớp đỏ nhạt 8% ở cả 4 cạnh, không có mũi nhọn. Trên ảnh, lớp này gần như không thấy (suy luận từ ảnh `infection-*`).
- **Vết nhòe sau đợt cắt code:** ngày 10/12, bên rà soát code đã chuyển 4 vết nhòe thành đối tượng dựng sẵn trong GameScene (`DirectionalDamageStain0..3`). Tôi đã kiểm trong file scene: cả 4 đã được gắn vào `HUDManager`, ảnh dùng sprite `DamageVignette`. Chưa chụp lại sau thay đổi này.

### A2. Cung trắng khi zombie đuổi

- **Code:** [ThreatProximity.cs](../Assets/FPS/Features/UI/Runtime/ThreatProximity.cs) và [HUDManager.ThreatCues.cs](../Assets/FPS/Features/UI/Runtime/HUDManager.ThreatCues.cs).
- **Luật báo** (máy người chơi tự ước lượng, không thêm dữ liệu gửi qua mạng):
  - Zombie đang chạy, trong 8 m, lại gần nhanh hơn 0,5 m/s và ở ngoài khung hình.
  - Hoặc zombie đang vồ, trong 3 m và ở ngoài khung hình.
- **Hiển thị:** gộp theo hướng. Độ đậm 70% với 1 con, 85% với 2 con, 100% từ 3 con trở lên. Cung nháy 1,6 lần mỗi giây. Nếu cùng hướng có cung đỏ thì cung đỏ được ưu tiên.
- **Quyết định của bạn (09/12):** giữ quầng trắng như mẫu, không thêm nền tối, vì sau này ánh sáng sẽ tối hơn. Trên nền đất sáng hiện tại, cung trắng vẫn khó thấy.
- **Đã kiểm trên log:** zombie bị kẹt đường đứng yên ở 7 m thì không bị báo. Đây là đúng luật.

### A3. Âm thanh zombie khi đuổi

- **Code:** [EnemyVoice.cs](../Assets/FPS/Features/Characters/Enemies/Runtime/EnemyVoice.cs).
- **Sự kiện âm thanh mới:**
  - `Zombie_Aggro` dùng clip `zombie_attack`, cao độ 0,82–0,92, nghe xa 30 m.
  - `Zombie_Footstep` dùng clip tiếng chân người chơi, cao độ 0,78–0,88, nghe xa 18 m.
- **Tiếng gầm:** phát khi zombie chuyển từ đứng yên sang chạy, trong 30 m. Mỗi con cách nhau ít nhất 8 giây; cùng lúc tối đa 3 tiếng.
- **Tiếng chân:** nhịp chân tính theo tốc độ mà máy đó thấy, từ 0,28 đến 0,6 giây mỗi bước. Chỉ 4 zombie gần nhất đang chạy được phát tiếng; danh sách tính lại mỗi 0,25 giây.
- **Prefab đã gắn:** Copzombie, Zombiegirl, ZombieMale_AAB, ZombieMale_AAB_BodyParts, ZombieRig. Tank, Infector và Screamer giữ nguyên.
- **Thiếu asset:** chưa có clip riêng cho zombie chạy hoặc thở. Nếu nghe thử thấy không hợp thì cần tìm asset, và việc này phải được duyệt trước.

### A4. Camera nghiêng theo hướng đòn

- **Code:** [DamageTilt.cs](../Assets/FPS/Features/Characters/Player/Runtime/DamageTilt.cs) và [MouseMovement.cs](../Assets/FPS/Features/Characters/Player/Runtime/MouseMovement.cs).
- **Hướng nghiêng:**
  - Bị đánh từ trái thì đầu nghiêng sang phải 5°, từ phải thì ngược lại.
  - Bị đánh từ sau thì chúi về trước 2,5°, từ trước thì ngửa ra sau.
- **Thời gian:** đạt đỉnh sau 0,05 giây, trả về chậm dần trong 0,35 giây.
- **Bị đánh liên tiếp:** đòn mới chỉ làm mới hướng, không cộng dồn. Tối đa 8°.
- **Độ mạnh theo sát thương:**
  - Zombie thường (10/100 máu): mức 1.
  - Tank đấm (50): mức 1,5.
  - Tank dậm (25): khoảng 1,36.
- **Khác với trước:** bỏ phần xoay ngang 1,4°. Đòn không rõ hướng hất camera lên 2,5°, trước đây là 3,8°.
- **Đường bắn:** `AimDirection` vẫn dùng góc nhìn gốc, không cộng phần nghiêng (đã đọc code). Chưa có test tự động cho ý này và cho ý "không cộng dồn".

### B1. Viền đồng đội xuyên tường, tag tên và khoảng cách

- **Code:** [TeammateCue.cs](../Assets/FPS/Features/UI/Runtime/TeammateCue.cs) và [SquadHUD.Teammates.cs](../Assets/FPS/Features/UI/Runtime/SquadHUD.Teammates.cs).
- **Viền:**
  - QuickOutline ở chế độ `OutlineHidden`, màu `#86EFAC`, nét 3 px.
  - Chỉ gắn lên mesh thân nhân vật nhìn từ ngoài (SkinnedMeshRenderer), không gắn lên tay góc nhìn thứ nhất.
  - Chuyển sang cam khi đồng đội gục. Tắt khi đồng đội chết, đang xem trận hoặc mất kết nối.
- **Tag:** chữ trên màn hình dạng `Sage  24 m`, hiện khi đồng đội xa hơn 15 m hoặc bị khuất. Mỗi 0,2 giây kiểm tra lại một lần xem có bị che không.
- **Thay đổi ngoài dự kiến:**
  - QuickOutline vốn nằm trong Assembly-CSharp. Tôi đã thêm `QuickOutline.asmdef` và tham chiếu tới nó trong [FPS.asmdef](../Assets/FPS/FPS.asmdef).
  - Lớp `Outline` được bọc vào `namespace QuickOutline`, vì nếu không nó che mất `UnityEngine.UI.Outline` mà `HUDManager` đang dùng.

### B2. Icon đồng đội gục

- **Code:** cùng file với B1.
- **Hành vi:**
  - Đồng đội gục có icon `Health.png` màu cam, kèm tên và khoảng cách ngay dưới.
  - Icon hiện cả khi bị tường che.
  - Nếu đồng đội ở ngoài khung hình, icon bám viền màn hình qua `HudMarkerProjection.Project`.
  - Icon né hai khối HUD ở góc dưới bằng `HudMarkerProjection.TryAvoidHud`. Chưa né tracker nhiệm vụ và phụ đề như dấu nhiệm vụ.
- **Scene:** gắn sprite vào `SquadHUD.downedIcon` trên đối tượng `CampaignSystems` trong GameScene. Diff scene chỉ có dòng đó.
- **Rủi ro:** `Health.png` chỉ 32×27 px, cần ảnh 4K để biết có mờ không.

## Test EditMode (lần chạy cuối, 10/12)

| Lớp test | Kết quả |
|---|---|
| `EdgeIndicatorLayoutTests` | 16/16 |
| `ThreatProximityTests` | 7/7 |
| `ChaseAudioTests` | 3/3 |
| `DamageTiltTests` | 5/5 |
| `TeammateCueTests` | 13/13 |
| `PlayerDamageFeedbackTests` | 1/1 |
| `TechBatch1Tests` | 18/18 |
| `IpCreditsTests` | 12/12 |
| `AudioContentTests` | 4/5 |

Test hỏng trong `AudioContentTests` là `EveryEventHasClipsAndEveryClipFolderHasASourceNote`. Nó hỏng vì `Audio/Content/Weapons/SOURCE.md` và `Audio/Content/Player/SOURCE.md` đã bị xoá khỏi thư mục làm việc trước phiên này. SA không xoá hai file này.

## Còn lại

1. **Kiểm co-op bằng host và client.** Test chụp `AudioVisualCapture.CaptureSquadCuesCoop` đã viết sẵn ([AudioVisualCapture.EdgeCues.cs](../Assets/Tests/Audio/PlayMode/AudioVisualCapture.EdgeCues.cs)). Ảnh sẽ ghi vào `Reports/SA-coop-2026-12-10/`.
   - Phía host chụp ở 1080p và 4K:
     - Đồng đội ở xa.
     - Sau một bức tường tạm.
     - Gục sau tường.
     - Gục ở ngoài khung hình.
     - Host bị đánh khi chơi co-op.
   - Client tự chụp hai ảnh 960×540: nhìn host, và bị đánh từ sau.
   - **Bị chặn:** bên rà soát code đã xoá chưa commit `CampaignPeerProbe.cs`, `CampaignPeerBuild.cs`, `BuildIdentityWriter.cs` và `BuildIdentity.cs`. Bản client cũ build ngày 09/12 nhiều khả năng lệch với code mạng hiện tại (suy luận, chưa thử).
   - **Bạn đã chốt:** xoá bản build cũ, dùng bản mới, và để bước build sau cùng. Khi đến bước đó: tạm khôi phục 4 file trên từ git, build lại client, chạy test, rồi xoá lại 4 file.
2. **Nghe thử A3, thử cảm giác A4** trong game.
3. **Ảnh "trước khi sửa":** đã bỏ sót ngay từ đầu, chỉ có mẫu đã duyệt để so sánh.
4. **Commit:** chưa commit. Diff đang lẫn rất nhiều thay đổi của bên rà soát code, nên khi commit cần chọn đúng file của SA.

## Quy tắc đã áp dụng

- `AGENTS.md`:
  - Dùng Unity-Skills để đọc trạng thái Editor và gắn tham chiếu.
  - Save Gate trước và sau mỗi lần sửa Editor và chạy test: GameScene sạch.
  - Một lần GameScene có thay đổi chưa lưu của bên khác thì tôi dừng và báo, không lưu hộ.
  - Chỉ dùng asset có sẵn.
  - Tag là chữ trên màn hình, không dùng chữ nổi trong không gian 3D.
  - Chưa vào Play Mode khi chưa được phép.
  - Báo cáo viết bằng tiếng Việt, đặt trong `Reports/`.
- Hướng dẫn chung: chạy nền, không giành focus. Client phụ chạy với cửa sổ ẩn.
- Universal Dev Kit: kiểm chứng trước khi báo xong.

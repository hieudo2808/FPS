# Kế hoạch triển khai: nhận thức tình huống (bản cuối)

Ngày 09/12/2026 · Nhánh `main` · Đi kèm [SA-chi-bao-huong-2026-12-09.md](SA-chi-bao-huong-2026-12-09.md) và [mẫu đã duyệt](SA-chi-bao-huong-mockup-2026-12-09.png).

Kế hoạch này gom phần đã duyệt cùng hai nhóm việc thay cho minimap:
- **Nhóm A:** thấy zombie đang đến.
- **Nhóm B:** biết đồng đội ở đâu.

## Quyết định đã chốt

| # | Quyết định |
|---|---|
| 1 | Không làm minimap. |
| 2 | Chỉ báo đỏ khi bị đánh hiện ở **cả solo lẫn co-op**. |
| 3 | Máy người chơi **tự ước lượng** zombie nào đang đuổi mình. Không sửa trạng thái đồng bộ của zombie. |
| 4 | Sát thương không có hướng (nhiễm trùng): 4 cạnh đỏ nhạt, không có mũi nhọn. |
| 5 | Chỉ báo đỏ rõ trong 1 giây, sau đó mờ dần trong 0,5 giây. |
| 6 | Hình dạng chỉ báo dùng asset [DamageIndicator.png](../Assets/FPS/Features/UI/Content/Resources/HudSkin/FPSSample/DamageIndicator.png), đặt sát viền, mũi nhọn chỉ ra ngoài. Nền nhòe bám theo cung. Trắng là zombie đang đến, đỏ là vừa bị đánh. |
| 7 | Viền đồng đội màu xanh lá nhạt `#86EFAC`. |
| 8 | Không tạo asset mới. Chỉ dùng asset có trong project. |

## Nguyên tắc chung

- **Chỉ là phần hiển thị trên máy người chơi.** Server vẫn quyết định sát thương, trạng thái zombie và trạng thái người chơi. Không thêm RPC, không thêm biến đồng bộ.
- Host và client có cùng hành vi. Mỗi máy chỉ hiện chỉ báo của người chơi trên máy đó.
- Dọn sạch mọi chỉ báo khi chết, gục, hồi sinh, kết nối lại hoặc đổi người chơi. Dùng `CombatFeedbackReset` hiện có.
- Màu theo quy tắc của project: đỏ là nguy hiểm hoặc vừa bị đánh, cam là hành động ngay (đồng đội gục), trắng là thông tin.

## Nhóm A · Thấy zombie đang đến

### A1. Chỉ báo đỏ khi bị đánh

**File:** [HUDManager.cs](../Assets/FPS/Features/UI/Runtime/HUDManager.cs)

- Bỏ điều kiện chỉ hiện khi chơi solo ([HUDManager.cs:941](../Assets/FPS/Features/UI/Runtime/HUDManager.cs:941)).
- Thay cách đặt chỉ báo ở 4 góc ([HUDManager.cs:966](../Assets/FPS/Features/UI/Runtime/HUDManager.cs:966)) bằng cách đặt sát viền:
  - Chiếu hướng nguồn sát thương lên một hình elip sát mép khung an toàn của màn hình.
  - Xoay sprite để mũi nhọn chỉ ra ngoài.
  - Khoảng cách tới viền và kích thước lấy theo mẫu đã duyệt, quy đổi theo canvas tham chiếu.
- **Nền nhòe:** đặt một Image dùng [ParticleSoft.png](../Assets/FPS/Features/Survival/Content/Textures/ParticleSoft.png) phía sau cung, kéo dài dọc theo viền, cùng màu với cung.
- **Bỏ chớp đỏ toàn màn hình** cho sát thương có hướng, kể cả bỏ đoạn hạ xuống 0,08 khi chơi solo ([HUDManager.cs:988](../Assets/FPS/Features/UI/Runtime/HUDManager.cs:988)).
- **Sát thương nhiễm trùng hoặc không có nguồn:** dùng lớp `DamageVignette` có sẵn ở độ đậm thấp, tức 4 cạnh đỏ nhạt, không có mũi nhọn.
- **Khi đông zombie:** tối đa 4 chỉ báo. Các cú đánh lệch nhau dưới khoảng 45° gộp vào một chỉ báo và làm mới thời gian của nó.
- **Không đổi:** vignette khi máu thấp và chữ báo Screamer.

### A2. Cảnh báo trắng khi zombie đang đuổi

**File:** một component presentation mới, tạm gọi `ThreatProximityCues`, và [EnemyAI.cs](../Assets/FPS/Features/Characters/Enemies/Runtime/EnemyAI.cs) (thêm một thuộc tính chỉ đọc).

- **Nguồn dữ liệu:** `EnemyAI.PressureRoster`, đã có trên mọi máy từ `OnNetworkSpawn` ([EnemyAI.cs:227](../Assets/FPS/Features/Characters/Enemies/Runtime/EnemyAI.cs:227)). Thêm một thuộc tính chỉ đọc cho biết zombie đang chạy, lấy từ trạng thái đã đồng bộ.
- **Điều kiện** (kiểm 5 lần mỗi giây). Một zombie được tính là đang đuổi khi đủ cả 4 điều kiện:
  - còn sống và đang chạy;
  - cách người chơi không quá 8 m;
  - hướng di chuyển về phía người chơi, tính từ thay đổi vị trí giữa hai lần kiểm;
  - nằm ngoài tầm nhìn của camera, có chừa thêm một biên nhỏ.
- **Hiển thị:**
  - Cùng sprite và cách đặt như A1, màu trắng, có mũi nhọn, nháy khoảng 1,6 lần mỗi giây.
  - Gộp theo hướng, tối đa 4 chỉ báo.
  - Độ đậm theo số zombie trong cùng hướng: 1 con thì nhạt, 3 con trở lên thì đậm nhất.
- Nếu cùng hướng có cả chỉ báo đỏ thì chỉ báo đỏ được ưu tiên.

### A3. Âm thanh zombie khi đuổi

**File:** [EnemyVoice.cs](../Assets/FPS/Features/Characters/Enemies/Runtime/EnemyVoice.cs)

- **Lúc zombie chuyển sang đuổi:** phát một tiếng gầm 3D, dùng clip `zombie_idle` hoặc `zombie_attack` có sẵn, đổi cao độ ngẫu nhiên.
- **Trong lúc chạy:** phát tiếng chân theo nhịp di chuyển. Tận dụng clip tiếng chân có sẵn (`QaAudio/footstep_*`) với cao độ thấp hơn tiếng chân người chơi.
- **Giới hạn:** trên mỗi máy, chỉ **4 zombie gần nhất** đang đuổi được phát tiếng chân. Các con còn lại im lặng.
- **Thiếu asset:** project không có clip riêng cho zombie chạy hoặc thở. Nếu nghe thử thấy không hợp, cần tìm asset thật, và việc này phải được bạn duyệt trước.

### A4. Camera nghiêng theo hướng đòn

**File:** [MouseMovement.cs](../Assets/FPS/Features/Characters/Player/Runtime/MouseMovement.cs)

- **Hiện tại** ([MouseMovement.cs:294](../Assets/FPS/Features/Characters/Player/Runtime/MouseMovement.cs:294)):
  - Mỗi cú đánh luôn hất camera ngửa lên 3,8°, xoay ngang tối đa 1,4°, nghiêng tối đa khoảng 0,9°.
  - Camera trả về đều với tốc độ 12° mỗi giây.
  - Mức độ đã nhân theo tùy chọn chuyển động camera trong Settings (`MotionScale`).

  Báo cáo cũ ghi 0,9° là đã lỗi thời.
- **Đổi thành:**
  - Bị đánh từ trái thì đầu nghiêng sang phải khoảng 5°, từ phải thì ngược lại.
  - Bị đánh từ sau thì camera chúi về trước khoảng 2,5°, từ trước thì ngửa ra sau.
  - Trả về theo đường cong chậm dần trong khoảng 0,35 giây.
- **Giới hạn khi đông:** tổng tối đa 8°. Cú đánh mới trong lúc đang nghiêng chỉ làm mới hướng, không cộng thêm.
- **Tank:** mạnh gấp 1,5 lần zombie thường. Nếu `DamageInfo` không phân biệt được Tank thì dựa vào lượng sát thương.
- **Không đổi:**
  - Đường bắn vẫn đi theo `AimDirection`, vốn dùng góc nhìn gameplay, không bị nghiêng ([MouseMovement.cs:45](../Assets/FPS/Features/Characters/Player/Runtime/MouseMovement.cs:45)).
  - `MotionScale` vẫn có tác dụng.

## Nhóm B · Biết đồng đội ở đâu

### B1. Viền đồng đội xuyên tường

**File:** một component presentation mới gắn vào người chơi phía remote, dùng [QuickOutline](../Assets/ThirdParty/QuickOutline/Scripts/Outline.cs) có sẵn nhưng chưa dùng ở đâu.

- Chỉ áp cho đồng đội, không áp cho người chơi trên máy đó.
- Viền chỉ hiện ở phần bị tường che (chế độ `OutlineHidden`). Màu `#86EFAC`, nét mảnh.
- Khi đồng đội gục: viền chuyển sang cam. Khi chết hoặc mất kết nối: tắt viền.
- Tên và khoảng cách dùng tag trên màn hình qua `HudMarkerProjection`, không dùng chữ nổi trong không gian 3D. Tag chỉ hiện khi đồng đội cách xa hơn 15 m hoặc bị khuất.

### B2. Icon đồng đội gục

**File:** cùng component với B1, hoặc phần dấu trên HUD của [CampaignHUD.cs](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.cs).

- Khi đồng đội ở trạng thái gục: hiện icon [Health.png](../Assets/FPS/Features/UI/Content/Sprites/Survival/Curated/Icons/Health.png) màu cam kèm khoảng cách, ví dụ `12 m`.
  - Icon hiện cả khi bị tường che.
  - Nếu đồng đội nằm ngoài màn hình, icon bám vào viền màn hình.
- Icon tránh đè lên tracker, thanh máu và ô đạn bằng cơ chế tránh HUD sẵn có của `HudMarkerProjection`.
- **Rủi ro:** `Health.png` chỉ có kích thước 32×27, có thể bị mờ ở 4K. Nếu ảnh chụp 4K không đạt, cần tìm asset lớn hơn, và việc này phải được bạn duyệt trước.

## Thứ tự làm

```
A1 → A2   (A2 dùng chung cách hiển thị với A1)
A3        (độc lập)
A4        (độc lập)
B1 → B2   (dùng chung component)
```

1. Chạy Save Gate. Chụp Game view **trước khi sửa** ở 1080p và 4K.
2. A1, rồi A2.
3. A4.
4. A3.
5. B1, rồi B2.
6. Kiểm chứng tổng.

## Kiểm thử

| Phần | Test tự động | Kiểm bằng Play Mode |
|---|---|---|
| A1 | Sửa [PlayerDamageFeedbackTests.cs](../Assets/Tests/HitReaction/Editor/PlayerDamageFeedbackTests.cs): co-op có chỉ báo; vị trí đúng cạnh theo hướng; thời gian 1 + 0,5 giây; sát thương nhiễm trùng không có mũi nhọn; gộp tối đa 4 | Host và client cùng bị đánh từ 4 hướng |
| A2 | Test EditMode cho hàm chọn zombie: khoảng cách, hướng chạy, ngoài tầm nhìn, gộp theo hướng, độ đậm | Zombie đuổi từ sau, trên cả host lẫn client |
| A3 | Test chọn 4 zombie gần nhất được phát tiếng chân | Nghe thử khi đông zombie |
| A4 | Test chiều nghiêng theo hướng, giới hạn 8°, không cộng dồn, `AimDirection` không đổi | Cảm nhận khi bị đánh liên tiếp |
| B1, B2 | Test bật/tắt viền theo trạng thái sống, gục, chết | Client thấy viền host và ngược lại; một người gục thì người kia thấy icon |

**Bằng chứng cần giữ:**
- Ảnh Game view trước và sau ở 1080p và 4K cho 5 tình huống: zombie đến từ sau, bị đánh từ sau, bị đánh từ trái, đông zombie, nền sáng.
- Thêm ảnh viền đồng đội và icon gục.
- Kết quả test Editor.
- Save Gate trước và sau, các scene đã lưu sạch.

**Lưu ý:** Play Mode host và client sẽ mở cửa sổ game và có thể chiếm focus. Tôi sẽ báo trước để bạn chọn lúc chạy.

## Ngoài phạm vi

- Đổi màu chấm nhiệm vụ sang cam.
- Lỗi văng game do Relay. Cần `Player.log`.
- Màu khu đáp trực thăng.
- Minimap.
- Ping cho đội.
- Cảnh báo có hướng cho Tank và Infector.
- Bật khung "Incoming horde".

## Rủi ro

- **A2 báo nhầm:** zombie chạy ngang qua có thể bị tính là đang đuổi. Giảm bằng điều kiện hướng chạy, rồi chỉnh tiếp sau playtest.
- **Cạnh dưới đông chỗ:** chỉ báo phía sau nằm giữa ô máu và ô đạn. Phải kiểm bằng ảnh 1080p và 4K.
- **Hiệu năng của QuickOutline:** viền trên nhân vật có xương có thể tốn GPU. Tối đa chỉ 3 đồng đội nên rủi ro thấp, nhưng vẫn phải đo khi chạy Play Mode.
- **Âm thanh mượn từ clip khác** có thể không hợp với zombie. Đã nêu ở A3.

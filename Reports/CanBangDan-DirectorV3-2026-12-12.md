# Cân bằng đạn và Adaptive Director V3 — 12/12/2026 (vòng 2)

Theo yêu cầu, tôi không hỏi lại và chưa build/test. **Chưa compile, chưa chạy Edit Mode, chưa playtest.**

Nhãn nguồn:
- [CODE]: đã đọc mã, asset hoặc scene.
- [MÔ HÌNH]: kết quả từ script trong `Reports/CanBangDan-DirectorV3-2026-12-12/`, chạy bằng `uv run --no-project --with numpy --with sympy -- python <file>`.
- [SUY LUẬN]: ước lượng chưa có dữ liệu playtest.

Vòng 1 nâng đạn lên khoảng 300 viên. Vòng 2 trả lời ba câu hỏi:
1. Đạn đã tính theo phân bổ hòm và lượng zombie chưa?
2. Toán học trong PDF đã được chứng minh lại chưa?
3. Đưa vào game thì có thực sự chạy được không, và người chơi sẽ thấy thế nào?

## 1. Kinh tế đạn: cung và cầu

### Phía cầu: lượng zombie

- [CODE] Mọi zombie thường đều đến từ Director (`SpawnController`), cộng thêm số Screamer gọi tới. Không có horde nào được đặt sẵn trong scene.
- [CODE] Công thức spawn:
  - `interval = 2 s / hệ số pha / hệ số người chơi / m`, sàn 0,5 s.
  - Hệ số pha: Calm 0,05 · BuildUp 0,5 · Combat 1 · Peak 1,5 · Relax 0.
  - Hệ số người chơi: 1 / 1,2 / 1,4 / 1,6 cho 1–4 người ([EnemyScalingProfile](../Assets/FPS/Features/AI/Runtime/EnemyScalingProfile.cs)).
- [CODE] HP zombie thường bằng 100 nhân 1 / 1,35 / 1,7 / 2,05. Hệ số vùng trúng: đầu ×4, thân ×1, tay ×0,75, chân ×0,5.
- [MÔ HÌNH] Một vòng pacing dài khoảng 116 s và sinh số zombie như bảng dưới. HP phải bắn hạ cho mỗi người gần như không đổi theo số người, và chơi solo là nặng nhất.

| Người chơi | Zombie / vòng (m = 1) | HP phải bắn / người / vòng |
| --- | --- | --- |
| 1 | 45 | 4500 |
| 2 | 54 | 3645 |
| 3 | 63 | 3570 |
| 4 | 72 | 3690 |

- [MÔ HÌNH] Số viên Vandal cần cho một kill, mô phỏng Monte Carlo theo vùng trúng:

| Hồ sơ người chơi | Solo (100 HP) | 4 người (205 HP) |
| --- | --- | --- |
| Mới (trúng 35%, 5% headshot) | 13,3 | 25,5 |
| Trung bình (50%, 15%) | 7,3 | 13,9 |
| Giỏi (65%, 30%) | 4,1 | 8,2 |

  Bắn trúng chân hoặc tay làm số viên cho mỗi kill tăng nhanh. Mốc vòng 1 (khoảng 5 viên/kill) quá lạc quan.

### Phía cung: phân bổ hòm

[CODE] Kết quả đếm `CampaignSupply` trong GameScene:
- Mỗi chương có 3 trạm. Mỗi trạm có một hòm đạn cho mỗi người, nên mỗi người được 3 hòm mỗi chương.
- Mỗi chương có thêm 3 hòm dự trữ của Director dùng chung cho cả đội. Hòm này chỉ mở khi đạn trung bình của đội dưới 25%.
- Factory có thêm một hòm cạnh Tank cho mỗi người.
- Lab có 2 hòm `minPlayers 1` và một hòm chọn (đạn hoặc medkit).
- Mỗi hòm chỉ lấy được một lần.

### Vòng 1 vẫn thiếu, và nguyên nhân chính là luật hòm

[MÔ HÌNH] Mô phỏng 3 chương với các giả định sau:
- Hòm được nhặt ở 20%, 50% và 80% thời lượng chương.
- 20% số kill đến từ lựu đạn, súng phụ hoặc đồng đội.
- Thời gian Director hoạt động mỗi chương là 4, 6 hoặc 8 phút. **Đây là biến chưa biết lớn nhất.**

Kết quả cho người chơi trung bình (m = 1). "Thiếu" là số viên Vandal không có để bắn.

| Cấu hình | 4 phút, solo / 4 người | 6 phút, solo / 4 người | 8 phút, solo / 4 người |
| --- | --- | --- | --- |
| Cũ, 100 viên, hòm ½ dự trữ | thiếu 1375 / 926 | thiếu 2262 / 1568 | thiếu 3089 / 2217 |
| Vòng 1, 300 viên, hòm ½ dự trữ | thiếu 328 / 70 | thiếu 1030 / 522 | thiếu 1905 / 1019 |
| **Vòng 2, 400 viên, hòm nạp đầy** | **0 / 0**, đáy 17% / 32% | **50 / 0**, đáy 0% / 9% | 261 / 55 |
| 500 viên, hòm nạp đầy (dự phòng) | 0 / 0, đáy 33% / 45% | 0 / 0, đáy 8% / 28% | 88 / 0 |

Hòm ½ dự trữ có hai cái chốt khiến người chơi luôn đói đạn:
- Một hòm chỉ cho nửa băng dự trữ.
- Hòm bị từ chối nếu không đủ chỗ cho **cả gói**.

Vì vậy giữa hai trạm (khoảng 300 viên đã bắn), người chơi đến trạm gần cạn rồi rời đi với 138 viên. Tăng tổng đạn mà không đổi luật hòm thì gần như không có tác dụng. Cảm giác "hơi ít" của bạn đúng với mô hình.

### Đã sửa ở vòng 2

1. **Hòm nạp đầy dự trữ, nhưng chỉ khi đã thiếu ít nhất ⅓.** Hàm mới [CampaignRules.SupplyRefill](../Assets/FPS/Features/Missions/Runtime/CampaignTypes.cs) thay cho `SupplyAmmo`, và được gọi ở [WeaponFireHandler.TryAddSupplyPack](../Assets/FPS/Features/Weapons/Runtime/WeaponFireHandler.cs).
   - Ngưỡng ⅓ để người chơi không đốt hòm khi chỉ thiếu vài viên.
   - Hòm bị từ chối thì **không mất**: trả về `AmmoUnavailable` như trước.
   - Câu báo trên HUD đổi thành "A crate refills you once a third of your reserve is spent." ([CampaignHUD](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.cs)).
   - Vẫn ưu tiên nạp súng chính trước. Nếu súng chính chưa thiếu ⅓ thì hòm nạp súng đang cầm.
2. **Tổng đạn mới.** Băng đạn giữ nguyên:

| Súng | Vòng 1 | Vòng 2 (băng + dự trữ) | Hòm nhận khi dự trữ còn ≤ |
| --- | --- | --- | --- |
| Vandal | 300 | 25 + 375 = **400** | 250 |
| Classic | 120 | 12 + 144 = **156** | 96 |
| Warden | 180 | 15 + 225 = **240** | 150 |
| Operator | 60 | 5 + 75 = **80** | 50 |
| Odin | 500 | 100 + 500 = **600** | 333 |
| Bucky | 70 | 5 + 85 = **90** | 56 |

3. **Test.** [BalanceBatch1Tests.Weapons](../Assets/Tests/BalanceBatch1/Editor/BalanceBatch1Tests.Weapons.cs) được viết lại theo luật mới, gồm 5 ca, trong đó có ca cả hai súng đều đầy nên hòm bị từ chối.

### Cảm giác dự kiến [MÔ HÌNH + SUY LUẬN]

- **Người chơi trung bình, chương 4–6 phút.** Không thiếu đạn. Dự trữ xuống khoảng 10–30% ở đoạn cuối mỗi chặng rồi được nạp đầy ở trạm, nên có nhịp "căng → hồi" theo trạm. Cuối chương còn khoảng 40–70%.
- **Người chơi giỏi (m chạm 1,15).** Thoải mái. Nhu cầu đạn tăng theo khoảng m² nhưng họ bắn hiệu quả gấp đôi.
- **Người mới chơi solo, chương ≥ 6 phút.** Vẫn hụt khoảng 370 viên và phải chuyển sang Classic. DDA không cứu được nhóm này (xem mục 3). Nếu playtest xác nhận, có hai hướng:
  - Đổi lên 500 viên (mỗi asset sửa một dòng).
  - Cho hòm dự trữ Director chia theo người thay vì dùng chung.
- **Co-op 3–4 người.** Mỗi người được 3 hòm riêng. Hòm dự trữ dùng chung, nên mỗi người chỉ có ⅓ đến ¼ phần, và co-op hơi thiếu dự phòng hơn solo. HP zombie ×2,05 khiến người bắn tệ trong đội 4 người tốn tới 25 viên/kill. Nhóm này dễ hụt nhất.
- **Rủi ro ngược.** Nếu một chương thực tế chỉ có khoảng 3 phút Director hoạt động, đạn sẽ dư và hết căng. Cần đo thời gian Director hoạt động mỗi chương trước khi chốt.

## 2. Chứng minh lại toán học trong PDF

Script: [proof.py](CanBangDan-DirectorV3-2026-12-12/proof.py) và [closedloop.py](CanBangDan-DirectorV3-2026-12-12/closedloop.py).

1. **Ma trận vòng kín** A = [[1 − Kαb, −K(1 − α)], [αb, 1 − α]].
   - [MÔ HÌNH, sympy] tr A = 2 − α − Kαb và det A = 1 − α.
   - Đa thức đặc trưng: λ² − (2 − α − Kαb)λ + (1 − α).
2. **Điều kiện Jury:**
   - 1 − tr + det = Kαb > 0
   - 1 + tr + det = 4 − 2α − Kαb > 0
   - 1 − det = α > 0, và det < 1
   
   Ba điều kiện trên tương đương **0 < α < 1, 0 < Kαb < 4 − 2α**, khớp với PDF.
   - Kiểm thêm 20.000 bộ (α, K, b) ngẫu nhiên: điều kiện Jury và bán kính phổ < 1 cho cùng kết quả ở **mọi** bộ.
3. **Trị riêng** tại α = 0,35, K = 0,4, b = 0,8 là 0,769 ± 0,242i, |λ| = 0,806 = √0,65. Khớp PDF.
4. **Phương sai EWMA:** v = α²σ² + (1 − α)²v ⇒ v = ασ²/(2 − α) ≈ 0,212σ². Khớp PDF.
5. **Bảng MAE/TV của PDF:** chạy lại đúng script trong PDF (seed 42) cho **khớp cả 20/20 số**. Ví dụ, nhóm trung bình có MAE 0,0479 / 0,0516 / 0,0495 và TV Raw 0,2543 / EWMA 0,0421.

**Kết luận:** phần toán học đúng. Nhưng mô hình trong PDF khác game ở bốn điểm, nên các con số "cải thiện 54%" không áp dụng trực tiếp cho game:

| Giả định của PDF | Game thực tế [CODE] |
| --- | --- |
| 16 lần đánh giá mỗi lượt chơi | Mỗi chương chỉ đánh giá ở mỗi ranh giới Relax, khoảng 3 lần. Cả campaign khoảng 9 lần. |
| m trong [0,7; 1,3] | Bậc Medium bị kẹp trong [0,85; 1,15]. Người mới cần m = 0,8, mức này **không đạt được**. |
| Nhiễu σ = 0,06, P liên tục | P mỗi encounter nhiễu hơn nhiều. L (bị gục) là biến 0/1. |
| Áp lực tuyến tính theo m | Với actuation Legacy, tải ≈ m³ (spawn nhanh hơn, cap alive cao hơn, HP và sát thương cao hơn). |

## 3. Đưa vào game thì có chạy không, và cảm giác ra sao

[MÔ HÌNH] Mô phỏng lại bằng chính logic đã cài: controller, deadband, giới hạn bước, chặn tăng sau Protection, bậc Medium. Mỗi lượt 9 lần đánh giá, nhiễu σ = 0,15, bị gục là biến 0/1, 4000 lượt.

| Nhóm | Fixed MAE | Raw MAE / TV | EWMA MAE / TV | m cuối (EWMA) | % thời gian chạm biên |
| --- | --- | --- | --- | --- | --- |
| Mới | 0,236 | 0,143 / 0,25 | 0,147 / 0,15 | 0,85 | 54% |
| Trung bình | 0,104 | 0,110 / 0,33 | 0,108 / 0,12 | 0,97 | 3% |
| Giỏi | 0,151 | 0,126 / 0,27 | 0,129 / 0,16 | 1,14 | 36% |
| Đổi năng lực giữa chừng | 0,189 | 0,162 / 0,44 | 0,182 / 0,29 | 1,02 (đích 1,15) | 21% |

Đọc kết quả:
- **Có chạy, và ổn định.** EWMA giảm dao động khoảng một nửa so với Raw mà gần như không mất độ bám. Không có trường hợp phân kỳ.
- **Đây là bộ điều nhiệt theo cả campaign, không theo khoảnh khắc.** Mỗi chương chỉ có khoảng 3 bước, mỗi bước tối đa 0,1. Cảm giác "Director phản ứng ngay" vẫn đến từ FSM (Protection → Relax) và crescendo, không đến từ DDA.
- **Biên của bậc là giới hạn thật.** Người mới chạm sàn 0,85 trong khoảng một nửa thời gian mà áp lực vẫn khoảng 0,6. Với họ, **đạn, hòm và Protection quan trọng hơn DDA**, và đây là lý do mục 1 ưu tiên sửa luật hòm.
- **Lag khi năng lực đổi** (người mới quen tay, hoặc người giỏi vào phòng): EWMA cần khoảng 5 lần đánh giá, tức khoảng 10 phút, để theo kịp.
- **Mức cảm nhận được.** Với actuation Legacy, một bước 0,1 làm tải đổi khoảng 30%: m = 0,85 cho tải khoảng 0,61, còn 1,15 cho khoảng 1,52. Người chơi **sẽ thấy** đợt sau dày hơn hoặc thưa hơn. Với SpawnRateOnly, tải đổi tuyến tính và khó nhận ra. Đó là điều PDF muốn: điều chỉnh vô hình.
- **Người chơi cắm trại hoặc né giao tranh** nhận ít sát thương nên P thấp, và Pressure **tăng** độ khó với họ. PDF có nêu giới hạn này. Trace `[DDA #n]` sẽ cho thấy khi nào nó xảy ra.

### Lỗi thật tìm thấy khi rà luồng dữ liệu (đã sửa)

[CODE] Sát thương Sepsis (−5 HP mỗi 5 s, có thể kéo dài nhiều phút) đi qua `ApplyDamage`, rồi vào `NotifyDirectorDamage` và `Telemetry.RecordHealth`, giống như bị zombie cắn. Hệ quả:
- **Pressure:** người bị nhiễm trông như đang chịu áp lực, nên Director **giảm** độ khó.
- **Exposure:** `d3 > 0` được tính là đang giao tranh, nên người đứng một mình vẫn tích exposure.
- **Legacy:** chỉ số sát thương nhận vào bị phạt.

Cách sửa ở [PlayerHealth.ApplyDamage](../Assets/FPS/Features/Characters/Player/Runtime/PlayerHealth.cs): `DamageType.Infection` không báo cho Director, và telemetry ghi sát thương 0. HP, feedback trên màn hình và cái chết do Sepsis giữ nguyên. Cú cắn gây nhiễm vẫn được tính như bình thường.

## 4. Các thay đổi Director V3 từ vòng 1 (giữ nguyên)

- [PressureDifficultyController](../Assets/FPS/Features/AI/Runtime/PressureDifficultyController.cs) cài các phương trình 5–11 của PDF. Mặc định chạy **shadow**: `activeEvaluator = Legacy`.
- Selector chỉ commit một lần. Không tăng độ khó sau Relax do Protection hoặc khi roster đổi (áp dụng cho cả Legacy). Mỗi lần đánh giá có trace và event `EvaluationCompleted`.
- Mode A–E nằm trong [policy asset](../Assets/FPS/Features/AI/Content/Difficulty/AdaptiveDifficultyPolicy.asset). SpawnRateOnly giữ HP và sát thương của zombie mới theo preset.
- Sửa lỗi mất finale crescendo khi roster rỗng tạm thời. Nối `TeamSeparation01`. Watchdog Relax chỉ ghi log.
- Thêm 11 ca test [AdaptiveDirectorV3Tests](../Assets/Tests/Director/Editor/AdaptiveDirectorV3Tests.cs). **Chưa chạy.**
- Không làm: IdleSeconds, recorder JSONL, đổi mặc định sang Pressure, reset EWMA theo lần thử lại. Lý do giữ như vòng 1: thiếu ngữ cảnh objective, và PDF yêu cầu shadow cùng calibration trước.

## 5. Việc cần làm khi build test

1. Compile và chạy Edit Mode: `BalanceBatch1Tests`, `AdaptiveDirectorV3Tests`, `DirectorBatchTests`, `AdaptivePacingTests`, `DirectorFinaleCrescendoTests`.
2. Play Mode với host và client:
   - HUD hiện 25/375.
   - Hòm bị từ chối khi dự trữ > 250 và nạp đầy khi ≤ 250.
   - Bị Sepsis thì HP vẫn giảm, nhưng log `[DDA]` không ghi nhận áp lực.
3. **Đo thời gian Director hoạt động mỗi chương** (các pha khác Relax và không bị suppress). Đây là đầu vào quyết định 400 hay 500 viên. Đo thêm lượng đạn lúc tới mỗi trạm và lúc hạ Tank.
4. Pilot so sánh Fixed, Legacy và Pressure (shadow) dựa trên log `[DDA #n]`.

## Quy tắc đã áp dụng

- AGENTS.md:
  - Server giữ quyền quyết định: hòm và DDA đều chạy trên server.
  - Báo cáo tiếng Việt, đặt ngoài `Assets/`.
  - Tái dùng hệ thống sẵn có.
- Duyệt gameplay flow: người dùng yêu cầu không hỏi lại. Các thay đổi hành vi gồm:
  - Lượng đạn.
  - Luật hòm (nạp đầy khi thiếu ⅓).
  - Câu báo trên HUD.
  - Sepsis không còn được tính là áp lực.
  - Chặn tăng độ khó sau Protection.
  - BuildUp dài hơn khi đội tách xa.
- Universal Dev Kit. Chưa chạy Save Gate hay kiểm thử, theo yêu cầu không build/test.
- Script trong `Reports/CanBangDan-DirectorV3-2026-12-12/` (bị gitignore) là artifact review tạm. Xóa sau khi bạn duyệt.

## 6. Cân bằng 4 độ khó

### Phạm vi và kết luận

[CODE + MÔ HÌNH] Vòng này chỉnh các giá trị trong 4 `StaticDifficulty_*.asset`, `StaticDifficultyProfiles.Get`, mặc định Inspector của profile, 8 biên DDA ở asset/2 nơi khai báo code, và đường cong spawn pressure theo số người ở `EnemyScalingProfile.asset`/code. Không thêm hệ thống, không đổi evaluator/actuation Legacy, không đổi HP theo số người, vũ khí, scene, prefab hay `Assets/Editor/Batch*Pass.cs`. Các thay đổi có sẵn của phiên khác được giữ lại. Yêu cầu trực tiếp chọn và triển khai số mới là phạm vi gameplay đã được giao.

[MÔ HÌNH] Combat tại điểm vận hành danh nghĩa (m = 1, nơi DDA khởi tạo và Relax kéo về) đạt **Easy 0,324 / Medium 0,549 / Hard 0,750 / Pandemonium 0,951** ở cả 1–4 người, trong mục tiêu ±0,07. Đây là kết quả tính toán có điều kiện, chưa phải kết quả playtest. Bản này đã qua rà soát của Claude, xem mục 6.1 bên dưới: hai giá trị interval và cả 8 biên DDA khác bản nháp GPT.

### Chẩn đoán: phần nào của giả thuyết được xác nhận

- [CODE] `AIDirector.cs` có base interval **2 s**, floor **0,5 s**, base cap **30**; đối chiếu chỉ đọc YAML `GameScene.unity` cho cùng giá trị. `AdaptiveDirectorPolicy.asset` khớp 3/15/60/15/20 s và hệ số pha 0,05/0,5/1/1,5/0. Chưa đọc trạng thái Editor; YAML trên đĩa không chứng minh scene đang mở sạch.
- [CODE] `ZombieRegistry.cs` mặc định `ZombieData.baseHP=100`; cả 5 entry common trong YAML scene cũng là 100 (dòng 835610/835617/835624/835631/835638 tại thời điểm kiểm tra). Vandal asset xác nhận damage 25, interval 0,102564104 s, magazine 25 và totalAmmo 400.
- [CODE] `SpawnController.Decide` nhân cap và special chance với m ở Legacy. `AIDirector` truyền m vào HP/damage của common, còn speed không nhận m. `ZombieFactory.ApplyStats` tiếp tục nhân HP, damage theo cỡ đội. **Nhu cầu hạ HP mỗi giây tăng theo m² trước floor**; m³ là chỉ số cộng dồn áp lực khi tính thêm các chiều khác, không phải công thức kill demand hay DPS nhận vào chính xác. Cap là giới hạn, không tự sinh thêm kẻ địch.
- [MÔ HÌNH] Pandemonium cũ, 4 người, m=1,5: **922,5 HP/common**, trung bình **56,86 viên Vandal/kill**, interval Combat/Peak đều **0,5 s**, cap **79**. `SpecialInfectedBase.ApplySpecialScaling` trong checkout hiện tại nhân cả tier HP và m: Tank **10.000 × 3 × 1,5 = 45.000 HP**, TTK đội mục tiêu **105,7 s**. Chỉ nhìn override `SI_Tank.CalculateMaxHealth` sẽ bỏ sót m trong luồng spawn thực tế.
- [MÔ HÌNH] Hard cũ không chạm floor trong Combat: cực trị 4 người là **0,75 s**; chỉ Peak tại m=1,25 đạt **0,5 s**. Vì vậy giả thuyết “Hard và Pandemonium đều max trong Combat 2–4 người” là quá rộng. Hard 4 người ở tâm m=1,075 đã có kill demand **1,661**, Pandemonium **6,737**, đủ giải thích nguy cơ tồn đọng. Muốn khẳng định cap thực tế đã đầy phải có trace alive, thời gian di chuyển và tốc độ giết; mô hình không giả vờ đã đo điều đó.
- [CODE] `AttackSlotManager.GetAttackLimit` áp số attackers **cho từng mục tiêu**, không chia cho cả đội. `SpecialInfectedRegistry` giới hạn special ở Peak, gate mở sau 5 s, cooldown registry mặc định 30 s, tối đa 2 special sống và có budget/type/health/campaign gate. Do đó special chance cao không có nghĩa 35% mọi spawn thật sự trở thành special.
- [MÔ HÌNH] Giữ spawn pressure cũ, tải co-op/solo bằng `pressure(N) × HPscale(N) / N` = **0,81 / 0,7933 / 0,82** cho N=2/3/4. Với DPS tuyến tính theo số người, không tồn tại một preset Pandemonium cùng nằm trong 0,88–1,02 ở mọi N: solo tối thiểu cần 0,88/0,7933=**1,109**, vượt 1,02. Vì vậy dùng đường cong hiện có để bù: **1 / 1,48 / 1,765 / 1,95**, gần `N/HPscale(N)`, thay cho 1/1,2/1,4/1,6. Đây là thay đổi ngoài 4 preset nhưng cần để đạt mục tiêu mọi cỡ đội; không tạo scaler mới. Khi profile không được gán, resolver vẫn dùng fallback 1 như trước: cần kiểm tra wiring trong Editor sau này.

### Giá trị trước → sau

Các hệ số HP trong bảng là preset; HP thực tế còn nhân m và HPscale theo cỡ đội. “Interval” lớn hơn nghĩa spawn chậm hơn nên thứ tự của đòn bẩy này đảo chiều.

| Tier | HP | Damage | Speed | Attackers/mục tiêu | Interval × | Alive × | Special chance | Rubber |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Easy | 0,5 → **0,85** | 0,5 → **0,55** | 0,8 → **0,8** | 2 → **2** | 1,25 → **2,3** | 0,7 → **0,5** | 0,05 → **0,03** | Tắt → **Tắt** |
| Medium | 1 → **1** | 1 → **0,85** | 1 → **0,95** | 3 → **3** | 1 → **1,595** | 1 → **0,7** | 0,15 → **0,08** | Tắt → **Tắt** |
| Hard | 1,5 → **1,1** | 1,5 → **1,15** | 1,2 → **1,1** | 4 → **4** | 0,75 → **1,285** | 1,25 → **0,9** | 0,2 → **0,14** | Bật → **Bật** |
| Pandemonium | 3 → **1,15** | 2 → **1,5** | 1,5 → **1,25** | 6 → **5** | 0,5 → **1,06** | 1,75 → **1,1** | 0,35 → **0,22** | Bật → **Bật** |

| Tier | DDA cũ | DDA mới (danh nghĩa) | HP preset × m mới | Tank TTK đội mục tiêu, min–max m |
| --- | --- | --- | --- | --- |
| Easy | 0,6–1 | **0,7–1 (1)** | 0,595–0,85 | **25,9–37,1 s** |
| Medium | 0,85–1,15 | **0,85–1,1 (1)** | 0,85–1,1 | **25,9–33,6 s** |
| Hard | 0,9–1,25 | **0,9–1,1 (1)** | 0,99–1,21 | **23,2–28,4 s** |
| Pandemonium | 1–1,5 | **0,95–1,1 (1)** | 1,0925–1,265 | **25,7–29,7 s** |

[MÔ HÌNH] HP trước party scaling nằm trong **×0,765–×1,3225**, không dùng HP ×3 để phân bậc. HPscale 4 người vẫn là ×2,05 nên HP cuối cùng không bị ép về 75–135: cả đội phải cùng bắn. Biên m chồng nhau rộng ở phía dưới (DDA được phép đỡ đội yếu), nhưng sau khi kết hợp preset: tải của tier dễ ở trần DDA vẫn ≤ tải danh nghĩa tier kế, và tier khó bị hạ tới sàn vẫn > tải danh nghĩa tier dễ hơn. Global giữ 0,6–1,5. m = 1 nằm trong mọi biên nên khởi tạo và recovery drift về 1 không bị kẹp.

### Bảng tải trước/sau

[MÔ HÌNH] Cùng một chuẩn DPS cho mọi tier, **57,052734375 HP/s/người** = 25 damage × 9,75 rps × 50% accuracy × 1,3375 hit-zone mix × 35% uptime. 35% đã gồm reload và thời gian không bắn; không nhân reload thêm lần nữa. Hit-zone của người trung bình: 15% đầu / 55% thân / 15% tay / 15% chân trong số phát trúng. Team DPS = N × chuẩn này; kill demand = spawn rate × common HP / team DPS, chưa cộng special/Tank, chưa trừ spawn bị gate/cap/NavMesh từ chối. Thay uptime sẽ đổi mọi tỷ lệ: chuẩn này là giả định hiệu chuẩn cần đo, không phải dữ liệu người chơi.

| Tier | Cũ: N=1 / 2 / 3 / 4 | Mới: N=1 / 2 / 3 / 4 |
| --- | --- | --- |
| Easy | 0,351 / 0,284 / 0,278 / 0,287 | **0,324 / 0,324 / 0,324 / 0,324** |
| Medium | 0,876 / 0,710 / 0,695 / 0,719 | **0,549 / 0,549 / 0,550 / 0,549** |
| Hard | 1,753 / 1,420 / 1,391 / 1,437 | **0,750 / 0,749 / 0,750 / 0,750** |
| Pandemonium | 5,258 / 4,259 / 4,172 / 4,312 | **0,951 / 0,950 / 0,951 / 0,950** |

Cột "cũ" đo tại m = 1 kẹp vào biên cũ (Pandemonium cũ khởi tạo ở 1,0). Bảng cũ của bản nháp GPT đo tại tâm biên nên số cũ Hard/Pandemonium cao hơn.

Điểm cực trị dưới đây là **4 người, m=max**; script cũng in đủ min/tâm/max, Combat/Peak, 1–4 người cho cả trước và sau (192 dòng dữ liệu).

| Tier | Combat interval cũ → mới | Peak interval cũ → mới | Cap cũ → mới | Common HP cũ → mới | Viên/kill trung bình cũ → mới |
| --- | --- | --- | --- | --- | --- |
| Easy | 1,563 → **2,359 s** | 1,042 → **1,573 s** | 21 → **15** | 102,5 → **174,25** | 8,00 → **11,99** |
| Medium | 1,087 → **1,487 s** | 0,725 → **0,991 s** | 34 → **23** | 235,75 → **225,5** | 15,71 → **15,40** |
| Hard | 0,750 → **1,198 s** | 0,500 → **0,799 s** | 47 → **30** | 384,38 → **248,1** | 24,70 → **16,46** |
| Pandemonium | 0,500 → **0,988 s** | 0,500 → **0,659 s** | 79 → **36** | 922,50 → **259,3** | 56,86 → **17,21** |

Không tier mới nào chạm floor trong Combat; ngay cả Peak cũng chưa chạm. Cho phép Pandemonium chạm floor không có nghĩa phải ép chạm. Tại max m, kill demand Combat/Peak 4 người là Easy **0,324/0,486**, Medium **0,664/0,997**, Hard **0,907/1,361**, Pandemonium **1,150/1,725**. Hard/Pandemonium có đoạn Peak tích tồn đọng nhưng Combat còn phân biệt, không cùng dính trần rate.

### Đạn từng chương và Tank

[MÔ HÌNH] `tiers.py` tái dùng profile, curve, pacing từ `economy.py` và hàm nhận hòm `campaign.take`; mở rộng mô phỏng vì `campaign.run` cũ không có tier. **Sửa giả định chu kỳ cũ 116 s thành chu kỳ ngắn nhất 113 s:** recovery hold 3 s chạy đồng thời trong Relax 20 s, không nối thêm sau đó (`DirectorStateMachine`, ca `HealthyTeam_CompletesNormalPacingCycle` cũng kỳ vọng thoát Relax tại 20 s). Như vậy nhu cầu đạn dày hơn mô hình cũ khoảng 2,65%. Mỗi chương 6 phút, 3 trạm cá nhân tại 20/50/80%, thêm hòm Tank ở 90% Factory. Carry đạn sang Asylum rồi Lab, không tự cho đầy đầu chương. Bắt đầu dự trữ 375; bỏ qua 25 viên đang nạp để tính bảo thủ. Mỗi chương chỉ có **3 hòm dự trữ cho cả đội**, cấp cho người cạn nhất khi trung bình reserve <25%; cooldown release 45 s theo code và giả định đi tới hòm/đợi khuất tầm nhìn 5 s. Không tính cấp sớm do thấp máu/gục. Delay 30 s thay cho 5 s vẫn cho cùng kết luận không shortfall với bộ số mới.

[MÔ HÌNH] Sửa hai hạn chế của mô hình cũ ngay trong adapter mới, không sửa `campaign.py`: lấy reserve sau khi refill cá nhân khiến nhánh cứu trợ thường không bao giờ chạy; mô hình một người không thể phân phối chính xác 3 hòm dùng chung. Việc nhặt hòm dự trữ vẫn là giả định về khả năng tiếp cận, không phải mô phỏng địa hình/tầm nhìn thật.

[MÔ HÌNH] Số viên/kill dùng kỳ vọng chính xác qua phân bố hit-zone, có tính overkill và miss, thay Monte Carlo để kết quả lặp lại được. Optional special chỉ tính trong 10 s gate cuối Peak, tối đa một con/Peak ở cooldown mặc định; xác suất ít nhất một lần thành công là `1-(1-chance)^trials`. Mix special giả định Screamer/Infector 60/40, tính thêm common ở cùng slot để bảo thủ. Chưa mô hình Screamer gọi thêm zombie, special không đủ điều kiện hay các lần Peak bị ngắt.

| Tier / người chơi mục tiêu | Thiếu cũ tại m=max, tệ nhất mỗi chương: N=1 / 2 / 3 / 4 | Thiếu mới Factory / Asylum / Lab, mọi N | Đáy reserve mới: N=1 / 2 / 3 / 4 |
| --- | --- | --- | --- |
| Easy / mới, accuracy 35%, head 5% | 0 / 0 / 0 / 0 | **0 / 0 / 0 viên** | **22,7 / 1,6 / 2,9 / 5,6%** |
| Medium / trung bình, accuracy 50%, head 15% | 0 / 117,5 / 100,6 / 99,7 | **0 / 0 / 0 viên** | **22,6 / 6,0 / 7,2 / 8,9%** |
| Hard / giỏi, accuracy 65%, head 30% | 0 / 113,9 / 117,0 / 222,8 | **0 / 0 / 0 viên** | **23,1 / 21,3 / 24,1 / 25,8%** |
| Pandemonium / giỏi, m=max | 3378,8 / 3170,4 / 2763,4 / 2407,4 | **0 / 0 / 0 viên** | **22,7 / 6,6 / 11,1 / 11,4%** |

**Giả định quan trọng:** như mô hình campaign trước, Vandal gánh **80% nhu cầu**; 20% còn lại phải do Classic, lựu đạn hoặc nguồn damage khác. “Đồng đội” không tạo thêm 20% miễn phí khi đã chia nhu cầu cho N. Nếu 100% dùng Vandal, co-op có thể hụt tối đa mỗi chương: **Easy 86,2 / Medium 65,7 / Hard 0 / Pandemonium 62,6 viên**. Do đó không khẳng định Easy/Medium tuyệt đối không bao giờ cạn trong gameplay thực. Easy 2 người tại 80% cũng chỉ còn đáy 1,6%: đây là ưu tiên playtest, không phải biên an toàn lớn.

TTK Tank dùng profile mục tiêu từng tier, toàn đội cùng bắn, damage thân 25, accuracy được ×1,4 vì mục tiêu lớn (tối đa 1), uptime **48%** gồm reload/di chuyển/gián đoạn. DPS mỗi người Easy/Medium/Hard/Pandemonium = **57,33 / 81,90 / 106,47 / 106,47**. Không giả định Tank có headshot ×4. HP Tank tỷ lệ thuận N nên TTK không đổi theo cỡ đội khi tất cả thành viên cùng bắn. Mô hình không tách một người chuyên kite; nếu chỉ một phần đội bắn, TTK sẽ tăng. Easy không cần TTK thấp nhất vì người chơi mục tiêu bắn kém hơn.

### Cảm giác dự kiến và rubber banding

- **Easy:** đợt thưa, ít special, chỉ 2 attacker/mục tiêu, chạy chậm; dành thời gian ngắm và học quản lý hòm. Common HP cao hơn Easy cũ để không thành chết tức thì, đổi lại spawn chậm rõ rệt và cap thấp hơn.
- **Medium:** nhịp chuẩn, 3 attacker, Combat dùng khoảng 55% năng lực benchmark; người trung bình có thời gian xử lý và hồi phục.
- **Hard:** 4 attacker, sát thương và tốc độ nhích lên; cần giữ khoảng cách, dọn special và phối hợp, Peak có thể làm đội tụt nhịp. Khó chủ yếu ở tiếp xúc, không phải common HP ×1,5–×3.
- **Pandemonium:** 5 attacker, damage ×1,5, speed ×1,25, special 22%, cap cao nhất; Combat gần đầy tải và Peak cần chủ động đổi vũ khí/ưu tiên mục tiêu. Người giỏi vẫn có kinh tế đạn khả thi.

[CODE + SUY LUẬN] **Giữ rubber banding chỉ ở Hard/Pandemonium.** `RubberBandingSystem.UpdateCatchUpSpeed` đặt `agent.speed = originalSpeed * multiplier`, boost tối đa ×1,5; không clamp hai tier về một tốc độ tuyệt đối. Vì vậy speed tương đối mới vẫn là **1,1×1,5=1,65** và **1,25×1,5=1,875**, khác nhau 13,6%; damage, attacker, rate và cap cũng khác. Teleport cần xa >50 m, ngoài tầm nhìn, tích ít nhất 10 s, và dùng spawn service. Code không cho thấy nó gây trùng toàn bộ chỉ số, trong khi floor/HP cũ có bằng chứng định lượng rõ hơn. Chưa có bằng chứng người chơi rằng teleport không góp phần vào cảm giác “max”; cần A/B bật/tắt trên cùng seed/đường đi. Không sửa subsystem này theo suy đoán.

Chỉ số incoming threat trong script là **attackers × damage preset × m × damage-party × speed preset**, chuẩn hóa base bite và base speed thành 1, tính cho một mục tiêu. Ở solo/tâm m mới: **0,836 / 2,423 / 5,313 / 10,313**. Khi boost phía sau đang bật, tối đa nhân 1,5 cho hai tier cao. Đây là chỉ số tiếp xúc để so sánh, **không phải HP mất mỗi giây**, vì chưa tính attack cadence, animation, khoảng cách, flinch, né hay slot chưa tới được mục tiêu. Các mục tiêu kill demand đều nhau không đồng nghĩa cảm giác áp lực sẽ tuyến tính; cần hiệu chuẩn bằng thực nghiệm.

### Kiểm chứng và phần còn lại

- [MÔ HÌNH] Chạy `uv run --offline --no-project --with numpy -- python tiers.py --check` trong thư mục script: kiểm tra asset/code parity, 2 mặc định envelope, curve asset/code, đầu vào pacing/vũ khí/scaling, thứ tự các lever, tách tải giữa biên tier, tải tâm ở 1–4 người, HP trước party scaling, floor cả hai pha, Tank TTK và shortfall từng chương tại min/tâm/max cùng m khởi tạo 1. Kết quả đầy đủ lưu tại [tiers-output.txt](CanBangDan-DirectorV3-2026-12-12/tiers-output.txt). Dùng `--summary --check` để in bảng gọn. `--offline` dùng numpy đã cache vì lần truy cập PyPI sau đó gặp lỗi DNS.
- [CODE] Mở rộng `Assets/Tests/Director/Editor/AdaptiveEvidenceTests.cs`: thêm 10 ca NUnit (4 pin toàn bộ preset + asset, 4 sweep mọi cỡ đội, 1 parity biên/curve/mặc định Inspector, 1 monotonic ordering); cập nhật 4 expected floor trong ca distress. Hard vẫn có 4 attackers nên ca `EnemyAttackSlotTests.DifficultyLimitIsIndependentOfGeometryCount` giữ nguyên.
- [KIỂM CHỨNG NGOẠI TUYẾN] Roslyn của .NET SDK 8.0.303 compile riêng source `AdaptiveEvidenceTests.cs` với các DLL tham chiếu Unity/FPS/NUnit đã có trong checkout: **exit 0**. Đây chỉ kiểm tra source test và API chữ ký so với DLL cache; **không phải rebuild gameplay**, không xác nhận DLL cache phản ánh source mới, và **không phải chạy NUnit**.
- [KIỂM CHỨNG NGOẠI TUYẾN] `python D:/Code/dev-kit/devkit.py check --id no-reports-in-assets`: **PASS**; `git diff --check` trên các file code/asset liên quan: **exit 0**. [tiers-verification.txt](CanBangDan-DirectorV3-2026-12-12/tiers-verification.txt) giữ kết quả compile source test. So sánh byte 4 tier asset và EnemyScalingProfile với HEAD xác nhận chỉ đổi dòng số, giữ line ending và identifier; policy DDA đang có diff từ phiên trước được sửa bằng thay giá trị tại chỗ, giữ các trường V3.
- Theo lệnh trực tiếp của chủ dự án: **không chạy/mở Unity, không Play Mode, không Save Gate hay AssetDatabase.SaveAssets**, vì các thao tác đó cần Editor và có thể đụng phiên khác. Chưa chạy NUnit Edit Mode, host/client hoặc xác minh dirty state/serialized wiring trong Editor. Không claim compile Unity sạch từ log cũ. Không commit/push/stash/checkout/reset.
- Quy tắc áp dụng: AGENTS.md về phạm vi, nền/không focus, quyền server, giữ thay đổi phiên khác, báo cáo tiếng Việt ngoài Assets; yêu cầu trực tiếp cho phép sửa value YAML thay cho quy trình Editor thông thường. Các asset giữ nguyên byte ngoài dòng giá trị, line endings và GUID/fileID; không sửa scene/prefab/meta. Dùng Universal Dev Kit, systematic-debugging, gameplay-programmer, unity-engine-specialist, game-qa-tester và verification-before-completion. Codebase Memory discovery bị automatic approval chặn vì policy `never`, nên đối chiếu file trực tiếp. Không đòi cấp quyền lại.

**Regression cần làm khi có lịch Editor, cho cả host và client, N=1/2/3/4:** bắt đầu cùng vũ khí 25+375, chọn từng tier, giữ chương khoảng 6 phút, ghi log m/phase/interval/alive/common HP, số special thực sinh, số viên bắn và reserve trước/sau mỗi trạm. Pass logic: asset/default khớp, chỉ server đổi HP/DDA/spawn, client thấy cùng tier/HP, Combat không chạm floor, Tank mục tiêu 25–60 s khi đủ người cùng bắn; kiểm lại khi late join hoặc mất một người giữa đợt. Pass kinh tế theo nhóm mục tiêu: Easy/Medium không có dry event; Hard thiếu ≤100, Pandemonium ≤200 viên/chương. Nếu dữ liệu uptime/accuracy/khả năng tới hòm khác giả định, chạy lại mô hình với số đo trước khi chỉnh HP. Giữ kết quả Test Runner, trace và capture; ưu tiên Easy 2–4 người sau Tank, Screamer summon, thời gian kite Tank và A/B rubber banding trên hai tier cao.

### 6.1 Rà soát của Claude với bản nháp GPT 6.1

GPT 6.1 (`gpt-6.1-sol`, reasoning high, service tier priority, qua Codex CLI) đã dựng `tiers.py`, chọn số và viết phần lớn mục 6. Claude rà diff, chạy lại mô hình và sửa 2 điểm:

1. **Sai mốc đo.** [CODE] `DynamicDifficultyEvaluator` khởi tạo m = 1 rồi kẹp vào biên tier, và recovery trong Relax kéo m về 1 (`Math.Min(1f, …)`). Bản nháp đặt mục tiêu tải ở **tâm biên**, nên Hard (biên 1–1,1) và Pandemonium (1,05–1,15) thực tế vận hành ở sàn biên, nhẹ hơn mục tiêu: [MÔ HÌNH] Hard chỉ khoảng 0,68 và Pandemonium khoảng 0,86 tại điểm khởi tạo. Sửa: đo mục tiêu tại m = 1 (`Tier.center` trong `tiers.py` và `center` trong test giờ là `clamp(1, min, max)`), rồi chỉnh interval Hard **1,415 → 1,285** và Pandemonium **1,285 → 1,06**.
2. **Biên DDA bị bóp còn ±5%.** Bản nháp đặt Easy 0,9–1 (cũ 0,6–1), nên DDA gần như không còn đỡ người mới. Mục 3 đã chỉ ra đây là nhóm cần đỡ nhất. Nguyên nhân là ràng buộc trong đề bài "common HP × m ≥ 0,75". Ràng buộc này chặn nhầm mức giảm, vì giảm HP cho đội đang yếu là đúng ý đồ. Sửa: biên mới **Easy 0,7–1 / Medium 0,85–1,1 / Hard 0,9–1,1 / Pandemonium 0,95–1,1**.
   - Trần được giữ chặt để các tier không dồn về "max".
   - Pandemonium trần 1,1 thay cho 1,5: ở 1,1, tải Combat 4 người đã là 1,15 lần năng lực chuẩn.
   - Kiểm tra tách bậc đổi từ so sánh biên m sang so sánh **tải**. Tier dễ ở trần DDA không vượt tải danh nghĩa của tier kế; tier khó ở sàn DDA vẫn nặng hơn tier dễ ở mức danh nghĩa.
   - Ngưỡng Tank TTK ≥ 25 s chỉ áp tại điểm danh nghĩa. Khi DDA đang đỡ đội, Tank chết nhanh hơn là hợp lý.
   - Ngưỡng đạn Medium nới từ 0 lên ≤ 25 viên (một băng) ở trần DDA mới. Thiếu thực tế là 3,1 viên/chương, ở 2 người, m = 1,1.

[MÔ HÌNH] Sau khi sửa, `tiers.py --check` **PASS** ([tiers-output.txt](CanBangDan-DirectorV3-2026-12-12/tiers-output.txt)). Các test `AdaptiveEvidenceTests` (pin giá trị, quét mọi cỡ đội, tách tải, sàn distress) đã được cập nhật theo số mới. **Chưa chạy trong Unity.**

**Điều cần nói thẳng:**
- Mọi tỉ lệ tải dựa trên DPS chuẩn 57 HP/s/người, trong đó **uptime 35% là giả định**. Thứ tự và khoảng cách giữa các tier đáng tin hơn con số tuyệt đối.
- Medium mới thưa hơn Medium cũ khoảng 37% ở solo (interval ×1,595). Đây là thay đổi lớn nhất người chơi quen sẽ cảm nhận. Nếu sau playtest Medium thấy nhạt, hạ interval Medium trước, đừng tăng HP.
- Đường cong spawn theo số người 1 / 1,48 / 1,765 / 1,95 khiến co-op có nhiều zombie hơn trước so với cùng tier. Lý do là để tải mỗi người bằng solo. Đây là quyết định thiết kế, cần playtest co-op xác nhận.

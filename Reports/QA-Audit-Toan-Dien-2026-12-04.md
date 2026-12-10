# Audit QA toàn diện vòng 2 — Outbreak Protocol (Claude × Codex, 2026-12-04)

Báo cáo này mở rộng và thay thế [audit vòng 1](QA-Audit-Claude-Codex-2026-12-04.md). Mười lỗi của vòng 1 vẫn còn hiệu lực trừ chỗ ghi chú ở mục 3. Vòng 2 đi qua tám miền của dự án, mỗi miền có phản biện chéo, và bổ sung một lượt playtest mù.

## 0. Tóm tắt cho người đọc nhanh

2. **Khóa luận chưa viết phần đóng góp chính.** Chương 4–7 và phụ lục còn văn bản mẫu. AI Director/DDA là đề tài của đồ án nhưng chưa được mô tả. Chương 3 khai sai ba công nghệ (mục 11).
3. **Factory nhiều khả năng bị softlock ở bước cuối (P0, đọc tĩnh, Claude và Codex đã kiểm độc lập và cùng xác nhận).** Radio `FactoryRoute` đã bị dời khỏi vùng chuẩn bị trong commit `f0ac7c6b`. Server lại bắt người giữ F phải đứng trong vùng đó, nên hold bị hủy im lặng (mục 6, D3-01).
4. **AI Director có kiến trúc tốt nhưng cao trào không chạy như thiết kế.** Crescendo của finale bị `Reset` xóa ngay khi Encounter bắt đầu, và Peak bị giới hạn 15 giây. DDA chỉ tăng được tới khoảng 1,05–1,15 nhưng distress kéo xuống tận sàn của độ khó. Không có log nào để chứng minh DDA với hội đồng (mục 4).
5. **Lời thoại nghe dở vì cấu trúc, không phải vì câu chữ.** Cả 28 cảnh dùng chung một khuôn. Radio đọc lại HUD, không có giọng đọc, và lệnh che giấu đến sau khi người chơi đã hành động xong (mục 5, có 8 câu viết lại).
6. **Ấn tượng đầu chưa tốt.** Đồ họa mặc định Very Low, cửa sổ tên "FPS", không có màn dạy điều khiển. Ở Factory, game nhắc người chơi đi theo waypoint nhưng chưa từng dạy phím V. Playtest mù xác nhận cả bốn điểm (mục 12).
7. **Phần nền kỹ thuật vững:** server-authoritative, chống softlock, hit reaction replicate, kiến trúc audio, benchmark CPU Director có phương pháp (mục 15).

## 1. Phương pháp

- **Người audit:** Claude (Opus 5.5, gồm tám subagent audit) và Codex (gpt-6.2-sol, reasoning xhigh, sandbox read-only). Mốc Git `89597192`.
- **Tám miền:** D1 AI Director/DDA · D2 quest, thoại, text, hỗ trợ · D3 UI, vật phẩm, map · D4 hoạt ảnh, camera, âm thanh · D5 chiến đấu, sinh tồn · D6 netcode, kỹ thuật, build · D7 front-end, bản sắc, art, IP · D8 khóa luận so với code. Miền D5–D8 do Claude tự bổ sung ngoài danh sách người dùng nêu.
- **Quy trình mỗi miền:**
  1. Hai bên audit độc lập.
  2. Claude phản biện từng mục của Codex, có đọc lại code.
  3. Codex phản biện từng mục của Claude, tự kiểm lại trong code, rồi đề xuất danh sách gộp.
  4. Main agent (Claude) phân xử và gộp vào báo cáo này.
     Mỗi miền có bốn lượt trao đổi. Riêng các phát hiện nặng nhất (CL-AI-01, softlock Factory, IP, repo công khai), main agent tự kiểm thêm.
- **Công cụ phân tích tạm** (để ngoài repo):
  - Mô phỏng Director bằng Python, port từ code, 12 seed × 7 hồ sơ.
  - Parser `GameScene.unity` có tính đủ TRS, dùng để đo khoảng cách.
  - Đo bounds FBX bằng Blender, chỉ đọc file.
  - Quét 43 Animator controller và 187 trường clip âm thanh.
- **Playtest mù:** một agent không biết gì về dự án chơi bản `Builds/CampaignPeer/FPS.exe` (build 04/12 00:10). Agent đi hết menu, Settings, lobby, loading và cảnh insertion. Từ lúc vào gameplay, bàn phím bị công cụ điều khiển chặn, nên không đi tiếp được (mục 12).
- **Không làm:** không chạy Unity Editor hay Play Mode, không chạy test. Ngoài báo cáo này không sửa file nào.
- **Thang mức:** P0 crash/mất tiến trình/softlock, P1 trải nghiệm cốt lõi, P2 chất lượng, P3 polish. Rủi ro pháp lý và học thuật xếp riêng thành **điều kiện chặn** (mục 2), không xếp chung với lỗi. Lý do: Codex giữ P1 theo thang lỗi, Claude đề xuất P0, và cả hai đồng ý đây là việc phải xử lý trước khi nộp hoặc công khai.
- **Nhãn bằng chứng:** [CODE], [YAML], [DOC], [REPORT], [PLAYTEST], [SUY LUẬN]. Dòng có **[TRANH CHẤP]** là chỗ hai bên chưa thống nhất; mục 13 ghi cách phân xử.

## 2. Điều kiện chặn trước khi nộp hoặc công khai

| #   | Điều kiện                                                                                                                                                                                                                                                                                                     | Bằng chứng                                                                                                                                         | Việc cần làm (người dùng quyết)                                                                                                                                                                            |
| --- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| G2  | **Khóa luận chưa có phần lõi.** Chương 4–7 và hai phụ lục còn nội dung mẫu của trường (có cả "nhân vật Thỏ", bảng "Eclipse Oxygen"). Tên đề tài hứa "cơ chế điều phối nhịp độ" nhưng thân bài không nhắc tới AI Director. Lời cam kết nói mọi nguồn đều được ghi, trong khi chưa có dòng ghi nguồn asset nào. | [DOC] `GameThesisDoc/Bia.tex:16`, `Chuong/4_Ket_qua_thuc_nghiem.tex:3-85`, `Phu_luc_A.tex`, `0_1_Loi_cam_ket.tex:15` (thư mục chưa được Git track) | Viết Chương Director/DDA từ code (mục 4), không lấy từ GDD. Thêm chương thực nghiệm (mục 11). Ghi nguồn asset. Lưu bản nộp ra ngoài máy, vì thư mục khóa luận và `Reports/FINAL` hiện không nằm trong Git. |
| G3  | **Build demo không định danh được.** `FPS.exe` build lúc 00:10, cũ hơn ba commit runtime và Editor sau đó. Build là development, `bundleVersion` luôn là "0.1", log không có build ID. Chẩn đoán Overflow khi join từng nghi do hai đầu chạy hai build khác nhau.                                             | [CODE] [CampaignPeerBuild.cs:23](../Assets/FPS/Features/Missions/Editor/CampaignPeerBuild.cs:23) · [YAML] `ProjectSettings.asset:151`              | Build lại bản demo có ghi commit và protocol vào log. Smoke test hai máy trên cùng gói.                                                                                                                    |
| G4  | **Chưa có playtest người thật trọn campaign** sau các thay đổi HUD, chỉ dẫn và scene gần đây. Playtest mù vòng này dừng ở giây đầu gameplay.                                                                                                                                                                  | [PLAYTEST] mục 12                                                                                                                                  | Một người mới chơi host và client tới hết Factory. Lượt này cũng xác nhận luôn D3-01.                                                                                                                      |

## 3. Danh sách ưu tiên xuyên miền

Đây là các mục nên sửa trước, đã qua phản biện hai chiều. Các mục còn lại nằm trong từng miền.

| #   | Mức                                                  | Miền  | Vấn đề                                                                                                                          | Bằng chứng chính                                                                                                                                                                                            |
| --- | ---------------------------------------------------- | ----- | ------------------------------------------------------------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| 1   | **P0** (đọc tĩnh, hai bên xác nhận; cần 1 lượt chạy) | D3    | Radio cuối Factory nằm ngoài vùng chuẩn bị nên không thể kích hoạt. Factory bị kẹt.                                             | [CampaignMissionController.cs:708](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs:708) · `GameScene.unity`                                                                            |
| 2   | P1                                                   | D1    | Crescendo của finale bị `Reset` xóa. Encounter mở đầu bằng Calm/BuildUp thay vì Peak.                                           | [AIDirector.AdaptiveBridge.cs:85](../Assets/FPS/Features/AI/Runtime/AIDirector.AdaptiveBridge.cs:85)                                                                                                        |
| 3   | P1                                                   | D1/D5 | Spawn, special và HP Tank tính theo số client kết nối, gồm cả người đã chết hoặc đang spectate.                                 | [SpecialInfectedBase.cs:106](../Assets/FPS/Features/Characters/Enemies/Runtime/SpecialInfectedBase.cs:106) · [ZombieFactory.cs:267](../Assets/FPS/Features/Characters/Enemies/Runtime/ZombieFactory.cs:267) |
| 4   | P1                                                   | D1/D8 | Không có trace DDA đầu–cuối. Test Director bị xóa ở `f2430b31` và chưa khôi phục.                                               | [AIDirector.AdaptiveBridge.cs:192](../Assets/FPS/Features/AI/Runtime/AIDirector.AdaptiveBridge.cs:192)                                                                                                      |
| 5   | P1                                                   | D7/UI | Màn thua của host không có đường về menu, Esc cũng bị chặn. Đây là ngõ cụt.                                                     | [CampaignStatusUI.cs:178](../Assets/FPS/Features/UI/Runtime/CampaignStatusUI.cs:178)                                                                                                                        |
| 6   | P1/P2 [TRANH CHẤP]                                   | D3    | Build Windows mặc định Very Low. Settings không có độ phân giải, cửa sổ, FOV hay độ sáng.                                       | [QualitySettings.asset:330](../ProjectSettings/QualitySettings.asset:330) · [SettingsManager.cs:12](../Assets/FPS/Features/UI/Runtime/SettingsManager.cs:12)                                                |
| 7   | P1 (rủi ro)                                          | D7    | Không có lớp dạy điều khiển. Người mới có thể bỏ lỡ cách đọc, ghim và tra hồ sơ.                                                | [PLAYTEST] · [SettingsUI.cs:338](../Assets/FPS/Features/UI/Runtime/SettingsUI.cs:338)                                                                                                                       |
| 8   | P1 (vòng 1)                                          | D2    | Late join, resume có ID rỗng, chuyển chương fail cả đội, boarding bỏ người lại. Giữ nguyên bốn mục #1, #2, #4, #5 của vòng 1.   | [audit vòng 1](QA-Audit-Claude-Codex-2026-12-04.md)                                                                                                                                                         |
| 9   | P1 (vòng 1)                                          | D2    | Cao trào Factory và B2 chỉ là đồng hồ đếm giờ. Vòng 2 bổ sung: crescendo bị xóa (#2) nên cao trào còn yếu hơn.                  | [CampaignMissionController.cs:455](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs:455)                                                                                                |
| 10  | P2 [TRANH CHẤP]                                      | D2/D7 | Hint Factory bảo "đi theo waypoint" trước khi dạy phím V. Người chơi mù không thấy waypoint nào.                                | [CampaignHUD.Navigation.cs:200](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.Navigation.cs:200)                                                                                                      |
| 11  | P2 [TRANH CHẤP]                                      | D5    | Đạn để hạ Tank ở Factory rất sát: mỗi người cần khoảng 89–120 viên Vandal, trong khi mang tối đa 100 viên.                      | [EnemyScalingProfile.asset](../Assets/FPS/Features/AI/EnemyScalingProfile.asset)                                                                                                                            |
| 12  | P2                                                   | D5    | Friendly fire bật full damage, có hitmarker, và trừ thời gian bleedout của người đang gục. Chưa tài liệu nào chốt đây là chủ ý. | [WeaponFireHandler.cs:461](../Assets/FPS/Features/Weapons/Runtime/WeaponFireHandler.cs:461) · [PlayerHealth.cs:283](../Assets/FPS/Features/Characters/Player/Runtime/PlayerHealth.cs:283)                   |

Đính chính vòng 1: mục #6 (hold bị xóa im lặng khi đứng ngoài vùng chuẩn bị) không còn là ca biên P2. Đó chính là cơ chế gây ra softlock D3-01. Mục #9 vòng 1 ghi "radio có phụ đề" là điểm cộng; thực tế 28/28 cảnh radio không có giọng đọc.

## 4. D1 — AI Director và DDA (trọng tâm đồ án)

### 4.1 Dữ liệu chạy thế nào (theo code hiện tại)

Scene bật nhánh adaptive (`enableAdaptiveDirector: 1`, `adaptiveObserveOnly: 0`). Policy DDA chưa gán nên dùng giá trị mặc định trong code.

**Đầu vào (10 Hz, mỗi người chơi):** HP, số zombie đang nhắm trong 12 m, damage nhận trong 3 giây, trạng thái downed. Các input separation, idle và recentDown được truyền cứng là `0 / 0 / 999`, nên cơ chế kéo dài BuildUp không bao giờ chạy. Infection không phải là input. [CODE] [AIDirector.AdaptiveBridge.cs:138](../Assets/FPS/Features/AI/Runtime/AIDirector.AdaptiveBridge.cs:138)

**Cường độ:**

```
intensity = clamp(100·min(d3, 1) + 10·threats + 30·(1 − hp), 0, 100)   giảm 10/giây
```

[CODE] [DirectorPressure.cs:69](../Assets/FPS/Features/AI/Runtime/DirectorPressure.cs:69)

**Năm pha và hệ số spawn:** Calm 3 s (×0,05) → BuildUp 15 s (×0,5) → Combat 60 s (×1) → Peak 15 s (×1,5) → Relax ≥ 20 s (×0). Protection (một người HP ≤ 20% đang bị nhắm) ép về Relax. [CODE] [AdaptiveDifficultyDomain.cs:102](../Assets/FPS/Features/AI/Runtime/AdaptiveDifficultyDomain.cs:102), [:325](../Assets/FPS/Features/AI/Runtime/AdaptiveDifficultyDomain.cs:325)

**DDA (tính một lần mỗi khi vào Relax):**

```
điểm người = 0,20·HS + 0,25·(1 − dmg / max(100, kills·100)) + 0,30·(1 − downs/3) + 0,25·kills/shots
             (chỉ tính người có ≥ 20 phát bắn và ≥ 8 kill)
điểm đội   = min(0,6·median + 0,4·weakest, weakest + 0,25)
target     = 1 + 0,30·(điểm đội − 0,5)          → dải đích 0,85–1,15
distress   (có người down, hoặc nhận ≥ 30% HP) → target ≤ m − 0,05
m mới      = clamp(target, biên của tier), mỗi lần đổi tối đa ±0,10
```

[CODE] [AdaptiveDifficultyDomain.cs:591](../Assets/FPS/Features/AI/Runtime/AdaptiveDifficultyDomain.cs:591), [:601](../Assets/FPS/Features/AI/Runtime/AdaptiveDifficultyDomain.cs:601) · [AdaptiveDifficultyMetricsCollector.cs:90](../Assets/FPS/Features/AI/Runtime/AdaptiveDifficultyMetricsCollector.cs:90)

**Đầu ra:** `m` tác động cùng lúc lên khoảng spawn (÷m), số địch sống tối đa (×m), tỉ lệ special (×m), HP và damage zombie (×m). [CODE] [SpawnController.cs:55](../Assets/FPS/Features/AI/Runtime/SpawnController.cs:55) · [ZombieFactory.cs:243](../Assets/FPS/Features/Characters/Enemies/Runtime/ZombieFactory.cs:243)

**Lệch với GDD:** GDD ghi `M = clamp(0,6 + 0,9·Score, 0,6, 1,5)`, bước ±0,15 [DOC] [basic_gdd.md:243](../Documents/basic_gdd.md:243). Code không làm vậy. Nhờ điểm, m chỉ tăng được tới tối đa 1,15. Distress thì kéo được xuống tận sàn của tier: Easy có thể xuống 0,95 → 0,90 → 0,85 → 0,80 rồi tới sàn 0,60. Nếu khóa luận chép GDD thì công thức sẽ sai.

### 4.2 Ví dụ số (Medium, Vandal 25 damage, headshot ×4)

- **Bốn người chơi giỏi:** HP zombie 100 × 2,05 = 205. Một người bắn 60 phát, trúng 39, trong đó 14 trúng đầu, hạ 9 kill, nhận 20 damage, không gục. Điểm 0,654 → target 1,046. Với mức chính xác thực tế, trần khoảng 1,05, vì kills/shots tối đa cỡ 1 chia cho số phát cần để hạ một con.
- **Hai người đang thua:** cả hai dưới 8 kill nên không được tính điểm, lại có người gục nên bị tính distress. m giảm 1,0 → 0,95 → 0,90 → 0,85 sau ba lần Relax.
- **Solo:** điểm tốt (0,63) nhưng nhận ≥ 30 HP damage, nên vẫn là distress và m giảm còn 0,95.

### 4.3 Mô phỏng (Python port từ code, 20 phút × 12 seed, Medium; riêng hồ sơ E chạy Hard)

| Hồ sơ                         | m (min–max; cuối) | Distress | % Peak / % Relax | Relax do Protection |
| ----------------------------- | ----------------- | -------- | ---------------- | ------------------- |
| A: 4 người giỏi               | 0,99–1,05; 1,044  | 12,5%    | 12,6 / 16,7      | 3%                  |
| B: 2 người đang thua          | 0,85–1,00; 0,85   | 97%      | 0,1 / 31,7       | 100%                |
| C: solo trung bình            | 0,85–1,00; 0,85   | 92%      | 4,8 / 15,4       | 89%                 |
| D: 3 giỏi + 1 yếu             | 0,85–1,05; 1,00   | 42%      | 12,5 / 16,8      | 6%                  |
| E: 4 người giỏi, Hard         | 0,90–1,04; 0,91   | 94%      | 10,4 / 20,0      | 54%                 |
| F: solo giỏi cố ý phí 60% đạn | 0,85–0,95; 0,86   | 98%      | 0,2 / 16,7       | 100%                |
| G: solo giỏi                  | 0,85–1,07; 0,96   | 71%      | 12,6 / 16,7      | 12%                 |

**Đọc kết quả:**

- Không hồ sơ nào vượt m ≈ 1,07.
- Đội yếu chạm sàn sau 2–4 phút rồi nằm luôn ở đó, và gần như không bao giờ thấy Peak. Chống death-spiral có hoạt động, nhưng nhịp cao trào mất theo.
- Đội giỏi dao động ±0,05 quanh 1,04, không có phản hồi dương.
- Cố ý chơi kém có hạ được m, nhưng phải trả giá bằng wipe.

**Giới hạn [SUY LUẬN]:** mô hình chiến đấu là giả định. Codex chỉ ra mô phỏng dùng 3 attack slot trong khi Hard ở runtime dùng 4. Vì vậy các con số này là định tính, không thay được telemetry thật.

### 4.4 Phát hiện đã thống nhất

| ID    | Mức                    | Phát hiện                                                                                                                                                                                                                                                                                                                                                                                       | Bằng chứng                                                                                                                                                                                                                                                                                                                 | Hướng sửa                                                                                                                            | Kiểm chứng                                                                       |
| ----- | ---------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------ | -------------------------------------------------------------------------------- |
| D1-01 | **P1**                 | Crescendo của finale bị xóa. Vào Preparing thì `EndCampaignEncounter` bật `needsFreshWindow`. Sang Encounter, controller gọi `RequestCrescendo`, nhưng frame Active đầu tiên gọi `Reset` và xóa `crescendoExpiresAt`. Ngay cả khi request được nhận, Peak vẫn chỉ kéo dài 15 giây, sau đó là Relax ≥ 20 giây với 0 spawn ngay giữa finale (60/35/90 giây). Main agent đã tự kiểm chuỗi lời gọi. | [CampaignMissionController.cs:451](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs:451) · [AIDirector.AdaptiveBridge.cs:85](../Assets/FPS/Features/AI/Runtime/AIDirector.AdaptiveBridge.cs:85) · [AdaptiveDifficultyDomain.cs:193](../Assets/FPS/Features/AI/Runtime/AdaptiveDifficultyDomain.cs:193) | Giữ request qua `Reset`. Thêm chế độ "sustained crescendo" cho đến hết Encounter, nhưng Protection vẫn được ưu tiên.                 | Log pha và spawn trong Encounter của cả ba chương.                               |
| D1-02 | **P1**                 | Người chết hoặc đang spectate vẫn được tính vào scaling của common, special và Tank.                                                                                                                                                                                                                                                                                                            | [AIDirector.cs:459](../Assets/FPS/Features/AI/Runtime/AIDirector.cs:459) · [SpecialInfectedBase.cs:106](../Assets/FPS/Features/Characters/Enemies/Runtime/SpecialInfectedBase.cs:106)                                                                                                                                      | Dùng chung một snapshot số người đang tham chiến.                                                                                    | So solo thật với 1 người sống + 3 người spectate.                                |
| D1-03 | **P1**                 | Ngưỡng 20 phát / 8 kill loại người hỗ trợ ít kết liễu khỏi điểm đội. Kill chỉ ghi cho phát cuối. Kết quả: người yếu nhất có thể không được tính.                                                                                                                                                                                                                                                | [AdaptiveDifficultyDomain.cs:440](../Assets/FPS/Features/AI/Runtime/AdaptiveDifficultyDomain.cs:440)                                                                                                                                                                                                                       | Cho người thiếu dữ liệu một điểm mặc định. Tính hiệu quả theo damage/phát thay cho kill/phát.                                        | Giữ nguyên tổng kill, đổi cách phân bổ, so điểm đội.                             |
| D1-04 | **P1** (đồ án)         | Không có trace đầu–cuối. `EvaluationCompleted` không có subscriber; `LastEvaluation` chỉ giữ bản ghi mới nhất trong bộ nhớ. HUD cố ý ẩn pha. Các suite test Director (Pressure, Integration, Evidence, Pacing, Telemetry) bị xóa ở `f2430b31`. Benchmark V2 có timeline pha nhưng không có bản ghi evaluation.                                                                                  | [AIDirector.AdaptiveBridge.cs:192](../Assets/FPS/Features/AI/Runtime/AIDirector.AdaptiveBridge.cs:192) · [REPORT] `Reports/FINAL/AI-Director-DDA/BAO-CAO-NGHIEM-THU.md:185`                                                                                                                                                | Xuất `DirectorEvaluationRecord` ra CSV/JSON phía server. Thêm overlay debug (pha, m, điểm đội, lý do). Khôi phục các test trọng yếu. | Một phiên 4 người xuất được m(t) kèm lý do của từng lần đánh giá.                |
| D1-05 | P1/P2 **[TRANH CHẤP]** | DDA lệch về phía giảm: tăng tối đa khoảng 1,05–1,15, giảm tới sàn tier. Chưa rõ distress xuất hiện thường xuyên đến đâu trong trận thật (mô phỏng: 70–98% số cửa sổ ở đội yếu, solo và Hard).                                                                                                                                                                                                   | [AdaptiveDifficultyDomain.cs:601](../Assets/FPS/Features/AI/Runtime/AdaptiveDifficultyDomain.cs:601)                                                                                                                                                                                                                       | Chuẩn hóa ammo theo số phát cần để hạ. Distress tính theo tỉ lệ thời gian. Thêm đường hồi phục đi lên.                               | Đo tỉ lệ tăng/giữ/giảm và thời gian nằm ở sàn, theo độ khó và theo đội mạnh/yếu. |
| D1-06 | P2                     | Khai thác: giữ một người ở HP ≤ 20% và có zombie nhắm họ sẽ giữ Relax vô thời hạn, chặn spawn thường, horde của Screamer và special. Tank có leo thang nên không bị khóa.                                                                                                                                                                                                                       | [DirectorPressure.cs:71](../Assets/FPS/Features/AI/Runtime/DirectorPressure.cs:71)                                                                                                                                                                                                                                         | Đặt thời gian Relax tối đa (ví dụ 45 giây) rồi spawn lại ở mức nhẹ.                                                                  | Kite ở 15 HP trong 120 giây, ghi spawn.                                          |
| D1-07 | P2                     | Rubber-banding trên Medium luôn ×1,5, vì `min((1+d/100)·1,5, 1,5)` nên phần theo khoảng cách không có tác dụng. Zombie phía sau, không ai nhìn thấy, chạy nhanh hơn: khớp feedback #8 (bị đánh sau lưng). Warp lấy điểm trên mặt phẳng 73×70 m, không biết chương và không xét reading grace.                                                                                                   | [RubberBandingSystem.cs:198](../Assets/FPS/Features/AI/Runtime/RubberBandingSystem.cs:198), [:145](../Assets/FPS/Features/AI/Runtime/RubberBandingSystem.cs:145) · [MediumSmartProfile.asset](../Assets/FPS/Features/AI/Content/MediumSmartProfile.asset)                                                                  | Tắt ở Medium, hoặc tăng dần theo khoảng cách có giới hạn trên. Warp qua anchor của chương hiện tại.                                  | A/B tần suất bị đánh sau lưng; log đích warp ở Asylum/B2.                        |
| D1-08 | P2                     | Bộ lọc OR cho phép common dùng anchor Finale ngoài Encounter, và special dùng anchor Common.                                                                                                                                                                                                                                                                                                    | [AI/Runtime/DirectorSpawnService.cs](../Assets/FPS/Features/AI/Runtime/DirectorSpawnService.cs)                                                                                                                                                                                                                            | Tách điều kiện theo pha và loại địch.                                                                                                | Log cờ anchor theo pha.                                                          |
| D1-09 | P3                     | Magic number nằm ngoài policy (bảng hệ số pha, ngưỡng Relax 35/3 giây, công thức intensity). Field legacy còn trong scene nhưng không có tác dụng. Telemetry cấp phát bộ nhớ mỗi tick có sự kiện.                                                                                                                                                                                               | [AdaptiveDifficultyDomain.cs:654](../Assets/FPS/Features/AI/Runtime/AdaptiveDifficultyDomain.cs:654)                                                                                                                                                                                                                       | Đưa hằng số vào policy asset; dùng pool.                                                                                             | Rà Inspector; profile GC.Alloc.                                                  |

**Điểm mạnh của D1:**

- Lõi state machine, evaluator và SpawnController là C# thuần, tất định, không phụ thuộc Unity.
- DDA chỉ đổi ở ranh giới Relax và có bước giới hạn.
- Telemetry được niêm phong theo tick và có watermark chống replay.
- Benchmark: CPU Director p95 ≤ 0,21 ms; từ lúc nhận damage tới Protection p95 51 ms (`Reports/DirectorBenchmark-2026-11-20`).
- Điểm khác L4D2 đáng trình bày với hội đồng: tầng Protection bám người yếu nhất, và điểm đội trộn median với weakest.

## 5. D2 — Quest flow, lời thoại, text, hỗ trợ

### 5.1 Chuỗi phụ thuộc

```
FACTORY  [1 Isolate]→[2 Backup]→[3 Generator] ─┐
         [4 Manifest FILE_02]→[5 Shipping] ─────┴→ TANK (bắt buộc hạ) →[6 Case]→[7 Route]=Encounter→Boarding
ASYLUM   [8 Desk log] ∥ [9 Fuse] →[10 Install]→[11 Power]* →[12 Patient]→[13 Mortuary] →Tank →[14 Lift]=Encounter
LAB      [15 Trace]**  [16 Index] ∥ [17 Power] →[18 Archive]→[19 E-02]→[20 Transmit] →D22/D23 →Encounter+Tank
         * 10 và 11 là hai lần giữ phím ở cùng một chỗ   ** 15 không chặn bước nào; 18 tự đánh dấu 15 và 16
```

Co-op chỉ thực sự song song ở ba chỗ: Power ∥ Logistics, 8 ∥ 9 và 16 ∥ 17. Sau mỗi điểm gộp, một người đọc giấy trong khi những người còn lại đứng chờ [SUY LUẬN].

### 5.2 Vì sao lời thoại nghe dở

Một script đếm đủ 132 cue (105 cue chính và 27 cue thay thế cho solo). Không cue nào vượt 2 dòng × 40 ký tự, nên lỗi không nằm ở định dạng.

1. **Cả 28 cảnh dùng chung một khuôn:** báo cáo → hỏi để mớm thông tin → đọc lại hồ sơ → giao việc → "Copy". Trung bình 4,7 cue mỗi cảnh, trong khi tài liệu thiết kế đặt 1–2 câu. 46/132 cue mở đầu bằng thủ tục radio (Copy, Command, Vanguard, Roger).
2. **Nhân vật làm thay việc của HUD.** D15, D16, D17 lặp lại gần nguyên văn kết quả của objective. D08 dành 5 cue để chép lại FILE_04. Thoại còn dùng từ của HUD ("Logistics", "Match both fields"), trái quy tắc của Canon.
3. **Không có subtext.** Không ai phản ứng với chuyện P046 bị khai tử mà vẫn còn sống, hay với cái chết của Cole, Hale, Reed. Cảnh mạnh duy nhất là D11 _"Same wristband, same P046"_.
4. **Thoại gắn với vị trí trong đội, không gắn với người.** Đổi roster thì câu giữ nguyên; Vega nói câu của Command ở D15.
5. **Nút thắt đến muộn.** Bên thuê chỉ xuất hiện ở D22, không có gợi ý nghi ngờ nào trước đó. Lệnh "xóa tên" phát **sau khi** người chơi đã giữ phím truyền xong, nên không có lựa chọn nào. Pha chuẩn bị chỉ 5 giây, và cảnh báo Tank được ưu tiên có thể chen ngang 8 cue của D22–D23.
6. **Không có giọng đọc:** `audio` rỗng ở 28/28 cảnh, cũng không có tiếng squelch radio.

**Đề xuất viết lại** (đã kiểm độ dài với tiền tố dài nhất, đều ≤ 40 ký tự, 2 dòng). Tên người nói chỉ là ví dụ; runtime đổi vai theo roster nên cần biến thể theo người nói.

| Cue                                           | Viết lại                                                                                                                                               |
| --------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------ |
| D08 (thay 5 cue), gieo nghi ngờ               | `Raven: Front desk was shut. They still` / `took AL-04 at the back door.` · `Command: Someone kept this quiet.` / `Get upstairs. Find who it was for.` |
| D06 (sửa cả lỗi "chỉ dispatch ký")            | `Raven: Hale signed it out. Nobody` / `signed it in. Just 02:40.` · `Command: Then 02:40 is our only thread.` / `The vault's next. Expect company.`    |
| D05 (bỏ "Logistics", không lỗi thời)          | `Raven: Good. That case stays cold now.` / `Whoever sealed it wanted it kept.`                                                                         |
| D15                                           | `Raven: Timer's locked. Can't rush it.` / `Backs to the case. Let them come.`                                                                          |
| D17                                           | `Command: No. It's out of your hands now.` / `Stay alive till they confirm.`                                                                           |
| D22 (dời lên lúc lấy E-02, trước bước truyền) | `Client: Strip the names. Nobody needs to` / `know who those numbers were.`                                                                            |
| D23                                           | `Command: They had names. Send every one.` / `On my authority. Not theirs.`                                                                            |
| D20 (câu kết)                                 | `Raven: Copy. Make sure they read` / `the names before the numbers.`                                                                                   |

Chuẩn để viết lại đã có sẵn trong dự án: các thư tay tùy chọn (súp trong hộp xanh, tấm ảnh con chó) là phần văn tốt nhất.

### 5.3 Phát hiện đã thống nhất

| ID    | Mức             | Phát hiện                                                                                                                                                                                                                                            | Bằng chứng                                                                                                                | Hướng sửa                                                                 |
| ----- | --------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------- |
| D2-01 | P2 [TRANH CHẤP] | Hint đầu Factory bảo đi theo waypoint nhưng chưa dạy phím V. Playtest mù không thấy waypoint nào.                                                                                                                                                    | [CampaignHUD.Navigation.cs:200](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.Navigation.cs:200) · [PLAYTEST]       | Dạy phím (lấy theo binding thật) ngay lúc đáp.                            |
| D2-02 | P2 (rủi ro)     | Reader khóa di chuyển, ngắm và bắn. Reader chỉ tự đóng khi người đọc bị hạ, không đóng khi trúng đòn. Không có cảnh báo co-op. Hồ sơ dài 86–97 từ phải cuộn, không lật trang.                                                                        | [CampaignHUD.Reader.cs:125](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.Reader.cs:125)                            | Hạ tờ giấy khi trúng đòn, giữ vị trí đọc. Đưa summary lên đầu trang.      |
| D2-03 | P2 [TRANH CHẤP] | Radio lặp lại chỉ dẫn và kéo dài đúng lúc người chơi cần hành động (5.2 mục 1–2).                                                                                                                                                                    | [CampaignContentCatalog.asset:1328](../Assets/FPS/Features/World/Content/Campaign/Data/CampaignContentCatalog.asset:1328) | Bỏ câu xác nhận, giữ phản ứng và thông tin mới.                           |
| D2-04 | P2              | Đối đáp D22–D23 đến sau khi xác nhận truyền.                                                                                                                                                                                                         | [CampaignMissionController.cs:723](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs:723)              | Dời lên lúc lấy kiện E-02.                                                |
| D2-05 | P2 (rủi ro)     | D21 bảo đi tới thang trong khi chức năng quét đích còn bị khóa.                                                                                                                                                                                      | [CampaignHUD.Navigation.cs:193](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.Navigation.cs:193)                    | Mở quét đích ngay khi BRT xác nhận.                                       |
| D2-06 | P2              | Lab: bước 15 "Trace" thừa. Archive tự đánh dấu cả Trace lẫn Index, nhưng radio vẫn hai lần chỉ người chơi tới console 15.                                                                                                                            | [CampaignTypes.cs:550](../Assets/FPS/Features/Missions/Runtime/CampaignTypes.cs:550)                                      | Gộp bước 15 với 16.                                                       |
| D2-07 | P2              | Bộ đếm hint bị reset khi đồng đội nhặt file, và không xét khoảng cách tới câu đố. Tầng 3 tự hiện ở giây 75 và đưa luôn đáp án. 15 hint ghi cứng `[F]` dù Interact đổi phím được. Đáp án nằm ở 4–5 tầng cùng lúc (summary, hint 3, radio, objective). | [CampaignTypes.cs:98](../Assets/FPS/Features/Missions/Runtime/CampaignTypes.cs:98)                                        | Chỉ đếm giờ khi đứng gần câu đố. Tầng 3 bật bằng phím. Lấy tên phím động. |
| D2-08 | P2              | FILE_09 hé lộ kết cục của ba nhân vật trước khi người chơi xác minh.                                                                                                                                                                                 | [CampaignHUD.Reader.cs:221](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.Reader.cs:221)                            | Chỉ mở toàn văn sau khi xác minh.                                         |
| D2-09 | P2              | Journal "RECORDED TRANSMISSIONS" lưu câu tiêu đề của Canon, là câu người chơi không hề nghe. Không lưu D22–D23.                                                                                                                                      | [CampaignDialogue.cs:80](../Assets/FPS/Features/Missions/Runtime/CampaignDialogue.cs:80)                                  | Ghi đúng các cue đã phát.                                                 |
| D2-10 | P3              | Hai lần giữ phím ở cùng hộp điện Northbridge. Mask B2 có thể lệch giữa hai peer (server vẫn chấm đúng).                                                                                                                                              | [CampaignHUD.cs:292](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.cs:292)                                          | Gộp thao tác; đồng bộ panel.                                              |
| D2-11 | P3              | FILE_20 lộ mã biên tập `(D21)`. 21 hồ sơ đều dài 86–97 từ dù thể loại khác nhau, nhiều hồ sơ kết bằng một câu răn.                                                                                                                                   | [CampaignContentCatalog.asset:562](../Assets/FPS/Features/World/Content/Campaign/Data/CampaignContentCatalog.asset:562)   | Cho độ dài theo thể loại; bỏ câu răn.                                     |

Hai bên đã bác một nhận định: D06 hỏi chữ ký ở nơi nhận, không mâu thuẫn với FILE_02. Câu thoại chỉ cần nói rõ hơn.

## 6. D3 — UI, màn hình, vật phẩm, map

### 6.1 Phát hiện chặn: radio Factory (D3-01, P0)

| Dữ kiện                                        | Giá trị                                                          |
| ---------------------------------------------- | ---------------------------------------------------------------- |
| Radio `OBJ_ExtractionRadio` (world)            | (129,6; 0,8; 93,7)                                               |
| Box `FactoryPreparation`                       | tâm (112; 1,5; 105), kích thước 18×4×18, tức x 103–121, z 96–114 |
| Khoảng cách từ mép box gần nhất tới radio      | 8,9 m (tầm với 2,5 m tính từ mắt = chân + 1,55 m)                |
| Số vị trí chân vừa trong tầm với vừa trong box | Factory **0** / 12.511 · Asylum 1.203 · Lab 4.787                |

- **Điều kiện server.** Khi giữ F đủ thời gian, server xét `Contains(preparationArea, actor.transform.position)`. Nếu sai thì xóa hold, không phản hồi gì ([CampaignMissionController.cs:708](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs:708), [CampaignChapterRoot.cs:20](../Assets/FPS/Features/Missions/Runtime/CampaignChapterRoot.cs:20)). Main agent đã tự đọc hai chỗ này.
- **Không có đường nới điều kiện.** Không có ngoại lệ solo, không có fallback cho `FactoryRoute`, box cũng không bị prefab override.
- **Codex kiểm độc lập:** server đo tới tâm collider của radio, được ưu tiên hơn `interactionPoint`. Codex kiểm cả prefab lẫn override trong scene ([collider radio](../Assets/FPS/Scenes/GameScene.unity:336816), [box](../Assets/FPS/Scenes/GameScene.unity:411885)) và ra cùng kết quả 8,9 m. Codex đã rút nhận định "chưa có P0" của vòng 1. Ở commit `37f54d20` (22/11), radio nằm đúng tâm box. Commit `f0ac7c6b` (01/12, "commit pending world, scene…") dời radio đi, còn box giữ nguyên.
- **Vì sao test không bắt được.** Test HUD ép phase bằng reflection, rồi dịch người chơi vào tâm box ([HudReviewCapture.cs:192](../Assets/Tests/HudReview/PlayMode/HudReviewCapture.cs:192)). Kể từ 01/12 chưa báo cáo nào chạy Factory tới bước Route.
- **Sửa:** dời box hoặc trả radio về chỗ cũ. Kiểm tra vùng ngay khi bắt đầu giữ và báo lý do hủy. Thêm test cấu hình kiểm `Contains` cho cả ba encounter.
- **Kiểm chứng:** host và client giữ F ở radio sau khi hạ Tank; phase phải chuyển sang Preparing.

### 6.2 Màn hình và quy tắc UI

- **Màn có:** MainMenu, Play online, Settings, Lobby/WaitingRoom, Loading, HUD, CampaignHUD (tracker, reader, terminal), Journal, Debrief, Pause + xác nhận Leave. Tất cả đã dựng sẵn trong scene/prefab; code runtime chỉ tạo node layout ([HudLayout.cs](../Assets/FPS/Features/UI/Runtime/HudLayout.cs)). Menu lấy màu từ một theme chung.
- **Font:** UI thực tế dùng 2 họ font (Liberation, Teko) cộng 3 họ cho tài liệu diegetic, chấp nhận được. Tuy vậy, theme khai báo 8 cỡ chữ trong khi quy tắc là 3, GameScene lưu 15 giá trị `m_fontSize`, và font số không thống nhất (theme Teko-Bold, HUD Teko-Regular). [SelectedTheme.asset:19](../Assets/FPS/Features/UI/Content/Resources/HudSkin/SelectedTheme.asset:19)
- **Màu:** cam đang dùng cho thông tin (dòng gợi ý ở đáy màn, chỉ số nhiễm > 0, máu đồng đội ≤ 50%), trái quy tắc "cam = hành động". Playtest xác nhận dòng gợi ý cam hai dòng khó đọc trên nền trời sáng.

### 6.3 Map và kích thước

| Chương  | Tổng đường thẳng                              | Đi bộ 3,5 m/s | Chạy 7 m/s | Ghi chú                                                                                      |
| ------- | --------------------------------------------- | ------------- | ---------- | -------------------------------------------------------------------------------------------- |
| Factory | 581 m (Logistics trước) / 749 m (Power trước) | 166 / 214 s   | 83 / 107 s | Từ điểm đáp tới mục tiêu đầu 233–274 m (đường thật 266–322 m). Quay lại Shipping→Case 143 m. |
| Asylum  | 123 m                                         | 35 s          | 18 s       | Gọn. Thang B2 thẳng trên điểm đến của Lab (xuống 15,5 m), khớp không gian.                   |
| Lab     | 208 m                                         | 59 s          | 30 s       | Hợp lý.                                                                                      |

Đây là khoảng cách đường thẳng; đường đi thật dài hơn khoảng 1,1–1,4 lần.

Kích thước vật phẩm (đo collider và mesh, hai bên khớp nhau): cầu chì 14 cm, hộp chứng cứ 62×48×33 cm, medkit 23 cm, lọ thuốc 11 cm là hợp lý. Có hai điểm lệch: giấy hồ sơ phóng ×1,45 thành 0,30×0,42 m (cỡ A3), và lựu đạn 16 cm (to gần gấp đôi M67 thật, có thể là chủ ý cho dễ thấy).

### 6.4 Phát hiện khác

| ID    | Mức                | Phát hiện                                                                                                                                                                                               | Bằng chứng                                                                                                                                                     | Hướng sửa                                                                                                                                                                                                           |
| ----- | ------------------ | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| D3-02 | P1/P2 [TRANH CHẤP] | Standalone mặc định Very Low; Settings không có độ phân giải, cửa sổ, FOV, độ sáng. Playtest xác nhận.                                                                                                  | [QualitySettings.asset:330](../ProjectSettings/QualitySettings.asset:330) · [SettingsManager.cs:112](../Assets/FPS/Features/UI/Runtime/SettingsManager.cs:112) | Đặt mặc định Medium/High; thêm các control còn thiếu.                                                                                                                                                               |
| D3-03 | P2                 | Cầu chì và hai hộp chứng cứ vẫn nằm trên map sau khi đã nhặt. Lắp cầu chì xong, tủ điện vẫn không hiện cầu chì.                                                                                         | [CampaignInteractable.cs:163](../Assets/FPS/Features/Missions/Runtime/CampaignInteractable.cs:163)                                                             | Ẩn/hiện theo trạng thái key item do server phát.                                                                                                                                                                    |
| D3-04 | P2                 | Cụm vũ khí/túi đồ chiếm 750×348 trên 1920×1080 (39% × 32%). Playtest đo được khoảng 1/3 bề ngang.                                                                                                       | [HudLayout.cs:12](../Assets/FPS/Features/UI/Runtime/HudLayout.cs:12)                                                                                           | Thu gọn; chỉ hiện đạn dự trữ khi cần.                                                                                                                                                                               |
| D3-05 | P2                 | Màu và cỡ chữ lệch quy tắc dự án (6.2).                                                                                                                                                                 | [SelectedTheme.asset:19](../Assets/FPS/Features/UI/Content/Resources/HudSkin/SelectedTheme.asset:19)                                                           | Đổi gợi ý sang trắng/xám trên plate 9-slice; gom bậc cỡ chữ.                                                                                                                                                        |
| D3-06 | P2                 | Gamepad chỉ có Move, Look, Fire. Focus bị xóa sau khi đóng popup, chỉ Debrief khôi phục lại.                                                                                                            | [SettingsUI.cs:470](../Assets/FPS/Features/UI/Runtime/SettingsUI.cs:470)                                                                                       | Bổ sung binding nếu cam kết tay cầm.                                                                                                                                                                                |
| D3-07 | P3                 | Sensitivity hiện 0,1: hàm migration nhân giá trị cũ với 0,175 rồi kẹp. Bản cài sạch, theo code, ra 0,35. Lỗi chỉ xảy ra trên máy có PlayerPrefs của build cũ.                                           | [SettingsManager.cs:193](../Assets/FPS/Features/UI/Runtime/SettingsManager.cs:193)                                                                             | Chỉ migrate khi key cũ đúng là do build cũ ghi.                                                                                                                                                                     |
| D3-08 | P3                 | Tiêu đề cửa sổ là "FPS". Màu salmon cũ vẫn còn serialized, và tool Editor có thể mang nó trở lại. Enter phát tiếng click hai lần. Host bấm Leave Room ở lobby thì cả phòng bị ngắt ngay, không hỏi lại. | [ProjectSettings.asset:16](../ProjectSettings/ProjectSettings.asset:16)                                                                                        | Đặt productName "Outbreak Protocol". Đường dẫn save phụ thuộc vào tên này (`CampaignCheckpoint.cs:93`), nên phải giữ hoặc migrate checkpoint cũ. Dọn token màu cũ. Hỏi xác nhận khi host rời lobby mà còn đồng đội. |

## 7. D4 — Hoạt ảnh, camera, âm thanh

**Animator:** quét 43 controller (423 state, 544 transition). Có 197 transition duration 0, nhưng phần lớn là state súng do code điều khiển bằng `Animator.Play`, nên không gây khựng. Không có exit-time không điều kiện trên state loop. Không dùng NetworkAnimator: enemy replicate bằng struct, player dùng `PlayerVisibilityController`.

**Âm thanh:** trong 187 ô `{fileID: 0}`, 126 ô là trường legacy đã có đường thay thế, không phải thiếu tiếng. Các chỗ im lặng thật:

- radio 28/28;
- tiếng ho nhiễm 4;
- rotor và cửa trực thăng lúc insertion.

| ID    | Mức             | Phát hiện                                                                                                                                                                                                    | Bằng chứng                                                                                                                                                                                                                              | Hướng sửa                                                     |
| ----- | --------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------- |
| D4-01 | P2 [TRANH CHẤP] | Trên peer, Tank có thể phát lại động tác lấy đà sau khi impact đã xảy ra. Cửa sổ chiêu 2,233 s, impact ở 1,2 s.                                                                                              | [SI_Tank.cs](../Assets/FPS/Features/Characters/Enemies/Runtime/SpecialInfected/SI_Tank.cs)                                                                                                                                              | Khởi tạo đúng pha khi nhận state.                             |
| D4-02 | P2              | Spectator để hai AudioListener cùng bật, nên âm thanh được lọc theo khoảng cách tính từ xác chết. Camera đặt theo offset cứng, không tránh tường. Khi đồng đội cuối bị gục, không còn camera dự phòng nào.   | [SpectatorController.cs:47](../Assets/FPS/Features/UI/Runtime/SpectatorController.cs:47) · [GameAudioHost.cs:63](../Assets/FPS/Features/Audio/Runtime/GameAudioHost.cs:63)                                                              | Chuyển listener theo camera; SphereCast; cho xem người gục.   |
| D4-03 | P2              | Flash và tracer của người khác dùng socket góc nhìn thứ nhất. Warden ở góc nhìn thứ ba không có hoạt ảnh bắn (thiếu tham số `Fire`).                                                                         | [WeaponFireHandler.cs](../Assets/FPS/Features/Weapons/Runtime/WeaponFireHandler.cs) · [CloveWarden_GenericPathBound.controller](../Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Warden/CloveWarden_GenericPathBound.controller) | Dùng socket góc nhìn thứ ba; làm Fire theo mẫu Bucky.         |
| D4-04 | P2              | Screamer và Infector dùng chung clip `danteroar`/`dantepunch`. Client không nhận được báo sớm của Infector.                                                                                                  | [Infector.prefab](../Assets/FPS/Features/Characters/Content/Enemies/Infector/Prefabs/Infector.prefab)                                                                                                                                   | Mỗi special một bộ clip riêng, đồng bộ cue.                   |
| D4-05 | P2              | Tiếng ho phát 2D trên bus UI, nên đồng đội không biết ai đang hút zombie.                                                                                                                                    | [PlayerInfectionController.cs:330](../Assets/FPS/Features/Characters/Player/Runtime/PlayerInfectionController.cs:330)                                                                                                                   | Phát 3D tại vị trí lấy từ RPC.                                |
| D4-06 | P2              | Radio chỉ có phụ đề. Cảnh báo ưu tiên như "Screamer!" chỉ hiện bằng chữ giữa giao tranh.                                                                                                                     | [CampaignContentCatalog.asset](../Assets/FPS/Features/World/Content/Campaign/Data/CampaignContentCatalog.asset)                                                                                                                         | Phát squelch radio mỗi khi có caption; giọng đọc là tùy chọn. |
| D4-07 | P2              | Cảnh insertion không có tiếng rotor hay tiếng cửa.                                                                                                                                                           | [HelicopterInsertionRappel.cs](../Assets/FPS/Features/Missions/Runtime/HelicopterInsertionRappel.cs)                                                                                                                                    | Gắn cue theo timeline của cảnh.                               |
| D4-08 | P3              | Tốc độ quay bằng gamepad phụ thuộc FPS.                                                                                                                                                                      | `MouseMovement.cs:263`                                                                                                                                                                                                                  | Nhân theo thời gian.                                          |
| D4-09 | P3              | Sepsis tick dùng flash và camera kick giống hệt khi bị đánh từ hướng không xác định. Khi bị kick, tâm màn hình lệch so với hướng đạn.                                                                        | [PlayerInfectionController.cs](../Assets/FPS/Features/Characters/Player/Runtime/PlayerInfectionController.cs)                                                                                                                           | Tách cue cho Sepsis.                                          |
| D4-10 | P3              | Hitmarker không có tiếng. Sáu súng dùng chung một impact đá. Bước chân không phân theo bề mặt. Ambience dùng một bed chung cho cả ba chương. Mixer không có limiter. Revive không có hoạt ảnh của người cứu. | `HUDManager.cs:775` · `GameMusic.cs:97`                                                                                                                                                                                                 | Bổ sung theo thứ tự: hit-tick, ambience theo chương, limiter. |
| D4-11 | P3              | Client vào muộn đúng lúc xác còn tồn tại (khoảng 3 giây) có thể thấy hoạt ảnh chết phát lại.                                                                                                                 | `EnemyAI.cs:240`                                                                                                                                                                                                                        | Nhảy thẳng tới khung cuối Death.                              |

**Điểm mạnh:**

- Hit reaction do server quyết định và replicate (gộp burst, không replay đòn cũ).
- Audio đi qua pool có giới hạn voice, take không lặp. Chủ súng nghe 2D, người khác nghe 3D.
- Nhạc đổi theo pha Director, có hysteresis.
- Tiếng reload bám timeline phía server.
- Camera súng depth-only, có 4 chỉ báo hướng sát thương (ở solo).

## 8. D5 — Chiến đấu và sinh tồn

| Súng     | Damage  | RPM | Băng/Dự trữ | DPS burst/liên tục | Có trong campaign               |
| -------- | ------- | --- | ----------- | ------------------ | ------------------------------- |
| Vandal   | 25      | 585 | 25/75       | 244/123            | **Có** (mặc định cả 4 nhân vật) |
| Classic  | 20      | 405 | 12/24       | 135/68             | **Có** (súng phụ, dùng khi gục) |
| Warden   | 45      | 390 | 15/45       | 292/140            | Không                           |
| Odin     | 20      | 720 | 100/200     | 240/150            | Không                           |
| Operator | 150     | 36  | 5/10        | 90/62              | Không                           |
| Bucky    | 8×18,75 | 66  | 5/40        | 165/92             | Không                           |

**Số viên Vandal để hạ (thân / đầu):**

- Zombie: 4/1 khi solo, 9/3 khi đội 4.
- Infector: 20/5 khi solo, 48/12 khi đội 4.
- Tank: 100/25 cho mỗi đầu người. Đó đúng bằng toàn bộ đạn một người mang.

HP Tank thực tế còn nhân với m (0,85–1,15) và đếm cả client đang spectate.

| ID    | Mức             | Phát hiện                                                                                                                                                                                                                      | Bằng chứng                                                                                                                                                                                                                                                         | Hướng sửa                                                                              |
| ----- | --------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ | -------------------------------------------------------------------------------------- |
| D5-01 | P2 [TRANH CHẤP] | Trận mới chỉ có Vandal và Classic: không scene nào đặt `PickupItem` loại Weapon. Bốn súng còn lại là nội dung chết, chỉ có thể quay lại qua checkpoint cũ.                                                                     | [PickupItem.cs:177](../Assets/FPS/Features/Interaction/Runtime/PickupItem.cs:177)                                                                                                                                                                                  | Chốt phạm vi loadout. Nâng P1 nếu demo cam kết đủ sáu súng.                            |
| D5-02 | P2 [TRANH CHẤP] | Đạn để hạ Tank Factory: 2.500 HP mỗi đầu người, mỗi người cần khoảng 89–120 viên trong khi mang tối đa 100.                                                                                                                    | [EnemyScalingProfile.asset](../Assets/FPS/Features/AI/EnemyScalingProfile.asset) · [Tank.prefab](../Assets/FPS/Features/Characters/Content/Enemies/Tanker/Prefabs/Tank.prefab)                                                                                     | Cân lại theo telemetry; đặt thùng đạn trong arena.                                     |
| D5-03 | P2              | Friendly fire full damage, có hitmarker, mỗi điểm damage trừ 0,25 giây bleedout (5 viên Vandal giết một đồng đội đang gục). Frag gây sát thương cả đồng đội và người ném.                                                      | [WeaponFireHandler.cs](../Assets/FPS/Features/Weapons/Runtime/WeaponFireHandler.cs) · [PlayerHealth.cs:283](../Assets/FPS/Features/Characters/Player/Runtime/PlayerHealth.cs:283) · [SurvivalDamage.cs](../Assets/FPS/Features/Survival/Runtime/SurvivalDamage.cs) | Chốt chính sách. Nếu giữ thì giảm còn khoảng ×0,1, bỏ hitmarker và miễn cho người gục. |
| D5-04 | P2              | Đội 3 người có ít thùng đạn nhất tính theo đầu người (3/6/6/9 thùng cho đội 1–4). Kho dự phòng kích hoạt khi thiếu đạn, nhưng bên trong không có đạn. Lấy thùng khi đang cầm Classic chỉ được 12 viên, và cả đội mất thùng đó. | [CampaignTypes.cs](../Assets/FPS/Features/Missions/Runtime/CampaignTypes.cs) · [SurvivalRules.cs](../Assets/FPS/Features/Survival/Runtime/SurvivalRules.cs)                                                                                                        | Thêm thùng cho đội 3; cho kho dự phòng có đạn; mặc định nạp cho súng chính.            |
| D5-05 | P2              | Frag tối đa 100 damage, không hạ được zombie đầy máu ở Medium khi đội từ 2 người (135–205 HP). Feedback #4 có thể đổi từ "ném không trúng" thành "trúng mà không chết".                                                        | [SurvivalRules.cs:15](../Assets/FPS/Features/Survival/Runtime/SurvivalRules.cs:15)                                                                                                                                                                                 | Chốt vai trò của frag; nhân theo hệ số HP.                                             |
| D5-06 | P2              | Chỉ Infector gây nhiễm, không có tiến triển thụ động. Khi solo, lần cấy đầu (30) chưa tới ngưỡng Symptomatic (31). Antidote dư dả. Cơ chế mang tên game hầu như không tạo áp lực chiến thuật.                                  | [SI_Infector.cs](../Assets/FPS/Features/Characters/Enemies/Runtime/SpecialInfected/SI_Infector.cs) · [PlayerInfectionController.cs](../Assets/FPS/Features/Characters/Player/Runtime/PlayerInfectionController.cs)                                                 | Đo áp lực nhiễm trước, sau đó chỉnh liều và số antidote.                               |
| D5-07 | P2              | Ở co-op không có dấu chỉ hướng sát thương (chủ ý theo Report 78). Khi đang gục thì không có hitmarker và không có tín hiệu mất bleedout.                                                                                       | `Reports/78-…md:3` · `HUDManager.cs:941`                                                                                                                                                                                                                           | Đo khả năng định hướng ở co-op trước khi đổi HUD.                                      |
| D5-08 | P2              | Zombie có thể mất đường tiếp cận ở gờ cao và đường đứt (Northbridge từng đo 6 chặng `PathPartial`).                                                                                                                            | [REPORT] [12-tank-playthrough-host-client-2026-11-11.md](12-tank-playthrough-host-client-2026-11-11.md)                                                                                                                                                            | Sửa các điểm tái hiện được.                                                            |
| D5-09 | P3              | Các trường spread trong WeaponData không được dùng vì stability curve ghi đè.                                                                                                                                                  | `WeaponServerState.cs:157`                                                                                                                                                                                                                                         | Ẩn trường hoặc ghi rõ.                                                                 |

Hai bên đã bác hai nhận định. Revive **có** bị ngắt khi người cứu trúng đòn hoặc bắn, nên không phải "gục vô hạn". Sepsis **có** thể làm gục hoặc chết.

**Điểm mạnh:**

- Hitscan do server tính, có lag compensation. Hitbox đầu ×4, tay ×0,75, chân ×0,5 đồng nhất trên mọi prefab địch.
- Medkit chống spam: tự dùng mất 4 giây, dùng cho đồng đội 2,5 giây, bị hủy khi trúng đòn.
- Quỹ đạo lựu đạn dự đoán dùng cùng mô hình vật lý với lúc bay thật.

## 9. D6 — Netcode, kỹ thuật, build

| ID    | Mức             | Phát hiện                                                                                                                                                | Bằng chứng                                                                                                                                                                                                      | Hướng sửa                                       |
| ----- | --------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ----------------------------------------------- |
| D6-01 | P2              | Ghi checkpoint lỗi chỉ hiện trong log. Người chơi không biết mình chưa được lưu.                                                                         | [CampaignMissionController.cs:849](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs:849)                                                                                                    | Hiện mốc đã lưu, cho thử lại.                   |
| D6-02 | P2 [TRANH CHẤP] | Build QA không có định danh commit (xem G3). Hai bên chưa thống nhất việc lệch build có phải nguyên nhân Overflow hay không.                             | [CampaignPeerBuild.cs:23](../Assets/FPS/Features/Missions/Editor/CampaignPeerBuild.cs:23)                                                                                                                       | Ghi build ID và protocol vào log.               |
| D6-03 | P2              | Host đóng game thì client có thể ngồi chờ reconnect tới timeout 30 giây, không có UI báo.                                                                | [NetworkGameManager.cs:904](../Assets/FPS/Features/Networking/Runtime/NetworkGameManager.cs:904)                                                                                                                | Thống nhất một đường thoát chủ động.            |
| D6-04 | P2              | Thiếu test trực tiếp cho parser kết nối, pickup ledger, party gate và quyền RPC. Repo có 47 file test C# (149 test), nhưng không còn test Director nào.  | [CampaignTypes.cs:325](../Assets/FPS/Features/Missions/Runtime/CampaignTypes.cs:325)                                                                                                                            | Bổ sung ca biên; lưu XML.                       |
| D6-05 | P3              | Hai RPC phản hồi để quyền gọi mặc định là Everyone. Ba RPC lobby không kiểm pha.                                                                         | [CampaignMissionController.cs:771](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs:771) · [WaitingRoomManager.cs:248](../Assets/FPS/Features/Networking/Runtime/WaitingRoomManager.cs:248) | Đặt `InvokePermission.Server`; thêm guard pha.  |
| D6-06 | P3              | Hai fixture đã xóa vẫn nằm trong danh sách prefab mạng.                                                                                                  | [DefaultNetworkPrefabs.asset:98](../Assets/DefaultNetworkPrefabs.asset:98)                                                                                                                                      | Gỡ các mục treo.                                |
| D6-07 | P3              | Nội suy người chơi phải chờ nạp lại buffer khi buffer cạn. Riêng zombie dùng delta không tin cậy (5 cm, 1°): Codex đã rút nhận định cũ về phần này.      | `PlayerMovement.cs:875`                                                                                                                                                                                         | Chỉnh đệm theo số đo.                           |
| D6-08 | P3              | LINQ và cấp phát trong các pha campaign; một asmdef runtime; nhiều singleton; 778 dòng code Factory cũ đã chết; package Cinemachine nhúng mà không dùng. | [CampaignMissionController.cs:348](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs:348)                                                                                                    | Cache danh sách; dọn nhánh cũ sau khi xác minh. |
| D6-09 | P3              | Mỗi nấc kéo thanh độ nhạy ghi PlayerPrefs một lần.                                                                                                       | [SettingsManager.cs:140](../Assets/FPS/Features/UI/Runtime/SettingsManager.cs:140)                                                                                                                              | Chỉ ghi khi kéo xong.                           |

## 10. D7 — Front-end, bản sắc, art, nội dung chơi lại

```
[Cửa sổ "FPS"] → MainMenu (Play online · Settings · Quit; không Continue, How to play, Credits)
 → Create/Join → Lobby (operator chỉ có codename, độ khó không mô tả; solo chơi được nhưng không nói)
 → Loading (ảnh hành lang lab, chỉ chữ "Loading…") → Insertion: rappel trực thăng ★
 → Factory → Northbridge → Lab B2 → Completed: D20 + 10 s → Debrief → host "End session" (cả đội giải tán)
                                  ↘ Failed → Debrief: host chỉ có Retry, Esc bị chặn ⛔ ngõ cụt
```

| ID    | Mức             | Phát hiện                                                                                                                                                                                                                                  | Bằng chứng                                                                                                                   | Hướng sửa                                                                                |
| ----- | --------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ | ---------------------------------------------------------------------------------------------------------------------------- | ---------------------------------------------------------------------------------------- |
| D7-01 | **G1**          | xem mục 2.                                                                                                                                                                                                                                 |                                                                                                                              |                                                                                          |
| D7-02 | P1              | Khóa luận chưa ghi nguồn asset (xem G2). Credit bắt buộc của SunGraphica và hơn 20 model CC-BY không hiển thị ở đâu (node `ArtCredits` đang inactive). `LAB_C2/C3` dùng giấy phép CC BY-NC. Tank, Screamer, Copzombie không có file nguồn. | [SettingsPanel.prefab:11217](../Assets/FPS/Features/UI/Content/Prefabs/SettingsPanel.prefab:11217)                           | Thêm màn Credits sinh từ các file SOURCE; bổ sung hồ sơ quyền.                           |
| D7-03 | P1              | Màn thua của host là ngõ cụt (trùng mục P1 #1 của báo cáo PlayerExperienceAudit).                                                                                                                                                          | [CampaignStatusUI.cs:178](../Assets/FPS/Features/UI/Runtime/CampaignStatusUI.cs:178)                                         | Thêm End session có xác nhận.                                                            |
| D7-04 | P1 (rủi ro)     | Không có lớp dạy điều khiển nào; grep `tutorial`/`onboard` ra 0. Playtest xác nhận.                                                                                                                                                        | [SettingsUI.cs:338](../Assets/FPS/Features/UI/Runtime/SettingsUI.cs:338)                                                     | Trong 60 giây đầu ở Factory, hiện thẻ phím theo binding thật; cho xem lại trong Journal. |
| D7-05 | P2 [TRANH CHẤP] | Menu không có premise, không nói "1–4 người, solo được". Tiêu đề cửa sổ "FPS".                                                                                                                                                             | [WaitingRoomManager.cs:265](../Assets/FPS/Features/Networking/Runtime/WaitingRoomManager.cs:265)                             | Thêm một dòng premise và "1–4 players". Nâng P1 nếu người mới không tự Deploy solo được. |
| D7-06 | P2              | Bốn operator chỉ có codename: không ảnh, không vai trò, cùng 100 HP. "DOC" gợi medic nhưng không có chức năng tương ứng. Bốn mức độ khó (gồm Pandemonium) không có mô tả.                                                                  | [PlayerPrefabCatalog.asset](../Assets/Resources/PlayerPrefabCatalog.asset) · [basic_gdd.md:46](../Documents/basic_gdd.md:46) | Thêm ảnh và một dòng mô tả; sửa GDD cho khớp thực tế.                                    |
| D7-07 | P2              | Tên súng hiển thị trùng Riot ("VANDAL AMMO"). Icon phụ thuộc vào tên.                                                                                                                                                                      | `Vandal.asset:15` · `HUDManager.cs:617`                                                                                      | Đổi tên hiển thị; nối icon bằng asset.                                                   |
| D7-08 | P2              | Loading dùng nền B2 trước Factory. Bệ tượng vẫn khắc "Karlheinz Asylum" ngay dưới HUD "Northbridge".                                                                                                                                       | [GameScene.unity](../Assets/FPS/Scenes/GameScene.unity)                                                                      | Đồng bộ nền, briefing và biển tên.                                                       |
| D7-09 | P2              | Debrief không bàn giao truyện (không nhắc P046). Hai dòng case luôn là "Secured". Muốn chơi lại thì cả đội phải lập phòng mới. Checkpoint trước cao trào B2 vẫn còn sau khi thắng.                                                         | [CampaignStatusUI.cs:167](../Assets/FPS/Features/UI/Runtime/CampaignStatusUI.cs:167)                                         | Thêm 2–3 dòng epilogue theo Canon; thêm "Return to lobby".                               |
| D7-10 | P2              | Art direction trộn nhiều nguồn: nhân vật hero-shooter stylized, prop bán thực tả, quái FPSC đời cũ, zombie Mixamo [SUY LUẬN, cần ảnh Game View].                                                                                           | `Assets/ThirdParty/*`                                                                                                        | Khi thay nhân vật cho G1, chọn một bộ cùng phong cách với prop.                          |
| D7-11 | P3              | Nội dung chơi lại: Director và tiếp tế đổi nhịp, nhưng mọi lời giải cố định.                                                                                                                                                               | [CampaignTypes.cs:529](../Assets/FPS/Features/Missions/Runtime/CampaignTypes.cs:529)                                         | Hiện danh sách hồ sơ còn thiếu theo chương.                                              |

**Điểm mạnh:**

- Nguồn gốc môi trường ghi rất kỹ (SOURCE.md có tác giả, URL, giấy phép, SHA-256). Nhạc, ambience và tiếng zombie đều là CC0.
- Tên fiction đã tách khỏi tên asset.
- Cảnh rappel an toàn khi chơi mạng và được người chơi mù khen.

## 11. D8 — Khóa luận so với code

| Khẳng định trong khóa luận                                                                          | Thực tế                                                                                                                       | Kết luận             |
| --------------------------------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------- | -------------------- |
| NGO, NetworkVariable, RPC; Input System; AI Navigation                                              | Đúng (NGO 2.13.1, khoảng 50 RPC)                                                                                              | Đúng                 |
| Unity Transport, host–client                                                                        | Đúng, nhưng kết nối thật đi qua UGS Sessions + Relay + Auth, khóa luận không nhắc                                             | Thiếu                |
| Cinemachine cho camera và rung                                                                      | Package có nhúng nhưng 0 scene/prefab/script dùng; camera tự viết (`MouseMovement`, `RecoilController`, `FirstPersonHeadBob`) | **Sai**              |
| Post Processing trong gameplay                                                                      | PP chỉ có ở MainMenu/Lobby; GameScene không có PP, fog tắt                                                                    | **Sai**              |
| Animation Rigging cho tay và súng                                                                   | Không có trong manifest, không có code IK                                                                                     | **Sai**              |
| Đề tài "điều phối nhịp độ"                                                                          | Code có Director 5 pha + DDA đang bật; khóa luận không mô tả                                                                  | Không truy được      |
| AI "cơ bản", đồng bộ "một số trạng thái"; revive, độ khó theo số người, recoil là "hướng tương lai" | Đã làm xong cả, vượt xa mô tả                                                                                                 | Nói thấp hơn thực tế |

| ID    | Mức             | Phát hiện                                                                                                                                                | Hướng sửa                                                                                                                                                                                                   |
| ----- | --------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| D8-01 | G2              | Chương 4–7 và phụ lục còn nội dung mẫu.                                                                                                                  | Hoàn thiện bản nộp.                                                                                                                                                                                         |
| D8-02 | P1              | Thiếu phần đóng góp Director/DDA.                                                                                                                        | Mô tả năm pha, input thực tế (kể cả `0/0/999`), Protection, công thức ở 4.1.                                                                                                                                |
| D8-03 | P1 [TRANH CHẤP] | GDD lệch evaluator; dải ±15% chỉ là dải đích theo điểm (4.1).                                                                                            | Ghi đúng công thức, biên tier và distress.                                                                                                                                                                  |
| D8-04 | P1 [TRANH CHẤP] | Chưa có thí nghiệm nào về DDA với người chơi. Benchmark V2 chỉ đo CPU và độ trễ. A/B bằng `adaptiveObserveOnly` sẽ đổi cả đường spawn chứ không chỉ DDA. | So cùng một Director, một bên m thích nghi, một bên m cố định = 1. Đảo thứ tự giữa các đội. Đo số lần gục, thời gian encounter, m(t), cộng phiếu đánh giá. N nhỏ nên chỉ báo cáo mô tả, kèm khoảng tin cậy. |
| D8-05 | P1              | Chương 3 khai sai camera, rig và PP.                                                                                                                     | Sửa thành camera tự viết, PP chỉ ở menu.                                                                                                                                                                    |
| D8-06 | P2              | Không tái lập được benchmark: harness bị xóa ở `84561286`, và build V2 có thay đổi chưa commit.                                                          | Gắn số đo với build và fixture.                                                                                                                                                                             |
| D8-07 | P2              | Không có regression test Director hiện hành, không có bảng kết quả test có nguồn.                                                                        | Khôi phục các ca trọng yếu, lưu XML.                                                                                                                                                                        |
| D8-08 | P2              | Thiếu kiến trúc mạng thật (server-authoritative, UGS, tối đa 4 người).                                                                                   | Thêm sơ đồ.                                                                                                                                                                                                 |
| D8-09 | P2              | Thư mục khóa luận và `Reports/FINAL` không nằm trong Git (`.gitignore:146`).                                                                             | Sao lưu bản nộp và gói bằng chứng có manifest.                                                                                                                                                              |
| D8-10 | P3              | Danh mục viết tắt và tài liệu tham khảo còn nội dung mẫu (SDN, IoT). L4D2 chưa cite Booth 2009 ở Chương 2.                                               | Dọn bib.                                                                                                                                                                                                    |

**Câu hỏi hội đồng nhiều khả năng hỏi:**

1. Chương nào trình bày cơ chế điều phối nhịp độ?
2. Làm sao chứng minh DDA tốt hơn độ khó tĩnh?
3. Multiplier chạy trong dải nào, vì sao chọn gain 0,3?
4. Director tốn bao nhiêu CPU? Đây là câu duy nhất đã có số: p95 0,21 ms.
5. Cinemachine dùng ở đâu, mở scene cho xem được không? Câu này sẽ lộ ngay khi demo.
6. Có bao nhiêu test, test Director ở đâu?
7. Ai quyết định state, chống gian lận thế nào, xử lý mất kết nối ra sao?
8. Đã cho bao nhiêu người chơi thử?
9. Khác gì AI Director của L4D2?
10. Model nhân vật lấy từ đâu? Câu này gắn với G1.

## 12. Playtest mù (bản `FPS.exe` build 04/12 00:10)

- **Đi được:** menu → Settings → Create room → Lobby (chọn RAVEN, Medium) → Ready → Deploy → Loading → cảnh rappel → vài giây đầu ở Factory.
- **Dừng lại vì:** khoảng 3 phút sau khi mở game, công cụ điều khiển hủy mọi lần nhấn phím ("user interrupt") do người dùng đang dùng máy. Đây không phải lỗi của game. Agent không lách cơ chế chặn và đã đóng game bình thường.
- **Thấy được:**
  - Không biết chơi solo được.
  - Operator không có mô tả.
  - Không có danh sách phím di chuyển và không có hướng dẫn.
  - Sensitivity 0,1.
  - Very Low, không có tùy chọn độ phân giải.
  - Gợi ý cam khó đọc.
  - Bảng vật phẩm chiếm khoảng 1/3 bề ngang.
  - Tiêu đề cửa sổ "FPS".
  - Loading không liên quan Factory.
  - Ba hướng đi cùng lúc ("case hay power trước?") trong khi chưa thấy waypoint.
- **Khen:** menu gọn, logo đẹp, vào trận nhanh, gợi ý phím ở chân màn hình bấm chuột được, lobby rõ, cảnh trực thăng điện ảnh, HUD máu dễ đọc.
- **Trả lời bốn câu:**
  - Game là gì: hiểu.
  - Mình là ai: hiểu một phần ("Vanguard" là gì thì không rõ).
  - Cần làm gì: chỉ hiểu một nửa.
  - Có muốn chơi tiếp: có, ở mức tò mò.
- **Còn thiếu:** di chuyển, chiến đấu, đọc hồ sơ, âm thanh, waypoint, co-op, 4K. Phần này cần người thật hoặc một máy riêng.

## 13. Tranh chấp còn mở và cách phân xử

| Mục                                | Claude | Codex                        | Phân xử bằng                                                                                             |
| ---------------------------------- | ------ | ---------------------------- | -------------------------------------------------------------------------------------------------------- |
| D1-05 DDA lệch giảm                | P1     | P2                           | Telemetry trận thật: tỉ lệ cửa sổ distress, thời gian m nằm ở sàn.                                       |
| D3-01 softlock Factory             | P0     | P0 (đã rút nhận định vòng 1) | Đã đồng thuận. Chỉ còn cần một lượt chạy Factory tới Route, host và client, để xác nhận trên build thật. |
| D2-01/D2-03/D7-05 chỉ dẫn và radio | P1     | P2                           | Nâng P1 nếu nhóm người mới thường xuyên phải có người nhắc mới tìm được điểm đầu, hoặc bỏ lỡ lệnh.       |
| D5-01 sáu súng                     | P1     | P2                           | Phụ thuộc phạm vi demo có cam kết sáu súng hay không.                                                    |
| D5-02 đạn Tank                     | P1     | P2                           | Telemetry Factory 1–4 người: đạn còn lại khi Tank xuất hiện.                                             |
| D4-01 Tank lấy đà sau impact       | P3     | P2                           | Đo frame/cue khi có jitter, hoặc khi client join giữa đòn slam.                                          |
| D6-02 lệch build gây Overflow      | Có thể | Chưa đủ căn cứ               | Thử hai gói khác nhau, có build ID.                                                                      |

## 14. Chưa kiểm chứng được

- Mọi cảm giác chơi: độ mượt transition, recoil, head bob, độ nghe rõ khi giao tranh, ngưỡng clip của mixer, độ khó thực tế.
- Hiệu năng của build thật (FPS, bộ nhớ, loading). Mới chỉ có benchmark CPU của Director.
- Co-op 4 người qua mạng thật có mất gói.
- D3-01 và D1-01 mới được suy ra từ code và YAML, chưa có log Play Mode.
- Art direction, ánh sáng và tông màu từng chương: cần ảnh Game View.
- Phần lớn playtest (mục 12).

## 15. Điểm mạnh có bằng chứng

1. **Server-authoritative xuyên suốt:** mission, phase, Tank, hitscan có lag compensation, hit reaction, telemetry niêm phong theo tick.
2. **Chống softlock có chủ đích** (Tank fallback, vật phẩm không mất khi chết). D3-01 là lỗi dữ liệu scene, không phải lỗi thiết kế.
3. **AI Director có kiến trúc kiểm chứng được:** lõi thuần C#, policy trong asset, benchmark có phương pháp AB/BA và tự nêu giới hạn.
4. **Kỷ luật nội dung:** 132/132 cue đạt chuẩn độ dài, hồ sơ có thể loại riêng, thư tay viết tốt. Nguồn asset môi trường ghi kỹ.
5. **Kiến trúc audio và mở màn điện ảnh:** pool có giới hạn voice, nhạc theo Director, cảnh rappel đồng bộ đồng hồ server.

## 16. Thứ tự sửa đề xuất

1. **Ngay:** G1 (repo private). Sau đó xác nhận và sửa D3-01 bằng một lượt chạy Factory.
2. **Trước buổi bảo vệ (khóa luận):** G2. Thêm D1-04 (log CSV của Director) để có dữ liệu cho chương thực nghiệm. Sửa D8-05 (Chương 3).
3. **Gameplay cốt lõi:** D1-01, D1-02, D7-03, D3-02, cùng bốn mục P1 còn mở của vòng 1.
4. **Ấn tượng đầu:** D7-04 và D2-01 (dạy phím), productName, mặc định đồ họa, D7-05.
5. **Nội dung:** viết lại thoại theo 5.2 (bắt đầu từ D08, D22, D23), D2-04, D2-06.
6. **Cân bằng:** dựa trên log của bước 2, gồm D1-05, D5-02, D5-03 (chốt friendly fire), D5-05.
7. **Polish:** các mục P3.
8. **Cuối cùng:** build lại có build ID (G3), rồi playtest người thật trọn campaign (G4).

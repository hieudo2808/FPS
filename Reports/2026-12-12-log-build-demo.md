# Log thay đổi cho bản demo — 12/12/2026

Nền: `main` tại `87b43d84` cộng thay đổi chưa commit trong working tree. **Chưa commit, chưa build player.** Bản demo build từ working tree hiện tại sẽ gồm cả thay đổi của phiên này lẫn của các phiên khác (mục 5).

## 1. Thay đổi gameplay

### Đạn và hòm tiếp tế
- **Tổng đạn** (băng + dự trữ):

  | Súng | Cũ | Mới |
  | --- | --- | --- |
  | Vandal | 100 | 25 + 375 = **400** |
  | Classic | 36 | **156** |
  | Warden | 60 | **240** |
  | Operator | 20 | **80** |
  | Odin | 200 | **600** |
  | Bucky | 30 | **90** |

- **Hòm đạn nạp đầy dự trữ**, thay cho luật cũ "½ dự trữ, phải còn chỗ cho cả gói".
  - Hòm chỉ nhận khi dự trữ đã thiếu ít nhất ⅓. Hòm bị từ chối thì không mất.
  - Câu báo HUD mới: "A crate refills you once a third of your reserve is spent."

### Độ khó
- **4 tier cân lại**, chi tiết ở [CanBangDan-DirectorV3-2026-12-12.md §6–6.1](CanBangDan-DirectorV3-2026-12-12.md):
  - Tải Combat danh nghĩa: Easy 0,32 / Medium 0,55 / Hard 0,75 / Pandemonium 0,95 lần năng lực đội, đều nhau ở 1–4 người.
  - HP zombie thường: ×0,85 / 1 / 1,1 / 1,15. Pandemonium cũ là ×3.
  - Sát thương ×0,55 / 0,85 / 1,15 / 1,5. Tốc độ ×0,8 / 0,95 / 1,1 / 1,25. Số zombie đánh cùng lúc: 2 / 3 / 4 / 5.
  - Biên DDA: 0,7–1 / 0,85–1,1 / 0,9–1,1 / 0,95–1,1. Pandemonium cũ lên tới 1,5.
- **Spawn theo số người** đổi từ 1 / 1,2 / 1,4 / 1,6 thành **1 / 1,48 / 1,765 / 1,95**, để tải mỗi người trong co-op bằng solo.
- **Medium thưa hơn bản cũ khoảng 37% khi chơi solo.** Đây là thay đổi người chơi quen sẽ thấy rõ nhất.

### Adaptive Director V3
- Thêm evaluator **Pressure (EWMA)** chạy **shadow**. Mặc định vẫn là Legacy, đổi trong `AdaptiveDifficultyPolicy.asset → activeEvaluator`.
- Mỗi lần đánh giá ghi một dòng log `[DDA #n …]`.
- Không tăng độ khó ngay sau Relax do Protection, hoặc khi roster đổi.
- Sửa lỗi mất finale crescendo khi roster tạm thời rỗng.
- Thêm `TeamSeparation01`: BuildUp dài thêm tối đa 25% khi đội tách xa.
- Watchdog Relax ghi log lý do khi Relax chạm cap 45 s.
- **Sepsis không còn bị tính là áp lực giao tranh.** Trước đây người bị nhiễm khiến Director giảm độ khó và tích exposure dù không có địch.

## 2. Lỗi tìm thấy và sửa khi test hôm nay
- `PressureDifficultyPolicy.Default` trả về policy toàn số 0. Lý do: `new` không đối số trên struct C# là giá trị 0, không gọi constructor có tham số mặc định. AIDirector dùng giá trị này khi không gán asset, nên sẽ chia cho 0 ra NaN. Đã sửa.
- `BalanceBatch1Tests.DDA_StrongTeamTargetsOnePointOneTwoFive` được đổi tên thành `DDA_StrongTeamTargetIsCappedByMediumCeiling`. Kỳ vọng mới là 1,1, theo trần Medium mới.
- Khôi phục `Audio/Content/Weapons/SOURCE.md` và `Audio/Content/Player/SOURCE.md` (kèm `.meta` gốc). Hai file này bị xóa ở `c5766b3f`, làm `AudioContentTests` fail.

## 3. Kết quả kiểm chứng (Unity 6000.5.6f1, Editor qua UnitySkills, chạy nền)
- **Compile:** sạch. Tundra build success, console không có lỗi.
- **Edit Mode:** 1.349 ca, **1.344 pass**, 5 skip, 1 fail lúc kết thúc phiên.
  - Ca fail còn lại: `UnitySkills…RootSkillDoc_ShouldStayWithinByteBudget`. Đây là test của package công cụ UnitySkills (SKILL.md dài hơn ngân sách 85 byte), không thuộc game và không ảnh hưởng bản build.
  - Hai ca UnitySkills khác fail ở lần chạy đầu rồi pass ở lần chạy lại, nên không ổn định.
  - Kết quả chi tiết: `%USERPROFILE%/AppData/LocalLow/HieuDHM/Outbreak Protocol/TestResults.xml`.
- **Chưa chạy:**
  - Play Mode test.
  - Playtest host/client.
  - Chụp Game view 1080p/4K cho câu báo HUD mới.
  - Build player.
- **Mô hình cân bằng:** `Reports/CanBangDan-DirectorV3-2026-12-12/tiers.py --check` PASS. Đây là mô hình, chưa phải dữ liệu playtest.
- **Trạng thái scene khi kết thúc:** `GameScene` đang mở, không dirty.

## 4. Cần lưu ý trước khi phát bản demo
- **Bản quyền âm thanh và tên súng.** Theo `Audio/Content/Weapons/SOURCE.md`, âm thanh súng là âm thanh game Valorant do bạn cung cấp. Chúng chỉ dùng cho dự án giáo dục không công khai, không phải CC0, không được phát hành công khai. Tên súng (Vandal, Classic, Odin…) cũng lấy từ Valorant. **Bản demo chỉ nên dùng nội bộ, ví dụ để bảo vệ hoặc chấm đồ án.** Nếu phát công khai, cần thay âm thanh và đổi tên súng.
- Các con số cân bằng dựa trên giả định chưa đo: người chơi dành khoảng 35% thời gian để bắn, và khoảng 6 phút Director hoạt động mỗi chương.
- Checkpoint cũ lưu số đạn tuyệt đối. Save trước bản này sẽ giữ số đạn cũ cho tới lần nhặt hòm kế tiếp.

## 5. Thay đổi khác trong working tree (không do phiên này)
Working tree có 180 mục thay đổi, gồm việc của các phiên khác: helicopter insertion/rappel, animation flinch của Tank/Infector/Zombie, HUD, font, prefab UI, GameScene, LobbyScene, MainMenu, tài liệu `GameThesisDoc/`. Các phiên đó tự chịu trách nhiệm kiểm chứng phần của mình. Edit Mode test ở mục 3 chạy trên toàn bộ working tree này.

## 6. Checklist playtest bản demo
Chạy mỗi tier ít nhất một chương solo, và một chương co-op host + client. Ghi lại:
- thời gian Director hoạt động mỗi chương;
- lượng đạn còn lại khi tới mỗi trạm và lúc hạ Tank;
- số lần bị gục, và ai bị Infector hoặc Tank nhắm;
- zombie có dồn tới cap alive không;
- cảm giác về số viên mỗi kill ở Easy (rủi ro "zombie trâu");
- log `[DDA #n]` và `Relax capped`.

Nếu Easy hoặc Medium thấy quá khó, dùng các toggle A/B/E (Infector/Tank săn mồi yếu, special bỏ chạy, ngưỡng Protection) đã đề xuất trong phiên này. Hiện chưa triển khai các toggle đó.

## Quy tắc đã áp dụng
- AGENTS.md:
  - Dùng Editor qua API, không chiếm foreground.
  - Kiểm tra scene trước và sau khi test: chỉ có scene Untitled lúc đầu và GameScene sạch lúc cuối.
  - Báo cáo tiếng Việt, đặt trong `Reports/`.
- Không vào Play Mode vì cần bạn cho phép. Chưa test host/client.
- Universal Dev Kit. Không commit.

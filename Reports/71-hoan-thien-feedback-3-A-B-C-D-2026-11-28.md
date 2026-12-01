# Hoàn thiện feedback 3, A, B, C, D — 28/11/2026

Trạng thái: đang kiểm chứng runtime. Đánh giá theo code hiện tại trên máy, HEAD `cdf24b81`, không lấy commit tham chiếu của feedback làm baseline triển khai. Giữ nguyên các thay đổi UI/scene/asset khác của người dùng. Không commit hoặc push trong lượt này.

## Phạm vi và quyết định

Đã đọc toàn bộ `Documents/Feedback/57-feedback-playtest-2026-11-22.md`: 10 mục, A–D và optional hồi HP. Lượt triển khai này chỉ hoàn thiện **3, A, B, C, D** theo flow đã chốt. Mục 1/6 do người dùng đang sửa; loading 2, combat 4, AI 5/10, damage feedback 7, radar/spawn 8 và loot icon 9 không nằm trong lượt này.

| Mục | Người chơi phản ánh/đề xuất | Người dùng chốt | Kết quả mã hiện tại |
|---|---|---|---|
| 3 | Di chuyển cứng; muốn camera/tay súng nhún nhẹ khi đi/chạy | Nên có | Giữ head bob đã pull: đi/chạy, nghiêng ngang, tiếp đất; giảm ADS và triệt scope. Kiểm tra tích hợp tiếp với gục/hồi sinh. |
| A | Cùng ngôn ngữ và danh xưng xuyên Menu/Loading/Tracker/prompt/puzzle/Journal/Radio | Dùng tiếng Anh | Dùng catalog campaign EN; prompt lấy title từ catalog, waypoint có targetLabel riêng cho cùng objective. Loading thuộc mục 2 chưa được thêm. |
| B | Why → What → Where; Factory có hai nhánh; đích phải có tên thật và số mét | Nghiên cứu hiện tại và sửa | Tracker giữ mục tiêu chương, tiến độ và bước hiện tại. P046 chỉ lộ sau AsylumPatient; E-02 sau LabArchive. Waypoint có targetLabel, khoảng cách đường chim bay, Higher/Lower và mũi tên ngoài màn hình/sau lưng. |
| C | Tách Journal/Missions khỏi túi đồ; tra cứu dễ; đọc an toàn; tóm tắt manh mối khi chơi | I Inventory; J Journal; mở đúng giấy một lần; ghim thủ công một KEY DATA; solo pause, co-op tiếp tục; giữ theme hiện tại | Inventory chỉ Key items. Journal có Missions/Evidence và Radio log. Một file đã khám phá được ghim/thay/bỏ ghim; không tự ghim hay lộ file chưa khám phá. Chuyển màn qua UiStateStack. |
| D | Hint 25/45/75, màu dễ nhận diện, V gọi lại marker đồ/mục tiêu | V chỉ waypoint nhiệm vụ trong 8 giây; loot để sau | Hint giữ 25/45/75, dùng Theme.Accent và tô từ khóa; không tích lũy khi đọc. V hiện marker nhiệm vụ 8 giây, bấm lại refresh; solo pause giữ thời hạn. Không có loot scan từ xa. |

## Chi tiết thực thi

- Journal dùng lại renderer giấy, font, sprites và hình học màn hiện tại. Là màn logic riêng với Inventory; không xây thêm hệ túi đồ mới.
- J trên giấy chờ authoritative discovery nếu snapshot chưa tới. Đóng giấy hủy yêu cầu đang chờ, tránh Journal tự bật muộn.
- Nút Pin dùng KEY DATA/summary của file đã khám phá. Pin thuộc từng người chơi, không đồng bộ lựa chọn pin cho cả đội và không sửa save schema.
- I/J/V có default riêng trong input asset và fallback; Settings có rebind, cuộn và kéo mục đang chọn vào viewport. Giữ override người dùng đã lưu.
- Pause dùng timeline gameplay có offset do server quyết định. Transport, timeout, rewind/rate-limit vẫn dùng network clock thô; combat, chapter, infection, projectile và cooldown dùng gameplay clock. UI hold giải mã và expiry thông báo dùng thời gian thực để vẫn hoàn tất khi solo pause.
- Code hiện không có lựa chọn mode Singleplayer riêng: định nghĩa solo vận hành là host một người, roster insertion đúng một slot. Run bắt đầu từ hai người tiếp tục là co-op khi peer rời mạng. Peer vào host đang pause sẽ làm host resume; Journal giữ mở và cập nhật nhãn trạng thái.

## Skills và quy tắc đã áp dụng

- `unity-skills`: schema/dry-run khi cần, thao tác qua REST; Save Gate trước/sau; không đọc YAML scene/prefab để suy đoán trạng thái.
- `unity-mcp-ui-layout`: repair mode, UGUI theo chủ sở hữu hiện tại, tái sử dụng assets, layout trước chi tiết; mockup `70-journal-manh-moi-waypoint.html` và layout YAML đã qua reviewer độc lập trước khi viết UI.
- `game-ui-ux`: state stack và cập nhật HUD theo event; phím riêng, focus và scroll owner rõ ràng.
- `level-design`: giữ quan hệ Why/What/Where và prerequisite; không đổi objective/narrative ngoài flow duyệt.
- `game-feel`: giữ bob theo vận tốc, damp ADS/scope và kiểm tra presentation khi thay trạng thái sống.
- `api-and-interface-design`, `save-systems`, `audio-design`: bảo toàn time contract, checkpoint cũ và vòng đời voice khi pause; UI audio tiếp tục hoạt động.
- `ponytail`: tái sử dụng shell/theme/helper; không thêm package hay hệ thống inventory/save mới.
- `debugging-and-error-recovery`, `code-review-and-quality`: truy nguyên clock khác nhau, review độc lập state/input/layout và chạy regression.
- `unity-build-pipeline`: build Development client trong Editor đang mở; kiểm tra BuildReport và chạy output thực để kiểm chứng host/client.

## Bằng chứng kiểm chứng

- [CODE] Các điểm mã chính và line sẽ được cập nhật sau khi hoàn tất sửa lỗi runtime.
- [SCENE] Trước triển khai tiếp: MainMenu loaded, `isDirty=false`; console không có compile error. Save Gate qua `Tools/FPS/UI/Save Authored Scenes` lưu authored scenes và AssetDatabase.SaveAssets.
- Editor: `995c1484` Journal **9/9**; `e1b537a4` và lần chạy cuối `76bc151e` toàn bộ `FPS.Tests` EditMode **102/102**, không fail/skip. Log thật tại `Reports/Verification-71/`.
- PlayMode solo đã vào Factory Exploring thật và vượt qua kiểm tra đọc Journal 15 giây: `GameplayClock` đứng yên, chapter `Remaining` đứng yên, `NetworkManager.ServerTime` vẫn chạy; resume tiếp tục bình thường. Job `d0a0f562`/`c1696ddf`/`9ebdaa80` cho thấy các lần capture không lấy được pixel trong backend `PlayUnfocused` (native RT range `0..0`, fallback ScreenCapture bị treo ở `WaitForEndOfFrame`); lần `83645392` bị dừng sau khi vượt quá timeout kiểm soát. Vì vậy ảnh runtime mới chưa được coi là pass. Native PNG/metadata được giữ tại `Reports/JournalGuidance-2026-11-28/`; đây là giới hạn môi trường Editor, không phải bằng chứng giao diện đúng. Co-op PlayMode chưa được đánh dấu pass vì cùng phụ thuộc harness capture và cần chạy lại trong phiên Game view có render backend hoạt động.
- Baseline UI có sẵn ở `Reports/UIUX/HudReview-2026-11-26/` gồm 1080p/4K/1024×768; đây là baseline giao diện từ trước lượt này, không phải ảnh chụp lại source cũ sau triển khai.

## Review độc lập

Đã sửa các lỗi reviewer xác nhận: pin bị giấy che; pin không có raycast; pending Journal bật muộn sau đóng giấy; focus tới binding nằm ngoài viewport; nhãn pause không cập nhật khi peer join; expiry thông báo bị đóng băng. Còn cần ảnh runtime khi pin + subtitle + prompt cùng hiện ở 4:3 trong một Game view render được.

## Giới hạn và việc để sau

Chưa làm loading (2), loot scan/icon (9) hoặc đổi các mục ngoài scope. Không coi test thuật toán headbob là bằng chứng thay cho đánh giá độ dễ chịu khi chơi. Báo cáo sẽ cập nhật kết quả và giới hạn thực tế sau lượt runtime.

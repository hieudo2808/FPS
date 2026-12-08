# Kiểm kê chỉ dẫn agent của FPS và trạng thái ablation

Đã xác nhận Codex CLI đưa cả chỉ dẫn cá nhân lẫn `AGENTS.md` của FPS vào đầu phiên. Cùng một danh sách khám phá có hai mục `level-design`, một bản FPS và một bản tổng quát. Chưa có kết quả về bản agent chọn mở hoặc giá trị của từng bản đối với công việc.

## Phạm vi và cách tái kiểm tra

Chạy `python Tools/agent_context_audit.py inventory` để lấy đường dẫn, số byte, SHA-256, tình trạng Git hoặc cục bộ và cách nạp dự kiến. Lần chạy này ghi 52 mục dự án (một tệp chỉ còn trong Git) và 238 mục người dùng. Các bản qua junction được ghi bằng alias. Thông số global chỉ gồm đường dẫn và dấu vân tay, không xuất nội dung cấu hình. `Documents/`, đặc tả hiện hành và tài liệu tham chiếu của skill có trong danh mục. `Reports/`, `openspec/changes/` và các thư viện trong `Packages/` là khu vực bằng chứng, công việc đang mở hoặc tài liệu nhà cung cấp. Tài liệu vắng mặt khỏi worktree được đánh dấu riêng nếu bản trong Git thuộc phạm vi.

| Nguồn | Bằng chứng kiểm kê |
| --- | --- |
| `AGENTS.md` / `CLAUDE.md` của FPS | 2.825 byte và 12 byte. Claude dùng tệp trỏ tới chỉ dẫn dự án. |
| `.agents/skills` và `.claude/skills` của FPS | Mỗi đường dẫn có 8 thân skill, 2 tệp tham chiếu Markdown và 8 tệp giấy phép. Hai cây 18 tệp khớp SHA-256 trước thay đổi. |
| Global Codex / Claude / `.agents` | Ba tệp hướng dẫn chính là ba bản riêng cùng nội dung, mỗi tệp 8.818 byte. `.claude/skills` trỏ vào kho dùng chung `.agents/skills`, nơi có 120 `SKILL.md`. |
| Skill riêng của Codex / Antigravity | 12 tệp Codex gồm 6 tệp hệ thống. 82 tệp Antigravity trong bộ Unity Skills trùng SHA-256 theo đường dẫn tương đối với kho chung. |
| Memory riêng của Claude cho FPS | 15 tệp, 32.826 byte. Ghi chú Director chưa được khôi phục đã lỗi thời ít nhất đối với `DirectorPressureTests.cs`, được khôi phục ở `ee36b16e`. Ngoại lệ bỏ ảnh trước chỉ áp dụng theo các lô QA UI đã ghi. |

`codex debug prompt-input FPS_AUDIT_PREFLIGHT` xuất **62.147 byte JSON UTF-8** trong lần đo. JSON chứa chỉ dẫn global, chỉ dẫn FPS và các mục metadata skill. Đây là kích thước bản tuần tự hóa khi debug. Token đầu vào thực tế, số lần mở skill và mức độ cải thiện kết quả vẫn chưa đo.

## Phân loại các quy tắc đã đối chiếu

| Nguồn và quy tắc | Phân loại | Quyết định |
| --- | --- | --- |
| `AGENTS.md:5–7` — tuân thủ phạm vi đã duyệt, flow gameplay và mockup UI | UDK kiểm được trạng thái duyệt. Người dùng quyết định thiết kế và phạm vi. | Giữ yêu cầu về flow, mockup và sự đồng ý. Hạn chế lặp cách vận hành UDK trong skill. |
| `AGENTS.md:11` — dùng Unity-Skills, Codebase Memory, đối chiếu mã và Editor | Chỉ dẫn tìm bằng chứng, có lựa chọn theo tình huống. | Giữ làm hướng dẫn định tuyến ngắn. |
| `AGENTS.md:12–13` — chạy nền, xin phép khi có thể giành focus, dừng khi scene đang bẩn | Kiểm được trạng thái dirty. Sự đồng ý của người dùng và tác động foreground đòi hỏi ngữ cảnh. | Giữ tại nơi điều khiển Editor. Dùng check fail-closed cho runner hiện có. |
| `AGENTS.md:14` — Save Gate và cách lưu scene | Các bước nội bộ đã hiện thực trong `TacticalUiWorkshop.SaveAuthoredScenes`. Việc gọi từ những đường chạy khác vẫn cần quy tắc. | Root chỉ còn lệnh menu và yêu cầu kiểm tra sạch. Runner campaign xác nhận đường dẫn Editor trước mỗi Save Gate. Test Python chứng minh sai project bị từ chối trước khi đọc hoặc lưu scene. |
| `AGENTS.md:18–20` — chọn asset, màu theo vai trò, UI và ngữ cảnh HUD | Màu có thể dùng chung qua `TacticalUiTheme`. Quyết định asset, tính phù hợp và duyệt hình cần phán đoán. | Giữ vai trò, quyết định thiết kế và ngoại lệ. Đối chiếu authoring với theme trước khi bỏ các giá trị lặp. |
| `AGENTS.md:24` — quyền thay đổi trạng thái mission/Tank thuộc server | Kiểm được bằng host/client và probe âm. `IsServer`/kiểu trạng thái là nguồn hiện thực. | Giữ yêu cầu có bằng chứng host/client. Chỉ rút khi có suite bao phủ từng trạng thái và đường request. |
| `AGENTS.md:25–26` — bằng chứng ảnh, playtest và báo cáo | Kiểm được kích thước ảnh và vị trí tệp. Chất lượng hình, playtest, ngôn ngữ và mức bằng chứng cần duyệt. | Giữ quy tắc và trỏ ngoại lệ về phạm vi cụ thể. |
| Các skill Unity project — số phiên bản Unity, NGO, Input System, UGUI, Navigation, Test Framework | Diễn giải cấu hình đã có trong `ProjectVersion.txt`, manifest và lockfile. | Ứng viên bỏ số chép tay. Giữ ghi chú về khác biệt API và cách xác minh phiên bản. |
| `CAMPAIGN_STORY_GAMEPLAY_PUZZLES.md`, Master Canon, OpenSpec gameplay/HUD | Có yêu cầu kiểm được và có thiết kế được duyệt làm nguồn của test. | Giữ nguồn yêu cầu. Chuyển điều kiện hình học HUD và trạng thái recovery thành probe độc lập để xác minh. |
| Tài liệu kiến trúc AI | Trộn mô tả hiện thực, đánh đổi kiến trúc và ý tưởng. | Đối chiếu các mô tả hiện thực với mã trước khi loại bản chép lại. Giữ lý do quyết định và đề xuất có chủ đích. |
| Ghi chú port REST trong memory | Có lỗi có thể tái hiện và bắt bằng kiểm tra nhận dạng project. | Giữ cơ chế chọn cổng hiện có. Kiểm tra nhận dạng tại điểm Save Gate, kể cả sau refresh. Các script khác đang có phê duyệt riêng. |
| Hướng dẫn global về pnpm, subagent, chạy nền và `grilling` | Quy tắc pnpm kiểm được ở nơi có package manager. Khi nào hỏi, chia việc hoặc chấp nhận tương tác Editor là quyết định tùy nhiệm vụ. | Đề xuất giảm câu lặp ở tầng global trong một thay đổi riêng. UDK có bản `grilling` theo ID đầy đủ dù kho skill thông thường không có tên đó. |

Bảng trên là phân loại theo các mệnh đề đã đối chiếu. Kiểm kê theo từng mệnh đề của toàn bộ thân skill, tài liệu kiến trúc và đặc tả vẫn còn thiếu.

## Trạng thái pilot

Hai revision lịch sử dự kiến dùng để hiệu chuẩn là bản sửa campaign `bdc3cfb7` và bản sửa HUD `5f2780f0`, mỗi bản đối chiếu với parent của chính nó. Codex CLI đã đăng nhập bằng ChatGPT. Kiểm tra `codex sandbox windows` bằng lệnh in một chuỗi ngắn kết thúc với mã thoát 1 và `CreateProcessW` mã 2, cả cấu hình hiện tại và khi chọn sandbox `unelevated` cho riêng lệnh. `wsl.exe --list --quiet` trả lỗi chương trình Win32, máy không có executable Windows Sandbox tại đường dẫn hệ thống đã kiểm tra. Chưa xác lập một môi trường thay thế có thể chặn agent đọc repo gốc, history hoặc các probe giữ kín.

| Điều kiện | Lượt chấm | Trung vị | Token đầu vào | Tệp chưa mở |
| --- | ---: | --- | --- | --- |
| A — đầy đủ | 0 | Chưa có | Chưa có | Chưa có transcript |
| B — theo miền | 0 | Chưa có | Chưa có | Chưa có transcript |
| C — tối thiểu | 0 | Chưa có | Chưa có | Chưa có transcript |

`python -m unittest Tools.test_agent_context_audit` kiểm tra logic so sánh, điều kiện bắt buộc, bằng chứng hash và Save Gate từ chối sai project. `python Tools/agent_context_audit.py verify-evidence` trả thất bại khi thiếu dữ liệu chấm. Các fixture kiểm thử logic không phải dữ liệu ablation. Chưa thể áp dụng luật cắt gọn theo hiệu quả.

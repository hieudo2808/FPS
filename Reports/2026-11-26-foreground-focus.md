# Ngăn Unity và Agent giành foreground focus

Ngày: 26/11/2026. Phạm vi: tư vấn và kiểm tra cách chạy shell; không thao tác Unity Editor, không thay đổi cấu hình hệ thống hoặc AGENTS.md.

Cập nhật theo yêu cầu “Đưa vào đi”: đã bổ sung mục 4 “Chạy nền, không giành foreground focus” vào C:/Users/hieud/.codex/AGENTS.md. Giữ nguyên các mục có sẵn và AGENTS.md của project. Chỉ sửa hướng dẫn Markdown; không thay đổi registry, PowerShell profile hoặc thiết lập Unity. Đã đọc lại file để kiểm tra nội dung sau khi ghi.

## Kết luận

Muốn giảm gián đoạn trên cùng Windows desktop, phải loại bỏ yêu cầu kích hoạt cửa sổ ngay tại Agent, launcher và plugin Unity. Muốn bảo đảm môi trường tự động hóa không giành focus khỏi game đang chơi, hãy chạy nó trên máy khác hoặc VM không chia sẻ desktop/input với phiên chơi game. Windows virtual desktop và màn hình thứ hai không tạo ranh giới cách ly foreground tương đương.

Chưa thu thập chuỗi sự kiện foreground, PID và lệnh tương ứng, nên chưa xác định được thủ phạm của các lần mất focus trước đây. Không kết luận Unity-Skills hoặc PowerShell là nguyên nhân chỉ từ việc chúng đang được sử dụng.

## Bằng chứng đã có

- [CODE C:/Users/hieud/Documents/PowerShell/Microsoft.PowerShell_profile.ps1:5] Profile gọi Clear-Host vô điều kiện, sau đó ghi banner. Lệnh shell đầu tiên với profile bật báo lỗi RawUI.CursorPosition: The handle is invalid. Các lệnh tiếp theo dùng login=false không có lỗi này. Đây là vấn đề tương thích shell không tương tác; không phải bằng chứng giành foreground.
- [DOC] Unity 6 có Play Unfocused: không chuyển focus sang Game view được chọn khi vào Play Mode. Tài liệu mô tả focus của Game view; không cam kết ngăn mọi cửa sổ Unity hoặc plugin kích hoạt foreground Windows.
- [DOC] Unity -batchmode hỗ trợ tự động hóa không cần tương tác và chặn các hộp thoại yêu cầu tương tác theo tài liệu. Không mở batch instance trên cùng thư mục project đang được Editor sử dụng. -nographics bỏ khởi tạo thiết bị đồ họa; không phù hợp cho mọi kiểm thử render hoặc chụp Game view.
- [DOC] Windows áp dụng điều kiện cho SetForegroundWindow. Không nên coi một giá trị ForegroundLockTimeout là công tắc chặn mọi đường giành focus.

## Biện pháp áp dụng

1. Đặt quy tắc background-first trong AGENTS.md toàn cục nếu muốn áp dụng cho mọi project, và bổ sung tại project khi cần. Ưu tiên REST/MCP, đọc file và log; không mở UI chỉ để chứng minh công việc hoàn thành.
2. Với shell, dùng login=false hoặc PowerShell -NoProfile -NonInteractive cho công việc không phụ thuộc các hàm trong profile. Chạy CLI trực tiếp qua bộ thực thi có sẵn; tránh tạo terminal/window mới. Khi cần Start-Process cho helper nền, dùng -WindowStyle Hidden và ghi log ra file. Hidden/NoNewWindow không phải bảo đảm chống ứng dụng tự gọi API kích hoạt cửa sổ.
3. Trong Unity, chọn Play Unfocused khi phiên bản đang dùng hỗ trợ. Với tác vụ Editor có sẵn, dùng API thay cho click. Rà soát các đường tự gọi EditorWindow.Focus, FocusWindowIfItsOpen, Show/ShowUtility, DisplayDialog và API Win32 kích hoạt cửa sổ; quyết định sửa sau khi đối chiếu callsite. Những API này là ứng viên điều tra, không phải tất cả đều tự động giành foreground Windows trong mọi trường hợp.
4. Compile/build/test dùng batch mode khi phù hợp. Nếu Editor đang mở project, dùng cơ chế trong Editor hoặc một checkout riêng. Việc cần ảnh Game view, GPU, chuột/bàn phím hoặc kiểm thử UI có thể cần một phiên tương tác; lên lịch riêng hoặc chạy trên môi trường cách ly.
5. Nếu còn tái diễn, ghi lại thời điểm, foreground HWND/PID/process và lệnh Agent đang chạy; tương quan với Unity log và process cha/con. Dữ liệu này phân biệt Unity.exe, terminal, IDE, Unity Hub hoặc chương trình thông báo. Không triển khai vòng lặp liên tục kéo focus về game: nó phản ứng sau sự cố và có thể tạo giằng co focus.

## Quy tắc có thể đưa vào AGENTS.md

```text
Background-first / không giành focus:
- Không kích hoạt, restore, maximize hoặc đưa cửa sổ lên foreground trừ khi người dùng yêu cầu tương tác trực tiếp với cửa sổ đó.
- Ưu tiên API/REST/MCP/CLI và file log. Không dùng click, phím giả lập, AppActivate, SetForegroundWindow hoặc mở terminal/IDE/browser/Unity UI để kiểm tra khi có cách nền đáp ứng được.
- Lệnh shell không cần profile phải dùng login=false hoặc -NoProfile -NonInteractive. Helper nền phải chạy ẩn, không mở console mới và phải có log để kiểm tra.
- Không tự vào Play Mode, mở Game view hay chạy kiểm thử cần focus trong lúc người dùng yêu cầu giữ desktop không bị gián đoạn. Tiếp tục phần việc chạy nền được; báo rõ phần kiểm chứng cần phiên tương tác.
- Không tự đổi registry, cài hook toàn hệ thống hoặc chạy vòng lặp giành lại focus.
- Quy tắc này không được dùng để bỏ qua Save Gate hoặc tuyên bố kiểm thử chưa chạy là đã đạt.
```

Quy tắc AGENTS.md hướng dẫn hành vi Agent, không chặn ở cấp hệ điều hành. Không tự xóa yêu cầu ảnh 1080p/4K và playtest hiện có: phần đó vẫn cần thực hiện ở phiên phù hợp trước khi tuyên bố UI hoàn thành.

## Kỹ năng đã đọc và quy tắc đã áp dụng

- openai-docs: kiểm tra tài liệu Codex hiện hành trước khi nêu cấu hình; không suy diễn tùy chọn dành cho TUI thành công tắc chung cho desktop app.
- unity-skills: phân biệt yêu cầu hướng dẫn với yêu cầu thực sự thao tác Editor; không gọi Editor chỉ để trả lời câu hỏi này.
- unity-editor: phân biệt API quan sát trạng thái với thao tác Play/menu/select; không thực thi các thao tác đó trong đợt tư vấn.

Không chạy kiểm thử, không chụp screenshot, không đọc scene/prefab và không xác nhận trạng thái isDirty vì không truy cập Editor trong đợt này. Chỉ tạo báo cáo Markdown ngoài Assets.

## Nguồn

- https://developers.openai.com/codex/config-reference/
- https://docs.unity3d.com/6000.0/Documentation/Manual/GameView.html
- https://docs.unity3d.com/6000.0/Documentation/Manual/EditorCommandLineArguments.html
- https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setforegroundwindow

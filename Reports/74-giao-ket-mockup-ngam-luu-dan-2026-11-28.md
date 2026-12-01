# Giao kết mockup HUD ngắm lựu đạn

Mục 4, Outbreak Protocol. Mockup [HTML](74-mockup-ngam-luu-dan-2026-11-28.html) minh họa bố cục khi cầm súng, lúc ngắm Frag, lúc ngắm Fire và so sánh HUD trước. Nút khung 4:3 dùng để kiểm khoảng trống. Đây là bản dựng bố cục từ ảnh Factory và asset đang có. Cung, điểm chạm và khung cảnh minh họa không phải kết quả mô phỏng Unity.

## Cấu trúc UGUI và hành vi

| Thành phần | Owner và tham chiếu 1920×1080 | Hành vi |
|---|---|---|
| HUD lái súng hiện có | Giữ Canvas và bố cục từ `HudLayout`. Combat root neo góc phải dưới với chiều rộng 750 và lề 40 theo đơn vị tham chiếu. | Các ô trang bị, máu, nhiệm vụ và đạn tiếp tục thuộc owner hiện tại. |
| Dòng thao tác lựu đạn | Dòng cao 40 trong vùng xấp xỉ 370–400 trên hai ô Frag/Fire. So với mốc toàn ảnh, bắt đầu quanh x=1130, y=692. Dùng lại keycap, font và phần tô đã chọn trong `SurvivalHotbar`. | Khi cầm súng hiện `G Equip grenade`. Khi ngắm hiện `M0 Throw` và `M1 Cancel` trong cùng dòng. Lấy đúng tên binding, co keycap như các hint hiện tại. Hàng `3 Switch type` nằm dưới hai ô như trước. Bấm G lần nữa cũng cất, giao diện ưu tiên chỉ dẫn M1. |
| Cung ngắm | Phần trình diễn owner-local, lấy vị trí động từ dữ liệu dự đoán. Nét lõi cam Theme Accent khoảng 2,6 px ở 1080p với tương phản tối, tham chiếu ảnh động. | Cung dừng tại va chạm đầu dự kiến, kể cả tường. Tắt khi xác nhận ném, hủy, mất điều khiển hoặc đổi màn. Không chặn input và không hiển thị cho đồng đội. |
| Dấu va đầu | Hạt tròn khoảng 14 px ở 1080p, thêm viền tương phản nhỏ. Dùng sprite `FPSSample/GoalProgress` đã có, màu Accent. Vị trí do camera chiếu điểm dự đoán. | Dấu cùng màu trên Frag/Fire vì cùng chỉ điểm va. Ẩn dấu khi không có điểm hợp lệ hoặc điểm ngoài hình. Dấu không mô tả vùng cháy trên sàn. |

Ảnh nền từ lần khảo sát Factory ngày 23/11. Ảnh hiện trạng từ HudReview ngày 26/11. Dùng icon Selected/Frag, Fire, Medkit, Antidote, Warden, Classic, CombatRail và Keycap của project. Phần 3D trên tay do mẫu và animation của nhân vật quyết định, thể hiện trong playtest. Trong Unity dùng `SelectedUiTheme` và sprite tại `HudSkin`. Phần bố cục còn lại trong HTML chỉ dựng ngữ cảnh để nhìn khoảng trống, không là yêu cầu thay HUD hiện tại.

## Nghiệm thu

- Chụp Game view trước/sau 1920×1080 và 3840×2160. Kiểm bố cục ở 1024×768 có tracker, objective waypoint, phụ đề hoặc prompt đang hiện.
- Kiểm binding mặc định và rebind có chữ dài, dấu chạm trên nền tối/sáng, va tường sát mặt, rút/cất/đổi loại và giữ chuột khi ném xong.
- Client thấy đúng tay nhân vật của host và ngược lại. Mỗi máy chỉ có cung và điểm va của chính mình.
- `unity-mcp-ui-layout` được áp dụng để giữ owner bố cục, dùng theme có sẵn và so thêm tỷ lệ 4:3. `game-ui-ux` được áp dụng để chỉ hiện thao tác đúng trạng thái và dùng binding thực tế làm nhãn.
- Chờ người duyệt độc lập ghi kết luận trước khi sửa UI trong Unity.

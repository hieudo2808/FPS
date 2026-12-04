# Dọn dẹp dự án FPS ngày 04/12/2026

Đã gỡ 1.585 file đầu ra hoặc bản trùng, khoảng 8,21 GiB tính theo kích thước file. Dung lượng chủ yếu đến từ các build benchmark cũ. Phần mã Editor giảm ròng 372 dòng.

| Nhóm | File | Dung lượng |
| --- | ---: | ---: |
| Ba bản build Director Benchmark | 1.480 | 7,84 GiB |
| File trung gian và log LaTeX | 25 | 0,57 MiB |
| Ảnh Journal Guidance trùng byte | 10 | 55,30 MiB |
| Log player Journal Guidance lặp stack TeamAnalyzer | 2 | 253,43 MiB |
| Khung hình rời đã dùng trong GIF kiểm thử lựu đạn | 41 | 31,15 MiB |
| Ảnh lượt thử chiếu sáng và báo cáo phản hồi trùng | 13 | 35,55 MiB |
| Metadata Windows Explorer và file Unity đi kèm | 14 | 2,74 KiB |

## Quy tắc và mã Editor

- AGENTS.md dùng quy trình duyệt của Universal Dev Kit. Duyệt flow áp dụng khi đổi gameplay, duyệt mockup áp dụng khi đổi giao diện nhìn thấy. Kiểm tra chỉ đọc trạng thái scene trước Save Gate. CLAUDE.md nhập cùng bộ quy tắc. [Quy tắc dự án](../AGENTS.md)
- .gitignore bổ sung quy tắc theo tên cho file trung gian của đồ án và metadata Windows Explorer dưới Assets. File nguồn TeX, hình, thư mục chương, tài liệu tham khảo và PDF vẫn có thể đưa vào Git. [Quy tắc ignore](../.gitignore)
- [CODE TacticalUiWorkshop.cs] Gỡ Apply Gameplay HUD Only và Apply Survival Horror Design cùng phần dựng lại HUD theo tên object. Giữ Save Authored Scenes, Apply Menu Design, Configure HUD Fonts và Configure ADS Artwork. [TacticalUiWorkshop.cs](../Assets/FPS/Features/UI/Editor/TacticalUiWorkshop.cs)
- [CODE SurvivalUiArt.cs] Gỡ hai hàm đổi thiết lập import từng được gọi riêng từ các lệnh cũ. Các thiết lập import hiện tại nằm trong metadata của asset. [SurvivalUiArt.cs](../Assets/FPS/Features/UI/Editor/SurvivalUiArt.cs)

## Tài liệu và bằng chứng giữ lại

- Giữ bản phản hồi playtest trong Documents và đổi hai liên kết cũ sang bản này. Giữ dữ liệu đo lần thử chiếu sáng, ảnh trước và ảnh của lần kiểm chứng cuối. [Phản hồi playtest](../Documents/Feedback/57-feedback-playtest-2026-11-22.md) · [Báo cáo chiếu sáng](FactoryLighting-Tang-Sang-01-05-2026-11-13.md)
- Giữ ảnh Journal Guidance chính và ảnh native, log chạy test, trạng thái và probe trace của các peer. Giữ một log peer có cảnh báo Netcode riêng. Giữ các GIF và log điểm chạm làm bằng chứng kiểm thử lựu đạn. [Báo cáo loading và lựu đạn](75-trien-khai-loading-va-luu-dan-2026-11-28.md)
- Giữ dữ liệu benchmark mà báo cáo hoặc công cụ phân tích còn tham chiếu, gói FINAL, ảnh nhóm UIUX được dẫn chiếu, bằng chứng đang nghiệm thu, thư mục Library, bản build CampaignPeer và tài liệu đồ án.

## Kiểm chứng

- [SCENE] Editor xác nhận bảy asset desktop.ini là DefaultAsset. Tìm theo GUID không thấy tham chiếu trong asset, package hoặc cấu hình Git đang theo dõi. Unity-Skills xóa thành công 7/7 asset cùng các file .meta tương ứng.
- [SCENE] Save Gate trước và sau thao tác Editor báo GameScene sạch. Unity biên dịch lại FPS.UI.Editor.dll sau khi gỡ hai lệnh. Kiểm tra lệnh lưu scene và bố cục menu trong mã nguồn đã qua. Save Gate vẫn gọi được qua Editor.
- Kiểm tra giữ file và git check-ignore đã qua. Kiểm tra diff chấp nhận CRLF của các file hiện có. Phạm vi commit gồm tài liệu, mã Editor và metadata Windows đã xác nhận. Lượt này không chạy Play Mode vì thay đổi chỉ thuộc công cụ Editor.
- Các skill đã áp dụng gồm Universal Dev Kit cho duyệt Full và kiểm chứng, grilling để chốt phạm vi giữ/xóa, unity-engine-specialist để kiểm tra phụ thuộc và giữ lệnh Editor đang dùng, unity-skills cùng module asset/editor để xóa qua AssetDatabase và chạy Save Gate.

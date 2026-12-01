# Kiểm tra conflict trước khi merge nhánh headbob và campaign EN

Ngày 27/11/2026. Nguồn là nhánh feat/headbob-and-en-mission-standardization tại cdf24b81a102f6b8b55592f54d1a3ab517bad2e4. Đích main trên GitHub và HEAD trên máy cùng là 37f54d2045dce70f1ae5f519542f94de2f8514e3. Đã xác nhận lại cả hai đầu nhánh bằng git ls-remote.

## Kết quả

- Với main đã commit, nhánh có thể fast-forward. Git merge-tree trả exit code 0.
- Với nội dung file hiện tại trên máy, có **7 file conflict, tổng 14 vùng cần ghép thủ công**. Git merge-tree trả exit code 1.
- Có 8 file được cả local và nhánh sửa. File test CampaignRadioTests.cs tự ghép được, 7 file còn lại conflict.
- Các file head bob, MouseMovement, PlayerMovement, PlayerLifePresenter và Weapon ghép được ở mức văn bản. Khả năng chạy cần được xác minh sau khi giải quyết các conflict.

## Từng file và cách ghép đề xuất

Các đường dẫn dưới đây tính từ Assets/FPS/Features.

| File | Số vùng | Nội dung xung đột và cách xử lý |
|---|---:|---|
| Missions/Runtime/CampaignHUD.FactoryDestinations.cs | 1 | Máy có PlaceTrackerRow, trạng thái Done và dấu tick, bố cục hiện hành rộng hơn. Nhánh gắn formatter vào cách dựng hàng cũ. Giữ cách dựng hàng trên máy, đưa highlight vào chỗ đặt chữ hiện hành. Cần đo lại chiều cao và vị trí tick sau định dạng. |
| Missions/Runtime/CampaignHUD.Navigation.cs | 1 | Máy gọi UpdateTrackerPanel cho các pha. Nhánh còn dựng tracker theo các field và kích thước cũ. Giữ đường UpdateTrackerPanel và đưa nội dung/định dạng mới vào các hàm thực sự được gọi trên máy. |
| Missions/Runtime/CampaignHUD.cs | 2 | Máy dùng RenderReader và InteractionPromptView. Nhánh thêm highlight vào panel thiết bị cũ và ghép prompt cùng hint trong một dải. Giữ reader cùng vị trí prompt hiện hành, nối formatter vào Reader, hint và radio tương ứng. |
| Missions/Runtime/CampaignInteractable.cs | 2 | Máy đã phân hành động giữ ngoài thế giới, đọc giấy và bảng ActionPrompt. Nhánh sửa prompt theo Title/PromptTitle của luồng cũ. Giữ cách phân thao tác trên máy, cập nhật tên EN vào đúng đường prompt. |
| Missions/Runtime/CampaignTypes.cs | 1 | Xung đột tên chapter dạng Factory/Northbridge/B2 laboratory với FACTORY/NORTHBRIDGE/LABORATORY B2. Chọn cách viết theo UI hiện tại và cập nhật test nhãn chương cho khớp. Mốc hint và ChapterGoal mới tự ghép được trong cây mô phỏng. |
| UI/Runtime/TeamInventoryUI.cs | 3 | Máy dùng ShowSheet để trình bày Files và Radio log trên giấy. Nhánh đưa chúng qua ShowDetail cũ cùng FormatFileRecord. Giữ ShowSheet, thêm KEY DATA/FULL RECORD và highlight vào sheet mới. Hàng Missions cần áp dụng format lên body hiện tại. |
| World/Content/Campaign/Data/CampaignContentCatalog.asset | 4 | Bốn key item đổi cả title, description và icon GUID ở hai phía. Lấy nội dung EN có chủ đích, bảo toàn icon hiện hành và các ID/rule nhận-dùng. Các icon mission cũ có file đang bị xóa trong working tree, nên cần kiểm reference sau ghép. |

## Điểm Git có thể tự ghép nhưng vẫn cần tích hợp

**Reader mới chưa nhận formatter của nhánh.** Catalog mới chứa các cụm như **PRODUCTION** và **T9-17** trong chuỗi văn bản. CampaignHUD.Reader.cs hiện lấy thẳng file.body, còn richText bị tắt. Nếu giữ nguyên reader này sau khi lấy catalog, người chơi sẽ đọc cả dấu đánh dấu và không có phần KEY DATA ở đầu trang. Cần gọi formatter tại các đường đọc giấy, đọc terminal và đọc lại hồ sơ; bật rich text trên đúng text body và dùng màu đủ tương phản trên giấy. [CODE Assets/FPS/Features/Missions/Runtime/CampaignHUD.Reader.cs:137] [CODE Assets/FPS/Features/Missions/Runtime/CampaignHUD.Reader.cs:275] [CODE Assets/FPS/Features/Missions/Runtime/CampaignHUD.Reader.cs:318]

**Sheet mới cũng tắt rich text.** Đưa kết quả formatter vào ShowSheet cần đồng thời bật rich text ở body thích hợp, nếu không các tag màu sẽ hiện thành chữ. Việc này áp dụng cả hồ sơ và Radio log. [CODE Assets/FPS/Features/UI/Runtime/TeamInventoryUI.cs:643] [CODE Assets/FPS/Features/UI/Runtime/TeamInventoryUI.cs:711]

**Test tên chapter cần đi cùng quyết định viết hoa.** Test mới của nhánh yêu cầu FACTORY/NORTHBRIDGE/LABORATORY B2. Giữ cách viết trên máy mà không đổi kỳ vọng tương ứng sẽ làm test này thất bại. Test radio có sửa local để đo số dòng theo font và chiều rộng thật; Git tự ghép được file này, cần chạy lại với nội dung radio mới. [Test nội dung của nhánh](https://github.com/hieudo2808/FPS/blob/cdf24b81/Assets/Tests/CampaignRadio/Editor/CampaignStep2ContentTests.cs)

## Phương pháp và bằng chứng

Dùng index Git tạm, khởi tạo từ HEAD rồi chụp nội dung hiện tại của các đường dẫn mà nhánh tác động. Các file thêm mới, file bị xóa và các chỉnh sửa local trong tập đó được tính vào phép thử. Tập file ngoài phạm vi nhánh được giữ theo HEAD trong cây mô phỏng. Phạm vi này đủ để tìm xung đột văn bản trên 26 đường dẫn của nhánh; phần ảnh hưởng qua reader và icon được đối chiếu thêm trực tiếp với working tree.

Tạo commit tạm không gắn vào branch, sau đó dùng git merge-tree --write-tree --messages --name-only để kiểm tra ghép ba phía. Index thật và SHA-256 của toàn bộ file nguồn trong tập kiểm tra giữ nguyên sau phép thử. Không phát sinh trạng thái merge trong checkout. File log cùng các phiên bản để đối chiếu được lưu trong thư mục tạm.

```text
Base/main       37f54d2045dce70f1ae5f519542f94de2f8514e3
Incoming        cdf24b81a102f6b8b55592f54d1a3ab517bad2e4
Local snapshot  aefc527b01020a785cac2c6a7a62d4e61e2e91f2
Merged tree     48fc0f63cba3ed32f1bef69c036b8f95a87683e6
Main merge exit 0
Local merge exit 1
Overlapping files 8
Conflicting files 7
Conflict regions 14
Source files unchanged true
Real index unchanged true
```

[Dữ liệu phép thử và log merge](C:/Users/hieud/AppData/Local/Temp/fps-merge-audit-sho5ch2e/summary.json)

Đây là kết quả kiểm ghép và đọc mã. Chưa biên dịch hoặc chạy Unity tests trên một bản đã giải quyết conflict. Trước khi coi bản tích hợp sẵn sàng, cần giải quyết 7 file trên, chạy test head bob/nội dung/radio, kiểm reader và tracker ở 1080p/4K, và playtest host/client.

Skill đã đọc là code-review-and-quality. Áp dụng phần Correctness, Architecture và Verify the Verification để kiểm đường render mới trên máy, yêu cầu tương thích test và giới hạn bằng chứng hiện có. Codebase Memory được dùng để tìm các hàm HUD trước khi đọc source; coverage báo nhiều file có metadata_changed và Reader chưa được index theo dõi nên source trên đĩa là căn cứ đối chiếu.

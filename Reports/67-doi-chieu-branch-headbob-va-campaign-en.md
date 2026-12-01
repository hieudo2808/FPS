# Nhánh head bob và nội dung campaign tiếng Anh

Đối chiếu ngày 27/11/2026 giữa main trên GitHub tại 37f54d20 và đầu nhánh cdf24b81. Nhánh đi trước main một commit, thay đổi 26 file. Khảo sát đọc cây Git của commit qua fetch và diff, giữ project đang mở trên main. [Diff của commit](https://github.com/hieudo2808/FPS/commit/cdf24b81a102f6b8b55592f54d1a3ab517bad2e4)

| Feedback | Phần đã triển khai trên nhánh | Phần còn lại |
|---|---|---|
| 3. Di chuyển | Camera và tay súng có nhịp đi/chạy, nghiêng khi đi ngang, nhún khi tiếp đất. ADS giảm biên độ và scope làm chuyển động dịu về 0. MouseMovement xử lý trên owner, Weapon phối chuyển động tay súng khi ngắm. | Kiểm cảm giác thực và độ ổn định khi ngắm trong Play Mode. |
| A. Tiếng Anh | Sửa nội dung 21 hồ sơ, 4 vật phẩm nhiệm vụ, 20 mục tiêu và 28 đoạn radio; cập nhật lời nhắc bị khóa, theo dõi mục tiêu và thông báo checkpoint. | Diff tập trung vào campaign, chưa chứng minh độ phủ toàn bộ UI game. Một số trường bản dịch radio tiếng Việt cũng bị thay bằng bản Anh; hồ sơ vẫn còn bodyVietnamese. |
| B. Mục tiêu và dẫn đường | Sửa nội dung mục tiêu chương, tên bước và prompt tài liệu. Northbridge và Lab nêu thẳng P046 và E-02 theo chương. | Waypoint hai nhánh đầu Factory vẫn ghi POWER và LOGISTICS. Chưa có cặp tên thiết bị và khoảng cách như người chơi đề nghị. |
| C. Nhật ký | Hiện KEY DATA trước FULL RECORD, tô từ khóa bằng màu nhấn và màu nguy hiểm của theme. | Files/Missions vẫn nằm trong Team Inventory. Journal riêng, pause/an toàn khi đọc và panel manh mối nhỏ trên HUD chưa được triển khai. |
| D. Gợi ý | Đổi cả mốc chọn cấp và mốc lấy nội dung ba câu gợi ý chữ thành 25/45/75 giây. | Chưa có phím V quét lại vật phẩm hoặc mục tiêu. |

Nhánh chưa triển khai loading (2), lựu đạn (4), AttackSlot và điều hướng (5), phản hồi trúng đòn (7), cảnh báo địch sau lưng (8), icon loot (9), detection/PEAK (10) hoặc particle hồi HP. Cũng chưa có thay đổi chuyên biệt cho lỗi font/nút ở mục 1 hay độ rõ hotbar ở mục 6.

Đối chiếu với máy hiện tại cho thấy 8 file được sửa ở cả nhánh này và working tree, gồm ba file CampaignHUD, CampaignInteractable, CampaignTypes, TeamInventoryUI, catalog và test radio. Đây là phần giao nhau về đường dẫn, chưa kiểm xung đột merge.

Nhánh thêm 5 test head bob và các test nội dung/hint, đồng thời cập nhật test radio host/client. Báo cáo 59 ghi đã biên dịch bằng Roslyn và kiểm dữ liệu, chưa chạy Unity Test Runner hoặc playtest host/client. Phiên khảo sát chỉ đối chiếu Git. [Báo cáo 59 trong nhánh](https://github.com/hieudo2808/FPS/blob/cdf24b81/Reports/59-trien-khai-buoc-2-chuan-hoa-en-2026-11-26.md)

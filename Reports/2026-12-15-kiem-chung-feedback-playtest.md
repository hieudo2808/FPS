# Outbreak Protocol — 14 phản hồi ban đầu và mục 15 về HUD

## 15. Căn chỉnh HUD trong trận — Chờ triển khai

Người chơi phản ánh nhiều thành phần lệch tâm, rõ nhất ở ô lựu đạn, hồi máu và cụm đạn góc phải. [Ảnh hiện trạng 1280 × 720](../../../Temp/FPS-Feedback52-Results/revision-descending-1280x720.png).

- **Thanh vật phẩm** — Căn giữa phần hình nhìn thấy của lựu đạn nổ, lựu đạn cháy, túi cứu thương và thuốc giải trong vùng dành cho biểu tượng của từng ô. Giữ tên thẳng hàng, số lượng ở cùng một góc và vòng chọn trùng tâm biểu tượng.
- **Cụm đạn** — Ghép biểu tượng đạn, số đạn trong băng, dấu / và số dự trữ thành một nhóm. Căn biểu tượng theo số chính, giữ hai số và dấu / cùng đường chân chữ. Giữ số trong băng nổi bật hơn số dự trữ. Kiểm tra khoảng cách khi đổi từ 100 xuống 99, từ 10 xuống 9 và về 0.
- **Toàn HUD** — Rà tâm ngắm, các biểu tượng trong khung, phím gợi ý, tên và số liệu theo từng cụm. Giữ vị trí các cụm ở góc và giữa màn hình. Dùng lại hình ảnh và màu hiện có.

**Điểm cần đo.** [SurvivalHotbar](../Assets/FPS/Features/Survival/Runtime/SurvivalHotbar.cs#L149) đã căn giữa khung biểu tượng theo chiều ngang. Cần đối chiếu phần hình thực bên trong khung trước khi quyết định dịch vị trí. [HUDManager](../Assets/FPS/Features/UI/Runtime/HUDManager.cs#L280) đặt từng phần của cụm đạn ở các độ cao riêng. Chưa xác định nguyên nhân lệch bằng số đo.

**Nghiệm thu dự kiến.** So sánh ảnh trước và sau ở 720p, 1080p và màn hình rộng. Kiểm tra ô trống, ô đang chọn, số lượng nhiều chữ số, khi bắn, nạp đạn và đổi súng. Các thành phần phải thẳng hàng, không chồng chữ, không bị cắt và không tách rời khi số thay đổi.

## Kết quả triển khai và kiểm thử ngày 15/12/2026

Đã sửa trên bản làm việc dựa trên `52f7ce8f`. Mục 8 và 10 được tách riêng theo yêu cầu. Các kết quả dưới đây thay cho đánh giá ban đầu ở cuối báo cáo. Bản làm việc biên dịch thành công. Kết quả đo cho thấy đã giảm thời gian chờ chuyển khu vực, nhưng vẫn có khung hình chậm.

### Ảnh duyệt camera

Trong [GameScene](../Assets/FPS/Scenes/GameScene.unity) có 5 đối tượng gắn `screenSurface`. [Camera](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.Reader.cs) giữ góc nhìn 40°, tính lại khoảng cách theo mặt kính, viền máy và tỷ lệ khung hình. Ảnh lấy từ BodyCam trong Unity qua RenderTexture, chuyển lớp giao diện sang chế độ Screen Space Camera lúc chụp. Ảnh không ghi con trỏ hệ thống. Thử chuột ảo trong cửa sổ game 640 × 480, chụp riêng ở các độ phân giải dưới đây.

| Máy | Xem 720p | Xem 1080p |
|---|---|---|
| Factory, phiếu giao hàng | [Ảnh](../../../Temp/FPS-Feedback52-Results/final-ship-1280x720.png) | [Ảnh](../../../Temp/FPS-Feedback52-Results/final-ship-1920x1080.png) |
| Bệnh viện, quầy an ninh | [Ảnh](../../../Temp/FPS-Feedback52-Results/final-AsylumAccess-1280x720.png) | [Ảnh](../../../Temp/FPS-Feedback52-Results/final-AsylumAccess-1920x1080.png) |
| Lab, phân bổ điện | [Ảnh](../../../Temp/FPS-Feedback52-Results/final-LabPower-1280x720.png) | [Ảnh](../../../Temp/FPS-Feedback52-Results/final-LabPower-1920x1080.png) |
| Lab, xác minh hồ sơ | [Ảnh](../../../Temp/FPS-Feedback52-Results/final-LabArchive-1280x720.png) | [Ảnh](../../../Temp/FPS-Feedback52-Results/final-LabArchive-1920x1080.png) |
| Lab, truy vết P046, mở riêng khi thử vì nhiệm vụ đã ngừng dùng | [Ảnh](../../../Temp/FPS-Feedback52-Results/final-LabTrace-1280x720.png) | [Ảnh](../../../Temp/FPS-Feedback52-Results/final-LabTrace-1920x1080.png) |

Cả 5 ảnh 720p đều thấy đủ viền máy và không thấy bàn phím. Mép dưới vùng cuộn có thể cắt một phần dòng chữ ở máy phân bổ điện và ở Factory sau khi chọn. Phụ đề có thể hiện sát đáy màn hình. Xem thêm [góc cũ](../../../Temp/FPS-Feedback52-Results/before-selected-1280x720.png), [rê chuột](../../../Temp/FPS-Feedback52-Results/final-hover-1920x1080.png), [đổi câu 1](../../../Temp/FPS-Feedback52-Results/final-selected-1920x1080.png), [chọn hồ sơ](../../../Temp/FPS-Feedback52-Results/final-LabArchiveSelected-1920x1080.png), [16∶10](../../../Temp/FPS-Feedback52-Results/final-ship-1920x1200.png) và [2560 × 1080](../../../Temp/FPS-Feedback52-Results/final-ship-2560x1080.png).

### Đối chiếu 14 phản hồi

| Mục | Thay đổi và nguyên nhân | Mức kiểm chứng |
|---|---|---|
| 1. Kho đầy | Bỏ mức trần gameplay cho túi cứu thương, thuốc giải và hai loại lựu đạn. Đổi bộ đếm sang số nguyên 32 bit có chống tràn. Đạn vẫn theo sức chứa từng súng. | Kiểm thử số lượng lớn, khôi phục dữ liệu và đồng bộ hai người chơi đạt. Bản này dùng giao thức 20, snapshot 13, kho 6 và hỗ trợ chuyển kho cũ từ bản 5. Host và client cần dùng cùng bản. |
| 2. Đồ trên bàn | Khoảng cách 3 m gây khó với bàn sâu. Tăng thành 4 m đến điểm gần nhất trên collider của vật phẩm và nguồn tiếp tế. Giữ hỗ trợ ngắm khoảng 5°, tối đa 18 cm và kiểm tra vật cản ở cả hai phía. | Đạt ở 3,5 và 4 m, từ chối ở 4,1 m và khi có tường. Đã thử vật lệch tâm trên bàn. Chưa đi thử từng bàn trong campaign. |
| 3. Cổng Factory và rào | Bỏ Inspect, nâng rào, thêm chắn biên và bỏ thời gian chờ tập hợp thừa khi đủ đội. | Đã thử cửa đóng và đo thời gian đổi khu. Chưa rà hết các đường nhảy vượt rào. Còn khung hình chậm. |
| 4. Đồng hồ | Tách 60 giây phòng thủ khỏi điều kiện đứng giữ vùng. Khi hết giờ, chuyển ngay sang tập hợp. Người đầu tiên vào hẳn vùng mới bắt đầu 20 giây. Ra ngoài không đặt lại giờ. Đủ đội thì chuyển ngay. Hết hạn thì đưa cả đội sang bệnh viện và khóa lối về, kể cả có người chắn cửa. | Thử từ trạng thái phòng thủ trong 60,057 giây game, ghi đủ các giây từ 60 tới 1 rồi sang tập hợp. Đã kiểm tra 4 điểm đến có sàn và thử hạn chót với hai người. Chưa chơi trọn đợt sinh quái tự nhiên trong co-op. Nếu chưa ai vào hẳn, đội vẫn có thể nhặt đồ. |
| 5. Thang máy | Lối hở tầng giữa và vùng thiếu sàn cạnh cabin có thể làm người chơi kẹt. Dùng cửa sẵn có để bịt tầng giữa, bổ sung va chạm, chỉnh bảng gọi B2 và kiểm tra toàn thân trong cabin. | Kiểm thử cửa giữa, vùng cửa và đẩy vào mép đã chắn đạt. Chưa thử mọi tổ hợp gọi thang từ các tầng trong co-op. |
| 6. Xuống Lab | Khi đủ đội, bỏ chờ 5 giây. Giữ hành trình 6 giây có phản hồi, dọn quái sớm và giảm phần xử lý lặp. Hai khu nằm trong cùng scene. | Thời gian đến lúc chơi tiếp giảm. Chưa xác nhận hết khựng. |
| 7. Injector | Trong mã là Infector. Khi thử riêng, vùng đánh động đẩy nhân vật lệch khoảng 1 m khiến đòn trượt. Tách va chạm vùng đánh khỏi bộ điều khiển nhân vật, giữ va chạm thân và tường, đồng bộ kích thước điều hướng, bỏ qua vùng đánh của chính quái khi kiểm tra đòn. | [Trước sửa va chạm](../../../Temp/FPS-Feedback52-Results/final.txt) đòn trượt. [Sau sửa](../../../Temp/FPS-Feedback52-Results/impact.txt) mất 15 máu, đứng yên tại (143,19 / −3,76 / 239,80), không rơi. Chưa chứng minh đây là nguyên nhân duy nhất gây rơi map trong đám đông hoặc trên client. |
| 8. Chồng collider | Tách riêng theo yêu cầu. | Chưa sửa và chưa nghiệm thu. |
| 9. Cuộn tài liệu | Khi đã mở, dùng bánh xe để đọc, bấm Close để thoát. Đã xử lý lớp HUD trong suốt chặn chuột. | Chuột ảo cuộn từ [đầu](../../../Temp/FPS-Feedback52-Results/final-paper-1280x720.png) xuống [cuối](../../../Temp/FPS-Feedback52-Results/final-end-1280x720.png) rồi lên đầu. |
| 10. Văng khi AFK | Tách riêng theo yêu cầu. | Chưa điều tra ở đợt này. |
| 11. Nhiệm vụ | V bật hoặc tắt chỉ dẫn, không còn tự ẩn sau vài giây. Nhận sát thương sẽ ẩn. | Kiểm thử trạng thái qua lớp giao diện, tắt thủ công và khi nhận sát thương đạt. |
| 12. Focus cam | Căn riêng theo viền màn hình CRT và màn hình phẳng, kiểm tra vật cản trên đường nhìn. | Có 5 bộ ảnh phía trên để duyệt. |
| 13. Đạn khi nhặt súng | Mỗi lần nhặt thành công khởi tạo lại trạng thái, đầy băng và dự trữ kể cả lấy lại cùng mẫu từ giá vô hạn. Đổi ô súng và khôi phục save không phải lần nhặt mới. | Đã thử lấy A/A/B/A và đồng bộ trạng thái giữa chủ sở hữu và người quan sát. Giá vô hạn cho phép bổ sung đạn theo quyết định đã duyệt. |
| 14. UI máy tính | Dùng chuột sau khi mở. Viền trắng khi rê, dấu tích vàng và chữ Selected khi đã chọn. Được đổi từng câu trước khi bấm Confirm một lần. | Thử tại Factory, chọn hai câu, đổi riêng câu đầu rồi xác nhận. Log ghi nhận đúng nút và giao diện đóng thành công. |

### Hiệu năng và phạm vi thử nghiệm

Trung vị 5 lượt solo mỗi tuyến, từ lúc ở vùng tập hợp đến khi vào trạng thái Exploring. Đỉnh là khung hình dài nhất trong cả 5 lượt. [Dữ liệu trước](../../../Temp/FPS-Feedback52-Results/before.csv) và [dữ liệu sau](../../../Temp/FPS-Feedback52-Results/after.csv) được thu trước lần tối ưu cuối bỏ bước host giải mã lại JSON.

| Tuyến | Thời gian trước → sau | Khung hình dài nhất trước → sau |
|---|---|---|
| Factory → bệnh viện | 12,93 → 3,22 giây | 77,2 → 113,8 ms |
| Bệnh viện → Lab | 11,98 → 7,61 giây | 51,8 → 62,6 ms |

[EditMode](../../../Temp/FPS-Feedback52-Results/accept.xml) đạt 64/64. [Host và client](../../../Temp/FPS-Feedback52-Results/multiplayer.xml) đạt 3/3 về hạn chót, kho đồ và thay súng. [Phiên giao diện và chuyển khu](../../../Temp/FPS-Feedback52-Results/final.xml) cùng [phiên Infector sau sửa](../../../Temp/FPS-Feedback52-Results/impact.xml) đều đạt 1/1. Đây là các tình huống được thiết lập trong Unity, chưa chơi xuyên chiến dịch cùng đồng đội. Phiên giao diện diễn ra trước lần sửa Infector cuối cùng.

Bộ thử chụp ảnh cho phép tiếp tục khi có log lỗi. [Log giao diện](../../../Temp/FPS-Feedback52-Results/final.log) có một assertion ở InputManager.ApplySettings khi thoát Play Mode và cảnh báo hai AudioListener khi khởi động. Các lượt chạy nền có thông báo thiếu token cấp phép. Kiểm tra biên dịch và Console ở Editor chính sau cùng không báo lỗi. Ảnh và dữ liệu kiểm thử nằm ngoài Git tại `E:/Unity/Temp/FPS-Feedback52-Results`.

---

## Đánh giá ban đầu trước khi sửa

Phần dưới ghi lại hiện trạng lúc vừa pull. Các lỗi biên dịch, kết luận và số dòng ở đây thuộc mốc trước khi triển khai.

**15/12/2026 · Game 0.2.0 · Unity 6000.5.6f1 · `52f7ce8f`**
So sánh với `b2025885`, phiên bản đã chạy thử solo. Bản mới gồm 5 commit, thay đổi 25 file. Báo cáo cập nhật kết quả kiểm tra, không thay đổi game.

## Kết luận để quyết định phạm vi sửa

**Chưa nghiệm thu trọn vẹn mục nào trên bản mới.** Unity báo hai lỗi `CS0619` tại [InteractionManager.cs, dòng 175](../Assets/FPS/Features/Interaction/Runtime/InteractionManager.cs#L175), cột 83 và 112. Hai lời gọi `GetInstanceID()` nằm trong đoạn phân xử hai vật phẩm có điểm ngắm bằng nhau, được thêm ở `683c1880`. Biên dịch đối chiếu mã game bằng cùng cấu hình cho kết quả 0 lỗi ở bản cũ và 2 lỗi ở bản mới. Cần xử lý tương thích với phiên bản Unity trước khi chạy lại các bài thử.

- **Giữ lại để kiểm thử trước** phần hỗ trợ ngắm ở mục 2, cảnh báo chắn cửa ở mục 5, cuộn ở mục 9, camera ở mục 12 và phản hồi khi chọn ở mục 14.
- **Cổng Factory** đã có cơ chế kéo người ở xa đi cùng đội. Người đứng chắn ngưỡng cửa vẫn có thể cản chuyển chương. Mục 4 tách hai tình huống này.
- **Quái “bạch kim”** được người chơi xác định là Injector. Tên tương ứng trong dự án là `Infector`. Lượt rơi trong dữ liệu QA dùng zombie thường, nên vẫn phải thử đúng quái ở mục 7.
- **Tách mục 8 và 10 thành đợt điều tra riêng.** Giữ cả hai trong danh sách lỗi mở. Mục 8 có dữ liệu tái hiện cần phân tích thêm. Mục 10 chưa chạy thử AFK. Rủi ro rơi map phải được nêu khi đánh giá bản phát hành dù phần sửa đám đông được tách đợt.

| Mục | Trạng thái | Phần quyết định việc nghiệm thu |
|---|---|---|
| 1 | Chưa đạt | Có thông báo đầy, giới hạn vẫn còn |
| 2 | Một phần | Đã hỗ trợ ngắm, tầm 3 m và lỗi biên dịch còn tồn tại |
| 3 | Một phần | Có trạng thái chuyển cửa, còn Inspect, rào và giật |
| 4 | Chưa đạt | Vẫn dừng khi rời vùng và chờ 5 + 6 giây sau phòng thủ |
| 5 | Một phần | Có xử lý chắn cửa, chưa giải quyết lối hở và bảng gọi |
| 6 | Chưa đạt | Chưa có số đo mới chứng minh giảm giật xuống B2 |
| 7 | Chưa xác nhận | Cần thử đúng Infector, tách khỏi Tank và đám đông |
| 8 | Điều tra riêng | Tái hiện trên bản cũ, chưa xác định cặp collider gây lỗi |
| 9 | Một phần | Có xử lý cuộn, còn thiếu thao tác hoàn toàn bằng chuột |
| 10 | Để riêng | Chưa phân biệt crash với mất kết nối |
| 11 | Chưa đạt | Dấu chỉ đường còn tự ẩn sau 8 giây |
| 12 | Chờ kiểm thử | Code đã sửa camera, chưa xác nhận trên từng máy |
| 13 | Chưa đạt | Đã sửa hiển thị, vẫn chuyển tỷ lệ đạn và chặn nhặt trùng |
| 14 | Một phần | Có phản hồi chọn dòng, còn thiếu khung nhìn và thao tác chuột |

**Cách đọc.** “Bản cũ” là số đo hoặc quan sát từ `b2025885`. “Bản mới” là kết quả đọc code, prefab và scene ở `52f7ce8f`. Các tiêu chí nghiệm thu và đề xuất là việc cần kiểm tra hoặc quyết định tiếp. Chưa có lượt chơi mới trên host hay client.

## Chi tiết và tiêu chí nghiệm thu

### 1. Không nhặt được đồ khi kho đầy

**Bản cũ — Đã tái hiện.** Tại Factory, tâm ngắm trúng hộp cứu thương nhưng khi mang đủ 2/2, lời nhắc nhặt đồ biến mất và bấm F không có tác dụng. Giữ nguyên vị trí và hướng ngắm, giảm xuống 1/2 thì lời nhắc xuất hiện. Bấm F đưa số lượng về 2/2 và vật phẩm được thu nhận.

**Nguyên do đã xác nhận.** Game giới hạn riêng từng loại. Mỗi loại thuốc mang tối đa 2, mỗi loại lựu đạn tối đa 3. Ở bản cũ, khi không còn sức chứa, hệ thống bỏ vật phẩm khỏi danh sách có thể tương tác trước khi hiển thị lời nhắc. Người chơi vì vậy không biết mình đã đầy loại đồ đó hay đang ngắm sai.

**Bản mới và yêu cầu còn thiếu.** Khi ngắm trực tiếp món đã đầy, HUD báo “Not enough inventory space”. Hỗ trợ ngắm bỏ qua món đã đầy. Thuốc và lựu đạn vẫn bị chặn ở mức cũ. Cần bỏ trần từng loại, giữ số lượng nguồn cung theo map và tách sức chứa đạn ở mục 13. Kiểm tra nhặt vượt 2, 3 và 255, sử dụng, tải checkpoint và kết nối lại. [Bộ đếm hiện dùng byte](../Assets/FPS/Features/Survival/Runtime/SurvivalInventory.cs#L22), [snapshot](../Assets/FPS/Features/Networking/Runtime/PlayerRuntimeSnapshot.cs#L90) và [điều kiện đọc save](../Assets/FPS/Features/Missions/Runtime/CampaignCheckpoint.cs#L198) đều phải giữ đúng số lượng.

*Bằng chứng* · [Lượt thử cùng vị trí](../../../Temp/FPS-QA-01a277b5-evidence/obs.txt#L73) · [Giới hạn sức chứa](../Assets/FPS/Features/Survival/Runtime/SurvivalRules.cs#L8) · [Điều kiện hiện tương tác](../Assets/FPS/Features/Interaction/Runtime/InteractionManager.cs#L216)

### 2. Đồ trên bàn lớn khó nhặt

**Bản cũ — Đã tái hiện với cầu chì ở bệnh viện.** Tại cùng một vị trí, ngắm chính giữa hoặc lệch ngang 2° về hai phía đều chọn được cầu chì. Khi lệch 4° hoặc 6°, tâm ngắm trúng hộp kim loại bên cạnh. Giữ F ở góc lệch 6° không có tác dụng. Chỉnh lại tâm và giữ F thì nhiệm vụ hoàn thành.

**Nguyên do đã xác nhận tại vị trí thử.** Bản cũ chọn vật đầu tiên mà tia từ giữa màn hình chạm tới. Vùng nhận tương tác của cầu chì chỉ khoảng 8 × 14 × 8 cm. Vật lân cận dễ nhận tia thay cho cầu chì. Chưa có căn cứ quy toàn bộ vấn đề cho kích thước bàn hoặc coi ±2° là ngưỡng cố định ở mọi khoảng cách.

**Bản mới.** Hỗ trợ chọn vật phẩm rời và nguồn cung khi ngắm lệch khoảng 5°, tối đa 18 cm, có kiểm tra vật cản. Bốn prefab người chơi vẫn đặt tầm 3 m. Cơ chế này không bao phủ mọi thiết bị nhiệm vụ. Lỗi biên dịch hiện nằm ngay trong phần hỗ trợ ngắm.

**Nghiệm thu.** Giữ hỗ trợ ngắm, kiểm tra tầm đề xuất 4 m từ mắt người chơi cho thuốc, lựu đạn, đạn và súng ở cả hai phía mạng. Thử chính diện, lệch nhẹ, ở giữa bàn, sát món khác, ngoài tầm và sau tường. Giữ ưu tiên mục tiêu ngắm trực tiếp. Thử riêng cầu chì để tránh đồng nhất nó với vật phẩm rời.

*Bằng chứng* · [Các góc ngắm và vật trúng tia](../../../Temp/FPS-QA-01a277b5-evidence/obs.txt#L168) · [Hai lần bấm F](../../../Temp/FPS-QA-01a277b5-evidence/events.log#L9) · [Cách chọn mục tiêu](../Assets/FPS/Features/Interaction/Runtime/InteractionManager.cs#L149)

### 3. Cổng Factory, hàng rào và giật khi vào bệnh viện

**Bản cũ — Tái hiện một phần.** Lượt Factory → Asylum có một khung hình 45,73 ms khi bắt đầu vào vùng tập hợp bằng công cụ QA. Ngay sau khi đổi chương, khung hình mất 22,02 ms. Không ghi nhận đơ kéo dài trong lượt này.

**Nguyên do chưa xác định.** Hai khu nằm trong cùng `GameScene`. Người chơi sống và đứng đúng vùng vẫn ở nguyên vị trí khi đổi chương. Game thu hồi quái, cập nhật trạng thái chương và lưu checkpoint. Chưa có dữ liệu Profiler để tách chi phí từng tác vụ. Mốc 45,73 ms có thể chịu ảnh hưởng của thao tác QA đưa người chơi vào vùng.

**Bản mới.** [HUD](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.FactoryDestinations.cs#L147) phân biệt chắn cửa, đóng cửa, chuyển đội và đợi người. [Cổng Factory](../Assets/FPS/Scenes/GameScene.unity#L763865) và [cổng phía bệnh viện](../Assets/FPS/Scenes/GameScene.unity#L540159) vẫn có điều kiện hiện [F Inspect](../Assets/FPS/Features/Missions/Runtime/CampaignDoor.cs#L29). Thay đổi scene chỉ liên quan camera. Chưa thấy sửa rào hoặc tối ưu khung hình.

**Nghiệm thu.** Hai cổng tiến trình tự hoạt động, không hiện Inspect. Giữ tương tác bảng gọi thang máy. Kiểm tra toàn tuyến rào bằng chạy, nhảy và leo từ đồ kê sát, kể cả góc nối. Đo riêng thời gian khóa điều khiển và khung hình chậm, theo cùng cách so sánh ở mục 6.

*Bằng chứng* · [Dữ liệu khung hình](../../../Temp/FPS-QA-01a277b5-evidence/frames.csv), nhãn `factoryBoard`, khung 145907–145909 · [Quy tắc dịch chuyển](../Assets/FPS/Features/Missions/Runtime/CampaignSessionRules.cs#L30) · [Luồng chuyển chương](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs#L618)

### 4. Đồng hồ về 0 và trường hợp một người vẫn ở Factory

**Kết luận theo code máy chủ.** Nếu A vào vùng tập hợp còn B đứng xa trong Factory, B sẽ được đưa đến điểm đến phía bệnh viện khi chuyển chương thành công. B không cần nhấn F và cũng không bị loại khỏi trận chỉ vì ở lại. Nếu B đứng ngay ngưỡng cửa, cảm biến chống kẹp vẫn có thể giữ cửa mở vô thời hạn. Đây là hai trường hợp khác nhau.

#### Hiện tại game xử lý ra sao?

Giả sử hai người còn sống, kết nối bình thường, điều kiện nhiệm vụ cho phép rời chương và không có vật cản khác.

| Mốc tính từ khi kết thúc 60 giây thủ Factory | Diễn biến nếu A đã vào và B ở xa |
|---|---|
| 0 giây | Máy chủ chuyển sang `AwaitingParty`, yêu cầu mở cửa đầu tiên và bắt đầu tính hạn tập hợp. HUD đổi sang yêu cầu cả đội vào vùng. |
| Trước giây 20 | Nếu B vào đủ sớm, đội bắt đầu đếm 5 giây ngay khi đủ điều kiện. Không phải đợi đủ 20 giây. |
| Giây 20 | Nếu B vẫn ở xa, chỉ cần ít nhất một người còn chiến đấu được ở trong vùng. Bắt đầu đếm 5 giây nếu A vẫn ở trong. |
| Khoảng giây 25 | Nếu ngưỡng cửa trống, game yêu cầu đóng cửa. Cửa phải đóng xong mới bắt đầu khóa điều khiển và tính 6 giây chuyển khu. |
| Khoảng giây 31 cộng thời gian đóng cửa | A ở đúng vùng giữ vị trí để đi tiếp. Máy chủ đưa B đến điểm đến của chương mới. Sau khi đồng bộ xong mới hoàn tất đổi chương và mở phía bệnh viện. |

**31 giây là phép tính theo cấu hình cho ví dụ trên**, chưa phải số đo multiplayer. Hạn 20 giây tính từ lúc bắt đầu tập hợp, không tính từ lúc A bước vào. A vào sau giây 20 thì vẫn phải hoàn thành 5 giây tập hợp và chờ cửa đóng rồi mới tới 6 giây chuyển khu.

| Ngoại lệ | Hành vi hiện tại |
|---|---|
| Không ai vào hoặc người duy nhất trong vùng bước ra | Hết hạn vẫn cần ít nhất một người đủ điều kiện bên trong. Không tự kéo cả đội sang nếu không ai tới cổng. |
| B đứng chắn cửa | Hết hạn chỉ nới điều kiện đủ người. Cảm biến vẫn chặn chuyển khi có người ở ngưỡng, HUD yêu cầu bước hẳn vào trong. Nếu cửa mở lại trước khi chuyển, game trả điều khiển để người chơi bước ra khỏi vùng kẹp. |
| B đi xa nhưng vẫn kết nối | Dùng quy tắc đưa người ngoài vùng tới điểm đến. Đây là tình huống đi chậm hoặc cố tình không vào. |
| B mất kết nối hoặc chưa xác nhận chuyển khu | Có xử lý riêng cho mất kết nối và xác nhận client. Nếu chờ xác nhận quá 20 giây sau thời gian chuyển, một client chậm có thể chuyển sang xem trận. Nếu toàn bộ đều chậm, chuyển khu có thể thất bại. |

**Trong 60 giây phòng thủ**, một người bỏ đi không làm dừng đồng hồ nếu vẫn còn người đủ khả năng chiến đấu giữ vùng. Khi cả đội rời vùng quá 3 giây, tiến độ Factory bị giữ lại. Lab cũng áp dụng trước khi truyền xong dữ liệu ở giây 55/90. Bệnh viện không áp dụng quy tắc giữ vùng này.

**Đo trên bản cũ.** Rời vùng Factory 5,73 giây làm đồng hồ dừng khoảng 2,61 giây. Khi ở trong vùng, hai mốc 58 và 21 giây đều trôi qua trong khoảng 0,999 giây. Ở Lab, chủ động tạo 10 zombie tại từng mốc cho kết quả 1,000 và 1,003 giây. Chưa có bằng chứng đợt spawn trực tiếp làm dừng đồng hồ. Đây là thời gian máy chủ, HUD có nhịp làm mới riêng. Lượt solo mất khoảng 12,9 giây từ khi vào vùng tập hợp đến khi đổi chương.

#### Hướng xử lý đề xuất cho Factory

1. Giữ 60 giây phòng thủ, bỏ dừng ngầm khi cả đội bước ra khỏi vùng Factory. Ở mốc 0, kết thúc phòng thủ, bắt đầu mở cửa và đổi ngay chỉ dẫn thành “Đi vào bệnh viện”. Không treo số 0. Giữ nguyên quy tắc riêng của Lab.
2. Solo hoặc đủ đội thì chuyển ngay khi đã vào an toàn, bỏ hai khoảng chờ cố định 5 và 6 giây tại Factory. Chỉ giữ thời gian vận hành cửa và đồng bộ thực sự cần thiết.
3. Nếu thiếu người, tận dụng hạn 20 giây hiện có, hiển thị số người đã vào và thời gian còn lại cho cả hai phía, ví dụ “Đã vào 1/2 · Tự tập hợp sau 12 giây”. Đủ người thì đi ngay. Hết hạn, có ít nhất một người ở trong thì đưa người tụt lại sang cùng đội. Không buộc người chơi chờ thêm một lượt đếm ngược sau hạn này.
4. **Đề xuất riêng cho người cố tình chắn cửa, chưa được duyệt.** Sau hạn tập hợp, nếu đã có người vào an toàn, máy chủ đưa người chắn cửa tới vị trí trống hợp lệ bên trong rồi kiểm tra lại cảm biến. Nếu chưa có vị trí an toàn, giữ cửa mở và nêu rõ vật cản. Không ép đóng xuyên nhân vật. Giữ quy tắc cứu đồng đội và xử lý mất kết nối riêng.

**Nghiệm thu.** Thử solo, hai người đổi vai host/client và ba người với một người tụt lại. Kiểm tra vào đủ sớm, đến sau 20 giây, đứng xa, chắn ngưỡng, bước ra giữa chừng, không ai vào, bị hạ và mất kết nối. Ghi thời điểm HUD về 0, cửa bắt đầu mở, cửa đóng, vị trí từng người và lúc trả điều khiển. Đội đủ người không bị chờ cố định, người ở xa không bị bỏ lại, cửa không kẹp người và không có thời gian đứng chờ thiếu lý do.

*Bằng chứng* · [Các thời hạn](../Assets/FPS/Features/Missions/Runtime/CampaignSettings.cs#L16) · [Cấu hình đang dùng](../Assets/FPS/Features/World/Content/Campaign/Data/CampaignSettings.asset#L17) · [Điều kiện đủ đội](../Assets/FPS/Features/Missions/Runtime/CampaignTypes.cs#L337) · [Tập hợp và cảm biến](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs#L582) · [Chuyển người và đồng bộ](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs#L618) · [Quy tắc đưa người ở xa đi cùng](../Assets/FPS/Features/Missions/Runtime/CampaignSessionRules.cs#L30) · [Ca kiểm thử đã có trong repo](../Assets/Tests/CampaignRadio/Editor/SessionFlowRulesTests.cs#L15)

*Đối chiếu đồng hồ* · [Mốc ra và vào vùng](../../../Temp/FPS-QA-01a277b5-evidence/obs.txt#L149) · [Hai lượt tạo quái](../../../Temp/FPS-QA-01a277b5-evidence/obs.txt#L545) · [Mẫu HUD](../../../Temp/FPS-QA-01a277b5-evidence/hud_samples.txt) · [Điều kiện theo chương](../Assets/FPS/Features/Missions/Runtime/CampaignTypes.cs#L289) · [Cách giữ đồng hồ](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs#L536)

### 5. Gọi thang máy, kẹt ở cửa và lối hở giếng thang

**Quan sát trên bản cũ**

**Gọi thang — Đã tái hiện trường hợp bấm F không nhận.** Khi đứng ngoài vùng chuẩn bị và ngắm về bảng gọi, tia chạm vùng `AsylumPreparation` trước nên không chọn được bảng. Trong vùng, ngắm lệch 24° cũng không chọn được. Đứng đúng vùng, ngắm trúng bảng và giữ F hơn 3 giây thì nhiệm vụ đạt 6/6 và chuyển sang chuẩn bị phòng thủ.

**Nguyên do.** Bảng gọi và cửa cabin là hai đối tượng khác nhau. Tương tác với cửa chỉ cho thông tin kiểm tra. Để gọi thang, game yêu cầu chọn trúng bảng, đủ điều kiện nhiệm vụ, trong tầm với và đứng trong vùng chuẩn bị.

**Vào cabin — Đã tái hiện kẹt cửa mà không cần quái.** Ở tọa độ `(143,18 / −3,715 / 241,88)`, HUD báo 1/1 và đếm hết 5 giây. Sau đó hiện “Wait for the receiving door”, trong khi cửa vẫn mở suốt 15,79 giây quan sát tiếp theo. Khi người chơi bước sâu thêm khoảng 1,3 m, cửa đóng rồi game chuyển xuống B2.

**Nguyên do đã xác nhận.** Game dùng một điểm ở chân nhân vật để xét đã vào cabin. Cảm biến chống kẹp lại kiểm tra cả khối va chạm của cơ thể. Ở mép cửa, hai điều kiện cùng đúng. HUD báo đã đủ người nhưng không cho biết nhân vật đang chắn cửa.

**Bản mới.** Cảm biến cửa dùng đúng hướng của vùng kiểm tra, phát cảnh báo khi có vật cản, giữ tiến độ đã đếm và cho phép bước ra nếu cửa mở lại. Việc đếm người vẫn dựa trên điểm gốc nhân vật. Cần xác minh tình huống chân vào trước, thân vẫn chắn, cửa mở lại và hai người vào cùng lúc.

**Lối hở ở tầng không có cửa.** Ảnh người chơi cho thấy cửa mở vào giếng thang. Chưa xác định chính xác tầng hoặc tái hiện tại lối đó. Bản mới chưa sửa hình học ba tầng hay vùng tương tác của bảng gọi. Kiểm tra từng tầng từ cả hai phía, chặn lối khi không có cabin, bảo đảm không bước hụt hoặc bị nhốt. Khi gọi đúng điều kiện, bảng phải nhận tương tác rõ ràng. Không dùng việc sửa cảm biến cabin để đóng lỗi giếng hở.

*Bằng chứng* · [Thử gọi thang](../../../Temp/FPS-QA-01a277b5-evidence/obs.txt#L487) · [Đứng ở mép và bước vào trong](../../../Temp/FPS-QA-01a277b5-evidence/obs.txt#L517) · [Kiểm tra vùng](../Assets/FPS/Features/Missions/Runtime/CampaignChapterRoot.cs#L22) · [Cảm biến cửa](../Assets/FPS/Features/Missions/Runtime/CampaignDoor.cs#L61) · [Điều kiện chuyển chương](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs#L582)

### 6. Xuống lòng đất giống dịch chuyển tức thời và bị giật

**Bản cũ — Xác nhận cả dịch chuyển và khung hình chậm.** Nhân vật từ Y = −3,715 m chuyển thẳng xuống Y = −17,88 m. Khoảng 0,15 giây sau, game đổi trạng thái sang Laboratory. Khung hình tiếp theo mất 55,31 ms, tương đương hơn ba lần ngân sách 16,67 ms của một khung hình ở 60 FPS.

**Nguyên do.** Game di chuyển chính nhân vật đang chơi đến điểm đến đã đặt sẵn ở B2. Điều này giải thích cảm giác xuất hiện tức thời. Khung hình 55,31 ms xuất hiện sau khi đổi chương, khác thời điểm đổi tọa độ. Chưa đủ bằng chứng quy cú giật cho thao tác dịch chuyển, lưu checkpoint hay một tác vụ cụ thể khác.

**Bản mới.** Có thông báo chuyển đội. Cơ chế dọn quái, chuyển tọa độ, chờ xác nhận và lưu checkpoint vẫn tồn tại. Chưa có số đo hiệu năng mới.

**Điều kiện đánh giá.** Đo hai tuyến Factory → bệnh viện và bệnh viện → B2 trên cùng máy, cấu hình, độ phân giải và số người. So sánh nhiều lượt đi thật, tách lần đầu khỏi lượt lặp lại. Ghi độ trễ điều khiển, thời lượng khung hình p95, khung chậm nhất và số khung trên 33,3 ms ở mỗi tuyến. Dùng Profiler xác định tác vụ trùng khung chậm. Tách thời gian hiệu ứng cabin có chủ đích khỏi khựng hình. Chỉ kết luận cải thiện khi có số liệu so sánh.

*Bằng chứng* · [Dữ liệu khung hình](../../../Temp/FPS-QA-01a277b5-evidence/frames.csv), nhãn `doorMove`, khung 291887 và 291950–291952 · [Dịch chuyển và cập nhật chương](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs#L650)

### 7. Bị Injector (“bạch kim”) đánh rồi rơi khỏi map

**Đã xác định đúng đối tượng cần thử.** Người chơi gọi là Injector. Trong `GameScene` quái tương ứng mang tên **Infector**, sử dụng `SI_Infector`. Bản mới sửa hướng quay của Tank và cách nhập texture Tanker. Hai thay đổi này không xử lý phản hồi về Infector.

**Dấu vết từ code.** Infector chạy tới vị trí người chơi, bắt đầu đòn khi đủ gần, khóa chuyển động của chính nó lúc ra đòn, gây sát thương cận chiến và tăng nhiễm rồi rút lui. Trong hàm gây tác động chưa thấy lệnh trực tiếp đẩy hoặc dịch chuyển người chơi. Quái đặc biệt đi theo cơ chế riêng, không chịu giới hạn lượt tấn công của zombie thường.

**Một chênh lệch cần đo.** Prefab Infector có thân va chạm bán kính **0,75 m**, cao **2,5 m**. Tác nhân điều hướng và phép kiểm tra đường cho quái đặc biệt ngoài Tank dùng **0,5 m** và **2 m**. Một đường đi được chấp nhận có thể chật hơn thân quái. Đây là giả thuyết về không gian hẹp. Cần đọc kích thước sau khi spawn và bắt tiếp xúc thực tế trước khi thay collider.

**Chưa tái hiện đúng đòn.** Lượt rơi đã ghi ở mục 8 không có Infector. Lượt thử Tank ghi nhận lực đánh văng nhưng không rơi. Không dùng hai lượt đó để kết luận về Injector.

**Nghiệm thu riêng.** Thử lần lượt một Infector, đám zombie thường và cùng đám đó cộng một Infector ở cửa thang máy và ở nền phẳng. So sánh đòn trúng, trượt và lúc quái áp sát chưa đánh. Ghi lúc đòn chạm, vị trí chân, tiếp xúc thân, vận tốc ngoài, trạng thái chạm đất và lần phục hồi. Chỉ đóng mục khi thử đúng Infector trên host và client, nhận đúng hiệu ứng đòn đánh và không xuyên sàn hoặc cửa. Nếu chỉ xảy ra khi có đám đông, giữ liên kết với mục 8.

*Bằng chứng* · [Tên trong scene](../Assets/FPS/Scenes/GameScene.unity#L1032089) · [Tiếp cận và đòn đánh](../Assets/FPS/Features/Characters/Enemies/Runtime/SpecialInfected/SI_Infector.cs#L200) · [Nhận sát thương](../Assets/FPS/Features/Characters/Player/Runtime/PlayerHealth.cs#L317) · [Ngoại lệ quái đặc biệt](../Assets/FPS/Features/Characters/Enemies/Runtime/EnemyAI.cs#L142) · [Kích thước trên prefab](../Assets/FPS/Features/Characters/Content/Enemies/Infector/Prefabs/Infector.prefab#L2802) · [Điều kiện chọn đường](../Assets/FPS/Features/Characters/Enemies/Runtime/SpecialInfectedRegistry.cs#L190) · [Kích thước dùng để kiểm tra](../Assets/FPS/Features/AI/Runtime/DirectorSpawnService.cs#L203)

### 8. Đám đông đẩy người chơi lên, xuyên cửa hoặc rơi khỏi sàn

**Tách khỏi đợt sửa chính để điều tra cùng đợt với mục 10.** Hai lỗi cần dữ liệu khác nhau. Mục 8 đã tái hiện trên bản cũ, còn nguyên nhân chính chưa đủ bằng chứng. Bản mới không sửa phân bổ vị trí, di chuyển người chơi hay hình học sàn tại đây.

#### Phân tích lại dữ liệu cũ

QA đặt quái quanh người chơi đang đứng yên. Số quái tạo ra và số thực sự đứng gần người chơi khác nhau. Các lượt 12 zombie nữ sau đây đều dùng lệnh đặt quái với bán kính 1,4 m.

| Tình huống | Kết quả |
|---|---|
| Hành lang bệnh viện, không quái hoặc một zombie thường | Không ghi nhận người chơi bị nâng lên |
| 7 zombie thường | Vị trí Y tăng từ −3,7568 lên −3,1452 m, chênh 0,612 m. Vận tốc ngoài bằng 0 |
| 14 zombie thường | Bị đẩy ra khỏi vùng chuẩn bị |
| 12 zombie nữ gần thang máy, 5 lượt | 1 lượt rơi, 1 lượt khác ở trong vùng cabin 4,73 giây khi cửa báo đóng. Từng lượt ghi tối đa 4–5 quái trong 2 m |
| 12 zombie nữ tại Lab, 2 lượt đối chứng | Ghi tối đa 10 quái trong 2 m, không rơi và không bị nâng rõ rệt |

**Diễn biến lượt rơi ở bệnh viện** · nhãn `pressgirls`, khu vực ban đầu gần `X = 145,50 | Y = −3,76 | Z = 240,40`.

| Khung hình | Quan sát trong dữ liệu |
|---|---|
| 193890 → 193891 | Ngay sau khi đặt quái, vị trí ngang thay đổi khoảng 0,985 m giữa hai mẫu. Vận tốc ngoài bằng 0. Cần kiểm tra cả cách tạo quái trong QA. |
| 194265 → 194280 | Trạng thái chạm đất thay đổi nhiều lần. Từ khung 194280 mất đất liên tục tại X = 139,840 và Z = 241,923. Lúc này có 2 quái trong 2 m và 5 quái trong 5 m, cửa đang đóng, người chơi ở ngoài vùng cabin. |
| 194407 → 194408 | Y xuống −8,0523 m rồi nhân vật trở về điểm an toàn tại X = 124,350, Y = 0,2135, Z = 230,485. Không ghi nhận vận tốc đánh văng trong lượt này. |

Ba lượt đi bộ về hướng này khi không có quái chưa tái hiện cú rơi. **Số quái gần người chơi chưa đủ để giải thích lỗi.** Dữ liệu phù hợp với khả năng chen lấn đưa người chơi tới một điểm sàn dễ mất tiếp xúc. Cũng có thể có chồng lấn ngay lúc QA đặt quái. Chưa biết collider nào tác động, sàn có khe hay không, hoặc điểm rơi có trùng giếng hở ở mục 5 hay không. Một lần trong năm lượt ép sát không phải tỉ lệ lỗi khi chơi bình thường.

#### Đầu mối kỹ thuật đáng kiểm tra

1. **Vị trí chờ và lượt đánh được tính riêng.** Giá trị mặc định trong mã là 8 nhưng scene cấu hình **10 vị trí** quanh người chơi, bán kính 2 m, vùng chờ 4,5 m. Khi có quản lý độ khó, giới hạn đánh đồng thời lấy theo cấu hình từng mức, lần lượt 2, 3, 4, 5 trong bốn cấu hình tĩnh. Giảm số lượt đánh chưa chắc giảm số thân quái áp sát.
2. **Hai đích điều hướng có thể quá gần nhau.** `AttackSlotManager` loại trừ chỉ số vị trí đã có chủ và kiểm tra đường tới đích. Khi thiếu điểm thuận hướng, code có thể thử đi trực tiếp về tọa độ mục tiêu. Sau khi tìm điểm trên NavMesh, chưa thấy bước đối chiếu khoảng cách giữa mọi thân quái tại các đích đã chọn. Cần đo đích cuối và vị trí thật ở hành lang hẹp.
3. **Va chạm và chuyển động cần đo riêng.** `PlayerMovement` cộng vận tốc ngoài vào chuyển động rồi gọi `CharacterController.Move` và suy ra trạng thái đứng đất từ kết quả va chạm. Giá trị `force = 0` chỉ loại trừ vận tốc ngoài đã ghi. Nó không loại trừ việc bộ điều khiển tự tách khỏi vật cản, bước lên bề mặt khác hoặc bị dồn về mép sàn.
4. **Đã có phục hồi trong game.** `WorldRecoveryService` lưu vị trí sàn an toàn và có thể đưa người chơi trở lại. Cần kiểm tra nơi trở về có đúng tầng và đúng phía cửa. Một lượt đã kích hoạt phục hồi vì rơi vẫn tính là lỗi.

#### Điều kiện mở lại và nghiệm thu

- Khi bản game biên dịch được, dùng cùng vị trí, mức khó và bố trí cửa. So sánh đường đi tự nhiên với đặt quái ép sát. Thử không quái, 1, 7, 12 và 14 quái, sau đó bổ sung Infector riêng. Lặp lại ở Lab, hành lang và ngưỡng cửa. Đổi vai host/client.
- Tại điểm mất đất, kiểm tra mép sàn, mặt dưới cửa, vùng an toàn và lối hở. Ghi hình collider cùng vị trí trước/sau mỗi lần di chuyển, chồng lấn ban đầu, điểm đích từng quái và bề mặt đỡ chân. Tách lần thử có hiệu ứng hất văng chủ đích.
- Nếu chỉ tái hiện do đặt quái chồng nhau, sửa cách dựng bài thử rồi chạy lại bằng đường đi tự nhiên. Nếu mất sàn ở cùng tọa độ với ít quái, kiểm tra hình học trước. Nếu nhiều đích quy về một điểm, ưu tiên sửa phân bố và hàng chờ trong hệ thống hiện có.
- **Mốc nghiệm thu đề xuất** cho tình huống từng gây rơi là ít nhất 20 lượt mỗi vai host/client ở cửa và một loạt đối chứng ở Lab. Yêu cầu 0 lần chui qua cửa đóng, rơi, phải phục hồi hoặc đứng trên thân quái khi không nhảy. Xác nhận di chuyển trên cầu thang, nhảy và hiệu ứng đẩy hợp lệ vẫn hoạt động. Ghi số lượt thực tế và lỗi còn lại.

*Dữ liệu* · [Đặt 7 zombie](../../../Temp/FPS-QA-01a277b5-evidence/obs.txt#L266) · [Đặt 12 zombie](../../../Temp/FPS-QA-01a277b5-evidence/obs.txt#L294) · [Đầu lượt rơi](../../../Temp/FPS-QA-01a277b5-evidence/frames.csv#L111274) · [Mất đất](../../../Temp/FPS-QA-01a277b5-evidence/frames.csv#L111664) · [Trở về điểm an toàn](../../../Temp/FPS-QA-01a277b5-evidence/frames.csv#L111791) · [Lọt vào vùng cabin](../../../Temp/FPS-QA-01a277b5-evidence/obs.txt#L409) · [Đối chứng Lab](../../../Temp/FPS-QA-01a277b5-evidence/obs.txt#L589)

*Code và cấu hình* · [Vị trí trong scene](../Assets/FPS/Scenes/GameScene.unity#L92951) · [Giới hạn lượt](../Assets/FPS/Features/AI/Runtime/AttackSlotManager.cs#L238) · [Độ khó](../Assets/FPS/Features/AI/Content/Difficulty/) · [Chọn đích](../Assets/FPS/Features/AI/Runtime/AttackSlotManager.cs#L414) · [Kiểm tra đường đi](../Assets/FPS/Features/AI/Runtime/AttackSlotManager.cs#L511) · [Di chuyển](../Assets/FPS/Features/Characters/Player/Runtime/PlayerMovement.cs#L1033) · [Phục hồi](../Assets/FPS/Features/World/Runtime/WorldRecoveryService.cs#L26)

### 9. Không cuộn được tài liệu, muốn có con trỏ để bấm

**Bản cũ — Đã tái hiện với hai tài liệu giấy.** Nội dung cao khoảng 706 đơn vị giao diện, khung xem chỉ cao khoảng 570. Unity nhận 3 lần cuộn ở Factory và 5 lần ở Lab. Vị trí cuộn vẫn bằng 1, tức đầu trang.

**Nguyên do đã xác nhận trong cấu hình đọc giấy.** Giao diện có thành phần cuộn dọc, nhưng chế độ đọc giấy giữ điều khiển gameplay và tắt nhận sự kiện trỏ chuột trên lớp giao diện. Terminal dùng chế độ khác. Phiên chạy nền có con trỏ ở trạng thái tự do nên chưa xác nhận được việc ẩn con trỏ trên cửa sổ game thông thường.

**Bản mới.** [Đọc con lăn trực tiếp](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.Reader.cs#L684) khi tài liệu nằm trên cùng, cuộn 44 đơn vị mỗi nấc và hiện “End of document” ở cuối. Cần thử cả hai chiều trên chính hai tài liệu cũ. Giấy vẫn không khóa gameplay như máy tính và còn gợi ý phím, nên chưa hoàn thành luồng chỉ dùng chuột.

**Thao tác đã chốt.** Khi mở tài liệu hoặc máy tính, game tự hiện con trỏ, khóa xoay camera và chặn thao tác bắn. Người chơi lăn chuột để đọc đến cuối ngay trên trang đang mở, bấm chuột trái để thao tác và bấm nút × để đóng. Khi đóng, game trả lại điều khiển. Không cần mở Journal để đọc hết trang hoặc dùng thêm phím trong giao diện. Chi tiết cách chọn đáp án ở mục 14.

*Bằng chứng* · [Đọc giấy ở Factory](../../../Temp/FPS-QA-01a277b5-evidence/obs.txt#L65) · [Đọc giấy ở Lab](../../../Temp/FPS-QA-01a277b5-evidence/obs.txt#L566) · [Chế độ đọc](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.Reader.cs#L97) · [Nhận sự kiện chuột](../Assets/FPS/Features/UI/Runtime/UiStateStack.cs#L130)

### 10. Thỉnh thoảng bị văng game, thường khi AFK

**Điều tra riêng — chỉ đối chiếu nhật ký cũ.** Cả 5 file log người chơi ngày 12/12 đều có `NullReferenceException` ở `CampaignHUD.RefreshHintTarget()` khi khởi tạo HUD. Một file có thông báo Relay mất kết nối. Chưa có bản ghi crash hoặc thời điểm AFK khớp với sự cố được phản ánh.

**Nguyên do chưa xác định.** Dữ liệu hiện có chưa phân biệt được ứng dụng tự đóng với việc người chơi bị mất kết nối và trở về menu. Chưa đủ căn cứ gán nguyên nhân cho AFK, lỗi HUD hoặc Relay. Log này thuộc bản cũ hơn bản kiểm chứng.

**Khi mở lại điều tra.** Giữ riêng log game, log crash hệ điều hành, trạng thái tiến trình và sự kiện kết nối có cùng mốc giờ. Ghi vai trò host/client, thời gian AFK, cửa sổ còn mở hay quay về menu. Chỉ quy nguyên nhân khi có dấu vết khớp sự cố. Không có thử AFK mới trong lần rà soát này.

*Bằng chứng* · [Lỗi HUD và Relay trong Player.log](../TeamLog/Player.log#L34) · [Log người chơi khác](../TeamLog/Feedback12/Player.log#L46)

### 11. Chỉ dẫn nhiệm vụ biến mất sau 5–10 giây, phải bấm V nhiều lần

**Bản cũ — Đã tái hiện ở hai chương.** Sau khi bấm V, dấu chỉ đường hiện khoảng 8,003 giây ở cả Factory và Laboratory rồi tự ẩn. Bảng nhiệm vụ chính vẫn có thể hiện. Người chơi không cần bị đánh để dấu chỉ đường biến mất.

**Nguyên do đã xác nhận.** Mỗi lần bấm V, game đặt lại thời hạn hiển thị dấu chỉ đường thành 8 giây theo đồng hồ gameplay. Chuyển chương hoặc chuyển pha cũng có thể xóa dấu sớm hơn.

**Bản mới và tiêu chí.** Vẫn có hạn 8 giây. Bấm V để hiện, bấm lại để tắt thủ công. Nếu người chơi chưa tắt thì cập nhật theo mục tiêu và chỉ ẩn khi nhận sát thương thực sự hoặc hết mục tiêu. Kiểm tra sau 30 giây, khi đổi mục tiêu và khi bị đánh. Hiệu ứng máu hoặc rung camera mới chưa thực hiện quy tắc này.

*Bằng chứng* · [Dữ liệu khung hình](../../../Temp/FPS-QA-01a277b5-evidence/frames.csv), cột `wp`, khung 82879–86522 và 356004–359866 · [Phím V](../Assets/Resources/FPSInputActions.inputactions#L358) · [Thời hạn hiển thị](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.Navigation.cs#L47)

### 12. Camera đôi lúc không hướng đúng vào máy tính

**Thực trạng qua ảnh.** Ở máy `Emergency Power Allocation`, người chơi nhìn màn hình từ góc xiên, chữ nhỏ và tay nhân vật vẫn xuất hiện. Mục này xét việc camera có chuyển đúng tới máy đang dùng hay không. Mục 14 xét bố cục và thao tác khi đã nhìn vào máy.

**Bản mới đã xử lý trực tiếp.** Lấy đúng BodyCam, kiểm tra cả hai camera và CinemachineBrain trước khi focus, tính khoảng cách theo FOV của camera focus, lưu thông số để quay lại và hiển thị bảng đọc thay thế nếu thiếu điều kiện. Cần kiểm tra cùng hai tham chiếu xuất hiện hai lần trên một component tại [dòng 513638](../Assets/FPS/Scenes/GameScene.unity#L513638) và [513664](../Assets/FPS/Scenes/GameScene.unity#L513664). Chúng có cùng giá trị, chưa có bằng chứng đây là nguyên nhân lỗi.

**Nghiệm thu trước khi sửa thêm.** Thử máy điện ở Lab và máy lô hàng ở Factory từ hai bên, trực diện, đứng sát và mở lại liên tục. Người chơi phải đọc được chữ, không bị tay hoặc vật cản che và trở về đúng góc nhìn khi đóng. [Bài test trong repo](../Assets/Tests/CampaignRadio/Editor/CampaignTransitionDoorBlockTests.cs#L47) kiểm tra tham chiếu, chưa chứng minh bố cục khi chơi.

*Bằng chứng* · Ảnh người chơi gửi về `Emergency Power Allocation` · [Đặt nội dung lên màn hình](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.Reader.cs#L154) · [Điều kiện chuyển camera](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.Reader.cs#L216)

### 13. Nhặt súng mới nhưng lượng đạn bị giảm theo súng cũ

**Bản mới.** Đã làm mới hiển thị, animation và đồng bộ khi đổi súng trong cùng ô. Cách tính đạn vẫn giữ nguyên. Khi đổi súng ở điểm nhặt, game lấy tỷ lệ tổng đạn còn lại của súng cũ so với sức chứa tối đa, áp tỷ lệ đó cho súng mới rồi ưu tiên đổ đầy băng trước. Vì thế nếu súng cũ còn 75% tổng đạn, súng mới cũng chỉ nhận khoảng 75%. Game còn từ chối nhặt súng trùng loại đang mang.

**Quy tắc đã chốt.** Mỗi lần nhặt súng, súng nhận được trở về trạng thái ban đầu của chính loại đó, **đầy băng và đầy đạn dự trữ**. Áp dụng cả khi nhặt lại cùng loại trên giá cho phép dùng nhiều lần. Chấp nhận người chơi quay lại giá hoặc đổi qua lại để lấy đầy đạn. Giữ nguyên số lượt sử dụng vốn có của từng điểm nhặt.

**Cách kiểm tra.** Dùng bớt đạn súng A, nhặt B rồi nhặt lại A từ giá dùng nhiều lần. Mỗi lần nhặt, cả hai chỉ số đạn phải bằng mức tối đa của súng vừa nhận. Thử nhặt lại A khi đang cầm A và đã dùng bớt đạn. Chuyển ô trang bị hoặc tải checkpoint vẫn giữ số đạn tương ứng vì các thao tác đó không phải lượt nhặt.

*Bằng chứng* · [Điều kiện nhặt súng](../Assets/FPS/Features/Interaction/Runtime/PickupItem.cs#L170) · [Đổi súng trên máy chủ](../Assets/FPS/Features/Weapons/Runtime/WeaponManager.cs#L220) · [Cách quy đổi đạn](../Assets/FPS/Features/Weapons/Runtime/WeaponAmmoRules.cs#L7)

### 14. UI/UX máy tính — Khung hình, con trỏ và chọn lại đáp án

**Thực trạng qua ảnh.** Tại máy kiểm tra lô hàng ở Factory, mép trên của máy bị cắt, hướng dẫn phím nằm sát mép dưới. Hai câu hỏi có tổng cộng sáu dòng đáp án. Viền các dòng gần giống nhau nên khó biết bấm Space sẽ chọn dòng nào và câu nào đã có đáp án.

**Bản mới.** [ReaderOptionView](../Assets/FPS/Features/Missions/Runtime/ReaderOptionView.cs#L27) chuyển focus khi rê chuột và dùng màu nhấn cho dòng đang trỏ. Dòng đã chọn có chữ sáng và nhãn “Selected”. Đổi riêng từng câu đã có từ trước. Còn gợi ý W/S, Space, giữ F và Esc. Chưa xác nhận độ tương phản, đủ bốn viền hay thao tác chỉ dùng chuột.

**Hướng chốt cho màn hình câu hỏi**

- **Khung nhìn.** Lùi camera vừa đủ để thấy trọn bốn cạnh viền máy, có khoảng trống quanh viền. Giữ chữ dễ đọc, nút × và nút Xác nhận nằm trong khung. Nội dung dài cuộn riêng để người chơi vẫn thấy lựa chọn khi đối chiếu dữ liệu.
- **Chỉ dùng chuột.** Hiện con trỏ ngay khi mở. Lăn để đọc, bấm chuột trái để chọn, xác nhận hoặc đóng. Bỏ hướng dẫn W/S, Space, giữ F và Esc trong giao diện này.
- **Mỗi câu có một đáp án.** Bấm dòng khác trong cùng câu để thay đáp án ngay. Giữ nguyên các câu còn lại và vị trí cuộn. Chỉ gửi khi người chơi bấm **Xác nhận** sau khi đã chọn đủ. Nếu bị từ chối, chỉ rõ câu cần xem lại và cho sửa ngay trên trang.

| Trạng thái | Dấu hiệu cần thấy |
|---|---|
| Chưa chọn | Nền trung tính và chữ dễ đọc |
| Đang trỏ | Viền sáng và nền đổi màu ngay khi con trỏ đi vào dòng |
| Đã chọn | Nền có màu riêng, dấu ✓ và nhãn **Đã chọn** vẫn hiện khi chuột rời đi |
| Đang trỏ vào dòng đã chọn | Thêm viền sáng, giữ nguyên dấu ✓ và nhãn |

Dùng các màu tương phản từ `SelectedUiTheme`. Dấu ✓ và nhãn biểu thị lựa chọn của người chơi, không tiết lộ đáp án đúng.

**Cách kiểm tra ngay trên tình huống trong ảnh.** Chọn `AL-03 / K9` ở câu 1 và `Northbridge 02:40` ở câu 2. Rê chuột sang `AL-04 / K6` thì thấy viền sáng ở dòng này, dấu chọn vẫn ở `AL-03 / K9`. Bấm vào `AL-04 / K6` thì dấu chọn câu 1 chuyển sang dòng mới, câu 2 vẫn là `Northbridge 02:40`. Người chơi có thể đổi tiếp trước khi bấm **Xác nhận**.

*Bằng chứng* · Ảnh máy kiểm tra lô hàng do người chơi gửi ngày 15/12/2026 · [Khung camera](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.Reader.cs#L155) · [Hướng dẫn thao tác](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.Reader.cs#L364) · [Lưu riêng từng câu](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.Reader.cs#L520) · [Màu trạng thái](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.Reader.cs#L586)

## Phạm vi và cách đọc bằng chứng

- **Phiên thử** chạy trên bản sao tách biệt, save riêng, Unity Editor Play Mode chạy nền ở 640 × 480. Dùng input ảo, bảo vệ nhân vật khỏi mất máu, di chuyển đến vị trí thử, thiết lập sẵn một số mốc nhiệm vụ và tạo quái theo kịch bản. Chưa kiểm chứng multiplayer hoặc hiệu năng trên máy của người phản hồi.
- **Phiên bản** của dữ liệu thử là `b2025885`. Đã đọc lại dữ liệu theo từng khung hình cho mục 8. Các ca kiểm thử mới trong mã nguồn chưa chạy trên `52f7ce8f`. Các liên kết tới `Temp` và `TeamLog` sử dụng dữ liệu cục bộ của máy QA.
- **Số đo** lấy từ [frames.csv](../../../Temp/FPS-QA-01a277b5-evidence/frames.csv). Cột `frame` là mã khung hình, `dt` là thời lượng khung hình tính bằng giây, `remain` là thời gian còn lại trên máy chủ, `near2` và `near5` là số quái gần trong 2 m và 5 m, `force` là độ lớn vận tốc ngoài và `label` là tên lượt thử. Các lượt so sánh thời gian chuyển chương chỉ có một lần mỗi tuyến.
- **Nhật ký** nằm ở [thư mục bằng chứng cục bộ](../../../Temp/FPS-QA-01a277b5-evidence/). [Test Runner](../../../Temp/FPS-QA-01a277b5-evidence/result.xml) xác nhận phiên thu thập hoàn tất. Công cụ quan sát ban đầu đọc thành phần giao diện chưa khởi tạo nên đã đo lại việc nhặt đồ. [Unity ghi một assertion của Input System khi thoát Play Mode](../../../Temp/FPS-QA-01a277b5-evidence/test.log#L70529). Không dùng các sự kiện này để suy ra nguyên nhân văng game.

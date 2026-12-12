# MP2 · Kết quả triển khai ngày 12/12/2026

**Bản thử mới nhất là [MP2-UI](../Builds/MP2-UI/OutbreakProtocol.exe)**, protocol 19. Đã cập nhật giao diện theo phác thảo. Các lượt dưới đây chạy trên một máy, bốn tiến trình qua Relay Internet. Chưa kiểm chứng con trỏ Windows bằng thao tác trực tiếp hoặc bốn đường truyền vật lý độc lập.

[Kế hoạch](MP2-Implementation-Plan.md) · [Ma trận](MP2-Test-Matrix.md) · [Phác thảo UI](MP2-UI-Mockup.html) · [Từng lượt](MP2/Internet/runs.csv) · [Từng máy](MP2/Internet/metrics.csv) · [Đối chiếu TeamLog](MP1-2026-12-12.md)

## Kết quả bản MP2-UI

[Build Windows](MP2/Baseline/UIBuild.json) · FPS.dll SHA-256 5049DF38B1CBAC281AD3426CDFA404835C297AE9CD87A5D5DD571E614F57B17C. Build gốc không chứa bộ đo. [EditMode 15/15](MP2/Regression/UI.json) và [tên đồng đội 14/14](MP2/Regression/TagsGREEN.json) sau [hai ca đỏ](MP2/Regression/TagsRED.json). UDK 3/3, git diff --check đạt. GameScene sạch, 14 root. Không còn tiến trình QA.

| Lượt | Ba client trên host | ACK tăng tối thiểu | Kết quả |
|---|---|---|---|
| [uidtls](MP2/Internet/uidtls/p0.log) | 10,733 m | 271 | Đạt, không chụp |
| [uifast](MP2/Internet/uifast/p0.log) | 10,558–10,733 m | 289 | WSS đạt, không chụp |
| [uiview](MP2/Internet/uiview/p0.log) | 10,733–10,792 m | 271 | DTLS đạt, lưu ảnh JPEG sau khoảng đo |

Ba lượt không ghi InvalidTick. Trong [uifast p1](MP2/Internet/uifast/p1.log) dòng 58–66, QA thay đổi giá trị dropdown thật, bỏ chọn, xác nhận từ server và chọn lại. Kiểm tra trạng thái nút rồi gọi OnReadyClicked. Lệnh tranh ô cố ý gửi thẳng lên server và lệnh Start qua manager. Chưa thử click bằng chuột.

**Giới hạn và lượt không đạt.** [afterui p1](MP2/Internet/afterui/p1.log) dòng 253–261 cho thấy lúc lưu PNG 4K, một khung hình mất 1,91 giây ngay khi đang di chuyển. Lượt đó chỉ đi 4,128–6,883 m. [comparenew host](MP2/Internet/comparenew/p0.log) dòng 819–840 sau khi lưu PNG ghi đầy hàng đợi nhận, AllocationInvalid, TransportFailure và ngoại lệ trong NetworkManagerSession.OnStopCompleted. Chưa xác định quan hệ nhân quả, vẫn là rủi ro khi quá tải. Bản cũ beforeui có một InvalidTick và ảnh trống. compareold thiếu một mẫu Aim. Không dùng các lượt này làm bằng chứng đạt. Chưa chạy thử dài.

### Hình so sánh

Camera bản standalone chạy nền, chuyển tạm canvas overlay sang camera để lấy hình, không phải ảnh chụp trực tiếp Game view Editor. Ảnh lobby bị mờ bởi cách render. Không dùng để chứng minh độ nét chữ. Hai lượt trước/sau khác thứ tự join và vị trí nhân vật. Ảnh gameplay cho thấy nhãn QA thay tên đặc vụ. Các tên ở rất xa có thể khó đọc do giới hạn chiều cao đầu. Không xác nhận được đủ mọi góc cầm vật thể, thao tác chuột thật hoặc mọi trường hợp che khuất.

| Góc | Trước | Sau |
|---|---|---|
| Lobby 1080p | [Host](MP2/Views/compareold/p0-lobby.png) | [Host](MP2/Views/uiview/p0-lobby.jpg) |
| Lobby 4K | [Client](MP2/Views/compareold/p1-lobby.png) | [Client](MP2/Views/uiview/p1-lobby.jpg) |
| Gameplay 1080p | [Host](MP2/Views/compareold/p0-hold.png) | [Host](MP2/Views/uiview/p0-hold.jpg) |
| Gameplay 4K | [Client](MP2/Views/compareold/p1-hold.png) | [Hold](MP2/Views/uiview/p1-hold.jpg) · [Aim](MP2/Views/uiview/p1-aim.jpg) · [Menu](MP2/Views/uiview/p1-menu.jpg) |

## Hai lượt ngắn trên bản Candidate trước khi sửa UI

[DTLS final1](MP2/Internet/final1/p0.log) và [WSS final2](MP2/Internet/final2/p0.log) đều đạt. Sáu lần đo client đi 10,675–10,733 m trên host, ACK tăng 284 và 271. Mỗi lượt 12 yêu cầu, 10 được chấp nhận, không InvalidTick. Không có lỗi Relay hoặc session was never started trong log lọc hai lượt. 8/8 tiến trình kết thúc về menu, không còn phiên chạy nền. Không suy rộng thành kết quả 30 phút hoặc bốn ISP. Đã rút ngắn đợt cuối, chưa chạy đủ các lượt lặp của ma trận trên Candidate. UDK 3/3, diff --check đạt, GameScene sạch 14 root, không lỗi biên dịch C#.

## Mốc đo và bản thử

| Mốc | SHA-256 FPS.dll gốc trước gắn bộ đo | Kết luận |
|---|---|---|
| Demo | `3499ED59C643CAAF25ABECF08F016CC5121DCE4A1D77617AD0013BB4C3F99FD7` | [R5](MP1-Relay-2026-12-12.md) host 10,792 m, 3 client 0 m và ACK đứng |
| Core | `98A83B636CE66EB40CB29C3A0FC7503CC15FE8F2BD09D8B73975F5E2118A61F0` | core2–13, 12 phòng, 36/36 client đi 10,50–10,85 m theo host, ACK tăng ít nhất 255. 93/144 thao tác InvalidTick, 44 dòng lỗi Relay |
| Verify | `05E2A2E9C365DE30251289B52A1DE6704016798A8438FF6616B2E9C526F94528` | verify1 bị ngắt khi vào đồng thời. verify2 WSS đổi trễ và verify3 DTLS nối lại đều đi được nhưng mỗi lượt còn 11/12 InvalidTick |
| Flight | `5DB99B33CCC719DA51F485056568954E977BF2B4E7EF4B74C201A5582908B155` | [Build Windows](MP2/Baseline/FlightBuild.json), protocol 19, schema save 12 |
| Review | `8B3B1548E49AEC33847690224F26822EA77E1BE8C8D2B6F61FC5257DCE3CA42D` | Truy vấn lại thành viên. Cả 5 phòng vào được trận. Còn 3 lần InvalidTick ở review1 và review2 |
| Candidate | `932B385F293CBD0AA48B86C80BA0BAD534E4595C49F1266AA1514FB279A84915` | [Build Windows](MP2/Baseline/CandidateBuild.json), protocol 19, hai lượt ngắn có trễ vào đồng thời |

Core đối chứng DTLS 5/9/13, WSS 3/7/11. Thêm trễ DTLS 2/6/10, WSS 4/8/12. RTT trung vị theo từng lượt có thêm trễ ở p1 133–150, p2 200–234, p3 349–367 ms. Số lần gọi áp lại trạng thái trong cửa sổ đầu mỗi client tối đa 3, so với 92–93 ở r5. Không coi Core là bằng chứng cho mọi thay đổi về sau.

## Bảy lỗi người chơi báo

1. **Chỉ đi được trong một vùng nhỏ.** Trước đây hàng đợi phía host dùng chính tick đang trượt làm mốc xét gói. Trong r5, cả 621 gói đo trong khoảng mở điều khiển đều nằm ngoài khoảng xét cũ. Khách dự đoán được vài bước rồi bị kéo lại. [PlayerMovement](../Assets/FPS/Features/Characters/Player/Runtime/PlayerMovement.cs) xét tuổi theo đồng hồ mạng, đánh lại mốc hàng đợi khi mất nhịp, dừng lặp input quá hạn, phát snapshot tăng dần và đối chiếu theo ACK. PlayerHealth cùng NetworkPayloads đánh dấu thế hệ vị trí để bỏ gói từ trước lần chuyển. [RED](MP2/Movement/RED.txt) và [GREEN](MP2/Movement/GREEN.txt) cho thấy MOV-02 từ ACK 60 và 115 lần sửa về ACK 347 và 0 lần sửa. Đây là mô hình C# tuyến tính. Số đo Relay ở bảng trên là phép kiểm riêng.
2. **Mất chuột sau Leave.** Đóng các lớp menu có thể tái khóa chuột ngay trên đường rời game. UiStateStack và các nơi điều khiển con trỏ đã được sửa. [Trước](MP2/SessionExit/RED.txt) đi từ Locked qua None rồi trở lại Locked. [Sau](MP2/SessionExit/GREEN.txt) giữ None. 48/48 log Core kết thúc menu với None và visible=True. Chưa có kiểm chứng bằng chuột thật.
3. **Hàng thứ tư đè vạch.** [Kiểm tra hình học](MP2/Lobby/RED.txt) cho thấy tổng 255 trên vùng 235, chi tiết hàng 4 ở 383–401, vạch 394–395. Bốn ảnh gốc đều là gameplay. Đã sửa chiều cao hàng đầy xuống 54, tổng 231, còn 7 đơn vị đến vạch. [Đo lại](MP2/Lobby/GREEN.txt).
4. **Vật thể cầm quá lớn.** Tám gốc hiển thị trên bốn prefab nhận tỷ lệ x100 từ rig. Đã bù 0,01 tại gốc gắn, kiểm tra 16 tổ hợp. Không thay kích thước vật thể thế giới. Cần xác nhận hình lúc cầm và sau khi rời tay.
5. **Chọn trùng.** WaitingRoomManager bỏ gán mặc định, xét lựa chọn trên server, chặn trùng, cho bỏ chọn và kiểm đủ trước Ready. NetworkGameManager kiểm lần nữa trước deploy. WaitingRoomUI hiển thị các lựa chọn còn trống cùng lựa chọn của chính mình, hỗ trợ bỏ chọn, hiển thị lựa chọn server xác nhận và chặn Ready khi chưa đủ.
6. **Tên trên đầu.** SquadHUD dùng displayName theo playerId, tắt rich text, bỏ số mét, tránh chồng nhãn đứng và chiếu lên màn hình theo vị trí đầu. Dùng mốc 1,75 m nếu không tìm được xương đầu. Không kiểm tra vật cản hay điều kiện xa gần để ẩn nhãn. Giữ biểu tượng cứu đồng đội ở biên.
7. **Tư thế đồng đội.** WeaponManager gắn lại đúng animator khi thay cấu hình đầu trận và hoàn tất Equip lúc đang khóa thao tác. Trên Core, cả ba đồng đội có mẫu Hold và Aim đúng lúc trên host trong 12 lượt. Đây là trạng thái animator. Không thể kết luận mọi khung hình cúi trong video do cùng một nguyên nhân, hoặc do không thao tác.

## Cảnh báo và ranh giới kết luận

- CampaignHUD kiểm tra trạng thái trước khi lấy gợi ý, xóa dữ liệu cũ nếu chưa sẵn sàng. SurvivalProjectile giữ giá trị khởi tạo tới khi biến mạng đã gắn vào đối tượng. Log lọc Core không còn NullReferenceException hay NetworkVariable is written. Điều này chỉ áp dụng cho đường đã chạy.
- [verify2](MP2/Internet/verify2/p0.log) dòng 813–853 cho thấy thời điểm của mẫu đầu vào cũ 10–11 tick khi host nhận nhiều thao tác. Chỉ ghép lại số lệnh với tick chưa đủ. Flight tách khóa tra mẫu và ước lượng thời điểm thao tác bằng trung điểm hai đồng hồ NGO. Giữ giới hạn thời gian phía server. [Kiểm tra trước](MP2/Movement/EstimateRED.txt) và [sau](MP2/Movement/EstimateGREEN.txt). Đây là ước lượng, cần thử thêm đường bất đối xứng.
- [verify1 p1](MP2/Internet/verify1/p1.log) dòng 52–56 báo vào phòng thành công rồi TransportShutdown. GameObjectsNetcodeNetworkHandler.StopAsync trong gói MPS cục bộ dòng 109–118 ghi cảnh báo khi m_CurrentSession rỗng và xóa tham chiếu trước khi dừng. Cảnh báo có thể xảy ra khi dừng hai lần. Riêng log này chưa chứng minh ai khởi phát lần dừng đầu. [flight7 p3](MP2/Internet/flight7/p3.log) dòng 52–59 đã ghi được cả hai stack. Tại 12:41:35.306 UTC, chính máy p3 ghi lobbyN=4. [Host](MP2/Internet/flight7/p0.log) dòng 74 vẫn ghi peers=4 và lobbyN=4 lúc 12:41:35.753. Lúc 12:41:35.951, NetworkModule.OnSessionChanged gọi ResetAsync trực tiếp khi IsMember=false. Đây là kiểm tra ID cục bộ trong bản danh sách MPS trên máy khách, độc lập với bốn hàng lobby của game. Không có bằng chứng nhóm gốc gặp đúng lỗi phụ này. Sau 24 ms, nhánh LeaveSessionBestEffortAsync gọi dừng lần hai. Cảnh báo ở lần hai là hậu quả. Nguyên nhân khiến danh sách cục bộ thiếu thành viên chưa được chứng minh ở cấp dịch vụ Unity.
- [NetworkModule.cs](../Packages/com.unity.services.multiplayer/Runtime/Multiplayer/Modules/Network/NetworkModule.cs) trong gói nhúng MPS 2.2.4 yêu cầu xác nhận lại qua RefreshAsync một lần, không xử lý lặp callback trong lúc xác nhận. Nếu mất tư cách thành viên hoặc xác nhận thất bại vẫn đóng mạng. [Trước](MP2/Lobby/MembershipRED.txt) và [sau](MP2/Lobby/MembershipGREEN.txt). Cần rà lại khi cập nhật gói Unity. Trong [review1 p1](MP2/Internet/review1/p1.log) dòng 56, stack RefreshAsync đi từ OnSessionChanged. Cũng máy này xác nhận bỏ chọn dòng 59, vào trận dòng 234 và về menu dòng 348.
- [review1 host](MP2/Internet/review1/p0.log) dòng 780–787 cho thấy ba yêu cầu cùng được xử lý tại tick 3369, gồm hai timestamp 3373 và 3379. Mẫu tiếp theo nhảy lên 3389, maxFrame 0,2406 s dòng 811. NGO NetworkManager.cs xử lý hàng đợi tại EarlyUpdate dòng 364, đến PreUpdate dòng 414 mới cập nhật đồng hồ bằng unscaledDeltaTime. Bản Candidate tính thời điểm nhận trên host với đúng phần thời gian còn thiếu nếu đang trong EarlyUpdate. [Trước](MP2/Movement/ReceiveRED.txt) và [sau](MP2/Movement/ReceiveGREEN.txt) dựa trên tình huống dựng lại từ thời lượng khung lớn nhất, không phải bản ghi chính xác delta của từng RPC.
- [verify3 p2](MP2/Internet/verify3/p2.log) dòng 355 và 506–516 ghi timeout, Reconnecting và ID 2 → 4, samePlayer=True. Kiểm ACK trên host sau khi vào lại. Mô phỏng làm mất gói ở driver cũ, không ngắt đường truyền vật lý.
- Trong [verify2 p2](MP2/Internet/verify2/p2.log) dòng 398–402 lỗi Relay xuất hiện khi host đóng phòng. Flight gửi thông báo kết thúc trước khi ngắt những máy còn lại, dùng cùng cách với đường đóng cửa sổ. Không tắt log lỗi.

## Quy tắc và hồ sơ

Dùng UDK, kiểm tra trước khi sửa, thao tác nền, Editor hiện có, Save Gate và lưu kết quả ngoài Assets. Không bật Play Mode, không đưa cửa sổ lên trước. [RED lần đầu](MP2/Regression/RED.json), [RED mở rộng](MP2/Regression/RED2.json), [Verify 12/15](MP2/Regression/Verify.json), [Review 12/15](MP2/Regression/Review.json), [kiểm tra replay 2/2](MP2/Regression/Timing.json), [TechBatch2 69/69](MP2/Regression/FlightTech.json). Ba ca đỏ của Verify đã đạt trên MP2-UI. Không thay kiểm tra thành đạt giả. Nhật ký MP2 nằm trong thư mục bị Git bỏ qua, cần giữ bản sao khi chia sẻ báo cáo.

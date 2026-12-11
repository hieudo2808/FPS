# FB-02 — Rà soát kết nối Relay — 10/12/2026

Chưa có Player.log của tester; mọi kết luận về nguyên nhân trên máy tester là suy luận từ code. Áp dụng: AGENTS.md (máy chủ quyết định trạng thái; báo cáo tiếng Việt, ghi nguồn).

## Thông báo tester thấy đến từ đâu

- Câu "Failed to establish connection with the Relay server." là log của Unity Transport, không phải UI của game. [CODE Library/PackageCache/com.unity.transport@0c07c94c2861/Runtime/Layers/RelayLayer.cs:454]
- Nó chỉ xuất hiện khi kết nối nền tới máy chủ Relay (UDP/DTLS) hỏng liên tục quá thời gian kết nối tối đa. Lúc đó allocation và join code đã xin được; gói tin không tới được Relay. Biến thể ở dòng 385 ("server didn't answer any BIND message") là trường hợp gửi được nhưng không nhận phản hồi.
- Thông báo hiện trên màn hình nhiều khả năng do bản build Development hiện console lỗi. [SUY LUẬN]

## Hiện trạng code

| Yêu cầu FB-02 | Hiện trạng | Nguồn |
|---|---|---|
| Khởi tạo Services, Authentication | Có; lỗi báo "Online services could not be initialized." | [CODE NetworkGameManager.cs:221-256] |
| Relay allocation, join code | Qua Multiplayer Services Sessions `WithRelayNetwork()`; giao thức mặc định trên Windows là DTLS (UDP). Không có dự phòng WSS (TCP 443) | [CODE NetworkGameManager.cs:305; Packages/com.unity.services.multiplayer/Runtime/Relay/RelayProtocol.cs] |
| Cấu hình transport | MainMenu: ConnectTimeout 1000 ms × 60 lần, Heartbeat 500 ms, DisconnectTimeout 30 s, `UseWebSockets` tắt | [SCENE MainMenu.unity:8756-8764] |
| Timeout | Tạo/vào phòng có timeout 20 s | [CODE NetworkHardeningConfig.asset:15] |
| Dọn session khi thất bại | Có: `FailOperationAsync` → `CleanupTransportAsync` rời session và tắt NetworkManager | [CODE NetworkGameManager.cs:1456-1473, 1494] |
| Thử lại | Chỉ thủ công: nút bật lại sau lỗi; không tự thử lại | [CODE LobbyUI.cs:115-119] |
| Thông báo dễ hiểu | Vào phòng thất bại vì bất kỳ lý do gì đều báo "The join code is invalid or the session is unavailable."; tạo phòng thất bại báo "Could not start the host session." Không phân biệt lỗi mạng với sai mã | [CODE NetworkGameManager.cs:333-336, 387-391] |
| Relay hỏng giữa chừng | Không ai nghe `NetworkManager.OnTransportFailure`. NGO tự Shutdown; phía host không có callback ngắt kết nối cho chính mình, nên game không đưa người chơi về menu hay báo lỗi | [CODE NetworkGameManager.cs (không có OnTransportFailure); NetworkConnectionManager.cs:709-726] |

## Đánh giá

1. Nguyên nhân khả dĩ nhất: mạng của tester chặn hoặc làm rớt UDP (wifi trường/công ty, một số nhà mạng, VPN, tường lửa lần đầu chạy). [SUY LUẬN; cần Player.log và hoàn cảnh mạng để xác nhận]
2. Dù nguyên nhân gì, game xử lý kém: báo sai lý do khi vào phòng, và không xử lý khi Relay rớt giữa chừng (dễ bị kẹt, giống "văng" với người chơi).

## Đề xuất sửa (chờ duyệt)

1. Nghe `OnTransportFailure`: dọn session, về menu, báo "Lost connection to the relay server. Check your internet or firewall, then try again."
2. Phân loại lỗi vào phòng: sai mã/phòng không còn (SessionException) khác với lỗi mạng/Relay/timeout.
3. Dự phòng WSS: khi DTLS thất bại lúc tạo hoặc vào phòng, tự thử lại một lần bằng WSS (TCP 443), bật `UseWebSockets` cho transport tương ứng. Cần kiểm host DTLS + client WSS chung một phòng trước khi kết luận.
4. Ghi log rõ giao thức, vùng Relay, mã lỗi vào Player.log để lần sau đọc được nguyên nhân.

Kiểm chứng cần có: host + client thật (build peer), giả lập chặn UDP cho client để thấy dự phòng WSS và thông báo mới.

## Đã triển khai (cả 4 đề xuất, người dùng duyệt 10/12)

1. **Relay rớt giữa chừng.** Nghe `NetworkManager.OnTransportFailure`. Đang tạo/vào phòng hoặc đang tự kết nối lại thì để luồng đó xử lý; còn lại đợi một khung hình (NGO tự Shutdown ngay sau callback), rồi: client đang trong trận thì tự kết nối lại như cũ; còn lại dọn session, về menu, báo "Could not reach the relay server. Check your internet or firewall, then try again." [CODE NetworkGameManager.Relay.cs `HandleTransportFailure`; DisconnectNoticeCopy.cs]
2. **Phân loại lỗi vào phòng.** Sai mã/phòng không còn, phòng đầy, gửi quá nhiều lần, lỗi Relay/mạng, lỗi khác: mỗi loại một câu. Trước đây mọi lỗi đều báo "join code is invalid". [CODE RelayConnectionPolicy.cs `Classify`, `Message`]
3. **Dự phòng WSS.** Tạo/vào phòng bằng giao thức đã nhớ (mặc định DTLS). Nếu không tới được Relay thì dọn, thử lại một lần bằng WSS (bật `UseWebSockets`), thành công thì nhớ WSS cho các lần sau (PlayerPrefs `RelayProtocol`). Host chờ trạng thái Relay `Established` tối đa 10 s trước khi coi là tạo phòng xong. Transport bỏ cuộc sau 10 s thay vì 60 s (`MaxConnectAttempts` = 10 với timeout 1000 ms). Timeout thao tác tăng 20 → 35 s để đủ chỗ cho lần thử thứ hai. Kết nối lại dùng giao thức đang dùng; một lần hủy do transport dừng giờ được tính là một lần thử hỏng chứ không kết thúc vòng kết nối lại. [CODE NetworkGameManager.cs `StartHostGameAsync`, `JoinGameAsync`, `ReconnectAsync`; NetworkHardeningConfig.asset]
4. **Log.** Mỗi lần kết nối ghi giao thức; mỗi lỗi ghi thao tác, giao thức, mã `SessionError` hoặc loại exception; khi bind xong ghi giao thức và mã session. Vùng Relay không ghi được vì SDK không công khai. [CODE NetworkGameManager.Relay.cs `LogSessionFailure`, `RememberRelayProtocol`]

Kiểm chứng: biên dịch sạch; EditMode RelayConnectionPolicyTests 20/20, SessionExitPolicyTests 31/31, CampaignSessionRecoveryTests 17/17, MatchLoadingTests 9/9; scene không bẩn.

Chưa kiểm (cần build peer, host + client thật): DTLS→WSS khi chặn UDP; host DTLS và client WSS chung phòng (Relay cho mỗi peer chọn giao thức riêng theo tài liệu SDK `NetworkOptions.RelayProtocol`, chưa thử thực tế); thông báo khi Relay rớt giữa trận.

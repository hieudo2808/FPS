# Triển khai feedback 2 và 4

Thực hiện trên working tree của main, HEAD cdf24b81. Dùng lại ảnh, font, theme và mẫu vật phẩm hiện có. Hai mockup đã được duyệt độc lập trước khi tích hợp UGUI. [Loading](74-mockup-loading-2026-11-28.html) · [Ngắm lựu đạn](74-mockup-ngam-luu-dan-2026-11-28.html) · [Giao kết bố cục](74-giao-ket-mockup-ngam-luu-dan-2026-11-28.md)

## Mục 2 · Loading từ Deploy sang cảnh trực thăng

- Deploy kiểm Ready và catalog, vẽ overlay trước khi tải, rồi kiểm lại Ready ngay trước lệnh tải. Trạng thái từ chối quay về phòng chờ và khôi phục hành động theo Ready. Client theo sự kiện NGO cho lượt tải GameScene. Overlay cục bộ sống qua đổi scene và chuyển sang Waiting for squad… khi tải xong nhưng trận chưa sẵn sàng. Camera trực thăng báo bàn giao từ LateUpdate ngay khi chạy. [CODE Assets/FPS/Features/Networking/Runtime/NetworkGameManager.cs:502] [CODE Assets/FPS/Features/UI/Runtime/WaitingRoomUI.cs:298] [CODE Assets/FPS/Features/Missions/Runtime/HelicopterInsertionRappel.cs:117]
- Overlay giữ nguyên ảnh hành lang từ Canvas/Background, dùng một dòng trạng thái và nhịp mờ nhẹ ở dấu ba chấm. [SCENE] MainMenu có sprite ExperimentFacilityMenu trên Canvas/Background. [CODE Assets/FPS/Features/UI/Runtime/MatchLoadingScreen.cs:35]

## Mục 4 · Ném và hiệu ứng

- G rút lựu đạn để ngắm. Fire ném, Aim hoặc G cất. Dùng binding thật, giữ chặn nút Fire/Aim đến khi nhả để súng không bắn hoặc ADS do thao tác vừa dùng. Đổi sang loại đã hết bị từ chối trong lúc đang cầm ngắm. Cung bay và dấu va cục bộ lấy chung điểm thả, vận tốc, cấu hình physics và lọc vật chắn với đường ném. Server xác thực đang cầm ngắm, đồng bộ trạng thái/model, tạo quả ở khung thả và trừ kho. [CODE Assets/FPS/Features/Weapons/Runtime/WeaponInputHandler.cs:16] [CODE Assets/FPS/Features/Input/Runtime/InputManager.cs:264] [CODE Assets/FPS/Features/Survival/Runtime/SurvivalInventory.cs:136] [CODE Assets/FPS/Features/Survival/Runtime/GrenadeAimGuide.cs:53]
- Frag giữ 4 m và giảm damage theo khoảng cách, làm lớn cú nổ ngắn và dùng phản ứng trúng chung. Fire bùng ở điểm va, tìm mặt sàn tối đa 2 m bên dưới cùng phía va, rồi tạo vùng riêng 4 m trong 6 s. Ở phần giao nhau, mỗi mục tiêu nhận tối đa một lần damage mỗi nhịp 0,5 s. Fire vẫn gây 12 damage lên địch hoặc 4 lên người chơi mỗi nhịp. [CODE Assets/FPS/Features/Survival/Runtime/SurvivalProjectile.cs:117] [CODE Assets/FPS/Features/Survival/Runtime/SurvivalFireZone.cs:25] [CODE Assets/FPS/Features/Survival/Runtime/SurvivalEffects.cs:134]
- Protocol chuyển từ 15 lên 16 vì trạng thái đồng bộ mới. Host và client cần chạy cùng build. Schema checkpoint giữ giá trị cũ. [CODE Assets/FPS/Features/Networking/Runtime/NetworkSessionContracts.cs:9]

## Kết quả kiểm thử

| Job Unity | Phạm vi | Kết quả thực tế |
|---|---|---|
| 1d243022 | FPS.Tests EditMode | Test run completed: 120/120 passed. |
| 1d9b3168 | GrenadeFireHostTests PlayMode | Test run completed: 2/2 passed. Rút/hủy không tiêu hao, xác nhận chỉ spawn và trừ một quả ở khung thả. Hai điểm cháy cách 5 m gây sát thương đúng, tường chặn và vùng giao nhau không cộng damage. |
| c545fb1a | MatchLoadingHostTests PlayMode | Test run completed: 1/1 passed. Thử từ chối khi chưa Ready và bàn giao Insertion từ luồng Deploy thật trên loopback host. |
| 940e1229 | Deploy co-op, Editor host + Development client | Test run completed: 1/1 passed. Cả hai máy đi qua LoadingScene → WaitingForSquad → Hidden. |
| 3a629bd1 | Deploy và lựu đạn co-op, Editor host + Development client | Test run completed: 1/1 passed. Hai máy thấy đồng đội cầm Frag. Máy client ném, số lượng Frag về 2 từ 3 đồng nhất trên cả hai máy. |
| 3e4627d9 | Deploy solo, thử chụp Game view nền | Test run completed: 1/1 passed. ScreenCapture không xuất PNG trong Play Unfocused. |
| ceb80836 | EditMode toàn editor gồm package | 762 qua, 6 lỗi và 5 skip. Sáu lỗi thuộc UnitySkills. Năm lỗi router xảy ra lúc REST trả COMPILING, một lỗi budget tài liệu skill 8277/8192 byte. |

Log PlayMode của lần Deploy solo: Ready rejection stayed in Lobby. Overlay opened frame 27, scene load began frame 28, and the Insertion camera took over on frame 439. Log client co-op ghi LoadingScene lúc 26,5 s, WaitingForSquad lúc 29,0 s, Hidden lúc 29,9 s. Build Development thành công, 0 lỗi, 25 cảnh báo. Các job chạy nền, đọc trạng thái Canvas và camera. UI 1080p/4K và âm thanh vẫn cần ca xác minh có kết xuất.

Log co-op Grenade: Host and remote held Frag visible on the other peer; remote throw consumes exactly one on both peers. Fixture dùng request gameplay rồi kiểm model nằm trên tay và số lượng đồng bộ. Ca này chưa thay cho kiểm phím vật lý, bố cục cung ngắm hay clip hiệu ứng.

Ảnh trước thay đổi tại 1080p và 4K có trong đợt HUD Review ngày 26/11. Ca người chơi báo hụt chưa có vị trí đích, loại quả hoặc replay nên chưa xác định được nguyên nhân của chính cú cũ. Có kiểm thử quỹ đạo ở vật chắn đầu tiên, bỏ collider người ném và trigger. Cần tiếp tục đo điểm va trên mục tiêu di chuyển, xem độ rõ của Frag/Fire, và thu Game view sau thay đổi ở 1080p/4K. [Ảnh trước thay đổi](UIUX/HudReview-2026-11-26/)

Skill đã đọc và áp dụng gồm unity-skills (Save Gate, kiểm qua REST, chạy test theo job), unity-mcp-ui-layout (duyệt độc lập hai mockup, UGUI, kiểm thêm khung 4:3), game-ui-ux (UI theo trạng thái trận và binding), fps-shooter (phân biệt điểm va, sát thương server và tín hiệu hiển thị), game-feel (đặt cú bùng tại va chạm), audio-design (âm thanh tại nguồn và giữ bước nghe trong trận), code-review-and-quality (review thứ tự cập nhật, hành vi đổi sang loại hết và độc lập RNG của particle).

## Ảnh rà soát và chỉnh gốc cung ngắm

- Sửa tư thế cầm để quả Frag có mặt trong góc nhìn thứ nhất. Sau khi cập nhật tay, lấy tâm thấy được của model lựu đạn qua camera tay súng làm đầu nét. Nối đoạn gần tay vào cung dự kiến của camera chính. Điểm va vẫn lấy từ mô phỏng. [CODE Assets/FPS/Features/Survival/Runtime/GrenadeThrowAnimation.cs:26] [CODE Assets/FPS/Features/Survival/Runtime/GrenadeAimGuide.cs:49]
- Dùng hàng trạng thái cầm lựu đạn cho hai thao tác Throw/Cancel. Kiểm được nhãn LMB/RMB trong hình. Một số góc ngắm vẫn thấy phần tay và quả cầm đi qua vùng hotbar. [Ảnh ngắm 1080p](Review-Loading-Grenade/grenade-1080p.png) · [GIF ngắm](Review-Loading-Grenade/grenade-aim-preview.gif)
- Loading hợp mục tiêu báo chuyển cảnh. Nền hành lang consistent với menu, trạng thái dễ đọc ở góc dưới trái. Ở ảnh kiểm, sửa harness để Canvas dùng lớp chụp riêng; dải tối biến mất. [Loading 1080p](Review-Loading-Grenade/loading-1080p.png) · [Loading 4K](Review-Loading-Grenade/loading-4k.png) · [Waiting for squad](Review-Loading-Grenade/waiting-for-squad-1080p.png)
- PlayMode job 525b0027 đạt 1/1 và xuất các ảnh trên bằng camera và Canvas runtime kết xuất vào RenderTexture. Trạng thái Waiting for squad được gọi riêng để chụp bố cục. GIF ghép 12 khung hình ngắm Frag khi điều chỉnh góc nhìn trong Factory. Đây là ảnh kết xuất nền từ runtime. Chưa có clip animation thả quả hay Game view tương tác.

### Đối chiếu animation và điểm rơi Frag

PlayMode job 8d9db5f3 đạt 1/1. Ghi lại 29 khung hình runtime của Clove trong Factory, từ cầm súng đến giữ Frag, vung tay, thả projectile và lấy lại súng. Dự đoán va đầu và vị trí nổ server cùng làm tròn tới (-124.61, 0.00, -116.45), trên WorldBase_Continuous. Đây là một cú ném đứng yên. Đoạn nối gần tay phụ thuộc camera tay súng. Tọa độ projectile do điểm thả phía server quyết định. Skill unity-animation áp dụng đối chiếu lớp Animator với mốc gameplay. Skill unity-skills áp dụng Save Gate và chạy Play Unfocused cho ảnh RenderTexture. [GIF](Review-Loading-Grenade/frag-cam-ngam-nem.gif) · [Log điểm chạm](Review-Loading-Grenade/frag-release-verification.txt)

### Cập nhật cung từ tay giơ ném

Cung cũ ở hai phần trên đã được thay. Đầu cung bây giờ dùng tọa độ thả chung với mô phỏng server. Tay và quả ở tư thế ngắm được căn vào hình chiếu điểm đó qua camera tay súng. Khi xác nhận ném, hướng được khóa. Cung giữ nguyên trong nhịp vung tay và tắt khi quả rời tay. Các đoạn đầu lấy mẫu dày hơn theo độ phóng của phối cảnh. [CODE Assets/FPS/Features/Survival/Runtime/GrenadeAimGuide.cs:50] [CODE Assets/FPS/Features/Survival/Runtime/GrenadeThrowAnimation.cs:110]

PlayMode 056d39f8 đạt 1/1. Chụp sau LateUpdate để loại khung hình trùng giả giữa mẫu trên tay và quả đã spawn. Log Frag đứng yên tiếp tục khớp tới hai chữ số thập phân. GIF mới thử Clove/Frag tại một góc trong Factory. Fire dùng chung quỹ đạo nên nhận cùng sửa đổi; hình Fire và các góc ngắm sát vật chưa được ghi trong lượt này. [GIF cung mới](Review-Loading-Grenade/frag-vong-cung-tu-tay.gif) · [1080p](Review-Loading-Grenade/grenade-release-arc-1080p.png) · [4K](Review-Loading-Grenade/grenade-release-arc-4k.png)

Chỉnh tiếp theo phản hồi về tay phải. Giữ nguyên tư thế sẵn sàng và lấy đà của clip. Chỉ pha vung tay ra trước mới căn tay phải vào điểm thả. Trong khung ngắm Clove, tay trái hiện phía trước và tay phải giữ quả ngoài khung. PlayMode b57b9fe2 đạt 1/1 và điểm nổ khớp chấm dự kiến đến hai chữ số thập phân ở cú Frag đã ghi. [CODE Assets/FPS/Features/Survival/Runtime/GrenadeThrowAnimation.cs:109] [GIF tư thế mới](Review-Loading-Grenade/frag-tay-phai-giu-sau.gif)

### Cung trắng mờ và góc ngẩng cao

Đổi cung sang trắng alpha 48%, nét 2 đơn vị tham chiếu, chấm alpha 55% và bỏ viền đậm. Chiếu phần đoạn cung cắt qua mặt phẳng gần để không bỏ mất một đoạn còn nhìn thấy khi ngẩng lên. Chấm va giữ điều kiện điểm đến nằm trong khung hình. [CODE Assets/FPS/Features/Survival/Runtime/GrenadeAimGuide.cs:26]

PlayMode af32e3ab đạt 1/1. Ba cú Frag đứng yên trong Factory ở góc nhìn cúi 7°, ngẩng 60° và ngẩng 87° đều khớp điểm va server trong khoảng 1 cm theo độ phân giải log. Gần thẳng đứng, quỹ đạo rơi trở lại dưới điểm thả. Hình 1080p/4K lấy từ Unity offscreen. [Ngẩng 60°](Review-Loading-Grenade/faint-arc-up-60.png) · [Ngẩng 87°](Review-Loading-Grenade/faint-arc-up-87.png) · [Log](Review-Loading-Grenade/sky-throw-verification.txt)

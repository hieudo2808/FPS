# Mục 7 · Nghiên cứu phản hồi khi người chơi bị đánh

**Ngày 29/11/2026 · codebase hiện tại tại `cdf24b81`.** Quyết định phạm vi đã chốt trong hội thoại là phản ứng trúng đòn ngắn phải có ở cả Solo và Multiplayer. Dấu HUD chỉ hướng chỉ bật trong Solo.

## Kết luận ngắn

Mục 7 gồm hai lớp khác nhau.

1. **Phản ứng khi mất máu** áp dụng cho cả hai chế độ. Người chơi cần nhận ra cú đánh ngay cả khi đang 100 HP và damage nhỏ. Lớp này nên gồm hurt flash hoặc vignette ngắn, camera kick rất nhẹ và âm thanh đau đã có.
2. **Dấu chỉ hướng** chỉ áp dụng cho Solo theo quyết định mới. Multiplayer giữ phản ứng trúng đòn và âm thanh nhưng ẩn các mũi tên hướng để người chơi phải đọc đồng đội, âm thanh và tình huống.

## Những gì project đã có

### Damage đến đúng người nhận

Server giảm HP trong `PlayerHealth.ApplyDamage`. Nếu damage có `sourcePosition`, server gọi `DirectionalDamageClientRpc` với `CreateOwnerRpcParams`, tức chỉ client sở hữu người bị đánh nhận vị trí nguồn. Đây là điểm nối đúng cho cả host và client. [CODE Assets/FPS/Features/Characters/Player/Runtime/PlayerHealth.cs:276] [CODE Assets/FPS/Features/Characters/Player/Runtime/PlayerHealth.cs:321] [CODE Assets/FPS/Features/Characters/Player/Runtime/PlayerHealth.cs:522]

Đòn melee zombie thường truyền `transform.position` trong `DamageInfo`. Tank và Infector cũng truyền vị trí của chính chúng. Damage infection không truyền nguồn vị trí, nên không nên hiển thị mũi tên hướng cho tick infection. [CODE Assets/FPS/Features/Characters/Enemies/Runtime/EnemyAI.cs:1170] [CODE Assets/FPS/Features/Characters/Enemies/Runtime/SpecialInfected/SI_Tank.cs:372] [CODE Assets/FPS/Features/Characters/Enemies/Runtime/SpecialInfected/SI_Infector.cs:246] [CODE Assets/FPS/Features/Characters/Player/Runtime/PlayerHealth.cs:274]

### HUD chỉ hướng đang hoạt động

`HUDManager` subscribe `PlayerHealth.DirectionalDamageReceived`. It giữ tối đa bốn cue, gộp hai nguồn cách nhau không quá 30 độ và lưu mỗi cue trong một giây. Góc được tính lại theo `Camera.main` mỗi frame, nên sau khi người chơi quay camera, dấu sẽ đổi vị trí theo hướng nhìn mới. Mũi tên được đặt trên vòng bán kính 128 UI unit. [CODE Assets/FPS/Features/UI/Runtime/HUDManager.cs:537] [CODE Assets/FPS/Features/UI/Runtime/HUDManager.cs:1208] [CODE Assets/FPS/Features/UI/Runtime/HUDManager.cs:1223] [CODE Assets/FPS/Features/UI/Runtime/HUDManager.cs:1239]

Prefab HUD hiện tạo bốn `DirectionalDamage` ở cùng điểm neo trung tâm. Texture dùng `FPSSample/DamageIndicator`, màu danger. [CODE Assets/FPS/Features/UI/Editor/TacticalUiWorkshop.cs:914]

Hiện tại HUD chưa kiểm tra Solo trước khi bật cue. Vì vậy sau thay đổi cần thêm điều kiện ở `HUDManager` hoặc một property đọc từ session state. Không dùng `InsertionPartySize` như điều kiện duy nhất trong lúc trận đang chạy nếu có reconnect. Điều kiện nên phản ánh session hiện hành và chỉ được tính trên client local. `NetworkMatchStateManager.IsSoloSession` đã có logic kiểm tra host chỉ có một client và insertion party size bằng 1, nhưng method đang private. [CODE Assets/FPS/Features/Networking/Runtime/NetworkMatchStateManager.cs:323] [CODE Assets/FPS/Features/Networking/Runtime/NetworkMatchStateManager.cs:326]

### Âm thanh đau đã có

`PlayerAudio` theo dõi `HealthChangedEvent`, bỏ qua lần khởi tạo, hồi máu và damage dưới 3 HP, rồi phát voice hurt với cooldown 0,8 giây. Local player dùng âm thanh 2D, đồng đội nghe âm thanh 3D. Test hiện có xác nhận damage 10 không phát lặp trong cooldown và damage chí mạng nhường chỗ cho downed/death. Đây là phản ứng dùng được ở cả Solo và Multiplayer. [CODE Assets/FPS/Features/Characters/Player/Runtime/PlayerAudio.cs:131] [CODE Assets/Tests/Audio/PlayMode/GameAudioPlayTests.cs:54]

### Camera và animation có nền tảng sẵn

`MouseMovement` có `SetCosmeticRecoil`, camera head bob và `RenderRotation`, nên có thể thêm kick thị giác mà không ghi vào pitch/yaw gameplay và không làm lệch network input. `RecoilController` đã dùng đúng mô hình này cho recoil. [CODE Assets/FPS/Features/Characters/Player/Runtime/MouseMovement.cs:364] [CODE Assets/FPS/Features/Weapons/Runtime/RecoilController.cs:47]

`PlayerLifePresenter` có PlayableGraph cho Downed/Dead và chỉ áp animation thân người thứ ba. Khi player còn Alive, không có hurt clip hoặc hit-react state. Animation mới nếu cần phải là one-shot ngắn và không thay đổi life state. `PlayerLifeAnimationSet` hiện chỉ có downed fall, death clips và headshot variants. [CODE Assets/FPS/Features/Characters/Player/Runtime/PlayerLifePresenter.cs:151] [CODE Assets/FPS/Features/Characters/Player/Runtime/PlayerLifeAnimationSet.cs:20]

## Diễn giải đúng yêu cầu gameplay

| Kênh | Solo | Multiplayer |
| --- | --- | --- |
| Hurt flash hoặc vignette ngắn | Có | Có |
| Camera kick nhẹ, chỉ ở camera local | Có | Có |
| Âm thanh hurt | Có | Có |
| Hurt animation khi còn Alive | Có nếu prefab có clip phù hợp | Có nếu prefab có clip phù hợp |
| Mũi tên chỉ hướng trước/sau/trái/phải | Có | Không |

“Animation” ở đây là phản ứng của người chơi bị đánh, không phải animation attack của zombie. Cần tránh làm camera shake trên server hoặc transform thân người. Chỉ sửa camera local và các lớp presentation. [INFERENCE]

## Ca cần kiểm chứng trước khi chỉnh độ mạnh

### Solo

- Từ 100 HP, nhận một cú melee nhẹ từ trước, sau, trái và phải. Xác nhận HP đổi cùng frame gameplay, hurt voice, flash/kick và mũi tên đúng hướng.
- Quay camera 90 hoặc 180 độ trong một giây cue còn tồn tại. Mũi tên phải đổi theo camera, không đổi theo vị trí người chơi.
- Đứng đầy máu để tách feedback damage khỏi low-health vignette. Cú nhẹ không được chờ đến khi HP thấp.
- Nhận hai cú trong 0,2 giây. Feedback nên cộng hoặc giữ thời lượng ngắn, không làm rung kéo dài. Voice vẫn theo cooldown hiện có.
- Nhận damage infection không có `sourcePosition`. Không tạo directional cue giả.

### Multiplayer

- Host bị đánh bởi zombie. Host thấy hurt flash/kick/voice, không thấy directional cue. Client đồng đội không thấy phản ứng damage của host trên HUD của mình.
- Client bị đánh bởi zombie. Client thấy hurt flash/kick/voice, không thấy directional cue. Host không hiện phản ứng local của client.
- Hai người bị đánh gần nhau. Mỗi máy chỉ phản ứng với `DirectionalDamageClientRpc` và `HealthChangedEvent` của player owner tương ứng.
- Một người rời hoặc reconnect. Không giữ cue, flash hoặc camera state cũ trên actor mới. `CombatFeedbackReset` phải dọn toàn bộ presentation. [CODE Assets/FPS/Features/Characters/Player/Runtime/PlayerHealth.cs:479]

## Phương án triển khai đề xuất

1. Thêm một event local-only dành cho damage thực sự áp dụng, chứa amount, source position nếu có và damage type. `HealthChangedEvent` hiện đủ cho audio nhưng không phân biệt damage từ melee với infection và không đưa source vào cùng callback. Giữ `DirectionalDamageReceived` cho Solo HUD.
2. Cho `PlayerHealth` gửi event owner-only sau khi tính `actualDamage`, tránh flash khi damage bị chặn bởi pause, protection, downed rules hoặc giá trị không hợp lệ. Chỉ owner chạy visual reaction.
3. Thêm component presentation nhỏ gắn trên player hoặc mở rộng `MouseMovement`. Dùng trauma/kick riêng, decays theo `Time.unscaledDeltaTime`, không sửa `xRotation`, `yRotation`, transform gameplay hoặc NetworkTransform. Initial tuning nên rất nhẹ, ví dụ 0,5–1,5 độ pitch/yaw và 60–100 ms, sau đó playtest. Đây là giá trị khởi đầu, không phải yêu cầu người chơi.
4. Thêm hurt flash vào overlay đã có `CombatFeedback`, dùng màu danger với alpha thấp trong khoảng 80–120 ms. Không dùng low-health vignette làm tín hiệu duy nhất. Dọn flash khi menu, downed, death, respawn hoặc `CombatFeedbackReset`.
5. Giữ `PlayerAudio` làm kênh voice hurt. Không phát thêm voice từ event mới để tránh âm thanh trùng. Nếu cần phân tầng damage, truyền amount vào `PlayerAudio` sau lượt kiểm thử, không thay cooldown hiện tại ngay.
6. Expose `IsSoloSession` qua một property read-only hoặc một helper session service được HUD đọc. HUD chỉ bật `directionalDamageIndicators` khi local session là solo. Khi multiplayer chuyển vào, clear các cue đang hiển thị ngay.
7. Nếu assets không có clip hurt Alive phù hợp, dùng flash + kick + voice trước. Không tự tạo clip hoặc đổi Animator Controller khi chưa có asset và mockup được duyệt. `PlayerLifePresenter` chỉ nên nhận thêm clip sau khi kiểm tra prefab và animation set thực tế.

## Tiêu chí nghiệm thu

- Solo full HP nhận melee nhẹ vẫn thấy ít nhất hai kênh trong ba kênh flash, kick, voice trong 120 ms đầu.
- Multiplayer full HP nhận cùng cú đánh vẫn thấy flash/kick/voice nhưng không thấy directional cue.
- Solo cue trước/sau/trái/phải đúng và cập nhật theo camera trong thời gian cue còn tồn tại.
- Host và client chỉ thấy feedback của player local. Không có HUD damage cross-player.
- Infection damage không tạo hướng giả. Damage có nguồn melee/explosion vẫn giữ source và chỉ hiển thị hướng trong Solo.
- Feedback tự tắt, không khóa input, không làm lệch aim hoặc NetworkTransform.
- `CombatFeedbackReset`, chết, downed, respawn và chuyển cảnh dọn flash, kick và cue.
- Kiểm thử audio hiện có tiếp tục đạt. Thêm PlayMode fixture cho local feedback và solo/multiplayer directional visibility.

## Skill và bằng chứng

- `game-feel` dùng để tách feedback thành các kênh ngắn, decay về trạng thái nghỉ và tránh shake gameplay transform.
- `game-ui-ux` dùng để giữ HUD event-driven, cue owner-local và kiểm tra safe visibility theo state.
- `unity-animation` dùng để phân biệt hurt one-shot với life-state PlayableGraph và chỉ thêm trigger khi có clip/Animator state thật.
- `audio-design` dùng để giữ voice hurt ở bus/kênh hiện có, không nhân đôi âm thanh.
- `unity-csharp-scripting` dùng cho event lifecycle, cache camera và cleanup khi disable/destroy.
- `unity-skills` và `debugging-and-error-recovery` sẽ được dùng ở lượt triển khai để Save Gate, chạy host/client và ghi log thực tế.

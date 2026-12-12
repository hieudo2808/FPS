# Zombie bị ghim tại điểm spawn: nguyên nhân làm `CaptureThreatCuesSolo` chập chờn

Ngày: 2026-12-11. Phạm vi: test PlayMode `FPS.Tests.AudioVisualCapture.CaptureThreatCuesSolo`
(`Assets/Tests/Audio/PlayMode/AudioVisualCapture.EdgeCues.cs`) và clip `Enemy_HitFlinch.anim`.

## Kết luận

- **Lỗi nằm ở gameplay, không nằm ở test.** Mọi kẻ địch dùng clip `Enemy_HitFlinch.anim` (zombie thường, Tank,
  Infector, Screamer, Copzombie…) bị Animator kéo về đúng vị trí và hướng lúc spawn ở **mỗi frame**. Trong trận thật,
  zombie đứng yên tại chỗ xuất hiện. Cảnh báo hướng sau lưng (A2) không bật vì zombie không hề tiến lại gần.
- Nguyên nhân không phải là chọn mục tiêu, aggro, `AttackSlotManager`, NavMesh hay khoảng cách spawn so với `ChaseRange`.
- Cách sửa (đã được người dùng duyệt): bỏ các curve vị trí/xoay của **root** khỏi `Enemy_HitFlinch.anim`. Đây là 1 asset,
  không sửa code và không sửa test.

## Bằng chứng

### 1. Mọi điều kiện của AI đều đúng, nhưng thân zombie không tiến lên (probe tạm, đã xóa)

Host đứng ở (-125.00, 0.08, -137.00) trên NavMesh (lệch y -0.03 m). Zombie spawn ở 7.5 m phía sau:

- trạng thái `Chase`/`Moving`, mục tiêu là `BrimstonePlayer(Clone)`;
- đã có lượt tấn công (`turn=True`) và điểm vòng `pt=5` cách người chơi 2 m;
- `hasPath=True`, `PathComplete`, `isStopped=False`, `agent.velocity = 5 m/s`;
- đường đi là một đoạn thẳng có 2 góc, `NavMesh.Raycast` tới đích không bị chặn, không có `NavMeshObstacle` hay agent khác.

Dù vậy, khoảng cách phẳng dao động 6.9–7.5 m trong suốt 8 giây. Theo dõi từng frame cho thấy:

```
f3663 pre=(-125.00, 0.05, -144.46) upd=(-125.00, 0.05, -144.43) end=(-125.00, 0.05, -144.50)
f3664 pre=(-125.00, 0.05, -144.50) upd=(-125.00, 0.05, -144.44) end=(-125.00, 0.05, -144.50)
```

Sau `Update`, agent đẩy thân lên khoảng 6 cm. Trước cuối frame, transform bị ghi đè về đúng (-125.00, 0.05, -144.50),
tức điểm spawn cách host 7.5 m. Bước ghi đè này nằm trong khâu Animator (sau `Update`, trước `LateUpdate`).

### 2. Tắt Animator thì zombie lao tới, bật lại thì bị kéo về spawn

| Thời điểm | Khoảng cách phẳng | Trạng thái | Cue |
|---|---|---|---|
| Animator bật (trước khi sửa) | 7.4–7.5 m | Chase/Moving | 0 |
| Tắt Animator + 0.2 s … 0.8 s | 6.39 → 5.36 → 4.35 → 3.32 → 2.60 m | Chase | 1 |
| + 1.0 s | 2.48 m | Attack | 1 |
| Bật lại Animator | **7.50 m** (về điểm spawn ngay lập tức) | Attack → Chase | 0 |

### 3. Asset gây lỗi

`Enemy_HitFlinch.anim` có `m_EulerCurves` và `m_PositionCurves` với `path: ''`, tức chính GameObject gốc mang Animator:

```
flinch binding path='' Transform.localEulerAnglesRaw.x/y/z
flinch binding path='' Transform.m_LocalPosition.x/y/z
```

Trên cả 7 prefab kẻ địch đã kiểm tra, Animator và `NavMeshAgent` nằm cùng một GameObject gốc. Vì clip có mặt trong controller,
Animator luôn bind vị trí/xoay của root. Mọi state đều bật Write Defaults (`m_WriteDefaultValues: 1`), nên state nào không
animate root sẽ ghi lại giá trị mặc định chụp lúc `Animator.Rebind()` (trong `EnemyAI.OnEnable`), tức vị trí và hướng lúc spawn.
Hệ quả là `SmoothLookAtMovementOrTarget` cũng bị vô hiệu: zombie không quay mặt được.

Clip này có trong 6 controller: `ZombieHumanoid`, `ZombieAnim`, `copzombie_l_actisdato`, `InfectorAnim`, `Screamer`,
`TankAnimatorController`.

Nguồn gốc: commit `c5766b3f` (2026-12-10, "Refactor presentation, UI, animation, and tooling into Unity Editor assets").
Commit này thay `EnemyHitReactionPresenter` (xoay từng xương trong `LateUpdate`) bằng trigger `HitFlinch` cộng clip
authored trên root.

### 4. Vì sao test lúc đạt lúc trượt

`ScanThreats` (`HUDManager.ThreatCues.cs`) tính tốc độ áp sát từ khoảng cách tại các lần quét cách nhau 0.2 s. Do zombie bị
kéo về mỗi frame, khoảng cách đo được rung ngẫu nhiên 6.9–7.5 m. Thỉnh thoảng hai lần quét liên tiếp chênh ≥ 0.1 m
(≥ 0.5 m/s = `MinClosingSpeed`) và một cue lóe lên một lần quét. Có lần thì 15 s trôi qua mà không lần nào khớp, nên test hết
giờ. Điều này khớp với log cũ: zombie "Moving" nhưng vẫn ở 7.0–7.6 m sau 1.2 s, và lỗi xảy ra với cả code HUD cũ lẫn mới.

## Thay đổi

- `Assets/FPS/Features/Characters/Content/Enemies/Enemy_HitFlinch.anim`: `m_EulerCurves: []`, `m_PositionCurves: []`,
  `genericBindings: []`, `m_HasGenericRootTransform: 0`. Giữ `m_StopTime: 0.25` để thời lượng state Flinch không đổi.
- Không sửa code runtime và không sửa test.
- Đánh đổi: cú giật cả thân khi trúng đạn (lùi 6 cm, ngửa 10°) tạm mất. Máu (`HitBloodVfx`) và âm thanh vẫn còn.
  Muốn có lại flinch thì phải author trên xương (vd. clip humanoid cho cột sống) hoặc trên một child hiển thị, không đặt trên root.

## Kiểm chứng

Sau khi sửa, probe tạm cho thấy với Animator **bật**: 7.43 → 7.04 → 6.32 → 5.31 → 4.26 → 3.30 → 2.54 m trong 1.2 s,
chuyển sang Attack ở 2.48 m, và cue bật từ t = 0.4 s. Bật/tắt Animator không còn kéo zombie về spawn.

### `CaptureThreatCuesSolo`: 3 lần liên tiếp đều đạt (1080p và 4K)

| Lần | Job | Kết quả | Cue lúc chụp crowd (1080p / 4K) | Khoảng cách zombie lúc chụp crowd |
|---|---|---|---|---|
| 1 | `aefbf8ea` | 1/1 passed | 1 / 1 | 2.5 (Attacking), 3.6, 4.2, 7.0 m |
| 2 | `fd9890d6` | 1/1 passed | 1 / 1 | 2.5 (Attacking), 3.7, 4.2, 7.0 m |
| 3 | `57983e53` | 1/1 passed | 1 / 1 | 2.5 (Attacking), 3.6–3.7, 4.1–4.2, 7.0 m |

So với trước khi sửa (log ngày 2026-12-11 21:26): cue = 0, cả 4 zombie vẫn "Moving" ở 7.0–7.6 m.

Ảnh đã kiểm tra bằng mắt: `one-behind-1920x1080` và `one-behind-3840x2160` của cả 3 lần đều có cung trắng kèm vệt mờ ở
mép dưới giữa màn hình (hướng sau lưng). Ảnh và log từng lần được lưu bền ở `Reports/2026-12-11-threat-cue-verify/run1..run3/`
(thư mục con của `Reports/` nằm trong `.gitignore`). Log probe sau khi sửa nằm ở `probe-after-fix.log.txt`.

Ghi chú khi xem ảnh:
- Ở ảnh `crowd-behind-left`, zombie bên trái đứng ở 7.0 m. Nó đang xếp hàng ở vòng chờ (`AttackSlotManager.PlanWaitPosition`,
  bán kính 7.5 m với `WaitIndex % 3 == 2`), không áp sát, nên đúng là không có cue bên trái. Ảnh chỉ có cue phía sau.
  Tên ảnh "behind-left" vì vậy hơi gây hiểu nhầm. Đây là hành vi xếp hàng có chủ đích, không phải lỗi.
- Cung trắng phía sau nằm chồng lên hàng ô lựu đạn/vật phẩm (Frag/Fire/Medkit/Antidote). Đó là vấn đề bố cục HUD, nằm ngoài
  phạm vi lần sửa này.
- Không có cặp ảnh trước/sau "sạch": bộ ảnh cũ trong `Reports/SA-A2-2026-12-09/` (21:11) là từ một lần chạy tình cờ bắt được
  cue nhấp nháy, và dùng HUD kiểu cũ. Vì vậy so sánh trước/sau dựa trên số liệu log ở trên.

## Quy tắc đã áp dụng (AGENTS.md)

- Thay đổi hành vi gameplay đã được người dùng duyệt trước khi sửa ("Strip root curves").
- Được phép vào Play Mode trước khi chạy test. Chạy qua Unity-Skills REST 127.0.0.1:8090.
- Save Gate: `GameScene` sạch (`isDirty=false`) trước mỗi lần chạy. Không có thao tác nào sửa scene.
- Ưu tiên authoring: sửa asset clip, không thêm code.
- Ảnh trong `Reports/SA-A2-2026-12-09/` đã được sao lưu trước khi chạy và khôi phục sau khi chạy (md5 trùng khớp). Log
  `Reports/Audio-2026-11-14/CaptureThreatCuesSolo.txt` cũng được trả về bản cũ.
- File probe tạm (`AudioVisualCapture.ThreatProbe.cs`, `.meta` và log của nó) đã bị xóa.

## Chưa làm / rủi ro còn lại

- **Chưa chạy host + client (co-op).** Thay đổi ảnh hưởng mọi kẻ địch trên server. Client nhận vị trí qua
  `NetworkTransform`, nên lẽ ra cũng được sửa, nhưng chưa có bằng chứng chạy thực tế.
- Chưa playtest tay xem zombie, Tank và special di chuyển/tấn công thế nào khi đã thật sự áp sát được. Trước đây chúng
  bị ghim nên độ khó thực tế của các màn có thể đổi đáng kể.
- Chưa có test chặn tái phát (vd. EditMode test: không clip nào trong controller kẻ địch được bind transform root).

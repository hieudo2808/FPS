# 74 — Recoil: sửa số liệu và đổi hướng ngang theo native (2026-12-01)

Task dev-kit: `recoil-native-yaw` · Nhánh: `udk/recoil-native-yaw` (tách từ `main` tại `f0ac7c6b`) · Spec: `openspec/changes/recoil-native-yaw/`

**Skill đã đọc:**

- `fps-shooter`. Quy tắc áp dụng: recoil phải học được và viên đầu chính xác; hồi recoil không kéo ngược tâm ngắm của người chơi (giữ nguyên `RecoilController`); server giữ quyền quyết định (client và server cùng chạy `WeaponStability.Fire`).
- `universal-dev-kit`. Quy trình Full: spec → duyệt (mã 335F45) → code → verify.

## 1. Nguồn dữ liệu

- `tools/verify_bundle.py` → PASS (234 hash, 161 package, 210 liên kết Template) `[DATA]`.
- Bundle tự nhận độ trung thực là "tái dựng tĩnh một phần". Chỉ phần nội suy, bước RNG và helper đổi hướng ngang có chứng cứ assembly (`evidence/native/native-findings.md`).

## 2. Thay đổi số liệu

| Súng                 | Trường                                                            | Trước                  | Sau                        | Nguồn                                                                              |
| -------------------- | ----------------------------------------------------------------- | ---------------------- | -------------------------- | ---------------------------------------------------------------------------------- |
| Vandal               | `sprintRecoilMultiplier`                                          | (1.8, 1.0)             | (1.8, **1.5**)             | `YawRecoil.StabilityStateMultipliers[1] = 1.5`, kế thừa từ template `Gun` `[DATA]` |
| Classic              | `sprintRecoilMultiplier`                                          | (1, 1)                 | (**1.5, 1.5**)             | Pitch/Yaw `[1] = 1.5` từ template `Gun` `[DATA]`                                   |
| Warden               | `pitchEnvelope` (key 1–4)                                         | 0.6 / 1.5 / 2.5 / 3.75 | **0.45 / 0.9 / 1.8 / 3.2** | `ExternalCurve = Curve_BR_PitchRecoil`; native ưu tiên curve ngoài `[DATA]`        |
| Odin                 | `jumpRecoilMultiplier` (mới)                                      | —                      | (**1.4, 1.4**)             | Pitch/Yaw `[2] = 1.4` `[DATA]`                                                     |
| Vandal, Odin, Warden | `yawSwitchRunningMultiplier` / `yawSwitchJumpingMultiplier` (mới) | —                      | **1.5 / 1.5**              | `YawSwitchStabilityMultipliers[1], [2]` `[DATA]`                                   |

Các asset được sửa qua Unity-Skills (`scriptableobject_import_json`), không sửa tay YAML. Warden được chép đủ 14 key của curve ngoài, giữ nguyên kiểu nội suy và tangent.

## 3. Thay đổi thuật toán `[CODE Assets/FPS/Features/Weapons/Runtime/WeaponStability.cs]`

- Thêm hàm thuần `WeaponStability.YawSwitchStep` theo native:
  - Không lấy mẫu khi đang chuyển hướng.
  - Nếu `sample <= chance` thì đổi hướng và đặt chance = 0.
  - Nếu không đổi, cộng `base × hệ số trạng thái`, nhưng chỉ khi index cũ (đã trừ phần hồi) ≥ `protectedShots`.
- Thêm trường `yawSwitchChance` vào struct mạng (`NetworkSerialize`, `Equals`).
- Khi hồi một phần, chance giảm theo cùng tỉ lệ hồi; khi hồi hết thì reset về 0 `[INFERENCE]`.
- Trạng thái di chuyển là một enum duy nhất: không chạm đất → Jumping, đang sprint → Running, còn lại → Walking. Enum này chọn cả hệ số recoil lẫn hệ số đổi hướng.
- Giữ RNG băm có seed hiện tại, không dùng LCG native: seed native chưa biết, còn hàm băm thì tất định giữa host và client.
- Các chỗ dùng suy luận đều ghi `[INFERENCE]` trong code: cộng chance ngay lập tức, không cộng khi đang chuyển hướng, chance giảm theo hồi.

## 4. Kết quả kiểm chứng (log thật)

| Check                                      | Kết quả                                                                                                                                                                                                                                                                                                   |
| ------------------------------------------ | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `recoil-compile`                           | `compile: OK`                                                                                                                                                                                                                                                                                             |
| `compile`                                  | `compiled`                                                                                                                                                                                                                                                                                                |
| `edit-mode` (`RecoilYawSwitchTests`)       | `Test run completed: 11/11 passed.`                                                                                                                                                                                                                                                                       |
| `integration` (`RecoilNetworkReplayTests`) | `Test run completed: 2/2 passed.` Prediction của client trùng trạng thái server sau mỗi lần reconcile, kể cả khi snapshot từ server đến trễ 3 viên, qua 25 viên.                                                                                                                                          |
| `play-mode` (`RecoilHostPlayTests`)        | `Test run completed: 1/1 passed.` (71 s). Host trong GameScene: báo ready, Factory chuyển sang Exploring, rồi bắn 10 viên Vandal qua `Weapon.FireBullet`. Camera ngẩng lên, server index ≥ 9, prediction = server, không có lỗi log liên quan recoil. Sau khi chạy, scene là MainMenu và `isDirty=false`. |
| `unchanged` (thuộc task `puzzle-hold-fix`) | **Fail**: điểm so sánh của task đó được chụp trước commit `f0ac7c6b`. Đã báo cho chat đó; không liên quan thay đổi này.                                                                                                                                                                                   |

Ghi chú Save Gate: `scene_save` của Unity-Skills ghi lại `MainMenu.unity` với kiểu xuống dòng LF. `git diff` trống, nên tôi chỉ stage lại để Git khớp với HEAD; nội dung scene không đổi.

Quá trình viết test PlayMode lộ ra hai điều kiện của luồng thật:

- Brimstone chỉ có Vandal sau khi primary được áp dụng.
- Server từ chối bắn (`MatchBlocked`) cho tới khi trận ở trạng thái `Playing`.

Test đã đi theo đúng luồng ready → Exploring như `MatchLoadingHostTests`.

## 5. Chưa kiểm chứng

- **Playtest host + client thật** (check thủ công `recoil-host-client-playtest`): cần người chơi thử spray Vandal, Warden và Odin khi đứng, chạy và nhảy, trong vai client kết nối tới host. Bản build peer hiện có không tự bắn được, nên phần này không tự động hóa được.
- Độ khớp với game gốc theo từng viên: bundle không có trace gameplay.

## 6. Ngoài phạm vi (đề xuất, chưa làm)

- Chế độ bắn phụ: burst của Classic, airburst của Bucky, tốc bắn khi zoom của Odin.
- Phân bố spread theo `ErrorPowers`, decay rate, camera pop min/max, `InstabilityDeductionPerShot`.
- Dọn đường recoil cũ không còn dùng (`shots[]`, `GetShot`, `Fire(RecoilPattern)`).

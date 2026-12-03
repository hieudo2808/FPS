# Import âm thanh Tank từ bộ WAV được cung cấp

## Import

Đã đưa 97 WAV từ `E:/tank/` vào thư mục âm thanh Tank trong Unity và giữ cây thư mục của bộ nguồn. Cả 97 file là PCM mono 16-bit, 44,1 kHz. Kết quả SHA-256 của từng file trong project trùng với file nguồn. [Thư mục âm thanh Tank](E:/Unity/Project/FPS/Assets/FPS/Features/Audio/Content/Enemies/Special/Tank)

| Hành động | Trường trên `SI_Tank` | WAV đã gắn |
| --- | --- | --- |
| Bắt đầu vung tay | `heavySwingSound` | `tank_attack_06.wav` |
| Bắt đầu đập đất | `slamSound` | `tank_attack_05.wav` |
| Gầm khi bị choáng | `roarSound` | `tank_yell_01.wav` |

[SCENE] Ba tham chiếu được gán trên prefab nhân vật Tank. [Tank.prefab](E:/Unity/Project/FPS/Assets/FPS/Features/Characters/Content/Enemies/Tanker/Prefabs/Tank.prefab:4629)

[CODE] Hai tiếng tấn công chạy ở thời điểm bắt đầu chiêu. Client dùng ba trường âm thanh khi nhận hành động tương ứng. [Bắt đầu chiêu](E:/Unity/Project/FPS/Assets/FPS/Features/Characters/Enemies/Runtime/SpecialInfected/SI_Tank.cs:418) · [Phát trên client](E:/Unity/Project/FPS/Assets/FPS/Features/Characters/Enemies/Runtime/SpecialInfected/SI_Tank.cs:736)

## Kiểm tra trong Editor

```text
Editor import result: 97 succeeded, 0 failed
SHA-256: all 97 imported WAV files match their source files
AssetDatabase: found 97 WAV files imported as AudioClips
Saved Tank prefab: 3 expected direct AudioClip dependencies
MainMenu: isDirty = false
```

[SCENE] Unity đọc lại đủ ba clip từ danh sách phụ thuộc trực tiếp của prefab đã lưu. GUID trả về từ AssetDatabase khớp với từng trường trong diff. Save Gate đã lưu scene đang mở và project assets trong Edit Mode. Chưa chạy playtest để nghe âm thanh trong trận trên host và client.

## Skill áp dụng

- `audio-design` và `fps-shooter` dùng hành động hiện có để đặt tiếng ở đầu đòn và lúc choáng.
- `unity-skills`, `unity-asset`, `unity-prefab` và `unity-scene` dùng API để import theo lô, gán `assetReferencePath`, kiểm tra prefab đã lưu và xác nhận scene sạch.
- Universal Dev Kit dùng Fast Track đã duyệt và kiểm tra số lượng `AudioClip` từ AssetDatabase.

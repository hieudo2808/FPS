# Đồng bộ main với Unity 6000.0.40f1

Đã cập nhật nhánh `main` trên máy từ `4ebac43f` đến `702da8cc` bằng fast-forward. GitHub khai báo Unity `6000.5.6f1`. Editor cài trên máy là `6000.0.40f1`. Các chỉnh sửa đã theo dõi trước khi đồng bộ nằm trong stash `0fb77f73`, được giữ tại `refs/fps-backups/pre-sync-main-702da8cc`. Các tệp chưa theo dõi vẫn ở workspace.

## Tương thích

- [CODE Packages/manifest.json:7] Dùng phiên bản NUnit, Unity Test Framework, uGUI và Multiplayer Center phù hợp với Editor trên máy. Bỏ ba module tích hợp mà bản này thiếu. Giữ Post Processing 3.5.4 từ upstream và dùng lockfile do Unity Package Manager sinh.
- [CODE Assets/FPS/Features/AI/Runtime/AttackSlotManager.cs:216] Chuyển các lời gọi Entity ID và overload tìm đối tượng sang API của Unity 6.0. Giữ `GameplayClock` và hành vi tạm dừng đồng bộ từ upstream.
- Dùng lại 21 asset đã kiểm chứng, ở các đường dẫn có blob upstream giống trước lần cập nhật. Tái đóng gói năm asset có nội dung mới gồm ba NavMesh, `CompoundGround` và `GameScene/LightingData` từ serialized format 23 sang 22. Kiểm tra cùng sơ đồ trường và thứ tự trường, giữ nguyên ID đối tượng, từng byte payload và bảng tham chiếu ngoài từ upstream.

## Kiểm chứng

- Unity `6000.0.40f1` phân giải package và biên dịch thành công. Lượt kiểm tra sau chuyển đổi tải được 26/26 asset, gồm 22 NavMesh có tam giác, ba LightingData và một TerrainData.
- [SCENE] Mở thành công cả ba scene trong Build Settings. Log ghi `Factory rig present, lighting=True, maps=5, probes=4115` và `PASS assets and authored build scenes`. Cả ba scene có `isDirty=false`; tiến trình batch thoát mã 0. [Log Unity](<C:/Users/trinh/.codex/visualizations/2026/12/07/01a251c8-ce11-7272-827e-bba3b0018467/main-unity-6000-0/probe-2.log>)

## Quy tắc áp dụng

- **Universal Dev Kit và Ponytail** — Đọc quy trình, giới hạn bản vá vào những điểm khác phiên bản và giữ bản sao Git của các chỉnh sửa cũ. Hook Universal Dev Kit chưa chạy trong app.
- **Unity Skills và Unity C# Scripting** — Dùng API của Editor đích, xác nhận trạng thái scene và chạy Save Gate trước khi đóng Editor. Dùng Save Gate của upstream khi kiểm tra các scene đã tạo.

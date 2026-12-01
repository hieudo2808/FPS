# Nâng thanh ngăn trang bị — 24/11/2026

Người dùng yêu cầu nâng riêng thanh ngang để tách khỏi đỉnh số đạn `15`. Phạm vi sửa là `CombatRail` thuộc `WeaponPanel` (uGUI), giữ nguyên hình dạng và bề dày đã duyệt.

[CODE Assets/FPS/Features/UI/Runtime/HUDManager.cs:344] Mục tiêu: tọa độ local Y từ 232 xuống 216 theo hệ tọa độ từ trên xuống, tức nâng 16 đơn vị Canvas tại 1920×1080; số đạn và các hàng nội dung giữ vị trí. Neo và CanvasScaler vốn có tiếp tục áp dụng cho 4K.

[SCENE] Unity-Skills xác nhận `GameScene`, Edit Mode, `isDirty=false` trước thử nghiệm. Đã gọi `Save Authored Scenes` (bao gồm SaveAssets).

Skill áp dụng: `unity-mcp-ui-layout` — sửa đúng một widget trong bố cục đã duyệt; `game-ui-ux` — giữ neo và kiểm tra nhiều độ phân giải; `unity-skills`/`unity-test` — lưu scene authored và chụp Game View qua fixture hiện có. Codebase Memory không có bản ghi hàm mới; đọc trực tiếp tệp chủ sở hữu đã được khoanh vùng.

[PLAYTEST screenshot] Đã xem ảnh Game View trước/sau tại 1920×1080 và 3840×2160, thêm 1440×1080 sau sửa. Thanh có khoảng hở rõ phía trên `15`, vẫn nằm dưới các phím dùng đồ. Không đổi chữ, số, icon hoặc chiều dày thanh. Ảnh cắt trực tiếp từ Game View để giao người dùng: `64-thanh-ngan-da-nang.png`.

```text
2af7364b — trước sửa: 1/1 passed.
892bf097 — sau sửa: FPS.Tests.CampaignWaypointPlayModeTests.VerifyFactoryWaypointAfterFix
1/1 passed; kiểm tra các độ phân giải, đổi súng, đồ cạn, dùng thuốc và các trường hợp waypoint.
```

`git diff --check` đạt trong tệp sửa. Chỉ đổi tọa độ local của `CombatRail` từ 232 → 216. Không thêm test cho một tọa độ; dùng fixture Play Mode đã có để xác nhận bố cục thật.

[PLAYTEST] Bài trước sửa `2af7364b`: 1/1 passed, đã đối chiếu ảnh 1080p/4K. Bài sau sửa `a2ad087f` bị Unity ngắt do yêu cầu biên dịch script trong lúc Play Mode (Editor.log có ScriptCompilation ngay sau Insertion); chưa có ảnh sau sửa ở lượt này. Đã mở lại GameScene và chạy lại fixture, không sửa gameplay để xử lý việc ngắt bài.

[BUILD] Bản Development cập nhật thành công ngày 24/11: `Succeeded`, errors=0, warnings=22, seconds=173 (build-result.txt). Unity đã tự xử lý bake ánh sáng trước khi đóng gói; request HTTP chờ build từng quá hạn nhưng tác vụ trong Editor tiếp tục và đã hoàn tất.

[SCENE] Đã gọi Save Authored Scenes sau test và sau build. Kết thúc ở GameScene, Edit Mode, không biên dịch, `isDirty=false`. Các ảnh kiểm tra tạm đã dọn; giữ ảnh cắt giao người dùng và log. Chỉnh sửa đã được kiểm tra trong Game View, không suy diễn từ một mockup đã sửa ảnh.

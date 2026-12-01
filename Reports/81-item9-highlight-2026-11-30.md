# Mục 9 — highlight vật phẩm ở gần

## Kết quả

- Vật phẩm có SurvivalPickupPresentation tự kiểm tra khoảng cách tới camera người chơi cục bộ. Bán kính mặc định là 4 m. Không có marker dẫn đường, mũi tên, biểu tượng HUD hoặc thêm mục vào phím V.
- Khi ở gần nhưng chưa nằm dưới tâm ngắm, shell outline dùng màu vàng ngà và độ rộng 0,009 world unit.
- Khi ray tương tác chọn đúng vật, shell chuyển sang màu cam sáng và độ rộng 0,014 world unit. Prompt tương tác hiện theo logic cũ, ví dụ [F] MEDKIT +1.
- Shader outline đã có stencil mask để màu chỉ nằm ở silhouette ngoài của vật. MaterialPropertyBlock giữ màu và độ rộng ở runtime, không sửa material dùng chung.
- Vật bị ẩn, hết lượt, ngoài bán kính hoặc đã claim sẽ tắt outline. InteractionManager dọn lựa chọn khi disable và khi network despawn.

## Ảnh Game View thật

Ảnh được chụp từ Unity Game View của host solo ở Factory. Test chạy với PlayUnfocused và lưu cả 1080p lẫn 4K. Khung so sánh đặt ba vùng cắt từ ảnh 4K cạnh nhau. [PLAYTEST screenshot](item9-factory-outline-game-view.jpg)

- Trước khi bật highlight [1920×1080](JournalGuidance-2026-11-28/item9-before-1920x1080.png) · [3840×2160](JournalGuidance-2026-11-28/item9-before-3840x2160.png) [PLAYTEST screenshot]
- Ở gần, nhìn lệch vật [1920×1080](JournalGuidance-2026-11-28/item9-nearby-1920x1080.png) · [3840×2160](JournalGuidance-2026-11-28/item9-nearby-3840x2160.png) [PLAYTEST screenshot]
- Ngắm đúng vật, prompt hiện [1920×1080](JournalGuidance-2026-11-28/item9-aimed-1920x1080.png) · [3840×2160](JournalGuidance-2026-11-28/item9-aimed-3840x2160.png) [PLAYTEST screenshot]

## Nghiệm thu đã chạy

- CaptureNearbyPickupOutlineWithoutFocus chạy thành công 1/1. Unity Test Runner job 6861dd36 trả về “Test run completed: 1/1 passed.” [Log Play Mode](JournalGuidance-2026-11-28/CaptureNearbyPickupOutlineWithoutFocus.log)
- Test kiểm tra chuỗi trạng thái Hidden → Nearby → Aimed, tắt khi ra ngoài bán kính, và tắt sau khi server claim supply. [CODE Assets/Tests/Interaction/PlayMode/JournalGuidanceAcceptanceTests.cs]
- Scene runtime có 72/108 CampaignSupply đã có presentation. Loose PickupItem trong phiên chụp là 0/0, nên phạm vi ảnh xác nhận là supply trong chapter Factory. [PLAYTEST screenshot/log]
- Unity compilation thành công, không có error. Shader FPS/Survival/InteractionOutline không có lỗi. [CODE Assets/FPS/Features/Survival/Content/Materials/SurvivalOutline.shader]

## Skills và quy tắc đã áp dụng

- Đã đọc game-feel và dùng phản hồi phân tầng, trạng thái gần nhẹ hơn trạng thái đang ngắm.
- Đã đọc unity-skills, unity-csharp-scripting và unity-shader. Game View chạy nền với PlayUnfocused, không mở hoặc focus cửa sổ mới.
- Đã chạy Save Gate Tools/FPS/UI/Save Authored Scenes trước và sau test. Scene tạm hiện tại sạch và không dirty. [SCENE]

## Phần chưa xác nhận

- Chưa có ca multiplayer hai máy cho outline supply. Logic presentation chạy cục bộ theo camera owner, còn claim và ẩn supply vẫn đi qua trạng thái server hiện có.
- Bốn prefab đồ rời Survival đã có presentation. Không có PickupItem rời được spawn trong phiên chụp ở Factory, nên kết quả thực tế của nhóm này chưa được xác nhận.
- Runtime tự tạo presentation cho các CampaignSupply và CampaignSupplyOption thiếu component, nên acceptance cuối cùng xác nhận 108/108 CampaignSupply và 1/1 option có shell outline. Các PickupItem rời vẫn giữ component của prefab nếu được spawn.


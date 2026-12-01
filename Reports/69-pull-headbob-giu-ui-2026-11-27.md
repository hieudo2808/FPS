# Pull nhánh headbob và campaign EN, giữ giao diện hiện tại

Ngày 27/11/2026. Người dùng yêu cầu pull feat/headbob-and-en-mission-standardization và giữ giao diện đang chỉnh trên máy. Main local đã fast-forward từ 37f54d2045dce70f1ae5f519542f94de2f8514e3 tới cdf24b81a102f6b8b55592f54d1a3ab517bad2e4. Các chỉnh sửa giao diện và phần xử lý tích hợp tiếp tục nằm trong working tree.

## Phần tích hợp

- Giữ tracker và điều hướng hiện tại, reader dạng giấy/terminal, vị trí prompt, giao diện Files và Missions, theme và icon đã thay trên máy. File CampaignHUD.Navigation.cs khớp nguyên bản trước pull theo kiểm tra byte.
- Ghép formatter từ nhánh vào đúng đường render mới. Body reader và sheet bật rich text. Hồ sơ có KEY DATA cùng FULL RECORD, màu lấy từ theme và có điều chỉnh khi trên nền giấy. Tránh chạy formatter hai lần trên cùng bản ghi.
- Giữ mốc hint mới 25/45/75 ở cả hàm chọn cấp và phần chuẩn bị ba nội dung. Format hint khi chuẩn bị nội dung để tránh chạy regex mỗi frame.
- Giữ kiểu viết tên chapter của UI hiện tại và cập nhật kỳ vọng trong test nội dung mới tương ứng.
- Lấy nội dung campaign EN của nhánh, giữ 100/100 tham chiếu asset hiện tại, gồm 25 icon đã được đổi. Đối chiếu 332 thuộc tính gameplay xác nhận ID, chapter, liên kết, đáp án, điều kiện nhận/dùng, auto-discovery và cấu hình trigger/cooldown khớp. Radio dùng phần biên tập của nhánh mới, từ 166 còn 132 cue.
- Lấy head bob của camera và tay súng, đồng thời sửa EyeDrop trong PlayerLifePresenter để phần hạ do bob không bị tính thành phần hạ khi gục. Điều này tránh lấy sai camera rest khi tính vị trí ADS. [CODE Assets/FPS/Features/Characters/Player/Runtime/PlayerLifePresenter.cs:552]

Đã xử lý 7 file conflict được ghi trong báo cáo 68. Git xác nhận không còn đường dẫn unmerged. Không tạo commit gộp các thay đổi UI đang làm của người dùng.

## Kiểm tra đã chạy

Unity 6000.5.6f1 biên dịch thành công, kiểm Console cuối phiên có 0 lỗi. Chạy Unity Test Runner ở EditMode qua Unity-Skills.

| Nhóm | Job | Kết quả thực |
|---|---|---|
| FirstPersonHeadBobTests | 67fbe5fa | 5/5 passed |
| CampaignStep2ContentTests | d93a778e | 4/4 passed |
| CampaignRadioTests | 44ee066d | 4/4 passed |
| InteractionPresentationTests | 8b0484de | 19/19 passed |
| WaypointProjectionTests | 87d5ca51 | 6/6 passed |
| Tổng | | **38/38 passed** |

```text
Test run completed: 5/5 passed.
Test run completed: 4/4 passed.
Test run completed: 4/4 passed.
Test run completed: 19/19 passed.
Test run completed: 6/6 passed.
debug_check_compilation: isCompiling=false, isUpdating=false
debug_get_errors: count=0
scene_get_loaded: MainMenu, isDirty=false, rootCount=8
```

[SCENE] Đầu phiên MainMenu có thay đổi chưa lưu. Save Gate đã lưu scene và AssetDatabase trước tích hợp và quanh các lượt test. Cuối phiên chỉ MainMenu được mở, isDirty=false, ngoài Play Mode. Toàn bộ thao tác chạy nền.

So SHA-256 trước/sau của **835 đường dẫn tracked đang sửa nằm ngoài phạm vi tích hợp** cho kết quả không thay đổi. Diff whitespace và kiểm tra unmerged đều đạt.

## Trạng thái theo từng mục feedback sau pull

| Mục | Đã có sau pull | Phần còn lại |
|---|---|---|
| 1. UI, font, nút | Giữ giao diện người dùng đang sửa. | Chưa có bản sửa chuyên biệt từ nhánh cho lỗi font/nút; còn nghiệm thu phần UI đang làm. |
| 2. Loading | Chưa thêm màn loading. | Cần màn loading lúc vào trận cho host và client. |
| 3. Head bob | Nhịp đi/chạy cho camera và tay súng, nghiêng khi đi ngang, nhún khi tiếp đất, giảm rung khi ADS và làm dịu về 0 khi scope. Sửa EyeDrop để tránh lấy camera rest sai lúc vào ADS. | Còn chơi thử đi/chạy/dừng/nhảy/ADS/scope, kiểm độ dễ chịu và luồng gục/hồi sinh. |
| 4. Lựu đạn | Giữ cơ chế và VFX hiện có. | Còn tái hiện cú ném hụt, xem phương án aim quỹ đạo, làm rõ cú nổ Frag, tăng độ bùng/độ lớn/vùng cháy Fire theo yêu cầu. |
| 5. Zombie né/kẹt | Đã điều tra giả thuyết AttackSlot trong báo cáo 65. | Chưa sửa AttackSlot/NavMesh. Còn tái hiện người chơi tiến tới thì zombie chạy xa, xác định đúng target và slot. |
| 6. UI trang bị/phím | Giữ phần UI trang bị người dùng đang sửa. | Chưa có bản sửa riêng của nhánh; còn kiểm độ rõ khi chơi. |
| 7. Trúng đòn | Giữ dấu HUD định hướng vốn đã có. | Còn phản ứng trúng đòn bổ sung cho solo và xác minh dấu hướng rõ ở cả solo/co-op. |
| 8. Địch sau lưng | Tạm gác theo quyết định người dùng. | Spawn đầu trận, cảnh báo tiếp cận và radar vẫn để sau. |
| 9. Icon loot | Giữ glow/outline/prompt gần vật đang có. | Chưa có icon HUD/map dẫn tới đồ từ xa. |
| 10. Detection/PEAK | Đã kiểm cấu hình khởi đầu Calm/BUILD trong báo cáo 65. | Chưa đổi phát hiện 20 m của zombie thường hoặc thêm LOS. Còn tái hiện và kiểm crescendo đầu trận. |
| A. Ngôn ngữ và danh xưng | Nội dung EN của 21 hồ sơ, 4 key item, 20 mục tiêu và 28 đoạn radio; một số prompt và lỗi checkpoint chuyển EN. | Còn đối chiếu xuyên toàn bộ Menu/Loading/Tracker/prompt/panel/Journal/Radio và khớp tên từng vật. Loading còn thiếu. |
| B. HUD nhiệm vụ ba tầng | Mục tiêu chương có T9-17/P046/B2/E-02, nội dung bước được biên tập; hai nhánh Factory hiện có được giữ. Prompt tài liệu lấy tên thật. | Waypoint vẫn ghi Power/Logistics. Còn tên thiết bị + số mét, tên khớp tracker/prompt và quyết định hiển thị ngoài khung. Nhánh đang nêu P046/E-02 từ đầu chương. |
| C. Journal và tra cứu | Hồ sơ có KEY DATA trước FULL RECORD; từ khóa/mã được tô theo theme ngay trong reader mới và Files. | Còn tách Journal/Missions khỏi túi đồ, phím riêng, đọc an toàn/pause và panel ghim manh mối. I khi đang cầm giấy vẫn đóng reader ở lần bấm đầu dù footer ghi Open files. Chưa chốt toàn bộ phạm vi mục C. |
| D. Hint và quét lại | Cả ngưỡng chọn cấp lẫn nội dung hint đã dùng 25/45/75 giây; từ khóa trong hint được tô theo theme. | Chưa có phím V quét lại chấm loot/mục tiêu. Chưa áp dụng một màu riêng cho toàn dòng hint như đề xuất vàng/xanh. Thời gian giữ chấm sau ping còn để mở. |
| Tùy chọn hồi HP | Giữ particle Medkit đã có. | Chưa bổ sung hiệu ứng cho nhánh pickup hồi HP trực tiếp; người dùng chưa chốt mục này. |

Các phần được ghi là đã có code đã qua biên dịch và nhóm test EditMode nêu trên. Chưa có nghiệm thu bằng PlayMode, host/client và ảnh Game View của bản tích hợp.

## Bản dự phòng

Stash dự phòng trước pull có SHA 9fa02dfbe37fc70117c3c6521c56465908ee7358, thông điệp codex/pre-headbob-pull-2026-11-27-preserve-ui. Stash giữ các file giao nhau cần ghép.

[Thư mục chụp các phiên bản trước/sau](C:/Users/hieud/AppData/Local/Temp/fps-integrate-headbob-0ybopo6j/summary.json) · [Kết quả test](C:/Users/hieud/AppData/Local/Temp/fps-integrate-headbob-0ybopo6j/tests.json)

## Phạm vi chưa kiểm trong lượt này

Chưa chạy PlayMode hoặc playtest host/client. Chưa chụp Game View 1080p/4K trước/sau cho nội dung mới. Cần kiểm bằng mắt độ ổn định lúc vừa đi vừa vào ADS, độ dài KEY DATA trong reader và thời lượng đọc phụ đề radio trong trận. Kết quả 38 test là bằng chứng EditMode, chưa xác nhận cảm giác chơi và toàn bộ nghiệm thu UI runtime.

Skill đã áp dụng gồm unity-skills, unity-editor, unity-debug và unity-test cho Save Gate, kiểm biên dịch và test bất đồng bộ. code-review-and-quality được dùng để rà cách ghép reader/formatter. Review độc lập phát hiện và đã sửa lỗi EyeDrop/ADS cùng việc format hồ sơ hai lần.

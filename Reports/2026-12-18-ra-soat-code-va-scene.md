# Những phần còn phải sửa C# để thay đổi hình ảnh trong Unity

**Rà soát ngày 18/12/2026** · `main` tại `52f7ce8f` cùng thay đổi chưa commit và file mới trên đĩa · Unity 6000.5.6f1

**Đã triển khai đợt chuyển sang scene và prefab.** Xem [kết quả, nơi chỉnh trong Unity và kiểm thử](#trien-khai). Các mục 1–6 ghi lại hiện trạng trước khi sửa. Đường dẫn theo số dòng ở các mục này thuộc bản khảo sát và có thể đã dịch chuyển.

**Ưu tiên ban đầu là Lobby, bảng nhiệm vụ và Reader.** Ở Lobby, người dựng chưa thể chọn mục Start map trong Hierarchy trước khi Play. Ở bảng nhiệm vụ, một số thay đổi kéo thả bị ghi lại khi cập nhật nội dung. Ở Reader, người dựng đã đặt mặt màn hình nhưng chưa thể tự quyết định góc máy cho từng thiết bị. Đây là ba nơi có thể trả quyền chỉnh trực tiếp cho người dựng mà vẫn giữ nguyên luật chơi.

Hai điểm lớn của [lần rà 16/12](2026-12-16-ra-soat-code-va-scene.md) đã có asset thay thế trên đĩa. Camera và đội hình kết thúc đã có key trong clip. Bốn nhân vật đã có clip điều trị. Không cần dựng lại hai phần này từ đầu.

## 1. Kết quả đo

| Trong `Assets/FPS` | 16/12 theo báo cáo trước | 18/12 trên đĩa |
|---|---:|---:|
| File C# / dòng vật lý | 226 / 45.499 | 226 / 45.707 |
| `new GameObject(` | 12 | 1 |
| `.AddComponent` | 18 | 3 |
| Phép gán cho 7 thuộc tính RectTransform | 156 | 108 |
| `CombatHudArt.Place` | 19 | 5 |
| `.AddListener` / `.RemoveListener` | 49 / 25 | 23 / 7 |
| Prefab / clip `.anim` / controller / Timeline `.playable` | 474 / 206 / 64 / 6 | 475 / 222 / 68 / 6 |

Số dòng C# trong `Assets/FPS` tăng 208 trong khi nhiều phần dựng hình đã chuyển về asset. **Một lần gọi `new GameObject` còn lại là ghi log trước khi tải scene.** Việc dựng giao diện vẫn xảy ra qua `Instantiate`, tính tọa độ, thay cha hoặc ghi đè thuộc tính. Chỉ tìm `new GameObject` sẽ bỏ sót các trường hợp quan trọng nhất.

Trong 108 phép gán, Reader có 24, `HudLayout` có 20 và `HUDManager.cs` có 15. Các phép gán gồm `anchorMin`, `anchorMax`, `anchoredPosition`, `offsetMin`, `offsetMax`, `pivot`, `sizeDelta`, tính cả gán nối tiếp, loại `==` và `+=`/`-=`. Một hàm bố trí có thể được gọi ở nhiều nơi. Số đếm không cho biết số dòng xóa được hay tần suất chạy. Chênh lệch số listener cũng chưa chứng minh có rò rỉ.

## 2. Ba cụm nên chuyển trước

### A. LobbyScene → Canvas → LobbyShell

1. **Dựng Start map ngay trong scene.** [WaitingRoomUI.cs, dòng 98–115](../Assets/FPS/Features/UI/Runtime/WaitingRoomUI.cs#L98) nhân đôi nhãn và dropdown độ khó, đặt chúng tại `(244, -37)` và `(334, -28)`, rồi tạo ba lựa chọn. [WaitingRoomUI trong LobbyScene](../Assets/FPS/Scenes/LobbyScene.unity#L7529) chỉ lưu dropdown độ khó và nhân vật. Đặt `StartingMapLabel` và `StartingMapDropdown` dưới [LobbyShell](../Assets/FPS/Scenes/LobbyScene.unity#L1929), dùng mẫu và `SelectedUiTheme` hiện có, gắn tham chiếu và bỏ `CreateChapterSelector`. Giữ đúng [thứ tự enum](../Assets/FPS/Features/Missions/Runtime/CampaignTypes.cs#L7) vì [handler](../Assets/FPS/Features/UI/Runtime/WaitingRoomUI.cs#L185) ép chỉ số trực tiếp. Giữ [quyền host và đồng bộ StartingChapter](../Assets/FPS/Features/Networking/Runtime/WaitingRoomManager.cs#L57), kể cả khóa lúc bắt đầu và mở lại khi tải thất bại. Tránh sao chép sự kiện đổi độ khó vào nút chọn bản đồ.
2. **Đặt sẵn bốn hàng tại [RosterPanel → PlayerList](../Assets/FPS/Scenes/LobbyScene.unity#L2164).** [RefreshPlayerList](../Assets/FPS/Features/UI/Runtime/WaitingRoomUI.cs#L237) hủy toàn bộ con, tạo lại người chơi và ô trống sau mỗi lần làm mới. Dùng bốn instance [PlayerEntry_Tactical](../Assets/FPS/Features/UI/Content/Prefabs/PlayerEntry_Tactical.prefab#L449) và hai trạng thái trống/có người. Chỉ cập nhật tên, nhân vật, chủ phòng và sẵn sàng. Bỏ hai hàm tạo dòng cùng nhánh tìm TMP dự phòng sau khi gắn đủ view. **Bẫy khi tái sử dụng hàng** nằm ở [SetOpenSlot](../Assets/FPS/Features/UI/Runtime/PlayerRosterEntryView.cs#L25). Nó ép chiều cao từ 54 xuống 38 và đổi lề, còn `SetPlayer` chưa phục hồi. Phải kiểm tra cả chiều trống → có người → trống.
3. **Bỏ nhánh dịch Leave nếu giữ hierarchy hiện tại.** [Điều kiện cùng cha](../Assets/FPS/Features/UI/Runtime/WaitingRoomUI.cs#L70) không thỏa vì [LeaveBtn](../Assets/FPS/Scenes/LobbyScene.unity#L4263) có cha `364618243` còn [StartGameBtn](../Assets/FPS/Scenes/LobbyScene.unity#L4791) có cha `1255528846`. Hai nút đang ở hai hệ tọa độ khác nhau. Giữ bật/tắt Deploy theo quyền host.

Kết quả dự kiến là bỏ bốn trong năm chỗ `Instantiate` của `WaitingRoomUI` nếu chuyển cả bộ chọn và danh sách. Hộp xác nhận rời phòng đang dùng prefab riêng. [LobbySpacingReview](../Assets/Tests/HudReview/PlayMode/LobbySpacingReview.cs#L64) tìm theo tên dropdown và kiểm tra bốn hàng đủ người cao ít nhất 54. Giữ hợp đồng này hoặc cập nhật test cùng thay đổi.

### B. GameScene → CampaignSystems → CampaignCanvas → HudSafeArea

- [MissionTracker](../Assets/FPS/Scenes/GameScene.unity#L174944) lưu khung 476 × 224. [UpdateTrackerPanel](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.FactoryDestinations.cs#L43) đặt lại tọa độ về 0, lấy chiều rộng 476 từ C#, tính từng hàng, thanh phân cách, chú thích và chiều cao. [PlaceTrackerRow](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.FactoryDestinations.cs#L199) tiếp tục xếp con bên trong. Để khung, lề, khoảng cách và chiều rộng cột trong prefab. Dùng nhóm dọc cho tiêu đề và các dòng, nhóm ngang cho nhãn và số đếm. Giữ lựa chọn nhánh và dữ liệu tiến độ. Chỉ bỏ thuật toán cân dòng và đặt dấu hoàn thành khi chữ dài vẫn đạt yêu cầu.
- [PinnedKeyData](../Assets/FPS/Scenes/GameScene.unity#L463634) lưu neo giãn toàn khung và scale 1. [RefreshPinnedClue](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.PinnedClue.cs#L27) chuyển về góc trên trái, ép scale 0,62, đo hai đoạn chữ và cộng chiều cao tracker. Cho hai bảng vào cùng nhóm dọc, giữ kích thước chữ theo theme và để hàng ẩn tự nhường chỗ. Kiểm tra phụ đề hẹp vì [CampaignHUD](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.cs#L279) dùng chung khoảng trống này.
- [SurvivalHotbar.Hint](../Assets/FPS/Features/Survival/Runtime/SurvivalHotbar.cs#L43) chứa cả năm lần `CombatHudArt.Place` còn lại. Dựng cụm phím, động từ và hai vạch co giãn. Giữ việc lấy phím sau khi đổi binding. Làm tương tự cho [số đạn và phím súng](../Assets/FPS/Features/UI/Runtime/HUDManager.cs#L228) và [chi tiết túi đồ](../Assets/FPS/Features/UI/Runtime/TeamInventoryUI.cs#L627). Sau khi thay chỗ gọi cuối, bỏ helper `CombatHudArt`. `HudLayout.Corner` còn người dùng khác.
- [SelectedUiTypography](../Assets/FPS/Features/UI/Runtime/SelectedUiTypography.cs#L21) còn bù kích thước và vị trí chữ. Kiểm tra ở độ phân giải thấp để tránh việc cả layout lẫn script cùng chỉnh một RectTransform. Giữ tính toán safe area, chiếu mục tiêu theo camera và tránh các bảng đang hiện.

### C. Reader và năm màn hình tương tác

[ReaderPage](../Assets/FPS/Scenes/GameScene.unity#L795148) lưu khung 100 × 100. [ApplySkin](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.Reader.cs#L102) chuyển cha, đặt lề, khoảng cách dòng và biểu tượng cuộn. [AddRow](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.Reader.cs#L567) thay lề theo kiểu giấy, màn hình và trạng thái. Dùng `Paper Frame`, `Device Frame`, prefab `ReaderOption` hiện có để dựng sẵn hai kiểu, tách phần trang trí khỏi phần nội dung thay đổi. Giữ chọn đáp án, cuộn, nhấn giữ, ghi nhận tài liệu và đóng giữa chừng. Chuyển [tên mục, câu hỏi và câu báo tiến độ](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.Reader.cs#L474) sang [dữ liệu nhiệm vụ](../Assets/FPS/Features/Missions/Runtime/CampaignContentCatalog.cs#L137) cạnh đáp án trong [catalog](../Assets/FPS/Features/World/Content/Campaign/Data/CampaignContentCatalog.asset#L13).

| Đối tượng đã gắn `ScreenSurface` | Scale X × Y cục bộ |
|---|---:|
| [Factory / OBJ_LogisticsSecurityOverride](../Assets/FPS/Scenes/GameScene.unity#L528535), [Asylum / AsylumAccess](../Assets/FPS/Scenes/GameScene.unity#L660891) | 0,302735 × 0,302735 |
| [Laboratory / LabPower](../Assets/FPS/Scenes/GameScene.unity#L246713), [LabArchive](../Assets/FPS/Scenes/GameScene.unity#L341514), [LabTrace](../Assets/FPS/Scenes/GameScene.unity#L463116) | 0,468 × 0,296 |

[TryFocusTerminal](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.Reader.cs#L143) suy ra CRT từ độ vuông của mặt kính theo scale thế giới, tự chọn độ nâng, độ phủ và hướng nhìn. [BeginTerminalFocus](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.Reader.cs#L211) ghi đè Transform của [TerminalFocusShot](../Assets/FPS/Scenes/GameScene.unity#L626839). Đặt mốc máy và khung kính ngay trên hai loại thiết bị, cho từng instance chỉnh riêng. Giữ góc trở về của người chơi, kiểm tra tường chắn, bù khung khi tỷ lệ màn hình thay đổi và đường lui về overlay. Kiểm tra bằng cách dịch riêng mốc của một máy rồi mở cả năm máy.

## 3. Cutscene, animation, camera và hiệu ứng

| Hạng mục | Quan sát đã đối chiếu | Phần nên chuyển tiếp và phần còn cần C# |
|---|---|---|
| Factory | [FactoryInsertion](../Assets/FPS/Features/World/Content/Campaign/FactoryInsertion.playable#L13) và bốn Timeline diễn viên đã có. [Controller](../Assets/FPS/Scenes/GameScene.unity#L515389) trỏ trực tiếp đến [HelicopterInsertionRappel](../Assets/FPS/Scenes/GameScene.unity#L546569). | Giữ [chọn đội, gán track](../Assets/FPS/Features/Missions/Runtime/HelicopterInsertionRappel.cs#L229), đồng hồ mạng, người rời phiên và lấy mẫu khi vào muộn. Đặt nhịp quay trong Timeline. |
| Bến cuối | [Director](../Assets/FPS/Scenes/GameScene.unity#L403725) gắn Animator của `Dock Shot`. [Timeline](../Assets/FPS/Features/World/Content/Campaign/EndingDock.playable#L130) dùng [clip dài 10 giây](../Assets/FPS/Features/World/Content/Campaign/EndingDockPan.anim#L1830) có đường `EndingShotCamera` và `Walk`. [Bốn nhóm Party](../Assets/FPS/Scenes/GameScene.unity#L515185) lần lượt có 1, 2, 3, 4 điểm. [Sau Evaluate](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.Ending.cs#L46) không còn `PoseDock`. | Tạo prefab trình diễn dùng lại rig hiện có, loại sẵn vũ khí và collider để thay [đoạn clone rồi lọc](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.Ending.cs#L62). Giữ chọn người sống còn kết nối, gán đúng chỗ và đồng bộ. `dockWalkSpeed` đã chỉnh được trên Inspector nhưng vẫn độc lập với key `Walk`. Thử thay thời điểm đi và kiểm tra trượt chân trước khi gom nhịp vào clip. |
| Cửa bến | [OpenDockGate](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.Ending.cs#L19) ép `Closed` rồi đặt `Open`. [Cùng fileID 449393946](../Assets/FPS/Scenes/GameScene.unity#L515241) nằm trong [danh sách cửa](../Assets/FPS/Scenes/GameScene.unity#L515385). [CampaignDoor.Update](../Assets/FPS/Features/Missions/Runtime/CampaignDoor.cs#L51) ghi `Open` từ [trạng thái server](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs#L435). | Có hai nơi điều khiển cùng Animator. Chưa chứng minh có giật cửa. Nếu cần cảnh mở lại đúng nhịp phim, dùng cửa trình diễn riêng trên Timeline và tắt phần hình cửa gameplay khi quay. Nếu chỉ cần cửa mở, để `CampaignDoor` điều khiển và bỏ lệnh ép trạng thái. Giữ va chạm, đường đi và đồng bộ. |
| Điều trị | Đã đối chiếu `treatSelf` và `treatAlly` với tám GUID clip trên [Brimstone](../Assets/FPS/Features/Characters/Content/Players/Brimstone/BrimstonePlayer.prefab#L30930), [Clove](../Assets/FPS/Features/Characters/Content/Players/Clove/ClovePlayer.prefab#L39078), [Gekko](../Assets/FPS/Features/Characters/Content/Players/Gekko/GekkoPlayer.prefab#L25877), [Sage](../Assets/FPS/Features/Characters/Content/Players/Sage/SagePlayer.prefab#L38194). | [SurvivalPresentation](../Assets/FPS/Features/Survival/Runtime/SurvivalPresentation.cs#L297) chọn và lấy mẫu clip theo tiến độ. Chỉ chuyển tiếp sang layer tay có mask nếu kiểm tra được pha chạy, ngắt giữa chừng và góc nhìn đồng đội. Giữ tiến độ do gameplay quyết định. |
| Cửa nội thất | [31 cửa](../Assets/FPS/Scenes/GameScene.unity#L17456), 43 cánh, bốn clip gồm 18 xoay dương, 1 xoay âm, 12 trượt mỗi chiều. [InteriorDoor](../Assets/FPS/Features/Interaction/Runtime/InteriorDoor.cs#L81) vẫn tăng giảm tiến độ và lấy mẫu clip. | Đường đi đã ở asset. Nếu chuyển phần phát sang Animator, thử đảo chiều giữa chừng trước. Giữ [thứ tự cửa theo bit](../Assets/FPS/Features/Interaction/Runtime/InteriorDoorNetwork.cs#L19), kiểm tra người chắn và quyền server. |
| Camera theo dõi và gục ngã | [SpectatorCamera](../Assets/FPS/Scenes/GameScene.unity#L354150) có sẵn nhưng [5 vị trí thử](../Assets/FPS/Features/UI/Runtime/SpectatorController.cs#L70) do code đặt. [PlayerLifePresenter](../Assets/FPS/Features/Characters/Player/Runtime/PlayerLifePresenter.cs#L209) tính độ hạ mắt và góc nghiêng. | Dựng các Transform con trên rig mẫu theo hệ tọa độ mục tiêu, gồm mốc nhìn và góc vai phải, phía sau, vai trái, phía trước và từ trên cao. Với tư thế gục, đặt mốc hoặc clip trên pivot riêng. Giữ chọn mục tiêu, bám tư thế nội suy, chống xuyên tường, input và hồi sinh. Không để clip ghi đè góc ngắm. |
| Hiệu ứng lửa và bụi | [FireLoop](../Assets/FPS/Features/Survival/Content/Effects/FireLoop.prefab#L4984) có `Flames`, `LocalHeat` và Light. [FragBlast](../Assets/FPS/Features/Survival/Content/Effects/FragBlast.prefab#L14830) có `Dust`. [EmitFireLoop](../Assets/FPS/Features/Survival/Runtime/SurvivalEffects.cs#L172) tính màu, cỡ, thời gian sống, vận tốc và sáng. [Ignite và EmitDust](../Assets/FPS/Features/Survival/Runtime/SurvivalEffects.cs#L215) tự phát 22 và 72 hạt. | Chuyển burst, dải màu, kích thước, tốc độ và nhấp nháy vào Particle System và clip ánh sáng. Tách lớp bụi thấp/cao và lửa sát nền. Giữ [dò sàn và vật cản](../Assets/FPS/Features/Survival/Runtime/SurvivalEffects.cs#L150), pháp tuyến va chạm, lan theo điểm hợp lệ và tái sử dụng hiệu ứng. Thử sàn nghiêng, tường và nhiều tầng. |
| Viền tập hợp | [Một LineRenderer](../Assets/FPS/Scenes/GameScene.unity#L187668) dùng chung. [DrawZone](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.Navigation.cs#L203) lấy đáy collider, chia cạnh, raycast và đặt từng đỉnh khi đổi vùng. | Với sáu vùng cố định, có thể lưu sẵn đường viền dưới từng vùng, bật theo pha. Giữ collider là nguồn quyết định tính hợp lệ. Nếu nền hoặc vùng di chuyển độc lập thì cần cập nhật hình học. Kiểm tra viền sau khi sửa collider, nhất là cabin xoay và đường dốc. |

### Chuyển động UI còn lại

- Camera menu, đèn, khí quyển và spinner đã có controller gắn tại [MainMenu](../Assets/FPS/Scenes/MainMenu.unity#L4224), [LobbyScene](../Assets/FPS/Scenes/LobbyScene.unity#L8475), [Atmosphere](../Assets/FPS/Scenes/MainMenu.unity#L10391) và [LoadingScreen.prefab](../Assets/FPS/Features/UI/Content/Resources/LoadingScreen.prefab#L89). Đã thấy hai controller cùng tên `LoadingSpinner`. Prefab dùng bản ở `UI/Content/`, chưa thấy tham chiếu GUID trong file văn bản của `Assets` đến bản ở `UI/Content/Animations/`. Kiểm tra đường dẫn nạp động trước khi dọn.
- Chuyển nhấn, rê chuột, focus và disabled ở [SurvivalMenuItem](../Assets/FPS/Features/UI/Runtime/SurvivalMenuItem.cs#L64) và [MenuRowFocus](../Assets/FPS/Features/UI/Runtime/MenuRowFocus.cs#L27) sang transition hoặc clip dùng chung. Có 45 và 30 tham chiếu GUID trực tiếp trong ba scene build và prefab, gồm cả prefab mẫu. Dùng màu từ `SelectedUiTheme`, giữ chọn bằng bàn phím, tay cầm và Reduce Motion.
- [Thanh máu](../Assets/FPS/Features/UI/Runtime/HUDManager.Health.cs#L109), [hit marker và đạn](../Assets/FPS/Features/UI/Runtime/HUDManager.WeaponFeedback.cs#L43), [nhịp phóng marker](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.Navigation.cs#L391), [rung do nổ](../Assets/FPS/Features/Survival/Runtime/SurvivalPresentation.cs#L307) có thể dùng clip trên đối tượng con. Để code quyết định lúc phát, giá trị hiện tại, đổi mục tiêu và ngắt. Không animate cùng Transform với phần chiếu vị trí hoặc điều khiển camera.
- [B2 arrival](../Assets/FPS/Scenes/GameScene.unity#L483977) đã có RawImage. Chuyển đường mờ 0,38 giây ở [LateUpdate](../Assets/FPS/Features/Missions/Runtime/CampaignHUD.cs#L139) vào clip chạy theo thời gian thực. Giữ chụp khung hình từ camera người chơi và giải phóng RenderTexture khi kết thúc hoặc bị ngắt.

## 4. Phần có thể dọn với ít thay đổi hình ảnh

**Ưu tiên kiểm tra xóa trước.** Đồ thị không tìm thấy caller của [CountFiles](../Assets/FPS/Features/UI/Runtime/CampaignStatusUI.cs#L303), [AvoidCornerHud](../Assets/FPS/Features/UI/Runtime/HudMarkerProjection.cs#L64), [SetScopeVisible](../Assets/FPS/Features/UI/Runtime/HUDManager.cs#L696) và [PrepareFirstPersonAnimation](../Assets/FPS/Features/Weapons/Runtime/Weapon.cs#L156). Tìm tên trực tiếp trong mã, test và các file Unity dạng chữ đã quét cũng chỉ thấy khai báo. Bốn hàm chiếm 27 dòng kể cả dấu ngoặc. Giữ `TryAvoidHud`, `SetAimHudVisible` và `PrepareFirstPersonPresentation` đang được dùng. [Exclude](../Assets/FPS/Features/UI/Runtime/SelectedUiTypography.cs#L15) cũng chưa thấy chỗ gọi và là chỗ duy nhất thêm vào `fixedLayout`. Kiểm tra thêm reflection, Animation Event, prefab ngoài bản build và biên dịch trước khi xác nhận xóa.

**Chỉnh trạng thái mặc định.** [EndOfSummary](../Assets/FPS/Scenes/GameScene.unity#L369618) lưu bật nhưng [debrief](../Assets/FPS/Features/UI/Runtime/CampaignStatusUI.cs#L238) luôn tắt khi dựng tổng kết. Tắt sẵn rồi bỏ tham chiếu và lệnh tắt nếu xác nhận không có mục đích khác. Giữ `EndSession` là nút riêng. Thay tìm theo tên `SelectionRule`, `ActiveTabFill`, `ValueText` và `ActiveLine` ở [SettingsUI](../Assets/FPS/Features/UI/Runtime/SettingsUI.cs#L171) và [TeamInventoryUI](../Assets/FPS/Features/UI/Runtime/TeamInventoryUI.cs#L650) bằng tham chiếu trên prefab hoặc trạng thái của nút.

**Ba chỗ `AddComponent` cần xử lý khác nhau.**

1. [BrightnessApplier](../Assets/FPS/Features/UI/Runtime/BrightnessApplier.cs#L51) tự thêm và hủy `PostProcessLayer` khi camera thiếu. Đã ghép theo GameObject và GUID, cả [MainMenu](../Assets/FPS/Scenes/MainMenu.unity#L4165), [LobbyScene](../Assets/FPS/Scenes/LobbyScene.unity#L8350) và bốn camera `MainCamera` trong prefab người chơi đều có layer. Sau khi thử đổi camera và brightness trong build, nếu không có camera chính khác cần nhánh này thì bỏ `ownsLayer`, nhánh tạo/hủy và xem xét dọn `BrightnessResources`. Giữ thay đổi exposure và khôi phục mask.
2. [SquadHUD](../Assets/FPS/Features/UI/Runtime/SquadHUD.Teammates.cs#L96) thêm `Outline` và sao chép mesh. Có thể đặt trước danh sách renderer thân người trên prefab. QuickOutline sửa mesh nên phải kiểm tra việc cách ly mesh giữa các nhân vật trước khi bỏ bản sao. Giữ phân biệt đồng đội, vật cản, góc nhìn chủ máy và trang bị.
3. [PlayerDiagnostics](../Assets/FPS/Core/Runtime/Diagnostics/PlayerDiagnostics.cs#L20) chạy trước scene đầu và bỏ qua Editor. Gắn vào `CoreServices` sẽ thay đổi thời điểm bắt đầu thu log. Giữ nếu cần log sớm. Hàm này cũng minh họa vì sao không thể xóa mọi hàm có 0 caller.

## 5. Vị trí bản đồ và giới hạn việc bỏ code

Đã kiểm tra bốn danh sách trên từng `CampaignChapterRoot`. Mọi fileID trong bốn cột đều có đích trong GameScene.

| Chương | Điểm đến | Mốc sinh địch | Điểm phục hồi | Mục tiêu |
|---|---:|---:|---:|---:|
| [Factory](../Assets/FPS/Scenes/GameScene.unity#L320010) | 4 | 58 | 8 | 7 |
| [Asylum](../Assets/FPS/Scenes/GameScene.unity#L320410) | 4 | 18 | 5 | 7 |
| [Laboratory](../Assets/FPS/Scenes/GameScene.unity#L156805) | 4 | 22 | 6 | 6 |

Các vị trí trên đã chỉnh được trong scene. Giữ phần chọn điểm theo người đang chơi, kiểm tra NavMesh, tránh chồng người, [khôi phục vị trí an toàn](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.cs#L870), AI, mạng, lưu tiến độ và input. Với súng, [Weapon](../Assets/FPS/Features/Weapons/Runtime/Weapon.cs#L1328) đã lấy tư thế nghỉ từ Transform và tính căn tâm theo ống ngắm. Đổi sang một tọa độ cố định có thể làm lệch hình so với hướng bắn.

## 6. Cách nghiệm thu khi triển khai

1. Dọn riêng các hàm không có nơi gọi và nhánh Lobby không áp dụng. Biên dịch, kiểm tra Console và lưu kết quả test. Đo phần giảm bằng diff thực tế.
2. Dựng Lobby trước, rồi tracker, dữ liệu ghim, hotbar và Reader. So Game view trước/sau ở 4:3 và 16:9, chữ dài, đổi phím, High Contrast, Reduce Motion. Thử host và client, vào/rời đủ bốn vị trí, đổi bản đồ, lỗi khi bắt đầu và quay lại lobby. Mỗi lần bấm chỉ phát một hành động.
3. Khi đổi clip và camera, dịch thử một key hoặc mốc trong Unity. Kiểm tra hiệu lực trong Play trên host và client, vào muộn, tạm dừng, hủy giữa chừng và hồi sinh. [OperatorAndDockViews](../Assets/Tests/CampaignRadio/Editor/CampaignRenderTests.cs#L318) lấy mẫu tay, gọi `OpenDockGate`, `CreateDockActors`, `AdvanceDockActors` qua reflection. Nếu thay điểm điều khiển cần sửa test tương ứng.
4. Cuối cùng thử viền, hạt và cửa với [ReadyZoneViews](../Assets/Tests/CampaignRadio/Editor/CampaignRenderTests.cs#L92), [GroundFireAndDustViews](../Assets/Tests/CampaignRadio/Editor/CampaignRenderTests.cs#L231) và [InteriorDoorTests](../Assets/Tests/CampaignRadio/Editor/InteriorDoorTests.cs#L55). Đổi test đang gọi trực tiếp hàm sắp bỏ sang kiểm tra kết quả trên asset thật. Không dùng ảnh cũ làm bằng chứng của bản mới.

**Phạm vi và độ tin cậy.** Đã làm mới cả hai chỉ mục `Assets/FPS` ở chế độ full, mỗi chỉ mục có 11.643 nút. Chỉ mục `E-Unity-Project-FPS-Assets-FPS` có 41.883 cạnh, `FPS-Assets` có 41.876. Đã đọc trực tiếp ba vùng phân tích chưa đủ ở `ZombieFactory.cs` dòng 55, `HelicopterInsertionRappel.cs` dòng 190 và `NetworkGameManager.cs` dòng 1764. Công cụ báo `metadata_changed` trên C# và `not_tracked` trên scene đã kiểm tra. Kết luận dựa trên file thực, đối chiếu GUID, fileID, UnityEvent và test liên quan ngoài đồ thị. Đếm asset toàn `Assets/FPS`, tập trung hierarchy của [ba scene build](../ProjectSettings/EditorBuildSettings.asset#L7) và 475 prefab. Không tính code bên thứ ba, Editor và test vào tổng runtime. Chưa dựng lại toàn bộ prefab lồng nhau hoặc kiểm tra thay đổi chưa lưu trong Editor.

<a id="trien-khai"></a>

## 7. Kết quả triển khai ngày 18/12/2026

So với bản trên đĩa ngay trước khi sửa, `Assets/FPS` giảm ròng **592 dòng C#**. Đã thay đổi 27 file C# tính cả file đã bỏ. Số phép gán trực tiếp cho bảy thuộc tính RectTransform giảm **37%**. Riêng `CampaignHUD.Reader.cs` giảm từ 24 xuống 2, còn thao tác đưa nội dung cuộn về đầu và khớp kích thước Canvas với mặt kính.

| Chỉ số | Trước | Sau |
|---|---:|---:|
| File C# | 226 | 225 |
| Dòng C# vật lý | 45.707 | 45.115 |
| Gán RectTransform trực tiếp | 108 | 68 |
| `CombatHudArt.Place` | 5 | 0 |
| Chuỗi `Instantiate(` | 28 | 23 |
| `.AddComponent` | 3 | 2 |
| Prefab / clip `.anim` | 475 / 222 | 480 / 223 |
| Controller / Timeline | 68 / 6 | 68 / 6 |

Cách đo như mục 1. Các số đếm chuỗi chỉ phản ánh mã nguồn. Số lần chạy thực tế còn phụ thuộc vào trạng thái và số người chơi.

### Chỉnh trực tiếp trong Unity

| Muốn chỉnh | Mở ở đâu | Phần C# còn xử lý |
|---|---|---|
| Bản đồ xuất phát, hàng người chơi, xác nhận rời phòng | [LobbyScene](../Assets/FPS/Scenes/LobbyScene.unity#L1337) → Canvas → LobbyShell. Chỉnh `StartingMapLabel`, `StartingMapDropdown`, bốn hàng dưới `RosterPanel/PlayerList` và [PlayerEntry_Tactical](../Assets/FPS/Features/UI/Content/Prefabs/PlayerEntry_Tactical.prefab). Giữ thứ tự Factory, Asylum, Laboratory trùng với enum. | [WaitingRoomUI](../Assets/FPS/Features/UI/Runtime/WaitingRoomUI.cs) cập nhật quyền host, lựa chọn, tên và trạng thái. Không tạo hoặc hủy hàng khi làm mới. |
| Nhiệm vụ, manh mối ghim, phím, đạn, chi tiết Journal | Trong [GameScene](../Assets/FPS/Scenes/GameScene.unity#L86835) tìm `Mission column`, `Binding`, `Item description`. Chỉnh padding, spacing, chiều rộng và chiều cao bằng Layout Group và Layout Element. Hai nhãn Power và Next Step · Logistics đã được bật để hiện tên nhánh. | Giá trị theo tiến độ, phím đã đổi, dấu hoàn thành, tránh chồng với phụ đề và điểm đánh dấu khi tỷ lệ màn hình thay đổi. |
| Giấy và thiết bị | Tìm `Paper Frame`, `Device Frame`, `Paper Content`, `Device Content`, `Scroll cue` trong GameScene. Chỉnh hàng trên [ReaderPaperOption](../Assets/FPS/Features/Missions/Content/Prefabs/ReaderPaperOption.prefab), [ReaderOption](../Assets/FPS/Features/Missions/Content/Prefabs/ReaderOption.prefab) và thanh giữ nút trên [ReaderHint](../Assets/FPS/Features/Missions/Content/Prefabs/ReaderHint.prefab). [CampaignContentCatalog](../Assets/FPS/Features/World/Content/Campaign/Data/CampaignContentCatalog.asset#L2004) lưu tên mục, trạng thái thao tác và câu hỏi cho 18 định nghĩa đang dùng. | Dựng số hàng theo dữ liệu, nối thao tác, chuyển bộ điều khiển dùng chung giữa hai bố cục, kiểm tra quyền và cuộn. |
| Góc nhìn | Dịch hoặc xoay từng `Reader Camera` trong [GameScene](../Assets/FPS/Scenes/GameScene.unity#L235303). `screenOverscan` nằm trên CampaignInteractable. Tìm [Spectator poses](../Assets/FPS/Scenes/GameScene.unity#L638110) cho góc theo dõi và `Downed View` trên từng [prefab người chơi](../Assets/FPS/Features/Characters/Content/Players). | Camera chống xuyên tường, lùi để vừa mặt kính, trở về góc cũ, nội suy và giới hạn hướng nhìn. |
| Cutscene kết thúc | [Dock Models](../Assets/FPS/Scenes/GameScene.unity#L517959) dùng bốn [prefab Dock](../Assets/FPS/Features/World/Content/Campaign) chỉ chứa phần trình diễn. Chỉnh camera và đội hình trên Timeline EndingDock đã có. Cửa bến theo trạng thái nhiệm vụ Logistics. | [Ending](../Assets/FPS/Features/Missions/Runtime/CampaignMissionController.Ending.cs) chọn đúng nhân vật còn sống, gắn vào đội hình theo quân số, đồng bộ thời gian và bước đi. |
| Viền, lửa và bụi | Chỉnh sáu `Zone outline` dưới vùng tập hợp, [FireLoop](../Assets/FPS/Features/Survival/Content/Effects/FireLoop.prefab), [Firelight](../Assets/FPS/Features/Survival/Content/Effects/Firelight.anim), [FireBurst](../Assets/FPS/Features/Survival/Content/Effects/FireBurst.prefab) và [FragBlast](../Assets/FPS/Features/Survival/Content/Effects/FragBlast.prefab). | Bật viền theo pha. Dò sàn, tránh vật cản, chọn hướng va chạm, thời điểm lan và độ cao ngọn lửa theo từng điểm. Tái sử dụng hiệu ứng. |

Đã tắt sẵn ba nhắc lệnh cũ `FirePrompt`, `AimPrompt`, `InteractionPrompt`. Nhắc tương tác đang dùng là `InteractionPromptView` dưới tâm ngắm. Đã bỏ các hàm thừa ở mục 4 và bỏ `BrightnessResources` sau khi đối chiếu tham chiếu. Camera chính thêm mới cần có sẵn PostProcessLayer để thanh độ sáng hoạt động.

## 8. Kiểm chứng

**43/43 bài đạt trong tám lượt kiểm thử sau khi sửa từng nhóm.** Có 40 bài Edit Mode và 3 bài Play Mode. Đây là tập kiểm thử liên quan đến thay đổi. Hai bài Play Mode dùng mã kiểm tra tạm, đã giữ XML và ảnh rồi gỡ mã khỏi Assets.

| Nhóm | Kết quả và bằng chứng |
|---|---|
| Edit Mode | [Bố cục HUD](2026-12-18-kiem-thu/Sau-HudLayoutTests.xml) 11/11, [kiểm tra kỹ thuật, gồm camera theo dõi](2026-12-18-kiem-thu/Sau-TechBatch1Tests.xml) 18/18, [radio](2026-12-18-kiem-thu/Sau-CampaignRadioTests.xml) 5/5, [cửa](2026-12-18-kiem-thu/Sau-InteriorDoorTests.xml) 3/3 và [dựng hình](2026-12-18-kiem-thu/Sau-CampaignRenderTests.xml) 3/3. |
| [Lobby](2026-12-18-kiem-thu/Sau-LobbySpacingReview.xml) | Chuyển hàng trống sang có người rồi về trống. Kiểm tra chiều cao 38 và 54 px, khoảng cách giữa các hàng và hộp xác nhận. |
| [GameScene](2026-12-18-kiem-thu/Sau-SceneReview18.xml) | Chạy host một người, vào màn, mở Journal và giấy FactoryManifest. Dịch thử từng mốc camera của năm thiết bị 6 mm trong bộ nhớ và kiểm tra góc máy phản hồi. Mở thử giao diện FactoryShipping qua hàm nội bộ. |
| [Bố cục trong Play Mode](2026-12-18-kiem-thu/Sau-LayoutReview18.xml) | Kiểm tra ở 1920×1080 và 1024×768. Bật, tắt nhắc tương tác và thử nút trên giấy, thiết bị với lựa chọn thử `Cargo bay 04`. Đã tách biểu tượng cuộn khỏi chữ bằng Layout Group và kiểm tra nó ẩn ở cuối trang. |
| Windows Development | Build thử thành công. Hai tiến trình độc lập trên localhost cùng thấy 2 người, 4 chỗ, Laboratory và cả hai sẵn sàng. [Host](2026-12-18-kiem-thu/Pair/host.txt) đổi được bản đồ và thấy chỗ trống sau khi người chơi rời phòng. [Client](2026-12-18-kiem-thu/Pair/client.txt) bị khóa bộ chọn. [Log host](2026-12-18-kiem-thu/Pair/host.log) và [log client](2026-12-18-kiem-thu/Pair/client.log) đều ghi 0 lỗi khi thoát. Lượt này kiểm tra Lobby trước lần chỉnh cuối của nhắc lệnh, cuộn và viền trong GameScene. |

### Ảnh đối chiếu

| Màn hình | Trước | Sau |
|---|---|---|
| Lobby | [16∶9](2026-12-18-kiem-thu/Truoc/full.png) | [16∶9](2026-12-18-kiem-thu/Sau/full.png) · [Chọn bản đồ](2026-12-18-kiem-thu/Sau/StartingMapDropdown.png) |
| HUD | [16∶9](2026-12-18-kiem-thu/Truoc/HUD.png) | [16∶9](2026-12-18-kiem-thu/Sau/HUD.png) · [4∶3](2026-12-18-kiem-thu/Sau/HUD43.png) |
| Journal | [16∶9](2026-12-18-kiem-thu/Truoc/Inventory.png) | [16∶9](2026-12-18-kiem-thu/Sau/Inventory.png) |
| Giấy | [16∶9](2026-12-18-kiem-thu/Truoc/FactoryManifest.png) | [16∶9](2026-12-18-kiem-thu/Sau/FactoryManifest.png) · [4∶3 có lựa chọn](2026-12-18-kiem-thu/Sau/FactoryManifestChoice43.png) · [Cuối trang](2026-12-18-kiem-thu/Sau/PaperEnd43.png) |
| Thiết bị | [16∶9](2026-12-18-kiem-thu/Truoc/FactoryShipping.png) | [16∶9](2026-12-18-kiem-thu/Sau/FactoryShipping.png) · [4∶3 có lựa chọn](2026-12-18-kiem-thu/Sau/FactoryShippingChoice43.png) |

Xem thêm [cảnh kết](2026-12-18-kiem-thu/Render/ending-05.png), [lửa](2026-12-18-kiem-thu/Render/VFX/fire-3.png), [bụi](2026-12-18-kiem-thu/Render/VFX/frag-24.png) và [viền Laboratory](2026-12-18-kiem-thu/Render/06-Laboratory-eye-on.png).

### Kết quả và giới hạn

- Lần dựng đầu cho thấy viền Laboratory gần như biến mất dù các đỉnh đúng vị trí. Đã xoay trục Z của sáu LineRenderer lên trên, giữ tọa độ thế giới của các đỉnh và thêm kiểm tra hướng trong [CampaignRenderTests](../Assets/Tests/CampaignRadio/Editor/CampaignRenderTests.cs#L96). Chạy lại đạt 3/3. Cả 12 cặp ảnh bật/tắt ở góc nhìn từ trên và ngang mắt đều có thay đổi. Khi sửa kích thước collider hoặc mặt sàn, cần chỉnh lại các đỉnh `Zone outline`. Collider vẫn quyết định ai đứng trong vùng.
- `devkit.py check --full` và `Tools/check_unity_compile.py` đạt sau khi gỡ mã tạm. Lượt Play Mode kiểm tra bố cục cuối và lượt dựng hình cuối ghi 0 lỗi Console. Khi tải lại script sau đó, UnitySkills ghi một lỗi `Thread was being aborted` ở `SkillsHttpServer.WaitAndRespond`, khiến bước kiểm tra Console tuyệt đối không có lỗi của công cụ tạm thất bại. Trước đó có cảnh báo nhiều AudioListener và Netcode lúc thoát. Host có một cảnh báo đóng phiên khi công cụ thử gọi Shutdown trực tiếp.
- Ánh sáng lửa dùng clip lặp, lượng hạt và bụi được đặt trong prefab. Hình ảnh có thể khác ở từng thời điểm. Chưa thử mọi mặt sàn, đổi phím, chế độ tương phản, thanh độ sáng trong bản build, Relay hoặc cả chiến dịch nhiều người. Một số bài gọi trực tiếp hàm nội bộ để đưa giao diện vào trạng thái cần đo.
- Hai chỉ mục đã được cập nhật sau khi sửa C# trong `Assets/FPS`, trước lần xoay viền cuối trong scene. Mỗi chỉ mục có 11.563 nút. `E-Unity-Project-FPS-Assets-FPS` có 41.501 cạnh và `FPS-Assets` có 41.495 cạnh. Ba vùng phân tích chưa đủ vẫn như mục 6. Đã cập nhật ghi nhớ của cả hai chỉ mục. Khi cần chỉnh tiếp, đối chiếu scene và prefab trên đĩa.

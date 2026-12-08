# Kiểm kê quyền sử dụng asset và phương án thay thế

Ngày rà soát 08/12/2026. Phạm vi G1/D7-01, phần hồ sơ nguồn của D7-02 và hướng thay thế của D7-10. Báo cáo ghi nhận tình trạng quyền cho cả bản build và bản phân phối mã nguồn. [QA vòng 2](QA-Audit-Toan-Dien-2026-12-04.md) · [Tiến độ QA](QA-Audit-Tien-Do.md) · [Thiết kế đã duyệt](../openspec/changes/qa-ip-credits/design.md)

**G1 vẫn chặn phát hành. Credit không hợp pháp hóa asset rip.** Chính sách Riot mục 3 cấm dùng IP Riot trong game/app. Lịch sử repo xác nhận clip giọng trích từ VALORANT và ghi nguồn audio vũ khí là game audio do người dùng cung cấp. Hồ sơ tại chỗ chưa có văn bản cấp quyền phát hành. Tracker ghi người dùng đã chuyển repo sang private, với trạng thái hiện tại chưa được kiểm tra độc lập. Nếu phát hành build, cần thay hoặc xác nhận quyền của các mục có đường dẫn vào scene/Resources. Nếu phân phối project, xử lý thêm các tệp nguồn, bản phái sinh và nội dung có mã `-` vẫn nằm trong Git. [Riot Games Legal, mục 1 và 3](https://www.riotgames.com/en/legal) · [Inventory FModel nội bộ](GunSFXAndVoice-inventory-2026-11-15.md)

## Cách đọc bằng chứng

- Danh mục gộp `git ls-files -z -- Assets` và danh sách tệp hiện diện dưới `Assets/`. Dùng GUID từ `.meta`, tham chiếu trong YAML Unity và remap trong importer để đi từ scene bật trong Build Settings tới prefab, controller, asset và clip. `M` là MainMenu, `L` là LobbyScene, `G` là GameScene. `R` là asset trong runtime `Resources` hoặc dependency của nó. Một mã có nhiều ký tự nghĩa là có nhiều đường dẫn. Cột “Dùng bởi” ghi tham chiếu GUID trực tiếp và khóa tra cứu đầy đủ ở cuối. [Build Settings](../ProjectSettings/EditorBuildSettings.asset)
- Các mã M/L/G/R là bằng chứng tĩnh cho đường dẫn đóng gói. Chúng có thể đi qua registry prefab dùng chung, chẳng hạn MainMenu trỏ đến catalog mạng có cả enemy. Việc renderer hoặc cue có thực sự được chạy chỉ là **suy luận**. Mã `-` nghĩa là phép quét chưa thấy đường dẫn từ các gốc trên. Mã `I` là thiếu GUID và mã `D` là tệp được Git theo dõi nhưng thiếu trong cây làm việc. Các cạnh nằm trong dữ liệu nhị phân, nội dung tải theo tên và file ngoài workspace vẫn cần đối chiếu theo công cụ Unity/build. [DefaultNetworkPrefabs](../Assets/DefaultNetworkPrefabs.asset) · [PlayerPrefabCatalog](../Assets/Resources/PlayerPrefabCatalog.asset) · [HudSkin.cs](../Assets/FPS/Features/UI/Runtime/HudSkin.cs)
- Báo cáo kiểm tra YAML trên đĩa và trang điều khoản công khai. Chưa có Unity Build Report mới để xác nhận các file nhị phân được đóng gói và chưa kiểm độ vừa rig, ảnh Game View hoặc audio trong trận. Kết luận độ khớp mỹ thuật và vai trò clip là **suy luận** từ tên file, dữ liệu import, báo cáo trước và mô tả của nhà phát hành. Mốc thời lượng WAV lấy từ header file gốc trên đĩa. Với ứng viên chỉ có mô tả pack, thời lượng từng take còn mở.
- Mức bằng chứng khác nhau giữa “đã xác nhận rip”, “nghi do dấu vết tên/xương” và “chưa tìm thấy giấy phép theo tệp”. Prefab, material, controller và các asset tạo từ mesh/clip được kê cùng nhóm để truy công việc thay. rủi ro của wrapper được đo theo dependency và phần nội dung sao chép bên trong.

## Nguồn, bộ phận sử dụng và rủi ro

| Mã | Nội dung và bộ phận sử dụng | Bằng chứng và việc còn mở | Ứng viên ở phần dưới |
| --- | --- | --- | --- |
| W | Mesh, bản 1P chuẩn hóa, khẩu súng 3P, texture, material, controller, prefab, clip pose/phát/nạp cho Bucky, Classic, Odin, Operator, Vandal và Warden. Tham chiếu tới WeaponData, controller 1P, prefab/hoạt ảnh 3P, mạng và đạo cụ. | **Suy luận rủi ro cao** đối với từng model/clip từ loạt tên vũ khí, xương và clip `FP_Core`, `GNTP_Core`, `AuthoredRoot`. Kiểm kê bao gồm bản Warden có tên riêng, bản sửa và bản chưa được gọi. Chưa có hồ sơ cấp quyền của nguồn vũ khí. | Q1, Q2, Q3 cho model. A1 cho khởi điểm animation humanoid. **Mở** cho clip 1P/3P chuyên dụng theo khẩu và FP arms rig. |
| WG | FBX `FP_Core_Grenade_OverhandThrow`, `TP_Core_Grenade_ThrowPrimary_UB_Montage`, clip remap theo Brimstone/Clove và các asset cấu hình. | **Suy luận rủi ro cao** từ tên clip gốc và cấu trúc bộ nhân vật. Kiểm soát timing thả vật thể trước khi thay. | A1. **Mở** cho lựa chọn thứ hai và bộ động tác tay 1P có cùng chức năng. |
| P | Người chơi Brimstone, Clove, Gekko, Sage, xương/mesh/texture, animation 3P, tay tiêm/heal và các bản pose intro theo nhân vật. Có đường qua catalog, controller, prefab nhân vật và insertion. | **Suy luận rủi ro cao** từ tên agent, các clip `TP_Core`, tay Sage và mô tả tác giả hóa trong README của intro. Chưa xác nhận riêng xuất xứ từng clip, kể cả motion chỉnh nội bộ. [Catalog người chơi](../Assets/Resources/PlayerPrefabCatalog.asset) · [README trực thăng](../Assets/FPS/Features/World/Content/Vehicles/Helicopters/Mi24/README.md) | C1, C2, C3 cho mesh. A1 và motion có sẵn trong C1 cho chuyển động cơ bản. Clip gục, recoil, tay tiêm và ráp dây 1P còn **mở** về độ khớp và lựa chọn thứ hai cho đúng động tác. |
| PV | 17 WAV death/hurt. audio event theo agent rồi tới thiết lập PlayerLife trên bốn prefab. | **Rip đã xác nhận.** `git show HEAD:Assets/FPS/Features/Audio/Content/Player/SOURCE.md` ghi nguồn FModel `CharacterDeathHurt-2026-11-16`. HurtHeavy còn được dùng làm downed. File nguồn và meta đang bị xóa trong cây làm việc. [Inventory FModel](GunSFXAndVoice-inventory-2026-11-15.md) | V1/V2/V7 cho nam, V3 và bộ voice mới có hợp đồng nếu cần mức đau riêng cho nữ. **Mở** cho nguồn nữ thứ hai đã xác minh và death nữ. |
| WA | WAV của sáu bộ `Fire` và `Handling`. có near/far, Warden TP và lớp foley. phát qua audio event/WeaponData. | **Game audio đã được ghi nhận** trong `git show HEAD:Assets/FPS/Features/Audio/Content/Weapons/SOURCE.md`. Fire/far được mix/lọc từ nguyên liệu cung cấp, phần lớn handling là copy. File nguồn và meta đang bị xóa trong cây làm việc. [Báo cáo audio súng](23-am-thanh-sung-moi-2026-11-15.md) · [Cue sheet](../Assets/FPS/Features/Audio/Editor/WeaponFoley.json) | S4/S5 cho shot, S2/S6 cho foley băng/đạn, S1 cho transient cách điệu. **Mở** cho hỏa lực bán thực tả đủ sáu vai trò và foley cụ thể theo từng cue. |
| XA / XF | Âm giọng generic dự phòng (XA), bước/chạm đất và dry-fire (XF). | Hồ sơ Git cùng hai file SOURCE ở PV/WA ghi các nguồn OpenGameArt và Kenney CC0, phân biệt với clip trích từ game. Đối chiếu chủ dự án và phiên bản trước khi ghi credit cho audio giữ lại. | V1–V4 theo vai trò XA. S2/S3 hoặc nhóm bước chân QA cho XF. |
| ET | Tank/Dante Beast, texture dante trùng tên giữa `source` và `textures`, animation, prefab, icon và bản dự trữ. | Thư mục `Dante Beast FPSC Pack` và rig Bip01 là dấu vết. **Suy luận** về gói FPS Creator, chưa thấy điều khoản đi kèm. [Kiểm rig địch](16-phan-ung-trung-dan-2026-11-13.md) | C1, C2, A1. **Mở** cho model Tank tương đương về khối lượng và bộ động tác slam/stagger. |
| TA | Các WAV `Enemies/Special/Tank` cùng 5 clip Dante được liệt kê riêng với duration. `Tank_CombatAudio.asset`/event và prefab là các nơi kiểm tra kết nối. | Commit `f5926c75` ghi “Import supplied Tank audio”, `a123033c` thêm cấu hình chung. Với clip không có license, tên file giống cue của sản phẩm khác chỉ là **suy luận**. Các clip `*_hurt_NN` CC0 đã có hồ sơ và nằm ngoài nhóm này. [Tank_CombatAudio](../Assets/FPS/Features/Audio/Content/Events/Tank_CombatAudio.asset) · [Nguồn CC0 địch](../Assets/FPS/Features/Audio/Content/Enemies/SOURCE.md) | V5, V6 cho voice, S2/S3 cho impact/foley. **Mở** cho loop projectile, wind-up nặng và bộ cue nhất quán trong trận. |
| ES / E | Screamer BookHeadMonster có bản with-blood, Infector, Copzombie (ES), zombie thường, biến thể, rig và animation dùng chung (E). | Chưa thấy hồ sơ theo tệp. “Mixamo” với Copzombie/Zombiegirl dựa vào rig, là **suy luận** về nguồn. Kể cả khi motion đến từ Mixamo, quyền model/texture phải được xác nhận riêng. [Kiểm rig địch](16-phan-ung-trung-dan-2026-11-13.md) · [Audit địch](QA-Audit-Toan-Dien-2026-12-04.md) | C1/C2/C4 và A1 theo bộ phận. **Mở** cho silhouette Screamer/Infector có thể đọc từ xa và animation telegraph riêng. |
| N | Mọi asset LAB_C2/C3 được kê bên dưới, gồm model, material, texture, FumeHood/LabWorkBench và 10 mesh `LAB_C3_*_Flipped`. Một phần được GameScene gọi trực tiếp. | NightCandle, CC BY-NC 4.0. C3 có bản sửa mặt mesh trên từng bàn. Chia sẻ/sửa đổi theo mục đích phi thương mại và cần credit, link license, ghi sửa đổi. Mục đích phát hành rộng chưa được xác nhận. Xác minh riêng quyền của ảnh screen và map nhúng. [C2 nguồn](../Assets/ThirdParty/ApprovedProps/LAB_C2/SOURCE.md) · [C3 nguồn](../Assets/ThirdParty/ApprovedProps/LAB_C3/SOURCE.md) · [Báo cáo 32](32-va-4-nhom-vat-mot-mat-2026-11-16.md) · [CC BY-NC 4.0](https://creativecommons.org/licenses/by-nc/4.0/) | L1/L3/L5 để dựng bộ thay thế. **Mở** cho hai fume hood/bench thay trực tiếp, đã xác nhận đủ hình dáng và kích thước. |
| L / B | Khối Lab/ExperimentFacility (L) và Asylum, Factory, mái/tường/cửa/lưới, vật liệu bề mặt, lightmap/bản bake và geometry chỉnh từ nguồn (B). | L có hồ sơ CC BY 3.0 cho kính hiển vi Omax, đã loại đúng cặp FBX/prefab ấy khỏi danh mục rủi ro. Câu “retain their original project licenses” chưa định danh license mô-đun còn lại. B là nhóm sàng lọc bảo thủ với cả file dẫn xuất và thông số authoring. Tên asset và YAML chỉ cho biết vai trò. **Suy luận** về nguồn khi thiếu hồ sơ. [Thông báo ExperimentFacility](../Assets/FPS/Features/World/Content/ExperimentFacility/THIRD_PARTY_NOTICES.md) · [Asset Lab đã có nguồn](../Assets/ThirdParty/ApprovedProps) | L2/L3/L4 theo mesh/texture. **Mở** theo từng asset không có chức năng tương đương, đặc biệt địa hình, thực vật, biển hiệu, kiến trúc Asylum và thay đổi collider/navmesh. |
| H | Nguồn FBX/texture trực thăng, bake cửa/rotor và prefab dùng ở đoạn chèn/rút của GameScene. | README gọi nguồn cung cấp là `Source/Mi24.glb` với mesh tự nhận SH-60B Seahawk, sau đó chỉnh hình học cửa và UV/material. Hồ sơ dẫn xuất xác nhận đường xử lý, quyền file nguồn vẫn mở. [README Mi24](../Assets/FPS/Features/World/Content/Vehicles/Helicopters/Mi24/README.md) | **Mở** cho cả hai ứng viên aircraft 3D đã xác nhận, có cabin, rotor tách và cửa trượt đủ cho intro. |
| UIW / U / UM | Icon súng dựng riêng và icon vũ khí Curated (UIW), atlas UIKit/ProjectSettingsPack, các sprite crop và HUD (U), backdrop prefab/profile (UM). Các file trong `Resources` có thể vào build ngay cả khi chưa thấy tham chiếu khác. | Tên atlas và nguồn ProjectSettingsPack là dấu vết, **suy luận** về trò chơi gốc. Crop `Health`, `Biohazard`, `Grenade`, `BloodEdge` có ghi rõ rằng quyền chưa xác nhận. Chưa có bảng crop→nguồn cho các icon súng được xét. Backdrop/profile là wrapper trình bày để đối chiếu quyền của model/bề mặt mà nó gọi. [Curated README](../Assets/FPS/Features/UI/Content/Sprites/Survival/Curated/README.md) · [Hồ sơ ProjectSettingsPack](../Assets/FPS/Features/UI/Content/Sprites/Survival/Curated/Licenses/ProjectSettingsPack.txt) · [HUD Skin](../Assets/FPS/Features/UI/Runtime/HudSkin.cs) | U1/U2 hoặc U3 theo sprite. UIW có thể render riêng từ Q1/Q2 sau khi thay model. UM dùng mesh từ L3/L4 khi phù hợp. **Mở** với atlas cần loại bỏ các thành phần đặc thù của IP hoặc cửa sổ chưa có mẫu tương đương. |
| UF | Teko, material/atlas SDF và HudGlyphFallback. | Teko upstream có OFL 1.1. Chưa đối chiếu phiên bản/hashes của TTF hiện tại và quét từng nguồn của glyph atlas. Hậu tố SDF là dữ liệu dựng từ font và phải được truy về đúng font gốc. [Teko OFL upstream](https://github.com/google/fonts/blob/main/ofl/teko/OFL.txt) | U4/U5. |
| UA / SX | Các clip UI ProjectSettingsPack (UA), pistol/AKM còn trong WeaponData và các cue Survival (SX). | Tên Xenonn dẫn tới một nguồn tiềm năng. Hồ sơ bên dưới Assets còn thiếu bản ghi cho từng clip. Prefab, `SurvivalCatalog` và WeaponData được kiểm trong bảng GUID. [SurvivalCatalog asset](../Assets/FPS/Features/Survival/Content/Resources/SurvivalCatalog.asset) · [Cách ghi provenance audio QA hiện có](../Assets/FPS/Features/Audio/Content/SFX/QaAudio/SOURCE.md) | S7, S3 và S6 cho menu/interaction, S2/S4/S5 cho impact/shot theo vai trò. **Mở** cho hai nguồn phù hợp với từng loop, điều trị và chất âm xa/gần. |
| F / X | Máu, tác động đạn, HealEffect, particle và bản mẫu Unity. | Hồ sơ Blood ghi Unity Particle Pack 5.x và readme cho dùng sample trong game. Điều khoản Asset Store là **suy luận** của hồ sơ, cần bằng chứng chính xác của phiên bản và phạm vi quyền trên source. Các effect còn lại cần kiểm riêng. [Nguồn Blood](../Assets/FPS/Features/Characters/Content/Effects/Blood/SOURCE.md) · [Readme Particle Pack trên đĩa](../Assets/ThirdParty/UnityTechnologies/EffectExamples/Readme.asset) | F1/F2 cho particle/texture. **Mở** với bộ effect hoàn chỉnh thay trực tiếp. |

Các tệp có hồ sơ nguồn riêng được đối chiếu để giảm trùng và để giữ nghĩa vụ credit. Các bộ ApprovedProps ngoài C2/C3 có SOURCE CC BY hoặc MIT, Helipad và IndustrialStairs là CC BY 4.0. Giữ tên tác giả, tựa, URL nguồn, license và mô tả chuyển đổi. Giữ copyright và permission notice của RPaciorek theo MIT. Hai gói SunGraphica và lotus_garden cho dùng và sửa trong game cá nhân hoặc thương mại, đồng thời cấm phân phối lại asset. SunGraphica yêu cầu ghi credit theo username. Kiểm riêng quyền của các sprite rời trước khi chia sẻ project hoặc repo. FPSSample có Unity Companion License và bảng hash, với phạm vi Unity-dependent. Audio Ambience/Music, zombie và hurt đã nêu cùng QA Audio có hồ sơ CC0 tại chỗ. Với nội dung ghi license bằng hồ sơ nội bộ, kiểm lại publisher khi chốt quyền cho bản phát hành. [ApprovedProps](../Assets/ThirdParty/ApprovedProps) · [Helipad](../Assets/ThirdParty/Helipad_srockzv/CREDITS.md) · [IndustrialStairs](../Assets/ThirdParty/IndustrialStairs/CREDITS.md) · [RPaciorek MIT](../Assets/ThirdParty/ApprovedProps/RPaciorekHardCases/LICENSE.txt) · [License UI](../Assets/FPS/Features/UI/Content/Sprites/Survival/Curated/Licenses) · [FPSSample](../Assets/FPS/Features/UI/Content/Resources/HudSkin/FPSSample/SOURCE.md) · [Nguồn audio](../Assets/FPS/Features/Audio/Content)

Bốn clip `*_InsertionEquip.anim` được kê theo vị trí trong nhóm H và dùng trực tiếp ở GameScene. Chúng điều khiển cast operator nên cần xét cùng mocap/pose theo nhóm P khi thay avatar.

## Ứng viên thay thế

Điều khoản đã đối chiếu từ trang tác giả hoặc publisher. **CC0** cho dùng trong game thương mại, sửa và phát hành lại cả file lẫn build, credit tự nguyện. **CC BY 3.0/4.0** cho các cách dùng đó với credit, link nguồn/giấy phép và ghi sửa đổi. **SIL OFL 1.1** cho dùng và nhúng font vào game, sửa và phân phối cùng phần mềm khi giữ notice/license và tuân thủ Reserved Font Name nếu có. Font giữ OFL, điều khoản cấm bán riêng font. Các đánh giá fit bên dưới là **suy luận**. [CC0](https://creativecommons.org/publicdomain/zero/1.0/) · [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/) · [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) · [SIL OFL](https://openfontlicense.org/open-font-license-official-text/)

| Mã | Ứng viên và giấy phép | Khả năng đưa vào game |
| --- | --- | --- |
| Q1 | Quaternius, Ultimate Guns Pack, CC0. 40 model FBX/OBJ/Blend. [Publisher](https://quaternius.com/packs/ultimategun.html) | Profile súng quen thuộc và gọn. Có thể dùng một bảng màu nhám để gần với prop bán thực tả. Cần tạo bộ xương, trục ngắm và socket tay/băng/đạn, giữ silhouette tách được AR/DMR/sniper/LMG/shotgun/sidearm. |
| Q2 | Quaternius, Sci-Fi Modular Gun Pack, CC0. Module và khẩu ráp sẵn FBX/OBJ/glTF/Blend. [Publisher](https://quaternius.com/packs/scifimodularguns.html) | Module cho phép tạo silhouette gốc riêng và dùng chung vật liệu/rig. Các thành phần sci-fi cần hạ độ tương phản với Factory. kiểm pivot và độ dài, lập animation mới cho bolt, pump và reload. |
| Q3 | Kenney, Blaster Kit, CC0. [Publisher](https://kenney.nl/assets/blaster-kit) | Phương án stylized dự phòng, hình dáng phẳng và đơn giản. Cần thêm chi tiết bề mặt và ráp scope/tay cầm mới, dùng cùng nhân vật được stylize lại để tránh lệch thẩm mỹ. |
| C1 | Quaternius, Zombie Apocalypse Kit, CC0. 4 nhân vật chơi, 20 animation mỗi nhân vật, 4 enemy. FBX/OBJ/glTF/Blend. [Publisher](https://quaternius.com/packs/zombieapocalypsekit.html) | Bộ đồng bộ operator và infected, silhouette giản lược. Dùng một palette vải, da, kim loại gần prop bán thực tả. Kiểm avatar Unity Humanoid, tỷ lệ tay và marker hitbox. Điều chỉnh hình khối để đọc Tank/Screamer/Infector. |
| C2 | Quaternius, Universal Base Characters, CC0. Sáu mẫu Humanoid, ba tỷ lệ Regular/Superhero/Teen. FBX/glTF. [Publisher](https://quaternius.com/packs/universalbasecharacters.html) | Dựng từ Regular cho người và Superhero cho Tank với trang phục/đầu tự thiết kế. Lean về bán thực tả khi thêm bề mặt phù hợp, chi phí model/skin cao hơn C1. Ghép A1, dựng lại rig tay 1P và pose đu dây. |
| C3 | Kenney, Animated Characters Protagonists, CC0. [Publisher](https://kenney.nl/assets/animated-characters-protagonists) | Rig chuyển động cơ bản và đường viền dễ đọc. Kiểu đơn giản hơn prop hiện tại. Cần thiết kế trang phục theo cùng tỷ lệ C4 nếu chọn hướng này, rồi đo lại chân, bàn tay, trọng tâm và muzzle. |
| C4 | Kenney, Animated Characters Survivors, CC0. [Publisher](https://kenney.nl/assets/animated-characters-survivors) | Có chủ đề zombie/survivor để phân biệt bộ địch cơ bản. Cần chuyển rig/animation trong Unity và tạo variant silhouette riêng cho special, kiểm lại tâm clip, hit reaction và hitbox. |
| A1 | Quaternius, Universal Animation Library, CC0. [Publisher](https://quaternius.com/packs/universalanimationlibrary.html) | Nguồn chuyển động Humanoid để retarget sang avatar mới. Kiểm pose tay, root motion và loop. Bổ sung clip gục, pose ADS, reload và animation event theo controller hiện có. |
| L1 | Naked Singularity Studio, Laboratory Cabinet Storage, CC BY 4.0, có NoAI trên listing. [Publisher](https://sketchfab.com/3d-models/laboratory-cabinet-storage-pbr-low-poly-free-6c5d3bde09dd4f55ad973d8429441190) | Tủ low-poly PBR, hình khối bề mặt gần LAB_C3, dùng cho storage hoặc làm phần chân/khung. dựng thêm bench top hay hood. Giữ hồ sơ attribution và điều khoản NoAI. |
| L2 | Quaternius, Sci-fi Essentials Kit, CC0. 60+ model gồm props, thùng, màn hình, FBX/OBJ/glTF. [Publisher](https://quaternius.com/packs/scifiessentialskit.html) | Adapt module làm thiết bị/màn và lưu trữ lab. Tinh chỉnh màu lạnh, giảm neon, thêm glass và tấm mặt cùng palette. Xác nhận tay nắm/cửa và kích thước đi lại. |
| L3 | Quaternius, Modular Sci-fi MegaKit, CC0. 270+ mesh module FBX/OBJ/glTF. [Publisher](https://quaternius.com/packs/modularscifimegakit.html) | Dựng architecture/hood bằng module. Đo lại grid, silhouette, độ sâu, collider, navmesh và tương tác. Bề mặt bán thực tả cần dựng thêm để khớp phần nhà xưởng. |
| L4 | Poly Haven, nhóm Industrial & Infrastructure, CC0. ambientCG, Metal032, CC0. [Danh mục Poly Haven](https://polyhaven.com/models/industrial-infrastructure) · [Điều khoản Poly Haven](https://polyhaven.com/license) · [Metal032](https://ambientcg.com/view?id=Metal032) · [Điều khoản ambientCG](https://docs.ambientcg.com/license/) | Nguồn mesh theo đúng loại prop và texture kim loại PBR. Chọn model cụ thể theo kích thước, tri count và pivot. Metal032 thay bề mặt chứ cần mesh có quyền sử dụng cho phần hình. Dùng pipeline Built-in để chuyển smoothness. |
| U1 | Kenney, UI Pack – Sci-Fi, CC0. [Publisher](https://kenney.nl/assets/ui-pack-sci-fi) | Frame, điều khiển và chip HUD cùng một tập, thiết lập lại border 9-slice và contrast. |
| U2 | Kenney, UI Pack, CC0. [Publisher](https://kenney.nl/assets/ui-pack) | Phù hợp button, panel phẳng và highlight. Retint cho theme hiện có, so anchor và safe area cả 1080p/4K. |
| U3 | Kenney, Game Icons, CC0. [Publisher](https://kenney.nl/assets/game-icons) | Dùng cho nhóm icon chức năng. Icon súng có thể render silhouette từ mesh được phép dùng, kiểm đọc được ở kích thước HUD nhỏ. |
| U4 | Barlow Condensed, SIL OFL 1.1. [Publisher và license](https://github.com/google/fonts/blob/main/ofl/barlowcondensed/OFL.txt) | Font hẹp, gần lượng ký tự trên một dòng. Tạo TMP SDF từ phiên bản có notice, kiểm dấu tiếng Việt, chữ số và glyph fallback. |
| U5 | Rajdhani, SIL OFL 1.1. [Publisher và license](https://github.com/google/fonts/blob/main/ofl/rajdhani/OFL.txt) | Nét vuông cho giao diện kỹ thuật. Kiểm bộ glyph và spacing, giữ fallback có nguồn cho ký tự thiếu. |
| L5 | Poly Haven, Metal Office Desk và Worn Metal Rack, từng model CC0. [Desk](https://polyhaven.com/a/metal_office_desk) · [Rack](https://polyhaven.com/a/worn_metal_rack) · [License](https://polyhaven.com/license) | Mesh bàn/kệ kim loại dùng làm phần khung thân/mặt bàn của khu lab. Cần authoring thêm chân, glass và hood có kích cỡ tương đương. |
| F1 | Kenney, Particle Pack, CC0. [Publisher](https://kenney.nl/assets/particle-pack) | Chọn texture hạt có alpha, chỉnh kích thước/tint và dựng lại prefab emitter Built-in để giữ thời lượng và mức nhìn thấy. |
| F2 | Kenney, Splat Pack, CC0. [Publisher](https://kenney.nl/assets/splat-pack) | Miếng vệt 2D để dựng decal hoặc texture alpha particle, chỉnh độ tương phản. Đánh giá overdraw ở nhiều enemy. Dùng như thành phần, cần authoring cho prefab hoàn chỉnh. |
| V1 | thebardofblasphemy, Grunts of Male Death and Pain, WAV, CC0 theo listing hiện tại. [Publisher](https://opengameart.org/content/grunts-male-death-and-pain) | Cắt các biến thể giọng đau/chết, fade ngắn theo WAV gốc. Đối chiếu trang CC0 hiện tại với phiên bản sử dụng vì comment lịch sử nhắc giấy phép cũ. |
| V2 | qubodup, 15 Vocal Male Strain/Hurt/Pain/Jump Sounds, FLAC trong archive, CC0 từ 30/08/2024. [Publisher](https://opengameart.org/content/15-vocal-male-strainhurtpainjump-sounds) | Strain/hurt ngắn, hợp cue Light/Medium và effort downed. tách vai death bằng take phù hợp, còn cần nghe và đo. |
| V3 | Nocturnal_Vanguard (AuraVoice), Female Hurt Grunts & Groans, OGG, CC0. [Publisher](https://opengameart.org/content/female-hurt-grunts-groans) | Ứng viên nữ hurt/downed, cắt và xuất mono PCM WAV. Cần nghe để đánh giá death và mức đau khác nhau. |
| V4 | mikeask, Breathing Tired, WAV, CC0. [Publisher](https://opengameart.org/content/breathing-tired) | Loop thở khi downed. Crossfade tại zero crossing, so nhịp VO và cài stop khi hồi. |
| V5 | artisticdude, Zombies Sound Pack, 24 WAV, CC0. [Publisher](https://opengameart.org/content/zombies-sound-pack) | Tiếng idle/attack/death/hurt ngắn. Chọn âm trầm hơn cho Tank và bảo toàn timing báo trước. |
| V6 | rubberduck, 80 CC0 Creature SFX, CC0. [Publisher](https://opengameart.org/content/80-cc0-creature-sfx) | Nguồn growl, roar và impact miệng cho special. Bố trí take riêng theo quái. Xuất mono phù hợp spatial mixer, đối chiếu duration gốc ở phụ lục. |
| V7 | Michel Baradari, 11 Male Human Pain/Death Sounds, CC BY 3.0. [Publisher](https://opengameart.org/content/11-male-human-paindeath-sounds) | 11 cue giọng đau/chết nam. Chọn take rõ ở mức nhẹ/nặng, trim theo marker. Giữ credit của tác giả và mô tả bản edit cùng bản phát hành. |
| S1 | Kenney, Sci-fi Sounds, CC0. [Publisher](https://kenney.nl/assets/sci-fi-sounds) | Có thể thay transient shot/blast, bổ sung lower body và tail tự tạo. Phải tách near/far/TP và so cảm giác súng bán thực tả. |
| S2 | Kenney, Impact Sounds, CC0. [Publisher](https://kenney.nl/assets/impact-sounds) | Foley kim loại/impact/footstep, nguồn OGG có thể chuyển WAV mono. Tắt loop cho click ngắn, giữ attack của cue và thử các mức impact. |
| S3 | rubberduck, 100 CC0 SFX, CC0. [Publisher](https://opengameart.org/content/100-cc0-sfx) | Có hit, glass và cửa. Cắt click/impact/interaction theo mốc thời lượng của file hiện tại. Chọn take bề mặt tương ứng. |
| S4 | Jesús Lastra, Collaboration / Shooting Sounds 001, CC BY 3.0. [Publisher](https://opengameart.org/content/collaboration-sound-effects-shooting-sounds-001) | 10 shot làm nguồn transient thay thế. Đo mức peak và so đoạn đuôi trước khi tạo các biến thể near/far/TP. Giữ credit và ghi lớp chỉnh. |
| S5 | Jesús Lastra, Collaboration / Shooting Sounds 002, CC BY 3.0. [Publisher](https://opengameart.org/content/collaboration-sound-effects-shooting-sounds-002) | 10 hiệu ứng shot/vũ khí. Thử các take có attack khác 001, tiêu chí fit riêng cho từng khẩu. Giữ credit và ghi bản mix. |
| S6 | Michel Baradari, 2 Metal Weapon Clicks, CC BY 3.0. [Publisher](https://opengameart.org/content/2-metal-weapon-clicks) | Hai cue reload/empty. Gắn click vào thời điểm rút/gài, thay slot dry-fire khi nghe phù hợp. Giữ credit và ghi đoạn cắt. |
| S7 | Kenney, Interface Sounds, CC0. [Publisher](https://kenney.nl/assets/interface-sounds) | Tick/select/menu confirm. Match thời lượng, channel và mức RMS cho bus UI. |

Với thoại và foley, chạy A/B sau khi có file được duyệt. So duration thực tế với dòng inventory, gắn cue tại cùng frame và xuất WAV PCM mono cho âm 3D. Shot near/far/remote cần thử song song cùng mix, còn loop cần nghe seam và điểm dừng. Nhà phát hành công bố format cho một số pack, định dạng/take chưa công bố vẫn cần đo từ nguồn được phép dùng. Các dòng ghi **mở** chưa đủ hai ứng viên đã xác minh và phù hợp vai trò cụ thể.

Ưu tiên thử chung C1 + Q1 hoặc C2 + Q2 với prop PBR L1/L4. C1 giảm số rig và bộ animation phải duy trì, đổi chất stylized rõ hơn. C2 giữ tỷ lệ người và cho art team tạo mặt/silhouette operator có nét riêng, đổi lại phải dựng trang phục, tay 1P và lâu hơn để ghép animator. Trong cả hai hướng, dùng lại mạng và hitbox khi kích thước khớp. Giữ khác biệt Tank to, Screamer cao dễ nhận ra nhờ đầu/thân trên, Infector có đường nét riêng. Tông bề mặt kim loại/vải và tỷ lệ chi tiết phải được duyệt bằng Game View trước khi chọn.

## Đổi nhãn và khóa vũ khí

| Khóa asset và checkpoint | Nhãn | ID súng chính |
| --- | --- | ---: |
| `Vandal` | Cinder AR | 0 |
| `Classic` | Relay 9 | — |
| `Warden` | Sable DMR | 4 |
| `Operator` | Longwatch SR | 1 |
| `Odin` | Breakwater LMG | 2 |
| `Bucky` | Bulkhead SG | 3 |

- HUD đọc nhãn từ `WeaponData.weaponName` và sprite từ chính định nghĩa đang dùng trong mỗi ô. Hai asset Relay 9 và Sable DMR trỏ đúng sprite mà HUD trước đây chọn qua nhãn. Đối chiếu với Git xác nhận đủ sáu GUID và tên nội bộ được giữ, các thay đổi YAML chỉ nằm ở sáu dòng nhãn và hai liên kết sprite. [HUDManager.cs](../Assets/FPS/Features/UI/Runtime/HUDManager.cs#L627) · [Các định nghĩa](../Assets/FPS/Features/Weapons/Content)
- Prompt của rack và pickup vũ khí phân giải `PrimaryWeaponId` qua danh sách ứng viên trên `WeaponManager.LocalInstance` rồi đọc nhãn từ asset. Hộp đạn riêng lấy nhãn từ tham chiếu `WeaponData` sẵn có. Đạn tiếp tế chiến dịch vẫn báo `Primary ammo` theo cơ chế tiếp tế súng chính trước. Hành vi nhận vũ khí và cấp đạn đi qua luồng server sẵn có. Rà soát inventory, mục tiêu và chữ “Operator” trong thông tin nhân vật cho thấy các mục đó không dùng sáu nhãn súng. [PickupItem.cs](../Assets/FPS/Features/Interaction/Runtime/PickupItem.cs#L32) · [CampaignSupply.cs](../Assets/FPS/Features/Missions/Runtime/CampaignSupply.cs#L18)
- `WeaponServerState.Capture` lưu `WeaponData.name`, còn `CampaignWeaponSave` lưu và khôi phục chuỗi khóa đó. Súng chính được chọn bằng enum byte giữ nguyên thứ tự. Probe cũng ghi tên nội bộ để giữ định dạng dữ liệu mà test client đang đọc. Kiểm tra tĩnh đối chiếu bốn tệp định nghĩa mạng và lưu trữ với Git. [WeaponServerState.cs](../Assets/FPS/Features/Weapons/Runtime/WeaponServerState.cs#L280) · [CampaignCheckpoint.cs](../Assets/FPS/Features/Missions/Runtime/CampaignCheckpoint.cs#L10) · [WeaponManager.cs](../Assets/FPS/Features/Weapons/Runtime/WeaponManager.cs#L8) · [CampaignPeerProbe.cs](../Assets/FPS/Features/Missions/Runtime/CampaignPeerProbe.cs#L235)
- Suite Edit Mode có 12 case khai báo. Các case kiểm tra asset, ID qua catalog cả bốn prefab, khóa và lượng đạn từ fixture checkpoint, sprite của cả hai ô khi đổi nhãn trong bộ nhớ, và nội dung prompt rack, pickup và đạn. [IpCreditsTests.cs](../Assets/Tests/IpCredits/Editor/IpCreditsTests.cs)

<!-- ip-credits-verification -->

### Kiểm chứng mục 4.1

- [SCENE] Save Gate chạy trước và sau lượt kiểm tra dưới khóa `fps-unity.lock`. Untitled có đường dẫn trống và sạch. Unity không lưu cảnh tạm.
- [CODE] Sau `asset_refresh`, Editor ngừng biên dịch, cập nhật asset và domain reload. Đoạn mới trong `Logs/Editor.log` có 0 dòng `error CS`.
- [TEST] Hai lượt Edit Mode dùng bộ lọc `FPS.Tests.IpCredits` và đều đạt **12/12**, 0 lỗi, 0 bỏ qua. Job `b3416a58` chạy trước kiểm tra hình ảnh. Job `55185d8b` chạy lại sau bản sửa cỡ chữ và sau khi gỡ harness tạm, với XML mới lúc 11:53:40 UTC ngày 08/12/2026. Bản biên dịch cuối có 0 dòng mới chứa `error CS`. Lần gọi Save Gate sau test hết thời gian chờ REST. Lượt gọi lại dưới khóa thành công và xác nhận mọi cảnh đang mở đều sạch ở Edit Mode. [XML Unity Test Runner](QA-Pass-2026-12-08/ip-credits/EditMode.xml)

### Kiểm chứng mục 4.2

- [PLAYTEST] Lượt `4313ae57` đo nhãn **Breakwater LMG** khoảng 240 px tại cỡ mặc định trong ô rộng 177 px. HUD nay giới hạn cỡ chữ tên súng từ hai phần ba đến mức mặc định của theme, theo chỗ trống cạnh bộ đếm đạn. [HUDManager.cs](../Assets/FPS/Features/UI/Runtime/HUDManager.cs#L328)
- [PLAYTEST] Job Play Unfocused `b1580d76` đạt **1/1**. Host solo vào pha Exploring tại Factory. Harness chuyển súng bằng luồng server, đọc prompt từ rack thật rồi đưa chuỗi vào HUD để chụp. Ở mỗi độ phân giải, test đi qua năm súng chính và Relay 9, kiểm tra chữ đang cầm, chữ cất súng và prompt rack. Mỗi nhãn hiển thị một dòng, ký tự cuối xuất hiện trong khung và TextMeshPro báo không tràn. Save Gate sau lượt chụp xác nhận cảnh sạch. [XML Play Mode](QA-Pass-2026-12-08/ip-credits/PlayMode.xml)
- [PLAYTEST] Bộ đệm Game View khi chạy nền trả ảnh đen. Bốn PNG lấy từ camera gameplay và các canvas đang chạy của host, kết xuất vào RenderTexture tạm. Đã xem trực quan khu vực HUD và prompt trong cả bốn ảnh. Harness đã được gỡ sau khi chụp. [Breakwater LMG 1080p](QA-Pass-2026-12-08/ip-credits/host-Odin-1920x1080.png) · [Breakwater LMG 4K](QA-Pass-2026-12-08/ip-credits/host-Odin-3840x2160.png) · [Sable DMR 1080p](QA-Pass-2026-12-08/ip-credits/host-Warden-1920x1080.png) · [Sable DMR 4K](QA-Pass-2026-12-08/ip-credits/host-Warden-3840x2160.png)

### Các hunk giao cho batch sở hữu tệp

Những hunk sau giữ kiểm tra vai trò dựa trên khóa và cập nhật tiêu đề clip khi nhóm tương ứng chạy lại công cụ. Probe giữ khóa cũ, do đó các kỳ vọng dựa trên `handoff.heldWeapon` và `s.heldWeapon` vẫn dùng giá trị cũ.

```diff
--- a/Assets/Tests/CampaignRadio/PlayMode/HelicopterInsertionPlayModeTests.cs
+++ b/Assets/Tests/CampaignRadio/PlayMode/HelicopterInsertionPlayModeTests.cs
@@ -162,5 +162,5 @@
                 var weapons = player.GetComponent<WeaponManager>();
                 Assert.That(weapons.ActivePrimaryWeaponId, Is.EqualTo(PrimaryWeaponId.Vandal), player.name);
-                Assert.That(weapons.GetWeapon(weapons.CurrentWeaponIndex)?.Data?.weaponName, Is.EqualTo("Vandal"), player.name);
+                Assert.That(weapons.GetWeapon(weapons.CurrentWeaponIndex)?.Data?.name, Is.EqualTo("Vandal"), player.name);
             }
             Debug.Log($"[Helicopter test] Factory server verified Vandal equipped for all {partySize} player(s) at camera handoff.");
```

```diff
--- a/Assets/Tests/Weapons/PlayMode/RecoilHostPlayTests.cs
+++ b/Assets/Tests/Weapons/PlayMode/RecoilHostPlayTests.cs
@@ -129,5 +129,5 @@
             {
                 for (int i = 0; i < weapons.WeaponCount; i++)
-                    if (weapons.GetWeapon(i)?.Data != null && weapons.GetWeapon(i).Data.weaponName == "Vandal") return i;
+                    if (weapons.GetWeapon(i)?.Data != null && weapons.GetWeapon(i).Data.name == "Vandal") return i;
                 return -1;
             }
```

```diff
--- a/Assets/Tests/Audio/PlayMode/AudioVisualCapture.cs
+++ b/Assets/Tests/Audio/PlayMode/AudioVisualCapture.cs
@@ -202,3 +202,3 @@
-            rec.Begin(key, title, null);
+            rec.Begin(key, data.weaponName, null);
             yield return Pause(0.5f);
             bool auto = data.fireMode == FireMode.Auto;
@@ -281,5 +281,5 @@
             var weapon = weapons.GetWeapon(slot);
             WeaponData data = weapon.Data;
-            rec.BeginVideo(key, title);
+            rec.BeginVideo(key, data.weaponName);
             yield return Pause(0.4f);
             weapons.SetEquippedWeaponServer(slot);
```

### Kịch bản host và client còn chờ

1. Trên hai máy hoặc hai phiên đã được phép, dùng cùng revision. Host mở **Create room**, client vào bằng mã phòng. Cả hai chọn **Ready**, host chọn **Deploy squad**. Đợi đến khi cả hai vào pha Exploring.
2. Trên mỗi máy, chuyển giữa hai ô vũ khí và quan sát cả tên đang cầm lẫn tên cất trong bốn giây đầu. Xác nhận **Cinder AR** và **Relay 9** ở lượt xuất phát. Dùng các rack trong chiến dịch để thử **Sable DMR**, **Longwatch SR**, **Breakwater LMG** và **Bulkhead SG**. Mỗi người kiểm tra chữ, sprite, vật thể mới cầm và đạn đúng loại sau khi server xác nhận.
3. Nhìn từng rack, từng pickup vũ khí và hộp đạn riêng nếu gặp. Kiểm tra prompt đọc đúng nhãn, số đạn tương ứng, và slot còn lại giữ đúng sprite. Mở bảng nhiệm vụ và inventory để kiểm tra chữ “Operator” chỉ tên vai trò nơi nó vốn được dùng.
4. Trên một profile QA, sao lưu file `cold-ledger-campaign-v1.json` và `.previous` hiện tại. Dùng bản checkpoint trước đổi nhãn đã ghi nhận súng chính và lượng đạn. Trong lần triển khai mới, trước khi hoàn thành mục tiêu Factory đầu tiên, host mở Inventory bằng phím **I** và chọn **Resume checkpoint**. Dùng cùng danh tính người chơi đã xác thực. Sau khi tải, so ID súng chính, hai khóa asset và đạn với fixture, đồng thời kiểm tra cả hai HUD hiển thị nhãn mới. Hoàn tất thì phục hồi file vừa sao lưu.
Mục 4.3 còn mở cho phiên host và client, tương tác rack/pickup qua input và tải lại checkpoint cũ trong chiến dịch. Host solo của mục 4.2 kiểm tra trình bày, còn các fixture Edit Mode kiểm tra khóa và lượng đạn cũ. Điều phối viên chạy `devkit verify` cuối vòng.

## Phụ lục đường dẫn

Mỗi mục mang mã nguồn và danh sách ứng viên của bảng trên. “Dùng bởi” nối vào chỉ mục cuối phụ lục. Dấu `—` ở cột này nghĩa là chưa tìm thấy tham chiếu GUID trực tiếp. Với WAV, cột “Độ dài” là số giây từ header PCM/RIFF, dấu `—` nghĩa là chưa đo WAV hoặc định dạng khác.


Phép quét đối chiếu **13.269** đường dẫn Git với **13.277** tệp trên đĩa, tính cả meta, và xác định **7.109** GUID. Trong **5.071** dòng cần đối chiếu quyền hoặc truy theo bản gốc, **2.706** dòng có đường dẫn tĩnh đến scene bật hoặc Resources và **2.365** dòng chưa thấy đường dẫn. Chỉ mục giữ **1.799** tệp tham chiếu trực tiếp.

| Nhóm | Đường dẫn | Có đường dẫn tĩnh | Chưa thấy đường dẫn |
| --- | ---: | ---: | ---: |
| W — Bộ vũ khí 1P/3P | 331 | 277 | 54 |
| WG — Clip ném và bộ phận liên quan | 8 | 6 | 2 |
| P — Người chơi. tay và chuyển động | 240 | 133 | 107 |
| PV — Clip giọng VALORANT | 17 | 17 | 0 |
| WA — Fire/Handling | 102 | 102 | 0 |
| XA — Giọng generic | 33 | 1 | 32 |
| XF — Bước chân. chạm đất và dry-fire | 11 | 11 | 0 |
| ET — Tank/Dante Beast | 24 | 14 | 10 |
| TA — WAV Tank và Dante | 102 | 9 | 93 |
| ES — Screamer. Infector và Copzombie | 54 | 47 | 7 |
| E — Zombie. rig và bản biến thể | 134 | 85 | 49 |
| N — CC BY-NC. LAB_C2/C3 và bản phái sinh | 82 | 12 | 70 |
| L — Kiến trúc ExperimentFacility | 87 | 29 | 58 |
| B — World và bản bake/chỉnh mesh | 2.627 | 1.792 | 835 |
| H — Trực thăng và bản dẫn xuất | 28 | 17 | 11 |
| UIW — Icon vũ khí | 7 | 6 | 1 |
| U — HUD skin. sprite và atlas | 951 | 86 | 865 |
| UF — Font và bộ atlas SDF | 9 | 9 | 0 |
| UM — Backdrop menu/lobby | 2 | 2 | 0 |
| UA — Âm thanh UI import | 9 | 4 | 5 |
| SX — Clip vũ khí cũ và Survival | 11 | 8 | 3 |
| F — Particle. máu và effect mẫu | 201 | 38 | 163 |
| X — Effect vũ khí | 1 | 1 | 0 |

<details>
<summary>W — Bộ vũ khí 1P/3P (331 tệp)</summary>

~~~text
Đường dẫn | Build tĩnh | Độ dài WAV (s) | Dùng bởi | Trạng thái Git
Assets/FPS/Features/Weapons/Content/Bucky/Animations/BuckyAnim.controller | MR | — | T0205 | Git
Assets/FPS/Features/Weapons/Content/Bucky/Animations/FP_Bucky.fbx | MR | — | T0220, T0223 | Git
Assets/FPS/Features/Weapons/Content/Bucky/Animations/GN_Bucky.fbx | MR | — | T0202 | Git
Assets/FPS/Features/Weapons/Content/Bucky/Bucky.asset | GMR | — | T0123, T0130, T0136, T0151, T1016 | Git
Assets/FPS/Features/Weapons/Content/Bucky/Bucky.fbx | GMR | — | T0205, T0206, T0243, T1016 | Git
Assets/FPS/Features/Weapons/Content/Bucky/Bucky.prefab | MR | — | T0123, T0130, T0136, T0151 | Git
Assets/FPS/Features/Weapons/Content/Bucky/Bullets/BuckyShell.prefab | GMR | — | T0203, T0205 | Git
Assets/FPS/Features/Weapons/Content/Bucky/Materials/Bullet/Bullets_Kingdom_MI.mat | GMR | — | T0204, T0205, T0206, T0243, T1016 | Git
Assets/FPS/Features/Weapons/Content/Bucky/Materials/Bullet/bullets_df.png | GMR | — | T0207 | Git
Assets/FPS/Features/Weapons/Content/Bucky/Materials/Bullet/bullets_em.png | GMR | — | T0207 | Git
Assets/FPS/Features/Weapons/Content/Bucky/Materials/Bullet/bullets_nm.png | GMR | — | T0207 | Git
Assets/FPS/Features/Weapons/Content/Bucky/Materials/Bullet/bullets_orm.png | GMR | — | T0207 | Git
Assets/FPS/Features/Weapons/Content/Bucky/Materials/Gun/Emissive_Kingdom_MI.mat | GMR | — | T0204, T0205, T0243, T1016 | Git
Assets/FPS/Features/Weapons/Content/Bucky/Materials/Gun/PumpShotgun_Kingdom_MI.mat | GMR | — | T0204, T0205, T0243, T1016 | Git
Assets/FPS/Features/Weapons/Content/Bucky/Materials/Gun/df.png | GMR | — | T0208, T0209 | Git
Assets/FPS/Features/Weapons/Content/Bucky/Materials/Gun/em.png | GMR | — | T0208, T0209 | Git
Assets/FPS/Features/Weapons/Content/Bucky/Materials/Gun/nm.png | GMR | — | T0208, T0209 | Git
Assets/FPS/Features/Weapons/Content/Bucky/Materials/Gun/orm.png | GMR | — | T0208, T0209 | Git
Assets/FPS/Features/Weapons/Content/Classic/Animations/ClassicAnim.controller | MR | — | T0215 | Git
Assets/FPS/Features/Weapons/Content/Classic/Animations/FP_Classic.fbx | MR | — | T0220, T0223 | Git
Assets/FPS/Features/Weapons/Content/Classic/Animations/GN_Classic.fbx | MR | — | T0211 | Git
Assets/FPS/Features/Weapons/Content/Classic/Bullet/ClassicBullet.prefab | GMR | — | T0213, T0215 | Git
Assets/FPS/Features/Weapons/Content/Classic/Classic.asset | GMR | — | T0123, T0130, T0136, T0151, T0215, T1016 | Git
Assets/FPS/Features/Weapons/Content/Classic/Classic.fbx | GMR | — | T0212, T0215, T0253, T1016 | Git
Assets/FPS/Features/Weapons/Content/Classic/Classic.prefab | MR | — | T0123, T0130, T0136, T0151 | Git
Assets/FPS/Features/Weapons/Content/Classic/Materials/Bullet/Bullets_S0_MI.001.mat | GMR | — | T0212, T0214, T0215, T0253, T1016 | Git
Assets/FPS/Features/Weapons/Content/Classic/Materials/Bullet/bullets_df.png | GMR | — | T0216 | Git
Assets/FPS/Features/Weapons/Content/Classic/Materials/Bullet/bullets_em.png | GMR | — | T0216 | Git
Assets/FPS/Features/Weapons/Content/Classic/Materials/Bullet/bullets_nm.png | GMR | — | T0216 | Git
Assets/FPS/Features/Weapons/Content/Classic/Materials/Bullet/bullets_orm.png | GMR | — | T0216 | Git
Assets/FPS/Features/Weapons/Content/Classic/Materials/Decal/1P_Infantry2__Decals_MI.mat | GMR | — | T0214, T0215, T0253, T1016 | Git
Assets/FPS/Features/Weapons/Content/Classic/Materials/Decal/decals_alpha.png | GMR | — | T0217 | Git
Assets/FPS/Features/Weapons/Content/Classic/Materials/Decal/decals_brown_df.png | - | — | — | Git
Assets/FPS/Features/Weapons/Content/Classic/Materials/Decal/decals_grey_df.png | GMR | — | T0217 | Git
Assets/FPS/Features/Weapons/Content/Classic/Materials/Decal/decals_nm.png | GMR | — | T0217 | Git
Assets/FPS/Features/Weapons/Content/Classic/Materials/Gun/1P_Infantry2_Tritium_MI.mat | GMR | — | T0214, T0215, T0253, T1016 | Git
Assets/FPS/Features/Weapons/Content/Classic/Materials/Gun/BasePistol_Infantry2_MI.mat | GMR | — | T0214, T0215, T0253, T1016 | Git
Assets/FPS/Features/Weapons/Content/Classic/Materials/Gun/df.png | GMR | — | T0218, T0219 | Git
Assets/FPS/Features/Weapons/Content/Classic/Materials/Gun/em.png | GMR | — | T0218, T0219 | Git
Assets/FPS/Features/Weapons/Content/Classic/Materials/Gun/nm.png | GMR | — | T0218, T0219 | Git
Assets/FPS/Features/Weapons/Content/Classic/Materials/Gun/orm.png | GMR | — | T0218, T0219 | Git
Assets/FPS/Features/Weapons/Content/FirstPerson/FPAnim.controller | - | — | — | Git
Assets/FPS/Features/Weapons/Content/FirstPerson/Normalized/Bucky/Bucky_Equip_Timing.anim | MR | — | T0220, T0223 | Git
Assets/FPS/Features/Weapons/Content/FirstPerson/Normalized/Classic/Classic_Equip_Timing.anim | MR | — | T0220, T0223 | Git
Assets/FPS/Features/Weapons/Content/FirstPerson/Normalized/Classic/Classic_Reload_Timing.anim | MR | — | T0220, T0223 | Git
Assets/FPS/Features/Weapons/Content/FirstPerson/Normalized/Odin/Odin_Equip_Timing.anim | MR | — | T0220, T0223 | Git
Assets/FPS/Features/Weapons/Content/FirstPerson/Normalized/Operator/Operator_Equip_Timing.anim | MR | — | T0220, T0223 | Git
Assets/FPS/Features/Weapons/Content/FirstPerson/Normalized/Operator/Operator_Reload_Timing.anim | MR | — | T0220, T0223 | Git
Assets/FPS/Features/Weapons/Content/FirstPerson/Normalized/Vandal/Vandal_Equip.anim | - | — | — | Git
Assets/FPS/Features/Weapons/Content/FirstPerson/Normalized/Vandal/Vandal_Equip_Timing.anim | MR | — | T0220, T0223 | Git
Assets/FPS/Features/Weapons/Content/FirstPerson/Normalized/Vandal/Vandal_Fire.anim | MR | — | T0220, T0223 | Git
Assets/FPS/Features/Weapons/Content/FirstPerson/Normalized/Vandal/Vandal_Idle.anim | MR | — | T0220, T0223 | Git
Assets/FPS/Features/Weapons/Content/FirstPerson/Normalized/Vandal/Vandal_Inspect.anim | MR | — | T0220, T0223 | Git
Assets/FPS/Features/Weapons/Content/FirstPerson/Normalized/Vandal/Vandal_Reload.anim | MR | — | T0220, T0223 | Git
Assets/FPS/Features/Weapons/Content/Odin/Animation/FP_Odin.fbx | MR | — | T0220, T0223 | Git
Assets/FPS/Features/Weapons/Content/Odin/Animation/GN_Odin.fbx | MR | — | T0224 | Git
Assets/FPS/Features/Weapons/Content/Odin/Animation/OdinAnim.controller | MR | — | T0231 | Git
Assets/FPS/Features/Weapons/Content/Odin/Materials/BulletMaterial/Bullets_S0_MI.mat | GMR | — | T0230, T0231, T0266, T1016 | Git
Assets/FPS/Features/Weapons/Content/Odin/Materials/BulletMaterial/bullets_df.png | GMR | — | T0225 | Git
Assets/FPS/Features/Weapons/Content/Odin/Materials/BulletMaterial/bullets_em.png | GMR | — | T0225 | Git
Assets/FPS/Features/Weapons/Content/Odin/Materials/BulletMaterial/bullets_nm.png | GMR | — | T0225 | Git
Assets/FPS/Features/Weapons/Content/Odin/Materials/BulletMaterial/bullets_orm.png | GMR | — | T0225 | Git
Assets/FPS/Features/Weapons/Content/Odin/Materials/GunMaterial/HMG_S0_MI.mat | GMR | — | T0230, T0231, T0266, T1016 | Git
Assets/FPS/Features/Weapons/Content/Odin/Materials/GunMaterial/Tritium_MI.mat | GMR | — | T0230, T0231, T0266, T1016 | Git
Assets/FPS/Features/Weapons/Content/Odin/Materials/GunMaterial/df.png | GMR | — | T0226, T0227 | Git
Assets/FPS/Features/Weapons/Content/Odin/Materials/GunMaterial/em.png | GMR | — | T0226 | Git
Assets/FPS/Features/Weapons/Content/Odin/Materials/GunMaterial/nm.png | GMR | — | T0226, T0227 | Git
Assets/FPS/Features/Weapons/Content/Odin/Materials/GunMaterial/orm.png | GMR | — | T0226, T0227 | Git
Assets/FPS/Features/Weapons/Content/Odin/Materials/RedDot/Reddot_S0_MI.mat | GMR | — | T0230, T0231, T0266, T1016 | Git
Assets/FPS/Features/Weapons/Content/Odin/Materials/RedDot/reddot_df.png | GMR | — | T0228 | Git
Assets/FPS/Features/Weapons/Content/Odin/Materials/RedDot/reddot_em.png | GMR | — | T0228 | Git
Assets/FPS/Features/Weapons/Content/Odin/Materials/RedDot/reddot_nm.png | GMR | — | T0228 | Git
Assets/FPS/Features/Weapons/Content/Odin/Materials/RedDot/reddot_orm.png | GMR | — | T0228 | Git
Assets/FPS/Features/Weapons/Content/Odin/Odin.asset | GMR | — | T0123, T0130, T0136, T0151, T1016 | Git
Assets/FPS/Features/Weapons/Content/Odin/Odin.fbx | GMR | — | T0231, T0266, T1016 | Git
Assets/FPS/Features/Weapons/Content/Odin/Odin.prefab | MR | — | T0123, T0130, T0136, T0151 | Git
Assets/FPS/Features/Weapons/Content/Operator/Animation/HandOperatorAnimation.fbx | MR | — | T0220, T0223 | Git
Assets/FPS/Features/Weapons/Content/Operator/Animation/Operator.controller | MR | — | T0240 | Git
Assets/FPS/Features/Weapons/Content/Operator/Animation/OperatorAnimation.fbx | MR | — | T0232 | Git
Assets/FPS/Features/Weapons/Content/Operator/Bullet/OperatorBullet.prefab | GMR | — | T0238, T0240 | Git
Assets/FPS/Features/Weapons/Content/Operator/BulletMaterial/Bullets_Assault_MI.mat | GMR | — | T0233, T0239, T0240, T0276, T1016 | Git
Assets/FPS/Features/Weapons/Content/Operator/BulletMaterial/bullets_df.png | GMR | — | T0234 | Git
Assets/FPS/Features/Weapons/Content/Operator/BulletMaterial/bullets_em.png | GMR | — | T0234 | Git
Assets/FPS/Features/Weapons/Content/Operator/BulletMaterial/bullets_nm.png | GMR | — | T0234 | Git
Assets/FPS/Features/Weapons/Content/Operator/Decal/1P3P_Weapon_Cheap_Transparent_MI.mat | GMR | — | T0239, T0240, T0276, T1016 | Git
Assets/FPS/Features/Weapons/Content/Operator/Decal/decals_alpha.png | - | — | — | Git
Assets/FPS/Features/Weapons/Content/Operator/Decal/decals_df.png | - | — | — | Git
Assets/FPS/Features/Weapons/Content/Operator/Decal/decals_nm.png | - | — | — | Git
Assets/FPS/Features/Weapons/Content/Operator/GlassMaterial/Boltsniper_S0_Glass_MI.001.mat | GMR | — | T0239, T0240, T0276, T1016 | Git
Assets/FPS/Features/Weapons/Content/Operator/GlassMaterial/glass_df.png | GMR | — | T0235 | Git
Assets/FPS/Features/Weapons/Content/Operator/GlassMaterial/glass_em.png | GMR | — | T0235 | Git
Assets/FPS/Features/Weapons/Content/Operator/GlassMaterial/glass_nm.png | GMR | — | T0235 | Git
Assets/FPS/Features/Weapons/Content/Operator/GlassMaterial/glass_orm.png | GMR | — | T0235 | Git
Assets/FPS/Features/Weapons/Content/Operator/GunMaterial/BoltSniper_Assault_MI.001.mat | GMR | — | T0239, T0240, T0276, T1016 | Git
Assets/FPS/Features/Weapons/Content/Operator/GunMaterial/BoltSniper_Assault_MI.mat | GMR | — | T0239, T0240, T0276, T1016 | Git
Assets/FPS/Features/Weapons/Content/Operator/GunMaterial/df.png | GMR | — | T0236, T0237 | Git
Assets/FPS/Features/Weapons/Content/Operator/GunMaterial/em.png | GMR | — | T0236, T0237 | Git
Assets/FPS/Features/Weapons/Content/Operator/GunMaterial/nm.png | GMR | — | T0236, T0237 | Git
Assets/FPS/Features/Weapons/Content/Operator/GunMaterial/orm.png | GMR | — | T0236, T0237 | Git
Assets/FPS/Features/Weapons/Content/Operator/Operator.asset | GMR | — | T0123, T0130, T0136, T0151, T1016 | Git
Assets/FPS/Features/Weapons/Content/Operator/Operator.fbx | GMR | — | T0233, T0240, T0276, T1016 | Git
Assets/FPS/Features/Weapons/Content/Operator/Operator.prefab | MR | — | T0123, T0130, T0136, T0151 | Git
Assets/FPS/Features/Weapons/Content/Operator/Scope/HUDScope.png | GMR | — | T0238 | Git
Assets/FPS/Features/Weapons/Content/Operator/ScopeMaterial/BoltSniper_Assault_Scope_MI.mat | GMR | — | T0239, T0240, T0276, T1016 | Git
Assets/FPS/Features/Weapons/Content/Operator/ScopeMaterial/scope_df.png | GMR | — | T0241 | Git
Assets/FPS/Features/Weapons/Content/Operator/ScopeMaterial/scope_em.png | GMR | — | T0241 | Git
Assets/FPS/Features/Weapons/Content/Operator/ScopeMaterial/scope_nm.png | GMR | — | T0241 | Git
Assets/FPS/Features/Weapons/Content/Operator/ScopeMaterial/scope_orm.png | GMR | — | T0241 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Bucky/BrimstoneBucky_GenericPathBound.controller | MR | — | T0123 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Bucky/Brimstone_TP_Core_PumpShotgun_S0_Equip_UB_6ba5c2e1_PathBound.anim | MR | — | T0242 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Bucky/Brimstone_TP_Core_PumpShotgun_S0_Fire_UB_980c955b_PathBound.anim | MR | — | T0242 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Bucky/Brimstone_TP_Core_PumpShotgun_S0_IdlePose_UB_4b8bc28c_PathBound.anim | MR | — | T0242 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Bucky/Brimstone_TP_Core_PumpShotgun_S0_Reload_UB_14352b2a_PathBound.anim | MR | — | T0242 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Bucky/Bucky3P.prefab | GMR | — | T0123, T0130, T0136, T0151, T1016 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Bucky/Bucky3P_Body.controller | - | — | — | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Bucky/Bucky3P_Gun.controller | GMR | — | T0243 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Bucky/CloveBucky3P_GNTP.controller | MR | — | T0123, T0130, T0136, T0151 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Bucky/CloveBucky3P_StaticPose.anim | - | — | — | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Bucky/CloveBucky3P_StaticPose__682188985f3068e458fa7a24cf3e61d4_AuthoredRoot.anim | GMR | — | T0245, T0246 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Bucky/CloveBucky_GenericPathBound.controller | MR | — | T0130, T0136, T0151 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Bucky/GN_Core_Skeleton.001_GNTP_Core_PumpShotgun_S0_Equip__5a8e3f3822e4767478159e17b498705c_AuthoredRoot.anim | GMR | — | T0245, T0246 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Bucky/GN_Core_Skeleton.001_GNTP_Core_PumpShotgun_S0_Fire__4747d7e1672e5594fb986a1b78bdfceb_AuthoredRoot.anim | GMR | — | T0245, T0246 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Bucky/GN_Core_Skeleton.001_GNTP_Core_PumpShotgun_S0_Reload__e3dff418c7e3c1d41a61c49cde5fcff7_AuthoredRoot.anim | GMR | — | T0245, T0246 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Bucky/TP_Core_PumpShotgun_S0_Equip_UB.fbx | - | — | T0244 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Bucky/TP_Core_PumpShotgun_S0_Equip_UB_6ba5c2e1_PathBound.anim | MR | — | T0247 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Bucky/TP_Core_PumpShotgun_S0_Fire_UB.fbx | - | — | T0244 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Bucky/TP_Core_PumpShotgun_S0_Fire_UB_980c955b_PathBound.anim | MR | — | T0247 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Bucky/TP_Core_PumpShotgun_S0_IdlePose_UB.fbx | - | — | T0244 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Bucky/TP_Core_PumpShotgun_S0_IdlePose_UB_4b8bc28c_PathBound.anim | MR | — | T0247 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Bucky/TP_Core_PumpShotgun_S0_Reload_UB.fbx | - | — | T0244 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Bucky/TP_Core_PumpShotgun_S0_Reload_UB_14352b2a_PathBound.anim | MR | — | T0247 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Classic/BrimstoneClassic_GenericPathBound.controller | MR | — | T0123 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Classic/Brimstone_TP_Core_BasePistol_S0_Equip_UB_6d2c3ab5_PathBound.anim | MR | — | T0252 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Classic/Brimstone_TP_Core_BasePistol_S0_FireAdd_UB_64733245_PathBound.anim | MR | — | T0252 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Classic/Brimstone_TP_Core_BasePistol_S0_IdlePose_59d6ee76_PathBound.anim | MR | — | T0252 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Classic/Brimstone_TP_Core_BasePistol_S0_IdlePose_UB_50dea502_PathBound.anim | MR | — | T0252 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Classic/Brimstone_TP_Core_BasePistol_S0_Reload_UB_aab3086f_PathBound.anim | MR | — | T0252 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Classic/Classic3P.prefab | MR | — | T0123, T0130, T0136, T0151 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Classic/Classic3P_Body.controller | - | — | — | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Classic/Classic3P_Gun.controller | MR | — | T0253 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Classic/CloveClassic3P_GNTP.controller | MR | — | T0123, T0130, T0136, T0151 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Classic/CloveClassic3P_StaticPose.anim | - | — | — | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Classic/CloveClassic3P_StaticPose__52475be58d88c2d4d9d7053eb174e0d8_AuthoredRoot.anim | MR | — | T0255, T0256 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Classic/CloveClassic_GenericPathBound.controller | MR | — | T0130, T0136, T0151 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Classic/GN_Core_Skeleton.001_GNTP_Core_BasePistol_S0_Reload__eda13af5f758c2e4e916c27814ae4046_AuthoredRoot.anim | MR | — | T0255, T0256 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Classic/TP_Core_BasePistol_S0_Equip_UB.fbx | - | — | T0254 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Classic/TP_Core_BasePistol_S0_Equip_UB_6d2c3ab5_PathBound.anim | MR | — | T0257 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Classic/TP_Core_BasePistol_S0_FireAdd_UB.fbx | - | — | T0254 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Classic/TP_Core_BasePistol_S0_FireAdd_UB_64733245_PathBound.anim | MR | — | T0257 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Classic/TP_Core_BasePistol_S0_IdlePose.fbx | - | — | T0254 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Classic/TP_Core_BasePistol_S0_IdlePose_59d6ee76_PathBound.anim | MR | — | T0257 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Classic/TP_Core_BasePistol_S0_IdlePose_UB.fbx | - | — | T0254 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Classic/TP_Core_BasePistol_S0_IdlePose_UB_50dea502_PathBound.anim | MR | — | T0257 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Classic/TP_Core_BasePistol_S0_Reload_UB.fbx | - | — | T0254 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Classic/TP_Core_BasePistol_S0_Reload_UB_aab3086f_PathBound.anim | MR | — | T0257 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Odin/BrimstoneOdin_GenericPathBound.controller | MR | — | T0123 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Odin/Brimstone_TP_Core_HMG_S0_Equip_UB_7702749f_PathBound.anim | MR | — | T0263 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Odin/Brimstone_TP_Core_HMG_S0_FireAdd_Montage_8ff8f3b4_PathBound.anim | MR | — | T0263 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Odin/Brimstone_TP_Core_HMG_S0_IdlePose_UB_45927964_PathBound.anim | MR | — | T0263 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Odin/Brimstone_TP_Core_HMG_S0_Reload_UB_81efd31f_PathBound.anim | MR | — | T0263 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Odin/CloveOdin3P_StaticPose.anim | GMR | — | T0264, T0268 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Odin/CloveOdin3P_ThirdPersonGun.controller | MR | — | T0123, T0130, T0136, T0151 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Odin/CloveOdin_GenericPathBound.controller | MR | — | T0130, T0136, T0151 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Odin/Odin3P.prefab | GMR | — | T0123, T0130, T0136, T0151, T1016 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Odin/Odin3P_Body.controller | - | — | — | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Odin/Odin3P_Gun.controller | GMR | — | T0266 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Odin/TP_Core_HMG_S0_Equip_UB.fbx | - | — | T0267 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Odin/TP_Core_HMG_S0_Equip_UB_7702749f_PathBound.anim | MR | — | T0265 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Odin/TP_Core_HMG_S0_FireAdd_Montage.fbx | - | — | T0267 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Odin/TP_Core_HMG_S0_FireAdd_Montage_8ff8f3b4_PathBound.anim | MR | — | T0265 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Odin/TP_Core_HMG_S0_IdlePose_UB.fbx | - | — | T0267 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Odin/TP_Core_HMG_S0_IdlePose_UB_45927964_PathBound.anim | MR | — | T0265 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Odin/TP_Core_HMG_S0_Reload_UB.fbx | - | — | T0267 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Odin/TP_Core_HMG_S0_Reload_UB_81efd31f_PathBound.anim | MR | — | T0265 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/BrimstoneOperator_GenericPathBound.controller | MR | — | T0123 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/BrimstoneOperator_GenericUpperBody.mask | MR | — | T0273 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/BrimstoneOperator_GenericUpperBodyNoFingers.mask | MR | — | T0273 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/Brimstone_Operator_Aim_PathBound.anim | MR | — | T0273 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/Brimstone_Operator_Equip_PathBound.anim | MR | — | T0273 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/Brimstone_Operator_Fire_PathBound.anim | MR | — | T0273 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/Brimstone_Operator_Hold_PathBound.anim | MR | — | T0273 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/Brimstone_Operator_LandAdd_PathBound.anim | MR | — | T0273 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/Brimstone_Operator_Reload_PathBound.anim | MR | — | T0273 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/CloveOperator3P_GNTP.controller | MR | — | T0123, T0130, T0136, T0151 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/CloveOperator3P_StaticPose.anim | - | — | — | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/CloveOperator3P_StaticPose__d7dcbd4fe4d7edf4283270fc79323db6_AuthoredRoot.anim | GMR | — | T0274, T0278 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/CloveOperatorAimPose.anim | - | — | T0277 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/CloveOperator_GenericPathBound.controller | MR | — | T0130, T0136, T0151 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/CloveOperator_GenericUpperBody.mask | MR | — | T0275 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/CloveOperator_GenericUpperBodyNoFingers.mask | MR | — | T0275 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/GNTP_Core_Boltsniper_S0_Fire.fbx | GMR | — | T0274, T0278 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/GN_Core_Skeleton.001_GNTP_Core_Boltsniper_S0_Equip__1bb8861bb081f574081054d3ea4b3700_AuthoredRoot.anim | GMR | — | T0274, T0278 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/GN_Core_Skeleton.001_GNTP_Core_Boltsniper_S0_Fire__20d81655884f4c643893be20264971cc_AuthoredRoot.anim | - | — | — | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/GN_Core_Skeleton.001_GNTP_Core_Boltsniper_S0_Reload__c0b601b4ce018b14ea3505539450ed87_AuthoredRoot.anim | GMR | — | T0274, T0278 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/Operator3P.prefab | GMR | — | T0123, T0130, T0136, T0151, T1016 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/Operator3P_Body.controller | - | — | — | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/Operator3P_Gun.controller | GMR | — | T0276 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/Operator_Aim_PathBound.anim | MR | — | T0275 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/Operator_Equip_PathBound.anim | MR | — | T0275 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/Operator_Fall_PathBound.anim | MR | — | T0275 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/Operator_Fire_PathBound.anim | MR | — | T0275 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/Operator_Hold_PathBound.anim | MR | — | T0275 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/Operator_Idle_PathBound.anim | MR | — | T0275 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/Operator_JumpAdd_PathBound.anim | MR | — | T0275 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/Operator_Jump_PathBound.anim | MR | — | T0275 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/Operator_LandAdd_PathBound.anim | MR | — | T0275 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/Operator_Land_PathBound.anim | MR | — | T0275 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/Operator_Reload_PathBound.anim | MR | — | T0275 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/Operator_RunAdd_PathBound.anim | MR | — | T0275 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/Operator_Run_PathBound.anim | MR | — | T0275 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/Operator_WalkAdd_PathBound.anim | MR | — | T0275 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/Operator_Walk_PathBound.anim | MR | — | T0275 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/TP_Core_Boltsniper_S0_Equip_UB.fbx | - | — | T0277 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/TP_Core_Boltsniper_S0_Fire_UB.fbx | - | — | T0277 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/TP_Core_Boltsniper_S0_IdlePose_UB.fbx | - | — | T0277 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/TP_Core_Boltsniper_S0_Reload_UB.fbx | - | — | T0277 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Vandal/BrimstoneVandal_GenericPathBound.controller | MR | — | T0123 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Vandal/Brimstone_TP_Core_AK_S0_Equip_UB_6d8d3d9c_PathBound.anim | MR | — | T0283 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Vandal/Brimstone_TP_Core_AK_S0_FireAdd_Montage_d46851df_PathBound.anim | MR | — | T0283, T0292 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Vandal/Brimstone_TP_Core_AK_S0_IdlePose_UB_be39d4f4_PathBound.anim | MR | — | T0283, T0292 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Vandal/Brimstone_TP_Core_AK_S0_Reload_UB_c3e94e17_PathBound.anim | MR | — | T0283 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Vandal/Brimstone_Vandal_Aim_PathBound.anim | MR | — | T0283 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Vandal/CloveVandal3P_GNTP.controller | MR | — | T0123, T0130, T0136, T0151 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Vandal/CloveVandal3P_StaticPose.anim | - | — | — | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Vandal/CloveVandal3P_StaticPose__7d010fd9a2a651c448e3910653f94275_AuthoredRoot.anim | GMR | — | T0284, T0291 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Vandal/CloveVandal_GenericPathBound.controller | MR | — | T0130, T0136, T0151 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Vandal/Clove_Vandal_Aim_PathBound.anim | MR | — | T0285 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Vandal/GN_Core_Skeleton.001_GNTP_Core_AK_S0_Reload__a10d8d448f3db964e8113760230c8500_AuthoredRoot.anim | GMR | — | T0284, T0291 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Vandal/TP_Core_AK_S0_Equip_UB.fbx | - | — | T0059 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Vandal/TP_Core_AK_S0_Equip_UB_6d8d3d9c_PathBound.anim | MR | — | T0285 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Vandal/TP_Core_AK_S0_FireAdd_Montage.fbx | - | — | T0059 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Vandal/TP_Core_AK_S0_FireAdd_Montage_d46851df_PathBound.anim | MR | — | T0285, T0293 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Vandal/TP_Core_AK_S0_IdlePose_UB.fbx | - | — | T0059 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Vandal/TP_Core_AK_S0_IdlePose_UB_be39d4f4_PathBound.anim | MR | — | T0285, T0293 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Vandal/TP_Core_AK_S0_Reload_UB.fbx | - | — | T0059 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Vandal/TP_Core_AK_S0_Reload_UB_c3e94e17_PathBound.anim | MR | — | T0285 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Vandal/Vandal3P.prefab | GMR | — | T0123, T0130, T0136, T0151, T1016 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Vandal/Vandal3P_Gun.controller | GMR | — | T0290 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Warden/BrimstoneWarden_GenericPathBound.controller | MR | — | T0123 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Warden/Brimstone_Warden_Aim.anim | MR | — | T0292 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Warden/Brimstone_Warden_Equip.anim | MR | — | T0292 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Warden/Brimstone_Warden_Hold.anim | MR | — | T0292 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Warden/Brimstone_Warden_Reload.anim | MR | — | T0292 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Warden/CloveWarden_GenericPathBound.controller | MR | — | T0130, T0136, T0151 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Warden/Clove_Warden_Aim.anim | MR | — | T0293 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Warden/Clove_Warden_Equip.anim | MR | — | T0293 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Warden/Clove_Warden_Hold.anim | MR | — | T0293 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Warden/Clove_Warden_Reload.anim | MR | — | T0293 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Warden/GNTP_Core_BattleRifle_S0_Equip.fbx | - | — | — | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Warden/GNTP_Core_BattleRifle_S0_Equip_Montage.fbx | - | — | — | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Warden/GNTP_Core_BattleRifle_S0_Reload.fbx | - | — | — | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Warden/GNTP_Core_BattleRifle_S0_Reload_Montage.fbx | - | — | — | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Warden/TP_Core_BattleRifle_S0_AltIdlePose.fbx | - | — | — | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Warden/TP_Core_BattleRifle_S0_CrouchIdlePose.fbx | - | — | — | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Warden/TP_Core_BattleRifle_S0_Crouch_AltIdlePose_UB.fbx | - | — | — | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Warden/TP_Core_BattleRifle_S0_Equip_LB.fbx | - | — | — | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Warden/TP_Core_BattleRifle_S0_Equip_Montage.fbx | - | — | — | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Warden/TP_Core_BattleRifle_S0_Equip_UB.fbx | - | — | — | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Warden/TP_Core_BattleRifle_S0_IdlePose_UB.fbx | - | — | — | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Warden/TP_Core_BattleRifle_S0_Reload_LB.fbx | - | — | — | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Warden/TP_Core_BattleRifle_S0_Reload_Montage.fbx | - | — | — | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Warden/TP_Core_BattleRifle_S0_Reload_UB.fbx | - | — | — | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Warden/Warden3P_Gun.controller | GMR | — | T0123, T0130, T0136, T0151, T0295 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Warden/Warden3P_Gun_Equip.anim | GMR | — | T0294 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Warden/Warden3P_Gun_Idle.anim | GMR | — | T0294 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Warden/Warden3P_Gun_Reload.anim | GMR | — | T0294 | Git
Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Warden/Warden_3P.prefab | GMR | — | T0123, T0130, T0136, T0151, T1016 | Git
Assets/FPS/Features/Weapons/Content/Vandal/Animation/FP_Vandal.fbx | - | — | — | Git
Assets/FPS/Features/Weapons/Content/Vandal/Animation/GN_Vandal.fbx | MR | — | T0296 | Git
Assets/FPS/Features/Weapons/Content/Vandal/Animation/VandalAnim.controller | MR | — | T0306 | Git
Assets/FPS/Features/Weapons/Content/Vandal/Bullet/VandalOdinBullet.prefab | GMR | — | T0229, T0231, T0304, T0306, T0312 | Git
Assets/FPS/Features/Weapons/Content/Vandal/Materials/Bullet/Bullets_S0_MI.001.mat | GMR | — | T0290, T0297, T0305, T0306, T1016 | Git
Assets/FPS/Features/Weapons/Content/Vandal/Materials/Bullet/bullets_df.png | GMR | — | T0298 | Git
Assets/FPS/Features/Weapons/Content/Vandal/Materials/Bullet/bullets_em.png | GMR | — | T0298 | Git
Assets/FPS/Features/Weapons/Content/Vandal/Materials/Bullet/bullets_nm.png | GMR | — | T0298 | Git
Assets/FPS/Features/Weapons/Content/Vandal/Materials/Bullet/bullets_orm.png | GMR | — | T0298 | Git
Assets/FPS/Features/Weapons/Content/Vandal/Materials/Decal/1P_Infantry2_Decals_Brown_MI.mat | GMR | — | T0290, T0305, T0306, T1016 | Git
Assets/FPS/Features/Weapons/Content/Vandal/Materials/Decal/1P_Infantry2__Decals_MI.mat | GMR | — | T0290, T0305, T0306, T1016 | Git
Assets/FPS/Features/Weapons/Content/Vandal/Materials/Decal/decals_alpha.png | GMR | — | T0299 | Git
Assets/FPS/Features/Weapons/Content/Vandal/Materials/Decal/decals_brown_df.png | GMR | — | T0300 | Git
Assets/FPS/Features/Weapons/Content/Vandal/Materials/Decal/decals_grey_df.png | - | — | — | Git
Assets/FPS/Features/Weapons/Content/Vandal/Materials/Decal/decals_nm.png | GMR | — | T0299, T0300 | Git
Assets/FPS/Features/Weapons/Content/Vandal/Materials/Gun/AK_Infantry2_MI.001.mat | GMR | — | T0290, T0305, T0306, T1016 | Git
Assets/FPS/Features/Weapons/Content/Vandal/Materials/Gun/AK_Infantry2_MI.mat | GMR | — | T0290, T0305, T0306, T1016 | Git
Assets/FPS/Features/Weapons/Content/Vandal/Materials/Gun/def_df.png | GMR | — | T0301, T0302 | Git
Assets/FPS/Features/Weapons/Content/Vandal/Materials/Gun/def_em.png | GMR | — | T0301, T0302 | Git
Assets/FPS/Features/Weapons/Content/Vandal/Materials/Gun/def_nm.png | GMR | — | T0301, T0302 | Git
Assets/FPS/Features/Weapons/Content/Vandal/Materials/Gun/def_orm.png | GMR | — | T0301, T0302 | Git
Assets/FPS/Features/Weapons/Content/Vandal/Materials/RedDot/RedDot_Infantry2_MI.mat | GMR | — | T0290, T0305, T0306, T1016 | Git
Assets/FPS/Features/Weapons/Content/Vandal/Materials/RedDot/reddot_df.png | GMR | — | T0303 | Git
Assets/FPS/Features/Weapons/Content/Vandal/Materials/RedDot/reddot_em.png | GMR | — | T0303 | Git
Assets/FPS/Features/Weapons/Content/Vandal/Materials/RedDot/reddot_nm.png | GMR | — | T0303 | Git
Assets/FPS/Features/Weapons/Content/Vandal/Materials/RedDot/reddot_orm.png | GMR | — | T0303 | Git
Assets/FPS/Features/Weapons/Content/Vandal/Vandal.asset | GMR | — | T0123, T0130, T0136, T0151, T0306, T1016 | Git
Assets/FPS/Features/Weapons/Content/Vandal/Vandal.fbx | GMR | — | T0290, T0297, T0306, T1016 | Git
Assets/FPS/Features/Weapons/Content/Vandal/Vandal.prefab | MR | — | T0123, T0130, T0136, T0151 | Git
Assets/FPS/Features/Weapons/Content/Warden/Animation/FP_Warden.fbx | MR | — | T0223 | Git
Assets/FPS/Features/Weapons/Content/Warden/Animation/GN_Warden.fbx | MR | — | T0307 | Git
Assets/FPS/Features/Weapons/Content/Warden/Animation/WardenAnim.controller | MR | — | T0313 | Git
Assets/FPS/Features/Weapons/Content/Warden/Animation/Warden_GN_Idle_Rest.anim | MR | — | T0307 | Git
Assets/FPS/Features/Weapons/Content/Warden/BattleRifleDefaultRecoil.asset | MR | — | T0312 | Git
Assets/FPS/Features/Weapons/Content/Warden/Material/bullet/WardenBullet.mat | GMR | — | T0295, T0313 | Git
Assets/FPS/Features/Weapons/Content/Warden/Material/bullet/bullets_df.png | GMR | — | T0308 | Git
Assets/FPS/Features/Weapons/Content/Warden/Material/bullet/bullets_em.png | GMR | — | T0308 | Git
Assets/FPS/Features/Weapons/Content/Warden/Material/bullet/bullets_nm.png | GMR | — | T0308 | Git
Assets/FPS/Features/Weapons/Content/Warden/Material/bullet/bullets_orm.png | GMR | — | T0308 | Git
Assets/FPS/Features/Weapons/Content/Warden/Material/bullet/metallic_smoothness.png | GMR | — | T0308 | Git
Assets/FPS/Features/Weapons/Content/Warden/Material/glass/WardenGlass.mat | GMR | — | T0295, T0313 | Git
Assets/FPS/Features/Weapons/Content/Warden/Material/glass/glass_df.png | GMR | — | T0309 | Git
Assets/FPS/Features/Weapons/Content/Warden/Material/glass/glass_em.png | - | — | — | Git
Assets/FPS/Features/Weapons/Content/Warden/Material/glass/glass_nm.png | GMR | — | T0309 | Git
Assets/FPS/Features/Weapons/Content/Warden/Material/glass/glass_orm.png | GMR | — | T0309 | Git
Assets/FPS/Features/Weapons/Content/Warden/Material/glass/metallic_smoothness.png | GMR | — | T0309 | Git
Assets/FPS/Features/Weapons/Content/Warden/Material/gun/Warden.mat | GMR | — | T0295, T0313 | Git
Assets/FPS/Features/Weapons/Content/Warden/Material/gun/df.png | GMR | — | T0310 | Git
Assets/FPS/Features/Weapons/Content/Warden/Material/gun/metallic_smoothness.png | GMR | — | T0310 | Git
Assets/FPS/Features/Weapons/Content/Warden/Material/gun/nm.png | GMR | — | T0310 | Git
Assets/FPS/Features/Weapons/Content/Warden/Material/gun/orm.png | GMR | — | T0310 | Git
Assets/FPS/Features/Weapons/Content/Warden/Material/scope/WardenScope.mat | GMR | — | T0295, T0313 | Git
Assets/FPS/Features/Weapons/Content/Warden/Material/scope/metallic_smoothness.png | GMR | — | T0311 | Git
Assets/FPS/Features/Weapons/Content/Warden/Material/scope/scope_df.png | GMR | — | T0311 | Git
Assets/FPS/Features/Weapons/Content/Warden/Material/scope/scope_em.png | GMR | — | T0311 | Git
Assets/FPS/Features/Weapons/Content/Warden/Material/scope/scope_nm.png | GMR | — | T0311 | Git
Assets/FPS/Features/Weapons/Content/Warden/Material/scope/scope_orm.png | GMR | — | T0311 | Git
Assets/FPS/Features/Weapons/Content/Warden/Presentation/WardenMagazine.asset | GMR | — | T0295, T0313 | Git
Assets/FPS/Features/Weapons/Content/Warden/Presentation/WardenMagazineExtra.asset | MR | — | T0313 | Git
Assets/FPS/Features/Weapons/Content/Warden/Presentation/WardenScope.asset | GMR | — | T0295, T0313 | Git
Assets/FPS/Features/Weapons/Content/Warden/Scope/WardenScopeADS.png | MR | — | T0312 | Git
Assets/FPS/Features/Weapons/Content/Warden/Warden.asset | MR | — | T0123, T0130, T0136, T0151, T0313 | Git
Assets/FPS/Features/Weapons/Content/Warden/Warden.fbx | GMR | — | T0295, T0313 | Git
Assets/FPS/Features/Weapons/Content/Warden/Warden.prefab | MR | — | T0123, T0130, T0136, T0151 | Git
~~~

</details>

<details>
<summary>WG — Clip ném và bộ phận liên quan (8 tệp)</summary>

~~~text
Đường dẫn | Build tĩnh | Độ dài WAV (s) | Dùng bởi | Trạng thái Git
Assets/FPS/Features/Weapons/Content/Grenade/1P/Anims/Grenade/FP_Core_Grenade_OverhandThrow.fbx | - | — | — | Git
Assets/FPS/Features/Weapons/Content/Grenade/3P/Anims/Grenade/TP_Core_Grenade_ThrowPrimary_UB_Montage.fbx | - | — | — | Git
Assets/FPS/Features/Weapons/Content/Grenade/Animations/BrimstoneGrenade3P.anim | MR | — | T0221, T0242, T0252, T0263, T0273, T0283, T0292 | Git
Assets/FPS/Features/Weapons/Content/Grenade/Animations/CloveGrenade1P.anim | MR | — | T0221, T0222, T0223 | Git
Assets/FPS/Features/Weapons/Content/Grenade/Animations/CloveGrenade3P.anim | MR | — | T0222, T0247, T0257, T0265, T0275, T0285, T0293 | Git
Assets/FPS/Features/Weapons/Content/Grenade/BrimstoneGrenadeThrow.asset | MR | — | T0123 | Git
Assets/FPS/Features/Weapons/Content/Grenade/CloveGrenadeThrow.asset | MR | — | T0130, T0136, T0151 | Git
Assets/FPS/Features/Weapons/Content/Grenade/Controllers/CloveGrenade_FP.controller | MR | — | T0123, T0130, T0136, T0151 | Git
~~~

</details>

<details>
<summary>P — Người chơi, tay và chuyển động (240 tệp)</summary>

~~~text
Đường dẫn | Build tĩnh | Độ dài WAV (s) | Dùng bởi | Trạng thái Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Belly_Front_LG.fbx | MR | — | T0038 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Belly_Front_LG_Montage.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Belly_Front_SM.fbx | MR | — | T0038 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Belly_Front_SM_Montage.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_BigN.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_BigN_Montage.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_BodyN_Small.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_BodyN_Small_Montage.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Body_Back_LG.fbx | MR | — | T0038 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Body_Back_LG_Montage.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Body_Back_SM.fbx | MR | — | T0038 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Body_Back_SM_Montage.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Body_Front_LG.fbx | MR | — | T0038 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Body_Front_LG_Montage.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Body_Front_SM.fbx | MR | — | T0038 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Body_Front_SM_Montage.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Body_Left_LG.fbx | MR | — | T0038 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Body_Left_LG_Montage.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Body_Left_SM.fbx | MR | — | T0038 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Body_Left_SM_Montage.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Body_Right_LG.fbx | MR | — | T0038 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Body_Right_LG_Montage.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Body_Right_SM.fbx | MR | — | T0038 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Body_Right_SM_Montage.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Head_Back_LG.fbx | MR | — | T0038 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Head_Back_LG_Montage.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Head_Back_SM.fbx | MR | — | T0038 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Head_Back_SM_Montage.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Head_Front_LG.fbx | MR | — | T0038 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Head_Front_LG_Montage.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Head_Front_SM.fbx | MR | — | T0038 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Head_Front_SM_Montage.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Head_Left_LG.fbx | MR | — | T0038 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Head_Left_LG_Montage.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Head_Left_SM.fbx | MR | — | T0038 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Head_Left_SM_Montage.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Head_Right_LG.fbx | MR | — | T0038 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Head_Right_LG_Montage.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Head_Right_SM.fbx | MR | — | T0038 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Head_Right_SM_Montage.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Headshot01.fbx | MR | — | T0038 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_InAir_FaceDown_Back.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_InAir_FaceDown_BackDown.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_InAir_FaceDown_BackUp.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_InAir_FaceDown_CenterDown.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_InAir_FaceDown_CenterUp.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_InAir_FaceDown_Front.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_InAir_FaceDown_FrontDown.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_InAir_FaceDown_FrontUp.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_InAir_FaceUp_Back.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_InAir_FaceUp_BackDown.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_InAir_FaceUp_BackUp.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_InAir_FaceUp_CenterDown.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_InAir_FaceUp_CenterUp.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_InAir_FaceUp_Front.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_InAir_FaceUp_FrontDown.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_InAir_FaceUp_FrontUp.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Land_BackSplat_Big.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Land_FrontSplat_Big.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Land_FrontSplat_Big_Montage.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Leg_Back_LG.fbx | MR | — | T0038 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Leg_Back_LG_Montage.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Leg_Front_LG.fbx | MR | — | T0038 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Leg_Front_LG_Montage.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Leg_Left_LG.fbx | MR | — | T0038 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Leg_Left_LG_Montage.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Leg_Right_LG.fbx | MR | — | T0038 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Leg_Right_LG_Montage.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Lumbar_Back_LG.fbx | MR | — | T0038 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Lumbar_Back_LG_Montage.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Lumbar_Back_SM.fbx | MR | — | T0038 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Death/TP_Core_Death_Lumbar_Back_SM_Montage.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/PlayerLifeAnimationSet.asset | MR | — | T0123, T0130, T0136, T0151 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/PlayerSidearmHoldPose.asset | MR | — | T0123, T0130, T0136, T0151 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Shared/BrimstoneGenericUpperBody.mask | MR | — | T0242, T0252, T0263, T0283, T0292 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Shared/BrimstoneGenericUpperBodyNoFingers.mask | MR | — | T0242, T0252, T0263, T0283, T0292 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Shared/Brimstone_Fall_73b3bfba_PathBound.anim | MR | — | T0242, T0252, T0263, T0273, T0283, T0292 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Shared/Brimstone_Idle_21717489_PathBound.anim | MR | — | T0242, T0252, T0263, T0273, T0283, T0292 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Shared/Brimstone_JumpAdd_97cf1a13_PathBound.anim | MR | — | T0242, T0252, T0263, T0273, T0283, T0292 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Shared/Brimstone_Jump_3935ba8f_PathBound.anim | MR | — | T0242, T0252, T0263, T0273, T0283, T0292 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Shared/Brimstone_Land_2d6d8a14_PathBound.anim | MR | — | T0242, T0252, T0263, T0273, T0283, T0292 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Shared/Brimstone_RunAdd_af7b2fdd_PathBound.anim | MR | — | T0242, T0252, T0263, T0273, T0283, T0292 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Shared/Brimstone_Run_0bbe36d5_PathBound.anim | MR | — | T0242, T0252, T0263, T0273, T0283, T0292 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Shared/Brimstone_WalkAdd_6136cddf_PathBound.anim | MR | — | T0242, T0252, T0263, T0273, T0283, T0292 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Shared/Brimstone_Walk_3b2899d1_PathBound.anim | MR | — | T0242, T0252, T0263, T0273, T0283, T0292 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Shared/Clove3P_ZeroAdditive.anim | MR | — | T0059, T0242, T0244, T0247, T0252, T0254, T0257, T0263, T0265, T0267, T0273, T0275, T0277, T0283, T0285, T0292, T0293 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Shared/CloveGenericUpperBody.mask | MR | — | T0247, T0257, T0265, T0285, T0293 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Shared/CloveGenericUpperBodyNoFingers.mask | MR | — | T0247, T0257, T0265, T0285, T0293 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Shared/CloveUpperBody.mask | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Shared/Fall_73b3bfba_PathBound.anim | MR | — | T0247, T0257, T0265, T0285, T0293 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Shared/Idle_21717489_PathBound.anim | MR | — | T0247, T0257, T0265, T0285, T0293 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Shared/JumpAdd_97cf1a13_PathBound.anim | MR | — | T0247, T0257, T0265, T0285, T0293 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Shared/Jump_3935ba8f_PathBound.anim | MR | — | T0247, T0257, T0265, T0285, T0293 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Shared/Land_2d6d8a14_PathBound.anim | MR | — | T0247, T0257, T0265, T0285, T0293 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Shared/RunAdd_af7b2fdd_PathBound.anim | MR | — | T0247, T0257, T0265, T0285, T0293 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Shared/Run_0bbe36d5_PathBound.anim | MR | — | T0247, T0257, T0265, T0285, T0293 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Shared/Source_Fall_73b3bfba.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Shared/Source_Idle_21717489.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Shared/Source_JumpAdd_97cf1a13.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Shared/Source_Jump_3935ba8f.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Shared/Source_LandAdd_0219e9fa.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Shared/Source_Land_2d6d8a14.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Shared/Source_RunAdd_af7b2fdd.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Shared/Source_Run_0bbe36d5.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Shared/Source_WalkAdd_6136cddf.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Shared/Source_Walk_3b2899d1.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Shared/TP_Core_Falling_LB.fbx | - | — | T0059, T0244, T0254, T0267, T0277 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Shared/TP_Core_IdlePose.fbx | - | — | T0039, T0040, T0041, T0042, T0043, T0044, T0045, T0046, T0047, T0048, T0049, T0050, T0051, T0052, T0053, T0054, T0055, T0056, T0057, T0058, T0248, T0249, T0250, T0251, T0258, T0259, T0260, T0261, T0262, T0269, T0270, T0271, T0272, T0279, T0280, T0281, T0282, T0286, T0287, T0288, T0289 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Shared/TP_Core_Idle_LB.fbx | - | — | T0059, T0244, T0254, T0267, T0277 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Shared/TP_Core_JumpAdd_UB.fbx | - | — | T0059, T0244, T0254, T0267, T0277 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Shared/TP_Core_JumpLandAdd_UB.fbx | - | — | T0059, T0244, T0254, T0267, T0277 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Shared/TP_Core_JumpLand_LB.fbx | - | — | T0059, T0244, T0254, T0267, T0277 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Shared/TP_Core_Jump_LB.fbx | - | — | T0059, T0244, T0254, T0267, T0277 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Shared/TP_Core_RunAddN_UB.fbx | - | — | T0059, T0244, T0254, T0267, T0277 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Shared/TP_Core_RunN_LB.fbx | - | — | T0059, T0244, T0254, T0267, T0277 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Shared/TP_Core_WalkAddN_UB.fbx | - | — | T0059, T0244, T0254, T0267, T0277 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Shared/TP_Core_WalkN_LB.fbx | - | — | T0059, T0244, T0254, T0267, T0277 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Shared/ThirdPersonCharacter.controller | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Shared/ThirdPersonFingers.mask | MR | — | T0059, T0242, T0244, T0247, T0252, T0254, T0257, T0263, T0265, T0267, T0273, T0275, T0277, T0283, T0285 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Shared/ThirdPersonUpperBodyNoFingers.mask | - | — | T0059, T0244, T0254, T0267, T0277 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Shared/WalkAdd_6136cddf_PathBound.anim | MR | — | T0247, T0257, T0265, T0285, T0293 | Git
Assets/FPS/Features/Characters/Animation/Content/3P/Shared/Walk_3b2899d1_PathBound.anim | MR | — | T0247, T0257, T0265, T0285, T0293 | Git
Assets/FPS/Features/Characters/Animation/Content/ArmMask.mask | - | — | — | Git
Assets/FPS/Features/Characters/Animation/Content/GN_AK_S0_Skelmesh.ao_GN_Core_AK_S0_Reload.anim | - | — | — | Git
Assets/FPS/Features/Characters/Content/Players/Brimstone/BrimstonePlayer.prefab | MR | — | T0001, T1019 | Git
Assets/FPS/Features/Characters/Content/Players/Brimstone/Materials/Body/AB_Sarge_S0_E_StimPack_MI1.mat | GMR | — | T0129, T1016 | Git
Assets/FPS/Features/Characters/Content/Players/Brimstone/Materials/Body/CS_Sarge_S0_MI.mat | GMR | — | T0129, T1016 | Git
Assets/FPS/Features/Characters/Content/Players/Brimstone/Materials/Body/TP_Core_Eye_MI.mat | GMR | — | T0129 | Git
Assets/FPS/Features/Characters/Content/Players/Brimstone/Materials/Hands/FP_Sarge_S0_MI.mat | MR | — | T0128, T0174, T0175 | Git
Assets/FPS/Features/Characters/Content/Players/Brimstone/Models/DownedKneeMesh.asset | MR | — | T0123 | Git
Assets/FPS/Features/Characters/Content/Players/Brimstone/Models/Hand.fbx | MR | — | T0123, T0174 | Git
Assets/FPS/Features/Characters/Content/Players/Brimstone/Models/Human.fbx | GMR | — | T0123, T1016 | Git
Assets/FPS/Features/Characters/Content/Players/Brimstone/Textures/Body/1b8c3090-d434-4e83-8307-05087048f509.png | GMR | — | T0125 | Git
Assets/FPS/Features/Characters/Content/Players/Brimstone/Textures/Body/df.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Players/Brimstone/Textures/Body/em.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Players/Brimstone/Textures/Body/eye_df.png | GMR | — | T0126 | Git
Assets/FPS/Features/Characters/Content/Players/Brimstone/Textures/Body/nm.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Players/Brimstone/Textures/Body/orm.png | GMR | — | T0124 | Git
Assets/FPS/Features/Characters/Content/Players/Brimstone/Textures/Hands/DF.png | MR | — | T0127 | Git
Assets/FPS/Features/Characters/Content/Players/Brimstone/Textures/Hands/EM.png | MR | — | T0127 | Git
Assets/FPS/Features/Characters/Content/Players/Brimstone/Textures/Hands/NM.png | MR | — | T0127 | Git
Assets/FPS/Features/Characters/Content/Players/Brimstone/Textures/Hands/ORM.png | MR | — | T0127 | Git
Assets/FPS/Features/Characters/Content/Players/Clove/ClovePlayer.prefab | MR | — | T0001, T1018, T1019 | Git
Assets/FPS/Features/Characters/Content/Players/Clove/Materials/Body/CS_Smonk_S0_Hair_MI.mat | GMR | — | T0130, T1016 | Git
Assets/FPS/Features/Characters/Content/Players/Clove/Materials/Body/CS_Smonk_S0_MI.mat | GMR | — | T0130, T1016 | Git
Assets/FPS/Features/Characters/Content/Players/Clove/Materials/Body/TP_Core_Eye_MI.mat | GMR | — | T0130, T1016 | Git
Assets/FPS/Features/Characters/Content/Players/Clove/Materials/Hands/FP_Smonk_S0_MI.mat | MR | — | T0130, T0135, T0176, T0177 | Git
Assets/FPS/Features/Characters/Content/Players/Clove/Models/Body.fbx | GMR | — | T0130, T0136, T0151, T1016 | Git
Assets/FPS/Features/Characters/Content/Players/Clove/Models/CloveHand.fbx | MR | — | T0130, T0176 | Git
Assets/FPS/Features/Characters/Content/Players/Clove/Models/DownedKneeMesh.asset | MR | — | T0130 | Git
Assets/FPS/Features/Characters/Content/Players/Clove/Textures/Body/23b28c37-f935-4a8b-86db-29ee77219b32.png | GMR | — | T0131 | Git
Assets/FPS/Features/Characters/Content/Players/Clove/Textures/Body/a8c6a8ef-8bef-4023-9656-3534aaa22837.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Players/Clove/Textures/Body/c9bc2fc5-3d72-4323-8adf-79bd88db2eae.png | GMR | — | T0132 | Git
Assets/FPS/Features/Characters/Content/Players/Clove/Textures/Body/d2ad4e98-e03a-4571-8466-2075484e2086.png | MR | — | T0134 | Git
Assets/FPS/Features/Characters/Content/Players/Clove/Textures/Body/df.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Players/Clove/Textures/Body/em.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Players/Clove/Textures/Body/eye_df.png | GMR | — | T0133 | Git
Assets/FPS/Features/Characters/Content/Players/Clove/Textures/Body/hair_df.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Players/Clove/Textures/Body/hair_em.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Players/Clove/Textures/Body/hair_nm.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Players/Clove/Textures/Body/hair_orm.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Players/Clove/Textures/Body/nm.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Players/Clove/Textures/Body/orm.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Players/Clove/Textures/Hands/DF.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Players/Clove/Textures/Hands/EM.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Players/Clove/Textures/Hands/NM.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Players/Clove/Textures/Hands/ORM.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Players/Gekko/GekkoPlayer.prefab | MR | — | T0001, T1019 | Git
Assets/FPS/Features/Characters/Content/Players/Gekko/Materials/Body/CS_AggroBot_S0_MI.mat | GMR | — | T0142, T1016 | Git
Assets/FPS/Features/Characters/Content/Players/Gekko/Materials/Body/TP_AggroBot_S0_Glass_MI.mat | GMR | — | T0142, T1016 | Git
Assets/FPS/Features/Characters/Content/Players/Gekko/Materials/Body/TP_Core_Eye_MI.mat | GMR | — | T0142, T1016 | Git
Assets/FPS/Features/Characters/Content/Players/Gekko/Materials/Hands/FP_AggroBot_S0_MI.mat | MR | — | T0141, T0178, T0179 | Git
Assets/FPS/Features/Characters/Content/Players/Gekko/Models/DownedKneeMesh.asset | MR | — | T0136 | Git
Assets/FPS/Features/Characters/Content/Players/Gekko/Models/Hand.fbx | MR | — | T0136, T0178 | Git
Assets/FPS/Features/Characters/Content/Players/Gekko/Models/Human.fbx | GMR | — | T0136, T1016 | Git
Assets/FPS/Features/Characters/Content/Players/Gekko/Textures/Body/c25aecb1-0bda-4337-94a0-d8d50e0fdbc5.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Players/Gekko/Textures/Body/cecd8220-3bef-476d-ae57-4f9e0cfb6e31.png | GMR | — | T0137 | Git
Assets/FPS/Features/Characters/Content/Players/Gekko/Textures/Body/decal_df.png | GMR | — | T0138 | Git
Assets/FPS/Features/Characters/Content/Players/Gekko/Textures/Body/df.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Players/Gekko/Textures/Body/em.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Players/Gekko/Textures/Body/eye_df.png | GMR | — | T0139 | Git
Assets/FPS/Features/Characters/Content/Players/Gekko/Textures/Body/nm.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Players/Gekko/Textures/Body/orm.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Players/Gekko/Textures/Hands/DF.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Players/Gekko/Textures/Hands/Decal_DF.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Players/Gekko/Textures/Hands/EM.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Players/Gekko/Textures/Hands/NM.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Players/Gekko/Textures/Hands/ORM.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Players/Gekko/Textures/Hands/cd4ec399-5dc2-42ed-9232-019823b55171.png | MR | — | T0140 | Git
Assets/FPS/Features/Characters/Content/Players/Sage/Materials/Body/CS_Thorne_S0_Hair_MI.mat | GMR | — | T0150, T1016 | Git
Assets/FPS/Features/Characters/Content/Players/Sage/Materials/Body/CS_Thorne_S0_MI.mat | GMR | — | T0150, T1016 | Git
Assets/FPS/Features/Characters/Content/Players/Sage/Materials/Body/TP_Core_Eye_MI.mat | GMR | — | T0150 | Git
Assets/FPS/Features/Characters/Content/Players/Sage/Materials/Body/TP_Thorne_S0_Orb_MI.mat | GMR | — | T0150, T1016 | Git
Assets/FPS/Features/Characters/Content/Players/Sage/Materials/Hands/FP_Thorne_S0_MI.mat | MR | — | T0149, T0151, T0180, T0181 | Git
Assets/FPS/Features/Characters/Content/Players/Sage/Materials/Hands/TP_Thorne_S0_MI.mat | MR | — | T0149, T0151, T0180, T0181 | Git
Assets/FPS/Features/Characters/Content/Players/Sage/Models/DownedKneeMesh.asset | MR | — | T0151 | Git
Assets/FPS/Features/Characters/Content/Players/Sage/Models/Hand.fbx | MR | — | T0151, T0180 | Git
Assets/FPS/Features/Characters/Content/Players/Sage/Models/Human.fbx | GMR | — | T0151, T1016 | Git
Assets/FPS/Features/Characters/Content/Players/Sage/SagePlayer.prefab | MR | — | T0001, T1019 | Git
Assets/FPS/Features/Characters/Content/Players/Sage/Textures/Body/2f261d5d-394e-490d-b1fc-2f76972c1927.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Players/Sage/Textures/Body/93514d91-9ec6-45a6-b1a8-bbdaa01f40ec.png | GMR | — | T0144 | Git
Assets/FPS/Features/Characters/Content/Players/Sage/Textures/Body/df.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Players/Sage/Textures/Body/em.png | GMR | — | T0144, T0146 | Git
Assets/FPS/Features/Characters/Content/Players/Sage/Textures/Body/eye_df.png | GMR | — | T0145 | Git
Assets/FPS/Features/Characters/Content/Players/Sage/Textures/Body/hair_df.png | GMR | — | T0143 | Git
Assets/FPS/Features/Characters/Content/Players/Sage/Textures/Body/hair_em.png | GMR | — | T0143 | Git
Assets/FPS/Features/Characters/Content/Players/Sage/Textures/Body/hair_nm.png | GMR | — | T0143 | Git
Assets/FPS/Features/Characters/Content/Players/Sage/Textures/Body/hair_orm.png | GMR | — | T0143 | Git
Assets/FPS/Features/Characters/Content/Players/Sage/Textures/Body/nm.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Players/Sage/Textures/Body/orm.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Players/Sage/Textures/Hands/DF.png | MR | — | T0147, T0148 | Git
Assets/FPS/Features/Characters/Content/Players/Sage/Textures/Hands/EM.png | MR | — | T0147, T0148 | Git
Assets/FPS/Features/Characters/Content/Players/Sage/Textures/Hands/NM.png | MR | — | T0147, T0148 | Git
Assets/FPS/Features/Characters/Content/Players/Sage/Textures/Hands/ORM.png | MR | — | T0147, T0148 | Git
Assets/FPS/Features/Survival/Content/MedicalAnimation/BrimstoneHands.asset | MR | — | T0175 | Git
Assets/FPS/Features/Survival/Content/MedicalAnimation/BrimstoneSelfHeal.anim | MR | — | T0123 | Git
Assets/FPS/Features/Survival/Content/MedicalAnimation/BrimstoneSelfHeal.prefab | MR | — | T0123 | Git
Assets/FPS/Features/Survival/Content/MedicalAnimation/BrimstoneSelfInjection.anim | MR | — | T0123 | Git
Assets/FPS/Features/Survival/Content/MedicalAnimation/BrimstoneSelfInjection.prefab | MR | — | T0123 | Git
Assets/FPS/Features/Survival/Content/MedicalAnimation/CloveHands.asset | MR | — | T0177 | Git
Assets/FPS/Features/Survival/Content/MedicalAnimation/CloveSelfHeal.anim | MR | — | T0130 | Git
Assets/FPS/Features/Survival/Content/MedicalAnimation/CloveSelfHeal.prefab | MR | — | T0130 | Git
Assets/FPS/Features/Survival/Content/MedicalAnimation/CloveSelfInjection.prefab | MR | — | T0130 | Git
Assets/FPS/Features/Survival/Content/MedicalAnimation/GekkoHands.asset | MR | — | T0179 | Git
Assets/FPS/Features/Survival/Content/MedicalAnimation/GekkoSelfHeal.anim | MR | — | T0136 | Git
Assets/FPS/Features/Survival/Content/MedicalAnimation/GekkoSelfHeal.prefab | MR | — | T0136 | Git
Assets/FPS/Features/Survival/Content/MedicalAnimation/GekkoSelfInjection.prefab | MR | — | T0136 | Git
Assets/FPS/Features/Survival/Content/MedicalAnimation/SageHands.asset | MR | — | T0181 | Git
Assets/FPS/Features/Survival/Content/MedicalAnimation/SageSelfHeal.anim | MR | — | T0151 | Git
Assets/FPS/Features/Survival/Content/MedicalAnimation/SageSelfHeal.prefab | MR | — | T0151 | Git
Assets/FPS/Features/Survival/Content/MedicalAnimation/SageSelfInjection.prefab | MR | — | T0151 | Git
Assets/FPS/Features/Survival/Content/MedicalAnimation/SelfInjection.fbx | MR | — | T0130, T0136, T0151, T0175, T0177, T0179, T0181 | Git
Assets/FPS/Features/World/Content/Vehicles/Helicopters/Mi24/Animations/Brimstone_InsertionArmedIdle.anim | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Vehicles/Helicopters/Mi24/Animations/Brimstone_InsertionArmedWalk.anim | - | — | — | Git
Assets/FPS/Features/World/Content/Vehicles/Helicopters/Mi24/Animations/Clove_InsertionArmedIdle.anim | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Vehicles/Helicopters/Mi24/Animations/Clove_InsertionArmedWalk.anim | - | — | — | Git
Assets/FPS/Features/World/Content/Vehicles/Helicopters/Mi24/Animations/Gekko_InsertionArmedIdle.anim | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Vehicles/Helicopters/Mi24/Animations/Gekko_InsertionArmedWalk.anim | - | — | — | Git
Assets/FPS/Features/World/Content/Vehicles/Helicopters/Mi24/Animations/Sage_InsertionArmedIdle.anim | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Vehicles/Helicopters/Mi24/Animations/Sage_InsertionArmedWalk.anim | - | — | — | Git
~~~

</details>

<details>
<summary>PV — Clip giọng VALORANT (17 tệp)</summary>

~~~text
Đường dẫn | Build tĩnh | Độ dài WAV (s) | Dùng bởi | Trạng thái Git
Assets/FPS/Features/Audio/Content/Player/Voice/Brimstone/Brimstone_Death_01.wav | MR | 0.588 | T0009 | Git
Assets/FPS/Features/Audio/Content/Player/Voice/Brimstone/Brimstone_Death_02.wav | MR | 0.479 | T0009 | Git
Assets/FPS/Features/Audio/Content/Player/Voice/Brimstone/Brimstone_HurtHeavy_01.wav | MR | 0.601 | T0010, T0011 | Git
Assets/FPS/Features/Audio/Content/Player/Voice/Brimstone/Brimstone_HurtLight_01.wav | MR | 0.245 | T0011 | Git
Assets/FPS/Features/Audio/Content/Player/Voice/Brimstone/Brimstone_HurtMedium_01.wav | MR | 0.357 | T0011 | Git
Assets/FPS/Features/Audio/Content/Player/Voice/Clove/Clove_Death_01.wav | MR | 0.642 | T0012 | Git
Assets/FPS/Features/Audio/Content/Player/Voice/Clove/Clove_HurtHeavy_01.wav | MR | 0.379 | T0013, T0014 | Git
Assets/FPS/Features/Audio/Content/Player/Voice/Clove/Clove_HurtLight_01.wav | MR | 0.254 | T0014 | Git
Assets/FPS/Features/Audio/Content/Player/Voice/Clove/Clove_HurtMedium_01.wav | MR | 0.339 | T0014 | Git
Assets/FPS/Features/Audio/Content/Player/Voice/Gekko/Gekko_Death_01.wav | MR | 0.721 | T0018 | Git
Assets/FPS/Features/Audio/Content/Player/Voice/Gekko/Gekko_HurtHeavy_01.wav | MR | 0.281 | T0019, T0020 | Git
Assets/FPS/Features/Audio/Content/Player/Voice/Gekko/Gekko_HurtLight_01.wav | MR | 0.245 | T0020 | Git
Assets/FPS/Features/Audio/Content/Player/Voice/Gekko/Gekko_HurtMedium_01.wav | MR | 0.318 | T0020 | Git
Assets/FPS/Features/Audio/Content/Player/Voice/Sage/Sage_Death_01.wav | MR | 0.282 | T0024 | Git
Assets/FPS/Features/Audio/Content/Player/Voice/Sage/Sage_HurtHeavy_01.wav | MR | 0.332 | T0025, T0026 | Git
Assets/FPS/Features/Audio/Content/Player/Voice/Sage/Sage_HurtLight_01.wav | MR | 0.312 | T0026 | Git
Assets/FPS/Features/Audio/Content/Player/Voice/Sage/Sage_HurtMedium_01.wav | MR | 0.303 | T0026 | Git
~~~

</details>

<details>
<summary>WA — Fire/Handling (102 tệp)</summary>

~~~text
Đường dẫn | Build tĩnh | Độ dài WAV (s) | Dùng bởi | Trạng thái Git
Assets/FPS/Features/Audio/Content/Weapons/Bucky/Fire/bucky_fire_01.wav | GMR | 2.096 | T0027 | Git
Assets/FPS/Features/Audio/Content/Weapons/Bucky/Fire/bucky_fire_far_01.wav | GMR | 2.229 | T0027 | Git
Assets/FPS/Features/Audio/Content/Weapons/Bucky/Handling/BuckyInsertShell.wav | GMR | 0.164 | T0030 | Git
Assets/FPS/Features/Audio/Content/Weapons/Bucky/Handling/Bucky_Equip_Forestock_Back_FP_001.wav | GMR | 0.260 | T0203 | Git
Assets/FPS/Features/Audio/Content/Weapons/Bucky/Handling/Bucky_Equip_Forestock_Forward_FP_001.wav | GMR | 0.279 | T0203 | Git
Assets/FPS/Features/Audio/Content/Weapons/Bucky/Handling/Bucky_Equip_Movement_A_FP_001.wav | GMR | 0.151 | T0203 | Git
Assets/FPS/Features/Audio/Content/Weapons/Bucky/Handling/Bucky_Equip_Movement_B_FP_001.wav | GMR | 0.318 | T0203 | Git
Assets/FPS/Features/Audio/Content/Weapons/Bucky/Handling/Bucky_Reload_End_Movement_FP_001.wav | GMR | 0.148 | T0028 | Git
Assets/FPS/Features/Audio/Content/Weapons/Bucky/Handling/Bucky_Reload_Grab_FP_001.wav | GMR | 0.201 | T0029 | Git
Assets/FPS/Features/Audio/Content/Weapons/Bucky/Handling/Bucky_Reload_ShellInsrt_FP_001.wav | GMR | 0.113 | T0030 | Git
Assets/FPS/Features/Audio/Content/Weapons/Classic/Fire/classic_fire_01.wav | GMR | 0.968 | T0031 | Git
Assets/FPS/Features/Audio/Content/Weapons/Classic/Fire/classic_fire_far_01.wav | GMR | 1.101 | T0031 | Git
Assets/FPS/Features/Audio/Content/Weapons/Classic/Handling/Classic_Equip_Grab_FP_001.wav | GMR | 0.083 | T0213 | Git
Assets/FPS/Features/Audio/Content/Weapons/Classic/Handling/Classic_Equip_Movement_A_FP_001.wav | GMR | 0.231 | T0213 | Git
Assets/FPS/Features/Audio/Content/Weapons/Classic/Handling/Classic_Equip_Slide_Pull_FP_001.wav | GMR | 0.225 | T0213 | Git
Assets/FPS/Features/Audio/Content/Weapons/Classic/Handling/Classic_Equip_Slide_Release_FP_001.wav | GMR | 0.208 | T0213 | Git
Assets/FPS/Features/Audio/Content/Weapons/Classic/Handling/Classic_HolsterDraw_FP_001.wav | GMR | 0.109 | T0213 | Git
Assets/FPS/Features/Audio/Content/Weapons/Classic/Handling/Classic_Magazine_In_A_FP_001.wav | GMR | 0.125 | T0213 | Git
Assets/FPS/Features/Audio/Content/Weapons/Classic/Handling/Classic_Magazine_In_B_FP_001.wav | GMR | 0.248 | T0213 | Git
Assets/FPS/Features/Audio/Content/Weapons/Classic/Handling/Classic_Magazine_Out_FP_001.wav | GMR | 0.259 | T0213 | Git
Assets/FPS/Features/Audio/Content/Weapons/Classic/Handling/Classic_Magazine_Release_Button_FP_001.wav | GMR | 0.162 | T0213 | Git
Assets/FPS/Features/Audio/Content/Weapons/Classic/Handling/Classic_Movement_Reload_A_FP_001.wav | GMR | 0.149 | T0213 | Git
Assets/FPS/Features/Audio/Content/Weapons/Classic/Handling/Classic_Movement_Reload_End_FP_001.wav | GMR | 0.147 | T0213 | Git
Assets/FPS/Features/Audio/Content/Weapons/Classic/Handling/Classic_Reload_Grab_FP_001.wav | GMR | 0.071 | T0213 | Git
Assets/FPS/Features/Audio/Content/Weapons/Classic/Handling/Classic_Reload_Slide_Pull_FP_001.wav | GMR | 0.164 | T0213 | Git
Assets/FPS/Features/Audio/Content/Weapons/Classic/Handling/Classic_Reload_Slide_Release_FP_001.wav | GMR | 0.204 | T0213 | Git
Assets/FPS/Features/Audio/Content/Weapons/Classic/Handling/Classic_Slide_Grab_FP_001.wav | GMR | 0.087 | T0213 | Git
Assets/FPS/Features/Audio/Content/Weapons/Odin/Fire/odin_fire_01.wav | GMR | 1.496 | T0033 | Git
Assets/FPS/Features/Audio/Content/Weapons/Odin/Fire/odin_fire_far_01.wav | GMR | 1.608 | T0033 | Git
Assets/FPS/Features/Audio/Content/Weapons/Odin/Handling/Odin_Equip_A_FP_001.wav | GMR | 0.921 | T0229 | Git
Assets/FPS/Features/Audio/Content/Weapons/Odin/Handling/Odin_Equip_B_FP_001.wav | GMR | 0.580 | T0229 | Git
Assets/FPS/Features/Audio/Content/Weapons/Odin/Handling/Odin_Equip_C_FP_001.wav | GMR | 0.406 | T0229 | Git
Assets/FPS/Features/Audio/Content/Weapons/Odin/Handling/Odin_Equip_Grab_Handle_FP_001.wav | GMR | 0.200 | T0229 | Git
Assets/FPS/Features/Audio/Content/Weapons/Odin/Handling/Odin_Reload_Belt_Movement_C_FP_001.wav | GMR | 0.452 | T0229 | Git
Assets/FPS/Features/Audio/Content/Weapons/Odin/Handling/Odin_Reload_Box_Magazine_Hit_TP_001.wav | GMR | 0.300 | T0229 | Git
Assets/FPS/Features/Audio/Content/Weapons/Odin/Handling/Odin_Reload_Box_Magazine_Lock_TP_001.wav | GMR | 0.371 | T0229 | Git
Assets/FPS/Features/Audio/Content/Weapons/Odin/Handling/Odin_Reload_Box_Magazine_Push_TP_001.wav | GMR | 0.351 | T0229 | Git
Assets/FPS/Features/Audio/Content/Weapons/Odin/Handling/Odin_Reload_ChargingHandle_Back_FP_001.wav | GMR | 0.366 | T0229 | Git
Assets/FPS/Features/Audio/Content/Weapons/Odin/Handling/Odin_Reload_ChargingHandle_Forward_FP_001.wav | GMR | 0.365 | T0229 | Git
Assets/FPS/Features/Audio/Content/Weapons/Odin/Handling/Odin_Reload_End_Movement_FP_001.wav | GMR | 1.197 | T0229 | Git
Assets/FPS/Features/Audio/Content/Weapons/Odin/Handling/Odin_Reload_Grab_Box_Magazine_TP_001.wav | GMR | 0.316 | T0229 | Git
Assets/FPS/Features/Audio/Content/Weapons/Odin/Handling/Odin_Reload_Lift_Movement_FP_001.wav | GMR | 0.821 | T0229 | Git
Assets/FPS/Features/Audio/Content/Weapons/Odin/Handling/Odin_Reload_Shift_Movement_FP_001.wav | GMR | 0.585 | T0229 | Git
Assets/FPS/Features/Audio/Content/Weapons/Odin/Handling/Odin_Reload_Swing_Box_Magazine_TP_001.wav | GMR | 0.762 | T0229 | Git
Assets/FPS/Features/Audio/Content/Weapons/Odin/Handling/Odin_Reload_Top_Close_FP_001.wav | GMR | 0.644 | T0229 | Git
Assets/FPS/Features/Audio/Content/Weapons/Odin/Handling/Odin_Reload_Top_Open_End_FP_001.wav | GMR | 0.343 | T0229 | Git
Assets/FPS/Features/Audio/Content/Weapons/Odin/Handling/Odin_Reload_Top_Open_Start_FP_001.wav | GMR | 0.225 | T0229 | Git
Assets/FPS/Features/Audio/Content/Weapons/Operator/Fire/operator_fire_01.wav | GMR | 2.923 | T0034 | Git
Assets/FPS/Features/Audio/Content/Weapons/Operator/Fire/operator_fire_far_01.wav | GMR | 2.760 | T0034 | Git
Assets/FPS/Features/Audio/Content/Weapons/Operator/Handling/Operator_ChargingHandle_Back_001.wav | GMR | 0.633 | T0238 | Git
Assets/FPS/Features/Audio/Content/Weapons/Operator/Handling/Operator_ChargingHandle_Down_001.wav | GMR | 0.281 | T0238 | Git
Assets/FPS/Features/Audio/Content/Weapons/Operator/Handling/Operator_ChargingHandle_Forward_001.wav | GMR | 0.380 | T0238 | Git
Assets/FPS/Features/Audio/Content/Weapons/Operator/Handling/Operator_ChargingHandle_Up_001.wav | GMR | 0.236 | T0238 | Git
Assets/FPS/Features/Audio/Content/Weapons/Operator/Handling/Operator_Equip_Movement_A_FP_001.wav | GMR | 0.394 | T0238 | Git
Assets/FPS/Features/Audio/Content/Weapons/Operator/Handling/Operator_Equip_Movement_B_FP_001.wav | GMR | 0.656 | T0238 | Git
Assets/FPS/Features/Audio/Content/Weapons/Operator/Handling/Operator_Grab_FP_001.wav | GMR | 0.140 | T0238 | Git
Assets/FPS/Features/Audio/Content/Weapons/Operator/Handling/Operator_Magazine_Grab_FP_001.wav | GMR | 0.156 | T0238 | Git
Assets/FPS/Features/Audio/Content/Weapons/Operator/Handling/Operator_Magazine_Hit_Magwell_FP_001.wav | GMR | 0.204 | T0238 | Git
Assets/FPS/Features/Audio/Content/Weapons/Operator/Handling/Operator_Magazine_In_001.wav | GMR | 0.736 | T0238 | Git
Assets/FPS/Features/Audio/Content/Weapons/Operator/Handling/Operator_Magazine_Out_001.wav | GMR | 0.519 | T0238 | Git
Assets/FPS/Features/Audio/Content/Weapons/Operator/Handling/Operator_Reload_Movement_A_FP_001.wav | GMR | 0.610 | T0238 | Git
Assets/FPS/Features/Audio/Content/Weapons/Operator/Handling/Operator_Reload_Movement_B_FP_001.wav | GMR | 0.515 | T0238 | Git
Assets/FPS/Features/Audio/Content/Weapons/Operator/Handling/Operator_Reload_Movement_C_FP_001.wav | GMR | 0.338 | T0238 | Git
Assets/FPS/Features/Audio/Content/Weapons/Vandal/Fire/vandal_fire_01.wav | GMR | 2.488 | T0035 | Git
Assets/FPS/Features/Audio/Content/Weapons/Vandal/Fire/vandal_fire_far_01.wav | GMR | 2.621 | T0035 | Git
Assets/FPS/Features/Audio/Content/Weapons/Vandal/Handling/Vandal_ChargingHandle_Back_FP_001.wav | GMR | 0.267 | T0304 | Git
Assets/FPS/Features/Audio/Content/Weapons/Vandal/Handling/Vandal_ChargingHandle_Forward_FP_001.wav | GMR | 0.309 | T0304 | Git
Assets/FPS/Features/Audio/Content/Weapons/Vandal/Handling/Vandal_ChargingHandle_Grab_FP_001.wav | GMR | 0.187 | T0304 | Git
Assets/FPS/Features/Audio/Content/Weapons/Vandal/Handling/Vandal_Grab_FP_001.wav | GMR | 0.199 | T0304 | Git
Assets/FPS/Features/Audio/Content/Weapons/Vandal/Handling/Vandal_MagIn_End_FP_001.wav | GMR | 0.368 | T0304 | Git
Assets/FPS/Features/Audio/Content/Weapons/Vandal/Handling/Vandal_MagIn_Start_FP_001.wav | GMR | 0.144 | T0304 | Git
Assets/FPS/Features/Audio/Content/Weapons/Vandal/Handling/Vandal_MagOut_FP_001.wav | GMR | 0.869 | T0304 | Git
Assets/FPS/Features/Audio/Content/Weapons/Vandal/Handling/Vandal_Reload_Movement_A_FP_001.wav | GMR | 0.335 | T0304 | Git
Assets/FPS/Features/Audio/Content/Weapons/Warden/Fire/warden_fire_01.wav | MR | 4.210 | T0036 | Git
Assets/FPS/Features/Audio/Content/Weapons/Warden/Fire/warden_fire_02.wav | MR | 4.617 | T0036 | Git
Assets/FPS/Features/Audio/Content/Weapons/Warden/Fire/warden_fire_03.wav | MR | 4.617 | T0036 | Git
Assets/FPS/Features/Audio/Content/Weapons/Warden/Fire/warden_fire_04.wav | MR | 4.210 | T0036 | Git
Assets/FPS/Features/Audio/Content/Weapons/Warden/Fire/warden_fire_far_01.wav | MR | 2.875 | T0036 | Git
Assets/FPS/Features/Audio/Content/Weapons/Warden/Fire/warden_fire_far_02.wav | MR | 2.735 | T0036 | Git
Assets/FPS/Features/Audio/Content/Weapons/Warden/Fire/warden_fire_far_03.wav | MR | 2.276 | T0036 | Git
Assets/FPS/Features/Audio/Content/Weapons/Warden/Fire/warden_fire_far_04.wav | MR | 2.183 | T0036 | Git
Assets/FPS/Features/Audio/Content/Weapons/Warden/Fire/warden_fire_far_05.wav | MR | 2.213 | T0036 | Git
Assets/FPS/Features/Audio/Content/Weapons/Warden/Fire/warden_fire_far_06.wav | MR | 2.249 | T0036 | Git
Assets/FPS/Features/Audio/Content/Weapons/Warden/Fire/warden_fire_tp_01.wav | MR | 2.353 | T0036 | Git
Assets/FPS/Features/Audio/Content/Weapons/Warden/Fire/warden_fire_tp_02.wav | MR | 2.856 | T0036 | Git
Assets/FPS/Features/Audio/Content/Weapons/Warden/Fire/warden_fire_tp_03.wav | MR | 2.421 | T0036 | Git
Assets/FPS/Features/Audio/Content/Weapons/Warden/Fire/warden_fire_tp_04.wav | MR | 2.292 | T0036 | Git
Assets/FPS/Features/Audio/Content/Weapons/Warden/Fire/warden_fire_tp_05.wav | MR | 2.588 | T0036 | Git
Assets/FPS/Features/Audio/Content/Weapons/Warden/Fire/warden_fire_tp_06.wav | MR | 2.627 | T0036 | Git
Assets/FPS/Features/Audio/Content/Weapons/Warden/Handling/Warden_ChargingHandle_Back_001.wav | MR | 0.402 | T0312 | Git
Assets/FPS/Features/Audio/Content/Weapons/Warden/Handling/Warden_ChargingHandle_Forward_001.wav | MR | 0.623 | T0312 | Git
Assets/FPS/Features/Audio/Content/Weapons/Warden/Handling/Warden_ChargingHandle_Grab_001.wav | MR | 0.132 | T0312 | Git
Assets/FPS/Features/Audio/Content/Weapons/Warden/Handling/Warden_DustCover_001.wav | MR | 0.181 | T0312 | Git
Assets/FPS/Features/Audio/Content/Weapons/Warden/Handling/Warden_Equip_Movement_A_001.wav | MR | 0.395 | T0312 | Git
Assets/FPS/Features/Audio/Content/Weapons/Warden/Handling/Warden_Equip_Movement_B_001.wav | MR | 0.536 | T0312 | Git
Assets/FPS/Features/Audio/Content/Weapons/Warden/Handling/Warden_Magazine_In_001.wav | MR | 0.294 | T0312 | Git
Assets/FPS/Features/Audio/Content/Weapons/Warden/Handling/Warden_Magazine_Out_001.wav | MR | 0.343 | T0312 | Git
Assets/FPS/Features/Audio/Content/Weapons/Warden/Handling/Warden_Magazine_Touch_Magwell_001.wav | MR | 0.289 | T0312 | Git
Assets/FPS/Features/Audio/Content/Weapons/Warden/Handling/Warden_Mags_Hit_001.wav | MR | 0.164 | T0312 | Git
Assets/FPS/Features/Audio/Content/Weapons/Warden/Handling/Warden_Reload_Movement_A_001.wav | MR | 0.469 | T0312 | Git
Assets/FPS/Features/Audio/Content/Weapons/Warden/Handling/Warden_Reload_Movement_B_001.wav | MR | 0.273 | T0312 | Git
Assets/FPS/Features/Audio/Content/Weapons/Warden/Handling/Warden_Reload_Movement_C_001.wav | MR | 0.407 | T0312 | Git
~~~

</details>

<details>
<summary>XA — Giọng generic (33 tệp)</summary>

~~~text
Đường dẫn | Build tĩnh | Độ dài WAV (s) | Dùng bởi | Trạng thái Git
Assets/FPS/Features/Audio/Content/Player/Voice/Female/female_downed_01.wav | - | 1.046 | T0015, T0016 | Git
Assets/FPS/Features/Audio/Content/Player/Voice/Female/female_downed_02.wav | - | 1.169 | T0015, T0016 | Git
Assets/FPS/Features/Audio/Content/Player/Voice/Female/female_downed_03.wav | - | 1.357 | T0015, T0016 | Git
Assets/FPS/Features/Audio/Content/Player/Voice/Female/female_hurt_01.wav | - | 0.595 | T0017 | Git
Assets/FPS/Features/Audio/Content/Player/Voice/Female/female_hurt_02.wav | - | 0.772 | T0017 | Git
Assets/FPS/Features/Audio/Content/Player/Voice/Female/female_hurt_03.wav | - | 0.933 | T0017 | Git
Assets/FPS/Features/Audio/Content/Player/Voice/Female/female_hurt_04.wav | - | 0.980 | T0017 | Git
Assets/FPS/Features/Audio/Content/Player/Voice/Female/female_hurt_05.wav | - | 1.046 | T0017 | Git
Assets/FPS/Features/Audio/Content/Player/Voice/Male/male_death_01.wav | - | 2.322 | T0021 | Git
Assets/FPS/Features/Audio/Content/Player/Voice/Male/male_death_02.wav | - | 1.831 | T0021 | Git
Assets/FPS/Features/Audio/Content/Player/Voice/Male/male_death_03.wav | - | 2.121 | T0021 | Git
Assets/FPS/Features/Audio/Content/Player/Voice/Male/male_death_04.wav | - | 1.501 | T0021 | Git
Assets/FPS/Features/Audio/Content/Player/Voice/Male/male_death_05.wav | - | 1.528 | T0021 | Git
Assets/FPS/Features/Audio/Content/Player/Voice/Male/male_downed_01.wav | - | 1.588 | T0022 | Git
Assets/FPS/Features/Audio/Content/Player/Voice/Male/male_downed_02.wav | - | 2.538 | T0022 | Git
Assets/FPS/Features/Audio/Content/Player/Voice/Male/male_downed_03.wav | - | 1.368 | T0022 | Git
Assets/FPS/Features/Audio/Content/Player/Voice/Male/male_downed_04.wav | - | 2.035 | T0022 | Git
Assets/FPS/Features/Audio/Content/Player/Voice/Male/male_downed_05.wav | - | 1.555 | T0022 | Git
Assets/FPS/Features/Audio/Content/Player/Voice/Male/male_hurt_01.wav | - | 0.604 | T0023 | Git
Assets/FPS/Features/Audio/Content/Player/Voice/Male/male_hurt_02.wav | - | 0.981 | T0023 | Git
Assets/FPS/Features/Audio/Content/Player/Voice/Male/male_hurt_03.wav | - | 1.088 | T0023 | Git
Assets/FPS/Features/Audio/Content/Player/Voice/Male/male_hurt_04.wav | - | 0.651 | T0023 | Git
Assets/FPS/Features/Audio/Content/Player/Voice/Male/male_hurt_05.wav | - | 1.204 | T0023 | Git
Assets/FPS/Features/Audio/Content/Player/Voice/Male/male_hurt_06.wav | - | 0.844 | T0023 | Git
Assets/FPS/Features/Audio/Content/Player/Voice/Male/male_hurt_07.wav | - | 0.854 | T0023 | Git
Assets/FPS/Features/Audio/Content/Player/Voice/Male/male_hurt_08.wav | - | 1.228 | T0023 | Git
Assets/FPS/Features/Audio/Content/Player/Voice/Male/male_strain_01.wav | - | 0.465 | T0023 | Git
Assets/FPS/Features/Audio/Content/Player/Voice/Male/male_strain_02.wav | - | 0.378 | T0023 | Git
Assets/FPS/Features/Audio/Content/Player/Voice/Male/male_strain_03.wav | - | 0.558 | T0023 | Git
Assets/FPS/Features/Audio/Content/Player/Voice/Male/male_strain_04.wav | - | 0.586 | T0023 | Git
Assets/FPS/Features/Audio/Content/Player/Voice/Male/male_strain_05.wav | - | 0.716 | T0023 | Git
Assets/FPS/Features/Audio/Content/Player/Voice/Male/male_strain_06.wav | - | 0.523 | T0023 | Git
Assets/FPS/Features/Audio/Content/Player/Voice/breathing_downed_loop.wav | MR | 2.776 | T0002 | Git
~~~

</details>

<details>
<summary>XF — Bước chân, chạm đất và dry-fire (11 tệp)</summary>

~~~text
Đường dẫn | Build tĩnh | Độ dài WAV (s) | Dùng bởi | Trạng thái Git
Assets/FPS/Features/Audio/Content/Player/Footsteps/land_01.wav | MR | 0.543 | T0004 | Git
Assets/FPS/Features/Audio/Content/Player/Footsteps/land_02.wav | MR | 0.581 | T0004 | Git
Assets/FPS/Features/Audio/Content/Player/Footsteps/land_03.wav | MR | 0.582 | T0004 | Git
Assets/FPS/Features/Audio/Content/Player/Footsteps/step_concrete_01.wav | MR | 0.113 | T0003 | Git
Assets/FPS/Features/Audio/Content/Player/Footsteps/step_concrete_02.wav | MR | 0.117 | T0003 | Git
Assets/FPS/Features/Audio/Content/Player/Footsteps/step_concrete_03.wav | MR | 0.127 | T0003 | Git
Assets/FPS/Features/Audio/Content/Player/Footsteps/step_concrete_04.wav | MR | 0.122 | T0003 | Git
Assets/FPS/Features/Audio/Content/Player/Footsteps/step_concrete_05.wav | MR | 0.130 | T0003 | Git
Assets/FPS/Features/Audio/Content/Weapons/Shared/dry_fire_01.wav | GMR | 0.124 | T0032 | Git
Assets/FPS/Features/Audio/Content/Weapons/Shared/dry_fire_02.wav | GMR | 0.124 | T0032 | Git
Assets/FPS/Features/Audio/Content/Weapons/Shared/dry_fire_03.wav | GMR | 0.124 | T0032 | Git
~~~

</details>

<details>
<summary>ET — Tank/Dante Beast (24 tệp)</summary>

~~~text
Đường dẫn | Build tĩnh | Độ dài WAV (s) | Dùng bởi | Trạng thái Git
Assets/FPS/Features/Characters/Content/Enemies/Tanker/Animations/Attack1.anim | GM | — | T0097 | Git
Assets/FPS/Features/Characters/Content/Enemies/Tanker/Animations/Attack2.anim | GM | — | T0097 | Git
Assets/FPS/Features/Characters/Content/Enemies/Tanker/Animations/Death.anim | GM | — | T0097 | Git
Assets/FPS/Features/Characters/Content/Enemies/Tanker/Animations/Idle.anim | GM | — | T0097 | Git
Assets/FPS/Features/Characters/Content/Enemies/Tanker/Animations/Rage.anim | GM | — | T0097 | Git
Assets/FPS/Features/Characters/Content/Enemies/Tanker/Animations/Run.anim | GM | — | T0097 | Git
Assets/FPS/Features/Characters/Content/Enemies/Tanker/Animations/Stun.anim | GM | — | T0097 | Git
Assets/FPS/Features/Characters/Content/Enemies/Tanker/Animations/TankAnimatorController.controller | GM | — | T0099 | Git
Assets/FPS/Features/Characters/Content/Enemies/Tanker/Animations/Walk.anim | GM | — | T0097 | Git
Assets/FPS/Features/Characters/Content/Enemies/Tanker/Materials/TankMaterial.mat | GM | — | T0099 | Git
Assets/FPS/Features/Characters/Content/Enemies/Tanker/Prefabs/Tank.prefab | GM | — | T0001, T1016 | Git
Assets/FPS/Features/Characters/Content/Enemies/Tanker/source/Dante Beast FPSC Pack/Icons/Dante Beast 2.bmp | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/Tanker/source/Dante Beast FPSC Pack/Icons/Dante Beast 3.bmp | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/Tanker/source/Dante Beast FPSC Pack/Icons/Dante Beast.bmp | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/Tanker/source/Dante Beast FPSC Pack/Model/Dante Beast.fbx | GM | — | T0099 | Git
Assets/FPS/Features/Characters/Content/Enemies/Tanker/source/Dante Beast FPSC Pack/Textures/dante2_D.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/Tanker/source/Dante Beast FPSC Pack/Textures/dante2_D2.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/Tanker/source/Dante Beast FPSC Pack/Textures/dante3_D.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/Tanker/source/Dante Beast FPSC Pack/Textures/dante3_D2.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/Tanker/source/Dante Beast FPSC Pack/Textures/dante_D.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/Tanker/source/Dante Beast FPSC Pack/Textures/dante_D2.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/Tanker/source/Dante Beast FPSC Pack/Textures/dante_N.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/Tanker/textures/dante_D2.png | GM | — | T0098 | Git
Assets/FPS/Features/Characters/Content/Enemies/Tanker/textures/dante_N.png | GM | — | T0098 | Git
~~~

</details>

<details>
<summary>TA — WAV Tank và Dante (102 tệp)</summary>

~~~text
Đường dẫn | Build tĩnh | Độ dài WAV (s) | Dùng bởi | Trạng thái Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/attack/rip_up_rock_1.wav | - | 1.950 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/attack/thrown_missile_loop_1.wav | - | 2.421 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/fall/tank_death_bodyfall_01.wav | - | 1.400 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/hit/hulk_punch_1.wav | - | 0.950 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/hit/pound_victim_1.wav | GM | 1.553 | T0007 | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/hit/pound_victim_2.wav | - | 1.553 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/hit/thrown_projectile_hit_01.wav | - | 2.227 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/attack/tank_attack_01.wav | - | 1.378 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/attack/tank_attack_02.wav | - | 1.360 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/attack/tank_attack_03.wav | - | 1.357 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/attack/tank_attack_04.wav | - | 1.192 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/attack/tank_attack_05.wav | GM | 1.609 | T0005, T0099 | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/attack/tank_attack_06.wav | GM | 1.159 | T0005, T0099 | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/attack/tank_attack_07.wav | - | 1.911 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/attack/tank_attack_08.wav | - | 1.628 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/attack/tank_attack_09.wav | - | 1.545 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/attack/tank_attack_10.wav | - | 1.913 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/die/tank_death_01.wav | GM | 3.081 | T0006 | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/die/tank_death_02.wav | - | 2.755 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/die/tank_death_03.wav | - | 2.846 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/die/tank_death_04.wav | - | 2.182 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/die/tank_death_05.wav | - | 5.071 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/die/tank_death_06.wav | - | 2.425 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/die/tank_death_07.wav | - | 3.079 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/growl/tank_climb_01.wav | - | 1.833 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/growl/tank_climb_02.wav | - | 2.773 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/growl/tank_climb_03.wav | - | 1.907 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/growl/tank_climb_04.wav | - | 1.095 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/growl/tank_climb_05.wav | - | 3.520 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/growl/tank_fail_01.wav | - | 1.582 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/growl/tank_fail_02.wav | - | 1.564 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/growl/tank_fail_03.wav | - | 1.112 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/growl/tank_fail_04.wav | - | 1.920 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/growl/tank_fail_05.wav | - | 1.381 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/idle/tank_breathe_01.wav | - | 3.195 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/idle/tank_breathe_02.wav | - | 1.258 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/idle/tank_breathe_03.wav | - | 3.097 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/idle/tank_breathe_04.wav | - | 1.475 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/idle/tank_breathe_05.wav | - | 6.126 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/idle/tank_breathe_06.wav | - | 4.418 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/idle/tank_breathe_07.wav | - | 5.967 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/idle/tank_breathe_08.wav | - | 4.186 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/idle/tank_growl_01.wav | - | 2.117 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/idle/tank_growl_02.wav | - | 3.312 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/idle/tank_growl_03.wav | - | 3.343 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/idle/tank_growl_09.wav | - | 1.557 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/idle/tank_growl_10.wav | - | 0.800 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/idle/tank_growl_11.wav | - | 1.433 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/idle/tank_growl_12.wav | - | 2.806 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/idle/tank_voice_01.wav | - | 2.407 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/idle/tank_voice_02.wav | - | 2.374 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/idle/tank_voice_03.wav | - | 2.278 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/idle/tank_voice_04.wav | - | 2.497 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/idle/tank_voice_05.wav | - | 0.973 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/idle/tank_voice_06.wav | - | 0.915 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/idle/tank_voice_07.wav | - | 1.947 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/idle/tank_voice_08.wav | - | 2.599 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/idle/tank_voice_09.wav | - | 3.378 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/pain/tank_fire_01.wav | - | 2.255 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/pain/tank_fire_02.wav | - | 1.808 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/pain/tank_fire_03.wav | - | 1.568 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/pain/tank_fire_04.wav | - | 2.089 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/pain/tank_fire_05.wav | - | 2.100 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/pain/tank_fire_06.wav | - | 3.192 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/pain/tank_fire_07.wav | - | 1.887 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/pain/tank_fire_08.wav | - | 3.333 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/pain/tank_pain_01.wav | - | 0.922 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/pain/tank_pain_02.wav | - | 0.956 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/pain/tank_pain_03.wav | - | 1.195 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/pain/tank_pain_04.wav | - | 1.059 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/pain/tank_pain_05.wav | - | 0.830 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/pain/tank_pain_06.wav | - | 1.012 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/pain/tank_pain_07.wav | - | 1.179 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/pain/tank_pain_08.wav | - | 1.067 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/pain/tank_pain_09.wav | - | 0.873 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/pain/tank_pain_10.wav | - | 0.910 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/yell/tank_throw_01.wav | - | 1.879 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/yell/tank_throw_02.wav | - | 1.883 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/yell/tank_throw_03.wav | - | 2.241 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/yell/tank_throw_04.wav | - | 1.875 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/yell/tank_throw_05.wav | - | 1.703 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/yell/tank_throw_06.wav | - | 1.754 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/yell/tank_throw_09.wav | - | 1.870 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/yell/tank_throw_10.wav | - | 2.042 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/yell/tank_throw_11.wav | - | 2.132 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/yell/tank_yell_01.wav | GM | 1.246 | T0008, T0099 | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/yell/tank_yell_02.wav | - | 2.060 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/yell/tank_yell_03.wav | - | 1.580 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/yell/tank_yell_04.wav | - | 1.501 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/yell/tank_yell_05.wav | - | 1.664 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/yell/tank_yell_06.wav | - | 1.723 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/yell/tank_yell_07.wav | - | 1.715 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/yell/tank_yell_08.wav | - | 2.024 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/yell/tank_yell_09.wav | - | 1.955 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/yell/tank_yell_10.wav | - | 2.109 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/yell/tank_yell_12.wav | - | 2.246 | — | Git
Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/voice/yell/tank_yell_16.wav | - | 1.918 | — | Git
Assets/FPS/Features/Characters/Content/Enemies/Tanker/source/Dante Beast FPSC Pack/Audio/dantepunch.wav | GM | 1.995 | T0086, T0096 | Git
Assets/FPS/Features/Characters/Content/Enemies/Tanker/source/Dante Beast FPSC Pack/Audio/danteroar.wav | GM | 1.736 | T0086, T0096 | Git
Assets/FPS/Features/Characters/Content/Enemies/Tanker/source/Dante Beast FPSC Pack/Audio/danterun.wav | GM | 0.786 | T0086 | Git
Assets/FPS/Features/Characters/Content/Enemies/Tanker/source/Dante Beast FPSC Pack/Audio/dantesmash.wav | GM | 2.050 | T0086, T0096 | Git
Assets/FPS/Features/Characters/Content/Enemies/Tanker/source/Dante Beast FPSC Pack/Audio/dantewalk.wav | - | 1.123 | — | Git
~~~

</details>

<details>
<summary>ES — Screamer, Infector và Copzombie (54 tệp)</summary>

~~~text
Đường dẫn | Build tĩnh | Độ dài WAV (s) | Dùng bởi | Trạng thái Git
Assets/FPS/Features/Characters/Content/Enemies/Copzombie/Prefabs/Materials/FuzZombie_body_diffuse.mat | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/Copzombie/Prefabs/Materials/FuzZombie_diffuse.mat | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/Copzombie/Prefabs/copzombie_l_actisdato.controller | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/Copzombie/Prefabs/copzombie_l_actisdato.fbm/FuzZombie_body_diffuse.png | GM | — | T0078, T0080 | Git
Assets/FPS/Features/Characters/Content/Enemies/Copzombie/Prefabs/copzombie_l_actisdato.fbm/FuzZombie_diffuse.png | GM | — | T0077, T0079, T0081 | Git
Assets/FPS/Features/Characters/Content/Enemies/Copzombie/Prefabs/copzombie_l_actisdato.fbm/FuzZombie_normal.png | GM | — | T0077, T0078, T0079, T0080, T0081 | Git
Assets/FPS/Features/Characters/Content/Enemies/Copzombie/Prefabs/copzombie_l_actisdato.fbm/FuzZombie_specular.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/Copzombie/Prefabs/copzombie_l_actisdato.fbx | GM | — | T0082 | Git
Assets/FPS/Features/Characters/Content/Enemies/Copzombie/Prefabs/copzombie_l_actisdato.prefab | GM | — | T0001, T1016 | Git
Assets/FPS/Features/Characters/Content/Enemies/Infector/Infector.fbx | GM | — | T0084, T0086 | Git
Assets/FPS/Features/Characters/Content/Enemies/Infector/InfectorAnim.controller | GM | — | T0086 | Git
Assets/FPS/Features/Characters/Content/Enemies/Infector/Materials/Mat_Infector_Body.mat | GM | — | T0086 | Git
Assets/FPS/Features/Characters/Content/Enemies/Infector/Prefabs/Infector.prefab | GM | — | T0001, T1016 | Git
Assets/FPS/Features/Characters/Content/Enemies/Infector/Textures/Infector_BaseColor.png | GM | — | T0087 | Git
Assets/FPS/Features/Characters/Content/Enemies/Infector/Textures/Infector_Emission.png | GM | — | T0085, T0087 | Git
Assets/FPS/Features/Characters/Content/Enemies/Infector/Textures/Infector_MetallicRoughness.png | GM | — | T0085, T0087 | Git
Assets/FPS/Features/Characters/Content/Enemies/Infector/Textures/Infector_Normal.png | GM | — | T0085, T0087 | Git
Assets/FPS/Features/Characters/Content/Enemies/Infector/Textures/Mat_Infector_Body.mat | GM | — | T0083 | Git
Assets/FPS/Features/Characters/Content/Enemies/Screamer/Animations/Attack.fbx | GM | — | T0088 | Git
Assets/FPS/Features/Characters/Content/Enemies/Screamer/Animations/Death.fbx | GM | — | T0088 | Git
Assets/FPS/Features/Characters/Content/Enemies/Screamer/Animations/Idle.fbx | GM | — | T0088 | Git
Assets/FPS/Features/Characters/Content/Enemies/Screamer/Animations/Run.fbx | GM | — | T0088 | Git
Assets/FPS/Features/Characters/Content/Enemies/Screamer/Animations/Scream.fbx | GM | — | T0088 | Git
Assets/FPS/Features/Characters/Content/Enemies/Screamer/Animations/Screamer.controller | GM | — | T0096 | Git
Assets/FPS/Features/Characters/Content/Enemies/Screamer/Animations/Walk.fbx | GM | — | T0088 | Git
Assets/FPS/Features/Characters/Content/Enemies/Screamer/Materials/M_BookHeadMonster_part_1.mat | GM | — | T0095 | Git
Assets/FPS/Features/Characters/Content/Enemies/Screamer/Materials/M_BookHeadMonster_part_2.mat | GM | — | T0095 | Git
Assets/FPS/Features/Characters/Content/Enemies/Screamer/Materials/M_BookHeadMonster_part_3.mat | GM | — | T0095 | Git
Assets/FPS/Features/Characters/Content/Enemies/Screamer/Materials/M_BookHeadMonster_withBlood_part_1.mat | GM | — | T0096 | Git
Assets/FPS/Features/Characters/Content/Enemies/Screamer/Materials/M_BookHeadMonster_withBlood_part_2.mat | GM | — | T0096 | Git
Assets/FPS/Features/Characters/Content/Enemies/Screamer/Materials/M_BookHeadMonster_withBlood_part_3.mat | GM | — | T0096 | Git
Assets/FPS/Features/Characters/Content/Enemies/Screamer/Materials/part_1.mat | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/Screamer/Materials/part_2.mat | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/Screamer/Materials/part_3.mat | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/Screamer/Models/BookHeadMonster.fbx | GM | — | T0096 | Git
Assets/FPS/Features/Characters/Content/Enemies/Screamer/Prefabs/BookHeadMonster_withBlood.prefab | GM | — | T0001, T1016 | Git
Assets/FPS/Features/Characters/Content/Enemies/Screamer/Textures/T_BookHeadMonster_part_1_AlbedoTransparency.png | GM | — | T0089 | Git
Assets/FPS/Features/Characters/Content/Enemies/Screamer/Textures/T_BookHeadMonster_part_1_MetallicSmoothness.png | GM | — | T0089 | Git
Assets/FPS/Features/Characters/Content/Enemies/Screamer/Textures/T_BookHeadMonster_part_1_Normal.png | GM | — | T0089 | Git
Assets/FPS/Features/Characters/Content/Enemies/Screamer/Textures/T_BookHeadMonster_part_2_AlbedoTransparency.png | GM | — | T0090 | Git
Assets/FPS/Features/Characters/Content/Enemies/Screamer/Textures/T_BookHeadMonster_part_2_MetallicSmoothness.png | GM | — | T0090 | Git
Assets/FPS/Features/Characters/Content/Enemies/Screamer/Textures/T_BookHeadMonster_part_2_Normal.png | GM | — | T0090 | Git
Assets/FPS/Features/Characters/Content/Enemies/Screamer/Textures/T_BookHeadMonster_part_3_AlbedoTransparency.png | GM | — | T0091 | Git
Assets/FPS/Features/Characters/Content/Enemies/Screamer/Textures/T_BookHeadMonster_part_3_MetallicSmoothness.png | GM | — | T0091 | Git
Assets/FPS/Features/Characters/Content/Enemies/Screamer/Textures/T_BookHeadMonster_part_3_Normal.png | GM | — | T0091 | Git
Assets/FPS/Features/Characters/Content/Enemies/Screamer/Textures/With Blood/T_BookHeadMonster_withBlood_part_1_AlbedoTransparency.png | GM | — | T0092 | Git
Assets/FPS/Features/Characters/Content/Enemies/Screamer/Textures/With Blood/T_BookHeadMonster_withBlood_part_1_MetallicSmoothness.png | GM | — | T0092 | Git
Assets/FPS/Features/Characters/Content/Enemies/Screamer/Textures/With Blood/T_BookHeadMonster_withBlood_part_1_Normal.png | GM | — | T0092 | Git
Assets/FPS/Features/Characters/Content/Enemies/Screamer/Textures/With Blood/T_BookHeadMonster_withBlood_part_2_AlbedoTransparency.png | GM | — | T0093 | Git
Assets/FPS/Features/Characters/Content/Enemies/Screamer/Textures/With Blood/T_BookHeadMonster_withBlood_part_2_MetallicSmoothness.png | GM | — | T0093 | Git
Assets/FPS/Features/Characters/Content/Enemies/Screamer/Textures/With Blood/T_BookHeadMonster_withBlood_part_2_Normal.png | GM | — | T0093 | Git
Assets/FPS/Features/Characters/Content/Enemies/Screamer/Textures/With Blood/T_BookHeadMonster_withBlood_part_3_AlbedoTransparency.png | GM | — | T0094 | Git
Assets/FPS/Features/Characters/Content/Enemies/Screamer/Textures/With Blood/T_BookHeadMonster_withBlood_part_3_MetallicSmoothness.png.png | GM | — | T0094 | Git
Assets/FPS/Features/Characters/Content/Enemies/Screamer/Textures/With Blood/T_BookHeadMonster_withBlood_part_3_Normal.png | GM | — | T0094 | Git
~~~

</details>

<details>
<summary>E — Zombie, rig và bản biến thể (134 tệp)</summary>

~~~text
Đường dẫn | Build tĩnh | Độ dài WAV (s) | Dùng bởi | Trạng thái Git
Assets/FPS/Features/Characters/Content/Enemies/AppearanceVariants/ZombieMale_AAB/ZombieMale_Body_MAT_V1_ZombieMale_AAB.mat | GM | — | T0109 | Git
Assets/FPS/Features/Characters/Content/Enemies/AppearanceVariants/ZombieMale_AAB/ZombieMale_Head_V1_MAT_ZombieMale_AAB.mat | GM | — | T0109 | Git
Assets/FPS/Features/Characters/Content/Enemies/AppearanceVariants/ZombieMale_AAB/ZombieMale_LowerBody_MAT_V1_ZombieMale_AAB.mat | GM | — | T0109 | Git
Assets/FPS/Features/Characters/Content/Enemies/AppearanceVariants/ZombieMale_AAB/ZombieMale_Shirt_MAT_V1_ZombieMale_AAB.mat | GM | — | T0109 | Git
Assets/FPS/Features/Characters/Content/Enemies/AppearanceVariants/ZombieMale_AAB/ZombieMale_Teeth_MAT_V1_ZombieMale_AAB.mat | GM | — | T0109 | Git
Assets/FPS/Features/Characters/Content/Enemies/AppearanceVariants/ZombieMale_AAB_BodyParts/ZombieMale_Body_MAT_V1_ZombieMale_AAB_BodyParts.mat | GM | — | T0110 | Git
Assets/FPS/Features/Characters/Content/Enemies/AppearanceVariants/ZombieMale_AAB_BodyParts/ZombieMale_Head_V1_MAT_ZombieMale_AAB_BodyParts.mat | GM | — | T0110 | Git
Assets/FPS/Features/Characters/Content/Enemies/AppearanceVariants/ZombieMale_AAB_BodyParts/ZombieMale_LowerBody_MAT_V1_ZombieMale_AAB_BodyParts.mat | GM | — | T0110 | Git
Assets/FPS/Features/Characters/Content/Enemies/AppearanceVariants/ZombieMale_AAB_BodyParts/ZombieMale_Shirt_MAT_V1_ZombieMale_AAB_BodyParts.mat | GM | — | T0110 | Git
Assets/FPS/Features/Characters/Content/Enemies/AppearanceVariants/ZombieRig/ZombieHQ_material4_Albedo_ZombieRig.mat | GM | — | T0119 | Git
Assets/FPS/Features/Characters/Content/Enemies/AppearanceVariants/ZombieRig/ZombieHQ_material5_AlbedoTransparency_ZombieRig.mat | GM | — | T0119 | Git
Assets/FPS/Features/Characters/Content/Enemies/AppearanceVariants/ZombieRig/ZombieHQ_material_AlbedoTransparency_ZombieRig.mat | GM | — | T0119 | Git
Assets/FPS/Features/Characters/Content/Enemies/AppearanceVariants/ZombieRig/material.003_ZombieRig.mat | GM | — | T0119 | Git
Assets/FPS/Features/Characters/Content/Enemies/AppearanceVariants/ZombieRig/material.005_ZombieRig.mat | GM | — | T0119 | Git
Assets/FPS/Features/Characters/Content/Enemies/AppearanceVariants/Zombiegirl_W_Kurniawan/zombie_body_diffuse_Zombiegirl_W_Kurniawan.mat | GM | — | T0122 | Git
Assets/FPS/Features/Characters/Content/Enemies/AppearanceVariants/Zombiegirl_W_Kurniawan/zombie_diffuse_Zombiegirl_W_Kurniawan.mat | GM | — | T0122 | Git
Assets/FPS/Features/Characters/Content/Enemies/AppearanceVariants/copzombie_l_actisdato/body_M1_copzombie_l_actisdato.mat | GM | — | T0082 | Git
Assets/FPS/Features/Characters/Content/Enemies/AppearanceVariants/copzombie_l_actisdato/body_M_copzombie_l_actisdato.mat | GM | — | T0082 | Git
Assets/FPS/Features/Characters/Content/Enemies/AppearanceVariants/copzombie_l_actisdato/glass_hair_M_copzombie_l_actisdato.mat | GM | — | T0082 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieAnimation/Humanoid/Source/ZombieHumanoid_Attack.fbx | GM | — | T0100 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieAnimation/Humanoid/Source/ZombieHumanoid_Death.fbx | GM | — | T0100 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieAnimation/Humanoid/Source/ZombieHumanoid_Idle.fbx | GM | — | T0100 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieAnimation/Humanoid/Source/ZombieHumanoid_Run.fbx | GM | — | T0100 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieAnimation/Humanoid/Source/ZombieHumanoid_Walk.fbx | GM | — | T0100 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieAnimation/Humanoid/ZombieHumanoid.controller | GM | — | T0109, T0110, T0119 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieAnimation/Prefabs/Run.anim | GM | — | T0101 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieAnimation/Prefabs/ZombieAnim.controller | GM | — | T0082, T0122 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieAnimation/Prefabs/running crawl.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieAnimation/Prefabs/zombie attack.fbx | GM | — | T0101 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieAnimation/Prefabs/zombie biting (2).fbx | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieAnimation/Prefabs/zombie biting.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieAnimation/Prefabs/zombie crawl.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieAnimation/Prefabs/zombie death.fbx | GM | — | T0101 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieAnimation/Prefabs/zombie dying.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieAnimation/Prefabs/zombie idle.fbx | GM | — | T0101 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieAnimation/Prefabs/zombie neck bite.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieAnimation/Prefabs/zombie run.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieAnimation/Prefabs/zombie scream.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieAnimation/Prefabs/zombie walk.fbx | GM | — | T0101 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Materials/Terrain_MAT.mat | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Materials/ZombieMale_Body_MAT_V1.mat | GM | — | T0107, T0108 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Materials/ZombieMale_Head_V1_MAT.mat | GM | — | T0107, T0108 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Materials/ZombieMale_LowerBody_MAT_V1.mat | GM | — | T0107, T0108 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Materials/ZombieMale_Shirt_MAT_V1.mat | GM | — | T0107, T0108 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Materials/ZombieMale_Teeth_MAT_V1.mat | GM | — | T0108 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Materials/Zombie_Eyes_MAT_V1.mat | GM | — | T0107, T0108 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Models/ZombieMale_AAB.fbx | GM | — | T0108 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Models/ZombieMale_AAB_BodyParts.fbx | GM | — | T0107 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Prefabs/Source/ZombieMale_AAB_BodyParts_Source.prefab | GM | — | T0110 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Prefabs/Source/ZombieMale_AAB_Source.prefab | GM | — | T0109 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Prefabs/ZombieMale_AAB.prefab | GM | — | T0001, T1016 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Prefabs/ZombieMale_AAB_BodyParts.prefab | GM | — | T0001, T1016 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Shaders/Corsica_Sky_HDRI 2.mat | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Shaders/Panorama 2.exr | - | — | T0111 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Shaders/Standard_SNP_DoubleSided_AAB.shader | GM | — | T0064, T0065, T0068, T0069, T0104, T0105 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Textures/ZombieMale_Body_MAT_AO_V1.png | GM | — | T0062, T0066, T0102 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Textures/ZombieMale_Body_MAT_V1 1_MaskMap.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Textures/ZombieMale_Head_MAT_AO_V1.png | GM | — | T0063, T0067, T0103 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Textures/ZombieMale_Head_MAT_AlbedoTransparency_V2.png | GM | — | T0063, T0067, T0103 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Textures/ZombieMale_Head_MAT_AlbedoTransparency_V7_1.png | GM | — | T0062, T0066, T0102 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Textures/ZombieMale_Head_MAT_MetallicSmoothness_V2.png | GM | — | T0063, T0067, T0103 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Textures/ZombieMale_Head_MAT_MetallicSmoothness_V7_2.png | GM | — | T0062, T0066, T0102 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Textures/ZombieMale_Head_MAT_Normal_V2.png | GM | — | T0063, T0067, T0103 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Textures/ZombieMale_Head_MAT_Normal_V7_3.png | GM | — | T0062, T0066, T0102 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Textures/ZombieMale_Head_V1_MAT 1_MaskMap.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Textures/ZombieMale_LowerBody_MAT_AO_V1.png | GM | — | T0064, T0068, T0104 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Textures/ZombieMale_LowerBody_MAT_AlbedoTransparency_V7.png | GM | — | T0064, T0068, T0104 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Textures/ZombieMale_LowerBody_MAT_MetallicSmoothness_V7.png | GM | — | T0064, T0068, T0104 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Textures/ZombieMale_LowerBody_MAT_Normal_V7.png | GM | — | T0064, T0068, T0104 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Textures/ZombieMale_LowerBody_MAT_V1 1_MaskMap.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Textures/ZombieMale_Shirt_MAT_AO_V1.png | GM | — | T0065, T0069, T0105 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Textures/ZombieMale_Shirt_MAT_AlbedoTransparency_V7.png | GM | — | T0065, T0069, T0105 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Textures/ZombieMale_Shirt_MAT_MetallicSmoothness_V7.png | GM | — | T0065, T0069, T0105 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Textures/ZombieMale_Shirt_MAT_Normal_V7.png | GM | — | T0065, T0069, T0105 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Textures/ZombieMale_Shirt_MAT_V1 1_MaskMap.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Textures/Zombie_Eyes_MAT_AlbedoTransparency_V5.png | GM | — | T0106 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Textures/Zombie_Eyes_MAT_MetallicSmoothness_V1.png | GM | — | T0106 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Textures/Zombie_Eyes_MAT_Normal_V1.png | GM | — | T0106 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Textures/Zombie_Eyes_MAT_V1 1_MaskMap.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieRig/Materials/RetopoPantsUV_TXTR.mat | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieRig/Materials/ZombieHQ_material4_Albedo.mat | - | — | T0118 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieRig/Materials/ZombieHQ_material5_AlbedoTransparency.mat | - | — | T0118 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieRig/Materials/ZombieHQ_material_AlbedoTransparency.mat | - | — | T0118 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieRig/Materials/material.001.mat | GM | — | T0118, T0119 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieRig/Materials/material.002.mat | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieRig/Materials/material.003.mat | - | — | T0118 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieRig/Materials/material.005.mat | - | — | T0118 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieRig/Materials/material.mat | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieRig/Models/ZombieRig.fbx | GM | — | T0118, T0119 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieRig/Prefabs/Source/ZombieRig_Source.prefab | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieRig/Prefabs/ZombieRig.prefab | GM | — | T0001, T1016 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieRig/Textures/PantsALpha1.png | GM | — | T0070, T0112 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieRig/Textures/ZombieHQ_material1_Normal.png | GM | — | T0115 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieRig/Textures/ZombieHQ_material1_SpecularSmoothness.png | GM | — | T0115 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieRig/Textures/ZombieHQ_material2_AlbedoTransparency.png | GM | — | T0073, T0116 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieRig/Textures/ZombieHQ_material2_Ambient.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieRig/Textures/ZombieHQ_material2_Normal.png | GM | — | T0073, T0116 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieRig/Textures/ZombieHQ_material2_SpecularSmoothness.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieRig/Textures/ZombieHQ_material3_AlbedoTransparency.png | GM | — | T0074, T0117 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieRig/Textures/ZombieHQ_material3_Ambient.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieRig/Textures/ZombieHQ_material3_Normal.png | GM | — | T0074, T0117 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieRig/Textures/ZombieHQ_material3_SpecularSmoothness.png | GM | — | T0071, T0074, T0113, T0117 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieRig/Textures/ZombieHQ_material4_Albedo.png | GM | — | T0070, T0112 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieRig/Textures/ZombieHQ_material4_AlbedoTransparency.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieRig/Textures/ZombieHQ_material4_Ambient.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieRig/Textures/ZombieHQ_material4_Normal.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieRig/Textures/ZombieHQ_material4_SpecularSmoothness.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieRig/Textures/ZombieHQ_material5_AlbedoTransparency.png | GM | — | T0071, T0113 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieRig/Textures/ZombieHQ_material5_Ambient.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieRig/Textures/ZombieHQ_material5_Normal.png | GM | — | T0070, T0071, T0112, T0113 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieRig/Textures/ZombieHQ_material5_SpecularSmoothness.png | GM | — | T0070, T0112 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieRig/Textures/ZombieHQ_material_AlbedoTransparency.png | GM | — | T0072, T0114 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieRig/Textures/ZombieHQ_material_Normal.png | GM | — | T0072, T0114 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombieRig/Textures/ZombieHQ_material_SpecularSmoothness.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombiegirlW/Prefabs/Materials/zombie_body_diffuse.mat | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombiegirlW/Prefabs/Materials/zombie_diffuse.mat | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombiegirlW/Prefabs/Zombiegirl W Kurniawan.fbm/zombie_body_diffuse.png | GM | — | T0075, T0120 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombiegirlW/Prefabs/Zombiegirl W Kurniawan.fbm/zombie_diffuse.png | GM | — | T0076, T0121 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombiegirlW/Prefabs/Zombiegirl W Kurniawan.fbm/zombie_normal.png | GM | — | T0075, T0076, T0120, T0121 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombiegirlW/Prefabs/Zombiegirl W Kurniawan.fbm/zombie_specular.png | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombiegirlW/Prefabs/Zombiegirl W Kurniawan.fbx | GM | — | T0122 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombiegirlW/Prefabs/Zombiegirl W Kurniawan.prefab | GM | — | T0001, T1016 | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombiegirlW/Prefabs/running crawl.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombiegirlW/Prefabs/zombie attack.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombiegirlW/Prefabs/zombie biting (2).fbx | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombiegirlW/Prefabs/zombie biting.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombiegirlW/Prefabs/zombie crawl.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombiegirlW/Prefabs/zombie death.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombiegirlW/Prefabs/zombie dying.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombiegirlW/Prefabs/zombie idle.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombiegirlW/Prefabs/zombie neck bite.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombiegirlW/Prefabs/zombie run.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombiegirlW/Prefabs/zombie scream.fbx | - | — | — | Git
Assets/FPS/Features/Characters/Content/Enemies/ZombiegirlW/Prefabs/zombie walk.fbx | - | — | — | Git
~~~

</details>

<details>
<summary>N — CC BY-NC, LAB_C2/C3 và bản phái sinh (82 tệp)</summary>

~~~text
Đường dẫn | Build tĩnh | Độ dài WAV (s) | Dùng bởi | Trạng thái Git
Assets/FPS/Features/Missions/Content/ApprovedProps/FumeHood.prefab | G | — | T1016 | Git
Assets/FPS/Features/Missions/Content/ApprovedProps/LabWorkBench.prefab | - | — | — | Git
Assets/FPS/Features/World/Generated/TwoSided/LAB_C3_Cabinet1_Door.001_Flipped.asset | - | — | — | Git
Assets/FPS/Features/World/Generated/TwoSided/LAB_C3_Cabinet1_Door.003_Flipped.asset | - | — | — | Git
Assets/FPS/Features/World/Generated/TwoSided/LAB_C3_Cabinet1_Door.004_Flipped.asset | - | — | — | Git
Assets/FPS/Features/World/Generated/TwoSided/LAB_C3_Cabinet1_Door.006_Flipped.asset | - | — | — | Git
Assets/FPS/Features/World/Generated/TwoSided/LAB_C3_Cabinet1_Door.007_Flipped.asset | - | — | — | Git
Assets/FPS/Features/World/Generated/TwoSided/LAB_C3_Cabinet1_Door.009_Flipped.asset | - | — | — | Git
Assets/FPS/Features/World/Generated/TwoSided/LAB_C3_Cabinet1_Door.010_Flipped.asset | - | — | — | Git
Assets/FPS/Features/World/Generated/TwoSided/LAB_C3_Cabinet1_Door_Flipped.asset | - | — | — | Git
Assets/FPS/Features/World/Generated/TwoSided/LAB_C3_Plane.001_Flipped.asset | - | — | — | Git
Assets/FPS/Features/World/Generated/TwoSided/LAB_C3_Plane.002_Flipped.asset | - | — | — | Git
Assets/ThirdParty/ApprovedProps/LAB_C2/ImportData.json | - | — | — | Git
Assets/ThirdParty/ApprovedProps/LAB_C2/Materials/Glass.mat | G | — | T0153, T1022 | Git
Assets/ThirdParty/ApprovedProps/LAB_C2/Materials/Material.001.mat | G | — | T0153, T1022 | Git
Assets/ThirdParty/ApprovedProps/LAB_C2/Materials/Material.mat | G | — | T0153, T1022 | Git
Assets/ThirdParty/ApprovedProps/LAB_C2/Materials/air_in.mat | G | — | T0153, T1022 | Git
Assets/ThirdParty/ApprovedProps/LAB_C2/Materials/body.mat | G | — | T0153, T1022 | Git
Assets/ThirdParty/ApprovedProps/LAB_C2/Materials/coat.mat | G | — | T0153, T1022 | Git
Assets/ThirdParty/ApprovedProps/LAB_C2/Materials/door.mat | G | — | T0153, T1022 | Git
Assets/ThirdParty/ApprovedProps/LAB_C2/Materials/frame.mat | G | — | T0153, T1022 | Git
Assets/ThirdParty/ApprovedProps/LAB_C2/Models/LAB_C2.fbx | G | — | T0153 | Git
Assets/ThirdParty/ApprovedProps/LAB_C2/Textures/Web_1920___1.png | G | — | T1020 | Git
Assets/ThirdParty/ApprovedProps/LAB_C2/Textures/iPhone_12-12_Pro___1.png | G | — | T1021 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/ImportData.json | - | — | — | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/Cabinet_material.mat | - | — | T0155, T1033 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/Door_material.mat | - | — | T0155, T1033 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/Glass.001.mat | - | — | T1033 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/Glass.mat | - | — | T1033 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/Material.001.mat | - | — | T0155, T1033 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/Material.002.mat | - | — | T1033 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/Material.003.mat | - | — | T1033 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/Material.004.mat | - | — | T1033 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/Material.005.mat | - | — | T1033 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/Petri_dish.mat | - | — | T1033 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/air_in.mat | - | — | T1033 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/body.mat | - | — | T1033 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/coat.002.mat | - | — | T0155, T1033 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/coat.007.mat | - | — | T1033 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/coat.008.mat | - | — | T1033 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/coat.mat | - | — | T1033 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/coat_logo.003.mat | - | — | T1033 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/cover.003.mat | - | — | T1033 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/cylinder.mat | - | — | T1033 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/dest_mid_wall.mat | - | — | T1033 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/door.mat | - | — | T1033 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/floor.mat | - | — | T1033 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/frame.001.mat | - | — | T0155, T1033 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/frame.mat | - | — | T1033 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/hood.001.mat | - | — | T1033 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/joint_cover.001.mat | - | — | T1033 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/joint_cover.002.mat | - | — | T1033 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/joint_cover.006.mat | - | — | T1033 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/joint_cover.007.mat | - | — | T1033 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/joit.001.mat | - | — | T1033 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/joit.mat | - | — | T1033 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/meta.mat | - | — | T1033 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/meta_siver.005.mat | - | — | T1033 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/meta_siver.006.mat | - | — | T1033 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/meta_siver.mat | - | — | T1033 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/phone_screen.mat | - | — | T1033 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/pip1.mat | - | — | T1033 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/pip2.mat | - | — | T1033 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/wall.001.mat | - | — | T1033 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/wall.mat | - | — | T1033 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/watch.mat | - | — | T1033 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Models/LAB_C3.fbx | - | — | T0155 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Textures/4.png | - | — | T1029 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Textures/Instagram_Story__1.png | - | — | T1032 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Textures/Instagram_Story__2.png | - | — | T1027 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Textures/Instagram_Story__3.png | - | — | T1026 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Textures/Web_1920__1.png | - | — | T1023 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Textures/WhiteStuccoWall03_1K_BaseColor.png | - | — | T1028, T1030, T1031 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Textures/WhiteStuccoWall03_1K_Normal.png | - | — | T1028, T1030, T1031 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Textures/WhiteStuccoWall03_1K_Roughness.png | - | — | — | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Textures/dest_mid_wall_MetallicSmoothness.png | - | — | T1028 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Textures/iPhone_12-12_Pro__1.png | - | — | T1025 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Textures/mid_desk_ao-WhiteStuccoWall03_1K_Roughness.png | - | — | — | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Textures/wall.001_MetallicSmoothness.png | - | — | T1030 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Textures/wall_MetallicSmoothness.png | - | — | T1031 | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Textures/wall_ao-WhiteStuccoWall03_1K_Roughness.png | - | — | — | Git
Assets/ThirdParty/ApprovedProps/LAB_C3/Textures/画板___1.png | - | — | T1024 | Git
~~~

</details>

<details>
<summary>L — Kiến trúc ExperimentFacility (87 tệp)</summary>

~~~text
Đường dẫn | Build tĩnh | Độ dài WAV (s) | Dùng bởi | Trạng thái Git
Assets/FPS/Features/World/Content/ExperimentFacility/Data/Camera Profile.asset | - | — | — | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Data/ExperimentFacilityLighting.lighting | - | — | — | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Data/ExperimentFacilityNavMesh.asset | - | — | — | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Materials/GlassBlue.mat | G | — | T1016 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Materials/Graphite.mat | G | — | T1016 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Materials/Lab_Default-Material.mat | G | — | T0722, T1016 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Materials/Lab_Enamel.mat | - | — | — | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Materials/Lab_Floor.mat | G | — | T1016 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Materials/Lab_Glass.mat | G | — | T1016 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Materials/Lab_Plaque.mat | - | — | — | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Materials/Lab_Steel.mat | - | — | — | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Materials/Lab_Teal.mat | - | — | — | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Materials/Lab_Warning.mat | - | — | — | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Materials/LightWhite.mat | - | — | — | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Materials/Porcelain.mat | G | — | T1016 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Materials/Source/Diffuse_01.mat | G | — | T0694, T0695, T0696, T0697, T0698, T0699, T0700, T0701, T0702, T0703, T0704, T0705, T0706, T0707, T0708, T0709, T0710, T0723, T0724, T0725, T0726, T0727, T0728, T0729, T0730, T0731, T0732, T0733, T0734, T0735, T0736, T0737, T0738, T0739, T0740, T0741, T0742, T0743, T0744 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Materials/Source/Glass.mat | - | — | T0696, T0725 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Materials/Source/Neon_01.mat | G | — | T0694, T0695, T0700, T0706, T0707, T0708, T0709, T0710, T0723, T0724, T0729, T0736, T0737, T0738, T0739, T0740, T0741, T0742, T0743, T0744 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Materials/Source_Barrel_v2.mat | - | — | T0711 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Materials/Source_Diffuse_01.mat | G | — | T0712, T0714, T0715, T0716, T0718, T0719, T0720, T0746, T0747, T1016 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Materials/Source_Electric_box_v2.mat | G | — | T0745, T1016 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Materials/Source_Electric_box_v3.mat | G | — | T0717, T1016 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Materials/Source_Generator_v1.mat | G | — | T0721, T1016 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Materials/Source_Glass.mat | G | — | T0716, T1016 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Materials/Source_Neon_01.mat | G | — | T0715, T0746, T0747, T1016 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Materials/Steel.mat | G | — | T1016 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Models/Source/Column_01_Top.FBX | - | — | T0723 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Models/Source/Door_Arch_01.FBX | G | — | T0715, T0724, T0736, T1016 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Models/Source/Door_Left_01.FBX | - | — | T0716, T0725 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Models/Source/Fan_01.FBX | - | — | T0718, T0726 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Models/Source/Floor_01.FBX | - | — | T0712, T0719, T0720, T0727, T0731, T0736, T0737, T0738, T0739 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Models/Source/Floor_Small_01.FBX | - | — | T0714, T0728, T0736 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Models/Source/Light_01.FBX | G | — | T0729, T0738 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Models/Source/Roof_01.FBX | G | — | T0730, T0736, T0737, T0738, T0739 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Models/Source/Roof_Angle_01.FBX | G | — | T0732, T0736 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Models/Source/Roof_Angle_Large_01.FBX | - | — | T0733 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Models/Source/Roof_Angle_Smal_01.FBX | - | — | T0734 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Models/Source/Roof_Door_01.FBX | - | — | T0735, T0736 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Models/Source/Wall_Arc_90_01.FBX | - | — | T0740 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Models/Source/Wall_Arc_90_02.FBX | - | — | T0736, T0741 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Models/Source/Wall_HalfArc_90_02.FBX | - | — | T0742, T0746 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Models/Source/Wall_HalfArc_90_03.FBX | - | — | T0743 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Models/Source/Wall_Simple_01.FBX | G | — | T0736, T0737, T0738, T0739, T0744, T0747 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Barrel.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Ceiling3x3.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/DoorDoubleOpen.prefab | - | — | T0714 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/DoorTransition6x1.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Door_Arch_01.prefab | - | — | T0713 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Door_Left_01.prefab | - | — | T0713 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/ElectricalCabinet.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Fan_01.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Floor3x3.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/FloorBand3x18.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Generator.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Source/Column_01_Top.prefab | - | — | T0748 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Source/Door_Arch_01.prefab | - | — | T0748 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Source/Door_Left_01.prefab | - | — | T0748 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Source/Fan_01.prefab | - | — | T0748 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Source/Floor_01.prefab | - | — | T0748 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Source/Floor_Small_01.prefab | - | — | T0748 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Source/Light_01.prefab | G | — | T0748, T1016 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Source/Roof_01.prefab | G | — | T0748, T1016 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Source/Roof_02.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Source/Roof_Angle_01.prefab | G | — | T0748, T1016 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Source/Roof_Angle_Large_01.prefab | - | — | T0748 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Source/Roof_Angle_Smal_01.prefab | - | — | T0748 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Source/Roof_Door_01.prefab | - | — | T0748 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Source/Room_Big_Part_01.prefab | - | — | T0748 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Source/Room_Big_Part_02.prefab | - | — | T0748 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Source/Room_Big_Part_03.prefab | - | — | T0748 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Source/Room_Big_Part_04.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Source/Wall_Arc_90_01.prefab | - | — | T0748 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Source/Wall_Arc_90_02.prefab | - | — | T0748 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Source/Wall_HalfArc_90_02.prefab | - | — | T0748 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Source/Wall_HalfArc_90_03.prefab | - | — | T0748 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Source/Wall_Simple_01.prefab | G | — | T0748, T1016 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/WallCabinet.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Wall_HalfArc_90_02.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Wall_Simple_01.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Scenes/Source/Test_Map.unity | - | — | — | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Scenes/Source/Test_Map/LightingData.asset | - | — | T0748 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Scenes/Source/Test_MapSettings.lighting | - | — | T0748 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Textures/Ambient_01.png | G | — | T0686, T0689 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Textures/Diffuse_01.png | G | — | T0686, T0689 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Textures/Metal_01.tif | G | — | T0686, T0689 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Textures/Neon.png | G | — | T0687, T0693 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Textures/Normal_01.png | G | — | T0686, T0689 | Git
~~~

</details>

<details>
<summary>B — World và bản bake/chỉnh mesh (2,627 tệp)</summary>

~~~text
Đường dẫn | Build tĩnh | Độ dài WAV (s) | Dùng bởi | Trạng thái Git
Assets/FPS/Features/World/Content/AsylumFacility/Data/AsylumFacilityLighting.lighting | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Data/AsylumNavigation.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Materials/AsylumExterior_Roof.mat | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Materials/AsylumExterior_Wall.mat | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Materials/AsylumExterior_WindowTrim.mat | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/Bathroom_ExteriorFaces_ExtFill.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/Bathroom_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/Bathroom_ExteriorFaces_WinTrim.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/Bathroom_facing_ExteriorFaces_ExtFill.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/Bathroom_facing_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/Bathroom_roof_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/Bedroom_ExteriorFaces_ExtFill.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/Bedroom_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/Bedroom_ExteriorFaces_WinTrim.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/Bedroom_facing_ExteriorFaces_ExtFill.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/Bedroom_facing_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/Bedroom_facing_ExteriorFaces_WinTrim.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/Bedroom_roof_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/Classroom_ExteriorFaces_ExtFill.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/Classroom_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/Classroom_ExteriorFaces_WinTrim.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/Classroom_roof_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/DayRoom_ExteriorFaces_ExtFill.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/DayRoom_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/DayRoom_ExteriorFaces_WinTrim.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/DayRoom_facing_ExteriorFaces_ExtFill.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/DayRoom_facing_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/DayRoom_roof_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/DiningRoom_ExteriorFaces_ExtFill.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/DiningRoom_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/DiningRoom_ExteriorFaces_WinTrim.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/DiningRoom_WindowFrame_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/DiningRoom_facing_ExteriorFaces_ExtFill.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/DiningRoom_facing_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/DiningRoom_facing_ExteriorFaces_WinTrim.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/DiningRoom_roof_ExteriorFaces_ExtFill.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/Dome_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/EastRoomJointA_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/EastRoomJointB_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/EastStockStoreyJoint_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/EastStoreyCap_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/EastStoreyJoint_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/EastUpperGapCap_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/EastUpperJointA_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/EastUpperJointB_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/EastUpperReturn_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/ExamRoom_ExteriorFaces_ExtFill.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/ExamRoom_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/ExamRoom_ExteriorFaces_WinTrim.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/ExamRoom_facing_ExteriorFaces_ExtFill.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/ExamRoom_facing_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/ExamRoom_roof_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/FrontRoomJoint0_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/FrontRoomJoint1_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/FrontRoomJoint2_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/FrontRoomJoint3_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/FrontRoomJoint4_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/FrontRoomJoint5_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/FrontRoomJoint6_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/FrontStoreyJoint_ExtFill.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/FrontStoreyJoint_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/Gatehouse_ExteriorFaces_ExtFill.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/Gatehouse_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/Gatehouse_ExteriorFaces_WinTrim.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/Gatehouse_facing_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/GuardRoom_ExteriorFaces_ExtFill.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/GuardRoom_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/GuardRoom_ExteriorFaces_WinTrim.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/GuardRoom_facing_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/HallDownstair_ExteriorFaces_ExtFill.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/HallDownstair_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/HallDownstair_roof_ExteriorFaces_ExtFill.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/HallUpstair_ExteriorFaces_ExtFill.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/HallUpstair_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/HallUpstair_roof_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/KitchenA_ExteriorFaces_ExtFill.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/KitchenA_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/KitchenA_ExteriorFaces_WinTrim.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/KitchenA_facing_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/KitchenA_roof_ExteriorFaces_ExtFill.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/KitchenStock_ExteriorFaces_ExtFill.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/KitchenStock_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/KitchenStock_facing_ExteriorFaces_ExtFill.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/KitchenStock_facing_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/KitchenStock_roof_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/Kitchen_ExteriorFaces_ExtFill.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/Kitchen_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/Kitchen_facing_ExteriorFaces_ExtFill.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/Kitchen_facing_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/Kitchen_roof_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/OfficeA_ExteriorFaces_ExtFill.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/OfficeA_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/OfficeA_ExteriorFaces_WinTrim.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/OfficeA_facing_ExteriorFaces_ExtFill.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/OfficeA_facing_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/Office_ExteriorFaces_ExtFill.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/Office_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/Office_ExteriorFaces_WinTrim.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/Office_facing_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/Office_roof_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/OriginalShaft_B2DoorOpen_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/Pillar_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/Stair_facing_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/Stairs_Left_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/Stock_ExteriorFaces_ExtFill.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/Stock_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/Stock_ExteriorFaces_WinTrim.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/Stock_facingFrame_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/Stock_facing_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/Surgery_ExteriorFaces_ExtFill.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/Surgery_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/Surgery_ExteriorFaces_WinTrim.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/Surgery_facing_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/Surgery_roof_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/ToiletWall_ExteriorFaces 1_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/ToiletWall_ExteriorFaces 2_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/ToiletWall_ExteriorFaces 3_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/ToiletWall_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/ToiletsA_roof_ExteriorFaces_ExtFill.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/ToiletsManA_ExteriorFaces_ExtFill.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/ToiletsManA_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/ToiletsManA_ExteriorFaces_WinTrim.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/ToiletsManA_facing_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/ToiletsMan_ExteriorFaces_ExtFill.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/ToiletsMan_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/ToiletsMan_facing_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/ToiletsWomanA_ExteriorFaces_ExtFill.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/ToiletsWomanA_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/ToiletsWomanA_ExteriorFaces_WinTrim.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/ToiletsWomanA_facing_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/ToiletsWoman_ExteriorFaces_ExtFill.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/ToiletsWoman_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/ToiletsWoman_facing_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/Toilets_roof_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/VisitRoom_ExteriorFaces_ExtFill.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/VisitRoom_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/VisitRoom_ExteriorFaces_WinTrim.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/VisitRoom_facing_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/WoodDownstair_ExteriorFaces_ExtFill.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/WoodDownstair_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/WoodDownstair_corners_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/WoodDownstair_frame_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/WoodUpstair_ExteriorFaces_ExtFill.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/WoodUpstair_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/WoodUpstair_corners_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Meshes/WoodUpstair_frame_ExteriorFaces_ExtSkin.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Textures${id}_MetallicSmoothness.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Textures/concrete_floor_worn_001_AO.jpg | G | — | T0317 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Textures/concrete_floor_worn_001_Albedo.jpg | G | — | T0317 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Textures/concrete_floor_worn_001_MetallicSmoothness.png | G | — | T0317 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Textures/concrete_floor_worn_001_Normal.jpg | G | — | T0317 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Textures/concrete_wall_003_AO.jpg | G | — | T0318, T0319 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Textures/concrete_wall_003_Albedo.jpg | G | — | T0318, T0319 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Textures/concrete_wall_003_MetallicSmoothness.png | G | — | T0318, T0319 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Textures/concrete_wall_003_Normal.jpg | G | — | T0318, T0319 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/AgedPlaster.mat | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Antlers.mat | G | — | T0494, T0496, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Antlers_2.mat | G | — | T0495, T0496, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Antlers_Wood.mat | G | — | T0494, T0495, T0496, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Bath.mat | G | — | T0496, T0498, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Bed.mat | G | — | T0496, T0501, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/BedFeather.mat | G | — | T0496, T0502, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Bench.mat | G | — | T0496, T0503, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/BigBoiler.mat | G | — | T0496, T0504, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/BigHangs 2.mat | G | — | T0496, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/BigHangs 3.mat | G | — | T0496, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/BigHangs.mat | G | — | T0496, T0505, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/BigKettle.mat | G | — | T0496, T0506, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/BigShelf.mat | G | — | T0496, T0507, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/BigShelf_Stock.mat | G | — | T0496, T0508, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Board.mat | G | — | T0496, T0509, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Box_V1.mat | G | — | T0496, T0510, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Box_V2.mat | G | — | T0496, T0511, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/CanOld.mat | G | — | T0496, T0512, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/CanOld_Damaged.mat | G | — | T0496, T0513, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Carpet.mat | G | — | T0496, T0514, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Case_Door.mat | G | — | T0496, T0515, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Case_Main.mat | G | — | T0496, T0515, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/ChairLeather.mat | G | — | T0496, T0516, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/ChairOffice.mat | G | — | T0496, T0517, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/ChairSchool.mat | G | — | T0496, T0518, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/ChairWhite.mat | G | — | T0496, T0519, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Chandelier.mat | G | — | T0496, T0520, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Crutches.mat | G | — | T0496, T0521, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Cupboard.mat | G | — | T0496, T0522, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/CupboardLight.mat | G | — | T0496, T0523, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/CupboardLight_Broken.mat | G | — | T0496, T0524, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Cupboard_Door.mat | G | — | T0496, T0522, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/CurtainsMedic.mat | G | — | T0496, T0525, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Decals.mat | G | — | T0496, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/DiningRoom_EnterFrame.mat | G | — | T0496, T0497, T0526, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/DiningRoom_EnterGlass.mat | G | — | T0496, T0497, T0526, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Door.mat | G | — | T0496, T0497, T0529, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/DoorD_Door.mat | G | — | T0496, T0497, T0527, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/DoorD_Frame.mat | G | — | T0496, T0497, T0527, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/DoorD_V2_Door.mat | G | — | T0496, T0497, T0528, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/DoorD_V2_Frame.mat | G | — | T0496, T0497, T0528, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/DoorD_V2_Window.mat | G | — | T0496, T0497, T0528, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/DoorPanels.mat | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Door_Frame.mat | G | — | T0496, T0497, T0529, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Door_Frame_V2.mat | G | — | T0496, T0497, T0530, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Door_Frame_V3.mat | G | — | T0496, T0497, T0531, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Door_V2.mat | G | — | T0496, T0497, T0530, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Door_V3.mat | G | — | T0496, T0497, T0531, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Elevator.mat | G | — | T0496, T0497, T0532, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Elevator_Door.mat | G | — | T0496, T0497, T0533, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/FilmProjector.mat | G | — | T0496, T0534, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Fridge_Case.mat | G | — | T0152, T0496, T0535, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Fridge_DoorD.mat | G | — | T0152, T0496, T0535, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Fridge_DoorH.mat | G | — | T0152, T0496, T0535, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/FrostedGlass.mat | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/GH_frame.mat | G | — | T0496, T0497, T0537, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/GH_glass.mat | G | — | T0496, T0497, T0537, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/GR_Frame.mat | G | — | T0496, T0497, T0536, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/GR_Glass.mat | G | — | T0496, T0497, T0536, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Hardware.mat | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Heater.mat | G | — | T0496, T0538, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Kettle.mat | G | — | T0496, T0539, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Keybord.mat | G | — | T0496, T0540, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/KitchenShelf.mat | G | — | T0496, T0541, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Lamp.mat | G | — | T0496, T0542, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/LampWall.mat | G | — | T0496, T0543, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/MainDoor.mat | G | — | T0496, T0497, T0544, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Map1stFloor.mat | G | — | T0496, T0545, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/MapFrame.mat | G | — | T0496, T0545, T0546, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/MapGroundFloor.mat | G | — | T0496, T0546, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Mattress.mat | G | — | T0496, T0547, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/MedRack.mat | G | — | T0496, T0548, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/MedRackDoor_L.mat | G | — | T0496, T0548, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/MedRackDoor_R.mat | G | — | T0496, T0548, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/MedRackDoor_V2.mat | G | — | T0496, T0549, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/MedRack_V2.mat | G | — | T0496, T0549, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/MirrorShelf_Case.mat | G | — | T0496, T0550, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/MirrorShelf_Door.mat | G | — | T0496, T0550, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/MorgueBox.mat | G | — | T0496, T0551, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/MorgueBox_Bed.mat | G | — | T0496, T0551, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/MorgueBox_Door.mat | G | — | T0496, T0551, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/MorgueTable.mat | G | — | T0483, T0496, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/MorgueWheelBed.mat | G | — | T0496, T0552, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Mug.mat | G | — | T0496, T0553, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/NeonLamp.mat | G | — | T0496, T0554, T0555, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/NeonLift.mat | G | — | T0484, T0496, T0556, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/PC_Monitor.mat | G | — | T0496, T0557, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/PaintedTimber.mat | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Paper.mat | GLM | — | T0191, T0496, T0558, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Pillar.mat | G | — | T0496, T0497, T0559, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Pillar_Marble.mat | G | — | T0496, T0497, T0559, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Pillow.mat | G | — | T0496, T0560, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Pipe.mat | G | — | T0496, T0561, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Plate.mat | G | — | T0496, T0562, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Plate_Broken.mat | G | — | T0496, T0563, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/PosterHuman.mat | G | — | T0496, T0564, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Pot.mat | G | — | T0496, T0565, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/ProjectorCloth.mat | G | — | T0496, T0566, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/SheetRack.mat | G | — | T0496, T0567, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/SheetRackCase.mat | G | — | T0496, T0567, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Shower.mat | G | — | T0496, T0499, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/SingleLight.mat | G | — | T0485, T0496, T0568, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Sink.mat | G | — | T0486, T0496, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Sink_V1.mat | G | — | T0154, T0496, T0569, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/SmallMetalicCase.mat | G | — | T0496, T0570, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/SofaChair.mat | G | — | T0496, T0572, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Sofa_Base.mat | G | — | T0487, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Sofa_Bottom.mat | G | — | T0487, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Sofa_Old.mat | G | — | T0496, T0571, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Sofa_Pattern.mat | G | — | T0487, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Sofa_Pillows.mat | G | — | T0487, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Sofa_Pilow.mat | G | — | T0496, T0571, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Statue.mat | G | — | T0488, T0496, T0573, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/SugeryChair_Pillow.mat | G | — | T0490, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/SurgeryBed_Construction.mat | G | — | T0489, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/SurgeryBed_Matres.mat | G | — | T0489, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/SurgeryBed_Spring.mat | G | — | T0489, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/SurgeryChair_Construction.mat | G | — | T0490, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/SurgeryLamp.mat | G | — | T0491, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/SurgeryTable.mat | G | — | T0496, T0574, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/SurgeryWheelBad.mat | G | — | T0496, T0575, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Suspension.mat | G | — | T0496, T0576, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Suspension_V2.mat | - | — | T0577 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/TV_Retro.mat | G | — | T0492, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/TableKitchen.mat | G | — | T0496, T0578, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/TableOffice.mat | G | — | T0496, T0579, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/TableSchool.mat | G | — | T0496, T0580, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/TableSmall.mat | G | — | T0496, T0581, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/TableWhite.mat | G | — | T0496, T0582, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/TableWhiteKitchen.mat | G | — | T0496, T0583, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Table_Bed.mat | G | — | T0496, T0584, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Tank.mat | G | — | T0496, T0585, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Tank_V2.mat | G | — | T0496, T0586, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Tap.mat | G | — | T0496, T0587, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Television.mat | G | — | T0496, T0588, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Tiled/Tiles/Tiles_1.mat | G | — | T0496, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Tiled/Tiles/Tiles_10.mat | G | — | T0496, T0497, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Tiled/Tiles/Tiles_11.mat | G | — | T0496, T0497, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Tiled/Tiles/Tiles_12.mat | G | — | T0496, T0497, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Tiled/Tiles/Tiles_13.mat | G | — | T0496, T0497, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Tiled/Tiles/Tiles_2.mat | G | — | T0496, T0497, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Tiled/Tiles/Tiles_3.mat | G | — | T0496, T0497, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Tiled/Tiles/Tiles_4.mat | G | — | T0496, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Tiled/Tiles/Tiles_5.mat | G | — | T0496, T0497, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Tiled/Tiles/Tiles_6.mat | G | — | T0496, T0497, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Tiled/Tiles/Tiles_7.mat | G | — | T0496, T0497, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Tiled/Tiles/Tiles_8.mat | G | — | T0496, T0497, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Tiled/Tiles/Tiles_9.mat | G | — | T0496, T0497, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Tiled/Walls/Wall_1.mat | G | — | T0496, T0497, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Tiled/Walls/Wall_2.mat | G | — | T0496, T0497, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Tiled/Walls/Wall_3.mat | G | — | T0496, T0497, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Tiled/Walls/Wall_4.mat | G | — | T0496, T0497, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Tiled/Walls/Wall_6.mat | G | — | T0496, T0497, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Tiled/Walls/Wall_7.mat | G | — | T0496, T0497, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Toilet.mat | G | — | T0496, T0589, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/ToiletDoor.mat | G | — | T0496, T0500, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/ToiletWall.mat | G | — | T0496, T0500, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/WheelChair.mat | G | — | T0496, T0590, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Window.mat | G | — | T0496, T0497, T0591, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/WindowHall.mat | G | — | T0496, T0497, T0592, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/WindowToilet.mat | G | — | T0496, T0497, T0593, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Window_Barrier.mat | G | — | T0493, T0496, T0594, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Window_DayRoom.mat | G | — | T0496, T0497, T0595, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/WoodFloor.mat | G | — | T0496, T0497, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Wood_facing.mat | G | — | T0496, T0497, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Wood_facingFrame 1.mat | G | — | T0496, T0497, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Materials/Wood_facingFrame.mat | G | — | T0496, T0497, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Architecture/EastRoomJointA.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Architecture/EastRoomJointB.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Architecture/EastStockStoreyJoint.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Architecture/EastStoreyCap.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Architecture/EastStoreyJoint.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Architecture/EastUpperGapCap.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Architecture/EastUpperJointA.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Architecture/EastUpperJointB.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Architecture/EastUpperReturn.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Architecture/FrontRoomJoint0.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Architecture/FrontRoomJoint1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Architecture/FrontRoomJoint2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Architecture/FrontRoomJoint3.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Architecture/FrontRoomJoint4.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Architecture/FrontRoomJoint5.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Architecture/FrontRoomJoint6.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Architecture/FrontStoreyJoint.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Architecture/OriginalCabin_InnerDoorsOpen.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Architecture/OriginalShaft_B2DoorOpen.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Bathroom_16.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Bathroom_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Bathroom_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Bathroom_facing_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Bathroom_facing_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/BedroomFacingRestored.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Bedroom_17.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Bedroom_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Bedroom_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Classroom_15.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Classroom_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Classroom_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/DayRoom_0.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/DayRoom_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/DayRoom_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/DayRoom_facing_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/DayRoom_facing_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/DiningRoom_7.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/DiningRoom_EnterFrame_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/DiningRoom_EnterFrame_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/DiningRoom_EnterGlass_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/DiningRoom_EnterGlass_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/DiningRoom_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/DiningRoom_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/DiningRoom_facing_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/DiningRoom_facing_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExamRoom_18.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExamRoom_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExamRoom_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExamRoom_facing_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExamRoom_facing_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Antlers_2_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Antlers_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Antlers_Wood_ExteriorFaces 1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Antlers_Wood_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Basement_Stairs_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Bathroom_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Bathroom_facing_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Bathroom_floor_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Bathroom_roof_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Bedroom_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Bedroom_facing_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Bedroom_floor_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Bedroom_roof_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Case_Door_L_ExteriorFaces 1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Case_Door_L_ExteriorFaces 10.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Case_Door_L_ExteriorFaces 11.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Case_Door_L_ExteriorFaces 12.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Case_Door_L_ExteriorFaces 13.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Case_Door_L_ExteriorFaces 14.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Case_Door_L_ExteriorFaces 2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Case_Door_L_ExteriorFaces 3.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Case_Door_L_ExteriorFaces 4.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Case_Door_L_ExteriorFaces 5.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Case_Door_L_ExteriorFaces 6.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Case_Door_L_ExteriorFaces 7.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Case_Door_L_ExteriorFaces 8.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Case_Door_L_ExteriorFaces 9.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Case_Door_L_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Case_Door_R_ExteriorFaces 1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Case_Door_R_ExteriorFaces 10.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Case_Door_R_ExteriorFaces 11.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Case_Door_R_ExteriorFaces 12.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Case_Door_R_ExteriorFaces 13.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Case_Door_R_ExteriorFaces 2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Case_Door_R_ExteriorFaces 3.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Case_Door_R_ExteriorFaces 4.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Case_Door_R_ExteriorFaces 5.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Case_Door_R_ExteriorFaces 6.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Case_Door_R_ExteriorFaces 7.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Case_Door_R_ExteriorFaces 8.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Case_Door_R_ExteriorFaces 9.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Case_Door_R_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Case_Main_ExteriorFaces 1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Case_Main_ExteriorFaces 10.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Case_Main_ExteriorFaces 11.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Case_Main_ExteriorFaces 12.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Case_Main_ExteriorFaces 2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Case_Main_ExteriorFaces 3.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Case_Main_ExteriorFaces 4.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Case_Main_ExteriorFaces 5.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Case_Main_ExteriorFaces 6.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Case_Main_ExteriorFaces 7.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Case_Main_ExteriorFaces 8.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Case_Main_ExteriorFaces 9.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Case_Main_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Classroom_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Classroom_floor_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Classroom_roof_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Construction_ExteriorFaces 1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Construction_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Cupboard_Door_2_ExteriorFaces 1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Cupboard_Door_2_ExteriorFaces 2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Cupboard_Door_2_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Cupboard_Door_3_ExteriorFaces 1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Cupboard_Door_3_ExteriorFaces 2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Cupboard_Door_3_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Cupboard_Door_4_ExteriorFaces 1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Cupboard_Door_4_ExteriorFaces 2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Cupboard_Door_4_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Cupboard_Door_ExteriorFaces 1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Cupboard_Door_ExteriorFaces 2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Cupboard_Door_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Cupboard_ExteriorFaces 1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Cupboard_ExteriorFaces 2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Cupboard_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/DayRoom_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/DayRoom_facing_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/DayRoom_floor_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/DayRoom_roof_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/DiningRoom_EnterFrame_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/DiningRoom_EnterGlass_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/DiningRoom_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/DiningRoom_WindowFrame_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/DiningRoom_facing_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/DiningRoom_floor_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/DiningRoom_roof_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Dome_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/DoorD_Frame_ExteriorFaces 1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/DoorD_Frame_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/DoorD_Left_ExteriorFaces 1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/DoorD_Left_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/DoorD_Right_ExteriorFaces 1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/DoorD_Right_ExteriorFaces 2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/DoorD_Right_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/DoorD_V2_Frame_ExteriorFaces 1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/DoorD_V2_Frame_ExteriorFaces 2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/DoorD_V2_Frame_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/DoorD_V2_Left_ExteriorFaces 1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/DoorD_V2_Left_ExteriorFaces 2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/DoorD_V2_Left_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/DoorD_V2_Right_ExteriorFaces 1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/DoorD_V2_Right_ExteriorFaces 2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/DoorD_V2_Right_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/DoorD_V2_Window2_ExteriorFaces 1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/DoorD_V2_Window2_ExteriorFaces 2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/DoorD_V2_Window2_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/DoorD_V2_Window_ExteriorFaces 1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/DoorD_V2_Window_ExteriorFaces 2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/DoorD_V2_Window_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Door_ExteriorFaces 1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Door_ExteriorFaces 10.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Door_ExteriorFaces 11.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Door_ExteriorFaces 12.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Door_ExteriorFaces 13.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Door_ExteriorFaces 14.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Door_ExteriorFaces 15.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Door_ExteriorFaces 16.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Door_ExteriorFaces 17.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Door_ExteriorFaces 18.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Door_ExteriorFaces 2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Door_ExteriorFaces 3.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Door_ExteriorFaces 4.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Door_ExteriorFaces 5.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Door_ExteriorFaces 6.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Door_ExteriorFaces 7.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Door_ExteriorFaces 8.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Door_ExteriorFaces 9.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Door_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Door_Frame_ExteriorFaces 1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Door_Frame_ExteriorFaces 10.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Door_Frame_ExteriorFaces 11.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Door_Frame_ExteriorFaces 12.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Door_Frame_ExteriorFaces 13.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Door_Frame_ExteriorFaces 14.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Door_Frame_ExteriorFaces 15.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Door_Frame_ExteriorFaces 16.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Door_Frame_ExteriorFaces 17.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Door_Frame_ExteriorFaces 18.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Door_Frame_ExteriorFaces 19.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Door_Frame_ExteriorFaces 2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Door_Frame_ExteriorFaces 3.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Door_Frame_ExteriorFaces 4.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Door_Frame_ExteriorFaces 5.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Door_Frame_ExteriorFaces 6.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Door_Frame_ExteriorFaces 7.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Door_Frame_ExteriorFaces 8.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Door_Frame_ExteriorFaces 9.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Door_Frame_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Elevator_Door_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/ExamRoom_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/ExamRoom_facing_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/ExamRoom_floor_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/ExamRoom_roof_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Fridge_Case_ExteriorFaces 1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Fridge_Case_ExteriorFaces 2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Fridge_Case_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Fridge_DoorD_ExteriorFaces 1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Fridge_DoorD_ExteriorFaces 2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Fridge_DoorD_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Fridge_DoorH_ExteriorFaces 1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Fridge_DoorH_ExteriorFaces 2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Fridge_DoorH_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Gatehouse_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Gatehouse_Glass_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Gatehouse_facing_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Gatehouse_floor_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Gatehouse_roof_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Gatehouse_woodFrame_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/GuardRoom_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/GuardRoom_WindowFrame_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/GuardRoom_WindowGlass_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/GuardRoom_facing_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/GuardRoom_floor_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/GuardRoom_roof_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/HallDownstair_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/HallDownstair_floor_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/HallDownstair_roof_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/HallUnderground_ExteriorFaces.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/HallUnderground_floor_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/HallUpstair_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/HallUpstair_floor_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/HallUpstair_roof_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/KitchenA_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/KitchenA_facing_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/KitchenA_floor_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/KitchenA_roof_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/KitchenStock_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/KitchenStock_facing_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/KitchenStock_floor_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/KitchenStock_roof_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Kitchen_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Kitchen_facing_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Kitchen_floor_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Kitchen_roof_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MachineRoom_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MachineRoom_facing_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MachineRoom_floor_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MachineRoom_roof_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MachineRoom_stairs_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MainDoor_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Map1stFloor_ExteriorFaces 1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Map1stFloor_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MapFrame_ExteriorFaces 1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MapFrame_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Matres_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MedRackDoor_L_ExteriorFaces 1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MedRackDoor_L_ExteriorFaces 2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MedRackDoor_L_ExteriorFaces 3.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MedRackDoor_L_ExteriorFaces 4.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MedRackDoor_L_ExteriorFaces 5.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MedRackDoor_L_ExteriorFaces 6.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MedRackDoor_L_ExteriorFaces 7.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MedRackDoor_L_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MedRackDoor_R_ExteriorFaces 1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MedRackDoor_R_ExteriorFaces 2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MedRackDoor_R_ExteriorFaces 3.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MedRackDoor_R_ExteriorFaces 4.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MedRackDoor_R_ExteriorFaces 5.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MedRackDoor_R_ExteriorFaces 6.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MedRackDoor_R_ExteriorFaces 7.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MedRackDoor_R_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MedRack_ExteriorFaces 1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MedRack_ExteriorFaces 2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MedRack_ExteriorFaces 3.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MedRack_ExteriorFaces 4.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MedRack_ExteriorFaces 5.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MedRack_ExteriorFaces 6.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MedRack_ExteriorFaces 7.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MedRack_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MirrorShelf_Case_ExteriorFaces 1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MirrorShelf_Case_ExteriorFaces 10.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MirrorShelf_Case_ExteriorFaces 11.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MirrorShelf_Case_ExteriorFaces 2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MirrorShelf_Case_ExteriorFaces 3.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MirrorShelf_Case_ExteriorFaces 4.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MirrorShelf_Case_ExteriorFaces 5.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MirrorShelf_Case_ExteriorFaces 6.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MirrorShelf_Case_ExteriorFaces 7.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MirrorShelf_Case_ExteriorFaces 8.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MirrorShelf_Case_ExteriorFaces 9.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MirrorShelf_Case_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MirrorShelf_DoorL_ExteriorFaces 1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MirrorShelf_DoorL_ExteriorFaces 10.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MirrorShelf_DoorL_ExteriorFaces 11.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MirrorShelf_DoorL_ExteriorFaces 2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MirrorShelf_DoorL_ExteriorFaces 3.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MirrorShelf_DoorL_ExteriorFaces 4.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MirrorShelf_DoorL_ExteriorFaces 5.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MirrorShelf_DoorL_ExteriorFaces 6.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MirrorShelf_DoorL_ExteriorFaces 7.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MirrorShelf_DoorL_ExteriorFaces 8.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MirrorShelf_DoorL_ExteriorFaces 9.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MirrorShelf_DoorL_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MirrorShelf_DoorR_ExteriorFaces 1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MirrorShelf_DoorR_ExteriorFaces 10.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MirrorShelf_DoorR_ExteriorFaces 11.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MirrorShelf_DoorR_ExteriorFaces 2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MirrorShelf_DoorR_ExteriorFaces 3.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MirrorShelf_DoorR_ExteriorFaces 4.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MirrorShelf_DoorR_ExteriorFaces 5.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MirrorShelf_DoorR_ExteriorFaces 6.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MirrorShelf_DoorR_ExteriorFaces 7.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MirrorShelf_DoorR_ExteriorFaces 8.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MirrorShelf_DoorR_ExteriorFaces 9.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MirrorShelf_DoorR_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MorgueBox_Door2_ExteriorFaces 1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MorgueBox_Door2_ExteriorFaces 2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MorgueBox_Door2_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MorgueBox_Door3_ExteriorFaces 1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MorgueBox_Door3_ExteriorFaces 2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MorgueBox_Door3_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MorgueBox_Door4_ExteriorFaces 1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MorgueBox_Door4_ExteriorFaces 2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MorgueBox_Door4_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MorgueBox_Door_ExteriorFaces 1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MorgueBox_Door_ExteriorFaces 2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MorgueBox_Door_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MorgueBox_ExteriorFaces 1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MorgueBox_ExteriorFaces 2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/MorgueBox_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Morgue_ExteriorFaces.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Morgue_facing_ExteriorFaces.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Morgue_floor_ExteriorFaces.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Morgue_roof_ExteriorFaces.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/OfficeA_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/OfficeA_facing_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/OfficeA_floor_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/OfficeA_roof_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Office_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Office_facing_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Office_floor_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Office_roof_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/OriginalShaft_B2DoorOpen_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Pillar_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Pillar_Marble_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Pillow_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Pillows_ExteriorFaces 1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Pillows_ExteriorFaces 2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Pillows_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/SeclusionRoomA_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/SeclusionRoomA_facing_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/SeclusionRoomB_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/SeclusionRoomB_facing_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/SeclusionRoom_floor_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/SeclusionRoom_roof_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/SheetRack_ExteriorFaces 1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/SheetRack_ExteriorFaces 2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/SheetRack_ExteriorFaces 3.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/SheetRack_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/SofaMain_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/SofaPillow_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Sofa_Bottom_ExteriorFaces 1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Sofa_Bottom_ExteriorFaces 2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Sofa_Bottom_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Sofa_ExteriorFaces 1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Sofa_ExteriorFaces 2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Sofa_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Spring_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Stair_Square_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Stair_facing_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Stairs_Left_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Stairs_Right_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Stock_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Stock_facingFrame_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Stock_facing_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Stock_floor_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Stock_roof_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Surgery_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Surgery_facing_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Surgery_floor_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Surgery_roof_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/ToiletDoor_ExteriorFaces 1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/ToiletDoor_ExteriorFaces 10.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/ToiletDoor_ExteriorFaces 11.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/ToiletDoor_ExteriorFaces 12.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/ToiletDoor_ExteriorFaces 13.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/ToiletDoor_ExteriorFaces 14.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/ToiletDoor_ExteriorFaces 2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/ToiletDoor_ExteriorFaces 3.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/ToiletDoor_ExteriorFaces 4.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/ToiletDoor_ExteriorFaces 5.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/ToiletDoor_ExteriorFaces 6.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/ToiletDoor_ExteriorFaces 7.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/ToiletDoor_ExteriorFaces 8.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/ToiletDoor_ExteriorFaces 9.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/ToiletDoor_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/ToiletWall_ExteriorFaces 1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/ToiletWall_ExteriorFaces 2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/ToiletWall_ExteriorFaces 3.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/ToiletWall_ExteriorFaces 4.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/ToiletWall_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/ToiletsA_floor_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/ToiletsA_roof_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/ToiletsManA_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/ToiletsManA_facing_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/ToiletsMan_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/ToiletsMan_facing_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/ToiletsWomanA_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/ToiletsWomanA_facing_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/ToiletsWoman_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/ToiletsWoman_facing_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Toilets_floor_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Toilets_roof_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Underground_roof_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/VisitRoom_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/VisitRoom_facing_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/VisitRoom_floor_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/VisitRoom_roof_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/WindowHall_ExteriorFaces 1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/WindowHall_ExteriorFaces 2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/WindowHall_ExteriorFaces 3.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/WindowHall_ExteriorFaces 4.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/WindowHall_ExteriorFaces 5.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/WindowHall_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/WindowToilet_ExteriorFaces 1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/WindowToilet_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_Barrier_ExteriorFaces 1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_Barrier_ExteriorFaces 2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_Barrier_ExteriorFaces 3.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_Barrier_ExteriorFaces 4.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_Barrier_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_DayRoom_ExteriorFaces 1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_DayRoom_ExteriorFaces 2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_DayRoom_ExteriorFaces 3.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_DayRoom_ExteriorFaces 4.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_DayRoom_ExteriorFaces 5.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_DayRoom_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_ExteriorFaces 1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_ExteriorFaces 10.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_ExteriorFaces 11.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_ExteriorFaces 12.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_ExteriorFaces 13.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_ExteriorFaces 14.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_ExteriorFaces 15.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_ExteriorFaces 16.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_ExteriorFaces 17.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_ExteriorFaces 18.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_ExteriorFaces 19.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_ExteriorFaces 2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_ExteriorFaces 20.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_ExteriorFaces 21.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_ExteriorFaces 22.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_ExteriorFaces 23.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_ExteriorFaces 24.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_ExteriorFaces 25.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_ExteriorFaces 26.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_ExteriorFaces 27.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_ExteriorFaces 28.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_ExteriorFaces 29.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_ExteriorFaces 3.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_ExteriorFaces 30.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_ExteriorFaces 31.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_ExteriorFaces 32.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_ExteriorFaces 33.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_ExteriorFaces 34.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_ExteriorFaces 35.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_ExteriorFaces 36.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_ExteriorFaces 37.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_ExteriorFaces 38.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_ExteriorFaces 39.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_ExteriorFaces 4.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_ExteriorFaces 40.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_ExteriorFaces 5.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_ExteriorFaces 6.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_ExteriorFaces 7.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_ExteriorFaces 8.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_ExteriorFaces 9.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/Window_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/WoodDownstair_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/WoodDownstair_corners_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/WoodDownstair_frame_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/WoodUpstair_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/WoodUpstair_corners_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ExteriorFaces/WoodUpstair_frame_ExteriorFaces.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Gatehouse_1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Gatehouse_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Gatehouse_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Gatehouse_facing_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Gatehouse_facing_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/GuardRoom_2.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/GuardRoom_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/GuardRoom_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/GuardRoom_facing_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/GuardRoom_facing_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/HallDownstair_5.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/HallDownstair_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/HallDownstair_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/HallUnderground_28.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/HallUnderground_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/HallUnderground_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/HallUpstair_19.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/HallUpstair_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/HallUpstair_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/KitchenA_8.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/KitchenA_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/KitchenA_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/KitchenA_facing_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/KitchenA_facing_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/KitchenStock_6.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/KitchenStock_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/KitchenStock_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/KitchenStock_facing_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/KitchenStock_facing_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Kitchen_20.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Kitchen_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Kitchen_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Kitchen_facing_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Kitchen_facing_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/MachineRoom_29.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/MachineRoom_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/MachineRoom_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/MachineRoom_facing_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/MachineRoom_facing_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Morgue_30.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Morgue_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Morgue_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Morgue_facing_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Morgue_facing_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/OfficeA_4.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/OfficeA_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/OfficeA_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/OfficeA_facing_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/OfficeA_facing_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Office_21.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Office_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Office_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Office_facing_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Office_facing_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/PowerRoomRamp.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/SeclusionRoomA_31.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/SeclusionRoomA_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/SeclusionRoomA_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/SeclusionRoomA_facing_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/SeclusionRoomA_facing_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/SeclusionRoomB_32.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/SeclusionRoomB_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/SeclusionRoomB_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/SeclusionRoomB_facing_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/SeclusionRoomB_facing_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ServiceStairCollision.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Stock_3.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Stock_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Stock_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Stock_facingFrame_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Stock_facingFrame_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Stock_facing_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Stock_facing_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Surgery_22.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Surgery_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Surgery_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Surgery_facing_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/Surgery_facing_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ToiletsManA_9.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ToiletsManA_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ToiletsManA_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ToiletsManA_facing_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ToiletsManA_facing_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ToiletsMan_23.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ToiletsMan_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ToiletsMan_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ToiletsMan_facing_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ToiletsMan_facing_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ToiletsWomanA_10.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ToiletsWomanA_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ToiletsWomanA_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ToiletsWomanA_facing_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ToiletsWomanA_facing_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ToiletsWoman_24.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ToiletsWoman_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ToiletsWoman_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ToiletsWoman_facing_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/ToiletsWoman_facing_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/VisitRoom_11.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/VisitRoom_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/VisitRoom_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/VisitRoom_facing_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/VisitRoom_facing_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/WoodDownstair_12.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/WoodDownstair_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/WoodDownstair_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/WoodDownstair_corners_13.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/WoodDownstair_corners_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/WoodDownstair_corners_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/WoodDownstair_frame_14.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/WoodDownstair_frame_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/WoodDownstair_frame_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/WoodUpstair_25.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/WoodUpstair_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/WoodUpstair_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/WoodUpstair_corners_26.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/WoodUpstair_corners_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/WoodUpstair_corners_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/WoodUpstair_frame_27.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/WoodUpstair_frame_Joined.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Meshes/WoodUpstair_frame_Sill.asset | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Antlers.fbx | - | — | T0494, T0496 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Antlers_2.fbx | - | — | T0495, T0496 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Asylum.fbx | G | — | T0496, T0497, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Bath.fbx | G | — | T0496, T0498, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Bathroom_Shower.fbx | G | — | T0496, T0499, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Bathroom_ToiletsWall.fbx | G | — | T0496, T0500, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Bed.fbx | G | — | T0496, T0501, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/BedFeather.fbx | G | — | T0496, T0502, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Bench.fbx | G | — | T0496, T0503, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/BigBoiler.fbx | G | — | T0496, T0504, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/BigHangs.fbx | G | — | T0496, T0505, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/BigKettle.fbx | G | — | T0496, T0506, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/BigShelf.fbx | G | — | T0496, T0507, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/BigShelf_Stock.fbx | G | — | T0496, T0508, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Board.fbx | G | — | T0496, T0509, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Box_V1.fbx | G | — | T0496, T0510, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Box_V2.fbx | G | — | T0496, T0511, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/CanOld.fbx | G | — | T0496, T0512, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/CanOld_Damaged.fbx | G | — | T0496, T0513, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Carpet.fbx | G | — | T0496, T0514, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/CaseMetallic.fbx | G | — | T0496, T0515, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/ChairLeather.fbx | G | — | T0496, T0516, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/ChairOffice.fbx | G | — | T0496, T0517, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/ChairSchool.fbx | G | — | T0496, T0518, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/ChairWhite.fbx | G | — | T0496, T0519, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Chandelier.fbx | G | — | T0496, T0520, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Crutches.fbx | G | — | T0496, T0521, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Cupboard.fbx | G | — | T0496, T0522, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/CupboardLight.fbx | G | — | T0496, T0523, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/CupboardLight_Broken.fbx | G | — | T0496, T0524, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/CurtainsMedic.fbx | G | — | T0496, T0525, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/DecalPillar.fbx | G | — | T0496, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Decals_1.fbx | G | — | T0496, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Decals_2.fbx | G | — | T0496, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Decals_3.fbx | G | — | T0496, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Decals_4.fbx | G | — | T0496, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/DiningRoom_EnterFrame.fbx | G | — | T0496, T0497, T0526, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/DoorD_V1.fbx | G | — | T0496, T0497, T0527, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/DoorD_V2.fbx | G | — | T0496, T0497, T0528, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Door_V1.fbx | G | — | T0496, T0497, T0529, T0530, T0531, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Elevator.fbx | - | — | T0496, T0497, T0532 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Elevator_Door.fbx | G | — | T0496, T0497, T0533, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/FilmProjector.fbx | G | — | T0496, T0534, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Fridge.fbx | G | — | T0152, T0496, T0535, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/GR_Glass.fbx | G | — | T0496, T0497, T0536, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/GateHouse_Window.fbx | G | — | T0496, T0497, T0537, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Heater.fbx | G | — | T0496, T0538, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Kettle.fbx | G | — | T0496, T0539, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Keyboard.fbx | G | — | T0496, T0540, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/KitchenShelf.fbx | G | — | T0496, T0541, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Lamp.fbx | G | — | T0496, T0542, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/LampWall.fbx | G | — | T0496, T0543, T0597, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/MainDoor.fbx | G | — | T0496, T0497, T0544, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Map1stFloor.fbx | G | — | T0496, T0545, T0546, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Mattress.fbx | G | — | T0496, T0547, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/MedRack.fbx | G | — | T0496, T0548, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/MedRack_V2.fbx | G | — | T0496, T0549, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/MirrorShelf.fbx | G | — | T0496, T0550, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/MorgueBox.fbx | G | — | T0496, T0551, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/MorgueTable.fbx | G | — | T0496, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/MorgueWheelBed.fbx | G | — | T0496, T0552, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Mug.fbx | G | — | T0496, T0553, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/NeonLamp.fbx | G | — | T0496, T0554, T0555, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/NeonLift.fbx | G | — | T0496, T0556, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/PC_Monitor.fbx | G | — | T0496, T0557, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Paper.fbx | GLM | — | T0191, T0496, T0558, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Pillar.fbx | G | — | T0496, T0497, T0559, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Pillow.fbx | G | — | T0496, T0560, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Pipe.fbx | G | — | T0496, T0561, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Plate.fbx | G | — | T0496, T0562, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Plate_Broken.fbx | G | — | T0496, T0563, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/PosterHuman.fbx | G | — | T0496, T0564, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Pot.fbx | G | — | T0496, T0565, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/ProjectorCloth.fbx | G | — | T0496, T0566, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/SheetRack.fbx | G | — | T0496, T0567, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/SingleLight.fbx | G | — | T0496, T0568, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Sink.fbx | G | — | T0496, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Sink_V1.fbx | G | — | T0154, T0496, T0569, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/SmallMetalicCase.fbx | G | — | T0496, T0570, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Sofa.fbx | G | — | T0496, T0597, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Sofa_Chair.fbx | G | — | T0496, T0572, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Sofa_Old.fbx | G | — | T0496, T0571, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Statue.fbx | G | — | T0496, T0573, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/SurgeryBed.fbx | G | — | T0496, T0597, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/SurgeryChair.fbx | G | — | T0496, T0597, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/SurgeryLamp.fbx | G | — | T0496, T0597, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/SurgeryTable.fbx | G | — | T0496, T0574, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/SurgeryWheelBad.fbx | G | — | T0496, T0575, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Suspension.fbx | G | — | T0496, T0576, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Suspension_V2.fbx | - | — | T0577 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/TV_Retro.fbx | G | — | T0496, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/TableKitchen.fbx | G | — | T0496, T0578, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/TableOffice.fbx | G | — | T0496, T0579, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/TableSchool.fbx | G | — | T0496, T0580, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/TableSmall.fbx | G | — | T0496, T0581, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/TableWhite.fbx | G | — | T0496, T0582, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/TableWhiteKitchen.fbx | G | — | T0496, T0583, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Table_Bed.fbx | G | — | T0496, T0584, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Tank.fbx | G | — | T0496, T0585, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Tank_V2.fbx | G | — | T0496, T0586, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Tap.fbx | G | — | T0496, T0587, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Television.fbx | G | — | T0496, T0588, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Toilet.fbx | G | — | T0496, T0589, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/WheelChair.fbx | G | — | T0496, T0590, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Window.fbx | G | — | T0496, T0497, T0591, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/WindowHall.fbx | G | — | T0496, T0497, T0592, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/WindowToilet.fbx | G | — | T0496, T0497, T0593, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Window_Barrier.fbx | G | — | T0496, T0594, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Models/Window_DayRoom.fbx | G | — | T0496, T0497, T0595, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Antlers.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Antlers_2.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Asylum.prefab | - | — | T0596 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Asylum_BaseConstruction.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Bath.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Bathroom_Shower.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Bathroom_ToiletsWall.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Bed.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/BedFeather.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Bench.prefab | G | — | T0597, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/BigBoiler.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/BigHangs.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/BigKettle.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/BigShelf.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/BigShelf_Stock.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Board.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Box_V1.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Box_V2.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/CanOld.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/CanOld_Damaged.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Carpet.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/CaseMetallic.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/ChairLeather.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/ChairOffice.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/ChairSchool.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/ChairWhite.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Chandelier.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Crutches.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Cupboard.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/CupboardLight.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/CupboardLight_Broken.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/CurtainsMedic.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/DiningRoom_EnterFrame.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/DoorD_V1.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/DoorD_V2.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Door_V1.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Door_V2.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Door_V3.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Elevator.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Elevator_Door.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/FilmProjector.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Fridge.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/GR_Glass.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/GateHouse_Window.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Heater.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Kettle.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Keyboard.prefab | G | — | T0597, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/KitchenShelf.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Lamp.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/LampWall.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/MainDoor.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Map1stFloor.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/MapGroundFloor.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Mattress.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/MedRack.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/MedRack_V2.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/MirrorShelf.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/MorgueBox.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/MorgueWheelBed.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Mug.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/NeonLamp 1.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/NeonLamp.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/NeonLift.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/PC_Monitor.prefab | G | — | T0597, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Paper.prefab | G | — | T0597, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Pillar.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Pillow.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Pipe.prefab | G | — | T0597, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Plate.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Plate_Broken.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/PosterHuman.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Pot.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/ProjectorCloth.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/SheetRack.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/SingleLight.prefab | G | — | T0597, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Sink_V1.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/SmallMetalicCase.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Sofa.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Sofa_Chair.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Statue.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/SurgeryTable.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/SurgeryWheelBad.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Suspension.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Suspension_V2.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/TableKitchen.prefab | G | — | T0597, T1016 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/TableOffice.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/TableSchool.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/TableSmall.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/TableWhite.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/TableWhiteKitchen.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Table_Bed.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Tank.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Tank_V2.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Tap.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Television.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Toilet.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/WheelChair.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Window.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/WindowHall.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/WindowToilet.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Window_Barrier.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Window_DayRoom.prefab | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show.unity | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/LightingData.asset | - | — | T0596 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-0_comp_dir.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-0_comp_light.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-10_comp_dir.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-10_comp_light.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-11_comp_dir.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-11_comp_light.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-12_comp_dir.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-12_comp_light.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-13_comp_dir.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-13_comp_light.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-14_comp_dir.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-14_comp_light.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-15_comp_dir.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-15_comp_light.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-16_comp_dir.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-16_comp_light.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-17_comp_dir.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-17_comp_light.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-18_comp_dir.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-18_comp_light.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-19_comp_dir.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-19_comp_light.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-1_comp_dir.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-1_comp_light.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-20_comp_dir.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-20_comp_light.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-21_comp_dir.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-21_comp_light.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-22_comp_dir.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-22_comp_light.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-23_comp_dir.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-23_comp_light.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-24_comp_dir.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-24_comp_light.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-25_comp_dir.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-25_comp_light.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-26_comp_dir.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-26_comp_light.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-27_comp_dir.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-27_comp_light.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-28_comp_dir.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-28_comp_light.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-29_comp_dir.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-29_comp_light.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-2_comp_dir.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-2_comp_light.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-3_comp_dir.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-3_comp_light.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-4_comp_dir.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-4_comp_light.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-5_comp_dir.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-5_comp_light.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-6_comp_dir.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-6_comp_light.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-7_comp_dir.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-7_comp_light.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-8_comp_dir.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-8_comp_light.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-9_comp_dir.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/Lightmap-9_comp_light.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/ReflectionProbe-0.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/ReflectionProbe-1.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/ReflectionProbe-10.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/ReflectionProbe-11.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/ReflectionProbe-12.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/ReflectionProbe-13.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/ReflectionProbe-14.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/ReflectionProbe-15.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/ReflectionProbe-16.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/ReflectionProbe-17.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/ReflectionProbe-18.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/ReflectionProbe-19.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/ReflectionProbe-2.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/ReflectionProbe-20.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/ReflectionProbe-21.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/ReflectionProbe-22.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/ReflectionProbe-23.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/ReflectionProbe-24.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/ReflectionProbe-25.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/ReflectionProbe-26.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/ReflectionProbe-27.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/ReflectionProbe-28.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/ReflectionProbe-29.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/ReflectionProbe-3.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/ReflectionProbe-30.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/ReflectionProbe-31.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/ReflectionProbe-32.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/ReflectionProbe-33.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/ReflectionProbe-34.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/ReflectionProbe-35.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/ReflectionProbe-36.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/ReflectionProbe-37.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/ReflectionProbe-38.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/ReflectionProbe-39.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/ReflectionProbe-4.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/ReflectionProbe-5.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/ReflectionProbe-6.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/ReflectionProbe-7.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/ReflectionProbe-8.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show/ReflectionProbe-9.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/ShowSettings.lighting | - | — | T0596 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show_Assets.unity | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show_Assets/LightingData.asset | - | — | T0597 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show_Assets/Lightmap-0_comp_dir.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show_Assets/Lightmap-0_comp_light.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show_Assets/Lightmap-0_comp_shadowmask.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show_Assets/Lightmap-1_comp_dir.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show_Assets/Lightmap-1_comp_light.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show_Assets/Lightmap-1_comp_shadowmask.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show_Assets/Lightmap-2_comp_dir.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show_Assets/Lightmap-2_comp_light.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show_Assets/Lightmap-2_comp_shadowmask.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show_Assets/Lightmap-3_comp_dir.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show_Assets/Lightmap-3_comp_light.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show_Assets/Lightmap-3_comp_shadowmask.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show_Assets/Lightmap-4_comp_dir.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show_Assets/Lightmap-4_comp_light.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show_Assets/Lightmap-4_comp_shadowmask.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show_Assets/Lightmap-5_comp_dir.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show_Assets/Lightmap-5_comp_light.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show_Assets/Lightmap-5_comp_shadowmask.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show_Assets/Lightmap-6_comp_dir.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show_Assets/Lightmap-6_comp_light.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show_Assets/Lightmap-6_comp_shadowmask.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show_Assets/Lightmap-7_comp_dir.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show_Assets/Lightmap-7_comp_light.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show_Assets/Lightmap-7_comp_shadowmask.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show_Assets/ReflectionProbe-0.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show_Assets/ReflectionProbe-1.exr | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Antlers_2_Albedo.png | G | — | T0321 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Antlers_2_MetallicSmoothness.png | G | — | T0321 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Antlers_2_Normal.png | G | — | T0321 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Antlers_Albedo.png | G | — | T0320 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Antlers_MetallicSmoothness.png | G | — | T0320 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Antlers_Normal.png | G | — | T0320 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Antlers_Wood_Albedo.png | G | — | T0322 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Antlers_Wood_MetallicSmoothness.png | G | — | T0322 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Antlers_Wood_Normal.png | G | — | T0322 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Bath_Albedo.png | G | — | T0323 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Bath_MetallicSmoothness.png | G | — | T0323 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Bath_Normal.png | G | — | T0323 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/BedFeather_Albedo.png | G | — | T0325 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/BedFeather_MetallicSmoothness.png | G | — | T0325 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/BedFeather_Normal.png | G | — | T0325 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Bed_Albedo.png | G | — | T0324 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Bed_MetallicSmoothness.png | G | — | T0324 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Bed_Normal.png | G | — | T0324 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Bench_Albedo.png | G | — | T0326 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Bench_MetallicSmoothness.png | G | — | T0326 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Bench_Normal.png | G | — | T0326 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/BigBoiler_Albedo.png | G | — | T0327 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/BigBoiler_MetallicSmoothness.png | G | — | T0327 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/BigBoiler_Normal.png | G | — | T0327 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/BigHangs_AlbedoTransparency.png | G | — | T0330 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/BigHangs_AlbedoTransparency_V2.png | G | — | T0328 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/BigHangs_MetallicSmoothness.png | G | — | T0328, T0329, T0330 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/BigHangs_Normal.png | G | — | T0328, T0329, T0330 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/BigHangs_V3_AlbedoTransparency.png | G | — | T0329 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/BigKettle_Albedo.png | G | — | T0331 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/BigKettle_MetallicSmoothness.png | G | — | T0331 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/BigKettle_Normal.png | G | — | T0331 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/BigShelf_Albedo.png | G | — | T0332 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/BigShelf_MetallicSmoothness.png | G | — | T0332 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/BigShelf_Normal.png | G | — | T0332 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/BigShelf_Stock_Albedo.png | G | — | T0333 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/BigShelf_Stock_MetallicSmoothness.png | G | — | T0333 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/BigShelf_Stock_Normal.png | G | — | T0333 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Board_Albedo.png | G | — | T0334 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Board_MetallicSmoothness.png | G | — | T0334 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Board_Normal.png | G | — | T0334 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Box_V1_Albedo.png | G | — | T0335 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Box_V1_MetallicSmoothness.png | G | — | T0335 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Box_V1_Normal.png | G | — | T0335 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Box_V2_Albedo.png | G | — | T0336 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Box_V2_MetallicSmoothness.png | G | — | T0336 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Box_V2_Normal.png | G | — | T0336 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/CanOld_Albedo.png | G | — | T0337 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/CanOld_Damaged_Albedo.png | G | — | T0338 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/CanOld_Damaged_MetallicSmoothness.png | G | — | T0338 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/CanOld_Damaged_Normal.png | G | — | T0338 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/CanOld_MetallicSmoothness.png | G | — | T0337 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/CanOld_Normal.png | G | — | T0337 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Carpet_Albedo.png | G | — | T0339 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Carpet_MetallicSmoothness.png | G | — | T0339 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Carpet_Normal.png | G | — | T0339 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Case_Door_Albedo.png | G | — | T0340 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Case_Door_MetallicSmoothness.png | G | — | T0340 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Case_Door_Normal.png | G | — | T0340 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Case_Main_Albedo.png | G | — | T0341 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Case_Main_MetallicSmoothness.png | G | — | T0341 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Case_Main_Normal.png | G | — | T0341 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/ChairLeather_Albedo.png | G | — | T0342 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/ChairLeather_MetallicSmoothness.png | G | — | T0342 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/ChairLeather_Normal.png | G | — | T0342 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/ChairOffice_Albedo.png | G | — | T0343 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/ChairOffice_MetallicSmoothness.png | G | — | T0343 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/ChairOffice_Normal.png | G | — | T0343 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/ChairSchool_Albedo.png | G | — | T0344 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/ChairSchool_MetallicSmoothness.png | G | — | T0344 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/ChairSchool_Normal.png | G | — | T0344 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/ChairWhite_Albedo.png | G | — | T0345 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/ChairWhite_MetallicSmoothness.png | G | — | T0345 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/ChairWhite_Normal.png | G | — | T0345 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Chandelier_Albedo.png | G | — | T0346 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Chandelier_Emission.png | G | — | T0346 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Chandelier_MetallicSmoothness.png | G | — | T0346 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Chandelier_Normal.png | G | — | T0346 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Crutches_Albedo.png | G | — | T0347 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Crutches_MetallicSmoothness.png | G | — | T0347 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Crutches_Normal.png | G | — | T0347 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/CupboardLight_Albedo.png | G | — | T0349 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/CupboardLight_Broken_Albedo.png | G | — | T0350 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/CupboardLight_Broken_MetallicSmoothness.png | G | — | T0350 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/CupboardLight_Broken_Normal.png | G | — | T0350 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/CupboardLight_MetallicSmoothness.png | G | — | T0349 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/CupboardLight_Normal.png | G | — | T0349 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Cupboard_Albedo.png | G | — | T0348 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Cupboard_Door_Albedo.png | G | — | T0351 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Cupboard_Door_MetallicSmoothness.png | G | — | T0351 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Cupboard_Door_Normal.png | G | — | T0351 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Cupboard_MetallicSmoothness.png | G | — | T0348 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Cupboard_Normal.png | G | — | T0348 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/CurtainsMedic_Albedo.png | G | — | T0352 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/CurtainsMedic_MetallicSmoothness.png | G | — | T0352 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/CurtainsMedic_Normal.png | G | — | T0352 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Decals.png | G | — | T0353 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/DiningRoom_EnterFrame_Albedo.png | G | — | T0354 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/DiningRoom_EnterFrame_MetallicSmoothness.png | G | — | T0354 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/DiningRoom_EnterFrame_Normal.png | G | — | T0354 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/DiningRoom_EnterGlass_Albedo.png | G | — | T0355 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/DiningRoom_EnterGlass_MetallicSmoothness.png | G | — | T0355 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/DiningRoom_EnterGlass_Normal.png | G | — | T0355 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Disturb.png | G | — | T0480 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/DoorD_V1_Door_Albedo.png | G | — | T0357 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/DoorD_V1_Door_MetallicSmoothness.png | G | — | T0357 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/DoorD_V1_Door_Normal.png | G | — | T0357 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/DoorD_V1_Frame_Albedo.png | G | — | T0358 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/DoorD_V1_Frame_MetallicSmoothness.png | G | — | T0358 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/DoorD_V1_Frame_Normal.png | G | — | T0358 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/DoorD_V2_Door_Albedo.png | G | — | T0359 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/DoorD_V2_Door_MetallicSmoothness.png | G | — | T0359 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/DoorD_V2_Door_Normal.png | G | — | T0359 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/DoorD_V2_Frame_Albedo.png | G | — | T0360 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/DoorD_V2_Frame_MetallicSmoothness.png | G | — | T0360 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/DoorD_V2_Frame_Normal.png | G | — | T0360 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/DoorD_V2_Window_Albedo.png | G | — | T0361 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/DoorD_V2_Window_MetallicSmoothness.png | G | — | T0361 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/DoorD_V2_Window_Normal.png | G | — | T0361 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Door_V1_Door_Albedo.png | G | — | T0356 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Door_V1_Door_Door_Normal.png | G | — | T0356 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Door_V1_Door_MetallicSmoothness.png | G | — | T0356 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Door_V1_Frame_Door_Albedo.png | G | — | T0362 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Door_V1_Frame_Door_MetallicSmoothness.png | G | — | T0362 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Door_V1_Frame_Door_Normal.png | G | — | T0362 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Door_V2_Door_Albedo.png | G | — | T0365 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Door_V2_Door_MetallicSmoothness.png | G | — | T0365 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Door_V2_Door_Normal.png | G | — | T0365 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Door_V2_Frame_Albedo.png | G | — | T0363 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Door_V2_Frame_MetallicSmoothness.png | G | — | T0363 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Door_V2_Frame_Normal.png | G | — | T0363 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Door_V3_Door_Albedo.png | G | — | T0366 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Door_V3_Door_MetallicSmoothness.png | G | — | T0366 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Door_V3_Door_Normal.png | G | — | T0366 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Door_V3_Frame_Albedo.png | G | — | T0364 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Door_V3_Frame_MetallicSmoothness.png | G | — | T0364 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Door_V3_Frame_Normal.png | G | — | T0364 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Elevator_Albedo.png | G | — | T0367 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Elevator_Door_Albedo.png | G | — | T0368 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Elevator_Door_MetallicSmoothness.png | G | — | T0368 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Elevator_Door_Normal.png | G | — | T0368 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Elevator_MetallicSmoothness.png | G | — | T0367 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Elevator_Normal.png | G | — | T0367 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/FilmProjector_Albedo.png | G | — | T0369 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/FilmProjector_MetallicSmoothness.png | G | — | T0369 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/FilmProjector_Normal.png | G | — | T0369 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/FloorWood.png | G | — | T0479 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/FloorWood_height.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/FloorWood_normal.png | G | — | T0479 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/FloorWood_occlusion.png | G | — | T0479 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Fridge_Case_Albedo.png | G | — | T0370 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Fridge_Case_Emission.png | G | — | T0370 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Fridge_Case_MetallicSmoothness.png | G | — | T0370 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Fridge_Case_Normal.png | G | — | T0370 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Fridge_DoorD_Albedo.png | G | — | T0371 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Fridge_DoorD_MetallicSmoothness.png | G | — | T0371 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Fridge_DoorD_Normal.png | G | — | T0371 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Fridge_DoorH_Albedo.png | G | — | T0372 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Fridge_DoorH_MetallicSmoothness.png | G | — | T0372 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Fridge_DoorH_Normal.png | G | — | T0372 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/GR_Frame_Albedo.png | G | — | T0375 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/GR_Frame_MetallicSmoothness.png | G | — | T0375 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/GR_Frame_Normal.png | G | — | T0375 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/GR_Glass_AlbedoTransparency.png | G | — | T0376 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/GR_Glass_MetallicSmoothness.png | G | — | T0376 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/GR_Glass_Normal.png | G | — | T0376 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/GateHouse_GH_frame_Albedo.png | G | — | T0373 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/GateHouse_GH_frame_MetallicSmoothness.png | G | — | T0373 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/GateHouse_GH_frame_Normal.png | G | — | T0373 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/GateHouse_GH_glass_AlbedoTransparency.png | G | — | T0374 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/GateHouse_GH_glass_MetallicSmoothness.png | G | — | T0374 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/GateHouse_GH_glass_Normal.png | G | — | T0374 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Heater_Albedo.png | G | — | T0377 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Heater_MetallicSmoothness.png | G | — | T0377 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Heater_Normal.png | G | — | T0377 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Kettle_Albedo.png | G | — | T0378 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Kettle_MetallicSmoothness.png | G | — | T0378 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Kettle_Normal.png | G | — | T0378 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Keybord.png | G | — | T0379 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Keybord_normal.png | G | — | T0379 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/KitchenShelf_Albedo.png | G | — | T0380 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/KitchenShelf_MetallicSmoothness.png | G | — | T0380 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/KitchenShelf_Normal.png | G | — | T0380 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/LampWall_Albedoň.png | G | — | T0382 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/LampWall_Emission.png | G | — | T0382 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/LampWall_MetallicSmoothness.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/LampWall_Normal.png | G | — | T0382 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Lamp_Albedo.png | G | — | T0381 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Lamp_Emission.png | G | — | T0381 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Lamp_MetallicSmoothness.png | G | — | T0381 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Lamp_Normal.png | G | — | T0381 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/MainDoor_Albedo.png | G | — | T0383 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/MainDoor_MetallicSmoothness.png | G | — | T0383 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/MainDoor_Normal.png | G | — | T0383 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Map1stFloor_Albedo.png | G | — | T0384 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Map1stFloor_MetallicSmoothness.png | G | — | T0384 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Map1stFloor_Normal.png | G | — | T0384 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/MapFrame_Albedo.png | G | — | T0385 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/MapFrame_MetallicSmoothness.png | G | — | T0385 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/MapFrame_Normal.png | G | — | T0385 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/MapGround_Albedo.png | G | — | T0386 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/MapGround_MetallicSmoothness.png | G | — | T0386 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/MapGround_Normal.png | G | — | T0386 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Mattress_Albedo.png | G | — | T0387 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Mattress_MetallicSmoothness.png | G | — | T0387 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Mattress_Normal.png | G | — | T0387 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/MedRackDoor_L_Albedo.png | G | — | T0389 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/MedRackDoor_L_MetallicSmoothness.png | G | — | T0389 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/MedRackDoor_L_Normal.png | G | — | T0389 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/MedRackDoor_R_Albedo.png | G | — | T0390 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/MedRackDoor_R_MetallicSmoothness.png | G | — | T0390 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/MedRackDoor_R_Normal.png | G | — | T0390 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/MedRack_Albedo.png | G | — | T0388 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/MedRack_MetallicSmoothness.png | G | — | T0388 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/MedRack_Normal.png | G | — | T0388 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/MedRack_V2_Albedo.png | G | — | T0392 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/MedRack_V2_Door_Albedo.png | G | — | T0391 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/MedRack_V2_Door_MetallicSmoothness.png | G | — | T0391 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/MedRack_V2_Door_Normal.png | G | — | T0391 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/MedRack_V2_MetallicSmoothness.png | G | — | T0392 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/MedRack_V2_Normal.png | G | — | T0392 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/MirrorShelf_Case_Albedo.png | G | — | T0393 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/MirrorShelf_Case_MetallicSmoothness.png | G | — | T0393 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/MirrorShelf_Case_Normal.png | G | — | T0393 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/MirrorShelf_Door_Albedo.png | G | — | T0394 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/MirrorShelf_Door_MetallicSmoothness.png | G | — | T0394 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/MirrorShelf_Door_Normal.png | G | — | T0394 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/MorgueBox_Albedo.png | G | — | T0395 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/MorgueBox_Bed_Albedo.png | G | — | T0396 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/MorgueBox_Bed_MetallicSmoothness.png | G | — | T0396 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/MorgueBox_Bed_Normal.png | G | — | T0396 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/MorgueBox_Door_Albedo.png | G | — | T0397 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/MorgueBox_Door_MetallicSmoothness.png | G | — | T0397 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/MorgueBox_Door_Normal.png | G | — | T0397 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/MorgueBox_MetallicSmoothness.png | G | — | T0395 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/MorgueBox_Normal.png | G | — | T0395 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/MorgueTable_Albedo.png | G | — | T0398 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/MorgueTable_MetallicSmoothness.png | G | — | T0398 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/MorgueTable_Normal.png | G | — | T0398 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/MorgueWheelBed_Albedo.png | G | — | T0399 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/MorgueWheelBed_MetallicSmoothness.png | G | — | T0399 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/MorgueWheelBed_Normal.png | G | — | T0399 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Mug_Albedo.png | G | — | T0400 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Mug_MetallicSmoothness.png | G | — | T0400 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Mug_Normal.png | G | — | T0400 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/NeonLamp_Albedo.png | G | — | T0401 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/NeonLamp_Emission.png | G | — | T0401 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/NeonLamp_MetallicSmoothness.png | G | — | T0401 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/NeonLamp_Normal.png | G | — | T0401 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/NeonLift_Albedo.png | G | — | T0402 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/NeonLift_Emission.png | G | — | T0402 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/NeonLift_MetallicSmoothness.png | G | — | T0402 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/NeonLift_Normal.png | G | — | T0402 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/PC_Monitor_Albedo.png | G | — | T0403 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/PC_Monitor_MetallicSmoothness.png | G | — | T0403 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/PC_Monitor_Normal.png | G | — | T0403 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Paper_Albedo.png | GLM | — | T0404 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Paper_MetallicSmoothness.png | GLM | — | T0404 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Paper_Normal.png | GLM | — | T0404 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Pillar_Marble_Albedo.png | G | — | T0406 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Pillar_Marble_MetallicSmoothness.png | G | — | T0406 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Pillar_Marble_Normal.png | G | — | T0406 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Pillow_Albedo.png | G | — | T0407 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Pillow_MetallicSmoothness.png | G | — | T0407 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Pillow_Normal.png | G | — | T0407 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Pipe_Albedo.png | G | — | T0408 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Pipe_MetallicSmoothness.png | G | — | T0408 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Pipe_Normal.png | G | — | T0408 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Plate_Albedo.png | G | — | T0409 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Plate_Broken_Albedo.png | G | — | T0410 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Plate_Broken_MetallicSmoothness.png | G | — | T0410 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Plate_Broken_Normal.png | G | — | T0410 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Plate_MetallicSmoothness.png | G | — | T0409 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Plate_Normal.png | G | — | T0409 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/PosterHuman_Albedo.png | G | — | T0411 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/PosterHuman_MetallicSmoothness.png | G | — | T0411 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/PosterHuman_Normal.png | G | — | T0411 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Pot_Albedo.png | G | — | T0412 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Pot_MetallicSmoothness.png | G | — | T0412 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Pot_Normal.png | G | — | T0412 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/ProjectorCloth_Albedo.png | G | — | T0413 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/ProjectorCloth_MetallicSmoothness.png | G | — | T0413 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/ProjectorCloth_Normal.png | G | — | T0413 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/SheetRackCase_Albedo.png | G | — | T0415 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/SheetRackCase_MetallicSmoothness.png | G | — | T0415 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/SheetRackCase_Normal.png | G | — | T0415 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/SheetRack_Albedo.png | G | — | T0414 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/SheetRack_MetallicSmoothness.png | G | — | T0414 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/SheetRack_Normal.png | G | — | T0414 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Shower_Albedo.png | G | — | T0416 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Shower_MetallicSmoothness.png | G | — | T0416 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Shower_Normal.png | G | — | T0416 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/SingleLight_Albedo.png | G | — | T0417 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/SingleLight_Emission.png | G | — | T0417 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/SingleLight_MetallicSmoothness.png | G | — | T0417 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/SingleLight_Normal.png | G | — | T0417 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Sink_Sink_AlbedoTransparency.png | G | — | T0418 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Sink_Sink_MetallicSmoothness.png | G | — | T0418 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Sink_Sink_Normal.png | G | — | T0418 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Sink_V1_Albedo.png | G | — | T0419 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Sink_V1_MetallicSmoothness.png | G | — | T0419 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Sink_V1_Normal.png | G | — | T0419 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/SmallMetalicCase_Albedo.png | G | — | T0420 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/SmallMetalicCase_MetallicSmoothness.png | G | — | T0420 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/SmallMetalicCase_Normal.png | G | — | T0420 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/SofaChair_Albedo.png | G | — | T0421 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/SofaChair_MetallicSmoothness.png | G | — | T0421 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/SofaChair_Normal.png | G | — | T0421 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Sofa_Albedo.png | G | — | T0424 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Sofa_MetallicSmoothness.png | G | — | T0424 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Sofa_Normal.png | G | — | T0424 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Sofa_Pillows_AlbedoTransparency.png | G | — | T0426 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Sofa_Pillows_MetallicSmoothness.png | G | — | T0426 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Sofa_Pillows_Normal.png | G | — | T0426 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Sofa_Pilow_Albedo.png | G | — | T0427 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Sofa_Pilow_MetallicSmoothness.png | G | — | T0427 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Sofa_Pilow_Normal.png | G | — | T0427 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Sofa_Sofa_Base_AlbedoTransparency.png | G | — | T0422 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Sofa_Sofa_Base_MetallicSmoothness.png | G | — | T0422 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Sofa_Sofa_Base_Normal.png | G | — | T0422 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Sofa_Sofa_Bottom_AlbedoTransparency.png | G | — | T0423 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Sofa_Sofa_Bottom_MetallicSmoothness.png | G | — | T0423 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Sofa_Sofa_Bottom_Normal.png | G | — | T0423 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Sofa_Sofa_Patern_AlbedoTransparency.png | G | — | T0425 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Sofa_Sofa_Patern_MetallicSmoothness.png | G | — | T0425 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Sofa_Sofa_Patern_Normal.png | G | — | T0425 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Statue_Albedo.png | G | — | T0428 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Statue_MetallicSmoothness.png | G | — | T0428 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Statue_Normal.png | G | — | T0428 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/SurgeryBed_Construction_Albedo.png | G | — | T0430 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/SurgeryBed_Construction_MetallicSmoothness.png | G | — | T0430 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/SurgeryBed_Construction_Normal.png | G | — | T0430 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/SurgeryBed_Matres_Albedo.png | G | — | T0431 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/SurgeryBed_Matres_MetallicSmoothness.png | G | — | T0431 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/SurgeryBed_Matres_Normal.png | G | — | T0431 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/SurgeryBed_Spring_Albedo.png | G | — | T0432 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/SurgeryBed_Spring_MetallicSmoothness.png | G | — | T0432 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/SurgeryBed_Spring_Normal.png | G | — | T0432 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/SurgeryChair_Construction_Albedo.png | G | — | T0433 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/SurgeryChair_Construction_MetallicSmoothness.png | G | — | T0433 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/SurgeryChair_Construction_Normal.png | G | — | T0433 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/SurgeryChair_Pillow_Albedo.png | G | — | T0429 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/SurgeryChair_Pillow_MetallicSmoothness.png | G | — | T0429 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/SurgeryChair_Pillow_Normal.png | G | — | T0429 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/SurgeryLamp_Emission.png | G | — | T0434 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/SurgeryLamp_MetallicSmoothness.png | G | — | T0434 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/SurgeryLamp_Normal.png | G | — | T0434 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/SurgeryLamp__Albedo.png | G | — | T0434 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/SurgeryTable_Albedo.png | G | — | T0435 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/SurgeryTable_MetallicSmoothness.png | G | — | T0435 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/SurgeryTable_Normal.png | G | — | T0435 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/SurgeryWheelBad_Albedo.png | G | — | T0436 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/SurgeryWheelBad_MetallicSmoothness.png | G | — | T0436 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/SurgeryWheelBad_Normal.png | G | — | T0436 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Suspension_Albedo.png | G | — | T0437 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Suspension_MetallicSmoothness.png | G | — | T0437 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Suspension_Normal.png | G | — | T0437 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Suspension_V2_Albedo.png | - | — | T0438 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Suspension_V2_MetallicSmoothness.png | - | — | T0438 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Suspension_V2_Normal.png | - | — | T0438 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/TV_Retro_Albedo.png | G | — | T0439 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/TV_Retro_MetallicSmoothness.png | G | — | T0439 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/TV_Retro_Normal.png | G | — | T0439 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/TableKitchen_Albedo.png | G | — | T0440 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/TableKitchen_MetallicSmoothness.png | G | — | T0440 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/TableKitchen_Normal.png | G | — | T0440 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/TableOfficeNormal.png | G | — | T0441 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/TableOffice_Albedo.png | G | — | T0441 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/TableOffice_MetallicSmoothness.png | G | — | T0441 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/TableSchool_Albedo.png | G | — | T0442 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/TableSchool_MetallicSmoothness.png | G | — | T0442 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/TableSchool_Normal.png | G | — | T0442 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/TableSmall_Albedo.png | G | — | T0443 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/TableSmall_MetallicSmoothness.png | G | — | T0443 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/TableSmall_Normal.png | G | — | T0443 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/TableWhiteKitchen_Albedo.png | G | — | T0445 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/TableWhiteKitchen_MetallicSmoothness.png | G | — | T0445 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/TableWhiteKitchen_Normal.png | G | — | T0445 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/TableWhite_Albedo.png | G | — | T0444 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/TableWhite_MetallicSmoothness.png | G | — | T0444 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/TableWhite_Normal.png | G | — | T0444 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Table_Bed_Albedo.png | G | — | T0446 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Table_Bed_MetallicSmoothness.png | G | — | T0446 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Table_Bed_Normal.png | G | — | T0446 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tank_Albedo.png | G | — | T0447 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tank_MetallicSmoothness.png | G | — | T0447 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tank_Normal.png | G | — | T0447 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tank_V2_Albedo.png | G | — | T0448 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tank_V2_MetallicSmoothness.png | G | — | T0448 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tank_V2_Normal.png | G | — | T0448 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tap_Albedo.png | G | — | T0449 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tap_MetallicSmoothness.png | G | — | T0449 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tap_Normal.png | G | — | T0449 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Television_Albedo.png | G | — | T0450 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Television_MetallicSmoothness.png | G | — | T0450 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Television_Normal.png | G | — | T0450 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Tiles/Tiles_10_Albedo.png | G | — | T0452, T0669 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Tiles/Tiles_10_MetallicSmoothness.png | G | — | T0452, T0669 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Tiles/Tiles_10_Normal.png | G | — | T0452, T0669 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Tiles/Tiles_11_Albedo.png | G | — | T0453 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Tiles/Tiles_11_MetallicSmoothness.png | G | — | T0453 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Tiles/Tiles_11_Normal.png | G | — | T0453 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Tiles/Tiles_12_Albedo.png | G | — | T0454 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Tiles/Tiles_12_MetallicSmoothness.png | G | — | T0454 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Tiles/Tiles_12_Normal.png | G | — | T0454 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Tiles/Tiles_13_Albedo.png | G | — | T0455 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Tiles/Tiles_13_MetallicSmoothness.png | G | — | T0455 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Tiles/Tiles_13_Normal.png | G | — | T0455 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Tiles/Tiles_1_Albedo.png | G | — | T0451 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Tiles/Tiles_1_MetallicSmoothness.png | G | — | T0451 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Tiles/Tiles_1_Normal.png | G | — | T0451 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Tiles/Tiles_2_Albedo.png | G | — | T0456 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Tiles/Tiles_2_MetallicSmoothness.png | G | — | T0456 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Tiles/Tiles_2_Normal.png | G | — | T0456 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Tiles/Tiles_3_Albedo.png | G | — | T0457 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Tiles/Tiles_3_MetallicSmoothness.png | G | — | T0457 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Tiles/Tiles_3_Normal.png | G | — | T0457 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Tiles/Tiles_4_Albedo.png | G | — | T0458 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Tiles/Tiles_4_MetallicSmoothness.png | G | — | T0458 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Tiles/Tiles_4_Normal.png | G | — | T0458 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Tiles/Tiles_5_Albedo.png | G | — | T0459 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Tiles/Tiles_5_MetallicSmoothness.png | G | — | T0459 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Tiles/Tiles_5_Normal.png | G | — | T0459 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Tiles/Tiles_6_Albedo.png | G | — | T0460 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Tiles/Tiles_6_MetallicSmoothness.png | G | — | T0460 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Tiles/Tiles_6_Normal.png | G | — | T0460 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Tiles/Tiles_7_Albedo.png | G | — | T0461 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Tiles/Tiles_7_MetallicSmoothness.png | G | — | T0461 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Tiles/Tiles_7_Normal.png | G | — | T0461 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Tiles/Tiles_8_Albedo.png | G | — | T0462 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Tiles/Tiles_8_MetallicSmoothness.png | G | — | T0462 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Tiles/Tiles_8_Normal.png | G | — | T0462 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Tiles/Tiles_9_Albedo.png | G | — | T0463 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Tiles/Tiles_9_MetallicSmoothness.png | G | — | T0463 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Tiles/Tiles_9_Normal.png | G | — | T0463 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Walls/Wall_1_Albedo.png | G | — | T0464 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Walls/Wall_1_MetallicSmoothness.png | G | — | T0464 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Walls/Wall_1_Normal.png | G | — | T0464 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Walls/Wall_2_Albedo.png | G | — | T0465 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Walls/Wall_2_MetallicSmoothness.png | G | — | T0465 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Walls/Wall_2_Normal.png | G | — | T0465 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Walls/Wall_3_Albedo.png | G | — | T0466 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Walls/Wall_3_MetallicSmoothness.png | G | — | T0466 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Walls/Wall_3_Normal.png | G | — | T0466 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Walls/Wall_4_Albedo.png | G | — | T0467, T0670 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Walls/Wall_4_MetallicSmoothness.png | G | — | T0467, T0670 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Walls/Wall_4_Normal.png | G | — | T0467, T0670 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Walls/Wall_5_Albedo.png | G | — | T0405 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Walls/Wall_5_MetallicSmoothness.png | G | — | T0405 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Walls/Wall_5_Normal.png | G | — | T0405 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Walls/Wall_6_Albedo.png | G | — | T0468, T0469 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Walls/Wall_6_MetallicSmoothness.png | G | — | T0468, T0469 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiled/Walls/Wall_6_Normal.png | G | — | T0468, T0469 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Tiles_Pattern.png | - | — | — | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/ToiletDoor_Albedo.png | G | — | T0471 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/ToiletDoor_MetallicSmoothness.png | G | — | T0471 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/ToiletDoor_Normal.png | G | — | T0471 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/ToiletWall_Albedo.png | G | — | T0472 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/ToiletWall_MetallicSmoothness.png | G | — | T0472 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/ToiletWall_Normal.png | G | — | T0472 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Toilet_Albedo.png | G | — | T0470 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Toilet_MetallicSmoothness.png | G | — | T0470 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Toilet_Normal.png | G | — | T0470 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Wall_Wood_2_diffuse.png | G | — | T0482 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Wall_Wood_2_height.png | G | — | T0482 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Wall_Wood_2_normal.png | G | — | T0482 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Wall_Wood_2_occlusion.png | G | — | T0482 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Wall_Wood_3_diffuse.png | G | — | T0481 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Wall_Wood_3_height.png | G | — | T0481 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Wall_Wood_3_normal.png | G | — | T0481 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Wall_Wood_3_occlusion.png | G | — | T0481 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Wall_Wood_difuse.png | G | — | T0480 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Wall_Wood_height.png | G | — | T0480 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Wall_Wood_normal.png | G | — | T0480 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Wall_Wood_occlusion.png | G | — | T0480 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/WheelChair_Albedo.png | G | — | T0473 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/WheelChair_MetallicSmoothness.png | G | — | T0473 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/WheelChair_Normal.png | G | — | T0473 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/WindowHall_Albedo.png | G | — | T0475 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/WindowHall_MetallicSmoothness.png | G | — | T0475 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/WindowHall_Normal.png | G | — | T0475 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/WindowToilet_Albedo.png | G | — | T0476 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/WindowToilet_MetallicSmoothness.png | G | — | T0476 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/WindowToilet_Normal.png | G | — | T0476 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Window_Albedo.png | G | — | T0474 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Window_Barrier_Albedo.png | G | — | T0477 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Window_Barrier_MetallicSmoothness.png | G | — | T0477 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Window_Barrier_Normal.png | G | — | T0477 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Window_DayRoom_Albedo.png | G | — | T0478 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Window_DayRoom_Normal.png | G | — | T0478 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Window_DayRoom_Window_MetallicSmoothness.png | G | — | T0478 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Window_MetallicSmoothness.png | G | — | T0474 | Git
Assets/FPS/Features/World/Content/AsylumFacility/Textures/Window_Normal.png | G | — | T0474 | Git
Assets/FPS/Features/World/Content/Barrels/Barrel_v1/Barrel_v1_LD1.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Barrels/Barrel_v1/Barrel_v1_LD2.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Barrels/Barrel_v1/Barrel_v1_LD3.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Barrels/Barrel_v1/Source/Barrel_v1.FBX | G | — | T0598, T0599, T0600 | Git
Assets/FPS/Features/World/Content/Barrels/Barrel_v1/Source/Barrel_v1.mat | G | — | T0598, T0599, T0600 | Git
Assets/FPS/Features/World/Content/Barrels/Barrel_v1/Source/Barrel_v1.tga | G | — | T0601 | Git
Assets/FPS/Features/World/Content/Barrels/Barrel_v2/Barrel_v2_quadro.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Barrels/Barrel_v2/Barrel_v2_single.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Barrels/Barrel_v2/Source/Barrel_v2.FBX | G | — | T0602, T0603, T0711 | Git
Assets/FPS/Features/World/Content/Barrels/Barrel_v2/Source/Barrel_v2.mat | G | — | T0602, T0603 | Git
Assets/FPS/Features/World/Content/Barrels/Barrel_v2/Source/Barrel_v2.tga | G | — | T0604, T0688 | Git
Assets/FPS/Features/World/Content/Barrels/Barrel_v3/Barrel_v3_quadro.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Barrels/Barrel_v3/Barrel_v3_single.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Barrels/Barrel_v3/Source/Barrel_v3.FBX | G | — | T0605, T0606 | Git
Assets/FPS/Features/World/Content/Barrels/Barrel_v3/Source/Barrel_v3.mat | G | — | T0605, T0606 | Git
Assets/FPS/Features/World/Content/Barrels/Barrel_v3/Source/Barrel_v3.tga | G | — | T0607 | Git
Assets/FPS/Features/World/Content/Boxes/Wooden_box_v1/Source/Wooden_box_v1.FBX | G | — | T0609, T0610, T0611, T0612 | Git
Assets/FPS/Features/World/Content/Boxes/Wooden_box_v1/Source/Wooden_box_v1.mat | G | — | T0609, T0610, T0611, T0612 | Git
Assets/FPS/Features/World/Content/Boxes/Wooden_box_v1/Source/Wooden_box_v1.tga | G | — | T0608 | Git
Assets/FPS/Features/World/Content/Boxes/Wooden_box_v1/Wooden_box_v1_LD1.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Boxes/Wooden_box_v1/Wooden_box_v1_LD1square.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Boxes/Wooden_box_v1/Wooden_box_v1_LD2.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Boxes/Wooden_box_v1/Wooden_box_v1_LD2square.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v1/Hangar_v1_full.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v1/Hangar_v1_half.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v1/Source/Hangar_v1.FBX | G | — | T0613, T0614 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v1/Source/Hangar_v1.mat | G | — | T0613, T0614 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v1/Source/Hangar_v1.tga | G | — | T0615 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Collision/Hangar_v2_1_Collision.asset | G | — | T0617 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Collision/Hangar_v2_2_Collision.asset | G | — | T0618 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Collision/Hangar_v2_6_Collision.asset | G | — | T0622 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Collision/Hangar_v2_6_d38c6eb5_4300000.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Collision/Hangar_v2_6_d38c6eb5_4300000_ac99359f_4300000.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Collision/Hangar_v2_6_door1_Collision.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Collision/Hangar_v2_6_gate1_Collision.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Collision/Hangar_v2_6_gate2_Collision.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Collision/Hangar_v2_6_inside_Collision.asset | G | — | T0622 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Collision/Hangar_v2_6_supports_Collision.asset | G | — | T0622 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Collision/Hangar_v2_7_Collision.asset | G | — | T0623 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Collision/Hangar_v2_7_e5c35000_4300000.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Collision/Hangar_v2_7_e5c35000_4300000_13fe00c7_4300000.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Collision/Hangar_v2_7_inside_Collision.asset | G | — | T0623 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Collision/Hangar_v2_7_supports_Collision.asset | G | — | T0623 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Collision/Hangar_v2_basic_Collision.asset | G | — | T0616 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Collision/Hangar_v2_outbuilding1_Collision.asset | G | — | T0626 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Collision/Hangar_v2_outbuilding3_Collision.asset | G | — | T0628 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Collision/Hangar_v2_outbuilding_Collision.asset | G | — | T0616 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Hangar_v2.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Hangar_v2_1.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Hangar_v2_2.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Hangar_v2_3.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Hangar_v2_4.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Hangar_v2_5.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Hangar_v2_6.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Hangar_v2_7.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Hangar_v2_basic.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Hangar_v2_outbuilding.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Hangar_v2_outbuilding1.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Hangar_v2_outbuilding2.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Hangar_v2_outbuilding3.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Source/Hangar_v2.FBX | G | — | T0616, T0624, T0625 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Source/Hangar_v2.mat | G | — | T0616, T0617, T0618, T0619, T0620, T0621, T0622, T0623, T0624, T0625, T0626, T0627, T0628 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Source/Hangar_v2.tga | G | — | T0629 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Source/Hangar_v2_1.FBX | G | — | T0617 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Source/Hangar_v2_2.FBX | G | — | T0618 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Source/Hangar_v2_3.FBX | - | — | T0619 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Source/Hangar_v2_4.FBX | - | — | T0620 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Source/Hangar_v2_5.FBX | - | — | T0621 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Source/Hangar_v2_6.FBX | G | — | T0622, T1016 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Source/Hangar_v2_7.FBX | G | — | T0623 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Source/Hangar_v2_outbuildings.FBX | G | — | T0626, T0627, T0628 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v3/Collision/Hangar_v3_basic_165b285d_4300006.asset | G | — | T0630, T1016 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v3/Collision/Hangar_v3_basic_165b285d_4300006_99f3dda9_4300000.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v3/Collision/Hangar_v3_basic_165b285d_4300006_99f3dda9_4300000_f75ba147_4300000.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v3/Collision/Hangar_v3_outbuilding_1_165b285d_4300008.asset | G | — | T0630, T1016 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v3/Collision/Hangar_v3_outbuilding_1_165b285d_4300008_30accd17_4300000.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v3/Collision/Hangar_v3_outbuilding_1_165b285d_4300008_30accd17_4300000_b86697b3_4300000.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v3/Collision/Hangar_v3_outbuilding_2_165b285d_4300010.asset | G | — | T0630, T0633, T1016 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v3/Collision/Hangar_v3_outbuilding_2_165b285d_4300010_cd13d527_4300000.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v3/Collision/Hangar_v3_outbuilding_2_165b285d_4300010_cd13d527_4300000_0718909d_4300000.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v3/Hangar_v3.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v3/Hangar_v3_basic.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v3/Hangar_v3_outbuilding_1.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v3/Hangar_v3_outbuilding_2.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v3/Source/Hangar_v3.FBX | G | — | T0630, T0631, T0632, T0633 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v3/Source/Hangar_v3.mat | G | — | T0630, T0631, T0632, T0633 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v3/Source/Hangar_v3.tga | G | — | T0634 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v4/Hangar_v4.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v4/Source/Hangar_v4.FBX | G | — | T0635 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v4/Source/Hangar_v4.mat | G | — | T0635 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v4/Source/Hangar_v4.tga | G | — | T0636 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Hangar_v5_1_EP1.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Hangar_v5_1_EP2.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Hangar_v5_1_EP3.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Hangar_v5_1_EP4.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Hangar_v5_1_EP5.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Hangar_v5_1_EP6.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Hangar_v5_1_EP7.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Hangar_v5_1_TP1.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Hangar_v5_1_TP10.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Hangar_v5_1_TP2.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Hangar_v5_1_TP3.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Hangar_v5_1_TP4.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Hangar_v5_1_TP5.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Hangar_v5_1_TP6.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Hangar_v5_1_TP7.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Hangar_v5_1_TP8.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Hangar_v5_1_TP9.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Hangar_v5_2.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Hangar_v5_3.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Hangar_v5_4.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Hangar_v5_5.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Source/Hangar_v5.mat | G | — | T0637, T0638, T0639, T0640, T0641, T0642, T0643, T0644, T0645, T0646, T0647, T0648, T0649, T0650, T0651, T0652, T0653, T0654, T0655, T0656, T0657 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Source/Hangar_v5.tga | G | — | T0658 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Source/Hangar_v5_1.FBX | - | — | T0637, T0638, T0639, T0640, T0641, T0642, T0643, T0644, T0645, T0646, T0647, T0648, T0649, T0650, T0651, T0652, T0653 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Source/Hangar_v5_2.FBX | G | — | T0654 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Source/Hangar_v5_3.FBX | - | — | T0655 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Source/Hangar_v5_4.FBX | G | — | T0656 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Source/Hangar_v5_5.FBX | G | — | T0657 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v6/Hangar_v6_1.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v6/Hangar_v6_2.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v6/Hangar_v6_3.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v6/Hangar_v6_4.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v6/Source/Hangar_v6.mat | GLM | — | T0191, T0659, T0660, T0661, T0662 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v6/Source/Hangar_v6.tga | GLM | — | T0663 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v6/Source/Hangar_v6_1.FBX | G | — | T0659 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v6/Source/Hangar_v6_2.FBX | - | — | T0660 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v6/Source/Hangar_v6_3.FBX | - | — | T0661 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v6/Source/Hangar_v6_4.FBX | G | — | T0662 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v7/Collision/Hangar_v7_b5e4b55f_4300000.asset | G | — | T0664, T1016 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v7/Collision/Hangar_v7_b5e4b55f_4300000_d31b9b9b_4300000.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v7/Collision/Hangar_v7_b5e4b55f_4300000_d31b9b9b_4300000_1b4b0f2e_4300000.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v7/Hangar_v7.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v7/Source/Hangar_v7.FBX | G | — | T0664 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v7/Source/Hangar_v7.mat | G | — | T0664 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v7/Source/Hangar_v7.tga | G | — | T0665 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangars_interior/Source/Hangars_interior_v1.mat | G | — | T0622, T0623 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangars_interior/Source/Hangars_interior_v1.tga | G | — | T0666 | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/MainWorkshop_Landing.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/MainWorkshop_Step_0.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/MainWorkshop_Step_1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/MainWorkshop_Step_2.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/MainWorkshop_Step_3.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/MainWorkshop_Step_4.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/MainWorkshop_Step_5.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/MainWorkshop_Step_6.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/MainWorkshop_Step_7.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/MainWorkshop_Step_8.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/MainWorkshop_Step_9.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/MainWorkshop_String_0_-1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/MainWorkshop_String_0_1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/MainWorkshop_String_1_-1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/MainWorkshop_String_1_1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/MainWorkshop_String_2_-1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/MainWorkshop_String_2_1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/MainWorkshop_String_3_-1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/MainWorkshop_String_3_1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/MainWorkshop_String_4_-1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/MainWorkshop_String_4_1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/MainWorkshop_String_5_-1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/MainWorkshop_String_5_1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/MainWorkshop_String_6_-1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/MainWorkshop_String_6_1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/MainWorkshop_String_7_-1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/MainWorkshop_String_7_1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/MainWorkshop_String_8_-1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/MainWorkshop_String_8_1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/MainWorkshop_String_9_-1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/MainWorkshop_String_9_1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/WorkshopAnnex_Landing.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/WorkshopAnnex_Step_0.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/WorkshopAnnex_Step_1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/WorkshopAnnex_Step_2.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/WorkshopAnnex_Step_3.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/WorkshopAnnex_Step_4.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/WorkshopAnnex_Step_5.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/WorkshopAnnex_Step_6.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/WorkshopAnnex_Step_7.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/WorkshopAnnex_Step_8.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/WorkshopAnnex_Step_9.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/WorkshopAnnex_String_0_-1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/WorkshopAnnex_String_0_1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/WorkshopAnnex_String_1_-1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/WorkshopAnnex_String_1_1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/WorkshopAnnex_String_2_-1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/WorkshopAnnex_String_2_1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/WorkshopAnnex_String_3_-1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/WorkshopAnnex_String_3_1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/WorkshopAnnex_String_4_-1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/WorkshopAnnex_String_4_1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/WorkshopAnnex_String_5_-1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/WorkshopAnnex_String_5_1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/WorkshopAnnex_String_6_-1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/WorkshopAnnex_String_6_1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/WorkshopAnnex_String_7_-1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/WorkshopAnnex_String_7_1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/WorkshopAnnex_String_8_-1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/WorkshopAnnex_String_8_1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/WorkshopAnnex_String_9_-1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Buildings/Industrial/Meshes/Stairs/WorkshopAnnex_String_9_1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/BulletHole/bulletHole.prefab | - | — | T0316 | Git
Assets/FPS/Features/World/Content/Campaign/EndingDock-preview.png | - | — | — | Git
Assets/FPS/Features/World/Content/Campaign/Materials/CampaignWorldLabel.shader | - | — | — | Git
Assets/FPS/Features/World/Content/Containers/Cargo_container_v1/Cargo_container_v1_LD1close.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Containers/Cargo_container_v1/Cargo_container_v1_LD1doorL.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Containers/Cargo_container_v1/Cargo_container_v1_LD1doorR.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Containers/Cargo_container_v1/Cargo_container_v1_LD1open.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Containers/Cargo_container_v1/Cargo_container_v1_LD1through.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Containers/Cargo_container_v1/Cargo_container_v1_LD2close.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Containers/Cargo_container_v1/Cargo_container_v1_LD2open.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Containers/Cargo_container_v1/Cargo_container_v1_LD2through.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Containers/Cargo_container_v1/Source/Cargo_container_v1.FBX | G | — | T0672, T0673, T0674, T0675, T0676, T0677, T0678, T0679 | Git
Assets/FPS/Features/World/Content/Containers/Cargo_container_v1/Source/Cargo_container_v1.mat | G | — | T0672, T0673, T0674, T0675, T0676, T0677, T0678, T0679 | Git
Assets/FPS/Features/World/Content/Containers/Cargo_container_v1/Source/Cargo_container_v1.tga | G | — | T0680 | Git
Assets/FPS/Features/World/Content/Containers/Cargo_container_v1/Source/Cargo_container_v2.mat | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Containers/Cargo_container_v1/Source/Cargo_container_v2.tga | G | — | T0681 | Git
Assets/FPS/Features/World/Content/Containers/Cargo_container_v1/Source/Cargo_container_v3.mat | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Containers/Cargo_container_v1/Source/Cargo_container_v3.tga | G | — | T0682 | Git
Assets/FPS/Features/World/Content/Dumpsters/Dumpsters_v1/Dumpsters_v1_empty.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Dumpsters/Dumpsters_v1/Dumpsters_v1_garbadge.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Dumpsters/Dumpsters_v1/Source/Dumpsters_v1.FBX | - | — | T0683, T0684 | Git
Assets/FPS/Features/World/Content/Dumpsters/Dumpsters_v1/Source/Dumpsters_v1.mat | - | — | T0683, T0684 | Git
Assets/FPS/Features/World/Content/Dumpsters/Dumpsters_v1/Source/Dumpsters_v1.tga | - | — | T0685 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Models/LabEquipment/OmaxMicroscope.fbx | G | — | T0722, T1016 | Git
Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/LabEquipment/OmaxMicroscope.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Fences/Concrete_fences/Concrete_fence_v1/Concrete_fence_v1_L1.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Fences/Concrete_fences/Concrete_fence_v1/Concrete_fence_v1_L2.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Fences/Concrete_fences/Concrete_fence_v1/Concrete_fence_v1_c1.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Fences/Concrete_fences/Concrete_fence_v1/Concrete_fence_v1_c2.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Fences/Concrete_fences/Concrete_fence_v1/Concrete_fence_v1_c3.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Fences/Concrete_fences/Concrete_fence_v1/Concrete_fence_v1_c4.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Fences/Concrete_fences/Concrete_fence_v1/Concrete_fence_v1_column.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Fences/Concrete_fences/Concrete_fence_v1/Concrete_fence_v1_s1.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Fences/Concrete_fences/Concrete_fence_v1/Concrete_fence_v1_s2.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Fences/Concrete_fences/Concrete_fence_v1/Concrete_fence_v1_wall_set_v1.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Fences/Concrete_fences/Concrete_fence_v1/Concrete_fence_v1_wall_set_v2.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Fences/Concrete_fences/Concrete_fence_v1/Source/Concrete_fence_v1.FBX | G | — | T0749, T0750, T0751, T0752, T0753, T0754, T0755, T0756, T0757, T0758, T0759 | Git
Assets/FPS/Features/World/Content/Fences/Concrete_fences/Concrete_fence_v1/Source/Concrete_fence_v1.mat | G | — | T0749, T0750, T0751, T0752, T0753, T0754, T0755, T0756, T0757, T0758, T0759 | Git
Assets/FPS/Features/World/Content/Fences/Concrete_fences/Concrete_fence_v1/Source/Concrete_fence_v1.tga | G | — | T0760 | Git
Assets/FPS/Features/World/Content/Fences/Concrete_fences/Concrete_fence_v2/Concrete_fence_v2_Gate.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Fences/Concrete_fences/Concrete_fence_v2/Concrete_fence_v2_L.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Fences/Concrete_fences/Concrete_fence_v2/Concrete_fence_v2_S.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Fences/Concrete_fences/Concrete_fence_v2/Concrete_fence_v2_S_half.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Fences/Concrete_fences/Concrete_fence_v2/Concrete_fence_v2_end.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Fences/Concrete_fences/Concrete_fence_v2/Source/Concrete_fence_v2.FBX | G | — | T0761, T0762, T0763, T0764, T0765, T1016 | Git
Assets/FPS/Features/World/Content/Fences/Concrete_fences/Concrete_fence_v2/Source/Concrete_fence_v2.mat | G | — | T0761, T0762, T0763, T0764, T0765, T1016 | Git
Assets/FPS/Features/World/Content/Fences/Concrete_fences/Concrete_fence_v2/Source/Concrete_fence_v2.tga | G | — | T0766 | Git
Assets/FPS/Features/World/Content/Fences/Concrete_fences/UNIConcrete_fences/Source/UNIConcrete_fence_v1.FBX | G | — | T0767, T0768, T0769, T0770, T0771 | Git
Assets/FPS/Features/World/Content/Fences/Concrete_fences/UNIConcrete_fences/UNIConcrete_fence_v1_L.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Fences/Concrete_fences/UNIConcrete_fences/UNIConcrete_fence_v1_c1.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Fences/Concrete_fences/UNIConcrete_fences/UNIConcrete_fence_v1_c2.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Fences/Concrete_fences/UNIConcrete_fences/UNIConcrete_fence_v1_end.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Fences/Concrete_fences/UNIConcrete_fences/UNIConcrete_fence_v1_s.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Fences/Meshes/EastAccessFence.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Fences/Meshes/WestCourtFenceOpening.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Fences/Road_blocks/Road_block_v1/Road_block_v1.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Fences/Road_blocks/Road_block_v1/Source/Road_block_v1.FBX | G | — | T0772 | Git
Assets/FPS/Features/World/Content/Fences/Road_blocks/Road_block_v1/Source/Road_block_v1.mat | G | — | T0772 | Git
Assets/FPS/Features/World/Content/Fences/Road_blocks/Road_block_v1/Source/Road_block_v1.tga | G | — | T0773 | Git
Assets/FPS/Features/World/Content/Map_v1.unity | - | — | — | Git
Assets/FPS/Features/World/Content/Map_v1Settings.lighting | - | — | — | Git
Assets/FPS/Features/World/Content/Map_v2.unity | - | — | — | Git
Assets/FPS/Features/World/Content/Map_v2/LightingData.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Map_v2Settings.lighting | - | — | — | Git
Assets/FPS/Features/World/Content/Materials/BulletHole.mat | GMR | — | T0210, T0667 | Git
Assets/FPS/Features/World/Content/Materials/FactoryConcrete.mat | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Materials/Knob.png | - | — | — | Git
Assets/FPS/Features/World/Content/Materials/WayfindingSteel.mat | - | — | — | Git
Assets/FPS/Features/World/Content/Materials/hole.png | GMR | — | T0774 | Git
Assets/FPS/Features/World/Content/Meshes/Concrete/ConcreteUV_07FA1FE94998D6F8.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Meshes/Concrete/ConcreteUV_111FECE7E41ED403.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Meshes/Concrete/ConcreteUV_1EE88B86A69A7D3B.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Meshes/Concrete/ConcreteUV_2CFDE905539D1C8A.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Meshes/Concrete/ConcreteUV_3C967A76A49E3FED.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Meshes/Concrete/ConcreteUV_45D3F90296B3C6EA.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Meshes/Concrete/ConcreteUV_4EC83533AC16CF55.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Meshes/Concrete/ConcreteUV_514DA862A092EDDA.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Meshes/Concrete/ConcreteUV_61C41E2560B3AE28.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Meshes/Concrete/ConcreteUV_895C160FECAF3CAF.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Meshes/Concrete/ConcreteUV_9226B08164CDF198.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Meshes/Concrete/ConcreteUV_A62A49CF687E9FFE.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Meshes/Concrete/ConcreteUV_AF68C561BC64573E.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Meshes/Concrete/ConcreteUV_C6BAA78CCF726FE0.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Meshes/Concrete/ConcreteUV_D546455852FF742D.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Meshes/Concrete/ConcreteUV_E86A205BE927D7B8.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Meshes/Concrete/ConcreteUV_E909ECD729853F17.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Meshes/Concrete/ConcreteUV_F1FBE3C29FA1C582.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Meshes/Concrete/ConcreteUV_FB839E0AE75C1DFF.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Meshes/Concrete/ConcreteUV_FE6C34F7BB1933E4.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Oil_tanks/Meshes/Pads/FuelTank_01_Pad.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Oil_tanks/Meshes/Pads/FuelTank_02_Pad.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Oil_tanks/Meshes/Pads/SouthTankPlatformExtension.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Oil_tanks/Meshes/Pads/TankPerimeterPad_0.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Oil_tanks/Meshes/Pads/TankPerimeterPad_1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Oil_tanks/Oil_tank_v1/Oil_tank_v1.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Oil_tanks/Oil_tank_v1/Source/Oil_tank_v1.FBX | G | — | T0776 | Git
Assets/FPS/Features/World/Content/Oil_tanks/Oil_tank_v1/Source/Oil_tank_v1.mat | G | — | T0776 | Git
Assets/FPS/Features/World/Content/Oil_tanks/Oil_tank_v1/Source/Oil_tank_v1.tga | G | — | T0777 | Git
Assets/FPS/Features/World/Content/Oil_tanks/Oil_tank_v2/Oil_tank_v2.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Oil_tanks/Oil_tank_v2/Source/Oil_tank_v2.FBX | G | — | T0778 | Git
Assets/FPS/Features/World/Content/Oil_tanks/Oil_tank_v2/Source/Oil_tank_v2.mat | G | — | T0778 | Git
Assets/FPS/Features/World/Content/Oil_tanks/Oil_tank_v2/Source/Oil_tank_v2.tga | G | — | T0779 | Git
Assets/FPS/Features/World/Content/Other_props/Conditioners/Conditioner_v1/Conditioner_v1.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Other_props/Conditioners/Conditioner_v1/Source/Conditioner_v1.FBX | G | — | T0780 | Git
Assets/FPS/Features/World/Content/Other_props/Conditioners/Conditioner_v1/Source/Conditioner_v1.mat | G | — | T0780 | Git
Assets/FPS/Features/World/Content/Other_props/Conditioners/Conditioner_v1/Source/Conditioner_v1.tga | G | — | T0781 | Git
Assets/FPS/Features/World/Content/Other_props/Electric_box/Electric_box_v1/Electric_box_v1.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Other_props/Electric_box/Electric_box_v1/Source/Electric_box_v1.FBX | G | — | T0782 | Git
Assets/FPS/Features/World/Content/Other_props/Electric_box/Electric_box_v1/Source/Electric_box_v1.mat | G | — | T0782 | Git
Assets/FPS/Features/World/Content/Other_props/Electric_box/Electric_box_v1/Source/Electric_box_v1.tga | G | — | T0783 | Git
Assets/FPS/Features/World/Content/Other_props/Electric_box/Electric_box_v2/Electric_box_v2.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Other_props/Electric_box/Electric_box_v2/Source/Electric_box_v2.FBX | G | — | T0745, T0784 | Git
Assets/FPS/Features/World/Content/Other_props/Electric_box/Electric_box_v2/Source/Electric_box_v2.mat | GLM | — | T0191, T0784 | Git
Assets/FPS/Features/World/Content/Other_props/Electric_box/Electric_box_v2/Source/Electric_box_v2.tga | GLM | — | T0690, T0785 | Git
Assets/FPS/Features/World/Content/Other_props/Electric_box/Electric_box_v3/Electric_box_v3.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Other_props/Electric_box/Electric_box_v3/Source/Electric_box_v3.FBX | G | — | T0717, T0786, T1016 | Git
Assets/FPS/Features/World/Content/Other_props/Electric_box/Electric_box_v3/Source/Electric_box_v3.mat | G | — | T0786 | Git
Assets/FPS/Features/World/Content/Other_props/Electric_box/Electric_box_v3/Source/Electric_box_v3.tga | G | — | T0691, T0787 | Git
Assets/FPS/Features/World/Content/Other_props/Fans/Fan_v1/Fan_v1_1.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Other_props/Fans/Fan_v1/Fan_v1_2.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Other_props/Fans/Fan_v1/Source/Fan_v1.mat | G | — | T0788, T0789 | Git
Assets/FPS/Features/World/Content/Other_props/Fans/Fan_v1/Source/Fan_v1.tga | G | — | T0790 | Git
Assets/FPS/Features/World/Content/Other_props/Fans/Fan_v1/Source/Fan_v1_1.FBX | G | — | T0788 | Git
Assets/FPS/Features/World/Content/Other_props/Fans/Fan_v1/Source/Fan_v1_2.FBX | - | — | T0789 | Git
Assets/FPS/Features/World/Content/Other_props/Generators/Generator_v1/Generator_v1.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Other_props/Generators/Generator_v1/Source/Generator_v1.FBX | G | — | T0721, T0791, T1016 | Git
Assets/FPS/Features/World/Content/Other_props/Generators/Generator_v1/Source/Generator_v1.mat | G | — | T0791 | Git
Assets/FPS/Features/World/Content/Other_props/Generators/Generator_v1/Source/Generator_v1.tga | G | — | T0692, T0792 | Git
Assets/FPS/Features/World/Content/Other_props/Palets/Bags_on_pallet_v1/Bags_on_pallet_v1_1.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Other_props/Palets/Bags_on_pallet_v1/Bags_on_pallet_v1_2.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Other_props/Palets/Bags_on_pallet_v1/Source/Bags_on_pallet_v1.mat | G | — | T0793, T0794 | Git
Assets/FPS/Features/World/Content/Other_props/Palets/Bags_on_pallet_v1/Source/Bags_on_pallet_v1.tga | G | — | T0795 | Git
Assets/FPS/Features/World/Content/Other_props/Palets/Bags_on_pallet_v1/Source/Bags_on_pallet_v1_1.FBX | G | — | T0793 | Git
Assets/FPS/Features/World/Content/Other_props/Palets/Bags_on_pallet_v1/Source/Bags_on_pallet_v1_2.FBX | G | — | T0794 | Git
Assets/FPS/Features/World/Content/Other_props/Palets/Palet_v1/Palet_v1_set.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Other_props/Palets/Palet_v1/Palet_v1_single.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Other_props/Palets/Palet_v1/Source/Palet_v1.FBX | G | — | T0796, T0797 | Git
Assets/FPS/Features/World/Content/Other_props/Palets/Palet_v1/Source/Palet_v1.mat | G | — | T0796, T0797 | Git
Assets/FPS/Features/World/Content/Other_props/Palets/Palet_v1/Source/Palet_v1.tga | G | — | T0798 | Git
Assets/FPS/Features/World/Content/Other_props/Pipes/Industrial_pipes/Industrial_pipe_v1/Industrial_pipe_v1.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Other_props/Pipes/Industrial_pipes/Industrial_pipe_v1/Source/Industrial_pipe_v1.FBX | G | — | T0799 | Git
Assets/FPS/Features/World/Content/Other_props/Pipes/Industrial_pipes/Industrial_pipe_v1/Source/Industrial_pipe_v1.mat | G | — | T0799 | Git
Assets/FPS/Features/World/Content/Other_props/Pipes/Industrial_pipes/Industrial_pipe_v1/Source/Industrial_pipe_v1.tga | G | — | T0800 | Git
Assets/FPS/Features/World/Content/Other_props/Pipes/Pipe_sets/Pipes_set_v1/Pipes_set_v1_H_set_v1.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Other_props/Pipes/Pipe_sets/Pipes_set_v1/Pipes_set_v1_H_set_v2.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Other_props/Pipes/Pipe_sets/Pipes_set_v1/Pipes_set_v1_H_set_v3.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Other_props/Pipes/Pipe_sets/Pipes_set_v1/Pipes_set_v1_H_set_v4.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Other_props/Pipes/Pipe_sets/Pipes_set_v1/Pipes_set_v1_U_set_v1.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Other_props/Pipes/Pipe_sets/Pipes_set_v1/Pipes_set_v1_U_set_v2.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Other_props/Pipes/Pipe_sets/Pipes_set_v1/Pipes_set_v1_U_set_v3.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Other_props/Pipes/Pipe_sets/Pipes_set_v1/Pipes_set_v1_U_set_v4.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Other_props/Pipes/Pipe_sets/Pipes_set_v1/Pipes_set_v1_V_set_v1.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Other_props/Pipes/Pipe_sets/Pipes_set_v1/Pipes_set_v1_V_set_v2.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Other_props/Pipes/Pipe_sets/Pipes_set_v1/Pipes_set_v1_bend_d.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Other_props/Pipes/Pipe_sets/Pipes_set_v1/Pipes_set_v1_bend_d_H1.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Other_props/Pipes/Pipe_sets/Pipes_set_v1/Pipes_set_v1_bend_d_H2.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Other_props/Pipes/Pipe_sets/Pipes_set_v1/Pipes_set_v1_bend_s.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Other_props/Pipes/Pipe_sets/Pipes_set_v1/Pipes_set_v1_support.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Other_props/Pipes/Pipe_sets/Pipes_set_v1/Pipes_set_v1_tile_d1.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Other_props/Pipes/Pipe_sets/Pipes_set_v1/Pipes_set_v1_tile_d2.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Other_props/Pipes/Pipe_sets/Pipes_set_v1/Pipes_set_v1_tile_s1.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Other_props/Pipes/Pipe_sets/Pipes_set_v1/Pipes_set_v1_tile_s2.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Other_props/Pipes/Pipe_sets/Pipes_set_v1/Pipes_set_v1_vent_1.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Other_props/Pipes/Pipe_sets/Pipes_set_v1/Pipes_set_v1_vent_2.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Other_props/Pipes/Pipe_sets/Pipes_set_v1/Source/Pipes_set_v1.FBX | G | — | T0801, T0802, T0803, T0804, T0805, T0806, T0807, T0808, T0809, T0810, T0811, T0812, T0813, T0814, T0815, T0816, T0817, T0818, T0819, T0820, T0821 | Git
Assets/FPS/Features/World/Content/Other_props/Pipes/Pipe_sets/Pipes_set_v1/Source/Pipes_set_v1.mat | G | — | T0801, T0802, T0803, T0804, T0805, T0806, T0807, T0808, T0809, T0810, T0811, T0812, T0813, T0814, T0815, T0816, T0817, T0818, T0819, T0820, T0821 | Git
Assets/FPS/Features/World/Content/Other_props/Pipes/Pipe_sets/Pipes_set_v1/Source/Pipes_set_v1.tga | G | — | T0822 | Git
Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Source/Support_set_v1.mat | G | — | T0622, T0623, T0824, T0825, T0826, T0827, T0828, T0829, T0830, T0831, T0832, T0833, T0834, T0835, T0836, T0837, T0838, T0839, T0840, T0841, T0842, T0843, T0844, T0845, T0846, T0847, T0848, T0849, T0850, T0851, T0852, T0853, T0854, T0855, T0856, T0857, T0858, T0859, T0860, T0861, T0862 | Git
Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Source/Support_set_v1.tga | G | — | T0823 | Git
Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Source/Support_set_v1_bridge1.FBX | - | — | T0824, T0825, T0826, T0827, T0828, T0829, T0830, T0831, T0832 | Git
Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Source/Support_set_v1_bridge2.FBX | G | — | T0833, T0834, T0835, T0836, T0837, T0838, T0839, T0840, T0841 | Git
Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Source/Support_set_v1_bridge3.FBX | - | — | T0842, T0843, T0844, T0845, T0846, T0847, T0848, T0849, T0850 | Git
Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Source/Support_set_v1_railing1.FBX | G | — | T0851, T0852, T0853 | Git
Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Source/Support_set_v1_railing2.FBX | - | — | T0854, T0855, T0856 | Git
Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Source/Support_set_v1_railing3.FBX | - | — | T0857, T0858, T0859 | Git
Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Source/Support_set_v1_supports_v.FBX | - | — | T0860, T0861, T0862 | Git
Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge1_1.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge1_2.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge1_3.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge1_4.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge1_5.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge1_B1.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge1_E1.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge1_S1.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge1_S2.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge2_1.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge2_2.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge2_3.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge2_4.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge2_5.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge2_B1.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge2_E1.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge2_S1.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge2_S2.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge3_1.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge3_2.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge3_3.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge3_4.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge3_5.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge3_B1.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge3_E1.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge3_S1.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge3_S2.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_railing1_1.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_railing1_2.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_railing1_3.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_railing2_1.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_railing2_2.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_railing2_3.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_railing3_1.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_railing3_2.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_railing3_3.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_support1_v.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_support2_v.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_support3_v.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Particles/Dust/Dust_v1/Dust_v1.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Particles/Dust/Dust_v1/Source/Dust_v1.mat | G | — | T0863 | Git
Assets/FPS/Features/World/Content/Particles/Dust/Dust_v1/Source/Dust_v1.png | G | — | T0864 | Git
Assets/FPS/Features/World/Content/Particles/Smoke/Smoke_v1/Smoke_v1.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Particles/Smoke/Smoke_v1/Source/New Material.mat | G | — | T0865 | Git
Assets/FPS/Features/World/Content/Particles/Smoke/Smoke_v1/Source/Smoke_v1.png | G | — | T0866 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/FactoryPavingCut_12_5.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/FactoryPavingCut_7_0.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/FactoryPavingCut_7_1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/FactoryPavingCut_7_2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/BuildingWingPad_0.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/BuildingWingPad_1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/BuildingWingPad_2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_-1_-1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_-1_-2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_-1_-3.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_-1_-4.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_-1_0.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_-1_1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_-1_2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_-1_3.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_-2_-1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_-2_-2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_-2_-3.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_-2_-4.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_-2_0.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_-2_1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_-2_2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_-2_3.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_-3_-1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_-3_-2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_-3_-3.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_-3_-4.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_-3_0.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_-3_1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_-3_2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_-3_3.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_-4_-1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_-4_-2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_-4_-3.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_-4_-4.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_-4_0.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_-4_1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_-4_2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_-4_3.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_0_-1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_0_-2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_0_-3.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_0_-4.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_0_0.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_0_2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_0_3.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_1_-1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_1_-2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_1_-3.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_1_-4.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_1_0.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_1_2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_1_3.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_2_-1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_2_-3.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_2_-4.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_2_0.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_2_2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_3_-1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_3_-2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_3_-3.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_3_-4.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_3_0.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_3_1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_3_2.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/PavingBase_3_3.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/ServiceCourtEndKerb_0.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/ServiceCourtEndKerb_1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/ServiceCourtEndKerb_2.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/ServiceCourtEndKerb_3.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/ServiceCourtEndKerb_4.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/ServiceCourtSideKerb_0_-1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/ServiceCourtSideKerb_0_1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/ServiceCourtSideKerb_1_-1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/ServiceCourtSideKerb_1_1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/ServiceCourtSideKerb_2_-1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/ServiceCourtSideKerb_2_1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/ServiceCourtSideKerb_3_-1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/ServiceCourtSideKerb_3_1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/ServiceCourtSideKerb_4_-1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/ServiceCourtSideKerb_4_1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/ServiceCourt_0.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/ServiceCourt_1.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/ServiceCourt_2.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/ServiceCourt_3.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/ServiceCourt_4.asset | - | — | — | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/WestApronTrim_0.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/WestApronTrim_1.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/WestRampApproach_-6.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/FactoryYard/Meshes/Ground/WestRampApproach_-7.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/Floor_elevation_sets/UNIFloor_elevation_set_v1/Source/UNIFloor_elevation_set_v1.FBX | G | — | T0867, T0868, T0869, T0870, T0871, T0872, T0873, T0874, T0875, T0876, T0877, T0878, T0879, T0880, T0881, T0882, T0883 | Git
Assets/FPS/Features/World/Content/Roads/Floor_elevation_sets/UNIFloor_elevation_set_v1/UNIConcrete_wall_v1_S_L_1.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Roads/Floor_elevation_sets/UNIFloor_elevation_set_v1/UNIConcrete_wall_v1_S_L_2.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/Floor_elevation_sets/UNIFloor_elevation_set_v1/UNIConcrete_wall_v1_S_R_1.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Roads/Floor_elevation_sets/UNIFloor_elevation_set_v1/UNIConcrete_wall_v1_S_R_2.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/Floor_elevation_sets/UNIFloor_elevation_set_v1/UNIConcrete_wall_v1_S_left.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/Floor_elevation_sets/UNIFloor_elevation_set_v1/UNIConcrete_wall_v1_S_middle.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Roads/Floor_elevation_sets/UNIFloor_elevation_set_v1/UNIConcrete_wall_v1_S_right.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/Floor_elevation_sets/UNIFloor_elevation_set_v1/UNIConcrete_wall_v1_S_single.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Roads/Floor_elevation_sets/UNIFloor_elevation_set_v1/UNIConcrete_wall_v1_W_1.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Roads/Floor_elevation_sets/UNIFloor_elevation_set_v1/UNIConcrete_wall_v1_W_2.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Roads/Floor_elevation_sets/UNIFloor_elevation_set_v1/UNIConcrete_wall_v1_W_3.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/Floor_elevation_sets/UNIFloor_elevation_set_v1/UNIConcrete_wall_v1_W_end_1.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/Floor_elevation_sets/UNIFloor_elevation_set_v1/UNIConcrete_wall_v1_W_end_2.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/Floor_elevation_sets/UNIFloor_elevation_set_v1/UNIConcrete_wall_v1_W_end_3.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/Floor_elevation_sets/UNIFloor_elevation_set_v1/UNIConcrete_wall_v1_W_end_4.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Roads/Floor_elevation_sets/UNIFloor_elevation_set_v1/UNIConcrete_wall_v1_W_tile_1.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/Floor_elevation_sets/UNIFloor_elevation_set_v1/UNIConcrete_wall_v1_W_tile_2.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Roads/Road_sets/FactoryRoads/FactoryRoad_Cross.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Roads/Road_sets/FactoryRoads/FactoryRoad_T.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/Road_sets/FactoryRoads/Meshes/FactoryRoad_Cross.asset | - | — | T0884 | Git
Assets/FPS/Features/World/Content/Roads/Road_sets/FactoryRoads/Meshes/FactoryRoad_T.asset | G | — | T0885 | Git
Assets/FPS/Features/World/Content/Roads/Road_sets/Road_set_v1/Road_set_v1_b_bend_1.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/Road_sets/Road_set_v1/Road_set_v1_b_bend_2.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Roads/Road_sets/Road_set_v1/Road_set_v1_b_bend_3.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Roads/Road_sets/Road_set_v1/Road_set_v1_b_floor.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/Road_sets/Road_set_v1/Road_set_v1_road_up_1m_HD.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Roads/Road_sets/Road_set_v1/Road_set_v1_road_up_1m_LD.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/Road_sets/Road_set_v1/Road_set_v1_road_up_2m_HD.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Roads/Road_sets/Road_set_v1/Road_set_v1_road_up_2m_LD.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/Road_sets/Road_set_v1/Road_set_v1_road_up_3m_HD.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Roads/Road_sets/Road_set_v1/Road_set_v1_road_up_3m_LD.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Roads/Road_sets/Road_set_v1/Road_set_v1_s_bend_1.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/Road_sets/Road_set_v1/Road_set_v1_s_bend_2.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Roads/Road_sets/Road_set_v1/Road_set_v1_s_floor.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/Road_sets/Road_set_v1/Road_set_v1_s_road_up_1m_HD.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Roads/Road_sets/Road_set_v1/Road_set_v1_s_road_up_1m_LD.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/Road_sets/Road_set_v1/Road_set_v1_s_road_up_2m_HD.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Roads/Road_sets/Road_set_v1/Road_set_v1_s_road_up_2m_LD.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/Road_sets/Road_set_v1/Road_set_v1_s_tile_1.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/Road_sets/Road_set_v1/Road_set_v1_s_tile_2.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Roads/Road_sets/Road_set_v1/Source/Road_set_v1.FBX | G | — | T0877, T0886, T0887, T0888, T0889, T0890, T0891, T0892, T0893, T0894, T0895, T0896, T0897, T0898, T0899, T0900, T0901, T0902, T0903, T0904 | Git
Assets/FPS/Features/World/Content/Textures/Asphalt/Road_with_pavements_v1/Road_with_pavements_v1.mat | G | — | T0884, T0885, T0886, T0887, T0888, T0890, T0891, T0892, T0893, T0894, T0895, T0896, T0897, T0899, T0900, T0901, T0902, T0903, T0904 | Git
Assets/FPS/Features/World/Content/Textures/Asphalt/Road_with_pavements_v1/Road_with_pavements_v1.tga | G | — | T0905 | Git
Assets/FPS/Features/World/Content/Textures/Asphalt/Seamless_asphalt_v1/Seamless_asphalt_v1.mat | GLM | — | T0191, T0867, T0868, T0869, T0870, T0875, T0876, T0877, T0886, T0887, T0888, T0889, T0890, T0891, T0892, T0893, T0894, T0895, T0896, T0898, T0899, T0900, T0901, T0902, T1016 | Git
Assets/FPS/Features/World/Content/Textures/Asphalt/Seamless_asphalt_v1/Seamless_asphalt_v1.tga | GLM | — | T0906 | Git
Assets/FPS/Features/World/Content/Textures/Concrete_wall/UNIConcrete_walls/UNIConcrete_wall_v1/UNIConcrete_wall_v1.mat | G | — | T0767, T0768, T0769, T0770, T0771, T0867, T0868, T0869, T0870, T0871, T0872, T0873, T0874, T0875, T0876, T0877, T0878, T0879, T0880, T0881, T0882, T0883 | Git
Assets/FPS/Features/World/Content/Textures/Concrete_wall/UNIConcrete_walls/UNIConcrete_wall_v1/UNIConcrete_wall_v1.tga | G | — | T0775, T0907 | Git
Assets/FPS/Features/World/Content/Textures/Concrete_wall/UNIConcrete_walls/UNIConcrete_wall_v2/UNIConcrete_wall_v2.mat | - | — | — | Git
Assets/FPS/Features/World/Content/Textures/Concrete_wall/UNIConcrete_walls/UNIConcrete_wall_v2/UNIConcrete_wall_v2.tga | - | — | T0908 | Git
Assets/FPS/Features/World/Content/Textures/Concrete_wall/UNIConcrete_walls/UNIConcrete_wall_v3/UNIConcrete_wall_v3.mat | - | — | — | Git
Assets/FPS/Features/World/Content/Textures/Concrete_wall/UNIConcrete_walls/UNIConcrete_wall_v3/UNIConcrete_wall_v3.tga | - | — | T0909 | Git
Assets/FPS/Features/World/Content/Textures/Grass/Grass_v1.mat | - | — | — | Git
Assets/FPS/Features/World/Content/Textures/Grass/Grass_v1.tga | - | — | T0671, T0910 | Git
Assets/FPS/Features/World/Content/Textures/Skyboxes/Skybox_v5.mat | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Textures/Skyboxes/Skybox_v9.mat | - | — | — | Git
Assets/FPS/Features/World/Content/Textures/Skyboxes/Source/Skybox_v5.tga | G | — | T0911 | Git
Assets/FPS/Features/World/Content/Textures/Skyboxes/Source/Skybox_v9.tga | - | — | T0912 | Git
Assets/FPS/Features/World/Content/Textures/Transparent/Lattice/Lattice_v1/Lattice_v1.mat | G | — | T0761, T0762, T0763, T0764, T1016 | Git
Assets/FPS/Features/World/Content/Textures/Transparent/Lattice/Lattice_v1/Lattice_v1.png | G | — | T0913 | Git
Assets/FPS/Features/World/Content/Vegetation/DeadTrees/Materials/DeadTree_Mat.mat | - | — | T0915, T0916, T0917, T0918 | Git
Assets/FPS/Features/World/Content/Vegetation/DeadTrees/Models/DeadTree_1.fbx | - | — | T0919 | Git
Assets/FPS/Features/World/Content/Vegetation/DeadTrees/Models/DeadTree_2.fbx | - | — | T0920 | Git
Assets/FPS/Features/World/Content/Vegetation/DeadTrees/Models/DeadTree_3.fbx | - | — | T0921 | Git
Assets/FPS/Features/World/Content/Vegetation/DeadTrees/Models/DeadTree_4.fbx | - | — | T0922 | Git
Assets/FPS/Features/World/Content/Vegetation/DeadTrees/Prefabs/DeadTree_1.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Vegetation/DeadTrees/Prefabs/DeadTree_2.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Vegetation/DeadTrees/Prefabs/DeadTree_3.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Vegetation/DeadTrees/Prefabs/DeadTree_4.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Vegetation/DeadTrees/Textures/DeadTree_Mat_Albedo.png | - | — | T0914 | Git
Assets/FPS/Features/World/Content/Vegetation/Grass/Materials/Grass_Mat.mat | - | — | T0925, T0926, T0927, T0928, T0929, T0930, T0931, T0932, T0933, T0934, T0935, T0936, T0937, T0938, T0939 | Git
Assets/FPS/Features/World/Content/Vegetation/Grass/Materials/Tall_grass_Mat.mat | - | — | T0925, T0926, T0927, T0928, T0929, T0930, T0931, T0932, T0933, T0934, T0935, T0936, T0937, T0938, T0939 | Git
Assets/FPS/Features/World/Content/Vegetation/Grass/Models/Grass_main_aged_1.fbx | - | — | T0940 | Git
Assets/FPS/Features/World/Content/Vegetation/Grass/Models/Grass_main_aged_2.fbx | - | — | T0941 | Git
Assets/FPS/Features/World/Content/Vegetation/Grass/Models/Grass_main_aged_3.fbx | - | — | T0942 | Git
Assets/FPS/Features/World/Content/Vegetation/Grass/Models/Grass_main_dry_1.fbx | - | — | T0943 | Git
Assets/FPS/Features/World/Content/Vegetation/Grass/Models/Grass_main_dry_2.fbx | - | — | T0944 | Git
Assets/FPS/Features/World/Content/Vegetation/Grass/Models/Grass_main_dry_3.fbx | - | — | T0945 | Git
Assets/FPS/Features/World/Content/Vegetation/Grass/Models/Grass_main_fresh_1.fbx | - | — | T0946 | Git
Assets/FPS/Features/World/Content/Vegetation/Grass/Models/Grass_main_fresh_2.fbx | - | — | T0947 | Git
Assets/FPS/Features/World/Content/Vegetation/Grass/Models/Grass_main_fresh_3.fbx | - | — | T0948 | Git
Assets/FPS/Features/World/Content/Vegetation/Grass/Models/Grass_tall_high_1.fbx | - | — | T0949 | Git
Assets/FPS/Features/World/Content/Vegetation/Grass/Models/Grass_tall_high_2.fbx | - | — | T0950 | Git
Assets/FPS/Features/World/Content/Vegetation/Grass/Models/Grass_tall_high_3.fbx | - | — | T0951 | Git
Assets/FPS/Features/World/Content/Vegetation/Grass/Models/Grass_tall_low_1.fbx | - | — | T0952 | Git
Assets/FPS/Features/World/Content/Vegetation/Grass/Models/Grass_tall_low_2.fbx | - | — | T0953 | Git
Assets/FPS/Features/World/Content/Vegetation/Grass/Models/Grass_tall_low_3.fbx | - | — | T0954 | Git
Assets/FPS/Features/World/Content/Vegetation/Grass/Prefabs/Grass_main_aged_1.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Vegetation/Grass/Prefabs/Grass_main_aged_2.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Vegetation/Grass/Prefabs/Grass_main_aged_3.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Vegetation/Grass/Prefabs/Grass_main_dry_1.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Vegetation/Grass/Prefabs/Grass_main_dry_2.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Vegetation/Grass/Prefabs/Grass_main_dry_3.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Vegetation/Grass/Prefabs/Grass_main_fresh_1.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Vegetation/Grass/Prefabs/Grass_main_fresh_2.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Vegetation/Grass/Prefabs/Grass_main_fresh_3.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Vegetation/Grass/Prefabs/Grass_tall_high_1.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Vegetation/Grass/Prefabs/Grass_tall_high_2.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Vegetation/Grass/Prefabs/Grass_tall_high_3.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Vegetation/Grass/Prefabs/Grass_tall_low_1.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Vegetation/Grass/Prefabs/Grass_tall_low_2.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Vegetation/Grass/Prefabs/Grass_tall_low_3.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Vegetation/Grass/Textures/Grass_Mat_Albedo.png | - | — | T0923 | Git
Assets/FPS/Features/World/Content/Vegetation/Grass/Textures/Grass_Mat_MetallicSmoothness.png | - | — | T0923 | Git
Assets/FPS/Features/World/Content/Vegetation/Grass/Textures/Grass_Mat_Normal.png | - | — | T0923 | Git
Assets/FPS/Features/World/Content/Vegetation/Grass/Textures/Tall_grass_Mat_Albedo.png | - | — | T0924 | Git
Assets/FPS/Features/World/Content/Vegetation/Grass/Textures/Tall_grass_Mat_MetallicSmoothness.png | - | — | T0924 | Git
Assets/FPS/Features/World/Content/Vegetation/Grass/Textures/Tall_grass_Mat_Normal.png | - | — | T0924 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Materials/Bark_Mat.mat | - | — | T0972, T0973, T0974, T0975, T0976, T0977, T0978, T0979, T0980, T0981, T0982, T0983, T0984, T0985, T0986 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Materials/Clusters_Mat.mat | - | — | T0972, T0973, T0974, T0975, T0976, T0977, T0978, T0979, T0980, T0981, T0982, T0983, T0984, T0985, T0986 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Materials/Pine_big_1_Billboard_Mat.mat | - | — | T0972, T0973, T0974, T0975, T0976, T0977, T0978, T0979, T0980, T0981, T0982, T0983, T0984, T0985, T0986 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Materials/Pine_big_2_Billboard_Mat.mat | - | — | T0972, T0973, T0974, T0975, T0976, T0977, T0978, T0979, T0980, T0981, T0982, T0983, T0984, T0985, T0986 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Materials/Pine_big_3_Billboard_Mat.mat | - | — | T0972, T0973, T0974, T0975, T0976, T0977, T0978, T0979, T0980, T0981, T0982, T0983, T0984, T0985, T0986 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Materials/Pine_large_1_Billboard_Mat.mat | - | — | T0972, T0973, T0974, T0975, T0976, T0977, T0978, T0979, T0980, T0981, T0982, T0983, T0984, T0985, T0986 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Materials/Pine_large_2_Billboard_Mat.mat | - | — | T0972, T0973, T0974, T0975, T0976, T0977, T0978, T0979, T0980, T0981, T0982, T0983, T0984, T0985, T0986 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Materials/Pine_large_3_Billboard_Mat.mat | - | — | T0972, T0973, T0974, T0975, T0976, T0977, T0978, T0979, T0980, T0981, T0982, T0983, T0984, T0985, T0986 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Materials/Pine_medium_1_Billboard_Mat.mat | - | — | T0972, T0973, T0974, T0975, T0976, T0977, T0978, T0979, T0980, T0981, T0982, T0983, T0984, T0985, T0986 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Materials/Pine_medium_2_Billboard_Mat.mat | - | — | T0972, T0973, T0974, T0975, T0976, T0977, T0978, T0979, T0980, T0981, T0982, T0983, T0984, T0985, T0986 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Materials/Pine_medium_3_Billboard_Mat.mat | - | — | T0972, T0973, T0974, T0975, T0976, T0977, T0978, T0979, T0980, T0981, T0982, T0983, T0984, T0985, T0986 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Materials/Pine_sapling_1_Billboard_Mat.mat | - | — | T0972, T0973, T0974, T0975, T0976, T0977, T0978, T0979, T0980, T0981, T0982, T0983, T0984, T0985, T0986 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Materials/Pine_sapling_2_Billboard_Mat.mat | - | — | T0972, T0973, T0974, T0975, T0976, T0977, T0978, T0979, T0980, T0981, T0982, T0983, T0984, T0985, T0986 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Materials/Pine_sapling_3_Billboard_Mat.mat | - | — | T0972, T0973, T0974, T0975, T0976, T0977, T0978, T0979, T0980, T0981, T0982, T0983, T0984, T0985, T0986 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Materials/Pine_small_1_Billboard_Mat.mat | - | — | T0972, T0973, T0974, T0975, T0976, T0977, T0978, T0979, T0980, T0981, T0982, T0983, T0984, T0985, T0986 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Materials/Pine_small_2_Billboard_Mat.mat | - | — | T0972, T0973, T0974, T0975, T0976, T0977, T0978, T0979, T0980, T0981, T0982, T0983, T0984, T0985, T0986 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Materials/Pine_small_3_Billboard_Mat.mat | - | — | T0972, T0973, T0974, T0975, T0976, T0977, T0978, T0979, T0980, T0981, T0982, T0983, T0984, T0985, T0986 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Models/Pine_big_1.fbx | - | — | T0987 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Models/Pine_big_2.fbx | - | — | T0988 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Models/Pine_big_3.fbx | - | — | T0989 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Models/Pine_large_1.fbx | - | — | T0990 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Models/Pine_large_2.fbx | - | — | T0991 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Models/Pine_large_3.fbx | - | — | T0992 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Models/Pine_medium_1.fbx | - | — | T0993 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Models/Pine_medium_2.fbx | - | — | T0994 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Models/Pine_medium_3.fbx | - | — | T0995 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Models/Pine_sapling_1.fbx | - | — | T0996 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Models/Pine_sapling_2.fbx | - | — | T0997 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Models/Pine_sapling_3.fbx | - | — | T0998 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Models/Pine_small_1.fbx | - | — | T0999 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Models/Pine_small_2.fbx | - | — | T1000 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Models/Pine_small_3.fbx | - | — | T1001 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Prefabs/Pine_big_1.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Prefabs/Pine_big_2.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Prefabs/Pine_big_3.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Prefabs/Pine_large_1.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Prefabs/Pine_large_2.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Prefabs/Pine_large_3.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Prefabs/Pine_medium_1.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Prefabs/Pine_medium_2.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Prefabs/Pine_medium_3.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Prefabs/Pine_sapling_1.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Prefabs/Pine_sapling_2.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Prefabs/Pine_sapling_3.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Prefabs/Pine_small_1.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Prefabs/Pine_small_2.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Prefabs/Pine_small_3.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Textures/Bark_Mat_Albedo.png | - | — | T0955 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Textures/Bark_Mat_MetallicSmoothness.png | - | — | T0955 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Textures/Bark_Mat_Normal.png | - | — | T0955 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Textures/Clusters_Mat_Albedo.png | - | — | T0956 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Textures/Clusters_Mat_MetallicSmoothness.png | - | — | T0956 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Textures/Clusters_Mat_Normal.png | - | — | T0956 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Textures/Pine_big_1_Billboard_Mat_Albedo.png | - | — | T0957 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Textures/Pine_big_1_Billboard_Mat_Normal.png | - | — | T0957 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Textures/Pine_big_2_Billboard_Mat_Albedo.png | - | — | T0958 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Textures/Pine_big_2_Billboard_Mat_Normal.png | - | — | T0958 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Textures/Pine_big_3_Billboard_Mat_Albedo.png | - | — | T0959 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Textures/Pine_big_3_Billboard_Mat_Normal.png | - | — | T0959 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Textures/Pine_large_1_Billboard_Mat_Albedo.png | - | — | T0960 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Textures/Pine_large_1_Billboard_Mat_Normal.png | - | — | T0960 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Textures/Pine_large_2_Billboard_Mat_Albedo.png | - | — | T0961 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Textures/Pine_large_2_Billboard_Mat_Normal.png | - | — | T0961 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Textures/Pine_large_3_Billboard_Mat_Albedo.png | - | — | T0962 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Textures/Pine_large_3_Billboard_Mat_Normal.png | - | — | T0962 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Textures/Pine_medium_1_Billboard_Mat_Albedo.png | - | — | T0963 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Textures/Pine_medium_1_Billboard_Mat_Normal.png | - | — | T0963 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Textures/Pine_medium_2_Billboard_Mat_Albedo.png | - | — | T0964 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Textures/Pine_medium_2_Billboard_Mat_Normal.png | - | — | T0964 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Textures/Pine_medium_3_Billboard_Mat_Albedo.png | - | — | T0965 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Textures/Pine_medium_3_Billboard_Mat_Normal.png | - | — | T0965 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Textures/Pine_sapling_1_Billboard_Mat_Albedo.png | - | — | T0966 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Textures/Pine_sapling_1_Billboard_Mat_Normal.png | - | — | T0966 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Textures/Pine_sapling_2_Billboard_Mat_Albedo.png | - | — | T0967 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Textures/Pine_sapling_2_Billboard_Mat_Normal.png | - | — | T0967 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Textures/Pine_sapling_3_Billboard_Mat_Albedo.png | - | — | T0968 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Textures/Pine_sapling_3_Billboard_Mat_Normal.png | - | — | T0968 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Textures/Pine_small_1_Billboard_Mat_Albedo.png | - | — | T0969 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Textures/Pine_small_1_Billboard_Mat_Normal.png | - | — | T0969 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Textures/Pine_small_2_Billboard_Mat_Albedo.png | - | — | T0970 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Textures/Pine_small_2_Billboard_Mat_Normal.png | - | — | T0970 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Textures/Pine_small_3_Billboard_Mat_Albedo.png | - | — | T0971 | Git
Assets/FPS/Features/World/Content/Vegetation/Pine/Textures/Pine_small_3_Billboard_Mat_Normal.png | - | — | T0971 | Git
Assets/FPS/Features/World/Content/Vehicles/Helicopters/RappelRope/Materials/RappelAnchorMetal.mat | G | — | T1011 | Git
Assets/FPS/Features/World/Content/Vehicles/Helicopters/RappelRope/Materials/RappelRope_Woven.mat | G | — | T1011, T1012 | Git
Assets/FPS/Features/World/Content/Vehicles/Helicopters/RappelRope/Models/RappelFloorLead.fbx | G | — | T1011 | Git
Assets/FPS/Features/World/Content/Vehicles/Helicopters/RappelRope/Models/Rope_Object.fbx | G | — | T1012 | Git
Assets/FPS/Features/World/Content/Vehicles/Helicopters/RappelRope/Prefabs/RappelFloorLead.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Vehicles/Helicopters/RappelRope/Prefabs/RappelRope.prefab | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Vehicles/Helicopters/RappelRope/Source/Rope_Object.fbx | - | — | — | Git
Assets/FPS/Features/World/Content/Vehicles/Helicopters/RappelRope/Textures/RappelRope_BaseColor.png | G | — | T1010 | Git
Assets/FPS/Features/World/Content/Vehicles/Helicopters/RappelRope/Textures/RappelRope_Normal.png | G | — | T1010 | Git
Assets/FPS/Features/World/Generated/ColdLedger/ExtractionApproach.playable | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/ColdLedger/ExtractionApproach_Flight.anim | G | — | T1013 | Git
Assets/FPS/Features/World/Generated/ColdLedger/ExtractionOutro.playable | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/ColdLedger/ExtractionOutro_Flight.anim | G | — | T1014 | Git
Assets/FPS/Features/World/Generated/ColdLedger/Insertion.playable | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/ColdLedger/Insertion_Flight.anim | G | — | T1015 | Git
Assets/FPS/Features/World/Generated/FenceTrim/Concrete_fence_v2_lattice_S_trim0_148.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/FenceTrim/Concrete_fence_v2_lattice_S_trim148_0.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/FenceTrim/Concrete_fence_v2_lattice_S_trim1674_0.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/FenceTrim/Concrete_fence_v2_lattice_S_trim1674_1674.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/FenceTrim/Concrete_fence_v2_lattice_S_trim2174_0.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/FenceTrim/Concrete_fence_v2_lattice_S_trim71_0.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Bags_on_pallet_v1_1_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Bags_on_pallet_v1_2_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/CampaignDoorCut_3_1_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/CampaignDoorCut_5_1_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Cargo_container_v1_LD1open_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Cargo_container_v1_LD2close_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Concrete_fence_v1_column_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Concrete_fence_v1_s2_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Concrete_fence_v1_wall_set_v2_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Concrete_fence_v2_Gate_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Concrete_fence_v2_L_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Concrete_fence_v2_S_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Concrete_fence_v2_S_half_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Concrete_fence_v2_end_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Door_Arch_01_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Door_Left_01_TwoSided_m10.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/EastAccessFence_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Electric_box_v2_TwoSided.asset | GLM | — | T0191, T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Floor_01_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Hangar_v1_half_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Hangar_v2_1_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Hangar_v2_2_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Hangar_v2_6_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Hangar_v2_6_door1_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Hangar_v2_6_gate1_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Hangar_v2_6_inside_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Hangar_v2_6_supports_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Hangar_v2_7_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Hangar_v2_7_gate1_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Hangar_v2_7_gate2_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Hangar_v2_7_gate3_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Hangar_v2_7_gate4_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Hangar_v2_7_inside_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Hangar_v2_7_supports_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Hangar_v2_basic_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Hangar_v2_outbuilding1_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Hangar_v2_outbuilding3_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Hangar_v2_outbuilding_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Hangar_v3_basic_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Hangar_v3_outbuilding_1_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Hangar_v3_outbuilding_2_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Hangar_v4_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Hangar_v5_2_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Hangar_v5_4_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Hangar_v5_5_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Hangar_v6_1_TwoSided.asset | GLM | — | T0191, T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Hangar_v6_4_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Hangar_v7_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Industrial_pipe_v1_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Oil_tank_v1_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Oil_tank_v2_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Pipes_set_v1_H_set_v1_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Pipes_set_v1_H_set_v2_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Pipes_set_v1_H_set_v3_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Pipes_set_v1_U_set_v1_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Pipes_set_v1_V_set_v1_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Pipes_set_v1_V_set_v2_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Pipes_set_v1_bend_d_H2_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Pipes_set_v1_bend_d_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Pipes_set_v1_tile_d1_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Pipes_set_v1_tile_d2_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Pipes_set_v1_vent_1_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Pipes_set_v1_vent_2_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Road_block_v1_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/SouthTankPlatformExtension_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Support_set_v1_bridge2_1_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Support_set_v1_bridge2_2_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Support_set_v1_bridge2_B1_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Support_set_v1_bridge2_S1_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Support_set_v1_bridge2_S2_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/UNIConcrete_fence_v1_L_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/UNIConcrete_fence_v1_end_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/UNIConcrete_fence_v1_s_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/UNIConcrete_wall_v1_S_left_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/UNIConcrete_wall_v1_W_tile_1_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Wall_HalfArc_90_02_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/Wall_Simple_01_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Features/World/Generated/TwoSided/WestCourtFenceOpening_TwoSided.asset | G | — | T1016 | Git
Assets/FPS/Scenes/GameScene/LightingData.asset | G | — | T1016 | Git
Assets/FPS/Scenes/GameScene/Lightmap-0_comp_dir.png | - | — | — | Git
Assets/FPS/Scenes/GameScene/Lightmap-0_comp_light.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/Lightmap-0_comp_shadowmask.png | - | — | — | Git
Assets/FPS/Scenes/GameScene/Lightmap-1_comp_dir.png | - | — | — | Git
Assets/FPS/Scenes/GameScene/Lightmap-1_comp_light.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/Lightmap-1_comp_shadowmask.png | - | — | — | Git
Assets/FPS/Scenes/GameScene/Lightmap-2_comp_dir.png | - | — | — | Git
Assets/FPS/Scenes/GameScene/Lightmap-2_comp_light.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/Lightmap-2_comp_shadowmask.png | - | — | — | Git
Assets/FPS/Scenes/GameScene/Lightmap-3_comp_dir.png | - | — | — | Git
Assets/FPS/Scenes/GameScene/Lightmap-3_comp_light.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/Lightmap-3_comp_shadowmask.png | - | — | — | Git
Assets/FPS/Scenes/GameScene/Lightmap-4_comp_dir.png | - | — | — | Git
Assets/FPS/Scenes/GameScene/Lightmap-4_comp_light.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/Lightmap-4_comp_shadowmask.png | - | — | — | Git
Assets/FPS/Scenes/GameScene/ReflectionProbe-0.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/ReflectionProbe-1.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/ReflectionProbe-10.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/ReflectionProbe-11.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/ReflectionProbe-12.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/ReflectionProbe-13.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/ReflectionProbe-14.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/ReflectionProbe-15.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/ReflectionProbe-16.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/ReflectionProbe-17.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/ReflectionProbe-18.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/ReflectionProbe-19.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/ReflectionProbe-2.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/ReflectionProbe-20.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/ReflectionProbe-21.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/ReflectionProbe-22.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/ReflectionProbe-23.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/ReflectionProbe-24.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/ReflectionProbe-25.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/ReflectionProbe-26.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/ReflectionProbe-27.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/ReflectionProbe-28.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/ReflectionProbe-29.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/ReflectionProbe-3.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/ReflectionProbe-30.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/ReflectionProbe-31.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/ReflectionProbe-32.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/ReflectionProbe-33.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/ReflectionProbe-34.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/ReflectionProbe-35.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/ReflectionProbe-36.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/ReflectionProbe-37.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/ReflectionProbe-38.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/ReflectionProbe-39.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/ReflectionProbe-4.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/ReflectionProbe-40.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/ReflectionProbe-41.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/ReflectionProbe-42.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/ReflectionProbe-43.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/ReflectionProbe-44.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/ReflectionProbe-45.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/ReflectionProbe-46.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/ReflectionProbe-5.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/ReflectionProbe-6.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/ReflectionProbe-7.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/ReflectionProbe-8.exr | - | — | — | Git
Assets/FPS/Scenes/GameScene/ReflectionProbe-9.exr | - | — | — | Git
~~~

</details>

<details>
<summary>H — Trực thăng và bản dẫn xuất (28 tệp)</summary>

~~~text
Đường dẫn | Build tĩnh | Độ dài WAV (s) | Dùng bởi | Trạng thái Git
Assets/FPS/Features/World/Content/Vehicles/Helicopters/Mi24/Animations/Brimstone_InsertionEquip.anim | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Vehicles/Helicopters/Mi24/Animations/Clove_InsertionEquip.anim | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Vehicles/Helicopters/Mi24/Animations/DoorClose.anim | G | — | T1002, T1016 | Git
Assets/FPS/Features/World/Content/Vehicles/Helicopters/Mi24/Animations/DoorClosed.anim | - | — | T1002 | Git
Assets/FPS/Features/World/Content/Vehicles/Helicopters/Mi24/Animations/DoorOpen.anim | G | — | T1002, T1016 | Git
Assets/FPS/Features/World/Content/Vehicles/Helicopters/Mi24/Animations/DoorOpened.anim | - | — | T1002 | Git
Assets/FPS/Features/World/Content/Vehicles/Helicopters/Mi24/Animations/Gekko_InsertionEquip.anim | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Vehicles/Helicopters/Mi24/Animations/Mi24_Doors.controller | - | — | T1008 | Git
Assets/FPS/Features/World/Content/Vehicles/Helicopters/Mi24/Animations/Sage_InsertionEquip.anim | G | — | T1016 | Git
Assets/FPS/Features/World/Content/Vehicles/Helicopters/Mi24/Materials/Cabin.mat | G | — | T1006, T1007 | Git
Assets/FPS/Features/World/Content/Vehicles/Helicopters/Mi24/Materials/DoorGlass.mat | G | — | T1006, T1007 | Git
Assets/FPS/Features/World/Content/Vehicles/Helicopters/Mi24/Materials/Fuselage.mat | G | — | T1006, T1007 | Git
Assets/FPS/Features/World/Content/Vehicles/Helicopters/Mi24/Materials/Interior.mat | G | — | T1006, T1007 | Git
Assets/FPS/Features/World/Content/Vehicles/Helicopters/Mi24/Materials/RappelRope.mat | - | — | — | Git
Assets/FPS/Features/World/Content/Vehicles/Helicopters/Mi24/Models/Mi24_DoorAnimated.fbx | - | — | T1008 | Git
Assets/FPS/Features/World/Content/Vehicles/Helicopters/Mi24/Models/Mi24_Insertion.fbx | G | — | T1009, T1016 | Git
Assets/FPS/Features/World/Content/Vehicles/Helicopters/Mi24/Prefabs/Mi24_DoorAnimated.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Vehicles/Helicopters/Mi24/Prefabs/Mi24_Insertion.prefab | - | — | — | Git
Assets/FPS/Features/World/Content/Vehicles/Helicopters/Mi24/Source/Mi24.glb | - | — | — | Git
Assets/FPS/Features/World/Content/Vehicles/Helicopters/Mi24/Textures/tex_0044_0.png | G | — | T1005 | Git
Assets/FPS/Features/World/Content/Vehicles/Helicopters/Mi24/Textures/tex_0044_1.png | - | — | — | Git
Assets/FPS/Features/World/Content/Vehicles/Helicopters/Mi24/Textures/tex_0044_UnitySpecGloss.png | G | — | T1005 | Git
Assets/FPS/Features/World/Content/Vehicles/Helicopters/Mi24/Textures/tex_0045_0.png | G | — | T1004 | Git
Assets/FPS/Features/World/Content/Vehicles/Helicopters/Mi24/Textures/tex_0045_1.png | - | — | — | Git
Assets/FPS/Features/World/Content/Vehicles/Helicopters/Mi24/Textures/tex_0045_UnitySpecGloss.png | G | — | T1004 | Git
Assets/FPS/Features/World/Content/Vehicles/Helicopters/Mi24/Textures/tex_0079_0.png | G | — | T1003 | Git
Assets/FPS/Features/World/Content/Vehicles/Helicopters/Mi24/Textures/tex_0079_1.png | - | — | — | Git
Assets/FPS/Features/World/Content/Vehicles/Helicopters/Mi24/Textures/tex_0079_UnitySpecGloss.png | G | — | T1003 | Git
~~~

</details>

<details>
<summary>UIW — Icon vũ khí (7 tệp)</summary>

~~~text
Đường dẫn | Build tĩnh | Độ dài WAV (s) | Dùng bởi | Trạng thái Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/Selected/Classic.png | GMR | — | T0213 | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/Selected/Warden.png | MR | — | T0200, T0312 | Git
Assets/FPS/Features/UI/Content/Sprites/Survival/Curated/Icons/Weapon_Bucky.png | GMR | — | T0203 | Git
Assets/FPS/Features/UI/Content/Sprites/Survival/Curated/Icons/Weapon_Classic.png | - | — | — | Git
Assets/FPS/Features/UI/Content/Sprites/Survival/Curated/Icons/Weapon_Odin.png | GMR | — | T0229 | Git
Assets/FPS/Features/UI/Content/Sprites/Survival/Curated/Icons/Weapon_Operator.png | GMR | — | T0238 | Git
Assets/FPS/Features/UI/Content/Sprites/Survival/Curated/Icons/Weapon_Vandal.png | GMR | — | T0304 | Git
~~~

</details>

<details>
<summary>U — HUD skin, sprite và atlas (951 tệp)</summary>

~~~text
Đường dẫn | Build tĩnh | Độ dài WAV (s) | Dùng bởi | Trạng thái Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/ADSReflexDot.png | GR | — | T1016 | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/Antidote.png | R | — | — | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/Arrow.png | R | — | — | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/Button.png | GR | — | T1016 | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/ButtonSelected.png | R | — | — | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/Complete.png | GR | — | T1016 | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/File.png | R | — | — | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/Fill.png | GR | — | T0156, T1016 | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/Fire.png | R | — | — | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/Frag.png | R | — | — | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/InventoryBoard.png | R | — | — | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/KeyItem.png | R | — | — | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/Locked.png | R | — | — | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/Medkit.png | R | — | — | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/Mission.png | R | — | — | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/Panel.png | GR | — | T1016 | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/Selected/ActiveKeycap.png | GR | — | T1016 | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/Selected/Antidote.png | GR | — | T1016 | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/Selected/CombatRail.png | GR | — | T1016 | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/Selected/ControlBezel.png | R | — | T0200 | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/Selected/DeviceFooter.png | R | — | T0200 | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/Selected/DeviceHeader.png | R | — | T0200 | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/Selected/Divider.png | R | — | T0200 | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/Selected/Fire.png | GR | — | T1016 | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/Selected/Frag.png | GR | — | T1016 | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/Selected/HoldButton.png | R | — | T0200 | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/Selected/Keycap.png | GLMR | — | T0157, T0158, T0192, T0194, T0196, T0200, T1016, T1017, T1018 | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/Selected/Loadout.png | R | — | T0200 | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/Selected/LockedButton.png | R | — | T0200 | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/Selected/ManifestBezel.png | R | — | T0200 | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/Selected/Medkit.png | GR | — | T1016 | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/Selected/Module.png | R | — | T0200 | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/Selected/ModuleHeader.png | R | — | T0200 | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/Selected/Notice.png | R | — | T0200 | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/Selected/Paper.png | MR | — | T0200, T1018 | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/Selected/PaperArea.png | R | — | T0200 | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/Selected/PaperSheet.jpg | GR | — | T1016 | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/Selected/ReturnKey.png | GR | — | T0200, T1016 | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/Selected/Screen.png | R | — | T0200 | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/Selected/Sidebar.png | R | — | T0200 | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/Selected/Tracker.png | R | — | T0200 | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/Selected/TrackerShade.png | GR | — | T1016 | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/Selected/Vitals.png | R | — | T0200 | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/SelectedTheme.asset | R | — | — | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/Slot.png | R | — | — | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/SlotSelected.png | R | — | — | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/Unavailable.png | R | — | — | Git
Assets/FPS/Features/UI/Content/Sprites/Background/ExperimentFacilityMenu.png | GM | — | T1016, T1018 | Git
Assets/FPS/Features/UI/Content/Sprites/Background/MenuMist.png | M | — | T1018 | Git
Assets/FPS/Features/UI/Content/Sprites/Background/catastrophe.jpg | L | — | T1017 | Git
Assets/FPS/Features/UI/Content/Sprites/Crosshair/Crosshair_01.png | - | — | — | Git
Assets/FPS/Features/UI/Content/Sprites/Crosshair/Crosshair_02.png | - | — | — | Git
Assets/FPS/Features/UI/Content/Sprites/Crosshair/Crosshair_03.png | - | — | — | Git
Assets/FPS/Features/UI/Content/Sprites/Crosshair/Crosshair_04.png | - | — | — | Git
Assets/FPS/Features/UI/Content/Sprites/Crosshair/Crosshair_05.png | - | — | — | Git
Assets/FPS/Features/UI/Content/Sprites/Crosshair/Crosshair_06.png | - | — | — | Git
Assets/FPS/Features/UI/Content/Sprites/Crosshair/Crosshair_07.png | - | — | — | Git
Assets/FPS/Features/UI/Content/Sprites/Crosshair/Crosshair_08.png | - | — | — | Git
Assets/FPS/Features/UI/Content/Sprites/Crosshair/Crosshair_09.png | - | — | — | Git
Assets/FPS/Features/UI/Content/Sprites/Crosshair/Crosshair_10.png | - | — | — | Git
Assets/FPS/Features/UI/Content/Sprites/Crosshair/Crosshair_11.png | - | — | — | Git
Assets/FPS/Features/UI/Content/Sprites/Crosshair/Crosshair_12.png | - | — | — | Git
Assets/FPS/Features/UI/Content/Sprites/Crosshair/Crosshair_13.png | - | — | — | Git
Assets/FPS/Features/UI/Content/Sprites/Crosshair/Crosshair_14.png | - | — | — | Git
Assets/FPS/Features/UI/Content/Sprites/Crosshair/Crosshair_15.png | - | — | — | Git
Assets/FPS/Features/UI/Content/Sprites/Crosshair/Crosshair_16.png | - | — | — | Git
Assets/FPS/Features/UI/Content/Sprites/Crosshair/Crosshair_17.png | - | — | — | Git
Assets/FPS/Features/UI/Content/Sprites/Crosshair/Crosshair_18.png | - | — | — | Git
Assets/FPS/Features/UI/Content/Sprites/Crosshair/Crosshair_19.png | - | — | — | Git
Assets/FPS/Features/UI/Content/Sprites/Crosshair/Crosshair_20.png | - | — | — | Git
Assets/FPS/Features/UI/Content/Sprites/Crosshair/Crosshair_21.png | - | — | — | Git
Assets/FPS/Features/UI/Content/Sprites/Crosshair/Crosshair_22.png | - | — | — | Git
Assets/FPS/Features/UI/Content/Sprites/Crosshair/Crosshair_23.png | - | — | — | Git
Assets/FPS/Features/UI/Content/Sprites/Crosshair/Crosshair_24.png | - | — | — | Git
Assets/FPS/Features/UI/Content/Sprites/Crosshair/Crosshair_25.png | - | — | — | Git
Assets/FPS/Features/UI/Content/Sprites/Crosshair/Crosshair_26.png | - | — | — | Git
Assets/FPS/Features/UI/Content/Sprites/Crosshair/Crosshair_27.png | - | — | — | Git
Assets/FPS/Features/UI/Content/Sprites/FPS Icons Pack/Dark Theme/Dark theme spritesheet 1.png | - | — | — | Git
Assets/FPS/Features/UI/Content/Sprites/FPS Icons Pack/Dark Theme/Dark theme spritesheet 2.png | - | — | T0314, T0315 | Git
Assets/FPS/Features/UI/Content/Sprites/FPS Icons Pack/Light Theme/Light theme spritesheet 1.png | - | — | — | Git
Assets/FPS/Features/UI/Content/Sprites/FPS Icons Pack/Light Theme/Light theme spritesheet 2.png | - | — | — | Git
Assets/FPS/Features/UI/Content/Sprites/Survival/Curated/Effects/BloodEdge.png | - | — | — | Git
Assets/FPS/Features/UI/Content/Sprites/Survival/Curated/Icons/Biohazard.png | G | — | T1016 | Git
Assets/FPS/Features/UI/Content/Sprites/Survival/Curated/Icons/Grenade.png | G | — | T1016 | Git
Assets/FPS/Features/UI/Content/Sprites/Survival/Curated/Icons/Health.png | G | — | T1016 | Git
Assets/FPS/Features/UI/Content/Sprites/Survival/Curated/Icons/Items/AntidoteVial.png | - | — | — | Git
Assets/FPS/Features/UI/Content/Sprites/Survival/Curated/Icons/Items/FragGrenade.png | - | — | — | Git
Assets/FPS/Features/UI/Content/Sprites/Survival/Curated/Icons/Items/InfectionSuppressor.png | - | — | — | Git
Assets/FPS/Features/UI/Content/Sprites/Survival/Curated/Icons/Items/Medkit.png | - | — | — | Git
Assets/FPS/Features/UI/Content/Sprites/Survival/Curated/Icons/Mission/B2Keycard.png | G | — | T0668 | Git
Assets/FPS/Features/UI/Content/Sprites/Survival/Curated/Icons/Mission/EvidenceHardCase.png | G | — | T0668 | Git
Assets/FPS/Features/UI/Content/Sprites/Survival/Curated/Icons/Mission/MissionDocument.png | G | — | T0668 | Git
Assets/FPS/Features/UI/Content/Sprites/Survival/Curated/Icons/Mission/ServiceFuseK1.png | G | — | T0668 | Git
Assets/FPS/Features/UI/Content/Sprites/Survival/HudShade.png | - | — | — | Git
Assets/FPS/Features/UI/Content/Sprites/Survival/NavigationShade.png | GLM | — | T0192, T0194, T1016, T1017, T1018 | Git
Assets/FPS/Features/UI/Content/Sprites/Survival/SolidFill.png | - | — | — | Git
Assets/FPS/Features/UI/Content/Sprites/Survival/SurfaceWear.png | GLM | — | T0194, T1016, T1017, T1018 | Git
Assets/FPS/Features/UI/Content/Sprites/Survival/WornRule.png | GLM | — | T0194, T1016, T1017, T1018 | Git
Assets/FPS/Features/UI/Content/Sprites/bulllet_hole.mat | - | — | — | Git
Assets/FPS/Features/UI/Content/Sprites/bulllet_hole.png | - | — | T0201 | Git
Assets/ThirdParty/Imported/ProjectSettingsPack/Font/Xolonium-Bold-DYNAMIC.otf | L | — | T1034 | Git
Assets/ThirdParty/Imported/ProjectSettingsPack/Font/Xolonium-Bold.otf | L | — | T1035 | Git
Assets/ThirdParty/Imported/ProjectSettingsPack/Resources/backgrounds/dark.png | R | — | — | Git
Assets/ThirdParty/Imported/ProjectSettingsPack/Resources/backgrounds/dark_hover.png | R | — | — | Git
Assets/ThirdParty/Imported/ProjectSettingsPack/Resources/backgrounds/light.png | R | — | — | Git
Assets/ThirdParty/Imported/ProjectSettingsPack/Resources/backgrounds/light_hover.png | R | — | — | Git
Assets/ThirdParty/Imported/ProjectSettingsPack/Resources/icons/mc_arrow_down.png | GLMR | — | T0194, T1017 | Git
Assets/ThirdParty/Imported/ProjectSettingsPack/Resources/icons/mc_arrow_right.png | R | — | — | Git
Assets/ThirdParty/Imported/ProjectSettingsPack/Resources/icons/mc_controller.png | R | — | — | Git
Assets/ThirdParty/Imported/ProjectSettingsPack/Resources/icons/mc_download.png | R | — | — | Git
Assets/ThirdParty/Imported/ProjectSettingsPack/Resources/icons/mc_group.png | R | — | — | Git
Assets/ThirdParty/Imported/ProjectSettingsPack/Resources/icons/mc_input.png | R | — | — | Git
Assets/ThirdParty/Imported/ProjectSettingsPack/Resources/icons/mc_plus.png | R | — | — | Git
Assets/ThirdParty/Imported/ProjectSettingsPack/Resources/icons/mc_refresh.png | R | — | — | Git
Assets/ThirdParty/Imported/ProjectSettingsPack/Resources/icons/mc_save.png | R | — | — | Git
Assets/ThirdParty/Imported/ProjectSettingsPack/Resources/icons/mc_server.png | R | — | — | Git
Assets/ThirdParty/Imported/ProjectSettingsPack/Resources/icons/mc_settings.png | R | — | — | Git
Assets/ThirdParty/Imported/ProjectSettingsPack/Resources/icons/mc_upload.png | R | — | — | Git
Assets/ThirdParty/Imported/ProjectSettingsPack/Texture2D/ButtonBackground.png | - | — | T1069 | Git
Assets/ThirdParty/Imported/ProjectSettingsPack/Texture2D/DE2_menu_main_01Background.png | - | — | — | Git
Assets/ThirdParty/Imported/ProjectSettingsPack/Texture2D/MenuButton1.png | GLM | — | T1265 | Git
Assets/ThirdParty/Imported/ProjectSettingsPack/Texture2D/MenuButton2.png | - | — | T1266 | Git
Assets/ThirdParty/Imported/ProjectSettingsPack/Texture2D/MenuButton3.png | - | — | T1267 | Git
Assets/ThirdParty/Imported/ProjectSettingsPack/Texture2D/MenuButton4.png | - | — | T1268 | Git
Assets/ThirdParty/Imported/ProjectSettingsPack/Texture2D/MenuButton5.png | - | — | T1269 | Git
Assets/ThirdParty/Imported/ProjectSettingsPack/Texture2D/MenuButtonSelected1.png | GLM | — | T1270 | Git
Assets/ThirdParty/Imported/ProjectSettingsPack/Texture2D/MenuButtonSelected2.png | - | — | T1271 | Git
Assets/ThirdParty/Imported/ProjectSettingsPack/Texture2D/MenuButtonSelected3.png | - | — | T1272 | Git
Assets/ThirdParty/Imported/ProjectSettingsPack/Texture2D/MenuButtonSelected4.png | - | — | T1273 | Git
Assets/ThirdParty/Imported/ProjectSettingsPack/Texture2D/MenuButtonSelected5.png | - | — | T1274 | Git
Assets/ThirdParty/Imported/ProjectSettingsPack/Texture2D/SpriteAtlasTexture-ChatIcons (Group 0)-256x512-fmt5.png | - | — | T1043, T1046, T1047, T1048, T1055, T1056, T1062, T1063, T1074, T1075, T1096, T1099, T1117, T1118, T1124, T1125, T1136, T1139, T1140, T1141, T1187, T1188, T1195, T1213, T1214, T1215, T1218, T1219, T1259, T1277, T1293, T1294, T1295, T1313, T1314, T1315, T1316, T1318, T1319, T1322, T1327, T1398, T1401, T1417, T1418, T1420, T1462, T1471, T1472, T1473, T1474, T1481, T1486, T1487, T1642 | Git
Assets/ThirdParty/Imported/ProjectSettingsPack/Texture2D/SpriteAtlasTexture-_C16_HUD (Group 1)-1024x1024-fmt12.png | - | — | T1104, T1105, T1106, T1107, T1108, T1109, T1119, T1183, T1184, T1185, T1186, T1403, T1404, T1405, T1406, T1407, T1636, T1649, T1656, T1658, T1659, T1660, T1661, T1663, T1665, T1667, T1669, T1670, T1671, T1672, T1676, T1679, T1680, T1681, T1684, T1686, T1687, T1688, T1689, T1690, T1695, T1696, T1697, T1703, T1704 | Git
Assets/ThirdParty/Imported/ProjectSettingsPack/Texture2D/WhiteCross.png | - | — | T1638 | Git
Assets/ThirdParty/Imported/ProjectSettingsPack/Texture2D/WindowFrameBackground.png | - | — | — | Git
Assets/ThirdParty/Imported/ProjectSettingsPack/Texture2D/WindowWeaponFrameBackground.png | - | — | — | Git
Assets/ThirdParty/Imported/ProjectSettingsPack/Texture2D/background lines.png | M | — | T1018 | Git
Assets/ThirdParty/UIKit/Fonts/Xolonium-Bold SDF.asset | L | — | T0193 | Git
Assets/ThirdParty/UIKit/Sprites/AbilitiesIcon.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/AbilityMarker.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/AchievementFrame.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/AchievementFrameAward.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/AchievementFrameAwardCircle.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/AchievementFrameBlocker.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/AchievementsBackground.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Ak48.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/AlphaBar.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/AmmoIcon.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Anarchy.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Axe.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/AxeKhaki.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Back_star.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Back_store.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Back_upgrade.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Background.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/BackgroundFrame.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/BadFlyLogo.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/BioRifle1.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/BioRifle2.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/BlackBackground.asset | L | — | T1017 | Git
Assets/ThirdParty/UIKit/Sprites/Blocker_0.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/BloodBorderTB.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Bluebar.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/BonusIcon.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Bow.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Boxer.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/BronzeStar.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Button1.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Button2.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Button3.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Button4.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ButtonBackground.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ButtonBackground_0.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ButtonFrame.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Buttons_Exit.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Buttons_Reset.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Carabine.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Chainsaw.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/CharBackground.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/CharFrame.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Checkbox_Back.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Checkbox_Sign.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Checkmark.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Circle1.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Circle2.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/CircleBackground.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/CircleCenter.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ClassIcon.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/CodexButton.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/CollectibleAlloys.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/CollectibleMicrochips.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/CollectibleMicromanip.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/CollectibleNanotubes.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/CollectibleParts.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/CollectibleScon.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Combo_Back.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Combo_ExpandedBack.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ComingSoon.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Commando.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/CraftIcon.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/CreditIcon.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Crossbow.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/CrystalIcon.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/CursorActive.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/CursorRing.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/DE2Logo.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/DataIcons_Bonus.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/DataIcons_Effect.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/DataIcons_Empty.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/DataIcons_HP.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/DataIcons_Power.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/DataIcons_Stamina.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/DataRow.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/DavisIcon.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/DeadEffectLogo.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Destroyer.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/DisplayReflection.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/DnaIcon.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Dreadnought.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Element.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Elite.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/EmptyCircle.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/EquipIcon.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/EquipWindow.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Exit_0.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Exit_1.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Explosion_0.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Felina.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/FingerAni_circle.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/FingerAni_label1.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/FingerAni_label2.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/FingerAni_label3.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/FingerAni_label4.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Fingerprint.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/FingerprintPoint.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/FlashLight_Body.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/FlashLight_Light.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/FovReductor2.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/FragGrenade.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Frame.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/FramePercentage.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Fusion1.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Fusion2.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/GaussPistol.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/GearShopIcon.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/GeneralIcon.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/GenericButton.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/GenericButton_0.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/GenericWindow.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Generic_01.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Generic_03.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Generic_04.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Generic_08.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/GoldStar.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/GunShopIcon.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/GunnarImage2.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/HTCVive_movement.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/HTCVive_side0.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/HTCVive_side1.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/HTCVive_side2.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/HTCVive_top0.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/HTCVive_top1.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/HTCVive_top2.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Hacking_FieldBackground.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Hacking_Icons_S1.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Hacking_Icons_S10.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Hacking_Icons_S11.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Hacking_Icons_S12.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Hacking_Icons_S13.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Hacking_Icons_S14.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Hacking_Icons_S15.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Hacking_Icons_S2.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Hacking_Icons_S3.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Hacking_Icons_S4.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Hacking_Icons_S5.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Hacking_Icons_S6.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Hacking_Icons_S7.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Hacking_Icons_S8.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Hacking_Icons_S9.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Hacking_Selector.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Hacking_exclamation.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Hacking_panelBackground.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Hacking_smallCircle.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Hacking_timerCircle.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Hand.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Hazards_Biohazard.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Hazards_Blood.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Hazards_Exclamation.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Hazards_Nuclear.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Headshot.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/HeavyMachineGun.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/HelpIcon.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/HelpWindow.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/HelpWindow_0.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/INNER CIRCLE_Layer 30.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/INNER CIRCLE_red center light.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/INNER CIRCLE_red circle light.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/IceAxe.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/IconBackground.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ImplantShopIcon.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/InfoMiniIcon.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/InfoMiniIcon2.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Inner_Circle.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Inner_CircleLight.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Inner_Light.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/IosLogo.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Item.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/JaneIcon.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/JaneImage2.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/KEYPAD_Arrow.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/KEYPAD_backspaceIcon.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/KEYPAD_bitBg.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/KEYPAD_circle.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/KEYPAD_powerIcon.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/KEYPAD_smallBg.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Katana1.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Katana2.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Katana3.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/KayIcon.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/KayImage2.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Knife.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/KnifeClean.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/LARGE CIRCLE_Layer 21 copy.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/LARGE CIRCLE_Layer 24.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/LARGE CIRCLE_Layer 25.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/LARGE CIRCLE_Layer 29 copy.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Large_Circle.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Large_Light.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Layer 30.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/LevelIcon.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/LevelUpBackground.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/LevelUpCredits.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/LevelUpSkills.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/LevelUpUnlock.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Lights_Engine.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Lights_blockLight.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Lights_isoLight.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Lights_lightRow.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Lights_lightRow2.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Lights_lightShaft.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Lights_moduleLight.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Lights_tinyLight.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Lights_windowsBack.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Lights_windowsFront.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Lights_winlight6.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Lights_winlights.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Lights_winlights2.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Lights_winlights3.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Lights_winlights4.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Lights_winlights5.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Lights_winlights7.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Lights_winlights8.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Lights_winlights9.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/LinePart.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/LinePartVert.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/LoadingIcon.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Lobby_BlueBlock.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Lobby_DividerSingle.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Lobby_DoubleDividerWhite.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Lobby_PlayerSlot.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/LockIcon.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/M1912.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/MEDIUM CIRCLE_Layer 21 copy 2.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/MEDIUM CIRCLE_Layer 25 copy.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/MEDIUM CIRCLE_Layer 29 copy 3.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/MENU_ButtonInside.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/MapArrow.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/MenuButton1.asset | GLM | — | T1016, T1017, T1018 | Git
Assets/ThirdParty/UIKit/Sprites/MenuButton2.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/MenuButton3.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/MenuButton4.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/MenuButton5.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/MenuButtonSelected1.asset | GLM | — | T1016, T1017, T1018 | Git
Assets/ThirdParty/UIKit/Sprites/MenuButtonSelected2.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/MenuButtonSelected3.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/MenuButtonSelected4.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/MenuButtonSelected5.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/MeridianIcon.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/MeridianLogo.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Minigun.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/MissionIcon.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/MissionIcons_biohazard.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/MissionIcons_daily.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/MissionIcons_generic.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/MissionIcons_heritage.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/MissionIcons_hunter.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/MissionIcons_story.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/MissionIcons_survive.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/MissionIcons_weekly.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/MissionStartIcon.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/MissionWindow_MERIDIANlogo.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/MissionWindow_coopIco.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/MissionWindow_dividerBar.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/MissionWindow_inviteFriends.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/MissionWindow_missionReward.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Mjolnir.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Morbid.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Mutagenic.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/NewGameBackground.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/NpcIcon.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/NvidiaLogo.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Oblivion.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Oculus_front1.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Oculus_front1_r.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Oculus_top1.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Oculus_top1_r.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Oculus_top4.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Oculus_top4_r.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Oculus_top5.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Oculus_top5_r.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Oculus_updown.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Oculus_updown_r.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Onyx.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Overlord.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Overseer.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Paralyzer.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Peacemaker.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Peacemaker2.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Plasma.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Pointer.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Purity.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/RemShotgun.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Reset.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/RewardFrame.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/RifleGun.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/RoundedWhite.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/SMALL CIRCLE_Layer 21 copy 3.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/SMALL CIRCLE_Layer 25 copy 2.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/SMALL CIRCLE_Layer 29 copy 4.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/SawedShotgun.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ScannerBar.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ScannerBlock.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ScannerBlock1.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ScannerBlock2.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/SelectedItem.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Selector_Arrow.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Selector_ArrowWhite.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Selector_Background.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Serum.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_AftEvaPlatform.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_Antennas.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_BowStorage.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_Bridge.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_CaptainsQuarters.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_Cargo.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_Cargo2.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_Cargo3.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_CargoBay.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_CommCenter.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_CommonArea.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_CompleteShip.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_CompleteShipPart2.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_ConstructionSupplies.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_DTox.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_DecontaminationZone.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_DockingThrusters.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_DockingThrusters2.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_EngineRoom.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_EvaPlatform.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_Factory.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_FrontPanels.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_FrontSensors.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_Garden1.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_Garden2.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_Garden3.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_GravityModule.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_GravityModule2.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_Hangar.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_HibernationQ.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_HumanStorage.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_InnerNet.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_Jet.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_JetLift.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_JetlLiftPart2.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_LandingBay.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_LearningCenter.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_Medical.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_Misc1.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_Misc2.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_Misc3.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_ObservationDeck.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_Panels.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_PropulsionCore.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_Reactor.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_ResearchLabs.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_Security.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_SensorBlock.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_ShieldGenerator.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_SpaceCarrier.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_Storage.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_Storage2.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_Storage3.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_Supplies.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_Supplies2.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_Supplies3.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_SystemCore.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_Waste.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_WeaponSystem.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_WeaponSystems.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShipMap_ZeroLabs.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShockGrenade.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShopIcon.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShopItemsIcon.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/ShotgunRemington.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Shuriken.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/SideBar_credits.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/SideBar_crystals.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/SideBar_experience.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/SideBar_inv.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/SideBar_level.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/SilverStar.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Skeleton.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/SkillSelected.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Slayer.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/SliderKnob.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/SliderKnobVert.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Slider_Background.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Slider_Handle.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Slider_SlideArea.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/SmashWeston.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Solaris.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/SoldierBackground.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Spassitel.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/SpecialIcon.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Splash1.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Splash2.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Splash3.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Splash4.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Star.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/StarMap_MiniMoonIcon.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/StarMap_Planet.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/StarMap_PlanetIcon.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/StarMap_Star.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/StarMap_Star2.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/StarMap_Star3.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/StarMap_Star3Frame.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/StarMap_Star4.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/StarMap_Star4Frame.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/StarMap_Star5.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/StarMap_Star5Frame.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Star_0.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/StickButton.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/StoreIcon.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Story_01Awakening.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Story_02GetMinikin.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Story_03TrainEscape.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Story_04BiotechDevice.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Story_05OxygenFix.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Story_06LifeExperiment.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Story_07MissionComponents.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Story_08WaterSupply.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Story_09WagnerLab.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Story_10WagnerPort.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Story_11FindWayOut.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Story_12GetConnected.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Story_13ServerTakeover.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Story_14ReactorBattery.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Story_15ReviveRazor.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Story_16BaseDefense.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Story_17HangarSabotage.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Story_18DroneChip.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Story_19SuperSoldier.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Story_20TheEnd.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Story_Locked.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Suicide.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Survival_01.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Survival_02.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Survival_03.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Survival_04.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Survival_05.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Survival_06.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Survival_07.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Survival_08.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Sword01.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Sword02.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Synergy.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Talvar.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/TextFrameLeft.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/TextFrameRight.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/TextGradient.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/TextGradient2.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/TitleLine.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/TitleLineStart.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Trapmine.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/TrippleHex.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/UnlockPointIcon.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/UpgradePointIcon.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Valve.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Venom.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Venom2.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/VertSlider_Background.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/VertSlider_Handle.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Acc1A.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Acc1B.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Acc1N.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Acc2A.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Acc2B.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Acc2N.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Acc3A.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Acc3B.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Acc3N.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Acc4A.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Acc4B.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Acc4N.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Acc5A.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Acc5B.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Acc5N.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Acc6A.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Acc6B.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Acc6N.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Acc7A.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Acc7B.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Acc7N.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Acc8A.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Acc8B.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Acc8N.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Codex1A.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Codex1B.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Codex1N.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Codex2A.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Codex2B.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Codex2N.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Codex3A.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Codex3B.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Codex3N.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Codex4A.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Codex4B.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Codex4N.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Codex5A.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Codex5B.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Codex5N.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Damage1A.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Damage1B.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Damage1N.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Damage2A.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Damage2B.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Damage2N.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Damage3A.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Damage3B.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Damage3N.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Damage4A.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Damage4B.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Damage4N.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Damage5A.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Damage5B.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Damage5N.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Damage6A.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Damage6B.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Damage6N.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Damage7A.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Damage7B.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Damage7N.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Damage8A.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Damage8B.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Damage8N.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Mag1A.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Mag1B.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Mag1N.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Mag2A.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Mag2B.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Mag2N.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Mag3A.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Mag3B.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Mag3N.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Mag4A.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Mag4B.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Mag4N.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Mag5A.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Mag5B.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Mag5N.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Mag6A.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Mag6B.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Mag6N.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Mag7A.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Mag7B.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Mag7N.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Mag8A.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Mag8B.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Mag8N.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Pierce1A.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Pierce1B.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Pierce1N.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Pierce2A.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Pierce2B.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Pierce2N.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Pierce3A.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Pierce3B.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Pierce3N.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Pierce4A.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Pierce4B.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Pierce4N.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Pierce5A.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Pierce5B.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Pierce5N.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Reload1A.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Reload1B.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Reload1N.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Reload2A.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Reload2B.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Reload2N.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Reload3A.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Reload3B.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Reload3N.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Reload4A.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Reload4B.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Reload4N.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Reload5A.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Reload5B.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Reload5N.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Str1A.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Str1B.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Str1N.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Str2A.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Str2B.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Str2N.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Str3A.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Str3B.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Str3N.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Str4A.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Str4B.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Str4N.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Str5A.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Str5B.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Str5N.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Str6A.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Str6B.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Str6N.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Str7A.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Str7B.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Str7N.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Str8A.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Str8B.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Str8N.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeaponBagIcon.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeaponEquip.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeaponIcon.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WeaponUpgradeIcon.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WhiteAlphaBorder.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WhiteAlphaBorder_0.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WhiteBorder.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WhiteCross.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WhiteFrame.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WhiteFrameThin.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/White_Ability.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/Winchester.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WindowBackground.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WindowFrame.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/WindowFrameHeader.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/XandriaIcon.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/XandriaImage2.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/abilityHover.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/aim.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/arrow.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/backButton_Back.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/bar.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/bigEffect.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/blocker stin.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/blocker.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/crouch.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/effect.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/enemyHealthBar.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/enemyHealthBarBackground.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/exit.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/explosion.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/facebook.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/flashlight.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/frame_0.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/infinity.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/info.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/interaction.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/kabel.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/leaveGun.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/leftHUD_background.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/leftHUD_help.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/leftHUD_pause.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/lines display.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/lowbar.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/medal_zalozka_ikona.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/melee.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/moregames_frame.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/moregames_frame_selected.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/moveJoystick.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/nextWeapon.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/objectiveIcon.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/options_frame.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/options_frame_selected.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/paralyzerCross.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/pointer_0.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/prevWeapon.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/reload.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/rightHUD_ammoIcon.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/rightHUD_background.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/shot.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/slot.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/specialAbility.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/specialAbility2.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/stin.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/subMenu.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/turnLeft.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/turnRight.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/upbar.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/valve lock L_Layer 15.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/valve lock L_Layer 17 copy.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/valve lock R_Layer 15.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/valve lock R_Layer 17 copy.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/whiteCircle.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/whiteDot.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/white_GameHUD.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Sprites/www.asset | - | — | — | Git
Assets/ThirdParty/UIKit/Textures/AchievementFrameAward.png | - | — | T1039 | Git
Assets/ThirdParty/UIKit/Textures/AlphaBar.png | - | — | T1044 | Git
Assets/ThirdParty/UIKit/Textures/BadFlyLogo.png | - | — | T1054 | Git
Assets/ThirdParty/UIKit/Textures/BlackBackground.png | L | — | T1057 | Git
Assets/ThirdParty/UIKit/Textures/Blocker.png | - | — | T1058 | Git
Assets/ThirdParty/UIKit/Textures/Circle1.png | - | — | T1081 | Git
Assets/ThirdParty/UIKit/Textures/Circle2.png | - | — | T1082 | Git
Assets/ThirdParty/UIKit/Textures/CollectibleAlloys.png | - | — | T1087 | Git
Assets/ThirdParty/UIKit/Textures/CollectibleMicrochips.png | - | — | T1088 | Git
Assets/ThirdParty/UIKit/Textures/CollectibleMicromanip.png | - | — | T1089 | Git
Assets/ThirdParty/UIKit/Textures/CollectibleNanotubes.png | - | — | T1090 | Git
Assets/ThirdParty/UIKit/Textures/CollectibleParts.png | - | — | T1091 | Git
Assets/ThirdParty/UIKit/Textures/CollectibleScon.png | - | — | T1092 | Git
Assets/ThirdParty/UIKit/Textures/ComingSoon.png | - | — | T1095 | Git
Assets/ThirdParty/UIKit/Textures/CursorActive.png | - | — | T1101 | Git
Assets/ThirdParty/UIKit/Textures/CursorRing.png | - | — | T1102 | Git
Assets/ThirdParty/UIKit/Textures/DE2Logo.png | - | — | T1103 | Git
Assets/ThirdParty/UIKit/Textures/DeadEffectLogo.png | - | — | T1112 | Git
Assets/ThirdParty/UIKit/Textures/Exit.png | - | — | T1122 | Git
Assets/ThirdParty/UIKit/Textures/FlashLight_0.png | - | — | T1133, T1134 | Git
Assets/ThirdParty/UIKit/Textures/FovReductor2.png | - | — | T1135 | Git
Assets/ThirdParty/UIKit/Textures/Frame.png | - | — | T1137 | Git
Assets/ThirdParty/UIKit/Textures/GunnarImage2.png | - | — | T1153 | Git
Assets/ThirdParty/UIKit/Textures/HTCVive_movement.png | - | — | T1154 | Git
Assets/ThirdParty/UIKit/Textures/HTCVive_side0.png | - | — | T1155 | Git
Assets/ThirdParty/UIKit/Textures/HTCVive_side1.png | - | — | T1156 | Git
Assets/ThirdParty/UIKit/Textures/HTCVive_side2.png | - | — | T1157 | Git
Assets/ThirdParty/UIKit/Textures/HTCVive_top0.png | - | — | T1158 | Git
Assets/ThirdParty/UIKit/Textures/HTCVive_top1.png | - | — | T1159 | Git
Assets/ThirdParty/UIKit/Textures/HTCVive_top2.png | - | — | T1160 | Git
Assets/ThirdParty/UIKit/Textures/HelpWindow.png | - | — | T1191 | Git
Assets/ThirdParty/UIKit/Textures/Inner_Circle.png | - | — | T1200 | Git
Assets/ThirdParty/UIKit/Textures/Inner_CircleLight.png | - | — | T1201 | Git
Assets/ThirdParty/UIKit/Textures/Inner_Light.png | - | — | T1202 | Git
Assets/ThirdParty/UIKit/Textures/IosLogo.png | - | — | T1203 | Git
Assets/ThirdParty/UIKit/Textures/JaneImage2.png | - | — | T1206 | Git
Assets/ThirdParty/UIKit/Textures/KayImage2.png | - | — | T1217 | Git
Assets/ThirdParty/UIKit/Textures/Large_Circle.png | - | — | T1224 | Git
Assets/ThirdParty/UIKit/Textures/Large_Light.png | - | — | T1225 | Git
Assets/ThirdParty/UIKit/Textures/Layer 30.png | - | — | T1226 | Git
Assets/ThirdParty/UIKit/Textures/Lights_tinyLight.png | - | — | T1239 | Git
Assets/ThirdParty/UIKit/Textures/LinePartVert.png | - | — | T1252 | Git
Assets/ThirdParty/UIKit/Textures/LoadingIcon.png | - | — | T1253 | Git
Assets/ThirdParty/UIKit/Textures/MapArrow.png | - | — | T1264 | Git
Assets/ThirdParty/UIKit/Textures/MenuButton1.png | - | — | — | Git
Assets/ThirdParty/UIKit/Textures/MenuButton3.png | - | — | — | Git
Assets/ThirdParty/UIKit/Textures/MenuButtonSelected2.png | - | — | — | Git
Assets/ThirdParty/UIKit/Textures/MenuButtonSelected3.png | - | — | — | Git
Assets/ThirdParty/UIKit/Textures/MenuButtonSelected4.png | - | — | — | Git
Assets/ThirdParty/UIKit/Textures/MenuButtonSelected5.png | - | — | — | Git
Assets/ThirdParty/UIKit/Textures/NpcIcon.png | - | — | T1297 | Git
Assets/ThirdParty/UIKit/Textures/NvidiaLogo.png | - | — | T1298 | Git
Assets/ThirdParty/UIKit/Textures/Oculus_front1.png | - | — | T1300 | Git
Assets/ThirdParty/UIKit/Textures/Oculus_front1_r.png | - | — | T1301 | Git
Assets/ThirdParty/UIKit/Textures/Oculus_top1.png | - | — | T1302 | Git
Assets/ThirdParty/UIKit/Textures/Oculus_top1_r.png | - | — | T1303 | Git
Assets/ThirdParty/UIKit/Textures/Oculus_top4.png | - | — | T1304 | Git
Assets/ThirdParty/UIKit/Textures/Oculus_top4_r.png | - | — | T1305 | Git
Assets/ThirdParty/UIKit/Textures/Oculus_top5.png | - | — | T1306 | Git
Assets/ThirdParty/UIKit/Textures/Oculus_top5_r.png | - | — | T1307 | Git
Assets/ThirdParty/UIKit/Textures/Oculus_updown.png | - | — | T1308 | Git
Assets/ThirdParty/UIKit/Textures/Oculus_updown_r.png | - | — | T1309 | Git
Assets/ThirdParty/UIKit/Textures/SpriteAtlasTexture-BloodFX-1024x1024-fmt12.png | - | — | T1059, T1182, T1422, T1423, T1424, T1425 | Git
Assets/ThirdParty/UIKit/Textures/SpriteAtlasTexture-ChatIcons (Group 1)-128x64-fmt12.png | - | — | T1299, T1310, T1402 | Git
Assets/ThirdParty/UIKit/Textures/SpriteAtlasTexture-CircularLock (Group 0)-2048x2048-fmt12.png | - | — | T1220 | Git
Assets/ThirdParty/UIKit/Textures/SpriteAtlasTexture-CircularLock (Group 0)-2048x2048-fmt12_0.png | - | — | T1260 | Git
Assets/ThirdParty/UIKit/Textures/SpriteAtlasTexture-CircularLock (Group 0)-2048x2048-fmt12_1.png | - | — | T1192, T1193, T1194, T1654, T1655 | Git
Assets/ThirdParty/UIKit/Textures/SpriteAtlasTexture-CircularLock (Group 0)-2048x2048-fmt12_2.png | - | — | T1221, T1222, T1223, T1261, T1262, T1324, T1325, T1326, T1699, T1700, T1701, T1702 | Git
Assets/ThirdParty/UIKit/Textures/SpriteAtlasTexture-CircularLock (Group 1)-2048x2048-fmt10.png | - | — | T1052 | Git
Assets/ThirdParty/UIKit/Textures/SpriteAtlasTexture-CommonMinigame (Group 0)-1024x512-fmt12.png | - | — | T1114, T1190, T1204, T1251, T1412, T1413, T1439, T1653, T1657, T1685 | Git
Assets/ThirdParty/UIKit/Textures/SpriteAtlasTexture-CommonMinigame (Group 1)-512x512-fmt2.png | - | — | T1123, T1320 | Git
Assets/ThirdParty/UIKit/Textures/SpriteAtlasTexture-DialogueMenu (Group 0)-512x512-fmt12.png | - | — | T1036, T1142, T1152, T1189, T1197, T1287 | Git
Assets/ThirdParty/UIKit/Textures/SpriteAtlasTexture-GameMap (Group 0)-2048x2048-fmt5.png | - | — | T1279, T1281, T1283, T1285, T1286, T1337, T1339, T1341, T1342, T1343, T1344, T1345, T1346, T1347, T1350, T1351, T1352, T1355, T1356, T1358, T1360, T1361, T1362, T1365, T1366, T1367, T1368, T1369, T1370, T1371, T1372, T1373, T1375, T1376, T1377, T1378, T1379, T1380, T1381, T1382, T1383, T1387, T1388, T1389, T1390, T1391, T1392, T1393, T1394, T1396, T1397 | Git
Assets/ThirdParty/UIKit/Textures/SpriteAtlasTexture-GameMap (Group 0)-512x1024-fmt5.png | - | — | T1280, T1282, T1284, T1288, T1289, T1290, T1291, T1292, T1338, T1340, T1353, T1354, T1357, T1359, T1363, T1364, T1374, T1384, T1385, T1386, T1395 | Git
Assets/ThirdParty/UIKit/Textures/SpriteAtlasTexture-GameMap (Group 1)-2048x2048-fmt12.png | - | — | T1348, T1349 | Git
Assets/ThirdParty/UIKit/Textures/SpriteAtlasTexture-GameMap (Group 1)-2048x2048-fmt12_0.png | - | — | T1053, T1138, T1147, T1148, T1149, T1150, T1232, T1233, T1234, T1235, T1236, T1237, T1238, T1240, T1241, T1242, T1243, T1244, T1245, T1246, T1247, T1248, T1249, T1250, T1254, T1255, T1256, T1257, T1427, T1428, T1429, T1430, T1431, T1432, T1433, T1434, T1435, T1436, T1437, T1441, T1442, T1443, T1444, T1445, T1446, T1447, T1448, T1449, T1450, T1451, T1452, T1453, T1454, T1455, T1456, T1457, T1458, T1459, T1460, T1461, T1463, T1464, T1465, T1466, T1467, T1468, T1469, T1470 | Git
Assets/ThirdParty/UIKit/Textures/SpriteAtlasTexture-Hacking-2048x2048-fmt5.png | - | — | T1072, T1073, T1161, T1162, T1163, T1164, T1165, T1166, T1167, T1168, T1169, T1170, T1171, T1172, T1173, T1174, T1175, T1176, T1177, T1178, T1179, T1180, T1181, T1207, T1208, T1209, T1210, T1211, T1212 | Git
Assets/ThirdParty/UIKit/Textures/SpriteAtlasTexture-LoginScreen-1024x512-fmt5.png | - | — | T1263 | Git
Assets/ThirdParty/UIKit/Textures/SpriteAtlasTexture-MinikinMinigame-1024x512-fmt12.png | - | — | T1115, T1317, T1336, T1409 | Git
Assets/ThirdParty/UIKit/Textures/SpriteAtlasTexture-MissionStats (Group 0)-1024x1024-fmt5.png | - | — | T1038, T1040, T1041, T1064, T1070, T1071, T1110, T1151, T1196, T1228, T1229, T1230, T1231, T1276, T1278, T1408 | Git
Assets/ThirdParty/UIKit/Textures/SpriteAtlasTexture-MissionStats (Group 1)-1024x256-fmt12.png | - | — | T1321, T1438 | Git
Assets/ThirdParty/UIKit/Textures/SpriteAtlasTexture-MissionStats (Group 2)-512x64-fmt10.png | - | — | T1042 | Git
Assets/ThirdParty/UIKit/Textures/SpriteAtlasTexture-Multiplayer-2048x2048-fmt12.png | - | — | T1113, T1116, T1411 | Git
Assets/ThirdParty/UIKit/Textures/SpriteAtlasTexture-Multiplayer-2048x2048-fmt12_0.png | - | — | T1311, T1312, T1675 | Git
Assets/ThirdParty/UIKit/Textures/SpriteAtlasTexture-NewGame-1024x1024-fmt12.png | - | — | T1037, T1076, T1077, T1111, T1205, T1216, T1296, T1410, T1646 | Git
Assets/ThirdParty/UIKit/Textures/SpriteAtlasTexture-_C16_HUD (Group 0)-64x32-fmt10.png | - | — | T1637, T1705 | Git
Assets/ThirdParty/UIKit/Textures/SpriteAtlasTexture-_C16_HUD (Group 1)-1024x1024-fmt12.png | - | — | — | Git
Assets/ThirdParty/UIKit/Textures/SpriteAtlasTexture-abilityMenu (Group 0)-1024x1024-fmt10.png | - | — | T1565, T1567, T1607, T1609, T1610, T1612, T1613, T1615, T1616, T1618, T1619, T1621, T1622, T1624, T1625, T1627, T1628, T1630, T1641 | Git
Assets/ThirdParty/UIKit/Textures/SpriteAtlasTexture-abilityMenu (Group 0)-2048x2048-fmt10.png | - | — | T1490, T1491, T1492, T1493, T1494, T1495, T1496, T1497, T1498, T1499, T1500, T1501, T1502, T1503, T1504, T1514, T1515, T1516, T1517, T1518, T1519, T1520, T1521, T1522, T1523, T1524, T1525, T1526, T1527, T1528, T1529, T1530, T1531, T1532, T1533, T1534, T1535, T1536, T1537, T1538, T1539, T1540, T1541, T1542, T1543, T1553, T1554, T1555, T1556, T1557, T1558, T1559, T1560, T1561, T1562, T1563, T1564, T1566, T1577, T1578, T1579, T1580, T1581, T1582, T1583, T1584, T1585, T1586, T1587, T1588, T1589, T1590, T1591, T1592, T1593, T1594, T1595, T1596, T1597, T1598, T1599, T1600, T1601, T1602, T1603, T1604, T1605, T1606, T1608, T1611, T1614, T1617, T1620, T1623, T1626, T1629 | Git
Assets/ThirdParty/UIKit/Textures/SpriteAtlasTexture-abilityMenu (Group 1)-1024x1024-fmt12.png | - | — | T1045, T1049, T1050, T1051, T1061, T1080, T1085, T1086, T1097, T1098, T1100, T1120, T1121, T1143, T1144, T1146, T1198, T1199, T1227, T1258, T1275, T1323, T1399, T1400, T1419, T1421, T1426, T1440, T1475, T1476, T1477, T1478, T1479, T1480, T1482, T1483, T1484, T1631, T1632, T1633, T1634, T1635, T1639, T1640, T1645, T1648 | Git
Assets/ThirdParty/UIKit/Textures/SpriteAtlasTexture-abilityMenu (Group 2)-128x256-fmt5.png | - | — | T1065, T1066, T1067, T1068 | Git
Assets/ThirdParty/UIKit/Textures/SpriteAtlasTexture-doorkicking-1024x1024-fmt12.png | - | — | T1083, T1084, T1650, T1652, T1664 | Git
Assets/ThirdParty/UIKit/Textures/SpriteAtlasTexture-fingerprint-1024x512-fmt12.png | - | — | T1126, T1127, T1128, T1129, T1130, T1131, T1132, T1328, T1329, T1330, T1331 | Git
Assets/ThirdParty/UIKit/Textures/SpriteAtlasTexture-ingame-512x256-fmt12.png | - | — | T1333, T1643 | Git
Assets/ThirdParty/UIKit/Textures/SpriteAtlasTexture-options (Group 0)-1024x512-fmt12.png | - | — | T1060, T1079, T1093, T1094, T1145, T1332, T1334, T1335, T1414, T1415, T1416, T1488, T1489 | Git
Assets/ThirdParty/UIKit/Textures/SpriteAtlasTexture-options (Group 1)-128x128-fmt5.png | - | — | T1078 | Git
Assets/ThirdParty/UIKit/Textures/Valve.png | - | — | T1485 | Git
Assets/ThirdParty/UIKit/Textures/WeapUpgrades_Acc6A.png | - | — | T1505 | Git
Assets/ThirdParty/UIKit/Textures/WeapUpgrades_Acc6B.png | - | — | T1506 | Git
Assets/ThirdParty/UIKit/Textures/WeapUpgrades_Acc6N.png | - | — | T1507 | Git
Assets/ThirdParty/UIKit/Textures/WeapUpgrades_Acc7A.png | - | — | T1508 | Git
Assets/ThirdParty/UIKit/Textures/WeapUpgrades_Acc7B.png | - | — | T1509 | Git
Assets/ThirdParty/UIKit/Textures/WeapUpgrades_Acc7N.png | - | — | T1510 | Git
Assets/ThirdParty/UIKit/Textures/WeapUpgrades_Acc8A.png | - | — | T1511 | Git
Assets/ThirdParty/UIKit/Textures/WeapUpgrades_Acc8B.png | - | — | T1512 | Git
Assets/ThirdParty/UIKit/Textures/WeapUpgrades_Acc8N.png | - | — | T1513 | Git
Assets/ThirdParty/UIKit/Textures/WeapUpgrades_Damage6A.png | - | — | T1544 | Git
Assets/ThirdParty/UIKit/Textures/WeapUpgrades_Damage6B.png | - | — | T1545 | Git
Assets/ThirdParty/UIKit/Textures/WeapUpgrades_Damage6N.png | - | — | T1546 | Git
Assets/ThirdParty/UIKit/Textures/WeapUpgrades_Damage7A.png | - | — | T1547 | Git
Assets/ThirdParty/UIKit/Textures/WeapUpgrades_Damage7B.png | - | — | T1548 | Git
Assets/ThirdParty/UIKit/Textures/WeapUpgrades_Damage7N.png | - | — | T1549 | Git
Assets/ThirdParty/UIKit/Textures/WeapUpgrades_Damage8A.png | - | — | T1550 | Git
Assets/ThirdParty/UIKit/Textures/WeapUpgrades_Damage8B.png | - | — | T1551 | Git
Assets/ThirdParty/UIKit/Textures/WeapUpgrades_Damage8N.png | - | — | T1552 | Git
Assets/ThirdParty/UIKit/Textures/WeapUpgrades_Mag6A.png | - | — | T1568 | Git
Assets/ThirdParty/UIKit/Textures/WeapUpgrades_Mag6B.png | - | — | T1569 | Git
Assets/ThirdParty/UIKit/Textures/WeapUpgrades_Mag6N.png | - | — | T1570 | Git
Assets/ThirdParty/UIKit/Textures/WeapUpgrades_Mag7A.png | - | — | T1571 | Git
Assets/ThirdParty/UIKit/Textures/WeapUpgrades_Mag7B.png | - | — | T1572 | Git
Assets/ThirdParty/UIKit/Textures/WeapUpgrades_Mag7N.png | - | — | T1573 | Git
Assets/ThirdParty/UIKit/Textures/WeapUpgrades_Mag8A.png | - | — | T1574 | Git
Assets/ThirdParty/UIKit/Textures/WeapUpgrades_Mag8B.png | - | — | T1575 | Git
Assets/ThirdParty/UIKit/Textures/WeapUpgrades_Mag8N.png | - | — | T1576 | Git
Assets/ThirdParty/UIKit/Textures/WhiteCross.png | - | — | — | Git
Assets/ThirdParty/UIKit/Textures/WindowFrame.png | - | — | T1644 | Git
Assets/ThirdParty/UIKit/Textures/XandriaImage2.png | - | — | T1647 | Git
Assets/ThirdParty/UIKit/Textures/backButton_Back.png | - | — | T1651 | Git
Assets/ThirdParty/UIKit/Textures/facebook.png | - | — | T1662 | Git
Assets/ThirdParty/UIKit/Textures/info.png | - | — | T1666 | Git
Assets/ThirdParty/UIKit/Textures/kabel.png | - | — | T1668 | Git
Assets/ThirdParty/UIKit/Textures/lines display.png | - | — | T1673 | Git
Assets/ThirdParty/UIKit/Textures/lowbar.png | - | — | T1674 | Git
Assets/ThirdParty/UIKit/Textures/moregames_frame.png | - | — | T1677 | Git
Assets/ThirdParty/UIKit/Textures/moregames_frame_selected.png | - | — | T1678 | Git
Assets/ThirdParty/UIKit/Textures/options_frame.png | - | — | T1682 | Git
Assets/ThirdParty/UIKit/Textures/options_frame_selected.png | - | — | T1683 | Git
Assets/ThirdParty/UIKit/Textures/slot.png | - | — | T1691 | Git
Assets/ThirdParty/UIKit/Textures/specialAbility.png | - | — | T1692 | Git
Assets/ThirdParty/UIKit/Textures/specialAbility2.png | - | — | T1693 | Git
Assets/ThirdParty/UIKit/Textures/stin.png | - | — | T1694 | Git
Assets/ThirdParty/UIKit/Textures/upbar.png | - | — | T1698 | Git
Assets/ThirdParty/UIKit/Textures/www.png | - | — | T1706 | Git
~~~

</details>

<details>
<summary>UF — Font và bộ atlas SDF (9 tệp)</summary>

~~~text
Đường dẫn | Build tĩnh | Độ dài WAV (s) | Dùng bởi | Trạng thái Git
Assets/FPS/Features/UI/Content/Materials/HudText/Teko-Bold SDF Material (Gameplay HUD).mat | R | — | T0200 | Git
Assets/FPS/Features/UI/Content/Materials/HudText/Teko-Bold SDF Material (HUD Outline).mat | R | — | T0200 | Git
Assets/FPS/Features/UI/Content/Materials/HudText/Teko-Regular SDF Material (Gameplay HUD).mat | GR | — | T0200, T1016 | Git
Assets/FPS/Features/UI/Content/Materials/HudText/Teko-Regular SDF Material (HUD Outline).mat | GR | — | T0200, T1016 | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/Fonts/HudGlyphFallback.asset | GLMR | — | T0197, T0198 | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/Fonts/Teko-Bold SDF.asset | GLR | — | T0187, T0188, T0200, T1016, T1017 | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/Fonts/Teko-Bold.ttf | GLMR | — | T0197, T0199, T1016 | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/Fonts/Teko-Regular SDF.asset | GLMR | — | T0189, T0190, T0192, T0194, T0195, T0200, T1016, T1017, T1018 | Git
Assets/FPS/Features/UI/Content/Resources/HudSkin/Fonts/Teko-Regular.ttf | GLMR | — | T0198 | Git
~~~

</details>

<details>
<summary>UM — Backdrop menu/lobby (2 tệp)</summary>

~~~text
Đường dẫn | Build tĩnh | Độ dài WAV (s) | Dùng bởi | Trạng thái Git
Assets/FPS/Features/UI/Content/MenuBackdrop/MenuBackdrop.prefab | LM | — | T1017, T1018 | Git
Assets/FPS/Features/UI/Content/MenuBackdrop/MenuPostProfile.asset | LM | — | T0191 | Git
~~~

</details>

<details>
<summary>UA — Âm thanh UI import (9 tệp)</summary>

~~~text
Đường dẫn | Build tĩnh | Độ dài WAV (s) | Dùng bởi | Trạng thái Git
Assets/ThirdParty/Imported/ProjectSettingsPack/AudioClip/alarm_01_DE2.wav | - | 1.412 | — | Git
Assets/ThirdParty/Imported/ProjectSettingsPack/AudioClip/button.ogg | GM | — | T0194, T1018 | Git
Assets/ThirdParty/Imported/ProjectSettingsPack/AudioClip/buttonselect.ogg | GM | — | T0194, T1018 | Git
Assets/ThirdParty/Imported/ProjectSettingsPack/AudioClip/menu_back_DE2.wav | - | 0.693 | — | Git
Assets/ThirdParty/Imported/ProjectSettingsPack/AudioClip/menu_button_DE2.wav | - | 0.326 | — | Git
Assets/ThirdParty/Imported/ProjectSettingsPack/AudioClip/menu_play_DE2.wav | M | 0.669 | T1018 | Git
Assets/ThirdParty/Imported/ProjectSettingsPack/AudioClip/menu_popup.wav | - | 1.411 | — | Git
Assets/ThirdParty/Imported/ProjectSettingsPack/AudioClip/radar_alarm01_DE2.wav | - | 0.436 | — | Git
Assets/ThirdParty/UIKit/Audio/DE2_main_menu_new.wav | GLM | 134.478 | T0037 | Git
~~~

</details>

<details>
<summary>SX — Clip vũ khí cũ và Survival (11 tệp)</summary>

~~~text
Đường dẫn | Build tĩnh | Độ dài WAV (s) | Dùng bởi | Trạng thái Git
Assets/FPS/Features/Audio/Content/SFX/SoundFiles/128297__xenonn__layered-gunshot-7.wav | - | 1.498 | T0314 | Git
Assets/FPS/Features/Audio/Content/SFX/SoundFiles/pistol_reload.mp3 | - | — | T0315 | Git
Assets/FPS/Features/Audio/Content/SFX/SoundFiles/pistol_shot.mp3 | - | — | T0315 | Git
Assets/FPS/Features/Survival/Content/Audio/FireLoop.wav | R | 5.664 | T0186 | Git
Assets/FPS/Features/Survival/Content/Audio/FragExplosion.wav | R | 2.629 | T0186 | Git
Assets/FPS/Features/Survival/Content/Audio/PickupAntidote.wav | R | 0.574 | T0186 | Git
Assets/FPS/Features/Survival/Content/Audio/PickupFire.wav | R | 0.588 | T0186 | Git
Assets/FPS/Features/Survival/Content/Audio/PickupFrag.wav | R | 0.741 | T0186 | Git
Assets/FPS/Features/Survival/Content/Audio/PickupMedkit.wav | R | 1.688 | T0186 | Git
Assets/FPS/Features/Survival/Content/Audio/Throw.ogg | R | — | T0186 | Git
Assets/FPS/Features/Survival/Content/Audio/Treatment.wav | MR | 2.818 | T0123, T0130, T0136, T0151, T0186 | Git
~~~

</details>

<details>
<summary>F — Particle, máu và effect mẫu (201 tệp)</summary>

~~~text
Đường dẫn | Build tĩnh | Độ dài WAV (s) | Dùng bởi | Trạng thái Git
Assets/FPS/Features/Characters/Content/Effects/Blood/Materials/BloodSplatParticle.mat | GM | — | T0061 | Git
Assets/FPS/Features/Characters/Content/Effects/Blood/Prefabs/BloodSprayEffect.prefab | GM | — | T0082, T0086, T0096, T0099, T0109, T0110, T0119, T0122 | Git
Assets/FPS/Features/Characters/Content/Effects/Blood/Textures/BloodSprayNormals.tif | GM | — | T0060 | Git
Assets/FPS/Features/Survival/Content/Effects/FireLoop.prefab | R | — | T0186 | Git
Assets/FPS/Features/Survival/Content/Effects/FragBlast.prefab | R | — | T0186 | Git
Assets/FPS/Features/Survival/Content/Effects/MedicalCompletion.prefab | R | — | T0186 | Git
Assets/FPS/Features/Survival/Content/Effects/Scorch.prefab | R | — | T0186 | Git
Assets/FPS/Features/Survival/Content/Effects/Source/HealEffect.prefab | - | — | — | Git
Assets/FPS/Features/Survival/Content/Materials/FlameFlipbook.mat | R | — | T0159 | Git
Assets/FPS/Features/Survival/Content/Materials/LocalHeat.mat | R | — | T0159 | Git
Assets/FPS/Features/Survival/Content/Materials/Outline0.mat | GMR | — | T0183, T1016 | Git
Assets/FPS/Features/Survival/Content/Materials/Outline1.mat | GMR | — | T0184, T1016 | Git
Assets/FPS/Features/Survival/Content/Materials/Outline2.mat | GMR | — | T0185, T1016 | Git
Assets/FPS/Features/Survival/Content/Materials/Outline3.mat | GMR | — | T0182, T1016 | Git
Assets/FPS/Features/Survival/Content/Materials/Scorch.mat | R | — | T0162 | Git
Assets/FPS/Features/Survival/Content/Materials/ShockRing.mat | R | — | T0160 | Git
Assets/FPS/Features/Survival/Content/Materials/Smoke.mat | R | — | T0159, T0160 | Git
Assets/FPS/Features/Survival/Content/Materials/SoftEmbers.mat | R | — | T0159, T0160, T0161, T0163 | Git
Assets/FPS/Features/Survival/Content/Materials/SurvivalHeat.shader | R | — | T0165 | Git
Assets/FPS/Features/Survival/Content/Materials/SurvivalOutline.shader | GMR | — | T0166, T0167, T0168, T0169 | Git
Assets/FPS/Features/Survival/Content/Textures/FlameFlipbook.png | R | — | T0164 | Git
Assets/FPS/Features/Survival/Content/Textures/IncendiaryIcon.png | - | — | — | Git
Assets/FPS/Features/Survival/Content/Textures/ItemIcon0.png | R | — | T0186 | Git
Assets/FPS/Features/Survival/Content/Textures/ItemIcon1.png | R | — | T0186 | Git
Assets/FPS/Features/Survival/Content/Textures/ItemIcon2.png | R | — | T0186 | Git
Assets/FPS/Features/Survival/Content/Textures/ItemIcon3.png | R | — | T0186 | Git
Assets/FPS/Features/Survival/Content/Textures/ParticleSoft.png | R | — | T0165, T0172, T0173 | Git
Assets/FPS/Features/Survival/Content/Textures/ProgressRing.png | GR | — | T0171, T0186, T1016 | Git
Assets/FPS/Features/Survival/Content/Textures/Scorch.png | R | — | T0170 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Blood/Materials/BloodPoolParticle.mat | - | — | T1710 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Blood/Materials/BloodSplashParticle.mat | - | — | T1710 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Blood/Materials/BloodStreamParticle.mat | - | — | T1710 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Blood/Prefabs/BloodStreamEffect.prefab | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Blood/Textures/BloodDropAlbedo.tif | - | — | T1708 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Blood/Textures/BloodDropNormals.tif | - | — | T1708 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Blood/Textures/BloodPoolAlbedo.tif | - | — | T1707 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Blood/Textures/BloodPoolNormals.tif | - | — | T1707 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Blood/Textures/BloodStreamAlbedo.tif | - | — | T1709 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Materials/DebrisParticle.mat | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Materials/EmbersParticle.mat | - | — | T1720, T1721, T1722, T1723, T1724, T1727, T1728, T1729, T1730, T1752 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Materials/FlameParticle.mat | - | — | T1720 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Materials/FlameRoundYellowParticle.mat | - | — | T1720, T1721, T1722, T1723, T1724, T1727, T1729, T1730, T1752, T1795 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Materials/IgnitionFlameParticle.mat | - | — | T1722 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Materials/LightningParticle.mat | - | — | T1725 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Materials/PlasmaExplosionParticle.mat | - | — | T1725 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Materials/PlasmaFireParticle.mat | - | — | T1725 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Materials/ShockWaveParticle.mat | - | — | T1720, T1725 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Materials/SmokeDarkParticle.mat | - | — | T1720, T1727 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Materials/SmokeLightParticle.mat | - | — | T1728, T1752 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Prefabs/BigExplosionEffect.prefab | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Prefabs/DrippingFlames.prefab | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Prefabs/FlameThrowerEffect.prefab | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Prefabs/FlamesEffects.prefab | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Prefabs/FlamesParticleEffect.prefab | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Prefabs/PlasmaExplosionEffect.prefab | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Prefabs/RibbonSmoke.prefab | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Prefabs/SmallExplosionEffect.prefab | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Prefabs/SmokeEffect.prefab | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Prefabs/TorchEffect.prefab | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Prefabs/WallFlames.prefab | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Textures/DebrisParticleSheet.png | - | — | T1711 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Textures/FlameParticleSheet.tif | - | — | T1712 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Textures/FlameRoundGreyParticleSheet.tif | - | — | T1717 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Textures/FlameRoundParticleSheet.tif | - | — | T1713 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Textures/LightningParticle.tif | - | — | T1715 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Textures/RoundSoftParticle.tif | - | — | T1714 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Textures/SmokePuff02ParticleSheet.tif | - | — | T1718 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Textures/SmokePuffNormalSheet.tif | - | — | T1719, T1762, T1779 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Textures/SmokePuffParticleSheet.png | - | — | T1716, T1719, T1762, T1779 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Misc Effects/Materials/DustMoteParticle.mat | - | — | T1735 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Misc Effects/Materials/SandSwirlsParticle.mat | - | — | T1737 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Misc Effects/Materials/Spark2Particle.mat | - | — | T1736, T1787 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Misc Effects/Materials/SparkParticle.mat | - | — | T1738 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Misc Effects/Prefabs/DustMotesEffect.prefab | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Misc Effects/Prefabs/ElectricalSparksEffect.prefab | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Misc Effects/Prefabs/SandSwirlsEffect.prefab | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Misc Effects/Prefabs/SparksEffect.prefab | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Misc Effects/Textures/DustMoteParticle.png | - | — | T1731 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Misc Effects/Textures/SparkParticle.tif | - | — | T1733, T1734 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Readme.asset | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Animation/Animations/GunFire.anim | - | — | T1740 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Animation/Animations/GunIdle.anim | - | — | T1740 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Animation/Controllers/Gun.controller | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Fonts/Roboto-Thin.ttf | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Fonts/RobotoCondensed-Bold.ttf | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Materials/Background.mat | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Materials/DarkDefault.mat | - | — | T1721, T1722, T1723, T1729, T1730 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Materials/FleshSurface.mat | - | — | T1753 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Materials/MetalSurface.mat | - | — | T1752, T1754, T1757, T1769 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Materials/SandSurface.mat | - | — | T1755 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Materials/Skybox.mat | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Materials/StoneSurface.mat | - | — | T1720, T1756 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Materials/WoodSurface.mat | - | — | T1752, T1758 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Models/BackGround.FBX | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Models/FPSWeapon.fbx | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Models/LowMan.fbx | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Models/Materials/MazeLowMan.mat | - | — | T1748 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Models/Materials/No Name.mat | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Models/Materials/ShooterFPSWeapon.mat | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/PhysicsMaterials/Character.physicMaterial | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/PhysicsMaterials/Meat.physicMaterial | - | — | T1753 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/PhysicsMaterials/Metal.physicMaterial | - | — | T1752, T1754, T1757 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/PhysicsMaterials/Sand.physicMaterial | - | — | T1755 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/PhysicsMaterials/Stone.physicMaterial | - | — | T1756 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/PhysicsMaterials/WaterFilled.physicMaterial | - | — | T1757 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/PhysicsMaterials/WaterFilledExtinguish.physicMaterial | - | — | T1752 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/PhysicsMaterials/Wood.physicMaterial | - | — | T1758 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Prefabs/Extinguish.prefab | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Prefabs/Flesh.prefab | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Prefabs/Metal.prefab | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Prefabs/ParticlesLight.prefab | GMR | — | T1720, T1721, T1722, T1723, T1724, T1725, T1727, T1729, T1730, T1752, T1794, T1795 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Prefabs/Sand.prefab | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Prefabs/Stone.prefab | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Prefabs/WaterFilled.prefab | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Prefabs/Wood.prefab | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Shaders/SurfaceShader_VC.shader | GMR | — | T0060, T0774, T1707, T1708, T1709, T1713, T1716, T1718, T1719, T1733, T1734, T1741, T1742, T1743, T1744, T1745, T1746, T1747, T1749, T1750, T1751, T1759, T1762, T1772, T1773, T1774, T1775, T1778, T1779, T1780, T1781, T1782, T1783, T1784 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Textures/BackgroundAlbedo.tif | - | — | T1741 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Textures/CloudsAlpha.tif | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Textures/CloudsNormals.tif | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Textures/CloudsOcclusion.tif | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Textures/DustPuffSmallParticleSheet.png | GMR | — | T1732, T1776, T1796 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Textures/StoneAlbedo.tif | - | — | T1746 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Textures/StoneNormals.tif | - | — | T1746 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Textures/fleshNormals.tif | - | — | T1743 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Textures/wood_tiled_02_a.tif | - | — | T1747 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Textures/wood_tiled_02_n.tif | - | — | T1747 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Textures/wood_tiled_02_o.tif | - | — | T1747 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/SmokeTrail.mat | - | — | T1726 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/TutorialInfo/Icons/Help_Icon.png | - | — | T1760 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/TutorialInfo/Icons/ParticlePack5x_Icon.png | - | — | T1739 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WaterEffects/Materials/ImpactSplashParticle.mat | - | — | T1767, T1769 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WaterEffects/Materials/StormCloudParticle.mat | - | — | T1768 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WaterEffects/Materials/WaterDropParticle.mat | - | — | T1767, T1768, T1769 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WaterEffects/Materials/WaterMistParticle.mat | - | — | T1770, T1771 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WaterEffects/Materials/WaterRipplesParticle.mat | - | — | T1767, T1769, T1770, T1771 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WaterEffects/Materials/WaterTrailParticle.mat | - | — | T1770, T1771 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WaterEffects/Models/ImpactSplash.FBX | - | — | T1767, T1769 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WaterEffects/Models/WaterFaucet.FBX | - | — | T1769 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WaterEffects/Prefabs/RainEffect.prefab | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WaterEffects/Prefabs/StormCloudEffect.prefab | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WaterEffects/Prefabs/WaterDripEffect.prefab | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WaterEffects/Prefabs/WaterfallEffect.prefab | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WaterEffects/Prefabs/WaterfallSmallEffect.prefab | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WaterEffects/Textures/CloudsParticleNormals.tif | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WaterEffects/Textures/CloudsParticleSheet.tif | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WaterEffects/Textures/ImpactSplashParticle.tif | - | — | T1761 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WaterEffects/Textures/WaterDropParticle.tif | - | — | T1763, T1782 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WaterEffects/Textures/WaterMistParticle.tif | - | — | T1764 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WaterEffects/Textures/WaterRipplesParticle.tif | - | — | T1765 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WaterEffects/Textures/WaterTrailParticle.tif | - | — | T1766 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Materials/BulletDecalMetal.mat | - | — | T1787 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Materials/BulletDecalStone.mat | - | — | T1789 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Materials/BulletDecalWood.mat | - | — | T1792 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Materials/BulletFleshDecal.mat | - | — | T1785, T1786 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Materials/DustPuffParticle.mat | GMR | — | T0210, T1787, T1788, T1789, T1792, T1793 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Materials/MuzzleFlashParticle.mat | GMR | — | T1794 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Materials/Projectile.mat | - | — | T1795 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Materials/RocketTrailParticle.mat | - | — | T1795 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Materials/ShallCasing.mat | - | — | T1793 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Materials/TinyStonesParticle.mat | GMR | — | T0210, T1789 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Materials/WaterStreamParticle.mat | - | — | T1790, T1791 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Materials/WoodSplintersParticle.mat | - | — | T1792 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Models/Materials/No Name.mat | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Models/RocketWarhead.FBX | - | — | T1795 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Models/ShellCasing.FBX | - | — | T1793 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Prefabs/BulletImpactFleshBigEffect.prefab | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Prefabs/BulletImpactFleshSmallEffect.prefab | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Prefabs/BulletImpactMetalEffect.prefab | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Prefabs/BulletImpactSandEffect.prefab | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Prefabs/BulletImpactStoneEffect.prefab | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Prefabs/BulletImpactWaterContainerEffect.prefab | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Prefabs/BulletImpactWaterContainerExtinguisherEffect.prefab | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Prefabs/BulletImpactWoodEffect.prefab | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Prefabs/CartridgeEjectEffect.prefab | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Prefabs/MuzzleFlashEffect.prefab | GMR | — | T0203, T0213, T0229, T0238, T0304, T0312 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Prefabs/RocketTrailEffect.prefab | - | — | — | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Textures/BloodMist.mat | - | — | T1785, T1786 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Textures/BloodSplat2.mat | - | — | T1785, T1786 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Textures/BloodSprayAlbedo.tif | GM | — | T0060, T1797 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Textures/BloodStreak.mat | - | — | T1785, T1786 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Textures/BloodStreakAlbedo.tif | - | — | T1798 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Textures/BloodStreakNormals.tif | - | — | T1797, T1798 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Textures/BulletHoleMetalThroughAlbedo.tif | - | — | T1772 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Textures/BulletHoleMetalThroughNormals.tif | - | — | T1772 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Textures/BulletHoleRockAlbedo.tif | - | — | T1773 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Textures/BulletHoleRockHeight.tif | - | — | T1773 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Textures/BulletHoleRockNormals.tif | - | — | T1773 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Textures/FlashParticle.tif | GMR | — | T1777 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Textures/FleshBulletHoleAlbedo.tif | - | — | T1775 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Textures/FleshBulletHoleHeight.tif | - | — | T1775 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Textures/FleshBulletHoleNormals.tif | - | — | T1775 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Textures/StreamNormals.tif | - | — | T1709, T1782 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Textures/TinyStonesNormalsSheet.tif | GMR | — | T1781 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Textures/TinyStonesParticleSheet.png | GMR | — | T1781 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Textures/WaterDropsParticle.tif | - | — | T1799 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Textures/WaterSplashParticle.mat | - | — | T1769, T1770, T1771, T1790, T1791 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Textures/WoodBulletHoleAlbedo.tif | - | — | T1774 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Textures/WoodBulletHoleDepth.tif | - | — | T1774 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Textures/WoodBulletHoleNormals.tif | - | — | T1774 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Textures/woodSplintersAlbedo.tif | - | — | T1783 | Git
Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Textures/woodSplintersNormals.tif | - | — | T1783 | Git
~~~

</details>

<details>
<summary>X — Effect vũ khí (1 tệp)</summary>

~~~text
Đường dẫn | Build tĩnh | Độ dài WAV (s) | Dùng bởi | Trạng thái Git
Assets/FPS/Features/Weapons/Content/Bullet/Prefabs/BulletImpactStoneEffect.prefab | GMR | — | T0203, T0213, T0229, T0238, T0304, T0312 | Git
~~~

</details>

### Chỉ mục tệp tham chiếu

<details>
<summary>Đường dẫn đầy đủ của mã T</summary>

~~~text
T0001 | Assets/DefaultNetworkPrefabs.asset
T0002 | Assets/FPS/Features/Audio/Content/Events/Player_DownedBreath.asset
T0003 | Assets/FPS/Features/Audio/Content/Events/Player_Footstep.asset
T0004 | Assets/FPS/Features/Audio/Content/Events/Player_Land.asset
T0005 | Assets/FPS/Features/Audio/Content/Events/Tank_AttackWindup.asset
T0006 | Assets/FPS/Features/Audio/Content/Events/Tank_Death.asset
T0007 | Assets/FPS/Features/Audio/Content/Events/Tank_SlamImpact.asset
T0008 | Assets/FPS/Features/Audio/Content/Events/Tank_Stagger.asset
T0009 | Assets/FPS/Features/Audio/Content/Events/Voice_Brimstone_Death.asset
T0010 | Assets/FPS/Features/Audio/Content/Events/Voice_Brimstone_Downed.asset
T0011 | Assets/FPS/Features/Audio/Content/Events/Voice_Brimstone_Hurt.asset
T0012 | Assets/FPS/Features/Audio/Content/Events/Voice_Clove_Death.asset
T0013 | Assets/FPS/Features/Audio/Content/Events/Voice_Clove_Downed.asset
T0014 | Assets/FPS/Features/Audio/Content/Events/Voice_Clove_Hurt.asset
T0015 | Assets/FPS/Features/Audio/Content/Events/Voice_Female_Death.asset
T0016 | Assets/FPS/Features/Audio/Content/Events/Voice_Female_Downed.asset
T0017 | Assets/FPS/Features/Audio/Content/Events/Voice_Female_Hurt.asset
T0018 | Assets/FPS/Features/Audio/Content/Events/Voice_Gekko_Death.asset
T0019 | Assets/FPS/Features/Audio/Content/Events/Voice_Gekko_Downed.asset
T0020 | Assets/FPS/Features/Audio/Content/Events/Voice_Gekko_Hurt.asset
T0021 | Assets/FPS/Features/Audio/Content/Events/Voice_Male_Death.asset
T0022 | Assets/FPS/Features/Audio/Content/Events/Voice_Male_Downed.asset
T0023 | Assets/FPS/Features/Audio/Content/Events/Voice_Male_Hurt.asset
T0024 | Assets/FPS/Features/Audio/Content/Events/Voice_Sage_Death.asset
T0025 | Assets/FPS/Features/Audio/Content/Events/Voice_Sage_Downed.asset
T0026 | Assets/FPS/Features/Audio/Content/Events/Voice_Sage_Hurt.asset
T0027 | Assets/FPS/Features/Audio/Content/Events/Weapon_Bucky_Fire.asset
T0028 | Assets/FPS/Features/Audio/Content/Events/Weapon_Bucky_ReloadEnd.asset
T0029 | Assets/FPS/Features/Audio/Content/Events/Weapon_Bucky_ReloadStart.asset
T0030 | Assets/FPS/Features/Audio/Content/Events/Weapon_Bucky_ShellIn.asset
T0031 | Assets/FPS/Features/Audio/Content/Events/Weapon_Classic_Fire.asset
T0032 | Assets/FPS/Features/Audio/Content/Events/Weapon_DryFire.asset
T0033 | Assets/FPS/Features/Audio/Content/Events/Weapon_Odin_Fire.asset
T0034 | Assets/FPS/Features/Audio/Content/Events/Weapon_Operator_Fire.asset
T0035 | Assets/FPS/Features/Audio/Content/Events/Weapon_Vandal_Fire.asset
T0036 | Assets/FPS/Features/Audio/Content/Events/Weapon_Warden_Fire.asset
T0037 | Assets/FPS/Features/Audio/Content/Prefabs/CoreServices.prefab
T0038 | Assets/FPS/Features/Characters/Animation/Content/3P/PlayerLifeAnimationSet.asset
T0039 | Assets/FPS/Features/Characters/Animation/Content/3P/Shared/Source_Fall_73b3bfba.fbx
T0040 | Assets/FPS/Features/Characters/Animation/Content/3P/Shared/Source_Idle_21717489.fbx
T0041 | Assets/FPS/Features/Characters/Animation/Content/3P/Shared/Source_JumpAdd_97cf1a13.fbx
T0042 | Assets/FPS/Features/Characters/Animation/Content/3P/Shared/Source_Jump_3935ba8f.fbx
T0043 | Assets/FPS/Features/Characters/Animation/Content/3P/Shared/Source_LandAdd_0219e9fa.fbx
T0044 | Assets/FPS/Features/Characters/Animation/Content/3P/Shared/Source_Land_2d6d8a14.fbx
T0045 | Assets/FPS/Features/Characters/Animation/Content/3P/Shared/Source_RunAdd_af7b2fdd.fbx
T0046 | Assets/FPS/Features/Characters/Animation/Content/3P/Shared/Source_Run_0bbe36d5.fbx
T0047 | Assets/FPS/Features/Characters/Animation/Content/3P/Shared/Source_WalkAdd_6136cddf.fbx
T0048 | Assets/FPS/Features/Characters/Animation/Content/3P/Shared/Source_Walk_3b2899d1.fbx
T0049 | Assets/FPS/Features/Characters/Animation/Content/3P/Shared/TP_Core_Falling_LB.fbx
T0050 | Assets/FPS/Features/Characters/Animation/Content/3P/Shared/TP_Core_Idle_LB.fbx
T0051 | Assets/FPS/Features/Characters/Animation/Content/3P/Shared/TP_Core_JumpAdd_UB.fbx
T0052 | Assets/FPS/Features/Characters/Animation/Content/3P/Shared/TP_Core_JumpLandAdd_UB.fbx
T0053 | Assets/FPS/Features/Characters/Animation/Content/3P/Shared/TP_Core_JumpLand_LB.fbx
T0054 | Assets/FPS/Features/Characters/Animation/Content/3P/Shared/TP_Core_Jump_LB.fbx
T0055 | Assets/FPS/Features/Characters/Animation/Content/3P/Shared/TP_Core_RunAddN_UB.fbx
T0056 | Assets/FPS/Features/Characters/Animation/Content/3P/Shared/TP_Core_RunN_LB.fbx
T0057 | Assets/FPS/Features/Characters/Animation/Content/3P/Shared/TP_Core_WalkAddN_UB.fbx
T0058 | Assets/FPS/Features/Characters/Animation/Content/3P/Shared/TP_Core_WalkN_LB.fbx
T0059 | Assets/FPS/Features/Characters/Animation/Content/3P/Shared/ThirdPersonCharacter.controller
T0060 | Assets/FPS/Features/Characters/Content/Effects/Blood/Materials/BloodSplatParticle.mat
T0061 | Assets/FPS/Features/Characters/Content/Effects/Blood/Prefabs/BloodSprayEffect.prefab
T0062 | Assets/FPS/Features/Characters/Content/Enemies/AppearanceVariants/ZombieMale_AAB/ZombieMale_Body_MAT_V1_ZombieMale_AAB.mat
T0063 | Assets/FPS/Features/Characters/Content/Enemies/AppearanceVariants/ZombieMale_AAB/ZombieMale_Head_V1_MAT_ZombieMale_AAB.mat
T0064 | Assets/FPS/Features/Characters/Content/Enemies/AppearanceVariants/ZombieMale_AAB/ZombieMale_LowerBody_MAT_V1_ZombieMale_AAB.mat
T0065 | Assets/FPS/Features/Characters/Content/Enemies/AppearanceVariants/ZombieMale_AAB/ZombieMale_Shirt_MAT_V1_ZombieMale_AAB.mat
T0066 | Assets/FPS/Features/Characters/Content/Enemies/AppearanceVariants/ZombieMale_AAB_BodyParts/ZombieMale_Body_MAT_V1_ZombieMale_AAB_BodyParts.mat
T0067 | Assets/FPS/Features/Characters/Content/Enemies/AppearanceVariants/ZombieMale_AAB_BodyParts/ZombieMale_Head_V1_MAT_ZombieMale_AAB_BodyParts.mat
T0068 | Assets/FPS/Features/Characters/Content/Enemies/AppearanceVariants/ZombieMale_AAB_BodyParts/ZombieMale_LowerBody_MAT_V1_ZombieMale_AAB_BodyParts.mat
T0069 | Assets/FPS/Features/Characters/Content/Enemies/AppearanceVariants/ZombieMale_AAB_BodyParts/ZombieMale_Shirt_MAT_V1_ZombieMale_AAB_BodyParts.mat
T0070 | Assets/FPS/Features/Characters/Content/Enemies/AppearanceVariants/ZombieRig/ZombieHQ_material4_Albedo_ZombieRig.mat
T0071 | Assets/FPS/Features/Characters/Content/Enemies/AppearanceVariants/ZombieRig/ZombieHQ_material5_AlbedoTransparency_ZombieRig.mat
T0072 | Assets/FPS/Features/Characters/Content/Enemies/AppearanceVariants/ZombieRig/ZombieHQ_material_AlbedoTransparency_ZombieRig.mat
T0073 | Assets/FPS/Features/Characters/Content/Enemies/AppearanceVariants/ZombieRig/material.003_ZombieRig.mat
T0074 | Assets/FPS/Features/Characters/Content/Enemies/AppearanceVariants/ZombieRig/material.005_ZombieRig.mat
T0075 | Assets/FPS/Features/Characters/Content/Enemies/AppearanceVariants/Zombiegirl_W_Kurniawan/zombie_body_diffuse_Zombiegirl_W_Kurniawan.mat
T0076 | Assets/FPS/Features/Characters/Content/Enemies/AppearanceVariants/Zombiegirl_W_Kurniawan/zombie_diffuse_Zombiegirl_W_Kurniawan.mat
T0077 | Assets/FPS/Features/Characters/Content/Enemies/AppearanceVariants/copzombie_l_actisdato/body_M1_copzombie_l_actisdato.mat
T0078 | Assets/FPS/Features/Characters/Content/Enemies/AppearanceVariants/copzombie_l_actisdato/body_M_copzombie_l_actisdato.mat
T0079 | Assets/FPS/Features/Characters/Content/Enemies/AppearanceVariants/copzombie_l_actisdato/glass_hair_M_copzombie_l_actisdato.mat
T0080 | Assets/FPS/Features/Characters/Content/Enemies/Copzombie/Prefabs/Materials/FuzZombie_body_diffuse.mat
T0081 | Assets/FPS/Features/Characters/Content/Enemies/Copzombie/Prefabs/Materials/FuzZombie_diffuse.mat
T0082 | Assets/FPS/Features/Characters/Content/Enemies/Copzombie/Prefabs/copzombie_l_actisdato.prefab
T0083 | Assets/FPS/Features/Characters/Content/Enemies/Infector/Infector.fbx
T0084 | Assets/FPS/Features/Characters/Content/Enemies/Infector/InfectorAnim.controller
T0085 | Assets/FPS/Features/Characters/Content/Enemies/Infector/Materials/Mat_Infector_Body.mat
T0086 | Assets/FPS/Features/Characters/Content/Enemies/Infector/Prefabs/Infector.prefab
T0087 | Assets/FPS/Features/Characters/Content/Enemies/Infector/Textures/Mat_Infector_Body.mat
T0088 | Assets/FPS/Features/Characters/Content/Enemies/Screamer/Animations/Screamer.controller
T0089 | Assets/FPS/Features/Characters/Content/Enemies/Screamer/Materials/M_BookHeadMonster_part_1.mat
T0090 | Assets/FPS/Features/Characters/Content/Enemies/Screamer/Materials/M_BookHeadMonster_part_2.mat
T0091 | Assets/FPS/Features/Characters/Content/Enemies/Screamer/Materials/M_BookHeadMonster_part_3.mat
T0092 | Assets/FPS/Features/Characters/Content/Enemies/Screamer/Materials/M_BookHeadMonster_withBlood_part_1.mat
T0093 | Assets/FPS/Features/Characters/Content/Enemies/Screamer/Materials/M_BookHeadMonster_withBlood_part_2.mat
T0094 | Assets/FPS/Features/Characters/Content/Enemies/Screamer/Materials/M_BookHeadMonster_withBlood_part_3.mat
T0095 | Assets/FPS/Features/Characters/Content/Enemies/Screamer/Models/BookHeadMonster.fbx
T0096 | Assets/FPS/Features/Characters/Content/Enemies/Screamer/Prefabs/BookHeadMonster_withBlood.prefab
T0097 | Assets/FPS/Features/Characters/Content/Enemies/Tanker/Animations/TankAnimatorController.controller
T0098 | Assets/FPS/Features/Characters/Content/Enemies/Tanker/Materials/TankMaterial.mat
T0099 | Assets/FPS/Features/Characters/Content/Enemies/Tanker/Prefabs/Tank.prefab
T0100 | Assets/FPS/Features/Characters/Content/Enemies/ZombieAnimation/Humanoid/ZombieHumanoid.controller
T0101 | Assets/FPS/Features/Characters/Content/Enemies/ZombieAnimation/Prefabs/ZombieAnim.controller
T0102 | Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Materials/ZombieMale_Body_MAT_V1.mat
T0103 | Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Materials/ZombieMale_Head_V1_MAT.mat
T0104 | Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Materials/ZombieMale_LowerBody_MAT_V1.mat
T0105 | Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Materials/ZombieMale_Shirt_MAT_V1.mat
T0106 | Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Materials/Zombie_Eyes_MAT_V1.mat
T0107 | Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Prefabs/Source/ZombieMale_AAB_BodyParts_Source.prefab
T0108 | Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Prefabs/Source/ZombieMale_AAB_Source.prefab
T0109 | Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Prefabs/ZombieMale_AAB.prefab
T0110 | Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Prefabs/ZombieMale_AAB_BodyParts.prefab
T0111 | Assets/FPS/Features/Characters/Content/Enemies/ZombieMaleAAB/Shaders/Corsica_Sky_HDRI 2.mat
T0112 | Assets/FPS/Features/Characters/Content/Enemies/ZombieRig/Materials/ZombieHQ_material4_Albedo.mat
T0113 | Assets/FPS/Features/Characters/Content/Enemies/ZombieRig/Materials/ZombieHQ_material5_AlbedoTransparency.mat
T0114 | Assets/FPS/Features/Characters/Content/Enemies/ZombieRig/Materials/ZombieHQ_material_AlbedoTransparency.mat
T0115 | Assets/FPS/Features/Characters/Content/Enemies/ZombieRig/Materials/material.001.mat
T0116 | Assets/FPS/Features/Characters/Content/Enemies/ZombieRig/Materials/material.003.mat
T0117 | Assets/FPS/Features/Characters/Content/Enemies/ZombieRig/Materials/material.005.mat
T0118 | Assets/FPS/Features/Characters/Content/Enemies/ZombieRig/Prefabs/Source/ZombieRig_Source.prefab
T0119 | Assets/FPS/Features/Characters/Content/Enemies/ZombieRig/Prefabs/ZombieRig.prefab
T0120 | Assets/FPS/Features/Characters/Content/Enemies/ZombiegirlW/Prefabs/Materials/zombie_body_diffuse.mat
T0121 | Assets/FPS/Features/Characters/Content/Enemies/ZombiegirlW/Prefabs/Materials/zombie_diffuse.mat
T0122 | Assets/FPS/Features/Characters/Content/Enemies/ZombiegirlW/Prefabs/Zombiegirl W Kurniawan.prefab
T0123 | Assets/FPS/Features/Characters/Content/Players/Brimstone/BrimstonePlayer.prefab
T0124 | Assets/FPS/Features/Characters/Content/Players/Brimstone/Materials/Body/AB_Sarge_S0_E_StimPack_MI1.mat
T0125 | Assets/FPS/Features/Characters/Content/Players/Brimstone/Materials/Body/CS_Sarge_S0_MI.mat
T0126 | Assets/FPS/Features/Characters/Content/Players/Brimstone/Materials/Body/TP_Core_Eye_MI.mat
T0127 | Assets/FPS/Features/Characters/Content/Players/Brimstone/Materials/Hands/FP_Sarge_S0_MI.mat
T0128 | Assets/FPS/Features/Characters/Content/Players/Brimstone/Models/Hand.fbx
T0129 | Assets/FPS/Features/Characters/Content/Players/Brimstone/Models/Human.fbx
T0130 | Assets/FPS/Features/Characters/Content/Players/Clove/ClovePlayer.prefab
T0131 | Assets/FPS/Features/Characters/Content/Players/Clove/Materials/Body/CS_Smonk_S0_Hair_MI.mat
T0132 | Assets/FPS/Features/Characters/Content/Players/Clove/Materials/Body/CS_Smonk_S0_MI.mat
T0133 | Assets/FPS/Features/Characters/Content/Players/Clove/Materials/Body/TP_Core_Eye_MI.mat
T0134 | Assets/FPS/Features/Characters/Content/Players/Clove/Materials/Hands/FP_Smonk_S0_MI.mat
T0135 | Assets/FPS/Features/Characters/Content/Players/Clove/Models/CloveHand.fbx
T0136 | Assets/FPS/Features/Characters/Content/Players/Gekko/GekkoPlayer.prefab
T0137 | Assets/FPS/Features/Characters/Content/Players/Gekko/Materials/Body/CS_AggroBot_S0_MI.mat
T0138 | Assets/FPS/Features/Characters/Content/Players/Gekko/Materials/Body/TP_AggroBot_S0_Glass_MI.mat
T0139 | Assets/FPS/Features/Characters/Content/Players/Gekko/Materials/Body/TP_Core_Eye_MI.mat
T0140 | Assets/FPS/Features/Characters/Content/Players/Gekko/Materials/Hands/FP_AggroBot_S0_MI.mat
T0141 | Assets/FPS/Features/Characters/Content/Players/Gekko/Models/Hand.fbx
T0142 | Assets/FPS/Features/Characters/Content/Players/Gekko/Models/Human.fbx
T0143 | Assets/FPS/Features/Characters/Content/Players/Sage/Materials/Body/CS_Thorne_S0_Hair_MI.mat
T0144 | Assets/FPS/Features/Characters/Content/Players/Sage/Materials/Body/CS_Thorne_S0_MI.mat
T0145 | Assets/FPS/Features/Characters/Content/Players/Sage/Materials/Body/TP_Core_Eye_MI.mat
T0146 | Assets/FPS/Features/Characters/Content/Players/Sage/Materials/Body/TP_Thorne_S0_Orb_MI.mat
T0147 | Assets/FPS/Features/Characters/Content/Players/Sage/Materials/Hands/FP_Thorne_S0_MI.mat
T0148 | Assets/FPS/Features/Characters/Content/Players/Sage/Materials/Hands/TP_Thorne_S0_MI.mat
T0149 | Assets/FPS/Features/Characters/Content/Players/Sage/Models/Hand.fbx
T0150 | Assets/FPS/Features/Characters/Content/Players/Sage/Models/Human.fbx
T0151 | Assets/FPS/Features/Characters/Content/Players/Sage/SagePlayer.prefab
T0152 | Assets/FPS/Features/Missions/Content/ApprovedProps/ColdStorage.prefab
T0153 | Assets/FPS/Features/Missions/Content/ApprovedProps/FumeHood.prefab
T0154 | Assets/FPS/Features/Missions/Content/ApprovedProps/LabSink.prefab
T0155 | Assets/FPS/Features/Missions/Content/ApprovedProps/LabWorkBench.prefab
T0156 | Assets/FPS/Features/Missions/Content/Prefabs/ReaderHint.prefab
T0157 | Assets/FPS/Features/Missions/Content/Prefabs/ReaderKeycap.prefab
T0158 | Assets/FPS/Features/Missions/Content/Prefabs/ReaderOption.prefab
T0159 | Assets/FPS/Features/Survival/Content/Effects/FireLoop.prefab
T0160 | Assets/FPS/Features/Survival/Content/Effects/FragBlast.prefab
T0161 | Assets/FPS/Features/Survival/Content/Effects/MedicalCompletion.prefab
T0162 | Assets/FPS/Features/Survival/Content/Effects/Scorch.prefab
T0163 | Assets/FPS/Features/Survival/Content/Effects/Source/HealEffect.prefab
T0164 | Assets/FPS/Features/Survival/Content/Materials/FlameFlipbook.mat
T0165 | Assets/FPS/Features/Survival/Content/Materials/LocalHeat.mat
T0166 | Assets/FPS/Features/Survival/Content/Materials/Outline0.mat
T0167 | Assets/FPS/Features/Survival/Content/Materials/Outline1.mat
T0168 | Assets/FPS/Features/Survival/Content/Materials/Outline2.mat
T0169 | Assets/FPS/Features/Survival/Content/Materials/Outline3.mat
T0170 | Assets/FPS/Features/Survival/Content/Materials/Scorch.mat
T0171 | Assets/FPS/Features/Survival/Content/Materials/ShockRing.mat
T0172 | Assets/FPS/Features/Survival/Content/Materials/Smoke.mat
T0173 | Assets/FPS/Features/Survival/Content/Materials/SoftEmbers.mat
T0174 | Assets/FPS/Features/Survival/Content/MedicalAnimation/BrimstoneSelfHeal.prefab
T0175 | Assets/FPS/Features/Survival/Content/MedicalAnimation/BrimstoneSelfInjection.prefab
T0176 | Assets/FPS/Features/Survival/Content/MedicalAnimation/CloveSelfHeal.prefab
T0177 | Assets/FPS/Features/Survival/Content/MedicalAnimation/CloveSelfInjection.prefab
T0178 | Assets/FPS/Features/Survival/Content/MedicalAnimation/GekkoSelfHeal.prefab
T0179 | Assets/FPS/Features/Survival/Content/MedicalAnimation/GekkoSelfInjection.prefab
T0180 | Assets/FPS/Features/Survival/Content/MedicalAnimation/SageSelfHeal.prefab
T0181 | Assets/FPS/Features/Survival/Content/MedicalAnimation/SageSelfInjection.prefab
T0182 | Assets/FPS/Features/Survival/Content/Prefabs/AntidotePickup.prefab
T0183 | Assets/FPS/Features/Survival/Content/Prefabs/FragGrenadePickup.prefab
T0184 | Assets/FPS/Features/Survival/Content/Prefabs/IncendiaryGrenadePickup.prefab
T0185 | Assets/FPS/Features/Survival/Content/Prefabs/MedkitPickup.prefab
T0186 | Assets/FPS/Features/Survival/Content/Resources/SurvivalCatalog.asset
T0187 | Assets/FPS/Features/UI/Content/Materials/HudText/Teko-Bold SDF Material (Gameplay HUD).mat
T0188 | Assets/FPS/Features/UI/Content/Materials/HudText/Teko-Bold SDF Material (HUD Outline).mat
T0189 | Assets/FPS/Features/UI/Content/Materials/HudText/Teko-Regular SDF Material (Gameplay HUD).mat
T0190 | Assets/FPS/Features/UI/Content/Materials/HudText/Teko-Regular SDF Material (HUD Outline).mat
T0191 | Assets/FPS/Features/UI/Content/MenuBackdrop/MenuBackdrop.prefab
T0192 | Assets/FPS/Features/UI/Content/Prefabs/ConfirmDialog.prefab
T0193 | Assets/FPS/Features/UI/Content/Prefabs/PlayerEntry_Tactical.prefab
T0194 | Assets/FPS/Features/UI/Content/Prefabs/SettingsPanel.prefab
T0195 | Assets/FPS/Features/UI/Content/Prefabs/TeamInventoryGroup.prefab
T0196 | Assets/FPS/Features/UI/Content/Prefabs/TeamInventoryRow.prefab
T0197 | Assets/FPS/Features/UI/Content/Resources/HudSkin/Fonts/Teko-Bold SDF.asset
T0198 | Assets/FPS/Features/UI/Content/Resources/HudSkin/Fonts/Teko-Regular SDF.asset
T0199 | Assets/FPS/Features/UI/Content/Resources/HudSkin/Fonts/Teko-Regular.ttf
T0200 | Assets/FPS/Features/UI/Content/Resources/HudSkin/SelectedTheme.asset
T0201 | Assets/FPS/Features/UI/Content/Sprites/bulllet_hole.mat
T0202 | Assets/FPS/Features/Weapons/Content/Bucky/Animations/BuckyAnim.controller
T0203 | Assets/FPS/Features/Weapons/Content/Bucky/Bucky.asset
T0204 | Assets/FPS/Features/Weapons/Content/Bucky/Bucky.fbx
T0205 | Assets/FPS/Features/Weapons/Content/Bucky/Bucky.prefab
T0206 | Assets/FPS/Features/Weapons/Content/Bucky/Bullets/BuckyShell.prefab
T0207 | Assets/FPS/Features/Weapons/Content/Bucky/Materials/Bullet/Bullets_Kingdom_MI.mat
T0208 | Assets/FPS/Features/Weapons/Content/Bucky/Materials/Gun/Emissive_Kingdom_MI.mat
T0209 | Assets/FPS/Features/Weapons/Content/Bucky/Materials/Gun/PumpShotgun_Kingdom_MI.mat
T0210 | Assets/FPS/Features/Weapons/Content/Bullet/Prefabs/BulletImpactStoneEffect.prefab
T0211 | Assets/FPS/Features/Weapons/Content/Classic/Animations/ClassicAnim.controller
T0212 | Assets/FPS/Features/Weapons/Content/Classic/Bullet/ClassicBullet.prefab
T0213 | Assets/FPS/Features/Weapons/Content/Classic/Classic.asset
T0214 | Assets/FPS/Features/Weapons/Content/Classic/Classic.fbx
T0215 | Assets/FPS/Features/Weapons/Content/Classic/Classic.prefab
T0216 | Assets/FPS/Features/Weapons/Content/Classic/Materials/Bullet/Bullets_S0_MI.001.mat
T0217 | Assets/FPS/Features/Weapons/Content/Classic/Materials/Decal/1P_Infantry2__Decals_MI.mat
T0218 | Assets/FPS/Features/Weapons/Content/Classic/Materials/Gun/1P_Infantry2_Tritium_MI.mat
T0219 | Assets/FPS/Features/Weapons/Content/Classic/Materials/Gun/BasePistol_Infantry2_MI.mat
T0220 | Assets/FPS/Features/Weapons/Content/FirstPerson/FPAnim.controller
T0221 | Assets/FPS/Features/Weapons/Content/Grenade/BrimstoneGrenadeThrow.asset
T0222 | Assets/FPS/Features/Weapons/Content/Grenade/CloveGrenadeThrow.asset
T0223 | Assets/FPS/Features/Weapons/Content/Grenade/Controllers/CloveGrenade_FP.controller
T0224 | Assets/FPS/Features/Weapons/Content/Odin/Animation/OdinAnim.controller
T0225 | Assets/FPS/Features/Weapons/Content/Odin/Materials/BulletMaterial/Bullets_S0_MI.mat
T0226 | Assets/FPS/Features/Weapons/Content/Odin/Materials/GunMaterial/HMG_S0_MI.mat
T0227 | Assets/FPS/Features/Weapons/Content/Odin/Materials/GunMaterial/Tritium_MI.mat
T0228 | Assets/FPS/Features/Weapons/Content/Odin/Materials/RedDot/Reddot_S0_MI.mat
T0229 | Assets/FPS/Features/Weapons/Content/Odin/Odin.asset
T0230 | Assets/FPS/Features/Weapons/Content/Odin/Odin.fbx
T0231 | Assets/FPS/Features/Weapons/Content/Odin/Odin.prefab
T0232 | Assets/FPS/Features/Weapons/Content/Operator/Animation/Operator.controller
T0233 | Assets/FPS/Features/Weapons/Content/Operator/Bullet/OperatorBullet.prefab
T0234 | Assets/FPS/Features/Weapons/Content/Operator/BulletMaterial/Bullets_Assault_MI.mat
T0235 | Assets/FPS/Features/Weapons/Content/Operator/GlassMaterial/Boltsniper_S0_Glass_MI.001.mat
T0236 | Assets/FPS/Features/Weapons/Content/Operator/GunMaterial/BoltSniper_Assault_MI.001.mat
T0237 | Assets/FPS/Features/Weapons/Content/Operator/GunMaterial/BoltSniper_Assault_MI.mat
T0238 | Assets/FPS/Features/Weapons/Content/Operator/Operator.asset
T0239 | Assets/FPS/Features/Weapons/Content/Operator/Operator.fbx
T0240 | Assets/FPS/Features/Weapons/Content/Operator/Operator.prefab
T0241 | Assets/FPS/Features/Weapons/Content/Operator/ScopeMaterial/BoltSniper_Assault_Scope_MI.mat
T0242 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Bucky/BrimstoneBucky_GenericPathBound.controller
T0243 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Bucky/Bucky3P.prefab
T0244 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Bucky/Bucky3P_Body.controller
T0245 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Bucky/Bucky3P_Gun.controller
T0246 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Bucky/CloveBucky3P_GNTP.controller
T0247 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Bucky/CloveBucky_GenericPathBound.controller
T0248 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Bucky/TP_Core_PumpShotgun_S0_Equip_UB.fbx
T0249 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Bucky/TP_Core_PumpShotgun_S0_Fire_UB.fbx
T0250 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Bucky/TP_Core_PumpShotgun_S0_IdlePose_UB.fbx
T0251 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Bucky/TP_Core_PumpShotgun_S0_Reload_UB.fbx
T0252 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Classic/BrimstoneClassic_GenericPathBound.controller
T0253 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Classic/Classic3P.prefab
T0254 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Classic/Classic3P_Body.controller
T0255 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Classic/Classic3P_Gun.controller
T0256 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Classic/CloveClassic3P_GNTP.controller
T0257 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Classic/CloveClassic_GenericPathBound.controller
T0258 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Classic/TP_Core_BasePistol_S0_Equip_UB.fbx
T0259 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Classic/TP_Core_BasePistol_S0_FireAdd_UB.fbx
T0260 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Classic/TP_Core_BasePistol_S0_IdlePose.fbx
T0261 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Classic/TP_Core_BasePistol_S0_IdlePose_UB.fbx
T0262 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Classic/TP_Core_BasePistol_S0_Reload_UB.fbx
T0263 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Odin/BrimstoneOdin_GenericPathBound.controller
T0264 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Odin/CloveOdin3P_ThirdPersonGun.controller
T0265 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Odin/CloveOdin_GenericPathBound.controller
T0266 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Odin/Odin3P.prefab
T0267 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Odin/Odin3P_Body.controller
T0268 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Odin/Odin3P_Gun.controller
T0269 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Odin/TP_Core_HMG_S0_Equip_UB.fbx
T0270 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Odin/TP_Core_HMG_S0_FireAdd_Montage.fbx
T0271 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Odin/TP_Core_HMG_S0_IdlePose_UB.fbx
T0272 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Odin/TP_Core_HMG_S0_Reload_UB.fbx
T0273 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/BrimstoneOperator_GenericPathBound.controller
T0274 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/CloveOperator3P_GNTP.controller
T0275 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/CloveOperator_GenericPathBound.controller
T0276 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/Operator3P.prefab
T0277 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/Operator3P_Body.controller
T0278 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/Operator3P_Gun.controller
T0279 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/TP_Core_Boltsniper_S0_Equip_UB.fbx
T0280 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/TP_Core_Boltsniper_S0_Fire_UB.fbx
T0281 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/TP_Core_Boltsniper_S0_IdlePose_UB.fbx
T0282 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Operator/TP_Core_Boltsniper_S0_Reload_UB.fbx
T0283 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Vandal/BrimstoneVandal_GenericPathBound.controller
T0284 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Vandal/CloveVandal3P_GNTP.controller
T0285 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Vandal/CloveVandal_GenericPathBound.controller
T0286 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Vandal/TP_Core_AK_S0_Equip_UB.fbx
T0287 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Vandal/TP_Core_AK_S0_FireAdd_Montage.fbx
T0288 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Vandal/TP_Core_AK_S0_IdlePose_UB.fbx
T0289 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Vandal/TP_Core_AK_S0_Reload_UB.fbx
T0290 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Vandal/Vandal3P.prefab
T0291 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Vandal/Vandal3P_Gun.controller
T0292 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Warden/BrimstoneWarden_GenericPathBound.controller
T0293 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Warden/CloveWarden_GenericPathBound.controller
T0294 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Warden/Warden3P_Gun.controller
T0295 | Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/Warden/Warden_3P.prefab
T0296 | Assets/FPS/Features/Weapons/Content/Vandal/Animation/VandalAnim.controller
T0297 | Assets/FPS/Features/Weapons/Content/Vandal/Bullet/VandalOdinBullet.prefab
T0298 | Assets/FPS/Features/Weapons/Content/Vandal/Materials/Bullet/Bullets_S0_MI.001.mat
T0299 | Assets/FPS/Features/Weapons/Content/Vandal/Materials/Decal/1P_Infantry2_Decals_Brown_MI.mat
T0300 | Assets/FPS/Features/Weapons/Content/Vandal/Materials/Decal/1P_Infantry2__Decals_MI.mat
T0301 | Assets/FPS/Features/Weapons/Content/Vandal/Materials/Gun/AK_Infantry2_MI.001.mat
T0302 | Assets/FPS/Features/Weapons/Content/Vandal/Materials/Gun/AK_Infantry2_MI.mat
T0303 | Assets/FPS/Features/Weapons/Content/Vandal/Materials/RedDot/RedDot_Infantry2_MI.mat
T0304 | Assets/FPS/Features/Weapons/Content/Vandal/Vandal.asset
T0305 | Assets/FPS/Features/Weapons/Content/Vandal/Vandal.fbx
T0306 | Assets/FPS/Features/Weapons/Content/Vandal/Vandal.prefab
T0307 | Assets/FPS/Features/Weapons/Content/Warden/Animation/WardenAnim.controller
T0308 | Assets/FPS/Features/Weapons/Content/Warden/Material/bullet/WardenBullet.mat
T0309 | Assets/FPS/Features/Weapons/Content/Warden/Material/glass/WardenGlass.mat
T0310 | Assets/FPS/Features/Weapons/Content/Warden/Material/gun/Warden.mat
T0311 | Assets/FPS/Features/Weapons/Content/Warden/Material/scope/WardenScope.mat
T0312 | Assets/FPS/Features/Weapons/Content/Warden/Warden.asset
T0313 | Assets/FPS/Features/Weapons/Content/Warden/Warden.prefab
T0314 | Assets/FPS/Features/Weapons/Data/ScriptableObjects/WeaponData/AKM.asset
T0315 | Assets/FPS/Features/Weapons/Data/ScriptableObjects/WeaponData/Pistol.asset
T0316 | Assets/FPS/Features/Weapons/Runtime/Bullet.cs
T0317 | Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Materials/AsylumExterior_Roof.mat
T0318 | Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Materials/AsylumExterior_Wall.mat
T0319 | Assets/FPS/Features/World/Content/AsylumFacility/Exterior/Materials/AsylumExterior_WindowTrim.mat
T0320 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Antlers.mat
T0321 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Antlers_2.mat
T0322 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Antlers_Wood.mat
T0323 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Bath.mat
T0324 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Bed.mat
T0325 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/BedFeather.mat
T0326 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Bench.mat
T0327 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/BigBoiler.mat
T0328 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/BigHangs 2.mat
T0329 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/BigHangs 3.mat
T0330 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/BigHangs.mat
T0331 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/BigKettle.mat
T0332 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/BigShelf.mat
T0333 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/BigShelf_Stock.mat
T0334 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Board.mat
T0335 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Box_V1.mat
T0336 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Box_V2.mat
T0337 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/CanOld.mat
T0338 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/CanOld_Damaged.mat
T0339 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Carpet.mat
T0340 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Case_Door.mat
T0341 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Case_Main.mat
T0342 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/ChairLeather.mat
T0343 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/ChairOffice.mat
T0344 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/ChairSchool.mat
T0345 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/ChairWhite.mat
T0346 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Chandelier.mat
T0347 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Crutches.mat
T0348 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Cupboard.mat
T0349 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/CupboardLight.mat
T0350 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/CupboardLight_Broken.mat
T0351 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Cupboard_Door.mat
T0352 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/CurtainsMedic.mat
T0353 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Decals.mat
T0354 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/DiningRoom_EnterFrame.mat
T0355 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/DiningRoom_EnterGlass.mat
T0356 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Door.mat
T0357 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/DoorD_Door.mat
T0358 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/DoorD_Frame.mat
T0359 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/DoorD_V2_Door.mat
T0360 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/DoorD_V2_Frame.mat
T0361 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/DoorD_V2_Window.mat
T0362 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Door_Frame.mat
T0363 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Door_Frame_V2.mat
T0364 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Door_Frame_V3.mat
T0365 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Door_V2.mat
T0366 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Door_V3.mat
T0367 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Elevator.mat
T0368 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Elevator_Door.mat
T0369 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/FilmProjector.mat
T0370 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Fridge_Case.mat
T0371 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Fridge_DoorD.mat
T0372 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Fridge_DoorH.mat
T0373 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/GH_frame.mat
T0374 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/GH_glass.mat
T0375 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/GR_Frame.mat
T0376 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/GR_Glass.mat
T0377 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Heater.mat
T0378 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Kettle.mat
T0379 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Keybord.mat
T0380 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/KitchenShelf.mat
T0381 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Lamp.mat
T0382 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/LampWall.mat
T0383 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/MainDoor.mat
T0384 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Map1stFloor.mat
T0385 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/MapFrame.mat
T0386 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/MapGroundFloor.mat
T0387 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Mattress.mat
T0388 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/MedRack.mat
T0389 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/MedRackDoor_L.mat
T0390 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/MedRackDoor_R.mat
T0391 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/MedRackDoor_V2.mat
T0392 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/MedRack_V2.mat
T0393 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/MirrorShelf_Case.mat
T0394 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/MirrorShelf_Door.mat
T0395 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/MorgueBox.mat
T0396 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/MorgueBox_Bed.mat
T0397 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/MorgueBox_Door.mat
T0398 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/MorgueTable.mat
T0399 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/MorgueWheelBed.mat
T0400 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Mug.mat
T0401 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/NeonLamp.mat
T0402 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/NeonLift.mat
T0403 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/PC_Monitor.mat
T0404 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Paper.mat
T0405 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Pillar.mat
T0406 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Pillar_Marble.mat
T0407 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Pillow.mat
T0408 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Pipe.mat
T0409 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Plate.mat
T0410 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Plate_Broken.mat
T0411 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/PosterHuman.mat
T0412 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Pot.mat
T0413 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/ProjectorCloth.mat
T0414 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/SheetRack.mat
T0415 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/SheetRackCase.mat
T0416 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Shower.mat
T0417 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/SingleLight.mat
T0418 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Sink.mat
T0419 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Sink_V1.mat
T0420 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/SmallMetalicCase.mat
T0421 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/SofaChair.mat
T0422 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Sofa_Base.mat
T0423 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Sofa_Bottom.mat
T0424 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Sofa_Old.mat
T0425 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Sofa_Pattern.mat
T0426 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Sofa_Pillows.mat
T0427 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Sofa_Pilow.mat
T0428 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Statue.mat
T0429 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/SugeryChair_Pillow.mat
T0430 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/SurgeryBed_Construction.mat
T0431 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/SurgeryBed_Matres.mat
T0432 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/SurgeryBed_Spring.mat
T0433 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/SurgeryChair_Construction.mat
T0434 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/SurgeryLamp.mat
T0435 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/SurgeryTable.mat
T0436 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/SurgeryWheelBad.mat
T0437 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Suspension.mat
T0438 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Suspension_V2.mat
T0439 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/TV_Retro.mat
T0440 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/TableKitchen.mat
T0441 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/TableOffice.mat
T0442 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/TableSchool.mat
T0443 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/TableSmall.mat
T0444 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/TableWhite.mat
T0445 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/TableWhiteKitchen.mat
T0446 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Table_Bed.mat
T0447 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Tank.mat
T0448 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Tank_V2.mat
T0449 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Tap.mat
T0450 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Television.mat
T0451 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Tiled/Tiles/Tiles_1.mat
T0452 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Tiled/Tiles/Tiles_10.mat
T0453 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Tiled/Tiles/Tiles_11.mat
T0454 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Tiled/Tiles/Tiles_12.mat
T0455 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Tiled/Tiles/Tiles_13.mat
T0456 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Tiled/Tiles/Tiles_2.mat
T0457 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Tiled/Tiles/Tiles_3.mat
T0458 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Tiled/Tiles/Tiles_4.mat
T0459 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Tiled/Tiles/Tiles_5.mat
T0460 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Tiled/Tiles/Tiles_6.mat
T0461 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Tiled/Tiles/Tiles_7.mat
T0462 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Tiled/Tiles/Tiles_8.mat
T0463 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Tiled/Tiles/Tiles_9.mat
T0464 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Tiled/Walls/Wall_1.mat
T0465 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Tiled/Walls/Wall_2.mat
T0466 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Tiled/Walls/Wall_3.mat
T0467 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Tiled/Walls/Wall_4.mat
T0468 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Tiled/Walls/Wall_6.mat
T0469 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Tiled/Walls/Wall_7.mat
T0470 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Toilet.mat
T0471 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/ToiletDoor.mat
T0472 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/ToiletWall.mat
T0473 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/WheelChair.mat
T0474 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Window.mat
T0475 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/WindowHall.mat
T0476 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/WindowToilet.mat
T0477 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Window_Barrier.mat
T0478 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Window_DayRoom.mat
T0479 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/WoodFloor.mat
T0480 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Wood_facing.mat
T0481 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Wood_facingFrame 1.mat
T0482 | Assets/FPS/Features/World/Content/AsylumFacility/Materials/Wood_facingFrame.mat
T0483 | Assets/FPS/Features/World/Content/AsylumFacility/Models/MorgueTable.fbx
T0484 | Assets/FPS/Features/World/Content/AsylumFacility/Models/NeonLift.fbx
T0485 | Assets/FPS/Features/World/Content/AsylumFacility/Models/SingleLight.fbx
T0486 | Assets/FPS/Features/World/Content/AsylumFacility/Models/Sink.fbx
T0487 | Assets/FPS/Features/World/Content/AsylumFacility/Models/Sofa.fbx
T0488 | Assets/FPS/Features/World/Content/AsylumFacility/Models/Statue.fbx
T0489 | Assets/FPS/Features/World/Content/AsylumFacility/Models/SurgeryBed.fbx
T0490 | Assets/FPS/Features/World/Content/AsylumFacility/Models/SurgeryChair.fbx
T0491 | Assets/FPS/Features/World/Content/AsylumFacility/Models/SurgeryLamp.fbx
T0492 | Assets/FPS/Features/World/Content/AsylumFacility/Models/TV_Retro.fbx
T0493 | Assets/FPS/Features/World/Content/AsylumFacility/Models/Window_Barrier.fbx
T0494 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Antlers.prefab
T0495 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Antlers_2.prefab
T0496 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Asylum.prefab
T0497 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Asylum_BaseConstruction.prefab
T0498 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Bath.prefab
T0499 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Bathroom_Shower.prefab
T0500 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Bathroom_ToiletsWall.prefab
T0501 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Bed.prefab
T0502 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/BedFeather.prefab
T0503 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Bench.prefab
T0504 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/BigBoiler.prefab
T0505 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/BigHangs.prefab
T0506 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/BigKettle.prefab
T0507 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/BigShelf.prefab
T0508 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/BigShelf_Stock.prefab
T0509 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Board.prefab
T0510 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Box_V1.prefab
T0511 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Box_V2.prefab
T0512 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/CanOld.prefab
T0513 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/CanOld_Damaged.prefab
T0514 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Carpet.prefab
T0515 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/CaseMetallic.prefab
T0516 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/ChairLeather.prefab
T0517 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/ChairOffice.prefab
T0518 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/ChairSchool.prefab
T0519 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/ChairWhite.prefab
T0520 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Chandelier.prefab
T0521 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Crutches.prefab
T0522 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Cupboard.prefab
T0523 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/CupboardLight.prefab
T0524 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/CupboardLight_Broken.prefab
T0525 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/CurtainsMedic.prefab
T0526 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/DiningRoom_EnterFrame.prefab
T0527 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/DoorD_V1.prefab
T0528 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/DoorD_V2.prefab
T0529 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Door_V1.prefab
T0530 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Door_V2.prefab
T0531 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Door_V3.prefab
T0532 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Elevator.prefab
T0533 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Elevator_Door.prefab
T0534 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/FilmProjector.prefab
T0535 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Fridge.prefab
T0536 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/GR_Glass.prefab
T0537 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/GateHouse_Window.prefab
T0538 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Heater.prefab
T0539 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Kettle.prefab
T0540 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Keyboard.prefab
T0541 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/KitchenShelf.prefab
T0542 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Lamp.prefab
T0543 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/LampWall.prefab
T0544 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/MainDoor.prefab
T0545 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Map1stFloor.prefab
T0546 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/MapGroundFloor.prefab
T0547 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Mattress.prefab
T0548 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/MedRack.prefab
T0549 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/MedRack_V2.prefab
T0550 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/MirrorShelf.prefab
T0551 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/MorgueBox.prefab
T0552 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/MorgueWheelBed.prefab
T0553 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Mug.prefab
T0554 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/NeonLamp 1.prefab
T0555 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/NeonLamp.prefab
T0556 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/NeonLift.prefab
T0557 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/PC_Monitor.prefab
T0558 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Paper.prefab
T0559 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Pillar.prefab
T0560 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Pillow.prefab
T0561 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Pipe.prefab
T0562 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Plate.prefab
T0563 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Plate_Broken.prefab
T0564 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/PosterHuman.prefab
T0565 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Pot.prefab
T0566 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/ProjectorCloth.prefab
T0567 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/SheetRack.prefab
T0568 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/SingleLight.prefab
T0569 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Sink_V1.prefab
T0570 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/SmallMetalicCase.prefab
T0571 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Sofa.prefab
T0572 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Sofa_Chair.prefab
T0573 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Statue.prefab
T0574 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/SurgeryTable.prefab
T0575 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/SurgeryWheelBad.prefab
T0576 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Suspension.prefab
T0577 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Suspension_V2.prefab
T0578 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/TableKitchen.prefab
T0579 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/TableOffice.prefab
T0580 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/TableSchool.prefab
T0581 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/TableSmall.prefab
T0582 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/TableWhite.prefab
T0583 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/TableWhiteKitchen.prefab
T0584 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Table_Bed.prefab
T0585 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Tank.prefab
T0586 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Tank_V2.prefab
T0587 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Tap.prefab
T0588 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Television.prefab
T0589 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Toilet.prefab
T0590 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/WheelChair.prefab
T0591 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Window.prefab
T0592 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/WindowHall.prefab
T0593 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/WindowToilet.prefab
T0594 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Window_Barrier.prefab
T0595 | Assets/FPS/Features/World/Content/AsylumFacility/Prefabs/Window_DayRoom.prefab
T0596 | Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show.unity
T0597 | Assets/FPS/Features/World/Content/AsylumFacility/Scenes/Source/Show_Assets.unity
T0598 | Assets/FPS/Features/World/Content/Barrels/Barrel_v1/Barrel_v1_LD1.prefab
T0599 | Assets/FPS/Features/World/Content/Barrels/Barrel_v1/Barrel_v1_LD2.prefab
T0600 | Assets/FPS/Features/World/Content/Barrels/Barrel_v1/Barrel_v1_LD3.prefab
T0601 | Assets/FPS/Features/World/Content/Barrels/Barrel_v1/Source/Barrel_v1.mat
T0602 | Assets/FPS/Features/World/Content/Barrels/Barrel_v2/Barrel_v2_quadro.prefab
T0603 | Assets/FPS/Features/World/Content/Barrels/Barrel_v2/Barrel_v2_single.prefab
T0604 | Assets/FPS/Features/World/Content/Barrels/Barrel_v2/Source/Barrel_v2.mat
T0605 | Assets/FPS/Features/World/Content/Barrels/Barrel_v3/Barrel_v3_quadro.prefab
T0606 | Assets/FPS/Features/World/Content/Barrels/Barrel_v3/Barrel_v3_single.prefab
T0607 | Assets/FPS/Features/World/Content/Barrels/Barrel_v3/Source/Barrel_v3.mat
T0608 | Assets/FPS/Features/World/Content/Boxes/Wooden_box_v1/Source/Wooden_box_v1.mat
T0609 | Assets/FPS/Features/World/Content/Boxes/Wooden_box_v1/Wooden_box_v1_LD1.prefab
T0610 | Assets/FPS/Features/World/Content/Boxes/Wooden_box_v1/Wooden_box_v1_LD1square.prefab
T0611 | Assets/FPS/Features/World/Content/Boxes/Wooden_box_v1/Wooden_box_v1_LD2.prefab
T0612 | Assets/FPS/Features/World/Content/Boxes/Wooden_box_v1/Wooden_box_v1_LD2square.prefab
T0613 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v1/Hangar_v1_full.prefab
T0614 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v1/Hangar_v1_half.prefab
T0615 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v1/Source/Hangar_v1.mat
T0616 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Hangar_v2.prefab
T0617 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Hangar_v2_1.prefab
T0618 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Hangar_v2_2.prefab
T0619 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Hangar_v2_3.prefab
T0620 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Hangar_v2_4.prefab
T0621 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Hangar_v2_5.prefab
T0622 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Hangar_v2_6.prefab
T0623 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Hangar_v2_7.prefab
T0624 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Hangar_v2_basic.prefab
T0625 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Hangar_v2_outbuilding.prefab
T0626 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Hangar_v2_outbuilding1.prefab
T0627 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Hangar_v2_outbuilding2.prefab
T0628 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Hangar_v2_outbuilding3.prefab
T0629 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v2/Source/Hangar_v2.mat
T0630 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v3/Hangar_v3.prefab
T0631 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v3/Hangar_v3_basic.prefab
T0632 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v3/Hangar_v3_outbuilding_1.prefab
T0633 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v3/Hangar_v3_outbuilding_2.prefab
T0634 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v3/Source/Hangar_v3.mat
T0635 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v4/Hangar_v4.prefab
T0636 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v4/Source/Hangar_v4.mat
T0637 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Hangar_v5_1_EP1.prefab
T0638 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Hangar_v5_1_EP2.prefab
T0639 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Hangar_v5_1_EP3.prefab
T0640 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Hangar_v5_1_EP4.prefab
T0641 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Hangar_v5_1_EP5.prefab
T0642 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Hangar_v5_1_EP6.prefab
T0643 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Hangar_v5_1_EP7.prefab
T0644 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Hangar_v5_1_TP1.prefab
T0645 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Hangar_v5_1_TP10.prefab
T0646 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Hangar_v5_1_TP2.prefab
T0647 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Hangar_v5_1_TP3.prefab
T0648 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Hangar_v5_1_TP4.prefab
T0649 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Hangar_v5_1_TP5.prefab
T0650 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Hangar_v5_1_TP6.prefab
T0651 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Hangar_v5_1_TP7.prefab
T0652 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Hangar_v5_1_TP8.prefab
T0653 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Hangar_v5_1_TP9.prefab
T0654 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Hangar_v5_2.prefab
T0655 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Hangar_v5_3.prefab
T0656 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Hangar_v5_4.prefab
T0657 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Hangar_v5_5.prefab
T0658 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v5/Source/Hangar_v5.mat
T0659 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v6/Hangar_v6_1.prefab
T0660 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v6/Hangar_v6_2.prefab
T0661 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v6/Hangar_v6_3.prefab
T0662 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v6/Hangar_v6_4.prefab
T0663 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v6/Source/Hangar_v6.mat
T0664 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v7/Hangar_v7.prefab
T0665 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangar_v7/Source/Hangar_v7.mat
T0666 | Assets/FPS/Features/World/Content/Buildings/Industrial/Hangars/Hangars_interior/Source/Hangars_interior_v1.mat
T0667 | Assets/FPS/Features/World/Content/BulletHole/bulletHole.prefab
T0668 | Assets/FPS/Features/World/Content/Campaign/Data/CampaignContentCatalog.asset
T0669 | Assets/FPS/Features/World/Content/Campaign/MorgueArena/TankArena_PartitionTiles.mat
T0670 | Assets/FPS/Features/World/Content/Campaign/MorgueArena/TankArena_ReceivingPartition.mat
T0671 | Assets/FPS/Features/World/Content/Campaign/Terrain/CompoundGrass.terrainlayer
T0672 | Assets/FPS/Features/World/Content/Containers/Cargo_container_v1/Cargo_container_v1_LD1close.prefab
T0673 | Assets/FPS/Features/World/Content/Containers/Cargo_container_v1/Cargo_container_v1_LD1doorL.prefab
T0674 | Assets/FPS/Features/World/Content/Containers/Cargo_container_v1/Cargo_container_v1_LD1doorR.prefab
T0675 | Assets/FPS/Features/World/Content/Containers/Cargo_container_v1/Cargo_container_v1_LD1open.prefab
T0676 | Assets/FPS/Features/World/Content/Containers/Cargo_container_v1/Cargo_container_v1_LD1through.prefab
T0677 | Assets/FPS/Features/World/Content/Containers/Cargo_container_v1/Cargo_container_v1_LD2close.prefab
T0678 | Assets/FPS/Features/World/Content/Containers/Cargo_container_v1/Cargo_container_v1_LD2open.prefab
T0679 | Assets/FPS/Features/World/Content/Containers/Cargo_container_v1/Cargo_container_v1_LD2through.prefab
T0680 | Assets/FPS/Features/World/Content/Containers/Cargo_container_v1/Source/Cargo_container_v1.mat
T0681 | Assets/FPS/Features/World/Content/Containers/Cargo_container_v1/Source/Cargo_container_v2.mat
T0682 | Assets/FPS/Features/World/Content/Containers/Cargo_container_v1/Source/Cargo_container_v3.mat
T0683 | Assets/FPS/Features/World/Content/Dumpsters/Dumpsters_v1/Dumpsters_v1_empty.prefab
T0684 | Assets/FPS/Features/World/Content/Dumpsters/Dumpsters_v1/Dumpsters_v1_garbadge.prefab
T0685 | Assets/FPS/Features/World/Content/Dumpsters/Dumpsters_v1/Source/Dumpsters_v1.mat
T0686 | Assets/FPS/Features/World/Content/ExperimentFacility/Materials/Source/Diffuse_01.mat
T0687 | Assets/FPS/Features/World/Content/ExperimentFacility/Materials/Source/Neon_01.mat
T0688 | Assets/FPS/Features/World/Content/ExperimentFacility/Materials/Source_Barrel_v2.mat
T0689 | Assets/FPS/Features/World/Content/ExperimentFacility/Materials/Source_Diffuse_01.mat
T0690 | Assets/FPS/Features/World/Content/ExperimentFacility/Materials/Source_Electric_box_v2.mat
T0691 | Assets/FPS/Features/World/Content/ExperimentFacility/Materials/Source_Electric_box_v3.mat
T0692 | Assets/FPS/Features/World/Content/ExperimentFacility/Materials/Source_Generator_v1.mat
T0693 | Assets/FPS/Features/World/Content/ExperimentFacility/Materials/Source_Neon_01.mat
T0694 | Assets/FPS/Features/World/Content/ExperimentFacility/Models/Source/Column_01_Top.FBX
T0695 | Assets/FPS/Features/World/Content/ExperimentFacility/Models/Source/Door_Arch_01.FBX
T0696 | Assets/FPS/Features/World/Content/ExperimentFacility/Models/Source/Door_Left_01.FBX
T0697 | Assets/FPS/Features/World/Content/ExperimentFacility/Models/Source/Fan_01.FBX
T0698 | Assets/FPS/Features/World/Content/ExperimentFacility/Models/Source/Floor_01.FBX
T0699 | Assets/FPS/Features/World/Content/ExperimentFacility/Models/Source/Floor_Small_01.FBX
T0700 | Assets/FPS/Features/World/Content/ExperimentFacility/Models/Source/Light_01.FBX
T0701 | Assets/FPS/Features/World/Content/ExperimentFacility/Models/Source/Roof_01.FBX
T0702 | Assets/FPS/Features/World/Content/ExperimentFacility/Models/Source/Roof_Angle_01.FBX
T0703 | Assets/FPS/Features/World/Content/ExperimentFacility/Models/Source/Roof_Angle_Large_01.FBX
T0704 | Assets/FPS/Features/World/Content/ExperimentFacility/Models/Source/Roof_Angle_Smal_01.FBX
T0705 | Assets/FPS/Features/World/Content/ExperimentFacility/Models/Source/Roof_Door_01.FBX
T0706 | Assets/FPS/Features/World/Content/ExperimentFacility/Models/Source/Wall_Arc_90_01.FBX
T0707 | Assets/FPS/Features/World/Content/ExperimentFacility/Models/Source/Wall_Arc_90_02.FBX
T0708 | Assets/FPS/Features/World/Content/ExperimentFacility/Models/Source/Wall_HalfArc_90_02.FBX
T0709 | Assets/FPS/Features/World/Content/ExperimentFacility/Models/Source/Wall_HalfArc_90_03.FBX
T0710 | Assets/FPS/Features/World/Content/ExperimentFacility/Models/Source/Wall_Simple_01.FBX
T0711 | Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Barrel.prefab
T0712 | Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Ceiling3x3.prefab
T0713 | Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/DoorDoubleOpen.prefab
T0714 | Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/DoorTransition6x1.prefab
T0715 | Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Door_Arch_01.prefab
T0716 | Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Door_Left_01.prefab
T0717 | Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/ElectricalCabinet.prefab
T0718 | Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Fan_01.prefab
T0719 | Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Floor3x3.prefab
T0720 | Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/FloorBand3x18.prefab
T0721 | Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Generator.prefab
T0722 | Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/LabEquipment/OmaxMicroscope.prefab
T0723 | Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Source/Column_01_Top.prefab
T0724 | Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Source/Door_Arch_01.prefab
T0725 | Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Source/Door_Left_01.prefab
T0726 | Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Source/Fan_01.prefab
T0727 | Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Source/Floor_01.prefab
T0728 | Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Source/Floor_Small_01.prefab
T0729 | Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Source/Light_01.prefab
T0730 | Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Source/Roof_01.prefab
T0731 | Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Source/Roof_02.prefab
T0732 | Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Source/Roof_Angle_01.prefab
T0733 | Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Source/Roof_Angle_Large_01.prefab
T0734 | Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Source/Roof_Angle_Smal_01.prefab
T0735 | Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Source/Roof_Door_01.prefab
T0736 | Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Source/Room_Big_Part_01.prefab
T0737 | Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Source/Room_Big_Part_02.prefab
T0738 | Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Source/Room_Big_Part_03.prefab
T0739 | Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Source/Room_Big_Part_04.prefab
T0740 | Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Source/Wall_Arc_90_01.prefab
T0741 | Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Source/Wall_Arc_90_02.prefab
T0742 | Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Source/Wall_HalfArc_90_02.prefab
T0743 | Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Source/Wall_HalfArc_90_03.prefab
T0744 | Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Source/Wall_Simple_01.prefab
T0745 | Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/WallCabinet.prefab
T0746 | Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Wall_HalfArc_90_02.prefab
T0747 | Assets/FPS/Features/World/Content/ExperimentFacility/Prefabs/Wall_Simple_01.prefab
T0748 | Assets/FPS/Features/World/Content/ExperimentFacility/Scenes/Source/Test_Map.unity
T0749 | Assets/FPS/Features/World/Content/Fences/Concrete_fences/Concrete_fence_v1/Concrete_fence_v1_L1.prefab
T0750 | Assets/FPS/Features/World/Content/Fences/Concrete_fences/Concrete_fence_v1/Concrete_fence_v1_L2.prefab
T0751 | Assets/FPS/Features/World/Content/Fences/Concrete_fences/Concrete_fence_v1/Concrete_fence_v1_c1.prefab
T0752 | Assets/FPS/Features/World/Content/Fences/Concrete_fences/Concrete_fence_v1/Concrete_fence_v1_c2.prefab
T0753 | Assets/FPS/Features/World/Content/Fences/Concrete_fences/Concrete_fence_v1/Concrete_fence_v1_c3.prefab
T0754 | Assets/FPS/Features/World/Content/Fences/Concrete_fences/Concrete_fence_v1/Concrete_fence_v1_c4.prefab
T0755 | Assets/FPS/Features/World/Content/Fences/Concrete_fences/Concrete_fence_v1/Concrete_fence_v1_column.prefab
T0756 | Assets/FPS/Features/World/Content/Fences/Concrete_fences/Concrete_fence_v1/Concrete_fence_v1_s1.prefab
T0757 | Assets/FPS/Features/World/Content/Fences/Concrete_fences/Concrete_fence_v1/Concrete_fence_v1_s2.prefab
T0758 | Assets/FPS/Features/World/Content/Fences/Concrete_fences/Concrete_fence_v1/Concrete_fence_v1_wall_set_v1.prefab
T0759 | Assets/FPS/Features/World/Content/Fences/Concrete_fences/Concrete_fence_v1/Concrete_fence_v1_wall_set_v2.prefab
T0760 | Assets/FPS/Features/World/Content/Fences/Concrete_fences/Concrete_fence_v1/Source/Concrete_fence_v1.mat
T0761 | Assets/FPS/Features/World/Content/Fences/Concrete_fences/Concrete_fence_v2/Concrete_fence_v2_Gate.prefab
T0762 | Assets/FPS/Features/World/Content/Fences/Concrete_fences/Concrete_fence_v2/Concrete_fence_v2_L.prefab
T0763 | Assets/FPS/Features/World/Content/Fences/Concrete_fences/Concrete_fence_v2/Concrete_fence_v2_S.prefab
T0764 | Assets/FPS/Features/World/Content/Fences/Concrete_fences/Concrete_fence_v2/Concrete_fence_v2_S_half.prefab
T0765 | Assets/FPS/Features/World/Content/Fences/Concrete_fences/Concrete_fence_v2/Concrete_fence_v2_end.prefab
T0766 | Assets/FPS/Features/World/Content/Fences/Concrete_fences/Concrete_fence_v2/Source/Concrete_fence_v2.mat
T0767 | Assets/FPS/Features/World/Content/Fences/Concrete_fences/UNIConcrete_fences/UNIConcrete_fence_v1_L.prefab
T0768 | Assets/FPS/Features/World/Content/Fences/Concrete_fences/UNIConcrete_fences/UNIConcrete_fence_v1_c1.prefab
T0769 | Assets/FPS/Features/World/Content/Fences/Concrete_fences/UNIConcrete_fences/UNIConcrete_fence_v1_c2.prefab
T0770 | Assets/FPS/Features/World/Content/Fences/Concrete_fences/UNIConcrete_fences/UNIConcrete_fence_v1_end.prefab
T0771 | Assets/FPS/Features/World/Content/Fences/Concrete_fences/UNIConcrete_fences/UNIConcrete_fence_v1_s.prefab
T0772 | Assets/FPS/Features/World/Content/Fences/Road_blocks/Road_block_v1/Road_block_v1.prefab
T0773 | Assets/FPS/Features/World/Content/Fences/Road_blocks/Road_block_v1/Source/Road_block_v1.mat
T0774 | Assets/FPS/Features/World/Content/Materials/BulletHole.mat
T0775 | Assets/FPS/Features/World/Content/Materials/FactoryConcrete.mat
T0776 | Assets/FPS/Features/World/Content/Oil_tanks/Oil_tank_v1/Oil_tank_v1.prefab
T0777 | Assets/FPS/Features/World/Content/Oil_tanks/Oil_tank_v1/Source/Oil_tank_v1.mat
T0778 | Assets/FPS/Features/World/Content/Oil_tanks/Oil_tank_v2/Oil_tank_v2.prefab
T0779 | Assets/FPS/Features/World/Content/Oil_tanks/Oil_tank_v2/Source/Oil_tank_v2.mat
T0780 | Assets/FPS/Features/World/Content/Other_props/Conditioners/Conditioner_v1/Conditioner_v1.prefab
T0781 | Assets/FPS/Features/World/Content/Other_props/Conditioners/Conditioner_v1/Source/Conditioner_v1.mat
T0782 | Assets/FPS/Features/World/Content/Other_props/Electric_box/Electric_box_v1/Electric_box_v1.prefab
T0783 | Assets/FPS/Features/World/Content/Other_props/Electric_box/Electric_box_v1/Source/Electric_box_v1.mat
T0784 | Assets/FPS/Features/World/Content/Other_props/Electric_box/Electric_box_v2/Electric_box_v2.prefab
T0785 | Assets/FPS/Features/World/Content/Other_props/Electric_box/Electric_box_v2/Source/Electric_box_v2.mat
T0786 | Assets/FPS/Features/World/Content/Other_props/Electric_box/Electric_box_v3/Electric_box_v3.prefab
T0787 | Assets/FPS/Features/World/Content/Other_props/Electric_box/Electric_box_v3/Source/Electric_box_v3.mat
T0788 | Assets/FPS/Features/World/Content/Other_props/Fans/Fan_v1/Fan_v1_1.prefab
T0789 | Assets/FPS/Features/World/Content/Other_props/Fans/Fan_v1/Fan_v1_2.prefab
T0790 | Assets/FPS/Features/World/Content/Other_props/Fans/Fan_v1/Source/Fan_v1.mat
T0791 | Assets/FPS/Features/World/Content/Other_props/Generators/Generator_v1/Generator_v1.prefab
T0792 | Assets/FPS/Features/World/Content/Other_props/Generators/Generator_v1/Source/Generator_v1.mat
T0793 | Assets/FPS/Features/World/Content/Other_props/Palets/Bags_on_pallet_v1/Bags_on_pallet_v1_1.prefab
T0794 | Assets/FPS/Features/World/Content/Other_props/Palets/Bags_on_pallet_v1/Bags_on_pallet_v1_2.prefab
T0795 | Assets/FPS/Features/World/Content/Other_props/Palets/Bags_on_pallet_v1/Source/Bags_on_pallet_v1.mat
T0796 | Assets/FPS/Features/World/Content/Other_props/Palets/Palet_v1/Palet_v1_set.prefab
T0797 | Assets/FPS/Features/World/Content/Other_props/Palets/Palet_v1/Palet_v1_single.prefab
T0798 | Assets/FPS/Features/World/Content/Other_props/Palets/Palet_v1/Source/Palet_v1.mat
T0799 | Assets/FPS/Features/World/Content/Other_props/Pipes/Industrial_pipes/Industrial_pipe_v1/Industrial_pipe_v1.prefab
T0800 | Assets/FPS/Features/World/Content/Other_props/Pipes/Industrial_pipes/Industrial_pipe_v1/Source/Industrial_pipe_v1.mat
T0801 | Assets/FPS/Features/World/Content/Other_props/Pipes/Pipe_sets/Pipes_set_v1/Pipes_set_v1_H_set_v1.prefab
T0802 | Assets/FPS/Features/World/Content/Other_props/Pipes/Pipe_sets/Pipes_set_v1/Pipes_set_v1_H_set_v2.prefab
T0803 | Assets/FPS/Features/World/Content/Other_props/Pipes/Pipe_sets/Pipes_set_v1/Pipes_set_v1_H_set_v3.prefab
T0804 | Assets/FPS/Features/World/Content/Other_props/Pipes/Pipe_sets/Pipes_set_v1/Pipes_set_v1_H_set_v4.prefab
T0805 | Assets/FPS/Features/World/Content/Other_props/Pipes/Pipe_sets/Pipes_set_v1/Pipes_set_v1_U_set_v1.prefab
T0806 | Assets/FPS/Features/World/Content/Other_props/Pipes/Pipe_sets/Pipes_set_v1/Pipes_set_v1_U_set_v2.prefab
T0807 | Assets/FPS/Features/World/Content/Other_props/Pipes/Pipe_sets/Pipes_set_v1/Pipes_set_v1_U_set_v3.prefab
T0808 | Assets/FPS/Features/World/Content/Other_props/Pipes/Pipe_sets/Pipes_set_v1/Pipes_set_v1_U_set_v4.prefab
T0809 | Assets/FPS/Features/World/Content/Other_props/Pipes/Pipe_sets/Pipes_set_v1/Pipes_set_v1_V_set_v1.prefab
T0810 | Assets/FPS/Features/World/Content/Other_props/Pipes/Pipe_sets/Pipes_set_v1/Pipes_set_v1_V_set_v2.prefab
T0811 | Assets/FPS/Features/World/Content/Other_props/Pipes/Pipe_sets/Pipes_set_v1/Pipes_set_v1_bend_d.prefab
T0812 | Assets/FPS/Features/World/Content/Other_props/Pipes/Pipe_sets/Pipes_set_v1/Pipes_set_v1_bend_d_H1.prefab
T0813 | Assets/FPS/Features/World/Content/Other_props/Pipes/Pipe_sets/Pipes_set_v1/Pipes_set_v1_bend_d_H2.prefab
T0814 | Assets/FPS/Features/World/Content/Other_props/Pipes/Pipe_sets/Pipes_set_v1/Pipes_set_v1_bend_s.prefab
T0815 | Assets/FPS/Features/World/Content/Other_props/Pipes/Pipe_sets/Pipes_set_v1/Pipes_set_v1_support.prefab
T0816 | Assets/FPS/Features/World/Content/Other_props/Pipes/Pipe_sets/Pipes_set_v1/Pipes_set_v1_tile_d1.prefab
T0817 | Assets/FPS/Features/World/Content/Other_props/Pipes/Pipe_sets/Pipes_set_v1/Pipes_set_v1_tile_d2.prefab
T0818 | Assets/FPS/Features/World/Content/Other_props/Pipes/Pipe_sets/Pipes_set_v1/Pipes_set_v1_tile_s1.prefab
T0819 | Assets/FPS/Features/World/Content/Other_props/Pipes/Pipe_sets/Pipes_set_v1/Pipes_set_v1_tile_s2.prefab
T0820 | Assets/FPS/Features/World/Content/Other_props/Pipes/Pipe_sets/Pipes_set_v1/Pipes_set_v1_vent_1.prefab
T0821 | Assets/FPS/Features/World/Content/Other_props/Pipes/Pipe_sets/Pipes_set_v1/Pipes_set_v1_vent_2.prefab
T0822 | Assets/FPS/Features/World/Content/Other_props/Pipes/Pipe_sets/Pipes_set_v1/Source/Pipes_set_v1.mat
T0823 | Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Source/Support_set_v1.mat
T0824 | Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge1_1.prefab
T0825 | Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge1_2.prefab
T0826 | Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge1_3.prefab
T0827 | Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge1_4.prefab
T0828 | Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge1_5.prefab
T0829 | Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge1_B1.prefab
T0830 | Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge1_E1.prefab
T0831 | Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge1_S1.prefab
T0832 | Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge1_S2.prefab
T0833 | Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge2_1.prefab
T0834 | Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge2_2.prefab
T0835 | Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge2_3.prefab
T0836 | Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge2_4.prefab
T0837 | Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge2_5.prefab
T0838 | Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge2_B1.prefab
T0839 | Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge2_E1.prefab
T0840 | Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge2_S1.prefab
T0841 | Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge2_S2.prefab
T0842 | Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge3_1.prefab
T0843 | Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge3_2.prefab
T0844 | Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge3_3.prefab
T0845 | Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge3_4.prefab
T0846 | Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge3_5.prefab
T0847 | Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge3_B1.prefab
T0848 | Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge3_E1.prefab
T0849 | Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge3_S1.prefab
T0850 | Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_bridge3_S2.prefab
T0851 | Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_railing1_1.prefab
T0852 | Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_railing1_2.prefab
T0853 | Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_railing1_3.prefab
T0854 | Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_railing2_1.prefab
T0855 | Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_railing2_2.prefab
T0856 | Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_railing2_3.prefab
T0857 | Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_railing3_1.prefab
T0858 | Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_railing3_2.prefab
T0859 | Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_railing3_3.prefab
T0860 | Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_support1_v.prefab
T0861 | Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_support2_v.prefab
T0862 | Assets/FPS/Features/World/Content/Other_props/Support_set/Support_set_v1/Support_set_v1_support3_v.prefab
T0863 | Assets/FPS/Features/World/Content/Particles/Dust/Dust_v1/Dust_v1.prefab
T0864 | Assets/FPS/Features/World/Content/Particles/Dust/Dust_v1/Source/Dust_v1.mat
T0865 | Assets/FPS/Features/World/Content/Particles/Smoke/Smoke_v1/Smoke_v1.prefab
T0866 | Assets/FPS/Features/World/Content/Particles/Smoke/Smoke_v1/Source/New Material.mat
T0867 | Assets/FPS/Features/World/Content/Roads/Floor_elevation_sets/UNIFloor_elevation_set_v1/UNIConcrete_wall_v1_S_L_1.prefab
T0868 | Assets/FPS/Features/World/Content/Roads/Floor_elevation_sets/UNIFloor_elevation_set_v1/UNIConcrete_wall_v1_S_L_2.prefab
T0869 | Assets/FPS/Features/World/Content/Roads/Floor_elevation_sets/UNIFloor_elevation_set_v1/UNIConcrete_wall_v1_S_R_1.prefab
T0870 | Assets/FPS/Features/World/Content/Roads/Floor_elevation_sets/UNIFloor_elevation_set_v1/UNIConcrete_wall_v1_S_R_2.prefab
T0871 | Assets/FPS/Features/World/Content/Roads/Floor_elevation_sets/UNIFloor_elevation_set_v1/UNIConcrete_wall_v1_S_left.prefab
T0872 | Assets/FPS/Features/World/Content/Roads/Floor_elevation_sets/UNIFloor_elevation_set_v1/UNIConcrete_wall_v1_S_middle.prefab
T0873 | Assets/FPS/Features/World/Content/Roads/Floor_elevation_sets/UNIFloor_elevation_set_v1/UNIConcrete_wall_v1_S_right.prefab
T0874 | Assets/FPS/Features/World/Content/Roads/Floor_elevation_sets/UNIFloor_elevation_set_v1/UNIConcrete_wall_v1_S_single.prefab
T0875 | Assets/FPS/Features/World/Content/Roads/Floor_elevation_sets/UNIFloor_elevation_set_v1/UNIConcrete_wall_v1_W_1.prefab
T0876 | Assets/FPS/Features/World/Content/Roads/Floor_elevation_sets/UNIFloor_elevation_set_v1/UNIConcrete_wall_v1_W_2.prefab
T0877 | Assets/FPS/Features/World/Content/Roads/Floor_elevation_sets/UNIFloor_elevation_set_v1/UNIConcrete_wall_v1_W_3.prefab
T0878 | Assets/FPS/Features/World/Content/Roads/Floor_elevation_sets/UNIFloor_elevation_set_v1/UNIConcrete_wall_v1_W_end_1.prefab
T0879 | Assets/FPS/Features/World/Content/Roads/Floor_elevation_sets/UNIFloor_elevation_set_v1/UNIConcrete_wall_v1_W_end_2.prefab
T0880 | Assets/FPS/Features/World/Content/Roads/Floor_elevation_sets/UNIFloor_elevation_set_v1/UNIConcrete_wall_v1_W_end_3.prefab
T0881 | Assets/FPS/Features/World/Content/Roads/Floor_elevation_sets/UNIFloor_elevation_set_v1/UNIConcrete_wall_v1_W_end_4.prefab
T0882 | Assets/FPS/Features/World/Content/Roads/Floor_elevation_sets/UNIFloor_elevation_set_v1/UNIConcrete_wall_v1_W_tile_1.prefab
T0883 | Assets/FPS/Features/World/Content/Roads/Floor_elevation_sets/UNIFloor_elevation_set_v1/UNIConcrete_wall_v1_W_tile_2.prefab
T0884 | Assets/FPS/Features/World/Content/Roads/Road_sets/FactoryRoads/FactoryRoad_Cross.prefab
T0885 | Assets/FPS/Features/World/Content/Roads/Road_sets/FactoryRoads/FactoryRoad_T.prefab
T0886 | Assets/FPS/Features/World/Content/Roads/Road_sets/Road_set_v1/Road_set_v1_b_bend_1.prefab
T0887 | Assets/FPS/Features/World/Content/Roads/Road_sets/Road_set_v1/Road_set_v1_b_bend_2.prefab
T0888 | Assets/FPS/Features/World/Content/Roads/Road_sets/Road_set_v1/Road_set_v1_b_bend_3.prefab
T0889 | Assets/FPS/Features/World/Content/Roads/Road_sets/Road_set_v1/Road_set_v1_b_floor.prefab
T0890 | Assets/FPS/Features/World/Content/Roads/Road_sets/Road_set_v1/Road_set_v1_road_up_1m_HD.prefab
T0891 | Assets/FPS/Features/World/Content/Roads/Road_sets/Road_set_v1/Road_set_v1_road_up_1m_LD.prefab
T0892 | Assets/FPS/Features/World/Content/Roads/Road_sets/Road_set_v1/Road_set_v1_road_up_2m_HD.prefab
T0893 | Assets/FPS/Features/World/Content/Roads/Road_sets/Road_set_v1/Road_set_v1_road_up_2m_LD.prefab
T0894 | Assets/FPS/Features/World/Content/Roads/Road_sets/Road_set_v1/Road_set_v1_road_up_3m_HD.prefab
T0895 | Assets/FPS/Features/World/Content/Roads/Road_sets/Road_set_v1/Road_set_v1_road_up_3m_LD.prefab
T0896 | Assets/FPS/Features/World/Content/Roads/Road_sets/Road_set_v1/Road_set_v1_s_bend_1.prefab
T0897 | Assets/FPS/Features/World/Content/Roads/Road_sets/Road_set_v1/Road_set_v1_s_bend_2.prefab
T0898 | Assets/FPS/Features/World/Content/Roads/Road_sets/Road_set_v1/Road_set_v1_s_floor.prefab
T0899 | Assets/FPS/Features/World/Content/Roads/Road_sets/Road_set_v1/Road_set_v1_s_road_up_1m_HD.prefab
T0900 | Assets/FPS/Features/World/Content/Roads/Road_sets/Road_set_v1/Road_set_v1_s_road_up_1m_LD.prefab
T0901 | Assets/FPS/Features/World/Content/Roads/Road_sets/Road_set_v1/Road_set_v1_s_road_up_2m_HD.prefab
T0902 | Assets/FPS/Features/World/Content/Roads/Road_sets/Road_set_v1/Road_set_v1_s_road_up_2m_LD.prefab
T0903 | Assets/FPS/Features/World/Content/Roads/Road_sets/Road_set_v1/Road_set_v1_s_tile_1.prefab
T0904 | Assets/FPS/Features/World/Content/Roads/Road_sets/Road_set_v1/Road_set_v1_s_tile_2.prefab
T0905 | Assets/FPS/Features/World/Content/Textures/Asphalt/Road_with_pavements_v1/Road_with_pavements_v1.mat
T0906 | Assets/FPS/Features/World/Content/Textures/Asphalt/Seamless_asphalt_v1/Seamless_asphalt_v1.mat
T0907 | Assets/FPS/Features/World/Content/Textures/Concrete_wall/UNIConcrete_walls/UNIConcrete_wall_v1/UNIConcrete_wall_v1.mat
T0908 | Assets/FPS/Features/World/Content/Textures/Concrete_wall/UNIConcrete_walls/UNIConcrete_wall_v2/UNIConcrete_wall_v2.mat
T0909 | Assets/FPS/Features/World/Content/Textures/Concrete_wall/UNIConcrete_walls/UNIConcrete_wall_v3/UNIConcrete_wall_v3.mat
T0910 | Assets/FPS/Features/World/Content/Textures/Grass/Grass_v1.mat
T0911 | Assets/FPS/Features/World/Content/Textures/Skyboxes/Skybox_v5.mat
T0912 | Assets/FPS/Features/World/Content/Textures/Skyboxes/Skybox_v9.mat
T0913 | Assets/FPS/Features/World/Content/Textures/Transparent/Lattice/Lattice_v1/Lattice_v1.mat
T0914 | Assets/FPS/Features/World/Content/Vegetation/DeadTrees/Materials/DeadTree_Mat.mat
T0915 | Assets/FPS/Features/World/Content/Vegetation/DeadTrees/Models/DeadTree_1.fbx
T0916 | Assets/FPS/Features/World/Content/Vegetation/DeadTrees/Models/DeadTree_2.fbx
T0917 | Assets/FPS/Features/World/Content/Vegetation/DeadTrees/Models/DeadTree_3.fbx
T0918 | Assets/FPS/Features/World/Content/Vegetation/DeadTrees/Models/DeadTree_4.fbx
T0919 | Assets/FPS/Features/World/Content/Vegetation/DeadTrees/Prefabs/DeadTree_1.prefab
T0920 | Assets/FPS/Features/World/Content/Vegetation/DeadTrees/Prefabs/DeadTree_2.prefab
T0921 | Assets/FPS/Features/World/Content/Vegetation/DeadTrees/Prefabs/DeadTree_3.prefab
T0922 | Assets/FPS/Features/World/Content/Vegetation/DeadTrees/Prefabs/DeadTree_4.prefab
T0923 | Assets/FPS/Features/World/Content/Vegetation/Grass/Materials/Grass_Mat.mat
T0924 | Assets/FPS/Features/World/Content/Vegetation/Grass/Materials/Tall_grass_Mat.mat
T0925 | Assets/FPS/Features/World/Content/Vegetation/Grass/Models/Grass_main_aged_1.fbx
T0926 | Assets/FPS/Features/World/Content/Vegetation/Grass/Models/Grass_main_aged_2.fbx
T0927 | Assets/FPS/Features/World/Content/Vegetation/Grass/Models/Grass_main_aged_3.fbx
T0928 | Assets/FPS/Features/World/Content/Vegetation/Grass/Models/Grass_main_dry_1.fbx
T0929 | Assets/FPS/Features/World/Content/Vegetation/Grass/Models/Grass_main_dry_2.fbx
T0930 | Assets/FPS/Features/World/Content/Vegetation/Grass/Models/Grass_main_dry_3.fbx
T0931 | Assets/FPS/Features/World/Content/Vegetation/Grass/Models/Grass_main_fresh_1.fbx
T0932 | Assets/FPS/Features/World/Content/Vegetation/Grass/Models/Grass_main_fresh_2.fbx
T0933 | Assets/FPS/Features/World/Content/Vegetation/Grass/Models/Grass_main_fresh_3.fbx
T0934 | Assets/FPS/Features/World/Content/Vegetation/Grass/Models/Grass_tall_high_1.fbx
T0935 | Assets/FPS/Features/World/Content/Vegetation/Grass/Models/Grass_tall_high_2.fbx
T0936 | Assets/FPS/Features/World/Content/Vegetation/Grass/Models/Grass_tall_high_3.fbx
T0937 | Assets/FPS/Features/World/Content/Vegetation/Grass/Models/Grass_tall_low_1.fbx
T0938 | Assets/FPS/Features/World/Content/Vegetation/Grass/Models/Grass_tall_low_2.fbx
T0939 | Assets/FPS/Features/World/Content/Vegetation/Grass/Models/Grass_tall_low_3.fbx
T0940 | Assets/FPS/Features/World/Content/Vegetation/Grass/Prefabs/Grass_main_aged_1.prefab
T0941 | Assets/FPS/Features/World/Content/Vegetation/Grass/Prefabs/Grass_main_aged_2.prefab
T0942 | Assets/FPS/Features/World/Content/Vegetation/Grass/Prefabs/Grass_main_aged_3.prefab
T0943 | Assets/FPS/Features/World/Content/Vegetation/Grass/Prefabs/Grass_main_dry_1.prefab
T0944 | Assets/FPS/Features/World/Content/Vegetation/Grass/Prefabs/Grass_main_dry_2.prefab
T0945 | Assets/FPS/Features/World/Content/Vegetation/Grass/Prefabs/Grass_main_dry_3.prefab
T0946 | Assets/FPS/Features/World/Content/Vegetation/Grass/Prefabs/Grass_main_fresh_1.prefab
T0947 | Assets/FPS/Features/World/Content/Vegetation/Grass/Prefabs/Grass_main_fresh_2.prefab
T0948 | Assets/FPS/Features/World/Content/Vegetation/Grass/Prefabs/Grass_main_fresh_3.prefab
T0949 | Assets/FPS/Features/World/Content/Vegetation/Grass/Prefabs/Grass_tall_high_1.prefab
T0950 | Assets/FPS/Features/World/Content/Vegetation/Grass/Prefabs/Grass_tall_high_2.prefab
T0951 | Assets/FPS/Features/World/Content/Vegetation/Grass/Prefabs/Grass_tall_high_3.prefab
T0952 | Assets/FPS/Features/World/Content/Vegetation/Grass/Prefabs/Grass_tall_low_1.prefab
T0953 | Assets/FPS/Features/World/Content/Vegetation/Grass/Prefabs/Grass_tall_low_2.prefab
T0954 | Assets/FPS/Features/World/Content/Vegetation/Grass/Prefabs/Grass_tall_low_3.prefab
T0955 | Assets/FPS/Features/World/Content/Vegetation/Pine/Materials/Bark_Mat.mat
T0956 | Assets/FPS/Features/World/Content/Vegetation/Pine/Materials/Clusters_Mat.mat
T0957 | Assets/FPS/Features/World/Content/Vegetation/Pine/Materials/Pine_big_1_Billboard_Mat.mat
T0958 | Assets/FPS/Features/World/Content/Vegetation/Pine/Materials/Pine_big_2_Billboard_Mat.mat
T0959 | Assets/FPS/Features/World/Content/Vegetation/Pine/Materials/Pine_big_3_Billboard_Mat.mat
T0960 | Assets/FPS/Features/World/Content/Vegetation/Pine/Materials/Pine_large_1_Billboard_Mat.mat
T0961 | Assets/FPS/Features/World/Content/Vegetation/Pine/Materials/Pine_large_2_Billboard_Mat.mat
T0962 | Assets/FPS/Features/World/Content/Vegetation/Pine/Materials/Pine_large_3_Billboard_Mat.mat
T0963 | Assets/FPS/Features/World/Content/Vegetation/Pine/Materials/Pine_medium_1_Billboard_Mat.mat
T0964 | Assets/FPS/Features/World/Content/Vegetation/Pine/Materials/Pine_medium_2_Billboard_Mat.mat
T0965 | Assets/FPS/Features/World/Content/Vegetation/Pine/Materials/Pine_medium_3_Billboard_Mat.mat
T0966 | Assets/FPS/Features/World/Content/Vegetation/Pine/Materials/Pine_sapling_1_Billboard_Mat.mat
T0967 | Assets/FPS/Features/World/Content/Vegetation/Pine/Materials/Pine_sapling_2_Billboard_Mat.mat
T0968 | Assets/FPS/Features/World/Content/Vegetation/Pine/Materials/Pine_sapling_3_Billboard_Mat.mat
T0969 | Assets/FPS/Features/World/Content/Vegetation/Pine/Materials/Pine_small_1_Billboard_Mat.mat
T0970 | Assets/FPS/Features/World/Content/Vegetation/Pine/Materials/Pine_small_2_Billboard_Mat.mat
T0971 | Assets/FPS/Features/World/Content/Vegetation/Pine/Materials/Pine_small_3_Billboard_Mat.mat
T0972 | Assets/FPS/Features/World/Content/Vegetation/Pine/Models/Pine_big_1.fbx
T0973 | Assets/FPS/Features/World/Content/Vegetation/Pine/Models/Pine_big_2.fbx
T0974 | Assets/FPS/Features/World/Content/Vegetation/Pine/Models/Pine_big_3.fbx
T0975 | Assets/FPS/Features/World/Content/Vegetation/Pine/Models/Pine_large_1.fbx
T0976 | Assets/FPS/Features/World/Content/Vegetation/Pine/Models/Pine_large_2.fbx
T0977 | Assets/FPS/Features/World/Content/Vegetation/Pine/Models/Pine_large_3.fbx
T0978 | Assets/FPS/Features/World/Content/Vegetation/Pine/Models/Pine_medium_1.fbx
T0979 | Assets/FPS/Features/World/Content/Vegetation/Pine/Models/Pine_medium_2.fbx
T0980 | Assets/FPS/Features/World/Content/Vegetation/Pine/Models/Pine_medium_3.fbx
T0981 | Assets/FPS/Features/World/Content/Vegetation/Pine/Models/Pine_sapling_1.fbx
T0982 | Assets/FPS/Features/World/Content/Vegetation/Pine/Models/Pine_sapling_2.fbx
T0983 | Assets/FPS/Features/World/Content/Vegetation/Pine/Models/Pine_sapling_3.fbx
T0984 | Assets/FPS/Features/World/Content/Vegetation/Pine/Models/Pine_small_1.fbx
T0985 | Assets/FPS/Features/World/Content/Vegetation/Pine/Models/Pine_small_2.fbx
T0986 | Assets/FPS/Features/World/Content/Vegetation/Pine/Models/Pine_small_3.fbx
T0987 | Assets/FPS/Features/World/Content/Vegetation/Pine/Prefabs/Pine_big_1.prefab
T0988 | Assets/FPS/Features/World/Content/Vegetation/Pine/Prefabs/Pine_big_2.prefab
T0989 | Assets/FPS/Features/World/Content/Vegetation/Pine/Prefabs/Pine_big_3.prefab
T0990 | Assets/FPS/Features/World/Content/Vegetation/Pine/Prefabs/Pine_large_1.prefab
T0991 | Assets/FPS/Features/World/Content/Vegetation/Pine/Prefabs/Pine_large_2.prefab
T0992 | Assets/FPS/Features/World/Content/Vegetation/Pine/Prefabs/Pine_large_3.prefab
T0993 | Assets/FPS/Features/World/Content/Vegetation/Pine/Prefabs/Pine_medium_1.prefab
T0994 | Assets/FPS/Features/World/Content/Vegetation/Pine/Prefabs/Pine_medium_2.prefab
T0995 | Assets/FPS/Features/World/Content/Vegetation/Pine/Prefabs/Pine_medium_3.prefab
T0996 | Assets/FPS/Features/World/Content/Vegetation/Pine/Prefabs/Pine_sapling_1.prefab
T0997 | Assets/FPS/Features/World/Content/Vegetation/Pine/Prefabs/Pine_sapling_2.prefab
T0998 | Assets/FPS/Features/World/Content/Vegetation/Pine/Prefabs/Pine_sapling_3.prefab
T0999 | Assets/FPS/Features/World/Content/Vegetation/Pine/Prefabs/Pine_small_1.prefab
T1000 | Assets/FPS/Features/World/Content/Vegetation/Pine/Prefabs/Pine_small_2.prefab
T1001 | Assets/FPS/Features/World/Content/Vegetation/Pine/Prefabs/Pine_small_3.prefab
T1002 | Assets/FPS/Features/World/Content/Vehicles/Helicopters/Mi24/Animations/Mi24_Doors.controller
T1003 | Assets/FPS/Features/World/Content/Vehicles/Helicopters/Mi24/Materials/Cabin.mat
T1004 | Assets/FPS/Features/World/Content/Vehicles/Helicopters/Mi24/Materials/Fuselage.mat
T1005 | Assets/FPS/Features/World/Content/Vehicles/Helicopters/Mi24/Materials/Interior.mat
T1006 | Assets/FPS/Features/World/Content/Vehicles/Helicopters/Mi24/Models/Mi24_DoorAnimated.fbx
T1007 | Assets/FPS/Features/World/Content/Vehicles/Helicopters/Mi24/Models/Mi24_Insertion.fbx
T1008 | Assets/FPS/Features/World/Content/Vehicles/Helicopters/Mi24/Prefabs/Mi24_DoorAnimated.prefab
T1009 | Assets/FPS/Features/World/Content/Vehicles/Helicopters/Mi24/Prefabs/Mi24_Insertion.prefab
T1010 | Assets/FPS/Features/World/Content/Vehicles/Helicopters/RappelRope/Materials/RappelRope_Woven.mat
T1011 | Assets/FPS/Features/World/Content/Vehicles/Helicopters/RappelRope/Prefabs/RappelFloorLead.prefab
T1012 | Assets/FPS/Features/World/Content/Vehicles/Helicopters/RappelRope/Prefabs/RappelRope.prefab
T1013 | Assets/FPS/Features/World/Generated/ColdLedger/ExtractionApproach.playable
T1014 | Assets/FPS/Features/World/Generated/ColdLedger/ExtractionOutro.playable
T1015 | Assets/FPS/Features/World/Generated/ColdLedger/Insertion.playable
T1016 | Assets/FPS/Scenes/GameScene.unity
T1017 | Assets/FPS/Scenes/LobbyScene.unity
T1018 | Assets/FPS/Scenes/MainMenu.unity
T1019 | Assets/Resources/PlayerPrefabCatalog.asset
T1020 | Assets/ThirdParty/ApprovedProps/LAB_C2/Materials/Material.mat
T1021 | Assets/ThirdParty/ApprovedProps/LAB_C2/Materials/body.mat
T1022 | Assets/ThirdParty/ApprovedProps/LAB_C2/Models/LAB_C2.fbx
T1023 | Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/Material.003.mat
T1024 | Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/Material.005.mat
T1025 | Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/body.mat
T1026 | Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/coat_logo.003.mat
T1027 | Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/cylinder.mat
T1028 | Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/dest_mid_wall.mat
T1029 | Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/phone_screen.mat
T1030 | Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/wall.001.mat
T1031 | Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/wall.mat
T1032 | Assets/ThirdParty/ApprovedProps/LAB_C3/Materials/watch.mat
T1033 | Assets/ThirdParty/ApprovedProps/LAB_C3/Models/LAB_C3.fbx
T1034 | Assets/ThirdParty/Imported/ProjectSettingsPack/Font/Xolonium-Bold.otf
T1035 | Assets/ThirdParty/UIKit/Fonts/Xolonium-Bold SDF.asset
T1036 | Assets/ThirdParty/UIKit/Sprites/AbilitiesIcon.asset
T1037 | Assets/ThirdParty/UIKit/Sprites/AbilityMarker.asset
T1038 | Assets/ThirdParty/UIKit/Sprites/AchievementFrame.asset
T1039 | Assets/ThirdParty/UIKit/Sprites/AchievementFrameAward.asset
T1040 | Assets/ThirdParty/UIKit/Sprites/AchievementFrameAwardCircle.asset
T1041 | Assets/ThirdParty/UIKit/Sprites/AchievementFrameBlocker.asset
T1042 | Assets/ThirdParty/UIKit/Sprites/AchievementsBackground.asset
T1043 | Assets/ThirdParty/UIKit/Sprites/Ak48.asset
T1044 | Assets/ThirdParty/UIKit/Sprites/AlphaBar.asset
T1045 | Assets/ThirdParty/UIKit/Sprites/AmmoIcon.asset
T1046 | Assets/ThirdParty/UIKit/Sprites/Anarchy.asset
T1047 | Assets/ThirdParty/UIKit/Sprites/Axe.asset
T1048 | Assets/ThirdParty/UIKit/Sprites/AxeKhaki.asset
T1049 | Assets/ThirdParty/UIKit/Sprites/Back_star.asset
T1050 | Assets/ThirdParty/UIKit/Sprites/Back_store.asset
T1051 | Assets/ThirdParty/UIKit/Sprites/Back_upgrade.asset
T1052 | Assets/ThirdParty/UIKit/Sprites/Background.asset
T1053 | Assets/ThirdParty/UIKit/Sprites/BackgroundFrame.asset
T1054 | Assets/ThirdParty/UIKit/Sprites/BadFlyLogo.asset
T1055 | Assets/ThirdParty/UIKit/Sprites/BioRifle1.asset
T1056 | Assets/ThirdParty/UIKit/Sprites/BioRifle2.asset
T1057 | Assets/ThirdParty/UIKit/Sprites/BlackBackground.asset
T1058 | Assets/ThirdParty/UIKit/Sprites/Blocker_0.asset
T1059 | Assets/ThirdParty/UIKit/Sprites/BloodBorderTB.asset
T1060 | Assets/ThirdParty/UIKit/Sprites/Bluebar.asset
T1061 | Assets/ThirdParty/UIKit/Sprites/BonusIcon.asset
T1062 | Assets/ThirdParty/UIKit/Sprites/Bow.asset
T1063 | Assets/ThirdParty/UIKit/Sprites/Boxer.asset
T1064 | Assets/ThirdParty/UIKit/Sprites/BronzeStar.asset
T1065 | Assets/ThirdParty/UIKit/Sprites/Button1.asset
T1066 | Assets/ThirdParty/UIKit/Sprites/Button2.asset
T1067 | Assets/ThirdParty/UIKit/Sprites/Button3.asset
T1068 | Assets/ThirdParty/UIKit/Sprites/Button4.asset
T1069 | Assets/ThirdParty/UIKit/Sprites/ButtonBackground.asset
T1070 | Assets/ThirdParty/UIKit/Sprites/ButtonBackground_0.asset
T1071 | Assets/ThirdParty/UIKit/Sprites/ButtonFrame.asset
T1072 | Assets/ThirdParty/UIKit/Sprites/Buttons_Exit.asset
T1073 | Assets/ThirdParty/UIKit/Sprites/Buttons_Reset.asset
T1074 | Assets/ThirdParty/UIKit/Sprites/Carabine.asset
T1075 | Assets/ThirdParty/UIKit/Sprites/Chainsaw.asset
T1076 | Assets/ThirdParty/UIKit/Sprites/CharBackground.asset
T1077 | Assets/ThirdParty/UIKit/Sprites/CharFrame.asset
T1078 | Assets/ThirdParty/UIKit/Sprites/Checkbox_Back.asset
T1079 | Assets/ThirdParty/UIKit/Sprites/Checkbox_Sign.asset
T1080 | Assets/ThirdParty/UIKit/Sprites/Checkmark.asset
T1081 | Assets/ThirdParty/UIKit/Sprites/Circle1.asset
T1082 | Assets/ThirdParty/UIKit/Sprites/Circle2.asset
T1083 | Assets/ThirdParty/UIKit/Sprites/CircleBackground.asset
T1084 | Assets/ThirdParty/UIKit/Sprites/CircleCenter.asset
T1085 | Assets/ThirdParty/UIKit/Sprites/ClassIcon.asset
T1086 | Assets/ThirdParty/UIKit/Sprites/CodexButton.asset
T1087 | Assets/ThirdParty/UIKit/Sprites/CollectibleAlloys.asset
T1088 | Assets/ThirdParty/UIKit/Sprites/CollectibleMicrochips.asset
T1089 | Assets/ThirdParty/UIKit/Sprites/CollectibleMicromanip.asset
T1090 | Assets/ThirdParty/UIKit/Sprites/CollectibleNanotubes.asset
T1091 | Assets/ThirdParty/UIKit/Sprites/CollectibleParts.asset
T1092 | Assets/ThirdParty/UIKit/Sprites/CollectibleScon.asset
T1093 | Assets/ThirdParty/UIKit/Sprites/Combo_Back.asset
T1094 | Assets/ThirdParty/UIKit/Sprites/Combo_ExpandedBack.asset
T1095 | Assets/ThirdParty/UIKit/Sprites/ComingSoon.asset
T1096 | Assets/ThirdParty/UIKit/Sprites/Commando.asset
T1097 | Assets/ThirdParty/UIKit/Sprites/CraftIcon.asset
T1098 | Assets/ThirdParty/UIKit/Sprites/CreditIcon.asset
T1099 | Assets/ThirdParty/UIKit/Sprites/Crossbow.asset
T1100 | Assets/ThirdParty/UIKit/Sprites/CrystalIcon.asset
T1101 | Assets/ThirdParty/UIKit/Sprites/CursorActive.asset
T1102 | Assets/ThirdParty/UIKit/Sprites/CursorRing.asset
T1103 | Assets/ThirdParty/UIKit/Sprites/DE2Logo.asset
T1104 | Assets/ThirdParty/UIKit/Sprites/DataIcons_Bonus.asset
T1105 | Assets/ThirdParty/UIKit/Sprites/DataIcons_Effect.asset
T1106 | Assets/ThirdParty/UIKit/Sprites/DataIcons_Empty.asset
T1107 | Assets/ThirdParty/UIKit/Sprites/DataIcons_HP.asset
T1108 | Assets/ThirdParty/UIKit/Sprites/DataIcons_Power.asset
T1109 | Assets/ThirdParty/UIKit/Sprites/DataIcons_Stamina.asset
T1110 | Assets/ThirdParty/UIKit/Sprites/DataRow.asset
T1111 | Assets/ThirdParty/UIKit/Sprites/DavisIcon.asset
T1112 | Assets/ThirdParty/UIKit/Sprites/DeadEffectLogo.asset
T1113 | Assets/ThirdParty/UIKit/Sprites/Destroyer.asset
T1114 | Assets/ThirdParty/UIKit/Sprites/DisplayReflection.asset
T1115 | Assets/ThirdParty/UIKit/Sprites/DnaIcon.asset
T1116 | Assets/ThirdParty/UIKit/Sprites/Dreadnought.asset
T1117 | Assets/ThirdParty/UIKit/Sprites/Element.asset
T1118 | Assets/ThirdParty/UIKit/Sprites/Elite.asset
T1119 | Assets/ThirdParty/UIKit/Sprites/EmptyCircle.asset
T1120 | Assets/ThirdParty/UIKit/Sprites/EquipIcon.asset
T1121 | Assets/ThirdParty/UIKit/Sprites/EquipWindow.asset
T1122 | Assets/ThirdParty/UIKit/Sprites/Exit_0.asset
T1123 | Assets/ThirdParty/UIKit/Sprites/Exit_1.asset
T1124 | Assets/ThirdParty/UIKit/Sprites/Explosion_0.asset
T1125 | Assets/ThirdParty/UIKit/Sprites/Felina.asset
T1126 | Assets/ThirdParty/UIKit/Sprites/FingerAni_circle.asset
T1127 | Assets/ThirdParty/UIKit/Sprites/FingerAni_label1.asset
T1128 | Assets/ThirdParty/UIKit/Sprites/FingerAni_label2.asset
T1129 | Assets/ThirdParty/UIKit/Sprites/FingerAni_label3.asset
T1130 | Assets/ThirdParty/UIKit/Sprites/FingerAni_label4.asset
T1131 | Assets/ThirdParty/UIKit/Sprites/Fingerprint.asset
T1132 | Assets/ThirdParty/UIKit/Sprites/FingerprintPoint.asset
T1133 | Assets/ThirdParty/UIKit/Sprites/FlashLight_Body.asset
T1134 | Assets/ThirdParty/UIKit/Sprites/FlashLight_Light.asset
T1135 | Assets/ThirdParty/UIKit/Sprites/FovReductor2.asset
T1136 | Assets/ThirdParty/UIKit/Sprites/FragGrenade.asset
T1137 | Assets/ThirdParty/UIKit/Sprites/Frame.asset
T1138 | Assets/ThirdParty/UIKit/Sprites/FramePercentage.asset
T1139 | Assets/ThirdParty/UIKit/Sprites/Fusion1.asset
T1140 | Assets/ThirdParty/UIKit/Sprites/Fusion2.asset
T1141 | Assets/ThirdParty/UIKit/Sprites/GaussPistol.asset
T1142 | Assets/ThirdParty/UIKit/Sprites/GearShopIcon.asset
T1143 | Assets/ThirdParty/UIKit/Sprites/GeneralIcon.asset
T1144 | Assets/ThirdParty/UIKit/Sprites/GenericButton.asset
T1145 | Assets/ThirdParty/UIKit/Sprites/GenericButton_0.asset
T1146 | Assets/ThirdParty/UIKit/Sprites/GenericWindow.asset
T1147 | Assets/ThirdParty/UIKit/Sprites/Generic_01.asset
T1148 | Assets/ThirdParty/UIKit/Sprites/Generic_03.asset
T1149 | Assets/ThirdParty/UIKit/Sprites/Generic_04.asset
T1150 | Assets/ThirdParty/UIKit/Sprites/Generic_08.asset
T1151 | Assets/ThirdParty/UIKit/Sprites/GoldStar.asset
T1152 | Assets/ThirdParty/UIKit/Sprites/GunShopIcon.asset
T1153 | Assets/ThirdParty/UIKit/Sprites/GunnarImage2.asset
T1154 | Assets/ThirdParty/UIKit/Sprites/HTCVive_movement.asset
T1155 | Assets/ThirdParty/UIKit/Sprites/HTCVive_side0.asset
T1156 | Assets/ThirdParty/UIKit/Sprites/HTCVive_side1.asset
T1157 | Assets/ThirdParty/UIKit/Sprites/HTCVive_side2.asset
T1158 | Assets/ThirdParty/UIKit/Sprites/HTCVive_top0.asset
T1159 | Assets/ThirdParty/UIKit/Sprites/HTCVive_top1.asset
T1160 | Assets/ThirdParty/UIKit/Sprites/HTCVive_top2.asset
T1161 | Assets/ThirdParty/UIKit/Sprites/Hacking_FieldBackground.asset
T1162 | Assets/ThirdParty/UIKit/Sprites/Hacking_Icons_S1.asset
T1163 | Assets/ThirdParty/UIKit/Sprites/Hacking_Icons_S10.asset
T1164 | Assets/ThirdParty/UIKit/Sprites/Hacking_Icons_S11.asset
T1165 | Assets/ThirdParty/UIKit/Sprites/Hacking_Icons_S12.asset
T1166 | Assets/ThirdParty/UIKit/Sprites/Hacking_Icons_S13.asset
T1167 | Assets/ThirdParty/UIKit/Sprites/Hacking_Icons_S14.asset
T1168 | Assets/ThirdParty/UIKit/Sprites/Hacking_Icons_S15.asset
T1169 | Assets/ThirdParty/UIKit/Sprites/Hacking_Icons_S2.asset
T1170 | Assets/ThirdParty/UIKit/Sprites/Hacking_Icons_S3.asset
T1171 | Assets/ThirdParty/UIKit/Sprites/Hacking_Icons_S4.asset
T1172 | Assets/ThirdParty/UIKit/Sprites/Hacking_Icons_S5.asset
T1173 | Assets/ThirdParty/UIKit/Sprites/Hacking_Icons_S6.asset
T1174 | Assets/ThirdParty/UIKit/Sprites/Hacking_Icons_S7.asset
T1175 | Assets/ThirdParty/UIKit/Sprites/Hacking_Icons_S8.asset
T1176 | Assets/ThirdParty/UIKit/Sprites/Hacking_Icons_S9.asset
T1177 | Assets/ThirdParty/UIKit/Sprites/Hacking_Selector.asset
T1178 | Assets/ThirdParty/UIKit/Sprites/Hacking_exclamation.asset
T1179 | Assets/ThirdParty/UIKit/Sprites/Hacking_panelBackground.asset
T1180 | Assets/ThirdParty/UIKit/Sprites/Hacking_smallCircle.asset
T1181 | Assets/ThirdParty/UIKit/Sprites/Hacking_timerCircle.asset
T1182 | Assets/ThirdParty/UIKit/Sprites/Hand.asset
T1183 | Assets/ThirdParty/UIKit/Sprites/Hazards_Biohazard.asset
T1184 | Assets/ThirdParty/UIKit/Sprites/Hazards_Blood.asset
T1185 | Assets/ThirdParty/UIKit/Sprites/Hazards_Exclamation.asset
T1186 | Assets/ThirdParty/UIKit/Sprites/Hazards_Nuclear.asset
T1187 | Assets/ThirdParty/UIKit/Sprites/Headshot.asset
T1188 | Assets/ThirdParty/UIKit/Sprites/HeavyMachineGun.asset
T1189 | Assets/ThirdParty/UIKit/Sprites/HelpIcon.asset
T1190 | Assets/ThirdParty/UIKit/Sprites/HelpWindow.asset
T1191 | Assets/ThirdParty/UIKit/Sprites/HelpWindow_0.asset
T1192 | Assets/ThirdParty/UIKit/Sprites/INNER CIRCLE_Layer 30.asset
T1193 | Assets/ThirdParty/UIKit/Sprites/INNER CIRCLE_red center light.asset
T1194 | Assets/ThirdParty/UIKit/Sprites/INNER CIRCLE_red circle light.asset
T1195 | Assets/ThirdParty/UIKit/Sprites/IceAxe.asset
T1196 | Assets/ThirdParty/UIKit/Sprites/IconBackground.asset
T1197 | Assets/ThirdParty/UIKit/Sprites/ImplantShopIcon.asset
T1198 | Assets/ThirdParty/UIKit/Sprites/InfoMiniIcon.asset
T1199 | Assets/ThirdParty/UIKit/Sprites/InfoMiniIcon2.asset
T1200 | Assets/ThirdParty/UIKit/Sprites/Inner_Circle.asset
T1201 | Assets/ThirdParty/UIKit/Sprites/Inner_CircleLight.asset
T1202 | Assets/ThirdParty/UIKit/Sprites/Inner_Light.asset
T1203 | Assets/ThirdParty/UIKit/Sprites/IosLogo.asset
T1204 | Assets/ThirdParty/UIKit/Sprites/Item.asset
T1205 | Assets/ThirdParty/UIKit/Sprites/JaneIcon.asset
T1206 | Assets/ThirdParty/UIKit/Sprites/JaneImage2.asset
T1207 | Assets/ThirdParty/UIKit/Sprites/KEYPAD_Arrow.asset
T1208 | Assets/ThirdParty/UIKit/Sprites/KEYPAD_backspaceIcon.asset
T1209 | Assets/ThirdParty/UIKit/Sprites/KEYPAD_bitBg.asset
T1210 | Assets/ThirdParty/UIKit/Sprites/KEYPAD_circle.asset
T1211 | Assets/ThirdParty/UIKit/Sprites/KEYPAD_powerIcon.asset
T1212 | Assets/ThirdParty/UIKit/Sprites/KEYPAD_smallBg.asset
T1213 | Assets/ThirdParty/UIKit/Sprites/Katana1.asset
T1214 | Assets/ThirdParty/UIKit/Sprites/Katana2.asset
T1215 | Assets/ThirdParty/UIKit/Sprites/Katana3.asset
T1216 | Assets/ThirdParty/UIKit/Sprites/KayIcon.asset
T1217 | Assets/ThirdParty/UIKit/Sprites/KayImage2.asset
T1218 | Assets/ThirdParty/UIKit/Sprites/Knife.asset
T1219 | Assets/ThirdParty/UIKit/Sprites/KnifeClean.asset
T1220 | Assets/ThirdParty/UIKit/Sprites/LARGE CIRCLE_Layer 21 copy.asset
T1221 | Assets/ThirdParty/UIKit/Sprites/LARGE CIRCLE_Layer 24.asset
T1222 | Assets/ThirdParty/UIKit/Sprites/LARGE CIRCLE_Layer 25.asset
T1223 | Assets/ThirdParty/UIKit/Sprites/LARGE CIRCLE_Layer 29 copy.asset
T1224 | Assets/ThirdParty/UIKit/Sprites/Large_Circle.asset
T1225 | Assets/ThirdParty/UIKit/Sprites/Large_Light.asset
T1226 | Assets/ThirdParty/UIKit/Sprites/Layer 30.asset
T1227 | Assets/ThirdParty/UIKit/Sprites/LevelIcon.asset
T1228 | Assets/ThirdParty/UIKit/Sprites/LevelUpBackground.asset
T1229 | Assets/ThirdParty/UIKit/Sprites/LevelUpCredits.asset
T1230 | Assets/ThirdParty/UIKit/Sprites/LevelUpSkills.asset
T1231 | Assets/ThirdParty/UIKit/Sprites/LevelUpUnlock.asset
T1232 | Assets/ThirdParty/UIKit/Sprites/Lights_Engine.asset
T1233 | Assets/ThirdParty/UIKit/Sprites/Lights_blockLight.asset
T1234 | Assets/ThirdParty/UIKit/Sprites/Lights_isoLight.asset
T1235 | Assets/ThirdParty/UIKit/Sprites/Lights_lightRow.asset
T1236 | Assets/ThirdParty/UIKit/Sprites/Lights_lightRow2.asset
T1237 | Assets/ThirdParty/UIKit/Sprites/Lights_lightShaft.asset
T1238 | Assets/ThirdParty/UIKit/Sprites/Lights_moduleLight.asset
T1239 | Assets/ThirdParty/UIKit/Sprites/Lights_tinyLight.asset
T1240 | Assets/ThirdParty/UIKit/Sprites/Lights_windowsBack.asset
T1241 | Assets/ThirdParty/UIKit/Sprites/Lights_windowsFront.asset
T1242 | Assets/ThirdParty/UIKit/Sprites/Lights_winlight6.asset
T1243 | Assets/ThirdParty/UIKit/Sprites/Lights_winlights.asset
T1244 | Assets/ThirdParty/UIKit/Sprites/Lights_winlights2.asset
T1245 | Assets/ThirdParty/UIKit/Sprites/Lights_winlights3.asset
T1246 | Assets/ThirdParty/UIKit/Sprites/Lights_winlights4.asset
T1247 | Assets/ThirdParty/UIKit/Sprites/Lights_winlights5.asset
T1248 | Assets/ThirdParty/UIKit/Sprites/Lights_winlights7.asset
T1249 | Assets/ThirdParty/UIKit/Sprites/Lights_winlights8.asset
T1250 | Assets/ThirdParty/UIKit/Sprites/Lights_winlights9.asset
T1251 | Assets/ThirdParty/UIKit/Sprites/LinePart.asset
T1252 | Assets/ThirdParty/UIKit/Sprites/LinePartVert.asset
T1253 | Assets/ThirdParty/UIKit/Sprites/LoadingIcon.asset
T1254 | Assets/ThirdParty/UIKit/Sprites/Lobby_BlueBlock.asset
T1255 | Assets/ThirdParty/UIKit/Sprites/Lobby_DividerSingle.asset
T1256 | Assets/ThirdParty/UIKit/Sprites/Lobby_DoubleDividerWhite.asset
T1257 | Assets/ThirdParty/UIKit/Sprites/Lobby_PlayerSlot.asset
T1258 | Assets/ThirdParty/UIKit/Sprites/LockIcon.asset
T1259 | Assets/ThirdParty/UIKit/Sprites/M1912.asset
T1260 | Assets/ThirdParty/UIKit/Sprites/MEDIUM CIRCLE_Layer 21 copy 2.asset
T1261 | Assets/ThirdParty/UIKit/Sprites/MEDIUM CIRCLE_Layer 25 copy.asset
T1262 | Assets/ThirdParty/UIKit/Sprites/MEDIUM CIRCLE_Layer 29 copy 3.asset
T1263 | Assets/ThirdParty/UIKit/Sprites/MENU_ButtonInside.asset
T1264 | Assets/ThirdParty/UIKit/Sprites/MapArrow.asset
T1265 | Assets/ThirdParty/UIKit/Sprites/MenuButton1.asset
T1266 | Assets/ThirdParty/UIKit/Sprites/MenuButton2.asset
T1267 | Assets/ThirdParty/UIKit/Sprites/MenuButton3.asset
T1268 | Assets/ThirdParty/UIKit/Sprites/MenuButton4.asset
T1269 | Assets/ThirdParty/UIKit/Sprites/MenuButton5.asset
T1270 | Assets/ThirdParty/UIKit/Sprites/MenuButtonSelected1.asset
T1271 | Assets/ThirdParty/UIKit/Sprites/MenuButtonSelected2.asset
T1272 | Assets/ThirdParty/UIKit/Sprites/MenuButtonSelected3.asset
T1273 | Assets/ThirdParty/UIKit/Sprites/MenuButtonSelected4.asset
T1274 | Assets/ThirdParty/UIKit/Sprites/MenuButtonSelected5.asset
T1275 | Assets/ThirdParty/UIKit/Sprites/MeridianIcon.asset
T1276 | Assets/ThirdParty/UIKit/Sprites/MeridianLogo.asset
T1277 | Assets/ThirdParty/UIKit/Sprites/Minigun.asset
T1278 | Assets/ThirdParty/UIKit/Sprites/MissionIcon.asset
T1279 | Assets/ThirdParty/UIKit/Sprites/MissionIcons_biohazard.asset
T1280 | Assets/ThirdParty/UIKit/Sprites/MissionIcons_daily.asset
T1281 | Assets/ThirdParty/UIKit/Sprites/MissionIcons_generic.asset
T1282 | Assets/ThirdParty/UIKit/Sprites/MissionIcons_heritage.asset
T1283 | Assets/ThirdParty/UIKit/Sprites/MissionIcons_hunter.asset
T1284 | Assets/ThirdParty/UIKit/Sprites/MissionIcons_story.asset
T1285 | Assets/ThirdParty/UIKit/Sprites/MissionIcons_survive.asset
T1286 | Assets/ThirdParty/UIKit/Sprites/MissionIcons_weekly.asset
T1287 | Assets/ThirdParty/UIKit/Sprites/MissionStartIcon.asset
T1288 | Assets/ThirdParty/UIKit/Sprites/MissionWindow_MERIDIANlogo.asset
T1289 | Assets/ThirdParty/UIKit/Sprites/MissionWindow_coopIco.asset
T1290 | Assets/ThirdParty/UIKit/Sprites/MissionWindow_dividerBar.asset
T1291 | Assets/ThirdParty/UIKit/Sprites/MissionWindow_inviteFriends.asset
T1292 | Assets/ThirdParty/UIKit/Sprites/MissionWindow_missionReward.asset
T1293 | Assets/ThirdParty/UIKit/Sprites/Mjolnir.asset
T1294 | Assets/ThirdParty/UIKit/Sprites/Morbid.asset
T1295 | Assets/ThirdParty/UIKit/Sprites/Mutagenic.asset
T1296 | Assets/ThirdParty/UIKit/Sprites/NewGameBackground.asset
T1297 | Assets/ThirdParty/UIKit/Sprites/NpcIcon.asset
T1298 | Assets/ThirdParty/UIKit/Sprites/NvidiaLogo.asset
T1299 | Assets/ThirdParty/UIKit/Sprites/Oblivion.asset
T1300 | Assets/ThirdParty/UIKit/Sprites/Oculus_front1.asset
T1301 | Assets/ThirdParty/UIKit/Sprites/Oculus_front1_r.asset
T1302 | Assets/ThirdParty/UIKit/Sprites/Oculus_top1.asset
T1303 | Assets/ThirdParty/UIKit/Sprites/Oculus_top1_r.asset
T1304 | Assets/ThirdParty/UIKit/Sprites/Oculus_top4.asset
T1305 | Assets/ThirdParty/UIKit/Sprites/Oculus_top4_r.asset
T1306 | Assets/ThirdParty/UIKit/Sprites/Oculus_top5.asset
T1307 | Assets/ThirdParty/UIKit/Sprites/Oculus_top5_r.asset
T1308 | Assets/ThirdParty/UIKit/Sprites/Oculus_updown.asset
T1309 | Assets/ThirdParty/UIKit/Sprites/Oculus_updown_r.asset
T1310 | Assets/ThirdParty/UIKit/Sprites/Onyx.asset
T1311 | Assets/ThirdParty/UIKit/Sprites/Overlord.asset
T1312 | Assets/ThirdParty/UIKit/Sprites/Overseer.asset
T1313 | Assets/ThirdParty/UIKit/Sprites/Paralyzer.asset
T1314 | Assets/ThirdParty/UIKit/Sprites/Peacemaker.asset
T1315 | Assets/ThirdParty/UIKit/Sprites/Peacemaker2.asset
T1316 | Assets/ThirdParty/UIKit/Sprites/Plasma.asset
T1317 | Assets/ThirdParty/UIKit/Sprites/Pointer.asset
T1318 | Assets/ThirdParty/UIKit/Sprites/Purity.asset
T1319 | Assets/ThirdParty/UIKit/Sprites/RemShotgun.asset
T1320 | Assets/ThirdParty/UIKit/Sprites/Reset.asset
T1321 | Assets/ThirdParty/UIKit/Sprites/RewardFrame.asset
T1322 | Assets/ThirdParty/UIKit/Sprites/RifleGun.asset
T1323 | Assets/ThirdParty/UIKit/Sprites/RoundedWhite.asset
T1324 | Assets/ThirdParty/UIKit/Sprites/SMALL CIRCLE_Layer 21 copy 3.asset
T1325 | Assets/ThirdParty/UIKit/Sprites/SMALL CIRCLE_Layer 25 copy 2.asset
T1326 | Assets/ThirdParty/UIKit/Sprites/SMALL CIRCLE_Layer 29 copy 4.asset
T1327 | Assets/ThirdParty/UIKit/Sprites/SawedShotgun.asset
T1328 | Assets/ThirdParty/UIKit/Sprites/ScannerBar.asset
T1329 | Assets/ThirdParty/UIKit/Sprites/ScannerBlock.asset
T1330 | Assets/ThirdParty/UIKit/Sprites/ScannerBlock1.asset
T1331 | Assets/ThirdParty/UIKit/Sprites/ScannerBlock2.asset
T1332 | Assets/ThirdParty/UIKit/Sprites/SelectedItem.asset
T1333 | Assets/ThirdParty/UIKit/Sprites/Selector_Arrow.asset
T1334 | Assets/ThirdParty/UIKit/Sprites/Selector_ArrowWhite.asset
T1335 | Assets/ThirdParty/UIKit/Sprites/Selector_Background.asset
T1336 | Assets/ThirdParty/UIKit/Sprites/Serum.asset
T1337 | Assets/ThirdParty/UIKit/Sprites/ShipMap_AftEvaPlatform.asset
T1338 | Assets/ThirdParty/UIKit/Sprites/ShipMap_Antennas.asset
T1339 | Assets/ThirdParty/UIKit/Sprites/ShipMap_BowStorage.asset
T1340 | Assets/ThirdParty/UIKit/Sprites/ShipMap_Bridge.asset
T1341 | Assets/ThirdParty/UIKit/Sprites/ShipMap_CaptainsQuarters.asset
T1342 | Assets/ThirdParty/UIKit/Sprites/ShipMap_Cargo.asset
T1343 | Assets/ThirdParty/UIKit/Sprites/ShipMap_Cargo2.asset
T1344 | Assets/ThirdParty/UIKit/Sprites/ShipMap_Cargo3.asset
T1345 | Assets/ThirdParty/UIKit/Sprites/ShipMap_CargoBay.asset
T1346 | Assets/ThirdParty/UIKit/Sprites/ShipMap_CommCenter.asset
T1347 | Assets/ThirdParty/UIKit/Sprites/ShipMap_CommonArea.asset
T1348 | Assets/ThirdParty/UIKit/Sprites/ShipMap_CompleteShip.asset
T1349 | Assets/ThirdParty/UIKit/Sprites/ShipMap_CompleteShipPart2.asset
T1350 | Assets/ThirdParty/UIKit/Sprites/ShipMap_ConstructionSupplies.asset
T1351 | Assets/ThirdParty/UIKit/Sprites/ShipMap_DTox.asset
T1352 | Assets/ThirdParty/UIKit/Sprites/ShipMap_DecontaminationZone.asset
T1353 | Assets/ThirdParty/UIKit/Sprites/ShipMap_DockingThrusters.asset
T1354 | Assets/ThirdParty/UIKit/Sprites/ShipMap_DockingThrusters2.asset
T1355 | Assets/ThirdParty/UIKit/Sprites/ShipMap_EngineRoom.asset
T1356 | Assets/ThirdParty/UIKit/Sprites/ShipMap_EvaPlatform.asset
T1357 | Assets/ThirdParty/UIKit/Sprites/ShipMap_Factory.asset
T1358 | Assets/ThirdParty/UIKit/Sprites/ShipMap_FrontPanels.asset
T1359 | Assets/ThirdParty/UIKit/Sprites/ShipMap_FrontSensors.asset
T1360 | Assets/ThirdParty/UIKit/Sprites/ShipMap_Garden1.asset
T1361 | Assets/ThirdParty/UIKit/Sprites/ShipMap_Garden2.asset
T1362 | Assets/ThirdParty/UIKit/Sprites/ShipMap_Garden3.asset
T1363 | Assets/ThirdParty/UIKit/Sprites/ShipMap_GravityModule.asset
T1364 | Assets/ThirdParty/UIKit/Sprites/ShipMap_GravityModule2.asset
T1365 | Assets/ThirdParty/UIKit/Sprites/ShipMap_Hangar.asset
T1366 | Assets/ThirdParty/UIKit/Sprites/ShipMap_HibernationQ.asset
T1367 | Assets/ThirdParty/UIKit/Sprites/ShipMap_HumanStorage.asset
T1368 | Assets/ThirdParty/UIKit/Sprites/ShipMap_InnerNet.asset
T1369 | Assets/ThirdParty/UIKit/Sprites/ShipMap_Jet.asset
T1370 | Assets/ThirdParty/UIKit/Sprites/ShipMap_JetLift.asset
T1371 | Assets/ThirdParty/UIKit/Sprites/ShipMap_JetlLiftPart2.asset
T1372 | Assets/ThirdParty/UIKit/Sprites/ShipMap_LandingBay.asset
T1373 | Assets/ThirdParty/UIKit/Sprites/ShipMap_LearningCenter.asset
T1374 | Assets/ThirdParty/UIKit/Sprites/ShipMap_Medical.asset
T1375 | Assets/ThirdParty/UIKit/Sprites/ShipMap_Misc1.asset
T1376 | Assets/ThirdParty/UIKit/Sprites/ShipMap_Misc2.asset
T1377 | Assets/ThirdParty/UIKit/Sprites/ShipMap_Misc3.asset
T1378 | Assets/ThirdParty/UIKit/Sprites/ShipMap_ObservationDeck.asset
T1379 | Assets/ThirdParty/UIKit/Sprites/ShipMap_Panels.asset
T1380 | Assets/ThirdParty/UIKit/Sprites/ShipMap_PropulsionCore.asset
T1381 | Assets/ThirdParty/UIKit/Sprites/ShipMap_Reactor.asset
T1382 | Assets/ThirdParty/UIKit/Sprites/ShipMap_ResearchLabs.asset
T1383 | Assets/ThirdParty/UIKit/Sprites/ShipMap_Security.asset
T1384 | Assets/ThirdParty/UIKit/Sprites/ShipMap_SensorBlock.asset
T1385 | Assets/ThirdParty/UIKit/Sprites/ShipMap_ShieldGenerator.asset
T1386 | Assets/ThirdParty/UIKit/Sprites/ShipMap_SpaceCarrier.asset
T1387 | Assets/ThirdParty/UIKit/Sprites/ShipMap_Storage.asset
T1388 | Assets/ThirdParty/UIKit/Sprites/ShipMap_Storage2.asset
T1389 | Assets/ThirdParty/UIKit/Sprites/ShipMap_Storage3.asset
T1390 | Assets/ThirdParty/UIKit/Sprites/ShipMap_Supplies.asset
T1391 | Assets/ThirdParty/UIKit/Sprites/ShipMap_Supplies2.asset
T1392 | Assets/ThirdParty/UIKit/Sprites/ShipMap_Supplies3.asset
T1393 | Assets/ThirdParty/UIKit/Sprites/ShipMap_SystemCore.asset
T1394 | Assets/ThirdParty/UIKit/Sprites/ShipMap_Waste.asset
T1395 | Assets/ThirdParty/UIKit/Sprites/ShipMap_WeaponSystem.asset
T1396 | Assets/ThirdParty/UIKit/Sprites/ShipMap_WeaponSystems.asset
T1397 | Assets/ThirdParty/UIKit/Sprites/ShipMap_ZeroLabs.asset
T1398 | Assets/ThirdParty/UIKit/Sprites/ShockGrenade.asset
T1399 | Assets/ThirdParty/UIKit/Sprites/ShopIcon.asset
T1400 | Assets/ThirdParty/UIKit/Sprites/ShopItemsIcon.asset
T1401 | Assets/ThirdParty/UIKit/Sprites/ShotgunRemington.asset
T1402 | Assets/ThirdParty/UIKit/Sprites/Shuriken.asset
T1403 | Assets/ThirdParty/UIKit/Sprites/SideBar_credits.asset
T1404 | Assets/ThirdParty/UIKit/Sprites/SideBar_crystals.asset
T1405 | Assets/ThirdParty/UIKit/Sprites/SideBar_experience.asset
T1406 | Assets/ThirdParty/UIKit/Sprites/SideBar_inv.asset
T1407 | Assets/ThirdParty/UIKit/Sprites/SideBar_level.asset
T1408 | Assets/ThirdParty/UIKit/Sprites/SilverStar.asset
T1409 | Assets/ThirdParty/UIKit/Sprites/Skeleton.asset
T1410 | Assets/ThirdParty/UIKit/Sprites/SkillSelected.asset
T1411 | Assets/ThirdParty/UIKit/Sprites/Slayer.asset
T1412 | Assets/ThirdParty/UIKit/Sprites/SliderKnob.asset
T1413 | Assets/ThirdParty/UIKit/Sprites/SliderKnobVert.asset
T1414 | Assets/ThirdParty/UIKit/Sprites/Slider_Background.asset
T1415 | Assets/ThirdParty/UIKit/Sprites/Slider_Handle.asset
T1416 | Assets/ThirdParty/UIKit/Sprites/Slider_SlideArea.asset
T1417 | Assets/ThirdParty/UIKit/Sprites/SmashWeston.asset
T1418 | Assets/ThirdParty/UIKit/Sprites/Solaris.asset
T1419 | Assets/ThirdParty/UIKit/Sprites/SoldierBackground.asset
T1420 | Assets/ThirdParty/UIKit/Sprites/Spassitel.asset
T1421 | Assets/ThirdParty/UIKit/Sprites/SpecialIcon.asset
T1422 | Assets/ThirdParty/UIKit/Sprites/Splash1.asset
T1423 | Assets/ThirdParty/UIKit/Sprites/Splash2.asset
T1424 | Assets/ThirdParty/UIKit/Sprites/Splash3.asset
T1425 | Assets/ThirdParty/UIKit/Sprites/Splash4.asset
T1426 | Assets/ThirdParty/UIKit/Sprites/Star.asset
T1427 | Assets/ThirdParty/UIKit/Sprites/StarMap_MiniMoonIcon.asset
T1428 | Assets/ThirdParty/UIKit/Sprites/StarMap_Planet.asset
T1429 | Assets/ThirdParty/UIKit/Sprites/StarMap_PlanetIcon.asset
T1430 | Assets/ThirdParty/UIKit/Sprites/StarMap_Star.asset
T1431 | Assets/ThirdParty/UIKit/Sprites/StarMap_Star2.asset
T1432 | Assets/ThirdParty/UIKit/Sprites/StarMap_Star3.asset
T1433 | Assets/ThirdParty/UIKit/Sprites/StarMap_Star3Frame.asset
T1434 | Assets/ThirdParty/UIKit/Sprites/StarMap_Star4.asset
T1435 | Assets/ThirdParty/UIKit/Sprites/StarMap_Star4Frame.asset
T1436 | Assets/ThirdParty/UIKit/Sprites/StarMap_Star5.asset
T1437 | Assets/ThirdParty/UIKit/Sprites/StarMap_Star5Frame.asset
T1438 | Assets/ThirdParty/UIKit/Sprites/Star_0.asset
T1439 | Assets/ThirdParty/UIKit/Sprites/StickButton.asset
T1440 | Assets/ThirdParty/UIKit/Sprites/StoreIcon.asset
T1441 | Assets/ThirdParty/UIKit/Sprites/Story_01Awakening.asset
T1442 | Assets/ThirdParty/UIKit/Sprites/Story_02GetMinikin.asset
T1443 | Assets/ThirdParty/UIKit/Sprites/Story_03TrainEscape.asset
T1444 | Assets/ThirdParty/UIKit/Sprites/Story_04BiotechDevice.asset
T1445 | Assets/ThirdParty/UIKit/Sprites/Story_05OxygenFix.asset
T1446 | Assets/ThirdParty/UIKit/Sprites/Story_06LifeExperiment.asset
T1447 | Assets/ThirdParty/UIKit/Sprites/Story_07MissionComponents.asset
T1448 | Assets/ThirdParty/UIKit/Sprites/Story_08WaterSupply.asset
T1449 | Assets/ThirdParty/UIKit/Sprites/Story_09WagnerLab.asset
T1450 | Assets/ThirdParty/UIKit/Sprites/Story_10WagnerPort.asset
T1451 | Assets/ThirdParty/UIKit/Sprites/Story_11FindWayOut.asset
T1452 | Assets/ThirdParty/UIKit/Sprites/Story_12GetConnected.asset
T1453 | Assets/ThirdParty/UIKit/Sprites/Story_13ServerTakeover.asset
T1454 | Assets/ThirdParty/UIKit/Sprites/Story_14ReactorBattery.asset
T1455 | Assets/ThirdParty/UIKit/Sprites/Story_15ReviveRazor.asset
T1456 | Assets/ThirdParty/UIKit/Sprites/Story_16BaseDefense.asset
T1457 | Assets/ThirdParty/UIKit/Sprites/Story_17HangarSabotage.asset
T1458 | Assets/ThirdParty/UIKit/Sprites/Story_18DroneChip.asset
T1459 | Assets/ThirdParty/UIKit/Sprites/Story_19SuperSoldier.asset
T1460 | Assets/ThirdParty/UIKit/Sprites/Story_20TheEnd.asset
T1461 | Assets/ThirdParty/UIKit/Sprites/Story_Locked.asset
T1462 | Assets/ThirdParty/UIKit/Sprites/Suicide.asset
T1463 | Assets/ThirdParty/UIKit/Sprites/Survival_01.asset
T1464 | Assets/ThirdParty/UIKit/Sprites/Survival_02.asset
T1465 | Assets/ThirdParty/UIKit/Sprites/Survival_03.asset
T1466 | Assets/ThirdParty/UIKit/Sprites/Survival_04.asset
T1467 | Assets/ThirdParty/UIKit/Sprites/Survival_05.asset
T1468 | Assets/ThirdParty/UIKit/Sprites/Survival_06.asset
T1469 | Assets/ThirdParty/UIKit/Sprites/Survival_07.asset
T1470 | Assets/ThirdParty/UIKit/Sprites/Survival_08.asset
T1471 | Assets/ThirdParty/UIKit/Sprites/Sword01.asset
T1472 | Assets/ThirdParty/UIKit/Sprites/Sword02.asset
T1473 | Assets/ThirdParty/UIKit/Sprites/Synergy.asset
T1474 | Assets/ThirdParty/UIKit/Sprites/Talvar.asset
T1475 | Assets/ThirdParty/UIKit/Sprites/TextFrameLeft.asset
T1476 | Assets/ThirdParty/UIKit/Sprites/TextFrameRight.asset
T1477 | Assets/ThirdParty/UIKit/Sprites/TextGradient.asset
T1478 | Assets/ThirdParty/UIKit/Sprites/TextGradient2.asset
T1479 | Assets/ThirdParty/UIKit/Sprites/TitleLine.asset
T1480 | Assets/ThirdParty/UIKit/Sprites/TitleLineStart.asset
T1481 | Assets/ThirdParty/UIKit/Sprites/Trapmine.asset
T1482 | Assets/ThirdParty/UIKit/Sprites/TrippleHex.asset
T1483 | Assets/ThirdParty/UIKit/Sprites/UnlockPointIcon.asset
T1484 | Assets/ThirdParty/UIKit/Sprites/UpgradePointIcon.asset
T1485 | Assets/ThirdParty/UIKit/Sprites/Valve.asset
T1486 | Assets/ThirdParty/UIKit/Sprites/Venom.asset
T1487 | Assets/ThirdParty/UIKit/Sprites/Venom2.asset
T1488 | Assets/ThirdParty/UIKit/Sprites/VertSlider_Background.asset
T1489 | Assets/ThirdParty/UIKit/Sprites/VertSlider_Handle.asset
T1490 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Acc1A.asset
T1491 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Acc1B.asset
T1492 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Acc1N.asset
T1493 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Acc2A.asset
T1494 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Acc2B.asset
T1495 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Acc2N.asset
T1496 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Acc3A.asset
T1497 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Acc3B.asset
T1498 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Acc3N.asset
T1499 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Acc4A.asset
T1500 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Acc4B.asset
T1501 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Acc4N.asset
T1502 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Acc5A.asset
T1503 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Acc5B.asset
T1504 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Acc5N.asset
T1505 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Acc6A.asset
T1506 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Acc6B.asset
T1507 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Acc6N.asset
T1508 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Acc7A.asset
T1509 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Acc7B.asset
T1510 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Acc7N.asset
T1511 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Acc8A.asset
T1512 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Acc8B.asset
T1513 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Acc8N.asset
T1514 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Codex1A.asset
T1515 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Codex1B.asset
T1516 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Codex1N.asset
T1517 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Codex2A.asset
T1518 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Codex2B.asset
T1519 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Codex2N.asset
T1520 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Codex3A.asset
T1521 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Codex3B.asset
T1522 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Codex3N.asset
T1523 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Codex4A.asset
T1524 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Codex4B.asset
T1525 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Codex4N.asset
T1526 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Codex5A.asset
T1527 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Codex5B.asset
T1528 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Codex5N.asset
T1529 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Damage1A.asset
T1530 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Damage1B.asset
T1531 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Damage1N.asset
T1532 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Damage2A.asset
T1533 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Damage2B.asset
T1534 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Damage2N.asset
T1535 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Damage3A.asset
T1536 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Damage3B.asset
T1537 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Damage3N.asset
T1538 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Damage4A.asset
T1539 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Damage4B.asset
T1540 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Damage4N.asset
T1541 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Damage5A.asset
T1542 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Damage5B.asset
T1543 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Damage5N.asset
T1544 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Damage6A.asset
T1545 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Damage6B.asset
T1546 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Damage6N.asset
T1547 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Damage7A.asset
T1548 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Damage7B.asset
T1549 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Damage7N.asset
T1550 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Damage8A.asset
T1551 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Damage8B.asset
T1552 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Damage8N.asset
T1553 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Mag1A.asset
T1554 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Mag1B.asset
T1555 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Mag1N.asset
T1556 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Mag2A.asset
T1557 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Mag2B.asset
T1558 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Mag2N.asset
T1559 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Mag3A.asset
T1560 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Mag3B.asset
T1561 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Mag3N.asset
T1562 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Mag4A.asset
T1563 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Mag4B.asset
T1564 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Mag4N.asset
T1565 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Mag5A.asset
T1566 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Mag5B.asset
T1567 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Mag5N.asset
T1568 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Mag6A.asset
T1569 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Mag6B.asset
T1570 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Mag6N.asset
T1571 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Mag7A.asset
T1572 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Mag7B.asset
T1573 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Mag7N.asset
T1574 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Mag8A.asset
T1575 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Mag8B.asset
T1576 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Mag8N.asset
T1577 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Pierce1A.asset
T1578 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Pierce1B.asset
T1579 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Pierce1N.asset
T1580 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Pierce2A.asset
T1581 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Pierce2B.asset
T1582 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Pierce2N.asset
T1583 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Pierce3A.asset
T1584 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Pierce3B.asset
T1585 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Pierce3N.asset
T1586 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Pierce4A.asset
T1587 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Pierce4B.asset
T1588 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Pierce4N.asset
T1589 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Pierce5A.asset
T1590 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Pierce5B.asset
T1591 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Pierce5N.asset
T1592 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Reload1A.asset
T1593 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Reload1B.asset
T1594 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Reload1N.asset
T1595 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Reload2A.asset
T1596 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Reload2B.asset
T1597 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Reload2N.asset
T1598 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Reload3A.asset
T1599 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Reload3B.asset
T1600 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Reload3N.asset
T1601 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Reload4A.asset
T1602 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Reload4B.asset
T1603 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Reload4N.asset
T1604 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Reload5A.asset
T1605 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Reload5B.asset
T1606 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Reload5N.asset
T1607 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Str1A.asset
T1608 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Str1B.asset
T1609 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Str1N.asset
T1610 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Str2A.asset
T1611 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Str2B.asset
T1612 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Str2N.asset
T1613 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Str3A.asset
T1614 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Str3B.asset
T1615 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Str3N.asset
T1616 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Str4A.asset
T1617 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Str4B.asset
T1618 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Str4N.asset
T1619 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Str5A.asset
T1620 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Str5B.asset
T1621 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Str5N.asset
T1622 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Str6A.asset
T1623 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Str6B.asset
T1624 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Str6N.asset
T1625 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Str7A.asset
T1626 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Str7B.asset
T1627 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Str7N.asset
T1628 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Str8A.asset
T1629 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Str8B.asset
T1630 | Assets/ThirdParty/UIKit/Sprites/WeapUpgrades_Str8N.asset
T1631 | Assets/ThirdParty/UIKit/Sprites/WeaponBagIcon.asset
T1632 | Assets/ThirdParty/UIKit/Sprites/WeaponEquip.asset
T1633 | Assets/ThirdParty/UIKit/Sprites/WeaponIcon.asset
T1634 | Assets/ThirdParty/UIKit/Sprites/WeaponUpgradeIcon.asset
T1635 | Assets/ThirdParty/UIKit/Sprites/WhiteAlphaBorder.asset
T1636 | Assets/ThirdParty/UIKit/Sprites/WhiteAlphaBorder_0.asset
T1637 | Assets/ThirdParty/UIKit/Sprites/WhiteBorder.asset
T1638 | Assets/ThirdParty/UIKit/Sprites/WhiteCross.asset
T1639 | Assets/ThirdParty/UIKit/Sprites/WhiteFrame.asset
T1640 | Assets/ThirdParty/UIKit/Sprites/WhiteFrameThin.asset
T1641 | Assets/ThirdParty/UIKit/Sprites/White_Ability.asset
T1642 | Assets/ThirdParty/UIKit/Sprites/Winchester.asset
T1643 | Assets/ThirdParty/UIKit/Sprites/WindowBackground.asset
T1644 | Assets/ThirdParty/UIKit/Sprites/WindowFrame.asset
T1645 | Assets/ThirdParty/UIKit/Sprites/WindowFrameHeader.asset
T1646 | Assets/ThirdParty/UIKit/Sprites/XandriaIcon.asset
T1647 | Assets/ThirdParty/UIKit/Sprites/XandriaImage2.asset
T1648 | Assets/ThirdParty/UIKit/Sprites/abilityHover.asset
T1649 | Assets/ThirdParty/UIKit/Sprites/aim.asset
T1650 | Assets/ThirdParty/UIKit/Sprites/arrow.asset
T1651 | Assets/ThirdParty/UIKit/Sprites/backButton_Back.asset
T1652 | Assets/ThirdParty/UIKit/Sprites/bar.asset
T1653 | Assets/ThirdParty/UIKit/Sprites/bigEffect.asset
T1654 | Assets/ThirdParty/UIKit/Sprites/blocker stin.asset
T1655 | Assets/ThirdParty/UIKit/Sprites/blocker.asset
T1656 | Assets/ThirdParty/UIKit/Sprites/crouch.asset
T1657 | Assets/ThirdParty/UIKit/Sprites/effect.asset
T1658 | Assets/ThirdParty/UIKit/Sprites/enemyHealthBar.asset
T1659 | Assets/ThirdParty/UIKit/Sprites/enemyHealthBarBackground.asset
T1660 | Assets/ThirdParty/UIKit/Sprites/exit.asset
T1661 | Assets/ThirdParty/UIKit/Sprites/explosion.asset
T1662 | Assets/ThirdParty/UIKit/Sprites/facebook.asset
T1663 | Assets/ThirdParty/UIKit/Sprites/flashlight.asset
T1664 | Assets/ThirdParty/UIKit/Sprites/frame_0.asset
T1665 | Assets/ThirdParty/UIKit/Sprites/infinity.asset
T1666 | Assets/ThirdParty/UIKit/Sprites/info.asset
T1667 | Assets/ThirdParty/UIKit/Sprites/interaction.asset
T1668 | Assets/ThirdParty/UIKit/Sprites/kabel.asset
T1669 | Assets/ThirdParty/UIKit/Sprites/leaveGun.asset
T1670 | Assets/ThirdParty/UIKit/Sprites/leftHUD_background.asset
T1671 | Assets/ThirdParty/UIKit/Sprites/leftHUD_help.asset
T1672 | Assets/ThirdParty/UIKit/Sprites/leftHUD_pause.asset
T1673 | Assets/ThirdParty/UIKit/Sprites/lines display.asset
T1674 | Assets/ThirdParty/UIKit/Sprites/lowbar.asset
T1675 | Assets/ThirdParty/UIKit/Sprites/medal_zalozka_ikona.asset
T1676 | Assets/ThirdParty/UIKit/Sprites/melee.asset
T1677 | Assets/ThirdParty/UIKit/Sprites/moregames_frame.asset
T1678 | Assets/ThirdParty/UIKit/Sprites/moregames_frame_selected.asset
T1679 | Assets/ThirdParty/UIKit/Sprites/moveJoystick.asset
T1680 | Assets/ThirdParty/UIKit/Sprites/nextWeapon.asset
T1681 | Assets/ThirdParty/UIKit/Sprites/objectiveIcon.asset
T1682 | Assets/ThirdParty/UIKit/Sprites/options_frame.asset
T1683 | Assets/ThirdParty/UIKit/Sprites/options_frame_selected.asset
T1684 | Assets/ThirdParty/UIKit/Sprites/paralyzerCross.asset
T1685 | Assets/ThirdParty/UIKit/Sprites/pointer_0.asset
T1686 | Assets/ThirdParty/UIKit/Sprites/prevWeapon.asset
T1687 | Assets/ThirdParty/UIKit/Sprites/reload.asset
T1688 | Assets/ThirdParty/UIKit/Sprites/rightHUD_ammoIcon.asset
T1689 | Assets/ThirdParty/UIKit/Sprites/rightHUD_background.asset
T1690 | Assets/ThirdParty/UIKit/Sprites/shot.asset
T1691 | Assets/ThirdParty/UIKit/Sprites/slot.asset
T1692 | Assets/ThirdParty/UIKit/Sprites/specialAbility.asset
T1693 | Assets/ThirdParty/UIKit/Sprites/specialAbility2.asset
T1694 | Assets/ThirdParty/UIKit/Sprites/stin.asset
T1695 | Assets/ThirdParty/UIKit/Sprites/subMenu.asset
T1696 | Assets/ThirdParty/UIKit/Sprites/turnLeft.asset
T1697 | Assets/ThirdParty/UIKit/Sprites/turnRight.asset
T1698 | Assets/ThirdParty/UIKit/Sprites/upbar.asset
T1699 | Assets/ThirdParty/UIKit/Sprites/valve lock L_Layer 15.asset
T1700 | Assets/ThirdParty/UIKit/Sprites/valve lock L_Layer 17 copy.asset
T1701 | Assets/ThirdParty/UIKit/Sprites/valve lock R_Layer 15.asset
T1702 | Assets/ThirdParty/UIKit/Sprites/valve lock R_Layer 17 copy.asset
T1703 | Assets/ThirdParty/UIKit/Sprites/whiteCircle.asset
T1704 | Assets/ThirdParty/UIKit/Sprites/whiteDot.asset
T1705 | Assets/ThirdParty/UIKit/Sprites/white_GameHUD.asset
T1706 | Assets/ThirdParty/UIKit/Sprites/www.asset
T1707 | Assets/ThirdParty/UnityTechnologies/EffectExamples/Blood/Materials/BloodPoolParticle.mat
T1708 | Assets/ThirdParty/UnityTechnologies/EffectExamples/Blood/Materials/BloodSplashParticle.mat
T1709 | Assets/ThirdParty/UnityTechnologies/EffectExamples/Blood/Materials/BloodStreamParticle.mat
T1710 | Assets/ThirdParty/UnityTechnologies/EffectExamples/Blood/Prefabs/BloodStreamEffect.prefab
T1711 | Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Materials/DebrisParticle.mat
T1712 | Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Materials/FlameParticle.mat
T1713 | Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Materials/FlameRoundYellowParticle.mat
T1714 | Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Materials/IgnitionFlameParticle.mat
T1715 | Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Materials/LightningParticle.mat
T1716 | Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Materials/PlasmaExplosionParticle.mat
T1717 | Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Materials/PlasmaFireParticle.mat
T1718 | Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Materials/SmokeDarkParticle.mat
T1719 | Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Materials/SmokeLightParticle.mat
T1720 | Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Prefabs/BigExplosionEffect.prefab
T1721 | Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Prefabs/DrippingFlames.prefab
T1722 | Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Prefabs/FlameThrowerEffect.prefab
T1723 | Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Prefabs/FlamesEffects.prefab
T1724 | Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Prefabs/FlamesParticleEffect.prefab
T1725 | Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Prefabs/PlasmaExplosionEffect.prefab
T1726 | Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Prefabs/RibbonSmoke.prefab
T1727 | Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Prefabs/SmallExplosionEffect.prefab
T1728 | Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Prefabs/SmokeEffect.prefab
T1729 | Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Prefabs/TorchEffect.prefab
T1730 | Assets/ThirdParty/UnityTechnologies/EffectExamples/FireExplosionEffects/Prefabs/WallFlames.prefab
T1731 | Assets/ThirdParty/UnityTechnologies/EffectExamples/Misc Effects/Materials/DustMoteParticle.mat
T1732 | Assets/ThirdParty/UnityTechnologies/EffectExamples/Misc Effects/Materials/SandSwirlsParticle.mat
T1733 | Assets/ThirdParty/UnityTechnologies/EffectExamples/Misc Effects/Materials/Spark2Particle.mat
T1734 | Assets/ThirdParty/UnityTechnologies/EffectExamples/Misc Effects/Materials/SparkParticle.mat
T1735 | Assets/ThirdParty/UnityTechnologies/EffectExamples/Misc Effects/Prefabs/DustMotesEffect.prefab
T1736 | Assets/ThirdParty/UnityTechnologies/EffectExamples/Misc Effects/Prefabs/ElectricalSparksEffect.prefab
T1737 | Assets/ThirdParty/UnityTechnologies/EffectExamples/Misc Effects/Prefabs/SandSwirlsEffect.prefab
T1738 | Assets/ThirdParty/UnityTechnologies/EffectExamples/Misc Effects/Prefabs/SparksEffect.prefab
T1739 | Assets/ThirdParty/UnityTechnologies/EffectExamples/Readme.asset
T1740 | Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Animation/Controllers/Gun.controller
T1741 | Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Materials/Background.mat
T1742 | Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Materials/DarkDefault.mat
T1743 | Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Materials/FleshSurface.mat
T1744 | Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Materials/MetalSurface.mat
T1745 | Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Materials/SandSurface.mat
T1746 | Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Materials/StoneSurface.mat
T1747 | Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Materials/WoodSurface.mat
T1748 | Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Models/LowMan.fbx
T1749 | Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Models/Materials/MazeLowMan.mat
T1750 | Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Models/Materials/No Name.mat
T1751 | Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Models/Materials/ShooterFPSWeapon.mat
T1752 | Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Prefabs/Extinguish.prefab
T1753 | Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Prefabs/Flesh.prefab
T1754 | Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Prefabs/Metal.prefab
T1755 | Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Prefabs/Sand.prefab
T1756 | Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Prefabs/Stone.prefab
T1757 | Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Prefabs/WaterFilled.prefab
T1758 | Assets/ThirdParty/UnityTechnologies/EffectExamples/Shared/Prefabs/Wood.prefab
T1759 | Assets/ThirdParty/UnityTechnologies/EffectExamples/SmokeTrail.mat
T1760 | Assets/ThirdParty/UnityTechnologies/EffectExamples/TutorialInfo/Scripts/Readme.cs
T1761 | Assets/ThirdParty/UnityTechnologies/EffectExamples/WaterEffects/Materials/ImpactSplashParticle.mat
T1762 | Assets/ThirdParty/UnityTechnologies/EffectExamples/WaterEffects/Materials/StormCloudParticle.mat
T1763 | Assets/ThirdParty/UnityTechnologies/EffectExamples/WaterEffects/Materials/WaterDropParticle.mat
T1764 | Assets/ThirdParty/UnityTechnologies/EffectExamples/WaterEffects/Materials/WaterMistParticle.mat
T1765 | Assets/ThirdParty/UnityTechnologies/EffectExamples/WaterEffects/Materials/WaterRipplesParticle.mat
T1766 | Assets/ThirdParty/UnityTechnologies/EffectExamples/WaterEffects/Materials/WaterTrailParticle.mat
T1767 | Assets/ThirdParty/UnityTechnologies/EffectExamples/WaterEffects/Prefabs/RainEffect.prefab
T1768 | Assets/ThirdParty/UnityTechnologies/EffectExamples/WaterEffects/Prefabs/StormCloudEffect.prefab
T1769 | Assets/ThirdParty/UnityTechnologies/EffectExamples/WaterEffects/Prefabs/WaterDripEffect.prefab
T1770 | Assets/ThirdParty/UnityTechnologies/EffectExamples/WaterEffects/Prefabs/WaterfallEffect.prefab
T1771 | Assets/ThirdParty/UnityTechnologies/EffectExamples/WaterEffects/Prefabs/WaterfallSmallEffect.prefab
T1772 | Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Materials/BulletDecalMetal.mat
T1773 | Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Materials/BulletDecalStone.mat
T1774 | Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Materials/BulletDecalWood.mat
T1775 | Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Materials/BulletFleshDecal.mat
T1776 | Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Materials/DustPuffParticle.mat
T1777 | Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Materials/MuzzleFlashParticle.mat
T1778 | Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Materials/Projectile.mat
T1779 | Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Materials/RocketTrailParticle.mat
T1780 | Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Materials/ShallCasing.mat
T1781 | Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Materials/TinyStonesParticle.mat
T1782 | Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Materials/WaterStreamParticle.mat
T1783 | Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Materials/WoodSplintersParticle.mat
T1784 | Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Models/Materials/No Name.mat
T1785 | Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Prefabs/BulletImpactFleshBigEffect.prefab
T1786 | Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Prefabs/BulletImpactFleshSmallEffect.prefab
T1787 | Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Prefabs/BulletImpactMetalEffect.prefab
T1788 | Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Prefabs/BulletImpactSandEffect.prefab
T1789 | Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Prefabs/BulletImpactStoneEffect.prefab
T1790 | Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Prefabs/BulletImpactWaterContainerEffect.prefab
T1791 | Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Prefabs/BulletImpactWaterContainerExtinguisherEffect.prefab
T1792 | Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Prefabs/BulletImpactWoodEffect.prefab
T1793 | Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Prefabs/CartridgeEjectEffect.prefab
T1794 | Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Prefabs/MuzzleFlashEffect.prefab
T1795 | Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Prefabs/RocketTrailEffect.prefab
T1796 | Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Textures/BloodMist.mat
T1797 | Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Textures/BloodSplat2.mat
T1798 | Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Textures/BloodStreak.mat
T1799 | Assets/ThirdParty/UnityTechnologies/EffectExamples/WeaponEffects/Textures/WaterSplashParticle.mat
~~~

</details>

# QA giao diện lô C — HUD chiến đấu và waypoint Factory

| Mục | Trạng thái | Căn cứ |
| --- | --- | --- |
| D3-04 | Đã tích hợp scene; hành vi quick-use chờ chủ SurvivalHotbar | `HudLayout` dùng 520×250 và giữ lề 40. `HUDManager` căn phải số đạn, mở đạn dự trữ khi đang nạp, băng đạn ≤30%, dự trữ dưới một băng hoặc trong 4 giây sau đổi súng, kết thúc nạp hay tăng dự trữ. Hàng súng cất hiện trong 4 giây sau đổi súng hoặc khi giữ phím chọn súng. |
| D3-05 | Đã tích hợp màu và cỡ chữ vào scene | `SelectedUiTheme` đặt chữ 24/32/42 và số đạn 92/42. `CombatClusterRules` đặt ngưỡng đỏ cho nhiễm từ 50% và máu đồng đội từ 25% trở xuống. `HUDManager` dùng cam cho “Low ammo” và “Reloading”. |
| R1-B5 | Hoàn tất mã và kiểm thử Edit Mode, chờ kiểm thử host | `CampaignHUD.FactoryDestinations` truyền rect tracker cho `HudMarkerProjection`. Điểm ở bên phải tracker, trong cùng khoảng cao và nằm trước camera sẽ giữ dạng chấm khi còn trên màn hình. `TryAvoidHud` vẫn đẩy chấm ra khỏi vùng HUD. |

## Kiểm chứng ngày 2026-12-08

- Compile trên Unity 6000.5.6f1 qua Unity Skills dưới `fps-unity.lock`. Sau refresh, Editor về Edit Mode ổn định, DLL `FPS` và DLL test HUD mới hơn mã nguồn. Đoạn mới của `Logs/Editor.log` có 0 lỗi `error CS`.
- Edit Mode `FPS.Tests`, job `205b5da4`, đạt **597/598**. Ca trượt là `FPS.Tests.AudioContentTests.EveryEventHasClipsAndEveryClipFolderHasASourceNote`. Kết quả XML trỏ tới `Assets/FPS/Features/Audio/Content/Weapons/SOURCE.md`. Git status đầu lượt đã ghi nhận file này và `Player/SOURCE.md` bị xóa trong cây làm việc.
- Chạy lại riêng `FPS.Tests.HudLayout.HudLayoutTests`, job `2330d4fb`, đạt **55/55**. Bộ test bao phủ các mốc 30%, 4 giây, màu, cỡ chữ, phân loại mũi tên và khoảng dịch chấm tránh tracker.
- Trong lần chạy chung, ba nhóm kiểm tra của lô A đều đạt. `SessionExitPolicyTests` đạt 28/28, `CampaignSaveNoticeTests` đạt 10/10 và `JournalIntegrationTests` đạt 9/9.
- Save Gate báo `GameScene` sạch trước và sau khi chạy test. Quy trình áp dụng gồm Universal Dev Kit, Unity Skills, Unity UI Specialist, Unity C# Scripting và Game QA Tester.

## Tích hợp GameScene

Đã áp dụng 164 trường theo hunk duyệt qua Unity REST dưới cả hai khóa. Save Gate trước và sau ghi nhận `isDirty=false`. Khung WeaponPanel lưu ở 520×250, lề 40. SlotKey đặt cỡ cơ sở và tối đa là 24, TMP autosize lưu giá trị hiển thị 23,25 theo chiều rộng thực tế. Commit lấy 81 hunk HUD từ diff đã lưu và giữ hai hunk xóa trường tuần tự hóa có sẵn ngoài index. [GameScene](../Assets/FPS/Scenes/GameScene.unity)

Chủ `SurvivalHotbar` còn hunk hiển thị động từ theo ô đã chọn hoặc trong cửa sổ 4 giây sau khi số lượng đổi ở cuối báo cáo.

<details>
<summary>Hunk GameScene.unity</summary>

```diff
diff --git a/Assets/FPS/Scenes/GameScene.unity b/Assets/FPS/Scenes/GameScene.unity
--- a/Assets/FPS/Scenes/GameScene.unity
+++ b/Assets/FPS/Scenes/GameScene.unity
@@ -7087,7 +7087,7 @@ RectTransform:
   m_LocalEulerAnglesHint: {x: 0, y: 0, z: 0}
-  m_AnchorMin: {x: 1, y: 1}
-  m_AnchorMax: {x: 1, y: 1}
-  m_AnchoredPosition: {x: -124, y: -16}
-  m_SizeDelta: {x: 104, y: 76}
-  m_Pivot: {x: 1, y: 1}
+  m_AnchorMin: {x: 0, y: 1}
+  m_AnchorMax: {x: 0, y: 1}
+  m_AnchoredPosition: {x: 319, y: -160}
+  m_SizeDelta: {x: 103, y: 90}
+  m_Pivot: {x: 0, y: 1}
 --- !u!114 &22658853
@@ -11119,4 +11119,4 @@ RectTransform:
   m_AnchorMax: {x: 0, y: 1}
-  m_AnchoredPosition: {x: 138.75, y: -64}
-  m_SizeDelta: {x: 66, y: 36}
+  m_AnchoredPosition: {x: 83, y: -62}
+  m_SizeDelta: {x: 43, y: 40}
   m_Pivot: {x: 0, y: 1}
@@ -15180,4 +15180,4 @@ RectTransform:
   m_AnchorMax: {x: 0, y: 1}
-  m_AnchoredPosition: {x: 53.75, y: -52}
-  m_SizeDelta: {x: 80, y: 60}
+  m_AnchoredPosition: {x: 16, y: -55}
+  m_SizeDelta: {x: 62, y: 54}
   m_Pivot: {x: 0, y: 1}
@@ -27280,4 +27280,4 @@ RectTransform:
   m_AnchorMax: {x: 0, y: 1}
-  m_AnchoredPosition: {x: 0, y: -267}
-  m_SizeDelta: {x: 28, y: 48}
+  m_AnchoredPosition: {x: 430, y: -198}
+  m_SizeDelta: {x: 22, y: 48}
   m_Pivot: {x: 0, y: 1}
@@ -27330,4 +27330,4 @@ MonoBehaviour:
     rgba: 4294967295
-  m_fontSize: 28
-  m_fontSizeBase: 28
+  m_fontSize: 42
+  m_fontSizeBase: 42
   m_fontWeight: 400
@@ -45543,4 +45543,4 @@ RectTransform:
   m_AnchorMax: {x: 0, y: 1}
-  m_AnchoredPosition: {x: 47, y: -0}
-  m_SizeDelta: {x: 113, y: 40}
+  m_AnchoredPosition: {x: 47, y: 0}
+  m_SizeDelta: {x: 83, y: 40}
   m_Pivot: {x: 0, y: 1}
@@ -45593,4 +45593,4 @@ MonoBehaviour:
     rgba: 4294967295
-  m_fontSize: 28
-  m_fontSizeBase: 28
+  m_fontSize: 24
+  m_fontSizeBase: 24
   m_fontWeight: 400
@@ -45999,4 +45999,4 @@ RectTransform:
   m_AnchorMax: {x: 0, y: 1}
-  m_AnchoredPosition: {x: 0, y: -124}
-  m_SizeDelta: {x: 187.5, y: 38}
+  m_AnchoredPosition: {x: 0, y: -103}
+  m_SizeDelta: {x: 130, y: 28}
   m_Pivot: {x: 0, y: 1}
@@ -55092,4 +55092,4 @@ MonoBehaviour:
     rgba: 4294967295
-  m_fontSize: 28
-  m_fontSizeBase: 28
+  m_fontSize: 24
+  m_fontSizeBase: 24
   m_fontWeight: 400
@@ -55097,3 +55097,3 @@ MonoBehaviour:
   m_fontSizeMin: 20.16
-  m_fontSizeMax: 28
+  m_fontSizeMax: 24
   m_fontStyle: 0
@@ -56209,4 +56209,4 @@ MonoBehaviour:
     rgba: 4294967295
-  m_fontSize: 28
-  m_fontSizeBase: 28
+  m_fontSize: 24
+  m_fontSizeBase: 24
   m_fontWeight: 400
@@ -56214,3 +56214,3 @@ MonoBehaviour:
   m_fontSizeMin: 20.16
-  m_fontSizeMax: 28
+  m_fontSizeMax: 24
   m_fontStyle: 0
@@ -64919,4 +64919,4 @@ MonoBehaviour:
     rgba: 4294967295
-  m_fontSize: 16
-  m_fontSizeBase: 16
+  m_fontSize: 24
+  m_fontSizeBase: 24
   m_fontWeight: 400
@@ -91294,4 +91294,4 @@ RectTransform:
   m_AnchorMax: {x: 0, y: 1}
-  m_AnchoredPosition: {x: 0, y: -124}
-  m_SizeDelta: {x: 187.5, y: 38}
+  m_AnchoredPosition: {x: 0, y: -103}
+  m_SizeDelta: {x: 130, y: 28}
   m_Pivot: {x: 0, y: 1}
@@ -97067,4 +97067,4 @@ RectTransform:
   m_AnchorMax: {x: 0, y: 1}
-  m_AnchoredPosition: {x: 0, y: 0}
-  m_SizeDelta: {x: 187.5, y: 40}
+  m_AnchoredPosition: {x: 0, y: -90}
+  m_SizeDelta: {x: 130, y: 40}
   m_Pivot: {x: 0, y: 1}
@@ -103783,4 +103783,4 @@ RectTransform:
   m_AnchorMax: {x: 0, y: 1}
-  m_AnchoredPosition: {x: 0, y: -124}
-  m_SizeDelta: {x: 187.5, y: 38}
+  m_AnchoredPosition: {x: 0, y: -103}
+  m_SizeDelta: {x: 130, y: 28}
   m_Pivot: {x: 0, y: 1}
@@ -104064,4 +104064,4 @@ RectTransform:
   m_AnchorMax: {x: 0, y: 1}
-  m_AnchoredPosition: {x: 138.75, y: -64}
-  m_SizeDelta: {x: 66, y: 36}
+  m_AnchoredPosition: {x: 83, y: -62}
+  m_SizeDelta: {x: 43, y: 40}
   m_Pivot: {x: 0, y: 1}
@@ -115428,4 +115428,4 @@ MonoBehaviour:
     rgba: 4294967295
-  m_fontSize: 28
-  m_fontSizeBase: 28
+  m_fontSize: 24
+  m_fontSizeBase: 24
   m_fontWeight: 400
@@ -115433,3 +115433,3 @@ MonoBehaviour:
   m_fontSizeMin: 20.16
-  m_fontSizeMax: 28
+  m_fontSizeMax: 24
   m_fontStyle: 0
@@ -117952,4 +117952,4 @@ RectTransform:
   m_AnchorMax: {x: 0, y: 1}
-  m_AnchoredPosition: {x: 562.5, y: -170}
-  m_SizeDelta: {x: 187.5, y: 40}
+  m_AnchoredPosition: {x: 390, y: -90}
+  m_SizeDelta: {x: 130, y: 40}
   m_Pivot: {x: 0, y: 1}
@@ -120057,4 +120057,4 @@ MonoBehaviour:
     rgba: 4294967295
-  m_fontSize: 16
-  m_fontSizeBase: 16
+  m_fontSize: 24
+  m_fontSizeBase: 24
   m_fontWeight: 400
@@ -173659,3 +173659,3 @@ RectTransform:
   m_AnchoredPosition: {x: 0, y: 0}
-  m_SizeDelta: {x: 750, y: 212}
+  m_SizeDelta: {x: 520, y: 130}
   m_Pivot: {x: 0, y: 1}
@@ -173704,3 +173704,3 @@ MonoBehaviour:
     verb: {fileID: 1250138212}
-    width: 235
+    width: 130
     centered: 0
@@ -173714,3 +173714,3 @@ MonoBehaviour:
     verb: {fileID: 1487125515}
-    width: 187.5
+    width: 130
     centered: 1
@@ -173724,3 +173724,3 @@ MonoBehaviour:
     verb: {fileID: 1007172700}
-    width: 187.5
+    width: 130
     centered: 1
@@ -173734,3 +173734,3 @@ MonoBehaviour:
     verb: {fileID: 701217277}
-    width: 375
+    width: 130
     centered: 1
@@ -173744,3 +173744,3 @@ MonoBehaviour:
     verb: {fileID: 127128036}
-    width: 187.5
+    width: 130
     centered: 1
@@ -173754,3 +173754,3 @@ MonoBehaviour:
     verb: {fileID: 996530819}
-    width: 187.5
+    width: 130
     centered: 1
@@ -202495,4 +202495,4 @@ RectTransform:
   m_AnchorMax: {x: 0, y: 1}
-  m_AnchoredPosition: {x: 138.75, y: -64}
-  m_SizeDelta: {x: 66, y: 36}
+  m_AnchoredPosition: {x: 83, y: -62}
+  m_SizeDelta: {x: 43, y: 40}
   m_Pivot: {x: 0, y: 1}
@@ -221501,4 +221501,4 @@ RectTransform:
   m_AnchorMax: {x: 0, y: 1}
-  m_AnchoredPosition: {x: 0, y: 0}
-  m_SizeDelta: {x: 187.5, y: 164}
+  m_AnchoredPosition: {x: 0, y: 42}
+  m_SizeDelta: {x: 130, y: 130}
   m_Pivot: {x: 0, y: 1}
@@ -224625,4 +224625,4 @@ MonoBehaviour:
     rgba: 4294967295
-  m_fontSize: 28
-  m_fontSizeBase: 28
+  m_fontSize: 24
+  m_fontSizeBase: 24
   m_fontWeight: 400
@@ -224630,3 +224630,3 @@ MonoBehaviour:
   m_fontSizeMin: 20.16
-  m_fontSizeMax: 28
+  m_fontSizeMax: 24
   m_fontStyle: 0
@@ -234028,4 +234028,4 @@ RectTransform:
   m_AnchorMax: {x: 0, y: 1}
-  m_AnchoredPosition: {x: 0, y: -251}
-  m_SizeDelta: {x: 39, y: 39}
+  m_AnchoredPosition: {x: 0, y: -180}
+  m_SizeDelta: {x: 34, y: 34}
   m_Pivot: {x: 0, y: 1}
@@ -236541,4 +236541,4 @@ RectTransform:
   m_AnchorMax: {x: 0, y: 1}
-  m_AnchoredPosition: {x: 187.5, y: -0}
-  m_SizeDelta: {x: 187.5, y: 40}
+  m_AnchoredPosition: {x: 130, y: 0}
+  m_SizeDelta: {x: 130, y: 40}
   m_Pivot: {x: 0, y: 1}
@@ -264917,4 +264917,4 @@ RectTransform:
   m_AnchorMax: {x: 0, y: 1}
-  m_AnchoredPosition: {x: 47, y: -0}
-  m_SizeDelta: {x: 323, y: 40}
+  m_AnchoredPosition: {x: 47, y: 0}
+  m_SizeDelta: {x: 83, y: 40}
   m_Pivot: {x: 0, y: 1}
@@ -264967,4 +264967,4 @@ MonoBehaviour:
     rgba: 4294967295
-  m_fontSize: 28
-  m_fontSizeBase: 28
+  m_fontSize: 24
+  m_fontSizeBase: 24
   m_fontWeight: 400
@@ -282062,4 +282062,4 @@ RectTransform:
   m_AnchorMax: {x: 0, y: 1}
-  m_AnchoredPosition: {x: 2, y: -304}
-  m_SizeDelta: {x: 35, y: 41}
+  m_AnchoredPosition: {x: 2, y: -217}
+  m_SizeDelta: {x: 30, y: 26}
   m_Pivot: {x: 0, y: 1}
@@ -282112,4 +282112,4 @@ MonoBehaviour:
     rgba: 4294967295
-  m_fontSize: 28
-  m_fontSizeBase: 28
+  m_fontSize: 24
+  m_fontSizeBase: 24
   m_fontWeight: 400
@@ -282117,3 +282117,3 @@ MonoBehaviour:
   m_fontSizeMin: 20.16
-  m_fontSizeMax: 28
+  m_fontSizeMax: 24
   m_fontStyle: 0
@@ -312298,4 +312298,4 @@ MonoBehaviour:
     rgba: 4294967295
-  m_fontSize: 28
-  m_fontSizeBase: 28
+  m_fontSize: 24
+  m_fontSizeBase: 24
   m_fontWeight: 400
@@ -312303,3 +312303,3 @@ MonoBehaviour:
   m_fontSizeMin: 20.16
-  m_fontSizeMax: 28
+  m_fontSizeMax: 24
   m_fontStyle: 0
@@ -341337,3 +341337,3 @@ GameObject:
   m_StaticEditorFlags: 0
-  m_IsActive: 1
+  m_IsActive: 0
 --- !u!224 &902006053
@@ -341404,4 +341404,4 @@ MonoBehaviour:
     rgba: 4294967295
-  m_fontSize: 28
-  m_fontSizeBase: 28
+  m_fontSize: 24
+  m_fontSizeBase: 24
   m_fontWeight: 400
@@ -358114,3 +358114,3 @@ RectTransform:
   m_AnchorMax: {x: 0, y: 1}
-  m_AnchoredPosition: {x: 340, y: 48}
+  m_AnchoredPosition: {x: 110, y: 48}
   m_SizeDelta: {x: 410, y: 40}
@@ -362885,4 +362885,4 @@ RectTransform:
   m_AnchorMax: {x: 0, y: 1}
-  m_AnchoredPosition: {x: 53.75, y: -52}
-  m_SizeDelta: {x: 80, y: 60}
+  m_AnchoredPosition: {x: 16, y: -55}
+  m_SizeDelta: {x: 62, y: 54}
   m_Pivot: {x: 0, y: 1}
@@ -365234,4 +365234,4 @@ RectTransform:
   m_AnchorMax: {x: 0, y: 1}
-  m_AnchoredPosition: {x: 178, y: -304}
-  m_SizeDelta: {x: 290, y: 42}
+  m_AnchoredPosition: {x: 164, y: -217}
+  m_SizeDelta: {x: 143, y: 30}
   m_Pivot: {x: 0, y: 1}
@@ -365299,4 +365299,4 @@ MonoBehaviour:
     rgba: 4294967295
-  m_fontSize: 28
-  m_fontSizeBase: 28
+  m_fontSize: 24
+  m_fontSizeBase: 24
   m_fontWeight: 400
@@ -376601,4 +376601,4 @@ RectTransform:
   m_AnchorMax: {x: 0, y: 1}
-  m_AnchoredPosition: {x: 47, y: -0}
-  m_SizeDelta: {x: 113, y: 40}
+  m_AnchoredPosition: {x: 47, y: 0}
+  m_SizeDelta: {x: 83, y: 40}
   m_Pivot: {x: 0, y: 1}
@@ -376651,4 +376651,4 @@ MonoBehaviour:
     rgba: 4294967295
-  m_fontSize: 28
-  m_fontSizeBase: 28
+  m_fontSize: 24
+  m_fontSizeBase: 24
   m_fontWeight: 400
@@ -380792,4 +380792,4 @@ RectTransform:
   m_AnchorMax: {x: 0, y: 1}
-  m_AnchoredPosition: {x: 47, y: -0}
-  m_SizeDelta: {x: 143, y: 40}
+  m_AnchoredPosition: {x: 47, y: 0}
+  m_SizeDelta: {x: 83, y: 40}
   m_Pivot: {x: 0, y: 1}
@@ -380842,4 +380842,4 @@ MonoBehaviour:
     rgba: 4294967295
-  m_fontSize: 28
-  m_fontSizeBase: 28
+  m_fontSize: 24
+  m_fontSizeBase: 24
   m_fontWeight: 400
@@ -387390,4 +387390,4 @@ RectTransform:
   m_AnchorMax: {x: 0, y: 1}
-  m_AnchoredPosition: {x: 375, y: -0}
-  m_SizeDelta: {x: 187.5, y: 164}
+  m_AnchoredPosition: {x: 260, y: 42}
+  m_SizeDelta: {x: 130, y: 130}
   m_Pivot: {x: 0, y: 1}
@@ -441689,4 +441689,4 @@ MonoBehaviour:
     rgba: 4294967295
-  m_fontSize: 28
-  m_fontSizeBase: 28
+  m_fontSize: 24
+  m_fontSizeBase: 24
   m_fontWeight: 400
@@ -441694,3 +441694,3 @@ MonoBehaviour:
   m_fontSizeMin: 20.16
-  m_fontSizeMax: 28
+  m_fontSizeMax: 24
   m_fontStyle: 0
@@ -449033,4 +449033,4 @@ RectTransform:
   m_AnchorMax: {x: 0, y: 1}
-  m_AnchoredPosition: {x: 0, y: -216}
-  m_SizeDelta: {x: 750, y: 13}
+  m_AnchoredPosition: {x: 0, y: -140}
+  m_SizeDelta: {x: 520, y: 2}
   m_Pivot: {x: 0, y: 1}
@@ -457954,4 +457954,4 @@ RectTransform:
   m_AnchorMax: {x: 0, y: 1}
-  m_AnchoredPosition: {x: 0, y: -170}
-  m_SizeDelta: {x: 375, y: 40}
+  m_AnchoredPosition: {x: 130, y: -90}
+  m_SizeDelta: {x: 130, y: 40}
   m_Pivot: {x: 0, y: 1}
@@ -458821,3 +458821,3 @@ RectTransform:
   m_AnchoredPosition: {x: 0, y: 0}
-  m_SizeDelta: {x: 750, y: 212}
+  m_SizeDelta: {x: 520, y: 130}
   m_Pivot: {x: 0, y: 1}
@@ -466668,4 +466668,4 @@ MonoBehaviour:
     rgba: 4294967295
-  m_fontSize: 28
-  m_fontSizeBase: 28
+  m_fontSize: 24
+  m_fontSizeBase: 24
   m_fontWeight: 400
@@ -474534,4 +474534,4 @@ RectTransform:
   m_AnchorMax: {x: 0, y: 1}
-  m_AnchoredPosition: {x: 47, y: -0}
-  m_SizeDelta: {x: 183, y: 40}
+  m_AnchoredPosition: {x: 47, y: 0}
+  m_SizeDelta: {x: 83, y: 40}
   m_Pivot: {x: 0, y: 1}
@@ -474584,4 +474584,4 @@ MonoBehaviour:
     rgba: 4294967295
-  m_fontSize: 28
-  m_fontSizeBase: 28
+  m_fontSize: 24
+  m_fontSizeBase: 24
   m_fontWeight: 400
@@ -477373,4 +477373,4 @@ MonoBehaviour:
     rgba: 4294967295
-  m_fontSize: 28
-  m_fontSizeBase: 28
+  m_fontSize: 24
+  m_fontSizeBase: 24
   m_fontWeight: 400
@@ -477960,4 +477960,4 @@ RectTransform:
   m_AnchorMax: {x: 0, y: 1}
-  m_AnchoredPosition: {x: 178, y: -250}
-  m_SizeDelta: {x: 290, y: 42}
+  m_AnchoredPosition: {x: 164, y: -176}
+  m_SizeDelta: {x: 143, y: 40}
   m_Pivot: {x: 0, y: 1}
@@ -478552,7 +478552,7 @@ RectTransform:
   m_LocalEulerAnglesHint: {x: 0, y: 0, z: 0}
-  m_AnchorMin: {x: 1, y: 1}
-  m_AnchorMax: {x: 1, y: 1}
-  m_AnchoredPosition: {x: -24, y: -34}
-  m_SizeDelta: {x: 92, y: 40}
-  m_Pivot: {x: 1, y: 1}
+  m_AnchorMin: {x: 0, y: 1}
+  m_AnchorMax: {x: 0, y: 1}
+  m_AnchoredPosition: {x: 456, y: -198}
+  m_SizeDelta: {x: 64, y: 48}
+  m_Pivot: {x: 0, y: 1}
 --- !u!114 &1261350651
@@ -478592,3 +478592,3 @@ MonoBehaviour:
       m_Calls: []
-  m_text: / 120
+  m_text: 120
   m_isRightToLeft: 0
@@ -478619,4 +478619,4 @@ MonoBehaviour:
     rgba: 4294967295
-  m_fontSize: 53
-  m_fontSizeBase: 53
+  m_fontSize: 42
+  m_fontSizeBase: 42
   m_fontWeight: 400
@@ -542977,4 +542977,4 @@ RectTransform:
   m_AnchorMax: {x: 0, y: 1}
-  m_AnchoredPosition: {x: 562.5, y: -0}
-  m_SizeDelta: {x: 187.5, y: 164}
+  m_AnchoredPosition: {x: 390, y: 42}
+  m_SizeDelta: {x: 130, y: 130}
   m_Pivot: {x: 0, y: 1}
@@ -572667,4 +572667,4 @@ RectTransform:
   m_AnchorMax: {x: 0, y: 1}
-  m_AnchoredPosition: {x: 47, y: -0}
-  m_SizeDelta: {x: 113, y: 40}
+  m_AnchoredPosition: {x: 47, y: 0}
+  m_SizeDelta: {x: 83, y: 40}
   m_Pivot: {x: 0, y: 1}
@@ -572717,4 +572717,4 @@ MonoBehaviour:
     rgba: 4294967295
-  m_fontSize: 28
-  m_fontSizeBase: 28
+  m_fontSize: 24
+  m_fontSizeBase: 24
   m_fontWeight: 400
@@ -578264,4 +578264,4 @@ RectTransform:
   m_AnchorMax: {x: 0, y: 1}
-  m_AnchoredPosition: {x: 0, y: -124}
-  m_SizeDelta: {x: 187.5, y: 38}
+  m_AnchoredPosition: {x: 0, y: -103}
+  m_SizeDelta: {x: 130, y: 28}
   m_Pivot: {x: 0, y: 1}
@@ -579674,4 +579674,4 @@ RectTransform:
   m_AnchorMax: {x: 0, y: 1}
-  m_AnchoredPosition: {x: 53.75, y: -52}
-  m_SizeDelta: {x: 80, y: 60}
+  m_AnchoredPosition: {x: 16, y: -55}
+  m_SizeDelta: {x: 62, y: 54}
   m_Pivot: {x: 0, y: 1}
@@ -581417,4 +581417,4 @@ RectTransform:
   m_AnchorMax: {x: 0, y: 1}
-  m_AnchoredPosition: {x: 0, y: -305}
-  m_SizeDelta: {x: 39, y: 39}
+  m_AnchoredPosition: {x: 0, y: -217}
+  m_SizeDelta: {x: 34, y: 26}
   m_Pivot: {x: 0, y: 1}
@@ -607360,4 +607360,4 @@ MonoBehaviour:
     rgba: 4294967295
-  m_fontSize: 16
-  m_fontSizeBase: 16
+  m_fontSize: 24
+  m_fontSizeBase: 24
   m_fontWeight: 400
@@ -638103,4 +638103,4 @@ RectTransform:
   m_AnchorMax: {x: 0, y: 1}
-  m_AnchoredPosition: {x: 140, y: -0}
-  m_SizeDelta: {x: 235, y: 40}
+  m_AnchoredPosition: {x: 0, y: -90}
+  m_SizeDelta: {x: 130, y: 40}
   m_Pivot: {x: 0, y: 1}
@@ -674404,4 +674404,4 @@ MonoBehaviour:
     rgba: 4294967295
-  m_fontSize: 28
-  m_fontSizeBase: 28
+  m_fontSize: 24
+  m_fontSizeBase: 24
   m_fontWeight: 400
@@ -682023,3 +682023,3 @@ RectTransform:
   m_AnchoredPosition: {x: -40, y: 40}
-  m_SizeDelta: {x: 750, y: 348}
+  m_SizeDelta: {x: 520, y: 250}
   m_Pivot: {x: 1, y: 0}
@@ -686844,4 +686844,4 @@ RectTransform:
   m_AnchorMax: {x: 0, y: 1}
-  m_AnchoredPosition: {x: 2, y: -250}
-  m_SizeDelta: {x: 35, y: 41}
+  m_AnchoredPosition: {x: 2, y: -180}
+  m_SizeDelta: {x: 30, y: 34}
   m_Pivot: {x: 0, y: 1}
@@ -686894,4 +686894,4 @@ MonoBehaviour:
     rgba: 4294967295
-  m_fontSize: 28
-  m_fontSizeBase: 28
+  m_fontSize: 24
+  m_fontSizeBase: 24
   m_fontWeight: 400
@@ -686899,3 +686899,3 @@ MonoBehaviour:
   m_fontSizeMin: 20.16
-  m_fontSizeMax: 28
+  m_fontSizeMax: 24
   m_fontStyle: 0
@@ -708191,4 +708191,4 @@ RectTransform:
   m_AnchorMax: {x: 0, y: 1}
-  m_AnchoredPosition: {x: 43.75, y: -124}
-  m_SizeDelta: {x: 16, y: 38}
+  m_AnchoredPosition: {x: 2, y: -103}
+  m_SizeDelta: {x: 16, y: 28}
   m_Pivot: {x: 0, y: 1}
@@ -708639,4 +708639,4 @@ RectTransform:
   m_AnchorMax: {x: 0, y: 1}
-  m_AnchoredPosition: {x: 53.75, y: -52}
-  m_SizeDelta: {x: 80, y: 60}
+  m_AnchoredPosition: {x: 16, y: -55}
+  m_SizeDelta: {x: 62, y: 54}
   m_Pivot: {x: 0, y: 1}
@@ -718267,4 +718267,4 @@ RectTransform:
   m_AnchorMax: {x: 0, y: 1}
-  m_AnchoredPosition: {x: 375, y: -170}
-  m_SizeDelta: {x: 187.5, y: 40}
+  m_AnchoredPosition: {x: 260, y: -90}
+  m_SizeDelta: {x: 130, y: 40}
   m_Pivot: {x: 0, y: 1}
@@ -741509,4 +741509,4 @@ RectTransform:
   m_AnchorMax: {x: 0, y: 1}
-  m_AnchoredPosition: {x: 58, y: -303}
-  m_SizeDelta: {x: 96, y: 40}
+  m_AnchoredPosition: {x: 50, y: -217}
+  m_SizeDelta: {x: 52, y: 26}
   m_Pivot: {x: 0, y: 1}
@@ -747343,4 +747343,4 @@ RectTransform:
   m_AnchorMax: {x: 0, y: 1}
-  m_AnchoredPosition: {x: 58, y: -249}
-  m_SizeDelta: {x: 120, y: 49}
+  m_AnchoredPosition: {x: 50, y: -177}
+  m_SizeDelta: {x: 100, y: 40}
   m_Pivot: {x: 0, y: 1}
@@ -751845,4 +751845,4 @@ RectTransform:
   m_AnchorMax: {x: 0, y: 1}
-  m_AnchoredPosition: {x: 138.75, y: -64}
-  m_SizeDelta: {x: 66, y: 36}
+  m_AnchoredPosition: {x: 83, y: -62}
+  m_SizeDelta: {x: 43, y: 40}
   m_Pivot: {x: 0, y: 1}
@@ -755057,4 +755057,4 @@ RectTransform:
   m_AnchorMax: {x: 0, y: 1}
-  m_AnchoredPosition: {x: 43.75, y: -124}
-  m_SizeDelta: {x: 16, y: 38}
+  m_AnchoredPosition: {x: 2, y: -103}
+  m_SizeDelta: {x: 16, y: 28}
   m_Pivot: {x: 0, y: 1}
@@ -760621,4 +760621,4 @@ MonoBehaviour:
     rgba: 4294967295
-  m_fontSize: 26
-  m_fontSizeBase: 26
+  m_fontSize: 24
+  m_fontSizeBase: 24
   m_fontWeight: 400
@@ -776231,4 +776231,4 @@ MonoBehaviour:
     rgba: 4294967295
-  m_fontSize: 22
-  m_fontSizeBase: 28
+  m_fontSize: 24
+  m_fontSizeBase: 24
   m_fontWeight: 400
@@ -794268,4 +794268,4 @@ RectTransform:
   m_AnchorMax: {x: 0, y: 1}
-  m_AnchoredPosition: {x: 187.5, y: -0}
-  m_SizeDelta: {x: 187.5, y: 164}
+  m_AnchoredPosition: {x: 130, y: 42}
+  m_SizeDelta: {x: 130, y: 130}
   m_Pivot: {x: 0, y: 1}
@@ -813668,4 +813668,4 @@ MonoBehaviour:
     rgba: 4294967295
-  m_fontSize: 16
-  m_fontSizeBase: 16
+  m_fontSize: 24
+  m_fontSizeBase: 24
   m_fontWeight: 400
```

</details>

<details>
<summary>Hunk SurvivalHotbar.cs</summary>

```diff
diff --git a/Assets/FPS/Features/Survival/Runtime/SurvivalHotbar.cs b/Assets/FPS/Features/Survival/Runtime/SurvivalHotbar.cs
--- a/Assets/FPS/Features/Survival/Runtime/SurvivalHotbar.cs
+++ b/Assets/FPS/Features/Survival/Runtime/SurvivalHotbar.cs
@@ -23,2 +23,5 @@ namespace FPS
         private ConsumableKind lastConsumable;
+        private readonly int[] lastCounts = new int[4];
+        private readonly float[] verbUntil = new float[4];
+        private bool haveCounts;

@@ -41,2 +44,9 @@ namespace FPS

+            public void SetVerbVisible(bool visible)
+            {
+                if (verb.enabled == visible) return;
+                verb.enabled = visible;
+                SetKey(key.text);
+            }
+
             public void SetKey(string value)
@@ -44,5 +54,6 @@ namespace FPS
                 key.text = value;
-                float verbWidth = Mathf.Min(Mathf.Ceil(verb.GetPreferredValues().x) + 3, width - 47);
-                float keyWidth = Mathf.Clamp(Mathf.Ceil(key.GetPreferredValues().x) + 10, 39, width - verbWidth - 8);
-                float spare = width - verbWidth - keyWidth - 8;
+                float gap = verb.enabled ? 8f : 0f;
+                float verbWidth = verb.enabled ? Mathf.Min(Mathf.Ceil(verb.GetPreferredValues().x) + 3, width - 47) : 0f;
+                float keyWidth = Mathf.Clamp(Mathf.Ceil(key.GetPreferredValues().x) + 10, 39, width - verbWidth - gap);
+                float spare = width - verbWidth - keyWidth - gap;
                 float left = centered ? spare * .5f : alignEnd ? spare : 0;
@@ -50,3 +61,3 @@ namespace FPS
                 CombatHudArt.Place(key.rectTransform, left + 2, 0, keyWidth - 4, 40);
-                float verbLeft = left + keyWidth + 8;
+                float verbLeft = left + keyWidth + gap;
                 CombatHudArt.Place(verb.rectTransform, verbLeft, 0, verbWidth, 40);
@@ -67,2 +78,4 @@ namespace FPS
             inventory = value;
+            haveCounts = false;
+            System.Array.Clear(verbUntil, 0, verbUntil.Length);
             if (grenadeGuide != null) grenadeGuide.Bind(inventory);
@@ -101,2 +114,3 @@ namespace FPS
             int active = inventory.ActiveConsumable == ConsumableKind.Medkit ? 2 : 3;
+            UpdateVerbs((int)inventory.SelectedThrowable.Value, usingItem ? active : -1);
             for (int i = 2; i < 4; i++) rings[i].fillAmount = usingItem && i == active ? inventory.UseProgress : 0;
@@ -115,2 +129,5 @@ namespace FPS
                 int count = inventory.Count((PickupType)((int)PickupType.FragGrenade + i));
+                if (haveCounts && lastCounts[i] != count)
+                    verbUntil[i] = Time.unscaledTime + CombatClusterRules.RecentSeconds;
+                lastCounts[i] = count;
                 counts[i].SetText("\u00d7{0}", count);
@@ -119,3 +136,3 @@ namespace FPS
                 names[i].text = Labels[i];
-                names[i].color = selected ? Theme.Accent : count > 0 ? Theme.Text : Theme.Muted;
+                names[i].color = selected || count > 0 ? Theme.Text : Theme.Muted;
                 if (i < 2) selection[i].gameObject.SetActive(selected);
@@ -123,2 +140,4 @@ namespace FPS
             }
+            haveCounts = true;
+            UpdateVerbs(throwable, usingItem ? active : -1);
             throwHint.SetKey(Key("Grenade", "G"));
@@ -137,2 +156,14 @@ namespace FPS

+        private void UpdateVerbs(int throwable, int consumable)
+        {
+            float now = Time.unscaledTime;
+            throwHint.SetVerbVisible(ShowVerb(0, throwable, now));
+            switchHint.SetVerbVisible(ShowVerb(1, throwable, now));
+            medkitHint.SetVerbVisible(ShowVerb(2, consumable, now));
+            antidoteHint.SetVerbVisible(ShowVerb(3, consumable, now));
+        }
+
+        private bool ShowVerb(int tile, int selected, float now)
+            => CombatClusterRules.ShowVerb(tile == selected, now - verbUntil[tile] + CombatClusterRules.RecentSeconds);
+
         // Column grid (hotbar-local units from the column's top-left): the icon keeps its sprite aspect inside
```

</details>

## Kiểm tra còn lại

- Host chạy `CampaignWaypointPlayModeTests` và xác nhận chấm Factory Power không chồng tracker. Vào trận với host và client, chụp trước/sau ở 1920×1080 và 3840×2160 cho băng đầy, đạn thấp, đang nạp và vừa đổi súng.
- Suy luận từ kích thước rect. Cần nhìn trực tiếp tên vũ khí và cách hiển thị phím đã gán lại khi hiện đạn dự trữ. Từ “Switch type” cũng cần kiểm tra độ vừa sau khi ghép hai hunk.
- Lô A còn kiểm tra host/client, đóng cửa sổ host standalone và ảnh 1080p/4K.

## Sửa nhãn quick-use sau lượt Play Mode

Hai nhãn trong cụm grenade dùng “Equip” và “Switch”. Các ô vẫn rộng 130 đơn vị, đứng cạnh keycap trong hàng hiện có và dùng cỡ chữ 24. Edit Mode đo chiều rộng chữ bằng font được gán trong GameScene và kiểm cả hai nhãn trong phần chiều ngang còn lại. [SurvivalHotbar](../Assets/FPS/Features/Survival/Runtime/SurvivalHotbar.cs) · [Ca đo chữ](../Assets/Tests/HudLayout/Editor/HudLayoutTests.cs)

Biên dịch qua Unity-Skills và Save Gate đạt 0 lỗi C#. Edit Mode `1d404aaf` đạt 631/632, gồm 57/57 ca HudLayout. Ca AudioContent thiếu `SOURCE.md` đã tồn tại trước lượt sửa. Bằng chứng 1080p và 4K của lần chạy lại nằm ở mục Lượt sửa. [Báo cáo Play Mode](QA-Pass-PlayMode-2026-12-08.md)

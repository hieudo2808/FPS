$ErrorActionPreference='Stop'
$f='Assets/FPS/Features'
# Tọa độ dọc tính từ đỉnh LobbyShell, cùng đơn vị Canvas. Chỉ kiểm tra hình học.
$l=(Get-Content Assets/FPS/Scenes/LobbyScene.unity -Raw) -split '(?m)^--- '
$p=(Get-Content "$f/UI/Content/Prefabs/PlayerEntry_Tactical.prefab" -Raw) -split '(?m)^--- '
# Tìm component theo tên GameObject và loại, không theo số dòng.
function Find-Component($doc,[string]$name,[string]$type,[int]$count=1){
  $object=@($doc -match "^!u!1 &" -match "(?m)^  m_Name: $name\r?$")
  if($object.Count -ne 1){throw "$name`: $($object.Count) GameObject, cần 1"}
  $id=[regex]::Match($object[0],'&(\d+)').Groups[1].Value
  $found=@($doc -match "(?m)^  m_GameObject: \{fileID: $id\}" -match "(?m)^(  m_EditorClassIdentifier: .*[.:])?$type`:?\r?$")
  if($found.Count -ne $count){throw "$name/$type`: $($found.Count) component, cần $count"}
  $found
}
function Read-Value([string]$block,[string]$field){if($block -match "(?m)^  $field`: (?:\{.*y: )?(-?[0-9.]+)\}?(?:, z: .*)?\r?$") {return [double]$Matches[1]} throw "Không đọc được $field"}
$panel=Find-Component $l RosterPanel RectTransform
$list=Find-Component $l PlayerList RectTransform
$action=Find-Component $l ActionLine RectTransform
$operator=Find-Component $p OperatorDetail RectTransform
# Hàng có hai LayoutElement: compactHeight chỉ bật cho chỗ trống và phải có ưu tiên cao hơn.
$view=Find-Component $p PlayerEntry_Tactical PlayerRosterEntryView
$compact=[regex]::Match($view,'compactHeight: \{fileID: (\d+)\}').Groups[1].Value
$open,$full=(Find-Component $p PlayerEntry_Tactical LayoutElement 2).Where({$_ -match "^!u!114 &$compact\b"},'Split')
if($open.Count -ne 1){throw 'compactHeight không trỏ tới LayoutElement của hàng'}
if((Read-Value $open[0] m_LayoutPriority) -le (Read-Value $full[0] m_LayoutPriority)){throw 'compactHeight không được ưu tiên'}
$h=[Math]::Max((Read-Value $full[0] m_MinHeight),(Read-Value $full[0] m_PreferredHeight))
$empty=[Math]::Max((Read-Value $open[0] m_MinHeight),(Read-Value $open[0] m_PreferredHeight))
$gap=Read-Value (Find-Component $l PlayerList VerticalLayoutGroup) m_Spacing
$listH=(Read-Value $panel m_SizeDelta)+(Read-Value $list m_SizeDelta)
$top=-(Read-Value $panel m_AnchoredPosition)-(Read-Value $list m_AnchoredPosition)-(Read-Value $list m_SizeDelta)/2
$row4=$top+3*($h+$gap)
$detail=$row4-(Read-Value $operator m_AnchoredPosition)
$line=-(Read-Value $action m_AnchoredPosition)
"Canvas | available=$listH occupied3=$(3*$h+3*$gap+$empty) occupied4=$(4*$h+3*$gap)"
"Canvas | row4=[$row4,$($row4+$h)] detail=[$detail,$($detail+(Read-Value $operator m_SizeDelta))] line=[$line,$($line+(Read-Value $action m_SizeDelta))]"

foreach ($count in 1..4){
  $occupied=$count*$h+(4-$count)*$empty+3*$gap
  if($occupied -gt $listH -or $top+$occupied -gt $line-4){throw "Roster overlaps at $count players"}
}

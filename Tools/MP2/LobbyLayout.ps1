$ErrorActionPreference='Stop'
$f='Assets/FPS/Features'
# Tọa độ dọc tính từ đỉnh LobbyShell, cùng đơn vị Canvas. Chỉ kiểm tra hình học.
$l=Get-Content Assets/FPS/Scenes/LobbyScene.unity
$p=Get-Content "$f/UI/Content/Prefabs/PlayerEntry_Tactical.prefab"
function Read-YValue($row){if($row -match 'y: (-?[0-9.]+)') {return [double]$Matches[1]} throw $row}
$h=[int]($p[612].Split(':')[1])
$empty=[int]($p[613].Split(':')[1])
if($l[2117] -notmatch 'm_Spacing:'){throw 'Vị trí m_Spacing đã thay đổi'}
$gap=[int]($l[2118-1].Split(':')[1])
$listH=(Read-YValue $l[2954])+(Read-YValue $l[2097])
$top=-(Read-YValue $l[2953])-(Read-YValue $l[2096])-(Read-YValue $l[2097])/2
$row4=$top+3*($h+$gap)
$detail=$row4-(Read-YValue $p[385])
$line=-(Read-YValue $l[6055])
"Canvas | available=$listH occupied3=$(3*$h+3*$gap+$empty) occupied4=$(4*$h+3*$gap)"
"Canvas | row4=[$row4,$($row4+$h)] detail=[$detail,$($detail+(Read-YValue $p[386]))] line=[$line,$($line+(Read-YValue $l[6056]))]"

foreach ($count in 1..4){
  $occupied=$count*$h+(4-$count)*$empty+3*$gap
  if($occupied -gt $listH -or $top+$occupied -gt $line-4){throw "Roster overlaps at $count players"}
}

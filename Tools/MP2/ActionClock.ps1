# Contract: the timestamp describing a command must match its actual predicted sample on the wire.
$ErrorActionPreference='Stop'
$features="$PSScriptRoot/../../Assets/FPS/Features"
$prediction=(Get-Content "$features/Characters/Player/Runtime/OwnerPrediction.cs" -Raw) -replace "`r",''
$clock=(Get-Content "$features/Weapons/Runtime/WeaponStability.cs" -Raw) -replace "`r",''
function Read-Body([string]$source,[string]$signature) {
    $start=$source.IndexOf($signature)
    if ($start -lt 0){throw "Not found: $signature"}
    $end=$source.IndexOf("`n        }",$start)
    if($end -lt 0){throw "Missing end of $signature"}
    $source.Substring($start,$end+10-$start)
}
$code=@"
public class ActionClock {
 public class Player { public bool IsOwner=true,IsServer=false; }
 public Player player=new();
 public bool hasConfirmedFireReference=false;
 public uint confirmedFireInputSequence=78;
 public int confirmedFireTick=790;
 public struct PlayerInputPayload {public int tick;public uint sequence;}
 public PlayerInputPayload previousSentInput1=new(){tick=808,sequence=99};
 public byte sentInputHistoryCount=1;
 $(Read-Body $prediction 'public bool TryGetLatestFireReference')
 $(Read-Body $prediction 'public bool TryGetConfirmedFireReference')
 $(Read-Body $clock 'public static int EstimateRemoteTick')
}
"@
Add-Type -TypeDefinition $code -IgnoreWarnings -WarningAction SilentlyContinue
$p=[ActionClock]::new()
[uint32]$seq=0
[int]$tick=0
$ok=$p.TryGetLatestFireReference([ref]$seq,[ref]$tick)
"latest sequence=$seq tick=$tick paired=99/808"
$pass=$ok -and $seq -eq 99 -and $tick -eq 808
# 60 ticks/s, 100 ms round trip, 50 ms server buffer, one tick of local buffer: 809 + 6, below the local clock's 820.
$estimate=[ActionClock]::EstimateRemoteTick(809,821,100,60,.05,1/60,0)
"sample=$tick action=$estimate expected=815 local=821 server=809"
$pass=$pass -and $estimate -eq 815
$ok=$p.TryGetConfirmedFireReference([ref]$seq,[ref]$tick)
"confirmed with no ACK=$ok"
$pass=$pass -and !$ok
$p.hasConfirmedFireReference=$true
$ok=$p.TryGetConfirmedFireReference([ref]$seq,[ref]$tick)
"confirmed sequence=$seq tick=$tick paired=78/790"
$pass=$pass -and $ok -and $seq -eq 78 -and $tick -eq 790
$p.sentInputHistoryCount=0
$ok=$p.TryGetLatestFireReference([ref]$seq,[ref]$tick)
"latest with nothing sent=$ok"
if(!$pass -or $ok){exit 1}

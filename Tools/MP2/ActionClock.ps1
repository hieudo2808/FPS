# Contract: the timestamp describing a command must match its actual predicted sample on the wire.
$ErrorActionPreference='Stop'
$movement = Get-Content "$PSScriptRoot/../../Assets/FPS/Features/Characters/Player/Runtime/PlayerMovement.cs" -Raw
function Read-Body([string]$signature) {
    $start=$movement.IndexOf($signature)
    if ($start -lt 0){throw $signature}
    $end=$movement.IndexOf("`n        }",$start)
    if($end -lt 0){throw "Missing end of $signature"}
    $movement.Substring($start,$end+10-$start)
}
$estimate=if($movement.Contains('public int EstimateActionTick(')){Read-Body 'public int EstimateActionTick('}else{'public int EstimateActionTick(int sampleTick) => sampleTick;'}
$code=@"
public class ActionClock {
 $estimate
 public class Clock { public int Tick; }
 public class Clocks { public bool IsListening=true; public Clock LocalTime=new(),ServerTime=new(); }
 public Clocks NetworkManager=new();
 public class Timer { public int CurrentTick; }
 public Timer networkTimer=new();
 public bool IsOwner=true,IsServer=false,hasConfirmedFireReference=false,hasTickedOnce=true;
 public uint localCommandSequence=99,confirmedFireInputSequence=78;
 public int confirmedFireTick=790,lastSentCommandTick=808;
 public struct PlayerInputPayload {public int tick;public uint sequence;}
 public PlayerInputPayload previousSentInput1=new(){tick=808,sequence=99};
 public byte sentInputHistoryCount=1;
 $(Read-Body 'public bool TryGetLatestFireReference')
 $(Read-Body 'public bool TryGetConfirmedFireReference')
}
"@
Add-Type -TypeDefinition $code -IgnoreWarnings -WarningAction SilentlyContinue
$p=[ActionClock]::new()
$p.NetworkManager.LocalTime.Tick=821
$p.NetworkManager.ServerTime.Tick=809
$p.networkTimer.CurrentTick=802
[uint32]$seq=0
[int]$tick=0
$ok=$p.TryGetLatestFireReference([ref]$seq,[ref]$tick)
"latest sequence=$seq tick=$tick paired=99/808"
$estimate=$p.EstimateActionTick($tick)
"sample=$tick action=$estimate local=821 server=809"
$pass=$ok -and $seq -eq 99 -and $tick -eq 808 -and $estimate -eq 815
$ok=$p.TryGetConfirmedFireReference([ref]$seq,[ref]$tick)
"confirmed with no ACK=$ok"
$pass=$pass -and !$ok
$p.hasConfirmedFireReference=$true
$ok=$p.TryGetConfirmedFireReference([ref]$seq,[ref]$tick)
"confirmed sequence=$seq tick=$tick paired=78/790"
if(!$pass -or !$ok -or $seq -ne 78 -or $tick -ne 790){exit 1}

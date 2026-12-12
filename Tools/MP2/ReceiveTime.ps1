# Replay the EarlyUpdate / PreUpdate ordering recorded at review1 p0 lines 780-787.
$ErrorActionPreference='Stop'
$src=Get-Content "$PSScriptRoot/../../Assets/FPS/Features/Networking/Runtime/LagCompensationManager.cs" -Raw
$signature='public static double ReceiveTime('
$method='public static double ReceiveTime(double clock, bool early, double dt) => clock;'
if($src.Contains($signature)){
    $start=$src.IndexOf($signature)
    $end=$src.IndexOf("`n        }",$start)
    $method=$src.Substring($start,$end-$start+10)
}
Add-Type -TypeDefinition "public class ClockProbe { $method }"
$cases=@(
    @{clock=3369;early=$true;dt=.2406;tick=3383}
    @{clock=3383;early=$false;dt=.2406;tick=3383}
    @{clock=3369;early=$true;dt=0;tick=3369}
)
$failed=$false
foreach($case in $cases){
    $actual=[math]::Floor(60*[ClockProbe]::ReceiveTime($case.clock/60.0,$case.early,$case.dt))
    if($actual -ne $case.tick){$failed=$true}
    "early=$($case.early) tick=$actual expected=$($case.tick) delta=$($case.dt)"
}
if($failed){exit 1}

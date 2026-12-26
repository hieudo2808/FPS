#requires -Version 7.2
# Extract production methods into a deterministic, linear, 60 Hz simulation.
# No Unity scene or network. Run in a fresh pwsh process.
$ErrorActionPreference='Stop'
$r="$PSScriptRoot/../../Assets/FPS/Features"
$n="$r/Networking/Runtime"
# The probe below plays the part of the player: drop the references between the movement classes.
$src='ServerCommandQueue','OwnerPrediction'|ForEach-Object{Get-Content "$r/Characters/Player/Runtime/$_.cs"}|
    ForEach-Object{$_ -replace '\bplayer\.(?:(?:Motor|OwnerInput|Prediction|Commands|AimHistory|Visual)\.)?','' -replace '\bPlayerMovement\.(?=\w)',''}
$pay=Get-Content "$n/PlayerInputPayload.cs"
$seq=Get-Content "$n/NetworkSequence.cs"
$timer=Get-Content "$n/NetworkTimer.cs"
$policy=Get-Content "$n/NetworkGameplayPolicy.cs"
function Read-Region($left,$right){
    $code=$src -join [Environment]::NewLine
    $start=$code.IndexOf($left)
    $end=$code.IndexOf($right,$start+1)
    if($start -lt 0 -or $end -lt 0){throw "Missing $left or $right"}
    $code.Substring($start,$end-$start)
}
function Read-Method($name){
    $code=$src -join [Environment]::NewLine
    $start=$code.IndexOf($name)
    $end=$code.IndexOf([Environment]::NewLine+'        }',$start)
    if($start -lt 0 -or $end -lt 0){throw $name}
    $code.Substring($start,$end-$start+9+[Environment]::NewLine.Length)
}
function Get-Slice($file,$a,$b){$file[($a-1)..($b-1)] -join [Environment]::NewLine}
$code=@"
using System;
using System.Collections.Generic;
using FPS;
using Vector3=System.Numerics.Vector3;
$(Get-Slice $timer 3 49)
$(Get-Slice $policy 1 28)
public struct Vector2 {
 public float x,y;
 public static Vector2 zero => default;
 public static Vector2 ClampMagnitude(Vector2 v,float lim)=>v;
 public float magnitude=>MathF.Sqrt(x*x+y*y);
}
public class Mathf {
 public static int Max(int a,int b)=>Math.Max(a,b);
 public static int Clamp(int x,int a,int b)=>Math.Clamp(x,a,b);
 public static float Clamp(float x,float a,float b)=>Math.Clamp(x,a,b);
 public static float Clamp01(float x)=>Clamp(x,0,1);
 public static float Repeat(float x,float max)=>x%max;
}
public struct PlayerInputPayload {
$(Get-Slice $pay 11 18)
}
public struct PlayerStatePayload {
public int tick,ownerTick; public uint lastProcessedCommand,transferSerial;public Vector3 position;
}
public struct PlayerCommandPacket {
public byte commandCount; public uint transferSerial; public PlayerInputPayload latest,previous1,previous2; public PlayerInputPayload GetCommand(int i)=>i==0?latest:i==1?previous1:previous2;
}
$((($seq | Select-Object -Last 13 | Select-Object -First 12) -join [Environment]::NewLine))
public class PlayerHealth {public bool CanUseCombat=>true;public bool IsDownedConscious=>false;}
public class CampaignMissionController {public static CampaignMissionController Instance=>null; public bool BlocksInput=>false;}
public class Transform {public Vector3 position; public Vector2 eulerAngles;public float rotation;}
public class Quaternion {public static float Euler(float x,float y,float z)=>y;}
public class NetworkHardeningConfig {public int MaxFutureInputTicks=2,MaxPastInputTicks=60;}
public class NetworkHardeningRuntime {public static NetworkHardeningConfig Current=new();}
public class Probe {
 const int BUFFER_SIZE=2048,SERVER_INPUT_BUFFER_TICKS=3,STATE_SEND_EVERY_N_TICKS=2,OwnerClientId=0;
 const float TICK_DT=1f/60,reconciliationThreshold=.05f;
 public class NetworkManager {public static class ServerTime {public static int Tick;}}
 Dictionary<int,PlayerInputPayload> pendingInputs=new();
$(Read-Region 'private readonly List<int> staleInputTicks' 'private readonly PlayerMovement player')
$(Read-Region 'private int lastSnapshotTick' 'private bool hasConfirmedFireReference')
 uint transferSerial=0;
 Transform transform=new(),visualRoot=null;
 PlayerStatePayload[] stateBuffer=new PlayerStatePayload[BUFFER_SIZE];
 PlayerInputPayload[] inputBuffer=new PlayerInputPayload[BUFFER_SIZE];
 NetworkTimer networkTimer=new(TICK_DT);
 Queue<(int,PlayerStatePayload)> down=new();
 Vector3 previousTickPosition,currentTickPosition;
 int snaps=0, oldPackets=0, futurePackets=0;
 float planarSpeed; bool aimHeld;
 PlayerHealth GetComponent<T>()=>new();
 void RecordServerAim(PlayerInputPayload input,int tick){}
 bool hasConfirmedFireReference; uint confirmedFireInputSequence; int confirmedFireTick;
 $(Read-Method 'private void CaptureConfirmedFireReference')
 static int PositiveModulo(int t,int n)=>(t%n+n)%n;
 void SendStateClientRpc(PlayerStatePayload s){down.Enqueue((NetworkManager.ServerTime.Tick+4,s));}
 void AddCorrection(Vector3 visualBefore,float error){}
 PlayerStatePayload CaptureState(int tick)=>new PlayerStatePayload{position=transform.position,tick=tick,lastProcessedCommand=lastProcessedCommandSequence};
 void ApplyAuthoritativeState(PlayerStatePayload s){snaps++;transform.position=s.position;}
 PlayerInputPayload SimulateTick(PlayerInputPayload p,float dt){aimHeld=p.aim;planarSpeed=p.move.y*3.5f;transform.position+=Vector3.UnitZ*planarSpeed*dt; return p;}
$(Read-Region 'internal void Receive' 'internal void ServerTick')
$(Read-Method 'internal void ServerTick')
$(Read-Method 'public static bool TrySanitizeInput')
$(Read-Method 'internal static bool IsFinite')

$(if($src -match 'void AlignOwnerClock'){Read-Method 'internal void AlignOwnerClock'})
$(Read-Method 'private int GetMinPendingTick')
$(Read-Method 'private void CleanupOldInputs')
$(Read-Method 'internal void Reconcile')
$(Read-Method 'private void ReplayFrom')

 // Một bước đồng hồ tường dài 1/60 giây. Đường về cố định 4 tick, không mất gói.
 // Trong ca khựng hình, client không cập nhật trong 11 bước rồi nhận deltaTime = 0,2 s.
 public static bool Invalid(){
   var s=new Probe();
   NetworkManager.ServerTime.Tick=42;
   s.Receive(new PlayerCommandPacket{commandCount=1,latest=new PlayerInputPayload{tick=42,sequence=1}},2);
   return s.pendingInputs.Count==0 && !TrySanitizeInput(new PlayerInputPayload{tick=45},42,out _) && !TrySanitizeInput(new PlayerInputPayload{tick=42,yaw=float.NaN},42,out _);
 }
 public static string Run(int uplink, int delta, bool recover, bool stall, int hostFrame=1, bool aimBefore=false,int offset=0,bool loss=false,bool silence=false,bool freeze=false) {
     var c = new Probe();
     var s = new Probe();
     var q = new Queue<(int due, PlayerCommandPacket packet)>();
     PlayerCommandPacket packet = default;
     float min = float.MaxValue, max = float.MinValue;
     c.networkTimer.CurrentTick = 1+offset;

     for(int t=1; t<=360; t++) {
         NetworkManager.ServerTime.Tick = t;
         if((!stall || t<=60 || t>=72) && (!freeze || t<40 || t>75)) {
             while(s.down.Count>0 && s.down.Peek().Item1<=t)
                 c.Reconcile(s.down.Dequeue().Item2);

             $(if($src -match "void AlignOwnerClock"){ "c.AlignOwnerClock(t);" })
             c.networkTimer.Accumulate(stall && t==72 ? .2f : TICK_DT);
             while(c.networkTimer.CanTick()) {
                 c.networkTimer.ConsumeTick();
                 int tick = c.networkTimer.CurrentTick++; if(tick<0)continue;
                 var p = new PlayerInputPayload {
                     tick=tick, sequence=(uint)tick, aim=t>120 || aimBefore, move=new Vector2{y=t>120?1:0}
                 };
                 c.inputBuffer[tick]=p;
                 c.SimulateTick(p,TICK_DT);
                 c.stateBuffer[tick]=c.CaptureState(tick);
                 packet.previous2=packet.previous1;
                 packet.previous1=packet.latest;
                 $(if($src -match "void AlignOwnerClock"){ "p.tick=(int)(p.tick+c.tickOffset);" })
                 packet.latest=p;
                 packet.commandCount=(byte)Math.Min(tick,3);
                 int delay = uplink + (t>60 && (!recover || t<=240) ? delta : 0);
                 if((!loss || t%19!=0)&&(!silence||t<200)){
                    q.Enqueue((t+delay,packet));
                    if(loss && t%11==0)q.Enqueue((t+delay+1,packet));
                 }
             }
         }
         if(t>60 && t<60+hostFrame) continue;
         while(q.Count>0 && q.Peek().due<=t)
             {
                 var pkt=q.Dequeue().packet;
                 if(s.hasStartedServerTicking) {
                     if(pkt.latest.tick<s.nextServerTick) s.oldPackets++;
                     else if(pkt.GetCommand(pkt.commandCount-1).tick>s.nextServerTick+2) s.futurePackets++;
                 }
                 s.Receive(pkt,OwnerClientId);
             }
         s.networkTimer.Accumulate(t==60+hostFrame ? hostFrame*TICK_DT : TICK_DT);
         while(s.networkTimer.CanTick()){
             s.networkTimer.ConsumeTick();
             s.ServerTick(); s.networkTimer.CurrentTick++;
         }
         if(t>300) {
             float z=c.transform.position.Z;
             min=Math.Min(z,min);
             max=Math.Max(z,max);
         }
     }
     bool ok=silence?s.planarSpeed==0 && !s.aimHeld:s.transform.position.Z>=12.5f && s.transform.position.Z<=14.5f && s.lastProcessedCommandSequence>300 && s.lastInput.aim;
     return (ok?"PASS ":"FAIL ")+FormattableString.Invariant($"up={uplink}, delta={delta}, recover={recover}, stall={stall}, sent={packet.latest.sequence}, ack={s.lastProcessedCommandSequence}, next={s.nextServerTick}, repeat={s.repeatedInputTicks}, serverZ={s.transform.position.Z:F3}, ownerRangeLastSecond=[{min:F3},{max:F3}], snaps={c.snaps}, hostFrame={hostFrame}, aimBefore={aimBefore}, serverLastAim={s.lastInput.aim}, allLate={s.oldPackets}, allEarly={s.futurePackets}");
 }
}
"@
Add-Type -TypeDefinition ($code.Replace('Vector3.zero','Vector3.Zero')) -IgnoreWarnings -WarningAction SilentlyContinue
$results=@(
  "MOV-01 "+[Probe]::Run(4,0,$false,$false)
  "MOV-02 "+[Probe]::Run(4,3,$false,$false)
  "MOV-03 "+[Probe]::Run(12,-8,$false,$false)
  "MOV-04 "+[Probe]::Run(4,12,$false,$false)
  foreach($delay in 2,4,7){"MOV-05 "+[Probe]::Run($delay,0,$false,$false,12)}
  "MOV-06 "+[Probe]::Run(4,0,$false,$true)
  "MOV-07 "+[Probe]::Run(4,0,$false,$false,1,$false,0,$false,$false,$true)
  foreach($offset in 45,47,50){"MOV-08 "+[Probe]::Run(4,0,$false,$false,1,$false,$offset)}
  foreach($delta in -10,-8,9){"MOV-09 "+[Probe]::Run(13,$delta,$false,$false)}
  "MOV-10 "+[Probe]::Run(4,0,$false,$false,1,$false,0,$true)
  "MOV-11 "+[Probe]::Run(4,0,$false,$false,1,$false,0,$false,$true)
  "MOV-12 "+[Probe]::Run(7,13,$true,$false)
  if([Probe]::Invalid()){"MOV-13 PASS"}else{"MOV-13 FAIL"}
  "MOV-14 "+[Probe]::Run(4,0,$false,$false,12,$false,0,$false,$false,$true)
)
$results
if($results -match ' FAIL'){exit 1}

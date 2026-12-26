// Chỉ biên dịch cho bản sao chẩn đoán. Chạy qua Relay, không có nhánh kết nối LAN.
using System;
using System.Reflection;
using System.IO;
using System.Collections.Generic;
using System.Threading.Tasks;
using FPS;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Networking.Transport;
using UnityEngine;
using Unity.Networking.Transport.Relay;
using UnityEngine.SceneManagement;
public static class RelayProbe {
  const BindingFlags B=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
  static int id,mode,step,exitStep,players;
  static bool init,deploy,leave,failed,contested;
  static string dir,prev="";
  static float nextReady,nextPick;
  static float start=-1,t=-1,heartbeat=-1,lastSample=-1,maxdt,exitAt=-1,readyAt=-1;
  static int shootFrame=-1,aimFrame=-1,corrections;
  static uint confirmed;
  static string scenario;
  static bool capture;
  static void Pick(WaitingRoomManager room,int choice){
    if(Arg("-qaUi","0")!="1"){
      room.SetCharacterServerRpc((PlayerCharacterId)choice);
      return;
    }
    var ui=UnityEngine.Object.FindAnyObjectByType<WaitingRoomUI>();
    if(ui==null)return;
    var options=(List<PlayerCharacterId>)Read(ui,"available");
    int index=options.IndexOf((PlayerCharacterId)choice);
    if(index<0)return;
    var dropdown=Read(ui,"characterDropdown");
    Log("UI choice="+choice+" index="+index);
    dropdown.GetType().GetProperty("value").SetValue(dropdown,index);
  }
  static readonly HashSet<string> framesTaken=new();
  static void Capture(string key){
    if(!capture || !framesTaken.Add(key))return;
    int width=id==0?1920:3840,height=id==0?1080:2160;
    var camera=Camera.main;
    bool temporary=camera==null;
    if(temporary){
      camera=new GameObject("QA Render").AddComponent<Camera>();
      camera.enabled=false;
      camera.clearFlags=CameraClearFlags.SolidColor;
      camera.backgroundColor=Color.black;
    }
    var extra=camera.GetComponent("UniversalAdditionalCameraData");
    var post=extra?.GetType().GetProperty("renderPostProcessing");
    var oldPost=post?.GetValue(extra);
    var mask=camera.cullingMask;
    var old=camera.targetTexture;
    var active=RenderTexture.active;
    var rt=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32);
    var texture=new Texture2D(width,height,TextureFormat.RGB24,false);
    var changed=new List<(Canvas,Camera,float)>();
    try{
      post?.SetValue(extra,false);
      camera.cullingMask|=1|(1<<5);
      camera.targetTexture=rt;
      foreach(var c in UnityEngine.Object.FindObjectsByType<Canvas>()){
        if(!c.isRootCanvas || c.renderMode!=RenderMode.ScreenSpaceOverlay || !c.enabled)continue;
        changed.Add((c,c.worldCamera,c.planeDistance));
        c.renderMode=RenderMode.ScreenSpaceCamera;
        c.worldCamera=camera;
        c.planeDistance=camera.nearClipPlane+.5f;
      }
      Canvas.ForceUpdateCanvases();
      camera.Render();
      RenderTexture.active=rt;
      texture.ReadPixels(new Rect(0,0,width,height),0,0);
      texture.Apply();
      File.WriteAllBytes(Path.Combine(dir,"p"+id+"-"+key+".jpg"),ImageConversion.EncodeToJPG(texture,95));
      Log("CAPTURE "+key+" "+width+"x"+height+" overlays="+changed.Count);
    }finally{
      foreach(var (c,cam,plane) in changed){
        c.planeDistance=plane;
        c.worldCamera=cam;
        c.renderMode=RenderMode.ScreenSpaceOverlay;
      }
      camera.cullingMask=mask;
      post?.SetValue(extra,oldPost);
      camera.targetTexture=old;
      RenderTexture.active=active;
      RenderTexture.ReleaseTemporary(rt);
      UnityEngine.Object.Destroy(texture);
      if(temporary)UnityEngine.Object.Destroy(camera.gameObject);
    }
  }
  static int networkStep,releaseStep;
  static ulong originalPlayer;
  static float sessionDuration;
  static bool postReconnect;
  public static void NetworkEvent(string name){
    var frames=new System.Diagnostics.StackTrace().GetFrames();
    var callers=new List<string>();
    foreach(var frame in frames){
      var method=frame.GetMethod();
      string type=method?.DeclaringType?.Name;
      if(type==null || type.StartsWith("Async") || type.StartsWith("Task") || type=="RelayProbe")continue;
      callers.Add(type+"."+method.Name);
      if(callers.Count==11)break;
    }
    Log("SESSION "+name+" "+string.Join(" ",callers));
  }
  public static void ActionTime(int receive,int estimate){
    Log($"ACTION receive={receive} estimate={estimate} age={receive-estimate}");
  }
  static Task<SessionOperationResult> job;
  static string Arg(string key,string fallback){var args=Environment.GetCommandLineArgs();int p=Array.IndexOf(args,key);return p>=0?args[p+1]:fallback;}
  static float now=>Time.realtimeSinceStartup;
  static object Read(object obj,string key)=>obj.GetType().GetField(key,B).GetValue(obj);
  static void Log(string msg)=>Debug.Log("[MP1] "+DateTime.UtcNow.ToString("HH:mm:ss.fff")+" "+now.ToString("F3")+" "+msg);
  public static void Boot(){
    if(init)return;
    init=true;
    capture=Arg("-qaCapture","0")=="1";
    scenario=Arg("-qaScenario","standard");
    sessionDuration=scenario=="soak"?1800:scenario=="rejoin"?85:0;
    dir=Arg("-qaDir","");id=int.Parse(Arg("-qaId","0"));mode=int.Parse(Arg("-qaMode","1"));players=int.Parse(Arg("-qaN","4"));
    if(Application.productName!="OPRelayTest1213_"+id||!Directory.Exists(dir)){Debug.LogError("QA isolation mismatch "+Application.productName);Application.Quit(13);return;}
    Application.SetStackTraceLogType(LogType.Warning,StackTraceLogType.ScriptOnly);
    Application.SetStackTraceLogType(LogType.Error,StackTraceLogType.ScriptOnly);
    Application.runInBackground=true;Application.targetFrameRate=60;
    PlayerPrefs.SetString("OnlineAuthenticationProfile","MP1213_"+id);
    PlayerPrefs.SetString("PlayerName","QA"+id);
    PlayerPrefs.SetString("RelayProtocol",Arg("-qaProtocol","DTLS"));
    Log("SOURCE hash="+File.ReadAllText(Path.Combine(dir,"..","source.sha256")).Trim()+" utc="+DateTime.UtcNow.ToString("o"));
    Log("SCENARIO "+scenario);
    Log("BOOT isolated="+Application.productName+" mode="+mode+" requested="+Arg("-qaProtocol","DTLS")+" count="+players);
  }
  public static NetworkSettings Shape(NetworkSettings cfg){
    uint delay=mode==0?0:new uint[]{0,4,65,190}[id];
    uint jitter=mode==0?0:new uint[]{0,2,25,40}[id];
    float loss=mode==0||id!=3?0:4;
    if(delay>0||scenario=="vary"||scenario=="rejoin")cfg.WithNetworkSimulatorParameters(0f,loss,delay,jitter);
    Log("NET sendDelayMs="+delay+" jitterMs="+jitter+" sendLossPct="+loss);
    return cfg;
  }
  public static void Private(Unity.Services.Multiplayer.SessionOptions options){ options.IsPrivate=true; }
  public static Vector2 Move()=>!InputManager.GameplayInputBlocked && t>=0 && t<3 ? (id==0?Vector2.down:Vector2.up):Vector2.zero;
  public static bool Fire()=>id==1&&t>=4&&t<5.2;
  public static bool FireDown()=>Time.frameCount==shootFrame;
  public static void FireResult(WeaponStatePublisher p,FireRejectReason result){Log("FIRE owner="+p.Handler.OwnerClientId+" result="+result);}
  static CursorLockMode prevLock=(CursorLockMode)99;
  public static void Lock(CursorLockMode requested){
    if(requested!=prevLock){Log("CURSOR request="+requested+" by="+new System.Diagnostics.StackTrace().GetFrame(1).GetMethod().Name);prevLock=requested;}
  }
  public static void Warning(object variable){
    Log("NV class="+variable.GetType().ToString()+" stack="+new System.Diagnostics.StackTrace().ToString().Replace(Environment.NewLine, " | "));
  }
  public static bool Aim()=>t>=6 && t<9;
  public static bool AimDown()=>Time.frameCount==aimFrame;
  public static void Correction(PlayerStatePayload p){corrections++;}
  public static void Snapshot(PlayerStatePayload p){confirmed=p.lastProcessedCommand;}

  static Dictionary<ulong,int> late=new Dictionary<ulong,int>(),early=new Dictionary<ulong,int>(),counts=new Dictionary<ulong,int>();
  static int Val(Dictionary<ulong,int> m,ulong k)=>m.TryGetValue(k,out var v)?v:0;
  static Dictionary<ulong,int> newest=new Dictionary<ulong,int>(), firstRx=new Dictionary<ulong,int>();
  public static void Received(PlayerMovement m,PlayerCommandPacket p){
    if(!m.IsServer)return;
    ulong k=m.OwnerClientId;counts[k]=Val(counts,k)+1;
    newest[k]=p.latest.tick;
    int actual=NetworkManager.Singleton.ServerTime.Tick;
    if(!firstRx.ContainsKey(k))firstRx[k]=actual;
    if(counts[k]<=4||counts[k]%300==0)Log($"RX k={k} count={counts[k]} clock={actual} latest={p.latest.tick} seq={p.latest.sequence} expect={Read(m.Commands,"nextServerTick")} delta={p.latest.tick-actual}");
    if(!(bool)Read(m.Commands,"hasStartedServerTicking"))return;
    int n=(int)Read(m.Commands,"nextServerTick");
    if(p.latest.tick<n)late[k]=Val(late,k)+1;
    else if(p.GetCommand(p.commandCount-1).tick>n+2)early[k]=Val(early,k)+1;
  }
  public static void Edge(PlayerHealth p,string method){
    if(p!=null)Log("EVENT player="+p.OwnerClientId+" action="+method+" ready="+p.IsInputReady);
  }
  [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)] public static void Watch(NetworkBehaviour p,string method)=>WatchAt(p,method);
  // Weapon helpers are plain classes: watch the WeaponManager that owns them.
  [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)] public static void WatchHelper(object helper,string method)=>WatchAt((NetworkBehaviour)Read(helper,"manager"),method);
  [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)] static void WatchAt(NetworkBehaviour p,string method){
    if(id!=0||p==null)return;
    var w=p.GetComponent<WeaponManager>();
    if(w==null)return;
    var a=p.GetComponent<PlayerMovement>()?.CharacterAnimation;
    Log($"WATCH k={p.OwnerClientId} enter={p.GetType().Name}.{method} primary={w.ActivePrimaryWeaponId} current={w.CurrentWeapon?.name} slot={w.CurrentWeaponIndex} ctl={a?.runtimeAnimatorController?.name} pending={Read(w.ThirdPerson,"thirdPersonEquipCompletionPending")} caller={new System.Diagnostics.StackTrace().GetFrame(3)?.GetMethod()?.Name}");
  }
  public static void Tick(){
    if(!init)return;
    if(now>230+sessionDuration || (exitAt>0 && now-exitAt>16)){Application.Quit(11);return;}
    try{Run();}catch(Exception e){if(!failed){failed=true;Debug.LogError("[MP1] PROBE "+e);}}
  }
  static void ApplyNetworkScenario(UnityTransport tr,NetworkManager nm,PlayerHealth local){
    if(id!=2 || t<0 || tr==null || nm==null || !nm.IsListening)return;
    ref var driver=ref tr.GetNetworkDriver();
    if(!driver.IsCreated)return;
    if(scenario=="vary"){
      if(networkStep==0 && t>=.5f){
        driver.ModifyNetworkSimulatorParameters(new NetworkSimulatorParameter{
          SendDelayMS=160, SendJitterMS=30, SendPacketLossPercent=3});
        networkStep=1; Log("SHAPE delay=160 jitter=30 loss=3");
      }else if(networkStep==1 && t>=1.7f){
        driver.ModifyNetworkSimulatorParameters(new NetworkSimulatorParameter{SendDelayMS=8,SendJitterMS=2});
        networkStep=2;Log("SHAPE delay=8 jitter=2 loss=0");
      }
    }
    if(scenario=="rejoin" && networkStep==0 && t>=16 && local!=null){
      originalPlayer=local.StablePlayerId.Value;
      driver.ModifyNetworkSimulatorParameters(new NetworkSimulatorParameter{SendPacketLossPercent=100,ReceivePacketLossPercent=100});
      networkStep=1;Log("OUTAGE id="+nm.LocalClientId);
    }else if(scenario=="rejoin" && networkStep==1 && t>=48){
      driver.ModifyNetworkSimulatorParameters(new NetworkSimulatorParameter());
      networkStep=2;Log("RESTORED id="+nm.LocalClientId);
    }
    if(scenario=="rejoin" && networkStep==2 && local!=null && local.IsSpawned && local.IsInputReady && !postReconnect){
      postReconnect=true;
      Log("REJOIN id="+nm.LocalClientId+" samePlayer="+(local.StablePlayerId.Value==originalPlayer));
    }
  }
  static void Run(){
    var g=NetworkGameManager.Instance;
    if(g==null)return;
    var nm=NetworkManager.Singleton;
    var tr=nm!=null?nm.GetComponent<UnityTransport>():null;
    string scene=SceneManager.GetActiveScene().name;
    var c=CampaignMissionController.Instance;
    string phase=c!=null&&c.State!=null?c.State.phase.ToString():"-";
    var room=WaitingRoomManager.Instance;
    var local=PlayerHealth.LocalInstance;
    if(start>=0)t=now-start;
    ApplyNetworkScenario(tr,nm,local);
    int n=room!=null&&room.IsSpawned?room.Players.Count:0;
    string key=scene+" reason="+g.LastDisconnectMessage+" peers="+(nm!=null&&nm.IsServer?nm.ConnectedClientsIds.Count:0)+" state="+g.State+" lobbyN="+n+" phase="+phase+" local="+(local!=null)+" lock="+Cursor.lockState+" visible="+Cursor.visible+" UI="+UiStateStack.Top;
    maxdt=Mathf.Max(maxdt,Time.unscaledDeltaTime);
    if(key!=prev||now>heartbeat){
      string status="-";ulong rtt=0;
      if(tr!=null&&nm.IsListening){
        ref var dr=ref tr.GetNetworkDriver();if(dr.IsCreated)status=dr.GetRelayConnectionStatus().ToString();
        if(!nm.IsServer&&nm.IsConnectedClient)rtt=tr.GetCurrentRtt(0);
      }
      Log(key+" relay="+status+" ws="+(tr!=null&&tr.UseWebSockets)+" rtt="+rtt+" maxFrame="+maxdt.ToString("F4")+" t="+t.ToString("F2"));
      maxdt=0;prev=key;heartbeat=now+1f;
    }
    if(job!=null&&job.IsCompleted){
      if(job.IsFaulted)Log("JOB fault "+job.Exception.GetBaseException().GetType().Name);
      else if(!job.IsCanceled)Log("JOB ok="+job.Result.Succeeded+" reason="+job.Result.FailureReason);
      job=null;
    }
    if(File.Exists(Path.Combine(dir,"stop"))){if(!leave){leave=true;exitAt=now;g.Disconnect();} }
    if(scene=="MainMenu" && g.State==SessionState.Offline && exitAt>0 && now-exitAt>2f)Capture("menu");
    if(leave){
      if(scene=="MainMenu" && g.State==SessionState.Offline && now-exitAt>3f){Log("END menu lock="+Cursor.lockState+" visible="+Cursor.visible);Application.Quit();}
      return;
    }
    if(g.State==SessionState.Offline&&g.IsServicesInitialized&&step==0&&now>2){
      if(id==0){step=1;job=g.StartHostGameAsync();}
      else if(File.Exists(Path.Combine(dir,"join")) && (DateTime.UtcNow-File.GetLastWriteTimeUtc(Path.Combine(dir,"join"))).TotalSeconds>(Arg("-qaBurst","0")=="1"?0:id*7)){
        string code=File.ReadAllText(Path.Combine(dir,"join")).Trim();if(code.Length>2){step=1;job=g.JoinGameAsync(code);}
      }
    }
    if(g.State==SessionState.Lobby&&n>0&&room!=null){
      if(id==0&&step==1){File.WriteAllText(Path.Combine(dir,"join"),g.CurrentJoinCode);step=2;}
      for(int i=0;i<n;i++){
        var row=room.Players[i];if(row.clientId==nm.LocalClientId && now>=nextPick && (!row.isReady||row.characterId!=id)){
          nextPick=now+.5f;
          if(id>0 && !contested){
            if(room.Players[0].characterId!=0)break;
            contested=true;
            Log("TRY occupied=0");
            room.SetCharacterServerRpc((PlayerCharacterId)0);
            break;
          }
          if(contested && row.characterId==0)throw new Exception("Duplicate character accepted");
          if(id==1 && releaseStep==0 && row.characterId==id){
            releaseStep=1;
            Pick(room,byte.MaxValue);
            break;
          }
          if(releaseStep==1){
            if(row.characterId!=byte.MaxValue)break;
            Log("RELEASE confirmed ready="+row.isReady);
            releaseStep=2;
          }
          Log("LOBBY localId="+row.clientId+" character="+row.characterId);if(row.characterId!=id){
            Pick(room,id);
            break;
          }
          bool selected=n==players;
          for(int j=0;j<n;j++)selected &= room.Players[j].characterId<4;
          if(selected&&!row.isReady && now>=nextReady){
            if(Arg("-qaUi","0")=="1"){
              var ui=UnityEngine.Object.FindAnyObjectByType<WaitingRoomUI>();
              if(ui==null)break;
              var button=Read(ui,"readyButton");
              if(!(bool)button.GetType().GetProperty("interactable").GetValue(button))break;
              Log("UI ready");
              ui.OnReadyClicked();
            }else room.ToggleReadyServerRpc();
            nextReady=now+1f;
          }

        }
      }
      if(n==4 && room.AreAllPlayersReady() && now>nextReady+.15f)Capture("lobby");
      if(id==0&&nm.ConnectedClientsIds.Count==players&&n==players&&room.AreAllPlayersReady()&&!deploy){
        if(readyAt<0){
          readyAt=now;
          for(int j=0;j<n;j++)Log("READY id="+room.Players[j].clientId+" character="+room.Players[j].characterId);
        }
        if(now-readyAt>4 && !File.Exists(Path.Combine(dir,"hold"))){deploy=true;Log("DEPLOY peers="+n);job=room.StartMatchAsync();}
      }
    }
    if(local!=null&&c!=null&&c.IsSpawned){
      if(start<0&&local.IsInputReady&&!c.BlocksInput&&g.State==SessionState.InMatch&&!InputManager.GameplayInputBlocked){
        start=now;Log("PLAY owner="+local.OwnerClientId+" phase="+phase);
      }
      if(start>=0)t=now-start;
      if(t>=5.4f+id*.3f)Capture("hold");
      if(t>=7.4f+id*.35f)Capture("aim");
      if(t>=11.4f+id*.25f)Capture("prop");
      if(now-lastSample>(scenario=="soak"&&t>30?5f:.24f)){
        lastSample=now;
        foreach(var pl in c.Players)if(pl!=null&&(id==0||pl==local)) Sample(pl);
      }
      if(id==1&&t>=4&&shootFrame<0){shootFrame=Time.frameCount+1;Log("INPUT Fire");}
      if(t>=6&&aimFrame<0){aimFrame=Time.frameCount+1;Log("INPUT Aim");}
      if(id==3&&t>=9&&step==1){step=3;local.GetComponent<WeaponManager>().RequestEquipWeaponServerRpc(1);Log("INPUT Slot2");}
      if(id==3&&t>=12&&step==3){step=4;local.GetComponent<WeaponManager>().RequestEquipWeaponServerRpc(0);Log("INPUT Slot1");}
      if(id==2&&t>=10&&step==1){step=3;local.GetComponent<SurvivalInventory>().CycleThrowable();Log("INPUT Cycle");}
      if(id==2&&t>=11&&step==3){step=4;var inv=local.GetComponent<SurvivalInventory>();typeof(SurvivalInventory).GetMethod("SetGrenadeAim",B).Invoke(inv,new object[]{true});Log("INPUT Hold "+inv.SelectedThrowable.Value);}
      if(id==2&&t>=12&&step==4){step=5;local.GetComponent<SurvivalInventory>().RequestThrow(local.transform.forward);Log("INPUT Release");}
      if(id==2&&t>=14&&step==5){step=6;var inv=local.GetComponent<SurvivalInventory>();typeof(SurvivalInventory).GetMethod("SetGrenadeAim",B).Invoke(inv,new object[]{true});Log("INPUT HoldAgain "+inv.SelectedThrowable.Value);}
      if(id==2&&t>=15&&step==6){step=7;local.GetComponent<SurvivalInventory>().RequestThrow(local.transform.forward);Log("INPUT ReleaseAgain");}
      float end=sessionDuration+(id==0?24f:(id==1?19f:32f));
      if(t>end&&exitStep==0){exitStep=1;typeof(InGameMenuUI).GetMethod("TogglePauseMenu",B).Invoke(InGameMenuUI.Instance,null);}
      if(t>end+.5f&&exitStep==1){exitStep=2;InGameMenuUI.Instance.OpenLeaveConfirm();}
      if(t>end+1&&exitStep==2){exitStep=3;exitAt=now;leave=true;Log("LEAVE");InGameMenuUI.Instance.LeaveMatch();}
    }
    if(g.State==SessionState.Offline&&step>0 && scene=="MainMenu"&&job==null){if(exitAt<0)exitAt=now;if(now-exitAt>3){Log("END menu lock="+Cursor.lockState+" visible="+Cursor.visible);Application.Quit();}}
  }
  static void Sample(PlayerHealth p){
    var m=p.GetComponent<PlayerMovement>();var w=p.GetComponent<WeaponManager>();var a=m.CharacterAnimation;
    var pos=p.transform.position;var k=p.OwnerClientId;string states="";string details="";
    if(a!=null&&a.isActiveAndEnabled&&a.runtimeAnimatorController!=null){
      details=" ctl="+a.runtimeAnimatorController.name+" equipT="+a.GetFloat("EquipNormalizedTime").ToString("F3")+" aBool="+(w.CurrentWeaponIndex==0 && a.GetBool("Aiming"))+" aimWeight="+a.GetLayerWeight(1).ToString("F2");
      for(int j=0;j<a.layerCount;j++){
        var s=a.GetCurrentAnimatorStateInfo(j);
        string name=s.shortNameHash.ToString();
        foreach(var label in new[]{"Warden Equip","Warden Hold","Warden Aim","Warden Fire","Warden Reload","Vandal Equip","Vandal Hold","Vandal Aim","Vandal Fire","Vandal Reload"})if(s.shortNameHash==Animator.StringToHash(label))name=label.Replace("Vandal ","");
        if(j<2||!char.IsDigit(name[0])&&name[0]!='-')states+=j+":"+name+"@"+s.normalizedTime.ToString("F2")+",";
      }
    }
    var fire=p.GetComponent<WeaponFireHandler>();
    Log($"S t={t:F2} k={k} ready={p.IsInputReady} x={pos.x:F3} z={pos.z:F3} clock={NetworkManager.Singleton.ServerTime.Tick} tick={m.CurrentSimulationTick} latest={Val(newest,k)} next={Read(m.Commands,"nextServerTick")} ack={Read(m.Commands,"lastProcessedCommandSequence")} sent={Read(m.OwnerInput,"localCommandSequence")} confirmed={confirmed} repeat={Read(m.Commands,"repeatedInputTicks")} rx={Val(counts,k)} late={Val(late,k)} early={Val(early,k)} snap={corrections} yInput={m.MoveInput.y:F1} aim={Read(m.Motor,"aimHeld")} pending={Read(w.ThirdPerson,"thirdPersonEquipCompletionPending")} anim={states} ammo={(id==0&&fire!=null?fire.ServerMagazineAmmo:0)}{details} epoch={Read(m,"transferSerial")} netOffset={Read(m.Prediction,"tickOffset")} ctrl={w.ActivePrimaryWeaponId}");
  }
}

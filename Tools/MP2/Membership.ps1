# Exercise the embedded MPS membership branch without a Unity scene.
$ErrorActionPreference='Stop'
$src=Get-Content "$PSScriptRoot/../../Packages/com.unity.services.multiplayer/Runtime/Multiplayer/Modules/Network/NetworkModule.cs" -Raw
$begin=$src.IndexOf('async void OnSessionChanged()')
$end=$src.IndexOf('async void OnSessionHostChanged',$begin)
$callback=$src.Substring($begin,$end-$begin).Replace('async void OnSessionChanged()', 'public async Task OnSessionChanged()')
$guard=if($src.Contains('bool m_CheckingMembership;')){'bool m_CheckingMembership;'}else{''}
Add-Type -TypeDefinition @"
using System;
using System.Threading.Tasks;
public enum NetworkState {Started, Stopped, Stopping}
public enum SessionState {Connected, Disconnected, Deleted}
public class SessionException:Exception{}
class Logger{public static void LogCallVerbose(string s){}}
public class Membership {
 string k_EnclosingTypeName="";
 public NetworkState State=NetworkState.Started;
 public Membership m_Session=>this;
 public bool IsMember,IsServer,IsHost;
 public int stops,refreshes;
 public TaskCompletionSource<bool> reply=new();
 public async Task RefreshAsync(){refreshes++;IsMember=await reply.Task;}
 Task ResetAsync(){stops++;State=NetworkState.Stopped;return Task.CompletedTask;}
 Task ValidateNetworkPropertyAsync()=>Task.CompletedTask;
 $guard
 $callback
 public static string Run(int scenario){
   var obj=new Membership {IsMember=scenario==0,IsServer=scenario==4};
   var first=obj.OnSessionChanged();
   var second=obj.OnSessionChanged();
   if(scenario==3)obj.State=NetworkState.Stopped;
   if(scenario==5)obj.reply.SetException(new SessionException());
   else obj.reply.SetResult(scenario==1);
   Task.WaitAll(first,second);
   int expected=scenario==2||scenario==5?1:0;
   int refresh=scenario==0||scenario==4?0:1;
   bool ok=obj.stops==expected && obj.refreshes==refresh;
   return (ok?"PASS":"FAIL")+" case="+scenario+" checks="+obj.refreshes+" resets="+obj.stops;
 }
}
"@
$results=0..5|ForEach-Object {[Membership]::Run($_)}
$results
if($results -match 'FAIL'){exit 1}

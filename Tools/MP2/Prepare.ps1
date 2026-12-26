param([ValidatePattern("^[a-z0-9]{1,16}$")][string]$Batch="base",[Parameter(Mandatory=$true)][string]$Build,[Parameter(Mandatory=$true)][ValidatePattern('^[A-Fa-f0-9]{64}$')][string]$Hash)
$ErrorActionPreference='Stop'
$b=(Resolve-Path -LiteralPath $Build).ProviderPath
$qa=$PSScriptRoot
$root=Join-Path $env:TEMP 'OP-MP2-Internet-qa'
$d="$root/OutbreakProtocol_Data"
$m="$d/Managed"
if($Batch -ne 'base'){$root="$root-$Batch";$d="$root/OutbreakProtocol_Data";$m="$d/Managed"}
if((Get-FileHash "$b/OutbreakProtocol_Data/Managed/FPS.dll").Hash -ne $Hash){throw "Sai bản build"}
if(Test-Path $root){throw "QA folder already exists. Archive logs and remove only the previous QA copy first."}
New-Item -ItemType Directory -Path $root | Out-Null
Copy-Item "$b/*" -Destination $root -Recurse
$Hash | Set-Content "$root/source.sha256"
$refs=@("mscorlib","netstandard","System","System.Core","System.Runtime","Unity.Netcode.Runtime","Unity.Networking.Transport","Unity.Collections","UnityEngine","UnityEngine.CoreModule","UnityEngine.ImageConversionModule","UnityEngine.UIModule","UnityEngine.AnimationModule","UnityEngine.PhysicsModule","Unity.Services.Multiplayer","FPS")|ForEach-Object {"/reference:$b/OutbreakProtocol_Data/Managed/$_.dll"}
$roslyn=Get-ChildItem 'C:/Program Files/dotnet/sdk/*/Roslyn/bincore/csc.dll'|Sort-Object FullName -Descending|Select-Object -First 1 -ExpandProperty FullName
& dotnet $roslyn /nologo /target:library /nostdlib /langversion:latest /optimize+ "/out:$m/RelayProbe.dll" $refs "$qa/Probe.cs"
if ($LASTEXITCODE){throw 'Compile error'}
Add-Type -Path (Get-Item Library/PackageCache/com.unity.nuget.mono-cecil*/Mono.Cecil.dll).FullName
$src="$b/OutbreakProtocol_Data/Managed"
$probe=[Mono.Cecil.ModuleDefinition]::ReadModule("$m/RelayProbe.dll")
$resolver=[Mono.Cecil.DefaultAssemblyResolver]::new()
$resolver.AddSearchDirectory($src)
$rp=[Mono.Cecil.ReaderParameters]::new()
$rp.AssemblyResolver=$resolver
$fps=[Mono.Cecil.ModuleDefinition]::ReadModule("$src/FPS.dll",$rp)
$ngo=[Mono.Cecil.ModuleDefinition]::ReadModule("$src/Unity.Netcode.Runtime.dll",$rp)
$op=[Mono.Cecil.Cil.OpCodes]
function Get-MethodByName($module,$tn,$mn){
  $methods=@(($module.Types|Where-Object Name -eq $tn).Methods|Where-Object Name -eq $mn)
  if($methods.Count -ne 1){throw "$tn.$mn matches $($methods.Count)"}
  return $methods[0]
}
function Get-ProbeCall($module,$name){return $module.ImportReference((Get-MethodByName $probe RelayProbe $name))}
function Add-ProbeEntry($type,$fn,$call,$n=0,$replace=$false,$edge=$false) {
 $method=Get-MethodByName $fps $type $fn
 $il=$method.Body.GetILProcessor()
 $at=$method.Body.Instructions[0]
 if($n -ge 1){$il.InsertBefore($at,$il.Create($op::Ldarg_0))}
 if($n -ge 2 -or $n -eq -1){$il.InsertBefore($at,$il.Create($op::Ldarg_1))}
 if($edge){$il.InsertBefore($at,$il.Create($op::Ldstr,[string]$fn))}
 $il.InsertBefore($at,$il.Create($op::Call,(Get-ProbeCall $fps $call)))
 if($replace){$il.InsertBefore($at,$il.Create($op::Ret))}
}
Add-ProbeEntry NetworkGameManager Awake Boot
Add-ProbeEntry NetworkGameManager LateUpdate Tick
Add-ProbeEntry OwnerPrediction Reconcile Snapshot -1
Add-ProbeEntry MovementMotor ApplyAuthoritativeState Correction -1
Add-ProbeEntry PlayerMovement SendInputServerRpc Received 2
Add-ProbeEntry PlayerHealth RelocateCampaign Edge 1 $false $true
Add-ProbeEntry PlayerHealth OnInputReadyChanged Edge 1 $false $true
foreach($fn in 'OnNetworkSpawn','HandleCombatAvailabilityChanged'){
 Add-ProbeEntry WeaponManager $fn Watch 1 $false $true
}
Add-ProbeEntry PrimaryWeaponSelector ApplyPrimaryWeapon WatchHelper 1 $false $true
foreach($fn in 'ResetThirdPersonActionState','TriggerAnimation'){
 Add-ProbeEntry ThirdPersonWeaponActions $fn WatchHelper 1 $false $true
}
Add-ProbeEntry PlayerVisibilityController RefreshWeaponVisibility Watch 1 $false $true
Add-ProbeEntry WeaponFireHandler OnNetworkSpawn Watch 1 $false $true
foreach($pair in 'GetMove Move','GetFireInput Fire','GetFireInputDown FireDown','GetAimInput Aim','GetAimInputDown AimDown'){
 $p=$pair.Split(' ');Add-ProbeEntry InputManager $p[0] $p[1] 0 $true
}
$sm=($fps.Types|Where-Object Name -eq SessionStarter).NestedTypes|Where-Object Name -like '<StartHostGameAsync>*'
$method=$sm.Methods|Where-Object Name -eq 'MoveNext'
$il=$method.Body.GetILProcessor()
$newOpt= $method.Body.Instructions |Where-Object {$_.OpCode -eq $op::Newobj -and $_.Operand.DeclaringType.Name -eq 'SessionOptions'}
if(!$newOpt){throw 'SessionOptions'}
$at=$newOpt.Next
$il.InsertBefore($at,$il.Create($op::Dup))
$il.InsertBefore($at,$il.Create($op::Call,(Get-ProbeCall $fps Private)))
$method=Get-MethodByName $ngo UnityTransport GetDefaultNetworkSettings
$il=$method.Body.GetILProcessor()
$at=$method.Body.Instructions[-1]
if($at.OpCode -ne $op::Ret){throw 'UTP'}
$il.InsertBefore($at,$il.Create($op::Call,(Get-ProbeCall $ngo Shape)))
Add-ProbeEntry WeaponStatePublisher PublishFireResult FireResult 2
$method=Get-MethodByName $fps LagCompensationManager TryResolveRewindTime
$il=$method.Body.GetILProcessor()
$at=$method.Body.Instructions[0]
$il.InsertBefore($at,$il.Create($op::Ldarg_1))
$il.InsertBefore($at,$il.Create($op::Ldarg_2))
$il.InsertBefore($at,$il.Create($op::Call,(Get-ProbeCall $fps ActionTime)))
$nv=Get-MethodByName $ngo NetworkVariableBase MarkNetworkBehaviourDirty
$il=$nv.Body.GetILProcessor()
$at=$nv.Body.Instructions|Where-Object {$_.OpCode -eq $op::Ldstr -and $_.Operand -like "NetworkVariable is written to, but*"}
if(!$at){throw "warning instruction was stripped"}
$il.InsertAfter($at,$il.Create($op::Call,(Get-ProbeCall $ngo Warning)))
$il.InsertAfter($at,$il.Create($op::Ldarg_0))
foreach($t in $fps.Types){foreach($fn in $t.Methods){if(!$fn.HasBody){continue}
$il=$fn.Body.GetILProcessor()
foreach($ins in @($fn.Body.Instructions|Where-Object {$_.OpCode -eq $op::Call -and $_.Operand.Name -eq "set_lockState" -and $_.Operand.DeclaringType.Name -eq "Cursor"})){
 $il.InsertBefore($ins,$il.Create($op::Dup))
 $il.InsertBefore($ins,$il.Create($op::Call,(Get-ProbeCall $fps Lock)))
}
}}
$mp=[Mono.Cecil.ModuleDefinition]::ReadModule("$src/Unity.Services.Multiplayer.dll",$rp)
foreach($pair in 'GameObjectsNetcodeNetworkHandler StartAsync','GameObjectsNetcodeNetworkHandler StopAsync','SessionHandler RefreshAsync'){
 $type,$fn=$pair.Split(' ')
 $method=Get-MethodByName $mp $type $fn
 $il=$method.Body.GetILProcessor()
 $at=$method.Body.Instructions[0]
 $il.InsertBefore($at,$il.Create($op::Ldstr,[string]$fn))
 $il.InsertBefore($at,$il.Create($op::Call,(Get-ProbeCall $mp NetworkEvent)))
}
$mp.Write("$m/Unity.Services.Multiplayer.dll")
$mp.Dispose()
$fps.Write("$m/FPS.dll")
$ngo.Write("$m/Unity.Netcode.Runtime.dll")
$probe.Dispose();$fps.Dispose();$ngo.Dispose()
"Compiled QA copy"

foreach($i in 0..3){
 $dest="$root/p$i"
 if(!(Test-Path "$dest/OutbreakProtocol.exe")){
  New-Item -ItemType Directory -Path $dest -Force|Out-Null
  Copy-Item "$root/OutbreakProtocol.exe","$root/*.dll","$root/MonoBleedingEdge","$root/D3D12" $dest -Recurse
  $data="$dest/OutbreakProtocol_Data"
  New-Item -ItemType Directory -Path $data -Force|Out-Null
  foreach($child in Get-ChildItem $d){
   if($child.Name -in 'globalgamemanagers','app.info'){continue}
   if(!$child.PSIsContainer -and $child.Length -gt 10MB){
    New-Item -ItemType HardLink -Path "$data/$($child.Name)" -Target $child.FullName|Out-Null
   }else{Copy-Item -LiteralPath $child.FullName -Destination $data -Recurse}
  }
 }
 $data="$dest/OutbreakProtocol_Data"
 foreach($lib in 'FPS.dll','Unity.Netcode.Runtime.dll','Unity.Services.Multiplayer.dll','RelayProbe.dll'){Copy-Item -LiteralPath "$m/$lib" -Destination "$data/Managed/$lib" -Force}
 $app="OPRelayTest1213_$i"
 $bytes=[IO.File]::ReadAllBytes("$d/globalgamemanagers")
 $search=[Text.Encoding]::ASCII.GetString($bytes)
 $indexes=[regex]::Matches($search,'Outbreak Protocol')
 if($indexes.Count -ne 2 -or $app.Length -ne 17){throw 'App'}
 foreach($hit in $indexes){[Text.Encoding]::ASCII.GetBytes($app).CopyTo($bytes,$hit.Index)}
 [IO.File]::WriteAllBytes("$data/globalgamemanagers",$bytes)
 [IO.File]::WriteAllText("$data/app.info","HieuDHM`n$app`n")
 "Ready $app"
}

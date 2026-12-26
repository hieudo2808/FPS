# Verify every path that clears prediction also advances the shared generation.
$ErrorActionPreference='Stop'
$runtime="$PSScriptRoot/../../Assets/FPS/Features/Characters/Player/Runtime"
$src=Get-Content "$runtime/PlayerHealth.cs" -Raw
$fail=$false
foreach($pair in 'PlayerRelocation RelocateCampaign','PlayerLife Respawn','PlayerSnapshots ApplyPreparedSnapshotServer'){
    $class,$method=$pair.Split(' ')
    $body=[regex]::Match((Get-Content "$runtime/$class.cs" -Raw),"(?s)void $method\(.*?\n        }").Value
    # ApplyCampaignPose turns the owner's camera, then calls ApplyRespawnPose.
    $pose=[regex]::Match($body,'Apply(Respawn|Campaign)Pose\(')
    $ok=$body.Contains('BeginTransfer()') -and $pose.Success -and $body.IndexOf('BeginTransfer()') -lt $pose.Index
    "$method advances before pose = $ok"
    if(!$ok){$fail=$true}
}
foreach($rpc in 'CampaignTransferClientRpc','BeginReconnectRestoreClientRpc','RespawnClientRpc'){
    $ok=$src -match "void $rpc\([^\)]*uint serial"
    "$rpc carries serial = $ok"
    if(!$ok){$fail=$true}
}
if($fail){exit 1}

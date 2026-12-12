# Verify every path that clears prediction also advances the shared generation.
$ErrorActionPreference='Stop'
$src=Get-Content "$PSScriptRoot/../../Assets/FPS/Features/Characters/Player/Runtime/PlayerHealth.cs" -Raw
$fail=$false
foreach($method in 'RelocateCampaign','Respawn','ApplyPreparedSnapshotServer'){
    $body=[regex]::Match($src,"(?s)void $method\(.*?\n        }").Value
    $ok=$body -match 'BeginTransfer\(\).*' -and $body.IndexOf('BeginTransfer()') -lt $body.IndexOf('ApplyRespawnPose(')
    "$method advances before pose = $ok"
    if(!$ok){$fail=$true}
}
foreach($rpc in 'CampaignTransferClientRpc','BeginReconnectRestoreClientRpc','RespawnClientRpc'){
    $ok=$src -match "void $rpc\([^\)]*uint serial"
    "$rpc carries serial = $ok"
    if(!$ok){$fail=$true}
}
if($fail){exit 1}

# Từ gốc dự án, sau Prepare.ps1. Mỗi lần chạy tạo một phòng riêng qua Unity Relay.
param([ValidatePattern("^[a-z0-9]{1,16}$")][string]$Batch="base",[ValidateSet("standard","vary","rejoin","soak")][string]$Scenario="standard",[switch]$Burst,[Parameter(Mandatory=$true)][ValidatePattern('^[a-z][a-z0-9]+$')][string]$Run,
      [ValidateSet('DTLS','WSS')][string]$Protocol='DTLS',[ValidateSet(0,1)][int]$Mode=1)
$ErrorActionPreference='Stop'
$root=Join-Path $env:TEMP 'OP-MP2-Internet-qa'
if($Batch -ne 'base'){$root="$root-$Batch"}
if((Test-Path "$root/$Run") -or (Test-Path "$PSScriptRoot/../../Reports/MP2/Internet/$Run")){throw "Dùng tên lượt mới"}
if(Get-Process OutbreakProtocol -ErrorAction SilentlyContinue){throw "Đã có game đang chạy"}
try {
  foreach ($id in 0..3) {
    & "$PSScriptRoot/Launch.ps1" -Batch $Batch -Run $Run -Scenario $Scenario -Burst:$Burst -Index $id -Mode $Mode -Protocol $Protocol
    if ($id -eq 0) {Start-Sleep -Seconds 1} else {Start-Sleep -Milliseconds 480}
  }
  $ids=0..3|ForEach-Object {[int](Get-Content "$root/$Run/p$_.pid")}
  $timeout=if($Scenario -eq 'soak'){2080}elseif($Scenario -eq 'rejoin'){360}else{260}
  Get-Process -Id $ids|Wait-Process -Timeout $timeout
  $env:MP2_QA_ROOT=$root
  python "$PSScriptRoot/Collect.py" $Run
  if($LASTEXITCODE){throw 'Lỗi tổng hợp'}
  $runDir="$PSScriptRoot/../../Reports/MP2/Internet/$Run"
  @{scenario=$Scenario;burst=$Burst.IsPresent;protocol=$Protocol;mode=$Mode} | ConvertTo-Json | Set-Content -LiteralPath "$runDir/run.json" -Encoding utf8
  foreach ($id in 0..3) {
    $log=Get-Content "$root/$Run/p$id.log"
    if(!($log -match 'PLAY owner=') -or !($log -match 'END menu') -or ($log -match '\[MP1\] PROBE')){throw "Lượt chưa hoàn tất, xem p$id.log"}
  }
  python "$PSScriptRoot/Verify.py" "$PSScriptRoot/../../Reports/MP2/Internet/$Run" $Protocol
  if($LASTEXITCODE){throw "QA acceptance failed"}
} finally {
  if(Test-Path "$root/$Run"){New-Item -ItemType File -Path "$root/$Run/stop" -Force|Out-Null}
}

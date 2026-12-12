param([ValidatePattern("^[a-z0-9]{1,16}$")][string]$Batch="base",[ValidateSet("standard","vary","rejoin","soak")][string]$Scenario="standard",[switch]$Burst,[Parameter(Mandatory=$true)][ValidatePattern('^[a-z0-9]+$')][string]$Run,[int]$Index=0,[int]$Mode=1,[int]$Count=4,[ValidateSet("DTLS","WSS")][string]$Protocol="DTLS")
$ErrorActionPreference='Stop'
$root=Join-Path $env:TEMP 'OP-MP2-Internet-qa'
if($Batch -ne 'base'){$root="$root-$Batch"}
$dest="$root/p$Index"
$dir="$root/$Run"
if($Index -lt 0 -or $Index -gt 3 -or $Count -gt 4 -or $Count -lt 1){throw 'Invalid count'}
if($Index -eq 0){New-Item -ItemType Directory -Path $dir | Out-Null}
if(Test-Path "$dir/p$Index.log"){throw 'Log exists'}
$argsQA="-batchmode -nographics -noaudio -job-worker-count 2 -force-gfx-direct -logFile `"$dir/p$Index.log`" -qaScenario $Scenario -qaBurst $([int]$Burst.IsPresent) -qaDir `"$dir`" -qaId $Index -qaMode $Mode -qaN $Count -qaProtocol $Protocol"
if($env:MP2_UI -eq '1'){$argsQA+=" -qaUi 1"}
if($env:MP2_CAPTURE -eq '1' -and $Index -lt 2){
  $size=if($Index -eq 0){'-screen-width 1920 -screen-height 1080'}else{'-screen-width 3840 -screen-height 2160'}
  $argsQA=$argsQA.Replace('-nographics',"-screen-fullscreen 0 -force-d3d11 $size -qaCapture 1")
}
$proc=Start-Process -FilePath "$dest/OutbreakProtocol.exe" -ArgumentList $argsQA -WorkingDirectory $dest -WindowStyle Hidden -PassThru
"QA p$Index pid=$($proc.Id)"
$proc.Id|Set-Content "$dir/p$Index.pid"

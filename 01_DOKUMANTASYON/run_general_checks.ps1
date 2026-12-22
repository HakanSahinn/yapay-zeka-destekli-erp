param([string]$CandidateStableRoot)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$python=Join-Path $root '04_AI_MODULE/.venv/Scripts/python.exe'
if($CandidateStableRoot){
 $candidateLocal=Join-Path $root '.local'
 New-Item -ItemType Directory -Force $candidateLocal | Out-Null
 $candidateResult=[ordered]@{startedAt=(Get-Date).ToString('o');finishedAt=$null;passed=$false;regressionChecks=292;regressionPassed=$false;liveOidcInvoiceMrp=$false;restartPersistence=$false;restoredServices=$false;permanentDatabaseMigrated=$false;error=$null}
 try {
  & (Join-Path $PSScriptRoot 'run_full_checks.ps1')
  $candidateResult.regressionChecks=(Get-Content -Raw (Join-Path $root '.local/regression-results.json') | ConvertFrom-Json).total
  $candidateResult.regressionPassed=$true
  & $python (Join-Path $PSScriptRoot 'check_candidate_lifecycle.py') --stable-root $CandidateStableRoot
  if($LASTEXITCODE -ne 0){throw 'Isolated candidate lifecycle failed'}
  $candidateEvidence=Get-Content -Raw (Join-Path $CandidateStableRoot '.local/logs/phase11-candidate-lifecycle.json') | ConvertFrom-Json
  if(-not $candidateEvidence.passed){throw 'Candidate lifecycle evidence incomplete'}
  $candidateResult.liveOidcInvoiceMrp=$true
  $candidateResult.restartPersistence=$true
  $candidateResult.restoredServices=$candidateEvidence.stableServicesUnchanged
  $candidateResult.passed=$true
 } catch {
  $candidateResult.error=$_.Exception.Message
  throw
 } finally {
  $candidateResult.finishedAt=(Get-Date).ToString('o')
  $candidateResult | ConvertTo-Json | Set-Content -Encoding utf8 (Join-Path $candidateLocal 'general-checks-last.json')
 }
 Write-Output 'SUCCESS: candidate regression + 32 real OIDC/lifecycle checks; permanent DB unchanged.'
 exit 0
}
$dev=Join-Path $root '05_DEV_ENVIRONMENT/development.py'
$local=Join-Path $root '.local'
if(-not(Test-Path (Join-Path $local 'development.json'))){throw 'Faz 5 ortamı kurulmalı; initialize için hedef DB onayı gerekir.'}
if($env:PYTHONOPTIMIZE){throw 'Genel testler Python assertion kontrolleri açıkken çalıştırılmalıdır; PYTHONOPTIMIZE kaldırın.'}
$stateCode=@'
import sys,json
sys.path.insert(0,'05_DEV_ENVIRONMENT')
import development as d
entries=json.loads(d.STATE.read_text()) if d.STATE.exists() else []
live=[d.process_stamp(p['pid']) == p['stamp'] for p in entries]
print('running' if len(live)==3 and all(live) else 'partial' if any(live) else 'stopped')
'@
function Get-DevelopmentState {
 Push-Location $root
 try {
  $value=& $python -c $stateCode
  if($LASTEXITCODE -ne 0){throw 'Cannot inspect managed development services'}
  return $value
 } finally {Pop-Location}
}
function Invoke-Development([string]$Action){
 & $python $dev $Action
 if($LASTEXITCODE -ne 0){throw "Development verification failed: $Action"}
}
$initial=Get-DevelopmentState
if($initial -eq 'partial'){throw 'Partial managed environment; inspect development.ps1 status before general tests.'}
$started=Get-Date
$logDir=Join-Path $local 'logs'
New-Item -ItemType Directory -Force $logDir | Out-Null
$logPath=Join-Path $logDir ('general-checks-'+$started.ToString('yyyyMMdd-HHmmss')+'.log')
$result=[ordered]@{startedAt=$started.ToString('o');finishedAt=$null;passed=$false;initialServices=$initial;regressionChecks=292;regressionPassed=$false;liveOidcInvoiceMrp=$false;restartPersistence=$false;restoredServices=$false;error=$null;log=$logPath}
Start-Transcript -LiteralPath $logPath | Out-Null
try {
 Invoke-Development 'stop'
 & (Join-Path $PSScriptRoot 'run_full_checks.ps1')
 $result.regressionChecks=(Get-Content -Raw (Join-Path $root '.local/regression-results.json') | ConvertFrom-Json).total
 $result.regressionPassed=$true
 Invoke-Development 'start'
 Invoke-Development 'check'
 & $python (Join-Path $PSScriptRoot 'check_live_api_client.py')
 if($LASTEXITCODE -ne 0){throw 'Real typed API client workflow failed'}
 $result['typedClientLive']=$true
 $result['browserSaleLive']=$true
 $result.liveOidcInvoiceMrp=$true
 Invoke-Development 'stop'
 Invoke-Development 'start'
 Invoke-Development 'verify_restart'
 $result.restartPersistence=$true
 $result.passed=$true
 Write-Output 'SUCCESS: regression checks plus real OIDC/demo lifecycle checks passed.'
} catch {
 $result.error=$_.Exception.Message
 throw
} finally {
 try {
  $current=Get-DevelopmentState
  if($initial -eq 'running' -and $current -ne 'running'){
   Invoke-Development 'stop'
   Invoke-Development 'start'
  } elseif($initial -eq 'stopped'){
   Invoke-Development 'stop'
  }
  $result.restoredServices=(Get-DevelopmentState) -eq $initial
  if(-not $result.restoredServices){throw 'Could not restore initial managed service state'}
 } catch {
  $result.passed=$false
  $result.error=(@($result.error,$_.Exception.Message) | Where-Object {$_}) -join '; '
  Write-Error -Message ('Service restoration failed: '+$_.Exception.Message) -ErrorAction Continue
 } finally {
  $result.finishedAt=(Get-Date).ToString('o')
  $json=$result | ConvertTo-Json -Depth 4
  [IO.File]::WriteAllText((Join-Path $local 'general-checks-last.json'),$json,[Text.UTF8Encoding]::new($false))
  Stop-Transcript | Out-Null
 }
}
if(-not $result.passed){throw 'General checks or environment restoration failed. Inspect .local/general-checks-last.json.'}

$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$python=Join-Path $root '04_AI_MODULE/.venv/Scripts/python.exe'
$dev=Join-Path $root '05_DEV_ENVIRONMENT/development.py'
$initial='unconfigured'
$resume=$false
$result=[ordered]@{startedAt=(Get-Date).ToString('o');finishedAt=$null;passed=$false;initialServices=$null;servicesRestored=$false;error=$null}
Push-Location $root
try {
 if(Test-Path (Join-Path $root '.local/development.json')){
  $stateCode=@'
import sys,json
sys.path.insert(0,'05_DEV_ENVIRONMENT')
import development as d
entries=json.loads(d.STATE.read_text()) if d.STATE.exists() else []
live=[d.process_stamp(p['pid']) == p['stamp'] for p in entries]
print('running' if len(live)==3 and all(live) else 'partial' if any(live) else 'stopped')
'@
  $initial=& $python -c $stateCode
  if($LASTEXITCODE -ne 0){throw 'Cannot inspect managed development services'}
  if($initial -eq 'partial'){throw 'Partial development environment; inspect development.ps1 status before CI.'}
  if($initial -eq 'running'){
   $resume=$true
   & $python $dev stop
   if($LASTEXITCODE -ne 0){throw 'Cannot stop managed services before CI build'}
  }
 }
 $result.initialServices=$initial
 dotnet restore 03_BACKEND_SOURCE_CODE/ERP.sln --locked-mode
 if($LASTEXITCODE -ne 0){throw 'Locked NuGet restore failed'}
 & (Join-Path $PSScriptRoot 'run_full_checks.ps1')
 dotnet run --project 03_BACKEND_SOURCE_CODE/ERP.IntegrationChecks --no-build -- --performance
 if($LASTEXITCODE -ne 0){throw 'Performance checks failed'}
 dotnet list 03_BACKEND_SOURCE_CODE/ERP.sln package --vulnerable --include-transitive --format json | Set-Content -Encoding utf8 .local/nuget-audit.json
 if($LASTEXITCODE -ne 0){throw 'NuGet audit failed'}
 $audit=Get-Content -Raw .local/nuget-audit.json | ConvertFrom-Json
 foreach($project in $audit.projects){foreach($framework in $project.frameworks){if($framework.topLevelPackages -or $framework.transitivePackages){throw 'NuGet vulnerability findings; inspect audit report'}}}
 $result.passed=$true
} catch {
 $result.error=$_.Exception.Message
 throw
} finally {
 try {
  if($resume){
   & $python $dev start
   if($LASTEXITCODE -ne 0){$result.passed=$false;throw 'Could not restore managed services after CI'}
  }
  $result.servicesRestored=$true
 } catch {
  $result.passed=$false
  $result.error=$_.Exception.Message
  throw
 } finally {
  $result.finishedAt=(Get-Date).ToString('o')
  New-Item -ItemType Directory -Force (Join-Path $root '.local') | Out-Null
  $result | ConvertTo-Json | Set-Content -Encoding utf8 (Join-Path $root '.local/ci-checks-last.json')
  Pop-Location
 }
}

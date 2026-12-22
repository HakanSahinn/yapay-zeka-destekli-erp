param([Parameter(Mandatory=$true)][ValidateSet('initialize','refresh_demo','start','stop','check','verify_restart','status')][string]$Action)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$python=Join-Path $root '04_AI_MODULE/.venv/Scripts/python.exe'
if(-not(Test-Path -LiteralPath $python)){throw 'Create the documented Python virtual environment first.'}
if($Action -eq 'start'){
 Push-Location (Join-Path $root '06_FRONTEND')
 try {npm run build;if($LASTEXITCODE -ne 0){throw 'Frontend build failed'}} finally {Pop-Location}
 Push-Location (Join-Path $root '03_BACKEND_SOURCE_CODE')
 try {dotnet build ERP.sln;if($LASTEXITCODE -ne 0){throw 'Build failed'}} finally {Pop-Location}
}
& $python (Join-Path $PSScriptRoot 'development.py') $Action
if($LASTEXITCODE -ne 0){throw "Development action failed: $Action"}

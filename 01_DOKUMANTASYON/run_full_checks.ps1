$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$backend=Join-Path $root '03_BACKEND_SOURCE_CODE'
$ai=Join-Path $root '04_AI_MODULE'
$frontend=Join-Path $root '06_FRONTEND'
$python=Join-Path $ai '.venv\Scripts\python.exe'
New-Item -ItemType Directory -Force (Join-Path $root '.local') | Out-Null
$frontendReport=Join-Path $root '.local/frontend-results.json'
& $python (Join-Path $PSScriptRoot 'generate_openapi.py') --check
if($LASTEXITCODE -ne 0){throw 'OpenAPI file does not match its generator'}
& $python (Join-Path $PSScriptRoot 'generate_api_client.py') --check
if($LASTEXITCODE -ne 0){throw 'Generated TypeScript API client does not match OpenAPI'}
Push-Location $frontend
try {
 npm run build
 if($LASTEXITCODE -ne 0){throw 'Frontend typecheck/build failed'}
 npm test -- --reporter=default --reporter=json --outputFile $frontendReport
 if($LASTEXITCODE -ne 0){throw 'Frontend regression failed'}
 $frontendResult=Get-Content -Raw (Join-Path $root '.local/frontend-results.json') | ConvertFrom-Json
 if(-not $frontendResult.success -or $frontendResult.numFailedTests -ne 0){throw 'Frontend evidence reports failed tests'}
 $frontendCount=$frontendResult.numPassedTests
} finally {Pop-Location}
$python=Join-Path $ai '.venv\Scripts\python.exe'
$databaseName='ERP_Phase3_Test_'+[Guid]::NewGuid().ToString('N')
if($databaseName -notmatch '\AERP_Phase3_Test_[a-f0-9]{32}\z'){throw 'Unsafe test database name'}
$oldEf=$env:ERP_CONNECTION_STRING
$oldTest=$env:ERP_AI_TEST_CONNECTION_STRING
$createdThisRun=$false
try {
 Push-Location $backend
 try {
  dotnet build ERP.sln
  if($LASTEXITCODE -ne 0){throw 'Build failed'}
  dotnet ef migrations has-pending-model-changes --project ERP.DataAccess --no-build
  if($LASTEXITCODE -ne 0){throw 'Unexpected model drift'}
  dotnet ef migrations script --project ERP.DataAccess --no-build --idempotent --output (Join-Path $root '02_VERITABANI\Database_Design_and_Scripts.sql')
  if($LASTEXITCODE -ne 0){throw 'SQL generation failed'}
  $sqlFile=Join-Path $root '02_VERITABANI\Database_Design_and_Scripts.sql'
  $sqlHeader=@'
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET ARITHABORT ON;
SET NUMERIC_ROUNDABORT OFF;
GO

'@
  [IO.File]::WriteAllText($sqlFile,$sqlHeader+[Environment]::NewLine+[IO.File]::ReadAllText($sqlFile),[Text.UTF8Encoding]::new($false))
  dotnet run --project ERP.IntegrationChecks --no-build | Tee-Object -Variable backendCheckOutput
  if($LASTEXITCODE -ne 0){throw 'Ledger/auth regression checks failed'}
  $backendCount=@($backendCheckOutput | Where-Object {$_ -match '^PASS(?: Phase[0-9]+)?:'}).Count
 } finally {Pop-Location}
 Push-Location $ai
 try {
  & $python -m pip check
  if($LASTEXITCODE -ne 0){throw 'Dependency check failed'}
  & $python -m unittest discover -s tests -v
  if($LASTEXITCODE -ne 0){throw 'Python checks failed'}
  $pythonUnitCount=[int](& $python -c "import unittest;print(unittest.defaultTestLoader.discover('tests').countTestCases())")
  & $python evaluation_checks.py
  if($LASTEXITCODE -ne 0){throw 'Rolling evaluation checks failed'}
 } finally {Pop-Location}
 sqlcmd -S '(localdb)\MSSQLLocalDB' -E -d master -b -Q "CREATE DATABASE [$databaseName]"
 if($LASTEXITCODE -ne 0){throw 'Test DB creation failed'}
 $createdThisRun=$true
 $sqlFile=Join-Path $root '02_VERITABANI\Database_Design_and_Scripts.sql'
 foreach($pass in 1..2){sqlcmd -S '(localdb)\MSSQLLocalDB' -E -d $databaseName -b -i $sqlFile;if($LASTEXITCODE -ne 0){throw 'Delivered SQL script failed'}}
 $env:ERP_CONNECTION_STRING="Server=(localdb)\MSSQLLocalDB;Database=$databaseName;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True"
 $env:ERP_AI_TEST_CONNECTION_STRING="Driver={ODBC Driver 18 for SQL Server};Server=(localdb)\MSSQLLocalDB;Database=$databaseName;Trusted_Connection=yes;Encrypt=yes;TrustServerCertificate=yes"
 Push-Location $ai
 try {
  & $python integration_checks.py
  if($LASTEXITCODE -ne 0){throw 'Python SQL/API regression checks failed'}
  $pythonSqlCount=@(Select-String -Path integration_checks.py -Pattern '^\s+def test_').Count
 } finally {Pop-Location}
 & $python (Join-Path $ai 'e2e_runner.py') | Tee-Object -Variable mrpCheckOutput
 if($LASTEXITCODE -ne 0){throw 'Full end-to-end checks failed'}
 $sample=Join-Path $root '02_VERITABANI\Sample_Data.sql'
 foreach($pass in 1..2){
  sqlcmd -S '(localdb)\MSSQLLocalDB' -E -d $databaseName -b -f 65001 -i $sample
  if($LASTEXITCODE -ne 0){throw 'Sample data SQL failed'}
 }
 sqlcmd -S '(localdb)\MSSQLLocalDB' -E -d $databaseName -b -Q "DECLARE @t uniqueidentifier='0f0e0d0c-0b0a-4908-8706-050403020100'; IF (SELECT COUNT(*) FROM Products WHERE TenantId=@t)<>2 OR (SELECT COUNT(*) FROM PaymentAllocations WHERE TenantId=@t AND Amount=4000)<>1 THROW 50001,'Invalid sample data',1;"
 if($LASTEXITCODE -ne 0){throw 'Sample data validation failed'}
 Write-Output 'PASS: repeatable SQL sample installation in isolated database'
 $mrpCount=@($mrpCheckOutput | Where-Object {$_ -match '^PASS'}).Count
 if($mrpCount -eq 0 -or $pythonUnitCount -eq 0 -or $pythonSqlCount -eq 0){throw 'A check group reported no results'}
 $counts=[ordered]@{backendChecks=$backendCount;frontendChecks=$frontendCount;pythonUnitChecks=$pythonUnitCount;pythonSqlChecks=$pythonSqlCount;mrpChecks=$mrpCount;total=$backendCount+$frontendCount+$pythonUnitCount+$pythonSqlCount+$mrpCount;passed=$true;at=(Get-Date).ToString('o')}
 New-Item -ItemType Directory -Force (Join-Path $root '.local') | Out-Null
 $counts | ConvertTo-Json | Set-Content -Encoding utf8 (Join-Path $root '.local/regression-results.json')
 Write-Output ("SUCCESS: full regression validation completed ({0} checks plus synthetic rolling evaluation)" -f $counts.total)
} finally {
 if($databaseName -notmatch '\AERP_Phase3_Test_[a-f0-9]{32}\z'){throw 'Unsafe cleanup target'}
 $cleanupExit=0
 if($createdThisRun){
  sqlcmd -S '(localdb)\MSSQLLocalDB' -E -d master -b -Q "IF DB_ID(N'$databaseName') IS NOT NULL BEGIN ALTER DATABASE [$databaseName] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [$databaseName]; END"
  $cleanupExit=$LASTEXITCODE
 }
 $env:ERP_CONNECTION_STRING=$oldEf
 $env:ERP_AI_TEST_CONNECTION_STRING=$oldTest
 if($cleanupExit -ne 0){throw "Could not clean up test DB $databaseName"}
 if($createdThisRun){Write-Output "Removed dedicated test database: $databaseName"}
}

$ErrorActionPreference='Stop'
$aiRoot=$PSScriptRoot
$backend=Join-Path (Split-Path $aiRoot -Parent) '03_BACKEND_SOURCE_CODE'
$python=Join-Path $aiRoot '.venv\Scripts\python.exe'
$databaseName='ERP_Phase3_Test_'+[Guid]::NewGuid().ToString('N')
if($databaseName -notmatch '\AERP_Phase3_Test_[a-f0-9]{32}\z'){throw 'Unsafe database name'}
$oldEf=$env:ERP_CONNECTION_STRING
$oldTest=$env:ERP_AI_TEST_CONNECTION_STRING
try {
 $env:ERP_CONNECTION_STRING="Server=(localdb)\MSSQLLocalDB;Database=$databaseName;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True"
 $env:ERP_AI_TEST_CONNECTION_STRING="Driver={ODBC Driver 18 for SQL Server};Server=(localdb)\MSSQLLocalDB;Database=$databaseName;Trusted_Connection=yes;Encrypt=yes;TrustServerCertificate=yes"
 Push-Location $backend
 try {
  dotnet build ERP.sln
  if($LASTEXITCODE -ne 0){throw 'Backend build failed'}
  dotnet ef database update --project ERP.DataAccess --no-build
  if($LASTEXITCODE -ne 0){throw 'Test database migration failed'}
 } finally {Pop-Location}
 Push-Location $aiRoot
 try {
  & $python -m pip check
  if($LASTEXITCODE -ne 0){throw 'Dependency check failed'}
  & $python -m unittest discover -s tests -v
  if($LASTEXITCODE -ne 0){throw 'Unit checks failed'}
  & $python integration_checks.py
  if($LASTEXITCODE -ne 0){throw 'SQL/API checks failed'}
 } finally {Pop-Location}
} finally {
 if($databaseName -notmatch '\AERP_Phase3_Test_[a-f0-9]{32}\z'){throw 'Unsafe cleanup target'}
 $cleanup="IF DB_ID(N'$databaseName') IS NOT NULL BEGIN ALTER DATABASE [$databaseName] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [$databaseName]; END"
 sqlcmd -S '(localdb)\MSSQLLocalDB' -E -d master -b -Q $cleanup
 $cleanupExit=$LASTEXITCODE
 $env:ERP_CONNECTION_STRING=$oldEf
 $env:ERP_AI_TEST_CONNECTION_STRING=$oldTest
 if($cleanupExit -ne 0){throw "Could not clean up dedicated test database $databaseName"}
 Write-Output "Removed dedicated test database: $databaseName"
}

param([string]$ProjectRoot)
$ErrorActionPreference='Stop'
$root=if($ProjectRoot){[IO.Path]::GetFullPath($ProjectRoot)}else{Split-Path $PSScriptRoot -Parent}
$name='RotaERP-Development-Backup'
$python=Join-Path $root '04_AI_MODULE\.venv\Scripts\python.exe'
$operations=Join-Path $root '.local\operations'
$script=Join-Path $operations 'backup_restore.py'
if(-not (Test-Path -LiteralPath (Join-Path $root '.local\development.json'))){throw 'Configure the local development environment first.'}
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot 'backup_restore.py')).Replace('ROOT=Path(__file__).resolve().parents[1]','ROOT=Path(__file__).resolve().parents[2]')
if((Test-Path -LiteralPath $script) -and [IO.File]::ReadAllText($script) -ne $source){throw 'Existing operations script differs; refusing to overwrite.'}
New-Item -ItemType Directory -Force -Path $operations | Out-Null
[IO.File]::WriteAllText($script,$source,[Text.UTF8Encoding]::new($false))
$arguments='"'+$script+'" backup'
$existing=Get-ScheduledTask -TaskName $name -ErrorAction SilentlyContinue
if($existing -and ($existing.Actions.Execute -ne $python -or $existing.Actions.Arguments -ne $arguments)){throw 'Existing task belongs to a different installation; refusing to overwrite.'}
$action=New-ScheduledTaskAction -Execute $python -Argument $arguments -WorkingDirectory $root
$trigger=New-ScheduledTaskTrigger -Daily -At '12:00'
$principal=New-ScheduledTaskPrincipal -UserId ([Security.Principal.WindowsIdentity]::GetCurrent().Name) -LogonType Interactive -RunLevel Limited
$settings=New-ScheduledTaskSettingsSet -StartWhenAvailable -MultipleInstances IgnoreNew -ExecutionTimeLimit (New-TimeSpan -Minutes 10)
Register-ScheduledTask -TaskName $name -Action $action -Trigger $trigger -Principal $principal -Settings $settings -Description 'Local ERP demo COPY_ONLY/CHECKSUM backup; no automatic deletion or permanent restore.' -Force | Select-Object TaskName,State

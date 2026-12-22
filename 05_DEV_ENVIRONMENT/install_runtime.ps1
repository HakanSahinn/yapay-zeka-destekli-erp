$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$local=Join-Path $root '.local'
$downloads=Join-Path $local 'downloads'
$runtime=Join-Path $local 'runtime'
$lock=Get-Content (Join-Path $PSScriptRoot 'runtime-lock.json') -Raw | ConvertFrom-Json
New-Item -ItemType Directory -Force $downloads,$runtime | Out-Null
foreach($name in 'java','keycloak'){
 $package=$lock.$name
 $archive=Join-Path $downloads ($name+'.zip')
 if(-not(Test-Path -LiteralPath $archive)){
  Invoke-WebRequest -Uri $package.url -OutFile $archive
 }
 if((Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash -ne $package.sha256){throw "Checksum mismatch: $name"}
 $installed=if($name -eq 'java'){@(Get-ChildItem -LiteralPath $runtime -Directory -Filter 'jdk-25*').Count -eq 1}else{Test-Path (Join-Path $runtime 'keycloak-26.8.2/bin/kc.bat')}
 if(-not $installed){Expand-Archive -LiteralPath $archive -DestinationPath $runtime}
}
Write-Output 'Pinned portable runtimes ready; system Java and PATH were not changed.'

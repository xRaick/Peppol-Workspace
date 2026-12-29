# Isolated file-copy test: IIS operations below are local test doubles, never real IIS calls.
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$fixture=Join-Path $root ('work/update-copy-check-'+[Guid]::NewGuid().ToString('N'))
$target=Join-Path $fixture 'installed'
$package=Join-Path $fixture 'package'
$payload=Join-Path $package 'Server'
New-Item -ItemType Directory -Path $target,$payload -Force | Out-Null
foreach($name in @('Peppol.Server.dll','web.config','appsettings.json','appsettings.Local.json','appsettings.Custom.json','retained.txt')){[IO.File]::WriteAllText((Join-Path $target $name),'ORIGINAL '+$name)}
foreach($name in @('Peppol.Server.dll','Peppol.Contracts.dll','web.config','appsettings.json','appsettings.Local.json','appsettings.Custom.json')){[IO.File]::WriteAllText((Join-Path $payload $name),'NEW '+$name)}
$global:PeppolCopyTestPoolState='Started'
function Import-Module {param([string]$Name)if($Name -ne 'WebAdministration'){throw 'Unexpected module in copy test.'}}
function Get-Item {param([string]$LiteralPath)if($LiteralPath -ne 'IIS:\AppPools\FixturePool'){throw 'Unexpected IIS path.'};[PSCustomObject]@{Name='FixturePool'}}
function Get-WebAppPoolState {param([string]$Name)if($Name -ne 'FixturePool'){throw 'Unexpected pool.'};[PSCustomObject]@{Value=$global:PeppolCopyTestPoolState}}
function Stop-WebAppPool {param([string]$Name)$global:PeppolCopyTestPoolState='Stopped'}
function Start-WebAppPool {param([string]$Name)$global:PeppolCopyTestPoolState='Started'}
$backup=Join-Path $fixture 'backup'
& (Join-Path $root 'deploy/Update-Server.ps1') -ServerPath $target -AppPool FixturePool -BackupPath $backup -PackageRoot $package
foreach($name in @('web.config','appsettings.json','appsettings.Local.json','appsettings.Custom.json','retained.txt')){if([IO.File]::ReadAllText((Join-Path $target $name)) -ne ('ORIGINAL '+$name)){throw "Configuration was overwritten: $name"}}
if([IO.File]::ReadAllText((Join-Path $target 'Peppol.Server.dll')) -ne 'NEW Peppol.Server.dll'){throw 'Server binary was not updated.'}
if([IO.File]::ReadAllText((Join-Path $backup 'Peppol.Server.dll')) -ne 'ORIGINAL Peppol.Server.dll'){throw 'Backup did not preserve old binaries.'}
if(-not(Test-Path -LiteralPath (Join-Path $target 'Peppol.Contracts.dll'))){throw 'New dependency was not installed.'}
if($global:PeppolCopyTestPoolState -ne 'Started'){throw 'Pool restart was not requested.'}
Write-Output 'PASS: update copy preserves web.config, all appsettings JSON files and existing files; backs up old binaries, deploys new dependencies and requests the pool restart. IIS operations were test doubles.'

# Exercise the 1.2 coordinated updater without invoking real services, IIS or an executable.
$installedWorker=Join-Path $fixture 'installed-worker'
$payloadWorker=Join-Path $package 'Worker'
New-Item -ItemType Directory -Path $installedWorker,$payloadWorker -Force | Out-Null
foreach($folder in @($installedWorker,$payloadWorker)){[IO.File]::WriteAllText((Join-Path $folder 'Peppol.Worker.dll'),'worker');[IO.File]::WriteAllText((Join-Path $folder 'Peppol.Worker.exe'),'mock executable');[IO.File]::WriteAllText((Join-Path $folder 'appsettings.Local.json'),$folder)}
[IO.File]::WriteAllText((Join-Path $payload 'Peppol.Server.exe'),'mock executable')
[IO.File]::WriteAllText((Join-Path $target 'Peppol.Server.exe'),'old mock executable')
$global:PeppolCopyTestServiceState='Running';$global:PeppolMigrationExit=0;$global:PeppolMigrationCalled=$false
function Get-Service {param([string]$Name)[PSCustomObject]@{Name=$Name;Status=$global:PeppolCopyTestServiceState}}
function Get-CimInstance {param([string]$ClassName,[string]$Filter)[PSCustomObject]@{PathName=('"'+(Join-Path $installedWorker 'Peppol.Worker.exe')+'"')}}
function Stop-Service {param([string]$Name)$global:PeppolCopyTestServiceState='Stopped'}
function Start-Service {param([string]$Name)$global:PeppolCopyTestServiceState='Running'}
function Start-Process {param($FilePath,$ArgumentList,$WorkingDirectory,$WindowStyle,[switch]$Wait,[switch]$PassThru,$RedirectStandardOutput,$RedirectStandardError)if($ArgumentList -ne '--migrate'){throw 'Unexpected process in upgrade fixture.'};if($global:PeppolCopyTestServiceState -ne 'Stopped' -or $global:PeppolCopyTestPoolState -ne 'Stopped'){throw 'Migration must execute with both services stopped.'};$global:PeppolMigrationCalled=$true;[PSCustomObject]@{ExitCode=$global:PeppolMigrationExit}}
& (Join-Path $root 'deploy/Update-Deployment.ps1') -ServerPath $target -WorkerPath $installedWorker -AppPool FixturePool -BackupPath (Join-Path $fixture 'coordinated-backup') -PackageRoot $package
if(-not $global:PeppolMigrationCalled -or $global:PeppolCopyTestServiceState -ne 'Running' -or $global:PeppolCopyTestPoolState -ne 'Started'){throw 'Coordinated update ordering failed.'}
if([IO.File]::ReadAllText((Join-Path $installedWorker 'appsettings.Local.json')) -ne $installedWorker){throw 'Worker configuration was overwritten.'}
$global:PeppolMigrationExit=1;$rejected=$false
try{& (Join-Path $root 'deploy/Update-Deployment.ps1') -ServerPath $target -WorkerPath $installedWorker -AppPool FixturePool -BackupPath (Join-Path $fixture 'failed-migration-backup') -PackageRoot $package}catch{$rejected=$true}
if(-not $rejected -or $global:PeppolCopyTestServiceState -ne 'Stopped' -or $global:PeppolCopyTestPoolState -ne 'Stopped'){throw 'Failed migration did not retain the stopped state.'}
Write-Output 'PASS: coordinated updater preserves worker configuration, migrates with both services stopped, restarts only after success, and leaves both stopped on migration failure. Services, IIS and migration execution were test doubles.'
$global:PeppolMigrationExit=0
& (Join-Path $root 'deploy/Update-Deployment.ps1') -ServerPath $target -WorkerPath $installedWorker -AppPool FixturePool -BackupPath (Join-Path $fixture 'stopped-service-backup') -PackageRoot $package
if($global:PeppolCopyTestServiceState -ne 'Running' -or $global:PeppolCopyTestPoolState -ne 'Started'){throw 'Stopped components did not start after a successful repair update.'}
Write-Output 'PASS: a stopped pool and worker can be repaired by the coordinated update.'

param(
    [Parameter(Mandatory)][string]$ServerPath,
    [Parameter(Mandatory)][string]$WorkerPath,
    [Parameter(Mandatory)][string]$AppPool,
    [Parameter(Mandatory)][string]$BackupPath,
    [string]$ServiceName='PeppolProcessor',
    [string]$PackageRoot=$PSScriptRoot
)
$ErrorActionPreference='Stop'
Import-Module WebAdministration
$server=(Resolve-Path -LiteralPath $ServerPath).Path.TrimEnd('\')
$worker=(Resolve-Path -LiteralPath $WorkerPath).Path.TrimEnd('\')
$payload=(Resolve-Path -LiteralPath $PackageRoot).Path.TrimEnd('\')
if(-not(Test-Path -LiteralPath (Join-Path $payload 'Server'))){$payload=Split-Path $payload -Parent}
foreach($item in @(@($server,'Peppol.Server.dll'),@($worker,'Peppol.Worker.dll'),@((Join-Path $payload 'Server'),'Peppol.Server.dll'),@((Join-Path $payload 'Worker'),'Peppol.Worker.dll'))){if(-not(Test-Path -LiteralPath (Join-Path $item[0] $item[1]))){throw 'Select existing application folders and an extracted complete Server/Worker package.'}}
if($server.Equals((Join-Path $payload 'Server'),[StringComparison]::OrdinalIgnoreCase)-or $worker.Equals((Join-Path $payload 'Worker'),[StringComparison]::OrdinalIgnoreCase)){throw 'Use a separate staging directory.'}
$backup=[IO.Path]::GetFullPath($BackupPath).TrimEnd('\')
foreach($folder in @($server,$worker)){if($backup.Equals($folder,[StringComparison]::OrdinalIgnoreCase)-or $backup.StartsWith($folder+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'BackupPath must be outside both installed application folders.'}}
if(Test-Path -LiteralPath $backup){throw 'Choose a new backup directory.'}
$pool=Get-Item -LiteralPath "IIS:\AppPools\$AppPool"
$service=Get-Service -Name $ServiceName
$serviceInfo=Get-CimInstance Win32_Service -Filter "Name='$($service.Name.Replace("'","''"))'"
if($serviceInfo.PathName.IndexOf((Join-Path $worker 'Peppol.Worker.exe'),[StringComparison]::OrdinalIgnoreCase)-lt 0){throw 'WorkerPath does not match the configured service executable.'}
$poolState=(Get-WebAppPoolState -Name $pool.Name).Value
if($poolState -notin @('Started','Stopped') -or $service.Status -notin @('Running','Stopped')){throw 'Wait until the pool and worker finish starting or stopping before upgrading.'}
if($poolState -eq 'Started'){Stop-WebAppPool -Name $pool.Name}
if($service.Status -eq 'Running'){Stop-Service -Name $service.Name}
try {
    $deadline=(Get-Date).AddSeconds(45)
    while((Get-WebAppPoolState -Name $pool.Name).Value -ne 'Stopped' -or (Get-Service -Name $service.Name).Status -ne 'Stopped'){if((Get-Date)-gt $deadline){throw 'Application services did not stop.'};Start-Sleep -Milliseconds 250}
    New-Item -ItemType Directory -Path $backup | Out-Null
    Copy-Item -LiteralPath $server -Destination (Join-Path $backup 'Server') -Recurse
    Copy-Item -LiteralPath $worker -Destination (Join-Path $backup 'Worker') -Recurse
    function Copy-Binaries([string]$Source,[string]$Target){
        foreach($file in Get-ChildItem -LiteralPath $Source -Recurse -File){
            $relative=$file.FullName.Substring($Source.Length).TrimStart('\','/')
            if($relative -match '(^|[\\/])appsettings.*\.json$' -or $relative -eq 'web.config'){continue}
            $destination=Join-Path $Target $relative
            New-Item -ItemType Directory -Path (Split-Path $destination -Parent) -Force | Out-Null
            Copy-Item -LiteralPath $file.FullName -Destination $destination -Force
        }
    }
    Copy-Binaries (Join-Path $payload 'Server') $server
    Copy-Binaries (Join-Path $payload 'Worker') $worker
    # Run under the deployment identity; it needs temporary SQL DDL permission. Services stay stopped until migration succeeds.
    $migration=Start-Process -FilePath (Join-Path $server 'Peppol.Server.exe') -ArgumentList '--migrate' -WorkingDirectory $server -WindowStyle Hidden -Wait -PassThru -RedirectStandardOutput (Join-Path $backup 'migration.log') -RedirectStandardError (Join-Path $backup 'migration-errors.log')
    if($migration.ExitCode -ne 0){
        $errorLog=Join-Path $backup 'migration-errors.log'
        $startupError=if(Test-Path -LiteralPath $errorLog){Get-Content -LiteralPath $errorLog -Raw}else{''}
        if($startupError -match 'System\.IO\.FileLoadException'){
            throw "Windows could not load a server assembly while launching the migration command (exit code $($migration.ExitCode)). Review $errorLog. Check the named DLL's access and application-control/security logs before retrying. This error does not establish a SQL migration failure."
        }
        throw "Server startup or database migration failed (exit code $($migration.ExitCode)). Review $errorLog and $backup\migration.log."
    }
    Start-Service -Name $service.Name
    Start-WebAppPool -Name $pool.Name
    Write-Output "Server and worker updated; additive migration completed. Existing configuration was preserved. Backup: $backup. Verify health and sign-in before updating desktop clients."
} catch {
    Write-Warning "Upgrade failed. Keep both services stopped, review the error and restore the complete application backup before restarting. Do not rerun the initial SQL script. Backup: $backup"
    throw
}

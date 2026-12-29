param(
    [Parameter(Mandatory)][string]$ServerPath,
    [Parameter(Mandatory)][string]$AppPool,
    [Parameter(Mandatory)][string]$BackupPath,
    [string]$PackageRoot=$PSScriptRoot
)
$ErrorActionPreference='Stop'
Import-Module WebAdministration
$target=(Resolve-Path -LiteralPath $ServerPath).Path.TrimEnd('\')
$payload=Join-Path $PackageRoot 'Server'
if(-not(Test-Path -LiteralPath $payload)){ $payload=Join-Path (Split-Path $PackageRoot -Parent) 'Server' }
if(-not(Test-Path -LiteralPath (Join-Path $payload 'Peppol.Server.dll'))){throw 'Cannot find the extracted Server payload.'}
if(Test-Path -LiteralPath (Join-Path $payload 'REQUIRES-COORDINATED-UPDATE.txt')){throw 'This release requires Update-Deployment.ps1 with the Server and Worker payloads. An IIS-only update is not supported.'}
$payload=(Resolve-Path -LiteralPath $payload).Path.TrimEnd('\')
if($payload.Equals($target,[StringComparison]::OrdinalIgnoreCase)){throw 'Extract the update into a separate staging folder first.'}
if(-not(Test-Path -LiteralPath (Join-Path $target 'Peppol.Server.dll'))){throw 'ServerPath must identify the existing Peppol IIS application directory.'}
$pool=Get-Item -LiteralPath "IIS:\AppPools\$AppPool"
$backup=[IO.Path]::GetFullPath($BackupPath).TrimEnd('\')
if($backup.Equals($target,[StringComparison]::OrdinalIgnoreCase)-or $backup.StartsWith($target+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'BackupPath must be outside the server application directory.'}
if(Test-Path -LiteralPath $backup){throw 'Choose a new backup directory; an existing backup is never overwritten.'}
if((Get-WebAppPoolState -Name $pool.Name).Value -ne 'Started'){throw 'Start from a working, started app pool. Investigate its state before updating.'}
# Stop only this application pool. No SQL, settings, archive or other IIS sites are changed.
Stop-WebAppPool -Name $pool.Name
try {
    $deadline=(Get-Date).AddSeconds(30)
    while((Get-WebAppPoolState -Name $pool.Name).Value -ne 'Stopped'){if((Get-Date)-gt $deadline){throw 'App pool did not stop.'};Start-Sleep -Milliseconds 250}
    Copy-Item -LiteralPath $target -Destination $backup -Recurse
    $protected=@('web.config','appsettings.json','appsettings.Local.json','appsettings.Production.json')
    foreach($file in Get-ChildItem -LiteralPath $payload -Recurse -File){
        $relative=$file.FullName.Substring($payload.Length).TrimStart('\','/')
        if($relative -match '(^|[\\/])appsettings.*\.json$' -or $protected -contains $relative){continue}
        $destination=Join-Path $target $relative
        New-Item -ItemType Directory -Path (Split-Path $destination -Parent) -Force | Out-Null
        Copy-Item -LiteralPath $file.FullName -Destination $destination -Force
    }
    Start-WebAppPool -Name $pool.Name
    Write-Output "IIS files updated. Backup: $backup. Verify Windows sign-in, /api/dashboard and /api/documents/page before updating desktop clients."
} catch {
    # Leave the pool stopped following a partial copy. Restore the complete backup before restarting.
    Write-Warning "Update failed. Keep the application pool stopped and restore files from $backup using the upgrade guide."
    throw
}

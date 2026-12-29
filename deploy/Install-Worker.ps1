param([Parameter(Mandatory)][string]$Executable,[Parameter(Mandatory)][string]$ServiceAccount)
$ErrorActionPreference='Stop'
$resolved=(Resolve-Path -LiteralPath $Executable).Path
if((Split-Path $resolved -Leaf) -ne 'Peppol.Worker.exe'){throw 'Select the published Peppol.Worker.exe.'}
if(Get-Service -Name PeppolProcessor -ErrorAction SilentlyContinue){throw 'The service already exists. Stop it and update its deployment files using the upgrade guide.'}
# Use a domain gMSA ending in $, with SQL and archive permissions provisioned first.
if(-not $ServiceAccount.EndsWith('$')){throw 'Use a domain gMSA, for example DOMAIN\PeppolSvc$. No password is stored by this script.'}
New-Service -Name PeppolProcessor -DisplayName 'Peppol Document Processor' -BinaryPathName ('"'+$resolved+'" --contentRoot "'+(Split-Path $resolved -Parent)+'"') -StartupType Automatic -Credential (New-Object System.Management.Automation.PSCredential($ServiceAccount,(New-Object System.Security.SecureString)))
& sc.exe failure PeppolProcessor reset= 86400 actions= restart/60000/restart/60000/restart/60000
if($LASTEXITCODE -ne 0){throw 'Could not configure service recovery.'}
Start-Service -Name PeppolProcessor

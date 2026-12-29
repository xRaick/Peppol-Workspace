param(
    [string]$Dotnet='dotnet',
    [string]$JavaHome=$env:JAVA_HOME,
    [string]$Maven='mvn.cmd',
    [string]$InnoCompiler='ISCC.exe',
    [string]$MavenRepository,
    [switch]$Offline
)
$ErrorActionPreference='Stop'
$projectRoot=Split-Path $PSScriptRoot -Parent
Set-Location -LiteralPath $projectRoot
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
function Invoke-Checked([string]$Executable, [string[]]$Arguments) {
    & $Executable @Arguments
    if ($LASTEXITCODE -ne 0) { throw "Build command failed: $Executable ($LASTEXITCODE)" }
}
if (!$JavaHome -or !(Test-Path -LiteralPath (Join-Path $JavaHome 'bin/jlink.exe'))) { throw 'Supply a Java 21 JDK directory.' }
$env:JAVA_HOME=$JavaHome
$version=([xml](Get-Content Directory.Build.props -Raw)).Project.PropertyGroup.Version
$stamp=Get-Date -Format 'yyyyMMdd-HHmmss'
$stage=Join-Path $projectRoot "work/release-$stamp"
$out=Join-Path $projectRoot "outputs/$version/$stamp"
$checks="work/test-results-$stamp"
$previews="work/previews-$stamp"
New-Item -ItemType Directory -Path $stage,$out,"$stage/docs","$stage/deploy","$stage/samples" | Out-Null
$mvnArgs=@('-f','validation/pom.xml','-q')
if ($MavenRepository) { $mvnArgs+="-Dmaven.repo.local=$MavenRepository" }
if ($Offline) { $mvnArgs+='-o' }
Invoke-Checked $Maven ($mvnArgs+@('package'))
Invoke-Checked $Maven ($mvnArgs+@('dependency:tree',"-DoutputFile=$stage/docs/MAVEN-DEPENDENCIES.txt"))
$buildArgs=@('-c','Release','-m:1','-nr:false','-p:UseSharedCompilation=false')
Invoke-Checked $Dotnet (@('build','Peppol.sln')+$buildArgs)
Invoke-Checked $Dotnet @('tests/Peppol.Tests/bin/Release/net10.0-windows/Peppol.Tests.dll',$checks,(Join-Path $JavaHome 'bin/java.exe'),"$projectRoot/validation/target/validator.jar","$projectRoot/samples/TEST-Invoice.xml")
Invoke-Checked 'powershell.exe' @('-NoProfile','-File','tests/Verify-ServerUpdate.ps1')
foreach ($name in @('Desktop','Server','Worker')) {
    Invoke-Checked $Dotnet (@('publish',"src/Peppol.$name",'-r','win-x64','--self-contained','true','-p:DebugType=None','-p:DebugSymbols=false','-o',"$stage/$name")+$buildArgs)
    $extra=Get-ChildItem -LiteralPath "$stage/$name" -File -Recurse | Where-Object { $_.Name -match '^(appsettings\..+\.json|secrets\.json|\.env.*)$|\.(pfx|p12|key|pem)$' }
    if ($extra) { throw "Local configuration or key material detected in $name. Build from a clean checkout." }
}
$ui=Start-Process -FilePath "$stage/Desktop/Peppol.Desktop.exe" -ArgumentList @('--verify-ui',$previews) -WindowStyle Hidden -Wait -PassThru
if ($ui.ExitCode -ne 0) { throw "UI checks failed. Inspect $stage/Desktop/preview-error.txt." }
Copy-Item -LiteralPath src/Peppol.Desktop/Assets/Peppol.ico -Destination "$stage/Desktop/Peppol.ico"
$validation=Join-Path $stage 'Worker/validation'
New-Item -ItemType Directory -Path $validation -Force | Out-Null
Copy-Item -LiteralPath validation/target/validator.jar -Destination "$validation/validator.jar"
Invoke-Checked (Join-Path $JavaHome 'bin/jlink.exe') @('--add-modules','java.base,java.xml,java.logging,java.naming,java.management,jdk.unsupported,java.sql,jdk.crypto.ec,java.desktop','--strip-debug','--no-header-files','--no-man-pages','--output',"$validation/runtime")
Copy-Item -LiteralPath (Join-Path $JavaHome 'NOTICE') -Destination "$validation/JAVA-NOTICE.txt"
Copy-Item -LiteralPath (Join-Path $JavaHome 'release') -Destination "$validation/JAVA-RELEASE.txt"
Copy-Item -LiteralPath docs/THIRD-PARTY-NOTICES.md -Destination "$stage/Desktop/THIRD-PARTY-NOTICES.md"
Copy-Item -LiteralPath docs/THIRD-PARTY-NOTICES.md -Destination "$stage/THIRD-PARTY-NOTICES.md"
foreach ($file in @('ADMINISTRATOR.md','USER-GUIDE.md','THIRD-PARTY-NOTICES.md')) { Copy-Item -LiteralPath "docs/$file" -Destination "$stage/docs" }
foreach ($file in @('appsettings.Local.example.json','Install-Worker.ps1','nginx-webhook.conf.example','Update-Deployment.ps1','Update-Server.ps1')) { Copy-Item -LiteralPath "deploy/$file" -Destination "$stage/deploy" }
foreach ($file in @('TEST-Invoice.xml','TEST-Invoice-Discount.xml','TEST-Email-Fallback.xml')) { Copy-Item -LiteralPath "samples/$file" -Destination "$stage/samples" }
Copy-Item -LiteralPath "$checks/TEST-CreditNote.xml" -Destination "$stage/samples"
Copy-Item -LiteralPath "$checks/VALIDATION-REPORT.md","$previews/UI-VALIDATION.md" -Destination "$stage/docs"
$inventory=& $Dotnet list src/Peppol.Infrastructure package --no-restore --include-transitive --format json
if ($LASTEXITCODE -ne 0) { throw 'Cannot generate NuGet dependency inventory.' }
$inventory=$inventory | ConvertFrom-Json
foreach ($project in $inventory.projects) { $project.path=Split-Path $project.path -Leaf }
$inventory | ConvertTo-Json -Depth 16 | Set-Content -LiteralPath "$stage/docs/NUGET-DEPENDENCIES.json" -Encoding UTF8
$licenses=Join-Path $stage 'docs/nuget-licenses'
New-Item -ItemType Directory -Path $licenses -Force | Out-Null
$assets=Get-Content src/Peppol.Infrastructure/obj/project.assets.json -Raw | ConvertFrom-Json
$packageRoot=$assets.packageFolders.PSObject.Properties.Name | Select-Object -First 1
foreach($library in $assets.libraries.PSObject.Properties){if($library.Value.type -ne 'package'){continue};$path=Join-Path $packageRoot $library.Value.path;$target=Join-Path $licenses ($library.Name.Replace('/','-'));New-Item -ItemType Directory -Path $target -Force | Out-Null;Get-ChildItem -LiteralPath $path -File | Where-Object {$_.Extension -eq '.nuspec' -or $_.Name -match '^(license|copying|notice|third.party)'} | Copy-Item -Destination $target}
Copy-Item -LiteralPath $licenses -Destination "$stage/Desktop/licenses" -Recurse
Invoke-Checked $InnoCompiler @("/DPublishDir=$stage/Desktop","/DOutputDir=$out","/DReleaseVersion=$version",'installer/Peppol.iss')
Compress-Archive -Path "$stage/Server","$stage/Worker","$stage/deploy","$stage/docs","$stage/samples","$stage/THIRD-PARTY-NOTICES.md" -DestinationPath "$out/Peppol-Server-$version-win-x64.zip"
Get-ChildItem -LiteralPath $out -File | Get-FileHash -Algorithm SHA256 | ForEach-Object {"$($_.Hash)  $(Split-Path $_.Path -Leaf)"} | Set-Content -LiteralPath "$out/SHA256SUMS.txt" -Encoding UTF8
Write-Output "Release files: $out"

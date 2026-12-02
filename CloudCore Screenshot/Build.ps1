[CmdletBinding()]
param([string]$Configuration = 'Release')

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$localDotNet = Join-Path $root '.sdk\dotnet.exe'
$dotnet = if (Test-Path -LiteralPath $localDotNet) { $localDotNet } else { (Get-Command dotnet -CommandType Application).Source }
$localPackages = Join-Path $root '.sdk\packages'
if (Test-Path -LiteralPath $localPackages) { $env:NUGET_PACKAGES = $localPackages }
$appProject = Join-Path $PSScriptRoot 'CloudCoreScreenshot.csproj'
[xml]$appMetadata = Get-Content -LiteralPath $appProject -Raw
$version = $appMetadata.Project.PropertyGroup.Version
$artifacts = Join-Path $root 'artifacts\cloudcore-screenshot'
$publish = Join-Path $artifacts 'publish-framework-dependent'
$installer = Join-Path $artifacts 'installer'
$msiIntermediate = (Join-Path $artifacts 'obj').Replace('\', '/') + '/'
$bundleIntermediate = (Join-Path $artifacts 'bundle-obj').Replace('\', '/') + '/'

New-Item -ItemType Directory -Force -Path $publish, $installer | Out-Null

& powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'Assets\Generate-BrandAssets.ps1')
if ($LASTEXITCODE -ne 0) { throw 'Brand asset generation failed.' }

& $dotnet publish $appProject -c $Configuration -r win-x64 `
    --self-contained false -o $publish -p:DebugType=None -p:DebugSymbols=false `
    -p:NuGetAudit=false -p:RestoreIgnoreFailedSources=true
if ($LASTEXITCODE -ne 0) { throw 'Application publish failed.' }

& $dotnet build (Join-Path $PSScriptRoot 'Packaging\CloudCoreScreenshot.Installer.wixproj') `
    -c $Configuration -o $installer "-p:ReleaseVersion=$version" "-p:AppPayloadDirectory=$publish" "-p:IntermediateOutputPath=$msiIntermediate" `
    -p:NuGetAudit=false -p:RestoreIgnoreFailedSources=true
if ($LASTEXITCODE -ne 0) { throw 'MSI build failed.' }

$msi = Join-Path $installer "CloudCoreScreenshot-Setup-$version-x64.msi"
& $dotnet build (Join-Path $PSScriptRoot 'Packaging\Online\CloudCoreScreenshot.Bundle.wixproj') `
    -c $Configuration -o $installer "-p:ReleaseVersion=$version" "-p:AppInstaller=$msi" "-p:IntermediateOutputPath=$bundleIntermediate" `
    -p:NuGetAudit=false -p:RestoreIgnoreFailedSources=true
if ($LASTEXITCODE -ne 0) { throw 'Online Setup.exe build failed.' }

Get-Item -LiteralPath (Join-Path $publish 'CloudCoreScreenshot.exe'), `
    $msi, (Join-Path $installer "CloudCoreScreenshot-Setup-$version-x64.exe") | Select-Object FullName, Length

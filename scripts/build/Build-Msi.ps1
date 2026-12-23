# VBWR B
#
# Project: Thermalright VibeWare
# Repository: https://github.com/umbertotechnopreneur/thermalright
# Creator: Umberto Giacobbi | https://umbertogiacobbi.biz
#
# File: Build-Msi.ps1
# Purpose: Packages the supplied source-built payload into a visible Windows MSI.
#
# VibeWare: Human intent, AI execution, and plenty of tokens
# Manifesto: https://umbertogiacobbi.biz/vibeware/manifesto
#
# Modified with AI: OpenAI Codex; source documentation and organization; 2026-10-27.
# Human guidance: Umberto Giacobbi; maintainability and standard file headers.
#
# Copyright (c) 2026 Umberto Giacobbi
# SPDX-License-Identifier: MIT
#
# VBWR E

#requires -Version 7.0

[CmdletBinding()]
param(
    [Parameter(Mandatory)][AllowEmptyCollection()][Collections.Generic.HashSet[string]]$ImportSession,
    [ValidateSet('x64', 'ARM64')][string]$Architecture = 'x64',
    [string]$PayloadPath,
    [string]$Version,
    [string]$OutputDirectory,
    [switch]$PrepareImports,
    [switch]$SkipSetup,
    [hashtable]$SetupOptions,
    [string]$PrerequisiteActionDll,
    [string]$WindowsAppRuntimeMetadataPath,
    [ValidatePattern('^[0-9a-fA-F]{40}$')][string]$ExpectedThumbprint,
    [string]$WixSdkRoot,
    [string]$WindowsAppRuntimeInstaller,
    [string]$WindowsAppRuntimeUrl,
    [string]$PythonInstaller
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
if (-not $IsWindows) { throw 'WiX imports and Windows MSI packaging require Windows.' }
if ($SkipSetup -and $SetupOptions) { throw 'SkipSetup cannot be combined with SetupOptions.' }
if (-not $PrepareImports -and [string]::IsNullOrWhiteSpace($PayloadPath)) { throw 'Specify -PayloadPath when packaging the MSI.' }
if (-not $PrepareImports -and ([string]::IsNullOrWhiteSpace($PrerequisiteActionDll) -or [string]::IsNullOrWhiteSpace($ExpectedThumbprint))) {
    throw 'Provide the signed prerequisite detector and certificate thumbprint.'
}
$repo = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$toolRoot = Join-Path $repo 'artifacts/tools/wix5/imports'
$wixVersion = '5.0.2'
$scan = Join-Path $PSScriptRoot '../maintenance/Assert-DefenderClean.ps1'
foreach ($id in @('wix', 'wixtoolset.ui.wixext', 'wixtoolset.netfx.wixext', 'wixtoolset.bal.wixext')) {
    $name = "$id.$wixVersion"
    $archive = Join-Path $toolRoot "$name.nupkg"
    $sourceUrl = "https://api.nuget.org/v3-flatcontainer/$id/$wixVersion/$name.nupkg"
    $extracted = Join-Path $toolRoot $name
    if (-not (Test-Path -LiteralPath $archive)) {
        if (-not $PrepareImports) { throw "Missing staged MSI dependency: $name." }
        New-Item -ItemType Directory -Path $toolRoot -Force | Out-Null
        $partial = "$archive.$([guid]::NewGuid().ToString('N')).part"
        try {
            Invoke-WebRequest -Uri $sourceUrl -OutFile $partial
            Move-Item -LiteralPath $partial -Destination $archive
        } finally {
            if (Test-Path -LiteralPath $partial) { Remove-Item -LiteralPath $partial -Force }
        }
    }
    & $scan -Path $archive -Source $sourceUrl -ImportSession $ImportSession -ScanNewImport:$PrepareImports
    if ($PrepareImports -and -not (Test-Path -LiteralPath $extracted)) {
        $temporary = "$extracted.$([guid]::NewGuid().ToString('N')).stage"
        [IO.Compression.ZipFile]::ExtractToDirectory($archive, $temporary)
        Move-Item -LiteralPath $temporary -Destination $extracted
    }
    & $scan -Path $extracted -Source "Extracted $name from NuGet" -ImportSession $ImportSession -ScanNewImport:$PrepareImports
    $specs = @(Get-ChildItem -LiteralPath $extracted -Filter '*.nuspec' -File)
    if ($specs.Count -ne 1) { throw "Missing NuGet package metadata: $name." }
    $metadata = ([xml](Get-Content -LiteralPath $specs[0].FullName -Raw)).package.metadata
    if ($metadata.id -ne $id -or $metadata.version -ne $wixVersion) { throw "Unexpected NuGet package identity: $name." }
}
$wix = Join-Path $toolRoot "wix.$wixVersion/tools/net6.0/any/wix.dll"
$uiExtension = Join-Path $toolRoot "wixtoolset.ui.wixext.$wixVersion/wixext5/WixToolset.UI.wixext.dll"
$netfxExtension = Join-Path $toolRoot "wixtoolset.netfx.wixext.$wixVersion/wixext5/WixToolset.Netfx.wixext.dll"
$balExtension = Join-Path $toolRoot "wixtoolset.bal.wixext.$wixVersion/wixext5/WixToolset.BootstrapperApplications.wixext.dll"
foreach ($dependency in @($wix, $uiExtension, $netfxExtension, $balExtension)) {
    if (-not (Test-Path -LiteralPath $dependency -PathType Leaf)) {
        throw "The staged WiX build dependency is missing: $dependency."
    }
}
if ($PrepareImports) { return }

<#
.SYNOPSIS
Reads the minimum shared .NET runtime for both programs and verifies their target architecture.
#>
function Get-SetupRuntimeVersion([string]$Payload, [string]$RuntimeIdentifier) {
    $minimum = [version]'10.0.0'
    foreach ($program in 'ThermalrightVibeWare', 'engine/trv') {
        $options = (Get-Content -LiteralPath (Join-Path $Payload "$program.runtimeconfig.json") -Raw | ConvertFrom-Json -AsHashtable)['runtimeOptions']
        $dependencies = Get-Content -LiteralPath (Join-Path $Payload "$program.deps.json") -Raw | ConvertFrom-Json -AsHashtable
        if ($null -eq $options -or $null -eq $dependencies['runtimeTarget']) {
            throw "The runtime configuration or target architecture for $program is missing."
        }
        $framework = $options['framework']
        if ($options['tfm'] -ne 'net10.0' -or $options.ContainsKey('includedFrameworks') -or $null -eq $framework -or
            $framework['name'] -ne 'Microsoft.NETCore.App' -or $framework['version'] -ne '10.0.0' -or
            ($options.ContainsKey('rollForward') -and $options['rollForward'] -notin @('Minor','LatestMinor')) -or $dependencies['runtimeTarget']['name'] -notlike "*/$RuntimeIdentifier") {
            throw "Publish $program as framework-dependent for .NET 10 ($RuntimeIdentifier), with a 10.0.0 floor and minor roll-forward."
        }
        $frameworkVersion = [version]$framework['version']
        if ($frameworkVersion -gt $minimum) { $minimum = $frameworkVersion }
    }
    return $minimum.ToString(3)
}

<#
.SYNOPSIS
Stores the approved icon's 64-pixel frame in the single-frame format used by the MSI dialog.
#>
function Write-SetupIcon([string]$Source, [string]$Destination) {
    $bytes = [IO.File]::ReadAllBytes($Source)
    if ($bytes.Length -lt 6) { throw 'The product icon has an invalid ICO header.' }
    $entryCount = [BitConverter]::ToUInt16($bytes, 4)
    $directoryEnd = 6 + 16 * $entryCount
    if ([BitConverter]::ToUInt16($bytes, 0) -ne 0 -or [BitConverter]::ToUInt16($bytes, 2) -ne 1 -or $directoryEnd -gt $bytes.Length) {
        throw 'The product icon has an invalid ICO directory.'
    }
    for ($entry = 6; $entry -lt $directoryEnd; $entry += 16) {
        if ($bytes[$entry] -ne 64 -or $bytes[$entry + 1] -ne 64) { continue }
        $length = [BitConverter]::ToUInt32($bytes, $entry + 8)
        $offset = [BitConverter]::ToUInt32($bytes, $entry + 12)
        if ($length -eq 0 -or $offset -lt $directoryEnd -or $offset -gt ($bytes.Length - $length)) {
            throw 'The 64-pixel product icon frame is invalid.'
        }
        $outputIcon = [byte[]]::new(22 + $length)
        [Array]::Copy($bytes, 0, $outputIcon, 0, 4)
        $outputIcon[4] = 1
        [Array]::Copy($bytes, $entry, $outputIcon, 6, 12)
        $outputIcon[18] = 22
        [Array]::Copy($bytes, $offset, $outputIcon, 22, $length)
        [IO.File]::WriteAllBytes($Destination, $outputIcon)
        return
    }
    throw 'The product icon must include a 64-pixel frame for the MSI dialog.'
}

if (-not $Version) { $Version = (Get-Content (Join-Path $repo 'installer/Version.txt') -Raw).Trim() }
$payload = (Resolve-Path -LiteralPath $PayloadPath).Path
if (-not (Test-Path -LiteralPath (Join-Path $payload 'ThermalrightVibeWare.exe'))) { throw 'The published studio is missing.' }
$runtimeVersion = Get-SetupRuntimeVersion $payload "win-$($Architecture.ToLowerInvariant())"
$runtimeDisplayVersion = if ($runtimeVersion -eq '10.0.0') { '10.0' } else { "$runtimeVersion or a later .NET 10.0 patch" }
& (Join-Path $PSScriptRoot 'Build-SetupActions.ps1') -Architecture $Architecture
$nativeSetup = Join-Path $repo "artifacts/native/msi/$($Architecture.ToLowerInvariant())"
$generated = Join-Path $repo ('artifacts/msi/' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $generated -Force | Out-Null
$setupHelper = Join-Path $generated 'ThermalrightVibeWare.SetupActions.exe'
$setupGate = Join-Path $generated 'ThermalrightVibeWare.SetupGate.dll'
foreach ($binary in @($setupHelper, $setupGate)) {
    Copy-Item -LiteralPath (Join-Path $nativeSetup ([IO.Path]::GetFileName($binary))) -Destination $binary
}
# Windows checks the extracted custom actions separately from the MSI signature.
$signer = Join-Path $repo 'scripts/packaging/Sign-VibeWareOfficialFile.ps1'
& $signer -Path @($setupHelper, $setupGate)
Write-SetupIcon (Join-Path $payload 'Assets/thermalright-vibeware.ico') (Join-Path $generated 'Setup.ico')
[IO.File]::WriteAllText((Join-Path $generated 'ThermalrightVibeWare.cmd'), "@echo off`r`nstart `"`" `"%~dp0MSI\ThermalrightVibeWare.exe`" %*`r`n", [Text.Encoding]::ASCII)
$namespace = 'http://wixtoolset.org/schemas/v4/wxs'
$document = [Xml.XmlDocument]::new()
<#
.SYNOPSIS
Appends a WiX XML element with the supplied attributes.

.PARAMETER Parent
Parent XML node receiving the new WiX element.

.PARAMETER Name
WiX XML element name.

.PARAMETER Attributes
XML attribute names and values assigned to the new element.
#>
function Add-Element($Parent, [string]$Name, [hashtable]$Attributes) {
    $element = $document.CreateElement($Name, $namespace)
    foreach ($attribute in $Attributes.GetEnumerator()) { $element.SetAttribute($attribute.Key, [string]$attribute.Value) }
    [void]$Parent.AppendChild($element)
    return $element
}
<#
.SYNOPSIS
Derives a stable legal WiX identifier from a relative payload path.

.PARAMETER Text
Source text or payload-relative path processed by this helper.
#>
function Get-Identifier([string]$Text) {
    return [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($Text.ToLowerInvariant()))).Substring(0, 32)
}
$root = Add-Element $document 'Wix' @{}
$fragment = Add-Element $root 'Fragment' @{}
$directoryRoot = Add-Element $fragment 'DirectoryRef' @{ Id = 'INSTALLFOLDER' }
$group = Add-Element $fragment 'ComponentGroup' @{ Id = 'Payload' }
$directories = @{ '' = $directoryRoot }
foreach ($file in (Get-ChildItem -LiteralPath $payload -File -Recurse | Sort-Object FullName)) {
    $relative = [IO.Path]::GetRelativePath($payload, $file.FullName)
    if ($relative -in @('Install-ThermalrightVibeWare.ps1', 'Uninstall-ThermalrightVibeWare.ps1')) { continue }
    if ($file.Name -eq 'OpenHardwareMonitorLib.sys') { throw 'A live sensor driver must never be harvested into the MSI payload.' }
    $folder = [IO.Path]::GetDirectoryName($relative)
    $current = ''
    $parent = $directoryRoot
    foreach ($part in ($folder -split '[\\/]' | Where-Object { $_ })) {
        $current = if ($current) { "$current/$part" } else { $part }
        if (-not $directories.ContainsKey($current)) {
            $directories[$current] = Add-Element $parent 'Directory' @{ Id = 'D' + (Get-Identifier $current); Name = $part }
        }
        $parent = $directories[$current]
    }
    $id = Get-Identifier $relative
    $guidBytes = [Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes("ThermalrightVibeWare.$Architecture.$relative"))
    $component = Add-Element $parent 'Component' @{ Id = "C$id"; Guid = [Guid]::new([byte[]]$guidBytes[0..15]).ToString(); Bitness = 'always64' }
    Add-Element $component 'File' @{ Id = "F$id"; Source = $file.FullName; Name = $file.Name } | Out-Null
    Add-Element $component 'RegistryValue' @{ Root = 'HKCU'; Key = 'Software\Umberto Giacobbi.biz\ThermalrightVibeWare\MSI\Files'; Name = "C$id"; Type = 'integer'; Value = '1'; KeyPath = 'yes' } | Out-Null
    Add-Element $group 'ComponentRef' @{ Id = "C$id" } | Out-Null
}
$source = Join-Path $generated 'Payload.wxs'
$document.Save($source)
$revision = (git -C $repo rev-parse --short HEAD).Trim()
$packageDirectory = if ($OutputDirectory) { [IO.Path]::GetFullPath($OutputDirectory) } else { Join-Path $repo 'artifacts/packages' }
[IO.Directory]::CreateDirectory($packageDirectory) | Out-Null
$output = Join-Path $packageDirectory "ThermalrightVibeWare-win-$($Architecture.ToLowerInvariant())-$Version.msi"
$stagedMsi = Join-Path $generated ([IO.Path]::GetFileName($output))
[xml]$winUiProject = Get-Content -LiteralPath (Join-Path $repo 'src/ThermalrightVibeWare.WinUI/ThermalrightVibeWare.WinUI.csproj') -Raw
$winUiReference = @($winUiProject.Project.ItemGroup.PackageReference | Where-Object { $_.Include -eq 'Microsoft.WindowsAppSDK.WinUI' })
if ($winUiReference.Count -ne 1 -or $winUiReference[0].Version -notmatch '^\d+\.\d+\.\d+$') {
    throw 'The Windows App SDK prerequisite version is missing or ambiguous.'
}
$windowsAppRuntimeVersion = [string]$winUiReference[0].Version
if (!$WindowsAppRuntimeMetadataPath) {
    $profileRoot = [Environment]::GetFolderPath('UserProfile')
    $WindowsAppRuntimeMetadataPath = Join-Path $profileRoot ".nuget/packages/microsoft.windowsappsdk.runtime/$windowsAppRuntimeVersion/WindowsAppSDK-VersionInfo.json"
}
# Pass verified extension paths so WiX does not consult its extension cache.
$sharedLayout = Join-Path $repo 'scripts/packaging/VibeWareInstallerUI.wxs'
[xml]$layoutXml = Get-Content -LiteralPath $sharedLayout -Raw
$layoutNamespace = [Xml.XmlNamespaceManager]::new($layoutXml.NameTable)
$layoutNamespace.AddNamespace('w', 'http://wixtoolset.org/schemas/v4/wxs')
$layout = Join-Path $generated 'VibeWareInstallerUI.wxs'
$layoutXml.Save($layout)
$packageSource = Join-Path $generated 'Package.wxs'
Copy-Item -LiteralPath (Join-Path $repo 'installer/Package.wxs') -Destination $packageSource
& (Join-Path $repo 'scripts/packaging/Add-VibeWareWinAppDetection.ps1') -Source $packageSource -UISource $layout `
    -ActionDll $PrerequisiteActionDll -MetadataPath $WindowsAppRuntimeMetadataPath -PythonVersion '3.14.10' `
    -Architecture $Architecture.ToLowerInvariant() -ExpectedThumbprint $ExpectedThumbprint
$wixArguments = @(
    'build', $packageSource, $source, $layout,
    '-arch', $Architecture.ToLowerInvariant(), '-ext', $uiExtension, '-ext', $netfxExtension, '-culture', 'en-US',
    '-d', "PayloadRoot=$payload", '-d', "GeneratedRoot=$generated",
    '-d', "SetupHelper=$setupHelper", '-d', "SetupGate=$setupGate",
    '-d', "ProductVersion=$Version", '-d', "SourceRevision=$revision", '-d', "RuntimeVersion=$runtimeVersion",
    '-d', "RuntimeArchitecture=$($Architecture.ToLowerInvariant())", '-d', "RuntimeDescription=Microsoft .NET Runtime $runtimeDisplayVersion ($Architecture)",
    '-d', "WindowsAppRuntimeVersion=$windowsAppRuntimeVersion", '-d', 'VibeWareCustomCompletion=1',
    '-intermediatefolder', (Join-Path $generated 'intermediate'), '-pdbtype', 'none', '-out', $stagedMsi
)
& dotnet --roll-forward Major $wix @wixArguments
if ($LASTEXITCODE -ne 0) { throw 'MSI compilation failed.' }
$italianTransformWork = [IO.Directory]::CreateDirectory((Join-Path $generated 'italian-transform')).FullName
& (Join-Path $repo 'scripts/packaging/Add-VibeWareItalianMsiTransform.ps1') `
    -MsiPath $stagedMsi -WixUiExtensionPath $uiExtension `
    -WorkDirectory $italianTransformWork -Product ThermalRight
& $signer -Path $stagedMsi
if (-not $SkipSetup -and !$SetupOptions) {
    $setupWork = [IO.Directory]::CreateDirectory((Join-Path $generated 'setup-work'))
    $SetupOptions = @{
        BalExtension = $balExtension
        NetfxExtension = $netfxExtension
        ProductName = 'Thermalright VibeWare'
        Version = [version]$Version
        BundleUpgradeCode = [guid]'5d9af361-e25a-45ad-a835-b2640cd5ee8a'
        RuntimeType = 'core'
        MinimumRuntimeVersion = [version]$runtimeVersion
        ProductUrl = 'https://umbertogiacobbi.biz/thermalright-vibeware/'
        ProductIcon = Join-Path $payload 'Assets/thermalright-vibeware.ico'
        OutputPath = Join-Path $packageDirectory "ThermalrightVibeWare-Setup-$($Architecture.ToLowerInvariant())-$Version.exe"
        WorkDirectory = $setupWork.FullName
    }
}
if (-not $SkipSetup -and $SetupOptions) {
    $SetupOptions.WindowsAppRuntimeVersion = $windowsAppRuntimeVersion
    $SetupOptions.PythonVersion = '3.14.10'
    $SetupOptions.ExpectedThumbprint = $ExpectedThumbprint
    $SetupOptions.WindowsAppRuntimeMetadataPath = $WindowsAppRuntimeMetadataPath
    $SetupOptions.ExecutableRelativePath = 'Umberto Giacobbi.biz\Apps\ThermalrightVibeWare\MSI\ThermalrightVibeWare.exe'
    $SetupOptions.RuntimeConfigPath = Join-Path $payload 'ThermalrightVibeWare.runtimeconfig.json'
    if ($WixSdkRoot) { $SetupOptions.WixSdkRoot = $WixSdkRoot }
    if ($WindowsAppRuntimeInstaller) { $SetupOptions.WindowsAppRuntimeInstaller = $WindowsAppRuntimeInstaller }
    if ($WindowsAppRuntimeUrl) { $SetupOptions.WindowsAppRuntimeUrl = $WindowsAppRuntimeUrl }
    if ($PythonInstaller) { $SetupOptions.PythonInstaller = $PythonInstaller }
    $SetupOptions.SignerPath = $signer
    $SetupOptions.WixPath = $wix
    $SetupOptions.Architecture = $Architecture.ToLowerInvariant()
    $SetupOptions.MsiPath = $stagedMsi
    & (Join-Path $repo 'scripts/packaging/New-VibeWareSetup.ps1') @SetupOptions
}
[IO.File]::Move($stagedMsi, $output, $true)
Write-Host "MSI: $output"

# Copyright (c) 2026 Umberto Giacobbi. SPDX-License-Identifier: MIT
# Embed product-specific Italian MSI UI strings before signing. The WiX translations come from
# the already-staged WiX 5.0.2 extension; no additional component is installed.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$MsiPath,
    [Parameter(Mandatory)][string]$WixUiExtensionPath,
    [Parameter(Mandatory)][string]$WorkDirectory,
    [ValidateSet('UlanziDeck','ThermalRight')][string]$Product = 'UlanziDeck'
)
$ErrorActionPreference = 'Stop'
$base = (Resolve-Path -LiteralPath $MsiPath).Path
$work = (Resolve-Path -LiteralPath $WorkDirectory).Path
$localized = Join-Path $work 'italian-reference.msi'
$transform = Join-Path $work 'italian.mst'
$msitran = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits/10/bin/10.0.26100.0/x86/msitran.exe'
if (-not (Test-Path -LiteralPath $msitran -PathType Leaf)) { throw 'Windows SDK MsiTran is required.' }
if ((Test-Path -LiteralPath $localized) -or (Test-Path -LiteralPath $transform)) { throw 'Italian transform staging files already exist.' }

Add-Type -AssemblyName System.IO.Compression
$assembly = [Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $WixUiExtensionPath).Path)
$stream = $assembly.GetManifestResourceStream('WixToolset.UI.ui.wixlib')
if (-not $stream) { throw 'The WiX UI library resource is missing.' }
try {
    $zip = [IO.Compression.ZipArchive]::new($stream, [IO.Compression.ZipArchiveMode]::Read)
    try {
        $entry = $zip.GetEntry('wix-ir.json')
        if (-not $entry) { throw 'The WiX UI localization data is missing.' }
        $reader = [IO.StreamReader]::new($entry.Open())
        try { $library = $reader.ReadToEnd() | ConvertFrom-Json -AsHashtable } finally { $reader.Dispose() }
    } finally { $zip.Dispose() }
} finally { $stream.Dispose() }
$italian = @($library.localizations | Where-Object culture -eq 'it-it')
if ($italian.Count -ne 1) { throw 'The staged WiX UI library has no unique Italian localization.' }
$strings = @{}
foreach ($variable in $italian[0].variables) { $strings[$variable.name] = $variable.value }

$own = @{
    'VibeWareProgress/Details' = '{\VibeWareInstallerFont}Versione [ProductVersion] · [VibeWareInstallScope]'
    'VibeWareProgress/ProductLink' = '{\VibeWareInstallerFont}<a href="[ARPURLINFOABOUT]">Sito di [ProductName]</a> • <a href="[VibeWareManifesto]">Parte del movimento VibeWare</a>'
    'VibeWareProgress/SupportLink' = '{\VibeWareInstallerFont}Serve aiuto? <a href="[ARPHELPLINK]">Contattaci</a>'
    'VibeWareProgress/Cancel' = 'Annulla'
    'VibeWareProgress/Status' = '{\VibeWareInstallerFont}Preparazione installazione…'
    'VibeWareProgress/Progress' = 'Avanzamento installazione'
    'VibeWareInstalled/Heading' = '{\VibeWareInstallerHeading}Installazione completata'
    'VibeWareInstalled/Details' = '{\VibeWareInstallerFont}[ProductName] [ProductVersion] è stato installato.'
    'VibeWareInstalled/NextSteps' = '{\VibeWareInstallerFont}Apri [ProductName] dal menu Start.'
}
if ($Product -eq 'ThermalRight') {
    $own['ThermalrightVibeWareComplete/Heading'] = '{\VibeWareInstallerHeading}Installazione completata'
    $own['ThermalrightVibeWareComplete/Details'] = '{\VibeWareInstallerFont}Versione [ProductVersion] · [VibeWareInstallScope]'
    $own['ThermalrightVibeWareComplete/Description'] = '{\VibeWareInstallerFont}Il programma richiede privilegi amministrativi. I temi eseguono codice Python: scaricali solo dal repository ufficiale.'
    $own['ThermalrightVibeWareComplete/StartAfterInstall'] = 'Avvia il programma'
    $own['ThermalrightVibeWareComplete/Finish'] = 'Fine'
    foreach ($dialog in @('VibeWareProgress','VibeWareMissingRuntime')) {
        $own["$dialog/Details"] = '{\VibeWareInstallerFont}Versione [ProductVersion] · [VibeWareInstallScope]'
        $own["$dialog/Welcome"] = '{\VibeWareInstallerFont}Benvenuto nel programma di installazione di [ProductName].'
        $own["$dialog/Runtime"] = if ($dialog -eq 'VibeWareMissingRuntime') { '{\VibeWareInstallerFont}Manca qualcosa o non è stato possibile controllarlo.' } else { '{\VibeWareInstallerFont}[VibeWareRuntimeDescription] è necessario per eseguire il programma.' }
        $own["$dialog/ProductLink"] = '{\VibeWareInstallerFont}<a href="[ARPURLINFOABOUT]">Sito di [ProductName]</a> • <a href="[VibeWareManifesto]">Parte del movimento VibeWare</a>'
        $own["$dialog/SupportLink"] = '{\VibeWareInstallerFont}Serve aiuto? <a href="[ARPHELPLINK]">Contattaci</a>'
    }
    $own['VibeWareProgress/RuntimeInstalled'] = '{\VibeWareInstallerFont}[VibeWareRuntimeDescription] è installato.'
    $own['VibeWareMissingRuntime/RuntimeMissing'] = '{\VibeWareInstallerFont}Apri il programma Setup per continuare.'
    $own['VibeWareMissingRuntime/RuntimeLink'] = '{\VibeWareInstallerFont}<a href="[VibeWareRuntimeDownload]">Apri il sito Microsoft</a>'
    $own['VibeWareMissingRuntime/Close'] = 'Chiudi'
}
Copy-Item -LiteralPath $base -Destination $localized
$installer = New-Object -ComObject WindowsInstaller.Installer
$db = $installer.OpenDatabase($localized, 1)
try {
    function Set-RecordValues($Database, [string]$Sql, [object[]]$Values) {
        $view = $Database.OpenView($Sql)
        try {
            $record = $installer.CreateRecord($Values.Count)
            for ($index = 0; $index -lt $Values.Count; $index++) {
                if ($Values[$index] -is [int]) { $record.IntegerData($index + 1) = $Values[$index] }
                elseif ($null -ne $Values[$index]) { $record.StringData($index + 1) = [string]$Values[$index] }
            }
            $view.Execute($record)
        } finally { $view.Close() }
    }
    $view = $db.OpenView('SELECT `Dialog_`,`Control`,`Text` FROM `Control`')
    $view.Execute()
    $updates = @()
    while ($row = $view.Fetch()) {
        $dialog = $row.StringData(1); $control = $row.StringData(2); $value = $row.StringData(3)
        if (-not $value) { continue }
        $key = "$dialog/$control"
        $new = if ($own.ContainsKey($key)) { $own[$key] }
            elseif ($Product -eq 'ThermalRight' -and $control -in @('WindowsAppRuntimeLink','PythonLink','WindowsAppRuntimePrerequisite','PythonPrerequisite')) { $value.Replace(' required</a>', ' richiesto</a>') }
            elseif ($strings.ContainsKey("$dialog$control")) { $strings["$dialog$control"] }
            elseif ($control -eq 'Y') { $strings['WixUIYes'] }
            elseif ($control -eq 'N') { $strings['WixUINo'] }
            elseif ($control -in @('A','C')) { $strings['WixUICancel'] }
            elseif ($control -eq 'I') { $strings['WixUIIgnore'] }
            elseif ($control -eq 'R') { $strings['WixUIRetry'] }
            elseif ($control -in @('Yes','No','Cancel','Retry','Ignore')) { $strings["WixUI$control"] }
            else { $null }
        if ($null -ne $new -and $new -ne $value) { $updates += ,@($new,$dialog,$control) }
    }
    $view.Close()
    foreach ($update in $updates) { Set-RecordValues $db 'UPDATE `Control` SET `Text`=? WHERE `Dialog_`=? AND `Control`=?' $update }
    $view = $db.OpenView('SELECT `Dialog`,`Title` FROM `Dialog`'); $view.Execute(); $titles = @()
    while ($row = $view.Fetch()) { $name = $row.StringData(1); $key = "${name}_Title"; $value = if ($strings.ContainsKey($key)) { $strings[$key] } else { 'Installazione di [ProductName]' }; $titles += ,@($value,$name) }
    $view.Close()
    foreach ($update in $titles) { Set-RecordValues $db 'UPDATE `Dialog` SET `Title`=? WHERE `Dialog`=?' $update }
    $view = $db.OpenView('SELECT `Error` FROM `Error`'); $view.Execute(); $errors = @()
    while ($row = $view.Fetch()) { $number = $row.IntegerData(1); $key = "Error$number"; if ($strings.ContainsKey($key)) { $errors += ,@($strings[$key],$number) } }
    $view.Close()
    foreach ($update in $errors) { Set-RecordValues $db 'UPDATE `Error` SET `Message`=? WHERE `Error`=?' $update }
    $view = $db.OpenView('SELECT `Action` FROM `ActionText`'); $view.Execute(); $actions = @()
    while ($row = $view.Fetch()) { $action = $row.StringData(1); $key = "ProgressText$action"; if ($strings.ContainsKey($key)) { $actions += ,@($strings[$key],$strings["${key}Template"],$action) } }
    $view.Close()
    foreach ($update in $actions) { Set-RecordValues $db 'UPDATE `ActionText` SET `Description`=?,`Template`=? WHERE `Action`=?' $update }
    Set-RecordValues $db 'UPDATE `Property` SET `Value`=? WHERE `Property`=?' @('1040','ProductLanguage')
    Set-RecordValues $db 'UPDATE `Property` SET `Value`=? WHERE `Property`=?' @('Installazione per utente corrente','VibeWareInstallScope')
    $downgrade = if ($Product -eq 'ThermalRight') { 'È già installata una versione più recente di Thermalright VibeWare.' } else { 'È già installata una versione più recente di UlanziDeck.' }
    Set-RecordValues $db 'UPDATE `LaunchCondition` SET `Description`=? WHERE `Condition`=?' @($downgrade,'NOT WIX_DOWNGRADE_DETECTED')
    if ($Product -eq 'UlanziDeck') {
        Set-RecordValues $db 'UPDATE `LaunchCondition` SET `Description`=? WHERE `Condition`=?' @('UlanziDeck richiede Windows 10 a 64 bit versione 1809 o successiva.','Installed OR (VersionNT64 AND WIDGET_OS_BUILD >= 17763)')
    } else {
        foreach ($name in @('VibeWareRequireRuntime','VibeWareRequireWinAppRuntime','VibeWareRequirePython')) {
            Set-RecordValues $db 'UPDATE `CustomAction` SET `Target`=? WHERE `Action`=?' @('Manca qualcosa o non è stato possibile controllarlo. Apri Setup.',$name)
        }
        foreach ($action in @(@('Chiusura di Thermalright VibeWare…','CloseThermalrightVibeWare'), @('Rilascio delle risorse del sensore…','CleanupThermalrightVibeWare'), @('Rimozione dei file precedenti…','CleanupFreshThermalrightVibeWare'))) {
            Set-RecordValues $db 'UPDATE `ActionText` SET `Description`=? WHERE `Action`=?' $action
        }
    }
    $db.Commit()
} finally {
    if ($view) { [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($view); $view = $null }
    $row = $null
    [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($db)
    $db = $null
    [GC]::Collect()
    [GC]::WaitForPendingFinalizers()
}

& $msitran -g $base $localized $transform
if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $transform -PathType Leaf)) { throw 'Could not generate the Italian MSI transform.' }
$db = $installer.OpenDatabase($base, 1)
try {
    $view = $db.OpenView('SELECT `Name`,`Data` FROM `_Storages`')
    try {
        $record = $installer.CreateRecord(2)
        $record.StringData(1) = '1040'
        $view.Execute($record)
        $record.SetStream(2, $transform)
        $view.Modify(3, $record)
    } finally {
        $view.Close()
        [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($record)
        $record = $null
        [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($view)
        $view = $null
    }
    $db.Commit()
} finally {
    [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($db)
    $db = $null
    [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($installer)
    $installer = $null
    [GC]::Collect()
    [GC]::WaitForPendingFinalizers()
}
Write-Output 'Embedded Italian transform :1040; Windows Installer must be invoked with TRANSFORMS=:1040 to select it.'

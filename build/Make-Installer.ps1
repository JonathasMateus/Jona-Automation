param([Parameter(Mandatory)][string]$Executable,[Parameter(Mandatory)][string]$Destination)
$ErrorActionPreference = 'Stop'
$source = (Resolve-Path -LiteralPath $Executable).Path
$target = [IO.Path]::GetFullPath($Destination)
$work = Join-Path ([IO.Path]::GetTempPath()) ("JonhFlow-msi-" + [guid]::NewGuid())
[IO.Directory]::CreateDirectory($work) | Out-Null
$msi = Join-Path $work 'package.msi'
$version = ([Diagnostics.FileVersionInfo]::GetVersionInfo($source)).FileVersion
$productVersion = ([version]$version).ToString(3)
$installer = New-Object -ComObject WindowsInstaller.Installer
$db = $installer.OpenDatabase($msi,3)
function Table([string]$name,[string]$fields,[string]$types,[string]$key,[string[]]$rows) {
    $lines = @($fields,$types,"$name|$key") + $rows
    $content = ($lines -join "`r`n").Replace('|',"`t") + "`r`n"
    [IO.File]::WriteAllText((Join-Path $work "$name.idt"),$content,[Text.Encoding]::ASCII)
    $db.Import($work,"$name.idt")
}
$upgrade = '{0F664D14-47F4-42B6-84CF-30B6E8FEB65D}'
$product = '{640F68E1-FA12-41AF-B995-8D67F88734D1}'
Table Property 'Property|Value' 's72|l0' 'Property' @(
    "ProductCode|$product","ProductVersion|$productVersion",'ProductName|Jona Automation 2.0','Manufacturer|JONA SOFTWARE',
    'ProductLanguage|1046',"UpgradeCode|$upgrade",'ARPNOMODIFY|1','ARPNOREPAIR|1','INSTALLLEVEL|1','ARPPRODUCTICON|AppIcon')
Table Directory 'Directory|Directory_Parent|DefaultDir' 's72|S72|l255' 'Directory' @(
    'TARGETDIR||SourceDir','LocalAppDataFolder|TARGETDIR|.','Programs|LocalAppDataFolder|Programs',
    'INSTALLDIR|Programs|Jona Automation 2.0','ProgramMenuFolder|TARGETDIR|.')
Table Component 'Component|ComponentId|Directory_|Attributes|Condition|KeyPath' 's72|S38|s72|i2|S255|S72' 'Component' @(
    'Main|{B9B1CE9F-EF36-480E-870D-32CEF67A28EB}|INSTALLDIR|260||InstalledFlag')
Table Registry 'Registry|Root|Key|Name|Value|Component_' 's72|i2|l255|L255|L0|s72' 'Registry' @(
    'InstalledFlag|1|Software\JONA SOFTWARE\Jona Automation 2.0|InstallPath|[INSTALLDIR]|Main')
Table RegLocator 'Signature_|Root|Key|Name|Type' 's72|i2|s255|S255|I2' 'Signature_' @(
    'PreviousInstall|1|Software\JONA SOFTWARE\Jona Automation 2.0|InstallPath|18')
Table Signature 'Signature|FileName|MinVersion|MaxVersion|MinSize|MaxSize|MinDate|MaxDate|Languages' 's72|s255|S20|S20|I4|I4|I4|I4|S255' 'Signature' @()
Table AppSearch 'Property|Signature_' 's72|s72' 'Property|Signature_' @('INSTALLDIR|PreviousInstall')
Table Feature 'Feature|Feature_Parent|Title|Description|Display|Level|Directory_|Attributes' 's38|S38|L64|L255|I2|i2|S72|i2' 'Feature' @('Application||Jona Automation 2.0||1|1|INSTALLDIR|0')
Table FeatureComponents 'Feature_|Component_' 's38|s72' 'Feature_|Component_' @('Application|Main')
Table File 'File|Component_|FileName|FileSize|Version|Language|Attributes|Sequence' 's72|s72|l255|i4|S72|S20|I2|i4' 'File' @(
    "JonaAutomation.exe|Main|JonaAutomation.exe|$((Get-Item $source).Length)|$version||512|1")
Table Media 'DiskId|LastSequence|DiskPrompt|Cabinet|VolumeLabel|Source' 'i2|i4|L64|S255|S32|S72' 'DiskId' @('1|1||#payload.cab||')
Table Shortcut 'Shortcut|Directory_|Name|Component_|Target|Arguments|Description|Hotkey|Icon_|IconIndex|ShowCmd|WkDir' 's72|s72|l128|s72|s72|S255|L255|I2|S72|I2|I2|S72' 'Shortcut' @(
    'StartMenu|ProgramMenuFolder|Jona Automation 2.0|Main|[#JonaAutomation.exe]||Jona Automation 2.0 - JONA SOFTWARE||AppIcon|0|1|INSTALLDIR')
$sequence = @('AppSearch||50','CostInitialize||800','FileCost||900','CostFinalize||1000','InstallValidate||1400','InstallInitialize||1500',
    'ProcessComponents||1600','UnpublishFeatures||1800','RemoveShortcuts||3200','RemoveRegistryValues||3300','RemoveFiles||3500',
    'InstallFiles||4000','CreateShortcuts||4500','WriteRegistryValues||5000','RegisterUser||6000','RegisterProduct||6100',
    'PublishFeatures||6300','PublishProduct||6400','InstallFinalize||6600')
Table InstallExecuteSequence 'Action|Condition|Sequence' 's72|S255|I2' 'Action' $sequence
Table AdminExecuteSequence 'Action|Condition|Sequence' 's72|S255|I2' 'Action' @('CostInitialize||800','FileCost||900','CostFinalize||1000','InstallValidate||1400','InstallInitialize||1500','InstallAdminPackage||3900','InstallFiles||4000','InstallFinalize||6600')
$summary=$db.SummaryInformation(20)
$summary.Property(2)='Jona Automation 2.0'
$summary.Property(3)='Jona Automation 2.0 per-user installation'
$summary.Property(4)='JONA SOFTWARE'
$summary.Property(7)='x64;1046'
$summary.Property(9)=([guid]::NewGuid().ToString('B').ToUpperInvariant())
$summary.Property(14)=500
$summary.Property(15)=10
$summary.Persist()
Copy-Item -LiteralPath $source -Destination (Join-Path $work 'JonaAutomation.exe')
$ddf = @('.OPTION EXPLICIT','.Set CabinetNameTemplate=payload.cab',('.Set DiskDirectoryTemplate="' + $work+'"'),'.Set MaxDiskSize=0','.Set Cabinet=ON','.Set Compress=ON','.Set CompressionType=MSZIP','JonaAutomation.exe')
[IO.File]::WriteAllLines("$work/payload.ddf",$ddf,[Text.Encoding]::Default)
Push-Location $work
try { & makecab.exe /F payload.ddf | Out-Null
    if($LASTEXITCODE -ne 0){ throw 'Falha no makecab' }
} finally {Pop-Location}
function AddStream($table,$key,$path) {
    $view=$db.OpenView("INSERT INTO ``$table`` (``Name``, ``Data``) VALUES (?, ?)")
    $record=$installer.CreateRecord(2)
    $record.StringData(1)=$key
    $record.SetStream(2,$path)
    $view.Execute($record)
    $view.Close()
    [Runtime.InteropServices.Marshal]::FinalReleaseComObject($record) | Out-Null
    [Runtime.InteropServices.Marshal]::FinalReleaseComObject($view) | Out-Null
}
$create=$db.OpenView('CREATE TABLE `Icon` (`Name` CHAR(72) NOT NULL, `Data` OBJECT NOT NULL PRIMARY KEY `Name`)')
$create.Execute()
$create.Close()
AddStream 'Icon' 'AppIcon' (Resolve-Path "$PSScriptRoot/../src/JonhFlow/Assets/JonaAutomation.ico").Path
AddStream '_Streams' 'payload.cab' "$work/payload.cab"
$db.Commit()
[Runtime.InteropServices.Marshal]::FinalReleaseComObject($create) | Out-Null
[Runtime.InteropServices.Marshal]::FinalReleaseComObject($summary) | Out-Null
[Runtime.InteropServices.Marshal]::FinalReleaseComObject($db) | Out-Null
[Runtime.InteropServices.Marshal]::FinalReleaseComObject($installer) | Out-Null
[IO.File]::Copy($msi,$target,$true)
$resolvedWork=(Resolve-Path -LiteralPath $work).Path
$tempRoot=[IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd('\')
if ([IO.Path]::GetDirectoryName($resolvedWork) -eq $tempRoot -and [IO.Path]::GetFileName($resolvedWork) -match '^JonhFlow-msi-[0-9a-f-]{36}$') {
    try {Remove-Item -LiteralPath $resolvedWork -Recurse -Force}
    catch {Write-Warning "Arquivo MSI gerado. Pasta temporária ainda em uso: $resolvedWork"}
}
Write-Output $target


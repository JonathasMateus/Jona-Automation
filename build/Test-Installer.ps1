param([string]$Package="$PSScriptRoot/../Aplicativo para lançamento/Aprovado para testes/2.0 - Jona Automation/Jona Automation - Instalador x64.msi",[string]$Portable="$PSScriptRoot/../Aplicativo para lançamento/Aprovado para testes/2.0 - Jona Automation/Jona Automation.exe",[switch]$DefaultLocation)
$ErrorActionPreference='Stop'
$msi=(Resolve-Path -LiteralPath $Package).Path
$installer=New-Object -ComObject WindowsInstaller.Installer
$db=$installer.OpenDatabase($msi,0)
$query=$db.OpenView("SELECT ``Value`` FROM ``Property`` WHERE ``Property`` = 'ProductCode'")
$query.Execute()
$product=$query.Fetch().StringData(1)
$query.Close()
[Runtime.InteropServices.Marshal]::FinalReleaseComObject($db) | Out-Null
$shortcut=Join-Path ([Environment]::GetFolderPath('Programs')) 'Jona Automation 2.0.lnk'
if ($installer.ProductState($product) -ne -1 -or (Test-Path 'HKCU:/Software/JONA SOFTWARE/Jona Automation 2.0') -or (Test-Path -LiteralPath $shortcut)) {
    throw 'O produto já está registrado neste perfil. Execute o teste em um perfil sem instalação existente.'
}
$work=Join-Path ([IO.Path]::GetTempPath()) ('JonhFlow-install-test-'+[guid]::NewGuid())
[IO.Directory]::CreateDirectory($work) | Out-Null
$appdir=Join-Path $work 'Programs'
if($DefaultLocation){$appdir=Join-Path $env:LOCALAPPDATA 'Programs/Jona Automation 2.0';if(Test-Path -LiteralPath $appdir){throw 'Pasta de instalação já existente'}}
function Msi([string[]]$arguments){
    $process=Start-Process msiexec.exe -ArgumentList $arguments -WindowStyle Hidden -Wait -PassThru
    if($process.ExitCode -ne 0){throw "MSI devolveu $($process.ExitCode). Logs em $work"}
}
$installed=$false
try{
    $installArgs=@('/i',("`""+$msi+"`""),'/qn','/l*v',("`""+$work+'/install.log'+"`""))
    if(!$DefaultLocation){$installArgs+=("INSTALLDIR=`""+$appdir+"`"")}
    Msi $installArgs
    $installed=$true
    $actual=(Get-FileHash -LiteralPath "$appdir/JonaAutomation.exe").Hash
    if($actual -ne (Get-FileHash -LiteralPath $Portable).Hash){throw 'Hash do arquivo instalado divergente'}
    if(!(Test-Path -LiteralPath $shortcut)){throw 'Atalho ausente'}
    $shell=New-Object -ComObject WScript.Shell
    if($shell.CreateShortcut($shortcut).TargetPath -ne (Join-Path $appdir 'JonaAutomation.exe')){throw 'Destino do atalho divergente'}
    $path=(Get-ItemProperty -LiteralPath 'HKCU:/Software/JONA SOFTWARE/Jona Automation 2.0').InstallPath
    if([IO.Path]::GetFullPath($path).TrimEnd('\') -ne $appdir){throw 'Caminho de instalação divergente'}
    Write-Output 'PASS MSI per-user install, shortcut, registry and payload SHA-256'
} finally{
    if($installed){Msi @('/x',$product,'/qn','/l*v',("`""+$work+'/uninstall.log'+"`""))}
}
if((Test-Path -LiteralPath "$appdir/JonaAutomation.exe") -or (Test-Path -LiteralPath $shortcut) -or $installer.ProductState($product) -ne -1){
    throw 'A desinstalação deixou o produto registrado ou arquivos instalados.'
}
Write-Output "PASS MSI uninstall. Logs: $work"


param([string]$Dotnet='dotnet')
$ErrorActionPreference='Stop'
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$root=(Resolve-Path "$PSScriptRoot/..").Path
Push-Location $root
try {
    & "$PSScriptRoot/Make-Icon.ps1"
    & $Dotnet run --project tests/JonhFlow.Tests -c Release
    if($LASTEXITCODE -ne 0){throw 'Falha nos testes'}
    & $Dotnet publish src/JonhFlow -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=false -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -o .build/jona2-package
    if($LASTEXITCODE -ne 0){throw 'Falha no publish'}
    $destination="$root/Aplicativo para lançamento/Aprovado para testes/2.0 - Jona Automation"
    [IO.Directory]::CreateDirectory($destination) | Out-Null
    $exe="$destination/Jona Automation.exe"
    $msi="$destination/Jona Automation - Instalador x64.msi"
    Copy-Item -LiteralPath .build/jona2-package/JonaAutomation.exe -Destination $exe -Force
    & "$PSScriptRoot/Make-Installer.ps1" -Executable $exe -Destination $msi
    & "$PSScriptRoot/Pack-Portable.ps1" -Folder $destination
} finally {Pop-Location}

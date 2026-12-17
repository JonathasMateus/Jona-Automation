param([Parameter(Mandatory)][string]$Folder)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$exe=Join-Path $Folder 'Jona Automation.exe'
$msi=Join-Path $Folder 'Jona Automation - Instalador x64.msi'
$guide=Join-Path $Folder 'README.md'
$target=Join-Path $Folder 'Jona Automation 2.0 - Portable x64.zip'
$temp=Join-Path $Folder ('portable-'+[guid]::NewGuid()+'.tmp')
$zip=[IO.Compression.ZipFile]::Open($temp,'Create')
try{
    foreach($file in @($exe,$guide)){
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$file,[IO.Path]::GetFileName($file),'Fastest') | Out-Null
    }
}finally{$zip.Dispose()}
$zip=[IO.Compression.ZipFile]::OpenRead($temp)
try{
    foreach($entry in $zip.Entries){
        $stream=$entry.Open()
        try{
            if((Get-FileHash -InputStream $stream).Hash -ne (Get-FileHash -LiteralPath (Join-Path $Folder $entry.Name)).Hash){
                throw "Falha de integridade em $($entry.Name)"
            }
        }finally{$stream.Dispose()}
    }
}finally{$zip.Dispose()}
Move-Item -LiteralPath $temp -Destination $target -Force
$hashes=Get-FileHash -LiteralPath @($exe,$msi,$target) -Algorithm SHA256 | ForEach-Object { $_.Hash.ToLowerInvariant()+'  '+[IO.Path]::GetFileName($_.Path) }
[IO.File]::WriteAllLines((Join-Path $Folder 'SHA256SUMS.txt'),[string[]]$hashes)
Write-Output 'PASS ZIP, README, SHA-256'

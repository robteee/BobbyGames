[CmdletBinding()]
param([string]$Destination = (Join-Path $env:LOCALAPPDATA 'BobbyGames\v0.1.0'))
$ErrorActionPreference = 'Stop'
if (Test-Path $Destination) { throw "Destination already exists; choose a new -Destination. Nothing was overwritten." }
if (Get-Process Playnite.DesktopApp,Playnite.FullscreenApp -ErrorAction SilentlyContinue) {
    throw "Close all Playnite instances before installing the portable preview."
}
$archive = Join-Path ([IO.Path]::GetTempPath()) ("BobbyGames-" + [Guid]::NewGuid() + ".7z")
$stage = Join-Path ([IO.Path]::GetTempPath()) ("BobbyGames-stage-" + [Guid]::NewGuid())
$url = 'https://github.com/JosefNemec/Playnite/releases/download/10.67/10.67.7z'
$sha = 'D92495A3AB665B0D2268329BB5524320F8C4C82E5DDA823EAD6D3D4743361071'
try {
    Write-Host "Downloading official Playnite 10.67 portable package..."
    Invoke-WebRequest -Uri $url -OutFile $archive -UseBasicParsing
    if ((Get-FileHash $archive -Algorithm SHA256).Hash -ne $sha) { throw "Playnite package hash mismatch." }
    New-Item -ItemType Directory -Path $stage | Out-Null
    $seven = Get-Command 7z.exe -ErrorAction SilentlyContinue
    if (-not $seven -and (Test-Path "$env:ProgramFiles\7-Zip\7z.exe")) { $seven = Get-Item "$env:ProgramFiles\7-Zip\7z.exe" }
    if ($seven) {
        $exe = if ($seven.Path) { $seven.Path } else { $seven.FullName }
        & $exe x $archive "-o$stage" -y | Out-Null
    } else {
        & tar.exe -xf $archive -C $stage
    }
    if ($LASTEXITCODE -ne 0) { throw "Extraction failed. Install 7-Zip, then retry." }
    $desktop = Get-ChildItem $stage -Recurse -Filter Playnite.DesktopApp.exe | Select-Object -First 1
    if (-not $desktop) { throw "The official package did not contain the expected launcher." }
    $engine = $desktop.Directory.FullName
    $packages = @(
        @{File='BobbyGames-SmartScanner-0.1.0.pext'; Target='Extensions\BobbyGamesScanner'},
        @{File='BobbyGames-Desktop-0.1.0.pthm'; Target='Themes\Desktop\BobbyGames'},
        @{File='BobbyGames-Fullscreen-0.1.0.pthm'; Target='Themes\Fullscreen\BobbyGames'}
    )
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    foreach ($package in $packages) {
        $target = Join-Path $engine $package.Target
        if (Test-Path $target) { throw "Unexpected existing extension folder: $target" }
        [System.IO.Compression.ZipFile]::ExtractToDirectory((Join-Path $PSScriptRoot $package.File), $target)
    }
    @'
@echo off
start "" "%~dp0Playnite.DesktopApp.exe"
'@ | Set-Content -Encoding ASCII (Join-Path $engine 'BobbyGames-Desktop.cmd')
    @'
@echo off
start "" "%~dp0Playnite.FullscreenApp.exe"
'@ | Set-Content -Encoding ASCII (Join-Path $engine 'BobbyGames-Fullscreen.cmd')
    $parent = Split-Path $Destination -Parent
    if (-not (Test-Path $parent)) { New-Item -ItemType Directory -Path $parent -Force | Out-Null }
    if (Test-Path $Destination) { throw "Destination appeared during setup. Aborting without overwriting it." }
    Move-Item -LiteralPath $engine -Destination $Destination
    Write-Host "BobbyGames installed to $Destination"
    Write-Host "Run BobbyGames-Desktop.cmd for first-run setup. Select BobbyGames themes in Settings."
} finally {
    if (Test-Path $archive) { Remove-Item -LiteralPath $archive -Force }
    if (Test-Path $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
}

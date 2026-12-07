# get-node.ps1 - downloads a portable Node.js for update-dialogue.cmd.
#
# Usage: powershell -NoProfile -ExecutionPolicy Bypass -File get-node.ps1 -Target <folder>
#
# Users do not need to install Node.js to build the dialogue tables.
# The script takes the newest Node.js LTS release for Windows from nodejs.org,
# checks the download against the SHA-256 sums that nodejs.org publishes,
# and unpacks it into the target folder.
# It installs nothing in Windows and needs no administrator rights.
#
# Exit status: 0 for success, 1 for a failure.
param(
    [Parameter(Mandatory = $true)]
    [string] $Target
)

$ErrorActionPreference = 'Stop'
# The progress bar of Invoke-WebRequest makes Windows PowerShell 5.1 slow.
$ProgressPreference = 'SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$arch = if ($env:PROCESSOR_ARCHITECTURE -eq 'ARM64') { 'arm64' } else { 'x64' }
$index = Invoke-RestMethod -UseBasicParsing 'https://nodejs.org/dist/index.json'
# The index lists the newest release first. The field lts holds a code name for an LTS release and false otherwise.
$release = $index | Where-Object { $_.lts -and $_.files -contains "win-$arch-zip" } | Select-Object -First 1
if (-not $release) {
    throw "nodejs.org lists no LTS release for Windows $arch."
}

$version = $release.version
$name = "node-$version-win-$arch"
$zip = "$Target.zip"
$unpack = "$Target.unpack"

Write-Host "Downloading Node.js $version ($arch) from nodejs.org ..."
Invoke-WebRequest -UseBasicParsing "https://nodejs.org/dist/$version/$name.zip" -OutFile $zip

$sums = (Invoke-WebRequest -UseBasicParsing "https://nodejs.org/dist/$version/SHASUMS256.txt").Content
$line = $sums -split "`n" | Where-Object { $_ -match "\s$([regex]::Escape("$name.zip"))\s*$" } | Select-Object -First 1
$expected = if ($line) { ($line -split '\s+')[0].ToLowerInvariant() } else { '' }
$actual = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant()
if ($expected -eq '' -or $actual -ne $expected) {
    Remove-Item $zip -Force
    throw 'The downloaded Node.js does not match the checksum from nodejs.org.'
}

Add-Type -AssemblyName System.IO.Compression.FileSystem
if (Test-Path $unpack) { Remove-Item $unpack -Recurse -Force }
[System.IO.Compression.ZipFile]::ExtractToDirectory($zip, $unpack)
if (Test-Path $Target) { Remove-Item $Target -Recurse -Force }
Move-Item (Join-Path $unpack $name) $Target
Remove-Item $unpack -Recurse -Force
Remove-Item $zip -Force

Write-Host "Node.js $version is ready."

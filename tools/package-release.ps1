# package-release.ps1 - writes dist\poe-dialog-trans.zip, the file that players download.
#
# Usage: powershell -NoProfile -ExecutionPolicy Bypass -File tools\package-release.ps1
#
# The ZIP holds one folder, poe-dialog-trans, so that Extract All gives one folder.
# The folder has the program, update-dialogue.cmd with the tools that it needs, the README, and the license.
# MIT requires the license with each copy.
# The ZIP holds no dialogue texts, no Node.js, and no npm packages. Each player downloads them.
# The project must not redistribute the npm package ooz-wasm, because it is GPL-3.0.
#
# Exit status: 0 for success, 1 for a failure.
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$dist = Join-Path $root 'dist'
$exe = Join-Path $dist 'poe-dialog-trans.exe'
if (-not (Test-Path $exe)) {
    throw "$exe is missing. Run publish.cmd first."
}

# Source path and ZIP path of each file. Every ZIP path starts with the folder poe-dialog-trans.
$files = [ordered]@{
    $exe                                    = 'poe-dialog-trans/poe-dialog-trans.exe'
    (Join-Path $root 'update-dialogue.cmd') = 'poe-dialog-trans/update-dialogue.cmd'
    (Join-Path $root 'README.md')           = 'poe-dialog-trans/README.md'
    (Join-Path $root 'LICENSE')             = 'poe-dialog-trans/LICENSE'
}
foreach ($file in 'build.mjs', 'get-node.ps1', 'package.json', 'package-lock.json') {
    $files[(Join-Path $root "tools\dialogue\$file")] = "poe-dialog-trans/tools/dialogue/$file"
}

$zip = Join-Path $dist 'poe-dialog-trans.zip'
if (Test-Path $zip) { Remove-Item $zip -Force }
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
# The ZIP format needs forward slashes in paths, but ZipFile.CreateFromDirectory in
# Windows PowerShell 5.1 writes backslashes. So the script writes each entry itself.
$archive = [System.IO.Compression.ZipFile]::Open($zip, [System.IO.Compression.ZipArchiveMode]::Create)
try {
    foreach ($source in $files.Keys) {
        [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
            $archive, $source, $files[$source], [System.IO.Compression.CompressionLevel]::Optimal) | Out-Null
    }
}
finally {
    $archive.Dispose()
}

Write-Host 'Created dist\poe-dialog-trans.zip'

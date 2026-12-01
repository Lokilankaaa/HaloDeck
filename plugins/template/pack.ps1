param([string]$OutDir = ".")
$ErrorActionPreference = "Stop"
$src = $PSScriptRoot
$m = Get-Content (Join-Path $src "plugin.json") -Raw -Encoding UTF8 | ConvertFrom-Json
$stage = Join-Path ([System.IO.Path]::GetTempPath()) ("hd_pack_" + [Guid]::NewGuid().ToString("N"))
$dest = Join-Path $stage $m.id
New-Item -ItemType Directory -Force -Path $dest | Out-Null
try {
    Get-ChildItem -Path $src -Force | Where-Object { $_.Name -notin @(".git", "pack.ps1") -and $_.Extension -ne ".zip" } | ForEach-Object {
        Copy-Item -Path $_.FullName -Destination (Join-Path $dest $_.Name) -Recurse -Force
    }
    $outPath = Join-Path (Resolve-Path $OutDir).Path "$($m.id)-$($m.version).zip"
    if (Test-Path $outPath) { Remove-Item $outPath -Force }
    Compress-Archive -Path $dest -DestinationPath $outPath -Force
    Write-Host "Packed: $outPath" -ForegroundColor Green
} finally {
    if (Test-Path $stage) { Remove-Item $stage -Recurse -Force -ErrorAction SilentlyContinue }
}

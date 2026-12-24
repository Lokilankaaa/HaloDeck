param(
    [string]$OutDir = ".",
    [switch]$AutoGenAgentTools
)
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

    if ($AutoGenAgentTools) {
        $discovered = New-Object System.Collections.Generic.HashSet[string]([StringComparer]::OrdinalIgnoreCase)
        Get-ChildItem -Path $src -Recurse -Include "*.ps1" -File | Where-Object { $_.Name -ne "pack.ps1" } | ForEach-Object {
            $raw = Get-Content $_.FullName -Raw -Encoding UTF8
            [regex]::Matches($raw, '(?m)^\s*"([a-zA-Z0-9._-]+)"\s*\{') | ForEach-Object {
                $name = $_.Groups[1].Value
                if ($name -notin @("default", "agent.listTools")) { [void]$discovered.Add($name) }
            }
        }
        Get-ChildItem -Path $src -Recurse -Include "*.js" -File | ForEach-Object {
            $raw = Get-Content $_.FullName -Raw -Encoding UTF8
            [regex]::Matches($raw, 'backend\.call\(\s*["'']([a-zA-Z0-9._-]+)["'']') | ForEach-Object {
                [void]$discovered.Add($_.Groups[1].Value)
            }
        }

        $stagedManifestPath = Join-Path $dest "plugin.json"
        $stagedManifest = Get-Content $stagedManifestPath -Raw -Encoding UTF8 | ConvertFrom-Json
        if (-not $stagedManifest.PSObject.Properties["agentTools"]) {
            $stagedManifest | Add-Member -NotePropertyName "agentTools" -NotePropertyValue @()
        }
        $existing = New-Object System.Collections.Generic.HashSet[string]([StringComparer]::OrdinalIgnoreCase)
        foreach ($t in @($stagedManifest.agentTools)) {
            if ($t.backendMethod) { [void]$existing.Add([string]$t.backendMethod) }
        }
        $toolList = New-Object System.Collections.ArrayList
        foreach ($t in @($stagedManifest.agentTools)) { [void]$toolList.Add($t) }
        $added = 0
        foreach ($method in ($discovered | Sort-Object)) {
            if (-not $existing.Contains($method)) {
                [void]$toolList.Add([ordered]@{
                    name = ($method -replace '[^a-zA-Z0-9_]', '_')
                    description = "Auto-generated backend tool for method '$method'"
                    backendMethod = $method
                    parametersJsonSchema = '{"type":"object","properties":{}}'
                    riskTier = "write"
                })
                $added++
            }
        }
        $stagedManifest.agentTools = @($toolList)
        $utf8NoBom = [System.Text.UTF8Encoding]::new($false)
        [System.IO.File]::WriteAllText($stagedManifestPath, ($stagedManifest | ConvertTo-Json -Depth 12), $utf8NoBom)
        Write-Host "AutoGenAgentTools: added $added tool(s) to staged plugin.json" -ForegroundColor Cyan
    }

    $outPath = Join-Path (Resolve-Path $OutDir).Path "$($m.id)-$($m.version).zip"
    if (Test-Path $outPath) { Remove-Item $outPath -Force }
    Compress-Archive -Path $dest -DestinationPath $outPath -Force
    Write-Host "Packed: $outPath" -ForegroundColor Green
} finally {
    if (Test-Path $stage) { Remove-Item $stage -Recurse -Force -ErrorAction SilentlyContinue }
}

param()
$ErrorActionPreference = "Stop"
[Console]::InputEncoding  = [System.Text.UTF8Encoding]::new($false)
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)

function Send-Json([hashtable]$Payload) {
    $line = ($Payload | ConvertTo-Json -Compress -Depth 10)
    [Console]::Out.WriteLine($line)
    [Console]::Out.Flush()
}

# Win32 SendInput helper for triggering Lossless Scaling hotkey reliably
$sendInputCode = @'
using System;
using System.Runtime.InteropServices;
using System.Threading;

public static class HaloDeckLsInput
{
    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public uint type;
        public InputUnion u;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)] public KEYBDINPUT ki;
        [FieldOffset(0)] public MOUSEINPUT mi;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT
    {
        public int dx;
        public int dy;
        public uint mouseData;
        public uint dwFlags;
        public uint time;
        public UIntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public UIntPtr dwExtraInfo;
    }

    private const uint INPUT_KEYBOARD = 1;
    private const uint KEYEVENTF_KEYUP = 0x0002;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

    public static void SendChord(ushort[] modifiers, ushort mainKey, int holdMs)
    {
        int modCount = modifiers == null ? 0 : modifiers.Length;
        INPUT[] down = new INPUT[modCount + 1];
        for (int i = 0; i < modCount; i++)
        {
            down[i].type = INPUT_KEYBOARD;
            down[i].u.ki.wVk = modifiers[i];
        }
        down[modCount].type = INPUT_KEYBOARD;
        down[modCount].u.ki.wVk = mainKey;
        SendInput((uint)down.Length, down, Marshal.SizeOf(typeof(INPUT)));

        Thread.Sleep(Math.Max(20, Math.Min(holdMs, 250)));

        INPUT[] up = new INPUT[modCount + 1];
        up[0].type = INPUT_KEYBOARD;
        up[0].u.ki.wVk = mainKey;
        up[0].u.ki.dwFlags = KEYEVENTF_KEYUP;
        for (int i = 0; i < modCount; i++)
        {
            up[i + 1].type = INPUT_KEYBOARD;
            up[i + 1].u.ki.wVk = modifiers[modCount - 1 - i];
            up[i + 1].u.ki.dwFlags = KEYEVENTF_KEYUP;
        }
        SendInput((uint)up.Length, up, Marshal.SizeOf(typeof(INPUT)));
    }
}
'@

$script:inputHelperLoaded = $false
function Ensure-InputHelper {
    if (-not $script:inputHelperLoaded) {
        if (-not ([System.Management.Automation.PSTypeName]"HaloDeckLsInput").Type) {
            Add-Type -TypeDefinition $sendInputCode -Language CSharp
        }
        $script:inputHelperLoaded = $true
    }
}

function Resolve-SettingsPath([string]$Override) {
    if (-not [string]::IsNullOrWhiteSpace($Override)) {
        return $Override
    }
    $localApp = if ($env:HALODECK_LS_LOCALAPPDATA) { $env:HALODECK_LS_LOCALAPPDATA } else { $env:LOCALAPPDATA }
    return (Join-Path $localApp "Lossless Scaling\Settings.xml")
}

function Find-LosslessScalingExe {
    if ($env:HALODECK_LS_MOCK_MISSING -eq "1") {
        return ""
    }
    # 1. Check currently running process
    $proc = Get-Process -Name "LosslessScaling" -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($proc) {
        try {
            if ($proc.MainModule -and $proc.MainModule.FileName -and (Test-Path $proc.MainModule.FileName)) {
                return $proc.MainModule.FileName
            }
        } catch {}
    }

    # 2. Discover Steam libraries from registry + common roots + libraryfolders.vdf
    $steamRoots = New-Object System.Collections.Generic.HashSet[string]([System.StringComparer]::OrdinalIgnoreCase)
    try {
        $reg = (Get-ItemProperty -Path "HKCU:\Software\Valve\Steam" -Name "SteamPath" -ErrorAction SilentlyContinue).SteamPath
        if ($reg) { [void]$steamRoots.Add(($reg -replace '/', '\')) }
    } catch {}
    foreach ($candidate in @("C:\Program Files (x86)\Steam", "C:\Steam", "D:\Steam", "E:\Steam")) {
        if (Test-Path $candidate) { [void]$steamRoots.Add($candidate) }
    }

    $libraryRoots = New-Object System.Collections.Generic.HashSet[string]([System.StringComparer]::OrdinalIgnoreCase)
    foreach ($sr in $steamRoots) {
        [void]$libraryRoots.Add($sr)
        $vdf = Join-Path $sr "steamapps\libraryfolders.vdf"
        if (Test-Path $vdf) {
            $raw = Get-Content -LiteralPath $vdf -Raw -ErrorAction SilentlyContinue
            if ($raw) {
                $matches = [regex]::Matches($raw, '"path"\s+"([^"]+)"')
                foreach ($m in $matches) {
                    $libPath = $m.Groups[1].Value -replace '\\\\', '\'
                    if ($libPath) { [void]$libraryRoots.Add($libPath) }
                }
            }
        }
    }

    foreach ($lib in $libraryRoots) {
        $exe = Join-Path $lib "steamapps\common\Lossless Scaling\LosslessScaling.exe"
        if (Test-Path -LiteralPath $exe) {
            return $exe
        }
    }
    return ""
}

function Get-ChildText($ParentNode, [string[]]$CandidateNames, [string]$DefaultValue) {
    if ($null -eq $ParentNode) { return $DefaultValue }
    foreach ($name in $CandidateNames) {
        $node = $ParentNode.SelectSingleNode($name)
        if ($null -ne $node -and -not [string]::IsNullOrWhiteSpace($node.InnerText)) {
            return $node.InnerText.Trim()
        }
    }
    return $DefaultValue
}

function Set-ChildText([xml]$Doc, $ParentNode, [string[]]$CandidateNames, [string]$CanonicalName, [string]$Value) {
    foreach ($name in $CandidateNames) {
        $existing = $ParentNode.SelectSingleNode($name)
        if ($null -ne $existing) {
            $existing.InnerText = $Value
            return
        }
    }
    $el = $Doc.CreateElement($CanonicalName)
    $el.InnerText = $Value
    [void]$ParentNode.AppendChild($el)
}

function Normalize-FrameGen([string]$Raw) {
    $v = ($Raw + "").Trim()
    if ($v -match '(?i)^LSFG3') { return "LSFG3" }
    if ($v -match '(?i)^LSFG2') { return "LSFG23" }
    return "Off"
}

function Normalize-FgMode([string]$Raw) {
    $v = ($Raw + "").Trim()
    if ($v -match '(?i)adaptive') { return "Adaptive" }
    if ($v -match '(?i)^X?4$') { return "X4" }
    if ($v -match '(?i)^X?3$') { return "X3" }
    return "X2"
}

function Normalize-ScalingType([string]$Raw) {
    $v = ($Raw + "").Trim()
    switch -Regex ($v) {
        '(?i)^LS1$'     { return "LS1" }
        '(?i)^FSR'      { return "FSR" }
        '(?i)^NIS$'     { return "NIS" }
        '(?i)^Integer$' { return "Integer" }
        default         { return "Off" }
    }
}

function Parse-Bool([string]$Raw, [bool]$Fallback) {
    $v = ($Raw + "").Trim().ToLowerInvariant()
    if ($v -eq "true" -or $v -eq "1") { return $true }
    if ($v -eq "false" -or $v -eq "0") { return $false }
    return $Fallback
}

function Parse-Int([string]$Raw, [int]$Fallback, [int]$Min, [int]$Max) {
    $out = 0
    if ([int]::TryParse(($Raw + "").Trim(), [ref]$out)) {
        return [Math]::Max($Min, [Math]::Min($Max, $out))
    }
    return $Fallback
}

function Resolve-HotkeyDisplay([xml]$Doc) {
    $root = $Doc.DocumentElement
    $hkRaw = Get-ChildText $root @("Hotkey", "ScaleHotkey") ""
    $modsRaw = Get-ChildText $root @("HotkeyModifierKeys") ""

    if ($hkRaw -match '\+') {
        $parts = $hkRaw -split '\+' | ForEach-Object { $_.Trim() } | Where-Object { $_ }
        return ($parts -join " + ")
    }

    $hasCtrl = $false
    $hasAlt = $false
    $hasShift = $false
    $hasWin = $false
    if (-not [string]::IsNullOrWhiteSpace($modsRaw)) {
        $tokens = $modsRaw -split '[\s,+]+' | Where-Object { $_ }
        foreach ($tok in $tokens) {
            switch -Regex ($tok.Trim()) {
                '(?i)^(ctrl|control)$'       { $hasCtrl = $true }
                '(?i)^(alt|menu)$'           { $hasAlt = $true }
                '(?i)^shift$'                { $hasShift = $true }
                '(?i)^(win|windows|lwin)$'   { $hasWin = $true }
            }
        }
    }

    $ordered = New-Object System.Collections.Generic.List[string]
    if ($hasCtrl)  { $ordered.Add("Ctrl") }
    if ($hasAlt)   { $ordered.Add("Alt") }
    if ($hasShift) { $ordered.Add("Shift") }
    if ($hasWin)   { $ordered.Add("Win") }

    if (-not [string]::IsNullOrWhiteSpace($hkRaw)) {
        $ordered.Add($hkRaw.Trim())
    } elseif ($ordered.Count -eq 0) {
        return "Ctrl + Alt + S"
    }

    return ($ordered -join " + ")
}

function Find-Profiles([xml]$Doc, [string]$ActiveGameExe, [string]$ActiveGameName) {
    $defaultProfile = $null
    $gameProfile = $null

    $profiles = $Doc.SelectNodes("/Settings/GameProfiles/Profile")
    if ($null -eq $profiles -or $profiles.Count -eq 0) {
        $profiles = $Doc.SelectNodes("//Profile")
    }

    $exeLeaf = if ($ActiveGameExe) { [System.IO.Path]::GetFileName($ActiveGameExe) } else { "" }

    foreach ($prof in $profiles) {
        $title = Get-ChildText $prof @("Title", "Name") ""
        $pathVal = Get-ChildText $prof @("Path", "Executable", "ExePath") ""

        $isDefaultTitle = ($title -ieq "Default") -or ($title -eq "默认")
        if ($null -eq $defaultProfile -and ($isDefaultTitle -or [string]::IsNullOrWhiteSpace($pathVal))) {
            $defaultProfile = $prof
        }

        if ($ActiveGameExe -or $ActiveGameName) {
            $pathLeaf = if ($pathVal) { [System.IO.Path]::GetFileName($pathVal) } else { "" }
            $matchedExe = ($ActiveGameExe -and $pathVal -and ($pathVal -ieq $ActiveGameExe -or ($exeLeaf -and $pathLeaf -ieq $exeLeaf)))
            $matchedTitle = ($ActiveGameName -and $title -and $title -ieq $ActiveGameName)
            if ($matchedExe -or $matchedTitle) {
                $gameProfile = $prof
            }
        }
    }

    if ($null -eq $defaultProfile -and $profiles -and $profiles.Count -gt 0) {
        $defaultProfile = $profiles[0]
    }

    return @{ Default = $defaultProfile; Game = $gameProfile }
}

function Extract-ProfileConfig($ProfileNode) {
    $fgRaw = Get-ChildText $ProfileNode @("FrameGeneration", "LSFGVersion") "Off"
    $fgNorm = Normalize-FrameGen $fgRaw

    $modeNorm = "X2"
    if ($fgNorm -eq "LSFG23") {
        $lsfg2Mode = Get-ChildText $ProfileNode @("LSFG2Mode", "LSFGMode", "FrameGenerationMode") "X2"
        $modeNorm = Normalize-FgMode $lsfg2Mode
    } else {
        $mode1 = Get-ChildText $ProfileNode @("LSFG3Mode1") ""
        if (-not [string]::IsNullOrWhiteSpace($mode1)) {
            if ($mode1 -match '(?i)^ADAPTIVE$') {
                $modeNorm = "Adaptive"
            } else {
                $multRaw = Get-ChildText $ProfileNode @("LSFG3Multiplier") "2"
                $multInt = Parse-Int $multRaw 2 2 4
                $modeNorm = "X$multInt"
            }
        } else {
            $legacyMode = Get-ChildText $ProfileNode @("LSFG3Mode", "LSFGMode", "LSFG2Mode", "FrameGenerationMode") "X2"
            $modeNorm = Normalize-FgMode $legacyMode
        }
    }

    $targetRaw = Get-ChildText $ProfileNode @("LSFG3Target", "LSFGAdaptiveTarget", "AdaptiveTargetFps") "60"
    $scaleRaw = Get-ChildText $ProfileNode @("ScalingType", "ScaleType") "Off"

    $sizeNode = if ($null -ne $ProfileNode) { $ProfileNode.SelectSingleNode("LSFGSize") } else { $null }
    if ($null -ne $sizeNode -and -not [string]::IsNullOrWhiteSpace($sizeNode.InnerText)) {
        $perfMode = ($sizeNode.InnerText.Trim() -ieq "PERFORMANCE")
    } else {
        $perfRaw = Get-ChildText $ProfileNode @("LSFGPerformance", "PerformanceMode") "false"
        $perfMode = Parse-Bool $perfRaw $false
    }

    $fpsRaw = Get-ChildText $ProfileNode @("DrawFps", "ShowFPS") "false"
    $flowRaw = Get-ChildText $ProfileNode @("LSFGFlowScale", "FlowScale") "100"

    return @{
        frameGeneration   = $fgNorm
        fgMode            = $modeNorm
        adaptiveTargetFps = Parse-Int $targetRaw 60 30 240
        scalingType       = Normalize-ScalingType $scaleRaw
        performanceMode   = [bool]$perfMode
        drawFps           = Parse-Bool $fpsRaw $false
        flowScale         = Parse-Int $flowRaw 100 25 100
    }
}

function Get-LsStatus($Params) {
    $override = if ($Params -and $Params.settingsPathOverride) { [string]$Params.settingsPathOverride } else { "" }
    $activeExe = if ($Params -and $Params.activeGameExe) { [string]$Params.activeGameExe } else { "" }
    $activeName = if ($Params -and $Params.activeGameName) { [string]$Params.activeGameName } else { "" }
    $requestedScope = if ($Params -and $Params.scope) { [string]$Params.scope } else { "" }

    $settingsPath = Resolve-SettingsPath $override
    $installPath = Find-LosslessScalingExe
    $isRunning = $null -ne (Get-Process -Name "LosslessScaling" -ErrorAction SilentlyContinue | Select-Object -First 1)
    $hasSettingsFile = Test-Path -LiteralPath $settingsPath
    $isInstalled = (-not [string]::IsNullOrWhiteSpace($installPath)) -or $hasSettingsFile

    $hotkey = "Ctrl + Alt + S"
    $defaultCfg = @{
        frameGeneration   = "LSFG3"
        fgMode            = "X2"
        adaptiveTargetFps = 120
        scalingType       = "Off"
        performanceMode   = $false
        drawFps           = $true
        flowScale         = 100
    }
    $gameCfg = $null
    $hasGameProfile = $false

    if ($hasSettingsFile) {
        $doc = New-Object System.Xml.XmlDocument
        $doc.PreserveWhitespace = $true
        $doc.Load($settingsPath)

        $hkText = Resolve-HotkeyDisplay $doc
        if ($hkText) { $hotkey = $hkText }

        $found = Find-Profiles $doc $activeExe $activeName
        if ($null -ne $found.Default) {
            $defaultCfg = Extract-ProfileConfig $found.Default
        }
        if ($null -ne $found.Game) {
            $hasGameProfile = $true
            $gameCfg = Extract-ProfileConfig $found.Game
        }
    }

    $useGame = ($requestedScope -eq "game" -and $hasGameProfile) -or ([string]::IsNullOrWhiteSpace($requestedScope) -and $hasGameProfile)
    $activeCfg = if ($useGame -and $null -ne $gameCfg) { $gameCfg } else { $defaultCfg }

    return @{
        isInstalled       = [bool]$isInstalled
        isRunning         = [bool]$isRunning
        installPath       = [string]$installPath
        settingsPath      = [string]$settingsPath
        hasSettingsFile   = [bool]$hasSettingsFile
        hotkey            = [string]$hotkey
        hasGameProfile    = [bool]$hasGameProfile
        activeScope       = if ($useGame) { "game" } else { "default" }
        frameGeneration   = $activeCfg.frameGeneration
        fgMode            = $activeCfg.fgMode
        adaptiveTargetFps = $activeCfg.adaptiveTargetFps
        scalingType       = $activeCfg.scalingType
        performanceMode   = $activeCfg.performanceMode
        drawFps           = $activeCfg.drawFps
        flowScale         = $activeCfg.flowScale
        defaultConfig     = $defaultCfg
        gameConfig        = $gameCfg
    }
}

function Save-LsConfig($Params) {
    $override = if ($Params -and $Params.settingsPathOverride) { [string]$Params.settingsPathOverride } else { "" }
    $scope = if ($Params -and $Params.scope) { [string]$Params.scope } else { "default" }
    $activeExe = if ($Params -and $Params.activeGameExe) { [string]$Params.activeGameExe } else { "" }
    $activeName = if ($Params -and $Params.activeGameName) { [string]$Params.activeGameName } else { "" }
    $patch = if ($Params -and $Params.patch) { $Params.patch } else { @{} }

    $settingsPath = Resolve-SettingsPath $override
    if ([string]::IsNullOrWhiteSpace($override) -and -not (Test-Path -LiteralPath $settingsPath) -and [string]::IsNullOrWhiteSpace((Find-LosslessScalingExe))) {
        throw "Lossless Scaling is not installed (LosslessScaling.exe and Settings.xml not found). Please install and launch Lossless Scaling once first."
    }

    $parentDir = Split-Path -Path $settingsPath -Parent
    if ($parentDir) { New-Item -ItemType Directory -Force -Path $parentDir | Out-Null }

    $backupCreated = $false
    $doc = New-Object System.Xml.XmlDocument
    $doc.PreserveWhitespace = $true

    if (Test-Path -LiteralPath $settingsPath) {
        $bakPath = "$settingsPath.bak"
        if (-not (Test-Path -LiteralPath $bakPath)) {
            Copy-Item -LiteralPath $settingsPath -Destination $bakPath -Force
            $backupCreated = $true
        }
        $doc.Load($settingsPath)
    } else {
        $doc.LoadXml(@"
<?xml version="1.0" encoding="utf-8"?>
<Settings>
  <Hotkey>S</Hotkey>
  <HotkeyModifierKeys>Alt Control</HotkeyModifierKeys>
  <StartMinimized>true</StartMinimized>
  <GameProfiles>
    <Profile>
      <Title>Default</Title>
      <Path></Path>
      <ScalingType>Off</ScalingType>
      <FrameGeneration>LSFG3</FrameGeneration>
      <LSFG3Mode1>FIXED</LSFG3Mode1>
      <LSFG3Multiplier>2</LSFG3Multiplier>
      <LSFG3Target>120</LSFG3Target>
      <LSFGFlowScale>100</LSFGFlowScale>
      <LSFGSize>BALANCED</LSFGSize>
      <DrawFps>true</DrawFps>
    </Profile>
  </GameProfiles>
</Settings>
"@)
    }

    $root = $doc.DocumentElement
    $gameProfilesNode = $root.SelectSingleNode("GameProfiles")
    if ($null -eq $gameProfilesNode) {
        $gameProfilesNode = $doc.CreateElement("GameProfiles")
        [void]$root.AppendChild($gameProfilesNode)
    }

    $found = Find-Profiles $doc $activeExe $activeName
    $targetProfile = $null

    if ($scope -eq "game" -and ($activeExe -or $activeName)) {
        if ($null -ne $found.Game) {
            $targetProfile = $found.Game
        } else {
            if ($null -ne $found.Default) {
                $targetProfile = $found.Default.CloneNode($true)
            } else {
                $targetProfile = $doc.CreateElement("Profile")
            }
            $titleVal = if ($activeName) { $activeName } else { [System.IO.Path]::GetFileNameWithoutExtension($activeExe) }
            Set-ChildText $doc $targetProfile @("Title", "Name") "Title" $titleVal
            Set-ChildText $doc $targetProfile @("Path", "Executable", "ExePath") "Path" $activeExe
            [void]$gameProfilesNode.AppendChild($targetProfile)
        }
    } else {
        if ($null -ne $found.Default) {
            $targetProfile = $found.Default
        } else {
            $targetProfile = $doc.CreateElement("Profile")
            Set-ChildText $doc $targetProfile @("Title") "Title" "Default"
            Set-ChildText $doc $targetProfile @("Path") "Path" ""
            [void]$gameProfilesNode.AppendChild($targetProfile)
        }
    }

    $props = $patch.PSObject.Properties
    $hasProp = { param($n) $null -ne ($props | Where-Object { $_.Name -eq $n }) }

    $effectiveFg = Normalize-FrameGen (Get-ChildText $targetProfile @("FrameGeneration", "LSFGVersion") "Off")

    if (& $hasProp "frameGeneration") {
        $fg = Normalize-FrameGen ([string]$patch.frameGeneration)
        $effectiveFg = $fg
        $xmlFgValue = switch ($fg) {
            "LSFG3" { "LSFG3" }
            "LSFG23" {
                $curFg = Get-ChildText $targetProfile @("FrameGeneration", "LSFGVersion") ""
                if ($curFg -match '(?i)^LSFG2') { $curFg } else { "LSFG2" }
            }
            default { "Off" }
        }
        Set-ChildText $doc $targetProfile @("FrameGeneration", "LSFGVersion") "FrameGeneration" $xmlFgValue
    }
    if (& $hasProp "fgMode") {
        $mode = Normalize-FgMode ([string]$patch.fgMode)
        if ($effectiveFg -eq "LSFG23") {
            $lsfg2Val = if ($mode -in @("X2", "X3", "X4")) { $mode } else { "X2" }
            Set-ChildText $doc $targetProfile @("LSFG2Mode") "LSFG2Mode" $lsfg2Val
        } else {
            if ($mode -eq "Adaptive") {
                Set-ChildText $doc $targetProfile @("LSFG3Mode1") "LSFG3Mode1" "ADAPTIVE"
            } else {
                $mult = switch ($mode) {
                    "X3"    { "3" }
                    "X4"    { "4" }
                    default { "2" }
                }
                Set-ChildText $doc $targetProfile @("LSFG3Mode1") "LSFG3Mode1" "FIXED"
                Set-ChildText $doc $targetProfile @("LSFG3Multiplier") "LSFG3Multiplier" $mult
            }
        }
    }
    if (& $hasProp "adaptiveTargetFps") {
        $fps = Parse-Int ([string]$patch.adaptiveTargetFps) 60 30 240
        Set-ChildText $doc $targetProfile @("LSFG3Target", "LSFGAdaptiveTarget", "AdaptiveTargetFps") "LSFG3Target" ([string]$fps)
    }
    if (& $hasProp "scalingType") {
        $st = Normalize-ScalingType ([string]$patch.scalingType)
        Set-ChildText $doc $targetProfile @("ScalingType", "ScaleType") "ScalingType" $st
    }
    if (& $hasProp "performanceMode") {
        $isPerf = [bool]$patch.performanceMode
        $sizeVal = if ($isPerf) { "PERFORMANCE" } else { "BALANCED" }
        Set-ChildText $doc $targetProfile @("LSFGSize") "LSFGSize" $sizeVal
        $legacyPerfNode = $targetProfile.SelectSingleNode("LSFGPerformance")
        if ($null -ne $legacyPerfNode) {
            $legacyPerfNode.InnerText = if ($isPerf) { "true" } else { "false" }
        }
    }
    if (& $hasProp "drawFps") {
        $df = if ([bool]$patch.drawFps) { "true" } else { "false" }
        Set-ChildText $doc $targetProfile @("DrawFps", "ShowFPS") "DrawFps" $df
    }
    if (& $hasProp "flowScale") {
        $fl = Parse-Int ([string]$patch.flowScale) 100 50 100
        Set-ChildText $doc $targetProfile @("LSFGFlowScale", "FlowScale") "LSFGFlowScale" ([string]$fl)
    }

    $writerSettings = New-Object System.Xml.XmlWriterSettings
    $writerSettings.Encoding = [System.Text.UTF8Encoding]::new($false)
    $writerSettings.Indent = $true
    $writer = [System.Xml.XmlWriter]::Create($settingsPath, $writerSettings)
    try {
        $doc.Save($writer)
    } finally {
        $writer.Dispose()
    }

    $updated = Get-LsStatus @{
        settingsPathOverride = $override
        activeGameExe        = $activeExe
        activeGameName       = $activeName
        scope                = $scope
    }
    return @{
        ok            = $true
        backupCreated = $backupCreated
        settingsPath  = $settingsPath
        status        = $updated
    }
}

function Parse-HotkeyToVks([string]$HotkeyStr) {
    $raw = if ([string]::IsNullOrWhiteSpace($HotkeyStr)) { "Ctrl + Alt + S" } else { $HotkeyStr }
    $parts = $raw -split '\+' | ForEach-Object { $_.Trim() } | Where-Object { $_ }
    $mods = New-Object System.Collections.Generic.List[uint16]
    [uint16]$mainVk = 0x53 # S

    foreach ($part in $parts) {
        $u = $part.ToUpperInvariant()
        switch ($u) {
            "CTRL"    { $mods.Add(0x11) }
            "CONTROL" { $mods.Add(0x11) }
            "ALT"     { $mods.Add(0x12) }
            "SHIFT"   { $mods.Add(0x10) }
            "WIN"     { $mods.Add(0x5B) }
            "INSERT"  { $mainVk = 0x2D }
            "HOME"    { $mainVk = 0x24 }
            "END"     { $mainVk = 0x23 }
            "SPACE"   { $mainVk = 0x20 }
            default {
                if ($u -match '^F([1-9]|1[0-2])$') {
                    $fn = [int]$matches[1]
                    $mainVk = [uint16](0x6F + $fn)
                } elseif ($u.Length -eq 1) {
                    $code = [int][char]$u[0]
                    if (($code -ge 0x30 -and $code -le 0x39) -or ($code -ge 0x41 -and $code -le 0x5A)) {
                        $mainVk = [uint16]$code
                    }
                }
            }
        }
    }
    return @{ Modifiers = [uint16[]]$mods.ToArray(); MainKey = $mainVk; Raw = $raw }
}

[Console]::Error.WriteLine("[lossless-scaling] worker started pid=$PID")

while ($null -ne ($line = [Console]::In.ReadLine())) {
    $line = $line.TrimStart([char]0xFEFF).Trim()
    if ([string]::IsNullOrWhiteSpace($line)) { continue }
    $req = $null
    try {
        $req = $line | ConvertFrom-Json
        $id = $req.id
        $method = [string]$req.method
        $p = $req.params

        switch ($method) {
            "getStatus" {
                $st = Get-LsStatus $p
                Send-Json @{ jsonrpc = "2.0"; id = $id; result = $st }
            }
            "saveConfig" {
                $res = Save-LsConfig $p
                Send-Json @{ jsonrpc = "2.0"; id = $id; result = $res }
            }
            "launchOrRestart" {
                $restart = if ($p -and $null -ne $p.restart) { [bool]$p.restart } else { $false }
                $exePath = Find-LosslessScalingExe
                if ([string]::IsNullOrWhiteSpace($exePath) -or -not (Test-Path -LiteralPath $exePath)) {
                    throw "LosslessScaling.exe not found in Steam libraries"
                }

                $runningProcs = @(Get-Process -Name "LosslessScaling" -ErrorAction SilentlyContinue)
                if ($restart -and $runningProcs.Count -gt 0) {
                    foreach ($rp in $runningProcs) {
                        try { [void]$rp.CloseMainWindow() } catch {}
                    }
                    Start-Sleep -Milliseconds 350
                    Get-Process -Name "LosslessScaling" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
                    Start-Sleep -Milliseconds 250
                    $runningProcs = @()
                }

                if ($runningProcs.Count -eq 0) {
                    $workDir = Split-Path -Path $exePath -Parent
                    Start-Process -FilePath $exePath -WorkingDirectory $workDir | Out-Null
                    Start-Sleep -Milliseconds 450
                }

                $nowRunning = $null -ne (Get-Process -Name "LosslessScaling" -ErrorAction SilentlyContinue | Select-Object -First 1)
                Send-Json @{
                    jsonrpc = "2.0"
                    id      = $id
                    result  = @{
                        ok          = $true
                        isRunning   = [bool]$nowRunning
                        installPath = $exePath
                        restarted   = [bool]$restart
                    }
                }
            }
            "triggerScaleHotkey" {
                $delayMs = if ($p -and $null -ne $p.delayMs) { [Math]::Max(0, [Math]::Min(2000, [int]$p.delayMs)) } else { 180 }
                $overridePath = if ($p -and $p.settingsPathOverride) { [string]$p.settingsPathOverride } else { "" }
                $hkStr = if ($p -and $p.hotkeyOverride) { [string]$p.hotkeyOverride } else { "" }
                if ([string]::IsNullOrWhiteSpace($hkStr)) {
                    $st = Get-LsStatus @{ settingsPathOverride = $overridePath }
                    $hkStr = $st.hotkey
                }

                $parsed = Parse-HotkeyToVks $hkStr
                if ($delayMs -gt 0) { Start-Sleep -Milliseconds $delayMs }
                Ensure-InputHelper
                [HaloDeckLsInput]::SendChord($parsed.Modifiers, $parsed.MainKey, 45)

                Send-Json @{
                    jsonrpc = "2.0"
                    id      = $id
                    result  = @{
                        ok       = $true
                        hotkey   = $parsed.Raw
                        delayMs  = $delayMs
                        mainVk   = [int]$parsed.MainKey
                        modCount = $parsed.Modifiers.Length
                    }
                }
            }
            default {
                Send-Json @{ jsonrpc = "2.0"; id = $id; error = @{ code = -32601; message = "Method not found: $method" } }
            }
        }
    } catch {
        [Console]::Error.WriteLine("[lossless-scaling] error: $($_.Exception.Message)")
        $errId = if ($req -and $null -ne $req.id) { $req.id } else { $null }
        Send-Json @{ jsonrpc = "2.0"; id = $errId; error = @{ code = -32000; message = $_.Exception.Message } }
    }
}

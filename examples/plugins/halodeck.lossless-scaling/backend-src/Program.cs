using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Win32;

namespace HaloDeck.Plugin.LosslessScaling;

internal static class Program
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private static readonly Regex SteamLibraryPathRegex = new(
        "\"path\"\\s+\"([^\"]+)\"",
        RegexOptions.Compiled);

    public static async Task<int> Main()
    {
        Console.Error.WriteLine($"[lossless-scaling] .NET worker started pid={Environment.ProcessId}");

        while (await Console.In.ReadLineAsync().ConfigureAwait(false) is { } rawLine)
        {
            string line = rawLine.TrimStart('\uFEFF').Trim();
            if (line.Length == 0) continue;

            string? reqId = null;
            try
            {
                using var doc = JsonDocument.Parse(line);
                var root = doc.RootElement;
                if (root.TryGetProperty("id", out var idProp) && idProp.ValueKind != JsonValueKind.Null)
                {
                    reqId = idProp.ValueKind == JsonValueKind.String ? idProp.GetString() : idProp.GetRawText();
                }

                string method = root.TryGetProperty("method", out var mProp) ? (mProp.GetString() ?? "") : "";
                JsonElement? p = root.TryGetProperty("params", out var pProp) ? pProp : null;

                object result = method switch
                {
                    "getStatus" or "getState" => GetStatus(p),
                    "saveConfig" => SaveConfig(p),
                    "launchOrRestart" => LaunchOrRestart(p),
                    "triggerScaleHotkey" or "triggerScale" => TriggerScaleHotkey(p),
                    "openSettingsFolder" => OpenSettingsFolder(p),
                    _ => throw new MissingMethodException($"Method not found: {method}")
                };

                WriteRpc(new { jsonrpc = "2.0", id = reqId, result });
            }
            catch (MissingMethodException mme)
            {
                WriteRpc(new { jsonrpc = "2.0", id = reqId, error = new { code = -32601, message = mme.Message } });
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[lossless-scaling] error: {ex.Message}");
                WriteRpc(new { jsonrpc = "2.0", id = reqId, error = new { code = -32000, message = ex.Message } });
            }
        }

        return 0;
    }

    private static LsStatus GetStatus(JsonElement? p)
    {
        string overridePath = GetString(p, "settingsPathOverride") ?? "";
        string activeExe = GetString(p, "activeGameExe") ?? "";
        string activeName = GetString(p, "activeGameName") ?? "";
        string requestedScope = GetString(p, "scope") ?? "";

        return BuildStatus(overridePath, activeExe, activeName, requestedScope);
    }

    private static LsStatus BuildStatus(string overridePath, string activeExe, string activeName, string requestedScope)
    {
        string settingsPath = ResolveSettingsPath(overridePath);
        string installPath = FindLosslessScalingExe();
        bool isRunning = IsLosslessScalingRunning();
        bool hasSettingsFile = File.Exists(settingsPath);
        bool isInstalled = !string.IsNullOrWhiteSpace(installPath) || hasSettingsFile;

        string hotkey = "Ctrl + Alt + S";
        var defaultCfg = new ProfileConfig("LSFG3", "X2", 120, "Off", false, true, 100);
        ProfileConfig? gameCfg = null;
        bool hasGameProfile = false;

        if (hasSettingsFile)
        {
            var doc = XDocument.Load(settingsPath, LoadOptions.PreserveWhitespace);
            string resolvedHk = ResolveHotkeyDisplay(doc);
            if (!string.IsNullOrWhiteSpace(resolvedHk)) hotkey = resolvedHk;

            var (defNode, gameNode) = FindProfiles(doc, activeExe, activeName);
            if (defNode is not null) defaultCfg = ExtractProfileConfig(defNode);
            if (gameNode is not null)
            {
                hasGameProfile = true;
                gameCfg = ExtractProfileConfig(gameNode);
            }
        }

        bool useGame = (requestedScope == "game" && hasGameProfile) ||
                       (string.IsNullOrWhiteSpace(requestedScope) && hasGameProfile);
        ProfileConfig active = useGame && gameCfg is not null ? gameCfg : defaultCfg;

        return new LsStatus(
            IsInstalled: isInstalled,
            IsRunning: isRunning,
            InstallPath: installPath,
            SettingsPath: settingsPath,
            HasSettingsFile: hasSettingsFile,
            Hotkey: hotkey,
            HasGameProfile: hasGameProfile,
            ActiveScope: useGame ? "game" : "default",
            FrameGeneration: active.FrameGeneration,
            FgMode: active.FgMode,
            AdaptiveTargetFps: active.AdaptiveTargetFps,
            ScalingType: active.ScalingType,
            PerformanceMode: active.PerformanceMode,
            DrawFps: active.DrawFps,
            FlowScale: active.FlowScale,
            DefaultConfig: defaultCfg,
            GameConfig: gameCfg);
    }

    private static object SaveConfig(JsonElement? p)
    {
        string overridePath = GetString(p, "settingsPathOverride") ?? "";
        string scope = GetString(p, "scope") ?? "default";
        string activeExe = GetString(p, "activeGameExe") ?? "";
        string activeName = GetString(p, "activeGameName") ?? "";
        JsonElement? patch = p is { ValueKind: JsonValueKind.Object } obj && obj.TryGetProperty("patch", out var pp) ? pp : null;

        string settingsPath = ResolveSettingsPath(overridePath);
        if (string.IsNullOrWhiteSpace(overridePath) &&
            !File.Exists(settingsPath) &&
            string.IsNullOrWhiteSpace(FindLosslessScalingExe()))
        {
            throw new InvalidOperationException(
                "Lossless Scaling is not installed (LosslessScaling.exe and Settings.xml not found). Please install and launch Lossless Scaling once first.");
        }

        string? parentDir = Path.GetDirectoryName(settingsPath);
        if (!string.IsNullOrWhiteSpace(parentDir)) Directory.CreateDirectory(parentDir);

        bool backupCreated = false;
        XDocument doc;
        if (File.Exists(settingsPath))
        {
            string bakPath = settingsPath + ".bak";
            if (!File.Exists(bakPath))
            {
                File.Copy(settingsPath, bakPath, overwrite: true);
                backupCreated = true;
            }
            doc = XDocument.Load(settingsPath, LoadOptions.PreserveWhitespace);
        }
        else
        {
            doc = XDocument.Parse("""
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
                """, LoadOptions.PreserveWhitespace);
        }

        XElement root = doc.Root ?? throw new InvalidOperationException("Invalid Settings.xml root element");
        XElement gameProfiles = root.Element("GameProfiles") ?? AppendNewElement(root, "GameProfiles");

        var (defNode, gameNode) = FindProfiles(doc, activeExe, activeName);
        XElement targetProfile;

        if (scope == "game" && (!string.IsNullOrWhiteSpace(activeExe) || !string.IsNullOrWhiteSpace(activeName)))
        {
            if (gameNode is not null)
            {
                targetProfile = gameNode;
            }
            else
            {
                targetProfile = defNode is not null ? new XElement(defNode) : new XElement("Profile");
                string titleVal = !string.IsNullOrWhiteSpace(activeName)
                    ? activeName
                    : Path.GetFileNameWithoutExtension(activeExe);
                SetChildText(targetProfile, ["Title", "Name"], "Title", titleVal);
                SetChildText(targetProfile, ["Path", "Executable", "ExePath"], "Path", activeExe);
                gameProfiles.Add(targetProfile);
            }
        }
        else
        {
            if (defNode is not null)
            {
                targetProfile = defNode;
            }
            else
            {
                targetProfile = new XElement("Profile");
                SetChildText(targetProfile, ["Title"], "Title", "Default");
                SetChildText(targetProfile, ["Path"], "Path", "");
                gameProfiles.Add(targetProfile);
            }
        }

        string effectiveFg = NormalizeFrameGen(GetChildText(targetProfile, ["FrameGeneration", "LSFGVersion"], "Off"));

        if (HasProp(patch, "frameGeneration"))
        {
            string fg = NormalizeFrameGen(GetString(patch, "frameGeneration") ?? "Off");
            effectiveFg = fg;
            string xmlFg = fg switch
            {
                "LSFG3" => "LSFG3",
                "LSFG23" => GetChildText(targetProfile, ["FrameGeneration", "LSFGVersion"], "") is { } cur &&
                            cur.StartsWith("LSFG2", StringComparison.OrdinalIgnoreCase)
                    ? cur
                    : "LSFG2",
                _ => "Off"
            };
            SetChildText(targetProfile, ["FrameGeneration", "LSFGVersion"], "FrameGeneration", xmlFg);
        }

        if (HasProp(patch, "fgMode"))
        {
            string mode = NormalizeFgMode(GetString(patch, "fgMode") ?? "X2");
            if (effectiveFg == "LSFG23")
            {
                string lsfg2Val = mode is "X2" or "X3" or "X4" ? mode : "X2";
                SetChildText(targetProfile, ["LSFG2Mode"], "LSFG2Mode", lsfg2Val);
            }
            else if (mode == "Adaptive")
            {
                SetChildText(targetProfile, ["LSFG3Mode1"], "LSFG3Mode1", "ADAPTIVE");
            }
            else
            {
                string mult = mode switch { "X3" => "3", "X4" => "4", _ => "2" };
                SetChildText(targetProfile, ["LSFG3Mode1"], "LSFG3Mode1", "FIXED");
                SetChildText(targetProfile, ["LSFG3Multiplier"], "LSFG3Multiplier", mult);
            }
        }

        if (HasProp(patch, "adaptiveTargetFps"))
        {
            int fps = Math.Clamp(GetInt(patch, "adaptiveTargetFps") ?? 60, 30, 240);
            SetChildText(targetProfile, ["LSFG3Target", "LSFGAdaptiveTarget", "AdaptiveTargetFps"], "LSFG3Target", fps.ToString());
        }

        if (HasProp(patch, "scalingType"))
        {
            string st = NormalizeScalingType(GetString(patch, "scalingType") ?? "Off");
            SetChildText(targetProfile, ["ScalingType", "ScaleType"], "ScalingType", st);
        }

        if (HasProp(patch, "performanceMode"))
        {
            bool isPerf = GetBool(patch, "performanceMode") ?? false;
            SetChildText(targetProfile, ["LSFGSize"], "LSFGSize", isPerf ? "PERFORMANCE" : "BALANCED");
            if (targetProfile.Element("LSFGPerformance") is { } legacyPerf)
            {
                legacyPerf.Value = isPerf ? "true" : "false";
            }
        }

        if (HasProp(patch, "drawFps"))
        {
            bool df = GetBool(patch, "drawFps") ?? false;
            SetChildText(targetProfile, ["DrawFps", "ShowFPS"], "DrawFps", df ? "true" : "false");
        }

        if (HasProp(patch, "flowScale"))
        {
            int flow = Math.Clamp(GetInt(patch, "flowScale") ?? 100, 50, 100);
            SetChildText(targetProfile, ["LSFGFlowScale", "FlowScale"], "LSFGFlowScale", flow.ToString());
        }

        SaveXmlAtomically(doc, settingsPath);
        LsStatus updated = BuildStatus(overridePath, activeExe, activeName, scope);
        return new { ok = true, backupCreated, settingsPath, status = updated };
    }

    private static object LaunchOrRestart(JsonElement? p)
    {
        bool restart = GetBool(p, "restart") ?? false;
        string exePath = FindLosslessScalingExe();
        if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
        {
            throw new FileNotFoundException("LosslessScaling.exe not found in Steam libraries");
        }

        var runningProcs = Process.GetProcessesByName("LosslessScaling");
        if (restart && runningProcs.Length > 0)
        {
            foreach (var rp in runningProcs)
            {
                try { rp.CloseMainWindow(); } catch { }
            }
            Thread.Sleep(350);
            foreach (var rp in Process.GetProcessesByName("LosslessScaling"))
            {
                try { if (!rp.HasExited) rp.Kill(); } catch { }
                rp.Dispose();
            }
            Thread.Sleep(250);
            runningProcs = [];
        }

        if (runningProcs.Length == 0)
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = exePath,
                WorkingDirectory = Path.GetDirectoryName(exePath) ?? "",
                UseShellExecute = true
            });
            Thread.Sleep(450);
        }

        foreach (var rp in runningProcs) rp.Dispose();
        return new { ok = true, isRunning = IsLosslessScalingRunning(), installPath = exePath, restarted = restart };
    }

    private static object TriggerScaleHotkey(JsonElement? p)
    {
        int delayMs = Math.Clamp(GetInt(p, "delayMs") ?? 180, 0, 2000);
        string overridePath = GetString(p, "settingsPathOverride") ?? "";
        string hkStr = GetString(p, "hotkeyOverride") ?? "";
        if (string.IsNullOrWhiteSpace(hkStr))
        {
            hkStr = BuildStatus(overridePath, "", "", "").Hotkey;
        }

        var (mods, mainVk, normalizedRaw) = ParseHotkeyToVks(hkStr);
        if (delayMs > 0) Thread.Sleep(delayMs);
        Win32SendInput.SendChord(mods, mainVk, 45);
        return new { ok = true, hotkey = normalizedRaw, delayMs, mainVk = (int)mainVk, modCount = mods.Length };
    }

    private static object OpenSettingsFolder(JsonElement? p)
    {
        string overridePath = GetString(p, "settingsPathOverride") ?? "";
        string settingsPath = ResolveSettingsPath(overridePath);
        string? dir = Path.GetDirectoryName(settingsPath);
        if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir))
        {
            throw new DirectoryNotFoundException($"Lossless Scaling settings directory not found: {dir}");
        }
        Process.Start(new ProcessStartInfo("explorer.exe", dir) { UseShellExecute = true });
        return new { ok = true, path = dir };
    }

    private static void SaveXmlAtomically(XDocument doc, string targetPath)
    {
        string tmpPath = targetPath + ".tmp";
        var settings = new XmlWriterSettings
        {
            Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            Indent = true
        };
        using (var writer = XmlWriter.Create(tmpPath, settings))
        {
            doc.Save(writer);
        }
        File.Move(tmpPath, targetPath, overwrite: true);
    }

    private static string ResolveSettingsPath(string overridePath)
    {
        if (!string.IsNullOrWhiteSpace(overridePath)) return overridePath;
        string? customLocal = Environment.GetEnvironmentVariable("HALODECK_LS_LOCALAPPDATA");
        string localAppData = !string.IsNullOrWhiteSpace(customLocal)
            ? customLocal
            : Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(localAppData, "Lossless Scaling", "Settings.xml");
    }

    private static bool IsLosslessScalingRunning()
    {
        if (Environment.GetEnvironmentVariable("HALODECK_LS_MOCK_MISSING") == "1") return false;
        var procs = Process.GetProcessesByName("LosslessScaling");
        bool any = procs.Length > 0;
        foreach (var pr in procs) pr.Dispose();
        return any;
    }

    private static string FindLosslessScalingExe()
    {
        if (Environment.GetEnvironmentVariable("HALODECK_LS_MOCK_MISSING") == "1") return "";

        foreach (var proc in Process.GetProcessesByName("LosslessScaling"))
        {
            try
            {
                string? fileName = proc.MainModule?.FileName;
                if (!string.IsNullOrWhiteSpace(fileName) && File.Exists(fileName)) return fileName;
            }
            catch { }
            finally { proc.Dispose(); }
        }

        var steamRoots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
            if (key?.GetValue("SteamPath") is string reg && !string.IsNullOrWhiteSpace(reg))
            {
                steamRoots.Add(reg.Replace('/', '\\'));
            }
        }
        catch { }

        foreach (string candidate in new[] { @"C:\Program Files (x86)\Steam", @"C:\Steam", @"D:\Steam", @"E:\Steam" })
        {
            if (Directory.Exists(candidate)) steamRoots.Add(candidate);
        }

        var libraryRoots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string sr in steamRoots)
        {
            libraryRoots.Add(sr);
            string vdf = Path.Combine(sr, "steamapps", "libraryfolders.vdf");
            if (!File.Exists(vdf)) continue;
            try
            {
                string raw = File.ReadAllText(vdf);
                foreach (Match m in SteamLibraryPathRegex.Matches(raw))
                {
                    string lib = m.Groups[1].Value.Replace(@"\\", @"\");
                    if (!string.IsNullOrWhiteSpace(lib)) libraryRoots.Add(lib);
                }
            }
            catch { }
        }

        foreach (string lib in libraryRoots)
        {
            string exe = Path.Combine(lib, "steamapps", "common", "Lossless Scaling", "LosslessScaling.exe");
            if (File.Exists(exe)) return exe;
        }
        return "";
    }

    private static string ResolveHotkeyDisplay(XDocument doc)
    {
        XElement? root = doc.Root;
        string hkRaw = GetChildText(root, ["Hotkey", "ScaleHotkey"], "");
        string modsRaw = GetChildText(root, ["HotkeyModifierKeys"], "");

        if (hkRaw.Contains('+'))
        {
            var parts = hkRaw.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            return string.Join(" + ", parts);
        }

        bool hasCtrl = false, hasAlt = false, hasShift = false, hasWin = false;
        if (!string.IsNullOrWhiteSpace(modsRaw))
        {
            foreach (string tok in Regex.Split(modsRaw, @"[\s,+]+").Where(s => !string.IsNullOrWhiteSpace(s)))
            {
                switch (tok.Trim().ToUpperInvariant())
                {
                    case "CTRL" or "CONTROL": hasCtrl = true; break;
                    case "ALT" or "MENU": hasAlt = true; break;
                    case "SHIFT": hasShift = true; break;
                    case "WIN" or "WINDOWS" or "LWIN": hasWin = true; break;
                }
            }
        }

        var ordered = new List<string>();
        if (hasCtrl) ordered.Add("Ctrl");
        if (hasAlt) ordered.Add("Alt");
        if (hasShift) ordered.Add("Shift");
        if (hasWin) ordered.Add("Win");

        if (!string.IsNullOrWhiteSpace(hkRaw)) ordered.Add(hkRaw.Trim());
        else if (ordered.Count == 0) return "Ctrl + Alt + S";

        return string.Join(" + ", ordered);
    }

    private static (XElement? Default, XElement? Game) FindProfiles(XDocument doc, string activeExe, string activeName)
    {
        XElement? defaultProf = null;
        XElement? gameProf = null;
        var profiles = doc.Root?.Element("GameProfiles")?.Elements("Profile").ToList()
                       ?? doc.Descendants("Profile").ToList();
        string exeLeaf = string.IsNullOrWhiteSpace(activeExe) ? "" : Path.GetFileName(activeExe);

        foreach (var prof in profiles)
        {
            string title = GetChildText(prof, ["Title", "Name"], "");
            string pathVal = GetChildText(prof, ["Path", "Executable", "ExePath"], "");
            bool isDefaultTitle = title.Equals("Default", StringComparison.OrdinalIgnoreCase) || title == "默认";

            if (defaultProf is null && (isDefaultTitle || string.IsNullOrWhiteSpace(pathVal)))
            {
                defaultProf = prof;
            }

            if (!string.IsNullOrWhiteSpace(activeExe) || !string.IsNullOrWhiteSpace(activeName))
            {
                string pathLeaf = string.IsNullOrWhiteSpace(pathVal) ? "" : Path.GetFileName(pathVal);
                bool matchExe = !string.IsNullOrWhiteSpace(activeExe) && !string.IsNullOrWhiteSpace(pathVal) &&
                                (pathVal.Equals(activeExe, StringComparison.OrdinalIgnoreCase) ||
                                 (!string.IsNullOrWhiteSpace(exeLeaf) && pathLeaf.Equals(exeLeaf, StringComparison.OrdinalIgnoreCase)));
                bool matchTitle = !string.IsNullOrWhiteSpace(activeName) && title.Equals(activeName, StringComparison.OrdinalIgnoreCase);
                if (matchExe || matchTitle) gameProf = prof;
            }
        }

        defaultProf ??= profiles.FirstOrDefault();
        return (defaultProf, gameProf);
    }

    private static ProfileConfig ExtractProfileConfig(XElement prof)
    {
        string fgNorm = NormalizeFrameGen(GetChildText(prof, ["FrameGeneration", "LSFGVersion"], "Off"));
        string modeNorm;

        if (fgNorm == "LSFG23")
        {
            modeNorm = NormalizeFgMode(GetChildText(prof, ["LSFG2Mode", "LSFGMode", "FrameGenerationMode"], "X2"));
        }
        else
        {
            string mode1 = GetChildText(prof, ["LSFG3Mode1"], "");
            if (!string.IsNullOrWhiteSpace(mode1))
            {
                modeNorm = mode1.Equals("ADAPTIVE", StringComparison.OrdinalIgnoreCase)
                    ? "Adaptive"
                    : $"X{ParseInt(GetChildText(prof, ["LSFG3Multiplier"], "2"), 2, 2, 4)}";
            }
            else
            {
                modeNorm = NormalizeFgMode(GetChildText(prof, ["LSFG3Mode", "LSFGMode", "LSFG2Mode", "FrameGenerationMode"], "X2"));
            }
        }

        int targetFps = ParseInt(GetChildText(prof, ["LSFG3Target", "LSFGAdaptiveTarget", "AdaptiveTargetFps"], "60"), 60, 30, 240);
        string scaling = NormalizeScalingType(GetChildText(prof, ["ScalingType", "ScaleType"], "Off"));

        string sizeVal = GetChildText(prof, ["LSFGSize"], "");
        bool perfMode = !string.IsNullOrWhiteSpace(sizeVal)
            ? sizeVal.Equals("PERFORMANCE", StringComparison.OrdinalIgnoreCase)
            : ParseBool(GetChildText(prof, ["LSFGPerformance", "PerformanceMode"], "false"), false);

        bool drawFps = ParseBool(GetChildText(prof, ["DrawFps", "ShowFPS"], "false"), false);
        int flowScale = ParseInt(GetChildText(prof, ["LSFGFlowScale", "FlowScale"], "100"), 100, 25, 100);

        return new ProfileConfig(fgNorm, modeNorm, targetFps, scaling, perfMode, drawFps, flowScale);
    }

    private static (ushort[] Modifiers, ushort MainKey, string Raw) ParseHotkeyToVks(string hotkeyStr)
    {
        string raw = string.IsNullOrWhiteSpace(hotkeyStr) ? "Ctrl + Alt + S" : hotkeyStr;
        var mods = new List<ushort>();
        ushort mainVk = 0x53;

        foreach (string part in raw.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string u = part.ToUpperInvariant();
            switch (u)
            {
                case "CTRL" or "CONTROL": mods.Add(0x11); break;
                case "ALT" or "MENU": mods.Add(0x12); break;
                case "SHIFT": mods.Add(0x10); break;
                case "WIN" or "WINDOWS" or "LWIN": mods.Add(0x5B); break;
                case "INSERT": mainVk = 0x2D; break;
                case "HOME": mainVk = 0x24; break;
                case "END": mainVk = 0x23; break;
                case "SPACE": mainVk = 0x20; break;
                default:
                    var fm = Regex.Match(u, @"^F([1-9]|1[0-2])$");
                    if (fm.Success) mainVk = (ushort)(0x6F + int.Parse(fm.Groups[1].Value));
                    else if (u.Length == 1 && ((u[0] >= '0' && u[0] <= '9') || (u[0] >= 'A' && u[0] <= 'Z'))) mainVk = u[0];
                    break;
            }
        }

        return (mods.ToArray(), mainVk, raw);
    }

    private static string GetChildText(XElement? parent, string[] names, string fallback)
    {
        if (parent is null) return fallback;
        foreach (string n in names)
        {
            if (parent.Element(n) is { } el && !string.IsNullOrWhiteSpace(el.Value)) return el.Value.Trim();
        }
        return fallback;
    }

    private static void SetChildText(XElement parent, string[] candidateNames, string canonicalName, string value)
    {
        foreach (string n in candidateNames)
        {
            if (parent.Element(n) is { } existing)
            {
                existing.Value = value;
                return;
            }
        }
        parent.Add(new XElement(canonicalName, value));
    }

    private static XElement AppendNewElement(XElement parent, string name)
    {
        var el = new XElement(name);
        parent.Add(el);
        return el;
    }

    private static string NormalizeFrameGen(string raw)
    {
        string v = raw.Trim();
        if (v.StartsWith("LSFG3", StringComparison.OrdinalIgnoreCase)) return "LSFG3";
        if (v.StartsWith("LSFG2", StringComparison.OrdinalIgnoreCase)) return "LSFG23";
        return "Off";
    }

    private static string NormalizeFgMode(string raw)
    {
        string v = raw.Trim();
        if (v.Contains("adaptive", StringComparison.OrdinalIgnoreCase)) return "Adaptive";
        if (v.Equals("X4", StringComparison.OrdinalIgnoreCase) || v == "4") return "X4";
        if (v.Equals("X3", StringComparison.OrdinalIgnoreCase) || v == "3") return "X3";
        return "X2";
    }

    private static string NormalizeScalingType(string raw) => raw.Trim().ToUpperInvariant() switch
    {
        "LS1" => "LS1",
        var s when s.StartsWith("FSR", StringComparison.Ordinal) => "FSR",
        "NIS" => "NIS",
        "INTEGER" => "Integer",
        _ => "Off"
    };

    private static bool ParseBool(string raw, bool fallback) => raw.Trim().ToLowerInvariant() switch
    {
        "true" or "1" => true,
        "false" or "0" => false,
        _ => fallback
    };

    private static int ParseInt(string raw, int fallback, int min, int max) =>
        int.TryParse(raw.Trim(), out int n) ? Math.Clamp(n, min, max) : fallback;

    private static void WriteRpc(object payload)
    {
        Console.Out.WriteLine(JsonSerializer.Serialize(payload, JsonOpts));
        Console.Out.Flush();
    }

    private static bool HasProp(JsonElement? el, string prop) =>
        el is { ValueKind: JsonValueKind.Object } obj && obj.TryGetProperty(prop, out _);

    private static string? GetString(JsonElement? el, string prop) =>
        el is { ValueKind: JsonValueKind.Object } obj && obj.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.String
            ? v.GetString()
            : null;

    private static bool? GetBool(JsonElement? el, string prop) =>
        el is { ValueKind: JsonValueKind.Object } obj && obj.TryGetProperty(prop, out var v) && v.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? v.GetBoolean()
            : null;

    private static int? GetInt(JsonElement? el, string prop) =>
        el is { ValueKind: JsonValueKind.Object } obj && obj.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out int n)
            ? n
            : null;

    private sealed record ProfileConfig(
        string FrameGeneration,
        string FgMode,
        int AdaptiveTargetFps,
        string ScalingType,
        bool PerformanceMode,
        bool DrawFps,
        int FlowScale);

    private sealed record LsStatus(
        bool IsInstalled,
        bool IsRunning,
        string InstallPath,
        string SettingsPath,
        bool HasSettingsFile,
        string Hotkey,
        bool HasGameProfile,
        string ActiveScope,
        string FrameGeneration,
        string FgMode,
        int AdaptiveTargetFps,
        string ScalingType,
        bool PerformanceMode,
        bool DrawFps,
        int FlowScale,
        ProfileConfig DefaultConfig,
        ProfileConfig? GameConfig);

    private static class Win32SendInput
    {
        private const uint INPUT_KEYBOARD = 1;
        private const uint KEYEVENTF_KEYUP = 0x0002;

        [StructLayout(LayoutKind.Sequential)]
        private struct INPUT { public uint type; public InputUnion u; }

        [StructLayout(LayoutKind.Explicit)]
        private struct InputUnion
        {
            [FieldOffset(0)] public KEYBDINPUT ki;
            [FieldOffset(0)] public MOUSEINPUT mi;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public nuint dwExtraInfo; }

        [StructLayout(LayoutKind.Sequential)]
        private struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public nuint dwExtraInfo; }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

        public static void SendChord(ushort[] modifiers, ushort mainKey, int holdMs)
        {
            var down = new INPUT[modifiers.Length + 1];
            for (int i = 0; i < modifiers.Length; i++)
            {
                down[i].type = INPUT_KEYBOARD;
                down[i].u.ki.wVk = modifiers[i];
            }
            down[modifiers.Length].type = INPUT_KEYBOARD;
            down[modifiers.Length].u.ki.wVk = mainKey;
            SendInput((uint)down.Length, down, Marshal.SizeOf<INPUT>());

            Thread.Sleep(Math.Clamp(holdMs, 20, 250));

            var up = new INPUT[modifiers.Length + 1];
            up[0].type = INPUT_KEYBOARD;
            up[0].u.ki.wVk = mainKey;
            up[0].u.ki.dwFlags = KEYEVENTF_KEYUP;
            for (int i = 0; i < modifiers.Length; i++)
            {
                up[i + 1].type = INPUT_KEYBOARD;
                up[i + 1].u.ki.wVk = modifiers[modifiers.Length - 1 - i];
                up[i + 1].u.ki.dwFlags = KEYEVENTF_KEYUP;
            }
            SendInput((uint)up.Length, up, Marshal.SizeOf<INPUT>());
        }
    }
}

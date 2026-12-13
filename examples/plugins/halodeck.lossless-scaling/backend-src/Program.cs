using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Win32;

namespace HaloDeck.Plugin.LosslessScaling;

public static class Program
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
                    "stopScaling" or "stopScale" => StopScaling(p),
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
        bool isScaling = isRunning && IsLosslessScalingActivelyScaling();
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
            IsScaling: isScaling,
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

    private static readonly HashSet<string> BlockedForegroundProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "HaloDeck",
        "LosslessScaling",
        "explorer",
        "SearchHost",
        "SearchApp",
        "StartMenuExperienceHost",
        "ShellExperienceHost",
        "TextInputHost",
        "TabTip",
        "LockApp"
    };

    private static readonly HashSet<string> BlockedForegroundClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Progman",
        "WorkerW",
        "Shell_TrayWnd",
        "Shell_SecondaryTrayWnd",
        "NotifyIconOverflowWindow",
        "Windows.UI.Core.CoreWindow",
        "IPTip_Main_Window"
    };

    public static (bool Allowed, string Reason) ClassifyForegroundTarget(string? processName, string? className)
    {
        if (!string.IsNullOrWhiteSpace(className) && BlockedForegroundClasses.Contains(className.Trim()))
        {
            return (false, "desktop_shell");
        }

        if (string.IsNullOrWhiteSpace(processName))
        {
            return (true, "ok");
        }

        string clean = processName.Trim();
        if (clean.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            clean = clean[..^4];
        }

        if (clean.Equals("HaloDeck", StringComparison.OrdinalIgnoreCase))
        {
            return (false, "halodeck_window");
        }

        if (clean.Equals("LosslessScaling", StringComparison.OrdinalIgnoreCase))
        {
            return (false, "lossless_window");
        }

        if (BlockedForegroundProcesses.Contains(clean))
        {
            return (false, "desktop_shell");
        }

        return (true, "ok");
    }

    private static object LaunchOrRestart(JsonElement? p)
    {
        bool restart = GetBool(p, "restart") ?? false;
        bool minimizeAfterStart = GetBool(p, "minimizeAfterStart") ?? true;
        int waitReadyMs = Math.Clamp(GetInt(p, "waitReadyMs") ?? 4500, 500, 10000);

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
            foreach (var rp in runningProcs) rp.Dispose();
            runningProcs = [];
        }

        bool startedNew = false;
        if (runningProcs.Length == 0)
        {
            string workDir = Path.GetDirectoryName(exePath) ?? "";
            if (!Win32Native.TryStartDetached(exePath, workDir, startMinimized: minimizeAfterStart))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = exePath,
                    WorkingDirectory = workDir,
                    UseShellExecute = true,
                    WindowStyle = minimizeAfterStart ? ProcessWindowStyle.Minimized : ProcessWindowStyle.Normal
                });
            }
            startedNew = true;
        }

        foreach (var rp in runningProcs) rp.Dispose();

        bool ready = WaitForLosslessScalingReady(waitReadyMs, minimizeAfterStart && startedNew, out bool isRunning, out bool lsElevated);
        return new
        {
            ok = true,
            isRunning,
            ready,
            lsElevated,
            installPath = exePath,
            restarted = restart
        };
    }

    private static bool WaitForLosslessScalingReady(
        int timeoutMs,
        bool minimizeWindowIfShown,
        out bool isRunning,
        out bool lsElevated)
    {
        isRunning = false;
        lsElevated = false;
        var sw = Stopwatch.StartNew();
        bool sawWindowOrIdle = false;

        while (sw.ElapsedMilliseconds < timeoutMs)
        {
            var procs = Process.GetProcessesByName("LosslessScaling");
            try
            {
                if (procs.Length > 0)
                {
                    isRunning = true;
                    foreach (var proc in procs)
                    {
                        try
                        {
                            if (proc.HasExited) continue;
                            if (Win32Native.IsProcessElevated(proc.Id))
                            {
                                lsElevated = true;
                            }

                            try { proc.Refresh(); } catch { }
                            nint hwnd = 0;
                            try { hwnd = proc.MainWindowHandle; } catch { }
                            if (hwnd == 0)
                            {
                                hwnd = Win32Native.FindTopLevelWindowForPid(proc.Id);
                            }

                            if (hwnd != 0)
                            {
                                sawWindowOrIdle = true;
                                try { proc.WaitForInputIdle(300); } catch { }
                                // Give WPF SourceInitialized/Loaded time to finish RegisterHotKey
                                Thread.Sleep(400);
                                if (minimizeWindowIfShown)
                                {
                                    Win32Native.MinimizeWindowNoActivate(hwnd);
                                }
                                return true;
                            }

                            try
                            {
                                if (proc.WaitForInputIdle(120) && sw.ElapsedMilliseconds >= 1200)
                                {
                                    // Running minimized to system tray (no visible top-level window)
                                    sawWindowOrIdle = true;
                                    Thread.Sleep(300);
                                    return true;
                                }
                            }
                            catch
                            {
                                // Elevated process or no message queue yet
                                if (sw.ElapsedMilliseconds >= 1600)
                                {
                                    sawWindowOrIdle = true;
                                    return true;
                                }
                            }
                        }
                        catch { }
                    }
                }
            }
            finally
            {
                foreach (var pr in procs) pr.Dispose();
            }

            Thread.Sleep(100);
        }

        isRunning = IsLosslessScalingRunning();
        return sawWindowOrIdle || isRunning;
    }

    public static bool IsScalingOverlayWindowClass(string? className)
    {
        if (string.IsNullOrWhiteSpace(className)) return false;
        string clean = className.Trim();
        return clean.Equals("LosslessScaling", StringComparison.OrdinalIgnoreCase) ||
               clean.Equals("LosslessScalingBlk", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsLosslessScalingActivelyScaling()
    {
        if (Environment.GetEnvironmentVariable("HALODECK_LS_MOCK_MISSING") == "1") return false;
        var procs = Process.GetProcessesByName("LosslessScaling");
        if (procs.Length == 0) return false;

        var pids = new HashSet<int>();
        try
        {
            foreach (var pr in procs)
            {
                try
                {
                    if (!pr.HasExited) pids.Add(pr.Id);
                }
                catch { }
            }
        }
        finally
        {
            foreach (var pr in procs) pr.Dispose();
        }

        if (pids.Count == 0) return false;
        return Win32Native.HasVisibleWindowMatchingClass(pids, IsScalingOverlayWindowClass);
    }

    private static object TriggerScaleHotkey(JsonElement? p)
    {
        int delayMs = Math.Clamp(GetInt(p, "delayMs") ?? 120, 0, 2000);
        string overridePath = GetString(p, "settingsPathOverride") ?? "";
        string hkStr = GetString(p, "hotkeyOverride") ?? "";
        string mode = (GetString(p, "mode") ?? "toggle").Trim().ToLowerInvariant();
        bool requireValidForeground = GetBool(p, "requireValidForeground") ?? true;

        if (!IsLosslessScalingRunning())
        {
            throw new InvalidOperationException("Lossless Scaling 未运行，请先启动小黄鸭后再触发补帧。");
        }

        if (IsLosslessScalingElevated() && !Win32Native.IsCurrentProcessElevated())
        {
            throw new InvalidOperationException(
                "小黄鸭正以管理员权限运行，而 HaloDeck 当前为普通权限，Windows 安全策略 (UIPI) 会拦截补帧热键。请以管理员身份运行 HaloDeck，或关闭小黄鸭的「以管理员身份启动」。");
        }

        if (string.IsNullOrWhiteSpace(hkStr))
        {
            hkStr = BuildStatus(overridePath, "", "", "").Hotkey;
        }

        var (mods, mainVk, normalizedRaw) = ParseHotkeyToVks(hkStr);
        if (mode == "start" && IsLosslessScalingActivelyScaling())
        {
            return new
            {
                ok = true,
                alreadyScaling = true,
                isScaling = true,
                hotkey = normalizedRaw,
                delayMs,
                mainVk = (int)mainVk,
                modCount = mods.Length,
                targetPid = 0,
                targetProcess = ""
            };
        }

        if (delayMs > 0) Thread.Sleep(delayMs);

        int fgPid = 0;
        string fgProcName = "";
        if (requireValidForeground)
        {
            nint fgHwnd = Win32Native.GetForegroundWindow();
            if (fgHwnd == 0)
            {
                throw new InvalidOperationException("当前没有活动的游戏前台窗口，已取消发送补帧热键，请先切回游戏窗口。");
            }

            Win32Native.GetWindowThreadProcessId(fgHwnd, out uint uPid);
            fgPid = (int)uPid;
            fgProcName = Win32Native.TryGetProcessName(fgPid);
            string fgClass = Win32Native.GetWindowClassName(fgHwnd);
            var (allowed, reason) = ClassifyForegroundTarget(fgProcName, fgClass);
            if (!allowed)
            {
                string msg = reason switch
                {
                    "halodeck_window" => "当前前台窗口仍为 HaloDeck，已拦截补帧热键以防止误缩放侧边栏，请先切回游戏窗口。",
                    "lossless_window" => "当前前台窗口是小黄鸭自身，无法直接对其补帧，请先切回游戏窗口。",
                    _ => "当前前台为系统桌面/任务栏而非游戏窗口，请先切回游戏后再触发补帧。"
                };
                throw new InvalidOperationException(msg);
            }
        }

        bool sent = Win32SendInput.SendChord(mods, mainVk, 55);
        if (!sent)
        {
            throw new InvalidOperationException("发送补帧热键被 Windows 拦截（请检查管理员权限是否一致）。");
        }

        Thread.Sleep(280);
        bool isScalingAfter = IsLosslessScalingActivelyScaling();

        return new
        {
            ok = true,
            hotkey = normalizedRaw,
            delayMs,
            mainVk = (int)mainVk,
            modCount = mods.Length,
            targetPid = fgPid,
            targetProcess = fgProcName,
            isScaling = isScalingAfter
        };
    }

    private static object StopScaling(JsonElement? p)
    {
        int delayMs = Math.Clamp(GetInt(p, "delayMs") ?? 90, 0, 2000);
        string overridePath = GetString(p, "settingsPathOverride") ?? "";
        string hkStr = GetString(p, "hotkeyOverride") ?? "";

        if (!IsLosslessScalingRunning())
        {
            return new { ok = true, alreadyStopped = true, isScaling = false, hotkey = "" };
        }

        if (!IsLosslessScalingActivelyScaling())
        {
            return new { ok = true, alreadyStopped = true, isScaling = false, hotkey = "" };
        }

        if (IsLosslessScalingElevated() && !Win32Native.IsCurrentProcessElevated())
        {
            throw new InvalidOperationException(
                "小黄鸭正以管理员权限运行，当前 HaloDeck 为普通权限，无法发送停止热键。请以管理员身份运行 HaloDeck，或按键盘快捷键关闭。");
        }

        if (string.IsNullOrWhiteSpace(hkStr))
        {
            hkStr = BuildStatus(overridePath, "", "", "").Hotkey;
        }

        var (mods, mainVk, normalizedRaw) = ParseHotkeyToVks(hkStr);
        if (delayMs > 0) Thread.Sleep(delayMs);

        // Re-check right before firing so we NEVER accidentally start scaling if the user just stopped it manually
        if (!IsLosslessScalingActivelyScaling())
        {
            return new { ok = true, alreadyStopped = true, isScaling = false, hotkey = normalizedRaw };
        }

        bool sent = Win32SendInput.SendChord(mods, mainVk, 55);
        if (!sent)
        {
            throw new InvalidOperationException("发送停止补帧热键被 Windows 拦截（请检查管理员权限是否一致）。");
        }

        Thread.Sleep(280);
        bool stillScaling = IsLosslessScalingActivelyScaling();
        return new
        {
            ok = true,
            stopped = !stillScaling,
            isScaling = stillScaling,
            hotkey = normalizedRaw
        };
    }

    private static bool IsLosslessScalingElevated()
    {
        var procs = Process.GetProcessesByName("LosslessScaling");
        try
        {
            foreach (var proc in procs)
            {
                try
                {
                    if (!proc.HasExited && Win32Native.IsProcessElevated(proc.Id))
                    {
                        return true;
                    }
                }
                catch { }
            }
            return false;
        }
        finally
        {
            foreach (var pr in procs) pr.Dispose();
        }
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
        bool IsScaling,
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

    private static class Win32Native
    {
        private const uint CREATE_NEW_PROCESS_GROUP = 0x00000200;
        private const uint CREATE_BREAKAWAY_FROM_JOB = 0x01000000;
        private const uint STARTF_USESHOWWINDOW = 0x00000001;
        private const short SW_SHOWNORMAL = 1;
        private const short SW_MINIMIZE = 6;
        private const short SW_SHOWMINNOACTIVE = 7;
        private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
        private const uint TOKEN_QUERY = 0x0008;
        private const int TokenElevation = 20;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct STARTUPINFO
        {
            public uint cb;
            public string? lpReserved;
            public string? lpDesktop;
            public string? lpTitle;
            public uint dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
            public short wShowWindow, cbReserved2;
            public nint lpReserved2, hStdInput, hStdOutput, hStdError;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PROCESS_INFORMATION
        {
            public nint hProcess;
            public nint hThread;
            public uint dwProcessId;
            public uint dwThreadId;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct TOKEN_ELEVATION
        {
            public uint TokenIsElevated;
        }

        private delegate bool EnumWindowsProc(nint hWnd, nint lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CreateProcessW(
            string? lpApplicationName,
            StringBuilder? lpCommandLine,
            nint lpProcessAttributes,
            nint lpThreadAttributes,
            [MarshalAs(UnmanagedType.Bool)] bool bInheritHandles,
            uint dwCreationFlags,
            nint lpEnvironment,
            string? lpCurrentDirectory,
            ref STARTUPINFO lpStartupInfo,
            out PROCESS_INFORMATION lpProcessInformation);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern nint OpenProcess(uint dwDesiredAccess, [MarshalAs(UnmanagedType.Bool)] bool bInheritHandle, uint dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern nint GetCurrentProcess();

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CloseHandle(nint hObject);

        [DllImport("advapi32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool OpenProcessToken(nint processHandle, uint desiredAccess, out nint tokenHandle);

        [DllImport("advapi32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetTokenInformation(
            nint tokenHandle,
            int tokenInformationClass,
            out TOKEN_ELEVATION tokenInformation,
            uint tokenInformationLength,
            out uint returnLength);

        [DllImport("user32.dll")]
        public static extern nint GetForegroundWindow();

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(nint hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassNameW(nint hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ShowWindow(nint hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, nint lParam);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsWindowVisible(nint hWnd);

        [DllImport("user32.dll")]
        private static extern nint GetWindow(nint hWnd, uint uCmd);

        public static bool TryStartDetached(string exePath, string workingDir, bool startMinimized)
        {
            var si = new STARTUPINFO
            {
                cb = (uint)Marshal.SizeOf<STARTUPINFO>(),
                dwFlags = STARTF_USESHOWWINDOW,
                wShowWindow = startMinimized ? SW_SHOWMINNOACTIVE : SW_SHOWNORMAL
            };

            var cmdLine = new StringBuilder($"\"{exePath}\"");
            if (CreateProcessW(
                exePath,
                cmdLine,
                0,
                0,
                bInheritHandles: false,
                dwCreationFlags: CREATE_BREAKAWAY_FROM_JOB | CREATE_NEW_PROCESS_GROUP,
                lpEnvironment: 0,
                lpCurrentDirectory: string.IsNullOrWhiteSpace(workingDir) ? null : workingDir,
                ref si,
                out var pi))
            {
                if (pi.hThread != 0) CloseHandle(pi.hThread);
                if (pi.hProcess != 0) CloseHandle(pi.hProcess);
                return true;
            }

            return false;
        }

        public static void MinimizeWindowNoActivate(nint hwnd)
        {
            if (hwnd == 0) return;
            try
            {
                ShowWindow(hwnd, SW_SHOWMINNOACTIVE);
                ShowWindow(hwnd, SW_MINIMIZE);
            }
            catch { }
        }

        public static bool HasVisibleWindowMatchingClass(HashSet<int> pids, Func<string?, bool> predicate)
        {
            if (pids.Count == 0) return false;
            bool matched = false;
            try
            {
                EnumWindows((h, _) =>
                {
                    GetWindowThreadProcessId(h, out uint wPid);
                    if (!pids.Contains((int)wPid)) return true;
                    if (!IsWindowVisible(h)) return true;
                    string cls = GetWindowClassName(h);
                    if (predicate(cls))
                    {
                        matched = true;
                        return false;
                    }
                    return true;
                }, 0);
            }
            catch { }
            return matched;
        }

        public static nint FindTopLevelWindowForPid(int pid)
        {
            if (pid <= 0) return 0;
            nint found = 0;
            try
            {
                EnumWindows((h, _) =>
                {
                    GetWindowThreadProcessId(h, out uint wPid);
                    if ((int)wPid != pid) return true;
                    if (GetWindow(h, 4 /* GW_OWNER */) != 0) return true;
                    if (IsWindowVisible(h))
                    {
                        found = h;
                        return false;
                    }
                    return true;
                }, 0);
            }
            catch { }
            return found;
        }

        public static string GetWindowClassName(nint hwnd)
        {
            if (hwnd == 0) return "";
            try
            {
                var sb = new StringBuilder(128);
                int len = GetClassNameW(hwnd, sb, sb.Capacity);
                return len > 0 ? sb.ToString(0, len) : "";
            }
            catch
            {
                return "";
            }
        }

        public static string TryGetProcessName(int pid)
        {
            if (pid <= 0) return "";
            try
            {
                using var proc = Process.GetProcessById(pid);
                return proc.ProcessName ?? "";
            }
            catch
            {
                return "";
            }
        }

        public static bool IsCurrentProcessElevated() => IsProcessHandleElevated(GetCurrentProcess());

        public static bool IsProcessElevated(int pid)
        {
            if (pid <= 0) return false;
            nint hProc = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)pid);
            if (hProc == 0)
            {
                // ERROR_ACCESS_DENIED (5) when querying another process from standard token typically implies elevation/PPL
                return Marshal.GetLastWin32Error() == 5;
            }
            try
            {
                return IsProcessHandleElevated(hProc);
            }
            finally
            {
                CloseHandle(hProc);
            }
        }

        private static bool IsProcessHandleElevated(nint hProc)
        {
            if (hProc == 0) return false;
            if (!OpenProcessToken(hProc, TOKEN_QUERY, out nint hToken))
            {
                return false;
            }
            try
            {
                return GetTokenInformation(
                    hToken,
                    TokenElevation,
                    out TOKEN_ELEVATION elev,
                    (uint)Marshal.SizeOf<TOKEN_ELEVATION>(),
                    out _) && elev.TokenIsElevated != 0;
            }
            finally
            {
                CloseHandle(hToken);
            }
        }
    }

    private static class Win32SendInput
    {
        private const uint INPUT_KEYBOARD = 1;
        private const uint KEYEVENTF_EXTENDEDKEY = 0x0001;
        private const uint KEYEVENTF_KEYUP = 0x0002;
        private const uint MAPVK_VK_TO_VSC = 0;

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

        [DllImport("user32.dll")]
        private static extern uint MapVirtualKeyW(uint uCode, uint uMapType);

        private static bool IsExtendedVk(ushort vk) =>
            vk is 0x2D or 0x24 or 0x23 or 0x21 or 0x22 or 0x2E or 0x5B or 0x5C or 0xA3 or 0xA5;

        private static INPUT MakeKeyInput(ushort vk, bool keyUp)
        {
            uint flags = keyUp ? KEYEVENTF_KEYUP : 0;
            if (IsExtendedVk(vk)) flags |= KEYEVENTF_EXTENDEDKEY;
            ushort scan = (ushort)(MapVirtualKeyW(vk, MAPVK_VK_TO_VSC) & 0xFF);

            return new INPUT
            {
                type = INPUT_KEYBOARD,
                u = new InputUnion
                {
                    ki = new KEYBDINPUT
                    {
                        wVk = vk,
                        wScan = scan,
                        dwFlags = flags
                    }
                }
            };
        }

        public static bool SendChord(ushort[] modifiers, ushort mainKey, int holdMs)
        {
            int cb = Marshal.SizeOf<INPUT>();
            uint totalSent = 0;

            if (modifiers.Length > 0)
            {
                var modsDown = new INPUT[modifiers.Length];
                for (int i = 0; i < modifiers.Length; i++)
                {
                    modsDown[i] = MakeKeyInput(modifiers[i], keyUp: false);
                }
                totalSent += SendInput((uint)modsDown.Length, modsDown, cb);
                Thread.Sleep(20);
            }

            var mainDown = new[] { MakeKeyInput(mainKey, keyUp: false) };
            uint mainSent = SendInput(1, mainDown, cb);
            totalSent += mainSent;

            Thread.Sleep(Math.Clamp(holdMs, 25, 250));

            var mainUp = new[] { MakeKeyInput(mainKey, keyUp: true) };
            SendInput(1, mainUp, cb);

            if (modifiers.Length > 0)
            {
                Thread.Sleep(15);
                var modsUp = new INPUT[modifiers.Length];
                for (int i = 0; i < modifiers.Length; i++)
                {
                    modsUp[i] = MakeKeyInput(modifiers[modifiers.Length - 1 - i], keyUp: true);
                }
                SendInput((uint)modsUp.Length, modsUp, cb);
            }

            return mainSent > 0 && totalSent > 0;
        }
    }
}

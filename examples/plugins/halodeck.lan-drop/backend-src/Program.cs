using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace HaloDeck.Plugin.LanDrop;

internal static class Program
{
    private const long MaxUploadBytes = 2L * 1024L * 1024L * 1024L; // 2 GB streaming ceiling
    private const int MaxTextPayloadBytes = 64 * 1024;

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private static readonly object StdoutLock = new();
    private static readonly object StateLock = new();

    private static readonly string ReceiveDir = ResolveReceiveDir();
    private static readonly byte[] MobileHtmlBytes = LoadEmbeddedMobileHtml();
    private static readonly Regex VirtualNicRegex = new(
        @"(vEthernet|Hyper-V|VMware|VirtualBox|WSL|ZeroTier|Tailscale|Radmin|Loopback|Bluetooth|Npcap|TAP-Windows|OpenVPN|WireGuard|Meta|Clash|Sing-box)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static bool _running;
    private static int _port;
    private static string _token = "";
    private static string _selectedIp = "";
    private static string _bindScope = "stopped";
    private static string _firewallHint = "";
    private static bool _autoClipboard = true;
    private static List<IpEntry> _ips = new();
    private static readonly List<ReceivedItem> ReceivedItems = new();
    private static readonly List<SharedTextItem> SharedTexts = new();
    private static readonly List<ScreenshotMeta> Screenshots = new();
    private static readonly Dictionary<string, string> ScreenshotMap = new(StringComparer.Ordinal);

    private static HttpListener? _listener;
    private static CancellationTokenSource? _serverCts;
    private static Task? _serverLoopTask;

    private static readonly WiFiDirectHotspot Hotspot = new();
    private static bool _hotspotActive;
    private static string _hotspotSsid = "";
    private static string _hotspotPassword = "";
    private static string _hotspotIp = "";
    private static string _hotspotError = "";
    private static bool _firewallRuleAdded;
    private const string TempFirewallRuleName = "HaloDeck-LanDrop-Session";

    public static async Task<int> Main()
    {
        Directory.CreateDirectory(ReceiveDir);
        Console.Error.WriteLine($"[lan-drop] .NET worker started pid={Environment.ProcessId} receiveDir={ReceiveDir}");

        try
        {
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

                    object result = HandleRpc(method, p);
                    WriteRpc(new { jsonrpc = "2.0", id = reqId, result });
                }
                catch (MissingMethodException mme)
                {
                    WriteRpc(new { jsonrpc = "2.0", id = reqId, error = new { code = -32601, message = mme.Message } });
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine($"[lan-drop] rpc error: {ex.Message}");
                    WriteRpc(new { jsonrpc = "2.0", id = reqId, error = new { code = -32000, message = ex.Message } });
                }
            }
        }
        finally
        {
            StopHotspotCore(restoreLanIp: false);
            StopServer();
            Hotspot.Dispose();
        }

        return 0;
    }

    private static object HandleRpc(string method, JsonElement? p) => method switch
    {
        "getStatus" or "getState" => GetStatusPayload(ensureIps: true),
        "startServer" => StartServer(p),
        "stopServer" => StopAndGetStatus(),
        "startHotspot" => StartHotspot(p),
        "stopHotspot" => StopHotspot(),
        "selectIp" => SelectIp(p),
        "listScreenshots" => new { screenshots = RefreshScreenshots() },
        "sendClipboardText" => SendClipboardText(p),
        "setAutoClipboard" => SetAutoClipboard(p),
        "openReceiveDir" or "openReceiveFolder" => OpenReceiveDir(p),
        "deleteReceivedItem" => DeleteReceivedItem(p),
        "clearHistory" => ClearHistory(),
        _ => throw new MissingMethodException($"Method not found: {method}")
    };

    private static object StartHotspot(JsonElement? p)
    {
        string? suffix = GetString(p, "suffix");
        var res = Hotspot.Start(suffix);
        if (!res.Ok)
        {
            lock (StateLock)
            {
                _hotspotActive = false;
                _hotspotSsid = "";
                _hotspotPassword = "";
                _hotspotIp = "";
                _hotspotError = res.Error;
            }
            throw new InvalidOperationException(res.Error);
        }

        bool serverAlreadyRunning;
        int currentPort;
        lock (StateLock)
        {
            serverAlreadyRunning = _running;
            currentPort = _port;
        }

        if (!serverAlreadyRunning)
        {
            StartServer(p);
            lock (StateLock) { currentPort = _port; }
        }

        lock (StateLock)
        {
            _hotspotActive = true;
            _hotspotSsid = res.Ssid;
            _hotspotPassword = res.Password;
            _hotspotIp = res.Ip;
            _hotspotError = "";
            _selectedIp = res.Ip;
        }

        TryEnsureTempFirewallRule(currentPort);
        return GetStatusPayload(ensureIps: false);
    }

    private static object StopHotspot()
    {
        StopHotspotCore(restoreLanIp: true);
        return GetStatusPayload(ensureIps: true);
    }

    private static void StopHotspotCore(bool restoreLanIp)
    {
        Hotspot.Stop();
        bool serverRunning;
        lock (StateLock)
        {
            _hotspotActive = false;
            _hotspotSsid = "";
            _hotspotPassword = "";
            _hotspotIp = "";
            _hotspotError = "";
            serverRunning = _running;
        }

        if (!serverRunning)
        {
            TryRemoveTempFirewallRule();
        }
        else if (restoreLanIp)
        {
            var lanIps = EnumerateLanIpv4();
            lock (StateLock)
            {
                _ips = lanIps;
                if (lanIps.Count > 0) _selectedIp = lanIps[0].Ip;
            }
        }
    }

    private static void TryEnsureTempFirewallRule(int port)
    {
        if (port <= 0) return;
        try
        {
            RunNetsh($"advfirewall firewall delete rule name=\"{TempFirewallRuleName}\"");
            int rc = RunNetsh($"advfirewall firewall add rule name=\"{TempFirewallRuleName}\" dir=in action=allow protocol=TCP localport={port} profile=any");
            if (rc == 0) _firewallRuleAdded = true;
        }
        catch { }
    }

    private static void TryRemoveTempFirewallRule()
    {
        if (!_firewallRuleAdded) return;
        _firewallRuleAdded = false;
        try { RunNetsh($"advfirewall firewall delete rule name=\"{TempFirewallRuleName}\""); } catch { }
    }

    private static int RunNetsh(string arguments)
    {
        using var proc = Process.Start(new ProcessStartInfo
        {
            FileName = "netsh.exe",
            Arguments = arguments,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        });
        if (proc is null) return -1;
        proc.WaitForExit(3000);
        return proc.HasExited ? proc.ExitCode : -1;
    }

    private static object StartServer(JsonElement? p)
    {
        StopServer();

        var ips = EnumerateLanIpv4();
        string requestedIp = GetString(p, "ip") ?? "";
        string selectedIp = ips.Any(i => i.Ip == requestedIp) ? requestedIp : ips[0].Ip;
        bool? autoClipParam = GetBool(p, "autoClipboard");
        int? requestedPort = GetInt(p, "port");

        var ports = new List<int>();
        if (requestedPort is >= 1024 and <= 65535) ports.Add(requestedPort.Value);
        for (int port = 54789; port <= 54810; port++)
        {
            if (!ports.Contains(port)) ports.Add(port);
        }

        HttpListener? bound = null;
        int boundPort = 0;
        string bindScope = "lan";
        string firewallHint = "";

        foreach (int candidate in ports)
        {
            if (TryBindListener([$"http://+:{candidate}/"], out var lanListener, out int errCode))
            {
                bound = lanListener;
                boundPort = candidate;
                bindScope = "lan";
                break;
            }

            if (errCode == 5)
            {
                if (TryBindListener([$"http://127.0.0.1:{candidate}/", $"http://localhost:{candidate}/"], out var localListener, out _) ||
                    TryBindListener([$"http://localhost:{candidate}/"], out localListener, out _))
                {
                    bound = localListener;
                    boundPort = candidate;
                    bindScope = "localhost_only";
                    firewallHint = $"Non-elevated mode: bound to localhost only. Run HaloDeck as Administrator or run: netsh http add urlacl url=http://+:{candidate}/ user=Everyone";
                    break;
                }
            }
        }

        if (bound is null)
        {
            throw new InvalidOperationException("Failed to bind HTTP listener on ports 54789-54810");
        }

        string token = GeneratePairingToken();
        var cts = new CancellationTokenSource();

        lock (StateLock)
        {
            _ips = ips;
            _selectedIp = selectedIp;
            if (autoClipParam.HasValue) _autoClipboard = autoClipParam.Value;
            _listener = bound;
            _port = boundPort;
            _token = token;
            _bindScope = bindScope;
            _firewallHint = firewallHint;
            _running = true;
            _serverCts = cts;
        }

        if (bindScope == "lan")
        {
            TryEnsureTempFirewallRule(boundPort);
        }

        RefreshScreenshots();
        _serverLoopTask = Task.Run(() => RunHttpLoopAsync(bound, cts.Token));
        return GetStatusPayload(ensureIps: false);
    }

    private static bool TryBindListener(string[] prefixes, out HttpListener? listener, out int errorCode)
    {
        errorCode = 0;
        var candidate = new HttpListener();
        try
        {
            foreach (string prefix in prefixes) candidate.Prefixes.Add(prefix);
            candidate.Start();
            listener = candidate;
            return true;
        }
        catch (HttpListenerException ex)
        {
            errorCode = ex.ErrorCode;
            try { candidate.Close(); } catch { }
            listener = null;
            return false;
        }
        catch
        {
            try { candidate.Close(); } catch { }
            listener = null;
            return false;
        }
    }

    private static object StopAndGetStatus()
    {
        StopHotspotCore(restoreLanIp: false);
        StopServer();
        return GetStatusPayload(ensureIps: true);
    }

    private static void StopServer()
    {
        HttpListener? toClose;
        CancellationTokenSource? cts;
        Task? loopTask;

        lock (StateLock)
        {
            _running = false;
            _port = 0;
            _token = "";
            _bindScope = "stopped";
            _firewallHint = "";
            toClose = _listener;
            _listener = null;
            cts = _serverCts;
            _serverCts = null;
            loopTask = _serverLoopTask;
            _serverLoopTask = null;
        }

        try { cts?.Cancel(); } catch { }
        try { toClose?.Stop(); } catch { }
        try { toClose?.Close(); } catch { }
        try { loopTask?.Wait(1000); } catch { }
        try { cts?.Dispose(); } catch { }
        TryRemoveTempFirewallRule();
    }

    private static async Task RunHttpLoopAsync(HttpListener listener, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested && listener.IsListening)
        {
            HttpListenerContext ctx;
            try
            {
                ctx = await listener.GetContextAsync().ConfigureAwait(false);
            }
            catch
            {
                break;
            }

            _ = Task.Run(() => HandleHttpRequestAsync(ctx, ct), ct);
        }
    }

    private static async Task HandleHttpRequestAsync(HttpListenerContext ctx, CancellationToken ct)
    {
        var req = ctx.Request;
        var res = ctx.Response;
        try
        {
            string reqToken = req.Headers["X-Token"] ?? req.QueryString["t"] ?? "";
            string activeToken;
            lock (StateLock) { activeToken = _token; }

            if (!TokensMatch(reqToken, activeToken))
            {
                await WriteJsonResponseAsync(res, 401, new { error = "Unauthorized" }, ct).ConfigureAwait(false);
                return;
            }

            string path = req.Url?.AbsolutePath ?? "/";
            string verb = req.HttpMethod.ToUpperInvariant();

            if (verb == "GET" && (path == "/" || path == "/index.html"))
            {
                await WriteBytesResponseAsync(res, 200, "text/html; charset=utf-8", MobileHtmlBytes, ct).ConfigureAwait(false);
                return;
            }

            if (verb == "GET" && path == "/api/state")
            {
                object snapshot;
                lock (StateLock)
                {
                    snapshot = new
                    {
                        deviceName = Environment.MachineName,
                        sharedTexts = SharedTexts.ToList(),
                        screenshots = Screenshots.ToList(),
                        receivedCount = ReceivedItems.Count,
                        autoClipboard = _autoClipboard
                    };
                }
                await WriteJsonResponseAsync(res, 200, snapshot, ct).ConfigureAwait(false);
                return;
            }

            if (verb == "GET" && path == "/api/screenshot")
            {
                string sid = req.QueryString["id"] ?? "";
                string? fullPath = null;
                lock (StateLock)
                {
                    if (!string.IsNullOrWhiteSpace(sid)) ScreenshotMap.TryGetValue(sid, out fullPath);
                }
                if (string.IsNullOrWhiteSpace(fullPath) || !File.Exists(fullPath))
                {
                    await WriteJsonResponseAsync(res, 404, new { error = "Screenshot not found" }, ct).ConfigureAwait(false);
                    return;
                }

                string ext = Path.GetExtension(fullPath).ToLowerInvariant();
                res.StatusCode = 200;
                res.ContentType = ext switch
                {
                    ".jpg" or ".jpeg" => "image/jpeg",
                    ".webp" => "image/webp",
                    _ => "image/png"
                };
                string leaf = Path.GetFileName(fullPath).Replace("\"", "");
                res.AddHeader("Content-Disposition", $"inline; filename=\"{leaf}\"");

                await using var fs = File.OpenRead(fullPath);
                res.ContentLength64 = fs.Length;
                await fs.CopyToAsync(res.OutputStream, 65536, ct).ConfigureAwait(false);
                res.OutputStream.Close();
                return;
            }

            if (verb == "POST" && path == "/api/text")
            {
                using var ms = new MemoryStream();
                byte[] chunk = new byte[8192];
                int read;
                while ((read = await req.InputStream.ReadAsync(chunk, ct).ConfigureAwait(false)) > 0)
                {
                    if (ms.Length + read > MaxTextPayloadBytes)
                    {
                        await WriteJsonResponseAsync(res, 413, new { error = "Text too large" }, ct).ConfigureAwait(false);
                        return;
                    }
                    ms.Write(chunk, 0, read);
                }

                string body = Encoding.UTF8.GetString(ms.ToArray());
                using var bodyDoc = JsonDocument.Parse(body);
                string textVal = bodyDoc.RootElement.TryGetProperty("text", out var tp) ? (tp.GetString() ?? "") : "";
                if (string.IsNullOrWhiteSpace(textVal))
                {
                    await WriteJsonResponseAsync(res, 400, new { error = "Empty text" }, ct).ConfigureAwait(false);
                    return;
                }

                bool autoClip;
                lock (StateLock) { autoClip = _autoClipboard; }
                bool copied = autoClip && Win32Clipboard.TrySetText(textVal);

                var item = new ReceivedItem(
                    Id: "txt_" + Guid.NewGuid().ToString("N")[..8],
                    Kind: "text",
                    Name: null,
                    Path: null,
                    Size: null,
                    Text: textVal,
                    Copied: copied,
                    Time: DateTime.Now.ToString("HH:mm:ss"));

                lock (StateLock)
                {
                    ReceivedItems.Insert(0, item);
                    if (ReceivedItems.Count > 50) ReceivedItems.RemoveRange(50, ReceivedItems.Count - 50);
                }

                EmitLanDropEvent("text", item);
                await WriteJsonResponseAsync(res, 200, new { ok = true, item }, ct).ConfigureAwait(false);
                return;
            }

            if (verb == "POST" && path == "/api/upload")
            {
                string rawName = req.Headers["X-Filename"] ?? req.QueryString["name"] ?? "";
                string safeName = SanitizeFileName(rawName);
                Directory.CreateDirectory(ReceiveDir);

                string rootPrefix = Path.GetFullPath(ReceiveDir).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
                (string finalName, string destPath) = AllocateUniquePath(ReceiveDir, rootPrefix, safeName);

                long totalWritten = 0;
                bool tooLarge = false;
                byte[] buffer = new byte[65536];
                await using (var fs = new FileStream(destPath, FileMode.Create, FileAccess.Write, FileShare.None, 65536, useAsync: true))
                {
                    int read;
                    while ((read = await req.InputStream.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
                    {
                        totalWritten += read;
                        if (totalWritten > MaxUploadBytes)
                        {
                            tooLarge = true;
                            break;
                        }
                        await fs.WriteAsync(buffer.AsMemory(0, read), ct).ConfigureAwait(false);
                    }
                }

                if (tooLarge)
                {
                    try { File.Delete(destPath); } catch { }
                    await WriteJsonResponseAsync(res, 413, new { error = "File exceeds 2GB limit" }, ct).ConfigureAwait(false);
                    return;
                }

                var item = new ReceivedItem(
                    Id: "file_" + Guid.NewGuid().ToString("N")[..8],
                    Kind: "file",
                    Name: finalName,
                    Path: destPath,
                    Size: totalWritten,
                    Text: null,
                    Copied: null,
                    Time: DateTime.Now.ToString("HH:mm:ss"));

                lock (StateLock)
                {
                    ReceivedItems.Insert(0, item);
                    if (ReceivedItems.Count > 50) ReceivedItems.RemoveRange(50, ReceivedItems.Count - 50);
                }

                EmitLanDropEvent("file", item);
                await WriteJsonResponseAsync(res, 200, new { ok = true, item }, ct).ConfigureAwait(false);
                return;
            }

            await WriteJsonResponseAsync(res, 404, new { error = "Not found" }, ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[lan-drop-http] error: {ex.Message}");
            try { await WriteJsonResponseAsync(res, 500, new { error = ex.Message }, CancellationToken.None).ConfigureAwait(false); } catch { }
        }
    }

    private static object SelectIp(JsonElement? p)
    {
        string targetIp = GetString(p, "ip") ?? "";
        if (!string.IsNullOrWhiteSpace(targetIp))
        {
            lock (StateLock) { _selectedIp = targetIp; }
        }
        return GetStatusPayload(ensureIps: false);
    }

    private static object SendClipboardText(JsonElement? p)
    {
        string txt = GetString(p, "text") ?? "";
        if (string.IsNullOrWhiteSpace(txt))
        {
            txt = Win32Clipboard.TryGetText() ?? "";
        }

        lock (StateLock)
        {
            if (string.IsNullOrWhiteSpace(txt))
            {
                return new { ok = false, empty = true, sharedTexts = SharedTexts.ToList() };
            }

            var entry = new SharedTextItem(
                Id: "sh_" + Guid.NewGuid().ToString("N")[..8],
                Text: txt.Trim(),
                Time: DateTime.Now.ToString("HH:mm:ss"));
            SharedTexts.Insert(0, entry);
            if (SharedTexts.Count > 20) SharedTexts.RemoveRange(20, SharedTexts.Count - 20);
            return new { ok = true, text = entry.Text, sharedTexts = SharedTexts.ToList() };
        }
    }

    private static object SetAutoClipboard(JsonElement? p)
    {
        bool enabled = GetBool(p, "enabled") ?? true;
        lock (StateLock) { _autoClipboard = enabled; }
        return new { ok = true, autoClipboard = enabled };
    }

    private static object OpenReceiveDir(JsonElement? p)
    {
        Directory.CreateDirectory(ReceiveDir);
        bool openExplorer = GetBool(p, "openExplorer") ?? true;
        if (openExplorer)
        {
            Process.Start(new ProcessStartInfo("explorer.exe", ReceiveDir) { UseShellExecute = true });
        }
        return new { ok = true, path = ReceiveDir };
    }

    private static object DeleteReceivedItem(JsonElement? p)
    {
        string targetId = GetString(p, "id") ?? "";
        bool deleteFile = GetBool(p, "deleteFile") ?? false;
        string rootPrefix = Path.GetFullPath(ReceiveDir).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;

        lock (StateLock)
        {
            for (int i = ReceivedItems.Count - 1; i >= 0; i--)
            {
                var item = ReceivedItems[i];
                if (item.Id == targetId)
                {
                    if (deleteFile && !string.IsNullOrWhiteSpace(item.Path))
                    {
                        string full = Path.GetFullPath(item.Path);
                        if (full.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase) && File.Exists(full))
                        {
                            try { File.Delete(full); } catch { }
                        }
                    }
                    ReceivedItems.RemoveAt(i);
                }
            }
            return new { ok = true, receivedItems = ReceivedItems.ToList() };
        }
    }

    private static object ClearHistory()
    {
        lock (StateLock)
        {
            ReceivedItems.Clear();
            return new { ok = true, receivedItems = Array.Empty<ReceivedItem>() };
        }
    }

    private static List<ScreenshotMeta> RefreshScreenshots()
    {
        var dirs = new List<(string Dir, string Source)>();
        string winShots = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Screenshots");
        if (Directory.Exists(winShots)) dirs.Add((winShots, "Windows"));

        var steamRoots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
            if (key?.GetValue("SteamPath") is string regPath && !string.IsNullOrWhiteSpace(regPath))
            {
                steamRoots.Add(regPath.Replace('/', '\\'));
            }
        }
        catch { }

        foreach (string fallback in new[] { @"C:\Program Files (x86)\Steam", @"C:\Steam", @"D:\Steam" })
        {
            if (Directory.Exists(fallback)) steamRoots.Add(fallback);
        }

        foreach (string sr in steamRoots)
        {
            string ud = Path.Combine(sr, "userdata");
            if (!Directory.Exists(ud)) continue;
            try
            {
                foreach (string userDir in Directory.EnumerateDirectories(ud))
                {
                    string remote = Path.Combine(userDir, "760", "remote");
                    if (!Directory.Exists(remote)) continue;
                    foreach (string appDir in Directory.EnumerateDirectories(remote))
                    {
                        string ssDir = Path.Combine(appDir, "screenshots");
                        if (Directory.Exists(ssDir)) dirs.Add((ssDir, "Steam"));
                    }
                }
            }
            catch { }
        }

        var found = new List<(FileInfo Info, string Source)>();
        foreach (var (dir, source) in dirs)
        {
            try
            {
                foreach (string file in Directory.EnumerateFiles(dir))
                {
                    string ext = Path.GetExtension(file).ToLowerInvariant();
                    if (ext is ".png" or ".jpg" or ".jpeg" or ".webp")
                    {
                        found.Add((new FileInfo(file), source));
                    }
                }
            }
            catch { }
        }

        var top = found.OrderByDescending(x => x.Info.LastWriteTimeUtc).Take(12).ToList();
        lock (StateLock)
        {
            Screenshots.Clear();
            ScreenshotMap.Clear();
            int idx = 0;
            foreach (var (info, source) in top)
            {
                string sid = $"ss_{++idx}";
                Screenshots.Add(new ScreenshotMeta(
                    Id: sid,
                    Name: info.Name,
                    Size: info.Length,
                    Mtime: info.LastWriteTime.ToString("yyyy-MM-dd HH:mm"),
                    Source: source));
                ScreenshotMap[sid] = info.FullName;
            }
            return Screenshots.ToList();
        }
    }

    private static object GetStatusPayload(bool ensureIps)
    {
        if (ensureIps)
        {
            bool needsInit;
            lock (StateLock) { needsInit = _ips.Count == 0; }
            if (needsInit)
            {
                var detected = EnumerateLanIpv4();
                lock (StateLock)
                {
                    if (_ips.Count == 0)
                    {
                        _ips = detected;
                        if (string.IsNullOrEmpty(_selectedIp) && detected.Count > 0) _selectedIp = detected[0].Ip;
                    }
                }
            }
        }

        lock (StateLock)
        {
            string url = "";
            if (_running && _port > 0 && !string.IsNullOrEmpty(_token))
            {
                string hostIp = _hotspotActive && !string.IsNullOrEmpty(_hotspotIp)
                    ? _hotspotIp
                    : (_bindScope == "localhost_only"
                        ? "127.0.0.1"
                        : (!string.IsNullOrEmpty(_selectedIp) ? _selectedIp : "127.0.0.1"));
                url = $"http://{hostIp}:{_port}/?t={_token}";
            }

            string wifiQr = _hotspotActive && !string.IsNullOrEmpty(_hotspotSsid)
                ? WiFiDirectHotspot.BuildWifiQrPayload(_hotspotSsid, _hotspotPassword)
                : "";

            return new
            {
                running = _running,
                port = _port,
                token = _token,
                selectedIp = _selectedIp,
                ips = _ips.ToList(),
                url,
                bindScope = _bindScope,
                firewallHint = _firewallHint,
                receiveDir = ReceiveDir,
                receivedItems = ReceivedItems.ToList(),
                sharedTexts = SharedTexts.ToList(),
                sharedFiles = Screenshots.ToList(),
                autoClipboard = _autoClipboard,
                hotspot = new
                {
                    active = _hotspotActive,
                    ssid = _hotspotSsid,
                    password = _hotspotPassword,
                    ip = _hotspotIp,
                    wifiQr,
                    error = _hotspotError
                }
            };
        }
    }

    private static List<IpEntry> EnumerateLanIpv4()
    {
        var candidates = new List<(IpEntry Entry, int Score)>();
        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up) continue;
                if (nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;

                bool isVirtual = VirtualNicRegex.IsMatch($"{nic.Name} {nic.Description}");
                var props = nic.GetIPProperties();
                foreach (var ua in props.UnicastAddresses)
                {
                    if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                    string ipStr = ua.Address.ToString();
                    if (ipStr.StartsWith("127.") || ipStr.StartsWith("169.254.")) continue;

                    int score = 50 + (isVirtual ? 0 : 100);
                    if (nic.NetworkInterfaceType == NetworkInterfaceType.Wireless80211) score += 40;
                    else if (nic.NetworkInterfaceType == NetworkInterfaceType.Ethernet) score += 30;
                    if (ipStr.StartsWith("192.168.") || ipStr.StartsWith("10.") || Regex.IsMatch(ipStr, @"^172\.(1[6-9]|2\d|3[0-1])\.")) score += 20;
                    if (props.GatewayAddresses.Count > 0) score += 15;

                    candidates.Add((new IpEntry(ipStr, nic.Name, nic.NetworkInterfaceType.ToString()), score));
                }
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[lan-drop] IP enum warning: {ex.Message}");
        }

        var sorted = candidates
            .OrderByDescending(x => x.Score)
            .GroupBy(x => x.Entry.Ip)
            .Select(g => g.First().Entry)
            .ToList();

        if (sorted.Count == 0) sorted.Add(new IpEntry("127.0.0.1", "Loopback", "Loopback"));
        return sorted;
    }

    private static string GeneratePairingToken()
    {
        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        Span<byte> bytes = stackalloc byte[6];
        RandomNumberGenerator.Fill(bytes);
        Span<char> chars = stackalloc char[6];
        for (int i = 0; i < 6; i++) chars[i] = alphabet[bytes[i] % alphabet.Length];
        return new string(chars);
    }

    private static bool TokensMatch(string supplied, string expected)
    {
        if (string.IsNullOrEmpty(supplied) || string.IsNullOrEmpty(expected)) return false;
        byte[] a = Encoding.UTF8.GetBytes(supplied);
        byte[] b = Encoding.UTF8.GetBytes(expected);
        return a.Length == b.Length && CryptographicOperations.FixedTimeEquals(a, b);
    }

    private static string SanitizeFileName(string rawName)
    {
        string decoded = rawName;
        if (!string.IsNullOrEmpty(rawName))
        {
            try { decoded = Uri.UnescapeDataString(rawName); } catch { }
        }

        string leaf = Path.GetFileName(decoded.Replace('\\', '/'));
        if (string.IsNullOrWhiteSpace(leaf))
        {
            return $"upload_{DateTime.Now:yyyyMMdd_HHmmss}.bin";
        }

        foreach (char invalid in Path.GetInvalidFileNameChars())
        {
            leaf = leaf.Replace(invalid, '_');
        }
        leaf = Regex.Replace(leaf, @"\.\.+", "_").Trim().Trim('.');
        if (string.IsNullOrWhiteSpace(leaf))
        {
            return $"upload_{DateTime.Now:yyyyMMdd_HHmmss}.bin";
        }
        if (leaf.Length > 140)
        {
            string ext = Path.GetExtension(leaf);
            string stem = Path.GetFileNameWithoutExtension(leaf);
            int keep = Math.Max(1, 140 - ext.Length);
            leaf = stem[..Math.Min(stem.Length, keep)] + ext;
        }
        return leaf;
    }

    private static (string FinalName, string FullPath) AllocateUniquePath(string rootDir, string rootPrefix, string safeName)
    {
        string stem = Path.GetFileNameWithoutExtension(safeName);
        string ext = Path.GetExtension(safeName);
        string candidate = safeName;
        string full = Path.GetFullPath(Path.Combine(rootDir, candidate));
        int counter = 1;
        while (File.Exists(full))
        {
            candidate = $"{stem}_({counter++}){ext}";
            full = Path.GetFullPath(Path.Combine(rootDir, candidate));
        }
        if (!full.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Invalid target filename");
        }
        return (candidate, full);
    }

    private static void EmitLanDropEvent(string type, ReceivedItem item)
    {
        WriteRpc(new
        {
            jsonrpc = "2.0",
            method = "event",
            @params = new { name = "lanDropEvent", data = new { type, item } }
        });
    }

    private static void WriteRpc(object payload)
    {
        string line = JsonSerializer.Serialize(payload, JsonOpts);
        lock (StdoutLock)
        {
            Console.Out.WriteLine(line);
            Console.Out.Flush();
        }
    }

    private static async Task WriteJsonResponseAsync(HttpListenerResponse res, int status, object obj, CancellationToken ct)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(obj, JsonOpts));
        await WriteBytesResponseAsync(res, status, "application/json; charset=utf-8", bytes, ct).ConfigureAwait(false);
    }

    private static async Task WriteBytesResponseAsync(HttpListenerResponse res, int status, string contentType, byte[] bytes, CancellationToken ct)
    {
        res.StatusCode = status;
        res.ContentType = contentType;
        res.ContentLength64 = bytes.LongLength;
        await res.OutputStream.WriteAsync(bytes, ct).ConfigureAwait(false);
        res.OutputStream.Close();
    }

    private static string ResolveReceiveDir()
    {
        string? custom = Environment.GetEnvironmentVariable("HALODECK_LANDROP_DIR");
        return !string.IsNullOrWhiteSpace(custom)
            ? custom
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "HaloDeckDrop");
    }

    private static byte[] LoadEmbeddedMobileHtml()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("mobile.html")
            ?? throw new InvalidOperationException("Missing embedded mobile.html resource");
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        return ms.ToArray();
    }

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

    private sealed record IpEntry(string Ip, string Name, string Type);
    private sealed record SharedTextItem(string Id, string Text, string Time);
    private sealed record ScreenshotMeta(string Id, string Name, long Size, string Mtime, string Source);
    private sealed record ReceivedItem(string Id, string Kind, string? Name, string? Path, long? Size, string? Text, bool? Copied, string Time);

    private static class Win32Clipboard
    {
        private const uint CF_UNICODETEXT = 13;
        private const uint GMEM_MOVEABLE = 0x0002;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool OpenClipboard(nint hWndNewOwner);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool CloseClipboard();

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool EmptyClipboard();

        [DllImport("user32.dll", SetLastError = true)]
        private static extern nint GetClipboardData(uint uFormat);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern nint SetClipboardData(uint uFormat, nint hMem);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern nint GlobalAlloc(uint uFlags, nuint dwBytes);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern nint GlobalLock(nint hMem);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GlobalUnlock(nint hMem);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern nint GlobalFree(nint hMem);

        public static string? TryGetText()
        {
            if (!OpenClipboard(0)) return null;
            try
            {
                nint handle = GetClipboardData(CF_UNICODETEXT);
                if (handle == 0) return null;
                nint ptr = GlobalLock(handle);
                if (ptr == 0) return null;
                try { return Marshal.PtrToStringUni(ptr); }
                finally { GlobalUnlock(handle); }
            }
            catch { return null; }
            finally { CloseClipboard(); }
        }

        public static bool TrySetText(string text)
        {
            if (!OpenClipboard(0)) return false;
            try
            {
                EmptyClipboard();
                byte[] bytes = Encoding.Unicode.GetBytes(text + "\0");
                nint hGlobal = GlobalAlloc(GMEM_MOVEABLE, (nuint)bytes.Length);
                if (hGlobal == 0) return false;
                nint ptr = GlobalLock(hGlobal);
                if (ptr == 0)
                {
                    GlobalFree(hGlobal);
                    return false;
                }
                try { Marshal.Copy(bytes, 0, ptr, bytes.Length); }
                finally { GlobalUnlock(hGlobal); }

                if (SetClipboardData(CF_UNICODETEXT, hGlobal) == 0)
                {
                    GlobalFree(hGlobal);
                    return false;
                }
                return true;
            }
            catch { return false; }
            finally { CloseClipboard(); }
        }
    }
}

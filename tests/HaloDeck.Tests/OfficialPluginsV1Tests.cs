using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using HaloDeck.App.Plugins;
using HaloDeck.Core.Plugins;
using Xunit;

namespace HaloDeck.Tests;

public sealed class OfficialPluginsV1Tests
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private static string ResolveRepoRoot()
        => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));

    private static string ResolveDotnetExe()
    {
        string local = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Microsoft", "dotnet", "dotnet.exe");
        return File.Exists(local) ? local : "dotnet";
    }

    [Theory]
    [InlineData("examples/plugins/halodeck.lan-drop", "halodeck.lan-drop", true, true)]
    [InlineData("examples/plugins/halodeck.lossless-scaling", "halodeck.lossless-scaling", true, true)]
    [InlineData("plugins/template", "author.my-plugin", false, false)]
    public void OfficialPluginsAndTemplate_PassManifestPermissionsAndSourceAudit(
        string relativeDir,
        string expectedId,
        bool requireFolderMatchesId,
        bool isCSharpDllBackend)
    {
        string repoRoot = ResolveRepoRoot();
        string pluginDir = Path.Combine(repoRoot, relativeDir.Replace('/', Path.DirectorySeparatorChar));
        Assert.True(Directory.Exists(pluginDir), $"Expected plugin directory at {pluginDir}");

        string manifestPath = Path.Combine(pluginDir, "plugin.json");
        Assert.True(File.Exists(manifestPath), $"Missing plugin.json at {manifestPath}");

        var manifest = JsonSerializer.Deserialize<PluginManifest>(File.ReadAllText(manifestPath), JsonOpts);
        var (valid, err) = PluginManifest.Validate(manifest, isCSharpDllBackend ? null : pluginDir);
        Assert.True(valid, err);
        Assert.NotNull(manifest);
        Assert.Equal(expectedId, manifest!.Id);
        Assert.Contains("console", manifest.Mount);
        Assert.Contains("qam", manifest.Mount);
        Assert.All(manifest.Permissions, perm => Assert.Contains(perm, PluginManifest.AllowedPermissions));

        Assert.True(
            PluginManifest.TryResolveSafeChildPath(pluginDir, manifest.Entry, out string entryPath) && File.Exists(entryPath),
            $"Entry file missing: {manifest.Entry}");

        Assert.NotNull(manifest.Backend);
        Assert.Equal("stdio-jsonrpc", manifest.Backend!.Type);
        Assert.True(manifest.HasPermission("backend"));

        if (isCSharpDllBackend)
        {
            Assert.EndsWith(".dll", manifest.Backend.Executable, StringComparison.OrdinalIgnoreCase);
            var csprojs = Directory.GetFiles(pluginDir, "*.csproj", SearchOption.AllDirectories);
            Assert.NotEmpty(csprojs);

            // Decky zero-binary source rule: no precompiled .dll/.exe in tracked plugin source
            var forbidden = Directory.GetFiles(pluginDir, "*.*", SearchOption.AllDirectories)
                .Where(f =>
                {
                    string rel = Path.GetRelativePath(pluginDir, f);
                    bool inBuildTemp = rel.Split(Path.DirectorySeparatorChar)
                        .Any(seg => seg.Equals("bin", StringComparison.OrdinalIgnoreCase) || seg.Equals("obj", StringComparison.OrdinalIgnoreCase));
                    if (inBuildTemp) return false;
                    string ext = Path.GetExtension(f).ToLowerInvariant();
                    return ext is ".dll" or ".exe";
                })
                .ToList();
            Assert.Empty(forbidden);
        }
        else
        {
            Assert.True(
                PluginManifest.TryResolveSafeChildPath(pluginDir, manifest.Backend.Executable, out string backendPath) && File.Exists(backendPath),
                $"Backend worker missing: {manifest.Backend.Executable}");
        }

        if (requireFolderMatchesId)
        {
            Assert.Equal(expectedId, Path.GetFileName(pluginDir));
        }
    }

    [Fact]
    public void AiPluginAuthoringGuide_ExistsAndDocumentsCoreSdkContract()
    {
        string guidePath = Path.Combine(ResolveRepoRoot(), "docs", "AI_PLUGIN_GUIDE.md");
        Assert.True(File.Exists(guidePath), $"Missing {guidePath}");

        string text = File.ReadAllText(guidePath);
        Assert.Contains("plugin-sdk.js", text);
        Assert.Contains("stdio-jsonrpc", text);
        Assert.Contains("--plugin-worker", text);
        Assert.Contains("data-focusable=\"true\"", text);
        Assert.Contains("440px", text);
        Assert.Contains("HaloDeckPlugin.backend.call", text);
    }

    [Fact]
    public void AgentSkill_HalodeckPluginDev_ExistsWithValidFrontmatter()
    {
        string skillPath = Path.Combine(ResolveRepoRoot(), ".agents", "skills", "halodeck-plugin-dev", "SKILL.md");
        Assert.True(File.Exists(skillPath), $"Missing Agent Skill at {skillPath}");

        string text = File.ReadAllText(skillPath);
        string[] lines = text.Replace("\r\n", "\n").Split('\n');
        Assert.True(lines.Length > 10, "SKILL.md content unexpectedly short");
        Assert.Equal("---", lines[0].Trim());

        int closingIdx = Array.IndexOf(lines, "---", 1);
        Assert.True(closingIdx > 1, "Missing closing YAML frontmatter delimiter '---'");

        string frontmatter = string.Join("\n", lines[1..closingIdx]);
        Assert.Contains("name: halodeck-plugin-dev", frontmatter);
        Assert.Contains("description:", frontmatter);
        Assert.Contains("--plugin-worker", text);
        Assert.Contains("docs/AI_PLUGIN_GUIDE.md", text);
        Assert.Contains("pack-plugin.ps1", text);
    }

    [Fact]
    public async Task PluginWorkerHost_EndToEnd_RunsLanDropAndLosslessScalingDotNetWorkers()
    {
        string repoRoot = ResolveRepoRoot();
        string tempRoot = Path.Combine(Path.GetTempPath(), "HaloDeck_WorkerE2E_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);

        try
        {
            var store = new PluginStoreService(Path.Combine(tempRoot, "appdata"));

            // 1. Build & stage both C# plugins cleanly into isolated PluginStoreService
            var lanDrop = BuildAndInstallCSharpPlugin(repoRoot, store, tempRoot, "halodeck.lan-drop");
            var lsPlugin = BuildAndInstallCSharpPlugin(repoRoot, store, tempRoot, "halodeck.lossless-scaling");

            Assert.True(lanDrop.IsValid && lanDrop.Enabled && lanDrop.HasBackend);
            Assert.True(lsPlugin.IsValid && lsPlugin.Enabled && lsPlugin.HasBackend);

            // 2. End-to-end LAN Drop test via real PluginProcessHost -> HaloDeck.exe --plugin-worker
            string dropDir = Path.Combine(tempRoot, "drop_recv");
            string? prevDropEnv = Environment.GetEnvironmentVariable("HALODECK_LANDROP_DIR");
            Environment.SetEnvironmentVariable("HALODECK_LANDROP_DIR", dropDir);

            try
            {
                using var host = new PluginProcessHost();
                var events = new ConcurrentQueue<(string PluginId, string EventName, string RawData)>();
                host.PluginBackendEvent += (pid, evName, data) => events.Enqueue((pid, evName, data.GetRawText()));

                using var startParams = JsonDocument.Parse("{\"autoClipboard\":false}");
                JsonElement startRes = await host.CallAsync(lanDrop, "startServer", startParams.RootElement, context: null, timeoutMs: 15000);
                Assert.True(startRes.GetProperty("running").GetBoolean());
                int port = startRes.GetProperty("port").GetInt32();
                string token = startRes.GetProperty("token").GetString() ?? "";
                Assert.True(port > 0);
                Assert.Equal(6, token.Length);

                using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
                string baseUrl = $"http://localhost:{port}";

                // Unauthorized request -> 401
                using (var unauth = await http.GetAsync($"{baseUrl}/api/state"))
                {
                    Assert.Equal(HttpStatusCode.Unauthorized, unauth.StatusCode);
                }

                // Authorized H5 page -> 200
                using (var h5 = await http.GetAsync($"{baseUrl}/?t={Uri.EscapeDataString(token)}"))
                {
                    Assert.Equal(HttpStatusCode.OK, h5.StatusCode);
                    string html = await h5.Content.ReadAsStringAsync();
                    Assert.Contains("HaloDeck LAN Drop", html);
                }

                // POST /api/text -> 200 + event
                using (var textReq = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/api/text?t={Uri.EscapeDataString(token)}"))
                {
                    textReq.Headers.Add("X-Token", token);
                    textReq.Content = new StringContent("{\"text\":\"Hello DotNet Worker!\"}", Encoding.UTF8, "application/json");
                    using var textRes = await http.SendAsync(textReq);
                    Assert.Equal(HttpStatusCode.OK, textRes.StatusCode);
                }

                // POST /api/upload -> byte-exact match + path-traversal sanitization
                byte[] payload = new byte[4096];
                for (int i = 0; i < payload.Length; i++) payload[i] = (byte)((i * 37 + 13) % 256);

                string savedPath;
                using (var upReq = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/api/upload?t={Uri.EscapeDataString(token)}&name=..%2F..%2Fevil%2Fmod_pack.bin"))
                {
                    upReq.Headers.Add("X-Token", token);
                    upReq.Headers.Add("X-Filename", "..%2F..%2Fevil%2Fmod_pack.bin");
                    upReq.Content = new ByteArrayContent(payload);
                    using var upRes = await http.SendAsync(upReq);
                    Assert.Equal(HttpStatusCode.OK, upRes.StatusCode);
                    using var upDoc = JsonDocument.Parse(await upRes.Content.ReadAsStringAsync());
                    savedPath = upDoc.RootElement.GetProperty("item").GetProperty("path").GetString() ?? "";
                }

                Assert.StartsWith(Path.GetFullPath(dropDir), Path.GetFullPath(savedPath), StringComparison.OrdinalIgnoreCase);
                Assert.Equal("mod_pack.bin", Path.GetFileName(savedPath));
                Assert.Equal(payload, File.ReadAllBytes(savedPath));

                // Verify stopServer + pushed events + hotspot status shape
                JsonElement stopRes = await host.CallAsync(lanDrop, "stopServer", null, context: null, timeoutMs: 10000);
                Assert.False(stopRes.GetProperty("running").GetBoolean());
                Assert.True(stopRes.TryGetProperty("hotspot", out var hsObj));
                Assert.False(hsObj.GetProperty("active").GetBoolean());
                Assert.Equal("", hsObj.GetProperty("ssid").GetString());
                Assert.Equal("", hsObj.GetProperty("wifiQr").GetString());

                // Verify WIFI: QR escaping directly against compiled HaloDeck.Plugin.LanDrop.dll
                string lanBuiltDll = Path.Combine(lanDrop.RootDirectory, "backend", "HaloDeck.Plugin.LanDrop.dll");
                var alc = new System.Runtime.Loader.AssemblyLoadContext("LanDropUnitCheck", isCollectible: true);
                try
                {
                    var asm = alc.LoadFromAssemblyPath(lanBuiltDll);
                    var hotspotType = asm.GetType("HaloDeck.Plugin.LanDrop.WiFiDirectHotspot", throwOnError: true)!;
                    var buildQr = hotspotType.GetMethod("BuildWifiQrPayload", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)!;
                    string qrNormal = (string)buildQr.Invoke(null, ["DIRECT-HD-HaloDeck-3A7F", "A7K9M2P4"])!;
                    Assert.Equal("WIFI:T:WPA;S:DIRECT-HD-HaloDeck-3A7F;P:A7K9M2P4;;", qrNormal);

                    string qrEscaped = (string)buildQr.Invoke(null, ["HD;A:B,C\"D\\E", "P;1:2,3\"4\\5"])!;
                    Assert.Equal(@"WIFI:T:WPA;S:HD\;A\:B\,C\""D\\E;P:P\;1\:2\,3\""4\\5;;", qrEscaped);
                }
                finally
                {
                    alc.Unload();
                }

                var evList = events.ToList();
                Assert.Contains(evList, e => e.PluginId == "halodeck.lan-drop" && e.EventName == "lanDropEvent" && e.RawData.Contains("\"type\":\"text\""));
                Assert.Contains(evList, e => e.PluginId == "halodeck.lan-drop" && e.EventName == "lanDropEvent" && e.RawData.Contains("\"type\":\"file\""));

                // 3. End-to-end Lossless Scaling test via real PluginProcessHost -> HaloDeck.exe --plugin-worker
                string xmlPath = Path.Combine(tempRoot, "ls_real", "Settings.xml");
                Directory.CreateDirectory(Path.GetDirectoryName(xmlPath)!);
                File.WriteAllText(xmlPath, """
                    <?xml version="1.0" encoding="utf-8"?>
                    <Settings>
                      <WindowHeight>820</WindowHeight>
                      <Hotkey>S</Hotkey>
                      <HotkeyModifierKeys>Alt Control</HotkeyModifierKeys>
                      <GameProfiles>
                        <Profile>
                          <Title>默认</Title>
                          <ScalingType>Off</ScalingType>
                          <LSFG2Mode>X2</LSFG2Mode>
                          <LSFG3Mode1>FIXED</LSFG3Mode1>
                          <LSFG3Multiplier>2</LSFG3Multiplier>
                          <LSFG3Target>120</LSFG3Target>
                          <LSFGFlowScale>100</LSFGFlowScale>
                          <LSFGSize>BALANCED</LSFGSize>
                          <FrameGeneration>LSFG3</FrameGeneration>
                          <DrawFps>true</DrawFps>
                          <GsyncSupport>true</GsyncSupport>
                          <CaptureApi>DXGI</CaptureApi>
                        </Profile>
                      </GameProfiles>
                    </Settings>
                    """, new UTF8Encoding(false));

                using var getParams = JsonDocument.Parse(JsonSerializer.Serialize(new { settingsPathOverride = xmlPath }));
                JsonElement lsStatus = await host.CallAsync(lsPlugin, "getStatus", getParams.RootElement, context: null, timeoutMs: 15000);
                Assert.Equal("Ctrl + Alt + S", lsStatus.GetProperty("hotkey").GetString());
                Assert.Equal("LSFG3", lsStatus.GetProperty("frameGeneration").GetString());
                Assert.Equal("X2", lsStatus.GetProperty("fgMode").GetString());
                Assert.Equal(120, lsStatus.GetProperty("adaptiveTargetFps").GetInt32());
                Assert.False(lsStatus.GetProperty("performanceMode").GetBoolean());

                using var saveDefParams = JsonDocument.Parse(JsonSerializer.Serialize(new
                {
                    settingsPathOverride = xmlPath,
                    scope = "default",
                    patch = new
                    {
                        frameGeneration = "LSFG3",
                        fgMode = "X3",
                        scalingType = "LS1",
                        performanceMode = true,
                        flowScale = 75,
                        drawFps = true
                    }
                }));
                JsonElement saveDefRes = await host.CallAsync(lsPlugin, "saveConfig", saveDefParams.RootElement, context: null, timeoutMs: 15000);
                Assert.True(saveDefRes.GetProperty("backupCreated").GetBoolean());
                Assert.True(File.Exists(xmlPath + ".bak"));
                Assert.Equal("X3", saveDefRes.GetProperty("status").GetProperty("fgMode").GetString());
                Assert.True(saveDefRes.GetProperty("status").GetProperty("performanceMode").GetBoolean());

                using var saveGameParams = JsonDocument.Parse(JsonSerializer.Serialize(new
                {
                    settingsPathOverride = xmlPath,
                    scope = "game",
                    activeGameExe = @"D:\Games\b1\b1-Win64-Shipping.exe",
                    activeGameName = "黑神话：悟空",
                    patch = new
                    {
                        frameGeneration = "LSFG3",
                        fgMode = "Adaptive",
                        adaptiveTargetFps = 144,
                        scalingType = "FSR",
                        performanceMode = false,
                        flowScale = 80
                    }
                }));
                JsonElement saveGameRes = await host.CallAsync(lsPlugin, "saveConfig", saveGameParams.RootElement, context: null, timeoutMs: 15000);
                Assert.True(saveGameRes.GetProperty("status").GetProperty("hasGameProfile").GetBoolean());
                Assert.Equal("Adaptive", saveGameRes.GetProperty("status").GetProperty("fgMode").GetString());
                Assert.Equal(144, saveGameRes.GetProperty("status").GetProperty("adaptiveTargetFps").GetInt32());

                string rawXml = File.ReadAllText(xmlPath);
                Assert.Contains("<Title>默认</Title>", rawXml);
                Assert.Contains("<LSFG3Mode1>FIXED</LSFG3Mode1>", rawXml);
                Assert.Contains("<LSFG3Multiplier>3</LSFG3Multiplier>", rawXml);
                Assert.Contains("<LSFGSize>PERFORMANCE</LSFGSize>", rawXml);
                Assert.Contains("<LSFG3Mode1>ADAPTIVE</LSFG3Mode1>", rawXml);
                Assert.Contains("<LSFG3Target>144</LSFG3Target>", rawXml);
                Assert.Contains("<LSFGSize>BALANCED</LSFGSize>", rawXml);
                Assert.Contains("<WindowHeight>820</WindowHeight>", rawXml);
                Assert.Contains("<GsyncSupport>true</GsyncSupport>", rawXml);
                Assert.Contains("<CaptureApi>DXGI</CaptureApi>", rawXml);
                Assert.DoesNotContain("<LSFG3Mode>", rawXml);

                // 4. Verify uninstalled zero-folder guard with isolated env via HaloDeck.exe --plugin-worker
                string fakeLocalAppData = Path.Combine(tempRoot, "fake_localappdata");
                Directory.CreateDirectory(fakeLocalAppData);
                string? prevMockMissing = Environment.GetEnvironmentVariable("HALODECK_LS_MOCK_MISSING");
                string? prevFakeLocal = Environment.GetEnvironmentVariable("HALODECK_LS_LOCALAPPDATA");
                Environment.SetEnvironmentVariable("HALODECK_LS_MOCK_MISSING", "1");
                Environment.SetEnvironmentVariable("HALODECK_LS_LOCALAPPDATA", fakeLocalAppData);
                try
                {
                    using var isolatedHost = new PluginProcessHost();
                    JsonElement missingSt = await isolatedHost.CallAsync(lsPlugin, "getStatus", null, context: null, timeoutMs: 15000);
                    Assert.False(missingSt.GetProperty("isInstalled").GetBoolean());

                    using var badSaveParams = JsonDocument.Parse("{\"scope\":\"default\",\"patch\":{\"frameGeneration\":\"LSFG3\"}}");
                    var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                        isolatedHost.CallAsync(lsPlugin, "saveConfig", badSaveParams.RootElement, context: null, timeoutMs: 15000));
                    Assert.Contains("not installed", ex.Message, StringComparison.OrdinalIgnoreCase);
                    Assert.False(Directory.Exists(Path.Combine(fakeLocalAppData, "Lossless Scaling")));

                    // Triggering hotkey while Lossless Scaling is stopped must fail fast with clear error
                    using var badTriggerParams = JsonDocument.Parse("{\"delayMs\":0}");
                    var triggerEx = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                        isolatedHost.CallAsync(lsPlugin, "triggerScaleHotkey", badTriggerParams.RootElement, context: null, timeoutMs: 15000));
                    Assert.Contains("Lossless Scaling", triggerEx.Message, StringComparison.OrdinalIgnoreCase);

                    // Stopping scaling when Lossless Scaling is not running must return idempotent alreadyStopped=true
                    JsonElement stopResLs = await isolatedHost.CallAsync(lsPlugin, "stopScaling", null, context: null, timeoutMs: 15000);
                    Assert.True(stopResLs.GetProperty("ok").GetBoolean());
                    Assert.True(stopResLs.GetProperty("alreadyStopped").GetBoolean());
                    Assert.False(stopResLs.GetProperty("isScaling").GetBoolean());
                }
                finally
                {
                    Environment.SetEnvironmentVariable("HALODECK_LS_MOCK_MISSING", prevMockMissing);
                    Environment.SetEnvironmentVariable("HALODECK_LS_LOCALAPPDATA", prevFakeLocal);
                }

                // 4b. Verify Lossless Scaling foreground safety guard + live overlay class detector directly on compiled plugin assembly
                string lsBuiltDll = Path.Combine(lsPlugin.RootDirectory, "backend", "HaloDeck.Plugin.LosslessScaling.dll");
                var lsAlc = new System.Runtime.Loader.AssemblyLoadContext("LsUnitCheck", isCollectible: true);
                try
                {
                    var lsAsm = lsAlc.LoadFromAssemblyPath(lsBuiltDll);
                    var lsProg = lsAsm.GetType("HaloDeck.Plugin.LosslessScaling.Program", throwOnError: true)!;
                    var classify = lsProg.GetMethod("ClassifyForegroundTarget", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)!;

                    var rHalo = ((bool Allowed, string Reason))classify.Invoke(null, ["HaloDeck", "HwndWrapper"])!;
                    Assert.False(rHalo.Allowed);
                    Assert.Equal("halodeck_window", rHalo.Reason);

                    var rLs = ((bool Allowed, string Reason))classify.Invoke(null, ["LosslessScaling", "HwndWrapper"])!;
                    Assert.False(rLs.Allowed);
                    Assert.Equal("lossless_window", rLs.Reason);

                    var rDesktop = ((bool Allowed, string Reason))classify.Invoke(null, ["explorer", "Progman"])!;
                    Assert.False(rDesktop.Allowed);
                    Assert.Equal("desktop_shell", rDesktop.Reason);

                    var rGame = ((bool Allowed, string Reason))classify.Invoke(null, ["b1-Win64-Shipping", "UnrealWindow"])!;
                    Assert.True(rGame.Allowed);
                    Assert.Equal("ok", rGame.Reason);

                    var isOverlayClass = lsProg.GetMethod("IsScalingOverlayWindowClass", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)!;
                    Assert.True((bool)isOverlayClass.Invoke(null, ["LosslessScaling"])!);
                    Assert.True((bool)isOverlayClass.Invoke(null, ["LosslessScalingBlk"])!);
                    Assert.False((bool)isOverlayClass.Invoke(null, ["HwndWrapper[LosslessScaling;;1234]"])!);
                    Assert.False((bool)isOverlayClass.Invoke(null, ["UnrealWindow"])!);
                }
                finally
                {
                    lsAlc.Unload();
                }

                // 4c. Verify host plugin-sdk.js exposes hideAndFocusGame & hideQam
                string sdkJs = File.ReadAllText(Path.Combine(repoRoot, "src", "HaloDeck.App", "WebUI", "plugin-sdk.js"));
                Assert.Contains("hideAndFocusGame", sdkJs);
                Assert.Contains("hideQam", sdkJs);

                // 5. WinExe no-console UTF-8 CJK regression test (direct HaloDeck.exe --plugin-worker stdio)
                string cjkDir = Path.Combine(tempRoot, "测试目录_黑神话");
                Directory.CreateDirectory(cjkDir);
                string cjkXmlPath = Path.Combine(cjkDir, "Settings.xml");
                File.WriteAllText(cjkXmlPath, """
                    <?xml version="1.0" encoding="utf-8"?>
                    <Settings>
                      <Hotkey>S</Hotkey>
                      <HotkeyModifierKeys>Alt Control</HotkeyModifierKeys>
                      <GameProfiles>
                        <Profile>
                          <Title>默认</Title>
                          <FrameGeneration>LSFG3</FrameGeneration>
                          <LSFG3Mode1>FIXED</LSFG3Mode1>
                          <LSFG3Multiplier>2</LSFG3Multiplier>
                          <LSFGSize>BALANCED</LSFGSize>
                        </Profile>
                      </GameProfiles>
                    </Settings>
                    """, new UTF8Encoding(false));

                string lsDll = Path.Combine(lsPlugin.RootDirectory, "backend", "HaloDeck.Plugin.LosslessScaling.dll");
                string hostExe = PluginProcessHost.ResolveHostExecutablePath();
                string lsReq = JsonSerializer.Serialize(new
                {
                    jsonrpc = "2.0",
                    id = "cjk_1",
                    method = "saveConfig",
                    @params = new
                    {
                        settingsPathOverride = cjkXmlPath,
                        scope = "game",
                        activeGameExe = @"D:\游戏\黑神话\b1.exe",
                        activeGameName = "黑神话：悟空",
                        patch = new { frameGeneration = "LSFG3", fgMode = "Adaptive", adaptiveTargetFps = 90 }
                    }
                });
                string lsRespLine = RunSingleWorkerRpcNoConsole(hostExe, lsDll, lsReq);
                using (var cjkDoc = JsonDocument.Parse(lsRespLine))
                {
                    var resObj = cjkDoc.RootElement.GetProperty("result");
                    Assert.Equal(cjkXmlPath, resObj.GetProperty("settingsPath").GetString());
                    Assert.True(resObj.GetProperty("status").GetProperty("hasGameProfile").GetBoolean());
                }
                string savedCjkXml = File.ReadAllText(cjkXmlPath, Encoding.UTF8);
                Assert.Contains("<Title>默认</Title>", savedCjkXml);
                Assert.Contains("<Title>黑神话：悟空</Title>", savedCjkXml);
                Assert.Contains(@"<Path>D:\游戏\黑神话\b1.exe</Path>", savedCjkXml);

                string lanDll = Path.Combine(lanDrop.RootDirectory, "backend", "HaloDeck.Plugin.LanDrop.dll");
                string lanReq = JsonSerializer.Serialize(new
                {
                    jsonrpc = "2.0",
                    id = "cjk_2",
                    method = "sendClipboardText",
                    @params = new { text = "测试中文剪贴板：黑神话悟空 🎮" }
                });
                string lanRespLine = RunSingleWorkerRpcNoConsole(hostExe, lanDll, lanReq);
                using (var lanCjkDoc = JsonDocument.Parse(lanRespLine))
                {
                    Assert.Equal("测试中文剪贴板：黑神话悟空 🎮", lanCjkDoc.RootElement.GetProperty("result").GetProperty("text").GetString());
                }
            }
            finally
            {
                Environment.SetEnvironmentVariable("HALODECK_LANDROP_DIR", prevDropEnv);
            }
        }
        finally
        {
            try { Directory.Delete(tempRoot, recursive: true); } catch { }
        }
    }

    private static string RunSingleWorkerRpcNoConsole(string hostExe, string pluginDll, string requestJsonLine)
    {
        var psi = new ProcessStartInfo
        {
            FileName = hostExe,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        psi.ArgumentList.Add(PluginWorkerRunner.Flag);
        psi.ArgumentList.Add(pluginDll);

        using var proc = Process.Start(psi) ?? throw new InvalidOperationException("Failed to spawn host worker");
        proc.StandardInput.WriteLine(requestJsonLine);
        proc.StandardInput.Flush();
        string? line = proc.StandardOutput.ReadLine();
        proc.StandardInput.Close();
        if (!proc.WaitForExit(5000))
        {
            try { proc.Kill(entireProcessTree: true); } catch { }
        }
        string stderr = proc.StandardError.ReadToEnd();
        Assert.False(string.IsNullOrWhiteSpace(line), $"Empty stdout from worker. stderr={stderr}");
        return line!;
    }

    private static InstalledPluginInfo BuildAndInstallCSharpPlugin(
        string repoRoot,
        PluginStoreService store,
        string tempRoot,
        string pluginId)
    {
        string srcDir = Path.Combine(repoRoot, "examples", "plugins", pluginId);
        string stageDir = Path.Combine(tempRoot, "stage_" + pluginId);
        CopyDir(srcDir, stageDir);

        string csproj = Directory.GetFiles(stageDir, "*.csproj", SearchOption.AllDirectories).Single();
        string backendOut = Path.Combine(stageDir, "backend");

        var psi = new ProcessStartInfo
        {
            FileName = ResolveDotnetExe(),
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        foreach (string a in new[]
        {
            "publish", csproj,
            "-c", "Release",
            "--self-contained", "false",
            "-p:UseAppHost=false",
            "-p:DebugType=none",
            "-p:DebugSymbols=false",
            "-o", backendOut
        })
        {
            psi.ArgumentList.Add(a);
        }

        using var proc = Process.Start(psi) ?? throw new InvalidOperationException("Failed to start dotnet publish");
        string stdout = proc.StandardOutput.ReadToEnd();
        string stderr = proc.StandardError.ReadToEnd();
        proc.WaitForExit(60000);
        Assert.True(proc.ExitCode == 0, $"dotnet publish failed for {pluginId}:\n{stdout}\n{stderr}");

        return store.InstallFromDirectory(stageDir, enableAfterInstall: true, consentAccepted: true);
    }

    private static void CopyDir(string src, string dst)
    {
        Directory.CreateDirectory(dst);
        foreach (string file in Directory.GetFiles(src))
        {
            File.Copy(file, Path.Combine(dst, Path.GetFileName(file)), overwrite: true);
        }
        foreach (string dir in Directory.GetDirectories(src))
        {
            string name = Path.GetFileName(dir);
            if (name is "bin" or "obj" or ".git") continue;
            CopyDir(dir, Path.Combine(dst, name));
        }
    }
}

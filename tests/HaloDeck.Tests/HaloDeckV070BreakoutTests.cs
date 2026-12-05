using System.Text.RegularExpressions;
using HaloDeck.Core.Components;
using HaloDeck.Core.Config;
using HaloDeck.Core.Injection;
using HaloDeck.Core.Models;
using HaloDeck.Core.Services;
using Xunit;

namespace HaloDeck.Tests;

public sealed class HaloDeckV070BreakoutTests
{
    [Theory]
    [InlineData("NVIDIA GeForce RTX 5090", 0x10DEu, 32768, GpuVendor.Nvidia, GpuArchitectureTier.NvidiaRtx40Plus)]
    [InlineData("NVIDIA GeForce RTX 4070 SUPER", 0x10DEu, 12288, GpuVendor.Nvidia, GpuArchitectureTier.NvidiaRtx40Plus)]
    [InlineData("NVIDIA GeForce RTX 3080 Ti", 0x10DEu, 12288, GpuVendor.Nvidia, GpuArchitectureTier.NvidiaRtx20_30)]
    [InlineData("NVIDIA GeForce RTX 2060", 0x10DEu, 6144, GpuVendor.Nvidia, GpuArchitectureTier.NvidiaRtx20_30)]
    [InlineData("NVIDIA GeForce GTX 1660 SUPER", 0x10DEu, 6144, GpuVendor.Nvidia, GpuArchitectureTier.NvidiaGtxLegacy)]
    [InlineData("AMD Radeon RX 9070 XT", 0x1002u, 16384, GpuVendor.Amd, GpuArchitectureTier.AmdRdna4)]
    [InlineData("AMD Radeon(TM) 8060S Graphics", 0x1002u, 16384, GpuVendor.Amd, GpuArchitectureTier.AmdRdna3_35)]
    [InlineData("AMD Radeon RX 7900 XTX", 0x1002u, 24576, GpuVendor.Amd, GpuArchitectureTier.AmdRdna3_35)]
    [InlineData("AMD Radeon RX 6800 XT", 0x1002u, 16384, GpuVendor.Amd, GpuArchitectureTier.AmdRdna2Older)]
    [InlineData("Intel(R) Arc(TM) B580 Graphics", 0x8086u, 12288, GpuVendor.Intel, GpuArchitectureTier.IntelArc)]
    public void DxgiVramDetector_ClassifyGpu_MapsAllVendorsAndTiers(
        string desc,
        uint vendorId,
        int vramMb,
        GpuVendor expectedVendor,
        GpuArchitectureTier expectedTier)
    {
        var profile = DxgiVramDetector.ClassifyGpu(vendorId, 0, desc, vramMb, 16384);
        Assert.Equal(expectedVendor, profile.Vendor);
        Assert.Equal(expectedTier, profile.Tier);
    }

    [Fact]
    public void DxgiVramDetector_SelectPrimaryAdapter_PrefersDiscreteNvidiaOverRyzenIgpu()
    {
        var igpu = DxgiVramDetector.ClassifyGpu(0x1002u, 0x164Eu, "AMD Radeon(TM) Graphics", 512, 32768);
        var dgpu = DxgiVramDetector.ClassifyGpu(0x10DEu, 0x2684u, "NVIDIA GeForce RTX 4090", 24576, 32768);

        var selected = DxgiVramDetector.SelectPrimaryAdapter([igpu, dgpu]);
        Assert.NotNull(selected);
        Assert.Equal(GpuVendor.Nvidia, selected!.Vendor);
        Assert.Equal(GpuArchitectureTier.NvidiaRtx40Plus, selected.Tier);
        Assert.Equal(24576, selected.DedicatedVramMb);
    }

    [Fact]
    public void DeviceProfileDetector_ThreeTierAdaptiveModes_AndManualOverrides()
    {
        var rtx3080 = DxgiVramDetector.ClassifyGpu(0x10DEu, 0x2206u, "NVIDIA GeForce RTX 3080", 10240, 16384);
        var desktop = DeviceProfileDetector.Detect(
            manufacturer: "ASUS",
            productName: "ROG STRIX B650E-F",
            baseboardProduct: "ROG STRIX B650E-F GAMING WIFI",
            gpuName: rtx3080.Description,
            gpdV2Connected: false,
            ecReady: false,
            hasBattery: false,
            primaryGpu: rtx3080,
            preferredExperienceMode: "auto");

        Assert.Equal(AppExperienceMode.DesktopCompanion, desktop.ExperienceMode);
        Assert.Equal("desktop", desktop.ExperienceModeKey);
        Assert.False(desktop.ShouldManageTdpAndFan);
        Assert.True(desktop.IsDesktopOrLaptop);
        Assert.Equal("NVIDIA", desktop.GpuVendor);

        var z1e = DxgiVramDetector.ClassifyGpu(0x1002u, 0x15BFu, "AMD Radeon(TM) 780M Graphics", 4096, 12288);
        var ally = DeviceProfileDetector.Detect(
            manufacturer: "ASUSTeK COMPUTER INC.",
            productName: "ROG Ally X RC72LA",
            baseboardProduct: "RC72LA",
            gpuName: z1e.Description,
            gpdV2Connected: false,
            ecReady: false,
            hasBattery: true,
            primaryGpu: z1e,
            preferredExperienceMode: "auto");

        Assert.Equal(AppExperienceMode.HandheldCoexist, ally.ExperienceMode);
        Assert.Equal("coexist", ally.ExperienceModeKey);
        Assert.True(ally.IsHandheld);
        Assert.False(ally.ShouldManageTdpAndFan);

        // User manual override on ROG Ally to full mode
        var allyOverrideFull = DeviceProfileDetector.Detect(
            manufacturer: "ASUSTeK COMPUTER INC.",
            productName: "ROG Ally X RC72LA",
            baseboardProduct: "RC72LA",
            gpuName: z1e.Description,
            gpdV2Connected: false,
            ecReady: false,
            hasBattery: true,
            primaryGpu: z1e,
            preferredExperienceMode: "full");

        Assert.Equal(AppExperienceMode.GpdFull, allyOverrideFull.ExperienceMode);
        Assert.True(allyOverrideFull.ShouldManageTdpAndFan);

        // GPD Win 5 auto full mode & manual desktop override
        var win5 = DeviceProfileDetector.Detect(
            manufacturer: "GPD",
            productName: "G1618-05",
            baseboardProduct: "G1618-05",
            gpuName: "AMD Radeon(TM) 8060S Graphics",
            gpdV2Connected: true,
            ecReady: true,
            hasBattery: true,
            preferredExperienceMode: "auto");

        Assert.Equal(AppExperienceMode.GpdFull, win5.ExperienceMode);
        Assert.True(win5.ShouldManageTdpAndFan);

        var win5AsDesktop = DeviceProfileDetector.Detect(
            manufacturer: "GPD",
            productName: "G1618-05",
            baseboardProduct: "G1618-05",
            gpuName: "AMD Radeon(TM) 8060S Graphics",
            gpdV2Connected: true,
            ecReady: true,
            hasBattery: true,
            preferredExperienceMode: "desktop");

        Assert.Equal(AppExperienceMode.DesktopCompanion, win5AsDesktop.ExperienceMode);
        Assert.False(win5AsDesktop.ShouldManageTdpAndFan);
    }

    [Fact]
    public void PresetCatalog_NvidiaPresets_NeverEnableFakenvapiOrDxgiSpoofing_AndRankByGpu()
    {
        var nvidiaIds = new[]
        {
            "nvidia-rtx20-30-xefg",
            "nvidia-rtx20-30-fsrfg",
            "nvidia-rtx20-30-nukem",
            "nvidia-rtx40-50-dlss"
        };

        foreach (var id in nvidiaIds)
        {
            var preset = PresetCatalog.GetById(id);
            Assert.Equal(id, preset.Id);
            Assert.False(preset.Config.EnableFakenvapi);
            Assert.False(preset.Config.SpoofDxgi);
            Assert.False(preset.Config.StreamlineSpoofing);
            Assert.False(preset.Config.EnableOptiPatcher);
            Assert.Equal("dlss", preset.Config.SrMode);
        }

        var rtx3070 = DxgiVramDetector.ClassifyGpu(0x10DEu, 0, "NVIDIA GeForce RTX 3070", 8192, 16384);
        Assert.Equal("nvidia-rtx20-30-xefg", PresetCatalog.GetDefaultPresetIdForGpu(rtx3070));
        var rtxRanked = PresetCatalog.GetPresetsForGpu(rtx3070);
        Assert.Equal("nvidia-rtx20-30-xefg", rtxRanked[0].Id);

        var rx9070 = DxgiVramDetector.ClassifyGpu(0x1002u, 0, "AMD Radeon RX 9070 XT", 16384, 16384);
        Assert.Equal("amd-rdna4-fsr4", PresetCatalog.GetDefaultPresetIdForGpu(rx9070));
        Assert.Equal("amd-rdna4-fsr4", PresetCatalog.GetPresetsForGpu(rx9070)[0].Id);

        var arcB580 = DxgiVramDetector.ClassifyGpu(0x8086u, 0, "Intel(R) Arc(TM) B580 Graphics", 12288, 16384);
        Assert.Equal("intel-arc-xess2", PresetCatalog.GetDefaultPresetIdForGpu(arcB580));
        Assert.Equal("intel-arc-xess2", PresetCatalog.GetPresetsForGpu(arcB580)[0].Id);
    }

    [Fact]
    public void PresetCatalog_DlssAndFsr4Native_RoundTripThroughV10Ini()
    {
        const string v10Template = """
        [Upscalers]
        Dx12Upscaler=auto
        Dx11Upscaler=auto
        VulkanUpscaler=auto

        [FSR]
        UpscalerIndex=0
        Fsr4GpuSupport=auto
        Fsr4Model=auto
        Fsr4EnableWatermark=false
        FsrAgilitySDKUpgrade=auto

        [FrameGen]
        Enabled=auto
        FGInput=auto
        FGOutput=auto
        """;

        // 1. NVIDIA RTX 20/30 DLSS + XeFG
        var docNv = IniDocument.Parse(v10Template);
        var nvPreset = PresetCatalog.GetById("nvidia-rtx20-30-xefg").Config;
        PresetCatalog.ApplyToIni(docNv, nvPreset, gameHasNativeDlssG: true);

        Assert.Equal("dlss", docNv.Get("Upscalers", "Dx12Upscaler"));
        Assert.Equal("dlss", docNv.Get("Upscalers", "Dx11Upscaler"));
        Assert.Equal("false", docNv.Get("NvApi", "OverrideNvapiDll"));
        Assert.Equal("false", docNv.Get("Spoofing", "Dxgi"));
        var readNv = PresetCatalog.ReadConfigFromIni(docNv, nvPreset);
        Assert.Equal("dlss", readNv.SrMode);
        Assert.False(readNv.EnableFakenvapi);
        Assert.False(readNv.SpoofDxgi);

        // 2. AMD RDNA 4 Native FP8 FSR 4
        var docRdna4 = IniDocument.Parse(v10Template);
        var rdna4Preset = PresetCatalog.GetById("amd-rdna4-fsr4").Config;
        PresetCatalog.ApplyToIni(docRdna4, rdna4Preset, gameHasNativeDlssG: true);

        Assert.Equal("ffx", docRdna4.Get("Upscalers", "Dx12Upscaler"));
        Assert.Equal("auto", docRdna4.Get("FSR", "Fsr4GpuSupport"));
        Assert.Equal("auto", docRdna4.Get("FSR", "Fsr4Model"));
        Assert.Equal("true", docRdna4.Get("FSR", "FsrAgilitySDKUpgrade"));
        var readRdna4 = PresetCatalog.ReadConfigFromIni(docRdna4, rdna4Preset);
        Assert.Equal("fsr4_native", readRdna4.SrMode);
    }

    [Fact]
    public void GameCompatibilityCatalog_LoadsRepoJson_MatchesGames_AndRespectsNvidiaSafety()
    {
        string? repoRoot = FindRepoRootWithCompatJson();
        Assert.NotNull(repoRoot);

        var catalog = GameCompatibilityCatalog.LoadFromAppBaseOrDefault(repoRoot);
        Assert.True(catalog.Count >= 30, $"Expected >= 30 verified AAA games, got {catalog.Count}");

        var cp2077 = catalog.Match("steam:1091500", "Cyberpunk 2077", @"C:\Games\Cyberpunk 2077\bin\x64\Cyberpunk2077.exe");
        Assert.NotNull(cp2077);
        Assert.Equal("dxgi.dll", cp2077!.RecommendedProxyDll);

        var wukong = catalog.Match("custom:1", "Some Custom Label", @"D:\Games\Wukong\b1\Binaries\Win64\b1-Win64-Shipping.exe");
        Assert.NotNull(wukong);
        Assert.Contains("黑神话", wukong!.Title);

        var got = catalog.Match("custom:2", "Ghost of Tsushima DIRECTOR'S CUT", @"D:\Games\GoT\GhostOfTsushima.exe");
        Assert.NotNull(got);
        Assert.Equal("winmm.dll", got!.RecommendedProxyDll);

        var rdr2 = catalog.Match("steam:1174180", "Red Dead Redemption 2", @"D:\Games\RDR2\RDR2.exe");
        Assert.NotNull(rdr2);
        Assert.Equal("version.dll", rdr2!.RecommendedProxyDll);

        // On NVIDIA GPU, ApplyCompatHint must NEVER flip Fakenvapi / SpoofDxgi / OptiPatcher to true
        var nvBase = PresetCatalog.GetById("nvidia-rtx20-30-xefg").Config.Clone();
        var appliedNv = GameCompatibilityCatalog.ApplyCompatHint(nvBase, cp2077, isNvidiaGpu: true);
        Assert.Equal("dxgi.dll", appliedNv.ProxyDllName);
        Assert.False(appliedNv.EnableFakenvapi);
        Assert.False(appliedNv.SpoofDxgi);
        Assert.False(appliedNv.EnableOptiPatcher);
        Assert.False(appliedNv.StreamlineSpoofing);
    }

    [Fact]
    public async Task InjectionEngine_NukemDlssg_DeploysCleansStaleAndRestoresCleanly()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"HaloDeck_NukemTest_{Guid.NewGuid():N}");
        string appData = Path.Combine(tempRoot, "appdata");
        string gameDir = Path.Combine(tempRoot, "game");
        string optiPkgDir = Path.Combine(tempRoot, "optipkg");
        string nukemDllSrc = Path.Combine(tempRoot, "dlssg_to_fsr3_amd_is_better.dll");

        try
        {
            Directory.CreateDirectory(gameDir);
            Directory.CreateDirectory(optiPkgDir);
            File.WriteAllText(Path.Combine(gameDir, "Game.exe"), "fake-pe");

            // Create minimal OptiScaler zip package + Nukem9 DLL
            string optiZip = Path.Combine(tempRoot, "OptiScaler.zip");
            File.WriteAllText(Path.Combine(optiPkgDir, "OptiScaler.dll"), "optiscaler-bin");
            File.WriteAllText(Path.Combine(optiPkgDir, "OptiScaler.ini"), "[Upscalers]\nDx12Upscaler=auto\n[FSR]\nFsr4GpuSupport=auto\n");
            System.IO.Compression.ZipFile.CreateFromDirectory(optiPkgDir, optiZip);
            File.WriteAllText(nukemDllSrc, "nukem-dlssg-to-fsr3-binary");

            var mgr = new ComponentManager(appData);
            mgr.ImportLocalPackage(ComponentSlot.OptiScalerNightly, optiZip, "v10-test");
            mgr.ImportLocalPackage(ComponentSlot.NukemDlssgToFsr3, nukemDllSrc, "local-nukem");
            Assert.NotNull(mgr.ResolveNukemDlssgBinaryPath());

            var engine = new InjectionEngine(mgr, appData, () => 12288);
            var game = new GameEntry
            {
                Id = "test:nukem",
                Title = "Test RTX Game",
                InstallDirectory = gameDir,
                TargetRenderDirectory = gameDir,
                MainExecutablePath = Path.Combine(gameDir, "Game.exe"),
                Architecture = PeArchitecture.X64,
                IsWritable = true
            };

            // 1. Inject with nukems -> deploys dlssg_to_fsr3_amd_is_better.dll
            var nukemCfg = PresetCatalog.GetById("nvidia-rtx20-30-nukem").Config.Clone();
            var res1 = await engine.InjectAsync(game, nukemCfg, "OptiScalerNightly", "nvidia-rtx20-30-nukem");
            Assert.True(res1.Success, res1.Message);
            Assert.True(res1.Manifest!.HasNukemDlssg);
            Assert.True(File.Exists(Path.Combine(gameDir, "dlssg_to_fsr3_amd_is_better.dll")));

            // 2. Re-inject switching to XeFG -> removes stale dlssg_to_fsr3_amd_is_better.dll
            var xefgCfg = PresetCatalog.GetById("nvidia-rtx20-30-xefg").Config.Clone();
            var res2 = await engine.InjectAsync(game, xefgCfg, "OptiScalerNightly", "nvidia-rtx20-30-xefg");
            Assert.True(res2.Success, res2.Message);
            Assert.False(res2.Manifest!.HasNukemDlssg);
            Assert.False(File.Exists(Path.Combine(gameDir, "dlssg_to_fsr3_amd_is_better.dll")));

            // 3. Re-inject nukems again and RestoreCleanAsync -> spotless game folder
            var res3 = await engine.InjectAsync(game, nukemCfg, "OptiScalerNightly", "nvidia-rtx20-30-nukem");
            Assert.True(res3.Success);
            Assert.True(File.Exists(Path.Combine(gameDir, "dlssg_to_fsr3_amd_is_better.dll")));

            var restored = await engine.RestoreCleanAsync(game);
            Assert.True(restored.Success);
            Assert.False(File.Exists(Path.Combine(gameDir, "dlssg_to_fsr3_amd_is_better.dll")));
            Assert.False(File.Exists(Path.Combine(gameDir, "OptiScaler.ini")));
            Assert.True(File.Exists(Path.Combine(gameDir, "Game.exe")));
        }
        finally
        {
            try { Directory.Delete(tempRoot, true); } catch { }
        }
    }

    [Fact]
    public void SettingsStore_NormalizesAndPersistsV070Settings()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"HaloDeck_SetV070_{Guid.NewGuid():N}");
        try
        {
            var store = new SettingsStore(tempRoot);
            var settings = store.Load();
            Assert.Equal("auto", settings.AppExperienceMode);
            Assert.True(settings.EnableGameFridgeHotkey);
            Assert.Equal("Ctrl + Alt + F", settings.GameFridgeHotkey.DisplayText);

            settings.AppExperienceMode = "DESKTOP";
            settings.EnableGameFridgeHotkey = false;
            store.Save(settings);

            var reloaded = store.Load();
            Assert.Equal("desktop", reloaded.AppExperienceMode);
            Assert.False(reloaded.EnableGameFridgeHotkey);
        }
        finally
        {
            try { Directory.Delete(tempRoot, true); } catch { }
        }
    }

    [Fact]
    public void WebUiAppJs_BodyDatasetAttributes_NeverCollideWithClickBindingSelectors()
    {
        string? repoRoot = FindRepoRootWithWebUi();
        Assert.NotNull(repoRoot);

        string appJs = File.ReadAllText(Path.Combine(repoRoot!, "src", "HaloDeck.App", "WebUI", "app.js"));
        string i18nJs = File.ReadAllText(Path.Combine(repoRoot!, "src", "HaloDeck.App", "WebUI", "i18n", "i18n.js"));

        var bodyAttrs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string src in new[] { appJs, i18nJs })
        {
            foreach (Match m in Regex.Matches(src, @"document\.body\.dataset\.([A-Za-z0-9_]+)\s*="))
            {
                string camel = m.Groups[1].Value;
                string kebab = Regex.Replace(camel, "([a-z0-9])([A-Z])", "$1-$2").ToLowerInvariant();
                bodyAttrs.Add($"data-{kebab}");
            }
        }

        Assert.NotEmpty(bodyAttrs);

        // Extract bindViewEvents + bindPluginViewEvents querySelectorAll("[data-...]") attributes
        foreach (Match m in Regex.Matches(appJs, @"document\.querySelectorAll\(\s*[""']\[(data-[a-z0-9-]+)\][""']\s*\)"))
        {
            string attr = m.Groups[1].Value;
            Assert.DoesNotContain(attr, bodyAttrs);
        }

        Assert.Contains("viewRoot.querySelectorAll(\"[data-exp-mode]\")", appJs, StringComparison.Ordinal);
        Assert.DoesNotContain("document.body.dataset.expMode", appJs, StringComparison.Ordinal);
    }

    [Fact]
    public void WebUi_ThreeExperienceModes_HaveDistinctVisualMarkersAndNoLeakedHardwareSwitches()
    {
        string? repoRoot = FindRepoRootWithWebUi();
        Assert.NotNull(repoRoot);

        string indexHtml = File.ReadAllText(Path.Combine(repoRoot!, "src", "HaloDeck.App", "WebUI", "index.html"));
        string appJs = File.ReadAllText(Path.Combine(repoRoot!, "src", "HaloDeck.App", "WebUI", "app.js"));
        string stylesCss = File.ReadAllText(Path.Combine(repoRoot!, "src", "HaloDeck.App", "WebUI", "styles.css"));

        // 1. Top-bar clickable mode pill exists and styles cover all 3 modes
        Assert.Contains("id=\"topModeChip\"", indexHtml, StringComparison.Ordinal);
        Assert.Contains("body:not(.has-plugin-theme)[data-experience-mode=\"desktop\"]", stylesCss, StringComparison.Ordinal);
        Assert.Contains("body:not(.has-plugin-theme)[data-experience-mode=\"coexist\"]", stylesCss, StringComparison.Ordinal);
        Assert.Contains(".brand-mode-pill.is-desktop", stylesCss, StringComparison.Ordinal);
        Assert.Contains(".brand-mode-pill.is-coexist", stylesCss, StringComparison.Ordinal);
        Assert.Contains(".brand-mode-pill.is-full", stylesCss, StringComparison.Ordinal);

        // 2. Distinct Desktop vs Coexist differentiation in app.js
        Assert.Contains("if (sub === \"gamepad\" && isDesktop)", appJs, StringComparison.Ordinal);
        Assert.Contains("id=\"btnCoexistGoGyro\"", appJs, StringComparison.Ordinal);
        Assert.Contains("id=\"btnDesktopQuickFridge\"", appJs, StringComparison.Ordinal);
        Assert.Contains("footer-mode-tag is-", appJs, StringComparison.Ordinal);
        Assert.Contains("if (qamIsDesktop)", appJs, StringComparison.Ordinal);

        // 3. Leaked QAM swPowerLinkage switch is strictly guarded by canManageTdpAndFan()
        int qamCtrlStart = appJs.IndexOf("if (state.qamTab === \"controls\")", StringComparison.Ordinal);
        Assert.True(qamCtrlStart > 0);
        int qamOptiStart = appJs.IndexOf("if (state.qamOptiSubView === \"games\")", qamCtrlStart, StringComparison.Ordinal);
        Assert.True(qamOptiStart > qamCtrlStart);
        string qamControlsBlock = appJs.Substring(qamCtrlStart, qamOptiStart - qamCtrlStart);
        Assert.Contains("${canManageTdpAndFan() ? `", qamControlsBlock, StringComparison.Ordinal);
        Assert.Contains("swPowerLinkage", qamControlsBlock, StringComparison.Ordinal);
        int guardIdx = qamControlsBlock.IndexOf("${canManageTdpAndFan() ? `", StringComparison.Ordinal);
        int swIdx = qamControlsBlock.IndexOf("swPowerLinkage", StringComparison.Ordinal);
        Assert.True(guardIdx < swIdx, "QAM swPowerLinkage must appear inside canManageTdpAndFan() guard");
    }

    private static string? FindRepoRootWithWebUi()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "src", "HaloDeck.App", "WebUI", "app.js")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }
        return null;
    }

    private static string? FindRepoRootWithCompatJson()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "compat-presets.json")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }
        return null;
    }
}

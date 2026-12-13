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
    public void DxgiVramDetector_SelectPrimaryAdapter_PrefersDiscreteNvidiaOverIntelIgpu()
    {
        var intelIgpu = DxgiVramDetector.ClassifyGpu(0x8086u, 0x7D67u, "Intel(R) Graphics", 128, 24256);
        var rtx5070Ti = DxgiVramDetector.ClassifyGpu(0x10DEu, 0x2C05u, "NVIDIA GeForce RTX 5070 Ti", 16303, 24256);

        var selected = DxgiVramDetector.SelectPrimaryAdapter([intelIgpu, rtx5070Ti]);
        Assert.NotNull(selected);
        Assert.Equal(GpuVendor.Nvidia, selected!.Vendor);
        Assert.Equal(GpuArchitectureTier.NvidiaRtx40Plus, selected.Tier);
        Assert.Equal(16303, selected.DedicatedVramMb);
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
        Assert.Equal("桌面模式", desktop.ExperienceModeLabel);
        Assert.False(desktop.SupportsFullHardwareControl);
        Assert.False(desktop.ShouldManageTdpAndFan);
        Assert.True(desktop.IsDesktopOrLaptop);
        Assert.Equal("NVIDIA", desktop.GpuVendor);

        // Non-GPD Desktop requesting "full" must auto-downgrade to DesktopCompanion
        var desktopForceFull = DeviceProfileDetector.Detect(
            manufacturer: "ASUS",
            productName: "ROG STRIX B650E-F",
            baseboardProduct: "ROG STRIX B650E-F GAMING WIFI",
            gpuName: rtx3080.Description,
            gpdV2Connected: false,
            ecReady: false,
            hasBattery: false,
            primaryGpu: rtx3080,
            preferredExperienceMode: "full");

        Assert.Equal(AppExperienceMode.DesktopCompanion, desktopForceFull.ExperienceMode);
        Assert.False(desktopForceFull.SupportsFullHardwareControl);
        Assert.False(desktopForceFull.ShouldManageTdpAndFan);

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
        Assert.Equal("通用掌机模式", ally.ExperienceModeLabel);
        Assert.True(ally.IsHandheld);
        Assert.False(ally.SupportsFullHardwareControl);
        Assert.False(ally.ShouldManageTdpAndFan);

        // Non-GPD handheld (ROG Ally X) requesting "full" must auto-downgrade to HandheldCoexist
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

        Assert.Equal(AppExperienceMode.HandheldCoexist, allyOverrideFull.ExperienceMode);
        Assert.False(allyOverrideFull.SupportsFullHardwareControl);
        Assert.False(allyOverrideFull.ShouldManageTdpAndFan);

        // Other GPD handheld (GPD WIN MAX 3) supports opting into GpdFull
        var gpdMax3Full = DeviceProfileDetector.Detect(
            manufacturer: "GPD",
            productName: "GPD WIN MAX 3",
            baseboardProduct: "G1619-06",
            gpuName: "AMD Radeon(TM) 8060S Graphics",
            gpdV2Connected: false,
            ecReady: false,
            hasBattery: true,
            preferredExperienceMode: "full");

        Assert.Equal(AppExperienceMode.GpdFull, gpdMax3Full.ExperienceMode);
        Assert.True(gpdMax3Full.SupportsFullHardwareControl);
        Assert.True(gpdMax3Full.ShouldManageTdpAndFan);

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
        Assert.Equal("GPD 专享模式", win5.ExperienceModeLabel);
        Assert.True(win5.SupportsFullHardwareControl);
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

    [Fact]
    public void WebUi_DesktopCompanionMonitorAndCharts_AvoidsServiceNagAndStretchedSvgText()
    {
        string? repoRoot = FindRepoRootWithWebUi();
        Assert.NotNull(repoRoot);

        string appJs = File.ReadAllText(Path.Combine(repoRoot!, "src", "HaloDeck.App", "WebUI", "app.js"));
        string stylesCss = File.ReadAllText(Path.Combine(repoRoot!, "src", "HaloDeck.App", "WebUI", "styles.css"));

        Assert.Contains(".mon-kpi-grid.is-companion", stylesCss, StringComparison.Ordinal);
        Assert.Contains("mon-kpi-grid ${!monManageHw", appJs, StringComparison.Ordinal);
        Assert.Contains("RTSS 帧率采集就绪", appJs, StringComparison.Ordinal);
        Assert.Contains("sparkline-legend", appJs, StringComparison.Ordinal);

        int chartStart = appJs.IndexOf("function buildSvgChart(", StringComparison.Ordinal);
        Assert.True(chartStart > 0);
        int chartEnd = appJs.IndexOf("function formatSteadyBadge(", chartStart, StringComparison.Ordinal);
        Assert.True(chartEnd > chartStart);
        string chartFn = appJs.Substring(chartStart, chartEnd - chartStart);
        Assert.DoesNotContain("<text ", chartFn, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Intel(R) Core(TM) Ultra 7 265K", "Core Ultra 7 265K")]
    [InlineData("AMD Ryzen 7 9800X3D 8-Core Processor", "Ryzen 7 9800X3D")]
    [InlineData("AMD Ryzen AI Max+ 395 w/ Radeon 8060S", "Ryzen AI Max+ 395")]
    public void DeviceProfileDetector_ExtractShortCpuName_FormatsIntelAndAmdModels(string raw, string expected)
    {
        Assert.Equal(expected, DeviceProfileDetector.ExtractShortCpuName(raw));
    }

    [Fact]
    public void WebUi_DesktopMode_UsesRealHardwareModelsAndDynamicRefreshOptions()
    {
        string? repoRoot = FindRepoRootWithWebUi();
        Assert.NotNull(repoRoot);

        string appJs = File.ReadAllText(Path.Combine(repoRoot!, "src", "HaloDeck.App", "WebUI", "app.js"));
        Assert.Contains("function getRealGpuLabel()", appJs, StringComparison.Ordinal);
        Assert.Contains("function getRealCpuLabel()", appJs, StringComparison.Ordinal);
        Assert.Contains("function getRealRamLabel()", appJs, StringComparison.Ordinal);
        Assert.Contains("function buildGamePerfRefreshOptions(", appJs, StringComparison.Ordinal);
        Assert.Contains("NvidiaRtx40Plus", appJs, StringComparison.Ordinal);
        Assert.Contains("resolvePowerCeiling(", appJs, StringComparison.Ordinal);

        int tuneStart = appJs.IndexOf("function renderTuneView()", StringComparison.Ordinal);
        int tuneEnd = appJs.IndexOf("function renderLibraryView()", tuneStart, StringComparison.Ordinal);
        Assert.True(tuneStart > 0 && tuneEnd > tuneStart);
        string tuneFn = appJs.Substring(tuneStart, tuneEnd - tuneStart);
        Assert.Contains("const sys = snap?.systemControl || {};", tuneFn, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("HaloDeck.SingleInstance.Mutex", "Default", "HaloDeck.SingleInstance.Mutex")]
    [InlineData("HaloDeck.SingleInstance.Mutex", "default", "HaloDeck.SingleInstance.Mutex")]
    [InlineData("HaloDeck.SingleInstance.Mutex", null, "HaloDeck.SingleInstance.Mutex")]
    [InlineData("HaloDeck.SingleInstance.Mutex", "exebox-ABC123", "HaloDeck.SingleInstance.Mutex.exebox-ABC123")]
    public void App_ResolveSingleInstanceObjectName_ScopesNonDefaultDesktops(
        string baseName,
        string? desktopName,
        string expected)
    {
        Assert.Equal(expected, global::HaloDeck.App.App.ResolveSingleInstanceObjectName(baseName, desktopName));
    }

    [Fact]
    public void PresetCatalog_Rtx40Plus_RanksFourDedicatedRtx4050PresetsWithoutLegacy2030Clutter()
    {
        var rtx5070Ti = DxgiVramDetector.ClassifyGpu(0x10DEu, 0x2C05u, "NVIDIA GeForce RTX 5070 Ti", 16303, 24256);
        var top4 = PresetCatalog.GetPresetsForGpu(rtx5070Ti).Take(4).ToList();

        Assert.Equal("nvidia-rtx40-50-dlss", top4[0].Id);
        Assert.All(top4, p =>
        {
            Assert.StartsWith("nvidia-rtx40-50-", p.Id, StringComparison.Ordinal);
            Assert.False(p.Config.EnableFakenvapi);
            Assert.False(p.Config.SpoofDxgi);
            Assert.False(string.IsNullOrWhiteSpace(p.Subtitle));
        });
    }

    [Fact]
    public void CompatPresetsJson_ExpandedCatalogCoversRecentReleasesAndConcreteParams()
    {
        string? repoRoot = FindRepoRootWithCompatJson();
        Assert.NotNull(repoRoot);

        var catalog = GameCompatibilityCatalog.LoadFromAppBaseOrDefault(repoRoot);
        Assert.True(catalog.Count >= 40, $"Expected >= 40 community recipes, found {catalog.Count}");

        var crimson = catalog.Match("steam:3321460", "Crimson Desert Enhanced", @"D:\Steam\CrimsonDesert.exe");
        Assert.NotNull(crimson);
        Assert.Equal("dxgi.dll", crimson!.RecommendedProxyDll);

        var nioh3 = catalog.Match("steam:3681010", "Nioh 3", @"D:\Steam\nioh3.exe");
        Assert.NotNull(nioh3);

        var pbz = catalog.Match("steam:4115450", "Phantom Blade Zero", @"D:\Steam\PBZ-Win64-Shipping.exe");
        Assert.NotNull(pbz);

        var doom = catalog.Match("steam:3017860", "DOOM: The Dark Ages", @"D:\Steam\DOOMTheDarkAges.exe");
        Assert.NotNull(doom);
        Assert.Equal("winmm.dll", doom!.RecommendedProxyDll);
    }

    [Fact]
    public void WebUi_DynamicMonitorFpsCaps_MaximizedLayoutAndCompatBrowser_AreWired()
    {
        string? repoRoot = FindRepoRootWithWebUi();
        Assert.NotNull(repoRoot);

        string appJs = File.ReadAllText(Path.Combine(repoRoot!, "src", "HaloDeck.App", "WebUI", "app.js"));
        string stylesCss = File.ReadAllText(Path.Combine(repoRoot!, "src", "HaloDeck.App", "WebUI", "styles.css"));

        Assert.Contains("function computeVrrFpsCap(", appJs, StringComparison.Ordinal);
        Assert.Contains("function buildRtssCapPresets(", appJs, StringComparison.Ordinal);
        Assert.Contains("function buildOptiFpsLimitOptions(", appJs, StringComparison.Ordinal);
        Assert.Contains("function openCustomOptiFpsModal(", appJs, StringComparison.Ordinal);
        Assert.Contains("function openCompatCatalogModal(", appJs, StringComparison.Ordinal);
        Assert.Contains("function buildResolutionOptions(", appJs, StringComparison.Ordinal);
        Assert.Contains("resStr.startsWith(\"2560x\")", appJs, StringComparison.Ordinal);
        Assert.Contains("resStr.startsWith(\"3840x\")", appJs, StringComparison.Ordinal);
        Assert.Contains("gpu-preset-explain", appJs, StringComparison.Ordinal);
        Assert.Contains("compat-param-chips", appJs, StringComparison.Ordinal);

        Assert.Contains("max-width: 1720px;", stylesCss, StringComparison.Ordinal);
        Assert.Contains("grid-auto-rows: minmax(48px, 60px);", stylesCss, StringComparison.Ordinal);
        Assert.Contains(".gpu-preset-explain", stylesCss, StringComparison.Ordinal);
        Assert.Contains(".compat-browser-modal", stylesCss, StringComparison.Ordinal);
    }

    [Fact]
    public void PresetCatalog_DlssNativeMfgPassthrough_DisablesOptiScalerFgHooksCleanly()
    {
        var preset = PresetCatalog.GetById("nvidia-rtx40-50-dlss-mfg");
        Assert.Equal("dlssg_native", preset.Config.FgType);
        Assert.Equal("dlss", preset.Config.SrMode);
        Assert.False(preset.Config.EnableFakenvapi);
        Assert.False(preset.Config.SpoofDxgi);
        Assert.False(preset.Config.StreamlineSpoofing);

        var ini = IniDocument.Parse("[FSR]\nFsr4GpuSupport=auto\n[FrameGen]\nEnabled=auto\nFGInput=auto\nFGOutput=auto\n");
        PresetCatalog.ApplyToIni(ini, preset.Config, gameHasNativeDlssG: true);

        Assert.Equal("dlss", ini.Get("Upscalers", "Dx12Upscaler"));
        Assert.Equal("false", ini.Get("FrameGen", "Enabled"));
        Assert.Equal("nofg", ini.Get("FrameGen", "FGInput"));
        Assert.Equal("nofg", ini.Get("FrameGen", "FGOutput"));
    }

    [Fact]
    public void GameCompatibilityCatalog_ParsesAndMergesOfficialOptiScalerWikiMarkdown()
    {
        const string sampleMd = """
            | Game | Compatibility | Upscaler <br>Inputs | OptiPatcher <br>Support | Notes | Images |
            | ---- | :-----------: | :-----------------: | :---------------------: | ----- | :----: |
            | [Alan Wake 2](Alan-Wake-II) | ✅ | DLSS |  | Northlight engine works great | [1](https://example.com/1) |
            | [7 Days To Die](7-Days-to-Die) | ✅ | DLSS |  | Make sure **EAC** is disabled. Use `winmm.dll` if needed. |  |
            | [Avowed](Avowed) | ✅ | DLSS, FSR3 | ✨ | FSR4 requires **AutoExposure ON** |  |
            | Atlas Fallen: Reign Of Sand | ❌ |  |  | OptiScaler cannot hook this game's FSR2 inputs. |  |
            """;

        var wiki = GameCompatibilityCatalog.ParseWikiCompatibilityMarkdown(sampleMd);
        Assert.Equal(4, wiki.Count);

        var aw2 = wiki.Single(e => e.Title == "Alan Wake 2");
        Assert.Equal("verified", aw2.Status);
        Assert.Equal("https://github.com/optiscaler/OptiScaler/wiki/Alan-Wake-II", aw2.WikiUrl);
        Assert.Equal("DLSS", aw2.SupportedInputs);
        Assert.Equal("optiscaler-wiki", aw2.Source);

        var sevenDays = wiki.Single(e => e.Title == "7 Days To Die");
        Assert.Equal("caution", sevenDays.Status);
        Assert.Equal("winmm.dll", sevenDays.RecommendedProxyDll);

        var avowed = wiki.Single(e => e.Title == "Avowed");
        Assert.True(avowed.EnableOptiPatcher);

        var atlas = wiki.Single(e => e.Title.StartsWith("Atlas Fallen", StringComparison.Ordinal));
        Assert.Equal("not_working", atlas.Status);

        var curated = new List<GameCompatPresetEntry>
        {
            new()
            {
                Id = "alan-wake-2",
                Title = "心灵杀手 2 (Alan Wake 2)",
                TitleKeywords = ["Alan Wake 2", "心灵杀手2"],
                RecommendedProxyDll = "dxgi.dll",
                Note = "精选中文备注"
            }
        };

        var (merged, added) = GameCompatibilityCatalog.MergeEntries(curated, wiki);
        Assert.Equal(3, added);
        Assert.Equal(4, merged.Count);
        var mergedAw2 = merged.Single(e => e.Id == "alan-wake-2");
        Assert.Equal("精选中文备注", mergedAw2.Note);
        Assert.Equal("https://github.com/optiscaler/OptiScaler/wiki/Alan-Wake-II", mergedAw2.WikiUrl);
        Assert.Equal("DLSS", mergedAw2.SupportedInputs);
    }

    [Fact]
    public void Issue10Fixes_LiveFanCurveDom_PointerFocusGuard_AndResponsiveResizableWindow_AreWired()
    {
        string? repoRoot = FindRepoRootWithWebUi();
        Assert.NotNull(repoRoot);

        string appJs = File.ReadAllText(Path.Combine(repoRoot!, "src", "HaloDeck.App", "WebUI", "app.js"));
        string stylesCss = File.ReadAllText(Path.Combine(repoRoot!, "src", "HaloDeck.App", "WebUI", "styles.css"));
        string mainWinCs = File.ReadAllText(Path.Combine(repoRoot!, "src", "HaloDeck.App", "MainWindow.xaml.cs"));

        // 1. Live fan curve badge + SVG dot updated inside patchLiveTelemetryDom
        Assert.Contains("data-fan-curve-live-badge", appJs, StringComparison.Ordinal);
        Assert.Contains("data-fan-curve-live-dot", appJs, StringComparison.Ordinal);
        Assert.Contains("computeFanCurveSvgCoord(", appJs, StringComparison.Ordinal);

        // 2. Spatial focus ring never lingers during pointer/slider interaction
        Assert.Contains("if (state.lastInputModality !== \"gamepad\") return;", appJs, StringComparison.Ordinal);
        Assert.Contains("if (!isMatch && document.activeElement === btn)", appJs, StringComparison.Ordinal);

        // 3. Bento layout uses minmax(0, ...), natural content sizing (no 4K stretch or narrow clip), and responsive breakpoints
        Assert.Contains("grid-template-columns: minmax(0, 1.05fr) minmax(0, 1fr);", stylesCss, StringComparison.Ordinal);
        Assert.Contains(".bento-av-card .seg-group,", stylesCss, StringComparison.Ordinal);
        Assert.Contains("@media (max-width: 1080px)", stylesCss, StringComparison.Ordinal);
        Assert.DoesNotContain("flex: 1.18;", stylesCss, StringComparison.Ordinal);
        Assert.DoesNotContain("flex: 0.82;", stylesCss, StringComparison.Ordinal);

        // 4. MainWindow exposes WPF WindowChrome resize border around WebView2 & handles DisplaySettingsChanged
        Assert.Contains("SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;", mainWinCs, StringComparison.Ordinal);
        Assert.Contains("ClampWindowToWorkArea()", mainWinCs, StringComparison.Ordinal);
        Assert.Contains("ConsoleWebView.Margin = _isFullscreen ? new Thickness(0) : new Thickness(4);", mainWinCs, StringComparison.Ordinal);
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

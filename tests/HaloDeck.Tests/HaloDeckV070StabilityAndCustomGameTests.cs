using HaloDeck.Core.Analysis;
using HaloDeck.Core.Components;
using HaloDeck.Core.Discovery;
using HaloDeck.Core.Injection;
using HaloDeck.Core.Models;
using HaloDeck.Core.Services;
using Xunit;

namespace HaloDeck.Tests;

public sealed class HaloDeckV070StabilityAndCustomGameTests
{
    [Fact]
    public void RawInputModifierTracker_TracksModifiersAcrossUipiAndExpiresStaleKeys()
    {
        var tracker = new RawInputModifierTracker();

        // Press LCtrl + LAlt via WM_INPUT make packets
        tracker.UpdateKey(0xA2 /* VK_LCONTROL */, isBreak: false, nowMs: 1000);
        tracker.UpdateKey(0xA4 /* VK_LMENU */, isBreak: false, nowMs: 1015);
        Assert.Equal(RawInputModifierTracker.ModControl | RawInputModifierTracker.ModAlt, tracker.GetActiveModifiers(1050));

        // Generic VK_CONTROL break clears LCtrl while Alt remains held
        tracker.UpdateKey(0x11 /* VK_CONTROL */, isBreak: true, nowMs: 1100);
        Assert.Equal(RawInputModifierTracker.ModAlt, tracker.GetActiveModifiers(1120));

        // Missed break packet expires automatically after StaleKeyTimeoutMs so modifier never sticks
        Assert.Equal(0u, tracker.GetActiveModifiers(1015 + RawInputModifierTracker.StaleKeyTimeoutMs + 50));
    }

    [Fact]
    public void FrontendFocusArbitrator_ProtectsQamDuringColdInitAndFocusStealResistance()
    {
        // While WebView2 is cold-booting on first summon, never auto-dismiss QAM even past 450ms
        Assert.False(FrontendFocusArbitrator.ShouldAutoDismissQamOnExternalForeground(
            qamInteractiveVisible: true,
            msSinceShown: 1800,
            foregroundHwnd: 0x2222,
            foregroundPid: 7777,
            selfPid: 1000,
            tabTipVisible: false,
            externalForegroundIsElevated: false,
            selfIsElevated: true,
            qamWebViewInitialized: false,
            qamEverFocusedSinceShow: false));

        // If ACE / fullscreen game prevented QAM from ever taking foreground focus once, do not auto-kill QAM
        Assert.False(FrontendFocusArbitrator.ShouldAutoDismissQamOnExternalForeground(
            qamInteractiveVisible: true,
            msSinceShown: 2500,
            foregroundHwnd: 0x2222,
            foregroundPid: 7777,
            selfPid: 1000,
            tabTipVisible: false,
            externalForegroundIsElevated: true,
            selfIsElevated: true,
            qamWebViewInitialized: true,
            qamEverFocusedSinceShow: false));

        // Gamepad navigation still targets QAM when focus was never acquired
        Assert.Equal("qam", FrontendFocusArbitrator.ResolveActiveUiTarget(
            qamInteractiveVisible: true,
            qamActiveOrForeground: false,
            mainVisible: false,
            mainActiveOrForeground: false,
            desktopHasNoForeground: false,
            qamFocusBlockedByElevation: false,
            tabTipVisible: false,
            qamEverFocusedSinceShow: false));

        // Once QAM DID acquire focus and user later clicks back into game past grace window -> auto-dismisses normally
        Assert.True(FrontendFocusArbitrator.ShouldAutoDismissQamOnExternalForeground(
            qamInteractiveVisible: true,
            msSinceShown: 900,
            foregroundHwnd: 0x2222,
            foregroundPid: 7777,
            selfPid: 1000,
            tabTipVisible: false,
            externalForegroundIsElevated: false,
            selfIsElevated: true,
            qamWebViewInitialized: true,
            qamEverFocusedSinceShow: true));
    }

    [Fact]
    public void AntiCheatDetector_DetectsTencentAceWutheringWavesFiles()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), "HaloDeckAceTest_" + Guid.NewGuid().ToString("N"));
        string aceDir = Path.Combine(tempRoot, "Client", "Binaries", "Win64", "AntiCheatExpert");
        Directory.CreateDirectory(aceDir);
        try
        {
            File.WriteAllText(Path.Combine(aceDir, "ACE-Guard.dll"), "stub");
            File.WriteAllText(Path.Combine(aceDir, "SGuardSvc64.exe"), "stub");

            var info = AntiCheatDetector.Detect(tempRoot, Path.Combine(tempRoot, "Client", "Binaries", "Win64"));
            Assert.True(info.HasAntiCheat);
            Assert.Equal(AntiCheatRiskLevel.HighRisk, info.RiskLevel);
            Assert.Contains(info.DetectedSystems, s => s.Contains("ACE", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            try { Directory.Delete(tempRoot, recursive: true); } catch { }
        }
    }

    [Fact]
    public void GameArtworkScraper_InfersSmartTitlesAndResolvesKnownAliases()
    {
        string tempBase = Path.Combine(Path.GetTempPath(), "HaloDeckTitleTest_" + Guid.NewGuid().ToString("N"));
        try
        {
            // Unreal layout like Wuthering Waves: Wuthering Waves Game\Client\Binaries\Win64\Client-Win64-Shipping.exe
            string wuwaRoot = Path.Combine(tempBase, "Wuthering Waves Game");
            string wuwaBin = Path.Combine(wuwaRoot, "Client", "Binaries", "Win64");
            Directory.CreateDirectory(wuwaBin);
            Directory.CreateDirectory(Path.Combine(wuwaRoot, "Engine"));
            string wuwaExe = Path.Combine(wuwaBin, "Client-Win64-Shipping.exe");
            File.WriteAllBytes(wuwaExe, new byte[] { 0x4D, 0x5A });

            string resolvedRoot = GameArtworkScraper.ResolveSmartInstallRoot(wuwaExe);
            Assert.Equal(Path.GetFullPath(wuwaRoot), Path.GetFullPath(resolvedRoot));

            string inferredTitle = GameArtworkScraper.InferCustomGameTitle(wuwaExe, resolvedRoot);
            Assert.Equal("Wuthering Waves", inferredTitle);

            var (wuwaAppId, wuwaQuery) = GameArtworkScraper.ResolveSearchHint(inferredTitle, resolvedRoot);
            Assert.Equal(3513350, wuwaAppId);
            Assert.Equal("Wuthering Waves", wuwaQuery);

            // Chinese alias lookup
            var (cnAppId, _) = GameArtworkScraper.ResolveSearchHint("鸣潮");
            Assert.Equal(3513350, cnAppId);

            // CamelCase executable stem like Cyberpunk2077.exe
            string cpDir = Path.Combine(tempBase, "Cyberpunk 2077", "bin", "x64");
            Directory.CreateDirectory(cpDir);
            string cpExe = Path.Combine(cpDir, "Cyberpunk2077.exe");
            File.WriteAllBytes(cpExe, new byte[] { 0x4D, 0x5A });
            Assert.Equal("Cyberpunk 2077", GameArtworkScraper.InferCustomGameTitle(cpExe, Path.Combine(tempBase, "Cyberpunk 2077")));
        }
        finally
        {
            try { Directory.Delete(tempBase, recursive: true); } catch { }
        }
    }

    [Fact]
    public void GameArtworkScraper_ParsesSteamBrowseJsonAndPrefersBaseGameOverDemo()
    {
        const string browseJson = """
        {
          "response": {
            "store_items": [
              {
                "name": "Wuthering Waves",
                "assets": {
                  "asset_url_format": "steam/apps/3513350/${FILENAME}?t=1794439536",
                  "library_capsule": "hash1/library_capsule_schinese.jpg",
                  "library_capsule_2x": "hash1/library_capsule_schinese_2x.jpg",
                  "library_hero_2x": "hash2/library_hero_schinese_2x.jpg"
                }
              }
            ]
          }
        }
        """;

        var (cover, hero, name) = GameArtworkScraper.ParseSteamBrowseItemJson(browseJson, 3513350);
        Assert.Equal("Wuthering Waves", name);
        Assert.Equal("https://shared.fastly.steamstatic.com/store_item_assets/steam/apps/3513350/hash1/library_capsule_schinese_2x.jpg?t=1794439536", cover);
        Assert.Equal("https://shared.fastly.steamstatic.com/store_item_assets/steam/apps/3513350/hash2/library_hero_schinese_2x.jpg?t=1794439536", hero);

        const string searchJson = """
        {
          "total": 2,
          "items": [
            { "id": 3313090, "name": "黑神话：悟空 Demo" },
            { "id": 2358720, "name": "黑神话：悟空" }
          ]
        }
        """;
        var picked = GameArtworkScraper.PickBestSteamSearchItem(searchJson, "黑神话：悟空");
        Assert.NotNull(picked);
        Assert.Equal(2358720, picked!.Value.AppId);
    }

    [Fact]
    public void GameLibraryService_CustomGameAddRenameCoverAndDelete_WorksEndToEnd()
    {
        string tempAppData = Path.Combine(Path.GetTempPath(), "HaloDeckLibAppData_" + Guid.NewGuid().ToString("N"));
        string tempGameBase = Path.Combine(Path.GetTempPath(), "HaloDeckCustomGame_" + Guid.NewGuid().ToString("N"));
        string gameRoot = Path.Combine(tempGameBase, "Wuthering Waves Game");
        string win64Dir = Path.Combine(gameRoot, "Client", "Binaries", "Win64");
        Directory.CreateDirectory(tempAppData);
        Directory.CreateDirectory(win64Dir);
        Directory.CreateDirectory(Path.Combine(gameRoot, "Engine"));

        try
        {
            string fakeExe = Path.Combine(win64Dir, "Client-Win64-Shipping.exe");
            File.WriteAllBytes(fakeExe, new byte[] { 0x4D, 0x5A, 0x90, 0x00 });

            string fakeCover = Path.Combine(tempGameBase, "poster.png");
            File.WriteAllBytes(fakeCover, new byte[2048]);

            var compMgr = new ComponentManager(tempAppData);
            var engine = new InjectionEngine(compMgr);
            var lib = new GameLibraryService(engine, tempAppData);

            // Add custom game -> infers "Wuthering Waves" instead of "Client-Win64-Shipping"
            var added = lib.AddCustomGame(fakeExe);
            Assert.StartsWith("custom:", added.Id);
            Assert.Equal(GamePlatform.Custom, added.Platform);
            Assert.Equal("Wuthering Waves", added.Title);

            // Import local cover -> cached under covers.halodeck.local
            var imported = lib.ArtworkScraper.ImportLocalCoverFile(added.Id, fakeCover);
            Assert.True(imported.Found);
            Assert.StartsWith("https://covers.halodeck.local/", imported.CoverImageUrl);

            // Rename custom game + save cover metadata
            Assert.True(lib.UpdateCustomGameMetadata(added.Id, newTitle: "鸣潮", coverImageUrl: imported.CoverImageUrl));
            var (cachedCover, _) = lib.ArtworkScraper.TryGetCachedArtwork(added.Id);
            Assert.False(string.IsNullOrWhiteSpace(cachedCover));

            // Remove custom game -> deletes both custom_games.json entry and cached cover file
            lib.RemoveCustomGame(added.Id);
            var (afterDelCover, _) = lib.ArtworkScraper.TryGetCachedArtwork(added.Id);
            Assert.Null(afterDelCover);

            lib.ArtworkScraper.Dispose();
        }
        finally
        {
            try { Directory.Delete(tempAppData, recursive: true); } catch { }
            try { Directory.Delete(tempGameBase, recursive: true); } catch { }
        }
    }
}

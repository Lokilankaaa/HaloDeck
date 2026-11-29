using HaloDeck.Core.Config;
using HaloDeck.Core.Models;
using HaloDeck.Core.Services;
using Xunit;

namespace HaloDeck.Tests;

public sealed class MouseKeyQamDecoupleTests
{
    [Fact]
    public void FreshAppSettings_KeepsPhysicalMouseKeyEnabledAndGuideDisabledByDefault()
    {
        var settings = new AppSettings();

        Assert.True(settings.InterceptPhysicalMenuButton);
        Assert.False(settings.InterceptGuideMenuButton);
        Assert.Equal(1, settings.GuideMenuButtonSchemaVersion);

        var diagInput = new DiagnosticReportInput();
        Assert.True(diagInput.InterceptPhysicalMenuButton);
        Assert.False(diagInput.InterceptGuideMenuButton);
    }

    [Fact]
    public void SettingsStore_MigratesLegacyV0632MenuGuideMergeOnce()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "HaloDeck_MouseKeyMig_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var store = new SettingsStore(tempDir);

            // Case 1: Legacy settings where merged switch had Guide=true and user tried turning both off
            File.WriteAllText(store.SettingsFilePath, """
                {
                  "interceptPhysicalMenuButton": false,
                  "interceptGuideMenuButton": true,
                  "backButtonHotkeysSchemaVersion": 1,
                  "currentTdpWatts": 40
                }
                """);

            var migrated = store.Load();
            Assert.True(migrated.InterceptPhysicalMenuButton);
            Assert.False(migrated.InterceptGuideMenuButton);
            Assert.Equal(1, migrated.GuideMenuButtonSchemaVersion);

            // Case 2: Legacy settings where both were true (default in <= v0.6.3.2)
            File.WriteAllText(store.SettingsFilePath, """
                {
                  "interceptPhysicalMenuButton": true,
                  "interceptGuideMenuButton": true,
                  "backButtonHotkeysSchemaVersion": 1
                }
                """);

            var migratedDefault = store.Load();
            Assert.True(migratedDefault.InterceptPhysicalMenuButton);
            Assert.False(migratedDefault.InterceptGuideMenuButton);
            Assert.Equal(1, migratedDefault.GuideMenuButtonSchemaVersion);
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    [Fact]
    public void SettingsStore_PreservesExplicitUserChoicesAfterMigrationSchemaV1()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "HaloDeck_MouseKeyPreserve_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var store = new SettingsStore(tempDir);

            // Explicit user choice: disable F13 physical mouse key AND enable Guide 0x0400
            File.WriteAllText(store.SettingsFilePath, """
                {
                  "interceptPhysicalMenuButton": false,
                  "interceptGuideMenuButton": true,
                  "guideMenuButtonSchemaVersion": 1,
                  "backButtonHotkeysSchemaVersion": 1
                }
                """);

            var loaded = store.Load();
            Assert.False(loaded.InterceptPhysicalMenuButton);
            Assert.True(loaded.InterceptGuideMenuButton);
            Assert.Equal(1, loaded.GuideMenuButtonSchemaVersion);

            // Round-trip via Save/Load with both disabled
            loaded.InterceptPhysicalMenuButton = false;
            loaded.InterceptGuideMenuButton = false;
            store.Save(loaded);

            var reloaded = store.Load();
            Assert.False(reloaded.InterceptPhysicalMenuButton);
            Assert.False(reloaded.InterceptGuideMenuButton);
            Assert.Equal(1, reloaded.GuideMenuButtonSchemaVersion);
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    [Fact]
    public void GuideMenuTriggerGuard_RepeatedResetWhenGuideDisabled_PreservesF13ClaimAndDebounce()
    {
        var guard = new GuideMenuTriggerGuard(maxShortPressMs: 450, debounceMs: 350);

        // Simulate poll ticks calling Reset() while InterceptGuideMenuButton == false
        for (int i = 0; i < 10; i++)
        {
            guard.Reset();
        }

        // First F13 event (e.g. WM_HOTKEY id=0x5111) claims QAM toggle
        Assert.True(guard.TryClaimQamMenuToggle(10_000));

        // Poll tick resets Guide state 10ms later; _lastTriggerTickMs MUST NOT be cleared
        guard.Reset();

        // Simultaneous F13 from GetAsyncKeyState / RawInput / LLHook within 350ms MUST still be deduplicated
        Assert.False(guard.TryClaimQamMenuToggle(10_015));
        guard.Reset();
        Assert.False(guard.TryClaimQamMenuToggle(10_120));
        guard.Reset();
        Assert.False(guard.TryClaimQamMenuToggle(10_349));

        // After 350ms debounce window, next F13 press claims cleanly despite repeated Reset() calls
        guard.Reset();
        Assert.True(guard.TryClaimQamMenuToggle(10_360));
    }

    [Fact]
    public void KeyCaptureDiagnosticSession_ReportLabelsMouseKeyF13Clearly()
    {
        var session = new KeyCaptureDiagnosticSession(startTickMs: 5_000);
        session.Record(5_120, "RegisterHotKey", "WM_HOTKEY id=0x5111", "5111", wouldTriggerQam: true);

        var env = new KeyCaptureEnvironmentInfo(
            SelfElevated: false,
            RegisterHotKeyF13Ok: true,
            RegisterHotKeyF13Error: 0,
            GpdVendorHidConnected: true,
            GpdVendorHidDevice: "2F24:0137 (UP=0xFF00)",
            GpdVendorHidError: "",
            XInputBackend: "xinput1_4.dll (#100 Ex)",
            ConnectedXInputCount: 1,
            GpdToolRunning: false,
            GpdToolElevated: false,
            GpdToolServiceRunning: false,
            FirmwareX: "3.06",
            FirmwareK: "1.08",
            InterceptPhysicalMenuButton: true,
            InterceptGuideMenuButton: false);

        var report = session.BuildReport(env, durationMs: 5000);
        Assert.Contains("切换鼠标键(F13)拦截=开 | Guide(0x0400)=关", report.CopyableReport);
    }
}

using HaloDeck.Core.Config;
using HaloDeck.Core.Models;
using HaloDeck.Core.Services;
using Xunit;

namespace HaloDeck.Tests;

public sealed class HaloDeckV067ToolboxRtssVrrTests
{
    [Theory]
    [InlineData(48u, 1u, 120u, 1u, 48)]
    [InlineData(60u, 1u, 120u, 1u, 60)]
    [InlineData(75u, 1u, 120u, 1u, 75)]
    [InlineData(100u, 1u, 120u, 1u, 100)]
    [InlineData(60000u, 1001u, 120000u, 1000u, 60)]
    public void DisplayRefreshModeResolver_PrefersVirtualFixedRate_WhenVrrPanelPhysicalIs120Hz(
        uint targetNum, uint targetDen, uint physicalNum, uint physicalDen, int expectedHz)
    {
        var resolved = DisplayRefreshModeResolver.ResolveFromCcd(
            pathFlags: DisplayRefreshModeResolver.PathActive,
            targetRateNumerator: targetNum,
            targetRateDenominator: targetDen,
            targetModeVSyncNumerator: physicalNum,
            targetModeVSyncDenominator: physicalDen,
            fallbackDevModeHz: 120);

        Assert.False(resolved.IsDynamicRefreshRate);
        Assert.Equal(expectedHz, resolved.RefreshRateHz);
        Assert.Equal(expectedHz, resolved.BaseRefreshRateHz);
    }

    [Fact]
    public void DisplayRefreshModeResolver_PreservesDynamicRefreshCeiling_WhenBoostFlagIsSet()
    {
        var resolved = DisplayRefreshModeResolver.ResolveFromCcd(
            pathFlags: DisplayRefreshModeResolver.PathActive | DisplayRefreshModeResolver.PathBoostRefreshRate,
            targetRateNumerator: 60u,
            targetRateDenominator: 1u,
            targetModeVSyncNumerator: 120u,
            targetModeVSyncDenominator: 1u,
            fallbackDevModeHz: 120);

        Assert.True(resolved.IsDynamicRefreshRate);
        Assert.Equal(120, resolved.RefreshRateHz);
        Assert.Equal(60, resolved.BaseRefreshRateHz);
    }

    [Fact]
    public void SettingsStore_RoundTripsRtssFpsLimitAndCustomQuickActions()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"halodeck-v067-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var store = new SettingsStore(Path.Combine(tempDir, "settings.json"));
            var defaults = store.Load();
            Assert.Equal(0, defaults.RtssFpsLimit);
            Assert.NotNull(defaults.CustomQuickActions);
            Assert.Empty(defaults.CustomQuickActions);

            defaults.RtssFpsLimit = 60;
            defaults.CustomQuickActions = new List<CustomQuickAction>
            {
                new()
                {
                    Id = "qa_notepad",
                    Name = "记事本",
                    Path = @"C:\Windows\System32\notepad.exe",
                    Arguments = ""
                },
                new()
                {
                    Id = "qa_steam",
                    Name = "Steam 大屏",
                    Path = "steam://open/bigpicture",
                    Arguments = ""
                }
            };
            store.Save(defaults);

            var reloaded = store.Load();
            Assert.Equal(60, reloaded.RtssFpsLimit);
            Assert.Equal(2, reloaded.CustomQuickActions.Count);
            Assert.Equal("qa_notepad", reloaded.CustomQuickActions[0].Id);
            Assert.Equal("记事本", reloaded.CustomQuickActions[0].Name);
            Assert.Equal(@"C:\Windows\System32\notepad.exe", reloaded.CustomQuickActions[0].Path);
            Assert.Equal("steam://open/bigpicture", reloaded.CustomQuickActions[1].Path);
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }
}

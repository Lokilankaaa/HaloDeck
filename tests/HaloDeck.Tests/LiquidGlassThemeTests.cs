using HaloDeck.Core.Models;
using HaloDeck.Core.Plugins;
using Xunit;

namespace HaloDeck.Tests;

public sealed class LiquidGlassThemeTests
{
    [Theory]
    [InlineData(null, "aurora")]
    [InlineData("", "aurora")]
    [InlineData("aurora", "aurora")]
    [InlineData("frost", "frost")]
    [InlineData("FROST", "frost")]
    [InlineData("liquid-dark", "liquid-dark")]
    [InlineData("liquid", "liquid-dark")]
    [InlineData("glass", "liquid-dark")]
    [InlineData("liquid-light", "liquid-light")]
    [InlineData("glass-light", "liquid-light")]
    [InlineData("unknown-theme", "aurora")]
    public void NormalizeUiTheme_ResolvesAllFourThemesAndAliases(string? raw, string expected)
    {
        Assert.Equal(expected, UiThemeCatalog.Normalize(raw));
    }

    [Fact]
    public void IsLightAndIsGlass_MatchAllFourBuiltInThemes()
    {
        Assert.False(UiThemeCatalog.IsLight("aurora"));
        Assert.False(UiThemeCatalog.IsGlass("aurora"));

        Assert.True(UiThemeCatalog.IsLight("frost"));
        Assert.False(UiThemeCatalog.IsGlass("frost"));

        Assert.False(UiThemeCatalog.IsLight("liquid-dark"));
        Assert.True(UiThemeCatalog.IsGlass("liquid-dark"));

        Assert.True(UiThemeCatalog.IsLight("liquid-light"));
        Assert.True(UiThemeCatalog.IsGlass("liquid-light"));
    }

    [Fact]
    public void ResolveBackdropMode_UsesThemeDefaultAndRespectsPluginOverride()
    {
        Assert.Equal(WindowBackdropMode.None, UiThemeCatalog.ResolveBackdropMode("aurora"));
        Assert.Equal(WindowBackdropMode.None, UiThemeCatalog.ResolveBackdropMode("frost"));
        Assert.Equal(WindowBackdropMode.AcrylicDark, UiThemeCatalog.ResolveBackdropMode("liquid-dark"));
        Assert.Equal(WindowBackdropMode.AcrylicLight, UiThemeCatalog.ResolveBackdropMode("liquid-light"));

        var pluginGlass = new Dictionary<string, string> { ["--hd-window-backdrop"] = "acrylic-light" };
        Assert.Equal(WindowBackdropMode.AcrylicLight, UiThemeCatalog.ResolveBackdropMode("aurora", pluginGlass));

        var pluginOptOut = new Dictionary<string, string> { ["--hd-window-backdrop"] = "none" };
        Assert.Equal(WindowBackdropMode.None, UiThemeCatalog.ResolveBackdropMode("liquid-dark", pluginOptOut));

        var pluginMica = new Dictionary<string, string> { ["--hd-window-backdrop"] = "mica-dark" };
        Assert.Equal(WindowBackdropMode.MicaDark, UiThemeCatalog.ResolveBackdropMode("frost", pluginMica));
    }

    [Fact]
    public void PluginThemeAllowlist_PermitsWindowBackdropTokenSafely()
    {
        Assert.Contains("--hd-window-backdrop", PluginStoreService.AllowedThemeVariables);

        string tempRoot = Path.Combine(Path.GetTempPath(), $"hd_glass_test_{Guid.NewGuid():N}");
        try
        {
            var store = new PluginStoreService(tempRoot);
            var applied = store.SetThemeOverride("halodeck.skin-studio", new Dictionary<string, string>
            {
                ["--hd-window-backdrop"] = "acrylic-dark",
                ["--accent"] = "#38bdf8"
            });

            Assert.Equal("acrylic-dark", applied.Variables["--hd-window-backdrop"]);

            Assert.Throws<ArgumentException>(() =>
                store.SetThemeOverride("halodeck.skin-studio", new Dictionary<string, string>
                {
                    ["--hd-window-backdrop"] = "url(javascript:alert(1))"
                }));
        }
        finally
        {
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }
        }
    }
}

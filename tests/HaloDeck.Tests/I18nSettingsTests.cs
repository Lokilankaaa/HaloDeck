using HaloDeck.Core.Config;
using HaloDeck.Core.Models;
using HaloDeck.Core.Services;
using Xunit;

namespace HaloDeck.Tests;

public sealed class I18nSettingsTests
{
    [Fact]
    public void AppSettings_DefaultUiLanguage_IsAuto()
    {
        var settings = new AppSettings();
        Assert.Equal("auto", settings.UiLanguage);
    }

    [Theory]
    [InlineData(null, "auto")]
    [InlineData("", "auto")]
    [InlineData("   ", "auto")]
    [InlineData("auto", "auto")]
    [InlineData("unknown", "auto")]
    [InlineData("ja-JP", "auto")]
    [InlineData("en", "en-US")]
    [InlineData("en-us", "en-US")]
    [InlineData("en_US", "en-US")]
    [InlineData("EN-GB", "en-US")]
    [InlineData("english", "en-US")]
    [InlineData("zh", "zh-CN")]
    [InlineData("zh-cn", "zh-CN")]
    [InlineData("zh_CN", "zh-CN")]
    [InlineData("zh-Hans", "zh-CN")]
    [InlineData("zh-TW", "zh-CN")]
    [InlineData("chinese", "zh-CN")]
    public void NormalizeUiLanguage_MapsExpectedTokens(string? raw, string expected)
    {
        Assert.Equal(expected, UiLanguageResolver.NormalizeUiLanguage(raw));
    }

    [Theory]
    [InlineData("auto", "zh-CN", "zh-CN")]
    [InlineData("auto", "zh-Hans-CN", "zh-CN")]
    [InlineData("auto", "zh-TW", "zh-CN")]
    [InlineData("auto", "en-US", "en-US")]
    [InlineData("auto", "en-GB", "en-US")]
    [InlineData("auto", "ja-JP", "en-US")]
    [InlineData("auto", "de-DE", "en-US")]
    [InlineData("en-US", "zh-CN", "en-US")]
    [InlineData("en", "zh-CN", "en-US")]
    [InlineData("zh-CN", "en-US", "zh-CN")]
    [InlineData("zh", "ja-JP", "zh-CN")]
    public void ResolveEffectiveLanguage_FollowsPreferenceAndOsCulture(string pref, string osCulture, string expected)
    {
        Assert.Equal(expected, UiLanguageResolver.ResolveEffectiveLanguage(pref, osCulture));
    }

    [Fact]
    public void SettingsStore_SaveLoad_RoundTripsAndNormalizesUiLanguage()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"HaloDeck_I18nTest_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempRoot);
        try
        {
            var store = new SettingsStore(tempRoot);

            // Fresh load defaults to auto
            var fresh = store.Load();
            Assert.Equal("auto", fresh.UiLanguage);

            // Save en -> normalized to en-US
            fresh.UiLanguage = "en";
            store.Save(fresh);
            var loadedEn = store.Load();
            Assert.Equal("en-US", loadedEn.UiLanguage);

            // Save zh-hans -> normalized to zh-CN
            loadedEn.UiLanguage = "zh-hans";
            store.Save(loadedEn);
            var loadedZh = store.Load();
            Assert.Equal("zh-CN", loadedZh.UiLanguage);

            // Save bogus -> normalized to auto
            loadedZh.UiLanguage = "fr-FR";
            store.Save(loadedZh);
            var loadedAuto = store.Load();
            Assert.Equal("auto", loadedAuto.UiLanguage);
        }
        finally
        {
            try { Directory.Delete(tempRoot, recursive: true); } catch { }
        }
    }
}

using System.Globalization;

namespace HaloDeck.Core.Services;

public static class UiLanguageResolver
{
    public const string Auto = "auto";
    public const string ZhCn = "zh-CN";
    public const string EnUs = "en-US";

    public static string NormalizeUiLanguage(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return Auto;
        }

        string token = raw.Trim().ToLowerInvariant();
        if (token is "en" or "en-us" or "en_us" or "english" ||
            token.StartsWith("en-", StringComparison.Ordinal) ||
            token.StartsWith("en_", StringComparison.Ordinal))
        {
            return EnUs;
        }

        if (token is "zh" or "zh-cn" or "zh_cn" or "zh-hans" or "zh-tw" or "zh-hk" or "zh-sg" or "chinese" ||
            token.StartsWith("zh-", StringComparison.Ordinal) ||
            token.StartsWith("zh_", StringComparison.Ordinal))
        {
            return ZhCn;
        }

        return Auto;
    }

    public static string ResolveEffectiveLanguage(string? configuredPref, string? osCultureName = null)
    {
        string normalized = NormalizeUiLanguage(configuredPref);
        if (normalized is EnUs or ZhCn)
        {
            return normalized;
        }

        string culture = (osCultureName ?? CultureInfo.CurrentUICulture.Name ?? string.Empty).Trim();
        return culture.StartsWith("zh", StringComparison.OrdinalIgnoreCase) ? ZhCn : EnUs;
    }
}

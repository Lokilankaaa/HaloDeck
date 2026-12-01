using System.Text.RegularExpressions;

namespace HaloDeck.Core.Services;

public sealed record DeviceCapabilityProfile(
    string DisplayModel,
    string ShortGpuName,
    string HeaderSubtitle,
    string DmiManufacturer,
    string DmiProductName,
    string DmiBoard,
    string FullGpuName,
    bool IsGpdWin5,
    bool SupportsGpdBackKeys,
    bool SupportsEcFan,
    string CompatModeLabel);

/// <summary>
/// Pure hardware capability and display-identity detector for GPD Win 5 and generic AMD Windows handhelds.
/// </summary>
public static class DeviceProfileDetector
{
    private static readonly Regex RadeonModelRegex = new(
        @"\b(?<model>(?:RX\s*\d{4}[A-Z]{0,2}|[6789]\d{2,3}[SMX]))\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex WhitespaceRegex = new(@"\s+", RegexOptions.Compiled);

    private static readonly HashSet<string> PlaceholderDmiValues = new(StringComparer.OrdinalIgnoreCase)
    {
        "to be filled by o.e.m.",
        "system product name",
        "default string",
        "not specified",
        "unknown",
        "none",
        "o.e.m."
    };

    public static bool IsSupportedGpdEcBoard(string? baseboardProduct)
    {
        if (string.IsNullOrWhiteSpace(baseboardProduct))
        {
            return false;
        }

        string dmi = baseboardProduct.Trim();
        return dmi.Contains("G1618-05", StringComparison.OrdinalIgnoreCase) ||
               dmi.Contains("G1622-01", StringComparison.OrdinalIgnoreCase);
    }

    public static DeviceCapabilityProfile Detect(
        string? manufacturer,
        string? productName,
        string? baseboardProduct,
        string? gpuName,
        bool gpdV2Connected,
        bool ecReady)
    {
        string cleanMfg = CleanDmi(manufacturer);
        string cleanProd = CleanDmi(productName);
        string cleanBoard = CleanDmi(baseboardProduct);
        string cleanGpu = string.IsNullOrWhiteSpace(gpuName) ? string.Empty : WhitespaceRegex.Replace(gpuName.Trim(), " ");

        string displayModel = ResolveDisplayModel(cleanProd, cleanBoard, out bool matchedWin5Dmi);
        string shortGpu = ExtractShortGpuName(cleanGpu);
        bool isGpdWin5 = matchedWin5Dmi || gpdV2Connected;
        bool supportsGpdBackKeys = gpdV2Connected || isGpdWin5;
        bool supportsEcFan = ecReady || IsSupportedGpdEcBoard(cleanBoard);
        string compatLabel = isGpdWin5 ? "GPD Win 5 满血特调" : "通用 AMD 掌机兼容模式";

        return new DeviceCapabilityProfile(
            DisplayModel: displayModel,
            ShortGpuName: shortGpu,
            HeaderSubtitle: $"{displayModel} · {shortGpu}",
            DmiManufacturer: cleanMfg,
            DmiProductName: cleanProd,
            DmiBoard: cleanBoard,
            FullGpuName: cleanGpu,
            IsGpdWin5: isGpdWin5,
            SupportsGpdBackKeys: supportsGpdBackKeys,
            SupportsEcFan: supportsEcFan,
            CompatModeLabel: compatLabel);
    }

    public static string ExtractShortGpuName(string? gpuName)
    {
        if (string.IsNullOrWhiteSpace(gpuName))
        {
            return "AMD iGPU";
        }

        string normalized = WhitespaceRegex.Replace(gpuName.Trim(), " ");
        var match = RadeonModelRegex.Match(normalized);
        if (match.Success)
        {
            string model = WhitespaceRegex.Replace(match.Groups["model"].Value.Trim(), " ").ToUpperInvariant();
            if (model.Length <= 12)
            {
                return model;
            }
        }

        if (normalized.Contains("Microsoft Basic", StringComparison.OrdinalIgnoreCase))
        {
            return "AMD iGPU";
        }

        string stripped = normalized;
        stripped = Regex.Replace(stripped, @"\((?:TM|R)\)", string.Empty, RegexOptions.IgnoreCase);
        stripped = Regex.Replace(stripped, @"\b(?:AMD|ATI|Radeon|Graphics|Adapter|Series|Processor)\b", string.Empty, RegexOptions.IgnoreCase);
        stripped = WhitespaceRegex.Replace(stripped, " ").Trim(' ', '-', '_');

        if (string.IsNullOrWhiteSpace(stripped))
        {
            return "AMD iGPU";
        }

        return TruncateClean(stripped, 12);
    }

    private static string ResolveDisplayModel(string productName, string baseboardProduct, out bool isWin5Dmi)
    {
        isWin5Dmi = false;
        string combined = $"{productName} {baseboardProduct}".Trim();

        if (ContainsIgnoreCase(baseboardProduct, "G1618-05") ||
            ContainsIgnoreCase(productName, "G1618-05") ||
            Regex.IsMatch(productName, @"\bWIN\s*5\b", RegexOptions.IgnoreCase))
        {
            isWin5Dmi = true;
            return "GPD WIN 5";
        }

        if (ContainsIgnoreCase(baseboardProduct, "G1619-06") ||
            Regex.IsMatch(combined, @"\bWIN\s*MAX\s*3\b", RegexOptions.IgnoreCase))
        {
            return "GPD WIN MAX 3";
        }

        if (ContainsIgnoreCase(baseboardProduct, "G1619-04") ||
            ContainsIgnoreCase(baseboardProduct, "G1619-05") ||
            Regex.IsMatch(combined, @"\bWIN\s*MAX\s*2\b", RegexOptions.IgnoreCase))
        {
            return "GPD WIN MAX 2";
        }

        if (ContainsIgnoreCase(baseboardProduct, "G1617-") ||
            Regex.IsMatch(combined, @"\bWIN\s*MINI\b", RegexOptions.IgnoreCase))
        {
            return "GPD WIN MINI";
        }

        if (ContainsIgnoreCase(baseboardProduct, "G1618-04") ||
            Regex.IsMatch(combined, @"\bWIN\s*4\b", RegexOptions.IgnoreCase))
        {
            return "GPD WIN 4";
        }

        if (ContainsIgnoreCase(baseboardProduct, "RC72LA") ||
            ContainsIgnoreCase(productName, "RC72LA") ||
            Regex.IsMatch(combined, @"\bALLY\s*X\b", RegexOptions.IgnoreCase))
        {
            return "ROG ALLY X";
        }

        if (ContainsIgnoreCase(baseboardProduct, "RC71L") ||
            ContainsIgnoreCase(productName, "RC71L") ||
            Regex.IsMatch(combined, @"\bROG\s*ALLY\b", RegexOptions.IgnoreCase))
        {
            return "ROG ALLY";
        }

        if (ContainsIgnoreCase(baseboardProduct, "83E1") ||
            ContainsIgnoreCase(productName, "83E1") ||
            Regex.IsMatch(combined, @"\bLEGION\s*GO\b", RegexOptions.IgnoreCase))
        {
            return "LEGION GO";
        }

        string fallback = !string.IsNullOrEmpty(productName)
            ? productName
            : (!string.IsNullOrEmpty(baseboardProduct) ? baseboardProduct : "AMD HANDHELD");

        return TruncateClean(fallback.ToUpperInvariant(), 20);
    }

    private static string CleanDmi(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return string.Empty;
        }

        string cleaned = WhitespaceRegex.Replace(raw.Trim(), " ");
        return PlaceholderDmiValues.Contains(cleaned) ? string.Empty : cleaned;
    }

    private static bool ContainsIgnoreCase(string source, string token) =>
        !string.IsNullOrEmpty(source) && source.Contains(token, StringComparison.OrdinalIgnoreCase);

    private static string TruncateClean(string value, int maxLen)
    {
        if (value.Length <= maxLen)
        {
            return value;
        }

        string cut = value[..maxLen].TrimEnd(' ', '-', '_', '.', '/');
        return string.IsNullOrEmpty(cut) ? value[..maxLen] : cut;
    }
}

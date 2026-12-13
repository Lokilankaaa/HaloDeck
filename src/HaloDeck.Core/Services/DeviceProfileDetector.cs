using System.Text.RegularExpressions;
using HaloDeck.Core.Injection;

namespace HaloDeck.Core.Services;

public enum AppExperienceMode
{
    GpdFull = 0,
    HandheldCoexist = 1,
    DesktopCompanion = 2
}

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
    string CompatModeLabel,
    AppExperienceMode ExperienceMode = AppExperienceMode.GpdFull,
    string ExperienceModeKey = "full",
    string ExperienceModeLabel = "GPD 专享模式",
    bool IsHandheld = true,
    bool IsDesktopOrLaptop = false,
    bool ShouldManageTdpAndFan = true,
    string GpuVendor = "AMD",
    string GpuTier = "AmdRdna3_35",
    string GpuTierLabel = "AMD RDNA 3 / 3.5",
    int DedicatedVramMb = 0,
    bool SupportsFullHardwareControl = true);

/// <summary>
/// Pure hardware capability, GPU tier, and 3-tier adaptive experience-mode detector:
/// - GpdFull: GPD Win 5 & verified GPD handhelds (full SMU TDP + EC fan + L4/R4 back keys)
/// - HandheldCoexist: ROG Ally / Legion Go / MSI Claw / AYANEO / OneXPlayer / other handhelds
///   (defaults to peaceful coexistence with OEM Armoury Crate / Legion Space without fighting TDP/fan)
/// - DesktopCompanion: Desktop PCs, gaming laptops, and Mini PCs (zero-driver software companion mode)
/// </summary>
public static class DeviceProfileDetector
{
    private static readonly Regex RadeonModelRegex = new(
        @"\b(?<model>(?:RX\s*\d{4}(?:\s*(?:XTX|XT|GRE|M))?|[6789]\d{2,3}[SMX]))\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex NvidiaModelRegex = new(
        @"\b(?<model>(?:RTX|GTX)\s*\d{4}(?:\s*(?:Ti|SUPER))?)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex IntelArcModelRegex = new(
        @"\b(?<model>Arc\s*(?:[AB]\d{3}|1[34]0[VT]))\b",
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
        return dmi.Equals(GpdBoardHardwareCatalog.WinMax3Board, StringComparison.OrdinalIgnoreCase) ||
               dmi.Contains("G1618-05", StringComparison.OrdinalIgnoreCase) ||
               dmi.Contains("G1622-01", StringComparison.OrdinalIgnoreCase);
    }

    public static string NormalizeExperienceModePreference(string? raw) => (raw ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        "desktop" => "desktop",
        "coexist" => "coexist",
        "full" => "full",
        _ => "auto"
    };

    public static DeviceCapabilityProfile Detect(
        string? manufacturer,
        string? productName,
        string? baseboardProduct,
        string? gpuName,
        bool gpdV2Connected,
        bool ecReady,
        bool hasBattery = true,
        GpuAdapterProfile? primaryGpu = null,
        string? preferredExperienceMode = "auto",
        bool allowUnsupportedFullOverride = false)
    {
        string cleanMfg = CleanDmi(manufacturer);
        string cleanProd = CleanDmi(productName);
        string cleanBoard = CleanDmi(baseboardProduct);

        string effectiveGpuName = !string.IsNullOrWhiteSpace(gpuName)
            ? WhitespaceRegex.Replace(gpuName.Trim(), " ")
            : (primaryGpu?.Description ?? string.Empty);

        var gpuInfo = primaryGpu ?? DxgiVramDetector.ClassifyGpu(0, 0, effectiveGpuName, dedicatedVramMb: 0);

        string displayModel = ResolveDisplayModel(
            cleanMfg,
            cleanProd,
            cleanBoard,
            hasBattery,
            out bool matchedWin5Dmi,
            out bool matchedGpdHandheld,
            out bool matchedKnownHandheld);

        string shortGpu = ExtractShortGpuName(effectiveGpuName);
        bool winMax3 = GpdBoardHardwareCatalog.IsWinMax3(cleanMfg, cleanBoard, cleanProd);
        bool isGpdWin5 = !winMax3 && (matchedWin5Dmi || (!matchedGpdHandheld && !matchedKnownHandheld && gpdV2Connected));
        bool supportsGpdBackKeys = gpdV2Connected || isGpdWin5;
        bool supportsEcFan = ecReady || (cleanBoard.Equals(GpdBoardHardwareCatalog.WinMax3Board, StringComparison.OrdinalIgnoreCase)
            ? winMax3
            : IsSupportedGpdEcBoard(cleanBoard));
        bool supportsFullHardwareControl = isGpdWin5 || matchedGpdHandheld || supportsEcFan;

        bool isHandheld = isGpdWin5 || matchedGpdHandheld || matchedKnownHandheld;
        bool isDesktopOrLaptop = !isHandheld;

        string pref = NormalizeExperienceModePreference(preferredExperienceMode);
        AppExperienceMode degradedFallback = isHandheld
            ? AppExperienceMode.HandheldCoexist
            : AppExperienceMode.DesktopCompanion;

        AppExperienceMode mode = pref switch
        {
            "desktop" => AppExperienceMode.DesktopCompanion,
            "coexist" => AppExperienceMode.HandheldCoexist,
            "full" => (supportsFullHardwareControl || allowUnsupportedFullOverride)
                ? AppExperienceMode.GpdFull
                : degradedFallback,
            _ => (isGpdWin5 || winMax3)
                ? AppExperienceMode.GpdFull
                : degradedFallback
        };

        string modeKey = mode switch
        {
            AppExperienceMode.DesktopCompanion => "desktop",
            AppExperienceMode.HandheldCoexist => "coexist",
            _ => "full"
        };

        string modeLabel = mode switch
        {
            AppExperienceMode.DesktopCompanion => "桌面模式",
            AppExperienceMode.HandheldCoexist => "通用掌机模式",
            _ => "GPD 专享模式"
        };

        bool shouldManageTdpAndFan = mode == AppExperienceMode.GpdFull;

        string compatLabel = isGpdWin5
            ? "GPD Win 5 硬件直控"
            : (matchedGpdHandheld
                ? "GPD 掌机直控"
                : (isHandheld ? "通用掌机模式" : "桌面模式"));

        return new DeviceCapabilityProfile(
            DisplayModel: displayModel,
            ShortGpuName: shortGpu,
            HeaderSubtitle: $"{displayModel} · {shortGpu}",
            DmiManufacturer: cleanMfg,
            DmiProductName: cleanProd,
            DmiBoard: cleanBoard,
            FullGpuName: effectiveGpuName,
            IsGpdWin5: isGpdWin5,
            SupportsGpdBackKeys: supportsGpdBackKeys,
            SupportsEcFan: supportsEcFan,
            CompatModeLabel: compatLabel,
            ExperienceMode: mode,
            ExperienceModeKey: modeKey,
            ExperienceModeLabel: modeLabel,
            IsHandheld: isHandheld,
            IsDesktopOrLaptop: isDesktopOrLaptop,
            ShouldManageTdpAndFan: shouldManageTdpAndFan,
            GpuVendor: gpuInfo.VendorName,
            GpuTier: gpuInfo.Tier.ToString(),
            GpuTierLabel: gpuInfo.TierLabel,
            DedicatedVramMb: gpuInfo.DedicatedVramMb,
            SupportsFullHardwareControl: supportsFullHardwareControl);
    }

    public static string ExtractShortGpuName(string? gpuName)
    {
        if (string.IsNullOrWhiteSpace(gpuName))
        {
            return "AMD iGPU";
        }

        string normalized = WhitespaceRegex.Replace(gpuName.Trim(), " ");

        var nvMatch = NvidiaModelRegex.Match(normalized);
        if (nvMatch.Success)
        {
            string model = WhitespaceRegex.Replace(nvMatch.Groups["model"].Value.Trim(), " ");
            return TruncateClean(model, 14);
        }

        var amdMatch = RadeonModelRegex.Match(normalized);
        if (amdMatch.Success)
        {
            string model = WhitespaceRegex.Replace(amdMatch.Groups["model"].Value.Trim(), " ").ToUpperInvariant();
            if (model.Length <= 14)
            {
                return model;
            }
        }

        var intelMatch = IntelArcModelRegex.Match(normalized);
        if (intelMatch.Success)
        {
            string model = WhitespaceRegex.Replace(intelMatch.Groups["model"].Value.Trim(), " ");
            return TruncateClean(model, 14);
        }

        if (normalized.Contains("Microsoft Basic", StringComparison.OrdinalIgnoreCase))
        {
            return "AMD iGPU";
        }

        string stripped = normalized;
        stripped = Regex.Replace(stripped, @"\((?:TM|R)\)", string.Empty, RegexOptions.IgnoreCase);
        stripped = Regex.Replace(stripped, @"\b(?:NVIDIA|GeForce|AMD|ATI|Radeon|Intel|Graphics|Adapter|Series|Processor)\b", string.Empty, RegexOptions.IgnoreCase);
        stripped = WhitespaceRegex.Replace(stripped, " ").Trim(' ', '-', '_');

        if (string.IsNullOrWhiteSpace(stripped))
        {
            if (normalized.Contains("Intel", StringComparison.OrdinalIgnoreCase)) return "Intel iGPU";
            if (normalized.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase)) return "NVIDIA GPU";
            return "AMD iGPU";
        }

        return TruncateClean(stripped, 14);
    }

    public static string ExtractShortCpuName(string? cpuName)
    {
        if (string.IsNullOrWhiteSpace(cpuName))
        {
            return "CPU";
        }

        string s = WhitespaceRegex.Replace(cpuName.Trim(), " ");
        s = Regex.Replace(s, @"\((?:TM|R)\)", string.Empty, RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"\s+(?:w/|with)\s+Radeon.*$", string.Empty, RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"\s+@.*$", string.Empty, RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"\b\d+-Core\b", string.Empty, RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"\b(?:Intel|AMD|Processor|CPU)\b", string.Empty, RegexOptions.IgnoreCase);
        s = WhitespaceRegex.Replace(s, " ").Trim(' ', '-', '_');

        if (string.IsNullOrWhiteSpace(s))
        {
            return TruncateClean(WhitespaceRegex.Replace(cpuName.Trim(), " "), 24);
        }

        return TruncateClean(s, 24);
    }

    private static string ResolveDisplayModel(
        string manufacturer,
        string productName,
        string baseboardProduct,
        bool hasBattery,
        out bool isWin5Dmi,
        out bool isGpdHandheld,
        out bool isKnownHandheld)
    {
        isWin5Dmi = false;
        isGpdHandheld = false;
        isKnownHandheld = false;
        string combined = $"{manufacturer} {productName} {baseboardProduct}".Trim();

        if (GpdBoardHardwareCatalog.IsWinMax3(manufacturer, baseboardProduct, productName))
        {
            isGpdHandheld = true;
            isKnownHandheld = true;
            return "GPD WIN MAX 3";
        }

        if (ContainsIgnoreCase(baseboardProduct, "G1618-05") ||
            ContainsIgnoreCase(productName, "G1618-05") ||
            Regex.IsMatch(productName, @"\bWIN\s*5\b", RegexOptions.IgnoreCase))
        {
            isWin5Dmi = true;
            isGpdHandheld = true;
            isKnownHandheld = true;
            return "GPD WIN 5";
        }

        if (ContainsIgnoreCase(baseboardProduct, "G1619-06") ||
            Regex.IsMatch(combined, @"\bWIN\s*MAX\s*3\b", RegexOptions.IgnoreCase))
        {
            isGpdHandheld = true;
            isKnownHandheld = true;
            return "GPD WIN MAX 3";
        }

        if (ContainsIgnoreCase(baseboardProduct, "G1619-04") ||
            ContainsIgnoreCase(baseboardProduct, "G1619-05") ||
            Regex.IsMatch(combined, @"\bWIN\s*MAX\s*2\b", RegexOptions.IgnoreCase))
        {
            isGpdHandheld = true;
            isKnownHandheld = true;
            return "GPD WIN MAX 2";
        }

        if (ContainsIgnoreCase(baseboardProduct, "G1617-") ||
            Regex.IsMatch(combined, @"\bWIN\s*MINI\b", RegexOptions.IgnoreCase))
        {
            isGpdHandheld = true;
            isKnownHandheld = true;
            return "GPD WIN MINI";
        }

        if (ContainsIgnoreCase(baseboardProduct, "G1618-04") ||
            Regex.IsMatch(combined, @"\bWIN\s*4\b", RegexOptions.IgnoreCase))
        {
            isGpdHandheld = true;
            isKnownHandheld = true;
            return "GPD WIN 4";
        }

        if (ContainsIgnoreCase(baseboardProduct, "G1628-") ||
            Regex.IsMatch(combined, @"\bPOCKET\s*4\b", RegexOptions.IgnoreCase))
        {
            isGpdHandheld = true;
            isKnownHandheld = true;
            return "GPD POCKET 4";
        }

        if (ContainsIgnoreCase(baseboardProduct, "RC72LA") ||
            ContainsIgnoreCase(productName, "RC72LA") ||
            Regex.IsMatch(combined, @"\bALLY\s*X\b", RegexOptions.IgnoreCase))
        {
            isKnownHandheld = true;
            return "ROG ALLY X";
        }

        if (ContainsIgnoreCase(baseboardProduct, "RC71L") ||
            ContainsIgnoreCase(productName, "RC71L") ||
            Regex.IsMatch(combined, @"\bROG\s*ALLY\b", RegexOptions.IgnoreCase))
        {
            isKnownHandheld = true;
            return "ROG ALLY";
        }

        if (ContainsIgnoreCase(baseboardProduct, "83E1") ||
            ContainsIgnoreCase(productName, "83E1") ||
            Regex.IsMatch(combined, @"\bLEGION\s*GO\b", RegexOptions.IgnoreCase))
        {
            isKnownHandheld = true;
            return "LEGION GO";
        }

        if (Regex.IsMatch(combined, @"\bCLAW\b", RegexOptions.IgnoreCase) &&
            ContainsIgnoreCase(combined, "MSI"))
        {
            isKnownHandheld = true;
            return "MSI CLAW";
        }

        if (ContainsIgnoreCase(combined, "AYANEO") ||
            ContainsIgnoreCase(combined, "ONEXPLAYER") ||
            ContainsIgnoreCase(combined, "ONEXFLY") ||
            ContainsIgnoreCase(combined, "AOKZOE") ||
            Regex.IsMatch(combined, @"\bSTEAM\s*DECK\b", RegexOptions.IgnoreCase) ||
            ContainsIgnoreCase(combined, "ZOTAC ZONE"))
        {
            isKnownHandheld = true;
            string handFallback = !string.IsNullOrEmpty(productName) ? productName : baseboardProduct;
            return TruncateClean(handFallback.ToUpperInvariant(), 20);
        }

        string fallback = !string.IsNullOrEmpty(productName)
            ? productName
            : (!string.IsNullOrEmpty(baseboardProduct) ? baseboardProduct : (hasBattery ? "AMD HANDHELD" : "DESKTOP PC"));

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

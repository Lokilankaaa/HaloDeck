namespace HaloDeck.Core.Services;

/// <summary>
/// Pure Windows Power Plan policy helpers for CPU Turbo Boost (PERFBOOSTMODE / PERFBOOSTMODE1)
/// and Maximum Processor State (PROCTHROTTLEMAX / PROCTHROTTLEMAX1).
/// Under Windows + AMD CPPC / Intel Speed Shift, any PROCTHROTTLEMAX &lt; 100 (e.g. 99% left by
/// legacy tuning scripts) hard-caps CPU frequency below base clock and completely suppresses turbo
/// boost even when PERFBOOSTMODE is set to Aggressive (2) or Efficient Aggressive (4).
/// </summary>
public static class CpuBoostPowerPolicy
{
    public static readonly Guid SubProcessor = new("54533251-82be-4824-96c1-47b60b740d00");
    public static readonly Guid PerfBoostMode = new("be337238-0d82-4146-a960-4f3749d470c7");
    public static readonly Guid PerfBoostMode1 = new("be337238-0d82-4146-a960-4f3749d470c8");
    public static readonly Guid ProcThrottleMax = new("bc5038f7-23e0-4960-96da-33abaf5935ec");
    public static readonly Guid ProcThrottleMax1 = new("bc5038f7-23e0-4960-96da-33abaf5935ed");

    public const uint FullProcessorStatePercent = 100u;

    public static uint ResolveBoostModeIndex(string? mode)
    {
        var normalized = (mode ?? "aggressive").Trim().ToLowerInvariant();
        return normalized switch
        {
            "off" or "disabled" => 0u,
            "efficient" or "efficient_aggressive" => 4u,
            "aggressive" or "on" => 2u,
            _ => throw new ArgumentException($"未知的 CPU 睿频模式: {mode}", nameof(mode))
        };
    }

    /// <summary>
    /// Computes the effective CPU boost mode visible in UI.
    /// If PROCTHROTTLEMAX &lt; 100 (e.g. 99%), Windows suppresses boost regardless of PERFBOOSTMODE,
    /// so we report "off" rather than falsely displaying "aggressive" or "efficient".
    /// </summary>
    public static string ResolveEffectiveBoostMode(uint? perfBoostModeIndex, uint? procThrottleMaxPercent)
    {
        if (procThrottleMaxPercent is < FullProcessorStatePercent)
        {
            return "off";
        }

        if (perfBoostModeIndex is null)
        {
            return "aggressive";
        }

        return perfBoostModeIndex.Value switch
        {
            0u => "off",
            3u or 4u or 5u or 6u => "efficient",
            _ => "aggressive"
        };
    }

    /// <summary>
    /// Returns true when PERFBOOSTMODE is enabled (!= 0) yet PROCTHROTTLEMAX &lt; 100 is silently blocking turbo boost.
    /// </summary>
    public static bool IsBoostSuppressedByThrottleCap(uint? perfBoostModeIndex, uint? procThrottleMaxPercent)
    {
        return procThrottleMaxPercent is < FullProcessorStatePercent &&
               perfBoostModeIndex is not 0u;
    }

    /// <summary>
    /// Returns true when enabling turbo boost (targetBoostIndex != 0) must restore PROCTHROTTLEMAX to 100%.
    /// </summary>
    public static bool ShouldRestoreThrottleMax(uint targetBoostIndex, uint? currentThrottleMaxPercent)
    {
        if (targetBoostIndex == 0u)
        {
            return false;
        }

        return currentThrottleMaxPercent is null or < FullProcessorStatePercent;
    }
}

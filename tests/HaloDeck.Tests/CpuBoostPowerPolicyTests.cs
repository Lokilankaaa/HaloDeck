using HaloDeck.Core.Services;
using Xunit;

namespace HaloDeck.Tests;

public sealed class CpuBoostPowerPolicyTests
{
    [Fact]
    public void PowerPlanGuids_MatchWindowsProcessorPowerSubgroupSpec()
    {
        Assert.Equal(new Guid("54533251-82be-4824-96c1-47b60b740d00"), CpuBoostPowerPolicy.SubProcessor);
        Assert.Equal(new Guid("be337238-0d82-4146-a960-4f3749d470c7"), CpuBoostPowerPolicy.PerfBoostMode);
        Assert.Equal(new Guid("be337238-0d82-4146-a960-4f3749d470c8"), CpuBoostPowerPolicy.PerfBoostMode1);
        Assert.Equal(new Guid("bc5038f7-23e0-4960-96da-33abaf5935ec"), CpuBoostPowerPolicy.ProcThrottleMax);
        Assert.Equal(new Guid("bc5038f7-23e0-4960-96da-33abaf5935ed"), CpuBoostPowerPolicy.ProcThrottleMax1);
    }

    [Fact]
    public void ResolveEffectiveBoostMode_ReportsOffWhenProcThrottleMaxCapsBelow100()
    {
        // Classic 99% PROCTHROTTLEMAX lock: Windows blocks turbo boost even if PERFBOOSTMODE = 2 or 4
        Assert.Equal("off", CpuBoostPowerPolicy.ResolveEffectiveBoostMode(perfBoostModeIndex: 2u, procThrottleMaxPercent: 99u));
        Assert.Equal("off", CpuBoostPowerPolicy.ResolveEffectiveBoostMode(perfBoostModeIndex: 4u, procThrottleMaxPercent: 99u));
        Assert.Equal("off", CpuBoostPowerPolicy.ResolveEffectiveBoostMode(perfBoostModeIndex: 2u, procThrottleMaxPercent: 80u));

        Assert.True(CpuBoostPowerPolicy.IsBoostSuppressedByThrottleCap(perfBoostModeIndex: 2u, procThrottleMaxPercent: 99u));
        Assert.True(CpuBoostPowerPolicy.IsBoostSuppressedByThrottleCap(perfBoostModeIndex: 4u, procThrottleMaxPercent: 99u));

        // Intentionally disabled boost (PERFBOOSTMODE = 0) is NOT "suppressed by throttle cap"
        Assert.False(CpuBoostPowerPolicy.IsBoostSuppressedByThrottleCap(perfBoostModeIndex: 0u, procThrottleMaxPercent: 99u));
    }

    [Fact]
    public void ResolveEffectiveBoostMode_ReportsAccurateModeWhenThrottleMaxIs100OrUnavailable()
    {
        Assert.Equal("off", CpuBoostPowerPolicy.ResolveEffectiveBoostMode(0u, 100u));
        Assert.Equal("efficient", CpuBoostPowerPolicy.ResolveEffectiveBoostMode(4u, 100u));
        Assert.Equal("aggressive", CpuBoostPowerPolicy.ResolveEffectiveBoostMode(2u, 100u));
        Assert.Equal("aggressive", CpuBoostPowerPolicy.ResolveEffectiveBoostMode(null, 100u));
        Assert.Equal("efficient", CpuBoostPowerPolicy.ResolveEffectiveBoostMode(4u, null));

        Assert.False(CpuBoostPowerPolicy.IsBoostSuppressedByThrottleCap(2u, 100u));
        Assert.False(CpuBoostPowerPolicy.IsBoostSuppressedByThrottleCap(4u, 100u));
    }

    [Fact]
    public void ShouldRestoreThrottleMax_RestoresOnlyWhenEnablingBoostAndCappedBelow100()
    {
        // Enabling aggressive (2) or efficient (4) with PROCTHROTTLEMAX < 100 -> must restore to 100%
        Assert.True(CpuBoostPowerPolicy.ShouldRestoreThrottleMax(targetBoostIndex: 2u, currentThrottleMaxPercent: 99u));
        Assert.True(CpuBoostPowerPolicy.ShouldRestoreThrottleMax(targetBoostIndex: 4u, currentThrottleMaxPercent: 95u));
        Assert.True(CpuBoostPowerPolicy.ShouldRestoreThrottleMax(targetBoostIndex: 2u, currentThrottleMaxPercent: null));

        // Already 100% -> no write needed
        Assert.False(CpuBoostPowerPolicy.ShouldRestoreThrottleMax(targetBoostIndex: 2u, currentThrottleMaxPercent: 100u));
        Assert.False(CpuBoostPowerPolicy.ShouldRestoreThrottleMax(targetBoostIndex: 4u, currentThrottleMaxPercent: 100u));

        // Disabling boost (0) -> do not touch PROCTHROTTLEMAX
        Assert.False(CpuBoostPowerPolicy.ShouldRestoreThrottleMax(targetBoostIndex: 0u, currentThrottleMaxPercent: 99u));
        Assert.False(CpuBoostPowerPolicy.ShouldRestoreThrottleMax(targetBoostIndex: 0u, currentThrottleMaxPercent: 100u));
    }

    [Fact]
    public void ResolveBoostModeIndex_ParsesKnownModesAndRejectsUnknown()
    {
        Assert.Equal(0u, CpuBoostPowerPolicy.ResolveBoostModeIndex("off"));
        Assert.Equal(0u, CpuBoostPowerPolicy.ResolveBoostModeIndex("disabled"));
        Assert.Equal(4u, CpuBoostPowerPolicy.ResolveBoostModeIndex("efficient"));
        Assert.Equal(4u, CpuBoostPowerPolicy.ResolveBoostModeIndex("efficient_aggressive"));
        Assert.Equal(2u, CpuBoostPowerPolicy.ResolveBoostModeIndex("aggressive"));
        Assert.Equal(2u, CpuBoostPowerPolicy.ResolveBoostModeIndex("on"));
        Assert.Throws<ArgumentException>(() => CpuBoostPowerPolicy.ResolveBoostModeIndex("turbo_invalid"));
    }
}

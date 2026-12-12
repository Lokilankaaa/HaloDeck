using HaloDeck.Core.Config;
using HaloDeck.Core.Models;
using HaloDeck.Core.Services;
using Xunit;

namespace HaloDeck.Tests;

public sealed class FpsLimiterTdpOvershootBatteryTrendTests
{
    [Fact]
    public void RtssProfileIniPatcher_NormalizesDenominatorEnablesHookingAndUpdatesLimit()
    {
        const string initial = """
            [Framerate]
            Limit=116
            LimitDenominator=1000
            LimitTime=16666
            [Hooking]
            EnableHooking=0
            HookDXGI=1
            [OSD]
            EnableOSD=1
            """;

        string updated = RtssProfileIniPatcher.ApplyGlobalFramerateLimit(initial, 60);

        Assert.True(RtssProfileIniPatcher.TryReadGlobalFramerateLimit(updated, out int readBack));
        Assert.Equal(60, readBack);
        Assert.Contains("Limit=60", updated);
        Assert.Contains("LimitDenominator=1", updated);
        Assert.Contains("LimitTime=0", updated);
        Assert.Contains("EnableHooking=1", updated);
        Assert.Contains("EnableOSD=1", updated);

        string unlimited = RtssProfileIniPatcher.ApplyGlobalFramerateLimit(updated, 0);
        Assert.True(RtssProfileIniPatcher.TryReadGlobalFramerateLimit(unlimited, out int zeroBack));
        Assert.Equal(0, zeroBack);
    }

    [Fact]
    public void PresetCatalog_ApplyToIni_EnablesForceReflexAndFakenvapiWhenFramerateLimitIsSet()
    {
        var ini = new IniDocument();
        var cfg = new OptiScalerConfig
        {
            FramerateLimit = 60,
            EnableFakenvapi = true
        };

        PresetCatalog.ApplyToIni(ini, cfg);

        Assert.Equal("60", ini.Get("Framerate", "FramerateLimit"));
        Assert.Equal("2", ini.Get("fakenvapi", "ForceReflex"));
        Assert.Equal("true", ini.Get("fakenvapi", "UseFakenvapi"));

        cfg.FramerateLimit = 0;
        PresetCatalog.ApplyToIni(ini, cfg);
        Assert.Equal("auto", ini.Get("Framerate", "FramerateLimit"));
        Assert.Equal("auto", ini.Get("fakenvapi", "ForceReflex"));
    }

    [Fact]
    public void TdpLockReconciler_NeverSuppressesOvershootAboveTarget_WhileStillSuppressingLowerBiosClamp()
    {
        var reconciler = new TdpLockReconciler();
        var t0 = new DateTime(2026, 12, 12, 14, 0, 0, DateTimeKind.Utc);

        // Scenario A: Target is 35W, but AMD PMF / CPU Boost repeatedly pushes SMU up to 45W (overshoot)
        var target35 = new TdpPowerTarget(35, 35, 37);
        reconciler.RecordApplied(t0, target35, TdpReapplyReason.InitialSync);

        // First overshoot after 3s grace period -> MUST reapply
        var d1 = reconciler.Evaluate(t0.AddSeconds(4), target35, hwStapmWatts: 45, hwSlowWatts: 45, hwFastWatts: 45);
        Assert.True(d1.ShouldApply);
        Assert.Equal(TdpReapplyReason.HardwareDrift, d1.Reason);
        reconciler.RecordApplied(t0.AddSeconds(4), target35, TdpReapplyReason.HardwareDrift, 45, 45, 45);

        // Second identical 45W overshoot 5s later -> MUST STILL reapply (NEVER bios_clamped_suppressed!)
        var d2 = reconciler.Evaluate(t0.AddSeconds(9), target35, hwStapmWatts: 45, hwSlowWatts: 45, hwFastWatts: 45);
        Assert.True(d2.ShouldApply);
        Assert.Equal(TdpReapplyReason.HardwareDrift, d2.Reason);
        Assert.DoesNotContain("bios_clamped_suppressed", d2.Diagnostic);

        // Scenario B: Target is 100W, but BIOS genuinely caps hardware DOWN to 85W
        var target100 = new TdpPowerTarget(100, 100, 102);
        reconciler.RecordApplied(t0.AddSeconds(20), target100, TdpReapplyReason.InitialSync);

        var c1 = reconciler.Evaluate(t0.AddSeconds(25), target100, hwStapmWatts: 85, hwSlowWatts: 85, hwFastWatts: 85);
        Assert.True(c1.ShouldApply);
        reconciler.RecordApplied(t0.AddSeconds(25), target100, TdpReapplyReason.HardwareDrift, 85, 85, 85);

        var c2 = reconciler.Evaluate(t0.AddSeconds(40), target100, hwStapmWatts: 85, hwSlowWatts: 85, hwFastWatts: 85);
        Assert.False(c2.ShouldApply);
        Assert.Equal("bios_clamped_suppressed", c2.Diagnostic);
    }

    [Fact]
    public void BatteryCapacityTrendTracker_DetectsNetDrainOnWeakPowerBankAndRecoversWhenCharging()
    {
        var tracker = new BatteryCapacityTrendTracker();
        var t0 = new DateTime(2026, 12, 12, 14, 0, 0, DateTimeKind.Utc);

        // Plugged into weak PD power bank: 46000 mWh -> 45950 mWh over 15s (~12W net drain)
        var s0 = tracker.Update(t0, isAcOnline: true, remainingMwh: 46000, batteryPercent: 55);
        Assert.False(s0.IsDrainingOnAc);

        var s1 = tracker.Update(t0.AddSeconds(15), isAcOnline: true, remainingMwh: 45950, batteryPercent: 55);
        Assert.True(s1.IsDrainingOnAc);
        Assert.InRange(s1.EstimatedNetDischargeWatts, 11.5, 12.5);

        // Plugged into strong AC charger: mWh climbs back up -> drain flag clears
        var s2 = tracker.Update(t0.AddSeconds(30), isAcOnline: true, remainingMwh: 45990, batteryPercent: 56);
        Assert.False(s2.IsDrainingOnAc);
    }

    [Fact]
    public void PowerRuntimeEstimator_AcDischargingWithZeroInstantWatts_NeverMisreportsChargingOrSustained()
    {
        var res = PowerRuntimeEstimator.Compute(
            isAcOnline: true,
            hasBattery: true,
            isCharging: false,
            batteryPercent: 54,
            batteryPowerWatts: 0.0,
            batteryRemainingWh: 45.0,
            apuPowerWatts: 35,
            brightnessPercent: 70,
            fanRpm: 3000,
            previousEmaSystemDrawWatts: 0,
            isBatteryDischarging: true);

        Assert.Equal("ac_discharging", res.RuntimeMode);
        Assert.False(res.IsBypassPower);
        Assert.Equal(0.0, res.ChargeWatts);
    }
}

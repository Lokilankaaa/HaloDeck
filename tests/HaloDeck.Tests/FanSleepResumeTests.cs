using HaloDeck.Core.Services;
using Xunit;

namespace HaloDeck.Tests;

public sealed class FanSleepResumeTests
{
    [Fact]
    public void SuspendReleasesEcWithoutErasingCurveAndResumeTriggersBurstAndEcReinit()
    {
        var ctrl = new FanSleepResumeController();
        var t0 = new DateTime(2026, 12, 5, 10, 0, 0, DateTimeKind.Utc);

        ctrl.RecordClientSetFan("curve", 52, t0);
        Assert.Equal("curve", ctrl.DesiredMode);
        Assert.False(ctrl.IsSuspended);

        // 1. Entering Sleep / Hibernate cleanly releases EC to BIOS auto (0) while preserving DesiredMode="curve"
        var sus = ctrl.NotifySuspend(t0.AddSeconds(2));
        Assert.Equal(FanWatchdogActionKind.ReleaseToBiosAutoForSuspend, sus.Action);
        Assert.Equal("auto", sus.EffectiveMode);
        Assert.True(sus.ForceWrite);
        Assert.True(ctrl.IsSuspended);
        Assert.Equal("curve", ctrl.DesiredMode);

        // 2. While suspended, watchdog does NOT fight EC
        var duringSleep = ctrl.EvaluateWatchdogTick(t0.AddSeconds(60), liveSmuCpuTempC: 45);
        Assert.Equal(FanWatchdogActionKind.SuspendedNoOp, duringSleep.Action);

        // 3. On Resume (even after 1 hour of sleep!), DesiredMode is still "curve", first tick requests EC re-init,
        //    and multi-shot resume burst force-writes at +0.5s, +2s, +5s, +10s, +16s.
        var tWake = t0.AddHours(1);
        ctrl.NotifyResume(tWake);
        Assert.False(ctrl.IsSuspended);
        Assert.True(ctrl.HasPendingResumeBurst);

        var firstTick = ctrl.EvaluateWatchdogTick(tWake.AddMilliseconds(500), liveSmuCpuTempC: 58);
        Assert.Equal(FanWatchdogActionKind.ApplyDesiredMode, firstTick.Action);
        Assert.Equal("curve", firstTick.EffectiveMode);
        Assert.Equal(58, firstTick.EffectiveTempC);
        Assert.True(firstTick.ForceWrite);
        Assert.True(firstTick.ReinitEcBeforeWrite);

        var secondBurst = ctrl.EvaluateWatchdogTick(tWake.AddSeconds(2.1), liveSmuCpuTempC: 54);
        Assert.Equal(FanWatchdogActionKind.ApplyDesiredMode, secondBurst.Action);
        Assert.True(secondBurst.ForceWrite);
        Assert.False(secondBurst.ReinitEcBeforeWrite);

        var finalBurst = ctrl.EvaluateWatchdogTick(tWake.AddSeconds(16.2), liveSmuCpuTempC: 49);
        Assert.Equal(FanWatchdogActionKind.ApplyDesiredMode, finalBurst.Action);
        Assert.True(finalBurst.ForceWrite);
        Assert.False(ctrl.HasPendingResumeBurst);
    }

    [Fact]
    public void ClientHeartbeatPauseKeepsRunningCurveAutonomouslyWhenSmuTempIsReadable()
    {
        var ctrl = new FanSleepResumeController();
        var t0 = new DateTime(2026, 12, 5, 10, 0, 0, DateTimeKind.Utc);
        ctrl.RecordClientSetFan("curve", 50, t0);

        // 45 seconds without client heartbeat (e.g. lock screen / Windows Modern Standby app freeze),
        // but Session-0 SMU reads live CPU temp = 62°C -> MUST keep running user's curve, NOT drop to BIOS auto!
        var dec = ctrl.EvaluateWatchdogTick(t0.AddSeconds(45), liveSmuCpuTempC: 62);
        Assert.Equal(FanWatchdogActionKind.ApplyDesiredMode, dec.Action);
        Assert.Equal("curve", dec.EffectiveMode);
        Assert.Equal(62, dec.EffectiveTempC);
        Assert.Equal("curve", ctrl.DesiredMode);
    }

    [Fact]
    public void BothClientAndSmuDeadFallsBackTemporarilyToBiosAutoAndSelfRecovers()
    {
        var ctrl = new FanSleepResumeController();
        var t0 = new DateTime(2026, 12, 5, 10, 0, 0, DateTimeKind.Utc);
        ctrl.RecordClientSetFan("curve", 50, t0);

        // Neither client heartbeat (>20s stale) nor live SMU temp (0) available -> thermal safety fallback to auto
        var fallback = ctrl.EvaluateWatchdogTick(t0.AddSeconds(25), liveSmuCpuTempC: 0);
        Assert.Equal(FanWatchdogActionKind.TemporaryThermalFallbackToAuto, fallback.Action);
        Assert.Equal("auto", fallback.EffectiveMode);
        // DesiredMode is still preserved so user's curve automatically returns once telemetry comes back!
        Assert.Equal("curve", ctrl.DesiredMode);

        // SMU temp recovers -> curve automatically resumes
        var recovered = ctrl.EvaluateWatchdogTick(t0.AddSeconds(27), liveSmuCpuTempC: 56);
        Assert.Equal(FanWatchdogActionKind.ApplyDesiredMode, recovered.Action);
        Assert.Equal("curve", recovered.EffectiveMode);
        Assert.Equal(56, recovered.EffectiveTempC);
    }

    [Fact]
    public void ExplicitClientSetFanAfterSuspendGraceClearsStuckSuspendedFlag()
    {
        var ctrl = new FanSleepResumeController();
        var t0 = new DateTime(2026, 12, 5, 10, 0, 0, DateTimeKind.Utc);
        ctrl.RecordClientSetFan("curve", 48, t0);
        ctrl.NotifySuspend(t0.AddSeconds(1));
        Assert.True(ctrl.IsSuspended);

        // Immediate stray tick within 1s of suspend does not prematurely clear IsSuspended
        ctrl.RecordClientSetFan("curve", 48, t0.AddSeconds(1.5));
        Assert.True(ctrl.IsSuspended);

        // Client actively pushing after 5s proves system is awake -> automatically clears IsSuspended
        ctrl.RecordClientSetFan("curve", 51, t0.AddSeconds(6));
        Assert.False(ctrl.IsSuspended);
    }
}

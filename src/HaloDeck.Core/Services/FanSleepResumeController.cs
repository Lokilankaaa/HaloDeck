namespace HaloDeck.Core.Services;

public enum FanWatchdogActionKind
{
    None = 0,
    SuspendedNoOp = 1,
    ApplyDesiredMode = 2,
    ReleaseToBiosAutoForSuspend = 3,
    TemporaryThermalFallbackToAuto = 4
}

public readonly record struct FanWatchdogDecision(
    FanWatchdogActionKind Action,
    string EffectiveMode,
    int EffectiveTempC,
    bool ForceWrite,
    bool ReinitEcBeforeWrite,
    string Reason);

/// <summary>
/// Pure-C# state machine governing EC fan control across Modern Standby (S0ix), S4 Hibernate,
/// transient client-heartbeat pauses, and post-resume BIOS EC overwrites.
/// Key invariants:
/// 1. User's configured fan mode (curve/manual) is NEVER silently erased on sleep or client pause.
/// 2. Entering suspend cleanly releases EC (0x047A/0x047B = 0) so the fan never freezes at a high
///    manual PWM during sleep or hibernate.
/// 3. When the UI client is paused (e.g. lock screen / background throttle) but direct SMU CPU temp
///    is readable, the Session-0 daemon runs the user's fan curve autonomously instead of falling
///    back to loud BIOS auto fan.
/// 4. On wake/resume, schedules a multi-shot burst to defeat asynchronous BIOS _WAK EC resets and
///    requests an EC SuperIO slot re-verify/re-init on the first post-resume write.
/// </summary>
public sealed class FanSleepResumeController
{
    public static readonly TimeSpan ClientHeartbeatTimeout = TimeSpan.FromSeconds(15);
    public static readonly TimeSpan AutonomousFallbackTimeout = TimeSpan.FromSeconds(20);
    public static readonly TimeSpan SuspendIgnoreClientGrace = TimeSpan.FromSeconds(2);

    private static readonly TimeSpan[] ResumeBurstOffsets =
    [
        TimeSpan.FromMilliseconds(500),
        TimeSpan.FromSeconds(2),
        TimeSpan.FromSeconds(5),
        TimeSpan.FromSeconds(10),
        TimeSpan.FromSeconds(16)
    ];

    private string _desiredMode = "auto";
    private bool _isSuspended;
    private DateTime _suspendedAtUtc = DateTime.MinValue;
    private DateTime _lastClientHeartbeatUtc = DateTime.MinValue;
    private int _lastClientTempC = 48;
    private bool _pendingPostResumeEcReinit;
    private DateTime _resumeBurstStartedUtc = DateTime.MinValue;
    private int _resumeBurstNextIndex = ResumeBurstOffsets.Length;

    public string DesiredMode => _desiredMode;
    public bool IsSuspended => _isSuspended;
    public bool HasPendingResumeBurst => _resumeBurstNextIndex < ResumeBurstOffsets.Length;

    public static string NormalizeDesiredMode(string? mode) => (mode ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        "manual" or "turbo" => "manual",
        "curve" or "silent" or "balanced" => "curve",
        _ => "auto"
    };

    public void RecordClientSetFan(string mode, int tempC, DateTime nowUtc)
    {
        _desiredMode = NormalizeDesiredMode(mode);
        if (tempC > 0)
        {
            _lastClientTempC = Math.Clamp(tempC, 0, 115);
        }
        _lastClientHeartbeatUtc = nowUtc;

        // If the client actively sends SetFan well after Suspend was signaled, the system is awake.
        if (_isSuspended && (_suspendedAtUtc == DateTime.MinValue || (nowUtc - _suspendedAtUtc) >= SuspendIgnoreClientGrace))
        {
            _isSuspended = false;
        }
    }

    public FanWatchdogDecision NotifySuspend(DateTime nowUtc)
    {
        _isSuspended = true;
        _suspendedAtUtc = nowUtc;
        _resumeBurstNextIndex = ResumeBurstOffsets.Length;

        if (_desiredMode != "auto")
        {
            return new FanWatchdogDecision(
                FanWatchdogActionKind.ReleaseToBiosAutoForSuspend,
                "auto",
                _lastClientTempC,
                ForceWrite: true,
                ReinitEcBeforeWrite: false,
                Reason: "SuspendReleaseToBios");
        }

        return new FanWatchdogDecision(
            FanWatchdogActionKind.SuspendedNoOp,
            "auto",
            _lastClientTempC,
            ForceWrite: false,
            ReinitEcBeforeWrite: false,
            Reason: "SuspendAlreadyAuto");
    }

    public void NotifyResume(DateTime nowUtc)
    {
        _isSuspended = false;
        _suspendedAtUtc = DateTime.MinValue;
        // Refresh heartbeat grace so the watchdog never mistakes sleep duration for a dead client.
        _lastClientHeartbeatUtc = nowUtc;
        if (_desiredMode != "auto")
        {
            _pendingPostResumeEcReinit = true;
            _resumeBurstStartedUtc = nowUtc;
            _resumeBurstNextIndex = 0;
        }
    }

    public FanWatchdogDecision EvaluateWatchdogTick(DateTime nowUtc, int liveSmuCpuTempC)
    {
        if (_isSuspended)
        {
            return new FanWatchdogDecision(
                FanWatchdogActionKind.SuspendedNoOp,
                "auto",
                _lastClientTempC,
                ForceWrite: false,
                ReinitEcBeforeWrite: false,
                Reason: "SystemSuspended");
        }

        if (_desiredMode == "auto")
        {
            return new FanWatchdogDecision(
                FanWatchdogActionKind.None,
                "auto",
                liveSmuCpuTempC > 0 ? liveSmuCpuTempC : _lastClientTempC,
                ForceWrite: false,
                ReinitEcBeforeWrite: false,
                Reason: "DesiredAuto");
        }

        bool burstDue = false;
        if (_resumeBurstNextIndex < ResumeBurstOffsets.Length &&
            _resumeBurstStartedUtc != DateTime.MinValue &&
            (nowUtc - _resumeBurstStartedUtc) >= ResumeBurstOffsets[_resumeBurstNextIndex])
        {
            burstDue = true;
            while (_resumeBurstNextIndex < ResumeBurstOffsets.Length &&
                   (nowUtc - _resumeBurstStartedUtc) >= ResumeBurstOffsets[_resumeBurstNextIndex])
            {
                _resumeBurstNextIndex++;
            }
        }

        bool reinitEc = _pendingPostResumeEcReinit;
        if (reinitEc)
        {
            _pendingPostResumeEcReinit = false;
        }

        bool clientFresh = _lastClientHeartbeatUtc != DateTime.MinValue &&
                           (nowUtc - _lastClientHeartbeatUtc) <= ClientHeartbeatTimeout;
        bool smuFresh = liveSmuCpuTempC > 0;

        if (_desiredMode == "curve")
        {
            if (clientFresh)
            {
                int effectiveTemp = smuFresh
                    ? Math.Max(_lastClientTempC, liveSmuCpuTempC)
                    : _lastClientTempC;
                return new FanWatchdogDecision(
                    FanWatchdogActionKind.ApplyDesiredMode,
                    "curve",
                    effectiveTemp,
                    ForceWrite: burstDue,
                    ReinitEcBeforeWrite: reinitEc,
                    Reason: burstDue ? "ResumeBurstCurve" : "ClientHeartbeatCurve");
            }

            if (smuFresh)
            {
                // UI client is paused (e.g. lock screen / Modern Standby wakeup / throttled),
                // but live hardware SMU temperature is valid -> keep running the user's exact curve!
                return new FanWatchdogDecision(
                    FanWatchdogActionKind.ApplyDesiredMode,
                    "curve",
                    liveSmuCpuTempC,
                    ForceWrite: burstDue,
                    ReinitEcBeforeWrite: reinitEc,
                    Reason: burstDue ? "ResumeBurstAutonomousSmuCurve" : "AutonomousSmuCurve");
            }

            bool pastFallback = _lastClientHeartbeatUtc == DateTime.MinValue ||
                                (nowUtc - _lastClientHeartbeatUtc) > AutonomousFallbackTimeout;
            if (pastFallback)
            {
                // Both client heartbeat AND direct SMU temperature are unavailable -> temporary thermal safety fallback,
                // while preserving _desiredMode so the user's curve restores automatically once telemetry returns.
                return new FanWatchdogDecision(
                    FanWatchdogActionKind.TemporaryThermalFallbackToAuto,
                    "auto",
                    _lastClientTempC,
                    ForceWrite: true,
                    ReinitEcBeforeWrite: false,
                    Reason: "NoClientAndNoSmuFallback");
            }

            return new FanWatchdogDecision(
                FanWatchdogActionKind.ApplyDesiredMode,
                "curve",
                _lastClientTempC,
                ForceWrite: burstDue,
                ReinitEcBeforeWrite: reinitEc,
                Reason: "GraceWindowCurve");
        }

        // Manual mode (always enforces FanCurveEvaluator.ApplySafetyFloor using latest temp)
        int manualTemp = smuFresh
            ? (clientFresh ? Math.Max(_lastClientTempC, liveSmuCpuTempC) : liveSmuCpuTempC)
            : _lastClientTempC;
        return new FanWatchdogDecision(
            FanWatchdogActionKind.ApplyDesiredMode,
            "manual",
            manualTemp,
            ForceWrite: burstDue,
            ReinitEcBeforeWrite: reinitEc,
            Reason: burstDue ? "ResumeBurstManual" : "WatchdogManual");
    }
}

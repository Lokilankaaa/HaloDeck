using HaloDeck.Core.Models;
using HaloDeck.Core.Services;
using Xunit;

namespace HaloDeck.Tests;

public sealed class V072IssueFixesTests
{
    // --- Issue #15: Multi-monitor Per-Monitor V2 DPI geometry ---

    [Fact]
    public void DisplayGeometry_4K200PercentExternalMonitor_ComputesExactRightEdgeOverlay()
    {
        var layout = DisplayGeometryHelper.ComputeRightEdgeOverlayLayout(
            monitorLeftPx: 0,
            monitorTopPx: 0,
            monitorWidthPx: 3840,
            monitorHeightPx: 2160,
            scaleX: 2.0,
            scaleY: 2.0,
            desiredPanelWidthDip: 440.0);

        Assert.Equal(440.0, layout.WidthDip, 1);
        Assert.Equal(1080.0, layout.HeightDip, 1);
        Assert.Equal(1480.0, layout.LeftDip, 1);
        Assert.Equal(0.0, layout.TopDip, 1);
        Assert.Equal(880, layout.PhysicalWidth);
        Assert.Equal(2160, layout.PhysicalHeight);
        Assert.Equal(2960, layout.PhysicalX);
        Assert.Equal(0, layout.PhysicalY);
    }

    [Fact]
    public void DisplayGeometry_OffsetSecondaryMonitorMixedDpi_PreservesMonitorOrigin()
    {
        // Secondary 2560x1440 @ 125% placed to the right of a 1920x1080 primary monitor
        var layout = DisplayGeometryHelper.ComputeRightEdgeOverlayLayout(
            monitorLeftPx: 1920,
            monitorTopPx: 0,
            monitorWidthPx: 2560,
            monitorHeightPx: 1440,
            scaleX: 1.25,
            scaleY: 1.25);

        Assert.Equal(550, layout.PhysicalWidth); // 440 * 1.25
        Assert.Equal(1440, layout.PhysicalHeight);
        Assert.Equal(1920 + 2560 - 550, layout.PhysicalX);
        Assert.Equal(0, layout.PhysicalY);
        Assert.Equal(440.0, layout.WidthDip, 1);
        Assert.Equal(1152.0, layout.HeightDip, 1);
    }

    [Fact]
    public void DisplayGeometry_WorkAreaDip_DividesByRealPerMonitorScale()
    {
        var (l, t, w, h) = DisplayGeometryHelper.ComputeWorkAreaDip(0, 0, 3840, 2064, 2.0, 2.0);
        Assert.Equal(0.0, l, 1);
        Assert.Equal(0.0, t, 1);
        Assert.Equal(1920.0, w, 1);
        Assert.Equal(1032.0, h, 1);
    }

    // --- Issue #13: Fan Curve Response Delay Filter ---

    [Fact]
    public void FanCurveDelayFilter_IgnoresBriefTempSpikeShorterThanDelay()
    {
        var curve = FanCurveEvaluator.CreateDefaultCurves()[1].Points; // linear_60
        var filter = new FanCurveResponseDelayFilter();
        var t0 = new DateTime(2026, 12, 14, 10, 0, 0, DateTimeKind.Utc);

        int basePct = filter.Evaluate(45, curve, delaySeconds: 5, nowUtc: t0);
        Assert.Equal(FanCurveEvaluator.Evaluate(45, curve), basePct);

        // Brief 3-second spike to 72°C (launching Chrome/Steam) must NOT ramp fan yet
        Assert.Equal(basePct, filter.Evaluate(72, curve, delaySeconds: 5, nowUtc: t0.AddSeconds(1)));
        Assert.Equal(basePct, filter.Evaluate(72, curve, delaySeconds: 5, nowUtc: t0.AddSeconds(3)));

        // Drops back to 45°C before 5s elapses -> timer resets cleanly
        Assert.Equal(basePct, filter.Evaluate(45, curve, delaySeconds: 5, nowUtc: t0.AddSeconds(4)));
        Assert.Equal(basePct, filter.Evaluate(72, curve, delaySeconds: 5, nowUtc: t0.AddSeconds(6)));
    }

    [Fact]
    public void FanCurveDelayFilter_AppliesAfterSustainedDelayWindow()
    {
        var curve = FanCurveEvaluator.CreateDefaultCurves()[1].Points;
        var filter = new FanCurveResponseDelayFilter();
        var t0 = new DateTime(2026, 12, 14, 10, 0, 0, DateTimeKind.Utc);

        int basePct = filter.Evaluate(45, curve, delaySeconds: 5, nowUtc: t0);
        int targetHigh = FanCurveEvaluator.Evaluate(74, curve);
        Assert.True(targetHigh > basePct);

        Assert.Equal(basePct, filter.Evaluate(74, curve, delaySeconds: 5, nowUtc: t0.AddSeconds(1)));
        Assert.Equal(basePct, filter.Evaluate(74, curve, delaySeconds: 5, nowUtc: t0.AddSeconds(5))); // 4s elapsed
        Assert.Equal(targetHigh, filter.Evaluate(74, curve, delaySeconds: 5, nowUtc: t0.AddSeconds(6))); // 5s elapsed
    }

    [Fact]
    public void FanCurveDelayFilter_ThermalSafetyFloorAlwaysBypassesDelay()
    {
        var curve = FanCurveEvaluator.CreateDefaultCurves()[0].Points; // low_rpm
        var filter = new FanCurveResponseDelayFilter();
        var t0 = new DateTime(2026, 12, 14, 10, 0, 0, DateTimeKind.Utc);

        int basePct = filter.Evaluate(45, curve, delaySeconds: 10, nowUtc: t0);
        Assert.True(basePct < FanCurveEvaluator.SafetyWarnMinPercent);

        // Jumping to 83°C (>= 82°C warn floor) MUST respond IMMEDIATELY even with 10s delay configured
        int emergencyPct = filter.Evaluate(83, curve, delaySeconds: 10, nowUtc: t0.AddMilliseconds(500));
        Assert.True(emergencyPct >= FanCurveEvaluator.SafetyWarnMinPercent);

        // Jumping to 87°C (>= 86°C critical floor) MUST hit 100% IMMEDIATELY
        int critPct = filter.Evaluate(87, curve, delaySeconds: 10, nowUtc: t0.AddMilliseconds(800));
        Assert.Equal(100, critPct);
    }

    [Fact]
    public void FanCurveDelayFilter_ZeroDelayOrForceImmediate_RespondsInstantly()
    {
        var curve = FanCurveEvaluator.CreateDefaultCurves()[1].Points;
        var filter = new FanCurveResponseDelayFilter();
        var t0 = new DateTime(2026, 12, 14, 10, 0, 0, DateTimeKind.Utc);

        filter.Evaluate(45, curve, delaySeconds: 0, nowUtc: t0);
        Assert.Equal(FanCurveEvaluator.Evaluate(70, curve), filter.Evaluate(70, curve, delaySeconds: 0, nowUtc: t0.AddMilliseconds(100)));

        // Even with 8s delay, explicit user curve edit (forceImmediate: true) takes effect immediately
        Assert.Equal(FanCurveEvaluator.Evaluate(55, curve), filter.Evaluate(55, curve, delaySeconds: 8, nowUtc: t0.AddMilliseconds(200), forceImmediate: true));
    }

    // --- Issue #12: Windows 11 Xbox Full Screen Experience Focus Arbitration ---

    [Theory]
    [InlineData("XboxPcApp", null, null, null, true)]
    [InlineData("XboxPcApp.exe", null, null, null, true)]
    [InlineData("GameBar", null, null, null, true)]
    [InlineData("ShellHost", null, null, null, true)]
    [InlineData("ApplicationFrameHost", "XboxPcApp", "ApplicationFrameWindow", null, true)]
    [InlineData("ApplicationFrameHost", null, "ApplicationFrameWindow", "Xbox", true)]
    [InlineData("ApplicationFrameHost", "CalculatorApp", "ApplicationFrameWindow", "Calculator", false)]
    [InlineData("LONESTAR", null, "UnityWndClass", "LONESTAR", false)]
    public void XboxShellDetection_AccuratelyDistinguishesXboxFseFromRegularApps(
        string fgProc,
        string? coreChild,
        string? className,
        string? title,
        bool expected)
    {
        Assert.Equal(
            expected,
            FrontendFocusArbitrator.IsXboxOrGamingShellForeground(fgProc, coreChild, className, title));
    }

    [Fact]
    public void FocusArbitrator_KeepsGamepadRoutingAliveForConsoleAndQamUnderXboxShell()
    {
        // Main Console visible in Xbox FSE while XboxPcApp reclaims Win32 foreground -> still routes gamepad to "console"
        string? consoleTarget = FrontendFocusArbitrator.ResolveActiveUiTarget(
            qamInteractiveVisible: false,
            qamActiveOrForeground: false,
            mainVisible: true,
            mainActiveOrForeground: false,
            desktopHasNoForeground: false,
            foregroundIsXboxOrGamingShell: true,
            mainEverFocusedSinceShow: true);
        Assert.Equal("console", consoleTarget);

        // QAM visible in Xbox FSE while XboxPcApp reclaims Win32 foreground -> still routes gamepad to "qam"
        string? qamTarget = FrontendFocusArbitrator.ResolveActiveUiTarget(
            qamInteractiveVisible: true,
            qamActiveOrForeground: false,
            mainVisible: false,
            mainActiveOrForeground: false,
            desktopHasNoForeground: false,
            qamEverFocusedSinceShow: true,
            foregroundIsXboxOrGamingShell: true);
        Assert.Equal("qam", qamTarget);

        // QAM must NOT auto-dismiss when Xbox FSE / Game Bar holds foreground
        bool shouldDismiss = FrontendFocusArbitrator.ShouldAutoDismissQamOnExternalForeground(
            qamInteractiveVisible: true,
            msSinceShown: 1200,
            foregroundHwnd: 0x1234,
            foregroundPid: 9999,
            selfPid: 1000,
            tabTipVisible: false,
            qamEverFocusedSinceShow: true,
            externalForegroundIsXboxOrGamingShell: true);
        Assert.False(shouldDismiss);

        // Meanwhile on Desktop, clicking into an actual game (non-Xbox shell) still yields gamepad back to the game
        string? normalGameTarget = FrontendFocusArbitrator.ResolveActiveUiTarget(
            qamInteractiveVisible: false,
            qamActiveOrForeground: false,
            mainVisible: true,
            mainActiveOrForeground: false,
            desktopHasNoForeground: false,
            foregroundIsXboxOrGamingShell: false,
            mainEverFocusedSinceShow: true);
        Assert.Null(normalGameTarget);
    }

    // --- Issue #14: Filter Hardware Ghost F14/F15 During Back-Button Recording ---

    [Fact]
    public void GpdCodec_IgnoresSuppressedGhostF14AndF15DuringRecording()
    {
        // L4 mapped to Alt+F4 -> ghost F14 suppressed; pressing L4 during recording must ignore ghost F14
        Assert.True(GpdV2PacketCodec.ShouldIgnoreGhostFnDuringRecord(0x7D, suppressGhostF14: true, suppressGhostF15: true));
        Assert.True(GpdV2PacketCodec.ShouldIgnoreGhostFnDuringRecord(0x7E, suppressGhostF14: true, suppressGhostF15: true));

        // Actual Alt (0xA4) and F4 (0x73) must NEVER be ignored
        Assert.False(GpdV2PacketCodec.ShouldIgnoreGhostFnDuringRecord(0xA4, suppressGhostF14: true, suppressGhostF15: true));
        Assert.False(GpdV2PacketCodec.ShouldIgnoreGhostFnDuringRecord(0x73, suppressGhostF14: true, suppressGhostF15: true));

        // When F14 is NOT suppressed (e.g. intentionally mapped or non-GPD controller), allow recording it
        Assert.False(GpdV2PacketCodec.ShouldIgnoreGhostFnDuringRecord(0x7D, suppressGhostF14: false, suppressGhostF15: true));
    }

    [Theory]
    [InlineData("1.07", true)]
    [InlineData("K1.07", true)]
    [InlineData("1.06", true)]
    [InlineData("1.08", false)]
    [InlineData("1.18", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void GpdCodec_DetectsEarlyK107LeftAltFirmwareBug(string? fwK, bool expected)
    {
        Assert.Equal(expected, GpdV2PacketCodec.HasKnownLeftAltModifierBug(fwK));
    }
}

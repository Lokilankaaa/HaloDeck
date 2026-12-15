namespace HaloDeck.Core.Services;

/// <summary>
/// Pure focus &amp; controller-target arbitration rules ensuring HaloDeck UI and a game
/// never process controller input simultaneously.
/// </summary>
public static class FrontendFocusArbitrator
{
    public const double SummonFocusGraceMs = 450.0;
    public const long RecentGamepadCloseWindowMs = 350;
    public const int MaxCloseReleaseWaitMs = 2500;
    public const int PostReleaseDrainMs = 160;

    public static bool ShouldEngageCloseFocusShield(
        bool isAnyButtonOrTriggerHeld,
        long msSinceLastButtonOrTrigger,
        bool isEscapeKeyHeld)
    {
        if (isAnyButtonOrTriggerHeld || isEscapeKeyHeld)
        {
            return true;
        }

        return msSinceLastButtonOrTrigger >= 0 && msSinceLastButtonOrTrigger <= RecentGamepadCloseWindowMs;
    }

    private static readonly HashSet<string> XboxOrGamingShellProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "XboxPcApp",
        "XboxPcAppFT",
        "XboxApp",
        "GameBar",
        "XboxGameBar",
        "XboxGameBarWidgets",
        "GameBarFTServer",
        "GameBarPresenceWriter",
        "XboxGameOverlay",
        "GamingServices",
        "ShellHost",
        "ShellExperienceHost"
    };

    private static readonly HashSet<string> XboxHostedAppProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "XboxPcApp",
        "XboxPcAppFT",
        "XboxApp",
        "GameBar",
        "XboxGameBar",
        "XboxGameBarWidgets",
        "XboxGameOverlay"
    };

    private static string NormalizeProcessName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return string.Empty;
        string trimmed = name.Trim();
        return trimmed.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            ? trimmed[..^4]
            : trimmed;
    }

    /// <summary>
    /// Detects Windows 11 Xbox Full Screen Experience (Build 26300+) and Game Bar shell foreground hosts
    /// that aggressively police/reclaim Win32 focus over visible HaloDeck windows (Issue #12).
    /// </summary>
    public static bool IsXboxOrGamingShellForeground(
        string? foregroundProcessName,
        string? hostedCoreWindowProcessName = null,
        string? windowClassName = null,
        string? windowTitle = null)
    {
        string fgProc = NormalizeProcessName(foregroundProcessName);
        if (fgProc.Length > 0 && XboxOrGamingShellProcesses.Contains(fgProc))
        {
            return true;
        }

        string childProc = NormalizeProcessName(hostedCoreWindowProcessName);
        if (childProc.Length > 0 && XboxHostedAppProcesses.Contains(childProc))
        {
            return true;
        }

        // In Win11 Xbox Full Screen Experience (Build 26300+), ApplicationFrameHost hosts the Xbox app;
        // if CoreWindow PID lookup is restricted by UIPI, fall back to the frame window title.
        if (string.Equals(fgProc, "ApplicationFrameHost", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(windowClassName?.Trim(), "ApplicationFrameWindow", StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(windowTitle))
        {
            string title = windowTitle.Trim();
            if (string.Equals(title, "Xbox", StringComparison.OrdinalIgnoreCase) ||
                title.StartsWith("Xbox ", StringComparison.OrdinalIgnoreCase) ||
                title.StartsWith("Game Bar", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    public static string? ResolveActiveUiTarget(
        bool qamInteractiveVisible,
        bool qamActiveOrForeground,
        bool mainVisible,
        bool mainActiveOrForeground,
        bool desktopHasNoForeground,
        bool qamFocusBlockedByElevation = false,
        bool tabTipVisible = false,
        bool qamEverFocusedSinceShow = true,
        bool foregroundIsXboxOrGamingShell = false,
        bool mainEverFocusedSinceShow = true)
    {
        if (tabTipVisible)
        {
            return null;
        }

        if (qamInteractiveVisible &&
            (qamActiveOrForeground ||
             desktopHasNoForeground ||
             qamFocusBlockedByElevation ||
             !qamEverFocusedSinceShow ||
             foregroundIsXboxOrGamingShell))
        {
            return "qam";
        }

        if (mainVisible &&
            (mainActiveOrForeground ||
             desktopHasNoForeground ||
             !mainEverFocusedSinceShow ||
             foregroundIsXboxOrGamingShell))
        {
            return "console";
        }

        return null;
    }

    public static bool ShouldReassertQamForeground(
        bool qamInteractiveVisible,
        double msSinceShown,
        nint foregroundHwnd,
        bool qamIsForeground)
    {
        if (!qamInteractiveVisible || foregroundHwnd == 0 || qamIsForeground)
        {
            return false;
        }

        return msSinceShown >= 0 && msSinceShown < SummonFocusGraceMs;
    }

    public static bool ShouldAutoDismissQamOnExternalForeground(
        bool qamInteractiveVisible,
        double msSinceShown,
        nint foregroundHwnd,
        uint foregroundPid,
        uint selfPid,
        bool tabTipVisible,
        bool externalForegroundIsElevated = false,
        bool selfIsElevated = false,
        bool qamWebViewInitialized = true,
        bool qamEverFocusedSinceShow = true,
        bool externalForegroundIsXboxOrGamingShell = false)
    {
        if (!qamInteractiveVisible || foregroundHwnd == 0 || tabTipVisible)
        {
            return false;
        }

        // Never auto-dismiss QAM while WebView2 is still cold-starting on first summon.
        if (!qamWebViewInitialized)
        {
            return false;
        }

        if (foregroundPid == 0 || foregroundPid == selfPid)
        {
            return false;
        }

        // In Windows 11 Xbox Full Screen Experience (Build 26300+), XboxPcApp / GameBar / ShellHost
        // frequently retain or reclaim Win32 foreground over topmost overlays; never auto-dismiss QAM.
        if (externalForegroundIsXboxOrGamingShell)
        {
            return false;
        }

        // When a non-elevated HaloDeck opens QAM over an admin-elevated game (e.g. Wuthering Waves / Endfield / NTE),
        // Windows UIPI prevents SetForegroundWindow from taking focus away from the game.
        // Never auto-dismiss QAM solely because UIPI kept foreground on the elevated game.
        if (externalForegroundIsElevated && !selfIsElevated)
        {
            return false;
        }

        // If QAM has NEVER acquired foreground focus since ShowOverlayAsync (e.g., ACE anti-cheat or
        // DX11/DX12 fullscreen focus-steal resistance), keep QAM open instead of silently killing it at 450ms;
        // the user can still close it cleanly with B / Esc / QAM toggle.
        if (!qamEverFocusedSinceShow)
        {
            return false;
        }

        return msSinceShown >= SummonFocusGraceMs;
    }
}

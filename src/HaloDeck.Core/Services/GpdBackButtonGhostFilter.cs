namespace HaloDeck.Core.Services;

public enum BackButtonFnDispatchAction
{
    None = 0,
    CycleOsd = 1,
    SendInsert = 2,
    ToggleConsole = 3
}

/// <summary>
/// Disambiguates GPD Win 5 hardware ghost paddle keys (L4 always emits raw F14; R4 always emits raw F15)
/// from user-assigned cross-slot F14/F15 mappings, and handles zero-conflict F18/F19/F20 back-button keys.
/// </summary>
public sealed class GpdBackButtonGhostFilter
{
    public const long CompanionWindowMs = 75;
    private const long PostDispatchCooldownMs = 120;

    private readonly object _sync = new();
    private bool _requireCompanionF15ForF14;
    private bool _requireCompanionF14ForF15;
    private long _lastSeenF14Ms;
    private long _lastSeenF15Ms;
    private long _pendingF14Ms;
    private long _pendingF15Ms;
    private long _lastDispatchedF14Ms;
    private long _lastDispatchedF15Ms;

    public bool RequireCompanionF15ForF14
    {
        get { lock (_sync) return _requireCompanionF15ForF14; }
    }

    public bool RequireCompanionF14ForF15
    {
        get { lock (_sync) return _requireCompanionF14ForF15; }
    }

    public void UpdateCrossSlotPolicy(bool requireCompanionF15ForF14, bool requireCompanionF14ForF15)
    {
        lock (_sync)
        {
            _requireCompanionF15ForF14 = requireCompanionF15ForF14;
            _requireCompanionF14ForF15 = requireCompanionF14ForF15;
            _lastSeenF14Ms = 0;
            _lastSeenF15Ms = 0;
            _pendingF14Ms = 0;
            _pendingF15Ms = 0;
        }
    }

    /// <summary>
    /// Evaluates a hardware key-down event (from WH_KEYBOARD_LL or RawInput) for VK_F14..VK_F20
    /// and returns which HaloDeck back-button action should fire, if any.
    /// </summary>
    public BackButtonFnDispatchAction ProcessFnKeyDown(
        uint vkCode,
        long nowMs,
        bool f14Assigned,
        bool f15Assigned,
        bool f16Assigned,
        bool f18Assigned,
        bool f19Assigned,
        bool f20Assigned)
    {
        // Zero-conflict dedicated keys (no GPD Win 5 hardware ghost interference)
        if (vkCode == 0x81 && f18Assigned) return BackButtonFnDispatchAction.CycleOsd;
        if (vkCode == 0x82 && f19Assigned) return BackButtonFnDispatchAction.SendInsert;
        if (vkCode == 0x83 && f20Assigned) return BackButtonFnDispatchAction.ToggleConsole;
        if (vkCode == 0x7F && f16Assigned) return BackButtonFnDispatchAction.ToggleConsole;

        if (vkCode is not (0x7D or 0x7E))
        {
            return BackButtonFnDispatchAction.None;
        }

        lock (_sync)
        {
            if (vkCode == 0x7D) // VK_F14
            {
                _lastSeenF14Ms = nowMs;

                // Check if a pending cross-slot L4=F15 was waiting for L4's hardware ghost F14
                if (f15Assigned && _requireCompanionF14ForF15 &&
                    _pendingF15Ms > 0 && nowMs - _pendingF15Ms <= CompanionWindowMs &&
                    (_lastDispatchedF15Ms == 0 || nowMs - _lastDispatchedF15Ms >= PostDispatchCooldownMs))
                {
                    _pendingF15Ms = 0;
                    _lastSeenF14Ms = 0;
                    _lastDispatchedF15Ms = nowMs;
                    return BackButtonFnDispatchAction.SendInsert;
                }

                if (!f14Assigned)
                {
                    return BackButtonFnDispatchAction.None;
                }

                if (!_requireCompanionF15ForF14)
                {
                    return BackButtonFnDispatchAction.CycleOsd;
                }

                if (_lastDispatchedF14Ms > 0 && nowMs - _lastDispatchedF14Ms < PostDispatchCooldownMs)
                {
                    return BackButtonFnDispatchAction.None;
                }

                // Cross-slot R4=F14: only dispatch if R4's hardware ghost F15 arrived right alongside F14.
                if (_lastSeenF15Ms > 0 && nowMs - _lastSeenF15Ms <= CompanionWindowMs)
                {
                    _lastSeenF15Ms = 0;
                    _pendingF14Ms = 0;
                    _lastDispatchedF14Ms = nowMs;
                    return BackButtonFnDispatchAction.CycleOsd;
                }

                // Otherwise hold briefly in case F14 arrived milliseconds before R4's ghost F15.
                // If this was L4's lone ghost F14 (e.g. L4=Alt+F4), no F15 follows and it silently expires!
                _pendingF14Ms = nowMs;
                return BackButtonFnDispatchAction.None;
            }
            else // vkCode == 0x7E (VK_F15)
            {
                _lastSeenF15Ms = nowMs;

                // Check if a pending cross-slot R4=F14 was waiting for R4's hardware ghost F15
                if (f14Assigned && _requireCompanionF15ForF14 &&
                    _pendingF14Ms > 0 && nowMs - _pendingF14Ms <= CompanionWindowMs &&
                    (_lastDispatchedF14Ms == 0 || nowMs - _lastDispatchedF14Ms >= PostDispatchCooldownMs))
                {
                    _pendingF14Ms = 0;
                    _lastSeenF15Ms = 0;
                    _lastDispatchedF14Ms = nowMs;
                    return BackButtonFnDispatchAction.CycleOsd;
                }

                if (!f15Assigned)
                {
                    return BackButtonFnDispatchAction.None;
                }

                if (!_requireCompanionF14ForF15)
                {
                    return BackButtonFnDispatchAction.SendInsert;
                }

                if (_lastDispatchedF15Ms > 0 && nowMs - _lastDispatchedF15Ms < PostDispatchCooldownMs)
                {
                    return BackButtonFnDispatchAction.None;
                }

                // Cross-slot L4=F15: only dispatch if L4's hardware ghost F14 arrived right alongside F15.
                if (_lastSeenF14Ms > 0 && nowMs - _lastSeenF14Ms <= CompanionWindowMs)
                {
                    _lastSeenF14Ms = 0;
                    _pendingF15Ms = 0;
                    _lastDispatchedF15Ms = nowMs;
                    return BackButtonFnDispatchAction.SendInsert;
                }

                _pendingF15Ms = nowMs;
                return BackButtonFnDispatchAction.None;
            }
        }
    }
}

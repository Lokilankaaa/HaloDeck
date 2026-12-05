using HaloDeck.Core.Models;

namespace HaloDeck.Core.Services;

public readonly record struct GyroSample(
    double PitchDegPerSec,
    double YawDegPerSec,
    double RollDegPerSec,
    double AccelX,
    double AccelY,
    double AccelZ,
    double DeltaSeconds);

public readonly record struct GyroMouseOutput(
    int Dx,
    int Dy,
    double FilteredYawDegPerSec,
    double FilteredPitchDegPerSec,
    double FilteredRollDegPerSec);

public readonly record struct GyroStickOutput(
    short StickX,
    short StickY,
    double NormalizedX,
    double NormalizedY);

public readonly record struct GyroCalibrationUpdate(
    bool IsCalibrating,
    bool Completed,
    double Progress,
    double BiasX,
    double BiasY,
    double BiasZ,
    int SampleCount);

public enum SensorSampleSource
{
    WaitForCallback,
    UseCallbackCache,
    PollGetData
}

public readonly record struct GyroMouseGateResult(
    bool OutputMouse,
    bool PausedByUiFocus);

/// <summary>
/// Pure-logic gyroscope DSP pipeline: settings normalization, stationary bias calibration,
/// soft deadzone, time-normalized EMA smoothing, landscape axis mapping, and sub-pixel accumulation.
/// </summary>
public sealed class GyroSignalProcessor
{
    public const double BasePixelsPerDegree = 14.0;
    public const double BaseStickFullScaleDegPerSec = 120.0;
    public const double MinSensitivity = 0.1;
    public const double MaxSensitivity = 15.0;

    // XInput button bitmasks matching XInputButtons flags
    private const ushort XInputDPadUp = 0x0001;
    private const ushort XInputDPadDown = 0x0002;
    private const ushort XInputDPadLeft = 0x0004;
    private const ushort XInputDPadRight = 0x0008;
    private const ushort XInputStart = 0x0010;
    private const ushort XInputBack = 0x0020;
    private const ushort XInputLeftThumb = 0x0040;
    private const ushort XInputRightThumb = 0x0080;
    private const ushort XInputLeftShoulder = 0x0100;
    private const ushort XInputRightShoulder = 0x0200;
    private const ushort XInputA = 0x1000;
    private const ushort XInputB = 0x2000;
    private const ushort XInputX = 0x4000;
    private const ushort XInputY = 0x8000;

    private double _filteredYaw;
    private double _filteredPitch;
    private double _filteredRoll;
    private double _carryX;
    private double _carryY;

    private bool _prevTriggerPressed;
    private bool _toggleLatched;

    private bool _isCalibrating;
    private double _calDurationSeconds = 1.8;
    private double _calElapsedSeconds;
    private double _calSumX;
    private double _calSumY;
    private double _calSumZ;
    private int _calSamples;

    public bool IsCalibrating => _isCalibrating;
    public bool IsToggleLatched => _toggleLatched;

    public double CalibrationProgress => !_isCalibrating
        ? 0.0
        : Math.Clamp(_calElapsedSeconds / Math.Max(0.1, _calDurationSeconds), 0.0, 1.0);

    public static string NormalizeMode(string? mode)
    {
        return (mode ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "mouse" => "mouse",
            "dsu" => "dsu",
            "both" => "both",
            _ => "off"
        };
    }

    public static string ComposeMode(bool mouseEnabled, bool dsuEnabled) => (mouseEnabled, dsuEnabled) switch
    {
        (true, true) => "both",
        (true, false) => "mouse",
        (false, true) => "dsu",
        _ => "off"
    };

    public static (bool MouseEnabled, bool DsuEnabled) SplitMode(string? mode) => NormalizeMode(mode) switch
    {
        "both" => (true, true),
        "mouse" => (true, false),
        "dsu" => (false, true),
        _ => (false, false)
    };

    public static string NormalizeTriggerBehavior(string? behavior)
    {
        return (behavior ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "hold_pause" => "hold_pause",
            "toggle" => "toggle",
            _ => "hold"
        };
    }

    public static string NormalizeModeOverride(string? mode)
    {
        return (mode ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "off" => "off",
            "mouse" => "mouse",
            "right_stick" => "right_stick",
            "left_stick" => "left_stick",
            "dsu" => "dsu",
            "both" => "both",
            _ => string.Empty
        };
    }

    public static string NormalizeAimOutputTarget(string? target)
    {
        return (target ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "right_stick" or "rstick" or "rs" => "right_stick",
            "left_stick" or "lstick" or "ls" => "left_stick",
            _ => "mouse"
        };
    }

    public static bool TryParseVirtualKey(string? activation, out int vk)
    {
        vk = 0;
        if (string.IsNullOrWhiteSpace(activation)) return false;
        var s = activation.Trim();
        if (!s.StartsWith("vk:", StringComparison.OrdinalIgnoreCase)) return false;
        var hex = s[3..].Trim();
        if (hex.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) hex = hex[2..];
        if (!int.TryParse(hex, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out int parsed))
            return false;
        if (parsed is < 0x08 or > 0xFE) return false;
        vk = parsed;
        return true;
    }

    public static string NormalizeActivation(string? activation)
    {
        if (TryParseVirtualKey(activation, out int vk))
        {
            return $"vk:0x{vk:X2}";
        }

        return (activation ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "always" => "always",
            "lt" => "lt",
            "rt" => "rt",
            "lb" => "lb",
            "rb" => "rb",
            "ls" => "ls",
            "rs" => "rs",
            "a" => "a",
            "b" => "b",
            "x" => "x",
            "y" => "y",
            "start" => "start",
            "back" => "back",
            "dpad_up" => "dpad_up",
            "dpad_down" => "dpad_down",
            "dpad_left" => "dpad_left",
            "dpad_right" => "dpad_right",
            "lt_pause" => "lt_pause",
            _ => "lt"
        };
    }

    public static string FormatActivationLabel(string? activation)
    {
        var norm = NormalizeActivation(activation);
        if (TryParseVirtualKey(norm, out int vk))
        {
            return FormatVirtualKeyLabel(vk);
        }

        return norm switch
        {
            "always" => "常开",
            "lt" => "LT",
            "rt" => "RT",
            "lb" => "LB",
            "rb" => "RB",
            "ls" => "L3",
            "rs" => "R3",
            "a" => "手柄 A",
            "b" => "手柄 B",
            "x" => "手柄 X",
            "y" => "手柄 Y",
            "start" => "Start",
            "back" => "Back",
            "dpad_up" => "十字 ↑",
            "dpad_down" => "十字 ↓",
            "dpad_left" => "十字 ←",
            "dpad_right" => "十字 →",
            "lt_pause" => "LT",
            _ => "LT"
        };
    }

    public static string FormatVirtualKeyLabel(int vk) => vk switch
    {
        0x08 => "Backspace",
        0x09 => "Tab",
        0x0D => "Enter",
        0x14 => "CapsLock",
        0x1B => "Esc",
        0x20 => "Space",
        0x21 => "PgUp",
        0x22 => "PgDn",
        0x23 => "End",
        0x24 => "Home",
        0x25 => "←",
        0x26 => "↑",
        0x27 => "→",
        0x28 => "↓",
        0x2C => "PrtSc",
        0x2D => "Insert",
        0x2E => "Delete",
        >= 0x30 and <= 0x39 => ((char)('0' + (vk - 0x30))).ToString(),
        >= 0x41 and <= 0x5A => ((char)('A' + (vk - 0x41))).ToString(),
        0x5B => "LWin",
        0x5C => "RWin",
        0x80 => "F17 (背键)",
        >= 0x70 and <= 0x87 => $"F{vk - 0x6F}",
        0xA0 => "LShift",
        0xA1 => "RShift",
        0xA2 => "LCtrl",
        0xA3 => "RCtrl",
        0xA4 => "LAlt",
        0xA5 => "RAlt",
        0xBA => ";",
        0xBB => "=",
        0xBC => ",",
        0xBD => "-",
        0xBE => ".",
        0xBF => "/",
        0xC0 => "`",
        0xDB => "[",
        0xDC => "\\",
        0xDD => "]",
        0xDE => "'",
        _ => $"VK 0x{vk:X2}"
    };

    public static string NormalizeHorizontalAxis(string? axis)
    {
        return (axis ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "roll" => "roll",
            "combined" => "combined",
            _ => "yaw"
        };
    }

    public static void NormalizeSettings(GyroSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        settings.Mode = NormalizeMode(settings.Mode);
        settings.AimOutputTarget = NormalizeAimOutputTarget(settings.AimOutputTarget);
        settings.TriggerBehavior = NormalizeTriggerBehavior(settings.TriggerBehavior);
        if (string.Equals(settings.Activation?.Trim(), "lt_pause", StringComparison.OrdinalIgnoreCase))
        {
            settings.Activation = "lt";
            settings.TriggerBehavior = "hold_pause";
        }
        else
        {
            settings.Activation = NormalizeActivation(settings.Activation);
        }
        settings.HorizontalAxis = NormalizeHorizontalAxis(settings.HorizontalAxis);
        settings.SensitivityX = SanitizeClamped(settings.SensitivityX, 1.0, MinSensitivity, MaxSensitivity);
        settings.SensitivityY = SanitizeClamped(settings.SensitivityY, 1.0, MinSensitivity, MaxSensitivity);
        settings.DeadzoneDegPerSec = SanitizeClamped(settings.DeadzoneDegPerSec, 0.8, 0.0, 5.0);
        settings.StickAntiDeadzone = SanitizeClamped(settings.StickAntiDeadzone, 0.15, 0.0, 0.45);
        settings.Smoothing = SanitizeClamped(settings.Smoothing, 0.25, 0.0, 0.85);
        settings.DsuPort = Math.Clamp(settings.DsuPort <= 0 ? 26760 : settings.DsuPort, 1024, 65535);
        settings.BiasX = SanitizeClamped(settings.BiasX, 0.0, -50.0, 50.0);
        settings.BiasY = SanitizeClamped(settings.BiasY, 0.0, -50.0, 50.0);
        settings.BiasZ = SanitizeClamped(settings.BiasZ, 0.0, -50.0, 50.0);
    }

    public static GyroSettings ResolveEffectiveSettings(GyroSettings global, GamePerformanceProfile? activeProfile)
    {
        ArgumentNullException.ThrowIfNull(global);

        var resolved = new GyroSettings
        {
            Mode = global.Mode,
            AimOutputTarget = global.AimOutputTarget,
            TriggerBehavior = global.TriggerBehavior,
            Activation = global.Activation,
            HorizontalAxis = global.HorizontalAxis,
            SensitivityX = global.SensitivityX,
            SensitivityY = global.SensitivityY,
            DeadzoneDegPerSec = global.DeadzoneDegPerSec,
            StickAntiDeadzone = global.StickAntiDeadzone,
            StickPassthrough = global.StickPassthrough,
            Smoothing = global.Smoothing,
            InvertX = global.InvertX,
            InvertY = global.InvertY,
            SwapXY = global.SwapXY,
            DsuPort = global.DsuPort,
            BiasX = global.BiasX,
            BiasY = global.BiasY,
            BiasZ = global.BiasZ
        };
        NormalizeSettings(resolved);

        if (activeProfile is { Enabled: true })
        {
            string modeOverride = NormalizeModeOverride(activeProfile.GyroModeOverride);
            if (!string.IsNullOrEmpty(modeOverride))
            {
                if (modeOverride is "right_stick" or "left_stick")
                {
                    resolved.Mode = ComposeMode(mouseEnabled: true, dsuEnabled: resolved.DsuEnabled);
                    resolved.AimOutputTarget = modeOverride;
                }
                else
                {
                    resolved.Mode = modeOverride;
                    if (modeOverride == "mouse")
                    {
                        resolved.AimOutputTarget = "mouse";
                    }
                }
            }

            double scale = (!double.IsFinite(activeProfile.GyroSensitivityScale) || activeProfile.GyroSensitivityScale <= 0.0)
                ? 1.0
                : Math.Clamp(activeProfile.GyroSensitivityScale, 0.3, 3.0);
            resolved.SensitivityX = Math.Clamp(resolved.SensitivityX * scale, MinSensitivity, MaxSensitivity);
            resolved.SensitivityY = Math.Clamp(resolved.SensitivityY * scale, MinSensitivity, MaxSensitivity);
        }

        return resolved;
    }

    public static bool EvaluateRawTriggerPressed(
        string? activation,
        ushort buttonsMask,
        byte leftTrigger,
        byte rightTrigger,
        Func<int, bool>? isVkPressed = null,
        byte triggerThreshold = 40)
    {
        var norm = NormalizeActivation(activation);
        if (TryParseVirtualKey(norm, out int vk))
        {
            return isVkPressed is not null && isVkPressed(vk);
        }

        return norm switch
        {
            "always" => true,
            "lt" or "lt_pause" => leftTrigger > triggerThreshold,
            "rt" => rightTrigger > triggerThreshold,
            "lb" => (buttonsMask & XInputLeftShoulder) != 0,
            "rb" => (buttonsMask & XInputRightShoulder) != 0,
            "ls" => (buttonsMask & XInputLeftThumb) != 0,
            "rs" => (buttonsMask & XInputRightThumb) != 0,
            "a" => (buttonsMask & XInputA) != 0,
            "b" => (buttonsMask & XInputB) != 0,
            "x" => (buttonsMask & XInputX) != 0,
            "y" => (buttonsMask & XInputY) != 0,
            "start" => (buttonsMask & XInputStart) != 0,
            "back" => (buttonsMask & XInputBack) != 0,
            "dpad_up" => (buttonsMask & XInputDPadUp) != 0,
            "dpad_down" => (buttonsMask & XInputDPadDown) != 0,
            "dpad_left" => (buttonsMask & XInputDPadLeft) != 0,
            "dpad_right" => (buttonsMask & XInputDPadRight) != 0,
            _ => leftTrigger > triggerThreshold
        };
    }

    public bool EvaluateTriggerOutput(string? activation, string? triggerBehavior, bool rawKeyPressed)
    {
        var normAct = NormalizeActivation(activation);
        if (normAct == "always")
        {
            _prevTriggerPressed = false;
            return true;
        }

        if (normAct == "lt_pause")
        {
            _prevTriggerPressed = rawKeyPressed;
            return !rawKeyPressed;
        }

        switch (NormalizeTriggerBehavior(triggerBehavior))
        {
            case "hold_pause":
                _prevTriggerPressed = rawKeyPressed;
                return !rawKeyPressed;
            case "toggle":
                if (rawKeyPressed && !_prevTriggerPressed)
                {
                    _toggleLatched = !_toggleLatched;
                }
                _prevTriggerPressed = rawKeyPressed;
                return _toggleLatched;
            default: // "hold"
                _prevTriggerPressed = rawKeyPressed;
                return rawKeyPressed;
        }
    }

    public void ResetTriggerState()
    {
        _prevTriggerPressed = false;
        _toggleLatched = false;
    }

    public static bool EvaluateActivation(
        string? activation,
        ushort buttonsMask,
        byte leftTrigger,
        byte rightTrigger,
        byte triggerThreshold = 40)
    {
        var norm = NormalizeActivation(activation);
        bool pressed = EvaluateRawTriggerPressed(norm, buttonsMask, leftTrigger, rightTrigger, null, triggerThreshold);
        return norm == "lt_pause" ? !pressed : pressed;
    }

    /// <summary>
    /// Decides whether to consume a cached callback sample or fall back to active COM ISensor.GetData() polling.
    /// Prevents sensor freezing when hardware drivers (e.g. ACPI BMI0160) never emit OnDataUpdated callbacks.
    /// </summary>
    public static SensorSampleSource SelectSampleSource(
        bool hasRealCallbackSample,
        long callbackAgeMs,
        long elapsedSinceStartMs,
        long freshCallbackThresholdMs = 120,
        long initialCallbackGraceMs = 150)
    {
        if (hasRealCallbackSample && callbackAgeMs >= 0 && callbackAgeMs < freshCallbackThresholdMs)
        {
            return SensorSampleSource.UseCallbackCache;
        }
        if (!hasRealCallbackSample && elapsedSinceStartMs < initialCallbackGraceMs)
        {
            return SensorSampleSource.WaitForCallback;
        }
        return SensorSampleSource.PollGetData;
    }

    /// <summary>
    /// Determines whether mouse movement should be emitted right now and whether UI focus is pausing continuous modes.
    /// Hold triggers remain responsive while HaloDeck Console/QAM is open so players can tune sensitivity live.
    /// </summary>
    public static GyroMouseGateResult EvaluateMouseOutputGate(
        bool mouseModeEnabled,
        bool activationHeld,
        bool isUiActive,
        bool isRecordingTrigger,
        string? activation,
        string? triggerBehavior)
    {
        if (!mouseModeEnabled || !activationHeld || isRecordingTrigger)
        {
            return new GyroMouseGateResult(false, false);
        }

        string normAct = NormalizeActivation(activation);
        string normBehavior = NormalizeTriggerBehavior(triggerBehavior);
        bool allowWhileUiActive = normBehavior == "hold" && normAct != "always" && normAct != "lt_pause";

        if (isUiActive && !allowWhileUiActive)
        {
            return new GyroMouseGateResult(false, true);
        }

        return new GyroMouseGateResult(true, false);
    }

    public void StartCalibration(double durationSeconds = 1.8)
    {
        _isCalibrating = true;
        _calDurationSeconds = Math.Clamp(durationSeconds, 0.2, 10.0);
        _calElapsedSeconds = 0.0;
        _calSumX = 0.0;
        _calSumY = 0.0;
        _calSumZ = 0.0;
        _calSamples = 0;
        ResetFilterState();
    }

    public void CancelCalibration()
    {
        _isCalibrating = false;
        _calElapsedSeconds = 0.0;
        _calSumX = 0.0;
        _calSumY = 0.0;
        _calSumZ = 0.0;
        _calSamples = 0;
    }

    public GyroCalibrationUpdate FeedCalibrationSample(double rawX, double rawY, double rawZ, double dtSeconds)
    {
        if (!_isCalibrating)
        {
            return new GyroCalibrationUpdate(false, false, 0.0, 0.0, 0.0, 0.0, 0);
        }

        double dt = double.IsFinite(dtSeconds) ? Math.Clamp(dtSeconds, 0.001, 0.1) : 0.01;
        if (double.IsFinite(rawX) && double.IsFinite(rawY) && double.IsFinite(rawZ))
        {
            _calSumX += rawX;
            _calSumY += rawY;
            _calSumZ += rawZ;
            _calSamples++;
        }
        _calElapsedSeconds += dt;

        bool completed = (_calElapsedSeconds >= _calDurationSeconds && _calSamples >= 10) || _calSamples >= 200;
        if (completed && _calSamples > 0)
        {
            double bx = Math.Clamp(_calSumX / _calSamples, -50.0, 50.0);
            double by = Math.Clamp(_calSumY / _calSamples, -50.0, 50.0);
            double bz = Math.Clamp(_calSumZ / _calSamples, -50.0, 50.0);
            int count = _calSamples;
            _isCalibrating = false;
            return new GyroCalibrationUpdate(false, true, 1.0, bx, by, bz, count);
        }

        return new GyroCalibrationUpdate(true, false, CalibrationProgress, 0.0, 0.0, 0.0, _calSamples);
    }

    public void ResetFilterState()
    {
        _filteredYaw = 0.0;
        _filteredPitch = 0.0;
        _filteredRoll = 0.0;
        _carryX = 0.0;
        _carryY = 0.0;
    }

    /// <summary>
    /// Converts raw Windows Sensor angular velocities (deg/s in standard landscape frame:
    /// +X right, +Y up, +Z out of screen) into filtered mouse displacement.
    /// Turning handheld right yields negative Y angular velocity -> negated for +dx.
    /// Rolling clockwise (right) yields negative Z angular velocity -> negated for +dx.
    /// Tilting top edge away (look up) yields negative X angular velocity -> +dy negative (cursor up).
    /// </summary>
    public GyroMouseOutput ProcessSample(
        double rawGyroX,
        double rawGyroY,
        double rawGyroZ,
        double dtSeconds,
        GyroSettings settings,
        bool mouseOutputActive)
    {
        ArgumentNullException.ThrowIfNull(settings);

        double dt = double.IsFinite(dtSeconds) ? Math.Clamp(dtSeconds, 0.001, 0.05) : 0.01;
        double safeX = double.IsFinite(rawGyroX) ? rawGyroX : 0.0;
        double safeY = double.IsFinite(rawGyroY) ? rawGyroY : 0.0;
        double safeZ = double.IsFinite(rawGyroZ) ? rawGyroZ : 0.0;

        double adjX = safeX - settings.BiasX;
        double adjY = safeY - settings.BiasY;
        double adjZ = safeZ - settings.BiasZ;
        double pitch = settings.SwapXY ? adjY : adjX;
        double yaw = settings.SwapXY ? -adjX : -adjY;
        double roll = -adjZ;

        double dz = Math.Clamp(settings.DeadzoneDegPerSec, 0.0, 5.0);
        pitch = ApplyDeadzone(pitch, dz);
        yaw = ApplyDeadzone(yaw, dz);
        roll = ApplyDeadzone(roll, dz);

        double smoothing = Math.Clamp(settings.Smoothing, 0.0, 0.85);
        double alpha = smoothing <= 0.0001
            ? 1.0
            : 1.0 - Math.Pow(smoothing, dt / 0.01);

        _filteredPitch += (pitch - _filteredPitch) * alpha;
        _filteredYaw += (yaw - _filteredYaw) * alpha;
        _filteredRoll += (roll - _filteredRoll) * alpha;

        double horizDegPerSec = NormalizeHorizontalAxis(settings.HorizontalAxis) switch
        {
            "roll" => _filteredRoll,
            "combined" => _filteredYaw + (_filteredRoll * 0.75),
            _ => _filteredYaw
        };
        double vertDegPerSec = _filteredPitch;

        if (settings.InvertX) horizDegPerSec = -horizDegPerSec;
        if (settings.InvertY) vertDegPerSec = -vertDegPerSec;

        if (!mouseOutputActive)
        {
            _carryX = 0.0;
            _carryY = 0.0;
            return new GyroMouseOutput(0, 0, _filteredYaw, _filteredPitch, _filteredRoll);
        }

        double sensX = Math.Clamp(settings.SensitivityX, MinSensitivity, MaxSensitivity);
        double sensY = Math.Clamp(settings.SensitivityY, MinSensitivity, MaxSensitivity);

        _carryX += horizDegPerSec * dt * BasePixelsPerDegree * sensX;
        _carryY += vertDegPerSec * dt * BasePixelsPerDegree * sensY;

        int dx = (int)Math.Truncate(_carryX);
        int dy = (int)Math.Truncate(_carryY);
        _carryX -= dx;
        _carryY -= dy;

        return new GyroMouseOutput(dx, dy, _filteredYaw, _filteredPitch, _filteredRoll);
    }

    /// <summary>
    /// Converts the most recently filtered angular velocity into a circularly clamped Xbox 360
    /// analog thumbstick deflection ([-32767, +32767]) with soft-knee radial anti-deadzone compensation.
    /// XInput +Y is stick UP, which is opposite to screen-space mouse dy (where up is negative).
    /// </summary>
    public GyroStickOutput ComputeStickOutput(GyroSettings settings, bool stickOutputActive)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (!stickOutputActive)
        {
            return new GyroStickOutput(0, 0, 0.0, 0.0);
        }

        double horizDegPerSec = NormalizeHorizontalAxis(settings.HorizontalAxis) switch
        {
            "roll" => _filteredRoll,
            "combined" => _filteredYaw + (_filteredRoll * 0.75),
            _ => _filteredYaw
        };
        double vertDegPerSec = _filteredPitch;

        if (settings.InvertX) horizDegPerSec = -horizDegPerSec;
        if (settings.InvertY) vertDegPerSec = -vertDegPerSec;

        double sensX = Math.Clamp(settings.SensitivityX, MinSensitivity, MaxSensitivity);
        double sensY = Math.Clamp(settings.SensitivityY, MinSensitivity, MaxSensitivity);

        double nx = (horizDegPerSec * sensX) / BaseStickFullScaleDegPerSec;
        double ny = ((-vertDegPerSec) * sensY) / BaseStickFullScaleDegPerSec;
        double r = Math.Sqrt(nx * nx + ny * ny);
        if (r <= 1e-6 || !double.IsFinite(r))
        {
            return new GyroStickOutput(0, 0, 0.0, 0.0);
        }

        double antiDz = Math.Clamp(settings.StickAntiDeadzone, 0.0, 0.45);
        double effAntiDz = antiDz * Math.Min(1.0, r / 0.04);
        double rOut = Math.Clamp(effAntiDz + (1.0 - effAntiDz) * Math.Min(1.0, r), 0.0, 1.0);

        double outX = (nx / r) * rOut;
        double outY = (ny / r) * rOut;
        short sx = (short)Math.Clamp((int)Math.Round(outX * 32767.0), -32767, 32767);
        short sy = (short)Math.Clamp((int)Math.Round(outY * 32767.0), -32767, 32767);
        return new GyroStickOutput(sx, sy, outX, outY);
    }

    public static short MergeStickAxis(short physical, short gyroDelta)
        => (short)Math.Clamp((int)physical + (int)gyroDelta, -32767, 32767);

    private static double ApplyDeadzone(double value, double deadzone)
    {
        double abs = Math.Abs(value);
        return abs <= deadzone ? 0.0 : Math.CopySign(abs - deadzone, value);
    }

    private static double SanitizeClamped(double value, double fallback, double min, double max)
    {
        return double.IsFinite(value) ? Math.Clamp(value, min, max) : fallback;
    }
}

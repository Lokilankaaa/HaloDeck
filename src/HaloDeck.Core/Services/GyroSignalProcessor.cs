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

public readonly record struct GyroCalibrationUpdate(
    bool IsCalibrating,
    bool Completed,
    double Progress,
    double BiasX,
    double BiasY,
    double BiasZ,
    int SampleCount);

/// <summary>
/// Pure-logic gyroscope DSP pipeline: settings normalization, stationary bias calibration,
/// soft deadzone, time-normalized EMA smoothing, landscape axis mapping, and sub-pixel accumulation.
/// </summary>
public sealed class GyroSignalProcessor
{
    public const double BasePixelsPerDegree = 14.0;

    // XInput button bitmasks matching XInputButtons flags
    private const ushort XInputLeftThumb = 0x0040;
    private const ushort XInputRightThumb = 0x0080;
    private const ushort XInputLeftShoulder = 0x0100;
    private const ushort XInputRightShoulder = 0x0200;

    private double _filteredYaw;
    private double _filteredPitch;
    private double _filteredRoll;
    private double _carryX;
    private double _carryY;

    private bool _isCalibrating;
    private double _calDurationSeconds = 1.8;
    private double _calElapsedSeconds;
    private double _calSumX;
    private double _calSumY;
    private double _calSumZ;
    private int _calSamples;

    public bool IsCalibrating => _isCalibrating;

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

    public static string NormalizeModeOverride(string? mode)
    {
        return (mode ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "off" => "off",
            "mouse" => "mouse",
            "dsu" => "dsu",
            "both" => "both",
            _ => string.Empty
        };
    }

    public static string NormalizeActivation(string? activation)
    {
        return (activation ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "lt" => "lt",
            "rt" => "rt",
            "lb" => "lb",
            "rb" => "rb",
            "ls" => "ls",
            "rs" => "rs",
            "always" => "always",
            "lt_pause" => "lt_pause",
            _ => "lt"
        };
    }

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
        settings.Activation = NormalizeActivation(settings.Activation);
        settings.HorizontalAxis = NormalizeHorizontalAxis(settings.HorizontalAxis);
        settings.SensitivityX = SanitizeClamped(settings.SensitivityX, 1.0, 0.1, 5.0);
        settings.SensitivityY = SanitizeClamped(settings.SensitivityY, 1.0, 0.1, 5.0);
        settings.DeadzoneDegPerSec = SanitizeClamped(settings.DeadzoneDegPerSec, 0.8, 0.0, 5.0);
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
            Activation = global.Activation,
            HorizontalAxis = global.HorizontalAxis,
            SensitivityX = global.SensitivityX,
            SensitivityY = global.SensitivityY,
            DeadzoneDegPerSec = global.DeadzoneDegPerSec,
            Smoothing = global.Smoothing,
            InvertX = global.InvertX,
            InvertY = global.InvertY,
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
                resolved.Mode = modeOverride;
            }

            double scale = (!double.IsFinite(activeProfile.GyroSensitivityScale) || activeProfile.GyroSensitivityScale <= 0.0)
                ? 1.0
                : Math.Clamp(activeProfile.GyroSensitivityScale, 0.3, 2.5);
            resolved.SensitivityX = Math.Clamp(resolved.SensitivityX * scale, 0.1, 5.0);
            resolved.SensitivityY = Math.Clamp(resolved.SensitivityY * scale, 0.1, 5.0);
        }

        return resolved;
    }

    public static bool EvaluateActivation(
        string? activation,
        ushort buttonsMask,
        byte leftTrigger,
        byte rightTrigger,
        byte triggerThreshold = 40)
    {
        return NormalizeActivation(activation) switch
        {
            "always" => true,
            "lt" => leftTrigger > triggerThreshold,
            "rt" => rightTrigger > triggerThreshold,
            "lb" => (buttonsMask & XInputLeftShoulder) != 0,
            "rb" => (buttonsMask & XInputRightShoulder) != 0,
            "ls" => (buttonsMask & XInputLeftThumb) != 0,
            "rs" => (buttonsMask & XInputRightThumb) != 0,
            "lt_pause" => leftTrigger <= triggerThreshold,
            _ => leftTrigger > triggerThreshold
        };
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

        double pitch = safeX - settings.BiasX;
        double yaw = -(safeY - settings.BiasY);
        double roll = -(safeZ - settings.BiasZ);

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

        double sensX = Math.Clamp(settings.SensitivityX, 0.1, 5.0);
        double sensY = Math.Clamp(settings.SensitivityY, 0.1, 5.0);

        _carryX += horizDegPerSec * dt * BasePixelsPerDegree * sensX;
        _carryY += vertDegPerSec * dt * BasePixelsPerDegree * sensY;

        int dx = (int)Math.Truncate(_carryX);
        int dy = (int)Math.Truncate(_carryY);
        _carryX -= dx;
        _carryY -= dy;

        return new GyroMouseOutput(dx, dy, _filteredYaw, _filteredPitch, _filteredRoll);
    }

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

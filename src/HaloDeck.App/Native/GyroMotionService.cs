using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using HaloDeck.Core.Models;
using HaloDeck.Core.Services;
using Microsoft.Win32;

namespace HaloDeck.App.Native;

public readonly record struct GyroCalibrationResult(
    double BiasX,
    double BiasY,
    double BiasZ,
    int SampleCount);

public sealed class GyroStatusSnapshot
{
    public bool SensorAvailable { get; set; }
    public string SensorName { get; set; } = string.Empty;
    public int SampleRateHz { get; set; }
    public string EffectiveMode { get; set; } = "off";
    public string AimOutputTarget { get; set; } = "mouse";
    public bool MouseEnabled { get; set; }
    public bool StickEnabled { get; set; }
    public bool DsuEnabled { get; set; }
    public bool ToggleLatched { get; set; }
    public bool HasGameProfileOverride { get; set; }
    public bool IsCalibrating { get; set; }
    public double CalibrationProgress { get; set; }
    public bool DsuListening { get; set; }
    public int DsuPort { get; set; } = 26760;
    public int DsuClientCount { get; set; }
    public string DsuError { get; set; } = string.Empty;
    public bool ViGEmInstalled { get; set; }
    public bool ViGEmConnected { get; set; }
    public int? ViGEmUserIndex { get; set; }
    public string ViGEmError { get; set; } = string.Empty;
    public bool HidHideInstalled { get; set; }
}

public sealed class GyroLiveReadingSnapshot
{
    public bool SensorAvailable { get; set; }
    public string SensorName { get; set; } = string.Empty;
    public int SampleRateHz { get; set; }
    public string EffectiveMode { get; set; } = "off";
    public string AimOutputTarget { get; set; } = "mouse";
    public bool MouseEnabled { get; set; }
    public bool StickEnabled { get; set; }
    public bool DsuEnabled { get; set; }
    public bool ToggleLatched { get; set; }
    public bool HasGameProfileOverride { get; set; }
    public bool IsCalibrating { get; set; }
    public double CalibrationProgress { get; set; }
    public bool DsuListening { get; set; }
    public int DsuPort { get; set; } = 26760;
    public int DsuClientCount { get; set; }
    public string DsuError { get; set; } = string.Empty;
    public bool ViGEmInstalled { get; set; }
    public bool ViGEmConnected { get; set; }
    public int? ViGEmUserIndex { get; set; }
    public string ViGEmError { get; set; } = string.Empty;
    public bool HidHideInstalled { get; set; }
    public double YawDegPerSec { get; set; }
    public double PitchDegPerSec { get; set; }
    public double RollDegPerSec { get; set; }
    public double AccelX { get; set; }
    public double AccelY { get; set; }
    public double AccelZ { get; set; }
    public short StickX { get; set; }
    public short StickY { get; set; }
    public bool MouseOutputActive { get; set; }
    public bool ActivationHeld { get; set; }
    public bool PausedByUiFocus { get; set; }
}

/// <summary>
/// Zero-driver built-in IMU gyroscope service backed by Windows COM ISensorManager (BMI160 / BMI260).
/// Drives sub-pixel relative mouse aiming via Win32 SendInput and streams Cemuhook DSU UDP packets.
/// </summary>
public sealed class GyroMotionService : IDisposable
{
    private readonly InputHubService _inputHub;
    private readonly bool _enableHardware;
    private readonly GyroSignalProcessor _processor = new();
    private readonly object _configLock = new();
    private readonly object _liveLock = new();
    private readonly AutoResetEvent _wakeEvent = new(false);
    private readonly CancellationTokenSource _cts = new();
    private readonly uint _dsuServerId = (uint)(Random.Shared.Next(1, int.MaxValue));

    private GyroSettings _effectiveSettings = new();
    private bool _hasGameProfileOverride;
    private volatile bool _disposed;
    private volatile bool _reacquireRequested;
    private volatile bool _sensorAvailable;
    private string _sensorName = string.Empty;
    private int _sampleRateHz;
    private DateTime _livePreviewUntilUtc = DateTime.MinValue;

    private double _lastYawDegPerSec;
    private double _lastPitchDegPerSec;
    private double _lastRollDegPerSec;
    private double _lastAccelX;
    private double _lastAccelY;
    private double _lastAccelZ = -1.0;
    private short _lastStickX;
    private short _lastStickY;
    private bool _lastMouseOutputActive;
    private bool _lastActivationHeld;
    private bool _lastPausedByUiFocus;

    // Virtual Xbox 360 gamepad (ViGEmBus) for Gyro -> Left/Right Stick emulation
    private readonly ViGEmVirtualGamepad _virtualGamepad = new();
    private volatile bool _vigemInstalled;
    private volatile bool _hidHideInstalled;
    private long _lastVigemDriverProbeTick;
    private long _lastVigemConnectAttemptTick;
    private string _vigemError = string.Empty;
    private bool _stickOverlaySentNonZero;

    private TaskCompletionSource<GyroCalibrationResult>? _calTcs;
    private Thread? _workerThread;
    private int _workerStarted;

    // DSU UDP server state
    private readonly object _dsuLock = new();
    private UdpClient? _dsuUdp;
    private CancellationTokenSource? _dsuReceiveCts;
    private int _dsuBoundPort;
    private string _dsuError = string.Empty;
    private uint _dsuPacketNumber;
    private readonly ConcurrentDictionary<IPEndPoint, DateTime> _dsuSubscribers = new();
    private readonly byte[] _dsuSendBuffer = new byte[DsuProtocolCodec.ControllerDataPacketLength];

    public GyroMotionService(InputHubService inputHub, bool enableHardware = true)
    {
        _inputHub = inputHub;
        _enableHardware = enableHardware;
        GyroSignalProcessor.NormalizeSettings(_effectiveSettings);

        if (_enableHardware)
        {
            RefreshVirtualGamepadDriverStatus();
            SystemEvents.PowerModeChanged += OnPowerModeChanged;
        }
    }

    public void RefreshVirtualGamepadDriverStatus()
    {
        if (!_enableHardware) return;
        _lastVigemDriverProbeTick = Environment.TickCount64;
        _vigemInstalled = ViGEmVirtualGamepad.IsDriverInstalled();
        _hidHideInstalled = ViGEmVirtualGamepad.IsHidHideInstalled();
        if (_vigemInstalled)
        {
            _vigemError = string.Empty;
            _lastVigemConnectAttemptTick = 0;
        }
        _wakeEvent.Set();
    }

    public void InitializeProbe()
    {
        if (!_enableHardware || _disposed) return;
        EnsureWorkerStarted();
        _reacquireRequested = true;
        _wakeEvent.Set();
    }

    public void UpdateEffectiveSettings(GyroSettings effectiveSettings, bool hasGameProfileOverride)
    {
        ArgumentNullException.ThrowIfNull(effectiveSettings);

        var copy = new GyroSettings
        {
            Mode = effectiveSettings.Mode,
            AimOutputTarget = effectiveSettings.AimOutputTarget,
            TriggerBehavior = effectiveSettings.TriggerBehavior,
            Activation = effectiveSettings.Activation,
            HorizontalAxis = effectiveSettings.HorizontalAxis,
            SensitivityX = effectiveSettings.SensitivityX,
            SensitivityY = effectiveSettings.SensitivityY,
            DeadzoneDegPerSec = effectiveSettings.DeadzoneDegPerSec,
            StickAntiDeadzone = effectiveSettings.StickAntiDeadzone,
            StickPassthrough = effectiveSettings.StickPassthrough,
            Smoothing = effectiveSettings.Smoothing,
            InvertX = effectiveSettings.InvertX,
            InvertY = effectiveSettings.InvertY,
            SwapXY = effectiveSettings.SwapXY,
            DsuPort = effectiveSettings.DsuPort,
            BiasX = effectiveSettings.BiasX,
            BiasY = effectiveSettings.BiasY,
            BiasZ = effectiveSettings.BiasZ
        };
        GyroSignalProcessor.NormalizeSettings(copy);

        bool resetFilter;
        bool resetTrigger;
        lock (_configLock)
        {
            resetFilter = !string.Equals(_effectiveSettings.Mode, copy.Mode, StringComparison.Ordinal) ||
                          !string.Equals(_effectiveSettings.AimOutputTarget, copy.AimOutputTarget, StringComparison.Ordinal);
            resetTrigger = resetFilter ||
                           !string.Equals(_effectiveSettings.Activation, copy.Activation, StringComparison.Ordinal) ||
                           !string.Equals(_effectiveSettings.TriggerBehavior, copy.TriggerBehavior, StringComparison.Ordinal);
            _effectiveSettings = copy;
            _hasGameProfileOverride = hasGameProfileOverride;
        }

        if (resetFilter)
        {
            _processor.ResetFilterState();
        }
        if (resetTrigger)
        {
            _processor.ResetTriggerState();
        }

        if (!copy.StickEnabled)
        {
            _virtualGamepad.Disconnect();
            _stickOverlaySentNonZero = false;
            _vigemError = string.Empty;
        }
        else if (_enableHardware)
        {
            _vigemInstalled = ViGEmVirtualGamepad.IsDriverInstalled();
            _hidHideInstalled = ViGEmVirtualGamepad.IsHidHideInstalled();
            _lastVigemConnectAttemptTick = 0;
        }

        if (_enableHardware && !_disposed)
        {
            EnsureWorkerStarted();
            SyncDsuServerState(copy.Mode, copy.DsuPort);
            _wakeEvent.Set();
        }
        else
        {
            SyncDsuServerState(copy.Mode, copy.DsuPort);
        }
    }

    public async Task<GyroCalibrationResult> CalibrateAsync(CancellationToken ct = default)
    {
        if (_disposed) throw new ObjectDisposedException(nameof(GyroMotionService));
        if (!_enableHardware) throw new InvalidOperationException("当前验证模式未启用真实陀螺仪硬件。");

        EnsureWorkerStarted();
        if (!_sensorAvailable)
        {
            _reacquireRequested = true;
            _wakeEvent.Set();
            await Task.Delay(250, ct).ConfigureAwait(false);
        }

        if (!_sensorAvailable)
        {
            throw new InvalidOperationException("未检测到内置陀螺仪传感器 (BMI160 / BMI260)。");
        }

        TaskCompletionSource<GyroCalibrationResult> tcs;
        lock (_configLock)
        {
            _calTcs?.TrySetCanceled();
            tcs = new TaskCompletionSource<GyroCalibrationResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            _calTcs = tcs;
            _processor.StartCalibration(1.8);
        }

        _wakeEvent.Set();

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(6));
        using var reg = timeoutCts.Token.Register(() =>
        {
            lock (_configLock)
            {
                if (ReferenceEquals(_calTcs, tcs))
                {
                    _processor.CancelCalibration();
                    _calTcs = null;
                }
            }
            tcs.TrySetException(new TimeoutException("陀螺仪静止校准超时，请确保设备平放后重试。"));
        });

        return await tcs.Task.ConfigureAwait(false);
    }

    public GyroStatusSnapshot GetStatus()
    {
        GyroSettings cfg;
        bool hasOverride;
        lock (_configLock)
        {
            cfg = _effectiveSettings;
            hasOverride = _hasGameProfileOverride;
        }

        PruneExpiredDsuSubscribers();
        bool dsuListening;
        int dsuPort;
        string dsuError;
        lock (_dsuLock)
        {
            dsuListening = _dsuUdp is not null;
            dsuPort = dsuListening ? _dsuBoundPort : cfg.DsuPort;
            dsuError = _dsuError;
        }

        if (_enableHardware && Environment.TickCount64 - _lastVigemDriverProbeTick >= 5000 && !_virtualGamepad.IsConnected)
        {
            _lastVigemDriverProbeTick = Environment.TickCount64;
            _vigemInstalled = ViGEmVirtualGamepad.IsDriverInstalled();
            _hidHideInstalled = ViGEmVirtualGamepad.IsHidHideInstalled();
        }

        return new GyroStatusSnapshot
        {
            SensorAvailable = _sensorAvailable,
            SensorName = _sensorName,
            SampleRateHz = _sampleRateHz,
            EffectiveMode = cfg.Mode,
            AimOutputTarget = cfg.AimOutputTarget,
            MouseEnabled = cfg.MouseEnabled,
            StickEnabled = cfg.StickEnabled,
            DsuEnabled = cfg.DsuEnabled,
            ToggleLatched = _processor.IsToggleLatched,
            HasGameProfileOverride = hasOverride,
            IsCalibrating = _processor.IsCalibrating,
            CalibrationProgress = Math.Round(_processor.CalibrationProgress, 2),
            DsuListening = dsuListening,
            DsuPort = dsuPort,
            DsuClientCount = _dsuSubscribers.Count,
            DsuError = dsuError,
            ViGEmInstalled = _vigemInstalled,
            ViGEmConnected = _virtualGamepad.IsConnected,
            ViGEmUserIndex = _virtualGamepad.AssignedUserIndex,
            ViGEmError = string.IsNullOrEmpty(_vigemError) ? _virtualGamepad.LastError : _vigemError,
            HidHideInstalled = _hidHideInstalled
        };
    }

    public GyroLiveReadingSnapshot GetLiveReading()
    {
        _livePreviewUntilUtc = DateTime.UtcNow.AddSeconds(3.0);
        if (_enableHardware && !_disposed)
        {
            EnsureWorkerStarted();
            _wakeEvent.Set();
        }

        var st = GetStatus();
        lock (_liveLock)
        {
            return new GyroLiveReadingSnapshot
            {
                SensorAvailable = st.SensorAvailable,
                SensorName = st.SensorName,
                SampleRateHz = st.SampleRateHz,
                EffectiveMode = st.EffectiveMode,
                AimOutputTarget = st.AimOutputTarget,
                MouseEnabled = st.MouseEnabled,
                StickEnabled = st.StickEnabled,
                DsuEnabled = st.DsuEnabled,
                ToggleLatched = st.ToggleLatched,
                HasGameProfileOverride = st.HasGameProfileOverride,
                IsCalibrating = st.IsCalibrating,
                CalibrationProgress = st.CalibrationProgress,
                DsuListening = st.DsuListening,
                DsuPort = st.DsuPort,
                DsuClientCount = st.DsuClientCount,
                DsuError = st.DsuError,
                ViGEmInstalled = st.ViGEmInstalled,
                ViGEmConnected = st.ViGEmConnected,
                ViGEmUserIndex = st.ViGEmUserIndex,
                ViGEmError = st.ViGEmError,
                HidHideInstalled = st.HidHideInstalled,
                YawDegPerSec = Math.Round(_lastYawDegPerSec, 2),
                PitchDegPerSec = Math.Round(_lastPitchDegPerSec, 2),
                RollDegPerSec = Math.Round(_lastRollDegPerSec, 2),
                AccelX = Math.Round(_lastAccelX, 3),
                AccelY = Math.Round(_lastAccelY, 3),
                AccelZ = Math.Round(_lastAccelZ, 3),
                StickX = _lastStickX,
                StickY = _lastStickY,
                MouseOutputActive = _lastMouseOutputActive,
                ActivationHeld = _lastActivationHeld,
                PausedByUiFocus = _lastPausedByUiFocus
            };
        }
    }

    private void EnsureWorkerStarted()
    {
        if (_disposed || !_enableHardware) return;
        if (Interlocked.CompareExchange(ref _workerStarted, 1, 0) != 0) return;

        _workerThread = new Thread(WorkerLoop)
        {
            Name = "HaloDeck.GyroImuWorker",
            IsBackground = true,
            Priority = ThreadPriority.AboveNormal
        };
        _workerThread.SetApartmentState(ApartmentState.MTA);
        _workerThread.Start();
    }

    private void OnPowerModeChanged(object? sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume && !_disposed)
        {
            _reacquireRequested = true;
            _processor.ResetFilterState();
            _wakeEvent.Set();
        }
    }

    private void WorkerLoop()
    {
        SensorRuntime? runtime = null;
        bool initialProbed = false;
        long lastTickStamp = Stopwatch.GetTimestamp();
        long rateWindowStart = lastTickStamp;
        int rateWindowFrames = 0;
        int consecutiveFailures = 0;

        try
        {
            while (!_cts.IsCancellationRequested)
            {
                try
                {
                if (!initialProbed || _reacquireRequested)
                {
                    _reacquireRequested = false;
                    initialProbed = true;
                    runtime?.Dispose();
                    runtime = TryAcquireSensorRuntime();
                    _sensorAvailable = runtime?.GyroSensor is not null;
                    _sensorName = runtime?.GyroName ?? string.Empty;
                    consecutiveFailures = 0;
                }

                GyroSettings cfg;
                lock (_configLock)
                {
                    cfg = _effectiveSettings;
                }

                bool needStream = !_disposed &&
                                  runtime?.GyroSensor is not null &&
                                  (cfg.Mode != "off" ||
                                   _processor.IsCalibrating ||
                                   DateTime.UtcNow <= _livePreviewUntilUtc);

                if (!needStream)
                {
                    if (runtime is not null && runtime.IsStreaming)
                    {
                        runtime.StopStreaming();
                    }
                    if (_virtualGamepad.IsConnected)
                    {
                        _virtualGamepad.Disconnect();
                        _stickOverlaySentNonZero = false;
                    }
                    _sampleRateHz = 0;
                    _processor.ResetFilterState();
                    _processor.ResetTriggerState();
                    lock (_liveLock)
                    {
                        _lastYawDegPerSec = 0;
                        _lastPitchDegPerSec = 0;
                        _lastRollDegPerSec = 0;
                        _lastStickX = 0;
                        _lastStickY = 0;
                        _lastMouseOutputActive = false;
                        _lastActivationHeld = false;
                        _lastPausedByUiFocus = false;
                    }
                    rateWindowFrames = 0;
                    _wakeEvent.WaitOne(500);
                    lastTickStamp = Stopwatch.GetTimestamp();
                    rateWindowStart = lastTickStamp;
                    continue;
                }

                if (!runtime!.IsStreaming)
                {
                    runtime.StartStreaming();
                    lastTickStamp = Stopwatch.GetTimestamp();
                    rateWindowStart = lastTickStamp;
                    rateWindowFrames = 0;
                }

                Thread.Sleep(9);
                long nowStamp = Stopwatch.GetTimestamp();
                double dt = (double)(nowStamp - lastTickStamp) / Stopwatch.Frequency;
                lastTickStamp = nowStamp;

                if (!runtime.TryReadMotion(out double gx, out double gy, out double gz, out double ax, out double ay, out double az))
                {
                    consecutiveFailures++;
                    if (consecutiveFailures == 1 || consecutiveFailures % 50 == 0)
                    {
                        Trace.WriteLine($"[Gyro] TryReadMotion returned false (#{consecutiveFailures})");
                    }
                    if (consecutiveFailures >= 300) // ~3s stale/lost stream
                    {
                        _reacquireRequested = true;
                    }
                    continue;
                }
                consecutiveFailures = 0;
                rateWindowFrames++;

                double elapsedRateSec = (double)(nowStamp - rateWindowStart) / Stopwatch.Frequency;
                if (elapsedRateSec >= 1.0)
                {
                    _sampleRateHz = Math.Clamp((int)Math.Round(rateWindowFrames / elapsedRateSec), 1, 500);
                    rateWindowFrames = 0;
                    rateWindowStart = nowStamp;
                }

                if (_processor.IsCalibrating)
                {
                    var cal = _processor.FeedCalibrationSample(gx, gy, gz, dt);
                    double calAdjX = gx - cfg.BiasX;
                    double calAdjY = gy - cfg.BiasY;
                    double calAdjZ = gz - cfg.BiasZ;
                    lock (_liveLock)
                    {
                        _lastYawDegPerSec = cfg.SwapXY ? -calAdjX : -calAdjY;
                        _lastPitchDegPerSec = cfg.SwapXY ? calAdjY : calAdjX;
                        _lastRollDegPerSec = -calAdjZ;
                        _lastAccelX = cfg.SwapXY ? ay : ax;
                        _lastAccelY = cfg.SwapXY ? ax : ay;
                        _lastAccelZ = az;
                        _lastMouseOutputActive = false;
                        _lastActivationHeld = false;
                        _lastPausedByUiFocus = false;
                    }
                    if (cal.Completed)
                    {
                        TaskCompletionSource<GyroCalibrationResult>? tcs;
                        lock (_configLock)
                        {
                            tcs = _calTcs;
                            _calTcs = null;
                        }
                        tcs?.TrySetResult(new GyroCalibrationResult(cal.BiasX, cal.BiasY, cal.BiasZ, cal.SampleCount));
                    }
                    continue;
                }

                var pad = _inputHub.LatestGamepadSnapshot;
                bool rawTriggerPressed = GyroSignalProcessor.EvaluateRawTriggerPressed(
                    cfg.Activation,
                    pad.Buttons,
                    pad.LeftTrigger,
                    pad.RightTrigger,
                    vk => (Win32Interop.GetAsyncKeyState(vk) & 0x8000) != 0);
                bool activationHeld = _processor.EvaluateTriggerOutput(
                    cfg.Activation,
                    cfg.TriggerBehavior,
                    rawTriggerPressed);
                var gate = GyroSignalProcessor.EvaluateMouseOutputGate(
                    cfg.MouseEnabled,
                    activationHeld,
                    _inputHub.IsUiActive,
                    _inputHub.IsRecordingGyroTrigger,
                    cfg.Activation,
                    cfg.TriggerBehavior);
                bool mouseActive = gate.OutputMouse;

                var output = _processor.ProcessSample(gx, gy, gz, dt, cfg, mouseActive && !cfg.StickEnabled);
                GyroStickOutput stickOut = default;

                if (cfg.StickEnabled)
                {
                    if (!_virtualGamepad.IsConnected)
                    {
                        long nowTick = Environment.TickCount64;
                        if (nowTick - _lastVigemConnectAttemptTick >= 3000)
                        {
                            _lastVigemConnectAttemptTick = nowTick;
                            _vigemInstalled = ViGEmVirtualGamepad.IsDriverInstalled();
                            _hidHideInstalled = ViGEmVirtualGamepad.IsHidHideInstalled();
                            if (_vigemInstalled)
                            {
                                _vigemError = _virtualGamepad.TryConnect(out string connectErr)
                                    ? string.Empty
                                    : connectErr;
                            }
                            else
                            {
                                _vigemError = "未检测到 ViGEmBus 虚拟手柄驱动";
                            }
                        }
                    }

                    stickOut = _processor.ComputeStickOutput(cfg, mouseActive);

                    if (_virtualGamepad.IsConnected)
                    {
                        bool isLeftStick = string.Equals(cfg.AimOutputTarget, "left_stick", StringComparison.Ordinal);
                        if (cfg.StickPassthrough)
                        {
                            XInputInterop.TryGetCombinedGamepadState(out var phys, out _);
                            var report = new ViGEmXusbReport
                            {
                                Buttons = phys.wButtons,
                                LeftTrigger = phys.bLeftTrigger,
                                RightTrigger = phys.bRightTrigger,
                                ThumbLX = isLeftStick
                                    ? GyroSignalProcessor.MergeStickAxis(phys.sThumbLX, stickOut.StickX)
                                    : phys.sThumbLX,
                                ThumbLY = isLeftStick
                                    ? GyroSignalProcessor.MergeStickAxis(phys.sThumbLY, stickOut.StickY)
                                    : phys.sThumbLY,
                                ThumbRX = !isLeftStick
                                    ? GyroSignalProcessor.MergeStickAxis(phys.sThumbRX, stickOut.StickX)
                                    : phys.sThumbRX,
                                ThumbRY = !isLeftStick
                                    ? GyroSignalProcessor.MergeStickAxis(phys.sThumbRY, stickOut.StickY)
                                    : phys.sThumbRY
                            };
                            _virtualGamepad.SubmitReport(report);
                            _stickOverlaySentNonZero = true;
                        }
                        else if (mouseActive || _stickOverlaySentNonZero)
                        {
                            var report = new ViGEmXusbReport
                            {
                                ThumbLX = isLeftStick ? stickOut.StickX : (short)0,
                                ThumbLY = isLeftStick ? stickOut.StickY : (short)0,
                                ThumbRX = !isLeftStick ? stickOut.StickX : (short)0,
                                ThumbRY = !isLeftStick ? stickOut.StickY : (short)0
                            };
                            _virtualGamepad.SubmitReport(report);
                            _stickOverlaySentNonZero = stickOut.StickX != 0 || stickOut.StickY != 0;
                        }
                    }
                }
                else
                {
                    if (_virtualGamepad.IsConnected)
                    {
                        _virtualGamepad.Disconnect();
                        _stickOverlaySentNonZero = false;
                    }
                    if (mouseActive && (output.Dx != 0 || output.Dy != 0))
                    {
                        Win32Interop.SendMouseMove(output.Dx, output.Dy);
                    }
                }

                lock (_liveLock)
                {
                    _lastYawDegPerSec = output.FilteredYawDegPerSec;
                    _lastPitchDegPerSec = output.FilteredPitchDegPerSec;
                    _lastRollDegPerSec = output.FilteredRollDegPerSec;
                    _lastAccelX = cfg.SwapXY ? ay : ax;
                    _lastAccelY = cfg.SwapXY ? ax : ay;
                    _lastAccelZ = az;
                    _lastStickX = stickOut.StickX;
                    _lastStickY = stickOut.StickY;
                    _lastMouseOutputActive = mouseActive;
                    _lastActivationHeld = activationHeld;
                    _lastPausedByUiFocus = gate.PausedByUiFocus;
                }

                if (cfg.Mode is "dsu" or "both")
                {
                    ulong tsUs = (ulong)Math.Max(1.0, (double)nowStamp * 1_000_000.0 / Stopwatch.Frequency);
                    double adjX = gx - cfg.BiasX;
                    double adjY = gy - cfg.BiasY;
                    double adjZ = gz - cfg.BiasZ;
                    var motion = new DsuMotionSample(
                        TimestampMicroseconds: tsUs,
                        AccelX: (float)(cfg.SwapXY ? ay : ax),
                        AccelY: (float)(cfg.SwapXY ? ax : ay),
                        AccelZ: (float)az,
                        GyroPitchDegPerSec: (float)(cfg.SwapXY ? adjY : adjX),
                        GyroYawDegPerSec: (float)(cfg.SwapXY ? adjX : adjY),
                        GyroRollDegPerSec: (float)adjZ);
                    var dsuPad = new DsuPadState(
                        pad.Buttons,
                        pad.LeftTrigger,
                        pad.RightTrigger,
                        pad.ThumbLX,
                        pad.ThumbLY,
                        pad.ThumbRX,
                        pad.ThumbRY);
                    BroadcastDsuMotionFrame(motion, dsuPad);
                }
                }
                catch (Exception ex)
                {
                    Trace.WriteLine($"[GyroMotionService] Worker tick error: {ex}");
                    _reacquireRequested = true;
                    Thread.Sleep(50);
                }
            }
        }
        finally
        {
            runtime?.Dispose();
        }
    }

    // ---------------- Cemuhook DSU UDP Server ----------------

    private void SyncDsuServerState(string mode, int requestedPort)
    {
        bool wantDsu = !_disposed && mode is "dsu" or "both";
        int port = Math.Clamp(requestedPort <= 0 ? 26760 : requestedPort, 1024, 65535);

        lock (_dsuLock)
        {
            if (!wantDsu)
            {
                StopDsuLocked();
                _dsuError = string.Empty;
                return;
            }

            if (_dsuUdp is not null && _dsuBoundPort == port)
            {
                return;
            }

            StopDsuLocked();
            try
            {
                var udp = new UdpClient(new IPEndPoint(IPAddress.Loopback, port));
                var cts = new CancellationTokenSource();
                _dsuUdp = udp;
                _dsuReceiveCts = cts;
                _dsuBoundPort = port;
                _dsuError = string.Empty;
                _ = Task.Run(() => DsuReceiveLoopAsync(udp, cts.Token), cts.Token);
            }
            catch (Exception ex)
            {
                _dsuError = $"UDP {port} 监听失败: {ex.Message}";
                _dsuUdp = null;
                _dsuBoundPort = 0;
            }
        }
    }

    private void StopDsuLocked()
    {
        try { _dsuReceiveCts?.Cancel(); } catch { }
        _dsuReceiveCts?.Dispose();
        _dsuReceiveCts = null;
        try { _dsuUdp?.Close(); } catch { }
        _dsuUdp?.Dispose();
        _dsuUdp = null;
        _dsuBoundPort = 0;
        _dsuSubscribers.Clear();
    }

    private async Task DsuReceiveLoopAsync(UdpClient udp, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var res = await udp.ReceiveAsync(ct).ConfigureAwait(false);
                if (!DsuProtocolCodec.TryParseClientPacket(res.Buffer, out var parsed))
                {
                    continue;
                }

                if (parsed.MessageType == DsuProtocolCodec.MsgVersionInfo)
                {
                    var reply = DsuProtocolCodec.BuildVersionResponse(_dsuServerId);
                    await udp.SendAsync(reply, reply.Length, res.RemoteEndPoint).ConfigureAwait(false);
                }
                else if (parsed.MessageType == DsuProtocolCodec.MsgControllerInfo)
                {
                    foreach (byte slot in parsed.RequestedSlots)
                    {
                        var reply = DsuProtocolCodec.BuildControllerInfoResponse(
                            _dsuServerId,
                            slot,
                            connected: slot == 0 && _sensorAvailable);
                        await udp.SendAsync(reply, reply.Length, res.RemoteEndPoint).ConfigureAwait(false);
                    }
                }
                else if (parsed.MessageType == DsuProtocolCodec.MsgControllerData)
                {
                    if (parsed.DataRequestFlags == 0 || (parsed.DataRequestFlags & 0x01) != 0 && parsed.DataRequestSlot == 0)
                    {
                        _dsuSubscribers[res.RemoteEndPoint] = DateTime.UtcNow.AddSeconds(5.0);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch
            {
                // Ignore malformed datagrams or transient socket resets
            }
        }
    }

    private void BroadcastDsuMotionFrame(in DsuMotionSample motion, in DsuPadState pad)
    {
        if (_dsuSubscribers.IsEmpty) return;

        UdpClient? udp;
        lock (_dsuLock)
        {
            udp = _dsuUdp;
        }
        if (udp is null) return;

        DateTime now = DateTime.UtcNow;
        uint pktNum = unchecked(++_dsuPacketNumber);
        DsuProtocolCodec.WriteControllerDataPacket(
            _dsuSendBuffer,
            _dsuServerId,
            slot: 0,
            pktNum,
            motion,
            pad,
            connected: _sensorAvailable);

        foreach (var kv in _dsuSubscribers)
        {
            if (kv.Value < now)
            {
                _dsuSubscribers.TryRemove(kv.Key, out _);
                continue;
            }

            try
            {
                udp.Send(_dsuSendBuffer, DsuProtocolCodec.ControllerDataPacketLength, kv.Key);
            }
            catch (Exception ex)
            {
                Trace.WriteLine($"[Gyro] udp.Send failed: {ex.Message}");
                _dsuSubscribers.TryRemove(kv.Key, out _);
            }
        }
    }

    private void PruneExpiredDsuSubscribers()
    {
        if (_dsuSubscribers.IsEmpty) return;
        DateTime now = DateTime.UtcNow;
        foreach (var kv in _dsuSubscribers)
        {
            if (kv.Value < now)
            {
                _dsuSubscribers.TryRemove(kv.Key, out _);
            }
        }
    }

    // ---------------- Windows COM ISensorManager Interop ----------------

    private static SensorRuntime? TryAcquireSensorRuntime()
    {
        try
        {
            var mgrType = Type.GetTypeFromCLSID(SensorGuids.ClsidSensorManager);
            if (mgrType is null) return null;
            if (Activator.CreateInstance(mgrType) is not ISensorManager mgr) return null;

            ISensor? gyro = FindFirstReadySensor(mgr, SensorGuids.SensorTypeGyrometer3D, out string gyroName);
            ISensor? accel = FindFirstReadySensor(mgr, SensorGuids.SensorTypeAccelerometer3D, out _);

            if (gyro is null)
            {
                Marshal.ReleaseComObject(mgr);
                return null;
            }

            return new SensorRuntime(mgr, gyro, accel, gyroName);
        }
        catch
        {
            return null;
        }
    }

    private static ISensor? FindFirstReadySensor(ISensorManager mgr, Guid typeGuid, out string friendlyName)
    {
        friendlyName = string.Empty;
        if (mgr.GetSensorsByType(ref typeGuid, out var col) != 0 || col is null)
        {
            return null;
        }

        try
        {
            if (col.GetCount(out uint count) != 0 || count == 0)
            {
                return null;
            }

            ISensor? fallback = null;
            string fallbackName = string.Empty;
            for (uint i = 0; i < count; i++)
            {
                if (col.GetAt(i, out var s) != 0 || s is null) continue;
                s.GetFriendlyName(out string? name);
                name ??= "IMU Sensor";
                if (s.GetState(out int state) == 0 && state == 0)
                {
                    friendlyName = name;
                    if (fallback is not null) Marshal.ReleaseComObject(fallback);
                    return s;
                }
                if (fallback is null)
                {
                    fallback = s;
                    fallbackName = name;
                }
                else
                {
                    Marshal.ReleaseComObject(s);
                }
            }

            friendlyName = fallbackName;
            return fallback;
        }
        finally
        {
            Marshal.ReleaseComObject(col);
        }
    }

    private sealed class SensorRuntime : IDisposable
    {
        private readonly ISensorManager _mgr;
        private readonly ISensor _gyro;
        private readonly ISensor? _accel;
        private readonly SensorSink _gyroSink;
        private readonly SensorSink? _accelSink;

        public ISensor GyroSensor => _gyro;
        public string GyroName { get; }
        public bool IsStreaming { get; private set; }

        public SensorRuntime(ISensorManager mgr, ISensor gyro, ISensor? accel, string gyroName)
        {
            _mgr = mgr;
            _gyro = gyro;
            _accel = accel;
            GyroName = string.IsNullOrWhiteSpace(gyroName) ? "BMI160 IMU" : gyroName;
            _gyroSink = new SensorSink(isGyro: true);
            _accelSink = accel is not null ? new SensorSink(isGyro: false) : null;
        }

        public void StartStreaming()
        {
            if (IsStreaming) return;
            TrySetReportInterval(_gyro, 10);
            TrySetEventInterest(_gyro);
            _gyro.SetEventSink(_gyroSink);
            if (_accel is not null && _accelSink is not null)
            {
                TrySetReportInterval(_accel, 10);
                TrySetEventInterest(_accel);
                _accel.SetEventSink(_accelSink);
            }
            _streamStartedStamp = Stopwatch.GetTimestamp();
            IsStreaming = true;
        }

        private long _streamStartedStamp;

        public void StopStreaming()
        {
            if (!IsStreaming) return;
            try { _gyro.SetEventSink(null); } catch { }
            try { _accel?.SetEventSink(null); } catch { }
            _gyroSink.Reset();
            _accelSink?.Reset();
            _streamStartedStamp = 0;
            IsStreaming = false;
        }

        public bool TryReadMotion(
            out double gx,
            out double gy,
            out double gz,
            out double ax,
            out double ay,
            out double az)
        {
            long elapsedSinceStartMs = _streamStartedStamp == 0
                ? 0
                : (Stopwatch.GetTimestamp() - _streamStartedStamp) * 1000L / Stopwatch.Frequency;

            bool hasGyroCb = _gyroSink.TryGetCallbackSample(out gx, out gy, out gz, out long gyroAgeMs);
            var gyroSource = GyroSignalProcessor.SelectSampleSource(hasGyroCb, gyroAgeMs, elapsedSinceStartMs);
            if (gyroSource == SensorSampleSource.WaitForCallback)
            {
                ax = 0; ay = 0; az = -1.0;
                return false;
            }
            if (gyroSource == SensorSampleSource.PollGetData)
            {
                if (!TryReadSensorViaGetData(_gyro, SensorKeys.GyroX, SensorKeys.GyroY, SensorKeys.GyroZ, out gx, out gy, out gz))
                {
                    ax = 0; ay = 0; az = -1.0;
                    return false;
                }
            }

            if (_accel is not null && _accelSink is not null)
            {
                bool hasAccCb = _accelSink.TryGetCallbackSample(out ax, out ay, out az, out long accAgeMs);
                var accSource = GyroSignalProcessor.SelectSampleSource(hasAccCb, accAgeMs, elapsedSinceStartMs);
                if (accSource == SensorSampleSource.PollGetData &&
                    TryReadSensorViaGetData(_accel, SensorKeys.AccelX, SensorKeys.AccelY, SensorKeys.AccelZ, out double px, out double py, out double pz))
                {
                    ax = px;
                    ay = py;
                    az = pz;
                }
                else if (accSource != SensorSampleSource.UseCallbackCache)
                {
                    ax = 0.0;
                    ay = 0.0;
                    az = -1.0;
                }
            }
            else
            {
                ax = 0.0;
                ay = 0.0;
                az = -1.0;
            }

            return double.IsFinite(gx) && double.IsFinite(gy) && double.IsFinite(gz);
        }

        private static bool TryReadSensorViaGetData(
            ISensor sensor,
            PropertyKey keyX,
            PropertyKey keyY,
            PropertyKey keyZ,
            out double x,
            out double y,
            out double z)
        {
            x = double.NaN;
            y = double.NaN;
            z = double.NaN;
            ISensorDataReport? report = null;
            try
            {
                if (sensor.GetData(out report) != 0 || report is null)
                {
                    return false;
                }

                x = ReadDouble(report, keyX);
                y = ReadDouble(report, keyY);
                z = ReadDouble(report, keyZ);
                return double.IsFinite(x) && double.IsFinite(y) && double.IsFinite(z);
            }
            finally
            {
                if (report is not null && Marshal.IsComObject(report))
                {
                    Marshal.ReleaseComObject(report);
                }
            }
        }

        private static void TrySetEventInterest(ISensor sensor)
        {
            nint guidPtr = Marshal.AllocHGlobal(16);
            try
            {
                byte[] bytes = SensorGuids.EventDataUpdated.ToByteArray();
                Marshal.Copy(bytes, 0, guidPtr, 16);
                sensor.SetEventInterest(guidPtr, 1);
            }
            catch
            {
                // Ignore if driver exposes read-only event interest
            }
            finally
            {
                Marshal.FreeHGlobal(guidPtr);
            }
        }

        private static void TrySetReportInterval(ISensor sensor, uint intervalMs)
        {
            try
            {
                var pdvType = Type.GetTypeFromCLSID(SensorGuids.ClsidPortableDeviceValues);
                if (pdvType is null) return;
                if (Activator.CreateInstance(pdvType) is not IPortableDeviceValues pdv) return;
                try
                {
                    var key = SensorKeys.CurrentReportInterval;
                    var pv = new PropVariant { vt = 19 /* VT_UI4 */, uintVal = intervalMs };
                    pdv.SetValue(ref key, ref pv);
                    sensor.SetProperties(pdv, out var results);
                    if (results is not null) Marshal.ReleaseComObject(results);
                }
                finally
                {
                    Marshal.ReleaseComObject(pdv);
                }
            }
            catch
            {
                // Ignore if driver locks interval
            }
        }

        public void Dispose()
        {
            StopStreaming();
            if (_accel is not null && Marshal.IsComObject(_accel)) Marshal.ReleaseComObject(_accel);
            if (Marshal.IsComObject(_gyro)) Marshal.ReleaseComObject(_gyro);
            if (Marshal.IsComObject(_mgr)) Marshal.ReleaseComObject(_mgr);
        }
    }

    [ComVisible(true)]
    [ClassInterface(ClassInterfaceType.None)]
    private sealed class SensorSink : ISensorEvents
    {
        private readonly bool _isGyro;
        private readonly object _lock = new();
        private double _x;
        private double _y;
        private double _z;
        private long _lastStamp;
        private bool _hasCallbackSample;

        public SensorSink(bool isGyro) => _isGyro = isGyro;

        public void Reset()
        {
            lock (_lock)
            {
                _hasCallbackSample = false;
                _x = 0;
                _y = 0;
                _z = 0;
            }
            Interlocked.Exchange(ref _lastStamp, 0);
        }

        public bool TryGetCallbackSample(out double x, out double y, out double z, out long ageMs)
        {
            long s = Interlocked.Read(ref _lastStamp);
            ageMs = s == 0 ? long.MaxValue : (Stopwatch.GetTimestamp() - s) * 1000L / Stopwatch.Frequency;
            lock (_lock)
            {
                x = _x;
                y = _y;
                z = _z;
                return _hasCallbackSample;
            }
        }

        public int OnStateChanged(ISensor pSensor, int state) => 0;
        public int OnEvent(ISensor pSensor, ref Guid eventID, IPortableDeviceValues pEventData) => 0;
        public int OnLeave(ref Guid id) => 0;

        public int OnDataUpdated(ISensor pSensor, ISensorDataReport pNewData)
        {
            if (pNewData is null) return 0;
            double x = ReadDouble(pNewData, _isGyro ? SensorKeys.GyroX : SensorKeys.AccelX);
            double y = ReadDouble(pNewData, _isGyro ? SensorKeys.GyroY : SensorKeys.AccelY);
            double z = ReadDouble(pNewData, _isGyro ? SensorKeys.GyroZ : SensorKeys.AccelZ);
            if (!double.IsFinite(x) || !double.IsFinite(y) || !double.IsFinite(z)) return 0;

            lock (_lock)
            {
                _x = x;
                _y = y;
                _z = z;
                _hasCallbackSample = true;
            }
            Interlocked.Exchange(ref _lastStamp, Stopwatch.GetTimestamp());
            return 0;
        }
    }

    private static double ReadDouble(ISensorDataReport report, PropertyKey key)
    {
        PropVariant pv = default;
        try
        {
            if (report.GetSensorValue(ref key, out pv) != 0) return double.NaN;
            return pv.vt switch
            {
                5 => pv.dblVal, // VT_R8
                4 => pv.fltVal, // VT_R4
                3 => pv.intVal, // VT_I4
                19 => pv.uintVal, // VT_UI4
                _ => double.NaN
            };
        }
        finally
        {
            PropVariantClear(ref pv);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_enableHardware)
        {
            SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        }
        lock (_configLock)
        {
            _processor.CancelCalibration();
            _calTcs?.TrySetCanceled();
            _calTcs = null;
        }
        lock (_dsuLock)
        {
            StopDsuLocked();
        }
        _virtualGamepad.Dispose();
        try { _cts.Cancel(); } catch { }
        _wakeEvent.Set();
        if (_workerThread is not null && _workerThread.IsAlive)
        {
            _workerThread.Join(500);
        }
        _wakeEvent.Dispose();
        _cts.Dispose();
    }

    [DllImport("ole32.dll")]
    private static extern int PropVariantClear(ref PropVariant pvar);

    private static class SensorGuids
    {
        public static readonly Guid ClsidSensorManager = new("77A1C827-FCD2-4689-8915-9D613CC5FA3E");
        public static readonly Guid ClsidPortableDeviceValues = new("0c15d503-d017-47ce-9016-7b3f978721cc");
        public static readonly Guid SensorTypeGyrometer3D = new("09485F5A-759E-42C2-BD4B-A349B75C8643");
        public static readonly Guid SensorTypeAccelerometer3D = new("C2FB0F5F-E2D2-4C78-BCD0-352A9582819D");
        public static readonly Guid EventDataUpdated = new("26D981EA-1E44-4E53-A3E4-66202299C9B6");
    }

    private static class SensorKeys
    {
        private static readonly Guid CommonGuid = new("7F8383EC-D3EC-495C-A8CF-B8BBE85C2920");
        private static readonly Guid MotionGuid = new("3F8A69A2-07C5-4E48-A965-CD797AAB56D5");

        public static readonly PropertyKey CurrentReportInterval = new() { fmtid = CommonGuid, pid = 13 };
        public static readonly PropertyKey AccelX = new() { fmtid = MotionGuid, pid = 2 };
        public static readonly PropertyKey AccelY = new() { fmtid = MotionGuid, pid = 3 };
        public static readonly PropertyKey AccelZ = new() { fmtid = MotionGuid, pid = 4 };
        public static readonly PropertyKey GyroX = new() { fmtid = MotionGuid, pid = 10 };
        public static readonly PropertyKey GyroY = new() { fmtid = MotionGuid, pid = 11 };
        public static readonly PropertyKey GyroZ = new() { fmtid = MotionGuid, pid = 12 };
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PropertyKey
    {
        public Guid fmtid;
        public uint pid;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SystemTime
    {
        public ushort wYear, wMonth, wDayOfWeek, wDay, wHour, wMinute, wSecond, wMilliseconds;
    }

    [StructLayout(LayoutKind.Explicit, Size = 24)]
    private struct PropVariant
    {
        [FieldOffset(0)] public ushort vt;
        [FieldOffset(8)] public int intVal;
        [FieldOffset(8)] public uint uintVal;
        [FieldOffset(8)] public float fltVal;
        [FieldOffset(8)] public double dblVal;
        [FieldOffset(8)] public nint ptrVal;
        [FieldOffset(16)] public nint reserved2;
    }

    [ComImport, Guid("BD77DB67-45A8-42DC-8D00-6DCF15F8377A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISensorManager
    {
        [PreserveSig] int GetSensorsByCategory(ref Guid sensorCategory, out ISensorCollection ppSensorsFound);
        [PreserveSig] int GetSensorsByType(ref Guid sensorType, out ISensorCollection ppSensorsFound);
        [PreserveSig] int GetSensorByID(ref Guid sensorID, out ISensor ppSensor);
        [PreserveSig] int SetEventSink([MarshalAs(UnmanagedType.Interface)] object? pEvents);
        [PreserveSig] int RequestPermissions(nint hParent, ISensorCollection pSensors, [MarshalAs(UnmanagedType.Bool)] bool fModal);
    }

    [ComImport, Guid("23571E11-E545-4DD8-A337-B89BF44B10DF"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISensorCollection
    {
        [PreserveSig] int GetAt(uint ulIndex, out ISensor ppSensor);
        [PreserveSig] int GetCount(out uint pCount);
        [PreserveSig] int Add(ISensor pSensor);
        [PreserveSig] int Remove(ISensor pSensor);
        [PreserveSig] int RemoveByID(ref Guid sensorID);
        [PreserveSig] int Clear();
    }

    [ComImport, Guid("5FA08F80-2657-458E-AF75-46F73FA6AC5C"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISensor
    {
        [PreserveSig] int GetID(out Guid pID);
        [PreserveSig] int GetCategory(out Guid pSensorCategory);
        [PreserveSig] int GetType(out Guid pSensorType);
        [PreserveSig] int GetFriendlyName([MarshalAs(UnmanagedType.BStr)] out string? pFriendlyName);
        [PreserveSig] int GetProperty(ref PropertyKey key, out PropVariant pProperty);
        [PreserveSig] int GetProperties(nint pKeys, out IPortableDeviceValues ppProperties);
        [PreserveSig] int GetSupportedDataFields(out nint ppDataFields);
        [PreserveSig] int SetProperties(IPortableDeviceValues pProperties, out IPortableDeviceValues? ppResults);
        [PreserveSig] int SupportsDataField(ref PropertyKey key, [MarshalAs(UnmanagedType.Bool)] out bool pIsSupported);
        [PreserveSig] int GetState(out int pState);
        [PreserveSig] int GetData(out ISensorDataReport? ppDataReport);
        [PreserveSig] int SupportsEvent(ref Guid eventGuid, [MarshalAs(UnmanagedType.Bool)] out bool pIsSupported);
        [PreserveSig] int GetEventInterest(out nint ppValues, out uint pCount);
        [PreserveSig] int SetEventInterest(nint pValues, uint count);
        [PreserveSig] int SetEventSink(ISensorEvents? pEvents);
    }

    [ComImport, Guid("0AB9DF9B-C4B5-4796-8898-0470706A2E1D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISensorDataReport
    {
        [PreserveSig] int GetTimestamp(out SystemTime pTimeStamp);
        [PreserveSig] int GetSensorValue(ref PropertyKey pKey, out PropVariant pValue);
        [PreserveSig] int GetSensorValues(nint pKeys, out IPortableDeviceValues ppValues);
    }

    [ComImport, Guid("5D8DCC91-4641-47E7-B7C3-B74F48A6C391"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISensorEvents
    {
        [PreserveSig] int OnStateChanged(ISensor pSensor, int state);
        [PreserveSig] int OnDataUpdated(ISensor pSensor, ISensorDataReport pNewData);
        [PreserveSig] int OnEvent(ISensor pSensor, ref Guid eventID, IPortableDeviceValues pEventData);
        [PreserveSig] int OnLeave(ref Guid id);
    }

    [ComImport, Guid("6848f6f2-3155-4f86-b6f5-263eeeab3143"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPortableDeviceValues
    {
        [PreserveSig] int GetCount(out uint pcelt);
        [PreserveSig] int GetAt(uint index, out PropertyKey pKey, out PropVariant pValue);
        [PreserveSig] int SetValue(ref PropertyKey key, ref PropVariant pValue);
        [PreserveSig] int GetValue(ref PropertyKey key, out PropVariant pValue);
    }
}

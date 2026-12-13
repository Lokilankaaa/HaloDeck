using System.Diagnostics;
using System.Management;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using HaloDeck.Core.Injection;
using HaloDeck.Core.Services;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace HaloDeck.App.Native;

public sealed class SystemControlState
{
    public string CpuName { get; set; } = "AMD Ryzen APU";
    public string RamSummary { get; set; } = string.Empty;
    public string GpuName { get; set; } = string.Empty;
    public int CpuUsagePercent { get; set; }
    public double TotalRamGb { get; set; }
    public double UsedRamGb { get; set; }
    public int ScreenWidth { get; set; }
    public int ScreenHeight { get; set; }
    public string PrimaryMonitorName { get; set; } = string.Empty;
    public int MaxMonitorRefreshRateHz { get; set; }
    public int RefreshRateHz { get; set; }
    public int BaseRefreshRateHz { get; set; }
    public bool IsDynamicRefreshRate { get; set; }
    public bool DynamicRefreshSupported { get; set; }
    public int DynamicCeilingHz { get; set; }
    public List<int> SupportedRefreshRates { get; set; } = new();
    public List<string> SupportedResolutions { get; set; } = new();
    public bool BrightnessSupported { get; set; }
    public int BrightnessPercent { get; set; } = 70;
    public int VolumePercent { get; set; } = 50;
    public bool IsMuted { get; set; }
    public string CpuBoostMode { get; set; } = "aggressive"; // "off" | "efficient" | "aggressive"
    public int CpuMaxProcessorStatePercent { get; set; } = 100;
    public bool CpuBoostSuppressedByThrottleCap { get; set; }
    public bool CpuThrottleCapAutoRestored { get; set; }
    public int CpuMaxFreqMhz { get; set; } // 0 = unlimited

    // Battery + Charger Power Flow
    public bool IsAcOnline { get; set; }
    public bool HasBattery { get; set; } = true;
    public bool IsCharging { get; set; }
    public bool IsBatteryDischarging { get; set; }
    public int BatteryPercent { get; set; } = 100;
    public double? BatteryPowerWatts { get; set; }
    public double BatteryDischargeWatts { get; set; }
    public double BatteryRemainingWh { get; set; }
    public double BatteryFullWh { get; set; }
    public double BatteryDesignWh { get; set; }
    public double BatteryHealthPercent { get; set; }
    public int BatteryCycleCount { get; set; }
    public string BatteryChemistry { get; set; } = string.Empty;
    public double VoltageVolts { get; set; }
    public double? EstimatedChargerWatts { get; set; }
    public double SystemDrawWatts { get; set; }
    public int? EstimatedStandbyMinutes { get; set; }
    public bool IsBypassPower { get; set; }
    public string PowerRuntimeMode { get; set; } = "battery";
    public int BatteryEtaMinutes { get; set; }
    public int ChargeEtaMinutes { get; set; }

    // Real-time AMD ADL2 GPU/APU Telemetry + 60s Sparkline Arrays
    public bool AdlAvailable { get; set; }
    public int ApuPowerWatts { get; set; }
    public int GpuUsagePercent { get; set; }
    public int GfxClockMhz { get; set; }
    public int MemClockMhz { get; set; }
    public int CpuClockMhz { get; set; }
    public int GpuTempC { get; set; }
    public int GpuSocTempC { get; set; }
    public int CpuTempC { get; set; }
    public int VramUsedMb { get; set; }
    public int VramTotalMb { get; set; }
    public int SharedVramUsedMb { get; set; }
    public int SharedVramTotalMb { get; set; }
    public int CurrentFps { get; set; }
    public double FrameTimeMs { get; set; }
    public int[] ApuWattsHistory { get; set; } = Array.Empty<int>();
    public int[] GpuUsageHistory { get; set; } = Array.Empty<int>();
    public int[] CpuUsageHistory { get; set; } = Array.Empty<int>();
    public int[] TempHistory { get; set; } = Array.Empty<int>();
    public int[] FpsHistory { get; set; } = Array.Empty<int>();
    public bool GpdXboxKeyboardAvailable { get; set; }

    // Steady & Eco Mode + CPU Topology Status
    public string CpuTopologyKind { get; set; } = nameof(HaloDeck.Core.Services.CpuTopologyKind.SingleCcdHomogeneous);
    public string CpuTopologyBadge { get; set; } = string.Empty;
    public string CpuTopologyHint { get; set; } = string.Empty;
    public bool SteadyEcoActive { get; set; }
    public int IsolatedProcessCount { get; set; }
    public bool WifiRadioSupported { get; set; }
    public bool WifiRadioOff { get; set; }
    public bool RtssInstalled { get; set; }
    public bool RtssRunning { get; set; }
    public int RtssFpsLimit { get; set; }
    public string ActiveOverlayBackend { get; set; } = "native";

    // PawnIO Hardware Daemon Status (Strix Halo TDP + GPD Dual-Fan EC)
    public HardwareDaemonStatus HardwareService { get; set; } = new();
}

/// <summary>
/// Provides native Windows / WMI / CoreAudio / PowrProf / AMD ADL2 / PawnIO service controls
/// for Strix Halo handhelds (display Hz/res, brightness, volume, CPU boost &amp; max MHz,
/// power flow, APU/GPU telemetry, TDP &amp; EC dual fan).
/// </summary>
public sealed class SystemControlService : IDisposable
{
    private const int EnumCurrentSettings = -1;
    private const int DispChangeSuccessful = 0;
    private const uint CdsUpdateRegistry = 0x00000001;
    private const uint DmBitsPerPel = 0x00040000;
    private const uint DmPelsWidth = 0x00080000;
    private const uint DmPelsHeight = 0x00100000;
    private const uint DmDisplayFrequency = 0x00400000;
    private const uint DmDisplayFixedOutput = 0x20000000;

    private const uint QdcOnlyActivePaths = 0x00000002u;
    private const uint QdcVirtualRefreshRateAware = 0x00000040u;
    private const uint SdcUseSuppliedDisplayConfig = 0x00000020u;
    private const uint SdcApply = 0x00000080u;
    private const uint SdcSaveToDatabase = 0x00000200u;
    private const uint SdcAllowChanges = 0x00000400u;
    private const uint SdcVirtualRefreshRateAware = 0x00020000u;
    private const uint DisplayConfigPathActive = DisplayRefreshModeResolver.PathActive;
    private const uint DisplayConfigPathBoostRefreshRate = DisplayRefreshModeResolver.PathBoostRefreshRate;
    private const uint DisplayConfigModeInfoTypeSource = 1u;
    private const uint DisplayConfigModeInfoTypeTarget = 2u;
    private const uint DisplayConfigPathModeIdxInvalid = 0xFFFFFFFFu;
    private const uint DisplayConfigScalingPreferred = 128u;

    private static readonly Guid SubProcessor = CpuBoostPowerPolicy.SubProcessor;
    private static readonly Guid PerfBoostMode = CpuBoostPowerPolicy.PerfBoostMode;
    private static readonly Guid PerfBoostMode1 = CpuBoostPowerPolicy.PerfBoostMode1;
    private static readonly Guid ProcThrottleMax = CpuBoostPowerPolicy.ProcThrottleMax;
    private static readonly Guid ProcThrottleMax1 = CpuBoostPowerPolicy.ProcThrottleMax1;
    private static readonly Guid ProcFreqMax = new("75b0ae3f-bce0-45a7-8c89-c9611c25e100");
    private static readonly Guid ProcFreqMax1 = new("75b0ae3f-bce0-45a7-8c89-c9611c25e101");
    private static readonly Guid SubButtons = new("4f971e89-eebd-4455-a8de-9e59040e7347");
    private static readonly Guid PowerButtonActionGuid = new("7648efa3-dd9c-4e3e-b566-50f929386280");
    private static readonly Guid SubSleep = new("238c9fa8-0aad-41ed-83f4-97be242c8f20");
    private static readonly Guid StandbyConnectivityGuid = new("f15576e8-98b7-4186-b944-eafa664402d9");

    private static readonly (int Width, int Height)[] StandardResolutions =
    {
        (3840, 2160),
        (3440, 1440),
        (2560, 1600),
        (2560, 1440),
        (1920, 1200),
        (1920, 1080),
        (1600, 900),
        (1280, 720)
    };

    private readonly string _cpuName;
    private readonly string _ramSummary;
    private readonly string _dmiManufacturer;
    private readonly string _dmiProductName;
    private readonly string _dmiBaseboardProduct;
    private readonly GpuAdapterProfile? _primaryGpu;
    private readonly PowerPeripheralOptimizer? _powerOptimizer;
    private readonly AmdGpuTelemetryService _telemetry = new();
    private readonly HardwareServiceClient _hwClient = new();
    private readonly object _cpuLock = new();
    private readonly object _audioLock = new();
    private readonly object _wmiCacheLock = new();

    private bool _hasPrevCpuTimes;
    private ulong _prevIdle;
    private ulong _prevKernel;
    private ulong _prevUser;
    private int _lastCpuPercent;

    private DateTime _wmiCachedAtUtc = DateTime.MinValue;
    private DateTime _batteryCachedAtUtc = DateTime.MinValue;
    private DateTime _fullCapCachedAtUtc = DateTime.MinValue;
    private bool _cachedBrightnessSupported;
    private bool _brightnessProbedUnsupported;
    private int _cachedBrightnessPercent = 70;
    private int _cachedThermalZoneTempC;
    private bool _skipThermalZoneWmi;
    private PerformanceCounter? _cpuBaseFreqCounter;
    private PerformanceCounter? _cpuPerfPctCounter;
    private bool _cpuClockCountersFailed;
    private DateTime _lastCpuClockSampleUtc = DateTime.MinValue;
    private int _cachedCpuClockMhz;
    private bool _cachedHasBatteryWmi;
    private bool _cachedIsCharging;
    private bool _cachedIsDischarging;
    private double? _cachedBatteryWatts;
    private double _cachedRemainingMwh;
    private double _cachedRemainingWh;
    private readonly BatteryCapacityTrendTracker _batteryTrendTracker = new();
    private double _cachedFullWh;
    private double _cachedDesignWh;
    private int _cachedCycleCount;
    private string _cachedBatteryChemistry = string.Empty;
    private DateTime _batteryHealthCachedAtUtc = DateTime.MinValue;
    private double _cachedVoltageVolts;
    private double _emaSystemDrawWatts;
    private double _slowApuWatts = -1;

    private readonly object _displayCacheLock = new();
    private DateTime _lastDisplayEnumUtc = DateTime.MinValue;
    private DateTime _lastDisplayCcdUtc = DateTime.MinValue;
    private uint _cachedDisplayWidth;
    private uint _cachedDisplayHeight;
    private uint _cachedDisplayOrient;
    private int _cachedRefreshRateHz;
    private int _cachedBaseRefreshRateHz;
    private bool _cachedIsDynamicRefreshRate;
    private int _cachedDynamicCeilingHz;
    private bool _cachedDynamicSupported;
    private string _cachedPrimaryMonitorName = string.Empty;
    private int _cachedMaxMonitorRefreshRateHz;
    private List<int> _cachedSupportedRates = new();
    private List<string> _cachedSupportedResolutions = new();

    private DateTime _lastAudioQueryUtc = DateTime.MinValue;
    private int _cachedVolPct = 50;
    private bool _cachedIsMuted;

    private DateTime _lastCpuSchemeQueryUtc = DateTime.MinValue;
    private bool _cachedCpuIsAc;
    private string _cachedCpuBoostMode = "aggressive";
    private int _cachedCpuMaxProcessorStatePercent = 100;
    private bool _cachedCpuBoostSuppressedByThrottleCap;
    private int _cachedCpuMaxFreqMhz;

    private readonly object _powerStandbyLock = new();
    private DateTime _lastPowerStandbyQueryUtc = DateTime.MinValue;
    private string _cachedPowerButtonAction = "sleep";
    private bool? _cachedStandbyNetworkEnabled;

    public HardwareServiceClient HardwareClient => _hwClient;
    public string RamSummary => _ramSummary;
    public string DmiManufacturer => _dmiManufacturer;
    public string DmiProductName => _dmiProductName;
    public string DmiBaseboardProduct => _dmiBaseboardProduct;
    public string GpuAdapterName => !string.IsNullOrWhiteSpace(_telemetry.AdapterLabel)
        ? _telemetry.AdapterLabel
        : (_primaryGpu?.Description ?? string.Empty);
    public GpuAdapterProfile? PrimaryGpu => _primaryGpu;

    public bool HasSystemBatteryNow()
    {
        if (!GetSystemPowerStatus(out var sps))
        {
            return true;
        }
        return (sps.BatteryFlag & 128) == 0;
    }

    public (string PowerButtonAction, bool? StandbyNetworkEnabled) GetPowerStandbyQuickSettings(bool forceRefresh = false)
    {
        lock (_powerStandbyLock)
        {
            if (!forceRefresh && (DateTime.UtcNow - _lastPowerStandbyQueryUtc) < TimeSpan.FromSeconds(5))
            {
                return (_cachedPowerButtonAction, _cachedStandbyNetworkEnabled);
            }
        }

        string powerButton = "sleep";
        bool? standbyNet = null;
        try
        {
            Guid scheme = GetActivePowerSchemeGuid();
            var subBtn = SubButtons;
            var btnSetting = PowerButtonActionGuid;
            if (PowerReadDCValueIndex(0, ref scheme, ref subBtn, ref btnSetting, out uint btnIdx) != 0)
            {
                _ = PowerReadACValueIndex(0, ref scheme, ref subBtn, ref btnSetting, out btnIdx);
            }
            powerButton = btnIdx switch
            {
                0 => "nothing",
                1 => "sleep",
                2 => "hibernate",
                3 => "shutdown",
                _ => "sleep"
            };

            var subSlp = SubSleep;
            var connSetting = StandbyConnectivityGuid;
            if (PowerReadDCValueIndex(0, ref scheme, ref subSlp, ref connSetting, out uint connIdx) == 0 ||
                PowerReadACValueIndex(0, ref scheme, ref subSlp, ref connSetting, out connIdx) == 0)
            {
                standbyNet = connIdx != 0;
            }
        }
        catch { }

        lock (_powerStandbyLock)
        {
            _cachedPowerButtonAction = powerButton;
            _cachedStandbyNetworkEnabled = standbyNet;
            _lastPowerStandbyQueryUtc = DateTime.UtcNow;
        }

        return (powerButton, standbyNet);
    }

    public string SetPowerButtonHibernate(bool hibernate)
    {
        Guid scheme = GetActivePowerSchemeGuid();
        var subBtn = SubButtons;
        var btnSetting = PowerButtonActionGuid;
        uint val = hibernate ? 2u : 1u; // 2 = Hibernate, 1 = Sleep

        uint rcAc = PowerWriteACValueIndex(0, ref scheme, ref subBtn, ref btnSetting, val);
        uint rcDc = PowerWriteDCValueIndex(0, ref scheme, ref subBtn, ref btnSetting, val);
        uint rcAct = PowerSetActiveScheme(0, ref scheme);

        if (rcAc == 5 || rcDc == 5 || rcAct == 5)
        {
            throw new InvalidOperationException("修改系统电源键行为需要管理员权限，请先在「设置 → 系统权限」开启以管理员身份重启。");
        }
        if (rcAc != 0 && rcDc != 0)
        {
            throw new InvalidOperationException($"修改电源键行为失败（错误码 AC={rcAc}, DC={rcDc}）。");
        }

        lock (_powerStandbyLock)
        {
            _cachedPowerButtonAction = hibernate ? "hibernate" : "sleep";
            _lastPowerStandbyQueryUtc = DateTime.MinValue;
        }

        return hibernate
            ? "已将「按电源键」设为深度休眠 (Hibernate) —— 彻底断电防包内闷烧、风扇零乱转！"
            : "已将「按电源键」恢复为标准睡眠 (Sleep)。";
    }

    public string SetStandbyNetworkEnabled(bool enabled)
    {
        Guid scheme = GetActivePowerSchemeGuid();
        var subSlp = SubSleep;
        var connSetting = StandbyConnectivityGuid;
        uint val = enabled ? 1u : 0u; // 0 = Disabled, 1 = Enabled

        uint rcAc = PowerWriteACValueIndex(0, ref scheme, ref subSlp, ref connSetting, val);
        uint rcDc = PowerWriteDCValueIndex(0, ref scheme, ref subSlp, ref connSetting, val);
        uint rcAct = PowerSetActiveScheme(0, ref scheme);

        if (rcAc == 5 || rcDc == 5 || rcAct == 5)
        {
            throw new InvalidOperationException("修改待机联网策略需要管理员权限，请先以管理员身份运行 HaloDeck。");
        }
        if (rcAc != 0 && rcDc != 0)
        {
            throw new InvalidOperationException($"修改待机联网策略失败（错误码 AC={rcAc}, DC={rcDc}）。");
        }

        lock (_powerStandbyLock)
        {
            _cachedStandbyNetworkEnabled = enabled;
            _lastPowerStandbyQueryUtc = DateTime.MinValue;
        }

        return enabled
            ? "已开启现代待机联网（Windows 更新与消息可在待机时唤醒）。"
            : "已关闭现代待机联网 —— 显著降低睡眠掉电与无故唤醒风险。";
    }

    public SystemControlService(PowerPeripheralOptimizer? powerOptimizer = null)
    {
        _powerOptimizer = powerOptimizer;
        _cpuName = ReadCpuNameFromRegistry();
        _ramSummary = ReadPhysicalRamSummary();
        (_dmiManufacturer, _dmiProductName, _dmiBaseboardProduct) = ReadDmiIdentityFromRegistry();
        _primaryGpu = DxgiVramDetector.TryDetectPrimaryGpu();
        SystemEvents.DisplaySettingsChanged += OnSystemDisplaySettingsChanged;
        // Seed initial GetSystemTimes baseline so the next GetState call yields a valid delta
        SampleCpuUsagePercent();
    }

    private void OnSystemDisplaySettingsChanged(object? sender, EventArgs e)
    {
        InvalidateDisplayCache();
    }

    public SystemControlState GetState(
        bool includeHardwareRefresh = false,
        int targetPid = 0,
        bool uiVisible = true,
        bool osdVisible = false)
    {
        var topo = CpuTopologyInspector.GetCurrent();
        var state = new SystemControlState
        {
            CpuName = _cpuName,
            RamSummary = _ramSummary,
            CpuUsagePercent = SampleCpuUsagePercent(),
            GpdXboxKeyboardAvailable = HandheldToolboxService.IsGpdXboxKeyboardAvailable,
            CpuTopologyKind = topo.Kind.ToString(),
            CpuTopologyBadge = topo.SummaryBadge,
            CpuTopologyHint = topo.StrategyHint
        };

        PopulateMemoryStats(state);
        PopulateDisplayInfo(state, uiVisible);
        PopulatePowerStatus(state);

        var hw = _hwClient.GetStatus(includeHardwareRefresh, targetPid);
        state.HardwareService = hw;

        var amd = _telemetry.Sample();
        _telemetry.RecordHistoryPoint(amd, state.CpuUsagePercent, hw.CurrentFps);
        _skipThermalZoneWmi = hw.CpuTempC > 0 || amd.CpuTempDirect;

        PopulateWmiCachedInfo(state, uiVisible, osdVisible);
        PopulateAudioInfo(state, uiVisible);
        state.CpuBoostMode = ReadCpuBoostMode(state.IsAcOnline);
        state.CpuMaxProcessorStatePercent = _cachedCpuMaxProcessorStatePercent;
        state.CpuBoostSuppressedByThrottleCap = _cachedCpuBoostSuppressedByThrottleCap;
        state.CpuMaxFreqMhz = ReadCpuMaxFreqMhz(state.IsAcOnline);

        state.AdlAvailable = amd.Available;
        state.GpuName = !string.IsNullOrWhiteSpace(amd.AdapterLabel)
            ? amd.AdapterLabel
            : (_primaryGpu?.Description ?? string.Empty);
        state.ApuPowerWatts = amd.ApuPowerWatts;
        state.GpuUsagePercent = amd.GpuUsagePercent;
        state.GfxClockMhz = amd.GfxClockMhz;
        state.MemClockMhz = amd.MemClockMhz;
        state.CpuClockMhz = amd.CpuClockMhz > 0 ? amd.CpuClockMhz : SampleCpuClockMhz();
        state.GpuTempC = amd.GpuTempC;
        state.GpuSocTempC = amd.SocTempC;
        // Independent CPU Tctl temperature priority: SMU 0x59800 -> ADL2 CPU sensor -> ACPI ThermalZone -> SoC fallback
        state.CpuTempC = hw.CpuTempC > 0
            ? hw.CpuTempC
            : (amd.CpuTempDirect ? amd.CpuTempC : (_cachedThermalZoneTempC > 0 ? _cachedThermalZoneTempC : amd.SocTempC));
        state.VramUsedMb = amd.VramUsedMb;
        state.VramTotalMb = amd.VramTotalMb;
        state.SharedVramUsedMb = amd.SharedVramUsedMb;
        state.SharedVramTotalMb = amd.SharedVramTotalMb;
        state.CurrentFps = hw.CurrentFps;
        state.FrameTimeMs = hw.FrameTimeMs;

        var (apuHist, gpuHist, cpuHist, tempHist) = _telemetry.GetHistoryArrays();
        state.ApuWattsHistory = apuHist;
        state.GpuUsageHistory = gpuHist;
        state.CpuUsageHistory = cpuHist;
        state.TempHistory = tempHist;
        state.FpsHistory = _telemetry.GetFpsHistory();

        PopulatePowerFlowEstimates(state);

        return state;
    }

    public void Dispose()
    {
        SystemEvents.DisplaySettingsChanged -= OnSystemDisplaySettingsChanged;
        try { _cpuBaseFreqCounter?.Dispose(); } catch { }
        try { _cpuPerfPctCounter?.Dispose(); } catch { }
        _cpuBaseFreqCounter = null;
        _cpuPerfPctCounter = null;
        _telemetry.Dispose();
    }

    public SystemControlState SetRefreshRate(int targetHz, bool dynamicRefresh = false)
    {
        if (targetHz < 30 || targetHz > 360)
        {
            throw new ArgumentOutOfRangeException(nameof(targetHz), "不支持的目标刷新率。");
        }

        var devName = ResolvePrimaryDisplayDevice();
        var dm = CreateDevMode();
        if (!EnumDisplaySettingsA(devName, EnumCurrentSettings, ref dm))
        {
            throw new InvalidOperationException("无法读取当前显示模式。");
        }

        var supported = EnumerateRefreshRatesForResolution(devName, dm.dmPelsWidth, dm.dmPelsHeight, dm.dmDisplayOrientation);
        if (dynamicRefresh)
        {
            bool curDyn = TryQueryPrimaryCcdRefreshState(out uint pathFlags, out var tgtRate, out var tgtModeVSync) &&
                          (pathFlags & DisplayConfigPathBoostRefreshRate) != 0;
            int curPhysical = curDyn
                ? DisplayRefreshModeResolver.ResolveFromCcd(
                    pathFlags, tgtRate.Numerator, tgtRate.Denominator, tgtModeVSync.Numerator, tgtModeVSync.Denominator, (int)dm.dmDisplayFrequency).RefreshRateHz
                : (int)dm.dmDisplayFrequency;

            int ceilingHz = DisplayRefreshModeResolver.ResolveDynamicCeilingHz(supported, curDyn, targetHz > 0 ? targetHz : 120);
            if (ceilingHz <= 0)
            {
                throw new InvalidOperationException("当前显示器或分辨率不支持动态刷新率 (DRR)。");
            }

            if (curPhysical != ceilingHz)
            {
                dm.dmDisplayFrequency = (uint)ceilingHz;
                dm.dmFields = DmDisplayFrequency;
                ApplyDisplayMode(devName, ref dm);
            }

            int rc = ApplyCcdBoostRefreshRate(enableBoost: true, ceilingHz);
            if (rc != 0)
            {
                throw new InvalidOperationException($"开启 Windows 动态刷新率失败 (SetDisplayConfig={rc})。");
            }

            InvalidateDisplayCache();
            return GetState();
        }

        if (supported.Count > 0 && !supported.Contains(targetHz))
        {
            throw new InvalidOperationException($"当前分辨率 {dm.dmPelsWidth}x{dm.dmPelsHeight} 不支持 {targetHz}Hz。");
        }

        // Prefer CCD SetDisplayConfig with SdcVirtualRefreshRateAware first so Windows 11 switches
        // the virtual refresh rate (48/60/75/100/120Hz) WITHOUT resetting the panel's physical VRR/FreeSync timing.
        if (ApplyCcdBoostRefreshRate(enableBoost: false, targetHz) == 0 &&
            TryQueryPrimaryCcdRefreshState(out uint flagsAfter, out var tRateAfter, out var vSyncAfter))
        {
            var resolvedAfter = DisplayRefreshModeResolver.ResolveFromCcd(
                flagsAfter, tRateAfter.Numerator, tRateAfter.Denominator, vSyncAfter.Numerator, vSyncAfter.Denominator, targetHz);
            if (!resolvedAfter.IsDynamicRefreshRate && Math.Abs(resolvedAfter.RefreshRateHz - targetHz) <= 1)
            {
                InvalidateDisplayCache();
                return GetState();
            }
        }

        // Fallback to legacy ChangeDisplaySettingsEx only on non-VRR monitors or timings that require physical mode switch
        dm.dmDisplayFrequency = (uint)targetHz;
        dm.dmFields = DmDisplayFrequency;
        ApplyDisplayMode(devName, ref dm);
        InvalidateDisplayCache();

        return GetState();
    }

    public SystemControlState SetResolution(int width, int height)
    {
        if (width < 640 || height < 480)
        {
            throw new ArgumentOutOfRangeException(nameof(width), "不支持的目标分辨率。");
        }

        var probe = new SystemControlState();
        PopulateDisplayInfo(probe);
        bool wasDynamic = probe.IsDynamicRefreshRate;
        int currentHz = probe.RefreshRateHz > 0 ? probe.RefreshRateHz : 120;

        var devName = ResolvePrimaryDisplayDevice();
        var current = CreateDevMode();
        if (!EnumDisplaySettingsA(devName, EnumCurrentSettings, ref current))
        {
            throw new InvalidOperationException("无法读取当前显示模式。");
        }

        var targetRates = EnumerateRefreshRatesForResolution(devName, (uint)width, (uint)height, current.dmDisplayOrientation);
        if (targetRates.Count == 0)
        {
            throw new InvalidOperationException($"主显示器不支持 {width}×{height} 分辨率。");
        }

        int chosenHz = targetRates.Contains(currentHz)
            ? currentHz
            : targetRates.Where(hz => hz <= currentHz).DefaultIfEmpty(targetRates[^1]).Max();

        bool enableBoost = wasDynamic && chosenHz >= 100 && chosenHz % 2 == 0 && targetRates.Contains(chosenHz / 2);

        // Prefer Windows CCD SetDisplayConfig (same API as Windows Settings) so Desktop Mode and
        // Active Signal Mode stay in sync on Windows 11 multi-monitor & high-refresh displays.
        int ccdRc = TryApplyCcdResolution(width, height, chosenHz, enableBoost);
        if (ccdRc != 0)
        {
            if (TryFindExactDevMode(devName, (uint)width, (uint)height, (uint)chosenHz, current.dmDisplayOrientation, out var matched))
            {
                matched.dmDisplayFixedOutput = 0;
                matched.dmFields = DmBitsPerPel | DmPelsWidth | DmPelsHeight | DmDisplayFrequency | DmDisplayFixedOutput;
                ApplyDisplayMode(devName, ref matched);
            }
            else
            {
                current.dmPelsWidth = (uint)width;
                current.dmPelsHeight = (uint)height;
                current.dmDisplayFrequency = (uint)chosenHz;
                current.dmDisplayFixedOutput = 0;
                current.dmFields = DmBitsPerPel | DmPelsWidth | DmPelsHeight | DmDisplayFrequency | DmDisplayFixedOutput;
                ApplyDisplayMode(devName, ref current);
            }

            if (enableBoost)
            {
                try { ApplyCcdBoostRefreshRate(enableBoost: true, chosenHz); } catch { }
            }
        }

        InvalidateDisplayCache();

        return GetState();
    }

    public SystemControlState SetBrightness(int percent)
    {
        SetBrightnessFast(percent);
        return GetState();
    }

    public int SetBrightnessFast(int percent)
    {
        int clamped = Math.Clamp(percent, 5, 100);
        try
        {
            using var searcher = new ManagementObjectSearcher(@"root\wmi", "SELECT * FROM WmiMonitorBrightnessMethods");
            using var results = searcher.Get();
            bool applied = false;
            foreach (ManagementBaseObject obj in results)
            {
                using (obj)
                {
                    if (obj is ManagementObject mo)
                    {
                        mo.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, (byte)clamped });
                        applied = true;
                    }
                }
            }

            if (!applied)
            {
                throw new InvalidOperationException("当前显示器不支持 WMI 硬件亮度调节（可能是外接屏幕）。");
            }
        }
        catch (ManagementException ex)
        {
            throw new InvalidOperationException($"无法调节内置屏幕亮度：{ex.Message}", ex);
        }

        lock (_wmiCacheLock)
        {
            _cachedBrightnessSupported = true;
            _cachedBrightnessPercent = clamped;
            _wmiCachedAtUtc = DateTime.UtcNow;
        }

        return clamped;
    }

    public SystemControlState SetVolume(int percent)
    {
        SetVolumeFast(percent);
        return GetState();
    }

    public (int VolumePercent, bool IsMuted) SetVolumeFast(int percent)
    {
        int clamped = Math.Clamp(percent, 0, 100);
        bool finalMuted = false;
        WithAudioEndpoint(vol =>
        {
            var ctx = Guid.Empty;
            int hr = vol.SetMasterVolumeLevelScalar(clamped / 100f, ref ctx);
            Marshal.ThrowExceptionForHR(hr);
            if (clamped > 0 && vol.GetMute(out bool isMuted) == 0 && isMuted)
            {
                vol.SetMute(false, ref ctx);
            }
            vol.GetMute(out finalMuted);
            return true;
        });

        lock (_audioLock)
        {
            _cachedVolPct = clamped;
            _cachedIsMuted = finalMuted;
            _lastAudioQueryUtc = DateTime.UtcNow;
        }

        return (clamped, finalMuted);
    }

    public SystemControlState SetMute(bool muted)
    {
        WithAudioEndpoint(vol =>
        {
            var ctx = Guid.Empty;
            int hr = vol.SetMute(muted, ref ctx);
            Marshal.ThrowExceptionForHR(hr);
            return true;
        });

        lock (_audioLock)
        {
            _cachedIsMuted = muted;
            _lastAudioQueryUtc = DateTime.UtcNow;
        }

        return GetState();
    }

    public SystemControlState SetCpuBoostMode(string mode)
    {
        uint index = CpuBoostPowerPolicy.ResolveBoostModeIndex(mode);

        Guid scheme = GetActivePowerSchemeGuid();
        var sub = SubProcessor;
        var setting = PerfBoostMode;
        var setting1 = PerfBoostMode1;

        uint rcAc = PowerWriteACValueIndex(0, ref scheme, ref sub, ref setting, index);
        uint rcDc = PowerWriteDCValueIndex(0, ref scheme, ref sub, ref setting, index);
        if (rcAc != 0 && rcDc != 0)
        {
            throw new InvalidOperationException($"写入 CPU 睿频电源设置失败（AC={rcAc}, DC={rcDc}）。");
        }

        // Best-effort sync for Class 1 heterogeneous cores (Intel hybrid / AMD Zen5+Zen5c)
        PowerWriteACValueIndex(0, ref scheme, ref sub, ref setting1, index);
        PowerWriteDCValueIndex(0, ref scheme, ref sub, ref setting1, index);

        // When enabling turbo boost (index != 0), ensure PROCTHROTTLEMAX (and Class 1 PROCTHROTTLEMAX1)
        // is restored to 100% if capped below 100% (e.g. 99% left by legacy tuning guides),
        // otherwise Windows + AMD CPPC hard-locks CPU frequency below base clock and ignores PERFBOOSTMODE.
        bool restoredThrottleCap = false;
        if (index != 0u)
        {
            restoredThrottleCap |= EnsureThrottleMaxRestored(ref scheme, ref sub, ProcThrottleMax, index);
            restoredThrottleCap |= EnsureThrottleMaxRestored(ref scheme, ref sub, ProcThrottleMax1, index);
        }

        uint rcApply = PowerSetActiveScheme(0, ref scheme);
        if (rcApply != 0)
        {
            throw new InvalidOperationException($"应用 CPU 睿频设置失败（错误码 {rcApply}）。");
        }

        _lastCpuSchemeQueryUtc = DateTime.MinValue;
        var updated = GetState();
        updated.CpuThrottleCapAutoRestored = restoredThrottleCap;
        return updated;
    }

    private static bool EnsureThrottleMaxRestored(ref Guid scheme, ref Guid sub, Guid throttleGuid, uint targetBoostIndex)
    {
        bool restored = false;
        var g = throttleGuid;

        uint rcReadAc = PowerReadACValueIndex(0, ref scheme, ref sub, ref g, out uint curAc);
        if (rcReadAc == 0 && CpuBoostPowerPolicy.ShouldRestoreThrottleMax(targetBoostIndex, curAc))
        {
            if (PowerWriteACValueIndex(0, ref scheme, ref sub, ref g, CpuBoostPowerPolicy.FullProcessorStatePercent) == 0)
            {
                restored = true;
            }
        }

        uint rcReadDc = PowerReadDCValueIndex(0, ref scheme, ref sub, ref g, out uint curDc);
        if (rcReadDc == 0 && CpuBoostPowerPolicy.ShouldRestoreThrottleMax(targetBoostIndex, curDc))
        {
            if (PowerWriteDCValueIndex(0, ref scheme, ref sub, ref g, CpuBoostPowerPolicy.FullProcessorStatePercent) == 0)
            {
                restored = true;
            }
        }

        return restored;
    }

    public SystemControlState SetCpuMaxFreqMhz(int mhz)
    {
        int normalized = mhz <= 0 ? 0 : Math.Clamp(mhz, 1600, 5500);
        if (_powerOptimizer is not null)
        {
            if (!_powerOptimizer.SetCpuMaxFreqMhz(normalized) && normalized > 0)
            {
                throw new InvalidOperationException("应用 CPU 最高频率限制失败。");
            }

            _lastCpuSchemeQueryUtc = DateTime.MinValue;
            return GetState();
        }

        uint clamped = (uint)normalized;
        Guid scheme = GetActivePowerSchemeGuid();
        var sub = SubProcessor;
        var p0 = ProcFreqMax;
        var p1 = ProcFreqMax1;

        if (clamped > 0)
        {
            Guid emptyOverlay = Guid.Empty;
            PowerSetActiveOverlayScheme(ref emptyOverlay);
            var minGuid = PowerPeripheralOptimizer.SettingProcThrottleMin;
            PowerWriteACValueIndex(0, ref scheme, ref sub, ref minGuid, 5u);
            PowerWriteDCValueIndex(0, ref scheme, ref sub, ref minGuid, 5u);
        }

        uint rcAc0 = PowerWriteACValueIndex(0, ref scheme, ref sub, ref p0, clamped);
        uint rcDc0 = PowerWriteDCValueIndex(0, ref scheme, ref sub, ref p0, clamped);
        PowerWriteACValueIndex(0, ref scheme, ref sub, ref p1, clamped);
        PowerWriteDCValueIndex(0, ref scheme, ref sub, ref p1, clamped);

        if (rcAc0 != 0 && rcDc0 != 0)
        {
            throw new InvalidOperationException($"写入 CPU 最高频率限制失败（AC={rcAc0}, DC={rcDc0}）。");
        }

        uint rcApply = PowerSetActiveScheme(0, ref scheme);
        if (rcApply != 0)
        {
            throw new InvalidOperationException($"应用 CPU 最高频率设置失败（错误码 {rcApply}）。");
        }

        _lastCpuSchemeQueryUtc = DateTime.MinValue;
        return GetState();
    }

    public void InvalidatePowerSchemeCache()
    {
        _lastCpuSchemeQueryUtc = DateTime.MinValue;
        lock (_powerStandbyLock)
        {
            _lastPowerStandbyQueryUtc = DateTime.MinValue;
        }
    }

    private int ReadCpuMaxFreqMhz(bool isAcOnline)
    {
        RefreshCpuSchemeCacheIfNeeded(isAcOnline);
        return _cachedCpuMaxFreqMhz;
    }

    private static string ReadCpuNameFromRegistry()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
            var raw = key?.GetValue("ProcessorNameString") as string;
            if (!string.IsNullOrWhiteSpace(raw))
            {
                return raw.Trim();
            }
        }
        catch
        {
            // Fall back to default label
        }

        return "AMD Ryzen APU";
    }

    private int SampleCpuClockMhz()
    {
        lock (_cpuLock)
        {
            if (_cpuClockCountersFailed)
            {
                return _cachedCpuClockMhz;
            }

            if (_cachedCpuClockMhz > 0 && (DateTime.UtcNow - _lastCpuClockSampleUtc) < TimeSpan.FromMilliseconds(850))
            {
                return _cachedCpuClockMhz;
            }

            try
            {
                if (_cpuBaseFreqCounter is null || _cpuPerfPctCounter is null)
                {
                    _cpuBaseFreqCounter = new PerformanceCounter("Processor Information", "Processor Frequency", "_Total", readOnly: true);
                    _cpuPerfPctCounter = new PerformanceCounter("Processor Information", "% Processor Performance", "_Total", readOnly: true);
                    _cpuBaseFreqCounter.NextValue();
                    _cpuPerfPctCounter.NextValue();
                }

                float baseMhz = _cpuBaseFreqCounter.NextValue();
                float perfPct = _cpuPerfPctCounter.NextValue();
                if (baseMhz > 100f && perfPct > 1f)
                {
                    _cachedCpuClockMhz = Math.Clamp((int)Math.Round(baseMhz * (perfPct / 100.0)), 400, 9000);
                    _lastCpuClockSampleUtc = DateTime.UtcNow;
                }
            }
            catch
            {
                _cpuClockCountersFailed = true;
                try { _cpuBaseFreqCounter?.Dispose(); } catch { }
                try { _cpuPerfPctCounter?.Dispose(); } catch { }
                _cpuBaseFreqCounter = null;
                _cpuPerfPctCounter = null;
            }

            return _cachedCpuClockMhz;
        }
    }

    private static string ReadPhysicalRamSummary()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(
                @"root\CIMV2",
                "SELECT Capacity, ConfiguredClockSpeed, Speed, SMBIOSMemoryType FROM Win32_PhysicalMemory");
            using var results = searcher.Get();
            ulong totalBytes = 0;
            uint maxSpeed = 0;
            uint memType = 0;
            foreach (ManagementBaseObject obj in results)
            {
                using (obj)
                {
                    if (obj["Capacity"] is not null)
                    {
                        totalBytes += Convert.ToUInt64(obj["Capacity"]);
                    }
                    uint cfgSpeed = obj["ConfiguredClockSpeed"] is not null ? Convert.ToUInt32(obj["ConfiguredClockSpeed"]) : 0u;
                    uint ratedSpeed = obj["Speed"] is not null ? Convert.ToUInt32(obj["Speed"]) : 0u;
                    uint spd = cfgSpeed > 0 ? cfgSpeed : ratedSpeed;
                    if (spd > maxSpeed) maxSpeed = spd;
                    uint t = obj["SMBIOSMemoryType"] is not null ? Convert.ToUInt32(obj["SMBIOSMemoryType"]) : 0u;
                    if (t > 0 && memType == 0) memType = t;
                }
            }

            if (totalBytes == 0)
            {
                return string.Empty;
            }

            int totalGb = (int)Math.Round(totalBytes / (1024.0 * 1024.0 * 1024.0));
            string ddrLabel = memType switch
            {
                34 => "DDR5",
                35 => "LPDDR5",
                26 => "DDR4",
                30 => "LPDDR4",
                24 => "DDR3",
                _ => maxSpeed >= 4800 ? "DDR5" : (maxSpeed >= 2133 ? "DDR4" : "RAM")
            };

            return maxSpeed > 0
                ? $"{totalGb}GB {ddrLabel}-{maxSpeed}"
                : $"{totalGb}GB {ddrLabel}";
        }
        catch
        {
            return string.Empty;
        }
    }

    private static (string Manufacturer, string ProductName, string BaseboardProduct) ReadDmiIdentityFromRegistry()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS");
            string mfg = (key?.GetValue("SystemManufacturer") as string ?? string.Empty).Trim();
            string prod = (key?.GetValue("SystemProductName") as string ?? string.Empty).Trim();
            string board = (key?.GetValue("BaseBoardProduct") as string ?? string.Empty).Trim();
            return (mfg, prod, board);
        }
        catch
        {
            return (string.Empty, string.Empty, string.Empty);
        }
    }

    private int SampleCpuUsagePercent()
    {
        lock (_cpuLock)
        {
            if (!GetSystemTimes(out var idleFt, out var kernelFt, out var userFt))
            {
                return _lastCpuPercent;
            }

            ulong idle = FileTimeToUInt64(idleFt);
            ulong kernel = FileTimeToUInt64(kernelFt);
            ulong user = FileTimeToUInt64(userFt);

            if (_hasPrevCpuTimes)
            {
                ulong idleDelta = idle >= _prevIdle ? idle - _prevIdle : 0;
                ulong kernelDelta = kernel >= _prevKernel ? kernel - _prevKernel : 0;
                ulong userDelta = user >= _prevUser ? user - _prevUser : 0;
                ulong total = kernelDelta + userDelta;
                if (total > 0)
                {
                    ulong busy = total >= idleDelta ? total - idleDelta : 0;
                    _lastCpuPercent = Math.Clamp((int)Math.Round(busy * 100.0 / total), 0, 100);
                }
            }

            _prevIdle = idle;
            _prevKernel = kernel;
            _prevUser = user;
            _hasPrevCpuTimes = true;
            return _lastCpuPercent;
        }
    }

    private static void PopulateMemoryStats(SystemControlState state)
    {
        var stat = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        if (!GlobalMemoryStatusEx(ref stat))
        {
            return;
        }

        const double gb = 1024.0 * 1024.0 * 1024.0;
        double total = stat.ullTotalPhys / gb;
        double avail = stat.ullAvailPhys / gb;
        state.TotalRamGb = Math.Round(total, 1);
        state.UsedRamGb = Math.Round(Math.Max(0, total - avail), 1);
    }

    private void InvalidateDisplayCache()
    {
        lock (_displayCacheLock)
        {
            _lastDisplayEnumUtc = DateTime.MinValue;
            _lastDisplayCcdUtc = DateTime.MinValue;
        }
    }

    private void PopulateDisplayInfo(SystemControlState state, bool uiVisible = true)
    {
        lock (_displayCacheLock)
        {
            // When Console & QAM are hidden during gameplay, serve cached display state without touching DWM/CCD APIs
            if (!uiVisible &&
                _cachedDisplayWidth > 0 &&
                _cachedDisplayHeight > 0 &&
                (DateTime.UtcNow - _lastDisplayCcdUtc) < TimeSpan.FromSeconds(20))
            {
                state.ScreenWidth = (int)_cachedDisplayWidth;
                state.ScreenHeight = (int)_cachedDisplayHeight;
                state.RefreshRateHz = _cachedRefreshRateHz;
                state.BaseRefreshRateHz = _cachedBaseRefreshRateHz;
                state.IsDynamicRefreshRate = _cachedIsDynamicRefreshRate;
                state.DynamicCeilingHz = _cachedDynamicCeilingHz;
                state.DynamicRefreshSupported = _cachedDynamicSupported;
                state.PrimaryMonitorName = _cachedPrimaryMonitorName;
                state.MaxMonitorRefreshRateHz = _cachedMaxMonitorRefreshRateHz;
                state.SupportedRefreshRates = _cachedSupportedRates;
                state.SupportedResolutions = _cachedSupportedResolutions;
                return;
            }
        }

        try
        {
            var devName = ResolvePrimaryDisplayDevice();
            var dm = CreateDevMode();
            if (!EnumDisplaySettingsA(devName, EnumCurrentSettings, ref dm))
            {
                return;
            }

            state.ScreenWidth = (int)dm.dmPelsWidth;
            state.ScreenHeight = (int)dm.dmPelsHeight;

            List<int> rates;
            List<string> supportedRes;
            string monitorName;
            int maxMonitorHz;
            bool cacheHit = false;
            lock (_displayCacheLock)
            {
                if (_cachedDisplayWidth == dm.dmPelsWidth &&
                    _cachedDisplayHeight == dm.dmPelsHeight &&
                    _cachedDisplayOrient == dm.dmDisplayOrientation &&
                    _cachedSupportedRates.Count > 0 &&
                    (DateTime.UtcNow - _lastDisplayEnumUtc) < TimeSpan.FromSeconds(30))
                {
                    rates = _cachedSupportedRates.ToList();
                    supportedRes = _cachedSupportedResolutions.ToList();
                    monitorName = _cachedPrimaryMonitorName;
                    maxMonitorHz = _cachedMaxMonitorRefreshRateHz;
                    cacheHit = true;
                }
                else
                {
                    rates = new List<int>();
                    supportedRes = new List<string>();
                    monitorName = string.Empty;
                    maxMonitorHz = 0;
                }
            }

            if (!cacheHit)
            {
                monitorName = ResolvePrimaryMonitorFriendlyName(devName);
                rates = EnumerateRefreshRatesForResolution(devName, dm.dmPelsWidth, dm.dmPelsHeight, dm.dmDisplayOrientation);
                if (rates.Count == 0 && dm.dmDisplayFrequency > 0)
                {
                    rates.Add((int)dm.dmDisplayFrequency);
                }

                supportedRes = new List<string>();
                var probe = CreateDevMode();
                var seenRes = new HashSet<(uint W, uint H)>();
                maxMonitorHz = (int)dm.dmDisplayFrequency;
                for (int i = 0; EnumDisplaySettingsA(devName, i, ref probe); i++)
                {
                    if (probe.dmBitsPerPel == 32 && probe.dmDisplayOrientation == dm.dmDisplayOrientation)
                    {
                        seenRes.Add((probe.dmPelsWidth, probe.dmPelsHeight));
                        if (probe.dmDisplayFrequency > maxMonitorHz && probe.dmDisplayFrequency <= 1000)
                        {
                            maxMonitorHz = (int)probe.dmDisplayFrequency;
                        }
                    }
                }

                foreach (var (w, h) in StandardResolutions)
                {
                    if (seenRes.Contains(((uint)w, (uint)h)))
                    {
                        supportedRes.Add($"{w}x{h}");
                    }
                }

                var currentTag = $"{dm.dmPelsWidth}x{dm.dmPelsHeight}";
                if (!supportedRes.Contains(currentTag) && dm.dmPelsWidth > 0 && dm.dmPelsHeight > 0)
                {
                    supportedRes.Insert(0, currentTag);
                }

                lock (_displayCacheLock)
                {
                    _cachedDisplayWidth = dm.dmPelsWidth;
                    _cachedDisplayHeight = dm.dmPelsHeight;
                    _cachedDisplayOrient = dm.dmDisplayOrientation;
                    _cachedSupportedRates = rates.ToList();
                    _cachedSupportedResolutions = supportedRes.ToList();
                    _cachedPrimaryMonitorName = monitorName;
                    _cachedMaxMonitorRefreshRateHz = maxMonitorHz;
                    _lastDisplayEnumUtc = DateTime.UtcNow;
                }
            }

            state.PrimaryMonitorName = monitorName;
            state.MaxMonitorRefreshRateHz = Math.Max(maxMonitorHz, rates.Count > 0 ? rates[^1] : (int)dm.dmDisplayFrequency);
            state.SupportedRefreshRates = rates;
            state.SupportedResolutions = supportedRes;

            if (TryQueryPrimaryCcdRefreshState(out uint pathFlags, out var targetRate, out var targetModeVSync))
            {
                var modeInfo = DisplayRefreshModeResolver.ResolveFromCcd(
                    pathFlags,
                    targetRate.Numerator,
                    targetRate.Denominator,
                    targetModeVSync.Numerator,
                    targetModeVSync.Denominator,
                    (int)dm.dmDisplayFrequency);
                state.RefreshRateHz = modeInfo.RefreshRateHz;
                state.BaseRefreshRateHz = modeInfo.BaseRefreshRateHz;
                state.IsDynamicRefreshRate = modeInfo.IsDynamicRefreshRate;
            }
            else
            {
                state.RefreshRateHz = (int)dm.dmDisplayFrequency;
                state.BaseRefreshRateHz = (int)dm.dmDisplayFrequency;
                state.IsDynamicRefreshRate = false;
            }

            if (state.RefreshRateHz >= 30 && !rates.Contains(state.RefreshRateHz))
            {
                rates = rates.ToList();
                rates.Add(state.RefreshRateHz);
                rates.Sort();
                state.SupportedRefreshRates = rates;
            }

            state.DynamicCeilingHz = DisplayRefreshModeResolver.ResolveDynamicCeilingHz(
                rates,
                state.IsDynamicRefreshRate,
                state.RefreshRateHz);
            state.DynamicRefreshSupported = state.DynamicCeilingHz > 0;

            lock (_displayCacheLock)
            {
                _cachedDisplayWidth = dm.dmPelsWidth;
                _cachedDisplayHeight = dm.dmPelsHeight;
                _cachedRefreshRateHz = state.RefreshRateHz;
                _cachedBaseRefreshRateHz = state.BaseRefreshRateHz;
                _cachedIsDynamicRefreshRate = state.IsDynamicRefreshRate;
                _cachedDynamicCeilingHz = state.DynamicCeilingHz;
                _cachedDynamicSupported = state.DynamicRefreshSupported;
                _lastDisplayCcdUtc = DateTime.UtcNow;
            }
        }
        catch
        {
            // Keep default values on headless sessions
        }
    }

    private static bool TryQueryPrimaryCcdRefreshState(
        out uint pathFlags,
        out DISPLAYCONFIG_RATIONAL targetRate,
        out DISPLAYCONFIG_RATIONAL targetModeVSync)
    {
        pathFlags = 0;
        targetRate = default;
        targetModeVSync = default;

        try
        {
            uint flags = QdcOnlyActivePaths | QdcVirtualRefreshRateAware;
            if (GetDisplayConfigBufferSizes(flags, out uint numPath, out uint numMode) != 0 || numPath == 0)
            {
                return false;
            }

            var paths = new DISPLAYCONFIG_PATH_INFO[numPath];
            var modes = new DISPLAYCONFIG_MODE_INFO[numMode];
            if (QueryDisplayConfig(flags, ref numPath, paths, ref numMode, modes, 0) != 0 || numPath == 0)
            {
                return false;
            }

            int idx = FindPrimaryPathIndex(paths, numPath, modes, numMode);
            pathFlags = paths[idx].flags;
            targetRate = paths[idx].targetInfo.refreshRate;

            uint modeIdx = paths[idx].targetInfo.modeInfoIdx;
            if (modeIdx < numMode && modes[modeIdx].infoType == DisplayConfigModeInfoTypeTarget)
            {
                targetModeVSync = modes[modeIdx].vSyncFreq;
            }

            return true;
        }
        catch
        {
            return false;
        }
    }

    private static int FindPrimaryPathIndex(DISPLAYCONFIG_PATH_INFO[] paths, uint numPath, DISPLAYCONFIG_MODE_INFO[]? modes = null, uint numMode = 0)
    {
        if (modes is not null && numMode > 0)
        {
            for (int i = 0; i < numPath; i++)
            {
                uint si = paths[i].sourceInfo.modeInfoIdx;
                if (si < numMode &&
                    modes[si].infoType == DisplayConfigModeInfoTypeSource &&
                    modes[si].sourcePosX == 0 &&
                    modes[si].sourcePosY == 0)
                {
                    return i;
                }
            }
        }
        for (int i = 0; i < numPath; i++)
        {
            if (paths[i].sourceInfo.id == 0)
            {
                return i;
            }
        }
        return 0;
    }

    private static int TryApplyCcdResolution(int targetWidth, int targetHeight, int chosenHz, bool enableBoost)
    {
        try
        {
            uint qdcFlags = QdcOnlyActivePaths | QdcVirtualRefreshRateAware;
            int rc = GetDisplayConfigBufferSizes(qdcFlags, out uint numPath, out uint numMode);
            if (rc != 0 || numPath == 0 || numMode == 0)
            {
                return rc != 0 ? rc : -1;
            }

            var paths = new DISPLAYCONFIG_PATH_INFO[numPath];
            var modes = new DISPLAYCONFIG_MODE_INFO[numMode];
            rc = QueryDisplayConfig(qdcFlags, ref numPath, paths, ref numMode, modes, 0);
            if (rc != 0 || numPath == 0)
            {
                return rc != 0 ? rc : -1;
            }

            int idx = FindPrimaryPathIndex(paths, numPath, modes, numMode);
            uint srcIdx = paths[idx].sourceInfo.modeInfoIdx;
            if (srcIdx >= numMode || modes[srcIdx].infoType != DisplayConfigModeInfoTypeSource)
            {
                return -1;
            }

            int oldWidth = (int)modes[srcIdx].sourceWidth;
            int oldHeight = (int)modes[srcIdx].sourceHeight;
            modes[srcIdx].sourceWidth = (uint)targetWidth;
            modes[srcIdx].sourceHeight = (uint)targetHeight;

            // Keep any adjacent secondary monitor anchored cleanly when primary width/height changes
            for (int i = 0; i < numPath; i++)
            {
                if (i == idx) continue;
                uint otherSrcIdx = paths[i].sourceInfo.modeInfoIdx;
                if (otherSrcIdx < numMode && modes[otherSrcIdx].infoType == DisplayConfigModeInfoTypeSource)
                {
                    if (oldWidth > 0 && modes[otherSrcIdx].sourcePosX == oldWidth)
                    {
                        modes[otherSrcIdx].sourcePosX = targetWidth;
                    }
                    if (oldHeight > 0 && modes[otherSrcIdx].sourcePosY == oldHeight)
                    {
                        modes[otherSrcIdx].sourcePosY = targetHeight;
                    }
                }
            }

            // Reset target mode index so Windows CCD cleanly re-negotiates both Desktop & Active Signal
            // modes together (eliminates stuck 4K desktop + 1080p active signal mismatch).
            paths[idx].targetInfo.modeInfoIdx = DisplayConfigPathModeIdxInvalid;
            paths[idx].targetInfo.scaling = DisplayConfigScalingPreferred;
            if (enableBoost)
            {
                paths[idx].flags |= DisplayConfigPathBoostRefreshRate | DisplayConfigPathActive;
                paths[idx].targetInfo.refreshRate = new DISPLAYCONFIG_RATIONAL
                {
                    Numerator = (uint)chosenHz,
                    Denominator = 2u
                };
            }
            else
            {
                paths[idx].flags &= ~DisplayConfigPathBoostRefreshRate;
                paths[idx].flags |= DisplayConfigPathActive;
                paths[idx].targetInfo.refreshRate = new DISPLAYCONFIG_RATIONAL
                {
                    Numerator = (uint)chosenHz,
                    Denominator = 1u
                };
            }

            uint sdcFlags = SdcApply | SdcUseSuppliedDisplayConfig | SdcSaveToDatabase | SdcAllowChanges | SdcVirtualRefreshRateAware;
            rc = SetDisplayConfig(numPath, paths, numMode, modes, sdcFlags);
            if (rc != 0)
            {
                uint fallbackFlags = SdcApply | SdcUseSuppliedDisplayConfig | SdcAllowChanges | SdcVirtualRefreshRateAware;
                rc = SetDisplayConfig(numPath, paths, numMode, modes, fallbackFlags);
            }
            if (rc != 0)
            {
                uint legacyFlags = SdcApply | SdcUseSuppliedDisplayConfig | SdcAllowChanges;
                rc = SetDisplayConfig(numPath, paths, numMode, modes, legacyFlags);
            }
            return rc;
        }
        catch
        {
            return -1;
        }
    }

    private static bool TryFindExactDevMode(string? devName, uint width, uint height, uint hz, uint orientation, out DEVMODEA matched)
    {
        matched = CreateDevMode();
        var probe = CreateDevMode();
        for (int i = 0; EnumDisplaySettingsA(devName, i, ref probe); i++)
        {
            if (probe.dmBitsPerPel == 32 &&
                probe.dmDisplayOrientation == orientation &&
                probe.dmPelsWidth == width &&
                probe.dmPelsHeight == height &&
                probe.dmDisplayFrequency == hz)
            {
                matched = probe;
                return true;
            }
        }
        return false;
    }

    private static int ApplyCcdBoostRefreshRate(bool enableBoost, int ceilingHz)
    {
        uint qdcFlags = QdcOnlyActivePaths | QdcVirtualRefreshRateAware;
        int rc = GetDisplayConfigBufferSizes(qdcFlags, out uint numPath, out uint numMode);
        if (rc != 0 || numPath == 0)
        {
            return rc != 0 ? rc : -1;
        }

        var paths = new DISPLAYCONFIG_PATH_INFO[numPath];
        var modes = new DISPLAYCONFIG_MODE_INFO[numMode];
        rc = QueryDisplayConfig(qdcFlags, ref numPath, paths, ref numMode, modes, 0);
        if (rc != 0 || numPath == 0)
        {
            return rc != 0 ? rc : -1;
        }

        int idx = FindPrimaryPathIndex(paths, numPath);
        if (enableBoost)
        {
            paths[idx].flags |= DisplayConfigPathBoostRefreshRate | DisplayConfigPathActive;
            paths[idx].targetInfo.refreshRate = new DISPLAYCONFIG_RATIONAL
            {
                Numerator = (uint)ceilingHz,
                Denominator = 2u
            };
        }
        else
        {
            paths[idx].flags &= ~DisplayConfigPathBoostRefreshRate;
            paths[idx].targetInfo.refreshRate = new DISPLAYCONFIG_RATIONAL
            {
                Numerator = (uint)ceilingHz,
                Denominator = 1u
            };
        }

        uint sdcFlags = SdcApply | SdcUseSuppliedDisplayConfig | SdcSaveToDatabase | SdcAllowChanges | SdcVirtualRefreshRateAware;
        rc = SetDisplayConfig(numPath, paths, numMode, modes, sdcFlags);
        if (rc != 0)
        {
            uint fallbackFlags = SdcApply | SdcUseSuppliedDisplayConfig | SdcAllowChanges | SdcVirtualRefreshRateAware;
            rc = SetDisplayConfig(numPath, paths, numMode, modes, fallbackFlags);
        }
        return rc;
    }

    private static List<int> EnumerateRefreshRatesForResolution(string? devName, uint width, uint height, uint orientation)
    {
        var rates = new SortedSet<int>();
        var dm = CreateDevMode();
        for (int i = 0; EnumDisplaySettingsA(devName, i, ref dm); i++)
        {
            if (dm.dmBitsPerPel == 32 &&
                dm.dmDisplayOrientation == orientation &&
                dm.dmPelsWidth == width &&
                dm.dmPelsHeight == height &&
                dm.dmDisplayFrequency >= 40)
            {
                rates.Add((int)dm.dmDisplayFrequency);
            }
        }
        return rates.ToList();
    }

    private static void ApplyDisplayMode(string? devName, ref DEVMODEA dm)
    {
        int rc = ChangeDisplaySettingsExA(devName, ref dm, 0, CdsUpdateRegistry, 0);
        if (rc != DispChangeSuccessful)
        {
            rc = ChangeDisplaySettingsExA(devName, ref dm, 0, 0, 0);
        }

        if (rc != DispChangeSuccessful)
        {
            throw new InvalidOperationException($"切换显示模式失败（DISP_CHANGE={rc}）。");
        }
    }

    private static string? ResolvePrimaryDisplayDevice()
    {
        try
        {
            return Screen.PrimaryScreen?.DeviceName;
        }
        catch
        {
            return null;
        }
    }

    private static string ResolvePrimaryMonitorFriendlyName(string? devName)
    {
        if (string.IsNullOrWhiteSpace(devName)) return string.Empty;
        try
        {
            var dd = new DISPLAY_DEVICEW { cb = Marshal.SizeOf<DISPLAY_DEVICEW>() };
            if (EnumDisplayDevicesW(devName, 0, ref dd, 0))
            {
                string s = (dd.DeviceString ?? string.Empty).Trim();
                if (!string.IsNullOrWhiteSpace(s) &&
                    !s.Contains("Generic PnP", StringComparison.OrdinalIgnoreCase) &&
                    !s.Contains("通用即插即用", StringComparison.OrdinalIgnoreCase) &&
                    !s.Contains("Generic Non-PnP", StringComparison.OrdinalIgnoreCase))
                {
                    return s;
                }
            }
        }
        catch
        {
            // Ignore display device query failure
        }
        return string.Empty;
    }

    private static DEVMODEA CreateDevMode() => new()
    {
        dmSize = (ushort)Marshal.SizeOf<DEVMODEA>()
    };

    private static void PopulatePowerStatus(SystemControlState state)
    {
        if (!GetSystemPowerStatus(out var sps))
        {
            return;
        }

        state.IsAcOnline = sps.ACLineStatus == 1;
        state.HasBattery = (sps.BatteryFlag & 128) == 0;
        state.BatteryPercent = sps.BatteryLifePercent <= 100 ? sps.BatteryLifePercent : 100;
        state.IsCharging = state.HasBattery && ((sps.BatteryFlag & 8) != 0);
    }

    private void PopulateWmiCachedInfo(SystemControlState state, bool uiVisible, bool osdVisible)
    {
        lock (_wmiCacheLock)
        {
            // Avoid ACPI EC / DDC WMI queries completely while HaloDeck is hidden in tray without OSD
            bool needBatteryWmi = state.HasBattery && (uiVisible || osdVisible || _batteryCachedAtUtc == DateTime.MinValue);
            if (needBatteryWmi)
            {
                var batteryInterval = uiVisible
                    ? TimeSpan.FromSeconds(2.5)
                    : (state.IsAcOnline ? TimeSpan.FromSeconds(3.5) : TimeSpan.FromSeconds(5));
                if ((DateTime.UtcNow - _batteryCachedAtUtc) > batteryInterval)
                {
                    RefreshBatteryWmiFastLocked();
                }
            }

            bool needSlowWmi = (uiVisible || _wmiCachedAtUtc == DateTime.MinValue) &&
                               (state.HasBattery || !_brightnessProbedUnsupported || !_skipThermalZoneWmi);
            if (needSlowWmi && (DateTime.UtcNow - _wmiCachedAtUtc) > TimeSpan.FromSeconds(10))
            {
                RefreshWmiCacheLocked(state.HasBattery);
            }

            state.BrightnessSupported = _cachedBrightnessSupported;
            state.BrightnessPercent = _cachedBrightnessPercent;
            double? effectiveBatteryWatts = _cachedBatteryWatts;
            if (_cachedHasBatteryWmi)
            {
                if (_cachedIsDischarging)
                {
                    state.IsBatteryDischarging = true;
                    state.IsCharging = false;
                }
                else if (_cachedIsCharging)
                {
                    state.IsBatteryDischarging = false;
                    state.IsCharging = true;
                }
                else
                {
                    state.IsCharging = false;
                    state.IsBatteryDischarging = !state.IsAcOnline && (_cachedBatteryWatts ?? 0) > 0.35;
                }
            }

            // Fuel-gauge physics guard: if a weak USB-PD power bank causes the EC to report Charging=true
            // while RemainingCapacity (mWh) / BatteryPercent is strictly dropping, override broken EC flags.
            if (state.HasBattery)
            {
                var trend = _batteryTrendTracker.Update(
                    DateTime.UtcNow,
                    state.IsAcOnline,
                    _cachedRemainingMwh,
                    state.BatteryPercent);
                if (state.IsAcOnline && trend.IsDrainingOnAc)
                {
                    bool ecFalselySaidCharging = !state.IsBatteryDischarging;
                    state.IsBatteryDischarging = true;
                    state.IsCharging = false;
                    if (ecFalselySaidCharging || (effectiveBatteryWatts ?? 0) <= 0.35)
                    {
                        effectiveBatteryWatts = trend.EstimatedNetDischargeWatts > 0.35
                            ? trend.EstimatedNetDischargeWatts
                            : null;
                    }
                }
            }

            state.BatteryPowerWatts = effectiveBatteryWatts;
            state.BatteryRemainingWh = _cachedRemainingWh;
            state.BatteryFullWh = _cachedFullWh;
            state.BatteryDesignWh = _cachedDesignWh;
            state.BatteryHealthPercent = BatteryCareEvaluator.ComputeHealthPercent(_cachedDesignWh, _cachedFullWh);
            state.BatteryCycleCount = _cachedCycleCount;
            state.BatteryChemistry = _cachedBatteryChemistry;
            state.VoltageVolts = _cachedVoltageVolts;
        }
    }

    private void PopulatePowerFlowEstimates(SystemControlState state)
    {
        lock (_wmiCacheLock)
        {
            var flow = PowerRuntimeEstimator.Compute(
                state.IsAcOnline,
                state.HasBattery,
                state.IsCharging,
                state.BatteryPercent,
                state.BatteryPowerWatts,
                state.BatteryRemainingWh,
                state.ApuPowerWatts,
                state.BrightnessPercent,
                state.HardwareService.FanRpm,
                _emaSystemDrawWatts,
                state.IsBatteryDischarging,
                _slowApuWatts);

            _emaSystemDrawWatts = flow.NextEmaSystemDrawWatts;
            _slowApuWatts = flow.NextSlowApuWatts;
            state.SystemDrawWatts = flow.SystemDrawWatts;
            state.EstimatedChargerWatts = flow.ChargerInputWatts;
            state.BatteryDischargeWatts = flow.BatteryDischargeWatts;
            state.EstimatedStandbyMinutes = flow.EstimatedStandbyMinutes;
            state.IsBypassPower = flow.IsBypassPower;
            state.PowerRuntimeMode = flow.RuntimeMode;

            if (flow.RuntimeMode is "battery" or "ac_discharging" && flow.EstimatedStandbyMinutes is > 0)
            {
                state.BatteryEtaMinutes = flow.EstimatedStandbyMinutes.Value;
            }

            if (flow.RuntimeMode == "charging" && flow.ChargeWatts > 1.5 && state.BatteryFullWh > state.BatteryRemainingWh)
            {
                state.ChargeEtaMinutes = Math.Clamp((int)Math.Round((state.BatteryFullWh - state.BatteryRemainingWh) / flow.ChargeWatts * 60.0), 1, 600);
            }
        }
    }

    public void RecomputePowerFlow(SystemControlState state)
    {
        PopulatePowerFlowEstimates(state);
    }

    private void RefreshBatteryWmiFastLocked()
    {
        _cachedHasBatteryWmi = false;
        _cachedIsCharging = false;
        _cachedIsDischarging = false;
        _cachedBatteryWatts = null;
        _cachedRemainingMwh = 0;
        _cachedRemainingWh = 0;
        _cachedVoltageVolts = 0;

        // First query native Win32 IOCTL_BATTERY_QUERY_STATUS (gives signed int Rate where negative = true discharging)
        if (TryReadNativeBatteryStatusLocked(
                out bool ioctlCharging,
                out bool ioctlDischarging,
                out double? ioctlWatts,
                out double ioctlRemainingMwh,
                out double ioctlVoltageVolts))
        {
            _cachedHasBatteryWmi = true;
            _cachedIsDischarging = ioctlDischarging;
            _cachedIsCharging = !ioctlDischarging && ioctlCharging;
            _cachedBatteryWatts = ioctlWatts;
            if (ioctlRemainingMwh > 0)
            {
                _cachedRemainingMwh = ioctlRemainingMwh;
                _cachedRemainingWh = Math.Round(ioctlRemainingMwh / 1000.0, 1);
            }
            if (ioctlVoltageVolts > 0)
            {
                _cachedVoltageVolts = ioctlVoltageVolts;
            }
        }

        try
        {
            using var searcher = new ManagementObjectSearcher(
                @"root\wmi",
                "SELECT Discharging, Charging, DischargeRate, ChargeRate, RemainingCapacity, Voltage FROM BatteryStatus");
            using var results = searcher.Get();
            double totalMwh = 0;
            foreach (ManagementBaseObject obj in results)
            {
                using (obj)
                {
                    _cachedHasBatteryWmi = true;
                    bool charging = obj["Charging"] is true;
                    bool discharging = obj["Discharging"] is true;
                    uint chargeMw = obj["ChargeRate"] is null ? 0u : Convert.ToUInt32(obj["ChargeRate"]);
                    uint dischargeMw = obj["DischargeRate"] is null ? 0u : Convert.ToUInt32(obj["DischargeRate"]);
                    uint capMwh = obj["RemainingCapacity"] is null ? 0u : Convert.ToUInt32(obj["RemainingCapacity"]);
                    uint voltageMv = obj["Voltage"] is null ? 0u : Convert.ToUInt32(obj["Voltage"]);

                    if (capMwh is > 0 and < 500000)
                    {
                        totalMwh += capMwh;
                    }
                    if (voltageMv is > 3000 and < 35000)
                    {
                        _cachedVoltageVolts = Math.Round(voltageMv / 1000.0, 2);
                    }

                    // If native IOCTL already proved negative signed discharge rate, never let WMI Charging=true override it
                    if (_cachedIsDischarging && (_cachedBatteryWatts ?? 0) > 0.35)
                    {
                        continue;
                    }

                    // Note: Some ACPI ECs set DischargeRate > 0 even if Discharging flag lags; prioritize any real discharge signal
                    if ((discharging || dischargeMw is > 350 and < 250000) && dischargeMw is > 0 and < 250000)
                    {
                        _cachedIsDischarging = true;
                        _cachedIsCharging = false;
                        _cachedBatteryWatts = Math.Round(dischargeMw / 1000.0, 1);
                    }
                    else if (discharging)
                    {
                        _cachedIsDischarging = true;
                        _cachedIsCharging = false;
                    }
                    else if (charging && chargeMw is > 0 and < 250000)
                    {
                        _cachedIsCharging = true;
                        _cachedIsDischarging = false;
                        _cachedBatteryWatts = Math.Round(chargeMw / 1000.0, 1);
                    }
                    else if (charging)
                    {
                        _cachedIsCharging = true;
                    }
                }
            }
            if (totalMwh > 0)
            {
                _cachedRemainingMwh = totalMwh;
                _cachedRemainingWh = Math.Round(totalMwh / 1000.0, 1);
            }
        }
        catch
        {
            // Ignore WMI battery telemetry errors on systems without Smart Battery WMI
        }

        _batteryCachedAtUtc = DateTime.UtcNow;
    }

    private static bool TryReadNativeBatteryStatusLocked(
        out bool isCharging,
        out bool isDischarging,
        out double? watts,
        out double remainingMwh,
        out double voltageVolts)
    {
        isCharging = false;
        isDischarging = false;
        watts = null;
        remainingMwh = 0;
        voltageVolts = 0;

        try
        {
            Guid battGuid = new("72631e54-78a4-11d0-bcf7-00aa00b7b32a");
            nint devInfo = SetupDiGetClassDevsBatt(ref battGuid, 0, 0, 0x12u);
            if (devInfo == 0 || devInfo == -1) return false;

            bool anyFound = false;
            double totalSignedMw = 0;
            bool hasSignedRate = false;

            try
            {
                var ifData = new SP_DEVICE_INTERFACE_DATA_BATT { cbSize = (uint)Marshal.SizeOf<SP_DEVICE_INTERFACE_DATA_BATT>() };
                for (uint idx = 0; SetupDiEnumDeviceInterfacesBatt(devInfo, 0, ref battGuid, idx, ref ifData); idx++)
                {
                    SetupDiGetDeviceInterfaceDetailBatt(devInfo, ref ifData, 0, 0, out uint reqSize, 0);
                    if (reqSize == 0) continue;

                    nint detailBuf = Marshal.AllocHGlobal((int)reqSize);
                    try
                    {
                        Marshal.WriteInt32(detailBuf, IntPtr.Size == 8 ? 8 : 6);
                        if (!SetupDiGetDeviceInterfaceDetailBatt(devInfo, ref ifData, detailBuf, reqSize, out _, 0)) continue;
                        string? devPath = Marshal.PtrToStringUni(detailBuf + 4);
                        if (string.IsNullOrWhiteSpace(devPath)) continue;

                        using var fh = CreateFileBatt(devPath, 0xC0000000u, 0x00000003u, 0, 3u, 0, 0);
                        if (fh.IsInvalid) continue;

                        uint wait = 0;
                        if (!DeviceIoControlBattTag(fh, 0x294040u, ref wait, 4u, out uint tag, 4u, out _, 0) || tag == 0) continue;

                        var bws = new BATTERY_WAIT_STATUS { BatteryTag = tag, Timeout = 0 };
                        if (!DeviceIoControlBattStatus(
                                fh,
                                0x29404Cu,
                                ref bws,
                                (uint)Marshal.SizeOf<BATTERY_WAIT_STATUS>(),
                                out BATTERY_STATUS st,
                                (uint)Marshal.SizeOf<BATTERY_STATUS>(),
                                out _,
                                0))
                        {
                            continue;
                        }

                        anyFound = true;
                        // PowerState bits: 0x01=POWER_ON_LINE, 0x02=DISCHARGING, 0x04=CHARGING
                        if ((st.PowerState & 0x02u) != 0) isDischarging = true;
                        if ((st.PowerState & 0x04u) != 0) isCharging = true;

                        if (st.Capacity is > 0 and < 500000)
                        {
                            remainingMwh += st.Capacity;
                        }
                        if (st.Voltage is > 3000 and < 35000)
                        {
                            voltageVolts = Math.Round(st.Voltage / 1000.0, 2);
                        }
                        // Signed Rate in mW: int.MinValue (0x80000000) means BATTERY_UNKNOWN_RATE
                        if (st.Rate != int.MinValue && Math.Abs((long)st.Rate) < 250000)
                        {
                            totalSignedMw += st.Rate;
                            hasSignedRate = true;
                        }
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(detailBuf);
                    }
                }
            }
            finally
            {
                SetupDiDestroyDeviceInfoListBatt(devInfo);
            }

            if (!anyFound) return false;

            if (hasSignedRate)
            {
                if (totalSignedMw < -350)
                {
                    isDischarging = true;
                    isCharging = false;
                    watts = Math.Round(Math.Abs(totalSignedMw) / 1000.0, 1);
                }
                else if (totalSignedMw > 350 && !isDischarging)
                {
                    isCharging = true;
                    isDischarging = false;
                    watts = Math.Round(totalSignedMw / 1000.0, 1);
                }
            }

            return true;
        }
        catch
        {
            return false;
        }
    }

    private void RefreshWmiCacheLocked(bool hasBattery)
    {
        if (!_brightnessProbedUnsupported || hasBattery)
        {
            _cachedBrightnessSupported = false;
            try
            {
                using var searcher = new ManagementObjectSearcher(@"root\wmi", "SELECT CurrentBrightness FROM WmiMonitorBrightness");
                using var results = searcher.Get();
                foreach (ManagementBaseObject obj in results)
                {
                    using (obj)
                    {
                        if (obj["CurrentBrightness"] is { } raw)
                        {
                            _cachedBrightnessSupported = true;
                            _cachedBrightnessPercent = Math.Clamp(Convert.ToInt32(raw), 0, 100);
                            break;
                        }
                    }
                }
            }
            catch
            {
                _cachedBrightnessSupported = false;
            }

            if (!hasBattery && !_cachedBrightnessSupported)
            {
                _brightnessProbedUnsupported = true;
            }
        }

        if (hasBattery && ((DateTime.UtcNow - _batteryHealthCachedAtUtc) > TimeSpan.FromSeconds(60) || _cachedDesignWh <= 0))
        {
            TryReadNativeBatteryHealthLocked();
            _batteryHealthCachedAtUtc = DateTime.UtcNow;
        }

        if (hasBattery && ((DateTime.UtcNow - _fullCapCachedAtUtc) > TimeSpan.FromSeconds(30) || _cachedFullWh <= 0))
        {
            try
            {
                using var fullSearcher = new ManagementObjectSearcher(
                    @"root\wmi",
                    "SELECT FullChargedCapacity FROM BatteryFullChargedCapacity");
                using var fullResults = fullSearcher.Get();
                double fullWh = 0;
                foreach (ManagementBaseObject obj in fullResults)
                {
                    using (obj)
                    {
                        uint mwh = obj["FullChargedCapacity"] is null ? 0u : Convert.ToUInt32(obj["FullChargedCapacity"]);
                        fullWh += mwh / 1000.0;
                    }
                }
                if (fullWh > 0)
                {
                    _cachedFullWh = Math.Round(fullWh, 1);
                }
                _fullCapCachedAtUtc = DateTime.UtcNow;
            }
            catch
            {
                // Ignore full capacity WMI fallback
            }
        }

        if (!_skipThermalZoneWmi)
        {
            try
            {
                using var tzSearcher = new ManagementObjectSearcher(@"root\CIMV2", "SELECT HighPrecisionTemperature FROM Win32_PerfFormattedData_Counters_ThermalZoneInformation");
                var rawReadings = new List<uint>();
                int hottestC = 0;
                foreach (ManagementBaseObject obj in tzSearcher.Get())
                {
                    using (obj)
                    {
                        if (obj["HighPrecisionTemperature"] is null) continue;
                        uint raw = Convert.ToUInt32(obj["HighPrecisionTemperature"]);
                        rawReadings.Add(raw);
                        if (raw is >= 2880 and <= 3950)
                        {
                            int c = (int)Math.Round(raw / 10.0 - 273.15);
                            if (c > hottestC) hottestC = c;
                        }
                    }
                }

                // Many desktop motherboards expose a single static ACPI ThermalZone stub (3010 = 27.85°C / 301 K)
                bool isSingleStaticStub = !hasBattery &&
                                          rawReadings.Count == 1 &&
                                          (rawReadings[0] == 3010 || rawReadings[0] == 2732);
                if (isSingleStaticStub)
                {
                    _cachedThermalZoneTempC = 0;
                    _skipThermalZoneWmi = true;
                }
                else if (hottestC > 0)
                {
                    _cachedThermalZoneTempC = hottestC;
                }
            }
            catch
            {
                // Ignore ThermalZone WMI fallback
            }
        }

        _wmiCachedAtUtc = DateTime.UtcNow;
    }

    private void PopulateAudioInfo(SystemControlState state, bool uiVisible)
    {
        lock (_audioLock)
        {
            if ((!uiVisible && _lastAudioQueryUtc != DateTime.MinValue) ||
                (DateTime.UtcNow - _lastAudioQueryUtc) < TimeSpan.FromSeconds(4))
            {
                state.VolumePercent = _cachedVolPct;
                state.IsMuted = _cachedIsMuted;
                return;
            }
        }

        try
        {
            var (vol, muted) = WithAudioEndpoint(ep =>
            {
                float scalar = 0.5f;
                bool isMuted = false;
                ep.GetMasterVolumeLevelScalar(out scalar);
                ep.GetMute(out isMuted);
                return (Math.Clamp((int)Math.Round(scalar * 100f), 0, 100), isMuted);
            });
            lock (_audioLock)
            {
                _cachedVolPct = vol;
                _cachedIsMuted = muted;
                _lastAudioQueryUtc = DateTime.UtcNow;
            }
            state.VolumePercent = vol;
            state.IsMuted = muted;
        }
        catch
        {
            // Keep defaults when no audio endpoint is active
        }
    }

    private T WithAudioEndpoint<T>(Func<IAudioEndpointVolume, T> action)
    {
        lock (_audioLock)
        {
            IMMDeviceEnumerator? enumerator = null;
            IMMDevice? device = null;
            IAudioEndpointVolume? endpoint = null;
            try
            {
                enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
                Marshal.ThrowExceptionForHR(enumerator.GetDefaultAudioEndpoint(0, 1, out device));
                Guid iid = typeof(IAudioEndpointVolume).GUID;
                Marshal.ThrowExceptionForHR(device.Activate(ref iid, 23, 0, out object raw));
                endpoint = (IAudioEndpointVolume)raw;
                return action(endpoint);
            }
            finally
            {
                if (endpoint is not null && Marshal.IsComObject(endpoint)) Marshal.ReleaseComObject(endpoint);
                if (device is not null && Marshal.IsComObject(device)) Marshal.ReleaseComObject(device);
                if (enumerator is not null && Marshal.IsComObject(enumerator)) Marshal.ReleaseComObject(enumerator);
            }
        }
    }

    private string ReadCpuBoostMode(bool isAcOnline)
    {
        RefreshCpuSchemeCacheIfNeeded(isAcOnline);
        return _cachedCpuBoostMode;
    }

    private void RefreshCpuSchemeCacheIfNeeded(bool isAcOnline)
    {
        if (isAcOnline == _cachedCpuIsAc && (DateTime.UtcNow - _lastCpuSchemeQueryUtc) < TimeSpan.FromSeconds(10))
        {
            return;
        }

        try
        {
            Guid scheme = GetActivePowerSchemeGuid();
            var sub = SubProcessor;

            var boostSetting = PerfBoostMode;
            uint rcBoost = isAcOnline
                ? PowerReadACValueIndex(0, ref scheme, ref sub, ref boostSetting, out uint idx)
                : PowerReadDCValueIndex(0, ref scheme, ref sub, ref boostSetting, out idx);

            var throttleMaxSetting = ProcThrottleMax;
            uint rcThrottleMax = isAcOnline
                ? PowerReadACValueIndex(0, ref scheme, ref sub, ref throttleMaxSetting, out uint throttleMaxVal)
                : PowerReadDCValueIndex(0, ref scheme, ref sub, ref throttleMaxSetting, out throttleMaxVal);

            uint? boostOpt = rcBoost == 0 ? idx : null;
            uint? throttleOpt = rcThrottleMax == 0 ? throttleMaxVal : null;
            _cachedCpuMaxProcessorStatePercent = rcThrottleMax == 0 ? (int)throttleMaxVal : 100;
            _cachedCpuBoostSuppressedByThrottleCap = CpuBoostPowerPolicy.IsBoostSuppressedByThrottleCap(boostOpt, throttleOpt);
            _cachedCpuBoostMode = CpuBoostPowerPolicy.ResolveEffectiveBoostMode(boostOpt, throttleOpt);

            var freqSetting = ProcFreqMax;
            uint rcFreq = isAcOnline
                ? PowerReadACValueIndex(0, ref scheme, ref sub, ref freqSetting, out uint freqVal)
                : PowerReadDCValueIndex(0, ref scheme, ref sub, ref freqSetting, out freqVal);
            _cachedCpuMaxFreqMhz = rcFreq == 0 ? (int)freqVal : 0;

            _cachedCpuIsAc = isAcOnline;
            _lastCpuSchemeQueryUtc = DateTime.UtcNow;
        }
        catch
        {
            _cachedCpuBoostMode = "aggressive";
            _cachedCpuMaxProcessorStatePercent = 100;
            _cachedCpuBoostSuppressedByThrottleCap = false;
            _cachedCpuMaxFreqMhz = 0;
        }
    }

    private static Guid GetActivePowerSchemeGuid()
    {
        uint rc = PowerGetActiveScheme(0, out nint ptr);
        if (rc != 0 || ptr == 0)
        {
            throw new InvalidOperationException($"无法读取当前 Windows 电源计划（错误码 {rc}）。");
        }

        try
        {
            return Marshal.PtrToStructure<Guid>(ptr);
        }
        finally
        {
            LocalFree(ptr);
        }
    }

    private static ulong FileTimeToUInt64(FILETIME ft) =>
        ((ulong)ft.dwHighDateTime << 32) | ft.dwLowDateTime;

    #region Native P/Invokes & CoreAudio COM

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
    private struct DEVMODEA
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string dmDeviceName;
        public ushort dmSpecVersion;
        public ushort dmDriverVersion;
        public ushort dmSize;
        public ushort dmDriverExtra;
        public uint dmFields;
        public int dmPositionX;
        public int dmPositionY;
        public uint dmDisplayOrientation;
        public uint dmDisplayFixedOutput;
        public short dmColor;
        public short dmDuplex;
        public short dmYResolution;
        public short dmTTOption;
        public short dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string dmFormName;
        public ushort dmLogPixels;
        public uint dmBitsPerPel;
        public uint dmPelsWidth;
        public uint dmPelsHeight;
        public uint dmDisplayFlags;
        public uint dmDisplayFrequency;
        public uint dmICMMethod;
        public uint dmICMIntent;
        public uint dmMediaType;
        public uint dmDitherType;
        public uint dmReserved1;
        public uint dmReserved2;
        public uint dmPanningWidth;
        public uint dmPanningHeight;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FILETIME
    {
        public uint dwLowDateTime;
        public uint dwHighDateTime;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SYSTEM_POWER_STATUS
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public int BatteryLifeTime;
        public int BatteryFullLifeTime;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_LUID
    {
        public uint LowPart;
        public int HighPart;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_RATIONAL
    {
        public uint Numerator;
        public uint Denominator;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_2DREGION
    {
        public uint cx;
        public uint cy;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_PATH_SOURCE_INFO
    {
        public DISPLAYCONFIG_LUID adapterId;
        public uint id;
        public uint modeInfoIdx;
        public uint statusFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_PATH_TARGET_INFO
    {
        public DISPLAYCONFIG_LUID adapterId;
        public uint id;
        public uint modeInfoIdx;
        public uint outputTechnology;
        public uint rotation;
        public uint scaling;
        public DISPLAYCONFIG_RATIONAL refreshRate;
        public uint scanLineOrdering;
        public int targetAvailable;
        public uint statusFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_PATH_INFO
    {
        public DISPLAYCONFIG_PATH_SOURCE_INFO sourceInfo;
        public DISPLAYCONFIG_PATH_TARGET_INFO targetInfo;
        public uint flags;
    }

    [StructLayout(LayoutKind.Explicit, Size = 64)]
    private struct DISPLAYCONFIG_MODE_INFO
    {
        [FieldOffset(0)] public uint infoType;
        [FieldOffset(4)] public uint id;
        [FieldOffset(8)] public DISPLAYCONFIG_LUID adapterId;
        // Source mode union (infoType == 1)
        [FieldOffset(16)] public uint sourceWidth;
        [FieldOffset(20)] public uint sourceHeight;
        [FieldOffset(24)] public uint sourcePixelFormat;
        [FieldOffset(28)] public int sourcePosX;
        [FieldOffset(32)] public int sourcePosY;
        // Target mode union (infoType == 2)
        [FieldOffset(16)] public ulong pixelRate;
        [FieldOffset(24)] public DISPLAYCONFIG_RATIONAL hSyncFreq;
        [FieldOffset(32)] public DISPLAYCONFIG_RATIONAL vSyncFreq;
        [FieldOffset(40)] public DISPLAYCONFIG_2DREGION activeSize;
        [FieldOffset(48)] public DISPLAYCONFIG_2DREGION totalSize;
        [FieldOffset(56)] public uint videoStandard;
        [FieldOffset(60)] public uint scanLineOrdering;
    }

    [DllImport("user32.dll")]
    private static extern int GetDisplayConfigBufferSizes(
        uint flags,
        out uint numPathArrayElements,
        out uint numModeInfoArrayElements);

    [DllImport("user32.dll")]
    private static extern int QueryDisplayConfig(
        uint flags,
        ref uint numPathArrayElements,
        [Out] DISPLAYCONFIG_PATH_INFO[] pathArray,
        ref uint numModeInfoArrayElements,
        [Out] DISPLAYCONFIG_MODE_INFO[] modeInfoArray,
        nint currentTopologyId);

    [DllImport("user32.dll")]
    private static extern int SetDisplayConfig(
        uint numPathArrayElements,
        [In] DISPLAYCONFIG_PATH_INFO[]? pathArray,
        uint numModeInfoArrayElements,
        [In] DISPLAYCONFIG_MODE_INFO[]? modeInfoArray,
        uint flags);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DISPLAY_DEVICEW
    {
        public int cb;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceString;
        public int StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceID;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceKey;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumDisplayDevicesW(string? lpDevice, uint iDevNum, ref DISPLAY_DEVICEW lpDisplayDevice, uint dwFlags);

    [DllImport("user32.dll", CharSet = CharSet.Ansi)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumDisplaySettingsA(string? lpszDeviceName, int iModeNum, ref DEVMODEA lpDevMode);

    [DllImport("user32.dll", CharSet = CharSet.Ansi)]
    private static extern int ChangeDisplaySettingsExA(
        string? lpszDeviceName,
        ref DEVMODEA lpDevMode,
        nint hwnd,
        uint dwFlags,
        nint lParam);

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemTimes(out FILETIME lpIdleTime, out FILETIME lpKernelTime, out FILETIME lpUserTime);

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS lpSystemPowerStatus);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

    [DllImport("kernel32.dll")]
    private static extern nint LocalFree(nint hMem);

    [DllImport("powrprof.dll")]
    private static extern uint PowerGetActiveScheme(nint UserRootPowerKey, out nint ActivePolicyGuid);

    [DllImport("powrprof.dll")]
    private static extern uint PowerReadACValueIndex(
        nint RootPowerKey,
        ref Guid SchemeGuid,
        ref Guid SubGroupOfPowerSettingsGuid,
        ref Guid PowerSettingGuid,
        out uint AcValueIndex);

    [DllImport("powrprof.dll")]
    private static extern uint PowerReadDCValueIndex(
        nint RootPowerKey,
        ref Guid SchemeGuid,
        ref Guid SubGroupOfPowerSettingsGuid,
        ref Guid PowerSettingGuid,
        out uint DcValueIndex);

    [DllImport("powrprof.dll")]
    private static extern uint PowerWriteACValueIndex(
        nint RootPowerKey,
        ref Guid SchemeGuid,
        ref Guid SubGroupOfPowerSettingsGuid,
        ref Guid PowerSettingGuid,
        uint AcValueIndex);

    [DllImport("powrprof.dll")]
    private static extern uint PowerWriteDCValueIndex(
        nint RootPowerKey,
        ref Guid SchemeGuid,
        ref Guid SubGroupOfPowerSettingsGuid,
        ref Guid PowerSettingGuid,
        uint DcValueIndex);

    [DllImport("powrprof.dll")]
    private static extern uint PowerSetActiveScheme(nint UserRootPowerKey, ref Guid SchemeGuid);

    [DllImport("powrprof.dll")]
    private static extern uint PowerSetActiveOverlayScheme([In] ref Guid OverlaySchemeGuid);

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class MMDeviceEnumeratorComObject { }

    [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        int NotImpl1();
        [PreserveSig]
        int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice ppDevice);
    }

    [Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [PreserveSig]
        int Activate(ref Guid iid, int dwClsCtx, nint pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
    }

    [Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume
    {
        int RegisterControlChangeNotify(nint pNotify);
        int UnregisterControlChangeNotify(nint pNotify);
        int GetChannelCount(out uint pnChannelCount);
        int SetMasterVolumeLevel(float fLevelDB, ref Guid pguidEventContext);
        [PreserveSig]
        int SetMasterVolumeLevelScalar(float fLevel, ref Guid pguidEventContext);
        int GetMasterVolumeLevel(out float pfLevelDB);
        [PreserveSig]
        int GetMasterVolumeLevelScalar(out float pfLevel);
        int SetChannelVolumeLevel(uint nChannel, float fLevelDB, ref Guid pguidEventContext);
        int SetChannelVolumeLevelScalar(uint nChannel, float fLevel, ref Guid pguidEventContext);
        int GetChannelVolumeLevel(uint nChannel, out float pfLevelDB);
        int GetChannelVolumeLevelScalar(uint nChannel, out float pfLevel);
        [PreserveSig]
        int SetMute([MarshalAs(UnmanagedType.Bool)] bool bMute, ref Guid pguidEventContext);
        [PreserveSig]
        int GetMute([MarshalAs(UnmanagedType.Bool)] out bool pbMute);
    }

    public (bool Ok, string Message) RebootToUefiFirmware()
    {
        try
        {
            bool elevated = Win32Interop.IsCurrentProcessElevated();
            var psi = new ProcessStartInfo("shutdown.exe", "/r /fw /t 0")
            {
                UseShellExecute = !elevated,
                CreateNoWindow = elevated,
                Verb = elevated ? string.Empty : "runas"
            };
            Process.Start(psi);
            return (true, "正在重启进入 BIOS（请在 Main → Battery Full Charge Settings 设置 80% 限充）");
        }
        catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            return (false, "已取消重启进入 BIOS");
        }
        catch (Exception ex)
        {
            return (false, $"无法调用 UEFI 重启：{ex.Message}");
        }
    }

    private void TryReadNativeBatteryHealthLocked()
    {
        try
        {
            Guid battGuid = new("72631e54-78a4-11d0-bcf7-00aa00b7b32a");
            nint devInfo = SetupDiGetClassDevsBatt(ref battGuid, 0, 0, 0x12u);
            if (devInfo == 0 || devInfo == -1) return;

            try
            {
                double totalDesignWh = 0;
                double totalFullWh = 0;
                int maxCycles = 0;
                string chemistry = string.Empty;

                var ifData = new SP_DEVICE_INTERFACE_DATA_BATT { cbSize = (uint)Marshal.SizeOf<SP_DEVICE_INTERFACE_DATA_BATT>() };
                for (uint idx = 0; SetupDiEnumDeviceInterfacesBatt(devInfo, 0, ref battGuid, idx, ref ifData); idx++)
                {
                    SetupDiGetDeviceInterfaceDetailBatt(devInfo, ref ifData, 0, 0, out uint reqSize, 0);
                    if (reqSize == 0) continue;

                    nint detailBuf = Marshal.AllocHGlobal((int)reqSize);
                    try
                    {
                        Marshal.WriteInt32(detailBuf, IntPtr.Size == 8 ? 8 : 6);
                        if (!SetupDiGetDeviceInterfaceDetailBatt(devInfo, ref ifData, detailBuf, reqSize, out _, 0)) continue;
                        string? devPath = Marshal.PtrToStringUni(detailBuf + 4);
                        if (string.IsNullOrWhiteSpace(devPath)) continue;

                        using var fh = CreateFileBatt(devPath, 0xC0000000u, 0x00000003u, 0, 3u, 0, 0);
                        if (fh.IsInvalid) continue;

                        uint wait = 0;
                        if (!DeviceIoControlBattTag(fh, 0x294040u, ref wait, 4u, out uint tag, 4u, out _, 0) || tag == 0) continue;

                        var query = new BATTERY_QUERY_INFORMATION { BatteryTag = tag, InformationLevel = 0 };
                        if (!DeviceIoControlBattInfo(
                                fh,
                                0x294044u,
                                ref query,
                                (uint)Marshal.SizeOf<BATTERY_QUERY_INFORMATION>(),
                                out BATTERY_INFORMATION info,
                                (uint)Marshal.SizeOf<BATTERY_INFORMATION>(),
                                out _,
                                0))
                        {
                            continue;
                        }

                        if (info.DesignedCapacity is > 1000 and < 500000)
                        {
                            totalDesignWh += info.DesignedCapacity / 1000.0;
                        }
                        if (info.FullChargedCapacity is > 1000 and < 500000)
                        {
                            totalFullWh += info.FullChargedCapacity / 1000.0;
                        }
                        if (info.CycleCount < 100000 && (int)info.CycleCount > maxCycles)
                        {
                            maxCycles = (int)info.CycleCount;
                        }
                        if (string.IsNullOrEmpty(chemistry) && info.Chemistry != 0)
                        {
                            byte[] ch = BitConverter.GetBytes(info.Chemistry);
                            string rawChem = System.Text.Encoding.ASCII.GetString(ch).Trim('\0', ' ');
                            if (!string.IsNullOrWhiteSpace(rawChem))
                            {
                                chemistry = rawChem.Equals("LION", StringComparison.OrdinalIgnoreCase) ? "Li-Ion"
                                    : rawChem.Equals("LiP", StringComparison.OrdinalIgnoreCase) ? "Li-Po"
                                    : rawChem;
                            }
                        }
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(detailBuf);
                    }
                }

                if (totalDesignWh > 0) _cachedDesignWh = Math.Round(totalDesignWh, 1);
                if (totalFullWh > 0) _cachedFullWh = Math.Round(totalFullWh, 1);
                _cachedCycleCount = maxCycles;
                if (!string.IsNullOrEmpty(chemistry)) _cachedBatteryChemistry = chemistry;
            }
            finally
            {
                SetupDiDestroyDeviceInfoListBatt(devInfo);
            }
        }
        catch
        {
            // Ignore IOCTL battery health read failures on desktops/VMs
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SP_DEVICE_INTERFACE_DATA_BATT
    {
        public uint cbSize;
        public Guid InterfaceClassGuid;
        public uint Flags;
        public nint Reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BATTERY_QUERY_INFORMATION
    {
        public uint BatteryTag;
        public int InformationLevel;
        public uint AtRate;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BATTERY_INFORMATION
    {
        public uint Capabilities;
        public byte Technology;
        public byte Reserved0;
        public byte Reserved1;
        public byte Reserved2;
        public uint Chemistry;
        public uint DesignedCapacity;
        public uint FullChargedCapacity;
        public uint DefaultAlert1;
        public uint DefaultAlert2;
        public uint CriticalBias;
        public uint CycleCount;
    }

    [DllImport("setupapi.dll", EntryPoint = "SetupDiGetClassDevsW", SetLastError = true)]
    private static extern nint SetupDiGetClassDevsBatt(ref Guid classGuid, nint enumerator, nint hwndParent, uint flags);

    [DllImport("setupapi.dll", EntryPoint = "SetupDiEnumDeviceInterfaces", SetLastError = true)]
    private static extern bool SetupDiEnumDeviceInterfacesBatt(nint deviceInfoSet, nint deviceInfoData, ref Guid interfaceClassGuid, uint memberIndex, ref SP_DEVICE_INTERFACE_DATA_BATT deviceInterfaceData);

    [DllImport("setupapi.dll", EntryPoint = "SetupDiGetDeviceInterfaceDetailW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SetupDiGetDeviceInterfaceDetailBatt(nint deviceInfoSet, ref SP_DEVICE_INTERFACE_DATA_BATT deviceInterfaceData, nint detailBuf, uint detailBufSize, out uint requiredSize, nint deviceInfoData);

    [DllImport("setupapi.dll", EntryPoint = "SetupDiDestroyDeviceInfoList", SetLastError = true)]
    private static extern bool SetupDiDestroyDeviceInfoListBatt(nint deviceInfoSet);

    [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFileBatt(string fileName, uint desiredAccess, uint shareMode, nint securityAttributes, uint creationDisposition, uint flagsAndAttributes, nint templateFile);

    [DllImport("kernel32.dll", EntryPoint = "DeviceIoControl", SetLastError = true)]
    private static extern bool DeviceIoControlBattTag(SafeFileHandle hDevice, uint ioControlCode, ref uint inBuf, uint inSize, out uint outBuf, uint outSize, out uint bytesReturned, nint overlapped);

    [StructLayout(LayoutKind.Sequential)]
    private struct BATTERY_WAIT_STATUS
    {
        public uint BatteryTag;
        public uint Timeout;
        public uint PowerState;
        public uint LowCapacity;
        public uint HighCapacity;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BATTERY_STATUS
    {
        public uint PowerState;
        public uint Capacity;
        public uint Voltage;
        public int Rate;
    }

    [DllImport("kernel32.dll", EntryPoint = "DeviceIoControl", SetLastError = true)]
    private static extern bool DeviceIoControlBattInfo(SafeFileHandle hDevice, uint ioControlCode, ref BATTERY_QUERY_INFORMATION inBuf, uint inSize, out BATTERY_INFORMATION outBuf, uint outSize, out uint bytesReturned, nint overlapped);

    [DllImport("kernel32.dll", EntryPoint = "DeviceIoControl", SetLastError = true)]
    private static extern bool DeviceIoControlBattStatus(SafeFileHandle hDevice, uint ioControlCode, ref BATTERY_WAIT_STATUS inBuf, uint inSize, out BATTERY_STATUS outBuf, uint outSize, out uint bytesReturned, nint overlapped);

    #endregion
}

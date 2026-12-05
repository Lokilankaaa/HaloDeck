using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using HaloDeck.Core.Injection;

namespace HaloDeck.App.Native;

public sealed class AmdTelemetrySnapshot
{
    public bool Available { get; set; }
    public string AdapterLabel { get; set; } = "AMD Radeon 8060S";
    public int GpuUsagePercent { get; set; }
    public int GfxClockMhz { get; set; }
    public int MemClockMhz { get; set; }
    public int SocClockMhz { get; set; }
    public int CpuClockMhz { get; set; }
    public int ApuPowerWatts { get; set; }
    public int GpuTempC { get; set; }
    public int SocTempC { get; set; }
    public int CpuTempC { get; set; }
    public bool CpuTempDirect { get; set; }
    public int VramUsedMb { get; set; }
    public int VramTotalMb { get; set; }
    public int SharedVramUsedMb { get; set; }
    public int SharedVramTotalMb { get; set; }
}

/// <summary>
/// User-mode AMD ADL2 + DXGI + Windows GPU Adapter Memory telemetry provider (zero admin privileges).
/// Maintains a 60-sample circular history buffer for live monitor sparklines.
/// </summary>
public sealed class AmdGpuTelemetryService : IDisposable
{
    private const int AdlOk = 0;
    private const int HistoryCapacity = 60;
    private static readonly Guid IidDxgiFactory1 = new("770aae78-f26f-4dba-a829-253c83d1b387");

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate nint AdlMainMallocCallback(int size);

    [DllImport("atiadlxx.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern int ADL2_Main_Control_Create(AdlMainMallocCallback callback, int iEnumConnectedAdapters, out nint context);

    [DllImport("atiadlxx.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern int ADL2_Main_Control_Destroy(nint context);

    [DllImport("atiadlxx.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern int ADL2_Adapter_NumberOfAdapters_Get(nint context, out int lpNumAdapters);

    [DllImport("atiadlxx.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern int ADL2_Adapter_DedicatedVRAMUsage_Get(nint context, int iAdapterIndex, out int lpVRAMUsage);

    [DllImport("atiadlxx.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern int ADL2_New_QueryPMLogData_Get(nint context, int iAdapterIndex, ref ADLPMLogDataOutput lpDataOutput);

    [DllImport("dxgi.dll", ExactSpelling = true)]
    private static extern int CreateDXGIFactory1(in Guid riid, out IntPtr ppFactory);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int EnumAdapters1Delegate(IntPtr factory, uint adapterIndex, out IntPtr adapter);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetDesc1Delegate(IntPtr adapter, out DXGI_ADAPTER_DESC1 desc);

    [StructLayout(LayoutKind.Sequential)]
    private struct LUID
    {
        public uint LowPart;
        public int HighPart;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DXGI_ADAPTER_DESC1
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string Description;
        public uint VendorId;
        public uint DeviceId;
        public uint SubSysId;
        public uint Revision;
        public nuint DedicatedVideoMemory;
        public nuint DedicatedSystemMemory;
        public nuint SharedSystemMemory;
        public LUID AdapterLuid;
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ADLSingleSensorData
    {
        public int supported;
        public int value;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ADLPMLogDataOutput
    {
        public int size;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 256)]
        public ADLSingleSensorData[] sensors;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NvmlUtilization
    {
        public uint gpu;
        public uint memory;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NvmlMemory
    {
        public ulong total;
        public ulong free;
        public ulong used;
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int NvmlInitV2Delegate();

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int NvmlShutdownDelegate();

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int NvmlDeviceGetCountV2Delegate(out uint deviceCount);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int NvmlDeviceGetHandleByIndexV2Delegate(uint index, out nint device);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int NvmlDeviceGetNameDelegate(nint device, [Out] byte[] name, uint length);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int NvmlDeviceGetTemperatureDelegate(nint device, uint sensorType, out uint temp);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int NvmlDeviceGetUtilizationRatesDelegate(nint device, out NvmlUtilization utilization);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int NvmlDeviceGetClockInfoDelegate(nint device, uint clockType, out uint clock);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int NvmlDeviceGetPowerUsageDelegate(nint device, out uint powerMw);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int NvmlDeviceGetMemoryInfoDelegate(nint device, out NvmlMemory memory);

    private static readonly AdlMainMallocCallback AllocDelegate = size => Marshal.AllocHGlobal(Math.Max(4, size));

    private readonly object _lock = new();
    private nint _context;
    private int _adapterIndex;
    private bool _adlAvailable;
    private bool _disposed;

    private nint _nvmlLib;
    private nint _nvmlDevice;
    private bool _nvmlAvailable;
    private NvmlShutdownDelegate? _nvmlShutdown;
    private NvmlDeviceGetTemperatureDelegate? _nvmlGetTemp;
    private NvmlDeviceGetUtilizationRatesDelegate? _nvmlGetUtil;
    private NvmlDeviceGetClockInfoDelegate? _nvmlGetClock;
    private NvmlDeviceGetPowerUsageDelegate? _nvmlGetPower;
    private NvmlDeviceGetMemoryInfoDelegate? _nvmlGetMem;

    private string _dxgiAdapterLabel = "AMD Radeon Graphics";
    private GpuVendor _dxgiVendor = GpuVendor.Unknown;
    private string? _dxgiLuidPrefix;
    private int _dxgiDedicatedTotalMb;
    private int _dxgiSharedTotalMb;

    public string AdapterLabel => _dxgiAdapterLabel;

    private PerformanceCounter? _vramDedicatedCounter;
    private PerformanceCounter? _vramSharedCounter;
    private DateTime _lastCounterInitUtc = DateTime.MinValue;
    private DateTime _lastVramPerfSampleUtc = DateTime.MinValue;
    private int _cachedPerfDedicatedMb;
    private int _cachedPerfSharedMb;

    private readonly List<int> _apuWattsHistory = new(HistoryCapacity);
    private readonly List<int> _gpuUsageHistory = new(HistoryCapacity);
    private readonly List<int> _cpuUsageHistory = new(HistoryCapacity);
    private readonly List<int> _tempHistory = new(HistoryCapacity);
    private readonly List<int> _fpsHistory = new(HistoryCapacity);
    private DateTime _lastHistorySampleUtc = DateTime.MinValue;

    public AmdGpuTelemetryService()
    {
        TryInitializeDxgiAdapterMetadata();
        if (_dxgiVendor == GpuVendor.Nvidia)
        {
            TryInitializeNvml();
        }
        else
        {
            TryInitializeAdl();
            if (!_adlAvailable)
            {
                TryInitializeNvml();
            }
        }
    }

    private void TryInitializeDxgiAdapterMetadata()
    {
        IntPtr factoryPtr = IntPtr.Zero;
        try
        {
            if (CreateDXGIFactory1(in IidDxgiFactory1, out factoryPtr) < 0 || factoryPtr == IntPtr.Zero)
            {
                return;
            }

            IntPtr vtable = Marshal.ReadIntPtr(factoryPtr);
            var enumAdapters1 = Marshal.GetDelegateForFunctionPointer<EnumAdapters1Delegate>(Marshal.ReadIntPtr(vtable, 12 * IntPtr.Size));

            var candidates = new List<(GpuAdapterProfile Profile, LUID Luid)>();

            for (uint idx = 0; idx < 8; idx++)
            {
                if (enumAdapters1(factoryPtr, idx, out IntPtr adapterPtr) < 0 || adapterPtr == IntPtr.Zero)
                {
                    break;
                }

                try
                {
                    IntPtr aVtable = Marshal.ReadIntPtr(adapterPtr);
                    var getDesc1 = Marshal.GetDelegateForFunctionPointer<GetDesc1Delegate>(Marshal.ReadIntPtr(aVtable, 10 * IntPtr.Size));
                    if (getDesc1(adapterPtr, out var desc) >= 0 && (desc.Flags & 2) == 0)
                    {
                        int dedicatedMb = (int)Math.Round(desc.DedicatedVideoMemory / (1024.0 * 1024.0));
                        int sharedMb = (int)Math.Round(desc.SharedSystemMemory / (1024.0 * 1024.0));
                        var profile = DxgiVramDetector.ClassifyGpu(desc.VendorId, desc.DeviceId, desc.Description, dedicatedMb, sharedMb);
                        candidates.Add((profile, desc.AdapterLuid));
                    }
                }
                finally
                {
                    Marshal.Release(adapterPtr);
                }
            }

            var selected = DxgiVramDetector.SelectPrimaryAdapter(candidates.Select(c => c.Profile));
            if (selected is not null)
            {
                var matched = candidates.FirstOrDefault(c => ReferenceEquals(c.Profile, selected));
                if (!string.IsNullOrWhiteSpace(selected.Description))
                {
                    _dxgiAdapterLabel = selected.Description;
                }
                _dxgiVendor = selected.Vendor;
                _dxgiDedicatedTotalMb = selected.DedicatedVramMb;
                _dxgiSharedTotalMb = selected.SharedSystemMemoryMb;
                if (selected.DedicatedVramMb > 0)
                {
                    _dxgiLuidPrefix = $"luid_0x{unchecked((uint)matched.Luid.HighPart):X8}_0x{matched.Luid.LowPart:X8}_";
                }
            }
        }
        catch
        {
            // Keep default DXGI metadata
        }
        finally
        {
            if (factoryPtr != IntPtr.Zero)
            {
                try { Marshal.Release(factoryPtr); } catch { }
            }
        }
    }

    private void EnsureVramCountersInitialized()
    {
        if (_vramDedicatedCounter is not null) return;
        if ((DateTime.UtcNow - _lastCounterInitUtc) < TimeSpan.FromSeconds(10)) return;
        _lastCounterInitUtc = DateTime.UtcNow;

        try
        {
            var cat = new PerformanceCounterCategory("GPU Adapter Memory");
            string[] instances = cat.GetInstanceNames();
            if (instances.Length == 0) return;

            string? chosen = null;
            if (!string.IsNullOrEmpty(_dxgiLuidPrefix))
            {
                chosen = instances.FirstOrDefault(i => i.StartsWith(_dxgiLuidPrefix, StringComparison.OrdinalIgnoreCase));
            }

            chosen ??= instances.FirstOrDefault(i => i.EndsWith("_phys_0", StringComparison.OrdinalIgnoreCase)) ?? instances[0];
            _vramDedicatedCounter = new PerformanceCounter("GPU Adapter Memory", "Dedicated Usage", chosen, readOnly: true);
            _vramSharedCounter = new PerformanceCounter("GPU Adapter Memory", "Shared Usage", chosen, readOnly: true);
            // Warm up initial values
            _vramDedicatedCounter.NextValue();
            _vramSharedCounter.NextValue();
        }
        catch
        {
            DisposeVramCounters();
        }
    }

    private void DisposeVramCounters()
    {
        try { _vramDedicatedCounter?.Dispose(); } catch { }
        try { _vramSharedCounter?.Dispose(); } catch { }
        _vramDedicatedCounter = null;
        _vramSharedCounter = null;
    }

    private void TryInitializeAdl()
    {
        try
        {
            if (!NativeLibrary.TryLoad("atiadlxx.dll", out _))
            {
                return;
            }

            if (ADL2_Main_Control_Create(AllocDelegate, 1, out _context) != AdlOk || _context == 0)
            {
                _context = 0;
                return;
            }

            int count = 0;
            if (ADL2_Adapter_NumberOfAdapters_Get(_context, out count) != AdlOk || count <= 0)
            {
                count = 1;
            }

            // Pick the first adapter reporting live sensors
            for (int i = 0; i < Math.Min(count, 8); i++)
            {
                var log = new ADLPMLogDataOutput { sensors = new ADLSingleSensorData[256] };
                log.size = Marshal.SizeOf<ADLPMLogDataOutput>();
                if (ADL2_New_QueryPMLogData_Get(_context, i, ref log) == AdlOk &&
                    (log.sensors[1].supported != 0 || log.sensors[19].supported != 0 || log.sensors[23].supported != 0))
                {
                    _adapterIndex = i;
                    _adlAvailable = true;
                    return;
                }
            }

            // Fallback to adapter 0 if present
            _adapterIndex = 0;
            _adlAvailable = true;
        }
        catch
        {
            _adlAvailable = false;
            _context = 0;
        }
    }

    private void TryInitializeNvml()
    {
        try
        {
            nint lib = 0;
            if (!NativeLibrary.TryLoad("nvml.dll", out lib))
            {
                string nvsmiDll = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                    "NVIDIA Corporation",
                    "NVSMI",
                    "nvml.dll");
                if (!File.Exists(nvsmiDll) || !NativeLibrary.TryLoad(nvsmiDll, out lib))
                {
                    return;
                }
            }

            if (!NativeLibrary.TryGetExport(lib, "nvmlInit_v2", out nint pInit) ||
                !NativeLibrary.TryGetExport(lib, "nvmlShutdown", out nint pShutdown) ||
                !NativeLibrary.TryGetExport(lib, "nvmlDeviceGetCount_v2", out nint pGetCount) ||
                !NativeLibrary.TryGetExport(lib, "nvmlDeviceGetHandleByIndex_v2", out nint pGetHandle) ||
                !NativeLibrary.TryGetExport(lib, "nvmlDeviceGetTemperature", out nint pGetTemp) ||
                !NativeLibrary.TryGetExport(lib, "nvmlDeviceGetUtilizationRates", out nint pGetUtil) ||
                !NativeLibrary.TryGetExport(lib, "nvmlDeviceGetClockInfo", out nint pGetClock))
            {
                NativeLibrary.Free(lib);
                return;
            }

            var initFn = Marshal.GetDelegateForFunctionPointer<NvmlInitV2Delegate>(pInit);
            if (initFn() != 0)
            {
                NativeLibrary.Free(lib);
                return;
            }

            var shutdownFn = Marshal.GetDelegateForFunctionPointer<NvmlShutdownDelegate>(pShutdown);
            var getCountFn = Marshal.GetDelegateForFunctionPointer<NvmlDeviceGetCountV2Delegate>(pGetCount);
            var getHandleFn = Marshal.GetDelegateForFunctionPointer<NvmlDeviceGetHandleByIndexV2Delegate>(pGetHandle);

            if (getCountFn(out uint devCount) != 0 || devCount == 0)
            {
                try { shutdownFn(); } catch { }
                NativeLibrary.Free(lib);
                return;
            }

            nint chosenDev = 0;
            NvmlDeviceGetNameDelegate? getNameFn = NativeLibrary.TryGetExport(lib, "nvmlDeviceGetName", out nint pGetName)
                ? Marshal.GetDelegateForFunctionPointer<NvmlDeviceGetNameDelegate>(pGetName)
                : null;

            for (uint i = 0; i < Math.Min(devCount, 4u); i++)
            {
                if (getHandleFn(i, out nint dev) != 0 || dev == 0) continue;
                if (chosenDev == 0) chosenDev = dev;
                if (getNameFn is not null && !string.IsNullOrWhiteSpace(_dxgiAdapterLabel))
                {
                    var buf = new byte[128];
                    if (getNameFn(dev, buf, (uint)buf.Length) == 0)
                    {
                        int nul = Array.IndexOf(buf, (byte)0);
                        string nvName = Encoding.UTF8.GetString(buf, 0, nul >= 0 ? nul : buf.Length).Trim();
                        if (!string.IsNullOrWhiteSpace(nvName) &&
                            _dxgiAdapterLabel.Contains(nvName, StringComparison.OrdinalIgnoreCase))
                        {
                            chosenDev = dev;
                            break;
                        }
                    }
                }
            }

            if (chosenDev == 0)
            {
                try { shutdownFn(); } catch { }
                NativeLibrary.Free(lib);
                return;
            }

            _nvmlLib = lib;
            _nvmlDevice = chosenDev;
            _nvmlShutdown = shutdownFn;
            _nvmlGetTemp = Marshal.GetDelegateForFunctionPointer<NvmlDeviceGetTemperatureDelegate>(pGetTemp);
            _nvmlGetUtil = Marshal.GetDelegateForFunctionPointer<NvmlDeviceGetUtilizationRatesDelegate>(pGetUtil);
            _nvmlGetClock = Marshal.GetDelegateForFunctionPointer<NvmlDeviceGetClockInfoDelegate>(pGetClock);
            if (NativeLibrary.TryGetExport(lib, "nvmlDeviceGetPowerUsage", out nint pGetPower))
            {
                _nvmlGetPower = Marshal.GetDelegateForFunctionPointer<NvmlDeviceGetPowerUsageDelegate>(pGetPower);
            }
            if (NativeLibrary.TryGetExport(lib, "nvmlDeviceGetMemoryInfo", out nint pGetMem))
            {
                _nvmlGetMem = Marshal.GetDelegateForFunctionPointer<NvmlDeviceGetMemoryInfoDelegate>(pGetMem);
            }
            _nvmlAvailable = true;
        }
        catch
        {
            _nvmlAvailable = false;
            _nvmlDevice = 0;
        }
    }

    public AmdTelemetrySnapshot Sample()
    {
        var snap = new AmdTelemetrySnapshot
        {
            Available = _adlAvailable || _nvmlAvailable,
            AdapterLabel = _dxgiAdapterLabel,
            VramTotalMb = _dxgiDedicatedTotalMb,
            SharedVramTotalMb = _dxgiSharedTotalMb
        };
        lock (_lock)
        {
            if (_disposed) return snap;

            try
            {
                if ((DateTime.UtcNow - _lastVramPerfSampleUtc) >= TimeSpan.FromMilliseconds(850))
                {
                    _lastVramPerfSampleUtc = DateTime.UtcNow;
                    EnsureVramCountersInitialized();
                    if (_vramDedicatedCounter is not null && _vramSharedCounter is not null)
                    {
                        float dedBytes = _vramDedicatedCounter.NextValue();
                        float shBytes = _vramSharedCounter.NextValue();
                        _cachedPerfDedicatedMb = Math.Max(0, (int)Math.Round(dedBytes / (1024.0 * 1024.0)));
                        _cachedPerfSharedMb = Math.Max(0, (int)Math.Round(shBytes / (1024.0 * 1024.0)));
                    }
                }
            }
            catch
            {
                DisposeVramCounters();
            }

            if (_adlAvailable)
            {
                try
                {
                    var log = new ADLPMLogDataOutput { sensors = new ADLSingleSensorData[256] };
                    log.size = Marshal.SizeOf<ADLPMLogDataOutput>();
                    if (ADL2_New_QueryPMLogData_Get(_context, _adapterIndex, ref log) == AdlOk && log.sensors is { Length: >= 36 })
                    {
                        snap.GfxClockMhz = ReadSensor(log.sensors, 1);
                        snap.MemClockMhz = ReadSensor(log.sensors, 2);
                        snap.SocClockMhz = ReadSensor(log.sensors, 3);
                        snap.GpuUsagePercent = Math.Clamp(ReadSensor(log.sensors, 19), 0, 100);
                        snap.ApuPowerWatts = Math.Max(0, ReadSensor(log.sensors, 23));
                        snap.GpuTempC = ReadSensor(log.sensors, 28);
                        snap.SocTempC = ReadSensor(log.sensors, 29);
                        int cpuTempRaw = ReadSensor(log.sensors, 32);
                        snap.CpuTempDirect = cpuTempRaw > 0;
                        snap.CpuTempC = cpuTempRaw > 0 ? cpuTempRaw : snap.SocTempC;
                        snap.CpuClockMhz = ReadSensor(log.sensors, 34);
                    }

                    if (ADL2_Adapter_DedicatedVRAMUsage_Get(_context, _adapterIndex, out int vramMb) == AdlOk && vramMb >= 0)
                    {
                        snap.VramUsedMb = vramMb;
                    }
                }
                catch
                {
                    // Keep defaults on transient driver reset
                }
            }

            else if (_nvmlAvailable && _nvmlDevice != 0)
            {
                try
                {
                    if (_nvmlGetUtil is not null && _nvmlGetUtil(_nvmlDevice, out var util) == 0)
                    {
                        snap.GpuUsagePercent = Math.Clamp((int)util.gpu, 0, 100);
                    }
                    if (_nvmlGetClock is not null)
                    {
                        if (_nvmlGetClock(_nvmlDevice, 0, out uint gfxClk) == 0)
                        {
                            snap.GfxClockMhz = (int)gfxClk;
                        }
                        if (_nvmlGetClock(_nvmlDevice, 2, out uint memClk) == 0)
                        {
                            snap.MemClockMhz = (int)memClk;
                        }
                    }
                    if (_nvmlGetTemp is not null && _nvmlGetTemp(_nvmlDevice, 0, out uint gpuTemp) == 0)
                    {
                        snap.GpuTempC = (int)gpuTemp;
                    }
                    if (_nvmlGetPower is not null && _nvmlGetPower(_nvmlDevice, out uint powerMw) == 0)
                    {
                        snap.ApuPowerWatts = Math.Max(0, (int)Math.Round(powerMw / 1000.0));
                    }
                    if (_nvmlGetMem is not null && _nvmlGetMem(_nvmlDevice, out var memInfo) == 0)
                    {
                        if (snap.VramTotalMb <= 0 && memInfo.total > 0)
                        {
                            snap.VramTotalMb = (int)Math.Round(memInfo.total / (1024.0 * 1024.0));
                        }
                        if (memInfo.used > 0)
                        {
                            snap.VramUsedMb = (int)Math.Round(memInfo.used / (1024.0 * 1024.0));
                        }
                    }
                }
                catch
                {
                    // Keep defaults on transient NVML query failure
                }
            }

            if (_cachedPerfDedicatedMb > 0)
            {
                snap.VramUsedMb = _cachedPerfDedicatedMb;
            }
            snap.SharedVramUsedMb = _cachedPerfSharedMb;
            if (snap.VramTotalMb <= 0 && snap.VramUsedMb > 0)
            {
                snap.VramTotalMb = 16384;
            }
        }
        return snap;
    }

    public void RecordHistoryPoint(AmdTelemetrySnapshot amd, int cpuUsagePercent, int currentFps = 0)
    {
        lock (_lock)
        {
            var now = DateTime.UtcNow;
            if ((now - _lastHistorySampleUtc) < TimeSpan.FromMilliseconds(900))
            {
                return;
            }
            _lastHistorySampleUtc = now;

            PushPoint(_apuWattsHistory, Math.Clamp(amd.ApuPowerWatts, 0, 140));
            PushPoint(_gpuUsageHistory, Math.Clamp(amd.GpuUsagePercent, 0, 100));
            PushPoint(_cpuUsageHistory, Math.Clamp(cpuUsagePercent, 0, 100));
            int peakTemp = Math.Max(amd.GpuTempC, amd.CpuTempC);
            PushPoint(_tempHistory, Math.Clamp(peakTemp, 0, 115));
            PushPoint(_fpsHistory, Math.Clamp(currentFps, 0, 500));
        }
    }

    public (int[] ApuWatts, int[] GpuUsage, int[] CpuUsage, int[] TempC) GetHistoryArrays()
    {
        lock (_lock)
        {
            return (
                _apuWattsHistory.ToArray(),
                _gpuUsageHistory.ToArray(),
                _cpuUsageHistory.ToArray(),
                _tempHistory.ToArray());
        }
    }

    public int[] GetFpsHistory()
    {
        lock (_lock)
        {
            return _fpsHistory.ToArray();
        }
    }

    private static void PushPoint(List<int> list, int val)
    {
        if (list.Count >= HistoryCapacity)
        {
            list.RemoveAt(0);
        }
        list.Add(val);
    }

    private static int ReadSensor(ADLSingleSensorData[] sensors, int index) =>
        (index >= 0 && index < sensors.Length && sensors[index].supported != 0)
            ? sensors[index].value
            : 0;

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed) return;
            _disposed = true;
            DisposeVramCounters();
            if (_context != 0)
            {
                try { ADL2_Main_Control_Destroy(_context); } catch { }
                _context = 0;
            }
            _adlAvailable = false;
            if (_nvmlAvailable)
            {
                try { _nvmlShutdown?.Invoke(); } catch { }
                _nvmlAvailable = false;
                _nvmlDevice = 0;
            }
            if (_nvmlLib != 0)
            {
                try { NativeLibrary.Free(_nvmlLib); } catch { }
                _nvmlLib = 0;
            }
        }
    }
}

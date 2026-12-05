using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace HaloDeck.App.Native;

[StructLayout(LayoutKind.Sequential)]
internal struct ViGEmXusbReport
{
    public ushort Buttons;
    public byte LeftTrigger;
    public byte RightTrigger;
    public short ThumbLX;
    public short ThumbLY;
    public short ThumbRX;
    public short ThumbRY;
}

/// <summary>
/// Pure-C#, zero-dependency ViGEmBus kernel-driver client for virtual Xbox 360 (XUSB) gamepad emulation.
/// Communicates directly with ViGEmBus via SetupAPI + overlapped DeviceIoControl using the MIT-licensed
/// BusShared.h IOCTL protocol (supports ViGEmBus v1.16 – v1.22+).
/// </summary>
internal sealed class ViGEmVirtualGamepad : IDisposable
{
    public const string OfficialViGEmBusInstallerUrl =
        "https://github.com/nefarius/ViGEmBus/releases/download/v1.22.0/ViGEmBus_1.22.0_x64_x86_arm64.exe";

    public const string OfficialHidHideReleasesUrl =
        "https://github.com/nefarius/HidHide/releases/latest";

    // {96E42B22-F5E9-42F8-B043-ED0F932F014F}
    private static readonly Guid BusInterfaceGuid = new(
        0x96E42B22, 0xF5E9, 0x42F8, 0xB0, 0x43, 0xED, 0x0F, 0x93, 0x2F, 0x01, 0x4F);

    private const uint FileDeviceBusExtender = 0x0000002A;
    private const uint MethodBuffered = 0;
    private const uint FileReadData = 0x0001;
    private const uint FileWriteData = 0x0002;
    private const uint VigemCommonVersion = 0x0001;
    private const uint TargetTypeXbox360Wired = 0;
    private const ushort Xbox360VendorId = 0x045E;
    private const ushort Xbox360ProductId = 0x028E;

    internal static uint CtlCode(uint deviceType, uint function, uint method, uint access)
        => (deviceType << 16) | (access << 14) | (function << 2) | method;

    internal static readonly uint IoctlPluginTarget = CtlCode(FileDeviceBusExtender, 0x801, MethodBuffered, FileWriteData);
    internal static readonly uint IoctlUnplugTarget = CtlCode(FileDeviceBusExtender, 0x802, MethodBuffered, FileWriteData);
    internal static readonly uint IoctlCheckVersion = CtlCode(FileDeviceBusExtender, 0x803, MethodBuffered, FileWriteData);
    internal static readonly uint IoctlWaitDeviceReady = CtlCode(FileDeviceBusExtender, 0x804, MethodBuffered, FileWriteData);
    internal static readonly uint IoctlXusbSubmitReport = CtlCode(FileDeviceBusExtender, 0xA02, MethodBuffered, FileWriteData);
    internal static readonly uint IoctlXusbGetUserIndex = CtlCode(FileDeviceBusExtender, 0xA07, MethodBuffered, FileReadData | FileWriteData);

    private const uint DigcfPresent = 0x00000002;
    private const uint DigcfDeviceInterface = 0x00000010;
    private const uint GenericRead = 0x80000000;
    private const uint GenericWrite = 0x40000000;
    private const uint FileShareRead = 0x00000001;
    private const uint FileShareWrite = 0x00000002;
    private const uint OpenExisting = 3;
    private const uint FileAttributeNormal = 0x00000080;
    private const uint FileFlagNoBuffering = 0x20000000;
    private const uint FileFlagWriteThrough = 0x80000000;
    private const uint FileFlagOverlapped = 0x40000000;
    private const int ErrorIoPending = 997;
    private const int ErrorInvalidParameter = 87;
    private const uint WaitObject0 = 0;

    [StructLayout(LayoutKind.Sequential)]
    private struct SpDeviceInterfaceData
    {
        public uint CbSize;
        public Guid InterfaceClassGuid;
        public uint Flags;
        public IntPtr Reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct VigemCheckVersion
    {
        public uint Size;
        public uint Version;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct VigemPluginTarget
    {
        public uint Size;
        public uint SerialNo;
        public uint TargetType;
        public ushort VendorId;
        public ushort ProductId;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct VigemSerialOnly
    {
        public uint Size;
        public uint SerialNo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct XusbSubmitReport
    {
        public uint Size;
        public uint SerialNo;
        public ViGEmXusbReport Report;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct XusbGetUserIndex
    {
        public uint Size;
        public uint SerialNo;
        public uint UserIndex;
    }

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr SetupDiGetClassDevs(
        ref Guid classGuid,
        IntPtr enumerator,
        IntPtr hwndParent,
        uint flags);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiEnumDeviceInterfaces(
        IntPtr deviceInfoSet,
        IntPtr deviceInfoData,
        ref Guid interfaceClassGuid,
        uint memberIndex,
        ref SpDeviceInterfaceData deviceInterfaceData);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SetupDiGetDeviceInterfaceDetail(
        IntPtr deviceInfoSet,
        ref SpDeviceInterfaceData deviceInterfaceData,
        IntPtr deviceInterfaceDetailData,
        uint deviceInterfaceDetailDataSize,
        out uint requiredSize,
        IntPtr deviceInfoData);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiDestroyDeviceInfoList(IntPtr deviceInfoSet);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFile(
        string lpFileName,
        uint dwDesiredAccess,
        uint dwShareMode,
        IntPtr lpSecurityAttributes,
        uint dwCreationDisposition,
        uint dwFlagsAndAttributes,
        IntPtr hTemplateFile);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DeviceIoControl(
        SafeFileHandle hDevice,
        uint dwIoControlCode,
        IntPtr lpInBuffer,
        uint nInBufferSize,
        IntPtr lpOutBuffer,
        uint nOutBufferSize,
        out uint lpBytesReturned,
        ref NativeOverlapped lpOverlapped);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetOverlappedResult(
        SafeFileHandle hFile,
        ref NativeOverlapped lpOverlapped,
        out uint lpNumberOfBytesTransferred,
        bool bWait);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CancelIoEx(SafeFileHandle hFile, ref NativeOverlapped lpOverlapped);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateEvent(IntPtr lpEventAttributes, bool bManualReset, bool bInitialState, string? lpName);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint WaitForSingleObject(IntPtr hHandle, uint dwMilliseconds);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr hObject);

    private readonly object _lock = new();
    private SafeFileHandle? _busHandle;
    private IntPtr _ioEvent = IntPtr.Zero;
    private uint _serialNo;
    private int? _userIndex;
    private long _lastUserIndexProbeTick;
    private string _lastError = string.Empty;
    private bool _disposed;

    public bool IsConnected
    {
        get
        {
            lock (_lock)
            {
                return _busHandle is { IsInvalid: false, IsClosed: false } && _serialNo > 0;
            }
        }
    }

    public int? AssignedUserIndex
    {
        get { lock (_lock) { return _userIndex; } }
    }

    public string LastError
    {
        get { lock (_lock) { return _lastError; } }
    }

    public static bool IsDriverInstalled()
    {
        return TryFindBusDevicePath(out _);
    }

    public static bool IsHidHideInstalled()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\HidHide");
            if (key is not null) return true;
        }
        catch { }

        return File.Exists(@"C:\Program Files\Nefarius Software Solutions\HidHide\x64\HidHideClient.exe") ||
               File.Exists(@"C:\Program Files\Nefarius Software Solutions\HidHide\x64\HidHideCLI.exe");
    }

    public bool TryConnect(out string error)
    {
        lock (_lock)
        {
            if (_disposed)
            {
                error = "虚拟手柄服务已释放";
                _lastError = error;
                return false;
            }

            if (_busHandle is { IsInvalid: false, IsClosed: false } && _serialNo > 0)
            {
                error = string.Empty;
                return true;
            }

            DisconnectLocked();

            if (!TryFindBusDevicePath(out string? devicePath) || string.IsNullOrWhiteSpace(devicePath))
            {
                error = "未检测到 ViGEmBus 虚拟手柄驱动，请先点击一键安装。";
                _lastError = error;
                return false;
            }

            var handle = CreateFile(
                devicePath,
                GenericRead | GenericWrite,
                FileShareRead | FileShareWrite,
                IntPtr.Zero,
                OpenExisting,
                FileAttributeNormal | FileFlagNoBuffering | FileFlagWriteThrough | FileFlagOverlapped,
                IntPtr.Zero);

            if (handle.IsInvalid)
            {
                int winErr = Marshal.GetLastWin32Error();
                handle.Dispose();
                error = $"无法打开 ViGEmBus 总线设备 (Win32={winErr})";
                _lastError = error;
                return false;
            }

            IntPtr ev = CreateEvent(IntPtr.Zero, bManualReset: false, bInitialState: false, lpName: null);
            if (ev == IntPtr.Zero)
            {
                handle.Dispose();
                error = "创建 ViGEmBus I/O 事件失败";
                _lastError = error;
                return false;
            }

            _busHandle = handle;
            _ioEvent = ev;

            var verReq = new VigemCheckVersion
            {
                Size = (uint)Marshal.SizeOf<VigemCheckVersion>(),
                Version = VigemCommonVersion
            };
            if (!SendIoctlInLocked(IoctlCheckVersion, verReq, timeoutMs: 2000, out int verErr))
            {
                DisconnectLocked();
                error = $"ViGEmBus 驱动协议版本握手失败 (Win32={verErr})，请升级至 v1.22.0";
                _lastError = error;
                return false;
            }

            uint pluggedSerial = 0;
            for (uint serial = 1; serial <= 16; serial++)
            {
                var plugReq = new VigemPluginTarget
                {
                    Size = (uint)Marshal.SizeOf<VigemPluginTarget>(),
                    SerialNo = serial,
                    TargetType = TargetTypeXbox360Wired,
                    VendorId = Xbox360VendorId,
                    ProductId = Xbox360ProductId
                };

                if (!SendIoctlInLocked(IoctlPluginTarget, plugReq, timeoutMs: 3000, out _))
                {
                    continue;
                }

                var waitReq = new VigemSerialOnly
                {
                    Size = (uint)Marshal.SizeOf<VigemSerialOnly>(),
                    SerialNo = serial
                };
                if (!SendIoctlInLocked(IoctlWaitDeviceReady, waitReq, timeoutMs: 3500, out int waitErr) &&
                    waitErr != ErrorInvalidParameter)
                {
                    SendIoctlInLocked(IoctlUnplugTarget, waitReq, timeoutMs: 1000, out _);
                    continue;
                }

                pluggedSerial = serial;
                break;
            }

            if (pluggedSerial == 0)
            {
                DisconnectLocked();
                error = "ViGEmBus 无可用虚拟手柄槽位（最多同时挂载 16 个）。";
                _lastError = error;
                return false;
            }

            _serialNo = pluggedSerial;
            _lastError = string.Empty;

            // Briefly probe XUSB assigned user index (0..3) so HaloDeck excludes its own virtual slot from XInput polling.
            for (int attempt = 0; attempt < 5; attempt++)
            {
                if (TryRefreshUserIndexLocked()) break;
                Thread.Sleep(45);
            }

            Trace.WriteLine($"[ViGEm] Connected virtual Xbox 360 target serial={_serialNo}, userIndex={_userIndex?.ToString() ?? "pending"}");
            error = string.Empty;
            return true;
        }
    }

    public bool SubmitReport(ViGEmXusbReport report)
    {
        lock (_lock)
        {
            if (_busHandle is null || _busHandle.IsInvalid || _busHandle.IsClosed || _serialNo == 0)
            {
                return false;
            }

            if (_userIndex is null && Environment.TickCount64 - _lastUserIndexProbeTick >= 400)
            {
                TryRefreshUserIndexLocked();
            }

            var req = new XusbSubmitReport
            {
                Size = (uint)Marshal.SizeOf<XusbSubmitReport>(),
                SerialNo = _serialNo,
                Report = report
            };

            if (!SendIoctlInLocked(IoctlXusbSubmitReport, req, timeoutMs: 500, out int winErr))
            {
                _lastError = $"提交虚拟手柄状态失败 (Win32={winErr})";
                DisconnectLocked();
                return false;
            }

            return true;
        }
    }

    public void Disconnect()
    {
        lock (_lock)
        {
            DisconnectLocked();
        }
    }

    private void DisconnectLocked()
    {
        if (_busHandle is { IsInvalid: false, IsClosed: false } && _serialNo > 0)
        {
            try
            {
                // Center stick & release buttons cleanly before unplugging
                var zero = new XusbSubmitReport
                {
                    Size = (uint)Marshal.SizeOf<XusbSubmitReport>(),
                    SerialNo = _serialNo,
                    Report = default
                };
                SendIoctlInLocked(IoctlXusbSubmitReport, zero, timeoutMs: 250, out _);

                var unplug = new VigemSerialOnly
                {
                    Size = (uint)Marshal.SizeOf<VigemSerialOnly>(),
                    SerialNo = _serialNo
                };
                SendIoctlInLocked(IoctlUnplugTarget, unplug, timeoutMs: 1000, out _);
            }
            catch { }
        }

        _serialNo = 0;
        _userIndex = null;
        XInputInterop.SetIgnoredVirtualSlot(null);

        try { _busHandle?.Dispose(); } catch { }
        _busHandle = null;

        if (_ioEvent != IntPtr.Zero)
        {
            CloseHandle(_ioEvent);
            _ioEvent = IntPtr.Zero;
        }
    }

    private bool TryRefreshUserIndexLocked()
    {
        _lastUserIndexProbeTick = Environment.TickCount64;
        if (_busHandle is null || _busHandle.IsInvalid || _busHandle.IsClosed || _serialNo == 0)
            return false;

        var req = new XusbGetUserIndex
        {
            Size = (uint)Marshal.SizeOf<XusbGetUserIndex>(),
            SerialNo = _serialNo,
            UserIndex = 0
        };

        if (SendIoctlInOutLocked(IoctlXusbGetUserIndex, ref req, timeoutMs: 250, out _))
        {
            if (req.UserIndex < 4)
            {
                _userIndex = (int)req.UserIndex;
                XInputInterop.SetIgnoredVirtualSlot(_userIndex);
                return true;
            }
        }
        return false;
    }

    private bool SendIoctlInLocked<T>(uint ioctlCode, T payload, uint timeoutMs, out int win32Error) where T : struct
    {
        win32Error = 0;
        if (_busHandle is null || _busHandle.IsInvalid || _ioEvent == IntPtr.Zero)
        {
            win32Error = 6; // ERROR_INVALID_HANDLE
            return false;
        }

        int size = Marshal.SizeOf<T>();
        IntPtr ptr = Marshal.AllocHGlobal(size);
        try
        {
            Marshal.StructureToPtr(payload, ptr, fDeleteOld: false);
            var ov = new NativeOverlapped { EventHandle = _ioEvent };
            bool ok = DeviceIoControl(_busHandle, ioctlCode, ptr, (uint)size, IntPtr.Zero, 0, out _, ref ov);
            if (ok) return true;

            int err = Marshal.GetLastWin32Error();
            if (err != ErrorIoPending)
            {
                win32Error = err;
                return false;
            }

            if (WaitForSingleObject(_ioEvent, timeoutMs) != WaitObject0)
            {
                CancelIoEx(_busHandle, ref ov);
                win32Error = 1460; // ERROR_TIMEOUT
                return false;
            }

            if (!GetOverlappedResult(_busHandle, ref ov, out _, bWait: false))
            {
                win32Error = Marshal.GetLastWin32Error();
                return false;
            }

            return true;
        }
        finally
        {
            Marshal.FreeHGlobal(ptr);
        }
    }

    private bool SendIoctlInOutLocked<T>(uint ioctlCode, ref T payload, uint timeoutMs, out int win32Error) where T : struct
    {
        win32Error = 0;
        if (_busHandle is null || _busHandle.IsInvalid || _ioEvent == IntPtr.Zero)
        {
            win32Error = 6;
            return false;
        }

        int size = Marshal.SizeOf<T>();
        IntPtr ptr = Marshal.AllocHGlobal(size);
        try
        {
            Marshal.StructureToPtr(payload, ptr, fDeleteOld: false);
            var ov = new NativeOverlapped { EventHandle = _ioEvent };
            bool ok = DeviceIoControl(_busHandle, ioctlCode, ptr, (uint)size, ptr, (uint)size, out _, ref ov);
            if (!ok)
            {
                int err = Marshal.GetLastWin32Error();
                if (err != ErrorIoPending)
                {
                    win32Error = err;
                    return false;
                }

                if (WaitForSingleObject(_ioEvent, timeoutMs) != WaitObject0)
                {
                    CancelIoEx(_busHandle, ref ov);
                    win32Error = 1460;
                    return false;
                }

                if (!GetOverlappedResult(_busHandle, ref ov, out _, bWait: false))
                {
                    win32Error = Marshal.GetLastWin32Error();
                    return false;
                }
            }

            payload = Marshal.PtrToStructure<T>(ptr);
            return true;
        }
        finally
        {
            Marshal.FreeHGlobal(ptr);
        }
    }

    private static bool TryFindBusDevicePath(out string? devicePath)
    {
        devicePath = null;
        Guid guid = BusInterfaceGuid;
        IntPtr infoSet = SetupDiGetClassDevs(ref guid, IntPtr.Zero, IntPtr.Zero, DigcfPresent | DigcfDeviceInterface);
        if (infoSet == IntPtr.Zero || infoSet == new IntPtr(-1))
        {
            return false;
        }

        try
        {
            var ifaceData = new SpDeviceInterfaceData
            {
                CbSize = (uint)Marshal.SizeOf<SpDeviceInterfaceData>()
            };

            if (!SetupDiEnumDeviceInterfaces(infoSet, IntPtr.Zero, ref guid, 0, ref ifaceData))
            {
                return false;
            }

            SetupDiGetDeviceInterfaceDetail(infoSet, ref ifaceData, IntPtr.Zero, 0, out uint requiredSize, IntPtr.Zero);
            if (requiredSize <= 4 || requiredSize > 4096)
            {
                return false;
            }

            IntPtr detailBuf = Marshal.AllocHGlobal((int)requiredSize);
            try
            {
                // On x64, SP_DEVICE_INTERFACE_DETAIL_DATA_W.cbSize is 8; on x86 it is 6.
                Marshal.WriteInt32(detailBuf, IntPtr.Size == 8 ? 8 : 6);
                if (!SetupDiGetDeviceInterfaceDetail(infoSet, ref ifaceData, detailBuf, requiredSize, out _, IntPtr.Zero))
                {
                    return false;
                }

                devicePath = Marshal.PtrToStringUni(IntPtr.Add(detailBuf, 4));
                return !string.IsNullOrWhiteSpace(devicePath);
            }
            finally
            {
                Marshal.FreeHGlobal(detailBuf);
            }
        }
        finally
        {
            SetupDiDestroyDeviceInfoList(infoSet);
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed) return;
            _disposed = true;
            DisconnectLocked();
        }
    }
}

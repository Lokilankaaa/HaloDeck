using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace HaloDeck.Core.Injection;

public enum GpuVendor
{
    Unknown = 0,
    Nvidia = 1,
    Amd = 2,
    Intel = 3
}

public enum GpuArchitectureTier
{
    Unknown = 0,
    NvidiaRtx40Plus = 1,
    NvidiaRtx20_30 = 2,
    NvidiaGtxLegacy = 3,
    AmdRdna4 = 4,
    AmdRdna3_35 = 5,
    AmdRdna2Older = 6,
    IntelArc = 7
}

public sealed record GpuAdapterProfile(
    string Description,
    uint VendorId,
    uint DeviceId,
    int DedicatedVramMb,
    int SharedSystemMemoryMb,
    GpuVendor Vendor,
    GpuArchitectureTier Tier,
    bool IsIntegrated)
{
    public string VendorName => Vendor switch
    {
        GpuVendor.Nvidia => "NVIDIA",
        GpuVendor.Amd => "AMD",
        GpuVendor.Intel => "Intel",
        _ => "GPU"
    };

    public string TierLabel => Tier switch
    {
        GpuArchitectureTier.NvidiaRtx40Plus => "NVIDIA RTX 40/50",
        GpuArchitectureTier.NvidiaRtx20_30 => "NVIDIA RTX 20/30",
        GpuArchitectureTier.NvidiaGtxLegacy => "NVIDIA GTX",
        GpuArchitectureTier.AmdRdna4 => "AMD RDNA 4",
        GpuArchitectureTier.AmdRdna3_35 => "AMD RDNA 3 / 3.5",
        GpuArchitectureTier.AmdRdna2Older => "AMD RDNA 2 / 通用",
        GpuArchitectureTier.IntelArc => "Intel Arc / Xe",
        _ => "通用 GPU"
    };
}

public static class DxgiVramDetector
{
    private static readonly Guid IidDxgiFactory1 = new("770aae78-f26f-4dba-a829-253c83d1b387");

    private static readonly Regex NvidiaRtx40PlusRegex = new(@"\bRTX\s*[45]\d{3}\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex NvidiaRtx2030Regex = new(@"\bRTX\s*[23]\d{3}\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex AmdRdna4Regex = new(@"\bRX\s*9\d{3}\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex AmdRdna3Regex = new(@"\b(?:RX\s*7\d{3}|8060S|8050S|890M|880M|860M|840M|780M|760M|740M)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int EnumAdapters1Delegate(nint factory, uint adapterIndex, out nint adapter);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetDesc1Delegate(nint adapter, out DxgiAdapterDesc1 desc);

    [StructLayout(LayoutKind.Sequential)]
    private struct Luid
    {
        public uint LowPart;
        public int HighPart;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DxgiAdapterDesc1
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
        public Luid AdapterLuid;
        public uint Flags;
    }

    [DllImport("dxgi.dll")]
    private static extern int CreateDXGIFactory1(in Guid riid, out nint factory);

    public static GpuVendor ResolveVendor(uint vendorId, string? description = null)
    {
        if (vendorId == 0x10DE) return GpuVendor.Nvidia;
        if (vendorId == 0x1002) return GpuVendor.Amd;
        if (vendorId == 0x8086) return GpuVendor.Intel;

        string name = description ?? string.Empty;
        if (name.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("GeForce", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("RTX", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("GTX", StringComparison.OrdinalIgnoreCase))
        {
            return GpuVendor.Nvidia;
        }
        if (name.Contains("AMD", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Radeon", StringComparison.OrdinalIgnoreCase))
        {
            return GpuVendor.Amd;
        }
        if (name.Contains("Intel", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Arc", StringComparison.OrdinalIgnoreCase))
        {
            return GpuVendor.Intel;
        }
        return GpuVendor.Unknown;
    }

    public static GpuAdapterProfile ClassifyGpu(
        uint vendorId,
        uint deviceId,
        string? description,
        int dedicatedVramMb,
        int sharedSystemMemoryMb = 0)
    {
        string cleanName = (description ?? string.Empty).Trim();
        var vendor = ResolveVendor(vendorId, cleanName);

        bool isIntegrated = vendor switch
        {
            GpuVendor.Nvidia => false,
            GpuVendor.Amd => !cleanName.Contains("RX ", StringComparison.OrdinalIgnoreCase) &&
                             (cleanName.Contains("8060S", StringComparison.OrdinalIgnoreCase) ||
                              cleanName.Contains("8050S", StringComparison.OrdinalIgnoreCase) ||
                              Regex.IsMatch(cleanName, @"\b[678]\d0M\b", RegexOptions.IgnoreCase) ||
                              cleanName.Contains("Radeon(TM) Graphics", StringComparison.OrdinalIgnoreCase) ||
                              dedicatedVramMb <= 2048),
            GpuVendor.Intel => !Regex.IsMatch(cleanName, @"\bArc\s*[AB]\d{3}\b", RegexOptions.IgnoreCase),
            _ => dedicatedVramMb <= 1024
        };

        GpuArchitectureTier tier = vendor switch
        {
            GpuVendor.Nvidia => NvidiaRtx40PlusRegex.IsMatch(cleanName)
                ? GpuArchitectureTier.NvidiaRtx40Plus
                : (NvidiaRtx2030Regex.IsMatch(cleanName) || cleanName.Contains("RTX", StringComparison.OrdinalIgnoreCase)
                    ? GpuArchitectureTier.NvidiaRtx20_30
                    : GpuArchitectureTier.NvidiaGtxLegacy),
            GpuVendor.Amd => AmdRdna4Regex.IsMatch(cleanName)
                ? GpuArchitectureTier.AmdRdna4
                : (AmdRdna3Regex.IsMatch(cleanName)
                    ? GpuArchitectureTier.AmdRdna3_35
                    : GpuArchitectureTier.AmdRdna2Older),
            GpuVendor.Intel => GpuArchitectureTier.IntelArc,
            _ => GpuArchitectureTier.Unknown
        };

        return new GpuAdapterProfile(
            Description: cleanName,
            VendorId: vendorId,
            DeviceId: deviceId,
            DedicatedVramMb: Math.Max(0, dedicatedVramMb),
            SharedSystemMemoryMb: Math.Max(0, sharedSystemMemoryMb),
            Vendor: vendor,
            Tier: tier,
            IsIntegrated: isIntegrated);
    }

    /// <summary>
    /// Selects the primary gaming GPU from all DXGI hardware adapters.
    /// Prefers discrete GPUs over small iGPUs (fixes desktop Ryzen iGPU + NVIDIA/AMD dGPU setups),
    /// while seamlessly supporting UMA handheld APUs (e.g. Strix Halo 8060S / 780M / 890M).
    /// </summary>
    public static GpuAdapterProfile? SelectPrimaryAdapter(IEnumerable<GpuAdapterProfile> adapters)
    {
        GpuAdapterProfile? best = null;
        long bestScore = long.MinValue;

        foreach (var a in adapters)
        {
            if (a.VendorId == 0x1414 || a.Description.Contains("Microsoft Basic", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            long score = a.DedicatedVramMb;
            // Strong preference for real discrete GPUs when paired with a desktop CPU's small iGPU
            if (!a.IsIntegrated && a.DedicatedVramMb >= 3072)
            {
                score += 1_000_000;
            }
            // High-VRAM UMA APUs (e.g. Strix Halo 8060S with 16GB–96GB dedicated pool) also score high naturally
            if (a.Vendor != GpuVendor.Unknown)
            {
                score += 100;
            }

            if (score > bestScore)
            {
                bestScore = score;
                best = a;
            }
        }

        return best;
    }

    public static GpuAdapterProfile? TryDetectPrimaryGpu()
    {
        nint factoryPtr = nint.Zero;
        try
        {
            if (CreateDXGIFactory1(in IidDxgiFactory1, out factoryPtr) < 0 || factoryPtr == nint.Zero)
            {
                return null;
            }

            nint vtable = Marshal.ReadIntPtr(factoryPtr);
            var enumAdapters1 = Marshal.GetDelegateForFunctionPointer<EnumAdapters1Delegate>(
                Marshal.ReadIntPtr(vtable, 12 * nint.Size));

            var candidates = new List<GpuAdapterProfile>();
            for (uint idx = 0; idx < 8; idx++)
            {
                if (enumAdapters1(factoryPtr, idx, out nint adapterPtr) < 0 || adapterPtr == nint.Zero)
                {
                    break;
                }

                try
                {
                    nint adapterVtable = Marshal.ReadIntPtr(adapterPtr);
                    var getDesc1 = Marshal.GetDelegateForFunctionPointer<GetDesc1Delegate>(
                        Marshal.ReadIntPtr(adapterVtable, 10 * nint.Size));

                    if (getDesc1(adapterPtr, out var desc) >= 0 && (desc.Flags & 2) == 0)
                    {
                        int dedicatedMb = (int)Math.Round(desc.DedicatedVideoMemory / (1024.0 * 1024.0));
                        int sharedMb = (int)Math.Round(desc.SharedSystemMemory / (1024.0 * 1024.0));
                        candidates.Add(ClassifyGpu(desc.VendorId, desc.DeviceId, desc.Description, dedicatedMb, sharedMb));
                    }
                }
                finally
                {
                    Marshal.Release(adapterPtr);
                }
            }

            return SelectPrimaryAdapter(candidates);
        }
        catch
        {
            return null;
        }
        finally
        {
            if (factoryPtr != nint.Zero)
            {
                try { Marshal.Release(factoryPtr); } catch { }
            }
        }
    }

    /// <summary>
    /// Detects the primary physical GPU's dedicated VRAM size in MB via DXGI.
    /// Returns 0 if DXGI enumeration fails or only software adapters are present.
    /// </summary>
    public static int TryDetectDedicatedVramMb()
    {
        return TryDetectPrimaryGpu()?.DedicatedVramMb ?? 0;
    }
}

using System.Text;

namespace HaloDeck.Core.Services;

public enum GpdEcControlLevel
{
    Unsupported = 0,
    ReadOnlyProbe = 1,
    VerifiedReadWrite = 2
}

public enum GpdEcFamily
{
    Unknown = 0,
    Win5DualFan = 1,
    WinMiniSingleFan = 2,
    WinMax2 = 3,
    Win4_6800U = 4,
    MicroPc2 = 5
}

/// <summary>
/// Declarative GPD SuperIO / ECRAM hardware profile table derived from upstream Linux kernel
/// drivers/hwmon/gpd-fan.c. Non-Win5 models default strictly to ReadOnlyProbe (zero EC writes)
/// until validated by real-device diagnostic reports from owners.
/// </summary>
public sealed record GpdBoardEcSpec(
    string ModelId,
    string DisplayName,
    string MatchedBoardToken,
    GpdEcFamily EcFamily,
    GpdEcControlLevel ControlLevel,
    int LpcIoSlot,
    byte AddrPort,
    byte DataPort,
    ushort ManualEnableReg,
    ushort RpmReg,
    ushort PwmWriteReg,
    int PwmMax,
    bool DualFan,
    bool HasWm2PwmCtrRegs);

public sealed class GpdHidProbeEntry
{
    public string VidHex { get; set; } = string.Empty;
    public string PidHex { get; set; } = string.Empty;
    public string ControllerGeneration { get; set; } = "Unknown";
    public string UsagePageHex { get; set; } = string.Empty;
    public string UsageHex { get; set; } = string.Empty;
    public int InputReportLength { get; set; }
    public int OutputReportLength { get; set; }
}

public sealed class HardwareEcProbeSnapshot
{
    public bool Attempted { get; set; }
    public bool ReadSucceeded { get; set; }
    public bool ZeroWriteGuaranteed { get; set; } = true;
    public string ControlLevel { get; set; } = nameof(GpdEcControlLevel.Unsupported);
    public string MatchedModelId { get; set; } = string.Empty;
    public string MatchedModelName { get; set; } = string.Empty;
    public string EcFamily { get; set; } = nameof(GpdEcFamily.Unknown);
    public int LpcIoSlot { get; set; } = -1;
    public string Ports { get; set; } = string.Empty;
    public string SuperIoChipIdHex { get; set; } = string.Empty;
    public int ObservedRpm { get; set; }
    public string RpmRawHex { get; set; } = string.Empty;
    public string ManualEnableRegHex { get; set; } = string.Empty;
    public string ManualEnableValHex { get; set; } = string.Empty;
    public string PwmWriteRegHex { get; set; } = string.Empty;
    public string PwmWriteValHex { get; set; } = string.Empty;
    public string PwmWrite2ValHex { get; set; } = string.Empty;
    public string Wm2PwmCtrHex { get; set; } = string.Empty;
    public int PwmMax { get; set; }
    public string Note { get; set; } = string.Empty;
}

public sealed class HardwareCompatProbeResult
{
    public string AppVersion { get; set; } = string.Empty;
    public string OsVersion { get; set; } = string.Empty;
    public string DmiManufacturer { get; set; } = string.Empty;
    public string DmiProductName { get; set; } = string.Empty;
    public string DmiBaseBoardProduct { get; set; } = string.Empty;
    public string DmiBaseBoardVersion { get; set; } = string.Empty;
    public string DmiBiosVersion { get; set; } = string.Empty;
    public string CpuName { get; set; } = string.Empty;
    public string GpuName { get; set; } = string.Empty;
    public bool PawnIoInstalled { get; set; }
    public bool HardwareServiceRunning { get; set; }
    public int HardwareDaemonVersion { get; set; }
    public bool SmuReady { get; set; }
    public double? HwStapmLimitWatts { get; set; }
    public bool GyroSensorAvailable { get; set; }
    public string GyroSensorDetail { get; set; } = string.Empty;
    public string GpdFirmwareX { get; set; } = string.Empty;
    public string GpdFirmwareK { get; set; } = string.Empty;
    public HardwareEcProbeSnapshot EcProbe { get; set; } = new();
    public List<GpdHidProbeEntry> HidDevices { get; set; } = new();
}

public static class GpdBoardHardwareCatalog
{
    private static readonly GpdBoardEcSpec Win5Spec = new(
        ModelId: "gpd-win-5",
        DisplayName: "GPD Win 5 (Strix Halo)",
        MatchedBoardToken: "G1618-05",
        EcFamily: GpdEcFamily.Win5DualFan,
        ControlLevel: GpdEcControlLevel.VerifiedReadWrite,
        LpcIoSlot: 1,
        AddrPort: 0x4E,
        DataPort: 0x4F,
        ManualEnableReg: 0x047A,
        RpmReg: 0x0478,
        PwmWriteReg: 0x047A,
        PwmMax: 244,
        DualFan: true,
        HasWm2PwmCtrRegs: false);

    // MaxTool 0.3.2 & real-device verified (PR #11): G1638-01 shares the Win 5 mirrored PWM EC protocol
    // (Slot 1 0x4E/0x4F, RPM 0x0478..0x0479, mirrored PWM 0x047A/0x047B, PwmMax=244) with a single tachometer.
    public const string WinMax3Board = "G1638-01";
    private static readonly GpdBoardEcSpec WinMax3Spec = Win5Spec with
    {
        ModelId = "gpd-g1638",
        DisplayName = "GPD WIN Max 3 (G1638-01)",
        MatchedBoardToken = WinMax3Board,
        ControlLevel = GpdEcControlLevel.VerifiedReadWrite,
        DualFan = false
    };

    public static bool IsWinMax3(string? manufacturer, string? board, string? product) =>
        string.Equals(manufacturer?.Trim(), "GPD", StringComparison.OrdinalIgnoreCase) &&
        string.Equals(product?.Trim(), WinMax3Board, StringComparison.OrdinalIgnoreCase) &&
        string.Equals(board?.Trim(), WinMax3Board, StringComparison.OrdinalIgnoreCase);

    private static readonly GpdBoardEcSpec DuoSpec = new(
        ModelId: "gpd-duo",
        DisplayName: "GPD Duo",
        MatchedBoardToken: "G1622-01",
        EcFamily: GpdEcFamily.Win5DualFan,
        ControlLevel: GpdEcControlLevel.VerifiedReadWrite,
        LpcIoSlot: 1,
        AddrPort: 0x4E,
        DataPort: 0x4F,
        ManualEnableReg: 0x047A,
        RpmReg: 0x0478,
        PwmWriteReg: 0x047A,
        PwmMax: 244,
        DualFan: true,
        HasWm2PwmCtrRegs: false);

    private static readonly GpdBoardEcSpec WinMiniSpec = new(
        ModelId: "gpd-win-mini",
        DisplayName: "GPD Win Mini (7840U / 8840U / HX370)",
        MatchedBoardToken: "G1617-01/02",
        EcFamily: GpdEcFamily.WinMiniSingleFan,
        ControlLevel: GpdEcControlLevel.ReadOnlyProbe,
        LpcIoSlot: 1,
        AddrPort: 0x4E,
        DataPort: 0x4F,
        ManualEnableReg: 0x047A,
        RpmReg: 0x0478,
        PwmWriteReg: 0x047A,
        PwmMax: 244,
        DualFan: false,
        HasWm2PwmCtrRegs: false);

    private static readonly GpdBoardEcSpec Pocket4Spec = new(
        ModelId: "gpd-pocket-4",
        DisplayName: "GPD Pocket 4",
        MatchedBoardToken: "G1628-04",
        EcFamily: GpdEcFamily.WinMiniSingleFan,
        ControlLevel: GpdEcControlLevel.ReadOnlyProbe,
        LpcIoSlot: 1,
        AddrPort: 0x4E,
        DataPort: 0x4F,
        ManualEnableReg: 0x047A,
        RpmReg: 0x0478,
        PwmWriteReg: 0x047A,
        PwmMax: 244,
        DualFan: false,
        HasWm2PwmCtrRegs: false);

    private static readonly GpdBoardEcSpec WinMax2Spec = new(
        ModelId: "gpd-win-max-2",
        DisplayName: "GPD Win Max 2 (6800U / 7840U / 8840U / HX370)",
        MatchedBoardToken: "G1619-04/05",
        EcFamily: GpdEcFamily.WinMax2,
        ControlLevel: GpdEcControlLevel.ReadOnlyProbe,
        LpcIoSlot: 1,
        AddrPort: 0x4E,
        DataPort: 0x4F,
        ManualEnableReg: 0x0275,
        RpmReg: 0x0218,
        PwmWriteReg: 0x1809,
        PwmMax: 184,
        DualFan: false,
        HasWm2PwmCtrRegs: true);

    private static readonly GpdBoardEcSpec Win4RefreshSpec = new(
        ModelId: "gpd-win-4-7840u",
        DisplayName: "GPD Win 4 (7840U / 8840U / HX370)",
        MatchedBoardToken: "G1618-04 (Ver.1.0)",
        EcFamily: GpdEcFamily.WinMax2,
        ControlLevel: GpdEcControlLevel.ReadOnlyProbe,
        LpcIoSlot: 1,
        AddrPort: 0x4E,
        DataPort: 0x4F,
        ManualEnableReg: 0x0275,
        RpmReg: 0x0218,
        PwmWriteReg: 0x1809,
        PwmMax: 184,
        DualFan: false,
        HasWm2PwmCtrRegs: true);

    private static readonly GpdBoardEcSpec Win4_6800USpec = new(
        ModelId: "gpd-win-4-6800u",
        DisplayName: "GPD Win 4 (6800U)",
        MatchedBoardToken: "G1618-04 (Default)",
        EcFamily: GpdEcFamily.Win4_6800U,
        ControlLevel: GpdEcControlLevel.ReadOnlyProbe,
        LpcIoSlot: 0,
        AddrPort: 0x2E,
        DataPort: 0x2F,
        ManualEnableReg: 0xC311,
        RpmReg: 0xC880,
        PwmWriteReg: 0xC311,
        PwmMax: 127,
        DualFan: false,
        HasWm2PwmCtrRegs: false);

    private static readonly GpdBoardEcSpec MicroPc2Spec = new(
        ModelId: "gpd-micropc-2",
        DisplayName: "GPD MicroPC 2",
        MatchedBoardToken: "G1688-08",
        EcFamily: GpdEcFamily.MicroPc2,
        ControlLevel: GpdEcControlLevel.ReadOnlyProbe,
        LpcIoSlot: 1,
        AddrPort: 0x4E,
        DataPort: 0x4F,
        ManualEnableReg: 0x047A,
        RpmReg: 0x0476,
        PwmWriteReg: 0x047A,
        PwmMax: 244,
        DualFan: false,
        HasWm2PwmCtrRegs: false);

    public static IReadOnlyList<GpdBoardEcSpec> AllSpecs { get; } = new[]
    {
        Win5Spec,
        WinMax3Spec,
        DuoSpec,
        WinMiniSpec,
        Pocket4Spec,
        WinMax2Spec,
        Win4RefreshSpec,
        Win4_6800USpec,
        MicroPc2Spec
    };

    public static GpdBoardEcSpec? Match(
        string? manufacturer,
        string? productName,
        string? baseboardProduct,
        string? baseboardVersion = null)
    {
        string combined = $"{manufacturer} {productName} {baseboardProduct}".Trim();
        if (string.IsNullOrWhiteSpace(combined))
        {
            return null;
        }

        // GPD Win Max 3 (strict 3-field exact match: Manufacturer=GPD, Board=G1638-01, Product=G1638-01)
        if (IsWinMax3(manufacturer, baseboardProduct, productName))
        {
            return WinMax3Spec;
        }

        // GPD Win 5
        if (ContainsToken(combined, "G1618-05"))
        {
            return Win5Spec;
        }

        // GPD Duo
        if (ContainsToken(combined, "G1622-01"))
        {
            return DuoSpec;
        }

        // GPD Win Max 2 (6800U / 7840U / 8840U / HX370)
        if (ContainsToken(combined, "G1619-04") || ContainsToken(combined, "G1619-05"))
        {
            return WinMax2Spec;
        }

        // GPD Win Mini (2023 / 2024 / 2025)
        if (ContainsToken(combined, "G1617-01") || ContainsToken(combined, "G1617-02"))
        {
            return WinMiniSpec;
        }

        // GPD Pocket 4
        if (ContainsToken(combined, "G1628-04"))
        {
            return Pocket4Spec;
        }

        // GPD MicroPC 2
        if (ContainsToken(combined, "G1688-08"))
        {
            return MicroPc2Spec;
        }

        // GPD Win 4 (distinguish 6800U Default string vs 7840U/8840U/HX370 Ver. 1.0)
        if (ContainsToken(combined, "G1618-04"))
        {
            string ver = (baseboardVersion ?? string.Empty).Trim();
            if (ver.Contains("Ver", StringComparison.OrdinalIgnoreCase))
            {
                return Win4RefreshSpec;
            }
            return Win4_6800USpec;
        }

        return null;
    }

    public static string ClassifyGpdControllerPid(ushort pid) => pid switch
    {
        0x0135 => "GPD Controller V1 (Win4/WM2/Mini2023)",
        0x0137 => "GPD Controller V2 (Win5/WM3/Mini2024+/WM2-2024+)",
        _ => $"GPD HID (PID 0x{pid:X4})"
    };

    public static string FormatProbeReport(HardwareCompatProbeResult probe)
    {
        ArgumentNullException.ThrowIfNull(probe);

        var sb = new StringBuilder(1024);
        sb.AppendLine("=== HaloDeck 硬件只读适配探针报告 (Zero-Write Probe) ===");
        sb.AppendLine($"HaloDeck 版本: v{probe.AppVersion} | OS: {probe.OsVersion}");
        sb.AppendLine($"DMI 厂商 / 型号: {OrDash(probe.DmiManufacturer)} / {OrDash(probe.DmiProductName)}");
        sb.AppendLine($"DMI 主板 / 版本 / BIOS: {OrDash(probe.DmiBaseBoardProduct)} | Ver={OrDash(probe.DmiBaseBoardVersion)} | BIOS={OrDash(probe.DmiBiosVersion)}");
        sb.AppendLine($"CPU / GPU: {OrDash(probe.CpuName)} | {OrDash(probe.GpuName)}");

        string smuStr = probe.HardwareServiceRunning
            ? $"SvcRunning (v{probe.HardwareDaemonVersion}) | SMU={(probe.SmuReady ? "Ready" : "NotReady")} | PM_SPL={(probe.HwStapmLimitWatts.HasValue ? $"{probe.HwStapmLimitWatts.Value:F0}W" : "--")}"
            : $"SvcStopped | PawnIO={(probe.PawnIoInstalled ? "Installed" : "Missing")}";
        sb.AppendLine($"PawnIO & SMU: {smuStr}");

        var ec = probe.EcProbe ?? new HardwareEcProbeSnapshot();
        sb.AppendLine($"EC 机型匹配: {OrDash(ec.MatchedModelName)} ({OrDash(ec.MatchedModelId)}) | Level={ec.ControlLevel} | Family={ec.EcFamily} | ZeroWrite={ec.ZeroWriteGuaranteed}");
        if (ec.Attempted)
        {
            sb.AppendLine($"EC 只读探测: ReadOk={ec.ReadSucceeded} | Slot={ec.LpcIoSlot} ({OrDash(ec.Ports)}) | ChipID={OrDash(ec.SuperIoChipIdHex)} | RPM={ec.ObservedRpm} (raw={OrDash(ec.RpmRawHex)})");
            sb.AppendLine($"EC 寄存器快照: Manual[{OrDash(ec.ManualEnableRegHex)}]={OrDash(ec.ManualEnableValHex)} | PWM[{OrDash(ec.PwmWriteRegHex)}]={OrDash(ec.PwmWriteValHex)}{(string.IsNullOrWhiteSpace(ec.PwmWrite2ValHex) ? "" : $", PWM2={ec.PwmWrite2ValHex}")} (Max={ec.PwmMax}){(string.IsNullOrWhiteSpace(ec.Wm2PwmCtrHex) ? "" : $" | WM2_CTR[1841..43]={ec.Wm2PwmCtrHex}")}");
        }
        if (!string.IsNullOrWhiteSpace(ec.Note))
        {
            sb.AppendLine($"EC 探针备注: {ec.Note}");
        }

        if (probe.HidDevices.Count == 0)
        {
            sb.AppendLine("GPD 手柄 HID (VID_2F24): 未检测到 (请确认手柄开关处于手柄模式)");
        }
        else
        {
            sb.AppendLine($"GPD 手柄 HID (VID_2F24 共 {probe.HidDevices.Count} 个接口):");
            foreach (var h in probe.HidDevices)
            {
                sb.AppendLine($"  - {h.VidHex}:{h.PidHex} [{h.ControllerGeneration}] UP={h.UsagePageHex} U={h.UsageHex} In={h.InputReportLength}B Out={h.OutputReportLength}B");
            }
            if (!string.IsNullOrWhiteSpace(probe.GpdFirmwareX) || !string.IsNullOrWhiteSpace(probe.GpdFirmwareK))
            {
                sb.AppendLine($"GPD V2 固件版本: X{OrDash(probe.GpdFirmwareX)} / K{OrDash(probe.GpdFirmwareK)}");
            }
        }

        sb.AppendLine($"陀螺仪 IMU: {(probe.GyroSensorAvailable ? "可用" : "未检测到")}{(string.IsNullOrWhiteSpace(probe.GyroSensorDetail) ? "" : $" ({probe.GyroSensorDetail})")}");
        return DiagnosticReportBuilder.SanitizePaths(sb.ToString().TrimEnd());
    }

    private static bool ContainsToken(string source, string token) =>
        source.Contains(token, StringComparison.OrdinalIgnoreCase);

    private static string OrDash(string? s) => string.IsNullOrWhiteSpace(s) ? "--" : s.Trim();
}

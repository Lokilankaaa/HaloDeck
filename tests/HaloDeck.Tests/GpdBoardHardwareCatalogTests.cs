using HaloDeck.Core.Services;
using Xunit;

namespace HaloDeck.Tests;

public sealed class GpdBoardHardwareCatalogTests
{
    [Fact]
    public void Match_ReturnsVerifiedReadWriteOnlyForWin5AndDuo()
    {
        var win5 = GpdBoardHardwareCatalog.Match("GPD", "G1618-05", "G1618-05", "Ver.1.0");
        Assert.NotNull(win5);
        Assert.Equal("gpd-win-5", win5!.ModelId);
        Assert.Equal(GpdEcControlLevel.VerifiedReadWrite, win5.ControlLevel);
        Assert.Equal(1, win5.LpcIoSlot);
        Assert.Equal((ushort)0x0478, win5.RpmReg);
        Assert.Equal((ushort)0x047A, win5.PwmWriteReg);
        Assert.Equal(244, win5.PwmMax);
        Assert.True(win5.DualFan);

        var duo = GpdBoardHardwareCatalog.Match("GPD", "G1622-01-L", "G1622-01-L", "");
        Assert.NotNull(duo);
        Assert.Equal(GpdEcControlLevel.VerifiedReadWrite, duo!.ControlLevel);
        Assert.True(duo.DualFan);
    }

    [Theory]
    [InlineData("G1619-04", "", "gpd-win-max-2", 1, 0x0218, 0x1809, 184, true)]
    [InlineData("G1619-05", "Ver.1.0", "gpd-win-max-2", 1, 0x0218, 0x1809, 184, true)]
    [InlineData("G1617-01", "", "gpd-win-mini", 1, 0x0478, 0x047A, 244, false)]
    [InlineData("G1617-02-L", "", "gpd-win-mini", 1, 0x0478, 0x047A, 244, false)]
    [InlineData("G1618-04", "Ver. 1.0", "gpd-win-4-7840u", 1, 0x0218, 0x1809, 184, true)]
    [InlineData("G1618-04", "Default string", "gpd-win-4-6800u", 0, 0xC880, 0xC311, 127, false)]
    [InlineData("G1628-04", "", "gpd-pocket-4", 1, 0x0478, 0x047A, 244, false)]
    [InlineData("G1688-08", "", "gpd-micropc-2", 1, 0x0476, 0x047A, 244, false)]
    public void Match_ReturnsStrictReadOnlyProbeForUnverifiedGpdModels(
        string board,
        string boardVer,
        string expectedId,
        int expectedSlot,
        ushort expectedRpmReg,
        ushort expectedPwmReg,
        int expectedPwmMax,
        bool expectedWm2Ctr)
    {
        var spec = GpdBoardHardwareCatalog.Match("GPD", board, board, boardVer);
        Assert.NotNull(spec);
        Assert.Equal(expectedId, spec!.ModelId);
        Assert.Equal(GpdEcControlLevel.ReadOnlyProbe, spec.ControlLevel);
        Assert.Equal(expectedSlot, spec.LpcIoSlot);
        Assert.Equal(expectedRpmReg, spec.RpmReg);
        Assert.Equal(expectedPwmReg, spec.PwmWriteReg);
        Assert.Equal(expectedPwmMax, spec.PwmMax);
        Assert.Equal(expectedWm2Ctr, spec.HasWm2PwmCtrRegs);
    }

    [Fact]
    public void WinMax3_G1638_01_MatchesVerifiedReadWriteOnlyWithStrictThreeFieldDmi()
    {
        var spec = GpdBoardHardwareCatalog.Match("GPD", "G1638-01", "G1638-01", "Standard");
        Assert.NotNull(spec);
        Assert.Equal("gpd-g1638", spec!.ModelId);
        Assert.Equal(GpdEcFamily.Win5DualFan, spec.EcFamily);
        Assert.Equal(GpdEcControlLevel.VerifiedReadWrite, spec.ControlLevel);
        Assert.False(spec.DualFan);
        Assert.True(DeviceProfileDetector.IsSupportedGpdEcBoard("G1638-01"));
        Assert.True(global::HaloDeck.App.Native.PawnIoHardwareDaemon.IsSupportedGpdEcBoard("GPD G1638-01 G1638-01"));
        Assert.Null(GpdBoardHardwareCatalog.Match("GPD", "G1638-01", "G1638-02", "Standard"));
        Assert.False(global::HaloDeck.App.Native.PawnIoHardwareDaemon.IsSupportedGpdEcBoard("Other G1638-01 G1638-01"));
    }

    [Fact]
    public void Match_ReturnsNullForNonGpdHandhelds()
    {
        Assert.Null(GpdBoardHardwareCatalog.Match("ASUSTeK COMPUTER INC.", "ROG Ally RC71L", "RC71L", "1.0"));
        Assert.Null(GpdBoardHardwareCatalog.Match("LENOVO", "83E1", "LNVNB161216", "SDK0T76461"));
    }

    [Fact]
    public void FormatProbeReport_IncludesZeroWriteEcSnapshotAndHidGenerations()
    {
        var probe = new HardwareCompatProbeResult
        {
            AppVersion = "0.6.7",
            OsVersion = "Windows 11",
            DmiManufacturer = "GPD",
            DmiProductName = "G1619-05",
            DmiBaseBoardProduct = "G1619-05",
            DmiBaseBoardVersion = "Ver.1.0",
            DmiBiosVersion = "2.04",
            CpuName = "AMD Ryzen AI 9 HX 370",
            GpuName = "AMD Radeon 890M Graphics",
            PawnIoInstalled = true,
            HardwareServiceRunning = true,
            HardwareDaemonVersion = 6,
            SmuReady = true,
            HwStapmLimitWatts = 28,
            GyroSensorAvailable = true,
            GyroSensorDetail = "BMI260",
            EcProbe = new HardwareEcProbeSnapshot
            {
                Attempted = true,
                ReadSucceeded = true,
                ZeroWriteGuaranteed = true,
                ControlLevel = nameof(GpdEcControlLevel.ReadOnlyProbe),
                MatchedModelId = "gpd-win-max-2",
                MatchedModelName = "GPD Win Max 2 (6800U / 7840U / 8840U / HX370)",
                EcFamily = nameof(GpdEcFamily.WinMax2),
                LpcIoSlot = 1,
                Ports = "0x4E/0x4F",
                SuperIoChipIdHex = "0x5570",
                ObservedRpm = 3120,
                RpmRawHex = "0x0C30",
                ManualEnableRegHex = "0x0275",
                ManualEnableValHex = "0x00",
                PwmWriteRegHex = "0x1809",
                PwmWriteValHex = "0x5A",
                PwmMax = 184,
                Wm2PwmCtrHex = "0xB8,0xB8,0xB8"
            },
            HidDevices = new List<GpdHidProbeEntry>
            {
                new()
                {
                    VidHex = "0x2F24",
                    PidHex = "0x0137",
                    ControllerGeneration = GpdBoardHardwareCatalog.ClassifyGpdControllerPid(0x0137),
                    UsagePageHex = "0xFF00",
                    UsageHex = "0x0001",
                    InputReportLength = 64,
                    OutputReportLength = 64
                }
            }
        };

        string report = GpdBoardHardwareCatalog.FormatProbeReport(probe);
        Assert.Contains("ZeroWrite=True", report);
        Assert.Contains("ChipID=0x5570", report);
        Assert.Contains("RPM=3120", report);
        Assert.Contains("WM2_CTR[1841..43]=0xB8,0xB8,0xB8", report);
        Assert.Contains("0x2F24:0x0137", report);
        Assert.Contains("GPD Controller V2", report);
    }
}

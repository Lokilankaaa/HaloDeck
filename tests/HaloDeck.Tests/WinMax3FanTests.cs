using System.Reflection;
using HaloDeck.App.Native;
using HaloDeck.Core.Services;
using Xunit;

namespace HaloDeck.Tests;

public sealed class WinMax3FanTests
{
    [Theory]
    [InlineData("GPD", "G1638-01", "G1638-01", true)]
    [InlineData("gpd", "g1638-01", "g1638-01", true)]
    [InlineData("GPD", "G1638-01", "G1638-010", false)]
    [InlineData("GPD", "G1638-01", "G1638-02", false)]
    [InlineData("GPD", "unknown", "G1638-01", false)]
    [InlineData("Other", "G1638-01", "G1638-01", false)]
    public void Match(string vendor, string product, string board, bool allowed)
    {
        var spec = GpdBoardHardwareCatalog.Match(vendor, product, board);
        var gate = typeof(PawnIoHardwareDaemon).GetMethod(
            "IsSupportedGpdEcBoard",
            BindingFlags.Static | BindingFlags.NonPublic,
            binder: null,
            types: [typeof(string)],
            modifiers: null)!;
        Assert.Equal(allowed, (bool)gate.Invoke(null, [$"{vendor} {board} {product}"])!);
        Assert.Equal(allowed, PawnIoHardwareDaemon.IsSupportedGpdEcBoard(vendor, board, product));
        Assert.Equal(allowed, spec?.ControlLevel == GpdEcControlLevel.VerifiedReadWrite);
        var p = DeviceProfileDetector.Detect(vendor, product, board, "Radeon 8060S", true, false,
            preferredExperienceMode: "full");
        Assert.Equal(allowed, p.SupportsEcFan);
        if (!allowed) return;
        Assert.False(spec!.DualFan);
        Assert.Equal("GPD WIN MAX 3", p.DisplayModel);
        Assert.False(p.IsGpdWin5);
        Assert.True(p.ShouldManageTdpAndFan);
        // Retail G1638-01 verified across curve, manual, sleep & hibernate -> auto enters GpdFull out of the box
        Assert.True(DeviceProfileDetector.Detect(vendor, product, board, "8060S", true, false,
            preferredExperienceMode: "auto").ShouldManageTdpAndFan);
        foreach (var mode in new[] { "desktop", "coexist" })
            Assert.False(DeviceProfileDetector.Detect(vendor, product, board, "8060S", true, false,
                preferredExperienceMode: mode).ShouldManageTdpAndFan);
    }

    [Fact]
    public void StructuredDmiCheck_HandlesManufacturersWithSpacesAndCloseEcHandleDoesNotTouchSmu()
    {
        Assert.True(PawnIoHardwareDaemon.IsSupportedGpdEcBoard("Shenzhen GPD Tech", "G1618-05", "G1618-05"));
        Assert.False(PawnIoHardwareDaemon.IsSupportedGpdEcBoard("Shenzhen GPD Tech", "G1638-01", "G1638-01"));
        Assert.True(PawnIoHardwareDaemon.IsSupportedGpdEcBoard("GPD", "G1638-01", "G1638-01"));

        using var daemon = new PawnIoHardwareDaemon();
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var t = daemon.GetType();
        t.GetField("_smuReady", flags)!.SetValue(daemon, true);
        t.GetField("_smuHandle", flags)!.SetValue(daemon, (nint)42);
        t.GetField("_ecReady", flags)!.SetValue(daemon, true);
        t.GetField("_ecHandle", flags)!.SetValue(daemon, (nint)99);
        t.GetField("_appliedFanPwm", flags)!.SetValue(daemon, 128);

        t.GetMethod("CloseEcHandleLocked", flags)!.Invoke(daemon, null);

        Assert.False((bool)t.GetField("_ecReady", flags)!.GetValue(daemon)!);
        Assert.Equal((nint)0, (nint)t.GetField("_ecHandle", flags)!.GetValue(daemon)!);
        Assert.Equal(0, (int)t.GetField("_appliedFanPwm", flags)!.GetValue(daemon)!);
        Assert.True((bool)t.GetField("_smuReady", flags)!.GetValue(daemon)!);
        Assert.Equal((nint)42, (nint)t.GetField("_smuHandle", flags)!.GetValue(daemon)!);
    }

    // Emulate only the two SuperIO calls. No driver, service or physical EC is opened.
    private readonly byte[] ram = new byte[65536];
    private int addr;
    private byte selector;
    private bool reject;
    private int Execute(nint handle, string name, ulong[] input, nuint n, ulong[] output, nuint m, out nuint size)
    {
        size = m;
        if (name == "ioctl_superio_inb") output[0] = ram[addr];
        else if (name != "ioctl_superio_outb") throw new InvalidOperationException(name);
        else if (input[0] == 0x2e) selector = (byte)input[1];
        else if (selector == 0x11) addr = (int)input[1] << 8;
        else if (selector == 0x10) addr |= (byte)input[1];
        else if (selector == 0x12 && !reject) ram[addr] = (byte)input[1];
        return 0;
    }

    [Fact]
    public void SimulatedEc()
    {
        using var daemon = new PawnIoHardwareDaemon();
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var t = daemon.GetType();
        var field = t.GetField("_pawnExecute", flags)!;
        field.SetValue(daemon, GetType().GetMethod(nameof(Execute), flags)!.CreateDelegate(field.FieldType, this));
        t.GetField("_ecHandle", flags)!.SetValue(daemon, (nint)1);
        t.GetField("_dmiBoard", flags)!.SetValue(daemon, "GPD G1638-01 G1638-01");
        bool Apply(string mode, int temp) => (bool)t.GetMethod("ApplyFanModeLocked", flags)!
            .Invoke(daemon, [mode, 50, temp, true])!;
        ram[0x478] = 0x0b;
        ram[0x479] = 0xb8;
        Assert.Equal(3000, (int)t.GetMethod("ReadFanRpmInternal", flags)!.Invoke(daemon, null)!);
        Assert.True(Apply("manual", 45));
        Assert.Equal(122, ram[0x47a]);
        Assert.Equal(ram[0x47a], ram[0x47b]);
        Assert.True(Apply("curve", 90));
        Assert.Equal(244, ram[0x47a]);
        Assert.True(Apply("auto", 50));
        Assert.Equal(0, ram[0x47a]);
        Assert.Equal(0, ram[0x47b]);
        reject = true;
        Assert.False(Apply("manual", 50));
    }
}

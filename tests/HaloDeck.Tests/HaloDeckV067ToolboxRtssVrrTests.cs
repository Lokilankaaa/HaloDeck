using HaloDeck.Core.Config;
using HaloDeck.Core.Models;
using HaloDeck.Core.Services;
using Xunit;

namespace HaloDeck.Tests;

public sealed class HaloDeckV067ToolboxRtssVrrTests
{
    [Theory]
    [InlineData(48u, 1u, 120u, 1u, 48)]
    [InlineData(60u, 1u, 120u, 1u, 60)]
    [InlineData(75u, 1u, 120u, 1u, 75)]
    [InlineData(100u, 1u, 120u, 1u, 100)]
    [InlineData(60000u, 1001u, 120000u, 1000u, 60)]
    public void DisplayRefreshModeResolver_PrefersVirtualFixedRate_WhenVrrPanelPhysicalIs120Hz(
        uint targetNum, uint targetDen, uint physicalNum, uint physicalDen, int expectedHz)
    {
        var resolved = DisplayRefreshModeResolver.ResolveFromCcd(
            pathFlags: DisplayRefreshModeResolver.PathActive,
            targetRateNumerator: targetNum,
            targetRateDenominator: targetDen,
            targetModeVSyncNumerator: physicalNum,
            targetModeVSyncDenominator: physicalDen,
            fallbackDevModeHz: 120);

        Assert.False(resolved.IsDynamicRefreshRate);
        Assert.Equal(expectedHz, resolved.RefreshRateHz);
        Assert.Equal(expectedHz, resolved.BaseRefreshRateHz);
    }

    [Fact]
    public void DisplayRefreshModeResolver_PreservesDynamicRefreshCeiling_WhenBoostFlagIsSet()
    {
        var resolved = DisplayRefreshModeResolver.ResolveFromCcd(
            pathFlags: DisplayRefreshModeResolver.PathActive | DisplayRefreshModeResolver.PathBoostRefreshRate,
            targetRateNumerator: 60u,
            targetRateDenominator: 1u,
            targetModeVSyncNumerator: 120u,
            targetModeVSyncDenominator: 1u,
            fallbackDevModeHz: 120);

        Assert.True(resolved.IsDynamicRefreshRate);
        Assert.Equal(120, resolved.RefreshRateHz);
        Assert.Equal(60, resolved.BaseRefreshRateHz);
    }

    [Fact]
    public void SettingsStore_RoundTripsRtssFpsLimitAndCustomQuickActions()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"halodeck-v067-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var store = new SettingsStore(Path.Combine(tempDir, "settings.json"));
            var defaults = store.Load();
            Assert.Equal(0, defaults.RtssFpsLimit);
            Assert.NotNull(defaults.CustomQuickActions);
            Assert.Empty(defaults.CustomQuickActions);

            defaults.RtssFpsLimit = 60;
            defaults.CustomQuickActions = new List<CustomQuickAction>
            {
                new()
                {
                    Id = "qa_notepad",
                    Name = "记事本",
                    Path = @"C:\Windows\System32\notepad.exe",
                    Arguments = ""
                },
                new()
                {
                    Id = "qa_steam",
                    Name = "Steam 大屏",
                    Path = "steam://open/bigpicture",
                    Arguments = ""
                }
            };
            store.Save(defaults);

            var reloaded = store.Load();
            Assert.Equal(60, reloaded.RtssFpsLimit);
            Assert.Equal(2, reloaded.CustomQuickActions.Count);
            Assert.Equal("qa_notepad", reloaded.CustomQuickActions[0].Id);
            Assert.Equal("记事本", reloaded.CustomQuickActions[0].Name);
            Assert.Equal(@"C:\Windows\System32\notepad.exe", reloaded.CustomQuickActions[0].Path);
            Assert.Equal("steam://open/bigpicture", reloaded.CustomQuickActions[1].Path);
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    [Fact]
    public void GpdV2PacketCodec_MapsAltAndF4AccuratelyAndIgnoresAltGrSyntheticCtrl()
    {
        Assert.Equal((ushort)0x00E2, GpdV2PacketCodec.MapWindowsVkToHidUsage(0xA4, 0x38, 0)); // VK_LMENU -> LAlt
        Assert.Equal((ushort)0x00E6, GpdV2PacketCodec.MapWindowsVkToHidUsage(0xA5, 0x38, 1)); // VK_RMENU -> RAlt
        Assert.Equal((ushort)0x003D, GpdV2PacketCodec.MapWindowsVkToHidUsage(0x73, 0x3E, 0)); // VK_F4 -> F4
        Assert.Equal((ushort)0x00E0, GpdV2PacketCodec.MapWindowsVkToHidUsage(0xA2, 0x1D, 0)); // Real LCtrl
        Assert.Equal((ushort)0x0000, GpdV2PacketCodec.MapWindowsVkToHidUsage(0xA2, 0x21D, 0)); // AltGr synthetic LCtrl
        Assert.Equal((ushort)0x0000, GpdV2PacketCodec.MapWindowsVkToHidUsage(0xA2, 0x1D, 1)); // Extended LCtrl (AltGr)
    }

    [Fact]
    public void GpdV2PacketCodec_DataPacketAcceptsLeading0xE2PayloadAndEncodesAltF4WithReliableOverlap()
    {
        var pkt = new byte[GpdV2PacketCodec.ReportSize];
        pkt[0] = 0x01;
        pkt[2] = 56;
        pkt[8] = 0xE2; // Left Alt HID byte at payload index 0
        pkt[9] = 0x00;
        pkt[10] = 0x3D;
        ushort sum = GpdV2PacketCodec.ComputeBytesSum(pkt.AsSpan(8, GpdV2PacketCodec.ReportSize - 8));
        System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(pkt.AsSpan(6, 2), sum);

        Assert.False(GpdV2PacketCodec.IsValidV2Response(pkt));
        Assert.True(GpdV2PacketCodec.IsValidV2DataPacket(pkt));

        var buf = new byte[GpdV2PacketCodec.ConfigBufferSize];
        GpdV2PacketCodec.ApplyUpdateInPlace(buf, new GpdControllerUpdateRequest
        {
            L4ComboCodes = new List<ushort> { 0x003D, 0x00E2 } // F4 + LAlt (order normalized so LAlt is first)
        });

        Assert.True(GpdV2PacketCodec.VerifyChecksum(buf));
        var decoded = GpdV2PacketCodec.Decode(buf);
        Assert.Equal(2, decoded.L4Mode);
        Assert.Equal(2, decoded.L4Slots);
        Assert.Equal(new ushort[] { 0x00E2, 0x003D }, decoded.L4ComboCodes);

        int slot0 = GpdV2PacketCodec.HeaderSize + 82 * 2;
        Assert.Equal((ushort)0x00E2, System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(buf.AsSpan(slot0, 2)));
        Assert.Equal((ushort)0, System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(buf.AsSpan(slot0 + 2, 2)));
        Assert.Equal((ushort)240, System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(buf.AsSpan(slot0 + 4, 2)));

        int slot1 = slot0 + 6;
        Assert.Equal((ushort)0x003D, System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(buf.AsSpan(slot1, 2)));
        Assert.Equal((ushort)40, System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(buf.AsSpan(slot1 + 2, 2)));
        Assert.Equal((ushort)140, System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(buf.AsSpan(slot1 + 4, 2)));
    }
}

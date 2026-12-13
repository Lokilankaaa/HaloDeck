using HaloDeck.Core.Services;
using Xunit;

namespace HaloDeck.Tests;

public sealed class DeviceCompatAndKeyLearnTests
{
    [Fact]
    public void DeviceProfileDetector_DetectsGpdWin5_FullFeatureMode()
    {
        var profile = DeviceProfileDetector.Detect(
            manufacturer: "GPD",
            productName: "G1618-05",
            baseboardProduct: "G1618-05",
            gpuName: "AMD Radeon(TM) 8060S Graphics",
            gpdV2Connected: true,
            ecReady: true);

        Assert.Equal("GPD WIN 5", profile.DisplayModel);
        Assert.Equal("8060S", profile.ShortGpuName);
        Assert.Equal("GPD WIN 5 · 8060S", profile.HeaderSubtitle);
        Assert.True(profile.IsGpdWin5);
        Assert.True(profile.SupportsGpdBackKeys);
        Assert.True(profile.SupportsEcFan);
        Assert.Equal("GPD Win 5 硬件直控", profile.CompatModeLabel);
    }

    [Fact]
    public void DeviceProfileDetector_DetectsGpdWinMax3_GenericCompatMode()
    {
        var profile = DeviceProfileDetector.Detect(
            manufacturer: "GPD",
            productName: "GPD WIN MAX 3",
            baseboardProduct: "G1619-06",
            gpuName: "AMD Radeon(TM) 8060S Graphics",
            gpdV2Connected: false,
            ecReady: false);

        Assert.Equal("GPD WIN MAX 3", profile.DisplayModel);
        Assert.Equal("8060S", profile.ShortGpuName);
        Assert.Equal("GPD WIN MAX 3 · 8060S", profile.HeaderSubtitle);
        Assert.False(profile.IsGpdWin5);
        Assert.False(profile.SupportsGpdBackKeys);
        Assert.False(profile.SupportsEcFan);
        Assert.Equal("GPD 掌机直控", profile.CompatModeLabel);
    }

    [Fact]
    public void DeviceProfileDetector_DetectsRetailGpdWinMax3_G1638_01_WithV2ControllerWithoutWin5Mislabel()
    {
        var autoProfile = DeviceProfileDetector.Detect(
            manufacturer: "GPD",
            productName: "G1638-01",
            baseboardProduct: "G1638-01",
            gpuName: "AMD Radeon(TM) 8060S Graphics",
            gpdV2Connected: true,
            ecReady: false,
            hasBattery: true,
            preferredExperienceMode: "auto");

        Assert.Equal("GPD WIN MAX 3", autoProfile.DisplayModel);
        Assert.Equal("8060S", autoProfile.ShortGpuName);
        Assert.Equal("GPD WIN MAX 3 · 8060S", autoProfile.HeaderSubtitle);
        Assert.False(autoProfile.IsGpdWin5);
        Assert.True(autoProfile.IsHandheld);
        Assert.True(autoProfile.SupportsGpdBackKeys);
        Assert.True(autoProfile.SupportsEcFan);
        Assert.True(autoProfile.SupportsFullHardwareControl);
        // Safe default during RC verification: auto keeps HandheldCoexist until user opts into GpdFull
        Assert.Equal(AppExperienceMode.HandheldCoexist, autoProfile.ExperienceMode);
        Assert.False(autoProfile.ShouldManageTdpAndFan);
        Assert.Equal("GPD 掌机直控", autoProfile.CompatModeLabel);

        // Opting into GpdFull unlocks SMU TDP + verified G1638-01 EC fan control
        var fullProfile = DeviceProfileDetector.Detect(
            manufacturer: "GPD",
            productName: "G1638-01",
            baseboardProduct: "G1638-01",
            gpuName: "AMD Radeon(TM) 8060S Graphics",
            gpdV2Connected: true,
            ecReady: false,
            hasBattery: true,
            preferredExperienceMode: "full");

        Assert.Equal("GPD WIN MAX 3", fullProfile.DisplayModel);
        Assert.Equal(AppExperienceMode.GpdFull, fullProfile.ExperienceMode);
        Assert.True(fullProfile.SupportsEcFan);
        Assert.True(fullProfile.ShouldManageTdpAndFan);
        Assert.False(fullProfile.IsGpdWin5);

        // Other GPD models with V2 controller (e.g. Win Mini 2024/2025) must also not be mislabeled as Win 5
        var winMiniV2 = DeviceProfileDetector.Detect(
            manufacturer: "GPD",
            productName: "G1617-02",
            baseboardProduct: "G1617-02",
            gpuName: "AMD Radeon(TM) 890M Graphics",
            gpdV2Connected: true,
            ecReady: false,
            hasBattery: true,
            preferredExperienceMode: "auto");

        Assert.Equal("GPD WIN MINI", winMiniV2.DisplayModel);
        Assert.False(winMiniV2.IsGpdWin5);
        Assert.True(winMiniV2.SupportsGpdBackKeys);
        Assert.False(winMiniV2.SupportsEcFan);
        Assert.Equal(AppExperienceMode.HandheldCoexist, winMiniV2.ExperienceMode);
    }

    [Fact]
    public void DeviceProfileDetector_DetectsRogAlly_AndAllyX()
    {
        var ally = DeviceProfileDetector.Detect(
            manufacturer: "ASUSTeK COMPUTER INC.",
            productName: "ROG Ally RC71L_RC71L",
            baseboardProduct: "RC71L",
            gpuName: "AMD Radeon(TM) 780M Graphics",
            gpdV2Connected: false,
            ecReady: false);

        Assert.Equal("ROG ALLY", ally.DisplayModel);
        Assert.Equal("780M", ally.ShortGpuName);
        Assert.Equal("ROG ALLY · 780M", ally.HeaderSubtitle);
        Assert.False(ally.IsGpdWin5);
        Assert.False(ally.SupportsGpdBackKeys);
        Assert.False(ally.SupportsEcFan);

        var allyX = DeviceProfileDetector.Detect(
            manufacturer: "ASUSTeK COMPUTER INC.",
            productName: "ROG Ally X RC72LA",
            baseboardProduct: "RC72LA",
            gpuName: "AMD Radeon(TM) 780M Graphics",
            gpdV2Connected: false,
            ecReady: false);

        Assert.Equal("ROG ALLY X", allyX.DisplayModel);
        Assert.Equal("ROG ALLY X · 780M", allyX.HeaderSubtitle);
    }

    [Fact]
    public void DeviceProfileDetector_DetectsLegionGo_AndOtherGpdModels()
    {
        var legion = DeviceProfileDetector.Detect(
            manufacturer: "LENOVO",
            productName: "83E1",
            baseboardProduct: "83E1",
            gpuName: "AMD Radeon(TM) 780M Graphics",
            gpdV2Connected: false,
            ecReady: false);

        Assert.Equal("LEGION GO", legion.DisplayModel);
        Assert.Equal("780M", legion.ShortGpuName);
        Assert.Equal("LEGION GO · 780M", legion.HeaderSubtitle);
        Assert.False(legion.IsGpdWin5);

        var winMini = DeviceProfileDetector.Detect(
            manufacturer: "GPD",
            productName: "GPD WIN Mini",
            baseboardProduct: "G1617-01",
            gpuName: "AMD Radeon(TM) 890M Graphics",
            gpdV2Connected: false,
            ecReady: false);

        Assert.Equal("GPD WIN MINI", winMini.DisplayModel);
        Assert.Equal("890M", winMini.ShortGpuName);

        var win4 = DeviceProfileDetector.Detect(
            manufacturer: "GPD",
            productName: "G1618-04",
            baseboardProduct: "G1618-04",
            gpuName: "AMD Radeon(TM) 880M Graphics",
            gpdV2Connected: false,
            ecReady: false);

        Assert.Equal("GPD WIN 4", win4.DisplayModel);
        Assert.Equal("880M", win4.ShortGpuName);
    }

    [Fact]
    public void DeviceProfileDetector_HandlesUnknownHandheldAndGenericGpuFallback()
    {
        var unknownLong = DeviceProfileDetector.Detect(
            manufacturer: "AYANEO",
            productName: "AYANEO KUN ULTRA PRO EDITION 2026",
            baseboardProduct: "KUN-MB-01",
            gpuName: "AMD Radeon Graphics",
            gpdV2Connected: false,
            ecReady: false);

        Assert.True(unknownLong.DisplayModel.Length <= 20);
        Assert.StartsWith("AYANEO KUN", unknownLong.DisplayModel);
        Assert.Equal("AMD iGPU", unknownLong.ShortGpuName);
        Assert.Equal("通用掌机模式", unknownLong.CompatModeLabel);

        var placeholder = DeviceProfileDetector.Detect(
            manufacturer: "OEM",
            productName: "To Be Filled By O.E.M.",
            baseboardProduct: "Default string",
            gpuName: null,
            gpdV2Connected: false,
            ecReady: false);

        Assert.Equal("AMD HANDHELD", placeholder.DisplayModel);
        Assert.Equal("AMD iGPU", placeholder.ShortGpuName);
        Assert.Equal("AMD HANDHELD · AMD iGPU", placeholder.HeaderSubtitle);
    }

    [Theory]
    [InlineData("AMD Radeon(TM) 8060S Graphics", "8060S")]
    [InlineData("AMD Radeon(TM) 8050S Graphics", "8050S")]
    [InlineData("AMD Radeon(TM) 890M Graphics", "890M")]
    [InlineData("AMD Radeon(TM) 880M Graphics", "880M")]
    [InlineData("AMD Radeon(TM) 780M Graphics", "780M")]
    [InlineData("AMD Radeon(TM) 680M Graphics", "680M")]
    [InlineData("AMD Radeon Graphics", "AMD iGPU")]
    [InlineData("", "AMD iGPU")]
    public void DeviceProfileDetector_ExtractShortGpuName_MapsExpectedBadges(string raw, string expected)
    {
        Assert.Equal(expected, DeviceProfileDetector.ExtractShortGpuName(raw));
    }

    [Theory]
    [InlineData(0u, 0x7Cu, "F13")]
    [InlineData(0u, 0x81u, "F18")]
    [InlineData(0u, 0x83u, "F20")]
    [InlineData(0u, 0x87u, "F24")]
    [InlineData(0u, 0x13u, "Pause")]
    [InlineData(0u, 0x2Du, "Insert")]
    [InlineData(0u, 0x91u, "ScrollLock")]
    [InlineData(0u, 0xB6u, "LaunchApp1")]
    [InlineData(QamKeyLearnValidator.ModControl | QamKeyLearnValidator.ModAlt, 0x4Fu, "Ctrl + Alt + O")]
    [InlineData(QamKeyLearnValidator.ModControl | QamKeyLearnValidator.ModShift, 0x58u, "Ctrl + Shift + X")]
    [InlineData(QamKeyLearnValidator.ModWin, 0x47u, "Win + G")]
    public void QamKeyLearnValidator_AcceptsSafeBareSpecialKeysAndCombos(uint mods, uint vk, string expectedDisplay)
    {
        bool ok = QamKeyLearnValidator.TryValidateLearnedKey(mods, vk, out string display, out string reason);

        Assert.True(ok, $"Expected valid key but rejected: {reason}");
        Assert.Equal(expectedDisplay, display);
        Assert.Equal(string.Empty, reason);
    }

    [Theory]
    [InlineData(0u, 0x20u)] // Bare Space
    [InlineData(0u, 0x0Du)] // Bare Enter
    [InlineData(0u, 0x1Bu)] // Bare Esc
    [InlineData(0u, 0x09u)] // Bare Tab
    [InlineData(0u, 0x08u)] // Bare Backspace
    [InlineData(0u, 0x41u)] // Bare A
    [InlineData(0u, 0x31u)] // Bare 1
    [InlineData(0u, 0x10u)] // Shift alone
    [InlineData(0u, 0x11u)] // Ctrl alone
    [InlineData(0u, 0x12u)] // Alt alone
    [InlineData(0u, 0x5Bu)] // LWin alone
    [InlineData(QamKeyLearnValidator.ModControl, 0xA2u)] // LCtrl alone with mod
    [InlineData(QamKeyLearnValidator.ModAlt, 0x73u)] // Alt+F4
    [InlineData(QamKeyLearnValidator.ModControl | QamKeyLearnValidator.ModAlt, 0x2Eu)] // Ctrl+Alt+Del
    [InlineData(0u, 0x00u)] // Zero VK
    public void QamKeyLearnValidator_RejectsUnsafeBareKeysAndStandaloneModifiers(uint mods, uint vk)
    {
        bool ok = QamKeyLearnValidator.TryValidateLearnedKey(mods, vk, out string display, out string reason);

        Assert.False(ok);
        Assert.Equal(string.Empty, display);
        Assert.False(string.IsNullOrWhiteSpace(reason));
    }
}

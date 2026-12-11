using HaloDeck.App.Native;
using Xunit;

namespace HaloDeck.Tests;

public sealed class XInputAndGameFocusHandoffTests
{
    [Fact]
    public void MergeGamepadState_ShortMinValueOnAllAxes_DoesNotThrowAndWinsOverMaxValue()
    {
        var combined = new XInputGamepad
        {
            sThumbLX = short.MaxValue,
            sThumbLY = short.MaxValue,
            sThumbRX = short.MaxValue,
            sThumbRY = short.MaxValue
        };

        var extreme = new XInputGamepad
        {
            wButtons = (ushort)XInputButtons.A,
            bLeftTrigger = 200,
            bRightTrigger = 255,
            sThumbLX = short.MinValue,
            sThumbLY = short.MinValue,
            sThumbRX = short.MinValue,
            sThumbRY = short.MinValue
        };

        XInputInterop.MergeGamepadState(ref combined, in extreme);

        Assert.Equal(short.MinValue, combined.sThumbLX);
        Assert.Equal(short.MinValue, combined.sThumbLY);
        Assert.Equal(short.MinValue, combined.sThumbRX);
        Assert.Equal(short.MinValue, combined.sThumbRY);
        Assert.Equal((ushort)XInputButtons.A, combined.wButtons);
        Assert.Equal(200, combined.bLeftTrigger);
        Assert.Equal(255, combined.bRightTrigger);

        // Merging a second short.MinValue controller must also never throw OverflowException
        var secondExtreme = new XInputGamepad
        {
            sThumbLX = short.MinValue,
            sThumbLY = short.MinValue,
            sThumbRX = short.MinValue,
            sThumbRY = short.MinValue
        };
        XInputInterop.MergeGamepadState(ref combined, in secondExtreme);

        Assert.Equal(short.MinValue, combined.sThumbRY);
    }

    [Theory]
    [InlineData(short.MinValue, 0, 0, 0)]
    [InlineData(0, short.MinValue, 0, 0)]
    [InlineData(0, 0, short.MinValue, 0)]
    [InlineData(0, 0, 0, short.MinValue)]
    public void IsGamepadInputActive_ShortMinValueOnAnyAxis_ReturnsTrueWithoutOverflow(
        short lx, short ly, short rx, short ry)
    {
        var gp = new XInputGamepad
        {
            sThumbLX = lx,
            sThumbLY = ly,
            sThumbRX = rx,
            sThumbRY = ry
        };

        Assert.True(XInputInterop.IsGamepadInputActive(in gp));
    }

    [Theory]
    [InlineData("HaloDeck", "", false, true)]
    [InlineData("HaloDeck.exe", "", true, true)]
    [InlineData("LosslessScaling", "", false, true)]
    [InlineData("explorer", "", false, true)]
    [InlineData("StartMenuExperienceHost", "", false, true)]
    [InlineData("SomeUnknownProc", "Progman", false, true)]
    [InlineData("SomeUnknownProc", "WorkerW", false, true)]
    [InlineData("SomeUnknownProc", "Shell_TrayWnd", false, true)]
    [InlineData("chrome", "", true, true)]
    [InlineData("Code", "", true, true)]
    [InlineData("steam", "", true, true)]
    [InlineData("b1-Win64-Shipping", "UnrealWindow", false, false)]
    [InlineData("b1-Win64-Shipping", "UnrealWindow", true, false)]
    [InlineData("Cyberpunk2077", "W2ViewportClass", true, false)]
    public void IsExcludedGameFocusTarget_ProtectsHaloDeckLosslessAndDesktopShell(
        string processName,
        string className,
        bool strictConsoleFallback,
        bool expectedExcluded)
    {
        bool actual = HaloDeck.App.App.IsExcludedGameFocusTarget(processName, className, strictConsoleFallback);
        Assert.Equal(expectedExcluded, actual);
    }
}

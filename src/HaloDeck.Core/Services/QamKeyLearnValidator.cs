namespace HaloDeck.Core.Services;

/// <summary>
/// Pure validation and display formatting for user-learned physical QAM shortcut keys.
/// Ensures bare typing/gameplay keys cannot accidentally break normal input while allowing
/// dedicated function/special/vendor keys (F1-F24, Pause, Insert, LaunchApp, OEM) or any modifier combo.
/// </summary>
public static class QamKeyLearnValidator
{
    public const uint ModAlt = 0x0001;
    public const uint ModControl = 0x0002;
    public const uint ModShift = 0x0004;
    public const uint ModWin = 0x0008;
    public const uint ValidModifierMask = ModAlt | ModControl | ModShift | ModWin;

    public static bool IsModifierVirtualKey(uint vk) =>
        vk is 0x10 or 0x11 or 0x12 or 0x5B or 0x5C or (>= 0xA0 and <= 0xA5);

    public static bool IsSafeBareVirtualKey(uint vk) =>
        vk is (>= 0x70 and <= 0x87)  // F1..F24
            or 0x13                  // Pause
            or 0x2C                  // PrintScreen
            or 0x2D                  // Insert
            or 0x5D                  // Apps / Context Menu
            or 0x91                  // ScrollLock
            or (>= 0xA6 and <= 0xB7) // Browser / Media / LaunchApp1-2
            or (>= 0xE0 and <= 0xFE);// OEM / Vendor hardware keys

    public static bool TryValidateLearnedKey(
        uint modifiers,
        uint vk,
        out string displayText,
        out string rejectReason)
    {
        displayText = string.Empty;
        rejectReason = string.Empty;

        uint mods = modifiers & ValidModifierMask;
        if (vk is 0 or > 0xFE)
        {
            rejectReason = "无效按键，请重新按下目标快捷键";
            return false;
        }

        if (IsModifierVirtualKey(vk))
        {
            rejectReason = "请勿仅按修饰键，请按下功能键或组合键";
            return false;
        }

        if (vk == 0x1B && mods == 0)
        {
            rejectReason = "Esc 键用于取消操作，不能单独绑定为侧栏快捷键";
            return false;
        }

        if (mods == ModAlt && vk == 0x73)
        {
            rejectReason = "Alt + F4 为系统关闭窗口快捷键，请换用其他按键";
            return false;
        }

        if (mods == (ModControl | ModAlt) && vk == 0x2E)
        {
            rejectReason = "Ctrl + Alt + Delete 为系统保留快捷键，请换用其他按键";
            return false;
        }

        if (mods == 0 && !IsSafeBareVirtualKey(vk))
        {
            rejectReason = "为避免影响打字与游戏操作，常规按键请搭配 Ctrl / Alt / Shift / Win 组合使用，或直接按下 F1–F24 / 机身快捷键";
            return false;
        }

        displayText = FormatHotkeyDisplay(mods, vk);
        return true;
    }

    public static string FormatHotkeyDisplay(uint modifiers, uint vk)
    {
        uint mods = modifiers & ValidModifierMask;
        var parts = new List<string>(5);
        if ((mods & ModControl) != 0) parts.Add("Ctrl");
        if ((mods & ModAlt) != 0) parts.Add("Alt");
        if ((mods & ModShift) != 0) parts.Add("Shift");
        if ((mods & ModWin) != 0) parts.Add("Win");
        parts.Add(FormatVirtualKeyName(vk));
        return string.Join(" + ", parts);
    }

    public static string FormatVirtualKeyName(uint vk) => vk switch
    {
        0x13 => "Pause",
        0x5D => "Apps",
        0x91 => "ScrollLock",
        >= 0x70 and <= 0x87 => $"F{vk - 0x6F}",
        0xA6 => "BrowserBack",
        0xA7 => "BrowserForward",
        0xA8 => "BrowserRefresh",
        0xA9 => "BrowserStop",
        0xAA => "BrowserSearch",
        0xAB => "BrowserFavorites",
        0xAC => "BrowserHome",
        0xAD => "VolumeMute",
        0xAE => "VolumeDown",
        0xAF => "VolumeUp",
        0xB0 => "MediaNext",
        0xB1 => "MediaPrev",
        0xB2 => "MediaStop",
        0xB3 => "MediaPlay",
        0xB4 => "LaunchMail",
        0xB5 => "LaunchMedia",
        0xB6 => "LaunchApp1",
        0xB7 => "LaunchApp2",
        _ => GyroSignalProcessor.FormatVirtualKeyLabel((int)vk)
    };
}

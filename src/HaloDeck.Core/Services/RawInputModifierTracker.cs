namespace HaloDeck.Core.Services;

/// <summary>
/// Tracks live keyboard modifier state (Ctrl / Alt / Shift / Win) directly from WM_INPUT (RawInput)
/// make/break packets. Under Windows UIPI (e.g. non-elevated HaloDeck over elevated Wuthering Waves)
/// or anti-cheat hooks, GetAsyncKeyState() returns 0 while RIDEV_INPUTSINK still delivers raw packets.
/// Entries auto-expire after <see cref="StaleKeyTimeoutMs"/> so a missed break packet can never stick.
/// </summary>
public sealed class RawInputModifierTracker
{
    public const uint ModAlt = 0x0001;
    public const uint ModControl = 0x0002;
    public const uint ModShift = 0x0004;
    public const uint ModWin = 0x0008;
    public const long StaleKeyTimeoutMs = 8000;

    private readonly object _sync = new();
    private readonly Dictionary<uint, long> _downAtMs = new();

    public void UpdateKey(uint vk, bool isBreak, long nowMs)
    {
        uint canonical = NormalizeModifierVk(vk);
        if (canonical == 0)
        {
            return;
        }

        lock (_sync)
        {
            if (isBreak)
            {
                _downAtMs.Remove(canonical);
                // If generic VK_CONTROL / VK_MENU / VK_SHIFT arrives on break, clear both sides
                if (canonical == 0x11)
                {
                    _downAtMs.Remove(0xA2);
                    _downAtMs.Remove(0xA3);
                }
                else if (canonical == 0x12)
                {
                    _downAtMs.Remove(0xA4);
                    _downAtMs.Remove(0xA5);
                }
                else if (canonical == 0x10)
                {
                    _downAtMs.Remove(0xA0);
                    _downAtMs.Remove(0xA1);
                }
            }
            else
            {
                _downAtMs[canonical] = nowMs;
            }
        }
    }

    public uint GetActiveModifiers(long nowMs)
    {
        lock (_sync)
        {
            if (_downAtMs.Count == 0)
            {
                return 0;
            }

            List<uint>? expired = null;
            uint mask = 0;

            foreach (var kv in _downAtMs)
            {
                if (nowMs - kv.Value > StaleKeyTimeoutMs || nowMs < kv.Value - 1000)
                {
                    expired ??= new List<uint>();
                    expired.Add(kv.Key);
                    continue;
                }

                mask |= VkToModifierBit(kv.Key);
            }

            if (expired is not null)
            {
                foreach (var k in expired)
                {
                    _downAtMs.Remove(k);
                }
            }

            return mask;
        }
    }

    public void Reset()
    {
        lock (_sync)
        {
            _downAtMs.Clear();
        }
    }

    private static uint NormalizeModifierVk(uint vk) => vk switch
    {
        0x11 or 0xA2 or 0xA3 => vk, // Ctrl
        0x12 or 0xA4 or 0xA5 => vk, // Alt
        0x10 or 0xA0 or 0xA1 => vk, // Shift
        0x5B or 0x5C => vk,         // Win
        _ => 0
    };

    private static uint VkToModifierBit(uint vk) => vk switch
    {
        0x11 or 0xA2 or 0xA3 => ModControl,
        0x12 or 0xA4 or 0xA5 => ModAlt,
        0x10 or 0xA0 or 0xA1 => ModShift,
        0x5B or 0x5C => ModWin,
        _ => 0
    };
}

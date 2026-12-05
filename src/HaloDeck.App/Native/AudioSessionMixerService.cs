using System.Diagnostics;
using System.Runtime.InteropServices;

namespace HaloDeck.App.Native;

public sealed class AudioSessionItem
{
    public int Pid { get; set; }
    public string ProcessName { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public int VolumePercent { get; set; } = 100;
    public bool IsMuted { get; set; }
    public bool IsActive { get; set; }
    public bool IsSystemSounds { get; set; }
}

/// <summary>
/// Zero-dependency Windows Core Audio (WASAPI) per-application volume &amp; mute mixer.
/// Used both by the QAM/Console Audio Mixer panel and by Game Fridge Pro auto-mute/unmute.
/// </summary>
public static class AudioSessionMixerService
{
    private const int AudioSessionStateInactive = 0;
    private const int AudioSessionStateActive = 1;
    private const int AudioSessionStateExpired = 2;

    private static readonly object ComLock = new();

    private static readonly Dictionary<string, string> FriendlyProcessNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["chrome"] = "Google Chrome",
        ["msedge"] = "Microsoft Edge",
        ["firefox"] = "Firefox",
        ["discord"] = "Discord",
        ["kook"] = "KOOK 语音",
        ["yy"] = "YY 语音",
        ["qq"] = "QQ",
        ["wechat"] = "微信",
        ["weixin"] = "微信",
        ["cloudmusic"] = "网易云音乐",
        ["qqmusic"] = "QQ 音乐",
        ["spotify"] = "Spotify",
        ["steam"] = "Steam",
        ["steamwebhelper"] = "Steam",
        ["potplayermini64"] = "PotPlayer",
        ["mpv"] = "mpv",
        ["vlc"] = "VLC"
    };

    public static List<AudioSessionItem> GetAudioSessions(int highlightPid = 0)
    {
        var byPid = new Dictionary<int, AudioSessionItem>();

        WithSessionEnumerator(enumerator =>
        {
            if (enumerator.GetCount(out int count) != 0 || count <= 0)
            {
                return;
            }

            int selfPid = Environment.ProcessId;
            for (int i = 0; i < count; i++)
            {
                IAudioSessionControl? ctrl = null;
                try
                {
                    if (enumerator.GetSession(i, out ctrl) != 0 || ctrl is null)
                    {
                        continue;
                    }

                    if (ctrl.GetState(out int state) != 0 || state == AudioSessionStateExpired)
                    {
                        continue;
                    }

                    var ctrl2 = ctrl as IAudioSessionControl2;
                    var vol = ctrl as ISimpleAudioVolume;
                    if (ctrl2 is null || vol is null)
                    {
                        continue;
                    }

                    bool isSys = ctrl2.IsSystemSoundsSession() == 0;
                    uint rawPid = 0;
                    _ = ctrl2.GetProcessId(out rawPid);
                    int pid = isSys ? 0 : (int)rawPid;

                    if (!isSys && (pid <= 0 || pid == selfPid))
                    {
                        continue;
                    }

                    float scalar = 1.0f;
                    bool muted = false;
                    _ = vol.GetMasterVolume(out scalar);
                    _ = vol.GetMute(out muted);
                    int volPct = Math.Clamp((int)Math.Round(scalar * 100f), 0, 100);
                    bool active = state == AudioSessionStateActive;

                    string sessionDisplay = string.Empty;
                    try { _ = ctrl.GetDisplayName(out sessionDisplay); } catch { }

                    if (byPid.TryGetValue(pid, out var existing))
                    {
                        existing.IsActive |= active;
                        existing.VolumePercent = Math.Max(existing.VolumePercent, volPct);
                        existing.IsMuted &= muted;
                    }
                    else
                    {
                        var (procName, displayName) = ResolveNames(pid, isSys, sessionDisplay);
                        byPid[pid] = new AudioSessionItem
                        {
                            Pid = pid,
                            ProcessName = procName,
                            DisplayName = displayName,
                            VolumePercent = volPct,
                            IsMuted = muted,
                            IsActive = active,
                            IsSystemSounds = isSys
                        };
                    }
                }
                catch
                {
                    // Skip transient or inaccessible audio sessions
                }
                finally
                {
                    if (ctrl is not null && Marshal.IsComObject(ctrl))
                    {
                        Marshal.ReleaseComObject(ctrl);
                    }
                }
            }
        });

        return byPid.Values
            .OrderByDescending(x => !x.IsSystemSounds && highlightPid > 0 && x.Pid == highlightPid)
            .ThenBy(x => x.IsSystemSounds)
            .ThenByDescending(x => x.IsActive)
            .ThenBy(x => x.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static bool SetProcessVolume(int pid, int volumePercent)
    {
        float scalar = Math.Clamp(volumePercent, 0, 100) / 100f;
        bool updated = false;
        var ctx = Guid.Empty;

        WithMatchingSessions(pid, (_, vol) =>
        {
            if (vol.SetMasterVolume(scalar, ref ctx) == 0)
            {
                updated = true;
            }
        });

        return updated;
    }

    public static bool SetProcessMuted(int pid, bool muted)
    {
        return TrySetProcessMuted(pid, muted, out _);
    }

    public static bool TrySetProcessMuted(int pid, bool muted, out bool previousMuted)
    {
        bool foundAny = false;
        bool allWereMuted = true;
        var ctx = Guid.Empty;

        WithMatchingSessions(pid, (_, vol) =>
        {
            if (vol.GetMute(out bool curMuted) == 0)
            {
                allWereMuted &= curMuted;
            }
            if (vol.SetMute(muted, ref ctx) == 0)
            {
                foundAny = true;
            }
        });

        previousMuted = foundAny && allWereMuted;
        return foundAny;
    }

    private static void WithMatchingSessions(int targetPid, Action<IAudioSessionControl2, ISimpleAudioVolume> apply)
    {
        WithSessionEnumerator(enumerator =>
        {
            if (enumerator.GetCount(out int count) != 0 || count <= 0)
            {
                return;
            }

            for (int i = 0; i < count; i++)
            {
                IAudioSessionControl? ctrl = null;
                try
                {
                    if (enumerator.GetSession(i, out ctrl) != 0 || ctrl is null)
                    {
                        continue;
                    }

                    if (ctrl.GetState(out int state) != 0 || state == AudioSessionStateExpired)
                    {
                        continue;
                    }

                    var ctrl2 = ctrl as IAudioSessionControl2;
                    var vol = ctrl as ISimpleAudioVolume;
                    if (ctrl2 is null || vol is null)
                    {
                        continue;
                    }

                    bool isSys = ctrl2.IsSystemSoundsSession() == 0;
                    uint rawPid = 0;
                    _ = ctrl2.GetProcessId(out rawPid);
                    int sessionPid = isSys ? 0 : (int)rawPid;

                    if (sessionPid == targetPid)
                    {
                        apply(ctrl2, vol);
                    }
                }
                catch
                {
                    // Skip broken sessions
                }
                finally
                {
                    if (ctrl is not null && Marshal.IsComObject(ctrl))
                    {
                        Marshal.ReleaseComObject(ctrl);
                    }
                }
            }
        });
    }

    private static void WithSessionEnumerator(Action<IAudioSessionEnumerator> action)
    {
        lock (ComLock)
        {
            IMMDeviceEnumerator? enumerator = null;
            IMMDevice? device = null;
            IAudioSessionManager2? manager = null;
            IAudioSessionEnumerator? sessionEnum = null;
            try
            {
                enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
                if (enumerator.GetDefaultAudioEndpoint(0 /* eRender */, 1 /* eMultimedia */, out device) != 0 || device is null)
                {
                    return;
                }

                Guid iid = typeof(IAudioSessionManager2).GUID;
                if (device.Activate(ref iid, 23 /* CLSCTX_ALL */, 0, out object raw) != 0 || raw is null)
                {
                    return;
                }

                manager = (IAudioSessionManager2)raw;
                if (manager.GetSessionEnumerator(out sessionEnum) != 0 || sessionEnum is null)
                {
                    return;
                }

                action(sessionEnum);
            }
            catch
            {
                // No active audio endpoint or COM unavailable
            }
            finally
            {
                if (sessionEnum is not null && Marshal.IsComObject(sessionEnum)) Marshal.ReleaseComObject(sessionEnum);
                if (manager is not null && Marshal.IsComObject(manager)) Marshal.ReleaseComObject(manager);
                if (device is not null && Marshal.IsComObject(device)) Marshal.ReleaseComObject(device);
                if (enumerator is not null && Marshal.IsComObject(enumerator)) Marshal.ReleaseComObject(enumerator);
            }
        }
    }

    private static (string ProcessName, string DisplayName) ResolveNames(int pid, bool isSystemSounds, string? sessionDisplay)
    {
        if (isSystemSounds)
        {
            return ("System", "系统提示音");
        }

        string procName = $"PID {pid}";
        string display = string.Empty;

        try
        {
            using var proc = Process.GetProcessById(pid);
            procName = proc.ProcessName;

            if (FriendlyProcessNames.TryGetValue(procName, out var friendly))
            {
                display = friendly;
            }
            else
            {
                try
                {
                    if (!string.IsNullOrWhiteSpace(proc.MainWindowTitle))
                    {
                        display = proc.MainWindowTitle.Trim();
                    }
                }
                catch { }

                if (string.IsNullOrWhiteSpace(display))
                {
                    try
                    {
                        string? desc = proc.MainModule?.FileVersionInfo?.FileDescription;
                        if (!string.IsNullOrWhiteSpace(desc))
                        {
                            display = desc.Trim();
                        }
                    }
                    catch { }
                }
            }
        }
        catch { }

        if (string.IsNullOrWhiteSpace(display) &&
            !string.IsNullOrWhiteSpace(sessionDisplay) &&
            !sessionDisplay.StartsWith("@", StringComparison.Ordinal))
        {
            display = sessionDisplay.Trim();
        }

        if (string.IsNullOrWhiteSpace(display))
        {
            display = procName;
        }

        if (display.Length > 34)
        {
            display = display[..34].TrimEnd() + "…";
        }

        return (procName, display);
    }

    #region Core Audio COM Interop

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class MMDeviceEnumeratorComObject { }

    [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        int NotImpl1();
        [PreserveSig]
        int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice ppDevice);
    }

    [Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [PreserveSig]
        int Activate(ref Guid iid, int dwClsCtx, nint pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
    }

    [Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionManager2
    {
        [PreserveSig]
        int GetAudioSessionControl(nint AudioSessionGuid, uint StreamFlags, out nint SessionControl);
        [PreserveSig]
        int GetSimpleAudioVolume(nint AudioSessionGuid, uint StreamFlags, out nint AudioVolume);
        [PreserveSig]
        int GetSessionEnumerator(out IAudioSessionEnumerator SessionEnum);
    }

    [Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionEnumerator
    {
        [PreserveSig]
        int GetCount(out int SessionCount);
        [PreserveSig]
        int GetSession(int SessionCount, out IAudioSessionControl Session);
    }

    [Guid("F4B1A599-7266-4319-A8CA-E70ACB11E8CD"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionControl
    {
        [PreserveSig]
        int GetState(out int pRetVal);
        [PreserveSig]
        int GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string pRetVal);
        [PreserveSig]
        int SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string Value, ref Guid EventContext);
        [PreserveSig]
        int GetIconPath([MarshalAs(UnmanagedType.LPWStr)] out string pRetVal);
        [PreserveSig]
        int SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string Value, ref Guid EventContext);
        [PreserveSig]
        int GetGroupingParam(out Guid pRetVal);
        [PreserveSig]
        int SetGroupingParam(ref Guid Override, ref Guid EventContext);
        [PreserveSig]
        int RegisterAudioSessionNotification(nint NewNotifications);
        [PreserveSig]
        int UnregisterAudioSessionNotification(nint NewNotifications);
    }

    [Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionControl2
    {
        // Base IAudioSessionControl slots (3..11)
        [PreserveSig]
        int GetState(out int pRetVal);
        [PreserveSig]
        int GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string pRetVal);
        [PreserveSig]
        int SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string Value, ref Guid EventContext);
        [PreserveSig]
        int GetIconPath([MarshalAs(UnmanagedType.LPWStr)] out string pRetVal);
        [PreserveSig]
        int SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string Value, ref Guid EventContext);
        [PreserveSig]
        int GetGroupingParam(out Guid pRetVal);
        [PreserveSig]
        int SetGroupingParam(ref Guid Override, ref Guid EventContext);
        [PreserveSig]
        int RegisterAudioSessionNotification(nint NewNotifications);
        [PreserveSig]
        int UnregisterAudioSessionNotification(nint NewNotifications);

        // IAudioSessionControl2 slots (12..16)
        [PreserveSig]
        int GetSessionIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string pRetVal);
        [PreserveSig]
        int GetSessionInstanceIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string pRetVal);
        [PreserveSig]
        int GetProcessId(out uint pRetVal);
        [PreserveSig]
        int IsSystemSoundsSession();
        [PreserveSig]
        int SetDuckingPreference([MarshalAs(UnmanagedType.Bool)] bool optOut);
    }

    [Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISimpleAudioVolume
    {
        [PreserveSig]
        int SetMasterVolume(float fLevel, ref Guid EventContext);
        [PreserveSig]
        int GetMasterVolume(out float pfLevel);
        [PreserveSig]
        int SetMute([MarshalAs(UnmanagedType.Bool)] bool bMute, ref Guid EventContext);
        [PreserveSig]
        int GetMute([MarshalAs(UnmanagedType.Bool)] out bool pbMute);
    }

    #endregion
}

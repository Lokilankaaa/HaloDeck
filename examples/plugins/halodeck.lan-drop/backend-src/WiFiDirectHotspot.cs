using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace HaloDeck.Plugin.LanDrop;

/// <summary>
/// Zero-dependency Windows 11 Wi-Fi Direct Legacy SoftAP controller using direct combase.dll
/// WinRT activation and COM vtable calls (zero NuGet packages, zero Microsoft.Windows.SDK.NET.dll).
/// </summary>
internal sealed unsafe class WiFiDirectHotspot : IDisposable
{
    private const int RO_INIT_MULTITHREADED = 1;
    private const int RPC_E_CHANGED_MODE = unchecked((int)0x80010106);

    private const int ListenStateDiscoverabilityNormal = 1;
    private const int PublisherStatusStarted = 1;
    private const int PublisherStatusAborted = 3;

    // Exact WinRT IIDs verified against Windows.Devices.winmd & Windows.Security.winmd
    private static readonly Guid IidPublisher = new("b35a2d1a-9b1f-45d9-925a-694d66df68ef");
    private static readonly Guid IidAdvertisement = new("ab511a2d-2a06-49a1-a584-61435c7905a6");
    private static readonly Guid IidLegacySettings = new("a64fdbba-f2fd-4567-a91b-f5c2f5321057");
    private static readonly Guid IidPasswordCredential = new("6ab18989-c720-41a7-a6c1-feadb36329a0");

    private readonly object _sync = new();
    private nint _publisher;

    public bool IsActive
    {
        get { lock (_sync) { return _publisher != 0; } }
    }

    public HotspotResult Start(string? preferredSuffix = null)
    {
        lock (_sync)
        {
            StopLocked();

            int hrInit = RoInitialize(RO_INIT_MULTITHREADED);
            if (hrInit < 0 && hrInit != RPC_E_CHANGED_MODE)
            {
                return HotspotResult.Fail($"RoInitialize failed (0x{hrInit:X8})");
            }

            nint pubRaw = 0;
            nint pub = 0;
            nint advRaw = 0;
            nint adv = 0;
            nint legacyRaw = 0;
            nint legacy = 0;
            nint credRaw = 0;
            nint cred = 0;
            nint readCredRaw = 0;
            nint readCred = 0;

            try
            {
                pubRaw = ActivateInstance("Windows.Devices.WiFiDirect.WiFiDirectAdvertisementPublisher");
                pub = QueryInterface(pubRaw, IidPublisher);

                // [6] get_Advertisement
                CheckHr(((delegate* unmanaged[Stdcall]<nint, nint*, int>)Vtbl(pub, 6))(pub, &advRaw), "get_Advertisement");
                adv = QueryInterface(advRaw, IidAdvertisement);

                // [11] put_IsAutonomousGroupOwnerEnabled(true)
                CheckHr(((delegate* unmanaged[Stdcall]<nint, byte, int>)Vtbl(adv, 11))(adv, 1), "put_IsAutonomousGroupOwnerEnabled");

                // [9] put_ListenStateDiscoverability(Normal = 1)
                CheckHr(((delegate* unmanaged[Stdcall]<nint, int, int>)Vtbl(adv, 9))(adv, ListenStateDiscoverabilityNormal), "put_ListenStateDiscoverability");

                // [12] get_LegacySettings
                CheckHr(((delegate* unmanaged[Stdcall]<nint, nint*, int>)Vtbl(adv, 12))(adv, &legacyRaw), "get_LegacySettings");
                legacy = QueryInterface(legacyRaw, IidLegacySettings);

                // [7] put_IsEnabled(true)
                CheckHr(((delegate* unmanaged[Stdcall]<nint, byte, int>)Vtbl(legacy, 7))(legacy, 1), "LegacySettings.put_IsEnabled");

                string suffix = NormalizeSuffix(preferredSuffix);
                string desiredSsid = $"DIRECT-HD-HaloDeck-{suffix}";
                string desiredPass = GeneratePassphrase();

                // [9] put_Ssid
                nint hSsid = CreateHString(desiredSsid);
                try
                {
                    CheckHr(((delegate* unmanaged[Stdcall]<nint, nint, int>)Vtbl(legacy, 9))(legacy, hSsid), "LegacySettings.put_Ssid");
                }
                finally { DeleteHString(hSsid); }

                // Activate default PasswordCredential and set Password (CreatePasswordCredential rejects empty resource/userName)
                credRaw = ActivateInstance("Windows.Security.Credentials.PasswordCredential");
                cred = QueryInterface(credRaw, IidPasswordCredential);
                nint hPass = CreateHString(desiredPass);
                try
                {
                    // [11] IPasswordCredential.put_Password
                    CheckHr(((delegate* unmanaged[Stdcall]<nint, nint, int>)Vtbl(cred, 11))(cred, hPass), "PasswordCredential.put_Password");
                }
                finally { DeleteHString(hPass); }

                // [11] LegacySettings.put_Passphrase
                CheckHr(((delegate* unmanaged[Stdcall]<nint, nint, int>)Vtbl(legacy, 11))(legacy, cred), "LegacySettings.put_Passphrase");

                // [10] Publisher.Start()
                CheckHr(((delegate* unmanaged[Stdcall]<nint, int>)Vtbl(pub, 10))(pub), "Publisher.Start");

                // Poll up to 6 seconds (every 200ms) for PublisherStatus.Started + Wi-Fi Direct virtual adapter IPv4
                string? foundIp = null;
                int lastStatus = 0;
                for (int attempt = 0; attempt < 30; attempt++)
                {
                    CheckHr(((delegate* unmanaged[Stdcall]<nint, int*, int>)Vtbl(pub, 7))(pub, &lastStatus), "Publisher.get_Status");
                    if (lastStatus == PublisherStatusAborted)
                    {
                        try { ((delegate* unmanaged[Stdcall]<nint, int>)Vtbl(pub, 11))(pub); } catch { }
                        return HotspotResult.Fail("Wi-Fi Direct publisher aborted (Wi-Fi radio off or adapter unsupported)");
                    }

                    if (lastStatus == PublisherStatusStarted)
                    {
                        foundIp = FindWiFiDirectIpv4();
                        if (!string.IsNullOrEmpty(foundIp))
                        {
                            break;
                        }
                    }

                    Thread.Sleep(200);
                }

                if (lastStatus != PublisherStatusStarted)
                {
                    try { ((delegate* unmanaged[Stdcall]<nint, int>)Vtbl(pub, 11))(pub); } catch { }
                    return HotspotResult.Fail($"Wi-Fi Direct hotspot did not reach Started state (status={lastStatus})");
                }

                // Read back the actual broadcast SSID & passphrase after Start()
                string actualSsid = desiredSsid;
                string actualPass = desiredPass;

                nint hActualSsid = 0;
                if (((delegate* unmanaged[Stdcall]<nint, nint*, int>)Vtbl(legacy, 8))(legacy, &hActualSsid) >= 0 && hActualSsid != 0)
                {
                    try
                    {
                        string read = ReadHString(hActualSsid);
                        if (!string.IsNullOrWhiteSpace(read)) actualSsid = read;
                    }
                    finally { DeleteHString(hActualSsid); }
                }

                if (((delegate* unmanaged[Stdcall]<nint, nint*, int>)Vtbl(legacy, 10))(legacy, &readCredRaw) >= 0 && readCredRaw != 0)
                {
                    readCred = QueryInterface(readCredRaw, IidPasswordCredential);
                    nint hActualPass = 0;
                    if (((delegate* unmanaged[Stdcall]<nint, nint*, int>)Vtbl(readCred, 10))(readCred, &hActualPass) >= 0 && hActualPass != 0)
                    {
                        try
                        {
                            string readP = ReadHString(hActualPass);
                            if (!string.IsNullOrWhiteSpace(readP)) actualPass = readP;
                        }
                        finally { DeleteHString(hActualPass); }
                    }
                }

                string ip = foundIp ?? "192.168.137.1";
                _publisher = pub;
                pub = 0; // ownership transferred to _publisher
                return new HotspotResult(true, actualSsid, actualPass, ip, "");
            }
            catch (Exception ex)
            {
                if (pub != 0)
                {
                    try { ((delegate* unmanaged[Stdcall]<nint, int>)Vtbl(pub, 11))(pub); } catch { }
                }
                return HotspotResult.Fail(ex.Message);
            }
            finally
            {
                ReleaseCom(readCred);
                ReleaseCom(readCredRaw);
                ReleaseCom(cred);
                ReleaseCom(credRaw);
                ReleaseCom(legacy);
                ReleaseCom(legacyRaw);
                ReleaseCom(adv);
                ReleaseCom(advRaw);
                ReleaseCom(pub);
                ReleaseCom(pubRaw);
            }
        }
    }

    public void Stop()
    {
        lock (_sync)
        {
            StopLocked();
        }
    }

    public void Dispose() => Stop();

    private void StopLocked()
    {
        if (_publisher == 0) return;
        nint pub = _publisher;
        _publisher = 0;
        try
        {
            ((delegate* unmanaged[Stdcall]<nint, int>)Vtbl(pub, 11))(pub);
        }
        catch { }
        finally
        {
            ReleaseCom(pub);
        }
    }

    public static string BuildWifiQrPayload(string ssid, string password) =>
        $"WIFI:T:WPA;S:{EscapeWifiField(ssid)};P:{EscapeWifiField(password)};;";

    public static string EscapeWifiField(string value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        var sb = new StringBuilder(value.Length + 8);
        foreach (char ch in value)
        {
            if (ch is '\\' or ';' or ',' or '"' or ':')
            {
                sb.Append('\\');
            }
            sb.Append(ch);
        }
        return sb.ToString();
    }

    private static string? FindWiFiDirectIpv4()
    {
        string? secondary = null;
        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up) continue;
                bool isWfdDesc = nic.Description.Contains("Wi-Fi Direct", StringComparison.OrdinalIgnoreCase) ||
                                 nic.Name.Contains("Wi-Fi Direct", StringComparison.OrdinalIgnoreCase);

                foreach (var ua in nic.GetIPProperties().UnicastAddresses)
                {
                    if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                    string ip = ua.Address.ToString();
                    if (ip.StartsWith("127.", StringComparison.Ordinal) || ip.StartsWith("169.254.", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    if (ip == "192.168.137.1") return ip;
                    if (ip.StartsWith("192.168.137.", StringComparison.Ordinal)) return ip;
                    if (ip.StartsWith("192.168.173.", StringComparison.Ordinal) || isWfdDesc)
                    {
                        secondary ??= ip;
                    }
                }
            }
        }
        catch { }
        return secondary;
    }

    private static string NormalizeSuffix(string? preferred)
    {
        if (!string.IsNullOrWhiteSpace(preferred))
        {
            var sb = new StringBuilder();
            foreach (char c in preferred.ToUpperInvariant())
            {
                if (char.IsAsciiLetterOrDigit(c)) sb.Append(c);
                if (sb.Length == 4) break;
            }
            if (sb.Length > 0) return sb.ToString();
        }

        Span<byte> b = stackalloc byte[2];
        RandomNumberGenerator.Fill(b);
        return Convert.ToHexString(b);
    }

    private static string GeneratePassphrase()
    {
        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        Span<byte> bytes = stackalloc byte[8];
        RandomNumberGenerator.Fill(bytes);
        Span<char> chars = stackalloc char[8];
        for (int i = 0; i < 8; i++) chars[i] = alphabet[bytes[i] % alphabet.Length];
        return new string(chars);
    }

    private static nint Vtbl(nint obj, int slot) => ((nint*)*(nint*)obj)[slot];

    private static void CheckHr(int hr, string op)
    {
        if (hr < 0)
        {
            throw new COMException($"{op} failed (HRESULT 0x{hr:X8})", hr);
        }
    }

    private static nint ActivateInstance(string className)
    {
        nint hClass = CreateHString(className);
        try
        {
            CheckHr(RoActivateInstance(hClass, out nint instance), $"RoActivateInstance({className})");
            return instance;
        }
        finally { DeleteHString(hClass); }
    }

    private static nint QueryInterface(nint obj, Guid iid)
    {
        nint target = 0;
        CheckHr(((delegate* unmanaged[Stdcall]<nint, Guid*, nint*, int>)Vtbl(obj, 0))(obj, &iid, &target), $"QueryInterface({iid})");
        return target;
    }

    private static void ReleaseCom(nint obj)
    {
        if (obj == 0) return;
        try { ((delegate* unmanaged[Stdcall]<nint, uint>)Vtbl(obj, 2))(obj); } catch { }
    }

    private static nint CreateHString(string text)
    {
        CheckHr(WindowsCreateString(text, (uint)text.Length, out nint hstr), "WindowsCreateString");
        return hstr;
    }

    private static void DeleteHString(nint hstr)
    {
        if (hstr != 0) _ = WindowsDeleteString(hstr);
    }

    private static string ReadHString(nint hstr)
    {
        if (hstr == 0) return "";
        nint buf = WindowsGetStringRawBuffer(hstr, out uint len);
        return buf == 0 || len == 0 ? "" : Marshal.PtrToStringUni(buf, (int)len);
    }

    [DllImport("combase.dll")]
    private static extern int RoInitialize(int initType);

    [DllImport("combase.dll")]
    private static extern int RoActivateInstance(nint activatableClassId, out nint instance);

    [DllImport("combase.dll", CharSet = CharSet.Unicode)]
    private static extern int WindowsCreateString(string sourceString, uint length, out nint hstring);

    [DllImport("combase.dll")]
    private static extern int WindowsDeleteString(nint hstring);

    [DllImport("combase.dll")]
    private static extern nint WindowsGetStringRawBuffer(nint hstring, out uint length);

    internal sealed record HotspotResult(bool Ok, string Ssid, string Password, string Ip, string Error)
    {
        public static HotspotResult Fail(string error) => new(false, "", "", "", error);
    }
}

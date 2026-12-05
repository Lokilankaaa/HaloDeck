using System.Text.Json;
using HaloDeck.Core.Models;

namespace HaloDeck.Core.Services;

public sealed class GameCompatPresetEntry
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string[] SteamAppIds { get; set; } = Array.Empty<string>();
    public string[] ExeKeywords { get; set; } = Array.Empty<string>();
    public string[] TitleKeywords { get; set; } = Array.Empty<string>();
    public string RecommendedProxyDll { get; set; } = "dxgi.dll";
    public bool? StreamlineSpoofing { get; set; }
    public bool? EnableOptiPatcher { get; set; }
    public string RecommendedFgInput { get; set; } = "auto";
    public string Status { get; set; } = "verified"; // "verified" | "caution"
    public string Note { get; set; } = string.Empty;
}

public sealed class GameCompatCatalogFile
{
    public int SchemaVersion { get; set; } = 1;
    public string UpdatedAt { get; set; } = string.Empty;
    public List<GameCompatPresetEntry> Games { get; set; } = new();
}

/// <summary>
/// Built-in and community-extensible OptiScaler per-game compatibility preset database
/// (Proxy DLL recommendation, Streamline/OptiPatcher hints, and tested notes).
/// Matches detected games by Steam AppID first, then executable name, then normalized title.
/// </summary>
public sealed class GameCompatibilityCatalog
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly List<GameCompatPresetEntry> _entries;

    public GameCompatibilityCatalog(IEnumerable<GameCompatPresetEntry>? entries = null)
    {
        _entries = entries is not null
            ? entries.Where(e => e is not null).ToList()
            : LoadDefaultEntries();
    }

    public int Count => _entries.Count;
    public IReadOnlyList<GameCompatPresetEntry> AllEntries => _entries;

    public static GameCompatibilityCatalog LoadFromAppBaseOrDefault(string? baseDir = null)
    {
        string root = string.IsNullOrWhiteSpace(baseDir) ? AppContext.BaseDirectory : baseDir;
        string[] candidatePaths =
        [
            Path.Combine(root, "compat-presets.json"),
            Path.Combine(root, "plugins", "compat-presets.json")
        ];

        foreach (string path in candidatePaths)
        {
            try
            {
                if (File.Exists(path))
                {
                    string json = File.ReadAllText(path);
                    var doc = JsonSerializer.Deserialize<GameCompatCatalogFile>(json, JsonOpts);
                    if (doc?.Games is { Count: > 0 })
                    {
                        return new GameCompatibilityCatalog(doc.Games);
                    }
                }
            }
            catch
            {
                // Fall back to embedded defaults
            }
        }

        return new GameCompatibilityCatalog(LoadDefaultEntries());
    }

    public GameCompatPresetEntry? Match(GameEntry? game)
    {
        if (game is null) return null;
        return Match(game.Id, game.Title, game.MainExecutablePath);
    }

    public GameCompatPresetEntry? Match(string? gameId, string? title, string? executablePath)
    {
        string steamId = ExtractSteamAppId(gameId);
        if (!string.IsNullOrEmpty(steamId))
        {
            foreach (var entry in _entries)
            {
                if (entry.SteamAppIds.Any(id => string.Equals(id, steamId, StringComparison.OrdinalIgnoreCase)))
                {
                    return entry;
                }
            }
        }

        string exeName = string.IsNullOrWhiteSpace(executablePath)
            ? string.Empty
            : Path.GetFileNameWithoutExtension(executablePath);
        if (!string.IsNullOrEmpty(exeName))
        {
            foreach (var entry in _entries)
            {
                if (entry.ExeKeywords.Any(k => !string.IsNullOrWhiteSpace(k) &&
                                               exeName.Contains(k, StringComparison.OrdinalIgnoreCase)))
                {
                    return entry;
                }
            }
        }

        string cleanTitle = NormalizeToken(title);
        if (!string.IsNullOrEmpty(cleanTitle))
        {
            foreach (var entry in _entries)
            {
                if (entry.TitleKeywords.Any(k => !string.IsNullOrWhiteSpace(k) &&
                                                 cleanTitle.Contains(NormalizeToken(k), StringComparison.OrdinalIgnoreCase)))
                {
                    return entry;
                }
            }
        }

        return null;
    }

    public static OptiScalerConfig ApplyCompatHint(OptiScalerConfig current, GameCompatPresetEntry compat, bool isNvidiaGpu)
    {
        var next = current.Clone();
        if (!string.IsNullOrWhiteSpace(compat.RecommendedProxyDll))
        {
            next.ProxyDllName = compat.RecommendedProxyDll.Trim();
        }
        if (compat.StreamlineSpoofing.HasValue && !isNvidiaGpu)
        {
            next.StreamlineSpoofing = compat.StreamlineSpoofing.Value;
        }
        if (compat.EnableOptiPatcher.HasValue && !isNvidiaGpu)
        {
            next.EnableOptiPatcher = compat.EnableOptiPatcher.Value;
        }
        if (!string.IsNullOrWhiteSpace(compat.RecommendedFgInput))
        {
            next.FgInputMode = compat.RecommendedFgInput.Trim().ToLowerInvariant();
        }
        return next;
    }

    private static string ExtractSteamAppId(string? gameId)
    {
        if (string.IsNullOrWhiteSpace(gameId)) return string.Empty;
        string s = gameId.Trim();
        if (s.StartsWith("steam:", StringComparison.OrdinalIgnoreCase))
        {
            return s[6..].Trim();
        }
        return s.All(char.IsDigit) ? s : string.Empty;
    }

    private static string NormalizeToken(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;
        Span<char> buf = stackalloc char[Math.Min(text.Length, 160)];
        int n = 0;
        foreach (char c in text)
        {
            if (n >= buf.Length) break;
            if (char.IsLetterOrDigit(c))
            {
                buf[n++] = char.ToLowerInvariant(c);
            }
        }
        return new string(buf[..n]);
    }

    private static List<GameCompatPresetEntry> LoadDefaultEntries() =>
    [
        new()
        {
            Id = "black-myth-wukong",
            Title = "黑神话：悟空 (Black Myth: Wukong)",
            SteamAppIds = ["2358720"],
            ExeKeywords = ["b1-Win64-Shipping"],
            TitleKeywords = ["Black Myth", "黑神话", "Wukong"],
            RecommendedProxyDll = "dxgi.dll",
            StreamlineSpoofing = true,
            EnableOptiPatcher = true,
            RecommendedFgInput = "dlssg",
            Note = "推荐 dxgi.dll + 游戏内开启 DLSS 与帧生成；AMD 建议开启 OptiPatcher。"
        },
        new()
        {
            Id = "cyberpunk-2077",
            Title = "赛博朋克 2077 (Cyberpunk 2077)",
            SteamAppIds = ["1091500"],
            ExeKeywords = ["Cyberpunk2077"],
            TitleKeywords = ["Cyberpunk 2077", "赛博朋克"],
            RecommendedProxyDll = "dxgi.dll",
            StreamlineSpoofing = true,
            EnableOptiPatcher = true,
            RecommendedFgInput = "dlssg",
            Note = "完美支持 dxgi.dll；N 卡 RTX 20/30 可直接用 DLSS + XeFG/Nukem 解锁帧生成。"
        },
        new()
        {
            Id = "monster-hunter-wilds",
            Title = "怪物猎人：荒野 (Monster Hunter Wilds)",
            SteamAppIds = ["2246340"],
            ExeKeywords = ["MonsterHunterWilds"],
            TitleKeywords = ["Monster Hunter Wilds", "怪物猎人荒野"],
            RecommendedProxyDll = "dxgi.dll",
            StreamlineSpoofing = true,
            EnableOptiPatcher = true,
            RecommendedFgInput = "auto",
            Note = "推荐 dxgi.dll；RE 引擎若使用 REFramework 请将代理切换为 winmm.dll 防冲突。"
        },
        new()
        {
            Id = "elden-ring",
            Title = "艾尔登法环 (Elden Ring)",
            SteamAppIds = ["1245620"],
            ExeKeywords = ["eldenring"],
            TitleKeywords = ["Elden Ring", "艾尔登法环"],
            RecommendedProxyDll = "dxgi.dll",
            StreamlineSpoofing = false,
            EnableOptiPatcher = false,
            RecommendedFgInput = "upscaler",
            Status = "caution",
            Note = "仅限离线禁用 EAC 时使用！联机切勿注入任何 DLL。"
        }
    ];
}

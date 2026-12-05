using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using HaloDeck.Core.Models;
using HaloDeck.Core.Plugins;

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
    public string Status { get; set; } = "verified"; // "verified" | "caution" | "not_working"
    public string Note { get; set; } = string.Empty;
    public string SupportedInputs { get; set; } = string.Empty;
    public string WikiUrl { get; set; } = string.Empty;
    public string Source { get; set; } = "curated"; // "curated" | "optiscaler-wiki"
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
    public const string OfficialWikiCompatibilityUrl =
        "https://raw.githubusercontent.com/wiki/optiscaler/OptiScaler/Compatibility-List.md";

    private const string WikiBasePageUrl = "https://github.com/optiscaler/OptiScaler/wiki/";

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = false
    };

    private static readonly Regex MdLinkRegex = new(@"\[([^\]]+)\]\(([^)]+)\)", RegexOptions.Compiled);
    private static readonly Regex ProxyDllHintRegex = new(@"\b(winmm|version|dinput8|dbghelp|dxgi)\.dll\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex WhitespaceCollapseRegex = new(@"\s+", RegexOptions.Compiled);

    private readonly List<GameCompatPresetEntry> _entries;

    public GameCompatibilityCatalog(
        IEnumerable<GameCompatPresetEntry>? entries = null,
        string? lastSyncedAt = null)
    {
        _entries = entries is not null
            ? entries.Where(e => e is not null).ToList()
            : LoadDefaultEntries();
        LastSyncedAt = lastSyncedAt ?? string.Empty;
    }

    public int Count => _entries.Count;
    public int CuratedCount => _entries.Count(e => !string.Equals(e.Source, "optiscaler-wiki", StringComparison.OrdinalIgnoreCase));
    public int WikiCount => _entries.Count(e => string.Equals(e.Source, "optiscaler-wiki", StringComparison.OrdinalIgnoreCase));
    public string LastSyncedAt { get; }
    public IReadOnlyList<GameCompatPresetEntry> AllEntries => _entries;

    public static string GetDefaultWikiCachePath() =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "HaloDeck",
            "compat-wiki-cache.json");

    public static GameCompatibilityCatalog LoadWithWikiCache(string? baseDir = null, string? cachePath = null)
    {
        var curatedCatalog = LoadFromAppBaseOrDefault(baseDir);
        string path = string.IsNullOrWhiteSpace(cachePath) ? GetDefaultWikiCachePath() : cachePath;
        try
        {
            if (File.Exists(path))
            {
                string json = File.ReadAllText(path);
                var doc = JsonSerializer.Deserialize<GameCompatCatalogFile>(json, JsonOpts);
                if (doc?.Games is { Count: > 0 })
                {
                    var (merged, _) = MergeEntries(curatedCatalog.AllEntries, doc.Games);
                    return new GameCompatibilityCatalog(merged, doc.UpdatedAt);
                }
            }
        }
        catch
        {
            // Ignore corrupted cache and fall back to curated catalog
        }
        return curatedCatalog;
    }

    public static (List<GameCompatPresetEntry> Merged, int AddedWikiCount) MergeEntries(
        IReadOnlyList<GameCompatPresetEntry> curated,
        IReadOnlyList<GameCompatPresetEntry> wiki)
    {
        var merged = new List<GameCompatPresetEntry>(curated.Count + wiki.Count);
        var tokenToCurated = new Dictionary<string, GameCompatPresetEntry>(StringComparer.OrdinalIgnoreCase);

        foreach (var c in curated)
        {
            var copy = CloneEntry(c);
            if (string.IsNullOrWhiteSpace(copy.Source)) copy.Source = "curated";
            merged.Add(copy);

            foreach (var kw in copy.TitleKeywords)
            {
                string tk = NormalizeToken(kw);
                if (tk.Length >= 3) tokenToCurated.TryAdd(tk, copy);
            }
            string titleTk = NormalizeToken(copy.Title);
            if (titleTk.Length >= 3) tokenToCurated.TryAdd(titleTk, copy);
        }

        var seenWikiTokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int added = 0;
        foreach (var w in wiki)
        {
            if (w is null || string.IsNullOrWhiteSpace(w.Title)) continue;
            string wTok = NormalizeToken(w.Title);
            if (string.IsNullOrEmpty(wTok) || !seenWikiTokens.Add(wTok)) continue;

            GameCompatPresetEntry? matchedCurated = null;
            if (tokenToCurated.TryGetValue(wTok, out var exact))
            {
                matchedCurated = exact;
            }
            else
            {
                foreach (var kv in tokenToCurated)
                {
                    if (kv.Key.Length >= 5 && (wTok.Contains(kv.Key, StringComparison.OrdinalIgnoreCase) || kv.Key.Contains(wTok, StringComparison.OrdinalIgnoreCase)))
                    {
                        matchedCurated = kv.Value;
                        break;
                    }
                }
            }

            if (matchedCurated is not null)
            {
                if (string.IsNullOrWhiteSpace(matchedCurated.WikiUrl) && !string.IsNullOrWhiteSpace(w.WikiUrl))
                {
                    matchedCurated.WikiUrl = w.WikiUrl;
                }
                if (string.IsNullOrWhiteSpace(matchedCurated.SupportedInputs) && !string.IsNullOrWhiteSpace(w.SupportedInputs))
                {
                    matchedCurated.SupportedInputs = w.SupportedInputs;
                }
                continue;
            }

            var wCopy = CloneEntry(w);
            wCopy.Source = "optiscaler-wiki";
            merged.Add(wCopy);
            added++;
        }

        return (merged, added);
    }

    public static List<GameCompatPresetEntry> ParseWikiCompatibilityMarkdown(string markdown)
    {
        var results = new List<GameCompatPresetEntry>();
        if (string.IsNullOrWhiteSpace(markdown)) return results;

        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var lines = markdown.Split('\n');
        foreach (var rawLine in lines)
        {
            string line = rawLine.Trim();
            if (!line.StartsWith('|') || line.StartsWith("| Game", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith("| ----", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith("|---", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var cells = line.Trim('|').Split('|');
            if (cells.Length < 4) continue;

            string gameCell = cells[0].Trim();
            string compatCell = cells[1].Trim();
            string inputsCell = cells[2].Trim();
            string optiCell = cells[3].Trim();
            string notesCell = cells.Length >= 5 ? cells[4].Trim() : string.Empty;

            // Only parse actual compatibility rows (must carry a known status marker)
            bool hasCheck = compatCell.Contains('✅') || compatCell.Contains(":white_check_mark:", StringComparison.OrdinalIgnoreCase);
            bool hasCross = compatCell.Contains('❌') || compatCell.Contains(":x:", StringComparison.OrdinalIgnoreCase);
            bool hasDash = compatCell.Contains('➖') || compatCell.Contains('⚠');
            if (!hasCheck && !hasCross && !hasDash) continue;

            string title = gameCell;
            string wikiUrl = string.Empty;
            var linkMatch = MdLinkRegex.Match(gameCell);
            if (linkMatch.Success)
            {
                title = linkMatch.Groups[1].Value.Trim();
                string target = linkMatch.Groups[2].Value.Trim();
                if (!string.IsNullOrWhiteSpace(target))
                {
                    wikiUrl = target.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                        ? target
                        : WikiBasePageUrl + target.TrimStart('/');
                }
            }
            title = CleanMarkdownInline(title);
            if (string.IsNullOrWhiteSpace(title)) continue;

            string normToken = NormalizeToken(title);
            if (normToken.Length < 2) continue;

            string id = $"wiki-{normToken}";
            if (!seenIds.Add(id)) continue;

            string cleanInputs = CleanMarkdownInline(inputsCell);
            string cleanNotes = CleanMarkdownInline(notesCell);

            bool hasAntiCheatHint =
                cleanNotes.Contains("EAC", StringComparison.OrdinalIgnoreCase) ||
                cleanNotes.Contains("Anti-Cheat", StringComparison.OrdinalIgnoreCase) ||
                cleanNotes.Contains("AntiCheat", StringComparison.OrdinalIgnoreCase) ||
                cleanNotes.Contains("BattlEye", StringComparison.OrdinalIgnoreCase);

            string status = hasCross
                ? "not_working"
                : ((hasDash || hasAntiCheatHint) ? "caution" : "verified");

            string proxyDll = "dxgi.dll";
            var proxyMatch = ProxyDllHintRegex.Match(cleanNotes);
            if (proxyMatch.Success)
            {
                proxyDll = proxyMatch.Groups[1].Value.ToLowerInvariant() + ".dll";
            }

            bool optiPatcher = optiCell.Contains('✨') ||
                               optiCell.Contains("sparkles", StringComparison.OrdinalIgnoreCase) ||
                               optiCell.Contains("yes", StringComparison.OrdinalIgnoreCase);

            string fgInput = (cleanNotes.Contains("DLSSG", StringComparison.OrdinalIgnoreCase) ||
                              cleanNotes.Contains("DLSS-G", StringComparison.OrdinalIgnoreCase))
                ? "dlssg"
                : "auto";

            results.Add(new GameCompatPresetEntry
            {
                Id = id,
                Title = title,
                TitleKeywords = [title],
                RecommendedProxyDll = proxyDll,
                StreamlineSpoofing = cleanInputs.Contains("DLSS", StringComparison.OrdinalIgnoreCase),
                EnableOptiPatcher = optiPatcher,
                RecommendedFgInput = fgInput,
                Status = status,
                Note = string.IsNullOrWhiteSpace(cleanNotes)
                    ? (string.IsNullOrWhiteSpace(cleanInputs)
                        ? "OptiScaler 官方社区列表已验证兼容。"
                        : $"OptiScaler 官方社区已验证，支持输入：{cleanInputs}。")
                    : cleanNotes,
                SupportedInputs = cleanInputs,
                WikiUrl = wikiUrl,
                Source = "optiscaler-wiki"
            });
        }

        return results;
    }

    public static async Task<(bool Ok, GameCompatibilityCatalog? Catalog, int TotalCount, int WikiCount, string UpdatedAt, string Message)>
        SyncOfficialWikiAsync(
            string? baseDir = null,
            string? cachePath = null,
            string? mirrorPrefix = null,
            CancellationToken ct = default)
    {
        var urls = new List<string>();
        string normMirror = PluginRegistryClient.NormalizeMirrorPrefix(mirrorPrefix);
        if (!string.IsNullOrEmpty(normMirror))
        {
            urls.Add(normMirror + OfficialWikiCompatibilityUrl);
        }
        urls.Add(OfficialWikiCompatibilityUrl);

        string? markdown = null;
        string? lastErr = null;
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("HaloDeck/0.7 (+https://github.com/Lokilankaaa/HaloDeck)");

        foreach (string url in urls)
        {
            try
            {
                using var resp = await http.GetAsync(url, ct).ConfigureAwait(false);
                if (resp.IsSuccessStatusCode)
                {
                    string text = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                    if (text.Length > 2000 && text.Contains("| Game", StringComparison.OrdinalIgnoreCase))
                    {
                        markdown = text;
                        break;
                    }
                }
                else
                {
                    lastErr = $"HTTP {(int)resp.StatusCode}";
                }
            }
            catch (Exception ex)
            {
                lastErr = ex.Message;
            }
        }

        if (string.IsNullOrWhiteSpace(markdown))
        {
            return (false, null, 0, 0, string.Empty, $"同步 OptiScaler 官方 Wiki 失败（{lastErr ?? "网络不可达"}），当前继续使用本地内置配置库。");
        }

        var parsed = ParseWikiCompatibilityMarkdown(markdown);
        if (parsed.Count == 0)
        {
            return (false, null, 0, 0, string.Empty, "官方 Wiki 列表解析为空，已保留本地配置库。");
        }

        string updatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
        string targetCache = string.IsNullOrWhiteSpace(cachePath) ? GetDefaultWikiCachePath() : cachePath;
        try
        {
            string? dir = Path.GetDirectoryName(targetCache);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var cacheDoc = new GameCompatCatalogFile
            {
                SchemaVersion = 1,
                UpdatedAt = updatedAt,
                Games = parsed
            };
            await File.WriteAllTextAsync(targetCache, JsonSerializer.Serialize(cacheDoc, JsonOpts), ct).ConfigureAwait(false);
        }
        catch
        {
            // Non-fatal if cache write fails; still return merged catalog in memory
        }

        var curated = LoadFromAppBaseOrDefault(baseDir);
        var (merged, addedWiki) = MergeEntries(curated.AllEntries, parsed);
        var catalog = new GameCompatibilityCatalog(merged, updatedAt);
        return (true, catalog, catalog.Count, addedWiki, updatedAt,
            $"已同步 OptiScaler 官方 Wiki：共 {catalog.Count} 款游戏（精选中文 {catalog.CuratedCount} 款 + 官方 Wiki {addedWiki} 款）");
    }

    private static string CleanMarkdownInline(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;
        string s = MdLinkRegex.Replace(text, "$1");
        s = s.Replace("<br>", " ", StringComparison.OrdinalIgnoreCase)
             .Replace("<br/>", " ", StringComparison.OrdinalIgnoreCase)
             .Replace("<br />", " ", StringComparison.OrdinalIgnoreCase)
             .Replace("**", string.Empty, StringComparison.Ordinal)
             .Replace("__", string.Empty, StringComparison.Ordinal)
             .Replace("`", string.Empty, StringComparison.Ordinal)
             .Replace("*", string.Empty, StringComparison.Ordinal);
        return WhitespaceCollapseRegex.Replace(s, " ").Trim();
    }

    private static GameCompatPresetEntry CloneEntry(GameCompatPresetEntry src) => new()
    {
        Id = src.Id,
        Title = src.Title,
        SteamAppIds = src.SteamAppIds.ToArray(),
        ExeKeywords = src.ExeKeywords.ToArray(),
        TitleKeywords = src.TitleKeywords.ToArray(),
        RecommendedProxyDll = src.RecommendedProxyDll,
        StreamlineSpoofing = src.StreamlineSpoofing,
        EnableOptiPatcher = src.EnableOptiPatcher,
        RecommendedFgInput = src.RecommendedFgInput,
        Status = src.Status,
        Note = src.Note,
        SupportedInputs = src.SupportedInputs,
        WikiUrl = src.WikiUrl,
        Source = src.Source
    };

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

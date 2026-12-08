using System.Diagnostics;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using HaloDeck.Core.Config;
using HaloDeck.Core.Models;

namespace HaloDeck.Core.Discovery;

public sealed record ScrapedGameArtwork(
    bool Found,
    string Source,
    string? CoverImageUrl,
    string? HeroImageUrl,
    string? MatchedTitle = null,
    string? Message = null);

/// <summary>
/// Smart title inference and zero-API-key multi-tier artwork scraper for Custom / non-Steam games:
/// 1) Steam Store Search (CN + US) + IStoreBrowseService/GetItems/v1 (hashed 600x900 library_capsule &amp; library_hero),
/// 2) iTunes Store Search (CN + US) for non-Steam cross-platform titles (Genshin, Star Rail, ZZZ, etc.),
/// 3) Local folder artwork discovery + optional EXE icon extraction fallback.
/// Downloaded covers are cached locally under %LOCALAPPDATA%\HaloDeck\GameCovers and served via covers.halodeck.local.
/// </summary>
public sealed class GameArtworkScraper : IDisposable
{
    public const string CoverVirtualHost = "covers.halodeck.local";
    private const string SteamCdnBase = "https://shared.fastly.steamstatic.com/store_item_assets/";

    private static readonly HashSet<string> GenericExeStems = new(StringComparer.OrdinalIgnoreCase)
    {
        "client", "game", "app", "main", "start", "launcher", "play", "shipping",
        "gameclient", "loader", "bootstrap", "bootstrap_packaged_game", "boot", "bin",
        "win64", "win32", "x64", "x86", "release", "retail", "run", "exe", "b1"
    };

    private static readonly HashSet<string> GenericFolderNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "win64", "win32", "wingdk", "x64", "x86", "binaries", "bin", "client",
        "content", "game", "games", "engine", "retail", "release", "shipping",
        "windows", "windowsnoeditor", "pc", "build", "dist", "data", "app",
        "program files", "program files (x86)", "steamapps", "common", "b1"
    };

    private static readonly HashSet<string> GenericProductNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "unrealengine", "unreal engine", "bootstrappackagedgame", "unity", "unityplayer",
        "client", "game", "application", "launcher", "shipping", "ue4game", "ue5game"
    };

    private static readonly (string[] Tokens, int? SteamAppId, string SearchTerm)[] KnownGameAliases =
    {
        (["鸣潮", "wutheringwaves", "wuthering waves"], 3513350, "Wuthering Waves"),
        (["黑神话悟空", "黑神话", "blackmythwukong", "black myth wukong"], 2358720, "Black Myth: Wukong"),
        (["明日方舟终末地", "终末地", "arknightsendfield", "endfield"], 4732690, "Endfield"),
        (["赛博朋克2077", "赛博朋克", "cyberpunk2077", "cyberpunk 2077"], 1091500, "Cyberpunk 2077"),
        (["艾尔登法环", "eldenring", "elden ring"], 1245620, "Elden Ring"),
        (["永劫无间", "narakabladepoint", "naraka"], 1203220, "NARAKA: BLADEPOINT"),
        (["怪物猎人荒野", "怪猎荒野", "monsterhunterwilds", "monster hunter wilds"], 2246340, "Monster Hunter Wilds"),
        (["三角洲行动", "deltaforce", "delta force"], 2507950, "Delta Force"),
        (["燕云十六声", "wherewindsmeet", "where winds meet"], 3564740, "Where Winds Meet"),
        (["原神", "yuanshen", "genshinimpact", "genshin impact"], null, "原神"),
        (["崩坏星穹铁道", "星穹铁道", "starrail", "honkaistarrail", "honkai star rail"], null, "崩坏：星穹铁道"),
        (["绝区零", "zenlesszonezero", "zenless zone zero"], null, "绝区零"),
        (["无限暖暖", "infinitynikki", "infinity nikki"], null, "无限暖暖"),
        (["异环", "nevernesstoeverness", "neverness to everness"], null, "异环"),
        (["重返未来1999", "reverse1999"], null, "重返未来：1999")
    };

    private static readonly string[] LocalArtworkKeywords =
    {
        "library_600x900", "library_capsule", "cover", "poster", "boxart", "keyart", "banner", "header", "splash", "logo"
    };

    private readonly string _cacheDir;
    private readonly HttpClient _http;
    private readonly bool _ownsHttpClient;

    public GameArtworkScraper(string? appDataRoot = null, HttpClient? httpClient = null)
    {
        var root = HaloDeckPaths.ResolveAppDataRoot(appDataRoot);
        _cacheDir = Path.Combine(root, "GameCovers");
        Directory.CreateDirectory(_cacheDir);

        if (httpClient is not null)
        {
            _http = httpClient;
            _ownsHttpClient = false;
        }
        else
        {
            _http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            _http.DefaultRequestHeaders.UserAgent.ParseAdd("HaloDeck/0.7 (+https://github.com/Lokilankaaa/HaloDeck)");
            _ownsHttpClient = true;
        }
    }

    public string CacheDirectory => _cacheDir;

    public static string SanitizeCacheKey(string gameId)
    {
        if (string.IsNullOrWhiteSpace(gameId)) return "game";
        var sb = new StringBuilder(gameId.Length);
        foreach (char c in gameId)
        {
            if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '-' || c == '_')
            {
                sb.Append(c);
            }
            else
            {
                sb.Append('_');
            }
        }
        return sb.Length > 0 ? sb.ToString() : "game";
    }

    /// <summary>
    /// Walks up past standard engine binary subdirectories (e.g. Client\Binaries\Win64, bin\x64)
    /// so custom UE/RedEngine games resolve their real root folder for AntiCheat detection &amp; title inference.
    /// </summary>
    public static string ResolveSmartInstallRoot(string exePath)
    {
        string fullExe = Path.GetFullPath(exePath);
        string? dir = Path.GetDirectoryName(fullExe);
        if (string.IsNullOrWhiteSpace(dir))
        {
            return fullExe;
        }

        string norm = dir.Replace('/', '\\');
        // Unreal Engine layout: <Root>\<Project>\Binaries\Win64 (or WinGDK / Win32)
        var ueMatch = Regex.Match(norm, @"^(?<root>.+?)\\(?<proj>[^\\]+)\\Binaries\\(?:Win64|Win32|WinGDK)$", RegexOptions.IgnoreCase);
        if (ueMatch.Success)
        {
            string candidateRoot = ueMatch.Groups["root"].Value;
            string projFolder = ueMatch.Groups["proj"].Value;
            // Only promote to parent root if it looks like an actual Unreal project root (has Engine dir or generic proj name like Client/b1)
            if (Directory.Exists(Path.Combine(candidateRoot, "Engine")) ||
                GenericFolderNames.Contains(projFolder) ||
                candidateRoot.EndsWith(" Game", StringComparison.OrdinalIgnoreCase))
            {
                return candidateRoot;
            }
            return Path.Combine(candidateRoot, projFolder);
        }

        // REDengine / generic bin\x64 layout: <Root>\bin\x64
        var binMatch = Regex.Match(norm, @"^(?<root>.+?)\\bin\\(?:x64|x86|win64|win32)$", RegexOptions.IgnoreCase);
        if (binMatch.Success && Directory.Exists(binMatch.Groups["root"].Value))
        {
            return binMatch.Groups["root"].Value;
        }

        return dir;
    }

    /// <summary>
    /// Infers a clean, human-readable game title from an executable path and install directory,
    /// avoiding meaningless names like "Client-Win64-Shipping" or "b1-Win64-Shipping".
    /// </summary>
    public static string InferCustomGameTitle(string? exePath, string installDir)
    {
        string exeStem = !string.IsNullOrWhiteSpace(exePath)
            ? CleanExeStem(Path.GetFileNameWithoutExtension(exePath))
            : string.Empty;

        // 1. If the exe stem itself is descriptive (e.g. "Cyberpunk2077", "EldenRing", "YuanShen"), use it
        if (!string.IsNullOrWhiteSpace(exeStem) && !IsGenericStem(exeStem))
        {
            return FormatDisplayTitle(exeStem);
        }

        // 2. Try PE FileVersionInfo (ProductName / FileDescription) when the file exists on disk
        if (!string.IsNullOrWhiteSpace(exePath) && File.Exists(exePath))
        {
            try
            {
                var vi = FileVersionInfo.GetVersionInfo(exePath);
                foreach (var candidate in new[] { vi.ProductName, vi.FileDescription })
                {
                    var trimmed = candidate?.Trim();
                    if (!string.IsNullOrWhiteSpace(trimmed) &&
                        trimmed.Length >= 2 &&
                        trimmed.Length <= 80 &&
                        !IsGenericProductName(trimmed) &&
                        !IsGenericStem(CleanExeStem(trimmed)))
                    {
                        return FormatDisplayTitle(trimmed);
                    }
                }
            }
            catch
            {
                // Ignore unreadable PE version resource
            }
        }

        // 3. Walk up folder hierarchy from installDir (and exePath parent) to find the first meaningful game folder name
        string startDir = !string.IsNullOrWhiteSpace(installDir)
            ? installDir
            : (!string.IsNullOrWhiteSpace(exePath) ? Path.GetDirectoryName(exePath) ?? string.Empty : string.Empty);

        string? cur = startDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        for (int depth = 0; depth < 6 && !string.IsNullOrWhiteSpace(cur); depth++)
        {
            string folderName = Path.GetFileName(cur);
            if (!string.IsNullOrWhiteSpace(folderName) && !GenericFolderNames.Contains(folderName))
            {
                string cleaned = CleanFolderTitle(folderName);
                if (!string.IsNullOrWhiteSpace(cleaned) && !GenericFolderNames.Contains(cleaned))
                {
                    return FormatDisplayTitle(cleaned);
                }
            }

            var parent = Directory.GetParent(cur);
            if (parent is null || parent.Parent is null)
            {
                break;
            }
            cur = parent.FullName;
        }

        if (!string.IsNullOrWhiteSpace(exeStem))
        {
            return FormatDisplayTitle(exeStem);
        }

        return Path.GetFileName(installDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
    }

    public static (int? SteamAppId, string Query) ResolveSearchHint(string rawTitle, string? installDir = null)
    {
        string normalizedTitle = NormalizeLookupToken(rawTitle);
        string normalizedDir = NormalizeLookupToken(installDir ?? string.Empty);

        foreach (var (tokens, appId, searchTerm) in KnownGameAliases)
        {
            foreach (var token in tokens)
            {
                string nt = NormalizeLookupToken(token);
                if (string.IsNullOrWhiteSpace(nt)) continue;
                if (normalizedTitle == nt ||
                    (nt.Length >= 2 && normalizedTitle.Contains(nt, StringComparison.Ordinal)) ||
                    (nt.Length >= 4 && normalizedDir.Contains(nt, StringComparison.Ordinal)))
                {
                    return (appId, searchTerm);
                }
            }
        }

        return (null, FormatDisplayTitle(rawTitle));
    }

    public (string? CoverUrl, string? HeroUrl) TryGetCachedArtwork(string gameId)
    {
        string stem = SanitizeCacheKey(gameId);
        string? cover = FindCachedFileUrl(stem + "_cover");
        string? hero = FindCachedFileUrl(stem + "_hero");
        return (cover, hero);
    }

    public void DeleteCachedArtwork(string gameId)
    {
        string stem = SanitizeCacheKey(gameId);
        try
        {
            if (!Directory.Exists(_cacheDir)) return;
            foreach (var file in Directory.EnumerateFiles(_cacheDir, stem + "_*.*"))
            {
                try { File.Delete(file); } catch { }
            }
        }
        catch
        {
            // Ignore cleanup errors
        }
    }

    public ScrapedGameArtwork ImportLocalCoverFile(string gameId, string sourceImagePath)
    {
        if (string.IsNullOrWhiteSpace(sourceImagePath) || !File.Exists(sourceImagePath))
        {
            return new ScrapedGameArtwork(false, "local", null, null, Message: "所选图片文件不存在");
        }

        string ext = Path.GetExtension(sourceImagePath).ToLowerInvariant();
        if (ext is not (".jpg" or ".jpeg" or ".png" or ".webp" or ".bmp"))
        {
            return new ScrapedGameArtwork(false, "local", null, null, Message: "仅支持 JPG / PNG / WebP / BMP 图片");
        }

        Directory.CreateDirectory(_cacheDir);
        string stem = SanitizeCacheKey(gameId);
        DeleteCachedPrefix(stem + "_cover");

        string targetFile = Path.Combine(_cacheDir, $"{stem}_cover{ext}");
        File.Copy(sourceImagePath, targetFile, overwrite: true);
        string url = ToVirtualUrl(targetFile);
        return new ScrapedGameArtwork(true, "local", url, url, Message: "已导入自定义本地封面");
    }

    public async Task<ScrapedGameArtwork> ScrapeArtworkAsync(
        GameEntry game,
        string? customSearchQuery = null,
        Func<string, string, bool>? extractExeIconToPng = null,
        CancellationToken ct = default)
    {
        Directory.CreateDirectory(_cacheDir);
        string stem = SanitizeCacheKey(game.Id);
        string queryInput = !string.IsNullOrWhiteSpace(customSearchQuery)
            ? customSearchQuery.Trim()
            : game.Title;

        var (directAppId, searchQuery) = ResolveSearchHint(queryInput, game.InstallDirectory);

        // Tier 1: Steam Store Search + IStoreBrowseService/GetItems/v1 (high-res hashed vertical 600x900 + hero)
        try
        {
            int? appId = directAppId;
            string? matchedTitle = null;

            if (appId is null && !string.IsNullOrWhiteSpace(searchQuery))
            {
                var found = await SearchSteamAppAsync(searchQuery, ct).ConfigureAwait(false);
                if (found is not null)
                {
                    appId = found.Value.AppId;
                    matchedTitle = found.Value.Name;
                }
            }

            if (appId is > 0)
            {
                var (remoteCover, remoteHero, itemTitle) = await ResolveSteamBrowseAssetsAsync(appId.Value, ct).ConfigureAwait(false);
                matchedTitle ??= itemTitle;

                string? localCover = !string.IsNullOrWhiteSpace(remoteCover)
                    ? await DownloadImageToCacheAsync(remoteCover, stem + "_cover", ct).ConfigureAwait(false)
                    : null;
                string? localHero = !string.IsNullOrWhiteSpace(remoteHero)
                    ? await DownloadImageToCacheAsync(remoteHero, stem + "_hero", ct).ConfigureAwait(false)
                    : null;

                if (localCover is null && localHero is not null)
                {
                    localCover = localHero;
                }

                if (localCover is not null)
                {
                    return new ScrapedGameArtwork(
                        true,
                        $"steam:{appId.Value}",
                        localCover,
                        localHero ?? localCover,
                        matchedTitle,
                        $"已从 Steam 刮削封面 ({matchedTitle ?? appId.Value.ToString()})");
                }
            }
        }
        catch
        {
            // Fall through to iTunes / local fallbacks when Steam is unreachable
        }

        // Tier 2: iTunes Store Search (CN -> US) for non-Steam titles (Genshin, Star Rail, ZZZ, Infinity Nikki, etc.)
        try
        {
            if (!string.IsNullOrWhiteSpace(searchQuery))
            {
                var itunes = await SearchItunesArtworkAsync(searchQuery, ct).ConfigureAwait(false);
                if (itunes is not null && !string.IsNullOrWhiteSpace(itunes.Value.ArtworkUrl))
                {
                    string? localCover = await DownloadImageToCacheAsync(itunes.Value.ArtworkUrl, stem + "_cover", ct).ConfigureAwait(false);
                    if (localCover is not null)
                    {
                        return new ScrapedGameArtwork(
                            true,
                            "itunes",
                            localCover,
                            localCover,
                            itunes.Value.TrackName,
                            $"已从在线游戏库刮削封面 ({itunes.Value.TrackName})");
                    }
                }
            }
        }
        catch
        {
            // Fall through to local artwork / EXE icon
        }

        // Tier 3: Local game directory artwork file (cover/poster/banner/logo)
        string? localFolderArt = FindLocalDirectoryArtwork(game.InstallDirectory);
        if (!string.IsNullOrWhiteSpace(localFolderArt))
        {
            var imported = ImportLocalCoverFile(game.Id, localFolderArt);
            if (imported.Found)
            {
                return imported with { Source = "local-folder", Message = "已使用游戏目录本地封面图" };
            }
        }

        // Tier 4: Extract embedded high-res EXE icon as guaranteed offline fallback
        if (extractExeIconToPng is not null &&
            !string.IsNullOrWhiteSpace(game.MainExecutablePath) &&
            File.Exists(game.MainExecutablePath))
        {
            try
            {
                DeleteCachedPrefix(stem + "_cover");
                string iconPath = Path.Combine(_cacheDir, $"{stem}_cover.png");
                if (extractExeIconToPng(game.MainExecutablePath, iconPath) && File.Exists(iconPath))
                {
                    string url = ToVirtualUrl(iconPath);
                    return new ScrapedGameArtwork(true, "exe-icon", url, null, game.Title, "未匹配在线海报，已提取 EXE 图标作为封面");
                }
            }
            catch
            {
                // Ignore icon extraction errors
            }
        }

        return new ScrapedGameArtwork(false, "none", null, null, Message: "未匹配到在线封面，可尝试输入英文/中文关键词重试或导入本地图片");
    }

    public static (string? CoverUrl, string? HeroUrl, string? Name) ParseSteamBrowseItemJson(string json, int appId)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("response", out var resp) ||
            !resp.TryGetProperty("store_items", out var items) ||
            items.ValueKind != JsonValueKind.Array ||
            items.GetArrayLength() == 0)
        {
            return (null, null, null);
        }

        var item = items[0];
        string? name = item.TryGetProperty("name", out var nProp) && nProp.ValueKind == JsonValueKind.String
            ? nProp.GetString()
            : null;

        if (!item.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Object)
        {
            return (null, null, name);
        }

        string format = assets.TryGetProperty("asset_url_format", out var fmtProp) && fmtProp.ValueKind == JsonValueKind.String
            ? fmtProp.GetString() ?? $"steam/apps/{appId}/${{FILENAME}}"
            : $"steam/apps/{appId}/${{FILENAME}}";

        string? ResolveAsset(params string[] keys)
        {
            foreach (var key in keys)
            {
                if (assets.TryGetProperty(key, out var val) && val.ValueKind == JsonValueKind.String)
                {
                    var file = val.GetString();
                    if (!string.IsNullOrWhiteSpace(file))
                    {
                        string rel = format.Replace("${FILENAME}", file, StringComparison.Ordinal);
                        return SteamCdnBase + rel.TrimStart('/');
                    }
                }
            }
            return null;
        }

        string? cover = ResolveAsset("library_capsule_2x", "library_capsule", "hero_capsule_2x", "hero_capsule", "header_2x", "header", "main_capsule");
        string? hero = ResolveAsset("library_hero_2x", "library_hero", "raw_page_background", "page_background", "header_2x", "header");
        return (cover, hero, name);
    }

    private async Task<(int AppId, string Name)?> SearchSteamAppAsync(string query, CancellationToken ct)
    {
        foreach (var (lang, cc) in new[] { ("schinese", "CN"), ("schinese", "US"), ("english", "US") })
        {
            string url = $"https://store.steampowered.com/api/storesearch/?term={Uri.EscapeDataString(query)}&l={lang}&cc={cc}";
            using var resp = await _http.GetAsync(url, ct).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode) continue;

            string json = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            var match = PickBestSteamSearchItem(json, query);
            if (match is not null)
            {
                return match;
            }
        }
        return null;
    }

    public static (int AppId, string Name)? PickBestSteamSearchItem(string json, string query)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("items", out var items) ||
            items.ValueKind != JsonValueKind.Array ||
            items.GetArrayLength() == 0)
        {
            return null;
        }

        string qNorm = NormalizeLookupToken(query);
        (int AppId, string Name, int Score)? best = null;

        int index = 0;
        foreach (var el in items.EnumerateArray())
        {
            index++;
            if (!el.TryGetProperty("id", out var idProp) || !idProp.TryGetInt32(out int id) || id <= 0)
            {
                continue;
            }
            string name = el.TryGetProperty("name", out var nProp) && nProp.ValueKind == JsonValueKind.String
                ? nProp.GetString() ?? string.Empty
                : string.Empty;
            if (string.IsNullOrWhiteSpace(name)) continue;

            string nNorm = NormalizeLookupToken(name);
            int score = Math.Max(0, 20 - index * 2);
            if (nNorm == qNorm) score += 100;
            else if (nNorm.Contains(qNorm, StringComparison.Ordinal) || qNorm.Contains(nNorm, StringComparison.Ordinal)) score += 45;

            if (name.Contains("Demo", StringComparison.OrdinalIgnoreCase) ||
                name.Contains("Soundtrack", StringComparison.OrdinalIgnoreCase) ||
                name.Contains("OST", StringComparison.OrdinalIgnoreCase) ||
                name.Contains("DLC", StringComparison.OrdinalIgnoreCase) ||
                name.Contains("Artbook", StringComparison.OrdinalIgnoreCase) ||
                name.Contains("Playtest", StringComparison.OrdinalIgnoreCase))
            {
                score -= 35;
            }

            if (best is null || score > best.Value.Score)
            {
                best = (id, name, score);
            }
        }

        return best is not null ? (best.Value.AppId, best.Value.Name) : null;
    }

    private async Task<(string? CoverUrl, string? HeroUrl, string? Name)> ResolveSteamBrowseAssetsAsync(int appId, CancellationToken ct)
    {
        try
        {
            string inputJson = $"{{\"ids\":[{{\"appid\":{appId}}}],\"context\":{{\"language\":\"schinese\",\"country_code\":\"US\"}},\"data_request\":{{\"include_assets\":true}}}}";
            string url = $"https://api.steampowered.com/IStoreBrowseService/GetItems/v1/?input_json={Uri.EscapeDataString(inputJson)}";
            using var resp = await _http.GetAsync(url, ct).ConfigureAwait(false);
            if (resp.IsSuccessStatusCode)
            {
                string json = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                var parsed = ParseSteamBrowseItemJson(json, appId);
                if (!string.IsNullOrWhiteSpace(parsed.CoverUrl) || !string.IsNullOrWhiteSpace(parsed.HeroUrl))
                {
                    return parsed;
                }
            }
        }
        catch
        {
            // Fall back to legacy static Steam CDN paths
        }

        return (
            $"{SteamCdnBase}steam/apps/{appId}/library_600x900.jpg",
            $"{SteamCdnBase}steam/apps/{appId}/library_hero.jpg",
            null);
    }

    private async Task<(string TrackName, string ArtworkUrl)?> SearchItunesArtworkAsync(string query, CancellationToken ct)
    {
        foreach (var country in new[] { "cn", "us" })
        {
            string url = $"https://itunes.apple.com/search?term={Uri.EscapeDataString(query)}&entity=software&country={country}&limit=5";
            using var resp = await _http.GetAsync(url, ct).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode) continue;

            string json = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("results", out var results) ||
                results.ValueKind != JsonValueKind.Array ||
                results.GetArrayLength() == 0)
            {
                continue;
            }

            string qNorm = NormalizeLookupToken(query);
            (string Name, string Art, int Score)? best = null;
            int idx = 0;

            foreach (var item in results.EnumerateArray())
            {
                idx++;
                string? name = item.TryGetProperty("trackName", out var tn) && tn.ValueKind == JsonValueKind.String ? tn.GetString() : null;
                string? art = item.TryGetProperty("artworkUrl512", out var a512) && a512.ValueKind == JsonValueKind.String
                    ? a512.GetString()
                    : (item.TryGetProperty("artworkUrl100", out var a100) && a100.ValueKind == JsonValueKind.String
                        ? a100.GetString()?.Replace("100x100bb", "600x600bb", StringComparison.OrdinalIgnoreCase)
                        : null);

                if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(art)) continue;

                string nNorm = NormalizeLookupToken(name);
                int score = Math.Max(0, 15 - idx * 2);
                if (nNorm == qNorm) score += 100;
                else if (nNorm.Contains(qNorm, StringComparison.Ordinal) || qNorm.Contains(nNorm, StringComparison.Ordinal)) score += 50;

                if (item.TryGetProperty("primaryGenreName", out var genre) &&
                    string.Equals(genre.GetString(), "Games", StringComparison.OrdinalIgnoreCase))
                {
                    score += 30;
                }

                // Require at least partial title match so random apps are never attached to an unknown EXE
                if (score < 40) continue;

                if (best is null || score > best.Value.Score)
                {
                    best = (name, art, score);
                }
            }

            if (best is not null)
            {
                return (best.Value.Name, best.Value.Art);
            }
        }

        return null;
    }

    private async Task<string?> DownloadImageToCacheAsync(string imageUrl, string targetStem, CancellationToken ct)
    {
        using var resp = await _http.GetAsync(imageUrl, ct).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
        {
            return null;
        }

        var bytes = await resp.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
        if (bytes.Length < 1024)
        {
            return null;
        }

        string? contentType = resp.Content.Headers.ContentType?.MediaType;
        string ext = contentType switch
        {
            "image/png" => ".png",
            "image/webp" => ".webp",
            _ => Path.GetExtension(new Uri(imageUrl).AbsolutePath).ToLowerInvariant() is ".png" or ".webp" or ".jpg" or ".jpeg"
                ? Path.GetExtension(new Uri(imageUrl).AbsolutePath).ToLowerInvariant()
                : ".jpg"
        };

        DeleteCachedPrefix(targetStem);
        string filePath = Path.Combine(_cacheDir, targetStem + ext);
        await File.WriteAllBytesAsync(filePath, bytes, ct).ConfigureAwait(false);
        return ToVirtualUrl(filePath);
    }

    private static string? FindLocalDirectoryArtwork(string installDir)
    {
        if (string.IsNullOrWhiteSpace(installDir) || !Directory.Exists(installDir))
        {
            return null;
        }

        try
        {
            var candidates = Directory.EnumerateFiles(installDir, "*.*", new EnumerationOptions
            {
                MaxRecursionDepth = 1,
                RecurseSubdirectories = true,
                IgnoreInaccessible = true
            })
            .Where(f =>
            {
                string ext = Path.GetExtension(f).ToLowerInvariant();
                return ext is ".jpg" or ".jpeg" or ".png" or ".webp";
            })
            .ToList();

            foreach (var kw in LocalArtworkKeywords)
            {
                var match = candidates.FirstOrDefault(f =>
                    Path.GetFileNameWithoutExtension(f).Contains(kw, StringComparison.OrdinalIgnoreCase));
                if (match is not null)
                {
                    return match;
                }
            }
        }
        catch
        {
            // Ignore unreadable directories
        }

        return null;
    }

    private string? FindCachedFileUrl(string filePrefix)
    {
        if (!Directory.Exists(_cacheDir)) return null;
        foreach (var ext in new[] { ".jpg", ".jpeg", ".png", ".webp", ".bmp" })
        {
            string path = Path.Combine(_cacheDir, filePrefix + ext);
            if (File.Exists(path))
            {
                return ToVirtualUrl(path);
            }
        }
        return null;
    }

    private void DeleteCachedPrefix(string filePrefix)
    {
        try
        {
            if (!Directory.Exists(_cacheDir)) return;
            foreach (var file in Directory.EnumerateFiles(_cacheDir, filePrefix + ".*"))
            {
                try { File.Delete(file); } catch { }
            }
        }
        catch { }
    }

    private static string ToVirtualUrl(string filePath)
    {
        string fileName = Path.GetFileName(filePath);
        long ver = 0;
        try { ver = new DateTimeOffset(File.GetLastWriteTimeUtc(filePath)).ToUnixTimeSeconds(); } catch { }
        return $"https://{CoverVirtualHost}/{Uri.EscapeDataString(fileName)}?v={ver}";
    }

    private static string CleanExeStem(string stem)
    {
        if (string.IsNullOrWhiteSpace(stem)) return string.Empty;
        string cleaned = Regex.Replace(
            stem,
            @"[-_\.\s]?(?:Win64|Win32|WinGDK|x64|x86)?[-_\.\s]?(?:Shipping|DX12|DX11|Vulkan|Release|Retail)$",
            string.Empty,
            RegexOptions.IgnoreCase);
        cleaned = Regex.Replace(cleaned, @"[-_\.\s]+$", string.Empty);
        return cleaned.Trim();
    }

    private static string CleanFolderTitle(string folderName)
    {
        string cleaned = Regex.Replace(folderName.Trim(), @"[\s_-]+Game$", string.Empty, RegexOptions.IgnoreCase);
        return cleaned.Trim();
    }

    private static bool IsGenericStem(string stem)
    {
        if (string.IsNullOrWhiteSpace(stem) || stem.Length <= 2) return true;
        return GenericExeStems.Contains(stem.Trim());
    }

    private static bool IsGenericProductName(string name)
    {
        string norm = name.Trim();
        return GenericProductNames.Contains(norm) ||
               norm.StartsWith("Unreal Engine", StringComparison.OrdinalIgnoreCase);
    }

    private static string FormatDisplayTitle(string raw)
    {
        string s = raw.Trim().Replace('_', ' ');
        // Insert spaces in CamelCase / digit boundaries only for pure ASCII identifier-style tokens without spaces
        if (!s.Contains(' ') && Regex.IsMatch(s, @"^[A-Za-z0-9]+$"))
        {
            s = Regex.Replace(s, @"(?<=[a-z])(?=[A-Z])|(?<=[A-Za-z])(?=[0-9])|(?<=[0-9])(?=[A-Za-z])", " ");
        }
        return Regex.Replace(s, @"\s{2,}", " ").Trim();
    }

    private static string NormalizeLookupToken(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;
        var sb = new StringBuilder(text.Length);
        foreach (char c in text)
        {
            if (char.IsLetterOrDigit(c))
            {
                sb.Append(char.ToLowerInvariant(c));
            }
        }
        return sb.ToString();
    }

    public void Dispose()
    {
        if (_ownsHttpClient)
        {
            _http.Dispose();
        }
    }
}

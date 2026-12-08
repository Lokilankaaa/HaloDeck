using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using HaloDeck.Core.Config;
using HaloDeck.Core.Models;
using HaloDeck.Core.Plugins;

namespace HaloDeck.Core.Components;

public sealed class ComponentManager
{
    private static readonly Regex TagInUrlRegex = new(@"/releases/tag/(?<tag>[^/?#]+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex AssetHrefRegex = new(@"href\s*=\s*[""'](?<href>/[^""']+/releases/download/[^""']+)[""']", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    private readonly string _appDataRoot;
    private readonly string _componentsRoot;
    private readonly string _customDllsRoot;
    private readonly string _stateFilePath;
    private readonly HttpClient _http;
    private readonly Dictionary<ComponentSlot, ComponentInfo> _components;

    public ComponentManager(string? appDataRoot = null, HttpMessageHandler? httpHandler = null)
    {
        _appDataRoot = HaloDeckPaths.ResolveAppDataRoot(appDataRoot);
        _componentsRoot = Path.Combine(_appDataRoot, "components");
        _customDllsRoot = Path.Combine(_appDataRoot, "custom_dlls");
        _stateFilePath = Path.Combine(_componentsRoot, "components_state.json");

        Directory.CreateDirectory(_componentsRoot);
        Directory.CreateDirectory(_customDllsRoot);

        _http = httpHandler is null ? new HttpClient() : new HttpClient(httpHandler);
        _http.Timeout = TimeSpan.FromMinutes(3);
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("HaloDeck/0.5.0");
        _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));

        _components = CreateDefaultCatalog();
        LoadPersistedState();
        SyncInstalledDirectories();
    }

    public string ComponentsRoot => _componentsRoot;

    public string CustomDllsRoot => _customDllsRoot;

    public IReadOnlyList<ComponentInfo> GetComponents() => _components.Values.OrderBy(c => (int)c.Slot).ToList();

    public ComponentInfo GetComponent(ComponentSlot slot) => _components[slot];

    public string? ResolveActiveOptiScalerRoot(string activeSlotName)
    {
        if (Enum.TryParse<ComponentSlot>(activeSlotName, out var preferred) &&
            (preferred == ComponentSlot.OptiScalerStable || preferred == ComponentSlot.OptiScalerNightly))
        {
            var preferredInfo = _components[preferred];
            if (preferredInfo.IsInstalled && !string.IsNullOrWhiteSpace(preferredInfo.InstalledDirectory) &&
                Directory.Exists(preferredInfo.InstalledDirectory))
            {
                return ArchiveExtractor.ResolvePayloadRoot(preferredInfo.InstalledDirectory);
            }
        }

        foreach (var fallback in new[] { ComponentSlot.OptiScalerStable, ComponentSlot.OptiScalerNightly })
        {
            var info = _components[fallback];
            if (info.IsInstalled && !string.IsNullOrWhiteSpace(info.InstalledDirectory) &&
                Directory.Exists(info.InstalledDirectory))
            {
                return ArchiveExtractor.ResolvePayloadRoot(info.InstalledDirectory);
            }
        }

        return null;
    }

    public string? ResolveOptiPatcherAsiPath()
    {
        var info = _components[ComponentSlot.OptiPatcher];
        if (!info.IsInstalled || string.IsNullOrWhiteSpace(info.InstalledDirectory) || !Directory.Exists(info.InstalledDirectory))
        {
            return null;
        }

        return Directory.EnumerateFiles(info.InstalledDirectory, "*.asi", SearchOption.AllDirectories)
            .OrderByDescending(f => Path.GetFileName(f).Contains("OptiPatcher", StringComparison.OrdinalIgnoreCase))
            .FirstOrDefault();
    }

    public string? ResolveFakenvapiRoot()
    {
        var info = _components[ComponentSlot.Fakenvapi];
        if (!info.IsInstalled || string.IsNullOrWhiteSpace(info.InstalledDirectory) || !Directory.Exists(info.InstalledDirectory))
        {
            return null;
        }

        return ArchiveExtractor.ResolvePayloadRoot(info.InstalledDirectory);
    }

    public string? ResolveMfgUnlockerBinaryPath()
    {
        var info = _components[ComponentSlot.MfgUnlocker];
        if (!info.IsInstalled || string.IsNullOrWhiteSpace(info.InstalledDirectory) || !Directory.Exists(info.InstalledDirectory))
        {
            return null;
        }

        return Directory.EnumerateFiles(info.InstalledDirectory, "*", SearchOption.AllDirectories)
            .Where(f =>
            {
                var ext = Path.GetExtension(f).ToLowerInvariant();
                return ext is ".asi" or ".dll";
            })
            .OrderByDescending(f => Path.GetFileName(f).Contains("MFGUnlocker", StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(f => Path.GetExtension(f).Equals(".asi", StringComparison.OrdinalIgnoreCase))
            .FirstOrDefault();
    }

    public string? ResolveNukemDlssgBinaryPath()
    {
        var info = _components[ComponentSlot.NukemDlssgToFsr3];
        if (!info.IsInstalled || string.IsNullOrWhiteSpace(info.InstalledDirectory) || !Directory.Exists(info.InstalledDirectory))
        {
            return null;
        }

        return Directory.EnumerateFiles(info.InstalledDirectory, "*.dll", SearchOption.AllDirectories)
            .OrderByDescending(f => Path.GetFileName(f).Equals("dlssg_to_fsr3_amd_is_better.dll", StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(f => Path.GetFileName(f).Contains("dlssg_to_fsr3", StringComparison.OrdinalIgnoreCase))
            .FirstOrDefault();
    }

    public Task<IReadOnlyList<ComponentInfo>> RefreshCatalogAsync(CancellationToken ct = default)
        => RefreshCatalogAsync(mirrorPrefix: null, ct);

    public async Task<IReadOnlyList<ComponentInfo>> RefreshCatalogAsync(string? mirrorPrefix, CancellationToken ct = default)
    {
        TryAttachOptionalGitHubToken();

        foreach (var info in _components.Values)
        {
            try
            {
                await FetchLatestReleaseAsync(info, mirrorPrefix, ct).ConfigureAwait(false);
            }
            catch
            {
                // Keep cached metadata if offline or rate-limited
            }
        }

        SavePersistedState();
        return GetComponents();
    }

    public Task<ComponentInfo> InstallOrUpdateAsync(
        ComponentSlot slot,
        IProgress<double>? progress = null,
        CancellationToken ct = default)
        => InstallOrUpdateAsync(slot, progress, mirrorPrefix: null, ct);

    public async Task<ComponentInfo> InstallOrUpdateAsync(
        ComponentSlot slot,
        IProgress<double>? progress,
        string? mirrorPrefix,
        CancellationToken ct = default)
    {
        var info = _components[slot];
        if (string.IsNullOrWhiteSpace(info.RepoSlug))
        {
            throw new InvalidOperationException(
                $"{info.DisplayName} 官方仅在外部发布页（{info.HomepageUrl}）提供编译包。请先前往该页面下载压缩包或 DLL，然后点击「导入离线包」即可一键纳管。");
        }

        if (info.LatestAsset is null)
        {
            TryAttachOptionalGitHubToken();
            await FetchLatestReleaseAsync(info, mirrorPrefix, ct).ConfigureAwait(false);
        }

        if (info.LatestAsset is null || string.IsNullOrWhiteSpace(info.LatestAsset.DownloadUrl))
        {
            throw new InvalidOperationException($"未能获取 {info.DisplayName} 的可用发布文件，请检查网络或手动导入离线压缩包。");
        }

        var downloadsDir = Path.Combine(_componentsRoot, "_downloads");
        Directory.CreateDirectory(downloadsDir);
        var downloadPath = Path.Combine(downloadsDir, info.LatestAsset.Name);

        var candidateUrls = PluginRegistryClient.BuildDownloadCandidateUrls(info.LatestAsset.DownloadUrl, mirrorPrefix);
        Exception? lastErr = null;
        bool downloaded = false;

        foreach (var url in candidateUrls)
        {
            try
            {
                using var response = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
                response.EnsureSuccessStatusCode();
                var totalBytes = response.Content.Headers.ContentLength ?? info.LatestAsset.SizeBytes;

                await using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
                await using var fileStream = new FileStream(downloadPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true);

                var buffer = new byte[81920];
                long totalRead = 0;
                int read;
                while ((read = await stream.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
                {
                    await fileStream.WriteAsync(buffer.AsMemory(0, read), ct).ConfigureAwait(false);
                    totalRead += read;
                    if (totalBytes > 0)
                    {
                        progress?.Report(Math.Clamp((double)totalRead / totalBytes * 85.0, 0, 85));
                    }
                }

                downloaded = true;
                break;
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                lastErr = ex;
            }
        }

        if (!downloaded)
        {
            throw new InvalidOperationException(
                $"下载 {info.DisplayName} 失败，请检查网络、配置 GitHub 镜像或使用「导入离线包」：{lastErr?.Message}",
                lastErr);
        }

        progress?.Report(90);
        var installDir = InstallFromLocalFileInternal(slot, downloadPath, info.LatestVersion ?? "downloaded");
        progress?.Report(100);
        return _components[slot];
    }

    public ComponentInfo ImportLocalPackage(ComponentSlot slot, string localFilePath, string? versionLabel = null)
    {
        if (!File.Exists(localFilePath))
        {
            throw new FileNotFoundException("找不到导入文件", localFilePath);
        }

        var label = versionLabel ?? $"local-{Path.GetFileNameWithoutExtension(localFilePath)}";
        InstallFromLocalFileInternal(slot, localFilePath, label);
        return _components[slot];
    }

    public IReadOnlyList<CustomExtensionFile> GetCustomExtensions(IEnumerable<string>? disabledNames = null)
    {
        var disabled = disabledNames is null
            ? new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>(disabledNames, StringComparer.OrdinalIgnoreCase);

        if (!Directory.Exists(_customDllsRoot))
        {
            return Array.Empty<CustomExtensionFile>();
        }

        return Directory.EnumerateFiles(_customDllsRoot, "*", SearchOption.TopDirectoryOnly)
            .Select(p =>
            {
                var fi = new FileInfo(p);
                return new CustomExtensionFile
                {
                    FileName = fi.Name,
                    StoredPath = fi.FullName,
                    SizeBytes = fi.Length,
                    Enabled = !disabled.Contains(fi.Name),
                    AddedAtUtc = fi.CreationTimeUtc
                };
            })
            .OrderBy(x => x.FileName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public CustomExtensionFile ImportCustomExtensionFile(string sourcePath)
    {
        if (!File.Exists(sourcePath))
        {
            throw new FileNotFoundException("扩展文件不存在", sourcePath);
        }

        var fileName = Path.GetFileName(sourcePath);
        var destPath = Path.Combine(_customDllsRoot, fileName);
        File.Copy(sourcePath, destPath, overwrite: true);

        var fi = new FileInfo(destPath);
        return new CustomExtensionFile
        {
            FileName = fi.Name,
            StoredPath = fi.FullName,
            SizeBytes = fi.Length,
            Enabled = true,
            AddedAtUtc = fi.CreationTimeUtc
        };
    }

    public void DeleteCustomExtensionFile(string fileName)
    {
        var target = Path.Combine(_customDllsRoot, Path.GetFileName(fileName));
        if (File.Exists(target))
        {
            File.Delete(target);
        }
    }

    private string InstallFromLocalFileInternal(ComponentSlot slot, string localFilePath, string versionLabel)
    {
        var targetDir = Path.Combine(_componentsRoot, slot.ToString());
        var ext = Path.GetExtension(localFilePath).ToLowerInvariant();

        if (ext is ".7z" or ".zip")
        {
            ArchiveExtractor.ExtractToCleanDirectory(localFilePath, targetDir);
        }
        else if (ext is ".dll" or ".asi" or ".ini")
        {
            if (Directory.Exists(targetDir))
            {
                Directory.Delete(targetDir, true);
            }
            Directory.CreateDirectory(targetDir);
            File.Copy(localFilePath, Path.Combine(targetDir, Path.GetFileName(localFilePath)), overwrite: true);
        }
        else
        {
            throw new NotSupportedException($"不支持的组件格式: {ext}（仅支持 .7z / .zip / .dll / .asi）");
        }

        var info = _components[slot];
        info.IsInstalled = true;
        info.InstalledVersion = versionLabel;
        info.InstalledDirectory = targetDir;
        info.InstalledAtUtc = DateTimeOffset.UtcNow;
        SavePersistedState();
        return targetDir;
    }

    private async Task FetchLatestReleaseAsync(ComponentInfo info, string? mirrorPrefix, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(info.RepoSlug))
        {
            return;
        }

        // Try GitHub REST API first (/releases/latest then /releases?per_page=5).
        // If rate-limited (HTTP 403) or unavailable, fall back to zero-rate-limit Atom + expanded_assets discovery.
        JsonElement? selectedRelease = null;

        try
        {
            using var latestResp = await _http.GetAsync($"https://api.github.com/repos/{info.RepoSlug}/releases/latest", ct).ConfigureAwait(false);
            if (latestResp.IsSuccessStatusCode)
            {
                using var doc = JsonDocument.Parse(await latestResp.Content.ReadAsStringAsync(ct).ConfigureAwait(false));
                selectedRelease = doc.RootElement.Clone();
            }
        }
        catch (OperationCanceledException) { throw; }
        catch
        {
            // Fallback below
        }

        if (selectedRelease is null)
        {
            try
            {
                using var listResp = await _http.GetAsync($"https://api.github.com/repos/{info.RepoSlug}/releases?per_page=5", ct).ConfigureAwait(false);
                if (listResp.IsSuccessStatusCode)
                {
                    using var doc = JsonDocument.Parse(await listResp.Content.ReadAsStringAsync(ct).ConfigureAwait(false));
                    if (doc.RootElement.ValueKind == JsonValueKind.Array && doc.RootElement.GetArrayLength() > 0)
                    {
                        selectedRelease = doc.RootElement[0].Clone();
                    }
                }
            }
            catch (OperationCanceledException) { throw; }
            catch
            {
                // Fallback below
            }
        }

        if (selectedRelease is JsonElement release)
        {
            info.LatestVersion = release.TryGetProperty("tag_name", out var tag) ? tag.GetString() : null;
            info.ReleaseUrl = release.TryGetProperty("html_url", out var htmlUrl) ? htmlUrl.GetString() : null;
            info.ReleaseNotes = release.TryGetProperty("body", out var body) ? Truncate(body.GetString(), 600) : null;

            if (release.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
            {
                info.LatestAsset = SelectBestAsset(info.Slot, assets);
            }

            if (info.LatestAsset is not null)
            {
                return;
            }
        }

        await FetchLatestReleaseZeroRateLimitAsync(info, mirrorPrefix, ct).ConfigureAwait(false);
    }

    private async Task FetchLatestReleaseZeroRateLimitAsync(ComponentInfo info, string? mirrorPrefix, CancellationToken ct)
    {
        string? tag = info.LatestVersion;

        // 1. Atom feed (zero API rate limit)
        var atomUrl = $"https://github.com/{info.RepoSlug}/releases.atom";
        foreach (var candidate in PluginRegistryClient.BuildDownloadCandidateUrls(atomUrl, mirrorPrefix))
        {
            try
            {
                var xml = await _http.GetStringAsync(candidate, ct).ConfigureAwait(false);
                var parsedTag = ParseAtomLatestTag(xml);
                if (!string.IsNullOrWhiteSpace(parsedTag))
                {
                    tag = parsedTag;
                    break;
                }
            }
            catch (OperationCanceledException) { throw; }
            catch
            {
                // Try next candidate
            }
        }

        // 2. Fallback: /releases/latest HTTP redirect
        if (string.IsNullOrWhiteSpace(tag))
        {
            var latestWebUrl = $"https://github.com/{info.RepoSlug}/releases/latest";
            foreach (var candidate in PluginRegistryClient.BuildDownloadCandidateUrls(latestWebUrl, mirrorPrefix))
            {
                try
                {
                    using var req = new HttpRequestMessage(HttpMethod.Get, candidate);
                    using var resp = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
                    var finalUrl = resp.RequestMessage?.RequestUri?.AbsoluteUri ?? string.Empty;
                    var m = TagInUrlRegex.Match(finalUrl);
                    if (resp.IsSuccessStatusCode && m.Success)
                    {
                        tag = Uri.UnescapeDataString(m.Groups["tag"].Value);
                        break;
                    }
                }
                catch (OperationCanceledException) { throw; }
                catch
                {
                    // Try next candidate
                }
            }
        }

        if (string.IsNullOrWhiteSpace(tag))
        {
            return;
        }

        info.LatestVersion = tag;
        info.ReleaseUrl = $"https://github.com/{info.RepoSlug}/releases/tag/{Uri.EscapeDataString(tag)}";

        // 3. Discover assets via GitHub expanded_assets fragment (zero API rate limit)
        var expandedUrl = $"https://github.com/{info.RepoSlug}/releases/expanded_assets/{Uri.EscapeDataString(tag)}";
        foreach (var candidate in PluginRegistryClient.BuildDownloadCandidateUrls(expandedUrl, mirrorPrefix))
        {
            try
            {
                var html = await _http.GetStringAsync(candidate, ct).ConfigureAwait(false);
                var assets = ParseExpandedAssetsHtml(html, info.RepoSlug);
                var best = SelectBestAssetList(info.Slot, assets);
                if (best is not null)
                {
                    info.LatestAsset = best;
                    return;
                }
            }
            catch (OperationCanceledException) { throw; }
            catch
            {
                // Try next candidate
            }
        }

        // 4. Deterministic fallback for MfgUnlocker naming convention: MFGUnlocker-{tag}.zip
        if (info.Slot == ComponentSlot.MfgUnlocker)
        {
            var fileName = $"MFGUnlocker-{tag}.zip";
            info.LatestAsset = new ComponentReleaseAsset
            {
                Name = fileName,
                DownloadUrl = $"https://github.com/{info.RepoSlug}/releases/download/{Uri.EscapeDataString(tag)}/{fileName}",
                SizeBytes = 0
            };
        }
    }

    public static string? ParseAtomLatestTag(string atomXml)
    {
        if (string.IsNullOrWhiteSpace(atomXml))
        {
            return null;
        }

        var doc = XDocument.Parse(atomXml);
        XNamespace ns = doc.Root?.GetDefaultNamespace() ?? XNamespace.None;
        foreach (var entry in doc.Descendants(ns + "entry"))
        {
            var linkHref = entry.Elements(ns + "link")
                .Select(l => (string?)l.Attribute("href") ?? string.Empty)
                .FirstOrDefault(h => h.Contains("/releases/tag/", StringComparison.OrdinalIgnoreCase)) ?? string.Empty;

            var m = TagInUrlRegex.Match(linkHref);
            if (m.Success)
            {
                return Uri.UnescapeDataString(m.Groups["tag"].Value);
            }
        }

        return null;
    }

    public static List<ComponentReleaseAsset> ParseExpandedAssetsHtml(string html, string repoSlug)
    {
        var list = new List<ComponentReleaseAsset>();
        if (string.IsNullOrWhiteSpace(html) || string.IsNullOrWhiteSpace(repoSlug))
        {
            return list;
        }

        var expectedPrefix = $"/{repoSlug.Trim('/')}/releases/download/";
        foreach (Match match in AssetHrefRegex.Matches(html))
        {
            var href = match.Groups["href"].Value;
            if (!href.StartsWith(expectedPrefix, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var fileName = Uri.UnescapeDataString(Path.GetFileName(href.Split('?')[0]));
            if (string.IsNullOrWhiteSpace(fileName) ||
                fileName.Contains("source", StringComparison.OrdinalIgnoreCase) ||
                fileName.EndsWith(".pdb", StringComparison.OrdinalIgnoreCase) ||
                fileName.EndsWith(".sha256", StringComparison.OrdinalIgnoreCase) ||
                fileName.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var url = $"https://github.com{href}";
            if (list.All(a => !string.Equals(a.DownloadUrl, url, StringComparison.OrdinalIgnoreCase)))
            {
                list.Add(new ComponentReleaseAsset
                {
                    Name = fileName,
                    DownloadUrl = url,
                    SizeBytes = 0
                });
            }
        }

        return list;
    }

    private static ComponentReleaseAsset? SelectBestAsset(ComponentSlot slot, JsonElement assets)
    {
        var list = new List<ComponentReleaseAsset>();
        foreach (var asset in assets.EnumerateArray())
        {
            var name = asset.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
            var url = asset.TryGetProperty("browser_download_url", out var u) ? u.GetString() ?? "" : "";
            var size = asset.TryGetProperty("size", out var s) ? s.GetInt64() : 0;

            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(url))
            {
                continue;
            }
            if (name.Contains("source", StringComparison.OrdinalIgnoreCase) ||
                name.EndsWith(".pdb", StringComparison.OrdinalIgnoreCase) ||
                name.EndsWith(".sha256", StringComparison.OrdinalIgnoreCase) ||
                name.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            list.Add(new ComponentReleaseAsset { Name = name, DownloadUrl = url, SizeBytes = size });
        }

        return SelectBestAssetList(slot, list);
    }

    private static ComponentReleaseAsset? SelectBestAssetList(ComponentSlot slot, List<ComponentReleaseAsset> list)
    {
        if (list.Count == 0)
        {
            return null;
        }

        if (slot == ComponentSlot.OptiPatcher)
        {
            return list.FirstOrDefault(a => a.Name.EndsWith(".7z", StringComparison.OrdinalIgnoreCase))
                ?? list.FirstOrDefault(a => a.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                ?? list.FirstOrDefault(a => a.Name.EndsWith(".asi", StringComparison.OrdinalIgnoreCase))
                ?? list[0];
        }

        if (slot == ComponentSlot.MfgUnlocker)
        {
            return list.FirstOrDefault(a => a.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) && !a.Name.Contains("debug", StringComparison.OrdinalIgnoreCase))
                ?? list.FirstOrDefault(a => a.Name.EndsWith(".7z", StringComparison.OrdinalIgnoreCase) && !a.Name.Contains("debug", StringComparison.OrdinalIgnoreCase))
                ?? list.FirstOrDefault(a => a.Name.EndsWith(".asi", StringComparison.OrdinalIgnoreCase))
                ?? list.FirstOrDefault(a => a.Name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                ?? list[0];
        }

        return list.FirstOrDefault(a => a.Name.EndsWith(".7z", StringComparison.OrdinalIgnoreCase) && !a.Name.Contains("debug", StringComparison.OrdinalIgnoreCase))
            ?? list.FirstOrDefault(a => a.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) && !a.Name.Contains("debug", StringComparison.OrdinalIgnoreCase))
            ?? list[0];
    }

    private void SyncInstalledDirectories()
    {
        foreach (var info in _components.Values)
        {
            var expectedDir = Path.Combine(_componentsRoot, info.Slot.ToString());
            if (Directory.Exists(expectedDir) && Directory.EnumerateFiles(expectedDir, "*", SearchOption.AllDirectories).Any())
            {
                info.IsInstalled = true;
                info.InstalledDirectory = expectedDir;
                info.InstalledVersion ??= "local";
            }
            else
            {
                info.IsInstalled = false;
                info.InstalledDirectory = null;
            }
        }
    }

    private void TryAttachOptionalGitHubToken()
    {
        if (_http.DefaultRequestHeaders.Authorization is not null)
        {
            return;
        }

        var envToken = Environment.GetEnvironmentVariable("GITHUB_TOKEN")
                    ?? Environment.GetEnvironmentVariable("GH_TOKEN");
        if (!string.IsNullOrWhiteSpace(envToken))
        {
            _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", envToken.Trim());
            return;
        }

        try
        {
            var ghPath = @"C:\Program Files\GitHub CLI\gh.exe";
            if (!File.Exists(ghPath))
            {
                return;
            }

            using var proc = System.Diagnostics.Process.Start(new ProcessStartInfo
            {
                FileName = ghPath,
                Arguments = "auth token",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            });
            if (proc is null)
            {
                return;
            }
            if (proc.WaitForExit(1500) && proc.ExitCode == 0)
            {
                var token = proc.StandardOutput.ReadToEnd().Trim();
                if (!string.IsNullOrWhiteSpace(token))
                {
                    _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
                }
            }
        }
        catch
        {
            // Optional best-effort token lookup
        }
    }

    private void LoadPersistedState()
    {
        if (!File.Exists(_stateFilePath))
        {
            return;
        }

        try
        {
            var saved = JsonSerializer.Deserialize<List<ComponentInfo>>(File.ReadAllText(_stateFilePath), JsonOptions);
            if (saved is null)
            {
                return;
            }

            foreach (var item in saved)
            {
                if (_components.TryGetValue(item.Slot, out var existing))
                {
                    existing.IsInstalled = item.IsInstalled;
                    existing.InstalledVersion = item.InstalledVersion;
                    existing.InstalledDirectory = item.InstalledDirectory;
                    existing.InstalledAtUtc = item.InstalledAtUtc;
                    existing.LatestVersion = item.LatestVersion;
                    existing.ReleaseUrl = item.ReleaseUrl;
                    existing.ReleaseNotes = item.ReleaseNotes;
                    existing.LatestAsset = item.LatestAsset;
                }
            }
        }
        catch
        {
            // Ignore corrupt state cache
        }
    }

    private void SavePersistedState()
    {
        try
        {
            Directory.CreateDirectory(_componentsRoot);
            File.WriteAllText(_stateFilePath, JsonSerializer.Serialize(_components.Values.ToList(), JsonOptions));
        }
        catch
        {
            // Ignore write errors
        }
    }

    private static Dictionary<ComponentSlot, ComponentInfo> CreateDefaultCatalog() => new()
    {
        [ComponentSlot.OptiScalerStable] = new ComponentInfo
        {
            Slot = ComponentSlot.OptiScalerStable,
            DisplayName = "OptiScaler (Stable)",
            RepoSlug = "optiscaler/OptiScaler",
            Author = "OptiScaler Team",
            License = "MIT",
            HomepageUrl = "https://github.com/optiscaler/OptiScaler",
            Description = "官方稳定版超分与帧生成中间件，支持 DLSS / XeSS / FSR / OptiFG 转换。"
        },
        [ComponentSlot.OptiScalerNightly] = new ComponentInfo
        {
            Slot = ComponentSlot.OptiScalerNightly,
            DisplayName = "OptiScaler (Nightly)",
            RepoSlug = "optiscaler/OptiScaler-nightly",
            Author = "OptiScaler Team",
            License = "MIT",
            HomepageUrl = "https://github.com/optiscaler/OptiScaler",
            Description = "官方每日测试构建，包含最新 FSR4 / OptiFG / 游戏兼容性修复。"
        },
        [ComponentSlot.OptiPatcher] = new ComponentInfo
        {
            Slot = ComponentSlot.OptiPatcher,
            DisplayName = "OptiPatcher (ASI 插件)",
            RepoSlug = "optiscaler/OptiPatcher",
            Author = "OptiScaler Team",
            License = "MIT",
            HomepageUrl = "https://github.com/optiscaler/OptiPatcher",
            Description = "免 DXGI 显卡伪装直接解锁游戏内置 DLSS & DLSS-G 菜单选项，强烈建议搭配 AMD Strix Halo 使用。"
        },
        [ComponentSlot.Fakenvapi] = new ComponentInfo
        {
            Slot = ComponentSlot.Fakenvapi,
            DisplayName = "Fakenvapi (Anti-Lag 2 桥接)",
            RepoSlug = "optiscaler/fakenvapi",
            Author = "FakeMichau",
            License = "MIT",
            HomepageUrl = "https://github.com/optiscaler/fakenvapi",
            Description = "在 AMD 8060S/8050S 等非 N 卡上将 NVIDIA Reflex 转换为 AMD Anti-Lag 2，并辅助开启 DLSS-G 桥接。"
        },
        [ComponentSlot.MfgUnlocker] = new ComponentInfo
        {
            Slot = ComponentSlot.MfgUnlocker,
            DisplayName = "MFG Unlocker (XeMFG 多帧解锁 · by dashdogy)",
            RepoSlug = "dashdogy/MFG-Unlocker",
            Author = "dashdogy",
            License = "MIT",
            HomepageUrl = "https://github.com/dashdogy/MFG-Unlocker",
            Description = "MIT 开源插件（github.com/dashdogy/MFG-Unlocker），解除 AMD/NVIDIA 上 Intel XeFG 2X 限制以解锁 3X/4X 多帧生成与 DMFG（单机游戏专用，按需自动部署为 .asi 插件）。"
        },
        [ComponentSlot.NukemDlssgToFsr3] = new ComponentInfo
        {
            Slot = ComponentSlot.NukemDlssgToFsr3,
            DisplayName = "Nukem9 dlssg-to-fsr3 (RTX 20/30 专用插帧桥接)",
            RepoSlug = string.Empty,
            Author = "Nukem9",
            License = "GPL-3.0",
            HomepageUrl = "https://www.nexusmods.com/site/mods/738",
            Description = "供 RTX 20/30 系在原生 DLSS-G 游戏中桥接 FSR 3 帧生成（需从 NexusMods 下载后点击「导入离线包」导入 .zip 或 dlssg_to_fsr3_amd_is_better.dll）。若想零配置开箱即用，推荐使用内置的「DLSS + XeFG」或「DLSS + OptiFG」预设。"
        }
    };

    private static string? Truncate(string? text, int maxLen)
    {
        if (string.IsNullOrEmpty(text) || text.Length <= maxLen) return text;
        return text[..maxLen] + "...";
    }
}

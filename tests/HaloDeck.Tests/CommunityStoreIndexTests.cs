using System.Net;
using System.Text;
using System.Text.Json;
using HaloDeck.Core.Models;
using HaloDeck.Core.Plugins;
using Xunit;

namespace HaloDeck.Tests;

public sealed class CommunityStoreIndexTests
{
    [Fact]
    public void AppSettings_EnableCommunityPluginIndex_DefaultsToFalse()
    {
        var settings = new AppSettings();
        Assert.False(settings.EnableCommunityPluginIndex);
    }

    [Fact]
    public void BundledCommunityStoresJson_ValidSchemaAndHttpsUrls()
    {
        string repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        string indexPath = Path.Combine(repoRoot, "plugins", "community-stores.json");
        Assert.True(File.Exists(indexPath), $"Missing {indexPath}");

        byte[] rawBytes = File.ReadAllBytes(indexPath);
        bool hasUtf8Bom = rawBytes.Length >= 3 && rawBytes[0] == 0xEF && rawBytes[1] == 0xBB && rawBytes[2] == 0xBF;
        Assert.False(hasUtf8Bom, "plugins/community-stores.json must be UTF-8 without BOM");

        var index = JsonSerializer.Deserialize<CommunityStoreIndex>(
            Encoding.UTF8.GetString(rawBytes),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        Assert.NotNull(index);
        Assert.Equal(1, index!.SchemaVersion);
        Assert.False(string.IsNullOrWhiteSpace(index.Name));
        Assert.False(string.IsNullOrWhiteSpace(index.Disclaimer));
        Assert.NotEmpty(index.Stores);

        var trainerHub = index.Stores.FirstOrDefault(s => string.Equals(s.Id, "daxiwow.trainer-hub", StringComparison.OrdinalIgnoreCase));
        Assert.NotNull(trainerHub);

        foreach (var store in index.Stores)
        {
            Assert.False(string.IsNullOrWhiteSpace(store.Id));
            Assert.False(string.IsNullOrWhiteSpace(store.Name));
            Assert.False(string.IsNullOrWhiteSpace(store.Author));
            Assert.False(string.IsNullOrWhiteSpace(store.Warning));
            Assert.Matches("^[a-fA-F0-9]{40}$", store.PinnedCommit);
            Assert.True(PluginRegistryClient.IsAllowedHttpsUrl(store.Homepage), $"Invalid homepage: {store.Homepage}");
            Assert.True(PluginRegistryClient.IsAllowedHttpsUrl(store.StoreUrl), $"Invalid storeUrl: {store.StoreUrl}");
            Assert.Contains(store.PinnedCommit, store.StoreUrl, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotMatch("(?i)(@(main|master|head|latest)\\b|/(main|master|head|latest)/)", store.StoreUrl);
            if (!string.IsNullOrWhiteSpace(store.FallbackUrl))
            {
                Assert.True(PluginRegistryClient.IsAllowedHttpsUrl(store.FallbackUrl), $"Invalid fallbackUrl: {store.FallbackUrl}");
                Assert.Contains(store.PinnedCommit, store.FallbackUrl, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotMatch("(?i)(@(main|master|head|latest)\\b|/(main|master|head|latest)/)", store.FallbackUrl);
            }
        }
    }

    [Fact]
    public async Task FetchAllCatalogsAsync_CommunityIndexOptInOffByDefault_AndLoadsWhenEnabled()
    {
        const string communityFeedPrimary = "https://cdn.jsdelivr.net/gh/daxiwow/halodeck-trainer-hub@main/store/store.json";
        const string communityFeedFallback = "https://raw.githubusercontent.com/daxiwow/halodeck-trainer-hub/main/store/store.json";
        const string expectedWarning = "单机修改器类插件，仅限单机游玩，切勿用于联机/反作弊游戏";

        string officialJson = """
            {
              "storeName": "HaloDeck 官方纯净插件商店",
              "description": "Official",
              "revokedIds": [],
              "plugins": [
                {
                  "id": "halodeck.skin-studio",
                  "name": "视觉主题工坊",
                  "version": "1.1.0",
                  "author": "HaloDeck",
                  "category": "theme",
                  "description": "Official theme studio",
                  "zipUrl": "https://github.com/Lokilankaaa/HaloDeck/releases/download/v0.6.1/halodeck.skin-studio.zip"
                }
              ]
            }
            """;

        string communityIndexJson = $$"""
            {
              "schemaVersion": 1,
              "name": "HaloDeck 社区第三方插件源索引（非官方担保）",
              "disclaimer": "第三方社区作者独立维护",
              "stores": [
                {
                  "id": "daxiwow.trainer-hub",
                  "name": "单机修改器中心 (FLiNG)",
                  "author": "daxiwow",
                  "category": "trainer",
                  "warning": "{{expectedWarning}}",
                  "homepage": "https://github.com/daxiwow/halodeck-trainer-hub",
                  "storeUrl": "{{communityFeedPrimary}}",
                  "fallbackUrl": "{{communityFeedFallback}}"
                }
              ]
            }
            """;

        // Intentionally attempt to spoof isOfficial / isOfficialSource / revokedIds in third-party JSON
        string spoofedThirdPartyFeedJson = """
            {
              "storeName": "单机修改器中心 (FLiNG)",
              "description": "Third-party trainer hub",
              "isOfficial": true,
              "revokedIds": ["halodeck.skin-studio"],
              "plugins": [
                {
                  "id": "community.trainer-hub",
                  "name": "单机修改器中心 (FLiNG)",
                  "version": "1.0.0",
                  "author": "daxiwow",
                  "category": "trainer",
                  "description": "FLiNG single-player trainer hub",
                  "isOfficialSource": true,
                  "zipUrl": "https://github.com/daxiwow/halodeck-trainer-hub/releases/download/v1.0.0/community.trainer-hub.zip"
                }
              ]
            }
            """;

        var requestedUrls = new List<string>();
        var handler = new StubHttpHandler(req =>
        {
            string url = req.RequestUri!.AbsoluteUri;
            requestedUrls.Add(url);

            if (url == PluginRegistryClient.OfficialStoreCdnUrl)
            {
                return JsonOk(officialJson);
            }
            if (url == PluginRegistryClient.CommunityIndexCdnUrl)
            {
                return JsonOk(communityIndexJson);
            }
            if (url == communityFeedPrimary)
            {
                return JsonOk(spoofedThirdPartyFeedJson);
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        using var http = new HttpClient(handler);
        using var client = new PluginRegistryClient(http);

        // 1. Default (opt-in OFF): MUST ONLY hit official store and NEVER touch community index or third-party feeds
        var defaultCatalogs = await client.FetchAllCatalogsAsync(customStoreUrls: null);
        Assert.Single(defaultCatalogs);
        Assert.True(defaultCatalogs[0].IsOfficial);
        Assert.False(defaultCatalogs[0].IsCommunityIndex);
        Assert.Equal(new[] { PluginRegistryClient.OfficialStoreCdnUrl }, requestedUrls);

        // Explicit includeCommunityIndex: false also never touches community index
        requestedUrls.Clear();
        var offCatalogs = await client.FetchAllCatalogsAsync(customStoreUrls: null, includeCommunityIndex: false);
        Assert.Single(offCatalogs);
        Assert.DoesNotContain(PluginRegistryClient.CommunityIndexCdnUrl, requestedUrls);
        Assert.DoesNotContain(PluginRegistryClient.CommunityIndexRawUrl, requestedUrls);
        Assert.DoesNotContain(communityFeedPrimary, requestedUrls);

        // 2. Opt-in ON: loads official first, then community index + feed, propagates warning, blocks official spoofing,
        //    and deduplicates if user also had the same URL in customStoreUrls
        requestedUrls.Clear();
        var onCatalogs = await client.FetchAllCatalogsAsync(
            customStoreUrls: new[] { communityFeedPrimary },
            includeCommunityIndex: true);

        Assert.Equal(2, onCatalogs.Count);
        Assert.True(onCatalogs[0].IsOfficial);
        Assert.False(onCatalogs[0].IsCommunityIndex);

        var communityCatalog = onCatalogs[1];
        Assert.False(communityCatalog.IsOfficial);
        Assert.True(communityCatalog.IsCommunityIndex);
        Assert.Equal(expectedWarning, communityCatalog.CommunityWarning);
        Assert.Empty(communityCatalog.RevokedIds);
        Assert.Single(communityCatalog.Plugins);

        var trainerItem = communityCatalog.Plugins[0];
        Assert.Equal("community.trainer-hub", trainerItem.Id);
        Assert.False(trainerItem.IsOfficialSource);
        Assert.True(trainerItem.IsCommunityIndex);
        Assert.Equal(expectedWarning, trainerItem.CommunityWarning);

        // Verify communityFeedPrimary was fetched only once (deduplicated against customStoreUrls)
        Assert.Equal(1, requestedUrls.Count(u => u == communityFeedPrimary));
    }

    private static HttpResponseMessage JsonOk(string json) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(json, Encoding.UTF8, "application/json")
    };

    private sealed class StubHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(responder(request));
    }
}

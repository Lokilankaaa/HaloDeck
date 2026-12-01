using System.Text.Json;
using HaloDeck.Core.Plugins;
using Xunit;

namespace HaloDeck.Tests;

public sealed class OfficialPluginsV1Tests
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private static string ResolveRepoRoot()
        => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));

    [Theory]
    [InlineData("examples/plugins/halodeck.lan-drop", "halodeck.lan-drop", true)]
    [InlineData("examples/plugins/halodeck.lossless-scaling", "halodeck.lossless-scaling", true)]
    [InlineData("plugins/template", "author.my-plugin", false)]
    public void OfficialPluginsAndTemplate_PassManifestPermissionsAndAssetValidation(
        string relativeDir,
        string expectedId,
        bool requireFolderMatchesId)
    {
        string repoRoot = ResolveRepoRoot();
        string pluginDir = Path.Combine(repoRoot, relativeDir.Replace('/', Path.DirectorySeparatorChar));
        Assert.True(Directory.Exists(pluginDir), $"Expected plugin directory at {pluginDir}");

        string manifestPath = Path.Combine(pluginDir, "plugin.json");
        Assert.True(File.Exists(manifestPath), $"Missing plugin.json at {manifestPath}");

        var manifest = JsonSerializer.Deserialize<PluginManifest>(File.ReadAllText(manifestPath), JsonOpts);
        var (valid, err) = PluginManifest.Validate(manifest, pluginDir);
        Assert.True(valid, err);
        Assert.NotNull(manifest);
        Assert.Equal(expectedId, manifest!.Id);
        Assert.Contains("console", manifest.Mount);
        Assert.Contains("qam", manifest.Mount);
        Assert.All(manifest.Permissions, perm => Assert.Contains(perm, PluginManifest.AllowedPermissions));

        Assert.True(
            PluginManifest.TryResolveSafeChildPath(pluginDir, manifest.Entry, out string entryPath) && File.Exists(entryPath),
            $"Entry file missing: {manifest.Entry}");

        Assert.NotNull(manifest.Backend);
        Assert.Equal("stdio-jsonrpc", manifest.Backend!.Type);
        Assert.True(
            PluginManifest.TryResolveSafeChildPath(pluginDir, manifest.Backend.Executable, out string backendPath) && File.Exists(backendPath),
            $"Backend worker missing: {manifest.Backend.Executable}");
        Assert.True(manifest.HasPermission("backend"));

        if (requireFolderMatchesId)
        {
            Assert.Equal(expectedId, Path.GetFileName(pluginDir));
        }
    }

    [Fact]
    public void AiPluginAuthoringGuide_ExistsAndDocumentsCoreSdkContract()
    {
        string guidePath = Path.Combine(ResolveRepoRoot(), "docs", "AI_PLUGIN_GUIDE.md");
        Assert.True(File.Exists(guidePath), $"Missing {guidePath}");

        string text = File.ReadAllText(guidePath);
        Assert.Contains("plugin-sdk.js", text);
        Assert.Contains("stdio-jsonrpc", text);
        Assert.Contains("data-focusable=\"true\"", text);
        Assert.Contains("440px", text);
        Assert.Contains("HaloDeckPlugin.backend.call", text);
    }

    [Fact]
    public void AgentSkill_HalodeckPluginDev_ExistsWithValidFrontmatter()
    {
        string skillPath = Path.Combine(ResolveRepoRoot(), ".agents", "skills", "halodeck-plugin-dev", "SKILL.md");
        Assert.True(File.Exists(skillPath), $"Missing Agent Skill at {skillPath}");

        string text = File.ReadAllText(skillPath);
        string[] lines = text.Replace("\r\n", "\n").Split('\n');
        Assert.True(lines.Length > 10, "SKILL.md content unexpectedly short");
        Assert.Equal("---", lines[0].Trim());

        int closingIdx = Array.IndexOf(lines, "---", 1);
        Assert.True(closingIdx > 1, "Missing closing YAML frontmatter delimiter '---'");

        string frontmatter = string.Join("\n", lines[1..closingIdx]);
        Assert.Contains("name: halodeck-plugin-dev", frontmatter);
        Assert.Contains("description:", frontmatter);
        Assert.Contains("docs/AI_PLUGIN_GUIDE.md", text);
        Assert.Contains("pack-plugin.ps1", text);
    }

    [Fact]
    public void OfficialPlugins_CanInstallIntoIsolatedPluginStoreService()
    {
        string repoRoot = ResolveRepoRoot();
        string tempRoot = Path.Combine(Path.GetTempPath(), "HaloDeck_OfficialV1_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);
        try
        {
            var store = new PluginStoreService(Path.Combine(tempRoot, "appdata"));
            foreach (string id in new[] { "halodeck.lan-drop", "halodeck.lossless-scaling" })
            {
                string srcDir = Path.Combine(repoRoot, "examples", "plugins", id);
                var installed = store.InstallFromDirectory(srcDir, enableAfterInstall: true, consentAccepted: true);
                Assert.True(installed.IsValid, installed.ValidationError);
                Assert.True(installed.Enabled);
                Assert.True(installed.HasBackend);
                Assert.Equal(id, installed.Id);
            }
        }
        finally
        {
            try { Directory.Delete(tempRoot, recursive: true); } catch { }
        }
    }
}

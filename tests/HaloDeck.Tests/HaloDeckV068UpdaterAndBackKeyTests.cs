using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using HaloDeck.Core.Models;
using HaloDeck.Core.Services;
using Xunit;

namespace HaloDeck.Tests;

public sealed class HaloDeckV068UpdaterAndBackKeyTests
{
    [Fact]
    public void ComputeGhostPaddleSuppression_AllowsF14OnR4AndF15OnL4AndComboSlots()
    {
        // Exact user repro: L4 = Alt+F4, R4 = F14 (OSD toggle) -> F14 must NOT be suppressed!
        var r4UsesF14 = new GpdControllerConfig
        {
            Connected = true,
            L4Slots = 2,
            L4KeyCode = 0x00E2,
            L4ComboCodes = [0x00E2, 0x003D],
            R4Slots = 1,
            R4KeyCode = 0x0069
        };
        var (supF14A, supF15A) = GpdV2PacketCodec.ComputeGhostPaddleSuppression(r4UsesF14);
        Assert.False(supF14A);
        Assert.True(supF15A);

        // Reverse cross-slot: L4 = F15, R4 = Alt+Tab -> F15 must NOT be suppressed!
        var l4UsesF15 = new GpdControllerConfig
        {
            Connected = true,
            L4Slots = 1,
            L4KeyCode = 0x006A,
            R4Slots = 2,
            R4KeyCode = 0x00E2,
            R4ComboCodes = [0x00E2, 0x002B]
        };
        var (supF14B, supF15B) = GpdV2PacketCodec.ComputeGhostPaddleSuppression(l4UsesF15);
        Assert.True(supF14B);
        Assert.False(supF15B);

        // Neither slot uses F14/F15 -> both ghosts suppressed
        var neitherUsesFn = new GpdControllerConfig
        {
            Connected = true,
            L4Slots = 2,
            L4KeyCode = 0x00E2,
            L4ComboCodes = [0x00E2, 0x003D],
            R4Slots = 1,
            R4KeyCode = 0x0029
        };
        var (supF14C, supF15C) = GpdV2PacketCodec.ComputeGhostPaddleSuppression(neitherUsesFn);
        Assert.True(supF14C);
        Assert.True(supF15C);

        // Combo containing F15 on R4 disables F15 suppression
        var r4ComboF15 = new GpdControllerConfig
        {
            Connected = true,
            R4Slots = 2,
            R4KeyCode = 0x00E0,
            R4ComboCodes = [0x00E0, 0x006A]
        };
        var (supF14D, supF15D) = GpdV2PacketCodec.ComputeGhostPaddleSuppression(r4ComboF15);
        Assert.True(supF14D);
        Assert.False(supF15D);
    }

    [Fact]
    public async Task DownloadAndStageUpdateAsync_ResumesViaHttpRange206AfterMidStreamDrop()
    {
        var (zipBytes, sha256) = BuildValidPortableZip();
        int splitAt = zipBytes.Length / 2;
        var seenRangeStarts = new List<long?>();
        int zipCalls = 0;

        using var handler = new DelegateHandler(req =>
        {
            string url = req.RequestUri!.AbsoluteUri;
            if (url.EndsWith(".sha256", StringComparison.OrdinalIgnoreCase))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent($"{sha256}  HaloDeck-win-x64-portable.zip", Encoding.ASCII)
                };
            }

            zipCalls++;
            long? rangeFrom = req.Headers.Range?.Ranges.FirstOrDefault()?.From;
            seenRangeStarts.Add(rangeFrom);

            if (zipCalls == 1)
            {
                // First attempt delivers only half the payload then simulates a dropped socket mid-stream
                var droppingStream = new TruncatedDroppingStream(zipBytes, splitAt);
                var content = new StreamContent(droppingStream);
                content.Headers.ContentLength = zipBytes.Length;
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
            }

            long start = rangeFrom ?? 0;
            byte[] slice = zipBytes[(int)start..];
            var resp = new HttpResponseMessage(start > 0 ? HttpStatusCode.PartialContent : HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(slice)
            };
            resp.Content.Headers.ContentLength = slice.Length;
            if (start > 0)
            {
                resp.Content.Headers.ContentRange = new ContentRangeHeaderValue(start, zipBytes.Length - 1, zipBytes.Length);
            }
            return resp;
        });

        using var http = new HttpClient(handler);
        using var updater = new AppUpdateService(http);
        string cacheDir = Path.Combine(Path.GetTempPath(), $"HaloDeck_TestCache_{Guid.NewGuid():N}");
        var info = new AppUpdateInfo
        {
            CurrentVersion = "0.6.7",
            LatestVersion = "0.6.8",
            HasUpdate = true,
            DownloadUrl = "https://github.com/Lokilankaaa/HaloDeck/releases/download/v0.6.8/HaloDeck-win-x64-portable.zip",
            Sha256Url = "https://github.com/Lokilankaaa/HaloDeck/releases/download/v0.6.8/HaloDeck-win-x64-portable.zip.sha256"
        };

        StagedAppUpdate? staged = null;
        try
        {
            staged = await updater.DownloadAndStageUpdateAsync(info, downloadCacheDir: cacheDir, maxRetriesPerUrl: 3);

            Assert.Equal(2, zipCalls);
            Assert.Null(seenRangeStarts[0]);
            Assert.Equal(splitAt, seenRangeStarts[1]);
            Assert.Equal(sha256, staged.VerifiedSha256);
            Assert.True(File.Exists(Path.Combine(staged.PayloadDir, "HaloDeck.exe")));
            Assert.Equal(0, AppUpdateService.GetCachedPartialBytes("0.6.8", cacheDir));
        }
        finally
        {
            if (staged is not null && Directory.Exists(staged.StageRoot)) Directory.Delete(staged.StageRoot, true);
            if (Directory.Exists(cacheDir)) Directory.Delete(cacheDir, true);
        }
    }

    [Fact]
    public async Task DownloadAndStageUpdateAsync_PreservesPartialCacheAcrossFailedRunAndResumesOnSecondClick()
    {
        var (zipBytes, sha256) = BuildValidPortableZip();
        int splitAt = zipBytes.Length / 3;
        bool allowComplete = false;
        long? resumeOffsetSeen = null;

        using var handler = new DelegateHandler(req =>
        {
            string url = req.RequestUri!.AbsoluteUri;
            if (url.EndsWith(".sha256", StringComparison.OrdinalIgnoreCase))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent($"{sha256}  HaloDeck-win-x64-portable.zip", Encoding.ASCII)
                };
            }

            if (!allowComplete)
            {
                var content = new StreamContent(new TruncatedDroppingStream(zipBytes, splitAt));
                content.Headers.ContentLength = zipBytes.Length;
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
            }

            long start = req.Headers.Range?.Ranges.FirstOrDefault()?.From ?? 0;
            resumeOffsetSeen = start;
            byte[] slice = zipBytes[(int)start..];
            var resp = new HttpResponseMessage(HttpStatusCode.PartialContent)
            {
                Content = new ByteArrayContent(slice)
            };
            resp.Content.Headers.ContentLength = slice.Length;
            resp.Content.Headers.ContentRange = new ContentRangeHeaderValue(start, zipBytes.Length - 1, zipBytes.Length);
            return resp;
        });

        using var http = new HttpClient(handler);
        using var updater = new AppUpdateService(http);
        string cacheDir = Path.Combine(Path.GetTempPath(), $"HaloDeck_TestCache_{Guid.NewGuid():N}");
        var info = new AppUpdateInfo
        {
            CurrentVersion = "0.6.7",
            LatestVersion = "0.6.8",
            HasUpdate = true,
            DownloadUrl = "https://github.com/Lokilankaaa/HaloDeck/releases/download/v0.6.8/HaloDeck-win-x64-portable.zip",
            Sha256Url = "https://github.com/Lokilankaaa/HaloDeck/releases/download/v0.6.8/HaloDeck-win-x64-portable.zip.sha256"
        };

        StagedAppUpdate? staged = null;
        try
        {
            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                updater.DownloadAndStageUpdateAsync(info, downloadCacheDir: cacheDir, maxRetriesPerUrl: 1));
            Assert.Contains("断点进度", ex.Message);
            Assert.Equal(splitAt, AppUpdateService.GetCachedPartialBytes("0.6.8", cacheDir));

            // User clicks update again -> resumes directly from splitAt
            allowComplete = true;
            staged = await updater.DownloadAndStageUpdateAsync(info, downloadCacheDir: cacheDir, maxRetriesPerUrl: 1);
            Assert.Equal(splitAt, resumeOffsetSeen);
            Assert.True(File.Exists(Path.Combine(staged.PayloadDir, "HaloDeck.exe")));
        }
        finally
        {
            if (staged is not null && Directory.Exists(staged.StageRoot)) Directory.Delete(staged.StageRoot, true);
            if (Directory.Exists(cacheDir)) Directory.Delete(cacheDir, true);
        }
    }

    [Fact]
    public async Task DownloadAndStageUpdateAsync_InstantCacheHitWhenCompletedPartMatchesSha256()
    {
        var (zipBytes, sha256) = BuildValidPortableZip();
        int zipGets = 0;

        using var handler = new DelegateHandler(req =>
        {
            if (req.RequestUri!.AbsoluteUri.EndsWith(".sha256", StringComparison.OrdinalIgnoreCase))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent($"{sha256}  HaloDeck-win-x64-portable.zip", Encoding.ASCII)
                };
            }
            zipGets++;
            return new HttpResponseMessage(HttpStatusCode.InternalServerError);
        });

        using var http = new HttpClient(handler);
        using var updater = new AppUpdateService(http);
        string cacheDir = Path.Combine(Path.GetTempPath(), $"HaloDeck_TestCache_{Guid.NewGuid():N}");
        Directory.CreateDirectory(cacheDir);
        await File.WriteAllBytesAsync(Path.Combine(cacheDir, "HaloDeck-0.6.8.zip.part"), zipBytes);

        var info = new AppUpdateInfo
        {
            CurrentVersion = "0.6.7",
            LatestVersion = "0.6.8",
            HasUpdate = true,
            DownloadUrl = "https://github.com/Lokilankaaa/HaloDeck/releases/download/v0.6.8/HaloDeck-win-x64-portable.zip",
            Sha256Url = "https://github.com/Lokilankaaa/HaloDeck/releases/download/v0.6.8/HaloDeck-win-x64-portable.zip.sha256"
        };

        StagedAppUpdate? staged = null;
        try
        {
            staged = await updater.DownloadAndStageUpdateAsync(info, downloadCacheDir: cacheDir);
            Assert.Equal(0, zipGets);
            Assert.True(File.Exists(Path.Combine(staged.PayloadDir, "HaloDeck.exe")));
        }
        finally
        {
            if (staged is not null && Directory.Exists(staged.StageRoot)) Directory.Delete(staged.StageRoot, true);
            if (Directory.Exists(cacheDir)) Directory.Delete(cacheDir, true);
        }
    }

    [Fact]
    public async Task DownloadAndStageUpdateAsync_DiscardsCorruptPartialOnSha256MismatchAndRecovers()
    {
        var (zipBytes, sha256) = BuildValidPortableZip();
        int zipGets = 0;

        using var handler = new DelegateHandler(req =>
        {
            if (req.RequestUri!.AbsoluteUri.EndsWith(".sha256", StringComparison.OrdinalIgnoreCase))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent($"{sha256}  HaloDeck-win-x64-portable.zip", Encoding.ASCII)
                };
            }

            zipGets++;
            long start = req.Headers.Range?.Ranges.FirstOrDefault()?.From ?? 0;
            if (start == zipBytes.Length)
            {
                var r416 = new HttpResponseMessage(HttpStatusCode.RequestedRangeNotSatisfiable)
                {
                    Content = new ByteArrayContent([])
                };
                r416.Content.Headers.ContentRange = new ContentRangeHeaderValue(zipBytes.Length);
                return r416;
            }

            // Full clean zip
            var resp = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(zipBytes)
            };
            resp.Content.Headers.ContentLength = zipBytes.Length;
            return resp;
        });

        using var http = new HttpClient(handler);
        using var updater = new AppUpdateService(http);
        string cacheDir = Path.Combine(Path.GetTempPath(), $"HaloDeck_TestCache_{Guid.NewGuid():N}");
        Directory.CreateDirectory(cacheDir);

        // Pre-seed corrupt .part with identical length as valid zip
        byte[] corrupt = new byte[zipBytes.Length];
        Array.Fill(corrupt, (byte)0xAB);
        await File.WriteAllBytesAsync(Path.Combine(cacheDir, "HaloDeck-0.6.8.zip.part"), corrupt);

        var info = new AppUpdateInfo
        {
            CurrentVersion = "0.6.7",
            LatestVersion = "0.6.8",
            HasUpdate = true,
            DownloadUrl = "https://github.com/Lokilankaaa/HaloDeck/releases/download/v0.6.8/HaloDeck-win-x64-portable.zip",
            Sha256Url = "https://github.com/Lokilankaaa/HaloDeck/releases/download/v0.6.8/HaloDeck-win-x64-portable.zip.sha256"
        };

        StagedAppUpdate? staged = null;
        try
        {
            staged = await updater.DownloadAndStageUpdateAsync(info, downloadCacheDir: cacheDir, maxRetriesPerUrl: 3);
            Assert.True(zipGets >= 2);
            Assert.Equal(sha256, staged.VerifiedSha256);
            Assert.True(File.Exists(Path.Combine(staged.PayloadDir, "HaloDeck.exe")));
        }
        finally
        {
            if (staged is not null && Directory.Exists(staged.StageRoot)) Directory.Delete(staged.StageRoot, true);
            if (Directory.Exists(cacheDir)) Directory.Delete(cacheDir, true);
        }
    }

    [Fact]
    public void InnoSetupScript_HasNonAdminUserInstallAndSafeUpgradeContracts()
    {
        string repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        string issPath = Path.Combine(repoRoot, "installer", "HaloDeck.iss");
        Assert.True(File.Exists(issPath), $"Missing Inno Setup script: {issPath}");

        string content = File.ReadAllText(issPath, Encoding.UTF8);
        Assert.Contains("PrivilegesRequired=lowest", content);
        Assert.Contains(@"DefaultDirName={localappdata}\Programs\{#MyAppName}", content);
        Assert.Contains("OutputBaseFilename=HaloDeck-Setup-win-x64", content);
        Assert.Contains("CloseApplications=force", content);
        Assert.Contains("ChineseSimplified.isl", content);
        Assert.Contains("StopUserSessionHaloDeck", content);
    }

    private static (byte[] ZipBytes, string Sha256) BuildValidPortableZip()
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            var exeEntry = zip.CreateEntry("HaloDeck.exe");
            using (var s = exeEntry.Open())
            {
                byte[] dummyExe = new byte[128 * 1024];
                new Random(42).NextBytes(dummyExe);
                s.Write(dummyExe, 0, dummyExe.Length);
            }
            var readmeEntry = zip.CreateEntry("README.txt");
            using (var s = readmeEntry.Open())
            {
                byte[] text = Encoding.UTF8.GetBytes("HaloDeck v0.6.8 resumable update test payload");
                s.Write(text, 0, text.Length);
            }
        }
        byte[] bytes = ms.ToArray();
        string sha = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        return (bytes, sha);
    }

    private sealed class DelegateHandler(Func<HttpRequestMessage, HttpResponseMessage> fn) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(fn(request));
    }

    private sealed class TruncatedDroppingStream(byte[] fullData, int failAfterBytes) : Stream
    {
        private int _pos;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => fullData.Length;
        public override long Position { get => _pos; set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_pos >= failAfterBytes)
            {
                throw new IOException("Simulated network drop mid-transfer");
            }
            int toCopy = Math.Min(count, failAfterBytes - _pos);
            Buffer.BlockCopy(fullData, _pos, buffer, offset, toCopy);
            _pos += toCopy;
            return toCopy;
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (_pos >= failAfterBytes)
            {
                throw new IOException("Simulated network drop mid-transfer");
            }
            int toCopy = Math.Min(buffer.Length, failAfterBytes - _pos);
            fullData.AsSpan(_pos, toCopy).CopyTo(buffer.Span);
            _pos += toCopy;
            return ValueTask.FromResult(toCopy);
        }

        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}

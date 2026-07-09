using DotnetGraphHelpers;
using Xunit;

namespace DotnetGraphHelpers.Tests;

public class BotAttachmentDownloaderTests
{
    [Fact]
    public async Task Maps_Jpeg_To_Jpg()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "graph-helpers-tests-" + Guid.NewGuid().ToString("N"));
        try
        {
            var body = new byte[] { 0xFF, 0xD8, 0x00, 0x00 };
            var transport = new FakeHttpTransport(new[]
            {
                FakeHttpTransport.OkBinary(body, "image/jpeg; charset=binary"),
            });
            var downloader = new BotAttachmentDownloader(transport, tempDir);

            var result = await downloader.DownloadAsync("https://example/att", "20260101_sender");

            Assert.EndsWith(".jpg", result.Path);
            Assert.Equal("image/jpeg", result.ContentType);
            Assert.Equal(body.LongLength, result.Size);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public async Task Falls_Back_When_Content_Type_Unknown()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "graph-helpers-tests-" + Guid.NewGuid().ToString("N"));
        try
        {
            var body = new byte[] { 0x01, 0x02 };
            var transport = new FakeHttpTransport(new[]
            {
                FakeHttpTransport.OkBinary(body, "application/octet-stream"),
            });
            var downloader = new BotAttachmentDownloader(transport, tempDir, fallbackExtension: ".bin");

            var result = await downloader.DownloadAsync("https://example/att", "prefix");

            Assert.EndsWith(".bin", result.Path);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }
}


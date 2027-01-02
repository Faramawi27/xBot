using System.Security.Cryptography;
using SilkroadBot.Infrastructure.Connections;

namespace SilkroadBot.UnitTests;

public sealed class ClientInstallationInspectorTests
{
    [Fact]
    public async Task InspectAsync_FingerprintsExecutableAndAdjacentMediaArchive()
    {
        var directory = Path.Combine(Path.GetTempPath(), "xbot-client-inspector-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var executablePath = Path.Combine(directory, "sro_client.exe");
            var mediaPath = Path.Combine(directory, "Media.pk2");
            var executableBytes = new byte[] { 0x4D, 0x5A, 0x01, 0x02, 0x03 };
            var mediaBytes = new byte[] { 0x50, 0x4B, 0x32, 0x00, 0x11 };
            await File.WriteAllBytesAsync(executablePath, executableBytes);
            await File.WriteAllBytesAsync(mediaPath, mediaBytes);

            var result = await new ClientInstallationInspector().InspectAsync(executablePath);

            Assert.Equal(1, result.SchemaVersion);
            Assert.NotEqual(default, result.InspectedAtUtc);
            Assert.Equal(Convert.ToHexString(SHA256.HashData(executableBytes)), result.ExecutableSha256);
            Assert.Equal((long)executableBytes.Length, result.ExecutableLength);
            Assert.NotNull(result.MediaArchive);
            Assert.Equal("Media.pk2", result.MediaArchive!.FileName);
            Assert.Equal(Convert.ToHexString(SHA256.HashData(mediaBytes)), result.MediaArchive!.Sha256);
            Assert.Equal((long)mediaBytes.Length, result.MediaArchive!.Length);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task InspectAsync_ReportsMissingMediaArchiveWithoutFailing()
    {
        var directory = Path.Combine(Path.GetTempPath(), "xbot-client-inspector-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var executablePath = Path.Combine(directory, "sro_client.exe");
            await File.WriteAllBytesAsync(executablePath, [0x4D, 0x5A]);

            var result = await new ClientInstallationInspector().InspectAsync(executablePath);

            Assert.Null(result.MediaArchive);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task InspectAsync_RejectsMissingExecutable()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "missing.exe");
        await Assert.ThrowsAsync<FileNotFoundException>(
            () => new ClientInstallationInspector().InspectAsync(path));
    }
}

using System.Diagnostics;
using System.Security.Cryptography;
using SilkroadBot.Application.Clients;

namespace SilkroadBot.Infrastructure.Connections;

/// <summary>
/// Produces a deterministic, read-only fingerprint of a user-selected Silkroad
/// executable and its adjacent Media.pk2, when present. No game process is opened.
/// </summary>
public sealed class ClientInstallationInspector
{
    public async Task<ClientInstallationFingerprint> InspectAsync(
        string executablePath,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(executablePath))
            throw new ArgumentException("An executable path is required.", nameof(executablePath));

        var inspectedAtUtc = DateTimeOffset.UtcNow;
        var fullPath = Path.GetFullPath(executablePath);
        var executable = new FileInfo(fullPath);
        if (!executable.Exists)
            throw new FileNotFoundException("The selected client executable was not found.", fullPath);

        var executableHash = await HashFileAsync(fullPath, cancellationToken).ConfigureAwait(false);
        var version = FileVersionInfo.GetVersionInfo(fullPath);

        ClientAssetFingerprint? media = null;
        var mediaPath = Path.Combine(executable.DirectoryName!, "Media.pk2");
        var mediaFile = new FileInfo(mediaPath);
        if (mediaFile.Exists)
        {
            var mediaHash = await HashFileAsync(mediaPath, cancellationToken).ConfigureAwait(false);
            media = new ClientAssetFingerprint(
                mediaFile.Name,
                mediaHash,
                mediaFile.Length,
                new DateTimeOffset(mediaFile.LastWriteTimeUtc, TimeSpan.Zero));
        }

        executable.Refresh();
        return new ClientInstallationFingerprint(
            fullPath,
            executableHash,
            executable.Length,
            new DateTimeOffset(executable.LastWriteTimeUtc, TimeSpan.Zero),
            NullIfWhiteSpace(version.FileVersion),
            NullIfWhiteSpace(version.ProductVersion),
            media)
        {
            InspectedAtUtc = inspectedAtUtc
        };
    }

    private static async Task<string> HashFileAsync(string path, CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(
            path, FileMode.Open, FileAccess.Read, FileShare.Read,
            bufferSize: 1024 * 1024,
            options: FileOptions.Asynchronous | FileOptions.SequentialScan);
        var hash = await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false);
        return Convert.ToHexString(hash);
    }

    private static string? NullIfWhiteSpace(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

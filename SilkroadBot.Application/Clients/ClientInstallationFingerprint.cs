namespace SilkroadBot.Application.Clients;

/// <summary>
/// Read-only identity evidence for a selected client installation. Hashes identify
/// exact files; they do not imply protocol or telemetry compatibility.
/// </summary>
public sealed record ClientInstallationFingerprint(
    string ExecutablePath,
    string ExecutableSha256,
    long ExecutableLength,
    DateTimeOffset ExecutableLastWriteUtc,
    string? FileVersion,
    string? ProductVersion,
    ClientAssetFingerprint? MediaArchive);

public sealed record ClientAssetFingerprint(
    string FileName,
    string Sha256,
    long Length,
    DateTimeOffset LastWriteUtc);

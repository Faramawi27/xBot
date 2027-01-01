using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SilkroadBot.Domain.Connections.Adapters;

namespace SilkroadBot.Application.Connections;

public enum GameClientSessionState
{
    NoProfileSelected,
    ClientNotRunning,
    UnsupportedServerProfile,
    ClientFingerprintMismatch,
    Verified
}

public sealed record GameClientSessionResult(
    GameClientSessionState State,
    GameClientInfo? Client,
    string Message,
    string? ServerName = null,
    string? ClientVersion = null);

/// <summary>
/// Evaluates the selected saved client against observable local process and adapter data.
/// A verified result means executable fingerprint compatibility only; it does not mean logged in.
/// </summary>
public sealed class GameClientSessionService
{
    public GameClientSessionResult Evaluate(
        ClientInstance? profile,
        IReadOnlyCollection<GameClientInfo> runningClients,
        IServerAdapter? adapter)
    {
        ArgumentNullException.ThrowIfNull(runningClients);

        if (profile is null)
            return new(GameClientSessionState.NoProfileSelected, null,
                "Select a saved client profile.");

        var client = runningClients.FirstOrDefault(x => PathsEqual(
            x.ExecutablePath, profile.ExecutablePath));

        if (client is null)
            return new(GameClientSessionState.ClientNotRunning, null,
                $"Selected client '{profile.Name}' is not running.");

        if (!TryResolveServerProfile(profile.ServerProfile, out var serverName, out var clientVersion))
            return new(GameClientSessionState.UnsupportedServerProfile, client,
                "The saved server profile is not recognized.");

        if (adapter is null ||
            !adapter.Supports(serverName, clientVersion))
            return new(GameClientSessionState.UnsupportedServerProfile, client,
                $"No adapter supports {serverName} {clientVersion}.",
                serverName, clientVersion);

        if (string.IsNullOrWhiteSpace(client.Sha256) ||
            string.Equals(client.Sha256, "Unavailable", StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(client.Sha256, adapter.ExpectedClientSha256, StringComparison.OrdinalIgnoreCase))
            return new(GameClientSessionState.ClientFingerprintMismatch, client,
                "The running executable fingerprint does not match the adapter.",
                serverName, clientVersion);

        return new(GameClientSessionState.Verified, client,
            "Executable fingerprint verified. Login state is not established.",
            serverName, clientVersion);
    }

    private static bool TryResolveServerProfile(
        string? value, out string serverName, out string clientVersion)
    {
        serverName = string.Empty;
        clientVersion = string.Empty;

        if (string.IsNullOrWhiteSpace(value))
            return false;

        var separator = value.Trim().LastIndexOf(' ');
        if (separator <= 0 || separator == value.Trim().Length - 1)
            return false;

        var normalized = value.Trim();
        serverName = normalized[..separator].Trim();
        clientVersion = normalized[(separator + 1)..].Trim();
        return serverName.Length > 0 && clientVersion.Length > 0;
    }

    private static bool PathsEqual(string? left, string? right)
    {
        if (string.IsNullOrWhiteSpace(left) || string.IsNullOrWhiteSpace(right))
            return false;

        try
        {
            return string.Equals(
                Path.GetFullPath(left).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                Path.GetFullPath(right).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
        }
        catch (Exception) when (left is not null && right is not null)
        {
            return string.Equals(left, right,
                OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
        }
    }
}

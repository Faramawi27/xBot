using System;
using System.Collections.Generic;
using System.Linq;

namespace SilkroadBot.Application.Connections;

/// <summary>
/// Tracks stable runtime identities for executable-fingerprint-verified client processes.
/// These are process sessions only; they do not imply character selection or game login.
/// </summary>
public sealed class VerifiedClientProcessSessionRegistry
{
    private readonly object gate = new();
    private readonly Dictionary<ClientProcessIdentity, VerifiedClientProcessSession> sessions = [];

    public event Action<IReadOnlyList<VerifiedClientProcessSession>>? SessionsChanged;

    public IReadOnlyList<VerifiedClientProcessSession> GetCurrent()
    {
        lock (gate)
            return sessions.Values.OrderBy(x => x.Process.StartTime).ToArray();
    }

    public IReadOnlyList<VerifiedClientProcessSession> Refresh(
        IEnumerable<GameClientSessionResult> evaluations)
    {
        ArgumentNullException.ThrowIfNull(evaluations);

        var verified = evaluations
            .Where(x => x.State == GameClientSessionState.Verified && x.Client is not null)
            .Select(x => new VerifiedClientProcessSessionInput(
                x.Client!, x.ServerName, x.ClientVersion))
            .GroupBy(item => ClientProcessIdentity.From(item.Process))
            .Select(group => group.First())
            .ToArray();

        IReadOnlyList<VerifiedClientProcessSession> current;
        bool changed;

        lock (gate)
        {
            var incoming = verified.ToDictionary(
                item => ClientProcessIdentity.From(item.Process),
                item => item);

            changed = sessions.Count != incoming.Count ||
                sessions.Any(existing => !incoming.ContainsKey(existing.Key)) ||
                sessions.Any(existing => incoming.TryGetValue(existing.Key, out var item) &&
                    (!string.Equals(existing.Value.ServerName, item.ServerName, StringComparison.OrdinalIgnoreCase) ||
                     !string.Equals(existing.Value.ClientVersion, item.ClientVersion, StringComparison.OrdinalIgnoreCase)));

            foreach (var removed in sessions.Keys.Where(key => !incoming.ContainsKey(key)).ToArray())
                sessions.Remove(removed);

            foreach (var item in incoming)
            {
                if (sessions.TryGetValue(item.Key, out var existing))
                    sessions[item.Key] = existing with
                    {
                        Process = item.Value.Process,
                        ServerName = item.Value.ServerName,
                        ClientVersion = item.Value.ClientVersion
                    };
                else
                    sessions[item.Key] = new VerifiedClientProcessSession(
                        Guid.NewGuid(), item.Value.Process, item.Value.ServerName, item.Value.ClientVersion);
            }

            current = sessions.Values.OrderBy(x => x.Process.StartTime).ToArray();
        }

        if (changed)
            SessionsChanged?.Invoke(current);

        return current;
    }

    private sealed record VerifiedClientProcessSessionInput(
        GameClientInfo Process,
        string? ServerName,
        string? ClientVersion);

    private readonly record struct ClientProcessIdentity(
        int ProcessId,
        DateTime StartTime,
        string ExecutablePath)
    {
        public static ClientProcessIdentity From(GameClientInfo client) =>
            new(client.ProcessId, client.StartTime, client.ExecutablePath);
    }
}

public sealed record VerifiedClientProcessSession(
    Guid SessionId,
    GameClientInfo Process,
    string? ServerName = null,
    string? ClientVersion = null);

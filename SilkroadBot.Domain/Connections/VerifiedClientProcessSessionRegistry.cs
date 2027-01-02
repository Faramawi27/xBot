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
            .Select(x => x.Client!)
            .GroupBy(ClientProcessIdentity.From)
            .Select(group => group.First())
            .ToArray();

        IReadOnlyList<VerifiedClientProcessSession> current;
        bool changed;

        lock (gate)
        {
            var incoming = verified.ToDictionary(
                ClientProcessIdentity.From,
                client => client);

            changed = sessions.Count != incoming.Count ||
                sessions.Any(existing =>
                    !incoming.ContainsKey(existing.Key) ||
                    !Equals(existing.Value.Process, incoming[existing.Key]));

            foreach (var removed in sessions.Keys.Where(key => !incoming.ContainsKey(key)).ToArray())
                sessions.Remove(removed);

            foreach (var item in incoming)
            {
                if (sessions.TryGetValue(item.Key, out var existing))
                    sessions[item.Key] = existing with { Process = item.Value };
                else
                    sessions[item.Key] = new VerifiedClientProcessSession(Guid.NewGuid(), item.Value);
            }

            current = sessions.Values.OrderBy(x => x.Process.StartTime).ToArray();
        }

        if (changed)
            SessionsChanged?.Invoke(current);

        return current;
    }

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
    GameClientInfo Process);

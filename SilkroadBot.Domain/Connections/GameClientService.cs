
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Linq;
using System.Security.Cryptography;
using SilkroadBot.Domain.Connections.Adapters;

namespace SilkroadBot.Application.Connections;

public sealed class GameClientInfo
{
    public int ProcessId { get; init; }
    public string ProcessName { get; init; } = string.Empty;
    public string ExecutablePath { get; init; } = string.Empty;
    public DateTime StartTime { get; init; }

    public string FileVersion { get; init; } = "Unavailable";
    public string ProductVersion { get; init; } = "Unavailable";
    public string Sha256 { get; init; } = "Unavailable";
}

public sealed class GameClientService
{
    private const string ProcessName = "sro_client";
    private static readonly ConcurrentDictionary<string, (long Length, DateTime LastWriteUtc, string Hash)> HashCache = new(StringComparer.OrdinalIgnoreCase);

    public GameClientInfo? FindRunningClient() =>
        FindRunningClients().FirstOrDefault();

    /// <summary>
    /// Returns every running Silkroad client process that can be inspected.
    /// Each Process handle is disposed before this method returns.
    /// </summary>
    public IReadOnlyList<GameClientInfo> FindRunningClients()
    {
        var processes = Process.GetProcessesByName(ProcessName);
        var clients = new List<GameClientInfo>(processes.Length);

        try
        {
            foreach (var process in processes)
            {
                string executablePath;
                DateTime startTime;

                try
                {
                    executablePath = process.MainModule?.FileName ?? string.Empty;
                    startTime = process.StartTime;
                }
                catch (Win32Exception)
                {
                    continue;
                }
                catch (InvalidOperationException)
                {
                    continue;
                }

                string fileVersion = "Unavailable";
                string productVersion = "Unavailable";
                string sha256 = "Unavailable";

                if (!string.IsNullOrWhiteSpace(executablePath))
                {
                    try
                    {
                        var versionInfo = FileVersionInfo.GetVersionInfo(executablePath);
                        fileVersion = versionInfo.FileVersion ?? "Unavailable";
                        productVersion = versionInfo.ProductVersion ?? "Unavailable";
                    }
                    catch (Exception)
                    {
                        // Version metadata is optional; retain the process entry.
                    }

                    try
                    {
                        sha256 = GetCachedSha256(executablePath);
                    }
                    catch (Exception)
                    {
                        // Hashing can fail due to access or file-sharing restrictions.
                    }
                }

                clients.Add(new GameClientInfo
                {
                    ProcessId = process.Id,
                    ProcessName = process.ProcessName,
                    ExecutablePath = executablePath,
                    StartTime = startTime,
                    FileVersion = fileVersion,
                    ProductVersion = productVersion,
                    Sha256 = sha256
                });
            }

            return clients
                .OrderBy(client => client.StartTime)
                .ToArray();
        }
        finally
        {
            foreach (var process in processes)
                process.Dispose();
        }
    }

    public bool MatchesAdapter(
        GameClientInfo client,
        IServerAdapter adapter)
    {
        if (string.IsNullOrWhiteSpace(client.Sha256) ||
            client.Sha256 == "Unavailable")
        {
            return false;
        }

        return string.Equals(
            client.Sha256,
            adapter.ExpectedClientSha256,
            StringComparison.OrdinalIgnoreCase);
    }

    private static string GetCachedSha256(string filePath)
    {
        var info = new FileInfo(filePath);
        var fullPath = info.FullName;
        var lastWriteUtc = info.LastWriteTimeUtc;

        if (HashCache.TryGetValue(fullPath, out var cached) &&
            cached.Length == info.Length &&
            cached.LastWriteUtc == lastWriteUtc)
        {
            return cached.Hash;
        }

        var hash = CalculateSha256(fullPath);
        HashCache[fullPath] = (info.Length, lastWriteUtc, hash);
        return hash;
    }

    private static string CalculateSha256(string filePath)
    {
        using var stream = new FileStream(
            filePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete);

        byte[] hash = SHA256.HashData(stream);

        return Convert.ToHexString(hash);
    }

    public bool IsClientRunning()
    {
        var processes = Process.GetProcessesByName(ProcessName);

        try
        {
            return processes.Length > 0;
        }
        finally
        {
            foreach (var process in processes)
            {
                process.Dispose();
            }
        }
    }
}

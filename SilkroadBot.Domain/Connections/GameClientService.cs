
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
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

    public GameClientInfo? FindRunningClient()
    {
        var processes = Process.GetProcessesByName(ProcessName);

        try
        {
            foreach (var process in processes)
            {
                string executablePath = string.Empty;
                DateTime startTime = DateTime.MinValue;

                try
                {
                    executablePath = process.MainModule?.FileName
                        ?? string.Empty;
                }
                catch (Win32Exception)
                {
                }
                catch (InvalidOperationException)
                {
                    continue;
                }

                try
                {
                    startTime = process.StartTime;
                }
                catch (Win32Exception)
                {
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
                        var versionInfo =
                            FileVersionInfo.GetVersionInfo(executablePath);

                        fileVersion =
                            versionInfo.FileVersion ?? "Unavailable";

                        productVersion =
                            versionInfo.ProductVersion ?? "Unavailable";
                    }
                    catch (Exception)
                    {
                    }

                    try
                    {
                        sha256 = CalculateSha256(executablePath);
                    }
                    catch (Exception)
                    {
                        sha256 = "Unavailable";
                    }
                }

                return new GameClientInfo
                {
                    ProcessId = process.Id,
                    ProcessName = process.ProcessName,
                    ExecutablePath = executablePath,
                    StartTime = startTime,
                    FileVersion = fileVersion,
                    ProductVersion = productVersion,
                    Sha256 = sha256
                };
            }

            return null;
        }
        finally
        {
            foreach (var process in processes)
            {
                process.Dispose();
            }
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

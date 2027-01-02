namespace SilkroadBot.Application.Plugins;

/// <summary>
/// Discovers validated plugin manifests without loading or executing plugin code.
/// Each plugin is isolated so one malformed folder cannot stop discovery.
/// </summary>
public sealed class PluginManifestDiscovery
{
    private const string ManifestFileName = "plugin.json";

    public PluginDiscoveryResult Discover(string pluginsRoot)
    {
        if (string.IsNullOrWhiteSpace(pluginsRoot))
            throw new ArgumentException("A plugin root directory is required.", nameof(pluginsRoot));

        var plugins = new List<PluginDescriptor>();
        var issues = new List<PluginDiscoveryIssue>();
        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        var root = Path.GetFullPath(pluginsRoot);

        if (!Directory.Exists(root))
            return new PluginDiscoveryResult(plugins, issues);

        try
        {
            if ((File.GetAttributes(root) & FileAttributes.ReparsePoint) != 0)
            {
                issues.Add(new PluginDiscoveryIssue(root, "Plugin root cannot be a symbolic link or reparse point."));
                return new PluginDiscoveryResult(plugins, issues);
            }

            foreach (var directory in Directory.EnumerateDirectories(root).OrderBy(path => path, StringComparer.OrdinalIgnoreCase))
            {
                var directoryName = Path.GetFileName(directory);
                try
                {
                    if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0)
                    {
                        issues.Add(new PluginDiscoveryIssue(directoryName, "Plugin directory cannot be a symbolic link or reparse point."));
                        continue;
                    }

                    var manifestPath = Path.Combine(directory, ManifestFileName);
                    if (!File.Exists(manifestPath))
                    {
                        issues.Add(new PluginDiscoveryIssue(directoryName, "plugin.json was not found."));
                        continue;
                    }

                    if ((File.GetAttributes(manifestPath) & FileAttributes.ReparsePoint) != 0)
                    {
                        issues.Add(new PluginDiscoveryIssue(directoryName, "Manifest cannot be a symbolic link or reparse point."));
                        continue;
                    }

                    var info = new FileInfo(manifestPath);
                    if (info.Length <= 0 || info.Length > PluginManifestJsonReader.MaximumManifestBytes)
                    {
                        issues.Add(new PluginDiscoveryIssue(directoryName, "Manifest size is outside the allowed 1-64 KiB range."));
                        continue;
                    }

                    var bytes = File.ReadAllBytes(manifestPath);
                    if (!PluginManifestJsonReader.TryRead(bytes, out var manifest, out var permissions, out var error) ||
                        manifest is null)
                    {
                        issues.Add(new PluginDiscoveryIssue(directoryName, error));
                        continue;
                    }

                    if (!EntryPointExistsInsideDirectory(directory, manifest.EntryPoint))
                    {
                        issues.Add(new PluginDiscoveryIssue(directoryName, "Plugin entry point is missing or traverses a reparse point."));
                        continue;
                    }

                    if (!seenIds.Add(manifest.Id))
                    {
                        issues.Add(new PluginDiscoveryIssue(directoryName, "Duplicate plugin ID; only the first discovered plugin is accepted."));
                        continue;
                    }

                    plugins.Add(new PluginDescriptor(directory, manifest, permissions));
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
                {
                    issues.Add(new PluginDiscoveryIssue(directoryName, "Plugin folder could not be inspected safely."));
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            issues.Add(new PluginDiscoveryIssue(root, "Plugin root could not be inspected safely."));
        }

        return new PluginDiscoveryResult(plugins.AsReadOnly(), issues.AsReadOnly());
    }

    private static bool EntryPointExistsInsideDirectory(string pluginDirectory, string entryPoint)
    {
        var current = pluginDirectory;
        var segments = entryPoint.Replace('\\', '/').Split('/');
        for (var index = 0; index < segments.Length; index++)
        {
            current = Path.Combine(current, segments[index]);
            if (!File.Exists(current) && !Directory.Exists(current))
                return false;

            if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                return false;

            if (index < segments.Length - 1 && !Directory.Exists(current))
                return false;
        }

        return File.Exists(current);
    }
}

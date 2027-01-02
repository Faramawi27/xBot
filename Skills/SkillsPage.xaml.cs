using Microsoft.Win32;
using SilkroadBot.Application.Skills;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace SilkroadBot.Skills;

public partial class SkillsPage : UserControl
{
    private readonly SkillIconCache iconCache = SkillIconCache.Shared;
    private readonly SkillReferenceCatalogStore catalogStore = SkillReferenceCatalogStore.Shared;
    private ICollectionView? skillsView;
    private string? selectedArchivePath;
    private int previewRequestVersion;

    public SkillsPage()
    {
        InitializeComponent();
    }

    private async void SelectArchiveButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Select Silkroad Media.pk2",
            Filter = "Silkroad PK2 archive (Media.pk2)|Media.pk2;*.pk2|All files (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false
        };

        if (dialog.ShowDialog() != true)
            return;

        selectedArchivePath = dialog.FileName;
        previewRequestVersion++;
        ArchivePathText.Text = dialog.FileName;
        DefaultIconImage.Source = null;
        ArchiveStatusText.Text = "Checking the icon cache...";
        IsEnabled = false;

        try
        {
            const string defaultIconPath = "icon/icon_default.ddj";
            if (iconCache.TryGet(dialog.FileName, defaultIconPath, out var cachedBitmap))
            {
                DefaultIconImage.Source = cachedBitmap;
                ArchiveStatusText.Text = "Media.pk2 opened; default icon loaded from cache.";
                return;
            }

            ArchiveStatusText.Text = "Reading the archive and decoding the default icon...";
            var result = await Task.Run(() => ReadDefaultIcon(dialog.FileName));
            if (result.Error is not null)
            {
                ArchiveStatusText.Text = result.Error;
                return;
            }

            if (result.Dds is null)
            {
                ArchiveStatusText.Text = "The default icon entry is empty.";
                return;
            }

            if (!DdsBitmapSourceFactory.TryCreate(result.Dds, out var bitmap, out var decodeError))
            {
                ArchiveStatusText.Text = decodeError;
                return;
            }

            if (bitmap is null)
            {
                ArchiveStatusText.Text = "The DDS decoder returned no bitmap.";
                return;
            }

            iconCache.TryAdd(dialog.FileName, defaultIconPath, bitmap);
            DefaultIconImage.Source = bitmap;
            ArchiveStatusText.Text = "Media.pk2 loaded read-only; default icon preview is ready.";
        }
        catch (Exception ex) when (
            ex is IOException ||
            ex is UnauthorizedAccessException ||
            ex is InvalidDataException ||
            ex is NotSupportedException)
        {
            ArchiveStatusText.Text = $"Could not read this archive: {ex.Message}";
        }
        finally
        {
            IsEnabled = true;
        }
    }

    private async void SelectReferenceButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Select a tab-separated skill reference export",
            Filter = "Tab-separated text (*.tsv;*.txt)|*.tsv;*.txt|All files (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false
        };

        if (dialog.ShowDialog() != true)
            return;

        ReferencePathText.Text = dialog.FileName;
        previewRequestVersion++;
        ArchiveStatusText.Text = "Importing skill reference rows...";
        SkillsGrid.ItemsSource = null;
        skillsView = null;
        SkillCountText.Text = "0 reference skills";
        IsEnabled = false;

        try
        {
            var fileInfo = new FileInfo(dialog.FileName);
            if (fileInfo.Length > 16 * 1024 * 1024)
            {
                ArchiveStatusText.Text = "The reference export exceeds the 16 MiB import limit.";
                return;
            }

            var content = await Task.Run(() => File.ReadAllText(dialog.FileName));
            if (!int.TryParse(IdColumnTextBox.Text, out var idColumn) ||
                !int.TryParse(NameColumnTextBox.Text, out var nameColumn) ||
                !int.TryParse(IconColumnTextBox.Text, out var iconColumn) ||
                idColumn < 0 || nameColumn < 0 || iconColumn < 0)
            {
                ArchiveStatusText.Text = "Column indexes must be non-negative whole numbers (zero-based).";
                return;
            }

            var hasHeader = HasHeaderCheckBox.IsChecked == true;
            var result = await Task.Run(() =>
            {
                using var reader = new StringReader(content);
                var layout = new SkillReferenceTextLayout(
                    SkillIdColumn: idColumn,
                    NameColumn: nameColumn,
                    UiIconFileColumn: iconColumn,
                    Delimiter: '\t',
                    HasHeader: hasHeader);

                return SkillReferenceTextReader.TryRead(
                    reader, layout, out var catalog, out var error)
                    ? (Catalog: catalog, Error: (string?)null)
                    : (Catalog: (SkillReferenceCatalog?)null, Error: error);
            });

            if (result.Catalog is null)
            {
                ArchiveStatusText.Text = result.Error ?? "The skill reference file could not be imported.";
                return;
            }

            catalogStore.Publish(result.Catalog);
            skillsView = CollectionViewSource.GetDefaultView(result.Catalog.Skills);
            skillsView.Filter = IsSkillVisible;
            SkillsGrid.ItemsSource = skillsView;
            UpdateSkillCount();
            ArchiveStatusText.Text = $"Loaded {result.Catalog.Count:N0} reference entries. These are lookup metadata only; live learned skills still require a client adapter.";
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            ArchiveStatusText.Text = $"Could not read the reference file: {ex.Message}";
        }
        finally
        {
            IsEnabled = true;
        }
    }

    private void SkillSearchTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        skillsView?.Refresh();
        UpdateSkillCount();
    }

    private bool IsSkillVisible(object item)
    {
        if (item is not SkillReferenceMetadata skill)
            return false;

        var query = SkillSearchTextBox.Text.Trim();
        if (query.Length == 0)
            return true;

        return skill.SkillId.ToString(CultureInfo.InvariantCulture).Contains(query, StringComparison.OrdinalIgnoreCase) ||
               skill.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
               (skill.UiIconFile?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false);
    }

    private void UpdateSkillCount()
    {
        var visibleCount = skillsView?.Cast<object>().Count() ?? 0;
        var totalCount = catalogStore.Current?.Count ?? 0;
        SkillCountText.Text = visibleCount == totalCount
            ? $"{totalCount:N0} skills"
            : $"{visibleCount:N0} / {totalCount:N0} skills";
    }

    private async void SkillsGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (SkillsGrid.SelectedItem is not SkillReferenceMetadata skill)
            return;

        if (string.IsNullOrWhiteSpace(selectedArchivePath))
        {
            ArchiveStatusText.Text = $"Selected {skill.Name} ({skill.SkillId}). Select Media.pk2 to preview its icon.";
            return;
        }

        var archivePath = selectedArchivePath;
        var entryPath = skill.IconArchivePath;
        var requestVersion = ++previewRequestVersion;
        ArchiveStatusText.Text = $"Loading icon for {skill.Name}...";
        try
        {
            if (iconCache.TryGet(archivePath, entryPath, out var cachedBitmap))
            {
                DefaultIconImage.Source = cachedBitmap;
                ArchiveStatusText.Text = $"Icon for {skill.Name} loaded from cache.";
                return;
            }

            var result = await Task.Run(() => ReadSkillIcon(archivePath, entryPath));
            if (requestVersion != previewRequestVersion || !ReferenceEquals(SkillsGrid.SelectedItem, skill))
                return;

            if (result.Error is not null || result.Dds is null)
            {
                ArchiveStatusText.Text = result.Error ?? $"No icon data found for {skill.Name}.";
                return;
            }

            if (!DdsBitmapSourceFactory.TryCreate(result.Dds, out var bitmap, out var decodeError) ||
                bitmap is null)
            {
                ArchiveStatusText.Text = decodeError.Length > 0
                    ? decodeError
                    : $"Could not decode the icon for {skill.Name}.";
                return;
            }

            iconCache.TryAdd(archivePath, entryPath, bitmap);
            DefaultIconImage.Source = bitmap;
            ArchiveStatusText.Text = result.UsedDefault
                ? $"No dedicated icon was found for {skill.Name}; showing the default icon."
                : $"Showing icon for {skill.Name} (ID {skill.SkillId}).";
        }
        catch (Exception ex) when (
            ex is IOException ||
            ex is UnauthorizedAccessException ||
            ex is InvalidDataException ||
            ex is NotSupportedException)
        {
            if (requestVersion == previewRequestVersion)
                ArchiveStatusText.Text = $"Could not load skill icon: {ex.Message}";
        }
    }

    private static (byte[]? Dds, string? Error, bool UsedDefault) ReadSkillIcon(string archivePath, string entryPath)
    {
        using var archive = new Pk2ReadOnlyArchive(archivePath);
        return SkillIconArchiveReader.TryReadDds(
            archive, entryPath, out var dds, out var usedDefault, out var error)
            ? (dds, null, usedDefault)
            : (null, error, usedDefault);
    }

    private static (byte[]? Dds, string? Error) ReadDefaultIcon(string archivePath)
    {
        using var archive = new Pk2ReadOnlyArchive(archivePath);
        return SkillIconArchiveReader.TryReadDds(
            archive, SkillIconArchiveReader.DefaultIconArchivePath,
            out var dds, out _, out var error)
            ? (dds, null)
            : (null, error);
    }
}

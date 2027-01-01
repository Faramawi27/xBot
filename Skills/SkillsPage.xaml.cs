using Microsoft.Win32;
using SilkroadBot.Application.Skills;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;

namespace SilkroadBot.Skills;

public partial class SkillsPage : UserControl
{
    private readonly SkillIconCache iconCache = new();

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
                ArchiveStatusText.Text = "Default icon loaded from cache.";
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
            ArchiveStatusText.Text = "Default icon loaded and cached from the selected read-only archive.";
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

    private static (byte[]? Dds, string? Error) ReadDefaultIcon(string archivePath)
    {
        using var archive = new Pk2ReadOnlyArchive(archivePath);
        if (!archive.TryReadFile("icon/icon_default.ddj", out var ddj, out var readError))
            return (null, readError);

        if (!DdjPayloadReader.TryExtractDds(ddj, out var dds, out var extractError))
            return (null, extractError);

        return (dds, null);
    }
}

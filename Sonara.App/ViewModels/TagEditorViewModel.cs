using CommunityToolkit.Mvvm.ComponentModel;
using Sonara.App.ViewModels;
using Sonara.Core;
using System.Globalization;

namespace Sonara.App;

public partial class TagEditorViewModel(ITagService tagService, PlayerViewModel player) : ObservableObject
{
    public const int MaxCoverBytes = 10 * 1024 * 1024;
    private TrackInfo? original;
    private bool coverChanged;
    private string coverMimeType = "";

    [ObservableProperty] private string title = "";
    [ObservableProperty] private string artist = "";
    [ObservableProperty] private string album = "";
    [ObservableProperty] private string albumArtists = "";
    [ObservableProperty] private string genre = "";
    [ObservableProperty] private string year = "";
    [ObservableProperty] private string trackNumber = "";
    [ObservableProperty] private byte[]? coverData;
    [ObservableProperty] private string errorMessage = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEdit))]
    [NotifyPropertyChangedFor(nameof(CanClose))]
    private bool isBusy;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEdit))]
    private bool isLoaded;

    public bool CanEdit => IsLoaded && !IsBusy;
    public bool CanClose => !IsBusy;

    public bool LastSaveDeferred { get; private set; }

    public async Task LoadAsync(TrackInfo? track)
    {
        if (IsBusy) return;
        IsLoaded = false;
        original = null;
        CoverData = null;
        coverChanged = false;
        ErrorMessage = "";
        if (track == null || string.IsNullOrWhiteSpace(track.FilePath))
        {
            ErrorMessage = "Трек не передан редактору.";
            return;
        }

        IsBusy = true;
        try
        {
            var tags = await tagService.ReadAsync(track.FilePath);
            var cover = await tagService.ReadCoverAsync(track.FilePath);

            var pending = player.GetPendingTagEdit(track.FilePath);
            if (pending is not null)
            {
                tags = pending.Tags;
                cover = pending.Cover ?? cover;
            }

            // The navigation parameter identifies the file; metadata must not redirect writes.
            original = tags with { FilePath = track.FilePath };
            Title = tags.Title;
            Artist = tags.Artist;
            Album = tags.Album;
            AlbumArtists = tags.AlbumArtists;
            Genre = tags.Genre;
            Year = tags.Year?.ToString(CultureInfo.InvariantCulture) ?? "";
            TrackNumber = tags.TrackNumber?.ToString(CultureInfo.InvariantCulture) ?? "";
            CoverData = cover;
            IsLoaded = true;
        }
        catch (Exception)
        {
            ErrorMessage = "Не удалось прочитать теги или обложку. Попробуйте загрузить снова.";
        }
        finally { IsBusy = false; }
    }

    public async Task ChooseCoverAsync(Func<Task<byte[]?>> pickImage)
    {
        if (!CanEdit) return;
        IsBusy = true;
        ErrorMessage = "";
        try
        {
            var image = await pickImage();
            if (image == null) return; // Cancelling the picker keeps the previous cover.
            if (image.Length > MaxCoverBytes)
                throw new InvalidDataException();
            string mime;
            if (image.AsSpan().StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }))
                mime = "image/png";
            else if (image.Length >= 3 && image[0] == 255 && image[1] == 216 && image[2] == 255)
                mime = "image/jpeg";
            else
                throw new InvalidDataException();
            CoverData = image;
            coverMimeType = mime;
            coverChanged = true;
        }
        catch (OperationCanceledException) { }
        catch (Exception)
        {
            ErrorMessage = "Не удалось выбрать обложку. Используйте PNG или JPEG размером до 10 МБ.";
        }
        finally { IsBusy = false; }
    }

    public async Task<bool> SaveAsync()
    {
        if (!CanEdit || original == null) return false;
        ErrorMessage = "";
        LastSaveDeferred = false;
        if (!TryReadNumber(Year, 1, 9999, out var parsedYear)
            || !TryReadNumber(TrackNumber, 1, int.MaxValue, out var parsedTrackNumber))
        {
            ErrorMessage = "Год должен быть от 1 до 9999, номер трека — положительным целым числом. Поля можно оставить пустыми.";
            return false;
        }

        var tags = original with
        {
            Title = Title.Trim(),
            Artist = Artist.Trim(),
            Album = Album.Trim(),
            AlbumArtists = AlbumArtists.Trim(),
            Genre = Genre.Trim(),
            Year = parsedYear,
            TrackNumber = parsedTrackNumber
        };

        if (player.IsFileLocked(original.FilePath))
        {
            player.QueueTagWrite(tags, coverChanged ? CoverData : null, coverMimeType);
            original = tags;
            coverChanged = false;
            LastSaveDeferred = true;
            return true;
        }

        IsBusy = true;
        var tagsWritten = false;
        try
        {
            await tagService.WriteAsync(original.FilePath, tags);
            tagsWritten = true;
            if (coverChanged && CoverData != null)
                await tagService.WriteCoverAsync(original.FilePath, CoverData, coverMimeType);
            original = tags;
            coverChanged = false;
            return true;
        }
        catch (Exception)
        {
            // ITagService has separate writes and provides no transaction/rollback API.
            ErrorMessage = tagsWritten
                ? "Теги сохранены, но обложку записать не удалось. Повторите сохранение. Отмена не откатит уже записанные теги."
                : "Не удалось сохранить теги. Проверьте доступ к файлу и повторите попытку.";
            return false;
        }
        finally { IsBusy = false; }
    }

    private static bool TryReadNumber(string text, int min, int max, out int? value)
    {
        value = null;
        if (string.IsNullOrWhiteSpace(text)) return true;
        if (!int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            || number < min || number > max) return false;
        value = number;
        return true;
    }
}

using CommunityToolkit.Mvvm.ComponentModel;
using Sonara.Core;

namespace Sonara.App
{
    // НОВОЕ: модель одного альбома
    public partial class AlbumViewModel : ObservableObject
    {
        public AlbumViewModel(string title, string artist, IEnumerable<TrackInfo> tracks)
        {
            Title = title;
            Artist = artist;

            // Порядок треков: сначала с номером (по возрастанию), потом по названию; треки без номера в конце
            Tracks = tracks
                .OrderBy(t => t.TrackNumber is null)   // false (есть номер) идёт раньше true (нет номера)
                .ThenBy(t => t.TrackNumber)
                .ThenBy(t => t.Title, NaturalStringComparer.Instance)
                .ToList();

            Year = Tracks.Select(t => t.Year).FirstOrDefault(y => y is not null); // год первого трека, у которого он указан
            TrackCount = Tracks.Count;                                           // число треков
            TotalDuration = TimeSpan.FromTicks(Tracks.Sum(t => t.Duration.Ticks)); // суммарная длительность
        }

        public string Title { get; }                 // название альбома
        public string Artist { get; }                // исполнитель
        public int? Year { get; }                    // год
        public int TrackCount { get; }               // число треков
        public TimeSpan TotalDuration { get; }       // общая длительность
        public IReadOnlyList<TrackInfo> Tracks { get; } // список треков в нужном порядке

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CoverSource))] // при смене пути обновить и CoverSource
        private string? coverPath;                   // путь к обложке (null, пока не загрузилась или если её нет)

        // Источник картинки для <Image>
        public ImageSource? CoverSource => CoverPath is null ? null : ImageSource.FromFile(CoverPath);

        // Загружает обложку альбома (CoverSize.Medium = 100px) по первому треку
        public async Task LoadCoverAsync(ICoverService coverService)
        {
            if (Tracks.Count == 0) return;
            try
            {
                CoverPath = await coverService.GetCoverPathAsync(Tracks[0], CoverSize.Medium, CancellationToken.None);
            }
            catch (Exception)
            {
                CoverPath = null; // ошибка загрузки обложки не должна ронять приложение
            }
        }
    }
}
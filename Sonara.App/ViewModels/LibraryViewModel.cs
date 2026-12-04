using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sonara.App.ViewModels;
using Sonara.Core;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Sonara.App
{
    public partial class LibraryViewModel(
        ILibraryRepository repository,
        ICoverService coverService,
        PlayerViewModel player) : ObservableObject
    {
        public ObservableCollection<TrackInfo> Tracks { get; } = new();

        public ObservableCollection<AlbumViewModel> Albums { get; } = new();

        public IReadOnlyList<string> SortOptions { get; } =
            new[] { "По названию", "По исполнителю", "По альбому" };

        private List<TrackInfo> _currentTracks = new();

        [ObservableProperty]
        private string searchText = "";

        [ObservableProperty]
        private int selectedSortIndex;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsTrackView))]
        private bool isAlbumView;

        public bool IsTrackView => !IsAlbumView;

        partial void OnSelectedSortIndexChanged(int value) => ApplySort();

        [RelayCommand]
        public async Task LoadAsync()
        {
            var tracks = await repository.GetAllTracksAsync();
            ShowTracks(tracks);
        }

        [RelayCommand]
        private async Task SearchAsync()
        {
            var tracks = string.IsNullOrWhiteSpace(SearchText)
                ? await repository.GetAllTracksAsync()
                : await repository.SearchAsync(SearchText);
            ShowTracks(tracks);
        }

        [RelayCommand]
        private async Task PlayTrackAsync(TrackInfo? track)
        {
            if (track is null)
                return;
            await player.PlayFileAsync(track.FilePath);
        }

        [RelayCommand]
        private async Task OpenAlbumAsync(AlbumViewModel album)
        {
            await Shell.Current.GoToAsync(nameof(AlbumPage), new Dictionary<string, object>
            {
                ["Album"] = album
            });
        }

        private void ShowTracks(IEnumerable<TrackInfo> tracks)
        {
            _currentTracks = tracks.ToList();
            ApplySort();
            ApplyAlbums();
        }

        private void ApplySort()
        {
            var comparer = NaturalStringComparer.Instance;

            IEnumerable<TrackInfo> sorted = SelectedSortIndex switch
            {
                1 => _currentTracks.OrderBy(t => t.Artist, comparer).ThenBy(t => t.Title, comparer),
                2 => _currentTracks.OrderBy(t => t.Album, comparer).ThenBy(t => t.Title, comparer),
                _ => _currentTracks.OrderBy(t => t.Title, comparer),
            };

            Tracks.Clear();
            foreach (var t in sorted)
                Tracks.Add(t);
        }

        private void ApplyAlbums()
        {
            var albums = GroupByAlbums(_currentTracks);

            Albums.Clear();
            foreach (var album in albums)
            {
                Albums.Add(album);
                _ = album.LoadCoverAsync(coverService);
            }
        }

        // ИЗМЕНЕНО: альбом определяется только строковым тегом Album трека.
        // Все треки с одинаковым Album попадают в один альбом, кто бы ни был их исполнителем.
        // Метод можно вызвать для любого набора треков, в том числе для результатов поиска.
        private static List<AlbumViewModel> GroupByAlbums(IEnumerable<TrackInfo> tracks)
        {
            return tracks
                .GroupBy(t => t.Album)                       // ИЗМЕНЕНО: ключ группировки только Album
                .Select(g => new AlbumViewModel(
                    g.Key,                                   // название альбома
                                                             // ИЗМЕНЕНО: исполнитель альбома = первое непустое AlbumArtists среди его треков,
                                                             // а если таких нет, то Artist первого трека
                    g.Select(t => t.AlbumArtists).FirstOrDefault(a => !string.IsNullOrWhiteSpace(a))
                        ?? g.First().Artist,
                    g))
                .OrderBy(a => a.Artist, NaturalStringComparer.Instance)   // сначала по исполнителю
                .ThenBy(a => a.Title, NaturalStringComparer.Instance)     // затем по названию
                .ToList();
        }
    }
}

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sonara.Core;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Sonara.App.ViewModels
{
    public partial class PlayerViewModel : ObservableObject
    {
        private readonly IAudioPlayer audioPlayer;
        private readonly ITagService tagService;
        private readonly ICoverService coverService;
        private CancellationTokenSource? coverCts;
        private IDispatcherTimer? positionTimer;
        private bool isSeeking;
        private bool updatingFromPlayer;

        public PlayerViewModel(IAudioPlayer audioPlayer, ITagService tagService, ICoverService coverService)
        {
            this.audioPlayer = audioPlayer;
            this.tagService = tagService;
            this.coverService = coverService;
            audioPlayer.StateChanged += OnPlayerStateChanged;

            UpdateStateText();
        }

        [ObservableProperty]
        private string stateText = "Остановлено";

        [ObservableProperty]
        private string playPauseText = "▶";

        [ObservableProperty]
        private double volume;

        [ObservableProperty]
        private string volumeText = "100%";

        [ObservableProperty]
        private double positionSeconds;

        [ObservableProperty]
        private double durationSeconds;

        [ObservableProperty]
        private string timeText = "0:00 / 0:00";

        [ObservableProperty]
        private bool canSeek;

        [ObservableProperty]
        private double sliderMaximum = 1;

        [ObservableProperty]
        private string trackTitle = "Ничего не играет";

        [ObservableProperty]
        private string trackArtist = string.Empty;

        [ObservableProperty]
        private string trackAlbum = string.Empty;

        [ObservableProperty]
        private string? trackTooltip;

        [ObservableProperty]
        private ImageSource? coverImage;

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(EditTagsCommand))]
        private bool hasTrack;

        private TrackInfo? currentTrackInfo;

        public sealed record PendingTagEdit(TrackInfo Tags, byte[]? Cover, string CoverMimeType);

        private readonly Dictionary<string, PendingTagEdit> pendingTagEdits = new(StringComparer.OrdinalIgnoreCase);
        private bool applyingPendingEdits;

        private string? tagsLoadedForPath;

        public string? CurrentPath { get; private set; }
        private bool playQueued;

        public void QueueLaunchFile(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                return;

            CurrentPath = Path.GetFullPath(path);
            playQueued = true;
        }

        public async Task PlayQueuedAsync()
        {
            if (!playQueued)
                return;

            playQueued = false;
            await PlayCurrentAsync();


        }

        public async Task PlayFileAsync(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                return;

            CurrentPath = Path.GetFullPath(path);
            playQueued = false;
            await PlayCurrentAsync();
        }

        [RelayCommand]
        private async Task TogglePlayPause()
        {
            switch (audioPlayer.State)
            {
                case PlayerState.Played:
                    audioPlayer.Pause();
                    break;
                case PlayerState.Paused:
                    audioPlayer.Resume();
                    break;
                default:
                    await PlayCurrentAsync();
                    break;
            }
        }

        private async Task PlayCurrentAsync()
        {
            if (string.IsNullOrWhiteSpace(CurrentPath))
                return;

            var path = CurrentPath;

            try
            {
                if (tagsLoadedForPath != path)
                    await LoadTagsAsync(path);


                if (path != CurrentPath)
                    return;

                await audioPlayer.PlayAsync(path);

                _ = ApplyPendingTagEditsAsync();
            }
            catch (Exception)
            {

            }
        }

        private async Task LoadTagsAsync(string path)
        {
            TrackInfo? info = null;
            try
            {
                info = await tagService.ReadAsync(path);
            }
            catch (Exception)
            {
                // не прочитались теги:  имя файла
            }

            if (path != CurrentPath)
                return;

            tagsLoadedForPath = path;
            ApplyTrack(info, path);

            _ = LoadCoverAsync(info, path);
        }
        public void ApplyTrack(TrackInfo? info, string fallbackPath)
        {
            TrackTitle = !string.IsNullOrWhiteSpace(info?.Title)
                ? info.Title
                : Path.GetFileNameWithoutExtension(fallbackPath);

            if (!string.IsNullOrWhiteSpace(info?.Artist))
                TrackArtist = info.Artist;
            else if (!string.IsNullOrWhiteSpace(info?.AlbumArtists))
                TrackArtist = info.AlbumArtists;
            else
                TrackArtist = "Неизвестный исполнитель";

            TrackAlbum = !string.IsNullOrWhiteSpace(info?.Album)
                ? info.Album
                : "Неизвестный альбом";

            TrackTooltip = $"{TrackTitle}{Environment.NewLine}{TrackArtist} | {TrackAlbum}";

            currentTrackInfo = info ?? CreateBlankTrack(fallbackPath);
            HasTrack = true;
        }

        private static TrackInfo CreateBlankTrack(string path) => new(
            path, string.Empty, string.Empty, string.Empty,
            null, string.Empty, null, string.Empty, TimeSpan.Zero, string.Empty);

        private bool CanEditTags() => HasTrack;

        [RelayCommand(CanExecute = nameof(CanEditTags))]
        private async Task EditTags()
        {
            if (currentTrackInfo is null)
                return;

            try
            {
                await Shell.Current.GoToAsync(nameof(TagEditorPage), new Dictionary<string, object>
                {
                    ["Track"] = currentTrackInfo
                });
            }
            catch (Exception)
            {
            }
        }

        /// <summary>
        /// Файл сейчас открыт плеером (играет или на паузе), писать в него теги нельзя.
        /// </summary>
        public bool IsFileLocked(string path)
            => audioPlayer.State != PlayerState.Stopped
               && CurrentPath is not null
               && string.Equals(CurrentPath, Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase);

        public PendingTagEdit? GetPendingTagEdit(string path)
            => pendingTagEdits.TryGetValue(Path.GetFullPath(path), out var edit) ? edit : null;

        /// <summary>
        /// Запоминает правки тегов, чтобы записать их в файл, когда плеер его отпустит.
        /// </summary>
        public void QueueTagWrite(TrackInfo tags, byte[]? cover, string coverMimeType)
        {
            var path = Path.GetFullPath(tags.FilePath);

            if (cover is null && pendingTagEdits.TryGetValue(path, out var previous))
            {
                cover = previous.Cover;
                coverMimeType = previous.CoverMimeType;
            }

            pendingTagEdits[path] = new PendingTagEdit(tags with { FilePath = path }, cover, coverMimeType);

            if (string.Equals(path, CurrentPath, StringComparison.OrdinalIgnoreCase))
            {
                ApplyTrack(tags, path);

                if (cover is { Length: > 0 })
                {
                    var bytes = cover;
                    CoverImage = ImageSource.FromStream(() => new MemoryStream(bytes));
                }
            }
        }

        /// <summary>
        /// Вызывается при закрытии окна: отпускает файл и дописывает отложенные теги,
        /// чтобы правки не терялись, если программу закрыли до остановки трека.
        /// </summary>
        public void FlushPendingTagEditsOnExit()
        {
            if (pendingTagEdits.Count == 0)
                return;

            StopPositionTimer();
            audioPlayer.StateChanged -= OnPlayerStateChanged;

            try { audioPlayer.Stop(); } catch (Exception) { }
            try { audioPlayer.Dispose(); } catch (Exception) { }

            foreach (var (path, edit) in pendingTagEdits.ToList())
            {
                try
                {
                    tagService.WriteAsync(path, edit.Tags).GetAwaiter().GetResult();
                    if (edit.Cover is { Length: > 0 })
                        tagService.WriteCoverAsync(path, edit.Cover, edit.CoverMimeType).GetAwaiter().GetResult();

                    pendingTagEdits.Remove(path);
                }
                catch (Exception)
                {
                }
            }
        }

        private async Task ApplyPendingTagEditsAsync()
        {
            if (applyingPendingEdits || pendingTagEdits.Count == 0)
                return;

            applyingPendingEdits = true;
            try
            {
                for (var attempt = 0; attempt < 4 && pendingTagEdits.Count > 0; attempt++)
                {
                    if (attempt > 0)
                        await Task.Delay(500);

                    foreach (var (path, edit) in pendingTagEdits.ToList())
                    {
                        if (IsFileLocked(path))
                            continue;

                        try
                        {
                            await tagService.WriteAsync(path, edit.Tags);
                            if (edit.Cover is { Length: > 0 })
                                await tagService.WriteCoverAsync(path, edit.Cover, edit.CoverMimeType);

                            pendingTagEdits.Remove(path);
                        }
                        catch (Exception)
                        {
                        }
                    }

                    if (pendingTagEdits.Keys.All(IsFileLocked))
                        break;
                }
            }
            finally
            {
                applyingPendingEdits = false;
            }
        }

        private async Task LoadCoverAsync(TrackInfo? info, string path)
        {
            coverCts?.Cancel();
            var cts = coverCts = new CancellationTokenSource();
            var ct = cts.Token;

            CoverImage = null;

            try
            {
                var track = info ?? CreateBlankTrack(path);

                var coverPath = await coverService.GetCoverPathAsync(track, CoverSize.Big, ct);
                if (coverPath is null || ct.IsCancellationRequested || path != CurrentPath)
                    return;

                var bytes = await File.ReadAllBytesAsync(coverPath, ct);
                if (ct.IsCancellationRequested || path != CurrentPath)
                    return;

                CoverImage = ImageSource.FromStream(() => new MemoryStream(bytes));
            }
            catch (Exception)
            {
            }
        }

        private void OnPlayerStateChanged(object? sender, EventArgs e)
        {
            if (MainThread.IsMainThread)
                UpdateStateText();
            else
                MainThread.BeginInvokeOnMainThread(UpdateStateText);
        }

        partial void OnVolumeChanged(double value)
        {
            var normalizedVolume = Math.Clamp(value, 0d, 1d);
            audioPlayer.Volume = (float)normalizedVolume;
            VolumeText = $"{normalizedVolume:P0}";
        }

        private void UpdateStateText()
        {
            StateText = audioPlayer.State switch
            {
                PlayerState.Played => "Играет",
                PlayerState.Paused => "Пауза",
                _ => "Остановлено"
            };

            PlayPauseText = audioPlayer.State == PlayerState.Played ? "Ⅱ" : "▶";

            Volume = Math.Clamp(audioPlayer.Volume, 0f, 1f);

            if (audioPlayer.State == PlayerState.Played)
                StartPositionTimer();
            else
                StopPositionTimer();

            UpdateTrackProgress();

            if (pendingTagEdits.Count > 0)
                _ = ApplyPendingTagEditsAsync();
        }

        private void StartPositionTimer()
        {
            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher == null)
                return;

            if (positionTimer == null)
            {
                positionTimer = dispatcher.CreateTimer();
                positionTimer.Interval = TimeSpan.FromMilliseconds(100);
                positionTimer.Tick += (_, _) => UpdateTrackProgress();
            }

            if (!positionTimer.IsRunning)
                positionTimer.Start();
        }

        private void StopPositionTimer()
        {
            if (positionTimer?.IsRunning == true)
                positionTimer.Stop();
        }

        private void UpdateTrackProgress()
        {
            var duration = audioPlayer.Duration.TotalSeconds;
            if (double.IsNaN(duration) || double.IsInfinity(duration) || duration < 0)
                duration = 0;

            var position = audioPlayer.Position.TotalSeconds;
            if (double.IsNaN(position) || double.IsInfinity(position) || position < 0)
                position = 0;

            DurationSeconds = duration;
            CanSeek = duration > 0 && audioPlayer.State != PlayerState.Stopped;
            SliderMaximum = CanSeek ? Math.Max(duration, 0.001) : 1;

            if (!isSeeking)
            {
                updatingFromPlayer = true;
                PositionSeconds = duration > 0 ? Math.Min(position, duration) : 0;
                TimeText = $"{FormatTime(PositionSeconds)} / {FormatTime(DurationSeconds)}";
                updatingFromPlayer = false;
            }
        }

        private static string FormatTime(double seconds)
        {
            var time = TimeSpan.FromSeconds(Math.Max(0, seconds));
            return $"{(int)time.TotalMinutes}:{time.Seconds:00}";
        }

        public void BeginSeeking()
        {
            if (updatingFromPlayer)
                return;
            isSeeking = true;
        }

        public void CompleteSeeking(double seconds)
        {
            if (CanSeek)
                audioPlayer.Seek(TimeSpan.FromSeconds(seconds));

            updatingFromPlayer = true;
            PositionSeconds = seconds;
            TimeText = $"{FormatTime(PositionSeconds)} / {FormatTime(DurationSeconds)}";
            updatingFromPlayer = false;

            isSeeking = false;
        }
    }
}

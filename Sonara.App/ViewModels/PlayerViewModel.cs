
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
        private IDispatcherTimer? positionTimer;
        private bool isSeeking;
        private bool updatingFromPlayer;

        public PlayerViewModel(IAudioPlayer audioPlayer)
        {
            this.audioPlayer = audioPlayer;
            audioPlayer.StateChanged += OnPlayerStateChanged;

            UpdateStateText();
        }

        [ObservableProperty]
        private string stateText = "Остановлено";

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
        private async Task Play()
        {
            if (audioPlayer.State == PlayerState.Paused)
            {
                audioPlayer.Resume();
                return;
            }

            await PlayCurrentAsync();
        }

        private async Task PlayCurrentAsync()
        {
            if (string.IsNullOrWhiteSpace(CurrentPath))
                return;

            try
            {
                await audioPlayer.PlayAsync(CurrentPath);
            }
            catch (Exception)
            {
                // битый путь/файл не должен ронять приложение
            }
        }

        [RelayCommand]
        private void Pause()
        {
            audioPlayer.Pause();
        }

        [RelayCommand]
        private void Stop()
        {
            audioPlayer.Stop();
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

            Volume = Math.Clamp(audioPlayer.Volume, 0f, 1f);

            if (audioPlayer.State == PlayerState.Played)
                StartPositionTimer();
            else
                StopPositionTimer();

            UpdateTrackProgress();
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

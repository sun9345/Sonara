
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
        private Timer? positionTimer;
        private bool isSeeking;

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

        [RelayCommand]
        private async Task Play()
        {
            if (audioPlayer.State == PlayerState.Paused)
            {
                audioPlayer.Resume();
                return;
            }

            if (audioPlayer.State == PlayerState.Stopped)
            {
                await audioPlayer.PlayAsync("test");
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
            if (positionTimer == null)
            {
                positionTimer = new Timer(
                    _ => MainThread.BeginInvokeOnMainThread(UpdateTrackProgress),
                    null,
                    0,
                    250);
            }
            else
            {
                positionTimer.Change(0, 250);
            }
        }

        private void StopPositionTimer()
        {
            positionTimer?.Change(Timeout.Infinite, Timeout.Infinite);
        }

        private void UpdateTrackProgress()
        {
            DurationSeconds = audioPlayer.Duration.TotalSeconds;
            CanSeek = DurationSeconds > 0 && audioPlayer.State != PlayerState.Stopped;
            SliderMaximum = CanSeek ? DurationSeconds : 1;

            if (!isSeeking)
            {
                PositionSeconds = audioPlayer.Position.TotalSeconds;
                TimeText = $"{FormatTime(PositionSeconds)} / {FormatTime(DurationSeconds)}";
            }
        }

        private static string FormatTime(double seconds)
        {
            var time = TimeSpan.FromSeconds(Math.Max(0, seconds));
            return $"{(int)time.TotalMinutes}:{time.Seconds:00}";
        }

        public void BeginSeeking()
        {
            isSeeking = true;
        }

        public void CompleteSeeking(double seconds)
        {
            if (CanSeek)
                audioPlayer.Seek(TimeSpan.FromSeconds(seconds));

            isSeeking = false;
            UpdateTrackProgress();
        }
    }
}

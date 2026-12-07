using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Sonara.Core;
using NAudio.Wave;
using NAudio.MediaFoundation;

namespace Sonara.Audio
{
    public class NAudioPlayer : IAudioPlayer
    {
        private AudioFileReader? _audioFile;
        private WaveOut? _outputDevice;
        private PlayerState _state = PlayerState.Stopped;
        private float _volume = 1.0f;
        private bool _stopRequested;
        private bool _disposed;
        private TimeSpan _positionOrigin;
        private long _deviceBytesAtOrigin;
        private TimeSpan _duration;

        static NAudioPlayer()
        {
            try
            {
                MediaFoundationApi.Startup();
            }
            catch
            {
                // без MF часть форматов не откроется, но приложение не должно падать на старте
            }
        }

        public PlayerState State => _state;

        public TimeSpan Position
        {
            get
            {
                if (_audioFile == null)
                    return TimeSpan.Zero;

                if (_outputDevice == null || _state == PlayerState.Stopped)
                    return _audioFile.CurrentTime;

                var bytesPerSecond = _audioFile.WaveFormat.AverageBytesPerSecond;
                if (bytesPerSecond <= 0)
                    return _audioFile.CurrentTime;

                try
                {
                    var played = (_outputDevice.GetPosition() - _deviceBytesAtOrigin)
                        / (double)bytesPerSecond;
                    var seconds = _positionOrigin.TotalSeconds + Math.Max(0, played);
                    return TimeSpan.FromSeconds(Math.Clamp(seconds, 0, _audioFile.TotalTime.TotalSeconds));
                }
                catch
                {
                    return _audioFile.CurrentTime;
                }
            }
        }
        public TimeSpan Duration => _audioFile?.TotalTime ?? _duration;

        public float Volume
        {
            get => _volume;
            set
            {
                _volume = Math.Clamp(value, 0.0f, 1.0f);
                if (_audioFile != null)
                {
                    _audioFile.Volume = _volume;
                }
            }
        }

        public event EventHandler? StateChanged;
        public event EventHandler? TrackEnded;

        public void Dispose()
        {
            if (_disposed)
                return;

            _stopRequested = true;

            if (_outputDevice != null)
            {
                _outputDevice.PlaybackStopped -= OnPlaybackStopped;
                _outputDevice?.Stop();
                _outputDevice?.Dispose();
                _outputDevice = null;
            }

            _disposed = true;
            _audioFile?.Dispose();
            _audioFile = null;
            _state = PlayerState.Stopped;
        }

        public void Pause()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(NAudioPlayer));

            if (_outputDevice == null || _state != PlayerState.Played)
                return;
            _outputDevice.Pause();
            _state = PlayerState.Paused;
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        private void OnPlaybackStopped(object? sender, StoppedEventArgs e)
        {
            if (sender != _outputDevice)
                return;
            if (_disposed)
                return;

            var stopRequested = _stopRequested;
            _stopRequested = false;

            ReleaseCurrentFile();

            _state = PlayerState.Stopped;
            StateChanged?.Invoke(this, EventArgs.Empty);

            if (stopRequested)
                return;

            if (e.Exception == null)
                TrackEnded?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Останавливает вывод и закрывает устройство и файл. После вызова файл свободен для записи.
        /// </summary>
        private void ReleaseCurrentFile()
        {
            var device = _outputDevice;
            var file = _audioFile;
            _outputDevice = null;
            _audioFile = null;

            if (device != null)
            {
                device.PlaybackStopped -= OnPlaybackStopped;
                try { device.Stop(); } catch { }
                device.Dispose();
            }

            file?.Dispose();
        }

        public Task PlayAsync(string path)
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(NAudioPlayer));

            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentNullException("Путь к аудиофайлу не может быть пустым.", nameof(path));

            AudioFileReader? newAudioFile = null;
            WaveOut? newOutputDevice = null;

            try
            {
                newAudioFile = new AudioFileReader(path);
                newAudioFile.Volume = _volume;
                newOutputDevice = new WaveOut();
                newOutputDevice.Init(newAudioFile);
            }
            catch
            {
                newOutputDevice?.Dispose();
                newAudioFile?.Dispose();
                throw;
            }

            if (_outputDevice != null)
            {
                _outputDevice.PlaybackStopped -= OnPlaybackStopped;
                _outputDevice.Stop();
                _outputDevice.Dispose();
                _outputDevice = null;
            }
            _audioFile?.Dispose();
            _audioFile = null;
            _audioFile = newAudioFile;
            _outputDevice = newOutputDevice;
            _duration = newAudioFile.TotalTime;
            _stopRequested = false;
            _positionOrigin = TimeSpan.Zero;
            _deviceBytesAtOrigin = 0;
            newOutputDevice.PlaybackStopped += OnPlaybackStopped;

            try
            {
                newOutputDevice.Play();
            }
            catch
            {
                newOutputDevice.PlaybackStopped -= OnPlaybackStopped;
                newOutputDevice.Dispose();
                newAudioFile.Dispose();

                _outputDevice = null;
                _audioFile = null;
                _state = PlayerState.Stopped;
                StateChanged?.Invoke(this, EventArgs.Empty);
                throw;
            }

            _positionOrigin = TimeSpan.Zero;
            _deviceBytesAtOrigin = SafeDeviceBytes();
            _state = PlayerState.Played;
            StateChanged?.Invoke(this, EventArgs.Empty);
            return Task.CompletedTask;
        }

        private long SafeDeviceBytes()
        {
            try
            {
                return _outputDevice?.GetPosition() ?? 0;
            }
            catch
            {
                return 0;
            }
        }

        public void Resume()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(NAudioPlayer));

            if (_outputDevice == null || _state != PlayerState.Paused)
                return;

            _outputDevice.Play();
            _state = PlayerState.Played;
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        public void Seek(TimeSpan position)
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(NAudioPlayer));

            if (_audioFile == null)
                return;

            if (position < TimeSpan.Zero)
                position = TimeSpan.Zero;

            if (position > _audioFile.TotalTime)
                position = _audioFile.TotalTime;
            _audioFile.CurrentTime = position;
            _positionOrigin = position;
            _deviceBytesAtOrigin = SafeDeviceBytes();
        }

        public void Stop()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(NAudioPlayer));

            if (_outputDevice == null)
                return;

            _stopRequested = false;
            ReleaseCurrentFile();

            _positionOrigin = TimeSpan.Zero;
            _deviceBytesAtOrigin = 0;
            _state = PlayerState.Stopped;
            StateChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}

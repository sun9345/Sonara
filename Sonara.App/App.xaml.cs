using Sonara.App.ViewModels;

namespace Sonara.App
{
    public partial class App : Application
    {
        private readonly PlayerViewModel _player;

        public App(PlayerViewModel player)
        {
            InitializeComponent();
            _player = player;
        }

        protected override Window CreateWindow(IActivationState? activationState)
        {
            var path = GetOpenedFilePath();
            if (path is not null)
                _player.QueueLaunchFile(path);

            var window = new Window(new AppShell())
            {
                MinimumWidth = 1200,
                MinimumHeight = 600
            };

            window.Destroying += (_, _) => _player.FlushPendingTagEditsOnExit();

#if WINDOWS
            AttachFileDrop(window);
#endif

            return window;
        }

        private static readonly string[] SupportedExtensions = { ".mp3", ".flac", ".wav", ".m4a" };

        private static bool IsSupportedAudioFile(string? path)
            => !string.IsNullOrEmpty(path)
               && SupportedExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

#if WINDOWS
        private bool _dropAttached;

        private void AttachFileDrop(Window window)
        {
            window.Activated += (_, _) =>
            {
                if (_dropAttached)
                    return;

                if (window.Handler?.PlatformView is not Microsoft.UI.Xaml.Window nativeWindow
                    || nativeWindow.Content is not Microsoft.UI.Xaml.UIElement root)
                    return;

                _dropAttached = true;
                root.AllowDrop = true;
                root.DragOver += OnNativeDragOver;
                root.Drop += OnNativeDrop;
            };
        }

        private static void OnNativeDragOver(object sender, Microsoft.UI.Xaml.DragEventArgs e)
        {
            if (e.DataView.Contains(global::Windows.ApplicationModel.DataTransfer.StandardDataFormats.StorageItems))
            {
                e.AcceptedOperation = global::Windows.ApplicationModel.DataTransfer.DataPackageOperation.Copy;
                e.DragUIOverride.Caption = "Воспроизвести";
            }
        }

        private async void OnNativeDrop(object sender, Microsoft.UI.Xaml.DragEventArgs e)
        {
            if (!e.DataView.Contains(global::Windows.ApplicationModel.DataTransfer.StandardDataFormats.StorageItems))
                return;

            var deferral = e.GetDeferral();
            try
            {
                var items = await e.DataView.GetStorageItemsAsync();

                var path = items
                    .OfType<global::Windows.Storage.StorageFile>()
                    .Select(f => f.Path)
                    .FirstOrDefault(IsSupportedAudioFile);

                if (path is not null)
                    await _player.PlayFileAsync(path);
            }
            catch (Exception)
            {
            }
            finally
            {
                deferral.Complete();
            }
        }
#endif

        private static string? GetOpenedFilePath()
        {
            var args = Environment.GetCommandLineArgs();
            for (var i = 1; i < args.Length; i++)
            {
                var arg = args[i].Trim('"');
                if (arg.StartsWith('-'))
                    continue;
                if (File.Exists(arg))
                    return Path.GetFullPath(arg);
            }

            return null;
        }
    }
}
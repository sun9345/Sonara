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

            return new Window(new AppShell())
            {
                MinimumWidth = 1000,
                MinimumHeight = 500
            };
        }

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
namespace Sonara.App
{
    public partial class AppShell : Shell
    {
        public AppShell()
        {
            InitializeComponent();
            Routing.RegisterRoute(nameof(TagEditorPage), typeof(TagEditorPage));
            Routing.RegisterRoute(nameof(AlbumPage), typeof(AlbumPage));

            Navigated += (_, _) => UpdateNavButtons();
            UpdateNavButtons();
        }

        private async void OnLibraryNavClicked(object? sender, EventArgs e)
            => await GoToSectionAsync("//LibraryPage");

        private async void OnSettingsNavClicked(object? sender, EventArgs e)
            => await GoToSectionAsync("//SettingsPage");

        private static async Task GoToSectionAsync(string route)
        {
            try
            {
                await Current!.GoToAsync(route);
            }
            catch (Exception)
            {
            }
        }

        private void UpdateNavButtons()
        {
            var location = CurrentState?.Location?.OriginalString ?? string.Empty;
            var settingsActive = location.Contains("SettingsPage", StringComparison.OrdinalIgnoreCase);

            LibraryNavButton.Style = (Style)Resources[settingsActive ? "NavButton" : "NavButtonActive"];
            SettingsNavButton.Style = (Style)Resources[settingsActive ? "NavButtonActive" : "NavButton"];
        }
    }
}

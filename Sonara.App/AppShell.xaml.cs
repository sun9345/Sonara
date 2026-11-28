namespace Sonara.App
{
    public partial class AppShell : Shell
    {
        public AppShell()
        {
            InitializeComponent();

            // НОВОЕ: регистрируем маршрут, чтобы LibraryViewModel мог открыть AlbumPage по имени
            Routing.RegisterRoute(nameof(AlbumPage), typeof(AlbumPage));
        }
    }
}
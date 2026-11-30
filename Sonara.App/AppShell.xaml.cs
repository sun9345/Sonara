namespace Sonara.App
{
    public partial class AppShell : Shell
    {
        public AppShell()
        {
            InitializeComponent();
            Routing.RegisterRoute(nameof(TagEditorPage), typeof(TagEditorPage));
            Routing.RegisterRoute(nameof(AlbumPage), typeof(AlbumPage));
        }
    }
}
namespace Sonara.App
{
    // Shell кладёт переданный альбом в свойство Album (имя "Album" совпадает с ключом в OpenAlbumAsync)
    [QueryProperty(nameof(Album), "Album")]
    public partial class AlbumPage : ContentPage
    {
        public AlbumPage()
        {
            InitializeComponent();
        }

        // Альбом становится контекстом привязки страницы
        public AlbumViewModel? Album
        {
            get => BindingContext as AlbumViewModel;
            set => BindingContext = value;
        }
    }
}
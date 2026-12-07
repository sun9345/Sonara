
using Sonara.App.ViewModels;
using Sonara.App.Views;

namespace Sonara.App
{
    public partial class LibraryPage : ContentPage
    {
        private readonly LibraryViewModel _viewModel;
        private readonly PlayerViewModel _playerViewModel;

        public LibraryPage(
            LibraryViewModel viewModel,
            PlayerViewModel playerViewModel)
        {
            InitializeComponent();

            BindingContext = _viewModel = viewModel;
            PlayerPanel.BindingContext = _playerViewModel = playerViewModel;
        }

        protected override async void OnAppearing()
        {
            base.OnAppearing();
            await _viewModel.LoadAsync();
            await _playerViewModel.PlayQueuedAsync();
        }
    }
}

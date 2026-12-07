using Sonara.Core;

namespace Sonara.App;

public partial class TagEditorPage : ContentPage, IQueryAttributable
{
    private readonly TagEditorViewModel viewModel;
    private TrackInfo? track;
    private bool loadAttempted;
    private bool closing;

    public TagEditorPage(TagEditorViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = this.viewModel = viewModel;
        viewModel.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName != nameof(TagEditorViewModel.CoverData)) return;
            var bytes = viewModel.CoverData;
            CoverImage.Source = bytes == null ? null : ImageSource.FromStream(() => new MemoryStream(bytes));
            NoCoverLabel.IsVisible = bytes == null;
        };
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        track = query.TryGetValue("Track", out var value) ? value as TrackInfo : null;
        loadAttempted = false;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (loadAttempted) return;
        loadAttempted = true;
        await viewModel.LoadAsync(track);
    }

    private async void OnReloadClicked(object? sender, EventArgs e) => await viewModel.LoadAsync(track);

    private async void OnChooseCoverClicked(object? sender, EventArgs e)
    {
        await viewModel.ChooseCoverAsync(async () =>
        {
            var file = await FilePicker.Default.PickAsync(new PickOptions
            {
                PickerTitle = "Выберите обложку PNG или JPEG",
                FileTypes = FilePickerFileType.Images
            });
            if (file == null) return null;
            using var input = await file.OpenReadAsync();
            using var output = new MemoryStream();
            var buffer = new byte[8192];
            int count;
            while ((count = await input.ReadAsync(buffer)) > 0)
            {
                if (output.Length + count > TagEditorViewModel.MaxCoverBytes)
                    throw new InvalidDataException();
                await output.WriteAsync(buffer.AsMemory(0, count));
            }
            return output.ToArray();
        });
    }

    private async void OnSaveClicked(object? sender, EventArgs e)
    {
        if (closing) return;
        if (!await viewModel.SaveAsync()) return;

        var deferred = viewModel.LastSaveDeferred;
        await CloseAsync();

        if (deferred)
        {
            await Shell.Current.DisplayAlert(
                "Теги сохранены",
                "Этот трек сейчас открыт в плеере, поэтому изменения будут записаны в файл после остановки трека " +
                "(когда он доиграет или будет включён другой). В панели плеера они уже видны.",
                "OK");
        }
    }

    private async void OnCancelClicked(object? sender, EventArgs e)
    {
        if (viewModel.CanClose) await CloseAsync();
    }

    protected override bool OnBackButtonPressed() => viewModel.IsBusy || closing || base.OnBackButtonPressed();

    private async Task CloseAsync()
    {
        if (closing) return;
        closing = true;
        IsEnabled = false;
        try { await Shell.Current.GoToAsync(".."); }
        catch (Exception)
        {
            viewModel.ErrorMessage = "Не удалось закрыть редактор. Попробуйте ещё раз.";
        }
        finally { closing = false; IsEnabled = true; }
    }
}


using Sonara.App.ViewModels;

namespace Sonara.App.Views;

public partial class PlayerPanel : ContentView
{
    public PlayerPanel()
    {
        InitializeComponent();
    }

    private void OnSeekSliderDragStarted(object? sender, EventArgs e)
    {
        if (BindingContext is PlayerViewModel vm)
            vm.BeginSeeking();
    }

    private void OnSeekSliderDragCompleted(object? sender, EventArgs e)
    {
        if (BindingContext is PlayerViewModel vm && sender is Slider slider)
            vm.CompleteSeeking(slider.Value);
    }

    private void OnVolumeSliderValueChanged(object? sender, ValueChangedEventArgs e)
    {
        if (BindingContext is PlayerViewModel vm)
            vm.Volume = e.NewValue;
    }
}

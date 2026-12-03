using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using Kelvin.App.ViewModels;

namespace Kelvin.App.Pages;

public partial class LightingPage : Page
{
    private readonly LightingViewModel _viewModel;
    private bool _dragging;

    public LightingPage()
    {
        var host = ((App)Application.Current).Host;
        _viewModel = new LightingViewModel(host, Dispatcher);
        DataContext = _viewModel;
        InitializeComponent();

        BrightnessSlider.AddHandler(Thumb.DragStartedEvent, new DragStartedEventHandler((_, _) => _dragging = true));
        BrightnessSlider.AddHandler(Thumb.DragCompletedEvent, new DragCompletedEventHandler((_, _) =>
        {
            _dragging = false;
            _viewModel.CommitBrightness();
        }));
        BrightnessSlider.ValueChanged += (_, _) =>
        {
            // Dragging commits on release; keyboard and track clicks commit right away.
            if (!_dragging && BrightnessSlider.IsLoaded && BrightnessSlider.IsFocused) _viewModel.CommitBrightness();
        };
        BrightnessSlider.PreviewMouseLeftButtonUp += (_, _) =>
        {
            if (!_dragging) Dispatcher.BeginInvoke(_viewModel.CommitBrightness);
        };

        Loaded += (_, _) => _viewModel.Attach();
        Unloaded += (_, _) => _viewModel.Detach();
    }

    private void HexBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || sender is not TextBox box) return;
        BindingOperations.GetBindingExpression(box, TextBox.TextProperty)?.UpdateSource();
        Keyboard.ClearFocus();
        e.Handled = true;
    }
}

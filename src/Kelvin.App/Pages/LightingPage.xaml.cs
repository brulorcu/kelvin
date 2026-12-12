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

    /// <summary>Enter commits a degree or hex box (they otherwise commit on focus loss).</summary>
    private void HexBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || sender is not TextBox box) return;
        BindingOperations.GetBindingExpression(box, TextBox.TextProperty)?.UpdateSource();
        box.SelectAll();
        e.Handled = true;
    }

    /// <summary>Degree boxes take digits only; anything else is never typed in.</summary>
    private void Degree_PreviewTextInput(object sender, TextCompositionEventArgs e) =>
        e.Handled = !e.Text.All(char.IsAsciiDigit);

    /// <summary>The picker opens with the hex box focused, so the keyboard can type a code or Tab to the swatches.</summary>
    private void Picker_Opened(object? sender, EventArgs e)
    {
        if (sender is not Popup { Child: Border { Child: Panel panel } }) return;
        if (panel.Children.OfType<TextBox>().FirstOrDefault() is { } hex)
        {
            hex.Focus();
            hex.SelectAll();
        }
    }

    /// <summary>Escape closes the picker and returns focus to its colour square.</summary>
    private void Picker_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || sender is not FrameworkElement { Parent: Popup popup }) return;
        popup.SetCurrentValue(Popup.IsOpenProperty, false);
        (popup.PlacementTarget as UIElement)?.Focus();
        e.Handled = true;
    }
}

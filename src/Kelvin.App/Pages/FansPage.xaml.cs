using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using Kelvin.App.ViewModels;

namespace Kelvin.App.Pages;

public partial class FansPage : Page
{
    private readonly FansViewModel _viewModel;

    public FansPage()
    {
        var host = ((App)Application.Current).Host;
        _viewModel = new FansViewModel(host, Dispatcher);
        DataContext = _viewModel;
        InitializeComponent();
        Editor.CurveCommitted += _viewModel.OnCurveCommitted;
        Loaded += (_, _) => _viewModel.Attach();
        Unloaded += (_, _) => _viewModel.Detach();
    }

    private void NameBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || sender is not TextBox box) return;
        BindingOperations.GetBindingExpression(box, TextBox.TextProperty)?.UpdateSource();
        Keyboard.ClearFocus();
        e.Handled = true;
    }
}

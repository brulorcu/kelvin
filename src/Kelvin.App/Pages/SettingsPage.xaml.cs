using System.Windows;
using System.Windows.Controls;
using Kelvin.App.ViewModels;

namespace Kelvin.App.Pages;

public partial class SettingsPage : Page
{
    private readonly SettingsViewModel _viewModel;

    public SettingsPage()
    {
        var host = ((App)Application.Current).Host;
        _viewModel = new SettingsViewModel(host, Dispatcher);
        DataContext = _viewModel;
        InitializeComponent();
        Loaded += (_, _) => _viewModel.Attach();
        Unloaded += (_, _) => _viewModel.Detach();
    }
}

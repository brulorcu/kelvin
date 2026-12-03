using System.Windows;
using System.Windows.Controls;
using Kelvin.App.ViewModels;

namespace Kelvin.App.Pages;

public partial class DashboardPage : Page
{
    private readonly DashboardViewModel _viewModel;

    public DashboardPage()
    {
        var host = ((App)Application.Current).Host;
        _viewModel = new DashboardViewModel(host, Dispatcher);
        DataContext = _viewModel;
        InitializeComponent();
        Loaded += (_, _) => _viewModel.Attach();
        Unloaded += (_, _) => _viewModel.Detach();
    }
}

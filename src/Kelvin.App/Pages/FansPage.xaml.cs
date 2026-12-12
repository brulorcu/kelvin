using System.Windows;
using System.Windows.Controls;
using Kelvin.App.ViewModels;

namespace Kelvin.App.Pages;

public partial class FansPage : Page
{
    private readonly FansViewModel _viewModel;
    private bool _scrollToRoles;

    public FansPage()
    {
        var host = ((App)Application.Current).Host;
        _viewModel = new FansViewModel(host, Dispatcher);
        DataContext = _viewModel;
        InitializeComponent();
        Editor.CurveCommitted += _viewModel.OnCurveCommitted;
        Loaded += (_, _) =>
        {
            _viewModel.Attach();
            if (_scrollToRoles) ScrollToRoles();
        };
        Unloaded += (_, _) => _viewModel.Detach();
    }

    /// <summary>"Elle düzelt": highlights the role combos until the warning clears and brings them into view.</summary>
    public void ShowRoleFix()
    {
        _viewModel.RequestFix();
        if (IsLoaded) ScrollToRoles();
        else _scrollToRoles = true;
    }

    private void ScrollToRoles()
    {
        _scrollToRoles = false;
        Scroller.ScrollToTop(); // the role list sits right under the mode selector
        RoleSection.BringIntoView();
    }
}

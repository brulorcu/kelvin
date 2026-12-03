using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Kelvin.App.ViewModels;
using Wpf.Ui.Controls;
using TextBox = System.Windows.Controls.TextBox;

namespace Kelvin.App.Pages;

public partial class SettingsPage : Page
{
    private readonly SettingsViewModel _viewModel;

    public SettingsPage()
    {
        var host = ((App)Application.Current).Host;
        _viewModel = new SettingsViewModel(host, Dispatcher, ConfirmDeleteAsync);
        DataContext = _viewModel;
        InitializeComponent();
        Loaded += (_, _) => _viewModel.Attach();
        Unloaded += (_, _) => _viewModel.Detach();
    }

    private static async Task<bool> ConfirmDeleteAsync(string name)
    {
        var box = new Wpf.Ui.Controls.MessageBox
        {
            Title = "Profil silinsin mi?",
            Content = $"\"{name}\" profili silinecek. Bu işlem geri alınamaz.",
            PrimaryButtonText = "Sil",
            CloseButtonText = "Vazgeç",
        };
        return await box.ShowDialogAsync() == Wpf.Ui.Controls.MessageBoxResult.Primary;
    }

    private void EditBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not TextBox { DataContext: ProfileRow row }) return;
        if (e.Key == Key.Enter) { row.CommitRenameCommand.Execute(null); e.Handled = true; }
        else if (e.Key == Key.Escape) { row.CancelRenameCommand.Execute(null); e.Handled = true; }
    }

    private void EditBox_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is TextBox box && box.IsVisible)
        {
            box.Focus();
            box.SelectAll();
        }
    }
}

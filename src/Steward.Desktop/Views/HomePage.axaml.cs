using Avalonia.Controls;
using Avalonia.Interactivity;

using Steward.App.ViewModels;
using Steward.Desktop.Services;

namespace Steward.Desktop.Views;

public sealed partial class HomePage : UserControl
{
    public HomePage(MainViewModel viewModel)
    {
        ViewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();
    }

    public MainViewModel ViewModel { get; }

    private TopLevel Owner => TopLevel.GetTopLevel(this)!;

    private async void OnFoldersRequested(object? sender, IAddonTableRow row)
    {
        var dialog = new AddonFoldersDialog(row.DisplayName, row.ExtraFolders, ViewModel.Platform, ViewModel.Logger);
        await AppDialogs.ShowAsync(dialog, Owner);
        while (dialog.ChangelogRequest is { } folder)
        {
            dialog.ClearChangelogRequest();
            await AppDialogs.ShowAsync(new ChangelogDialog(folder.ChangelogTitle ?? folder.Folder, folder.Changelog!, folder.ReleasedTip), Owner);
            await AppDialogs.ShowAsync(dialog, Owner);
        }
    }

    private async void OnSubAddonsRequested(object? sender, AddonRowViewModel row)
    {
        var dialog = new SubAddonsDialog(ViewModel, row);
        dialog.Table.FoldersRequested += OnFoldersRequested;
        do
        {
            dialog.Yielded = false;
            await AppDialogs.ShowAsync(dialog, Owner);
        }
        while (dialog.Yielded);
    }

    private async void OnChangelogRequested(object? sender, AddonRowViewModel row) =>
        await AppDialogs.ShowAsync(new ChangelogDialog(row.ChangelogTitle, row.Changelog, row.ReleasedTip), Owner);

    private async void OnGetAddonsClick(object? sender, RoutedEventArgs e)
    {
        if (ViewModel.CreateGetAddons() is not { } getAddons)
        {
            return;
        }

        var dialog = new GetAddonsDialog(getAddons);
        _ = getAddons.LoadAsync();
        await AppDialogs.ShowAsync(dialog, Owner);
    }

    private void OnUpdateAllClick(object? sender, RoutedEventArgs e)
    {
        if (ViewModel.UpdateAllCommand.CanExecute(null))
        {
            ViewModel.UpdateAllCommand.Execute(null);
        }
        else
        {
            UpdateAllMore.Flyout?.ShowAt(UpdateAllMore);
        }
    }
}

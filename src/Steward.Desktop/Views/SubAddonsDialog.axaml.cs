using FluentAvalonia.UI.Controls;

using Steward.App.ViewModels;
using Steward.Desktop.Services;

namespace Steward.Desktop.Views;

public sealed partial class SubAddonsDialog : FAContentDialog
{
    private AddonRowViewModel? _shownChangelog;
    private bool _isOpen;

    public SubAddonsDialog(MainViewModel viewModel, AddonRowViewModel parent)
    {
        ArgumentNullException.ThrowIfNull(parent);
        InitializeComponent();
        Title = parent.DisplayName;
        Table.DataContext = viewModel;
        Table.Rows = parent.Children;
        Table.ChangelogRequested += OnChangelogRequested;
        Opened += (_, _) =>
        {
            _isOpen = true;
            AppDialogs.Queued += OnDialogQueued;
        };
        Closed += (_, _) =>
        {
            _isOpen = false;
            AppDialogs.Queued -= OnDialogQueued;
        };
    }

    protected override Type StyleKeyOverride => typeof(FAContentDialog);

    public bool Yielded { get; set; }

    private void OnDialogQueued(object? sender, FAContentDialog queued)
    {
        if (_isOpen && queued != this)
        {
            Yielded = true;
            Hide();
        }
    }

    private void OnChangelogRequested(object? sender, AddonRowViewModel row)
    {
        if (ChangelogPanel.IsVisible && _shownChangelog == row)
        {
            ChangelogPanel.IsVisible = false;
            _shownChangelog = null;
            return;
        }

        _shownChangelog = row;
        ChangelogCaption.Text = $"{row.ChangelogTitle} changelog";
        ChangelogHost.Blocks = row.Changelog;
        ChangelogPanel.IsVisible = true;
    }
}

using System.ComponentModel;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

using Steward.App.ViewModels;
using Steward.Core;

namespace Steward.Desktop.Views;

public sealed partial class AddonTable : UserControl
{
    public static readonly StyledProperty<IEnumerable<IAddonTableRow>?> RowsProperty =
        AvaloniaProperty.Register<AddonTable, IEnumerable<IAddonTableRow>?>(nameof(Rows));

    private static readonly (string Id, int Index, double MinWidth)[] TableColumns =
    [
        ("version", 2, 64),
        ("channel", 3, 64),
        ("source", 4, 56),
    ];

    private static readonly string[] ShrinkOrder = ["source", "channel", "version"];

    private static readonly HashSet<string> WidthNeutralProperties =
    [
        nameof(AddonRowViewModel.UpdateProgress),
        nameof(AddonRowViewModel.ProgressText),
        nameof(AddonRowViewModel.VersionCellTip),
        nameof(AddonRowViewModel.HasVersionCellTip),
        nameof(AddonRowViewModel.VersionTip),
        nameof(AddonRowViewModel.ReleasedTip),
        nameof(AddonRowViewModel.VersionButtonTip),
        nameof(AddonRowViewModel.VersionPairTip),
        nameof(AddonRowViewModel.SingleChannelTip),
        nameof(AddonRowViewModel.ChangelogTitle),
        nameof(AddonRowViewModel.Changelog),
        nameof(AddonRowViewModel.OutOfDateTip),
        nameof(AddonRowViewModel.LastUpdated),
        nameof(AddonRowViewModel.StatusRank),
        nameof(AddonRowViewModel.CanAutoApply),
        nameof(AddonRowViewModel.IsPendingUpdate),
    ];

    private sealed class RowState
    {
        public INotifyPropertyChanged? Item { get; set; }

        public RowNeeds Needs { get; set; }
    }

    private readonly record struct RowNeeds(double Name, double Version, double VersionPair, double Channel, double Source, double Status);

    private readonly record struct ColumnWidths(double Name, double Version, double Channel, double Source, double Status, bool IsCompact);

    private const int NameIndex = 1;
    private const double NameMinWidth = 80;
    private const int ChannelIndex = 3;
    private const int SourceIndex = 4;
    private const int StatusIndex = 5;
    private const int OverflowIndex = 6;
    private const string CompactColumnId = "channel";
    private const int VersionIndex = 2;
    private const double VersionLineSpacing = 4;

    private readonly Dictionary<Border, RowState> _tableRows = [];
    private readonly HashSet<Border> _changedRows = [];
    private readonly TextBlock _versionMeasure = new() { TextWrapping = TextWrapping.NoWrap };
    private readonly TextBlock _releasedMeasure = new() { TextWrapping = TextWrapping.NoWrap };
    private RowNeeds _tableNeeds;
    private ColumnWidths _widths;
    private DispatcherPriority? _refreshQueued;

    public AddonTable() => InitializeComponent();

    public event EventHandler<AddonRowViewModel>? ChangelogRequested;

    public event EventHandler<IAddonTableRow>? FoldersRequested;

    public event EventHandler<AddonRowViewModel>? SubAddonsRequested;

    public IEnumerable<IAddonTableRow>? Rows
    {
        get => GetValue(RowsProperty);
        set => SetValue(RowsProperty, value);
    }

    private static Grid Cells(Border row) => (Grid)row.Child!;

    private static double MeasureColumnContent(Border row, int index)
    {
        var need = 0.0;
        foreach (var child in Cells(row).Children)
        {
            if (!child.IsVisible || Grid.GetColumn(child) != index)
            {
                continue;
            }

            IEnumerable<Control> targets = index == NameIndex && child is StackPanel lines ? lines.Children.Take(2) : [child];
            foreach (var target in targets.Where(target => target.IsVisible))
            {
                need = Math.Max(need, MeasureWidth(target));
            }
        }

        return need;
    }

    private static double MeasureWidth(Control control)
    {
        control.Measure(Size.Infinity);
        var width = Math.Ceiling(control.DesiredSize.Width);
        control.InvalidateMeasure();
        return width;
    }

    private double MeasureVersionCell(Border row)
    {
        if (row.DataContext is not AddonRowViewModel item)
        {
            return MeasureColumnContent(row, VersionIndex);
        }

        var need = MeasureColumnContent(row, ChannelIndex);
        if (!item.VersionPairVisibility && Named<Button>(row, "VersionButton") is { } button)
        {
            need = Math.Max(need, MeasureWidth(button));
        }

        if (item.NoReleasesVisibility && Named<TextBlock>(row, "NoReleasesLine") is { } none)
        {
            need = Math.Max(need, MeasureWidth(none));
        }

        if (item.ReleasedText.Length > 0 && !item.NoReleasesVisibility && Named<TextBlock>(row, "ReleasedLine") is { } released)
        {
            _releasedMeasure.FontFamily = released.FontFamily;
            _releasedMeasure.FontSize = released.FontSize;
            _releasedMeasure.Text = item.ReleasedText;
            need = Math.Max(need, MeasureWidth(_releasedMeasure));
        }

        return need;
    }

    private RowNeeds MeasureNeeds(Border row) => new(
        MeasureColumnContent(row, NameIndex),
        MeasureVersionCell(row),
        MeasureVersionPair(row),
        MeasureColumnContent(row, ChannelIndex),
        MeasureColumnContent(row, SourceIndex),
        MeasureColumnContent(row, StatusIndex));

    private void QueueRefresh(DispatcherPriority priority)
    {
        if (_refreshQueued is { } queued && queued >= priority)
        {
            return;
        }

        _refreshQueued = priority;
        Dispatcher.UIThread.Post(RefreshNeeds, priority);
    }

    private void RefreshNeeds()
    {
        if (_refreshQueued is null)
        {
            return;
        }

        _refreshQueued = null;
        foreach (var row in _changedRows)
        {
            _tableRows[row].Needs = MeasureNeeds(row);
        }

        List<RowNeeds> needs = [.. _tableRows.Values.Select(state => state.Needs), MeasureNeeds(TableHeader)];
        _tableNeeds = new RowNeeds(
            ColumnFit.TypicalMax([.. needs.Select(need => need.Name)]),
            needs.Max(need => need.Version),
            needs.Max(need => need.VersionPair),
            needs.Max(need => need.Channel),
            needs.Max(need => need.Source),
            needs.Max(need => need.Status));

        Border[] changed = [.. _changedRows];
        _changedRows.Clear();
        if (!UpdateWidths())
        {
            foreach (var row in changed)
            {
                ApplyWidths(row);
            }
        }
    }

    private void OnRowPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not null && WidthNeutralProperties.Contains(e.PropertyName))
        {
            return;
        }

        foreach (var (row, state) in _tableRows)
        {
            if (ReferenceEquals(state.Item, sender))
            {
                _changedRows.Add(row);
            }
        }

        // Below input and render, so a burst of row updates costs one pass and never delays a click.
        QueueRefresh(DispatcherPriority.Background);
    }

    private bool UpdateWidths()
    {
        var widths = ComputeWidths();
        if (widths == _widths)
        {
            return false;
        }

        _widths = widths;
        ApplyWidths(TableHeader);
        foreach (var row in _tableRows.Keys.ToList())
        {
            ApplyWidths(row);
        }

        return true;
    }

    private ColumnWidths ComputeWidths()
    {
        var cells = Cells(TableHeader);
        var columns = cells.ColumnDefinitions;
        var space = TableBody.Bounds.Width - TableHeader.Padding.Left - TableHeader.Padding.Right - cells.ColumnSpacing * (columns.Count - 1)
            - columns[0].Width.Value - columns[OverflowIndex].Width.Value;
        var needName = Math.Max(_tableNeeds.Name, NameMinWidth);
        var shown = TableColumns.ToList();
        while (shown.Count > 1 && needName + _tableNeeds.Status + shown.Sum(column => Math.Max(DefaultWidth(column.Id), column.MinWidth)) > space)
        {
            shown.RemoveAt(shown.Count - 1);
        }

        var applied = shown.ToDictionary(column => column.Id, column => Math.Max(DefaultWidth(column.Id), column.MinWidth));
        var needVersion = applied["version"];
        var pool = space - _tableNeeds.Status - applied.Where(pair => pair.Key != "version").Sum(pair => pair.Value);
        double name;
        if (needName + needVersion <= pool)
        {
            name = pool / 2 >= needName && pool / 2 >= needVersion ? pool / 2 : needName > pool / 2 ? needName : pool - needVersion;
            applied["version"] = pool - name;
        }
        else
        {
            var budget = Math.Max(0, space - _tableNeeds.Status - NameMinWidth);
            foreach (var id in ShrinkOrder.Where(applied.ContainsKey))
            {
                var excess = applied.Values.Sum() - budget;
                if (excess <= 0)
                {
                    break;
                }

                applied[id] = Math.Max(TableColumns.First(column => column.Id == id).MinWidth, applied[id] - excess);
            }

            name = Math.Max(NameMinWidth, space - _tableNeeds.Status - applied.Values.Sum());
        }

        return new ColumnWidths(
            name,
            applied.GetValueOrDefault("version"),
            applied.GetValueOrDefault("channel"),
            applied.GetValueOrDefault("source"),
            _tableNeeds.Status,
            !applied.ContainsKey(CompactColumnId));
    }

    private void ApplyWidths(Border row)
    {
        var columns = Cells(row).ColumnDefinitions;
        columns[NameIndex].MinWidth = NameMinWidth;
        columns[NameIndex].Width = new GridLength(_widths.Name);
        columns[VersionIndex].Width = new GridLength(_widths.Version);
        columns[ChannelIndex].Width = new GridLength(_widths.Channel);
        columns[SourceIndex].Width = new GridLength(_widths.Source);
        columns[StatusIndex].Width = new GridLength(_widths.Status);
        if (!_tableRows.TryGetValue(row, out var state) || state.Item is not IAddonTableRow item)
        {
            return;
        }

        item.IsCompact = _widths.IsCompact;
        if (item is AddonRowViewModel managed)
        {
            managed.IsVersionStacked = state.Needs.VersionPair > _widths.Version;
        }
    }

    private double DefaultWidth(string id) => id switch
    {
        "version" => Math.Max(_tableNeeds.VersionPair, _tableNeeds.Version),
        "channel" => _tableNeeds.Channel,
        _ => _tableNeeds.Source,
    };

    private static T? Named<T>(Visual root, string name)
        where T : Control =>
        root.GetVisualDescendants().OfType<T>().FirstOrDefault(control => control.Name == name);

    private double MeasureVersionPair(Border row)
    {
        if (row.DataContext is not AddonRowViewModel { VersionPairVisibility: true } item
            || Named<TextBlock>(row, "VersionPair") is not { } pair
            || Named<TextBlock>(row, "ChangelogIcon") is not { } icon)
        {
            return 0;
        }

        _versionMeasure.FontFamily = pair.FontFamily;
        _versionMeasure.FontSize = pair.FontSize;
        _versionMeasure.Inlines ??= [];
        _versionMeasure.Inlines.Clear();
        foreach (var run in pair.Inlines?.OfType<Run>() ?? [])
        {
            var copy = new Run { Text = run.Text };
            if (run.IsSet(TextElement.FontFamilyProperty))
            {
                copy.FontFamily = run.FontFamily;
                copy.FontSize = run.FontSize;
            }

            _versionMeasure.Inlines.Add(copy);
        }

        _versionMeasure.Measure(Size.Infinity);
        return Math.Ceiling(_versionMeasure.DesiredSize.Width) + VersionLineSpacing + (item.HasChangelog ? icon.Width + VersionLineSpacing : 0);
    }

    private void OnVersionSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        for (var element = sender as Visual; element is not null; element = element.GetVisualParent())
        {
            if (element is Border row && _tableRows.ContainsKey(row))
            {
                _changedRows.Add(row);
                QueueRefresh(DispatcherPriority.Default);
                return;
            }
        }
    }

    private void OnManifestIconFailed(object? sender, EventArgs e)
    {
        if (sender is Control { DataContext: AddonRowViewModel row })
        {
            row.ManifestIconFailed = true;
        }
    }

    private void OnRowAttached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        if (sender is Border row && !_tableRows.ContainsKey(row))
        {
            _tableRows[row] = new RowState();
            Track(row);
        }
    }

    private void OnRowDetached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        if (sender is not Border row || !_tableRows.Remove(row, out var state))
        {
            return;
        }

        if (state.Item is not null)
        {
            state.Item.PropertyChanged -= OnRowPropertyChanged;
        }

        _changedRows.Remove(row);
        QueueRefresh(DispatcherPriority.Default);
    }

    private void OnRowDataContextChanged(object? sender, EventArgs e)
    {
        if (sender is Border row && _tableRows.ContainsKey(row))
        {
            Track(row);
        }
    }

    private void Track(Border row)
    {
        var state = _tableRows[row];
        if (state.Item is not null)
        {
            state.Item.PropertyChanged -= OnRowPropertyChanged;
        }

        state.Item = row.DataContext as INotifyPropertyChanged;
        if (state.Item is not null)
        {
            state.Item.PropertyChanged += OnRowPropertyChanged;
        }

        ApplyWidths(row);
        _changedRows.Add(row);
        QueueRefresh(DispatcherPriority.Default);
    }

    private void OnTableSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        if (e.PreviousSize.Width == 0)
        {
            _changedRows.UnionWith(_tableRows.Keys);
            QueueRefresh(DispatcherPriority.Default);
        }

        UpdateWidths();
    }

    private T? DataItem<T>(object? sender, string handler)
        where T : class
    {
        if ((sender as Control)?.DataContext is T item)
        {
            return item;
        }

        (DataContext as MainViewModel)?.WarnUi($"{handler} could not resolve its {typeof(T).Name} from the element's DataContext");
        return null;
    }

    private void OnExtraFoldersClick(object? sender, RoutedEventArgs e)
    {
        if (DataItem<IAddonTableRow>(sender, nameof(OnExtraFoldersClick)) is { } row)
        {
            if (row is AddonRowViewModel { HasChildren: true } parent)
            {
                SubAddonsRequested?.Invoke(this, parent);
                return;
            }

            FoldersRequested?.Invoke(this, row);
        }
    }

    private void OnSubAddonsClick(object? sender, RoutedEventArgs e)
    {
        if (DataItem<AddonRowViewModel>(sender, nameof(OnSubAddonsClick)) is { } row)
        {
            SubAddonsRequested?.Invoke(this, row);
        }
    }

    private void OnChangelogClick(object? sender, RoutedEventArgs e)
    {
        if (DataItem<AddonRowViewModel>(sender, nameof(OnChangelogClick)) is { } row)
        {
            ChangelogRequested?.Invoke(this, row);
        }
    }
}

using System.ComponentModel;

using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Transformation;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;

using FluentAvalonia.UI.Controls;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Steward.App;
using Steward.App.Services;
using Steward.App.ViewModels;
using Steward.Core;
using Steward.Core.Diagnostics;
using Steward.Desktop.Services;

namespace Steward.Desktop.Views;

public sealed partial class MainWindow : Window
{
    private const double InstallPickerGap = 8;
    private const double AccountFlyoutBottomGap = 8;
    private const double RolePillGap = 8;

    private static readonly TimeSpan EndSessionFlushLimit = TimeSpan.FromSeconds(3);

    private readonly IServiceProvider _services;
    private readonly AppStateStore _stateStore;
    private readonly ILogger<MainWindow> _logger;
    private readonly DispatcherTimer _submenuOpen = new();
    private readonly DispatcherTimer _submenuClose = new();
    private Button? _selectedNav;
    private bool _quitting;
    private bool _confirmingClose;
    private bool _hideWhenMinimized;
    private bool _shown;
    private bool _pageShown;
    private DispatcherTimer? _minimizeHideTimer;
    private DispatcherTimer? _trimTimer;

    public MainWindow(MainViewModel viewModel, IServiceProvider services, ILogger<MainWindow> logger)
    {
        ArgumentNullException.ThrowIfNull(viewModel);

        _services = services;
        _stateStore = services.GetRequiredService<AppStateStore>();
        _logger = logger;
        ViewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();

        // Under Wine 11 on xvfb the extended client area gave a 980x690 X window with the title bar row clipped off the top.
        ExtendClientAreaToDecorationsHint = !AppInfo.IsWine;
        // WinUI keeps the 1px top resize border outside its client area, where Avalonia's extended client area draws over it.
        Root.Margin = AppInfo.IsWine ? default : new Thickness(0, 1, 0, 0);
        Title = AppInfo.WindowTitle;
        TitleText.Text = AppInfo.WindowTitle;
        TitleArea.IsVisible = !AppInfo.IsWine;
        ConfigurePlatformWindow();
        services.GetRequiredService<AvaloniaPlatform>().Owner = this;

        ViewModel.NavigateToAddons = () => Navigate(AddonsItem);
        ViewModel.NavigateToPageTag = tag => Navigate(tag switch
        {
            "sync" => SyncItem,
            "guides" => GuidesItem,
            "settings" => SettingsItem,
            _ => AddonsItem,
        });
        ViewModel.ShowRestedXpSignIn = () => _ = ShowRestedXpSignInAsync();
        ViewModel.RestedXp.ShowWebSignIn = (saved, silent) => RestedXpWebViewWindow.SignInAsync(this, saved, silent);
        ViewModel.RestedXp.NotifySignInWaiting = () =>
            WindowsShell.ShowNotification(RestedXpViewModel.SignInWaitingText, "Open Steward to finish the RestedXP sign-in. It waits for 10 minutes.");
        ViewModel.ShowChannelDialog = channel => ShowDialogAsync(new ReleaseChannelDialog(channel));
        ViewModel.ShowConfirmDialog = ConfirmAsync;
        ViewModel.ShowLinkDialog = ShowMessageAsync;
        ViewModel.ChooseLinkFile = ChooseLinkFileAsync;
        ViewModel.ShowForeverCopyDialog = ShowForeverCopyAsync;
        ViewModel.AddonSettings.ShowImport = ShowSettingsImportAsync;
        ViewModel.AddonSettings.ShowPaste = ShowSettingsPasteAsync;
        ViewModel.AddonSettings.ShowError = ShowSettingsErrorAsync;
        ViewModel.AddonSettings.BringToFront = ShowFromTray;
        ViewModel.ChooseGuild = ChooseGuildAsync;
        ViewModel.QuitRequested = QuitCompletely;
        ViewModel.PropertyChanged += OnViewModelPropertyChanged;

        InstallFlyout.OverlayInputPassThroughElement = InstallPicker;
        InstallFlyout.Opening += (_, _) => InstallPickerRunningDot.Opacity = 0;
        InstallFlyout.Closed += (_, _) => InstallPickerRunningDot.Opacity = 1;
        AccountFlyout.Opening += (_, _) => PlaceAccountFlyout();
        AccountName.SizeChanged += (_, _) => PlaceRolePill();
        RolePill.SizeChanged += (_, _) => PlaceRolePill();
        AttachSubmenu();
        AppTitleBar.LayoutUpdated += (_, _) => PositionInstallPicker();
        SignInUrlBox.AddHandler(PointerReleasedEvent, (_, _) => SignInUrlBox.SelectAll(), RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);
        Activated += (_, _) =>
        {
            if (ForegroundGate.Release())
            {
                _logger.Info("Window activated after a start without focus");
            }

            UpdateCaptionButtons();
            _ = ViewModel.EvaluateCurseForgeDefaultHandlerAsync();
        };
        // A press in the window is the user's own choice of it, even when no Activated has been raised for a start without focus (a Store relaunch, 17 Oct 2026).
        AddHandler(PointerPressedEvent, (_, _) =>
        {
            if (ForegroundGate.Release())
            {
                _logger.Info("Window pressed before activation after a start without focus");
            }
        }, RoutingStrategies.Tunnel, handledEventsToo: true);
        Deactivated += (_, _) =>
        {
            UpdateCaptionButtons();
            ScheduleTrim();
        };
        ViewModel.BackgroundPassCompleted = TrimIfIdle;
        Opened += (_, _) => UpdateCaptionButtons();
        Closing += OnWindowClosing;
        PropertyChanged += OnWindowPropertyChanged;
        if (OperatingSystem.IsWindows())
        {
            Win32Properties.AddWndProcHookCallback(this, OnWndProc);
        }

        Navigate(AddonsItem);
    }

    public MainViewModel ViewModel { get; }

    public ForegroundGate ForegroundGate { get; } = new();

    public Control? CurrentPage => PageHost.Content as Control;

    private Flyout InstallFlyout => (Flyout)InstallPicker.Flyout!;

    private Flyout AccountFlyout => (Flyout)AccountButton.Flyout!;

    private Flyout GuildFlyout => (Flyout)GuildRow.Flyout!;

    private TranslateTransform InstallPickerOffset => (TranslateTransform)InstallPicker.RenderTransform!;

    partial void ConfigurePlatformWindow();

    public void CreateTrayIcon()
    {
        TrayMenuFocus.Attach();
        using var icon = AssetLoader.Open(new Uri("avares://Steward.Desktop/Assets/Steward.ico"));
        var refresh = new NativeMenuItem("Check for updates");
        refresh.Click += (_, _) => ViewModel.RefreshCommand.Execute(null);
        var open = new NativeMenuItem("Open Steward");
        open.Click += (_, _) => ShowFromTray();
        var quit = new NativeMenuItem("Quit");
        quit.Click += (_, _) => QuitCompletely();
        var trayIcon = new TrayIcon
        {
            Icon = new WindowIcon(icon),
            ToolTipText = AppInfo.WindowTitle,
            Menu = [open, refresh, new NativeMenuItemSeparator(), quit],
        };
        trayIcon.Clicked += (_, _) => ShowFromTray();
        TrayIcon.SetIcons(Application.Current!, [trayIcon]);
        ViewModel.RestedXp.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(RestedXpViewModel.IsSignInWaiting))
            {
                trayIcon.ToolTipText = ViewModel.RestedXp.IsSignInWaiting ? $"{AppInfo.WindowTitle}: {RestedXpViewModel.SignInWaitingText}" : AppInfo.WindowTitle;
            }
        };
    }

    private void Navigate(Button item)
    {
        if (_selectedNav == item)
        {
            return;
        }

        _selectedNav?.Classes.Remove("Selected");
        item.Classes.Add("Selected");
        _selectedNav = item;
        ViewModel.IsSettingsShown = item == SettingsItem;
        ShowPage(item.Tag switch
        {
            "sync" => typeof(SyncPage),
            "guides" => typeof(GuidesPage),
            "settings" => typeof(SettingsPage),
            _ => typeof(HomePage),
        });
    }

    private void OnNavItemClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button item)
        {
            Navigate(item);
        }
    }

    private void ShowPage(Type pageType)
    {
        if (PageHost.Content?.GetType() == pageType)
        {
            return;
        }

        var page = (Control)_services.GetRequiredService(pageType);
        PageHost.Content = page;
        if (_pageShown && _shown)
        {
            PlayEntrance(page);
        }

        _pageShown = true;
    }

    private static void PlayEntrance(Control page)
    {
        page.RenderTransform = new TranslateTransform(0, 18);
        var ease = new CubicEaseOut();
        var duration = TimeSpan.FromMilliseconds(220);
        _ = new Animation
        {
            Duration = duration,
            Easing = ease,
            FillMode = FillMode.Forward,
            Children =
            {
                new KeyFrame { Cue = new Cue(0), Setters = { new Setter(OpacityProperty, 0d), new Setter(TranslateTransform.YProperty, 18d) } },
                new KeyFrame { Cue = new Cue(1), Setters = { new Setter(OpacityProperty, 1d), new Setter(TranslateTransform.YProperty, 0d) } },
            },
        }.RunAsync(page);
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        // Disposing the view model clears the installs, which hides pages after the container that resolves them is gone.
        if (ViewModel.IsDisposed)
        {
            return;
        }

        if (e.PropertyName is nameof(MainViewModel.Toast))
        {
            ShowToast(ViewModel.Toast);
            return;
        }

        if (e.PropertyName is nameof(MainViewModel.SyncVisibility) && !ViewModel.SyncVisibility && PageHost.Content is SyncPage)
        {
            Navigate(AddonsItem);
            return;
        }

        if (e.PropertyName is not nameof(MainViewModel.GuidesVisibility)
            || ViewModel.GuidesVisibility
            || PageHost.Content is not GuidesPage
            || (ViewModel.RestedXp.IsSessionExpired && ViewModel.HasGuidesFeature))
        {
            return;
        }

        Navigate(AddonsItem);
    }

    private void ShowToast(string? message)
    {
        if (message is not null)
        {
            ToastText.Text = message;
        }

        ToastHost.Opacity = message is null ? 0 : 1;
        ToastHost.RenderTransform = TransformOperations.Parse(message is null ? "translateY(16px)" : "translateY(0px)");
    }

    // FluentAvalonia binds the caption buttons' inactive class to an ancestor Window, but the decorations layer is the window's sibling under its host.
    private void UpdateCaptionButtons()
    {
        foreach (var button in this.GetVisualParent()?.GetVisualDescendants().OfType<Button>() ?? [])
        {
            if (button.Classes.Contains("CaptionButton"))
            {
                button.Classes.Set("inactive", !IsActive);
            }
        }
    }

    private void PlaceRolePill()
    {
        var beside = AccountName.Bounds.Width + RolePillGap + RolePill.Bounds.Width <= AccountNameColumn.Bounds.Width;
        Grid.SetRow(RolePill, beside ? 0 : 1);
        RolePill.HorizontalAlignment = beside ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        RolePill.VerticalAlignment = beside ? VerticalAlignment.Top : VerticalAlignment.Center;
        RolePill.Margin = beside ? default : new Thickness(0, 8, 0, 0);
    }

    private void PositionInstallPicker()
    {
        var width = InstallPicker.Bounds.Width;
        if (_quitting || width <= 0 || InstallPickerHost.Bounds.Width <= 0)
        {
            return;
        }

        var hostLeft = InstallPickerHost.Bounds.X;
        var room = InstallPickerHost.Bounds.Width - width;
        var centred = (AppTitleBar.Bounds.Width - width) / 2 - hostLeft;
        var x = room >= 2 * InstallPickerGap ? Math.Clamp(centred, InstallPickerGap, room - InstallPickerGap) : Math.Max(0, room);
        if (InstallPickerOffset.X != x)
        {
            InstallPickerOffset.X = x;
        }
    }

    private void AttachSubmenu()
    {
        _submenuOpen.Interval = _submenuClose.Interval = Native.SubmenuDelay();
        _submenuOpen.Tick += (_, _) =>
        {
            _submenuOpen.Stop();
            if (!GuildFlyout.IsOpen)
            {
                GuildFlyout.ShowAt(GuildRow);
            }
        };
        _submenuClose.Tick += (_, _) =>
        {
            _submenuClose.Stop();
            GuildFlyout.Hide();
        };

        void ScheduleClose()
        {
            _submenuOpen.Stop();
            if (GuildFlyout.IsOpen)
            {
                _submenuClose.Start();
            }
        }

        GuildRow.PointerEntered += (_, _) =>
        {
            _submenuClose.Stop();
            if (!GuildFlyout.IsOpen)
            {
                _submenuOpen.Start();
            }
        };
        GuildRow.PointerExited += (_, _) => ScheduleClose();
        GuildFlyoutContent.PointerEntered += (_, _) => _submenuClose.Stop();
        foreach (var other in new Control[] { AccountHeader, OpenGuildPanelButton, AccountSignOutButton })
        {
            other.PointerEntered += (_, _) => ScheduleClose();
        }

        GuildRow.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Right)
            {
                return;
            }

            e.Handled = true;
            _submenuOpen.Stop();
            _submenuClose.Stop();
            GuildFlyout.ShowAt(GuildRow);
        };
        GuildFlyoutContent.KeyDown += (_, e) =>
        {
            if (e.Key is not (Key.Left or Key.Escape))
            {
                return;
            }

            e.Handled = true;
            GuildFlyout.Hide();
            GuildRow.Focus(NavigationMethod.Directional);
        };
        GuildFlyout.Closed += (_, _) =>
        {
            _submenuOpen.Stop();
            _submenuClose.Stop();
        };
    }

    private void PlaceAccountFlyout()
    {
        var top = AccountButton.TranslatePoint(default, this)?.Y ?? 0;
        AccountFlyout.VerticalOffset = Math.Max(0, Bounds.Height - AccountFlyoutBottomGap - top - AccountButton.Bounds.Height);
    }

    private void OnGuildRowClick(object? sender, RoutedEventArgs e) => _submenuOpen.Stop();

    private void SelectAllSignInUrl(object? sender, FocusChangedEventArgs e) => SignInUrlBox.SelectAll();

    private WowInstallViewModel? TaggedInstall(object? sender, string handler)
    {
        if ((sender as Control)?.Tag is WowInstallViewModel install)
        {
            return install;
        }

        ViewModel.WarnUi($"{handler} could not resolve its {nameof(WowInstallViewModel)} from the element's Tag");
        return null;
    }

    private void OnInstallOptionClick(object? sender, RoutedEventArgs e)
    {
        var install = TaggedInstall(sender, nameof(OnInstallOptionClick));
        InstallFlyout.Hide();
        if (install is not null)
        {
            ViewModel.SelectInstall(install);
        }
    }

    private void OnEditInstallOptionClick(object? sender, RoutedEventArgs e)
    {
        var install = TaggedInstall(sender, nameof(OnEditInstallOptionClick));
        InstallFlyout.Hide();
        if (install is not null)
        {
            ViewModel.RequestEditInstall(install);
        }
    }

    private void OnOpenAddOnsFolderClick(object? sender, RoutedEventArgs e)
    {
        InstallFlyout.Hide();
        ViewModel.SelectedInstall?.OpenFolderCommand.Execute(null);
    }

    private void OnAddInstallClick(object? sender, RoutedEventArgs e)
    {
        InstallFlyout.Hide();
        ViewModel.BrowseCommand.Execute(null);
    }

    private void OnManageInstallsClick(object? sender, RoutedEventArgs e)
    {
        InstallFlyout.Hide();
        ViewModel.OpenSettingsCommand.Execute(null);
        (CurrentPage as SettingsPage)?.ShowInstalls();
    }

    private void OnGuildOptionClick(object? sender, RoutedEventArgs e)
    {
        var tag = (sender as Control)?.Tag;
        GuildFlyout.Hide();
        AccountFlyout.Hide();
        if (tag is GuildOptionViewModel option)
        {
            ViewModel.ChooseGuildOption(option);
        }
        else
        {
            ViewModel.WarnUi($"{nameof(OnGuildOptionClick)} could not resolve its {nameof(GuildOptionViewModel)} from the element's Tag");
        }
    }

    private void OnGuildPanelClick(object? sender, RoutedEventArgs e)
    {
        AccountFlyout.Hide();
        ShellOpen.Open("https://guild.hoobi.io");
    }

    private void OnSignOutClick(object? sender, RoutedEventArgs e)
    {
        AccountFlyout.Hide();
        Navigate(AddonsItem);
        ViewModel.SignOutCommand.Execute(null);
    }

    public void ShowGuidesPreview(string scenario)
    {
        Width = 1100;
        Height = 720;
        if (GuidesPreview.OpensDialog(scenario))
        {
            DispatcherTimer.RunOnce(() => _ = ShowRestedXpSignInAsync(), TimeSpan.FromSeconds(1));
            return;
        }

        if (scenario == "waiting")
        {
            ViewModel.RestedXp.ApplyWaitingPreview(new RestedXpPendingSignIn(() => RestedXpWebViewWindow.ShowPendingPreviewAsync(this), () => { }));
        }

        Navigate(GuidesItem);
    }

    public void ShowPopupsPreview(string scenario)
    {
        Width = 1100;
        Height = 720;
        if (scenario == "settings")
        {
            Navigate(SettingsItem);
            return;
        }

        var uninstall = new MenuItem { Header = "Uninstall" };
        uninstall.Classes.Add("Critical");
        var menu = new MenuFlyout
        {
            Placement = PlacementMode.BottomEdgeAlignedRight,
            Items = { new MenuItem { Header = "Ignore updates" }, new MenuItem { Header = "Change channel" }, new MenuItem { Header = "Hide addon" }, new MenuItem { Header = "Open folder" }, new MenuItem { Header = "Reinstall" }, new Separator(), uninstall },
        };
        FlyoutBase flyout = scenario == "menu" ? menu : AccountFlyout;
        Control inside = scenario == "menu" ? uninstall : AccountHeader;
        flyout.Closed += (_, _) => _logger.Info($"Popups preview {scenario}: closed");
        DispatcherTimer.RunOnce(
            () =>
            {
                flyout.ShowAt(scenario == "menu" ? TitleText : AccountButton);
                DispatcherTimer.RunOnce(() => LogPopupPreview(scenario, inside), TimeSpan.FromSeconds(1));
            },
            TimeSpan.FromSeconds(2.5));
    }

    private void LogPopupPreview(string scenario, Control inside)
    {
        TemplatedControl? presenter = scenario == "menu" ? inside.FindAncestorOfType<MenuFlyoutPresenter>() : inside.FindAncestorOfType<FlyoutPresenter>();
        if (presenter is null || TopLevel.GetTopLevel(presenter) is not { } top)
        {
            _logger.Info($"Popups preview {scenario}: no presenter");
            return;
        }

        var origin = presenter.PointToScreen(default);
        _logger.Info($"Popups preview {scenario}: top {top.GetType().Name}, transparency {top.ActualTransparencyLevel}, acrylic {Steward.Desktop.Styles.Acrylic.GetMode(presenter)}, owner active {IsActive}, presenter at {origin} size {presenter.Bounds.Size} corner {presenter.CornerRadius}, scaling {top.RenderScaling}, window at {Position}");
    }

    public async Task ShowRestedXpSignInAsync()
    {
        await ViewModel.RestedXp.SignInCommand.ExecuteAsync(null);

        if (ViewModel.RestedXp.IsSignedIn)
        {
            Navigate(GuidesItem);
        }
        else if (PageHost.Content is GuidesPage && !ViewModel.GuidesVisibility)
        {
            Navigate(AddonsItem);
        }
    }

    private async Task ShowDialogAsync(FAContentDialog dialog) => await AppDialogs.ShowAsync(dialog, this);

    private Task<bool> ConfirmAsync(string title, string body, string primary) => ShowMessageAsync(title, body, primary, "Cancel");

    private static TextBlock Wrapped(string text, bool secondary = false, double? fontSize = null)
    {
        var block = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap };
        if (secondary)
        {
            block.Bind(TextBlock.ForegroundProperty, block.GetResourceObservable("TextFillColorSecondaryBrush"));
        }

        if (fontSize is { } size)
        {
            block.FontSize = size;
        }

        return block;
    }

    private async Task<bool> ShowMessageAsync(string title, string body, string? primary, string close)
    {
        var dialog = new FAContentDialog
        {
            Title = Wrapped(title),
            Content = Wrapped(body),
            PrimaryButtonText = primary ?? "",
            CloseButtonText = close,
            DefaultButton = primary is null ? FAContentDialogButton.Close : FAContentDialogButton.None,
        };
        return await AppDialogs.ShowAsync(dialog, this) == FAContentDialogResult.Primary;
    }

    private async Task ShowSettingsErrorAsync(string message)
    {
        var dialog = new FAContentDialog
        {
            Title = Wrapped("Could not import"),
            Content = Wrapped(message),
            CloseButtonText = "OK",
            DefaultButton = FAContentDialogButton.Close,
        };
        await AppDialogs.ShowAsync(dialog, this);
    }

    private async Task<string?> ShowSettingsPasteAsync(string prefill, Func<string, string?> validate)
    {
        var box = new TextBox
        {
            Text = prefill,
            PlaceholderText = "Paste the link from the website",
            MinWidth = 360,
        };
        Avalonia.Automation.AutomationProperties.SetName(box, "Link from the website");
        var error = Wrapped("", fontSize: 12);
        error.IsVisible = false;
        error.Bind(TextBlock.ForegroundProperty, error.GetResourceObservable("SystemFillColorCriticalBrush"));
        var dialog = new FAContentDialog
        {
            Title = Wrapped("Paste from website"),
            Content = new StackPanel { Spacing = 8, Children = { box, error } },
            PrimaryButtonText = "Import",
            CloseButtonText = "Cancel",
            DefaultButton = FAContentDialogButton.None,
            IsPrimaryButtonEnabled = !string.IsNullOrWhiteSpace(prefill),
        };
        box.TextChanged += (_, _) =>
        {
            dialog.IsPrimaryButtonEnabled = !string.IsNullOrWhiteSpace(box.Text);
            error.IsVisible = false;
        };
        dialog.PrimaryButtonClick += (_, args) =>
        {
            if (validate(box.Text ?? "") is { } message)
            {
                args.Cancel = true;
                error.Text = message;
                error.IsVisible = true;
            }
        };
        return await AppDialogs.ShowAsync(dialog, this) == FAContentDialogResult.Primary ? box.Text : null;
    }

    private async Task<IReadOnlyList<SettingsImportItem>?> ShowSettingsImportAsync(SettingsImportSession session)
    {
        var ticks = new Dictionary<SettingsImportItem, CheckBox>();
        var rows = new StackPanel { Spacing = 16 };
        var target = Wrapped("", secondary: true, fontSize: 12);
        var content = new StackPanel { Spacing = 12 };
        var dialog = new FAContentDialog
        {
            Title = Wrapped("Apply changes from the website?"),
            Content = content,
            PrimaryButtonText = "Apply",
            CloseButtonText = "Cancel",
            DefaultButton = FAContentDialogButton.None,
        };

        if (session.IsUnbound)
        {
            var installs = new ComboBox
            {
                ItemsSource = session.Installs.Select(install => install.Label).ToList(),
                SelectedIndex = session.Installs.ToList().IndexOf(session.SelectedInstall!),
                HorizontalAlignment = HorizontalAlignment.Stretch,
            };
            var accounts = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
            Avalonia.Automation.AutomationProperties.SetName(installs, "World of Warcraft install");
            Avalonia.Automation.AutomationProperties.SetName(accounts, "WoW account");
            var filling = false;
            void FillAccounts()
            {
                filling = true;
                accounts.ItemsSource = session.Accounts.Select(account => account.Label).ToList();
                accounts.SelectedIndex = session.Accounts.ToList().IndexOf(session.SelectedAccount!);
                filling = false;
            }

            installs.SelectionChanged += (_, _) =>
            {
                if (installs.SelectedIndex >= 0)
                {
                    session.SelectedInstall = session.Installs[installs.SelectedIndex];
                    FillAccounts();
                }
            };
            accounts.SelectionChanged += (_, _) =>
            {
                if (!filling && accounts.SelectedIndex >= 0)
                {
                    session.SelectedAccount = session.Accounts[accounts.SelectedIndex];
                }
            };
            FillAccounts();
            content.Children.Add(new StackPanel
            {
                Children =
                {
                    new TextBlock { Text = "World of Warcraft install", Classes = { "FieldHeader", "ComboBox" } },
                    installs,
                },
            });
            content.Children.Add(new StackPanel
            {
                Children =
                {
                    new TextBlock { Text = "WoW account", Classes = { "FieldHeader", "ComboBox" } },
                    accounts,
                },
            });
        }
        else
        {
            content.Children.Add(target);
        }

        content.Children.Add(new ScrollViewer { MaxHeight = session.IsUnbound ? 240 : 360, Content = rows });

        IReadOnlyList<SettingsImportItem> Items() => session.Current?.Preview.Items ?? [];
        void UpdateApply() => dialog.IsPrimaryButtonEnabled = !session.IsLoading
            && (Items().Any(item => item.Status == SettingsImportStatus.Ready) || ticks.Values.Any(tick => tick.IsChecked == true));

        TextBlock Line(string text, string? brush = null)
        {
            var line = Wrapped(text, secondary: brush is null, fontSize: 12);
            if (brush is not null)
            {
                line.Bind(TextBlock.ForegroundProperty, line.GetResourceObservable(brush));
            }

            return line;
        }

        void Fill()
        {
            ticks.Clear();
            rows.Children.Clear();
            var items = Items();
            target.Text = items.Count == 0 ? $"{session.Target}: the website sent no changes." : session.Target;
            if (session.Current is null)
            {
                rows.Children.Add(Line(session.IsLoading ? "Reading the account's files…" : AddonSettingsViewModel.NoAccountMessage));
            }
            else if (items.Count == 0 && session.IsUnbound)
            {
                rows.Children.Add(Line("The website sent no changes."));
            }

            foreach (var addon in items.Where(item => item.Status != SettingsImportStatus.Unchanged).GroupBy(item => item.Addon))
            {
                var group = new StackPanel { Spacing = 12 };
                group.Children.Add(new TextBlock { Text = addon.Key, Classes = { "BodyStrong" }, TextWrapping = TextWrapping.Wrap });
                foreach (var item in addon)
                {
                    var row = new StackPanel { Spacing = 2 };
                    if (item.Page.Length > 0)
                    {
                        row.Children.Add(Line(item.Page));
                    }

                    row.Children.Add(Wrapped(item.Label));
                    if (item.Old is not null || item.New is not null)
                    {
                        row.Children.Add(Line(item.Old is null ? item.New! : $"{item.Old} → {item.New ?? ""}"));
                    }

                    foreach (var detail in item.Details)
                    {
                        row.Children.Add(Line(detail));
                    }

                    if (item.Status == SettingsImportStatus.Refused)
                    {
                        row.Children.Add(Line($"Not applied: {item.Reason}", "SystemFillColorCriticalBrush"));
                    }
                    else if (item.Status == SettingsImportStatus.Conflict)
                    {
                        var tick = new CheckBox { Content = $"{item.Reason}. Apply anyway", IsChecked = false, Margin = new Thickness(0, 4, 0, 0) };
                        tick.IsCheckedChanged += (_, _) => UpdateApply();
                        ticks[item] = tick;
                        row.Children.Add(tick);
                    }

                    group.Children.Add(row);
                }

                rows.Children.Add(group);
            }

            if (items.Where(item => item.Status == SettingsImportStatus.Unchanged).Select(item => item.Label).ToList() is { Count: > 0 } same)
            {
                rows.Children.Add(Line($"{SettingsImportItem.AlreadySameHeading}: {string.Join("; ", same)}"));
            }

            UpdateApply();
        }

        void OnSessionChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName is nameof(SettingsImportSession.Current) or nameof(SettingsImportSession.IsLoading))
            {
                Fill();
            }
        }

        Fill();
        session.PropertyChanged += OnSessionChanged;
        try
        {
            return await AppDialogs.ShowAsync(dialog, this) == FAContentDialogResult.Primary && !session.IsLoading
                ? [.. Items().Where(item => item.Status == SettingsImportStatus.Ready || (ticks.TryGetValue(item, out var tick) && tick.IsChecked == true))]
                : null;
        }
        finally
        {
            session.PropertyChanged -= OnSessionChanged;
        }
    }

    private async Task<int?> ChooseLinkFileAsync(string title, IReadOnlyList<string> options, int selected, string hint)
    {
        var files = new ComboBox { ItemsSource = options, SelectedIndex = selected, HorizontalAlignment = HorizontalAlignment.Stretch };
        var dialog = new FAContentDialog
        {
            Title = Wrapped(title),
            Content = new StackPanel { Spacing = 8, Children = { files, Wrapped(hint, secondary: true, fontSize: 12) } },
            PrimaryButtonText = "Install",
            CloseButtonText = "Skip",
            DefaultButton = FAContentDialogButton.Primary,
        };
        return await AppDialogs.ShowAsync(dialog, this) == FAContentDialogResult.Primary && files.SelectedIndex >= 0 ? files.SelectedIndex : null;
    }

    private async Task ShowForeverCopyAsync(
        ForeverCopyPlan plan,
        Func<IReadOnlyDictionary<string, string?>, Task<ForeverCopyPlan>> replan,
        Func<bool, bool, bool, bool, IReadOnlyDictionary<string, string?>, Task> copy)
    {
        static string Count(int count, string one, string many, string rest) => $"{count} {(count == 1 ? one : many)} {rest}";

        static void SetOption(CheckBox option, string? detail, string empty, bool? isChecked = null)
        {
            option.IsChecked = isChecked ?? detail is not null;
            option.IsEnabled = detail is not null;
            ((TextBlock)((StackPanel)option.Content!).Children[1]).Text = detail ?? empty;
        }

        static CheckBox Option(string title, string? detail, string empty = "Nothing newer on the beta", bool? isChecked = null)
        {
            var option = new CheckBox
            {
                Padding = new Thickness(8, 0, 0, 0),
                VerticalContentAlignment = VerticalAlignment.Center,
                Content = new StackPanel
                {
                    Spacing = 2,
                    Children = { new TextBlock { Text = title }, Wrapped(string.Empty, secondary: true, fontSize: 12) },
                },
            };
            SetOption(option, detail, empty, isChecked);
            // The CheckBox template top-aligns its glyph in a 32px box, which leaves it high beside a two-line label.
            option.TemplateApplied += (_, e) =>
            {
                if (e.NameScope.Find<Border>("NormalRectangle")?.GetVisualParent() is Layoutable glyph)
                {
                    glyph.VerticalAlignment = VerticalAlignment.Center;
                }
            };
            return option;
        }

        var addonCounts = new[]
        {
            plan.NewFolders.Count > 0 ? Count(plan.NewFolders.Count, "addon", "addons", "to copy") : null,
            plan.UpdatedFolders.Count > 0 ? plan.NewFolders.Count > 0 ? $"{plan.UpdatedFolders.Count} to update" : Count(plan.UpdatedFolders.Count, "addon", "addons", "to update") : null,
        }.OfType<string>().ToList();
        var addons = Option("Addons", addonCounts.Count > 0 ? string.Join(", ", addonCounts) : null);
        var savedVariables = Option("Account saved variables", null);
        var settings = Option("Account settings (keybindings, macros and interface options)", null);

        void ShowAccountCounts(ForeverCopyPlan current)
        {
            const string LogInFirst = "Log in to World of Warcraft: Forever once first";
            var noLiveAccount = current.LiveAccounts.Count == 0;
            SetOption(
                savedVariables,
                current.SavedVariablesFiles.Count > 0 ? Count(current.SavedVariablesFiles.Count, "file", "files", "newer on the beta") : null,
                noLiveAccount ? LogInFirst : "Nothing newer on the beta");
            SetOption(
                settings,
                current.SettingsFiles.Count > 0 ? Count(current.SettingsFiles.Count, "file differs", "files differ", "from the beta") : null,
                noLiveAccount ? LogInFirst : "Same as the beta",
                current.SettingsFiles.Count > 0 && current.SettingsNewer);
        }

        ShowAccountCounts(plan);
        var accountMap = plan.AccountMap.ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.OrdinalIgnoreCase);
        var accountCombos = new Dictionary<string, ComboBox>(StringComparer.OrdinalIgnoreCase);
        var accountChoices = plan.BetaAccounts.Select(account => account.Label).Prepend("Don't copy").ToList();
        string? SourceOf(string live) =>
            accountMap.FirstOrDefault(entry => string.Equals(entry.Value, live, StringComparison.OrdinalIgnoreCase)).Key;
        int SourceIndex(string live) =>
            plan.BetaAccounts.ToList().FindIndex(beta => string.Equals(beta.Folder, SourceOf(live), StringComparison.OrdinalIgnoreCase)) + 1;
        bool Listed(ForeverCopyAccount live) =>
            live.FoundIn is not null
            || (!string.Equals(SourceOf(live.Folder), live.Folder, StringComparison.OrdinalIgnoreCase)
                && (ForeverCopy.IsLegacyAccountName(live.Folder) || SourceOf(live.Folder) is not null));
        var accountBlock = new StackPanel { IsVisible = plan.LiveAccounts.Any(Listed), Spacing = 8 };
        accountBlock.Children.Add(new TextBlock { Text = "Forever accounts", Classes = { "FieldHeader" }, Margin = new Thickness(0) });
        var changingCombos = false;
        foreach (var account in plan.LiveAccounts.Where(Listed))
        {
            var combo = new ComboBox
            {
                ItemsSource = accountChoices,
                SelectedIndex = SourceIndex(account.Folder),
                HorizontalAlignment = HorizontalAlignment.Stretch,
            };
            accountCombos[account.Folder] = combo;
            combo.SelectionChanged += async (_, _) =>
            {
                if (changingCombos)
                {
                    return;
                }

                foreach (var beta in accountMap.Where(entry => string.Equals(entry.Value, account.Folder, StringComparison.OrdinalIgnoreCase)).Select(entry => entry.Key).ToList())
                {
                    accountMap[beta] = null;
                }

                if (combo.SelectedIndex > 0)
                {
                    accountMap[plan.BetaAccounts[combo.SelectedIndex - 1].Folder] = account.Folder;
                }

                changingCombos = true;
                foreach (var (live, other) in accountCombos)
                {
                    other.SelectedIndex = SourceIndex(live);
                }

                changingCombos = false;
                foreach (var each in accountCombos.Values)
                {
                    each.IsEnabled = false;
                }

                try
                {
                    ShowAccountCounts(await replan(new Dictionary<string, string?>(accountMap)));
                }
                finally
                {
                    foreach (var each in accountCombos.Values)
                    {
                        each.IsEnabled = true;
                    }
                }
            };
            accountBlock.Children.Add(new StackPanel { Spacing = 4, Children = { Wrapped($"{account.Label} copies from", secondary: true, fontSize: 12), combo } });
        }

        var clientSettings = Option(
            "Graphics, sound and narration",
            plan.ClientSettings.Count > 0 ? Count(plan.ClientSettings.Count, "setting differs", "settings differ", "from the beta") : null,
            plan.LiveConfigMissing ? "Start Forever once first" : "Same as the beta",
            plan.ClientSettings.Count > 0 && plan.ClientSettingsNewer);
        var progress = new ProgressBar { IsIndeterminate = true, IsVisible = false };
        var dialog = new FAContentDialog
        {
            Title = Wrapped("Sync from the beta"),
            Content = new StackPanel
            {
                Spacing = 8,
                Children = { Wrapped("Steward copies what is newer on the beta. Nothing on Forever is deleted."), addons, accountBlock, savedVariables, settings, clientSettings, progress },
            },
            PrimaryButtonText = "Sync",
            CloseButtonText = "Cancel",
            DefaultButton = FAContentDialogButton.Primary,
        };
        dialog.PrimaryButtonClick += async (_, args) =>
        {
            var deferral = args.GetDeferral();
            addons.IsEnabled = savedVariables.IsEnabled = settings.IsEnabled = clientSettings.IsEnabled = dialog.IsPrimaryButtonEnabled = false;
            accountBlock.IsEnabled = false;
            progress.IsVisible = true;
            try
            {
                await copy(addons.IsChecked == true, savedVariables.IsChecked == true, settings.IsChecked == true, clientSettings.IsChecked == true, new Dictionary<string, string?>(accountMap));
            }
            finally
            {
                deferral.Complete();
            }
        };
        await AppDialogs.ShowAsync(dialog, this);
    }

    private async Task<GuildOptionViewModel?> ChooseGuildAsync(IReadOnlyList<GuildOptionViewModel> guilds, GuildOptionViewModel preselected)
    {
        if (!IsVisible)
        {
            return null;
        }

        var dialog = new ChooseGuildDialog(guilds, preselected);
        await AppDialogs.ShowAsync(dialog, this);
        return dialog.Selected;
    }

    private void OnWindowClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_quitting)
        {
            return;
        }

        e.Cancel = true;
        if (OperatingSystem.IsMacOS())
        {
            HideToTray();
            return;
        }

        if (ViewModel.CloseToTray && TrayHost.IsAvailable)
        {
            MinimizeThenHideToTray();
            return;
        }

        _ = ConfirmCloseAsync();
    }

    private async Task ConfirmCloseAsync()
    {
        if (_confirmingClose)
        {
            return;
        }

        _confirmingClose = true;
        try
        {
            if (WindowState == WindowState.Minimized)
            {
                WindowState = WindowState.Normal;
            }

            var dialog = new FAContentDialog
            {
                Title = Wrapped("Are you sure you want to close?"),
                Content = Wrapped("This will prevent automatic addon updates and guild syncing.", secondary: true),
                PrimaryButtonText = "Close anyway",
                SecondaryButtonText = TrayHost.IsAvailable ? "Minimize to tray" : "Minimize",
            };
            dialog.Opened += (_, _) =>
            {
                var buttons = dialog.GetVisualDescendants().OfType<Button>().ToList();
                if (buttons.FirstOrDefault(b => b.Name == "PrimaryButton") is { } primary && this.TryFindResource("CriticalButtonStyle", out var critical) && critical is ControlTheme theme)
                {
                    primary.Theme = theme;
                }

                buttons.FirstOrDefault(b => b.Name == "SecondaryButton")?.Focus();
            };

            switch (await AppDialogs.ShowAsync(dialog, this))
            {
                case FAContentDialogResult.Primary:
                    QuitCompletely();
                    break;
                case FAContentDialogResult.Secondary:
                    MinimizeThenHideToTray();
                    break;
            }
        }
        finally
        {
            _confirmingClose = false;
        }
    }

    private void OnWindowPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == WindowStateProperty
            && WindowState == WindowState.Minimized
            && (ViewModel.MinimizeToTray || _hideWhenMinimized))
        {
            _hideWhenMinimized = false;
            HideAfterMinimizeAnimation();
        }
    }

    private void HideAfterMinimizeAnimation()
    {
        if (!Native.MinimizeAnimationEnabled())
        {
            HideToTray();
            return;
        }

        // The OS raises no event when the minimise animation ends, and hiding earlier cancels it.
        _minimizeHideTimer?.Stop();
        _minimizeHideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        _minimizeHideTimer.Tick += (_, _) =>
        {
            _minimizeHideTimer.Stop();
            if (WindowState == WindowState.Minimized)
            {
                HideToTray();
            }
        };
        _minimizeHideTimer.Start();
    }

    private void MinimizeThenHideToTray()
    {
        if (IsVisible && WindowState != WindowState.Minimized)
        {
            _hideWhenMinimized = true;
            WindowState = WindowState.Minimized;
            return;
        }

        HideToTray();
    }

    public void HideToTray()
    {
        if (!TrayHost.IsAvailable)
        {
            ShowWithoutFocus();
            WindowState = WindowState.Minimized;
            return;
        }

        Hide();
        Native.SetEfficiencyMode(true);
        ScheduleTrim();
    }

    private void ScheduleTrim()
    {
        _trimTimer?.Stop();
        _trimTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _trimTimer.Tick += (_, _) =>
        {
            _trimTimer.Stop();
            TrimIfIdle();
        };
        _trimTimer.Start();
    }

    public void TrimIfHidden()
    {
        if (!IsVisible)
        {
            Trim();
        }
    }

    private void TrimIfIdle()
    {
        if (!IsActive)
        {
            Trim();
        }
    }

    private void Trim()
    {
        if (!ViewModel.IsAnyRowBusy)
        {
            _ = Task.Run(Native.TrimWorkingSet);
        }
    }

    public void ShowFromTray()
    {
        ForegroundGate.Release();
        _minimizeHideTimer?.Stop();
        _trimTimer?.Stop();
        Native.SetEfficiencyMode(false);
        ShowActivated = true;
        ShowRendered();
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Activate();
        Native.ForceForeground(TryGetPlatformHandle()?.Handle ?? 0);
        ViewModel.ResumeGuildPrompt();
        if (ViewModel.RestedXp.IsSignInWaiting)
        {
            _ = ShowRestedXpSignInAsync();
        }
    }

    public void ShowWithoutFocus()
    {
        _trimTimer?.Stop();
        Native.SetEfficiencyMode(false);
        ShowActivated = false;
        ShowRendered();
    }

    private void ShowRendered()
    {
        if (_shown)
        {
            if (!IsVisible)
            {
                Show();
            }

            return;
        }

        _shown = true;
        var handle = TryGetPlatformHandle()?.Handle ?? 0;
        Native.Cloak(handle, cloaked: true);
        Show();
        RequestAnimationFrame(_ => RequestAnimationFrame(_ => Native.Cloak(handle, cloaked: false)));
    }

    private void QuitCompletely()
    {
        _quitting = true;
        foreach (var trayIcon in TrayIcon.GetIcons(Application.Current!) ?? [])
        {
            trayIcon.Dispose();
        }

        if (OperatingSystem.IsWindows())
        {
            // App detaches the lifetime from window events, so Shutdown does not close a window that opened after startup.
            Close();
        }

        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.Shutdown();
        }
    }

    // Caps the wait at 10s so a busy row can never blow the newcomer's own 15s budget for the global mutex.
    public async Task QuitFromAnotherBuildAsync()
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (ViewModel.IsAnyRowBusy && DateTime.UtcNow < deadline)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(200));
        }

        QuitCompletely();
    }

    // Windows sends these to request or confirm a logoff, reboot or app-update shutdown; unhandled, the app would not exit until Windows force-kills it.
    private nint OnWndProc(nint hWnd, uint msg, nint wParam, nint lParam, ref bool handled)
    {
        // Moving onto a drawn caption button ends client tracking with WM_MOUSELEAVE right after Avalonia's non-client move set the hover, and Windows resends the move only 0.6s to 1.7s later.
        if (msg == Native.WM_MOUSELEAVE)
        {
            Native.RepostCaptionButtonMove(hWnd);
        }

        if (msg is Native.WM_QUERYENDSESSION or Native.WM_ENDSESSION)
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (!_quitting)
                {
                    _logger.Info("Session ending; quitting");
                    QuitCompletely();
                }
            });
        }

        // Windows may end the process as soon as this message returns, before the posted quit runs.
        if (msg == Native.WM_ENDSESSION && wParam != 0)
        {
            _stateStore.Flush(EndSessionFlushLimit);
        }

        return 0;
    }
}

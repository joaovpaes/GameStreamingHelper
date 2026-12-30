using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using GameStreamingHelper.App.Services;
using GameStreamingHelper.Application.CloseGame;
using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Domain;
using GameStreamingHelper.Domain.Settings;

namespace GameStreamingHelper.App;

/// <summary>The main window: which screen is open, saving the settings, and the card about closing the game. Each screen has a part
/// of its own (<c>MainWindow.*.cs</c>).</summary>
public partial class MainWindow : Window
{
    private readonly AppHost _host;
    private readonly IMainWindowEnvironment _environment;
    private int _elevatedCloseCheck;
    private readonly DispatcherTimer _statusTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private bool _refreshing;
    private bool _loadingGeneral;
    private bool _restoringNav;

    internal MainWindow(AppHost host, IMainWindowEnvironment? environment = null)
    {
        _host = host;
        _environment = environment ?? new WindowsMainWindowEnvironment();
        InitializeComponent();

        // A small or heavily scaled screen: the window never opens larger than what is free.
        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        FootVersionText.Text = "v" + _environment.AppVersion;

        _statusTimer.Tick += (_, _) => _host.Fire(RefreshPanelAsync(), "ui", "RefreshPanel");
        _statusTimer.Tick += (_, _) => RefreshDevicesIfVisible();
        _statusTimer.Tick += (_, _) => RefreshLogViewIfVisible();
        _statusTimer.Start();
        _controllerTimer.Tick += (_, _) => OnControllerTick();
        BuildControllerPanels();
        _profileRecordTimer.Tick += (_, _) => OnProfileRecordTick();
        BuildProfileCombos();
        WatchUpdates();
        WatchComponents();
        WatchSunshine();
        WatchHealth();
        _host.Settings.Changed += settings => _host.Fire(Dispatcher.InvokeAsync(() => OnSettingsPublished(settings)).Task, "ui", "OnSettingsPublished");

        // Not set in XAML: SelectionChanged would fire before PageTitle exists.
        NavList.SelectedIndex = 0;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        // The app lives in the tray: the X only hides the window. Exit is in the tray menu.
        if (System.Windows.Application.Current is App { IsExiting: false })
        {
            e.Cancel = true;
            Hide();
        }

        base.OnClosing(e);
    }

    private void OnNavSelectionChanged(object sender, SelectionChangedEventArgs e) => _host.Fire(OnNavSelectionChangedAsync(sender, e), "ui", "OnNavSelectionChanged");


    private async Task OnNavSelectionChangedAsync(object sender, SelectionChangedEventArgs e)
    {
        if (_restoringNav || NavList.SelectedItem is not ListBoxItem { Tag: string page } chosen)
        {
            return;
        }

        // Leaving the profile editor with edits not saved asks first: the menu stays on Profiles
        // meanwhile, without reloading what is on screen.
        if (page != "Profiles" && ProfilesCard.Visibility == Visibility.Visible && HasUnsavedProfileEdits)
        {
            _restoringNav = true;
            NavList.SelectedItem = NavProfiles;
            _restoringNav = false;
            if (await MayLeaveEditorAsync())
            {
                ShowProfilesView(editing: false);
                NavList.SelectedItem = chosen;
            }

            return;
        }

        // SetResourceReference, not a copied string: the text keeps following the language
        // if it is switched while the window is open.
        PageTitle.SetResourceReference(TextBlock.TextProperty, $"Page.{page}.Title");
        PageDescription.SetResourceReference(TextBlock.TextProperty, $"Page.{page}.Description");

        PageHeader.Visibility = Visibility.Visible;
        bool isPanel = page == "Panel";
        PanelCard.Visibility = isPanel ? Visibility.Visible : Visibility.Collapsed;
        bool isGeneral = page == "General";
        GeneralCard.Visibility = isGeneral ? Visibility.Visible : Visibility.Collapsed;
        bool isProfiles = page == "Profiles";
        ProfilesCard.Visibility = isProfiles ? Visibility.Visible : Visibility.Collapsed;
        bool isDevices = page == "Devices";
        DevicesCard.Visibility = isDevices ? Visibility.Visible : Visibility.Collapsed;
        bool isLog = page == "Log";
        LogCard.Visibility = isLog ? Visibility.Visible : Visibility.Collapsed;
        bool isController = page == "Controller";
        ControllerCard.Visibility = isController ? Visibility.Visible : Visibility.Collapsed;
        bool isShortcuts = page == "Shortcuts";
        ShortcutsCard.Visibility = isShortcuts ? Visibility.Visible : Visibility.Collapsed;
        bool isHealth = page == "Health";
        HealthCard.Visibility = isHealth ? Visibility.Visible : Visibility.Collapsed;
        NotReadyCard.Visibility = isPanel || isGeneral || isProfiles || isDevices || isLog || isController || isShortcuts || isHealth ? Visibility.Collapsed : Visibility.Visible;

        // The controller is read only while this screen is on (and a combo is being recorded or tried).
        NewProfileButton.Visibility = isProfiles && !IsEditingProfile ? Visibility.Visible : Visibility.Collapsed;
        PackageButton.Visibility = isLog ? Visibility.Visible : Visibility.Collapsed;
        AssistantButton.Visibility = isHealth && _host.Assistant is not null ? Visibility.Visible : Visibility.Collapsed;
        AddShortcutButton.Visibility = isShortcuts ? Visibility.Visible : Visibility.Collapsed;

        if (isController)
        {
            StartControllerScreen();
        }
        else
        {
            StopControllerScreen();
        }

        if (!isProfiles)
        {
            CancelProfileRecording();
        }

        if (isShortcuts)
        {
            LoadShortcuts();
        }
        else
        {
            _recordingShortcutKey = false;
        }

        if (isLog)
        {
            LogViewMessage.Text = string.Empty;
            LoadLogView(force: true);
        }

        if (isDevices)
        {
            DevicesMessage.Text = string.Empty;
            LoadDevices(force: true);
        }

        if (isProfiles)
        {
            LoadProfiles(selectId: null);
            ShowProfilesView(editing: false);
        }

        if (isGeneral)
        {
            LoadGeneral();
        }

        if (isHealth)
        {
            LookAtHealth();
        }

        if (isPanel)
        {
            await RefreshPanelAsync();
        }
    }

    /// <summary>The tuning guide (ADR 0052): the app does not set up games, the guide says what is up to the user.</summary>
    internal static readonly Uri TuningGuide = new(ProductName.RepositoryUrl + "/blob/main/docs/ajuste-por-jogo.md");

    /// <summary>What makes Playnite good on the couch, which only the person can choose (E22d).</summary>
    internal static readonly Uri PlayniteGuide = new(ProductName.RepositoryUrl + "/blob/main/docs/guia-playnite.md");

    /// <summary>The page of the Solaris theme inside Playnite, by its own link for add-ons: it asks before installing (P5).</summary>
    internal static readonly Uri SolarisInPlaynite = new("playnite://playnite/installaddon/Solaris_b6e50d04-24ae-4ecd-bd3a-080367930992");

    /// <summary>Puts the close-game options on screen. Callers already have
    /// <see cref="_loadingGeneral"/> set, so this does not count as the user changing them.</summary>
    private void FillCloseGame(AppSettings current)
    {
        var closeGame = current.Controller.CloseGame;
        CloseGameBox.IsChecked = closeGame.Enabled;
        CloseGameReturnBox.IsChecked = closeGame.ReturnToLauncher;
        CloseGameForceBox.IsChecked = closeGame.ForceWithoutConfirm;
        CloseGameWarning.Text = closeGame.Enabled && current.Launcher.ProcessNames.Count == 0
            ? Text("General.CloseGame.NoLauncher")
            : string.Empty;
    }

    private void FillCloseGameWarning()
    {
        var current = _host.Settings.Current;
        CloseGameWarning.Text = current.Controller.CloseGame.Enabled && current.Launcher.ProcessNames.Count == 0
            ? Text("General.CloseGame.NoLauncher")
            : string.Empty;
    }

    private void OnCloseGameChanged(object sender, RoutedEventArgs e) => _host.Fire(OnCloseGameChangedAsync(sender, e), "ui", "OnCloseGameChanged");


    private async Task OnCloseGameChangedAsync(object sender, RoutedEventArgs e)
    {
        if (_loadingGeneral)
        {
            return;
        }

        bool enabled = CloseGameBox.IsChecked == true;
        bool returnToLauncher = CloseGameReturnBox.IsChecked == true;
        bool force = CloseGameForceBox.IsChecked == true;

        bool saved = await TrySaveAsync(settings => settings with
        {
            Controller = settings.Controller with
            {
                CloseGame = settings.Controller.CloseGame with
                {
                    Enabled = enabled,
                    ReturnToLauncher = returnToLauncher,
                    ForceWithoutConfirm = force,
                },
            },
        });

        // On a failed save the boxes go back to what is really stored.
        _loadingGeneral = true;
        FillCloseGame(_host.Settings.Current);
        _loadingGeneral = false;

        if (saved)
        {
            GeneralMessage.Text = Text(enabled ? "General.CloseGame.On" : "General.CloseGame.Off");
        }
    }

    /// <summary>Shows where the permission to close administrator games stands
    /// (docs/adr/0017-fechar-jogo-de-administrador.md). Looking takes a moment (it asks the Task
    /// Scheduler), so the buttons stay off until the answer is in.</summary>
    private void RefreshElevatedClose() => _host.Fire(RefreshElevatedCloseAsync(), "ui", "RefreshElevatedClose");

    /// <param name="note">What just happened, shown with the state next to the buttons: at the end of this long page nobody
    /// sees it.</param>
    /// <param name="settled">The state that says the same as the note, which then stands alone.</param>
    private async Task RefreshElevatedCloseAsync(string? note = null, ElevatedCloseSetupState? settled = null)
    {
        string Say(string state) => note is null ? state : note + " " + state;

        // Two checks can overlap (opening the screen, then right after allowing); only the last
        // one may touch the screen, or the buttons could end up showing an older answer.
        int check = ++_elevatedCloseCheck;
        ElevatedCloseAllowButton.IsEnabled = false;
        ElevatedCloseRemoveButton.IsEnabled = false;
        ElevatedCloseStatus.Text = Text("General.CloseGame.Admin.Checking");
        try
        {
            ElevatedCloseSetupState state = await _environment.GetElevatedCloseStateAsync(CancellationToken.None);
            if (check != _elevatedCloseCheck)
            {
                return;
            }

            ElevatedCloseStatus.Text = note is not null && state == settled ? note : Say(Text("General.CloseGame.Admin." + state.ToString()));
            bool broken = state is ElevatedCloseSetupState.NeedsReinstall or ElevatedCloseSetupState.Removed;
            ElevatedCloseAllowButton.Content = Text(state switch
            {
                ElevatedCloseSetupState.Outdated => "General.CloseGame.Admin.Update",
                _ when broken => "General.CloseGame.Admin.Reinstall",
                _ => "General.CloseGame.Admin.Allow",
            });
            ElevatedCloseAllowButton.IsEnabled = broken || state is ElevatedCloseSetupState.NotAllowed or ElevatedCloseSetupState.Outdated;
            ElevatedCloseRemoveButton.IsEnabled = broken || state is ElevatedCloseSetupState.Allowed or ElevatedCloseSetupState.Outdated;
        }
        catch (Exception ex)
        {
            // An event handler must never throw: it would close the app.
            if (check == _elevatedCloseCheck)
            {
                ElevatedCloseStatus.Text = Say(Failed("General.CloseGame.Admin.CheckFailed", ex));
            }
        }
    }

    private void OnAllowElevatedClose(object sender, RoutedEventArgs e) => _host.Fire(RunElevatedCloseSetupAsync(install: true), "ui", "OnAllowElevatedClose");
    private void OnRemoveElevatedClose(object sender, RoutedEventArgs e) => _host.Fire(RunElevatedCloseSetupAsync(install: false), "ui", "OnRemoveElevatedClose");
    /// <summary>Starts the auxiliary through UAC to allow or remove; the app itself stays without
    /// administrator. Failures are shown on screen, never thrown out of the click handler.</summary>
    private async Task RunElevatedCloseSetupAsync(bool install)
    {
        ElevatedCloseAllowButton.IsEnabled = false;
        ElevatedCloseRemoveButton.IsEnabled = false;
        string note;
        ElevatedCloseSetupState? settled = null;
        try
        {
            ElevatedCloseSetupResult result = install
                ? await _environment.InstallElevatedCloseAsync(CancellationToken.None)
                : await _environment.UninstallElevatedCloseAsync(CancellationToken.None);
            if (result.Outcome == ElevatedCloseSetupOutcome.Failed)
            {
                _host.Log(DiagnosticLevel.Warning, "ui", "administrator games setup failed: " + (result.ExitCode?.ToString() ?? "did not start"));
            }

            settled = result.Outcome == ElevatedCloseSetupOutcome.Done
                ? install ? ElevatedCloseSetupState.Allowed : ElevatedCloseSetupState.NotAllowed
                : null;
            note = result.Outcome switch
            {
                ElevatedCloseSetupOutcome.Done => Text(install ? "General.CloseGame.Admin.Done.Allowed" : "General.CloseGame.Admin.Done.Removed"),
                ElevatedCloseSetupOutcome.Canceled => Text("General.CloseGame.Admin.Canceled"),
                _ => Text("General.CloseGame.Admin.Failed"),
            };
        }
        catch (Exception ex)
        {
            // An event handler must never throw: it would close the app.
            note = Failed("General.CloseGame.Admin.Error", ex);
        }

        await RefreshElevatedCloseAsync(note, settled);
    }

    /// <summary>Saves through the host; a disk problem is shown on screen, never thrown
    /// out of an event handler (which would close the app).</summary>
    private async Task<bool> TrySaveAsync(Func<AppSettings, AppSettings> change)
    {
        try
        {
            await _host.UpdateSettingsAsync(change, CancellationToken.None);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            GeneralMessage.Text = Failed("General.SaveFailed", ex);
            return false;
        }
    }

    private string Text(string key) => TryFindResource(key) as string ?? key;

    /// <summary>The message of <paramref name="key"/> with the cause in plain words; the
    /// exception itself goes to the log only.</summary>
    private string Failed(string key, Exception error)
    {
        _host.Log(DiagnosticLevel.Warning, "ui", $"{key}: {error.GetType().Name}: {error.Message}");
        return string.Format(CultureInfo.CurrentCulture, Text(key), Text(FailureCause.Key(error)));
    }

    /// <summary>Empty when there is no value, so an idle dashboard shows no "Device: ".</summary>
    private string Formatted(string key, string? value) =>
        string.IsNullOrEmpty(value)
            ? string.Empty
            : string.Format(CultureInfo.CurrentCulture, Text(key), value);
}

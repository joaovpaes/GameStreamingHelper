using System.Globalization;
using System.Windows;
using GameStreamingHelper.Application.Updates;
using GameStreamingHelper.Domain.Features;

namespace GameStreamingHelper.App;

/// <summary>The "Updates" row of the General screen (docs/adr/0028-instalador-e-atualizacao-com-velopack.md, section 3): one button, with
/// the next step. In the copy of the zip, or with the switch off, only the version of the app.</summary>
public partial class MainWindow
{
    private const double BytesPerMegabyte = 1024 * 1024;

    private void WatchUpdates()
    {
        if (_host.Updates is { } updates)
        {
            updates.Changed += () => _host.Fire(Dispatcher.InvokeAsync(RefreshUpdates).Task, "ui", "RefreshUpdates");
        }
    }

    private void RefreshUpdates()
    {
        string version = string.Format(CultureInfo.CurrentCulture, Text("General.About.Version"), _environment.AppVersion);
        if (_host.Updates is not { } updates || !_host.Settings.Current.Features.IsEnabled(FeatureCatalog.AppUpdatesKey))
        {
            UpdateButton.Visibility = Visibility.Collapsed;
            AppVersionText.Text = version;
            return;
        }

        var state = updates.State;
        var row = AppUpdateRow.For(state);
        UpdateButton.Visibility = Visibility.Visible;
        UpdateButton.IsEnabled = row.CanClick;
        UpdateButton.Content = Text("Update.Do." + row.Action);
        AppVersionText.Text = version + " · " + string.Format(
            CultureInfo.CurrentCulture,
            Text("Update.Row." + row.Sentence),
            state.Update?.Version,
            Math.Max(1, Math.Round((state.Update?.Bytes ?? 0) / BytesPerMegabyte)),
            state.Percent);
        if (state.Update is { } update && row.CanClick && IsVisible && GeneralCard.IsVisible)
        {
            // The person is looking at it: no notice about the same version.
            _host.UpdateWatch?.Seen(update.Version);
        }
    }

    private void OnUpdate(object sender, RoutedEventArgs e) => _host.Fire(OnUpdateAsync(), "ui", "OnUpdate");

    private async Task OnUpdateAsync()
    {
        if (_host.Updates is not { } updates)
        {
            return;
        }

        switch (AppUpdateRow.For(updates.State).Action)
        {
            case AppUpdateAction.Look:
                await Task.Run(() => updates.LookAsync(_host.Stopping));
                break;
            case AppUpdateAction.Download:
                await Task.Run(() => updates.DownloadAsync(_host.Stopping));
                break;
            default:
                if (await Task.Run(updates.Install))
                {
                    _environment.ExitApp();
                }

                break;
        }
    }
}

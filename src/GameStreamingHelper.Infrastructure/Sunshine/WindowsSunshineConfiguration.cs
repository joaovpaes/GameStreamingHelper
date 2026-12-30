using System.ComponentModel;
using System.Security;
using System.Security.Principal;
using GameStreamingHelper.Application.Sunshine;
using GameStreamingHelper.Domain.Monitoring;
using GameStreamingHelper.Infrastructure.Diagnostics;
using GameStreamingHelper.Infrastructure.Launcher;
using GameStreamingHelper.Infrastructure.Monitoring;
using GameStreamingHelper.Infrastructure.Programs;
using GameStreamingHelper.Protocol;
using Microsoft.Win32;

namespace GameStreamingHelper.Infrastructure.Sunshine;

/// <summary>
/// <see cref="ISunshineConfiguration"/> over the installed Sunshine. Changing it is done by the auxiliary next to the app, through UAC
/// (docs/adr/0017-fechar-jogo-de-administrador.md, section 12): it finds the same files by itself and works out the same change.
/// </summary>
/// <param name="auxiliary">The auxiliary; only the tests give another one.</param>
/// <param name="servicePath">The program of the service of Sunshine; only the tests give another one.</param>
/// <param name="programFiles">Program Files; only the tests give another one.</param>
/// <param name="hasViGEmBus">Whether ViGEmBus is on the PC; only the tests give another one.</param>
/// <param name="hasPlaynite">Whether the gate would find a Playnite; only the tests give another one.</param>
public sealed class WindowsSunshineConfiguration(
    string? auxiliary = null,
    Func<string?>? servicePath = null,
    string? programFiles = null,
    Func<bool>? hasViGEmBus = null,
    Func<bool>? hasPlaynite = null) : ISunshineConfiguration
{
    private const string ServiceKey = @"SYSTEM\CurrentControlSet\Services\" + SunshineSetupContract.ServiceName;

    private readonly string _auxiliary = auxiliary ?? Path.Combine(AppContext.BaseDirectory, ElevatedCloseContract.ExecutableName);
    private readonly Func<string?> _servicePath = servicePath ?? ServicePath;
    private readonly Func<bool> _hasViGEmBus = hasViGEmBus ?? (() => new WindowsSystemFactsReader().VirtualGamepadDriver() is { Installed: true });
    private readonly Func<bool> _hasPlaynite = hasPlaynite ?? (() => WindowsPlayniteLocator.ForThisPerson().Find() is not null);
    private readonly string _programFiles = programFiles ?? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);

    /// <summary>Where Sunshine writes its log; null when there is no Sunshine this app can set up.</summary>
    public string? FindLog() => FindConfig() is { } config ? LogIn(config, Read(config)?.Conf ?? string.Empty) : null;

    public SunshineLook Look()
    {
        string record = Path.Combine(
            _programFiles, ElevatedCloseContract.InstallFolderName, SunshineSetupContract.RecordFolder, SunshineSetupContract.RecordFile);
        if (FindConfig() is not { } config)
        {
            return new SunshineLook(IsInstalled: false, null, CanUndo: false);
        }

        var files = Read(config);
        return new SunshineLook(
            IsInstalled: true, files, File.Exists(record), files is not null && UsesAmd(config, files.Conf), _hasViGEmBus(), _hasPlaynite());
    }

    public Task<SunshineSetupResult> ApplyAsync(SunshineFiles files, SunshineParts parts, CancellationToken cancellationToken) =>
        RunAsync(sid => SunshineRequest.Apply(sid, files, parts), cancellationToken);

    public Task<SunshineSetupResult> UndoAsync(SunshineFiles files, CancellationToken cancellationToken) =>
        RunAsync(sid => SunshineRequest.Undo(sid, files), cancellationToken);

    private string? FindConfig() =>
        SunshineSetupContract.ConfigFolderOf(_servicePath(), _programFiles) is { } config && Directory.Exists(config) ? config : null;

    private async Task<SunshineSetupResult> RunAsync(Func<string, string> argumentsFor, CancellationToken cancellationToken)
    {
        using var identity = WindowsIdentity.GetCurrent();
        try
        {
            int? code = await AdministratorRun.RunAsync(_auxiliary, argumentsFor(identity.User?.Value ?? string.Empty), cancellationToken).ConfigureAwait(false);
            return new SunshineSetupResult(SunshineRequest.OutcomeOf(code), code);
        }
        catch (Win32Exception ex)
        {
            // The auxiliary is gone, taken by an antivirus for instance (ADR 0061).
            return new SunshineSetupResult(SunshineSetupOutcome.Failed, ex.NativeErrorCode);
        }
    }

    /// <summary>Sunshine tries the encoders when it opens, so what it found is near the beginning of its log.</summary>
    private static bool UsesAmd(string config, string conf) => SunshineEncoderRule.IsAmd(SunshineLogSampler.Read(LogIn(config, conf)));

    private static string LogIn(string config, string conf) =>
        Path.Combine(config, SunshineOptions.Find(conf, "log_path")?.Value.Trim() ?? "sunshine.log");

    private static SunshineFiles? Read(string config)
    {
        try
        {
            return SunshineFiles.From(name => ReadFile(Path.Combine(config, name)));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Sunshine may be writing them; the next look reads them again.
            return null;
        }
    }

    private static byte[]? ReadFile(string path)
    {
        var file = new FileInfo(path);
        if (!file.Exists)
        {
            return null;
        }

        return file.Length <= SunshineSetupContract.MaxFileBytes ? File.ReadAllBytes(path) : throw new IOException("Not a file of Sunshine.");
    }

    private static string? ServicePath()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(ServiceKey);
            return key?.GetValue("ImagePath", null, RegistryValueOptions.DoNotExpandEnvironmentNames) as string;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        {
            return null;
        }
    }
}

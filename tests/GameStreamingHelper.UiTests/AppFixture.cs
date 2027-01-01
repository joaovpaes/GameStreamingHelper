using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.UIA3;
using Xunit;

namespace GameStreamingHelper.UiTests;

/// <summary>
/// One real GameStreamingHelper.exe for all the screen tests (ROADMAP TA6). The window is found by UI Automation;
/// every control the tests touch is a WPF element whose <c>x:Name</c> is its automation id.
/// Runs only where <c>GAMESTREAMINGHELPER_UI_TESTS=1</c> (the CI runner): the app writes the real settings.json of
/// whoever runs it, so a dev PC skips. At the end the settings.json that was there is put back, and what the app
/// made next to it goes away: the next steps of the CI start from a PC where nobody opened its window.
/// </summary>
public sealed partial class AppFixture : IAsyncLifetime
{
    public const string EnableVariable = "GAMESTREAMINGHELPER_UI_TESTS";

    private static readonly TimeSpan _wait = TimeSpan.FromSeconds(30);

    private UIA3Automation? _automation;
    private FlaUI.Core.Application? _app;
    private string? _settingsBackup;
    private string[] _madeByTheTests = [];

    /// <summary>Where the app keeps the user's settings: the file the tests read back.</summary>
    public static string SettingsPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GameStreamingHelper", "settings.json");

    /// <summary>The app notes here that the assistant was opened once.</summary>
    public static string AssistantOpenedPath { get; } = Path.Combine(Path.GetDirectoryName(SettingsPath)!, "state", "assistant-opened");

    /// <summary>What the app makes in its folder by itself: the covers for Moonlight, next to the fixed programs, and the
    /// note that the assistant was opened once.</summary>
    private static string[] MadeByTheAssistant { get; } =
    [
        Path.Combine(Path.GetDirectoryName(SettingsPath)!, "bin"),
        AssistantOpenedPath,
    ];

    public static bool Enabled => Environment.GetEnvironmentVariable(EnableVariable) == "1";

    public Window? Main { get; private set; }

    /// <summary>Whether the assistant opened by itself over the main window, on a PC where it never had (E5f, E57).</summary>
    public bool AssistantOpenedAlone { get; private set; }

    public ValueTask InitializeAsync()
    {
        if (!Enabled)
        {
            return ValueTask.CompletedTask;
        }

        // A second copy would quit at once (single instance), so the test would look at nothing.
        if (Process.GetProcessesByName("GameStreamingHelper").Length > 0)
        {
            throw new InvalidOperationException("GameStreamingHelper is already running; close it before the screen tests.");
        }

        if (File.Exists(SettingsPath))
        {
            _settingsBackup = File.ReadAllText(SettingsPath);
            File.Delete(SettingsPath);
        }

        _madeByTheTests = [.. MadeByTheAssistant.Where(path => !Path.Exists(path))];
        _automation = new UIA3Automation();
        _app = FlaUI.Core.Application.Launch(new ProcessStartInfo(FindExe()));
        try
        {
            Main = _app.GetMainWindow(_automation, _wait);
            if (_madeByTheTests.Contains(AssistantOpenedPath))
            {
                // The screens are behind it: the tests start with it closed.
                WindowWith("GoOnButton").Close();
                AssistantOpenedAlone = Until(() => FindOrNull("GoOnButton", seconds: 0) is null);
            }
        }
        catch (Exception)
        {
            // No test runs without the window, so none would take the picture.
            FailurePicture.Take("janela-nao-abriu");
            throw;
        }

        return ValueTask.CompletedTask;
    }

    public ValueTask DisposeAsync()
    {
        if (!Enabled)
        {
            return ValueTask.CompletedTask;
        }

        // The window only hides when closed, so the app is asked to end its message loop: a clean exit lets the
        // coverage of the app be written (E48a). Ended outright only when it does not go.
        if (_app is not null && !QuitGracefully(_app.ProcessId))
        {
            _app.Kill();
        }

        _app?.Dispose();
        _automation?.Dispose();
        if (_settingsBackup is not null)
        {
            File.WriteAllText(SettingsPath, _settingsBackup);
        }
        else if (File.Exists(SettingsPath))
        {
            File.Delete(SettingsPath);
        }

        // Only what was not there before.
        foreach (string path in _madeByTheTests)
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
            else if (File.Exists(path))
            {
                File.Delete(path);
            }
        }

        return ValueTask.CompletedTask;
    }

    /// <summary>Opens a screen by its menu item (<c>NavProfiles</c>, <c>NavGeneral</c>, …).</summary>
    public void Open(string navId)
    {
        var item = Find(navId).AsListBoxItem();
        item.Select();
    }

    /// <summary>The element with this automation id, waiting up to a few seconds for it to appear.</summary>
    public AutomationElement Find(string automationId) =>
        FindOrNull(automationId) ?? throw new InvalidOperationException($"No element with the id '{automationId}' on screen.");

    /// <summary>The element, or null when it is not on screen (a collapsed screen is not in the tree).</summary>
    public AutomationElement? FindOrNull(string automationId, int seconds = 5)
    {
        var deadline = DateTime.UtcNow.AddSeconds(seconds);
        do
        {
            var found = Main!.FindFirstDescendant(cf => cf.ByAutomationId(automationId));
            if (found is not null)
            {
                return found;
            }

            Thread.Sleep(100);
        }
        while (DateTime.UtcNow < deadline);

        return null;
    }

    /// <summary>The window of the app, other than the main one, that has the element with this automation id: Windows shows a
    /// window that belongs to another one inside it.</summary>
    public Window WindowWith(string automationId, int seconds = 30)
    {
        AutomationElement? found = null;
        Until(
            () => (found = Main!.FindFirstDescendant(cf => cf.ByAutomationId(automationId))
                ?? _app!.GetAllTopLevelWindows(_automation!).Select(window => window.FindFirstDescendant(cf => cf.ByAutomationId(automationId))).FirstOrDefault(element => element is not null))
                is not null,
            seconds);
        var walker = _automation!.TreeWalkerFactory.GetControlViewWalker();
        var element = found ?? throw new InvalidOperationException($"No window with the id '{automationId}'.");
        while (element.ControlType != ControlType.Window)
        {
            element = walker.GetParent(element) ?? throw new InvalidOperationException($"'{automationId}' is in no window.");
        }

        return element.AsWindow();
    }

    /// <summary>Waits for what the app does off the thread of the window; false when the time is over.</summary>
    public static bool Until(Func<bool> condition, int seconds = 30)
    {
        var deadline = DateTime.UtcNow.AddSeconds(seconds);
        while (!condition())
        {
            if (DateTime.UtcNow >= deadline)
            {
                return false;
            }

            Thread.Sleep(100);
        }

        return true;
    }

    /// <summary>Deletes the profile with this name through the editor and answers the app's own
    /// confirmation. The last profile cannot be deleted, so another one is saved first.</summary>
    public void DeleteProfile(string name)
    {
        const string other = "TA6 fica";
        Open("NavProfiles");
        if (Find("ProfileList").FindFirstDescendant(cf => cf.ByName(other)) is null)
        {
            Find("NewProfileButton").AsButton().Invoke();
            Find("ProfileNameBox").AsTextBox().Text = other;
            Find("SaveProfileButton").AsButton().Invoke();
            WaitForSettings(t => t.Contains(other, StringComparison.Ordinal));
            Find("ProfileBackButton").AsButton().Invoke();
        }

        Find("ProfileList").FindFirstDescendant(cf => cf.ByName(name))!.AsListBoxItem().Select();
        Find("EditProfileButton").AsButton().Invoke();
        Find("DeleteProfileButton").AsButton().Invoke();
        Find("ModalConfirmButton").AsButton().Invoke();
    }

    /// <summary>Text of a TextBlock, TextBox or other element with a name.</summary>
    public string TextOf(string automationId)
    {
        var element = Find(automationId);
        return element.Patterns.Value.IsSupported
            ? element.Patterns.Value.Pattern.Value.Value ?? string.Empty
            : element.Name ?? string.Empty;
    }

    /// <summary>The settings.json as text, once it contains the expected text (the save is asynchronous).</summary>
    public static string WaitForSettings(Func<string, bool> condition)
    {
        string text = string.Empty;
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < deadline)
        {
            if (File.Exists(SettingsPath))
            {
                try
                {
                    text = File.ReadAllText(SettingsPath);
                    if (condition(text))
                    {
                        return text;
                    }
                }
                catch (IOException)
                {
                    // Being replaced right now; read again.
                }
            }

            Thread.Sleep(200);
        }

        return text;
    }

    /// <summary>Posts WM_QUIT to the UI thread (the first thread of the process) and waits for the exit.</summary>
    private static bool QuitGracefully(int processId)
    {
        const uint wmQuit = 0x0012;
        try
        {
            using var process = Process.GetProcessById(processId);
            var uiThread = process.Threads.Cast<ProcessThread>().MinBy(thread => thread.StartTime);
            if (uiThread is null || NativeMethods.PostThreadMessageW((uint)uiThread.Id, wmQuit, 0, 0) == 0)
            {
                return false;
            }

            return process.WaitForExit(TimeSpan.FromSeconds(15));
        }
        catch (ArgumentException)
        {
            // Already gone.
            return true;
        }
        catch (InvalidOperationException)
        {
            return true;
        }
    }

    private static string FindExe()
    {
        string directory = typeof(AppFixture).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .First(a => a.Key == "AppBinDirectory").Value!;
        return Directory.EnumerateFiles(directory, "GameStreamingHelper.exe", SearchOption.AllDirectories).FirstOrDefault()
            ?? throw new FileNotFoundException("GameStreamingHelper.exe was not built in " + directory);
    }

    private static partial class NativeMethods
    {
        [LibraryImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        public static partial int PostThreadMessageW(uint threadId, uint message, nuint wParam, nint lParam);
    }
}

[CollectionDefinition(Name)]
public sealed class AppDefinition : ICollectionFixture<AppFixture>
{
    public const string Name = "Game Streaming Helper app";
}

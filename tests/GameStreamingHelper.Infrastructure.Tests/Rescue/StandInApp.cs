using System.Diagnostics;

namespace GameStreamingHelper.Infrastructure.Tests.Rescue;

/// <summary>A program that only stays open, with a name no other one has. All of them go away with the test.</summary>
internal sealed class StandInApp : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("sh-rescue-").FullName;
    private readonly List<Process> _started = [];

    public StandInApp()
    {
        // Letters and numbers only: it is also the signal the program waits for, and with anything else it ends at once.
        Name = "shtest" + Guid.NewGuid().ToString("N");
        Path = System.IO.Path.Combine(_folder, Name + ".exe");
        File.Copy(System.IO.Path.Combine(Environment.SystemDirectory, "waitfor.exe"), Path);
    }

    public string Name { get; }

    public string Path { get; }

    public ProcessStartInfo HowToStart => new(Path, "/t 120 " + Name) { CreateNoWindow = true, UseShellExecute = false };

    public Process Start()
    {
        var process = Process.Start(HowToStart)!;
        _started.Add(process);
        return process;
    }

    /// <summary>Whether this many are open, in a while: Windows still lists for a moment one that has just ended.</summary>
    public bool AreOpen(int count) => SpinWait.SpinUntil(() => Process.GetProcessesByName(Name).Length == count, TimeSpan.FromSeconds(10));

    private bool TryDelete()
    {
        try
        {
            Directory.Delete(_folder, recursive: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public void Dispose()
    {
        foreach (var process in _started.Concat(Process.GetProcessesByName(Name)))
        {
            process.Kill();
            process.WaitForExit();
            process.Dispose();
        }

        // The file of a program that has just ended may still be in use for a moment.
        SpinWait.SpinUntil(TryDelete, TimeSpan.FromSeconds(10));
    }
}

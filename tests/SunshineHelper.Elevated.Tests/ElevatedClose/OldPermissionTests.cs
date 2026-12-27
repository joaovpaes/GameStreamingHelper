using System.Diagnostics;
using Shouldly;
using SunshineHelper.Elevated.ElevatedClose;
using SunshineHelper.Protocol;
using Xunit;

namespace SunshineHelper.Elevated.Tests.ElevatedClose;

/// <summary>The folder of the permission given under the app's old name (ADR 0017, section 10), over real folders in a throwaway
/// place. This runs as administrator on the person's PC, so what it leaves alone matters as much as what it deletes. The task
/// itself is proven on the runner (<c>scripts/ci-smoke-elevated-task.ps1</c>).</summary>
public sealed class OldPermissionTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("sh-old-permission-").FullName;
    private readonly string _old;

    public OldPermissionTests()
    {
        _old = Path.Combine(_root, "old");
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Apaga_os_arquivos_conhecidos_e_a_pasta_vazia()
    {
        Fill(_old, [.. ElevatedCloseContract.OldFileNames]);

        Remove().ShouldBe(ElevatedCloseSetupExitCode.Done);

        Directory.Exists(_old).ShouldBeFalse();
    }

    [Fact]
    public void Sem_a_pasta_antiga_nao_ha_o_que_fazer()
    {
        Remove().ShouldBe(ElevatedCloseSetupExitCode.Done);
    }

    [Fact]
    public void O_que_nao_e_do_app_fica()
    {
        Fill(_old, "SunshineHelper.Elevated.exe", "notes.txt");
        Fill(Path.Combine(_old, "sub"), "SunshineHelper.Elevated.exe");

        Remove().ShouldBe(ElevatedCloseSetupExitCode.Done);

        Names(_old).ShouldBe(["notes.txt", @"sub", @"sub\SunshineHelper.Elevated.exe"]);
    }

    [Fact]
    public void Pasta_antiga_que_e_um_link_nao_e_seguida()
    {
        string elsewhere = Path.Combine(_root, "elsewhere");
        Fill(elsewhere, "SunshineHelper.Elevated.exe", "task.xml");
        Junction(_old, elsewhere);

        Remove().ShouldBe(ElevatedCloseSetupExitCode.UnsafeFolder);

        Names(elsewhere).ShouldBe(["SunshineHelper.Elevated.exe", "task.xml"]);
        Directory.Delete(_old);
    }

    [Fact]
    public void Link_dentro_da_pasta_antiga_para_tudo()
    {
        string elsewhere = Path.Combine(_root, "elsewhere");
        Fill(elsewhere, "important.txt");
        Fill(_old, "SunshineHelper.Elevated.exe");
        // A folder where a file of ours is expected.
        Junction(Path.Combine(_old, "task.xml"), elsewhere);

        Remove().ShouldBe(ElevatedCloseSetupExitCode.UnsafeFolder);

        Names(elsewhere).ShouldBe(["important.txt"]);
        File.Exists(Path.Combine(_old, "SunshineHelper.Elevated.exe")).ShouldBeTrue();
        Directory.Delete(Path.Combine(_old, "task.xml"));
    }

    [Fact]
    public void Arquivo_em_uso_fica_e_o_codigo_diz()
    {
        Fill(_old, "SunshineHelper.Elevated.exe");
        using var running = new FileStream(Path.Combine(_old, "SunshineHelper.Elevated.exe"), FileMode.Open, FileAccess.Read, FileShare.Read);

        Remove().ShouldBe(ElevatedCloseSetupExitCode.FileFailed);

        Directory.Exists(_old).ShouldBeTrue();
    }

    private ElevatedCloseSetupExitCode Remove() => ElevatedCloseSetupMode.RemoveOldFolder(_old);

    private static void Fill(string folder, params string[] names)
    {
        Directory.CreateDirectory(folder);
        foreach (string name in names)
        {
            File.WriteAllText(Path.Combine(folder, name), name);
        }
    }

    private static string[] Names(string folder) =>
        [.. Directory.EnumerateFileSystemEntries(folder, "*", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(folder, path)).Order(StringComparer.Ordinal)];

    /// <summary>A junction, the link any user can make without a privilege.</summary>
    private static void Junction(string link, string target)
    {
        string cmd = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "cmd.exe");
        using var process = Process.Start(new ProcessStartInfo(cmd, ["/c", "mklink", "/J", link, target])
        {
            CreateNoWindow = true,
            RedirectStandardOutput = true,
        })!;
        process.WaitForExit(10_000).ShouldBeTrue();
        new DirectoryInfo(link).Attributes.HasFlag(FileAttributes.ReparsePoint).ShouldBeTrue();
    }
}

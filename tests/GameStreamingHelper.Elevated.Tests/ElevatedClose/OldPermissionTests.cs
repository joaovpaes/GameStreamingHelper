using System.Diagnostics;
using GameStreamingHelper.Elevated.ElevatedClose;
using GameStreamingHelper.Protocol;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Elevated.Tests.ElevatedClose;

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
        // Written out, not read from the list: a name that leaves the list has to fail here.
        Fill(
            _old,
            "SunshineHelper.Elevated.exe",
            "SunshineHelper.Elevated.exe.new",
            "SunshineHelper.Trigger.exe",
            "SunshineHelper.Trigger.exe.new",
            "task.xml");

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
    public void Link_criado_enquanto_a_pasta_era_trancada_tambem_para_tudo()
    {
        // The folder was open to ordinary programs, and one of them won the race before the lock closed it.
        string elsewhere = Path.Combine(_root, "elsewhere");
        Fill(elsewhere, "important.txt");
        Fill(_old, "SunshineHelper.Elevated.exe");

        Remove(folder =>
        {
            Junction(Path.Combine(folder, "task.xml"), elsewhere);
            return true;
        }).ShouldBe(ElevatedCloseSetupExitCode.UnsafeFolder);

        Names(elsewhere).ShouldBe(["important.txt"]);
        File.Exists(Path.Combine(_old, "SunshineHelper.Elevated.exe")).ShouldBeTrue();
        Directory.Delete(Path.Combine(_old, "task.xml"));
    }

    [Fact]
    public void Pasta_que_nao_deu_para_trancar_fica_como_estava()
    {
        Fill(_old, "SunshineHelper.Elevated.exe");

        Remove(_ => false).ShouldBe(ElevatedCloseSetupExitCode.UnsafeFolder);

        Names(_old).ShouldBe(["SunshineHelper.Elevated.exe"]);
    }

    [Fact]
    public void Pasta_que_e_um_link_nem_chega_a_ser_trancada()
    {
        // Locking changes permissions, and through a link it would change those of another folder.
        string elsewhere = Path.Combine(_root, "elsewhere");
        Fill(elsewhere, "important.txt");
        Junction(_old, elsewhere);
        bool locked = false;

        Remove(_ => locked = true).ShouldBe(ElevatedCloseSetupExitCode.UnsafeFolder);

        locked.ShouldBeFalse();
        Directory.Delete(_old);
    }

    [Fact]
    public void App_antigo_morando_na_pasta_fica_inteiro()
    {
        // Unzipped there by the person: Sunshine may still start this Trigger, and without it the stream does not open.
        Fill(_old, "SunshineHelper.exe", "SunshineHelper.Trigger.exe", "SunshineHelper.Elevated.exe");
        bool locked = false;

        Remove(_ => locked = true).ShouldBe(ElevatedCloseSetupExitCode.Done);

        locked.ShouldBeFalse();
        Names(_old).ShouldBe(["SunshineHelper.Elevated.exe", "SunshineHelper.Trigger.exe", "SunshineHelper.exe"]);
    }

    [Fact]
    public void App_novo_morando_na_pasta_antiga_fica_inteiro()
    {
        Fill(_old, "GameStreamingHelper.Elevated.exe", "SunshineHelper.Trigger.exe");
        bool locked = false;

        Remove(_ => locked = true, running: Path.Combine(_old, "GameStreamingHelper.Elevated.exe")).ShouldBe(ElevatedCloseSetupExitCode.Done);

        locked.ShouldBeFalse();
        Names(_old).ShouldBe(["GameStreamingHelper.Elevated.exe", "SunshineHelper.Trigger.exe"]);
    }

    [Fact]
    public void Arquivo_em_uso_fica_os_outros_saem_e_o_codigo_diz()
    {
        Fill(_old, "SunshineHelper.Elevated.exe", "SunshineHelper.Trigger.exe", "task.xml");
        using var running = new FileStream(Path.Combine(_old, "SunshineHelper.Elevated.exe"), FileMode.Open, FileAccess.Read, FileShare.Read);

        Remove().ShouldBe(ElevatedCloseSetupExitCode.FileFailed);

        Names(_old).ShouldBe(["SunshineHelper.Elevated.exe"]);
    }

    /// <summary>The real lock (icacls) needs an administrator, so here it is a stand-in; the runner proves the real one.</summary>
    private ElevatedCloseSetupExitCode Remove(Func<string, bool>? lockFolder = null, string? running = null) =>
        ElevatedCloseSetupMode.RemoveOldFolder(_old, running ?? Path.Combine(_root, "app", "GameStreamingHelper.Elevated.exe"), lockFolder ?? (_ => true));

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

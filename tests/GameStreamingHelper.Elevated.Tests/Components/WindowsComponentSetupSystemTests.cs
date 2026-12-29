using System.Diagnostics;
using GameStreamingHelper.Elevated.Components;
using GameStreamingHelper.Protocol;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Elevated.Tests.Components;

public sealed class WindowsComponentSetupSystemTests : IDisposable
{
    private const string Sid = "S-1-5-21-1000-2000-3000-1001";

    private readonly string _folder = Directory.CreateTempSubdirectory("gsh-setup-system-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void O_instalador_so_recebe_as_variaveis_do_proprio_Windows()
    {
        var environment = WindowsComponentSetupSystem.CleanEnvironment(_folder);

        environment["TEMP"].ShouldBe(_folder);
        environment["TMP"].ShouldBe(_folder);
        environment["PATH"].Split(';').ShouldAllBe(entry => entry.StartsWith(environment["SystemRoot"], StringComparison.OrdinalIgnoreCase));
        environment.Values.ShouldAllBe(value => value.Length > 0);
        // The ones that make a program load a library, and any other of the person.
        environment.Keys.ShouldAllBe(name => !name.StartsWith("DOTNET", StringComparison.OrdinalIgnoreCase)
            && !name.StartsWith("COR", StringComparison.OrdinalIgnoreCase)
            && !name.StartsWith("__COMPAT", StringComparison.OrdinalIgnoreCase));
        foreach (string name in new[] { "SystemRoot", "ProgramFiles", "ProgramFiles(x86)", "ProgramData", "ComSpec", "APPDATA", "LOCALAPPDATA", "PUBLIC", "SystemDrive" })
        {
            environment[name].ToUpperInvariant().ShouldBe(Environment.GetEnvironmentVariable(name)!.ToUpperInvariant(), name);
        }
    }

    [Fact]
    public void Roda_ate_o_fim_sem_o_ambiente_da_pessoa()
    {
        Environment.SetEnvironmentVariable("GSH_TEST_OF_THE_PERSON", "1");
        try
        {
            // 7 when the variable is not there.
            string cmd = Path.Combine(Environment.SystemDirectory, "cmd.exe");
            new WindowsComponentSetupSystem().Run(cmd, "/c if defined GSH_TEST_OF_THE_PERSON (exit 1) else (exit 7)", _folder).ShouldBe(7);
        }
        finally
        {
            Environment.SetEnvironmentVariable("GSH_TEST_OF_THE_PERSON", null);
        }
    }

    [Fact]
    public void O_que_nao_e_programa_nao_quebra_o_auxiliar()
    {
        string file = Path.Combine(_folder, "setup.exe");
        File.WriteAllText(file, "not a program");

        new WindowsComponentSetupSystem().Run(file, "/S", _folder).ShouldBeNull();
        new WindowsComponentSetupSystem().Run(Path.Combine(_folder, "missing.exe"), "/S", _folder).ShouldBeNull();
    }

    [Fact]
    public void Pasta_com_programa_rodando_esta_em_uso()
    {
        string program = Path.Combine(_folder, "sub", "game.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(program)!);
        File.Copy(Path.Combine(Environment.SystemDirectory, "ping.exe"), program);
        File.WriteAllText(Path.Combine(_folder, "notes.txt"), "x");
        WindowsComponentSetupSystem.IsFolderInUse(_folder).ShouldBeFalse();

        using var running = Process.Start(new ProcessStartInfo(program, "-n 60 127.0.0.1") { CreateNoWindow = true, UseShellExecute = false })!;
        try
        {
            WindowsComponentSetupSystem.IsFolderInUse(_folder).ShouldBeTrue();
        }
        finally
        {
            running.Kill();
            running.WaitForExit();
        }
    }

    [Fact]
    public void Arquivo_que_nao_e_programa_nao_conta_como_em_uso()
    {
        using var open = new FileStream(Path.Combine(_folder, "Global"), FileMode.Create, FileAccess.Write, FileShare.None);

        WindowsComponentSetupSystem.IsFolderInUse(_folder).ShouldBeFalse();
    }

    [Theory]
    [InlineData("install-programs")]
    [InlineData("install-programs", Sid)]
    [InlineData("install-programs", Sid, "playnite")]
    [InlineData("install-programs", Sid, "sunshine", "--force")]
    [InlineData("Install-Programs", Sid, "sunshine")]
    [InlineData("install", Sid)]
    [InlineData()]
    public void Argumentos_diferentes_sao_recusados_antes_de_qualquer_coisa(params string[] args) =>
        ComponentSetupMode.Run(args).ShouldBe((int)ElevatedCloseSetupExitCode.BadArguments);

    [Fact]
    public void Outra_conta_ou_sem_administrador_nada_acontece() =>
        // On the runner this process is an administrator and stops at the account; on a developer's PC it is not.
        ComponentSetupMode.Run([ComponentSetupContract.Verb, Sid, "sunshine"])
            .ShouldBeOneOf((int)ElevatedCloseSetupExitCode.OtherAccount, (int)ElevatedCloseSetupExitCode.NotElevated);

    [Theory]
    [InlineData("install-programs", true)]
    [InlineData("install", false)]
    [InlineData("elevated-close", false)]
    public void So_o_verbo_exato_escolhe_o_modo(string verb, bool expected) => ComponentSetupMode.IsVerb(verb).ShouldBe(expected);
}

using GameStreamingHelper.Application.Programs;
using GameStreamingHelper.Domain.Programs;
using GameStreamingHelper.Infrastructure.Programs;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Infrastructure.Tests.Programs;

/// <summary>The fixed folder over real files (ADR 0028, section 2).</summary>
public sealed class FixedProgramFilesTests : IAsyncDisposable
{
    private const string Trigger = "GameStreamingHelper.Trigger.exe";

    private readonly string _root = Directory.CreateTempSubdirectory("gsh-fixed-").FullName;
    private readonly string _app;
    private readonly string _fixed;
    private readonly FixedProgramFiles _files;

    public FixedProgramFilesTests()
    {
        _app = Path.Combine(_root, "app");
        _fixed = Path.Combine(_root, "data", "bin");
        Directory.CreateDirectory(_app);
        _files = new FixedProgramFiles(_app, _fixed, TimeSpan.FromMilliseconds(1));
    }

    /// <summary>Windows holds a program for a moment after it ends, and the folder cannot go before that.</summary>
    public async ValueTask DisposeAsync()
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                Directory.Delete(_root, recursive: true);
                return;
            }
            catch (Exception ex) when (attempt < 100 && (ex is IOException or UnauthorizedAccessException))
            {
                await Task.Delay(100, CancellationToken.None);
            }
        }
    }

    [Fact]
    public void Sem_nada_no_lugar_nao_ha_o_que_ler_e_nada_e_criado()
    {
        _files.Look(Trigger).ShouldBe(new FixedProgramLook(null, null, null));
        _files.IsThere(Trigger).ShouldBeFalse();
        Directory.Exists(_fixed).ShouldBeFalse();
    }

    [Fact]
    public async Task Poe_o_programa_na_pasta_que_ainda_nao_existe()
    {
        BringWithTheApp("version 1");

        (await PutAsync()).ShouldBe(FixedProgramPut.Done);

        var look = _files.Look(Trigger);
        look.InPlace.ShouldBe(look.Bundled);
        _files.IsThere(Trigger).ShouldBeTrue();
        FilesInPlace().ShouldBe([Trigger]);
    }

    [Fact]
    public async Task Troca_a_versao_antiga_e_limpa_a_sobra_de_uma_troca_interrompida()
    {
        BringWithTheApp("version 2");
        Directory.CreateDirectory(_fixed);
        await File.WriteAllTextAsync(Path.Combine(_fixed, Trigger), "version 1", CancellationToken.None);
        await File.WriteAllTextAsync(Path.Combine(_fixed, Trigger + ".new"), "half a cop", CancellationToken.None);

        (await PutAsync()).ShouldBe(FixedProgramPut.Done);

        (await File.ReadAllTextAsync(Path.Combine(_fixed, Trigger), CancellationToken.None)).ShouldBe("version 2");
        FilesInPlace().ShouldBe([Trigger]);
    }

    [Fact]
    public async Task Arquivo_somente_leitura_no_zip_nao_impede_a_troca_seguinte()
    {
        BringWithTheApp("version 1");
        File.SetAttributes(Path.Combine(_app, Trigger), FileAttributes.ReadOnly);
        (await PutAsync()).ShouldBe(FixedProgramPut.Done);
        File.SetAttributes(Path.Combine(_app, Trigger), FileAttributes.Normal);

        BringWithTheApp("version 2");

        (await PutAsync()).ShouldBe(FixedProgramPut.Done);
    }

    [Fact]
    public async Task Programa_rodando_nao_e_trocado_e_continua_inteiro()
    {
        // A real program running from the fixed folder: Windows refuses to write over it.
        Directory.CreateDirectory(_fixed);
        string running = Path.Combine(_fixed, Trigger);
        File.Copy(Path.Combine(Environment.SystemDirectory, "PING.EXE"), running);
        BringWithTheApp("version 2");
        using var process = System.Diagnostics.Process.Start(
            new System.Diagnostics.ProcessStartInfo(running, "-n 60 127.0.0.1") { CreateNoWindow = true, UseShellExecute = false }).ShouldNotBeNull();
        try
        {
            string? before = _files.Look(Trigger).InPlace;

            (await PutAsync()).ShouldBe(FixedProgramPut.Busy);

            before.ShouldNotBeNull();
            _files.Look(Trigger).InPlace.ShouldBe(before);
            FilesInPlace().ShouldBe([Trigger]);
        }
        finally
        {
            process.Kill();
            await process.WaitForExitAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task Arquivo_que_mudou_no_meio_da_copia_nao_entra()
    {
        BringWithTheApp("version 1");

        (await _files.PutAsync(Trigger, new string('0', 64), CancellationToken.None)).ShouldBe(FixedProgramPut.Busy);

        FilesInPlace().ShouldBeEmpty();
    }

    [Fact]
    public void Arquivo_preso_por_outro_programa_nao_passa_por_sumido()
    {
        BringWithTheApp("version 1");
        Directory.CreateDirectory(_fixed);
        using var held = new FileStream(Path.Combine(_fixed, Trigger), FileMode.Create, FileAccess.ReadWrite, FileShare.None);

        Should.Throw<IOException>(() => _files.Look(Trigger));
    }

    [Fact]
    public async Task O_que_foi_posto_fica_anotado_e_sobrevive_ao_arquivo()
    {
        BringWithTheApp("version 1");
        string hash = _files.Look(Trigger).Bundled.ShouldNotBeNull();
        await PutAsync();
        _files.WriteDown(Trigger, hash);

        File.Delete(Path.Combine(_fixed, Trigger));

        _files.Look(Trigger).ShouldBe(new FixedProgramLook(hash, null, hash));
        FixedProgramRule.Next(hash, null, hash).ShouldBe(FixedProgramStep.StayGone);
    }

    private void BringWithTheApp(string content) => File.WriteAllText(Path.Combine(_app, Trigger), content);

    private Task<FixedProgramPut> PutAsync() =>
        _files.PutAsync(Trigger, _files.Look(Trigger).Bundled.ShouldNotBeNull(), CancellationToken.None);

    private string[] FilesInPlace() =>
        Directory.Exists(_fixed) ? [.. Directory.EnumerateFiles(_fixed).Select(path => Path.GetFileName(path))] : [];
}

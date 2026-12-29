using GameStreamingHelper.Application.Playnite;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Playnite;

public sealed class PlayniteExtensionServiceTests
{
    private const string Source = "C:\\App\\playnite-extension\\GameStreamingHelper.PlayniteBridge";
    private const string Folder = "C:\\Users\\me\\AppData\\Roaming\\Playnite";
    private const string Target = Folder + "\\Extensions\\GameStreamingHelper.PlayniteBridge";

    // The folder and the Id of the versions up to v0.2.0-rc.1 (ADR 0071, item 7).
    private const string OldTarget = Folder + "\\Extensions\\SunshineHelper.PlayniteBridge";
    private const string OldId = "SunshineHelper_PlayniteBridge";

    private readonly FakeFiles _files = new();
    private readonly PlayniteExtensionService _service;

    public PlayniteExtensionServiceTests()
    {
        _service = new PlayniteExtensionService(_files, Source);
        _files.Files[Source + "\\extension.yaml"] = Manifest("0.1.0");
        _files.Directories.Add(Folder);
        _files.Files[Folder + "\\config.json"] = "{}";
    }

    private static string Manifest(string version, string id = PlayniteExtensionService.ExtensionId) =>
        "Id: " + id + "\nName: bridge\nVersion: " + version + "\nType: Script\n";

    [Fact]
    public void Sem_pasta_nao_ha_o_que_fazer()
    {
        _service.GetState(null).ShouldBe(PlayniteExtensionState.FolderNotSet);
        _service.GetState("   ").ShouldBe(PlayniteExtensionState.FolderNotSet);
    }

    [Theory]
    [InlineData("C:\\Nao\\Existe")]
    [InlineData("relativa")]
    public void Pasta_que_nao_e_do_playnite_e_recusada(string folder)
    {
        _service.GetState(folder).ShouldBe(PlayniteExtensionState.FolderInvalid);
    }

    [Fact]
    public void Pasta_sem_config_nem_biblioteca_nao_e_do_playnite()
    {
        _files.Files.Remove(Folder + "\\config.json");

        _service.GetState(Folder).ShouldBe(PlayniteExtensionState.FolderInvalid);
    }

    [Fact]
    public void Pasta_com_a_biblioteca_basta_para_o_playnite_portatil()
    {
        _files.Files.Remove(Folder + "\\config.json");
        _files.Directories.Add(Folder + "\\library");

        _service.GetState(Folder).ShouldBe(PlayniteExtensionState.NotInstalled);
    }

    [Fact]
    public void Aceita_a_pasta_entre_aspas_e_com_espacos()
    {
        _service.GetState("  \"" + Folder + "\" ").ShouldBe(PlayniteExtensionState.NotInstalled);
    }

    [Fact]
    public void Sem_os_arquivos_da_extensao_no_app_diz_que_faltam()
    {
        _files.Files.Remove(Source + "\\extension.yaml");

        _service.GetState(Folder).ShouldBe(PlayniteExtensionState.SourceMissing);
        _service.Install(Folder).Outcome.ShouldBe(PlayniteExtensionOutcome.Refused);
    }

    [Fact]
    public void Instala_so_na_pasta_da_extensao()
    {
        var result = _service.Install(Folder);

        result.Outcome.ShouldBe(PlayniteExtensionOutcome.Done);
        result.State.ShouldBe(PlayniteExtensionState.Installed);
        _files.Replaced.ShouldBe([(Source, Target)]);
    }

    [Fact]
    public void Instala_na_pasta_dada_sem_as_aspas()
    {
        _service.Install("\"" + Folder + "\"");

        _files.Replaced.ShouldBe([(Source, Target)]);
    }

    [Fact]
    public void Versao_diferente_pede_atualizar_e_atualizar_funciona()
    {
        _files.Directories.Add(Target);
        _files.Files[Target + "\\extension.yaml"] = Manifest("0.0.9");

        _service.GetState(Folder).ShouldBe(PlayniteExtensionState.Outdated);

        var result = _service.Install(Folder);

        result.Outcome.ShouldBe(PlayniteExtensionOutcome.Done);
        _files.Replaced.ShouldHaveSingleItem();
    }

    [Fact]
    public void Mesma_versao_conta_como_instalada()
    {
        _files.Directories.Add(Target);
        _files.Files[Target + "\\extension.yaml"] = Manifest("0.1.0");

        _service.GetState(Folder).ShouldBe(PlayniteExtensionState.Installed);
    }

    [Fact]
    public void Pasta_com_o_nome_da_extensao_que_nao_e_a_nossa_nunca_e_tocada()
    {
        _files.Directories.Add(Target);
        _files.Files[Target + "\\extension.yaml"] = Manifest("1.0.0", id: "OutraCoisa");

        _service.GetState(Folder).ShouldBe(PlayniteExtensionState.NotOurs);
        _service.Install(Folder).Outcome.ShouldBe(PlayniteExtensionOutcome.Refused);
        _service.Remove(Folder).Outcome.ShouldBe(PlayniteExtensionOutcome.Refused);
        _files.Replaced.ShouldBeEmpty();
        _files.Deleted.ShouldBeEmpty();
    }

    [Fact]
    public void Pasta_com_o_nome_da_extensao_sem_manifesto_tambem_nao_e_tocada()
    {
        _files.Directories.Add(Target);

        _service.GetState(Folder).ShouldBe(PlayniteExtensionState.NotOurs);
    }

    [Fact]
    public void Remove_so_o_que_e_nosso()
    {
        _files.Directories.Add(Target);
        _files.Files[Target + "\\extension.yaml"] = Manifest("0.1.0");

        var result = _service.Remove(Folder);

        result.Outcome.ShouldBe(PlayniteExtensionOutcome.Done);
        _files.Deleted.ShouldBe([Target]);
        result.State.ShouldBe(PlayniteExtensionState.NotInstalled);
    }

    [Fact]
    public void Remover_o_que_nao_esta_instalado_e_recusado()
    {
        var result = _service.Remove(Folder);

        result.Outcome.ShouldBe(PlayniteExtensionOutcome.Refused);
        result.State.ShouldBe(PlayniteExtensionState.NotInstalled);
        _files.Deleted.ShouldBeEmpty();
    }

    [Fact]
    public void Disco_que_recusa_volta_como_falha_com_o_motivo()
    {
        _files.Throw = new UnauthorizedAccessException("sem permissão");

        var result = _service.Install(Folder);

        result.Outcome.ShouldBe(PlayniteExtensionOutcome.Failed);
        result.Error.ShouldBe("sem permissão");
    }

    [Fact]
    public void Disco_que_recusa_ao_remover_volta_como_falha()
    {
        _files.Directories.Add(Target);
        _files.Files[Target + "\\extension.yaml"] = Manifest("0.1.0");
        _files.Throw = new IOException("em uso");

        var result = _service.Remove(Folder);

        result.Outcome.ShouldBe(PlayniteExtensionOutcome.Failed);
        result.Error.ShouldBe("em uso");
    }

    [Fact]
    public void Sugere_a_pasta_do_playnite_instalado_quando_ela_existe()
    {
        _service.SuggestFolder("C:\\Users\\me\\AppData\\Roaming").ShouldBe(Folder);
        _service.SuggestFolder("C:\\Outro").ShouldBeNull();
    }

    [Fact]
    public void Valor_do_manifesto_ignora_aspas_e_espacos()
    {
        _files.Directories.Add(Target);
        _files.Files[Target + "\\extension.yaml"] = "Id: \"" + PlayniteExtensionService.ExtensionId + "\"\r\nVersion:   '0.1.0'  \r\n";

        _service.GetState(Folder).ShouldBe(PlayniteExtensionState.Installed);
    }

    [Fact]
    public void So_a_extensao_antiga_pede_atualizar_e_atualizar_troca_uma_pela_outra()
    {
        AddOld();

        _service.GetState(Folder).ShouldBe(PlayniteExtensionState.Outdated);
        var result = _service.Install(Folder);

        result.ShouldBe(new PlayniteExtensionResult(PlayniteExtensionOutcome.Done, PlayniteExtensionState.Installed));
        _files.Deleted.ShouldBe([OldTarget]);
        _files.Replaced.ShouldBe([(Source, Target)]);
    }

    [Fact]
    public void As_duas_juntas_pedem_atualizar_porque_avisariam_cada_jogo_duas_vezes()
    {
        AddNew();
        AddOld();

        _service.GetState(Folder).ShouldBe(PlayniteExtensionState.Outdated);
        _service.Install(Folder).State.ShouldBe(PlayniteExtensionState.Installed);

        _files.Deleted.ShouldBe([OldTarget]);
    }

    [Fact]
    public void Remover_tira_as_duas()
    {
        AddNew();
        AddOld();

        _service.Remove(Folder).State.ShouldBe(PlayniteExtensionState.NotInstalled);

        _files.Deleted.ShouldBe([OldTarget, Target]);
    }

    [Fact]
    public void Remover_so_com_a_antiga_tira_a_antiga()
    {
        AddOld();

        _service.Remove(Folder).ShouldBe(new PlayniteExtensionResult(PlayniteExtensionOutcome.Done, PlayniteExtensionState.NotInstalled));

        _files.Deleted.ShouldBe([OldTarget]);
    }

    [Theory]
    [InlineData("OutraCoisa")]
    [InlineData(PlayniteExtensionService.ExtensionId)]
    [InlineData(null)]
    public void Pasta_com_o_nome_antigo_que_nao_e_a_extensao_antiga_nunca_e_tocada(string? id)
    {
        _files.Directories.Add(OldTarget);
        if (id is not null)
        {
            _files.Files[OldTarget + "\\extension.yaml"] = Manifest("1.6.0", id);
        }

        _service.GetState(Folder).ShouldBe(PlayniteExtensionState.NotInstalled);
        _service.Install(Folder).State.ShouldBe(PlayniteExtensionState.Installed);
        _service.Remove(Folder).State.ShouldBe(PlayniteExtensionState.NotInstalled);

        _files.Deleted.ShouldBe([Target]);
    }

    [Fact]
    public void Antiga_em_uso_pelo_Playnite_nao_deixa_a_troca_pela_metade()
    {
        AddOld();
        _files.Throw = new IOException("em uso");

        _service.Install(Folder).Outcome.ShouldBe(PlayniteExtensionOutcome.Failed);

        _files.Replaced.ShouldBeEmpty();
        _service.GetState(Folder).ShouldBe(PlayniteExtensionState.Outdated);
    }

    [Fact]
    public void Antiga_sem_os_arquivos_da_nova_no_app_diz_que_faltam()
    {
        AddOld();
        _files.Files.Remove(Source + "\\extension.yaml");

        _service.GetState(Folder).ShouldBe(PlayniteExtensionState.SourceMissing);
        _service.Install(Folder).Outcome.ShouldBe(PlayniteExtensionOutcome.Refused);
        _files.Deleted.ShouldBeEmpty();
    }

    private void AddNew()
    {
        _files.Directories.Add(Target);
        _files.Files[Target + "\\extension.yaml"] = Manifest("0.1.0");
    }

    private void AddOld()
    {
        _files.Directories.Add(OldTarget);
        _files.Files[OldTarget + "\\extension.yaml"] = Manifest("1.6.0", OldId);
    }

    // Playnite stays in the tray after its window closes, and then the person does not know that it is what holds the files.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Quando_falha_diz_se_o_playnite_esta_aberto(bool open)
    {
        _files.Directories.Add(OldTarget);
        _files.Files[OldTarget + "\\extension.yaml"] = Manifest("1.6.0", OldId);
        _files.Throw = new UnauthorizedAccessException("denied");
        _files.PlayniteOpen = open;

        foreach (PlayniteExtensionResult result in new[] { _service.Install(Folder), _service.Remove(Folder) })
        {
            result.Outcome.ShouldBe(PlayniteExtensionOutcome.Failed);
            result.PlayniteOpen.ShouldBe(open);
        }
    }

    [Fact]
    public void Disco_cheio_nao_e_culpa_do_playnite_aberto()
    {
        _files.Throw = new IOException("full", unchecked((int)0x80070070));
        _files.PlayniteOpen = true;

        PlayniteExtensionResult result = _service.Install(Folder);

        result.CauseKey.ShouldBe("Cause.DiskFull");
        result.PlayniteOpen.ShouldBeFalse();
    }

    [Fact]
    public void Com_o_playnite_aberto_instalar_pela_primeira_vez_funciona()
    {
        _files.PlayniteOpen = true;

        _service.Install(Folder).ShouldBe(new PlayniteExtensionResult(PlayniteExtensionOutcome.Done, PlayniteExtensionState.Installed));
    }

    // E5f: the assistant installs Playnite, which only makes its data folder when it opens.
    [Fact]
    public void Num_playnite_que_nunca_abriu_a_extensao_ja_fica_esperando()
    {
        _files.Directories.Clear();
        _files.Files.Remove(Folder + "\\config.json");

        (PlayniteExtensionResult result, string? folder) = _service.InstallBeforeFirstRun("C:\\Users\\me\\AppData\\Roaming");

        _files.Replaced.ShouldBe([(Source, Target)]);
        folder.ShouldBe(Folder);

        // Windows makes the folders above along with it.
        _files.Directories.Add(Folder);
        result.Outcome.ShouldBe(PlayniteExtensionOutcome.Done);
        _service.GetState(Folder).ShouldBe(PlayniteExtensionState.Installed);
        _service.SuggestFolder("C:\\Users\\me\\AppData\\Roaming").ShouldBe(Folder);
    }

    [Fact]
    public void Num_playnite_que_ja_abriu_e_a_instalacao_de_sempre()
    {
        _service.InstallBeforeFirstRun("C:\\Users\\me\\AppData\\Roaming").Folder.ShouldBe(Folder);
        _service.GetState(Folder).ShouldBe(PlayniteExtensionState.Installed);
    }

    [Fact]
    public void Antes_da_primeira_vez_tambem_ha_o_que_recusar()
    {
        _files.Files.Remove(Folder + "\\config.json");
        _files.Directories.Add(Target);
        _files.Files[Target + "\\extension.yaml"] = Manifest("0.1.0", "Other");
        _service.InstallBeforeFirstRun("C:\\Users\\me\\AppData\\Roaming").Folder.ShouldBeNull("it is not this extension");

        _files.Directories.Remove(Target);
        _files.Files.Remove(Target + "\\extension.yaml");
        _files.Throw = new UnauthorizedAccessException();
        var (failed, folder) = _service.InstallBeforeFirstRun("C:\\Users\\me\\AppData\\Roaming");
        (failed.Outcome, folder).ShouldBe((PlayniteExtensionOutcome.Failed, null));

        _files.Throw = null;
        _files.Files.Remove(Source + "\\extension.yaml");
        _service.InstallBeforeFirstRun("C:\\Users\\me\\AppData\\Roaming").Result.State.ShouldBe(PlayniteExtensionState.SourceMissing);
        _files.Replaced.ShouldBeEmpty();
    }

    private sealed class FakeFiles : IPlayniteFiles
    {
        public bool PlayniteOpen { get; set; }

        public bool IsPlayniteOpen() => PlayniteOpen;

        public HashSet<string> Directories { get; } = new(StringComparer.OrdinalIgnoreCase);

        public Dictionary<string, string> Files { get; } = new(StringComparer.OrdinalIgnoreCase);

        public List<(string Source, string Destination)> Replaced { get; } = [];

        public List<string> Deleted { get; } = [];

        public Exception? Throw { get; set; }

        public bool DirectoryExists(string path) => Directories.Contains(path);

        public bool FileExists(string path) => Files.ContainsKey(path);

        public string? ReadText(string path) => Files.TryGetValue(path, out string? text) ? text : null;

        public void ReplaceDirectory(string source, string destination)
        {
            if (Throw is not null)
            {
                throw Throw;
            }

            Replaced.Add((source, destination));
            Directories.Add(destination);
            Files[destination + "\\extension.yaml"] = Files[source + "\\extension.yaml"];
        }

        public void DeleteDirectory(string path)
        {
            if (Throw is not null)
            {
                throw Throw;
            }

            Deleted.Add(path);
            Directories.Remove(path);
            Files.Remove(path + "\\extension.yaml");
        }
    }
}

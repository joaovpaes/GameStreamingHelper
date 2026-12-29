using GameStreamingHelper.Infrastructure.Startup;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Infrastructure.Tests.Startup;

/// <summary>Whether a copy of the app came from the installer (ADR 0028, section 1).</summary>
public sealed class InstalledCopyTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("gsh-installed-").FullName;

    private string AppFolder => Path.Combine(_root, "current");

    public InstalledCopyTests() => Directory.CreateDirectory(AppFolder);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(false, false, false)] // the zip
    [InlineData(true, false, false)] // the zip, unpacked beside the updater of another program
    [InlineData(false, true, false)] // the folder copied out of the installed app
    public void So_e_instalada_com_o_atualizador_ao_lado_e_a_marca_do_pacote(bool updater, bool mark, bool installed)
    {
        if (updater)
        {
            File.WriteAllText(Path.Combine(_root, "Update.exe"), string.Empty);
        }

        if (mark)
        {
            File.WriteAllText(Path.Combine(AppFolder, "sq.version"), string.Empty);
        }

        InstalledCopy.IsAt(AppFolder).ShouldBe(installed);
        InstalledCopy.IsAt(AppFolder + Path.DirectorySeparatorChar).ShouldBe(installed);
    }
}

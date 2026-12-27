using System.Reflection;
using GameStreamingHelper.Application.Overlay;
using GameStreamingHelper.Domain.Session;
using GameStreamingHelper.Infrastructure.Overlay;
using GameStreamingHelper.Protocol;
using NetArchTest.Rules;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.App.Tests.Architecture;

/// <summary>
/// The layers of docs/adr/0002-arquitetura-do-nucleo.md (ROADMAP Q1): Domain ← Application ←
/// Infrastructure and App, with the pipe contract (Protocol) shared. A reference the other way, or
/// to WPF, WinForms or the Windows API from the two platform-neutral layers, fails here.
/// NetArchTest matches a namespace as a prefix with no dot handling, so "GameStreamingHelper.App" would
/// also match "GameStreamingHelper.Application": the App layer is checked through the references between
/// assemblies instead (what the compiler really links).
/// </summary>
public sealed class LayerTests
{
    private const string Domain = "GameStreamingHelper.Domain";
    private const string Application = "GameStreamingHelper.Application";
    private const string Infrastructure = "GameStreamingHelper.Infrastructure";

    private static readonly string[] _windowsOnly = ["System.Windows", "Windows.Win32", "Microsoft.Win32"];

    [Fact]
    public void Dominio_nao_depende_de_nenhuma_outra_camada_nem_do_Windows()
    {
        var assembly = typeof(SessionSnapshot).Assembly;

        Check(assembly, [Application, Infrastructure, "GameStreamingHelper.Protocol", .. _windowsOnly]);
        NoReferenceTo(assembly, "GameStreamingHelper.App", "PresentationFramework", "System.Windows.Forms");
    }

    [Fact]
    public void Aplicacao_so_depende_do_Dominio_e_do_Protocolo_e_nao_do_Windows()
    {
        var assembly = typeof(OverlayFreeze).Assembly;

        Check(assembly, [Infrastructure, .. _windowsOnly]);
        NoReferenceTo(assembly, "GameStreamingHelper.Infrastructure", "GameStreamingHelper.App", "PresentationFramework", "System.Windows.Forms");
    }

    [Fact]
    public void Protocolo_nao_depende_de_nenhuma_camada()
    {
        var assembly = typeof(TriggerRequest).Assembly;

        Check(assembly, [Domain, Application, Infrastructure]);
        NoReferenceTo(assembly, "GameStreamingHelper.App");
    }

    [Fact]
    public void Infraestrutura_nao_depende_do_app_nem_do_WPF()
    {
        var assembly = typeof(WindowsForegroundFocus).Assembly;

        NoReferenceTo(assembly, "GameStreamingHelper.App", "PresentationFramework", "System.Windows.Forms");
    }

    private static void Check(Assembly assembly, string[] forbidden)
    {
        var result = Types.InAssembly(assembly).ShouldNot().HaveDependencyOnAny(forbidden).GetResult();

        string offenders = result.FailingTypeNames is { } names ? string.Join(", ", names) : string.Empty;
        result.IsSuccessful.ShouldBeTrue("Types with a forbidden reference: " + offenders);
    }

    private static void NoReferenceTo(Assembly assembly, params string[] forbidden)
    {
        var references = assembly.GetReferencedAssemblies().Select(name => name.Name).ToList();

        foreach (string name in forbidden)
        {
            references.ShouldNotContain(name, assembly.GetName().Name + " references " + name);
        }
    }
}

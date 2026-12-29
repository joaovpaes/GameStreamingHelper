using GameStreamingHelper.Application.Updates;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Updates;

/// <summary>The "Updates" row always offers one step, the next one (ADR 0028, section 3).</summary>
public class AppUpdateRowTests
{
    private static readonly AppUpdate _found = new("0.3.1", 500_000, Downloaded: false);

    [Theory]
    [InlineData(AppUpdateStep.None, AppUpdateAction.Look, true)]
    [InlineData(AppUpdateStep.Looking, AppUpdateAction.Look, false)]
    [InlineData(AppUpdateStep.UpToDate, AppUpdateAction.Look, true)]
    [InlineData(AppUpdateStep.Available, AppUpdateAction.Download, true)]
    [InlineData(AppUpdateStep.Downloading, AppUpdateAction.Download, false)]
    [InlineData(AppUpdateStep.Downloaded, AppUpdateAction.Install, true)]
    [InlineData(AppUpdateStep.Installing, AppUpdateAction.Install, false)]
    public void Cada_etapa_tem_a_sua_frase_e_o_passo_seguinte(AppUpdateStep step, AppUpdateAction action, bool canClick) =>
        AppUpdateRow.For(new AppUpdateState(step, _found)).ShouldBe(new AppUpdateRow(step.ToString(), action, canClick));

    [Theory]
    [InlineData(AppUpdateStep.None, AppUpdateProblem.LookFailed, AppUpdateAction.Look)]
    [InlineData(AppUpdateStep.Available, AppUpdateProblem.DownloadFailed, AppUpdateAction.Download)]
    [InlineData(AppUpdateStep.Downloaded, AppUpdateProblem.NotInstalled, AppUpdateAction.Install)]
    [InlineData(AppUpdateStep.Available, AppUpdateProblem.StreamOn, AppUpdateAction.Download)]
    public void Problema_toma_o_lugar_da_frase_e_deixa_tentar_de_novo(AppUpdateStep step, AppUpdateProblem problem, AppUpdateAction action) =>
        AppUpdateRow.For(new AppUpdateState(step, _found, Problem: problem)).ShouldBe(new AppUpdateRow(problem.ToString(), action, CanClick: true));
}

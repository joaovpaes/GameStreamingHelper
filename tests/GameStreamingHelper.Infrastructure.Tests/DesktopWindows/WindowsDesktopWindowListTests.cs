using System.Diagnostics;
using GameStreamingHelper.Infrastructure.DesktopWindows;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Infrastructure.Tests.DesktopWindows;

/// <summary>The window list reads only; these tests never touch a window that is not theirs.</summary>
public class WindowsDesktopWindowListTests
{
    /// <summary>A real one, out of the screen, whose program sleeps. Windows takes about 5 s to give up on it.</summary>
    [Fact]
    public async Task A_window_that_stopped_answering_is_told_apart()
    {
        string title = "sh stuck " + Guid.NewGuid().ToString("N");
        string script = "Add-Type -AssemblyName System.Windows.Forms; $form = New-Object System.Windows.Forms.Form -Property "
            + $"@{{ Text = '{title}'; StartPosition = 'Manual'; Left = -9000; Top = -9000 }}; "
            + "$form.Show(); 1..100 | ForEach-Object { [System.Windows.Forms.Application]::DoEvents(); [System.Threading.Thread]::Sleep(20) }; "
            + "[System.Threading.Thread]::Sleep(120000)";
        using var program = Process.Start(new ProcessStartInfo("powershell.exe") { CreateNoWindow = true, ArgumentList = { "-NoProfile", "-Command", script } })!;
        try
        {
            (await SeenAsync(title, notResponding: false)).ShouldBeTrue("it answered at first");
            (await SeenAsync(title, notResponding: true)).ShouldBeTrue("and then it stopped");
        }
        finally
        {
            program.Kill(entireProcessTree: true);
        }
    }

    private static async Task<bool> SeenAsync(string title, bool notResponding)
    {
        var list = new WindowsDesktopWindowList();
        var limit = Stopwatch.StartNew();
        while (limit.Elapsed < TimeSpan.FromSeconds(60))
        {
            if (list.List().Any(window => window.Title == title && window.NotResponding == notResponding))
            {
                return true;
            }

            await Task.Delay(100, TestContext.Current.CancellationToken);
        }

        return false;
    }

    [Fact]
    public void Listar_nao_falha_nao_traz_o_proprio_processo_e_so_janelas_com_titulo()
    {
        var windows = new WindowsDesktopWindowList().List();

        windows.ShouldAllBe(w => !string.IsNullOrWhiteSpace(w.Title));
        windows.Select(w => w.Handle).Distinct().Count().ShouldBe(windows.Count);
    }

    [Theory]
    [InlineData(@"C:\Windows\System32\cmd.exe", true)]
    [InlineData(@"c:\WINDOWS\explorer.exe", true)]
    [InlineData(@"C:\WindowsApps\tool.exe", false)]
    [InlineData(@"C:\Program Files\Tool\tool.exe", false)]
    [InlineData(@"D:\Windows\tool.exe", false)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Diz_se_o_arquivo_do_programa_esta_na_pasta_do_Windows(string? path, bool? expected)
    {
        WindowsDesktopWindowList.IsInFolder(path, @"C:\Windows").ShouldBe(expected);
        WindowsDesktopWindowList.IsInFolder(path, @"C:\Windows\").ShouldBe(expected);
    }

    [Fact]
    public void Pasta_do_Windows_desconhecida_nao_vira_resposta()
    {
        WindowsDesktopWindowList.IsInFolder(@"C:\Tool\tool.exe", "").ShouldBeNull();
    }

    [Theory]
    [InlineData("Ghost", "dwm", true)]
    [InlineData("Ghost", "DWM", true)]
    [InlineData("Ghost", "game", false)] // A program may name its own window that way.
    [InlineData("Ghost", null, false)]
    [InlineData("Chrome_WidgetWin_1", "dwm", false)]
    [InlineData("", "dwm", false)]
    public void Reconhece_a_copia_que_o_Windows_poe_no_lugar_da_janela_travada(string windowClass, string? program, bool expected)
    {
        WindowsDesktopWindowList.IsFrozenCopy(windowClass, program).ShouldBe(expected);
    }

    [Fact]
    public void Restaurar_uma_janela_que_nao_existe_nao_faz_nada()
    {
        WindowsDesktopWindowList.Restore(nint.Zero).ShouldBeFalse();
        WindowsDesktopWindowList.Restore(0x7FFF_FFF0).ShouldBeFalse();
    }
}

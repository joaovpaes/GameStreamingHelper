using GameStreamingHelper.Protocol;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Sunshine;

/// <summary>E52a: <c>sunshine.conf</c> read as Sunshine reads it, and changed without touching the rest (ADR 0027).</summary>
public sealed class SunshineOptionsTests
{
    [Theory]
    [InlineData("a = 1", "1")]
    [InlineData("  a=1", "1")]
    [InlineData("a\t=\t1", "1")]
    [InlineData("b = 2\r\na = 1\r\n", "1")]
    [InlineData("a = 1 # um comentario", "1 ")]
    // The first one counts, not the last.
    [InlineData("a = 1\na = 2", "1")]
    [InlineData("a =  \na = 2", "  ")]
    [InlineData("# a = 0\na = 1", "1")]
    [InlineData("a = x = y", "x = y")]
    [InlineData("b = [1,\na = 2]\na = 1", "1")]
    [InlineData("a = [1,\n  [2], 3] # fim", "[1,\n  [2], 3]")]
    [InlineData("a = [1, # um\n 2]", "[1, \n 2]")]
    [InlineData("a = [1,\nb = 2", "[1,\nb = 2")]
    public void Le_o_valor_que_o_Sunshine_usaria(string conf, string expected) => SunshineOptions.Find(conf, "a")!.Value.ShouldBe(expected);

    [Theory]
    [InlineData("")]
    [InlineData("\r\n\n  \n")]
    [InlineData("a")]
    [InlineData("a =")]
    [InlineData("= 1")]
    [InlineData("#a = 1")]
    [InlineData("A = 1")]
    [InlineData("ab = 1")]
    public void O_que_o_Sunshine_ignora_nao_e_opcao(string conf) => SunshineOptions.Find(conf, "a").ShouldBeNull();

    [Theory]
    [InlineData("a = 1", "a = 9")]
    [InlineData("b = 2\r\n  a=1   # por isto\r\nc = 3\r\n", "b = 2\r\n  a=9   # por isto\r\nc = 3\r\n")]
    [InlineData("a = 1\na = 2\n", "a = 9\na = 2\n")]
    [InlineData("a = [1,\n2] # x\nb = 1", "a = 9 # x\nb = 1")]
    public void Troca_so_o_valor(string conf, string expected) => SunshineOptions.Set(conf, "a", "9").ShouldBe(expected);

    [Theory]
    [InlineData("a = 1", "")]
    [InlineData("b = 2\r\n  a=1   # por isto\r\nc = 3\r\n", "b = 2\r\nc = 3\r\n")]
    [InlineData("b = 2\na = 1\n", "b = 2\n")]
    [InlineData("a = [1,\n2] # x\nb = 1", "b = 1")]
    // The first one counts; the other one does from now on.
    [InlineData("a = 1\na = 2\n", "a = 2\n")]
    [InlineData("b = 1\n", "b = 1\n")]
    public void Tira_so_a_linha_da_opcao(string conf, string expected) => SunshineOptions.Remove(conf, "a").ShouldBe(expected);

    [Theory]
    [InlineData("", "a = 9\n")]
    [InlineData("b = 1", "b = 1\na = 9\n")]
    [InlineData("b = 1\n", "b = 1\na = 9\n")]
    [InlineData("b = 1\r\nc = 2", "b = 1\r\nc = 2\r\na = 9\r\n")]
    public void Opcao_que_falta_entra_no_fim(string conf, string expected)
    {
        string changed = SunshineOptions.Set(conf, "a", "9");

        changed.ShouldBe(expected);
        SunshineOptions.Find(changed, "a")!.Value.ShouldBe("9");
    }
}

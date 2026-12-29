using GameStreamingHelper.Domain.Monitoring;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Domain.Tests.Monitoring;

/// <summary>S-VALOR-AMD (ADR 0027): the video settings for an AMD card are only recommended when Sunshine uses one.</summary>
public sealed class SunshineEncoderRuleTests
{
    private const string Amd = "[2026-12-29 14:41:58.627]: Info: Found H.264 encoder: h264_amf [amdvce]";
    private const string Nvidia = "[2026-12-29 14:41:58.627]: Info: Found H.264 encoder: h264_nvenc [nvenc]";

    [Fact]
    public void Diz_quando_o_Sunshine_usa_o_codificador_da_AMD()
    {
        SunshineEncoderRule.IsAmd(["Trying encoder [nvenc]", Amd + "\r", "[...]: Info: Found HEVC encoder: hevc_amf [amdvce]"]).ShouldBeTrue();
        SunshineEncoderRule.IsAmd([Nvidia]).ShouldBeFalse();
    }

    // It tries them all: only the one it found counts.
    [Fact]
    public void Ter_tentado_o_da_AMD_nao_basta() =>
        SunshineEncoderRule.IsAmd(["Info: Trying encoder [amdvce]", "Info: Encoder [amdvce] is not supported on this GPU"]).ShouldBeFalse();

    [Fact]
    public void Vale_o_ultimo_que_ele_achou()
    {
        SunshineEncoderRule.IsAmd([Amd, Nvidia]).ShouldBeFalse();
        SunshineEncoderRule.IsAmd([Nvidia, Amd]).ShouldBeTrue();
        SunshineEncoderRule.IsAmd([]).ShouldBeFalse();
    }

    // E5b: the Health screen warns when it is the processor that makes the video.
    [Fact]
    public void Diz_o_nome_do_codificador_em_uso()
    {
        SunshineEncoderRule.EncoderOf([Amd, Nvidia]).ShouldBe("nvenc");
        SunshineEncoderRule.EncoderOf(["Info: Found H.264 encoder: libx264 [software]\r"]).ShouldBe("software");
        SunshineEncoderRule.EncoderOf(["Info: Trying encoder [amdvce]"]).ShouldBeNull();
    }
}

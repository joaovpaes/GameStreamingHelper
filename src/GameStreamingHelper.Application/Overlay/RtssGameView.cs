namespace GameStreamingHelper.Application.Overlay;

/// <summary>
/// What RTSS keeps about one program in its shared memory. Only for the log: with the statistics on and nothing on screen, it tells a
/// game RTSS never reached from one it reached and stopped drawing in (D-TELEMETRIA-SOME-TROCA-JOGO).
/// </summary>
/// <param name="Found">RTSS has an entry for the program.</param>
/// <param name="Api">How the program draws, as RTSS numbers it (RTSS SDK, <c>APPFLAG_*</c>); 0 = it has not seen it draw.</param>
/// <param name="FramesPerSecond">The last measure; null when there is none.</param>
/// <param name="Age">How long ago that measure ended; null when there is none.</param>
public sealed record RtssGameView(bool Found, int Api = 0, double? FramesPerSecond = null, TimeSpan? Age = null)
{
    private static readonly string[] _apis =
        ["none", "OpenGL", "DirectDraw", "Direct3D 8", "Direct3D 9", "Direct3D 9Ex", "Direct3D 10", "Direct3D 11", "Direct3D 12", "Direct3D 12 AFR", "Vulkan"];

    public string Describe()
    {
        if (!Found)
        {
            return "RTSS is not in the game";
        }

        if (Api == 0)
        {
            return "RTSS is in the game, but has not seen it draw";
        }

        string api = Api < _apis.Length ? _apis[Api] : "API " + Api.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return FramesPerSecond is { } frames && Age is { } age
            ? string.Create(System.Globalization.CultureInfo.InvariantCulture, $"RTSS is in the game ({api}), {frames:F0} FPS measured {(long)age.TotalMilliseconds} ms ago")
            : $"RTSS is in the game ({api}), with no frame measured";
    }
}

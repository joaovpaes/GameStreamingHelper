using GameStreamingHelper.Elevated.Components;
using GameStreamingHelper.Elevated.Sunshine;
using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.Elevated.Setup;

/// <summary>
/// The <c>set-up-pc</c> mode of the auxiliary (docs/adr/0017-fechar-jogo-de-administrador.md, section 13). The app starts it through UAC when the
/// person clicks "Apply" in the assistant; the scheduled task can never reach it, because it always passes <c>elevated-close</c> first.
/// </summary>
internal static class PcSetupMode
{
    public static bool IsVerb(string verb) => string.Equals(verb, PcSetupContract.Verb, StringComparison.Ordinal);

    public static int Run(string[] args)
    {
        try
        {
            if (args.Length == 0 || !IsVerb(args[0]) || PcSetupContract.Read(args[1..]) is not { } order)
            {
                return (int)ElevatedCloseSetupExitCode.BadArguments;
            }

            if (ElevatedCaller.Refuse(order.Sid) is { } refused)
            {
                return (int)refused;
            }

            return new PcSetup(ComponentSetupMode.Setup().Install, SunshineSetupMode.IsAnyThere, SunshineSetupMode.Changer).Run(order);
        }
        catch (Exception)
        {
            // Any failure means "stop here"; the exit code reports it, and the app looks at what is on the PC.
            return (int)ElevatedCloseSetupExitCode.UnexpectedError;
        }
    }
}

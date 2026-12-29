using System.Diagnostics;
using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.Elevated;

/// <summary>The program that waits while something is streamed (docs/adr/0062-porteiro-da-transmissao-playnite-ja-aberto.md): with it
/// running, nothing that would end a stream is done (P1).</summary>
internal static class StreamGate
{
    public static bool IsRunning()
    {
        Process[] gates = Process.GetProcessesByName(ComponentSetupContract.GateProcessName);
        foreach (Process gate in gates)
        {
            gate.Dispose();
        }

        return gates.Length > 0;
    }
}

using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace GameStreamingHelper.Infrastructure.CloseGame;

/// <summary>
/// Who started whom, read from a Toolhelp snapshot of the process list. .NET has no call for
/// a process's parent, and the close-game action needs it to see whether the game started a
/// program that must not be ended with it (docs/adr/0016-fechar-jogo-pelo-controle.md).
/// </summary>
internal static partial class ProcessTree
{
    private const uint SnapProcess = 0x00000002;

    /// <summary>The PIDs of every process started by <paramref name="rootId"/>, children and
    /// their children (the root itself is not included). Empty when the snapshot fails.</summary>
    public static IReadOnlyList<int> DescendantsOf(int rootId)
    {
        var childrenOf = new Dictionary<int, List<int>>();
        using SafeFileHandle snapshot = CreateToolhelp32Snapshot(SnapProcess, 0);
        if (snapshot.IsInvalid)
        {
            return [];
        }

        var entry = new ProcessEntry { Size = (uint)Marshal.SizeOf<ProcessEntry>() };
        bool more = Process32FirstW(snapshot, ref entry);
        while (more)
        {
            int parent = (int)entry.ParentProcessId;
            if (!childrenOf.TryGetValue(parent, out List<int>? list))
            {
                list = [];
                childrenOf[parent] = list;
            }

            list.Add((int)entry.ProcessId);
            more = Process32NextW(snapshot, ref entry);
        }

        var result = new List<int>();
        var seen = new HashSet<int> { rootId };
        var queue = new Queue<int>();
        queue.Enqueue(rootId);
        while (queue.Count > 0)
        {
            int current = queue.Dequeue();
            if (!childrenOf.TryGetValue(current, out List<int>? children))
            {
                continue;
            }

            foreach (int child in children)
            {
                // The seen set also stops a loop made by a recycled PID.
                if (seen.Add(child))
                {
                    result.Add(child);
                    queue.Enqueue(child);
                }
            }
        }

        return result;
    }

    /// <summary>Every process now: its parent id and its executable name without <c>.exe</c>.
    /// Empty when the snapshot fails.</summary>
    public static unsafe IReadOnlyDictionary<int, (int ParentId, string Name)> ReadAll()
    {
        var all = new Dictionary<int, (int ParentId, string Name)>();
        using SafeFileHandle snapshot = CreateToolhelp32Snapshot(SnapProcess, 0);
        if (snapshot.IsInvalid)
        {
            return all;
        }

        var entry = new ProcessEntry { Size = (uint)Marshal.SizeOf<ProcessEntry>() };
        bool more = Process32FirstW(snapshot, ref entry);
        while (more)
        {
            string name = new(entry.ExeFile);
            if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                name = name[..^4];
            }

            all[(int)entry.ProcessId] = ((int)entry.ParentProcessId, name);
            more = Process32NextW(snapshot, ref entry);
        }

        return all;
    }

    [LibraryImport("kernel32.dll")]
    private static partial SafeFileHandle CreateToolhelp32Snapshot(uint flags, uint processId);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool Process32FirstW(SafeFileHandle snapshot, ref ProcessEntry entry);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool Process32NextW(SafeFileHandle snapshot, ref ProcessEntry entry);

    /// <summary>PROCESSENTRY32W. Only the process and parent ids are read; the rest keeps
    /// the layout right.</summary>
#pragma warning disable CS0649 // Fields the native call fills in; only some are read.
    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct ProcessEntry
    {
        public uint Size;
        public uint Usage;
        public uint ProcessId;
        public nuint DefaultHeapId;
        public uint ModuleId;
        public uint Threads;
        public uint ParentProcessId;
        public int PriorityClassBase;
        public uint Flags;
        public fixed char ExeFile[260];
    }
#pragma warning restore CS0649
}

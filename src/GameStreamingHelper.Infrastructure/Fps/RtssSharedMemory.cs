using System.IO.MemoryMappedFiles;
using GameStreamingHelper.Application.Overlay;

namespace GameStreamingHelper.Infrastructure.Fps;

/// <summary>
/// Reads, and only reads, what RTSS publishes about each program it is in (RTSS SDK, <c>RTSSSharedMemory.h</c>, version 2): a header of
/// 32-bit numbers (signature, version, size of an entry, where the list starts, how many) and, in each entry, the process id at 0, the
/// flags at 264 and the last measure at 268 (start, end and frames).
/// </summary>
public static class RtssSharedMemory
{
    public const string Name = "RTSSSharedMemoryV2";

    private const uint Signature = 0x52545353; // "RTSS"; 0xDEAD while RTSS is closing.
    private const uint ApiMask = 0xFFFF;
    private const int EntryHead = 280;

    /// <summary>Null when the memory is not there or is not in the known format.</summary>
    /// <param name="processId">The program to look for.</param>
    /// <param name="now">The Windows tick count, which RTSS's times follow.</param>
    /// <param name="name">Another name only in tests.</param>
    public static RtssGameView? See(int processId, uint now, string name = Name)
    {
        try
        {
            using MemoryMappedFile file = MemoryMappedFile.OpenExisting(name, MemoryMappedFileRights.Read);
            using MemoryMappedViewAccessor memory = file.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read);
            return Find(memory, processId, now);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static RtssGameView? Find(MemoryMappedViewAccessor memory, int processId, uint now)
    {
        if (memory.Capacity < 20 || memory.ReadUInt32(0) != Signature || memory.ReadUInt32(4) >> 16 != 2)
        {
            return null;
        }

        long size = memory.ReadUInt32(8);
        long start = memory.ReadUInt32(12);
        long count = memory.ReadUInt32(16);
        if (size < EntryHead || start + (size * count) > memory.Capacity)
        {
            return null;
        }

        for (long entry = start; entry < start + (size * count); entry += size)
        {
            if (memory.ReadUInt32(entry) != (uint)processId)
            {
                continue;
            }

            int api = (int)(memory.ReadUInt32(entry + 264) & ApiMask);
            uint from = memory.ReadUInt32(entry + 268);
            uint to = memory.ReadUInt32(entry + 272);
            uint frames = memory.ReadUInt32(entry + 276);
            return from == 0 || to == from
                ? new RtssGameView(true, api)
                : new RtssGameView(true, api, 1000.0 * frames / unchecked(to - from), TimeSpan.FromMilliseconds(unchecked(now - to)));
        }

        return new RtssGameView(false);
    }
}

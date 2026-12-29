namespace GameStreamingHelper.Application.Programs;

/// <summary>What is known of one program, as hashes of the content; null for what is not there.</summary>
/// <param name="Bundled">The one that came with the app.</param>
/// <param name="InPlace">The one in the fixed folder.</param>
/// <param name="LastPut">The one the app put there the last time.</param>
public sealed record FixedProgramLook(string? Bundled, string? InPlace, string? LastPut);

public enum FixedProgramPut
{
    Done,

    /// <summary>It is running, or another program holds it. The one that was there stays whole.</summary>
    Busy,

    /// <summary>The antivirus did not let it in.</summary>
    Refused,
}

/// <summary>The files of the fixed folder (docs/adr/0028-instalador-e-atualizacao-com-velopack.md, section 2). A file is named without
/// its folder.</summary>
public interface IFixedPrograms
{
    /// <summary>Where the app is, with the programs that came along.</summary>
    string AppFolder { get; }

    string FixedFolder { get; }

    /// <summary>Whether the fixed folder has the file. It is not opened.</summary>
    bool IsThere(string file);

    /// <summary>Throws <see cref="IOException"/> or <see cref="UnauthorizedAccessException"/> when a file is there and cannot be read.</summary>
    FixedProgramLook Look(string file);

    /// <summary>Puts the one that came with the app in the fixed folder, whole or not at all.</summary>
    /// <param name="hash">What it must contain.</param>
    Task<FixedProgramPut> PutAsync(string file, string hash, CancellationToken cancellationToken);

    /// <summary>Keeps what is in place now, for <see cref="FixedProgramLook.LastPut"/>.</summary>
    void WriteDown(string file, string hash);
}

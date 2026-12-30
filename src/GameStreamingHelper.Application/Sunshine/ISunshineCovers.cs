using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.Application.Sunshine;

/// <summary>The pictures Sunshine sends to Moonlight for the applications the app makes (<see cref="SunshineCovers"/>).</summary>
public interface ISunshineCovers
{
    /// <summary>Puts the ones the app comes with where Sunshine reads them. One that is right is not written again. Throws
    /// <see cref="IOException"/> or <see cref="UnauthorizedAccessException"/>.</summary>
    void Put();

    /// <summary>The picture of the person that is there, the newest one; none when there is none.</summary>
    SunshineParts FindOwn();

    /// <summary>Makes a cover out of a picture the person chose.</summary>
    /// <param name="path">The picture.</param>
    /// <param name="current">The cover in use, which stays as it is: only another path is new to Moonlight.</param>
    /// <returns>Which cover it became; none when the picture cannot be used.</returns>
    SunshineParts Take(string path, SunshineParts current);

    /// <summary>Keeps a copy, as it is, of the picture Sunshine uses today, so that the person can come back to it.</summary>
    /// <param name="path">What is written in Sunshine.</param>
    void Keep(string path);
}

namespace GameStreamingHelper.Application.Sunshine;

/// <summary>The pictures Sunshine sends to Moonlight for the applications the app makes (<see cref="Protocol.SunshineCovers"/>).</summary>
public interface ISunshineCovers
{
    /// <summary>Puts the ones the app comes with where Sunshine reads them. One that is right is not written again. Throws
    /// <see cref="IOException"/> or <see cref="UnauthorizedAccessException"/>.</summary>
    void Put();
}

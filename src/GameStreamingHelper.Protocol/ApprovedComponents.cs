using System.Security.Cryptography;

namespace GameStreamingHelper.Protocol;

/// <summary>A program made by someone else that the app needs or works better with
/// (docs/adr/0027-instalacao-completa-e-smart-wizard.md).</summary>
public enum ComponentId
{
    Sunshine,
    Playnite,
    ViGEmBus,
    Rtss,
}

/// <summary>One file, known before it arrives.</summary>
/// <param name="Name">The name the app gives it on this PC.</param>
/// <param name="Bytes">The exact size.</param>
/// <param name="Sha256">The SHA-256 of the whole file, in lower case.</param>
public sealed record ApprovedFile(string Name, long Bytes, string Sha256)
{
    /// <summary>Reads all of it, from where it is.</summary>
    public bool Matches(Stream content) =>
        content.Length == Bytes && Convert.ToHexStringLower(SHA256.HashData(content)).Equals(Sha256, StringComparison.Ordinal);
}

/// <summary>The one version of a component this app installs.</summary>
/// <param name="Id">Which one.</param>
/// <param name="Version">As its maker writes it.</param>
/// <param name="Address">Where its maker, or the site its maker points to, publishes it.</param>
/// <param name="Download">What comes from that address.</param>
/// <param name="Setup">What is run: the download itself or, when that is a zip, the program inside it.</param>
/// <param name="ForAllUsers">It installs for the whole PC, and so needs an administrator.</param>
public sealed record ApprovedComponent(
    ComponentId Id, string Version, Uri Address, ApprovedFile Download, ApprovedFile Setup, bool ForAllUsers);

/// <summary>
/// The approved list: the only versions the app downloads and installs, stable ones of the original projects
/// (docs/adr/0041-dependencias-originais-e-estaveis.md). It is part of the program, not a file: whoever could change it could have
/// anything installed as administrator. A new version comes in through a pull request, after its file is checked.
/// </summary>
public static class ApprovedComponents
{
    private static readonly ApprovedFile _sunshine = new(
        "sunshine.msi", 33_710_080, "1d7fed8beecd5889dc7ff14cf9f42d6d38f37c3066c13c6c2a5f4e91847e0ccf");

    private static readonly ApprovedFile _playnite = new(
        "playnite.exe", 163_316_199, "2e54fb4ab529206df23bcbb869fb6f69d5c00277c76555ef486e6a73967b6d76");

    private static readonly ApprovedFile _viGEmBus = new(
        "vigembus.exe", 6_278_576, "89220a7865076b342892f98865f3499fb7c4cfd673159e89d352c360fd014c6a");

    public static ApprovedComponent Sunshine { get; } = new(
        ComponentId.Sunshine,
        "2026.914.233613",
        new Uri("https://github.com/SunshineStream/Sunshine/releases/download/v2026.914.233613/Sunshine-Windows-AMD64-installer.msi"),
        _sunshine,
        _sunshine,
        ForAllUsers: true);

    public static ApprovedComponent Playnite { get; } = new(
        ComponentId.Playnite,
        "10.68",
        new Uri("https://github.com/JosefNemec/Playnite/releases/download/10.68/Playnite1068.exe"),
        _playnite,
        _playnite,
        ForAllUsers: false);

    public static ApprovedComponent ViGEmBus { get; } = new(
        ComponentId.ViGEmBus,
        "1.22.0",
        new Uri("https://github.com/nefarius/ViGEmBus/releases/download/v1.22.0/ViGEmBus_1.22.0_x64_x86_arm64.exe"),
        _viGEmBus,
        _viGEmBus,
        ForAllUsers: true);

    /// <summary>From one of Guru3D's download servers, the one winget uses: its page does not give a fixed address.</summary>
    public static ApprovedComponent Rtss { get; } = new(
        ComponentId.Rtss,
        "7.3.7",
        new Uri("https://ftp.nluug.nl/pub/games/PC/guru3d/afterburner/%5BGuru3D%5D-RTSSSetup737Build28314.zip"),
        new ApprovedFile("rtss.zip", 17_998_383, "9b084a8cb3e53ec1a673894d0b66e22b16c9fd8785636b020b2d422f3f2a820e"),
        new ApprovedFile("rtss.exe", 18_078_504, "04f4704ced86a68b650bf87156c02e69160e6c049b576661250250beeabaa5ef"),
        ForAllUsers: true);

    /// <summary>In the order the person sees them, which is the order they are installed.</summary>
    public static IReadOnlyList<ApprovedComponent> All { get; } = [Playnite, Sunshine, ViGEmBus, Rtss];

    public static ApprovedComponent Of(ComponentId id) => All.Single(component => component.Id == id);
}

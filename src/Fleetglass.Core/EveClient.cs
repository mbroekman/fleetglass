namespace Fleetglass.Core;

/// <summary>A running EVE client window. Handle is the OS window id (HWND on Windows).</summary>
public sealed record EveClient(nint Handle, string CharacterName)
{
    const string TitlePrefix = "EVE - ";

    /// <summary>Character name from a client window title, or null for the launcher/login screen ("EVE").</summary>
    public static string? CharacterFromTitle(string? title) =>
        title is not null && title.StartsWith(TitlePrefix, StringComparison.Ordinal) && title.Length > TitlePrefix.Length
            ? title[TitlePrefix.Length..].Trim()
            : null;
}

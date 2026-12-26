namespace Selfcraft.Core.Language;

public enum GameLanguage : byte { German, English }

/// <summary>
/// Die Sprache, in der dieses Spiel gerade seine Texte zeigt. Im ganzen Programm, im Netz und in den Spielständen stehen die Texte deutsch; übersetzt wird erst, wo ein Text
/// gezeichnet, gesucht oder sortiert wird (<see cref="Say"/>). So sieht im Mehrspieler jeder seine eigene Sprache, und wer Texte schreibt, schreibt sie einfach deutsch.
/// </summary>
public static class Lang
{
    private static volatile Phrasebook? _book; // null: Deutsch, dann bleibt jeder Text, wie er ist

    public static GameLanguage Current => _book is null ? GameLanguage.German : GameLanguage.English;

    /// <summary>Steigt mit jedem Wechsel: Wer übersetzte Texte aufhebt, vergleicht das.</summary>
    public static int Version { get; private set; } = 1;

    public static void Use(GameLanguage language)
    {
        if (language == Current) return;
        _book = language == GameLanguage.English ? Phrasebook.English : null;
        Version++;
    }

    /// <summary>Der Text in der eingestellten Sprache; Deutsch gibt ihn unverändert zurück, ebenso, was noch nicht übersetzt ist.</summary>
    public static string Say(string german) => _book is { } book ? book.Say(german) : german;

    /// <summary>Lässt sich der ganze Text übersetzen? Deutsch immer.</summary>
    public static bool Knows(string german) => _book?.Knows(german) ?? true;

    /// <summary>Ein Wort, das im Englischen je nach <paramref name="sense"/> anders heißt (<c>Language/en/von_hand.txt</c>).</summary>
    public static string Say(string german, string sense) => _book is { } book ? book.Say(german, sense) : german;
}

using Selfcraft.Core.Items;

namespace Selfcraft.Core.Content;

/// <summary>Name und Hovertext beschriebener Stücke: der Titel, wer signiert und wer abgeschrieben hat.</summary>
public static class WritingNames
{
    private static BookHead? Head(ItemStack s, IReadOnlyDictionary<int, BookHead>? heads) =>
        !s.IsEmpty && s.Extra != 0 && WritingIds.IsWritable(s.Id) && heads is not null && heads.TryGetValue(s.Extra, out var head) ? head : null;

    /// <summary>Der Titel als Name, oder null: dann gilt der gewöhnliche Name.</summary>
    public static string? Name(ItemStack s, IReadOnlyDictionary<int, BookHead>? heads) =>
        Head(s, heads) is { Title.Length: > 0 } head ? $"„{head.Title}“" : null;

    /// <summary>Mehrere Zeilen, oder null, wenn nichts darauf steht. Der Titel steht in Anführungszeichen, damit er keine Zeile des Spiels vortäuscht.</summary>
    public static string? Tooltip(ItemStack s, IReadOnlyDictionary<int, BookHead>? heads)
    {
        if (Head(s, heads) is not { } head) return null;
        string item = ItemRegistry.Get(s.Id).Name;
        List<string> lines = head.Title.Length > 0 ? [$"„{head.Title}“", item] : [item, "Beschrieben"];
        if (head.Author.Length > 0) lines.Add($"Geschrieben von {head.Author}");
        if (head.Transcriber.Length > 0) lines.Add($"Abgeschrieben von {head.Transcriber}");
        return string.Join('\n', lines);
    }
}

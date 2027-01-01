using Selfcraft.Core.Items;

namespace Selfcraft.Core.Content;

/// <summary>Name und Hovertext beschriebener Stücke: der Titel, wer signiert und wer abgeschrieben hat.</summary>
public static class WritingNames
{
    private static BookHead? Head(ItemStack s, IReadOnlyDictionary<int, BookHead>? heads) =>
        !s.IsEmpty && s.Extra != 0 && (WritingIds.IsWritable(s.Id) || StudioIds.HasText(s.Id)) && heads is not null && heads.TryGetValue(s.Extra, out var head) ? head : null;

    /// <summary>Der Titel als Name, oder null: dann gilt der gewöhnliche Name.</summary>
    public static string? Name(ItemStack s, IReadOnlyDictionary<int, BookHead>? heads, IReadOnlyDictionary<int, PictureHead>? pictures = null) =>
        Picture(s, pictures) is { Title.Length: > 0 } picture ? $"„{picture.Title}“" : Head(s, heads) is { Title.Length: > 0 } head ? $"„{head.Title}“" : null;

    /// <summary>Mehrere Zeilen, oder null, wenn nichts darauf steht. Der Titel steht in Anführungszeichen, damit er keine Zeile des Spiels vortäuscht.</summary>
    public static string? Tooltip(ItemStack s, IReadOnlyDictionary<int, BookHead>? heads, IReadOnlyDictionary<int, PictureHead>? pictures = null)
    {
        if (StudioTooltip(s, pictures) is { } studio) return studio;
        if (Head(s, heads) is not { } head) return null;
        string item = ItemRegistry.Get(s.Id).Name;
        List<string> lines = head.Title.Length > 0 ? [$"„{head.Title}“", item] : [item, "Beschrieben"];
        if (head.Author.Length > 0) lines.Add($"Geschrieben von {head.Author}");
        if (head.Transcriber.Length > 0) lines.Add($"Abgeschrieben von {head.Transcriber}");
        return string.Join('\n', lines);
    }

    // ---------------- Bilder und Druck ----------------

    private static PictureHead? Picture(ItemStack s, IReadOnlyDictionary<int, PictureHead>? heads) =>
        !s.IsEmpty && s.Extra != 0 && StudioIds.HasPicture(s.Id) && heads is not null && heads.TryGetValue(s.Extra, out var head) ? head : null;

    /// <summary>Farbe einer Druckfarbe oder eines Drucks in Worten; leer bei Schwarz.</summary>
    private static string InkName(ItemStack s) => s.Hue is > 0 and <= World.Dyes.Count ? "Farbe: " + World.Dyes.Noun((World.Dye)(s.Hue - 1)) : "";

    private static string? StudioTooltip(ItemStack s, IReadOnlyDictionary<int, PictureHead>? heads)
    {
        if (s.IsEmpty || !StudioIds.IsItem(s.Id)) return null;
        string item = ItemRegistry.Get(s.Id).Name;
        if (s.Id == StudioIds.InstantCamera) return s.Extra > 0 ? $"{item}\nFilm für {s.Extra} Bilder" : $"{item}\nKein Film";
        if (s.Id == StudioIds.PrintInk) return InkName(s) is { Length: > 0 } ink ? $"{item}\n{ink}" : null;
        if (Picture(s, heads) is not { } head) return null;
        List<string> lines = head.Title.Length > 0 ? [$"„{head.Title}“", item] : [item];
        int day = head.Day + 1;
        if (head.Author.Length > 0) lines.Add(head.Kind switch
        {
            PictureKind.Woodcut => $"Geschnitten von {head.Author}, Tag {day}",
            PictureKind.Map => $"Gezeichnet von {head.Author}, Tag {day}",
            _ => $"Aufgenommen von {head.Author}, Tag {day}",
        });
        if (InkName(s) is { Length: > 0 } color) lines.Add(color);
        return string.Join('\n', lines);
    }
}

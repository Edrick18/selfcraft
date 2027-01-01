using System.Text.Json;

namespace Selfcraft.Core.Content;

/// <summary>
/// Welche Schriftstücke noch irgendwo liegen. Ein Gegenstand trägt nur die Nummer, und er kann überall sein: im Gepäck eines abwesenden Spielers, in einer
/// Truhe, am Boden, in einer Tasche, im Lager, im Stand eines Pakets. Statt jeden dieser Orte zu kennen (einer vergessen, und Text wäre verloren), werden
/// alle Spielstand-Dateien nach den Nummern abgesucht. Die sind groß und gewürfelt (<see cref="BookStore.FirstId"/>); steht zufällig irgendwo dieselbe Zahl,
/// bleibt höchstens ein Stück zu viel liegen.
/// </summary>
public static class BookReferences
{
    /// <summary>Alle Zahlen aus dem Bereich der Nummern, oder null, wenn sich eine Datei nicht lesen lässt: Dann darf nichts freigegeben werden.</summary>
    public static HashSet<int>? Scan(string directory)
    {
        var found = new HashSet<int>();
        string writing = ContentPacks.Of(ContentId.Writing).Key;
        try
        {
            foreach (string file in Directory.EnumerateFiles(directory, "*.json", SearchOption.AllDirectories))
            {
                using var doc = JsonDocument.Parse(File.ReadAllBytes(file));
                if (Path.GetFileName(file) != "content.json" || doc.RootElement.ValueKind != JsonValueKind.Object) Walk(doc.RootElement, found);
                else
                    foreach (var pack in doc.RootElement.EnumerateObject())
                        if (pack.Name != writing || pack.Value.ValueKind != JsonValueKind.Object) Walk(pack.Value, found);
                        else
                            foreach (var own in pack.Value.EnumerateObject())
                                if (own.Name is not ("books" or "pictures" or "albums")) Walk(own.Value, found); // die Listen selbst zählen nicht
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { return null; }
        return found;
    }

    private static void Walk(JsonElement e, HashSet<int> found)
    {
        switch (e.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var p in e.EnumerateObject()) Walk(p.Value, found);
                break;
            case JsonValueKind.Array:
                foreach (var v in e.EnumerateArray()) Walk(v, found);
                break;
            case JsonValueKind.Number:
                if (e.TryGetInt32(out int n) && n >= BookStore.FirstId) found.Add(n);
                break;
        }
    }
}

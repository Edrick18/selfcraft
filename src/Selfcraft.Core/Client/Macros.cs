using System.Text.Json;

namespace Selfcraft.Core.Client;

/// <summary>Ein Makro: ein Name, vielleicht eine Taste (<see cref="KeyBind.Write"/>) und eine Folge von Befehlen, einer je Zeile.</summary>
public sealed class Macro
{
    public string Name { get; set; } = "";
    public string Key { get; set; } = "";
    public string Commands { get; set; } = "";

    public KeyBind? Bind => KeyBind.Read(Key);

    /// <summary>Die Zeilen, die nacheinander abgeschickt werden.</summary>
    public IEnumerable<string> Lines => Commands.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).Take(Macros.MaxLines);
}

/// <summary>Die Makros eines Spielers: wie sie gespeichert werden und welches zu einem Druck gehört.</summary>
public static class Macros
{
    public const int Most = 50, MaxName = 24, MaxLines = 20;

    public static string Write(IEnumerable<Macro> macros) => JsonSerializer.Serialize(macros.Take(Most));

    /// <summary>Liest <see cref="Write"/>; Kaputtes gibt eine leere Liste.</summary>
    public static List<Macro> Read(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return [];
        try
        {
            var read = JsonSerializer.Deserialize<List<Macro?>>(text) ?? [];
            return [.. read.OfType<Macro>().Where(m => m.Name is not null && m.Key is not null && m.Commands is not null).Take(Most)];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    public static Macro? Find(IEnumerable<Macro> macros, string name) => macros.FirstOrDefault(m => string.Equals(m.Name, name.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>Das Makro auf genau dieser Taste mit genau diesen Zusatztasten.</summary>
    public static Macro? OnKey(IEnumerable<Macro> macros, bool mouse, int code, BindMods down) =>
        macros.FirstOrDefault(m => m.Bind is { } b && b.Mouse == mouse && b.Code == (mouse ? code : KeyCodes.Normal(code)) && b.Mods == down);
}

/// <summary>Befehle, die nur den eigenen Rechner betreffen: Sie beginnen mit einem Punkt und gehen nie an den Server.</summary>
public static class ClientCommands
{
    /// <summary>Name und Rest der Zeile, null: Das ist kein eigener Befehl („...“ und „. “ sind gewöhnlicher Text).</summary>
    public static (string Name, string Argument)? Parse(string text)
    {
        text = text.Trim();
        if (text.Length < 2 || text[0] != '.' || !char.IsLetter(text[1])) return null;
        int space = text.IndexOf(' ');
        return space < 0 ? (text[1..].ToLowerInvariant(), "") : (text[1..space].ToLowerInvariant(), text[(space + 1)..].Trim());
    }
}

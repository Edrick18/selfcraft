using Selfcraft.Core.Entities;

namespace Selfcraft.Core.Items;

/// <summary>Schutz je Schadensart als Anteil (0–1): wie viel eines Hiebs, Stichs und einer Wucht die Rüstung abhält.</summary>
public readonly record struct TypeShares(float Slash, float Pierce, float Blunt)
{
    public float this[DamageType type] => type switch
    {
        DamageType.Slash => Slash,
        DamageType.Pierce => Pierce,
        _ => Blunt,
    };

    /// <summary>Der Mittelwert der drei Arten.</summary>
    public float Mean => (Slash + Pierce + Blunt) / 3f;

    public static TypeShares Of(Func<DamageType, float> share) => new(share(DamageType.Slash), share(DamageType.Pierce), share(DamageType.Blunt));
}

/// <summary>
/// Rüstungs-Baukasten, Schritt 3: die Texte zur Rüstung (Namen, Hovertexte, Schutzzeilen), ohne Oberfläche, damit sie sich prüfen
/// lassen. Der Schutz steht immer nach Schadensarten da, in der Reihenfolge Hieb, Stich, Wucht (<see cref="DamageTypes.All"/>).
/// </summary>
public static class ArmorText
{
    private static readonly ArmorPiece[] Zones = [ArmorPiece.Helmet, ArmorPiece.Chest, ArmorPiece.Legs];

    // ---------------- Rechnung ----------------

    /// <summary>Schutz der angezogenen Rüstung je Schadensart, im Mittel über alle Stellen.</summary>
    public static TypeShares Worn(IReadOnlyList<ItemStack> armor, ArmorBook? book) =>
        TypeShares.Of(type => ArmorRules.Protection(armor, book, type));

    /// <summary>Schutz eines Stücks an seiner Zone (Kopf, Körper oder Beine), je Schadensart; leere Stellen zählen mit 0.</summary>
    public static TypeShares OfPiece(IReadOnlyList<ItemStack> parts, ArmorPiece zone) =>
        TypeShares.Of(type => ArmorParts.ZoneProtection(parts, zone, type));

    /// <summary>Schutz eines einzelnen Teils an seiner Stelle, je Schadensart.</summary>
    public static TypeShares OfPart(ArmorPartInfo part) =>
        TypeShares.Of(type => (float)(ArmorParts.GuardOf(part.Form, part.Stuff) with { Rest = 2 - ArmorParts.Resist(part.Form, type) }).Holds);

    /// <summary>„Abzug 1,3 · Schutzstufe 3“: Um den Abzug wird jeder Treffer zuerst kleiner; die Stufe steht gegen die Schadensstufe des Angreifers.</summary>
    public static string GuardText(Guard guard) => $"Abzug {guard.Flat:0.##} · Schutzstufe {guard.Level}";

    /// <summary>Was alles zusammen schützte, wenn man die Teile auf dem Ständer (alle drei Zonen) trüge.</summary>
    public static TypeShares OnStand(IReadOnlyList<ItemStack> slots) =>
        TypeShares.Of(type => Zones.Sum(zone => ArmorParts.PieceProtection(ArmorParts.PartsOfZone(slots, zone), zone, type)));

    // ---------------- Zahlen und Zeilen ----------------

    /// <summary>Der Anteil in Prozent ohne das Zeichen, etwa „24“ (<paramref name="format"/> „0“) oder „1,7“ („0.#“).</summary>
    public static string Percent(float share, string format = "0") => (share * 100).ToString(format);

    /// <summary>Eine Zeile je Schadensart, etwa „Hieb 24 %“, „Stich 17 %“, „Wucht 11 %“.</summary>
    public static string[] Lines(TypeShares shares, string format = "0", string sign = "") =>
        [.. DamageTypes.All.Select(type => $"{DamageTypes.Name(type)} {sign}{Percent(shares[type], format)} %")];

    /// <summary>Alle drei in einer Zeile: „Hieb 24 %, Stich 17 %, Wucht 11 %“.</summary>
    public static string Compact(TypeShares shares, string format = "0", string sign = "") => string.Join(", ", Lines(shares, format, sign));

    /// <summary>
    /// Die Zeilen unter der Figur im Charakterfenster: der Schutz im Mittel, darunter einer je Schadensart, dann die Wärme, wo es welche gibt. Was die
    /// Rüstung kostet, steht daneben in den Körperwerten (<see cref="Client.CharacterSheet"/>: Lauftempo, Hungerrate, Treffsicherheit).
    /// </summary>
    public static string WornText(IReadOnlyList<ItemStack> armor, ArmorBook? book)
    {
        var lines = new List<string> { $"Schutz {Percent(ArmorRules.Protection(armor, book))} %" };
        lines.AddRange(Lines(Worn(armor, book)));
        float warmth = ArmorRules.Warmth(armor, book);
        if (warmth > 0) lines.Add($"wärmt um {warmth:0.#} °C");
        float shade = ArmorRules.Shade(armor);
        if (shade > 0) lines.Add($"gegen Hitze {shade:0.#} °C");
        return string.Join("\n", lines);
    }

    /// <summary>Die Zeilen am Rüstungsständer: der Schutz je Schadensart von allem, was dort steckt.</summary>
    public static string StandText(IReadOnlyList<ItemStack> slots) => string.Join("\n", Lines(OnStand(slots)).Prepend("Schutz am Ständer"));

    // ---------------- Namen und Hovertexte ----------------

    /// <summary>
    /// Kurzer Name; ein zusammengebautes Stück heißt nach seinem Hauptmaterial, etwa „Körperrüstung (Eisen)“. Sitzt dort außen nicht die
    /// Platte, nennt der Name auch die Bauart: „Körperrüstung (Bronze, Schuppen)“; Leder ist beides in einem: „Körperrüstung (Leder)“.
    /// </summary>
    public static string Name(ItemStack s, ArmorBook? book, double? nowMinutes = null)
    {
        // die Helmzier nutzt sich nicht ab: ohne Haltbarkeit
        if (ArmorParts.Info(s.Id) is { Form: ArmorForm.Crest }) return ItemRegistry.Get(s.Id).Name;
        if (ArmorParts.AssembledZone(s.Id) is not { } zone) return ItemRegistry.Describe(s, nowMinutes);
        if (MainPart(ArmorParts.Of(s, book)) is not { } main) return ArmorParts.ZoneName(zone);
        string form = main.Form is ArmorForm.Padding or ArmorForm.Plate or ArmorForm.Leather or ArmorForm.Pelt || ArmorParts.IsLate(main.Stuff) ? "" : $", {ArmorParts.FormName(main.Form)}";
        return $"{ArmorParts.ZoneName(zone)} ({ArmorParts.StuffName(main.Stuff)}{form})";
    }

    /// <summary>Das wichtigste Teil eines Stücks: außen im Hauptmaterial an der größten Stelle, oder null.</summary>
    public static ArmorPartInfo? MainPart(IReadOnlyList<ItemStack> parts)
    {
        var stuff = ArmorParts.MainStuff(parts);
        return parts.Select(p => ArmorParts.Info(p.Id)).OfType<ArmorPartInfo>()
            .GroupBy(i => i.Spot)
            .Select(g => g.OrderByDescending(i => i.Layer).First())
            .Where(i => i.Stuff == stuff)
            .OrderByDescending(i => ArmorParts.Coverage(i.Spot))
            .FirstOrDefault();
    }

    /// <summary>Text unter der Maus: Teile und Stücke mit ihren Werten, alles andere wie <see cref="ItemRegistry.Describe"/>.</summary>
    public static string Tooltip(ItemStack s, ArmorBook? book, double? nowMinutes = null)
    {
        if (ArmorParts.Info(s.Id) is { } part)
        {
            var zone = ArmorParts.Zone(part.Spot);
            ItemStack[] alone = [s];
            // Visier und Helmzier sitzen am Kopf
            var spot = ArmorParts.OnHelm(part.Spot) ? ArmorSpot.Helm : part.Spot;
            var lines = new List<string> { ItemRegistry.Get(s.Id).Name, $"{ArmorParts.SpotName(spot)} · {ArmorParts.FormName(part.Form)}" };
            if (part.Form != ArmorForm.Crest) // die Zier nutzt sich nicht ab und schützt nicht
            {
                lines.Add(ArmorParts.Broken(s) ? "Zerbrochen" : $"Haltbarkeit {WearRules.Text(part.Durability, s.Data)}");
                if (part.Form == ArmorForm.Visor && !ArmorParts.Broken(s)) lines.Add(VisorText);
                else if (!ArmorParts.Broken(s))
                {
                    lines.Add("Schutz hier: " + Compact(OfPart(part), "0.#"));
                    lines.Add(GuardText(ArmorParts.GuardOf(part.Form, part.Stuff)));
                }
            }
            if (ArmorParts.AdvantageText(part) is { } own) lines.Add(own);
            AddLoadAndWarmth(lines, ArmorParts.PieceLoad(alone, zone), ArmorParts.PieceWarmth(alone, zone));
            return string.Join("\n", lines);
        }
        if (ArmorParts.AssembledZone(s.Id) is { } piece)
        {
            var parts = ArmorParts.Of(s, book);
            var lines = new List<string> { Name(s, book) };
            if (parts.Count == 0) return lines[0]; // etwa in der Gegenstandsliste: ohne Teile
            foreach (var p in parts.Where(p => ArmorParts.IsPart(p.Id))
                         .OrderBy(p => ArmorParts.Info(p.Id)!.Spot).ThenByDescending(p => ArmorParts.Info(p.Id)!.Layer))
            {
                var info = ArmorParts.Info(p.Id)!;
                string state = info.Form == ArmorForm.Crest ? ""
                    : ArmorParts.Broken(p) ? " · zerbrochen" : $" · {WearRules.Text(info.Durability, p.Data)}";
                lines.Add($"  {ItemRegistry.Get(p.Id).Name}{state}");
            }
            lines.Add("Schutz: " + Compact(OfPiece(parts, piece), "0.#"));
            AddLoadAndWarmth(lines, ArmorParts.PieceLoad(parts, piece), ArmorParts.PieceWarmth(parts, piece));
            return string.Join("\n", lines);
        }
        // die früheren Metallrüstungen aus einem Stück (alte Spielstände) schützen auch nach Schadensarten verschieden
        if (ArmorRules.ZoneOf(s.Id) is { } old && ArmorParts.Of(s, book) is { Count: > 0 } oldParts)
            return ItemRegistry.Describe(s, nowMinutes) + "\nSchutz: " + Compact(OfPiece(oldParts, old), "0.#");
        return ItemRegistry.Describe(s, nowMinutes);
    }

    /// <summary>Was ein Visier bringt.</summary>
    public static readonly string VisorText = $"Am Kopf kommt {ArmorParts.VisorHolds * 100:0} % weniger durch";

    private static void AddLoadAndWarmth(List<string> lines, float load, float warmth)
    {
        if (load > 0) lines.Add($"langsamer {load * 100:0.#} %");
        if (warmth > 0) lines.Add($"wärmt um {warmth:0.#} °C");
    }
}

/// <summary>Zeilen für Hovertexte, die sonst breiter würden als das Bild.</summary>
public static class TooltipText
{
    /// <summary>
    /// Bricht jede Zeile, die länger ist als <paramref name="max"/> Zeichen, nach dem letzten „, “ oder „; “ davor um (sonst am letzten
    /// Leerzeichen); die Folgezeile rückt zwei Zeichen weiter ein. Kürzere Zeilen und Zeilen ohne Umbruchstelle bleiben, wie sie sind. Was herauskommt, ist
    /// schon in der eingestellten Sprache, denn übersetzen lässt sich nur eine ganze Zeile.
    /// </summary>
    public static string Wrap(string text, int max)
    {
        var result = new List<string>();
        foreach (var line in Language.Lang.Say(text).Split('\n'))
        {
            var rest = line;
            string indent = new(' ', rest.Length - rest.TrimStart().Length);
            while (rest.Length > max)
            {
                int cut = BreakAt(rest, max, indent.Length);
                if (cut < 0) break;
                string next = indent + "  " + rest[cut..].TrimStart();
                if (next.Length >= rest.Length) break; // so geht es nicht weiter
                result.Add(rest[..cut].TrimEnd());
                rest = next;
            }
            result.Add(rest);
        }
        return string.Join("\n", result);
    }

    /// <summary>Wo eine Zeile umbrochen wird: hinter Komma oder Strichpunkt, sonst an einem Leerzeichen, nicht weiter als <paramref name="max"/>.</summary>
    private static int BreakAt(string line, int max, int indent)
    {
        for (int i = System.Math.Min(max, line.Length - 1); i > indent; i--)
            if (line[i] == ' ' && line[i - 1] is ',' or ';') return i;
        for (int i = System.Math.Min(max, line.Length - 1); i > indent; i--)
            if (line[i] == ' ' && line[i - 1] != ' ') return i;
        return -1;
    }
}

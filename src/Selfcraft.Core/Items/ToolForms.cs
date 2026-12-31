using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Werkzeug-Varianten: Von jedem Werkzeug gibt es in jeder Epoche mehr als eine Ausführung. Die gewohnte Form heißt
/// <see cref="ToolForm.Standard"/>; jede zweite Form kann etwas anderes (siehe <see cref="Note"/>), die einen sind sparsam (ein Barren),
/// die anderen besser und teurer (zwei Barren). Die Metallformen entstehen am Amboss, die der Steinzeit und der Mechanik im
/// Handwerksraster. Alle Werte und Namen sind vorläufig (Entwurf von Claude).
/// </summary>
public static class ToolForms
{
    /// <summary>Die acht zweiten Formen, die es je Werkzeugmetall gibt, in der Reihenfolge ihrer Kennungen.</summary>
    public static readonly ToolForm[] MetalForms =
    [
        ToolForm.Hatchet, ToolForm.Mattock, ToolForm.BroadShovel, ToolForm.Karst, ToolForm.Cleaver, ToolForm.Longsword, ToolForm.Sledge,
        ToolForm.Sickle,
    ];

    /// <summary>So viele neue Gegenstände (und Kacheln) kommen ab <see cref="ItemIds.FormTool0"/>.</summary>
    public const int NewItems = 51;

    /// <summary>Die Kriegswaffen, die es je Werkzeugmetall gibt, in der Reihenfolge ihrer Kennungen.</summary>
    public static readonly ToolForm[] WarForms =
        [ToolForm.Mace, ToolForm.BattleAxe, ToolForm.WarPick, ToolForm.Halberd, ToolForm.GreatAxe, ToolForm.Pike];

    /// <summary>So viele Gegenstände (und Kacheln) kommen ab <see cref="ItemIds.WarWeapon0"/>.</summary>
    public static readonly int WarItems = ToolMaterials.ClassicCount * 6;

    /// <summary>Der Teil der Materialtabelle zu dieser zweiten Form oder Kriegswaffe.</summary>
    public static MaterialPart Part(ToolForm form) => System.Array.IndexOf(WarForms, form) is var war && war >= 0
        ? MaterialPart.Mace + war
        : MaterialPart.Hatchet + System.Array.IndexOf(MetalForms, form);

    /// <summary>Braucht beide Hände: kein Schild dazu.</summary>
    public static bool IsTwoHanded(ToolInfo? tool) => tool is { Kind: ToolKind.Bow }
        || tool?.Form is ToolForm.Longsword or ToolForm.Sledge or ToolForm.Halberd or ToolForm.GreatAxe or ToolForm.Pike;

    /// <summary>Die zweite Form dieses Werkzeugs aus diesem Metall.</summary>
    public static ushort Of(Metal m, ToolForm form) => ToolMaterials.Id(m, Part(form));

    public static ushort HeavyTongs(Metal m) => ToolMaterials.Id(m, MaterialPart.HeavyTongs);

    public static ushort HeavyChisel(Metal m) => ToolMaterials.Id(m, MaterialPart.HeavyChisel);

    /// <summary>Die Form eines Gegenstands; <see cref="ToolForm.Standard"/> für alles, was keine besondere ist.</summary>
    public static ToolForm FormOf(ushort id) => ItemRegistry.Tool(id)?.Form ?? ToolForm.Standard;

    // ---------------- Was die Formen können ----------------

    /// <summary>Am Amboss schmiedet nur ein Hammer aus Metall; Klöpfel und Schlägel aus der Steinzeit taugen zum Meißeln und Zerkleinern.</summary>
    public static bool CanForge(ToolInfo? tool) => tool is { Kind: ToolKind.Hammer, Tier: >= 2 };

    /// <summary>
    /// Pause in Sekunden, wenn man nach einem Fisch stößt oder Karren, Boot und Wagen zerlegt: Das wirkt sofort beim Klick. Im Kampf gilt der
    /// Schwung der Waffe (<see cref="ToolInfo.Blow"/>).
    /// </summary>
    public static double AttackSeconds(ToolInfo? tool) => tool?.Form switch
    {
        ToolForm.Longsword => 0.75,
        ToolForm.Sledge => 0.7,
        ToolForm.Mace or ToolForm.BattleAxe => 0.55,
        ToolForm.WarPick => 0.6,
        ToolForm.StunBaton => 0.6,
        ToolForm.Pike => 0.8,
        ToolForm.Halberd or ToolForm.GreatAxe => 0.95,
        _ => 0.4,
    };

    /// <summary>Um so viel mehr bringt eine Sichel aus den Feldfrüchten heraus (die Samen bleiben, wie sie sind).</summary>
    public static double CropYield(ToolInfo? tool) => tool?.Form == ToolForm.Sickle ? (tool.Tier >= 2 ? 1.5 : 1.25) : 1;

    /// <summary>Trockengras aus einem Büschel: mit der Sichel zwei statt eines.</summary>
    public static int DryGrass(ToolInfo? tool) => tool?.Form == ToolForm.Sickle ? 2 : 1;

    /// <summary>Ausbeute beim Ausnehmen: mit dem Hackmesser im Schnitt die Hälfte mehr (zufällig gerundet).</summary>
    public static int ButcherYield(int count, ToolInfo? tool, Random rng) =>
        tool?.Form == ToolForm.Cleaver ? BlockDrops.Amount(rng, count * 1.5) : count;

    /// <summary>So oft schlägt man mit dem Meißel, bis der Hammer in der Nebenhand um eins abnutzt.</summary>
    public static int BlowsPerHammerWear(ToolInfo? chisel) =>
        chisel?.Form == ToolForm.Heavy ? 2 * Chisels.BlowsPerHammerWear : Chisels.BlowsPerHammerWear;

    /// <summary>Was diese Form von der gewohnten unterscheidet, als Satz für das Nachschlagewerk; leer bei der gewohnten.</summary>
    public static string Note(ushort id) => ItemRegistry.Tool(id) is not { } t ? "" : t.Form switch
    {
        ToolForm.Hatchet => "Handbeil: schlägt einen einzelnen Stamm heraus, ohne den Baum zu fällen, und ist schneller auf Holz",
        ToolForm.Mattock => "Keilhaue: bricht Gestein und gräbt Erde, Sand und Kies; langsamer als die Spitzhacke, dafür haltbarer",
        ToolForm.BroadShovel => "Breitschaufel: nimmt beim Graben die zwei Blöcke links und rechts mit",
        ToolForm.Karst => "Karst: lockert drei Felder nebeneinander auf einmal",
        ToolForm.Cleaver => "Hackmesser: beim Ausnehmen kommt im Schnitt die Hälfte mehr heraus, und zahmes Vieh ab der dritten Generation schlachtet es mit einem Hieb; als Waffe schwach",
        ToolForm.Longsword => "Langschwert: reicht weiter und trifft härter, holt aber länger aus; zweihändig, ohne Schild",
        ToolForm.Sledge => "Vorschlaghammer: zerkleinert Klumpen mit einem Schlag und schlägt schwer zu; zweihändig, ohne Schild",
        ToolForm.Mace => "Streitkolben: einhändig, mit Schild; zerdrückt Rüstung",
        ToolForm.BattleAxe => "Streitaxt: einhändig, mit Schild; trifft härter als ein Schwert, holt aber länger aus",
        ToolForm.WarPick => "Rabenschnabel: einhändig, mit Schild; sein Dorn geht durch den dicksten Panzer",
        ToolForm.Halberd => "Hellebarde: zweihändig, ohne Schild; weit und wuchtig, durchschlägt gut",
        ToolForm.GreatAxe => "Zweihandaxt: zweihändig, ohne Schild; der härteste Schlag, aber langsam",
        ToolForm.Pike => "Pike: zweihändig, ohne Schild; reicht am weitesten und hält Tiere auf Abstand",
        ToolForm.Sickle => $"Sichel: schneidet eine Pflanze sauber und holt {(t.Tier >= 2 ? "die Hälfte" : "ein Viertel")} mehr Ertrag heraus, aus hohem Gras zwei Trockengras",
        ToolForm.Heavy when t.Kind == ToolKind.Tongs => "Schwere Zange: hält dreimal so lange",
        ToolForm.Heavy => "Schwerer Meißel: hält doppelt so lange und schont den Hammer",
        ToolForm.Club => "Keule: billige Schlagwaffe ohne Schneide",
        ToolForm.Mallet => "Zum Meißeln und Zerkleinern; zum Schmieden braucht es einen Hammer aus Metall",
        ToolForm.Saw => $"Kurbelsäge: sägt Holz {AmongMetals(t, MaterialPart.Axe, "das Beil", "das")}, und fällt den ganzen Baum",
        ToolForm.StunBaton or ToolForm.Machete or ToolForm.FoldingSpade or ToolForm.TitanAxe => Content.LateWeapons.Note(id),
        ToolForm.Drill => $"Brustbohrer: bohrt Gestein {AmongMetals(t, MaterialPart.Pickaxe, "die Spitzhacke", "die")}",
        _ => "",
    };

    /// <summary>
    /// Wo dieses Tempo unter den gewohnten Werkzeugen aus Metall liegt: „schneller als das Beil aus Eisen, langsamer als das aus Stahl“.
    /// <paramref name="noun"/> ist das gewohnte Werkzeug mit Artikel, <paramref name="article"/> sein Artikel allein.
    /// </summary>
    private static string AmongMetals(ToolInfo tool, MaterialPart usual, string noun, string article)
    {
        var speeds = ToolMaterials.All.Take(ToolMaterials.ClassicCount) // Paket Ores: Sondermetalle sind keine Messlatte
            .Select(m => (m.Name, ToolMaterials.ToolOf(m, usual)!.Speed)).OrderBy(m => m.Speed).ToList();
        string? slower = speeds.LastOrDefault(m => m.Speed < tool.Speed).Name, faster = speeds.FirstOrDefault(m => m.Speed > tool.Speed).Name;
        return slower is null ? $"langsamer als {noun} aus {faster}"
            : faster is null ? $"schneller als {noun} aus {slower}"
            : $"schneller als {noun} aus {slower}, langsamer als {article} aus {faster}";
    }

    // ---------------- Gegenstände ----------------

    private static int Tile(ushort id) => id >= ItemIds.WarWeapon0
        ? BlockRegistry.TileWar0 + (id - ItemIds.WarWeapon0)
        : BlockRegistry.TileForms0 + (id - ItemIds.FormTool0);

    private static ItemDef Def(ushort id, string key, string name, ToolInfo tool) => new(id, key, name, Tile(id), Tool: tool);

    /// <summary>Gegenstand aus der Materialtabelle: Name und Werte entstehen aus Form mal Material.</summary>
    private static ItemDef Made(Metal metal, MaterialPart part)
    {
        var m = ToolMaterials.Get(metal);
        return Def(ToolMaterials.Id(metal, part), ToolMaterials.KeyOf(m, part), ToolMaterials.NameOf(m, part), ToolMaterials.ToolOf(m, part)!);
    }

    /// <summary>Die Kriegswaffen der vier alten Metalle; neue Materialien baut <see cref="ToolMaterials.AddedDefs"/>.</summary>
    internal static IEnumerable<ItemDef> WarDefs()
    {
        foreach (var m in ToolMaterials.Classic)
        foreach (var form in WarForms)
            yield return Made(m, Part(form));
    }

    /// <summary>Die neuen Gegenstände, lückenlos in der Reihenfolge der Kennungen (hinter den Fernwaffen).</summary>
    internal static IEnumerable<ItemDef> Defs()
    {
        // Die vier alten Metalle; neue Materialien baut ToolMaterials.AddedDefs
        foreach (var m in ToolMaterials.Classic)
        foreach (var form in MetalForms)
            yield return Made(m, Part(form));

        // Schwere Zangen und Meißel (zwei Barren) und die gewohnten aus Stahl, die es bisher nicht gab
        foreach (var m in ToolMaterials.Classic)
            yield return Made(m, MaterialPart.HeavyTongs);
        yield return Made(Metal.Steel, MaterialPart.Tongs);
        foreach (var m in ToolMaterials.Classic)
            yield return Made(m, MaterialPart.HeavyChisel);
        yield return Made(Metal.Steel, MaterialPart.Chisel);

        // Steinzeit: Keulen, Klöpfel und Schlägel, Sicheln, eine zweite Zange
        yield return Def(ItemIds.WoodClub, "wood_club", "Holzkeule", StoneAgeMaterials.ToolOf(StoneAgeStuff.Wood, StoneAgeForm.Club));
        yield return Def(ItemIds.StoneClub, "stone_club", "Steinkeule", StoneAgeMaterials.ToolOf(StoneAgeStuff.Stone, StoneAgeForm.Club));
        yield return Def(ItemIds.WoodMallet, "wood_mallet", "Holzklöpfel", StoneAgeMaterials.ToolOf(StoneAgeStuff.Wood, StoneAgeForm.Mallet));
        yield return Def(ItemIds.StoneMallet, "stone_mallet", "Steinschlägel", StoneAgeMaterials.ToolOf(StoneAgeStuff.Stone, StoneAgeForm.Mallet));
        yield return Def(ItemIds.FlintSickle, "flint_sickle", "Feuersteinsichel", StoneAgeMaterials.ToolOf(StoneAgeStuff.Flint, StoneAgeForm.Sickle));
        yield return Def(ItemIds.BoneSickle, "bone_sickle", "Knochensichel", StoneAgeMaterials.ToolOf(StoneAgeStuff.Bone, StoneAgeForm.Sickle));
        yield return Def(ItemIds.BoneTongs, "bone_tongs", "Knochenzange", StoneAgeMaterials.ToolOf(StoneAgeStuff.Bone, StoneAgeForm.Tongs));

        // Mechanik: Werkzeuge mit Getriebe. Sie kosten nur Eisen und liegen deshalb im Tempo zwischen Eisen und Stahl
        yield return Def(ItemIds.CrankSaw, "crank_saw", "Kurbelsäge", new(ToolKind.Axe, 9.7f, 1600, 2.25f, Tier: Metals.Tier(Metal.Iron), Form: ToolForm.Saw));
        yield return Def(ItemIds.BreastDrill, "breast_drill", "Brustbohrer", new(ToolKind.Pickaxe, 8.2f, 1400, 1.65f, Tier: Metals.Tier(Metal.Iron), Form: ToolForm.Drill));
    }
}

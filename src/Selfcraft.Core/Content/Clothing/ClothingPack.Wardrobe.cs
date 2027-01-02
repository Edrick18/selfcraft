using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

// Die Garderobe (Wardrobe.cs) gehört zu diesem Paket: Kacheln, Texte, Formen, Lexikon. Ihre Nummern liegen außerhalb der Paketbereiche.
public sealed partial class ClothingPack
{
    public override int TileCount => Wardrobe.TileCount;

    public override (byte R, byte G, byte B, byte A) Texel(int index, int x, int y) => TextureAtlas.WardrobeTexel(index, x, y);

    public override IReadOnlyList<ModelBox>? ItemForm(ushort id) => Wardrobe.Is(id) ? Models.WardrobeForm(id) : null;

    public override string? Uses(ushort id) => Wardrobe.Uses(id);

    /// <summary>Ganze Trachten für das Lexikon: Name und Stücke.</summary>
    public static readonly (string Name, string[] Keys)[] Costumes =
    [
        ("Bauer", ["peasant_coif", "peasant_smock", "peasant_trousers", "peasant_apron", "wooden_clogs"]),
        ("Hirte", ["shepherd_cowl", "shepherd_tunic", "shepherd_trousers", "loden_cloak", "rope_belt", "shepherd_sandals"]),
        ("Jäger der Kälte", ["frost_cap", "frost_shirt", "frost_coat", "frost_trousers", "frost_mittens", "frost_boots", "snow_goggles"]),
        ("Kaufmann", ["merchant_beret", "merchant_doublet", "merchant_robe", "merchant_hose", "merchant_belt", "merchant_shoes"]),
        ("Adel", ["noble_beret", "noble_shirt", "noble_mantle", "noble_breeches", "silk_gloves", "gold_belt", "noble_shoes"]),
        ("Schmied", ["smith_cap", "smith_goggles", "smith_apron", "smith_gloves", "broad_belt", "work_boots"]),
        ("Seemann", ["knit_cap", "sailor_shirt", "neckerchief", "sailor_trousers", "sea_boots"]),
        ("Narr", ["jester_cap", "jester_doublet", "jester_collar", "jester_hose", "jester_shoes"]),
    ];

    private static LexiconPage WardrobePage()
    {
        ushort[] all = [.. Wardrobe.Ids];
        ushort[] pins = [.. all.Where(id => Wardrobe.PinSpecies(id) is not null)];
        ushort[] others = [.. all.Except(pins)];
        static string Name(ushort id) => ItemRegistry.Get(id).Name;
        var costumes = Costumes.Select(c => $"{c.Name}: {string.Join(", ", c.Keys.Select(k => Name(Wardrobe.Of(k))))}.").ToArray();
        var rows = others.GroupBy(id => ArmorRules.SlotOf(id)).OrderBy(g => g.Key)
            .Select(g => $"{ArmorRules.SlotName(g.Key)}|{string.Join(", ", g.Select(Name))}").Prepend("Feld|Stücke").ToArray();
        return new LexiconPage("guide:garderobe", Lexicon.Craft, "Garderobe, Trachten und Anstecker",
        [
            LexiconPart.Text("Leinen, Leder, Fell, Wolle und Seide nähst du selbst. Wollsachen hat auch der Kleiderhändler, Feines der Luxushändler; beides hängt auch abgetragen in den morschen "
                + "Kleiderschränken alter Ruinen: Reiß einen ab, dann fallen ein bis drei Stücke heraus. In Schatzkrügen liegen manchmal Seide, Samt und Broschen."),
            LexiconPart.Table(rows),
            LexiconPart.Heading("Trachten"),
            LexiconPart.Text("Jedes Stück lässt sich mit jedem anderen tragen. Zusammen gedacht sind:"),
            LexiconPart.List(costumes),
            LexiconPart.Heading("Färben"),
            LexiconPart.List(
                "Aus gefärbtem Leinen genäht ist das Kleidungsstück gleich farbig. Liegen verschiedene Farben im Raster, gewinnt die häufigste.",
                $"Fertige Leinenkleider färbst du im Fass: {DyeItems.LitersPerLinen} l Färbebad je Stück, {DyeItems.Hours:0} Spielstunden. Eine Beize braucht das nicht, und der Zustand bleibt.",
                "Umfärben geht jederzeit in einem anderen Bad. Leder und Fell nehmen hier keine Farbe an, Samt und die Wollsachen des Händlers behalten ihre.",
                "Im Färbekessel und in der Waidküpe färbst du mit Pflanzen, auch in hellen und dunklen Tönen."),
            LexiconPart.Show([.. Wardrobe.Dyeable]),
            LexiconPart.Heading("Gürtel und Anstecker"),
            LexiconPart.Text("Beide haben ein eigenes Feld im Charakterfenster (~character~). Der Werkzeuggürtel ist etwas anderes: Er ist eine Tasche und kommt in ein Taschenfeld. "
                + "Aus jedem gefangenen Schmetterling wird mit Harz und Nägeln ein Anstecker, der die Farben seiner Art behält."),
            LexiconPart.Show(pins),
            LexiconPart.Heading("Rezepte"),
            LexiconPart.Recipes([.. others.Where(Wardrobe.IsSewn), pins[0]]),
            LexiconPart.See("guide:kleidung", "guide:wollkleider", "guide:wetter"),
        ],
            all);
    }
}

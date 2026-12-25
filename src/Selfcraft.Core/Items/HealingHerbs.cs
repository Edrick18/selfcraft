using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Heilkräuter, Umschlag und Tee (Steinzeit bis Kupferzeit): Gegenstände dieses Teils. Schafgarbe und Lavendel wachsen wild als
/// Blumen auf den Wiesen (Welterzeugung: <c>TerrainGenerator.Undergrowth</c>) und geben beim Abbauen ein bis zwei Kräuter. Aus vier
/// Schafgarben und zwei Schilfhalmen bindet man im Raster zwei Kräuterumschläge. Den Heilkräutertee zieht man im Kochtopf (Regeln in
/// <see cref="Cooking"/>): Heilkräuter und ein Eimer Wasser in die Felder unter den Topf, am Feuer oder auf dem Herd kochen, mit dem Tonbecher
/// schöpfen. In den Tee gehört auch Süßholz vom Acker (<see cref="IsHerb"/>), sonst in kein Heilmittel. Alle Zahlen sind vorläufig, von Claude gesetzt.
/// </summary>
public static class HealingHerbs
{
    // ---------------- Kräuter in der Welt ----------------

    /// <summary>Die Blumenblöcke der Welt (Zierde seit Grafik-Plan, Teil 27), aus denen man Kräuter pflückt.</summary>
    public const ushort LavenderBlock = BlockIds.Flower0 + 4, YarrowBlock = BlockIds.Flower0 + 5;

    /// <summary>So viele Kräuter gibt eine Pflanze beim Abbauen: gleichverteilt von … bis … (vorläufig).</summary>
    public const int HarvestMin = 1, HarvestMax = 2;

    public static bool IsHerbBlock(ushort block) => block is LavenderBlock or YarrowBlock;

    /// <summary>Das Kraut, das eine Pflanze gibt, 0 für alles andere.</summary>
    public static ushort HerbOf(ushort block) => block == YarrowBlock ? ItemIds.HerbYarrow : block == LavenderBlock ? ItemIds.HerbLavender : (ushort)0;

    /// <summary>Was beim Abbauen einer Pflanze zu Boden fällt (mit der Hand wie mit dem Messer; leer, wenn es kein Kraut ist).</summary>
    public static ItemStack? Harvest(ushort block, Random rng) =>
        HerbOf(block) is var herb and not 0 ? new ItemStack(herb, rng.Next(HarvestMin, HarvestMax + 1)) : null;

    /// <summary>Heilkraut für den Tee. Umschlag, Salbe, Tinktur und Trank nennen ihre Kräuter selbst, Süßholz ist nicht darunter.</summary>
    public static bool IsHerb(ushort id) => id is ItemIds.HerbYarrow or ItemIds.HerbLavender or ItemIds.Licorice;

    private const string TeaHerbs = "Schafgarbe, Lavendel oder Süßholz, beliebig gemischt";

    /// <summary>Die Kachel für die Oberfläche des Tees im Kochtopf (Modell des Topfes in Feuerstelle, Herd und am Boden).</summary>
    public static int TeaTopTile => BlockRegistry.TileHeal0 + 5;

    // ---------------- Fundorte ----------------

    private const string Wild = "wächst wild auf Wiesen und am Waldrand, dort in Blumenfeldern; im dichten Wald, in der Steppe, in der Kälte und im Regenwald "
                                + "steht sie kaum. Abbauen (mit der Hand oder dem Messer) gibt ein bis zwei Kräuter, die Pflanze ist dann weg";

    private static readonly string TeaHow =
        $"im Kochtopf auf Feuerstelle oder Herd: in die vier Felder unter dem Topf je Becher {Cooking.TeaHerbsPerCup} Heilkräuter ({TeaHerbs}) "
        + $"und einen Eimer mit Wasser (1 l je Becher), ab {Cooking.PotMinTemperature:0} °C zieht der Tee in {Cooking.TeaSeconds:0} Sekunden plus {Cooking.TeaSecondsPerCup:0} je Becher";

    /// <summary>Wo man die Dinge dieses Teils findet, falls nicht (nur) hergestellt; null, wenn es nicht diesen Teil betrifft.</summary>
    public static string? Source(ushort id) => id switch
    {
        ItemIds.HerbYarrow => "Die Schafgarbe (weiße Dolden an grünem Stiel) " + Wild,
        ItemIds.HerbLavender => "Der Lavendel (violette Ähren) " + Wild,
        ItemIds.HerbTeaPot => "Entsteht " + TeaHow + "; mit dem leeren Tonbecher in der Hand rechtsklicken schöpft einen Becher",
        ItemIds.HerbTea => "Gezogen " + TeaHow + ". Dann mit dem leeren Tonbecher in der Hand auf den Topf rechtsklicken (in der Feuerstelle, auf dem Herd oder abgestellt)",
        _ => null,
    };

    /// <summary>Wofür ein Ding dieses Teils sonst gut ist (für die Anzeige), null, wenn nichts zu sagen ist.</summary>
    public static string? Use(ushort id) => id switch
    {
        ItemIds.Licorice => $"Heilkraut für den Heilkräutertee, allein oder mit Schafgarbe und Lavendel gemischt: im Kochtopf mit Wasser aus dem Eimer je Becher {Cooking.TeaHerbsPerCup} Kräuter und "
                            + "1 l Wasser. Für Umschlag, Salbe und Tinktur taugt es nicht",
        _ when IsHerb(id) => $"Im Kochtopf mit Wasser aus dem Eimer ziehen sie Heilkräutertee (je Becher {Cooking.TeaHerbsPerCup} Kräuter und 1 l Wasser); im Raster geben "
                             + "vier Schafgarben (oder drei und ein Lavendel) mit zwei Schilfhalmen zwei Umschläge (Kräuterumschlag)",
        _ => null,
    };

    /// <summary>Wege außerhalb des Rasters: der Tee im Kochtopf und das Schöpfen mit dem Becher.</summary>
    public static IEnumerable<ProcessRecipe> Processes() =>
    [
        new(ContainerKind.Campfire, ItemIds.CookingPot, ItemIds.HerbTeaPot,
            Note: $"Kochtopf in die Feuerstelle (oder auf den Herd), darunter in den Feldern {Cooking.TeaHerbsPerCup} Heilkräuter ({TeaHerbs}) und ein Eimer mit "
                  + $"Wasser je Becher (ein Liter je Becher, höchstens {Cooking.MaxServings}); der Wassereimer bleibt mit dem Rest zurück. Ab {Cooking.PotMinTemperature:0} °C zieht der Tee "
                  + $"in {Cooking.TeaSeconds:0} Sekunden plus {Cooking.TeaSecondsPerCup:0} je Becher."),
        new(ContainerKind.Campfire, ItemIds.HerbTeaPot, ItemIds.HerbTea, Needs: ItemIds.Cup,
            Note: "Mit einem leeren Tonbecher in der Hand auf den Kochtopf (in der Feuerstelle, auf dem Herd oder abgestellt) rechtsklicken: ein Becher Tee je Portion. "
                  + "Getrunken wird er mit gehaltener rechter Taste; der Becher bleibt übrig."),
    ];

    // ---------------- Gegenstände ----------------

    public static IEnumerable<ItemDef> Defs() =>
    [
        // Vorläufig, von Claude gesetzt. Kräuter sind nur Zutat; erst der Umschlag heilt.
        new(ItemIds.HerbYarrow, "herb_yarrow", "Schafgarbe", BlockRegistry.TileHeal0, Stack: 32),
        new(ItemIds.HerbLavender, "herb_lavender", "Lavendel", BlockRegistry.TileHeal0 + 1, Stack: 32),
        // Steinzeit: 2 gleich, 3 über 20 Sekunden, 2,5 Sekunden anlegen. Abgeglichen (docs/Heilmittel-Zahlen.md): die billige Notlösung, ein Drittel des
        // Grundlebens (Fallschaden von zehn Blöcken, ein Wolfsbiss), langsamster Verband, und der Maßstab, den jede spätere Zeit um 1,5 übertrifft
        new(ItemIds.Poultice, "poultice", "Kräuterumschlag", BlockRegistry.TileHeal0 + 2, Stack: 8,
            Heal: new HealInfo(Instant: 2, Over: 3, Seconds: 20, UseSeconds: 2.5f, Epoch: Epoch.Stone)),
        // Kupferzeit: Tee heilt nicht gleich, sondern 5 über 30 Sekunden, wärmt um 1,5 °C, in 1,5 Sekunden getrunken; der Becher bleibt.
        // Abgeglichen: vorher 6 über 40 s, mehr als der Leinenverband der Zeit (5); der Tee darf mit seiner Wärme schwächer sein als der Verband
        // (5 von 6,5), kostet aber kaum etwas (2 Kräuter und ein Eimer Wasser je Becher) und ist nur zum Ausruhen gut: kein Sofortteil
        new(ItemIds.HerbTea, "herb_tea", "Heilkräutertee", BlockRegistry.TileHeal0 + 3, Stack: 8,
            Heal: new HealInfo(Instant: 0, Over: 5, Seconds: 30, UseSeconds: 1.5f, Warmth: 1.5f, Leftover: ItemIds.Cup, Epoch: Epoch.Copper)),
        // der Kochtopf, in dem er gezogen ist (Portionen in Data wie beim Eintopf, siehe Cooking.PackPot)
        new(ItemIds.HerbTeaPot, "pot_herb_tea", "Kochtopf mit Heilkräutertee", BlockRegistry.TileHeal0 + 4, Stack: 1),
    ];

    /// <summary>Rezeptnummern 1100–1119.</summary>
    public static IEnumerable<Recipe> Recipes() =>
    [
        // Kräuterumschlag: vier Schafgarben und zwei Schilfhalme zum Binden (im Vorbild 4 Schachtelhalm und 2 Rohrkolben für vier schwächere; loses Gras hält kein Bündel zusammen)
        new(1100, new ItemStack(ItemIds.Poultice, 2), [ItemIds.HerbYarrow, ItemIds.HerbYarrow, ItemIds.HerbYarrow, ItemIds.HerbYarrow, ItemIds.ReedStalk, ItemIds.ReedStalk]),
        // mit Lavendel statt der vierten Schafgarbe: der Lavendel macht ihn nicht schlechter, so findet jede Wiese ihren Umschlag
        new(1101, new ItemStack(ItemIds.Poultice, 2), [ItemIds.HerbYarrow, ItemIds.HerbYarrow, ItemIds.HerbYarrow, ItemIds.HerbLavender, ItemIds.ReedStalk, ItemIds.ReedStalk]),
    ];
}

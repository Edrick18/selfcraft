using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Heilmittel, Teil „Tinkturen und Tränke“: die Kräutertinktur (Bronzezeit) und der Heiltrank (Eisenzeit). Beide entstehen wie Gerbbrühe,
/// Wein und Met im Fass, werden im Holzeimer getragen und mit dem Tonbecher geschöpft; ein Becher davon heilt (<see cref="Healing"/>),
/// ist aber kein Getränk der <see cref="Drinks"/> und keine Nahrung. Der Weg, alles je Liter und alle Zahlen vorläufig, von Claude gesetzt:
/// <list type="number">
/// <item>Wodka (aus der Destille, im Eimer ins Fass) mit einer Handvoll Schafgarbe oder Lavendel: <see cref="HerbsPerLiter"/> je Liter Wodka,
/// ganz oder gar nicht, sofort Kräutertinktur. Aus einem Liter Wodka werden <see cref="YieldPerLiter"/> Liter, also zwei Becher: der Wodka wird mit
/// dem Kräuterauszug gestreckt, ein Becher braucht nur einen halben Liter Wodka (Destille: ein Liter sind 50 Malz und 200 s). Damit das Ergebnis ins
/// Fass passt, fasst es vom Wodka nur <see cref="Barrels.Liters"/> geteilt durch zwei, also 25 l (<see cref="Barrels.CapacityOf"/>).</item>
/// <item>Kräutertinktur mit Honigwaben (<see cref="CombsPerLiter"/> je Liter Tinktur) oder mit Honig aus dem Eimer (ein
/// Liter je Liter, es muss für die ganze Tinktur im Fass reichen, siehe <see cref="Blends"/>): Honigtinktur, eine Zwischenstufe, die man nur
/// im Fass und im Eimer kennt.</item>
/// <item>Honigtinktur mit Lavendel (<see cref="LavenderPerLiter"/> je Liter): Heiltrank.</item>
/// </list>
/// Ab der Tinktur ist alles je Liter, also je Becher (ein Becher schöpft einen Liter). Der Heiltrank kostet je Becher so mehr als die Tinktur: dazu Honig
/// und noch einmal Lavendel; dafür heilt er mehr und länger.
/// </summary>
public static class HealingTinctures
{
    /// <summary>So viele Kräuter (Schafgarbe oder Lavendel, eine Handvoll) setzen einen Liter Wodka zur Tinktur an.</summary>
    public const int HerbsPerLiter = 2;

    /// <summary>So viele Liter Kräutertinktur (und damit Becher) gibt ein Liter Wodka mit seinen Kräutern: der Wodka wird gestreckt, ein Becher braucht einen halben Liter.</summary>
    public const int YieldPerLiter = 2;

    /// <summary>
    /// So viele Honigwaben je Liter (Becher) Kräutertinktur: eine weniger, als die Presse für einen Liter Honig braucht (<see cref="Drinks.CombsPerLiter"/>), damit der
    /// Trank je Lebenspunkt nicht das teuerste Mittel ist. Wer den Honig presst, zahlt eine Wabe mehr, behält dafür aber das Wachs.
    /// </summary>
    public const int CombsPerLiter = 2;

    /// <summary>So viel Lavendel je Liter Honigtinktur bis zum Heiltrank.</summary>
    public const int LavenderPerLiter = 3;

    /// <summary>Kachel der Tinktur und des Tranks als Becher und im Fass: Nummern im Bereich der Tinkturen (0 bis 14), je drei hintereinander.</summary>
    public const int CupTile0 = 0, DropTile0 = 2, BucketTile0 = 5, TopTile0 = 8;

    /// <summary>
    /// Wirkung eines Bechers Kräutertinktur (Bronzezeit): schnell, mit dem Branntwein ein wenig Rausch. Abgeglichen (docs/Heilmittel-Zahlen.md): vorher
    /// 4 + 4 in 15 s in 1,2 s, mit 3,3 Leben/s sofort schneller als jeder Verband der Zeit und der folgenden; jetzt 3,5 + 4 in 14 s in 1,8 s, ein
    /// wenig weniger als die Salbe (8) und gleich dem Honigverband (7,5): sie darf mit ihrem Zusatz etwas schwächer sein als der beste Verband der Zeit.
    /// </summary>
    public static readonly HealInfo TinctureHeal = new(3.5f, 4, 14, 1.8f, Alcohol: 0.08f, Leftover: ItemIds.Cup, Epoch: Epoch.Bronze);

    /// <summary>
    /// Wirkung eines Bechers Heiltrank (Eisenzeit): mehr, und länger. Vorher 6 + 8 in 30 s mit 14 gesamt, mehr als der Gewachste der Zeit (10) und
    /// als der Verbandskasten der folgenden Zeit (12): jetzt 3,5 + 5,5 in 22 s mit 9, knapp unter dem Gewachsten (9,5), mehr und länger als die Tinktur.
    /// </summary>
    public static readonly HealInfo DraughtHeal = new(3.5f, 5.5f, 22, 1.8f, Alcohol: 0.04f, Leftover: ItemIds.Cup, Epoch: Epoch.Iron);

    /// <summary>
    /// Eine Flüssigkeit dieses Teils: Name, Liter im Fass, Eimer damit und der Becher davon (0 = nur eine Zwischenstufe, man kann sie nicht
    /// anwenden). <paramref name="Key"/> ist der Anfang der Kennwörter, <paramref name="Index"/> ordnet die Kacheln zu.
    /// </summary>
    public sealed record Brew(string Key, string Name, ushort Liquid, ushort Bucket, ushort Cup, int Index)
    {
        public int DropTile => Tile(DropTile0 + Index);
        public int BucketTile => Tile(BucketTile0 + Index);

        /// <summary>Oberfläche der Flüssigkeit (für den Becher am Boden).</summary>
        public int TopTile => Tile(TopTile0 + Index);
    }

    public static readonly Brew[] All =
    [
        new("tincture", "Kräutertinktur", ItemIds.TinctureLiquid, ItemIds.BucketTincture, ItemIds.Tincture, 0),
        new("honey_tincture", "Honigtinktur", ItemIds.HoneyTinctureLiquid, ItemIds.BucketHoneyTincture, 0, 1),
        new("healing_draught", "Heiltrank", ItemIds.DraughtLiquid, ItemIds.BucketDraught, ItemIds.HealingDraught, 2),
    ];

    public static Brew? ByLiquid(ushort id) => id == 0 ? null : Array.Find(All, b => b.Liquid == id);
    public static Brew? ByBucket(ushort id) => id == 0 ? null : Array.Find(All, b => b.Bucket == id);
    public static Brew? ByCup(ushort id) => id == 0 ? null : Array.Find(All, b => b.Cup == id);

    /// <summary>Kachel eines Bereichsplatzes <paramref name="k"/> (0 bis 14) dieses Teils im Atlas.</summary>
    public static int Tile(int k) => BlockRegistry.TileHeal0 + BlockRegistry.HealHerbTiles + BlockRegistry.HealBandageTiles + k;

    /// <summary>So viele Spielstunden ziehen Kräuter im Wodka und Lavendel in der Honigtinktur; Honig löst sich sofort (vorläufig, Claude).</summary>
    public const double SteepHours = 24;

    /// <summary>Die Fassrezepte (je Liter der Flüssigkeit im Fass, beim ersten je Liter Wodka): in <see cref="Barrels.All"/> aufgenommen, damit Eimer und Fass sie wie die anderen kennen.</summary>
    public static IEnumerable<Barrels.Recipe> BarrelRecipes() =>
    [
        new(ItemIds.VodkaLiquid, ItemIds.HerbYarrow, HerbsPerLiter, ItemIds.TinctureLiquid, 0, YieldPerLiter, Hours: SteepHours),
        new(ItemIds.VodkaLiquid, ItemIds.HerbLavender, HerbsPerLiter, ItemIds.TinctureLiquid, 0, YieldPerLiter, Hours: SteepHours),
        new(ItemIds.TinctureLiquid, ItemIds.Honeycomb, CombsPerLiter, ItemIds.HoneyTinctureLiquid, 0, 1),
        new(ItemIds.HoneyTinctureLiquid, ItemIds.HerbLavender, LavenderPerLiter, ItemIds.DraughtLiquid, 0, 1, Hours: SteepHours),
    ];

    /// <summary>
    /// Honig aus dem Eimer in Kräutertinktur im Fass: ein Liter je Liter; es muss für die ganze
    /// Tinktur im Fass reichen, also höchstens ein Eimer (10 l). Wie die Waben ergibt es Honigtinktur.
    /// </summary>
    public static IEnumerable<Barrels.Blend> Blends() => [new(ItemIds.TinctureLiquid, ItemIds.HoneyLiquid, ItemIds.HoneyTinctureLiquid, 1)];

    /// <summary>Wo man die Dinge dieses Teils findet, falls nicht (nur) hergestellt; null, wenn es nicht diesen Teil betrifft. Hier wird alles im Fass angesetzt.</summary>
    public static string? Source(ushort id) => null;

    public static IEnumerable<ItemDef> Defs()
    {
        yield return new ItemDef(ItemIds.Tincture, "tincture", "Kräutertinktur", Tile(CupTile0), Stack: 8, Heal: TinctureHeal);
        yield return new ItemDef(ItemIds.HealingDraught, "healing_draught", "Heiltrank", Tile(CupTile0 + 1), Stack: 8, Heal: DraughtHeal);
        foreach (var b in All)
        {
            yield return new ItemDef(b.Liquid, $"{b.Key}_liquid", $"{b.Name} (Liter)", b.DropTile);
            yield return new ItemDef(b.Bucket, $"bucket_{b.Key}", $"Eimer mit {b.Name}", b.BucketTile, Stack: 1);
        }
    }

    /// <summary>Kachel der Oberfläche in einem Becher dieses Teils (für das Modell am Boden), -1 für einen anderen Gegenstand.</summary>
    public static int TopTileOfCup(ushort id) => ByCup(id) is { } b ? b.TopTile : -1;

    /// <summary>Rezeptnummern 1150–1169 (Raster): hier gibt es keine, alles läuft im Fass.</summary>
    public static IEnumerable<Recipe> Recipes() => [];

    private static string NameOf(ushort id, string fallback) => ItemRegistry.Exists(id) ? ItemRegistry.Get(id).Name : fallback;

    /// <summary>
    /// Wege für das Nachschlagewerk zu den beiden Bechern (die Fass-Schritte zu den Flüssigkeiten stehen schon über <see cref="Barrels.All"/>
    /// in den Wegen der Ausstattung). Jeder Weg zeigt eine Zutat; der Hinweis erzählt den ganzen Weg.
    /// </summary>
    public static IEnumerable<ProcessRecipe> Processes()
    {
        string yarrow = NameOf(ItemIds.HerbYarrow, "Schafgarbe"), lavender = NameOf(ItemIds.HerbLavender, "Lavendel");
        const string scoop = "Mit dem Tonbecher am Fass schöpfen (1 Becher = 1 l); mit einem leeren Holzeimer holt man bis zu 10 l heraus.";
        int wodkaMax = Barrels.CapacityOf(ItemIds.VodkaLiquid);
        foreach (var (herb, herbName) in new[] { (ItemIds.HerbYarrow, yarrow), (ItemIds.HerbLavender, lavender) })
            yield return new ProcessRecipe(ContainerKind.Barrel, herb, ItemIds.Tincture, HerbsPerLiter, YieldPerLiter, ItemIds.Cup,
                $"Wodka (aus der Destille) mit dem Holzeimer ins Fass gießen (höchstens {wodkaMax} l) und {HerbsPerLiter} {herbName} je Liter Wodka ins Feld „Zutat“ legen; "
                + $"für den ganzen Wodka muss es reichen, dann wird er {Barrels.After(SteepHours)} zur Kräutertinktur. Aus 1 l Wodka werden {YieldPerLiter} l, also {YieldPerLiter} Becher. "
                + $"Schafgarbe und Lavendel sind gleich gut. {scoop}");
        yield return new ProcessRecipe(ContainerKind.Barrel, ItemIds.Honeycomb, ItemIds.HealingDraught, CombsPerLiter, 1, ItemIds.Cup,
            $"Erster Schritt: Kräutertinktur im Fass mit {CombsPerLiter} Honigwaben je Liter Tinktur (ein Liter ist ein Becher) ansetzen: es wird Honigtinktur, "
            + $"die man noch nicht schöpfen kann. Dann braucht sie {LavenderPerLiter} {lavender} je Liter.");
        yield return new ProcessRecipe(ContainerKind.Barrel, ItemIds.BucketHoney, ItemIds.HealingDraught, 1, 1, ItemIds.Cup,
            "Erster Schritt, statt der Waben: Honig aus der Obstpresse im Holzeimer ins Fass mit Kräutertinktur gießen, ein Liter je Liter Tinktur. "
            + $"Es muss für die ganze Tinktur im Fass reichen (also höchstens ein Eimer, {Barrels.BucketLiters} l); was übrig ist, bleibt im Eimer. Es wird Honigtinktur; dann folgt der Lavendel.");
        yield return new ProcessRecipe(ContainerKind.Barrel, ItemIds.HerbLavender, ItemIds.HealingDraught, LavenderPerLiter, 1, ItemIds.Cup,
            $"Zweiter Schritt: Honigtinktur im Fass mit {LavenderPerLiter} {lavender} je Liter ansetzen, {Barrels.After(SteepHours)} ist es Heiltrank. {scoop} "
            + $"Aus 1 l Wodka am Anfang werden so {YieldPerLiter} Becher Heiltrank.");
    }
}

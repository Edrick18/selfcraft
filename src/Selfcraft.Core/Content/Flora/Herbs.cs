using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Die Kräuter der Gruppe Wiese (<see cref="Meadow"/>), dazu die Glockenblume. Sie sind Wildblumen wie die des Pakets Water (<see cref="WildFlower"/>: Klima, Fleck,
/// Bienen, Karte, Topf), wachsen aber in ihrer eigenen Schicht der Welt (<c>TerrainGenerator.HerbAt</c>). Arten nach Vintage Story (herb.json), dort nur Zierde;
/// Fundorte nach der echten Pflanze. Kennungen: nie umnummerieren, nur hinten anfügen.
/// </summary>
public static class Herbs
{
    public const int Count = 19;

    public const ushort Basil = BlockIds.Herb0, Chamomile = Basil + 1, Cilantro = Basil + 2, Marjoram = Basil + 3, Mint = Basil + 4, Saffron = Basil + 5, Sage = Basil + 6,
        Thyme = Basil + 7, Angelica = Basil + 8, Arnica = Basil + 9, Chicory = Basil + 10, Coltsfoot = Basil + 11, Foxglove = Basil + 12, Horehound = Basil + 13,
        Marigold = Basil + 14, Rockrose = Basil + 15, Rosemary = Basil + 16, Borage = Basil + 17, Bellflower = Basil + 18;

    public static readonly IReadOnlyList<WildFlower> All =
    [
        new(Basil, "basil", "Basilikum", FlowerForm.Basil)
        {
            Temp = (15, 28), Rain = (0.35, 0.75), Forest = (0, 0.5), Weight = 1, Radius = 4, Density = 0.13, Height = 0.6, MapColor = "Grün",
            Look = "Buschig, mit gewölbten, glänzend hellgrünen Blättern und weißen Blütchen an den Spitzen.", Where = "auf warmen Wiesen mit genug Regen",
        },
        new(Chamomile, "chamomile", "Kamille", FlowerForm.Chamomile)
        {
            Temp = (4, 18), Rain = (0.3, 0.65), Forest = (0, 0.5), Weight = 1.3, Radius = 6, Density = 0.17, Height = 0.55,
            Look = "Kleine weiße Strahlenblüten mit hoch gewölbter gelber Mitte über fein gefiedertem Laub.", Where = "auf offenen Wiesen in milder Gegend",
        },
        new(Cilantro, "cilantro", "Koriander", FlowerForm.Cilantro)
        {
            Temp = (12, 27), Rain = (0.2, 0.5), Forest = (0, 0.45), Weight = 1, Radius = 4, Density = 0.13, Height = 0.6,
            Look = "Fächerförmige, gelappte Blätter und lockere weißrosa Dolden.", Where = "auf trockenen, warmen Wiesen",
        },
        new(Marjoram, "marjoram", "Majoran", FlowerForm.Marjoram)
        {
            Temp = (10, 24), Rain = (0.2, 0.5), Forest = (0, 0.55), Weight = 1, Radius = 4, Density = 0.14, Height = 0.5, MapColor = "Rosa",
            Look = "Rötliche Stängel mit kleinen runden, graugrünen Blättern und knotigen, blassrosa Blütenköpfchen.", Where = "auf warmen, eher trockenen Hängen",
        },
        new(Mint, "mint", "Minze", FlowerForm.Mint)
        {
            Temp = (3, 18), Rain = (0.55, 1), Forest = (0, 0.7), ClearingRain = 0.65, Weight = 1.2, Radius = 5, Density = 0.2, Height = 0.6, MapColor = "Violett",
            Look = "Dicht stehende Stängel mit gesägten Blättern, paarweise über Kreuz, und blasslila Ähren.", Where = "wo es kühl und feucht ist, auch auf Lichtungen",
        },
        new(Saffron, "saffron", "Safran", FlowerForm.Saffron)
        {
            Temp = (10, 24), Rain = (0.15, 0.45), Forest = (0, 0.4), Weight = 0.5, Radius = 3, Density = 0.12, Height = 0.35, MapColor = "Violett",
            Look = "Eine niedrige violette Krokusblüte, aus der drei lange rote Fäden hängen, zwischen grasartigen Blättern.", Where = "selten auf trockenen, sonnigen Wiesen",
        },
        new(Sage, "sage", "Salbei", FlowerForm.Sage)
        {
            Temp = (9, 23), Rain = (0.2, 0.5), Forest = (0, 0.5), Weight = 1, Radius = 5, Density = 0.12, Height = 0.7, MapColor = "Blau",
            Look = "Lange, samtig graugrüne Blätter und lockere Quirle blauvioletter Lippenblüten.", Where = "auf warmen, eher trockenen Wiesen",
        },
        new(Thyme, "thyme", "Thymian", FlowerForm.Thyme)
        {
            Temp = (5, 22), Rain = (0.15, 0.45), Forest = (0, 0.5), Weight = 1.1, Radius = 4, Density = 0.2, Height = 0.3, MapColor = "Rosa",
            Look = "Ein flaches Polster aus dünnen Zweigen, winzigen Blättern und rosa Köpfchen.", Where = "auf mageren, trockenen Wiesen",
        },
        new(Angelica, "angelica", "Engelwurz", FlowerForm.Angelica)
        {
            Temp = (-6, 10), Rain = (0.5, 1), Forest = (0, 0.75), Weight = 1.3, Radius = 5, Density = 0.07, Height = 1, MapColor = "Grün",
            Look = "Mannshoch wirkend, mit dicken purpurnen Stängeln und kugeligen grünlich weißen Dolden.", Where = "in kalten, nassen Gegenden",
        },
        new(Arnica, "arnica", "Arnika", FlowerForm.Arnica)
        {
            Temp = (-4, 10), Rain = (0.3, 0.85), Forest = (0, 0.6), Weight = 2.2, Radius = 5, Density = 0.09, Mountain = true, Height = 0.55, MapColor = "Orange",
            Look = "Ein einzelner Stängel über einer flachen Blattrosette, obenauf eine zerzauste dottergelbe Strahlenblüte.", Where = "nur auf Bergwiesen in kühler Gegend",
        },
        new(Chicory, "chicory", "Chicorée", FlowerForm.Chicory)
        {
            Temp = (6, 21), Rain = (0.25, 0.7), Forest = (0, 0.5), Weight = 1, Radius = 6, Density = 0.09, Height = 0.8, MapColor = "Blau",
            Look = "Sparrige, fast kahle Stängel mit himmelblauen Strahlenblüten; die Wegwarte.", Where = "auf offenen Wiesen in milder Gegend",
        },
        new(Coltsfoot, "coltsfoot", "Huflattich", FlowerForm.Coltsfoot)
        {
            Temp = (-3, 13), Rain = (0.45, 1), Forest = (0, 0.6), ClearingRain = 0.6, Weight = 1, Radius = 4, Density = 0.14, Height = 0.4, MapColor = "Gelb",
            Look = "Schuppige Stängel mit gelben Blüten aus feinen Strahlen, darunter große hufförmige Blätter.", Where = "wo es kühl und feucht ist",
        },
        new(Foxglove, "foxglove", "Fingerhut", FlowerForm.Foxglove)
        {
            Temp = (3, 16), Rain = (0.45, 0.95), Forest = (0.4, 0.8), ClearingRain = 0.5, Weight = 1.2, Radius = 4, Density = 0.09, Height = 0.95, MapColor = "Rosa",
            Look = "Eine hohe Kerze, an der alle purpurrosa Glocken nach einer Seite hängen, innen gefleckt.", Where = "am Waldrand und auf Lichtungen in kühler, feuchter Gegend",
        },
        new(Horehound, "horehound", "Gewöhnlicher Andorn", FlowerForm.Horehound)
        {
            Temp = (8, 25), Rain = (0.08, 0.4), Forest = (0, 0.4), Weight = 1, Radius = 4, Density = 0.12, Height = 0.6,
            Look = "Weißfilzige Stängel mit runzligen runden Blättern und dichten weißen Blütenquirlen in jeder Achsel.", Where = "in trockenen Steppen und auf dürren Wiesen",
        },
        new(Marigold, "marigold", "Ringelblume", FlowerForm.Marigold)
        {
            Temp = (9, 24), Rain = (0.3, 0.7), Forest = (0, 0.5), Weight = 1, Radius = 5, Density = 0.12, Height = 0.5, MapColor = "Orange",
            Look = "Kräftige Stängel mit großen, dicht gefüllten orangen Blüten und langen hellgrünen Blättern.", Where = "auf Wiesen in milder und warmer Gegend",
        },
        new(Rockrose, "rockrose", "Zistrose", FlowerForm.Rockrose)
        {
            Temp = (14, 29), Rain = (0.1, 0.4), Forest = (0, 0.55), Weight = 1.1, Radius = 5, Density = 0.1, Height = 0.7, MapColor = "Rosa",
            Look = "Ein kleiner Strauch mit schmalen dunklen Blättern und großen, knittrigen rosa Schalenblüten mit gelber Mitte.", Where = "in heißen, trockenen Gegenden",
        },
        new(Rosemary, "rosemary", "Rosmarin", FlowerForm.Rosemary)
        {
            Temp = (13, 27), Rain = (0.12, 0.45), Forest = (0, 0.5), Weight = 1.1, Radius = 5, Density = 0.1, Height = 0.75, MapColor = "Blau",
            Look = "Ein holziger Busch aus aufrechten Zweigen voller Nadelblätter, dazwischen blassblaue Blütchen.", Where = "in warmen, trockenen Gegenden",
        },
        new(Borage, "borage", "Borretsch", FlowerForm.Borage)
        {
            Temp = (6, 22), Rain = (0.35, 0.75), Forest = (0, 0.5), Weight = 1, Radius = 4, Density = 0.12, Height = 0.65, MapColor = "Blau",
            Look = "Borstige Stängel mit nickenden leuchtend blauen Sternblüten und breiten rauen Blättern.", Where = "auf Wiesen in milder Gegend",
        },
        new(Bellflower, "bellflower", "Glockenblume", FlowerForm.Bellflower)
        {
            Temp = (1, 16), Rain = (0.35, 0.85), Forest = (0, 0.65), ClearingRain = 0.45, Weight = 1.3, Radius = 6, Density = 0.12, Height = 0.7, MapColor = "Violett",
            Look = "Dünne, aufrechte Stängel mit weit offenen blauvioletten Glocken, einzeln an der Seite.", Where = "auf kühlen Wiesen und Lichtungen",
        },
    ];

    public static bool Is(ushort block) => block is >= BlockIds.Herb0 and < BlockIds.Herb0 + Count;

    public static WildFlower? Of(ushort block) => Is(block) ? All[block - BlockIds.Herb0] : null;
}

/// <summary>
/// Kräuterbündel: vier frische Kräuter mit Schnur gebunden. Unter eine Decke oder einen Balken gehängt (oder am Trockengestell) trocknen sie; das trockene Bündel
/// bleibt als Schmuck hängen oder wird zu <see cref="Portions"/> Portionen getrockneter Kräuter zerrieben. In Vintage Story ist das Bündel nur Zierde.
/// </summary>
public static class HerbBundles
{
    public const int PerBundle = 4, Portions = 6;

    /// <summary>Spielstunden bei 15 °C, bis ein aufgehängtes Bündel trocken ist (Vintage Story kennt dafür keine Zeit).</summary>
    public const double DryHours = 48;

    public readonly record struct Bundle(string Key, string Name, ushort Herb, HerbForm Look);

    /// <summary>Die Reihenfolge steckt in Kennungen: nur hinten anfügen, höchstens 30.</summary>
    public static readonly IReadOnlyList<Bundle> All =
    [
        .. Herbs.All.Take(18).Select(h => new Bundle(h.Key, h.Name, h.Id, LookOf(h.Id))),
        new("lavender", "Lavendel", ItemIds.HerbLavender, new(Tint.GreyLeaf, Tint.Lavender)),
        new("yarrow", "Schafgarbe", ItemIds.HerbYarrow, new(Tint.Leaf, Tint.White)),
        new("mugwort", "Beifuß", WildFlowers.Mugwort, new(Tint.GreyLeaf, Tint.Straw)),
    ];

    public static int Count => All.Count;

    /// <summary>Lässt sich dieses Kraut bündeln?</summary>
    public static bool Binds(ushort herb) => All.Any(b => b.Herb == herb);

    public static ushort Fresh(int i) => (ushort)(BlockIds.HerbBundle0 + i);

    public static ushort Dried(int i) => (ushort)(BlockIds.DriedHerbBundle0 + i);

    public static int IndexOf(ushort block) => Meadow.IsFreshBundle(block) ? block - BlockIds.HerbBundle0 : Meadow.IsDriedBundle(block) ? block - BlockIds.DriedHerbBundle0 : -1;

    /// <summary>Laub und Blüten im Bündel.</summary>
    private static HerbForm LookOf(ushort herb) => herb switch
    {
        Herbs.Basil => new(Tint.BrightLeaf, Tint.White),
        Herbs.Chamomile => new(Tint.Leaf, Tint.White, Tint.Yellow),
        Herbs.Cilantro => new(Tint.BrightLeaf, Tint.PalePink),
        Herbs.Marjoram => new(Tint.GreyLeaf, Tint.PalePink),
        Herbs.Mint => new(Tint.Leaf, Tint.PaleViolet),
        Herbs.Saffron => new(Tint.Leaf, Tint.Violet, Tint.Red),
        Herbs.Sage => new(Tint.GreyLeaf, Tint.BlueViolet),
        Herbs.Thyme => new(Tint.DarkLeaf, Tint.Pink),
        Herbs.Angelica => new(Tint.Leaf, Tint.GreenWhite, Tint.Purple),
        Herbs.Arnica => new(Tint.Leaf, Tint.Gold),
        Herbs.Chicory => new(Tint.DarkLeaf, Tint.SkyBlue),
        Herbs.Coltsfoot => new(Tint.Leaf, Tint.Yellow),
        Herbs.Foxglove => new(Tint.Leaf, Tint.Magenta),
        Herbs.Horehound => new(Tint.WoolLeaf, Tint.White),
        Herbs.Marigold => new(Tint.BrightLeaf, Tint.Orange),
        Herbs.Rockrose => new(Tint.DarkLeaf, Tint.Pink, Tint.Yellow),
        Herbs.Rosemary => new(Tint.Needle, Tint.PaleBlue),
        _ => new(Tint.GreyLeaf, Tint.Blue),
    };
}

/// <summary>Farben eines Bündels: Laub, Blüten, dazu eine dritte (Mitte, Fäden, Stängel).</summary>
public readonly record struct HerbForm(Tint Leaf, Tint Bloom, Tint? Third = null);

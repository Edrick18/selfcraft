using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    /// <summary>Pilze (<see cref="Mushrooms"/>): 12500–12599. Steinpilz und Fliegenpilz behalten ihre alten Nummern (<see cref="Mushroom0"/>).</summary>
    public const ushort ShroomFrom = 12500, ShroomTo = 12600;

    /// <summary>Baumpilze: ab hier vier Kennungen je Art, je nachdem, auf welcher Seite der Stamm steht (<see cref="Mushrooms.Side"/>).</summary>
    public const ushort TrunkShroom0 = 12532;
}

/// <summary>Wo eine Art wächst: unter Bäumen, auf der offenen Wiese oder an der Rinde.</summary>
public enum ShroomPlace : byte { Woods, Meadow, Trunk }

/// <summary>
/// Wovon eine Art lebt; manche nehmen mehreres. Danach richtet sich, worauf man sie anbauen kann: totes Holz (liegender Stamm), Stroh, Kompost und Mist, der Boden der Wiese oder die
/// Wurzeln eines lebenden Baums.
/// </summary>
[Flags]
public enum ShroomDiet : byte { None = 0, DeadWood = 1, Straw = 2, Compost = 4, Meadow = 8, LivingTree = 16 }

/// <summary>Bei welchen Bäumen: bei allen, bei Laubbäumen, bei Nadelbäumen oder nur bei denen der Tropen.</summary>
public enum ShroomWood : byte { Any, Leaf, Needle, Tropical }

/// <summary>
/// Eine Pilzart. Klima, Baum, Häufigkeit und Wirkung stehen in Vintage Story 1.22.7 (<c>worldgen/blockpatches/mushroom.json</c>, <c>blocktypes/plant/mushroom*.json</c>), Farben und
/// Körper (<see cref="ShroomLook"/>) sind eigene. Name und Wirkung in dieser Tabelle gehören zu keiner Art: Jede Welt mischt beide neu (<see cref="ShroomLore"/>).
/// </summary>
/// <param name="Key">Englischer Name im Spielstand.</param>
/// <param name="TableName">Ein deutscher Artname; welche Art so heißt, sagt die Welt.</param>
/// <param name="MinT">Kleinstes Jahresmittel in °C.</param>
/// <param name="MaxT">Größtes Jahresmittel in °C.</param>
/// <param name="Amount">Häufigkeit („chance“ dort): auf der Wiese Versuche je Chunk-Säule, unter und an Bäumen ein Faktor je Baum (<c>TerrainGenerator.Mushrooms.cs</c>).</param>
/// <param name="Diet">Wovon sie lebt.</param>
/// <param name="TableEffect">Eine Wirkung; welche Art sie hat, sagt die Welt.</param>
public sealed record Mushroom(string Key, string TableName, ShroomPlace Place, ShroomWood Wood, double MinT, double MaxT, double Amount, ShroomDiet Diet,
    ShroomEffect TableEffect = default)
{
    // Nur zum Mischen (ShroomLore): Wer Namen oder Wirkung zeigt, fragt die Welt
    internal string TableName { get; } = TableName;
    internal ShroomEffect TableEffect { get; } = TableEffect;

    /// <summary>So heißt die Art in der Welt, in der gerade gerechnet wird (<see cref="ShroomLore.Here"/>).</summary>
    public string Name => ShroomLore.Here.Name(this);

    /// <summary>Nummer in der Tabelle.</summary>
    public int Index { get; init; }

    /// <summary>Block und Gegenstand; bei Baumpilzen die erste von vier Seiten.</summary>
    public ushort Id { get; init; }

    public bool OnTrunk => Place == ShroomPlace.Trunk;

    /// <summary>Der Name nach „mit“: Gemüsesuppe mit Grünem Knollenblätterpilz.</summary>
    public string With => Name.Split(' ') is [var how, var noun] && (how.EndsWith("er") || how.EndsWith("es")) ? $"{how[..^1]}m {noun}" : Name;

    /// <summary>
    /// Wächst sie bei dieser Baumart (unter ihr, an ihrem Stamm, auf ihrem Holz)? Die Bäume der Tropen haben ihre eigenen Pilze, Laubbaum heißt hier einer der übrigen; Bambus ist
    /// kein Baum.
    /// </summary>
    public bool Likes(TreeKind tree) => tree is not (TreeKind.GreenBamboo or TreeKind.BrownBamboo) && Wood switch
    {
        ShroomWood.Needle => Larder.IsConifer(tree),
        ShroomWood.Tropical => IsTropical(tree),
        ShroomWood.Leaf => !Larder.IsConifer(tree) && !IsTropical(tree),
        _ => true,
    };

    private static bool IsTropical(TreeKind tree) => tree is TreeKind.Kapok or TreeKind.Ebony or TreeKind.Purpleheart;

    /// <summary>Der Zunderschwamm ist hart wie Holz: Er vergeht weder bei Frost noch nach seiner Zeit.</summary>
    public bool Lasts => Key == "tinder_fungus";
}

/// <summary>Alle Pilzarten in einer Tabelle.</summary>
public static class Mushrooms
{
    /// <summary>Über so viele Sekunden verteilt sich, was ein giftiger Pilz anrichtet.</summary>
    public const float EffectSeconds = 10;

    /// <summary>Unter diesem Anteil des höchsten Regens wächst keiner.</summary>
    public const double LeastRain = 0.4;

    /// <summary>
    /// Alle Arten. Nur ganz hinten anfügen (und in <see cref="ShroomLore.Batches"/> eintragen), nie umstellen: An der Reihenfolge hängen die Blocknummern (<see cref="Numbered"/>) und die Zutaten gekochter Gerichte (Vorratsliste in
    /// <see cref="Items.Cooking"/>), und beides steht in Spielständen.
    /// </summary>
    public static readonly IReadOnlyList<Mushroom> All = Numbered(
    [
        // unter Bäumen
        W("bolete", "Steinpilz", ShroomWood.Any, -5, 24, 0.8, ShroomDiet.LivingTree),
        W("fly_agaric", "Fliegenpilz", ShroomWood.Any, -20, 23, 2.4, ShroomDiet.LivingTree, 6.5f, 0.4f),
        W("chanterelle", "Pfifferling", ShroomWood.Any, -1, 19, 2.4, ShroomDiet.LivingTree),
        W("morel", "Speisemorchel", ShroomWood.Any, -1, 30, 0.8, ShroomDiet.LivingTree),
        W("black_trumpet", "Totentrompete", ShroomWood.Leaf, -4, 21, 0.4, ShroomDiet.LivingTree),
        W("saffron_milkcap", "Edelreizker", ShroomWood.Needle, -10, 15, 0.4, ShroomDiet.LivingTree),
        W("indigo_milkcap", "Indigo-Reizker", ShroomWood.Any, 3, 30, 0.64, ShroomDiet.LivingTree),
        W("green_russula", "Gefelderter Grüntäubling", ShroomWood.Any, -18, 12, 0.8, ShroomDiet.LivingTree),
        W("orange_bolete", "Eichenrotkappe", ShroomWood.Leaf, 0, 10, 1.6, ShroomDiet.LivingTree),
        W("violet_webcap", "Violetter Dickfuß", ShroomWood.Leaf, -20, 12, 1.2, ShroomDiet.LivingTree),
        W("witch_hat", "Schwärzender Saftling", ShroomWood.Leaf, -15, 20, 1.6, ShroomDiet.Meadow | ShroomDiet.LivingTree),
        W("almond_mushroom", "Mandelegerling", ShroomWood.Any, 1, 21, 2.4, ShroomDiet.Compost),
        W("straw_mushroom", "Strohpilz", ShroomWood.Any, 12, 30, 1.6, ShroomDiet.Straw),
        W("lobster_mushroom", "Hummerpilz", ShroomWood.Any, -20, 30, 2, ShroomDiet.LivingTree),
        W("honey_fungus", "Hallimasch", ShroomWood.Any, 0, 30, 0.01, ShroomDiet.DeadWood),
        W("gold_cap", "Goldkappe", ShroomWood.Any, -1, 30, 0.01, ShroomDiet.Compost, 0, 1),
        W("bitter_bolete", "Gallenröhrling", ShroomWood.Any, -2, 11, 1.2, ShroomDiet.LivingTree, 1),
        W("gold_drop_milkcap", "Goldmilchling", ShroomWood.Leaf, -2, 22, 2, ShroomDiet.LivingTree, 2.5f),
        W("devils_tooth", "Blutender Korkstacheling", ShroomWood.Needle, -15, 20, 0.2, ShroomDiet.LivingTree, 2),
        W("jack_o_lantern", "Ölbaumtrichterling", ShroomWood.Any, -3, 25, 2, ShroomDiet.DeadWood, 6),
        W("elfin_saddle", "Grubenlorchel", ShroomWood.Needle, -15, 20, 0.8, ShroomDiet.LivingTree, 7),
        W("sickener", "Speitäubling", ShroomWood.Needle, -3, 27, 0.01, ShroomDiet.LivingTree, 7),
        W("earthball", "Kartoffelbovist", ShroomWood.Needle, -3, 20, 1.6, ShroomDiet.LivingTree, 8),
        W("devils_bolete", "Satansröhrling", ShroomWood.Leaf, 18, 30, 0.8, ShroomDiet.LivingTree, 10),
        W("laughing_gym", "Beringter Flämmling", ShroomWood.Needle, -10, 10, 0.01, ShroomDiet.DeadWood, 10, 0.6f),
        W("death_cap", "Grüner Knollenblätterpilz", ShroomWood.Any, -20, 20, 1.6, ShroomDiet.LivingTree, 50),
        // auf der Wiese
        M("field_mushroom", "Wiesenchampignon", 0, 10, 0.08, ShroomDiet.Meadow | ShroomDiet.Compost),
        M("puffball", "Riesenbovist", -3, 21, 0.08, ShroomDiet.Meadow),
        M("wine_cap", "Riesenträuschling", 0, 30, 0.08, ShroomDiet.Meadow | ShroomDiet.Straw),
        M("liberty_cap", "Spitzkegeliger Kahlkopf", -10, 15, 0.01, ShroomDiet.Meadow, 0, 1.4f),
        M("wavy_cap", "Blauender Kahlkopf", 3, 25, 0.01, ShroomDiet.Meadow, 0, 0.8f),
        M("blue_meanie", "Blauer Düngerling", 15, 20, 0.01, ShroomDiet.Meadow, 0, 2),
        M("fools_conecap", "Runzeliges Samthäubchen", 0, 20, 0.01, ShroomDiet.Meadow, 20),
        // am Stamm
        T("bearded_tooth", "Igelstachelbart", ShroomWood.Leaf, 0, 30, 8, ShroomDiet.DeadWood),
        T("oyster", "Austernseitling", ShroomWood.Needle, 0, 20, 6.4, ShroomDiet.DeadWood | ShroomDiet.Straw),
        T("pink_oyster", "Rosenseitling", ShroomWood.Any, 15, 20, 4, ShroomDiet.DeadWood | ShroomDiet.Straw),
        T("dryads_saddle", "Schuppiger Porling", ShroomWood.Any, -15, 20, 8, ShroomDiet.DeadWood),
        T("tinder_fungus", "Zunderschwamm", ShroomWood.Leaf, -15, 10, 12, ShroomDiet.DeadWood),
        T("sulphur_shelf", "Schwefelporling", ShroomWood.Leaf, -15, 20, 8, ShroomDiet.DeadWood),
        T("reishi", "Glänzender Lackporling", ShroomWood.Leaf, 10, 50, 3.2, ShroomDiet.DeadWood),
        T("shiitake", "Shiitake", ShroomWood.Leaf, -6, 23, 4, ShroomDiet.DeadWood),
        T("liver_mushroom", "Leberpilz", ShroomWood.Tropical, 10, 50, 8, ShroomDiet.DeadWood),
        T("deer_ear", "Hirschohr", ShroomWood.Tropical, -5, 50, 8, ShroomDiet.DeadWood),
        T("pink_bonnet", "Rosa Helmling", ShroomWood.Tropical, -5, 50, 8, ShroomDiet.DeadWood, 10),
        T("funeral_bell", "Gifthäubling", ShroomWood.Needle, -20, 50, 8, ShroomDiet.DeadWood, 40),
    ]);

    private static readonly Mushroom?[] ById = Table();

    private static Mushroom W(string key, string name, ShroomWood wood, double min, double max, double amount, ShroomDiet diet, float harm = 0, float high = 0) =>
        new(key, name, ShroomPlace.Woods, wood, min, max, amount, diet, new(harm, high));

    private static Mushroom M(string key, string name, double min, double max, double amount, ShroomDiet diet, float harm = 0, float high = 0) =>
        new(key, name, ShroomPlace.Meadow, ShroomWood.Any, min, max, amount, diet, new(harm, high));

    private static Mushroom T(string key, string name, ShroomWood wood, double min, double max, double amount, ShroomDiet diet, float harm = 0) =>
        new(key, name, ShroomPlace.Trunk, wood, min, max, amount, diet, new(harm, 0));

    /// <summary>Die Nummern folgen der Reihenfolge der Tabelle, für Boden und Stamm getrennt gezählt.</summary>
    private static IReadOnlyList<Mushroom> Numbered(Mushroom[] all)
    {
        ushort ground = BlockIds.ShroomFrom, trunk = BlockIds.TrunkShroom0;
        for (int i = 0; i < all.Length; i++)
        {
            ushort id = all[i].OnTrunk ? trunk : i < BlockIds.MushroomKinds ? (ushort)(BlockIds.Mushroom0 + i) : ground++;
            if (all[i].OnTrunk) trunk += 4;
            all[i] = all[i] with { Index = i, Id = id };
        }
        return all;
    }

    private static Mushroom?[] Table()
    {
        var table = new Mushroom?[BlockIds.ShroomTo - BlockIds.ShroomFrom];
        foreach (var m in All)
            for (int side = 0; m.Id >= BlockIds.ShroomFrom && side < (m.OnTrunk ? 4 : 1); side++) table[m.Id - BlockIds.ShroomFrom + side] = m;
        return table;
    }

    public static bool Is(ushort id) => Of(id) is not null;

    /// <summary>Lebt in diesem Boden Myzel, und stehen Pilze darauf? In gewachsener Erde und Gras ab 10 Prozent Fruchtbarkeit, nicht im Acker.</summary>
    public static bool Feeds(ushort soil) => !Soil.IsFarmland(soil) && Soil.GroundTier(soil) is >= 0 and var tier && Soil.Percent(tier) >= 10;

    /// <summary>Die Art eines Blocks oder Gegenstands, <c>null</c> bei allem anderen.</summary>
    public static Mushroom? Of(ushort id) => id >= BlockIds.ShroomFrom && id < BlockIds.ShroomTo ? ById[id - BlockIds.ShroomFrom]
        : id >= BlockIds.Mushroom0 && id < BlockIds.Mushroom0 + BlockIds.MushroomKinds ? All[id - BlockIds.Mushroom0] : null;

    /// <summary>Auf welcher Seite des Baumpilzes der Stamm steht (<see cref="Facings.Dir"/>), wie beim wilden Bienenstock.</summary>
    public static int Side(ushort id) => Of(id) is { OnTrunk: true } m ? id - m.Id : 0;

    /// <summary>
    /// Hat ein Baumpilz an dieser Stelle noch Halt? Wie in Vintage Story an jedem festen Block, nicht nur am Stamm. Ist der behauen, geschält oder gemeißelt, muss von der Seite,
    /// an der er sitzt, noch mehr als die Hälfte da sein.
    /// </summary>
    public static bool Holds(IBlockAccess world, BlockPos pos, ushort id)
    {
        var (dx, dz) = Facings.Dir(Side(id));
        var wall = pos.Offset(dx, 0, dz);
        return Lamps.Solid(world, wall, side: true) && (world is not IShapeAccess shapes || shapes.ShapeAt(wall) is not { } bits || Chiseled.SideLeft(bits, -dx, -dz) > 0.5);
    }
}

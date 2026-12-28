using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>Fischarten. Nie umnummerieren: Die Zahl steckt in der Gegenstandsnummer und geht übers Netz.</summary>
public enum FishKind : byte
{
    Perch = 0,    // Barsch
    Carp = 1,     // Karpfen
    Pike = 2,     // Hecht
    Trout = 3,    // Forelle
    Salmon = 4,   // Lachs
    Catfish = 5,  // Wels
    Herring = 6,  // Hering
    Cod = 7,      // Kabeljau
    CaveFish = 8, // Höhlenfisch
    Roach = 9,          // Rotauge
    Minnow = 10,        // Elritze
    Eel = 11,           // Aal
    Mackerel = 12,      // Makrele
    Flounder = 13,      // Flunder
    Tuna = 14,          // Thunfisch
    Butterflyfish = 15, // Falterfisch
    Parrotfish = 16,    // Papageifisch
    Surgeonfish = 17,   // Doktorfisch
    Anemonefish = 18,   // Anemonenfisch

    // Punkt 17: die späteren Arten (Zeilen in Fishes.More.cs, Figuren in FishFigures.Late.cs)
    Alewife = 19, Chub = 20, BlackCrappie = 21, WhiteCrappie = 22, YellowPerch = 23, BlackPiranha = 24, RedPiranha = 25, RainbowTrout = 26,
    LargemouthBass = 27, SmallmouthBass = 28, GrassCarp = 29, BlueCatfish = 30, ChannelCatfish = 31, ChainPickerel = 32, CohoSalmon = 33,
    NileTilapia = 34, RedTilapia = 35, Walleye = 36, Arapaima = 37, GiantArapaima = 38, WhiteSheatfish = 39, Bream = 40, Gurnard = 41,
    Haddock = 42, Hake = 43, Pollock = 44, Redfish = 45, Barracuda = 46, Grouper = 47, PinkSalmon = 48, RedSnapper = 49, Wolffish = 50,
    Amberjack = 51, MahiMahi = 52, Wreckfish = 53, Coelacanth = 54, Sturgeon = 55, BicolorAngelfish = 56, Forcepsfish = 57,
    TeardropButterflyfish = 58, SootyClownfish = 59, YellowStripeClownfish = 60, Porcupinefish = 61, LinedSurgeonfish = 62,
    WhiteThroatSurgeonfish = 63, TitanTriggerfish = 64, CreoleWrasse = 65,
}

/// <summary>Gewässer, in denen eine Art lebt.</summary>
[Flags]
public enum FishWater : byte { Lake = 1, River = 2, Sea = 4, Cave = 8 }

/// <summary>Köder an der Angel; None ist der blanke Haken. Die Zahl geht übers Netz: neue nur hinten anhängen. Die Blinker sind Kunstköder (<see cref="Lures"/>).</summary>
/// <summary>Die Zahl geht über das Netz (<see cref="Angling.LookOf"/>): nur hinten anhängen.</summary>
public enum BaitKind : byte { None, Worm, Dough, Meat, SmallFish, Spinner, BronzeSpinner, StinkMeat, StinkDough }

/// <summary>
/// Eine Fischart. Längen in Blöcken, Tempo in Blöcken je Sekunde, Temperaturen in °C (Luft an der Stelle). <paramref name="Pull"/>: wie stark
/// sie an der Schnur zieht (1 = Barsch). <paramref name="Fillets"/>: Filets aus einem mittleren Fisch. <paramref name="Shoal"/>: so viele
/// schwimmen zusammen. <paramref name="Share"/>: wie häufig sie dort ist, wo sie leben kann. Alle Zahlen vorläufig.
/// </summary>
public sealed record FishDef(FishKind Kind, string Name, FishWater Water, double MinTemp, double MaxTemp, double Length, double Swim, double Flee, float Pull,
    int Fillets, int Shoal, double Share)
{
    /// <summary>Wie gern sie beißt: am Tag, in der Dämmerung und in der Nacht (Faktor auf die Zeit bis zum Biss, größer ist besser).</summary>
    public (double Day, double Dusk, double Night) Bites { get; init; } = (1, 1.4, 0.8);

    /// <summary>Köder, die sie mag; alle anderen nimmt sie viermal seltener.</summary>
    public BaitKind[] Likes { get; init; } = [BaitKind.Worm];

    /// <summary>Halbe Höhe als Anteil der Länge: so viel Wasser braucht er über und unter sich.</summary>
    public double Thick { get; init; } = 0.2;

    /// <summary>Endung vor seinem Namen: „Kleiner Barsch“, „Kleine Forelle“, „Kleines Rotauge“.</summary>
    public string Ending { get; init; } = "r";

    // Für die späteren Arten (Punkt 17); die ersten stehen mit diesen Eigenheiten in FishWays, FishHabitat, FightStyle und Angling.

    /// <summary>Lieblingstiefe: 0 dicht unter der Fläche, 1 am Grund; null: nach <see cref="FishHabitat.Depth"/>.</summary>
    public double? Level { get; init; }

    /// <summary>So tief muss das Wasser mindestens sein (Blöcke); 0: nach der Länge.</summary>
    public int MinWater { get; init; }

    /// <summary>Lebenspunkte, wenn sie von der Staffel nach Länge abweichen; 0: nach der Länge.</summary>
    public float Life { get; init; }

    public FishTrait Traits { get; init; }

    /// <summary>Kampf an der Angel; null: die ersten Arten stehen in <see cref="FightStyle"/>.</summary>
    public FightStyle? Fight { get; init; }

    /// <summary>Wie gern sie einem Blinker aus Kupfer und aus Bronze nachjagt (<see cref="Angling.Chases"/>).</summary>
    public (double Copper, double Bronze) Chase { get; init; }

    /// <summary>Woran man sie erkennt, ein Satz für das Nachschlagewerk; leer bei den ersten Arten.</summary>
    public string Way { get; init; } = "";

    /// <summary>Der Fisch als Gegenstand.</summary>
    public ushort Item => Fishes.ItemOf(Kind);

    /// <summary>
    /// Ein Fisch hat weder Fell noch Panzer, jeder Treffer wirkt an ihm so viel stärker. Damit braucht er so viele Stiche wie früher, als die
    /// Waffen noch höhere Zahlen hatten: Das Fischen mit dem Speer bleibt, wie es war.
    /// </summary>
    public const float Soft = 2;

    /// <summary>
    /// Lebenspunkte gegen Speer, Pfeil und Klinge, gestuft wie in Vintage Story: kleine 2, mittlere wie der Karpfen 4, Hecht und Aal 6, Wels und
    /// Thunfisch 12.
    /// </summary>
    public float Health => Life > 0 ? Life : Length < 0.5 ? 2 : Length < 0.82 ? 4 : Length < 1 ? 6 : 12;
}

/// <summary>Eigenheiten der späteren Arten: Räuber, weidet an Korallen, bleibt bei einer Seeanemone, immer in Fahrt.</summary>
[Flags]
public enum FishTrait : byte { None = 0, Hunts = 1, Grazes = 2, KeepsHome = 4, Roves = 8 }

/// <summary>Fische: Arten und wo sie leben. Gegenstände in <see cref="FishItems"/>, das Leben im Wasser in <c>GameServer.Fishes.cs</c>.</summary>
public static partial class Fishes
{
    public static readonly ModernKind[] Kinds = [];

    public static readonly FishDef[] All =
    [
        new(FishKind.Perch, "Barsch", FishWater.Lake | FishWater.River, -5, 26, 0.35, 0.9, 3.2, 1.0f, 1, 4, 1.0) { Likes = [BaitKind.Worm, BaitKind.SmallFish] },
        new(FishKind.Carp, "Karpfen", FishWater.Lake, 6, 32, 0.6, 0.6, 2.4, 1.7f, 3, 2, 0.8) { Likes = [BaitKind.Dough, BaitKind.Worm] },
        new(FishKind.Pike, "Hecht", FishWater.Lake | FishWater.River, -5, 24, 0.85, 0.7, 4.6, 2.4f, 3, 1, 0.35) { Likes = [BaitKind.SmallFish, BaitKind.Meat] },
        new(FishKind.Trout, "Forelle", FishWater.River | FishWater.Lake, -8, 16, 0.45, 1.3, 4.2, 1.4f, 2, 2, 0.9) { Likes = [BaitKind.Worm], Ending = "" },
        new(FishKind.Salmon, "Lachs", FishWater.River | FishWater.Sea, -10, 14, 0.8, 1.4, 4.4, 2.2f, 4, 2, 0.5) { Likes = [BaitKind.Worm, BaitKind.SmallFish] },
        new(FishKind.Catfish, "Wels", FishWater.Lake | FishWater.River, 8, 34, 1.3, 0.5, 2.8, 3.4f, 6, 1, 0.2)
            { Bites = (0.3, 1.2, 1.8), Likes = [BaitKind.Meat, BaitKind.SmallFish] },
        new(FishKind.Herring, "Hering", FishWater.Sea, -10, 24, 0.3, 1.2, 3.6, 0.8f, 1, 9, 1.0) { Likes = [BaitKind.Worm, BaitKind.Dough] },
        new(FishKind.Cod, "Kabeljau", FishWater.Sea, -15, 14, 0.8, 0.7, 2.8, 2.0f, 4, 3, 0.7) { Likes = [BaitKind.SmallFish, BaitKind.Meat] },
        new(FishKind.CaveFish, "Höhlenfisch", FishWater.Cave, -30, 40, 0.25, 0.5, 2.0, 0.7f, 1, 3, 1.0) { Bites = (1, 1, 1), Likes = [BaitKind.Worm] },
        new(FishKind.Roach, "Rotauge", FishWater.Lake | FishWater.River, -3, 28, 0.3, 0.85, 3.4, 0.8f, 1, 7, 1.0) { Likes = [BaitKind.Dough, BaitKind.Worm], Ending = "s" },
        new(FishKind.Minnow, "Elritze", FishWater.River | FishWater.Lake, -8, 18, 0.18, 0.9, 3.4, 0.4f, 1, 10, 0.8) { Likes = [BaitKind.Worm], Ending = "" },
        new(FishKind.Eel, "Aal", FishWater.River | FishWater.Lake, 3, 30, 0.9, 0.55, 3.2, 1.9f, 2, 1, 0.3)
            { Bites = (0.15, 1, 1.9), Likes = [BaitKind.Worm, BaitKind.SmallFish], Thick = 0.09 },
        new(FishKind.Mackerel, "Makrele", FishWater.Sea, 3, 26, 0.4, 1.8, 5.4, 1.3f, 1, 9, 0.9) { Likes = [BaitKind.SmallFish, BaitKind.Worm], Thick = 0.16, Ending = "" },
        new(FishKind.Flounder, "Flunder", FishWater.Sea, -5, 21, 0.45, 0.5, 2.8, 1.2f, 2, 1, 0.45) { Likes = [BaitKind.Worm, BaitKind.Meat], Thick = 0.07, Ending = "" },
        new(FishKind.Tuna, "Thunfisch", FishWater.Sea, 9, 34, 1.35, 2.6, 7.0, 4.2f, 7, 4, 0.2) { Bites = (1, 1.2, 0.5), Likes = [BaitKind.SmallFish] },
        new(FishKind.Butterflyfish, "Falterfisch", FishWater.Sea, 20, 40, 0.24, 0.6, 3.0, 0.5f, 1, 2, 1.1) { Bites = (1, 0.8, 0.2), Likes = [BaitKind.Worm], Thick = 0.36 },
        new(FishKind.Parrotfish, "Papageifisch", FishWater.Sea, 20, 40, 0.55, 0.9, 3.4, 1.5f, 2, 3, 0.7) { Bites = (1, 0.8, 0.1), Likes = [BaitKind.Dough], Thick = 0.24 },
        new(FishKind.Surgeonfish, "Doktorfisch", FishWater.Sea, 20, 40, 0.32, 1.1, 3.8, 0.9f, 1, 8, 1.0) { Bites = (1, 0.8, 0.2), Likes = [BaitKind.Dough, BaitKind.Worm], Thick = 0.29 },
        new(FishKind.Anemonefish, "Anemonenfisch", FishWater.Sea, 20, 40, 0.18, 0.6, 2.6, 0.4f, 1, 3, 0.5) { Bites = (1, 0.8, 0.2), Likes = [BaitKind.Worm, BaitKind.Dough], Thick = 0.26 },
        .. Later(),
    ];

    public static FishDef Get(FishKind kind) => All[(int)kind];

    public static ushort ItemOf(FishKind kind) => (ushort)((int)kind < LateFrom ? ItemIds.FishItemsFrom + (int)kind : LateItems + (int)kind - LateFrom);

    /// <summary>Die Art zum Gegenstand (der ganze Fisch), oder null.</summary>
    public static FishDef? OfItem(ushort item) =>
        item >= ItemIds.FishItemsFrom && item < ItemIds.FishItemsFrom + LateFrom ? All[item - ItemIds.FishItemsFrom]
        : item >= LateItems && item < LateItems + LateCount ? All[LateFrom + item - LateItems]
        : null;

    /// <summary>
    /// Der Quader um die Mitte eines Fischs, in dem Waffen ihn treffen (halbe Breite, halbe Höhe). Auch ein kleiner ist wie in Vintage Story einen
    /// halben Block breit, sonst träfe man ihn nie; ein großer zählt nicht bis in die Flossenspitzen.
    /// </summary>
    public static (double Half, double High) HitBox(FishDef def, double size) =>
        (System.Math.Clamp(def.Length * size / 2, 0.25, 0.5), System.Math.Max(0.13, def.Length * size * def.Thick));

    /// <summary>Wo der Strahl den Fisch trifft, der seine Mitte bei <paramref name="at"/> hat, oder null.</summary>
    public static double? Hit(FishDef def, double size, Vec3d at, Vec3d from, Vec3d dir)
    {
        var (half, high) = HitBox(def, size);
        return Client.GameClient.RayBox(from, dir, at - new Vec3d(half, high, half), at + new Vec3d(half, high, half));
    }

    // ---------------- Haken der Gruppe (Modern) ----------------

    public static string Info(IBlockAccess world, BlockPos pos, ushort id) => "";
}

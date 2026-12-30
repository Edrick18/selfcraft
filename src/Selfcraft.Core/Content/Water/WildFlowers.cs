using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Gestalt einer Wildblume: bestimmt Kachel (<see cref="WaterArt"/>) und Körper (<c>Models.WildFlowers.cs</c>).</summary>
public enum FlowerForm : byte { Catmint, Forgetmenot, Edelweiss, Horsetail, Mallow, Chervil, Poppy, Lily, Woad, Grass, Bluebell, Pipe, Daffodil, Mugwort, Lupine,
    // Kräuter der Gruppe Wiese (Content/Flora/Herbs.cs)
    Basil, Chamomile, Cilantro, Marjoram, Mint, Saffron, Sage, Thyme, Angelica, Arnica, Chicory, Coltsfoot, Foxglove, Horehound, Marigold, Rockrose, Rosemary, Borage, Bellflower }

/// <summary>
/// Eine Wildblume des Pakets Water: Aussehen und Lebensraum. Temperatur ist das Jahresmittel in °C, Regen und Wald gehen von 0 bis 1
/// (<c>TerrainGenerator.Rain</c> / 255 und <c>TerrainGenerator.Forest01</c>). Die Grenzen folgen Vintage Story (blockpatches), die Waldwerte sind auf unser
/// Waldrauschen umgelegt (Bäume ab 0,65). Flecken, Dichte und Gewicht vorläufig von Claude.
/// </summary>
public sealed record WildFlower(ushort Id, string Key, string Name, FlowerForm Form)
{
    public (double Min, double Max) Temp { get; init; } = (-99, 99);
    public (double Min, double Max) Rain { get; init; } = (0, 1);
    public (double Min, double Max) Forest { get; init; } = (0, 0.55);

    /// <summary>Wächst auch auf feuchten Lichtungen im Wald (Wald ab 0,62, Regen ab diesem Wert); 2 = nie.</summary>
    public double ClearingRain { get; init; } = 2;

    /// <summary>Wie oft ein Fleck dieser Art gegen die anderen passenden gewinnt; 0 = nie eigener Fleck.</summary>
    public double Weight { get; init; }

    /// <summary>Halbmesser des Flecks in Blöcken und Anteil der Säulen darin, auf denen eine Pflanze steht.</summary>
    public int Radius { get; init; } = 5;
    public double Density { get; init; } = 0.12;

    /// <summary>Nur im Gebirge (<c>TerrainGenerator.FlowerMountain</c> über dem Meer).</summary>
    public bool Mountain { get; init; }

    /// <summary>Nur auf niedrigem Land am Wasser.</summary>
    public bool Shore { get; init; }

    /// <summary>Bienen sammeln daran.</summary>
    public bool Bees { get; init; } = true;

    /// <summary>Gibt beim Abbauen sich selbst (Geisterpfeifen zerfallen).</summary>
    public bool Drops { get; init; } = true;

    /// <summary>Höhe im Block (0 bis 1), für den Auswahlrahmen.</summary>
    public double Height { get; init; } = 0.5;

    /// <summary>Farbe des Kartenmarkers (Namen aus <see cref="MarkRules.Colors"/>).</summary>
    public string MapColor { get; init; } = "Weiß";

    /// <summary>Woran man sie erkennt und wo sie wächst (deutsch, für Lexikon und Katalog).</summary>
    public string Look { get; init; } = "";
    public string Where { get; init; } = "";
}

/// <summary>Die Wildblumen (Punkt 17). Kennungen ab <see cref="First"/>: nie umnummerieren, nur hinten anfügen.</summary>
public static class WildFlowers
{
    public const ushort First = (ushort)(BlockIds.ContentFrom + (int)ContentId.Water * ContentPacks.BlocksPerPack);

    public const int Count = 21;

    public const ushort Catmint = First, Forgetmenot = First + 1, Edelweiss = First + 2, Horsetail = First + 3, Mallow = First + 4, Chervil = First + 5,
        GoldPoppy = First + 6, LilyOfTheValley = First + 7, Woad = First + 8, RedtopGrass = First + 9, Bluebell = First + 10, GhostPipe = First + 11,
        PinkGhostPipe = First + 12, RedGhostPipe = First + 13, Daffodil = First + 14, Mugwort = First + 15, BlueLupine = First + 16, OrangeLupine = First + 17,
        PurpleLupine = First + 18, RedLupine = First + 19, WhiteLupine = First + 20;

    private const string PipeLook = "Wachsbleiche Stängel mit je einer nickenden Blüte, ohne ein grünes Blatt; abgepflückt zerfällt sie.";
    private const string PipeWhere = "im kühlen, feuchten Wald unter den Bäumen";
    private const string LupineLook = "Eine hohe Kerze aus kleinen Schmetterlingsblüten über gefingerten Blättern.";
    private const string LupineFields = "selten, dafür in großen Feldern auf offenen Wiesen in milder Gegend";
    private const string LupineRare = "sehr selten, als kleine Flecken in den Feldern der blauen und violetten Lupinen";

    private static WildFlower Pipe(ushort id, string key, string name, double weight, string color) => new(id, key, name, FlowerForm.Pipe)
    {
        Temp = (-12, 12), Rain = (0.5, 1), Forest = (0.65, 1), Weight = weight, Radius = 3, Density = 0.15, Drops = false, Height = 0.4, MapColor = color,
        Look = PipeLook, Where = PipeWhere,
    };

    private static WildFlower Lupine(ushort id, string key, string name, double weight, string color) => new(id, key, name, FlowerForm.Lupine)
    {
        Temp = (1, 19), Rain = (0.3, 0.8), Weight = weight, Radius = 13, Density = 0.18, Height = 0.85, MapColor = color,
        Look = LupineLook, Where = weight > 0 ? LupineFields : LupineRare,
    };

    public static readonly IReadOnlyList<WildFlower> All =
    [
        new(Catmint, "catmint", "Katzenminze", FlowerForm.Catmint)
        {
            Temp = (5, 19), Rain = (0.39, 0.86), Forest = (0.35, 0.65), Weight = 1, Height = 0.65, MapColor = "Violett",
            Look = "Graugrüne Stängel mit runden Blättern und lockeren, blassvioletten Blütenquirlen.", Where = "am Waldrand in milder Gegend",
        },
        new(Forgetmenot, "forgetmenot", "Vergissmeinnicht", FlowerForm.Forgetmenot)
        {
            Temp = (7, 20), Rain = (0.4, 0.8), Forest = (0, 0.6), ClearingRain = 0.6, Weight = 1, Density = 0.15, Height = 0.3, MapColor = "Blau",
            Look = "Niedrig, mit vielen winzigen himmelblauen Blüten und gelbem Auge.", Where = "auf feuchten Wiesen und Lichtungen in milder Gegend",
        },
        new(Edelweiss, "edelweiss", "Edelweiß", FlowerForm.Edelweiss)
        {
            Temp = (-1, 12), Rain = (0.3, 0.8), Forest = (0, 0.75), Weight = 2.5, Radius = 4, Density = 0.06, Mountain = true, Height = 0.45,
            Look = "Ein flacher, wolliger, weißer Stern mit gelben Köpfchen in der Mitte.", Where = "nur im Gebirge, in kühler Gegend",
        },
        new(Horsetail, "horsetail", "Schachtelhalm", FlowerForm.Horsetail)
        {
            Temp = (1, 15), Rain = (0.78, 1), Forest = (0, 1), Weight = 1.2, Radius = 4, Density = 0.2, Bees = false, Height = 0.75, MapColor = "Grün",
            Look = "Gegliederte grüne Halme mit dunklen Knoten und Quirlen dünner Äste, ohne Blüten.",
            Where = "wo es kühl und sehr nass ist, auch in feuchten Wäldern",
        },
        new(Mallow, "orangemallow", "Orange Kugelmalve", FlowerForm.Mallow)
        {
            Temp = (20, 37), Rain = (0.1, 0.35), Forest = (0, 0.6), Weight = 1.5, Height = 0.7, MapColor = "Orange",
            Look = "Ein hoher Stängel voller kleiner orangeroter Schalenblüten.", Where = "in heißen, trockenen Gegenden",
        },
        new(Chervil, "cowparsley", "Wiesenkerbel", FlowerForm.Chervil)
        {
            Temp = (2, 20), Rain = (0.4, 0.8), ClearingRain = 0.5, Weight = 1.2, Radius = 6, Density = 0.14, Height = 0.9,
            Look = "Hoch, mit lockeren Dolden aus winzigen weißen Blüten auf dünnen Strahlen.", Where = "auf Wiesen und Lichtungen",
        },
        new(GoldPoppy, "goldenpoppy", "Goldmohn", FlowerForm.Poppy)
        {
            Temp = (22, 25), Rain = (0.5, 1), Forest = (0, 0.6), Weight = 1.5, Radius = 6, Density = 0.15, Height = 0.45, MapColor = "Orange",
            Look = "Goldorange Schalenblüten über fein geschlitzten, blaugrünen Blättern.", Where = "wo es warm und feucht ist (um 23 °C)",
        },
        new(LilyOfTheValley, "lilyofthevalley", "Maiglöckchen", FlowerForm.Lily)
        {
            Temp = (2, 13), Rain = (0.45, 1), Forest = (0.62, 1), Weight = 1, Density = 0.15, Height = 0.4,
            Look = "Zwei breite Blätter und ein Bogen kleiner weißer Glöckchen.", Where = "im kühlen, dichten Wald",
        },
        new(Woad, "woad", "Färberwaid", FlowerForm.Woad)
        {
            Temp = (-2, 21), Rain = (0.25, 0.7), Weight = 0.8, Radius = 4, Density = 0.1, Height = 0.9, MapColor = "Gelb",
            Look = "Hoch, mit langen blaugrünen Blättern und Wolken kleiner gelber Blüten.", Where = "auf offenem, nicht zu nassem Land",
        },
        new(RedtopGrass, "redtopgrass", "Rotes Straußgras", FlowerForm.Grass)
        {
            Temp = (0, 20), Rain = (0.42, 1), Forest = (0, 0.5), Weight = 0.7, Radius = 12, Density = 0.25, Bees = false, Height = 0.55, MapColor = "Braun",
            Look = "Dünne Halme mit lockeren, rötlichen Rispen.", Where = "in großen Feldern auf offenen Wiesen",
        },
        new(Bluebell, "bluebell", "Hasenglöckchen", FlowerForm.Bluebell)
        {
            Temp = (-5, 15), Rain = (0.45, 0.88), Forest = (0.75, 1), Weight = 0.6, Radius = 13, Density = 0.2, Height = 0.6, MapColor = "Violett",
            Look = "Ein gebogener Stängel mit hängenden blauvioletten Glocken über schmalen Blättern.",
            Where = "selten, dafür in großen Feldern im tiefen Wald",
        },
        Pipe(GhostPipe, "ghostpipe_white", "Geisterpfeife", 0.3, "Weiß"),
        Pipe(PinkGhostPipe, "ghostpipe_pink", "Rosa Geisterpfeife", 0.15, "Rosa"),
        Pipe(RedGhostPipe, "ghostpipe_red", "Rote Geisterpfeife", 0.07, "Rot"),
        new(Daffodil, "daffodil", "Osterglocke", FlowerForm.Daffodil)
        {
            Temp = (11, 28), Rain = (0.5, 1), Forest = (0, 0.6), Weight = 0.8, Radius = 4, Density = 0.12, Height = 0.6, MapColor = "Gelb",
            Look = "Sechs gelbe Blütenblätter um eine orange Trompete, lange schmale Blätter.", Where = "auf Wiesen in warmer, feuchter Gegend",
        },
        new(Mugwort, "mugwort", "Beifuß", FlowerForm.Mugwort)
        {
            Temp = (11, 28), Rain = (0.5, 1), Forest = (0, 0.6), Weight = 2, Radius = 6, Density = 0.15, Shore = true, Height = 0.8, MapColor = "Grün",
            Look = "Buschig, mit silbrig grünen, geschlitzten Blättern und Rispen kleiner bräunlicher Knospen.",
            Where = "in warmer, feuchter Gegend nahe am Wasser",
        },
        Lupine(BlueLupine, "lupine_blue", "Blaue Lupine", 0.3, "Blau"),
        Lupine(OrangeLupine, "lupine_orange", "Orange Lupine", 0, "Orange"),
        Lupine(PurpleLupine, "lupine_purple", "Violette Lupine", 0.3, "Violett"),
        Lupine(RedLupine, "lupine_red", "Rote Lupine", 0, "Rot"),
        Lupine(WhiteLupine, "lupine_white", "Weiße Lupine", 0, "Weiß"),
    ];

    /// <summary>Eine Wildblume, auch ein Kraut (<see cref="Herbs"/>).</summary>
    public static bool Is(ushort block) => block >= First && block < First + Count || Herbs.Is(block);

    public static WildFlower? Of(ushort block) => Herbs.Of(block) ?? (Is(block) ? All[block - First] : null);
}

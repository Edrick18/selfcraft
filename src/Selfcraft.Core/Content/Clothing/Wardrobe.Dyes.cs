using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Farbe an Leinenkleidern: Sie steht in <see cref="ItemStack.Hue"/>, nicht in eigenen Kennungen. Gefärbt wird das fertige Stück im Färbebad (wie Leinen: 2 l, 8 Stunden,
/// auch noch einmal in einer anderen Farbe), oder man näht es gleich aus gefärbtem Leinen. Was die anderen Spieler an der Figur sehen, meldet das Spiel als eine Kennung je
/// Feld; ein gefärbtes Stück bekommt dafür eine eigene „Aussehen-Kennung“ ab <see cref="FirstLook"/>, die es als Gegenstand nicht gibt.
/// </summary>
public static partial class Wardrobe
{
    /// <summary>Aussehen-Kennungen: 38800 + Stelle in <see cref="Dyeable"/> × 16 + Farbe. Kein Gegenstand und kein Block liegt dort.</summary>
    public const ushort FirstLook = 38800, EndLook = 40000;

    private const int LookStep = 16;

    /// <summary>Alles, was Farbe annimmt: die alten Leinenkleider, dann die neuen.</summary>
    public static readonly ushort[] Dyeable =
    [
        ItemIds.LinenShirt, ItemIds.LinenTrousers, ItemIds.LinenHood, ItemIds.LinenShoes, ItemIds.LinenCape, ItemIds.FaceCloth,
        .. Enumerable.Range(0, All.Length).Where(i => All[i].Dyes).Select(Of),
        .. Enumerable.Range(0, ArmorParts.BodySpots).Select(s => (ushort)(MetalItems.Tailored0 + s)), // geschneidertes Polster (Wardrobe.Tailored.cs)
        .. EpochClothes.Ids.Where(id => EpochClothes.Info(id)!.Dyes), // die modernen
        .. Wool.WoolClothes.Ids, .. Wool.WoolIds.Coloured, // eigene Wolle: Kleider, dann Vlies, Garn, Tuch, Filz und Decke
        Animals.PetIds.Collar, // Halsband für Hund und Katze (Content/Animals/Pets)
        DyeingIds.RawSilk, DyeingIds.SilkThread, DyeingIds.SilkCloth, .. SilkWear, // Paket Dyeing: nur hinten anfügen, die Stelle steckt in den Kennungen der Farben
    ];

    private static readonly Dictionary<ushort, int> DyeIndex = Dyeable.Select((id, i) => (id, i)).ToDictionary(p => p.id, p => p.i);

    public static bool Carries(ushort id) => DyeIndex.ContainsKey(id);

    /// <summary>Die Farbe eines Kleidungsstücks, null ungefärbt.</summary>
    public static Dye? DyeOf(ItemStack s) => s.Hue > 0 && s.Hue <= (IsTailored(s.Id) ? Dyes.Count + 1 : Shades.Count) && Carries(s.Id) ? (Dye)(s.Hue - 1) : null;

    public static ItemStack Dyed(ItemStack s, Dye d) => Carries(s.Id) ? s with { Hue = (byte)(1 + (int)Fitting(s.Id, d)) } : s;

    /// <summary>Wie tief oder hell ein Stück gefärbt sein kann (<see cref="Shades"/>): Polsterwams und Halsband gibt es nur in den Grundfarben, das Polster auch in Rosa.</summary>
    private static Dye Fitting(ushort id, Dye d) => id == Animals.PetIds.Collar || IsTailored(id) && d > Pink ? Shades.Base(d) : d;

    /// <summary>„Leinenkleid (rot)“; steht schon etwas in Klammern, kommt die Farbe davor.</summary>
    public static string Named(ItemStack s, string name)
    {
        name = DyeGoods.Named(s, Herdbook.BreedMarks.Named(s, name)); // nass und gewaschen; Ei, Fell und Trophäe nennen ihre Rasse, Wolle ihre Feinheit
        if (DyeOf(s) is not { } d) return name;
        string color = ColorName(d).ToLowerInvariant();
        int at = name.IndexOf(" (", System.StringComparison.Ordinal);
        return at < 0 ? $"{name} ({color})" : $"{name[..(at + 2)]}{color}, {name[(at + 2)..]}";
    }

    // ---------------- Aussehen ----------------

    /// <summary>Unter dieser Kennung sieht man ein getragenes Stück an der Figur.</summary>
    public static ushort LookOf(ItemStack s) => DyeOf(s) is { } d ? (ushort)(FirstLook + DyeIndex[s.Id] * LookStep + 1 + (int)d) : s.Id;

    /// <summary>Kennung und Farbe zu einer gemeldeten Kennung; alles andere bleibt, wie es ist.</summary>
    public static (ushort Id, Dye? Dye) FromLook(ushort look)
    {
        if (look < FirstLook || look >= EndLook) return (look, null);
        int index = (look - FirstLook) / LookStep, hue = (look - FirstLook) % LookStep;
        return index < Dyeable.Length && hue is > 0 and <= Shades.Count ? (Dyeable[index], (Dye)(hue - 1)) : ((ushort)0, null);
    }

    // ---------------- Färben ----------------

    /// <summary>Im Raster aus gefärbtem Leinen genäht: das Stück trägt die Farbe, die im Raster am häufigsten liegt (bei Gleichstand die erste).</summary>
    public static ItemStack Crafted(ItemStack output, ReadOnlySpan<ItemStack> grid)
    {
        output = Wool.WoolRecipes.Coloured(output, grid); // Teppich, Wandbehang, Kissen aus Wolle: je Farbe eine eigene Kennung
        if (!Carries(output.Id)) return Herdbook.BreedMarks.Crafted(output, grid);
        Span<int> count = stackalloc int[Shades.Count];
        Dye? best = null;
        foreach (var s in grid)
        {
            if ((Wool.WoolRecipes.HueIn(s) ?? DyeingIds.ShadeIn(s.Id)) is { } wool) // Garn, Tuch, Filz und Seide: ungefärbte zählt nicht; dazu Leinen in den helleren und dunkleren Tönen
            {
                count[(int)wool]++;
                if (best is not { } most || count[(int)wool] > count[(int)most]) best = wool;
                continue;
            }
            if (s.IsEmpty || DyeItems.KindOf(s.Id) != DyeItemKind.Linen) continue;
            var d = DyeItems.DyeIn(s.Id);
            count[(int)d]++;
            if (best is not { } b || count[(int)d] > count[(int)b]) best = d;
        }
        return best is { } dye ? Dyed(output, dye) : output;
    }

    /// <summary>Ein Kleid im Färbebad: 2 l je Stück, so lange wie Leinen. Null, wenn beides nicht zusammengeht.</summary>
    public static Barrels.Recipe? Bath(ushort liquid, ushort item) => BathDye(liquid) is null || !Carries(item) || Wool.WoolIds.IsColoured(item) && !Wool.WoolRecipes.TakesDye(item) ? null
        : new Barrels.Recipe(liquid, item, Wool.WoolRecipes.PerBath(item), 0, item, Wool.WoolRecipes.PerBath(item), DyeItems.LitersPerLinen, DyeItems.Hours);

    private static Dye? BathDye(ushort liquid) => DyeItems.KindOf(liquid) == DyeItemKind.Bath ? DyeItems.DyeIn(liquid) : null;

    /// <summary>Hat das Stück die Farbe dieses Bades schon? Dann geschieht nichts.</summary>
    public static bool HasColorOf(ushort liquid, ItemStack s) => BathDye(liquid) is { } d && DyeOf(s) == d;

    /// <summary>Was aus dem Bad kommt: dasselbe Stück mit seinem Zustand, in der neuen Farbe.</summary>
    public static ItemStack FromBath(ushort liquid, ItemStack s) => BathDye(liquid) is { } d ? Dyed(s, d) : s;

    // ---------------- Kacheln des Gegenstands ----------------

    /// <summary>Hinter den Stoffen: helles Tuch und dunkler Saum je Farbe.</summary>
    public static int FirstDyeTile => (int)Fab.Jade + 1; // die Stoffe dahinter liegen beim Paket Epochs

    /// <summary>So viele Kacheln malt die Garderobe.</summary>
    public const int TileCount = (int)Fab.Jade + 1 + 2 * Shades.Count;

    /// <summary>Die Kachel eines Leinenstücks in dieser Farbe; was nicht aus ungefärbtem Leinen ist (Leder, Messing), bleibt.</summary>
    public static int Dyed(int tile, Dye d)
    {
        if (Wool.WoolTiles.Dyed(tile, d) is { } wool) return wool;
        if (DyeingTiles.Dyed(tile, d) is { } thread) return thread;
        if (tile == Tile(Fab.SilkWhite)) return DyeingTiles.Silk((byte)(1 + (int)d)); // Seidenhemd und Handschuhe
        if (TailoredTile(tile, d) is { } quilt) return quilt;
        if (Animals.PetArt.Dyed(tile, d) is { } strap) return strap;
        int first = Tile(Fab.Linen);
        bool cloth = tile == first || tile == ArmorFormTiles.Tile(ArmorFormTiles.Linen) || tile == ArmorFormTiles.Tile(ArmorFormTiles.Hood);
        bool hem = tile == Tile(Fab.Hem) || tile == ArmorFormTiles.Tile(ArmorFormTiles.Twine) || tile == ArmorFormTiles.Tile(ArmorFormTiles.HoodEdge)
            || tile == ArmorFormTiles.Tile(ArmorFormTiles.HoodInner);
        return cloth ? first + FirstDyeTile + (int)d : hem ? first + FirstDyeTile + Shades.Count + (int)d : tile;
    }
}

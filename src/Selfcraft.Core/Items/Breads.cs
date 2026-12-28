using Selfcraft.Core.Meshing;

namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    // Mehl, Teig und Brot je Getreide wie in Vintage Story: 24305–24335.
    // Dinkel nutzt die alten Kennungen: Flour, Dough, Loaf (fertig) und Bread (verkohlt, früher das Fladenbrot).
    public const ushort RyeFlour = 24305, FlaxFlour = 24306, RiceFlour = 24307, CassavaFlour = 24308, AmaranthFlour = 24309, SunflowerFlour = 24310;
    public const ushort RyeDough = 24311, FlaxDough = 24312, RiceDough = 24313, CassavaDough = 24314, AmaranthDough = 24315, SunflowerDough = 24316;
    public const ushort SpeltPartBaked = 24317, RyePartBaked = 24318, FlaxPartBaked = 24319, RicePartBaked = 24320, CassavaPartBaked = 24321,
        AmaranthPartBaked = 24322, SunflowerPartBaked = 24323;
    public const ushort RyeBread = 24324, FlaxBread = 24325, RiceBread = 24326, CassavaBread = 24327, AmaranthBread = 24328, SunflowerBread = 24329;
    public const ushort RyeCharred = 24330, FlaxCharred = 24331, RiceCharred = 24332, CassavaCharred = 24333, AmaranthCharred = 24334, SunflowerCharred = 24335;
}

/// <summary>
/// Brot wie in Vintage Story: je Getreide eigenes Mehl, eigener Teig und eigenes Brot in drei Backstufen (halbgebacken, fertig, verkohlt).
/// Im Lehmbackofen läuft ein Teig durch die Stufen, solange der Ofen heiß ist; an der Feuerstelle wird aus allem gleich verkohltes Brot.
/// Sättigung und Haltbarkeit aus Vintage Story. Scheiben gibt es nur hier (für das Brotbrett): je fertigem Brot so viele, wie es an
/// ganzen Scheibenwerten sättigt.
/// </summary>
public static class Breads
{
    public const int Kinds = 7;
    public const int Spelt = 0, Rye = 1, Flax = 2, Rice = 3, Cassava = 4, Amaranth = 5, Sunflower = 6;

    public static readonly ushort[] Grains = [ItemIds.Wheat, ItemIds.Rye, ItemIds.FlaxGrain, ItemIds.Rice, ItemIds.Cassava, ItemIds.Amaranth, ItemIds.Sunflower];

    public static readonly ushort[] Flours =
        [ItemIds.Flour, ItemIds.RyeFlour, ItemIds.FlaxFlour, ItemIds.RiceFlour, ItemIds.CassavaFlour, ItemIds.AmaranthFlour, ItemIds.SunflowerFlour];

    public static readonly ushort[] Doughs =
        [ItemIds.Dough, ItemIds.RyeDough, ItemIds.FlaxDough, ItemIds.RiceDough, ItemIds.CassavaDough, ItemIds.AmaranthDough, ItemIds.SunflowerDough];

    public static readonly ushort[] PartBaked =
    [
        ItemIds.SpeltPartBaked, ItemIds.RyePartBaked, ItemIds.FlaxPartBaked, ItemIds.RicePartBaked, ItemIds.CassavaPartBaked, ItemIds.AmaranthPartBaked,
        ItemIds.SunflowerPartBaked,
    ];

    public static readonly ushort[] Perfect =
        [ItemIds.Loaf, ItemIds.RyeBread, ItemIds.FlaxBread, ItemIds.RiceBread, ItemIds.CassavaBread, ItemIds.AmaranthBread, ItemIds.SunflowerBread];

    public static readonly ushort[] Charred =
        [ItemIds.Bread, ItemIds.RyeCharred, ItemIds.FlaxCharred, ItemIds.RiceCharred, ItemIds.CassavaCharred, ItemIds.AmaranthCharred, ItemIds.SunflowerCharred];

    public static bool IsFlour(ushort id) => System.Array.IndexOf(Flours, id) >= 0;
    public static bool IsDough(ushort id) => System.Array.IndexOf(Doughs, id) >= 0;
    public static bool IsPartBaked(ushort id) => System.Array.IndexOf(PartBaked, id) >= 0;
    public static bool IsPerfect(ushort id) => System.Array.IndexOf(Perfect, id) >= 0;
    public static bool IsCharred(ushort id) => System.Array.IndexOf(Charred, id) >= 0;

    /// <summary>Gebackenes Brot, gleich in welcher Stufe.</summary>
    public static bool IsBread(ushort id) => IsPartBaked(id) || IsPerfect(id) || IsCharred(id);

    /// <summary>Das Getreide (0 bis <see cref="Kinds"/> − 1) von Mehl, Teig oder Brot; −1 bei allem anderen.</summary>
    public static int KindOf(ushort id)
    {
        foreach (var row in new[] { Flours, Doughs, PartBaked, Perfect, Charred })
            if (System.Array.IndexOf(row, id) is >= 0 and var k) return k;
        return -1;
    }

    /// <summary>Die nächste Backstufe im Ofen: Teig → halbgebacken → fertig → verkohlt; 0 = backt nicht weiter.</summary>
    public static ushort Next(ushort id) =>
        System.Array.IndexOf(Doughs, id) is >= 0 and var d ? PartBaked[d]
        : System.Array.IndexOf(PartBaked, id) is >= 0 and var p ? Perfect[p]
        : System.Array.IndexOf(Perfect, id) is >= 0 and var f ? Charred[f]
        : (ushort)0;

    public static float PartBakedSatiety(int kind) => kind switch { Flax => 70, Rice => 160, _ => 150 };
    public static float PerfectSatiety(int kind) => kind switch { Flax => 160, Rice => 330, _ => Baking.LoafSatiety };
    public static float CharredSatiety(int kind) => kind switch { Flax => 100, Rice => 220, _ => 210 };

    /// <summary>So viele Scheiben gibt ein fertiges Brot (nie mehr Sättigung als das Brot selbst).</summary>
    public static int Slices(int kind) => System.Math.Min(Baking.SlicesPerLoaf, (int)(PerfectSatiety(kind) / Baking.SliceSatiety));

    /// <summary>Haltbarkeit in Spielstunden (frisch, Übergang, Verdorbenes je Stück); null bei allem anderen.</summary>
    public static (double FreshHours, double TransitionHours, double Rot)? PerishOf(ushort id) =>
        IsFlour(id) ? (4320, 336, 0.25) : IsDough(id) ? (48, 24, 1) : IsPartBaked(id) ? (120, 24, 1) : IsPerfect(id) ? (192, 36, 1)
        : IsCharred(id) ? (420, 60, 1) : null;

    private static ItemDef Bread(ushort id, string key, string name, int part, float satiety) =>
        new(id, key, name, FoodParts.Tile(part), new FoodInfo(satiety, FoodGroup.Grain));

    private static ItemDef Plain(ushort id, string key, string name, int part) => new(id, key, name, FoodParts.Tile(part));

    /// <summary>Die neuen Dinge; die vier alten Dinkel-Dinge stehen bei den übrigen Gegenständen.</summary>
    public static ItemDef[] Defs() =>
    [
        Plain(ItemIds.RyeFlour, "rye_flour", "Roggenmehl", FoodParts.FlourRye),
        Plain(ItemIds.FlaxFlour, "flax_flour", "Leinmehl", FoodParts.FlourFlax),
        Plain(ItemIds.RiceFlour, "rice_flour", "Reismehl", FoodParts.FlourRice),
        Plain(ItemIds.CassavaFlour, "cassava_flour", "Maniokmehl", FoodParts.FlourCassava),
        Plain(ItemIds.AmaranthFlour, "amaranth_flour", "Amaranthmehl", FoodParts.FlourAmaranth),
        Plain(ItemIds.SunflowerFlour, "sunflower_flour", "Sonnenblumenmehl", FoodParts.FlourSunflower),
        Plain(ItemIds.RyeDough, "rye_dough", "Roggenteig", FoodParts.DoughRye),
        Plain(ItemIds.FlaxDough, "flax_dough", "Leinteig", FoodParts.DoughFlax),
        Plain(ItemIds.RiceDough, "rice_dough", "Reisteig", FoodParts.DoughRice),
        Plain(ItemIds.CassavaDough, "cassava_dough", "Maniokteig", FoodParts.DoughCassava),
        Plain(ItemIds.AmaranthDough, "amaranth_dough", "Amaranthteig", FoodParts.DoughAmaranth),
        Plain(ItemIds.SunflowerDough, "sunflower_dough", "Sonnenblumenteig", FoodParts.DoughSunflower),
        Bread(ItemIds.SpeltPartBaked, "spelt_partbaked_bread", "Halbgebackenes Dinkelbrot", FoodParts.Dough, PartBakedSatiety(Spelt)),
        Bread(ItemIds.RyePartBaked, "rye_partbaked_bread", "Halbgebackenes Roggenbrot", FoodParts.DoughRye, PartBakedSatiety(Rye)),
        Bread(ItemIds.FlaxPartBaked, "flax_partbaked_bread", "Halbgebackenes Leinbrot", FoodParts.DoughFlax, PartBakedSatiety(Flax)),
        Bread(ItemIds.RicePartBaked, "rice_partbaked_bread", "Halbgebackenes Reisbrot", FoodParts.DoughRice, PartBakedSatiety(Rice)),
        Bread(ItemIds.CassavaPartBaked, "cassava_partbaked_bread", "Halbgebackenes Maniokbrot", FoodParts.DoughCassava, PartBakedSatiety(Cassava)),
        Bread(ItemIds.AmaranthPartBaked, "amaranth_partbaked_bread", "Halbgebackenes Amaranthbrot", FoodParts.DoughAmaranth, PartBakedSatiety(Amaranth)),
        Bread(ItemIds.SunflowerPartBaked, "sunflower_partbaked_bread", "Halbgebackenes Sonnenblumenbrot", FoodParts.DoughSunflower, PartBakedSatiety(Sunflower)),
        Bread(ItemIds.RyeBread, "rye_bread", "Roggenbrot", FoodParts.CrustRye, PerfectSatiety(Rye)),
        Bread(ItemIds.FlaxBread, "flax_bread", "Leinbrot", FoodParts.CrustFlax, PerfectSatiety(Flax)),
        Bread(ItemIds.RiceBread, "rice_bread", "Reisbrot", FoodParts.CrustRice, PerfectSatiety(Rice)),
        Bread(ItemIds.CassavaBread, "cassava_bread", "Maniokbrot", FoodParts.CrustCassava, PerfectSatiety(Cassava)),
        Bread(ItemIds.AmaranthBread, "amaranth_bread", "Amaranthbrot", FoodParts.CrustAmaranth, PerfectSatiety(Amaranth)),
        Bread(ItemIds.SunflowerBread, "sunflower_bread", "Sonnenblumenbrot", FoodParts.CrustSunflower, PerfectSatiety(Sunflower)),
        Bread(ItemIds.RyeCharred, "rye_charred_bread", "Verkohltes Roggenbrot", FoodParts.CrustCharred, CharredSatiety(Rye)),
        Bread(ItemIds.FlaxCharred, "flax_charred_bread", "Verkohltes Leinbrot", FoodParts.CrustCharred, CharredSatiety(Flax)),
        Bread(ItemIds.RiceCharred, "rice_charred_bread", "Verkohltes Reisbrot", FoodParts.CrustCharred, CharredSatiety(Rice)),
        Bread(ItemIds.CassavaCharred, "cassava_charred_bread", "Verkohltes Maniokbrot", FoodParts.CrustCharred, CharredSatiety(Cassava)),
        Bread(ItemIds.AmaranthCharred, "amaranth_charred_bread", "Verkohltes Amaranthbrot", FoodParts.CrustCharred, CharredSatiety(Amaranth)),
        Bread(ItemIds.SunflowerCharred, "sunflower_charred_bread", "Verkohltes Sonnenblumenbrot", FoodParts.CrustCharred, CharredSatiety(Sunflower)),
    ];
}

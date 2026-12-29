using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

/// <summary>Womit eine Laterne ausgelegt ist (Vintage Story „lining“). Steckt in Kennungen: nur hinten anfügen.</summary>
public enum Lining : byte { None, Silver, Gold, Electrum }

/// <summary>
/// Laternen aus allen Metallen (Vintage Story) neben der Eisenlaterne aus <see cref="Lamps.Kinds"/>, jede auch mit Futterblech aus Silber, Gold oder
/// Elektrum: Es wirft das Licht zurück, sie leuchtet einen Block weiter. Rechtsklick mit dem Blech auf eine Laterne legt sie aus
/// (GameServer.Lamps.cs). Form, Anbringung und Regeln sind die der Eisenlaterne (<see cref="LampKind.Shape"/>).
/// </summary>
public static class Lanterns
{
    public const ushort First = Clays.End, End = First + (13 * 4 - 1) * 6;

    /// <summary>Licht mit Futter: mehr als <see cref="LightRegion.MaxLight"/> heißt, dass es ringsum einen Block weiter reicht.</summary>
    public const byte LinedLight = LightRegion.MaxEmission;

    /// <summary>In der Reihenfolge der Kennungen (neue nur hinten anfügen); Eisen ohne Futter ist die Eisenlaterne.</summary>
    public static readonly (Metal Metal, string Key, string Name, int Epoch)[] Metals =
    [
        (Metal.Iron, "iron", "Eisenlaterne", 3), (Metal.Copper, "copper", "Kupferlaterne", 1), (Metal.Bronze, "bronze", "Bronzelaterne", 2),
        (Metal.BismuthBronze, "bismuth_bronze", "Wismutbronzelaterne", 2), (Metal.BlackBronze, "black_bronze", "Schwarzbronzelaterne", 2), (Metal.Steel, "steel", "Stahllaterne", 4),
        (Metal.MeteoricIron, "meteoric_iron", "Meteoreisenlaterne", 3), (Metal.Silver, "silver", "Silberlaterne", 2), (Metal.Gold, "gold", "Goldlaterne", 2),
        (Metal.Brass, "brass", "Messinglaterne", 2), (Metal.Molybdochalkos, "molybdochalkos", "Molybdochalkoslaterne", 2), (Metal.Bismuth, "bismuth", "Wismutlaterne", 2),
        (Metal.Electrum, "electrum", "Elektrumlaterne", 2),
    ];

    private static readonly string[] LiningKeys = ["", "silver", "gold", "electrum"], LiningNames = ["", "Silberfutter", "Goldfutter", "Elektrumfutter"];

    /// <summary>Alle außer der Eisenlaterne ohne Futter, nach Metall und Futter.</summary>
    public static readonly LampKind[] Kinds = [.. Enumerable.Range(1, Metals.Length * 4 - 1).Select(i =>
    {
        var (metal, key, name, epoch) = Metals[i / 4];
        var lining = (Lining)(i % 4);
        return new LampKind(lining == Lining.None ? $"{key}_lantern" : $"{key}_lantern_{LiningKeys[i % 4]}", lining == Lining.None ? name : $"{name} ({LiningNames[i % 4]})", epoch,
            lining == Lining.None ? (byte)LightRegion.MaxLight : LinedLight, true, true, true)
        { First = (ushort)(First + (i - 1) * 6), Metal = metal, Lining = lining };
    })];

    /// <summary>Liegt die Kennung in diesem Bereich?</summary>
    public static bool Has(ushort id) => id is >= First and < End;

    /// <summary>Eine Laterne, auch die eiserne, stehend oder angebracht?</summary>
    public static bool Is(ushort id) => Has(id) || Lamps.Of(id) is { Key: LampKind.Lantern };

    public static LampKind Of(Metal metal, Lining lining = Lining.None)
    {
        int i = Array.FindIndex(Metals, m => m.Metal == metal) * 4 + (int)lining;
        return i == 0 ? Lamps.ByKey(LampKind.Lantern) : Kinds[i - 1];
    }

    /// <summary>Alle als Gegenstand, die Eisenlaterne zuerst.</summary>
    public static IEnumerable<ushort> Items => Kinds.Select(k => k.First).Prepend(Lamps.ByKey(LampKind.Lantern).First);

    /// <summary>
    /// Ein Blech dieses Metalls. Woraus man hier keins schlägt (Wismut, Molybdochalkos, Elektrum), davon zwei Barren: So viel steckt in Vintage Story in
    /// einem Blech.
    /// </summary>
    public static (ushort Item, int Count) Sheet(Metal metal) => metal == Metal.Brass ? (ItemIds.BrassSheet, 1)
        : metal is Metal.Bismuth or Metal.Molybdochalkos or Metal.Electrum ? (Selfcraft.Core.Items.Metals.Ingot(metal), 2) : (Forging.Plate(metal), 1);

    public static Metal MetalOf(Lining lining) => lining switch { Lining.Silver => Metal.Silver, Lining.Gold => Metal.Gold, _ => Metal.Electrum };

    /// <summary>Welches Futter dieser Stapel in eine Laterne legt, sonst keins.</summary>
    public static Lining LiningOf(ItemStack held)
    {
        for (var l = Lining.Silver; l <= Lining.Electrum; l++)
            if (Sheet(MetalOf(l)) is var (item, count) && held.Id == item && held.Count >= count) return l;
        return Lining.None;
    }

    /// <summary>Dieselbe Laterne an derselben Stelle mit diesem Futter; null, wenn es keine ist oder sie schon eins hat (es bleibt darin, wie in Vintage Story).</summary>
    public static ushort? Lined(ushort id, Lining lining)
    {
        if (lining == Lining.None || !Is(id)) return null;
        var kind = Lamps.Of(id)!;
        return kind.Lining != Lining.None ? null : (ushort)(Of(kind.Metal ?? Metal.Iron, lining).First + id - kind.First);
    }

    /// <summary>Kachel des Körpers: bei Werkzeugmetallen deren Fläche, sonst eine eigene.</summary>
    public static int TileOf(Metal metal) => metal switch
    {
        Metal.Brass => WareTiles.Tile(WareTiles.Lantern0),
        Metal.Molybdochalkos => WareTiles.Tile(WareTiles.Lantern0 + 1),
        Metal.Bismuth => WareTiles.Tile(WareTiles.Lantern0 + 2),
        Metal.Electrum => WareTiles.Tile(WareTiles.Lantern0 + 3),
        Metal.Silver => WareTiles.Tile(WareTiles.Lantern0 + 4), // poliert, sonst sähen Silber und Stahl, Gold und Bronze gleich aus
        Metal.Gold => WareTiles.Tile(WareTiles.Lantern0 + 5),
        _ => ToolMaterials.SurfaceTile(metal),
    };

    internal static IEnumerable<BlockDef> Defs()
    {
        foreach (var kind in Kinds)
            for (int n = 0; n < kind.Variants; n++)
            {
                ushort id = (ushort)(kind.First + n);
                var (mount, facing, _) = Lamps.Placement(id);
                int tile = Lamps.TileOf(kind);
                yield return new BlockDef(id, n == 0 ? kind.Key : $"{kind.Key}_{n}", kind.Name, RenderKind.Model, false, 0.3f, kind.First, tile, tile, tile)
                { LightEmission = kind.Light, NeedsSupport = mount == Mount.Floor, ItemTile = tile, Box = Lamps.Box(mount, facing) };
            }
    }
}

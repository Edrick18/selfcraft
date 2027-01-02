using Selfcraft.Core.Content;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    /// <summary>Gruppe Wiese (<see cref="Meadow"/>): 55000–55499; dahinter das Paket Dyeing.</summary>
    public const ushort MeadowFrom = 55000, MeadowTo = 55500;

    /// <summary>Kräuter (<see cref="Herbs"/>), Kräuterbündel frisch und getrocknet.</summary>
    public const ushort Herb0 = MeadowFrom, HerbBundle0 = MeadowFrom + 40, DriedHerbBundle0 = MeadowFrom + 70;

    /// <summary>Waldboden: vier Dichten Laub, dahinter vier Dichten Nadeln.</summary>
    public const ushort ForestFloor0 = MeadowFrom + 100;
}

/// <summary>
/// Die Gruppe Wiese: Kräuter und ihre Bündel, Waldboden, Butterfass und Aufzug. Blöcke 55000–55499, Gegenstände 27600–27799, Rezepte 47000–47499. Texte, Stapel
/// und Formen hängen am Paket Flora (<c>FloraPack.Meadow.cs</c>), weil ihre Nummern außerhalb der Paketbereiche liegen. Vorbild: Vintage Story.
/// </summary>
public static partial class Meadow
{
    public static bool Is(ushort id) => id is >= BlockIds.MeadowFrom and < BlockIds.MeadowTo;

    // ---------------- Kacheln (gemalt in TextureAtlas.Meadow.cs) ----------------

    /// <summary>Kachel <paramref name="k"/> der Gruppe.</summary>
    public static int Tile(int k) => BlockRegistry.TileMeadow0 + k;

    public static bool IsTile(int tile) => tile >= BlockRegistry.TileMeadow0 && tile < BlockRegistry.TileMeadow0 + TileCount;

    public const int TileHerb = 0, TileFloor = TileHerb + 19, TileFloorFringe = TileFloor + 8, TileSwatch = TileFloorFringe + 2,
        TileCrowbar = TileSwatch + Tints, TileCount = TileCrowbar + 9;

    /// <summary>Flächen, die der Mesher drehen und spiegeln darf (<c>TextureAtlas.Orientation</c>).</summary>
    public static int? Turns(int tile) => !IsTile(tile) ? null : tile - Tile(0) is >= TileFloor and < TileFloorFringe ? 2 : 0;

    // ---------------- Kräuterbündel ----------------

    /// <summary>Ein Bündel im Block: so groß hängt es unter der Decke.</summary>
    private static readonly (byte, byte, byte, byte, byte, byte) BundleBox = (4, 3, 4, 12, 16, 12);

    public static bool IsFreshBundle(ushort id) => id >= BlockIds.HerbBundle0 && id < BlockIds.HerbBundle0 + HerbBundles.Count;

    public static bool IsDriedBundle(ushort id) => id >= BlockIds.DriedHerbBundle0 && id < BlockIds.DriedHerbBundle0 + HerbBundles.Count;

    public static bool IsBundle(ushort id) => IsFreshBundle(id) || IsDriedBundle(id);

    /// <summary>Hängt an Decke oder Wand und sucht sich seinen Halt selbst (die Winde ihre Welle).</summary>
    public static bool PlacesItself(ushort id) => IsBundle(id) || IsElevatorPart(id);

    // ---------------- Blöcke ----------------

    private static IEnumerable<BlockDef> Defs()
    {
        for (int i = 0; i < Herbs.Count; i++)
        {
            var h = Herbs.All[i];
            yield return new BlockDef(h.Id, h.Key, h.Name, RenderKind.Plant, false, 0.05f, h.Id, Tile(TileHerb + i), Tile(TileHerb + i), Tile(TileHerb + i))
                { NeedsSupport = true, Replaceable = true, Material = BlockMaterial.Plant };
        }
        foreach (bool dried in new[] { false, true })
            for (int i = 0; i < HerbBundles.Count; i++)
            {
                var b = HerbBundles.All[i];
                ushort id = dried ? HerbBundles.Dried(i) : HerbBundles.Fresh(i);
                int tile = Tile(TileSwatch + (int)(dried ? Tint.DryLeaf : Tint.Leaf));
                yield return new BlockDef(id, (dried ? "dried_herb_bundle_" : "herb_bundle_") + b.Key, dried ? $"Getrocknetes Bündel {b.Name}" : $"Bündel {b.Name}", RenderKind.Model, false, 0.1f, id, tile, tile, tile)
                    { Material = BlockMaterial.Plant, Box = BundleBox };
            }
        foreach (var def in FloorDefs()) yield return def;
        foreach (var def in ChurnDefs()) yield return def;
        foreach (var def in ElevatorDefs()) yield return def;
    }

    /// <summary>Hängt an <paramref name="all"/> die Blöcke der Gruppe an, mit Lücken dazwischen.</summary>
    internal static BlockDef[] Append(BlockDef[] all, BlockDef gap)
    {
        var list = new List<BlockDef>(all);
        foreach (var def in Defs().OrderBy(d => d.Id))
        {
            if (list.Count > def.Id) throw new InvalidOperationException($"Block {def.Key} der Gruppe Wiese überschneidet sich");
            while (list.Count < def.Id) list.Add(gap);
            list.Add(def);
        }
        return [.. list];
    }
}

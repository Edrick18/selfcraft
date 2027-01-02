using Selfcraft.Core.Content;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Sand und Kies nach dem Gestein darunter (<see cref="MoreSands"/>). Alle Regeln der Erzeugung rechnen mit gewöhnlichem Sand und Kies; erst zuletzt wird
/// daraus die Sorte der Gegend. Fernland, Tauwetter und Baugrund fragen dieselbe Stelle, darum sehen sie dasselbe.
/// </summary>
public sealed partial class TerrainGenerator
{
    /// <summary>Hat der Sand die Sorte seines Gesteins (Tests schalten es aus, um zu vergleichen)?</summary>
    public bool RockSands { get; init; } = true;

    /// <summary>
    /// Je Zelle dieser Breite wird das Gestein einmal bestimmt; ihre Ränder schwingen in Buchten um <see cref="SandSway"/> Blöcke. Ab
    /// <see cref="SandDeep"/> Blöcken unter dem Boden (Höhlen) zählt der Fels gleich darunter.
    /// </summary>
    private const int SandCell = 8, SandSway = 9, SandDeep = 12;

    /// <summary>Breite der Flecken, in denen statt des Felsens ein Verwandter den Sand gibt (Gestein, das es bei uns nur in Nestern gibt).</summary>
    private const int KinCell = 120;

    private readonly RecentCells<(int, int), sbyte> _sandKinds = new(16384);

    /// <summary>Die Sorte Sand und Kies an dieser Säule (Stelle in <see cref="MoreSands.Kinds"/>); −1: gewöhnlicher.</summary>
    public int SandKindAt(int x, int z)
    {
        if (!RockSands) return -1;
        int cx = FloorDiv(x + (int)System.Math.Round(_form.At(x, z, 11, 245) * SandSway + (Hashing.Unit(Seed + 9431, x, 0, z) - 0.5) * 1.6), SandCell);
        int cz = FloorDiv(z + (int)System.Math.Round(_form.At(x, z, 11, 246) * SandSway + (Hashing.Unit(Seed + 9431, x, 1, z) - 0.5) * 1.6), SandCell);
        return _sandKinds.TryGet((cx, cz), out sbyte kind) ? kind : _sandKinds.Keep((cx, cz), SandKindIn(cx * SandCell + SandCell / 2, cz * SandCell + SandCell / 2));
    }

    private sbyte SandKindIn(int x, int z)
    {
        int h = GroundWithoutLakes(x, z).Height;
        ushort rock = ColumnAt(x, z, h).At(System.Math.Max(1, h - 4), out _);
        if (StoneBeds && ShaleUnder(x, z, rock)) rock = MoreRocks.Shale;
        double kx = x + _form.At(x, z, 37, 247) * 40, kz = z + _form.At(x, z, 37, 248) * 40;
        double kin = Hashing.Unit(Seed + 9432, (int)System.Math.Floor(kx / KinCell), 0, (int)System.Math.Floor(kz / KinCell));
        return (sbyte)MoreSands.KindOf(Kin(rock, kin));
    }

    /// <summary>Der Verwandte, dessen Sand in diesem Fleck liegt, meistens das Gestein selbst.</summary>
    private static ushort Kin(ushort rock, double roll) => rock switch
    {
        BlockIds.Basalt when roll < 0.2 => OreIds.Peridotite,
        BlockIds.Limestone or Rocks.Chalk when roll < 0.18 => OreIds.Chert,
        BlockIds.Slate or Rocks.Gneiss when roll < 0.2 => OreIds.Phyllite,
        Rocks.Claystone or BlockIds.Sandstone when roll < 0.16 => OreIds.BauxiteRock,
        _ => rock,
    };

    /// <summary>Liegt hier oben im Fels eine Linse Schieferton?</summary>
    private bool ShaleUnder(int x, int z, ushort rock)
    {
        if (!StoneReplaces(3, rock)) return false;
        int size = StoneForms[3].Cell;
        for (int cz = FloorDiv(z - StoneReach, size); cz <= FloorDiv(z + StoneReach, size); cz++)
        for (int cx = FloorDiv(x - StoneReach, size); cx <= FloorDiv(x + StoneReach, size); cx++)
            if (_stoneCells.GetOrAdd((cx, cz, 3), StoneLensIn) is { Offset: 0 } lens
                && (double)(x - lens.X) * (x - lens.X) + (double)(z - lens.Z) * (z - lens.Z) < lens.Radius * lens.Radius) return true;
        return false;
    }

    /// <summary>Dieser Boden in der Sorte der Gegend.</summary>
    private ushort LocalGround(ushort id, int x, int z) =>
        id is BlockIds.Sand or BlockIds.Gravel or BlockIds.StonySand ? LocalSand(id, SandKindAt(x, z), x, z) : id;

    /// <summary>
    /// Diese Sorte Sand oder Kies, im Bauxit an manchen Stellen Feuerton. Vintage Story streut dort viele kleine und wenige große Linsen (Halbmesser 4 und 12)
    /// ab Regen 0,27; Bauxitsand ist bei uns seltener, darum liegen die Nester dichter.
    /// </summary>
    private ushort LocalSand(ushort id, int kind, int x, int z) =>
        kind >= 0 && kind == BauxiteSand && _form.At(x, z, 14, 250) > 0.28 && Rain(x, z, Sea) / 255.0 >= 0.27 ? MoreEarth.FireClay : MoreSands.Localized(id, kind);

    private static readonly int BauxiteSand = MoreSands.KindOf(OreIds.BauxiteRock);

    /// <summary>
    /// Ist der Kies an diesem Grund matschig (Vintage Story: blocklayers, Seegrund ab Regen 0,4)? Nur in stehendem oder tiefem Wasser ab
    /// <see cref="MudDepth"/> Blöcken, in Flecken, damit daneben noch sauberer Kies liegt.
    /// </summary>
    private bool Muddy(int x, int z, int bed, int water) =>
        water - bed >= MudDepth && Rain(x, z, bed) / 255.0 >= 0.4 && _form.At(x, z, 23, 249) > -0.15;

    /// <summary>So tief ist das Wasser über matschigem Kies mindestens.</summary>
    public const int MudDepth = 4;

    /// <summary>Der letzte Schritt der Erzeugung: Aus gewöhnlichem Sand und Kies wird der des Gesteins.</summary>
    private void SortSands(Chunk chunk, int x0, int y0, int z0, in GroundPatch ground)
    {
        if (!RockSands) return;
        for (int lz = 0; lz < S; lz++)
        for (int lx = 0; lx < S; lx++)
        {
            int kind = -2, surface = ground[lx, lz].Height;
            for (int ly = 0; ly < S && y0 + ly <= surface + 3; ly++)
            {
                ushort id = chunk.Get(lx, ly, lz);
                if (id is not (BlockIds.Sand or BlockIds.Gravel or BlockIds.StonySand)) continue;
                if (id == BlockIds.Gravel && y0 + ly >= surface - 3 && ground[lx, lz].Flooded && Muddy(x0 + lx, z0 + lz, surface, ground[lx, lz].Water))
                {
                    chunk.Set(lx, ly, lz, MoreEarth.MuddyGravel);
                    continue;
                }
                if (kind == -2) kind = SandKindAt(x0 + lx, z0 + lz);
                int own = kind;
                bool deep = y0 + ly < surface - SandDeep;
                if (deep)
                    for (int d = 1; d <= 4 && ly - d >= 0; d++)
                    {
                        ushort rock = chunk.Get(lx, ly - d, lz);
                        if (OreScan.KindOf(rock) >= 0) rock = ColumnAt(x0 + lx, z0 + lz, surface).At(y0 + ly - d, out _); // über Erz zählt sein Wirt, sonst verriete der Kies das Lager
                        if (!BlockRegistry.IsRock(rock)) continue;
                        own = MoreSands.KindOf(rock);
                        break;
                    }
                ushort sorted = deep ? MoreSands.Localized(id, own) : LocalSand(id, own, x0 + lx, z0 + lz);
                if (sorted != id) chunk.Set(lx, ly, lz, sorted);
            }
        }
    }
}

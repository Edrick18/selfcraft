using System.Collections.Concurrent;
using Selfcraft.Core.Content;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Eine Linse aus Travertin oder Tuff um (<see cref="X"/>, <see cref="Z"/>): folgt dem Boden, beginnt <see cref="Offset"/> Blöcke unter dem obersten
/// Fels und ist in der Mitte <see cref="Thickness"/> Blöcke dick. <see cref="Kind"/>: 0 Travertin, 1 eine kleine Lage Travertin, 2 Tuff.
/// </summary>
public readonly record struct StoneLens(int X, int Z, double Radius, int Thickness, int Offset, int Kind);

/// <summary>
/// Travertin und Tuff (Bauen und Deko). Vintage Story legt Travertin als flache Scheiben in Kalkstein, kleinere auch in Schiefer
/// (<c>worldgen/deposits/rock/travertine.json</c>); Tuff erzeugt es gar nicht, hier steckt er in den Vulkanländern im Basalt und Andesit.
/// Die Linsen kommen ganz zuletzt, mit eigenen Zufallszahlen, und ersetzen nur das jeweilige Gestein; was darüber an losen Steinen, Findlingen
/// und Geröll aus ihm lag, wechselt mit. Alles andere bleibt Block für Block, wie es war. Zahlen vorläufig (Entwurf von Claude).
/// </summary>
public sealed partial class TerrainGenerator
{
    private const int StoneKinds = 3;
    private static readonly (int Cell, double Share, int Small, int Wide, int Thin, int Thick)[] StoneForms =
        [(96, 0.55, 10, 22, 2, 6), (64, 0.35, 5, 9, 1, 3), (80, 0.6, 8, 18, 2, 5)];

    /// <summary>Weiter als so viele Blöcke reicht keine Linse zur Seite.</summary>
    public const int StoneReach = 27;

    private const double StoneHintShare = 0.02;

    /// <summary>Linsen aus Travertin und Tuff erzeugen? Nur Tests schalten sie aus, um zu vergleichen, was sie verändern.</summary>
    public bool StoneBeds { get; init; } = true;

    private readonly ConcurrentDictionary<(int, int, int), StoneLens?> _stoneCells = new();

    /// <summary>Linsen, deren Mitte höchstens <paramref name="radius"/> Blöcke (je Achse) entfernt ist.</summary>
    public IEnumerable<StoneLens> StoneLensesNear(int x, int z, int radius)
    {
        for (int kind = 0; kind < StoneKinds; kind++)
        {
            int size = StoneForms[kind].Cell;
            for (int cz = FloorDiv(z - radius, size); cz <= FloorDiv(z + radius, size); cz++)
            for (int cx = FloorDiv(x - radius, size); cx <= FloorDiv(x + radius, size); cx++)
                if (_stoneCells.GetOrAdd((cx, cz, kind), StoneLensIn) is { } lens && System.Math.Abs(lens.X - x) <= radius && System.Math.Abs(lens.Z - z) <= radius)
                    yield return lens;
        }
    }

    private StoneLens? StoneLensIn((int X, int Z, int Kind) cell)
    {
        double Roll(int k) => Hashing.Unit(Seed + 9411 + cell.Kind, cell.X, k, cell.Z);
        var form = StoneForms[cell.Kind];
        if (Roll(0) >= form.Share) return null;
        int x = cell.X * form.Cell + (int)(Roll(1) * form.Cell), z = cell.Z * form.Cell + (int)(Roll(2) * form.Cell);
        if (cell.Kind == 2 && GeologyAt(x, z).Kind != GeoProvince.Volcanic) return null;
        double thick = Roll(4) * Roll(4); // dünne sind häufiger
        return new StoneLens(x, z, form.Small + Roll(3) * (form.Wide - form.Small), form.Thin + (int)(thick * (form.Thick - form.Thin + 1)),
            Roll(5) < 0.65 ? 0 : 1 + (int)(Roll(6) * 8), cell.Kind);
    }

    /// <summary>Ersetzt die Linse dieses Gestein?</summary>
    public static bool StoneReplaces(int kind, ushort rock) => kind == 2 ? rock == BlockIds.Basalt || rock == Rocks.Andesite
        : rock == BlockIds.Limestone || kind == 1 && rock == BlockIds.Slate;

    private void PlaceStoneBeds(Chunk chunk, int x0, int y0, int z0, in GroundPatch ground)
    {
        if (!StoneBeds || y0 > ground.Highest + 3) return;
        IReadOnlyList<StructurePlan>? plans = null;
        foreach (var lens in StoneLensesNear(x0 + S / 2, z0 + S / 2, S / 2 + StoneReach))
        {
            ushort stone = lens.Kind == 2 ? StoneRocks.Tuff : StoneRocks.Travertine;
            for (int lz = System.Math.Max(0, lens.Z - StoneReach - z0); lz <= System.Math.Min(S - 1, lens.Z + StoneReach - z0); lz++)
            for (int lx = System.Math.Max(0, lens.X - StoneReach - x0); lx <= System.Math.Min(S - 1, lens.X + StoneReach - x0); lx++)
            {
                int x = x0 + lx, z = z0 + lz;
                double dx = x - lens.X, dz = z - lens.Z, r = (dx * dx + dz * dz) / (lens.Radius * lens.Radius);
                if (r < 1.5) r += _form.At(x, z, 9, 246) * 0.4; // ausgefranster Rand
                if (r >= 1) continue;
                var g = ground[lx, lz];
                int rockTop = g.Height - SurfaceOf(x, z, g, ground.Drop(lx, lz)).Deep - 1;
                int to = rockTop - lens.Offset, from = to - (int)((lens.Thickness - 1) * (1 - System.Math.Max(0, r)) + 0.5);
                if (lens.Offset == 0) to = g.Height; // liegt der Fels dort blank, gehört auch er dazu
                for (int y = System.Math.Max(y0, from); y <= System.Math.Min(y0 + S - 1, to); y++)
                    if (StoneReplaces(lens.Kind, chunk.Get(lx, y - y0, lz))) chunk.Set(lx, y - y0, lz, stone);

                if (lens.Offset > 0 || g.Flooded || g.Height + 1 >= y0 + S || g.Height + 3 < y0) continue;
                ushort host = HostRock(x, rockTop, z);
                if (!StoneReplaces(lens.Kind, host)) continue;
                for (int y = System.Math.Max(y0, g.Height + 1); y <= System.Math.Min(y0 + S - 1, g.Height + 3); y++)
                {
                    ushort here = chunk.Get(lx, y - y0, lz), swap = StoneSurface(here, host, stone);
                    if (swap != here) chunk.Set(lx, y - y0, lz, swap);
                }

                // hier und da ein loser Stein als Zeichen: nur in Luft und an Stelle von hohem Gras
                int top = g.Height + 1 - y0;
                if ((uint)top >= S || Hashing.Unit(Seed + 9417, x, lens.Kind, z) >= StoneHintShare) continue;
                ushort free = chunk.Get(lx, top, lz);
                if (free is not (BlockIds.Air or BlockIds.TallGrass) || !MayLie(chunk, ground, x, top, z, free)) continue;
                plans ??= _structures.PlansIn(x0, z0, x0 + S - 1, z0 + S - 1);
                if (!Built(plans, x, z)) chunk.Set(lx, top, lz, Rocks.LooseOf(stone));
            }
        }
    }

    /// <summary>Lose Steine, Findlinge und Geröll aus dem ersetzten Gestein werden zu solchen aus dem neuen; alles andere bleibt.</summary>
    private static ushort StoneSurface(ushort id, ushort host, ushort stone)
    {
        if (id == Rocks.LooseOf(host)) return Rocks.LooseOf(stone);
        if (!BlockIds.IsErratic(id) && !BlockIds.IsRubble(id) || BlockRegistry.StainedRocks[BlockIds.RockIn(id)] != host) return id;
        return BlockIds.IsErratic(id) ? BlockIds.ErraticOf(stone, BlockIds.IsMossyErratic(id)) : BlockIds.RubbleOf(stone);
    }
}

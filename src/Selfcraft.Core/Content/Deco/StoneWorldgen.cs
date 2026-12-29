using System.Collections.Concurrent;
using Selfcraft.Core.Content;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Eine Linse aus Travertin, Tuff, Schieferton oder Schlackegestein um (<see cref="X"/>, <see cref="Z"/>): folgt dem Boden, beginnt <see cref="Offset"/> Blöcke unter dem obersten
/// Fels und ist in der Mitte <see cref="Thickness"/> Blöcke dick. <see cref="Kind"/>: 0 Travertin, 1 eine kleine Lage Travertin, 2 Tuff, 3 Schieferton, 4 Schlackegestein.
/// </summary>
public readonly record struct StoneLens(int X, int Z, double Radius, int Thickness, int Offset, int Kind);

/// <summary>
/// Travertin und Tuff (Bauen und Deko). Vintage Story legt Travertin als flache Scheiben in Kalkstein, kleinere auch in Schiefer
/// (<c>worldgen/deposits/rock/travertine.json</c>); Tuff erzeugt es gar nicht, hier steckt er in den Vulkanländern im Basalt und Andesit.
/// Ebenso das Schlackegestein. Schieferton ist dort eines der gewöhnlichen Schichtgesteine; hier liegt er in weiten Lagen zwischen den anderen Schichten.
/// Die Linsen kommen ganz zuletzt, mit eigenen Zufallszahlen, und ersetzen nur das jeweilige Gestein; was darüber an losen Steinen, Findlingen
/// und Geröll aus ihm lag, wechselt mit. Alles andere bleibt Block für Block, wie es war. Zahlen vorläufig (Entwurf von Claude).
/// </summary>
public sealed partial class TerrainGenerator
{
    private const int StoneKinds = 5;
    private static readonly (int Cell, double Share, int Small, int Wide, int Thin, int Thick)[] StoneForms =
        [(96, 0.55, 10, 22, 2, 6), (64, 0.35, 5, 9, 1, 3), (80, 0.6, 8, 18, 2, 5), (112, 0.75, 18, 44, 3, 9), (72, 0.6, 6, 14, 2, 6)];

    private static readonly ushort[] StoneOf = [StoneRocks.Travertine, StoneRocks.Travertine, StoneRocks.Tuff, MoreRocks.Shale, MoreRocks.Scoria];

    /// <summary>Weiter als so viele Blöcke reicht keine Linse zur Seite.</summary>
    public const int StoneReach = 55;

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
        if (cell.Kind is 2 or 4 && GeologyAt(x, z).Kind != GeoProvince.Volcanic) return null;
        double thick = Roll(4) * Roll(4); // dünne sind häufiger
        return new StoneLens(x, z, form.Small + Roll(3) * (form.Wide - form.Small), form.Thin + (int)(thick * (form.Thick - form.Thin + 1)),
            Roll(5) < 0.65 ? 0 : 1 + (int)(Roll(6) * 8), cell.Kind);
    }

    /// <summary>Ersetzt die Linse dieses Gestein?</summary>
    public static bool StoneReplaces(int kind, ushort rock) => kind is 2 or 4 ? rock == BlockIds.Basalt || rock == Rocks.Andesite
        : kind == 3 ? rock == Rocks.Claystone || rock == BlockIds.Slate || rock == BlockIds.Limestone || rock == BlockIds.Sandstone
        : rock == BlockIds.Limestone || kind == 1 && rock == BlockIds.Slate;

    /// <summary>Wie weit außen in der Linse die Säule liegt, der Rand ist ausgefranst: unter 1 gehört sie dazu.</summary>
    private double LensEdge(in StoneLens lens, int x, int z)
    {
        double dx = x - lens.X, dz = z - lens.Z, r = (dx * dx + dz * dz) / (lens.Radius * lens.Radius);
        return r < 1.5 ? r + _form.At(x, z, 9, 246) * 0.4 : r;
    }

    /// <summary>Unterster und oberster Block der Linse in dieser Säule. Beginnt sie am obersten Fels, gehört auch blanker Fels dazu.</summary>
    private static (int From, int To) LensSpan(in StoneLens lens, double share, int rockTop, int height)
    {
        int to = rockTop - lens.Offset, from = to - (int)((lens.Thickness - 1) * (1 - System.Math.Max(0, share)) + 0.5);
        return (from, lens.Offset == 0 ? height : to);
    }

    /// <summary>Die Linsen in einer Säule für das Fernland, in der Reihenfolge, in der sie einander ersetzen; null: keine.</summary>
    private List<(int From, int To, int Kind)>? StoneBedsAt(int x, int z, in Ground g, int drop)
    {
        if (!StoneBeds) return null;
        List<(int, int, int)>? beds = null;
        int rockTop = -1;
        for (int kind = 0; kind < StoneKinds; kind++)
        {
            int size = StoneForms[kind].Cell, reach = (int)(StoneForms[kind].Wide * 1.23) + 1;
            for (int cz = FloorDiv(z - reach, size); cz <= FloorDiv(z + reach, size); cz++)
            for (int cx = FloorDiv(x - reach, size); cx <= FloorDiv(x + reach, size); cx++)
            {
                if (_stoneCells.GetOrAdd((cx, cz, kind), StoneLensIn) is not { } lens || LensEdge(lens, x, z) is var r && r >= 1) continue;
                if (rockTop < 0) rockTop = g.Height - SurfaceOf(x, z, g, drop).Deep - 1;
                var (from, to) = LensSpan(lens, r, rockTop, g.Height);
                (beds ??= []).Add((from, to, kind));
            }
        }
        return beds;
    }

    /// <summary>Was die Linsen einer Säule in dieser Höhe aus dem Gestein machen.</summary>
    private static ushort Bedded(List<(int From, int To, int Kind)>? beds, ushort rock, int y)
    {
        if (beds is not null)
            foreach (var (from, to, kind) in beds)
                if (y >= from && y <= to && StoneReplaces(kind, rock)) rock = StoneOf[kind];
        return rock;
    }

    private void PlaceStoneBeds(Chunk chunk, int x0, int y0, int z0, in GroundPatch ground)
    {
        if (!StoneBeds || y0 > ground.Highest + 3) return;
        IReadOnlyList<StructurePlan>? plans = null;
        foreach (var lens in StoneLensesNear(x0 + S / 2, z0 + S / 2, S / 2 + StoneReach))
        {
            ushort stone = StoneOf[lens.Kind];
            int reach = (int)(lens.Radius * 1.23) + 1; // weiter franst der Rand nicht aus
            for (int lz = System.Math.Max(0, lens.Z - reach - z0); lz <= System.Math.Min(S - 1, lens.Z + reach - z0); lz++)
            for (int lx = System.Math.Max(0, lens.X - reach - x0); lx <= System.Math.Min(S - 1, lens.X + reach - x0); lx++)
            {
                int x = x0 + lx, z = z0 + lz;
                double r = LensEdge(lens, x, z);
                if (r >= 1) continue;
                var g = ground[lx, lz];
                int rockTop = g.Height - SurfaceOf(x, z, g, ground.Drop(lx, lz)).Deep - 1;
                var (from, to) = LensSpan(lens, r, rockTop, g.Height);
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
        PlaceRockSigns(chunk, x0, y0, z0, ground, ref plans);
    }

    /// <summary>So tief unter dem Boden darf ein Nest der Erzgesteine beginnen, damit obenauf noch seine Steine liegen.</summary>
    private const int SignDepth = 7;

    private const double CaveStoneShare = 0.07;

    /// <summary>
    /// Hornstein, Phyllit, Bauxit und die übrigen Gesteine der Erze (<see cref="MoreRocks"/>) verraten sich wie jedes andere: Reicht ein Nest bis dicht unter den
    /// Boden, sind die losen Steine, Findlinge und das Geröll darüber aus ihm. Auf dem Boden von Höhlen, die ein Nest anschneiden, liegen seine Steine ebenso;
    /// Peridotit und Kimberlit kommen nur dort zum Vorschein.
    /// </summary>
    private void PlaceRockSigns(Chunk chunk, int x0, int y0, int z0, in GroundPatch ground, ref IReadOnlyList<StructurePlan>? plans)
    {
        if (!OreContent) return;
        foreach (var p in RockPocketsIn(x0, z0, x0 + S - 1, z0 + S - 1))
        {
            if (MoreRocks.IndexOf(p.Block) < 0) continue;
            int rh = (int)System.Math.Ceiling(p.RadiusH);
            for (int z = System.Math.Max(z0, p.Z - rh); z <= System.Math.Min(z0 + S - 1, p.Z + rh); z++)
            for (int x = System.Math.Max(x0, p.X - rh); x <= System.Math.Min(x0 + S - 1, p.X + rh); x++)
            {
                int lx = x - x0, lz = z - z0;
                double dx = (x - p.X) / p.RadiusH, dz = (z - p.Z) / p.RadiusH, r = dx * dx + dz * dz;
                if (r > 1) continue;
                int high = p.Y + (int)(p.RadiusV * (p.Pipe ? 1 : System.Math.Sqrt(1 - r))), low = 2 * p.Y - high;
                for (int y = System.Math.Max(y0 + 1, low); y <= System.Math.Min(y0 + S - 1, high + 1); y++)
                {
                    if (chunk.Get(lx, y - y0, lz) != BlockIds.Air || chunk.Get(lx, y - y0 - 1, lz) != p.Block) continue;
                    double roll = Hashing.Unit(Seed + 9418, x, y, z);
                    if (roll < CaveStoneShare) chunk.Set(lx, y - y0, lz, roll < CaveStoneShare / 3 ? BlockIds.RubbleOf(p.Block) : Rocks.LooseOf(p.Block));
                }

                var g = ground[lx, lz];
                if (g.Flooded || high < g.Height - SignDepth || g.Height + 1 >= y0 + S || g.Height + 3 < y0) continue;
                for (int y = System.Math.Max(y0, g.Height + 1); y <= System.Math.Min(y0 + S - 1, g.Height + 3); y++)
                    if (StoneSign(chunk.Get(lx, y - y0, lz), p.Block) is > 0 and var swap) chunk.Set(lx, y - y0, lz, swap);
                int top = g.Height + 1 - y0;
                if ((uint)top >= S || Hashing.Unit(Seed + 9419, x, p.Salt, z) >= StoneHintShare) continue;
                ushort free = chunk.Get(lx, top, lz);
                if (free is not (BlockIds.Air or BlockIds.TallGrass) || !MayLie(chunk, ground, x, top, z, free)) continue;
                plans ??= _structures.PlansIn(x0, z0, x0 + S - 1, z0 + S - 1);
                if (!Built(plans, x, z)) chunk.Set(lx, top, lz, Rocks.LooseOf(p.Block));
            }
        }
    }

    /// <summary>Loser Stein, Findling oder Geröll, gleich aus welchem Gestein: derselbe aus <paramref name="rock"/>. 0: etwas anderes.</summary>
    private static ushort StoneSign(ushort id, ushort rock) =>
        id == BlockIds.LooseStones || Rocks.IsLoose(id) ? Rocks.LooseOf(rock)
        : BlockIds.IsErratic(id) ? BlockIds.ErraticOf(rock, BlockIds.IsMossyErratic(id)) : BlockIds.IsRubble(id) ? BlockIds.RubbleOf(rock) : (ushort)0;

    /// <summary>Lose Steine, Findlinge und Geröll aus dem ersetzten Gestein werden zu solchen aus dem neuen; alles andere bleibt.</summary>
    private static ushort StoneSurface(ushort id, ushort host, ushort stone)
    {
        if (id == Rocks.LooseOf(host)) return Rocks.LooseOf(stone);
        if (!BlockIds.IsErratic(id) && !BlockIds.IsRubble(id) || BlockRegistry.StainedRocks[BlockIds.RockIn(id)] != host) return id;
        return BlockIds.IsErratic(id) ? BlockIds.ErraticOf(stone, BlockIds.IsMossyErratic(id)) : BlockIds.RubbleOf(stone);
    }
}

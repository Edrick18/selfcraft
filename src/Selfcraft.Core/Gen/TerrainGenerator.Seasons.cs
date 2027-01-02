using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Was in einem Chunk mit den Jahreszeiten friert und taut: Eis auf Gewässern, Firn an der Schneegrenze, Schneeflecken darunter. Die Erzeugung
/// selbst kennt kein Datum und setzt den Stand nach dem Jahresmittel; hier steht je Stelle, ab welcher Kälte sie gefroren ist und was sonst dort
/// liegt. Den Rest macht der Server (<c>GameServer.Seasons.cs</c>).
/// </summary>
public sealed partial class TerrainGenerator
{
    /// <summary>So tief unter die Oberfläche reicht der Firn höchstens (<see cref="ClimateGround"/>).</summary>
    private const int FirnDepth = 2;

    /// <summary>Vom Jahresmittel in der Mitte eines Chunks weicht es darin um weniger als so viel ab (°C), auch bei der kürzesten Strecke von Pol zu Äquator.</summary>
    private const double MeanMargin = 1;

    /// <summary>Um so viele Blöcke kann der geebnete Platz eines Bauwerks über dem Gelände des Chunks liegen.</summary>
    private const int PlotRise = 8;

    /// <summary>
    /// Die wechselnden Stellen dieses Chunks, <c>null</c> ohne solche. Wo es dafür nie kalt genug wird, kostet das fast nichts.
    /// <paramref name="fresh"/>: der Chunk kommt unverändert aus <see cref="Generate"/>.
    /// </summary>
    public SeasonSpots? SeasonSpotsOf(Chunk chunk, bool fresh)
    {
        var o = chunk.Pos.Origin;
        if (MeanTemperature is null || chunk.IsUniform || o.Y < 0 || o.Y + S <= Sea - FirnDepth || o.Y >= WorldConstants.WorldHeight) return null;
        double mean = Zone(o.X + S / 2, o.Z + S / 2).Mean - MeanMargin;
        var spots = new List<SeasonSpot>();
        if (DeepWinter.Ice(mean, o.Y + S - 1) < IceFrom + 1) IceSpots(chunk.Pos, spots);
        double line = Sea + SnowLine(mean) - SnowFray - SnowPatches - (mean < TundraFrom ? HollowSnow : 0); // in den Mulden der Tundra liegt er tiefer
        if (o.Y + S > line) FirnSpots(chunk, fresh, line, spots);
        return spots.Count == 0 ? null : new SeasonSpots(spots.ToArray());
    }

    /// <summary>Der kälteste Tag im Jahr: friert es selbst dann nicht, friert es nie.</summary>
    private static readonly SeasonFrost DeepWinter = new(-1, HarshWinters: true);

    private void IceSpots(Math.ChunkPos pos, List<SeasonSpot> spots)
    {
        var tile = GroundTile(pos.X, pos.Z);
        var o = pos.Origin;
        for (int i = 0; i < tile.Length; i++)
        {
            var g = tile[i];
            if (!g.Flooded || g.Water < o.Y || g.Water >= o.Y + S) continue;
            int lx = i % S, lz = i / S, x = o.X + lx, z = o.Z + lz;
            double mean = Zone(x, z).Mean, coldest = DeepWinter.Ice(mean, g.Water);
            double cold = System.Math.Min(IceFrom + 1, FreezesBelow(x, z, g.Height, g.Water, coldest));
            if (cold <= coldest) continue;
            ushort thawed = StandingWater(x, z, g.Water);
            if (g.Water - g.Height == 1 && WaterBedAt(x, z, g, thawed, TopAt(x, z)) is { Id: > 0 } bed) thawed = bed.Id; // was nur einen Block tief steht, treibt im Frühjahr neu aus
            spots.Add(new SeasonSpot(SeasonKind.Ice, (byte)lx, (byte)g.Water, (byte)lz, 0, (float)mean, (float)cold, 0, IceAt(x, z), thawed, 0, 0));
        }
    }

    /// <summary>
    /// Firn und Schneeflecken, nur wo die Erzeugung sie wirklich gesetzt hat. Bei einem Chunk aus dem Spielstand gilt dafür die Regel für das
    /// freie Land; er wird nur dann noch einmal erzeugt (im Hintergrund), wenn dort etwas anderes stehen könnte: ein Bauwerk, ein
    /// Höhleneingang oder ein Felsblock.
    /// </summary>
    private void FirnSpots(Chunk chunk, bool fresh, double line, List<SeasonSpot> spots)
    {
        var o = chunk.Pos.Origin;
        var tile = GroundTile(chunk.Pos.X, chunk.Pos.Z);
        int highest = 0;
        foreach (var g in tile) highest = System.Math.Max(highest, g.Height);
        if (highest + PlotRise < line || highest + PlotRise < o.Y) return;
        var plans = _structures.PlansIn(o.X, o.Z, o.X + S - 1, o.Z + S - 1);
        bool special = plans.Count > 0 || EntrancesNear(o.X + S / 2, o.Z + S / 2, S / 2 + MouthReach).Count > 0;
        var made = new Lazy<Chunk>(() => fresh ? chunk : Generate(chunk.Pos));
        var rocks = new Lazy<RockColumns>(() => new RockColumns(this, o.X, o.Z, o.X + S - 1, o.Z + S - 1));
        var deposits = DepositsIn(o.X, o.Z, o.X + S - 1, o.Z + S - 1);
        Span<ushort> ground = stackalloc ushort[FirnDepth + 1];
        for (int i = 0; i < tile.Length; i++)
        {
            int lx = i % S, lz = i / S, x = o.X + lx, z = o.Z + lz;
            bool Made(int y, ushort frozen, ushort thawed)
            {
                if (y < o.Y || y >= o.Y + S) return false;
                bool sure = !fresh && !special && !(BlockRegistry.Get(thawed).Material == BlockMaterial.Stone && chunk.Get(lx, y - o.Y, lz) == thawed);
                return sure || made.Value.Get(lx, y - o.Y, lz) == frozen;
            }
            void Add(SeasonKind kind, int y, int depth, double mean, double cold, double snow, ushort frozen, ushort thawed, ushort over0, ushort over1) =>
                spots.Add(new SeasonSpot(kind, (byte)lx, (byte)y, (byte)lz, (byte)depth, (float)mean, (float)cold, (float)snow, frozen, thawed, over0, over1));

            int plot = -1; // Höhe des geebneten Platzes
            foreach (var plan in plans)
                if (plan.Overlaps(x, z, x, z)) plot = plan.GroundY;
            if (plot >= line && PlotGround(x, z, plot, BlockIds.Grass, firn: false) is var bared && Made(plot, BlockIds.Firn, bared))
            {
                double mean = Zone(x, z).Mean, fray = Fray(x, z);
                Add(SeasonKind.Firn, plot, 0, mean, FirnBelow(plot, fray, 0), FirnBelow(plot, fray, SnowPatches * Patch(x, z, 171.6)), BlockIds.Firn, bared, 0, 0);
            }

            var g = tile[i];
            int h = g.Height;
            if (g.Flooded || h < line || h + 1 < o.Y || h - FirnDepth >= o.Y + S) continue;
            int drop = lx > 0 && lx < S - 1 && lz > 0 && lz < S - 1 ? DropIn(tile, i) : DropAt(x, z, h);
            var surface = SurfaceOf(x, z, g, drop);
            if (surface.Top == BlockIds.Firn)
            {
                Thawed(x, z, g, drop, rocks, deposits, ground);
                double mean = Zone(x, z).Mean, fray = Fray(x, z), hollow = SlopeMarkAt(x, z) is { Kind: SlopeMarkKind.SnowHollow } && !IsFirn(h, mean, fray) ? HollowSnow : 0;
                double cold = FirnBelow(h, fray, hollow), snow = FirnBelow(h, fray, hollow + SnowPatches * Patch(x, z, 171.6));
                for (int depth = 0; depth <= surface.Deep; depth++)
                    if (h - depth != plot && Made(h - depth, BlockIds.Firn, ground[depth]))
                        Add(SeasonKind.Firn, h - depth, depth, mean, cold, snow, BlockIds.Firn, ground[depth], ground[0], ground[1]);
            }
            else if (Made(h + 1, BlockIds.SnowLayer, BlockIds.Air) && ClimatePlant(x, z, h, surface.Top) == BlockIds.SnowLayer)
                Add(SeasonKind.Patch, h + 1, 0, Zone(x, z).Mean, FirnBelow(h, Fray(x, z), SnowPatches * Patch(x, z, 171.6)), 0, BlockIds.SnowLayer, BlockIds.Air, 0, 0);
        }
    }

    /// <summary>
    /// Unter diesem Jahresmittel liegt ein Boden der Höhe <paramref name="h"/> höchstens <paramref name="room"/> Blöcke unter der Schneegrenze
    /// (0: im Firn). Umkehrung von <see cref="SnowLine"/>.
    /// </summary>
    private static double FirnBelow(int h, double fray, double room)
    {
        double above = h - Sea - fray * SnowFray + room - SnowLine(-8);
        return -8 + above / (above > 0 ? 3.4 : 5);
    }

    private static int DropIn(Ground[] tile, int i)
    {
        int lowest = System.Math.Min(System.Math.Min(tile[i - 1].Height, tile[i + 1].Height), System.Math.Min(tile[i - S].Height, tile[i + S].Height));
        return tile[i].Height - lowest;
    }

    /// <summary>Die obersten Blöcke einer Säule, wie die Erzeugung sie ohne Firn gesetzt hätte.</summary>
    private void Thawed(int x, int z, in Ground g, int drop, Lazy<RockColumns> rocks, IReadOnlyList<Deposit> deposits, Span<ushort> ground)
    {
        var (kind, top, under, deep) = SurfaceOf(x, z, g, drop, firn: false);
        bool redClay = IsRedClay(x, z, g, kind, top), entered = false;
        for (int depth = 0; depth < ground.Length; depth++)
        {
            ushort id = redClay ? BlockIds.RedClay : depth == 0 ? top : depth <= deep ? under : BlockIds.Stone;
            if (id == BlockIds.Stone)
            {
                if (!entered) rocks.Value.Enter(x, z, g.Height);
                entered = true;
                id = RockAt(x, g.Height - depth, z, rocks.Value, deposits);
            }
            ground[depth] = LocalGround(id, x, z);
        }
    }
}

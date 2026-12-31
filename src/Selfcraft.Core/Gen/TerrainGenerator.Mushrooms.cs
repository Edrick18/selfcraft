using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Eine wilde Stelle, wie die Welt sie anlegt: Art, Block mit dem Myzel und die Pilze, die zu Beginn davon stehen (bei manchen Arten keine). <paramref name="Places"/> sagt zu einem Wurf
/// (<see cref="Mycelium.Roll"/>), wohin die Pilze eines Schubs in der unberührten Welt kommen.
/// </summary>
public sealed record WildMycelium(Mushroom Kind, BlockPos Pos, IReadOnlyList<ShroomFruit> Fruits, Func<long, IReadOnlyList<ShroomFruit>> Places);

/// <summary>
/// Wo Myzel lebt. Die Stellen hängen nur an der Weltzahl, an den Bäumen und am Boden, nie an fertigen Chunks: Server und Erzeugung kommen auf dieselben, in jeder Reihenfolge.
/// Regeln und Zahlen nach Vintage Story 1.22.7 (<c>ForestFloorSystem</c>, <c>GenVegetationAndPatches</c>, <c>BlockMushroom</c>): Wiesenpilze würfeln je Chunk-Säule, Waldpilze je
/// Baum im Umkreis des Stamms, Baumpilze je Baum am Fuß seines Stamms. Jede Art gehört zu einer von sieben Karten und wächst nur in deren Flecken.
/// </summary>
public sealed partial class TerrainGenerator
{
    /// <summary>„Menge“ wird mit einem Würfel von 0,5 bis 4,5 malgenommen, im Mittel damit.</summary>
    private const double ShroomLuck = 2.5;

    /// <summary>Versuche je Baum, je Einheit Menge und Walddichte: unter dem Baum und an seinem Stamm.</summary>
    private const double UnderTreeTries = 0.003, OnTreeTries = 3;

    /// <summary>So weit neben dem Stamm sitzt das Myzel höchstens; an ihm wird bis zu so vielen Blöcken hoch gesucht.</summary>
    private const int UnderTreeReach = 5, OnTreeHeight = 5;

    /// <summary>Unter diesem Wert der Walddichte ist der Wald zu licht für Pilze; auf der Wiese darf höchstens so viel Wald sein.</summary>
    private const double LeastForest = 0.4, MeadowForest = 0.2;

    /// <summary>Walddichte im besten Klima geteilt durch das Quadrat des Waldes (ein Hauch mehr gegen Rundung); weiter als das zweite sitzt kein Holz, an das ein Baumpilz kommt, neben dem Fuß seines Baums.</summary>
    private const double RichestForest = 5.0001;
    private const int TrunkSpan = 2;

    /// <summary>So viele Karten gibt es, und so weit sind ihre großen und kleinen Flecken (Blöcke).</summary>
    private const int ShroomMaps = 7;
    private const double ShroomMapWide = 1024, ShroomMapFine = 341;

    /// <summary>
    /// Ab diesem Wert der Karte gelingt mancher, ab dem zweiten jeder Versuch. So gewählt, dass jede Karte rund 27 Prozent des Landes deckt wie im Vorbild
    /// (geschätzt: Flecken und Grenzen sind dort nachgelesen, die Umrechnung seines Rauschens nicht).
    /// </summary>
    private const double ShroomMapFrom = 0.095, ShroomMapFull = 0.15;

    /// <summary>
    /// Welche Pilze zu den Stellen im Viertel einer Chunk-Säule (<see cref="MyceliaIn(int, int, int)"/>) gerade gehören (Art und Plätze), sagt in einer laufenden Welt der Server; ohne ihn
    /// sind es die vom Beginn der Welt.
    /// </summary>
    public Func<int, int, int, IEnumerable<(ushort Kind, IReadOnlyList<ShroomFruit> Fruits)>>? MushroomsNow { get; set; }

    private readonly RecentCells<(int, int), WildMycelium[]> _mycelia = new(16384);

    /// <summary>Die Chunks einer Säule entstehen zugleich und fragen alle dieselben Viertel: Je Viertel sucht nur einer, die anderen warten auf ihn.</summary>
    private readonly object[] _myceliaTurn = [.. Enumerable.Range(0, 64).Select(_ => new object())];
    private PerlinNoise? _shroomMaps;

    /// <summary>Wie sehr eine Art hier vorkommt, 0 bis 1: ihre Karte (nach Weltzahl eine von sieben) mit fast scharfem Rand.</summary>
    public double ShroomSpread(Mushroom kind, int x, int z)
    {
        var noise = _shroomMaps ??= new PerlinNoise(Seed + 0x5a10);
        double map = 40.7 + 97.3 * (int)(Hashing.Unit(Seed + 0x5a11, kind.Id, 0, 0) * ShroomMaps);
        double value = (noise.Noise(x / ShroomMapWide, map, z / ShroomMapWide) + 0.9 * noise.Noise(x / ShroomMapFine, map + 31.9, z / ShroomMapFine)) / 1.9;
        return System.Math.Clamp((value - ShroomMapFrom) / (ShroomMapFull - ShroomMapFrom), 0, 1);
    }

    /// <summary>
    /// Wie gut der Wald hier für Pilze ist: Dichte im Quadrat mal vier mal Fruchtbarkeit des Klimas (<see cref="ClimateFertility"/>), 0 wo er zu licht oder zu karg ist.
    /// </summary>
    private double ShroomForest(int x, int z, int h)
    {
        double wood = Forest01(x, z), fertile = ClimateFertility.At(Rain(x, z, h) / 255, ShroomWarmth(x, z, h), ClimateFertility.RelativeHeight(h)), value = wood * wood * 4 * (fertile + 0.25);
        return fertile <= 0.25 || value <= LeastForest ? 0 : value;
    }

    /// <summary>Höhe des Bodens, wenn hier Pilze wachsen können (Erde und Gras, trocken, nicht an Bauwerken und Höhleneingängen).</summary>
    private int? ShroomSoil(int x, int z)
    {
        var g = FinishedGroundAt(x, z);
        if (g.Flooded || IsCaveMouth(x, z)) return null;
        var (kind, top, _, _) = SurfaceOf(x, z, g, DropAt(x, z, g.Height));
        if (!Mushrooms.Feeds(top) || IsRedClay(x, z, g, kind, top) || _structures.PlansNear(x, z, PlotClear).Count > 0) return null;
        return g.Height;
    }

    private bool ShroomClimate(Mushroom kind, int x, int z, int h) =>
        Rain(x, z, h) / 255 >= Mushrooms.LeastRain && ShroomWarmth(x, z, h) is var mean && mean >= kind.MinT && mean <= kind.MaxT;

    /// <summary>
    /// Für Tests: Hier könnte die Art wachsen, ganz ohne Würfel und Karte. Klima und Boden passen, und ringsum ist es licht (Wiese) oder nahebei steht im Pilzwald ein Baum, den sie mag.
    /// </summary>
    public bool ShroomSuitsForTest(Mushroom kind, int x, int z)
    {
        double wood = Forest01(x, z), mean = MeanTemperature?.Invoke(x, z) ?? 10;
        if (mean < kind.MinT) return false; // in der Höhe ist es nur kälter
        if (kind.Place == ShroomPlace.Meadow) return wood <= MeadowForest && ShroomSoil(x, z) is { } open && ShroomClimate(kind, x, z, open);
        return wood * wood * RichestForest > LeastForest
            && TreesIn(x - UnderTreeReach, z - UnderTreeReach, x + UnderTreeReach, z + UnderTreeReach).Any(t => kind.Likes(t.Plan.Kind))
            && ShroomSoil(x, z) is { } h && ShroomClimate(kind, x, z, h) && ShroomForest(x, z, h) > 0;
    }

    /// <summary>Jahresmittel in °C über dem Boden der Höhe <paramref name="h"/>: Auf dem Berg ist es kälter als im Tal.</summary>
    private double ShroomWarmth(int x, int z, int h) => (MeanTemperature?.Invoke(x, z) ?? 10) - Climate.HeightCooling(h + 1);

    /// <summary>Wohin die Pilze einer Stelle in der Erde kommen.</summary>
    private IReadOnlyList<ShroomFruit> GroundPlaces(long roll, BlockPos pos) => Mycelium.FromGround(roll, pos, (x, z) => ShroomSoil(x, z) is { } h ? new BlockPos(x, h + 1, z) : null);

    /// <summary>Alle wilden Stellen, deren Myzel in dieser Chunk-Säule sitzt.</summary>
    public IReadOnlyList<WildMycelium> MyceliaIn(int cx, int cz) => [.. Enumerable.Range(0, 4).SelectMany(quarter => MyceliaIn(cx, cz, quarter))];

    /// <summary>
    /// Die wilden Stellen in einem Viertel (16 × 16, siehe <see cref="ShroomQuarter"/>) der Säule. Ein Chunk braucht von seinen Nachbarn nur die Viertel an seinem Rand, und für die muss noch
    /// niemand das Land der übernächsten Säule rechnen.
    /// </summary>
    public IReadOnlyList<WildMycelium> MyceliaIn(int cx, int cz, int quarter)
    {
        var (hx, hz) = (2 * cx + (quarter & 1), 2 * cz + (quarter >> 1));
        if (_mycelia.TryGet((hx, hz), out var known)) return known;
        lock (_myceliaTurn[(hx & 7) * 8 + (hz & 7)]) return _mycelia.TryGet((hx, hz), out known) ? known : _mycelia.Keep((hx, hz), FindMycelia(cx, cz, hx * Half, hz * Half));
    }

    private const int Half = S / 2;

    /// <summary>In welchem Viertel seiner Säule dieser Block liegt: 0 bis 3, erst nach x, dann nach z.</summary>
    public static int ShroomQuarter(BlockPos pos) => ((pos.X & 31) >= Half ? 1 : 0) + ((pos.Z & 31) >= Half ? 2 : 0);

    /// <summary>Die Viertel ringsum, deren Pilze in diese Chunk-Säule reichen können, Säule für Säule.</summary>
    public static IEnumerable<(int Cx, int Cz, int Quarter)> ShroomQuarters(int cx, int cz)
    {
        for (int dz = -1; dz <= 1; dz++)
        for (int dx = -1; dx <= 1; dx++)
        for (int quarter = 0; quarter < 4; quarter++)
            if ((dx == 0 || (quarter & 1) == (dx < 0 ? 1 : 0)) && (dz == 0 || quarter >> 1 == (dz < 0 ? 1 : 0))) yield return (cx + dx, cz + dz, quarter);
    }

    /// <summary>Die Stellen in dem Viertel der Säule, das bei <paramref name="x0"/>, <paramref name="z0"/> beginnt.</summary>
    private WildMycelium[] FindMycelia(int cx, int cz, int x0, int z0)
    {
        var found = new List<WildMycelium>();
        bool Here(int x, int z) => x >= x0 && x < x0 + Half && z >= z0 && z < z0 + Half;
        void Add(Mushroom kind, BlockPos pos, Func<long, IReadOnlyList<ShroomFruit>> places)
        {
            // je Block nur ein Myzel
            if (!Here(pos.X, pos.Z) || found.Exists(m => m.Pos == pos)) return;
            found.Add(new(kind, pos, Mycelium.StartsBare(Seed, kind) ? [] : places(new Mycelium { Kind = kind.Id, Pos = pos }.Roll(Seed)), places));
        }

        foreach (var kind in Mushrooms.All)
        {
            if (kind.Place != ShroomPlace.Meadow || Hashing.Unit(Seed + 0x5a20 + kind.Id, cx, 0, cz) >= kind.Amount * ShroomLuck) continue;
            int x = cx * S + (int)(Hashing.Unit(Seed + 0x5a20 + kind.Id, cx, 1, cz) * S), z = cz * S + (int)(Hashing.Unit(Seed + 0x5a20 + kind.Id, cx, 2, cz) * S);
            if (!Here(x, z) || Forest01(x, z) > MeadowForest || Hashing.Unit(Seed + 0x5a20 + kind.Id, cx, 3, cz) >= ShroomSpread(kind, x, z)) continue;
            if (ShroomSoil(x, z) is not { } h || !ShroomClimate(kind, x, z, h)) continue;
            var pos = new BlockPos(x, h, z);
            Add(kind, pos, shoot => GroundPlaces(shoot, pos));
        }

        // Erst alles, was ohne den fertigen Boden zu sagen ist: Würfe, Karte, Art des Baums, Form seines Fußes. Boden und Baum rechnet nur, wo danach noch etwas wachsen kann
        foreach (var (woods, site, tx, tz) in SitesIn(x0 - UnderTreeReach, z0 - UnderTreeReach, x0 + Half - 1 + UnderTreeReach, z0 + Half - 1 + UnderTreeReach))
        {
            bool beside = tx >= x0 - TrunkSpan && tx < x0 + Half + TrunkSpan && tz >= z0 - TrunkSpan && tz < z0 + Half + TrunkSpan; // kann sein Holz in diesem Viertel haben
            if (!beside && !WoodsKinds.Exists(kind => UnderTree(kind, tx, tz, RichestForest) is { } at && Here(at.X, at.Z)) || !Stands(woods, site, tx, tz)) continue;
            double most = Forest01(tx, tz) is var wood ? wood * wood * RichestForest : 0; // mehr Pilzwald ist hier bei keinem Klima
            if (most <= LeastForest) continue;
            bool own = Here(tx, tz);
            var plan = woods.Plan(this, site);
            var ground = new Lazy<(int Foot, double Forest)>(() =>
            {
                if ((LandAt(tx >> 5, tz >> 5).Trees[tz & 31] >> (tx & 31) & 1) == 0) return (0, 0); // einer Grube gewichen
                int h = FinishedGroundAt(tx, tz).Height;
                return (h, ShroomForest(tx, tz, h));
            });
            Trees.TrunkBase? shape = null;
            TrunkFoot? trunk = null;
            foreach (var kind in Mushrooms.All)
            {
                if (kind.Place == ShroomPlace.Meadow || kind.OnTrunk && !beside || !kind.Likes(plan.Kind)) continue;
                long roll = Seed + 0x5a30 + kind.Id;
                if (!kind.OnTrunk)
                {
                    if (UnderTree(kind, tx, tz, most) is not { } at || !Here(at.X, at.Z) || Hashing.Unit(roll, tx, 3, tz) >= ShroomSpread(kind, at.X, at.Z)) continue;
                    if (UnderTree(kind, tx, tz, ground.Value.Forest) is null || ShroomSoil(at.X, at.Z) is not { } h || !ShroomClimate(kind, at.X, at.Z, h)) continue;
                    var pos = new BlockPos(at.X, h, at.Z);
                    Add(kind, pos, shoot => GroundPlaces(shoot, pos));
                    continue;
                }
                double spread = ShroomSpread(kind, tx, tz);
                if (spread <= 0) continue;
                // eine Stelle schräg neben dem Stamm
                (int Dx, int Dy, int Dz) Beside(int nth)
                {
                    ulong at = Hashing.Hash(roll, tx, 10 + nth, tz);
                    return (1 - 2 * (int)(at & 1), (int)((at >> 8) % OnTreeHeight), 1 - 2 * (int)(at >> 1 & 1));
                }
                // Kann eine der Stellen Holz neben sich haben? Bei den meisten Bäumen sagt das schon die erste: Dort ist sicher Luft und daneben sicher keines
                bool AnyWood()
                {
                    var foot = shape ??= Trees.FootOf(plan);
                    double tries = OnTreeTries * (own ? ground.Value.Forest : most) * kind.Amount * ShroomLuck;
                    for (int i = 0; i < tries; i++)
                    {
                        var (dx, dy, dz) = Beside(i);
                        bool any = false;
                        for (int side = 0; side < 4; side++)
                        {
                            var (ex, ez) = Facings.Dir(side);
                            if (!foot.MayBeWood(dx + ex, dy, dz + ez)) continue;
                            if (Here(tx + dx + ex, tz + dz + ez)) return true;
                            any = true;
                        }
                        if (!any && own && Here(tx + dx, tz + dz) && foot.IsClear(dx, dy, dz) && FinishedGroundAt(tx + dx, tz + dz) is var g
                            && ground.Value.Foot + 1 + dy > System.Math.Max(g.Height, g.Water)) return false;
                    }
                    return false;
                }
                if (!AnyWood() || ground.Value.Forest <= 0 || !ShroomClimate(kind, tx, tz, ground.Value.Foot)) continue;
                int bottom = ground.Value.Foot + 1;
                trunk ??= new TrunkFoot(this, tx, bottom, tz, GrownTree(tx, tz, bottom - 1, plan));
                double all = OnTreeTries * ground.Value.Forest * kind.Amount * ShroomLuck;
                for (int i = 0; i < all; i++)
                {
                    // ohne Holz daneben ist an diesem Baum für die Art Schluss
                    var (dx, dy, dz) = Beside(i);
                    var spot = new BlockPos(tx + dx, bottom + dy, tz + dz);
                    if (!trunk.IsFree(spot)) continue;
                    if (trunk.WoodBeside(spot) is not { } bark) break;
                    if (Hashing.Unit(roll, tx, 1000 + i, tz) >= spread) continue;
                    var foundTrunk = trunk;
                    Add(kind, bark, shoot => Mycelium.FromTrunk(shoot, bark, foundTrunk.IsWood, foundTrunk.IsFree));
                }
            }
        }
        DeadShrooms(x0, z0, x0 + Half - 1, z0 + Half - 1, (kind, pos, places) => Add(kind, pos, places)); // an totem Holz
        return [.. found];
    }

    /// <summary>Die Pilze, deren Myzel unter Bäumen sitzt.</summary>
    private static readonly List<Mushroom> WoodsKinds = [.. Mushrooms.All.Where(kind => kind is { OnTrunk: false, Place: not ShroomPlace.Meadow })];

    /// <summary>Wohin diese Art bei diesem Baum ihr Myzel setzt, oder nichts, wenn es bei dieser Walddichte (<see cref="ShroomForest"/>) nicht gelingt.</summary>
    private (int X, int Z)? UnderTree(Mushroom kind, int tx, int tz, double forest)
    {
        long roll = Seed + 0x5a30 + kind.Id;
        if (Hashing.Unit(roll, tx, 0, tz) >= UnderTreeTries * forest * kind.Amount * ShroomLuck) return null;
        return (tx + (int)(Hashing.Unit(roll, tx, 1, tz) * 2 * UnderTreeReach) - UnderTreeReach, tz + (int)(Hashing.Unit(roll, tx, 2, tz) * 2 * UnderTreeReach) - UnderTreeReach);
    }

    /// <summary>Der untere Teil eines Baums, wie er in der Welt steht: wo Holz ist (ohne Harz) und wo Luft.</summary>
    private sealed class TrunkFoot
    {
        private readonly TerrainGenerator _gen;
        private readonly HashSet<BlockPos> _wood = [], _full = [];

        public TrunkFoot(TerrainGenerator gen, int x, int y, int z, List<(int Dx, int Dy, int Dz, ushort Id)> shape)
        {
            _gen = gen;
            foreach (var (dx, dy, dz, id) in shape)
            {
                if (dy > OnTreeHeight + Mycelium.TrunkReach) continue;
                var p = new BlockPos(x + dx, y + dy, z + dz);
                _full.Add(p);
                if (Trees.IsLog(id) && !WildStuffs.HasResin(WildStuffs.GrownLog(gen.Seed, p.X, p.Y, p.Z, id))) _wood.Add(p);
            }
        }

        public bool IsWood(BlockPos p) => _wood.Contains(p);

        public bool IsFree(BlockPos p) => !_full.Contains(p) && _gen.FinishedGroundAt(p.X, p.Z) is var g && p.Y > System.Math.Max(g.Height, g.Water);

        public BlockPos? WoodBeside(BlockPos p)
        {
            for (int side = 0; side < 4; side++)
            {
                var (dx, dz) = Facings.Dir(side);
                if (IsWood(p.Offset(dx, 0, dz))) return p.Offset(dx, 0, dz);
            }
            return null;
        }
    }

    /// <summary>
    /// Setzt die Pilze aller Stellen ringsum, ganz zuletzt und nur in Luft: Alles andere bleibt, wie es ohne sie wäre. Nur wo zu Beginn der Welt einer am Boden stand, ist das hohe Gras gewichen,
    /// auch wenn er längst vergangen ist (Baumpilze verdrängen es nie). So sieht das Land gleich aus, ob jemand die ganze Zeit dort war oder heute zum ersten Mal kommt.
    /// </summary>
    private void PlaceMushrooms(Chunk chunk, int x0, int y0, int z0, in GroundPatch ground)
    {
        if (ground.Highest + OnTreeHeight + Mycelium.TrunkReach + 1 < y0 || ground.Lowest >= y0 + S) return;
        bool Inside(BlockPos pos, out int lx, out int ly, out int lz) => (uint)(lx = pos.X - x0) < S & (uint)(ly = pos.Y - y0) < S & (uint)(lz = pos.Z - z0) < S;
        foreach (var (cx, cz, quarter) in ShroomQuarters(x0 >> 5, z0 >> 5))
            foreach (var spot in MyceliaIn(cx, cz, quarter).Where(m => !m.Kind.OnTrunk))
            foreach (var (pos, _) in spot.Fruits)
                if (Inside(pos, out int lx, out int ly, out int lz) && chunk.Get(lx, ly, lz) == BlockIds.TallGrass) chunk.Set(lx, ly, lz, BlockIds.Air);
        foreach (var (cx, cz, quarter) in ShroomQuarters(x0 >> 5, z0 >> 5))
            foreach (var (kind, fruits) in MushroomsNow?.Invoke(cx, cz, quarter) ?? MyceliaIn(cx, cz, quarter).Select(m => (m.Kind.Id, m.Fruits)))
            foreach (var (pos, side) in fruits)
                if (Inside(pos, out int lx, out int ly, out int lz) && chunk.Get(lx, ly, lz) == BlockIds.Air) chunk.Set(lx, ly, lz, (ushort)(kind + side));
    }
}

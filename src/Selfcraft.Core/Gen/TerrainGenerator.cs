using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Art des Gesteins an einer Stelle; was darin vorkommt, richtet sich danach. In welcher Folge die Arten liegen, sagt der Großraum
/// (<see cref="GeoProvince"/>): Unter Schichten, Falten und Lava folgt überall das Grundgebirge.
/// </summary>
public enum Province : byte
{
    Sediment, // Schichten aus Sandstein, Kalkstein, Schiefer, Tonstein, Kreide und Konglomerat (Tafel und Becken)
    Granite,  // Grundgebirge aus Granit und Gneis (im Schild und im Kern der Gebirge bis obenhin)
    Basalt,   // Lava: Basalt, darunter Andesit (Vulkanland)
    Fold,     // gefalteter Schiefer und Marmor (Faltengürtel)
}

/// <summary>
/// Erzeugt das Gelände aus einer Startzahl. Gleiche Startzahl, gleiche Welt.
/// Darf von mehreren Threads gleichzeitig benutzt werden (nur lesende Felder und ein threadfester Zwischenspeicher).
/// </summary>
public sealed partial class TerrainGenerator
{
    private const int S = WorldConstants.ChunkSize;
    private const int Sea = WorldConstants.SeaLevel;
    private const int TreeMargin = Trees.MaxReach; // so weit reichen Kronen höchstens vom Stamm
    private const int CaveStep = 4;

    private readonly PerlinNoise _continent;
    private readonly PerlinNoise _hills;
    private readonly PerlinNoise _detail;
    private readonly PerlinNoise _cave1;
    private readonly PerlinNoise _cave2;
    private readonly PerlinNoise _forest;
    private readonly PerlinNoise _moisture;
    private readonly PerlinNoise _richPatch;
    private readonly PerlinNoise _richRegion;
    private readonly PerlinNoise _strata;
    private readonly PerlinNoise _province;
    private readonly PerlinNoise _swamp;
    private readonly PerlinNoise _relief; // Grafik-Plan, Teil 16: Hügelland, Bergrücken und Stufen

    public TerrainGenerator(long seed)
    {
        Seed = seed;
        _structures = new StructureGrid(this, StructureRegistry.All, new StructureSites(this));
        _continent = new PerlinNoise(seed + 1);
        (_continentX, _continentZ) = PlaceContinents();
        _hills = new PerlinNoise(seed + 2);
        _detail = new PerlinNoise(seed + 3);
        _cave1 = new PerlinNoise(seed + 4);
        _cave2 = new PerlinNoise(seed + 5);
        _forest = new PerlinNoise(seed + 6);
        _moisture = new PerlinNoise(seed + 7);
        _richPatch = new PerlinNoise(seed + 8);
        _richRegion = new PerlinNoise(seed + 9);
        _strata = new PerlinNoise(seed + 10);
        _province = new PerlinNoise(seed + 12);
        _swamp = new PerlinNoise(seed + 13);
        _relief = new PerlinNoise(seed + 14);
        _form = new SlopeNoise(seed + 15);
    }

    public long Seed { get; }

    private static int FloorDiv(int a, int b) => a >= 0 ? a / b : (a - b + 1) / b;

    private static double SmoothStep(double a, double b, double v)
    {
        double t = System.Math.Clamp((v - a) / (b - a), 0, 1);
        return t * t * (3 - 2 * t);
    }

    // ---------------- Chunk erzeugen ----------------

    /// <summary>Bauwerke der Welt (Ruinen, Lager, Türme …); für Tests lassen sich eigene Listen setzen.</summary>
    public StructureGrid Structures => _structures;

    public IReadOnlyList<StructureDef> StructureDefs
    {
        get => _structures.Defs;
        init => _structures = new StructureGrid(this, value);
    }

    /// <summary>Nur große Orte dieser Arten und keine einzelnen Bauwerke (für Tests).</summary>
    internal IReadOnlyList<SiteKind> SitesOnly
    {
        init => _structures = new StructureGrid(this, [], new StructureSites(this) { Only = value });
    }

    private StructureGrid _structures = null!;

    /// <summary>Das Gelände eines Chunks mit Bäumen und dann den Bauwerken, die ihn berühren.</summary>
    public Chunk Generate(ChunkPos pos)
    {
        if (!InWorld(pos.Origin.X, pos.Origin.Z)) return new Chunk(pos); // hinter dem Weltrand ist nichts
        var chunk = GenerateTerrain(pos);
        if (pos.Y < 0 || pos.Y >= WorldConstants.ChunkColumnHeight) return chunk;
        var o = pos.Origin;
        bool placed = false;
        foreach (var plan in _structures.PlansIn(o.X, o.Z, o.X + S - 1, o.Z + S - 1))
        {
            if (plan.MaxY + StructurePlan.ClearAbove < o.Y || plan.MinY >= o.Y + S) continue; // auch die Luft, die Pad über dem Bauwerk von Baumkronen räumt
            plan.Apply(chunk);
            if (!Distant) plan.DressWalls(chunk); // Moos, Rost und Kritzeleien an den Mauern (RuinWalls)
            placed = true;
        }
        placed |= ApplyTradeCamps(chunk); // Händlerlager (Content/Trade)
        placed |= ApplyOrchards(chunk); // wilde Obstbäume (Content/Orchard)
        placed |= ApplyForage(chunk); // Termitenhügel, morsche Stämme, Bambusschösslinge (Content/Forage)
        placed |= ApplyExplore(chunk); // verschüttete Anlagen, Gewölbe und Krüge in Höhlen (Content/Explore)
        placed |= ApplyPantryPlants(chunk); // Kaffee, Zuckerrohr, Kakao (Content/Pantry)
        placed |= ApplyRelics(chunk); // Fossilien (TerrainGenerator.Relics.cs); Wracks und Tempel kommen mit den Bauwerken
        PaintCaves(chunk); // Höhlenmalerei (TerrainGenerator.CaveArt.cs)
        if (placed) chunk.Compact();
        return chunk;
    }

    private Chunk GenerateTerrain(ChunkPos pos)
    {
        var chunk = new Chunk(pos);
        if (pos.Y < 0 || pos.Y >= WorldConstants.ChunkColumnHeight) return chunk;

        var origin = pos.Origin;
        int x0 = origin.X, y0 = origin.Y, z0 = origin.Z;
        var ground = new GroundPatch(this, pos);

        // Ganz über Gelände, Meer und Baumkronen: nur Luft. (Vorher zählten nur zehn Blöcke über dem Boden: hohe Bäume endeten an der
        // Chunk-Grenze glatt abgeschnitten.)
        if (y0 > ground.Highest + Trees.MaxHeight) return chunk;

        var caves = y0 <= ground.Highest && y0 + S > 6 ? CavesIn(pos, ground) : null;

        var all = DepositsIn(x0, z0, x0 + S - 1, z0 + S - 1);
        IReadOnlyList<Deposit> deposits = all.Count > 0 && IsLate(all[^1].Kind) ? [.. all.TakeWhile(d => !IsLate(d.Kind))] : all; // Blei und Pyrit kommen erst am Ende
        var inRange = new List<Deposit>(deposits.Count);
        foreach (var d in deposits)
            if (d.Y + d.RadiusV >= y0 && d.Y - d.RadiusV < y0 + S && d.Kind != DepositKind.Chromite) inRange.Add(d);
        var column = new List<OreSlice>(inRange.Count);
        RockColumns? rocks = null;
        bool streams = RiverTileAt(pos.X, pos.Z).High;
        // Riffe, Klippen und Schlote im Meer; nur in Chunks, in denen Meeresgrund und Wasser zusammen vorkommen
        bool seaBed = WaterBeds && y0 <= Sea && y0 + S - 1 > ground.Lowest && ground.Lowest <= Sea - RockShallowest;
        var vents = seaBed ? VentsNear(x0, z0) : null;
        var crags = seaBed ? SeaRocks.In(this, x0, z0, ground, vents) : null;

        for (int lz = 0; lz < S; lz++)
        for (int lx = 0; lx < S; lx++)
        {
            int x = x0 + lx, z = z0 + lz;
            var g = ground[lx, lz];
            int h = g.Height, water = g.Water;
            bool nearTop = y0 + S - 1 >= h - MaxDeep; // Oberfläche (Boden, Ton) liegt in diesem Chunk
            // am See und am Bach keine Höhlen, sonst stünde das Wasser an Luft
            int caveTop = CaveTopAt(x, z, water);
            int spill = streams && g.Flooded ? SpillOver(ground, lx, lz) : 0; // eine Stufe im Bach: so hoch steht das Wasser gleich daneben
            var (kind, top, under, deep) = nearTop ? SurfaceOf(x, z, g, ground.Drop(lx, lz)) : new Surface(SurfaceKind.Land, BlockIds.Stone, BlockIds.Stone, 3);
            // Blauer Ton: in Flecken an der Wasserlinie und im flachen Wasser (Vintage Story: 0,9 bis 1,0 der Meereshöhe), unter der
            // obersten Schicht (unter Wasser auch ganz oben). Die Wasserlinie (Meereshöhe + 1) zählt mit, sonst gäbe es an vielen Ufern keinen.
            bool clay = nearTop && kind != SurfaceKind.River && h >= Sea - 6 && h <= Sea + 1 && ClayAt(x, z);
            bool redClay = nearTop && IsRedClay(x, z, g, kind, top);
            ushort still = g.Flooded && y0 <= water && y0 + S > h ? StandingWater(x, z, water) : BlockIds.Water;
            var bed = nearTop && g.Flooded && y0 <= water && y0 + S > h + 1 ? WaterBedAt(x, z, g, still, top) : default; // was am Grund wächst
            ulong rock = 0, beside = 0, around = 0;
            var cragKind = SeaRock.None;
            BedGrowth crown = default;
            if (water == Sea && g.Flooded && still == BlockIds.Water && (vents is not null || crags is not null))
            {
                if (VentWarmth(vents, x, z) is > 0 and var warmth && h <= Sea - VentShallowest + 2)
                {
                    double near = Hashing.Unit(Seed + 9573, x, 0, z);
                    if (near < warmth * 1.4) top = BlockIds.VentStone;
                    if (near < warmth * 0.7) bed = new(BlockIds.TubeWorms);
                }
                if (crags is not null && (cragKind = crags.KindNear(lx, lz)) != SeaRock.None)
                {
                    rock = crags.Rock(lx, lz);
                    beside = crags.SolidBeside(lx, lz);
                    around = crags.SolidAround(lx, lz);
                    if (rock != 0) crown = CrownAt(x, z, rock, cragKind, vents);
                }
            }
            bool rocky = false; // Gestein und Erz der Säule werden erst gerechnet, wenn ein Block Fels ist

            for (int ly = 0; ly < S; ly++)
            {
                int y = y0 + ly;
                ushort id;
                if (y == 0) id = BlockIds.Bedrock;
                else if (y <= 3 && Hashing.Unit(Seed, x, y, z) < 0.6 - y * 0.15) id = BlockIds.Bedrock;
                else if (y <= h)
                {
                    int depth = h - y;
                    id = depth == 0 ? top : depth <= deep ? under : BlockIds.Stone;
                    if (clay && depth <= 2 && (depth > 0 || h < Sea)) id = BlockIds.Clay;
                    if (redClay && depth <= 2) id = BlockIds.RedClay;
                    if (caves is not null && y > 5 && y <= caveTop && CaveAt(caves, lx, ly, lz) is { } hollow) id = hollow;
                    if (id == BlockIds.Stone)
                    {
                        if (!rocky)
                        {
                            rocky = true;
                            rocks ??= new RockColumns(this, x0, z0, x0 + S - 1, z0 + S - 1);
                            rocks.Enter(x, z, h);
                            OreIn(x, z, rocks, inRange, column);
                        }
                        id = RockAt(x, y, z, rocks!, column);
                        // Vintage-Treue 2: Feuersteinadern gleich unter der Erde im Schichtgestein
                        if (depth <= FlintDepth && Rocks.HoldsFlint(id) && FlintVeinAt(x, z, depth))
                            id = BlockIds.FlintVein;
                    }
                }
                else if (y <= water)
                {
                    id = y == water && Frozen(x, z, h, water) ? IceAt(x, z)
                        : (cragKind == SeaRock.None ? bed.At(y - h) : CragCell(x, y, z, h, rock, crags!.Solid(lx, lz), beside, around, cragKind, bed, crown)) is > 0 and var grown ? grown : still;
                    if (id == BlockIds.Stone) // Klippen im Meer: aus dem Gestein darunter
                    {
                        rocks ??= new RockColumns(this, x0, z0, x0 + S - 1, z0 + S - 1);
                        rocks.Enter(x, z, h);
                        id = rocks.At(h, out _);
                    }
                }
                else if (y <= spill) id = BlockIds.WaterFlow1;
                else if (y == h + 1)
                {
                    id = IsCaveMouth(x, z) ? BlockIds.Air : SurfaceItem(x, z, h, top, deposits, ref rocks);
                    if (id == BlockIds.Air && !g.Flooded && !IsCaveMouth(x, z)) id = ShoreEdge(x, z, h, top);
                }
                else if (y == water + 1 && g.Flooded) id = OnWater(x, z, h, water);
                else if (y <= h + TallestCactus && !g.Flooded)
                    id = CactusPart(x, z, h, top, y - h - 1) is var part && part != BlockIds.Air ? part : FloraColumn(x, z, h, top, y - h - 1); // Saguaro, Baumfarn
                else id = BlockIds.Air;

                if (id != BlockIds.Air) chunk.Set(lx, ly, lz, id);
            }
        }

        if (caves is not null) DressCaves(chunk, x0, y0, z0, ground, caves, ref rocks);
        if (caves is not null) PlaceSaltpeter(chunk, x0, y0, z0, ground, caves);
        PlaceTrees(chunk, x0, y0, z0, ground);
        PlaceDeadTrees(chunk, x0, y0, z0, ground);
        PlaceDetails(chunk, x0, y0, z0, ground, ref rocks);
        PlaceFloraVines(chunk, x0, y0, z0, ground); // Paket Flora: wilde Ranken an Stämmen und Laub
        PlaceQuartz(chunk, x0, y0, z0); // Moderne: Quarzgänge, nur an Stelle von Gestein
        PlaceSalt(chunk, x0, y0, z0, ground); // Vorrat: Steinsalz, ebenso, in trockenen Gegenden auch an Stelle des Bodens
        PlaceChromite(chunk, x0, y0, z0, deposits); // danach und nur an Stelle seines Gesteins, damit alles andere bleibt, wie es war
        SettleHints(chunk, ground, deposits, ref rocks); // Brocken im Gras: nur über Erz, das wirklich steht
        // Blei, Pyrit und Schwefel zuletzt: Sie nehmen nur Gestein und freies Gras, alles andere bleibt auch hier, wie es war
        if (all.Count > deposits.Count) PlaceLate(chunk, x0, y0, z0, all);
        if (caves is not null) PlaceSulfur(chunk, x0, y0, z0, ground, caves);
        if (all.Count > deposits.Count) LateHints(chunk, ground, all, ref rocks);
        PlaceDeep(chunk, x0, y0, z0, ground, ref rocks); // die kleinen Lager der Tiefe: nur unter allem, was man von oben finden kann
        PlaceExtras(chunk, x0, y0, z0, ground, ref rocks); // zusätzliche Fundstellen: nur an Stelle von Gestein
        PlaceExtraSeams(chunk, x0, y0, z0); // zusätzliche Quarzgänge, ebenso
        PlacePeat(chunk, x0, y0, z0, ground); // Torf: nur an Stelle von Gras und Erde
        PlaceMushrooms(chunk, x0, y0, z0, ground); // Pilze zuallerletzt: nur in Luft und an Stelle von Gras
        EnrichHints(chunk, ground, deposits, ref rocks); // mehr lose Kupferbrocken: nur dazu, in Luft und an Stelle von hohem Gras
        ExtraHints(chunk, ground, all, ref rocks); // Brocken über den zusätzlichen Nestern, ebenso
        PlaceRich(chunk, x0, y0, z0, ground, ref rocks); // ganz zum Schluss wachsen die Lager: nur an Stelle von Gestein
        PlaceOres(chunk, x0, y0, z0, ground); // Paket Ores: neue Gesteine, Erze und Meteorkrater (Content/Ores)
        PlaceChemistry(chunk, x0, y0, z0, ground); // Paket Chemistry: Borax und Alaun, nur an Stelle von Schichtgestein, lose Brocken in Luft und hohem Gras
        PlaceGeothermal(chunk, x0, y0, z0, ground); // Paket Modes: heiße Quellen und Lava, nur in Welten mit Erdwärme
        PlaceStoneBeds(chunk, x0, y0, z0, ground); // Bauen und Deko: Linsen aus Travertin, Tuff, Schieferton und Schlackegestein, nur an Stelle ihrer Wirte
        PlaceNature(chunk, x0, y0, z0, ground); // Gruppe Natur: hängende Flechten in Luft, Rinnsale an Hang und Fels
        PlaceCreepers(chunk, x0, y0, z0, ground); // Ranken unter Felskanten, nur in Luft (TerrainGenerator.Crags.cs)
        PlaceForestFloor(chunk, x0, y0, z0, ground); // Gruppe Wiese: Laub und Nadeln, nur an Stelle von Gras
        PlaceOverhangs(chunk, x0, y0, z0); // Felsbögen, Felsdächer und vorspringende Wände: darunter wächst nichts
        SortSands(chunk, x0, y0, z0, ground); // Sand und Kies nach dem Gestein: ganz zuletzt, alles davor rechnet mit den gewöhnlichen
        chunk.Compact();
        return chunk;
    }

    /// <summary>So tief unter der Oberfläche gibt es noch Feuersteinadern.</summary>
    private const int FlintDepth = 5;

    /// <summary>Was für ein Boden eine Säule trägt; <see cref="Land"/> ist Gras oder der Boden der Klimazone.</summary>
    private enum SurfaceKind : byte { Land, Bare, River, Swamp, Beach, Underwater }

    /// <summary>
    /// Boden einer Säule: oberster Block, der Block darunter und wie viele Blöcke tief (unter dem obersten) er reicht, bevor das Gestein beginnt.
    /// </summary>
    private readonly record struct Surface(SurfaceKind Kind, ushort Top, ushort Under, int Deep);

    /// <summary>
    /// Boden einer Säule, noch ohne Ton. <paramref name="drop"/> ist der größte Höhenunterschied zu tieferen Nachbarn.
    /// Hängt nur von der Stelle ab: Formen über mehrere Säulen fragen hier (<see cref="TopAt"/>), statt in fremde Chunks zu schauen. Ohne
    /// <paramref name="firn"/> kommt der Boden heraus, den der Sommer freigibt.
    /// </summary>
    private Surface SurfaceOf(int x, int z, in Ground g, int drop, bool firn = true, bool marks = true)
    {
        int h = g.Height;
        bool lake = g.Water > Sea && LakeAt(x, z) is not null; // See im Land samt Ufer
        var kind = g.Flooded && !lake && IsRiver(x, z) ? SurfaceKind.River
            : IsSwamp(x, z, h) ? SurfaceKind.Swamp
            : h < Sea - 3 ? SurfaceKind.Underwater
            : h <= Sea + 1 ? SurfaceKind.Beach // Teil 16: Strand nur bis eins über dem Meer (vorher zwei)
            : IsBareRock(x, z, h, drop) ? SurfaceKind.Bare // Teil 16: an Felswänden, steilen Hängen und Gipfeln liegt der Fels offen
            : SurfaceKind.Land;
        int deep = 3;
        ushort top, under;
        switch (kind)
        {
            case SurfaceKind.River:
                top = under = SandBankAt(x, z, g.Water) ? BlockIds.Sand : BlockIds.Gravel;
                break;
            case SurfaceKind.Underwater: top = under = SeaBedAt(x, z, h); break;
            case SurfaceKind.Beach: top = under = BlockIds.Sand; break;
            case SurfaceKind.Bare: top = under = BlockIds.Stone; break;
            default:
                int soil = SoilTier(x, z, h);
                under = Soil.Dirt(soil);
                top = h >= Sea ? Soil.Grass(soil) : under;
                if (drop >= BareDrop) deep = RimSoil; // Gras bis an die Felskante: nur eine dünne Lage Erde
                break;
        }
        if (lake) LakeGround(x, z, h, g.Water, ref top, ref under);
        else if (g.Flooded && g.Water > Sea && kind != SurfaceKind.River) SinkBed(x, z, ref top, ref under);
        else if (kind is SurfaceKind.Land or SurfaceKind.Bare or SurfaceKind.Beach)
            ClimateGround(x, z, h, drop, kind == SurfaceKind.Bare, kind == SurfaceKind.Beach, ref top, ref under, ref deep, firn);
        if (marks && kind == SurfaceKind.Land && !lake) MarkGround(x, z, h, drop, ref top, ref under, ref deep, firn); // Rutsch, Rinne, Geröllfeld, Mulde
        return new Surface(kind, top, under, deep);
    }

    /// <summary>
    /// Vintage-Treue 8, Teil 5: roter Ton in Flecken im Land statt der Erde, drei Blöcke dick bis an die Oberfläche, wie in Vintage Story nur mit
    /// Regen ab 0,27 und ab −10 °C.
    /// </summary>
    private bool IsRedClay(int x, int z, in Ground g, SurfaceKind kind, ushort top) =>
        kind == SurfaceKind.Land && g.Height > Sea + 1 && !g.Flooded && Soil.IsGrass(top) && RedClayAt(x, z)
        && Rain(x, z, g.Height) / 255 >= RedClayMinRain && (MeanTemperature is not { } t || t(x, z) >= RedClayMinTemperature);

    /// <summary>Oberster Block einer Säule, wie die Erzeugung ihn setzt (ohne Ton und Torf).</summary>
    public ushort TopAt(int x, int z)
    {
        var g = GroundAt(x, z);
        return SurfaceOf(x, z, g, DropAt(x, z, g.Height)).Top;
    }

    /// <summary>So tief reicht der Boden einer Klimazone höchstens unter die Oberfläche (Sand unter Dünen).</summary>
    private const int MaxDeep = 12;

    /// <summary>
    /// Jahresmittel der Temperatur an einer Stelle (vom Server aus dem Klima gesetzt). Ohne Klima wachsen nur Eichen (wie vor Teil 4).
    /// </summary>
    public Func<int, int, double>? MeanTemperature { get; init; }

    /// <summary>Regen, Wald und Lagerstätten nach den Welteinstellungen.</summary>
    public WorldGenOptions Options
    {
        get => _options;
        init
        {
            _options = value;
            if (value.LandShift != 0 || value.ContinentScale != 1) (_continentX, _continentZ) = PlaceContinents();
        }
    }

    private readonly WorldGenOptions _options = new();

    /// <summary>Liegt die Säule innerhalb der Welt (Welteinstellung „Weltgröße“, um die Mitte)?</summary>
    public bool InWorld(int x, int z) => WorldEdge.Inside(Options.Width, Options.Length, x, z);

    private static void TrySet(Chunk chunk, int x0, int y0, int z0, int x, int y, int z, ushort id, bool onlyAir)
    {
        int lx = x - x0, ly = y - y0, lz = z - z0;
        if ((uint)lx >= S || (uint)ly >= S || (uint)lz >= S) return;
        if (onlyAir && chunk.Get(lx, ly, lz) != BlockIds.Air) return;
        chunk.Set(lx, ly, lz, id);
    }
}

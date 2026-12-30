using System.Collections.Concurrent;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>Größere Formen auf dem Boden, die aus mehreren Blöcken bestehen oder in Gruppen stehen.</summary>
public enum DetailKind : byte
{
    Boulder,   // Findling oder ein Brocken daneben
    FallenLog, // umgestürzter Stamm, manchmal mit Wurzelteller oder Stumpf
    DriftLog,  // angeschwemmter Stamm am Strand
    Molehills, // eine Gruppe Maulwurfshügel
    Whale,     // Gerippe eines gestrandeten Wals
    Shipwreck, // Bootswrack am Strand
    Flotsam,   // ein einzelnes Stück Strandgut
}

/// <summary>Ein Block einer Form; Luft räumt die Stelle (Grube unter einem Wurzelteller).</summary>
public readonly record struct DetailBlock(int X, int Y, int Z, ushort Id);

/// <summary>Eine fertig gerechnete Form um den Ursprung (X, Z).</summary>
public sealed record DetailForm(DetailKind Kind, int X, int Z, DetailBlock[] Blocks)
{
    private readonly (int X0, int Y0, int Z0, int X1, int Y1, int Z1) _box = (Blocks.Min(b => b.X), Blocks.Min(b => b.Y), Blocks.Min(b => b.Z),
        Blocks.Max(b => b.X), Blocks.Max(b => b.Y), Blocks.Max(b => b.Z));

    public bool Overlaps(int x0, int y0, int z0, int x1, int y1, int z1) =>
        _box.X0 <= x1 && _box.X1 >= x0 && _box.Y0 <= y1 && _box.Y1 >= y0 && _box.Z0 <= z1 && _box.Z1 >= z0;

    /// <summary>Liegt ein Block der Form in dieser Säule?</summary>
    public bool Covers(int x, int z)
    {
        if (x < _box.X0 || x > _box.X1 || z < _box.Z0 || z > _box.Z1) return false;
        foreach (var b in Blocks)
            if (b.X == x && b.Z == z) return true;
        return false;
    }
}

/// <summary>
/// Kleine Formen auf dem Boden, die der Landschaft Maßstab und Merkpunkte geben: Findlinge, umgestürzte Stämme, Stümpfe, Geröll unter
/// Felswänden, Strandgut. Größere Formen rechnet <see cref="DetailCell"/> je Rasterfeld einmal ganz aus, alles Kleine würfelt hier je Säule.
/// </summary>
public sealed partial class TerrainGenerator
{
    // ---------------- Größere Formen ----------------

    /// <summary>Kantenlänge eines Rasterfelds der größeren Formen; jede Form bleibt mit allen Blöcken in ihrem Feld.</summary>
    public const int DetailCellSize = 48;

    /// <summary>So viele Felder merkt sich der Speicher, dann fängt er neu an (ein Feld kostet etwa eine Millisekunde).</summary>
    private const int DetailCells = 4096;

    /// <summary>So weit um den Startpunkt bleiben Felsbrocken und Äste, wie sie vor den Auswegen aus Gruben waren: dort läuft der Probelauf des Spiels.</summary>
    private const int StartKept = 80;

    /// <summary>Um den Startpunkt bleibt so viel frei.</summary>
    public const int StartClear = 12;

    private readonly ConcurrentDictionary<(int, int), DetailForm[]> _details = new();

    /// <summary>Alle größeren Formen, deren Rasterfeld das Rechteck berührt.</summary>
    public IEnumerable<DetailForm> DetailsIn(int x0, int z0, int x1, int z1)
    {
        for (int cz = FloorDiv(z0, DetailCellSize); cz <= FloorDiv(z1, DetailCellSize); cz++)
        for (int cx = FloorDiv(x0, DetailCellSize); cx <= FloorDiv(x1, DetailCellSize); cx++)
        {
            if (!_details.TryGetValue((cx, cz), out var forms))
            {
                forms = new DetailCell(this, cx, cz).Build();
                if (_details.Count >= DetailCells) _details.Clear();
                _details[(cx, cz)] = forms;
            }
            foreach (var form in forms) yield return form;
        }
    }

    /// <summary>Setzt alles, was diesen Chunk berührt. Was über seinen Rand ragt, rechnet jeder Nachbar-Chunk gleich.</summary>
    private void PlaceDetails(Chunk chunk, int x0, int y0, int z0, in GroundPatch ground, ref RockColumns? rocks)
    {
        if (ground.Lowest - DetailDepth >= y0 + S || ground.Highest + DetailHeight < y0) return;
        var forms = new List<DetailForm>();
        foreach (var form in DetailsIn(x0, z0, x0 + S - 1, z0 + S - 1))
            if (form.Overlaps(x0, y0 - 1, z0, x0 + S - 1, y0 + S, z0 + S - 1)) forms.Add(form); // einen Block mehr: Gruben am Rand für Covered

        PlaceScree(chunk, x0, y0, z0, ground, forms, ref rocks);
        foreach (var form in forms)
        foreach (var b in form.Blocks)
        {
            int lx = b.X - x0, ly = b.Y - y0, lz = b.Z - z0;
            if ((uint)lx >= S || (uint)lz >= S) continue;
            // was hier auf dem Wasser wuchs, stünde sonst oben auf dem Stein
            if ((uint)(ly + 1) < S && chunk.Get(lx, ly + 1, lz) is var afloat && (afloat is >= BlockIds.Cattail and <= BlockIds.Pondweed || Waterlife.IsAfloat(afloat))) chunk.Set(lx, ly + 1, lz, BlockIds.Air);
            if ((uint)ly >= S) continue;
            ushort old = chunk.Get(lx, ly, lz);
            // über dem Boden weicht nur, was nicht fest ist, und Laub; Äste und Bienenstöcke eines Baums bleiben
            if (b.Y > ground.Height(lx, lz) && BlockRegistry.IsSolid(old) && !Trees.IsLeaves(old)) continue;
            chunk.Set(lx, ly, lz, b.Id);
        }
        PlaceLoose(chunk, x0, y0, z0, ground, forms);
    }

    /// <summary>So weit reicht eine Form höchstens unter und über den Boden ihrer Umgebung.</summary>
    private const int DetailDepth = 3, DetailHeight = 10;

    private static bool Covered(List<DetailForm> forms, int x, int z)
    {
        foreach (var form in forms)
            if (form.Covers(x, z)) return true;
        return false;
    }

    // ---------------- Boden ----------------

    /// <summary>Gestein unter dem Boden dieser Säule.</summary>
    private ushort RockUnder(int x, int z, int h)
    {
        var rocks = new RockColumns(this, x, z, x, z);
        rocks.Enter(x, z, h);
        return rocks.At(h - UnderSoil, out _);
    }

    /// <summary>
    /// Wächst auf Holz und Stein hier Moos? Nur über Gras, wo es feucht genug ist: in Steppe, Wüste und großer Kälte bleibt alles kahl
    /// (Grenzen vorläufig von Claude).
    /// </summary>
    private bool MossFits(int x, int z, int h, ushort top) =>
        Soil.IsGrass(top) && Rain(x, z, h) >= MossRain && !IsSteppe(x, z) && (MeanTemperature?.Invoke(x, z) ?? 10) is > -4 and < 32;

    public const double MossRain = 105;

    /// <summary>Steht in dieser Säule ein Stamm (auch der Nachbar im 2 × 2 dicken Mammutbaum) oder ein Säulenkaktus?</summary>
    private bool TrunkAt(int x, int z)
    {
        for (int dz = -1; dz <= 0; dz++)
        for (int dx = -1; dx <= 0; dx++)
            if (HasTree(x + dx, z + dz, SurfaceHeight(x + dx, z + dz))) return true;
        return Hashing.Unit(Seed, x, 166, z) < ColumnCacti * 2 && CactusPart(x, z, SurfaceHeight(x, z), BlockIds.Sand, 0) != BlockIds.Air;
    }

    // ---------------- Geröll unter Felswänden ----------------

    /// <summary>Ab dieser Wandhöhe liegt Geröll am Fuß, höchstens so viele Säulen weit; je höher die Wand, desto weiter (vorläufig von Claude).</summary>
    public const int ScreeWall = 4, ScreeReach = 4;

    /// <summary>Anteile dicht an der Wand: Kies statt Gras, Felsbrocken, Geröll, lose Steine (vorläufig von Claude).</summary>
    public const double ScreeGravel = 0.6, ScreeBoulders = 0.14, ScreeRubble = 0.55, ScreeStones = 0.1;

    /// <summary>
    /// Geröllhalden: was eine Wand abwirft, liegt an ihrem Fuß, dicht am Fels am meisten. Nicht unter jeder Wand, sondern streckenweise,
    /// sonst läge an jedem Sims im Gebirge derselbe Saum.
    /// </summary>
    private void PlaceScree(Chunk chunk, int x0, int y0, int z0, in GroundPatch ground, List<DetailForm> forms, ref RockColumns? rocks)
    {
        float[]? strength = null;
        for (int lz = -ScreeReach; lz < S + ScreeReach; lz++)
        for (int lx = -ScreeReach; lx < S + ScreeReach; lx++)
        {
            int h = ground.Height(lx, lz);
            if (h <= Sea + ScreeWall) continue;
            int drop = ground.Drop(lx, lz);
            if (drop < ScreeWall) continue;
            double loose = SmoothStep(0, 0.3, _detail.Noise((x0 + lx) / 31.0, 21.7, (z0 + lz) / 31.0) + 0.05);
            if (loose <= 0) continue;
            int reach = System.Math.Min(ScreeReach, 1 + drop / 3);
            for (int dz = System.Math.Max(-reach, -lz); dz <= System.Math.Min(reach, S - 1 - lz); dz++)
            for (int dx = System.Math.Max(-reach, -lx); dx <= System.Math.Min(reach, S - 1 - lx); dx++)
            {
                if (ground.Height(lx + dx, lz + dz) > h - ScreeWall + 1) continue;
                float here = (float)(loose * (1 - System.Math.Sqrt(dx * dx + dz * dz) / (reach + 0.7)));
                if (here <= 0) continue;
                strength ??= new float[S * S];
                ref float most = ref strength[(lz + dz) * S + lx + dx];
                most = System.Math.Max(most, here);
            }
        }
        if (strength is null) return;

        for (int lz = 0; lz < S; lz++)
        for (int lx = 0; lx < S; lx++)
        {
            float s = strength[lz * S + lx];
            int x = x0 + lx, z = z0 + lz, h = ground.Height(lx, lz);
            if (s <= 0 || h + 1 < y0 || h >= y0 + S || ground[lx, lz].Flooded || IsCaveMouth(x, z) || TrunkAt(x, z) || Covered(forms, x, z)) continue;
            ushort top = TopAt(x, z);
            // Felsbrocken nicht auf schmalen Simsen und in Rinnen: dort verstellten sie den einzigen Weg
            // Kies nur, wo er in der Fläche liegt: an einer Stufe stünde er als Würfel aus Pflastersteinen da
            bool gravel = Soil.IsGrass(top) && ground.Drop(lx, lz) <= 0 && Hashing.Unit(Seed + 9111, x, 0, z) < s * ScreeGravel;
            double r = Hashing.Unit(Seed + 9111, x, 1, z) / s;
            ushort item = BlockIds.Air;
            if (r < ScreeBoulders + ScreeRubble + ScreeStones)
            {
                var columns = ColumnsOf(ref rocks, x, z);
                columns.Enter(x, z, h);
                ushort rock = columns.At(h - UnderSoil, out _);
                item = r < ScreeBoulders && !NearStart(x, z, StartClear) && (ground.LevelSides(lx, lz) >= 3 || NearStart(x, z, StartKept)) ? BlockIds.ErraticOf(rock, false)
                    : r < ScreeBoulders + ScreeRubble ? BlockIds.RubbleOf(rock) : Rocks.LooseOf(rock);
            }
            if (gravel) TrySet(chunk, x0, y0, z0, x, h, z, BlockIds.Gravel, onlyAir: false);
            // auf Kies wächst nichts: auch wo kein Stein liegt, verschwindet dort der Bewuchs
            if (gravel || item != BlockIds.Air) SetLoose(chunk, lx, h + 1 - y0, lz, item, clear: gravel);
        }
    }

    /// <summary>
    /// Legt etwas auf den Boden: in die Luft oder an die Stelle von Gras und anderem, das ohnehin weicht. Mit <paramref name="clear"/> weicht
    /// jeder Bewuchs.
    /// </summary>
    private static void SetLoose(Chunk chunk, int lx, int ly, int lz, ushort id, bool clear = false)
    {
        if ((uint)ly >= S) return;
        ushort old = chunk.Get(lx, ly, lz);
        var def = BlockRegistry.Get(old);
        if (old == BlockIds.Air || !BlockRegistry.IsLiquid(old) && (def.Replaceable || clear && def.NeedsSupport)) chunk.Set(lx, ly, lz, id);
    }

    // ---------------- Einzelnes je Säule ----------------

    /// <summary>
    /// Anteile je Säule. Im Wald: Stümpfe (etwa alle 30 Blöcke einer), Reisighaufen, abgebrochene Äste. Am Strand: Muscheln, Treibholz
    /// und Kiesel, diese nur streckenweise (alles vorläufig von Claude).
    /// </summary>
    public const double StumpShare = 0.0013, BrushShare = 0.0013, BranchShare = 0.005, ShellShare = 0.006, DriftShare = 0.003, PebbleShare = 0.07;

    /// <summary>Anteil der morschen unter den einzelnen Stümpfen.</summary>
    public const double RottenStumps = 0.5;

    /// <summary>Ab diesem Waldrauschen liegen Holz und Äste (Bäume stehen dicht ab 0,15).</summary>
    public const double WoodForest = 0.08;

    private void PlaceLoose(Chunk chunk, int x0, int y0, int z0, in GroundPatch ground, List<DetailForm> forms)
    {
        const double most = ShellShare + DriftShare + PebbleShare;
        for (int lz = 0; lz < S; lz++)
        for (int lx = 0; lx < S; lx++)
        {
            var g = ground[lx, lz];
            int h = g.Height, ly = h + 1 - y0;
            if ((uint)ly >= S || g.Flooded) continue;
            int x = x0 + lx, z = z0 + lz;
            double r = Hashing.Unit(Seed + 9101, x, 0, z);
            if (r >= most) continue;
            bool shore = h <= g.Water + 1;
            if (!shore && r >= StumpShare + BrushShare + BranchShare) continue;
            ushort top = ly > 0 ? chunk.Get(lx, ly - 1, lz) : TopAt(x, z);
            ushort id = top == BlockIds.Sand && shore ? BeachItem(x, z, g, r) : Soil.IsGrass(top) ? ForestItem(x, z, h, r) : BlockIds.Air;
            if (id == BlockIds.Air || IsCaveMouth(x, z) || TrunkAt(x, z) || Covered(forms, x, z)) continue;
            if (BlockRegistry.IsSolid(id) && (NearStart(x, z, StartClear) || _structures.PlansIn(x, z, x, z).Count > 0)) continue;
            SetLoose(chunk, lx, ly, lz, id);
        }
    }

    private ushort ForestItem(int x, int z, int h, double r)
    {
        if (r >= StumpShare + BrushShare + BranchShare || ForestNoise(x, z) < WoodForest) return BlockIds.Air;
        int wood = WildWood.Of(TreeKindAt(x, z, h));
        if (wood < 0) return BlockIds.Air; // unter Bambus liegt kein Holz
        if (r < StumpShare) return BlockIds.StumpOf(wood, Hashing.Unit(Seed + 9101, x, 1, z) < RottenStumps);
        return r < StumpShare + BrushShare ? BlockIds.BrushPile : BlockIds.FallenBranch;
    }

    private ushort BeachItem(int x, int z, in Ground g, double r)
    {
        // Muscheln und Treibholz bringt nur das Meer, Kiesel gibt es an jedem Ufer
        if (r < ShellShare) return g.Water == Sea ? BlockIds.Shells : BlockIds.Air;
        if (r < ShellShare + DriftShare) return g.Water == Sea ? BlockIds.Driftwood : BlockIds.Air;
        double patch = SmoothStep(0.05, 0.4, _detail.Noise(x / 13.0, 33.1, z / 13.0));
        return r < ShellShare + DriftShare + PebbleShare * patch ? BlockIds.Pebbles : BlockIds.Air;
    }
}

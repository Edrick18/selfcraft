using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>Wie ein abgestorbener Baum dasteht: ganz, abgebrochen, umgestürzt oder nur noch als Stumpf.</summary>
public enum DeadTreeForm : byte { Standing, Broken, Fallen, Stump }

/// <summary>Ein abgestorbener Baum: Säule und Boden seines Fußes, Holz (<see cref="WildWood"/>) und alle Blöcke, mit Versatz zum Block über dem Boden; Luft räumt die Stelle.</summary>
public sealed record DeadTree(DeadTreeForm Form, int X, int Z, int Ground, int Wood, DeadBark Bark, List<(int Dx, int Dy, int Dz, ushort Id)> Blocks)
{
    /// <summary>Holz seines Stamms, wie es aus der Ferne aussieht (<see cref="DeadWood.FarLog"/>).</summary>
    public ushort FarLog => DeadWood.FarLog(DeadWood.Trunk(Wood, Bark));

    /// <summary>Umriss von oben, null, wo nichts steht, was man aus der Ferne sieht.</summary>
    public TreeOutline? Outline { get; } = Form is DeadTreeForm.Fallen or DeadTreeForm.Stump ? null
        : TreeOutline.Of([.. Blocks.Where(b => DeadWood.Stands(b.Id)).Select(b => (b.Dx, b.Dy, b.Dz, DeadWood.FarLog(b.Id)))], 1);
}

/// <summary>
/// Abgestorbene Bäume (Vorbild: „deadacacia“, „deadkapok“ und die alten Stämme aus Vintage Story; wo sie stehen und wie viele, vorläufig von Claude): im Sumpf viele, dicht
/// unter und knapp über der Baumgrenze, in trockenem Land und im Wald hier und da einer, je Holz der Gegend. Sie weichen lebenden Bäumen, Bauwerken und Felsdächern; kleine
/// Formen am Boden (<see cref="DetailCell"/>) weichen ihnen.
/// </summary>
public sealed partial class TerrainGenerator
{
    /// <summary>Kantenlänge der Felder mit je einem Anwärter; nichts reicht weiter als <see cref="DeadReach"/> von seinem Fuß.</summary>
    public const int DeadCell = 16, DeadReach = 9;

    /// <summary>Anteil der Felder mit einem abgestorbenen Baum: im Sumpf, an der Baumgrenze, in trockenem heißem Land, im Wald, auf offenem Land.</summary>
    public const double DeadInSwamp = 0.3, DeadAtLine = 0.2, DeadInDry = 0.045, DeadInWoods = 0.06, DeadInOpen = 0.006;

    /// <summary>So viele Blöcke unter und über der Baumgrenze stehen sie dichter.</summary>
    public const int DeadBelowLine = 26, DeadAboveLine = 5;

    /// <summary>So weit bleibt ein lebender Stamm mindestens weg.</summary>
    private const int DeadGap = 2;

    private readonly RecentCells<(int, int), DeadTree?> _deadTrees = new(16384);

    /// <summary>Alle abgestorbenen Bäume, deren Fuß im Rechteck steht.</summary>
    public IEnumerable<DeadTree> DeadTreesIn(int x0, int z0, int x1, int z1)
    {
        for (int cz = FloorDiv(z0, DeadCell); cz <= FloorDiv(z1, DeadCell); cz++)
        for (int cx = FloorDiv(x0, DeadCell); cx <= FloorDiv(x1, DeadCell); cx++)
            if (DeadTreeOf(cx, cz) is { } tree && tree.X >= x0 && tree.X <= x1 && tree.Z >= z0 && tree.Z <= z1) yield return tree;
    }

    private DeadTree? DeadTreeOf(int cx, int cz) => _deadTrees.TryGet((cx, cz), out var known) ? known : _deadTrees.Keep((cx, cz), GrowDead(cx, cz));

    /// <summary>Steht oder liegt in dieser Säule totes Holz eines solchen Baums?</summary>
    public bool DeadWoodAt(int x, int z)
    {
        foreach (var tree in DeadTreesIn(x - DeadReach, z - DeadReach, x + DeadReach, z + DeadReach))
            foreach (var b in tree.Blocks)
                if (tree.X + b.Dx == x && tree.Z + b.Dz == z) return true;
        return false;
    }

    private DeadTree? GrowDead(int cx, int cz)
    {
        double luck = Hashing.Unit(Seed + 9901, cx, 0, cz);
        if (luck >= DeadInSwamp) return null; // mehr sind es nirgends
        int x = cx * DeadCell + (int)(Hashing.Unit(Seed + 9901, cx, 1, cz) * DeadCell), z = cz * DeadCell + (int)(Hashing.Unit(Seed + 9901, cx, 2, cz) * DeadCell);
        var g = GroundAt(x, z);
        if (g.Height < Sea - SwampWade || g.Water > Sea && g.Flooded) return null;
        bool swamp = InSwamp(x, z, g.Height);
        if (!swamp && (g.Flooded || g.Height < Sea + 3)) return null;
        double share = DeadInSwamp, line = double.MaxValue;
        bool high = false, dry = false;
        if (!swamp)
        {
            double wood = Woodland(x, z);
            ClimateTrees(x, z, g.Height, out line);
            high = g.Height > line - DeadBelowLine && g.Height < line + DeadAboveLine;
            var zone = ZoneAt(x, z);
            dry = zone is ClimateZone.Savanna or ClimateZone.Heath;
            if (zone == ClimateZone.Desert || g.Height >= line + DeadAboveLine) return null;
            share = high ? DeadAtLine : dry ? DeadInDry : wood > WoodsFrom ? DeadInWoods : DeadInOpen;
        }
        if (luck >= share || WildWood.Of(TreeKindAt(x, z, g.Height)) is var kind && kind < 0) return null;
        if (!DeadRoom(x, z, 0) || IsBareRock(x, z, g.Height, DropAt(x, z, g.Height)) || !Soil.IsGrass(TopAt(x, z)) && !swamp && !high || InWorld(x, z) == false) return null;

        double U(int n) => Hashing.Unit(Seed + 9902, x, n, z);
        double form = U(0), bark = U(1);
        bool moss = !dry && MossFits(x, z, g.Height, TopAt(x, z));
        var how = high ? (form < 0.62 ? DeadTreeForm.Standing : form < 0.82 ? DeadTreeForm.Broken : form < 0.92 ? DeadTreeForm.Fallen : DeadTreeForm.Stump)
            : swamp ? (form < 0.52 ? DeadTreeForm.Standing : form < 0.78 ? DeadTreeForm.Broken : form < 0.89 ? DeadTreeForm.Fallen : DeadTreeForm.Stump)
            : form < 0.4 ? DeadTreeForm.Standing : form < 0.68 ? DeadTreeForm.Broken : form < 0.84 ? DeadTreeForm.Fallen : DeadTreeForm.Stump;
        var skin = high || dry ? (bark < 0.8 ? DeadBark.Bare : DeadBark.Bark) : bark < (swamp ? 0.4 : 0.34) ? DeadBark.Bare : moss && bark < (swamp ? 0.78 : 0.6) ? DeadBark.Mossy : DeadBark.Bark;
        if (g.Flooded && how is DeadTreeForm.Fallen or DeadTreeForm.Stump) how = DeadTreeForm.Broken;

        int ground = g.Height;
        var blocks = new List<(int, int, int, ushort)>();
        if (how == DeadTreeForm.Fallen && !FallenDead(blocks, x, z, ground, kind, U)) how = DeadTreeForm.Broken;
        switch (how)
        {
            case DeadTreeForm.Standing: StandingDead(blocks, kind, skin, high ? 3 + (int)(4 * U(2)) : swamp ? 6 + (int)(8 * U(2)) : 5 + (int)(7 * U(2)), U); break;
            case DeadTreeForm.Broken: BrokenDead(blocks, x, z, ground, kind, skin, U); break;
            case DeadTreeForm.Stump:
                blocks.Add((0, 0, 0, DeadWood.Stump(kind)));
                blocks.Add((0, 1, 0, BlockIds.Air));
                break;
        }
        return new DeadTree(how, x, z, ground, kind, how is DeadTreeForm.Fallen or DeadTreeForm.Stump ? DeadBark.Bare : skin, blocks);
    }

    /// <summary>Platz für totes Holz: kein lebender Stamm dicht daneben, kein Bauwerk, kein Lager, kein Höhleneingang, kein Felsdach, nicht am Startpunkt.</summary>
    private bool DeadRoom(int x, int z, int gap)
    {
        gap += DeadGap;
        if (TreesIn(x - gap - 1, z - gap - 1, x + gap, z + gap).Any()) return false; // einen mehr nach Westen und Norden: dicke Stämme
        return !IsCaveMouth(x, z) && !NearHotSpring(x, z) && !OverhangNear(x, z, 2) && _structures.PlansNear(x, z, PlotClear + 1).Count == 0
            && TradeCampNear(x, z, PlotClear + 1) is null && !NearStart(x, z, StartClear);
    }

    /// <summary>Ein stehender Stamm mit ein paar Aststummeln; die Äste gehen Block für Block an seine Seite, manche knicken nach oben.</summary>
    private static void StandingDead(List<(int, int, int, ushort)> blocks, int wood, DeadBark bark, int height, Func<int, double> u)
    {
        ushort trunk = DeadWood.Trunk(wood, bark), limb = DeadWood.Limb(wood, bark == DeadBark.Bare);
        for (int y = 0; y < height; y++) blocks.Add((0, y, 0, trunk));
        if (u(3) < 0.55) blocks.Add((0, height, 0, limb)); // oben läuft er dünn aus
        int from = System.Math.Max(1, (int)(height * 0.45)), limbs = height < 4 ? 1 : 2 + (int)(u(4) * System.Math.Min(4, height * 0.4)), dir = (int)(u(5) * 4);
        var taken = new HashSet<(int, int, int)>();
        for (int k = 0; k < limbs; k++)
        {
            int y = height - 1 - k * System.Math.Max(1, (height - from) / limbs) - (u(10 + k) < 0.3 ? 1 : 0);
            if (y < from) break;
            dir = (dir + 1 + (int)(u(20 + k) * 2.4)) & 3; // reihum, nie zweimal dieselbe Seite
            var (dx, dz) = Facings.Dir(dir);
            int length = 1 + (int)(u(30 + k) * (height >= 8 ? 3 : 2)), px = 0, pz = 0;
            for (int n = 0; n < length; n++)
            {
                (px, pz) = (px + dx, pz + dz);
                if (!taken.Add((px, y, pz))) break;
                blocks.Add((px, y, pz, limb));
                if (n == 0 || u(40 + k * 5 + n) >= 0.55) continue;
                if (taken.Add((px, ++y, pz))) blocks.Add((px, y, pz, limb));
            }
            if (length > 1 && u(70 + k) < 0.5 && taken.Add((px, y + 1, pz))) blocks.Add((px, y + 1, pz, limb));
        }
    }

    /// <summary>Ein Stamm, der auf halber Höhe abgebrochen ist. Wo es eben ist, liegt daneben, was von ihm herunterkam.</summary>
    private void BrokenDead(List<(int, int, int, ushort)> blocks, int x, int z, int ground, int wood, DeadBark bark, Func<int, double> u)
    {
        int height = 2 + (int)(u(2) * 4);
        for (int y = 0; y < height; y++) blocks.Add((0, y, 0, DeadWood.Trunk(wood, bark)));
        if (height > 3 && u(3) < 0.5)
        {
            var (lx, lz) = Facings.Dir((int)(u(4) * 4));
            blocks.Add((lx, height - 2, lz, DeadWood.Limb(wood, bark == DeadBark.Bare)));
        }
        int dir = (int)(u(5) * 4), length = 2 + (int)(u(6) * 3);
        for (int k = 0; k < 4; k++)
            if (Lying(blocks, x, z, ground, wood, (dir + k) & 3, 1 + (int)(u(7) * 1.6), length)) return;
    }

    /// <summary>Ein umgestürzter Baum mit Wurzelteller am dicken Ende.</summary>
    private bool FallenDead(List<(int, int, int, ushort)> blocks, int x, int z, int ground, int wood, Func<int, double> u)
    {
        int dir = (int)(u(5) * 4), length = 4 + (int)(u(6) * 4);
        for (int k = 0; k < 4; k++)
        {
            int d = (dir + k) & 3;
            var (dx, dz) = Facings.Dir(d);
            bool even = true;
            for (int side = -1; side <= 1; side++) even &= FlatAt(x + side * dz, z + side * dx, ground);
            if (!even || !Lying(blocks, x, z, ground, wood, d, 1, length)) continue;
            ushort plate = (ushort)(BlockIds.RootPlate + (dz != 0 ? 1 : 0));
            for (int side = -1; side <= 1; side++)
            {
                blocks.Add((side * dz, 0, side * dx, plate));
                if (side == 0 || u(80 + side) < 0.6) blocks.Add((side * dz, 1, side * dx, plate));
            }
            return true;
        }
        return false;
    }

    /// <summary>Legt einen kahlen Stamm auf ebenen Boden, <paramref name="from"/> Säulen vom Fuß in diese Richtung, oder nichts, wenn dort kein Platz ist.</summary>
    private bool Lying(List<(int, int, int, ushort)> blocks, int x, int z, int ground, int wood, int dir, int from, int length)
    {
        var (dx, dz) = Facings.Dir(dir);
        for (int k = from; k < from + length; k++)
            if (!FlatAt(x + dx * k, z + dz * k, ground)) return false;
        for (int k = from; k < from + length; k++)
        {
            blocks.Add((dx * k, 0, dz * k, DeadWood.Fallen(wood, dz != 0)));
            blocks.Add((dx * k, 1, dz * k, BlockIds.Air)); // hohes Gras
        }
        return true;
    }

    private bool FlatAt(int x, int z, int ground)
    {
        var g = GroundAt(x, z);
        return !g.Flooded && g.Height == ground && DeadRoom(x, z, -1);
    }

    /// <summary>Setzt die abgestorbenen Bäume, die diesen Chunk berühren. Sie nehmen nur, was nicht fest ist, und Laub.</summary>
    private void PlaceDeadTrees(Chunk chunk, int x0, int y0, int z0, in GroundPatch ground)
    {
        if (ground.Highest + DeadHeight < y0 || ground.Lowest >= y0 + S) return;
        foreach (var tree in DeadTreesIn(x0 - DeadReach, z0 - DeadReach, x0 + S - 1 + DeadReach, z0 + S - 1 + DeadReach))
            if (Level(tree))
            foreach (var (dx, dy, dz, id) in tree.Blocks)
            {
                int lx = tree.X + dx - x0, ly = tree.Ground + 1 + dy - y0, lz = tree.Z + dz - z0;
                if ((uint)lx >= S || (uint)ly >= S || (uint)lz >= S) continue;
                ushort old = chunk.Get(lx, ly, lz);
                if (BlockRegistry.IsSolid(old) && !Trees.IsLeaves(old)) continue; // Stämme und Hänge bleiben
                if (id != BlockIds.Air || !BlockRegistry.IsLiquid(old)) chunk.Set(lx, ly, lz, id);
            }
    }

    /// <summary>Liegt der Boden unter allem, was aufliegt, noch da, wo er beim Rechnen lag? Eine Stufe in einer Grube (<see cref="FinishedGroundAt"/>) nimmt den Baum mit.</summary>
    private bool Level(DeadTree tree)
    {
        foreach (var (dx, dy, dz, id) in tree.Blocks)
            if (dy == 0 && id != BlockIds.Air && FinishedGroundAt(tree.X + dx, tree.Z + dz).Height != GroundAt(tree.X + dx, tree.Z + dz).Height) return false;
        return true;
    }

    /// <summary>Was im Rechteck auf dem Boden steht und den Weg versperrt, ohne Baum oder Findling zu sein: totes Holz und Fels, der bis zum Boden reicht. Säule und oberster Block.</summary>
    private IEnumerable<(int X, int Z, int Top)> StandingOn(int x0, int z0, int x1, int z1)
    {
        foreach (var tree in DeadTreesIn(x0 - DeadReach, z0 - DeadReach, x1 + DeadReach, z1 + DeadReach))
            foreach (var foot in tree.Blocks)
            {
                if (foot.Dy != 0 || foot.Id == BlockIds.Air || tree.X + foot.Dx is var x && (x < x0 || x > x1) || tree.Z + foot.Dz is var z && (z < z0 || z > z1)) continue;
                yield return (tree.X + foot.Dx, tree.Z + foot.Dz, tree.Ground + (tree.Blocks.Contains((foot.Dx, 1, foot.Dz, foot.Id)) ? 2 : 1));
            }
        foreach (var body in OverhangsIn(x0, z0, x1, z1))
            for (int z = System.Math.Max(z0, body.Z0); z <= System.Math.Min(z1, body.Z0 + body.Side - 1); z++)
            for (int x = System.Math.Max(x0, body.X0); x <= System.Math.Min(x1, body.X0 + body.Side - 1); x++)
            {
                int top = GroundAt(x, z).Height;
                if (body.At(x, z) == 0 || !body.Solid(x, top + 1, z)) continue;
                while (body.Solid(x, top + 1, z)) top++;
                yield return (x, z, top);
            }
    }

    /// <summary>Anteil der stehenden und gebrochenen Stämme mit Rinde oder Moos, an denen Baumpilze wachsen, sofern Klima und Karte einer Art passen.</summary>
    public const double DeadShroomShare = 0.6;

    /// <summary>
    /// Baumpilze an totem Holz: höchstens eine Art je Stamm. Anders als an lebenden Bäumen (<see cref="FindMycelia"/>) kommt es nicht auf die Dichte des Waldes an, denn totes
    /// Holz ist für sie immer gut.
    /// </summary>
    private void DeadShrooms(int x0, int z0, int x1, int z1, Action<Mushroom, BlockPos, Func<long, IReadOnlyList<ShroomFruit>>> add)
    {
        foreach (var tree in DeadTreesIn(x0, z0, x1, z1))
        {
            if (tree.Form is DeadTreeForm.Fallen or DeadTreeForm.Stump || tree.Bark == DeadBark.Bare || Hashing.Unit(Seed + 9903, tree.X, 0, tree.Z) >= DeadShroomShare || !Level(tree)) continue;
            var kinds = Mushrooms.All.Where(k => k.OnTrunk && k.Likes((TreeKind)tree.Wood) && ShroomSpread(k, tree.X, tree.Z) > 0 && ShroomClimate(k, tree.X, tree.Z, tree.Ground)).ToList();
            if (kinds.Count == 0) continue;
            var kind = kinds[(int)(Hashing.Unit(Seed + 9903, tree.X, 1, tree.Z) * kinds.Count)];
            var foot = new TrunkFoot(this, tree.X, tree.Ground + 1, tree.Z, [.. tree.Blocks.Where(b => DeadWood.Stands(b.Id))]);
            var bark = new BlockPos(tree.X, tree.Ground + 2, tree.Z);
            add(kind, bark, shoot => Mycelium.FromTrunk(shoot, bark, foot.IsWood, foot.IsFree));
        }
    }

    /// <summary>Höher über dem Boden steht kein Teil eines abgestorbenen Baums.</summary>
    private const int DeadHeight = 18;
}

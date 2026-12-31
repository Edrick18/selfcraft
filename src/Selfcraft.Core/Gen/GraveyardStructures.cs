using Selfcraft.Core.Content;
using Selfcraft.Core.World;
using K = Selfcraft.Core.Gen.BronzeIronCanvas;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Alter Friedhof: Reihen von Grabsteinen aus dem Gestein der Gegend hinter Mauer oder Zaun, ein kiesiger Weg zum Mausoleum, alte Bäume und Bänke. Es ist ein
/// stiller Ort: Hier taucht niemand auf, es liegen keine Knochen herum. Der kleine steht auch am Rand mancher Dorfruine.
/// </summary>
internal static class GraveyardStructures
{
    public const string Key = "graveyard", Name = "Alter Friedhof";

    public static readonly StructureDef Def = new(Key, Name, Items.Epoch.Iron, 20, _ => { })
    {
        About = "Grabsteine, alte Bäume und ein Mausoleum hinter einem Zaun. Hier ist es friedlich; im Mausoleum steht eine gute Truhe.",
    };

    /// <summary>Halbe Breite des Hofs: groß, klein, neben einem Dorf.</summary>
    private const int Big = 15, Small = 11, Village = 8, Border = 5;

    public static IReadOnlyList<StructurePlan>? Place(SiteSearch s)
    {
        int half = s.Roll(3000) < 0.55 ? Big : Small, r = half + Border;
        for (int attempt = 0; attempt < 16; attempt++)
        {
            const int m = StructureSites.Margin + Big + Border + 1;
            int x = s.X0 + s.Pick(3010 + attempt, m, StructureSites.CellSize - m), z = s.Z0 + s.Pick(3030 + attempt, m, StructureSites.CellSize - m);
            if (s.Free(x - r, z - r, x + r, z + r) && s.Level(x, z, r, 5) is { } ground) return [Part(s, x, z, ground, half, s.Pick(3050, 0, 3), 3060)];
        }
        return null;
    }

    /// <summary>Ein kleiner Friedhof für ein Dorf, die Pforte in Richtung <paramref name="facing"/>.</summary>
    internal static StructurePlan ForVillage(SiteSearch s, int x, int z, int ground, int facing, int salt) => Part(s, x, z, ground, Village, facing + 2, salt);

    internal const int VillageRadius = Village + Border;

    private static StructurePlan Part(SiteSearch s, int x, int z, int ground, int half, int rotation, int salt)
    {
        var stone = Stonework.Here(s.Gen, x, z);
        return s.Part(Def with
        {
            Epoch = s.Epoch, Radius = half + Border, Up = 24, Down = 6, Calm = true, Bare = true, Build = c => Draw(c, stone, half),
        }, x, z, ground, rotation, salt);
    }

    private static void Draw(StructureContext c, Stonework stone, int half)
    {
        var v = new K(c, 24, 6);
        int style = (int)(c.Roll(0, 0, 0, 5) * 3); // 0 Mauer, 1 Friedhofszaun, 2 verrosteter Zaun
        v.Terrace(K.Rect(-half - 1, -half - 1, half + 1, half + 1), 3);
        bool house = half > Village;
        int vault = -half + 5; // Mitte des Mausoleums

        // Weg von der Pforte nach Norden, bei den großen mit einem Kreuzweg
        int pathEnd = house ? vault + 3 : -half + 3;
        for (int z = pathEnd; z <= half + Border - 1; z++)
            for (int x = -1; x <= 1; x++) Path(x, z);
        if (half >= Small)
            for (int x = -half + 3; x <= half - 3; x++)
                for (int z = 1; z <= 2; z++) Path(x, z);
        void Path(int x, int z)
        {
            v.Reserve(x, z, x, z);
            double w = v.Wear(x, z, 11);
            if (w < 0.9) v.Set(x, v.Ground(x, z), z, w < 0.12 ? Paths.Stone : BlockIds.Gravel);
        }

        Enclose(c, v, stone, half, style);
        if (house) Mausoleum(c, v, stone, vault);
        else
        {
            v.Set(0, 0, -half + 3, stone.Cobble);
            v.Set(0, 1, -half + 3, Graves.Stone(stone.Rock, GraveForm.Ringed, c.WorldFacing(0)));
        }

        // Bäume zuerst planen, damit unter dem Stamm kein Grab liegt
        var trees = TreeSpots(c, half);
        bool Clear(int x, int z) => trees.All(t => System.Math.Abs(t.X - x) > 1 || System.Math.Abs(t.Z - z) > 2);
        // Reihen alle drei Blöcke, vom Kreuzweg nach beiden Seiten; neben dem Mausoleum reichen sie bis zum Zaun
        for (int z = -half + 2; z <= half - 3; z++)
        {
            bool row = half >= Small ? z >= 3 ? z % 3 == 0 : z < 0 && (z + 2) % 3 == 0 : z > -half + 4 && (z + half) % 3 == 2;
            if (!row) continue;
            for (int x = 3; x <= half - 2; x += 2)
                foreach (int side in new[] { -1, 1 })
                    if (Clear(side * x, z) && !(house && x <= 5 && z <= vault + 5)) Grave(c, v, stone, side * x, z);
        }
        foreach (var (x, z, plan) in trees) Tree(c, v, x, z, plan);
        // Bänke am Weg
        foreach (int side in new[] { -1, 1 })
        {
            int z = half - 4;
            if (!v.Empty(side * 2, 1, z) || c.Roll(side, 0, z, 71) > 0.8) continue;
            v.Set(side * 2, 1, z, Graves.Bench(stone.Rock, c.WorldFacing(side > 0 ? 1 : 3)));
        }
        v.GrowArea(-half, -half, half, half, 0.16, 23);
        SiteKit.Ivy(v, half + 1, 1, 6, 29, 0.7);
        v.Marker(0, 1, half - 1, MarkerKind.Center);
        v.Flush();
    }

    private static void Enclose(StructureContext c, K v, Stonework stone, int half, int style)
    {
        ushort fence = style == 1 ? Graves.Fence(stone.Rock) : Graves.RustyFence, pillar = Graves.Pillar(stone.Rock);
        for (int t = -half; t <= half; t++)
        {
            Post(t, -half);
            Post(t, half);
            if (System.Math.Abs(t) == half) continue;
            Post(-half, t);
            Post(half, t);
        }
        void Post(int x, int z)
        {
            if (z == half && System.Math.Abs(x) <= 1) return; // die Pforte
            v.Found(x, z, stone.Cobble, 6);
            v.Set(x, 0, z, stone.Cobble);
            bool corner = System.Math.Abs(x) == half && System.Math.Abs(z) == half, gate = z == half && System.Math.Abs(x) == 2;
            int along = System.Math.Abs(x) == half ? z : x;
            double wear = v.Wear(x, z, 13, 4);
            if (gate)
            {
                for (int y = 1; y <= 2; y++) v.Set(x, y, z, stone.Ashlar);
                v.Set(x, 3, z, c.Roll(x, 3, z, 9) < 0.7 ? Graves.Urn : stone.Slab());
            }
            else if (style == 0)
            {
                int up = corner ? 2 : wear > 0.86 ? 0 : wear > 0.66 ? 1 : 2;
                for (int y = 1; y <= up; y++) v.Set(x, y, z, y == 2 && !corner ? stone.Slab() : stone.At(v, x, y, z));
                if (up == 0) v.Set(x, 1, z, BlockIds.LooseStones);
            }
            else if (corner || along % 5 == 0) v.Set(x, 1, z, pillar);
            else if (wear < 0.84) v.Set(x, 1, z, fence);
        }
    }

    /// <summary>Ein Grab: vorn der Stein, davor Erde oder eine Platte, darauf manchmal Blumen, ein Kranz oder ein Licht. Einige sind eingesunken und überwachsen.</summary>
    private static void Grave(StructureContext c, K v, Stonework stone, int x, int z)
    {
        double state = c.Roll(x, 0, z, 41), kind = c.Roll(x, 0, z, 42), gift = c.Roll(x, 0, z, 43);
        int turn = c.WorldFacing(0);
        if (state < 0.1) return; // hier war nie eines, oder es ist ganz versunken
        if (state < 0.2)
        {
            v.Set(x, 1, z, BlockIds.LooseStones);
            v.Set(x, 0, z + 1, BlockIds.Dirt);
            return;
        }
        ushort head = kind < 0.07 ? (ushort)(Graves.WoodCross + turn) : kind < 0.13 ? (ushort)(Graves.IronCross + turn)
            : Graves.Stone(kind > 0.93 ? (stone.Rock + 3) % Graves.RockCount : stone.Rock, kind < 0.45 ? GraveForm.Round : kind < 0.66 ? GraveForm.Pointed : kind < 0.84 ? GraveForm.Cross : GraveForm.Ringed, turn);
        v.Set(x, 1, z, head);
        if (state < 0.45) v.Set(x, 1, z + 1, Graves.Stone(stone.Rock, GraveForm.Slab, turn));
        else
        {
            v.Set(x, 0, z + 1, state < 0.7 ? BlockIds.Dirt : MoreEarth.TrampledEarth);
            if (gift < 0.14) v.Set(x, 1, z + 1, (ushort)(Graves.Wreath + turn));
            else if (gift < 0.24) v.Set(x, 1, z + 1, gift < 0.18 ? Graves.CandleLit : Graves.Candle);
            else if (gift < 0.56) v.Set(x, 1, z + 1, (ushort)(BlockIds.Flower0 + (int)(c.Roll(x, 0, z, 44) * 6)));
            v.Reserve(x, z + 1, x, z + 1);
        }
        v.Reserve(x, z, x, z);
    }

    private static List<(int X, int Z, TreePlan Plan)> TreeSpots(StructureContext c, int half)
    {
        var found = new List<(int, int, TreePlan)>();
        var (wx, wz) = c.World(0, 0);
        if (c.Gen.ZoneAt(wx, wz) is ClimateZone.Desert or ClimateZone.Firn or ClimateZone.Tundra) return found;
        (int X, int Z)[] spots = half >= Big ? [(-half + 5, half - 6), (half - 5, -2), (-half + 5, -half + 6)] : half >= Small ? [(-half + 4, half - 4), (half - 4, -2)] : [(half - 3, -half + 3)];
        for (int i = 0; i < spots.Length; i++)
        {
            var (x, z) = spots[i];
            var kind = c.Gen.TreeKindAt(wx, wz);
            // der größte Wuchs, dessen Krone noch auf den Platz passt
            for (double size = 0.95; size >= 0.1; size -= 0.12)
            {
                var plan = new TreePlan(kind, size, (ulong)Dice(c, i));
                if (Trees.Footprint(plan) > Border + 1 || Trees.TrunkHeight(plan) + Trees.MaxAboveTop > 22) continue;
                found.Add((x, z, plan));
                break;
            }
        }
        return found;
    }

    private static long Dice(StructureContext c, int i) => Hashing.Hash(c.Seed, i, 60, 0).GetHashCode() & 0x7FFFFFFF;

    /// <summary>Ein Baum auf dem geebneten Platz; seine Form steht in Weltrichtungen, sonst lägen die Äste nach dem Drehen quer.</summary>
    internal static void Tree(StructureContext c, K v, int x, int z, TreePlan plan, int ground = 0)
    {
        var (wx, wz) = c.World(x, z);
        foreach (var (dx, dy, dz, id) in Trees.Shape(plan, (a, b, d) => Hashing.Unit(c.Seed + 611, wx + a, b, wz + d)))
        {
            var (px, pz) = c.Local(wx + dx, wz + dz);
            int y = ground + dy + 1;
            if (!v.Empty(px, y, pz) && (Trees.IsLeaves(id) || dy < 0)) continue;
            v.Set(px, y, pz, id);
        }
        v.Reserve(x, z, x, z);
    }

    /// <summary>Das Mausoleum: sieben mal sieben Blöcke, Stufen vor der Tür, Giebeldach aus Stein, innen der Sarkophag, dahinter die Truhe.</summary>
    private static void Mausoleum(StructureContext c, K v, Stonework stone, int cz)
    {
        for (int z = -3; z <= 3; z++)
        for (int x = -3; x <= 3; x++)
        {
            bool edge = System.Math.Abs(x) == 3 || System.Math.Abs(z) == 3, corner = System.Math.Abs(x) == 3 && System.Math.Abs(z) == 3;
            v.Found(x, cz + z, stone.Cobble, 6);
            v.Set(x, 0, cz + z, edge ? stone.Cobble : stone.Floor);
            v.Set(x, 1, cz + z, edge ? stone.At(v, x, 1, z) : BlockIds.Air);
            for (int y = 2; y <= 4; y++)
                v.Set(x, y, cz + z, !edge ? BlockIds.Air : corner ? stone.Ashlar : stone.At(v, x, y, z));
            // Giebeldach: First von Norden nach Süden
            int up = 4 - System.Math.Abs(x);
            for (int y = 5; y < 4 + up; y++) v.Set(x, y, cz + z, edge ? stone.At(v, x, y, z) : BlockIds.Air);
        }
        for (int z = -4; z <= 4; z++)
        for (int x = -4; x <= 4; x++)
        {
            int ax = System.Math.Abs(x), y = 8 - ax;
            if (v.Wear(x, cz + z, 95) > 0.93 && ax is > 0 and < 4) continue; // ein kleines Loch im Dach
            v.Set(x, y, cz + z, ax == 0 ? stone.Ashlar : stone.Stair(c, x > 0 ? 3 : 1));
            if (ax is > 0 and < 4) v.SetIfEmpty(x, y - 1, cz + z, stone.Aged);
        }
        v.Set(0, 9, cz + 3, Graves.Stone(stone.Rock, GraveForm.Cross, c.WorldFacing(0)));
        // Tür nach Süden, darüber ein Fenster; Stufe und zwei Urnen davor
        v.Clear(0, 1, cz + 3, 0, 2, cz + 3);
        v.Clear(0, 4, cz + 3, 0, 4, cz + 3);
        foreach (int x in new[] { -3, 3 }) v.Clear(x, 3, cz, x, 3, cz);
        foreach (int x in new[] { -1, 1 }) v.Set(x, 1, cz + 4, Graves.Urn);
        v.Reserve(-1, cz + 1, 1, cz + 5);
        // Sarkophag quer im Raum, mit Deckel
        for (int x = -1; x <= 1; x++) v.Set(x, 1, cz - 1, x == 0 ? stone.Ashlar : stone.Aged);
        v.Set(-1, 2, cz - 1, stone.Slab());
        v.Set(0, 2, cz - 1, Graves.Stone(stone.Rock, GraveForm.Slab, c.WorldFacing(1)));
        v.Set(1, 2, cz - 1, stone.Slab());
        v.Chest(0, 1, cz - 2, rich: true);
        v.Set(-2, 1, cz + 2, Graves.CandleLit);
        v.Set(2, 1, cz + 2, Graves.Candle);
        v.Set(-2, 1, cz - 2, Graves.Urn);
        v.Set(2, 1, cz - 2, Graves.Urn);
    }
}

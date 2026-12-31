using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Explore;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

// Der Weg hinab in Bergwerk, Katakomben und Keller und was oben davon übrig ist: ein Leiterschacht unter dem Fördergerüst oder eine Wendeltreppe zwischen Gräbern
// oder Grundmauern.
public sealed partial class TerrainGenerator
{
    /// <summary>Ein gefundener Zugang: wo er oben endet (Füße) und wie er gebaut wird, wenn die Räume ausgehoben sind.</summary>
    private sealed record Way(BlockPos Top, Func<List<(BlockPos, ushort)>> Build);

    /// <summary>So weit reichen die Reste oben um den Zugang; Bauwerke und Lager bleiben ebenso weit weg.</summary>
    private const int RemainsReach = 9;

    /// <summary>Die acht Felder um die Mittelsäule einer Wendeltreppe, im Uhrzeigersinn, und die Blickrichtung, in der man jedes betritt.</summary>
    private static readonly (int X, int Z, int Facing)[] Turns = [(-1, -1, 0), (0, -1, 1), (1, -1, 1), (1, 0, 2), (1, 1, 2), (0, 1, 3), (-1, 1, 3), (-1, 0, 0)];

    private Way? FindWay(Works w, WorkHall start, bool clear) => w.Style == SiteStyle.Mine ? FindLadderway(w, start, clear) : FindStairwell(w, start, clear);

    /// <summary>Stehen um den Zugang so wenige Bäume, dass man die Reste oben sieht?</summary>
    private bool InTheClear(int x, int z) => RemainsFit(x, z) && TreesIn(x - 9, z - 9, x + 8, z + 8).Take(3).Count() < 3;

    private static readonly (int X, int Z)[] HeadframeFeet = [(-2, -2), (2, -2), (-2, 2), (2, 2)];

    // ---------------- Leiterschacht ----------------

    private Way? FindLadderway(Works w, WorkHall start, bool clear)
    {
        foreach (var (inset, sx, sz) in new[] { 0, 1, 2 }.SelectMany(i => new[] { (i, 1, -1), (i, -1, -1), (i, 1, 1), (i, -1, 1) }))
        {
            int x = start.X + sx * (start.HX - inset), z = start.Z + sz * start.HZ;
            if (ShaftGround(x, z) is not { } top || clear && (!InTheClear(x, z) || HeadframeFeet.Any(f => RemainsGround(x + f.X, z + f.Z, top) is null))) continue;
            return new Way(new BlockPos(x, top + 1, z), () => BuildLadderway(w, start, x, z, sz, top));
        }
        return null;
    }

    /// <param name="back">Auf welcher Seite (Z) die Wand steht, an der die Leiter lehnt.</param>
    private List<(BlockPos, ushort)> BuildLadderway(Works w, WorkHall start, int x, int z, int back, int top)
    {
        var shaft = new List<(BlockPos, ushort)>();
        ushort ladder = RuinDecay.OldWood(Ladders.Make(LadderKind.Wood, back < 0 ? 0 : 2), Seed, x, z), post = LaidLogs.Laid(w.Timber, LaidLogs.Upright);
        for (int y = start.Y; y < start.Y + start.High; y++) w.B.Set(x, y, z, ladder);
        for (int y = start.Y; y < start.Y + start.High; y++) start.Taken.Add((x, y, z));
        start.Lanes.Add((x, z - back)); // vor der Leiter bleibt Platz
        for (int y = start.Y + start.High; y <= top; y++)
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
                shaft.Add((new BlockPos(x + dx, y, z + dz), dx == 0 && dz == 0 ? ladder : dx != 0 && dz != 0 ? post
                    : Hashing.Unit(Seed, x + dx, WallSalt + y, z + dz) < 0.3 ? BlockIds.DryStoneWall : OldBoards(x + dx, y, z + dz)));
        // die Hängebank: ein Kranz aus Bohlen, vorn offen, darüber frei
        for (int up = 1; up <= 6; up++)
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
                shaft.Add((new BlockPos(x + dx, top + up, z + dz), up == 1 && (dz == back || dz == 0 && dx != 0) ? dx != 0 && dz != 0 ? post : OldBoards(x + dx, top + up, z + dz) : BlockIds.Air));
        if (RemainsFit(x, z)) Headframe(w, shaft, x, z, -back, top);
        return shaft;
    }

    private ushort OldBoards(int x, int y, int z) => Hashing.Unit(Seed + 977, x, y, z) < 0.4 ? JoineryIds.VeryAgedPlanks : JoineryIds.AgedPlanks;

    // ---------------- Wendeltreppe ----------------

    private Way? FindStairwell(Works w, WorkHall start, bool clear)
    {
        foreach (var (sx, sz) in new[] { (1, -1), (-1, -1), (1, 1), (-1, 1) })
        {
            int x = start.X + sx * (start.HX - 1), z = start.Z + sz * (start.HZ - 1);
            if (ShaftGround(x, z) is not { } top || !LevelAround(x, z, 3, top) || TreesIn(x - 5, z - 5, x + 4, z + 4).Any() || clear && !InTheClear(x, z)) continue;
            int steps = top + 1 - start.Y, inner = Array.FindIndex(Turns, t => t.X == -sx && t.Z == -sz), first = inner + 2;
            var last = Turns[(first + steps - 1) % 8];
            // oben tritt man nach außen: an der Kante geradeaus zur Seite, an der Ecke in Laufrichtung weiter
            var (ox, oz) = last.X != 0 && last.Z != 0 ? Facings.Dir(last.Facing) : (last.X, last.Z);
            var out1 = new BlockPos(x + last.X + ox, top + 1, z + last.Z + oz);
            return new Way(out1, () => BuildStairwell(w, start, x, z, top, first, steps, out1, (ox, oz)));
        }
        return null;
    }

    /// <summary>Ist der Boden im Quadrat um (x, z) trocken und höchstens einen Block höher oder tiefer als <paramref name="top"/>?</summary>
    private bool LevelAround(int x, int z, int range, int top)
    {
        for (int dz = -range; dz <= range; dz++)
        for (int dx = -range; dx <= range; dx++)
        {
            var g = FinishedGroundAt(x + dx, z + dz);
            if (g.Flooded || g.Water > g.Height || System.Math.Abs(g.Height - top) > 1 || IsCaveMouth(x + dx, z + dz)) return false;
        }
        return true;
    }

    private List<(BlockPos, ushort)> BuildStairwell(Works w, WorkHall start, int x, int z, int top, int first, int steps, BlockPos exit, (int X, int Z) front)
    {
        var shaft = new List<(BlockPos, ushort)>();
        var at = new Dictionary<BlockPos, ushort>();
        ushort stuff = StepStuff(w);
        ushort Wall(int wx, int wy, int wz) => Hashing.Unit(Seed, wx, WallSalt + wy, wz) switch
        {
            < 0.14 => BlockIds.DryStoneWall,
            < 0.26 => StoneWalls.Cracked(w.Rock),
            < 0.4 => StoneWalls.Aged(w.Rock),
            _ => stuff,
        };
        int roof = start.Y + start.High;
        for (int y = start.Y; y <= top + 6; y++)
            for (int dz = -2; dz <= 2; dz++)
            for (int dx = -2; dx <= 2; dx++)
            {
                var p = new BlockPos(x + dx, y, z + dz);
                bool ring = System.Math.Max(System.Math.Abs(dx), System.Math.Abs(dz)) == 2;
                if (dx == 0 && dz == 0) at[p] = y <= top + 2 ? Wall(p.X, y, p.Z) : BlockIds.Air; // die Spindel
                else if (!ring) at[p] = BlockIds.Air;
                else if (y >= roof && y <= top) at[p] = Wall(p.X, y, p.Z);
                else if (y > top)
                {
                    bool way = System.Math.Abs(p.X - exit.X) + System.Math.Abs(p.Z - exit.Z) <= 1;
                    at[p] = !way && Hashing.Unit(Seed + 5, p.X, 0, p.Z) is var h && (y == top + 1 ? h < 0.85 : y == top + 2 ? h < 0.45 : y == top + 3 && h < 0.12) ? Wall(p.X, y, p.Z) : BlockIds.Air;
                }
            }
        for (int i = 0; i < steps; i++)
        {
            var t = Turns[(first + i) % 8];
            at[new BlockPos(x + t.X, start.Y + i, z + t.Z)] = StairOf(stuff, t.Facing);
            if (i <= 3) // unter den ersten Stufen ist gemauert
                for (int y = start.Y; y < start.Y + i; y++) at[new BlockPos(x + t.X, y, z + t.Z)] = Wall(x + t.X, y, z + t.Z);
        }
        foreach (var (p, id) in at)
        {
            bool inside = System.Math.Max(System.Math.Abs(p.X - x), System.Math.Abs(p.Z - z)) < 2;
            if (inside && p.Y < roof) start.Taken.Add((p.X, p.Y, p.Z));
            shaft.Add((p, id));
        }
        if (RemainsFit(x, z))
        {
            if (w.Style == SiteStyle.Catacombs) Graveyard(w, shaft, x, z, front, top);
            else Foundations(w, shaft, x, z, exit, top);
        }
        return shaft;
    }

    // ---------------- Reste oben ----------------

    /// <summary>Ist um den Zugang Platz für die Reste, ohne einem Bauwerk, Lager oder dem Start nahe zu kommen?</summary>
    private bool RemainsFit(int x, int z) => _structures.PlansNear(x, z, RemainsReach + 2).Count == 0 && TradeCampNear(x, z, RemainsReach + 2) is null && !NearStart(x, z, StartClear + RemainsReach);

    /// <summary>Boden an einer Stelle der Reste, wenn dort etwas stehen darf: trocken, nicht viel höher oder tiefer als der Zugang, kein Baum und kein Höhleneingang.</summary>
    private int? RemainsGround(int x, int z, int top)
    {
        var g = FinishedGroundAt(x, z);
        if (g.Flooded || g.Water > g.Height || g.Height <= Sea || System.Math.Abs(g.Height - top) > 2 || IsCaveMouth(x, z) || TreeAtShaft(x, z)) return null;
        return g.Height;
    }

    /// <summary>Altes, morsches Stück Zierat auf dem Boden.</summary>
    private void Relic(List<(BlockPos, ushort)> to, int x, int z, int top, string key, int facing)
    {
        if (RemainsGround(x, z, top) is not { } g) return;
        ushort id = Clutter.Make(Clutter.Find(key), false, facing);
        foreach (var (dx, dy, dz) in Clutter.ReachOf(id))
            if (RemainsGround(x + dx, z + dz, top) != g) return;
        to.Add((new BlockPos(x, g + 1, z), id));
        foreach (var (dx, dy, dz) in Clutter.ReachOf(id)) to.Add((new BlockPos(x + dx, g + 1 + dy, z + dz), BlockIds.Air));
    }

    /// <summary>Fördergerüst über dem Schacht, davor Gleisreste, eine Lore und die Halde. <paramref name="front"/>: Richtung (Z), in die man den Schacht verlässt.</summary>
    private void Headframe(Works w, List<(BlockPos, ushort)> to, int x, int z, int front, int top)
    {
        if (HeadframeFeet.All(f => RemainsGround(x + f.X, z + f.Z, top) is not null))
        {
            foreach (var (fx, fz) in HeadframeFeet)
                for (int y = RemainsGround(x + fx, z + fz, top)!.Value + 1; y <= top + 5; y++) to.Add((new BlockPos(x + fx, y, z + fz), LaidLogs.Laid(w.Timber, LaidLogs.Upright)));
            for (int d = -2; d <= 2; d++)
                foreach (int side in new[] { -2, 2 }) to.Add((new BlockPos(x + d, top + 6, z + side), LaidLogs.Laid(w.Timber, LaidLogs.AlongX)));
            for (int d = -1; d <= 1; d++) to.Add((new BlockPos(x, top + 6, z + d), LaidLogs.Laid(w.Timber, LaidLogs.AlongZ)));
            to.Add((new BlockPos(x, top + 5, z), Clutter.Make(Clutter.Find("pulley"), false, 0)));
        }
        for (int d = 3; d <= 5; d++)
            if (RemainsGround(x, z + front * d, top) is { } g) to.Add((new BlockPos(x, g + 1, z + front * d), Wrecks.Make(WreckKind.Rail, 1, d & 1)));
        Relic(to, x, z + front * 6, top, Hashing.Unit(Seed, x, 3, z) < 0.5 ? "mine_cart" : "mine_cart_tipped", front > 0 ? 0 : 2);
        Relic(to, x + 3, z + front * 3, top, "ore_heap", 0);
        Relic(to, x - 4, z - front, top, "crate_broken", 1);
        Relic(to, x + 4, z - front, top, "windlass", 1);
        // die Halde: taubes Gestein und Kies, zur Mitte hin höher
        int hx = x + (Hashing.Unit(Seed, x, 4, z) < 0.5 ? -6 : 6), hz = z + front * 5;
        ushort dead = HostRock(x, top - 12, z);
        for (int dz = -3; dz <= 3; dz++)
        for (int dx = -3; dx <= 3; dx++)
        {
            double far = System.Math.Sqrt(dx * dx + dz * dz) + Hashing.Unit(Seed, hx + dx, 5, hz + dz) * 0.8;
            int height = far < 1.4 ? 3 : far < 2.4 ? 2 : far < 3.3 ? 1 : 0;
            if (height == 0 || RemainsGround(hx + dx, hz + dz, top) is not { } g) continue;
            for (int k = 1; k <= height; k++) to.Add((new BlockPos(hx + dx, g + k, hz + dz), Hashing.Unit(Seed, hx + dx, 6 + k, hz + dz) < 0.6 ? BlockIds.Gravel : dead));
        }
    }

    /// <summary>Alte Gräber um den Abgang, zwei Säulenstümpfe an dem Weg hinein.</summary>
    private void Graveyard(Works w, List<(BlockPos, ushort)> to, int x, int z, (int X, int Z) front, int top)
    {
        var (sx, sz) = (front.Z, front.X); // quer zum Weg
        foreach (int s in new[] { -2, 2 })
        {
            int px = x + front.X * 5 + sx * s, pz = z + front.Z * 5 + sz * s;
            if (RemainsGround(px, pz, top) is not { } g) continue;
            int high = 1 + (int)(Hashing.Unit(Seed, px, 7, pz) * 3);
            for (int k = 1; k <= high; k++) to.Add((new BlockPos(px, g + k, pz), k == high ? StoneWalls.Cracked(w.Rock) : StoneWalls.Aged(w.Rock)));
        }
        string[] stones = ["grave_round", "grave_cross", "grave_broken", "grave_round"];
        for (int row = 0; row < 3; row++)
            foreach (int s in new[] { -7, -5, 5, 7 })
            {
                int gx = x + front.X * (row * 3 - 3) + sx * s, gz = z + front.Z * (row * 3 - 3) + sz * s;
                double roll = Hashing.Unit(Seed, gx, 8, gz);
                if (roll < 0.25) continue;
                Relic(to, gx, gz, top, stones[(int)(roll * 40) % stones.Length], front.X > 0 ? 1 : front.X < 0 ? 3 : front.Z > 0 ? 2 : 0);
                if (RemainsGround(gx, gz, top) is { } g && roll < 0.7) to.Add((new BlockPos(gx, g, gz), MoreEarth.BonySoil));
            }
        Relic(to, x - front.X * 4, z - front.Z * 4, top, "statue_broken", 0);
    }

    /// <summary>Die Grundmauern des Hauses, unter dem der Keller liegt: Ziegel und Bruchstein, ein Rest vom Schornstein, verkohlte Balken.</summary>
    private void Foundations(Works w, List<(BlockPos, ushort)> to, int x, int z, BlockPos exit, int top)
    {
        const int hx = 6, hz = 5;
        var taken = new HashSet<(int, int)>();
        for (int dz = -hz; dz <= hz; dz++)
        for (int dx = -hx; dx <= hx; dx++)
        {
            int px = x + dx, pz = z + dz;
            if (System.Math.Max(System.Math.Abs(dx), System.Math.Abs(dz)) <= 2 || RemainsGround(px, pz, top) is not { } g) continue;
            double roll = Hashing.Unit(Seed, px, 9, pz);
            bool wall = System.Math.Abs(dx) == hx || System.Math.Abs(dz) == hz, door = dz == hz && System.Math.Abs(dx + 3) <= 1;
            if (wall && !door)
            {
                bool corner = System.Math.Abs(dx) == hx && System.Math.Abs(dz) == hz;
                int high = corner ? 2 + (int)(roll * 2) : (int)(roll * 2.7);
                for (int k = 0; k <= high; k++) to.Add((new BlockPos(px, g + k, pz), Hashing.Unit(Seed, px, 10 + k, pz) < 0.55 ? BlockIds.BrickWall : k == 0 ? BlockIds.DryStoneWall : StoneWalls.Cracked(w.Rock)));
                taken.Add((px, pz));
            }
            else if (roll < 0.4) to.Add((new BlockPos(px, g, pz), roll < 0.12 ? BlockIds.Gravel : StoneWalls.AgedPolished(w.Rock))); // Reste des Fußbodens
        }
        for (int dx = 0; dx <= 1; dx++) // der Kaminstumpf
            if (RemainsGround(x + hx - 1 - dx, z - hz + 1, top) is { } g)
                for (int k = 1; k <= (dx == 0 ? 4 : 2); k++) to.Add((new BlockPos(x + hx - 1 - dx, g + k, z - hz + 1), BlockIds.BrickWall));
        for (int k = 0; k < 7; k++)
        {
            int bx = x - hx + 1 + (int)(Hashing.Unit(Seed, x, 20 + k, z) * (2 * hx - 1)), bz = z - hz + 1 + (int)(Hashing.Unit(Seed, x, 30 + k, z) * (2 * hz - 1));
            if (System.Math.Max(System.Math.Abs(bx - x), System.Math.Abs(bz - z)) <= 3 || bx > x + hx - 4 && bz < z - hz + 3) continue;
            if (System.Math.Abs(bx - exit.X) + System.Math.Abs(bz - exit.Z) <= 2 || !taken.Add((bx, bz))) continue;
            if (k < 3 && RemainsGround(bx, bz, top) is { } g) to.Add((new BlockPos(bx, g + 1, bz), JoineryIds.CharredPlanks));
            else if (k >= 3) Relic(to, bx, bz, top, k < 5 ? "rubble_brick" : k == 5 ? "rubble_wood" : "cauldron_empty", k & 3);
        }
    }
}

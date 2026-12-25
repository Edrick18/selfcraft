using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Werkzeug für die jungen, großen Ruinen (Burg, Mühlen, Fabrik, Wasserturm): zerfallene Mauern in Stücken statt Block für Block,
/// gemischtes Mauerwerk, Schutthaufen, Ranken, Leitern und Kraftteile mit richtiger Achse. Alles ortsgebunden (<see cref="StructureContext.Roll"/>),
/// also baut jeder Chunk dasselbe. Zahlen vorläufig, von Claude gesetzt.
/// </summary>
internal static class LateRuin
{
    private static int FloorDiv(int a, int b) => a >= 0 ? a / b : (a - b + 1) / b;

    /// <summary>Ein Stein aus einer Mischung: meist <paramref name="main"/>, dazu zwei Beimengungen (verschiedene Steinarten wirken wie geflicktes Mauerwerk).</summary>
    public static ushort Mix(StructureContext c, int x, int y, int z, ushort main, ushort a, ushort b)
    {
        double r = c.Roll(x, y, z, 1);
        return r < 0.70 ? main : r < 0.88 ? a : b;
    }

    public static ushort Pick(StructureContext c, int x, int y, int z, ushort[] palette, int salt = 2) =>
        palette[(int)(c.Roll(x, y, z, salt) * palette.Length)];

    /// <summary>Weiche Zufallsfläche von 0 bis 1 (Würfe an Gitterpunkten alle <paramref name="cell"/> Blöcke, dazwischen geglättet, dann auseinandergezogen).</summary>
    public static double Smooth(StructureContext c, int x, int z, int cell, int salt)
    {
        int gx = FloorDiv(x, cell), gz = FloorDiv(z, cell);
        double fx = (x - gx * cell) / (double)cell, fz = (z - gz * cell) / (double)cell;
        fx = fx * fx * (3 - 2 * fx);
        fz = fz * fz * (3 - 2 * fz);
        double a = c.Roll(gx, 77, gz, salt), b = c.Roll(gx + 1, 77, gz, salt), d = c.Roll(gx, 77, gz + 1, salt), e = c.Roll(gx + 1, 77, gz + 1, salt);
        double v = (a * (1 - fx) + b * fx) * (1 - fz) + (d * (1 - fx) + e * fx) * fz;
        return System.Math.Clamp((v - 0.5) * 1.7 + 0.5, 0, 1);
    }

    /// <summary>
    /// Höhe einer zerfallenen Mauer in dieser Säule: <paramref name="full"/> (heil) bis 0 (nur noch das Fußstück am Boden).
    /// <paramref name="ruin"/> von 0 (fast heil) bis 1 (fast weg). Der Zerfall kommt in groben Stücken (Breschen, Zähne) mit feinem Zerfressen darauf.
    /// <paramref name="m"/> liefert das Maß des Zerfalls (kleiner als 0,3: so heil, dass noch die Zinnen stehen).
    /// </summary>
    public static int Decayed(StructureContext c, int x, int z, int full, double ruin, out double m, int salt = 3)
    {
        double d = Smooth(c, x, z, 5, salt) * 0.75 + c.Roll(x, 9, z, salt) * 0.25;
        m = d + (ruin - 0.5);
        if (m < 0.40) return full;
        double t = (m - 0.40) / 0.60;
        int cut = (int)(t * (full + 1) * 1.35);
        return System.Math.Max(0, full - cut);
    }

    /// <summary>Schutthaufen: eine flache Kuppe aus Steinen und Kies (Halbmesser <paramref name="r"/>, Höhe bis <paramref name="h"/>), nur auf freiem Grund.</summary>
    public static void Mound(StructureContext c, int cx, int cz, int r, int h, ushort stone, ushort gravel)
    {
        for (int dz = -r; dz <= r; dz++)
        for (int dx = -r; dx <= r; dx++)
        {
            double dist = System.Math.Sqrt(dx * dx + dz * dz);
            if (dist > r + 0.2) continue;
            int hh = (int)System.Math.Round((1 - dist / (r + 1.0)) * h * (0.7 + 0.6 * c.Roll(cx + dx, 4, cz + dz, 5)));
            for (int y = 1; y <= hh; y++)
                c.Set(cx + dx, y, cz + dz, c.Roll(cx + dx, y, cz + dz, 6) < 0.6 ? stone : gravel);
        }
    }

    /// <summary>Eine Leiter von y0 bis y1 (beide eingeschlossen); <paramref name="facing"/> zeigt im Plan zur Wand, an der sie hängt.</summary>
    public static void Ladder(StructureContext c, int x, int y0, int y1, int z, int facing, LadderKind kind = LadderKind.Wood)
    {
        for (int y = y0; y <= y1; y++) c.Set(x, y, z, Ladders.Make(kind, c.WorldFacing(facing)));
    }

    /// <summary>
    /// Eine morsche Stelle im Boden: nur auf Gitterpunkten mit ungeradem x und z, damit jedes Loch vier heile Nachbarn hat und der
    /// Boden zusammenhängt (nichts schwebt, jeder Weg bleibt begehbar).
    /// </summary>
    public static bool Hole(StructureContext c, int x, int y, int z, double p) => (x & 1) != 0 && (z & 1) != 0 && c.Chance(p, x, y, z, 21);

    /// <summary>
    /// Ein Zwischenboden mit morschen Stellen, der immer zusammenhängt: die Zellen am Rand des Bodens (bis <paramref name="ledge"/> Schritte
    /// nach innen, über die vier Nachbarn gezählt) liegen immer; weiter innen liegt ein Brett nur mit der Wahrscheinlichkeit
    /// <paramref name="keep"/> und nur, wenn eine Zelle ein Stück näher am Rand schon liegt. So hängt jedes Brett über eine Kette von
    /// Brettern an der Wand, und nichts schwebt. Die Wand muss in Höhe <paramref name="y"/> um den Boden stehen (der Rand liegt an ihr).
    /// </summary>
    public static void Floor(StructureContext c, int x0, int z0, int x1, int z1, int y, int ledge, double keep, Func<int, int, bool> area,
        Func<int, int, ushort> pick, Func<int, int, bool>? skip = null)
    {
        bool inside(int x, int z) => x >= x0 && x <= x1 && z >= z0 && z <= z1 && area(x, z);
        var dist = new Dictionary<(int, int), int>();
        var queue = new Queue<(int, int)>();
        var steps = new (int, int)[] { (1, 0), (-1, 0), (0, 1), (0, -1) };
        for (int z = z0; z <= z1; z++)
        for (int x = x0; x <= x1; x++)
        {
            if (!inside(x, z)) continue;
            if (steps.Any(s => !inside(x + s.Item1, z + s.Item2)))
            {
                dist[(x, z)] = 0;
                queue.Enqueue((x, z));
            }
        }
        while (queue.Count > 0)
        {
            var (x, z) = queue.Dequeue();
            foreach (var (dx, dz) in steps)
            {
                var n = (x + dx, z + dz);
                if (!dist.ContainsKey(n) && inside(n.Item1, n.Item2))
                {
                    dist[n] = dist[(x, z)] + 1;
                    queue.Enqueue(n);
                }
            }
        }
        var kept = new HashSet<(int, int)>();
        foreach (var (cell, k) in dist.OrderBy(kv => kv.Value).ThenBy(kv => kv.Key.Item2).ThenBy(kv => kv.Key.Item1).Select(kv => (kv.Key, kv.Value)))
        {
            var (x, z) = cell;
            if (skip?.Invoke(x, z) == true) continue;
            bool near = steps.Any(s => dist.TryGetValue((x + s.Item1, z + s.Item2), out int dn) && dn == k - 1 && kept.Contains((x + s.Item1, z + s.Item2)));
            if (k < ledge || (near && c.Roll(x, y, z, 22) < keep))
            {
                kept.Add(cell);
                c.Set(x, y, z, pick(x, z));
            }
        }
    }

    // ---------------- Kraftteile mit richtiger Achse ----------------

    /// <summary>Plan-Achse (0 = x, 1 = z) in die Achse der Welt (0 = X, 1 = Z): ab einer Vierteldrehung vertauscht.</summary>
    public static int WorldAxis(StructureContext c, int planAxis) => (planAxis + c.Rotation) & 1;

    /// <summary>Eine waagerechte Achse entlang der Plan-Achse (0 = x, 1 = z).</summary>
    public static ushort Axle(StructureContext c, int planAxis) => PowerNet.Axle(WorldAxis(c, planAxis) == 0 ? 0 : 2);

    /// <summary>Plan-Blickrichtung (0 Norden, 1 Osten, 2 Süden, 3 Westen) zur Richtung des Kraftnetzes in der Welt (0 +X, 1 −X, 4 +Z, 5 −Z).</summary>
    public static int PowerDir(StructureContext c, int planFacing) => (c.WorldFacing(planFacing)) switch { 0 => 5, 1 => 0, 2 => 4, _ => 1 };

    /// <summary>Winkelgetriebe, das Plan-Richtung <paramref name="planFacing"/> (waagerecht) mit oben (<paramref name="up"/>) oder unten verbindet.</summary>
    public static ushort Gear(StructureContext c, int planFacing, bool up) => PowerNet.Gear(PowerDir(c, planFacing), up ? 2 : 3);

    // ---------------- Dekor aus der Wildnis ----------------

    /// <summary>Hängende Ranken an einer Mauerkante: an der Stelle (x, z) von y abwärts, <paramref name="len"/> Blöcke lang (nur in Luft).</summary>
    public static void Vines(StructureContext c, int x, int y, int z, int len)
    {
        for (int k = 0; k < len; k++) c.Set(x, y - k, z, BlockIds.Vine);
    }
}

/// <summary>
/// Bauwerke der Eisenzeit, die die Burg ausmachen: die Burgruine, die größte Ruine der Welt. Sie gehört zur Epoche Eisen und ist selten
/// (die kleineren Bauwerke dieser Epoche stehen in <c>IronAgeStructures</c>).
/// </summary>
public static class CastleStructures
{
    public static IEnumerable<StructureDef> Defs() => [Castle];

    private const ushort Stone = BlockIds.Stone, Granite = BlockIds.Granite, Limestone = BlockIds.Limestone;
    private const ushort Gravel = BlockIds.Gravel, Planks = BlockIds.Planks, Beam = BlockIds.LogPlaced, Air = BlockIds.Air;

    private static readonly ushort[] Boards = [Planks, Planks, BlockIds.PinePlanks];

    public static readonly StructureDef Castle = new("castle_ruin", "Burgruine", Epoch.Iron, 34, BuildCastle)
    {
        Weight = 0.4,
        MaxSlope = 4,
        Up = 20,
        Down = 7,
        About = "Eine verfallene Ringburg mit Torhaus, Türmen, Hof und Bergfried: auf den Mauern hängen noch Fackelhalter, im Keller stehen alte Truhen.",
    };

    // Plan: die Mauer liegt bei |x|, |z| = 26 bis 28, das Tor in der Südmauer (z = +27), der Bergfried im Norden des Hofs.
    private static void BuildCastle(StructureContext c)
    {
        c.Pad(-33, -33, 33, 33, clear: 20);
        Yard(c);
        Curtain(c);
        RoundTower(c, 27, -27, 5, full: 10, ruin: 0.10, floors: true);   // Nordost: fast heil
        RoundTower(c, -27, -27, 5, full: 8, ruin: 0.55, floors: false);  // Nordwest: halb eingefallen
        RoundTower(c, 27, 27, 5, full: 4, ruin: 0.75, floors: false);    // Südost: ein Stumpf
        Collapsed(c, -27, 27);                                           // Südwest: nur noch Schutt
        GateHouse(c);
        Keep(c);
        Well(c, -14, 12);
        Smithy(c);
        Stable(c);
        Furnish(c);
        c.Marker(0, 1, 0, MarkerKind.Center);
    }

    // ---------------- Hof ----------------

    private static void Yard(StructureContext c)
    {
        for (int z = -25; z <= 25; z++)
        for (int x = -25; x <= 25; x++)
        {
            double s = LateRuin.Smooth(c, x, z, 4, 11);
            if (s > 0.70) c.Set(x, 0, z, Gravel);
            else if (s > 0.62) c.Set(x, 0, z, BlockIds.Dirt);
            else if (c.Chance(0.012, x, 1, z)) c.Set(x, 1, z, BlockIds.LooseStones);
        }
        // der Weg vom Tor zum Bergfried: Kies, an den Rändern ausgefranst
        for (int z = -3; z <= 26; z++)
        for (int x = -2; x <= 2; x++)
            if (System.Math.Abs(x) <= 1 || c.Chance(0.45, x, 0, z)) c.Set(x, 0, z, Gravel);
    }

    // ---------------- Ringmauer ----------------

    /// <summary>Höhe der Ringmauer in dieser Säule (6 = heil). Stellen mit Leiter, der Wehrgang daneben und die Torgasse sind immer heil.</summary>
    private static int CurtainTop(StructureContext c, int x, int z, out double m)
    {
        bool ladder = (System.Math.Abs(System.Math.Abs(x) - 12) <= 2 && z >= 26) || (x >= 26 && System.Math.Abs(z + 10) <= 2);
        if (ladder) { m = 0; return 6; }
        double ruin = 0.18 + 0.5 * (28 - z) / 56.0; // im Süden (Tor) am besten erhalten, im Norden am schlechtesten
        return LateRuin.Decayed(c, x, z, 6, ruin, out m);
    }

    private static void Curtain(StructureContext c)
    {
        for (int z = -28; z <= 28; z++)
        for (int x = -28; x <= 28; x++)
        {
            int ring = System.Math.Max(System.Math.Abs(x), System.Math.Abs(z));
            if (ring < 26) continue;
            int top = CurtainTop(c, x, z, out double m);
            for (int y = 0; y <= top; y++) c.Set(x, y, z, LateRuin.Mix(c, x, y, z, Stone, Limestone, Granite));
            c.Foundation(x, z, Stone, 6);
            if (ring == 28 && top == 6 && m < 0.30)
            {
                // Brüstung außen mit Zinnen: ein hoher Block, dann Zahn und Lücke im Wechsel
                c.Set(x, 7, z, Stone);
                if (((x + z) & 1) == 0) c.Set(x, 8, z, Limestone);
            }
            bool corner = System.Math.Abs(x) > 20 && System.Math.Abs(z) > 20, gate = System.Math.Abs(x) <= 9 && z > 18;
            if (corner || gate) continue;
            // Ranken hängen an den heilen Außenseiten herab
            if (ring == 28 && top >= 5 && c.Chance(0.30, x, 12, z))
            {
                int ox = System.Math.Abs(x) == 28 ? System.Math.Sign(x) : 0, oz = ox == 0 ? System.Math.Sign(z) : 0;
                LateRuin.Vines(c, x + ox, top, z + oz, 2 + (int)(c.Roll(x, 13, z) * 4));
            }
            // Schutt am Fuß der Breschen, außen und innen
            if (top <= 2 && c.Chance(0.05, x, 14, z))
            {
                int inx = x == -ring ? 1 : x == ring ? -1 : 0, inz = z == -ring ? 1 : z == ring ? -1 : 0;
                LateRuin.Mound(c, x + 2 * inx, z + 2 * inz, 2, 3, Stone, Gravel);
            }
        }
        // drei Leitern innen zum Wehrgang
        LateRuin.Ladder(c, 12, 1, 7, 25, 2);  // Südmauer (die Wand liegt im Süden), rechts vom Tor
        LateRuin.Ladder(c, -12, 1, 7, 25, 2); // und links
        LateRuin.Ladder(c, 25, 1, 7, -10, 1); // Ostmauer
        // alte Fackelhalter an der Innenseite, nur wo die Mauer steht (einige sind erloschen)
        int[] at = [-20, -8, 8, 20];
        for (int i = 0; i < at.Length; i++)
        {
            if (CurtainTop(c, at[i], 26, out _) >= 4) c.Holder(at[i], 3, 25, 2, lit: i != 1);
            if (CurtainTop(c, -26, at[i], out _) >= 4) c.Holder(-25, 3, at[i], 3, lit: i % 2 == 0);
            if (CurtainTop(c, 26, at[i] + 2, out _) >= 4) c.Holder(25, 3, at[i] + 2, 1, lit: i == 0 || i == 3);
            if (CurtainTop(c, at[i], -26, out _) >= 4) c.Holder(at[i], 3, -25, 0, lit: i == 2);
        }
    }

    // ---------------- Türme ----------------

    /// <summary>
    /// Ein runder Eckturm mit Mittelpunkt (cx, cz): Ring (einen bis zwei Blöcke dick, damit er an den Flächen zusammenhängt), Boden und
    /// Zwischenböden aus Brettern, Leiter an der Wand, Tür zum Hof an der Seite, an der keine Mauer anstößt.
    /// </summary>
    private static void RoundTower(StructureContext c, int cx, int cz, int r, int full, double ruin, bool floors)
    {
        double inner = (r - 1.2) * (r - 1.2);
        int outer = r * r + r, ladderX = r - 2;
        for (int dz = -r; dz <= r; dz++)
        for (int dx = -r; dx <= r; dx++)
        {
            int d = dx * dx + dz * dz, x = cx + dx, z = cz + dz;
            if (d > outer) continue;
            c.Foundation(x, z, Stone, 6);
            if (d <= inner)
            {
                // Inneres: die Mauer, die hier durchlief, wird ausgeräumt; Boden aus Platten
                c.Box(x, 1, z, x, 12, z, Air);
                c.Set(x, 0, z, c.Roll(x, 0, z, 4) < 0.65 ? Stone : Limestone);
                continue;
            }
            int top = LateRuin.Decayed(c, x, z, full, ruin, out double m, 4);
            if (floors && dx > ladderX && System.Math.Abs(dz) <= 1) { top = full; m = 0; } // hinter der Leiter steht die Wand immer
            for (int y = 0; y <= top; y++) c.Set(x, y, z, LateRuin.Mix(c, x, y, z, Stone, Limestone, Granite));
            if (top < 9) c.Box(x, top + 1, z, x, 9, z, Air); // der Mauerrest darüber fällt mit dem Turm
            if (top == full && floors && m < 0.35)
            {
                c.Set(x, full + 1, z, Stone);
                if (((dx + dz) & 1) == 0) c.Set(x, full + 2, z, Limestone);
            }
        }
        if (floors)
        {
            for (int fy = 5; fy <= full; fy += 5)
            for (int dz = -r; dz <= r; dz++)
            for (int dx = -r; dx <= r; dx++)
            {
                if (dx * dx + dz * dz > inner) continue;
                if (dx == ladderX && dz == 0) continue; // Loch der Leiter
                if (fy < full && LateRuin.Hole(c, cx + dx, fy, cz + dz, 0.5)) continue; // morsche Stellen
                c.Set(cx + dx, fy, cz + dz, fy == full ? Stone : LateRuin.Pick(c, cx + dx, fy, cz + dz, Boards));
            }
            LateRuin.Ladder(c, cx + ladderX, 1, full + 1, cz, 1);
            c.Chest(cx - 3, 6, cz, rich: false);
            c.Marker(cx - 1, 1, cz + 1, MarkerKind.Spawn);
        }
        // Tür zum Hof: an der Seite, an der keine Mauer anstößt, zwei Blöcke tief durch den Ring
        int sx = cx > 0 ? -1 : 1, sz = cz > 0 ? -1 : 1;
        c.Box(cx + sx * 2, 1, cz + sz * 4, cx + sx * 2, 3, cz + sz * 5, Air);
        LateRuin.Mound(c, cx + sx * 6, cz + sz * 7, 2, 2, Stone, Gravel);
        if (!floors) LateRuin.Mound(c, cx, cz, 2, 3, Stone, Gravel); // Schutt im Inneren
    }

    private static void Collapsed(StructureContext c, int cx, int cz)
    {
        for (int dz = -6; dz <= 6; dz++)
        for (int dx = -6; dx <= 6; dx++)
            if (dx * dx + dz * dz <= 30) c.Foundation(cx + dx, cz + dz, Stone, 6);
        LateRuin.Mound(c, cx + 1, cz - 1, 4, 5, Stone, Gravel);
        LateRuin.Mound(c, cx + 5, cz - 5, 3, 4, Limestone, Gravel);
    }

    // ---------------- Torhaus ----------------

    private static void GateHouse(StructureContext c)
    {
        // Ostturm (bewohnbar): außen x 2..8, z 22..32, innen x 3..7, z 23..31; Boden y 0, Decke y 5, Plattform y 10
        for (int z = 22; z <= 32; z++)
        for (int x = 2; x <= 8; x++)
        {
            bool shell = x == 2 || x == 8 || z == 22 || z == 32;
            c.Foundation(x, z, Stone, 6);
            if (shell)
            {
                int top = x == 2 && z >= 24 && z <= 30 ? 11 : LateRuin.Decayed(c, x, z, 11, 0.16, out _, 7);
                for (int y = 0; y <= top; y++) c.Set(x, y, z, LateRuin.Mix(c, x, y, z, Stone, Limestone, Granite));
                if (top == 11)
                {
                    c.Set(x, 12, z, Stone);
                    if (((x + z) & 1) == 0) c.Set(x, 13, z, Limestone);
                }
            }
            else
            {
                c.Box(x, 1, z, x, 12, z, Air);
                c.Set(x, 0, z, Stone);
            }
        }
        for (int z = 23; z <= 31; z++)
        for (int x = 3; x <= 7; x++)
        {
            if (x == 7 && z == 25) continue; // Loch der Leiter
            if (!LateRuin.Hole(c, x, 5, z, 0.5)) c.Set(x, 5, z, LateRuin.Pick(c, x, 5, z, Boards));
            c.Set(x, 10, z, Stone);
        }
        LateRuin.Ladder(c, 7, 1, 11, 25, 1);
        c.Chest(7, 1, 29, rich: false);
        c.Marker(5, 1, 27, MarkerKind.Spawn);
        c.Box(2, 1, 27, 2, 3, 28, Air); // Eingang vom Durchgang in den Wachraum
        foreach (int z in new[] { 25, 29 }) { c.Clear(8, 3, z); c.Clear(8, 8, z); } // Schießscharten

        // Westturm: eingestürzt, ein Haufen mit Mauerstumpf
        for (int z = 22; z <= 32; z++)
        for (int x = -8; x <= -2; x++)
        {
            bool shell = x == -8 || x == -2 || z == 22 || z == 32;
            c.Foundation(x, z, Stone, 6);
            int top = shell ? (x == -2 ? System.Math.Max(5, LateRuin.Decayed(c, x, z, 7, 0.72, out _, 8)) : LateRuin.Decayed(c, x, z, 7, 0.72, out _, 8)) : 0;
            for (int y = 0; y <= top; y++) c.Set(x, y, z, LateRuin.Mix(c, x, y, z, Stone, Limestone, Granite));
            if (!shell)
            {
                c.Box(x, 1, z, x, 9, z, Air);
                c.Set(x, 0, z, Stone);
            }
        }
        LateRuin.Mound(c, -5, 27, 2, 4, Stone, Gravel);
        LateRuin.Mound(c, -6, 30, 1, 3, Limestone, Gravel);

        // Durchgang: drei breit, vier hoch, Bodenplatten aus Kies, Gewölbe stückweise
        c.Box(-1, 1, 22, 1, 4, 32, Air);
        c.Box(-1, 0, 22, 1, 0, 32, Gravel);
        c.Box(0, 5, 26, 0, 6, 28, Air); // das Loch im Gewölbe: die Mauer darüber ist durchbrochen
        c.Box(-1, 5, 23, 1, 5, 25, Stone);
        c.Box(-1, 5, 29, 1, 5, 31, Stone);
        foreach (int z in new[] { 24, 30 })
        {
            c.Holder(1, 3, z, 1, lit: z == 24);
            c.Holder(-1, 3, z, 3, lit: z == 30);
        }
    }

    // ---------------- Bergfried ----------------

    /// <summary>Höhe der Keller- und Erdgeschosswände des Bergfrieds (nie unter 6: das Obergeschoss hat immer einen Boden, an dem es hängt).</summary>
    private static int KeepTop(StructureContext c, int x, int z, out double m)
    {
        if (x >= 5 && z >= -9 && z <= -7) { m = 0; return 12; } // hinter der Leiter
        return System.Math.Max(6, LateRuin.Decayed(c, x, z, 12, 0.42, out m, 9));
    }

    private static void Keep(StructureContext c)
    {
        // Wände von y = −7 bis 12 (zwei Blöcke dick), Keller darunter, Boden über dem Keller aus Brettern
        for (int z = -16; z <= -4; z++)
        for (int x = -6; x <= 6; x++)
        {
            bool shell = x <= -5 || x >= 5 || z <= -15 || z >= -5;
            if (shell)
            {
                int top = KeepTop(c, x, z, out _);
                for (int y = -7; y <= top; y++) c.Set(x, y, z, LateRuin.Mix(c, x, y, z, Stone, Limestone, Granite));
                if (top == 12 && (x == -6 || x == 6 || z == -16 || z == -4))
                {
                    c.Set(x, 13, z, Stone);
                    if (((x + z) & 1) == 0) c.Set(x, 14, z, Limestone);
                }
            }
            else
            {
                c.Box(x, -5, z, x, 12, z, Air);
                c.Box(x, -7, z, x, -6, z, Stone);
            }
        }
        // Zwischendecken: Erdgeschossboden (über dem Keller) und Boden des Obergeschosses, mit Balken und morschen Stellen
        for (int z = -14; z <= -6; z++)
        for (int x = -4; x <= 4; x++)
        {
            if (x == 4 && z == -8) continue; // Loch der Leiter
            if (!LateRuin.Hole(c, x, 0, z, 0.30)) c.Set(x, 0, z, LateRuin.Pick(c, x, 0, z, Boards));
            if (!LateRuin.Hole(c, x, 6, z, 0.45)) c.Set(x, 6, z, (z & 1) == 0 ? Beam : LateRuin.Pick(c, x, 6, z, Boards));
        }
        // vom Dach nur noch Sparren, wo die Wand daneben steht, und ein Bretterstück an der Leiter
        for (int z = -14; z <= -6; z++)
            if (z % 3 == 0 && (KeepTop(c, -5, z, out _) == 12 || KeepTop(c, 5, z, out _) == 12)) c.Box(-4, 12, z, 4, 12, z, Beam);
        c.Box(2, 12, -8, 3, 12, -7, Planks);
        // Keller: Raum durch eine Wand mit Durchgang geteilt
        c.Box(0, -5, -14, 0, -1, -6, Stone);
        c.Box(0, -5, -11, 0, -3, -9, Air);
        // Leiter vom Keller bis aufs Dach, an der Ostwand
        LateRuin.Ladder(c, 4, -5, 13, -8, 1);
        // Eingang im Süden und Schießscharten
        c.Box(-1, 1, -5, 1, 3, -4, Air);
        c.Box(-1, 0, -5, 1, 0, -4, Gravel);
        foreach (int x in new[] { -4, -2, 2, 4 })
        {
            c.Box(x, 3, -16, x, 4, -15, Air);
            c.Box(x, 9, -16, x, 10, -15, Air);
        }
        foreach (int x in new[] { -4, 4 }) c.Box(x, 9, -5, x, 10, -4, Air);
        foreach (int z in new[] { -14, -10, -6 })
        {
            c.Box(-6, 3, z, -5, 4, z, Air);
            c.Box(5, 3, z, 6, 4, z, Air);
            c.Box(-6, 9, z, -5, 10, z, Air);
        }
        // Truhen: Keller (eine reiche), Obergeschoss
        c.Chest(-4, -5, -14, rich: true);
        c.Chest(-4, -5, -6, rich: false);
        c.Chest(4, -5, -14, rich: false);
        c.Chest(-4, 7, -14, rich: false);
        // Fässer, Vorratsgefäße und eine kalte Feuerstelle
        c.Set(-4, -5, -10, BlockIds.Barrel);
        c.Set(-4, -5, -9, BlockIds.Barrel);
        c.Set(4, -5, -6, BlockIds.Barrel);
        c.Set(-3, -5, -14, BlockIds.Vessel);
        c.Set(3, -5, -14, BlockIds.Vessel);
        c.Set(4, 1, -13, BlockIds.Barrel);
        c.Set(-4, 1, -13, BlockIds.Barrel);
        c.Set(-4, 1, -7, BlockIds.Campfire);
        // Marken: im Keller, im Erdgeschoss und im Obergeschoss bleibt es dunkel
        c.Marker(-2, -5, -10, MarkerKind.Spawn);
        c.Marker(2, -5, -11, MarkerKind.Spawn);
        c.Marker(-2, -5, -7, MarkerKind.Spawn);
        c.Marker(0, 1, -12, MarkerKind.Spawn);
        c.Marker(-4, 1, -10, MarkerKind.Spawn);
        c.Marker(0, 7, -10, MarkerKind.Spawn);
        c.Marker(0, 7, -13, MarkerKind.Spawn);
        // Halter beidseits der Tür (außen): der Bergfried-Eingang liegt im Hof
        c.Holder(-2, 2, -3, 0, lit: true);
        c.Holder(2, 2, -3, 0, lit: false);
    }

    // ---------------- Hof: Brunnen, Schmiede, Stall ----------------

    private static void Well(StructureContext c, int cx, int cz)
    {
        c.Box(cx - 1, -6, cz - 1, cx + 1, 1, cz + 1, Stone);
        c.Box(cx, -5, cz, cx, -1, cz, BlockIds.Water);
        c.Box(cx, 0, cz, cx, 1, cz, Air);
        for (int i = 0; i < 4; i++) c.SetChance(0.5, cx - 1 + (i & 1) * 2, 2, cz - 1 + (i >> 1) * 2, Limestone);
    }

    /// <summary>Ein offener Schuppen: vier Pfosten, ein Rahmen aus Balken und Reste der Latten dazwischen.</summary>
    private static void Shed(StructureContext c, int x0, int z0, int x1, int z1)
    {
        foreach (int z in new[] { z0, z1 })
        foreach (int x in new[] { x0, x1 })
            c.Box(x, 1, z, x, 3, z, Beam);
        c.Box(x0, 4, z0, x1, 4, z0, Beam);
        c.Box(x0, 4, z1, x1, 4, z1, Beam);
        c.Box(x0, 4, z0, x0, 4, z1, Beam);
        c.Box(x1, 4, z0, x1, 4, z1, Beam);
        for (int z = z0 + 1; z < z1; z += 2)
            if (c.Chance(0.6, x0, 4, z)) c.Box(x0 + 1, 4, z, x1 - 1, 4, z, Pick(c, x0, z));
    }

    private static ushort Pick(StructureContext c, int x, int z) => LateRuin.Pick(c, x, 4, z, Boards);

    private static void Smithy(StructureContext c)
    {
        Shed(c, 19, 8, 24, 16);
        c.Set(22, 1, 12, Anvils.Make(Anvils.Iron, c.WorldFacing(1)));
        c.Set(23, 1, 10, BlockIds.Forge);
        c.Set(23, 1, 15, BlockIds.Barrel);
        c.Set(20, 1, 9, BlockIds.Barrel);
    }

    private static void Stable(StructureContext c)
    {
        Shed(c, -24, 6, -19, 14);
        foreach (int z in new[] { 7, 10, 13 }) c.Set(-25, 1, z, BlockIds.Trough);
    }

    private static void Furnish(StructureContext c)
    {
        // ein halb umgestürzter Marktstand und Fässer im Hof
        c.Box(8, 1, 14, 8, 2, 14, Beam);
        c.Box(12, 1, 14, 12, 2, 14, Beam);
        c.Box(8, 3, 14, 12, 3, 14, Planks);
        c.Set(10, 1, 14, BlockIds.Barrel);
        c.Set(6, 1, -1, BlockIds.Barrel);
        c.Set(-7, 1, 3, BlockIds.Vessel);
    }
}

using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Handbohrer (Eisenzeit): ein Dreibein aus Holz, einen Block hoch, die Köpfe der Beine mit Seil um einen eisernen Führungsring gebunden; davor
/// die Kernkiste mit vier Rinnen. Das steht still und kommt ins Chunk-Netz. Stange, Quergriff, Bohrkopf, die Verlängerungsstangen und die
/// Scheiben des Kerns zeichnet das Spiel (<c>DrillRenderer</c>) aus <see cref="DrillString"/>, <see cref="DrillSpares"/> und
/// <see cref="DrillCoreMesh"/>. Gebaut mit der Kiste nach Süden (+Z), Maße in Blockpixeln.
/// </summary>
public static partial class Models
{
    /// <summary>Achse der Bohrstange im Block; dahinter das eine Bein, davor die beiden anderen.</summary>
    private const float DrillAxisX = 8, DrillAxisZ = 5.6f;

    /// <summary>Wo die Bohrstange in einem Bohrer mit dieser Blickrichtung steht (Blockpixel ab der Ecke).</summary>
    public static (float X, float Z) DrillAxis(int facing)
    {
        var at = StoveTurn(facing, [new(DrillAxisX - 1, 0, DrillAxisZ - 1, DrillAxisX + 1, 1, DrillAxisZ + 1, 0)])[0];
        return ((at.X0 + at.X1) / 2, (at.Z0 + at.Z1) / 2);
    }

    /// <summary>Höhe des Quergriffs ganz oben und so weit sinkt er je Block Tiefe. Die Muffen der Stange sitzen im selben Abstand.</summary>
    public const float DrillGripTop = 30.5f, DrillStroke = 12;

    private const float DrillGripHalf = 5.5f, DrillRodRadius = 0.72f;

    private static int DrTile(int k) => Prospecting.TileOf(Prospecting.DrillTiles + k);

    private static IReadOnlyList<ModelBox>? DrillBlock(ushort id)
    {
        if (!Prospecting.IsDrill(id)) return null;
        if (Prospecting.IsDrillTop(id)) return []; // dort bewegt sich nur, was das Spiel zeichnet
        var l = new List<ModelBox>();
        DrillTripod(l);
        DrillBox(l);
        return StoveTurn(Modern.FacingOf(id), l);
    }

    /// <summary>
    /// Achteckiger Stab oder Ring wie <see cref="SteamRound"/>, aber auch dünn ein sauberes Achteck aus vier Quadern: Die Stange steht einem
    /// beim Drehen dicht vor den Augen.
    /// </summary>
    private static void DrillRound(List<ModelBox> l, int axis, float a0, float a1, float cu, float cv, float r, int tile, int end = -1)
    {
        float s = 0.4142f * r;
        foreach (var (hu, hv, turn) in ((float, float, float)[])[(r, s, 0), (s, r, 0), (r, s, 45), (r, s, -45)])
            l.Add(axis == 0
                ? new(a0, cu - hu, cv - hv, a1, cu + hu, cv + hv, tile, end, RotX: turn, Ox: a0, Oy: cu, Oz: cv)
                : new(cu - hu, a0, cv - hv, cu + hu, a1, cv + hv, tile, end, RotY: turn, Ox: cu, Oy: a0, Oz: cv));
    }

    // ---------------- Dreibein ----------------

    /// <summary>Ein runder Stab von (<paramref name="ax"/>, …) nach (<paramref name="bx"/>, …).</summary>
    private static void DrillPole(List<ModelBox> l, float ax, float ay, float az, float bx, float by, float bz, float r, int tile, int end = -1)
    {
        float dx = bx - ax, dy = by - ay, dz = bz - az, length = MathF.Sqrt(dx * dx + dy * dy + dz * dz);
        float tilt = MathF.Acos(dy / length) * 180 / MathF.PI, turn = MathF.Atan2(dx, dz) * 180 / MathF.PI;
        l.Add(new(ax - r, ay, az - r, ax + r, ay + length, az + r, tile, end, RotX: tilt, RotY: turn, Ox: ax, Oy: ay, Oz: az));
    }

    private static void DrillTripod(List<ModelBox> l)
    {
        int wood = DrTile(Prospecting.DrillWood), end = DrTile(Prospecting.DrillWoodEnd), iron = DrTile(Prospecting.DrillIron), rope = DrTile(Prospecting.DrillRope);
        (float X, float Z, float TopX, float TopZ)[] legs = [(8, 0.9f, 8, 4), (1.3f, 8, 6.7f, 6.5f), (14.7f, 8, 9.3f, 6.5f)];
        foreach (var (x, z, tx, tz) in legs)
        {
            DrillPole(l, x, 0.1f, z, tx, 13.3f, tz, 0.75f, wood, end);
            // eiserne Schuhe, damit das Holz nicht im Schlamm steht
            float up = 0.14f;
            DrillPole(l, x, 0, z, x + (tx - x) * up, 13.3f * up, z + (tz - z) * up, 0.95f, iron);
        }
        // Führung der Stange: Ring mit zwei Laschen, darunter drei Lagen Seil um die Köpfe der Beine
        DrillRound(l, 1, 13.4f, 14.9f, DrillAxisX, DrillAxisZ, 2.5f, iron);
        DrillRound(l, 1, 14.9f, 15.5f, DrillAxisX, DrillAxisZ, 1.5f, DrTile(Prospecting.DrillBright));
        for (int i = 0; i < 3; i++) DrillRound(l, 1, 10.4f + i, 11.35f + i, DrillAxisX, DrillAxisZ, 2.95f - i * 0.14f, rope);
        l.Add(new(9.9f, 8.6f, 7.4f, 10.4f, 11, 7.9f, rope, RotZ: 12, Ox: 10.1f, Oy: 11, Oz: 7.6f)); // loses Ende
        // Bohrschlamm um das Loch
        l.Add(new(5.6f, 0, 3.4f, 10.4f, 0.45f, 7.6f, DrTile(Prospecting.DrillMud), RotY: 14, Ox: DrillAxisX, Oy: 0, Oz: DrillAxisZ));
        l.Add(new(6.3f, 0, 2.9f, 10.1f, 0.85f, 7.2f, DrTile(Prospecting.DrillMud), RotY: -31, Ox: DrillAxisX, Oy: 0, Oz: DrillAxisZ));
    }

    // ---------------- Kernkiste ----------------

    /// <summary>Rinnen der Kiste und Scheiben je Rinne; zusammen reicht das für die größte Tiefe.</summary>
    public const int DrillLanes = 4, DrillPerLane = (Prospecting.MaxDrillReach + DrillLanes - 1) / DrillLanes;

    /// <summary>Die Kiste liegt hinten höher, damit man von vorn hineinsieht (Grad), gedreht um ihre Vorderkante.</summary>
    private const float DrillBoxTilt = 16, DrillBoxFront = 15.4f, DrillBoxBack = 8.9f, DrillBoxFloor = 0.5f, DrillBoxRim = 1.5f;

    private const float DrillLaneX = 1.45f, DrillSlice = 13.08f / DrillPerLane, DrillLaneStep = 1.52f, DrillLaneZ = 10.12f, DrillCoreRadius = 0.6f;

    private static void DrillBox(List<ModelBox> l)
    {
        int board = DrTile(Prospecting.DrillTray), end = DrTile(Prospecting.DrillWoodEnd), iron = DrTile(Prospecting.DrillIron);
        ModelBox Part(float x0, float y0, float z0, float x1, float y1, float z1, int tile, int stub = -1, int grain = 0) =>
            new(x0, y0, z0, x1, y1, z1, tile, stub, RotX: DrillBoxTilt, Ox: 8, Oy: 0.1f, Oz: DrillBoxFront, Grain: grain);
        l.Add(Part(0.9f, 0.1f, DrillBoxBack, 15.1f, DrillBoxFloor, DrillBoxFront, board, end));
        l.Add(Part(0.8f, 0.1f, DrillBoxFront - 0.35f, 15.2f, DrillBoxRim, DrillBoxFront, board, end));
        l.Add(Part(0.8f, 0.1f, DrillBoxBack, 15.2f, DrillBoxRim, DrillBoxBack + 0.35f, board, end));
        for (int i = 1; i < DrillLanes; i++)
            l.Add(Part(1.2f, DrillBoxFloor, DrillLaneZ + (i - 0.5f) * DrillLaneStep - 0.1f, 14.8f, 1.15f, DrillLaneZ + (i - 0.5f) * DrillLaneStep + 0.1f, board, end));
        foreach (float x in (float[])[0.75f, 14.8f])
            l.Add(Part(x, 0.1f, DrillBoxBack + 0.05f, x + 0.45f, DrillBoxRim + 0.12f, DrillBoxFront - 0.05f, iron, grain: 2));
        // zwei Füße unter der hohen Kante
        foreach (float x in (float[])[2, 13]) l.Add(new(x, 0, 9.4f, x + 1, 1.75f, 10.2f, board, end));
    }

    /// <summary>Mitte der Scheibe <paramref name="i"/> (0 ist die oberste Schicht): hinten links beginnt die erste Rinne, wie eine Zeile Schrift.</summary>
    private static (float X, float Y, float Z) DrillSliceAt(int i)
    {
        float x = DrillLaneX + (i % DrillPerLane + 0.5f) * DrillSlice, y = DrillBoxFloor + DrillCoreRadius - 0.1f, z = DrillLaneZ + i / DrillPerLane * DrillLaneStep - DrillBoxFront;
        float s = MathF.Sin(DrillBoxTilt * MathF.PI / 180), c = MathF.Cos(DrillBoxTilt * MathF.PI / 180);
        return (x, 0.1f + y * c - z * s, DrillBoxFront + y * s + z * c);
    }

    /// <summary>
    /// Die Scheiben des Kerns in der Kiste, eine je Block, mit den echten Kacheln; wo ein Hohlraum oder Wasser war, bleibt eine Lücke. Die
    /// Kacheln sind verkleinert, sonst zeigte eine Scheibe nur vier Bildpunkte und vom Erz nichts.
    /// </summary>
    public static MeshData DrillCoreMesh(IReadOnlyList<ushort> layers, int facing, float sky, float block)
    {
        const float shrink = 6;
        var l = new List<ModelBox>();
        for (int i = 0; i < layers.Count && i < DrillLanes * DrillPerLane; i++)
        {
            if (Prospecting.IsHollow(layers[i])) continue;
            var (x, y, z) = DrillSliceAt(i);
            // Die Nachbarscheiben sind nie bündig: jede zweite ist einen Hauch dünner, so sieht man, wo eine aufhört
            float r = DrillCoreRadius * ((i & 1) == 0 ? 1 : 0.95f), half = DrillSlice / 2 - 0.02f;
            int tile = BlockRegistry.Get(layers[i]).TileSide;
            foreach (float turn in (float[])[0, 45])
            {
                float k = turn == 0 ? 1 : 0.93f;
                l.Add(new(x - half * k, y - r * k, z - r * k, x + half * k, y + r * k, z + r * k, tile, RotX: DrillBoxTilt + turn, Ox: x, Oy: y, Oz: z,
                    Du: i * 0.13f, Dv: i * 0.29f));
            }
        }
        var m = new MeshData();
        Emit(m, StoveTurn(facing, l), 0, 0, 0, sky, block);
        for (int i = 0; i < m.Uvs.Count; i++) m.Uvs[i] *= shrink;
        return m;
    }

    // ---------------- Stange ----------------

    /// <summary>
    /// Stange mit Quergriff um ihre Achse, der Griff in Höhe 0. Steckt noch nichts im Boden (<paramref name="hanging"/>), sieht man ihr unteres
    /// Ende mit dem Bohrkopf <paramref name="bit"/> (0: nur das leere Gewinde), sonst geht sie in den Boden hinein.
    /// </summary>
    public static IReadOnlyList<ModelBox> DrillString(ushort bit, bool hanging)
    {
        int iron = DrTile(Prospecting.DrillIron), bright = DrTile(Prospecting.DrillBright), grip = DrTile(Prospecting.DrillGrip), thread = DrTile(Prospecting.DrillThread);
        var l = new List<ModelBox>();
        // Quergriff: gedrechseltes Holz in einer eisernen Klemme, an den Enden Zwingen
        DrillRound(l, 0, -DrillGripHalf, DrillGripHalf, 0, 0, 0.8f, grip, DrTile(Prospecting.DrillWoodEnd));
        foreach (int s in (int[])[-1, 1])
        {
            float a = s * (DrillGripHalf - 0.25f), b = s * (DrillGripHalf - 0.95f);
            DrillRound(l, 0, MathF.Min(a, b), MathF.Max(a, b), 0, 0, 0.98f, iron);
        }
        l.Add(new(-1.35f, -1.3f, -1.25f, 1.35f, 1.3f, 1.25f, iron));
        l.Add(new(-0.45f, -0.45f, 1.25f, 0.45f, 0.45f, 1.75f, bright)); // Klemmschraube
        DrillRound(l, 1, 1.3f, 2.6f, 0, 0, DrillRodRadius, bright);
        DrillRound(l, 1, 2.6f, 3.2f, 0, 0, 1.05f, iron);
        float low = hanging ? -(DrillGripTop - 4.6f) : -(DrillGripTop + 6);
        DrillRound(l, 1, low, -1.3f, 0, 0, DrillRodRadius, bright);
        for (float y = -DrillStroke / 2; y - 0.9f > low + 1; y -= DrillStroke) DrillRound(l, 1, y - 0.9f, y + 0.9f, 0, 0, 1.12f, iron);
        if (!hanging) return Separate(l);
        DrillRound(l, 1, low - 0.9f, low, 0, 0, 0.55f, thread);
        if (bit != 0) DrillCrown(l, 0, low - 3.4f, 0, 1, bit);
        return Separate(l);
    }

    /// <summary>Bohrkopf, die Krone unten bei <paramref name="y"/>: eine Hülse mit vier Zähnen, darüber der Hals mit dem Gewinde innen.</summary>
    private static void DrillCrown(List<ModelBox> l, float x, float y, float z, float k, ushort bit)
    {
        int body = DrTile(bit == ItemIds.SteelDrillBit ? Prospecting.DrillSteel : Prospecting.DrillIron), edge = DrTile(Prospecting.DrillBright);
        DrillRound(l, 1, y + 1 * k, y + 2.4f * k, x, z, 1.45f * k, body);
        DrillRound(l, 1, y + 2.4f * k, y + 3.4f * k, x, z, 1.05f * k, body);
        for (int i = 0; i < 4; i++)
            l.Add(new(x - 0.42f * k, y, z + 0.62f * k, x + 0.42f * k, y + 1.3f * k, z + 1.5f * k, edge, RotY: i * 90 + 20, Ox: x, Oy: y, Oz: z));
    }

    /// <summary>Verlängerungsstangen, die noch nicht im Loch stecken: Sie lehnen hinten am Dreibein, links und rechts vom hinteren Bein.</summary>
    public static IReadOnlyList<ModelBox> DrillSpares(int count, int facing)
    {
        var l = new List<ModelBox>();
        for (int i = 0; i < count; i++)
        {
            var (x, z, tx, tz) = i < 2 ? (2.4f + 2.3f * i, 3.6f - 2.1f * i, 4.8f + 1.5f * i, 4.4f - 1.8f * i) : (13.6f - 2.3f * (i - 2), 3.6f - 2.1f * (i - 2), 11.2f - 1.5f * (i - 2), 4.4f - 1.8f * (i - 2));
            DrillPole(l, x, 0.1f, z, tx, 14.2f, tz, 0.5f, DrTile(Prospecting.DrillBright));
            foreach (float at in (float[])[0.02f, 0.9f])
                DrillPole(l, x + (tx - x) * at, 0.1f + 14.1f * at, z + (tz - z) * at, x + (tx - x) * (at + 0.09f), 0.1f + 14.1f * (at + 0.09f), z + (tz - z) * (at + 0.09f),
                    0.78f, DrTile(Prospecting.DrillIron));
        }
        return StoveTurn(facing, l);
    }

    // ---------------- In der Hand ----------------

    private static readonly Dictionary<ushort, IReadOnlyList<ModelBox>> DrillItemCache = new();

    private static IReadOnlyList<ModelBox>? DrillItem(ushort id)
    {
        lock (Lock)
        {
            if (DrillItemCache.TryGetValue(id, out var cached)) return cached;
            var l = new List<ModelBox>();
            if (Prospecting.IsDrill(id))
            {
                // das ganze Gerät, die Stange tief eingesteckt
                DrillTripod(l);
                DrillBox(l);
                l.AddRange(DrillString(0, hanging: false).Select(b => b with
                {
                    X0 = b.X0 + DrillAxisX, X1 = b.X1 + DrillAxisX, Ox = b.Ox + DrillAxisX, Z0 = b.Z0 + DrillAxisZ, Z1 = b.Z1 + DrillAxisZ, Oz = b.Oz + DrillAxisZ,
                    Y0 = MathF.Max(0.2f, b.Y0 + 20), Y1 = MathF.Max(0.3f, b.Y1 + 20), Oy = b.Oy + 20,
                }).Where(b => b.Y1 > 0.5f));
                l = [.. l.Select(b => DrillShrunk(b, 0.68f))];
            }
            else if (Prospecting.BitOf(id) is not null) DrillBitItem(l, id);
            else if (id == ItemIds.DrillRod) DrillRodItem(l);
            else if (id == ItemIds.DrillCore) DrillCoreItem(l);
            else return null;
            return DrillItemCache[id] = Separate(l);
        }
    }

    /// <summary>Verkleinert um die Mitte des Bodens.</summary>
    private static ModelBox DrillShrunk(ModelBox b, float k) => b with
    {
        X0 = 8 + (b.X0 - 8) * k, X1 = 8 + (b.X1 - 8) * k, Ox = 8 + (b.Ox - 8) * k, Y0 = b.Y0 * k, Y1 = b.Y1 * k, Oy = b.Oy * k,
        Z0 = 8 + (b.Z0 - 8) * k, Z1 = 8 + (b.Z1 - 8) * k, Oz = 8 + (b.Oz - 8) * k,
    };

    /// <summary>Der Bohrkopf mit den Zähnen nach oben, so sieht man in der Faust, was er ist.</summary>
    private static void DrillBitItem(List<ModelBox> l, ushort id)
    {
        int body = DrTile(id == ItemIds.SteelDrillBit ? Prospecting.DrillSteel : Prospecting.DrillIron), edge = DrTile(Prospecting.DrillBright);
        DrillRound(l, 1, 0.4f, 3.6f, 8, 8, 1.7f, DrTile(Prospecting.DrillThread));
        DrillRound(l, 1, 3.4f, 5, 8, 8, 2.6f, edge);
        DrillRound(l, 1, 4.8f, 12, 8, 8, 3.3f, body);
        // Wendel um die Hülse, die den Schlamm nach oben bringt
        for (int i = 0; i < 12; i++)
            l.Add(new(7, 5.3f + i * 0.46f, 10.9f, 9, 6.1f + i * 0.46f, 12, edge, RotY: i * 45, Ox: 8, Oy: 0, Oz: 8));
        // Krone: sechs Zähne mit Lücken dazwischen um die hohle Mitte
        for (int i = 0; i < 6; i++)
            l.Add(new(7.35f, 11.8f, 9.7f, 8.65f, 15.4f, 11.4f, edge, RotY: i * 60 + 12, Ox: 8, Oy: 0, Oz: 8));
        DrillRound(l, 1, 11.9f, 12.4f, 8, 8, 2, DrTile(Prospecting.DrillMud));
    }

    private static void DrillRodItem(List<ModelBox> l)
    {
        int iron = DrTile(Prospecting.DrillIron), bright = DrTile(Prospecting.DrillBright);
        DrillRound(l, 1, 1, 13.4f, 8, 8, 1.15f, bright);
        DrillRound(l, 1, 0.2f, 3.4f, 8, 8, 1.8f, iron);
        DrillRound(l, 1, 11.6f, 13.6f, 8, 8, 1.6f, iron);
        DrillRound(l, 1, 13.6f, 15.8f, 8, 8, 0.95f, DrTile(Prospecting.DrillThread));
    }

    /// <summary>Ein Stück Kern aus Scheiben verschiedener Gesteine, eine davon Erz, an beiden Enden mit Seil gebunden.</summary>
    private static void DrillCoreItem(List<ModelBox> l)
    {
        (float Long, int Tile)[] parts =
        [
            (2.2f, BlockRegistry.Get(Soil.Dirt(Soil.DefaultTier)).TileSide), (2.4f, BlockRegistry.TileSandstone), (3.2f, BlockRegistry.TileStone),
            (3.4f, BlockRegistry.Get(BlockIds.IronOre).TileSide), (3.2f, BlockRegistry.TileSlate),
        ];
        float x = 0.8f;
        for (int i = 0; i < parts.Length; i++)
        {
            DrillRound(l, 0, x, x + parts[i].Long - 0.08f, 8, 8, i % 2 == 0 ? 2.6f : 2.5f, parts[i].Tile);
            x += parts[i].Long;
        }
        foreach (float at in (float[])[2.1f, 12.4f]) DrillRound(l, 0, at, at + 1, 8, 8, 2.85f, DrTile(Prospecting.DrillRope));
    }
}

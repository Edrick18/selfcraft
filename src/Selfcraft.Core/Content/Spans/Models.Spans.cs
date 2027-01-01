using Selfcraft.Core.Content;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

// Paket Spans: Blöcke und Gegenstände. Gerichtete Blöcke sind um die Blockmitte gebaut, lokales +Z zeigt in ihre Richtung. Was gespannt ist, steht in Models.Spans.Strung.cs
public static partial class Models
{
    private const int SpWood = BlockRegistry.TileBarrelSide, SpEnd = BlockRegistry.TileBarrelTop;

    private static int SpIron => SpanPack.Tile(SpanPack.Forged);
    private static int SpHemp => SpanPack.Tile(SpanPack.Hemp);
    private static int SpSteel => SpanPack.Tile(SpanPack.SteelRopeTile);
    private static int SpPaint => SpanPack.Tile(SpanPack.Paint);

    private static readonly Dictionary<ushort, IReadOnlyList<ModelBox>> SpBlocks = new(), SpItems = new();

    public static IReadOnlyList<ModelBox>? SpanBlock(ushort id)
    {
        lock (SpBlocks)
        {
            if (SpBlocks.TryGetValue(id, out var known)) return known;
            var l = SpBlockLocal(id);
            if (l is null) return null;
            int dir = SpanIds.FacingBase(id) == 0 ? 4 : PowerNet.FacingDir(SpanIds.Facing(id));
            return SpBlocks[id] = Separate([.. l.Select(b => Lay(b, dir))]);
        }
    }

    private static List<ModelBox>? SpBlockLocal(ushort id) => SpanIds.ItemOf(id) switch
    {
        SpanIds.Post => SpPost(),
        SpanIds.IronPost => SpIronPost(),
        SpanIds.Hinge => SpHinge(),
        SpanIds.Pulley => SpPulley(),
        SpanIds.Winch => SpWinchFrame(),
        SpanIds.Support => SpSupport(),
        SpanIds.SteelSupport => SpSteelSupport(),
        SpanIds.Drive => SpStation(true),
        SpanIds.Turn => SpStation(false),
        _ => null,
    };

    /// <summary>Ein Block des Pakets als Gegenstand: mit dem, was sonst das Spiel daran bewegt.</summary>
    private static IReadOnlyList<ModelBox>? SpanBlockItem(ushort id)
    {
        if (SpBlockLocal(id) is not { } l) return null;
        if (id == SpanIds.Winch) l.AddRange(SpDrum());
        if (SpanIds.HasShaft(id)) l.AddRange(SpShaft(id == SpanIds.Drive).Select(b => id == SpanIds.Drive ? SpFlip(b) : b));
        if (SpanIds.IsStation(id)) l.AddRange(SpSheave().Select(b => SpMove(b, 0, 4, 32)));
        return Separate([.. l.Select(b => Lay(b, id == SpanIds.Winch ? 5 : 1))]);
    }

    private static ModelBox SpMove(ModelBox b, float x, float y, float z) =>
        b with { X0 = b.X0 + x, X1 = b.X1 + x, Ox = b.Ox + x, Y0 = b.Y0 + y, Y1 = b.Y1 + y, Oy = b.Oy + y, Z0 = b.Z0 + z, Z1 = b.Z1 + z, Oz = b.Oz + z };

    /// <summary>Um die Hochachse umgedreht.</summary>
    private static ModelBox SpFlip(ModelBox b) => SpMove(Lay(b, 5), -8, -8, -8);

    /// <summary>Stab von a nach b mit quadratischem Querschnitt, in beliebiger Kachel.</summary>
    private static ModelBox SpRod(float ax, float ay, float az, float bx, float by, float bz, float t, int tile, int end = -1)
    {
        float dx = bx - ax, dy = by - ay, dz = bz - az, h = t / 2;
        // in einer der beiden senkrechten Ebenen genügt eine Drehung, nur so lässt er sich danach in jede Richtung legen
        if (dx == 0 && dz < 0 || dz == 0 && dx < 0) return SpRod(bx, by, bz, ax, ay, az, t, tile, end);
        if (dz == 0 && dx > 0) return new(ax, ay - h, az - h, ax + MathF.Sqrt(dx * dx + dy * dy), ay + h, az + h, tile, end, RotZ: MathF.Atan2(dy, dx) * 180 / MathF.PI, Ox: ax, Oy: ay, Oz: az, Grain: 0);
        float up = MathF.Atan2(dy, MathF.Sqrt(dx * dx + dz * dz)) * 180 / MathF.PI, turn = MathF.Atan2(dx, dz) * 180 / MathF.PI;
        return new(ax - h, ay - h, az, ax + h, ay + h, az + MathF.Sqrt(dx * dx + dy * dy + dz * dz), tile, end, -up, turn, 0, ax, ay, az, Grain: 2);
    }

    // ---------------- Hängebrücke ----------------

    /// <summary>Umwickelt mit Seil: schmale Ringe übereinander.</summary>
    private static void SpLashing(List<ModelBox> l, float y, int turns, float r, int tile)
    {
        for (int k = 0; k < turns; k++) SteamRound(l, 1, y + k * 0.95f, y + k * 0.95f + 0.85f, 0, 0, r + (k % 2) * 0.12f, tile);
    }

    private static List<ModelBox> SpPost()
    {
        List<ModelBox> l = [];
        SteamRound(l, 1, -8, 8.6f, 0, 0, 2.5f, SpWood, top: SpEnd);
        SteamRound(l, 1, 8.5f, 9.3f, 0, 0, 1.9f, SpWood, top: SpEnd); // abgefaster Kopf
        SpLashing(l, 5.6f, 3, 2.85f, SpHemp);
        SpLashing(l, -7.2f, 2, 2.85f, SpHemp);
        for (int k = 0; k < 4; k++) // vier Keile am Fuß
        {
            var (sx, sz) = k switch { 0 => (1, 0), 1 => (-1, 0), 2 => (0, 1), _ => (0, -1) };
            l.Add(new(sx * 2.9f - (sx == 0 ? 0.9f : 0.75f), -8, sz * 2.9f - (sz == 0 ? 0.9f : 0.75f), sx * 2.9f + (sx == 0 ? 0.9f : 0.75f), -5.2f, sz * 2.9f + (sz == 0 ? 0.9f : 0.75f), SpWood, SpEnd,
                RotX: -sz * 14, RotZ: sx * 14, Ox: sx * 2.9f, Oy: -8, Oz: sz * 2.9f));
        }
        l.Add(new(-0.35f, 3.6f, 2.3f, 0.35f, 5.3f, 3.3f, SpIron)); // Nagel gegen das Rutschen
        return l;
    }

    private static List<ModelBox> SpIronPost()
    {
        int iron = SpIron;
        List<ModelBox> l = [new(-3, -8, -3, 3, -7.1f, 3, iron)];
        foreach (int x in (int[])[-1, 1]) foreach (int z in (int[])[-1, 1]) l.Add(new(x * 2.3f - 0.45f, -7.1f, z * 2.3f - 0.45f, x * 2.3f + 0.45f, -6.5f, z * 2.3f + 0.45f, StIron));
        SteamRound(l, 1, -7.1f, -5.6f, 0, 0, 2.2f, iron);
        SteamRound(l, 1, -5.6f, 7.2f, 0, 0, 1.45f, iron);
        foreach (float y in (float[])[-4.6f, 0.6f, 4.6f]) SteamRound(l, 1, y, y + 0.7f, 0, 0, 1.9f, iron);
        SteamRound(l, 1, 7.2f, 8.1f, 0, 0, 2.3f, iron);
        SteamRound(l, 1, 8.1f, 9.9f, 0, 0, 1.5f, StIron); // Kugel
        SteamRound(l, 1, 8.5f, 9.5f, 0, 0, 1.8f, StIron);
        foreach (var (y, r) in ((float, float)[])[(6.1f, 1.5f), (-6.7f, 1.5f)]) // Ösen, in denen die Seile hängen
            for (int k = 0; k < 2; k++) l.Add(new(-2.7f, y - 0.5f, -0.45f, 2.7f, y + 0.5f, 0.45f, StIron, RotY: 90 * k));
        return l;
    }

    // ---------------- Zugbrücke ----------------

    private static List<ModelBox> SpHinge()
    {
        int iron = SpIron;
        List<ModelBox> l =
        [
            new(-8, -8, -8, 8, -0.2f, 7.2f, SpWood, SpEnd, Grain: 0), // zwei starke Balken übereinander
            new(-8, 0.2f, -8, 8, 8, 7.7f, SpWood, SpEnd, Grain: 0),
            new(-8, -0.3f, -7.6f, 8, 0.3f, 6.8f, StRubble),
        ];
        foreach (int s in (int[])[-1, 1])
        {
            l.Add(new(s * 4.6f - 1.1f, -7.2f, 7.1f, s * 4.6f + 1.1f, 4.2f, 7.95f, iron)); // Band über die Stirn und oben herum
            l.Add(new(s * 4.6f - 1.1f, 7.7f, -5.4f, s * 4.6f + 1.1f, 8.12f, 7.9f, iron));
            foreach (float z in (float[])[-4.4f, 0, 4.4f]) l.Add(new(s * 4.6f - 0.4f, 8.05f, z - 0.4f, s * 4.6f + 0.4f, 8.3f, z + 0.4f, StIron));
            foreach (float y in (float[])[-6, -2.4f]) l.Add(new(s * 4.6f - 0.4f, y - 0.4f, 7.9f, s * 4.6f + 0.4f, y + 0.4f, 8.25f, StIron));
            SteamRound(l, 0, s * 4.6f - 1.9f, s * 4.6f + 1.9f, 4.9f, 8.4f, 1.15f, iron); // Gelenk
        }
        l.Add(new(-7.9f, 4.45f, 7.95f, 7.9f, 5.35f, 8.85f, StIron)); // Bolzen quer durch
        return l;
    }

    private static List<ModelBox> SpPulley()
    {
        int iron = SpIron;
        List<ModelBox> l = [new(-4.4f, 7, -5, 4.4f, 8, 5, iron)];
        foreach (int s in (int[])[-1, 1])
        {
            l.Add(new(s > 0 ? 2.1f : -3, -2.4f, -1.9f, s > 0 ? 3 : -2.1f, 7, 1.9f, iron)); // Wangen
            l.Add(SpRod(s * 2.55f, 6.9f, 4.6f, s * 2.55f, 0.6f, 1.2f, 0.8f, iron));
            l.Add(SpRod(s * 2.55f, 6.9f, -4.6f, s * 2.55f, 0.6f, -1.2f, 0.8f, iron));
            l.Add(new(s > 0 ? 3 : -3.8f, -0.9f, -0.9f, s > 0 ? 3.8f : -3, 0.9f, 0.9f, StIron)); // Achse
            foreach (float z in (float[])[-3.8f, 3.8f]) l.Add(new(s * 3.3f - 0.5f, 6.6f, z - 0.5f, s * 3.3f + 0.5f, 7, z + 0.5f, StIron));
        }
        SteamRound(l, 0, -0.8f, 0.8f, 0, 0, 3.6f, StRubble); // Rolle mit Rille
        SteamRound(l, 0, -1.6f, -0.8f, 0, 0, 4.4f, iron);
        SteamRound(l, 0, 0.8f, 1.6f, 0, 0, 4.4f, iron);
        return l;
    }

    /// <summary>Gestell der Brückenwinde; Trommel und Kurbelrad (<see cref="SpDrum"/>) dreht das Spiel.</summary>
    private static List<ModelBox> SpWinchFrame()
    {
        int iron = SpIron;
        List<ModelBox> l = [];
        foreach (int s in (int[])[-1, 1])
        {
            l.Add(new(s > 0 ? 5 : -7.8f, -8, -8, s > 0 ? 7.8f : -5, -5.6f, 8, SpWood, SpEnd, Grain: 2)); // Schwellen
            foreach (float z in (float[])[-6.1f, 4.3f])
            {
                l.Add(SpPlank(s * 6.1f, -5.8f, z, s * 2.6f, 3.4f, z, 2.3f, 1.8f)); // schräge Böcke
                l.Add(new(s * 6.3f - 0.5f, -5.7f, z + 0.3f, s * 6.3f + 0.5f, -4.9f, z + 1.5f, StIron));
            }
        }
        foreach (float z in (float[])[-6.3f, 4.1f])
        {
            l.Add(new(-4.2f, 1.2f, z, 4.2f, 4.1f, z + 2.2f, SpWood, SpEnd, Grain: 0));
            l.Add(new(-2.2f, -2, z + 0.1f, 2.2f, 1.3f, z + 2.1f, SpWood, SpEnd));
            l.Add(new(-2, -2, z - 0.25f, 2, 2, z + 2.45f, iron)); // Lager
            foreach (int s in (int[])[-1, 1]) l.Add(new(s * 3.2f - 0.5f, 2.2f, z - 0.3f, s * 3.2f + 0.5f, 3.2f, z + 2.5f, StIron));
        }
        l.Add(new(-5, -8, -1.2f, 5, -6.2f, 1.2f, SpWood, SpEnd, Grain: 0));
        l.Add(SpRod(4.4f, 2.6f, 3.2f, 3.1f, 5.4f, 3.2f, 0.9f, iron)); // Sperrklinke
        l.Add(SpRod(3.1f, 5.4f, 3.2f, 1, 4.9f, 3.2f, 0.9f, iron));
        return l;
    }

    /// <summary>Bohle von a nach b in der X-Y-Ebene, <paramref name="wide"/> breit, <paramref name="deep"/> tief (ab z).</summary>
    private static ModelBox SpPlank(float ax, float ay, float z, float bx, float by, float z1, float wide, float deep)
    {
        float dx = bx - ax, dy = by - ay, len = MathF.Sqrt(dx * dx + dy * dy);
        return new(ax - wide / 2, ay - 0.6f, z, ax + wide / 2, ay + len, z + deep, SpWood, SpEnd, RotZ: -MathF.Atan2(dx, dy) * 180 / MathF.PI, Ox: ax, Oy: ay, Oz: z);
    }

    private static List<ModelBox> SpDrum()
    {
        int iron = SpIron;
        List<ModelBox> l = [];
        SteamRound(l, 2, -4, 4, 0, 0, 2.7f, SpWood, SpEnd);
        SteamRound(l, 2, -4.1f, -3.3f, 0, 0, 4.9f, SpWood, SpEnd);
        SteamRound(l, 2, 2.3f, 3, 0, 0, 4.9f, SpWood, SpEnd);
        for (int k = 0; k < 5; k++) MfRing(l, 0, 0, -3 + k * 1.05f, -2.25f + k * 1.05f, 2.6f, 3.5f + k % 2 * 0.15f, iron, k * 9); // aufgewickelte Kette
        for (int k = 0; k < 8; k++) l.Add(new(-0.7f, 3.4f, 3.05f, 0.7f, 4.8f, 3.75f, iron, RotZ: k * 45 + 12, Oz: 3)); // Sperrrad
        SteamRound(l, 2, 3.1f, 3.7f, 0, 0, 3.7f, iron);
        SteamRound(l, 2, -7.4f, -4, 0, 0, 1, StIron);
        MfRing(l, 0, 0, -7.5f, -6.8f, 5.5f, 6.4f, SpWood); // Kurbelrad
        for (int k = 0; k < 4; k++) l.Add(new(-6, -0.55f, -7.4f, 6, 0.55f, -6.9f, SpWood, SpEnd, RotZ: k * 45, Oz: -7.1f, Grain: 0));
        SteamRound(l, 2, -7.8f, -6.6f, 0, 0, 1.5f, iron);
        for (int k = 0; k < 8; k += 2) l.Add(new(-0.45f, 5.4f, -9.6f, 0.45f, 6.3f, -7.3f, SpWood, SpEnd, RotZ: k * 45, Oz: -8)); // Griffe
        return l;
    }

    /// <summary>Was sich an der Winde mit der Hand dreht: Trommel, Sperrrad und Kurbelrad um die Blockmitte, der Spieler steht bei −Z.</summary>
    public static IReadOnlyList<ModelBox> SpanWinchDrum => field ??= Separate(SpDrum());

    /// <summary>Wellenstummel nach +Z mit Zahnkranz; beim Antrieb mit Schwungrad.</summary>
    private static List<ModelBox> SpShaft(bool drive)
    {
        List<ModelBox> l = [new(-1.5f, -1.5f, drive ? 5.6f : 3.6f, 1.5f, 1.5f, 8, BlockRegistry.TileAxle)];
        if (drive)
        {
            SteamRound(l, 2, 6.3f, 7.5f, 0, 0, 5, SpIron);
            SteamRound(l, 2, 6.2f, 7.7f, 0, 0, 2.3f, StIron);
            for (int k = 0; k < 4; k++) l.Add(new(-0.6f, 3.2f, 6.1f, 0.6f, 4.4f, 7.7f, StIron, RotZ: 90 * k + 20, Oz: 7));
        }
        else
        {
            SteamRound(l, 2, 6.5f, 7.3f, 0, 0, 2.6f, SpIron);
            for (int k = 0; k < 4; k++) l.Add(new(-0.4f, 1.6f, 6.4f, 0.4f, 2.3f, 7.6f, StIron, RotZ: 90 * k + 45, Oz: 7));
        }
        return l;
    }

    private static readonly Dictionary<bool, IReadOnlyList<ModelBox>> SpShafts = new();

    private static IReadOnlyList<SpinPart>? SpanSpin(ushort id)
    {
        if (!SpanIds.HasShaft(id)) return null;
        bool drive = SpanIds.IsDrive(id);
        lock (SpShafts)
        {
            if (!SpShafts.TryGetValue(drive, out var boxes)) SpShafts[drive] = boxes = Separate(SpShaft(drive));
            return [new SpinPart(boxes, PowerNet.FacingDir(SpanIds.ShaftFacing(id)))];
        }
    }

    // ---------------- Seilbahn ----------------

    /// <summary>Der Schuh, in dem das Tragseil liegt: unter dem Seil (4 hoch, 32 vor der Mitte), innen an einem Bügel.</summary>
    private static void SpShoe(List<ModelBox> l, float beamTop)
    {
        int iron = SpIron;
        l.Add(new(-0.9f, 2.3f, 29.2f, 0.9f, beamTop, 30.2f, iron)); // Bügel
        l.Add(new(-0.9f, 2.1f, 29.4f, 0.9f, 2.9f, 32.8f, iron));
        foreach (int s in (int[])[-1, 1]) l.Add(new(s * 2.2f - 2.3f, 2.9f, 31.1f, s * 2.2f + 2.3f, 3.5f, 32.9f, StIron, RotZ: -s * 7, Ox: 0, Oy: 3.2f, Oz: 32)); // Schuh, zu den Enden hin rund
        foreach (int s in (int[])[-1, 1]) l.Add(new(-4.2f, 3.2f, 32 + s * 0.75f - 0.2f, 4.2f, 3.9f, 32 + s * 0.75f + 0.2f, iron));
    }

    private static List<ModelBox> SpSupport()
    {
        List<ModelBox> l = [];
        SteamRound(l, 1, -8, 8, 0, 0, 3.3f, SpWood, top: SpEnd);
        l.Add(new(-1.7f, 6, -6.6f, 1.7f, 9, 31, SpWood, SpEnd, Grain: 2)); // Ausleger
        l.Add(new(-2.1f, 5.6f, 29, 2.1f, 9.3f, 30.6f, SpIron));
        l.Add(SpRod(0, -6.4f, 2.6f, 0, 6.4f, 17, 2.3f, SpWood, SpEnd)); // Strebe
        for (int k = 0; k < 3; k++) l.Add(new(-3.7f, 5.2f, -2.7f + k * 1.9f, 3.7f, 9.5f, -1.2f + k * 1.9f, SpHemp)); // Bund um Mast und Ausleger
        SpLashing(l, -5.2f, 3, 3.6f, SpHemp);
        SpShoe(l, 6.2f);
        return l;
    }

    private static List<ModelBox> SpSteelSupport()
    {
        int iron = SpIron;
        List<ModelBox> l = [new(-4, -8, -4, 4, -7, 4, iron), new(-4, 7.2f, -4, 4, 8, 4, iron)];
        foreach (int x in (int[])[-1, 1])
        foreach (int z in (int[])[-1, 1])
        {
            l.Add(new(x * 3.3f - 0.65f, -7, z * 3.3f - 0.65f, x * 3.3f + 0.65f, 7.2f, z * 3.3f + 0.65f, iron)); // Eckwinkel
        }
        for (int side = 0; side < 4; side++)
            for (int k = 0; k < 2; k++)
            {
                var (ax, az, bx, bz) = side switch { 0 => (-3.2f, 3.3f, 3.2f, 3.3f), 1 => (-3.2f, -3.3f, 3.2f, -3.3f), 2 => (3.3f, -3.2f, 3.3f, 3.2f), _ => (-3.3f, -3.2f, -3.3f, 3.2f) };
                float y = -6.8f + k * 7;
                l.Add(SpRod(ax, y, az, bx, y + 6.8f, bz, 0.7f, StIron));
                l.Add(SpRod(bx, y, bz, ax, y + 6.8f, az, 0.62f, StIron));
            }
        SpBeam(l, 30.6f);
        l.Add(SpRod(0, -5.6f, 3.6f, 0, 5.8f, 18, 1.3f, iron));
        SpShoe(l, 6);
        return l;
    }

    /// <summary>Stählerner Ausleger: zwei Gurte mit Steg und Rippen.</summary>
    private static void SpBeam(List<ModelBox> l, float to)
    {
        int iron = SpIron;
        l.Add(new(-1.7f, 8.4f, -6, 1.7f, 9.1f, to, iron));
        l.Add(new(-1.7f, 5.6f, -6, 1.7f, 6.3f, to, iron));
        l.Add(new(-0.4f, 6.3f, -5.8f, 0.4f, 8.4f, to - 0.2f, iron));
        for (float z = -4; z < to; z += 6) l.Add(new(-1.4f, 6.3f, z, 1.4f, 8.4f, z + 0.6f, StIron));
    }

    private static List<ModelBox> SpStation(bool drive)
    {
        int iron = SpIron, paint = SpPaint;
        List<ModelBox> l = [new(-8, -8, -8, 8, -6.6f, 8, iron)];
        foreach (int x in (int[])[-1, 1])
        foreach (int z in (int[])[-1, 1])
            l.Add(new(x > 0 ? 6.2f : -7.8f, -6.6f, z > 0 ? 6.2f : -7.8f, x > 0 ? 7.8f : -6.2f, 5.4f, z > 0 ? 7.8f : -6.2f, iron)); // Ecksäulen
        l.Add(new(-8, 5.2f, -8, 8, 6.4f, 8, iron)); // Dachrahmen
        l.Add(new(-7, 6.4f, -7, 7, 7.2f, 7, paint));
        if (drive)
        {
            l.Add(new(-6.3f, -6.6f, -5.9f, 6.3f, 5.2f, 7, paint)); // Kasten; hinten geht die Welle hinein
            l.Add(new(-5.2f, -5.2f, -6.2f, 5.2f, 5, -5.9f, iron));
            foreach (int s in (int[])[-1, 1])
                for (int k = 0; k < 4; k++) l.Add(new(s > 0 ? 6.3f : -6.7f, 0.2f + k * 1.1f, -3.4f, s > 0 ? 6.7f : -6.3f, 0.8f + k * 1.1f, 3.4f, StIron, RotZ: s * 12, Ox: s * 6.5f, Oy: 0.5f + k * 1.1f)); // Lüftung
            foreach (int s in (int[])[-1, 1]) foreach (float y in (float[])[-5.4f, 4.1f]) foreach (float z in (float[])[-4.8f, 5.6f])
                l.Add(new(s > 0 ? 6.3f : -6.6f, y - 0.4f, z - 0.4f, s > 0 ? 6.6f : -6.3f, y + 0.4f, z + 0.4f, StIron)); // Nieten
        }
        else
        {
            foreach (int s in (int[])[-1, 1]) // offenes Gestell mit dem Spanngewicht darin
            {
                l.Add(SpRod(s * 7, -6.4f, -6.6f, s * 7, 5, 6.6f, 0.9f, iron));
                l.Add(SpRod(s * 7, -6.4f, 6.6f, s * 7, 5, -6.6f, 0.8f, iron));
            }
            l.Add(new(-3.6f, -5.4f, -3.6f, 3.6f, 1, 3.6f, paint));
            l.Add(new(-3.9f, -4.6f, -3.9f, 3.9f, -3.8f, 3.9f, iron));
            l.Add(new(-3.9f, -0.6f, -3.9f, 3.9f, 0.2f, 3.9f, iron));
            l.Add(new(-0.5f, 1, -0.5f, 0.5f, 5.2f, 0.5f, SpSteel));
        }
        l.Add(new(-1.1f, -3.4f, 7, 1.1f, 0.2f, 8.4f, iron)); // Schalter mit rotem Hebel, vorn unter dem Ausleger
        l.Add(SpRod(0, -1.6f, 8.2f, 0, 0.9f, 10.4f, 0.6f, StIron));
        l.Add(new(-0.7f, 0.3f, 9.9f, 0.7f, 1.7f, 11.3f, paint));
        foreach (int s in (int[])[-1, 1]) l.Add(SpRod(s * 5.4f, 5.65f, 6.8f, s * 1.2f, 5.65f, 17, 1, iron));
        var beam = new List<ModelBox>();
        SpBeam(beam, 31);
        l.AddRange(beam.Select(b => SpMove(b, 0, 1.4f, 0)));
        l.Add(new(-2, 6.8f, 28.8f, 2, 10.8f, 34, iron)); // Lager der Seilscheibe
        l.Add(new(-0.9f, 4, 31.1f, 0.9f, 7, 32.9f, StIron));
        return l;
    }

    private static List<ModelBox> SpSheave()
    {
        List<ModelBox> l = [];
        SteamRound(l, 1, -0.5f, 0.5f, 0, 0, 5.2f, StRubble);
        SteamRound(l, 1, 0.5f, 1.2f, 0, 0, 6, SpIron);
        SteamRound(l, 1, -1.2f, -0.5f, 0, 0, 6, SpIron);
        SteamRound(l, 1, -1.6f, 1.6f, 0, 0, 1.6f, StIron);
        for (int k = 0; k < 4; k++) l.Add(new(-4.6f, 1.15f, -0.5f, 4.6f, 1.45f, 0.5f, SpPaint, RotY: k * 45));
        return l;
    }

    /// <summary>Liegende Seilscheibe am Ausleger einer Station, um ihre Mitte gebaut, dreht um die Hochachse.</summary>
    public static IReadOnlyList<ModelBox> StationSheave => field ??= Separate(SpSheave());

    /// <summary>Laufrolle am Seil, das Seil in der Höhe 0, es läuft längs Z; darunter der Griff.</summary>
    public static IReadOnlyList<ModelBox> TrolleyOnRope => field ??= Separate(SpTrolley());

    private static List<ModelBox> SpTrolley()
    {
        int iron = SpIron;
        List<ModelBox> l = [];
        foreach (float z in (float[])[-2.3f, 2.3f])
        {
            SteamRound(l, 0, -0.45f, 0.45f, 1.9f, z, 1.6f, StRubble);
            SteamRound(l, 0, -0.85f, -0.45f, 1.9f, z, 2.1f, StIron);
            SteamRound(l, 0, 0.45f, 0.85f, 1.9f, z, 2.1f, StIron);
            l.Add(new(-1.7f, 1.55f, z - 0.35f, 1.7f, 2.25f, z + 0.35f, StIron));
        }
        foreach (int s in (int[])[-1, 1])
        {
            l.Add(new(s > 0 ? 1.05f : -1.5f, 1.2f, -3.6f, s > 0 ? 1.5f : -1.05f, 2.7f, 3.6f, iron));
            l.Add(new(s > 0 ? 1.05f : -1.5f, -3.6f, -0.8f, s > 0 ? 1.5f : -1.05f, 1.3f, 0.8f, iron));
        }
        l.Add(new(-1.5f, -4.2f, -0.8f, 1.5f, -3.4f, 0.8f, iron));
        SteamRound(l, 1, -5.6f, -4.1f, 0, 0, 0.55f, iron);
        SteamRound(l, 0, -6.4f, 6.4f, -6.2f, 0, 0.8f, SpWood, SpEnd); // Griff
        foreach (int s in (int[])[-1, 1]) SteamRound(l, 0, s > 0 ? 2 : -5.6f, s > 0 ? 5.6f : -2, -6.2f, 0, 0.95f, SpHemp);
        return l;
    }

    /// <summary>Laufwerk von Gondel und Korb, das Seil in der Höhe 0 längs Z: vier Rollen obenauf zwischen zwei Wangen. Das Spiel neigt es mit dem Seil.</summary>
    public static IReadOnlyList<ModelBox> CarTruck => field ??= Separate(SpTruck(0));

    private static List<ModelBox> SpTruck(float rope)
    {
        int iron = SpIron;
        List<ModelBox> l = [];
        foreach (float z in (float[])[-6, -2, 2, 6])
        {
            SteamRound(l, 0, -0.45f, 0.45f, rope + 1.9f, z, 1.5f, StRubble);
            SteamRound(l, 0, -0.85f, -0.45f, rope + 1.9f, z, 1.95f, StIron);
            SteamRound(l, 0, 0.45f, 0.85f, rope + 1.9f, z, 1.95f, StIron);
            l.Add(new(-1.9f, rope + 1.6f, z - 0.3f, 1.9f, rope + 2.2f, z + 0.3f, StIron));
        }
        foreach (int s in (int[])[-1, 1])
        {
            l.Add(new(s > 0 ? 1.15f : -1.65f, rope + 1.1f, -7.4f, s > 0 ? 1.65f : -1.15f, rope + 2.9f, 7.4f, iron));
            l.Add(SpRod(s * 1.4f, rope + 1.3f, -4.6f, s * 1.4f, rope - 0.6f, 0, 0.55f, iron));
            l.Add(SpRod(s * 1.4f, rope + 1.3f, 4.6f, s * 1.4f, rope - 0.6f, 0, 0.55f, iron));
            l.Add(new(s > 0 ? 1.1f : -2.1f, rope - 1.3f, -0.8f, s > 0 ? 2.1f : -1.1f, rope + 0.3f, 0.8f, StIron)); // Drehpunkt des Gehänges
        }
        return l;
    }

    /// <summary>Zwei Zugstangen beiderseits des Seils (Höhe <paramref name="rope"/>) hinab bis <paramref name="to"/>, unter dem Seil verbunden.</summary>
    private static void SpTies(List<ModelBox> l, float rope, float to)
    {
        int iron = SpIron;
        foreach (int s in (int[])[-1, 1]) l.Add(new(s > 0 ? 1.7f : -2.3f, to, -0.9f, s > 0 ? 2.3f : -1.7f, rope + 0.2f, 0.9f, iron));
        l.Add(new(-2.5f, rope - 4.6f, -1.3f, 2.5f, rope - 3.4f, 1.3f, iron));
    }

    /// <summary>Gondel um die Mitte ihres Bodens, das Seil läuft längs Z darüber.</summary>
    public static IReadOnlyList<ModelBox> GondolaCar => field ??= Separate(SpGondola());

    private static List<ModelBox> SpGondola()
    {
        const float w = 7.4f, n = 12.7f, rope = (float)CableCar.GondolaDrop * 16, roof = 29.5f;
        int iron = SpIron, paint = SpPaint;
        List<ModelBox> l = [new(-w, 0, -n, w, 1, n, iron)];
        for (int k = 0; k < 6; k++) l.Add(new(-w + 0.5f, 1, -n + 0.6f + k * 4.1f, w - 0.5f, 1.5f, -n + 4.5f + k * 4.1f, SpWood, SpEnd, Grain: 0)); // Dielen
        foreach (int s in (int[])[-1, 1])
        {
            float x0 = s > 0 ? w - 0.6f : -w, x1 = s > 0 ? w : -w + 0.6f;
            // Seiten: gegenüber der Tür ganz zu, an der Tür zwei Felder und ein niedriges Türchen
            if (s < 0) l.Add(new(x0, 1, -n + 1, x1, 10.6f, n - 1, paint));
            else
            {
                l.Add(new(x0, 1, -n + 1, x1, 10.6f, -4.6f, paint));
                l.Add(new(x0, 1, 4.6f, x1, 10.6f, n - 1, paint));
                l.Add(new(x0 + 0.1f, 1.8f, -4.3f, x1 + 0.1f, 9.4f, 4.3f, paint));
                l.Add(new(x1, 6.6f, 2.6f, x1 + 0.5f, 7.2f, 3.9f, BlockRegistry.TileSteamBrass)); // Riegel
                foreach (float y in (float[])[2.8f, 7.6f]) l.Add(new(x1, y, -4.5f, x1 + 0.3f, y + 0.7f, -2, iron)); // Bänder
            }
            l.Add(new(x0 - 0.15f, 10.4f, -n + 0.8f, x1 + 0.15f, 11.3f, n - 0.8f, SpWood, SpEnd, Grain: 2)); // Handlauf
            l.Add(new(x0 - 0.1f, 4.2f, -n + 1, x1 + 0.1f, 4.8f, s > 0 ? -4.6f : n - 1, BlockRegistry.TileSteamBrass)); // Zierstreifen
            if (s > 0) l.Add(new(x0 - 0.1f, 4.2f, 4.6f, x1 + 0.1f, 4.8f, n - 1, BlockRegistry.TileSteamBrass));
            foreach (float z in (float[])[-4.6f, 4.6f]) l.Add(new(x0 + 0.05f, 1, z - 0.45f, x1 - 0.05f, roof, z + 0.45f, iron)); // Pfosten an der Tür
            foreach (float z in (float[])[-4.6f, 4.6f]) l.Add(SpRod(s * (w - 0.3f), roof - 3, z, s * (w - 0.3f), roof, z + MathF.Sign(z) * 3, 0.6f, iron));
            // Stirnseiten
            float z0 = s > 0 ? n - 0.6f : -n, z1 = s > 0 ? n : -n + 0.6f;
            l.Add(new(-w + 1, 1, z0, w - 1, 12.2f, z1, paint));
            l.Add(new(-w + 1, 4.2f, z0 - 0.1f, w - 1, 4.8f, z1 + 0.1f, BlockRegistry.TileSteamBrass));
            l.Add(new(-w + 0.8f, 12, z0 - 0.15f, w - 0.8f, 12.9f, z1 + 0.15f, SpWood, SpEnd, Grain: 0));
            foreach (int x in (int[])[-1, 1]) SteamRound(l, 1, 0.2f, roof, x * (w - 0.5f), s * (n - 0.5f), 0.75f, iron); // runde Ecken
            // Bänke an beiden Stirnseiten
            l.Add(new(-w + 1, 6.3f, s > 0 ? 6.3f : -n + 0.8f, w - 1, 7.2f, s > 0 ? n - 0.8f : -6.3f, SpWood, SpEnd, Grain: 0));
            foreach (int x in (int[])[-1, 1]) l.Add(new(x * 5 - 0.5f, 1.4f, s * 8 - 0.5f, x * 5 + 0.5f, 6.4f, s * 8 + 0.5f, iron));
        }
        l.Add(new(-w - 0.5f, roof, -n - 0.6f, w + 0.5f, roof + 0.9f, n + 0.6f, iron)); // Dach in drei Stufen
        l.Add(new(-w + 0.4f, roof + 0.9f, -n + 0.4f, w - 0.4f, roof + 1.8f, n - 0.4f, paint));
        l.Add(new(-w + 2.4f, roof + 1.8f, -n + 2.6f, w - 2.4f, roof + 2.5f, n - 2.6f, paint));
        SpTies(l, rope, roof + 2.4f);
        return l;
    }

    /// <summary>Lastkorb um die Mitte seines Bodens; die Ladung darin kommt dazu (<see cref="BasketLoad"/>).</summary>
    public static IReadOnlyList<ModelBox> BasketCar => field ??= Separate(SpBasket());

    /// <summary>So groß ist das Innere des Lastkorbs: halbe Breite, halbe Länge, Boden (Pixel).</summary>
    public const float BasketWide = 6.2f, BasketLong = 11.6f, BasketFloor = 1.6f;

    private static List<ModelBox> SpBasket()
    {
        const float w = 7.2f, n = 12.6f, high = 11.5f, rope = (float)CableCar.BasketDrop * 16, joint = 30;
        int iron = SpIron;
        List<ModelBox> l = [new(-w, 0, -n, w, 0.8f, n, iron)];
        for (int k = 0; k < 6; k++) l.Add(new(-w + 0.5f, 0.8f, -n + 0.6f + k * 4.1f, w - 0.5f, 1.5f, -n + 4.4f + k * 4.1f, SpWood, SpEnd, Grain: 0));
        foreach (int s in (int[])[-1, 1])
        {
            for (int k = 0; k < 3; k++) // Bretter rundum, dazwischen Spalten
            {
                float y = 1.9f + k * 3.1f;
                l.Add(new(s > 0 ? w - 0.8f : -w + 0.2f, y, -n + 0.9f, s > 0 ? w - 0.2f : -w + 0.8f, y + 2.5f, n - 0.9f, SpWood, SpEnd, Grain: 2));
                l.Add(new(-w + 0.9f, y, s > 0 ? n - 0.8f : -n + 0.2f, w - 0.9f, y + 2.5f, s > 0 ? n - 0.2f : -n + 0.8f, SpWood, SpEnd, Grain: 0));
            }
            foreach (int z in (int[])[-1, 1])
            {
                l.Add(new(s > 0 ? w - 1 : -w, 0.5f, z > 0 ? n - 1 : -n, s > 0 ? w : -w + 1, high, z > 0 ? n : -n + 1, iron)); // Ecken
                l.Add(SpRod(s * (w - 0.5f), high, z * (n - 0.5f), s * 1.3f, joint, z * 0.9f, 0.55f, iron)); // vier Stangen zum Gehänge
                l.Add(new(s * (w - 0.5f) - 0.7f, high - 0.2f, z * (n - 0.5f) - 0.7f, s * (w - 0.5f) + 0.7f, high + 0.8f, z * (n - 0.5f) + 0.7f, StIron));
            }
            l.Add(new(s > 0 ? w - 0.9f : -w - 0.1f, high - 1.1f, -n + 0.8f, s > 0 ? w + 0.1f : -w + 0.9f, high - 0.3f, n - 0.8f, iron));
            l.Add(new(-w + 0.8f, high - 1.1f, s > 0 ? n - 0.9f : -n - 0.1f, w - 0.8f, high - 0.3f, s > 0 ? n + 0.1f : -n + 0.9f, iron));
            l.Add(new(s > 0 ? w - 0.5f : -w - 0.1f, 0.8f, -0.6f, s > 0 ? w + 0.1f : -w + 0.5f, high - 0.5f, 0.6f, iron)); // mittlere Strebe
        }
        SpTies(l, rope, joint - 0.8f);
        return l;
    }

    // ---------------- Gegenstände ----------------

    /// <summary>Ein Kettenglied in der X-Z-Ebene um (cx, cy, cz), längs der Richtung <paramref name="yaw"/>; <paramref name="upright"/>: hochkant.</summary>
    private static void SpLink(List<ModelBox> l, float cx, float cy, float cz, float yaw, bool upright, float length, float wide, float t, int tile)
    {
        void Part(float x0, float x1, float z0, float z1)
        {
            float h = t / 2;
            l.Add(upright ? new(cx - h, cy + x0, cz + z0, cx + h, cy + x1, cz + z1, tile, RotY: yaw, Ox: cx, Oy: cy, Oz: cz)
                : new(cx + x0, cy - h, cz + z0, cx + x1, cy + h, cz + z1, tile, RotY: yaw, Ox: cx, Oy: cy, Oz: cz));
        }
        float w = wide / 2, n = length / 2;
        Part(-w, -w + t, -n + t * 0.6f, n - t * 0.6f);
        Part(w - t, w, -n + t * 0.6f, n - t * 0.6f);
        Part(-w + t * 0.4f, w - t * 0.4f, -n, -n + t);
        Part(-w + t * 0.4f, w - t * 0.4f, n - t, n);
    }

    private static List<ModelBox> SpChainItem()
    {
        List<ModelBox> l = [];
        int n = 0;
        for (int ring = 0; ring < 2; ring++) // zwei Lagen, lose aufgeschossen, ein Ende liegt daneben
        {
            float r = ring == 0 ? 5 : 3.7f, y = 1 + ring * 1.7f;
            int count = ring == 0 ? 12 : 9;
            for (int k = 0; k < count; k++, n++)
            {
                float a = MathF.Tau * (k + ring * 0.4f) / count;
                SpLink(l, 8 + MathF.Cos(a) * r, y + (n % 2 == 0 ? 0 : 0.15f), 8 + MathF.Sin(a) * r, -a * 180 / MathF.PI, n % 2 == 1, 3.6f, 2, 0.62f, SpIron);
            }
        }
        for (int k = 0; k < 3; k++) SpLink(l, 13.4f + k * 0.5f, 1, 10.6f + k * 2.5f, 12, k % 2 == 0, 3.6f, 2, 0.62f, SpIron);
        return l;
    }

    /// <summary>Aufgeschossenes Seil, liegend: Ringe übereinander, an drei Stellen abgebunden.</summary>
    private static void SpCoil(List<ModelBox> l, float cx, float cz, float y, int turns, float r, float t, int tile, int tie)
    {
        for (int k = 0; k < turns; k++)
        {
            float rr = r - (k % 3 == 1 ? t * 0.7f : k % 3 == 2 ? -t * 0.25f : 0), half = rr * 0.29f;
            for (int i = 0; i < 12; i++)
                l.Add(new(cx - half, y + k * t * 0.82f, cz + rr - t, cx + half, y + k * t * 0.82f + t, cz + rr, tile, RotY: i * 30 + k * 11, Ox: cx, Oy: y, Oz: cz, Grain: 0));
        }
        float top = y + turns * t * 0.82f + 0.4f;
        for (int i = 0; i < 3; i++) l.Add(new(cx - 0.7f, y - 0.25f, cz + r - t * 1.9f, cx + 0.7f, top, cz + r + 0.35f, tie, RotY: i * 120 + 20, Ox: cx, Oy: y, Oz: cz));
    }

    /// <summary>Eine Zinke in der Ebene <paramref name="turn"/> um die Achse des Schafts: vom Schaft nach außen, dann zur Spitze zurückgebogen.</summary>
    private static void SpProng(List<ModelBox> l, float cx, float y, float cz, float turn, float size)
    {
        (float R, float Y)[] way = [(0.4f, 0), (2.2f, 0.7f), (3.9f, 0.1f), (4.8f, -1.7f), (4.6f, -3.9f)];
        float s = MathF.Sin(turn * MathF.PI / 180), c = MathF.Cos(turn * MathF.PI / 180);
        for (int k = 0; k + 1 < way.Length; k++)
        {
            var (r0, y0) = way[k];
            var (r1, y1) = way[k + 1];
            l.Add(SpRod(cx + s * r0 * size, y + y0 * size, cz + c * r0 * size, cx + s * r1 * size, y + y1 * size, cz + c * r1 * size, (1.05f - k * 0.17f) * size, k < 3 ? SpIron : StIron));
        }
    }

    private static List<ModelBox> SpGrappleItem()
    {
        List<ModelBox> l = [];
        SpCoil(l, 8, 8, 0, 4, 6.2f, 1.5f, SpHemp, SpWood);
        SteamRound(l, 1, 1.5f, 11, 8, 8, 0.75f, SpIron);
        SteamRound(l, 1, 9.6f, 11.4f, 8, 8, 1.15f, StIron);
        for (int k = 0; k < 4; k++) SpProng(l, 8, 10.8f, 8, k * 90 + 20, 1.15f);
        for (int k = 0; k < 2; k++) l.Add(new(7.1f, 0.6f, 7.7f, 8.9f, 2.4f, 8.3f, StIron, RotY: 90 * k, Ox: 8, Oy: 1.5f, Oz: 8));
        l.Add(SpRod(8, 2, 8, 12.6f, 2.6f, 11, 1.1f, SpHemp));
        return l;
    }

    public static IReadOnlyList<ModelBox>? SpanItem(ushort id)
    {
        lock (SpItems)
        {
            if (SpItems.TryGetValue(id, out var known)) return known;
            List<ModelBox>? l = id switch
            {
                SpanIds.Chain => MfFit(SpChainItem(), 13),
                SpanIds.SteelRope => MfFit(SpSteelCoil(), 13),
                SpanIds.Trolley => MfFit(SpTrolley(), 13),
                SpanIds.Gondola => MfFit([.. SpGondola(), .. SpTruck((float)CableCar.GondolaDrop * 16)], 16),
                SpanIds.Basket => MfFit([.. SpBasket(), .. SpTruck((float)CableCar.BasketDrop * 16)], 16),
                SpanIds.Grapple => MfFit(SpGrappleItem(), 13),
                _ => null,
            };
            return l is null ? null : SpItems[id] = Separate(l);
        }
    }

    private static List<ModelBox> SpSteelCoil()
    {
        List<ModelBox> l = [];
        SpCoil(l, 8, 8, 0, 5, 6, 1.2f, SpSteel, SpIron);
        l.Add(SpRod(13, 4.6f, 8.6f, 14.4f, 1, 13, 1.1f, SpSteel)); // loses Ende mit Kausche
        SteamRound(l, 1, 0.2f, 1.2f, 14.6f, 14, 1.2f, StIron);
        return l;
    }
}

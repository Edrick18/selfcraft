using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Dreschmaschine, Feldwinde und Umlenkrolle (<see cref="FieldMachines"/>). Alle im lokalen Rahmen: Pixel ab Blockmitte, die Welle liegt längs X. Bei der Dreschmaschine steht
/// der Müller vorn (−Z) am Kornkasten, hinten (+Z) fällt das Stroh heraus; bei der Feldwinde zeigt +Z zum Feld.
/// </summary>
public static partial class Models
{
    /// <summary>Halbmesser, um den das Zugseil auf der Seiltrommel und um die Umlenkrolle läuft (Pixel).</summary>
    public const float RopeRadius = 4.4f;

    // ---------------- Dreschmaschine ----------------

    private static List<ModelBox> ThresherBody()
    {
        var l = new List<ModelBox>();
        foreach (float x in (float[])[-4.6f, 5.6f])
        {
            l.Add(new(x, -8, -7.9f, x + 1.4f, -6.9f, 7.9f, FdWood, FdEnd, Grain: 2)); // Schwelle
            foreach (float z in (float[])[-6.4f, 5]) l.Add(new(x, -6.9f, z, x + 1.4f, 4.6f, z + 1.4f, FdWood, FdEnd));
            float p = x < 0 ? -4.1f : 5.9f;
            // Seitenwand aus drei Brettern, die Welle geht hindurch
            for (int i = 0; i < 3; i++) l.Add(new(p, -4.4f + i * 3, -5, p + 0.8f, -1.5f + i * 3, 5, FdBoard, Grain: 2, Du: i * 0.31f, Dv: i * 0.2f));
            float b = x < 0 ? -5.3f : 6.7f;
            l.Add(new(b, -1.9f, -2.2f, b + 0.7f, 1.9f, 2.2f, FdCast)); // Lager
            foreach (int s in (int[])[-1, 1]) l.Add(new(b - 0.1f, -0.4f, s * 1.75f - 0.35f, b + 0.8f, 0.4f, s * 1.75f + 0.35f, OvIron));
        }
        // eiserne Haube über der Trommel
        foreach (float turn in (float[])[8, 42, 76]) l.Add(new(-3.6f, 4.5f, -1.7f, 6, 5, 1.7f, OvPlate, RotX: turn));
        foreach (float x in (float[])[-3.3f, 5.2f])
            foreach (float turn in (float[])[8, 42, 76]) l.Add(new(x, 4.9f, -1.8f, x + 0.5f, 5.3f, 1.8f, OvIron, RotX: turn));
        l.Add(new(-3.2f, 1.6f, 5.1f, 5.6f, 4.6f, 5.8f, FdBoard, Grain: 0));
        // Einlegetisch, schräg zur Trommel hin, mit Rändern
        l.Add(FdStrut(1.2f, 7.4f, -8, 4.4f, -1.2f, 4.3f, 0.35f, FdBoard) with { Grain = 1 });
        foreach (float x in (float[])[-3.4f, 5.8f]) l.Add(FdStrut(x, 8.1f, -7.9f, 5.1f, -1.3f, 0.3f, 1.05f, FdWood, FdEnd));
        l.Add(new(-3.2f, 1.9f, -6.2f, 5.6f, 4.4f, -5.5f, FdBoard, Grain: 0));
        foreach (float x in (float[])[-3.6f, 5.9f]) l.Add(FdStrut(x, 2.4f, -5.4f, 6.4f, -6.6f, 0.4f, 0.4f, OvIron));
        // Dreschkorb: ein Rost aus Stäben unter der Trommel
        for (int i = 0; i < 7; i++)
        {
            float a = (-60 + i * 20) * MathF.PI / 180;
            float y = -4.05f * MathF.Cos(a), z = 4.05f * MathF.Sin(a);
            l.Add(new(-3.3f, y - 0.22f, z - 0.22f, 5.9f, y + 0.22f, z + 0.22f, OvIron));
        }
        // Kornkasten vorn
        l.Add(new(-3.2f, -7.6f, -7.6f, 5.6f, -7, -1.4f, FdBoard, Grain: 0));
        l.Add(new(-3.2f, -7, -7.6f, 5.6f, -5, -7, FdBoard, Grain: 0));
        l.Add(new(-3.2f, -7, -1.9f, 5.6f, -5.3f, -1.3f, FdBoard, Grain: 0));
        l.Add(new(-0.1f, -6.6f, -7.9f, 2.5f, -5.9f, -7.6f, OvIron)); // Griff
        return l;
    }

    /// <summary>Trommel mit Stiften, Schwungrad und Kurbel, um die Wellenachse; +Z ist die rechte Seite der Maschine.</summary>
    private static List<ModelBox> ThresherDrum()
    {
        var l = new List<ModelBox> { new(-1.3f, -1.3f, -8, 1.3f, 1.3f, 8, BlockRegistry.TileAxle, FdEnd) };
        foreach (float z in (float[])[-2.6f, 1.2f, 5])
            for (int i = 0; i < 3; i++) l.Add(new(-1.5f + i * 0.02f, -2.7f, z - 0.4f + i * 0.02f, 1.5f - i * 0.02f, 2.7f, z + 0.4f - i * 0.02f, FdCast, RotZ: 60 * i));
        for (int i = 0; i < 6; i++)
        {
            l.Add(new(-0.75f, 2.2f, -3.1f, 0.75f, 3, 5.6f, FdWood, FdEnd, RotZ: 60 * i));
            for (int k = 0; k < 5; k++) l.Add(new(-0.28f, 3, -2.5f + k * 1.75f + (i & 1) * 0.8f, 0.28f, 3.75f, -1.95f + k * 1.75f + (i & 1) * 0.8f, OvIron, RotZ: 60 * i));
        }
        // Schwungrad links, daran der Kurbelgriff
        l.AddRange(FdWheel(6.2f, 0.55f, 5, 12, FdCast, FdCast, 1.7f, 1.1f).Select(b => FdMove(b, 0, 0, -6.3f)));
        l.Add(new(-0.55f, 4, -7.9f, 0.55f, 5.1f, -6.7f, FdWood, FdEnd));
        return l;
    }

    /// <summary>Das Schüttelsieb unter der Trommel: Das Korn fällt hindurch, das Stroh wandert nach hinten.</summary>
    private static DrivenPart ThresherSieve(int dir)
    {
        var l = new List<ModelBox>();
        foreach (float x in (float[])[-3.2f, 5.2f]) l.Add(new(x, -5.1f, -4.4f, x + 0.4f, -4.4f, 6.6f, FdWood, FdEnd, Grain: 2));
        for (int i = 0; i < 8; i++) l.Add(new(-2.8f, -4.95f, -4.2f + i * 1.45f, 5.2f, -4.6f, -3.4f + i * 1.45f, i % 2 == 0 ? FdBoard : FdWood, Grain: 0));
        return new DrivenPart(l, dir, DriveKind.Slide, (0, 0, 1), (0, 0, 0), Amount: 1.3f, Ratio: 2);
    }

    /// <summary>Garben auf dem Einlegetisch, Korn im Kasten, Stroh dahinter.</summary>
    private static void ThresherContents(List<ModelBox> list, ushort block, IReadOnlyList<ItemStack> items)
    {
        var v = FieldMachines.Thresher(items);
        var l = new List<ModelBox>();
        (float X, float Y, float Z)[] spots = [(-1.6f, 8, -4.6f), (3.9f, 8, -4.6f), (1.2f, 8.3f, -4.9f), (1.1f, 10.2f, -4.6f)];
        for (int i = 0; i < spots.Length && v.Crop >= 0 && i < (v.Sheaves + 7) / 8; i++) FdSheaf(l, v.Crop, spots[i].X, spots[i].Y, spots[i].Z, 0.62f, 4);
        if (v.Grain > 0)
        {
            float up = -6.9f + v.Grain * 0.4f;
            int grain = Hb(Tint.Gold), pale = Hb(Tint.Butter);
            l.Add(new(-3.1f, -7, -7, 5.5f, up, -1.9f, grain));
            l.Add(new(-1.4f, up, -6, 3.8f, up + 0.35f, -2.6f, pale));
            for (int i = 0; i < 12; i++)
            {
                float x = -2.6f + i * 0.68f, z = -6.4f + i * 5 % 9 * 0.45f;
                l.Add(new(x - 0.22f, up, z - 0.15f, x + 0.22f, up + 0.5f, z + 0.15f, i % 3 == 0 ? Hb(Tint.Cord) : pale, RotY: i * 41 % 90, Ox: x, Oy: up, Oz: z));
            }
        }
        for (int i = 0; i < v.Straw * 9; i++) // Halme kreuz und quer, der Haufen wächst
        {
            float x = -2.6f + i * 7 % 17 * 0.5f, z = 3.1f + i * 5 % 11 * 0.36f, y = -7.7f + i / 9 * 0.75f + i % 3 * 0.24f;
            l.Add(new(x - 2.2f, y, z - 0.3f, x + 2.2f, y + 0.5f, z + 0.3f, Hb(i % 4 == 0 ? Tint.Gold : Tint.Straw), RotY: i * 53 % 160 - 80, Ox: x, Oy: y, Oz: z));
        }
        list.AddRange(l.Select(b => Lay(b, BodyDir(block))));
    }

    // ---------------- Feldwinde ----------------

    private static List<ModelBox> WinchBody()
    {
        var l = new List<ModelBox>();
        foreach (int s in (int[])[-1, 1])
        {
            l.Add(new(-7.6f, -8, s * 5.6f - 1.2f, 7.6f, -6.4f, s * 5.6f + 1.2f, FdWood, FdEnd, Grain: 0)); // Schwelle
            float x = s * 6.2f;
            l.Add(new(x - 0.9f, -6.4f, -6.9f, x + 0.9f, -5.6f, 6.9f, FdCast));
            foreach (int z in (int[])[-1, 1]) l.Add(FdStrut(x, -5.8f, z * 5.4f, -0.6f, z * 1.1f, 0.6f, 0.75f, FdCast)); // Bock
            l.Add(new(x - 0.75f, -2.1f, -2, x + 0.75f, 2, 2, FdCast));
            l.Add(new(x - 0.9f, 2, -1.2f, x + 0.9f, 2.6f, 1.2f, OvIron)); // Schmierkopf
            foreach (int z in (int[])[-1, 1])
            {
                l.Add(new(x - 0.95f, -5.7f, z * 6.2f - 0.4f, x + 0.95f, -5.2f, z * 6.2f + 0.4f, OvIron)); // Schrauben
                l.Add(new(x - 0.5f, -5.6f, z * 5.3f - 0.5f, x + 0.5f, 5, z * 5.3f + 0.5f, OvIron)); // trägt das Gestell
            }
            l.Add(new(x - 0.4f, 4.6f, -5.6f, x + 0.4f, 5.1f, 5.6f, OvIron));
            l.Add(new(x - 0.35f, 5.1f, -5.6f, x + 0.35f, 8, -4.9f, OvIron)); // Rungen halten die Garben
            l.Add(new(x - 0.35f, 5.1f, 4.9f, x + 0.35f, 8, 5.6f, OvIron));
        }
        foreach (float z in (float[])[-5.5f, -1.9f, 1.7f, 5.3f]) l.Add(new(-6.9f, 5.1f, z - 0.55f, 6.9f, 5.6f, z + 0.55f, FdBoard, Grain: 0));
        // Seilführung zum Feld: zwei Rollen in einem Rahmen
        foreach (int s in (int[])[-1, 1]) l.Add(new(s * 1.9f - 0.4f, -6.4f, 6.4f, s * 1.9f + 0.4f, 4.6f, 7.2f, OvIron));
        l.Add(new(-2.3f, -5.7f, 6.3f, 2.3f, -5, 7.3f, FdCast));
        // Bremshebel
        l.Add(FdStrut(-4.7f, -5.8f, -5.8f, 3.4f, -7.4f, 0.35f, 0.35f, OvIron));
        l.Add(new(-5.2f, 2.4f, -7.9f, -4.2f, 4.5f, -6.9f, FdWood, FdEnd));
        return l;
    }

    /// <summary>Welle und Zahnrad: Sie laufen mit dem Netz, die Trommel (<see cref="FieldTurning"/>) nur, wenn sie zieht.</summary>
    private static List<ModelBox> WinchShaft() =>
        [new(-1.2f, -1.2f, -8, 1.2f, 1.2f, 8, BlockRegistry.TileAxle, FdEnd), .. FdGear(3.9f, 0.5f, 13, FdCast).Select(b => FdMove(b, 0, 0, 4.6f)), new(-1.7f, -1.7f, 3.2f, 1.7f, 1.7f, 4, OvIron)];

    private static List<ModelBox> WinchDrum()
    {
        var l = new List<ModelBox>();
        foreach (float x in (float[])[-3.7f, 2.7f])
        {
            for (int i = 0; i < 4; i++) l.Add(new(x + i * 0.02f, -4.9f, -2, x + 0.6f - i * 0.02f, 4.9f, 2, OvPlate, RotX: 45 * i));
        }
        for (int c = 0; c < 6; c++) // Seillagen, jede Windung einzeln
            for (int i = 0; i < 4; i++) l.Add(new(-3.1f + c * 0.97f + i * 0.01f, -RopeRadius + (c & 1) * 0.15f, -1.75f, -2.17f + c * 0.97f - i * 0.01f, RopeRadius - (c & 1) * 0.15f, 1.75f, FdRope, RotX: 45 * i));
        return l;
    }

    // ---------------- Umlenkrolle ----------------

    private static List<ModelBox> SheaveBody()
    {
        var l = new List<ModelBox>
        {
            new(-5.4f, -8, -1.6f, 5.4f, -6.9f, 1.6f, FdWood, FdEnd, Grain: 0),
            new(-3.4f, -7.4f, -5.9f, 3.4f, -6.5f, 5.9f, FdCast),
        };
        foreach (int s in (int[])[-1, 1])
        {
            foreach (int z in (int[])[-1, 1])
            {
                l.Add(FdStrut(s * 2.1f, -6.6f, z * 4.4f, 0.2f, 0, 0.5f, 0.6f, FdCast));
                l.Add(new(s * 2.6f - 0.45f, -6.6f, z * 5.1f - 0.45f, s * 2.6f + 0.45f, -5.7f, z * 5.1f + 0.45f, OvIron));
                l.Add(new(s * 4.7f - 0.4f, -8, z * 1 - 0.4f, s * 4.7f + 0.4f, -5.6f, z * 1 + 0.4f, OvIron)); // Erdnägel
            }
            l.Add(new(s * 2.1f - 0.65f, -1.4f, -1.4f, s * 2.1f + 0.65f, 1.4f, 1.4f, FdCast));
        }
        l.Add(new(-3.2f, -0.55f, -0.55f, 3.2f, 0.55f, 0.55f, OvIron));
        return l;
    }

    private static List<ModelBox> SheaveWheel()
    {
        var l = new List<ModelBox>();
        for (int i = 0; i < 6; i++) l.Add(new(-0.45f, 0.4f, -0.5f, 0.45f, 3.6f, 0.5f, FdCast, RotX: 60 * i));
        l.Add(new(-1.15f, -1.05f, -1.05f, 1.15f, 1.05f, 1.05f, FdCast));
        for (int i = 0; i < 12; i++)
        {
            float turn = 30 * i;
            l.Add(new(-0.55f, 3.3f, -1.2f, 0.55f, 4.2f, 1.2f, FdCast, RotX: turn));
            foreach (int s in (int[])[-1, 1]) l.Add(new(s < 0 ? -1.05f : 0.55f, 3.5f, -1.4f, s < 0 ? -0.55f : 1.05f, 5, 1.4f, OvPlate, RotX: turn));
        }
        return l;
    }

    // ---------------- Anschluss ans Spiel ----------------

    private static readonly Dictionary<ushort, IReadOnlyList<ModelBox>> FieldCache = new();

    /// <summary>Der feste Teil, gedreht.</summary>
    internal static IReadOnlyList<ModelBox>? FieldBlock(ushort id)
    {
        if (FieldMachines.FacingBase(id) == 0) return null;
        lock (Lock)
        {
            if (FieldCache.TryGetValue(id, out var cached)) return cached;
            var body = FieldMachines.IsThresher(id) ? ThresherBody() : FieldMachines.IsWinch(id) ? WinchBody() : SheaveBody();
            int dir = BodyDir(id);
            return FieldCache[id] = Separate([.. body.Select(b => Lay(b, dir))]);
        }
    }

    /// <summary>Richtung der rechten Seite (lokales +X) im Netz.</summary>
    private static int FieldSide(ushort id) => BodyDir(id) switch { 4 => 0, 5 => 1, 0 => 5, _ => 4 };

    private static IReadOnlyList<SpinPart>? FieldSpin(ushort id) =>
        FieldMachines.IsThresher(id) ? [new SpinPart(ThresherDrum(), FieldSide(id))] : FieldMachines.IsWinch(id) ? [new SpinPart(WinchShaft(), FieldSide(id))] : null;

    private static IReadOnlyList<DrivenPart> FieldDriven(ushort id) => FieldMachines.IsThresher(id) ? [ThresherSieve(BodyDir(id))] : [];

    /// <summary>Seiltrommel der Feldwinde oder Rad der Umlenkrolle um ihre Achse (lokales X, Blockmitte); beide drehen sich, wenn das Seil läuft.</summary>
    public static IReadOnlyList<ModelBox>? FieldTurning(ushort id) => FieldMachines.IsWinch(id) ? _winchDrum ??= Separate(WinchDrum()) : FieldMachines.IsSheave(id) ? _sheaveWheel ??= Separate(SheaveWheel()) : null;
    private static IReadOnlyList<ModelBox>? _winchDrum, _sheaveWheel;

    /// <summary>In der Hand und im Symbol: mit allem, was sich in der Welt dreht.</summary>
    private static void FieldItemParts(MeshData m, ushort id)
    {
        foreach (var part in Driven(id)) Emit(m, part.Boxes, 0, 0, 0, 1, 0, part.Dir);
        foreach (var part in Spinning(id)) Emit(m, part.Boxes, 0, 0, 0, 1, 0, part.Dir);
        if (FieldTurning(id) is { } turning) Emit(m, turning, 0, 0, 0, 1, 0, BodyDir(id));
        FitInBlock(m, 0.86f);
    }

    /// <summary>Garben im Gestell der Feldwinde.</summary>
    private static void WinchContents(List<ModelBox> list, ushort block, IReadOnlyList<ItemStack> items)
    {
        var v = FieldMachines.Winch(items);
        if (v.Sheaves <= 0 || v.Crop < 0) return;
        (float Y, float Z)[] spots = [(7.2f, -3.3f), (7.2f, 0), (7.2f, 3.3f), (9.6f, -1.7f), (9.6f, 1.7f)];
        var l = new List<ModelBox>();
        for (int i = 0; i < System.Math.Min(spots.Length, 1 + v.Sheaves / 24); i++) FdSheaf(l, v.Crop, i % 2 * 0.8f - 0.4f, spots[i].Y, spots[i].Z, 0.8f, i % 2);
        list.AddRange(l.Select(b => Lay(b, BodyDir(block))));
    }
}

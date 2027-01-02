using System.Collections.Concurrent;
using System.Numerics;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Wool;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Ein drehender Teil einer Töpferscheibe: Kästen um seine Achse, wo sie liegt (Pixel), worum er dreht (0 X, 1 Y) und wie schnell im Verhältnis zum Antrieb.</summary>
public readonly record struct WheelMove(float X, float Y, float Z, int Axis, float Rate, IReadOnlyList<ModelBox> Boxes);

/// <summary>
/// Geräte und Waren des Pakets Kiln. Gebaut wird von vorn gesehen: X nach rechts, Y nach oben, +Z zum Betrachter, 16 Pixel je Feld. Feste Teile kommen ins Chunk-Netz; Kopf,
/// Schwungrad und Ton einer Scheibe zeichnet das Spiel (KilnRenderer).
/// </summary>
public static partial class Models
{
    private static int KlOak => Ck(Clutter.TileOak);
    private static int KlDark => Ck(Clutter.TileDark);
    private static int KlIron => StIron;
    private static int KlCast => WoolTiles.Tile(WoolTiles.Paint);
    private static int KlBronze => LeisureTiles.Tile(LeisureTiles.Bronze);
    private static int KlBrick => BlockRegistry.TileOvBrick;
    private static int KlFire => BlockRegistry.TileFireBrickFace;
    private static int KlSoot => GlassworksTiles.Tile(GlassworksTiles.Soot);
    private static int KlMarble => GlassworksTiles.Tile(GlassworksTiles.Marble);

    private static readonly ConcurrentDictionary<(KilnPart Part, int Row), ModelBox[]> KilnFixed = new();

    /// <summary>Der feste Teil eines Blocks des Pakets; null für alles andere.</summary>
    public static IReadOnlyList<ModelBox>? KilnBlock(ushort id)
    {
        if (KilnIds.IsWorks(id))
        {
            var s = KilnIds.Of(id);
            return KTurn(s.Facing, KilnFixed.GetOrAdd((s.Kind.Part, s.Row), k => [.. FixedOf(k.Part, k.Row)]));
        }
        if (KilnIds.IsMold(id)) return BlowMold(KilnIds.MoldForm(id), KilnIds.IsIronMold(id));
        if (KilnIds.IsWare(id)) return WareShape(KilnIds.WareOf(id), BlockRegistry.TileFiredClay);
        return KilnIds.IsGlassVase(id) ? GlassPiece(BlownForm.Vase, id - KilnIds.VaseFirst) : null;
    }

    private static List<ModelBox> FixedOf(KilnPart part, int row) => part switch
    {
        KilnPart.BronzeWheel => BronzeFrame(),
        KilnPart.IronWheel => IronFrame(),
        KilnPart.BeltWheel => BeltFrame(),
        KilnPart.MotorWheel => MotorFrame(),
        KilnPart.GlassFurnace or KilnPart.GlassFurnaceLit => row == 0 ? FurnaceFoot() : FurnaceDome(),
        KilnPart.Marver => MarverTable(),
        _ => LehrHouse(),
    };

    /// <summary>Das ganze Gerät als Gegenstand: alle Felder und auch, was sich in der Welt dreht.</summary>
    public static List<ModelBox> KilnWorks(KilnPart part)
    {
        var l = FixedOf(part, 0);
        if (KilnIds.Kinds[(int)part].High > 1) l.AddRange(FixedOf(part, 1).Select(b => b with { Y0 = b.Y0 + 16, Y1 = b.Y1 + 16, Oy = b.Oy + 16 }));
        if (part <= KilnPart.MotorWheel)
            foreach (var m in WheelMoves(part))
                l.AddRange(m.Boxes.Select(b => b with { X0 = b.X0 + m.X, X1 = b.X1 + m.X, Ox = b.Ox + m.X, Y0 = b.Y0 + m.Y, Y1 = b.Y1 + m.Y, Oy = b.Oy + m.Y, Z0 = b.Z0 + m.Z, Z1 = b.Z1 + m.Z, Oz = b.Oz + m.Z }));
        return l;
    }

    /// <summary>Flacher runder Körper mit Deckel und Boden.</summary>
    private static void Drum(List<ModelBox> l, TurnAxis at, float r, float y0, float y1, int n, int side, int face, float bevel = 0.2f) =>
        Lathe(l, at, [(0, y0), (r - bevel, y0), (r, y0 + bevel), (r, y1 - bevel), (r - bevel, y1), (0, y1)], n, i => i is 0 or 4 ? face : side);

    /// <summary>Ring mit rechteckigem Querschnitt.</summary>
    private static void Hoop(List<ModelBox> l, TurnAxis at, float inner, float outer, float y0, float y1, int n, int tile) =>
        Lathe(l, at, [(inner, y0), (outer, y0), (outer, y1), (inner, y1), (inner, y0)], n, tile);

    private static TurnAxis AlongX(float x, float y, float z) => new(new(x, y, z), Vector3.UnitY, Vector3.UnitX, -Vector3.UnitZ);

    // ---------------- Töpferscheiben ----------------

    private static void WheelLegs(List<ModelBox> l, int wood, int rail)
    {
        foreach (float x in (float[])[0.9f, 13.5f])
            foreach (float z in (float[])[0.9f, 13.5f])
            {
                l.Add(Wb(x, 0, z, x + 1.6f, 10.4f, z + 1.6f, wood, x * 0.13f + z * 0.07f));
                l.Add(Wb(x - 0.2f, 0, z - 0.2f, x + 1.8f, 0.7f, z + 1.8f, rail, z * 0.1f));
            }
        foreach (float z in (float[])[1.1f, 13.7f]) l.Add(Wb(2.5f, 9, z, 13.5f, 10.2f, z + 1.2f, rail, z * 0.17f));
        foreach (float x in (float[])[1.1f, 13.7f]) l.Add(Wb(x, 9, 2.5f, x + 1.2f, 10.2f, 13.5f, rail, x * 0.11f));
        l.Add(Wb(2.5f, 1.1f, 1.2f, 13.5f, 2, 2.2f, rail, 0.6f));
    }

    /// <summary>Schale mit Schlicker auf einem Eckbrett, darin der Schwamm.</summary>
    private static void SlipBowl(List<ModelBox> l, float x, float y, float z)
    {
        l.Add(Wb(x - 1.9f, y, z - 1.9f, x + 1.8f, y + 0.45f, z + 1.8f, KlDark, 0.33f));
        Lathe(l, TurnAxis.At(x, y + 0.45f, z), Hollow([(0, 0), (0.8f, 0), (1.45f, 0.7f), (1.5f, 1.3f)], 0.25f), 10, BlockRegistry.TileFiredClay);
        Lathe(l, TurnAxis.At(x, y + 0.45f, z), [(1.15f, 0.95f), (0, 0.95f)], 10, GlassworksTiles.SlipOf(WorkKind.Clay));
        l.Add(Wt(new(x - 0.7f, y + 1.2f, z - 0.5f, x + 0.5f, y + 1.8f, z + 0.4f, Ck(Clutter.TileStraw)), ry: 25, rz: 8));
    }

    private static List<ModelBox> BronzeFrame()
    {
        var l = new List<ModelBox>();
        WheelLegs(l, KlOak, KlDark);
        // Querbalken mit dem oberen Lager, Schwelle mit der Pfanne unten
        l.Add(Wb(2.2f, 8.5f, 7, 13.8f, 9.5f, 9, KlOak, 0.2f));
        l.Add(Wb(2.2f, 0.1f, 6.9f, 13.8f, 1.1f, 9.1f, KlOak, 0.7f));
        Hoop(l, TurnAxis.At(8, 0, 8), 0.7f, 1.35f, 9.5f, 10, 10, KlBronze);
        Drum(l, TurnAxis.At(8, 0, 8), 1.1f, 1.1f, 1.6f, 10, KlBronze, KlBronze);
        l.Add(Wb(3.2f, 1.9f, 13.9f, 12.8f, 2.9f, 14.9f, KlDark, 0.15f)); // Fußraste
        SlipBowl(l, 13.6f, 10.2f, 13.6f);
        return l;
    }

    private static List<ModelBox> IronFrame()
    {
        var l = new List<ModelBox>();
        int iron = KlIron;
        for (int k = 0; k < 4; k++) // vier geschwungene Beine aus Guss
        {
            var (s, c) = MathF.SinCos((k + 0.5f) * MathF.PI / 2);
            Vector3 P(float r, float y) => new(8 + c * r, y, 8 + s * r);
            Ribbon(l, [P(7.1f, 9.9f), P(7.8f, 7.6f), P(7.5f, 5), P(7.4f, 2.6f), P(8.1f, 0.9f), P(9.1f, 0.2f)], new(-s, 0, c), 1.1f, 0.8f, iron);
            Ribbon(l, [P(7.4f, 1.9f), P(4, 1), P(0.8f, 0.9f)], new(-s, 0, c), 0.8f, 0.6f, iron);
            Ribbon(l, [P(7.2f, 9.3f), P(4, 9), P(1, 9)], new(-s, 0, c), 0.8f, 0.55f, iron);
        }
        Hoop(l, TurnAxis.At(8, 0, 8), 6.5f, 7.5f, 9.6f, 10.4f, 16, iron);
        Drum(l, TurnAxis.At(8, 0, 8), 1.2f, 0.4f, 1.5f, 10, iron, iron);
        Drum(l, TurnAxis.At(8, 0, 8), 1.2f, 8.6f, 9.6f, 10, iron, iron);
        // Tritt mit Gelenk und Stange zur Kurbel
        l.Add(new(6.2f, 0.7f, 11.6f, 9.8f, 1.1f, 15.6f, iron));
        for (int k = 0; k < 4; k++) l.Add(new(6.5f, 1.1f, 12 + k * 0.9f, 9.5f, 1.25f, 12.4f + k * 0.9f, KlBronze));
        WRod(l, new(8, 1, 12.2f), new(8, 1.9f, 9), 0.5f, iron);
        SlipBowl(l, 13.4f, 10.1f, 13.4f);
        return l;
    }

    private const float DriveY = 8, CountY = 2.4f, BeltX = 2.5f, BeltTop = 2.5f, BeltLow = 1.6f;

    private static List<ModelBox> BeltFrame()
    {
        var l = new List<ModelBox>();
        WheelLegs(l, KlOak, KlCast);
        l.Add(new(3.4f, 8.4f, 7.1f, 13.8f, 9.4f, 8.9f, KlCast));
        Hoop(l, TurnAxis.At(8, 0, 8), 0.7f, 1.35f, 9.4f, 9.9f, 10, KlBronze);
        l.Add(new(6.7f, 0, 6.7f, 9.3f, 0.9f, 9.3f, KlCast));
        Drum(l, TurnAxis.At(8, 0, 8), 0.95f, 0.9f, 1.3f, 10, KlBronze, KlBronze);
        // zwei Lagerböcke an der linken Seite: oben für die Welle, unten für die Vorgelegewelle
        l.Add(Wb(0.7f, 0, 6.9f, 1.5f, 9.4f, 9.1f, KlCast, 0.2f));
        l.Add(new(3.5f, 0, 6.9f, 4.3f, 9.4f, 9.1f, KlCast));
        foreach (float y in (float[])[DriveY, CountY])
            foreach (float x in (float[])[0.45f, 3.3f])
                Drum(l, AlongX(x, y, 8), 1.25f, 0, 1.2f, 10, KlBronze, KlBronze);
        // der Riemen: außen um beide Scheiben
        var belt = new List<Vector3>();
        float r0 = BeltTop + 0.12f, r1 = BeltLow + 0.12f, tilt = MathF.Asin((r0 - r1) / (DriveY - CountY));
        for (int k = 0; k <= 8; k++) { var (s, c) = MathF.SinCos(-tilt + (MathF.PI + 2 * tilt) * k / 8); belt.Add(new(BeltX, DriveY + s * r0, 8 + c * r0)); }
        for (int k = 0; k <= 6; k++) { var (s, c) = MathF.SinCos(MathF.PI + tilt + (MathF.PI - 2 * tilt) * k / 6); belt.Add(new(BeltX, CountY + s * r1, 8 + c * r1)); }
        belt.Add(belt[0]);
        Ribbon(l, belt, Vector3.UnitX, 0.95f, 0.22f, BlockRegistry.TileSteamLeather, open: false);
        SlipBowl(l, 13.6f, 10.2f, 13.6f);
        return l;
    }

    private static List<ModelBox> MotorFrame()
    {
        var l = new List<ModelBox>();
        var at = TurnAxis.At(8, 0, 8);
        int steel = Stainless.Tile(Stainless.TileBrushed);
        foreach (float x in (float[])[3.4f, 11])
            foreach (float z in (float[])[3.4f, 11])
                Drum(l, TurnAxis.At(x + 0.8f, 0, z + 0.8f), 1, 0, 1, 8, Ck(Clutter.TileLeather), Ck(Clutter.TileLeather));
        Lathe(l, at, [(0, 1), (5.6f, 1), (6.3f, 1.6f), (6.3f, 8.6f), (5.7f, 9.5f), (0, 9.5f)], 8, _ => KlCast, turn: 0.5f);
        Hoop(l, at, 6.25f, 6.5f, 7.6f, 8.1f, 8, steel);
        // Spritzwanne
        Lathe(l, at, [(4.6f, 9.5f), (7.4f, 9.6f), (7.75f, 10), (7.75f, 12), (7.45f, 12.2f), (7.3f, 12), (7.3f, 10.2f), (1.4f, 10)], 16, steel);
        // vorn: Blende mit Drehknopf, Lampe und Schild
        l.Add(new(5.9f, 3.4f, 14, 10.1f, 7, 14.45f, steel));
        Drum(l, new(new(7.1f, 5.6f, 14.45f), Vector3.UnitX, Vector3.UnitZ, -Vector3.UnitY), 0.75f, 0, 0.5f, 10, Ck(Clutter.TileLeather), Ck(Clutter.TileLeather));
        l.Add(new(7, 5.7f, 14.9f, 7.2f, 6.25f, 15.05f, steel));
        Drum(l, new(new(9.2f, 5.6f, 14.45f), Vector3.UnitX, Vector3.UnitZ, -Vector3.UnitY), 0.35f, 0, 0.3f, 8, KlBronze, Clutter.Tile(Clutter.TileLiquidRed));
        l.Add(new(6.6f, 3.8f, 14.45f, 9.4f, 4.4f, 14.55f, KlBronze));
        for (int k = 0; k < 4; k++) l.Add(new(5.6f, 3.2f + k * 1.1f, 1.6f, 10.4f, 3.7f + k * 1.1f, 1.85f, KlSoot)); // Lüftungsschlitze hinten
        // Pedal und sein Kabel
        l.Add(Wt(new(4.9f, 0.5f, 13.8f, 7.9f, 1, 15.9f, KlIron), rx: 10));
        l.Add(new(4.7f, 0, 13.7f, 8.1f, 0.4f, 16, Ck(Clutter.TileLeather)));
        Ribbon(l, [new(8.1f, 0.25f, 14.6f), new(9.8f, 0.2f, 14.2f), new(10.9f, 0.25f, 12.6f), new(10.8f, 1.4f, 11.6f)], Vector3.UnitY, 0.3f, 0.3f, Ck(Clutter.TileLeather));
        return l;
    }

    private static readonly ConcurrentDictionary<KilnPart, WheelMove[]> Moves = new();

    /// <summary>Was sich an dieser Scheibe dreht. Der erste Teil trägt den Ton.</summary>
    public static IReadOnlyList<WheelMove> WheelMoves(KilnPart part) => Moves.GetOrAdd(part, static p => p switch
    {
        KilnPart.BronzeWheel => [new(8, 0, 8, 1, 1, BronzeSpindle())],
        KilnPart.IronWheel => [new(8, 0, 8, 1, 1, IronSpindle())],
        KilnPart.BeltWheel => [new(8, 0, 8, 1, 1, BeltSpindle()), new(0, DriveY, 8, 0, 0.5f, DriveShaft()), new(0, CountY, 8, 0, 0.8f, CountShaft())],
        _ => [new(8, 0, 8, 1, 1, MotorSpindle())],
    });

    /// <summary>Der Scheibenkopf: glatte Platte mit eingedrehten Rillen und zwei Löchern für die Brennplatte.</summary>
    private static void WheelHead(List<ModelBox> l, float r, int tile)
    {
        float t = PotteryWheel.HeadTop;
        Lathe(l, TurnAxis.At(0, 0, 0), [(0, t - 1), (r - 0.5f, t - 1), (r, t - 0.6f), (r, t - 0.15f), (r - 0.15f, t), (4.4f, t), (4.3f, t - 0.1f), (4.1f, t - 0.1f), (4, t), (2.6f, t), (2.5f, t - 0.1f), (2.3f, t - 0.1f), (2.2f, t), (0, t)], 16, tile);
        foreach (int s in (int[])[-1, 1]) Lathe(l, TurnAxis.At(s * 4.9f, t, 0), [(0.28f, 0.03f), (0, 0.03f)], 8, KlSoot);
        Drum(l, TurnAxis.At(0, 0, 0), 1.4f, t - 1.9f, t - 1, 10, tile, tile);
    }

    private static List<ModelBox> BronzeSpindle()
    {
        var l = new List<ModelBox>();
        var at = TurnAxis.At(0, 0, 0);
        WheelHead(l, 5.5f, KlBronze);
        Lathe(l, at, [(0.55f, 1.4f), (0.55f, 10.2f)], 10, KlBronze);
        // Schwungrad: Bohlen in einem Bronzereifen, mit Keilen zum Auswuchten
        Lathe(l, at, [(0, 2.6f), (6, 2.6f), (6, 4.6f), (0, 4.6f)], 16, i => i == 1 ? KlBronze : KlOak);
        for (int k = 0; k < 4; k++) l.Add(new(-0.45f, 4.55f, 1, 0.45f, 4.95f, 5.6f, KlDark, RotY: k * 90 + 12, Grain: 2));
        for (int k = 0; k < 3; k++) l.Add(new(-0.5f, 4.5f, 4.6f, 0.5f, 5.3f, 5.4f, KlBronze, RotY: k * 120 + 55));
        Drum(l, at, 1.3f, 4.6f, 5.5f, 10, KlBronze, KlBronze);
        return l;
    }

    private static List<ModelBox> IronSpindle()
    {
        var l = new List<ModelBox>();
        var at = TurnAxis.At(0, 0, 0);
        WheelHead(l, 5.5f, KlIron);
        Lathe(l, at, [(0.5f, 1.3f), (0.5f, 10.2f)], 10, KlIron);
        Hoop(l, at, 4.7f, 6.1f, 2.5f, 4.5f, 16, KlIron);
        for (int k = 0; k < 5; k++) // geschwungene Speichen
        {
            var (s, c) = MathF.SinCos(k * MathF.Tau / 5);
            Vector3 P(float r, float side) => new(c * r - s * side, 3.5f, s * r + c * side);
            Ribbon(l, [P(0.8f, 0), P(2.2f, 0.55f), P(3.6f, 0.45f), P(4.9f, 0)], Vector3.UnitY, 1.1f, 0.65f, KlIron);
        }
        Drum(l, at, 1.35f, 2.6f, 4.4f, 10, KlIron, KlIron);
        l.Add(new(-0.3f, 1.55f, -0.3f, 0.3f, 2.15f, 1.5f, KlBronze)); // Kurbel, an ihr zieht der Tritt
        return l;
    }

    private static List<ModelBox> BeltSpindle()
    {
        var l = new List<ModelBox>();
        var at = TurnAxis.At(0, 0, 0);
        WheelHead(l, 5.5f, KlIron);
        Lathe(l, at, [(0.5f, 1.1f), (0.5f, 10.2f)], 10, KlIron);
        Lathe(l, at, [(0, 4.5f), (3.9f, 4.5f), (3.9f, 6.1f), (3.1f, 6.1f), (3, 5.5f), (1.3f, 5.5f), (1.2f, 6.3f), (0, 6.3f)], 16, KlCast);
        // Zahnkranz darunter, in ihn greift das Ritzel der Vorgelegewelle
        Hoop(l, at, 1.5f, 2.6f, 4, 4.5f, 16, KlBronze);
        for (int k = 0; k < 16; k++) l.Add(new(-0.2f, 3.7f, 1.55f, 0.2f, 4.05f, 2.55f, KlBronze, RotY: k * 22.5f));
        return l;
    }

    private static List<ModelBox> DriveShaft()
    {
        var l = new List<ModelBox>();
        Lathe(l, AlongX(0, 0, 0), [(0.75f, 0), (0.75f, 4.9f), (0, 4.9f)], 10, KlIron);
        Lathe(l, AlongX(0, 0, 0), [(0, 1.9f), (BeltTop, 1.9f), (BeltTop, 3.1f), (0, 3.1f)], 14, i => i == 1 ? KlIron : KlCast);
        for (int k = 0; k < 5; k++) foreach (float x in (float[])[1.84f, 3.02f]) l.Add(new(x, 1.1f, -0.45f, x + 0.14f, 1.9f, 0.45f, KlSoot, RotX: k * 72));
        return l;
    }

    private static List<ModelBox> CountShaft()
    {
        var l = new List<ModelBox>();
        Lathe(l, AlongX(0, 0, 0), [(0, 0.4f), (0.5f, 0.4f), (0.5f, 6.6f), (0, 6.6f)], 10, KlIron);
        Lathe(l, AlongX(0, 0, 0), [(0, 1.9f), (BeltLow, 1.9f), (BeltLow, 3.1f), (0, 3.1f)], 12, i => i == 1 ? KlIron : KlCast);
        Lathe(l, AlongX(0, 0, 0), [(0, 5.3f), (1.3f, 5.3f), (1.1f, 6.4f), (0, 6.4f)], 12, KlBronze);
        for (int k = 0; k < 10; k++) l.Add(new(5.35f, 1, -0.2f, 6.35f, 1.5f, 0.2f, KlBronze, RotX: k * 36));
        return l;
    }

    private static List<ModelBox> MotorSpindle()
    {
        var l = new List<ModelBox>();
        WheelHead(l, 5.5f, Stainless.Tile(Stainless.TileBrushed));
        Lathe(l, TurnAxis.At(0, 0, 0), [(0.6f, 9), (0.6f, 10.4f)], 10, KlIron);
        return l;
    }

    // ---------------- Der Ton auf der Scheibe ----------------

    /// <summary>In so vielen Stufen wächst ein Gefäß sichtbar.</summary>
    public const int ClaySteps = 30;

    private static readonly ConcurrentDictionary<(int Form, WheelPhase Phase, int Step, WorkKind Clay), ModelBox[]> Thrown = new();

    /// <summary>Der Ton in dieser Stufe (0 bis <see cref="ClaySteps"/>), um die Achse, die Unterseite bei 0.</summary>
    public static IReadOnlyList<ModelBox> ThrownClay(int form, WheelPhase phase, int step, WorkKind clay) => Thrown.GetOrAdd((form, phase, step, clay), static k =>
    {
        var f = PotteryWheel.Forms[k.Form];
        float t = k.Step / (float)ClaySteps, lump = PotteryWheel.LumpRadius(f), high = PotteryWheel.HeightAt(f, k.Phase, t), wide = MathF.Max(lump, f.Widest * 0.8f);
        var l = new List<ModelBox>();
        int wet = k.Phase == WheelPhase.Done ? WareTiles.Clay(BlockRegistry.TileClay, k.Clay switch { WorkKind.RedClay => (int)ClayHue.Earth, WorkKind.FireClay => (int)ClayHue.Fire, _ => 0 }) : GlassworksTiles.SlipOf(k.Clay);
        (float R, float Y)[] line;
        switch (k.Phase)
        {
            case WheelPhase.Center: // ein Kegel, der zur runden Kuppe wird
            {
                float foot = lump * (1.08f - 0.08f * t);
                line = [(0, 0), (foot, 0), (foot * (1.02f + 0.03f * t), high * 0.22f), (foot * (0.86f + 0.12f * t), high * 0.52f), (foot * (0.58f + 0.2f * t), high * 0.8f), (foot * (0.3f + 0.16f * t), high * 0.95f), (0, high)];
                break;
            }
            case WheelPhase.Open: // in der Mitte sinkt das Loch ein, die Wand weicht nach außen
            {
                float r = lump + (wide - lump) * t, hole = (0.25f + 0.55f * t) * r, floor = high - (high - 0.6f) * MathF.Min(1, t * 1.1f);
                line = [(0, 0), (r * 0.94f, 0), (r, high * 0.3f), (r * 0.98f, high * 0.8f), (r * 0.9f, high), (hole, high * 0.99f), (hole * 0.85f, floor + (high - floor) * 0.3f), (hole * 0.6f, floor), (0, floor)];
                break;
            }
            default:
            {
                float part = k.Phase == WheelPhase.Done ? 1 : t, wall = f.Wall + (wide * 0.3f - f.Wall) * (1 - part) * 0.8f;
                line = Hollow([.. f.Line.Select((p, i) => i == 0 ? (0f, 0f) : (wide + (p.R - wide) * part, p.Y * high / f.Height))], wall);
                break;
            }
        }
        Lathe(l, TurnAxis.At(0, 0, 0), line, 16, wet);
        return [.. l];
    });

    /// <summary>Der nasse Ring, an dem die Hand gerade arbeitet: um die Achse, auf Höhe 0.</summary>
    public static IReadOnlyList<ModelBox> WetRing(float r, WorkKind clay)
    {
        var l = new List<ModelBox>();
        // nass ist der Ton dunkel, in der Mitte steht ein Streifen Wasser und glänzt
        int wet = GlassworksTiles.RimOf((int)Dye.Black + 1), shine = GlassworksTiles.Tile(GlassworksTiles.Marble);
        if (r <= 0.3f)
        {
            Lathe(l, TurnAxis.At(0, 0, 0), [(1.5f, -0.05f), (1.1f, 0.14f)], 16, wet);
            Lathe(l, TurnAxis.At(0, 0, 0), [(1.1f, 0.14f), (0.8f, 0.2f)], 16, shine);
            Lathe(l, TurnAxis.At(0, 0, 0), [(0.8f, 0.2f), (0, 0.24f)], 12, wet);
            return l;
        }
        Lathe(l, TurnAxis.At(0, 0, 0), [(r + 0.05f, -0.8f), (r + 0.16f, -0.17f)], 16, wet);
        Lathe(l, TurnAxis.At(0, 0, 0), [(r + 0.16f, -0.17f), (r + 0.24f, 0), (r + 0.16f, 0.17f)], 16, shine);
        Lathe(l, TurnAxis.At(0, 0, 0), [(r + 0.16f, 0.17f), (r + 0.05f, 0.8f)], 16, wet);
        return l;
    }

    // ---------------- Glasmacherofen ----------------

    private const int FrontSide = 6; // von acht Seiten zeigt die siebte nach +Z

    private static void Octagon(List<ModelBox> l, (float R, float Y)[] line, int tile, bool front = true) =>
        Lathe(l, TurnAxis.At(8, 0, 8), line, 8, _ => tile, front ? 0 : FrontSide + 1, front ? 8 : 7);

    private static List<ModelBox> FurnaceFoot()
    {
        var l = new List<ModelBox>();
        int brick = KlBrick, fire = KlFire, soot = KlSoot;
        Octagon(l, [(0, 0), (7.4f, 0), (7.4f, 1.8f), (7, 2.1f)], BlockRegistry.TileOvStone);
        Octagon(l, [(7, 2.1f), (7, 16)], brick, front: false);
        // vorn das Schürloch: Wangen, Schwelle, Bogen aus hochkant gestellten Ziegeln
        l.Add(new(5.1f, 2.1f, 13.2f, 6, 16, 15, brick));
        l.Add(new(10, 2.1f, 13.2f, 10.9f, 16, 15, brick));
        l.Add(new(6, 2.1f, 13.2f, 10, 3, 15, fire));
        l.Add(new(6, 9.4f, 13.2f, 10, 16, 15, brick));
        for (int k = 0; k < 7; k++)
        {
            float a = (k - 3) * 27;
            l.Add(new(7.62f, 9.1f, 14.2f, 8.38f, 10.3f, 15.25f, fire, RotZ: a, Ox: 8, Oy: 7.2f, Oz: 14, Dv: k * 0.2f));
        }
        // der Feuerraum dahinter
        Octagon(l, [(5.9f, 11.5f), (5.9f, 2.4f), (0, 2.4f)], soot, front: false);
        Octagon(l, [(0, 11.5f), (5.9f, 11.5f)], soot);
        for (int k = 0; k < 5; k++) l.Add(new(3.6f + k * 2, 3.5f, 4, 4.3f + k * 2, 4, 13.2f, KlIron)); // Rost
        // Eisenbänder mit Schloss
        Lathe(l, TurnAxis.At(8, 0, 8), [(7, 12.2f), (7.16f, 12.2f), (7.16f, 13.2f), (7, 13.2f)], 8, KlIron);
        l.Add(new(7.2f, 12, 15.1f, 8.8f, 13.4f, 15.5f, KlIron));
        l.Add(new(6.9f, 12.5f, 15.3f, 9.1f, 12.9f, 15.75f, KlIron));
        // Hafenbank
        Octagon(l, [(5.9f, 16), (0, 16)], fire);
        return l;
    }

    /// <summary>Unterkante des Hafens und Stand des Glases darin (Pixel über dem unteren Feld).</summary>
    private const float PotFoot = 16, PotRim = 19.2f;

    private static List<ModelBox> FurnaceDome()
    {
        var l = new List<ModelBox>();
        int brick = KlBrick, fire = KlFire, soot = KlSoot;
        Octagon(l, [(7, 0), (7, 10)], brick, front: false);
        // vorn das Arbeitsloch über der Marmorbank
        l.Add(new(5.1f, 0, 13.2f, 6, 10, 15, brick));
        l.Add(new(10, 0, 13.2f, 10.9f, 10, 15, brick));
        l.Add(new(6, 0, 13.2f, 10, 2.2f, 15, brick));
        l.Add(new(6, 8.4f, 13.2f, 10, 10, 15, brick));
        for (int k = 0; k < 7; k++)
            l.Add(new(7.62f, 8.2f, 14.2f, 8.38f, 9.4f, 15.25f, fire, RotZ: (k - 3) * 27, Ox: 8, Oy: 6.2f, Oz: 14, Dv: k * 0.2f));
        l.Add(new(4.8f, 2.2f, 13.9f, 11.2f, 2.9f, 16, KlMarble));
        foreach (float x in (float[])[5.3f, 10.1f]) l.Add(new(x, 0.9f, 15, x + 0.6f, 2.2f, 15.7f, KlIron));
        // Gabel, in der die Pfeife beim Anwärmen liegt
        l.Add(new(9.4f, 2.9f, 15.2f, 9.7f, 4.4f, 15.5f, KlIron));
        l.Add(Wt(new(9, 4.3f, 15.2f, 9.3f, 5.2f, 15.5f, KlIron), rz: 25));
        l.Add(Wt(new(9.8f, 4.3f, 15.2f, 10.1f, 5.2f, 15.5f, KlIron), rz: -25));
        // Kuppel und Abzug
        Octagon(l, [(7.25f, 9.8f), (7.3f, 10.6f), (6.3f, 12.4f), (4.6f, 13.7f), (2.3f, 14.3f)], brick);
        Octagon(l, [(6.9f, 9.8f), (7.25f, 9.8f)], fire);
        Octagon(l, [(2.3f, 14), (2.3f, 15.2f), (2.7f, 15.3f), (2.7f, 16), (1.6f, 16), (1.6f, 14)], brick);
        Octagon(l, [(1.6f, 14.1f), (0, 14.1f)], soot);
        Lathe(l, TurnAxis.At(8, 0, 8), [(7.3f, 9.9f), (7.42f, 9.95f), (7.42f, 10.5f), (7.3f, 10.55f)], 8, KlIron);
        // innen: Futter, Gewölbe und der Hafen
        Octagon(l, [(5.9f, 9), (5.9f, 0)], soot, front: false);
        Octagon(l, [(0, 11.6f), (3.4f, 11), (5.9f, 8.9f)], soot);
        Lathe(l, TurnAxis.At(8, 0, 7.6f), [(2.9f, 0), (3.7f, 2.8f), (3.8f, PotRim - PotFoot), (3.3f, PotRim - PotFoot), (3.1f, 1), (0, 1)], 14, fire);
        return l;
    }

    // ---------------- Marmorplatte ----------------

    private const float MarverTop = 12.6f;

    private static List<ModelBox> MarverTable()
    {
        var l = new List<ModelBox>();
        int iron = KlIron;
        foreach (float x in (float[])[1.5f, 13.3f])
        {
            foreach (float z in (float[])[2.1f, 12.7f])
            {
                l.Add(new(x, 0.5f, z, x + 1.2f, 10.9f, z + 1.2f, iron));
                l.Add(new(x - 0.3f, 0, z - 0.3f, x + 1.5f, 0.5f, z + 1.5f, iron));
            }
            l.Add(new(x + 0.2f, 3, 3.3f, x + 1, 3.8f, 12.7f, iron));
        }
        l.Add(new(2.1f, 3.1f, 7.5f, 13.9f, 3.7f, 8.5f, iron));
        foreach (float z in (float[])[2.2f, 12.9f]) l.Add(new(2.7f, 9.9f, z, 13.3f, 10.8f, z + 0.9f, iron));
        foreach (float x in (float[])[1.7f, 13.5f]) l.Add(new(x, 9.9f, 3.3f, x + 0.8f, 10.8f, 12.7f, iron));
        // die Platte, oben leicht gefast
        l.Add(new(0.7f, 10.9f, 1.3f, 15.3f, MarverTop - 0.3f, 14.7f, KlMarble));
        l.Add(new(0.95f, MarverTop - 0.3f, 1.55f, 15.05f, MarverTop, 14.45f, KlMarble, Du: 0.02f));
        // vorn an der Stange: Zwackeisen und ein nasses Formholz
        l.Add(new(3.4f, 9.2f, 14.9f, 12.6f, 9.5f, 15.2f, iron));
        foreach (float x in (float[])[3.9f, 11.8f]) l.Add(new(x, 9.2f, 13.8f, x + 0.3f, 9.9f, 15, iron));
        Ribbon(l, [new(5.2f, 4.6f, 15.3f), new(5.3f, 8.4f, 15.35f), new(5.7f, 9.6f, 15.4f), new(6.1f, 8.4f, 15.35f), new(6.2f, 4.6f, 15.3f)], Vector3.UnitZ, 0.35f, 0.16f, iron);
        WRod(l, new(9.6f, 9.7f, 15.35f), new(9.6f, 6, 15.35f), 0.5f, KlOak);
        Lathe(l, new(new(9.6f, 4.9f, 15.6f), Vector3.UnitX, Vector3.UnitZ, -Vector3.UnitY), Hollow([(0, -1.1f), (0.8f, -1), (1.3f, -0.4f), (1.4f, 0.3f)], 0.35f), 10, KlDark);
        return l;
    }

    // ---------------- Kühlofen ----------------

    private const float LehrFloor = 6;

    private static List<ModelBox> LehrHouse()
    {
        var l = new List<ModelBox>();
        int brick = KlBrick, fire = KlFire, soot = KlSoot;
        l.Add(new(0.6f, 0, 0.6f, 15.4f, 0.8f, 15.4f, BlockRegistry.TileOvStone));
        // unten der Feuerkasten mit der Schüröffnung vorn
        l.Add(new(1, 0.8f, 1, 4.6f, 5.2f, 15, brick));
        l.Add(new(11.4f, 0.8f, 1, 15, 5.2f, 15, brick));
        l.Add(new(4.6f, 0.8f, 1, 11.4f, 5.2f, 3, soot));
        l.Add(new(4.6f, 0.8f, 3, 11.4f, 1.2f, 14.6f, soot));
        for (int k = 0; k < 4; k++) l.Add(new(5.1f + k * 1.6f, 1.7f, 3, 5.6f + k * 1.6f, 2.1f, 14.2f, KlIron));
        foreach (float x in (float[])[4.6f, 10.8f]) l.Add(new(x, 0.8f, 14.2f, x + 0.6f, 5.2f, 15.15f, fire));
        l.Add(new(0.8f, 5.2f, 0.8f, 15.2f, LehrFloor, 15.2f, fire)); // die Bank, auf der das Glas steht
        // Wangen, Rückwand und das Gewölbe
        l.Add(new(1, LehrFloor, 1, 2.3f, 11, 15, brick));
        l.Add(new(13.7f, LehrFloor, 1, 15, 11, 15, brick));
        l.Add(new(2.3f, LehrFloor, 1, 13.7f, 11, 2.2f, soot));
        var arch = new List<Vector3>();
        for (int k = 0; k <= 8; k++) { var (s, c) = MathF.SinCos(k * MathF.PI / 8); arch.Add(new(8 - c * 6.35f, 11 + s * 3.9f, 8)); }
        Ribbon(l, arch, Vector3.UnitZ, 14, 1.3f, brick);
        foreach (var (y, half) in ((float, float)[])[(11, 5.7f), (12.2f, 4.9f), (13.3f, 3.6f)]) l.Add(new(8 - half, y, 1.2f, 8 + half, y + 1.15f, 2.1f, soot));
        // ein Kranz aus Gewölbesteinen vorn, oben der Abzug
        var ring = new List<Vector3>();
        for (int k = 0; k <= 8; k++) { var (s, c) = MathF.SinCos(k * MathF.PI / 8); ring.Add(new(8 - c * 6.35f, 11 + s * 3.9f, 15.1f)); }
        Ribbon(l, ring, Vector3.UnitZ, 0.5f, 1.6f, fire);
        Hoop(l, TurnAxis.At(8, 0, 4.2f), 0.9f, 1.6f, 15, 16, 8, KlIron);
        Lathe(l, TurnAxis.At(8, 0, 4.2f), [(0.9f, 15.45f), (0, 15.45f)], 8, soot);
        // zwei Anker halten die Wangen zusammen
        foreach (float z in (float[])[4, 11.6f])
            foreach (float x in (float[])[0.7f, 15]) l.Add(new(x, 6.4f, z, x + 0.3f, 10.6f, z + 0.8f, KlIron));
        return l;
    }

    /// <summary>Was man in einem Ofen und auf der Platte sieht, neben dem festen Modell.</summary>
    private static IEnumerable<ModelBox> KilnShown(ushort block, IReadOnlyList<ItemStack> items)
    {
        var l = new List<ModelBox>();
        if (KilnIds.HoldsFlowers(block)) return VaseFlowers(l, block, items);
        if (!KilnIds.IsWorks(block)) return l;
        int facing = KilnIds.Of(block).Facing;
        if (KilnIds.IsMarver(block))
        {
            if (items.Count > 0 && !items[0].IsEmpty) Place(l, LyingTool(items[0].Id, 0), 8, MarverTop + 0.35f, 8, 0.62f);
            return TurnBoxes(facing, l);
        }
        if (KilnIds.IsWheel(block) || Glassworks.View([.. items]) is not { } v) return l;
        bool furnace = KilnIds.IsFurnace(block);
        // Brennstoff und Glut
        var fuel = v.Slots[0];
        (float x0, float x1, float z0, float z1, float y) = furnace ? (4.2f, 11.8f, 4.6f, 13f, 4f) : (5f, 11f, 4f, 13.8f, 2.1f);
        if (v.Lit) l.Add(new(x0, y, z0, x1, y + 0.7f, z1, BlockRegistry.TileOvGlow));
        if (!fuel.IsEmpty || v.Lit)
        {
            int n = System.Math.Clamp(2 + fuel.Count / 3, 2, 7), tile = fuel.Id == ItemIds.Firewood || Trees.IsLog(fuel.Id) ? BlockRegistry.TileLogSide : BlockRegistry.TileCharcoalPile;
            for (int k = 0; k < n; k++)
            {
                float cx = x0 + 1 + (k * 2.7f) % (x1 - x0 - 2), cz = z1 - 1.2f - (k * 3.1f) % (z1 - z0 - 2.4f), cy = y + 0.55f + (k > 3 ? 0.7f : 0);
                l.Add(new(cx - 0.9f, cy - 0.55f, cz - 0.7f, cx + 0.9f, cy + 0.55f, cz + 0.7f, v.Lit && k % 3 == 1 ? BlockRegistry.TileOvGlow : tile, RotX: k * 31, RotY: k * 67, RotZ: k * 17, Ox: cx, Oy: cy, Oz: cz));
            }
        }
        if (furnace)
        {
            var at = TurnAxis.At(8, PotFoot, 7.6f);
            if (v.Units > 0)
            {
                int glow = Glassworks.Glow(v.Temperature);
                float high = 1.1f + 1.75f * v.Units / Glassworks.PotHolds;
                Lathe(l, at, [(3.05f + high * 0.08f, high), (0, high)], 14, glow > 0 ? GlassworksTiles.Tile(GlassworksTiles.Hot + glow - 1) : GlassworksTiles.RimOf(v.Color));
            }
            if (!v.Slots[Glassworks.BatchSlot].IsEmpty) // das Gemenge liegt als Haufen darin
            {
                float foot = 1 + 1.75f * v.Units / Glassworks.PotHolds, r = System.Math.Min(2.9f, 1.3f + v.Slots[Glassworks.BatchSlot].Count * 0.12f);
                Lathe(l, at, [(r, foot), (r * 0.7f, foot + 0.7f), (r * 0.25f, foot + 1.2f), (0, foot + 1.25f)], 9,
                    v.Slots[Glassworks.BatchSlot].Id == ItemIds.GlassBatch ? Ck(Clutter.TilePaper) : GlassworksTiles.RimOf(v.Slots[Glassworks.BatchSlot].Hue));
            }
        }
        else
            for (int i = 0; i < Glassworks.LehrPieces; i++)
            {
                var piece = v.Slots[Glassworks.FirstPiece + i];
                if (KilnIds.FormOf(piece.Id) is not { } form) continue;
                int hot = piece.Data > Glassworks.AnnealSeconds * 2 / 3 ? GlassworksTiles.Tile(GlassworksTiles.Hot) : -1;
                Place(l, GlassPiece(form, KilnIds.ColorOf(piece), hot, around: true), i % 2 == 0 ? 5.3f : 10.7f, LehrFloor + 0.02f, i < 2 ? 11.2f : 5.6f, form == BlownForm.Vase ? 0.42f : 0.5f);
            }
        return KTurn(facing, l);
    }

    /// <summary>Blumen in einer Vase: Die Stiele stecken im Hals, der Strauß fächert sich darüber auf.</summary>
    private static List<ModelBox> VaseFlowers(List<ModelBox> l, ushort block, IReadOnlyList<ItemStack> items)
    {
        var plants = items.Where(i => !i.IsEmpty).Select(i => i.Id).ToList();
        float neck = KilnIds.IsGlassVase(block) ? 8.4f : KilnIds.WareOf(block) == WareForm.BellyVase ? 9.4f : 11.4f;
        for (int i = 0; i < plants.Count; i++)
        {
            if (PlantShape(plants[i]) is not { } shape) continue;
            var (x, z) = plants.Count == 1 ? (0f, 0f) : i switch { 0 => (-0.9f, 0.5f), 1 => (0.9f, 0.3f), _ => (0.1f, -0.9f) };
            Stand(l, shape, 8 + x, neck, 8 + z, plants.Count == 1 ? 8.5f : 6.4f, plants.Count == 1 ? 9.5f : 8.4f - i * 0.5f);
        }
        return l;
    }

    // ---------------- Blasformen ----------------

    /// <summary>Zweiteilige Form, hinten ein Scharnier, leicht geöffnet: In beiden Hälften sieht man das Stück als Hohlraum.</summary>
    private static List<ModelBox> BlowMold(BlownForm form, bool iron)
    {
        var l = new List<ModelBox>();
        var (line, _) = Outline(form);
        int body = iron ? KlIron : KlDark, cut = iron ? Stainless.Tile(Stainless.TileBrushed) : KlOak;
        float h = line[^1].Y + 1, r = line.Max(p => p.R) + 1.5f;
        l.Add(Wb(2.2f, 0, 3, 13.8f, 0.8f, 13, KlOak, 0.2f));
        foreach (int s in (int[])[-1, 1])
        {
            // die Hälfte steht im Ursprung: Scharnier bei (0, 0), der Hohlraum öffnet sich nach +X
            var half = new List<ModelBox>();
            var at = TurnAxis.At(0, 0, r);
            const int n = 12;
            void Turned(ReadOnlySpan<(float R, float Y)> path, int tile) => Lathe(half, at, path, n, _ => tile, n / 4, n / 2, 0.5f);
            Turned([(0, 0), (r, 0), (r, h), (line[^1].R, h)], body);
            for (int i = line.Length - 1; i > 0; i--) Turned([(line[i].R, line[i].Y + 1), (line[i - 1].R, line[i - 1].Y + 1)], cut);
            // die ebene Trennfläche neben dem Hohlraum
            void Flat(float a0, float a1, float y0, float y1)
            {
                if (y1 - y0 < 0.01f) return;
                const float q = 1.0353f; // bis an die Kante der zwölf Seiten
                float mid = (a0 + a1) / 2 * q, lean = (a1 - a0) / (y1 - y0) * q;
                half.Add(new(-0.1f, y0, r + mid, 0, y1, r + r * q, cut, Lean0: lean, Hide: OnlyRight));
                half.Add(new(-0.1f, y0, r - r * q, 0, y1, r - mid, cut, Lean1: -lean, Hide: OnlyRight));
            }
            Flat(0, 0, 0, 1);
            for (int i = 1; i < line.Length; i++) Flat(line[i - 1].R, line[i].R, line[i - 1].Y + 1, line[i].Y + 1);
            // zwei Reifen und der Griff
            foreach (float y in (float[])[1.4f, h - 1.6f]) Turned([(r, y), (r + 0.14f, y), (r + 0.14f, y + 0.7f), (r, y + 0.7f)], KlIron);
            float open = 24 * MathF.PI / 180;
            var (sin, cos) = MathF.SinCos(open);
            var hinge = new Vector3(8, 0.8f, 13.2f - 2 * r * cos);
            // links schaut die Trennfläche nach rechts, rechts nach links: dieselbe Hälfte um die Hochachse gewendet, der Hohlraum ist spiegelgleich
            var lay = s < 0 ? new TurnAxis(hinge, new(cos, 0, sin), Vector3.UnitY, new(-sin, 0, cos)) : new TurnAxis(hinge + new Vector3(sin, 0, cos) * 2 * r, new(-cos, 0, sin), Vector3.UnitY, new(-sin, 0, -cos));
            l.AddRange(Laid(half, lay));
            var side = -lay.X;
            var middle = hinge + new Vector3(s * sin, 0, cos) * r + side * (r + 0.1f) + Vector3.UnitY * (h * 0.5f);
            WRod(l, middle, middle + side * 1.6f, 0.5f, KlIron);
            WRod(l, middle + side * 1.6f - Vector3.UnitY * 1.1f, middle + side * 1.6f + Vector3.UnitY * 1.1f, 0.8f, KlOak);
        }
        float back = 13.2f - 2 * r * MathF.Cos(24 * MathF.PI / 180);
        foreach (float y in (float[])[2, h - 1]) Drum(l, TurnAxis.At(8, 0, back - 0.15f), 0.5f, y, y + 1.1f, 8, KlIron, KlIron);
        return l;
    }

    // ---------------- Töpferware ----------------

    /// <summary>Ein Gefäß, das es nur von der Scheibe gibt, roh oder gebrannt (die Kachel sagt es).</summary>
    public static List<ModelBox> WareShape(WareForm form, int tile)
    {
        var f = PotteryWheel.Forms[PotteryWheel.FormOf(KilnIds.RawWare(form))];
        var l = new List<ModelBox>();
        Lathe(l, TurnAxis.At(8, 0, 8), Hollow(f.Line, f.Wall), 16, tile);
        Vector3 P(float x, float y) => new(8 + x, y, 8);
        switch (form)
        {
            case WareForm.SmallAmphora:
                foreach (int s in (int[])[-1, 1])
                    Ribbon(l, [P(s * 1.5f, 11.6f), P(s * 2.9f, 11.9f), P(s * 3.9f, 11.1f), P(s * 3.9f, 9.7f), P(s * 3.3f, 8.9f)], Vector3.UnitZ, 1, 0.6f, tile);
                break;
            case WareForm.WineJug:
                Ribbon(l, [P(-2.1f, 9.9f), P(-3.5f, 10), P(-4.8f, 9), P(-5.1f, 7.2f), P(-4.6f, 5.6f), P(-3.7f, 5.1f)], Vector3.UnitZ, 1.1f, 0.6f, tile);
                // die Schnaupe, aus dem Rand gezogen
                Ribbon(l, [P(1.9f, 9.5f), P(2.9f, 10), P(3.9f, 10.9f)], Vector3.UnitZ, 1.3f, 0.4f, tile);
                foreach (int s in (int[])[-1, 1]) Ribbon(l, [new(9.7f, 10, 8 + s * 0.95f), new(10.8f, 10.5f, 8 + s * 0.85f), new(11.9f, 11.2f, 8 + s * 0.6f)], Vector3.UnitY, 1.1f, 0.35f, tile);
                break;
        }
        return l;
    }

    // ---------------- Glas ----------------

    /// <summary>Äußere Linie eines geblasenen Stücks und die Dicke seiner Wand.</summary>
    private static ((float R, float Y)[] Line, float Wall) Outline(BlownForm form) => form switch
    {
        BlownForm.Bottle => ([(0, 0.35f), (1.4f, 0.25f), (1.9f, 0), (2.5f, 0.25f), (2.6f, 0.9f), (2.6f, 6), (2.3f, 7.2f), (1.3f, 8.4f), (0.9f, 9.3f), (0.85f, 11), (1.25f, 11.1f), (1.25f, 11.8f)], 0.3f),
        BlownForm.Tumbler => ([(0, 0), (1.8f, 0), (2.05f, 0.25f), (2.2f, 2.5f), (2.5f, 5.6f)], 0.28f),
        BlownForm.Jug => ([(0, 0), (2.1f, 0), (2.5f, 0.4f), (3.5f, 2.6f), (3.6f, 4.2f), (3, 6), (2.1f, 7.4f), (2, 8.2f), (2.8f, 9.4f)], 0.3f),
        BlownForm.Vase => ([(0, 0), (2.3f, 0), (2.5f, 0.4f), (1.5f, 1.3f), (2.3f, 3.4f), (3.4f, 6), (3.5f, 8.2f), (2.6f, 10.4f), (2.1f, 11.4f), (2.3f, 12.3f), (3.4f, 13.1f)], 0.32f),
        BlownForm.Chimney => ([(1.9f, 0), (2, 0.9f), (2.7f, 2.1f), (2.9f, 3.4f), (2.4f, 5), (1.6f, 6.3f), (1.5f, 9.4f), (1.7f, 9.9f)], 0.25f),
        BlownForm.Ball => ([(0, 0), (1.5f, 0.35f), (2.6f, 1.25f), (3.3f, 2.5f), (3.4f, 3.5f), (3, 4.8f), (2.1f, 5.9f), (0.9f, 6.6f), (0.4f, 7), (0.5f, 7.5f)], 0.25f),
        _ => ([(0, 0.2f), (2, 0.1f), (2.7f, 0), (3.1f, 0.35f), (3.1f, 6.3f), (2.7f, 7.1f), (2.45f, 7.4f), (2.45f, 7.9f), (2.8f, 8), (2.8f, 8.6f)], 0.3f),
    };

    private static readonly ConcurrentDictionary<(BlownForm, int, int, bool), ModelBox[]> GlassPieces = new();

    /// <summary>Ein fertiges Stück auf dem Boden des Blocks; <paramref name="hot"/>: glüht in dieser Kachel; <paramref name="around"/>: um den Ursprung statt um die Blockmitte.</summary>
    public static IReadOnlyList<ModelBox> GlassPiece(BlownForm form, int color, int hot = -1, bool around = false) => GlassPieces.GetOrAdd((form, color, hot, around), static k =>
    {
        var (form, color, hot, around) = k;
        var l = new List<ModelBox>();
        float c = around ? 0 : 8;
        var (line, wall) = Outline(form);
        Blown(l, TurnAxis.At(c, 0, c), form, line, wall, hot >= 0 ? hot : GlassworksTiles.WallOf(color), hot >= 0 ? hot : GlassworksTiles.RimOf(color));
        return [.. l];
    });

    private static void Blown(List<ModelBox> l, TurnAxis at, BlownForm form, (float R, float Y)[] line, float wall, int thin, int rim, bool handle = true)
    {
        var all = form == BlownForm.Chimney ? [.. line, .. line.Reverse().Select(p => (p.R - wall, p.Y)), line[0]] : Hollow(line, wall, form == BlownForm.Ball ? wall : 0.5f);
        int n = line.Length;
        // Rand und Boden sind dicker und fangen mehr Licht
        Lathe(l, at, all, 14, i => i == n - 1 || i == n - 2 && form is BlownForm.Bottle or BlownForm.Jar || i >= all.Length - 2 || i <= (form == BlownForm.Chimney ? 0 : 1) ? rim : thin);
        if (form != BlownForm.Jug || !handle) return;
        Vector3 P(float x, float y) => at.O + at.X * x + at.Y * y;
        Ribbon(l, [P(-2.4f, 8.7f), P(-3.8f, 8.9f), P(-5, 7.9f), P(-5.1f, 6.3f), P(-4.4f, 4.9f), P(-3.3f, 4.5f)], at.Z, 0.75f, 0.55f, rim);
    }

    /// <summary>
    /// Das Glas an der Pfeife, Schritt für Schritt: der Posten, gewälzt, aufgeblasen, lang geschwenkt, in seiner Gestalt. Nach dem Schneiden hängt es am Boden, der offene Rand
    /// zeigt nach vorn. <paramref name="tip"/> ist das Ende der Pfeife, <paramref name="axis"/> zeigt von der Hand weg.
    /// </summary>
    private static void GlassGob(List<ModelBox> l, Vector3 tip, Vector3 axis, ItemStack pipe)
    {
        var form = Glassworks.FormOf(pipe);
        var done = Glassworks.Way(form).Take(Glassworks.Steps(pipe)).ToArray();
        int gathers = done.Count(s => s == GlassStep.Gather), blows = done.Count(s => s == GlassStep.Blow), most = Glassworks.Way(form).Count(s => s == GlassStep.Blow), glow = Glassworks.Glow(pipe.Data);
        bool rolled = done.Contains(GlassStep.Marver), swung = done.Contains(GlassStep.Swing), cut = done.Contains(GlassStep.Shear);
        int thin = glow > 0 ? GlassworksTiles.Tile(GlassworksTiles.Hot + glow - 1) : GlassworksTiles.WallOf(pipe.Hue), rim = glow > 0 ? thin : GlassworksTiles.RimOf(pipe.Hue);
        var (line, wall) = Outline(form);
        float high = line[^1].Y, wide = line.Max(p => p.R), size = gathers > 1 ? 1.25f : 1;
        axis = Vector3.Normalize(axis);
        if (cut) // umgeheftet: der Boden sitzt an der Pfeife
        {
            Lathe(l, TurnAxis.Along(tip - axis * 0.3f, axis), [(0.5f, 0), (0.9f, 0.45f)], 10, rim);
            Blown(l, TurnAxis.Along(tip, axis), form, line, wall, thin, rim, handle: done.Contains(GlassStep.Handle));
            return;
        }
        (float R, float Y)[] shape;
        if (blows == 0)
        {
            float r = (rolled ? 1.05f : 1.3f) * size, len = (rolled ? 4.2f : 3) * size;
            shape = rolled ? [(0, 0), (r * 0.75f, 0.25f), (r, 0.8f), (r, len * 0.75f), (0.55f, len), (0.45f, len + 0.5f)]
                : [(0, 0), (r * 0.6f, 0.25f), (r * 0.95f, len * 0.3f), (r, len * 0.55f), (r * 0.7f, len * 0.85f), (0.45f, len + 0.3f)];
        }
        else if (blows < most)
        {
            float r = wide * (swung ? 0.62f : 0.66f), len = high * (swung ? 0.8f : 0.55f);
            shape = [(0, 0), (r * 0.55f, len * 0.04f), (r * 0.92f, len * 0.18f), (r, len * 0.4f), (r * 0.85f, len * 0.66f), (r * 0.45f, len * 0.85f), (0.5f, len * 0.96f), (0.45f, len + 0.3f)];
        }
        else shape = [.. line, (line[^1].R * 0.7f, high + 0.35f), (0.5f, high + 0.7f), (0.45f, high + 1)]; // oben noch zur Pfeife hin geschlossen
        Lathe(l, TurnAxis.Along(tip + axis * (shape[^1].Y - 0.3f), -axis), shape, 14, thin);
    }

    // ---------------- Glasmacherpfeife ----------------

    /// <summary>Wo das Mundstück im Bild liegt: dieser Pixel von links und von unten, in der Mitte der Tiefe; von dort läuft das Rohr schräg nach rechts oben.</summary>
    public const float PipeMouthX = 1.1f;

    private static readonly Vector3 PipeMouth = new(PipeMouthX, PipeMouthX, 8), PipeWay = Vector3.Normalize(new(1, 1, 0));

    /// <summary>Länge der Pfeife im Bild (Pixel).</summary>
    public const float PipeLength = 13.6f;

    /// <summary>Pfeife: eisernes Rohr mit Mundstück und Holzhülse, vorn das Glas in seinem Zustand.</summary>
    public static List<ModelBox> BlowPipe(ItemStack pipe)
    {
        var l = new List<ModelBox>();
        var at = TurnAxis.Along(PipeMouth, PipeWay);
        Lathe(l, at, [(0, 0), (0.42f, 0), (0.42f, 0.9f), (0.3f, 1.3f)], 10, KlBronze);
        Lathe(l, at, [(0.3f, 1.3f), (0.3f, PipeLength - 1.2f), (0.46f, PipeLength - 0.7f), (0.46f, PipeLength)], 10, KlIron);
        Lathe(l, at, [(0.46f, PipeLength), (0, PipeLength)], 10, KlSoot);
        Lathe(l, at, [(0.3f, 2.9f), (0.5f, 3), (0.58f, 4.2f), (0.52f, 5.6f), (0.58f, 6.9f), (0.3f, 7)], 10, KlOak);
        if (pipe.Id == KilnIds.LoadedPipe) GlassGob(l, PipeMouth + PipeWay * (PipeLength - 0.25f), PipeWay, pipe);
        return l;
    }

    private static readonly ConcurrentDictionary<(ushort, int, byte), IReadOnlyList<ModelBox>> KilnForms = new();
    private static readonly ConcurrentDictionary<(ushort, int, byte), MeshData> KilnMeshes = new();

    /// <summary>Ein Block des Pakets als Gegenstand: das ganze Gerät, sonst das Stück, wie es steht.</summary>
    private static IReadOnlyList<ModelBox>? KilnBlockItem(ushort id) => KilnIds.IsWorks(id) ? KilnForm(new ItemStack(id, 1)) : KilnBlock(id);

    /// <summary>Netz von Pfeife und farbigem Glas in ihrem Zustand; null für alles, was aussieht wie im Katalog.</summary>
    private static MeshData? KilnMesh(ItemStack s) => KilnItem(s) is not { } form ? null : KilnMeshes.GetOrAdd((s.Id, KilnIds.IsPipe(s.Id) ? Glassworks.Look(s) : 0, s.Hue), _ =>
    {
        var m = new MeshData();
        Emit(m, Separate(form), -0.5f, -0.5f, -0.5f, 1, 0);
        return m;
    });

    /// <summary>Feuer und Rauch der Öfen.</summary>
    public static IReadOnlyList<FireSpot> KilnFlames(ushort id)
    {
        int facing = KilnIds.Of(id).Facing;
        FireSpot Spot(FireLook look, float x, float y, float z, float width, float height, bool smoke)
        {
            (x, z) = Anvils.Turn(facing, x, z);
            return new FireSpot(look, x, y, z, width, height, smoke);
        }
        return KilnIds.IsTop(id) ? [Spot(FireLook.Flame, 8, 0.3f, 3.6f, 3, 5, false), Spot(FireLook.Smoke, 8, 15.8f, 8, 2.8f, 0, true)]
            : KilnIds.IsFurnace(id) ? [Spot(FireLook.Flame, 8, 4.6f, 8.6f, 6.5f, 5.2f, false)]
            : [Spot(FireLook.Flame, 8, 2.5f, 9, 4.6f, 2.5f, false), Spot(FireLook.Smoke, 8, 15.8f, 4.2f, 2.2f, 0, true)];
    }

    /// <summary>Form eines Gegenstands des Pakets, in seinem Zustand; null, wenn er keinen eigenen Zustand zeigt.</summary>
    public static IReadOnlyList<ModelBox>? KilnItem(ItemStack s) => !KilnIds.IsPipe(s.Id) && !KilnIds.IsTinted(s.Id) ? null
        : KilnForms.GetOrAdd((s.Id, KilnIds.IsPipe(s.Id) ? Glassworks.Look(s) : 0, s.Hue), static k =>
            KilnForm(KilnIds.IsPipe(k.Item1) ? Glassworks.Looking(k.Item1, k.Item2) with { Hue = k.Item3 } : new ItemStack(k.Item1, 1) { Hue = k.Item3 })!);

    public static IReadOnlyList<ModelBox>? KilnForm(ItemStack s)
    {
        if (KilnIds.IsPipe(s.Id)) return BlowPipe(s);
        if (KilnIds.IsRawWare(s.Id)) return WareShape((WareForm)(s.Id - KilnIds.RawWareFirst), BlockRegistry.TileClay);
        if (KilnIds.FormOf(s.Id) is { } form) return GlassPiece(form, KilnIds.ColorOf(s));
        if (s.Id == KilnIds.Cullet) return Cullet(KilnIds.ColorOf(s));
        if (!KilnIds.IsWorks(s.Id)) return null;
        var part = KilnIds.Of(s.Id).Kind.Part;
        return MfFit(KilnWorks(part), KilnIds.IsFurnace(s.Id) ? 16 : 15);
    }

    /// <summary>Ein Haufen Scherben: krumme Stücke Wand, dick und dünn.</summary>
    private static List<ModelBox> Cullet(int color)
    {
        var l = new List<ModelBox>();
        int thin = GlassworksTiles.WallOf(color), rim = GlassworksTiles.RimOf(color);
        (float X, float Y, float Z, float W, float D, float Rx, float Ry, float Rz)[] shards =
        [
            (7.2f, 0.5f, 8.4f, 4.6f, 3.4f, 6, 20, -4), (10.4f, 0.7f, 6.4f, 3.6f, 2.6f, -12, 65, 9), (5.2f, 0.7f, 6, 3.2f, 2.6f, 14, 110, 8), (8.4f, 1.5f, 7.2f, 3.4f, 2.8f, -20, 150, 16),
            (10, 0.6f, 10, 3, 2.2f, 9, 200, -12), (5.6f, 1.1f, 9.8f, 2.6f, 2.4f, 24, 240, -18), (7.6f, 2, 9, 2.4f, 1.8f, 35, 300, 22), (8.8f, 2.1f, 6, 2, 1.6f, -38, 20, -26),
        ];
        int i = 0;
        foreach (var p in shards)
        {
            float thick = i % 3 == 0 ? 0.45f : 0.28f;
            l.Add(new(p.X - p.W / 2, p.Y - thick / 2, p.Z - p.D / 2, p.X + p.W / 2, p.Y + thick / 2, p.Z + p.D / 2, i % 3 == 0 ? rim : thin, RotX: p.Rx, RotY: p.Ry, RotZ: p.Rz, Ox: p.X, Oy: p.Y, Oz: p.Z,
                Cut0: i % 2 == 0 ? 0.35f : -0.25f, Cut1: i % 2 == 0 ? -0.4f : 0.5f));
            i++;
        }
        return l;
    }
}

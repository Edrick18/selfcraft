using Selfcraft.Core.Content;
using Selfcraft.Core.World;
using T = Selfcraft.Core.Content.SteelTiles;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Körper des Pakets Steel. Festes steht im Chunk-Netz (Maße 0–16, vorn ist Süden wie bei den Öfen); was sich bewegt, zeichnet der SteelRenderer aus den Teilen
/// unten: die Birne um ihre Zapfen, Handrad, Arbeitstür mit Gegengewicht, Rührhaken, Bad und Kokillenfüllung.
/// </summary>
public static partial class Models
{
    private static int Sl(int k) => T.Tile(k);

    // ---------------- Festes ----------------

    /// <summary>Block im Chunk-Netz.</summary>
    public static IReadOnlyList<ModelBox>? SteelBlock(ushort id)
    {
        if (!SteelIds.Is(id) || SteelIds.IsCable(id)) return null; // Kabel richten sich nach den Nachbarn
        bool hot = SteelIds.IsHot(id);
        var l = new List<ModelBox>();
        if (SteelIds.IsFirebox(id)) FireboxShape(l, hot);
        else if (SteelIds.IsHearth(id)) HearthShape(l, hot);
        else if (SteelIds.IsFlue(id)) FlueShape(l, hot);
        else if (SteelIds.IsStand(id)) StandShape(l, SteelIds.IsTop(id));
        else if (SteelIds.IsVessel(id)) VesselSeat(l, SteelIds.IsTop(id));
        else if (SteelIds.IsMold(id)) IngotMoldShape(l);
        else return null;
        return Separate(SlTurn(Facings.Of(id), l));
    }

    /// <summary>In der Hand, am Boden und als Symbol: Lagerbock und Birne ganz, der Herd mit seiner Tür.</summary>
    public static IReadOnlyList<ModelBox>? SteelItem(ushort id)
    {
        if (SteelIds.IsCable(id)) return null;
        var l = new List<ModelBox>();
        switch (id)
        {
            case SteelIds.Stand:
                StandShape(l, false);
                Higher(StandParts(true), 16);
                Higher(TiltWheel, StandWheelY + 16, 8, StandWheelZ);
                break;
            case SteelIds.Vessel:
                Higher(VesselBody, 15, 8, 8);
                Higher(VesselBath(T.Lining), 15, 8, 8);
                break;
            case SteelIds.Hearth:
                HearthShape(l, false);
                Higher(FurnaceDoor, 0);
                break;
            default: return SteelBlock(id);
        }
        return Separate(l);

        void Higher(IReadOnlyList<ModelBox> parts, float y, float x = 0, float z = 0)
        {
            foreach (var b in parts)
                l.Add(b with { X0 = b.X0 + x, X1 = b.X1 + x, Y0 = b.Y0 + y, Y1 = b.Y1 + y, Z0 = b.Z0 + z, Z1 = b.Z1 + z, Ox = b.Ox + x, Oy = b.Oy + y, Oz = b.Oz + z });
        }

        static List<ModelBox> StandParts(bool top)
        {
            var s = new List<ModelBox>();
            StandShape(s, top);
            return s;
        }
    }

    /// <summary>Wie <see cref="TurnBoxes"/>, dazu drehen die Kippachsen mit (je Teil nur eine Achse, um die Hochachse gedrehte bleiben, wie sie sind).</summary>
    private static ModelBox[] SlTurn(int facing, IReadOnlyList<ModelBox> parts) => [.. TurnBoxes(facing, parts).Select(p => (facing & 3) switch
    {
        1 => p with { RotX = -p.RotZ, RotZ = p.RotX },
        2 => p with { RotX = -p.RotX, RotZ = -p.RotZ },
        3 => p with { RotX = p.RotZ, RotZ = -p.RotX },
        _ => p,
    })];

    /// <summary>Gewölbe quer zur Flamme in drei Stufen; es läuft über alle drei Teile des Ofens.</summary>
    private static void FurnaceVault(List<ModelBox> l, float y)
    {
        l.Add(new(0, y, 0.9f, 16, y + 1.1f, 15.1f, OvFire));
        l.Add(new(0, y + 1.1f, 2.6f, 16, y + 2, 13.4f, OvFire));
        l.Add(new(0, y + 2, 5, 16, y + 2.6f, 11, OvFire));
    }

    /// <summary>Eiserne Anker: Ständer vorn und hinten, über dem Gewölbe mit einer Zugstange verbunden.</summary>
    private static void FurnaceStays(List<ModelBox> l, float top, params float[] at)
    {
        foreach (float x in at)
        {
            l.Add(new(x - 0.55f, 0.4f, 15.6f, x + 0.55f, top + 0.6f, 16, OvIron));
            l.Add(new(x - 0.55f, 0.4f, 0, x + 0.55f, top + 0.6f, 0.4f, OvIron));
            l.Add(new(x - 0.25f, top, 0.3f, x + 0.25f, top + 0.45f, 15.7f, Sl(T.Machined)));
            foreach (float z in (float[])[15.7f, -0.05f]) l.Add(new(x - 0.4f, top - 0.18f, z, x + 0.4f, top + 0.62f, z + 0.35f, OvIron)); // Muttern
        }
    }

    /// <summary>Mauer mit einer Öffnung vorn: Leib, Laibung, hinten der Grund der Öffnung.</summary>
    private static void FurnaceWall(List<ModelBox> l, float y0, float y1, float x0, float x1, float low, float high, float back, int inside, int floor)
    {
        l.Add(new(0, y0, 0.4f, 16, y1, back, OvBrick));
        l.Add(new(0, y0, back, x0, y1, 15.6f, OvBrick));
        l.Add(new(x1, y0, back, 16, y1, 15.6f, OvBrick));
        l.Add(new(x0, y0, back, x1, low, 15.6f, OvBrick, TopTile: floor));
        l.Add(new(x0, high, back, x1, y1, 15.6f, OvBrick));
        l.Add(new(x0, low, back, x1, high, back + 0.25f, inside));
        foreach (var (a, b) in ((float, float)[])[(x0, x0 + 0.2f), (x1 - 0.2f, x1)]) l.Add(new(a, low, back + 0.25f, b, high, 15.4f, OvFireSoot));
        l.Add(new(x0 + 0.2f, high - 0.2f, back + 0.25f, x1 - 0.2f, high, 15.4f, OvFireSoot));
    }

    /// <summary>Feuerung: unten das Aschenloch, darüber der Rost mit Kohle hinter einer eisernen Schürtür mit Schieber.</summary>
    private static void FireboxShape(List<ModelBox> l, bool lit)
    {
        int glow = lit ? OvGlow : OvSoot;
        l.Add(new(0, 0, 0.2f, 16, 1, 15.8f, OvFoot));
        FurnaceWall(l, 1, 6, 4, 12, 1.4f, 5, 7, OvSoot, BlockRegistry.TileAsh); // Aschenloch
        FurnaceWall(l, 6, 12.6f, 4.6f, 11.4f, 6.9f, 10.8f, 9, glow, glow);
        FurnaceVault(l, 12.6f);
        for (int i = 0; i < 5; i++) l.Add(new(4.5f + i * 1.55f, 5.05f, 7.3f, 5.3f + i * 1.55f, 5.75f, 15.2f, OvIron)); // Roststäbe
        // Kohle auf dem Rost
        l.Add(new(4.9f, 6.9f, 9.4f, 11.1f, 8, 14.2f, lit ? OvGlow : OvCoal));
        l.Add(new(5.4f, 7.9f, 10, 7.8f, 9, 12.4f, OvCoal, RotY: 18, Ox: 6.6f, Oy: 8, Oz: 11));
        l.Add(new(8.4f, 7.9f, 10.8f, 10.6f, 8.8f, 13, lit ? OvGlow : OvCoal, RotY: -24, Ox: 9.5f, Oy: 8, Oz: 12));
        // Rahmen der Tür, die Tür steht offen zur Seite
        l.Add(new(3.7f, 6, 15.6f, 4.6f, 11.6f, 16, OvIron));
        l.Add(new(11.4f, 6, 15.6f, 12.3f, 11.6f, 16, OvIron));
        l.Add(new(4.6f, 10.8f, 15.6f, 11.4f, 11.6f, 16, OvIron));
        l.Add(new(3.9f, 6, 15.5f, 12.1f, 6.7f, 16.6f, Sl(T.Machined))); // Schürplatte
        // Tür angelehnt: zwei Bänder, Zuglöcher, Griff
        l.Add(new(4.7f, 9, 15.3f, 11.3f, 10.75f, 15.7f, Sl(T.Cast)));
        foreach (float x in (float[])[5.8f, 8, 10.2f]) l.Add(new(x - 0.35f, 9.5f, 15.65f, x + 0.35f, 10.2f, 15.78f, lit ? OvGlow : OvSoot));
        l.Add(new(6.8f, 9.05f, 15.7f, 9.2f, 9.35f, 16.1f, Sl(T.Machined)));
        FurnaceStays(l, 14.2f, 1.6f, 14.4f);
    }

    /// <summary>Höhe des Herdbodens, der Öffnung und ihrer halben Breite (für Tür, Bad und Haken).</summary>
    public const float HearthFloor = 5.6f, HearthTop = 10.2f, HearthHalf = 4.2f;

    /// <summary>Herd: die Mulde für das Eisen, davor die Schaffplatte; die Tür hängt am Hebel und gehört dem Zeichner.</summary>
    private static void HearthShape(List<ModelBox> l, bool lit)
    {
        l.Add(new(0, 0, 0.2f, 16, 1, 15.8f, OvFoot));
        FurnaceWall(l, 1, 12.2f, 8 - HearthHalf, 8 + HearthHalf, HearthFloor, HearthTop, 2.4f, lit ? OvGlow : OvFireSoot, Sl(T.Crust));
        FurnaceVault(l, 12.2f);
        // eiserne Verkleidung unten, mit Nietköpfen, und der Schlackenstich
        l.Add(new(2.6f, 1.2f, 15.6f, 13.4f, 4.6f, 15.85f, OvPlate));
        foreach (float x in (float[])[3.3f, 5.4f, 10.6f, 12.7f])
            foreach (float y in (float[])[1.8f, 4]) l.Add(new(x - 0.25f, y - 0.25f, 15.85f, x + 0.25f, y + 0.25f, 16.05f, OvIron));
        l.Add(new(7.3f, 1.8f, 15.7f, 8.7f, 3.1f, 16, lit ? OvGlow : OvSoot));
        l.Add(new(6.7f, 1.2f, 15.7f, 9.3f, 1.7f, 16.8f, Sl(T.Cast)));
        // Schaffplatte und Rahmen der Öffnung
        l.Add(new(2.9f, 4.8f, 15.2f, 13.1f, 5.6f, 16.9f, Sl(T.Machined)));
        foreach (float s in (float[])[-1, 1]) l.Add(new(MathF.Min(8 + s * 4.2f, 8 + s * 5.1f), 5.6f, 15.6f, MathF.Max(8 + s * 4.2f, 8 + s * 5.1f), 11, 16, OvIron));
        l.Add(new(3.8f, 10.2f, 15.6f, 12.2f, 11, 15.95f, OvIron));
        l.Add(new(3.4f, 11, 15.6f, 12.6f, 12.1f, 15.7f, OvStreak)); // Ruß über der Öffnung
        // Bock des Türhebels auf dem Gewölbe
        foreach (float z in (float[])[10.6f, 12]) l.Add(new(7.7f, 13.6f, z, 8.3f, 15.9f, z + 0.6f, Sl(T.Cast)));
        FurnaceStays(l, 13.8f, 1.6f, 14.4f);
    }

    /// <summary>Fuchs: das Gewölbe fällt ab und führt in den Schacht, auf dem der Schornstein steht; vorn die Putzklappe und der Zugschieber.</summary>
    private static void FlueShape(List<ModelBox> l, bool lit)
    {
        l.Add(new(0, 0, 0.2f, 16, 1, 15.8f, OvFoot));
        l.Add(new(0, 1, 0.4f, 16, 8.6f, 15.6f, OvBrick));
        l.Add(new(0.5f, 8.6f, 0.9f, 15.5f, 10.4f, 15.1f, OvBrick));
        l.Add(new(1.4f, 10.4f, 1.4f, 14.6f, 12.4f, 14.6f, OvBrick));
        l.Add(new(2, 12.4f, 2, 14, 16, 14, OvBrick));
        // Stirn zum Herd: der gemauerte Bogen, unter dem die Flamme durchzieht
        foreach (float x in (float[])[0, 15]) l.Add(new(x, 8.6f, 3, x + 1, 12.2f, 13, OvFire));
        l.Add(new(1.6f, 12.3f, 1.6f, 14.4f, 13.1f, 14.4f, OvPlate)); // Eisenreif am Schacht
        foreach (float x in (float[])[3, 8, 13])
            foreach (float z in (float[])[1.45f, 14.35f]) l.Add(new(x - 0.25f, 12.45f, z, x + 0.25f, 12.95f, z + 0.2f, OvIron));
        // Putzklappe mit Vorreiber
        l.Add(new(4.6f, 2.4f, 15.6f, 11.4f, 7.4f, 15.9f, OvIron));
        l.Add(new(5.2f, 3, 15.8f, 10.8f, 6.8f, 16.2f, Sl(T.Cast)));
        l.Add(new(7.6f, 4.4f, 16.2f, 8.4f, 5.4f, 16.6f, Sl(T.Machined)));
        l.Add(new(7.2f, 4.7f, 16.4f, 10.4f, 5.1f, 16.7f, Sl(T.Machined)));
        if (lit) l.Add(new(5.6f, 3.3f, 16.15f, 6.2f, 3.6f, 16.35f, OvGlow));
        // Zugschieber: flaches Blech, das vorn aus dem Schacht ragt
        l.Add(new(5, 14.2f, 13.2f, 11, 14.6f, 15.6f, OvPlate));
        l.Add(new(7.3f, 14.1f, 15.4f, 8.7f, 14.7f, 16.4f, Sl(T.Machined)));
        FurnaceStays(l, 9.4f, 1.6f, 14.4f);
    }

    /// <summary>Höhe der Zapfen über dem Boden des unteren Blocks; Achse des Handrads im oberen Block.</summary>
    public const float VesselPivot = 17, StandWheelY = 8.6f, StandWheelZ = 11.6f;

    /// <summary>Lagerbock aus Grauguss: zwei gespreizte Beine mit Riegeln, oben das Lager, darüber Schneckentrieb mit Handrad; innen das Windrohr zum Zapfen.</summary>
    private static void StandShape(List<ModelBox> l, bool top)
    {
        int cast = Sl(T.Cast), blank = Sl(T.Machined);
        if (!top)
        {
            l.Add(new(3, 0, 0.6f, 13, 1.3f, 15.4f, cast));
            foreach (float x in (float[])[4.2f, 11.8f])
                foreach (float z in (float[])[1.6f, 14.4f]) l.Add(new(x - 0.5f, 1.3f, z - 0.5f, x + 0.5f, 2, z + 0.5f, blank)); // Ankerschrauben
            foreach (float s in (float[])[-1, 1])
                foreach (float x in (float[])[3.6f, 10.4f]) // zwei Wangen, dazwischen läuft das Rohr
                {
                    l.Add(new(x, 0.8f, 8 + s * 5.6f - 1.1f, x + 2, 16.6f, 8 + s * 5.6f + 1.1f, cast, RotX: -s * 14.5f, Ox: x + 1, Oy: 1, Oz: 8 + s * 5.6f));
                    l.Add(new(x + 0.6f, 1.1f, 8 + s * 5.6f - 1.5f, x + 1.4f, 16.2f, 8 + s * 5.6f + 1.5f, cast, RotX: -s * 14.5f, Ox: x + 1, Oy: 1, Oz: 8 + s * 5.6f));
                }
            foreach (float x in (float[])[3.8f, 10.6f])
            {
                l.Add(new(x, 4.6f, 3.6f, x + 1.6f, 5.8f, 12.4f, cast));
                l.Add(new(x, 10, 4.9f, x + 1.6f, 11, 11.1f, cast));
            }
            // Windrohr: quer durch den Bock, wo Gebläse und Dampf ansetzen, dann hinauf zum hohlen Zapfen
            MfRoll(l, 0.8f, 15.2f, 7.6f, 8, 1.7f, Sl(T.Band));
            foreach (float x in (float[])[0, 14.9f]) MfRoll(l, x + 0.2f, x + 0.9f, 7.6f, 8, 2.6f, blank);
            MfDiscFlat(l, 8, 8, 7.6f, 15.4f, 1.5f, Sl(T.Band));
            MfDiscFlat(l, 8, 8, 11.6f, 12.4f, 2.1f, blank);
            l.Add(new(3.4f, 14.6f, 4.6f, 12.6f, 16, 11.4f, cast)); // Lagerstuhl
            return;
        }
        // Lager: Unterschale, Deckel mit zwei Schrauben, Schmiervase
        l.Add(new(3.4f, 0, 4.6f, 12.6f, 0.8f, 11.4f, cast));
        MfRoll(l, 0, 16, VesselPivot - 16, 8, 2, blank);
        MfRoll(l, 3.8f, 12.2f, VesselPivot - 16, 8, 3.1f, cast);
        foreach (float z in (float[])[4.7f, 10.1f])
        {
            l.Add(new(6.8f, 0.8f, z, 9.2f, 2.2f, z + 1.2f, cast));
            l.Add(new(7.5f, 2.2f, z + 0.1f, 8.5f, 3, z + 1.1f, blank));
        }
        l.Add(new(7.4f, 3.9f, 7.4f, 8.6f, 5.4f, 8.6f, OvCopper));
        // Säule mit Schneckenkasten und Welle des Handrads
        foreach (float x in (float[])[4, 10.8f]) l.Add(new(x, 0.8f, 7, x + 1.2f, 9.6f, 9, cast));
        l.Add(new(4, 6.2f, 6.2f, 12, 10.6f, 10.2f, cast));
        l.Add(new(4.6f, 10.6f, 6.8f, 11.4f, 11.2f, 9.6f, cast));
        foreach (float x in (float[])[4.7f, 11.3f])
            foreach (float y in (float[])[6.9f, 9.9f]) l.Add(new(x - 0.3f, y - 0.3f, 10.2f, x + 0.3f, y + 0.3f, 10.45f, blank));
        MfDisc(l, 8, StandWheelY, 10.2f, 10.9f, 1.4f, cast);
        MfDisc(l, 8, StandWheelY, 10.9f, StandWheelZ + 0.2f, 0.6f, blank);
        // Schneckenrad seitlich am Zapfen
        foreach (float x in (float[])[1.5f, 13.5f]) MfRoll(l, x, x + 1, VesselPivot - 16, 8, 4.2f, Sl(T.Machined));
    }

    /// <summary>Unter der Birne liegt ein Sandbett mit erstarrten Spritzern; oben ragen nur die Zapfen in den Block.</summary>
    private static void VesselSeat(List<ModelBox> l, bool top)
    {
        if (top)
        {
            foreach (var (a, b) in ((float, float)[])[(0, 0.9f), (15.1f, 16)]) MfRoll(l, a, b, VesselPivot - 16, 8, 2, Sl(T.Machined));
            return;
        }
        l.Add(new(0.6f, 0, 0.6f, 15.4f, 0.7f, 15.4f, OvSand));
        l.Add(new(1.6f, 0.7f, 1.6f, 14.4f, 1.2f, 14.4f, OvSand));
        foreach (var (x, z, r) in ((float, float, float)[])[(4, 11.6f, 1.1f), (9.8f, 12.6f, 0.8f), (11.4f, 5, 0.9f), (6.4f, 3.8f, 0.6f)]) MfDiscFlat(l, x, z, 1.1f, 1.5f, r, OvSlag, turn: x * 9);
    }

    /// <summary>Innenmaß der Kokille: halbe Breite und Länge der drei Tröge, Boden und Rand.</summary>
    public const float MoldBottom = 2.4f, MoldRim = 9.6f, MoldTrough = 1.75f;
    public static readonly float[] MoldTroughs = [3.4f, 8, 12.6f];

    /// <summary>Kokille: schwerer Gusskasten mit drei Trögen, Henkeln und Reif.</summary>
    private static void IngotMoldShape(List<ModelBox> l)
    {
        int iron = Sl(T.MoldIron), blank = Sl(T.Cast);
        l.Add(new(0.7f, 0, 0.7f, 15.3f, 1.2f, 15.3f, blank));
        l.Add(new(0.9f, 1.2f, 1, 15.1f, MoldBottom, 15, iron));
        l.Add(new(0.9f, MoldBottom, 1, 15.1f, 10, 2.3f, iron));
        l.Add(new(0.9f, MoldBottom, 13.7f, 15.1f, 10, 15, iron));
        float x0 = 0.9f;
        foreach (float x in MoldTroughs)
        {
            l.Add(new(x0, MoldBottom, 2.3f, x - MoldTrough, x0 < 1 ? 10 : 9.6f, 13.7f, iron));
            x0 = x + MoldTrough;
        }
        l.Add(new(x0, MoldBottom, 2.3f, 15.1f, 10, 13.7f, iron));
        foreach (float z in (float[])[0.7f, 14.9f]) l.Add(new(0.7f, 7.4f, z, 15.3f, 8.8f, z + 0.4f, blank));
        foreach (float x in (float[])[0.3f, 15.1f]) // Henkel für die Kette
        {
            l.Add(new(x, 5, 6, x + 0.6f, 5.8f, 10, OvIron));
            foreach (float z in (float[])[6, 9.2f]) l.Add(new(x, 5.8f, z, x + 0.6f, 7.4f, z + 0.8f, OvIron));
        }
    }

    // ---------------- Bewegliches (SteelRenderer) ----------------

    /// <summary>Kopien aus <paramref name="n"/> gekreuzten Leisten um die Hochachse (2n Ecken), jede eine Spur anders hoch, damit nichts flimmert.</summary>
    private static void SlDrum(List<ModelBox> l, float y0, float y1, float r, int tile, int top = -1, float z = 0, int n = 6)
    {
        float half = r * MathF.Tan(MathF.PI / (2 * n));
        for (int k = 0; k < n; k++) l.Add(new(-r, y0 + k * 0.05f, z - half, r, y1 - k * 0.05f, z + half, tile, TopTile: top, RotY: k * 180f / n, Oy: (y0 + y1) / 2, Oz: z, Dv: k * 0.13f));
    }

    /// <summary>Reif aus geraden Stücken um die Hochachse.</summary>
    private static void SlHoop(List<ModelBox> l, float y0, float y1, float inner, float outer, int tile, float z = 0, int n = 12)
    {
        float half = outer * MathF.Tan(MathF.PI / n);
        for (int k = 0; k < n; k++) l.Add(new(-half, y0 + k % 2 * 0.06f, z + inner, half, y1 - k % 2 * 0.06f, z + outer, tile, RotY: k * 360f / n, Oy: (y0 + y1) / 2, Oz: z));
    }

    /// <summary>Mitte der Mündung über den Zapfen, aufgerichtet; so weit ist sie zur Gießseite versetzt.</summary>
    public const float MouthY = 13.4f, MouthZ = 2.2f, MouthRadius = 2.9f;

    /// <summary>Die Birne aufrecht, Zapfen im Ursprung, die Mündung nach +Z geneigt.</summary>
    public static IReadOnlyList<ModelBox> VesselBody => field ??= Separate(BuildVessel());

    private static List<ModelBox> BuildVessel()
    {
        int shell = Sl(T.Shell), band = Sl(T.Band), blank = Sl(T.Machined), cast = Sl(T.Cast);
        var l = new List<ModelBox>();
        // Windkasten und Boden
        SlDrum(l, -14.2f, -13, 3.6f, cast);
        SlDrum(l, -13, -11.4f, 4.7f, band);
        SlDrum(l, -11.6f, -9.2f, 5.7f, shell);
        // Bauch
        SlDrum(l, -9.3f, 3.6f, 6.8f, shell);
        SlHoop(l, -9.6f, -8.5f, 6.4f, 7.15f, band);
        SlHoop(l, 2.9f, 3.9f, 6.4f, 7.15f, band);
        SlHoop(l, -1.9f, 1.9f, 6.5f, 7.3f, band); // Tragring
        for (int k = 0; k < 12; k++) // Nieten auf dem Tragring
            if (k is not (3 or 9))
                foreach (float y in (float[])[-1.2f, 1.2f]) l.Add(new(-0.3f, y - 0.3f, 7.25f, 0.3f, y + 0.3f, 7.5f, blank, RotY: k * 30, Oy: y));
        // Hals, Stufe um Stufe enger und zur Gießseite geneigt
        SlDrum(l, 3.5f, 6.2f, 6.1f, shell, z: 0.3f);
        SlDrum(l, 6, 8.6f, 5.3f, shell, z: 0.9f);
        SlDrum(l, 8.4f, 10.8f, 4.5f, shell, z: 1.5f);
        SlHoop(l, 10.6f, 13.6f, MouthRadius, 4, Sl(T.Lining), MouthZ);
        SlHoop(l, 11, 12.2f, 3.8f, 4.35f, band, MouthZ);
        // Zapfen
        MfRoll(l, -8.4f, 8.4f, 0, 0, 1.9f, blank);
        MfRoll(l, -7.7f, 7.7f, 0, 0, 2.7f, cast);
        // Windrohr hinten vom Zapfenring zum Boden
        MfDiscFlat(l, 0, -7.3f, -12, 0.4f, 0.9f, band);
        l.Add(new(-1.1f, -13.6f, -8.1f, 1.1f, -11.8f, -3, band));
        foreach (float y in (float[])[-9, -4.4f]) MfDiscFlat(l, 0, -7.3f, y, y + 0.7f, 1.25f, blank);
        return l;
    }

    /// <summary>Blick in die Mündung: der Grund des Halses, leer die Auskleidung, sonst das glühende Bad.</summary>
    public static IReadOnlyList<ModelBox> VesselBath(int tile)
    {
        var l = new List<ModelBox>();
        SlDrum(l, 10.7f, tile == T.Lining ? 11 : 11.9f, MouthRadius + 0.15f, tile == T.Lining ? OvSoot : Sl(tile), z: MouthZ);
        return Separate(l);
    }

    /// <summary>Handrad des Schneckentriebs um die Z-Achse, Nabe im Ursprung.</summary>
    public static IReadOnlyList<ModelBox> TiltWheel => field ??= Separate(BuildTiltWheel());

    private static List<ModelBox> BuildTiltWheel()
    {
        int rim = Sl(T.Cast), blank = Sl(T.Machined);
        var l = new List<ModelBox>();
        MfRing(l, 0, 0, -0.4f, 0.4f, 3.1f, 3.9f, rim);
        for (int k = 0; k < 3; k++) l.Add(MfR(-3.3f, -0.3f, -0.25f + k * 0.03f, 3.3f, 0.3f, 0.25f + k * 0.03f, rim, 0, 0, k * 60, 0, 0, 0));
        MfDisc(l, 0, 0, -0.5f, 0.7f, 0.9f, blank);
        l.Add(MfB(2.9f, -0.35f, 0.3f, 3.6f, 0.35f, 2.2f, BlockRegistry.TilePlanks)); // Kurbelgriff
        return l;
    }

    /// <summary>Arbeitstür des Herds in Blockpixeln, geschlossen; der Zeichner hebt sie.</summary>
    public static IReadOnlyList<ModelBox> FurnaceDoor => field ??= Separate(
    [
        new(3.95f, 5.7f, 15.75f, 12.05f, 10.55f, 16.35f, Sl(T.Cast)),
        new(4.5f, 6.3f, 16.35f, 11.5f, 7, 16.6f, OvIron), new(4.5f, 9.3f, 16.35f, 11.5f, 10, 16.6f, OvIron),
        new(7.3f, 7.4f, 16.35f, 8.7f, 8.8f, 16.5f, OvSoot), // Schauloch
        new(7.5f, 10.5f, 15.9f, 8.5f, 11.2f, 16.3f, OvIron),
    ]);

    /// <summary>Drehpunkt des Türhebels in Blockpixeln.</summary>
    public const float LeverY = 15.3f, LeverZ = 11.6f;

    /// <summary>Türhebel um seine X-Achse: vorn die Kette zur Tür, hinten das Gegengewicht.</summary>
    public static IReadOnlyList<ModelBox> DoorLever => field ??= Separate(
    [
        new(-0.35f, -0.35f, -8, 0.35f, 0.35f, 4.7f, OvIron), new(-1.2f, -1.6f, -8.6f, 1.2f, 0.8f, -6.4f, Sl(T.Cast)), new(-1.1f, -0.3f, -0.3f, 1.1f, 0.3f, 0.3f, Sl(T.Machined)),
    ]);

    /// <summary>Kette zwischen Hebel und Tür, einen Pixel lang; der Zeichner streckt sie.</summary>
    public static IReadOnlyList<ModelBox> DoorChain => field ??= [new(-0.16f, 0, -0.16f, 0.16f, 1, 0.16f, OvIron)];

    /// <summary>Rührhaken bei der Arbeit, die Spitze im Ursprung, der Stiel nach +Z.</summary>
    public static IReadOnlyList<ModelBox> RabbleAtWork => field ??= Separate(
    [
        new(-0.35f, 0.4f, 0, 0.35f, 1.1f, 17, OvIron), new(-0.4f, -1.2f, 0, 0.4f, 0.5f, 0.8f, OvIron), new(-0.5f, 0.25f, 14.2f, 0.5f, 1.25f, 17.4f, BlockRegistry.TilePlanks),
    ]);

    /// <summary>Luppe im Herd: ein Klumpen aus gebackenen Brocken, Unterseite auf 0.</summary>
    public static IReadOnlyList<ModelBox> BathLump => field ??= Separate(
    [
        new(-1.3f, 0, -1, 1.2f, 1.5f, 1.1f, Sl(T.Pig)), new(-0.9f, 0.3f, -1.4f, 0.8f, 1.8f, 0.7f, Sl(T.Crust), RotY: 28), new(-0.7f, 0.2f, -0.6f, 1.6f, 1.2f, 1.3f, Sl(T.Pig), RotY: -35),
    ]);

    // ---------------- Dinge ----------------

    /// <summary>Form eines Gegenstands des Pakets, null für alles andere.</summary>
    public static IReadOnlyList<ModelBox>? SteelForm(ushort id)
    {
        var l = new List<ModelBox>();
        switch (id)
        {
            case SteelIds.Rabble: // lange Eisenstange mit angeschmiedetem Haken, hinten Holzgriff und Ring
                l.Add(MfB(-0.4f, 0, -0.4f, 0.4f, 17.5f, 0.4f, OvIron));
                l.Add(MfB(-0.5f, 16.9f, -0.45f, 3, 17.9f, 0.45f, OvIron));
                l.Add(MfB(2.2f, 15.3f, -0.45f, 3.1f, 17.4f, 0.45f, OvIron));
                l.Add(MfB(-0.75f, 0.8f, -0.75f, 0.75f, 5.6f, 0.75f, BlockRegistry.TilePlanks));
                foreach (float y in (float[])[0.5f, 5.4f]) l.Add(MfB(-0.85f, y, -0.85f, 0.85f, y + 0.5f, 0.85f, Sl(T.Machined)));
                MfRing(l, 0, -0.7f, -0.25f, 0.25f, 0.6f, 1.1f, OvIron);
                return MfFit(l, 17);
            case SteelIds.EmptyLadle or SteelIds.FullLadle:
                return MfFit(LadleShape(id == SteelIds.FullLadle), 15);
        }
        return null;
    }

    /// <summary>Gießpfanne: Blechtopf mit Lehmfutter und Schnauze in einem Tragring, daran zwei lange Stangen mit Quergriff.</summary>
    private static List<ModelBox> LadleShape(bool full)
    {
        int steel = Sl(T.Shell), clay = Sl(T.Lining), iron = OvIron;
        var l = new List<ModelBox>();
        SlDrum(l, 0, 0.8f, 2.7f, steel, n: 4);
        SlHoop(l, 0.5f, 5.6f, 2.3f, 3.2f, steel, n: 8);
        SlHoop(l, 0.9f, 5.9f, 1.8f, 2.4f, clay, n: 8);
        SlHoop(l, 3.2f, 4.1f, 3.1f, 3.6f, Sl(T.Band), n: 8);
        l.Add(MfB(-0.7f, 5, 2.4f, 0.7f, 5.75f, 4.1f, steel)); // Schnauze
        SlDrum(l, 0.8f, full ? 4.9f : 1.3f, 1.95f, full ? Sl(T.Pig) : clay, n: 4);
        if (full) foreach (var (x, z, a) in ((float, float, float)[])[(-0.6f, 0.5f, 20), (0.7f, -0.6f, -30)]) l.Add(MfR(x - 0.7f, 4.7f, z - 0.4f, x + 0.7f, 5.05f, z + 0.4f, Sl(T.Crust), 0, a, 0, x, 4.8f, z));
        foreach (float s in (float[])[-1, 1]) l.Add(MfB(s * 3.5f - 0.35f, 3.35f, -9.4f, s * 3.5f + 0.35f, 4, 0.8f, iron));
        l.Add(MfB(-3.8f, 3.3f, -10, 3.8f, 4.05f, -9.2f, BlockRegistry.TilePlanks));
        l.Add(MfB(-3.6f, 3.4f, -4.2f, 3.6f, 3.95f, -3.6f, iron));
        return l;
    }

    // ---------------- Kabel ----------------

    /// <summary>Das Supraleiterkabel als Ware: auf einer blauen Trommel, das silberne Rohr in zwei Lagen, vorn ein loses Ende mit den Bändern.</summary>
    private static List<ModelBox> SuperCoil()
    {
        int pipe = Sl(T.Sheath), drum = Sl(T.SheathBand), iron = LineIron;
        var l = new List<ModelBox>();
        foreach (float z in (float[])[3.4f, 11.6f])
        {
            MfRing(l, 8, 8, z, z + 1, 5.6f, 6.9f, drum, 11);
            for (int k = 0; k < 3; k++) l.Add(MfR(2, 7.4f, z + 0.1f + k * 0.04f, 14, 8.6f, z + 0.8f + k * 0.04f, drum, 0, 0, k * 60, 8, 8, 0));
            MfDisc(l, 8, 8, z - 0.2f, z + 1.2f, 1.7f, iron);
        }
        MfDisc(l, 8, 8, 4, 12, 2.4f, drum);
        for (int i = 0; i < 4; i++) MfRing(l, 8, 8, 4.6f + i * 1.76f, 6.24f + i * 1.76f, 2.3f, 5 + i % 2 * 0.18f, pipe, i * 11);
        l.Add(MfR(8, 1.5f, 6.9f, 14.6f, 3.1f, 8.5f, pipe, 0, 0, 7, 8, 2.3f, 7.7f));
        l.Add(MfR(14.4f, 1.9f, 7.3f, 15.4f, 2.7f, 8.1f, Electrics.TileCopperWire, 0, 0, 7, 8, 2.3f, 7.7f));
        return l;
    }

    public static IReadOnlyList<ModelBox> SuperCoilIcon => field ??= Separate(SuperCoil());
}

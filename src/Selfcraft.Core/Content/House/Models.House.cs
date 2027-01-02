using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using House = Selfcraft.Core.Content.HousePack;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Modelle des Pakets House. Bei Blickrichtung 0 gebaut: vorn ist +Z (zum Betrachter), die Wand steht bei −Z; dann gedreht. Maße in Pixeln. Was sich bewegt (Zeiger, Flügel,
/// Pendel, Wäschetrommel), steht in <see cref="HouseMoving"/> und wird vom Spiel gezeichnet.
/// </summary>
public static partial class Models
{
    private static int Hs(int tile) => House.Tile(tile);

    /// <summary>Feste Form eines Blocks; null, wenn sie von den Nachbarn abhängt (<see cref="HouseForm"/>).</summary>
    internal static IReadOnlyList<ModelBox>? HouseBlock(ushort id)
    {
        if (SnuffedLamps.Is(id)) return Block(SnuffedLamps.Lit(id)); // die Flamme zeichnet das Spiel (Flames), im Modell steht keine
        if (ElectricLamps.IsSwitchedOff(id)) return Block(ElectricLamps.Plain(id));
        if (!HouseIds.Is(id) || HouseShapes.Joins(id)) return null;
        var s = HouseIds.Of(id);
        return HouseTurned(s, HouseShape(s));
    }

    /// <summary>Form nach den Nachbarn (<see cref="HouseShapes.Mask"/>).</summary>
    internal static IReadOnlyList<ModelBox> HouseForm(ushort id, int mask)
    {
        var s = HouseIds.Of(id);
        return WreckQuarter(s.Kind.Part switch
        {
            HousePart.WallCabinet => WallCabinetShape(s.Style, mask),
            HousePart.Sofa => SofaShape(s.Style, mask),
            _ => CounterShape(s, mask),
        }, s.Facing);
    }

    /// <summary>Wo der Kabelstummel an einem Gerät beginnt: an seinem Körper, von der Mitte aus gemessen in Richtung <paramref name="d"/>.</summary>
    private static float HouseStub(ushort id, int d)
    {
        var b = BlockRegistry.Get(id).Box;
        float reach = d switch { 0 => b.X1 - 8, 1 => 8 - b.X0, 2 => b.Y1 - 8, 3 => 8 - b.Y0, 4 => b.Z1 - 8, _ => 8 - b.Z0 };
        return System.Math.Clamp(reach - 0.5f, 1, 7.5f);
    }

    /// <summary>Bemalte Stücke drehen ihre Kacheln mit, sonst stünden Zifferblatt und Skala an zwei Wänden spiegelverkehrt.</summary>
    private static List<ModelBox> HouseTurned(HouseSpot s, List<ModelBox> list) =>
        s.Kind.Part is HousePart.WallClock or HousePart.TallClock or HousePart.Radio or HousePart.Mirror or HousePart.TowelRail or HousePart.Washer ? PictureTurn(list, s.Facing) : WreckQuarter(list, s.Facing);

    private static List<ModelBox> HouseShape(HouseSpot s) => s.Kind.Part switch
    {
        HousePart.Crockery => CrockeryShape(s.Style),
        HousePart.Basin => BasinShape(s.Style, s.Phase == 1),
        HousePart.Tub => TubShape(s),
        HousePart.Shower => ShowerShape(s.Half, s.Phase == 1),
        HousePart.Toilet => ToiletShape(s.Style, s.Phase == 1),
        HousePart.Mirror => MirrorShape(s.Style),
        HousePart.TowelRail => TowelRailShape(s.Style),
        HousePart.Washer => WasherShape(s.Phase == 1),
        HousePart.Dresser => DresserShape(s.Style),
        HousePart.Nightstand => NightstandShape(s.Style),
        HousePart.CoatRack => CoatRackShape(s.Style),
        HousePart.WallClock => WallClockShape(s.Style),
        HousePart.TallClock => TallClockShape(HouseIds.ClockWoods[s.Style], s.Half),
        HousePart.Fireplace => FireplaceShape(s.Style, s.Phase == 1),
        HousePart.Radio => RadioShape(s.Style, s.Phase == HouseIds.On),
        HousePart.CeilingFan => CeilingFanShape(s.Style),
        HousePart.StandFan => StandFanShape(s.Phase == HouseIds.On),
        _ => HouseLampShape(s),
    };

    /// <summary>Form in Hand, Fach und am Boden: das ganze Stück mit allen Teilen und allem, was sich daran bewegt.</summary>
    internal static IReadOnlyList<ModelBox>? HouseItem(ushort id)
    {
        if (HouseIds.IsCeramic(id)) return CeramicPiece(id == HouseIds.RawCeramic ? BlockRegistry.TileFireClayFace : Hs(House.TileGlaze));
        if (!HouseIds.Is(id)) return null;
        var s = HouseIds.Of(id);
        if (HouseShapes.Joins(id)) return HouseForm(id, 0);
        var l = new List<ModelBox>();
        for (int h = 0; h < s.Kind.Halves; h++)
        {
            var part = HouseShape(s with { Half = h });
            l.AddRange(s.Kind.Part == HousePart.Tub ? part.Select(b => Moved(b, 16 * h, 0, 0)) : part.Select(b => Moved(b, 0, 16 * h, 0)));
        }
        foreach (var m in HouseMoving(id))
            l.AddRange((s.Kind.Part is HousePart.WallClock or HousePart.TallClock ? Tipped([.. m.Boxes], 0, 0, m.Rest, 0, 0, 0) : m.Boxes).Select(b => Moved(b, m.X, m.Y, m.Z)));
        if (HouseIds.IsFlat(id)) l = [.. l.Select(b => Moved(b, 0, 0, 5))]; // Flaches rückt in die Mitte, sonst liegt es schief in der Hand
        return l;
    }

    /// <summary>Sanitärkeramik als Werkstoff: ein Rohling mit Rand und Mulde.</summary>
    private static List<ModelBox> CeramicPiece(int tile) =>
    [
        new(2.5f, 5.5f, 4.5f, 13.5f, 6.7f, 11.5f, tile),
        new(2, 6.7f, 4, 14, 8.8f, 5.2f, tile),
        new(2, 6.7f, 10.8f, 14, 8.8f, 12, tile),
        new(2, 6.7f, 5.2f, 3.2f, 8.8f, 10.8f, tile),
        new(12.8f, 6.7f, 5.2f, 14, 8.8f, 10.8f, tile),
        new(1.6f, 8.8f, 3.6f, 14.4f, 9.4f, 5.4f, tile),
        new(1.6f, 8.8f, 10.6f, 14.4f, 9.4f, 12.4f, tile),
        new(1.6f, 8.8f, 5.4f, 3.4f, 9.4f, 10.6f, tile),
        new(12.6f, 8.8f, 5.4f, 14.4f, 9.4f, 10.6f, tile),
    ];

    // ---------------- Bewegliches ----------------

    /// <summary>Was treibt den Teil an?</summary>
    public enum HouseMotion : byte { HourHand, MinuteHand, SecondHand, Pendulum, Fan, Drum }

    /// <summary>
    /// Ein beweglicher Teil: Kästen um seine Achse (Ursprung), die Stelle der Achse im Block (Pixel, für Blickrichtung 0), worum er sich dreht (0 = X, 1 = Y, 2 = Z) und der Winkel in Ruhe.
    /// Beim Drehen des Blocks drehen Stelle und Achse mit.
    /// </summary>
    public readonly record struct HouseMove(HouseMotion Motion, float X, float Y, float Z, int Axis, float Rest, IReadOnlyList<ModelBox> Boxes);

    private static readonly Dictionary<ushort, HouseMove[]> MovingCache = [];

    /// <summary>Alles, was sich an dem Stück bewegt; bei mehreren Teilen übereinander nur am unteren (die Stelle zählt von dort).</summary>
    public static IReadOnlyList<HouseMove> HouseMoving(ushort id)
    {
        if (!HouseIds.Is(id)) return [];
        var s = HouseIds.Of(id);
        if (s.Half != 0 || !(s.Kind.Part is HousePart.WallClock or HousePart.TallClock or HousePart.CeilingFan or HousePart.StandFan or HousePart.Washer)) return [];
        ushort key = HouseIds.Make(s.Kind, s.Style);
        lock (MovingCache)
        {
            if (MovingCache.TryGetValue(key, out var known)) return known;
            return MovingCache[key] = s.Kind.Part switch
            {
                HousePart.WallClock => ClockHands(8, 8, 2.35f, s.Style == 1 ? 5.4f : 4.6f, s.Style),
                HousePart.TallClock => [.. ClockHands(8, 23, 12.95f, 3.5f, 3), PendulumPart()],
                HousePart.CeilingFan => [new(HouseMotion.Fan, 8, 9.4f, 8, 1, 0, CeilingFanRotor(s.Style))],
                HousePart.StandFan => [new(HouseMotion.Fan, 8, 11, 9.3f, 2, 0, StandFanRotor())],
                _ => [new(HouseMotion.Drum, 8, 7, 14.1f, 2, 0, WasherDrum())],
            };
        }
    }

    // ---------------- Bausteine ----------------

    /// <summary>Runde Scheibe zum Betrachter, auf der die ganze Kachel genau einmal liegt (Zifferblatt).</summary>
    private static void FaceDisc(List<ModelBox> l, float cx, float cy, float r, float z0, float z1, int tile)
    {
        int from = l.Count;
        Round(l, true, cx, cy, r, z0, z1, tile);
        float zoom = 8 / r;
        for (int i = from; i < l.Count; i++) l[i] = l[i] with { Zoom = zoom, Du = -(cx - r) / 16 * zoom, Dv = -(1 - (cy + r) / 16) * zoom };
    }

    /// <summary>Rechteck zum Betrachter, auf dem die Kachel (oder ihr Ausschnitt von oben) genau einmal in der Breite liegt.</summary>
    private static ModelBox Sheet(float x0, float y0, float z0, float x1, float y1, float z1, int tile, float high = 1)
    {
        float zoom = 16 / (x1 - x0);
        return new(x0, y0, z0, x1, y1, z1, tile, Zoom: zoom, Du: -x0 / 16 * zoom, Dv: -(1 - y1 / 16) * zoom + high - 1);
    }

    /// <summary>Tür oder Schublade mit Rahmen und vertiefter Füllung; vorn bei <paramref name="z"/> + 1.</summary>
    private static void PanelFront(List<ModelBox> l, float x0, float y0, float x1, float y1, float z, int tile, float rim = 1.3f)
    {
        l.Add(new(x0, y0, z, x0 + rim, y1, z + 1, tile, Grain: 1, Du: x0 * 0.07f % 1));
        l.Add(new(x1 - rim, y0, z, x1, y1, z + 1, tile, Grain: 1, Du: x1 * 0.05f % 1));
        l.Add(new(x0 + rim, y0, z, x1 - rim, y0 + rim, z + 1, tile, Grain: 0, Dv: y0 * 0.06f % 1));
        l.Add(new(x0 + rim, y1 - rim, z, x1 - rim, y1, z + 1, tile, Grain: 0, Dv: y1 * 0.04f % 1));
        l.Add(new(x0 + rim, y0 + rim, z, x1 - rim, y1 - rim, z + 0.5f, tile, Grain: y1 - y0 > x1 - x0 ? 1 : 0, Du: 0.31f, Dv: 0.17f));
    }

    /// <summary>Bügelgriff auf zwei Füßen, senkrecht oder waagerecht.</summary>
    private static void BarHandle(List<ModelBox> l, float cx, float cy, float z, float half, bool upright, int tile)
    {
        const float t = 0.28f;
        if (upright)
        {
            l.Add(new(cx - t, cy - half, z + 0.6f, cx + t, cy + half, z + 1.1f, tile));
            foreach (float y in (float[])[cy - half + 0.35f, cy + half - 0.85f]) l.Add(new(cx - 0.22f, y, z, cx + 0.22f, y + 0.5f, z + 0.6f, tile));
        }
        else
        {
            l.Add(new(cx - half, cy - t, z + 0.6f, cx + half, cy + t, z + 1.1f, tile));
            foreach (float x in (float[])[cx - half + 0.35f, cx + half - 0.85f]) l.Add(new(x, cy - 0.22f, z, x + 0.5f, cy + 0.22f, z + 0.6f, tile));
        }
    }

    /// <summary>Kleiner Knauf auf einer Rosette.</summary>
    private static void Knob(List<ModelBox> l, float cx, float cy, float z, float r, int tile)
    {
        l.Add(new(cx - r * 0.5f, cy - r * 0.5f, z, cx + r * 0.5f, cy + r * 0.5f, z + 0.45f, tile));
        l.Add(new(cx - r, cy - r, z + 0.45f, cx + r, cy + r, z + 1.05f, tile));
        l.Add(new(cx - r * 0.6f, cy - r * 0.6f, z + 1.05f, cx + r * 0.6f, cy + r * 0.6f, z + 1.25f, tile));
    }

    /// <summary>Wasserhahn: Fuß, Säule, gebogener Auslauf nach vorn, zwei Kreuzgriffe. <paramref name="reach"/>: so weit ragt er vor.</summary>
    private static void Tap(List<ModelBox> l, float x, float y, float z, float high, float reach, bool runs, float down)
    {
        int chrome = Hs(House.TileChrome);
        l.Add(new(x - 2.6f, y, z - 0.75f, x + 2.6f, y + 0.5f, z + 0.75f, chrome));
        Round(l, x, z, 0.6f, y + 0.5f, y + high, chrome);
        float top = y + high;
        l.Add(new(x - 0.5f, top - 0.35f, z - 0.35f, x + 0.5f, top + 0.65f, z + 1, chrome, RotX: -32, Oy: top, Oz: z)); // Knick
        l.Add(new(x - 0.48f, top, z + 0.55f, x + 0.48f, top + 0.92f, z + reach - 0.4f, chrome));
        l.Add(new(x - 0.55f, top - 0.95f, z + reach - 0.9f, x + 0.55f, top + 0.7f, z + reach + 0.2f, chrome));           // Mündung
        foreach (float side in (float[])[-1, 1])
        {
            float gx = x + side * 1.95f;
            Round(l, gx, z, 0.42f, y + 0.5f, y + 1.5f, chrome);
            l.Add(new(gx - 0.95f, y + 1.5f, z - 0.22f, gx + 0.95f, y + 1.9f, z + 0.22f, chrome));
            l.Add(new(gx - 0.22f, y + 1.52f, z - 0.95f, gx + 0.22f, y + 1.88f, z + 0.95f, chrome));
            l.Add(new(gx - 0.32f, y + 1.9f, z - 0.32f, gx + 0.32f, y + 2.08f, z + 0.32f, side < 0 ? StRed : Hs(House.TileRim))); // rot warm, blau kalt
        }
        if (runs) l.Add(new(x - 0.3f, down, z + reach - 0.65f, x + 0.3f, top - 0.9f, z + reach - 0.05f, Hs(House.TileJet)));
    }

    // ---------------- Küche ----------------

    private static int FrontTile(int front) => front < HouseIds.Lacquers ? Hs(House.TileLacquer + front) : HomeIds.WoodTile(HouseIds.FrontWoods[front - HouseIds.Lacquers]);

    /// <summary>Heller Lack bekommt eine Platte aus geölter Eiche, Holz und dunkler Lack eine aus Granit.</summary>
    private static int WorktopTile(int front) => Hs(front is 0 or 3 or 4 ? House.TileOakTop : House.TileStoneTop);

    private static int HandleTile(int front) => front is 3 or 4 ? BlockRegistry.TileSteamBrass : StNickel;

    private const float CounterFront = 13.2f, WorktopEdge = 15.2f, WorktopLow = 14.4f;

    /// <summary>
    /// Unterschrank, Schubladenschrank und Spüle: zurückgesetzter Sockel, Korpus, Fronten mit Rahmen, darüber die Arbeitsplatte, die mit den Nachbarn zusammenwächst. In der Ecke
    /// stößt vorn die andere Zeile an: Dort sind Platte und Korpus bis zum Blockrand gezogen, zu sehen bleibt nur eine schmale Blende.
    /// </summary>
    private static List<ModelBox> CounterShape(HouseSpot s, int mask)
    {
        bool cornerLeft = (mask & HouseShapes.CornerLeft) != 0, cornerRight = (mask & HouseShapes.CornerRight) != 0, corner = cornerLeft || cornerRight;
        bool left = (mask & (HouseShapes.Left | HouseShapes.CornerLeft)) != 0, right = (mask & (HouseShapes.Right | HouseShapes.CornerRight)) != 0;
        int front = FrontTile(s.Style), top = WorktopTile(s.Style), dark = Hs(House.TilePlastic), grip = HandleTile(s.Style);
        var l = new List<ModelBox>();
        int sides = (left ? HideWest : 0) | (right ? HideEast : 0);
        bool sink = s.Kind.Part == HousePart.Sink;

        l.Add(new(0, 0, 0, 16, 1.7f, 11.8f, dark, Hide: HideUp | sides));
        if (sink) // hohl, damit das Becken hineinpasst
        {
            l.Add(new(0, 1.7f, 0, 16, 9, CounterFront, front, Grain: 1, Hide: HideUp | sides));
            l.Add(new(0, 9, 0, 1, WorktopLow, CounterFront, front, Grain: 1, Hide: sides & HideWest));
            l.Add(new(15, 9, 0, 16, WorktopLow, CounterFront, front, Grain: 1, Hide: sides & HideEast));
            l.Add(new(1, 9, 12.6f, 15, WorktopLow, CounterFront, front, Grain: 1));
            l.Add(new(1, 9, 0, 15, WorktopLow, 1, front, Grain: 1));
        }
        else l.Add(new(0, 1.7f, 0, 16, WorktopLow, CounterFront, front, Grain: 1, Hide: HideUp | sides));

        if (corner) // Korpus bis an die andere Zeile
        {
            float a = cornerLeft ? 0 : 16 - CounterFront, b = cornerLeft ? CounterFront : 16;
            l.Add(new(a, 1.7f, CounterFront, b, WorktopLow, 16, front, Grain: 1, Hide: HideSouth | HideNorth | HideUp));
            l.Add(new(cornerLeft ? 0 : 4.2f, 0, 11.8f, cornerLeft ? 11.8f : 16, 1.7f, 16, dark, Hide: HideSouth | HideNorth | HideUp));
            l.Add(new(cornerLeft ? CounterFront : 0.4f, 2, CounterFront, cornerLeft ? 15.6f : 16 - CounterFront, 14, CounterFront + 0.7f, front, Grain: 1, Du: 0.4f)); // Blende
        }
        else if (sink)
        {
            PanelFront(l, 0.35f, 2, 7.85f, 14, CounterFront, front);
            PanelFront(l, 8.15f, 2, 15.65f, 14, CounterFront, front);
            BarHandle(l, 6.9f, 11, CounterFront + 1, 1.7f, true, grip);
            BarHandle(l, 9.1f, 11, CounterFront + 1, 1.7f, true, grip);
        }
        else if (s.Kind.Part == HousePart.Drawers)
        {
            foreach (var (y0, y1) in ((float, float)[])[(2, 5.9f), (6.2f, 9.6f), (9.9f, 11.9f), (12.2f, 14)])
            {
                if (y1 - y0 > 3) PanelFront(l, 0.35f, y0, 15.65f, y1, CounterFront, front, 0.8f);
                else l.Add(new(0.35f, y0, CounterFront, 15.65f, y1, CounterFront + 1, front, Grain: 0, Dv: y0 * 0.09f));
                BarHandle(l, 8, (y0 + y1) / 2, CounterFront + (y1 - y0 > 3 ? 0.5f : 1), 2.6f, false, grip);
            }
        }
        else
        {
            l.Add(new(0.35f, 11.7f, CounterFront, 15.65f, 14, CounterFront + 1, front, Grain: 0, Dv: 0.2f)); // Schublade über zwei Türen
            BarHandle(l, 8, 12.85f, CounterFront + 1, 2.2f, false, grip);
            PanelFront(l, 0.35f, 2, 7.85f, 11.4f, CounterFront, front);
            PanelFront(l, 8.15f, 2, 15.65f, 11.4f, CounterFront, front);
            BarHandle(l, 6.9f, 9.2f, CounterFront + 1, 1.4f, true, grip);
            BarHandle(l, 9.1f, 9.2f, CounterFront + 1, 1.4f, true, grip);
        }

        // Arbeitsplatte mit einer dünnen Lippe an der Vorderkante
        void Slab(float x0, float z0, float x1, float z1, int hide) => l.Add(new(x0, WorktopLow, z0, x1, 16, z1, top, Hide: hide, Grain: 0));
        if (sink)
        {
            const float a = 2.2f, b = 13.8f, c = 3.6f, d = 12.6f;
            Slab(0, 0, 16, c, sides);
            Slab(0, d, 16, WorktopEdge - 0.2f, sides);
            Slab(0, c, a, d, sides & HideWest | HideNorth | HideSouth);
            Slab(b, c, 16, d, sides & HideEast | HideNorth | HideSouth);
            SinkBowl(l, a, c, b, d, s.Phase == 1);
        }
        else Slab(0, 0, 16, WorktopEdge - 0.2f, sides);
        if (!corner) l.Add(new(0, WorktopLow + 0.15f, WorktopEdge - 0.2f, 16, 15.85f, WorktopEdge, top, Hide: sides | HideNorth));
        else
        {
            float a = cornerLeft ? 0 : 16 - WorktopEdge, b = cornerLeft ? WorktopEdge : 16;
            l.Add(new(a, WorktopLow, WorktopEdge - 0.2f, b, 16, 16, top, Hide: HideNorth | HideSouth, Grain: 0));
            float e = cornerLeft ? WorktopEdge : 0, f = cornerLeft ? 16 : 16 - WorktopEdge;
            l.Add(new(e, WorktopLow + 0.15f, WorktopEdge - 0.2f, f, 15.85f, WorktopEdge, top, Hide: HideNorth));
        }
        return l;
    }

    /// <summary>Edelstahlbecken in der Platte: Rand, vier Wände, Boden mit Siebkorb, Hahn dahinter.</summary>
    private static void SinkBowl(List<ModelBox> l, float a, float c, float b, float d, bool runs)
    {
        int steel = Hs(House.TileSteel);
        const float w = 0.55f, low = 10;
        l.Add(new(a - 0.35f, 15.9f, c - 0.35f, b + 0.35f, 16.2f, c + w, steel));
        l.Add(new(a - 0.35f, 15.9f, d - w, b + 0.35f, 16.2f, d + 0.35f, steel));
        l.Add(new(a - 0.35f, 15.9f, c + w, a + w, 16.2f, d - w, steel));
        l.Add(new(b - w, 15.9f, c + w, b + 0.35f, 16.2f, d - w, steel));
        l.Add(new(a, low, c, b, 15.9f, c + w, steel));
        l.Add(new(a, low, d - w, b, 15.9f, d, steel));
        l.Add(new(a, low, c + w, a + w, 15.9f, d - w, steel));
        l.Add(new(b - w, low, c + w, b, 15.9f, d - w, steel));
        l.Add(new(a, low - 0.6f, c, b, low, d, steel));
        Plate(l, 8, 8.1f, 1.3f, low, low + 0.2f, Hs(House.TileChrome));
        Plate(l, 8, 8.1f, 0.7f, low + 0.2f, low + 0.3f, Hs(House.TilePlastic));
        if (runs) l.Add(new(a + w, low + 0.4f, c + w, b - w, low + 1, d - w, Hs(House.TileBath), Hide: HideDown));
        Tap(l, 8, 16, 1.8f, 4.2f, 5.4f, runs, low + 0.9f);
    }

    /// <summary>Hängeschrank: zwei Türen, unten eine Lichtleiste; in der Ecke läuft ein zweiter Schenkel an der Seitenwand nach vorn.</summary>
    private static List<ModelBox> WallCabinetShape(int style, int mask)
    {
        bool cornerLeft = (mask & HouseShapes.CornerLeft) != 0, cornerRight = (mask & HouseShapes.CornerRight) != 0;
        bool left = (mask & (HouseShapes.Left | HouseShapes.CornerLeft)) != 0, right = (mask & (HouseShapes.Right | HouseShapes.CornerRight)) != 0;
        int front = FrontTile(style), grip = HandleTile(style);
        const float deep = 6.6f, low = 1;
        int sides = (left ? HideWest : 0) | (right ? HideEast : 0);
        var l = new List<ModelBox> { new(0, low, 0, 16, 15.4f, deep, front, Grain: 1, Hide: sides) };
        l.Add(new(0, 15.4f, 0, 16, 16, deep + 0.7f, front, Grain: 0, Hide: sides));                               // Kranz
        l.Add(new(0.5f, low - 0.45f, 0.6f, 15.5f, low, deep - 0.6f, Hs(House.TilePlastic), Hide: HideUp));        // Blende unten
        if (cornerLeft || cornerRight)
        {
            float a = cornerLeft ? 0 : 16 - deep, b = cornerLeft ? deep : 16;
            l.Add(new(a, low, deep, b, 15.4f, 16, front, Grain: 1, Hide: HideNorth | HideSouth));
            l.Add(new(cornerLeft ? 0 : 16 - deep - 0.7f, 15.4f, deep + 0.7f, cornerLeft ? deep + 0.7f : 16, 16, 16, front, Grain: 0, Hide: HideNorth | HideSouth));
            float x0 = cornerLeft ? deep + 1.5f : 0.35f, x1 = cornerLeft ? 15.65f : 16 - deep - 1.5f;
            PanelFront(l, x0, low + 0.3f, x1, 15.1f, deep, front);
            BarHandle(l, cornerLeft ? x1 - 0.95f : x0 + 0.95f, low + 3, deep + 1, 1.5f, true, grip);
            return l;
        }
        PanelFront(l, 0.35f, low + 0.3f, 7.85f, 15.1f, deep, front);
        PanelFront(l, 8.15f, low + 0.3f, 15.65f, 15.1f, deep, front);
        BarHandle(l, 6.9f, low + 3, deep + 1, 1.5f, true, grip);
        BarHandle(l, 9.1f, low + 3, deep + 1, 1.5f, true, grip);
        return l;
    }

    // ---------------- Geschirr ----------------

    /// <summary>Teller: Boden, Fahne in zwei Stufen, blauer Rand.</summary>
    private static void PlateAt(List<ModelBox> l, float x, float y, float z, float r)
    {
        int white = Hs(House.TilePorcelain);
        Plate(l, x, z, r * 0.62f, y, y + 0.35f, white);
        Hoop8(l, x, z, r * 0.86f, r * 0.3f, y + 0.25f, y + 0.62f, white);
        Hoop8(l, x, z, r, r * 0.17f, y + 0.5f, y + 0.85f, Hs(House.TileRim));
    }

    /// <summary>Tasse mit Henkel, innen Kaffee.</summary>
    private static void Mug(List<ModelBox> l, float x, float z, float y, int tile, float turn, bool full)
    {
        var part = new List<ModelBox>();
        Hoop8(part, 0, 0, 1.35f, 0.32f, 0, 2.6f, tile);
        Plate(part, 0, 0, 1.15f, 0, 0.4f, tile);
        if (full) Plate(part, 0, 0, 1.1f, 1.9f, 2.05f, Hs(House.TileCover + HomeIds.Cloths)); // brauner Bezug, ohne Maserung
        part.Add(new(1.3f, 0.55f, -0.2f, 2.15f, 0.95f, 0.2f, tile));
        part.Add(new(1.3f, 1.75f, -0.2f, 2.15f, 2.15f, 0.2f, tile));
        part.Add(new(1.85f, 0.75f, -0.21f, 2.25f, 1.95f, 0.21f, tile));
        l.AddRange(Tipped(part, 0, turn, 0, 0, 0, 0, x, y, z));
    }

    private static void Tumbler(List<ModelBox> l, float x, float z, float r, float high, float water)
    {
        int glass = Glazing.Tile(Glazing.TileClear);
        Hoop8(l, x, z, r, 0.24f, 0.3f, high, glass);
        Plate(l, x, z, r * 0.95f, 0, 0.4f, glass);
        if (water > 0) Plate(l, x, z, r - 0.26f, 0.42f, water, Hs(House.TileBath));
    }

    private static List<ModelBox> CrockeryShape(int style)
    {
        var l = new List<ModelBox>();
        int white = Hs(House.TilePorcelain), steel = Hs(House.TileSteel), wood = HomeIds.WoodTile(5), pale = HomeIds.WoodTile(1);
        switch (style)
        {
            case 0: // Tellerstapel: sechs große, daneben vier kleine
                for (int i = 0; i < 6; i++) PlateAt(l, 5.4f + (i % 3 - 1) * 0.08f, i * 0.7f, 8.4f - (i % 2) * 0.1f, 4.4f);
                for (int i = 0; i < 4; i++) PlateAt(l, 12.9f + (i % 2) * 0.1f, i * 0.6f, 6.2f, 2.9f);
                break;
            case 1: // Teller mit Gabel links, Messer rechts, Serviette
                PlateAt(l, 8, 0, 8, 4.6f);
                l.Add(new(1.1f, 0, 5, 3.1f, 0.25f, 12, Hs(House.TileTowel), Du: 0.1f));
                l.Add(new(1.95f, 0.25f, 8, 2.35f, 0.5f, 11.8f, steel));
                l.Add(new(1.6f, 0.25f, 6.9f, 2.7f, 0.5f, 8, steel));
                foreach (float x in (float[])[1.6f, 2.03f, 2.46f]) l.Add(new(x, 0.25f, 5.4f, x + 0.24f, 0.5f, 6.9f, steel));
                l.Add(new(13.5f, 0, 8.6f, 14, 0.28f, 11.8f, steel));
                l.Add(new(13.4f, 0, 4.8f, 14.15f, 0.22f, 8.6f, steel));
                break;
            case 2: // Kaffeetassen um eine Kanne
                Octo(l, 8, 6.4f, 2.2f, 0, 5, white);
                Octo(l, 8, 6.4f, 1.7f, 4.9f, 6, white);
                Plate(l, 8, 6.4f, 1.9f, 6, 6.35f, Hs(House.TileRim));
                l.Add(new(7.6f, 6.35f, 6, 8.4f, 7, 6.8f, white));
                l.Add(new(10, 2.6f, 6, 11.8f, 3.4f, 6.8f, white, RotZ: 35, Ox: 10, Oy: 3));                    // Tülle
                l.Add(new(4.2f, 4.2f, 6.1f, 6, 4.8f, 6.7f, white));
                l.Add(new(4.2f, 1.7f, 6.1f, 6, 2.3f, 6.7f, white));
                l.Add(new(4, 1.9f, 6.08f, 4.6f, 4.6f, 6.72f, white));
                Mug(l, 3.6f, 11.8f, 0, white, 130, false); // was eingeschenkt ist, zeigt das Paket Pantry
                Mug(l, 8.2f, 12.6f, 0, Hs(House.TileRim), 40, false);
                Mug(l, 12.7f, 11.2f, 0, white, -20, false);
                break;
            case 3: // Trinkgläser
                Tumbler(l, 4.6f, 5.6f, 1.5f, 4.2f, 2.8f);
                Tumbler(l, 9.4f, 4.8f, 1.5f, 4.2f, 0);
                Tumbler(l, 12.6f, 8.8f, 1.5f, 4.2f, 1.6f);
                Tumbler(l, 7.2f, 10.6f, 1.5f, 4.2f, 3.3f);
                break;
            case 4: // Karaffe mit Glasstopfen und Glas
            {
                int glass = Glazing.Tile(Glazing.TileClear);
                Hoop8(l, 7, 7.6f, 2.7f, 0.3f, 0.3f, 4.4f, glass);
                Plate(l, 7, 7.6f, 2.6f, 0, 0.5f, glass);
                Plate(l, 7, 7.6f, 2.35f, 0.55f, 3.6f, Hs(House.TileBath));
                Hoop8(l, 7, 7.6f, 2, 0.3f, 4.4f, 5.4f, glass);
                Hoop8(l, 7, 7.6f, 1.2f, 0.28f, 5.4f, 8, glass);
                Hoop8(l, 7, 7.6f, 1.55f, 0.35f, 8, 8.5f, glass);
                Octo(l, 7, 7.6f, 0.95f, 8.5f, 10.1f, glass);
                Tumbler(l, 12, 10.6f, 1.4f, 3.8f, 2.4f);
                break;
            }
            case 5: // Messerblock: schräger Klotz, fünf Griffe
            {
                var block = new List<ModelBox> { new(5.4f, 0, 4.6f, 10.6f, 8.4f, 9.6f, wood, Grain: 1) };
                foreach (var (x, z, high) in ((float, float, float)[])[(6.1f, 5.4f, 3.4f), (7.6f, 5.4f, 3), (9.1f, 5.4f, 2.7f), (6.8f, 7.6f, 2.3f), (8.6f, 7.6f, 2.1f)])
                {
                    block.Add(new(x, 8.4f, z, x + 0.8f, 8.8f, z + 1.2f, steel));
                    block.Add(new(x - 0.05f, 8.8f, z - 0.05f, x + 0.85f, 8.8f + high, z + 1.25f, Hs(House.TilePlastic)));
                    foreach (float y in (float[])[0.7f, high - 0.8f]) block.Add(new(x - 0.12f, 8.8f + y, z + 0.4f, x + 0.92f, 9.15f + y, z + 0.75f, steel)); // Nieten
                }
                l.AddRange(Tipped(block, 16, 0, 0, 8, 0, 9.6f, 0, 1.1f, 0));
                l.Add(new(5.1f, 0, 3.6f, 10.9f, 1.1f, 10.4f, wood, Grain: 0));
                break;
            }
            case 6: // Obstschale: gedrechselt, auf einem Fuß; die Früchte legt man selbst hinein
                Octo(l, 8, 8, 1.9f, 0, 0.8f, pale);
                Plate(l, 8, 8, 3.4f, 0.8f, 1.5f, pale);
                Hoop8(l, 8, 8, 4.6f, 1.3f, 1.2f, 2.3f, pale);
                Hoop8(l, 8, 8, 5.4f, 0.9f, 2, 3.5f, pale);
                break;
            default: // Abtropfgestell: Drahtkorb auf einem Tablett, vier Teller und eine Tasse
                l.Add(new(1.4f, 0, 3.4f, 14.6f, 0.5f, 12.6f, Hs(House.TilePlastic)));
                foreach (float z in (float[])[3.9f, 11.8f])
                {
                    l.Add(new(1.8f, 1, z, 14.2f, 1.3f, z + 0.3f, steel));
                    l.Add(new(1.8f, 3.6f, z, 14.2f, 3.9f, z + 0.3f, steel));
                    for (int i = 0; i < 9; i++) l.Add(new(1.85f + i * 1.5f, 0.5f, z + 0.03f, 2.1f + i * 1.5f, 3.85f, z + 0.27f, steel));
                }
                foreach (float x in (float[])[1.8f, 13.9f])
                {
                    l.Add(new(x, 1, 4.2f, x + 0.3f, 1.3f, 11.8f, steel));
                    l.Add(new(x, 3.6f, 4.2f, x + 0.3f, 3.9f, 11.8f, steel));
                }
                for (int i = 0; i < 4; i++)
                {
                    float x = 3.4f + i * 1.9f;
                    var plate = new List<ModelBox>();
                    Round(plate, false, 8, 4.2f, 3.4f, x, x + 0.45f, white);
                    Round(plate, false, 8, 4.2f, 1.9f, x + 0.45f, x + 0.62f, Hs(House.TileRim));
                    l.AddRange(Tipped(plate, 0, 0, -9, x, 0.8f, 8));
                }
                Mug(l, 12, 7.8f, 0.5f, white, 200, false);
                break;
        }
        return l;
    }
}

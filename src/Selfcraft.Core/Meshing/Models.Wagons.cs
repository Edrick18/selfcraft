using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using System.Numerics;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Lore und Grubenlok. Feste Teile liegen im Rahmen des Fahrzeugs in Pixeln (16 je Block): Boden des Gleises Y 0, Mitte des Fahrzeugs X 0 und Z 0,
/// vorn ist −Z. Bewegte Teile liegen um ihr Gelenk; wohin es gehört, steht daneben. Die Räder laufen auf <see cref="Track.RailTop"/> und stehen um
/// <see cref="Track.Gauge"/> neben der Mitte.
/// </summary>
public static partial class Models
{
    private const float RailTopPx = (float)Track.RailTop * 16, GaugePx = (float)Track.Gauge * 16;

    // ---------------- Lore ----------------

    /// <summary>Innenseite der Wanne: am Boden, wo die Seite ansetzt, und am Rand (halbe Breite, Höhe).</summary>
    private const float TubLowX = 3.3f, TubLowY = 6.7f, TubHighX = 5.5f, TubHighY = 13.8f, TubEnd = 6.4f, TipFloor = 7.1f;

    /// <summary>Halbe Breite der Wanne außen in dieser Höhe.</summary>
    private static float TubHalf(float y) => TubLowX + (y - TubLowY) / (TubHighY - TubLowY) * (TubHighX - TubLowX);

    /// <summary>Kasten, Rahmen und Lager der Lore, ohne Räder, Kupplungen und Ladung.</summary>
    public static IReadOnlyList<ModelBox> CartFrame => field ??= BuildCartFrame();

    private static IReadOnlyList<ModelBox> BuildCartFrame()
    {
        var s = new WagonShop();
        float hub = RailTopPx + (float)Wagons.Cart.WheelRadius * 16, axle = (float)Wagons.Cart.Axle * 16;
        // Rahmen: zwei Langhölzer zwischen den Rädern, an den Enden die Bohlen
        s.Pair(2.05f, 4.8f, -7.1f, 3.35f, 6.5f, 7.1f, WagonTiles.Beam, WagonTiles.BeamEnd, grain: 2);
        foreach (int e in Ends)
        {
            s.End(e, -3.7f, 4.55f, 6.75f, 3.7f, 6.95f, 7.6f, WagonTiles.Beam, WagonTiles.BeamEnd, grain: 0);
            s.Plate(e, 1.5f, 4.8f, 6.7f, 7.6f, 0.28f);
            s.End(e, -3.95f, 4.4f, 6.7f, -3.35f, 7.05f, 7.7f, WagonTiles.Rim);
            s.End(e, 3.35f, 4.4f, 6.7f, 3.95f, 7.05f, 7.7f, WagonTiles.Rim);
            // Lager der Achsen, außen am Langholz
            float z = e * axle;
            s.Pair(1.95f, hub - 0.95f, z - 1.05f, 3.5f, hub + 0.75f, z + 1.05f, WagonTiles.Axle);
            s.Pair(1.8f, hub - 1.35f, z - 0.55f, 3.42f, hub - 0.85f, z + 0.55f, WagonTiles.Rim);
            // Bock mit dem Drehzapfen, in dem die Wanne hängt
            s.End(e, -1.3f, 6.9f, 6.72f, 1.3f, 8.6f, 7.2f, WagonTiles.Rim);
            s.End(e, -0.85f, 8.5f, 6.74f, 0.85f, 10.5f, 7.16f, WagonTiles.Rim);
            s.Drum(2, e * 6.3f, e * 7.55f, 0, 9.6f, 0.62f, WagonTiles.Axle, WagonTiles.Rod);
        }
        s.Pair(0.35f, 5.2f, -6.8f, 1.05f, 6.1f, 6.8f, WagonTiles.Rim); // Zugstange von Kupplung zu Kupplung, doppelt
        s.Box(-2.1f, 5, -1, 2.1f, 6.3f, 1, WagonTiles.Beam, WagonTiles.BeamEnd, grain: 0);

        // Wanne: Boden, schräge Seiten, gerade Enden
        s.Box(-3.2f, 6.55f, -6.3f, 3.2f, TipFloor, 6.3f, WagonTiles.Sheet, top: WagonTiles.SheetIn, grain: 2);
        float lean = Deg(MathF.Atan2(TubHighX - TubLowX, TubHighY - TubLowY)), rise = Vector2.Distance(new(TubLowX, TubLowY), new(TubHighX, TubHighY));
        foreach (int side in Ends)
        {
            // im Rahmen der Seite: außen bei X 0, von unten nach oben
            void Side(float x0, float y0, float z0, float x1, float y1, float z1, int tile, float tip = 0) =>
                s.Add(new(side > 0 ? TubLowX + x0 : -TubLowX - x1, TubLowY + y0, z0, side > 0 ? TubLowX + x1 : -TubLowX - x0, TubLowY + y1, z1, WagonTiles.Of(tile),
                    RotX: tip, RotZ: -side * lean, Ox: side * TubLowX, Oy: TubLowY, Oz: (z0 + z1) / 2, Du: side * 0.3f, Dv: side * 0.17f));
            void Band(float x0, float y0, float z0, float x1, float y1, float z1, int along) =>
                s.Riveted(new(side > 0 ? TubLowX + x0 : -TubLowX - x1, TubLowY + y0, z0, side > 0 ? TubLowX + x1 : -TubLowX - x0, TubLowY + y1, z1,
                    WagonTiles.Of(WagonTiles.Strip), RotZ: -side * lean, Ox: side * TubLowX, Oy: TubLowY), along, 0, side);
            Side(-0.5f, -0.05f, -TubEnd, 0, rise, TubEnd, WagonTiles.Sheet);
            Side(-0.6f, 0.1f, -5.95f, -0.48f, rise - 0.1f, 5.95f, WagonTiles.SheetIn);
            Band(-0.05f, 0.2f, -6.55f, 0.3f, rise - 0.3f, -5.35f, 1);
            Band(-0.05f, 0.2f, 5.35f, 0.3f, rise - 0.3f, 6.55f, 1);
            Band(-0.05f, 0.1f, -5.4f, 0.26f, 1.3f, 5.4f, 2);
            // Beulen: hier hat ein Brocken von innen gestoßen; daneben ein Flicken
            Side(-0.15f, 3.1f, side > 0 ? -3.6f : 0.6f, 0.24f, 5.9f, side > 0 ? -0.9f : 3.7f, WagonTiles.Sheet, side * 5);
            Side(-0.15f, 3.6f, side > 0 ? -2.9f : 1.3f, 0.42f, 5.3f, side > 0 ? -1.5f : 2.9f, WagonTiles.Sheet, side * -9);
            Side(-0.1f, 2.3f, side > 0 ? 1.1f : -4.3f, 0.2f, 5.2f, side > 0 ? 4.4f : -1.6f, WagonTiles.Patch, side * -3);
            foreach (var (y, z) in Corners) // seine vier Niete
                Side(0, 3.75f + y * 1.05f, (side > 0 ? 2.75f : -2.95f) + z * (side > 0 ? 1.3f : 1.0f) - 0.22f, 0.38f, 4.2f + y * 1.05f, (side > 0 ? 2.75f : -2.95f) + z * (side > 0 ? 1.3f : 1.0f) + 0.22f, WagonTiles.Rim);
            // Rand aus Winkeleisen, in der Mitte einer Seite eingedrückt
            float dent = side > 0 ? 0.35f : -0.2f;
            s.SidePart(side, 5.05f, 13.45f, -6.95f, 5.98f, 14.4f, -1.9f, WagonTiles.Rim, 2);
            s.SidePart(side, 5.05f + dent * 0.8f, 13.3f - MathF.Abs(dent) * 0.5f, -2.1f, 5.98f + dent * 0.8f, 14.25f - MathF.Abs(dent) * 0.5f, 1.7f, WagonTiles.Rim, 2);
            s.SidePart(side, 5.05f, 13.45f, 1.5f, 5.98f, 14.36f, 6.95f, WagonTiles.Rim, 2);
            // Griff zum Kippen
            s.SidePart(side, 5.8f, 11.7f, -0.35f + side * 3.6f, 6.4f, 12.1f, 0.05f + side * 3.6f, WagonTiles.Axle, 0);
            s.SidePart(side, 5.8f, 11.7f, 1.95f + side * 3.6f, 6.4f, 12.1f, 2.35f + side * 3.6f, WagonTiles.Axle, 0);
            s.SidePart(side, 6.2f, 11.65f, -0.5f + side * 3.6f, 6.62f, 12.12f, 2.5f + side * 3.6f, WagonTiles.Axle, 2);
        }
        const int strips = 6;
        foreach (int e in Ends)
        {
            // Stirnwand: sechs Streifen, nach oben breiter; die Kante verdeckt ein schräges Winkeleisen
            for (int i = 0; i < strips; i++)
            {
                float y0 = TubLowY - 0.1f + i * 7.1f / strips, y1 = TubLowY - 0.1f + (i + 1) * 7.1f / strips, half = TubHalf(y0) - 0.12f;
                s.End(e, -half, y0, 5.95f, half, y1, TubEnd, WagonTiles.Sheet);
                s.End(e, -half + 0.35f, y0, 5.83f, half - 0.35f, y1, 5.97f, WagonTiles.SheetIn);
            }
            foreach (int side in Ends)
            {
                float x0 = side > 0 ? TubLowX - 1.05f : -TubLowX + 0.05f, z0 = e > 0 ? TubEnd - 0.05f : -TubEnd - 0.26f;
                s.Riveted(new(x0, TubLowY - 0.05f, z0, x0 + 1, TubLowY + rise - 0.25f, z0 + 0.31f, WagonTiles.Of(WagonTiles.Strip), RotZ: -side * lean, Ox: side * TubLowX, Oy: TubLowY), 1, 2, e);
            }
            s.End(e, -5.1f, 13.42f, 6.02f, 5.1f, 14.3f, 6.98f, WagonTiles.Rim, grain: 0);
            s.Plate(e, 2.6f, 7.0f, 8.1f, TubEnd, 0.3f);
        }
        return s.Done();
    }

    private static readonly int[] Ends = [1, -1];
    private static readonly (float Y, float Z)[] Corners = [(1, 1), (1, -1), (-1, 1), (-1, -1)];

    /// <summary>
    /// Ein Radsatz um die Mitte der Achse (die Achse liegt längs X); beim Vorwärtsrollen dreht er sich oben nach vorn (−Z). <paramref name="kind"/> Lok: mit
    /// Gegengewicht und Kurbelzapfen, links um eine Vierteldrehung versetzt, dazu vorn kürzere Zapfen als hinten (<paramref name="driven"/>).
    /// </summary>
    public static IReadOnlyList<ModelBox> WagonWheels(WagonKind kind, bool driven = false) => (kind, driven) switch
    {
        (WagonKind.Cart, _) => CartWheels,
        (_, true) => LocoWheelsBack,
        _ => LocoWheelsFront,
    };

    private static IReadOnlyList<ModelBox> CartWheels => field ??= BuildWheels(WagonKind.Cart, 0);
    private static IReadOnlyList<ModelBox> LocoWheelsFront => field ??= BuildWheels(WagonKind.Loco, CouplingRodX + 0.25f);
    private static IReadOnlyList<ModelBox> LocoWheelsBack => field ??= BuildWheels(WagonKind.Loco, MainRodX + 0.35f);

    private static IReadOnlyList<ModelBox> BuildWheels(WagonKind kind, float pin)
    {
        var s = new WagonShop();
        float r = (float)Wagons.Get(kind).WheelRadius * 16;
        float half = 0.1989f, flange = r + 0.5f; // Tangens von 11,25°: sechzehn Stücke schließen den Kreis
        s.Drum(0, -4.2f, 4.2f, 0, 0, 0.5f, WagonTiles.Axle);
        foreach (int side in Ends)
        {
            void Out(float x0, float y0, float z0, float x1, float y1, float z1, int tile, float turn, int grain = -1) => // die Seiten aus Guss, nur die Lauffläche blank
                s.Add(new(side > 0 ? x0 : -x1, y0, z0, side > 0 ? x1 : -x0, y1, z1, WagonTiles.Of(tile), WagonTiles.Of(WagonTiles.Wheel), RotX: turn, Grain: grain, Du: turn / 90));
            for (int k = 0; k < 16; k++)
            {
                Out(GaugePx - 0.68f, r - 0.62f, -r * half, GaugePx + 0.62f - k % 2 * 0.04f, r, r * half, WagonTiles.Tread, k * 22.5f, 2);
                Out(GaugePx - 1.12f, r - 0.62f, -flange * half, GaugePx - 0.62f + k % 2 * 0.04f, flange, flange * half, WagonTiles.Wheel, k * 22.5f, 2);
            }
            int spokes = kind == WagonKind.Loco ? 4 : 3;
            for (int k = 0; k < spokes; k++) // durchgehende Stege, je zwei Speichen
                Out(GaugePx - 0.42f + k * 0.03f, -r + 0.4f, -0.36f, GaugePx + 0.24f - k * 0.03f, r - 0.4f, 0.36f, WagonTiles.Wheel, k * 180f / spokes, 1);
            s.Drum(0, side * (GaugePx - 0.95f), side * (GaugePx + 0.72f), 0, 0, 0.88f, WagonTiles.Wheel, WagonTiles.Axle);
            if (pin <= 0) { s.Drum(0, side * (GaugePx + 0.6f), side * (GaugePx + 0.98f), 0, 0, 0.42f, WagonTiles.Rod); continue; }
            // Kurbelzapfen: rechts zeigt er bei Winkel 0 nach hinten (+Z), links nach oben; gegenüber das Gegengewicht
            float turn = side > 0 ? 0 : -90;
            s.Add(new(side > 0 ? GaugePx - 0.4f : -GaugePx - 0.5f, -1.5f, -r + 0.45f, side > 0 ? GaugePx + 0.5f : -GaugePx + 0.4f, 1.5f, -r + 1.25f, WagonTiles.Of(WagonTiles.Wheel), RotX: turn));
            s.Add(new(side > 0 ? GaugePx - 0.4f : -GaugePx - 0.52f, -0.62f, -0.3f, side > 0 ? GaugePx + 0.52f : -GaugePx + 0.4f, 0.62f, Crank + 0.55f, WagonTiles.Of(WagonTiles.Wheel), RotX: turn));
            var at = side > 0 ? (Y: 0f, Z: Crank) : (Y: Crank, Z: 0f);
            s.Drum(0, side * GaugePx, side * pin, at.Y, at.Z, 0.36f, WagonTiles.Rod);
        }
        return s.Done();
    }

    // ---------------- Kupplung ----------------

    /// <summary>Gelenk der Kupplung über dem Boden des Gleises und vor der Mitte des Fahrzeugs.</summary>
    public const float CouplingY = 5.8f;
    public static float CouplingZ(WagonKind kind) => kind == WagonKind.Loco ? 10.9f : 7.7f;

    /// <summary>
    /// Kupplung um ihr Gelenk, sie zeigt nach −Z. Offen: Haken mit hängender Kette. Geschlossen: eine Lasche bis zum Bolzen in der Mitte zwischen beiden
    /// Fahrzeugen; die des anderen liegt daneben, weil sie andersherum steht.
    /// </summary>
    public static IReadOnlyList<ModelBox> WagonCoupling(WagonKind kind, bool shut) => (kind, shut) switch
    {
        (_, false) => CouplingOpen,
        (WagonKind.Cart, _) => CartCoupled,
        _ => LocoCoupled,
    };

    private static IReadOnlyList<ModelBox> CartCoupled => field ??= BuildCoupled((float)Wagons.Cart.Reach * 16 - CouplingZ(WagonKind.Cart));
    private static IReadOnlyList<ModelBox> LocoCoupled => field ??= BuildCoupled((float)Wagons.Loco.Reach * 16 - CouplingZ(WagonKind.Loco));

    private static IReadOnlyList<ModelBox> CouplingOpen => field ??= BuildOpenCoupling();

    private static IReadOnlyList<ModelBox> BuildOpenCoupling()
    {
        var s = new WagonShop();
        s.Box(-0.42f, -0.45f, -1.5f, 0.42f, 0.4f, 0.4f, WagonTiles.Axle);
        s.Box(-0.36f, -0.4f, -2.05f, 0.36f, 0.95f, -1.4f, WagonTiles.Rim);
        s.Box(-0.33f, 0.5f, -1.75f, 0.33f, 1.1f, -1, WagonTiles.Rim);
        // drei Kettenglieder hängen im Haken, das letzte pendelt schräg
        Link(-1.25f, 0.55f, 0, 0);
        Link(-1.25f, -0.85f, 90, 0);
        Link(-1.25f, -2.2f, 0, 9);
        return s.Done();

        void Link(float z, float top, float turn, float swing)
        {
            foreach (var (x0, y0, x1, y1) in ((float, float, float, float)[])[(-0.62f, -1.8f, -0.32f, -0.1f), (0.32f, -1.8f, 0.62f, -0.1f), (-0.55f, -0.3f, 0.55f, 0), (-0.55f, -1.9f, 0.55f, -1.6f)])
                s.Add(new(x0, top + y0, z - 0.16f, x1, top + y1, z + 0.16f, WagonTiles.Of(WagonTiles.Rim), RotY: turn, RotX: swing, Oy: top, Oz: z));
        }
    }

    private static IReadOnlyList<ModelBox> BuildCoupled(float length)
    {
        var s = new WagonShop();
        s.Box(-0.42f, -0.45f, -0.9f, 0.42f, 0.4f, 0.4f, WagonTiles.Axle);
        s.Box(0.03f, -0.4f, -length - 0.62f, 0.42f, 0.36f, -0.4f, WagonTiles.Rim, grain: 2);
        s.Box(0.02f, -0.55f, -length - 0.5f, 0.5f, 0.5f, -length + 0.5f, WagonTiles.Rim);
        s.Box(0.01f, -0.95f, -length - 0.26f, 0.27f, 1.05f, -length + 0.26f, WagonTiles.Rod); // je eine Hälfte des Bolzens
        s.Box(0.01f, 0.85f, -length - 0.42f, 0.43f, 1.15f, -length + 0.42f, WagonTiles.Axle);
        return s.Done();
    }

    /// <summary>Boden der Wanne (Pixel über dem Gleisboden); darauf stehen die Füße des Mitfahrers (<see cref="Figures.SitMotion.Tub"/>).</summary>
    public static float CartFloor => TipFloor;

    /// <summary>
    /// Ein Brett quer in der Wanne, solange jemand mitfährt. Es liegt so hoch, dass die Hüfte zwischen die schrägen Wände passt und die Knie nicht über den
    /// Rand ragen, wenn die Füße auf dem Boden stehen (<see cref="Wagons.Cart"/>, Platz des Mitfahrers).
    /// </summary>
    public static IReadOnlyList<ModelBox> CartBench => field ??= BuildCartBench();

    private static IReadOnlyList<ModelBox> BuildCartBench()
    {
        var s = new WagonShop();
        s.Box(-4.6f, 12.35f, 1.3f, 4.6f, 13.15f, 5.7f, WagonTiles.Beam, WagonTiles.BeamEnd, grain: 0);
        return s.Done();
    }

    // ---------------- Ladung ----------------

    /// <summary>In so vielen Stufen wächst der Haufen.</summary>
    public const int HeapLevels = 8;

    /// <summary>Stufe des Haufens (0: leer) für diese Füllung.</summary>
    public static int HeapLevel(float fill) => fill <= 0 ? 0 : System.Math.Clamp((int)MathF.Ceiling(fill * HeapLevels - 0.01f), 1, HeapLevels);

    /// <summary>Der Haufen in der Lore, je voller, desto höher; voll ragt er etwas über den Rand.</summary>
    public static IReadOnlyList<ModelBox> CartHeap(int level, int tile)
    {
        var s = new WagonShop();
        float top = TipFloor + 0.7f + level / (float)HeapLevels * 5.4f, half = TubHalf(top - 0.5f) - 0.55f;
        s.Add(new(-half, top - 1.1f, -5.9f, half, top - 0.35f, 5.9f, tile, Du: 0.31f, Dv: 0.12f));
        float mound = 0.5f + level / (float)HeapLevels * 1.5f;
        for (int i = 0; i < 34; i++)
        {
            float U(int k) => (float)Hashing.Unit(23907, i, level * 0 + k, 3);
            // Raster mit Streuung, damit keine Lücke und keine Reihe entsteht
            float gx = (i % 5 + 0.5f) / 5 * 2 - 1, gz = (i / 5 + 0.5f) / 7 * 2 - 1;
            float x = System.Math.Clamp(gx + (U(0) - 0.5f) * 0.36f, -1, 1), z = System.Math.Clamp(gz + (U(1) - 0.5f) * 0.26f, -1, 1);
            float size = 0.75f + U(2) * 0.75f, high = top - 0.75f + mound * MathF.Max(0, 1 - (x * x + z * z) * 0.85f);
            float px = x * (half - size * 0.95f), pz = z * (5.85f - size * 0.95f);
            s.Add(new(px - size, high - size * 0.8f, pz - size * (0.7f + U(3) * 0.4f), px + size, high + size * (0.45f + U(4) * 0.4f), pz + size * (0.7f + U(3) * 0.4f), tile,
                RotX: (U(5) - 0.5f) * 44, RotY: U(6) * 90, RotZ: (U(7) - 0.5f) * 44, Ox: px, Oy: high, Oz: pz, Du: U(0), Dv: U(1)));
        }
        return s.Done();
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<ushort, int> CargoTiles = new();

    /// <summary>Die Oberfläche, die man an diesem Ding am meisten sieht: So sieht auch der Haufen daraus aus.</summary>
    public static int CargoTile(ushort item) => CargoTiles.GetOrAdd(item, static id =>
    {
        if (!ItemRegistry.Exists(id) || LookOf(id) == ItemLook.Flat && Modern.GroupOf(id) is null && ItemForm(id) is null) return WagonTiles.Of(WagonTiles.Rubble);
        var m = Item(id);
        var seen = new Dictionary<int, float>();
        for (int v = 0; v + 3 < m.VertexCount; v += 4)
        {
            Vector3 P(int k) => new(m.Positions[(v + k) * 3], m.Positions[(v + k) * 3 + 1], m.Positions[(v + k) * 3 + 2]);
            int tile = (int)m.Layers[v];
            seen[tile] = seen.GetValueOrDefault(tile) + Vector3.Cross(P(1) - P(0), P(3) - P(0)).Length();
        }
        foreach (var (tile, _) in seen.OrderByDescending(t => t.Value))
            if (!Glazing.IsGlassTile(tile) && !TileGlows(tile) && Covers(tile)) return tile;
        return WagonTiles.Of(WagonTiles.Rubble);
    });

    /// <summary>Kachel ohne Löcher.</summary>
    private static bool Covers(int tile)
    {
        for (int y = 0; y < TextureAtlas.TileSize; y += 3)
        for (int x = 0; x < TextureAtlas.TileSize; x += 3)
            if (TextureAtlas.PixelHi(tile, x, y).A < 128) return false;
        return true;
    }

    // ---------------- Gegenstände ----------------

    private static IReadOnlyList<ModelBox>? WagonItem(ushort id) => id switch
    {
        ItemIds.MineCart => CartItem,
        ItemIds.MineLoco => LocoItem,
        _ => null,
    };

    private static IReadOnlyList<ModelBox> CartItem => field ??= WagonPocket(WagonKind.Cart, 14.5f);
    private static IReadOnlyList<ModelBox> LocoItem => field ??= WagonPocket(WagonKind.Loco, 16);

    /// <summary>Das ganze Fahrzeug, so verkleinert, dass seine längste Kante passt.</summary>
    private static IReadOnlyList<ModelBox> WagonPocket(WagonKind kind, float size)
    {
        var def = Wagons.Get(kind);
        var all = new List<ModelBox>(kind == WagonKind.Loco ? LocoFrame : CartFrame);
        float hub = RailTopPx + (float)def.WheelRadius * 16, axle = (float)def.Axle * 16;
        foreach (int e in Ends)
        {
            all.AddRange(WagonWheels(kind, e > 0).Select(b => Shifted(b, 0, hub, e * axle)));
            all.AddRange(WagonCoupling(kind, false).Select(b => e < 0 ? Shifted(b, 0, CouplingY, -CouplingZ(kind))
                : Shifted(b with { Z0 = -b.Z1, Z1 = -b.Z0, Oz = -b.Oz, RotX = -b.RotX, RotY = -b.RotY }, 0, CouplingY, CouplingZ(kind))));
        }
        if (kind == WagonKind.Loco) all.AddRange(LocoPocketParts());
        return Separate(MfFit(all, size));
    }

    private static ModelBox Shifted(in ModelBox b, float x, float y, float z) => b with
    {
        X0 = b.X0 + x, X1 = b.X1 + x, Ox = b.Ox + x, Y0 = b.Y0 + y, Y1 = b.Y1 + y, Oy = b.Oy + y, Z0 = b.Z0 + z, Z1 = b.Z1 + z, Oz = b.Oz + z,
    };

    // ---------------- Bausteine ----------------

    /// <summary>Sammelt die Quader eines Fahrzeugs; die Kacheln heißen nach <see cref="WagonTiles"/>.</summary>
    private sealed class WagonShop
    {
        private readonly List<ModelBox> _boxes = [];

        public void Add(ModelBox b) => _boxes.Add(b);

        private float Shift() => _boxes.Count * 7 % 16 / 16f;

        public void Box(float x0, float y0, float z0, float x1, float y1, float z1, int tile, int end = -1, int top = -1, int grain = -1) =>
            Add(new(x0, y0, z0, x1, y1, z1, WagonTiles.Of(tile), WagonTiles.Of(end), TopTile: WagonTiles.Of(top), Grain: grain, Du: Shift(), Dv: Shift()));

        /// <summary>Dasselbe rechts und links; X auf der rechten Seite.</summary>
        public void Pair(float x0, float y0, float z0, float x1, float y1, float z1, int tile, int end = -1, int top = -1, int grain = -1)
        {
            SidePart(1, x0, y0, z0, x1, y1, z1, tile, grain, end, top);
            SidePart(-1, x0, y0, z0, x1, y1, z1, tile, grain, end, top);
        }

        /// <summary>Ein Stück auf einer Seite (1 rechts, −1 links); X auf der rechten Seite.</summary>
        public void SidePart(int side, float x0, float y0, float z0, float x1, float y1, float z1, int tile, int grain = -1, int end = -1, int top = -1) =>
            Box(side > 0 ? x0 : -x1, y0, z0, side > 0 ? x1 : -x0, y1, z1, tile, end, top, grain);

        /// <summary>Ein Stück an einem Ende (1 hinten, −1 vorn); Z am hinteren Ende.</summary>
        public void End(int end, float x0, float y0, float z0, float x1, float y1, float z1, int tile, int cap = -1, int top = -1, int grain = -1) =>
            Box(x0, y0, end > 0 ? z0 : -z1, x1, y1, end > 0 ? z1 : -z0, tile, cap, top, grain);

        /// <summary>Genietete Lasche quer auf einem Ende, von der Ebene <paramref name="z"/> um <paramref name="thick"/> nach außen.</summary>
        public void Plate(int end, float half, float y0, float y1, float z, float thick) =>
            Riveted(new(-half, y0, end > 0 ? z - 0.05f : -z - thick, half, y1, end > 0 ? z + thick : -z + 0.05f, WagonTiles.Of(WagonTiles.Strip)), 0, 2, end);

        /// <summary>Rundes Stück längs einer Achse (0 X, 1 Y, 2 Z) um die Mitte in den beiden anderen Achsen.</summary>
        public void Drum(int axis, float from, float to, float p, float q, float r, int tile, int cap = -1)
        {
            if (from > to) (from, to) = (to, from);
            int count = r > 1.6f ? 8 : 4; // dicke Stücke sechzehneckig, dünne achteckig
            float s = r * MathF.Tan(MathF.PI / (2 * count));
            int ends = 3 << (axis switch { 0 => 4, 1 => 0, _ => 2 });
            for (int k = 0; k < count; k++)
            {
                float turn = k * 180f / count;
                Add(axis switch
                {
                    0 => new(from, p - r, q - s, to, p + r, q + s, WagonTiles.Of(tile), RotX: turn, Oy: p, Oz: q, Hide: ends, Grain: 0, Dv: k * 0.13f),
                    1 => new(p - r, from, q - s, p + r, to, q + s, WagonTiles.Of(tile), RotY: turn, Ox: p, Oz: q, Hide: ends, Dv: k * 0.13f),
                    _ => new(p - r, q - s, from, p + r, q + s, to, WagonTiles.Of(tile), RotZ: turn, Ox: p, Oy: q, Hide: ends, Grain: 2, Dv: k * 0.13f),
                });
            }
            Lid(axis, from, false, p, q, r, count, cap < 0 ? tile : cap);
            Lid(axis, to, true, p, q, r, count, cap < 0 ? tile : cap);
        }

        /// <summary>
        /// Das Ende eines runden Stücks: ein Vieleck aus Streifen, die nur aneinanderstoßen. Die Enden der gedrehten Kästen lägen alle übereinander und
        /// flimmerten. Der Streifen ist im eigenen Rahmen quer zu X, seine Schrägen sind die Enden längs Z (<see cref="ModelBox.Lean0"/>).
        /// </summary>
        private void Lid(int axis, float at, bool far, float p, float q, float r, int count, int tile)
        {
            float half = MathF.PI / (2 * count), corner = r / MathF.Cos(half);
            // quer zu Z zeigt X des eigenen Rahmens nach der Vierteldrehung nach −Z
            bool plus = axis == 2 ? !far : far;
            float x = axis switch { 0 => at, 1 => p + at, _ => p - at };
            for (int j = 0; j + 1 < count; j++)
            {
                var (z1, y1) = MathF.SinCos(half * (2 * j + 1));
                var (z0, y0) = MathF.SinCos(half * (2 * j + 3));
                (y0, y1, z0, z1) = (y0 * corner, y1 * corner, z0 * corner, z1 * corner);
                float wide = (z0 + z1) / 2, lean = (z1 - z0) / (y1 - y0), cy = axis == 0 ? p : axis == 1 ? 0 : q, cz = axis == 2 ? 0 : q;
                Add(new(plus ? x - 0.4f : x, cy + y0, cz - wide, plus ? x : x + 0.4f, cy + y1, cz + wide, WagonTiles.Of(tile), RotY: axis == 2 ? 90 : 0, RotZ: axis == 1 ? 90 : 0,
                    Ox: p, Oy: cy, Oz: cz, Hide: 0b111111 ^ (plus ? 32 : 16), Dv: 0.31f, Lean0: -lean, Lean1: lean));
            }
        }

        /// <summary>
        /// Ein Band mit einer Reihe Niete auf seiner Mitte. Es liegt längs <paramref name="along"/>; die Köpfe sitzen auf der Seite <paramref name="face"/>
        /// (0 X, 1 Y, 2 Z), <paramref name="outward"/> 1 zur größeren, −1 zur kleineren Koordinate.
        /// </summary>
        public void Riveted(ModelBox b, int along, int face, int outward, float every = 1.7f)
        {
            Add(b with { Grain = along, Du = Shift(), Dv = Shift() });
            float[] lo = [b.X0, b.Y0, b.Z0], hi = [b.X1, b.Y1, b.Z1];
            int across = 3 - along - face, count = System.Math.Max(1, (int)MathF.Round((hi[along] - lo[along] - 0.7f) / every)) + 1;
            float[] p = new float[3], q = new float[3];
            float mid = (lo[across] + hi[across]) / 2, plane = outward > 0 ? hi[face] : lo[face];
            for (int i = 0; i < count; i++)
            {
                float at = lo[along] + 0.45f + (hi[along] - lo[along] - 0.9f) * i / (count - 1);
                (p[along], q[along], p[across], q[across]) = (at - RivetHalf, at + RivetHalf, mid - RivetHalf, mid + RivetHalf);
                (p[face], q[face]) = outward > 0 ? (plane - 0.05f, plane + RivetHigh) : (plane - RivetHigh, plane + 0.05f);
                Add(b with { X0 = p[0], Y0 = p[1], Z0 = p[2], X1 = q[0], Y1 = q[1], Z1 = q[2], Tile = b.Tile, Hide = HiddenFace(face, -outward), Du = i * 0.37f, Dv = 0.2f });
            }
        }

        private const float RivetHalf = 0.22f, RivetHigh = 0.13f;

        /// <summary>Bit der Fläche, die auf dem Blech liegt (Reihenfolge: <see cref="ModelBox.Hide"/>).</summary>
        private static int HiddenFace(int axis, int sign) => 1 << (axis, sign) switch { (1, > 0) => 0, (1, _) => 1, (2, < 0) => 2, (2, _) => 3, (0, < 0) => 4, _ => 5 };

        public IReadOnlyList<ModelBox> Done() => Separate(_boxes);
    }
}

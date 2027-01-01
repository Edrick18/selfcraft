using Selfcraft.Core.Content;
using Selfcraft.Core.World;
using T = Selfcraft.Core.Content.VariantTiles;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Blöcke der Gruppe „Ausführungen“ in der Welt und als Gegenstand (<see cref="VariantIds"/>). Gebaut sind sie mit der Vorderseite nach Süden (+Z); nur die Sitze
/// schauen nach Norden (−Z) wie alle Möbel, ihre Lehne steht im Süden.
/// </summary>
public static partial class Models
{
    /// <summary>Was sich an einem Block bewegt (game/world/VariantRenderer.cs).</summary>
    public enum VariantMotion { Rock, Wind, Fan, Lever, Column }

    /// <summary>Ein bewegtes Teil: Es dreht sich um eine Achse (0 X, 1 Y, 2 Z) durch diesen Punkt des Blocks; seine Kästen liegen um den Punkt. Die Säule des Thermometers wächst stattdessen nach oben.</summary>
    public readonly record struct VariantMove(VariantMotion Motion, float X, float Y, float Z, int Axis, IReadOnlyList<ModelBox> Boxes);

    private static readonly Dictionary<ushort, IReadOnlyList<ModelBox>> VariantItemCache = [];
    private static readonly Dictionary<ushort, VariantMove[]> VariantMoveCache = [];

    private static IReadOnlyList<ModelBox>? VariantBlock(ushort id)
    {
        if (VariantIds.IsStandingBag(id)) return Items.Bags.OfBlock(id) is { } bag ? StoveTurn(Modern.FacingOf(id), BagForm(bag.Id)) : null;
        return VariantBlocks.KindAt(id) is { } k ? StoveTurn(VariantBlocks.FacingOf(id), SeparateThin(VariantShape(k.First, VariantBlocks.IsOn(id)))) : null;
    }

    /// <summary>In der Hand, am Boden und im Inventar: mit allem, was sich bewegt, in Ruhe. Sitze zeigen ihre Vorderseite.</summary>
    private static IReadOnlyList<ModelBox>? VariantBlockItem(ushort id)
    {
        if (VariantIds.IsStandingBag(id)) return Items.Bags.OfBlock(id) is { } bag ? BagForm(bag.Id) : null;
        if (VariantBlocks.KindAt(id) is not { } k) return null;
        lock (Lock)
        {
            if (VariantItemCache.TryGetValue(k.First, out var had)) return had;
            List<ModelBox> l = [.. VariantShape(k.First, false)];
            foreach (var m in VariantMoving(k.First))
                l.AddRange(m.Boxes.Select(b => b with { X0 = b.X0 + m.X, X1 = b.X1 + m.X, Y0 = b.Y0 + m.Y, Y1 = b.Y1 + m.Y, Z0 = b.Z0 + m.Z, Z1 = b.Z1 + m.Z, Ox = b.Ox + m.X, Oy = b.Oy + m.Y, Oz = b.Oz + m.Z }));
            if (k.First is VariantIds.RockingChair or VariantIds.WeatherVane) // höher als ein Block: hier verkleinert, noch vor dem Trennen gleicher Flächen
            {
                List<ModelBox> small = [];
                Place(small, l, 8 - 8 * TallInHand, 0.2f, 8 - 8 * TallInHand, TallInHand);
                l = small;
            }
            return VariantItemCache[k.First] = StoveTurn(Furniture.SeatOf(k.First) is null ? 0 : 2, SeparateThin(l));
        }
    }

    /// <summary>Die bewegten Teile dieses Blocks, ungedreht; leer bei den meisten.</summary>
    public static IReadOnlyList<VariantMove> VariantMoving(ushort id)
    {
        if (!VariantIds.Is(id) || VariantBlocks.KindAt(id) is not { } k) return [];
        lock (Lock)
        {
            if (VariantMoveCache.TryGetValue(k.First, out var had)) return had;
            var l = new List<ModelBox>();
            VariantMove[] moves;
            switch (k.First)
            {
                case VariantIds.RockingChair: RockerShape(l); moves = [new(VariantMotion.Rock, 8, 0, 8, 0, l)]; break;
                case VariantIds.WeatherVane: VaneShape(l); moves = [new(VariantMotion.Wind, 8, 11.4f, 8, 1, l)]; break;
                case VariantIds.FanHeater: WheelShape(l); moves = [new(VariantMotion.Fan, 8, 7.2f, 8.4f, 2, l)]; break;
                case VariantIds.HandPump: LeverShape(l); moves = [new(VariantMotion.Lever, 8, 12.9f, 5.2f, 0, l)]; break;
                case VariantIds.Thermometer: l.Add(Lb(-0.35f, 0, -0.14f, 0.35f, 1, 0.14f, Vt(T.ThermoRed))); moves = [new(VariantMotion.Column, 8, VariantBlocks.ScaleLow, 2.55f, 1, l)]; break;
                default: moves = []; break;
            }
            return VariantMoveCache[k.First] = [.. moves.Select(m => m with { Boxes = m.Motion == VariantMotion.Column ? m.Boxes : SeparateThin(m.Boxes) })];
        }
    }

    private const float TallInHand = 0.76f;

    private static List<ModelBox> VariantShape(ushort first, bool on)
    {
        var l = new List<ModelBox>();
        switch (first)
        {
            case VariantIds.Amphora: AmphoraShape(l); break;
            case VariantIds.BoundChest: BoundChestShape(l); break;
            case VariantIds.DrawerCabinet: DrawerShape(l); break;
            case VariantIds.Locker: LockerShape(l); break;
            case VariantIds.Brazier: BrazierShape(l, on); break;
            case VariantIds.FanHeater: HeaterShape(l, on); break;
            case VariantIds.FoldingStool: FoldingStoolShape(l); break;
            case VariantIds.BarStool: BarStoolShape(l); break;
            case VariantIds.BeanBag: BeanBagShape(l); break;
            case VariantIds.TripodTable: TripodTableShape(l); break;
            case VariantIds.GlassTable: GlassTableShape(l); break;
            case VariantIds.HandPump: PumpShape(l); break;
            case VariantIds.Thermometer: ThermometerShape(l); break;
            case VariantIds.WeatherVane: VaneStandShape(l); break;
        }
        return l; // der Schaukelstuhl bewegt sich als Ganzes, hier bleibt nichts von ihm
    }

    // ---------------- Lager ----------------

    /// <summary>Amphore: schlanker Bauch auf spitzem Fuß, zwei Henkel vom Hals zur Schulter, gemaltes Band, mit Pech gedichteter Bronzedeckel. Sie steckt in einem Ring aus Holz.</summary>
    private static void AmphoraShape(List<ModelBox> l)
    {
        int clay = Vt(T.Terracotta), band = Vt(T.TerraBand), bronze = Vt(T.Bronze), wood = BlockRegistry.TilePlanks, rope = BlockRegistry.TileRope;
        foreach (var (y0, y1, r, tile) in ((float, float, float, int)[])[(0.1f, 1, 1.3f, clay), (1, 2.2f, 2.2f, clay), (2.2f, 3.4f, 3.1f, clay), (3.4f, 4.8f, 3.8f, clay), (4.8f, 6.6f, 4.3f, clay),
            (6.6f, 8.6f, 4.45f, band), (8.6f, 10, 4.2f, clay), (10, 11, 3.5f, clay), (11, 11.8f, 2.6f, clay), (11.8f, 14.1f, 1.75f, clay), (14.1f, 14.8f, 2.3f, clay)])
            VarDisc(l, 8, 8, r, y0, y1, tile);
        VarDisc(l, 8, 8, 2, 14.8f, 15, Vt(T.Pitch));
        VarDisc(l, 8, 8, 2.15f, 15, 15.4f, bronze);
        l.Add(Lb(7.5f, 15.4f, 7.5f, 8.5f, 15.95f, 8.5f, bronze));
        foreach (int s in (int[])[-1, 1])
        {
            void Side(float near, float far, float y0, float y1, float half) => l.Add(Lb(8 + MathF.Min(s * near, s * far), y0, 8 - half, 8 + MathF.Max(s * near, s * far), y1, 8 + half, clay));
            Side(1.7f, 3.3f, 13.1f, 13.9f, 0.5f);
            Side(3, 3.9f, 12.2f, 13.5f, 0.48f);
            Side(3.3f, 4.1f, 10, 12.4f, 0.5f);
            Side(2.9f, 3.9f, 9.7f, 10.5f, 0.46f);
        }
        // Ständer: ein Ring auf drei Beinen, mit Schnur verbunden
        VarRing(l, 8, 8, 4.3f, 0.9f, 2.3f, 3.3f, wood);
        for (int k = 0; k < 3; k++)
        {
            l.Add(Turned(Lb(7.45f, 0, 11.5f, 8.55f, 3.9f, 12.5f, wood), 0, k * 120 + 60, 0, 8, 0, 8));
            l.Add(Turned(Lb(7.3f, 2.5f, 11.3f, 8.7f, 3.1f, 12.7f, rope), 0, k * 120 + 60, 0, 8, 0, 8));
        }
    }

    /// <summary>Beschlagene Truhe: dunkle Bohlen, gewölbter Deckel, Eisenbänder mit Nieten über Kanten und Deckel, Überfall mit Schloss, an den Seiten Ringe zum Tragen.</summary>
    private static void BoundChestShape(List<ModelBox> l)
    {
        int wood = Vt(T.ChestWood), iron = Vt(T.IronBand), plain = Vt(T.CastIron), brass = Vt(T.Brass);
        foreach (float x in (float[])[1.2f, 12.6f])
            foreach (float z in (float[])[2.8f, 11.2f]) l.Add(Lb(x, 0, z, x + 2.2f, 1, z + 2.2f, plain));
        l.Add(Lb(1, 0.9f, 2.6f, 15, 8.6f, 13.6f, wood));
        // Deckel in Stufen, die zusammen eine Wölbung geben
        l.Add(Lb(0.9f, 8.8f, 2.5f, 15.1f, 10.4f, 13.7f, wood));
        l.Add(Lb(0.95f, 10.4f, 3.1f, 15.05f, 11.7f, 13.1f, wood));
        l.Add(Lb(1, 11.7f, 4.3f, 15, 12.7f, 11.9f, wood));
        l.Add(Lb(1.05f, 12.7f, 5.9f, 14.95f, 13.3f, 10.3f, wood));
        foreach (float x in (float[])[1.9f, 7, 12.1f])
        {
            float w = x + 2;
            l.Add(Lb(x, 0.8f, 2.35f, w, 8.6f, 13.85f, iron));
            l.Add(Lb(x, 8.8f, 2.25f, w, 10.6f, 13.95f, iron));
            l.Add(Lb(x, 10.6f, 2.85f, w, 11.9f, 13.35f, iron));
            l.Add(Lb(x, 11.9f, 4.05f, w, 12.9f, 12.15f, iron));
            l.Add(Lb(x, 12.9f, 5.7f, w, 13.55f, 10.5f, iron));
            l.Add(Lb(x + 0.5f, 8, 1.9f, w - 0.5f, 9.4f, 2.5f, plain)); // Scharniere hinten
        }
        foreach (float x in (float[])[2.9f, 13.1f]) // Nieten auf den äußeren Bändern
            foreach (var (y, z) in ((float, float)[])[(3, 13.85f), (6.6f, 13.85f), (9.7f, 13.95f), (11.2f, 13.35f)]) l.Add(Lb(x - 0.35f, y - 0.35f, z - 0.1f, x + 0.35f, y + 0.35f, z + 0.25f, plain));
        // Kanten unten und am Spalt
        l.Add(Lb(0.75f, 0.85f, 2.3f, 15.25f, 1.9f, 13.9f, iron));
        l.Add(Lb(0.8f, 7.9f, 2.4f, 15.2f, 8.6f, 13.8f, plain));
        // Überfall, Schlosskasten und Schlüsselloch
        l.Add(Lb(6.3f, 5, 13.8f, 9.7f, 8.4f, 14.5f, plain));
        l.Add(Lb(6.6f, 5.3f, 14.4f, 9.4f, 8.1f, 14.7f, brass));
        l.Add(Lb(7.7f, 6, 14.6f, 8.3f, 7.1f, 14.85f, plain));
        l.Add(Lb(7.3f, 7.6f, 14.1f, 8.7f, 10.2f, 14.95f, plain));
        foreach (float x in (float[])[0.15f, 15.25f]) // Tragringe
        {
            l.Add(Lb(x, 5.6f, 7.1f, x + 0.6f, 6.6f, 8.9f, plain));
            l.Add(Lb(x, 3.7f, 6.3f, x + 0.45f, 6, 6.9f, plain));
            l.Add(Lb(x, 3.7f, 9.1f, x + 0.45f, 6, 9.7f, plain));
            l.Add(Lb(x, 3.2f, 6.5f, x + 0.45f, 3.8f, 9.5f, plain));
        }
    }

    /// <summary>Schubladenschrank: fünf Reihen zu drei Schubladen mit Messingknopf und Schildrahmen, oben ein Gesims, unten ein Sockel.</summary>
    private static void DrawerShape(List<ModelBox> l)
    {
        int wood = Vt(T.CabinetWood), front = Vt(T.DrawerFront), brass = Vt(T.Brass), paper = Vt(T.ThermoScale), dark = Vt(T.Bakelite);
        l.Add(Lb(0.6f, 0, 1.2f, 15.4f, 1, 14.2f, wood));
        l.Add(Lb(0.4f, 1, 0.6f, 15.6f, 15, 13.6f, wood));
        l.Add(Lb(0, 15, 0.2f, 16, 15.5f, 14.9f, wood));
        l.Add(Lb(0.2f, 15.5f, 0.4f, 15.8f, 16, 14.6f, front));
        l.Add(Lb(0.9f, 1.3f, 13.5f, 15.1f, 14.8f, 13.8f, dark)); // dunkle Fugen
        foreach (float x in (float[])[0.4f, 15]) l.Add(Lb(x, 1, 13.5f, x + 0.6f, 15, 14.5f, wood));
        for (int row = 0; row < 5; row++)
            for (int col = 0; col < 3; col++)
            {
                float x = 1.15f + col * 4.6f, y = 1.35f + row * 2.72f;
                l.Add(Lb(x, y, 13.7f, x + 4.45f, y + 2.5f, 14.3f, front));
                l.Add(Lb(x + 0.3f, y + 0.3f, 14.2f, x + 4.15f, y + 2.2f, 14.55f, front)); // abgeplattetes Feld
                l.Add(Lb(x + 1.1f, y + 1.35f, 14.5f, x + 3.35f, y + 2.05f, 14.68f, brass)); // Schildrahmen
                l.Add(Lb(x + 1.3f, y + 1.48f, 14.6f, x + 3.15f, y + 1.92f, 14.74f, paper));
                l.Add(Lb(x + 2, y + 0.55f, 14.5f, x + 2.45f, y + 1, 14.95f, brass)); // Knopf mit Hals
                l.Add(Lb(x + 1.82f, y + 0.4f, 14.9f, x + 2.63f, y + 1.15f, 15.3f, brass));
            }
    }

    /// <summary>Stahlschrank: zwei gepresste Türen mit Kiemen oben und unten, Drehriegel, Scharniere, Nummernschild, auf Füßen.</summary>
    private static void LockerShape(List<ModelBox> l)
    {
        int paint = Vt(T.LockerPaint), vent = Vt(T.LockerVent), steel = Vt(T.Steel), black = Vt(T.Bakelite);
        foreach (float x in (float[])[1, 13.4f])
            foreach (float z in (float[])[1.6f, 11.4f]) l.Add(Lb(x, 0, z, x + 1.6f, 1, z + 1.6f, black));
        l.Add(Lb(0.6f, 0.9f, 1.2f, 15.4f, 15.6f, 13, paint));
        l.Add(Lb(0.4f, 15.5f, 1, 15.6f, 16, 13.8f, paint));
        l.Add(Lb(0.9f, 1.2f, 12.9f, 15.1f, 15.4f, 13.2f, black)); // Türspalt
        foreach (int s in (int[])[0, 1])
        {
            float x = 1 + s * 7.1f;
            l.Add(Lb(x, 1.3f, 13.1f, x + 6.9f, 15.3f, 13.7f, paint));
            l.Add(Lb(x + 0.8f, 5.3f, 13.6f, x + 6.1f, 11.2f, 13.95f, paint)); // eingeprägtes Feld steht vor
            l.Add(Lb(x + 1.1f, 12, 13.65f, x + 5.8f, 14.7f, 13.9f, vent));
            l.Add(Lb(x + 1.1f, 1.9f, 13.65f, x + 5.8f, 4.6f, 13.9f, vent));
            float hinge = s == 0 ? 0.55f : 14.95f;
            foreach (float y in (float[])[2.6f, 7.6f, 12.6f]) l.Add(Lb(hinge, y, 13.2f, hinge + 0.5f, y + 1.4f, 13.95f, steel));
        }
        l.Add(Lb(6.1f, 6.9f, 13.9f, 7.6f, 9.5f, 14.2f, steel)); // Riegel
        l.Add(Lb(6.55f, 7.9f, 14.1f, 7.15f, 8.5f, 14.8f, steel));
        l.Add(Lb(5, 7.95f, 14.7f, 7.35f, 8.45f, 15.1f, black));
        l.Add(Lb(8.6f, 7.4f, 13.9f, 9.2f, 9, 14.3f, steel));
        l.Add(Lb(10.3f, 9.6f, 13.9f, 12.9f, 10.8f, 14.1f, steel));
        l.Add(Lb(10.55f, 9.85f, 14, 12.65f, 10.55f, 14.2f, Vt(T.ThermoScale)));
    }

    // ---------------- Wärme ----------------

    /// <summary>Kohlebecken: bronzene Schale auf drei geschweiften Beinen mit Tatzen, darin die Kohlen, darüber ein Rost für den Topf.</summary>
    private static void BrazierShape(List<ModelBox> l, bool lit)
    {
        int bronze = Vt(T.Bronze), coal = Vt(lit ? T.CoalsLit : T.Coals), iron = Vt(T.CastIron);
        for (int k = 0; k < 3; k++)
        {
            void Leg(ModelBox b) => l.Add(Turned(b, 0, k * 120, 0, 8, 0, 8));
            Leg(Lb(7, 0, 11.6f, 9, 0.8f, 14.2f, bronze)); // Tatze
            Leg(Lb(7.2f, 0.8f, 11.8f, 8.8f, 1.5f, 13.2f, bronze));
            Leg(Lb(7.45f, 1.5f, 11.4f, 8.55f, 3.6f, 12.5f, bronze));
            Leg(Lb(7.45f, 3.6f, 11.9f, 8.55f, 5.6f, 13, bronze));
            Leg(Lb(7.45f, 5.6f, 12.4f, 8.55f, 7.9f, 13.4f, bronze));
            Leg(Lb(7.6f, 2.5f, 8.3f, 8.4f, 3.1f, 11.6f, bronze)); // Strebe zur Mitte
        }
        VarDisc(l, 8, 8, 1, 2.2f, 3.4f, bronze);
        VarDisc(l, 8, 8, 2.6f, 4.8f, 5.5f, bronze);
        VarDisc(l, 8, 8, 4.2f, 5.5f, 6.3f, bronze);
        VarRing(l, 8, 8, 5.3f, 1.2f, 6.3f, 7.4f, bronze);
        VarRing(l, 8, 8, 5.9f, 0.8f, 7.4f, 8.9f, bronze);
        VarRing(l, 8, 8, 6.4f, 1.3f, 8.9f, 9.5f, bronze);
        // Kohlen: ein Bett, darauf einzelne Brocken
        VarDisc(l, 8, 8, 4.9f, 6.3f, 8, coal, coal);
        foreach (var (x, z, r, turn) in ((float, float, float, float)[])[(6, 6.4f, 1, 20), (9.4f, 6, 0.9f, 50), (8.2f, 8.6f, 1.2f, 10), (5.6f, 9.5f, 0.9f, 65), (10.6f, 9.2f, 1, 35), (7.6f, 11, 0.8f, 5)])
            l.Add(Turned(Lb(x - r, 7.8f, z - r, x + r, 8 + r, z + r, coal), 0, turn, 0, x, 8, z));
        // Rost auf drei Knaggen
        foreach (float z in (float[])[5.4f, 7.7f, 10]) l.Add(Lb(2.4f, 9.9f, z, 13.6f, 10.4f, z + 0.6f, iron));
        foreach (float x in (float[])[4.4f, 11]) l.Add(Lb(x, 9.5f, 3, x + 0.6f, 9.95f, 13, iron));
        foreach (int s in (int[])[-1, 1]) // Griffe an den Seiten
        {
            float x = 8 + s * 6.9f;
            l.Add(Lb(x - 0.3f, 7.1f, 6.4f, x + 0.3f, 9.2f, 7, bronze));
            l.Add(Lb(x - 0.3f, 7.1f, 9, x + 0.3f, 9.2f, 9.6f, bronze));
            l.Add(Lb(x - 0.35f, 6.6f, 6.5f, x + 0.35f, 7.2f, 9.5f, bronze));
        }
    }

    /// <summary>Heizlüfter: abgerundetes Blechgehäuse auf Gummifüßen, hinter dem Gitter das Gebläse zwischen zwei Heizwendeln, oben Griff und Regler.</summary>
    private static void HeaterShape(List<ModelBox> l, bool on)
    {
        int shell = Vt(T.HeaterShell), coil = Vt(on ? T.HeaterCoilLit : T.HeaterCoil), black = Vt(T.Bakelite), chrome = Vt(T.Steel);
        foreach (float x in (float[])[3.2f, 11.4f])
            foreach (float z in (float[])[5, 9.8f]) l.Add(Lb(x, 0, z, x + 1.4f, 0.9f, z + 1.4f, black));
        l.Add(Lb(2.6f, 0.9f, 4.4f, 13.4f, 1.9f, 12, shell)); // Gehäuse: vorn offen
        l.Add(Lb(2.2f, 1.9f, 4.2f, 3, 12, 11.9f, shell));
        l.Add(Lb(13, 1.9f, 4.2f, 13.8f, 12, 11.9f, shell));
        l.Add(Lb(2.6f, 12, 4.4f, 13.4f, 12.9f, 12, shell));
        l.Add(Lb(3, 1.9f, 4.3f, 13, 12, 5, shell));
        for (int i = 0; i < 6; i++) l.Add(Lb(4, 3.2f + i * 1.4f, 4.1f, 12, 3.8f + i * 1.4f, 4.4f, black)); // Ansaugschlitze hinten
        l.Add(Lb(3, 1.9f, 5, 13, 12, 5.3f, black));
        l.Add(Lb(7.2f, 6.4f, 5.3f, 8.8f, 8, 7.4f, black)); // Motor
        foreach (float y in (float[])[2.3f, 10.5f]) l.Add(Lb(3.2f, y, 9.2f, 12.8f, y + 1.3f, 9.9f, coil));
        foreach (float x in (float[])[3.1f, 12.2f]) l.Add(Lb(x, 2, 9.1f, x + 0.7f, 12, 10, shell)); // Halter aus Keramik
        for (int i = 0; i < 9; i++) l.Add(Lb(3 + i * 1.18f + 0.1f, 1.9f, 11.5f, 3 + i * 1.18f + 0.42f, 12, 11.8f, chrome));
        foreach (float y in (float[])[4.5f, 9.1f]) l.Add(Lb(3, y, 11.4f, 13, y + 0.35f, 11.9f, chrome));
        foreach (float x in (float[])[5.2f, 10]) l.Add(Lb(x, 12.9f, 7.4f, x + 0.8f, 14.2f, 8.4f, black));
        l.Add(Lb(5.2f, 14.1f, 7.3f, 10.8f, 14.9f, 8.5f, black));
        l.Add(Lb(11.5f, 12.9f, 9.8f, 12.7f, 13.4f, 11, black)); // Regler
        l.Add(Lb(11.95f, 13.4f, 10.2f, 12.25f, 13.6f, 11, chrome));
        l.Add(Lb(3.5f, 12.9f, 10.2f, 4.1f, 13.25f, 10.8f, on ? Vt(T.ThermoRed) : black));
        l.Add(Lb(11.4f, 1.2f, 3.2f, 12, 1.8f, 4.5f, black)); // Kabel
        l.Add(Lb(11.4f, 0, 2.6f, 12, 1.8f, 3.2f, black));
    }

    /// <summary>Das Lüfterrad: Nabe und fünf angestellte Flügel.</summary>
    private static void WheelShape(List<ModelBox> l)
    {
        int blade = Vt(T.Steel), black = Vt(T.Bakelite);
        l.Add(Lb(-0.7f, -0.7f, -0.6f, 0.7f, 0.7f, 0.5f, black));
        for (int k = 0; k < 5; k++) l.Add(Lb(-0.75f, 0.5f, -0.2f + k * 0.01f, 0.75f, 2.5f, 0.1f + k * 0.01f, blade) with { RotZ = k * 72 });
    }

    // ---------------- Sitzen ----------------

    /// <summary>Scherenstuhl: zwei gekreuzte Beinpaare mit einem Bronzebolzen in der Mitte, dazwischen durchhängendes Leder.</summary>
    private static void FoldingStoolShape(List<ModelBox> l)
    {
        int wood = Vt(T.RockerWood), hide = Vt(T.StoolHide), bronze = Vt(T.Bronze);
        foreach (float z in (float[])[3, 11.9f])
        {
            l.Add(Turned(Lb(7.35f, -4.1f, z, 8.65f, 11.2f, z + 1.1f, wood), 0, 0, 57, 8, 3.6f, z));
            l.Add(Turned(Lb(7.35f, -4.1f, z + 0.15f, 8.65f, 11.2f, z + 1.25f, wood), 0, 0, -57, 8, 3.6f, z));
            l.Add(Lb(7.3f, 2.9f, z - 0.25f, 8.7f, 4.3f, z + 1.45f, bronze));
        }
        foreach (float x in (float[])[1.5f, 13.2f]) l.Add(Lb(x, 6.9f, 1.9f, x + 1.3f, 8.1f, 14.1f, wood)); // obere Holme
        foreach (float x in (float[])[3.6f, 11.3f]) l.Add(Lb(x, 0.9f, 3.9f, x + 1.1f, 1.8f, 12.1f, wood)); // Querhölzer unten
        foreach (int s in (int[])[-1, 1]) // das Leder hängt in Stufen durch
        {
            l.Add(Lb(s < 0 ? 1.3f : 12.3f, 7.9f, 2.9f, s < 0 ? 3.7f : 14.7f, 8.4f, 13.1f, hide));
            l.Add(Lb(s < 0 ? 3.5f : 10.1f, 7.35f, 2.9f, s < 0 ? 5.9f : 12.5f, 7.95f, 13.1f, hide));
            for (int k = 0; k < 4; k++) l.Add(Lb(s < 0 ? 1.15f : 14.5f, 7.2f, 3.6f + k * 2.5f, s < 0 ? 1.5f : 14.85f, 8.5f, 4.2f + k * 2.5f, bronze)); // Ziernägel
        }
        l.Add(Lb(5.7f, 6.95f, 2.9f, 10.3f, 7.45f, 13.1f, hide));
        foreach (float z in (float[])[2.75f, 12.95f]) l.Add(Lb(5.8f, 6.8f, z, 10.2f, 7.6f, z + 0.3f, hide)); // umgenähter Rand
    }

    /// <summary>Schaukelstuhl um die Mitte des Bodens: gebogene Kufen, geflochtener Sitz, hohe Lehne aus Stäben, geschwungene Armlehnen.</summary>
    private static void RockerShape(List<ModelBox> l)
    {
        int wood = Vt(T.RockerWood), cane = Vt(T.RockerCane);
        foreach (int s in (int[])[-1, 1])
        {
            float x = s * 5.2f;
            void Part(float half, float y0, float z0, float y1, float z1, float tilt = 0) =>
                l.Add(tilt == 0 ? Lb(x - half, y0, z0, x + half, y1, z1, wood) : Turned(Lb(x - half, y0, z0, x + half, y1, z1, wood), tilt, 0, 0, x, (y0 + y1) / 2, (z0 + z1) / 2));
            Part(0.55f, 0, -2.6f, 0.9f, 3); // Kufe: unten flach, zu den Enden hin in zwei Stufen gebogen
            Part(0.53f, 0.3f, 2.5f, 1.2f, 5.7f, -11);
            Part(0.51f, 1, 5.3f, 1.9f, 7.9f, -24);
            Part(0.53f, 0.3f, -5.3f, 1.2f, -2.1f, 11);
            Part(0.51f, 1, -7.5f, 1.9f, -4.9f, 24);
            Part(0.5f, 0.8f, -4.2f, 6, -3.1f); // Beine
            Part(0.5f, 0.8f, 3.6f, 6, 4.7f);
            Part(0.35f, 3, -3.2f, 3.7f, 3.7f);
            Part(0.5f, 7.2f, -4.3f, 9.9f, -3.3f); // Armstütze
            Part(0.8f, 9.8f, -5, 10.5f, 4.2f); // Armlehne
            Part(0.9f, 9.6f, -5.7f, 10.3f, -4.6f);
            l.Add(Turned(Lb(x - 0.5f, 6, 3.8f, x + 0.5f, 19.6f, 4.9f, wood), -12, 0, 0, x, 6, 4.3f)); // Holm der Lehne
            l.Add(Turned(Lb(x - 0.65f, 19.5f, 3.7f, x + 0.65f, 20.5f, 5, wood), -12, 0, 0, x, 6, 4.3f));
        }
        l.Add(Lb(-5.6f, 5.7f, -5, 5.6f, 6.8f, -3.9f, wood));
        l.Add(Lb(-5.6f, 5.7f, 3.9f, 5.6f, 6.8f, 5, wood));
        l.Add(Lb(-5.7f, 5.72f, -3.9f, -4.6f, 6.78f, 3.9f, wood));
        l.Add(Lb(4.6f, 5.72f, -3.9f, 5.7f, 6.78f, 3.9f, wood));
        l.Add(Lb(-4.7f, 6.2f, -4, 4.7f, 7.05f, 4, cane));
        l.Add(Lb(-5, 3.1f, -0.4f, 5, 3.6f, 0.4f, wood)); // Querholz
        foreach (var (y0, y1) in ((float, float)[])[(8, 9), (17.2f, 19.4f)]) l.Add(Turned(Lb(-4.8f, y0, 4, 4.8f, y1, 4.7f, wood), -12, 0, 0, 0, 6, 4.3f));
        l.Add(Turned(Lb(-4.7f, 9, 4.15f, 4.7f, 17.2f, 4.55f, cane), -12, 0, 0, 0, 6, 4.3f));
        foreach (float x in (float[])[-1.9f, 1.9f]) l.Add(Turned(Lb(x - 0.3f, 8.9f, 4, x + 0.3f, 17.3f, 4.75f, wood), -12, 0, 0, 0, 6, 4.3f));
    }

    /// <summary>Barhocker: schwerer Teller, blanke Säule, Ring für die Füße, rotes Polster mit Zierleiste.</summary>
    private static void BarStoolShape(List<ModelBox> l)
    {
        int chrome = Vt(T.Steel), vinyl = Vt(T.BarVinyl), black = Vt(T.Bakelite);
        VarOctagon(l, 8, 8, 0, 0.35f, 5, black);
        foreach (var (y0, y1, r) in ((float, float, float)[])[(0.35f, 0.75f, 4.8f), (0.75f, 1.15f, 3.6f), (1.15f, 1.7f, 1.8f), (1.7f, 5.6f, 0.8f), (5.5f, 9, 1.15f)]) VarOctagon(l, 8, 8, y0, y1, r, chrome);
        VarOctagon(l, 8, 8, 8.9f, 9.5f, 2.6f, black);
        // Fußring: acht Stücke, an zwei Stangen
        for (int k = 0; k < 8; k++) l.Add(Turned(Lb(6.35f, 3.4f, 11.5f, 9.65f, 3.95f, 12.05f, chrome), 0, k * 45, 0, 8, 0, 8));
        foreach (float turn in (float[])[0, 90]) l.Add(Turned(Lb(4.2f, 3.5f, 7.75f, 11.8f, 3.85f, 8.25f, chrome), 0, turn, 0, 8, 0, 8));
        VarOctagon(l, 8, 8, 9.4f, 9.9f, 4.75f, chrome);
        VarOctagon(l, 8, 8, 9.85f, 10.5f, 4.9f, vinyl);
        VarOctagon(l, 8, 8, 10.5f, 10.95f, 4.5f, vinyl);
        VarOctagon(l, 8, 8, 10.95f, 11.25f, 3.6f, vinyl);
        VarOctagon(l, 8, 8, 11.2f, 11.45f, 0.45f, chrome); // Knopf in der Mitte
    }

    /// <summary>Sitzsack: weicher Haufen, hinten höher als vorn, in der Mitte eine Mulde, mit aufgesetzten Nähten und einer Schlaufe.</summary>
    private static void BeanBagShape(List<ModelBox> l)
    {
        int cloth = Vt(T.BeanCloth), seam = Vt(T.BeanSeam);
        VarOctagon(l, 8, 7.8f, 0, 1.6f, 6.5f, cloth);
        VarOctagon(l, 8, 7.8f, 1.3f, 3.7f, 7.3f, cloth);
        VarOctagon(l, 8, 8.1f, 3.6f, 4.9f, 6.5f, cloth);
        foreach (int s in (int[])[-1, 1]) // die Seiten wölben sich um den Sitz
        {
            l.Add(Turned(Lb(8 + s * 4.9f - 1.5f, 4.3f, 4, 8 + s * 4.9f + 1.5f, 6.6f, 11.6f, cloth), 0, s * 8, s * -14, 8 + s * 4.9f, 5.4f, 7.8f));
            l.Add(Turned(Lb(8 + s * 4 - 1.5f, 6, 9.2f, 8 + s * 4 + 1.5f, 9.4f, 13, cloth), 0, s * 18, s * -8, 8 + s * 4, 7.7f, 11));
        }
        l.Add(Turned(Lb(3.2f, 4.4f, 9.9f, 12.8f, 9.8f, 13.6f, cloth), -14, 0, 0, 8, 5, 11.8f)); // Rücken
        l.Add(Turned(Lb(4.5f, 9.2f, 10.3f, 11.5f, 11.3f, 13.2f, cloth), -14, 0, 0, 8, 5, 11.8f));
        l.Add(Turned(Lb(6, 10.9f, 10.9f, 10, 12.1f, 12.7f, cloth), -14, 0, 0, 8, 5, 11.8f));
        l.Add(Turned(Lb(7.8f, 4.6f, 9.75f, 8.2f, 11.4f, 13.75f, seam), -14, 0, 0, 8, 5, 11.8f));
        l.Add(Turned(Lb(7.2f, 11.9f, 11.5f, 8.8f, 13, 12, seam), -14, 0, 0, 8, 5, 11.8f)); // Schlaufe
        l.Add(Lb(7.8f, 0.4f, 0.4f, 8.2f, 3.9f, 2.5f, seam));
        l.Add(Lb(7.8f, 4.5f, 1.3f, 8.2f, 5.1f, 9.5f, seam));
    }

    // ---------------- Tische ----------------

    /// <summary>Dreifußtisch: runde Bronzeplatte mit getriebenem Rand und Sternmitte auf drei geschweiften Beinen.</summary>
    private static void TripodTableShape(List<ModelBox> l)
    {
        int bronze = Vt(T.Bronze), copper = Vt(T.Copper);
        VarDisc(l, 8, 8, 7.4f, 14.9f, 15.6f, bronze);
        VarRing(l, 8, 8, 7.8f, 0.8f, 15, 16, bronze);
        VarRing(l, 8, 8, 5, 0.5f, 15.6f, 15.75f, copper);
        foreach (float turn in (float[])[0, 45]) l.Add(Turned(Lb(6.3f, 15.6f, 6.3f, 9.7f, 15.72f + turn * 0.001f, 9.7f, copper), 0, turn, 0, 8, 0, 8));
        VarDisc(l, 8, 8, 5.6f, 14.1f, 14.9f, bronze);
        for (int k = 0; k < 3; k++)
        {
            void Leg(ModelBox b) => l.Add(Turned(b, 0, k * 120, 0, 8, 0, 8));
            Leg(Lb(7, 0, 12.2f, 9, 0.9f, 14.8f, bronze)); // Huf
            Leg(Lb(7.3f, 0.9f, 12.6f, 8.7f, 1.7f, 14, bronze));
            Leg(Lb(7.45f, 1.7f, 12.1f, 8.55f, 4.4f, 13.2f, bronze));
            Leg(Lb(7.45f, 4.4f, 11.4f, 8.55f, 7.4f, 12.5f, bronze));
            Leg(Lb(7.45f, 7.4f, 11.9f, 8.55f, 10.6f, 13, bronze));
            Leg(Lb(7.3f, 10.6f, 12.3f, 8.7f, 14.9f, 13.6f, bronze));
            Leg(Lb(7.1f, 11.8f, 12.1f, 8.9f, 12.7f, 13.9f, copper)); // Manschette
            Leg(Lb(7.65f, 5.6f, 8.4f, 8.35f, 6.2f, 11.6f, bronze)); // Strebe zum Ring in der Mitte
        }
        VarRing(l, 8, 8, 1.6f, 0.6f, 5.4f, 6.4f, copper);
    }

    /// <summary>Glastisch: dicke Scheibe mit grüner Kante auf einem Kreuz aus Edelstahl, Gummi dazwischen.</summary>
    private static void GlassTableShape(List<ModelBox> l)
    {
        int pane = Glazing.Tile(Glazing.TileGlass), edge = Vt(T.GlassTop), steel = Vt(T.Steel), black = Vt(T.Bakelite);
        l.Add(Lb(0.5f, 15, 0.5f, 15.5f, 15.9f, 15.5f, pane));
        l.Add(Lb(0.2f, 15, 0.2f, 15.8f, 15.9f, 0.5f, edge)); // geschliffene Kante rundum
        l.Add(Lb(0.2f, 15, 15.5f, 15.8f, 15.9f, 15.8f, edge));
        l.Add(Lb(0.2f, 15, 0.5f, 0.5f, 15.9f, 15.5f, edge));
        l.Add(Lb(15.5f, 15, 0.5f, 15.8f, 15.9f, 15.5f, edge));
        foreach (float turn in (float[])[45, 135])
        {
            void Cross(ModelBox b) => l.Add(Turned(b, 0, turn, 0, 8, 0, 8));
            float up = turn > 90 ? 0.06f : 0;
            Cross(Lb(-0.6f, 13.6f + up, 7.4f, 16.6f, 14.5f + up, 8.6f, steel));
            Cross(Lb(-0.6f, 0.4f + up, 7.4f, 16.6f, 1.2f + up, 8.6f, steel));
            foreach (float x in (float[])[-1, 15.9f])
            {
                Cross(Lb(x, 0.4f, 7.35f, x + 1.1f, 14.5f, 8.65f, steel));
                Cross(Lb(x - 0.05f, 14.5f, 7.3f, x + 1.15f, 15, 8.7f, black));
                Cross(Lb(x - 0.05f, 0, 7.3f, x + 1.15f, 0.45f, 8.7f, black));
            }
        }
    }

    // ---------------- Pumpe, Thermometer, Wetterfahne ----------------

    /// <summary>Schwengelpumpe: Gusssäule mit Ringen auf einer Steinplatte, Auslauf nach vorn mit Haken für den Eimer, hinten das Lager des Schwengels.</summary>
    private static void PumpShape(List<ModelBox> l)
    {
        int paint = Vt(T.PumpPaint), iron = Vt(T.CastIron), stone = BlockRegistry.TileStone;
        l.Add(Lb(1.5f, 0, 1.5f, 14.5f, 1.4f, 14.5f, stone));
        VarDisc(l, 8, 7, 3.4f, 1.4f, 2, iron);
        foreach (var (x, z) in ((float, float)[])[(5.6f, 4.6f), (9.8f, 4.6f), (5.6f, 8.8f), (9.8f, 8.8f)]) l.Add(Lb(x, 2, z, x + 0.7f, 2.45f, z + 0.7f, iron)); // Schrauben
        foreach (var (y0, y1, r) in ((float, float, float)[])[(2, 3, 2.3f), (3, 8.4f, 1.55f), (8.4f, 9.2f, 2.1f), (9.2f, 13, 2), (13, 13.7f, 2.4f), (13.7f, 14.3f, 1.8f), (14.3f, 14.8f, 1)]) VarDisc(l, 8, 7, r, y0, y1, paint);
        foreach (float y in (float[])[4.4f, 7]) VarRing(l, 8, 7, 1.8f, 0.4f, y, y + 0.4f, iron);
        l.Add(Lb(7, 10, 8.9f, 9, 12, 11, paint)); // Auslauf: erst vor, dann nach unten
        l.Add(Lb(6.9f, 9.8f, 10.9f, 9.1f, 12.1f, 11.5f, iron));
        l.Add(Lb(7, 9.7f, 11.4f, 9, 11.8f, 13, paint));
        l.Add(Lb(7.05f, 8.5f, 11.7f, 8.95f, 9.8f, 13.3f, paint));
        l.Add(Lb(6.9f, 8.2f, 11.55f, 9.1f, 8.6f, 13.45f, iron));
        l.Add(Lb(7.7f, 11.8f, 12, 8.3f, 12.5f, 12.6f, iron)); // Haken für den Eimer
        l.Add(Lb(7.7f, 12.1f, 12.6f, 8.3f, 12.9f, 13.2f, iron));
        foreach (float x in (float[])[6.9f, 8.6f]) // Lagerbock hinten
        {
            l.Add(Lb(x, 11.2f, 4.3f, x + 0.5f, 13.6f, 5.9f, iron));
        }
        l.Add(Lb(6.7f, 12.6f, 4.9f, 9.3f, 13.2f, 5.5f, iron));
        l.Add(Lb(7.75f, 14.8f, 6.75f, 8.25f, 15.9f, 7.25f, Vt(T.Steel))); // Kolbenstange
    }

    /// <summary>Der Schwengel um sein Lager: kurzer Arm über die Kolbenstange, langer geschwungener nach hinten unten, am Ende ein Griff.</summary>
    private static void LeverShape(List<ModelBox> l)
    {
        int iron = Vt(T.CastIron);
        l.Add(Lb(-0.45f, -0.55f, -0.7f, 0.45f, 0.75f, 0.7f, iron));
        l.Add(Lb(-0.3f, 0.5f, -0.3f, 0.3f, 1.4f, 2.6f, iron) with { RotX = -20 });
        l.Add(Lb(-0.35f, -0.5f, -2.8f, 0.35f, 0.5f, -0.4f, iron) with { RotX = -18 });
        l.Add(Turned(Lb(-0.33f, -2.2f, -4.1f, 0.33f, -1.3f, -2.3f, iron), -45, 0, 0, 0, -1.6f, -2.9f));
        l.Add(Lb(-0.35f, -7, -4, 0.35f, -2.2f, -3.2f, iron));
        l.Add(Lb(-0.5f, -8.6f, -4.25f, 0.5f, -6.8f, -2.95f, iron));
    }

    /// <summary>Thermometer: geschwungenes Brettchen an der Wand (−Z), weiße Tafel mit Strichen, Messingschellen, Glasrohr und rote Kugel.</summary>
    private static void ThermometerShape(List<ModelBox> l)
    {
        int wood = Vt(T.CabinetWood), brass = Vt(T.Brass), scale = Vt(T.HeaterShell), red = Vt(T.ThermoRed);
        l.Add(Lb(5.4f, 2, 0, 10.6f, 14.4f, 1.1f, wood));
        l.Add(Lb(6.2f, 14.4f, 0.05f, 9.8f, 15.3f, 1.05f, wood));
        l.Add(Lb(7.2f, 15.3f, 0.1f, 8.8f, 15.8f, 1, wood));
        l.Add(Lb(6.1f, 1.2f, 0.05f, 9.9f, 2, 1.05f, wood));
        l.Add(Lb(7.6f, 14.6f, 1, 8.4f, 15.4f, 1.25f, brass)); // Nagel
        l.Add(Lb(5.9f, 3.9f, 1, 10.1f, 13.7f, 1.5f, scale));
        for (int i = 0; i <= 8; i++) // Striche neben dem Rohr, jeder vierte lang
            foreach (int s in (int[])[-1, 1])
            {
                float y = VariantBlocks.ScaleLow + (VariantBlocks.ScaleHigh - VariantBlocks.ScaleLow) * i / 8, x = 8 + s * (i % 4 == 0 ? 1.25f : 1.05f), half = i % 4 == 0 ? 0.55f : 0.35f;
                l.Add(Lb(x - half, y - 0.1f, 1.4f, x + half, y + 0.1f, 1.6f, Vt(T.Pitch)));
            }
        l.Add(Lb(7.45f, VariantBlocks.ScaleLow - 0.3f, 1.45f, 8.55f, VariantBlocks.ScaleHigh + 0.4f, 2.25f, Vt(T.GlassTop))); // Glasrohr hinter der Säule
        foreach (float y in (float[])[4.3f, 13]) l.Add(Lb(6.9f, y, 1.45f, 9.1f, y + 0.5f, 2.9f, brass));
        l.Add(Lb(7.2f, 2.5f, 1.3f, 8.8f, 4.1f, 2.9f, red)); // Kugel
        l.Add(Lb(7.35f, 2.3f, 1.45f, 8.65f, 4.3f, 2.75f, red));
        l.Add(Lb(7.05f, 2.65f, 1.45f, 8.95f, 3.95f, 2.75f, red));
    }

    /// <summary>Ständer der Wetterfahne: Fuß für den First, Stange, Kreuz mit den vier Himmelsrichtungen und eine Kugel.</summary>
    private static void VaneStandShape(List<ModelBox> l)
    {
        int iron = Vt(T.CastIron), gilt = Vt(T.Gilt);
        l.Add(Lb(5, 0, 5, 11, 0.6f, 11, iron));
        foreach (float turn in (float[])[45, 135]) l.Add(Turned(Lb(4.6f, 0.6f, 7.6f, 11.4f, 1.5f, 8.4f, iron), 0, turn, 0, 8, 0, 8));
        l.Add(Lb(7.5f, 0.6f, 7.5f, 8.5f, 9.6f, 8.5f, iron));
        l.Add(Lb(1.8f, 6.3f, 7.7f, 14.2f, 6.9f, 8.3f, iron));
        l.Add(Lb(7.7f, 6.3f, 1.8f, 8.3f, 6.88f, 14.2f, iron));
        VarDisc(l, 8, 8, 1.2f, 8.7f, 10.4f, gilt);
        VarDisc(l, 8, 8, 0.8f, 8.3f, 10.9f, gilt);
        l.Add(Lb(7.7f, 10.9f, 7.7f, 8.3f, 11.4f, 8.3f, iron));
        // N, S, W, O als kleine Schilder aus Stäben, von außen zu lesen
        void Stroke(int side, float x0, float y0, float x1, float y1)
        {
            (float ax, float az, float bx, float bz) = side switch
            {
                0 => (-x1, -7.2f, -x0, -6.8f), // N: von Norden gesehen liegt rechts im Westen
                1 => (x0, 6.8f, x1, 7.2f),
                2 => (-7.2f, x0, -6.8f, x1),
                _ => (6.8f, -x1, 7.2f, -x0),
            };
            l.Add(Lb(8 + ax, 6.9f + y0, 8 + az, 8 + bx, 6.9f + y1, 8 + bz, gilt));
        }
        Stroke(0, -1.2f, 0, -0.8f, 2.6f); Stroke(0, 0.8f, 0, 1.2f, 2.6f); Stroke(0, -0.8f, 1.5f, -0.3f, 2.2f); Stroke(0, -0.3f, 0.9f, 0.3f, 1.6f); Stroke(0, 0.3f, 0.3f, 0.8f, 1); // N
        Stroke(1, -1.1f, 0, 1.1f, 0.45f); Stroke(1, -1.1f, 1.1f, 1.1f, 1.5f); Stroke(1, -1.1f, 2.15f, 1.1f, 2.6f); Stroke(1, 0.7f, 0.45f, 1.1f, 1.1f); Stroke(1, -1.1f, 1.5f, -0.7f, 2.15f); // S
        Stroke(2, -1.4f, 0.5f, -1, 2.6f); Stroke(2, -0.2f, 0.5f, 0.2f, 1.8f); Stroke(2, 1, 0.5f, 1.4f, 2.6f); Stroke(2, -1.1f, 0, -0.1f, 0.5f); Stroke(2, 0.1f, 0, 1.1f, 0.5f); // W
        Stroke(3, -1.1f, 0.4f, -0.7f, 2.2f); Stroke(3, 0.7f, 0.4f, 1.1f, 2.2f); Stroke(3, -0.8f, 0, 0.8f, 0.45f); Stroke(3, -0.8f, 2.15f, 0.8f, 2.6f); // O
    }

    /// <summary>Der drehende Teil um die Stange: unten ein Pfeil (Spitze nach −Z, in den Wind), darauf der vergoldete Hahn im Umriss.</summary>
    private static void VaneShape(List<ModelBox> l)
    {
        int iron = Vt(T.CastIron), gilt = Vt(T.Gilt), red = Vt(T.ThermoRed);
        void G(float z0, float y0, float z1, float y1, int tile, float half = 0.22f) => l.Add(Lb(-half, y0, z0, half, y1, z1, tile));
        l.Add(Lb(-0.5f, 0, -0.5f, 0.5f, 1.4f, 0.5f, iron));
        G(-6, 0.3f, 6, 0.9f, iron);
        G(-7.6f, 0.4f, -6.8f, 0.8f, gilt, 0.3f); // Spitze
        G(-6.9f, 0, -6.2f, 1.2f, gilt, 0.28f);
        G(-6.3f, -0.4f, -5.6f, 1.6f, gilt, 0.26f);
        G(5, -0.5f, 7.2f, 0.3f, gilt); // Befiederung
        G(5, 0.9f, 7.2f, 1.7f, gilt);
        G(-0.9f, 0.9f, -0.5f, 2.2f, gilt); // Beine
        G(0.5f, 0.9f, 0.9f, 2.2f, gilt);
        G(-2, 2.1f, 2.2f, 4.4f, gilt, 0.34f); // Leib
        G(-2.6f, 2.9f, -1.9f, 5, gilt, 0.3f); // Brust
        G(-2.9f, 4.4f, -1.5f, 6.6f, gilt, 0.28f); // Hals
        G(-3.4f, 6, -1.7f, 7.5f, gilt, 0.3f); // Kopf
        G(-4.1f, 6.5f, -3.4f, 7, iron); // Schnabel
        G(-3.3f, 5.3f, -2.8f, 6, red); // Kehllappen
        foreach (var (z, y) in ((float, float)[])[(-3.2f, 8.1f), (-2.6f, 8.5f), (-2, 8)]) G(z, 7.4f, z + 0.5f, y, red); // Kamm
        G(2, 3, 3.1f, 5.6f, gilt, 0.28f); // Schwanz in Sicheln
        G(2.8f, 4.4f, 3.9f, 7.4f, gilt, 0.26f);
        G(3.7f, 5.6f, 4.8f, 7.9f, gilt, 0.24f);
        G(4.6f, 4.4f, 5.5f, 7.1f, gilt);
        G(5.3f, 3.5f, 6, 5.6f, gilt, 0.2f);
        G(-0.9f, 2.7f, 1.3f, 3.7f, iron, 0.4f); // Flügel
    }
}

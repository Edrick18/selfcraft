using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Wie sich ein Teil des Walzwerks bewegt (<see cref="Models.MillPlace"/>).</summary>
public enum MillMove
{
    LowerRoll,
    UpperRoll,   // gegenläufig, und höher oder tiefer gestellt
    Chocks,      // Lager der oberen Walze: gehen mit ihr auf und ab
    LowerPinion,
    UpperPinion,
    Screw,       // Druckspindeln: drehen sich und drücken die Lager herunter
    Handwheel,
    TableRoll,   // Rollgang
    Lever,       // Hebel am Wendekasten: kippt, wenn die Walzen umkehren
    Pointer,     // Zeiger auf der Tafel mit den fünf Programmen
}

/// <summary>Ein beweglicher Teil: Quader um seinen Drehpunkt <paramref name="At"/> (Pixel, lokaler Rahmen); <paramref name="Top"/>: er sitzt in der oberen Hälfte.</summary>
public sealed record MillPart(MillMove Move, (float X, float Y, float Z) At, IReadOnlyList<ModelBox> Boxes, bool Top);

/// <summary>
/// Stellung aller Teile: Drehung der unteren Walze (Bogenmaß, + treibt nach hinten), Walzspalt (Pixel), Drehung des Rollgangs, Hebel (−1 bis 1), Zeiger.
/// </summary>
public readonly record struct MillPose(float Roll, float Gap, float Table, float Lever, float Program);

/// <summary>
/// Industrie, Gruppe „Walzwerk“ (<see cref="Rolling"/>). Lokaler Rahmen: Pixel ab der Mitte der unteren Hälfte, X quer (die Welle), +Y oben, +Z zur
/// Ausgabe. Auf einem Ziegelsockel mit Zundergrube stehen zwei schwere Ständer aus Guss; darin liegen in Messinglagern zwei stählerne Walzen, die
/// untere fest auf der Welle, die obere zwischen den Druckspindeln. Auf der einen Seite kämmen zwei Zahnräder und nehmen die obere Walze mit, auf der
/// anderen kehrt ein Wendekasten den Lauf um. Obenauf dreht das Handrad beide Spindeln. Festes steht im Chunk-Netz, alles andere und das glühende Stück
/// zeichnet das Spiel (RollingRenderer) mit <see cref="MillParts"/>, <see cref="MillPlace"/> und <see cref="MillPiece"/>.
/// </summary>
public static partial class Models
{
    /// <summary>Walzlinie: so hoch über der Mitte der unteren Hälfte liegt das Walzgut auf (Pixel), gleich hoch wie das Förderband dahinter.</summary>
    public const float MillLine = RollMotion.Radius;

    /// <summary>So weit steht der Walzspalt offen, solange nichts gewalzt wird (Pixel): ein Barren passt hinein.</summary>
    public const float MillOpen = 3.4f;

    /// <summary>Mitte des oberen Zahnrads; halb so weit reicht der Teilkreis. Zähne je Rad.</summary>
    private const float MillPinionAt = 10.6f;
    private const int MillTeeth = 14;

    /// <summary>Halbmesser der Rollgangsrollen, und wie weit die Spindeln außen stehen.</summary>
    public const float MillTableR = 0.9f;
    private const float MillScrewX = 5.45f;

    /// <summary>Drehung des Handrads je Pixel, um den sich der Spalt ändert (Grad), und wie weit der Hebel kippt.</summary>
    private const float MillWheelTurn = 210, MillLeverTilt = 24;

    private static ModelBox Mill(float side, float x0, float y0, float z0, float x1, float y1, float z1, int tile, int ends = -1, int top = -1) =>
        new(MathF.Min(side * x0, side * x1), y0, z0, MathF.Max(side * x0, side * x1), y1, z1, tile, ends, TopTile: top);

    /// <summary>Walze um die X-Achse aus <paramref name="n"/> gekreuzten Leisten (2n Ecken); <paramref name="skin"/> rundum, <paramref name="end"/> an den Stirnen.</summary>
    private static void MillRound(List<ModelBox> list, float x0, float x1, float r, int n, int skin, int end, float y = 0, float z = 0)
    {
        float half = r * MathF.Tan(MathF.PI / (2 * n));
        for (int k = 0; k < n; k++)
            list.Add(new ModelBox(x0, y - r, z - half, x1, y + r, z + half, end, TopTile: skin, RotX: k * 180f / n, Ox: 0, Oy: y, Oz: z, Dv: k * 0.21f));
    }

    /// <summary>
    /// Lagerdeckel außen am Block (<paramref name="side"/>): die Stirnen der vier Leisten liegen von selbst um <see cref="MillLap"/> gestaffelt, knapp unter
    /// dem Wellenstummel, der bis zur Blockgrenze reicht. Dicht beieinander ist hier sonst kein Platz, ohne dass Flächen flimmern.
    /// </summary>
    private static void MillBoss(List<ModelBox> list, float side, float r, int tile, float y = 0)
    {
        float half = r * MfTan22;
        for (int k = 0; k < 4; k++)
            list.Add(Mill(side, 6.9f, y - r, -half, 8 - (k + 1) * MillLap, y + r, half, tile, tile, tile) with { RotX = k * 45, Oy = y, Dv = k * 0.21f });
    }

    private const float MillLap = 0.08f;

    /// <summary>Scheibe um die Hochachse (Zahnräder und Handrad obenauf).</summary>
    private static void MillFlat(List<ModelBox> list, float y0, float y1, float r, int n, int rim, int top)
    {
        float half = r * MathF.Tan(MathF.PI / (2 * n));
        for (int k = 0; k < n; k++) list.Add(new ModelBox(-r, y0, -half, r, y1, half, rim, TopTile: top, RotY: k * 180f / n));
    }

    // ---------------- Festes ----------------

    /// <summary>Untere Hälfte: Sockel, Ständer, Lager der unteren Walze, Zahnradstuhl, Wendekasten, Rollgang.</summary>
    private static List<ModelBox> MillFixed()
    {
        int iron = Rolling.Tile(Rolling.TileIron), edge = Rolling.Tile(Rolling.TileEdge), brass = Rolling.Tile(Rolling.TileBrass), brick = Rolling.Tile(Rolling.TileBrick),
            course = Rolling.Tile(Rolling.TileBrickTop), scale = Rolling.Tile(Rolling.TileScale), rivet = Rolling.Tile(Rolling.TileRivet), grease = Rolling.Tile(Rolling.TileGrease),
            box = Rolling.Tile(Rolling.TileCase);
        var list = new List<ModelBox>
        {
            // Sockel: links ganz, rechts mit einem Schacht, in den das untere Zahnrad taucht; dazwischen die Grube für den Zunder
            new(-8, -8, -8, -4.9f, -4, 8, brick, TopTile: course),
            new(4.9f, -8, -8, 6.4f, -4, 8, brick, TopTile: course),
            new(6.4f, -8, -8, 8, -4, -6.3f, brick, TopTile: course),
            new(6.4f, -8, 6.3f, 8, -4, 8, brick, TopTile: course),
            new(6.4f, -8, -6.3f, 8, -6.3f, 6.3f, brick, TopTile: grease),
            new(-4.9f, -8, -8, 4.9f, -5, -6.7f, brick, TopTile: course),
            new(-4.9f, -8, 6.7f, 4.9f, -5, 8, brick, TopTile: course),
            new(-4.9f, -8, -6.7f, 4.9f, -7.3f, 6.7f, scale),
            // Zunder, der sich unter dem Walzspalt häuft
            new(-3.1f, -7.3f, -1.9f, 2.7f, -6.7f, 2.3f, scale, RotY: 8),
            new(-1.6f, -6.7f, -1.1f, 1.9f, -6.2f, 1.3f, scale, RotY: -14),
            new(1.6f, -7.3f, 3.1f, 3.6f, -6.9f, 4.7f, scale, RotY: 21, Ox: 2.6f, Oz: 3.9f),
        };
        foreach (float s in BothSides)
        {
            list.Add(Mill(s, 4.5f, -4, -7, 6.35f, -3.2f, 7, iron, top: edge)); // Sohlplatte
            list.Add(Mill(s, 4.55f, -3.1f, -3.45f, 6.25f, 2.7f, 3.45f, iron)); // Einbaustück, darin die Lagerschale
            list.Add(Mill(s, 4.5f, -2.2f, -2.2f, 6.4f, 2.2f, 2.2f, brass));
            list.Add(Mill(s, 5.1f, 2.7f, -0.6f, 5.9f, 3.3f, 0.6f, brass)); // Fettbüchse
            foreach (float e in BothSides)
            {
                float z0 = MathF.Min(e * 3.5f, e * 6.1f), z1 = MathF.Max(e * 3.5f, e * 6.1f);
                list.Add(Mill(s, 4.6f, -3.2f, z0, 6.3f, 8, z1, iron)); // Ständerholm
                list.Add(Mill(s, 4.55f, -3.2f, MathF.Min(e * 3.4f, e * 6.6f), 6.35f, -2.2f, MathF.Max(e * 3.4f, e * 6.6f), iron)); // sein Fuß
                foreach (float x in (float[])[4.8f, 5.7f]) list.Add(Mill(s, x, -3.2f, MathF.Min(e * 6.65f, e * 6.95f) - 0.15f, x + 0.5f, -2.75f, MathF.Max(e * 6.65f, e * 6.95f), rivet)); // Ankerschrauben
                // Rollgang: Wangen, Beine, Zugstange
                float t0 = MathF.Min(e * 6.1f, e * 8), t1 = MathF.Max(e * 6.1f, e * 8), l0 = MathF.Min(e * 6.8f, e * 7.6f), l1 = MathF.Max(e * 6.8f, e * 7.6f);
                list.Add(Mill(s, 4.5f, 2.5f, t0, 5.3f, 5.9f, t1, iron, top: edge));
                list.Add(Mill(s, 4.95f, -4, l0, 5.65f, 2.6f, l1, iron));
                list.Add(Mill(s, 5.3f, 3.6f, MathF.Min(e * 6.6f, e * 7.4f), 5.65f, 4.6f, MathF.Max(e * 6.6f, e * 7.4f), brass)); // Lagerdeckel der Rolle
            }
        }
        foreach (float e in BothSides)
        {
            list.Add(new ModelBox(-4.7f, -3, MathF.Min(e * 5.1f, e * 6), 4.7f, -1.7f, MathF.Max(e * 5.1f, e * 6), iron)); // Holm zwischen den Ständern
            list.Add(new ModelBox(-5, -0.4f, MathF.Min(e * 6.95f, e * 7.45f), 5, 0.1f, MathF.Max(e * 6.95f, e * 7.45f), edge)); // Zugstange zwischen den Beinen
        }
        // Zahnradstuhl rechts: ein schmaler Bock hält die Wellen der beiden Räder von außen
        list.Add(new ModelBox(7.5f, -6.3f, -1.2f, 7.6f, 8, 1.2f, iron));
        list.Add(new ModelBox(7.5f, -6.3f, -2.6f, 7.85f, -5.4f, 2.6f, iron));
        MillBoss(list, 1, 2, brass);
        // Wendekasten links: hier greift die Welle an, drinnen wird umgekehrt
        list.Add(new ModelBox(-7.35f, -4, -3.3f, -6.35f, 3.4f, 3.3f, box));
        list.Add(new ModelBox(-7.5f, -4, -3.6f, -6.35f, -3.1f, 3.6f, iron));
        list.Add(new ModelBox(-7.5f, 2.7f, -3.5f, -6.35f, 3.6f, 3.5f, box, TopTile: edge));
        MillBoss(list, -1, 1.8f, brass);
        list.Add(new ModelBox(-7.55f, -2.3f, -2.3f, -7.3f, 2.3f, 2.3f, iron));
        foreach (float y in (float[])[-2.6f, 1.7f])
            foreach (float z in BothSides) list.Add(new ModelBox(-7.65f, y, z * 2.75f - 0.3f, -7.3f, y + 0.6f, z * 2.75f + 0.3f, rivet));
        list.Add(new ModelBox(-7.55f, 3.6f, -1, -6.65f, 4.3f, 1, iron)); // Bock des Hebels
        return list;
    }

    /// <summary>Obere Hälfte: die Holme laufen weiter und schließen sich im Joch, darüber die Brücke für Zahnräder und Handrad.</summary>
    private static List<ModelBox> MillHead()
    {
        int iron = Rolling.Tile(Rolling.TileIron), edge = Rolling.Tile(Rolling.TileEdge), brass = Rolling.Tile(Rolling.TileBrass), rivet = Rolling.Tile(Rolling.TileRivet),
            dark = Rolling.Tile(Rolling.TileBore);
        var list = new List<ModelBox>();
        foreach (float s in BothSides)
        {
            foreach (float e in BothSides)
            {
                list.Add(Mill(s, 4.6f, 8, MathF.Min(e * 3.5f, e * 6.1f), 6.3f, 15.3f, MathF.Max(e * 3.5f, e * 6.1f), iron));
                // Knagge in der Ecke zwischen Holm und Joch
                float cz = e * 3.5f;
                list.Add(Mill(s, 4.75f, 14.45f, cz - 0.75f, 6.15f, 15.95f, cz + 0.75f, iron) with { RotX = 45, Oy = 15.2f, Oz = cz });
            }
            list.Add(Mill(s, 4.5f, 15.2f, -6.2f, 6.4f, 18.2f, 6.2f, iron)); // Joch
            list.Add(Mill(s, 4.6f, 18.2f, -4.6f, 6.3f, 19, 4.6f, iron, top: edge));
            list.Add(Mill(s, 4.4f, 18.9f, -1.5f, 6.5f, 19.95f, 1.5f, brass)); // Mutter der Druckspindel
            foreach (float z in (float[])[-5.4f, -3.4f, 3.4f, 5.4f]) list.Add(Mill(s, 6.3f, 16.4f, z - 0.35f, 6.6f, 17.1f, z + 0.35f, rivet));
        }
        foreach (float e in BothSides) list.Add(new ModelBox(-4.6f, 16.2f, MathF.Min(e * 4.7f, e * 6), 4.6f, 18.1f, MathF.Max(e * 4.7f, e * 6), iron, TopTile: edge));
        list.Add(new ModelBox(-6.2f, 19, -1.3f, 6.2f, 19.8f, 1.3f, iron, TopTile: edge)); // Brücke
        list.Add(new ModelBox(-1.3f, 19.8f, -1.2f, 1.3f, 20.05f, 1.2f, brass));
        // Zahnradstuhl, oberer Teil
        list.Add(new ModelBox(7.5f, 8, -1.2f, 7.6f, 12.9f, 1.2f, iron));
        MillBoss(list, 1, 1.8f, brass, MillPinionAt);
        list.Add(new ModelBox(6.2f, 15.6f, -1, 7.8f, 16.6f, 1, iron)); // hält den Bock am Joch
        list.Add(new ModelBox(7.5f, 12.8f, -0.9f, 7.7f, 16.5f, 0.9f, iron));
        // Tafel mit den fünf Programmen, vorn wo man die Barren hineinlegt: Blech, Schiene, Kesselblech, Rohr, Stange im Querschnitt
        list.Add(new ModelBox(-3.7f, 16.35f, -6.25f, 3.7f, 17.75f, -5.9f, brass));
        const float z0 = -6.36f, z1 = -6.2f, y = 17;
        void Mark(float x, float x0, float y0, float x1, float y1) => list.Add(new ModelBox(x + x0, y + y0, z0, x + x1, y + y1, z1, dark));
        float at = MillMark(0);
        Mark(at, -0.65f, -0.13f, 0.65f, 0.13f);
        at = MillMark(1);
        Mark(at, -0.5f, -0.5f, 0.5f, -0.25f);
        Mark(at, -0.14f, -0.25f, 0.14f, 0.2f);
        Mark(at, -0.3f, 0.2f, 0.3f, 0.5f);
        at = MillMark(2);
        Mark(at, -0.65f, -0.3f, 0.65f, 0.3f);
        at = MillMark(3);
        Mark(at, -0.5f, -0.5f, 0.5f, -0.25f);
        Mark(at, -0.5f, 0.25f, 0.5f, 0.5f);
        Mark(at, -0.5f, -0.25f, -0.25f, 0.25f);
        Mark(at, 0.25f, -0.25f, 0.5f, 0.25f);
        at = MillMark(4);
        Mark(at, -0.36f, -0.2f, 0.36f, 0.2f);
        Mark(at, -0.2f, 0.2f, 0.2f, 0.36f);
        Mark(at, -0.2f, -0.36f, 0.2f, -0.2f);
        return list;
    }

    /// <summary>Wo auf der Tafel das Zeichen eines Programms steht (von vorn gesehen von links nach rechts, also gegen X).</summary>
    private static float MillMark(float program) => 2.9f - program * 1.45f;

    /// <summary>Das feste Gerüst beider Hälften im lokalen Rahmen; das Spiel legt den Schein des Stücks darüber.</summary>
    public static IReadOnlyList<ModelBox> MillFrame => field ??= [.. MillFixed(), .. MillHead()];

    // ---------------- Bewegliches ----------------

    /// <summary>Alles, was das Spiel selbst zeichnet, einmal gebaut.</summary>
    public static IReadOnlyList<MillPart> MillParts => field ??= BuildMillParts();

    private static MillPart[] BuildMillParts()
    {
        int iron = Rolling.Tile(Rolling.TileIron), edge = Rolling.Tile(Rolling.TileEdge), brass = Rolling.Tile(Rolling.TileBrass), roll = Rolling.Tile(Rolling.TileRoll),
            end = Rolling.Tile(Rolling.TileRollEnd), gear = Rolling.Tile(Rolling.TileGear), wheel = Rolling.Tile(Rolling.TileWheel), rivet = Rolling.Tile(Rolling.TileRivet);
        var parts = new List<MillPart>();
        void Add(MillMove move, (float, float, float) at, bool top, Action<List<ModelBox>> build)
        {
            var list = new List<ModelBox>();
            build(list);
            parts.Add(new MillPart(move, at, Separate(list), top));
        }
        void Barrel(List<ModelBox> list)
        {
            MillRound(list, -4.3f, 4.3f, RollMotion.Radius, 8, roll, end);
            MillRound(list, -4.5f, 4.5f, 3.2f, 4, end, end); // Bund, dann der Zapfen in der Lagerschale
            MillRound(list, -6.75f, 6.44f, 1.35f, 4, end, end);
        }
        void Pinion(List<ModelBox> list, float phase)
        {
            MillRound(list, 6.5f, 7.3f, 4.75f, 8, gear, gear);
            for (int k = 0; k < MillTeeth; k++) list.Add(new ModelBox(6.45f, 4.4f, -0.52f, 7.35f, 5.72f, 0.52f, gear, TopTile: edge, RotX: phase + k * 360f / MillTeeth));
            MillRound(list, 7.3f, 7.48f, 3.9f, 8, edge, iron); // vertiefte Scheibe zwischen Kranz und Nabe
            for (int k = 0; k < 4; k++) list.Add(new ModelBox(7.3f, 2.5f, -0.45f, 7.52f, 3.5f, 0.45f, rivet, RotX: 45 + k * 90));
        }
        Add(MillMove.LowerRoll, (0, 0, 0), false, Barrel);
        Add(MillMove.UpperRoll, (0, 2 * MillLine, 0), true, Barrel);
        Add(MillMove.LowerPinion, (0, 0, 0), false, l => Pinion(l, 0));
        Add(MillMove.UpperPinion, (0, MillPinionAt, 0), true, l => Pinion(l, 180f / MillTeeth));
        Add(MillMove.Chocks, (0, 2 * MillLine, 0), true, l =>
        {
            foreach (float s in BothSides)
            {
                l.Add(Mill(s, 4.55f, -3, -3.45f, 6.25f, 1.2f, 3.45f, iron));
                l.Add(Mill(s, 4.5f, -2.2f, -2.2f, 6.4f, 0.9f, 2.2f, brass));
                l.Add(Mill(s, 4.6f, 1.2f, -1.6f, 6.2f, 1.7f, 1.6f, edge)); // Druckplatte
            }
        });
        foreach (float s in BothSides)
            Add(MillMove.Screw, (s * MillScrewX, 2 * MillLine, 0), true, l =>
            {
                MillFlat(l, 1.5f, 8.7f, 0.7f, 4, edge, edge);
                for (int k = 0; k < 8; k++) MillFlat(l, 2.4f + k * 0.78f, 2.75f + k * 0.78f, 0.85f, 4, end, end); // Gewinde
            });
        foreach (float s in BothSides) // die Räder auf den Spindeln bleiben auf der Brücke
            Add(MillMove.Handwheel, (s * MillScrewX, 0, 0), true, l =>
            {
                MillFlat(l, 20, 20.8f, 2.05f, 4, gear, gear);
                for (int k = 0; k < 10; k++) l.Add(new ModelBox(-0.35f, 20.02f, 1.8f, 0.35f, 20.78f, 2.55f, gear, TopTile: edge, RotY: k * 36 + 18));
            });
        Add(MillMove.Handwheel, (0, 0, 0), true, l =>
        {
            MillFlat(l, 20, 20.8f, 2.75f, 4, gear, gear);
            for (int k = 0; k < 13; k++) l.Add(new ModelBox(-0.35f, 20.02f, 2.4f, 0.35f, 20.78f, 3.25f, gear, TopTile: edge, RotY: k * 360f / 13));
            MillFlat(l, 20.05f, 22.6f, 0.7f, 2, edge, edge);
            MillFlat(l, 22.2f, 23.1f, 1.3f, 4, iron, brass);
            for (int k = 0; k < 2; k++) l.Add(new ModelBox(-5.6f, 22.35f, -0.4f, 5.6f, 22.95f, 0.4f, wheel, TopTile: wheel, RotY: k * 90));
            const float rim = 5.9f;
            float chord = rim * MathF.Tan(MathF.PI / 12);
            for (int k = 0; k < 12; k++) l.Add(new ModelBox(-chord, 22.2f, rim - 0.95f, chord, 23.1f, rim, wheel, TopTile: wheel, RotY: k * 30));
            l.Add(new ModelBox(-0.35f, 23, 4.95f, 0.35f, 23.9f, 5.65f, brass)); // Griff
        });
        foreach (float z in (float[])[-7, -4.5f, 4.5f, 7])
            Add(MillMove.TableRoll, (0, MillLine - MillTableR, z), false, l =>
            {
                MillRound(l, -4.45f, 4.45f, MillTableR, 4, edge, end);
                foreach (float x in (float[])[-2.6f, 2.6f]) MillRound(l, x - 0.25f, x + 0.25f, MillTableR + 0.02f, 4, iron, iron);
            });
        Add(MillMove.Lever, (-7.1f, 4, 0), false, l =>
        {
            l.Add(new ModelBox(-0.32f, -0.2f, -0.32f, 0.32f, 5.6f, 0.32f, edge));
            l.Add(new ModelBox(-0.6f, 5.4f, -0.6f, 0.6f, 6.7f, 0.6f, wheel));
            l.Add(new ModelBox(-0.62f, -0.55f, -0.7f, 0.62f, 0.55f, 0.7f, brass));
        });
        Add(MillMove.Pointer, (0, 17.75f, -6.2f), true, l =>
        {
            l.Add(new ModelBox(-0.45f, 0, -0.18f, 0.45f, 0.85f, 0.2f, wheel));
            l.Add(new ModelBox(-0.3f, -0.3f, -0.17f, 0.3f, 0.3f, 0.15f, wheel, RotZ: 45));
        });
        return [.. parts];
    }

    /// <summary>Wo ein Teil in dieser Stellung steht: verschoben (Pixel, lokaler Rahmen) und um seinen Punkt gedreht (Grad um X, um Y).</summary>
    public static ((float X, float Y, float Z) At, float RotX, float RotY) MillPlace(MillPart p, MillPose pose)
    {
        float roll = pose.Roll * 180 / MathF.PI, turn = -(pose.Gap - MillOpen) * MillWheelTurn;
        var up = (p.At.X, p.At.Y + pose.Gap, p.At.Z);
        return p.Move switch
        {
            MillMove.LowerRoll or MillMove.LowerPinion => (p.At, roll, 0),
            MillMove.UpperRoll => (up, -roll, 0),
            MillMove.UpperPinion => (p.At, -roll, 0),
            MillMove.Chocks => (up, 0, 0),
            MillMove.Screw => (up, 0, -turn * 13 / 10),
            MillMove.Handwheel => (p.At, 0, p.At.X == 0 ? turn : -turn * 13 / 10),
            MillMove.TableRoll => (p.At, pose.Table * 180 / MathF.PI, 0),
            MillMove.Lever => (p.At, pose.Lever * MillLeverTilt, 0),
            _ => ((MillMark(pose.Program), p.At.Y, p.At.Z), 0, 0),
        };
    }

    // ---------------- Das Stück zwischen den Walzen ----------------

    /// <summary>
    /// Das Walzgut in diesem Augenblick (lokaler Rahmen): vor und hinter dem Spalt mit altem und neuem Querschnitt. Zwei Barren fürs Kesselblech liegen
    /// erst nebeneinander und verschweißen im ersten Stich, Schiene und Rohr bekommen mit jedem Stich mehr Form; im Auslauf sind es zwei Stücke.
    /// </summary>
    public static List<ModelBox> MillPiece(RollProgram program, int pass, float through, int bars)
    {
        var list = new List<ModelBox>();
        var (before, after) = RollMotion.Piece(program, pass, through);
        if (before.To - before.From > 0.02f)
        {
            if (program == RollProgram.BoilerPlate && pass == 0)
                for (int k = 0; k < System.Math.Clamp(bars, 1, Rolling.IngotsPerBoilerPlate); k++) Section(list, RollProgram.Sheet, 0, before.From, before.To, k == 0 ? -1.75f : 1.75f);
            else Section(list, program, pass, before.From, before.To, 0);
        }
        if (after.To - after.From > 0.02f)
        {
            bool cut = pass >= RollMotion.Passes && program is RollProgram.Rail or RollProgram.Tube;
            if (cut)
            {
                float mid = (after.From + after.To) / 2;
                Section(list, program, RollMotion.Passes, after.From, mid - 0.25f, 0);
                Section(list, program, RollMotion.Passes, mid + 0.25f, after.To, 0);
            }
            else Section(list, program, System.Math.Min(pass + 1, RollMotion.Passes), after.From, after.To, 0);
        }
        return list;
    }

    private static void Section(List<ModelBox> list, RollProgram program, int stage, float z0, float z1, float x)
    {
        var s = RollMotion.Shape(program, stage);
        float f = (float)stage / RollMotion.Passes, w = s.Wide / 2, h = s.High, y = MillLine;
        void Box(float half, float y0, float y1) => list.Add(new ModelBox(x - half, y + y0, z0, x + half, y + y1, z1, 0));
        switch (program)
        {
            case RollProgram.Rail when stage > 0: // Fuß, Steg, Kopf
                Box(w, 0, h * float.Lerp(0.34f, 0.22f, f));
                Box(float.Lerp(w, 0.38f, f), h * 0.1f, h * 0.8f);
                Box(float.Lerp(w, 0.78f, f), h * float.Lerp(0.62f, 0.7f, f), h);
                break;
            case RollProgram.Tube when stage > 0: // rundet sich
                float cut = float.Lerp(0.9f, 0.45f, f), mid = float.Lerp(0.95f, 0.78f, f);
                Box(w, h * (1 - cut) / 2, h * (1 + cut) / 2);
                Box(w * mid, h * (1 - mid) / 2, h * (1 + mid) / 2);
                Box(w * cut, 0, h);
                break;
            case RollProgram.Rod when stage > 1: // rundet sich, bleibt aber voll
                Box(w, h * 0.2f, h * 0.8f);
                Box(w * 0.6f, 0, h);
                break;
            default:
                Box(w, 0, h);
                break;
        }
    }

    // ---------------- Formen für Block und Hand ----------------

    /// <summary>Wellenstummel an beiden Seiten; sie laufen mit dem Netz, auch wenn die Walzen gerade umkehren.</summary>
    private static IReadOnlyList<SpinPart>? RollingSpin(ushort id)
    {
        if (!Rolling.IsMill(id)) return null;
        if (Rolling.IsTop(id)) return [];
        int axle = BlockRegistry.TileAxle, end = BlockRegistry.TileRotorTimberEnd;
        return [new SpinPart([new ModelBox(-1.2f, -1.2f, 6.6f, 1.2f, 1.2f, 8, axle, end, TopTile: end), new ModelBox(-1.2f, -1.2f, -8, 1.2f, 1.2f, -6.6f, axle, end, TopTile: end)], PowerNet.HammerShaftDir(id))];
    }

    /// <summary>Form eines Blocks der Gruppe; null nimmt den Notbehelf.</summary>
    private static IReadOnlyList<ModelBox>? RollingBlock(ushort id)
    {
        if (!Rolling.IsMill(id)) return null;
        int dir = PowerNet.FacingDir(Facings.Of(id));
        return Rolling.IsTop(id) ? [.. MillHead().Select(b => Lay(Shifted(b, 0, -16, 0), dir))] : [.. MillFixed().Select(b => Lay(b, dir))];
    }

    private static ModelBox Shifted(ModelBox b, float x, float y, float z) => b with
    {
        X0 = b.X0 + x, X1 = b.X1 + x, Y0 = b.Y0 + y, Y1 = b.Y1 + y, Z0 = b.Z0 + z, Z1 = b.Z1 + z, Ox = b.Ox + x, Oy = b.Oy + y, Oz = b.Oz + z,
    };

    /// <summary>Form in der Hand, am Boden und im Fach, wenn sie anders ist als der Block.</summary>
    private static IReadOnlyList<ModelBox>? RollingItem(ushort id) => id switch
    {
        ItemIds.RailProfile => MfFit(RailProfileForm(), 13),
        ItemIds.BoilerPlate => MfFit(BoilerPlateForm(), 12),
        ItemIds.SteelTube => MfFit(SteelTubeForm(), 13),
        _ when Rolling.IsMill(id) => WholeMill(),
        _ => null,
    };

    /// <summary>Das ganze Walzwerk, leer und offen, die Einlegeseite zum Betrachter.</summary>
    private static IReadOnlyList<ModelBox> WholeMill()
    {
        int mark = Rolling.Tile(Rolling.TileBore); // die feinen Zeichen auf der Tafel sind im Kleinen nur Klötze
        var whole = new List<ModelBox>([.. MillFixed(), .. MillHead().Where(b => b.Tile != mark)]);
        foreach (var p in MillParts)
        {
            var (at, _, _) = MillPlace(p, new MillPose(0, MillOpen, 0, 0, 0));
            whole.AddRange(p.Boxes.Select(b => Shifted(b, at.X, at.Y, at.Z)));
        }
        return MfFit([.. whole.Select(b => Lay(b, 5))], 16);
    }

    /// <summary>Schienenprofil: ein kurzes Stück Breitfußschiene mit Fuß, Steg und Kopf, die Enden frisch gesägt, der Kopf blank.</summary>
    private static List<ModelBox> RailProfileForm()
    {
        int skin = Rolling.Tile(Rolling.TileRail), cut = Rolling.Tile(Rolling.TileCut);
        return
        [
            new(0, 0, 0, 15, 0.55f, 4.4f, skin, cut),
            new(0, 0.5f, 0.75f, 15, 0.95f, 3.65f, skin, cut),
            new(0, 0.9f, 1.75f, 15, 3.35f, 2.65f, skin, cut),
            new(0, 3.05f, 1.3f, 15, 3.4f, 3.1f, skin, cut),
            new(0, 3.35f, 1.05f, 15, 4.35f, 3.35f, skin, cut),
            new(0, 4.3f, 1.3f, 15, 4.6f, 3.1f, cut, cut, TopTile: cut), // Lauffläche
        ];
    }

    /// <summary>Kesselblech: eine dicke, schon etwas rund gebogene Tafel mit einer Reihe Nietlöcher an beiden Längskanten und Kreideanriss.</summary>
    private static List<ModelBox> BoilerPlateForm()
    {
        int skin = Rolling.Tile(Rolling.TilePlate), cut = Rolling.Tile(Rolling.TileCut), hole = Rolling.Tile(Rolling.TileBore);
        const float radius = 14, step = 11, thick = 1.15f, high = 10;
        float half = radius * MathF.Tan(step / 2 * MathF.PI / 180);
        var list = new List<ModelBox>();
        for (int k = -2; k <= 2; k++) // fünf Streifen auf einem Bogen, die Außenseite zum Betrachter
        {
            float turn = k * step;
            void Strip(float x0, float y0, float z0, float x1, float y1, float z1, int tile, int top = -1) =>
                list.Add(new ModelBox(x0, y0, z0, x1, y1, z1, tile, TopTile: top, RotY: turn, Oz: -radius, Du: k * 0.3f));
            Strip(-half, 0, -thick, half, high, 0, skin, cut);
            foreach (float y in (float[])[0.8f, high - 1.4f])
                foreach (float x in (float[])[-half / 2, half / 2]) Strip(x - 0.3f, y, -thick - 0.03f, x + 0.3f, y + 0.6f, 0.03f, hole);
        }
        return list;
    }

    /// <summary>Stahlrohr: lang, schlank und glatt, an beiden Enden offen; eine blanke Kante innen und außen.</summary>
    private static List<ModelBox> SteelTubeForm()
    {
        int skin = Rolling.Tile(Rolling.TileTube), cut = Rolling.Tile(Rolling.TileCut), bore = Rolling.Tile(Rolling.TileBore);
        const float outer = 1.75f, inner = 1.15f, end = 7.5f;
        var list = new List<ModelBox>();
        float half = outer * MfTan22;
        for (int k = 0; k < 8; k++) list.Add(new ModelBox(-end, inner, -half, end, outer, half, skin, cut, RotX: k * 45, Dv: k * 0.13f));
        MillRound(list, -end + 0.5f, end - 0.5f, inner + 0.05f, 4, bore, bore); // innen ist es nach einem kurzen Stück dunkel
        return list;
    }
}

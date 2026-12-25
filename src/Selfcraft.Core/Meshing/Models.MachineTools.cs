using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Wie sich ein Teil einer Werkzeugmaschine bewegt (<see cref="Models.ToolPlace"/>).</summary>
public enum ToolMove
{
    Spindle,   // dreht sich um die Längsachse: Spindel und Futter
    Carriage,  // fährt mit dem Werkzeug längs am Werkstück: Schlitten, Fräskopf
    Slide,     // fährt mit und stellt quer zu: der Meißel
    Crank,     // Handrad am Schlitten: dreht sich beim Fahren
    Cutter,    // fährt mit, senkt sich und dreht sich um die Hochachse: der Fräser
    Ram,       // Stößel der Presse
    Pulley,    // Riemenscheibe oben an der Presse, läuft mit der Welle
}

/// <summary>Ein beweglicher Teil: Quader um seinen Drehpunkt (lokaler Rahmen), wo der von vorn gesehen steht, und in welchem Block er steckt (für das Licht).</summary>
public sealed record ToolPart(ToolMove Move, (float U, float Y, float W) At, IReadOnlyList<ModelBox> Boxes, int Cell, bool Big);

/// <summary>
/// Stellung aller Teile. <paramref name="Shaft"/>: Drehung der Welle, <paramref name="Spin"/>: der Spindel (Bogenmaß), <paramref name="Along"/>: wo das
/// Werkzeug längs steht (Pixel von links), <paramref name="Tip"/>: seine Spitze (Drehbank: Abstand von der Achse; sonst Höhe).
/// </summary>
public readonly record struct ToolPose(float Shaft, float Spin, float Along, float Tip);

/// <summary>
/// Werkzeugmaschinen (<see cref="MachineTools"/>). Gebaut wird im Aufriss: Pixel von links (U), vom Boden (Y) und von vorn nach hinten (W) über die ganze
/// Maschine; <see cref="ToolLocal(ModelBox)"/> legt das in den lokalen Rahmen um die Mitte des ersten Teils (+Z nach hinten). Jede Maschine hat ihren eigenen
/// Umriss und ihre Farbe: die Drehbank lang und niedrig aus grünem Guss mit Riemen und Futter, die Presse ein hohes schwarzes Tor mit Schwungrad, die
/// Fräsmaschine eine blaugraue Säule mit fahrendem Kopf über dem Tisch, das Fertigungszentrum ein heller geschlossener Kasten mit Fenster und Schirm.
/// Festes steht im Chunk-Netz; Bewegtes, Werkstück und Ablage zeichnet das Spiel (MachineToolRenderer).
/// </summary>
public static partial class Models
{
    private static int Mt(int k) => MachineTools.Tile(k);

    private static ModelBox MtB(float u0, float y0, float w0, float u1, float y1, float w1, int tile, int end = -1, int top = -1) =>
        new(u0, y0, w0, u1, y1, w1, Mt(tile), end < 0 ? -1 : Mt(end), TopTile: top < 0 ? -1 : Mt(top));

    /// <summary>
    /// So viel kürzer ist an jeder Stirn die nächste der gekreuzten Leisten, aus denen Rundes besteht (Pixel): <see cref="Separate(IReadOnlyList{ModelBox})"/>
    /// schafft das bei dünnen Scheiben nicht mehr, und dann flimmern sie.
    /// </summary>
    private const float EndStep = 0.075f;

    /// <summary>So viele Leisten gehen bei dieser Dicke, ohne dass die letzte verschwindet.</summary>
    private static int MtBars(float thick, int n) => System.Math.Clamp((int)(thick * 0.6f / (2 * EndStep) + 1.001f), 2, n);

    /// <summary>Rund um die Längsachse (U): bis zu <paramref name="n"/> gekreuzte Leisten (ein Vieleck mit doppelt so vielen Seiten).</summary>
    private static void MtRound(List<ModelBox> l, float u0, float u1, float r, int n, int skin, int end, float y = 0, float w = 0)
    {
        n = MtBars(u1 - u0, n);
        float half = r * MathF.Tan(MathF.PI / (2 * n));
        for (int k = 0; k < n; k++)
            l.Add(new ModelBox(u0 + k * EndStep, y - r, w - half, u1 - k * EndStep, y + r, w + half, end, TopTile: skin, RotX: k * 180f / n, Oy: y, Oz: w, Dv: k * 0.21f));
    }

    /// <summary>Rund um die Hochachse.</summary>
    private static void MtDisc(List<ModelBox> l, float y0, float y1, float r, int n, int rim, int top, float u = 0, float w = 0)
    {
        n = MtBars(y1 - y0, n);
        float half = r * MathF.Tan(MathF.PI / (2 * n));
        for (int k = 0; k < n; k++) l.Add(new ModelBox(u - r, y0 + k * EndStep, w - half, u + r, y1 - k * EndStep, w + half, rim, TopTile: top, RotY: k * 180f / n, Ox: u, Oz: w));
    }

    // ---------------- Drehbank ----------------

    /// <summary>Drehachse (Höhe, Tiefe), wo das Werkstück anfängt und aufhört und welchen Weg der Meißel fährt (Pixel im Aufriss).</summary>
    private const float LatheY = 11.8f, LatheW = 8.4f, LatheFrom = 12.4f, LatheTo = 20.9f;

    /// <summary>Zähne am Wellenstummel und an der Spindel: So viel schneller dreht die Spindel.</summary>
    private const int LatheBigTeeth = 18, LatheSmallTeeth = 8;
    public const float LatheGearing = (float)LatheBigTeeth / LatheSmallTeeth;

    /// <summary>So steht die Spindel, wenn die Welle in Ruhe ist (Bogenmaß): Dann greifen ihre Zähne in die Lücken des großen Rads.</summary>
    public const float LatheMesh = 42 * MathF.PI / 180;

    private static List<ModelBox> LatheFixed()
    {
        const int c = MachineTools.TileCast, e = MachineTools.TileCastEdge, s = MachineTools.TileSteel, br = MachineTools.TileBrass, way = MachineTools.TileWay, belt = MachineTools.TileBelt;
        var l = new List<ModelBox>
        {
            // zwei gegossene Füße; am linken hängt die Programmtafel
            MtB(0.8f, 0, 2.6f, 9.4f, 1, 13.9f, c, top: e), MtB(1.6f, 1, 3.2f, 8.9f, 6.6f, 13.3f, c),
            MtB(1.8f, 1.5f, 2.9f, 8.4f, 6.1f, 3.3f, br), MtB(2.2f, 1.9f, 2.78f, 8, 5.7f, 3, MachineTools.TileBoard),
            MtB(22.6f, 0, 3, 30.4f, 1, 13.5f, c, top: e), MtB(23.2f, 1, 3.6f, 29.8f, 6.6f, 12.9f, c),
            MtB(24.2f, 1.6f, 3.35f, 28.8f, 5, 3.7f, e), MtB(27.8f, 3, 3.05f, 28.3f, 3.6f, 3.4f, br),
            // Spänewanne zwischen den Füßen
            MtB(8.8f, 2.4f, 1.9f, 23.3f, 2.8f, 14.1f, e), MtB(8.8f, 2.8f, 1.5f, 23.3f, 4.2f, 1.9f, e), MtB(8.8f, 2.8f, 14.1f, 23.3f, 4.2f, 14.5f, e),
            // Bett mit zwei geschliffenen Bahnen
            MtB(9.1f, 6.6f, 4.6f, 31.2f, 8.3f, 12.2f, c, top: MachineTools.TileOil), MtB(9.1f, 8.3f, 4.6f, 31.2f, 8.9f, 6.2f, way), MtB(9.1f, 8.3f, 10.6f, 31.2f, 8.9f, 12.2f, way),
            // Leitspindel davor, in zwei Böcken
            MtB(9.1f, 7.2f, 3.6f, 30.6f, 7.7f, 4.1f, s) with { RotX = 45, Oy = 7.45f, Oz = 3.85f }, MtB(9.1f, 6.7f, 3.3f, 10, 8.2f, 4.6f, c), MtB(30, 6.7f, 3.3f, 30.9f, 8.2f, 4.6f, c),
            // Spindelstock: Sockel, zwei Lagerböcke mit Deckeln, dazwischen läuft die Stufenscheibe
            MtB(1.6f, 6.6f, 3.6f, 9.1f, 7.9f, 13, c, top: e),
            MtB(1.6f, 7.9f, 5, 3, 14.4f, 11.8f, c), MtB(1.5f, 14.4f, 6, 3.1f, 15.1f, 10.8f, e), MtB(6.9f, 7.9f, 4.8f, 8.7f, 14.4f, 12, c), MtB(6.8f, 14.4f, 5.8f, 8.8f, 15.1f, 11, e),
            MtB(1.95f, 15.1f, 7.9f, 2.65f, 15.8f, 8.9f, br), MtB(7.4f, 15.1f, 7.9f, 8.1f, 15.8f, 8.9f, br),
            MtB(3.45f, 7.8f, 4.58f, 4.25f, LatheY, 4.84f, belt), MtB(3.45f, 7.8f, 11.96f, 4.25f, LatheY, 12.22f, belt), // der Riemen läuft in den Sockel
            // Schalthebel vorn am Sockel
            MtB(3.6f, 6.9f, 3.1f, 4.1f, 9.4f, 3.5f, s) with { RotZ = 14, Ox = 3.85f, Oy = 7 }, MtB(3.35f, 9.2f, 2.95f, 4.35f, 10.1f, 3.7f, MachineTools.TileGrip) with { RotZ = 14, Ox = 3.85f, Oy = 7 },
            // Reitstock: hält das andere Ende mit der Spitze
            MtB(24.2f, 8.9f, 4.9f, 28.4f, 9.9f, 11.9f, c, top: e), MtB(24.6f, 9.9f, 6, 27.9f, 13.4f, 10.8f, c), MtB(25, 13.4f, 6.7f, 27.5f, 14, 10.1f, e),
            MtB(25.9f, 14, 8.1f, 26.4f, 15.2f, 8.7f, s), MtB(25.7f, 15, 7.9f, 26.6f, 15.8f, 8.9f, MachineTools.TileGrip),
            // Ablage für Fertiges am rechten Fuß
            MtB(23.7f, 5.4f, 0.4f, 30.3f, 5.7f, 3.65f, e), MtB(23.7f, 5.7f, 0.3f, 30.3f, 6.4f, 0.6f, e), MtB(23.7f, 5.7f, 0.6f, 24, 6.4f, 3.3f, e), MtB(30, 5.7f, 0.6f, 30.3f, 6.4f, 3.3f, e),
        };
        MtRound(l, 22.1f, 24.7f, 0.75f, 2, Mt(s), Mt(MachineTools.TileSteelEnd), LatheY, LatheW); // Pinole und Spitze
        MtRound(l, 20.9f, 22.2f, 0.36f, 2, Mt(s), Mt(s), LatheY, LatheW);
        MtRound(l, 27.8f, 28.7f, 0.6f, 2, Mt(s), Mt(s), LatheY, LatheW);
        MtRound(l, 28.7f, 29.3f, 2, 4, Mt(s), Mt(e), LatheY, LatheW); // Handrad des Reitstocks
        l.Add(MtB(29.2f, LatheY + 1, LatheW - 0.3f, 30.4f, LatheY + 1.6f, LatheW + 0.3f, MachineTools.TileGrip));
        return l;
    }

    private static List<ToolPart> LatheParts()
    {
        int c = Mt(MachineTools.TileCast), e = Mt(MachineTools.TileCastEdge), s = Mt(MachineTools.TileSteel), end = Mt(MachineTools.TileSteelEnd), gear = Mt(MachineTools.TileGear), belt = Mt(MachineTools.TileBelt);
        var parts = new List<ToolPart>();
        var spindle = new List<ModelBox>();
        MtRound(spindle, 0.35f, 9.2f, 0.7f, 2, s, end);
        MtRound(spindle, 0.6f, 1.35f, 0.95f, 4, gear, gear);
        for (int k = 0; k < LatheSmallTeeth; k++) spindle.Add(new ModelBox(0.55f, 0.8f, -0.24f, 1.4f, 1.42f, 0.24f, gear, RotX: k * 360f / LatheSmallTeeth));
        MtRound(spindle, 3.05f, 4.65f, 3.35f, 4, e, c); // Stufenscheibe, auf der größten Stufe liegt der Riemen
        MtRound(spindle, 3.35f, 4.35f, 3.6f, 4, belt, belt);
        MtRound(spindle, 4.4f, 5.7f, 2.75f, 4, e, c);
        MtRound(spindle, 5.4f, 6.85f, 2.1f, 4, e, c);
        MtRound(spindle, 8.7f, 9.3f, 1.7f, 4, e, e);
        MtRound(spindle, 9.3f, 11, 2.95f, 6, Mt(MachineTools.TilePressEdge), e); // Futter mit drei Backen, dunkler als das Werkstück
        for (int k = 0; k < 3; k++)
        {
            spindle.Add(new ModelBox(10.9f, 1.15f, -0.65f, 12.3f, 2.8f, 0.65f, end, RotX: k * 120));
            spindle.Add(new ModelBox(9.7f, 2.6f, -0.35f, 10.5f, 3.15f, 0.35f, gear, RotX: k * 120 + 60)); // Schlüsselloch
        }
        parts.Add(Tool(ToolMove.Spindle, (0, LatheY, LatheW), 0, true, spindle));

        // Bettschlitten: die Drehstelle liegt links von seiner Mitte, so kommt er am Futter und am Reitstock vorbei
        parts.Add(Tool(ToolMove.Carriage, (0, 0, 0), 1, true,
        [
            MtB(-0.5f, 8.95f, 3, 3.7f, 9.35f, 12.7f, MachineTools.TileCast, top: MachineTools.TileCastEdge), MtB(-0.5f, 5.4f, 2.9f, 3.7f, 8.95f, 4.5f, MachineTools.TileCast),
            MtB(2.6f, 6.2f, 2.65f, 3.2f, 8.4f, 2.95f, MachineTools.TileBrass),
        ]));
        parts.Add(Tool(ToolMove.Slide, (0, LatheY, LatheW), 1, true,
        [
            MtB(-0.28f, -0.25f, -1.7f, 0.28f, 0.2f, 0, MachineTools.TileSteel, MachineTools.TileSteelEnd), // Meißel
            MtB(-0.8f, -1.6f, -3.6f, 1.1f, 0.6f, -1.6f, MachineTools.TilePressEdge, top: MachineTools.TileCastEdge), MtB(-0.15f, 0.6f, -2.9f, 0.5f, 1.2f, -2.2f, MachineTools.TileGear),
            MtB(-0.4f, -2.4f, -4.5f, 2.6f, -1.6f, -0.9f, MachineTools.TileCastEdge, top: MachineTools.TileWay), MtB(0.9f, -2.2f, -4.75f, 1.3f, -1.8f, -4.4f, MachineTools.TileSteel),
            MtB(0.2f, -2.35f, -5, 2, -1.65f, -4.65f, MachineTools.TileGrip),
        ]));
        var wheel = new List<ModelBox>();
        for (int k = 0; k < 4; k++) wheel.Add(new ModelBox(-1.35f, -0.56f, -0.55f + k * 0.07f, 1.35f, 0.56f, 0, s, TopTile: s, RotZ: k * 45, Hide: 8));
        wheel.Add(new ModelBox(0.6f, -0.3f, -1.3f, 1.2f, 0.3f, -0.4f, Mt(MachineTools.TileGrip)));
        parts.Add(Tool(ToolMove.Crank, (1.1f, 7.1f, 2.9f), 1, false, wheel));
        return parts;
    }

    // ---------------- Hülsenpresse ----------------

    /// <summary>Oberkante der Matrize, tiefster und höchster Stand des Stempels, die Achse der Presse (von vorn nach hinten) und die Höhe der oberen Scheibe.</summary>
    private const float PressDie = 14, PressLow = 14.4f, PressHigh = 19.8f, PressW = 7.4f, PressPulleyY = 27.6f;

    private static List<ModelBox> PressFixed()
    {
        const int c = MachineTools.TilePress, e = MachineTools.TilePressEdge, s = MachineTools.TileSteel, br = MachineTools.TileBrass, way = MachineTools.TileWay, belt = MachineTools.TileBelt;
        var l = new List<ModelBox>
        {
            MtB(0.6f, 0, 0.8f, 15.4f, 1.2f, 15.2f, c, top: MachineTools.TileTread),
            // zwei schwere Ständer, vorn mit einer Rippe
            MtB(2.6f, 1.2f, 4.2f, 5, 25.4f, 13.4f, c), MtB(11, 1.2f, 4.2f, 13.4f, 25.4f, 13.4f, c), MtB(2.9f, 1.2f, 3.2f, 4.7f, 10.4f, 4.2f, c), MtB(11.3f, 1.2f, 3.2f, 13.1f, 10.4f, 4.2f, c),
            // Tisch mit Aufspannplatte
            MtB(5, 6.9f, 3.6f, 11, 9.8f, 12.4f, c), MtB(4.8f, 9.8f, 2.4f, 11.2f, 12, 13, c, top: e), MtB(4.3f, 12, 2.1f, 11.7f, 12.9f, 12.7f, s, top: way),
            // Kopfstück mit Programmtafel
            MtB(1.9f, 25.4f, 3.6f, 13.8f, 30.4f, 14, c), MtB(2.5f, 30.4f, 4.5f, 13.2f, 31.2f, 13.1f, e), MtB(3.2f, 26, 3.2f, 12.8f, 30.1f, 3.6f, br), MtB(3.7f, 26.4f, 3.08f, 12.3f, 29.7f, 3.3f, MachineTools.TileBoard),
            MtB(4, 31.2f, 7.8f, 4.8f, 31.9f, 8.6f, br), MtB(11.2f, 31.2f, 7.8f, 12, 31.9f, 8.6f, br),
            // Führungen des Stößels
            MtB(5, 15.8f, 5.2f, 5.6f, 25.4f, 10.2f, way), MtB(10.4f, 15.8f, 5.2f, 11, 25.4f, 10.2f, way),
            // Riemen rechts, vom Wellenstummel hinauf zum Kopfstück
            MtB(14.3f, 8, 5.55f, 15.1f, PressPulleyY, 5.75f, belt), MtB(14.3f, 8, 10.25f, 15.1f, PressPulleyY, 10.45f, belt),
            // Einrückhebel, Öluhr
            MtB(11.8f, 14.2f, 3.3f, 12.8f, 15.4f, 4.3f, br), MtB(12, 15, 3.4f, 12.6f, 19, 3.9f, s) with { RotX = -10, Oy = 14.8f, Oz = 3.8f }, MtB(11.8f, 18.7f, 3.1f, 12.8f, 20, 4.1f, MachineTools.TileGrip) with { RotX = -10, Oy = 14.8f, Oz = 3.8f },
            MtB(3, 18.6f, 3.9f, 4.6f, 20.2f, 4.3f, MachineTools.TileDial),
            // Auffangkasten zwischen den Ständern
            MtB(5.2f, 1.2f, 1.3f, 10.8f, 1.6f, 6.6f, e), MtB(5.2f, 1.6f, 1.2f, 10.8f, 3.2f, 1.6f, e), MtB(5.2f, 1.6f, 1.6f, 5.6f, 3.2f, 6.6f, e), MtB(10.4f, 1.6f, 1.6f, 10.8f, 3.2f, 6.6f, e),
        };
        MtDisc(l, 12.9f, PressDie, 2.8f, 4, Mt(s), Mt(MachineTools.TileSteelEnd), 8, PressW); // Matrize
        l.Add(MtB(6.7f, 13.3f, PressW - 1.3f, 9.3f, PressDie + 0.12f, PressW + 1.3f, MachineTools.TileOil));
        foreach (float u in (float[])[5, 10.2f])
            foreach (float w in (float[])[3, 11.2f]) l.Add(MtB(u, 12.9f, w, u + 0.8f, 13.4f, w + 0.8f, MachineTools.TileGear)); // Spannschrauben
        return l;
    }

    private static List<ToolPart> PressParts()
    {
        int e = Mt(MachineTools.TilePressEdge), s = Mt(MachineTools.TileSteel), end = Mt(MachineTools.TileSteelEnd), belt = Mt(MachineTools.TileBelt);
        var ram = new List<ModelBox>
        {
            MtB(-2.35f, 4.2f, -2.5f, 2.35f, 9, 3.1f, MachineTools.TilePressEdge, top: MachineTools.TilePress), MtB(-1.6f, 5, -2.7f, 1.6f, 8.2f, -2.5f, MachineTools.TileBrass),
            MtB(-0.8f, 9, -0.6f, 0.8f, 11.3f, 1.4f, MachineTools.TileSteel),
        };
        MtDisc(ram, 0, 3.2f, 1, 4, s, end);
        MtDisc(ram, 3.2f, 4.2f, 1.9f, 4, s, s);
        var pulley = new List<ModelBox>();
        MtRound(pulley, 13.9f, 15.5f, 2.2f, 4, e, e);
        MtRound(pulley, 14.2f, 15.2f, 2.45f, 4, belt, e);
        MtRound(pulley, 13.7f, 15.8f, 0.7f, 2, s, end);
        return [Tool(ToolMove.Ram, (8, 0, PressW), 1, true, ram), Tool(ToolMove.Pulley, (0, PressPulleyY, 8), 1, true, pulley)];
    }

    // ---------------- Fräsmaschine ----------------

    /// <summary>Weg des Fräsers, seine Tiefe im Gehäuse, Unter- und Oberkante des Rohlings.</summary>
    private const float MillFrom = 4, MillTo = 12, MillW = 5.2f, MillFloor = 10.8f, MillHigh = 3.6f, MillPark = 17;

    private static List<ModelBox> MillingFixed(bool on)
    {
        const int c = MachineTools.TileLacquer, e = MachineTools.TileLacquerEdge, s = MachineTools.TileSteel, way = MachineTools.TileWay, dark = MachineTools.TileOil, hose = MachineTools.TileHose;
        var l = new List<ModelBox>
        {
            // Fuß als Wanne für Späne und Kühlwasser
            MtB(0.8f, 0, 0.8f, 15.2f, 2, 15.2f, c, top: dark), MtB(0.8f, 2, 0.8f, 15.2f, 2.9f, 1.3f, e), MtB(0.8f, 2, 1.3f, 1.3f, 2.9f, 9.4f, e), MtB(14.7f, 2, 1.3f, 15.2f, 2.9f, 9.4f, e),
            // Säule mit Tür und Lüftungsschlitzen
            MtB(3, 2, 9.4f, 13, 27.4f, 15.2f, c), MtB(3.4f, 27.4f, 9.8f, 12.6f, 28.2f, 14.8f, e), MtB(2.75f, 4, 10.3f, 3, 15, 14.3f, e), MtB(13, 4, 10.3f, 13.25f, 15, 14.3f, e),
            // Konsole und Tisch mit Nuten
            MtB(5, 2, 4.4f, 11, 8.4f, 9.4f, c), MtB(0.9f, 8.4f, 1.6f, 15.1f, 10.2f, 9.1f, s, top: way), MtB(0.9f, 9, 1.4f, 15.1f, 9.5f, 1.65f, dark), MtB(0.7f, 8.7f, 4.6f, 0.95f, 9.9f, 5.8f, MachineTools.TileGear),
            // Schraubstock
            MtB(2.4f, 10.2f, 2.9f, 13.6f, MillFloor, 7.5f, e), MtB(2.4f, MillFloor, 2.6f, 4, 13, 7.8f, s, top: way), MtB(12, MillFloor, 2.6f, 13.6f, 13, 7.8f, s, top: way), MtB(13.6f, 11.5f, 4.8f, 15.3f, 12.1f, 5.5f, s),
            // Querbalken mit Führungen, daran fährt der Kopf
            MtB(0.8f, 20.4f, 8.2f, 15.2f, 24, 9.4f, c), MtB(0.8f, 20.8f, 8, 15.2f, 21.5f, 8.2f, way), MtB(0.8f, 22.9f, 8, 15.2f, 23.6f, 8.2f, way),
            // Bedienpult vorn rechts
            MtB(11.8f, 2, 1.5f, 14.4f, 5.6f, 3.4f, c), MtB(11.2f, 5.4f, 1, 15, 6.4f, 3.9f, e, top: MachineTools.TilePanel) with { RotX = -24, Oy = 5.8f, Oz = 2.6f },
            MtB(13.7f, 6.3f, 1.5f, 14.5f, 6.9f, 2.3f, MachineTools.TileGrip) with { RotX = -24, Oy = 5.8f, Oz = 2.6f },
            // Meldelampe auf der Säule
            MtB(10.6f, 28.2f, 11.4f, 12, 28.6f, 12.8f, dark), MtB(10.8f, 28.6f, 11.6f, 11.8f, 30, 12.6f, on ? MachineTools.TileLampOn : MachineTools.TileLampOff), MtB(10.7f, 30, 11.5f, 11.9f, 30.3f, 12.7f, dark),
            // Kabel an der Säule
            MtB(4.4f, 24.6f, 9, 5, 28.6f, 9.6f, hose), MtB(4.4f, 28.2f, 9, 5, 28.8f, 12, hose),
            // Kasten für Fertiges auf dem Fuß
            MtB(1.7f, 2, 1.7f, 7.1f, 2.4f, 4.2f, e), MtB(1.7f, 2.4f, 1.5f, 7.1f, 3.8f, 1.8f, e), MtB(1.7f, 2.4f, 1.8f, 2, 3.8f, 4.2f, e), MtB(6.8f, 2.4f, 1.8f, 7.1f, 3.8f, 4.2f, e),
        };
        for (int k = 0; k < 5; k++) l.Add(MtB(4.6f, 16.4f + k * 0.8f, 15.1f, 11.4f, 16.8f + k * 0.8f, 15.3f, dark)); // Schlitze hinten
        return l;
    }

    private static List<ToolPart> MillingParts()
    {
        int s = Mt(MachineTools.TileSteel), end = Mt(MachineTools.TileSteelEnd), dark = Mt(MachineTools.TileOil), e = Mt(MachineTools.TileLacquerEdge);
        var head = new List<ModelBox>
        {
            MtB(-2.6f, 18.8f, 2.4f, 2.6f, 25.4f, 8, MachineTools.TileLacquer, top: MachineTools.TileLacquerEdge), MtB(-1.9f, 20.2f, 2.15f, 1.9f, 24.6f, 2.4f, MachineTools.TileLacquerEdge),
            MtB(0.3f, 22.4f, 2, 1.6f, 23.7f, 2.2f, MachineTools.TileDial), MtB(-1.5f, 22.6f, 1.6f, -0.5f, 23.6f, 2.2f, MachineTools.TileGrip), MtB(-1.5f, 20.7f, 2, 1.5f, 21.4f, 2.2f, MachineTools.TileSteel),
            // Kühlwasserrohr mit Messingdüse
            MtB(1.9f, 15.8f, 3.4f, 2.4f, 18.9f, 3.9f, MachineTools.TileHose), MtB(1.4f, 15.2f, 3.5f, 2.2f, 16, 4.1f, MachineTools.TileBrass) with { RotZ = -35, Ox = 2.1f, Oy = 15.9f },
        };
        MtDisc(head, 25.4f, 29.4f, 2.1f, 4, dark, dark, 0, MillW); // Motor mit Rippen und Haube
        for (int k = 0; k < 4; k++) head.Add(new ModelBox(-2.05f, 25.9f + k * 0.85f, MillW - 2.05f, 2.05f, 26.3f + k * 0.85f, MillW + 2.05f, e));
        MtDisc(head, 29.4f, 30.1f, 1.6f, 4, e, e, 0, MillW);
        MtDisc(head, 18, 18.8f, 1.9f, 4, s, s, 0, MillW);
        return [Tool(ToolMove.Carriage, (0, 0, 0), 1, true, head), Tool(ToolMove.Cutter, (0, 0, MillW), 0, true, CutterForm(s, end, 8))];
    }

    /// <summary>Fräser und Pinole um die Hochachse, die Spitze bei 0: zwei schräge Schneiden, damit man sieht, dass er sich dreht.</summary>
    private static List<ModelBox> CutterForm(int skin, int end, float high)
    {
        int dark = Mt(MachineTools.TileOil);
        var l = new List<ModelBox>();
        MtDisc(l, 0, 2.6f, 0.62f, 2, dark, end);
        for (int k = 0; k < 4; k++)
            for (int i = 0; i < 3; i++) l.Add(new ModelBox(0.35f, i * 0.85f, -0.22f, 0.98f, i * 0.85f + 0.9f, 0.22f, skin, TopTile: end, RotY: k * 90 + i * 24));
        MtDisc(l, 2.6f, 3.4f, 1.3f, 4, skin, end);
        MtDisc(l, 3.4f, high, 0.95f, 4, skin, skin);
        return l;
    }

    // ---------------- Fertigungszentrum ----------------

    /// <summary>Weg des Kopfs hinter dem Fenster, Achse des Werkstücks und die Ruhelage des Fräsers.</summary>
    private const float CenterFrom = 7.7f, CenterTo = 15.3f, CenterY = 14, CenterW = 8, CenterPark = 17.6f;

    private static List<ModelBox> CenterFixed(bool on)
    {
        const int c = MachineTools.TileCase, f = MachineTools.TileFrame, i = MachineTools.TileInside, s = MachineTools.TileSteel, grip = MachineTools.TileGrip;
        int lamp = on ? MachineTools.TileLampOn : MachineTools.TileLampOff;
        const float u0 = 2.6f, u1 = 20.4f, y0 = 9.4f, y1 = 27.6f; // der Arbeitsraum
        var l = new List<ModelBox>
        {
            MtB(1, 0, 2, 31, 1.6f, 15, f),
            // Unterbau mit zwei offenen Fächern: links die Spänelade, rechts die Ausgabe
            MtB(0.6f, 1.6f, 7, 31.4f, 6.4f, 15.4f, c), MtB(0.6f, 6.4f, 1.4f, 31.4f, y0, 15.4f, c), MtB(0.6f, 1.6f, 1.4f, 2, 6.4f, 7, c), MtB(11.6f, 1.6f, 1.4f, 21.4f, 6.4f, 7, c), MtB(30.4f, 1.6f, 1.4f, 31.4f, 6.4f, 7, c),
            MtB(2, 1.6f, 6.9f, 11.6f, 6.4f, 7, i), MtB(21.4f, 1.6f, 6.9f, 30.4f, 6.4f, 7, i), MtB(2, 1.6f, 1.6f, 11.6f, 1.9f, 6.9f, i), MtB(21.4f, 1.6f, 1.6f, 30.4f, 1.9f, 6.9f, i),
            MtB(2.3f, 1.9f, 1, 11.3f, 3.6f, 1.4f, f), MtB(5.2f, 2.5f, 0.6f, 8.4f, 3, 1, s), MtB(21.7f, 1.9f, 1, 30.1f, 2.7f, 1.4f, f),
            MtB(12.4f, 2.4f, 1.2f, 20.6f, 5.6f, 1.4f, f), MtB(19.2f, 3.6f, 1, 19.8f, 4.4f, 1.3f, s), // Wartungsklappe
            MtB(0.6f, 7.2f, 1.25f, 31.4f, 8.3f, 1.4f, MachineTools.TileStripe),
            // Gehäuse um den Arbeitsraum, rechts der Schaltschrank
            MtB(0.6f, y0, 1.4f, u0, y1, 15.4f, c), MtB(u1, y0, 1.4f, 31.4f, y1, 15.4f, c), MtB(u0, y0, 14.2f, u1, y1, 15.4f, c), MtB(0.6f, y1, 1.4f, 31.4f, 30.4f, 15.4f, c), MtB(1.4f, 30.4f, 2.2f, 30.6f, 31, 14.6f, f),
            MtB(u0, y0, 13.9f, u1, y1, 14.2f, i), MtB(u0, y0, 1.8f, u0 + 0.3f, y1, 13.9f, i), MtB(u1 - 0.3f, y0, 1.8f, u1, y1, 13.9f, i), MtB(u0 + 0.3f, y0, 1.8f, u1 - 0.3f, y0 + 0.4f, 13.9f, i),
            MtB(u0 + 0.3f, y1 - 0.4f, 1.8f, u1 - 0.3f, y1, 13.9f, i), MtB(5, 26.6f, 2.6f, 18, 27.25f, 3.8f, lamp),
            // Fenster: zwei Türen in dunklem Rahmen, Griffe in der Mitte; dünnes Glas ohne Spiegelung und nur die äußere Seite, denn man soll hineinsehen
            MtB(2.2f, 9, 1, 3.2f, 28, 1.7f, f), MtB(19.8f, 9, 1, 20.8f, 28, 1.7f, f), MtB(3.2f, 9, 1, 19.8f, 10, 1.7f, f), MtB(3.2f, 27, 1, 19.8f, 28, 1.7f, f), MtB(11.1f, 10, 0.95f, 11.9f, 27, 1.6f, f),
            MtB(12.2f, 15.6f, 0.55f, 12.7f, 21.4f, 0.95f, s), MtB(10.3f, 15.6f, 0.55f, 10.8f, 21.4f, 0.95f, s),
            new(3.2f, 10, 1.25f, 11.1f, 27, 1.4f, GT(Glazing.TileClear), Hide: 0b111011), new(11.9f, 10, 1.25f, 19.8f, 27, 1.4f, GT(Glazing.TileClear), Hide: 0b111011),
            // drinnen: Tisch, Spannböcke, dahinter der Balken für den Kopf
            MtB(4.6f, y0 + 0.4f, 4.6f, 18.4f, 11.6f, 11.4f, MachineTools.TileCastEdge), MtB(5, 11.6f, 6, 6.3f, 16.4f, 10, f), MtB(16.4f, 11.6f, 6.3f, 17.8f, 15.8f, 9.7f, f), MtB(u0 + 0.3f, 21.8f, 12.2f, u1 - 0.3f, 24.6f, 13.9f, MachineTools.TileCastEdge),
            // Schaltschrank: Schirm, Tastenfeld, Not-Aus, Drehknopf, Schlitze
            MtB(21.8f, 18, 1, 30.4f, 26.8f, 1.5f, f), MtB(22.5f, 18.7f, 0.85f, 29.7f, 26.1f, 1.05f, on ? MachineTools.TileScreenOn : MachineTools.TileScreenOff),
            MtB(22.2f, 13, 0.75f, 30, 16.6f, 1.6f, f), MtB(22.6f, 13.4f, 0.6f, 29.6f, 16.2f, 0.8f, MachineTools.TilePanel), MtB(28.2f, 10.6f, 0.6f, 29.6f, 12, 1.4f, grip), MtB(22.6f, 10.5f, 0.9f, 24.1f, 12, 1.4f, MachineTools.TileDial),
            // Meldeleuchte oben am Rand
            MtB(24.4f, 28.4f, 1.15f, 27.8f, 29.4f, 1.4f, lamp),
        };
        for (int k = 0; k < 4; k++) l.Add(MtB(31.35f, 12 + k * 1.1f, 4, 31.5f, 12.5f + k * 1.1f, 12.6f, f)); // Lüftung an der Seite
        // hinten: Tür des Schaltschranks mit Riegel, Lüftung, unten die Kabel
        l.AddRange([MtB(21.4f, 10.8f, 15.4f, 30.4f, 27.2f, 15.55f, f), MtB(21.8f, 11.2f, 15.4f, 30, 26.8f, 15.75f, c), MtB(22.4f, 18, 15.7f, 23, 20.4f, 15.95f, grip)]);
        for (int k = 0; k < 6; k++) l.Add(MtB(4, 19 + k * 1.2f, 15.4f, 17, 19.6f + k * 1.2f, 15.55f, f));
        l.AddRange([MtB(24, 3, 15.4f, 28, 5.4f, 15.8f, s), MtB(24.6f, 1.6f, 15.45f, 25.5f, 3.4f, 15.95f, MachineTools.TileHose), MtB(26.5f, 1.6f, 15.45f, 27.4f, 3.4f, 15.95f, MachineTools.TileHose)]);
        MtRound(l, 15.3f, 16.4f, 0.55f, 2, Mt(s), Mt(s), CenterY, CenterW); // Gegenspitze
        return l;
    }

    private static List<ToolPart> CenterParts()
    {
        int s = Mt(MachineTools.TileSteel), end = Mt(MachineTools.TileSteelEnd);
        var head = new List<ModelBox>
        {
            MtB(-2.2f, 19.8f, 5, 2.2f, 26, 12.2f, MachineTools.TileCase, top: MachineTools.TileFrame), MtB(-1.6f, 20.8f, 4.8f, 1.6f, 25, 5, MachineTools.TileFrame), MtB(-1.2f, 21.2f, 4.7f, 1.2f, 21.8f, 4.85f, MachineTools.TileStripe),
            MtB(-2, 17.6f, 6, -1.6f, 19.9f, 6.4f, MachineTools.TileHose),
        };
        MtDisc(head, 18.8f, 19.8f, 1.7f, 4, s, s, 0, CenterW);
        var chuck = new List<ModelBox>();
        MtRound(chuck, 6.2f, 7, 1.95f, 4, s, end);
        for (int k = 0; k < 3; k++) chuck.Add(new ModelBox(6.9f, 0.7f, -0.45f, 7.7f, 1.8f, 0.45f, end, RotX: k * 120));
        return [Tool(ToolMove.Carriage, (0, 0, 0), 2, true, head), Tool(ToolMove.Cutter, (0, 0, CenterW), 2, true, CutterForm(s, end, 8)), Tool(ToolMove.Spindle, (0, CenterY, CenterW), 0, true, chuck)];
    }

    // ---------------- Rahmen und Aufteilung ----------------

    private static ToolPart Tool(ToolMove move, (float, float, float) at, int cell, bool big, List<ModelBox> boxes) => new(move, at, Separate([.. boxes.Select(ToolTurned)]), cell, big);

    /// <summary>Aus dem Aufriss in den lokalen Rahmen, um einen Drehpunkt herum: von links nach rechts wird gegen X (man schaut nach hinten, +Z).</summary>
    private static ModelBox ToolTurned(ModelBox b) => b with { X0 = -b.X1, X1 = -b.X0, Ox = -b.Ox, RotY = -b.RotY, RotZ = -b.RotZ, Hide = b.Hide & 15 | (b.Hide >> 1 & 16) | (b.Hide << 1 & 32) };

    /// <summary>Ein Quader aus dem Aufriss im lokalen Rahmen um die Mitte des ersten Teils.</summary>
    private static ModelBox ToolLocal(ModelBox b) => Shifted(ToolTurned(b), 8, -8, -8);

    /// <summary>Ein Punkt aus dem Aufriss, ebenso (Pixel).</summary>
    public static (float X, float Y, float Z) ToolLocal(float u, float y, float w) => (8 - u, y - 8, w - 8);

    private static List<ModelBox> ToolFixed(MachineTool tool, bool on) => tool switch
    {
        MachineTool.Lathe => LatheFixed(),
        MachineTool.CasePress => PressFixed(),
        MachineTool.MillingMachine => MillingFixed(on),
        _ => CenterFixed(on),
    };

    /// <summary>
    /// Das Gerüst auf die Blöcke der Maschine verteilt, jeder Teil um seine eigene Mitte. Gerade Quader werden an der Blockgrenze geschnitten (dort ohne
    /// Schnittfläche), schräge gehören dem Block, in dem ihre Mitte liegt.
    /// </summary>
    private static List<ModelBox>[] ToolCells(MachineTool tool, bool on)
    {
        int wide = MachineTools.Wide(tool), high = MachineTools.High(tool);
        var cells = new List<ModelBox>[wide * high];
        for (int k = 0; k < cells.Length; k++) cells[k] = [];
        foreach (var b in ToolFixed(tool, on))
        {
            if (b.RotX != 0 || b.RotY != 0 || b.RotZ != 0)
            {
                int cu = System.Math.Clamp((int)((b.X0 + b.X1) / 32), 0, wide - 1), cy = System.Math.Clamp((int)((b.Y0 + b.Y1) / 32), 0, high - 1);
                cells[cy * wide + cu].Add(ToolLocal(Shifted(b, -16 * cu, -16 * cy, 0)));
                continue;
            }
            for (int cy = 0; cy < high; cy++)
                for (int cu = 0; cu < wide; cu++)
                {
                    float u0 = MathF.Max(b.X0, cu * 16), u1 = MathF.Min(b.X1, cu * 16 + 16), y0 = MathF.Max(b.Y0, cy * 16), y1 = MathF.Min(b.Y1, cy * 16 + 16);
                    if (u1 <= u0 || y1 <= y0) continue;
                    int hide = b.Hide | (y1 < b.Y1 ? 1 : 0) | (y0 > b.Y0 ? 2 : 0) | (u0 > b.X0 ? 16 : 0) | (u1 < b.X1 ? 32 : 0);
                    // welche Kachel an die Enden kommt, hängt an der längsten Seite: Die soll der Schnitt nicht ändern
                    var cut = b with { X0 = u0, X1 = u1, Y0 = y0, Y1 = y1, Hide = hide };
                    cells[cy * wide + cu].Add(ToolLocal(Shifted(cut, -16 * cu, -16 * cy, 0)));
                }
        }
        return cells;
    }

    private static readonly Dictionary<(MachineTool, bool), List<ModelBox>[]> CellCache = new();

    /// <summary>Welche Seiten versteckt sind, wandert beim Drehen des Blocks mit (Reihenfolge wie <see cref="Faces"/>).</summary>
    private static int LayHide(int hide, int dir)
    {
        if (hide == 0) return 0;
        int result = 0;
        for (int k = 0; k < Faces.Length; k++)
        {
            if ((hide >> k & 1) == 0) continue;
            var (x, y, z) = Orient(dir, (Faces[k].Nx, Faces[k].Ny, Faces[k].Nz));
            for (int n = 0; n < Faces.Length; n++)
                if (Faces[n].Nx == (int)x && Faces[n].Ny == (int)y && Faces[n].Nz == (int)z) result |= 1 << n;
        }
        return result;
    }

    /// <summary>Form eines Blocks der Gruppe; null nimmt den Notbehelf.</summary>
    private static IReadOnlyList<ModelBox>? MachiningBlock(ushort id)
    {
        if (MachineTools.ToolOf(id) is not { } tool) return null;
        var key = (tool, Modern.IsOn(id));
        List<ModelBox>[]? cells;
        lock (CellCache)
            if (!CellCache.TryGetValue(key, out cells)) CellCache[key] = cells = ToolCells(tool, key.Item2);
        int dir = PowerNet.FacingDir(Modern.FacingOf(id));
        return [.. cells[MachineTools.PartOf(id)].Select(b => Lay(b, dir) with { Hide = LayHide(b.Hide, dir) })];
    }

    /// <summary>
    /// Was sich mit der Welle dreht: an der Drehbank der Stummel mit dem großen Zahnrad links und der Stummel hinten, an der Presse links das Schwungrad und
    /// rechts die Riemenscheibe.
    /// </summary>
    private static IReadOnlyList<SpinPart>? MachiningSpin(ushort id)
    {
        if (!MachineTools.HasShaft(id)) return null;
        int axle = BlockRegistry.TileAxle, grain = BlockRegistry.TileRotorTimberEnd, gear = Mt(MachineTools.TileGear), edge = Mt(MachineTools.TilePressEdge), cast = Mt(MachineTools.TilePress);
        int f = Modern.FacingOf(id), left = PowerNet.FacingDir(f + 3), right = PowerNet.FacingDir(f + 1);
        ModelBox Stub(float from) => new(-1.2f, -1.2f, from, 1.2f, 1.2f, 8, axle, grain, TopTile: grain);
        void Round(List<ModelBox> l, float z0, float z1, float r, int n, int tile, int end)
        {
            n = MtBars(z1 - z0, n);
            float half = r * MathF.Tan(MathF.PI / (2 * n));
            for (int k = 0; k < n; k++) l.Add(new ModelBox(-half, -r, z0 + k * EndStep, half, r, z1 - k * EndStep, tile, end, TopTile: tile, RotZ: k * 180f / n));
        }
        if (MachineTools.ToolOf(id) == MachineTool.Lathe)
        {
            var wheel = new List<ModelBox> { Stub(6) };
            Round(wheel, 6.6f, 7.45f, 2.4f, 4, gear, gear);
            for (int k = 0; k < LatheBigTeeth; k++) wheel.Add(new ModelBox(-0.24f, 2.3f, 6.65f, 0.24f, 2.95f, 7.45f, gear, RotZ: k * 360f / LatheBigTeeth));
            return [new SpinPart(wheel, left), new SpinPart([Stub(5)], PowerNet.FacingDir(f))];
        }
        var fly = new List<ModelBox> { Stub(5.4f) };
        Round(fly, 5.7f, 7.5f, 1.8f, 4, cast, edge);
        for (int k = 0; k < 3; k++) fly.Add(new ModelBox(-0.55f, -5.8f, 6.1f, 0.55f, 5.8f, 7.1f, cast, RotZ: k * 60));
        const float rim = 6.7f;
        float chord = rim * MathF.Tan(MathF.PI / 14);
        for (int k = 0; k < 14; k++) fly.Add(new ModelBox(-chord, rim - 1.2f, 5.95f, chord, rim, 7.35f, cast, TopTile: edge, RotZ: k * 360f / 14));
        var pulley = new List<ModelBox> { Stub(5.4f) };
        Round(pulley, 5.9f, 7.5f, 2.2f, 4, edge, edge);
        Round(pulley, 6.2f, 7.2f, 2.45f, 4, Mt(MachineTools.TileBelt), edge);
        return [new SpinPart(fly, left), new SpinPart(pulley, right)];
    }

    // ---------------- Bewegliches ----------------

    private static readonly IReadOnlyList<ToolPart>[] ToolPartCache = new IReadOnlyList<ToolPart>[4];

    /// <summary>Alles, was das Spiel an dieser Maschine selbst zeichnet, einmal gebaut.</summary>
    public static IReadOnlyList<ToolPart> ToolParts(MachineTool tool)
    {
        lock (ToolPartCache)
            return ToolPartCache[(int)tool] ??= tool switch
            {
                MachineTool.Lathe => LatheParts(),
                MachineTool.CasePress => PressParts(),
                MachineTool.MillingMachine => MillingParts(),
                _ => CenterParts(),
            };
    }

    /// <summary>Wo ein Teil in dieser Stellung steht (Pixel im lokalen Rahmen) und wie er um X, Y und Z gedreht ist (Bogenmaß, nur eines davon).</summary>
    public static ((float X, float Y, float Z) At, float RotX, float RotY, float RotZ) ToolPlace(ToolPart p, ToolPose pose)
    {
        (float X, float Y, float Z) At(float du, float dy, float dw) => ToolLocal(p.At.U + du, p.At.Y + dy, p.At.W + dw);
        return p.Move switch
        {
            ToolMove.Spindle => (At(0, 0, 0), pose.Spin, 0, 0),
            ToolMove.Pulley => (At(0, 0, 0), pose.Shaft, 0, 0),
            ToolMove.Carriage => (At(pose.Along, 0, 0), 0, 0, 0),
            ToolMove.Slide => (At(pose.Along, 0, -pose.Tip), 0, 0, 0),
            ToolMove.Crank => (At(pose.Along, 0, 0), 0, 0, pose.Along * 0.9f),
            ToolMove.Cutter => (At(pose.Along, pose.Tip, 0), 0, pose.Spin, 0),
            _ => (At(0, pose.Tip, 0), 0, 0, 0),
        };
    }

    /// <summary>Dreht sich bei diesem Programm das Werkstück (und nicht der Fräser)?</summary>
    public static bool ToolTurnsPiece(MachineTool tool, MachiningJob job) => tool == MachineTool.Lathe || tool == MachineTool.MachiningCenter && (job.Ops & MachiningOp.Turn) != 0;

    /// <summary>Wo das Werkzeug bei diesem Fortschritt steht: längs und an der Spitze (<see cref="ToolPose"/>); ohne Arbeit in der Ruhelage.</summary>
    public static (float Along, float Tip) ToolStance(MachineTool tool, MachiningJob job, ushort blank, double progress, bool works)
    {
        float from = tool switch { MachineTool.Lathe => LatheFrom + 0.5f, MachineTool.MillingMachine => MillFrom, _ => CenterFrom + 0.4f },
            to = tool switch { MachineTool.Lathe => LatheTo - 0.4f, MachineTool.MillingMachine => MillTo, _ => CenterTo - 0.4f };
        if (tool == MachineTool.CasePress) return (0, works ? PressHigh + (PressLow - PressHigh) * ToolMotion.Ram(progress) : PressHigh);
        float radius = PieceRadius(tool, blank);
        if (!works) return tool == MachineTool.Lathe ? (to, 3.4f) : tool == MachineTool.MillingMachine ? (from, MillPark) : (from, CenterPark);
        var (pass, at, cuts) = ToolMotion.Tool(tool, progress);
        float along = from + (to - from) * at, left = ToolMotion.Left(tool, job, progress, System.Math.Clamp(at, 0.001f, 0.999f));
        bool over = pass >= ToolMotion.Passes(tool);
        if (tool == MachineTool.Lathe) return (along, over ? 3.4f : radius * left + (cuts ? 0 : 0.7f));
        float high = tool == MachineTool.MillingMachine ? MillFloor + MillHigh * left : ToolTurnsPiece(tool, job) ? CenterY + radius * left : CenterY - CenterHalf + 2 * CenterHalf * left;
        return (along, over ? tool == MachineTool.MillingMachine ? MillPark : CenterPark : high + (cuts ? 0 : 0.5f));
    }

    // ---------------- Werkstück ----------------

    /// <summary>Halbe Höhe eines Blocks im Fertigungszentrum.</summary>
    private const float CenterHalf = 1.8f;

    /// <summary>Halbmesser des Rohlings: Stämme dick, Barren mittel, Stangen schlank.</summary>
    private static float PieceRadius(MachineTool tool, ushort blank) =>
        blank == ItemIds.SteelRod ? 1.1f : blank is ItemIds.BarrelBlank or ItemIds.ShortBarrelBlank ? 1.35f : tool == MachineTool.MachiningCenter ? 1.6f : Recipes.Accepts(Recipes.AnyLog, blank) ? 2.1f : 1.7f;

    /// <summary>Haut des Rohlings und die frische Fläche darunter.</summary>
    private static (int Raw, int Cut) PieceTiles(ushort blank)
    {
        if (Recipes.Accepts(Recipes.AnyLog, blank)) return (BlockRegistry.TileLogSide, Mt(MachineTools.TileWood));
        int cut = Mt(MachineTools.TileSteel);
        return blank switch
        {
            ItemIds.SteelRod => (Mt(MachineTools.TileRod), cut),
            ItemIds.PigIron => (Mt(MachineTools.TilePress), Mt(MachineTools.TilePressEdge)),
            _ when blank is ItemIds.BrassIngot or ItemIds.BrassSheet || Items.Calibers.OfCase(blank) is not null => (Mt(MachineTools.TileBrassSheet), Mt(MachineTools.TileBrass)),
            ItemIds.BarrelBlank or ItemIds.ShortBarrelBlank => (ToolMaterials.SurfaceTile(Items.Metal.Iron), cut),
            _ => (Metals.IngotMetal(blank) ?? (ToolMaterials.Of(blank) is (var m, MaterialPart.Plate) ? m : null)) switch
            {
                Items.Metal.Copper => (ToolMaterials.SurfaceTile(Items.Metal.Copper), ToolMaterials.EdgeTile(Items.Metal.Copper)),
                Items.Metal.Bronze => (ToolMaterials.SurfaceTile(Items.Metal.Bronze), ToolMaterials.EdgeTile(Items.Metal.Bronze)),
                Items.Metal.Iron => (ToolMaterials.SurfaceTile(Items.Metal.Iron), ToolMaterials.EdgeTile(Items.Metal.Iron)),
                _ => (Mt(MachineTools.TileBlank), cut),
            },
        };
    }

    /// <summary>In so viele Stufen zerlegt das Spiel den Fortschritt eines Stücks; je Stufe baut es das Werkstück neu.</summary>
    public const int PieceSteps = 72;

    /// <summary>Der Punkt, um den <see cref="ToolPiece"/> gebaut ist (Pixel im lokalen Rahmen): Drehachse, Unterkante im Schraubstock oder Matrize.</summary>
    public static (float X, float Y, float Z) ToolPieceAt(MachineTool tool) => tool switch
    {
        MachineTool.Lathe => ToolLocal(0, LatheY, LatheW),
        MachineTool.CasePress => ToolLocal(8, PressDie, PressW),
        MachineTool.MillingMachine => ToolLocal(0, MillFloor, MillW),
        _ => ToolLocal(0, CenterY, CenterW),
    };

    /// <summary>
    /// Das Werkstück bei diesem Fortschritt. Gedreht: Abschnitte rund um die Achse, jeder so dick, wie der Meißel ihn schon hat. Gefräst: ein Block, dessen
    /// Oberseite Schicht um Schicht zum Profil wird. Gepresst: eine Scheibe Blech, die mit jedem Hub enger und höher wird, bis sie ein Becher ist.
    /// </summary>
    public static IReadOnlyList<ModelBox> ToolPiece(MachineTool tool, MachiningJob job, ushort blank, double progress)
    {
        var l = new List<ModelBox>();
        var (raw, cut) = PieceTiles(blank);
        if (tool == MachineTool.CasePress)
        {
            float d = ToolMotion.Drawn(progress), r = float.Lerp(2.6f, System.Math.Max(1.25f, 2.6f * job.Profile[0] * 1.25f), d), high = float.Lerp(0.5f, 3.2f, d), half = r * MfTan22;
            if (d <= 0.05f)
            {
                for (int k = 0; k < 4; k++) l.Add(new ModelBox(-r, 0.2f, -half, r, high + 0.2f - k * EndStep, half, raw, TopTile: cut, RotY: k * 45, Hide: 2));
                return Separate([.. l.Select(ToolTurned)]);
            }
            // acht Wände um einen Boden, der tiefer liegt: ein offener Becher
            const float wall = 0.42f;
            for (int k = 0; k < 8; k++) l.Add(new ModelBox(-half, 0.2f, r - wall, half, high + 0.2f - (k & 1) * EndStep, r, raw, TopTile: cut, RotY: k * 45, Hide: 2));
            float inner = r - wall * 0.6f;
            for (int k = 0; k < 4; k++) l.Add(new ModelBox(-inner, 0.25f, -inner * MfTan22, inner, 0.25f + high * 0.3f - k * EndStep, inner * MfTan22, Mt(MachineTools.TileOil), RotY: k * 45, Hide: 2));
            return Separate([.. l.Select(ToolTurned)]);
        }
        bool turned = ToolTurnsPiece(tool, job);
        float from = tool switch { MachineTool.Lathe => LatheFrom, MachineTool.MillingMachine => MillFrom, _ => CenterFrom }, to = tool switch { MachineTool.Lathe => LatheTo, MachineTool.MillingMachine => MillTo, _ => CenterTo };
        float radius = PieceRadius(tool, blank);
        var parts = new List<(float From, float To, float Left)>();
        // fein genug, dass man den Meißel wandern sieht, aber kein Stück so schmal, dass seine gestuften Stirnflächen sich träfen
        int n = job.Profile.Length * System.Math.Max(1, System.Math.Min((12 + job.Profile.Length - 1) / job.Profile.Length, (int)((to - from) / (0.5f * job.Profile.Length))));
        for (int k = 0; k < n;)
        {
            float left = ToolMotion.Left(tool, job, progress, (k + 0.5f) / n);
            int end = k + 1;
            while (end < n && System.Math.Abs(ToolMotion.Left(tool, job, progress, (end + 0.5f) / n) - left) < 1e-4f) end++;
            parts.Add((from + (to - from) * k / n, from + (to - from) * end / n, left));
            k = end;
        }
        for (int i = 0; i < parts.Count; i++)
        {
            var (u0, u1, left) = parts[i];
            int skin = left > 0.999f ? raw : cut;
            if (turned)
            {
                // Stirnflächen nur, wo der Nachbar dünner ist, und jede Leiste etwas kürzer als die vorige, damit auch an schmalen Bunden nichts flimmert
                bool open0 = i > 0 && parts[i - 1].Left < left, open1 = i + 1 == parts.Count || parts[i + 1].Left < left;
                float r = radius * left, half = r * MfTan22;
                if (i == 0) u0 -= 1.4f; // steckt im Futter
                for (int k = 0; k < 4; k++)
                    l.Add(new ModelBox(u0 + (open0 ? k * EndStep : 0), -r, -half, u1 - (open1 ? k * EndStep : 0), r, half, skin, skin, RotX: k * 45, Hide: (open0 ? 0 : 16) | (open1 ? 0 : 32)));
            }
            else if (tool == MachineTool.MillingMachine) l.Add(new ModelBox(u0, 0, -2, u1, MillHigh * left, 2, raw, raw, TopTile: skin));
            else l.Add(new ModelBox(u0, -CenterHalf, -CenterHalf, u1, CenterHalf * (2 * left - 1), CenterHalf, raw, raw, TopTile: skin));
        }
        return Separate([.. l.Select(ToolTurned)]);
    }

    /// <summary>Wo gerade der Span fällt (Pixel im lokalen Rahmen).</summary>
    public static (float X, float Y, float Z) ToolEdge(MachineTool tool, ToolPose pose) => tool switch
    {
        MachineTool.Lathe => ToolLocal(pose.Along, LatheY, LatheW - pose.Tip),
        MachineTool.CasePress => ToolLocal(8, PressDie + 0.5f, PressW - 2.4f),
        MachineTool.MillingMachine => ToolLocal(pose.Along, pose.Tip, MillW),
        _ => ToolLocal(pose.Along, pose.Tip, CenterW),
    };

    // ---------------- Tafel, Ablage, Späne ----------------

    /// <summary>Wo das gewählte Programm als kleines Bild des Teils hängt (Pixel im lokalen Rahmen) und wie groß es ist; null, wenn die Maschine keine Tafel hat.</summary>
    public static ((float X, float Y, float Z) At, float Size)? ToolBoard(MachineTool tool) => tool switch
    {
        MachineTool.Lathe => (ToolLocal(5.1f, 3.8f, 2.7f), 3.9f),
        MachineTool.CasePress => (ToolLocal(8, 28.05f, 3), 3.7f),
        MachineTool.MachiningCenter => (ToolLocal(26.1f, 22, 0.8f), 5.4f),
        _ => null,
    };

    /// <summary>Wo Fertiges liegt: drei Plätze (Pixel im lokalen Rahmen) und wie groß ein Stück ist.</summary>
    public static ((float X, float Y, float Z)[] At, float Size) ToolShelf(MachineTool tool) => tool switch
    {
        MachineTool.Lathe => ([ToolLocal(25.4f, 5.75f, 2), ToolLocal(27.1f, 5.75f, 1.8f), ToolLocal(28.8f, 5.75f, 2.1f)], 2.7f),
        MachineTool.CasePress => ([ToolLocal(6.8f, 1.65f, 3), ToolLocal(9, 1.65f, 3.4f), ToolLocal(7.8f, 1.65f, 5.2f)], 3),
        MachineTool.MillingMachine => ([ToolLocal(3.2f, 2.45f, 3), ToolLocal(5.4f, 2.45f, 2.9f), ToolLocal(4.3f, 3.9f, 3)], 2.6f),
        _ => ([ToolLocal(23.8f, 1.95f, 3.4f), ToolLocal(26.2f, 1.95f, 4), ToolLocal(28.6f, 1.95f, 3.3f)], 3.6f),
    };

    /// <summary>So hoch liegen die Späne in der Wanne (0 bis 7, <see cref="ToolView.Swarf"/>): krause Locken, kein glatter Haufen.</summary>
    public static IReadOnlyList<ModelBox> ToolHeap(MachineTool tool, ushort swarf, int level)
    {
        if (level <= 0) return [];
        int tile = SwarfTile(swarf);
        var (u0, u1, w0, w1, y) = tool switch
        {
            MachineTool.Lathe => (11.5f, 21.5f, 3f, 12.5f, 2.8f),
            MachineTool.CasePress => (11.4f, 14.8f, 1.3f, 3f, 1.2f),
            MachineTool.MillingMachine => (7.6f, 11.2f, 1.6f, 4f, 2f),
            _ => (3f, 10.6f, 1.8f, 6f, 1.9f),
        };
        var l = new List<ModelBox>();
        float wide = u1 - u0, deep = w1 - w0, high = MathF.Min(0.35f + 0.22f * level, tool == MachineTool.CasePress ? 1.2f : 2);
        float full = 0.45f + 0.55f * level / 7;
        l.Add(new ModelBox(u0 + wide * (1 - full) / 2, y + 0.02f, w0 + deep * (1 - full) / 2, u1 - wide * (1 - full) / 2, y + high * 0.45f, w1 - deep * (1 - full) / 2, tile));
        int curls = 4 + level * 3;
        for (int k = 0; k < curls; k++)
        {
            float a = Hash(k, 1), b = Hash(k, 2), c = Hash(k, 3), s = 0.45f + 0.35f * c;
            float u = u0 + wide * (0.5f + (a - 0.5f) * full), w = w0 + deep * (0.5f + (b - 0.5f) * full), top = y + high * (0.35f + 0.65f * (1 - MathF.Abs(a - 0.5f) - MathF.Abs(b - 0.5f)));
            l.Add(new ModelBox(u - s, top - 0.25f, w - 0.3f, u + s, top + 0.12f + 0.2f * c, w + 0.3f, tile, RotX: 30 * b, RotY: 360 * c, RotZ: 24 * (a - 0.5f), Ox: u, Oy: top, Oz: w, Du: a));
        }
        return Separate([.. l.Select(ToolLocal)]);

        static float Hash(int k, int n) => (float)Gen.Hashing.Unit(3517, k, n, 5);
    }

    private static int SwarfTile(ushort swarf) => Mt(MachiningItems.IsSwarf(swarf) ? MachineTools.TileSwarf0 + swarf - ItemIds.SwarfCopper : MachineTools.TileSwarf);

    // ---------------- Formen in der Hand ----------------

    private static IReadOnlyList<ModelBox>? MachiningItem(ushort id) => id switch
    {
        ItemIds.SteelRod => Separate(MfFit(RodBundle(), 14)),
        ItemIds.BrassIngot => Separate(MfFit(MfIngot(Mt(MachineTools.TileBrassIngot), Mt(MachineTools.TileBrass)), 11.5f)),
        ItemIds.BrassSheet => Separate(MfFit(BrassSheetForm(), 11.5f)),
        ItemIds.Screws => Separate(MfFit(ScrewsForm(), 10.5f)),
        ItemIds.PrecisionPart => Separate(MfFit(PrecisionForm(), 12.5f)),
        _ when MachiningItems.IsSwarf(id) => Separate(MfFit(SwarfForm(SwarfTile(id)), 9.5f)),
        _ when MachineTools.ToolOf(id) is { } tool => WholeTool(tool),
        _ => null,
    };

    /// <summary>Die ganze Maschine, leer, die Vorderseite zum Betrachter.</summary>
    private static IReadOnlyList<ModelBox> WholeTool(MachineTool tool)
    {
        var whole = ToolFixed(tool, true).Select(ToolLocal).ToList();
        var (along, tip) = ToolStance(tool, Machining.For(tool)[0], 0, 0, false);
        foreach (var p in ToolParts(tool))
        {
            var (at, _, _, _) = ToolPlace(p, new ToolPose(0, 0, along, tip));
            whole.AddRange(p.Boxes.Select(b => Shifted(b, at.X, at.Y, at.Z)));
        }
        if (tool is MachineTool.Lathe or MachineTool.CasePress) // was sonst der Rotor-Zeichner dazutut
            foreach (var p in MachiningSpin(MachineTools.Block(tool))!)
                if (p.Dir / 2 == 0) whole.AddRange(p.Boxes.Select(b => p.Dir == 1 ? SpunAside(b) : SpunAside(b) with { X0 = -SpunAside(b).X1, X1 = -SpunAside(b).X0, RotX = -SpunAside(b).RotX }));
        return Separate(MfFit([.. whole.Select(b => Lay(b, 5) with { Hide = LayHide(b.Hide, 5) })], 16));

        // ein Teil um die Z-Achse mit +Z nach links (lokales +X)
        static ModelBox SpunAside(ModelBox b) => b with { X0 = b.Z0, X1 = b.Z1, Z0 = -b.X1, Z1 = -b.X0, RotX = b.RotZ, RotZ = 0 };
    }

    /// <summary>Drei blanke Stangen, zwei unten, eine darauf.</summary>
    private static List<ModelBox> RodBundle()
    {
        int skin = Mt(MachineTools.TileRod), end = Mt(MachineTools.TileSteelEnd);
        var l = new List<ModelBox>();
        MtRound(l, -7.2f, 6.8f, 0.95f, 4, skin, end, 0, -1);
        MtRound(l, -6.6f, 7.2f, 0.95f, 4, skin, end, 0, 1);
        MtRound(l, -7, 7, 0.95f, 4, skin, end, 1.68f, 0);
        return l;
    }

    private static List<ModelBox> BrassSheetForm()
    {
        int face = Mt(MachineTools.TileBrassSheet), edge = Mt(MachineTools.TileBrass);
        return
        [
            MfR(0.4f, 0.3f, -1.3f, 11.4f, 9.4f, -0.7f, face, 0, 0, 6, 6, 4.9f, -1, edge, edge), // zwei Tafeln, die vordere mit umgebogener Ecke
            MfB(0, 0, 0, 11, 9.2f, 0.6f, face, edge, edge),
            MfB(0.7f, 7.6f, -0.05f, 1.2f, 8.1f, 0.65f, Mt(MachineTools.TileOil)),
            MfB(9.8f, 7.6f, -0.05f, 10.3f, 8.1f, 0.65f, Mt(MachineTools.TileOil)),
        ];
    }

    /// <summary>Fünf Schrauben mit Schlitz: zwei stehen auf dem Kopf, drei liegen.</summary>
    private static List<ModelBox> ScrewsForm()
    {
        int skin = Mt(MachineTools.TileScrew), head = Mt(MachineTools.TileSteel), dark = Mt(MachineTools.TileOil);
        var l = new List<ModelBox>();
        foreach (var (u, w, high) in new[] { (0f, 0f, 4.6f), (3.4f, 1.2f, 3.8f) })
        {
            MtDisc(l, 0, 0.9f, 1.35f, 4, head, head, u, w);
            MtDisc(l, 0.9f, high, 0.62f, 4, skin, head, u, w);
            for (float y = 1.4f; y < high - 0.3f; y += 0.62f) MtDisc(l, y, y + 0.26f, 0.84f, 4, head, head, u, w);
        }
        foreach (var (u, y, w) in new[] { (-3.6f, 0.95f, 2.6f), (-0.4f, 0.95f, 4.1f), (4.4f, 0.95f, 4.6f) })
        {
            int from = l.Count;
            MtRound(l, u - 1, u - 0.2f, 1.25f, 4, head, head, y, w);
            l.Add(new ModelBox(u - 1.08f, y - 0.16f, w - 1.1f, u - 0.9f, y + 0.16f, w + 1.1f, dark)); // Schlitz
            MtRound(l, u - 0.2f, u + 3, 0.6f, 4, skin, head, y, w);
            for (float x = u + 0.5f; x < u + 2.7f; x += 0.6f) MtRound(l, x, x + 0.26f, 0.82f, 4, head, head, y, w);
        }
        return l;
    }

    /// <summary>Präzisionsteil: eine schlanke Welle mit Bund, Messingbüchse und feinem Zahnkranz.</summary>
    private static List<ModelBox> PrecisionForm()
    {
        int s = Mt(MachineTools.TileSteel), end = Mt(MachineTools.TileSteelEnd), br = Mt(MachineTools.TileBrass), gear = Mt(MachineTools.TileGear);
        var l = new List<ModelBox>();
        MtRound(l, -6.4f, -5.4f, 0.7f, 4, s, end);
        MtRound(l, -5.4f, -2.4f, 1.15f, 4, s, end);
        MtRound(l, -2.4f, -1.4f, 3.1f, 6, s, end);
        for (int k = 0; k < 6; k++) l.Add(new ModelBox(-2.5f, 1.9f, -0.3f, -1.3f, 2.5f, 0.3f, Mt(MachineTools.TileOil), RotX: k * 60)); // Bohrungen im Bund
        MtRound(l, -1.4f, 1.2f, 2, 6, br, br);
        MtRound(l, 1.2f, 2.8f, 2.2f, 6, s, end);
        for (int k = 0; k < 14; k++) l.Add(new ModelBox(1.15f, 2.05f, -0.28f, 2.85f, 2.85f, 0.28f, gear, TopTile: s, RotX: k * 360f / 14));
        MtRound(l, 2.8f, 5.8f, 1.15f, 4, s, end);
        MtRound(l, 5.8f, 6.8f, 0.6f, 4, br, br);
        return l;
    }

    /// <summary>Späne: drei lange Locken über einem krausen Haufen.</summary>
    private static List<ModelBox> SwarfForm(int tile)
    {
        var l = new List<ModelBox> { new(-3.6f, 0, -2.6f, 3.4f, 0.7f, 2.4f, tile), new(-2.4f, 0.6f, -1.8f, 2.5f, 1.3f, 1.6f, tile, RotY: 18, Du: 0.3f) };
        foreach (var (u, y, w, turn, lean, n) in new[] { (-3.6f, 1.9f, -0.7f, 16f, 10f, 34), (-2.4f, 1.6f, 1.5f, -24f, -4f, 26), (0.1f, 2.7f, 0.2f, 38f, 26f, 18) })
            for (int k = 0; k < n; k++)
                l.Add(Along(new ModelBox(k * 0.2f, 0.72f, -0.4f, k * 0.2f + 0.72f, 0.98f, 0.4f, tile, RotX: k * 45, Du: k * 0.17f), u, y, w, turn, lean));
        return l;

        // eine Locke steht schräg: ihre Glieder liegen auf einer Schraube um eine Achse, die selbst nur verschoben wird
        static ModelBox Along(ModelBox b, float u, float y, float w, float turn, float lean)
        {
            float mid = (b.X0 + b.X1) / 2, c = MathF.Cos(turn * MathF.PI / 180), s = MathF.Sin(turn * MathF.PI / 180), up = MathF.Sin(lean * MathF.PI / 180);
            return Shifted(b, u - mid + mid * c, y + mid * up, w - mid * s);
        }
    }
}

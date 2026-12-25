using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Kraftübertragung neu gebaut. Die Welle ist eine gedrechselte Eichenwelle (vier Pixel dick, Maserung längs) mit einem Eisenband an
/// jedem Ende und in der Mitte: so liest sich eine Reihe Achsen als Welle mit Muffen, und an einem freien Ende sieht man die
/// Jahresringe in einem Eisenreif. Das große Zahnrad hat Nabe, acht Speichen, einen Kranz aus Felgen mit Eisenlaschen und 32 Zähne aus
/// Hartholz; die Bremse ist eine Backenbremse mit Messingtrommel auf der Welle, Lederbelägen und Handhebel; die Übertragung ein
/// offener Getriebekasten mit zwei Zahnrädern und Schaltgabel; die Kupplung zwei Reibscheiben mit Hebel; das Verteilergetriebe ein
/// eisengebundenes Gestell mit Messinglagern, Tellerrad und vier Kegelrädern. Nur die Welle und die Zahnräder drehen, alles andere
/// steht und kommt ins Chunk-Netz. Alle Namen tragen das Präfix Trans.
/// </summary>
public static partial class Models
{
    // ---------------- Bausteine ----------------

    /// <summary>Eichenbalken mit Maserung längs der Achse <paramref name="axis"/> (0 = X, 1 = Y, 2 = Z) und Hirnholz an den Enden.</summary>
    private static ModelBox TransBeam(int axis, float x0, float y0, float z0, float x1, float y1, float z1) => axis switch
    {
        0 => new ModelBox(x0, y0, z0, x1, y1, z1, BlockRegistry.TileTransOak, BlockRegistry.TileTransOakEnd, TopTile: BlockRegistry.TileTransOak),
        1 => new ModelBox(x0, y0, z0, x1, y1, z1, BlockRegistry.TileTransOakUp, BlockRegistry.TileTransOakEnd),
        _ => new ModelBox(x0, y0, z0, x1, y1, z1, BlockRegistry.TileTransOak, BlockRegistry.TileTransOakEnd, TopTile: BlockRegistry.TileTransOakUp),
    };

    private static ModelBox TransIron(float x0, float y0, float z0, float x1, float y1, float z1) =>
        new(x0, y0, z0, x1, y1, z1, BlockRegistry.TileTransIron);

    private static ModelBox TransBrass(float x0, float y0, float z0, float x1, float y1, float z1) =>
        new(x0, y0, z0, x1, y1, z1, BlockRegistry.TileTransBrass);

    /// <summary>Den Kasten um die Achse durch (ox, oy, oz) neigen (Grad, erst um X, dann Y, dann Z).</summary>
    private static ModelBox TransTilt(ModelBox b, float rotX, float rotY, float rotZ, float ox, float oy, float oz) =>
        b with { RotX = rotX, RotY = rotY, RotZ = rotZ, Ox = ox, Oy = oy, Oz = oz };

    /// <summary>
    /// Achteckige Scheibe um die Z-Achse (vier Bohlen, um je 45° versetzt, <paramref name="r"/> bis zu den Flächen): die Seiten mit
    /// <paramref name="flat"/>, der Rand mit <paramref name="rim"/>.
    /// </summary>
    private static void TransDisc(List<ModelBox> list, float r, float z0, float z1, int flat, int rim)
    {
        float h = r * 0.4142f;
        for (int k = 0; k < 4; k++) list.Add(new ModelBox(-r, -h, z0, r, h, z1, flat, rim, TopTile: rim).Spun(k * 45));
    }

    /// <summary>Wie <see cref="TransDisc"/>, aber liegend (um die senkrechte Achse durch (cx, cz)); oben und unten <paramref name="face"/>.</summary>
    private static void TransDiscY(List<ModelBox> list, float cx, float cz, float r, float y0, float y1, int rim, int face)
    {
        float h = r * 0.4142f;
        for (int k = 0; k < 4; k++)
            list.Add(new ModelBox(cx - r, y0, cz - h, cx + r, y1, cz + h, rim, rim, RotY: k * 45, Ox: cx, Oz: cz, TopTile: face));
    }

    /// <summary>Achtzackiger Stern aus zwei Quadraten (eines um 45° gedreht): ein Zahnrad mit acht Zähnen. Reicht bis <paramref name="a"/> mal 1,41.</summary>
    private static void TransStar(List<ModelBox> list, float a, float z0, float z1, int flat, int rim)
    {
        var square = new ModelBox(-a, -a, z0, a, a, z1, flat, rim, TopTile: rim);
        list.Add(square);
        list.Add(square.Spun(45));
    }

    // ---------------- Welle ----------------

    /// <summary>Der Kern der Welle von <paramref name="z0"/> bis <paramref name="z1"/>: 3,5 Pixel dick, Maserung längs, vorn Hirnholz.</summary>
    private static ModelBox TransCore(float z0, float z1) =>
        new(-1.75f, -1.75f, z0, 1.75f, 1.75f, z1, BlockRegistry.TileTransShaft, BlockRegistry.TileTransCap, TopTile: BlockRegistry.TileTransShaftUp);

    /// <summary>Eisenmuffe um die Welle (vier Pixel im Quadrat, bündig mit den Nachbarn); außen die Hirnholz-Kappe im Eisenreif.</summary>
    private static ModelBox TransCollar(float z0, float z1) =>
        new(-2, -2, z0, 2, 2, z1, BlockRegistry.TileTransCap, BlockRegistry.TileTransIron, TopTile: BlockRegistry.TileTransIron);

    /// <summary>
    /// Die Welle durch einen Block (Z = Richtung der Welle, Blockmitte = 0): ein Kern, an beiden Enden eine Eisenmuffe, in der Mitte ein
    /// Eisenring als Lagerstelle. Dieselbe Welle sitzt auch in Bremse, Übertragung und Verteiler.
    /// </summary>
    private static ModelBox[] TransRod() =>
    [
        TransCore(-6.8f, 6.8f),
        TransCollar(-8, -6.8f),
        TransCollar(6.8f, 8),
        TransIron(-2, -2, -0.8f, 2, 2, 0.8f),
    ];

    /// <summary>Welle ohne Mittelring, für Teile, die dort ein eigenes Bauteil tragen (Zahnrad, Nabe).</summary>
    private static List<ModelBox> TransPlainRod() =>
    [
        TransCore(-6.8f, 6.8f),
        TransCollar(-8, -6.8f),
        TransCollar(6.8f, 8),
    ];

    // ---------------- Großes Zahnrad ----------------

    /// <summary>
    /// Großes Zahnrad in der X-Y-Ebene um die Nabe (Pixel), Achse Z (gedreht nach oben): Welle, achteckige Nabe aus Eiche mit zwei
    /// Eisenscheiben, acht kräftige Speichen, ein Kranz aus 16 Felgen mit einer Eisenlasche über jeder Fuge und 32 Zähne aus Hartholz,
    /// jeweils zwei je Felge; reicht 24 Pixel weit (3 × 3 Blöcke). Die Scheibe liegt 4 Pixel über der Blockmitte, so greifen die Zähne
    /// über die Achsen am Rand, statt sie zu durchdringen.
    /// </summary>
    private static readonly ModelBox[] TransGearDisc = TransBuildLargeGear();

    private static ModelBox[] TransBuildLargeGear()
    {
        int oak = BlockRegistry.TileTransOak, up = BlockRegistry.TileTransOakUp, end = BlockRegistry.TileTransOakEnd, hard = BlockRegistry.TileTransHard,
            iron = BlockRegistry.TileTransIron;
        const float lift = 4; // die Scheibe liegt so hoch über der Blockmitte
        var list = TransPlainRod();

        // Nabe: Achteck mit zwei Eisenscheiben (um 22,5° gedrehte Quadrate) und einem Messingring um die Welle
        TransDisc(list, 4.8f, lift - 2, lift + 2, oak, end);
        foreach (float z in new[] { lift - 2.5f, lift + 2 })
            list.Add(new ModelBox(-3.4f, -3.4f, z, 3.4f, 3.4f, z + 0.5f, iron).Spun(22.5f));
        list.Add(new ModelBox(-2.6f, -2.6f, lift - 3, 2.6f, 2.6f, lift - 2.5f, BlockRegistry.TileTransBrass));
        list.Add(new ModelBox(-2.6f, -2.6f, lift + 2.5f, 2.6f, 2.6f, lift + 3, BlockRegistry.TileTransBrass));

        // Speichen und Kranz
        for (int k = 0; k < 8; k++) list.Add(new ModelBox(-1.4f, 4.2f, lift - 1.4f, 1.4f, 19.8f, lift + 1.4f, up, end).Spun(k * 45));
        for (int k = 0; k < 16; k++)
        {
            float inset = (k & 1) * 0.12f; // jede zweite Felge eine Spur dünner: die Fugen bleiben zu sehen
            list.Add(new ModelBox(-4.4f, 18.6f, lift - 1.8f + inset, 4.4f, 21.8f, lift + 1.8f - inset, oak, end, TopTile: oak).Spun(k * 22.5f));
            list.Add(new ModelBox(-0.9f, 18.3f, lift - 2.3f, 0.9f, 22.1f, lift + 2.3f, iron).Spun(k * 22.5f + 11.25f));
        }
        // Zähne
        for (int k = 0; k < 32; k++)
            list.Add(new ModelBox(-1.05f, 21.6f, lift - 1.6f, 1.05f, 24, lift + 1.6f, hard, end).Spun(k * 11.25f + 5.625f));
        return [.. list];
    }

    // ---------------- Bremse ----------------

    /// <summary>
    /// Die Welle in der Bremse mit der Trommel aus Messing (Achteck, 7,2 Pixel breit, 5 Pixel lang) und zwei Eisenreifen; drehende Teile
    /// gibt es nur hier, das Gestell steht still.
    /// </summary>
    private static readonly ModelBox[] TransBrakeRod = TransBuildBrakeRod();

    private static ModelBox[] TransBuildBrakeRod()
    {
        int brass = BlockRegistry.TileTransBrass, iron = BlockRegistry.TileTransIron;
        var list = TransPlainRod();
        TransDisc(list, 3.6f, -2.5f, 2.5f, brass, brass);
        TransDisc(list, 3.85f, -2.9f, -2.1f, iron, iron);
        TransDisc(list, 3.85f, 2.1f, 2.9f, iron, iron);
        return [.. list];
    }

    /// <summary>
    /// Backenbremse um eine Welle entlang X (Pixel, Blockecke = 0): eine Schwelle, darauf zwei Backenarme aus Eiche mit Eisenbändern,
    /// die unten an einem Bolzen hängen und innen einen Lederbelag an die Trommel drücken; außen links der Handhebel mit Messingknauf.
    /// Angezogen stehen die Arme gerade und der Hebel ist nach unten gelegt; gelöst klaffen die Arme auseinander und der Hebel steht auf.
    /// </summary>
    private static IEnumerable<ModelBox> TransBrakeFrame(bool engaged)
    {
        float open = engaged ? 0 : 12;
        yield return TransBeam(0, 2.5f, 0, 1.2f, 13.5f, 1.5f, 14.8f);   // Schwelle
        yield return TransIron(7.2f, 2f, 2.2f, 8.8f, 3.2f, 13.8f);       // Bolzen unter der Trommel
        foreach (int s in new[] { -1, 1 })
        {
            float zc = s < 0 ? 2.75f : 13.25f;
            float tilt = s * open;
            yield return TransTilt(TransBeam(1, 6, 1.5f, zc - 0.75f, 10, 12, zc + 0.75f), tilt, 0, 0, 8, 2.6f, zc);
            yield return TransTilt(new ModelBox(6.6f, 5.2f, s < 0 ? zc + 0.75f : zc - 1.65f, 9.4f, 10.8f, s < 0 ? zc + 1.65f : zc - 0.75f, BlockRegistry.TileTransLeather),
                tilt, 0, 0, 8, 2.6f, zc); // Belag
            foreach (float y in new[] { 3.4f, 9.6f })
                yield return TransTilt(TransIron(5.8f, y, zc - 0.95f, 10.2f, y + 1.1f, zc + 0.95f), tilt, 0, 0, 8, 2.6f, zc);
        }
        // Handhebel an der Außenseite der rechten Backe, drehbar um einen Messingbolzen
        float turn = engaged ? -24 : 36;
        yield return TransBrass(8.2f, 6.2f, 13.9f, 10, 8, 16);
        float drop = engaged ? -0.8f : 0; // der Hebel liegt angezogen tiefer an
        yield return TransTilt(TransBeam(0, 3.5f, 6.3f + drop, 14.6f, 15.4f, 7.9f + drop, 15.6f), 0, 0, turn, 9.1f, 7.1f, 15.1f);
        yield return TransTilt(TransBrass(13.9f, 5.9f + drop, 14.3f, 15.9f, 8.3f + drop, 15.9f), 0, 0, turn, 9.1f, 7.1f, 15.1f);
    }

    // ---------------- Übertragung ----------------

    /// <summary>
    /// Die Welle in der Übertragung, verbunden: der Kern läuft durch, in der Mitte greifen zwei Zahnräder (acht Zähne) ineinander, die
    /// Zähne der einen in den Lücken der anderen.
    /// </summary>
    private static readonly ModelBox[] TransJoinedShaft = TransBuildShaft(true);

    /// <summary>Getrennt: der Kern ist unterbrochen, zwischen den beiden Zahnrädern klafft eine Lücke.</summary>
    private static readonly ModelBox[] TransSplitShaft = TransBuildShaft(false);

    private static ModelBox[] TransBuildShaft(bool joined)
    {
        int brass = BlockRegistry.TileTransBrass;
        var list = new List<ModelBox> { TransCollar(-8, -6.8f), TransCollar(6.8f, 8) };
        if (joined)
        {
            list.Add(TransCore(-6.8f, 6.8f));
            TransStar(list, 3.4f, -1.6f, 0, brass, brass);
            var other = new List<ModelBox>();
            TransStar(other, 3.4f, 0, 1.6f, brass, brass);
            list.AddRange(other.Select(b => b.Spun(22.5f)));
        }
        else
        {
            list.Add(TransCore(-6.8f, -2f));
            list.Add(TransCore(2f, 6.8f));
            TransStar(list, 3.4f, -3.6f, -2f, brass, brass);
            var other = new List<ModelBox>();
            TransStar(other, 3.4f, 2f, 3.6f, brass, brass);
            list.AddRange(other.Select(b => b.Spun(22.5f)));
        }
        return [.. list];
    }

    /// <summary>
    /// Getriebekasten um eine Welle entlang X (Pixel, Blockecke = 0): Bodenbrett, an jedem Ende zwei Pfosten mit Querhölzern und einem
    /// Messinglager um die Welle, oben zwei Längsholme; darüber hängt die Schaltgabel, deren Hebel verbunden nach vorn und getrennt
    /// nach hinten geneigt steht. Oben und an den Seiten bleibt der Kasten offen, so sieht man die Zahnräder.
    /// </summary>
    private static IEnumerable<ModelBox> TransCase(bool linked)
    {
        yield return TransBeam(0, 1.5f, 1, 3, 14.5f, 3, 13);                 // Boden
        foreach (float x in new[] { 1.5f, 12.5f })
        {
            yield return TransBeam(1, x, 3, 3, x + 2, 13, 5);               // Pfosten
            yield return TransBeam(1, x, 3, 11, x + 2, 13, 13);
            yield return TransBeam(2, x, 11.5f, 5, x + 2, 13.5f, 11);        // Querholz oben
            yield return TransBrass(x - 0.3f, 5.6f, 5.3f, x + 2.3f, 10.4f, 10.7f); // Lager um die Welle
            yield return TransIron(x - 0.2f, 4.2f, 2.8f, x + 2.2f, 5.2f, 13.2f);   // Eisenband über den Pfosten
        }
        yield return TransBeam(0, 3.5f, 11.5f, 3, 12.5f, 13.5f, 5);          // Holme oben
        yield return TransBeam(0, 3.5f, 11.5f, 11, 12.5f, 13.5f, 13);

        // Schaltgabel über dem verschiebbaren Rad: verbunden in der Mitte, getrennt auf die Seite geschoben
        float c = linked ? 8.75f : 10.3f;
        yield return TransIron(c - 1.6f, 9.6f, 6.9f, c - 0.9f, 12.6f, 9.1f);
        yield return TransIron(c + 0.9f, 9.6f, 6.9f, c + 1.6f, 12.6f, 9.1f);
        yield return TransIron(c - 1.6f, 12.6f, 6.9f, c + 1.6f, 13.4f, 9.1f);
        float lean = linked ? -22 : 22;
        yield return TransTilt(TransBeam(1, c - 0.65f, 13.4f, 7.35f, c + 0.65f, 14.7f, 8.65f), 0, 0, lean, c, 13.4f, 8);
        yield return TransTilt(TransBrass(c - 0.9f, 14.5f, 7.1f, c + 0.9f, 15.4f, 8.9f), 0, 0, lean, c, 13.4f, 8);
    }

    // ---------------- Kupplung ----------------

    /// <summary>
    /// Kupplung (Pixel, Blockecke = 0): auf einem Sockel steht eine Spindel mit zwei Reibscheiben, die untere fest mit Lederbelag, die
    /// obere verschiebbar. Ein Hebel auf einem Pfosten drückt sie über eine Gabel zusammen (eingerückt: Hebel unten, Scheiben liegen
    /// aufeinander) oder hebt sie ab (ausgerückt: Hebel oben, die Scheiben klaffen).
    /// </summary>
    private static IEnumerable<ModelBox> TransClutchFrame(bool engaged)
    {
        var list = new List<ModelBox>
        {
            TransBeam(0, 2.5f, 0, 2.5f, 13.5f, 1.8f, 13.5f),   // Sockel
            TransIron(7, 1.8f, 7, 9, 9.2f, 9),                 // Spindel
            TransBeam(1, 1.8f, 1.8f, 6.4f, 3.6f, 13, 9.6f),    // Pfosten für den Hebel
        };
        float lift = engaged ? 0 : 2.6f;
        TransDiscY(list, 8, 8, 4, 2.6f, 4, BlockRegistry.TileTransIron, BlockRegistry.TileTransLeather);
        TransDiscY(list, 8, 8, 4, 4.6f + lift, 6 + lift, BlockRegistry.TileTransIron, BlockRegistry.TileTransBrass);
        list.Add(TransIron(6.2f, 6 + lift, 6.2f, 9.8f, 7.4f + lift, 9.8f)); // Muffe der oberen Scheibe
        // Gabel: zwei Zinken an der Muffe, oben ein Bügel unter dem Hebel
        list.Add(TransIron(7.2f, 6.2f + lift, 5.4f, 8.8f, 9.3f + lift, 6.2f));
        list.Add(TransIron(7.2f, 6.2f + lift, 9.8f, 8.8f, 9.3f + lift, 10.6f));
        list.Add(TransIron(7.2f, 9.3f + lift, 5.4f, 8.8f, 10.1f + lift, 10.6f));
        // Hebel: der Drehpunkt sitzt oben im Pfosten, die Gabel greift bei x = 8, der Knauf sitzt am freien Ende
        float turn = engaged ? -14 : 14;
        list.Add(TransTilt(TransBeam(0, 1.9f, 10.7f, 6.8f, 15, 12.3f, 9.2f), 0, 0, turn, 2.7f, 11.5f, 8));
        list.Add(TransTilt(TransBrass(13.4f, 10.4f, 6.5f, 15.4f, 12.6f, 9.5f), 0, 0, turn, 2.7f, 11.5f, 8));
        list.Add(TransBrass(2.2f, 10.9f, 5.6f, 3.2f, 12.1f, 10.4f)); // Bolzen
        return list;
    }

    // ---------------- Verteilergetriebe ----------------

    /// <summary>
    /// Tellerrad des Verteilergetriebes mit durchgehender senkrechter Welle (Z zeigt nach oben, Pixel 0 = Blockmitte): oben ein
    /// Messingring, darunter die Scheibe aus zwei Quadraten, an deren Unterseite zwölf Zähne aus Hartholz in die Seitenräder greifen.
    /// </summary>
    private static readonly ModelBox[] TransCrown = TransBuildCrown();

    private static ModelBox[] TransBuildCrown()
    {
        int brass = BlockRegistry.TileTransBrass, hard = BlockRegistry.TileTransHard;
        var list = TransPlainRod();
        TransStar(list, 3.45f, 3, 4.6f, brass, hard);
        list.Add(new ModelBox(-3, -3, 4.6f, 3, 3, 5.4f, BlockRegistry.TileTransIron).Spun(22.5f));
        list.Add(new ModelBox(-2.5f, -2.5f, 5.4f, 2.5f, 2.5f, 6.2f, BlockRegistry.TileTransBrass));
        for (int k = 0; k < 12; k++) list.Add(new ModelBox(-0.7f, 3.5f, 2, 0.7f, 5.5f, 3, hard, BlockRegistry.TileTransOakEnd).Spun(k * 30 + 15));
        return [.. list];
    }

    /// <summary>Seitenrad des Verteilergetriebes: Stummel zur Seite mit Eisenmuffe, ein kleines Kegelrad 4 bis 5,5 Pixel von der Mitte.</summary>
    private static readonly ModelBox[] TransPinion = TransBuildPinion();

    private static ModelBox[] TransBuildPinion()
    {
        int brass = BlockRegistry.TileTransBrass, hard = BlockRegistry.TileTransHard;
        var list = new List<ModelBox> { TransCore(2, 6.8f), TransCollar(6.8f, 8) };
        TransStar(list, 1.75f, 4, 5.5f, brass, hard);
        list.Add(new ModelBox(-1.9f, -1.9f, 5.5f, 1.9f, 1.9f, 6.2f, BlockRegistry.TileTransBrass));
        for (int k = 0; k < 6; k++) list.Add(new ModelBox(-0.6f, 2.2f, 4, 0.6f, 3.1f, 5.5f, hard, BlockRegistry.TileTransOakEnd).Spun(k * 60));
        return [.. list];
    }

    /// <summary>
    /// Gestell des Verteilergetriebes: Bodenbrett, vier Eckpfosten mit Eisenbändern, oben ein offener Rahmen. An den vier Seiten sowie
    /// oben und unten sitzt je ein Querholz mit einem Messinglager, durch das die Welle geht.
    /// </summary>
    private static readonly ModelBox[] TransDistributorFrame = TransBuildDistributorFrame();

    private static ModelBox[] TransBuildDistributorFrame()
    {
        var list = new List<ModelBox> { TransBeam(0, 1, 0.5f, 1, 15, 2, 15) };
        foreach (float x in new[] { 1f, 13.5f })
        foreach (float z in new[] { 1f, 13.5f })
        {
            list.Add(TransBeam(1, x, 2, z, x + 1.5f, 14.5f, z + 1.5f));
            list.Add(TransIron(x - 0.2f, 3.6f, z - 0.2f, x + 1.7f, 4.8f, z + 1.7f));
            list.Add(TransIron(x - 0.2f, 11.4f, z - 0.2f, x + 1.7f, 12.6f, z + 1.7f));
        }
        list.Add(TransBeam(0, 1, 14.5f, 1, 15, 16, 2.5f));
        list.Add(TransBeam(0, 1, 14.5f, 13.5f, 15, 16, 15));
        list.Add(TransBeam(2, 1, 14.5f, 2.5f, 2.5f, 16, 13.5f));
        list.Add(TransBeam(2, 13.5f, 14.5f, 2.5f, 15, 16, 13.5f));
        // Lager oben und unten: ein Querholz (die Welle geht hindurch) mit Messingscheiben darüber und darunter
        list.Add(TransBeam(0, 2.5f, 14.5f, 6.8f, 13.5f, 15.3f, 9.2f));
        list.Add(TransBrass(5.8f, 15.3f, 5.8f, 10.2f, 16, 10.2f));
        list.Add(TransBrass(5.8f, 13.9f, 5.8f, 10.2f, 14.5f, 10.2f));
        list.Add(TransBrass(5.8f, 0, 5.8f, 10.2f, 0.5f, 10.2f));
        list.Add(TransBrass(5.8f, 2, 5.8f, 10.2f, 2.7f, 10.2f));
        // Lager an den Seiten: ein Klotz um die Welle (die Ecken bleiben offen, man sieht die Zahnräder), außen die Messingscheibe
        list.Add(TransBeam(2, 13.2f, 4.4f, 4.4f, 14.7f, 11.6f, 11.6f));
        list.Add(TransBrass(14.7f, 5.5f, 5.5f, 15.4f, 10.5f, 10.5f));
        list.Add(TransBeam(2, 1.3f, 4.4f, 4.4f, 2.8f, 11.6f, 11.6f));
        list.Add(TransBrass(0.6f, 5.5f, 5.5f, 1.3f, 10.5f, 10.5f));
        list.Add(TransBeam(0, 4.4f, 4.4f, 13.2f, 11.6f, 11.6f, 14.7f));
        list.Add(TransBrass(5.5f, 5.5f, 14.7f, 10.5f, 10.5f, 15.4f));
        list.Add(TransBeam(0, 4.4f, 4.4f, 1.3f, 11.6f, 11.6f, 2.8f));
        list.Add(TransBrass(5.5f, 5.5f, 0.6f, 10.5f, 10.5f, 1.3f));
        return [.. list];
    }

    // ---------------- Verteilung auf Drehteile und Gestelle ----------------

    /// <summary>Teile für die Achse X auf Achse Z drehen: das ganze Modell um 90° um die Senkrechte durch die Blockmitte (x' = z, z' = 16 − x).</summary>
    private static ModelBox[] TransTurned(IEnumerable<ModelBox> parts, bool toZ) => toZ
        ? [.. parts.Select(p => p with
        {
            X0 = p.Z0, X1 = p.Z1, Z0 = 16 - p.X1, Z1 = 16 - p.X0,
            Ox = p.Oz, Oz = 16 - p.Ox, RotX = p.RotZ, RotZ = -p.RotX,
            // die Maserung auf den Oberseiten läuft nach dem Drehen quer zur Kachel: Maserung nach x und y tauschen
            TopTile = p.TopTile == BlockRegistry.TileTransOak ? BlockRegistry.TileTransOakUp
                : p.TopTile == BlockRegistry.TileTransOakUp ? BlockRegistry.TileTransOak : p.TopTile,
        })]
        : [.. parts];

    /// <summary>Die Quader des Symbols (Pixel, Blockecke = 0): das Gestell und die drehenden Teile an ihrem Platz im Block.</summary>
    internal static IReadOnlyList<ModelBox> TransIconShape(ushort id)
    {
        var list = new List<ModelBox>();
        if (BlockRegistry.Get(id).Render == RenderKind.Model && Block(id) is { } frame) list.AddRange(frame);
        foreach (var part in Spinning(id))
        {
            // Teile um die Blockmitte, gebaut um Z: Z auf die Richtung des Anschlusses legen (nur Drehungen um Z kommen vor)
            int dir = id == BlockIds.LargeGear ? 4 : part.Dir;
            list.AddRange(part.Boxes.Select(b => TransPlace(b, dir)));
        }
        return list;
    }

    /// <summary>Einen Quader eines Drehteils (Z = Wellenrichtung, Mitte = 0) so legen, dass seine Z-Achse in die Richtung <paramref name="dir"/> zeigt, in Blockpixeln.</summary>
    private static ModelBox TransPlace(ModelBox b, int dir)
    {
        const float m = 8;
        return dir switch
        {
            0 => b with { X0 = b.Z0 + m, X1 = b.Z1 + m, Y0 = b.Y0 + m, Y1 = b.Y1 + m, Z0 = m - b.X1, Z1 = m - b.X0, RotX = b.RotZ, RotZ = 0, Ox = m, Oy = m, Oz = m },
            1 => b with { X0 = m - b.Z1, X1 = m - b.Z0, Y0 = b.Y0 + m, Y1 = b.Y1 + m, Z0 = b.X0 + m, Z1 = b.X1 + m, RotX = -b.RotZ, RotZ = 0, Ox = m, Oy = m, Oz = m },
            2 => b with { X0 = b.X0 + m, X1 = b.X1 + m, Y0 = b.Z0 + m, Y1 = b.Z1 + m, Z0 = m - b.Y1, Z1 = m - b.Y0, RotY = b.RotZ, RotZ = 0, Ox = m, Oy = m, Oz = m },
            3 => b with { X0 = b.X0 + m, X1 = b.X1 + m, Y0 = m - b.Z1, Y1 = m - b.Z0, Z0 = b.Y0 + m, Z1 = b.Y1 + m, RotY = -b.RotZ, RotZ = 0, Ox = m, Oy = m, Oz = m },
            5 => b with { X0 = m - b.X1, X1 = m - b.X0, Y0 = b.Y0 + m, Y1 = b.Y1 + m, Z0 = m - b.Z1, Z1 = m - b.Z0, RotZ = -b.RotZ, Ox = m, Oy = m, Oz = m },
            _ => b with { X0 = b.X0 + m, X1 = b.X1 + m, Y0 = b.Y0 + m, Y1 = b.Y1 + m, Z0 = b.Z0 + m, Z1 = b.Z1 + m, Ox = m, Oy = m, Oz = m },
        };
    }
}

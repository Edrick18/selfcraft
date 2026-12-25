using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Maschinen neu bauen, Verarbeiter: Handmühle, Sägewerk und Drahtzieherei, nur im Aussehen. Die Mühle ist ein Bottich aus Dauben mit
/// Eisenreifen, darin Boden- und Läuferstein, oben das Auge mit Kreuz und die Kurbelstange; hinten steht der Rumpf auf einem Gestell,
/// vorn fängt eine Mehlrinne das Mahlgut. Das Sägewerk ist ein Sägetisch mit Pfosten und Riegeln, dem Stamm rechts, den frischen
/// Brettern links und dem Zackenblatt im Schlitz; die Drahtzieherei eine Ziehbank mit Eisengetriebe, Zieheisen mit drei Löchern
/// (echte Lücken, denn die Körper werden je Blickrichtung gedreht), Zange und Trommel mit kupfernem Draht.
/// </summary>
public static partial class Models
{
    // ---------------- Bausteine ----------------

    /// <summary>Balken längs X: Maserung läuft mit, Hirnholz an den Enden.</summary>
    private static ModelBox ProcBeamX(float x0, float y0, float z0, float x1, float y1, float z1) =>
        new(x0, y0, z0, x1, y1, z1, BlockRegistry.TileRotorTimber, BlockRegistry.TileRotorTimberEnd, TopTile: BlockRegistry.TileRotorTimber);

    /// <summary>Balken längs Z: auch oben läuft die Maserung der Länge nach.</summary>
    private static ModelBox ProcBeamZ(float x0, float y0, float z0, float x1, float y1, float z1) =>
        new(x0, y0, z0, x1, y1, z1, BlockRegistry.TileRotorTimber, BlockRegistry.TileRotorTimberEnd, TopTile: BlockRegistry.TileRotorTimberUp);

    /// <summary>Pfosten: senkrechte Maserung, oben und unten Hirnholz.</summary>
    private static ModelBox ProcPost(float x0, float y0, float z0, float x1, float y1, float z1) =>
        new(x0, y0, z0, x1, y1, z1, BlockRegistry.TileRotorTimberUp, BlockRegistry.TileRotorTimberEnd);

    /// <summary>Eisenteil (Gehäuse, Beschlag): glatt, oben etwas heller.</summary>
    private static ModelBox ProcIron(float x0, float y0, float z0, float x1, float y1, float z1) =>
        new(x0, y0, z0, x1, y1, z1, BlockRegistry.TileOvIron, TopTile: BlockRegistry.TileAnvilTop);

    /// <summary>
    /// Achteckiger Kranz um (<paramref name="cx"/>, <paramref name="cz"/>) von der Innenweite <paramref name="aIn"/> bis zur Außenweite
    /// <paramref name="aOut"/> (Abstand der Seitenmitten): vier gerade Kästen und vier um 45 Grad gedrehte.
    /// </summary>
    private static void ProcRing(List<ModelBox> list, float cx, float cz, float y0, float y1, float aIn, float aOut, int tile, int end, int top)
    {
        float half = aOut * 0.41421356f;
        list.Add(new ModelBox(cx - half, y0, cz + aIn, cx + half, y1, cz + aOut, tile, end, TopTile: top));
        list.Add(new ModelBox(cx - half, y0, cz - aOut, cx + half, y1, cz - aIn, tile, end, TopTile: top));
        list.Add(new ModelBox(cx + aIn, y0, cz - half, cx + aOut, y1, cz + half, tile, end, TopTile: top));
        list.Add(new ModelBox(cx - aOut, y0, cz - half, cx - aIn, y1, cz + half, tile, end, TopTile: top));
        foreach (float angle in new[] { 45f, 135f, 225f, 315f })
            list.Add(new ModelBox(cx + aIn, y0, cz - half, cx + aOut, y1, cz + half, tile, end, RotY: angle, Ox: cx, Oy: y0, Oz: cz, TopTile: top));
    }

    /// <summary>Die Quader, aus denen das Symbol einer Maschine gezeichnet wird: der Körper in Blockpixeln und die bewegten Teile in Ruhe.</summary>
    internal static IReadOnlyList<ModelBox> ProcIconShape(ushort id)
    {
        var list = new List<ModelBox>(Block(id)!);
        if (id == BlockIds.Millstone) list.AddRange(ProcMillRunner.Select(b => Lay(b, 2)));
        else foreach (var part in Driven(id)) list.AddRange(part.Boxes.Select(b => Lay(b, part.Dir)));
        return list;
    }

    /// <summary>
    /// Gefülltes Achteck (Abstand der Seitenmitten <paramref name="a"/>) um (<paramref name="cx"/>, <paramref name="cz"/>) aus vier
    /// Kästen, die sich in der Mitte kreuzen: zwei gerade und dieselben um 45 Grad gedreht. Die Seiten zeigen <paramref name="tile"/>.
    /// </summary>
    private static void ProcOctagon(List<ModelBox> list, float cx, float cz, float y0, float y1, float a, int tile, int end, int top)
    {
        float t = a * 0.41421356f;
        list.Add(new ModelBox(cx - a, y0, cz - t, cx + a, y1, cz + t, tile, end, TopTile: top));
        list.Add(new ModelBox(cx - t, y0, cz - a, cx + t, y1, cz + a, tile, end, TopTile: top));
        list.Add(new ModelBox(cx - a, y0, cz - t, cx + a, y1, cz + t, tile, end, RotY: 45, Ox: cx, Oy: y0, Oz: cz, TopTile: top));
        list.Add(new ModelBox(cx - t, y0, cz - a, cx + t, y1, cz + a, tile, end, RotY: 45, Ox: cx, Oy: y0, Oz: cz, TopTile: top));
    }

    // ---------------- Handmühle ----------------

    /// <summary>
    /// Fester Teil der Handmühle in Blockpixeln: Grundbrett, Bottich aus Dauben mit zwei Eisenreifen und Bodenstein, hinten das Gestell
    /// mit dem Rumpf und dem Schuh über dem Auge, vorn die Mehlrinne mit dem Ausguss. Mitte (8, 8); der Läufer dreht darin.
    /// </summary>
    private static readonly ModelBox[] ProcMillBase = BuildProcMillBase();

    private static ModelBox[] BuildProcMillBase()
    {
        int timber = BlockRegistry.TileRotorTimber, timberUp = BlockRegistry.TileRotorTimberUp, end = BlockRegistry.TileRotorTimberEnd;
        int wrought = BlockRegistry.TileRotorWrought;
        var list = new List<ModelBox> { new(0.4f, 0, 0.4f, 15.6f, 1.2f, 15.6f, BlockRegistry.TilePlanks) };
        // Bottich: Dauben, oben mit hellerem Rand, darum zwei Eisenreifen
        ProcRing(list, 8, 8, 1.2f, 6, 4.7f, 5.4f, timberUp, end, timber);
        ProcRing(list, 8, 8, 2, 2.8f, 5.4f, 5.65f, wrought, wrought, wrought);
        ProcRing(list, 8, 8, 4.3f, 5.1f, 5.4f, 5.65f, wrought, wrought, wrought);
        // Bodenstein, nur als Ring zwischen Läufer und Wand zu sehen
        ProcOctagon(list, 8, 8, 1.2f, 4, 4.5f, BlockRegistry.TileQuernStone, BlockRegistry.TileQuernStone, BlockRegistry.TileQuernStone);
        // Gestell hinten: zwei Pfosten, Querbalken, darauf der Rumpf aus drei Lagen mit Eisenband und Kornfüllung
        list.Add(ProcPost(3.6f, 1.2f, 1, 4.8f, 9, 2.2f));
        list.Add(ProcPost(11.2f, 1.2f, 1, 12.4f, 9, 2.2f));
        list.Add(ProcBeamX(3.4f, 9, 0.8f, 12.6f, 9.8f, 2.4f));
        list.Add(new ModelBox(5.4f, 9.8f, 1.5f, 10.6f, 10.8f, 5.5f, timber, end, TopTile: timber));
        list.Add(new ModelBox(4.7f, 10.8f, 1.2f, 11.3f, 11.9f, 5.9f, timber, end, TopTile: timber));
        list.Add(new ModelBox(4.2f, 11.9f, 0.9f, 11.8f, 12.9f, 6.3f, timber, end, TopTile: BlockRegistry.TileQuernGrain));
        list.Add(new ModelBox(4.5f, 11.3f, 1, 11.5f, 11.8f, 6.1f, wrought, TopTile: wrought));
        list.Add(ProcBeamZ(7, 8.9f, 5, 9, 9.8f, 6.9f)); // Schuh über dem Auge
        // Mehlrinne vorn mit Ausguss durch die Wand
        list.Add(ProcBeamX(3.4f, 1.2f, 15.5f, 12.6f, 1.9f, 16));
        list.Add(ProcBeamZ(3.4f, 1.2f, 13.65f, 3.8f, 1.9f, 15.5f));
        list.Add(ProcBeamZ(12.2f, 1.2f, 13.65f, 12.6f, 1.9f, 15.5f));
        list.Add(ProcBeamZ(7.2f, 3.3f, 12.8f, 8.8f, 4, 14.7f));
        return [.. list];
    }

    /// <summary>
    /// Läufer der Handmühle (Z zeigt nach oben, Pixel 0 = Blockmitte, Stein 4,15 bis 6,95 Pixel hoch): sechs gedrehte Streifen, rund mit
    /// zwölf Seiten, oben das Auge mit Kranz, dunklem Grund und Eisenkreuz, seitlich die Kurbelstange mit stehendem Griff.
    /// </summary>
    private static readonly ModelBox[] ProcMillRunner = BuildProcMillRunner();

    private static ModelBox[] BuildProcMillRunner()
    {
        int top = BlockRegistry.TileProcRunnerTop, edge = BlockRegistry.TileProcStoneEdge, iron = BlockRegistry.TileOvIron;
        var list = new List<ModelBox>();
        // Zwölfeck aus sechs Streifen, je 30 Grad weitergedreht
        foreach (float angle in new[] { 0f, 30f, 60f, 90f, 120f, 150f })
            list.Add(new ModelBox(-4.2f, -1.125f, -3.85f, 4.2f, 1.125f, -1.05f, top, edge, RotZ: angle, TopTile: edge));
        // Auge: Kranz, dunkler Grund, Eisenkreuz (Rynd)
        list.Add(new ModelBox(-2.3f, -2.3f, -1.05f, 2.3f, -1.7f, -0.35f, edge, TopTile: edge));
        list.Add(new ModelBox(-2.3f, 1.7f, -1.05f, 2.3f, 2.3f, -0.35f, edge, TopTile: edge));
        list.Add(new ModelBox(-2.3f, -1.7f, -1.05f, -1.7f, 1.7f, -0.35f, edge, TopTile: edge));
        list.Add(new ModelBox(1.7f, -1.7f, -1.05f, 2.3f, 1.7f, -0.35f, edge, TopTile: edge));
        list.Add(new ModelBox(-1.7f, -1.7f, -1.15f, 1.7f, 1.7f, -0.95f, BlockRegistry.TileOvSoot));
        list.Add(new ModelBox(-1.7f, -0.35f, -0.95f, 1.7f, 0.35f, -0.55f, iron));
        // Kurbelstange im Stein, darauf der Griff
        list.Add(new ModelBox(2.4f, -0.45f, -1.85f, 6.4f, 0.45f, -1.15f, BlockRegistry.TileRotorTimber, BlockRegistry.TileRotorTimberEnd));
        list.Add(new ModelBox(5.3f, -0.55f, -1.15f, 6.3f, 0.55f, 0.4f, BlockRegistry.TileRotorTimber, BlockRegistry.TileRotorTimberEnd,
            TopTile: BlockRegistry.TileRotorTimberUp));
        list.Add(new ModelBox(5.1f, -0.65f, -1.95f, 5.4f, 0.65f, -1.0f, iron));
        return [.. list];
    }

    /// <summary>Spindel von oben in das Kreuz; nur zu sehen, wenn darüber eine Achse ankommt.</summary>
    private static readonly ModelBox[] ProcMillSpindle =
    [
        new(-0.9f, -0.9f, -0.6f, 0.9f, 0.9f, 8, BlockRegistry.TileAxle, BlockRegistry.TileLogTop),
        new(-1.3f, -1.3f, -0.6f, 1.3f, 1.3f, 0.2f, BlockRegistry.TileOvIron),
    ];

    // ---------------- Sägewerk ----------------

    /// <summary>
    /// Körper des Sägewerks im lokalen Rahmen: vier Pfosten mit Seitenriegeln und hinterem Querbalken, Tisch mit Schlitz für das Blatt,
    /// unten Streben und der Antriebskasten, auf dem Tisch rechts der Stamm, links die frischen Bretter, am Boden das Sägemehl.
    /// Hinten (Z über 4,5) bleibt der Platz für den Wellenstummel frei.
    /// </summary>
    private static IReadOnlyList<ModelBox> ProcSawmillBody()
    {
        int planks = BlockRegistry.TilePlanks, fresh = BlockRegistry.TileProcFresh, log = BlockRegistry.TileLogSide, logEnd = BlockRegistry.TileLogTop;
        var list = new List<ModelBox>();
        foreach (float x in new[] { -7f, 5.6f })
        foreach (float z in new[] { -7f, 3.1f })
            list.Add(ProcPost(x, -8, z, x + 1.4f, 5.8f, z + 1.4f));
        list.Add(ProcBeamZ(-7, 4.6f, -5.6f, -5.6f, 5.8f, 3.1f)); // Seitenriegel
        list.Add(ProcBeamZ(5.6f, 4.6f, -5.6f, 7, 5.8f, 3.1f));
        list.Add(ProcBeamX(-5.6f, 4.6f, 3.1f, -1.3f, 5.8f, 4.5f)); // hinten, mit Lücke für das Blatt
        list.Add(ProcBeamX(1.3f, 4.6f, 3.1f, 5.6f, 5.8f, 4.5f));
        list.Add(ProcBeamX(-5.6f, -4.4f, -6.8f, 5.6f, -3.2f, -5.8f)); // Streben unten
        list.Add(ProcBeamX(-5.6f, -4.4f, 3.2f, -2.7f, -3.2f, 4.4f));
        list.Add(ProcBeamX(2.7f, -4.4f, 3.2f, 5.6f, -3.2f, 4.4f));
        list.Add(ProcBeamZ(-6.8f, -4.4f, -5.6f, -5.8f, -3.2f, 3.1f));
        list.Add(ProcBeamZ(5.8f, -4.4f, -5.6f, 6.8f, -3.2f, 3.1f));
        // Tisch in zwei Hälften, dazwischen der Schlitz, eingefasst von Eisenleisten
        list.Add(new ModelBox(-5.6f, 1, -7, -1.1f, 3, 4.5f, planks));
        list.Add(new ModelBox(1.1f, 1, -7, 5.6f, 3, 4.5f, planks));
        list.Add(ProcIron(-1.7f, 3, -6, -1.1f, 3.35f, 3.8f));
        list.Add(ProcIron(1.1f, 3, -6, 1.7f, 3.35f, 3.8f));
        // Antriebskasten unten hinten mit Messingschild
        list.Add(ProcIron(-2.6f, -6.2f, 1, 2.6f, -2.2f, 4.5f));
        list.Add(new ModelBox(-1.5f, -5, 0.7f, 1.5f, -2.6f, 1, BlockRegistry.TileBrass));
        // Stamm rechts auf dem Tisch: Achteck aus zwei Kästen und denselben, um 45 Grad gedreht
        list.Add(new ModelBox(1.8f, 4.113f, -5, 5.6f, 5.687f, 2.2f, log, logEnd));
        list.Add(new ModelBox(2.913f, 3, -5, 4.487f, 6.8f, 2.2f, log, logEnd));
        list.Add(new ModelBox(1.8f, 4.113f, -5, 5.6f, 5.687f, 2.2f, log, logEnd, RotZ: 45, Ox: 3.7f, Oy: 4.9f));
        list.Add(new ModelBox(2.913f, 3, -5, 4.487f, 6.8f, 2.2f, log, logEnd, RotZ: 45, Ox: 3.7f, Oy: 4.9f));
        // frisch gesägte Bretter links
        list.Add(new ModelBox(-5.2f, 3, -4.6f, -1.9f, 3.8f, 2.6f, fresh, TopTile: fresh));
        list.Add(new ModelBox(-5, 3.8f, -4.9f, -2.1f, 4.6f, 2.3f, fresh, TopTile: fresh));
        list.Add(new ModelBox(-5.1f, 4.6f, -4.4f, -2.2f, 5.4f, 2.5f, fresh, TopTile: fresh));
        // Sägemehl unter dem Blatt
        list.Add(new ModelBox(-2.8f, -8, -3.8f, 2.8f, -7.2f, 1.4f, BlockRegistry.TileProcSawdust));
        list.Add(new ModelBox(-1.8f, -7.2f, -2.9f, 1.8f, -6.6f, 0.6f, BlockRegistry.TileProcSawdust));
        list.Add(new ModelBox(-0.8f, -6.6f, -2, 0.8f, -6.2f, -0.2f, BlockRegistry.TileProcSawdust));
        list.Add(new ModelBox(-3.8f, 3, -6.6f, -1.6f, 3.35f, -5.2f, BlockRegistry.TileProcSawdust)); // und was auf dem Tisch liegen blieb
        list.Add(new ModelBox(2.1f, 3, -6.5f, 4.3f, 3.35f, -5.3f, BlockRegistry.TileProcSawdust));
        return list;
    }

    /// <summary>
    /// Sägeblatt (bewegt, dreimal so schnell wie die Welle um die X-Achse): drei gedrehte Quadrate ergeben zwölf spitze Zähne, beidseitig
    /// Flansche und die Welle durch den Schlitz.
    /// </summary>
    private static DrivenPart ProcSawBlade(int dir)
    {
        (float X, float Y, float Z) c = (0, 2, -1);
        int steel = BlockRegistry.TileProcSteel, iron = BlockRegistry.TileOvIron;
        var blade = new List<ModelBox>();
        foreach (float angle in new[] { 0f, 30f, 60f })
            blade.Add(new ModelBox(-0.4f, c.Y - 3.9f, c.Z - 3.9f, 0.4f, c.Y + 3.9f, c.Z + 3.9f, steel, RotX: angle, Oy: c.Y, Oz: c.Z));
        foreach (float angle in new[] { 0f, 45f })
        {
            blade.Add(new ModelBox(0.4f, c.Y - 1.8f, c.Z - 1.8f, 1, c.Y + 1.8f, c.Z + 1.8f, iron, RotX: angle, Oy: c.Y, Oz: c.Z));
            blade.Add(new ModelBox(-1, c.Y - 1.8f, c.Z - 1.8f, -0.4f, c.Y + 1.8f, c.Z + 1.8f, iron, RotX: angle, Oy: c.Y, Oz: c.Z));
        }
        blade.Add(new ModelBox(-1.1f, c.Y - 0.6f, c.Z - 0.6f, 1.1f, c.Y + 0.6f, c.Z + 0.6f, BlockRegistry.TileAxle, BlockRegistry.TileLogTop));
        return new DrivenPart(blade, dir, DriveKind.Spin, (1, 0, 0), c, Ratio: 3);
    }

    // ---------------- Drahtzieherei ----------------

    /// <summary>
    /// Körper der Drahtzieherei im lokalen Rahmen: Ziehbank aus Bohlen, hinten das Eisengetriebe mit Messingschild und dem Galgen für die
    /// Trommelachse, rechts auf dem Bock das Zieheisen mit drei Löchern (Lücken zwischen den Kästen), der Draht und eine Zange.
    /// </summary>
    private static IReadOnlyList<ModelBox> ProcWireBody()
    {
        int iron = BlockRegistry.TileOvIron, copper = BlockRegistry.TileProcWire;
        var list = new List<ModelBox>
        {
            new(-7, -8, -7, 7, -6.4f, 4.5f, BlockRegistry.TileRotorTimber, BlockRegistry.TileRotorTimberEnd, TopTile: BlockRegistry.TileRotorTimber),
            ProcBeamZ(-7, -6.4f, -7, -6.2f, -5.6f, 4.5f), // Randleisten
            ProcBeamZ(6.2f, -6.4f, -7, 7, -5.6f, 4.5f),
            ProcIron(-3.2f, -6.4f, 2.8f, 3.2f, 2.4f, 4.5f),     // Getriebe
            ProcBeamX(-3.6f, 2.4f, 2.6f, 3.6f, 3.2f, 4.5f),
            new(-1.4f, -4.6f, 2.5f, 1.4f, -1.8f, 2.8f, BlockRegistry.TileBrass),
            ProcBeamZ(-1.9f, 2.6f, -2.4f, -0.1f, 3.4f, 2.6f),    // Galgen über der Trommelachse
            ProcBeamZ(3.6f, -6.4f, -7, 6.2f, -3, -3.2f),         // Bock
            // Zieheisen: Platte quer zum Draht, drei Löcher von groß nach klein, dazwischen Stege
            ProcIron(4.2f, 0.5f, -7, 5.4f, 2.4f, -3.1f),
            ProcIron(4.2f, -3, -7, 5.4f, -0.5f, -3.1f),
            ProcIron(4.2f, -0.5f, -7, 5.4f, 0.5f, -6.6f),
            ProcIron(4.2f, -0.5f, -5.4f, 5.4f, 0.5f, -5.1f),
            ProcIron(4.2f, -0.5f, -4.3f, 5.4f, 0.5f, -4),
            ProcIron(4.2f, -0.5f, -3.5f, 5.4f, 0.5f, -3.1f),
            new(-1, -0.2f, -3.95f, 6.8f, 0.2f, -3.55f, copper),  // Draht von der Trommel durch das kleinste Loch
            // Zange auf der Bank
            new(3.6f, -6.4f, -0.3f, 6.8f, -5.9f, 0.3f, iron, RotY: 14, Ox: 5.2f, Oz: 0),
            new(3.6f, -6.4f, -0.3f, 6.8f, -5.9f, 0.3f, iron, RotY: -14, Ox: 5.2f, Oz: 0),
            new(3.3f, -6.4f, -0.55f, 3.9f, -5.9f, 0.55f, iron),
        };
        return list;
    }

    /// <summary>
    /// Ziehtrommel (bewegt, halb so schnell wie die Welle um die senkrechte Achse): Achse, zwei Scheiben und der Kern, jeweils ein Achteck,
    /// mit dem aufgewickelten Kupferdraht.
    /// </summary>
    private static DrivenPart ProcWireDrum(int dir)
    {
        (float X, float Y, float Z) c = (-1, 0, -1.5f);
        var drum = new List<ModelBox> { new(c.X - 0.7f, -6.4f, c.Z - 0.7f, c.X + 0.7f, 2.6f, c.Z + 0.7f, BlockRegistry.TileAxle, BlockRegistry.TileLogTop) };
        int timber = BlockRegistry.TileRotorTimber, wire = BlockRegistry.TileProcWire;
        ProcOctagon(drum, c.X, c.Z, -5.6f, -4.8f, 3.1f, timber, timber, timber); // untere Scheibe
        ProcOctagon(drum, c.X, c.Z, 0.6f, 1.4f, 3.1f, timber, timber, timber);   // obere Scheibe
        ProcOctagon(drum, c.X, c.Z, -4.8f, 0.6f, 2.4f, wire, wire, wire);        // Kern mit dem Draht
        return new DrivenPart(drum, dir, DriveKind.Spin, (0, 1, 0), c, Ratio: 0.5f);
    }
}

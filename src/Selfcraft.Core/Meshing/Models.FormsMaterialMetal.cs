using MfMetal = Selfcraft.Core.Items.Metal;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Metall und Werkzeugteile als Körper (siehe <c>Models.FormsMaterial.cs</c>): Barren, Bleche, Schmiedestücke, Draht, Zahnräder, Rohr, Pfeilspitzen,
/// Klingen und Köpfe aus Stein, Kettenringe, Plättchen, Bandverbinder und Karren. Die Metalle zeigen die Flächen ihrer Werkzeuge, die helleren
/// Kanten und Spitzen die ihrer Schneiden.
/// </summary>
public static partial class Models
{
    // ---------------- Barren, Bleche, Schmiedestücke ----------------

    /// <summary>
    /// Barren nach Vintage Story: ein flaches, trapezförmiges Stück, unten breit und oben schmal in drei Stufen, die Oberseite blank, in der Mitte die
    /// Gussnaht als schmaler Grat. Liegt in X-Richtung, die lange Seite zeigt nach vorn.
    /// </summary>
    private static List<ModelBox> MfIngot(int surface, int edge) =>
    [
        MfB(0, 0, 0, 12, 1.3f, 5.6f, surface, top: surface),
        MfB(0.5f, 1.3f, 0.55f, 11.5f, 2.3f, 5.05f, surface, top: surface),
        MfB(1.1f, 2.3f, 1.15f, 10.9f, 3.1f, 4.45f, surface, top: edge),
        MfB(2.4f, 3.1f, 2.5f, 9.6f, 3.6f, 3.1f, edge, top: edge),
    ];

    /// <summary>Roheisen: eine Massel aus dem Sandbett, länger und rundlicher, rau, mit dem Rest des Gusszapfens und Blasen obenauf.</summary>
    private static List<ModelBox> MfPigIron()
    {
        int t = MfTile(MaterialFormParts.PigIron);
        return
        [
            MfB(0, 0, 0, 13, 1.2f, 4.2f, t, top: t),
            MfB(0.4f, 1.2f, 0.4f, 12.6f, 2.3f, 3.8f, t, top: t),
            MfB(1, 2.3f, 0.9f, 12, 3.1f, 3.3f, t, top: t),
            MfB(13, 0.1f, 1.2f, 14.4f, 1.5f, 3, t),   // der Zapfen vom Einguss
            MfB(3.0f, 3.1f, 1.4f, 4.4f, 3.7f, 2.6f, t),
            MfB(7.2f, 3.1f, 1.1f, 9.1f, 3.6f, 2.5f, t),
            MfB(10.2f, 3.1f, 1.6f, 11.2f, 3.8f, 2.7f, t),
        ];
    }

    /// <summary>Blasenstahl: ein Stab aus dem Zementierofen, die Haut mit Blasen übersät (kleine, aufgeworfene Würfel, einige schief).</summary>
    private static List<ModelBox> MfBlisterBar()
    {
        int t = MfTile(MaterialFormParts.Blister);
        var list = new List<ModelBox>
        {
            MfB(0, 0, 0, 11.5f, 1.4f, 5, t, top: t),
            MfB(0.4f, 1.4f, 0.4f, 11.1f, 2.5f, 4.6f, t, top: t),
            MfB(0.9f, 2.5f, 0.9f, 10.6f, 3.3f, 4.1f, t, top: t),
        };
        (float X, float Z, float S, float Turn)[] blisters = [(2.0f, 1.6f, 1.2f, 20), (4.6f, 2.8f, 1.5f, 0), (7.2f, 1.5f, 1.1f, 35), (9.0f, 3.0f, 1.3f, 10), (5.8f, 1.4f, 0.9f, 25), (3.2f, 3.4f, 0.9f, 0)];
        foreach (var (x, z, s, turn) in blisters)
            list.Add(MfR(x, 3.2f, z, x + s, 3.2f + s * 0.8f, z + s, t, 0, turn, 0, x + s / 2, 3.2f, z + s / 2));
        list.Add(MfB(11.5f, 0.3f, 1.4f, 12.3f, 1.6f, 3.4f, t)); // abgebrochenes Ende
        return list;
    }

    /// <summary>
    /// Blech: eine große, dünne Tafel, die von vorn gesehen wird; leicht gewellt (drei Streifen mit versetzter Tiefe wie getriebenes Blech), vorn drei Nieten,
    /// dahinter eine zweite, schiefe Tafel, damit man die Lagen sieht.
    /// </summary>
    private static List<ModelBox> MfPlate(int surface, int edge) =>
    [
        MfR(0.4f, 0.3f, -1.5f, 11.4f, 9.4f, -0.6f, surface, 0, 0, -5, 5.9f, 4.8f, -1, edge, edge),
        MfB(0, 0, 0, 3.7f, 9, 0.9f, surface, edge, edge),
        MfB(3.7f, 0, 0.35f, 7.4f, 9, 1.25f, surface, edge, edge),
        MfB(7.4f, 0, 0.1f, 11, 9, 1, surface, edge, edge),
        MfB(0.7f, 0.7f, 0.9f, 1.6f, 1.6f, 1.35f, edge),
        MfB(0.7f, 7.4f, 0.9f, 1.6f, 8.3f, 1.35f, edge),
        MfB(9.4f, 4, 1, 10.3f, 4.9f, 1.45f, edge),
    ];

    /// <summary>
    /// Schmiedestück: unfertig, ein dicker, vierkantiger Kopf, ein Hals, ein flach geschlagener Körper und eine abgestufte Spitze, an der man die Hammerschläge
    /// sieht; die breite Seite zeigt nach vorn.
    /// </summary>
    private static List<ModelBox> MfWorkPiece(int surface, int edge) =>
    [
        MfB(0, 0.2f, 0.2f, 3.6f, 3.8f, 3.8f, surface, top: surface),
        MfB(3.6f, 0.7f, 0.7f, 5, 3.3f, 3.3f, surface),
        MfB(5, 0, 1.1f, 9.4f, 4, 2.9f, surface, top: edge),
        MfB(9.4f, 0.4f, 1.3f, 11.4f, 3.6f, 2.7f, edge, top: edge),
        MfB(11.4f, 0.9f, 1.55f, 12.8f, 3.1f, 2.45f, edge),
        MfB(12.8f, 1.4f, 1.7f, 13.8f, 2.6f, 2.3f, edge),
    ];

    // ---------------- Draht, Zahnräder, Rohr ----------------

    /// <summary>
    /// Kupferdraht: eine Spule, zwei Lagen Windungen als Achteck (die zweite um eine halbe Ecke gedreht), mit einer Schnur über dem Oberteil festgebunden und dem
    /// losen Ende, das rechts herausragt und abknickt.
    /// </summary>
    private static List<ModelBox> MfWireCoil()
    {
        int wire = MfTile(MaterialFormParts.WireCopper), cord = BlockRegistry.TileToolCord;
        var list = new List<ModelBox>();
        MfRing(list, 0, 0, 0, 2.1f, 3.1f, 5, wire);
        MfRing(list, 0, 0, 2.1f, 4.2f, 3.1f, 4.9f, wire, 22.5f);
        list.Add(MfB(-0.8f, 2.9f, -0.3f, 0.8f, 5.3f, 4.5f, cord)); // die Schnur um die Spule
        list.Add(MfB(4.7f, -0.9f, 3.0f, 8.6f, -0.1f, 3.8f, wire));  // das lose Ende
        list.Add(MfB(8.6f, -3.8f, 3.0f, 9.4f, -0.1f, 3.8f, wire));
        return list;
    }

    /// <summary>Zahnrad aus Holz: eine achteckige Scheibe mit acht Zähnen, vorn eine Nabe mit Achsloch.</summary>
    private static List<ModelBox> MfWoodGear()
    {
        int wood = BlockRegistry.TileToolWood, end = BlockRegistry.TileWoodEnd;
        var list = new List<ModelBox>();
        MfDisc(list, 0, 0, 0, 2.2f, 3.7f, wood);
        for (int k = 0; k < 8; k++)
            list.Add(MfR(-0.95f, 3.4f, 0, 0.95f, 5.3f, 2.2f, wood, 0, 0, k * 45, 0, 0, 1.1f));
        list.Add(MfB(-1.4f, -1.4f, 2.2f, 1.4f, 1.4f, 3.0f, end));
        list.Add(MfB(-0.6f, -0.6f, 3.0f, 0.6f, 0.6f, 3.5f, MfTile(MaterialFormParts.DarkHole)));
        return list;
    }

    /// <summary>Gusseisenzahnrad: ein Kranz mit zwölf Zähnen, vier Speichen in zwei Balken, dazwischen offen, und eine dicke Nabe.</summary>
    private static List<ModelBox> MfCastGear()
    {
        int iron = MfTile(MaterialFormParts.CastIron);
        var list = new List<ModelBox>();
        MfRing(list, 0, 0, 0, 2.2f, 3.8f, 5, iron);
        list.Add(MfB(-0.55f, -4, 0.35f, 0.55f, 4, 1.85f, iron));
        list.Add(MfB(-4, -0.55f, 0.3f, 4, 0.55f, 1.8f, iron));
        MfDisc(list, 0, 0, 0, 2.9f, 1.7f, iron);
        for (int k = 0; k < 12; k++)
            list.Add(MfR(-0.8f, 4.6f, 0, 0.8f, 6.3f, 2.2f, iron, 0, 0, k * 30, 0, 0, 1.1f));
        list.Add(MfB(-0.65f, -0.65f, 2.9f, 0.65f, 0.65f, 3.4f, MfTile(MaterialFormParts.DarkHole)));
        return list;
    }

    /// <summary>Gusseisenrohr: ein kurzes, hohles Achteckrohr mit Flanschring an beiden Enden, liegt in X-Richtung, offen an den Enden.</summary>
    private static List<ModelBox> MfCastPipe()
    {
        int iron = MfTile(MaterialFormParts.CastIron);
        var list = new List<ModelBox>();
        MfTubeX(list, 0.6f, 13.4f, 0, 0, 2.7f, 3.5f, iron);
        MfTubeX(list, 0, 1.5f, 0, 0, 3.0f, 4.3f, iron);
        MfTubeX(list, 12.5f, 14, 0, 0, 3.0f, 4.3f, iron);
        return list;
    }

    // ---------------- Pfeilspitzen ----------------

    /// <summary>
    /// Pfeilspitze aus Metall in der Art ihres Metalls (wie am Pfeil, nur größer): Kupfer ein flaches Blatt, Bronze gegossen mit Tülle, Mittelrippe und
    /// Flügeln, Eisen ein vierkantiger Dorn, Stahl ein schmales Blatt mit langen Widerhaken. Die Spitze zeigt schräg nach rechts oben.
    /// </summary>
    private static List<ModelBox> MfMetalArrowhead(ToolStyle style, int s, int e)
    {
        var list = new List<ModelBox>();
        switch (style)
        {
            case ToolStyle.Cast:
                list.Add(MfB(-0.9f, 0, -0.9f, 0.9f, 2.6f, 0.9f, s));
                list.Add(MfB(-1.1f, 1.8f, -1.1f, 1.1f, 2.3f, 1.1f, s));
                list.Add(MfB(-0.6f, 2.6f, -0.6f, 0.6f, 8.4f, 0.6f, s));
                list.Add(MfB(-2.7f, 3.0f, -0.22f, -0.6f, 5.6f, 0.22f, e));
                list.Add(MfB(0.6f, 3.0f, -0.22f, 2.7f, 5.6f, 0.22f, e));
                list.Add(MfB(-1.9f, 5.6f, -0.22f, -0.6f, 7.0f, 0.22f, e));
                list.Add(MfB(0.6f, 5.6f, -0.22f, 1.9f, 7.0f, 0.22f, e));
                list.Add(MfB(-0.3f, 8.4f, -0.3f, 0.3f, 9.6f, 0.3f, e));
                break;
            case ToolStyle.Forged:
                list.Add(MfB(-0.7f, 0, -0.7f, 0.7f, 2.0f, 0.7f, s));
                list.Add(MfB(-1.0f, 2.0f, -1.0f, 1.0f, 3.2f, 1.0f, s));
                list.Add(MfB(-0.75f, 3.2f, -0.75f, 0.75f, 6.0f, 0.75f, s));
                list.Add(MfB(-0.55f, 6.0f, -0.55f, 0.55f, 8.0f, 0.55f, e));
                list.Add(MfB(-0.35f, 8.0f, -0.35f, 0.35f, 9.4f, 0.35f, e));
                list.Add(MfB(-0.2f, 9.4f, -0.2f, 0.2f, 10.2f, 0.2f, e));
                break;
            case ToolStyle.Refined:
                list.Add(MfB(-0.6f, 0, -0.6f, 0.6f, 2.0f, 0.6f, s));
                list.Add(MfB(-0.4f, 2.0f, -0.4f, 0.4f, 8.6f, 0.4f, s));
                (float Y0, float Y1, float Hw, float Ht)[] rows = [(2.0f, 3.5f, 0.9f, 0.25f), (3.5f, 5.5f, 1.3f, 0.28f), (5.5f, 7.0f, 1.0f, 0.25f), (7.0f, 8.4f, 0.6f, 0.22f), (8.4f, 9.2f, 0.25f, 0.2f)];
                foreach (var r in rows) list.Add(MfB(-r.Hw, r.Y0, -r.Ht, r.Hw, r.Y1, r.Ht, e));
                list.Add(MfB(-2.0f, 2.6f, -0.2f, -1.1f, 4.2f, 0.2f, e));
                list.Add(MfB(1.1f, 2.6f, -0.2f, 2.0f, 4.2f, 0.2f, e));
                break;
            default: // Kupfer: flach, ein Blatt mit kurzer Angel
                list.Add(MfB(-0.45f, 0, -0.45f, 0.45f, 2.2f, 0.45f, s));
                list.Add(MfB(-0.5f, 2.2f, -0.5f, 0.5f, 8.6f, 0.5f, s));
                (float Y0, float Y1, float Hw, float Ht)[] leaf = [(2.2f, 3.4f, 1.5f, 0.3f), (3.4f, 5.0f, 2.7f, 0.34f), (5.0f, 6.4f, 2.3f, 0.34f), (6.4f, 7.6f, 1.6f, 0.3f), (7.6f, 8.6f, 0.9f, 0.26f), (8.6f, 9.2f, 0.4f, 0.2f)];
                foreach (var r in leaf) list.Add(MfB(-r.Hw, r.Y0, -r.Ht, r.Hw, r.Y1, r.Ht, e));
                break;
        }
        MfTurn(list, 0, 0, 0, -32, 0, 4.5f, 0);
        return list;
    }

    /// <summary>Pfeilspitze aus Feuerstein oder Stein: ein geklopftes Blatt mit Angel, an den Rändern gezackt, die Spitze zeigt schräg nach rechts oben.</summary>
    private static List<ModelBox> MfKnappedArrowhead(bool ground)
    {
        int head = ground ? BlockRegistry.TileToolStone : BlockRegistry.TileToolFlint, edge = ground ? BlockRegistry.TileToolEdge0 + 1 : BlockRegistry.TileToolEdge0;
        var list = new List<ModelBox> { MfB(-0.6f, 0, -0.4f, 0.6f, 2.4f, 0.4f, head) };
        MfFlake(list, 2.4f, 3.6f, -1.5f, 1.3f, 0.55f, head, edge);
        MfFlake(list, 3.6f, 5.2f, -2.5f, 2.3f, 0.6f, head, edge);
        MfFlake(list, 5.2f, 6.8f, -2.2f, 2.4f, 0.6f, head, edge);
        MfFlake(list, 6.8f, 8.2f, -1.4f, 1.5f, 0.5f, head, edge);
        MfFlake(list, 8.2f, 9.2f, -0.6f, 0.7f, 0.4f, head, edge);
        list.Add(MfB(-0.3f, 9.2f, -0.28f, 0.3f, 10.0f, 0.28f, edge));
        MfTurn(list, 0, 0, 0, -32, 0, 4.5f, 0);
        return list;
    }

    /// <summary>Eine Lage eines geklopften Blattes: der dickere Kern in der Mitte, links und rechts die dünne, hellere Schneide (wie bei den Steinwerkzeugen).</summary>
    private static void MfFlake(List<ModelBox> list, float y0, float y1, float left, float right, float thick, int head, int edge)
    {
        const float rim = 0.55f;
        thick = MathF.Max(thick, 0.35f);
        if (right - left <= 2 * rim) { list.Add(MfB(left, y0, -thick * 0.6f, right, y1, thick * 0.6f, edge)); return; }
        float a = y1 - y0 < 1.2f ? 0 : 0.1f, b = y1 - y0 < 1.2f ? 0 : 0.25f; // bei kurzen Lagen reicht die Schneide über die ganze Höhe
        list.Add(MfB(left + rim, y0, -thick, right - rim, y1, thick, head));
        list.Add(MfB(left, y0 + a, -thick * 0.6f, left + rim, y1 - b, thick * 0.6f, edge));
        list.Add(MfB(right - rim, y0 + b, -thick * 0.6f, right, y1 - a, thick * 0.6f, edge));
    }

    // ---------------- Klingen und Köpfe aus Stein ----------------

    /// <summary>
    /// Die fünf Teile aus Feuerstein oder geschliffenem Stein (Klinge, Beilkopf, Schaufelblatt, Hackenblatt, Speerspitze) in Lagen von unten nach oben:
    /// (von, bis, links, rechts, halbe Dicke). Wie die Umrisse der Vorlagen im Bild, nur mit Dicke: in der Mitte am dicksten, zur Schneide hin dünn.
    /// </summary>
    private static readonly (float Y0, float Y1, float L, float R, float T)[][] MfHeadRows =
    [
        [ // Klinge: lang und schmal, unten die Angel, in der Mitte am breitesten
            (0, 1.5f, -0.9f, 0.9f, 0.5f), (1.5f, 3.0f, -1.4f, 1.4f, 0.7f), (3.0f, 5.0f, -1.9f, 1.7f, 0.8f), (5.0f, 7.0f, -2.0f, 1.9f, 0.8f),
            (7.0f, 9.0f, -1.7f, 1.5f, 0.7f), (9.0f, 10.5f, -1.1f, 1.0f, 0.55f), (10.5f, 11.5f, -0.55f, 0.5f, 0.4f), (11.5f, 12.1f, -0.2f, 0.2f, 0.3f),
        ],
        [ // Beilkopf: unten der stumpfe Nacken, nach oben breiter, oben die Schneide
            (0, 1.5f, -1.4f, 1.4f, 1.2f), (1.5f, 3.5f, -1.9f, 1.9f, 1.7f), (3.5f, 5.5f, -2.6f, 2.6f, 1.9f), (5.5f, 7.5f, -3.4f, 3.4f, 1.5f),
            (7.5f, 9.5f, -4.2f, 4.2f, 1.0f), (9.5f, 10.5f, -4.6f, 4.6f, 0.55f), (10.5f, 11.1f, -4.5f, 4.5f, 0.3f),
        ],
        [ // Schaufelblatt: oben die schmale Angel, darunter das breite, flache Blatt
            (0, 0.6f, -1.6f, 1.6f, 0.4f), (0.6f, 1.6f, -2.8f, 2.8f, 0.5f), (1.6f, 3.1f, -3.8f, 3.8f, 0.65f), (3.1f, 5.1f, -4.4f, 4.4f, 0.8f),
            (5.1f, 7.1f, -4.2f, 4.2f, 0.9f), (7.1f, 9.1f, -3.6f, 3.6f, 0.9f), (9.1f, 11.1f, -1.1f, 1.1f, 0.8f),
        ],
        [ // Hackenblatt: die Angel nach oben, unten das breite, kurze Blatt quer dazu
            (0, 0.7f, -3.4f, 3.4f, 0.4f), (0.7f, 1.5f, -4.4f, 4.4f, 0.6f), (1.5f, 3.5f, -5.4f, 5.4f, 0.9f), (3.5f, 6.0f, -4.8f, 4.8f, 1.0f),
            (6.0f, 8.5f, -0.9f, 0.9f, 0.8f),
        ],
        [ // Speerspitze: lang, die Angel unten, die breiteste Stelle im unteren Drittel
            (0, 2.0f, -0.8f, 0.8f, 0.6f), (2.0f, 3.5f, -1.4f, 1.4f, 0.8f), (3.5f, 5.5f, -2.1f, 2.1f, 0.9f), (5.5f, 7.5f, -2.3f, 2.3f, 0.9f),
            (7.5f, 9.5f, -1.8f, 1.8f, 0.8f), (9.5f, 11.0f, -1.1f, 1.1f, 0.6f), (11.0f, 12.0f, -0.5f, 0.5f, 0.4f), (12.0f, 12.6f, -0.2f, 0.2f, 0.3f),
        ],
    ];

    private static (List<ModelBox>, float)? MfHead(int kind, bool ground)
    {
        int head = ground ? BlockRegistry.TileToolStone : BlockRegistry.TileToolFlint, edge = ground ? BlockRegistry.TileToolEdge0 + 1 : BlockRegistry.TileToolEdge0;
        int rind = ground ? head : BlockRegistry.TileCortex; // Feuerstein trägt am stumpfen Ende noch seine helle Rinde
        var rows = MfHeadRows[kind];
        var list = new List<ModelBox>();
        for (int i = 0; i < rows.Length; i++)
        {
            var (y0, y1, l, r, t) = rows[i];
            if (ground) t *= 1.25f; // geschliffen: dicker und runder
            bool butt = i == 0 && kind is 0 or 1 or 4; // Klinge, Beil und Speer: unten der Nacken
            MfFlake(list, y0, y1, l, r, t, butt ? rind : head, edge);
        }
        MfTurn(list, 0, 0, 0, kind is 0 or 4 ? -30 : -20, 0, 6, 0);
        return (list, kind switch { 0 => 12, 1 => 10, 2 => 11, 3 => 10, _ => 12.5f });
    }

    // ---------------- Kettenringe, Plättchen, Bandverbinder, Karren ----------------

    /// <summary>
    /// Kettenringe: drei ineinander gehängte Glieder (oben und unten je eins quer, in der Mitte eins von vorn), das Ganze um die Hochachse gedreht, damit man
    /// alle drei sieht. Jedes Glied ist ein Rahmen aus vier Stäben.
    /// </summary>
    private static List<ModelBox> MfChainRings(int surface)
    {
        var list = new List<ModelBox>
        {
            // das mittlere Glied in der X-Y-Ebene
            MfB(-2.6f, 1.5f, -0.55f, 2.6f, 2.6f, 0.55f, surface), MfB(-2.6f, -2.6f, -0.55f, 2.6f, -1.5f, 0.55f, surface),
            MfB(-2.6f, -1.5f, -0.55f, -1.5f, 1.5f, 0.55f, surface), MfB(1.5f, -1.5f, -0.55f, 2.6f, 1.5f, 0.55f, surface),
        };
        foreach (float y in new[] { 2.8f, -2.8f }) // die beiden quer dazu, in der Z-Y-Ebene, ein Stab greift durch das mittlere
        {
            list.Add(MfB(-0.55f, y + 1.5f, -2.6f, 0.55f, y + 2.6f, 2.6f, surface)); list.Add(MfB(-0.55f, y - 2.6f, -2.6f, 0.55f, y - 1.5f, 2.6f, surface));
            list.Add(MfB(-0.55f, y - 1.5f, -2.6f, 0.55f, y + 1.5f, -1.5f, surface)); list.Add(MfB(-0.55f, y - 1.5f, 1.5f, 0.55f, y + 1.5f, 2.6f, surface));
        }
        MfTurn(list, 0, 0, 38, 0, 0, 0, 0);
        return list;
    }

    /// <summary>Metallplättchen: fünf kleine Platten, die sich wie ein Kartenfächer aus einem Punkt unten nach oben öffnen; auf der vordersten zwei Nieten.</summary>
    private static List<ModelBox> MfPlatelets(int surface, int edge)
    {
        var list = new List<ModelBox>();
        float[] turns = [-24, -12, 0, 12, 24];
        for (int i = 0; i < 5; i++)
        {
            float z = i * 0.6f;
            list.Add(MfR(-2.5f, 0, z, 2.5f, 7, z + 0.5f, surface, 0, 0, turns[i], 0, 0, z, edge, edge));
        }
        list.Add(MfB(-1.4f, 4.4f, 2.9f, -0.5f, 5.3f, 3.5f, edge));
        list.Add(MfB(0.5f, 4.4f, 2.9f, 1.4f, 5.3f, 3.5f, edge));
        return list;
    }

    /// <summary>
    /// Bandverbinder: ein kurzes Stück Förderband zwischen zwei kleinen Rollen (Achtecke aus Eisen mit Hirnholz an den Seiten), oben und unten die Bahn
    /// aus Holzband, drei helle Leisten obenauf; von der Seite gesehen.
    /// </summary>
    private static List<ModelBox> MfBandLink()
    {
        var kind = BeltKind.Wood;
        var list = new List<ModelBox>();
        foreach (float x in new[] { -5.2f, 5.2f })
            MfDisc(list, x, 0, -3.7f, 3.7f, 3.5f, BlockRegistry.TileTransIron, BlockRegistry.TileTransCap);
        list.Add(MfB(-5.2f, 3.4f, -3.5f, 5.2f, 4.4f, 3.5f, kind.TileEdge, top: kind.TileBelt));
        list.Add(MfB(-5.2f, -4.4f, -3.5f, 5.2f, -3.4f, 3.5f, kind.TileEdge, top: kind.TileBelt));
        foreach (float x in new[] { -3.5f, 0, 3.5f })
            list.Add(MfB(x - 0.5f, 4.4f, -3.5f, x + 0.5f, 5.1f, 3.5f, kind.TileCleat, top: kind.TileCleat));
        return list;
    }

    /// <summary>
    /// Karren von der Seite wie der große (<see cref="CartBody"/>): Bretter mit Leisten, zwei Scheibenräder mit Einschubleisten auf einer
    /// Holzachse mit bronzenen Reifen, die Deichsel mit Streben und Querholz nach links.
    /// </summary>
    private static List<ModelBox> MfCart()
    {
        int planks = BlockRegistry.TilePlanks, wood = BlockRegistry.TileToolWood, end = BlockRegistry.TileWoodEnd, bronze = ToolMaterials.SurfaceTile(MfMetal.Bronze);
        var list = new List<ModelBox>
        {
            MfB(3.6f, 5.3f, 5.3f, 12.4f, 6.0f, 10.7f, planks),
            MfB(3.8f, 6.0f, 5.9f, 4.5f, 8.7f, 10.1f, planks), MfB(11.5f, 6.0f, 5.9f, 12.2f, 8.7f, 10.1f, planks), // Stirnwände
            // Deichsel mit zwei Streben und dem Querholz
            MfB(0.4f, 5.5f, 7.6f, 3.6f, 6.3f, 8.4f, wood, end), MfB(0.2f, 5.6f, 6.0f, 0.9f, 6.2f, 10.0f, wood, end),
            MfB(7.55f, 3.95f, 3.1f, 8.45f, 4.85f, 12.9f, wood, end), // Achse
        };
        foreach (int s in (int[])[-1, 1])
        {
            list.Add(MfB(1.5f, 5.67f + s * 0.05f, 7.75f, 4.4f, 6.12f + s * 0.05f, 8.25f, wood, end) with { RotY = s * 38, Ox = 1.5f, Oy = 5.8f, Oz = 8 });
            // Seitenwand aus zwei Brettern, davor zwei Leisten
            float wall = 8 + s * 2.4f, slat = 8 + s * 2.9f;
            list.Add(MfB(3.5f, 6.0f, wall - 0.35f, 12.5f, 7.5f, wall + 0.35f, planks));
            list.Add(MfB(3.6f, 7.65f, wall - 0.3f, 12.4f, 9.1f, wall + 0.3f, planks));
            foreach (float x in (float[])[4.7f, 11.3f]) list.Add(MfB(x - 0.45f, 5.5f, slat - 0.2f, x + 0.45f, 9.5f, slat + 0.2f, wood, end));
            // Rad mit Leisten und Nabe
            float disc = 8 + s * 3.75f, z0 = disc - 0.25f, z1 = disc + 0.25f;
            MfDisc(list, 8, 4.4f, z0, z1, 3.1f, wood, end);
            foreach (float y in (float[])[-1.75f, 1.75f]) list.Add(MfB(5.9f, 4.4f + y - 0.32f, z0 - 0.45f, 10.1f, 4.4f + y + 0.32f, z1 + 0.45f, planks));
            list.Add(MfB(7.1f, 3.5f, z0 - 0.55f, 8.9f, 5.3f, z1 + 0.55f, bronze));
        }
        return list;
    }
}

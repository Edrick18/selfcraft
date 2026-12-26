namespace Selfcraft.Core.Items;

/// <summary>
/// Vorlagen am Amboss: von oben gesehen, je Zeichen ein Feld ('.' = leer, Ziffer = Höhe). Maße, Schichtzahl und Würfelzahl wie in Vintage Story: Fast alles ist
/// eine Schicht flach ausgeschmiedet und liegt längs der Bahn. Gezeichnet ist nur das Stück selbst, <see cref="Parse"/> rückt es in die Mitte der Bahn.
/// Als Eigenschaften, nicht als Felder: Die Vorlagen entstehen, bevor die Felder dieser Datei gefüllt wären.
/// </summary>
public static partial class Forging
{
    /// <summary>Höhenfeld aus einer Zeichnung, in die Mitte gerückt; bei ungerader Breite dorthin, wo auch der Barren liegt.</summary>
    private static byte[] Parse(string[] rows)
    {
        var h = new byte[Size * Size];
        int x0 = (Size - rows.Max(r => r.Length) + 1) / 2, y0 = (Size - rows.Length) / 2;
        for (int y = 0; y < rows.Length; y++)
        for (int x = 0; x < rows[y].Length; x++)
            if (rows[y][x] != '.') h[(y0 + y) * Size + x0 + x] = (byte)(rows[y][x] - '0');
        return h;
    }

    private static string[] ToolShape(MetalTool t) => t switch
    {
        MetalTool.Pickaxe => // geschwungen: oben das Auge, nach beiden Seiten die gebogenen Spitzen
        [
            "....111111....",
            ".111111111111.",
            "111........111",
        ],
        MetalTool.Axe => // links der Nacken mit dem Auge, rechts die Schneide mit langem Bart
        [
            "111....11",
            "111111111",
            "11.111111",
            "111111111",
            "....11111",
        ],
        MetalTool.Shovel => // rechts das Blatt mit geraden Schultern, links die Schlaufe, durch die der Stiel geht
        [
            ".111111",
            "11.1111",
            "11.1111",
            "11.1111",
            "11.1111",
            ".111111",
        ],
        MetalTool.Hoe => // links die aufgebogene Schneide, rechts die Tülle für den Stiel
        [
            "21111..222",
            "21111112.2",
            "21111..222",
        ],
        MetalTool.Knife => // gerader Rücken, Klinge mit Spitze, Angel
        [
            "11111111111",
            "...111111..",
        ],
        MetalTool.Sword => // Klinge, Parierstange, Griff
        [
            ".1111111..1...",
            "11111111111111",
            ".1111111..1...",
        ],
        _ => // Hammer: dicker Kopf, zwei Schichten
        [
            "22222",
            "22222",
            "22222",
            "22222",
        ],
    };

    /// <summary>Sensenblatt: vom breiten Ansatz links in Stufen bis zur Spitze.</summary>
    private static string[] ScytheShape =>
    [
        "111111111......",
        "......11111111.",
        "..........11111",
    ];

    /// <summary>Zange: rechts die Backen, am Niet gekreuzt, links die Schenkel.</summary>
    private static string[] TongsShape =>
    [
        "111111.......",
        ".....11111111",
        ".......11....",
        ".....11111111",
        "111111.......",
    ];

    /// <summary>Meißel: links der Schlagkopf, rechts die ausgetriebene Schneide.</summary>
    private static string[] ChiselShape =>
    [
        "1.......11",
        "1111111111",
        "1.......11",
    ];

    /// <summary>Blech: eine Lage, 9 × 9 Felder, zwei Barren.</summary>
    private static string[] PlateShape => Rect(9, 9, '1');

    public const int ArrowheadsPerIngot = 9; // Vintage Story ebenso

    /// <summary>Neun kleine Spitzen in drei Reihen, jede drei Würfel.</summary>
    private static string[] ArrowheadsShape =>
    [
        "1..1..1.",
        "11.11.11",
        "........",
        ".1..1..1",
        "11.11.11",
        "........",
        "1..1..1.",
        "11.11.11",
    ];

    /// <summary>Speerblatt: aus Kupfer breit und flach mit kantigen Schultern an der Angel, aus härterem Metall schmaler und mit dicker Tülle.</summary>
    private static string[] SpearBladeShape(Metal m) => m == Metal.Copper
        ?
        [
            "..1111....",
            "..1111111.",
            "1111111111",
            "..1111111.",
            "..1111....",
        ]
        :
        [
            "..11........",
            ".111111.....",
            "111222222222",
            ".111111.....",
            "..11........",
        ];

    /// <summary>Rüstungs-Baukasten: so viele Barren stecken in einem Bund Kettenringe, wie in Vintage Story. Ein Satz Kette sind 20 Bund.</summary>
    public const int IngotsPerChainRings = 2;

    /// <summary>Ein Stück Geflecht: vier mal vier Ringe, die ineinander hängen.</summary>
    private static string[] ChainRingsShape =>
    [
        ".111.111.",
        "1.1.1.1.1",
        "111111111",
        "1.1.1.1.1",
        ".1111111.",
        "1.1.1.1.1",
        "111111111",
        "1.1.1.1.1",
        ".111.111.",
    ];

    /// <summary>Rüstungs-Baukasten: so viele Bund Metallplättchen gibt ein Barren. Vier Bund sind eine Schuppe oder Lamelle in Vintage Story.</summary>
    public const int PlateletsPerIngot = 4;

    /// <summary>Vier Plättchen, jedes 3 × 3.</summary>
    private static string[] PlateletsShape =>
    [
        "111.111",
        "111.111",
        "111.111",
        ".......",
        "111.111",
        "111.111",
        "111.111",
    ];

    private static string[] Rect(int wide, int deep, char h) => [.. Enumerable.Repeat(new string(h, wide), deep)];

    // ---------------- Vorlagen der Werkzeug-Varianten: die sparsamen aus einem Barren, die besseren aus zweien ----------------

    private static string[] FormShape(ToolForm form) => form switch
    {
        ToolForm.Hatchet => // kleiner als das Beil
        [
            ".....111",
            "11111111",
            "11111111",
            "11111111",
            "...11111",
        ],
        ToolForm.Mattock => // links die breite Haue, rechts die Spitze, in der Mitte das dicke Auge
        [
            "....1221....",
            ".1111221111.",
            "111112211111",
            "111.1221.111",
            "111.......11",
            "111........1",
        ],
        ToolForm.BroadShovel =>
        [
            "111111..",
            "11111111",
            "11111111",
            "11111111",
            "11111111",
            "11111111",
            "11111111",
            "11111111",
            "11111111",
            "111111..",
        ],
        ToolForm.Karst => // oben die Tülle, unten vier Zinken
        [
            "...222...",
            "222222222",
            "22.222.22",
            "11.1.1.11",
            "11.1.1.11",
            "11.1.1.11",
        ],
        ToolForm.Cleaver => // breites Blatt, die Angel setzt den Rücken fort
        [
            "111111111111",
            "11111111....",
            "11111111....",
            "11111111....",
        ],
        ToolForm.Longsword => // zum Griff hin dicker, breite Parierstange, Knauf
        [
            "............2...",
            ".111122222222..1",
            "1222222222222222",
            ".111122222222..1",
            "............2...",
        ],
        ToolForm.Sledge => // langer Block, die Bahnen abgefast
        [
            ".222222.",
            "22222222",
            "22222222",
            "22222222",
            ".222222.",
        ],
        _ => // Sichel: der Bogen, unten die Angel
        [
            "..11111..",
            ".1111111.",
            "11....111",
            "1......11",
            ".......11",
            "......111",
            ".....111.",
            "....11...",
            "....1....",
            "....1....",
        ],
    };

    private static string[] HeavyTongsShape =>
    [
        "22222222.......",
        "......222222222",
        ".......2222....",
        "......222222222",
        "22222222.......",
    ];

    private static string[] HeavyChiselShape =>
    [
        ".122222222",
        "1222222222",
        "1222222222",
        ".122222222",
    ];

    // ---------------- Vorlagen der Kriegswaffen: Kolben, Streitaxt, Rabenschnabel und Pike aus zwei Barren, die großen aus dreien ----------------

    private static string[] WarShape(ToolForm form) => form switch
    {
        ToolForm.Mace => // Kolbenkopf mit Schlagblättern, rechts die Tülle
        [
            "..1221...",
            ".122221..",
            "122222222",
            "122222222",
            "122222222",
            ".122221..",
            "..1221...",
        ],
        ToolForm.BattleAxe => // Halbmondblatt an kurzem Hals
        [
            "......11",
            ".....111",
            "111..111",
            "11111111",
            "11111111",
            "11111111",
            "111..111",
            ".....111",
            "......11",
        ],
        ToolForm.WarPick => // links die dicke Schlagfläche, rechts der gebogene Schnabel
        [
            "....222....",
            "22222222...",
            "222222211..",
            "2222222.11.",
            "....222..11",
        ],
        ToolForm.Halberd => // oben der Stoßdorn, links der Haken, rechts das Beilblatt
        [
            ".....2.....",
            "....121....",
            "....121....",
            ".....2.....",
            "....222.11.",
            ".1112221111",
            "11..2221111",
            "1...2221111",
            "....2221111",
            "....222.111",
            "....222..11",
            "....222....",
        ],
        ToolForm.GreatAxe => // zwei Blätter an einem dicken Auge
        [
            "...1.....1...",
            "..11.....11..",
            ".111..2..111.",
            "1111.222.1111",
            "1111122211111",
            "1111122211111",
            "1111.222.1111",
            ".111..2..111.",
            "..11.....11..",
            "...1.....1...",
        ],
        _ => // Pike: links das Blatt, rechts die Tülle mit zwei Bändern
        [
            "...111....",
            ".122221.22",
            "1222222222",
            ".122221.22",
            "...111....",
        ],
    };
}

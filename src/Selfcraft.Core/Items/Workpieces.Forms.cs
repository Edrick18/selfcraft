using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Die Gestalt der Vorlagen. Maße nach Vintage Story: Grundfläche, Schichten, Wandstärke und Würfelzahl (höchstens 5 % daneben). Gefäße und
/// Platten sind Kästen und Ringe, Köpfe und Klingen sind in dieser Größe selbst gezeichnet. Aus denselben Würfeln baut <c>Models.Clayware.cs</c>,
/// was hinterher dasteht.
/// </summary>
public static partial class Workpieces
{
    // ---------------- Kästen und Ringe ----------------

    /// <summary>Ein Würfel eines Stücks, gezählt von seiner eigenen Ecke.</summary>
    private delegate bool Cell(int x, int y, int layer);

    private static bool Plate(int x, int y, int x0, int y0, int wide, int deep) => x >= x0 && x < x0 + wide && y >= y0 && y < y0 + deep;

    private static bool Frame(int x, int y, int x0, int y0, int wide, int deep, int wall = 1) =>
        Plate(x, y, x0, y0, wide, deep) && !Plate(x, y, x0 + wall, y0 + wall, wide - 2 * wall, deep - 2 * wall);

    /// <summary>Eine Platte, der die vier Eckwürfel fehlen.</summary>
    private static bool Blunt(int x, int y, int x0, int y0, int wide, int deep) =>
        Plate(x, y, x0, y0, wide, deep) && !((x == x0 || x == x0 + wide - 1) && (y == y0 || y == y0 + deep - 1));

    /// <summary>Ein Stück so breit und tief in die Mitte des Felds gelegt.</summary>
    private static Cell Middle(Cell form, int wide, int deep)
    {
        int x0 = (Size - wide) / 2, y0 = (Size - deep) / 2;
        return (x, y, l) => form(x - x0, y - y0, l);
    }

    /// <summary>Vier gleiche Stücke im Quadrat, dazwischen <paramref name="gap"/> Würfel Platz.</summary>
    private static Cell Four(Cell form, int size, int gap)
    {
        int first = (Size - 2 * size - gap) / 2, step = size + gap;
        return (x, y, l) => form(x - first, y - first, l) || form(x - first - step, y - first, l) || form(x - first, y - first - step, l) || form(x - first - step, y - first - step, l);
    }

    // ---------------- Gefäße ----------------

    /// <summary>Schüssel, 5 × 5 und zwei Schichten hoch: Boden und Rand.</summary>
    private static bool Bowl(int x, int y, int l) => l == 0 ? Plate(x, y, 0, 0, 5, 5) : l == 1 && Frame(x, y, 0, 0, 5, 5);

    /// <summary>Kochtopf, 7 × 7 und sechs hoch: Boden, vier Schichten Wand, darüber zieht sich der Hals zusammen.</summary>
    private static bool CookingPot(int x, int y, int l) => l switch { 0 => Plate(x, y, 0, 0, 7, 7), < 5 => Frame(x, y, 0, 0, 7, 7), 5 => Frame(x, y, 1, 1, 5, 5), _ => false };

    /// <summary>Steintopf, 5 × 5 und sieben hoch: schmaler Fuß, vier Schichten Wand, der Deckel und sein Knauf.</summary>
    private static bool Crock(int x, int y, int l) =>
        l switch { 0 => Plate(x, y, 1, 1, 3, 3), < 5 => Frame(x, y, 0, 0, 5, 5), 5 => Plate(x, y, 0, 0, 5, 5), 6 => x == 2 && y == 2, _ => false };

    /// <summary>Tiegel, 5 × 5: Boden, Wand und der enge Ausguss; <paramref name="high"/> Schichten.</summary>
    private static bool Crucible(int x, int y, int l, int high) => l == 0 ? Plate(x, y, 0, 0, 5, 5) : l < high - 1 ? Frame(x, y, 0, 0, 5, 5) : l == high - 1 && Frame(x, y, 1, 1, 3, 3);

    /// <summary>Blumentopf, 6 × 6 und sieben hoch, oben offen.</summary>
    private static bool FlowerPot(int x, int y, int l) => l == 0 ? Plate(x, y, 0, 0, 6, 6) : l < 7 && Frame(x, y, 0, 0, 6, 6);

    /// <summary>Blumenschale: Fuß 10 × 10, darüber 12 × 12, drei Schichten Wand.</summary>
    private static bool FlowerBowl(int x, int y, int l) => l == 0 ? Plate(x, y, 1, 1, 10, 10) : Frame(x, y, 0, 0, 12, 12);

    /// <summary>Becher, 4 × 4 und fünf hoch.</summary>
    private static bool Cup(int x, int y, int l) => l == 0 ? Plate(x, y, 0, 0, 4, 4) : Frame(x, y, 0, 0, 4, 4);

    /// <summary>Öllampe, 5 × 7: Schale mit Rand, hinten der Griff, vorn die Schnauze für den Docht, die eine Schicht höher reicht.</summary>
    private static bool OilLamp(int x, int y, int l) => x == 2 && (y == 6 || y == 0 && l > 0)
        || l == 0 && Plate(x, y, 0, 1, 5, 5) || l == 1 && Frame(x, y, 0, 1, 5, 5);

    /// <summary>
    /// Vorratsgefäß, 12 × 12 und einen ganzen Block hoch: ein schmaler Fuß, der Bauch ohne Ecken, eine Schulter in zwei Stufen, der dicke Hals und ein
    /// gestufter Deckel mit Knauf.
    /// </summary>
    private static bool StorageVessel(int x, int y, int l) => l switch
    {
        0 => Plate(x, y, 2, 2, 8, 8),
        1 => Blunt(x, y, 1, 1, 10, 10),
        2 or 10 => Blunt(x, y, 0, 0, 12, 12) && !Plate(x, y, 2, 2, 8, 8),
        < 10 => Blunt(x, y, 0, 0, 12, 12) && !Blunt(x, y, 1, 1, 10, 10),
        11 => Blunt(x, y, 1, 1, 10, 10) && !Plate(x, y, 3, 3, 6, 6),
        12 => Frame(x, y, 2, 2, 8, 8, wall: 2),
        13 => Blunt(x, y, 1, 1, 10, 10),
        14 => Plate(x, y, 2, 2, 8, 8),
        _ => Plate(x, y, 4, 4, 4, 4),
    };

    /// <summary>
    /// Lehmbackofen, ein ganzer Block: Bodenplatte, zwei Würfel dicke Wände, vorn ein Bogen als Mundloch, darüber ein Tonnendach, das von vorn nach
    /// hinten läuft, und hinten darauf der Kamin. Das Mundloch zeigt nach Süden.
    /// </summary>
    private static bool Oven(int x, int y, int l)
    {
        bool flue = Plate(x, y, 7, 3, 2, 2), corner = x is 0 or Size - 1 && y == 0;
        // so breit ist die Wand links und rechts vom Mundloch: Der Bogen schließt sich nach oben
        int jamb = l switch { < 6 => 3, 6 => 4, 7 => 5, _ => 7 };
        return l switch
        {
            0 => true,
            < 9 => !corner && (y < 2 || x is < 2 or > 13 || y > 13 && (x < jamb || x >= Size - jamb)),
            9 => !corner && Frame(x, y, 0, 0, Size, Size, wall: 2),
            10 => !corner && Frame(x, y, 0, 0, Size, Size, wall: 3),
            11 => Plate(x, y, 1, 0, 14, Size) && !Plate(x, y, 5, 3, 6, 10),
            12 => Plate(x, y, 2, 0, 12, Size) && !flue,
            13 => Blunt(x, y, 4, 1, 8, 14) && !flue,
            _ => Frame(x, y, 6, 2, 4, 4),
        };
    }

    // ---------------- Gussformen ----------------

    /// <summary>Barrenform, 9 × 5 und drei hoch: eine Wanne, in die genau ein Barren passt.</summary>
    private static bool IngotMold(int x, int y, int l) => l == 0 ? Plate(x, y, 0, 0, 9, 5) : l < 3 && Frame(x, y, 0, 0, 9, 5);

    /// <summary>Zwei Barrenformen hintereinander.</summary>
    private static bool TwoIngotMolds(int x, int y, int l) => IngotMold(x, y, l) || IngotMold(x, y - 8, l);

    /// <summary>
    /// Ambossform, 12 × 16 und elf hoch: unten der Fuß, der sich in einer Stufe zur Taille verjüngt, oben die Bahn und dahinter das Horn, das in drei
    /// Stufen spitz zuläuft. Der Umriss folgt dem Hohlraum mit einem Würfel Wand.
    /// </summary>
    private static bool AnvilMold(int x, int y, int l)
    {
        bool top = Plate(x, y, 1, 0, 10, 10) || Plate(x, y, 2, 10, 8, 3) || Plate(x, y, 3, 13, 6, 2) || Plate(x, y, 4, 15, 4, 1);
        bool waist = Plate(x, y, 4, 5, 4, 5), step = Plate(x, y, 3, 4, 6, 7);
        return l switch
        {
            0 => Blunt(x, y, 0, 1, 12, 13),
            < 3 => Blunt(x, y, 0, 1, 12, 13) && !Plate(x, y, 2, 3, 8, 9),
            3 => Plate(x, y, 1, 2, 10, 11) && !step,
            4 => (step || Plate(x, y, 2, 5, 8, 5)) && !waist,
            5 => step && !waist,
            6 => (step || Plate(x, y, 2, 3, 8, 9)) && !waist,
            7 => top && !waist,
            _ => top && !AnvilCavity(x, y),
        };
    }

    /// <summary>Bahn und Horn der Ambossform von oben, gezählt von ihrer eigenen Ecke.</summary>
    private static bool AnvilCavity(int x, int y) => Plate(x, y, 2, 1, 8, 8) || Plate(x, y, 3, 9, 6, 3) || Plate(x, y, 4, 12, 4, 2) || Plate(x, y, 5, 14, 2, 1);

    /// <summary>
    /// Hohlraum einer Gussform für Werkzeug von oben, in Würfeln des Felds. Die Platte ist 14 × 14, die des Messers so breit wie die Rohrform.
    /// </summary>
    private static bool ToolCavity(MoldShape s, int x, int y) => s switch
    {
        // Spitzhacke: ein Bogen, dessen Spitzen nach unten hängen
        MoldShape.Pickaxe => y switch { 5 => x is >= 5 and <= 10, 6 => x is >= 3 and <= 12, 7 => x is >= 2 and <= 13 and not (>= 6 and <= 9), 8 => x is 2 or 3 or 12 or 13, 9 => x is 2 or 13, _ => false },
        // Beil: breites Blatt links, der Nacken rechts
        MoldShape.Axe => Plate(x, y, 3, 4, 5, 8) || Plate(x, y, 8, 5, 1, 6) || Plate(x, y, 9, 6, 4, 3),
        // Schaufel: Tülle, Schultern, Blatt
        MoldShape.Shovel => Plate(x, y, 7, 3, 2, 2) || Plate(x, y, 5, 5, 6, 1) || Plate(x, y, 4, 6, 8, 5) || Plate(x, y, 6, 11, 4, 1),
        MoldShape.Hoe => Plate(x, y, 3, 7, 10, 1) || Plate(x, y, 6, 6, 7, 3),
        MoldShape.Knife => Plate(x, y, 2, 7, 12, 1) || Plate(x, y, 4, 8, 6, 1),
        // Schwert: Spitze, Klinge, Parier, Griff
        MoldShape.Sword => Plate(x, y, 2, 7, 12, 1) || Plate(x, y, 3, 6, 8, 3) || Plate(x, y, 10, 4, 1, 7),
        MoldShape.Hammer => Plate(x, y, 4, 5, 8, 5) || Plate(x, y, 3, 6, 10, 3),
        _ => false,
    };

    /// <summary>Hohlraum einer Gussform von oben, wie ihn Bild und Metallspiegel zeigen.</summary>
    public static bool MoldCavity(MoldShape s, int x, int y) => s switch
    {
        MoldShape.Ingot => Plate(x, y, 4, 6, 7, 3),
        MoldShape.Anvil => AnvilCavity(x - 2, y),
        MoldShape.Pot => PotCavity(x, y),
        MoldShape.Gear => GearCavity(x, y),
        MoldShape.Pipe => PipeCavity(x, y),
        MoldShape.Pane => PaneCavity(x, y),
        MoldShape.Ball => BallCavity(x, y),
        // neun kleine Mulden in drei Reihen
        MoldShape.Platelets => x is >= 3 and <= 13 && y is >= 3 and <= 13 && (x - 3) % 4 < 3 && (y - 3) % 4 < 3,
        // links der kurze Hammerkopf, rechts die lange, nach unten gebogene Spitze
        MoldShape.ProspectingPick => Plate(x, y, 3, 5, 4, 4) || Plate(x, y, 7, 6, 4, 2) || Plate(x, y, 11, 7, 1, 2) || Plate(x, y, 12, 8, 1, 3),
        // links die eckige Schlagfläche, rechts die Schneide wie ein Meißel
        MoldShape.GeoHammer => Plate(x, y, 3, 5, 6, 5) || Plate(x, y, 9, 6, 2, 3) || Plate(x, y, 11, 7, 2, 1),
        // ein breiter, tiefer Klotz mit dem Ansatz für den Stiel
        MoldShape.HelveHead => Plate(x, y, 5, 5, 7, 6) || Plate(x, y, 4, 6, 1, 4),
        // die Glocke von der Seite: Krone, Schulter, Flanke, unten der ausladende Schlagring
        MoldShape.Bell => y switch { 2 => x is 7 or 8, 3 or 4 => x is >= 6 and <= 9, 5 or 6 or 7 or 8 => x is >= 5 and <= 10, 9 or 10 => x is >= 4 and <= 11, 11 => x is >= 3 and <= 12, 12 => x is >= 2 and <= 13, _ => false },
        _ => ToolCavity(s, x, y),
    };

    /// <summary>Okarina (Paket Music), 9 × 6 Würfel und drei Schichten: eiförmiger Bauch, innen hohl, hinten das flache Mundstück, oben Grifflöcher.</summary>
    private static bool OcarinaCell(int x, int y, int l)
    {
        if (y < 2) return y >= 0 && l == 1 && x is 3 or 4 or 5;
        double dx = (x - 4) / 4.6, dy = (y - 3.5) / 2.3;
        if (dx * dx + dy * dy > (l == 1 ? 1 : 0.8)) return false;
        return l switch { 0 => true, 1 => !(x is >= 2 and <= 6 && y is 3 or 4), _ => !(x is 2 or 4 or 6 && y == 4) };
    }

    /// <summary>Die Platte der Formen aus dem Paket Erze in den Maßen von Vintage Story (Lamellen 13 × 13, Stielhammerkopf 10 × 10).</summary>
    private static bool OreMoldPlate(MoldShape s, int x, int y) => s switch
    {
        MoldShape.Platelets => Plate(x, y, 2, 2, 13, 13),
        MoldShape.HelveHead => Plate(x, y, 3, 3, 10, 10),
        _ => Plate(x, y, 1, 1, 14, 14),
    };

    /// <summary>Hohlraum der Topfform: eckiger Topf mit zwei Henkeln.</summary>
    internal static bool PotCavity(int x, int y) => Plate(x, y, 4, 4, 8, 8) || y is 7 or 8 && x is 3 or 12;

    // ---------------- Steinteile ----------------

    /// <summary>Gezeichnete Umrisse; die Zeilen beginnen oben links im eigenen Feld. Eine Klasse für sich: Die Liste der Vorlagen entsteht, bevor diese Datei an der Reihe ist.</summary>
    private static class Outlines
    {
        /// <summary>
        /// Feuerstein-Teile in der Reihenfolge von <see cref="FlintHead"/>: Klinge mit Angel, Beilkopf mit herabgezogenem Bart, Spatenblatt mit
        /// Schultern, Hackenblatt als Winkel, schlanke Speerspitze mit Tülle. Jedes hat so viele Würfel wie bisher, das Klopfen dauert gleich lang.
        /// </summary>
        internal static readonly string[][] Heads =
        [
            ["..#", ".##", "###", "###", "###", "###", "###", "###", ".#.", ".#."],
            [".....###.", "....#####", "#########", "#########", "#########", "....#####", "....#####", ".....####", "......###"],
            ["....##....", "...####...", "##########", "##########", "##########", "##########", ".########.", ".########.", "..######..", "...####..."],
            ["##...", "##...", "###..", "#####"],
            ["..#..", ".###.", ".###.", "#####", "#####", "#####", "#####", ".###.", "..#..", ".###."],
        ];

        /// <summary>Pfeilspitze (Jagd): Spitze, Widerhaken, Dorn.</summary>
        internal static readonly string[] Arrowhead = [".#.", ".#.", "###", ".#."];
    }

    /// <summary>So viele Pfeilspitzen gibt ein Stein (Vintage Story ebenso).</summary>
    public const int ArrowheadsPerStone = 6;

    /// <summary>Sechs kleine Spitzen aus einer Platte; die mittleren zeigen nach unten, so passen die Widerhaken ineinander.</summary>
    private static bool ArrowheadSet(int x, int y)
    {
        x -= 3;
        y -= 3;
        int column = x < 3 ? 0 : x < 6 ? 3 : 7;
        if (column == 3) return Drawn(Outlines.Arrowhead, x - 3, 3 - y) || Drawn(Outlines.Arrowhead, x - 3, 8 - y);
        return Drawn(Outlines.Arrowhead, x - column, y) || Drawn(Outlines.Arrowhead, x - column, y - 6);
    }

    /// <summary>Eine Zeichnung in der Mitte des Felds.</summary>
    private static bool Centered(string[] s, int x, int y) => Drawn(s, x - (Size - s[0].Length) / 2, y - (Size - s.Length) / 2);

    private static bool Drawn(string[] s, int x, int y) => (uint)y < s.Length && (uint)x < s[y].Length && s[y][x] == '#';

    /// <summary>Ist der Würfel Teil des Umrisses des Feuerstein-Teils (auch für das Bild des Gegenstands)?</summary>
    public static bool HeadCell(FlintHead h, int x, int y) => Centered(Outlines.Heads[(int)h], x, y);

    /// <summary>Eine einzelne Pfeilspitze, dreifach vergrößert: So sieht das Bild des Gegenstands aus.</summary>
    public static bool ArrowheadCell(int x, int y) => Drawn(Outlines.Arrowhead, (x - 3) / 3, (y - 2) / 3) && x >= 3 && y >= 2;

    // ---------------- Vier auf einmal ----------------

    /// <summary>Ab hier liegen die Nummern der Vorlagen für mehrere Stücke auf einmal; sie bleiben, was auch dazukommt.</summary>
    private const int SetsFrom = 60000;

    private static IEnumerable<(int Id, ushort Output, int Count, int Layers, Cell Form)> Sets()
    {
        yield return (SetsFrom, ItemIds.RawBowl, 4, 2, Four(Bowl, 5, 3));
        yield return (SetsFrom + 1, ItemIds.RawCookingPot, 4, 6, Four(CookingPot, 7, 1));
        yield return (SetsFrom + 2, ItemIds.RawCrock, 4, 7, Four(Crock, 5, 3));
        yield return (SetsFrom + 3, ItemIds.RawCrucible, 4, 6, Four((x, y, l) => Crucible(x, y, l, 6), 5, 3)); // eine Schicht niedriger als der einzelne
        yield return (SetsFrom + 4, ItemIds.RawFlowerPot, 4, 7, Four(FlowerPot, 6, 2));
        yield return (SetsFrom + 5, Metals.RawMold(MoldShape.Ingot), 2, 3, Middle(TwoIngotMolds, 9, 13));
    }

    // ---------------- Ein Stück für sich ----------------

    /// <summary>
    /// Die Würfel eines einzelnen Stücks, wie es aus dieser Vorlage kommt, an seine Ecke geschoben (Index (Schicht × Tiefe + y) × Breite + x). Gibt die
    /// Vorlage mehrere auf einmal, das erste davon.
    /// </summary>
    public static (int Wide, int Deep, int High, bool[] Cells) Single(WorkRecipe r)
    {
        const int area = Size * Size;
        var mine = new bool[r.Cells.Length];
        if (r.Output.Count == 1) r.Cells.CopyTo(mine, 0);
        else
        {
            var open = new Stack<int>();
            int first = Array.IndexOf(r.Cells, true);
            mine[first] = true;
            open.Push(first);
            while (open.TryPop(out int i)) // was zusammenhängt: über Flächen, von Schicht zu Schicht auch über Kanten (Hals und Fuß sitzen weiter innen)
            {
                int x = i % Size, y = i / Size % Size;
                void Next(bool inside, int j)
                {
                    if (!inside || !r.Cells[j] || mine[j]) return;
                    mine[j] = true;
                    open.Push(j);
                }
                Next(x > 0, i - 1);
                Next(x < Size - 1, i + 1);
                Next(y > 0, i - Size);
                Next(y < Size - 1, i + Size);
                foreach (int j in (int[])[i - area, i + area])
                {
                    bool there = j >= 0 && j < mine.Length;
                    Next(there, j);
                    Next(there && x > 0, j - 1);
                    Next(there && x < Size - 1, j + 1);
                    Next(there && y > 0, j - Size);
                    Next(there && y < Size - 1, j + Size);
                }
            }
        }
        int x0 = Size, y0 = Size, x1 = -1, y1 = -1, top = 0;
        for (int i = 0; i < mine.Length; i++)
        {
            if (!mine[i]) continue;
            int x = i % Size, y = i / Size % Size;
            (x0, x1, y0, y1, top) = (System.Math.Min(x0, x), System.Math.Max(x1, x), System.Math.Min(y0, y), System.Math.Max(y1, y), System.Math.Max(top, i / area));
        }
        int wide = x1 - x0 + 1, deep = y1 - y0 + 1, high = top + 1;
        var cells = new bool[wide * deep * high];
        for (int l = 0; l < high; l++)
        for (int y = 0; y < deep; y++)
        for (int x = 0; x < wide; x++)
            cells[(l * deep + y) * wide + x] = mine[Index(x + x0, y + y0, l)];
        return (wide, deep, high, cells);
    }
}

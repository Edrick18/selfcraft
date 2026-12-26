using System.Collections.Concurrent;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Teile, die man schlägt oder schmiedet und die noch kein Werkzeug sind: Ihr Körper ist die Vorlage selbst, ein Pixel je Würfel, so wie das Werkstück
/// auf dem Amboss und am Boden lag. In der Hand und im Gepäck stehen sie aufrecht und etwas größer, am Boden liegen sie in ihrer wahren Größe.
/// </summary>
public static partial class Models
{
    /// <summary>Ein einzelnes Stück aus einer Vorlage, von oben: die Höhe jedes Felds, 0 ist leer.</summary>
    private sealed record Struck(int Wide, int Deep, byte[] Heights)
    {
        public int At(int x, int y) => (uint)x < Wide && (uint)y < Deep ? Heights[y * Wide + x] : 0;

        /// <summary>Hier endet das Stück: Ein Nachbar ist leer.</summary>
        public bool Rim(int x, int y) => At(x - 1, y) == 0 || At(x + 1, y) == 0 || At(x, y - 1) == 0 || At(x, y + 1) == 0;

        public int Longest => System.Math.Max(Wide, Deep);
    }

    private static readonly ConcurrentDictionary<ushort, Struck?> StruckPieces = new();

    /// <summary>Das Stück, wie es vom Stein oder vom Amboss kommt; kommen mehrere aus einer Vorlage, das erste. Null, wenn es dafür keine gibt.</summary>
    private static Struck? StruckPiece(ushort item) => StruckPieces.GetOrAdd(item, static id =>
    {
        const int size = Workpieces.Size;
        if (Forging.All.FirstOrDefault(r => r.Output.Id == id) is { } forged) return Cut(forged.Heights, forged.Output.Count > 1);
        if (Workpieces.All.FirstOrDefault(r => r.Output.Id == id && r.Layers == 1) is not { } struck) return null;
        return Cut([.. struck.Cells.Take(size * size).Select(c => c ? (byte)1 : (byte)0)], struck.Output.Count > 1);
    });

    private static Struck Cut(byte[] field, bool several)
    {
        const int size = Workpieces.Size;
        var mine = new bool[field.Length];
        if (!several) for (int i = 0; i < field.Length; i++) mine[i] = field[i] > 0;
        else
        {
            var open = new Stack<int>([Array.FindIndex(field, h => h > 0)]);
            while (open.TryPop(out int i))
            {
                if (mine[i] || field[i] == 0) continue;
                mine[i] = true;
                if (i % size > 0) open.Push(i - 1);
                if (i % size < size - 1) open.Push(i + 1);
                if (i >= size) open.Push(i - size);
                if (i < field.Length - size) open.Push(i + size);
            }
        }
        var at = Enumerable.Range(0, field.Length).Where(i => mine[i]).ToArray();
        int x0 = at.Min(i => i % size), y0 = at.Min(i => i / size), wide = at.Max(i => i % size) - x0 + 1, deep = at.Max(i => i / size) - y0 + 1;
        var heights = new byte[wide * deep];
        foreach (int i in at) heights[(i / size - y0) * wide + i % size - x0] = field[i];
        return new Struck(wide, deep, heights);
    }

    /// <summary>
    /// Der Körper dazu, aufrecht wie alles in der Hand: oben, was am Boden hinten liegt, vorn die Oberseite. <paramref name="look"/> sagt für jedes Feld die
    /// Kachel und wo es in der Tiefe beginnt und endet; gleiche Nachbarn werden ein Kasten.
    /// </summary>
    private static List<ModelBox> StruckBody(Struck s, Func<int, int, (int Tile, float From, float To)> look)
    {
        var list = new List<ModelBox>();
        var done = new bool[s.Wide * s.Deep];
        for (int y = 0; y < s.Deep; y++)
        for (int x = 0; x < s.Wide; x++)
        {
            if (s.At(x, y) == 0 || done[y * s.Wide + x]) continue;
            var here = look(x, y);
            bool Same(int a, int b) => s.At(a, b) > 0 && !done[b * s.Wide + a] && look(a, b) == here;
            int x1 = x + 1, y1 = y + 1;
            while (x1 < s.Wide && Same(x1, y)) x1++;
            while (y1 < s.Deep && Enumerable.Range(x, x1 - x).All(a => Same(a, y1))) y1++;
            for (int b = y; b < y1; b++)
            for (int a = x; a < x1; a++)
                done[b * s.Wide + a] = true;
            list.Add(MfB(x, s.Deep - y1, here.From, x1, s.Deep - y, here.To, here.Tile));
        }
        return list;
    }

    /// <summary>
    /// Dasselbe mit gebrochener Kante: ringsum springt der Kern um <paramref name="rim"/> zurück und gibt die dünnere Kante frei, die bis an den Rand der Würfel
    /// reicht. So bleibt der Umriss genau der des Werkstücks, und Kern und Kante liegen nirgends in einer Ebene.
    /// </summary>
    private static List<ModelBox> Beveled(Struck s, float rim, Func<int, int, (int Tile, float From, float To)> core, Func<int, int, (int Tile, float From, float To)> brink)
    {
        var list = StruckBody(s, brink);
        int wide = s.Wide * 3, deep = s.Deep * 3; // je Würfel drei Spalten und Zeilen: Rand, Mitte, Rand
        bool Filled(int a, int b)
        {
            int x = a / 3, y = b / 3, dx = a % 3 - 1, dy = b % 3 - 1;
            return s.At(x, y) > 0 && s.At(x + dx, y) > 0 && s.At(x, y + dy) > 0 && s.At(x + dx, y + dy) > 0;
        }
        float Line(int a) => a / 3 + (a % 3) switch { 0 => 0, 1 => rim, _ => 1 - rim };
        var done = new bool[wide * deep];
        for (int b = 0; b < deep; b++)
        for (int a = 0; a < wide; a++)
        {
            if (done[b * wide + a] || !Filled(a, b)) continue;
            var here = core(a / 3, b / 3);
            bool Same(int u, int v) => !done[v * wide + u] && Filled(u, v) && core(u / 3, v / 3) == here;
            int a1 = a + 1, b1 = b + 1;
            while (a1 < wide && Same(a1, b)) a1++;
            while (b1 < deep && Enumerable.Range(a, a1 - a).All(u => Same(u, b1))) b1++;
            for (int v = b; v < b1; v++)
            for (int u = a; u < a1; u++)
                done[v * wide + u] = true;
            list.Add(MfB(Line(a), s.Deep - Line(b1), here.From, Line(a1), s.Deep - Line(b), here.To, here.Tile));
        }
        return list;
    }

    /// <summary>Ein Teil aus Metall in Würfeln der Vorlage, die Kante heller und eine Spur gebrochen.</summary>
    private static List<ModelBox> StruckMetal(ushort item, int face, int edge)
    {
        var s = StruckPiece(item)!;
        return Beveled(s, 0.16f, (x, y) => (face, 0, s.At(x, y)), (x, y) => (edge, 0.16f, s.At(x, y) - 0.16f));
    }

    /// <summary>
    /// Klinge oder Kopf aus Feuerstein oder geschliffenem Stein: in der Mitte dick, ringsum die dünne, hellere Schneide; Feuerstein trägt am Nacken noch seine
    /// helle Rinde. Stein ist dicker als Feuerstein.
    /// </summary>
    private static List<ModelBox> StruckStone(ushort item, int kind, bool ground)
    {
        int head = ground ? BlockRegistry.TileToolStone : BlockRegistry.TileToolFlint, edge = ground ? BlockRegistry.TileToolEdge0 + 1 : BlockRegistry.TileToolEdge0;
        var s = StruckPiece(item)!;
        float thick = ground ? 1.25f : 1, middle = thick / 2;
        bool Butt(int y) => !ground && kind is (0 or 1 or 4) && y == s.Deep - 1;
        // Bei 0,3 wäre ein Streifen, der nur einen Würfel breit ist, dünner als MfMinThick: Er würde verdickt, und neben ihm bliebe eine Naht
        return Beveled(s, 0.28f, (_, y) => (Butt(y) ? BlockRegistry.TileCortex : head, 0, thick), (_, _) => (edge, middle - 0.25f, middle + 0.25f));
    }

    /// <summary>Kettenringe: das Geflecht der Vorlage, die Ringe abwechselnd eine Spur höher und tiefer.</summary>
    private static List<ModelBox> StruckRings(ushort item, int face, int edge)
    {
        var s = StruckPiece(item)!;
        return StruckBody(s, (x, y) => y % 2 == 0 ? (face, 0.2f, 1) : (edge, 0, 0.75f));
    }

    /// <summary>Ein Plättchen: eine kleine Platte mit gebrochener Kante, oben zwei Löcher für die Schnur.</summary>
    private static List<ModelBox> StruckPlatelet(ushort item, int face, int edge)
    {
        var s = StruckPiece(item)!;
        int hole = MfTile(MaterialFormParts.DarkHole);
        float w = s.Wide, h = s.Deep;
        return
        [
            MfB(0.25f, 0.25f, 0, w - 0.25f, h - 0.25f, 1, face),
            MfB(0, 0, 0.15f, w, 0.25f, 0.85f, edge), MfB(0, h - 0.25f, 0.15f, w, h, 0.85f, edge),
            MfB(0, 0.25f, 0.15f, 0.25f, h - 0.25f, 0.85f, edge), MfB(w - 0.25f, 0.25f, 0.15f, w, h - 0.25f, 0.85f, edge),
            MfB(0.7f, h - 0.95f, 0.9f, 1.05f, h - 0.6f, 1.05f, hole), MfB(w - 1.05f, h - 0.95f, 0.9f, w - 0.7f, h - 0.6f, 1.05f, hole),
        ];
    }

    /// <summary>
    /// So lang ist ein Stück am Boden, in Pixeln: was auf dem Amboss oder dem Stein so viele Würfel lang war. 0, wenn es keine Vorlage hat oder ein
    /// Werkzeug ist, zu dem noch der Stiel kommt.
    /// </summary>
    private static float TrueLength(ushort item)
    {
        if (item == ItemIds.BoneNut) item = ItemIds.BronzeNut; // von Hand geschnitzt, genauso groß
        if (IsArrowhead(item)) return 4; // gezeichnet und nicht aus Würfeln: einen Pixel mehr, sonst ist sie nur ein Klecks
        return ItemRegistry.Tool(item) is null && StruckPiece(item) is { } s ? s.Longest : 0;
    }

    private static bool IsArrowhead(ushort item) => item is ItemIds.FlintArrowhead or ItemIds.StoneArrowhead || ToolMaterials.Of(item) is { Part: MaterialPart.Arrowhead };
}

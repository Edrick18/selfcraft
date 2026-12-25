using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>Was man außerhalb des Rasters als Werkstück am Boden herstellt.</summary>
public enum WorkKind : byte
{
    None = 0,
    Knapping = 1, // Feuerstein klopfen: Würfel herausschlagen, bis nur die Vorlage bleibt
    Clay = 2,     // Ton formen: Schicht für Schicht Würfel setzen und wegnehmen, bis es der Vorlage gleicht
    StoneKnapping = 3, // Vintage-Treue 2: Steinbrocken klopfen wie Feuerstein (gibt schwächere Steinteile)
    FireClay = 4,      // Vintage-Treue 6, Teil 3: Feuerton formen wie Ton (Feuerziegel)
    RedClay = 5,       // Vintage-Treue 8, Teil 5: roten Ton formen, dieselben Vorlagen wie beim blauen
    // ab 16: Klopfen weiterer Werkstoffe (Workpieces.KnappingOf)
    Carving = 64,      // Bogenbau: Bogenholz mit dem Messer schnitzen; 65 bis 95 dasselbe mit gemerkter Holzart (Workpieces.Carving.cs)
}

/// <summary>
/// Eine Vorlage zum Klopfen oder Formen: welche Würfel am Ende da sein müssen (16 × 16 je Schicht),
/// wie viel Stoff es kostet (Feuerstein 1, Ton nach Rezept) und was herauskommt.
/// </summary>
public sealed class WorkRecipe
{
    public required int Id { get; init; }
    public required WorkKind Kind { get; init; }
    public required ItemStack Output { get; init; }
    public required int Cost { get; init; }
    public required int Layers { get; init; }

    /// <summary>Würfel der Vorlage, Index (Schicht × 16 + y) × 16 + x.</summary>
    public required bool[] Cells { get; init; }

    public bool At(int x, int y, int layer) => layer >= 0 && layer < Layers && (uint)x < Workpieces.Size && (uint)y < Workpieces.Size && Cells[Workpieces.Index(x, y, layer)];

    public int CellCount => Cells.Count(c => c);

    public string Name => ItemRegistry.Get(Output.Id).Name + (Output.Count > 1 ? $" × {Output.Count}" : "");
}

/// <summary>
/// Klopfen und Formen wie in Vintage Story: Mit Feuerstein oder Ton in der Hand Rechtsklick oben auf festen Boden legt ein Werkstück
/// (Block <see cref="BlockIds.WorkSpot"/>) darauf. Man wählt eine Vorlage (das kostet den Stoff) und bearbeitet das Stück in der Welt
/// Würfel für Würfel (ein Würfel ist 1/16 Block). Gleicht es der Vorlage, ist es fertig. Beim Klopfen bricht das Stück, wenn man einen
/// Würfel der Vorlage trifft.
/// </summary>
public static partial class Workpieces
{
    public const int Size = 16;
    public const int MaxLayers = 10;
    public const int MaxBrush = 3;

    /// <summary>Vintage Story: Ein Tonklumpen gibt 25 Würfel; man nimmt ihn beim Setzen nach und nach aus der Hand.</summary>
    public const int VoxelsPerClay = 25;

    public static int Index(int x, int y, int layer) => (layer * Size + y) * Size + x;

    /// <summary>Womit man es macht.</summary>
    public static ushort Material(WorkKind k) => IsCarving(k) ? ItemIds.BowStave : StoneOf(k) is { } stone ? StoneAgeMaterials.Id(stone.Stuff, StoneAgePart.Chunk) : k switch
    {
        WorkKind.FireClay => ItemIds.FireClay,
        WorkKind.RedClay => ItemIds.RedClayBall,
        _ => ItemIds.ClayBall,
    };

    /// <summary>Formen (Ton oder Feuerton): Schicht für Schicht setzen, der Stoff kommt beim Setzen aus der Hand.</summary>
    public static bool IsClay(WorkKind k) => k is WorkKind.Clay or WorkKind.FireClay or WorkKind.RedClay;

    /// <summary>Die Art, deren Vorlagen gelten: roter Ton formt wie blauer, jedes Holz schnitzt sich gleich.</summary>
    public static WorkKind Base(WorkKind k) => k == WorkKind.RedClay ? WorkKind.Clay : IsCarving(k) ? WorkKind.Carving : k;

    /// <summary>Klopfen (Feuerstein oder Stein) und Schnitzen: nur wegschlagen, die Vorlage zu treffen zerbricht das Stück.</summary>
    public static bool IsKnapping(WorkKind k) => IsCarving(k) || StoneOf(k) is not null;

    /// <summary>Neue klopfbare Werkstoffe bekommen die Arten ab hier, in der Reihenfolge der Tabelle (gespeichert als Zahl).</summary>
    private const int AddedKnapping = 16;

    /// <summary>Die Art, mit der man diesen Werkstoff klopft.</summary>
    public static WorkKind KnappingOf(StoneAgeStuff stuff) => stuff switch
    {
        StoneAgeStuff.Flint => WorkKind.Knapping,
        StoneAgeStuff.Stone => WorkKind.StoneKnapping,
        _ => (WorkKind)(AddedKnapping + (int)stuff - StoneAgeMaterials.ClassicCount),
    };

    /// <summary>Der Werkstoff, den diese Art klopft, oder null beim Formen von Ton.</summary>
    public static StoneAgeMaterial? StoneOf(WorkKind k)
    {
        foreach (var m in StoneAgeMaterials.Knapped)
            if (KnappingOf(m.Stuff) == k) return m;
        return null;
    }

    /// <summary>Taugt das in der Hand als Schlagstein? Jeder Brocken, der sich selbst klopfen lässt, ist hart genug.</summary>
    public static bool IsHammerstone(ushort held) => StoneOf(KindFor(held)) is not null;

    /// <summary>Was man mit dem Gegenstand in der Hand bearbeiten kann, oder None.</summary>
    public static WorkKind KindFor(ushort held) => StoneAgeMaterials.Of(held) is (var stuff, StoneAgePart.Chunk) ? KnappingOf(stuff) : held switch
    {
        ItemIds.ClayBall => WorkKind.Clay,
        ItemIds.RedClayBall => WorkKind.RedClay,
        ItemIds.FireClay => WorkKind.FireClay,
        ItemIds.BowStave => WorkKind.Carving,
        _ => WorkKind.None,
    };

    public static string Title(WorkKind k) => IsCarving(k) ? "Holz schnitzen" : StoneOf(k) is { } stone ? $"{stone.Name} klopfen" : k switch
    {
        WorkKind.FireClay => "Feuerton formen",
        WorkKind.RedClay => "Roten Ton formen",
        _ => "Ton formen",
    };

    /// <summary>
    /// Wo ein Blick das Werkstück trifft. Ursprung und Richtung in Blockkoordinaten (0..1 innerhalb des Werkstück-Blocks);
    /// x des Stücks liegt entlang X, y entlang Z, die Schicht entlang Y. Trifft der Blick keinen Würfel, aber den Boden darunter,
    /// ist das Ergebnis ein Treffer mit <see cref="WorkHit.Floor"/> (zum Setzen in Schicht 0).
    /// </summary>
    public static WorkHit? Pick(Workpiece w, Vec3d origin, Vec3d dir)
    {
        const double S = Size;
        double[] o = [origin.X * S, origin.Y * S, origin.Z * S];
        double[] d = [dir.X, dir.Y, dir.Z];
        double tmin = 0, tmax = double.MaxValue;
        int enterAxis = -1;
        for (int a = 0; a < 3; a++)
        {
            if (System.Math.Abs(d[a]) < 1e-12)
            {
                if (o[a] < 0 || o[a] > S) return null;
                continue;
            }
            double t1 = (0 - o[a]) / d[a], t2 = (S - o[a]) / d[a];
            if (t1 > t2) (t1, t2) = (t2, t1);
            if (t1 > tmin) { tmin = t1; enterAxis = a; }
            tmax = System.Math.Min(tmax, t2);
        }
        if (tmin > tmax) return null;

        int[] cell = new int[3], step = new int[3];
        double[] tNext = new double[3], tDelta = new double[3];
        for (int a = 0; a < 3; a++)
        {
            double p = o[a] + d[a] * (tmin + 1e-9);
            cell[a] = System.Math.Clamp((int)System.Math.Floor(p), 0, Size - 1);
            step[a] = d[a] > 0 ? 1 : d[a] < 0 ? -1 : 0;
            tDelta[a] = step[a] == 0 ? double.MaxValue : System.Math.Abs(1 / d[a]);
            tNext[a] = step[a] == 0 ? double.MaxValue : ((cell[a] + (step[a] > 0 ? 1 : 0)) - o[a]) / d[a];
        }
        int axis = enterAxis >= 0 ? enterAxis : (System.Math.Abs(d[1]) >= System.Math.Max(System.Math.Abs(d[0]), System.Math.Abs(d[2])) ? 1 : System.Math.Abs(d[0]) > System.Math.Abs(d[2]) ? 0 : 2);
        for (int guard = 0; guard < 64; guard++)
        {
            if (w.At(cell[0], cell[2], cell[1]))
            {
                int nx = axis == 0 ? -step[0] : 0, ny = axis == 1 ? -step[1] : 0, nz = axis == 2 ? -step[2] : 0;
                return new WorkHit(cell[0], cell[2], cell[1], nx, ny, nz);
            }
            axis = tNext[0] < tNext[1] ? (tNext[0] < tNext[2] ? 0 : 2) : (tNext[1] < tNext[2] ? 1 : 2);
            int next = cell[axis] + step[axis];
            if (next < 0 || next >= Size)
            {
                // Unten hinaus: der Blick trifft den Boden unter dem Werkstück
                return axis == 1 && step[1] < 0 ? new WorkHit(cell[0], cell[2], -1, 0, 1, 0) : null;
            }
            cell[axis] = next;
            tNext[axis] += tDelta[axis];
        }
        return null;
    }

    /// <summary>Taugt der Block als Unterlage (fest, voll und nichts zum Öffnen)?</summary>
    public static bool IsWorkSurface(ushort block)
    {
        var def = BlockRegistry.Get(block);
        return def.Render == RenderKind.Opaque && def.Solid && !def.Interactable;
    }

    // ---------------- Vorlagen ----------------

    /// <summary>Umriss der Feuerstein-Teile in der Reihenfolge von <see cref="FlintHead"/>, je 16 Zeilen zu 16 Zeichen.</summary>
    private static readonly string[][] HeadShapes =
    [
        [ // Klinge
            "................",
            ".......#........",
            ".......##.......",
            "......###.......",
            "......###.......",
            "......###.......",
            "......####......",
            "......####......",
            "......####......",
            "......####......",
            "......####......",
            ".......###......",
            ".......##.......",
            ".......##.......",
            ".......##.......",
            "................",
        ],
        [ // Beilkopf
            "................",
            "................",
            "................",
            "....##..........",
            "...####.........",
            "...######.......",
            "..########......",
            "..##########....",
            "..############..",
            "..##########....",
            "..########......",
            "...######.......",
            "...####.........",
            "....##..........",
            "................",
            "................",
        ],
        [ // Schaufelblatt
            "................",
            ".......##.......",
            ".......##.......",
            "......####......",
            "....########....",
            "...##########...",
            "...##########...",
            "...##########...",
            "...##########...",
            "....########....",
            "....########....",
            ".....######.....",
            "......####......",
            "................",
            "................",
            "................",
        ],
        [ // Hackenblatt
            "................",
            "................",
            "................",
            ".......##.......",
            ".......##.......",
            ".......##.......",
            "...##########...",
            "..############..",
            "..############..",
            "...##########...",
            "....########....",
            "................",
            "................",
            "................",
            "................",
            "................",
        ],
        [ // Speerspitze
            "................",
            ".......##.......",
            "......####......",
            "......####......",
            ".....######.....",
            ".....######.....",
            ".....######.....",
            ".....######.....",
            "......####......",
            "......####......",
            ".......##.......",
            ".......##.......",
            ".......##.......",
            "................",
            "................",
            "................",
        ],
    ];

    /// <summary>Pfeilspitze (Jagd): klein und dreieckig mit Dorn, sie steckt nicht in der <see cref="FlintHead"/>-Reihe.</summary>
    private static readonly string[] ArrowheadShape =
    [
        "................",
        "................",
        "................",
        "................",
        ".......##.......",
        "......####......",
        "......####......",
        ".....######.....",
        ".....######.....",
        ".......##.......",
        ".......##.......",
        "................",
        "................",
        "................",
        "................",
        "................",
    ];

    /// <summary>Eine einzelne Pfeilspitze, so sieht der Gegenstand aus.</summary>
    public static bool ArrowheadCell(int x, int y) => Shape(ArrowheadShape, x, y);

    /// <summary>So viele Pfeilspitzen gibt ein Stein (Vintage Story ebenso).</summary>
    public const int ArrowheadsPerStone = 6;

    /// <summary>Vorlage zum Klopfen: sechs kleine Spitzen nebeneinander auf einer Platte.</summary>
    private static readonly string[] ArrowheadSet =
    [
        "................",
        "................",
        "................",
        "...#...#...#....",
        "..###.###.###...",
        "..###.###.###...",
        "...#...#...#....",
        "................",
        "...#...#...#....",
        "..###.###.###...",
        "..###.###.###...",
        "...#...#...#....",
        "................",
        "................",
        "................",
        "................",
    ];

    /// <summary>Hohlraum der Gussformen in der Reihenfolge von <see cref="MoldShape"/>.</summary>
    private static readonly string[][] MoldCavities =
    [
        Rect(4, 6, 11, 9),                                      // Barren
        [ // Spitzhacke
            "................",
            "................",
            "................",
            "................",
            "................",
            "....########....",
            "...##########...",
            "...##......##...",
            "...#........#...",
            "................",
            "................",
            "................",
            "................",
            "................",
            "................",
            "................",
        ],
        [ // Beil
            "................",
            "................",
            "................",
            "................",
            "......###.......",
            ".....#####......",
            ".....######.....",
            ".....######.....",
            ".....#####......",
            "......###.......",
            "................",
            "................",
            "................",
            "................",
            "................",
            "................",
        ],
        [ // Schaufel
            "................",
            "................",
            "................",
            "................",
            ".....######.....",
            ".....######.....",
            ".....######.....",
            ".....######.....",
            "......####......",
            ".......##.......",
            ".......##.......",
            "................",
            "................",
            "................",
            "................",
            "................",
        ],
        [ // Hacke
            "................",
            "................",
            "................",
            "................",
            ".......##.......",
            ".......##.......",
            "....########....",
            "....########....",
            ".....######.....",
            "................",
            "................",
            "................",
            "................",
            "................",
            "................",
            "................",
        ],
        [ // Messer
            "................",
            "................",
            "................",
            ".......#........",
            ".......##.......",
            ".......##.......",
            ".......##.......",
            ".......##.......",
            ".......##.......",
            ".......##.......",
            ".......##.......",
            "................",
            "................",
            "................",
            "................",
            "................",
        ],
        [ // Schwert
            "................",
            "................",
            "................",
            ".......##.......",
            ".......##.......",
            ".......##.......",
            ".......##.......",
            ".......##.......",
            ".......##.......",
            ".....######.....",
            ".......##.......",
            ".......##.......",
            "................",
            "................",
            "................",
            "................",
        ],
        Rect(4, 5, 11, 8),                                      // Hammer
    ];

    private static string[] Rect(int x0, int y0, int x1, int y1) =>
        Enumerable.Range(0, Size).Select(y => new string(Enumerable.Range(0, Size)
            .Select(x => x >= x0 && x <= x1 && y >= y0 && y <= y1 ? '#' : '.').ToArray())).ToArray();

    private static bool Shape(string[] s, int x, int y) => s[y][x] == '#';

    /// <summary>Ist der Würfel Teil des Umrisses des Feuerstein-Teils (auch für das Bild des Gegenstands)?</summary>
    public static bool HeadCell(FlintHead h, int x, int y) => Shape(HeadShapes[(int)h], x, y);

    private static double Radius(int x, int y) => System.Math.Sqrt((x - 7.5) * (x - 7.5) + (y - 7.5) * (y - 7.5));

    private static readonly WorkRecipe[] Recipes_ = Build().ToArray();

    public static IReadOnlyList<WorkRecipe> All => Recipes_;

    private static readonly Dictionary<int, WorkRecipe> ById = Recipes_.ToDictionary(r => r.Id);

    public static WorkRecipe? Get(int id) => ById.GetValueOrDefault(id);

    public static IEnumerable<WorkRecipe> For(WorkKind kind) => Recipes_.Where(r => r.Kind == Base(kind));

    public static IEnumerable<WorkRecipe> Making(ushort item) => Recipes_.Where(r => r.Output.Id == item);

    private static IEnumerable<WorkRecipe> Build()
    {
        int id = 0;
        WorkRecipe Make(WorkKind kind, ushort output, int count, int cost, int layers, Func<int, int, int, bool> cell, int? fixedId = null)
        {
            var cells = new bool[Size * Size * layers];
            for (int l = 0; l < layers; l++)
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
                cells[Index(x, y, l)] = cell(x, y, l);
            // Ton kostet so viel, wie die Vorlage Würfel hat (25 je Klumpen); der Wert im Aufruf gilt nur für Feuerstein
            if (IsClay(kind)) cost = (cells.Count(c => c) + VoxelsPerClay - 1) / VoxelsPerClay;
            return new WorkRecipe { Id = fixedId ?? id++, Kind = kind, Output = new ItemStack(output, count), Cost = cost, Layers = layers, Cells = cells };
        }

        foreach (FlintHead h in Enum.GetValues<FlintHead>())
            yield return Make(WorkKind.Knapping, ItemRegistry.Head(h), 1, 1, 1, (x, y, _) => HeadCell(h, x, y));

        // Vorratsgefäß: Boden, sechs Schichten dicke Wand, ein schmalerer Hals; 29 Klumpen (Vintage Story 37)
        yield return Make(WorkKind.Clay, ItemIds.RawVessel, 1, 5, 8, (x, y, l) =>
        {
            double r = Radius(x, y);
            return l == 0 ? r <= 7.1 : l < 7 ? r <= 7.1 && r > 4.9 : r <= 6.1 && r > 4.0;
        });
        // Die Waschpfanne ist seit Vintage-Treue 7, Teil 2 aus Holz (Stamm und Messer im Raster), wie in Vintage Story
        // Vier Ziegel, zwei Schichten hoch
        yield return Make(WorkKind.Clay, ItemIds.RawBrick, 4, 2, 2, (x, y, _) =>
            (x is >= 1 and <= 6 || x is >= 9 and <= 14) && (y is >= 2 and <= 5 || y is >= 9 and <= 12));
        // Gussformen: volle Platte, darauf ein Rahmen mit dem Hohlraum der Form
        foreach (MoldShape s in Enum.GetValues<MoldShape>())
        {
            if ((int)s >= Metals.ShapeCount) continue; // Amboss (Teil D) und Gusseisen-Formen (Hochofen-Weg B, Teil 3) hinten angehängt
            var cavity = MoldCavities[(int)s];
            // Der Barren ist kurz, seine Form eine kleine Wanne; die anderen brauchen die ganze Platte
            var (x0, x1, y0, y1) = s == MoldShape.Ingot ? (3, 12, 5, 10) : (2, 13, 2, 13);
            yield return Make(WorkKind.Clay, Metals.RawMold(s), 1, 3, 2, (x, y, l) =>
                x >= x0 && x <= x1 && y >= y0 && y <= y1 && (l == 0 || !Shape(cavity, x, y)));
        }
        // Umbau Schritt 2, Tiegel: kleiner Becher, dicker Boden und vier Schichten Wand
        yield return Make(WorkKind.Clay, ItemIds.RawCrucible, 1, 2, 5, (x, y, l) =>
        {
            double r = Radius(x, y);
            return l == 0 ? r <= 3.6 : r <= 3.6 && r > 2.6;
        });
        // Vintage-Treue 1, Schüssel: flacher Boden, darauf ein Ring, der etwas weiter ist; zwei Klumpen
        yield return Make(WorkKind.Clay, ItemIds.RawBowl, 1, 0, 2, (x, y, l) =>
        {
            double r = Radius(x, y);
            return l == 0 ? r <= 2.9 : r <= 3.6 && r > 2.6;
        });
        // Kochtopf: breiter Boden, vier Schichten Wand
        yield return Make(WorkKind.Clay, ItemIds.RawCookingPot, 1, 0, 5, (x, y, l) =>
        {
            double r = Radius(x, y);
            return l == 0 ? r <= 5.1 : r <= 5.1 && r > 4.0;
        });
        // Vintage-Treue 2: dieselben fünf Teile aus Steinbrocken (Vintage Story: Granit, Basalt, Andesit … lassen sich ebenso klopfen).
        // Hinten angehängt, damit gespeicherte Werkstücke ihre Vorlage behalten.
        foreach (FlintHead h in Enum.GetValues<FlintHead>())
            yield return Make(WorkKind.StoneKnapping, ItemRegistry.StoneHead(h), 1, 1, 1, (x, y, _) => HeadCell(h, x, y));
        // Vintage-Treue 6, Teil 3: vier Feuerziegel aus Feuerton, dieselbe Form wie die Tonziegel (hinten angehängt, Vorlagen-IDs bleiben)
        yield return Make(WorkKind.FireClay, ItemIds.RawFireBrick, 4, 2, 2, (x, y, _) =>
            (x is >= 1 and <= 6 || x is >= 9 and <= 14) && (y is >= 2 and <= 5 || y is >= 9 and <= 12));
        // Vintage-Treue 7, Teil 4: Öllampe aus einem Klumpen Ton (Vintage Story), flache Schale mit Schnauze für den Docht
        // (22 Würfel, also ein Klumpen: Boden mit Schnauze, darüber ein Ring)
        yield return Make(WorkKind.Clay, ItemIds.RawOilLamp, 1, 1, 2, (x, y, l) =>
        {
            double r = Radius(x, y);
            return l == 0 ? r <= 2.3 || x == 10 && y is 7 or 8 : r <= 2.3 && r > 1.6;
        });
        // Amboss-Umbau, Teil D: Gussform für den Amboss, eine dicke Platte und drei Lagen Rand um den Umriss des Ambosses
        // (Körper, Horn nach rechts, Ferse links). Der Boden ist zwei Lagen dick, die Ecken sind gebrochen: 30 Klumpen wie in Vintage Story.
        yield return Make(WorkKind.Clay, ItemIds.RawAnvilMold, 1, 0, 5, (x, y, l) =>
            y is >= 2 and <= 13 && !(x is 0 or 15 && y is 2 or 13) && (l < 2 || !AnvilCavity(x, y)));
        // Hochofen-Weg B, Teil 3: Formen für Gusseisen (Topf, Zahnrad, Rohr), Platte und zwei Lagen Rand um den Hohlraum. Maße vorläufig.
        yield return Make(WorkKind.Clay, ItemIds.RawPotMold, 1, 0, 3, (x, y, l) => x is >= 1 and <= 14 && y is >= 1 and <= 14 && (l == 0 || !PotCavity(x, y)));
        yield return Make(WorkKind.Clay, ItemIds.RawGearMold, 1, 0, 3, (x, y, l) => x is >= 1 and <= 14 && y is >= 1 and <= 14 && (l == 0 || !GearCavity(x, y)));
        yield return Make(WorkKind.Clay, ItemIds.RawPipeMold, 1, 0, 3, (x, y, l) => x is >= 1 and <= 14 && y is >= 3 and <= 12 && (l == 0 || !PipeCavity(x, y)));
        // Getränke: Becher, kleiner Boden und drei Lagen Wand (hinten angehängt, Vorlagen-IDs bleiben)
        yield return Make(WorkKind.Clay, ItemIds.RawCup, 1, 0, 4, (x, y, l) =>
        {
            double r = Radius(x, y);
            return l == 0 ? r <= 2.9 : r <= 2.9 && r > 1.8;
        });
        // Jagd: sechs Pfeilspitzen aus einem Feuerstein bzw. Steinbrocken (hinten angehängt, Vorlagen-IDs bleiben)
        yield return Make(WorkKind.Knapping, ItemIds.FlintArrowhead, ArrowheadsPerStone, 1, 1, (x, y, _) => Shape(ArrowheadSet, x, y));
        yield return Make(WorkKind.StoneKnapping, ItemIds.StoneArrowhead, ArrowheadsPerStone, 1, 1, (x, y, _) => Shape(ArrowheadSet, x, y));
        // Neue Werkstoffe: dieselben sechs Vorlagen. Die Nummer ist die Kennung des Teils, so bleibt sie, wenn oben etwas dazukommt
        foreach (var m in StoneAgeMaterials.Added)
        {
            var kind = KnappingOf(m.Stuff);
            foreach (FlintHead h in Enum.GetValues<FlintHead>())
            {
                ushort part = StoneAgeMaterials.Id(m.Stuff, StoneAgePart.Blade + (int)h);
                yield return Make(kind, part, 1, 1, 1, (x, y, _) => HeadCell(h, x, y), part);
            }
            ushort arrowhead = StoneAgeMaterials.Id(m.Stuff, StoneAgePart.Arrowhead);
            yield return Make(kind, arrowhead, ArrowheadsPerStone, 1, 1, (x, y, _) => Shape(ArrowheadSet, x, y), arrowhead);
        }
        // Schmuck: Blumentopf (nach oben weiter, mit Rand) und flache Blumenschale
        yield return Make(WorkKind.Clay, ItemIds.RawFlowerPot, 1, 0, 6, (x, y, l) =>
        {
            double r = Radius(x, y);
            return l == 0 ? r <= 2.9 : l < 3 ? r <= 3.6 && r > 2.3 : l < 5 ? r <= 4.2 && r > 3.2 : r <= 5.0 && r > 3.6;
        }, ItemIds.RawFlowerPot);
        yield return Make(WorkKind.Clay, ItemIds.RawFlowerBowl, 1, 0, 4, (x, y, l) =>
        {
            double r = Radius(x, y);
            return l == 0 ? r <= 5.1 : l < 3 ? r <= 6.1 && r > 5.0 : r <= 7.0 && r > 5.5;
        }, ItemIds.RawFlowerBowl);
        // Moderne: flache Wanne für eine Glasscheibe; ihre Nummer ist die Kennung der Form wie bei den Werkstoffen
        yield return Make(WorkKind.Clay, ItemIds.RawPaneMold, 1, 0, 2, (x, y, l) => x is >= 1 and <= 14 && y is >= 3 and <= 13 && (l == 0 || !PaneCavity(x, y)), ItemIds.RawPaneMold);
        // Steintopf: höher und schmaler als der Kochtopf, mit eingezogenem Hals und einem Rand für den Deckel
        yield return Make(WorkKind.Clay, ItemIds.RawCrock, 1, 0, 6, (x, y, l) =>
        {
            double r = Radius(x, y);
            return l switch
            {
                0 => r <= 2.9,
                < 4 => r <= 3.6 && r > 2.6,
                4 => r <= 2.9 && r > 1.8,
                _ => r <= 3.6 && r > 2.6,
            };
        }, ItemIds.RawCrock);
        // Acht Dachziegel nebeneinander, eine Schicht hoch, unten rund
        yield return Make(WorkKind.Clay, ItemIds.RawRoofTile, RoofingItems.TilesFormed, 0, 1, (x, y, _) =>
            x % 4 != 3 && y is >= 1 and <= 14 && y % 8 != 7 && y % 8 != 0 && (y % 8 != 6 || x % 4 == 1), ItemIds.RawRoofTile);
        // Fernwaffen: Platte mit acht runden Mulden und einer Gießrinne dazwischen
        yield return Make(WorkKind.Clay, ItemIds.RawBallMold, 1, 0, 2, (x, y, l) => x is >= 1 and <= 14 && y is >= 3 and <= 12 && (l == 0 || !BallCavity(x, y)), ItemIds.RawBallMold);
        // Lehmbackofen aus Feuerton: dicker Boden, runde Wand mit dem Loch vorn, darüber wölbt sich die Kuppel. Er trocknet beim ersten Anheizen
        yield return Make(WorkKind.FireClay, BlockIds.ClayOven, 1, 0, MaxLayers, (x, y, l) =>
        {
            double r = Radius(x, y);
            return l switch
            {
                0 => r <= 7.6,
                <= 5 => r <= 7.6 && r > 6.1 && !(l <= 4 && y > 8 && x is >= 5 and <= 10),
                6 => r <= 7.1 && r > 4.9,
                7 => r <= 6.2 && r > 3.7,
                8 => r <= 4.9 && r > 2.1,
                _ => r <= 3,
            };
        }, BlockIds.ClayOven);
        // Bogenbau: drei Stäbe aus Bogenholz; ihre Nummer ist die Kennung des Stabs
        foreach (var (stave, cost) in Staves) yield return Make(WorkKind.Carving, stave, 1, cost, 1, (x, y, _) => StaveCell(stave, x, y), stave);
    }

    /// <summary>Hohlraum der Topfform von oben: runder Topf mit zwei Henkeln.</summary>
    internal static bool PotCavity(int x, int y) => Radius(x, y) <= 4.6 || y is 7 or 8 && x is 2 or 13;

    /// <summary>Hohlraum der Zahnradform: Scheibe mit acht Zähnen.</summary>
    internal static bool GearCavity(int x, int y)
    {
        double r = Radius(x, y);
        if (r <= 4.3) return true;
        if (r > 6.1) return false;
        double a = System.Math.Atan2(y - 7.5, x - 7.5) + System.Math.PI;
        return (int)(a / (2 * System.Math.PI) * 16) % 2 == 0;
    }

    /// <summary>Hohlraum der Rohrform: eine gerade Rinne.</summary>
    internal static bool PipeCavity(int x, int y) => x is >= 2 and <= 13 && y is >= 6 and <= 9;

    /// <summary>Hohlraum der Scheibenform: eine breite, flache Wanne.</summary>
    internal static bool PaneCavity(int x, int y) => x is >= 3 and <= 12 && y is >= 4 and <= 12;

    /// <summary>Hohlraum der Kugelform: zwei Reihen zu vier Mulden, dazwischen die Gießrinne.</summary>
    internal static bool BallCavity(int x, int y) => x is >= 2 and <= 13 && ((x - 2) % 3 != 2 && y is 5 or 6 or 9 or 10 && (x - 2) % 3 != 2 || y is 7 or 8);

    /// <summary>Hohlraum der Ambossform von oben: Körper, Horn, Ferse.</summary>
    internal static bool AnvilCavity(int x, int y) =>
        x is >= 3 and <= 11 && y is >= 5 and <= 10 || x is 12 or 13 && y is >= 6 and <= 9 || x == 14 && y is 7 or 8 || x == 2 && y is >= 6 and <= 9;

    /// <summary>Umriss des rohen Steins: eine kantige Platte, wie sie von einem Knollen abspringt (Ecken reihum, in Würfeln).</summary>
    private static readonly (double X, double Y)[] Slab = [(1.8, 5.2), (4.2, 2.0), (8.8, 1.2), (12.8, 2.6), (14.0, 7.0), (13.2, 11.6), (9.4, 14.2), (4.6, 13.6), (2.0, 10.4)];

    /// <summary>Liegt dieser Würfel im rohen Stein? Er sieht vor und nach der Wahl der Vorlage gleich aus.</summary>
    public static bool SlabCell(int x, int y)
    {
        double px = x + 0.5, py = y + 0.5;
        for (int i = 0; i < Slab.Length; i++)
        {
            var (ax, ay) = Slab[i];
            var (bx, by) = Slab[(i + 1) % Slab.Length];
            if ((bx - ax) * (py - ay) - (by - ay) * (px - ax) < 0) return false;
        }
        return true;
    }

    /// <summary>Die Rohform: beim Klopfen die kantige Steinplatte, beim Schnitzen ein gespaltenes Scheit; sie enthält die Vorlage ganz.</summary>
    public static bool NoduleCell(WorkRecipe r, int x, int y)
    {
        if (r.At(x, y, 0)) return true;
        if (r.Kind == WorkKind.Carving) return BlankCell(r.Output.Id, x, y);
        return SlabCell(x, y);
    }
}

/// <summary>Was beim Bearbeiten passiert ist.</summary>
public enum WorkResult : byte
{
    Nothing,
    Changed,
    Done,    // gleicht der Vorlage
    Spared,  // beim Klopfen einen Würfel der Vorlage getroffen: Er hält, der Schlag prallt ab
}

/// <summary>Wo der Blick ein Werkstück trifft: Würfel (oder Boden, Schicht −1) und die getroffene Seite.</summary>
public readonly record struct WorkHit(int X, int Y, int Layer, int Nx, int Ny, int Nz)
{
    public bool Floor => Layer < 0;

    /// <summary>Wohin ein neuer Würfel käme: vor die getroffene Seite, auf dem Boden in Schicht 0.</summary>
    public (int X, int Y, int Layer) AddAt => Floor ? (X, Y, 0) : (X + Nx, Y + Nz, Layer + Ny);
}

/// <summary>Ein Werkstück am Boden (beim Server je Ort gespeichert, beim Spieler zur Anzeige).</summary>
public sealed class Workpiece
{
    public WorkKind Kind { get; init; }

    /// <summary>Gewählte Vorlage, −1 = noch keine gewählt.</summary>
    public int Recipe { get; private set; } = -1;

    public int Layers { get; private set; }

    public bool[] Cells { get; private set; } = [];

    /// <summary>Ton: Würfel, die schon aus der Hand genommen, aber noch nicht gesetzt sind (Vintage Story „AvailableVoxels“).</summary>
    public int ClayVoxels { get; set; }

    /// <summary>Schnitzen: so viele Späne sind schon gefallen, danach nutzt sich das Messer ab (<see cref="Workpieces.ChipsPerWear"/>); wird nicht gespeichert.</summary>
    public int Chips { get; set; }

    public int FilledCount => Cells.Count(c => c);

    public WorkRecipe? Template => Workpieces.Get(Recipe);

    public bool At(int x, int y, int layer) =>
        layer >= 0 && layer < Layers && (uint)x < Workpieces.Size && (uint)y < Workpieces.Size && Cells[Workpieces.Index(x, y, layer)];

    /// <summary>Vorlage wählen: Klopfen beginnt mit dem Knollen, Formen mit leeren Schichten.</summary>
    public void Begin(WorkRecipe r)
    {
        Recipe = r.Id;
        Layers = r.Layers;
        Cells = new bool[Workpieces.Size * Workpieces.Size * r.Layers];
        ClayVoxels = 0;
        if (!Workpieces.IsKnapping(r.Kind)) return;
        for (int y = 0; y < Workpieces.Size; y++)
        for (int x = 0; x < Workpieces.Size; x++)
            Cells[Workpieces.Index(x, y, 0)] = Workpieces.NoduleCell(r, x, y);
    }

    /// <summary>
    /// Einen Würfel (beim Formen ein Pinsel von 1–3 Würfeln Breite) setzen oder wegnehmen.
    /// Klopfen kann nur wegnehmen. Die Vorlage hält jedem Schlag stand (wie in Vintage Story), und was danach nicht mehr an ihr hängt, fällt ab:
    /// Man schlägt an der Form entlang, statt jeden Würfel einzeln zu treffen.
    /// Gesetzt werden höchstens <paramref name="stock"/> neue Würfel (beim Server der bezahlte, noch nicht gesetzte Ton).
    /// </summary>
    public WorkResult Apply(bool add, int x, int y, int layer, int brush, int stock = int.MaxValue)
    {
        if (Template is not { } r || layer < 0 || layer >= Layers) return WorkResult.Nothing;
        if (Workpieces.IsKnapping(Kind))
        {
            if (add || !At(x, y, 0)) return WorkResult.Nothing;
            if (r.At(x, y, 0)) return WorkResult.Spared;
            Cells[Workpieces.Index(x, y, 0)] = false;
            ShedLoose(r);
            return Matches() ? WorkResult.Done : WorkResult.Changed;
        }
        brush = System.Math.Clamp(brush, 1, Workpieces.MaxBrush);
        int from = -(brush - 1) / 2;
        bool changed = false;
        for (int dy = 0; dy < brush; dy++)
        for (int dx = 0; dx < brush; dx++)
        {
            int cx = x + from + dx, cy = y + from + dy;
            if ((uint)cx >= Workpieces.Size || (uint)cy >= Workpieces.Size) continue;
            int i = Workpieces.Index(cx, cy, layer);
            if (Cells[i] == add) continue;
            if (add)
            {
                if (stock <= 0) continue;
                stock--;
            }
            Cells[i] = add;
            changed = true;
        }
        if (!changed) return WorkResult.Nothing;
        return Matches() ? WorkResult.Done : WorkResult.Changed;
    }

    /// <summary>Klopfen: alles, was über keine Kante mehr mit der Vorlage zusammenhängt, fällt ab.</summary>
    private void ShedLoose(WorkRecipe r)
    {
        const int n = Workpieces.Size;
        Span<bool> held = stackalloc bool[n * n];
        Span<int> open = stackalloc int[n * n];
        int count = 0;
        for (int i = 0; i < n * n; i++)
            if (r.Cells[i] && Cells[i]) (held[i], open[count++]) = (true, i);
        while (count > 0)
        {
            int i = open[--count], x = i % n, y = i / n;
            for (int side = 0; side < 4; side++)
            {
                int nx = x + (side == 0 ? 1 : side == 1 ? -1 : 0), ny = y + (side == 2 ? 1 : side == 3 ? -1 : 0), j = ny * n + nx;
                if ((uint)nx >= n || (uint)ny >= n || held[j] || !Cells[j]) continue;
                (held[j], open[count++]) = (true, j);
            }
        }
        for (int i = 0; i < n * n; i++) Cells[i] &= held[i];
    }

    /// <summary>
    /// Formen: die Schicht darunter auf diese Schicht übertragen. Gesetzt werden höchstens <paramref name="stock"/> Würfel und
    /// zusätzlich so viele, wie dabei weggenommen werden; reicht es nicht, bleibt der Rest der Schicht offen.
    /// </summary>
    public WorkResult CopyLayerBelow(int layer, int stock = int.MaxValue)
    {
        if (!Workpieces.IsClay(Kind) || Template is null || layer <= 0 || layer >= Layers) return WorkResult.Nothing;
        bool changed = false;
        const int area = Workpieces.Size * Workpieces.Size;
        int first = Workpieces.Index(0, 0, layer);
        // Erst wegnehmen: dieser Ton steht gleich wieder zum Setzen bereit
        for (int i = first; i < first + area; i++)
        {
            if (!Cells[i] || Cells[i - area]) continue;
            Cells[i] = false;
            changed = true;
            if (stock < int.MaxValue) stock++;
        }
        for (int i = first; i < first + area && stock > 0; i++)
        {
            if (Cells[i] || !Cells[i - area]) continue;
            Cells[i] = true;
            changed = true;
            stock--;
        }
        if (!changed) return WorkResult.Nothing;
        return Matches() ? WorkResult.Done : WorkResult.Changed;
    }

    /// <summary>Formen: die unterste Schicht, die noch nicht stimmt (an ihr zeigt das Spiel die Vorlage).</summary>
    public int CurrentLayer()
    {
        if (Template is not { } r) return 0;
        for (int l = 0; l < Layers; l++)
        for (int i = l * Workpieces.Size * Workpieces.Size; i < (l + 1) * Workpieces.Size * Workpieces.Size; i++)
            if (Cells[i] != r.Cells[i]) return l;
        return Layers - 1;
    }

    public bool Matches()
    {
        if (Template is not { } r) return false;
        for (int i = 0; i < Cells.Length; i++)
            if (Cells[i] != r.Cells[i]) return false;
        return true;
    }

    /// <summary>Wie viele Würfel noch nicht stimmen.</summary>
    public int Wrong()
    {
        if (Template is not { } r) return 0;
        int n = 0;
        for (int i = 0; i < Cells.Length; i++)
            if (Cells[i] != r.Cells[i]) n++;
        return n;
    }

    /// <summary>Für die Nachricht: Würfel als Bits.</summary>
    public byte[] Pack()
    {
        var bytes = new byte[(Cells.Length + 7) / 8];
        for (int i = 0; i < Cells.Length; i++)
            if (Cells[i]) bytes[i >> 3] |= (byte)(1 << (i & 7));
        return bytes;
    }

    public static Workpiece Unpack(WorkKind kind, int recipe, byte[] bits)
    {
        var w = new Workpiece { Kind = kind };
        if (Workpieces.Get(recipe) is not { } r) return w;
        w.Recipe = recipe;
        w.Layers = r.Layers;
        w.Cells = new bool[Workpieces.Size * Workpieces.Size * r.Layers];
        for (int i = 0; i < w.Cells.Length && (i >> 3) < bits.Length; i++)
            w.Cells[i] = (bits[i >> 3] & (1 << (i & 7))) != 0;
        return w;
    }
}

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

    private CellArea[]? _areas;

    /// <summary>Das Rechteck um die Vorlage dieser Schicht: Nur darin lässt sich Ton setzen.</summary>
    public CellArea Area(int layer)
    {
        if (layer < 0 || layer >= Layers) return CellArea.None;
        return (_areas ??= [.. Enumerable.Range(0, Layers).Select(l => Enumerable.Range(0, Workpieces.Size * Workpieces.Size)
            .Where(i => Cells[l * Workpieces.Size * Workpieces.Size + i]).Aggregate(CellArea.None, (a, i) => a.With(i % Workpieces.Size, i / Workpieces.Size)))])[layer];
    }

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
    public const int MaxLayers = 16;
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

    private static double Radius(int x, int y) => System.Math.Sqrt((x - 7.5) * (x - 7.5) + (y - 7.5) * (y - 7.5));

    private static readonly WorkRecipe[] Recipes_ = Build().ToArray();

    public static IReadOnlyList<WorkRecipe> All => Recipes_;

    private static readonly Dictionary<int, WorkRecipe> ById = Recipes_.ToDictionary(r => r.Id);

    public static WorkRecipe? Get(int id) => ById.GetValueOrDefault(id);

    /// <summary>Beim Feuerton zuerst, was es nur aus ihm gibt, dann das Geschirr und die Gussformen (Vintage Story: alle drei Tone).</summary>
    public static IEnumerable<WorkRecipe> For(WorkKind kind) => Recipes_.Where(r => Fits(r, kind)).OrderBy(r => r.Kind == Base(kind) ? 0 : 1);

    /// <summary>Gibt es diese Vorlage in diesem Stoff? Gefäße und Gussformen formt man auch aus Feuerton.</summary>
    public static bool Fits(WorkRecipe r, WorkKind kind) => r.Kind == Base(kind) || kind == WorkKind.FireClay && r.Kind == WorkKind.Clay && Clays.Carries(r.Output.Id);

    public static IEnumerable<WorkRecipe> Making(ushort item) => Recipes_.Where(r => r.Output.Id == item);

    private static IEnumerable<WorkRecipe> Build()
    {
        int id = 0;
        WorkRecipe Make(WorkKind kind, ushort output, int count, int cost, int layers, Cell cell, int? fixedId = null)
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

        // Die Formen selbst stehen in Workpieces.Forms.cs; hier nur, in welcher Reihenfolge sie zählen
        yield return Make(WorkKind.Clay, ItemIds.RawVessel, 1, 0, MaxLayers, Middle(StorageVessel, 12, 12));
        // Die Waschpfanne ist seit Vintage-Treue 7, Teil 2 aus Holz (Stamm und Messer im Raster), wie in Vintage Story
        id++; // Ziegel legt man wie in Vintage Story im Raster (4 Ton = 1), geformt werden sie nicht; die Nummer bleibt frei
        // Gussformen: volle Platte, darauf ein Rahmen mit dem Hohlraum der Form
        foreach (MoldShape s in Enum.GetValues<MoldShape>())
        {
            if ((int)s >= Metals.ShapeCount) continue; // Amboss (Teil D) und Gusseisen-Formen (Hochofen-Weg B, Teil 3) hinten angehängt
            // Der Barren hat seine eigene kleine Wanne, das Messer eine schmale Platte; die anderen brauchen das ganze Feld
            if (s == MoldShape.Ingot) yield return Make(WorkKind.Clay, Metals.RawMold(s), 1, 0, 3, Middle(IngotMold, 9, 5));
            else yield return Make(WorkKind.Clay, Metals.RawMold(s), 1, 0, 2, (x, y, l) => (s == MoldShape.Knife ? Plate(x, y, 1, 3, 14, 10) : Plate(x, y, 1, 1, 14, 14)) && (l == 0 || !ToolCavity(s, x, y)));
        }
        yield return Make(WorkKind.Clay, ItemIds.RawCrucible, 1, 0, 7, Middle((x, y, l) => Crucible(x, y, l, 7), 5, 5));
        yield return Make(WorkKind.Clay, ItemIds.RawBowl, 1, 0, 2, Middle(Bowl, 5, 5));
        yield return Make(WorkKind.Clay, ItemIds.RawCookingPot, 1, 0, 6, Middle(CookingPot, 7, 7));
        // Vintage-Treue 2: dieselben fünf Teile aus Steinbrocken (Vintage Story: Granit, Basalt, Andesit … lassen sich ebenso klopfen).
        // Hinten angehängt, damit gespeicherte Werkstücke ihre Vorlage behalten.
        foreach (FlintHead h in Enum.GetValues<FlintHead>())
            yield return Make(WorkKind.StoneKnapping, ItemRegistry.StoneHead(h), 1, 1, 1, (x, y, _) => HeadCell(h, x, y));
        id++; // wie oben: die frühere Vorlage der Feuerziegel, die Nummer bleibt frei
        yield return Make(WorkKind.Clay, ItemIds.RawOilLamp, 1, 0, 3, Middle(OilLamp, 5, 7));
        yield return Make(WorkKind.Clay, ItemIds.RawAnvilMold, 1, 0, 11, Middle(AnvilMold, 12, 16));
        // Hochofen-Weg B, Teil 3: Formen für Gusseisen (Topf, Zahnrad, Rohr), Platte und zwei Lagen Rand um den Hohlraum. Maße vorläufig.
        yield return Make(WorkKind.Clay, ItemIds.RawPotMold, 1, 0, 3, (x, y, l) => x is >= 1 and <= 14 && y is >= 1 and <= 14 && (l == 0 || !PotCavity(x, y)));
        yield return Make(WorkKind.Clay, ItemIds.RawGearMold, 1, 0, 3, (x, y, l) => x is >= 1 and <= 14 && y is >= 1 and <= 14 && (l == 0 || !GearCavity(x, y)));
        yield return Make(WorkKind.Clay, ItemIds.RawPipeMold, 1, 0, 3, (x, y, l) => x is >= 1 and <= 14 && y is >= 3 and <= 12 && (l == 0 || !PipeCavity(x, y)));
        yield return Make(WorkKind.Clay, ItemIds.RawCup, 1, 0, 5, Middle(Cup, 4, 4));
        // Jagd: sechs Pfeilspitzen aus einem Feuerstein bzw. Steinbrocken (hinten angehängt, Vorlagen-IDs bleiben)
        yield return Make(WorkKind.Knapping, ItemIds.FlintArrowhead, ArrowheadsPerStone, 1, 1, (x, y, _) => ArrowheadSet(x, y));
        yield return Make(WorkKind.StoneKnapping, ItemIds.StoneArrowhead, ArrowheadsPerStone, 1, 1, (x, y, _) => ArrowheadSet(x, y));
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
            yield return Make(kind, arrowhead, ArrowheadsPerStone, 1, 1, (x, y, _) => ArrowheadSet(x, y), arrowhead);
        }
        // Schmuck: ihre Nummer ist die Kennung des rohen Stücks wie bei den Werkstoffen
        yield return Make(WorkKind.Clay, ItemIds.RawFlowerPot, 1, 0, 7, Middle(FlowerPot, 6, 6), ItemIds.RawFlowerPot);
        yield return Make(WorkKind.Clay, ItemIds.RawFlowerBowl, 1, 0, 4, Middle(FlowerBowl, 12, 12), ItemIds.RawFlowerBowl);
        // Moderne: flache Wanne für eine Glasscheibe; ihre Nummer ist die Kennung der Form wie bei den Werkstoffen
        yield return Make(WorkKind.Clay, ItemIds.RawPaneMold, 1, 0, 2, (x, y, l) => x is >= 1 and <= 14 && y is >= 3 and <= 13 && (l == 0 || !PaneCavity(x, y)), ItemIds.RawPaneMold);
        yield return Make(WorkKind.Clay, ItemIds.RawCrock, 1, 0, 7, Middle(Crock, 5, 5), ItemIds.RawCrock);
        yield return Make(WorkKind.Clay, Stowage.RawJug, 1, 0, 9, Middle(StowageJug, 8, 7), Stowage.RawJug); // Paket Chests
        yield return Make(WorkKind.Clay, Content.WaterCans.Raw, 1, 0, 8, Middle(WateringCan, 9, 15), Content.WaterCans.Raw); // Paket Water
        // Acht Dachziegel nebeneinander, eine Schicht hoch, unten rund
        yield return Make(WorkKind.Clay, ItemIds.RawRoofTile, RoofingItems.TilesFormed, 0, 1, (x, y, _) => RoofTileCell(x, y), ItemIds.RawRoofTile);
        // Bauen und Deko: rohe Keramikfliesen, zwei Platten; aus rotem Ton wird die rote (GlazeIds.ByClay), Feuerton hat eine eigene Vorlage
        yield return Make(WorkKind.Clay, Content.GlazeIds.RawTileBlue, Content.GlazeIds.TilesFormed, 0, 1, (x, y, _) => Content.GlazeIds.FormCell(x, y), Content.GlazeIds.RawTileBlue);
        yield return Make(WorkKind.FireClay, Content.GlazeIds.RawTileFire, Content.GlazeIds.TilesFormed, 0, 1, (x, y, _) => Content.GlazeIds.FormCell(x, y), Content.GlazeIds.RawTileFire);
        // Bauen und Deko: Dachziegel aus Feuerton in der Form der anderen (aus rotem Ton macht es DecoRoofIds.ByClay)
        yield return Make(WorkKind.FireClay, Content.DecoRoofIds.RawFire, RoofingItems.TilesFormed, 0, 1, (x, y, _) => RoofTileCell(x, y), Content.DecoRoofIds.RawFire);
        // Fernwaffen: Platte mit acht runden Mulden und einer Gießrinne dazwischen
        yield return Make(WorkKind.Clay, ItemIds.RawBallMold, 1, 0, 2, (x, y, l) => x is >= 1 and <= 14 && y is >= 3 and <= 12 && (l == 0 || !BallCavity(x, y)), ItemIds.RawBallMold);
        // Paket Erze: Plättchen, die Köpfe der Suchwerkzeuge und der tiefe Stielhammerkopf, feste Nummern wie Scheibe und Kugeln
        foreach (var s in Content.OreIds.MoldShapes)
        {
            ushort raw = Metals.RawMold(s);
            yield return Make(WorkKind.Clay, raw, 1, 0, s == MoldShape.HelveHead ? 3 : 2, (x, y, l) => OreMoldPlate(s, x, y) && (l == 0 || !MoldCavity(s, x, y)), raw);
        }
        // Paket Music: die Okarina, ein hohler Bauch mit Mundstück
        yield return Make(WorkKind.Clay, Content.MusicIds.RawOcarina, 1, 0, 3, Middle(OcarinaCell, 9, 6), Content.MusicIds.RawOcarina);
        // Paket Music: die Form der Turmglocke, tief wie eine halbe Glocke
        yield return Make(WorkKind.Clay, Content.MusicIds.RawBellMold, 1, 0, 4, (x, y, l) => x is >= 1 and <= 14 && y is >= 1 and <= 14 && (l == 0 || !MoldCavity(MoldShape.Bell, x, y)), Content.MusicIds.RawBellMold);
        // Lehmbackofen aus Feuerton. Er trocknet beim ersten Anheizen
        yield return Make(WorkKind.FireClay, BlockIds.ClayOven, 1, 0, MaxLayers, Oven, BlockIds.ClayOven);
        // Bogenbau: drei Stäbe aus Bogenholz; ihre Nummer ist die Kennung des Stabs
        foreach (var (stave, cost) in Staves) yield return Make(WorkKind.Carving, stave, 1, cost, 1, (x, y, _) => StaveCell(stave, x, y), stave);
        // Mehrere auf einmal
        foreach (var (number, output, count, layers, form) in Sets()) yield return Make(WorkKind.Clay, output, count, 0, layers, form, number);
    }

    /// <summary>Die acht Dachziegel der Vorlage, unten rund.</summary>
    private static bool RoofTileCell(int x, int y) => x % 4 != 3 && y is >= 1 and <= 14 && y % 8 != 7 && y % 8 != 0 && (y % 8 != 6 || x % 4 == 1);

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

    /// <summary>
    /// Liegt dieser Würfel im rohen Stein? Eine Platte von 10 × 10 mit angeschlagenen Ecken; jede Form passt hinein, so sieht er vor und nach der Wahl der
    /// Vorlage gleich aus.
    /// </summary>
    public static bool SlabCell(int x, int y) => Plate(x, y, 3, 3, 10, 10) && !(x is 3 or 12 && y is 3 or 12);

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
    /// Formen geht nur in der aktuellen Schicht und setzt nur im Rechteck um ihre Vorlage (<see cref="WorkRecipe.Area"/>), höchstens
    /// <paramref name="stock"/> neue Würfel (beim Server der bezahlte, noch nicht gesetzte Ton).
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
        if (layer != CurrentLayer()) return WorkResult.Nothing;
        var area = Workpieces.Stroke(x, y, brush).Cut(add ? r.Area(layer) : Whole);
        bool changed = false;
        for (int cy = area.Y0; cy <= area.Y1; cy++)
        for (int cx = area.X0; cx <= area.X1; cx++)
        {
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

    private static readonly CellArea Whole = new(0, 0, Workpieces.Size - 1, Workpieces.Size - 1);

    /// <summary>Formen: wie viele Würfel dieser Pinselstrich in der aktuellen Schicht neu setzen würde.</summary>
    public int CountToSet(int x, int y, int layer, int brush) =>
        layer == CurrentLayer() && Template is { } r ? CountMissing(Workpieces.Stroke(x, y, brush).Cut(r.Area(layer)), layer, _ => true) : 0;

    /// <summary>So viele Würfel setzt ein Klick mit „Schicht übernehmen“ höchstens (Vintage Story).</summary>
    public const int CopiesPerClick = 4;

    /// <summary>Formen: wie viele Würfel <see cref="CopyLayerBelow"/> in der aktuellen Schicht neu setzen würde.</summary>
    public int CountToCopy(int layer) =>
        layer > 0 && layer == CurrentLayer() && Template is { } r
            ? System.Math.Min(CopiesPerClick, CountMissing(r.Area(layer), layer, i => Cells[i - Workpieces.Size * Workpieces.Size])) : 0;

    private int CountMissing(CellArea area, int layer, Func<int, bool> want)
    {
        int n = 0;
        for (int y = area.Y0; y <= area.Y1; y++)
        for (int x = area.X0; x <= area.X1; x++)
            if (Workpieces.Index(x, y, layer) is var i && !Cells[i] && want(i)) n++;
        return n;
    }

    /// <summary>Formen: wo in der aktuellen Schicht etwas zu tun sein kann, das Rechteck der Vorlage und was in alten Stücken daneben liegt.</summary>
    public CellArea Reach()
    {
        int layer = CurrentLayer();
        var area = Template?.Area(layer) ?? CellArea.None;
        for (int y = 0; y < Workpieces.Size; y++)
        for (int x = 0; x < Workpieces.Size; x++)
            if (At(x, y, layer)) area = area.With(x, y);
        return area;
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
    /// Formen: die Schicht darunter auf die aktuelle Schicht übertragen, soweit sie in das Rechteck ihrer Vorlage passt. Wie in Vintage Story kommen
    /// je Aufruf höchstens <see cref="CopiesPerClick"/> Würfel dazu (und höchstens <paramref name="stock"/>), Reihe für Reihe; weggenommen wird
    /// dabei nichts.
    /// </summary>
    public WorkResult CopyLayerBelow(int layer, int stock = int.MaxValue)
    {
        if (!Workpieces.IsClay(Kind) || Template is not { } r || layer <= 0 || layer != CurrentLayer()) return WorkResult.Nothing;
        var area = r.Area(layer);
        int room = System.Math.Min(stock, CopiesPerClick), left = room;
        for (int x = area.X0; x <= area.X1 && left > 0; x++)
        for (int y = area.Y0; y <= area.Y1 && left > 0; y++)
        {
            int i = Workpieces.Index(x, y, layer);
            if (Cells[i] || !Cells[Workpieces.Index(x, y, layer - 1)]) continue;
            Cells[i] = true;
            left--;
        }
        if (left == room) return WorkResult.Nothing;
        return Matches() ? WorkResult.Done : WorkResult.Changed;
    }

    /// <summary>Formen: die unterste Schicht, die noch nicht stimmt. Nur in ihr wird gearbeitet, und an ihr zeigt das Spiel die Vorlage.</summary>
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

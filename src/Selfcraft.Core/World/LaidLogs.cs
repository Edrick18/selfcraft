using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>
/// Liegende Stämme (Wunsch des Nutzers): Umschalt und Rechtsklick legt einen Stamm längs zur Blickrichtung hin, an einer Seitenfläche ragt er waagerecht
/// von ihr weg. Je Holz zwei Achsen, jede mit ihrer gemeißelten Fassung gleich dahinter (<see cref="Chiseled"/>). Dahinter die angefangenen Stämme: Was
/// Beil und Säge übrig gelassen haben, steht als Form im Chunk wie beim Meißeln (<see cref="Rest"/>), gezählt in Zwölfteln des Stamms (<see cref="Left"/>).
/// Zuletzt die geschälten Stämme der beiden Hölzer, deren Rinde gerbt: Der aufrechte ist zugleich ihr Gegenstand, damit niemand einen Stamm zweimal schält.
/// </summary>
public static class LaidLogs
{
    public const ushort From = 12250;

    /// <summary>In so viele Teile zerfällt ein Stamm höchstens (zwölf Bretter, vier oder drei Scheite).</summary>
    public const int Parts = 12;

    /// <summary>Achse eines Stamms: aufrecht, längs X (Ost und West), längs Z (Nord und Süd).</summary>
    public const int Upright = 0, AlongX = 1, AlongZ = 2;

    /// <summary>Die Hölzer, aus denen es Stämme gibt, und ihr gesetzter Stamm. Die Reihenfolge legt die Kennungen fest: nur anhängen.</summary>
    private static readonly (ushort Log, ushort Placed)[] Woods =
    [
        (BlockIds.Log, BlockIds.LogPlaced), (BlockIds.BirchLog, BlockIds.BirchLogPlaced), (BlockIds.PineLog, BlockIds.PineLogPlaced),
        (BlockIds.MapleLog, BlockIds.MapleLogPlaced), (BlockIds.LarchLog, BlockIds.LarchLogPlaced), (BlockIds.WalnutLog, BlockIds.WalnutLogPlaced),
        (BlockIds.AcaciaLog, BlockIds.AcaciaLogPlaced), (BlockIds.BaldCypressLog, BlockIds.BaldCypressLogPlaced), (BlockIds.RedwoodLog, BlockIds.RedwoodLogPlaced),
        (BlockIds.KapokLog, BlockIds.KapokLogPlaced), (BlockIds.EbonyLog, BlockIds.EbonyLogPlaced), (BlockIds.PurpleheartLog, BlockIds.PurpleheartLogPlaced),
    ];

    public const int WoodCount = 12;

    private const int PerWood = 4, PerWorked = 3;
    private const ushort WorkedFrom = From + WoodCount * PerWood, WorkedEnd = WorkedFrom + WoodCount * PerWorked;

    /// <summary>Hölzer, deren Rinde sich zu schälen lohnt (Stelle in <see cref="Woods"/>): Eiche und Akazie. Nur anhängen.</summary>
    private static readonly int[] Barked = [0, 6];

    public const int BarkedCount = 2;

    /// <summary>Geschälte Stämme, ganz, und dahinter dieselben angefangen, je Holz drei Achsen.</summary>
    private const ushort PeeledFrom = WorkedEnd, PeeledWorkedFrom = PeeledFrom + BarkedCount * PerWorked;
    public const ushort End = PeeledWorkedFrom + BarkedCount * PerWorked;

    /// <summary>Alle liegenden Stämme, die ganz sind (ohne die gemeißelten): für <see cref="Chiseled.Materials"/>.</summary>
    public static readonly ushort[] Blocks = [.. Enumerable.Range(0, WoodCount * 2).Select(i => (ushort)(From + 2 * i))];

    /// <summary>Liegender Stamm, ganz.</summary>
    public static bool Is(ushort id) => id is >= From and < WorkedFrom && (id - From & 1) == 0;

    /// <summary>Liegender Stamm, gemeißelt; sein Material ist die Kennung davor.</summary>
    public static bool IsCut(ushort id) => id is >= From and < WorkedFrom && (id - From & 1) == 1;

    /// <summary>Angefangener Stamm: ein Teil ist schon zu Feuerholz oder Brettern geworden.</summary>
    public static bool IsWorked(ushort id) => id is >= WorkedFrom and < WorkedEnd or >= PeeledWorkedFrom and < End;

    /// <summary>Stamm ohne Rinde, ganz oder angefangen.</summary>
    public static bool IsPeeled(ushort id) => id is >= PeeledFrom and < End;

    /// <summary>Die geschälten Stämme als Gegenstände.</summary>
    public static readonly ushort[] PeeledItems = [.. Enumerable.Range(0, BarkedCount).Select(i => (ushort)(PeeledFrom + i * PerWorked))];

    /// <summary>Der geschälte Stamm (Gegenstand) aus diesem Stamm, 0, wenn sich seine Rinde nicht lohnt.</summary>
    public static ushort Peeled(ushort log) => System.Array.IndexOf(Barked, Index(log)) is >= 0 and var i ? PeeledItems[i] : (ushort)0;

    /// <summary>Liegt ein Stamm hier, ganz, gemeißelt oder angefangen? Dann sitzen seine Jahresringe an den Enden (<see cref="Face"/>).</summary>
    public static bool Lies(ushort id) => id is >= From and < End && AxisOf(id) != Upright;

    /// <summary>Achse; alles andere als ein liegender Stamm steht aufrecht.</summary>
    public static int AxisOf(ushort id) => id switch
    {
        < From or >= End => Upright,
        < WorkedFrom => (id - From) % PerWood / 2 + AlongX,
        _ => (id - WorkedFrom) % PerWorked, // auch die geschälten: Alle Reihen dahinter sind je Holz drei Achsen lang
    };

    /// <summary>Der Stamm (Gegenstand) dieses Holzes mit seiner Rinde, 0 für alles, was nicht hier steht.</summary>
    public static ushort LogOf(ushort id) => id switch
    {
        < From or >= End => 0,
        < WorkedFrom => Woods[(id - From) / PerWood].Log,
        < WorkedEnd => Woods[(id - WorkedFrom) / PerWorked].Log,
        _ => Woods[Barked[(id - PeeledFrom) / PerWorked % BarkedCount]].Log,
    };

    /// <summary>Als was dieser Stamm im Gepäck liegt: der Stamm seines Holzes, geschält als der geschälte. 0 für alles, was nicht hier steht.</summary>
    public static ushort ItemOf(ushort id) => IsPeeled(id) ? Peeled(LogOf(id)) : LogOf(id);

    /// <summary>Lässt sich dieser Gegenstand hinlegen?</summary>
    public static bool CanLay(ushort item) => Index(item) >= 0 || System.Array.IndexOf(PeeledItems, item) >= 0;

    private static int Index(ushort log) => System.Array.FindIndex(Woods, w => w.Log == log || w.Placed == log);

    /// <summary>Der ganze Stamm dieses Holzes in dieser Achse, wie er gesetzt wird.</summary>
    public static ushort Laid(ushort log, int axis) => IsPeeled(log) ? (ushort)(ItemOf(log) + axis)
        : Index(log) is >= 0 and var i ? axis == Upright ? Woods[i].Placed : (ushort)(From + i * PerWood + 2 * (axis - AlongX)) : log;

    /// <summary>Der angefangene Stamm zu einem ganzen (gesetzt oder liegend) oder schon angefangenen; 0, wenn es keinen gibt.</summary>
    public static ushort Worked(ushort id) => IsWorked(id) ? id : IsPeeled(id) ? (ushort)(id + BarkedCount * PerWorked)
        : Index(Is(id) ? LogOf(id) : id) is >= 0 and var i ? (ushort)(WorkedFrom + i * PerWorked + AxisOf(id)) : (ushort)0;

    /// <summary>Der ganze Stamm, aus dem ein angefangener wurde.</summary>
    public static ushort Whole(ushort worked) => Laid(ItemOf(worked), AxisOf(worked));

    /// <summary>
    /// In welcher Achse der Stamm zu setzen ist: mit Umschalt längs zur Blickrichtung, an eine Seitenfläche waagerecht von ihr weg, sonst aufrecht.
    /// <paramref name="face"/> zählt wie <see cref="StorageParts.FaceOf"/>, 255 heißt unbekannt.
    /// </summary>
    public static int AxisFor(int face, bool sneak, double yaw) => sneak ? (Doors.FacingFromYaw(yaw) & 1) == 1 ? AlongX : AlongZ : face switch { 0 or 1 => AlongX, 4 or 5 => AlongZ, _ => Upright };

    // ---------------- Zeichnen ----------------

    /// <summary>
    /// Kachel und Vierteldrehung einer Seite (Reihenfolge der Flächen im Zeichner: oben, unten, +X, −X, +Z, −Z): die Jahresringe an den Enden, sonst Rinde, deren
    /// Maserung längs läuft. Nur für <see cref="Lies"/>.
    /// </summary>
    public static (int Tile, int Turn) Face(ushort id, int f)
    {
        var log = BlockRegistry.Get(ItemOf(id));
        bool x = AxisOf(id) == AlongX;
        return f >= 2 && f < 4 == x ? (log.TileTop, 0) : (log.TileSide, f >= 2 || x ? 1 : 0);
    }

    /// <summary>
    /// Kachel und Drehung einer Fläche im Inneren eines angefangenen Stamms: quer getrennt die Jahresringe, längs gespalten oder gesägt das frische Holz.
    /// </summary>
    public static (int Tile, int Turn) Inside(ushort worked, int f)
    {
        int axis = AxisOf(worked);
        if (f / 2 == axis switch { Upright => 0, AlongX => 1, _ => 2 }) return (BlockRegistry.Get(ItemOf(worked)).TileTop, 0);
        return (SplitTile(worked), axis == Upright ? 0 : Face(worked, f).Turn);
    }

    /// <summary>Kachel des frisch gespaltenen Holzes zu einem angefangenen Stamm.</summary>
    public static int SplitTile(ushort worked) => SplitTileOf(LogOf(worked));

    /// <summary>Dieselbe Kachel zu einem gewöhnlichen Stamm.</summary>
    public static int SplitTileOf(ushort log) => BlockRegistry.TileSplit0 + Index(log);

    /// <summary>Kacheln der geschälten Stämme hinter dem gespaltenen Holz: Mantel und Hirnholz je Holz.</summary>
    public const int PeeledTiles = BarkedCount * 2;

    private static int PeeledTile(int barked, bool end) => BlockRegistry.TileSplit0 + WoodCount + barked * 2 + (end ? 1 : 0);

    // ---------------- Was von einem angefangenen Stamm noch da ist ----------------

    /// <summary>
    /// Die Form nach einem Hieb oder Schnitt: <paramref name="left"/> Zwölftel sind noch da, abgenommen wurde auf der Seite <paramref name="side"/>
    /// (0 +X, 1 −X, 2 +Z, 3 −Z). Das Beil spaltet den aufrechten Stamm in Viertel und kürzt den liegenden, eine Kerbe zeigt, wo der nächste Hieb trifft;
    /// die Säge nimmt ein Brett nach dem anderen von der Seite. Welche Seite passt, sagt <see cref="Next"/>.
    /// </summary>
    public static byte[] Rest(int axis, int left, bool sawn, int side)
    {
        var bits = new byte[Chiseled.Bytes];
        int reach = Width(left);
        bool quarters = axis == Upright && !sawn && left % 3 == 0;
        for (int y = 0; y < Chiseled.Size; y++)
        for (int z = 0; z < Chiseled.Size; z++)
        for (int x = 0; x < Chiseled.Size; x++)
        {
            // von der abgewandten Seite (0) zur zugewandten (15)
            int along = side switch { 0 => x, 1 => 15 - x, 2 => z, _ => 15 - z }, across = side < 2 ? z : x;
            bool stays = quarters ? left switch { 9 => along < 8 || across < 8, 6 => along < 8, _ => along < 8 && across < 8 } : along < reach;
            if (stays && !sawn && Notched(axis, left, quarters, along, across, y)) stays = false;
            if (stays) bits[Chiseled.Index(x, y, z) >> 3] |= (byte)(1 << (Chiseled.Index(x, y, z) & 7));
        }
        return bits;
    }

    /// <summary>
    /// Die nächste Form eines Stamms, von dem noch <paramref name="left"/> Zwölftel bleiben. Angefangen wird auf der Seite, auf der der Spieler steht
    /// (<paramref name="dx"/>, <paramref name="dz"/> von der Mitte des Blocks aus); weiter geht es dort, wo schon etwas fehlt, auch wenn er inzwischen anderswo steht.
    /// </summary>
    public static byte[] Next(byte[]? shape, int axis, int left, bool sawn, double dx, double dz)
    {
        int first = axis == Upright ? System.Math.Abs(dx) > System.Math.Abs(dz) ? dx > 0 ? 0 : 1 : dz > 0 ? 2 : 3
            : axis == AlongX != sawn ? dx > 0 ? 0 : 1 : dz > 0 ? 2 : 3; // das Beil trennt den liegenden Stamm quer, die Säge längs
        var best = Rest(axis, left, sawn, first);
        if (shape is null) return best;
        int least = Grown(shape, best);
        foreach (int side in axis == Upright ? (int[])[first ^ 1, first ^ 2, first ^ 3] : [first ^ 1])
            if (Rest(axis, left, sawn, side) is var other && Grown(shape, other) is var grown && grown < least) (best, least) = (other, grown);
        return best;
    }

    /// <summary>So viele Würfel stünden in der neuen Form, wo schon keiner mehr steht.</summary>
    private static int Grown(byte[] old, byte[] now)
    {
        int n = 0;
        for (int i = 0; i < now.Length; i++) n += System.Numerics.BitOperations.PopCount((uint)(now[i] & ~old[i]));
        return n;
    }

    /// <summary>Breite von <paramref name="left"/> Zwölfteln in Würfeln.</summary>
    private static int Width(int left) => (int)System.Math.Round(Chiseled.Size * left / (double)Parts, System.MidpointRounding.AwayFromZero);

    /// <summary>Die Kerbe oben, wo der nächste Hieb trifft: im Hirnholz ein Spalt, auf dem liegenden Stamm ein Keil quer über den Rücken.</summary>
    private static bool Notched(int axis, int left, bool quarters, int along, int across, int y)
    {
        if (axis != Upright)
        {
            int next = Width(left - 3), deep = 15 - y;
            return left > 3 && deep < 2 && (along == next || deep == 0 && along == next + 1);
        }
        if (y < 14) return false;
        if (!quarters) return along == (left > 4 ? Width(left - 4) : 0); // in Dritteln; am letzten ist die Kante ausgefranst, so ist er nie mit einem gesägten zu verwechseln
        return left switch { 9 => along == 8 && across < 8, 6 => across == 8, _ => false };
    }

    // ---------------- Schälen ----------------

    /// <summary>In so vielen Zügen ist die Rinde ab; nach dem letzten ist es ein geschälter Stamm.</summary>
    public const int PeelStrokes = 6;

    /// <summary>Formen beim Schälen: Achse, Ende, Stand (1 bis <see cref="PeelStrokes"/> − 1). Die Rinde ist einen Würfel dick, darunter liegt das helle Holz.</summary>
    private static byte[][][] Peels => PeelBook.Value; // erst beim ersten Schälen: Es sind dreißig Formen

    private static readonly Lazy<byte[][][]> PeelBook = new(() => [.. Enumerable.Range(0, 3).Select(axis => Enumerable.Range(0, 2 * (PeelStrokes - 1)).Select(i => Peel(axis, i / (PeelStrokes - 1), i % (PeelStrokes - 1) + 1)).ToArray())]);

    private static byte[] Peel(int axis, int end, int stage)
    {
        var bits = new byte[Chiseled.Bytes];
        for (int y = 0; y < Chiseled.Size; y++)
        for (int z = 0; z < Chiseled.Size; z++)
        for (int x = 0; x < Chiseled.Size; x++)
        {
            var (along, a, b) = axis switch { AlongX => (x, y, z), AlongZ => (z, y, x), _ => (y, x, z) };
            if (end == 0) along = 15 - along; // vom oberen, östlichen oder südlichen Ende her
            bool bark = a is 0 or 15 || b is 0 or 15;
            // die Kante läuft nicht gerade: Jeder Zug reißt etwas anders ab
            int edge = Chiseled.Size * stage / PeelStrokes + (int)(Gen.Hashing.Unit(12340 + axis, a, b, end) * 3) - 1;
            if (!bark || along >= edge) bits[Chiseled.Index(x, y, z) >> 3] |= (byte)(1 << (Chiseled.Index(x, y, z) & 7));
        }
        return bits;
    }

    /// <summary>Wie weit die Rinde ab ist (Züge), 0: noch gar nicht, oder an dem Stamm ist schon gehackt oder gesägt.</summary>
    public static int PeelStage(byte[]? shape) => FindPeel(shape) is >= 0 and var i ? i % (PeelStrokes - 1) + 1 : 0;

    private static int FindPeel(byte[]? shape)
    {
        if (shape is null) return -1;
        foreach (var axis in Peels)
            for (int i = 0; i < axis.Length; i++)
                if (shape.AsSpan().SequenceEqual(axis[i])) return i;
        return -1;
    }

    /// <summary>
    /// Die nächste Form beim Schälen, null: Mit diesem Zug ist die Rinde ab. Angefangen wird am näheren Ende (<paramref name="dx"/>, <paramref name="dz"/> von der
    /// Mitte des Blocks aus), am aufrechten Stamm oben.
    /// </summary>
    public static byte[]? NextPeel(byte[]? shape, int axis, double dx, double dz)
    {
        if (FindPeel(shape) is >= 0 and var i) return i % (PeelStrokes - 1) + 1 == PeelStrokes - 1 ? null : Peels[axis][i + 1];
        bool near = axis switch { AlongX => dx > 0, AlongZ => dz > 0, _ => true };
        return Peels[axis][near ? 0 : PeelStrokes - 1];
    }

    /// <summary>Wurde dieser Rest zuletzt gesägt? Dann fehlen Bretter an der Seite und kein Viertel.</summary>
    public static bool IsSawn(byte[] shape, int axis)
    {
        int left = Left(shape);
        foreach (int side in axis switch { AlongX => (int[])[2, 3], AlongZ => [0, 1], _ => [0, 1, 2, 3] })
            if (shape.AsSpan().SequenceEqual(Rest(axis, left, true, side))) return true;
        return false;
    }

    /// <summary>Wie viele Zwölftel eines angefangenen Stamms noch da sind (1–11); solange nur Rinde fehlt, alle.</summary>
    public static int Left(byte[]? shape) =>
        shape is null || PeelStage(shape) > 0 ? Parts : System.Math.Clamp((int)System.Math.Round((Chiseled.Count(shape) + 16) * Parts / (double)Chiseled.Cells), 1, Parts - 1);

    // ---------------- Blöcke ----------------

    /// <summary>Die Blöcke dieser Reihe, aus denen der gesetzten Stämme.</summary>
    internal static IEnumerable<BlockDef> Defs(IReadOnlyList<BlockDef> all)
    {
        for (int i = 0; i < WoodCount; i++)
        {
            var (log, up) = (all[Woods[i].Log], all[Woods[i].Placed]);
            for (int axis = AlongX; axis <= AlongZ; axis++)
            {
                // von oben sieht man die Rinde: Karte und Ferne nehmen die Kacheln des Blocks
                var lying = up with
                {
                    Id = (ushort)(From + i * PerWood + 2 * (axis - AlongX)), Key = $"{log.Key}_lying_{(axis == AlongX ? "x" : "z")}", Name = log.Name + " (liegend)",
                    TileTop = up.TileSide, TileBottom = up.TileSide, ItemTile = log.ItemTile,
                };
                yield return lying;
                yield return lying with { Id = (ushort)(lying.Id + 1), Key = "chiseled_" + lying.Key, Name = lying.Name + " (gemeißelt)", Render = RenderKind.Chiseled };
            }
            for (int axis = Upright; axis <= AlongZ; axis++)
                yield return up with
                {
                    Id = (ushort)(WorkedFrom + i * PerWorked + axis), Key = $"{log.Key}_rest{(axis == Upright ? "" : axis == AlongX ? "_x" : "_z")}", Name = log.Name + " (Rest)",
                    Render = RenderKind.Chiseled, Drop = BlockIds.Air, TileTop = axis == Upright ? up.TileTop : up.TileSide, TileBottom = axis == Upright ? up.TileBottom : up.TileSide,
                    ItemTile = log.ItemTile,
                };
        }
        for (int i = 0; i < BarkedCount; i++)
        {
            var (log, up) = (all[Woods[Barked[i]].Log], all[Woods[Barked[i]].Placed]);
            int side = PeeledTile(i, false), end = PeeledTile(i, true);
            for (int n = 0; n < 2 * PerWorked; n++)
            {
                int axis = n % PerWorked;
                bool whole = n < PerWorked;
                string name = "Geschälter " + log.Name;
                yield return up with
                {
                    Id = (ushort)((whole ? PeeledFrom : PeeledWorkedFrom) + i * PerWorked + axis),
                    Key = $"{log.Key}_peeled{(whole ? "" : "_rest")}{(axis == Upright ? "" : axis == AlongX ? "_x" : "_z")}",
                    Name = whole ? axis == Upright ? name : name + " (liegend)" : name + " (Rest)",
                    Render = whole ? up.Render : RenderKind.Chiseled, Drop = whole ? PeeledItems[i] : BlockIds.Air,
                    TileTop = axis == Upright ? end : side, TileBottom = axis == Upright ? end : side, TileSide = side, ItemTile = side,
                };
            }
        }
    }
}

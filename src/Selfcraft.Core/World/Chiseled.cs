using Selfcraft.Core.Content;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>
/// Umbau Schritt 7, Teil 1: Meißeln wie in Vintage Story. Mit dem Meißel in der Hand und dem Hammer in der Nebenhand schlägt man aus
/// einem Block Würfel heraus (ein Würfel ist 1/16 Block, der Block hat 16 × 16 × 16). Der erste Schlag macht aus dem Block einen
/// gemeißelten Block desselben Materials (eigene Kennung je Material ab <see cref="First"/>, Bau-Muster); welche Würfel noch stehen,
/// steht als Form im Chunk (<see cref="Chunk.ShapeAt"/>), wird mit ihm gespeichert und mit ihm an die Spieler geschickt.
/// Würfel werden nur herausgeschlagen, nie hinzugefügt (Entscheidung des Nutzers). Seit Teil 2 richten sich Zusammenstöße
/// (<see cref="SolidIn"/>) und der Blickstrahl (<see cref="Hit"/>) nach den Würfeln, seit Teil 3 auch das Licht (<see cref="OpenFaces"/>);
/// seit Teil 4 Wasser (<see cref="WetFaces"/>), Ertrag beim Abbauen und Unterlage (<see cref="Supports"/>).
/// </summary>
public static class Chiseled
{
    public const int Size = 16;

    /// <summary>Würfel eines Blocks.</summary>
    public const int Cells = Size * Size * Size;

    /// <summary>Länge einer Form in Bytes (ein Bit je Würfel, gesetzt = steht noch).</summary>
    public const int Bytes = Cells / 8;

    /// <summary>Wählbare Breiten des Meißels in Würfeln (Taste F), wie in Vintage Story.</summary>
    public static readonly int[] Widths = [1, 2, 4, 8];

    /// <summary>
    /// Was sich meißeln lässt (wie in Vintage Story: Gestein, Holz, Bretter und Ziegel, nicht Erde, Sand, Kies oder Erz). Die Reihenfolge
    /// legt die Kennungen fest: nur anhängen.
    /// </summary>
    public static readonly ushort[] Materials =
    [
        BlockIds.Stone, BlockIds.Granite, BlockIds.Limestone, BlockIds.Sandstone, BlockIds.Slate, BlockIds.Basalt,
        BlockIds.Planks, BlockIds.Log, BlockIds.BirchLog, BlockIds.PineLog, BlockIds.MapleLog, BlockIds.LarchLog, BlockIds.WalnutLog,
        BlockIds.AcaciaLog, BlockIds.MudBrick, BlockIds.MudBrickDark, BlockIds.BrickWall, BlockIds.FireBrickWall,
        // Vintage-Treue 8, Teil 1: zweiter Bereich ab SecondFirst (neue Stämme und Bretter je Holzart; ohne Zypresse und Bambus,
        // deren Holz man nicht bekommt oder das Vintage Story nicht meißeln lässt, vorläufig)
        BlockIds.BaldCypressLog, BlockIds.RedwoodLog, BlockIds.KapokLog, BlockIds.EbonyLog, BlockIds.PurpleheartLog,
        BlockIds.BirchPlanks, BlockIds.PinePlanks, BlockIds.MaplePlanks, BlockIds.LarchPlanks, BlockIds.WalnutPlanks, BlockIds.AcaciaPlanks,
        BlockIds.BaldCypressPlanks, BlockIds.RedwoodPlanks, BlockIds.KapokPlanks, BlockIds.EbonyPlanks, BlockIds.PurpleheartPlanks,
        // Fabrikbau: die gemeißelte Fassung liegt gleich hinter dem Block (Works)
        BlockIds.SlagBrick,
        // Bauen und Einrichten: ebenso (Masonry)
        .. Masonry.Pairs,
        // Gestein: ebenso (Rocks), roh, als Quader und poliert
        .. Rocks.Pairs,
        // Edelstahl: ebenso (Stainless)
        .. Stainless.Pairs,
        // liegende Stämme: ebenso (LaidLogs)
        .. LaidLogs.Blocks,
        // Bauen und Deko: Travertin und Tuff, roh, als Quader und poliert (StoneRocks)
        .. StoneRocks.Pairs,
        // Schieferton, Schlackegestein und die bearbeiteten Steine der übrigen Gesteine (MoreRocks)
        .. MoreRocks.Pairs,
        // Glas, Fachwerk, Mauern, Fliesen und die übrigen Baustoffe (MoreCuts), eigene Kennungen ab HandIds.Cut
        .. MoreCuts.Materials,
    ];

    /// <summary>Ab dieser Stelle gelten die Kennungen von <see cref="MoreCuts"/>.</summary>
    private static readonly int MoreFrom = Materials.Length - MoreCuts.Materials.Length;

    /// <summary>So viele Materialien liegen im ersten Bereich (Umbau Schritt 7, 414–431) und im zweiten (466–481).</summary>
    public const int FirstCount = 18, SecondCount = 16;

    /// <summary>Erste Kennung der gemeißelten Blöcke (gleich nach den Teilen an der Lagerleitung).</summary>
    public static readonly ushort First = (ushort)(StorageParts.Last + 1);

    /// <summary>Erste Kennung des zweiten Bereichs (gleich nach den Brettern je Holzart).</summary>
    public const ushort SecondFirst = BlockIds.StackedBamboo + 1;

    /// <summary>Letzte Kennung des zweiten Bereichs. Was danach in der Liste steht, gehört zum Fabrikbau (<see cref="Works.IsCut"/>).</summary>
    public const ushort Last = SecondFirst + SecondCount - 1;

    /// <summary>Hat der Block eine Form? Gemeißelte Blöcke und der offene Konstruktionsblock (<see cref="Constructs"/>), der sein eigenes Material ist.</summary>
    public static bool Is(ushort id) => id >= First && id < First + FirstCount || id >= SecondFirst && id <= Last || Works.IsCut(id) || Masonry.IsCut(id) || Rocks.IsCut(id) || Stainless.IsCut(id) || LaidLogs.IsCut(id) || LaidLogs.IsWorked(id) || ShroomLogs.Is(id) || id == BlockIds.Construct || MoreCuts.IsCut(id);

    /// <summary>Kennung zum Material an dieser Stelle der Liste.</summary>
    private static ushort IdAt(int i) =>
        (ushort)(i >= MoreFrom ? Content.HandIds.Cut + i - MoreFrom : i < FirstCount ? First + i : i < FirstCount + SecondCount ? SecondFirst + i - FirstCount : Materials[i] + 1);

    /// <summary>Material eines gemeißelten Blocks (der Block, aus dem er geschlagen wurde).</summary>
    public static ushort MaterialOf(ushort id) => id == BlockIds.Construct ? id : MoreCuts.IsCut(id) ? MoreCuts.MaterialOf(id) : LaidLogs.IsWorked(id) ? LaidLogs.Whole(id) : ShroomLogs.Is(id) ? ShroomLogs.Whole(id) : LaidLogs.IsCut(id) || Works.IsCut(id) || Masonry.IsCut(id) || Rocks.IsCut(id) || Stainless.IsCut(id) ? (ushort)(id - 1) : Materials[id >= SecondFirst ? id - SecondFirst + FirstCount : id - First];

    /// <summary>Bei einem gemeißelten Block sein Material, sonst der Block selbst.</summary>
    public static ushort Base(ushort id) => Is(id) ? MaterialOf(id) : id;

    /// <summary>Der gemeißelte Block zu einem Material, 0 wenn es sich nicht meißeln lässt. Gesetzte Stämme sind dasselbe Holz wie gewachsene.</summary>
    public static ushort Of(ushort material)
    {
        int i = System.Array.IndexOf(Materials, material);
        if (i >= 0) return IdAt(i);
        if (MoreCuts.IsPart(material)) return Of(Shapes.MaterialOf(material)); // Treppe, Halbblock
        if (LaidLogs.IsWorked(material) || LaidLogs.IsPeeled(material) || ShroomLogs.Is(material) || DeadWood.Is(material)) return 0; // was Beil und Säge übrig ließen, zählt nach seiner Größe; der geschälte Stamm bleibt ganz
        return !Trees.IsPlacedLog(material) ? (ushort)0 : Of(Trees.DefOf(material)!.Log);
    }

    /// <summary>Kann man hier den Meißel ansetzen (meißelbares Material oder schon gemeißelt)?</summary>
    public static bool CanChisel(ushort id) => Is(id) && !LaidLogs.IsWorked(id) && !ShroomLogs.Is(id) || Of(id) != 0;

    public static int Index(int x, int y, int z) => (y * Size + z) * Size + x;

    /// <summary>Ein voller Block: alle Würfel stehen.</summary>
    public static byte[] Full()
    {
        var bits = new byte[Bytes];
        System.Array.Fill(bits, (byte)0xFF);
        return bits;
    }

    public static bool Get(byte[] bits, int x, int y, int z)
    {
        int i = Index(x, y, z);
        return (bits[i >> 3] >> (i & 7) & 1) != 0;
    }

    private static void Clear(byte[] bits, int x, int y, int z)
    {
        int i = Index(x, y, z);
        bits[i >> 3] &= (byte)~(1 << (i & 7));
    }

    /// <summary>Wie viele Würfel noch stehen.</summary>
    public static int Count(byte[] bits)
    {
        int n = 0;
        foreach (byte b in bits) n += System.Numerics.BitOperations.PopCount(b);
        return n;
    }

    // ---------------- Teil 4: Unterlage ----------------

    /// <summary>Teil 4: Steht die oberste Würfelschicht ganz (dann trägt der Block eine Fackel oder Pflanze wie ein voller)?</summary>
    public static bool TopFull(byte[] bits)
    {
        for (int z = 0; z < Size; z++)
        for (int x = 0; x < Size; x++)
            if (!Get(bits, x, Size - 1, z)) return false;
        return true;
    }

    /// <summary>Wie viel von der äußersten Schicht einer Wandseite noch da ist (0 bis 1); die Richtung zeigt vom Block nach außen.</summary>
    public static double SideLeft(byte[] bits, int dx, int dz)
    {
        int left = 0, edge = dx + dz > 0 ? Size - 1 : 0;
        for (int y = 0; y < Size; y++)
        for (int i = 0; i < Size; i++)
            if (dx != 0 ? Get(bits, edge, y, i) : Get(bits, i, y, edge)) left++;
        return left / (double)(Size * Size);
    }

    /// <summary>
    /// Teil 4: Trägt der Block an <paramref name="below"/> etwas, das Halt braucht? Volle Blöcke wie bisher (<see cref="BlockRegistry.CanSupport"/>),
    /// gemeißelte, wenn ihre oberste Schicht ganz steht.
    /// </summary>
    public static bool Supports(IBlockAccess world, BlockPos below)
    {
        ushort id = world.GetBlock(below.X, below.Y, below.Z);
        if (BlockRegistry.CanSupport(id) || Bodies.TopFull(world, below, id)) return true;
        if (!Is(id)) return false;
        var bits = world is IShapeAccess shapes ? shapes.ShapeAt(below) : null;
        return bits is null || TopFull(bits);
    }

    // ---------------- Teil 3: Licht nach der Form ----------------

    /// <summary>
    /// Wie viel Licht ein gemeißelter Block mit offenen Seiten schluckt (vorläufig von Claude: 1, zusätzlich zur 1 je Block; Himmelslicht
    /// fällt deshalb nicht ungeschwächt hindurch). Ohne offene Seiten schluckt er alles wie der volle Block.
    /// </summary>
    public const int PassOpacity = 1;

    /// <summary>Bit je Seite in der Reihenfolge der Flächen im Zeichner: oben, unten, +X, −X, +Z, −Z.</summary>
    public const int FaceUp = 1, FaceDown = 2, FacePosX = 4, FaceNegX = 8, FacePosZ = 16, FaceNegZ = 32;

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<byte[], object> OpenCache = new();

    /// <summary>
    /// Teil 3: Seiten, durch die Licht in den Block und weiter kann. Eine Seite ist offen, wenn ein zusammenhängender Hohlraum (Würfel, die
    /// über eine Fläche aneinanderstoßen) sie berührt und dazu noch eine andere Seite: Durch ein Fenster fällt Licht, eine Rille, die nur
    /// oben offen ist, lässt keins in die Wand. Formen werden nie verändert (Kopie beim Schreiben), deshalb wird das Ergebnis je Form gemerkt.
    /// </summary>
    public static int OpenFaces(byte[] bits) => Faces(bits) & 63;

    /// <summary>
    /// Teil 4: Seiten, über die Wasser in den Block und hinaus kann: jede, die ein Hohlraum berührt, auch wenn er sonst nirgends hinführt
    /// (in ein Becken oben fällt Wasser hinein, ein dichter Block bleibt trocken).
    /// </summary>
    public static int WetFaces(byte[] bits) => Faces(bits) >> 6 & 63;

    /// <summary>
    /// Rauchabzug (<see cref="Flues"/>): Geht ein Loch von unten nach oben durch den Block, das keine seiner vier Seiten berührt? Verzierungen am
    /// Rand stören nicht, solange kein zweites Loch von unten zu einer Seite führt.
    /// </summary>
    public static bool IsFlue(byte[] bits) => (Faces(bits) & FlueBit) != 0;

    private const int FlueBit = 1 << 12;

    private static int Faces(byte[] bits)
    {
        if (OpenCache.TryGetValue(bits, out var cached)) return (int)cached;
        int faces = ComputeFaces(bits);
        OpenCache.AddOrUpdate(bits, faces);
        return faces;
    }

    /// <summary>Offene Seiten (Bits 0–5), vom Wasser erreichbare Seiten (Bits 6–11) und ob der Block ein Rauchabzug ist (Bit 12).</summary>
    private static int ComputeFaces(byte[] bits)
    {
        var seen = new bool[Cells];
        var stack = new Stack<int>();
        int open = 0, wet = 0;
        bool flue = false, leak = false;
        for (int start = 0; start < Cells; start++)
        {
            int sx = start % Size, sz = start / Size % Size, sy = start / (Size * Size);
            if (seen[start] || Get(bits, sx, sy, sz)) continue;
            // Hohlraum von hier aus füllen und merken, welche Seiten er berührt
            int touched = 0;
            seen[start] = true;
            stack.Push(start);
            while (stack.Count > 0)
            {
                int i = stack.Pop();
                int x = i % Size, z = i / Size % Size, y = i / (Size * Size);
                if (y == Size - 1) touched |= FaceUp;
                if (y == 0) touched |= FaceDown;
                if (x == Size - 1) touched |= FacePosX;
                if (x == 0) touched |= FaceNegX;
                if (z == Size - 1) touched |= FacePosZ;
                if (z == 0) touched |= FaceNegZ;
                for (int d = 0; d < 6; d++)
                {
                    int nx = x + (d == 0 ? 1 : d == 1 ? -1 : 0), ny = y + (d == 2 ? 1 : d == 3 ? -1 : 0), nz = z + (d == 4 ? 1 : d == 5 ? -1 : 0);
                    if ((uint)nx >= Size || (uint)ny >= Size || (uint)nz >= Size) continue;
                    int n = Index(nx, ny, nz);
                    if (seen[n] || Get(bits, nx, ny, nz)) continue;
                    seen[n] = true;
                    stack.Push(n);
                }
            }
            if (System.Numerics.BitOperations.PopCount((uint)touched) >= 2) open |= touched;
            wet |= touched;
            flue |= touched == (FaceUp | FaceDown);
            leak |= (touched & FaceDown) != 0 && (touched & ~(FaceUp | FaceDown)) != 0;
        }
        return open | wet << 6 | (flue && !leak ? FlueBit : 0);
    }

    /// <summary>Gültige Breite des Meißels?</summary>
    public static bool IsWidth(int width) => System.Array.IndexOf(Widths, width) >= 0;

    /// <summary>
    /// Der Würfel (<paramref name="width"/> breit), den ein Schlag auf den Würfel (x, y, z) herausschlägt: wie in Vintage Story am Raster
    /// seiner Breite ausgerichtet (bei 4 also die Viertel des Blocks).
    /// </summary>
    public static (int X, int Y, int Z) Snap(int x, int y, int z, int width) => (x / width * width, y / width * width, z / width * width);

    /// <summary>
    /// Schlägt den Würfel aus <paramref name="bits"/> heraus (ändert das Feld) und gibt zurück, wie viele Würfel dabei fielen.
    /// </summary>
    public static int Carve(byte[] bits, int x, int y, int z, int width)
    {
        var (x0, y0, z0) = Snap(x, y, z, width);
        int removed = 0;
        for (int cy = y0; cy < y0 + width; cy++)
        for (int cz = z0; cz < z0 + width; cz++)
        for (int cx = x0; cx < x0 + width; cx++)
        {
            if (!Get(bits, cx, cy, cz)) continue;
            Clear(bits, cx, cy, cz);
            removed++;
        }
        return removed;
    }

    /// <summary>
    /// Der erste stehende Würfel auf dem Blickstrahl. <paramref name="origin"/> ist das Auge relativ zur Blockecke (in Blöcken),
    /// <paramref name="dir"/> die Blickrichtung; <paramref name="bits"/> null heißt voller Block. Null, wenn der Strahl keinen trifft.
    /// </summary>
    public static (int X, int Y, int Z)? Pick(byte[]? bits, Vec3d origin, Vec3d dir) =>
        Hit(bits, origin, dir) is { } h ? (h.X, h.Y, h.Z) : null;

    /// <summary>
    /// Teil 2: wie <see cref="Pick"/>, dazu die Seite des Würfels, durch die der Strahl eintritt (Normale), und der Weg bis dorthin
    /// (in Längen von <paramref name="dir"/> mal Blöcke, bei einer Richtung der Länge 1 also Blöcke).
    /// </summary>
    public static (int X, int Y, int Z, int Nx, int Ny, int Nz, double T)? Hit(byte[]? bits, Vec3d origin, Vec3d dir)
    {
        double[] o = [origin.X * Size, origin.Y * Size, origin.Z * Size];
        double[] d = [dir.X, dir.Y, dir.Z];
        double tmin = 0, tmax = double.MaxValue;
        int enterAxis = -1;
        for (int a = 0; a < 3; a++)
        {
            if (System.Math.Abs(d[a]) < 1e-12)
            {
                if (o[a] < 0 || o[a] > Size) return null;
                continue;
            }
            double t1 = (0 - o[a]) / d[a], t2 = (Size - o[a]) / d[a];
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
        int hitAxis = enterAxis;
        double t = tmin;
        for (int guard = 0; guard < 3 * Size + 3; guard++)
        {
            if (bits is null || Get(bits, cell[0], cell[1], cell[2]))
            {
                // Normale: gegen die Schrittrichtung der Achse, über die der Strahl in diesen Würfel kam (beginnt er im Block: keine)
                int nx = hitAxis == 0 ? -step[0] : 0, ny = hitAxis == 1 ? -step[1] : 0, nz = hitAxis == 2 ? -step[2] : 0;
                return (cell[0], cell[1], cell[2], nx, ny, nz, t / Size);
            }
            int axis = tNext[0] < tNext[1] ? (tNext[0] < tNext[2] ? 0 : 2) : (tNext[1] < tNext[2] ? 1 : 2);
            cell[axis] += step[axis];
            if (cell[axis] < 0 || cell[axis] >= Size) return null;
            t = tNext[axis];
            hitAxis = axis;
            tNext[axis] += tDelta[axis];
        }
        return null;
    }

    /// <summary>
    /// Teil 2: Berührt der Quader (Weltkoordinaten, Grenzen ausschließlich) einen festen Block an (x, y, z)? Volle Blöcke ganz, gemeißelte
    /// nur mit ihren stehenden Würfeln (wenn die Welt Formen kennt, <see cref="IShapeAccess"/>), Förderband und Bandrolle nur bis zur Oberfläche
    /// ihres Riemens (<see cref="Items.Belt.SurfaceAt"/>), Holzkohle und Feuerholz bis zur obersten Lage; unter dem Riemen ist die Schlaufe zwar offen, aber niedriger als jede Gestalt, die hineinpasste.
    /// Gefäße, Geräte, Achsen und Haufen haben ihren eigenen Körper (<see cref="Bulk"/>), auch wenn sie nicht als fest gelten; ohne <paramref name="bulk"/> zählen sie nicht.
    /// </summary>
    public static bool SolidIn(IBlockAccess world, int x, int y, int z, double minX, double minY, double minZ, double maxX, double maxY, double maxZ, bool bulk = true)
    {
        if (world is ChunkMap { Beams.Count: > 0 } map && map.Beams.Touches(x, y, z, minX, minY, minZ, maxX, maxY, maxZ)) return true; // freie Stützbalken
        if (world is ChunkMap { Spans.HasBodies: true } span && span.Spans.Touches(x, y, z, minX, minY, minZ, maxX, maxY, maxZ)) return true; // Hängebrücken und Klappen
        ushort id = world.GetBlock(x, y, z);
        if (Bulk.Has(id)) return bulk && Bulk.SolidIn(world, id, x, y, z, minX, minY, minZ, maxX, maxY, maxZ);
        if (!BlockRegistry.IsSolid(id)) return false;
        if (Items.Belt.IsLane(id)) return Items.Belt.SolidIn(world, id, x, y, z, minX, minY, minZ, maxX, maxY, maxZ); // Band und Rolle: fest bis zur Oberfläche des Riemens, darüber frei
        if (Glazing.IsThin(id)) return Glazing.SolidIn(world, id, x, y, z, minX, minY, minZ, maxX, maxY, maxZ); // Scheibe, Fenster, Glasdach
        if (Bodies.Is(id)) return Bodies.SolidIn(world, id, x, y, z, minX, minY, minZ, maxX, maxY, maxZ); // Bauteile, Möbel, Ablagen, Schmuck
        if (Gates.Is(id)) return Gates.SolidIn(id, x, y, z, minX, minY, minZ, maxX, maxY, maxZ); // Falltür und Hubtor: nur die dünne Platte
        if (Doors.IsDoor(id)) return Gates.Touches(Doors.Leaf(id), x, y, z, minX, minY, minZ, maxX, maxY, maxZ); // geschlossene Tür: nur das Blatt
        if (BigGates.Is(id)) return BigGates.Box(id) is { } leaf && Gates.Touches(leaf, x, y, z, minX, minY, minZ, maxX, maxY, maxZ); // großes Tor: ebenso
        if (!Is(id) || world is not IShapeAccess shapes || shapes.ShapeAt(new BlockPos(x, y, z)) is not { } bits) return true;
        const double e = 1e-7;
        int x0 = System.Math.Max(0, (int)System.Math.Floor((minX - x) * Size + e)), x1 = System.Math.Min(Size - 1, (int)System.Math.Ceiling((maxX - x) * Size - e) - 1);
        int y0 = System.Math.Max(0, (int)System.Math.Floor((minY - y) * Size + e)), y1 = System.Math.Min(Size - 1, (int)System.Math.Ceiling((maxY - y) * Size - e) - 1);
        int z0 = System.Math.Max(0, (int)System.Math.Floor((minZ - z) * Size + e)), z1 = System.Math.Min(Size - 1, (int)System.Math.Ceiling((maxZ - z) * Size - e) - 1);
        for (int cy = y0; cy <= y1; cy++)
        for (int cz = z0; cz <= z1; cz++)
        for (int cx = x0; cx <= x1; cx++)
            if (Get(bits, cx, cy, cz)) return true;
        return false;
    }

    /// <summary>
    /// Stufe 2: Eine Schräge (oder die Rampe der Rolle an ihrem Fuß) im Block (x, y, z) reicht am höheren Rand bis in den Block darüber. Berührt der Quader diesen Überstand?
    /// Die Körper fragen damit zusätzlich die Reihe unter ihren Füßen (<see cref="Items.Belt.SpillIn"/>).
    /// </summary>
    public static bool SlopeSpillIn(IBlockAccess world, int x, int y, int z, double minX, double minY, double minZ, double maxX, double maxY, double maxZ) =>
        Items.Belt.SpillIn(world, world.GetBlock(x, y, z), x, y, z, minX, minY, minZ, maxX, maxY, maxZ);

    /// <summary>Teil 2: Grenzen der stehenden Würfel (in Würfeln, Ende ausschließlich), für den Rahmen um den Block; leer: der ganze Block.</summary>
    public static (int X0, int Y0, int Z0, int X1, int Y1, int Z1) Bounds(byte[] bits)
    {
        int x0 = Size, y0 = Size, z0 = Size, x1 = 0, y1 = 0, z1 = 0;
        for (int y = 0; y < Size; y++)
        for (int z = 0; z < Size; z++)
        for (int x = 0; x < Size; x++)
        {
            if (!Get(bits, x, y, z)) continue;
            x0 = System.Math.Min(x0, x); y0 = System.Math.Min(y0, y); z0 = System.Math.Min(z0, z);
            x1 = System.Math.Max(x1, x + 1); y1 = System.Math.Max(y1, y + 1); z1 = System.Math.Max(z1, z + 1);
        }
        return x0 > x1 ? (0, 0, 0, Size, Size, Size) : (x0, y0, z0, x1, y1, z1);
    }

    /// <summary>Die Blöcke der gemeißelten Materialien eines Bereichs (0 ab <see cref="First"/>, 1 ab <see cref="SecondFirst"/>), lückenlos.</summary>
    internal static IEnumerable<BlockDef> Defs(IReadOnlyList<BlockDef> defs, int range)
    {
        foreach (ushort material in range == 0 ? Materials[..FirstCount] : Materials[FirstCount..(FirstCount + SecondCount)])
        {
            var def = defs[material];
            yield return def with
            {
                Id = Of(material), Key = "chiseled_" + def.Key, Name = def.Name + " (gemeißelt)", Render = RenderKind.Chiseled,
                ItemTile = def.ItemTile,
            };
        }
    }
}

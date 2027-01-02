using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    /// <summary>Zäune und ihre Tore (Regeln in <see cref="Fences"/> und <see cref="Gates"/>), 14400–14899. Der Flechtzaun steht vorn bei den alten Blöcken.</summary>
    public const ushort FencesFrom = 14400;

    /// <summary>Bretterzaun je Holzart in der Reihenfolge von <see cref="Trees.AllPlanks"/>; grober Zaun ebenso, ohne die letzten zwei (Ebenholz, Purpurherz).</summary>
    public const ushort BoardFence = FencesFrom, RoughFence = BoardFence + Fences.BoardWoods;

    public const ushort BambooFence = RoughFence + Fences.RoughWoods, StoneFence = BambooFence + 1, IronFence = StoneFence + 1, FencesEnd = IronFence + 1;

    /// <summary>Das Flechtzauntor (<see cref="FenceGate"/>) mit der Angel rechts: 8 Zustände. Die mit der Angel links stehen bei den Falltüren.</summary>
    public const ushort FenceGateRight = 14432;

    /// <summary>Zauntore: je 16 Zustände (Angel rechts × 8 + offen × 4 + Richtung, in die sie aufschwingen).</summary>
    public const ushort BoardGate = FenceGateRight + Gates.FenceStates, RoughGate = BoardGate + Fences.BoardWoods * Gates.FenceGateStates,
        BambooGate = RoughGate + Fences.RoughWoods * Gates.FenceGateStates, IronGate = BambooGate + Gates.FenceGateStates, FenceGatesEnd = IronGate + Gates.FenceGateStates;
}

/// <summary>Bauart eines Zauns und seines Tors.</summary>
public enum FenceKind : byte { Wattle, Board, Rough, Bamboo, Stone, Iron, Grave, Wire, Mesh, Barbed, Strand }

/// <summary>
/// Zäune wie in Vintage Story: Flechtzaun, Bretterzaun und grober Zaun aus vielen Hölzern, Bambuszaun, Steinzaun und Eisenzaun. Alle verhalten
/// sich gleich: Sie verbinden sich untereinander, mit Zauntoren, Türen und vollen Blöcken, und weder Mensch noch Tier springt hinüber.
///
/// <para><b>Körper:</b> ein Pfosten in der Mitte und zu jeder verbundenen Seite ein Feld (<see cref="Boxes"/>); daran stößt ein Spieler. Tiere und
/// Monster hält die ganze Zelle auf (<see cref="Gates.HoldsAnimals"/>), damit ein Pferch auch dann dicht ist, wenn zwei Zäune nur über Eck stehen.</para>
///
/// <para><b>Höhe:</b> Für Spieler reicht ein Zaun bis <see cref="Reach"/> über seinen Boden (<see cref="Over"/>), denn ein Sprung geht 1,4 Blöcke hoch.
/// Wer von weiter oben auf ihn fällt, rutscht seitlich hinunter (<see cref="WayOff"/>).</para>
/// </summary>
public static class Fences
{
    /// <summary>So viele Holzarten hat der Bretterzaun und so viele der grobe Zaun.</summary>
    public const int BoardWoods = 12, RoughWoods = 10;

    /// <summary>Bis so hoch über seinen Boden (Blöcke) hält ein Zaun oder geschlossenes Zauntor einen Spieler auf.</summary>
    public const double Reach = 1.5;

    /// <summary>So schnell (Blöcke je Sekunde) rutscht man von einem Zaun hinunter.</summary>
    public const double SlideSpeed = 5;

    // ---------------- Kennungen ----------------

    /// <summary>Ist das ein Zaun, gleich welcher Art? Tore zählen nicht dazu (<see cref="Gates.IsFenceGate"/>).</summary>
    public static bool Is(ushort id) => id == BlockIds.WattleFence || id >= BlockIds.FencesFrom && id < BlockIds.FencesEnd || Content.StoneWalls.IsFence(id) || MoreWoods.IsFence(id) || id == BlockIds.CoralFence || Graves.IsFence(id) || PastureIds.IsFence(id);

    /// <summary>Alle Zäune, der Flechtzaun zuerst, die Steinzäune je Gestein (<see cref="Content.StoneWalls"/>) zuletzt.</summary>
    public static IEnumerable<ushort> All => [BlockIds.WattleFence, .. Enumerable.Range(BlockIds.FencesFrom, BlockIds.FencesEnd - BlockIds.FencesFrom).Select(i => (ushort)i),
        .. Content.StoneWalls.Fences, .. Enumerable.Range(0, MoreWoods.FenceKinds).Select(MoreWoods.Fence), BlockIds.CoralFence, .. Graves.Fences, .. PastureIds.FenceItems];

    /// <summary>Die Zauntore als Gegenstände, in der Reihenfolge der Zäune.</summary>
    public static IEnumerable<ushort> AllGates => [BlockIds.FenceGate, .. Enumerable.Range(0, (BlockIds.FenceGatesEnd - BlockIds.BoardGate) / Gates.FenceGateStates)
        .Select(i => (ushort)(BlockIds.BoardGate + i * Gates.FenceGateStates)), .. Enumerable.Range(0, MoreWoods.FenceKinds).Select(MoreWoods.Gate), .. PastureIds.GateItems];

    /// <summary>Bauart eines Zauns oder Zauntors.</summary>
    public static FenceKind KindOf(ushort id)
    {
        if (MoreWoods.IsFence(id) || MoreWoods.IsGate(id)) return FenceKind.Board; // aus alten Brettern
        if (PastureIds.IsWired(id)) return (FenceKind)((int)FenceKind.Wire + (int)PastureIds.WireOf(id));
        if (Gates.IsFenceGate(id))
            return id >= BlockIds.IronGate ? FenceKind.Iron : id >= BlockIds.BambooGate ? FenceKind.Bamboo : id >= BlockIds.RoughGate ? FenceKind.Rough
                : id >= BlockIds.BoardGate ? FenceKind.Board : FenceKind.Wattle;
        if (Content.StoneWalls.IsFence(id) || id == BlockIds.CoralFence) return FenceKind.Stone;
        if (Graves.IsFence(id)) return FenceKind.Grave; // Friedhofszaun und Zaunpfeiler
        return id switch
        {
            BlockIds.BambooFence => FenceKind.Bamboo,
            BlockIds.StoneFence => FenceKind.Stone,
            BlockIds.IronFence => FenceKind.Iron,
            >= BlockIds.RoughFence and < BlockIds.BambooFence => FenceKind.Rough,
            >= BlockIds.BoardFence and < BlockIds.RoughFence => FenceKind.Board,
            _ => FenceKind.Wattle,
        };
    }

    /// <summary>Aus Eisen (Klang, Feuer)?</summary>
    public static bool IsMetal(ushort id) => id == BlockIds.IronFence || PastureIds.IsFence(id) && PastureIds.IsSteel(id);

    /// <summary>Holzart von Bretterzaun, grobem Zaun und ihren Toren (Stelle in <see cref="Trees.AllPlanks"/>), sonst 0. Aus alten Brettern ab <see cref="BoardWoods"/>.</summary>
    public static int WoodOf(ushort id) => (KindOf(id), Gates.IsFenceGate(id)) switch
    {
        _ when MoreWoods.IsFence(id) || MoreWoods.IsGate(id) => BoardWoods + MoreWoods.AgeOf(id),
        (FenceKind.Board, false) => id - BlockIds.BoardFence,
        (FenceKind.Rough, false) => id - BlockIds.RoughFence,
        (FenceKind.Board, true) => (id - BlockIds.BoardGate) / Gates.FenceGateStates,
        (FenceKind.Rough, true) => (id - BlockIds.RoughGate) / Gates.FenceGateStates,
        _ => 0,
    };

    private static readonly ushort[] Logs = [.. Trees.AllPlanks.Select(planks => Trees.All.First(t => t.Planks == planks).Log)];

    /// <summary>Der Stamm einer Holzart (Stelle in <see cref="Trees.AllPlanks"/>).</summary>
    public static ushort LogOf(int wood) => Logs[wood];

    /// <summary>Das Tor, das zu diesem Zaun gehört (als Gegenstand), oder 0: Der Steinzaun hat keins, zum Friedhofszaun passt das Eisentor.</summary>
    public static ushort GateOf(ushort fence) => KindOf(fence) switch
    {
        FenceKind.Wattle => BlockIds.FenceGate,
        FenceKind.Board when MoreWoods.IsFence(fence) => MoreWoods.Gate(MoreWoods.AgeOf(fence)),
        FenceKind.Board => (ushort)(BlockIds.BoardGate + WoodOf(fence) * Gates.FenceGateStates),
        FenceKind.Rough => (ushort)(BlockIds.RoughGate + WoodOf(fence) * Gates.FenceGateStates),
        FenceKind.Bamboo => BlockIds.BambooGate,
        FenceKind.Iron => BlockIds.IronGate,
        >= FenceKind.Wire => PastureIds.Gate(PastureIds.WireOf(fence), PastureIds.IsSteel(fence)),
        _ => 0,
    };

    // ---------------- Verbinden ----------------

    /// <summary>
    /// Verbindet sich der Zaun im Bild mit diesem Nachbarn in Richtung <paramref name="dir"/> (<see cref="PowerNet.Dirs"/>)? Zur Seite mit Zäunen, Toren
    /// an ihrem Pfosten, Türen und vollen Blöcken. Nach oben und unten geht sein Pfosten in den nächsten Zaun über; ein Steinzaun nur in einen
    /// Steinzaun (auch aus anderem Gestein), denn seine Decksteine bleiben sonst liegen.
    /// </summary>
    public static bool Joins(ushort fence, ushort neighbor, int dir)
    {
        if (dir is 2 or 3 && fence != BlockIds.WattleFence) return Is(neighbor) && (KindOf(fence) != FenceKind.Stone || KindOf(neighbor) == FenceKind.Stone);
        return Is(neighbor) || BlockRegistry.IsOpaque(neighbor) || Doors.IsDoor(neighbor) || BigGates.Is(neighbor) || Gates.JoinsFence(neighbor, dir);
    }

    /// <summary>So viele Spielarten haben grober Zaun und Steinzaun, damit nicht jedes Feld gleich aussieht.</summary>
    public const int Looks = 4;

    /// <summary>Welche Spielart an dieser Stelle steht, als Bits über denen der sechs Seiten (<see cref="Meshing.Models.Connected"/>); andere Blöcke 0.</summary>
    public static int LookAt(ushort id, int x, int y, int z) => PastureIds.IsFence(id) ? PastureShapes.PhaseAt(id, x, z) :
        id == BlockIds.StoneFence || id >= BlockIds.RoughFence && id < BlockIds.BambooFence || Content.StoneWalls.IsFence(id) || id == BlockIds.CoralFence ? (int)(Gen.Hashing.Hash(0xd3, x, y, z) % Looks) << 6 : 0;

    // ---------------- Kästen ----------------

    /// <summary>Je Bauart: halbe Dicke des Felds und wo es unten anfängt und oben aufhört (Pixel). Höchstens so dick wie der Pfosten.</summary>
    private static (byte Half, byte From, byte To) Panel(FenceKind kind) => kind switch
    {
        FenceKind.Stone => (4, 0, 16),
        FenceKind.Rough => (1, 2, 15),
        FenceKind.Iron => (1, 1, 16),
        FenceKind.Grave => (2, 0, 16),
        _ => (1, 1, 15),
    };

    /// <summary>Richtungen eines Felds in der Reihenfolge der Bits: +X, −X, +Z, −Z.</summary>
    private static readonly (int Dx, int Dz, int Dir)[] Sides = [(1, 0, 0), (-1, 0, 1), (0, 1, 4), (0, -1, 5)];

    /// <summary>Zwischen welchen Höhen (Pixel) die drei Stangen des groben Zauns liegen, mit dem Spiel ihrer Schräge.</summary>
    internal static readonly (byte From, byte To)[] RailsOfRough = [(2, 5), (7, 10), (12, 15)];

    /// <summary>Kästen je Bauart und verbundenen Seiten. Der grobe Zaun hat für den Blick seine drei Stangen, dazwischen sieht man hindurch.</summary>
    private static readonly GateBox[][][] Bodies_ = Build(rails: false), Seen = Build(rails: true);

    private static GateBox[][][] Build(bool rails) =>
        [.. Enum.GetValues<FenceKind>().Select(kind => Enumerable.Range(0, 16).Select(mask =>
        {
            var (half, from, to) = Panel(kind);
            byte post = kind == FenceKind.Stone ? half : kind == FenceKind.Grave ? (byte)4 : (byte)2, a = (byte)(8 + post), b = (byte)(8 - post), lo = (byte)(8 - half), hi = (byte)(8 + half);
            var boxes = new List<GateBox> { new(b, 0, b, a, 16, a) };
            foreach (var (y0, y1) in rails && kind == FenceKind.Rough ? RailsOfRough : [(from, to)])
            {
                if ((mask & 1) != 0) boxes.Add(new(a, y0, lo, 16, y1, hi));
                if ((mask & 2) != 0) boxes.Add(new(0, y0, lo, b, y1, hi));
                if ((mask & 4) != 0) boxes.Add(new(lo, y0, a, hi, y1, 16));
                if ((mask & 8) != 0) boxes.Add(new(lo, y0, 0, hi, y1, b));
            }
            return boxes.ToArray();
        }).ToArray())];

    private static int SideMask(IBlockAccess world, BlockPos p, ushort id)
    {
        if (PastureIds.IsFence(id)) return PastureShapes.SideMask(world, p, id); // Draht läuft auch schräg von Stufe zu Stufe
        int mask = 0;
        for (int k = 0; k < Sides.Length; k++)
        {
            var (dx, dz, dir) = Sides[k];
            if (Joins(id, world.GetBlock(p.X + dx, p.Y, p.Z + dz), dir)) mask |= 1 << k;
        }
        return mask;
    }

    /// <summary>Woran der Zaun einen Spieler oder etwas Loses aufhält.</summary>
    public static IReadOnlyList<GateBox> Boxes(IBlockAccess world, BlockPos p, ushort id) => Bodies_[(int)KindOf(id)][SideMask(world, p, id)];

    /// <summary>Was der Blick trifft: dasselbe, nur sieht man zwischen den Stangen des groben Zauns hindurch.</summary>
    public static IReadOnlyList<GateBox> SightBoxes(IBlockAccess world, BlockPos p, ushort id) => Seen[(int)KindOf(id)][SideMask(world, p, id)];

    // ---------------- Hinüberspringen und Herunterrutschen ----------------

    /// <summary>Bis so hoch hält dieser Zaun oder dieses Tor: Über die Litze eines Weidezauns kommt man mit einem Sprung.</summary>
    private static double ReachOf(ushort id) => PastureIds.HasStrand(id) ? PastureRules.StrandReach : Reach;

    /// <summary>Körper des Zauns oder geschlossenen Zauntors an dieser Stelle; leer, wenn dort keins steht.</summary>
    private static IReadOnlyList<GateBox> Barrier(IBlockAccess world, BlockPos p)
    {
        ushort id = world.GetBlock(p.X, p.Y, p.Z);
        return Is(id) ? Boxes(world, p, id) : Gates.IsFenceGate(id) ? Gates.SolidBoxes(id) : [];
    }

    /// <summary>
    /// Ist ein Spieler mit den Füßen an <paramref name="feet"/> über einem Zaun oder geschlossenen Zauntor, aber noch unter <see cref="Reach"/>? Dorthin
    /// kommt er seitlich nicht. Liegt auf dem Zaun ein fester Block, geht es darauf ganz gewöhnlich weiter.
    /// </summary>
    public static bool Over(IBlockAccess world, Vec3d feet)
    {
        const double half = Physics.PlayerBody.HalfWidth;
        int y0 = (int)System.Math.Floor(feet.Y);
        int x1 = (int)System.Math.Floor(feet.X + half - 1e-9), z1 = (int)System.Math.Floor(feet.Z + half - 1e-9);
        // Ein Feld endet unter der Oberkante seines Blocks: Dann sind die Füße noch in derselben Höhe wie der Zaun, sonst eine darüber
        for (int y = System.Math.Max(0, feet.Y - y0 < Reach - 1 ? y0 - 1 : y0); y <= y0; y++)
        for (int z = (int)System.Math.Floor(feet.Z - half); z <= z1; z++)
        for (int x = (int)System.Math.Floor(feet.X - half); x <= x1; x++)
        {
            var boxes = Barrier(world, new BlockPos(x, y, z));
            if (boxes.Count == 0 || feet.Y - y >= ReachOf(world.GetBlock(x, y, z)) || BlockRegistry.IsSolid(world.GetBlock(x, y + 1, z))) continue;
            foreach (var b in boxes)
                if (Gates.Touches(b with { Y0 = 0, Y1 = 16 }, x, 0, z, feet.X - half, 0, feet.Z - half, feet.X + half, 1, feet.Z + half)) return true;
        }
        return false;
    }

    /// <summary>In welche Richtung man von dem Zaun, auf dem man gelandet ist, am schnellsten herunterkommt; null: ringsum ist kein Platz.</summary>
    public static (int X, int Z)? WayOff(IBlockAccess world, Vec3d feet)
    {
        for (double far = 1.0 / 16; far <= 1.5; far += 1.0 / 16)
            foreach (var (dx, dz, _) in Sides)
                if (feet with { X = feet.X + dx * far, Z = feet.Z + dz * far } is var at && !Over(world, at) && !Physics.PlayerBody.Collides(world, at)) return (dx, dz);
        return null;
    }

    // ---------------- Setzen ----------------

    /// <summary>Zaun oder Zauntor: Beim Setzen zählt nur, ob jemand in ihrem schmalen Körper stünde, nicht in ihrem Block.</summary>
    public static bool IsPart(ushort id) => Is(id) || Gates.IsFenceGate(id);

    /// <summary>
    /// Stünde ein Spieler mit den Füßen an <paramref name="feet"/> im Körper eines Zauns oder Zauntors, wenn dieser Block nach <paramref name="pos"/> käme? Ein Zaun
    /// daneben bekommt dadurch vielleicht ein Feld mehr, darum gilt die Frage für jeden Block.
    /// </summary>
    public static bool WouldTouch(IBlockAccess world, BlockPos pos, ushort id, Vec3d feet)
    {
        const double half = Physics.PlayerBody.HalfWidth;
        var then = new WithBlock(world, pos, id);
        bool At(BlockPos p)
        {
            foreach (var b in Barrier(then, p))
                if (Gates.Touches(b, p.X, p.Y, p.Z, feet.X - half, feet.Y, feet.Z - half, feet.X + half, feet.Y + Physics.PlayerBody.Height, feet.Z + half)) return true;
            return false;
        }
        return At(pos) || Sides.Any(s => At(pos.Offset(s.Dx, 0, s.Dz)));
    }

    /// <summary>Die Welt, als stünde an einer Stelle schon ein anderer Block.</summary>
    private sealed class WithBlock(IBlockAccess world, BlockPos at, ushort id) : IBlockAccess
    {
        public ushort GetBlock(int x, int y, int z) => x == at.X && y == at.Y && z == at.Z ? id : world.GetBlock(x, y, z);

        public bool IsLoaded(int x, int y, int z) => world.IsLoaded(x, y, z);
    }
}

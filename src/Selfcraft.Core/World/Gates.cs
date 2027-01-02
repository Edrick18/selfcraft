using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    /// <summary>Falltüren, Flechtzauntor und Hubtore hinter der Freileitung (Regeln in <see cref="Gates"/>).</summary>
    public const ushort GatesFrom = OverheadEnd;

    /// <summary>Falltür aus Holz und aus Eisen: je 16 Zustände (Lage oben × 8 + offen × 4 + Angelseite).</summary>
    public const ushort WoodHatch = GatesFrom, IronHatch = WoodHatch + Gates.HatchStates;

    /// <summary>Flechtzauntor mit der Angel links: 8 Zustände (offen × 4 + Richtung, in die es aufschwingt). Mit der Angel rechts und die übrigen Zauntore: <see cref="FenceGateRight"/>.</summary>
    public const ushort FenceGate = IronHatch + Gates.HatchStates;

    /// <summary>Hubtore: je 8 Zustände (oberste Reihe × 4 + offen × 2 + Achse).</summary>
    public const ushort Portcullis = FenceGate + Gates.FenceStates, RollGate = Portcullis + Gates.LiftStates;

    public const ushort GatesEnd = RollGate + Gates.LiftStates;
}

/// <summary>Quader in Pixeln (0–16), das Ende ausschließlich.</summary>
public readonly record struct GateBox(byte X0, byte Y0, byte Z0, byte X1, byte Y1, byte Z1);

/// <summary>
/// Ein Hubtor: alle Blöcke derselben Art und Achse, die in einer Ebene zusammenhängen. <paramref name="Anchor"/> ist ein Block davon
/// (die unterste Reihe, dort der kleinste), er bleibt derselbe, solange niemand etwas anbaut oder abbaut.
/// </summary>
public sealed record LiftGroup(ushort Item, int Axis, BlockPos Anchor, BlockPos Min, BlockPos Max, IReadOnlySet<BlockPos> Cells)
{
    public int Width => Axis == 0 ? Max.X - Min.X + 1 : Max.Z - Min.Z + 1;
    public int Height => Max.Y - Min.Y + 1;
}

/// <summary>
/// Falltüren, Zauntore und Hubtore. Jeder Zustand ist ein eigener Block, wie bei den Türen; als Gegenstand gilt die erste Kennung.
///
/// <para><b>Falltür:</b> eine dünne Platte unten oder oben im Block, offen steht sie senkrecht an der Angelseite. Sie braucht keinen Halt.
/// Über einer Leiter klettert man durch die offene Luke hindurch (<see cref="RungOf"/>).</para>
///
/// <para><b>Zauntor:</b> zu jedem Zaun außer dem Steinzaun eins. Geschlossen hält es Tiere so sicher auf wie der Zaun (<see cref="HoldsAnimals"/>).
/// Es hängt links oder rechts und schwingt vom Spieler weg auf. Zwei gleiche nebeneinander, die Angeln außen, sind ein Doppeltor
/// (<see cref="PartnerOf"/>): Es hat in der Mitte keinen Pfosten, und beide Flügel gehen zusammen.</para>
///
/// <para><b>Hubtor</b> (Fallgatter und Rolltor): Blöcke derselben Art in einer Ebene sind EIN Tor (<see cref="GroupAt"/>). Geschlossen ist
/// es eine Platte in der Blockmitte. Offen sind die Blöcke leer, nur in der obersten Reihe hängt der Kasten oder das hochgezogene
/// Gitter; an den Rändern bleiben die Schienen stehen, daran lässt sich das offene Tor anfassen.</para>
/// </summary>
public static class Gates
{
    public const int HatchStates = 16, FenceStates = 8, FenceGateStates = 16, LiftStates = 8;

    /// <summary>So dick ist die Platte einer Falltür (Pixel).</summary>
    public const byte Plate = 3;

    /// <summary>Größtes Hubtor, Blöcke breit und hoch.</summary>
    public const int MaxWidth = 7, MaxHeight = 6;

    /// <summary>
    /// So tief (Pixel) hängt der Kasten eines offenen Hubtors für den Körper: Durch ein zwei Blöcke hohes Tor kommt ein Spieler (1,8 Blöcke)
    /// damit gerade noch. Zu sehen ist er bis <see cref="HeadLook"/>.
    /// </summary>
    public const byte Head = 3, HeadLook = 5;

    /// <summary>So viele Blöcke sucht <see cref="GroupAt"/> höchstens ab (ein erlaubtes Tor hat weniger).</summary>
    private const int MaxCells = 256;

    // ---------------- Kennungen ----------------

    public static bool Is(ushort id) => WoodVariants.Oak(id) is var oak // Falltüren gibt es in jedem Holz
        && (oak >= BlockIds.GatesFrom && oak < BlockIds.GatesEnd || oak >= BlockIds.FenceGateRight && oak < BlockIds.FenceGatesEnd || Content.JoineryIds.IsBarHatch(oak) || Content.HandIds.IsPaneHatch(oak) || MoreWoods.IsGate(oak) || PastureIds.IsGate(oak));

    public static bool IsHatch(ushort id) => WoodVariants.Oak(id) is var oak && (oak >= BlockIds.WoodHatch && oak < BlockIds.FenceGate || Content.JoineryIds.IsBarHatch(oak) || Content.HandIds.IsPaneHatch(oak));

    public static bool IsFenceGate(ushort id) => id >= BlockIds.FenceGate && id < BlockIds.Portcullis || id >= BlockIds.FenceGateRight && id < BlockIds.FenceGatesEnd || MoreWoods.IsGate(id) || PastureIds.IsGate(id);

    public static bool IsLift(ushort id) => id >= BlockIds.Portcullis && id < BlockIds.GatesEnd;

    /// <summary>Aus Eisen oder Stahl (Klang, Werkzeug)?</summary>
    public static bool IsMetal(ushort id) => ItemOf(id) is BlockIds.IronHatch or BlockIds.Portcullis or BlockIds.RollGate or BlockIds.IronGate or Content.JoineryIds.BarHatch || PastureIds.IsGate(id) && PastureIds.IsSteel(id);

    /// <summary>Der Gegenstand (und die erste Kennung) einer Art; andere Blöcke bleiben, was sie sind.</summary>
    public static ushort ItemOf(ushort id) => !Is(id) ? id
        : WoodVariants.Of(id) > 0 ? WoodVariants.Like(id, ItemOf(WoodVariants.Oak(id)))
        : Content.JoineryIds.IsBarHatch(id) ? Content.JoineryIds.BarHatch
        : Content.HandIds.IsPaneHatch(id) ? Content.HandIds.ItemOf(id)
        : MoreWoods.IsGate(id) ? MoreWoods.Gate(MoreWoods.AgeOf(id))
        : PastureIds.IsGate(id) ? PastureIds.GateItem(id)
        : id >= BlockIds.BoardGate ? (ushort)(id - (id - BlockIds.BoardGate) % FenceGateStates)
        : id >= BlockIds.FenceGateRight ? BlockIds.FenceGate
        : id >= BlockIds.RollGate ? BlockIds.RollGate
        : id >= BlockIds.Portcullis ? BlockIds.Portcullis
        : id >= BlockIds.FenceGate ? BlockIds.FenceGate
        : id >= BlockIds.IronHatch ? BlockIds.IronHatch : BlockIds.WoodHatch;

    private static int State(ushort id) => id >= BlockIds.FenceGateRight && id < BlockIds.BoardGate ? FenceStates + id - BlockIds.FenceGateRight : id - ItemOf(id);

    /// <summary>Die Kennung zu einem Gegenstand und Zustand; das Flechtzauntor hat seine Zustände an zwei Stellen.</summary>
    private static ushort From(ushort item, int state) =>
        (ushort)(item == BlockIds.FenceGate && state >= FenceStates ? BlockIds.FenceGateRight + state - FenceStates : item + state);

    public static bool IsOpen(ushort id) => Is(id) && (State(id) & (IsLift(id) ? 2 : 4)) != 0;

    /// <summary>Derselbe Block, offen oder zu.</summary>
    public static ushort With(ushort id, bool open)
    {
        int bit = IsLift(id) ? 2 : 4;
        return From(ItemOf(id), open ? State(id) | bit : State(id) & ~bit);
    }

    /// <summary>Falltür: die Angelseite; Zauntor: wohin es aufschwingt (0 = Norden −Z, 1 = Osten +X, 2 = Süden +Z, 3 = Westen −X).</summary>
    public static int Facing(ushort id) => State(id) & 3;

    /// <summary>Liegt die Falltür oben im Block, bündig mit dem Fußboden darüber?</summary>
    public static bool IsHigh(ushort id) => IsHatch(id) && (State(id) & 8) != 0;

    public static ushort Hatch(ushort item, int facing, bool open, bool high) => (ushort)(item + (high ? 8 : 0) + (open ? 4 : 0) + (facing & 3));

    public static ushort FenceGate(int facing, bool open, bool right = false, ushort item = BlockIds.FenceGate) => From(item, (right ? 8 : 0) + (open ? 4 : 0) + (facing & 3));

    /// <summary>Hängt das Zauntor rechts, in Aufschwingrichtung gesehen?</summary>
    public static bool HangsRight(ushort id) => IsFenceGate(id) && (State(id) & 8) != 0;

    /// <summary>Seite, an der die Angel des Zauntors sitzt, und die Seite gegenüber, an der es schließt (Richtungen wie <see cref="Facing"/>).</summary>
    public static int HingeSide(ushort id) => Facing(id) + (HangsRight(id) ? 1 : 3) & 3;

    public static int LatchSide(ushort id) => HingeSide(id) + 2 & 3;

    /// <summary>Gehören zwei Zauntore zusammen, wenn das zweite an der Schließseite des ersten steht? Gleiche Art, gleiche Richtung, die Angeln außen.</summary>
    public static bool Pairs(ushort a, ushort b) => IsFenceGate(a) && IsFenceGate(b) && ItemOf(a) == ItemOf(b) && Facing(a) == Facing(b) && HangsRight(a) != HangsRight(b);

    /// <summary>Der zweite Flügel eines Doppeltors, oder null.</summary>
    public static BlockPos? PartnerOf(IBlockAccess world, BlockPos p, ushort id)
    {
        if (!IsFenceGate(id)) return null;
        var (dx, dz) = Facings.Dir(LatchSide(id));
        return Pairs(id, world.GetBlock(p.X + dx, p.Y, p.Z + dz)) ? p.Offset(dx, 0, dz) : null;
    }

    /// <summary>Ist der Nachbar in Richtung <paramref name="dir"/> (<see cref="PowerNet.Dirs"/>) der zweite Flügel dieses Zauntors?</summary>
    public static bool PairsAt(ushort id, ushort neighbor, int dir) => dir is not (< 0 or 2 or 3) && Facings.Dir(LatchSide(id)) == (dir == 0 ? 1 : dir == 1 ? -1 : 0, dir == 4 ? 1 : dir == 5 ? -1 : 0) && Pairs(id, neighbor);

    /// <summary>Achse eines Hubtors: 0 = es geht von Westen nach Osten (X), 1 = von Norden nach Süden (Z).</summary>
    public static int Axis(ushort id) => State(id) & 1;

    /// <summary>Oberste Reihe eines Hubtors: Darüber geht es nicht weiter, hier sitzt der Kasten.</summary>
    public static bool IsTop(ushort id) => IsLift(id) && (State(id) & 4) != 0;

    public static ushort Lift(ushort item, int axis, bool open, bool top) => (ushort)(item + (top ? 4 : 0) + (open ? 2 : 0) + (axis & 1));

    /// <summary>Gehören zwei Blöcke zu einem Hubtor, wenn sie in seiner Ebene nebeneinander liegen (Art und Achse gleich)?</summary>
    public static bool SameLift(ushort a, ushort b) => IsLift(a) && IsLift(b) && ItemOf(a) == ItemOf(b) && Axis(a) == Axis(b);

    /// <summary>
    /// Geht das Hubtor im Bild in Richtung <paramref name="dir"/> (<see cref="PowerNet.Dirs"/>) weiter? Nur in seiner Ebene, und unter einer
    /// geschlossenen Reihe nicht in eine offene: dort ist beim Auf- und Zugehen gerade seine Unterkante mit Spitzen oder Leiste.
    /// </summary>
    public static bool Continues(ushort id, ushort neighbor, int dir) =>
        SameLift(id, neighbor) && dir / 2 != (Axis(id) == 0 ? 2 : 0) && (dir != 3 || IsOpen(id) || !IsOpen(neighbor));

    // ---------------- Wirkung auf andere ----------------

    /// <summary>Hält der Block Tiere auf, auch im Sprung (<see cref="Entities.EntityBody.FenceHeight"/>)? Jeder Zaun und jedes geschlossene Zauntor.</summary>
    public static bool HoldsAnimals(ushort id) => Fences.Is(id) || IsFenceGate(id) && !IsOpen(id);

    /// <summary>
    /// Schließt den Raum ab wie eine geschlossene Tür: Falltür und Rolltor. Durch Fallgatter und Zauntor zieht es hindurch, und der Kasten
    /// eines offenen Tors macht nichts zu.
    /// </summary>
    public static bool ClosesRoom(ushort id) => (IsHatch(id) && !Content.JoineryIds.IsBarHatch(id) || ItemOf(id) == BlockIds.RollGate) && !IsOpen(id);

    /// <summary>Steht der Block einem Wesen im Weg, das einfach geradeaus geht? Unter dem Kasten eines offenen Tors kommt es durch.</summary>
    public static bool Blocks(ushort id) => BlockRegistry.IsSolid(id) && !(IsLift(id) && IsOpen(id)) || Bulk.InWay(id) && !Ladders.Is(id); // an die dünne Leiter stößt kein Tier

    /// <summary>Kann ein Wesen auf den Block steigen wie auf eine Stufe? Auf Zaun, Zauntor und Hubtor nicht.</summary>
    public static bool IsStep(ushort id) => BlockRegistry.IsSolid(id) && !Fences.Is(id) && !IsFenceGate(id) && !IsLift(id) || Bulk.InWay(id) && !Ladders.Is(id);

    /// <summary>Verbindet sich ein Zaun in Richtung <paramref name="dir"/> (<see cref="PowerNet.Dirs"/>) mit diesem Zauntor? Nur an seinen Pfosten.</summary>
    public static bool JoinsFence(ushort id, int dir) => IsFenceGate(id) && (dir < 0 || dir / 2 == ((Facing(id) & 1) == 0 ? 0 : 2));

    /// <summary>
    /// Eine offene Falltür gehört zur Leiter darunter: Man klettert in ihr weiter und oben über die Kante hinaus. Liegt sie unten im Block,
    /// gilt das nur, wenn auf der Leiterseite noch eine Wand steht; sonst ist man schon oben. Null: hier ist nichts zu klettern.
    /// </summary>
    public static ushort? RungOf(IBlockAccess world, int x, int y, int z, ushort id)
    {
        if (!IsHatch(id) || !IsOpen(id)) return null;
        ushort rung = world.GetBlock(x, y - 1, z);
        if (!Ladders.Is(rung)) return null;
        var (dx, dz) = Facings.Dir(Ladders.Facing(rung));
        return IsHigh(id) || BlockRegistry.IsSolid(world.GetBlock(x + dx, y, z + dz)) ? rung : null;
    }

    // ---------------- Kästen ----------------

    private static readonly GateBox Whole = new(0, 0, 0, 16, 16, 16);

    /// <summary>Körper eines geschlossenen Zauntors nach Norden: quer durch den Block, so dick wie seine Pfosten.</summary>
    private static readonly GateBox Across = new(0, 0, 6, 16, 16, 10);

    /// <summary>Quader aus der Lage nach Norden in eine andere Richtung drehen.</summary>
    public static GateBox Turn(int facing, GateBox b) => (facing & 3) switch
    {
        0 => b,
        1 => new((byte)(16 - b.Z1), b.Y0, b.X0, (byte)(16 - b.Z0), b.Y1, b.X1),
        2 => new((byte)(16 - b.X1), b.Y0, (byte)(16 - b.Z1), (byte)(16 - b.X0), b.Y1, (byte)(16 - b.Z0)),
        _ => new(b.Z0, b.Y0, (byte)(16 - b.X1), b.Z1, b.Y1, (byte)(16 - b.X0)),
    };

    /// <summary>Quader eines Hubtors längs X auf seine Achse legen.</summary>
    private static GateBox Lay(int axis, GateBox b) => axis == 0 ? b : new(b.Z0, b.Y0, b.X0, b.Z1, b.Y1, b.X1);

    private static readonly GateBox[][] Solids = Build(id => !IsHatch(id) && !IsFenceGate(id) ? LiftSolid(id) : IsOpen(id) ? [] : IsHatch(id) ? [PlateBox(id)] : [Turn(Facing(id), Across)]);

    private static readonly GateBox[][] Looks = Build(id => IsHatch(id) ? [PlateBox(id)] : IsFenceGate(id) ? FenceLook(id, pair: false) : LiftLook(id));

    /// <summary>Ein Flügel eines Doppeltors, wie <see cref="Looks"/>: An der Schließseite steht kein Pfosten, dafür reicht der Flügel bis zum anderen.</summary>
    private static readonly GateBox[][] PairLooks = Build(id => IsFenceGate(id) ? FenceLook(id, pair: true) : []);

    /// <summary>Die Falltüren und Tore ab <see cref="BlockIds.GatesFrom"/>, dahinter die übrigen Zauntore ab <see cref="BlockIds.FenceGateRight"/>.</summary>
    private static GateBox[][] Build(Func<ushort, GateBox[]> of) =>
        [.. Enumerable.Range(BlockIds.GatesFrom, BlockIds.GatesEnd - BlockIds.GatesFrom).Concat(Enumerable.Range(BlockIds.FenceGateRight, BlockIds.FenceGatesEnd - BlockIds.FenceGateRight))
            .Concat(Enumerable.Range(Content.JoineryIds.BarHatch, HatchStates)).Concat(MoreWoods.GateIds).Concat(Enumerable.Range(PastureIds.Gates, PastureIds.GatesEnd - PastureIds.Gates)).Select(i => of((ushort)i))];

    private static int Index(ushort id)
    {
        id = WoodVariants.Oak(id); // jedes Holz hat dieselben Kästen
        if (Content.HandIds.IsPaneHatch(id)) id = (ushort)(BlockIds.WoodHatch + (id - Content.HandIds.ItemOf(id))); // mit Fenster ebenso
        if (MoreWoods.IsGate(id)) return BlockIds.GatesEnd - BlockIds.GatesFrom + BlockIds.FenceGatesEnd - BlockIds.FenceGateRight + HatchStates + MoreWoods.GateIndex(id);
        if (PastureIds.IsGate(id)) return BlockIds.GatesEnd - BlockIds.GatesFrom + BlockIds.FenceGatesEnd - BlockIds.FenceGateRight + HatchStates + MoreWoods.GateIds.Count() + id - PastureIds.Gates;
        return Content.JoineryIds.IsBarHatch(id) ? BlockIds.GatesEnd - BlockIds.GatesFrom + BlockIds.FenceGatesEnd - BlockIds.FenceGateRight + id - Content.JoineryIds.BarHatch
            : id >= BlockIds.FenceGateRight ? BlockIds.GatesEnd - BlockIds.GatesFrom + id - BlockIds.FenceGateRight : id - BlockIds.GatesFrom;
    }

    /// <summary>Die Platte einer Falltür: waagerecht unten oder oben, offen senkrecht an der Angelseite.</summary>
    private static GateBox PlateBox(ushort id) => Turn(Facing(id),
        IsOpen(id) ? new(0, 0, 0, 16, 16, Plate) : IsHigh(id) ? new(0, 16 - Plate, 0, 16, 16, 16) : new(0, 0, 0, 16, Plate, 16));

    /// <summary>
    /// Pfosten und Flügel eines Zauntors für den Blick, gebaut nach Norden mit der Angel links. Offen steht der Flügel am Pfosten entlang nach vorn. Der des
    /// groben Zauns hat Stangen, zwischen denen man hindurchsieht (<see cref="Fences.RailsOfRough"/>).
    /// </summary>
    private static GateBox[] FenceLook(ushort id, bool pair)
    {
        bool open = IsOpen(id), right = HangsRight(id);
        byte end = (byte)(pair ? 16 : 14);
        var boxes = new List<GateBox> { new(0, 0, 6, 3, 16, 10) };
        if (!pair) boxes.Add(new(13, 0, 6, 16, 16, 10));
        if (open && PastureIds.HasStrand(id)) boxes.Add(new(3, 0, 3, 7, 14, 10)); // ausgehängt: Die Litze hängt am Pfosten
        else foreach (var (y0, y1) in Fences.KindOf(id) == FenceKind.Rough ? Fences.RailsOfRough : [((byte)1, (byte)15)])
            boxes.Add(open ? new(1, y0, 0, 4, y1, 6) : new(3, y0, 7, end, y1, 9));
        return [.. boxes.Select(b => Turn(Facing(id), right ? b with { X0 = (byte)(16 - b.X1), X1 = (byte)(16 - b.X0) } : b))];
    }

    private static GateBox[] LiftSolid(ushort id)
    {
        GateBox plate = Lay(Axis(id), new(0, 0, 6, 16, 16, 10)), head = Lay(Axis(id), new(0, 16 - Head, 4, 16, 16, 12));
        return IsOpen(id) ? IsTop(id) ? [head] : [] : IsTop(id) ? [plate, head] : [plate];
    }

    private static GateBox[] LiftLook(ushort id)
    {
        GateBox plate = Lay(Axis(id), new(0, 0, 6, 16, 16, 10)), head = Lay(Axis(id), new(0, 16 - HeadLook, 4, 16, 16, 12));
        return IsOpen(id) ? IsTop(id) ? [head] : [] : IsTop(id) ? [plate, head] : [plate];
    }

    /// <summary>Woran der Block einen Körper aufhält (offen: nichts, in der obersten Reihe eines Hubtors der Kasten).</summary>
    public static IReadOnlyList<GateBox> SolidBoxes(ushort id) => Solids[Index(id)];

    /// <summary>
    /// Was man anvisieren kann. Durch ein offenes Hubtor sieht man hindurch; nur an den Rändern trifft man die Schienen, damit es sich auch
    /// dann schließen lässt, wenn der Kasten zu hoch hängt.
    /// </summary>
    public static IReadOnlyList<GateBox> HitBoxes(IBlockAccess world, BlockPos p, ushort id)
    {
        if (PartnerOf(world, p, id) is not null) return PairLooks[Index(id)];
        var boxes = Looks[Index(id)];
        if (!IsLift(id) || !IsOpen(id)) return boxes;
        int axis = Axis(id);
        var (dx, dz) = axis == 0 ? (1, 0) : (0, 1);
        bool before = SameLift(id, world.GetBlock(p.X - dx, p.Y, p.Z - dz)), behind = SameLift(id, world.GetBlock(p.X + dx, p.Y, p.Z + dz));
        if (before && behind) return boxes;
        var list = new List<GateBox>(boxes);
        if (!before) list.Add(Lay(axis, new(0, 0, 5, 2, 16, 11)));
        if (!behind) list.Add(Lay(axis, new(14, 0, 5, 16, 16, 11)));
        return list;
    }

    /// <summary>Rahmen um alles, was man an diesem Block anvisieren kann (leer: der ganze Block).</summary>
    public static GateBox Frame(IBlockAccess world, BlockPos p, ushort id)
    {
        var boxes = HitBoxes(world, p, id);
        return boxes.Count == 0 ? Whole : new(boxes.Min(b => b.X0), boxes.Min(b => b.Y0), boxes.Min(b => b.Z0), boxes.Max(b => b.X1), boxes.Max(b => b.Y1), boxes.Max(b => b.Z1));
    }

    /// <summary>Berührt der Quader (Weltkoordinaten, Grenzen ausschließlich) den festen Teil dieses Blocks?</summary>
    public static bool SolidIn(ushort id, int x, int y, int z, double minX, double minY, double minZ, double maxX, double maxY, double maxZ)
    {
        foreach (var b in SolidBoxes(id))
            if (Touches(b, x, y, z, minX, minY, minZ, maxX, maxY, maxZ)) return true;
        return false;
    }

    /// <summary>
    /// Wäre dieser Block, geschlossen, einem Körper im Weg (Mitte der Füße, halbe Breite, Höhe)? <paramref name="slack"/> lässt am Rand etwas
    /// Luft: Wer sich nur an das Tor lehnt, steht nicht darin. <paramref name="animal"/>: Ein Tier hält ein Zauntor mit dem ganzen Block auf (<see cref="HoldsAnimals"/>).
    /// </summary>
    public static bool WouldTouch(ushort id, BlockPos p, Vec3d feet, double half, double height, double slack = 0.02, bool animal = false)
    {
        foreach (var b in animal && IsFenceGate(id) ? [Whole] : SolidBoxes(With(id, false)))
            if (Touches(b, p.X, p.Y, p.Z, feet.X - half + slack, feet.Y + slack, feet.Z - half + slack, feet.X + half - slack, feet.Y + height - slack, feet.Z + half - slack)) return true;
        return false;
    }

    internal static bool Touches(GateBox b, int x, int y, int z, double minX, double minY, double minZ, double maxX, double maxY, double maxZ)
    {
        const double px = 1.0 / 16;
        return maxX > x + b.X0 * px && minX < x + b.X1 * px && maxY > y + b.Y0 * px && minY < y + b.Y1 * px && maxZ > z + b.Z0 * px && minZ < z + b.Z1 * px;
    }

    /// <summary>
    /// Trifft ein Strahl (Ursprung im Block gemessen, <paramref name="dir"/> mit Länge 1) diesen Block? Getroffene Seite und Weg; beginnt er
    /// in einem Kasten, ist die Seite (0, 0, 0).
    /// </summary>
    public static (int Nx, int Ny, int Nz, double T)? Hit(IBlockAccess world, BlockPos p, ushort id, Vec3d origin, Vec3d dir)
    {
        (int, int, int, double T)? best = null;
        foreach (var b in HitBoxes(world, p, id))
        {
            if (Enter(b, origin, dir) is { } h && (best is null || h.T < best.Value.T)) best = h;
        }
        return best;
    }

    internal static (int Nx, int Ny, int Nz, double T)? Enter(GateBox b, Vec3d origin, Vec3d dir)
    {
        ReadOnlySpan<double> o = [origin.X * 16, origin.Y * 16, origin.Z * 16], d = [dir.X, dir.Y, dir.Z];
        ReadOnlySpan<double> lo = [b.X0, b.Y0, b.Z0], hi = [b.X1, b.Y1, b.Z1];
        double enter = 0, leave = double.MaxValue;
        int axis = -1;
        for (int a = 0; a < 3; a++)
        {
            if (System.Math.Abs(d[a]) < 1e-12)
            {
                if (o[a] < lo[a] || o[a] > hi[a]) return null;
                continue;
            }
            double t1 = (lo[a] - o[a]) / d[a], t2 = (hi[a] - o[a]) / d[a];
            if (t1 > t2) (t1, t2) = (t2, t1);
            if (t1 > enter) { enter = t1; axis = a; }
            leave = System.Math.Min(leave, t2);
        }
        if (enter > leave) return null;
        int Side(int a) => axis == a ? -System.Math.Sign(a == 0 ? dir.X : a == 1 ? dir.Y : dir.Z) : 0;
        return (Side(0), Side(1), Side(2), enter / 16);
    }

    // ---------------- Hubtor ----------------

    /// <summary>
    /// Das ganze Hubtor an dieser Stelle, oder null. Mit <paramref name="placed"/> so, als stünde dieser Block schon dort (vor dem Setzen).
    /// </summary>
    public static LiftGroup? GroupAt(IBlockAccess world, BlockPos p, ushort? placed = null)
    {
        ushort id = placed ?? world.GetBlock(p.X, p.Y, p.Z);
        if (!IsLift(id)) return null;
        int axis = Axis(id);
        var cells = new HashSet<BlockPos> { p };
        var queue = new Queue<BlockPos>(cells);
        while (queue.TryDequeue(out var at) && cells.Count < MaxCells)
            for (int k = 0; k < 4; k++)
            {
                int side = k == 0 ? 1 : k == 1 ? -1 : 0;
                var n = at.Offset(axis == 0 ? side : 0, k == 2 ? 1 : k == 3 ? -1 : 0, axis == 0 ? 0 : side);
                if (SameLift(id, world.GetBlock(n.X, n.Y, n.Z)) && cells.Add(n)) queue.Enqueue(n);
            }
        return new LiftGroup(ItemOf(id), axis, cells.OrderBy(c => c.Y).ThenBy(c => c.X).ThenBy(c => c.Z).First(),
            new(cells.Min(c => c.X), cells.Min(c => c.Y), cells.Min(c => c.Z)), new(cells.Max(c => c.X), cells.Max(c => c.Y), cells.Max(c => c.Z)), cells);
    }

    /// <summary>Der Block eines Hubtors mit richtig gesetzter oberster Reihe: Sie endet dort, wo darüber nichts mehr zum Tor gehört.</summary>
    public static ushort WithTop(IBlockAccess world, BlockPos p, ushort id) =>
        Lift(ItemOf(id), Axis(id), IsOpen(id), !SameLift(id, world.GetBlock(p.X, p.Y + 1, p.Z)));

    // ---------------- Setzen ----------------

    /// <summary>
    /// Kennung beim Setzen. <paramref name="look"/> ist die Blickrichtung, <paramref name="face"/> die angeklickte Seite des Nachbarn
    /// (<see cref="PowerNet.Dirs"/>, sonst außerhalb von 0–5).
    /// </summary>
    public static ushort Place(IBlockAccess world, BlockPos pos, ushort item, int look, int face) =>
        IsHatch(item) ? PlaceHatch(ItemOf(item), look, face) : IsFenceGate(item) ? PlaceFenceGate(world, pos, ItemOf(item), look) : PlaceLift(world, pos, ItemOf(item), look, face);

    /// <summary>Falltür: Angel an der angeklickten Wand und dann oben, bündig mit dem Fußboden darüber. Auf einer Oberseite liegt sie unten, unter einer Decke oben.</summary>
    private static ushort PlaceHatch(ushort item, int look, int face) => face switch
    {
        0 => Hatch(item, 3, false, true),
        1 => Hatch(item, 1, false, true),
        4 => Hatch(item, 0, false, true),
        5 => Hatch(item, 2, false, true),
        3 => Hatch(item, look, false, true),
        _ => Hatch(item, look, false, false),
    };

    /// <summary>
    /// Zauntor wie in Vintage Story: quer zum Blick und vom Spieler weg auf; steht es zwischen Zäunen, richtet es sich nach ihnen. Neben einem gleichen Tor
    /// ohne zweiten Flügel wird es dessen zweiter Flügel (gleiche Richtung, gleich weit offen, die Angel außen; siehe <see cref="Rehung"/>). Sonst
    /// hängt es an der Seite, an der ein Zaun steht, dann an der mit einem vollen Block, sonst links.
    /// </summary>
    private static ushort PlaceFenceGate(IBlockAccess world, BlockPos pos, ushort item, int look)
    {
        ushort Near(int side)
        {
            var (dx, dz) = Facings.Dir(side);
            return world.GetBlock(pos.X + dx, pos.Y, pos.Z + dz);
        }
        bool Fence(int side) => Near(side) is var n && (Fences.Is(n) || JoinsFence(n, (side & 1) == 0 ? 4 : 0));
        int Hold(int side) => Fence(side) ? 2 : BlockRegistry.IsOpaque(Near(side)) || Doors.IsDoor(Near(side)) || BigGates.Is(Near(side)) ? 1 : 0;

        bool alongX = Fence(1) || Fence(3), alongZ = Fence(0) || Fence(2);
        if (alongX != alongZ && alongX != ((look & 1) == 0)) look++;
        look &= 3;
        for (int k = 0; k < 4; k++)
        {
            int side = look + 1 + k * 2 + (k > 1 ? 1 : 0) & 3; // rechts, links, dann davor und dahinter
            ushort n = Near(side);
            if (!IsFenceGate(n) || ItemOf(n) != item || (Facing(n) + side & 1) == 0) continue;
            var (dx, dz) = Facings.Dir(side);
            if (PartnerOf(world, pos.Offset(dx, 0, dz), n) is not null) continue;
            return FenceGate(Facing(n), IsOpen(n), right: side == (Facing(n) + 3 & 3), item);
        }
        return FenceGate(look, false, right: Hold(look + 1 & 3) > Hold(look + 3 & 3), item);
    }

    /// <summary>
    /// Was aus dem Nachbarn wird, wenn dieses Zauntor an <paramref name="pos"/> neben ihn kommt: Hing das vorhandene Tor auf der Seite, auf der jetzt der zweite
    /// Flügel steht, kommt seine Angel nach außen. Null: Er bleibt, wie er ist.
    /// </summary>
    public static (BlockPos At, ushort Id)? Rehung(IBlockAccess world, BlockPos pos, ushort id)
    {
        if (!IsFenceGate(id)) return null;
        var (dx, dz) = Facings.Dir(LatchSide(id));
        var at = pos.Offset(dx, 0, dz);
        ushort n = world.GetBlock(at.X, at.Y, at.Z);
        if (!IsFenceGate(n) || ItemOf(n) != ItemOf(id) || Facing(n) != Facing(id) || HangsRight(n) != HangsRight(id) || PartnerOf(world, at, n) is not null) return null;
        return (at, FenceGate(Facing(n), IsOpen(n), !HangsRight(n), ItemOf(n)));
    }

    /// <summary>Hubtor: Neben oder über einem Block derselben Art gehört es dazu (Achse, offen oder zu), sonst steht es quer zum Blick.</summary>
    private static ushort PlaceLift(IBlockAccess world, BlockPos pos, ushort item, int look, int face)
    {
        // zuerst der angeklickte Nachbar, dann unten, oben und die Seiten
        ReadOnlySpan<int> order = [face is >= 0 and < 6 ? PowerNet.Opposite(face) : 3, 3, 2, 0, 1, 4, 5];
        foreach (int dir in order)
        {
            var n = PowerNet.Step(pos, dir);
            ushort id = world.GetBlock(n.X, n.Y, n.Z);
            if (!IsLift(id) || ItemOf(id) != item) continue;
            if (dir / 2 == (Axis(id) == 0 ? 2 : 0)) continue; // davor oder dahinter: ein anderes Tor
            return WithTop(world, pos, Lift(item, Axis(id), IsOpen(id), true));
        }
        return WithTop(world, pos, Lift(item, look & 1, false, true));
    }
}

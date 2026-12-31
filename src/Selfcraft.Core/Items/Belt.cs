using Selfcraft.Core.Content;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Eine Sorte Förderband (Holz und Gummi): Namen, Tempo im Verhältnis zum Holzband und die Kacheln, aus denen
/// Band und Rolle gezeichnet werden: Riemen oben (Maserung längs der Bahn, je nach Richtung der Kachel in v oder u), Lederkante an der
/// Seite, helle Querleiste, Scheibe der Rolle, Innenseite der Schlaufe und die Fläche des Riemens am Ende der Rolle, dazu der Riemen der
/// Schräge (Maserung wie beim Riemen oben). Wer eine neue Sorte baut, trägt sie hier ein und gibt <see cref="Belt.KindOf"/> ihre Kennungen.
/// </summary>
public sealed record BeltKind(string Key, string Name, string RollerName, double SpeedFactor, int TileBelt, int TileBeltX, int TileEdge, int TileCleat,
    int TileHub, int TileInner, int TileWrap, int TileSlope, int TileSlopeX)
{
    /// <summary>Das einfache Holzband: dunkle Bohlen als Riemen mit hellen Holzleisten und Lederkanten, getrieben von der Holzrolle.</summary>
    public static readonly BeltKind Wood = new("wood", "Holzband", "Holzrolle", 1.0, BlockRegistry.TileBandBelt, BlockRegistry.TileBandBeltX,
        BlockRegistry.TileBandEdge, BlockRegistry.TileBandCleat, BlockRegistry.TileBandHub, BlockRegistry.TileBandInner, BlockRegistry.TileBandWrap,
        BlockRegistry.TileBandSlope, BlockRegistry.TileBandSlopeX);

    /// <summary>Fest statt aus <see cref="Rubber"/>: Das Paket legt damit seine Blöcke an, während diese Sorte selbst noch auf die Kacheln wartet.</summary>
    public const string RubberName = "Gummiförderband", RubberRollerName = "Stahlrolle";

    /// <summary>
    /// Das Gummiband der Industrie: ein glatter schwarzer Gurt mit gelben Kanten auf Stahlrollen. Er läuft bei gleicher Drehzahl doppelt so schnell und
    /// darf doppelt so lang sein.
    /// </summary>
    public static readonly BeltKind Rubber = new("rubber", RubberName, RubberRollerName, 2.0, EpochTiles.Tile(EpochTiles.Belt), EpochTiles.Tile(EpochTiles.BeltX),
        EpochTiles.Tile(EpochTiles.BeltEdge), EpochTiles.Tile(EpochTiles.BeltCleat), EpochTiles.Tile(EpochTiles.BeltHub), EpochTiles.Tile(EpochTiles.BeltInner),
        EpochTiles.Tile(EpochTiles.BeltWrap), EpochTiles.Tile(EpochTiles.BeltSlope), EpochTiles.Tile(EpochTiles.BeltSlopeX))
    {
        Belt = EpochIds.RubberBelt, Roller = EpochIds.RubberRoller, Up = EpochIds.RubberUp, Down = EpochIds.RubberDown,
        MaxLane = 2 * Items.Belt.MaxLane, MaxLink = 2 * Items.Belt.MaxLinkLength,
    };

    /// <summary>Kennungen: waagerechtes Band, Rolle und die beiden Schrägen, je die erste von vier Richtungen.</summary>
    public ushort Belt { get; init; } = BlockIds.Conveyor;
    public ushort Roller { get; init; } = BlockIds.BeltRoller;
    public ushort Up { get; init; } = BlockIds.ConveyorUp;
    public ushort Down { get; init; } = BlockIds.ConveyorDown;

    /// <summary>So viele Stücke gehören höchstens zu einer Bahn, so lang zieht der Bandverbinder.</summary>
    public int MaxLane { get; init; } = Items.Belt.MaxLane;
    public int MaxLink { get; init; } = Items.Belt.MaxLinkLength;
}

/// <summary>
/// Förderband als Bahn, wie bei Create: Das Band (<see cref="BlockIds.Conveyor"/>) ist ein stilles Stück Schlaufe ohne Wellenanschluss; die Bandrolle
/// (<see cref="BlockIds.BeltRoller"/>) sitzt am Ende, nimmt als einziges Teil der Bahn Kraft von der Seite an und dreht den ganzen Riemen.
/// Alle Bänder und Rollen in einer geraden Reihe mit derselben Richtung und Sorte bilden eine Bahn; sie läuft, sobald mindestens eine
/// Rolle in ihr Kraft hat, mit der Drehzahl der schnellsten Rolle. Wie schnell der Riemen läuft, folgt allein aus der Drehzahl:
/// <see cref="RollerRatio"/> Umdrehungen der Rollen je Wellenumdrehung, Umfang der Rollen gleich <see cref="CleatsPerTurn"/> Leisten zu
/// je <see cref="CleatPitch"/> Pixeln. Gegenstände und Spieler, die obenauf liegen bzw. stehen, fahren mit derselben Geschwindigkeit
/// mit; Server (Gegenstände), Spiel (Spieler) und Zeichner (Leisten) rechnen hiermit. Mit dem Bandverbinder (<see cref="BandLink"/>)
/// zieht man eine Bahn zwischen zwei Rollen.
/// <para>
/// Stufe 2: Schrägen (<see cref="Shape.Up"/>, <see cref="Shape.Down"/>) laufen von Rolle zu Rolle um 45° hinauf oder hinab; eine Bahn ist deshalb
/// nicht mehr immer eine gerade Reihe gleicher Kennungen, sondern ein Weg von Zelle zu Zelle (<see cref="Next"/>, <see cref="Previous"/>,
/// <see cref="Lane"/>).
/// </para>
/// <para>
/// Stufe 3: Der Riemen läuft sichtbar um die Trommeln (<see cref="BandPath"/>): Eine Rolle am Ende der Bahn trägt den Riemen in einem Halbkreis um
/// sich herum, eine Rolle zwischen waagerechtem Stück und Schräge hat einen Bogen (abwärts knickend) oder eine Ausrundung (aufwärts knickend, im Tal). Die Form jeder Zelle
/// ist deshalb eine Kurve (<see cref="BandProfile"/>, <see cref="ProfileAt"/>), die von den Nachbarn der Rolle abhängt; Kollision, Gegenstände und Spieler
/// richten sich genau nach ihr (<see cref="SolidIn"/>, <see cref="SurfaceAt(IBlockAccess, BlockPos, double)"/>, <see cref="CarryAt"/>).
/// </para>
/// </summary>
public static class Belt
{
    /// <summary>Abstand der Querleisten auf dem Riemen (Pixel).</summary>
    public const float CleatPitch = 4;

    /// <summary>So viele Leisten laufen je Wellenumdrehung über die Rolle.</summary>
    public const int CleatsPerTurn = 18;

    /// <summary>
    /// Die Trommel der Rolle dreht so viel schneller als die Welle. Der Wellenwinkel läuft nach zwei Umdrehungen von vorn; die Scheiben der Trommel sehen
    /// nach jeder Achtelumdrehung gleich aus, daher genügt ein Vielfaches von 1/16, damit sie an dieser Stelle nicht springen (2 9/16 · 2 · 8 ist ganz).
    /// </summary>
    public const float RollerRatio = 2.3125f;

    /// <summary>
    /// Laufhalbmesser der Trommel (Pixel, ≈ 4,96), passend zu Leisten und Übersetzung: bei diesem Halbmesser läuft ihre Oberfläche so schnell wie
    /// der Riemen. Gezeichnet läuft der Riemen im Halbmesser <see cref="BandPath.R"/> (5 Pixel) um die Trommel: gut ein halbes Prozent Unterschied.
    /// </summary>
    public static readonly float RollerRadius = CleatsPerTurn * CleatPitch / (2 * System.MathF.PI * RollerRatio);

    /// <summary>
    /// Das Band läuft wie bei Create auf Wellenhöhe (Mitte des Blocks), ohne Gestell: die obere Bahn reicht bis <see cref="SurfacePx"/> Pixel
    /// (11 bis 13), darauf stehen Füße und liegen Gegenstände. Kollision, Auswahlrahmen und Standhöhe folgen dieser Oberfläche. Unter der
    /// Schlaufe ist es offen, aber niedriger als eine Spielerfigur: der Körper des Blocks gilt bis zur Oberfläche als fest.
    /// </summary>
    public const float SurfacePx = 13;

    /// <summary>Höhe der Oberfläche in Blockhöhen (13/16): hier stehen Füße und liegen Gegenstände.</summary>
    public const double Surface = SurfacePx / 16.0;

    /// <summary>So viele Stücke (Bänder und Rollen) gehören höchstens zu einer Bahn, von der treibenden Rolle aus gezählt.</summary>
    public const int MaxLane = 64;

    /// <summary>
    /// So viele Blöcke ist ein Band, das der Bandverbinder zieht, höchstens lang, die beiden Rollen mitgezählt (Create: 20). Hand gesetzte
    /// Bahnen dürfen länger sein (<see cref="MaxLane"/>).
    /// </summary>
    public const int MaxLinkLength = 20;

    // ---------------- Form und Lauf einer Zelle ----------------

    /// <summary>
    /// Wie eine Zelle der Bahn liegt: waagerecht, oder als Schräge um 45° steigend (<see cref="Up"/>) oder fallend (<see cref="Down"/>) in Laufrichtung,
    /// je Block ein Block hinauf oder hinab. Die Rollen sind immer waagerecht (Trommel); die Schräge läuft von der Mitte der unteren Rolle zur Mitte
    /// der oberen, ihr Riemen liegt in Fünf Pixeln Abstand von dieser Geraden und berührt die Trommeln der Rollen dort von außen (tangential).
    /// </summary>
    public enum Shape : byte { Flat, Up, Down }

    /// <summary>Form der Zelle (aus der Kennung).</summary>
    public static Shape ShapeOf(ushort id) => Facings.Base(id) switch
    {
        BlockIds.ConveyorUp or EpochIds.RubberUp => Shape.Up,
        BlockIds.ConveyorDown or EpochIds.RubberDown => Shape.Down,
        _ => Shape.Flat,
    };

    /// <summary>Ist die Zelle eine Schräge (steigend oder fallend)?</summary>
    public static bool IsSlope(ushort id) => ShapeOf(id) != Shape.Flat;

    /// <summary>
    /// Wie weit der Kern eines Körpers in Laufrichtung reicht, wenn er auf einer gekrümmten oder geneigten Fläche steht (Blöcke, je Seite): nur dieser
    /// schmale Streifen um seine Mitte stößt an die Oberfläche, nicht sein ganzer Grundriss (sonst schwebte jeder Fuß um eine halbe Breite über dem Riemen;
    /// bei 45° sind es höchstens 0,02 Blöcke).
    /// </summary>
    public const double SlopeCore = 0.02;

    /// <summary>Der Weg entlang einer Schräge ist so viel länger als der waagerechte (1/√2: Anteil der Geschwindigkeit, der waagerecht ankommt).</summary>
    public static readonly double SlopeCos = System.Math.Cos(System.Math.PI / 4);

    /// <summary>Wie viel von der Geschwindigkeit eines Mitgenommenen mindestens waagerecht bleibt (an der steilsten Stelle der Trommel am Ende).</summary>
    public const double MinCarry = 0.5;

    /// <summary>
    /// Höhe der Oberfläche in Blockhöhen über der Unterkante des Blocks an der Stelle <paramref name="along"/> (−0,5 hinten bis 0,5 vorn in
    /// Laufrichtung) für ein Stück zwischen waagerechten Nachbarn: waagerecht überall <see cref="Surface"/>; auf einer Schräge ein Gefälle von 1:1,
    /// in der Mitte 15,07 Pixel (die Gerade liegt fünf Pixel neben der Wellenlinie), am höheren Rand bis 23 Pixel, also gut sieben Pixel im Block darüber
    /// (dort wirkt sie auch, siehe <see cref="SpillIn"/>). Für eine Rolle an einer Schräge oder am Ende der Bahn: <see cref="SurfaceAt(IBlockAccess, BlockPos, double)"/>.
    /// </summary>
    public static double SurfaceAt(ushort id, double along)
    {
        var prof = BandPath.Profile(id, IsSlope(id) ? BandPath.FixedMask(id) : BandPath.FlatThrough);
        return prof.HeightAt(System.Math.Clamp((along + 0.5) * 16, prof.First, prof.Last))!.Value / 16;
    }

    /// <summary>Um wie viele Blöcke die Bahn von dieser Zelle zur nächsten (in Laufrichtung) weiterläuft: waagerecht, auf einer Schräge auch hinauf oder hinab.</summary>
    public static (int X, int Y, int Z) Run(ushort id)
    {
        var (dx, dz) = Facings.Dir(Facings.Of(id));
        return (dx, ShapeOf(id) switch { Shape.Up => 1, Shape.Down => -1, _ => 0 }, dz);
    }

    /// <summary>Blöcke je Sekunde bei dieser Drehzahl der Welle (Bogenmaß je Sekunde); Dampfmaschine 2,4 → gut 1,7.</summary>
    public static double Speed(float shaftSpeed) => System.Math.Max(0, shaftSpeed) * CleatsPerTurn * CleatPitch / (2 * System.Math.PI * 16);

    // ---------------- Teile einer Bahn ----------------

    /// <summary>Ein Stück Band (waagerecht oder Schräge, ohne Rolle).</summary>
    public static bool IsBand(ushort id) => Facings.Base(id) is BlockIds.Conveyor or BlockIds.ConveyorUp or BlockIds.ConveyorDown or EpochIds.RubberBelt or EpochIds.RubberUp or EpochIds.RubberDown;

    public static bool IsRoller(ushort id) => Facings.Base(id) is BlockIds.BeltRoller or EpochIds.RubberRoller;

    /// <summary>Gehört der Block zu einer Bahn (Band oder Rolle)?</summary>
    public static bool IsLane(ushort id) => IsBand(id) || IsRoller(id);

    /// <summary>Sorte des Bandes oder der Rolle, oder null für alles andere.</summary>
    public static BeltKind? KindOf(ushort id) => EpochIds.IsLane(id) ? BeltKind.Rubber : IsLane(id) ? BeltKind.Wood : null;

    /// <summary>Anschlüsse der Rolle (Bitmaske wie <see cref="PowerNet.Ports"/>): die beiden Seiten quer zur Laufrichtung, dort sitzt die Welle.</summary>
    public static int ShaftPorts(ushort id) => Facings.Dir(Facings.Of(id)).X != 0 ? 0b110000 : 0b000011;

    /// <summary>Liegt <paramref name="b"/> von <paramref name="a"/> aus eine Zelle weiter in Laufrichtung und <paramref name="dy"/> Blöcke höher, und gehören beide zu einer Bahn?</summary>
    internal static bool Joins(ushort a, ushort b, int dy)
    {
        if (!IsLane(a) || !IsLane(b) || Facings.Of(a) != Facings.Of(b) || KindOf(a) != KindOf(b)) return false;
        var (sa, sb) = (ShapeOf(a), ShapeOf(b));
        return dy switch
        {
            0 => sa == Shape.Flat && sb == Shape.Flat,
            // eine Schräge geht von Rolle zu Rolle: die Rolle am Fuß setzt die steigende an, die am Kopf nimmt sie auf (fallend umgekehrt)
            1 => sa == Shape.Up && (sb == Shape.Up || IsRoller(b)) || IsRoller(a) && sa == Shape.Flat && sb == Shape.Up,
            _ => sa == Shape.Down && (sb == Shape.Down || IsRoller(b)) || IsRoller(a) && sa == Shape.Flat && sb == Shape.Down,
        };
    }

    /// <summary>Die nächste Zelle der Bahn in Laufrichtung (gleich hoch oder eins höher oder tiefer, je nach Schräge), oder null.</summary>
    public static BlockPos? Next(IBlockAccess w, BlockPos p) => Neighbour(w, p, 1);

    /// <summary>Die Zelle der Bahn davor (gegen die Laufrichtung), oder null.</summary>
    public static BlockPos? Previous(IBlockAccess w, BlockPos p) => Neighbour(w, p, -1);

    private static BlockPos? Neighbour(IBlockAccess w, BlockPos p, int sign)
    {
        ushort a = w.GetBlock(p.X, p.Y, p.Z);
        if (!IsLane(a)) return null;
        var (dx, dz) = Facings.Dir(Facings.Of(a));
        foreach (int dy in new[] { 0, 1, -1 })
        {
            var q = p.Offset(dx * sign, dy * sign, dz * sign);
            if (!w.IsLoaded(q.X, q.Y, q.Z)) continue;
            ushort b = w.GetBlock(q.X, q.Y, q.Z);
            if (sign > 0 ? Joins(a, b, dy) : Joins(b, a, dy)) return q;
        }
        return null;
    }

    // ---------------- Fläche ----------------

    /// <summary>Die Fläche der Zelle bei (x, y, z) mit der Kennung <paramref name="id"/>: bei einer Rolle nach ihren Nachbarn, sonst fest nach der Form.</summary>
    public static BandProfile ProfileAt(IBlockAccess w, int x, int y, int z, ushort id) => BandPath.Profile(id, BandPath.MaskAt(w, x, y, z, id));

    /// <summary>Wie <see cref="ProfileAt(IBlockAccess, int, int, int, ushort)"/> für eine Zelle der Welt.</summary>
    public static BandProfile ProfileAt(IBlockAccess w, BlockPos p) => ProfileAt(w, p.X, p.Y, p.Z, w.GetBlock(p.X, p.Y, p.Z));

    /// <summary>
    /// Höhe der Oberfläche in Blockhöhen über der Unterkante der Zelle an der Stelle <paramref name="along"/> (−0,5 hinten bis 0,5 vorn in Laufrichtung),
    /// mit Blick auf die Nachbarn: eine Rolle am Ende der Bahn läuft zum Rand hin rund ab, eine an einer Schräge setzt deren Gerade fort. Außerhalb des Riemens
    /// (an den Enden einer Rolle am Ende der Bahn) gilt die Höhe am nächsten Rand.
    /// </summary>
    public static double SurfaceAt(IBlockAccess w, BlockPos p, double along)
    {
        var prof = ProfileAt(w, p);
        return prof.HeightAt(System.Math.Clamp((along + 0.5) * 16, prof.First, prof.Last))!.Value / 16;
    }

    /// <summary>
    /// Höhe, in der ein schmaler Körper (<see cref="SlopeCore"/> je Seite) an der Stelle <paramref name="along"/> aufliegt (Blockhöhen über der
    /// Unterkante der Zelle, die höchste Stelle unter seinem Kern), oder null, wenn dort kein Riemen mehr ist (hinter dem Ende einer Rolle).
    /// </summary>
    public static double? RestAt(IBlockAccess w, BlockPos p, double along)
    {
        var prof = ProfileAt(w, p);
        double? top = prof.MaxOver((along - SlopeCore + 0.5) * 16, (along + SlopeCore + 0.5) * 16);
        return top / 16;
    }

    /// <summary>Steigung der Oberfläche an dieser Stelle in Laufrichtung (Höhe je Weg): 1 steigt unter 45°, −1 fällt, 0 ist waagerecht; an den runden Stellen der Trommel dazwischen und darüber.</summary>
    public static double GradeAt(IBlockAccess w, BlockPos p, double along) => ProfileAt(w, p).GradeAt((along + 0.5) * 16);

    /// <summary>Hat die Zelle eine gekrümmte oder geneigte Fläche (Schräge, Rolle an einer Schräge oder am Ende der Bahn)?</summary>
    public static bool OnIncline(IBlockAccess w, BlockPos p) => IsLane(w.GetBlock(p.X, p.Y, p.Z)) && !ProfileAt(w, p).IsFlat;

    /// <summary>
    /// Höhe der Oberfläche unter dem Kern eines Körpers (Mitte seines Grundrisses, <see cref="SlopeCore"/> je Seite; Blockhöhen über der Unterkante der
    /// Zelle), an der Stelle des Kerns, die höher liegt; null, wenn der Kern nicht über dem Riemen der Zelle liegt.
    /// </summary>
    private static double? CoreHeight(BandProfile prof, ushort id, int x, int z, double minX, double minZ, double maxX, double maxZ)
    {
        var (dx, dz) = Facings.Dir(Facings.Of(id));
        double c = dx != 0 ? ((minX + maxX) / 2 - x - 0.5) * dx : ((minZ + maxZ) / 2 - z - 0.5) * dz;
        return prof.MaxOver((c - SlopeCore + 0.5) * 16, (c + SlopeCore + 0.5) * 16) / 16;
    }

    /// <summary>
    /// Stößt ein Quader (Weltkoordinaten) im Bereich dieser Zelle an den festen Teil von Band oder Rolle? Waagerecht über die ganze Zelle: von unten bis zur
    /// Oberfläche des Riemens; sonst (Schräge, Rollen an Schrägen und am Ende der Bahn) bis zur Höhe der Oberfläche unter dem Kern des Körpers.
    /// </summary>
    public static bool SolidIn(IBlockAccess w, ushort id, int x, int y, int z, double minX, double minY, double minZ, double maxX, double maxY, double maxZ) =>
        SupportHeight(w, id, x, y, z, minX, minZ, maxX, maxZ) is { } h && minY < y + h - 1e-7;

    /// <summary>
    /// Bis zu welcher Höhe (Blockhöhen über der Unterkante der Zelle) die Zelle einen Körper mit diesem Grundriss trägt, nach derselben Regel wie
    /// <see cref="SolidIn"/>: bei waagerechter Fläche über den ganzen Grundriss, sonst unter seinem Kern; null, wenn sie ihn nicht trägt (der Kern liegt neben dem Riemen).
    /// Wer einen Körper auf die Fläche setzt (der Server die Gegenstände), nimmt das Höchste über alle Zellen, die der Grundriss berührt: dann stößt er nirgends an.
    /// </summary>
    public static double? SupportHeight(IBlockAccess w, ushort id, int x, int y, int z, double minX, double minZ, double maxX, double maxZ)
    {
        var prof = ProfileAt(w, x, y, z, id);
        return prof.IsFlat ? prof.Top / 16 : CoreHeight(prof, id, x, z, minX, minZ, maxX, maxZ);
    }

    /// <summary>
    /// Die Fläche reicht an der Schräge (und an den Rollen an ihr) bis zu gut 7 Pixel in den Block darüber. Berührt der Quader diesen Überstand der Zelle
    /// (<paramref name="id"/> bei x, y, z), der in Wahrheit im Block y + 1 liegt? Die Körper fragen dafür die Reihe unter ihren Füßen mit.
    /// </summary>
    public static bool SpillIn(IBlockAccess w, ushort id, int x, int y, int z, double minX, double minY, double minZ, double maxX, double maxY, double maxZ)
    {
        var prof = ProfileAt(w, x, y, z, id);
        return prof.Top > BandPath.Cell + 1e-9 && CoreHeight(prof, id, x, z, minX, minZ, maxX, maxZ) is { } s && s > 1 && minY < y + s - 1e-7 && maxY > y + 1;
    }

    /// <summary>
    /// Wie viele Blöcke über der Zelle (Reihen y + 1 bis y + n) frei sein müssen, damit ein Körper überall auf ihrer Fläche aufrecht stehen kann, ohne mit dem
    /// Kopf anzustoßen: <see cref="Physics.PlayerBody.Height"/> über der höchsten Stelle der Fläche, in Blöcken über der Zelle gezählt. Waagerecht (13 + 28,8 Pixel): 2;
    /// an einer Schräge und an der Rolle an ihrem Fuß (die Fläche reicht bis 23 Pixel, dazu 28,8): 3.
    /// </summary>
    public static int HeadRows(BandProfile prof) => (int)System.Math.Ceiling((prof.Top + Physics.PlayerBody.Height * BandPath.Cell - 1e-6) / BandPath.Cell) - 1;

    /// <summary>So viele Reihen über einer Zelle schützt der Überstand höchstens (mehr als <see cref="HeadRows"/> gibt es an keiner Stelle).</summary>
    private const int MaxHeadRows = 4;

    /// <summary>
    /// Liegt <paramref name="pos"/> in dem Raum über einer Schräge (oder der Rolle an ihrem Fuß), den ein stehender Körper braucht (<see cref="HeadRows"/>)? Dann ist es die
    /// Zelle der Bahn darunter (<paramref name="rows"/>: so viele Blöcke bleiben dort frei), sonst null. Dort darf nichts Festes gesetzt werden: es steckte in der Fläche
    /// (die Reihe über der Zelle) oder stieße dem Fahrenden an den Kopf.
    /// </summary>
    public static BlockPos? HeadroomOwner(IBlockAccess w, BlockPos pos, out int rows)
    {
        for (int k = 1; k <= MaxHeadRows; k++)
        {
            var below = pos.Offset(0, -k, 0);
            if (!IsLane(w.GetBlock(below.X, below.Y, below.Z))) continue;
            var prof = ProfileAt(w, below);
            if (prof.Top <= BandPath.Cell + 1e-9 || k > HeadRows(prof)) continue;
            rows = HeadRows(prof);
            return below;
        }
        rows = 0;
        return null;
    }

    /// <summary>
    /// Die Zelle der Bahn, die den trägt, der bei <paramref name="feet"/> (Block unter den Füßen) steht: der Block selbst oder, bei einer Schräge (oder
    /// einer Rolle an ihr), die darunter (ihre Oberfläche reicht in den Block darüber). Null, wenn dort keine Bahn liegt.
    /// </summary>
    public static BlockPos? CellUnder(IBlockAccess w, BlockPos feet)
    {
        if (IsLane(w.GetBlock(feet.X, feet.Y, feet.Z))) return feet;
        var below = feet.Offset(0, -1, 0);
        return IsLane(w.GetBlock(below.X, below.Y, below.Z)) && ProfileAt(w, below).Top > BandPath.Cell + 1e-9 ? below : null;
    }

    /// <summary>
    /// Alle Stücke der Bahn, zu der <paramref name="start"/> gehört: die Reihe gleicher Bänder und Rollen in Laufrichtung und dagegen
    /// (nur geladene Blöcke), höchstens <paramref name="max"/> (0: so viele, wie die Sorte erlaubt). Leer, wenn dort kein Teil einer Bahn liegt.
    /// </summary>
    public static List<BlockPos> Lane(IBlockAccess w, BlockPos start, int max = 0)
    {
        ushort id = w.GetBlock(start.X, start.Y, start.Z);
        var list = new List<BlockPos>();
        if (KindOf(id) is not { } kind) return list;
        if (max <= 0) max = kind.MaxLane;
        list.Add(start);
        foreach (int sign in new[] { 1, -1 })
        {
            var p = start;
            while (list.Count < max && Neighbour(w, p, sign) is { } q && !list.Contains(q))
            {
                list.Add(q);
                p = q;
            }
        }
        return list;
    }

    /// <summary>
    /// Wie schnell jedes Stück der Bahnen läuft: Jede Rolle mit Drehzahl (Wellenwinkel je Sekunde) lässt ihre ganze Bahn mit dieser Drehzahl
    /// laufen, gewichtet mit dem Tempo der Sorte; haben mehrere Rollen Kraft, gilt die schnellste. Stücke ohne Eintrag stehen still.
    /// Server (Gegenstände) und Spiel (Spieler, Leisten) rechnen mit derselben Regel.
    /// </summary>
    public static Dictionary<BlockPos, float> LaneSpeeds(IBlockAccess w, IEnumerable<(BlockPos Pos, float Speed)> rollers)
    {
        var result = new Dictionary<BlockPos, float>();
        var driving = rollers.Where(r => r.Speed > 0 && KindOf(w.GetBlock(r.Pos.X, r.Pos.Y, r.Pos.Z)) is not null)
            .Select(r => (r.Pos, Speed: r.Speed * (float)KindOf(w.GetBlock(r.Pos.X, r.Pos.Y, r.Pos.Z))!.SpeedFactor))
            .OrderByDescending(r => r.Speed);
        foreach (var (pos, speed) in driving)
        {
            if (result.ContainsKey(pos)) continue; // liegt schon in einer schnelleren Bahn
            foreach (var cell in Lane(w, pos)) result.TryAdd(cell, speed);
        }
        return result;
    }

    /// <summary>
    /// Wie schnell etwas, das oben auf dem Block liegt oder steht, mitgenommen wird (Blöcke je Sekunde); <paramref name="laneSpeed"/> ist
    /// die Drehzahl der Bahn (<see cref="LaneSpeeds"/>). Kein Band und keine Rolle: (0, 0). Auf einer Schräge kommt nur der waagerechte Teil des Weges
    /// an (cos 45°); für Rollen, die nicht flach sind, und genaue Stellen: <see cref="CarryAt"/>.
    /// </summary>
    public static (double X, double Z) Carry(ushort id, float laneSpeed)
    {
        if (!IsLane(id) || laneSpeed <= 0) return (0, 0);
        var (dx, dz) = Facings.Dir(Facings.Of(id));
        double v = Speed(laneSpeed) * (IsSlope(id) ? SlopeCos : 1);
        return (dx * v, dz * v);
    }

    /// <summary>Wo in der Zelle <paramref name="cell"/> die Stelle (<paramref name="x"/>, <paramref name="z"/>) liegt, in Laufrichtung (−0,5 hinten bis 0,5 vorn).</summary>
    public static double AlongIn(IBlockAccess w, BlockPos cell, double x, double z)
    {
        var (dx, dz) = Facings.Dir(Facings.Of(w.GetBlock(cell.X, cell.Y, cell.Z)));
        return dx != 0 ? (x - cell.X - 0.5) * dx : (z - cell.Z - 0.5) * dz;
    }

    /// <summary>
    /// Wie schnell der Riemen unter dem Körper mit den Füßen bei <paramref name="feet"/> ihn mitnimmt (Blöcke je Sekunde, waagerecht); <paramref name="laneSpin"/>
    /// nennt die Drehzahl der Bahn für eine Zelle. (0, 0), wo darunter kein Band ist. Das trägt <see cref="Physics.PlayerBody.Rider"/>.
    /// </summary>
    public static (double X, double Z) CarryUnder(IBlockAccess w, Vec3d feet, Func<BlockPos, float> laneSpin)
    {
        var below = new BlockPos((int)System.Math.Floor(feet.X), (int)System.Math.Floor(feet.Y - 0.05), (int)System.Math.Floor(feet.Z));
        return CellUnder(w, below) is { } cell ? CarryAt(w, cell, AlongIn(w, cell, feet.X, feet.Z), laneSpin(cell)) : (0, 0);
    }

    /// <summary>
    /// Wie <see cref="Carry(ushort, float)"/> an einer Stelle der Zelle <paramref name="cell"/> (<paramref name="along"/> wie bei
    /// <see cref="SurfaceAt(IBlockAccess, BlockPos, double)"/>): Der Riemen läuft mit seinem Tempo <em>entlang seiner Fläche</em>; waagerecht kommt davon der Anteil an,
    /// den die Neigung dort lässt (cos der Steigung: 1 auf dem Waagerechten, 0,71 auf der Schräge, dazwischen an den Rundungen der Trommel; höchstens
    /// <see cref="MinCarry"/> weniger). Den Rest macht das Steigen oder Fallen der Fläche.
    /// </summary>
    public static (double X, double Z) CarryAt(IBlockAccess w, BlockPos cell, double along, float laneSpeed)
    {
        ushort id = w.GetBlock(cell.X, cell.Y, cell.Z);
        if (!IsLane(id) || laneSpeed <= 0) return (0, 0);
        var (dx, dz) = Facings.Dir(Facings.Of(id));
        double g = ProfileAt(w, cell.X, cell.Y, cell.Z, id).GradeAt((along + 0.5) * 16);
        double v = Speed(laneSpeed) * System.Math.Max(MinCarry, 1 / System.Math.Sqrt(1 + g * g));
        return (dx * v, dz * v);
    }
}

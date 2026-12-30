using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    /// <summary>Bauteile: Dächer, hinter Treppen und Halbblöcken.</summary>
    public const ushort RoofsFrom = ShapesFrom + Shapes.MaterialLimit * Shapes.PerMaterial;
    public const ushort BuiltEnd = RoofsFrom + Roofs.KindLimit * Roofs.PerKind;

    /// <summary>Zweiter Dachbereich für die Arten ab <see cref="Roofs.KindLimit"/> (der erste ist voll), ganz hinter den Baublöcken.</summary>
    public const ushort Roofs2From = 46000, Roofs2End = Roofs2From + Roofs.MoreLimit * Roofs.PerKind;
}

/// <summary>Womit ein Dach gedeckt ist, je Epoche etwas Neues. Nur hinten anfügen: die Reihenfolge legt Kennungen fest.</summary>
public enum RoofKind : byte
{
    Thatch, // Strohdach (Steinzeit)
    Shingle, // Schindeldach (Kupferzeit)
    Tile, // Ziegeldach (Bronzezeit)
    Slate, // Schieferdach (Eisenzeit)
    Copper, // Kupferdach (Stahl und Dampf)
    Sheet, // Blechdach (Strom)
    Earth, // Erddach (erster Tag): Erde auf Stöcken
    // Paket Deko: Ziegeldächer in den weiteren Farben des Bienenkorbofens (Reihenfolge wie DecoRoofIds.Colored), Bambus und verwittertes Stroh
    TileBlack, TileBrown, TileCream, TileFire, TileGray, TileOrange, TileTan,
    Bamboo,
    AgedThatch,
    // Zweiter Bereich (BlockIds.Roofs2From): Bretterdächer in den Hölzern, Reihenfolge wie Trees.AllPlanks
    WoodOak, WoodBirch, WoodPine, WoodMaple, WoodLarch, WoodWalnut, WoodAcacia, WoodBaldCypress, WoodRedwood, WoodKapok, WoodEbony, WoodPurpleheart,
    WoodAged, // aus alten Brettern (wie WoodVariants.Aged)
}

/// <summary>
/// Bauen und Einrichten: Dächer. Je Art (<see cref="RoofKind"/>) <see cref="PerKind"/> Kennungen: 0–3 Dachschräge (Richtung, in die sie
/// ansteigt), 4 und 5 First (längs X, längs Z), die übrigen sind frei. Grat, Kehle, Giebel, Traufe und Walm entstehen aus den Nachbarn
/// (<see cref="Mask"/>), alle Arten und das schräge Glasdach passen aneinander. Der erste Bereich (<see cref="BlockIds.RoofsFrom"/>) fasst
/// <see cref="KindLimit"/> Arten und ist voll; die weiteren stehen ab <see cref="BlockIds.Roofs2From"/> und verhalten sich genauso.
/// </summary>
public static class Roofs
{
    public const int PerKind = 16, KindLimit = 16, MoreLimit = 32, Slopes = 0, Ridges = 4, States = 6;

    /// <summary>Name, Schlüssel, Stoff und Härte je Art; die Kachel gibt <see cref="TileOf"/>.</summary>
    public static readonly (string Name, string Key, BlockMaterial Material, float Hardness)[] Kinds =
    [
        ("Strohdach", "thatch", BlockMaterial.Plant, 0.6f), ("Schindeldach", "shingle", BlockMaterial.Wood, 1.0f), ("Ziegeldach", "tile", BlockMaterial.Stone, 1.4f),
        ("Schieferdach", "slate", BlockMaterial.Stone, 1.4f), ("Kupferdach", "copper", BlockMaterial.Stone, 1.6f), ("Blechdach", "sheet", BlockMaterial.Stone, 1.6f),
        ("Erddach", "earth", BlockMaterial.Soil, 0.9f),
        ("Ziegeldach (schwarz)", "tile_black", BlockMaterial.Stone, 1.4f), ("Ziegeldach (braun)", "tile_brown", BlockMaterial.Stone, 1.4f),
        ("Ziegeldach (cremefarben)", "tile_cream", BlockMaterial.Stone, 1.4f), ("Ziegeldach (Feuerton)", "tile_fire", BlockMaterial.Stone, 1.4f),
        ("Ziegeldach (grau)", "tile_gray", BlockMaterial.Stone, 1.4f), ("Ziegeldach (orange)", "tile_orange", BlockMaterial.Stone, 1.4f),
        ("Ziegeldach (hellbraun)", "tile_tan", BlockMaterial.Stone, 1.4f),
        ("Bambusdach", "bamboo", BlockMaterial.Wood, 1.0f), ("Altes Strohdach", "thatch_aged", BlockMaterial.Plant, 0.6f),
        Boarded("Eiche", "oak"), Boarded("Birke", "birch"), Boarded("Kiefer", "pine"), Boarded("Ahorn", "maple"), Boarded("Lärche", "larch"),
        Boarded("Walnuss", "walnut"), Boarded("Akazie", "acacia"), Boarded("Sumpfzypresse", "bald_cypress"), Boarded("Mammutbaum", "redwood"),
        Boarded("Kapok", "kapok"), Boarded("Ebenholz", "ebony"), Boarded("Purpurherz", "purpleheart"),
        ("Altes Bretterdach", "boards_aged", BlockMaterial.Wood, 1.0f),
    ];

    private static (string Name, string Key, BlockMaterial Material, float Hardness) Boarded(string wood, string key) =>
        ($"Bretterdach ({wood})", "boards_" + key, BlockMaterial.Wood, 1.0f);

    /// <summary>Kachel der Deckung: die sechs aus der Gruppe Deckstoffe liegen dort vorn, das Erddach gehört zum Bauen mit Erde, der Rest zum Paket Deko.</summary>
    public static int TileOf(RoofKind kind) => IsWooden(kind) ? WareTiles.RoofBoards(WoodOf(kind)) : kind == RoofKind.Earth ? Earthen.Tile(Earthen.TileSod)
        : kind > RoofKind.Earth ? Content.DecoRoofTiles.Of(kind) : Modern.Tile(ModernGroup.Roofing, (int)kind);

    /// <summary>Dach aus gebrannten Dachziegeln, gleich welcher Farbe.</summary>
    public static bool IsCeramic(RoofKind kind) => kind is RoofKind.Tile or >= RoofKind.TileBlack and <= RoofKind.TileTan;

    /// <summary>Bretterdach, gleich aus welchem Holz.</summary>
    public static bool IsWooden(RoofKind kind) => kind is >= RoofKind.WoodOak and <= RoofKind.WoodAged;

    /// <summary>So viele Hölzer gibt es als Bretterdach, alte Bretter mitgezählt.</summary>
    public const int Woods = RoofKind.WoodAged - RoofKind.WoodOak + 1;

    /// <summary>Holz eines Bretterdachs (wie in <see cref="WoodVariants"/>).</summary>
    public static int WoodOf(RoofKind kind) => kind - RoofKind.WoodOak;

    /// <summary>Bretterdach aus diesem Holz.</summary>
    public static RoofKind Wooden(int wood) => (RoofKind)((int)RoofKind.WoodOak + wood);

    /// <summary>Stelle (Art · <see cref="PerKind"/> + Zustand) zur Kennung; −1: in keinem der beiden Bereiche.</summary>
    private static int Index(ushort id) =>
        id >= BlockIds.Roofs2From ? id < BlockIds.Roofs2End ? KindLimit * PerKind + id - BlockIds.Roofs2From : -1
        : id >= BlockIds.RoofsFrom && id < BlockIds.BuiltEnd ? id - BlockIds.RoofsFrom : -1;

    /// <summary>Kennung zu Art und Zustand, in ihrem der beiden Bereiche.</summary>
    private static ushort Id(RoofKind kind, int state) => (ushort)((int)kind < KindLimit
        ? BlockIds.RoofsFrom + (int)kind * PerKind + state
        : BlockIds.Roofs2From + ((int)kind - KindLimit) * PerKind + state);

    public static bool Is(ushort id) => Index(id) is >= 0 and var i && i < Kinds.Length * PerKind && i % PerKind < States;

    private static int State(ushort id) => Index(id) % PerKind;

    public static RoofKind KindOf(ushort id) => (RoofKind)(Index(id) / PerKind);
    public static bool IsSlope(ushort id) => Is(id) && State(id) < Ridges;
    public static bool IsRidge(ushort id) => Is(id) && State(id) >= Ridges;

    /// <summary>Blechdächer klingen unter den Füßen nach Metall.</summary>
    public static bool IsMetal(ushort id) => Is(id) && KindOf(id) is RoofKind.Copper or RoofKind.Sheet;

    /// <summary>Richtung (0 = Norden, 1 = Osten …), in die eine Schräge ansteigt.</summary>
    public static int Facing(ushort slope) => State(slope) & 3;

    /// <summary>First: 0 läuft längs X, 1 längs Z.</summary>
    public static int Axis(ushort ridge) => State(ridge) - Ridges;

    public static ushort Slope(RoofKind kind, int facing = 0) => Id(kind, Slopes + (facing & 3));
    public static ushort Ridge(RoofKind kind, int axis = 0) => Id(kind, Ridges + axis);

    public static ushort ItemOf(ushort id) => IsRidge(id) ? Ridge(KindOf(id)) : Slope(KindOf(id));

    // ---------------- Form ----------------

    // Jede Dachfläche steigt mit 45° in eine der vier Richtungen. Der Block ist von oben gesehen in acht Achtel geteilt (Kreuz und beide
    // Diagonalen); je Achtel gilt eine Steigung. Damit gehen Schräge, Grat, Kehle, First, Kreuzung und Walm in eine Rechnung: Alle
    // Knicke liegen auf diesen Linien. Eine Form sind acht mal zwei Bits, je Achtel die Richtung.

    /// <summary>In welchem Achtel der Punkt (Pixel) liegt.</summary>
    internal static int Octant(float x, float z) => (x > 8 ? 1 : 0) | (z > 8 ? 2 : 0) | (System.Math.Abs(x - 8) > System.Math.Abs(z - 8) ? 4 : 0);

    /// <summary>In welche Richtung die Dachfläche im Achtel <paramref name="octant"/> ansteigt.</summary>
    internal static int Climb(int form, int octant) => form >> 2 * octant & 3;

    /// <summary>Höhe einer Fläche, die in Richtung <paramref name="dir"/> ansteigt, in Pixeln.</summary>
    internal static float Rise(int dir, float x, float z) => dir switch { 0 => 16 - z, 1 => x, 2 => z, _ => 16 - x };

    /// <summary>Höhe des Dachs (ohne Dicke der Deckung) an einer Stelle des Blocks, in Pixeln.</summary>
    public static float Height(int form, float x, float z) => Rise(Climb(form, Octant(x, z)), x, z);

    /// <summary>Nummern der Formen in den vier untersten Bits von <see cref="Mask"/>. Schräge: glatt, Grat rechts oder links, Kehle rechts oder links, First läuft von unten hinein.</summary>
    private const int HipRight = 1, HipLeft = 2, ValleyRight = 3, ValleyLeft = 4, RidgeInto = 5;

    /// <summary>First: je Ende ein Walm, je Längsseite ein First, der von dort dazukommt.</summary>
    private const int HipFirst = 1, HipLast = 2, ArmFirst = 4, ArmLast = 8;

    /// <summary>Enden und Längsseiten eines Firsts in der Reihenfolge der Bits.</summary>
    private static (int First, int Last) Ends(int axis) => axis == 0 ? (3, 1) : (0, 2);
    private static (int First, int Last) Flanks(int axis) => axis == 0 ? (0, 2) : (3, 1);

    private static readonly int[] FormTable = [.. Enumerable.Range(0, States * 16).Select(i => MakeForm(i / 16, i % 16))];

    private static int MakeForm(int state, int shape)
    {
        int form = 0;
        for (int o = 0; o < 8; o++)
        {
            bool side = (o & 4) != 0;
            float x = 8 + ((o & 1) != 0 ? 1 : -1) * (side ? 5 : 2), z = 8 + ((o & 2) != 0 ? 1 : -1) * (side ? 2 : 5);
            int Low(int a, int b) => Rise(a, x, z) <= Rise(b, x, z) ? a : b;
            int High(int a, int b) => Rise(a, x, z) >= Rise(b, x, z) ? a : b;
            int dir;
            if (state < Ridges)
            {
                int right = state + 1 & 3, left = state + 3 & 3;
                dir = shape switch
                {
                    HipRight => Low(state, right), HipLeft => Low(state, left), ValleyRight => High(state, right), ValleyLeft => High(state, left),
                    RidgeInto => High(state, Low(right, left)), _ => state,
                };
            }
            else
            {
                var ends = Ends(state - Ridges);
                var flanks = Flanks(state - Ridges);
                dir = Low(flanks.First, flanks.Last);
                if ((shape & HipFirst) != 0) dir = Low(dir, ends.First + 2 & 3);
                if ((shape & HipLast) != 0) dir = Low(dir, ends.Last + 2 & 3);
                if ((shape & ArmFirst) != 0 && Rise(flanks.First, x, z) > 8) dir = High(dir, Low(ends.First, ends.Last));
                if ((shape & ArmLast) != 0 && Rise(flanks.Last, x, z) > 8) dir = High(dir, Low(ends.First, ends.Last));
            }
            form |= dir << 2 * o;
        }
        return form;
    }

    /// <summary>Die acht Steigungen zu einer Maske (<see cref="Mask"/>).</summary>
    public static int Form(ushort id, int mask) => FormTable[State(id) * 16 + (mask & 15)];

    /// <summary>Welche Form der Block neben seinen Nachbarn annimmt; zählt nur, was dort steht, nicht wie es selbst geformt ist.</summary>
    private static int ShapeBits(ushort id, Func<int, int, int, ushort> near)
    {
        ushort At(int dir, int dy = 0)
        {
            var (x, z) = Facings.Dir(dir & 3);
            return near(x, dy, z);
        }
        if (IsSlope(id))
        {
            int f = Facing(id);
            ushort up = At(f), down = At(f + 2);
            // Grat: Dahinter steigt das Dach zur Seite an. Läuft die Reihe auf der anderen Seite gerade weiter, ist hier keine Ecke
            if (IsSlope(up) && (Facing(up) - f & 1) != 0 && !(IsSlope(At(Facing(up) + 2)) && Facing(At(Facing(up) + 2)) == f))
                return Facing(up) == (f + 1 & 3) ? HipRight : HipLeft;
            // Innere Ringe eines Walmdachs mit gerader Breite: Dahinter steht schon die Gegenseite, aber eine Reihe tiefer steigen beide Dächer auf diese Ecke zu
            if (IsSlope(At(f + 2, -1)) && Facing(At(f + 2, -1)) == f)
                for (int g = f + 1; g <= f + 3; g += 2)
                    if (!Is(At(g + 2)) && IsSlope(At(g + 2, -1)) && Facing(At(g + 2, -1)) == (g & 3)) return g == f + 1 ? HipRight : HipLeft;
            // Kehle: Davor steigt ein Dach zur Seite an und läuft hier hinein, auch mitten in eine lange Reihe (Gaube, Anbau)
            if (IsSlope(down) && (Facing(down) - f & 1) != 0) return Facing(down) == (f + 1 & 3) ? ValleyRight : ValleyLeft;
            return IsRidge(down) && Axis(down) != (f & 1) ? RidgeInto : 0;
        }
        int bits = 0, axis = Axis(id);
        // Walm: Am Ende steigt eine Reihe tiefer ein Dach auf den First zu, und nichts führt ihn weiter
        bool Hipped(int side) => !IsRidge(At(side)) && !(IsSlope(At(side)) && Facing(At(side)) == side) && IsSlope(At(side, -1)) && Facing(At(side, -1)) == (side + 2 & 3);
        bool Joins(int side) => IsRidge(At(side)) && Axis(At(side)) != axis;
        if (Hipped(Ends(axis).First)) bits |= HipFirst;
        if (Hipped(Ends(axis).Last)) bits |= HipLast;
        if (Joins(Flanks(axis).First)) bits |= ArmFirst;
        if (Joins(Flanks(axis).Last)) bits |= ArmLast;
        return bits;
    }

    // ---------------- Ränder ----------------

    /// <summary>
    /// Verlauf der Höhe an einer Seite (0 = Norden, 1 = Osten …): am Anfang, in der Mitte und am Ende, je zwei Bits in halben Blöcken.
    /// Gleiche Zahlen an der gemeinsamen Seite heißt: Die beiden Dächer schließen aneinander an.
    /// </summary>
    public static int Edge(int form, int side)
    {
        float At(float t, float inside)
        {
            var (x, z) = side switch { 0 => (t, 0f), 1 => (16f, t), 2 => (t, 16f), _ => (0f, t) };
            var (ix, iz) = side switch { 0 => (inside, 1f), 1 => (15f, inside), 2 => (inside, 15f), _ => (1f, inside) };
            return Rise(Climb(form, Octant(ix, iz)), x, z);
        }
        return (int)(At(0, 4) / 8) | (int)(At(8, 4) / 8) << 2 | (int)(At(16, 12) / 8) << 4;
    }

    /// <summary>Seite ohne Höhe (Traufe) und in voller Höhe (Oberkante einer Schräge).</summary>
    public const int EdgeLow = 0, EdgeHigh = 2 | 2 << 2 | 2 << 4;

    /// <summary>Läuft der Rand schräg oder als Giebelspitze?</summary>
    public static bool IsVerge(int edge) => edge is not (EdgeLow or EdgeHigh);

    /// <summary>
    /// Wie es an einer Seite weitergeht: <see cref="Open"/> = im Freien, das Dach steht über und schließt sich mit einem Giebel;
    /// <see cref="Flush"/> = ebenso, aber bündig, weil etwas im Weg steht; <see cref="Seam"/> = ein anderes Dach (auch Glas) geht weiter;
    /// <see cref="Joined"/> = dieselbe Deckung geht weiter; <see cref="Crest"/> = zwei Schrägen stoßen oben zusammen; <see cref="Wall"/> = eine Wand.
    /// </summary>
    public const int Open = 0, Flush = 1, Seam = 2, Joined = 3, Crest = 4, Wall = 5;

    private const int SideShift = 4, SideBits = 3, MitreShift = SideShift + 4 * SideBits;

    /// <summary>Schnee auf dem Dach (Lage Schnee im Feld darüber).</summary>
    public const int Snowy = 1 << MitreShift + 8;

    /// <summary>Zustand der Seite <paramref name="side"/> aus der Maske.</summary>
    public static int SideOf(int mask, int side) => mask >> SideShift + SideBits * (side & 3) & 7;

    /// <summary>
    /// Traufe an der Seite <paramref name="side"/>: Stößt ihr Überstand an der Ecke zur nächsten (<paramref name="after"/>) oder vorigen
    /// Seite in einer Kehle auf den Überstand des Nachbarn?
    /// </summary>
    public static bool Mitred(int mask, int side, bool after) => (mask >> MitreShift + 2 * (side & 3) + (after ? 0 : 1) & 1) != 0;

    private static bool IsRoofing(ushort id) => Is(id) || Glazing.IsSlope(id);

    /// <summary>Form eines Dachs oder einer Glasschräge an einer Nachbarstelle.</summary>
    private static int FormAt(int dx, int dy, int dz, Func<int, int, int, ushort> near)
    {
        ushort id = near(dx, dy, dz);
        return Is(id) ? Form(id, ShapeBits(id, (x, y, z) => near(dx + x, dy + y, dz + z))) : FormTable[Glazing.Facing(id) * 16];
    }

    private static int SideAt(ushort id, int form, int side, Func<int, int, int, ushort> near)
    {
        var (dx, dz) = Facings.Dir(side);
        ushort beside = near(dx, 0, dz);
        int edge = Edge(form, side), facing = side + 2 & 3;
        int Same(ushort other) => Is(other) && KindOf(other) == KindOf(id) ? Joined : Seam;
        if (!IsVerge(edge))
        {
            // Oben oder unten geht das Dach eine Reihe höher oder tiefer weiter
            int step = edge == EdgeLow ? -1 : 1;
            ushort next = near(dx, step, dz);
            if (IsRoofing(next) && Edge(FormAt(dx, step, dz, near), facing) == EdgeHigh - edge) return Same(next);
            if (edge == EdgeHigh && IsRoofing(beside) && Edge(FormAt(dx, 0, dz, near), facing) == EdgeHigh) return Crest;
            // Unter einem höheren Dach (Gaube, Anbau) oder am Fuß einer Wand, die auf der Oberkante weitergeht: innen offen
            if (BlockRegistry.IsOpaque(beside) || Shapes.IsChimney(beside) || edge == EdgeHigh && (IsRoofing(near(0, 1, 0)) || BlockRegistry.IsOpaque(next) || Shapes.IsChimney(next))) return Wall;
            return BlockRegistry.IsSolid(beside) || edge == EdgeLow && BlockRegistry.IsSolid(next) ? Flush : Open;
        }
        if (IsRoofing(beside))
        {
            int other = Edge(FormAt(dx, 0, dz, near), facing);
            if (other == edge) return Same(beside);
            for (int i = 0; i < 6; i += 2)
                if ((other >> i & 3) < (edge >> i & 3)) return Flush;
            return Seam; // liegt unter dem Nachbarn (Gaube, Anbau): innen offen
        }
        return BlockRegistry.IsOpaque(beside) || Shapes.IsChimney(beside) ? Wall : BlockRegistry.IsSolid(beside) ? Flush : Open; // auch die Seite eines Schornsteins ist ganz zu
    }

    /// <summary>
    /// Wie das Dach an seine Nachbarn anschließt, für Bild, Körper, Blick und Licht. Bits 0–3 die Form (<see cref="Form"/>), dann je Seite
    /// drei Bits (<see cref="SideOf"/>), dann je Seite zwei für die Ecken der Traufe (<see cref="Mitred"/>), dann <see cref="Snowy"/>.
    /// </summary>
    public static int Mask(ushort id, Func<int, int, int, ushort> near)
    {
        int mask = ShapeBits(id, near), form = Form(id, mask);
        for (int s = 0; s < 4; s++) mask |= SideAt(id, form, s, near) << SideShift + SideBits * s;
        for (int s = 0; s < 4; s++)
        {
            if (Edge(form, s) != EdgeLow || SideOf(mask, s) != Open) continue;
            for (int e = 0; e < 2; e++)
            {
                int t = s + (e == 0 ? 1 : 3) & 3;
                var (dx, dz) = Facings.Dir(t);
                if (!IsVerge(Edge(form, t)) || SideOf(mask, t) is not (Seam or Joined) || !IsRoofing(near(dx, 0, dz))) continue;
                if (Edge(FormAt(dx, 0, dz, near), s) != EdgeLow) mask |= 1 << MitreShift + 2 * s + e;
            }
        }
        return SnowLayers.Is(near(0, 1, 0)) ? mask | Snowy : mask;
    }

    private static int MaskAt(IBlockAccess world, BlockPos p, ushort id) => Mask(id, (dx, dy, dz) => world.GetBlock(p.X + dx, p.Y + dy, p.Z + dz));

    /// <summary>Schließt an dieser Seite ein Giebel (oder die Rückwand einer einzelnen Schräge) das Dach ab?</summary>
    public static bool HasGable(int form, int mask, int side) => Edge(form, side) != EdgeLow && SideOf(mask, side) is Open or Flush;

    // ---------------- Licht ----------------

    /// <summary>
    /// Wo Licht durch den Block geht: vier Bits je Seite wie bei <c>Shapes.Gaps</c> (oben, unten, +X, −X, +Z, −Z; je Seite vier Viertel).
    /// Oben ist es zu, unten offen, an den Seiten offen, was unter der Schräge frei ist; Giebel sind zu.
    /// </summary>
    public static int Gaps(ushort id, int mask)
    {
        int form = Form(id, mask), gaps = 15 << 4;
        for (int face = 2; face < 6; face++)
        {
            int side = face switch { 2 => 1, 3 => 3, 4 => 2, _ => 0 }, edge = Edge(form, side);
            if (edge == EdgeLow || HasGable(form, mask, side)) continue;
            for (int half = 0; half < 2; half++)
            {
                int height = (edge >> 2 * half & 3) + (edge >> 2 * half + 2 & 3); // Summe zweier Punkte: Höhe in der Mitte dieser Hälfte, in Viertelblöcken
                for (int upper = 0; upper < 2; upper++)
                    // Reihenfolge der Viertel: ±X unten/oben zuerst, ±Z links/rechts zuerst
                    if (height > 2 * upper) gaps |= 1 << 4 * face + (face < 4 ? upper + 2 * half : half + 2 * upper);
            }
        }
        return gaps;
    }

    // ---------------- Körper ----------------

    /// <summary>Kästen für Körper und Blick (<see cref="Bodies.Boxes"/>): Stufen von einem Viertelblock die Schräge hinauf, darunter ist frei; dazu die Giebel.</summary>
    public static IReadOnlyList<GateBox> Boxes(IBlockAccess world, BlockPos p, ushort id) => BoxesOf(id, MaskAt(world, p, id));

    public static IReadOnlyList<GateBox> BoxesOf(ushort id, int mask)
    {
        int form = Form(id, mask), closed = 0;
        for (int s = 0; s < 4; s++)
            if (HasGable(form, mask, s)) closed |= 1 << s;
        return BoxCache.GetOrAdd((form, closed), static k => MakeBoxes(k.Form, k.Closed));
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<(int Form, int Closed), IReadOnlyList<GateBox>> BoxCache = new();

    private const int StepPx = 4, GablePx = 2;

    private static List<GateBox> MakeBoxes(int form, int closed)
    {
        // Vier mal vier Säulen, jede auf der Stufe ihrer Mitte; gleiche Stufen nebeneinander werden ein Kasten
        int Level(int i, int k) => (int)Height(form, i * StepPx + 2, k * StepPx + 2) / StepPx;
        var boxes = new List<GateBox>();
        var done = new bool[4, 4];
        for (int k = 0; k < 4; k++)
        for (int i = 0; i < 4; i++)
        {
            if (done[i, k]) continue;
            int level = Level(i, k), i1 = i + 1, k1 = k + 1;
            while (i1 < 4 && !done[i1, k] && Level(i1, k) == level) i1++;
            while (k1 < 4 && Enumerable.Range(i, i1 - i).All(c => !done[c, k1] && Level(c, k1) == level)) k1++;
            for (int c = i; c < i1; c++)
            for (int r = k; r < k1; r++)
                done[c, r] = true;
            boxes.Add(new((byte)(i * StepPx), (byte)(level * StepPx), (byte)(k * StepPx), (byte)(i1 * StepPx), (byte)(level * StepPx + StepPx), (byte)(k1 * StepPx)));
        }
        for (int s = 0; s < 4; s++)
        {
            if ((closed >> s & 1) == 0) continue;
            for (int from = 0, to; from < 4; from = to)
            {
                int At(int q) => s switch { 0 => Level(q, 0), 1 => Level(3, q), 2 => Level(q, 3), _ => Level(0, q) };
                for (to = from + 1; to < 4 && At(to) == At(from);) to++;
                byte top = (byte)(At(from) * StepPx), a = (byte)(from * StepPx), b = (byte)(to * StepPx);
                if (top == 0) continue;
                boxes.Add(s switch
                {
                    0 => new(a, 0, 0, b, top, GablePx), 1 => new(16 - GablePx, 0, a, 16, top, b),
                    2 => new(a, 0, 16 - GablePx, b, top, 16), _ => new(0, 0, a, GablePx, top, b),
                });
            }
        }
        return boxes;
    }

    // ---------------- Setzen ----------------

    /// <summary>
    /// Welche Richtung ein First bekommt: Er folgt einem First daneben, sonst dem Dach darunter; ist nichts davon da, läuft er quer zum Blick.
    /// </summary>
    public static int AxisFor(IBlockAccess world, BlockPos p, int look)
    {
        int Votes(int axis)
        {
            int votes = 0;
            var (a, b) = Ends(axis);
            var (c, d) = Flanks(axis);
            foreach (int side in (int[])[a, b])
            {
                var (x, z) = Facings.Dir(side);
                ushort beside = world.GetBlock(p.X + x, p.Y, p.Z + z);
                if (IsRidge(beside) && Axis(beside) == axis || IsSlope(beside) && Facing(beside) == side) votes += 4;
            }
            foreach (int side in (int[])[c, d])
            {
                var (x, z) = Facings.Dir(side);
                ushort below = world.GetBlock(p.X + x, p.Y - 1, p.Z + z);
                if (IsRoofing(below) && (Is(below) ? IsSlope(below) ? Facing(below) : -1 : Glazing.Facing(below)) == (side + 2 & 3)) votes++;
            }
            return votes;
        }
        int along = Votes(0), across = Votes(1);
        return along == across ? look & 1 : along > across ? 0 : 1;
    }

    /// <summary>Alle Blöcke des ersten Bereichs, mit Lücken.</summary>
    internal static IEnumerable<BlockDef> Defs(BlockDef gap) => Defs(BlockIds.RoofsFrom, KindLimit, gap);

    /// <summary>Ebenso der zweite Bereich.</summary>
    internal static IEnumerable<BlockDef> MoreDefs(BlockDef gap) => Defs(BlockIds.Roofs2From, MoreLimit, gap);

    private static IEnumerable<BlockDef> Defs(ushort from, int kinds, BlockDef gap)
    {
        for (int i = 0; i < kinds * PerKind; i++)
        {
            ushort id = (ushort)(from + i);
            if (!Is(id)) { yield return gap; continue; }
            var (name, key, material, hardness) = Kinds[(int)KindOf(id)];
            int tile = TileOf(KindOf(id));
            // "Ziegeldach (grau)" heißt als First "First (Ziegeldach, grau)"
            string inner = name.Replace(" (", ", ").TrimEnd(')');
            string ridge = IsWooden(KindOf(id)) && KindOf(id) != RoofKind.WoodAged ? $"First (Bretterdach, {inner[(inner.LastIndexOf(' ') + 1)..]})" : $"First ({inner})";
            yield return new BlockDef(id, $"roof_{key}_{(IsRidge(id) ? "ridge" : "slope")}_{State(id)}", IsRidge(id) ? ridge : name, RenderKind.Pipe, true, hardness,
                ItemOf(id), tile, tile, tile) { Material = material, LightOpacity = 15 };
        }
    }
}

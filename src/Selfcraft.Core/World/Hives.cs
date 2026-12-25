using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    /// <summary>
    /// Klotzbeute: 16 Kennungen = Richtung + 4 × bewohnt + 8 × offen. Die Vorderseite mit der Klappe zeigt zu dem, der sie hinstellt.
    /// </summary>
    public const ushort LogHive = HivesFrom, LogHiveEnd = LogHive + 16;

    /// <summary>
    /// Magazinbeute: Richtung + 4 × bewohnt + 8 × offen + 16 × (Magazine − 1); bei zwei und drei Magazinen steht darüber <see cref="MagazineHiveTop"/>
    /// (Richtung + 4 × (Magazine − 2) + 8 × offen). Volk, Rähmchen und Holz gehören zum unteren Block.
    /// </summary>
    public const ushort MagazineHive = HivesFrom + 16, MagazineHiveTop = MagazineHive + 48, MagazineHiveEnd = MagazineHiveTop + 16;

    /// <summary>Honigschleuder (vier Richtungen).</summary>
    public const ushort Extractor = HivesFrom + 80, ExtractorEnd = Extractor + 4;
}

/// <summary>Wie ein Rähmchen oder eine Wabe aussieht. Die Zahl geht übers Netz (<see cref="Hives.PackLooks"/>).</summary>
public enum FrameLook : byte
{
    None,       // dort hängt keins
    Empty,      // nur das Holz
    Foundation, // mit Wachsplatte
    Building,   // die Bienen bauen daran
    Drawn,      // ausgebaut, noch ohne nennenswerten Honig
    Half,       // teils gefüllt
    Full,       // voll und verdeckelt
}

/// <summary>Was an einem Stock gerade fehlt oder ansteht; im Infofeld ein Wort. Die Zahl geht übers Netz.</summary>
public enum HiveNote : byte
{
    None,
    TooCold,
    FewFlowers,
    NoRoom,   // alles voll, oder es hängt kein Rähmchen darin
    Open,     // bei offenem Stock wird nicht gesammelt
    NoBees,   // leer, und in der Nähe lebt kein Volk
    Scouted,  // leer, aber Bienen haben ihn entdeckt
    Calm,     // eingeräuchert: gerade sticht keine
    Swarming, // alles voll und das Volk stark: Ein Teil will ausziehen (Swarms)
    LowStores, // der Honig reicht nicht bis zum Frühling (Wintering)
    NoPower,   // Automatikbeute ohne Strom: Der Honig läuft nicht ab
    TankFull,  // Automatikbeute: Der Honig kann nirgends hin
}

/// <summary>Was alle von einem Stock sehen, dazu kommen die Bilder der Rähmchen (<see cref="Hives.Display"/>).</summary>
/// <param name="Strength">Stufe des Volks, 0: unbewohnt (<see cref="Colony.StrengthOf"/>).</param>
/// <param name="Woods">Holzart je Magazin, vier Bit (<see cref="Hives.WoodAt"/>).</param>
/// <param name="Sort">Welchen Honig das Volk hier sammelt (<see cref="Honey"/>).</param>
/// <param name="Resting">Zu kalt zum Fliegen: Vor dem Flugloch ist keine zu sehen, auch wenn das Infofeld etwas anderes meldet.</param>
public readonly record struct HiveView(int Strength, HiveNote Note, int Woods, int Sort = 0, bool Resting = false)
{
    public int Pack() => Strength & 7 | (int)Note << 3 | (Woods & 0xFFF) << 7 | (Sort & 7) << 19 | (Resting ? 1 << 22 : 0);

    public static HiveView Unpack(int v) => new(v & 7, (HiveNote)(v >> 3 & 15), v >> 7 & 0xFFF, v >> 19 & 7, (v >> 22 & 1) != 0);
}

/// <summary>
/// Gruppe „Bienenstöcke“ (Wunsch des Nutzers): Klotzbeute und Magazinbeute, aus denen man Waben nimmt, ohne den Stock zu zerstören, und die
/// Honigschleuder. Hier stehen Kennungen, Maße, Holzarten, Anzeige und Zielen; was das Volk tut, steht in <see cref="Colony"/>, die Rähmchen in
/// <see cref="Frames"/>, die Schleuder in <see cref="Extracting"/>.
/// </summary>
public static class Hives
{
    public static readonly ModernKind[] Kinds =
    [
        new(BlockIds.LogHive, "log_hive", "Klotzbeute")
        {
            Faced = true, Extra = BlockIds.LogHiveEnd - BlockIds.LogHive, Container = ContainerKind.LogHive, Material = BlockMaterial.Wood, Hardness = 1.6f,
            Tile = TileBoard, Box = _ => (1, 0, 1, 15, LogHeight, 15), Tune = NoDrop,
        },
        new(BlockIds.MagazineHive, "magazine_hive", "Magazinbeute")
        {
            Faced = true, Extra = BlockIds.MagazineHiveEnd - BlockIds.MagazineHive, Container = ContainerKind.MagazineHive, Material = BlockMaterial.Wood, Hardness = 1.6f,
            Tile = TileBoard, Box = n => (1, 0, 1, 15, (byte)TopOf((ushort)(BlockIds.MagazineHive + n)), 15), Tune = NoDrop,
        },
        new(BlockIds.Extractor, "honey_extractor", "Honigschleuder")
        {
            Faced = true, Container = ContainerKind.Extractor, Material = BlockMaterial.Stone, Hardness = 2, Tile = TileKettle, Box = _ => (1, 0, 1, 15, 16, 15),
        },
    ];

    /// <summary>Stöcke fallen mit ihrer Holzart und dem, was darin hängt (GameServer.Hives.cs), nicht nach der Liste der Blöcke.</summary>
    private static BlockDef NoDrop(BlockDef def, int state) => def with { Drop = BlockIds.Air };

    /// <summary>
    /// Kacheln der Gruppe: rohes Brett (Boden, Füße, Rähmchen), dunkles Loch, Wachsplatte, ausgebaute Wabe, Wabe mit Honig, verdeckelte Wabe, ihre
    /// Kante von oben, Blech des Deckels, Kupfer (Angeln, Hahn), Kessel außen und innen verzinnt, Draht des Korbs, Honig, Gusseisen, Griffholz, Bienen.
    /// </summary>
    public const int TileBoard = 0, TileHole = 1, TileFoundation = 2, TileDrawn = 3, TileHoney = 4, TileCapped = 5, TileFrameEnd = 6, TileTin = 7, TileBrass = 8, TileKettle = 9,
        TileKettleIn = 10, TileWire = 11, TileHoneyTop = 12, TileIron = 13, TileGrip = 14, TileBee = 15;

    internal static int Tile(int k) => Modern.Tile(ModernGroup.Hives, k);

    // ---------------- Kennungen ----------------

    public static bool IsLog(ushort id) => id is >= BlockIds.LogHive and < BlockIds.LogHiveEnd;

    /// <summary>Magazinbeute, untere und obere Hälfte.</summary>
    public static bool IsMagazine(ushort id) => id is >= BlockIds.MagazineHive and < BlockIds.MagazineHiveEnd;

    public static bool IsTop(ushort id) => id is >= BlockIds.MagazineHiveTop and < BlockIds.MagazineHiveEnd;

    /// <summary>Klotzbeute oder Magazinbeute (auch ihre obere Hälfte).</summary>
    public static bool Is(ushort id) => id is >= BlockIds.LogHive and < BlockIds.MagazineHiveEnd;

    public static bool IsExtractor(ushort id) => id is >= BlockIds.Extractor and < BlockIds.ExtractorEnd;

    /// <summary>Der Block, zu dem Volk und Inhalt gehören.</summary>
    public static BlockPos Foot(BlockPos pos, ushort id) => IsTop(id) ? pos.Offset(0, -1, 0) : pos;

    public static bool IsOpen(ushort id) => Is(id) && (Modern.StateOf(id) >> 3 & 1) != 0;

    /// <summary>Lebt darin ein Volk? Nur der untere Block weiß es. Gilt auch für die Automatikbeute (<see cref="AutoHives"/>).</summary>
    public static bool IsInhabited(ushort id) => Is(id) && !IsTop(id) && (Modern.StateOf(id) >> 2 & 1) != 0 || AutoHives.IsInhabited(id);

    /// <summary>So viele Magazine stehen aufeinander; die Klotzbeute zählt als eines.</summary>
    public static int Magazines(ushort id) => IsTop(id) ? (id - BlockIds.MagazineHiveTop >> 2 & 1) + 2 : IsMagazine(id) ? (Modern.StateOf(id) >> 4) + 1 : 1;

    public static ushort LogHive(int facing, bool inhabited = false, bool open = false) =>
        (ushort)(BlockIds.LogHive + (facing & 3) + (inhabited ? 4 : 0) + (open ? 8 : 0));

    public static ushort MagazineHive(int facing, int magazines = 1, bool inhabited = false, bool open = false) =>
        (ushort)(BlockIds.MagazineHive + (facing & 3) + (inhabited ? 4 : 0) + (open ? 8 : 0) + System.Math.Clamp(magazines - 1, 0, MaxMagazines - 1) * 16);

    /// <summary>Was über der Magazinbeute steht: ab zwei Magazinen ihre obere Hälfte, sonst nichts.</summary>
    public static ushort TopFor(ushort lower) => Magazines(lower) is >= 2 and var n
        ? (ushort)(BlockIds.MagazineHiveTop + Modern.FacingOf(lower) + (n - 2) * 4 + (IsOpen(lower) ? 8 : 0)) : BlockIds.Air;

    /// <summary>Derselbe Stock, bewohnt oder nicht, offen oder zu, mit so vielen Magazinen.</summary>
    public static ushort With(ushort lower, bool? inhabited = null, bool? open = null, int? magazines = null) =>
        AutoHives.Is(lower) ? AutoHives.Make(Modern.FacingOf(lower), Modern.IsOn(lower), inhabited ?? AutoHives.IsInhabited(lower)) : IsLog(lower)
        ? LogHive(Modern.FacingOf(lower), inhabited ?? IsInhabited(lower), open ?? IsOpen(lower))
        : MagazineHive(Modern.FacingOf(lower), magazines ?? Magazines(lower), inhabited ?? IsInhabited(lower), open ?? IsOpen(lower));

    // ---------------- Maße (Pixel) ----------------

    /// <summary>So viele Waben hängen in der Klotzbeute, so viele Rähmchen in einem Magazin, so viele Magazine passen aufeinander.</summary>
    public const int LogCombs = 4, FramesPerMagazine = 8, MaxMagazines = 3, MagazineSlots = FramesPerMagazine * MaxMagazines;

    public const byte LogHeight = 15;

    /// <summary>Unterkante des ersten Magazins, Höhe eines Magazins, Dicke des Deckels.</summary>
    public const int FloorHeight = 3, MagazineHeight = 8, LidHeight = 2;

    /// <summary>Erstes Rähmchen links und Abstand von Rähmchen zu Rähmchen (von vorn gesehen).</summary>
    public const float FramesFrom = 2.4f, FramePitch = 1.4f;

    /// <summary>Erste Wabe der Klotzbeute und ihr Abstand; so tief hängen die Waben hinter der Klappe.</summary>
    public const float CombsFrom = 3.6f, CombPitch = 2.2f, CombFront = 11.4f;

    /// <summary>Oberkante dieses Blocks: offen fehlt der Deckel.</summary>
    public static int TopOf(ushort id)
    {
        if (!IsMagazine(id)) return LogHeight;
        int top = FloorHeight + MagazineHeight * Magazines(id) + (IsOpen(id) ? 0 : LidHeight);
        return IsTop(id) ? top - 16 : System.Math.Min(16, top);
    }

    /// <summary>Stöcke und Schleuder halten nur so weit auf, wie man sie sieht; so trifft der Blick das Rähmchen, auf das er zeigt.</summary>
    public static bool HasBody(ushort id) => Is(id) || IsExtractor(id);

    /// <summary>Körper je Oberkante, einmal angelegt.</summary>
    private static readonly GateBox[][] Bodies = [.. Enumerable.Range(0, 17).Select(top => new GateBox[] { new(1, 0, 1, 15, (byte)top, 15) })];

    public static IReadOnlyList<GateBox> Boxes(ushort id) => Bodies[IsExtractor(id) ? 16 : TopOf(id)];

    // ---------------- Zielen ----------------

    /// <summary>
    /// Wohin der Blick am Stock geht: X = welches Rähmchen oder welche Wabe von links, Y = 1, wenn er in den offenen Stock geht, sonst 0. An der Schleuder
    /// ist Y = 1 unten am Eimer. <paramref name="distance"/> ist der Weg bis zum getroffenen Block.
    /// </summary>
    public static PlaceSpot Aim(BlockPos p, ushort id, Vec3d eye, Vec3d look, double distance)
    {
        var dir = look.Normalized();
        var at = eye + dir * distance;
        int facing = Modern.FacingOf(id);
        var (x, z) = In(facing, (at.X - p.X) * 16, (at.Z - p.Z) * 16);
        double y = (at.Y - p.Y) * 16;
        if (IsExtractor(id)) return new(8, (byte)(y < Extracting.TapHeight && z > 7 ? 1 : 0), 8);
        if (!IsOpen(id)) return new(0, 0, 0);
        if (IsMagazine(id)) return new(Column(x, FramesFrom, FramePitch, FramesPerMagazine), (byte)(y >= TopOf(id) - 0.1 && (IsTop(id) || Magazines(id) == 1) ? 1 : 0), 0);
        if (z < 14.5) return new(0, 0, 0); // nicht vorn
        var (dx, dz) = In(facing, 8 + dir.X, 8 + dir.Z);
        double deep = 8 - dz > 1e-4 ? (z - CombFront) / (8 - dz) : 0; // so weit noch bis zu den Waben
        return new(Column(x + (dx - 8) * System.Math.Min(deep, 12), CombsFrom, CombPitch, LogCombs), 1, 0);
    }

    private static byte Column(double x, float from, float pitch, int count) => (byte)System.Math.Clamp((int)System.Math.Floor((x - from) / pitch), 0, count - 1);

    /// <summary>Ein Punkt im Block zurück in den Bauplan, dessen Vorderseite nach Süden zeigt (Umkehrung von Anvils.TurnRect).</summary>
    private static (double X, double Z) In(int facing, double x, double z)
    {
        for (int i = 0; i < (facing & 3); i++) (x, z) = (z, 16 - x);
        return (x, z);
    }

    // ---------------- Rähmchen im Stock ----------------

    /// <summary>Das oberste Rähmchen in dieser Spalte, −1: keins. Darunter kommt man erst, wenn es heraus ist.</summary>
    public static int Topmost(ItemStack[] slots, int magazines, int column)
    {
        for (int m = magazines - 1; m >= 0; m--)
            if (!slots[m * FramesPerMagazine + column].IsEmpty) return m * FramesPerMagazine + column;
        return -1;
    }

    /// <summary>Wie <see cref="Topmost"/>; ist die Spalte leer, gilt die daneben, denn die Rähmchen hängen dicht.</summary>
    public static int TopmostNear(ItemStack[] slots, int magazines, int column)
    {
        foreach (int c in (int[])[column, column - 1, column + 1])
            if (c is >= 0 and < FramesPerMagazine && Topmost(slots, magazines, c) is >= 0 and var slot) return slot;
        return -1;
    }

    /// <summary>
    /// Wohin ein Rähmchen kommt, das man über dieser Spalte hineinlässt: auf den tiefsten freien Platz, den man von oben erreicht. Ist die Spalte voll,
    /// in die nächste mit Platz; −1: alles voll.
    /// </summary>
    public static int FreeFrom(ItemStack[] slots, int magazines, int column)
    {
        for (int off = 0; off < FramesPerMagazine; off++)
            foreach (int c in (int[])[column - off, column + off])
            {
                if (c < 0 || c >= FramesPerMagazine) continue;
                int m = magazines;
                while (m > 0 && slots[(m - 1) * FramesPerMagazine + c].IsEmpty) m--;
                if (m < magazines) return m * FramesPerMagazine + c;
            }
        return -1;
    }

    // ---------------- Holzarten ----------------

    private static readonly ushort[] Planks = [.. Trees.AllPlanks];

    /// <summary>So viele Holzarten gibt es, Eiche zuerst. Ihre Nummer steht in <see cref="ItemStack.Extra"/> von Beuten und Magazinen.</summary>
    public static int WoodCount => Planks.Length;

    /// <summary>Holzart eines Stamms oder Bretts, −1 für alles andere.</summary>
    public static int WoodOf(ushort item) => System.Array.IndexOf(Planks, Trees.IsAnyLog(item) ? Trees.PlanksOf(item) : Boards.Is(item) ? Boards.BlockOf(item) : item);

    public static ushort PlanksOf(int wood) => Planks[System.Math.Clamp(wood, 0, Planks.Length - 1)];

    public static TreeDef TreeOf(int wood) => Trees.All.First(t => t.Planks == PlanksOf(wood));

    /// <summary>Holz des Magazins <paramref name="magazine"/> aus der gepackten Zahl; das unterste gibt auch Boden und Deckel vor.</summary>
    public static int WoodAt(int woods, int magazine) => woods >> magazine * 4 & 15;

    public static int WithWood(int woods, int magazine, int wood) => woods & ~(15 << magazine * 4) | (wood & 15) << magazine * 4;

    // ---------------- Anzeige ----------------

    private const int LookBits = 3;

    /// <summary>Die Bilder von bis zu acht Rähmchen in einer Zahl.</summary>
    public static int PackLooks(ItemStack[] slots, int first, int count)
    {
        int bits = 0;
        for (int i = 0; i < count; i++) bits |= (int)Frames.LookOf(slots[first + i]) << i * LookBits;
        return bits;
    }

    /// <summary>Was der Server von einem Stock meldet: vorn der Stock selbst mit seinem Stand, dahinter je Magazin die Bilder der Rähmchen.</summary>
    public static ItemStack[] Display(ushort block, HiveView view, ItemStack[] slots)
    {
        int magazines = Magazines(block), each = IsLog(block) ? LogCombs : FramesPerMagazine;
        var shown = new ItemStack[1 + magazines];
        shown[0] = new(Modern.ItemOf(block), 1, 0, view.Pack());
        for (int m = 0; m < magazines; m++) shown[1 + m] = new(ItemIds.HiveFrame, 1, 0, PackLooks(slots, m * FramesPerMagazine, each));
        return shown;
    }

    /// <summary>Der Stand aus dem, was der Server zeigt; ohne Meldung ein leerer Stock aus Eiche.</summary>
    public static HiveView View(IReadOnlyList<ItemStack>? shown) => shown is { Count: > 0 } && (Is(shown[0].Id) || AutoHives.Is(shown[0].Id)) ? HiveView.Unpack(shown[0].Extra) : default;

    /// <summary>Wie das Rähmchen aussieht, das im Magazin <paramref name="magazine"/> an Stelle <paramref name="column"/> hängt.</summary>
    public static FrameLook LookAt(IReadOnlyList<ItemStack>? shown, int magazine, int column) =>
        shown is not null && shown.Count > 1 + magazine ? (FrameLook)(shown[1 + magazine].Extra >> column * LookBits & 7) : FrameLook.None;

    /// <summary>„Volk: stark · 6 von 8 Rähmchen voll“, dahinter ein Wort, wenn etwas fehlt.</summary>
    public static string Line(ushort block, IReadOnlyList<ItemStack>? shown)
    {
        var view = View(shown);
        bool log = IsLog(block), auto = AutoHives.Is(block);
        int all = 0, full = 0;
        for (int m = 0; m < Magazines(block); m++)
            for (int i = 0; i < (log ? LogCombs : FramesPerMagazine); i++)
            {
                var look = LookAt(shown, m, i);
                if (log || look != FrameLook.None) all++;
                if (look == FrameLook.Full) full++;
            }
        string bees = view.Strength == 0 ? "Kein Volk" : $"Volk: {Colony.StrengthName(view.Strength)}";
        string combs = log || auto ? $"{full} von {all} Waben voll" : all == 0 ? "keine Rähmchen" : $"{full} von {all} Rähmchen voll";
        string note = NoteName(view.Note);
        if (view is { Strength: > 0, Sort: > 0 }) combs += " · " + Honey.Name(view.Sort);
        if (auto) combs += " · " + AutoHives.TankLine(AutoHives.TankOf(shown));
        return $"{bees} · {combs}{(note.Length > 0 ? " · " + note : "")}";
    }

    public static string NoteName(HiveNote note) => note switch
    {
        HiveNote.TooCold => "zu kalt",
        HiveNote.FewFlowers => "zu wenige Blumen",
        HiveNote.NoRoom => "kein Platz",
        HiveNote.Open => "offen",
        HiveNote.NoBees => "kein Volk in der Nähe",
        HiveNote.Scouted => "Bienen haben ihn entdeckt",
        HiveNote.Calm => "ruhig",
        HiveNote.Swarming => "will schwärmen",
        HiveNote.LowStores => "Vorrat knapp",
        HiveNote.NoPower => "kein Strom",
        HiveNote.TankFull => "Tank voll",
        _ => "",
    };

    /// <summary>Was beim Anschauen unter dem Namen steht; null für alles andere.</summary>
    public static string? ContentText(ushort block, IReadOnlyList<ItemStack>? shown) =>
        Is(block) || AutoHives.Is(block) ? Line(block, shown) : IsExtractor(block) ? Extracting.Line(Extracting.View(shown)) : null;
}

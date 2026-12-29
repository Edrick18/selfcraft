using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Nummern, Holzarten und was die Blöcke beim Nachschauen verraten: welches Holz, welches Teil, welche Richtung.</summary>
public sealed partial class TimberworkPack
{
    public const ushort First = BlockIds.ContentFrom + (int)ContentId.Timberwork * ContentPacks.BlocksPerPack;

    // ---------------- Hölzer ----------------

    /// <summary>Holzart: Kennwort, Name im Zusammensetzwort („Stützbalken aus …“), Stamm, Rinde, Stirnholz, Bretter.</summary>
    public readonly record struct Wood(string Key, string Name, ushort Log, int Bark, int Cut, int Planks);

    /// <summary>In der Reihenfolge von <see cref="Trees.AllPlanks"/>.</summary>
    public static readonly Wood[] Woods =
    [
        new("oak", "Eichenholz", BlockIds.Log, BlockRegistry.TileLogSide, BlockRegistry.TileLogTop, BlockRegistry.TilePlanks),
        new("birch", "Birkenholz", BlockIds.BirchLog, BlockRegistry.TileBirchSide, BlockRegistry.TileBirchTop, BlockRegistry.TilePlanks1),
        new("pine", "Kiefernholz", BlockIds.PineLog, BlockRegistry.TilePineSide, BlockRegistry.TilePineTop, BlockRegistry.TilePlanks1 + 1),
        new("maple", "Ahornholz", BlockIds.MapleLog, BlockRegistry.TileMapleSide, BlockRegistry.TileMapleTop, BlockRegistry.TilePlanks1 + 2),
        new("larch", "Lärchenholz", BlockIds.LarchLog, BlockRegistry.TileLarchSide, BlockRegistry.TileLarchTop, BlockRegistry.TilePlanks1 + 3),
        new("walnut", "Walnussholz", BlockIds.WalnutLog, BlockRegistry.TileWalnutSide, BlockRegistry.TileWalnutTop, BlockRegistry.TilePlanks1 + 4),
        new("acacia", "Akazienholz", BlockIds.AcaciaLog, BlockRegistry.TileAcaciaSide, BlockRegistry.TileAcaciaTop, BlockRegistry.TilePlanks1 + 5),
        new("bald_cypress", "Sumpfzypressenholz", BlockIds.BaldCypressLog, BlockRegistry.TileBaldCypressSide, BlockRegistry.TileBaldCypressTop, BlockRegistry.TilePlanks1 + 6),
        new("redwood", "Mammutbaumholz", BlockIds.RedwoodLog, BlockRegistry.TileRedwoodSide, BlockRegistry.TileRedwoodTop, BlockRegistry.TilePlanks1 + 7),
        new("kapok", "Kapokholz", BlockIds.KapokLog, BlockRegistry.TileKapokSide, BlockRegistry.TileKapokTop, BlockRegistry.TilePlanks1 + 8),
        new("ebony", "Ebenholz", BlockIds.EbonyLog, BlockRegistry.TileEbonySide, BlockRegistry.TileEbonyTop, BlockRegistry.TilePlanks1 + 9),
        new("purpleheart", "Purpurherzholz", BlockIds.PurpleheartLog, BlockRegistry.TilePurpleheartSide, BlockRegistry.TilePurpleheartTop, BlockRegistry.TilePlanks1 + 10),
    ];

    /// <summary>Hölzer der Viertelstämme im Bereich des Pakets (Eiche, Birke, Kiefer, Walnuss, Mammutbaum, Ebenholz).</summary>
    public static readonly int[] TimberWoods = [0, 1, 2, 5, 8, 10];

    /// <summary>Die übrigen sechs Hölzer: Ihre Viertelstämme liegen ab <see cref="BlockIds.QuarterFrom"/> (World/BuildBlocks.cs).</summary>
    public static readonly int[] MoreTimberWoods = [3, 4, 6, 7, 9, 11];

    /// <summary>Hölzer der Palisaden: Eiche und Kiefer.</summary>
    public static readonly int[] PalisadeWoods = [0, 2];


    // ---------------- Nummern ----------------

    public const int BeamParts = 7;

    /// <summary>Teile eines Balkens: Pfosten, liegend längs X, liegend längs Z, Strebe steigt nach Norden, Osten, Süden, Westen.</summary>
    public const int Post = 0, BeamX = 1, BeamZ = 2, Brace = 3;

    private const ushort BeamFirst = First, TimberFirst = First + 84, PalisadeFirst = First + 120, BannerFirst = First + 124, CoverFirst = First + 160,
        TableFirst = First + 192, ChairFirst = First + 195;

    public const int BannerStates = 6;

    private static readonly string[] BeamKey = ["", "_x", "_z", "_brace_n", "_brace_e", "_brace_s", "_brace_w"];
    private static readonly string[] FacingKey = ["n", "e", "s", "w"];

    public static ushort BeamId(int wood, int part) => (ushort)(BeamFirst + wood * BeamParts + part);
    public static bool IsBeam(ushort id) => id >= BeamFirst && id < TimberFirst;
    public static int BeamWood(ushort id) => (id - BeamFirst) / BeamParts;
    public static int BeamPart(ushort id) => (id - BeamFirst) % BeamParts;

    /// <summary>
    /// <paramref name="k"/> in <see cref="TimberWoods"/>, ab 6 in <see cref="MoreTimberWoods"/>, <paramref name="bare"/> 1 ohne Rinde,
    /// <paramref name="axis"/> wie bei <see cref="LaidLogs"/>.
    /// </summary>
    public static ushort TimberId(int k, int bare, int axis) => (ushort)(k < TimberWoods.Length
        ? TimberFirst + (k * 2 + bare) * 3 + axis
        : BlockIds.QuarterFrom + ((k - TimberWoods.Length) * 2 + bare) * 3 + axis);
    public static bool IsNewTimber(ushort id) => id >= BlockIds.QuarterFrom && id < BlockIds.QuarterFrom + MoreTimberWoods.Length * 6;
    public static bool IsTimber(ushort id) => id >= TimberFirst && id < PalisadeFirst || IsNewTimber(id);
    private static int TimberBase(ushort id) => id >= BlockIds.QuarterFrom ? BlockIds.QuarterFrom : TimberFirst;
    public static int TimberAxis(ushort id) => (id - TimberBase(id)) % 3;
    public static bool TimberDebarked(ushort id) => (id - TimberBase(id)) / 3 % 2 == 1;

    /// <summary>Kennwort und Name der Viertelstämme und Kanthölzer.</summary>
    public static string TimberKey(Wood wood, int bare, int axis) => $"{wood.Key}_{(bare == 0 ? "quarterlog" : "squared")}{(axis == 0 ? "" : axis == 1 ? "_x" : "_z")}";
    public static string TimberName(Wood wood, int bare) => (bare == 0 ? "Viertelstämme aus " : "Kanthölzer aus ") + wood.Name;

    /// <summary>
    /// Eckstamm des Holzes <paramref name="wood"/> (in <see cref="Woods"/>): unten läuft ein Stamm nach Süden aus der Wand, oben einer nach Osten,
    /// gedreht um <paramref name="facing"/> Viertel.
    /// </summary>
    public static ushort CornerId(int wood, int bare, int facing) => (ushort)(BlockIds.CornerFrom + (wood * 2 + bare) * 4 + facing);
    public static bool IsCorner(ushort id) => id >= BlockIds.CornerFrom && id < BlockIds.CornerFrom + Woods.Length * 8;
    public static int CornerWood(ushort id) => (id - BlockIds.CornerFrom) / 8;
    public static bool CornerDebarked(ushort id) => (id - BlockIds.CornerFrom) / 4 % 2 == 1;
    public static int CornerFacing(ushort id) => (id - BlockIds.CornerFrom) % 4;

    /// <summary>Kachel <paramref name="k"/> des Pakets im Atlas.</summary>
    public static int PackTile(int k) => ContentPacks.Of(ContentId.Timberwork).FirstTile + k;

    /// <summary>Gehört der Block zum Paket oder zu seinen Viertelstämmen und Ecken im Bereich der Baublöcke?</summary>
    public static bool Places(ushort id) => Is(id) || IsNewTimber(id) || IsCorner(id);
    public static bool IsLaidTimber(ushort id) => IsTimber(id) && TimberAxis(id) != 0;

    public static ushort PalisadeId(int k, int roped) => (ushort)(PalisadeFirst + k * 2 + roped);
    public static bool IsPalisade(ushort id) => id >= PalisadeFirst && id < BannerFirst;
    public static bool IsRoped(ushort id) => (id - PalisadeFirst) % 2 == 1;
    public static int PalisadeWood(ushort id) => PalisadeWoods[(id - PalisadeFirst) / 2];

    /// <summary><paramref name="state"/>: 0 und 1 stehend (Stoff längs X oder Z), 2–5 an der Wand im Norden, Osten, Süden, Westen.</summary>
    public static ushort BannerId(int design, int state) => (ushort)(BannerFirst + design * BannerStates + state);
    public static bool IsBanner(ushort id) => id >= BannerFirst && id < CoverFirst;
    public static int BannerDesign(ushort id) => (id - BannerFirst) / BannerStates;
    public static int BannerState(ushort id) => (id - BannerFirst) % BannerStates;
    public static bool IsWallBanner(ushort id) => IsBanner(id) && BannerState(id) >= 2;

    /// <summary><paramref name="facing"/>: die Seite, an der die Wand steht (0 Norden, 1 Osten, 2 Süden, 3 Westen).</summary>
    public static ushort CoverId(int pattern, int facing) => (ushort)(CoverFirst + pattern * 4 + facing);
    public static bool IsCover(ushort id) => id >= CoverFirst && id < TableFirst;
    public static int CoverPattern(ushort id) => (id - CoverFirst) / 4;
    public static int CoverFacing(ushort id) => (id - CoverFirst) % 4;

    public static ushort TableId(int k) => (ushort)(TableFirst + k);
    public static bool IsTable(ushort id) => id >= TableFirst && id < ChairFirst;
    public static int TableMarble(ushort id) => id - TableFirst;

    /// <summary><paramref name="f"/> ist die Nummer des Zustands; Zustand 0 schaut nach Süden, damit der Gegenstand seine Vorderseite zeigt.</summary>
    public static ushort ChairId(int f) => (ushort)(ChairFirst + f);
    public static bool IsChair(ushort id) => id >= ChairFirst && id < ChairFirst + 4;
    public static int ChairFacingOfState(int f) => (f + 2) & 3;
    public static ushort ChairFacing(int facing) => ChairId((facing + 2) & 3);
    public static int ChairLooks(ushort id) => ChairFacingOfState(id - ChairFirst);

    public static bool Is(ushort id) => id >= First && id < ChairFirst + 4;

    /// <summary>Block, der im Fach nicht eigens steht: eine Richtung oder ein Zustand seines Gegenstands.</summary>
    public static bool IsVariant(ushort id) => Places(id) && ItemOf(id) != id;

    /// <summary>Der Gegenstand zum Block: ohne Richtung und Zustand.</summary>
    public static ushort ItemOf(ushort id) =>
        IsBeam(id) ? BeamId(BeamWood(id), Post)
        : IsTimber(id) ? (ushort)(id - TimberAxis(id))
        : IsCorner(id) ? (ushort)(id - CornerFacing(id))
        : IsBanner(id) ? BannerId(BannerDesign(id), 0)
        : IsCover(id) ? CoverId(CoverPattern(id), 0)
        : IsChair(id) ? ChairId(0)
        : id;

    // ---------------- Nachbarn ----------------

    /// <summary>
    /// Bits der Maske bei Balken: verlängern nach hinten oder vorn, liegt unten, etwas darüber. Die unteren zwei Bits bleiben frei: Als Gegenstand
    /// wird jedes Rohr mit der Maske 3 gezeigt.
    /// </summary>
    public const int MaskBack = 4, MaskFront = 8, MaskLow = 16, MaskAbove = 32;

    /// <summary>Bits der Maske bei Palisaden: Anschluss je Seite, Palisade darüber.</summary>
    public const int MaskEast = 1, MaskWest = 2, MaskSouth = 4, MaskNorth = 8, MaskPalisadeAbove = 16;

    /// <summary>Bei Tapeten: das Muster plus 1 auf der Wand rechts und links, je vier Bit.</summary>
    public const int ShiftRight = 2, ShiftLeft = 6;

    /// <summary>Blöcke, deren Form von den Nachbarn abhängt.</summary>
    public static bool Joins(ushort id) => IsBeam(id) || IsPalisade(id) || IsCover(id);

    public static int Mask(ushort id, Func<int, int, int, ushort> near) =>
        IsBeam(id) ? BeamMask(id, near) : IsPalisade(id) ? PalisadeMask(near) : CoverMask(id, near);

    private static bool IsPost(ushort id) => IsBeam(id) && BeamPart(id) == Post;

    private static bool IsLying(ushort id) => IsBeam(id) && BeamPart(id) is BeamX or BeamZ;

    /// <summary>Liegende Balken ruhen unten auf festem Boden, sonst hängen sie oben in ihrem Block.</summary>
    private static int BeamMask(ushort id, Func<int, int, int, ushort> near)
    {
        int part = BeamPart(id);
        bool above = IsLying(near(0, 1, 0));
        if (part == Post) return above ? MaskAbove : 0;
        if (part >= Brace)
        {
            var (fx, fz) = Facings.Dir(part - Brace);
            return (IsPost(near(-fx, 0, -fz)) ? MaskBack : 0) | (above ? MaskAbove : 0);
        }
        int dx = part == BeamX ? 1 : 0, dz = 1 - dx;
        bool low = BlockRegistry.IsOpaque(near(0, -1, 0));
        bool Meets(int way)
        {
            ushort other = near(dx * way, 0, dz * way);
            if (IsPost(other)) return true;
            return IsLying(other) && BeamPart(other) != part && BlockRegistry.IsOpaque(near(dx * way, -1, dz * way)) == low;
        }
        return (low ? MaskLow : 0) | (Meets(-1) ? MaskBack : 0) | (Meets(1) ? MaskFront : 0);
    }

    private static int PalisadeMask(Func<int, int, int, ushort> near)
    {
        bool Holds(int x, int z) => near(x, 0, z) is var other && (IsPalisade(other) || BlockRegistry.IsOpaque(other) && BlockRegistry.IsSolid(other));
        return (Holds(1, 0) ? MaskEast : 0) | (Holds(-1, 0) ? MaskWest : 0) | (Holds(0, 1) ? MaskSouth : 0) | (Holds(0, -1) ? MaskNorth : 0)
            | (IsPalisade(near(0, 1, 0)) ? MaskPalisadeAbove : 0);
    }

    /// <summary>
    /// In einer Zimmerecke: Steht rechts eine feste Wand und klebt in der Reihe entlang dieser Wand eine Bahn an ihr, zeigt auch diese Ecke sie
    /// (ebenso links).
    /// </summary>
    private static int CoverMask(ushort id, Func<int, int, int, ushort> near)
    {
        int facing = CoverFacing(id), mask = 0;
        var (bx, bz) = Facings.Dir(facing);
        foreach (var (turn, shift) in ((int, int)[])[(1, ShiftRight), (3, ShiftLeft)])
        {
            int wall = (facing + turn) & 3;
            var (sx, sz) = Facings.Dir(wall);
            if (!BlockRegistry.IsOpaque(near(sx, 0, sz))) continue;
            ushort along = near(-bx, 0, -bz);
            if (IsCover(along) && CoverFacing(along) == wall) mask |= (CoverPattern(along) + 1) << shift;
        }
        return mask;
    }

    // ---------------- Banner, Tapeten, Platten ----------------

    public readonly record struct BannerDef(string Key, string Name, Dye Ground, Dye Figure);

    public static readonly BannerDef[] Banners =
    [
        new("sun", "Rotes Sonnenbanner", Dye.Red, Dye.Yellow),
        new("tower", "Blaues Turmbanner", Dye.Blue, Dye.White),
        new("tree", "Grünes Baumbanner", Dye.Green, Dye.White),
        new("moon", "Schwarzes Mondbanner", Dye.Black, Dye.White),
        new("diamonds", "Weißes Rautenbanner", Dye.White, Dye.Blue),
        new("crown", "Lila Kronenbanner", Dye.Purple, Dye.Yellow),
    ];

    /// <summary><c>Quilted</c> null: gedruckte Tapete mit zwei Farben; sonst Leinenbespannung, glatt oder gesteppt.</summary>
    public readonly record struct CoverDef(string Key, string Name, Dye Ground, Dye Figure, bool? Quilted = null);

    public static readonly CoverDef[] Covers =
    [
        new("wallpaper_stripes", "Gestreifte Tapete", Dye.Green, Dye.White),
        new("wallpaper_damask", "Damasttapete", Dye.Red, Dye.Yellow),
        new("wallpaper_flowers", "Blümchentapete", Dye.Red, Dye.Green),
        new("wallpaper_plaid", "Karotapete", Dye.Blue, Dye.White),
        new("wallpaper_stars", "Sternentapete", Dye.Blue, Dye.Yellow),
        new("wallpaper_vines", "Rankentapete", Dye.Brown, Dye.Orange),
        new("linen_cover", "Leinenbespannung", Dye.White, Dye.White, false),
        new("linen_quilt", "Gesteppte Leinenbespannung", Dye.White, Dye.White, true),
    ];

    private static readonly (string Key, string Name, ushort Stone)[] Marbles =
    [
        ("marble_white", "Tisch mit weißer Marmorplatte", (ushort)(Rocks.Polished0 + 2)),
        ("marble_red", "Tisch mit roter Marmorplatte", OreIds.RedMarble),
        ("marble_green", "Tisch mit grüner Marmorplatte", OreIds.GreenMarble),
    ];
}

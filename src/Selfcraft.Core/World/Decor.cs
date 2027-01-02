using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>
/// Bauen und Einrichten, Gruppe „Schmuck“: Matten, Felle und Teppiche. Kennungen ab <see cref="BlockIds.DecorFrom"/>. Alle Zahlen vorläufig
/// (Entwurf von Claude).
///
/// <para><b>Teppiche</b> liegen einen Pixel dick auf dem Boden, man läuft darüber. Gleiche Teppiche nebeneinander wachsen zusammen: Bordüre und
/// Fransen gibt es nur am Außenrand (<see cref="RugMask"/>). Ein Teppich gibt dem Platz, was dort gebaut wird (<see cref="BlockDef.Replaceable"/>);
/// der Spieler bekommt ihn zurück. Steht ein Möbel mitten in einem Teppich, läuft er im Bild darunter weiter (<see cref="RugAt"/>).</para>
/// </summary>
public static class Decor
{
    // ---------------- Kennungen ----------------

    public const ushort ReedMat = BlockIds.DecorFrom, StrawMat = BlockIds.DecorFrom + 1, FurRug = BlockIds.DecorFrom + 2;

    /// <summary>Gewebte Teppiche: je Farbe zwei Lagen, erst mit den Fransen im Norden und Süden, dann im Westen und Osten.</summary>
    public const ushort Rug0 = BlockIds.DecorFrom + 4;

    private const ushort RugsEnd = Rug0 + 2 * Dyes.Count;

    /// <summary>Wandbehänge, je Farbe vier Richtungen. Mehrere derselben Farbe werden zu einem großen, nach unten und zur Seite.</summary>
    public const ushort Hanging0 = BlockIds.DecorFrom + 24;

    private const ushort HangingsEnd = Hanging0 + 4 * Dyes.Count;

    /// <summary>Bilder im Holzrahmen, je Motiv vier Richtungen; danach die breiten, je Motiv erst die linke, dann die rechte Hälfte.</summary>
    public const ushort Picture0 = BlockIds.DecorFrom + 64, WidePicture0 = Picture0 + 4 * PictureCount;

    public const int PictureCount = 9, WidePictureCount = 2;

    /// <summary>Topf und Schale aus gebranntem Ton, Kübel aus Brettern.</summary>
    public const ushort FlowerPot = BlockIds.DecorFrom + 116, FlowerBowl = BlockIds.DecorFrom + 117, Planter = BlockIds.DecorFrom + 118;

    /// <summary>Geweih auf einem Brett und Kranz aus Stroh, je vier Richtungen.</summary>
    public const ushort Antlers = BlockIds.DecorFrom + 120, Wreath = BlockIds.DecorFrom + 124;

    private const ushort PicturesEnd = WidePicture0 + 8 * WidePictureCount;

    /// <summary>Die Motive (<see cref="Meshing.Paintings"/>) mit der Farbe, die der Maler dafür braucht; die breiten brauchen zwei.</summary>
    public static readonly (string Key, string Name, Dye[] Dyes)[] Motifs =
    [
        ("lake", "Bergsee", [Dye.Blue]), ("boat", "Segelboot", [Dye.White]), ("aurochs", "Auerochse", [Dye.Brown]), ("poppies", "Mohnfeld", [Dye.Red]),
        ("smith", "Schmied", [Dye.Orange]), ("moon", "Mondnacht", [Dye.Purple]), ("bread", "Brot und Krug", [Dye.Yellow]), ("cave", "Augen im Dunkeln", [Dye.Black]),
        ("mill", "Mühle am Bach", [Dye.Green]), ("winter", "Winterdorf", [Dye.Gray, Dye.Blue]), ("herd", "Abendherde", [Dye.Orange, Dye.Black]),
    ];

    // ---------------- Kacheln (0–63) ----------------

    /// <summary>Je Farbe das Feld eines Teppichs; je zwei Farben eine Kachel mit Bordüre und Ecken; Fransen für alle.</summary>
    public const int TileRug = 0, TileRugEdge = 10, TileFringe = 15;
    public const int TileReed = 16, TileStraw = 17, TileFur = 18, TileFurEdge = 19, TileFrame = 20,
        TilePot = 21, TileBowl = 22, TileTub = 23, TileSoil = 24, TilePotPlain = 25, TileBowlPlain = 26, TileAntler = 27, TileTrim = 28;

    /// <summary>Je Farbe ein Behang mit eigenem Zeichen.</summary>
    public const int TileHanging = 30;

    /// <summary>Streifen mit allen Motiven (<see cref="Meshing.Paintings"/>), 21 Kacheln.</summary>
    public const int TilePictures = 40;

    /// <summary>Kachel <paramref name="k"/> der Gruppe im Atlas.</summary>
    public static int Tile(int k) => Modern.Tile(ModernGroup.Decor, k);

    // ---------------- Tabelle ----------------

    public static readonly ModernKind[] Kinds =
    [
        Rug(ReedMat, "reed_mat", "Schilfmatte", 1, TileReed),
        Rug(StrawMat, "straw_mat", "Strohmatte", 1, TileStraw),
        Rug(FurRug, "fur_rug", "Fellteppich", 1, TileFur),
        .. Dyes.All.Select(d => Rug((ushort)(Rug0 + 2 * (int)d), "rug_" + Dyes.Key(d), Dyes.Adjective(d) + "er Teppich", 2, TileRug + (int)d)),
        .. Dyes.All.Select(d => new ModernKind(HangingOf(d), "hanging_" + Dyes.Key(d), Dyes.Adjective(d) + "er Wandbehang")
        {
            Faced = true, Hangs = true, Render = RenderKind.Pipe, Solid = false, Interactable = false, Hardness = 0.2f, Material = BlockMaterial.Plant, Tile = TileHanging + (int)d,
        }),
        .. Motifs.Select((m, i) => Picture(i, m.Key, m.Name)),
        Pot(FlowerPot, "flower_pot", "Blumentopf", ContainerKind.FlowerPot, TilePot),
        Pot(FlowerBowl, "flower_bowl", "Blumenschale", ContainerKind.Planter, TileBowl),
        Pot(Planter, "planter", "Pflanzkübel", ContainerKind.Planter, TileTub) with { Render = RenderKind.Pipe, Material = BlockMaterial.Wood, Hardness = 0.8f },
        new(Antlers, "antlers", "Wandgeweih") { Faced = true, Hangs = true, Solid = false, Interactable = false, Hardness = 0.4f, Material = BlockMaterial.Wood, Tile = TileAntler },
        new(Wreath, "straw_wreath", "Strohkranz") { Faced = true, Hangs = true, Solid = false, Interactable = false, Hardness = 0.2f, Material = BlockMaterial.Plant, Tile = TileStraw },
    ];

    private static ModernKind Rug(ushort first, string key, string name, int states, int tile) => new(first, key, name)
    {
        Render = RenderKind.Pipe, Extra = states, Solid = false, Interactable = false, Hardness = 0.2f, Material = BlockMaterial.Plant, Tile = tile,
        Tune = (def, _) => def with { NeedsSupport = true, Replaceable = true },
    };

    private static ModernKind Picture(int motif, string key, string name) => new(PictureOf(motif), "picture_" + key, $"{(motif < PictureCount ? "Bild" : "Breites Bild")} „{name}“")
    {
        Faced = true, HasOn = motif >= PictureCount, Hangs = true, Solid = false, Hardness = 0.4f, Material = BlockMaterial.Wood, Tile = TilePictures + Meshing.Paintings.Column(motif) / 32,
    };

    private static ModernKind Pot(ushort id, string key, string name, ContainerKind holds, int tile) => new(id, key, name)
    {
        Container = holds, Hardness = 0.4f, Material = BlockMaterial.Stone, Tile = tile, Tune = (def, _) => def with { NeedsSupport = true },
    };

    // ---------------- Arten ----------------

    /// <summary>Hängt flach an der Wand: Bild, Behang, Geweih, Kranz.</summary>
    public static bool IsOnWall(ushort id) => HasBody(id) && Modern.Hangs(id);

    public static bool IsPicture(ushort id) => id is >= Picture0 and < PicturesEnd;

    public static bool IsWidePicture(ushort id) => id is >= WidePicture0 and < PicturesEnd;

    /// <summary>Ein Bild mit diesem Motiv, nach Norden, bei den breiten die linke Hälfte.</summary>
    public static ushort PictureOf(int motif) => (ushort)(motif < PictureCount ? Picture0 + 4 * motif : WidePicture0 + 8 * (motif - PictureCount));

    public static int MotifOf(ushort id) => IsWidePicture(id) ? PictureCount + (id - WidePicture0) / 8 : (id - Picture0) / 4;

    /// <summary>Dasselbe Bild an derselben Stelle mit dem nächsten Motiv; einfache und breite blättern je unter sich.</summary>
    public static ushort NextMotif(ushort id)
    {
        int motif = MotifOf(id), next = motif < PictureCount ? (motif + 1) % PictureCount : PictureCount + (motif - PictureCount + 1) % WidePictureCount;
        return (ushort)(id - PictureOf(motif) + PictureOf(next));
    }

    /// <summary>Wo die andere Hälfte eines breiten Bildes hängt, vom Betrachter aus rechts oder links.</summary>
    public static BlockPos OtherHalf(BlockPos p, ushort id)
    {
        var (dx, dz) = Facings.Dir(Modern.FacingOf(id) + 1 & 3);
        int way = Modern.IsOn(id) ? -1 : 1;
        return p.Offset(dx * way, 0, dz * way);
    }

    /// <summary>Matte, Fell oder gewebter Teppich.</summary>
    public static bool IsRug(ushort id) => id is >= ReedMat and <= FurRug || IsWoven(id);

    public static bool IsWoven(ushort id) => id is >= Rug0 and < RugsEnd;

    /// <summary>Der gewebte Teppich in dieser Farbe.</summary>
    public static ushort RugOf(Dye d) => (ushort)(Rug0 + 2 * (int)d);

    /// <summary>Farbe eines gewebten Teppichs.</summary>
    public static Dye DyeOf(ushort id) => (Dye)((id - Rug0) / 2);

    /// <summary>Aus Stoff, Halmen oder Fell: klingt weich und dämpft den Schritt.</summary>
    public static bool IsSoft(ushort id) => IsRug(id) || IsHanging(id);

    // ---------------- Wandbehänge ----------------

    public static bool IsHanging(ushort id) => id is >= Hanging0 and < HangingsEnd;

    public static ushort HangingOf(Dye d) => (ushort)(Hanging0 + 4 * (int)d);

    public static Dye HangingDye(ushort id) => (Dye)((id - Hanging0) / 4);

    /// <summary>
    /// Bits der Maske eines Behangs: darüber und darunter geht er weiter; links und rechts (vom Betrachter aus) ebenso das Tuch, oder nur die
    /// Stange, weil daneben ein anderer hängt.
    /// </summary>
    public const int HangUp = 1, HangDown = 2, HangLeft = 4, HangRight = 8, RodLeft = 16, RodRight = 32;

    private static int HangingMask(ushort id, Func<int, int, int, ushort> near)
    {
        bool up = near(0, 1, 0) == id, down = near(0, -1, 0) == id;
        int mask = (up ? HangUp : 0) | (down ? HangDown : 0);
        var (dx, dz) = Facings.Dir(Modern.FacingOf(id) + 1 & 3);
        for (int way = -1; way <= 1; way += 2)
        {
            ushort beside = near(dx * way, 0, dz * way);
            if (!IsHanging(beside) || Modern.FacingOf(beside) != Modern.FacingOf(id)) continue;
            // Tuch an Tuch nur, wo beide gleich weit reichen, sonst stünde ein Saum mitten im Stoff
            bool above = near(dx * way, 1, dz * way) == beside, below = near(dx * way, -1, dz * way) == beside;
            if (beside == id && above == up && below == down) mask |= way < 0 ? HangLeft : HangRight;
            if (!up && !above) mask |= way < 0 ? RodLeft : RodRight;
        }
        return mask;
    }

    /// <summary>Hält der Behang darüber diesen mit? Dann braucht er selbst keine Wand.</summary>
    public static bool HeldFromAbove(IBlockAccess world, BlockPos pos, ushort id) => IsHanging(id) && At(world, pos.Offset(0, 1, 0)) == id;

    // ---------------- Töpfe und Pflanzen ----------------

    public static bool IsPot(ushort id) => Clays.Base(id) is >= FlowerPot and <= Planter || Content.KilnIds.HoldsFlowers(id);

    /// <summary>Was in den Topf kommt, wenn man ihn über diese Pflanze stülpt, 0 = passt nicht. Kakteen nur, solange sie klein sind, Baumpilze wie in Vintage Story gar nicht.</summary>
    public static ushort PlantOf(ushort block) => block switch
    {
        BlockIds.Sapling or BlockIds.TreeSeedling => ItemIds.OakSeed,
        _ when TreeSeeds.IsSapling(block) || TreeSeeds.IsSeedling(block) => TreeSeeds.SeedOf(TreeSeeds.KindOf(block)!.Value),
        >= BlockIds.Flower0 and < BlockIds.Flower0 + BlockIds.FlowerKinds => block,
        >= Content.WildFlowers.First and < Content.WildFlowers.First + Content.WildFlowers.Count => block,
        >= BlockIds.Herb0 and < BlockIds.Herb0 + Content.Herbs.Count => block,
        BlockIds.Fern or BlockIds.BigLeaf or BlockIds.Bromeliad or BlockIds.BarrelCactus or BlockIds.PricklyPear => block,
        >= Content.JoineryIds.CinnamonFern and <= Content.JoineryIds.HartsTongue => block, // Paket Joinery
        >= SinkPlants.First and < SinkPlants.End => block,
        BlockIds.Heather or BlockIds.Broom or BlockIds.CottonGrass or BlockIds.SilverGrass => block,
        _ => Mushrooms.Of(block) is { OnTrunk: false } shroom ? shroom.Id : (ushort)0,
    };

    /// <summary>Lässt sich der Gegenstand in Topf, Schale oder Kübel stellen? Ein Baumsamen steht dort als Setzling.</summary>
    public static bool Pottable(ushort item) => TreeSeeds.IsSeed(item) || item != 0 && PlantOf(item) == item;

    /// <summary>Geht der Rechtsklick mit diesem Gegenstand an den Block selbst, statt daneben etwas zu setzen?</summary>
    public static bool TakesClick(ushort held, ushort block) => IsPot(held) && PlantOf(block) != 0 || IsHanging(held) && IsHanging(block) && Modern.ItemOf(held) == Modern.ItemOf(block);

    // ---------------- Teppiche ----------------

    /// <summary>
    /// Welcher Teppich an dieser Stelle zu sehen ist, sonst Luft: der Teppich selbst oder, unter einem Möbel, der Teppich ringsum. Dafür muss er
    /// an mindestens zwei Seiten des Möbels liegen; ein Stuhl neben dem Teppich steht nicht darauf.
    /// </summary>
    public static ushort RugAt(Func<int, int, int, ushort> near, int dx, int dz)
    {
        ushort here = near(dx, 0, dz);
        if (Spreads(here)) return here;
        if (here == BlockIds.Air) return here;
        Span<ushort> around = [near(dx + 1, 0, dz), near(dx - 1, 0, dz), near(dx, 0, dz + 1), near(dx, 0, dz - 1)];
        for (int i = 0; i < 3; i++)
            if (Spreads(around[i]))
                for (int k = i + 1; k < 4; k++)
                    if (around[k] == around[i]) return StandsOnRug(here) ? around[i] : BlockIds.Air;
        return BlockIds.Air;
    }

    /// <summary>Teppiche, die mit ihresgleichen zusammenwachsen; Rautenteppich und Läufer (Paket Homeware) ebenso.</summary>
    private static bool Spreads(ushort id) => IsRug(id) || Content.HomeIds.IsDiamond(id) || Content.HomeIds.IsRunner(id);

    /// <summary>Steht der Block auf dem Boden und lässt ihn ringsum frei (Tisch, Truhe, Lampe)? Volle Blöcke, Bauteile, Türen und Pflanzen nicht.</summary>
    internal static bool StandsOnRug(ushort id)
    {
        var def = BlockRegistry.Get(id);
        return def.Render is RenderKind.Model or RenderKind.Pipe or RenderKind.Box or RenderKind.Torch && (def.Solid || def.NeedsSupport) && def.Material is not (BlockMaterial.Plant or BlockMaterial.Soil)
            && !Modern.Hangs(id) && !Built.Is(id) && !Glazing.IsGlazed(id) && !Doors.IsDoor(id) && !Gates.Is(id) && !BigGates.Is(id) && !Ladders.Is(id) && !BlockIds.IsWild(id);
    }

    /// <summary>Bits von <see cref="RugMask"/>: Dort geht derselbe Teppich weiter, an den Seiten wie <see cref="PowerNet.Dirs"/>, dann über Eck.</summary>
    public const int EastSouth = 1 << 6, WestSouth = 1 << 7, EastNorth = 1 << 8, WestNorth = 1 << 9;

    public static int RugMask(ushort rug, Func<int, int, int, ushort> near) => Around((dx, dz) => RugAt(near, dx, dz) == rug);

    private static int Around(Func<int, int, bool> same)
    {
        int mask = 0;
        foreach (int s in (int[])[0, 1, 4, 5])
            if (same(PowerNet.Dirs[s].X, PowerNet.Dirs[s].Z)) mask |= 1 << s;
        if (same(1, 1)) mask |= EastSouth;
        if (same(-1, 1)) mask |= WestSouth;
        if (same(1, -1)) mask |= EastNorth;
        if (same(-1, -1)) mask |= WestNorth;
        return mask;
    }

    // ---------------- Nachbarn ----------------

    /// <summary>Wie der Block in seiner Umgebung aussieht (<see cref="Meshing.Models.Connected"/>).</summary>
    public static int Mask(ushort id, Func<int, int, int, ushort> near) => IsRug(id) ? RugMask(id, near)
        : id == Planter ? Around((dx, dz) => near(dx, 0, dz) == Planter) : IsHanging(id) ? HangingMask(id, near) : 0;

    // ---------------- Körper und Blick ----------------

    /// <summary>Trifft der Blick nur, was wirklich da ist (<see cref="Bodies"/>)?</summary>
    public static bool HasBody(ushort id) => Modern.GroupOf(id) == ModernGroup.Decor && Modern.Is(id);

    private static readonly GateBox[] Flat = [new(0, 0, 0, 16, 1, 16)];

    /// <summary>Rahmen an der Nordwand: einfaches Bild, linke und rechte Hälfte des breiten.</summary>
    private static readonly GateBox[] Framed = [new(1, 3, 0, 15, 14, 2)], FramedLeft = [new(1, 3, 0, 16, 14, 2)], FramedRight = [new(0, 3, 0, 15, 14, 2)];

    private static readonly GateBox[] PotBody = [new(5, 0, 5, 11, 7, 11)], BowlBody = [new(2, 0, 2, 14, 4, 14)], TubBody = [new(0, 0, 0, 16, 10, 16)];

    private static readonly GateBox[] AntlerBody = [new(1, 2, 0, 15, 16, 5)], WreathBody = [new(1, 1, 0, 15, 15, 3)];

    private static GateBox[] HangingBody(int mask) =>
        [new((byte)((mask & (HangLeft | RodLeft)) != 0 ? 0 : 1), (byte)((mask & HangDown) != 0 ? 0 : 1), 0, (byte)((mask & (HangRight | RodRight)) != 0 ? 16 : 15), 16, 2)];

    private static GateBox[] Turned(int facing, GateBox[] boxes) => facing == 0 ? boxes : [.. boxes.Select(b => Gates.Turn(facing, b))];

    /// <summary>Kästen für Körper und Blick (<see cref="Bodies.Boxes"/>).</summary>
    public static IReadOnlyList<GateBox> Boxes(IBlockAccess world, BlockPos p, ushort id) => id switch
    {
        _ when IsRug(id) => Flat,
        _ when IsPicture(id) => Turned(Modern.FacingOf(id), !IsWidePicture(id) ? Framed : Modern.IsOn(id) ? FramedRight : FramedLeft),
        _ when IsHanging(id) => Turned(Modern.FacingOf(id), HangingBody(Mask(id, (x, y, z) => At(world, p.Offset(x, y, z))))),
        _ when Modern.ItemOf(id) == Antlers => Turned(Modern.FacingOf(id), AntlerBody),
        _ when Modern.ItemOf(id) == Wreath => Turned(Modern.FacingOf(id), WreathBody),
        _ when Clays.Base(id) == FlowerPot => PotBody,
        _ when Clays.Base(id) == FlowerBowl => BowlBody,
        Planter => TubBody,
        _ => Bodies.Whole,
    };

    // ---------------- Setzen ----------------

    /// <summary>Lage eines neuen Teppichs: wie derselbe Teppich daneben, sonst die Fransen vor und hinter dem Spieler.</summary>
    public static ushort PlaceRug(IBlockAccess world, BlockPos pos, ushort item, int look)
    {
        if (!IsWoven(item)) return item;
        foreach (int s in (int[])[0, 1, 4, 5])
            if (At(world, PowerNet.Step(pos, s)) is var n && IsWoven(n) && Modern.ItemOf(n) == item) return n;
        return (ushort)(item + (look & 1));
    }

    private static ushort At(IBlockAccess world, BlockPos p) => world.GetBlock(p.X, p.Y, p.Z);

    /// <summary>Zustand beim Anschauen, leer, wenn es nichts zu sagen gibt.</summary>
    public static string Info(IBlockAccess world, BlockPos pos, ushort id) => "";
}

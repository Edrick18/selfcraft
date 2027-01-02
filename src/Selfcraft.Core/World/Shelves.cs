using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>
/// Bauen und Einrichten, Gruppe „Ablagen“: Regal, Vitrine, Werkzeugwand, Schrank und Schild. Kennungen ab <see cref="BlockIds.ShelvesFrom"/>.
///
/// <para>Alles ist mit dem Rücken nach Norden gebaut und wird in seine Richtung gedreht: Die Richtung zeigt zur Wand, links und rechts sind
/// die Seiten, wie man sie von vorn sieht. Was darin steht, liegt im <see cref="BlockContainer"/>, je Platz ein Feld; gezeichnet wird es über
/// die Anzeige (<see cref="Meshing.Models.EmitShelved"/>). Alle Zahlen vorläufig (Entwurf von Claude).</para>
/// </summary>
public static class Shelves
{
    /// <summary>
    /// Je Regal acht Kennungen: vier Richtungen an der Wand, dann vier stehend. Werkzeugwand und Vitrine haben nur ihre Richtung, der Schrank
    /// steht erst zu, dann offen.
    /// </summary>
    public const ushort Branch = BlockIds.ShelvesFrom, Board = BlockIds.ShelvesFrom + 8, ToolWall = BlockIds.ShelvesFrom + 16, Showcase = BlockIds.ShelvesFrom + 20,
        Cupboard = BlockIds.ShelvesFrom + 24;

    /// <summary>Schild (<see cref="Signs"/>): vier Richtungen an der Wand, dann acht auf dem Pfosten.</summary>
    public const ushort Sign = BlockIds.ShelvesFrom + 32;

    // Kacheln der Gruppe
    public const int TilePlank = 0, TileDark = 1, TilePanel = 2, TileEnd = 3, TileRough = 4, TileRoughEnd = 5, TileBark = 6, TileBranchEnd = 7, TileCord = 8, TileIron = 9,
        TileBrass = 10, TileCloth = 11, TileSign = 12, TileScorch = 13, TileInside = 14, TilePeg = 15;

    public static int Tile(int k) => Modern.Tile(ModernGroup.Shelves, k);

    public static readonly ModernKind[] Kinds =
    [
        Shelf(Branch, "shelf_branch", "Steckregal", 0.8f, TileRough),
        Shelf(Board, "shelf_board", "Regal", 1.2f, TilePlank),
        new(ToolWall, "tool_wall", "Werkzeugwand") { Faced = true, Hangs = true, Container = ContainerKind.ToolWall, Render = RenderKind.Pipe, Material = BlockMaterial.Wood, Tile = TilePlank, Hardness = 1 },
        // Beide Vitrinen brauchen Halt: In Vintage Story fallen sie ohne Boden (UnstableFalling), bei uns springen sie samt Inhalt ab
        new(Showcase, "showcase", "Vitrine")
        {
            Faced = true, Container = ContainerKind.Showcase, Material = BlockMaterial.Wood, Tile = TileDark, Hardness = 1.2f, Tune = (d, _) => d with { NeedsSupport = true },
        },
        new(Cupboard, "cupboard", "Schrank") { Faced = true, HasOn = true, Container = ContainerKind.Cupboard, Render = RenderKind.Pipe, Material = BlockMaterial.Wood, Tile = TileDark },
        new(Sign, "sign", "Schild")
        {
            Faced = true, Extra = 4 + Signs.PostWays, Hangs = true, Stands = n => n >= 4, Container = ContainerKind.Sign, Material = BlockMaterial.Wood, Tile = TileSign,
            Hardness = 0.5f, Solid = false, Tune = (d, n) => n >= 4 ? d with { NeedsSupport = true } : d,
        },
    ];

    private static ModernKind Shelf(ushort first, string key, string name, float hardness, int tile) => new(first, key, name)
    {
        Faced = true, Extra = 8, Hangs = true, Stands = n => n >= 4, Container = ContainerKind.Shelf, Render = RenderKind.Pipe, Material = BlockMaterial.Wood,
        Hardness = hardness, Tile = tile,
    };

    public static bool Is(ushort id) => Modern.GroupOf(id) == ModernGroup.Shelves && Modern.Is(id);

    public static bool IsShelf(ushort id) => id is >= Branch and < Board + 8;

    public static bool IsToolWall(ushort id) => id is >= ToolWall and < ToolWall + 4;

    public static bool IsShowcase(ushort id) => id is >= Showcase and < Showcase + 4;

    public static bool IsCupboard(ushort id) => WoodVariants.Oak(id) is >= Cupboard and < Cupboard + 8; // in jedem Holz

    /// <summary>Vitrine mit Glas: die niedrige auf ihrem Sockel und die hohe (Paket Joinery).</summary>
    public static bool IsGlassCase(ushort id) => IsShowcase(id) || Content.JoineryIds.IsTallCase(id);

    /// <summary>Richtung (0–3), auch für die hohe Vitrine, die nicht zur Gruppe gehört.</summary>
    public static int Facing(ushort id) => Content.JoineryIds.IsTallCase(id) ? id - Content.JoineryIds.TallCase : Modern.FacingOf(id);

    public static bool IsSign(ushort id) => id is >= Sign and < Sign + 4 + Signs.PostWays;

    /// <summary>Steht das Regal am Boden (sonst hängt es an der Wand)?</summary>
    public static bool IsStanding(ushort id) => IsShelf(id) && Modern.StateOf(id) >= 4;

    // ---------------- Nachbarn ----------------

    /// <summary>Bit je Seite, an der das gleiche Möbel weitergeht, von vorn gesehen.</summary>
    public const int Left = 1, Right = 2, Up = 4, Down = 8;

    /// <summary>Wachsen gleiche Stücke nebeneinander und übereinander zu einem zusammen?</summary>
    public static bool Joins(ushort id) => IsShelf(id) || IsToolWall(id) || IsCupboard(id);

    /// <summary>Auf welchen Seiten das gleiche Möbel weitergeht (für <see cref="Meshing.Models.Connected"/>).</summary>
    public static int Mask(ushort id, Func<int, int, int, ushort> near)
    {
        int f = Modern.FacingOf(id);
        var (lx, lz) = Out(f, -1, 0);
        bool Same(int dx, int dy, int dz) => near(dx, dy, dz) is var n && Is(n) && Modern.ItemOf(n) == Modern.ItemOf(id) && Modern.FacingOf(n) == f;
        int stacked = (Same(0, 1, 0) ? Up : 0) | (Same(0, -1, 0) ? Down : 0);
        return IsCupboard(id) ? stacked : (Same(lx, 0, lz) ? Left : 0) | (Same(-lx, 0, -lz) ? Right : 0) | stacked; // Schränke stehen einzeln, übereinander werden sie einer
    }

    /// <summary>Eine waagerechte Richtung aus dem Bauplan (Rücken nach Norden) in die Welt drehen.</summary>
    public static (int X, int Z) Out(int facing, int x, int z)
    {
        for (int i = 0; i < (facing & 3); i++) (x, z) = (-z, x);
        return (x, z);
    }

    /// <summary>Ein Punkt im Block (Pixel) zurück in den Bauplan, dessen Rücken nach Norden zeigt.</summary>
    internal static (double X, double Z) In(int facing, double x, double z)
    {
        for (int i = 0; i < (facing & 3); i++) (x, z) = (z, 16 - x);
        return (x, z);
    }

    // ---------------- Körper ----------------

    /// <summary>So tief sind Regal, Werkzeugwand samt Werkzeug und Schrank (Pixel ab der Wand).</summary>
    public const byte ShelfDepth = 8, ToolDepth = 3, CupboardDepth = 12, SignDepth = 2;

    /// <summary>Tiefe eines Stücks (Pixel), soweit es nicht den ganzen Block füllt.</summary>
    public static byte DepthOf(ushort id) => IsShelf(id) ? ShelfDepth : IsToolWall(id) ? ToolDepth : IsCupboard(id) ? CupboardDepth : IsSign(id) && !Signs.OnPost(id) ? SignDepth : (byte)16;

    /// <summary>Trifft der Blick nur, was wirklich da ist (<see cref="Bodies"/>)?</summary>
    public static bool HasBody(ushort id) => Is(id);

    private static readonly GateBox[][] Shapes = [.. Enumerable.Range(0, BlockIds.ModernGroupSize).Select(n => BodyOf((ushort)(BlockIds.ShelvesFrom + n)))];

    private static GateBox[] BodyOf(ushort id)
    {
        if (IsShowcase(id)) return [new(0, 0, 0, 16, 15, 16)]; // auf dem Glas steht nichts, das festen Boden braucht
        if (IsSign(id)) return id < Sign + 4 ? [Gates.Turn((id - BlockIds.ShelvesFrom) & 3, new(0, 3, 0, 16, 13, SignDepth))] : [PostBox(id - Sign - 4), new(7, 0, 7, 9, 5, 9)];
        // ein Kasten samt der Waren: Der Blick darf nicht zwischen zwei Töpfen hindurch die Wand treffen
        return [Gates.Turn((id - BlockIds.ShelvesFrom) & 3, new(0, 0, 0, 16, 16, DepthOf(id)))];
    }

    /// <summary>Das Brett auf dem Pfosten; schräg gestellt ein Kasten darum herum.</summary>
    private static GateBox PostBox(int way) => way % 2 == 1 ? new(2, 5, 2, 14, 16, 14) : Gates.Turn(way / 2, new(0, 5, 7, 16, 16, 10));

    /// <summary>Kästen für Körper und Blick (<see cref="Bodies.Boxes"/>).</summary>
    public static IReadOnlyList<GateBox> Boxes(IBlockAccess world, BlockPos p, ushort id) => BoxesOf(id);

    /// <summary>Dieselben Kästen ohne Welt: Sie hängen nur vom Block ab.</summary>
    public static IReadOnlyList<GateBox> BoxesOf(ushort id) => Shapes[WoodVariants.Oak(id) - BlockIds.ShelvesFrom];

    // ---------------- Plätze ----------------

    /// <summary>Die acht alten Plätze im Regal: zwei Böden mit je vieren, oben links beginnend. Heute stellt man frei hinein (<see cref="ShelfRules"/>); danach stehen Dinge ohne eigene Lage.</summary>
    public const int ShelfPlaces = 8, PlacesPerBoard = 4;

    /// <summary>
    /// So viele Stücke oder Stapel nimmt ein Regal höchstens, auch wenn auf den Böden noch Platz wäre: mehr als die alten acht, aber weniger als die Fächer der Truhe. Zeigen und
    /// Verschicken kostet je Stück: Mit zwölf war eine Wand aus hundert vollen Regalen über 3 % teurer als früher. Vorläufig.
    /// </summary>
    public const int ShelfMost = 10;

    /// <summary>So viele Stapel sieht man im offenen Schrank, je drei auf seinen zwei Böden.</summary>
    public const int CupboardShown = 6;

    /// <summary>Oberkanten der beiden Böden, unten zuerst (Pixel). Der Abstand ist ein halber Block, so laufen gestapelte Regale gleichmäßig durch.</summary>
    public const float LowBoard = 2.1f, HighBoard = 10.1f;

    /// <summary>Mitte der Ware auf dem Boden (Pixel ab der Wand).</summary>
    public const float GoodsDepth = 4.3f;

    /// <summary>Werkzeugwand: vier Plätze, je Hälfte links einer höher und rechts einer tiefer, so passen die Köpfe aneinander vorbei.</summary>
    public const int ToolPlaces = 4;

    /// <summary>Vitrine: vier Plätze, erst die hintere Reihe. Sie steht auf einer Stufe.</summary>
    public const int ShowPlaces = 4;

    /// <summary>Höhe des Stoffs in der Vitrine, vorn und auf der Stufe dahinter (Pixel).</summary>
    public const float ClothFront = 7.8f, ClothBack = 9.2f;

    /// <summary>Dasselbe in der hohen Vitrine.</summary>
    public const float TallCloth = 2.8f, TallStep = 5.4f;

    /// <summary>Schrank: so viele Fächer wie die Truhe, denn er steht wie sie auf einem Block.</summary>
    public const int CupboardSlots = ContainerRules.ChestSlots;

    /// <summary>So viele Plätze hat ein Behälter dieser Gruppe, in den man mit dem Rechtsklick stellt; 0 bei allen anderen.</summary>
    public static int PlacesOf(ContainerKind kind) => kind switch
    {
        ContainerKind.Shelf => ShelfMost,
        ContainerKind.ToolWall => ToolPlaces,
        ContainerKind.Showcase => ShowPlaces,
        _ => 0,
    };

    /// <summary>
    /// Worauf der Blick zeigt, als Punkt im Block (<see cref="PlaceSpot"/>, geht mit dem Rechtsklick an den Server). Getroffen wird die
    /// Vorderseite, die Ware steht dahinter: Schräg von der Seite gesehen zählt, vor welchem Stück der Blick ankommt.
    /// </summary>
    /// <param name="eye">Auge in Weltkoordinaten.</param>
    /// <param name="distance">Bis zum getroffenen Punkt.</param>
    public static PlaceSpot Aim(BlockPos p, ushort id, Vec3d eye, Vec3d look, double distance)
    {
        var dir = look.Normalized();
        var at = eye + dir * distance;
        if (IsGlassCase(id))
        {
            // von oben oder schräg durch das Glas bis auf den Stoff, sonst bis zur Scheibe gegenüber
            double Leave(double a, double d) => d > 1e-6 ? (1 - a) / d : d < -1e-6 ? a / -d : double.MaxValue;
            double down = at.Y - p.Y - (IsShowcase(id) ? ClothFront : TallCloth) / 16;
            if (down <= 0) return PlaceSpot.Of(at, p); // vor den Sockel geschaut: die Reihe, die dort am nächsten ist
            double far = System.Math.Min(Leave(at.X - p.X, dir.X), Leave(at.Z - p.Z, dir.Z));
            return PlaceSpot.Of(at + dir * System.Math.Max(0, System.Math.Min(far, dir.Y < -1e-4 ? down / -dir.Y : far)), p);
        }
        if (!IsShelf(id)) return PlaceSpot.Of(at, p);
        var (dx, dz) = Out(Modern.FacingOf(id), 0, 1); // von der Wand weg
        double depth = (at.X - p.X - 0.5) * dx + (at.Z - p.Z - 0.5) * dz - (GoodsDepth / 16 - 0.5), speed = dir.X * dx + dir.Z * dz;
        if (speed < -1e-4 && depth > 0)
        {
            var deep = at + dir * (depth / -speed);
            at = new Vec3d(deep.X, at.Y, deep.Z); // die Höhe zählt vorn: Dort geht der Blick zwischen die Böden
        }
        return PlaceSpot.Of(at, p);
    }

    /// <summary>Welchen Platz der Punkt meint. An der Werkzeugwand kommt es darauf an, was dort hängt und in der Hand ist: Ein Schild braucht ein Viertel der Wand.</summary>
    public static int PlaceAt(ushort id, PlaceSpot spot, IReadOnlyList<ItemStack>? there = null, ushort held = 0)
    {
        var (x, z) = In(Facing(id), spot.X + 0.5, spot.Z + 0.5);
        if (IsGlassCase(id)) return (z < 8 ? 0 : 2) + (x < 8 ? 0 : 1);
        if (IsToolWall(id))
        {
            int half = x < 8 ? 0 : 2;
            if (IsShield(held) || there is not null && ByQuarter(there, half)) return half + (spot.Y >= 8 ? 0 : 1);
            if (spot.Y >= 12) return half; // so hoch reicht nur der Kopf des linken
            return half + (x - half * 4 >= (spot.Y >= 7 ? 3 : 4) ? 1 : 0); // darunter Stiel neben Stiel, der Kopf des rechten ragt nach links
        }
        int column = System.Math.Clamp((int)(x * PlacesPerBoard / 16), 0, PlacesPerBoard - 1);
        return column + (spot.Y >= HighBoard - 1.1f ? 0 : PlacesPerBoard);
    }

    private static bool IsShield(ushort item) => ItemRegistry.Shield(item) is not null;

    /// <summary>Teilen sich die beiden Plätze dieser Hälfte der Werkzeugwand (0 oder 2) sie in oben und unten, weil dort ein Schild hängt?</summary>
    public static bool ByQuarter(IReadOnlyList<ItemStack> there, int half) => IsShield(there[half].Id) || IsShield(there[half + 1].Id);

    /// <summary>Darf das hier stehen? Regal und Vitrine nehmen alles außer den Ablagen selbst, die Werkzeugwand Werkzeug, Waffen, Schilde und Angeln.</summary>
    public static bool Fits(ContainerKind kind, ushort item) => item != 0 && kind switch
    {
        ContainerKind.Shelf or ContainerKind.Showcase => !IsOwnItem(item),
        ContainerKind.ToolWall => ItemRegistry.Tool(item) is { Kind: not (ToolKind.None or ToolKind.Mold or ToolKind.Pan) } || IsShield(item)
            || Hunting.IsRanged(item) && !Content.Thrown.ThrownItems.IsThrowable(item) || Angling.RodOf(item) is not null,
        _ => false,
    };

    private static bool IsOwnItem(ushort item) => Modern.GroupOf(item) == ModernGroup.Shelves || Content.JoineryIds.IsTallCase(item);

    /// <summary>So viele kleine Stücke passen auf einen Platz im Regal, gestapelt oder nebeneinander.</summary>
    public const int SmallGoods = 4;

    /// <summary>
    /// So viele Stück stehen auf einem Platz: Blöcke, Geschirr und Einzelstücke für sich, ebenso jeder Falter (er steht als Präparat mit offenen
    /// Flügeln, nicht als Stapel), Kleines sonst als Stapel.
    /// </summary>
    public static int PerPlace(ContainerKind kind, ushort item) =>
        kind != ContainerKind.Shelf || BlockRegistry.Exists(item) || ItemRegistry.MaxStack(item) == 1 || IsWare(item) || GrowBags.Is(item)
            || Entities.Butterflies.SpeciesOf(item) is not null ? 1 : Content.PreserveIds.IsJar(item) ? 2 : SmallGoods; // zwei Einmachgläser hintereinander

    /// <summary>Geschirr, voll oder leer: Töpfe, Schalen, Becher und Eimer.</summary>
    private static bool IsWare(ushort item) =>
        FireRules.GroundLayout(item).Spots > 0 && FireRules.GroundLayout(item).PerSpot == 1 || Barrels.IsBucket(item) || Drinks.ByCup(item) is not null;

    /// <summary>Zustand beim Anschauen, leer, wenn es nichts zu sagen gibt.</summary>
    public static string Info(IBlockAccess world, BlockPos pos, ushort id) => "";

    // ---------------- Setzen ----------------

    /// <summary>Was in einem offenen Schrank zu sehen ist: die ersten Stapel auf seinen zwei Böden.</summary>
    public static ItemStack[] Seen(IEnumerable<ItemStack> slots) => [.. slots.Where(s => !s.IsEmpty).Take(CupboardShown)];

    /// <summary>
    /// Kennung beim Setzen; null, wenn es hier nicht hält. An der angeklickten Wand hängt ein Regal, auf dem Boden steht es mit dem Rücken vom
    /// Spieler weg. Neben oder über ein gleiches gesetzt richtet es sich nach ihm. Die Werkzeugwand hängt immer.
    /// </summary>
    /// <param name="look">Blickrichtung (0–3).</param>
    /// <param name="face">Angeklickte Seite des Nachbarn (<see cref="PowerNet.Dirs"/>), 255 = unbekannt.</param>
    /// <param name="yaw">Genaue Blickrichtung, danach richtet sich das Schild auf dem Pfosten.</param>
    public static ushort? PlaceShelf(IBlockAccess world, BlockPos pos, ushort item, int look, int face, double yaw = 0)
    {
        bool Wall(int f) => Cables.Carries(world, PowerNet.Step(pos, PowerNet.FacingDir(f)), side: true);
        ushort Hanging(int f) => (ushort)(item + (f & 3));
        ushort Standing(int f) => (ushort)(item + (IsShelf(item) ? 4 : 0) + (f & 3));
        bool stands = !IsShelf(item) && !IsToolWall(item) && !IsSign(item);
        if (face is >= 0 and < 6)
        {
            var q = PowerNet.Step(pos, PowerNet.Opposite(face));
            ushort beside = world.GetBlock(q.X, q.Y, q.Z);
            if (Is(beside) && !IsSign(beside) && Modern.ItemOf(beside) == item)
            {
                int f = Modern.FacingOf(beside);
                if (stands || IsStanding(beside)) return Standing(f);
                return Wall(f) ? Hanging(f) : null;
            }
        }
        int clicked = face switch { 0 => 3, 1 => 1, 4 => 0, 5 => 2, _ => -1 };
        if (!stands && clicked >= 0 && Wall(clicked)) return Hanging(clicked);
        if (IsToolWall(item)) return Wall(look) ? Hanging(look) : null;
        if (IsSign(item)) return Cables.Carries(world, PowerNet.Step(pos, 3), side: false) ? Signs.Post(yaw) : null;
        return Standing(look);
    }

    /// <summary>
    /// Mit dem gleichen Stück in der Hand auf ein Möbel geklickt, das weiterwächst: wohin das neue kommt (links, rechts oder oben, je nachdem,
    /// welchem Rand der Blick am nächsten ist) und welche Seite des alten es berührt. Null, wenn dort überall schon etwas steht.
    /// </summary>
    public static (BlockPos Pos, int Face)? Grow(IBlockAccess world, BlockPos p, ushort id, PlaceSpot spot)
    {
        var (x, _) = In(Modern.FacingOf(id), spot.X + 0.5, spot.Z + 0.5);
        var (lx, lz) = Out(Modern.FacingOf(id), -1, 0);
        (double Far, int X, int Y, int Z)[] sides = [(x, lx, 0, lz), (16 - x, -lx, 0, -lz), (15.5 - spot.Y, 0, 1, 0)];
        foreach (var (_, dx, dy, dz) in sides.Take(IsShowcase(id) ? 2 : 3).OrderBy(s => s.Far)) // auf dem Glas steht keine zweite Vitrine
        {
            var q = p.Offset(dx, dy, dz);
            if (BlockRegistry.Get(world.GetBlock(q.X, q.Y, q.Z)).Replaceable) return (q, StorageParts.FaceOf(dx, dy, dz));
        }
        return null;
    }
}

using Selfcraft.Core.Content;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    /// <summary>Bauteile: Treppen, Halbblöcke und Schornsteine je Baustoff, weit hinter den Gruppen, damit beide unabhängig wachsen.</summary>
    public const ushort ShapesFrom = ModernFrom + ModernGroupLimit * ModernGroupSize;

    /// <summary>Zweiter Formenbereich für die Baustoffe ab <see cref="Shapes.FirstCount"/> (der erste fasst nur 64).</summary>
    public const ushort Shapes2From = 36000, Shapes2End = Shapes2From + Shapes.MoreLimit * Shapes.PerMaterial;
}

/// <summary>
/// Bauen und Einrichten: Treppen, Halbblöcke und Schornsteine. Je Baustoff (<see cref="Materials"/>) <see cref="PerMaterial"/> Kennungen: 0–7 Treppe
/// (Richtung, in die sie ansteigt, + 4 kopfüber), 8–13 Halbblock (unten, oben, an der Nord-, Ost-, Süd-, Westseite), 14 Schornstein (nur
/// gemauerte und steinerne Baustoffe, <see cref="TakesChimney"/>), 15 frei. Ecken der Treppen (<see cref="Mask"/>) und der Kranz des
/// Schornsteins entstehen aus den Nachbarn und stehen nicht in der Kennung. Der erste Bereich (<see cref="BlockIds.ShapesFrom"/>) ist fast voll;
/// weitere Baustoffe stehen in <see cref="More"/> ab <see cref="BlockIds.Shapes2From"/>. Sie haben keine Schornsteine.
/// </summary>
public static class Shapes
{
    public const int PerMaterial = 16, MaterialLimit = 64, MoreLimit = 96, ThirdLimit = 32, Stairs = 0, Slabs = 8, SlabStates = 6, Chimneys = 14;

    /// <summary>Baustoffe des ersten Bereichs und wie sie im Namen heißen („Treppe aus …“). Nur hinten anfügen: die Reihenfolge legt Kennungen fest.</summary>
    private static readonly (ushort Block, string Name)[] First =
    [
        (BlockIds.Planks, "Eichenholz"), (BlockIds.BirchPlanks, "Birkenholz"), (BlockIds.PinePlanks, "Kiefernholz"), (BlockIds.MaplePlanks, "Ahornholz"),
        (BlockIds.LarchPlanks, "Lärchenholz"), (BlockIds.WalnutPlanks, "Walnussholz"), (BlockIds.AcaciaPlanks, "Akazienholz"),
        (BlockIds.BaldCypressPlanks, "Sumpfzypressenholz"), (BlockIds.RedwoodPlanks, "Mammutbaumholz"), (BlockIds.KapokPlanks, "Kapokholz"),
        (BlockIds.EbonyPlanks, "Ebenholz"), (BlockIds.PurpleheartPlanks, "Purpurherzholz"),
        (BlockIds.DryStoneWall, "Trockenmauerwerk"), (BlockIds.MudBrick, "Lehmziegeln"), (BlockIds.MudBrickDark, "dunklen Lehmziegeln"),
        (BlockIds.BrickWall, "Ziegeln"), (BlockIds.FireBrickWall, "Feuerziegeln"), (BlockIds.SlagBrick, "Schlackenstein"),
        (Masonry.Ashlar0, "Steinquadern"), (Masonry.Ashlar0 + 2, "Granitquadern"), (Masonry.Ashlar0 + 4, "Kalksteinquadern"),
        (Masonry.Ashlar0 + 6, "Sandsteinquadern"), (Masonry.Ashlar0 + 8, "Schieferquadern"), (Masonry.Ashlar0 + 10, "Basaltquadern"),
        (Masonry.Polished0, "poliertem Stein"), (Masonry.Polished0 + 2, "poliertem Granit"), (Masonry.Polished0 + 4, "poliertem Kalkstein"),
        (Masonry.Polished0 + 6, "poliertem Sandstein"), (Masonry.Polished0 + 8, "poliertem Schiefer"), (Masonry.Polished0 + 10, "poliertem Basalt"),
        (Rocks.Ashlar0, "Gneisquadern"), (Rocks.Ashlar0 + 2, "Marmorquadern"), (Rocks.Ashlar0 + 4, "Andesitquadern"),
        (Rocks.Ashlar0 + 6, "Kreidequadern"), (Rocks.Ashlar0 + 8, "Konglomeratquadern"), (Rocks.Ashlar0 + 10, "Tonsteinquadern"),
        (Rocks.Polished0, "poliertem Gneis"), (Rocks.Polished0 + 2, "poliertem Marmor"), (Rocks.Polished0 + 4, "poliertem Andesit"),
        (Rocks.Polished0 + 6, "polierter Kreide"), (Rocks.Polished0 + 8, "poliertem Konglomerat"), (Rocks.Polished0 + 10, "poliertem Tonstein"),
        (BlockIds.StainlessWall, "Edelstahl"),
        (Earthen.Packed, "verdichteter Erde"), (Earthen.PackedLight, "heller verdichteter Erde"), (Earthen.Rammed0, "gestampfter Erde"),
        (Earthen.RammedLight0, "heller gestampfter Erde"), (Earthen.LimeEarth, "Kalkerde"), (BlockIds.Cob, "Stampflehm"),
        (Paths.Stone, "Steinweg"), // Paket Weather
        (StoneRocks.Ashlar0, "Travertinquadern"), (StoneRocks.Ashlar0 + 2, "Tuffquadern"), // Bauen und Deko
        (StoneRocks.Polished0, "poliertem Travertin"), (StoneRocks.Polished0 + 2, "poliertem Tuff"),
        // Farbige Ziegelmauern (Paket Erze) ohne den Klinker, der wie in Vintage Story keine Treppen hat
        (OreIds.BrickWall0, "cremefarbenen Ziegeln"), (OreIds.BrickWall0 + 1, "grauen Ziegeln"), (OreIds.BrickWall0 + 2, "schwarzen Ziegeln"),
        (OreIds.BrickWall0 + 4, "hellbraunen Ziegeln"), (OreIds.BrickWall0 + 5, "orangen Ziegeln"), (OreIds.BrickWall0 + 6, "braunen Ziegeln"),
    ];

    /// <summary>
    /// Baustoffe des zweiten Bereichs: die Schindelblöcke (<see cref="Shingles"/>), der Bruchstein jedes Gesteins (Paket Masonry) und die Gläser,
    /// aus denen es nur Halbblöcke gibt (<see cref="HasStairs"/>), dahinter die weiteren Baustoffe. Nur hinten anfügen.
    /// </summary>
    private static readonly (ushort Block, string Name)[] More =
    [
        .. Enumerable.Range(0, Shingles.Count).Select(k => (Shingles.Block(k), Shingles.Of(k))),
        .. StoneWalls.CobbleRocks.Where(r => r != StoneWalls.Shale).Select(r => (StoneWalls.Cobble(r), StoneWalls.CobbleOf(r))),
        (Glazing.Block, "Glas"), (GlazeIds.QuartzGlass, "Quarzglas"), (GlazeIds.RoseGlass, "Rosenquarzglas"), (GlazeIds.SmokyGlass, "Rauchquarzglas"),
        (GlazeIds.GreenGlass, "grünem Glas"), (GlazeIds.VioletGlass, "violettem Glas"), (GlazeIds.BlueGlass, "blauem Glas"), (GlazeIds.RedGlass, "rotem Glas"),
        (GlazeIds.YellowGlass, "gelbem Glas"), (GlazeIds.BrownGlass, "braunem Glas"),
        // Weitere Baustoffe (MoreBlocks): Schieferton, Quader und Platten der übrigen Gesteine, Fliesen (nur Halbblöcke)
        (StoneWalls.Cobble(StoneWalls.Shale), StoneWalls.CobbleOf(StoneWalls.Shale)),
        (MoreRocks.Ashlar(0), "Hornsteinquadern"), (MoreRocks.Ashlar(1), "Phyllitquadern"), (MoreRocks.Ashlar(2), "Peridotitquadern"),
        (MoreRocks.Ashlar(3), "Bauxitquadern"), (MoreRocks.Ashlar(4), "Suevitquadern"), (MoreRocks.Ashlar(5), "Schiefertonquadern"),
        .. Enumerable.Range(0, MoreRocks.Polishes).Select(i => (MoreRocks.Polished(i), "poliertem " + MoreRocks.Of(i))),
        .. MoreTiles.Blocks.Select((b, k) => (b, MoreTiles.Of(k))),
        .. MoreWoods.OldPlanks, // alte und verbrannte Bretter
        .. Content.BrickPatterns.ShapeStuffs, // Läufer- und Binderverband (Paket Handcraft)
    ];

    /// <summary>Baustoffe des dritten Bereichs (<see cref="GardenIds.ShapesFrom"/>, Platz für <see cref="ThirdLimit"/>): Beton glatt und mit Schalungsfugen, Asphalt. Nur hinten anfügen.</summary>
    private static readonly (ushort Block, string Name)[] Third =
    [
        .. Enumerable.Range(0, GardenIds.Hues).Select(h => ((ushort)(GardenIds.Smooth + h), Dyed(h, "Beton"))),
        .. Enumerable.Range(0, GardenIds.Hues).Select(h => ((ushort)(GardenIds.Boarded + h), Dyed(h, "Schalungsbeton"))),
        (GardenIds.Asphalt, "Asphalt"),
    ];

    /// <summary>„Beton“, „rotem Beton“.</summary>
    private static string Dyed(int hue, string noun) => hue == 0 ? noun : Dyes.Adjective((Dye)(hue - 1)).ToLowerInvariant() + "em " + noun;

    /// <summary>Alle Baustoffe: erst <see cref="First"/>, dann <see cref="More"/> und <see cref="Third"/>.</summary>
    public static readonly (ushort Block, string Name)[] Materials = [.. First, .. More, .. Third];

    /// <summary>Ab dieser Stelle der Liste steht der dritte Bereich.</summary>
    public static int ThirdFrom => First.Length + More.Length;

    /// <summary>So viele Baustoffe stehen im ersten Bereich.</summary>
    public static int FirstCount => First.Length;

    /// <summary>Welche Stellen (Baustoff · <see cref="PerMaterial"/> + Zustand) es gibt.</summary>
    private static readonly bool[] Known = [.. Materials.SelectMany((m, i) => Enumerable.Range(0, PerMaterial)
        .Select(s => s < Slabs ? HasStairs(m.Block) : s < Slabs + SlabStates || s == Chimneys && i < First.Length && TakesChimney(m.Block)))];

    /// <summary>Kennung zur Stelle (Baustoff · <see cref="PerMaterial"/> + Zustand), in seinem der beiden Bereiche.</summary>
    private static ushort Id(int material, int state) => (ushort)(material < First.Length
        ? BlockIds.ShapesFrom + material * PerMaterial + state
        : material < First.Length + More.Length ? BlockIds.Shapes2From + (material - First.Length) * PerMaterial + state
        : GardenIds.ShapesFrom + (material - First.Length - More.Length) * PerMaterial + state);

    /// <summary>Stelle zur Kennung; −1: in keinem der Formenbereiche.</summary>
    private static int Index(ushort id) =>
        id >= GardenIds.ShapesFrom ? id < GardenIds.ShapesEnd ? (First.Length + More.Length) * PerMaterial + id - GardenIds.ShapesFrom : -1
        : id >= BlockIds.Shapes2From + More.Length * PerMaterial ? -1
        : id >= BlockIds.Shapes2From ? id < BlockIds.Shapes2End ? First.Length * PerMaterial + id - BlockIds.Shapes2From : -1
        : id >= BlockIds.ShapesFrom && id < BlockIds.ShapesFrom + First.Length * PerMaterial ? id - BlockIds.ShapesFrom : -1;

    public static bool Is(ushort id) => Index(id) is >= 0 and var i && i < Known.Length && Known[i];

    /// <summary>Alle Bauteile beider Bereiche.</summary>
    public static IEnumerable<ushort> Ids => Enumerable.Range(0, Materials.Length * PerMaterial).Where(i => Known[i]).Select(i => Id(i / PerMaterial, i % PerMaterial));

    /// <summary>
    /// Gibt es aus dem Baustoff einen Schornstein? Aus allem Gemauerten und aus Stein; Holz brennt, und Blech ist keine Mauer. Die Baustoffe des
    /// zweiten Bereichs haben keinen.
    /// </summary>
    public static bool TakesChimney(ushort block) =>
        !Trees.IsPlanks(block) && block != BlockIds.StainlessWall && block != Paths.Stone && !More.Any(m => m.Block == block) && !Third.Any(m => m.Block == block);

    /// <summary>Ein Glasblock: daraus gibt es nur Halbblöcke, die man wie Glas sieht und die kein Licht abhalten.</summary>
    public static bool IsGlassMaterial(ushort block) => block == Glazing.Block || GlazeIds.IsGlass(block);

    /// <summary>Gibt es aus dem Baustoff Treppen? Aus Glas und Fliesen nicht.</summary>
    public static bool HasStairs(ushort block) => !IsGlassMaterial(block) && !MoreTiles.IsBlock(block);

    public static bool IsGlassSlab(ushort id) => IsSlab(id) && IsGlassMaterial(MaterialOf(id));

    /// <summary>
    /// Welche Seiten eines Glashalbblocks man nicht sieht (Bits wie <see cref="Meshing.Models.ConnectMask"/>: +X, −X, +Y, −Y, +Z, −Z): an seinem
    /// gleichen Nachbarn in derselben Lage, und am Blockrand an einem vollen Block.
    /// </summary>
    public static int GlassMask(ushort id, Func<int, int, int, ushort> near)
    {
        int side = SideOf(id), mask = 0;
        ReadOnlySpan<(int X, int Y, int Z)> dirs = [(1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1)];
        // Die große Fläche am Blockrand: unten, oben, Norden, Osten, Süden, Westen; ihr Gegenstück liegt in der Mitte
        int outer = side switch { 0 => 3, 1 => 2, 2 => 5, 3 => 0, 4 => 4, _ => 1 };
        for (int s = 0; s < 6; s++)
        {
            if (s == (outer ^ 1)) continue;
            var n = near(dirs[s].X, dirs[s].Y, dirs[s].Z);
            if (BlockRegistry.IsOpaque(n) || n == id && s != outer) mask |= 1 << s;
        }
        return mask;
    }

    private static int State(ushort id) => Index(id) % PerMaterial;

    public static bool IsStair(ushort id) => Is(id) && State(id) < Slabs;
    public static bool IsSlab(ushort id) => Is(id) && State(id) is >= Slabs and < Slabs + SlabStates;

    /// <summary>Schornsteinblock: außen ein voller Block, innen ein Zug von unten nach oben (<see cref="Flues"/>).</summary>
    public static bool IsChimney(ushort id) => Is(id) && State(id) == Chimneys;

    /// <summary>Der volle Block, aus dem das Bauteil ist.</summary>
    public static ushort MaterialOf(ushort id) => Materials[Index(id) / PerMaterial].Block;

    /// <summary>Dasselbe Bauteil in derselben Lage aus einem anderen Baustoff der Liste; er muss es auch geben (<see cref="TakesChimney"/>).</summary>
    public static ushort Of(ushort id, ushort block) => Id(System.Array.FindIndex(Materials, m => m.Block == block), State(id));

    /// <summary>Treppe aus dem Baustoff an dieser Stelle der Liste.</summary>
    public static ushort Stair(int material, int facing = 0, bool upsideDown = false) => Id(material, Stairs + (facing & 3) + (upsideDown ? 4 : 0));

    /// <summary>Halbblock: 0 unten, 1 oben, 2–5 aufrecht an der Nord-, Ost-, Süd-, Westseite.</summary>
    public static ushort Slab(int material, int side = 0) => Id(material, Slabs + side);

    /// <summary>Schornstein aus dem Baustoff an dieser Stelle der Liste (nur wo <see cref="TakesChimney"/>).</summary>
    public static ushort Chimney(int material) => Id(material, Chimneys);

    /// <summary>Stellen der Liste, aus deren Baustoff es Schornsteine gibt.</summary>
    public static readonly int[] ChimneyMaterials = [.. Enumerable.Range(0, Materials.Length).Where(m => TakesChimney(Materials[m].Block))];

    public static int Facing(ushort stair) => State(stair) & 3;
    public static bool UpsideDown(ushort stair) => (State(stair) & 4) != 0;
    public static int SideOf(ushort slab) => State(slab) - Slabs;

    /// <summary>Der Gegenstand zum Block: die Treppe nach Norden, der untere Halbblock desselben Baustoffs oder der Schornstein selbst.</summary>
    public static ushort ItemOf(ushort id) => (ushort)(id - (IsStair(id) ? State(id) : IsSlab(id) ? SideOf(id) : 0));

    // ---------------- Form ----------------
    //
    // Jedes Bauteil besteht aus Achteln (Würfeln von einem halben Block). Achtel (hx, hy, hz) steht im Bit hx + 2·hy + 4·hz. Bild, Körper,
    // Blick, Licht und Halt fragen alle dieselben Achtel, darum passen sie immer zusammen. Der Schornstein füllt alle acht; seinen Zug, enger als
    // ein Achtel, kennen nur das Bild (ChunkMesher.Chimneys.cs) und die Regel für den Rauch (Flues). Oben und unten hat er darum keine ganze Fläche.

    /// <summary>Ecken einer Treppe (<see cref="Mask"/>): gerade, Außenecke (nur ein Viertel hoch) oder Innenecke (drei Viertel hoch) nach links oder rechts.</summary>
    public const int Straight = 0, OuterLeft = 1, OuterRight = 2, InnerLeft = 3, InnerRight = 4, Corners = 5;

    /// <summary>
    /// Welche Ecke eine Treppe zwischen ihren Nachbarn bildet (für Bild, Körper und Blick); <paramref name="near"/> liest Nachbarn.
    /// Steht vor ihrer hohen Seite eine Treppe quer dazu, wird sie zur Außenecke, steht eine quer vor ihrer niedrigen Seite, zur Innenecke.
    /// Geht die Treppe zu der Seite, an der die Ecke abbräche, gerade weiter, bleibt sie gerade. Der Baustoff ist dabei gleich, kopfüber
    /// zählt nur kopfüber.
    /// </summary>
    public static int Mask(ushort id, Func<int, int, int, ushort> near)
    {
        if (!IsStair(id)) return Straight;
        int facing = Facing(id);
        bool up = UpsideDown(id);
        var (dx, dz) = Facings.Dir(facing);
        if (Across(near(dx, 0, dz)) is { } front && !Same(front + 2)) return front == (facing + 1 & 3) ? OuterRight : OuterLeft;
        if (Across(near(-dx, 0, -dz)) is { } back && !Same(back)) return back == (facing + 1 & 3) ? InnerRight : InnerLeft;
        return Straight;

        int? Across(ushort n) => IsStair(n) && UpsideDown(n) == up && ((Facing(n) ^ facing) & 1) != 0 ? Facing(n) : null;
        bool Same(int side)
        {
            var (sx, sz) = Facings.Dir(side);
            return near(sx, 0, sz) is var n && IsStair(n) && UpsideDown(n) == up && Facing(n) == facing;
        }
    }

    /// <summary>Gefüllte Achtel des Bauteils; <paramref name="mask"/> ist die Ecke der Treppe (<see cref="Mask"/>).</summary>
    public static int Octants(ushort id, int mask = Straight)
    {
        if (IsChimney(id)) return 255;
        int octants = 0;
        bool stair = IsStair(id);
        for (int o = 0; o < 8; o++)
        {
            int hx = o & 1, hy = o >> 1 & 1, hz = o >> 2;
            bool filled;
            if (stair)
            {
                int facing = Facing(id);
                bool front = On(facing), side = mask != Straight && On(facing + (mask is OuterRight or InnerRight ? 1 : 3));
                filled = hy == (UpsideDown(id) ? 1 : 0)
                         || (mask is OuterLeft or OuterRight ? front && side : front || side);
            }
            else filled = SideOf(id) switch { 0 => hy == 0, 1 => hy == 1, var s => On(s - 2) };
            if (filled) octants |= 1 << o;

            bool On(int side) => (side & 3) switch { 0 => hz == 0, 1 => hx == 1, 2 => hz == 1, _ => hx == 0 };
        }
        return octants;
    }

    /// <summary>Gefüllte Achtel des Bauteils an dieser Stelle der Welt, mit der Ecke aus seinen Nachbarn.</summary>
    public static int Octants(IBlockAccess world, BlockPos p, ushort id) =>
        Octants(id, IsStair(id) ? Mask(id, (dx, dy, dz) => world.GetBlock(p.X + dx, p.Y + dy, p.Z + dz)) : Straight);

    // Seiten in der Reihenfolge von Chiseled.FaceUp … FaceNegZ und ChunkMesher.Faces: oben, unten, +X, −X, +Z, −Z.
    // Je Seite die vier Achtel, die an ihr liegen; das Viertel ist (erste + 2 · zweite der beiden anderen Achsen), auf beiden Seiten einer Grenze gleich.
    private static readonly int[][] FaceOctants = [[2, 3, 6, 7], [0, 1, 4, 5], [1, 3, 5, 7], [0, 2, 4, 6], [4, 5, 6, 7], [0, 1, 2, 3]];

    /// <summary>Welche Viertel der Seite <paramref name="face"/> gefüllt sind (vier Bits).</summary>
    public static int FaceQuarters(int octants, int face)
    {
        int quarters = 0;
        for (int q = 0; q < 4; q++)
            if ((octants >> FaceOctants[face][q] & 1) != 0) quarters |= 1 << q;
        return quarters;
    }

    /// <summary>Offene Viertel aller sechs Seiten, vier Bits je Seite: dort geht Licht hindurch (<see cref="LightRegion"/>).</summary>
    public static int Gaps(int octants) => GapTable[octants];

    private static readonly int[] GapTable = [.. Enumerable.Range(0, 256).Select(octants =>
        Enumerable.Range(0, 6).Aggregate(0, (gaps, f) => gaps | (15 & ~FaceQuarters(octants, f)) << 4 * f))];

    /// <summary>
    /// Hat das Bauteil nach <paramref name="dir"/> (<see cref="PowerNet.Dirs"/>) hin eine ganze, ebene Fläche? Dann hält daran, was sonst
    /// einen vollen Block braucht: Fackel, Leiter, Lampe, Kabel.
    /// </summary>
    public static bool FaceFull(IBlockAccess world, BlockPos p, ushort id, int dir) =>
        IsChimney(id) ? dir is not (2 or 3) : FaceQuarters(Octants(world, p, id), FaceOf(dir)) == 15;

    /// <summary>Wie oben, wenn nur die Kennung bekannt ist: Eine Treppe zählt als gerade.</summary>
    public static bool FaceFull(ushort id, int dir) => Is(id) && (IsChimney(id) ? dir is not (2 or 3) : FaceQuarters(Octants(id), FaceOf(dir)) == 15);

    /// <summary>Nummer der Seite in <see cref="Gaps"/> zur Richtung <see cref="PowerNet.Dirs"/>.</summary>
    public static int FaceOf(int dir) => dir switch { 0 => 2, 1 => 3, 2 => 0, 3 => 1, _ => dir };

    /// <summary>Offene Viertel nach <paramref name="dir"/> (<see cref="PowerNet.Dirs"/>) hin; bei jedem anderen Block alle vier.</summary>
    public static int GapTo(IBlockAccess world, BlockPos p, ushort id, int dir) => Is(id) ? Gaps(Octants(world, p, id)) >> 4 * FaceOf(dir) & 15 : 15;

    /// <summary>Liegt der Punkt im Körper eines Bauteils?</summary>
    public static bool FilledAt(IBlockAccess world, Vec3d at)
    {
        var p = at.ToBlockPos();
        ushort id = world.GetBlock(p.X, p.Y, p.Z);
        return Is(id) && (Octants(world, p, id) >> ((at.X - p.X >= 0.5 ? 1 : 0) + (at.Y - p.Y >= 0.5 ? 2 : 0) + (at.Z - p.Z >= 0.5 ? 4 : 0)) & 1) != 0;
    }

    /// <summary>Kästen für Körper und Blick (<see cref="Bodies.Boxes"/>).</summary>
    public static IReadOnlyList<GateBox> Boxes(IBlockAccess world, BlockPos p, ushort id) => BoxesOf(Octants(world, p, id));

    /// <summary>Die gefüllten Achtel als möglichst wenige Kästen, die sich nicht überschneiden.</summary>
    public static IReadOnlyList<GateBox> BoxesOf(int octants) => BoxTable[octants] ??= Boxed(octants);

    private static readonly IReadOnlyList<GateBox>?[] BoxTable = new IReadOnlyList<GateBox>?[256];

    private static List<GateBox> Boxed(int octants)
    {
        // Je Achse: untere Hälfte, obere Hälfte, beide; der jeweils größte Kasten, der noch ganz hineinpasst
        (int From, int To)[] spans = [(0, 1), (1, 2), (0, 2)];
        var fits = new List<(int Bits, GateBox Box)>();
        foreach (var (y0, y1) in spans)
        foreach (var (z0, z1) in spans)
        foreach (var (x0, x1) in spans)
        {
            int bits = 0;
            for (int o = 0; o < 8; o++)
                if ((o & 1) >= x0 && (o & 1) < x1 && (o >> 1 & 1) >= y0 && (o >> 1 & 1) < y1 && o >> 2 >= z0 && o >> 2 < z1) bits |= 1 << o;
            fits.Add((bits, new GateBox((byte)(x0 * 8), (byte)(y0 * 8), (byte)(z0 * 8), (byte)(x1 * 8), (byte)(y1 * 8), (byte)(z1 * 8))));
        }
        var boxes = new List<GateBox>();
        foreach (var (bits, box) in fits.OrderByDescending(f => System.Numerics.BitOperations.PopCount((uint)f.Bits)))
        {
            if ((octants & bits) != bits) continue;
            boxes.Add(box);
            octants &= ~bits;
        }
        return boxes;
    }

    // ---------------- Setzen ----------------

    /// <summary>Welche Kennung das Bauteil beim Setzen bekommt: <see cref="PlacedStair"/>, <see cref="PlacedSlab"/>; ein Schornstein steht immer gleich.</summary>
    public static ushort Placed(ushort item, int look, int face, PlaceSpot spot, bool sneaking, ushort against = BlockIds.Air) =>
        IsStair(item) ? PlacedStair(item, look, face, spot) : IsSlab(item) ? PlacedSlab(item, face, spot, sneaking, against) : item;

    /// <summary>Wie <see cref="Placed"/> für die Stelle <paramref name="p"/>; den angeklickten Block liest es aus der Welt. So rechnen Spiel und Server.</summary>
    public static ushort PlacedAt(IBlockAccess world, BlockPos p, ushort item, int look, int face, PlaceSpot spot, bool sneaking)
    {
        if (!sneaking || face >= PowerNet.Dirs.Length) return Placed(item, look, face, spot, sneaking);
        var (dx, dy, dz) = PowerNet.Dirs[face];
        return Placed(item, look, face, spot, sneaking, world.GetBlock(p.X - dx, p.Y - dy, p.Z - dz));
    }

    /// <summary>
    /// Lage der Treppe: sie steigt in Blickrichtung an, also vom Spieler weg. An einer Decke (<paramref name="face"/> 3) oder an der oberen
    /// Hälfte einer Seite sitzt sie kopfüber. <paramref name="face"/> ist die angeklickte Seite (<see cref="PowerNet.Dirs"/>).
    /// </summary>
    public static ushort PlacedStair(ushort item, int look, int face, PlaceSpot spot) =>
        (ushort)(ItemOf(item) + (look & 3) + (face == 3 || face is not 2 && face < 6 && spot.Y >= 8 ? 4 : 0));

    /// <summary>
    /// Lage des Halbblocks: auf einer Oberseite unten, an einer Decke oben, an einer Seite in der getroffenen Hälfte. Mit Umschalt
    /// (<paramref name="upright"/>) steht er aufrecht (<see cref="UprightSide"/>); <paramref name="against"/> ist der angeklickte Block.
    /// </summary>
    public static ushort PlacedSlab(ushort item, int face, PlaceSpot spot, bool upright, ushort against = BlockIds.Air) =>
        (ushort)(ItemOf(item) + (upright ? UprightSide(face, spot, against) : face switch { 2 => 0, 3 => 1, _ => face < 6 && spot.Y >= 8 ? 1 : 0 }));

    /// <summary>
    /// An welcher Seite (2–5) ein aufrechter Halbblock steht: an der angeklickten Wand; auf dem Boden, unter der Decke und in hohem Gras an der
    /// Blockkante, die dem getroffenen Punkt am nächsten liegt. An der schmalen Seite, oben oder unten an einem anderen aufrechten Halbblock geht es
    /// auf dessen Kante weiter, damit eine dünne Mauer in einer Flucht bleibt.
    /// </summary>
    private static int UprightSide(int face, PlaceSpot spot, ushort against)
    {
        if (IsSlab(against) && SideOf(against) is >= 2 and var edge && (face is 2 or 3 || face < 2 == edge is 2 or 4)) return edge;
        // Die angeklickte Seite zeigt vom Nachbarn weg; der Halbblock steht an der Wand, also gegenüber
        if (face is 0 or 1 or 4 or 5) return face switch { 0 => 5, 1 => 3, 4 => 2, _ => 4 };
        int west = spot.X, east = 15 - spot.X, north = spot.Z, south = 15 - spot.Z;
        return System.Math.Min(west, east) < System.Math.Min(north, south) ? west < east ? 5 : 3 : north < south ? 2 : 4;
    }

    /// <summary>Macht der Halbblock in der Hand diesen Halbblock voll? Nur mit demselben Baustoff.</summary>
    public static bool Completes(ushort placed, ushort held) => IsSlab(placed) && IsSlab(held) && ItemOf(placed) == ItemOf(held);

    /// <summary>
    /// Kommt der Halbblock in der Hand in den angeklickten Halbblock <paramref name="placed"/> selbst? Ja, wenn die innere Fläche getroffen
    /// ist, die in der Blockmitte liegt (<paramref name="face"/>: Richtung, in die sie zeigt).
    /// </summary>
    public static bool HitsInside(ushort placed, int face) => face == SideOf(placed) switch { 0 => 2, 1 => 3, 2 => 4, 3 => 1, 4 => 5, _ => 0 };

    /// <summary>
    /// Alle Blöcke des ersten Bereichs, mit Lücken, genau <see cref="MaterialLimit"/> · <see cref="PerMaterial"/> Stück. Baustoffe aus den
    /// Inhaltspaketen (<paramref name="content"/>) stehen noch nicht in <paramref name="defs"/>.
    /// </summary>
    internal static IEnumerable<BlockDef> Defs(IReadOnlyList<BlockDef> defs, IEnumerable<BlockDef> content, BlockDef gap) =>
        Defs(defs, content, gap, 0, First.Length, MaterialLimit);

    /// <summary>Wie oben für den zweiten Bereich, <see cref="MoreLimit"/> · <see cref="PerMaterial"/> Stück.</summary>
    internal static IEnumerable<BlockDef> MoreDefs(IReadOnlyList<BlockDef> defs, IEnumerable<BlockDef> content, BlockDef gap) =>
        Defs(defs, content, gap, First.Length, More.Length, MoreLimit);

    /// <summary>Ebenso für den dritten Bereich, <see cref="ThirdLimit"/> · <see cref="PerMaterial"/> Stück.</summary>
    internal static IEnumerable<BlockDef> ThirdDefs(IReadOnlyList<BlockDef> defs, IEnumerable<BlockDef> content, BlockDef gap) =>
        Defs(defs, content, gap, First.Length + More.Length, Third.Length, ThirdLimit);

    private static IEnumerable<BlockDef> Defs(IReadOnlyList<BlockDef> defs, IEnumerable<BlockDef> content, BlockDef gap, int first, int count, int limit)
    {
        var own = content.Where(d => Materials.Any(m => m.Block == d.Id)).ToDictionary(d => d.Id);
        for (int i = 0; i < limit * PerMaterial; i++)
        {
            int material = first + i / PerMaterial, state = i % PerMaterial;
            if (i / PerMaterial >= count || !Known[material * PerMaterial + state]) { yield return gap; continue; }
            ushort id = Id(material, state), block = Materials[material].Block;
            var def = own.GetValueOrDefault(block) ?? defs[block];
            string name = Materials[material].Name;
            if (state == Chimneys)
            {
                yield return new BlockDef(id, $"chimney_{def.Key}", "Schornstein aus " + name, RenderKind.Model, true, def.Hardness, id, def.TileTop, def.TileSide, def.TileBottom)
                {
                    Material = def.Material, NeedsTool = def.NeedsTool, MinTier = def.MinTier, ItemTile = def.TileSide, LightOpacity = 15,
                };
                continue;
            }
            bool glass = IsGlassMaterial(block);
            yield return new BlockDef(id, $"{(state < Slabs ? "stairs" : "slab")}_{def.Key}_{(state < Slabs ? state : state - Slabs)}",
                (state < Slabs ? "Treppe aus " : "Halbblock aus ") + name, state < Slabs || glass ? RenderKind.Pipe : RenderKind.Model, true, def.Hardness * 0.75f,
                (ushort)(id - (state < Slabs ? state : state - Slabs)), def.TileTop, def.TileSide, def.TileBottom)
            {
                Material = def.Material, NeedsTool = def.NeedsTool, MinTier = def.MinTier, ItemTile = def.TileSide,
                // Für das Himmelslicht von oben: was die ganze Breite zudeckt, hält es ab. Wie das Licht im Block selbst läuft, sagt Gaps
                LightOpacity = (byte)(state < Slabs + 2 && !glass ? 15 : 0),
            };
        }
    }
}

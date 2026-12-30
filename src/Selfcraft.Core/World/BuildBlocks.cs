using Selfcraft.Core.Content;
using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    /// <summary>
    /// Baublöcke nach Vintage Story, hinter dem zweiten Formenbereich: Schindeln (37600–37615), Ziegelverbände (37616–37663),
    /// Bleiglasfenster (37700–37723), verrostete Metallblöcke (37800–37815), weitere Viertelstämme und Kanthölzer (38000–38035) und die
    /// Eckstämme (38100–38195).
    /// </summary>
    public const ushort BuildFrom = 37600, ShingleFrom = BuildFrom, BrickCourseFrom = 37616, LeadedFrom = 37700, CorrodedFrom = 37800,
        QuarterFrom = 38000, CornerFrom = 38100;
}

/// <summary>Blöcke aus Dachschindeln: je Farbe der Dachziegel einer und einer aus Kupfer. Auch Baustoffe für Treppen und Halbblöcke.</summary>
public static class Shingles
{
    public const int Count = 9, Copper = 8;

    private static readonly (string Key, string Colour, string Of)[] Kinds =
    [
        ("red", "rot", "roten Tonschindeln"), ("black", "schwarz", "schwarzen Tonschindeln"), ("brown", "braun", "braunen Tonschindeln"),
        ("cream", "cremefarben", "cremefarbenen Tonschindeln"), ("fire", "Feuerton", "Feuertonschindeln"), ("gray", "grau", "grauen Tonschindeln"),
        ("orange", "orange", "orangen Tonschindeln"), ("tan", "hellbraun", "hellbraunen Tonschindeln"), ("copper", "Kupfer", "Kupferschindeln"),
    ];

    /// <summary>Block der Sorte <paramref name="k"/>: 0 rot, dann die Farben von <see cref="DecoRoofIds.Colored"/>, zuletzt Kupfer.</summary>
    public static ushort Block(int k) => (ushort)(BlockIds.ShingleFrom + k);

    public static bool Is(ushort id) => id >= BlockIds.ShingleFrom && id < BlockIds.ShingleFrom + Count;

    public static string Key(int k) => k == Copper ? "copper_shingles" : "shingle_block_" + Kinds[k].Key;

    public static string Name(int k) => k == Copper ? "Kupferschindeln" : $"Tonschindeln ({Kinds[k].Colour})";

    /// <summary>Wie der Baustoff nach „aus“ heißt („Treppe aus …“).</summary>
    public static string Of(int k) => Kinds[k].Of;

    /// <summary>Der gebrannte Dachziegel dieser Farbe (nicht für Kupfer).</summary>
    public static ushort Tile(int k) => k == 0 ? ItemIds.RoofTile : DecoRoofIds.Colored[k - 1];
}

/// <summary>Ziegelverbände (Vintage Story: brickcourse): Läufer, Grenadier und Kopf in acht Farben, Klinker nur als Läufer.</summary>
public static class BrickCourses
{
    public const int Running = 0, Soldier = 1, Header = 2, Bonds = 3, Colours = 8;

    private static readonly (string Key, string Colour)[] Kinds =
    [
        ("red", "rot"), ("cream", "cremefarben"), ("gray", "grau"), ("black", "schwarz"), ("clinker", "Klinker"), ("tan", "hellbraun"),
        ("orange", "orange"), ("brown", "braun"),
    ];

    private static readonly (string Key, string Name)[] BondNames = [("running", "Läuferschicht"), ("soldier", "Grenadierschicht"), ("header", "Kopfschicht")];

    /// <summary>Farbe der Klinker: dort gibt es nur den Läuferverband.</summary>
    public const int Clinker = 4;

    public static bool Exists(int colour, int bond) => colour != Clinker || bond == Running;

    public static ushort Block(int colour, int bond) => (ushort)(BlockIds.BrickCourseFrom + colour * Bonds + bond);

    public static bool Is(ushort id) => id >= BlockIds.BrickCourseFrom && id < BlockIds.BrickCourseFrom + Colours * Bonds && Exists(ColourOf(id), BondOf(id));

    public static int ColourOf(ushort id) => (id - BlockIds.BrickCourseFrom) / Bonds;

    public static int BondOf(ushort id) => (id - BlockIds.BrickCourseFrom) % Bonds;

    public static string Key(int colour, int bond) => $"brick_course_{BondNames[bond].Key}_{Kinds[colour].Key}";

    public static string Name(int colour, int bond) => $"{BondNames[bond].Name} ({Kinds[colour].Colour})";

    /// <summary>Die Ziegelmauer derselben Farbe.</summary>
    public static ushort Wall(int colour) => colour == 0 ? BlockIds.BrickWall : OreIds.BrickWall(colour - 1);
}

/// <summary>Bleiglasfenster: Scheiben in Bleiruten mit einem Rahmen aus einem der zwölf Hölzer, längs X oder längs Z.</summary>
public static class LeadedGlass
{
    public const int Woods = 12;

    /// <summary>Fenster des Holzes (Reihenfolge wie <see cref="Trees.AllPlanks"/>), Achse 0 längs X, 1 längs Z.</summary>
    public static ushort Block(int wood, int axis = 0) => (ushort)(BlockIds.LeadedFrom + wood * 2 + axis);

    public static bool Is(ushort id) => id >= BlockIds.LeadedFrom && id < BlockIds.LeadedFrom + Woods * 2;

    public static int WoodOf(ushort id) => (id - BlockIds.LeadedFrom) / 2;

    public static int AxisOf(ushort id) => (id - BlockIds.LeadedFrom) % 2;

    public static ushort ItemOf(ushort id) => (ushort)(id - AxisOf(id));
}

/// <summary>Verrostete Metallblöcke, die man nur in alten Gemäuern findet (Vintage Story: corroded metal blocks).</summary>
public static class Corroded
{
    public const int Count = 3, Plain = 0, Riveted = 1, Copper = 2;

    public static ushort Block(int k) => (ushort)(BlockIds.CorrodedFrom + k);

    public static bool Is(ushort id) => id >= BlockIds.CorrodedFrom && id < BlockIds.CorrodedFrom + Count;
}

/// <summary>Die Blöcke dieser Gruppen in der Reihenfolge der Kennungen, samt Kacheln (gemalt in TextureAtlas.BuildBlocks.cs).</summary>
public static class BuildBlocks
{
    // ---------------- Kacheln ----------------

    /// <summary>
    /// Kacheln der Gruppe: Schindeln, Ziegelverbände, Metall, das Bleiglas, dann für die weiteren Hölzer die Viertelstamm- und Kantholzseiten
    /// (senkrecht) und deren Stirnholz, und für alle Hölzer die liegende Fassung der Seiten.
    /// </summary>
    public const int TileShingle = 0, TileCourse = TileShingle + Shingles.Count, TileCorroded = TileCourse + BrickCourses.Colours * BrickCourses.Bonds,
        TileLead = TileCorroded + Corroded.Count, TileSide = TileLead + 1, TileEnd = TileSide + 6 * 2, TileLaid = TileEnd + 6 * 2,
        TileCount = TileLaid + 12 * 2;

    public static int Tile(int k) => BlockRegistry.TileBuild0 + k;

    public static bool IsGlassTile(int tile) => tile == Tile(TileLead);

    /// <summary>Seite (senkrecht gemasert) eines Viertelstamms (<paramref name="bare"/> 0) oder Kantholzes (1) des Holzes aus <see cref="TimberworkPack.Woods"/>.</summary>
    public static int SideTile(int wood, int bare)
    {
        int old = System.Array.IndexOf(TimberworkPack.TimberWoods, wood);
        return old >= 0 ? TimberworkPack.PackTile((bare == 0 ? TimberworkPack.TileBarkSide : TimberworkPack.TileSmoothSide) + old)
            : Tile(TileSide + System.Array.IndexOf(TimberworkPack.MoreTimberWoods, wood) * 2 + bare);
    }

    /// <summary>Stirnholz dazu.</summary>
    public static int EndTile(int wood, int bare)
    {
        if (wood >= WoodVariants.Aged) return WoodVariants.Tile(BlockRegistry.TileGateBoardEnd, wood); // alte Bretter: Stirnholz der Falltür
        int old = System.Array.IndexOf(TimberworkPack.TimberWoods, wood);
        return old >= 0 ? TimberworkPack.PackTile((bare == 0 ? TimberworkPack.TileBarkEnd : TimberworkPack.TileSmoothEnd) + old)
            : Tile(TileEnd + System.Array.IndexOf(TimberworkPack.MoreTimberWoods, wood) * 2 + bare);
    }

    /// <summary>Die Seite liegend gemasert, für die Eckstämme.</summary>
    public static int LaidTile(int wood, int bare) => Tile(TileLaid + wood * 2 + bare);

    public static int PlanksTile(int wood) => wood == 0 ? BlockRegistry.TilePlanks : wood >= WoodVariants.Aged ? JoineryPack.OldPlanksTile(wood - WoodVariants.Aged) : BlockRegistry.TilePlanks1 + wood - 1;

    // ---------------- Blöcke ----------------

    private static BlockDef Full(ushort id, string key, string name, int tile, float hardness, BlockMaterial material) =>
        new(id, key, name, RenderKind.Opaque, true, hardness, id, tile, tile, tile) { Material = material };

    internal static IEnumerable<BlockDef> Defs()
    {
        for (int k = 0; k < Shingles.Count; k++)
            yield return Full(Shingles.Block(k), Shingles.Key(k), Shingles.Name(k), Tile(TileShingle + k), k == Shingles.Copper ? 2.4f : 2.2f, BlockMaterial.Stone);
        for (int c = 0; c < BrickCourses.Colours; c++)
        for (int b = 0; b < BrickCourses.Bonds; b++)
            if (BrickCourses.Exists(c, b))
                yield return Full(BrickCourses.Block(c, b), BrickCourses.Key(c, b), BrickCourses.Name(c, b), Tile(TileCourse + c * BrickCourses.Bonds + b), 2.2f, BlockMaterial.Stone);
        for (int w = 0; w < LeadedGlass.Woods; w++)
        for (int axis = 0; axis < 2; axis++)
        {
            var wood = TimberworkPack.Woods[w];
            int planks = PlanksTile(w);
            yield return new BlockDef(LeadedGlass.Block(w, axis), $"leaded_window_{wood.Key}{(axis == 0 ? "" : "_z")}", "Bleiglasfenster aus " + wood.Name,
                RenderKind.Pipe, true, 0.6f, LeadedGlass.Block(w), planks, planks, planks) { Material = BlockMaterial.Wood, ItemTile = planks };
        }
        (string Key, string Name)[] metals =
            [("corroded_iron", "Rostiger Eisenblock"), ("corroded_riveted_iron", "Rostiger Nietenblock"), ("corroded_copper_sheet", "Grünspanblech")];
        for (int k = 0; k < Corroded.Count; k++)
            yield return Full(Corroded.Block(k), metals[k].Key, metals[k].Name, Tile(TileCorroded + k), 3.5f, BlockMaterial.Stone)
                with { NeedsTool = true, MinTier = BlockRegistry.RockTier };
        // Viertelstämme und Kanthölzer der übrigen Hölzer, stehend und liegend wie die aus dem Paket Fachwerk
        for (int k = 0; k < TimberworkPack.MoreTimberWoods.Length; k++)
        for (int bare = 0; bare < 2; bare++)
        for (int axis = 0; axis < 3; axis++)
        {
            int w = TimberworkPack.MoreTimberWoods[k], at = TimberworkPack.TimberWoods.Length + k;
            var wood = TimberworkPack.Woods[w];
            yield return new BlockDef(TimberworkPack.TimberId(at, bare, axis), TimberworkPack.TimberKey(wood, bare, axis), TimberworkPack.TimberName(wood, bare),
                RenderKind.Opaque, true, 1.5f, TimberworkPack.TimberId(at, bare, 0), EndTile(w, bare), SideTile(w, bare), EndTile(w, bare))
            { Material = BlockMaterial.Wood, NeedsTool = true, ItemTile = SideTile(w, bare) };
        }
        // Eckstämme aller Hölzer
        for (int w = 0; w < TimberworkPack.Woods.Length; w++)
        for (int bare = 0; bare < 2; bare++)
        for (int facing = 0; facing < 4; facing++)
        {
            var wood = TimberworkPack.Woods[w];
            yield return new BlockDef(TimberworkPack.CornerId(w, bare, facing), $"{wood.Key}_{(bare == 0 ? "quarterlog" : "squared")}_corner{(facing == 0 ? "" : $"_{facing}")}",
                (bare == 0 ? "Eckstamm aus " : "Kantholzecke aus ") + wood.Name, RenderKind.Opaque, true, 1.5f, TimberworkPack.CornerId(w, bare, 0),
                SideTile(w, bare), LaidTile(w, bare), SideTile(w, bare))
            { Material = BlockMaterial.Wood, NeedsTool = true, ItemTile = EndTile(w, bare) };
        }
    }

    /// <summary>Hängt an <paramref name="all"/> die Blöcke an (mit Lücken dazwischen).</summary>
    internal static BlockDef[] Append(BlockDef[] all, BlockDef gap)
    {
        var list = new List<BlockDef>(all);
        foreach (var def in Defs())
        {
            if (list.Count > def.Id) throw new InvalidOperationException($"Baublock {def.Key} überschneidet sich");
            while (list.Count < def.Id) list.Add(gap);
            list.Add(def);
        }
        return [.. list];
    }

    // ---------------- Gegenstände und Texte ----------------

    public static bool Is(ushort id) => Shingles.Is(id) || BrickCourses.Is(id) || LeadedGlass.Is(id) || Corroded.Is(id) || TimberworkPack.IsNewTimber(id)
        || TimberworkPack.IsCorner(id);

    /// <summary>Block, der im Fach nicht eigens steht: die andere Achse eines Fensters (Kanthölzer und Ecken: <see cref="TimberworkPack.IsVariant"/>).</summary>
    public static bool IsVariant(ushort id) => LeadedGlass.Is(id) && LeadedGlass.AxisOf(id) != 0;

    /// <summary>Kurztext: was das Ding tut; leer, wenn es nicht hergestellt wird (<see cref="Source"/>).</summary>
    public static string Help(ushort id)
    {
        if (Shingles.Is(id))
            return id == Shingles.Block(Shingles.Copper)
                ? "Überlappende Schindeln aus Kupferblech als ganzer Block: drei Bleche und ein Hammer geben vier. Auch als Treppe und Halbblock"
                : "Überlappende Dachziegel als ganzer Block: vier Ziegel derselben Farbe geben zwei. Auch als Treppe und Halbblock";
        if (BrickCourses.Is(id))
            return BrickCourses.BondOf(id) switch
            {
                BrickCourses.Running => "Ziegelverband mit liegenden Ziegeln: aus vier Ziegelmauern derselben Farbe, oder aus zwei nebeneinandergelegten Kopf- oder Grenadierschichten",
                BrickCourses.Soldier => "Stehende Ziegel nebeneinander: zwei Läuferschichten übereinander. Gut für Sockel, Stürze und Ränder",
                _ => "Kurze Stirnseiten der Ziegel: vier Läufer- oder Grenadierschichten im Quadrat. Für Bänder und Muster",
            };
        if (LeadedGlass.Is(id))
            return "Klares Glas in Bleiruten mit einem Holzrahmen. Mehrere nebeneinander und übereinander teilen sich den Rahmen. Lässt Tageslicht durch und schließt einen Raum ab";
        if (TimberworkPack.IsNewTimber(id))
            return TimberworkPack.TimberDebarked(id) ? "Von Viertelstämmen die Rinde mit dem Messer abziehen. Setzen wie einen Stamm: an die Seite legt er sich hin."
                : "Sechs Stämme mit dem Beil spalten. Setzen wie einen Stamm: an die Seite legt er sich hin.";
        if (TimberworkPack.IsCorner(id))
            return "Ecke einer Wand aus Vierteln: unten läuft ein Stamm aus der Wand heraus, oben der andere. Die Enden stehen über, zur Außenseite hin, wo du beim Setzen stehst.";
        return "";
    }

    /// <summary>Wo man die verrosteten Blöcke findet.</summary>
    public static string? Source(ushort id) => Corroded.Is(id)
        ? "In alten Ruinen der Welt abbauen (Kupferspitzhacke), in den Mauern und am Boden verfallener Werkstätten und Türme"
        : null;
}

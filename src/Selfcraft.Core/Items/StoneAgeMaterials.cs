using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>Werkstoffe der Steinzeitwerkzeuge. Weitere klopfbare nur hinten anhängen.</summary>
public enum StoneAgeStuff
{
    Flint,
    Stone,
    Wood,
    Bone,
    Obsidian, // Paket Erze
}

/// <summary>Die Werkzeugformen der Steinzeit; ihre Grundwerte stehen in <see cref="StoneAgeMaterials.Shapes"/>.</summary>
public enum StoneAgeForm
{
    Knife,
    Axe,
    Shovel,
    Hoe,
    Spear,
    Sickle,
    Club,
    Mallet,
    Tongs,
}

/// <summary>
/// Was es aus einem klopfbaren Werkstoff gibt. Die Reihenfolge bestimmt Kennungen, Rezeptnummern und Kacheln neuer Werkstoffe: nur
/// hinten anhängen. Die sechs geklopften Teile liegen in der Reihenfolge von <see cref="FlintHead"/>, die Pfeilspitze dahinter.
/// </summary>
public enum StoneAgePart
{
    Chunk, Blade, AxeHead, ShovelHead, HoeHead, SpearHead, Arrowhead,
    Knife, Axe, Shovel, Hoe, Spear, KnifeBone, AxeBone, Sickle, Club, Mallet, Arrow,
}

/// <summary>Grundwerte einer Steinzeitform: die eines Werkzeugs aus einem Werkstoff mit den Faktoren 1.</summary>
/// <param name="SpeedScales">Ob das Abbautempo vom Werkstoff abhängt; Hacke, Speer, Keule, Klöpfel und Zange arbeiten immer gleich.</param>
/// <param name="BoneHandle">Zusätzliche Haltbarkeit mit Knochengriff.</param>
/// <param name="Reach">Zuschlag beim Zielen und beim Stoß nach Fischen (<see cref="ToolInfo.ExtraReach"/>).</param>
public sealed record StoneAgeShape(ToolKind Kind, float Speed, float Damage, int Durability, bool SpeedScales = true, float Reach = 0,
    ToolForm Form = ToolForm.Standard, int BoneHandle = 0)
{
    /// <summary>Wie man damit zuschlägt.</summary>
    public required Blow Blow { get; init; }
}

/// <summary>Festgelegte Werte eines Werkstoffs für eine Form, statt der aus den Faktoren errechneten; ohne eigenen Schlag gilt der der Form.</summary>
public readonly record struct StoneAgeValues(float Speed, float Damage, int Durability, Blow? Blow = null);

/// <summary>
/// Ein Werkstoff der Steinzeit. Ein neuer klopfbarer Stein (zum Beispiel Obsidian) ist eine Zeile in
/// <see cref="StoneAgeMaterials.All"/> und ein Wert in <see cref="StoneAgeStuff"/>: Brocken, geklopfte Teile, Klopfvorlagen, Werkzeuge,
/// Waffen, Pfeile, Rezepte, Bilder und Körper entstehen daraus von selbst. Woher sein Brocken kommt, ist eigene Arbeit.
/// </summary>
public sealed record StoneAgeMaterial
{
    public required StoneAgeStuff Stuff { get; init; }

    /// <summary>Kürzel in den Gegenstandsnamen.</summary>
    public required string Key { get; init; }

    /// <summary>Wortstamm der Namen („Feuerstein“ in „Feuersteinmesser“).</summary>
    public required string Name { get; init; }

    /// <summary>Name des rohen Brockens, falls er anders heißt als <see cref="Name"/>.</summary>
    public string? ChunkName { get; init; }

    // Faktoren gegenüber den Grundwerten der Formen
    public float Speed { get; init; } = 1;
    public float Damage { get; init; } = 1;
    public double Durability { get; init; } = 1;

    /// <summary>Feste Werte je Form (die der alten Werkstoffe, damit sie bleiben, wie sie waren).</summary>
    public IReadOnlyDictionary<StoneAgeForm, StoneAgeValues> Fixed { get; init; } = new Dictionary<StoneAgeForm, StoneAgeValues>();

    /// <summary>Feste Schadenswerte je Form, wo nur der Schaden vom Faktor abweicht.</summary>
    public IReadOnlyDictionary<StoneAgeForm, float> Damages { get; init; } = new Dictionary<StoneAgeForm, float>();

    // Geschosse: ohne eigenen Wert aus dem Schadensfaktor
    public float? ArrowDamage { get; init; }
    public float? SpearThrow { get; init; }

    /// <summary>Wie oft ein Pfeil beim Treffer eines Tiers und eines Blocks zerbricht.</summary>
    public (double Creature, double Block) ArrowBreak { get; init; } = (0.3, 0.1);

    /// <summary>Farbe der Fläche und der Schneide (nur für neue Werkstoffe; die alten haben gemalte Kacheln).</summary>
    public (int R, int G, int B) Color { get; init; }

    public (int R, int G, int B) Edge { get; init; }

    /// <summary>
    /// Erste Gegenstandsnummer des Blocks eines neuen Werkstoffs (ab <see cref="ItemIds.MaterialsFrom"/>, lückenlos hinter dem letzten
    /// Block, nie mehr ändern: Spielstände merken sich die Nummern).
    /// </summary>
    public ushort FirstId { get; init; }

    // Pfeile geben einen Zuschlag zum Schaden des Bogens: Steinspitzen ziehen etwas ab, und je schwächer der Stein, desto mehr
    public float ArrowShot => ArrowDamage ?? (float)System.Math.Round((Damage - 1.5) * 4) / 4;
    public float SpearShot => SpearThrow ?? (float)System.Math.Round(4 * Damage * 4) / 4;
}

/// <summary>Die Werkstoff- und die Formentabelle der Steinzeit und die Kennungen aller Gegenstände daraus.</summary>
public static class StoneAgeMaterials
{
    /// <summary>
    /// Feuerstein und Holz haben die Faktoren 1; ihre Werte sind die Grundwerte der Formen. Schaden und Schlag stammen aus Vintage Story, bei
    /// Klöpfel und Schlägel, die es dort nicht gibt, stehen sie im Verhältnis zur Keule.
    /// </summary>
    public static readonly IReadOnlyDictionary<StoneAgeForm, StoneAgeShape> Shapes = new Dictionary<StoneAgeForm, StoneAgeShape>
    {
        [StoneAgeForm.Knife] = new(ToolKind.Knife, 1.2f, 1, 130, BoneHandle: 20) { Blow = new(1, 1.5, 0.95, 0.27) },
        [StoneAgeForm.Axe] = new(ToolKind.Axe, 2.8f, 1.25f, 60, BoneHandle: 10) { Blow = new(1, 2, 0.69, 0.45) },
        [StoneAgeForm.Shovel] = new(ToolKind.Shovel, 2.5f, 1, 90) { Blow = new(1, 1.5, 1, 0.5) },
        [StoneAgeForm.Hoe] = new(ToolKind.Hoe, 1f, 1, 40, SpeedScales: false) { Blow = new(1, 1.5, 0.8, 0.4) },
        [StoneAgeForm.Spear] = new(ToolKind.Spear, 1f, 2, 32, SpeedScales: false, Reach: 1) { Blow = new(1, 3.5, 0.95, 0.23) },
        [StoneAgeForm.Sickle] = new(ToolKind.Scythe, 1.5f, ItemRegistry.FistDamage, 60, Form: ToolForm.Sickle) { Blow = new(0, 1.5, 0.8, 0.4) },
        [StoneAgeForm.Club] = new(ToolKind.Sword, 1f, 1.5f, 150, SpeedScales: false, Form: ToolForm.Club) { Blow = new(1, 2, 0.62, 0.22) },
        [StoneAgeForm.Mallet] = new(ToolKind.Hammer, 1f, 1, 40, SpeedScales: false, Form: ToolForm.Mallet) { Blow = new(0, 1.5, 0.62, 0.22) },
        [StoneAgeForm.Tongs] = new(ToolKind.Tongs, 1f, ItemRegistry.FistDamage, Tongs.WoodDurability, SpeedScales: false) { Blow = Blow.Fist },
    };

    public static readonly IReadOnlyList<StoneAgeMaterial> All =
    [
        new() { Stuff = StoneAgeStuff.Flint, Key = "flint", Name = "Feuerstein", ArrowDamage = -0.5f, SpearThrow = 4, ArrowBreak = (0.25, 0.1) },
        new()
        {
            Stuff = StoneAgeStuff.Stone, Key = "stone", Name = "Stein", ChunkName = "Steinbrocken",
            Speed = 0.9f, Damage = 0.8f, Durability = 0.7,
            Fixed = new Dictionary<StoneAgeForm, StoneAgeValues>
            {
                [StoneAgeForm.Knife] = new(1.0f, 0.75f, 90), [StoneAgeForm.Axe] = new(2.6f, 0.75f, 50),
                [StoneAgeForm.Shovel] = new(2.2f, 0.75f, 60), [StoneAgeForm.Hoe] = new(1f, 1, 30),
                [StoneAgeForm.Spear] = new(1f, 1.75f, 16),
                // der schwere Kopf aus Stein: Er trifft eine Stufe härter als Holz
                [StoneAgeForm.Club] = new(1f, 2, 210, new(2, 2, 0.62, 0.22)), [StoneAgeForm.Mallet] = new(1f, 1.5f, 80, new(1, 2, 0.7, 0.3)),
            },
            ArrowDamage = -0.75f, SpearThrow = 3, ArrowBreak = (0.3, 0.15),
        },
        new() { Stuff = StoneAgeStuff.Wood, Key = "wood", Name = "Holz" },
        new()
        {
            Stuff = StoneAgeStuff.Bone, Key = "bone", Name = "Knochen",
            Fixed = new Dictionary<StoneAgeForm, StoneAgeValues>
            {
                [StoneAgeForm.Sickle] = new(1.8f, ItemRegistry.FistDamage, 90), [StoneAgeForm.Tongs] = new(1f, ItemRegistry.FistDamage, 70),
            },
        },
        new()
        {
            // Paket Erze: vulkanisches Glas aus Basalt, klopft sich wie Feuerstein und hält etwas länger (Vintage Story: Messer 160 gegen 130)
            Stuff = StoneAgeStuff.Obsidian, Key = "obsidian", Name = "Obsidian", Speed = 1.1f, Damage = 1.15f, Durability = 1.23,
            Color = (38, 34, 46), Edge = (108, 100, 134), FirstId = 1603, ArrowDamage = -0.25f, SpearThrow = 4.25f, ArrowBreak = (0.2, 0.12),
            Damages = new Dictionary<StoneAgeForm, float> { [StoneAgeForm.Hoe] = 1 },
            // Tempo und Haltbarkeit wie in Vintage Story (axe-stone, shovel, knife, spear)
            Fixed = new Dictionary<StoneAgeForm, StoneAgeValues>
            {
                [StoneAgeForm.Knife] = new(1.4f, 1.5f, 160), [StoneAgeForm.Axe] = new(3.5f, 1.5f, 90),
                [StoneAgeForm.Shovel] = new(3f, 1.25f, 100), [StoneAgeForm.Spear] = new(1f, 2.25f, 45),
            },
        },
    ];

    /// <summary>So viele Werkstoffe haben die alten, verstreuten Kennungen.</summary>
    public const int ClassicCount = 4;

    /// <summary>Später angehängte Werkstoffe: immer klopfbar, alle Teile als ein Block ab <see cref="StoneAgeMaterial.FirstId"/>.</summary>
    public static readonly IReadOnlyList<StoneAgeMaterial> Added = All.Skip(ClassicCount).ToList();

    /// <summary>Werkstoffe, die man klopft: Feuerstein, Stein und alle neuen.</summary>
    public static readonly IReadOnlyList<StoneAgeMaterial> Knapped = [All[0], All[1], .. Added];

    public static StoneAgeMaterial Get(StoneAgeStuff stuff) => All.First(m => m.Stuff == stuff);

    // ---------------- Werte: Form mal Werkstoff ----------------

    public static ToolInfo ToolOf(StoneAgeStuff stuff, StoneAgeForm form, bool boneHandle = false) => ToolOf(Get(stuff), form, boneHandle);

    public static ToolInfo ToolOf(StoneAgeMaterial m, StoneAgeForm form, bool boneHandle = false)
    {
        var s = Shapes[form];
        bool fix = m.Fixed.TryGetValue(form, out var f);
        float speed = fix ? f.Speed : s.SpeedScales ? (float)System.Math.Round(s.Speed * m.Speed * 10) / 10 : s.Speed;
        float damage = m.Damages.TryGetValue(form, out float set) ? set : fix ? f.Damage : (float)System.Math.Round(s.Damage * m.Damage * 4) / 4;
        int lasts = fix ? f.Durability : (int)System.Math.Round(s.Durability * m.Durability);
        // Alle Steinzeitwerkzeuge haben Stufe 1: zum Schmieden und für den vollen Sichelertrag braucht es Metall
        // Beile an Laub wie in Vintage Story (axe-stone.json): Feuerstein 1,6, Obsidian 2,4, Stein 1,7
        float leaves = s.Kind != ToolKind.Axe ? 0 : m.Stuff switch { StoneAgeStuff.Flint => 1.6f, StoneAgeStuff.Obsidian => 2.4f, _ => 1.7f };
        return new ToolInfo(s.Kind, speed, lasts + (boneHandle ? s.BoneHandle : 0), damage, s.Reach, Form: s.Form) { Blow = f.Blow ?? s.Blow, LeafSpeed = leaves };
    }

    /// <summary>Werkzeugwerte eines Teils; null, wenn er kein Werkzeug ist.</summary>
    public static ToolInfo? ToolOfPart(StoneAgeMaterial m, StoneAgePart part) => part switch
    {
        StoneAgePart.Knife => ToolOf(m, StoneAgeForm.Knife),
        StoneAgePart.KnifeBone => ToolOf(m, StoneAgeForm.Knife, boneHandle: true),
        StoneAgePart.Axe => ToolOf(m, StoneAgeForm.Axe),
        StoneAgePart.AxeBone => ToolOf(m, StoneAgeForm.Axe, boneHandle: true),
        StoneAgePart.Shovel => ToolOf(m, StoneAgeForm.Shovel),
        StoneAgePart.Hoe => ToolOf(m, StoneAgeForm.Hoe),
        StoneAgePart.Spear => ToolOf(m, StoneAgeForm.Spear),
        StoneAgePart.Sickle => ToolOf(m, StoneAgeForm.Sickle),
        StoneAgePart.Club => ToolOf(m, StoneAgeForm.Club),
        StoneAgePart.Mallet => ToolOf(m, StoneAgeForm.Mallet),
        _ => null,
    };

    // ---------------- Namen ----------------

    public static string KeyOf(StoneAgeMaterial m, StoneAgePart part) => part == StoneAgePart.Chunk ? m.Key : m.Key + part switch
    {
        StoneAgePart.Blade => "_blade",
        StoneAgePart.AxeHead => "_axe_head",
        StoneAgePart.ShovelHead => "_shovel_head",
        StoneAgePart.HoeHead => "_hoe_head",
        StoneAgePart.SpearHead => "_spear_head",
        StoneAgePart.Arrowhead => "_arrowhead",
        StoneAgePart.Knife => "_knife",
        StoneAgePart.Axe => "_axe",
        StoneAgePart.Shovel => "_shovel",
        StoneAgePart.Hoe => "_hoe",
        StoneAgePart.Spear => "_spear",
        StoneAgePart.KnifeBone => "_knife_bone",
        StoneAgePart.AxeBone => "_axe_bone",
        StoneAgePart.Sickle => "_sickle",
        StoneAgePart.Club => "_club",
        StoneAgePart.Mallet => "_mallet",
        _ => "_arrow",
    };

    public static string NameOf(StoneAgeMaterial m, StoneAgePart part) => part switch
    {
        StoneAgePart.Chunk => m.ChunkName ?? m.Name,
        StoneAgePart.Blade => m.Name + "klinge",
        StoneAgePart.AxeHead => "Beilkopf aus " + m.Name,
        StoneAgePart.ShovelHead => "Schaufelblatt aus " + m.Name,
        StoneAgePart.HoeHead => "Hackenblatt aus " + m.Name,
        StoneAgePart.SpearHead => "Speerspitze aus " + m.Name,
        StoneAgePart.Arrowhead => "Pfeilspitze aus " + m.Name,
        StoneAgePart.Knife => m.Name + "messer",
        StoneAgePart.Axe => m.Name + "beil",
        StoneAgePart.Shovel => m.Name + "schaufel",
        StoneAgePart.Hoe => m.Name + "hacke",
        StoneAgePart.Spear => m.Name + "speer",
        StoneAgePart.KnifeBone => m.Name + "messer mit Knochengriff",
        StoneAgePart.AxeBone => m.Name + "beil mit Knochenstiel",
        StoneAgePart.Sickle => m.Name + "sichel",
        StoneAgePart.Club => m.Name + "keule",
        StoneAgePart.Mallet => m.Name + "schlägel",
        _ => $"Pfeil mit {m.Name}spitze",
    };

    // ---------------- Kennungen ----------------

    private static readonly Dictionary<(StoneAgeStuff, StoneAgePart), ushort> Ids = BuildIds();

    private static readonly Dictionary<ushort, (StoneAgeStuff, StoneAgePart)> Parts = Ids.ToDictionary(p => p.Value, p => p.Key);

    /// <summary>Gegenstand aus diesem Werkstoff, oder 0, wenn es ihn nicht gibt.</summary>
    public static ushort Id(StoneAgeStuff stuff, StoneAgePart part) => Ids.GetValueOrDefault((stuff, part));

    /// <summary>Werkstoff und Teil eines Gegenstands, oder null.</summary>
    public static (StoneAgeStuff Stuff, StoneAgePart Part)? Of(ushort id) => Parts.TryGetValue(id, out var v) ? v : null;

    /// <summary>Woraus der Kopf eines Steinzeitwerkzeugs ist, oder null.</summary>
    public static StoneAgeStuff? StuffOf(ushort id) => id switch
    {
        // außerhalb der Teileliste: die Zangen, die es nicht aus jedem Werkstoff gibt
        ItemIds.WoodTongs => StoneAgeStuff.Wood,
        ItemIds.BoneTongs => StoneAgeStuff.Bone,
        _ => Of(id)?.Stuff,
    };

    private static Dictionary<(StoneAgeStuff, StoneAgePart), ushort> BuildIds()
    {
        var ids = new Dictionary<(StoneAgeStuff, StoneAgePart), ushort>();
        void Put(StoneAgeStuff stuff, StoneAgePart part, int id) => ids[(stuff, part)] = (ushort)id;
        void Run(StoneAgeStuff stuff, StoneAgePart from, params ushort[] values)
        {
            for (int i = 0; i < values.Length; i++) Put(stuff, from + i, values[i]);
        }

        const StoneAgeStuff flint = StoneAgeStuff.Flint, stone = StoneAgeStuff.Stone, wood = StoneAgeStuff.Wood, bone = StoneAgeStuff.Bone;
        Put(flint, StoneAgePart.Chunk, ItemIds.Flint);
        Put(stone, StoneAgePart.Chunk, ItemIds.StoneChunk);
        for (int i = 0; i < 5; i++)
        {
            Put(flint, StoneAgePart.Blade + i, ItemIds.FlintHead0 + i);
            Put(stone, StoneAgePart.Blade + i, ItemIds.StoneHead0 + i);
        }
        Put(flint, StoneAgePart.Arrowhead, ItemIds.FlintArrowhead);
        Put(stone, StoneAgePart.Arrowhead, ItemIds.StoneArrowhead);
        Run(flint, StoneAgePart.Knife, ItemIds.FlintKnife, ItemIds.FlintAxe, ItemIds.FlintShovel, ItemIds.FlintHoe, ItemIds.FlintSpear,
            ItemIds.FlintKnifeBone, ItemIds.FlintAxeBone, ItemIds.FlintSickle);
        Run(stone, StoneAgePart.Knife, ItemIds.StoneKnife, ItemIds.StoneAxe, ItemIds.StoneShovel, ItemIds.StoneHoe, ItemIds.StoneSpear,
            ItemIds.StoneKnifeBone, ItemIds.StoneAxeBone);
        Put(flint, StoneAgePart.Arrow, ItemIds.FlintArrow);
        Put(stone, StoneAgePart.Arrow, ItemIds.StoneArrow);
        Put(stone, StoneAgePart.Club, ItemIds.StoneClub);
        Put(stone, StoneAgePart.Mallet, ItemIds.StoneMallet);
        Put(wood, StoneAgePart.Club, ItemIds.WoodClub);
        Put(wood, StoneAgePart.Mallet, ItemIds.WoodMallet);
        Put(bone, StoneAgePart.Sickle, ItemIds.BoneSickle);

        foreach (var m in Added)
        {
            if (m.FirstId < ItemIds.MaterialsFrom) throw new InvalidOperationException($"{m.Name}: erste Kennung ab {ItemIds.MaterialsFrom}");
            foreach (var part in Enum.GetValues<StoneAgePart>())
                ids[(m.Stuff, part)] = (ushort)(m.FirstId + (int)part);
        }
        return ids;
    }

    // ---------------- Kacheln ----------------

    public const int PartCount = (int)StoneAgePart.Arrow + 1;

    /// <summary>Je neuem Werkstoff: eine Kachel je Teil, dazu Fläche und Schneide für die Körper.</summary>
    public const int TilesPerMaterial = PartCount + 2;

    public static int AddedTiles => Added.Count * TilesPerMaterial;

    private static int AddedTile(StoneAgeStuff stuff, int offset)
    {
        int index = 0;
        while (Added[index].Stuff != stuff) index++;
        return BlockRegistry.TileStoneAge0 + index * TilesPerMaterial + offset;
    }

    /// <summary>Kachel der Fläche dieses Werkstoffs an den Werkzeugkörpern.</summary>
    public static int SurfaceTile(StoneAgeStuff stuff) => stuff switch
    {
        StoneAgeStuff.Flint => BlockRegistry.TileToolFlint,
        StoneAgeStuff.Stone => BlockRegistry.TileToolStone,
        StoneAgeStuff.Wood => BlockRegistry.TileToolWood,
        StoneAgeStuff.Bone => BlockRegistry.TileToolBone,
        _ => AddedTile(stuff, PartCount),
    };

    /// <summary>Kachel der helleren Schneiden und Spitzen.</summary>
    public static int EdgeTile(StoneAgeStuff stuff) => stuff switch
    {
        StoneAgeStuff.Flint => BlockRegistry.TileToolEdge0,
        StoneAgeStuff.Stone => BlockRegistry.TileToolEdge0 + 1,
        StoneAgeStuff.Wood => BlockRegistry.TileWoodEnd,
        StoneAgeStuff.Bone => BlockRegistry.TileToolBone,
        _ => AddedTile(stuff, PartCount + 1),
    };

    /// <summary>Was eine Kachel ab <see cref="BlockRegistry.TileStoneAge0"/> zeigt: Werkstoff und Teil; Teil null bei Fläche und Schneide.</summary>
    public static (StoneAgeMaterial Material, StoneAgePart? Part, bool Edge) TileContent(int tile)
    {
        int i = tile - BlockRegistry.TileStoneAge0, offset = i % TilesPerMaterial;
        return (Added[i / TilesPerMaterial], offset < PartCount ? (StoneAgePart)offset : null, offset == PartCount + 1);
    }

    // ---------------- Gegenstände und Rezepte neuer Werkstoffe ----------------

    internal static IEnumerable<ItemDef> AddedDefs()
    {
        foreach (var m in Added)
        foreach (var part in Enum.GetValues<StoneAgePart>())
            yield return new ItemDef(Id(m.Stuff, part), KeyOf(m, part), NameOf(m, part), AddedTile(m.Stuff, (int)part), Tool: ToolOfPart(m, part));
    }

    /// <summary>Raster-Rezepte der neuen Werkstoffe wie die von Feuerstein und Stein; Nummer = Kennung des Ergebnisses.</summary>
    internal static IEnumerable<Recipe> AddedRecipes()
    {
        foreach (var m in Added)
        {
            ushort Item(StoneAgePart p) => Id(m.Stuff, p);
            // Die Rezeptnummer ist die Kennung des Ergebnisses; 1620 (der Obsidianpfeil) gehört aber dem Zerlegen des Barschs (FishItems.CutRecipe)
            Recipe Make(StoneAgePart output, string shape, params ushort[] inputs) =>
                new(Item(output) == FishItems.CutRecipe(FishKind.Perch) ? 1599 : Item(output), new ItemStack(Item(output), 1), inputs) { Shape = shape };
            ushort stick = ItemIds.Stick, bone = ItemIds.Bone, cord = ItemIds.Cordage, chunk = Item(StoneAgePart.Chunk);

            yield return Make(StoneAgePart.Knife, "#/#", Item(StoneAgePart.Blade), stick);
            yield return Make(StoneAgePart.Axe, "#/#", Item(StoneAgePart.AxeHead), stick);
            yield return Make(StoneAgePart.Shovel, "#/#", Item(StoneAgePart.ShovelHead), stick);
            yield return Make(StoneAgePart.Hoe, "#/#", Item(StoneAgePart.HoeHead), stick);
            yield return Make(StoneAgePart.Spear, "#/#", Item(StoneAgePart.SpearHead), stick);
            yield return Make(StoneAgePart.KnifeBone, "#/#", Item(StoneAgePart.Blade), bone);
            yield return Make(StoneAgePart.AxeBone, "#/#", Item(StoneAgePart.AxeHead), bone);
            yield return Make(StoneAgePart.Sickle, "##/_#/_#", chunk, chunk, cord, stick);
            yield return Make(StoneAgePart.Club, "#/#/#", chunk, cord, stick);
            yield return Make(StoneAgePart.Mallet, "##/_#", chunk, chunk, stick);
            yield return Make(StoneAgePart.Arrow, "#/#/#", Item(StoneAgePart.Arrowhead), stick, ItemIds.Feather);
        }
    }
}

using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Grid = Selfcraft.Core.Items.Recipes;

namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Furnish (25): Stirnrad, großer Futtertrog, beschriftete Truhe, Gold- und Eulentruhe, Schneiderpuppen, Gomoku, Metalltafeln, Eisentür mit Fenster,
/// Fackelhalter aus Messing, Schrott, Gemälde und Wandteppiche. Kennungen in <see cref="FurnishIds"/>, Motive in <see cref="Hangings"/>, Formen in
/// Models.Furnish.cs, das Verhalten am Server in GameServer.Furnish.cs.
/// </summary>
public sealed partial class FurnishPack : ContentPack
{
    public override ContentId Id => ContentId.Furnish;

    // eigene Bereiche hinter denen der anderen Pakete
    public override ushort FirstItem => FurnishIds.FirstItem;
    public override ushort FirstBlock => FurnishIds.First;
    public override int FirstRecipe => FurnishIds.FirstRecipe;
    public override int FirstProbe => 8500;
    public override int ItemSpan => FurnishIds.EndItem - FurnishIds.FirstItem;
    public override int BlockSpan => FurnishIds.End - FurnishIds.First;
    public override int RecipeSpan => FurnishIds.Recipes;

    // ---------------- Gegenstände ----------------

    public static readonly Metal[] StoneMetals = [Metal.Copper, Metal.Lead, Metal.Gold];

    public override IEnumerable<ItemDef> Items() =>
    [
        new(FurnishIds.Stone0, "gomoku_stone_copper", "Spielstein aus Kupfer", PlaqueTile(Metal.Copper)),
        new(FurnishIds.Stone0 + 1, "gomoku_stone_lead", "Spielstein aus Blei", PlaqueTile(Metal.Lead)),
        new(FurnishIds.Stone0 + 2, "gomoku_stone_gold", "Spielstein aus Gold", PlaqueTile(Metal.Gold)),
        new(FurnishIds.MetalParts, "metal_parts", "Metallteile", Clutter.Tile(Clutter.TileIron)),
        new(FurnishIds.MetalScrap, "metal_scrap", "Metallschrott", Clutter.Tile(Clutter.TileRust)),
    ];

    // ---------------- Blöcke ----------------

    private static readonly string[] DirKey = ["east", "west", "up", "down", "south", "north"];
    public static readonly string[] ScrapNames = ["Winziger Schrotthaufen", "Kleiner Schrotthaufen", "Schrotthaufen", "Großer Schrotthaufen"];
    private static readonly string[] ScrapKey = ["scrap_heap_tiny", "scrap_heap_small", "scrap_heap_medium", "scrap_heap_large"];
    public static readonly string[] DummyNames = ["Schneiderpuppe (Kopf)", "Schneiderpuppe (Rumpf)", "Schneiderpuppe (Beine)", "Schneiderpuppe", "Schneiderpuppe"];
    private static readonly string[] DummyKey = ["dummy_head", "dummy_torso", "dummy_legs", "dummy", "dummy_top"];

    /// <summary>Kasten der Puppe je Teil, nach Norden.</summary>
    private static readonly (int, int, int, int, int, int)[] DummyBox = [(4, 0, 4, 12, 12, 12), (3, 0, 5, 13, 16, 11), (4, 0, 5, 12, 16, 11), (4, 0, 5, 12, 16, 11), (3, 0, 5, 13, 16, 11)];

    public override IEnumerable<BlockDef> Blocks()
    {
        int canvas = Clutter.Tile(Clutter.TileCanvas), rust = Clutter.Tile(Clutter.TileRust), board = BlockRegistry.TileChestSide;
        for (int d = 0; d < 6; d++)
            yield return new BlockDef(PowerNet.Spur(d), d == 0 ? "spur_gear" : $"spur_gear_{DirKey[d]}", "Stirnrad", RenderKind.Rotor, false, 1f, FurnishIds.SpurGear,
                BlockRegistry.TileTransOak, BlockRegistry.TileTransOak, BlockRegistry.TileTransOak)
            {
                Material = BlockMaterial.Wood, Box = SpurBox(d),
            };
        for (int f = 0; f < 4; f++)
        {
            string turn = f == 0 ? "" : $"_{f}";
            foreach (bool right in (bool[])[false, true])
                yield return Make(FurnishIds.TroughId(f, right), (right ? "large_trough_right" : "large_trough") + turn, "Großer Futtertrog", FurnishIds.LargeTrough, false, 1f,
                    BlockRegistry.TileTroughSide, Turned(f, right ? 0 : 1, 0, 1, right ? 15 : 16, 9, 15)) with { Interactable = true, NeedsSupport = true };
            yield return Make((ushort)(FurnishIds.LabelChest + f), "label_chest" + turn, "Beschriftete Truhe", FurnishIds.LabelChest, true, 1.2f, board, Turned(f, 1, 0, 1, 15, 14, 15))
                with { Interactable = true };
            for (int k = 0; k < FurnishIds.TreasureKinds; k++)
            foreach (bool aged in (bool[])[false, true])
                yield return Make(FurnishIds.TreasureId(k, aged, f), (k == 0 ? "gold_chest" : "owl_chest") + (aged ? "_aged" : "") + turn,
                    (aged ? "Alte " : "") + (k == 0 ? "Goldtruhe" : "Eulentruhe"), FurnishIds.TreasureId(k, aged), false, 1.5f, Tile(TileTreasure + k * 2 + (aged ? 1 : 0)),
                    Turned(f, 2, 0, 3, 14, k == 0 ? 9 : 10, 13), BlockMaterial.Stone) with { Interactable = true };
            for (int p = 0; p < DummyBox.Length; p++)
            {
                var part = (DummyPart)p;
                var (x0, y0, z0, x1, y1, z1) = DummyBox[p];
                yield return Make(FurnishIds.DummyId(part, f), DummyKey[p] + turn, DummyNames[p], FurnishIds.ItemOf(FurnishIds.DummyId(part)), false, 0.8f, canvas,
                    Turned(f, x0, y0, z0, x1, y1, z1)) with { Interactable = true, NeedsSupport = part != DummyPart.WholeTop };
            }
            yield return Make((ushort)(FurnishIds.Gomoku + f), "gomoku" + turn, "Gomoku-Brett", FurnishIds.Gomoku, false, 0.5f, Tile(TileBoard), Turned(f, 0, 0, 0, 16, 2, 16))
                with { Interactable = true, NeedsSupport = true };
            for (int m = 0; m < FurnishIds.PlaqueMetals.Length; m++)
                yield return Make(FurnishIds.PlaqueId(m, f), $"plaque_{MetalKey(FurnishIds.PlaqueMetals[m])}" + turn, $"Tafel aus {MetalName(FurnishIds.PlaqueMetals[m])}",
                    FurnishIds.PlaqueId(m), false, 1f, Tile(TilePlaque + m), Turned(f, 0, 3, 0, 16, 13, 1), BlockMaterial.Stone) with { Interactable = true };
        }
        foreach (var door in BlockRegistry.DoorStates(FurnishIds.WindowDoor, "window_iron_door", "Eisentür mit Fenster", BlockRegistry.TileGatePlate, BlockRegistry.TileGatePlate,
                     BlockMaterial.Stone, 11f)) yield return door;
        foreach (var holder in BlockRegistry.HolderBlocks(TorchHolders.Brass)) yield return holder;
        for (int s = 0; s < FurnishIds.ScrapStates; s++)
        {
            int kind = System.Math.Min(s, 3), f = s < 4 ? 0 : s - 4;
            bool wall = s >= 4;
            var box = wall ? Turned(f, 1, 0, 0, 15, 12, 11) : ScrapBox(kind);
            yield return Make((ushort)(FurnishIds.Scrap + s), wall ? $"scrap_heap_wall_{f + 1}" : ScrapKey[kind], ScrapNames[kind], BlockIds.Air, false, 1.2f, rust, box, BlockMaterial.Stone)
                with { NeedsSupport = true };
        }
        foreach (var h in Hangings.Old)
        for (int cell = 0; cell < h.Cells; cell++)
        for (int f = 0; f < 4; f++)
        {
            ushort id = Hangings.Make(h, cell % h.Wide, cell / h.Wide, f);
            yield return Make(id, h.Key + (id == h.First ? "" : $"_{id - h.First}"), h.Name, h.First, false, h.Cloth ? 0.3f : 0.4f, Tile(h.Tile + cell),
                Turned(f, 0, 0, 0, 16, 16, 1), h.Cloth ? BlockMaterial.Plant : BlockMaterial.Wood);
        }
    }

    private static BlockDef Make(ushort id, string key, string name, ushort drop, bool solid, float hardness, int tile, (byte, byte, byte, byte, byte, byte) box,
        BlockMaterial material = BlockMaterial.Wood) =>
        new(id, key, name, RenderKind.Model, solid, hardness, drop, tile, tile, tile) { Material = material, Box = box };

    /// <summary>Kasten des Rads: eine Scheibe quer zur Welle, in der Mitte des Blocks.</summary>
    private static (byte, byte, byte, byte, byte, byte) SpurBox(int dir) => (dir / 2) switch
    {
        0 => (5, 0, 0, 11, 16, 16),
        1 => (0, 5, 0, 16, 11, 16),
        _ => (0, 0, 5, 16, 16, 11),
    };

    private static (byte, byte, byte, byte, byte, byte) ScrapBox(int kind) => kind switch
    {
        0 => (5, 0, 5, 11, 2, 11),
        1 => (3, 0, 3, 13, 3, 13),
        2 => (2, 0, 2, 14, 5, 14),
        _ => (0, 0, 0, 16, 8, 16),
    };

    /// <summary>Kasten für Richtung Norden (vorn +Z) in die Richtung <paramref name="facing"/> gedreht.</summary>
    private static (byte, byte, byte, byte, byte, byte) Turned(int facing, int x0, int y0, int z0, int x1, int y1, int z1)
    {
        var (ax, az, bx, bz) = Anvils.TurnRect(facing, x0, z0, x1, z1);
        return ((byte)ax, (byte)y0, (byte)az, (byte)bx, (byte)y1, (byte)bz);
    }

    private static string MetalKey(Metal m) => m switch
    {
        Metal.Copper => "copper", Metal.Bronze => "bronze", Metal.BismuthBronze => "bismuth_bronze", Metal.BlackBronze => "black_bronze", Metal.Brass => "brass", Metal.Iron => "iron",
        Metal.MeteoricIron => "meteoric_iron", Metal.Steel => "steel", Metal.Lead => "lead", Metal.Bismuth => "bismuth", Metal.Molybdochalkos => "molybdochalkos",
        Metal.Silver => "silver", _ => "gold",
    };

    private static string MetalName(Metal m) => m switch
    {
        Metal.Copper => "Kupfer", Metal.Bronze => "Zinnbronze", Metal.BismuthBronze => "Wismutbronze", Metal.BlackBronze => "Schwarzbronze", Metal.Brass => "Messing", Metal.Iron => "Eisen",
        Metal.MeteoricIron => "Meteoreisen", Metal.Steel => "Stahl", Metal.Lead => "Blei", Metal.Bismuth => "Wismut", Metal.Molybdochalkos => "Molybdochalkos",
        Metal.Silver => "Silber", _ => "Gold",
    };

    // ---------------- Stapel ----------------

    public override IEnumerable<(int Size, ushort[] Items)> StackRows() =>
    [
        (8, [FurnishIds.SpurGear, FurnishIds.LargeTrough, .. new[] { DummyPart.Head, DummyPart.Torso, DummyPart.Legs, DummyPart.Whole }.Select(p => FurnishIds.DummyId(p)),
            FurnishIds.BrassHolder]),
        (16, [FurnishIds.Scrap, FurnishIds.Scrap + 1, FurnishIds.Scrap + 2, FurnishIds.Scrap + 3, .. Hangings.Old.Select(h => h.First)]),
    ];

    public override IEnumerable<ushort> WholeStacks() =>
    [
        FurnishIds.LabelChest, FurnishIds.Gomoku, FurnishIds.WindowDoor, FurnishIds.Stone0, FurnishIds.Stone0 + 1, FurnishIds.Stone0 + 2, FurnishIds.MetalParts, FurnishIds.MetalScrap,
        .. Enumerable.Range(0, FurnishIds.TreasureKinds).SelectMany(k => new[] { FurnishIds.TreasureId(k, false), FurnishIds.TreasureId(k, true) }),
        .. Enumerable.Range(0, FurnishIds.PlaqueMetals.Length).Select(m => FurnishIds.PlaqueId(m)),
    ];

    // ---------------- Rezepte ----------------

    public override IEnumerable<Recipe> Recipes()
    {
        const ushort board = Grid.AnyBoard, stick = ItemIds.Stick, nails = Grid.AnyNails;
        int no = FirstRecipe;
        ushort head = FurnishIds.DummyId(DummyPart.Head), torso = FurnishIds.DummyId(DummyPart.Torso), legs = FurnishIds.DummyId(DummyPart.Legs);
        ushort iron = ItemIds.IronPlate, brass = ItemIds.BrassSheet;

        yield return new(no, new ItemStack(FurnishIds.SpurGear, 1), [stick, Grid.AnyLog, stick, ItemIds.Resin, ItemIds.Tallow], ToolKind.Hammer)
            { More = [ToolKind.Chisel, ToolKind.Saw], Shape = "TTT/###/#_#", Amounts = [8, 1, 8, 1, 1] };
        // mit höheren Wänden: mit fünf Brettern (so in der Vorlage) wäre es der Pilzkasten
        yield return new(no + 1, new ItemStack(FurnishIds.LargeTrough, 1), [board, board, board, board, board, board, board]) { Shape = "#_#/#_#/###" };
        yield return new(no + 2, new ItemStack(FurnishIds.LabelChest, 1), [Shelves.Sign, BlockIds.Chest]);
        // Puppen: das Stroh kommt vom Heuballen, sonst aus vier Halmen Schilf
        int at = no + 10;
        foreach (var (straw, n) in new[] { (TrophyIds.Hay, 1), (ItemIds.ReedStalk, 4) })
        {
            yield return new(at++, new ItemStack(head, 1), [straw, board]) { Shape = "#/#", Amounts = [n, 1] };
            yield return new(at++, new ItemStack(legs, 1), [straw, straw, board, board, board]) { Shape = "_#_/_#_/###", Amounts = [n, n, 1, 1, 1] };
            yield return new(at++, new ItemStack(torso, 1), [board, straw, board, board, straw, board, board, board, board])
                { Shape = "###/###/###", Amounts = [1, n, 1, 1, n, 1, 1, 1, 1] };
        }
        yield return new(at, new ItemStack(FurnishIds.DummyId(DummyPart.Whole), 1), [head, torso, legs]) { Shape = "#/#/#" };

        yield return new(no + 20, new ItemStack(FurnishIds.WindowDoor, 1), [iron, Metals.Ingot(Metal.Iron), iron, iron, iron, iron]) { Shape = "##/##/##" };
        yield return new(no + 21, new ItemStack(FurnishIds.BrassHolder, 2), [brass, brass]) { Shape = "#_/_#" };
        // Schrott: aufgeschüttet, was beim Abbauen wieder herauskommt
        ushort scrap = FurnishIds.MetalScrap, parts = FurnishIds.MetalParts;
        yield return new(no + 22, new ItemStack(FurnishIds.Scrap, 1), [scrap, parts]) { Shape = "##" };
        yield return new(no + 23, new ItemStack(FurnishIds.Scrap + 1, 1), [scrap, scrap, parts]) { Shape = "##/#_" };
        yield return new(no + 24, new ItemStack(FurnishIds.Scrap + 2, 1), [scrap, scrap, scrap, parts]) { Shape = "##/##" };
        yield return new(no + 25, new ItemStack(FurnishIds.Scrap + 3, 1), [scrap, scrap, scrap, scrap, parts]) { Shape = "_#_/#_#/#_#" };
        // Splitterbombe mit Schrott statt Nägeln, wie in der Vorlage
        yield return new(no + 26, new ItemStack(Blasting.Bombs.Block(Blasting.BombKind.Scrap), 8), [ItemIds.Cordage, scrap, Blasting.Bombs.Powder, Blasting.Bombs.IronOxide, ItemIds.Linen])
            { Shape = "_#_/###/_#_", Amounts = [1, 2, 4, 8, 1] };
        // Spielsteine: ein Barren gibt zwanzig, eingeschmolzen wird daraus wieder einer
        for (int i = 0; i < StoneMetals.Length; i++)
            yield return new(no + 30 + i, new ItemStack((ushort)(FurnishIds.Stone0 + i), StonesPerIngot), [Metals.Ingot(StoneMetals[i])], ToolKind.Chisel) { Shape = "T#" }; // Meißel über Barren: Metallbruch
        // Tafeln: ein Blech und Nägel; Metalle ohne Blech treibt der Hammer aus zwei Barren
        for (int m = 0; m < FurnishIds.PlaqueMetals.Length; m++)
        {
            var metal = FurnishIds.PlaqueMetals[m];
            var made = new ItemStack(FurnishIds.PlaqueId(m), 1);
            if (metal is Metal.Lead or Metal.Bismuth or Metal.Molybdochalkos)
                yield return new(no + 40 + m, made, [Metals.Ingot(metal), Metals.Ingot(metal), nails], ToolKind.Hammer) { Shape = "_T_/###" };
            else yield return new(no + 40 + m, made, [metal == Metal.Brass ? brass : Forging.Plate(metal), nails]) { Shape = "#/#" };
        }
        // Wandteppiche: Leinen in zwei Farben an einer Stange; je Block Fläche zwei Leinen
        for (int i = 0; i < Hangings.Old.Length; i++)
        {
            var h = Hangings.Old[i];
            if (!h.Cloth) continue;
            var (ground, figure) = HangingArt.Dyes(h.Key);
            yield return new(no + 100 + i, new ItemStack(h.First, 1), [stick, ItemIds.DyeOf(ground), ItemIds.Linen, ItemIds.DyeOf(figure)])
                { Shape = "_#_/###", Amounts = [h.Wide, 1, 2 * h.Cells, 1] };
        }
    }

    public const int StonesPerIngot = 20;

    /// <summary>Einheiten Metall in einem Spielstein (für den Tiegel); 0 bei allem anderen.</summary>
    public static int MeltUnits(ushort id, out Metal metal)
    {
        metal = FurnishIds.IsStone(id) ? StoneMetals[id - FurnishIds.Stone0] : Metal.Copper;
        return FurnishIds.IsStone(id) ? Casting.UnitsPerIngot / StonesPerIngot : 0;
    }

    // ---------------- Formen ----------------

    public override IReadOnlyList<ModelBox>? BlockModel(ushort id) => Models.FurnishBlock(id);

    public override IReadOnlyList<ModelBox>? ItemForm(ushort id) => Models.FurnishItem(id);

    // ---------------- Rechtsklick ----------------

    public override bool UseBlock(GameServer server, int player, BlockPos pos, ushort block, bool sneak) => FurnishIds.Is(block) && server.FurnishUse(player, pos, block, sneak);
}

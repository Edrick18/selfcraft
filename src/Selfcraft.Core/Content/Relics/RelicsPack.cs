using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Grid = Selfcraft.Core.Items.Recipes;
using T = Selfcraft.Core.Content.RelicTiles;

namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Relics (44): Schiffswracks (<see cref="Gen.ShipWrecks"/>), Tempelruinen (<see cref="Gen.TempleStructures"/>) und Fossilien (<see cref="Fossils"/>).
/// Kennungen in <see cref="RelicIds"/>.
/// </summary>
public sealed partial class RelicsPack : ContentPack
{
    public override ContentId Id => ContentId.Relics;

    public override ushort FirstItem => RelicIds.FirstItem;
    public override ushort FirstBlock => RelicIds.First;
    public override int FirstRecipe => RelicIds.FirstRecipe;
    public override int FirstProbe => RelicIds.FirstProbe;
    public override int ItemSpan => RelicIds.EndItem - RelicIds.FirstItem;
    public override int BlockSpan => RelicIds.End - RelicIds.First;
    public override int RecipeSpan => RelicIds.RecipeCount;

    public override int TileCount => T.Count;
    public override (byte R, byte G, byte B, byte A) Texel(int index, int x, int y) => TextureAtlas.RelicTexel(index, x, y);

    // ---------------- Gegenstände ----------------

    /// <summary>Striche, bis ein Pinsel abgenutzt ist: für rund 40 Fossilien.</summary>
    public const int BrushUses = 200;

    public override IEnumerable<ItemDef> Items() =>
    [
        new(RelicIds.Brush, "fossil_brush", "Pinsel", T.Tile(T.Hair), Tool: new ToolInfo(ToolKind.None, 1, BrushUses, ItemRegistry.FistDamage)),
        new(RelicIds.Shard, "fossil_shard", "Fossilbruchstück", T.Tile(T.Bone)),
    ];

    public override IReadOnlyList<ModelBox>? ItemForm(ushort id) => RelicIds.IsItem(id) ? Models.RelicThing(id) : null;

    public override IReadOnlyList<ModelBox>? BlockModel(ushort id) => Models.RelicBlock(id);

    // ---------------- Blöcke ----------------

    private static readonly (string Key, string Name, float Hardness, BlockMaterial Material)[] Stuff =
    [
        ("ship_planks", "Schiffsplanken", 1.6f, BlockMaterial.Wood), ("ship_planks_grown", "Bewachsene Schiffsplanken", 1.5f, BlockMaterial.Wood), ("ship_frame", "Spantenholz", 2.2f, BlockMaterial.Wood),
        ("ship_plate", "Rostiges Schiffsblech", 3.2f, BlockMaterial.Stone), ("ship_plate_grown", "Bewachsenes Schiffsblech", 3, BlockMaterial.Stone), ("ship_canvas", "Zerrissenes Segeltuch", 0.5f, BlockMaterial.None),
        ("ship_planks_icy", "Vereiste Schiffsplanken", 1.7f, BlockMaterial.Wood), ("ship_terracotta", "Alter Ton", 0.9f, BlockMaterial.Stone),
    ];

    private static readonly string[] HostKeys = ["limestone", "sandstone", "slate", "shale"], StageKeys = ["", "_carved", "_dusty", "_clean"], FamilyKeys = ["bone", "shell", "print"],
        HostNames = ["Kalkstein", "Sandstein", "Schiefer", "Schieferton"], FamilyNames = ["Knochen", "Versteinerung", "Abdruck"],
        WallKeys = ["ammonite", "ammonite_big", "trilobite", "sea_lily", "fern", "fish", "dragonfly", "leaf"];

    public override IEnumerable<BlockDef> Blocks()
    {
        for (int i = 0; i < Stuff.Length; i++)
        {
            var (key, name, hardness, material) = Stuff[i];
            ushort id = (ushort)(RelicIds.ShipPlanks + i);
            int tile = T.Tile(T.Stuff + i);
            yield return new BlockDef(id, key, name, RenderKind.Opaque, true, hardness, id, tile, tile, tile) { Material = material };
        }
        for (int i = 0; i < 8; i++) // vergeben wird sie nie: Wer sie zerschlägt, behält die Planken
            yield return new BlockDef((ushort)(RelicIds.SeaChest + i), i < 4 ? i == 0 ? "sea_chest" : $"sea_chest_{i}" : i == 4 ? "sea_chest_open" : $"sea_chest_open_{i - 4}", i < 4 ? "Versunkene Kiste" : "Leere versunkene Kiste",
                RenderKind.Model, true, 1.4f, RelicIds.ShipPlanks, T.Tile(1), T.Tile(1), T.Tile(1)) { Material = BlockMaterial.Wood, Box = (0, 0, 2, 16, 12, 14), Interactable = i < 4 };
        for (int i = 0; i < RelicIds.Plinths; i++)
        {
            ushort id = (ushort)(RelicIds.Plinth + i);
            int side = T.Tile(T.Plinth + i * 2), top = side + 1;
            yield return new BlockDef(id, new[] { "plinth_wood", "plinth_stone", "plinth_marble" }[i], new[] { "Holzsockel", "Steinsockel", "Marmorsockel" }[i], RenderKind.Opaque, true, i == 0 ? 1.5f : 2.4f, id, top, side, top)
                { Material = i == 0 ? BlockMaterial.Wood : BlockMaterial.Stone };
        }
        for (int host = 0; host < RelicIds.HostCount; host++)
        for (int family = 0; family < RelicIds.Families; family++)
        for (int stage = 0; stage < RelicIds.Stages; stage++)
        {
            int tile = T.Tile(T.Buried + host * RelicIds.Families + family);
            yield return new BlockDef(RelicIds.FossilId(host, (FossilFamily)family, (FossilStage)stage), $"fossil_{HostKeys[host]}_{FamilyKeys[family]}{StageKeys[stage]}", $"{FamilyNames[family]} im {HostNames[host]}",
                stage == 0 ? RenderKind.Opaque : RenderKind.Model, true, 2.2f, RelicIds.Shard, tile, tile, tile)
                { Material = BlockMaterial.Stone, Interactable = true, Box = stage <= 1 ? ((byte)0, (byte)0, (byte)0, (byte)16, (byte)16, (byte)16) : ((byte)1, (byte)0, (byte)1, (byte)15, (byte)15, (byte)15) };
        }
        for (int kind = 0; kind < RelicIds.WallKinds; kind++)
        for (int f = 0; f < 4; f++)
        {
            (byte, byte, byte, byte, byte, byte) box = f switch { 0 => (2, 1, 0, 14, 15, 3), 1 => (13, 1, 2, 16, 15, 14), 2 => (2, 1, 13, 14, 15, 16), _ => (0, 1, 2, 3, 15, 14) };
            int tile = T.Tile(kind < 4 ? T.Shell : T.Print + kind - 4);
            yield return new BlockDef((ushort)(RelicIds.WallOf(kind) + f), f == 0 ? $"fossil_{WallKeys[kind]}" : $"fossil_{WallKeys[kind]}_{f}", Fossils.WallNames[kind], RenderKind.Model, false, 0.4f, RelicIds.WallOf(kind), tile, tile, tile)
                { Material = BlockMaterial.Stone, Box = box };
        }
        for (int part = 0; part < RelicIds.Parts; part++)
        for (int f = 0; f < 4; f++)
            yield return new BlockDef(RelicIds.PartId(part, f), f == 0 ? $"skeleton_{part}" : $"skeleton_{part}_{f}", Fossils.NameOf(part), RenderKind.Model, false, 0.4f, RelicIds.PartId(part), T.Tile(T.Bone), T.Tile(T.Bone), T.Tile(T.Bone))
                { Material = BlockMaterial.Stone, Box = (1, 0, 1, 15, 15, 15), NeedsSupport = true };
    }

    // ---------------- Stapel ----------------

    public override IEnumerable<(int Size, ushort[] Items)> StackRows() =>
    [
        (4, [.. Enumerable.Range(0, RelicIds.Parts).Select(i => RelicIds.PartId(i))]),
        (8, [.. Enumerable.Range(0, RelicIds.WallKinds).Select(RelicIds.WallOf)]),
    ];

    public override IEnumerable<ushort> WholeStacks() => [RelicIds.Shard];

    // ---------------- Rezepte ----------------

    public override IEnumerable<Recipe> Recipes()
    {
        int no = FirstRecipe;
        Recipe R(ushort output, int count, string shape, ushort[] inputs, ToolKind tool = ToolKind.None) => new(no++, new ItemStack(output, count), inputs, tool) { Shape = shape };

        yield return R(RelicIds.Brush, 1, "T#/_#/_#", [ItemIds.Feather, ItemIds.DryGrass, ItemIds.Bone], ToolKind.Knife);
        yield return R(RelicIds.Plinth, 2, "###/#T#", [Grid.AnyBoard, Grid.AnyBoard, Grid.AnyBoard, Grid.AnyPlanks, Grid.AnyPlanks], ToolKind.Saw);
        yield return R(RelicIds.Plinth + 1, 2, "T_/##", [Grid.AnyRockWall, Grid.AnyRockWall], ToolKind.Chisel);
        yield return R(RelicIds.Plinth + 2, 2, "T##", [Rocks.Marble, Rocks.Marble], ToolKind.Chisel);
        // Was man nicht ausstellt: Bruchstücke zu Dünger, altes Schiffsholz in den Ofen
        yield return R(ItemIds.BoneMeal, 1, "T_/##", [RelicIds.Shard, RelicIds.Shard], ToolKind.Hammer);
        yield return R(ItemIds.Firewood, 3, "T#", [RelicIds.ShipPlanks], ToolKind.Axe);
        yield return R(ItemIds.Firewood, 3, "T#", [RelicIds.ShipFrame], ToolKind.Axe);
    }

    // ---------------- Server ----------------

    public override bool UseBlock(GameServer server, int player, BlockPos pos, ushort block, bool sneak) => RelicIds.Is(block) && server.UseRelics(player, pos, block);
}

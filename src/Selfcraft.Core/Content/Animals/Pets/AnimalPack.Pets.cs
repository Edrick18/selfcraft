using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content.Animals;

// Haustiere im Paket Animals: Halsband, Leckerli, Pfeife, Körbchen, Hütte, Napf und Mausefalle.
public sealed partial class AnimalPack
{
    public override int TileCount => PetArt.Count + PastureArt.Count;

    public override (byte R, byte G, byte B, byte A) Texel(int index, int x, int y) =>
        index < PetArt.Count ? PetArt.Texel(index, x, y) : PastureArt.Texel(index - PetArt.Count, x, y);

    private IEnumerable<ItemDef> PetItems() =>
    [
        new(PetIds.Collar, "pet_collar", "Halsband", FirstTile + PetArt.Strap),
        new(PetIds.Treat, "pet_treat", "Leckerli", FirstTile + PetArt.Biscuit),
        new(PetIds.Whistle, "pet_whistle", "Hundepfeife", FirstTile + PetArt.Ivory),
    ];

    public override IEnumerable<BlockDef> Blocks()
    {
        int t = FirstTile;
        yield return new(PetIds.Basket, "pet_basket", "Körbchen", RenderKind.Model, false, 0.4f, PetIds.Basket, t + PetArt.Wicker, t + PetArt.Cushion, t + PetArt.Wicker)
        { Material = BlockMaterial.Plant, NeedsSupport = true, Box = (0, 0, 0, 16, 4, 16), ItemTile = t + PetArt.Wicker };
        for (int f = 0; f < 4; f++)
            yield return new((ushort)(PetIds.Kennel + f), f == 0 ? "dog_kennel" : $"dog_kennel_{f}", "Hundehütte", RenderKind.Model, false, 1.2f, PetIds.Kennel, t + PetArt.Board, t + PetArt.Shingle, t + PetArt.Board)
            { Material = BlockMaterial.Wood, NeedsSupport = true, Box = (0, 0, 0, 16, 16, 16), ItemTile = t + PetArt.Board };
        for (int n = 0; n <= PetIds.BowlPortions; n++)
            yield return new((ushort)(PetIds.Bowl + n), n == 0 ? "pet_bowl" : $"pet_bowl_{n}", "Futternapf", RenderKind.Model, false, 0.2f, PetIds.Bowl, t + PetArt.Turned, t + PetArt.Turned, t + PetArt.Turned)
            { Material = BlockMaterial.Wood, NeedsSupport = true, Interactable = true, Box = (4, 0, 4, 12, 3, 12), ItemTile = t + PetArt.Turned };
        string[] states = ["", "_set", "_full"];
        for (int k = 0; k < 12; k++)
        {
            string key = "mouse_trap" + states[k / 4] + (k % 4 == 0 ? "" : "_" + k % 4);
            (byte, byte, byte, byte, byte, byte) box = k % 2 == 1 ? ((byte)3, (byte)0, (byte)5, (byte)13, (byte)3, (byte)11) : ((byte)5, (byte)0, (byte)3, (byte)11, (byte)3, (byte)13);
            yield return new((ushort)(PetIds.Trap + k), key, "Mausefalle", RenderKind.Model, false, 0.2f, PetIds.Trap, t + PetArt.TrapWood, t + PetArt.TrapWood, t + PetArt.TrapWood)
            { Material = BlockMaterial.Wood, NeedsSupport = true, Interactable = true, Box = box, ItemTile = t + PetArt.TrapWood };
        }
        foreach (var d in PastureBlocks.All(t + PetArt.Count)) yield return d; // Draht- und Weidezäune
    }

    public override IReadOnlyList<ModelBox>? BlockModel(ushort id) => PetModels.Block(id, FirstTile);

    private static IEnumerable<Recipe> PetRecipes()
    {
        int no = PetIds.FirstRecipe;
        ushort board = Core.Items.Recipes.AnyBoard, stick = ItemIds.Stick, cord = ItemIds.Cordage;
        yield return new(no++, new ItemStack(PetIds.Collar, 1), [ItemIds.Leather, cord], ToolKind.Knife) { Shape = "#T/_#" };
        // Pfeife aus einem Röhrenknochen; die Schnur zum Umhängen hält sie von anderem Schnitzwerk fern
        yield return new(no++, new ItemStack(PetIds.Whistle, 1), [ItemIds.Bone, cord], ToolKind.Knife) { Shape = "#T/#_" };
        yield return new(no++, new ItemStack(PetIds.Treat, 6), [ItemIds.CookedMeat, ItemIds.Flour]) { Shape = "#/#" };
        yield return new(no++, new ItemStack(PetIds.Treat, 6), [ItemIds.CookedPoultry, ItemIds.Flour]) { Shape = "#/#" };
        yield return new(no++, new ItemStack(PetIds.Basket, 1), [stick, ItemIds.DryGrass, stick, stick, stick, stick]) { Shape = "###/###", Amounts = [2, 8, 2, 2, 2, 2] };
        yield return new(no++, new ItemStack(PetIds.Kennel, 1), [board, board, board, board, board, ItemIds.DryGrass, board]) { Shape = "_#_/###/###", Amounts = [4, 2, 2, 2, 2, 6, 2] };
        yield return new(no++, new ItemStack(PetIds.Bowl, 1), [board], ToolKind.Knife) { Shape = "T_/_#" };
        yield return new(no, new ItemStack(PetIds.Trap, 2), [stick, cord, stick, board]) { Shape = "###/_#_", Amounts = [1, 2, 1, 1] };
    }

    private static (int Size, ushort[] Items)[] PetStacks =>
    [
        (1, [PetIds.Kennel, PetIds.Whistle]),
        (8, [PetIds.Basket, PetIds.Bowl, PetIds.Collar]),
        (16, [PetIds.Trap]),
    ];

    public override IEnumerable<ushort> WholeStacks() => [PetIds.Treat, // wie Fleisch und Brot
        PastureIds.Wire, PastureIds.MeshRoll, PastureIds.BarbedWire, PastureIds.Tape, PastureIds.Knob, PastureIds.Sign]; // wie Kupferdraht

    private static string? PetSource(ushort id) => PetIds.ItemOf(id) switch
    {
        PetIds.Collar => "Legst du deinem Hund oder deiner Katze mit Rechtsklick um; dabei bekommt das Tier seinen Namen. Im Färbebad nimmt es Farbe an, die Schere nimmt es wieder ab",
        PetIds.Treat => "Gibst du als Belohnung, gleich nachdem dein Hund etwas gut gemacht hat: So lernt er es schneller. Streuner locken sie an",
        PetIds.Whistle => "Ruft deine Hunde zu dir. Mit Umschalt treiben sie das Vieh zusammen",
        PetIds.Basket => "Schlafplatz für Katze und Hund",
        PetIds.Kennel => "Schlafplatz für den Hund; was er bewacht, liegt rundherum",
        PetIds.Bowl => "Füllst du mit Rechtsklick und Fleisch, Fisch oder Eiern; drei Portionen passen hinein",
        PetIds.Trap => "Spannst du mit einem Korn oder etwas Käse in der Hand und stellst sie neben das Getreide",
        _ => null,
    };

    public override void Tick(GameServer server)
    {
        server.TickPets();
        server.TickPasture();
    }

    public override bool UseBlock(GameServer server, int player, BlockPos pos, ushort block, bool sneak) =>
        server.UsePetBlock(player, pos, block, sneak) || server.UsePasture(player, pos, block, sneak);
}

using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using T = Selfcraft.Core.Content.SteelTiles;

namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Steel (32): Eisen und Stahl in großen Mengen. Puddelofen, Bessemerbirne mit Lagerböcken, Kokille, Gießpfanne und Rührhaken, dazu das Supraleiterkabel der
/// Moderne. Die Aufträge des Fertigers an Maschinen (Server/GameServer.Cells.Machines.cs) speichern hier mit. Kennungen in <see cref="SteelIds"/>.
/// </summary>
public sealed partial class SteelPack : ContentPack
{
    public override ContentId Id => ContentId.Steel;

    // eigene Bereiche hinter denen der anderen Pakete
    public override ushort FirstItem => SteelIds.FirstItem;
    public override ushort FirstBlock => SteelIds.First;
    public override int FirstRecipe => SteelIds.FirstRecipe;
    public override int FirstProbe => SteelIds.FirstProbe;
    public override int ItemSpan => SteelIds.EndItem - SteelIds.FirstItem;
    public override int BlockSpan => SteelIds.End - SteelIds.First;
    public override int RecipeSpan => SteelIds.Recipes;

    // ---------------- Gegenstände ----------------

    public override IEnumerable<ItemDef> Items() =>
    [
        new(SteelIds.Rabble, "rabble", "Rührhaken", T.Icon(SteelIds.Rabble)),
        new(SteelIds.EmptyLadle, "foundry_ladle", "Gießpfanne", T.Icon(SteelIds.EmptyLadle)),
        new(SteelIds.FullLadle, "foundry_ladle_full", "Gießpfanne mit Roheisen", T.Icon(SteelIds.FullLadle)),
    ];

    public override IReadOnlyList<ModelBox>? ItemForm(ushort id) => Models.SteelForm(id);

    public override IReadOnlyList<ModelBox>? BlockModel(ushort id) => Models.SteelBlock(id);

    // ---------------- Blöcke ----------------

    public override IEnumerable<BlockDef> Blocks()
    {
        // Supraleiterkabel: ein Kabel wie die anderen (Blocks.Electric.cs)
        int sheath = T.Tile(T.Sheath);
        for (int m = 0; m < 6; m++)
        {
            ushort id = (ushort)(SteelIds.Cable + m);
            yield return new BlockDef(id, m == 0 ? "superconductor_cable" : $"superconductor_cable_{m}", "Supraleiterkabel", RenderKind.Model, false, 0.15f, SteelIds.Cable, sheath, sheath, sheath)
                { ItemTile = T.Icon(SteelIds.Cable), Box = CableBox(Cables.Mounts[m]) };
        }

        int brick = BlockRegistry.TileOvBrick, vault = BlockRegistry.TileOvFire;
        foreach (var (first, key, name, light) in ((ushort, string, string, byte)[])
                 [(SteelIds.Firebox, "puddling_firebox", "Feuerung des Puddelofens", 13), (SteelIds.Hearth, "puddling_hearth", "Herd des Puddelofens", 11), (SteelIds.Flue, "puddling_flue", "Fuchs des Puddelofens", 4)])
            for (int n = 0; n < 8; n++)
                yield return new BlockDef((ushort)(first + n), n == 0 ? key : $"{key}_{n}", n < 4 ? name : $"{name} (brennt)", RenderKind.Model, true, 3, first, vault, brick, brick)
                    { Material = BlockMaterial.Stone, Interactable = true, LightEmission = n < 4 ? (byte)0 : light, ItemTile = T.Icon(first) };

        int cast = T.Tile(T.Cast), shell = T.Tile(T.Shell), mold = T.Tile(T.MoldIron);
        for (int n = 0; n < 8; n++)
            yield return new BlockDef((ushort)(SteelIds.Stand + n), n == 0 ? "converter_stand" : $"converter_stand_{n}", "Lagerbock", RenderKind.Model, true, 3, SteelIds.Stand, cast, cast, cast)
                { Material = BlockMaterial.Stone, Interactable = true, ItemTile = T.Icon(SteelIds.Stand) };
        for (int n = 0; n < 16; n++)
            yield return new BlockDef((ushort)(SteelIds.Vessel + n), n == 0 ? "converter" : $"converter_{n}", n < 8 ? "Konverter" : "Konverter (bläst)", RenderKind.Model, true, 3.5f, SteelIds.Vessel, shell, shell, shell)
                { Material = BlockMaterial.Stone, Interactable = true, LightEmission = n < 8 ? (byte)0 : (byte)15, ItemTile = T.Icon(SteelIds.Vessel) };
        for (int n = 0; n < 8; n++)
            yield return new BlockDef((ushort)(SteelIds.Mold + n), n == 0 ? "ingot_mold_iron" : $"ingot_mold_iron_{n}", n < 4 ? "Kokille" : "Kokille (glüht)", RenderKind.Model, true, 2.5f, SteelIds.Mold, mold, mold, mold)
                { Material = BlockMaterial.Stone, Interactable = true, NeedsSupport = true, LightEmission = n < 4 ? (byte)0 : (byte)9, Box = (0, 0, 0, 16, 10, 16), ItemTile = T.Icon(SteelIds.Mold) };
    }

    /// <summary>Auswahlkasten eines Kabels an dieser Seite: vier Pixel dick, fast so breit wie der Block.</summary>
    private static (byte, byte, byte, byte, byte, byte) CableBox(int mount)
    {
        Span<byte> lo = [1, 1, 1], hi = [15, 15, 15];
        (lo[mount >> 1], hi[mount >> 1]) = (mount & 1) == 0 ? ((byte)12, (byte)16) : ((byte)0, (byte)4);
        return (lo[0], lo[1], lo[2], hi[0], hi[1], hi[2]);
    }

    // ---------------- Stapel ----------------

    public override IEnumerable<(int Size, ushort[] Items)> StackRows() =>
    [
        (1, [SteelIds.Rabble, SteelIds.EmptyLadle, SteelIds.FullLadle, SteelIds.Vessel]),
        (4, [SteelIds.Stand]),
        (16, [SteelIds.Firebox, SteelIds.Hearth, SteelIds.Flue, SteelIds.Mold]),
    ];

    // ---------------- Rezepte ----------------

    private static Recipe R(int id, ushort output, int count, string shape, params (ushort Item, int Count)[] parts) =>
        new(SteelIds.FirstRecipe + id, new ItemStack(output, count), [.. parts.Select(p => p.Item)]) { Shape = shape, Amounts = [.. parts.Select(p => p.Count)] };

    public override IEnumerable<Recipe> Recipes()
    {
        ushort iron = Metals.Ingot(Metal.Iron);
        yield return R(0, SteelIds.Cable, 6, "###/_#_", ((ushort)ItemIds.StainlessSheet, 2), (Metals.Ingot(Metal.Silver), 1), (ItemIds.CopperWire, 4), (EpochIds.Ceramic, 1));
        yield return R(1, SteelIds.Firebox, 1, "##/##", (ItemIds.FireBrick, 6), (ItemIds.Mortar, 2), (iron, 1), (ItemIds.IronPlate, 1));
        yield return R(2, SteelIds.Hearth, 1, "##/##", (ItemIds.FireBrick, 8), (ItemIds.Mortar, 2), (ItemIds.PigIron, 2), (ItemIds.IronPlate, 2));
        yield return R(3, SteelIds.Flue, 1, "##/##", (ItemIds.FireBrick, 4), (ItemIds.Mortar, 2), (ItemIds.Brick, 4), (ItemIds.IronPlate, 1));
        yield return new Recipe(SteelIds.FirstRecipe + 4, new ItemStack(SteelIds.Rabble, 1), [iron, ItemIds.Stick], ToolKind.Hammer) { Shape = "T#/_#", Amounts = [2, 1] };
        yield return R(5, SteelIds.Stand, 2, "##/##", (ItemIds.PigIron, 8), (ItemIds.CastIronPipe, 2), (ItemIds.CastIronGear, 2), (iron, 2));
        yield return R(6, SteelIds.Vessel, 1, "##/##", (ItemIds.BoilerPlate, 6), (ItemIds.CastIronPipe, 1), (ItemIds.FireBrick, 6), (ItemIds.FireClay, 4));
        yield return R(7, SteelIds.Mold, 1, "#/#", (ItemIds.PigIron, 5), (ItemIds.IronPlate, 1));
        yield return R(8, SteelIds.EmptyLadle, 1, "#_#/_#_", (ItemIds.IronPlate, 3), (iron, 1), (ItemIds.FireClay, 2));
    }

    // ---------------- Server ----------------

    public override bool UseBlock(GameServer server, int player, BlockPos pos, ushort block, bool sneak) => server.UseSteel(player, pos, block);

    public override JsonNode? SaveWorld(GameServer server) => server.SaveMachineJobs() is { } jobs ? new JsonObject { ["machines"] = jobs } : null;

    public override void LoadWorld(GameServer server, JsonElement data)
    {
        if (data.TryGetProperty("machines", out var jobs)) server.LoadMachineJobs(jobs);
    }
}

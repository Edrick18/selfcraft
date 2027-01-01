using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Spans (35): Wege über Schluchten. Hängebrücken aus Hanf, Kette und Stahlseil, Zugbrücken, Seilbahnen mit Laufrolle, Gondel und Lastkorb, Wurfhaken.
/// Kennungen in <see cref="SpanIds"/>, die gespannten Dinge selbst in <see cref="SpanMap"/>.
/// </summary>
public sealed partial class SpanPack : ContentPack
{
    public override ContentId Id => ContentId.Spans;

    // eigene Bereiche, abgezwackt von Homeware
    public override ushort FirstItem => SpanIds.FirstItem;
    public override ushort FirstBlock => SpanIds.First;
    public override int FirstRecipe => SpanIds.FirstRecipe;
    public override int FirstProbe => SpanIds.FirstProbe;
    public override int ItemSpan => SpanIds.EndItem - SpanIds.FirstItem;
    public override int BlockSpan => SpanIds.End - SpanIds.First;
    public override int RecipeSpan => SpanIds.Recipes;

    // ---------------- Kacheln ----------------

    /// <summary>Gedrehtes Stahlseil, lackiertes Blech der Gondel, geschmiedetes Eisen der Ketten und Beschläge, Hanfseil mit Schlag.</summary>
    public const int SteelRopeTile = 0, Paint = 1, Forged = 2, Hemp = 3;

    public override int TileCount => 4;

    public static int Tile(int k) => ContentPacks.Of(ContentId.Spans).FirstTile + k;

    public override (byte R, byte G, byte B, byte A) Texel(int index, int x, int y)
    {
        // ein ruhiges, nahtloses Rauschen aus der Stelle
        static double Noise(int seed, int x, int y)
        {
            uint h = (uint)(seed * 374761393 + (x & 31) * 668265263 + (y & 31) * 2147483647);
            h = (h ^ h >> 13) * 1274126177;
            return ((h ^ h >> 16) & 1023) / 1023.0 - 0.5;
        }
        static (byte, byte, byte, byte) Rgb(double r, double g, double b) =>
            ((byte)System.Math.Clamp(r, 0, 255), (byte)System.Math.Clamp(g, 0, 255), (byte)System.Math.Clamp(b, 0, 255), 255);
        double n = Noise(index + 1, x, y), soft = (Noise(index + 9, x / 4, y / 4) + Noise(index + 17, x / 8, y / 8)) * 0.6;
        switch (index)
        {
            case SteelRopeTile: // Litzen laufen schräg um das Seil, dazwischen dunkle Fugen
            case Hemp:
            {
                int across = (x + y) % 8;
                double round = System.Math.Sin((across + 0.5) / 8 * System.Math.PI), fibre = Noise(41, (x - y) & 31, (x + y) / 8 & 31);
                return index == SteelRopeTile
                    ? Rgb(64 + round * 92 + n * 16 + fibre * 14, 68 + round * 94 + n * 16 + fibre * 14, 74 + round * 96 + n * 16 + fibre * 14)
                    : Rgb(122 + round * 92 + n * 18 + fibre * 24, 102 + round * 84 + n * 17 + fibre * 22, 68 + round * 66 + n * 14 + fibre * 18);
            }
            case Paint: // roter Lack auf Blech, unten etwas stumpfer, feine Kratzer bis aufs Metall
            {
                bool scratch = Noise(5, x * 3, y / 6) > 0.485;
                double wear = soft * 10 + n * 6;
                return scratch ? Rgb(176 + wear, 168 + wear, 160 + wear) : Rgb(158 + wear, 42 + wear * 0.6, 34 + wear * 0.5);
            }
            default: // geschmiedetes Eisen: Hammerschlag und eine Spur Rost
            {
                double dent = Noise(23, x / 3, y / 3) * 20, rust = System.Math.Max(0, Noise(29, x / 2, y / 2) - 0.3) * 60;
                return Rgb(76 + dent + n * 12 + rust, 76 + dent + n * 12 + rust * 0.25, 80 + dent + n * 12 - rust * 0.3);
            }
        }
    }

    // ---------------- Gegenstände ----------------

    public override IEnumerable<ItemDef> Items() =>
    [
        new(SpanIds.Chain, "iron_chain", "Eisenkette", FirstTile + Forged),
        new(SpanIds.SteelRope, "steel_rope", "Stahlseil", FirstTile + SteelRopeTile),
        new(SpanIds.Trolley, "cable_trolley", "Laufrolle", FirstTile + Forged),
        new(SpanIds.Gondola, "cable_gondola", "Seilbahngondel", FirstTile + Paint),
        new(SpanIds.Basket, "cargo_basket", "Lastkorb", FirstTile + Forged),
        new(SpanIds.Grapple, "grappling_hook", "Wurfhaken", FirstTile + Hemp),
    ];

    public override IReadOnlyList<ModelBox>? ItemForm(ushort id) => Models.SpanItem(id);

    public override IReadOnlyList<ModelBox>? BlockModel(ushort id) => Models.SpanBlock(id);

    // ---------------- Blöcke ----------------

    public override IEnumerable<BlockDef> Blocks()
    {
        int wood = BlockRegistry.TileLogSide, end = BlockRegistry.TileLogTop, planks = BlockRegistry.TilePlanks, iron = FirstTile + Forged;
        yield return new BlockDef(SpanIds.Post, "bridge_post", "Brückenpfosten", RenderKind.Model, true, 1.5f, SpanIds.Post, end, wood, end)
            { Material = BlockMaterial.Wood, NeedsSupport = true, Interactable = true, Box = (5, 0, 5, 11, 16, 11) };
        yield return new BlockDef(SpanIds.IronPost, "iron_bridge_post", "Eiserner Brückenpfosten", RenderKind.Model, true, 2.5f, SpanIds.IronPost, iron, iron, iron)
            { Material = BlockMaterial.Stone, NeedsSupport = true, Interactable = true, Box = (5, 0, 5, 11, 16, 11) };
        for (int f = 0; f < 4; f++)
            yield return new BlockDef((ushort)(SpanIds.Hinge + f), f == 0 ? "drawbridge_hinge" : $"drawbridge_hinge_{f}", "Scharnierbalken", RenderKind.Model, true, 2, SpanIds.Hinge, planks, wood, wood)
                { Material = BlockMaterial.Wood, Interactable = true };
        for (int f = 0; f < 4; f++)
            yield return new BlockDef((ushort)(SpanIds.Pulley + f), f == 0 ? "chain_pulley" : $"chain_pulley_{f}", "Kettenrolle", RenderKind.Model, true, 1.5f, SpanIds.Pulley, iron, iron, iron)
                { Material = BlockMaterial.Stone, Box = (2, 1, 2, 14, 16, 14) };
        for (int f = 0; f < 4; f++)
            yield return new BlockDef((ushort)(SpanIds.Winch + f), f == 0 ? "bridge_winch" : $"bridge_winch_{f}", "Brückenwinde", RenderKind.Model, true, 2, SpanIds.Winch, planks, wood, wood)
                { Material = BlockMaterial.Wood, Interactable = true };
        for (int f = 0; f < 4; f++)
            yield return new BlockDef((ushort)(SpanIds.Support + f), f == 0 ? "cable_support" : $"cable_support_{f}", "Seilstütze", RenderKind.Model, true, 1.5f, SpanIds.Support, end, wood, end)
                { Material = BlockMaterial.Wood, Interactable = true, Box = (4, 0, 4, 12, 16, 12) };
        for (int f = 0; f < 4; f++)
            yield return new BlockDef((ushort)(SpanIds.SteelSupport + f), f == 0 ? "steel_cable_support" : $"steel_cable_support_{f}", "Seilstütze aus Stahl", RenderKind.Model, true, 2.5f, SpanIds.SteelSupport, iron, iron, iron)
                { Material = BlockMaterial.Stone, Interactable = true, Box = (4, 0, 4, 12, 16, 12) };
        for (int f = 0; f < 4; f++)
            yield return new BlockDef((ushort)(SpanIds.Drive + f), f == 0 ? "cableway_drive" : $"cableway_drive_{f}", "Seilbahnantrieb", RenderKind.Model, true, 3, SpanIds.Drive, iron, iron, iron)
                { Material = BlockMaterial.Stone, Interactable = true };
        for (int f = 0; f < 4; f++)
            yield return new BlockDef((ushort)(SpanIds.Turn + f), f == 0 ? "cableway_turn" : $"cableway_turn_{f}", "Umlenkstation", RenderKind.Model, true, 3, SpanIds.Turn, iron, iron, iron)
                { Material = BlockMaterial.Stone, Interactable = true };
    }

    // ---------------- Stapel ----------------

    public override IEnumerable<(int Size, ushort[] Items)> StackRows() =>
    [
        (1, [SpanIds.Gondola, SpanIds.Basket]),
        (4, [SpanIds.Grapple, SpanIds.Trolley]),
        (16, [SpanIds.Winch, SpanIds.Drive, SpanIds.Turn, SpanIds.Support, SpanIds.SteelSupport, SpanIds.Pulley, SpanIds.Chain, SpanIds.SteelRope]),
    ];

    public override IEnumerable<ushort> WholeStacks() => [SpanIds.Post, SpanIds.IronPost, SpanIds.Hinge];

    // ---------------- Rezepte ----------------

    private static Recipe R(int id, ushort output, int count, string shape, params (ushort Item, int Count)[] parts) =>
        new(SpanIds.FirstRecipe + id, new ItemStack(output, count), [.. parts.Select(p => p.Item)]) { Shape = shape, Amounts = [.. parts.Select(p => p.Count)] };

    public override IEnumerable<Recipe> Recipes()
    {
        ushort iron = Metals.Ingot(Metal.Iron), steel = Metals.Ingot(Metal.Steel), log = Core.Items.Recipes.AnyLog, board = Core.Items.Recipes.AnyBoard, rope = ItemIds.Rope;
        yield return R(0, SpanIds.Post, 2, "#/#", (rope, 1), (log, 1));
        yield return R(1, SpanIds.IronPost, 2, "#/#", (iron, 1), (ItemIds.IronPlate, 1));
        yield return new Recipe(SpanIds.FirstRecipe + 2, new ItemStack(SpanIds.Chain, 6), [iron, iron, iron], ToolKind.Hammer) { Shape = "T#_/_##" };
        yield return R(3, SpanIds.SteelRope, 8, "###", (steel, 1), (rope, 1), (steel, 1));
        yield return R(4, SpanIds.Hinge, 2, "#_#/_#_", (iron, 1), (iron, 1), (log, 2));
        yield return R(5, SpanIds.Pulley, 1, "#/#", (ItemIds.IronPlate, 1), (iron, 1));
        yield return R(6, SpanIds.Winch, 1, "###/#_#", (board, 2), (log, 1), (board, 2), (iron, 1), (BlockIds.Axle, 1));
        yield return R(7, SpanIds.Support, 1, "##/_#", (board, 2), (rope, 1), (log, 1));
        yield return R(8, SpanIds.SteelSupport, 1, "##/_#", (ItemIds.SteelPlate, 1), (iron, 1), (steel, 1));
        yield return R(9, SpanIds.Turn, 1, "##/##", (ItemIds.SteelPlate, 1), (ItemIds.CastIronGear, 1), (iron, 2), (steel, 1));
        yield return R(10, SpanIds.Drive, 1, "##/##", (SpanIds.Turn, 1), (ItemIds.CastIronGear, 2), (BlockIds.Axle, 1), (ItemIds.IronPlate, 2));
        yield return R(11, SpanIds.Trolley, 1, "#/#", (ItemIds.IronPlate, 1), (ItemIds.Stick, 1));
        yield return R(12, SpanIds.Gondola, 1, "_#_/###", (SpanIds.Trolley, 2), (ItemIds.SteelPlate, 2), (board, 4), (ItemIds.SteelPlate, 2));
        yield return R(13, SpanIds.Basket, 1, "_#_/#_#", (SpanIds.Trolley, 1), (ItemIds.IronPlate, 2), (ItemIds.IronPlate, 2));
        yield return R(14, SpanIds.Grapple, 1, "##_/_##", (iron, 1), (iron, 1), (rope, 2), (rope, 2));
    }

    // ---------------- Nachrichten ----------------

    public override ContentMsg? ReadMessage(byte kind, BinaryReader r) => kind switch
    {
        SpanActMsg.Number => SpanActMsg.Read(r),
        BridgeMsg.Number => BridgeMsg.Read(r),
        FlapMsg.Number => FlapMsg.Read(r),
        CableMsg.Number => CableMsg.Read(r),
        CarMsg.Number => CarMsg.Read(r),
        HookMsg.Number => HookMsg.Read(r),
        SpanGoneMsg.Number => SpanGoneMsg.Read(r),
        SpanStartMsg.Number => SpanStartMsg.Read(r),
        HookFlightMsg.Number => HookFlightMsg.Read(r),
        _ => null,
    };

    public override void Receive(GameServer server, int player, ContentMsg msg)
    {
        if (msg is SpanActMsg act) server.SpanAction(player, act);
    }

    public override void Apply(GameClient client, ContentMsg msg) => client.ApplySpans(msg);

    // ---------------- Server ----------------

    public override void Tick(GameServer server) => server.TickSpans();

    public override void PlayerJoined(GameServer server, int player) => server.SpansJoined(player);

    public override void PlayerLeaves(GameServer server, int player) => server.SpansLeft(player);

    public override void PlayerDied(GameServer server, int player) => server.SpansDied(player);

    public override JsonNode? SaveWorld(GameServer server) => server.SaveSpans();

    public override void LoadWorld(GameServer server, JsonElement data) => server.LoadSpans(data);
}

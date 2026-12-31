using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content.Wool;

/// <summary>
/// Paket Wool (32): vom Schaf zum Tuch. Scheren (GameServer.Shear.cs), waschen, kardieren, spinnen, färben, weben und walken, von Hand, an Spinnrad und Webstühlen und an der
/// Welle. Kennungen in <see cref="WoolIds"/>, Arbeitsgänge in <see cref="WoolWorks"/>, Kleider in <see cref="WoolClothes"/>, Formen in Models.Wool.cs. Vintage Story hat keine
/// Wolle vom Schaf: Aufbau, Mengen und Zeiten sind eigene, ausgerichtet an der Leinenkette.
/// </summary>
public sealed partial class WoolPack : ContentPack
{
    public override ContentId Id => ContentId.Wool;

    // eigene Bereiche hinter denen der anderen Pakete
    public override ushort FirstItem => WoolIds.FirstItem;
    public override ushort FirstBlock => WoolIds.First;
    public override int FirstRecipe => WoolIds.FirstRecipe;
    public override int FirstProbe => WoolIds.FirstProbe;
    public override int ItemSpan => WoolIds.EndItem - WoolIds.FirstItem;
    public override int BlockSpan => WoolIds.End - WoolIds.First;
    public override int RecipeSpan => WoolIds.Recipes;

    public override IEnumerable<ItemDef> Items() =>
    [
        new(WoolIds.RawWool, "raw_wool", "Rohwolle", WoolTiles.Of(WoolStuff.Fibre)),
        new(WoolIds.Washed, "washed_wool", "Gewaschene Wolle", WoolTiles.Of(WoolStuff.Fibre)),
        new(WoolIds.Roving, "carded_wool", "Kardierte Wolle", WoolTiles.Of(WoolStuff.Fibre)),
        new(WoolIds.Yarn, "wool_yarn", "Wollgarn", WoolTiles.Of(WoolStuff.Yarn)),
        new(WoolIds.Cloth, "wool_cloth", "Wollstoff", WoolTiles.Of(WoolStuff.Cloth)),
        new(WoolIds.Felt, "wool_felt", "Filz", WoolTiles.Of(WoolStuff.Felt)),
        new(WoolIds.Cards, "hand_cards", "Handkarden", WoolTiles.Tile(WoolTiles.Teeth)),
        new(WoolIds.Spindle, "hand_spindle", "Handspindel", BlockRegistry.TilePlanks),
        new(WoolIds.Needles, "knitting_needles", "Stricknadeln", BlockRegistry.TileBone, Tool: new(WoolTools.Knitting, 1, 200, ItemRegistry.FistDamage)),
        new(WoolIds.Blanket, "wool_blanket", "Wolldecke", WoolTiles.Of(WoolStuff.Cloth)),
    ];

    public override IEnumerable<BlockDef> Blocks()
    {
        foreach (var k in WoolIds.Kinds)
            for (int n = 0; n < k.Cells * 4; n++)
            {
                ushort id = (ushort)(k.First + n);
                var s = WoolIds.Of(id);
                int tile = k.HasShaft && k.Part != WoolPart.FullingMill ? WoolTiles.Tile(WoolTiles.Paint) : BlockRegistry.TilePlanks;
                yield return new BlockDef(id, n == 0 ? k.Key : $"{k.Key}_{n}", k.Name, RenderKind.Model, false, k.HasShaft ? 2 : 1, k.First, tile, tile, tile)
                {
                    Material = k.HasShaft && k.Part != WoolPart.FullingMill ? BlockMaterial.Stone : BlockMaterial.Wood, Interactable = true, Box = BoxOf(s),
                };
            }
    }

    /// <summary>Anstoßkasten eines Felds: so tief wie das Gerät dort ist, in seine Richtung gedreht.</summary>
    private static (byte, byte, byte, byte, byte, byte) BoxOf(WoolSpot s)
    {
        var (x0, z0, x1, high, z1) = s.Kind.Part switch
        {
            WoolPart.Wheel => (1, 2, 16, 15, 13),
            WoolPart.WeightLoom => (1, 1, 15, s.Row == 0 ? 16 : 15, 9),
            WoolPart.TreadleLoom => (s.Col == 0 ? 2 : 0, 1, s.Col == 0 ? 16 : 14, 16, 15),
            WoolPart.Carder => (0, 0, 16, 15, 16),
            WoolPart.SpinFrame => (s.Col == 0 ? 1 : 0, 1, s.Col == 0 ? 16 : 15, s.Row == 0 ? 16 : 15, 15),
            WoolPart.PowerLoom => (s.Col == 0 ? 1 : 0, 1, s.Col == 0 ? 16 : 15, s.Row == 0 ? 16 : 14, 15),
            _ => (s.Col == 0 ? 1 : 0, 1, s.Col == 0 ? 16 : 15, 16, s.Row == 0 ? 16 : 15),
        };
        for (int f = 0; f < s.Facing; f++) (x0, z0, x1, z1) = (16 - z1, x0, 16 - z0, x1);
        return ((byte)x0, 0, (byte)z0, (byte)x1, (byte)high, (byte)z1);
    }

    public override IEnumerable<(int Size, ushort[] Items)> StackRows() =>
    [
        (1, [WoolIds.Cards, WoolIds.Spindle, .. WoolIds.Kinds.Where(k => k.Cells > 1).Select(k => k.First)]),
        (4, [WoolIds.Blanket, WoolIds.Item(WoolPart.Wheel)]),
        (32, [WoolIds.Yarn, WoolIds.Cloth, WoolIds.Felt]), // wie Zwirn und Leinen
    ];

    public override IEnumerable<ushort> WholeStacks() => [WoolIds.RawWool, WoolIds.Washed, WoolIds.Roving]; // wie Flachsfasern

    public override IEnumerable<Recipe> Recipes() => WoolRecipes.All();

    // ---------------- Arbeitsgänge für Rezeptseiten und Lexikon ----------------

    public override IEnumerable<ProcessRecipe> Processes()
    {
        foreach (var s in WoolWorks.Steps)
            yield return new ProcessRecipe(WoolIds.KindOf(WoolIds.Item(s.Part)), s.In, s.Out, s.Need, s.Gives, Place: WoolIds.Kind(s.Part).Name, Deed: WoolText.Deed(s.Part),
                Note: WoolIds.Kind(s.Part).HasShaft ? "Braucht Kraft von einer Welle." : "Rechte Taste halten.");
        foreach (var h in WoolWorks.ByHand)
            yield return new ProcessRecipe(ContainerKind.GroundStorage, h.In, h.Out, h.Need, Needs: h.Tool, Place: "In der Hand", Deed: h.Tool == WoolIds.Cards ? "kardieren" : "spinnen",
                Note: "Werkzeug in die Hand nehmen und die rechte Taste halten.");
    }

    /// <summary>Der Block zu einem Arbeitsgang: mehrere Geräte teilen sich eine Behälterart, der Name entscheidet.</summary>
    public static ushort StationOf(ProcessRecipe p) => Array.Find(WoolIds.Kinds, k => k.Name == p.Place)?.First ?? WoolIds.Item(WoolPart.Wheel);

    // ---------------- Formen und Verhalten ----------------

    public override IReadOnlyList<ModelBox>? BlockModel(ushort id) => Models.WoolBlock(id);

    public override IReadOnlyList<ModelBox>? ItemForm(ushort id) => WoolIds.Is(id) ? null : Models.WoolItem(id);

    public override ContentMsg? ReadMessage(byte kind, BinaryReader r) => kind switch
    {
        WoolHandMsg.Number => WoolHandMsg.Read(r),
        BedBlanketMsg.Number => BedBlanketMsg.Read(r),
        _ => null,
    };

    public override void Receive(GameServer server, int player, ContentMsg msg)
    {
        if (msg is WoolHandMsg hand) server.WoolByHand(player, hand.Finish);
    }

    public override void Apply(GameClient client, ContentMsg msg) => client.ApplyWool(msg);

    public override void Tick(GameServer server) => server.WoolTick();

    public override bool UseBlock(GameServer server, int player, BlockPos pos, ushort block, bool sneak) => server.WoolUse(player, pos, block, sneak);

    public override void PlayerJoined(GameServer server, int player) => server.WoolJoined(player);

    public override void PlayerLeaves(GameServer server, int player) => server.ForgetWoolWork(player);

    public override JsonNode? SaveWorld(GameServer server) => server.SaveWool();

    public override void LoadWorld(GameServer server, JsonElement data) => server.LoadWool(data);
}

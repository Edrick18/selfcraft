using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content.Orchard;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Orchard (5): Obstgarten: zwölf Obstbaumsorten mit Jahreslauf, Ernte, Stecklingen und Veredeln wie in Vintage Story, Säfte und Weine daraus, Oliven und
/// Olivenöl. Baulisten: mechaniken.md D, items.md 5.1, 5.2, 6.1. Bereiche in docs/BEREICHE.md; Ausführliches liegt in Content/Orchard/.
/// </summary>
public sealed class OrchardPack : ContentPack
{
    public override ContentId Id => ContentId.Orchard;

    public override int TileCount => OrchardArt.Count;

    public override (byte R, byte G, byte B, byte A) Texel(int index, int x, int y) => OrchardArt.Texel(index, x, y);

    public override IEnumerable<ItemDef> Items() => OrchardItems.Defs(FirstTile);

    public override IEnumerable<BlockDef> Blocks()
    {
        int t = FirstTile;
        foreach (var d in TreeBlocks(FruitTrees.Fruits, t)) yield return d;
        yield return new BlockDef(FruitTrees.DeadCutting, "fruit_dead_cutting", "Abgestorbener Steckling", RenderKind.Model, false, 0.2f, ItemIds.Stick,
            t + OrchardArt.Dead, t + OrchardArt.Dead, t + OrchardArt.Dead)
        { Material = BlockMaterial.Wood, NeedsSupport = true, Box = (6, 0, 6, 10, 13, 10) };
    }

    /// <summary>Holz und Laub dieser Sorten; <paramref name="t"/>: erste Kachel dieses Pakets. Den Maulbeerbaum meldet das Paket Dyeing an.</summary>
    internal static IEnumerable<BlockDef> TreeBlocks(IEnumerable<FruitVariety> varieties, int t)
    {
        foreach (var v in varieties)
        {
            int bark = t + OrchardArt.Bark, end = t + OrchardArt.BarkEnd;
            for (int form = 0; form < FruitTrees.Forms; form++)
            {
                var f = (FruitForm)form;
                var id = FruitTrees.Block(v.Kind, f);
                string key = $"fruit_{v.Key}_{f.ToString().ToLowerInvariant()}";
                if (f is >= FruitForm.Leaves and <= FruitForm.Bare)
                {
                    int tile = f == FruitForm.Bare ? t + OrchardArt.Bare : t + OrchardArt.Leaf(v.Kind, form - (int)FruitForm.Leaves);
                    yield return new BlockDef(id, key, v.Block(f), RenderKind.Opaque, false, f == FruitForm.Bare ? 0.2f : 0.35f, BlockIds.Air, tile, tile, tile)
                    {
                        LightOpacity = f == FruitForm.Bare ? (byte)0 : BlockDef.LeafOpacity,
                        // Immergrüne färben sich nicht mit den Jahreszeiten
                        SeasonTinted = !v.Evergreen && f != FruitForm.Bare,
                        Material = BlockMaterial.Leaves,
                        Interactable = f == FruitForm.Ripe || v.Kind == FruitKind.Mulberry && f != FruitForm.Bare, // vom Maulbeerbaum pflückt man auch die Blätter
                    };
                    continue;
                }
                bool cutting = f >= FruitForm.Cutting, trunk = f == FruitForm.Trunk;
                // Stamm gibt Feuerholz, ein Ast oder Steckling einen Steckling (wie in Vintage Story mit dem Beil)
                ushort drop = trunk ? ItemIds.Firewood : OrchardItems.Cutting(v.Kind);
                (byte, byte, byte, byte, byte, byte) box = (4, 0, 4, 12, 16, 12);
                if (trunk) box = (5, 0, 5, 11, 16, 11);
                else if (f == FruitForm.AlongX) box = (0, 5, 5, 16, 11, 11);
                else if (f == FruitForm.AlongZ) box = (5, 5, 0, 11, 11, 16);
                yield return new BlockDef(id, key, v.Block(f), RenderKind.Model, false, cutting ? 0.4f : trunk ? 2f : 1.4f, drop, bark, bark, end)
                {
                    Material = BlockMaterial.Wood,
                    NeedsTool = !cutting,
                    ItemTile = bark,
                    Box = box,
                };
            }
        }
    }

    public override IEnumerable<ushort> WholeStacks() => // Obst wie in Vintage Story (fruit.json) zu 64
        [.. FruitTrees.Fruits.Select(v => OrchardItems.Fruit(v.Kind)), .. FruitTrees.Fruits.Select(v => OrchardItems.Cutting(v.Kind)), OrchardItems.SaguaroFruit];

    public override (double FreshHours, double TransitionHours, double Rot)? Perish(ushort id) => OrchardItems.Perish(id);

    public override string? Source(ushort id)
    {
        if (id == OrchardItems.SaguaroFruit) return "Rechtsklick auf einen Saguaro mit Früchten; er wächst in der Wüste und blüht danach wieder";
        if (OrchardItems.FruitOf(id) is { } fruit)
        {
            var v = FruitTrees.Of(fruit);
            return $"Rechtsklick auf reifes Laub vom {v.Tree}. Er wächst wild und selten in lichtem Wald bei {v.MinTemperature:0} bis {v.MaxTemperature:0} °C im Jahresmittel; "
                + (v.Evergreen ? "immergrün, blüht einmal im Jahr" : "wirft im Herbst das Laub ab und braucht einen kalten Winter zum Blühen");
        }
        if (OrchardItems.CuttingKind(id) is { } cutting)
            return $"Einen Ast vom {FruitTrees.Of(cutting).Tree} mit dem Beil abschlagen. In Erde, Sand oder Kies gesetzt, wurzelt er zu vier von zehn Mal; auf einen Ast gepfropft, "
                + "wächst er zu sechs von zehn Mal an";
        return id == OrchardItems.BucketOliveOil ? "Oliven in der Obstpresse pressen; füllt die leere Öllampe" : null;
    }

    public override bool Explains(ushort id) => OrchardItems.FruitOf(id) is not null || OrchardItems.CuttingKind(id) is not null || id == OrchardItems.BucketOliveOil || id == OrchardItems.SaguaroFruit;

    public override string? Uses(ushort id) =>
        OrchardItems.FruitOf(id) is FruitKind.Olive ? "Roh essen, im Kochtopf, in der Obstpresse zu Olivenöl, im Fass mit Lake zu eingelegtem Gemüse"
        : OrchardItems.FruitOf(id) is FruitKind.Mulberry ? "Roh essen oder wie andere Beeren einen Sud zum Färben kochen"
        : OrchardItems.FruitOf(id) is not null ? "Roh essen, im Kochtopf zu Marmelade, in Pastete und Kuchen, in der Obstpresse zu Saft"
        : id == OrchardItems.SaguaroFruit ? "Roh essen, im Kochtopf und in der Pastete"
        : id == ItemIds.OilLampEmpty ? "Mit Olivenöl aus Fass oder Presse füllen"
        : null;

    public override IEnumerable<LexiconPage> Pages() => [OrchardPages.Trees()];

    public override IReadOnlyList<ModelBox>? ItemForm(ushort id) => id == OrchardItems.SaguaroFruit ? Models.SaguaroFruitForm() : OrchardModels.Item(id, FirstTile);

    public override IReadOnlyList<ModelBox>? BlockModel(ushort id) => OrchardModels.Block(id, FirstTile);

    // ---------------- Nachrichten, Server, Spiel ----------------

    public override ContentMsg? ReadMessage(byte kind, BinaryReader r) => kind switch
    {
        OrchardPlantMsg.Number => OrchardPlantMsg.Read(r),
        OrchardAskMsg.Number => OrchardAskMsg.Read(r),
        OrchardInfoMsg.Number => OrchardInfoMsg.Read(r),
        _ => null,
    };

    public override void Receive(GameServer server, int player, ContentMsg msg) => server.OrchardReceive(player, msg);

    public override void Apply(GameClient client, ContentMsg msg) => client.ApplyOrchard(msg);

    public override void Tick(GameServer server) => server.TickOrchard();

    public override bool UseBlock(GameServer server, int player, BlockPos pos, ushort block, bool sneak) => server.PickFruit(player, pos, block);

    public override JsonNode? SaveWorld(GameServer server) => server.SaveOrchard();

    public override void LoadWorld(GameServer server, JsonElement data) => server.LoadOrchard(data);
}

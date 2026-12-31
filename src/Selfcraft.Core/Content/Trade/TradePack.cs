using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content.Trade;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Trade (0): Händler mit Lagern in der Welt wie in Vintage Story, eigene Münzen, Handelsfenster, Schutz der Lager und Schatzskizzen (keine „Karte“: die Weltkarte ist kein Gegenstand).
/// Baulisten: mechaniken.md 1.1, items.md 14.1. Bereiche in docs/BEREICHE.md; Ausführliches liegt in Content/Trade/.
/// </summary>
public sealed class TradePack : ContentPack
{
    public override ContentId Id => ContentId.Trade;

    public override int TileCount => TradeArt.Count;

    public override (byte R, byte G, byte B, byte A) Texel(int index, int x, int y) => TradeArt.Texel(index, x, y);

    public override IEnumerable<ItemDef> Items() =>
    [
        new(TradeIds.Coin, "old_coin", "Alte Münze", FirstTile + TradeArt.Coin),
        new(TradeIds.TreasureSketch, "treasure_sketch", "Schatzskizze", FirstTile + TradeArt.Sketch),
    ];

    public override IEnumerable<BlockDef> Blocks()
    {
        int t = FirstTile;
        yield return new BlockDef(TradeIds.Counter, "trade_counter", "Handelstresen", RenderKind.Model, true, -1f, BlockIds.Air,
            t + TradeArt.Top, t + TradeArt.Wood, t + TradeArt.Wood) { Interactable = true };
        yield return new BlockDef(TradeIds.Crate, "goods_crate", "Warenkiste", RenderKind.Model, true, 1f, TradeIds.Crate,
            t + TradeArt.Goods, t + TradeArt.Crate, t + TradeArt.Crate) { Material = BlockMaterial.Wood };
        (ushort Block, string Key, string Name, int Tile)[] cloths =
        [
            (TradeIds.Canvas, "canvas", "Zeltbahn", TradeArt.CanvasPlain), (TradeIds.CanvasRed, "canvas_red", "Rote Zeltbahn", TradeArt.CanvasRed),
            (TradeIds.CanvasBlue, "canvas_blue", "Blaue Zeltbahn", TradeArt.CanvasBlue), (TradeIds.CanvasGreen, "canvas_green", "Grüne Zeltbahn", TradeArt.CanvasGreen),
        ];
        foreach (var (block, key, name, tile) in cloths)
            yield return new BlockDef(block, key, name, RenderKind.Opaque, true, 0.4f, block, t + tile, t + tile, t + tile) { Material = BlockMaterial.Wood };
    }

    public override IEnumerable<ushort> WholeStacks() => [TradeIds.Coin, TradeIds.TreasureSketch, TradeIds.Counter, TradeIds.Crate];

    public override string? Source(ushort id) => id switch
    {
        TradeIds.Coin => "In alten Truhen und selten beim Waschen mit der Pfanne; Händler zahlen damit, was man ihnen verkauft",
        TradeIds.TreasureSketch => "Beim Schatzsucher zu kaufen; Rechtsklick liest sie: Sie verzeichnet eine alte Truhe mit guter Beute und ist danach verbraucht",
        TradeIds.Counter => "Steht in den Lagern der Händler; Rechtsklick handelt mit ihm; herstellen kann man ihn nicht",
        TradeIds.Crate or TradeIds.Canvas or TradeIds.CanvasRed or TradeIds.CanvasBlue or TradeIds.CanvasGreen => "Steht in den Lagern der Händler; herstellen und mitnehmen kann man sie nicht",
        _ => null,
    };

    public override bool Explains(ushort id) =>
        id is TradeIds.TreasureSketch or TradeIds.Counter or TradeIds.Crate or TradeIds.Canvas or TradeIds.CanvasRed or TradeIds.CanvasBlue or TradeIds.CanvasGreen; // ganze Sätze, kein „Fundort:“

    public override string? Uses(ushort id) => id == TradeIds.Coin ? "Geld beim Händler: Kaufen und Verkaufen am Tresen seines Lagers" : null;

    public override IEnumerable<LexiconPage> Pages() =>
    [
        new LexiconPage("haendler", Lexicon.World, "Händler",
            LexiconPart.Text("In der Welt stehen Lager von Händlern: im Wald ein Planwagen, im flachen Wasser eine Plattform auf Pfählen, im heißen Land ein Zelt, "
                + "in der Kälte eine Blockhütte, auf der Ebene ein Marktstand, manchmal mitten in alten Mauern. In großen Wäldern sitzt mancher Händler in einem Baumhaus; hinauf führt eine Treppe. Zwischen zwei Lagern liegen mindestens 600 Blöcke. "
                + "Wer in die Nähe kommt, findet das Lager auf der Karte."),
            LexiconPart.Text("Ein Lager ist geschützt: Man darf hindurchgehen, aber nichts abbauen, setzen oder benutzen. Nur am Tresen oder am Händler selbst wird gehandelt."),
            LexiconPart.Heading("Handel"),
            LexiconPart.List(
                "Bezahlt wird mit alten Münzen. Sie liegen in alten Truhen, selten im Pfannensand, und Händler zahlen damit.",
                "Jede Art von Händler führt andere Waren und kauft andere an. Alle sieben Tage kommt neue Ware.",
                "Der Händler hat eine Kasse. Ist sie leer, kauft er nichts mehr an; mit den Wochen füllt sie sich wieder.",
                "Er nimmt nur ganze Posten, Werkzeug nur fast neu, Essen nur halbwegs frisch.",
                "Die Zahlen links und rechts: Stück je Posten und Preis; darunter, wie oft er es noch hat oder nimmt."),
            LexiconPart.Heading("Auktionshaus"),
            LexiconPart.Text("Bei jedem Händler führt ein Knopf ins Auktionshaus, den Marktplatz aller Spieler dieser Welt. Wer etwas anbietet, wählt einen Stapel und "
                + "einen Preis und zahlt eine Gebühr. Gekauftes bekommt man sofort. Das Geld, abzüglich eines Anteils, holt der Anbieter bei einem Händler ab. Nach sieben "
                + "Tagen läuft ein Angebot ab; die Ware wartet dann bei den Händlern."),
            LexiconPart.Text("Admins stellen Gebühr und Anteil mit /auktion ein und können das Auktionshaus schließen."),
            LexiconPart.Heading("Die Händlerarten"),
            LexiconPart.Table(["Händler|Kasse", .. TraderLists.All.Select(t => $"{t.Name}|{(int)(t.Money - t.MoneyVar)}–{(int)(t.Money + t.MoneyVar)}")]),
            LexiconPart.Show(TradeIds.Coin, TradeIds.TreasureSketch)),
    ];

    public override IReadOnlyList<ModelBox>? ItemForm(ushort id)
    {
        int brass = FirstTile + TradeArt.Brass, coin = FirstTile + TradeArt.Coin, paper = FirstTile + TradeArt.Sketch, cloth = FirstTile + TradeArt.Cloth;
        return id switch
        {
            TradeIds.Coin =>
            [
                new(5, 3, 7, 11, 13, 9, coin), new(3, 5, 7.1f, 13, 11, 8.9f, coin), new(4, 4, 7.05f, 12, 12, 8.95f, coin),
                new(6.5f, 6.5f, 6.6f, 9.5f, 9.5f, 9.4f, brass),
            ],
            TradeIds.TreasureSketch =>
            [
                new(3, 6, 6, 13, 10, 10, paper), new(1.8f, 6.6f, 6.6f, 3, 9.4f, 9.4f, brass), new(13, 6.6f, 6.6f, 14.2f, 9.4f, 9.4f, brass),
                new(7, 5.8f, 5.8f, 9, 10.2f, 10.2f, cloth),
            ],
            _ => null,
        };
    }

    public override IReadOnlyList<ModelBox>? BlockModel(ushort id)
    {
        int wood = FirstTile + TradeArt.Wood, top = FirstTile + TradeArt.Top, cloth = FirstTile + TradeArt.Cloth, brass = FirstTile + TradeArt.Brass;
        int crate = FirstTile + TradeArt.Crate, goods = FirstTile + TradeArt.Goods, coin = FirstTile + TradeArt.Coin;
        if (id == TradeIds.Counter)
            return
            [
                new(1, 0, 1, 15, 11, 15, wood),
                new(0, 11, 0, 16, 13, 16, top, TopTile: top),
                // Tuch über die Platte, an allen vier Seiten herab
                new(3, 13, 3, 13, 13.2f, 13, cloth, TopTile: cloth),
                new(4, 7, 0.4f, 12, 13, 1, cloth), new(4, 7, 15, 12, 13, 15.6f, cloth), new(0.4f, 7, 4, 1, 13, 12, cloth), new(15, 7, 4, 15.6f, 13, 12, cloth),
                // Waage und ein paar Münzen
                new(7.4f, 13, 7.4f, 8.6f, 17, 8.6f, brass), new(3.5f, 16.4f, 7.6f, 12.5f, 17.2f, 8.4f, brass),
                new(3, 14, 6.5f, 6, 14.6f, 9.5f, brass), new(10, 14, 6.5f, 13, 14.6f, 9.5f, brass),
                new(1.5f, 13, 1.5f, 3.5f, 13.8f, 3.5f, coin), new(12, 13, 11.5f, 14.5f, 14.2f, 14, coin),
            ];
        if (id == TradeIds.Crate)
            return
            [
                new(1, 0, 1, 15, 1, 15, crate),
                new(1, 1, 1, 15, 11, 2.5f, crate), new(1, 1, 13.5f, 15, 11, 15, crate),
                new(1, 1, 2.5f, 2.5f, 11, 13.5f, crate), new(13.5f, 1, 2.5f, 15, 11, 13.5f, crate),
                new(2.5f, 1, 2.5f, 13.5f, 8.5f, 13.5f, goods, TopTile: goods),
                new(3, 8.5f, 3, 8, 11.5f, 8, goods, TopTile: goods), new(8.5f, 8.5f, 7, 13, 12.5f, 12, goods, TopTile: goods),
            ];
        return null;
    }

    // ---------------- Nachrichten, Server, Spiel ----------------

    public override ContentMsg? ReadMessage(byte kind, BinaryReader r) => kind switch
    {
        TradersMsg.Number => TradersMsg.Read(r),
        TradeRequestMsg.Number => TradeRequestMsg.Read(r),
        AuctionActionMsg.Number => AuctionActionMsg.Read(r),
        AuctionViewMsg.Number => AuctionViewMsg.Read(r),
        TradeViewMsg.Number => TradeViewMsg.Read(r),
        TradeDealMsg.Number => TradeDealMsg.Read(r),
        TreasureSketchMsg.Number => new TreasureSketchMsg(),
        _ => null,
    };

    public override void Receive(GameServer server, int player, ContentMsg msg) => server.TradeReceive(player, msg);

    public override void Apply(GameClient client, ContentMsg msg) => client.ApplyTrade(msg);

    public override void Tick(GameServer server) => server.TradeTick();

    public override bool UseBlock(GameServer server, int player, BlockPos pos, ushort block, bool sneak) => server.TradeUse(player, pos, block);

    public override JsonNode? SaveWorld(GameServer server) => server.SaveTraders();

    public override void LoadWorld(GameServer server, JsonElement data) => server.LoadTraders(data);

    public override JsonNode? SavePlayer(GameServer server, int player) => server.SaveTradePlayer(player);

    public override void LoadPlayer(GameServer server, int player, JsonElement data) => server.LoadTradePlayer(player, data);
}

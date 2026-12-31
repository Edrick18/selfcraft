using Selfcraft.Core.Content.Trade;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Händler und Münzen (Paket Trade): Warenlisten, Kasse und Nachschub, der Handel, die Lager in der Welt und ihr Schutz.</summary>
public static class TradeTests
{
    [Test]
    public static void EveryWareExistsAndHasAPrice()
    {
        Assert.Equal(Enum.GetValues<TraderKind>().Length, TraderLists.All.Length, "Arten");
        Assert.Equal(TraderLists.All.Length, TraderLists.MarkNames.Length, "Kartennamen");
        foreach (var def in TraderLists.All)
        {
            Assert.Equal(def.Kind, TraderLists.All[(int)def.Kind].Kind, "Reihenfolge");
            Assert.True(def.Selling.Length >= def.Sells && def.Buying.Length >= def.Buys, $"{def.Name}: Liste zu kurz");
            Assert.True(def.Sells is >= 8 and <= 16 && def.Buys is >= 8 and <= 14, $"{def.Name}: {def.Sells} und {def.Buys} Angebote");
            foreach (var w in def.Selling.Concat(def.Buying))
            {
                Assert.True(ItemRegistry.Exists(w.Item), $"{def.Name}: {w.Key} gibt es nicht");
                Assert.True(w.Lot > 0 && w.Price > 0 && w.Stock >= 1, $"{def.Name}: {w.Key} hat keinen Preis");
                Assert.True(w.Lot <= ItemRegistry.MaxStack(w.Item) * 4, $"{def.Name}: Posten {w.Key} zu groß ({w.Lot} von {ItemRegistry.MaxStack(w.Item)})");
            }
            Assert.Equal(def.Selling.Length, def.Selling.Select(w => w.Key).Distinct().Count(), $"{def.Name}: doppelt im Verkauf");
            Assert.Equal(def.Buying.Length, def.Buying.Select(w => w.Key).Distinct().Count(), $"{def.Name}: doppelt im Ankauf");
        }
    }

    /// <summary>Kein Händler zahlt für ein Stück mehr, als irgendein anderer dafür verlangt: kein Geld aus dem Nichts.</summary>
    [Test]
    public static void NoTraderPaysMoreThanAnyoneAsks()
    {
        static int Round(double v) => System.Math.Max(1, (int)System.Math.Round(v, MidpointRounding.AwayFromZero));
        var bad = new List<string>();
        foreach (var seller in TraderLists.All)
        foreach (var s in seller.Selling)
        foreach (var buyer in TraderLists.All)
        foreach (var b in buyer.Buying.Where(b => b.Item == s.Item))
        {
            double asks = (double)Round(s.Price - s.PriceVar) / s.Lot, pays = (double)Round(b.Price + b.PriceVar) / b.Lot;
            // Beutekrüge kosten auch in Vintage Story beim Schatzsucher weniger, als der Rohstoffhändler dafür gibt: der Lohn für den Weg zwischen beiden
            if (Selfcraft.Core.Content.Explore.ExploreIds.IsJar(s.Item) && seller.Kind == TraderKind.TreasureHunter && buyer.Kind == TraderKind.Commodities) continue;
            if (pays > asks) bad.Add($"{s.Key}: {buyer.Name} zahlt {pays:0.##}, {seller.Name} verlangt {asks:0.##}");
        }
        Assert.True(bad.Count == 0, string.Join("; ", bad));
    }

    [Test]
    public static void GoodsComeAfterAWeekAndTheTillDriftsBack()
    {
        var t = TradeRules.Fresh(TraderKind.Agriculture, 1, 0, 0, day: 10);
        var def = TraderLists.Of(TraderKind.Agriculture);
        Assert.Equal(def.Sells, t.Selling.Count, "verkauft");
        Assert.Equal(def.Buys, t.Buying.Count, "kauft");
        Assert.True(t.Money >= def.Money - def.MoneyVar - 1 && t.Money <= def.Money + def.MoneyVar + 1, $"Kasse {t.Money}");
        foreach (var o in t.Selling) Assert.True(o.Price >= 1 && o.Stock >= 1, "Angebot");

        Assert.True(!TradeRules.Restock(t, 1, 0, 0, day: 16), "noch keine Woche");
        t.Money = 0;
        t.Selling[0].Stock = 0;
        Assert.True(TradeRules.Restock(t, 1, 0, 0, day: 17), "nach sieben Tagen");
        Assert.True(t.Money is >= 1 and <= 11, $"arm: {t.Money}");
        Assert.True(t.Selling.All(o => o.Stock >= 1), "neue Ware");
        Assert.Equal(1, t.Revision, "neue Fassung");

        t.Money = 100;
        TradeRules.Restock(t, 1, 0, 0, day: 24);
        Assert.True(t.Money is <= 100 and >= 97, $"reich: {t.Money}");
        t.Money = 0;
        TradeRules.Restock(t, 1, 0, 0, day: 24 + 700); // lange fort: höchstens vier Wochen zählen
        Assert.True(t.Money <= 44, $"nach langer Zeit: {t.Money}");
    }

    [Test]
    public static void OnlySoundThingsAreBought()
    {
        ushort pick = TraderLists.IdOf("bronze_pickaxe"), bread = ItemIds.Bread;
        int max = ItemRegistry.Durability(new ItemStack(pick, 1));
        Assert.True(TradeRules.Sellable(new ItemStack(pick, 1), 0), "neues Werkzeug");
        Assert.True(TradeRules.Sellable(new ItemStack(pick, 1, max / 25), 0), "4 % abgenutzt");
        Assert.True(!TradeRules.Sellable(new ItemStack(pick, 1, max / 10), 0), "10 % abgenutzt");
        double life = Farming.ShelfLifeDays(new ItemStack(bread, 1)) * Farming.MinutesPerDay;
        var loaf = new ItemStack(bread, 1, (int)life); // verdirbt bei Minute „life“
        Assert.True(TradeRules.Sellable(loaf, life * 0.3), "noch frisch");
        Assert.True(!TradeRules.Sellable(loaf, life * 0.7), "alt");
    }

    private static TraderState Table(int money) => new()
    {
        Kind = TraderKind.Agriculture,
        Money = money,
        Selling = [new Offer { Item = ItemIds.Flint, Lot = 4, Price = 3, Stock = 2 }],
        Buying = [new Offer { Item = ItemIds.Stick, Lot = 5, Price = 2, Stock = 3 }],
    };

    [Test]
    public static void ADealHappensWholeOrNotAtAll()
    {
        var inv = new Inventory();
        inv.SetSlot(0, new ItemStack(ItemIds.Stick, 12));
        inv.SetSlot(1, new ItemStack(TradeIds.Coin, 4));
        var t = Table(10);
        void Give(ItemStack s) => inv.Add(s);
        var one = new[] { new TradeLine(0, 1) };

        Assert.Equal(TradeResult.Nothing, TradeRules.Deal(t, inv, [], [], 0, Give).Result, "leer");
        Assert.Equal(TradeResult.Stale, TradeRules.Deal(t, inv, [new(3, 1)], [], 0, Give).Result, "falsche Zeile");
        Assert.Equal(TradeResult.Stale, TradeRules.Deal(t, inv, [new(0, -1)], [], 0, Give).Result, "negativ");
        Assert.Equal(TradeResult.NoStock, TradeRules.Deal(t, inv, [new(0, 3)], [], 0, Give).Result, "mehr als vorrätig");
        Assert.Equal(TradeResult.NoCoins, TradeRules.Deal(t, inv, [new(0, 2)], [], 0, Give).Result, "6 bei 4 Münzen");
        Assert.Equal(TradeResult.NoGoods, TradeRules.Deal(t, inv, [], [new(0, 3)], 0, Give).Result, "15 Stöcke bei 12");
        t.Money = 1;
        Assert.Equal(TradeResult.TraderPoor, TradeRules.Deal(t, inv, [], one, 0, Give).Result, "Kasse leer");
        Assert.Equal(12, inv.CountOf(ItemIds.Stick), "nichts genommen");
        Assert.Equal(4, inv.CountOf(TradeIds.Coin), "nichts gezahlt");
        Assert.Equal(0, t.Revision, "unverändert");

        // Kaufen und zugleich verkaufen: nur der Unterschied wird gezahlt, so reicht auch eine leere Kasse
        t.Money = 0;
        var (result, net) = TradeRules.Deal(t, inv, one, one, 0, Give);
        Assert.Equal(TradeResult.Done, result, "Tausch");
        Assert.Equal(-1, net, "3 gegen 2");
        Assert.Equal(7, inv.CountOf(ItemIds.Stick), "5 Stöcke weg");
        Assert.Equal(4, inv.CountOf(ItemIds.Flint), "4 Feuerstein da");
        Assert.Equal(3, inv.CountOf(TradeIds.Coin), "eine Münze weniger");
        Assert.Equal(1, t.Money, "in der Kasse");
        Assert.Equal(1, t.Selling[0].Stock, "Vorrat");
        Assert.Equal(2, t.Buying[0].Stock, "Bedarf");

        t.Money = 50;
        Assert.Equal(TradeResult.Done, TradeRules.Deal(t, inv, [], one, 0, Give).Result, "Verkauf");
        Assert.Equal(5, inv.CountOf(TradeIds.Coin), "2 Münzen dazu");
        Assert.Equal(48, t.Money, "Kasse");
    }

    [Test]
    public static void CoinsTurnUpInOldChests()
    {
        foreach (bool rich in new[] { false, true })
        {
            int with = Enumerable.Range(0, 200).Count(i => Loot.Fill(Epoch.Stone, rich, 99, new BlockPos(i, 5, 7)).Any(s => s.Id == TradeIds.Coin));
            Assert.True(with > (rich ? 100 : 50) && with < 190, $"{(rich ? "reiche" : "einfache")} Truhen mit Münzen: {with} von 200");
        }
    }

    [Test]
    public static void CampsStandApartAndAreBuilt()
    {
        var types = new HashSet<CampType>();
        var kinds = new HashSet<TraderKind>();
        foreach (int seed in new[] { 4711, 20261438, 1, 99 })
        {
            var gen = new TerrainGenerator(seed);
            var camps = gen.TradeCampsWithin(0, 0, 4000).ToList();
            Assert.True(camps.Count >= 12, $"Seed {seed}: nur {camps.Count} Lager in 4000 Blöcken");
            foreach (var a in camps)
            {
                types.Add(a.Type);
                kinds.Add(a.Kind);
                foreach (var b in camps)
                    if (a != b) Assert.True(System.Math.Sqrt((double)(a.X - b.X) * (a.X - b.X) + (double)(a.Z - b.Z) * (a.Z - b.Z)) >= 600, $"Seed {seed}: zu nah {a.Counter} {b.Counter}");
                Assert.True(gen.Structures.PlansNear(a.X, a.Z, TradeCamp.Radius).Count == 0, $"Seed {seed}: Lager auf einem Bauwerk {a.Counter}");
            }
            // je Bauart und Fassung eines wirklich erzeugen: Der Tresen steht, und davor steht man im Freien auf festem Boden
            foreach (var camp in camps.GroupBy(c => (c.Type, c.Look)).Select(g => g.First()))
            {
                var chunks = new Dictionary<ChunkPos, Chunk>();
                ushort At(BlockPos p)
                {
                    if (!chunks.TryGetValue(p.Chunk, out var chunk)) chunks[p.Chunk] = chunk = gen.Generate(p.Chunk);
                    var o = p.Chunk.Origin;
                    return chunk.Get(p.X - o.X, p.Y - o.Y, p.Z - o.Z);
                }
                Assert.Equal(TradeIds.Counter, At(camp.Counter), $"Seed {seed}, {camp.Type}: Tresen {camp.Counter}");
                var stand = camp.Stand.ToBlockPos();
                Assert.Equal(BlockIds.Air, At(stand), $"Seed {seed}, {camp.Type}: Platz des Händlers");
                Assert.Equal(BlockIds.Air, At(stand.Offset(0, 1, 0)), $"Seed {seed}, {camp.Type}: Kopf des Händlers");
                Assert.True(At(stand.Offset(0, -1, 0)) != BlockIds.Air && !BlockRegistry.IsLiquid(At(stand.Offset(0, -1, 0))), $"Seed {seed}, {camp.Type}: Boden unter dem Händler");
            }
        }
        Assert.True(types.Count >= 4, $"Bauarten: {string.Join(", ", types)}");
        Assert.True(kinds.Count >= 8, $"Händlerarten: {string.Join(", ", kinds)}");
    }

    private static (BagServerTests.Game Game, TradeCamp Camp) AtCamp(string dir)
    {
        var game = new BagServerTests.Game(dir);
        var camp = game.Server.Generator.TradeCampsWithin(game.Feet.X, game.Feet.Z, 3000).Where(c => c.Type != CampType.Water)
            .OrderBy(c => System.Math.Abs(c.X - game.Feet.X) + System.Math.Abs(c.Z - game.Feet.Z)).First();
        Visit(game, camp);
        return (game, camp);
    }

    /// <summary>Vor den Tresen versetzen und warten, bis das Lager geladen ist.</summary>
    private static void Visit(BagServerTests.Game game, TradeCamp camp)
    {
        var front = camp.World(0, camp.Floor, 4);
        game.A.SendChat(FormattableString.Invariant($"/tp {front.X + 0.5} {front.Y} {front.Z + 0.5}"));
        game.Wait(() => game.A.World.HasChunk(camp.Counter.Chunk) && game.Block(camp.Counter) == TradeIds.Counter, "Lager geladen", 60000);
    }

    [Test]
    public static void TradingAtACampWorksAndItsGroundIsProtected()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            var (game, camp) = AtCamp(dir);
            int money, stock;
            using (game)
            {
                game.Wait(() => game.A.Traders.Any(t => t.CellX == camp.CellX && t.CellZ == camp.CellZ && t.Kind == camp.Kind), "Händler gemeldet");
                game.Wait(() => game.A.Marks.Any(m => m.Name == TraderLists.MarkName(camp.Kind)), "auf der Karte");

                game.Server.ClearInventoryForTest("Anna");
                game.A.UseBlock(camp.Counter);
                game.Wait(() => game.A.TradeView is { Open: true }, "Handelsfenster");
                var view = game.A.TradeView!;
                Assert.Equal(camp.Kind, view.Trader, "Art");
                var offer = view.Selling[0];

                // ohne Münzen geht nichts
                void Deal(TradeLine[] buys, TradeLine[] sells, TradeResult want)
                {
                    game.A.SendContent(new TradeDealMsg(camp.CellX, camp.CellZ, game.A.TradeView!.Revision, buys, sells));
                    game.Wait(() => game.A.TradeView is { Result: var r } && r == (byte)want, $"Ergebnis {want}, ist {game.A.TradeView?.Result}");
                }
                Deal([new(0, 1)], [], TradeResult.NoCoins);

                int coins = offer.Price + 2;
                game.Set(0, new ItemStack(TradeIds.Coin, coins));
                Deal([new(0, 1)], [], TradeResult.Done);
                game.Wait(() => game.A.Inventory.CountOf(offer.Item) == offer.Lot && game.A.Inventory.CountOf(TradeIds.Coin) == 2, "gekauft");
                Assert.Equal(offer.Stock - 1, game.A.TradeView!.Selling[0].Stock, "Vorrat");

                game.Server.SetTraderForTest(camp.CellX, camp.CellZ, t => t.Money = 500);
                var wanted = view.Buying[0];
                game.Server.ClearInventoryForTest("Anna");
                game.Set(1, new ItemStack(wanted.Item, wanted.Lot));
                Deal([], [new(0, 1)], TradeResult.Done);
                game.Wait(() => game.A.Inventory.CountOf(TradeIds.Coin) == wanted.Price && game.A.Inventory.CountOf(wanted.Item) == 0, "verkauft");
                money = game.Server.TraderForTest(camp.CellX, camp.CellZ)!.Money;
                Assert.Equal(500 - wanted.Price, money, "Kasse");
                stock = game.A.TradeView!.Selling[0].Stock;

                // wer später dazukommt, sieht den Händler und denselben Stand
                game.B = game.Join("Ben");
                game.Wait(() => game.Server.PositionForTest("Ben") is not null, "Ben ist da");
                var front = camp.World(1, camp.Floor, 4);
                game.A.SendChat(FormattableString.Invariant($"/tp {front.X + 0.5} {front.Y} {front.Z + 0.5} Ben"));
                game.Wait(() => game.B.Traders.Any(t => t.CellX == camp.CellX && t.CellZ == camp.CellZ && t.Kind == camp.Kind)
                    && game.B.World.HasChunk(camp.Counter.Chunk) && game.Server.PositionForTest("Ben") is { } b && (b - front.Center).Length < 2, "Ben sieht den Händler", 60000);
                game.B.UseBlock(camp.Counter);
                game.Wait(() => game.B.TradeView is { Open: true }, "Ben hat das Handelsfenster");
                Assert.Equal(stock, game.B.TradeView!.Selling[0].Stock, "derselbe Vorrat");
                Assert.Equal(money, game.B.TradeView!.Money, "dieselbe Kasse");

                // Durchgehen ja, anrühren nein; außerhalb wie immer
                var inside = camp.World(2, camp.Floor - 1, 4);
                ushort ground = game.Block(inside);
                Assert.True(game.Server.TradeProtects(inside) && ground != BlockIds.Air, $"Boden im Lager {inside}");
                game.A.RequestBreak(inside);
                game.Idle();
                Assert.Equal(ground, game.Block(inside), "im Lager bleibt alles heil");
                var above = camp.World(2, camp.Floor, 4);
                game.Set(2, new ItemStack(BlockIds.Planks, 4));
                game.A.SelectSlot(2);
                game.A.RequestPlace(above);
                game.Idle();
                Assert.True(game.Block(above) != BlockIds.Planks, "und nichts Neues kommt hinein");
                var outside = camp.World(0, camp.Floor, TradeCamp.Radius + 1);
                Assert.True(!game.Server.TradeProtects(outside), "neben dem Lager");
                game.Server.SetBlockForTest(outside, BlockIds.Planks);
                game.Wait(() => game.Block(outside) == BlockIds.Planks, "Probeblock");
                game.A.RequestBreak(outside);
                game.Wait(() => game.Block(outside) == BlockIds.Air, "außerhalb darf man");

                // zurück auf den Bretterboden, sonst baut der nächste Start ihn mitten ins Lager
                game.A.SendChat(FormattableString.Invariant($"/tp {game.Feet.X + 0.5} {game.Feet.Y} {game.Feet.Z + 0.5}"));
                game.Wait(() => game.Server.PositionForTest("Anna") is { } p && (p - new Vec3d(game.Feet.X + 0.5, game.Feet.Y, game.Feet.Z + 0.5)).Length < 1, "zurück");
            }
            using var again = new BagServerTests.Game(dir);
            var saved = again.Server.TraderForTest(camp.CellX, camp.CellZ)!;
            Assert.Equal(money, saved.Money, "Kasse gespeichert");
            Assert.Equal(stock, saved.Selling[0].Stock, "Vorrat gespeichert");
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    [Test]
    public static void AnAuctionTakesAFeeAndACutAndComesBackUnsold()
    {
        var house = new AuctionHouse();
        var anna = new Inventory();
        anna.SetSlot(0, new ItemStack(BlockIds.Planks, 10));
        anna.SetSlot(1, new ItemStack(TradeIds.Coin, 3));
        Assert.Equal(AuctionResult.NoGoods, house.Place("Anna", anna, 1, 5, 0), "Münzen bietet man nicht an");
        Assert.Equal(AuctionResult.BadPrice, house.Place("Anna", anna, 0, 0, 0), "umsonst geht nicht");
        Assert.Equal(AuctionResult.Listed, house.Place("Anna", anna, 0, 20, 0), "angeboten");
        Assert.True(anna[0].IsEmpty && TradeRules.Coins(anna) == 2, "Ware und Gebühr sind weg");
        int id = house.Auctions[0].Id;

        var ben = new Inventory();
        ben.SetSlot(0, new ItemStack(TradeIds.Coin, 5));
        var got = new List<ItemStack>();
        Assert.Equal(AuctionResult.NoCoins, house.Buy("Ben", ben, id, got.Add), "zu wenig Münzen");
        Assert.Equal(AuctionResult.Own, house.Buy("Anna", anna, id, got.Add), "nicht das eigene");
        Assert.Equal(AuctionResult.Gone, house.Cancel("Ben", id), "nicht fremde zurückziehen");
        Assert.True(!house.Expire(AuctionHouse.RunDays - 0.1) && house.Expire(AuctionHouse.RunDays), "läuft nach sieben Tagen ab");
        Assert.Equal(AuctionResult.Gone, house.Buy("Ben", ben, id, got.Add), "abgelaufen kauft keiner");
        Assert.Equal(AuctionResult.Collected, house.Collect("Anna", id, got.Add), "zurückholen");
        Assert.True(got is [{ Count: 10 }] && got[0].Id == BlockIds.Planks && house.Auctions.Count == 0, "die Ware ist wieder da");

        anna.SetSlot(0, got[0]);
        Assert.Equal(AuctionResult.Listed, house.Place("Anna", anna, 0, 200, 0), "noch einmal");
        for (int slot = 0; slot < 4; slot++) ben.SetSlot(slot, new ItemStack(TradeIds.Coin, 64));
        got.Clear();
        int last = house.Auctions[0].Id;
        Assert.Equal(AuctionResult.Bought, house.Buy("Ben", ben, last, got.Add), "gekauft");
        Assert.True(TradeRules.Coins(ben) == 56 && got is [{ Count: 10 }], "bezahlt und bekommen");
        got.Clear();
        Assert.Equal(AuctionResult.Collected, house.Collect("Anna", last, got.Add), "Geld holen");
        Assert.True(got.Sum(c => c.Count) == 180 && got.All(c => c.Id == TradeIds.Coin && c.Count <= ItemStack.MaxStack), "abzüglich 10 %, in Stapeln");

        for (int i = 0; i <= AuctionHouse.MostPerSeller; i++)
        {
            anna.SetSlot(0, new ItemStack(BlockIds.Planks, 1));
            anna.SetSlot(1, new ItemStack(TradeIds.Coin, 1));
            Assert.Equal(i < AuctionHouse.MostPerSeller ? AuctionResult.Listed : AuctionResult.TooMany, house.Place("Anna", anna, 0, 1, 0), $"Angebot {i + 1}");
        }
        house.Shut = true;
        Assert.Equal(AuctionResult.Shut, house.Place("Anna", anna, 0, 1, 0), "geschlossen");
    }

    [Test]
    public static void TheAuctionHouseSellsAcrossPlayersAndSurvivesARestart()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            var (game, camp) = AtCamp(dir);
            using (game)
            {
                game.Server.ClearInventoryForTest("Anna");
                game.Set(0, new ItemStack(BlockIds.Planks, 10));
                game.Set(1, new ItemStack(TradeIds.Coin, 3));
                game.A.UseBlock(camp.Counter);
                game.Wait(() => game.A.TradeView is { Open: true } && game.A.Auctions is not null, "Fenster und Auktionshaus");
                game.A.SendContent(new AuctionActionMsg(camp.CellX, camp.CellZ, AuctionAction.Place, Slot: 0, Price: 20));
                game.Wait(() => game.A.Auctions!.Result == AuctionResult.Listed && game.A.Inventory.CountOf(TradeIds.Coin) == 2
                    && game.A.Inventory.CountOf(BlockIds.Planks) == 0, "angeboten, Gebühr bezahlt");
                game.A.SendChat("/auktion gebuehr 2");

                game.B = game.Join("Ben");
                game.Wait(() => game.Server.PositionForTest("Ben") is not null, "Ben ist da");
                var front = camp.World(1, camp.Floor, 4);
                game.A.SendChat(FormattableString.Invariant($"/tp {front.X + 0.5} {front.Y} {front.Z + 0.5} Ben"));
                game.Wait(() => game.B.World.HasChunk(camp.Counter.Chunk) && game.Server.PositionForTest("Ben") is { } b && (b - front.Center).Length < 2, "Ben steht am Lager", 60000);
                game.Server.SetSlotForTest("Ben", 0, new ItemStack(TradeIds.Coin, 30));
                game.B.UseBlock(camp.Counter);
                game.Wait(() => game.B.Auctions is { Entries.Count: 1 }, "Ben sieht das Angebot");
                var entry = game.B.Auctions!.Entries[0];
                Assert.True(entry is { Seller: "Anna", Price: 20, Count: 10, Mine: false, State: AuctionState.Open }, $"Angebot {entry}");
                game.B.SendContent(new AuctionActionMsg(camp.CellX, camp.CellZ, AuctionAction.Buy, entry.Id));
                game.Wait(() => game.B.Inventory.CountOf(BlockIds.Planks) == 10 && game.B.Inventory.CountOf(TradeIds.Coin) == 10, "gekauft");
                game.Wait(() => game.A.Auctions!.Entries.Any(e => e.State == AuctionState.Sold), "Anna sieht den Verkauf");

                game.A.SendChat(FormattableString.Invariant($"/tp {game.Feet.X + 0.5} {game.Feet.Y} {game.Feet.Z + 0.5}"));
                game.Wait(() => game.Server.PositionForTest("Anna") is { } p && (p - new Vec3d(game.Feet.X + 0.5, game.Feet.Y, game.Feet.Z + 0.5)).Length < 1, "zurück");
            }
            using var again = new BagServerTests.Game(dir);
            Visit(again, camp);
            again.A.UseBlock(camp.Counter);
            again.Wait(() => again.A.Auctions is { } a && a.Entries.Any(e => e.Mine && e.State == AuctionState.Sold), "der Verkauf ist gespeichert");
            Assert.Equal(2, again.A.Auctions!.Fee, "die Gebühr ist gespeichert");
            again.A.SendContent(new AuctionActionMsg(camp.CellX, camp.CellZ, AuctionAction.Collect, again.A.Auctions!.Entries.First(e => e.Mine).Id));
            again.Wait(() => again.A.Inventory.CountOf(TradeIds.Coin) == 2 + 18, "Geld abgeholt, abzüglich Anteil");
            again.A.SendChat(FormattableString.Invariant($"/tp {again.Feet.X + 0.5} {again.Feet.Y} {again.Feet.Z + 0.5}"));
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    [Test]
    public static void TradersSavedBeforeTheAuctionHouseStillLoad()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            var (game, camp) = AtCamp(dir);
            using (game)
            {
                game.Server.SetTraderForTest(camp.CellX, camp.CellZ, t => t.Money = 321);
                game.A.SendChat(FormattableString.Invariant($"/tp {game.Feet.X + 0.5} {game.Feet.Y} {game.Feet.Z + 0.5}"));
                game.Wait(() => game.Server.PositionForTest("Anna") is { } p && (p - new Vec3d(game.Feet.X + 0.5, game.Feet.Y, game.Feet.Z + 0.5)).Length < 1, "zurück");
            }
            // die alte Form herstellen: statt des Objekts nur die Liste der Händler
            string path = Path.Combine(dir, "content.json");
            var saved = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            saved["trade"] = saved["trade"]!["Traders"]!.DeepClone();
            File.WriteAllText(path, saved.ToJsonString());
            using var again = new BagServerTests.Game(dir);
            Assert.Equal(321, again.Server.TraderForTest(camp.CellX, camp.CellZ)!.Money, "Händler aus der alten Form");
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    [Test]
    public static void AnAuctionSellerIsTheSameInAnySpelling()
    {
        // Spielernamen gelten ohne Groß und Klein (Spielstand, Beitreten): auch im Auktionshaus
        var house = new AuctionHouse();
        var inv = new Inventory();
        AuctionResult Offer(string name)
        {
            inv.SetSlot(0, new ItemStack(BlockIds.Planks, 1));
            inv.SetSlot(1, new ItemStack(TradeIds.Coin, 1));
            return house.Place(name, inv, 0, 1, 0);
        }
        for (int i = 0; i < AuctionHouse.MostPerSeller; i++) Assert.Equal(AuctionResult.Listed, Offer("Anna"), $"Angebot {i + 1}");
        Assert.Equal(AuctionResult.TooMany, Offer("ANNA"), "das Limit gilt für jede Schreibweise");
        int id = house.Auctions[0].Id;
        inv.SetSlot(1, new ItemStack(TradeIds.Coin, 5));
        Assert.Equal(AuctionResult.Own, house.Buy("anna", inv, id, _ => { }), "das eigene bleibt das eigene");
        Assert.Equal(AuctionResult.Cancelled, house.Cancel("aNNa", id), "zurückziehen");
        Assert.Equal(AuctionResult.Collected, house.Collect("ANNA", id, _ => { }), "abholen");

        string dir = MechanicsTests.TempDir();
        try
        {
            var (game, camp) = AtCamp(dir);
            using (game)
            {
                game.Server.AuctionForTest(h => h.Auctions.Add(new Auction
                    { Id = h.NextId++, Seller = "anna", Item = BlockIds.Planks, Count = 1, Price = 5, EndsDay = 1000, State = AuctionState.Sold }));
                game.A.UseBlock(camp.Counter);
                game.Wait(() => game.A.Auctions is not null, "Auktionshaus");
                Assert.True(game.A.Auctions!.Entries is [{ Mine: true, State: AuctionState.Sold }], $"der eigene Verkauf ist da: {game.A.Auctions.Entries.Count}");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    [Test]
    public static void LeavingSavesTheAuctionHouseWithThePlayer()
    {
        // Wer kauft und geht, ist gespeichert. Das Auktionshaus muss es dann auch sein, sonst ist das Angebot nach einem Absturz noch offen: Ware doppelt
        string dir = MechanicsTests.TempDir();
        try
        {
            var (game, camp) = AtCamp(dir);
            using (game)
            {
                game.B = game.Join("Ben");
                game.Wait(() => game.Server.PositionForTest("Ben") is not null, "Ben ist da");
                var front = camp.World(1, camp.Floor, 4);
                game.A.SendChat(FormattableString.Invariant($"/tp {front.X + 0.5} {front.Y} {front.Z + 0.5} Ben"));
                game.Wait(() => game.B.World.HasChunk(camp.Counter.Chunk) && game.Server.PositionForTest("Ben") is { } b && (b - front.Center).Length < 2, "Ben steht am Lager", 60000);
                game.Server.SetSlotForTest("Ben", 0, new ItemStack(TradeIds.Coin, 30));
                game.Server.AuctionForTest(h => h.Auctions.Add(new Auction
                    { Id = h.NextId++, Seller = "Anna", Item = BlockIds.Planks, Count = 10, Price = 20, EndsDay = 1000 }));
                game.Server.Save(); // der letzte Zwischenstand: das Angebot steht offen auf der Platte
                Assert.Equal((int)AuctionState.Open, AuctionStateOnDisk(dir), "offen gespeichert");

                game.B.UseBlock(camp.Counter);
                game.Wait(() => game.B.Auctions is { Entries.Count: 1 }, "Ben sieht das Angebot");
                game.B.SendContent(new AuctionActionMsg(camp.CellX, camp.CellZ, AuctionAction.Buy, game.B.Auctions!.Entries[0].Id));
                game.Wait(() => game.B.Inventory.CountOf(BlockIds.Planks) == 10, "gekauft");
                game.B.Dispose();
                game.B = null;
                game.Wait(() => game.Server.PositionForTest("Ben") is null, "Ben ist weg");
                game.Server.AuctionForTest(_ => { }); // der Takt, der ihn verabschiedet hat, ist zu Ende
                Assert.Equal((int)AuctionState.Sold, AuctionStateOnDisk(dir), "mit dem Spieler steht auch der Verkauf auf der Platte");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    private static int AuctionStateOnDisk(string dir) => System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Path.Combine(dir, "content.json")))!
        ["trade"]!["Auctions"]!["Auctions"]![0]!["State"]!.GetValue<int>();

    [Test]
    public static void ATreasureSketchMarksAnOldChest()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            MapMark first;
            using (var game = new BagServerTests.Game(dir))
            {
                first = ReadSketch(game, known: 0);
                var plan = game.Server.Generator.Structures.PlansNear(first.X, first.Z, 1);
                Assert.True(plan.Any(p => p.Build().Chests.Any(c => c.Rich && c.Pos.X == first.X && c.Pos.Y == first.Y && c.Pos.Z == first.Z)), "dort steht eine gute Truhe");
            }
            using var again = new BagServerTests.Game(dir);
            var second = ReadSketch(again, known: 1);
            Assert.True(second.X != first.X || second.Z != first.Z, "nach dem Neustart eine andere Truhe");
        }
        finally { MechanicsTests.Cleanup(dir); }
    }
    /// <summary>Eine Skizze lesen und die neu dazugekommene Markierung liefern; <paramref name="known"/> gibt es schon.</summary>
    private static MapMark ReadSketch(BagServerTests.Game game, int known)
    {
        game.Wait(() => game.A.Marks.Count(m => m.Name == TraderLists.TreasureMark) == known, "bisherige Markierungen");
        var before = game.A.Marks.Where(m => m.Name == TraderLists.TreasureMark).Select(m => (m.X, m.Z)).ToHashSet();
        game.Set(0, new ItemStack(TradeIds.TreasureSketch, 1));
        game.A.SelectSlot(0);
        game.A.SendContent(new TreasureSketchMsg());
        game.Wait(() => game.A.Marks.Count(m => m.Name == TraderLists.TreasureMark) == known + 1, "Schatz auf der Karte", 60000);
        game.Wait(() => game.A.Inventory[0].IsEmpty, "Skizze verbraucht");
        return game.A.Marks.First(m => m.Name == TraderLists.TreasureMark && !before.Contains((m.X, m.Z)));
    }
}

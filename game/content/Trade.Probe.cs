using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Content.Trade;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

// Probelauf des Handels (Paket Trade, Fotos ab 5000): je Bauart ein Lager in der Nähe besuchen, am ersten kaufen und verkaufen, Karte und Nacht.
public partial class Probe
{
    partial void TradeSteps(List<(string Step, Func<GameSession, Task> Run)> steps) => steps.Add(("TradeLook", TradeLook));

    private async Task TradeLook(GameSession s)
    {
        var server = s.Server!;
        var start = s.Player.WorldPosition;
        var from = start.ToBlockPos();
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        var all = server.Generator.TradeCampsWithin(from.X, from.Z, 5000)
            .OrderBy(c => (long)(c.X - from.X) * (c.X - from.X) + (long)(c.Z - from.Z) * (c.Z - from.Z)).ToList();
        if (all.Count == 0) throw new Exception("Kein Lager in 5000 Blöcken");
        var camps = all.GroupBy(c => c.Type).Select(g => g.First()).OrderBy(c => c.Type).ToList();
        var shop = camps.FirstOrDefault(c => c.Type is CampType.Forest or CampType.Plains) ?? camps[0];
        camps.Remove(shop);
        camps.Insert(0, shop);
        Note($"Lager: {string.Join(", ", camps.Select(c => $"{c.Type} {c.Kind} bei {c.Counter}"))}");

        for (int i = 0; i < camps.Count; i++)
        {
            var camp = camps[i];
            await VisitCamp(s, camp);
            var pillar = await CampFromAbove(s, camp, $"{5000 + i}_lager_{camp.Type}".ToLowerInvariant());
            await StandAtCamp(s, camp, 1.6, 4.2, camp.World(0, camp.Floor, 0)); // erst herunter, dann die Säule weg: kein Sturz
            server.SetBlocks([.. pillar.Select(p => (p, BlockIds.Air))]);
            await Until(() => s.TraderFigures is { Count: > 0 }, 10, "Händlerfigur");
            await Seconds(1);
            Shot($"{5010 + i}_haendler_{camp.Type}".ToLowerInvariant());
            if (i == 0) await TradeAtCamp(s, camp);
        }

        // Nachts leuchten die Lampen
        await VisitCamp(s, shop);
        s.Client.SendChat("/zeit 22");
        var night = await CampFromAbove(s, shop, "5030_lager_nacht");
        s.Client.SendChat(At(start));
        await Seconds(0.5);
        server.SetBlocks([.. night.Select(p => (p, BlockIds.Air))]);
        s.Client.SendChat("/zeit 11");
        await Until(() => s.Renderer.IsMeshed(from.Chunk), 30, "zurück am Start");
        await Seconds(2);
    }

    private static string At(Vec3d p) => FormattableString.Invariant($"/tp {p.X} {p.Y} {p.Z}");

    private async Task VisitCamp(GameSession s, TradeCamp camp)
    {
        var front = camp.World(0, camp.Floor, camp.Type == CampType.Treehouse ? 4 : 5); // im Baumhaus steht dort das Geländer
        s.Client.SendChat(At(new Vec3d(front.X + 0.5, front.Y + 0.2, front.Z + 0.5)));
        await Until(() => s.Client.World.HasChunk(camp.Counter.Chunk) && s.Client.World.GetBlock(camp.Counter) == TradeIds.Counter, 60, $"Lager {camp.Type} geladen");
        await Until(() => s.Renderer.IsMeshed(camp.Counter.Chunk), 60, $"Lager {camp.Type} gebaut");
        await Seconds(4);
    }

    /// <summary>Vor das Lager stellen (Lage im Bauplan) und auf einen Punkt schauen.</summary>
    private async Task StandAtCamp(GameSession s, TradeCamp camp, double right, double front, BlockPos look)
    {
        var origin = camp.World(0, camp.Floor, 0).Center - new Vec3d(0, 0.5, 0);
        var side = camp.World(1, camp.Floor, 0).Center - camp.World(0, camp.Floor, 0).Center;
        var ahead = camp.World(0, camp.Floor, 1).Center - camp.World(0, camp.Floor, 0).Center;
        var from = origin + side * right + ahead * front;
        s.Client.SendChat(At(from + new Vec3d(0, 0.05, 0)));
        await Seconds(1);
        LookFrom(s, s.Player.Body.Position, look.Center + new Vec3d(0, 0.9, 0));
        await Seconds(0.8);
    }

    /// <summary>Wo die Säule stehen kann (Lage im Bauplan); genommen wird die Stelle mit der freiesten Sicht.</summary>
    private static readonly (int X, int Z)[] Viewpoints =
        [(7, 12), (-7, 12), (0, 13), (12, 6), (-12, 6), (11, 11), (-11, 11), (12, -6), (-12, -6), (6, -12), (-6, -12), (0, 9)];

    /// <summary>Von einer Plankensäule neben dem Lager darauf schauen; liefert die Säule zum Wegräumen. Im Wald steht leicht ein Stamm davor.</summary>
    private async Task<List<BlockPos>> CampFromAbove(GameSession s, TradeCamp camp, string name)
    {
        var target = camp.World(0, camp.Floor + 1, 0).Center;
        var (x, z) = Viewpoints.MinBy(v => Hidden(s, camp, Eye(camp, v.X, v.Z), target));
        var pillar = Enumerable.Range(-4, camp.Floor + 10).Select(y => camp.World(x, y, z)).Where(p => !camp.Contains(p)
            || s.Client.World.GetBlock(p) == BlockIds.Air).ToList();
        s.Server!.SetBlocks([.. pillar.Select(p => (p, BlockIds.Planks))]);
        var top = pillar[^1];
        await Until(() => s.Client.World.GetBlock(top) == BlockIds.Planks, 30, "Säule");
        var eye = new Vec3d(top.X + 0.5, top.Y + 1.02, top.Z + 0.5);
        s.Client.SendChat(At(eye));
        await Seconds(1.5);
        LookFrom(s, eye, camp.World(0, camp.Floor, 0).Center);
        await Seconds(3);
        Shot(name);
        return pillar;
    }

    private static Vec3d Eye(TradeCamp camp, int x, int z) => camp.World(x, camp.Floor + 5, z).Center + new Vec3d(0, 2.1, 0);

    /// <summary>Wie viel zwischen Auge und Lager steht: Blöcke außerhalb des Lagers entlang der Sichtlinie, nahe am Auge zählen sie mehr.</summary>
    private static double Hidden(GameSession s, TradeCamp camp, Vec3d eye, Vec3d target)
    {
        double sum = 0;
        foreach (var offset in new[] { new Vec3d(0, 0, 0), new Vec3d(2, 0, 0), new Vec3d(-2, 0, 0), new Vec3d(0, 0, 2), new Vec3d(0, 0, -2) })
            for (int i = 0; i < 40; i++)
            {
                var at = (eye + (target + offset - eye) * (i / 40.0)).ToBlockPos();
                if (!camp.Contains(at) && s.Client.World.GetBlock(at) != BlockIds.Air) sum += 1 + (40 - i) / 10.0;
            }
        return sum;
    }

    private async Task TradeAtCamp(GameSession s, TradeCamp camp)
    {
        var server = s.Server!;
        // Die Probenwelt bleibt liegen: voller Vorrat, sonst ist beim zweiten Lauf ausverkauft
        server.SetTraderForTest(camp.CellX, camp.CellZ, t =>
        {
            t.Money = System.Math.Max(t.Money, 60);
            foreach (var o in t.Selling.Concat(t.Buying)) o.Stock = System.Math.Max(o.Stock, 3);
        });
        var trader = server.TraderForTest(camp.CellX, camp.CellZ)!;
        server.ClearInventoryForTest("Probe");
        server.SetSlotForTest("Probe", 0, new ItemStack(TradeIds.Coin, 64));
        // zweimal den ersten und einmal den zweiten Posten dessen, was er ankauft
        int slot = 1;
        foreach (var (offer, lots) in trader.Buying.Take(2).Zip([2, 1]))
        {
            int left = offer.Lot * lots, most = ItemRegistry.MaxStack(offer.Item);
            while (left > 0)
            {
                server.SetSlotForTest("Probe", slot++, new ItemStack(offer.Item, System.Math.Min(left, most)));
                left -= most;
            }
        }
        await Until(() => s.Client.Inventory[0].Id == TradeIds.Coin && slot > 1 && !s.Client.Inventory[slot - 1].IsEmpty, 5, "Münzen und Waren");

        // Rechtsklick auf den Händler selbst, über dem Tresen
        await StandAtCamp(s, camp, 0.0, 3.2, camp.World(0, camp.Floor, 0));
        var stand = camp.Stand;
        LookFrom(s, s.Player.Body.Position, stand + new Vec3d(0, 1.55, 0));
        await Seconds(0.5);
        s.Client.SelectSlot(Enumerable.Range(0, Inventory.HotbarSize).First(i => s.Client.Inventory[i].IsEmpty)); // mit leerer Hand
        await Seconds(0.3);
        await Click();
        await Until(() => s.TradeWindow is { IsOpen: true }, 5, "Handelsfenster nach Klick auf den Händler");
        s.TradeWindow!.RequestClose();
        await Seconds(0.3);

        // und über den Tresen
        s.Client.UseBlock(camp.Counter);
        await Until(() => s.TradeWindow is { IsOpen: true }, 5, "Handelsfenster nach Klick auf den Tresen");
        var window = s.TradeWindow!;
        await Seconds(0.5);
        Shot("5020_handelsfenster");
        window.Add(buying: true, 0, 1);
        window.Add(buying: true, 1, 1);
        window.Add(buying: false, 0, 2);
        window.Add(buying: false, 1, 1);
        await Seconds(0.5);
        Shot("5021_handelsfenster_korb");
        int before = TradeRules.Coins(s.Client.Inventory);
        window.Confirm();
        await Until(() => s.Client.TradeView is { Result: (byte)TradeResult.Done }, 8, $"Handel, Ergebnis {s.Client.TradeView?.Result}");
        await Seconds(0.8);
        int after = TradeRules.Coins(s.Client.Inventory);
        Note($"Handel: {before} -> {after} Münzen, Kasse {s.Client.TradeView!.Money}");
        Shot("5022_gehandelt");

        // Auktionshaus: zwei fremde Angebote und ein eigener Verkauf, dann selbst etwas anbieten
        double day = s.Client.NowMinutes / Farming.MinutesPerDay;
        server.AuctionForTest(house =>
        {
            house.Auctions.Clear();
            void Add(string seller, ushort item, int count, int price, AuctionState state) => house.Auctions.Add(new Auction
                { Id = house.NextId++, Seller = seller, Item = item, Count = count, Price = price, Cut = AuctionHouse.CutOf(price, house.CutPercent), EndsDay = day + 5, State = state });
            Add("Ben", TraderLists.IdOf("leather"), 6, 7, AuctionState.Open);
            Add("Mira", TraderLists.IdOf("cordage"), 24, 4, AuctionState.Open);
            Add("Probe", BlockIds.Torch, 12, 3, AuctionState.Sold);
        });
        server.SetSlotForTest("Probe", 5, new ItemStack(BlockIds.Planks, 20));
        await Until(() => s.Client.Inventory[5].Id == BlockIds.Planks, 5, "Bretter zum Anbieten");
        window.ShowAuction(true);
        window.Pick(5, 8);
        window.ListPicked();
        await Until(() => s.Client.Auctions is { Result: AuctionResult.Listed }, 8, $"Angeboten, Ergebnis {s.Client.Auctions?.Result}");
        await Seconds(0.8);
        Shot("5025_auktion");
        window.RequestClose();
        await Seconds(0.3);

        // Ein Block im Lager bleibt stehen
        var ground = camp.World(1, camp.Floor - 1, 3);
        ushort was = s.Client.World.GetBlock(ground);
        s.Client.RequestBreak(ground);
        await Seconds(1);
        if (s.Client.World.GetBlock(ground) != was) throw new Exception($"Im Lager ließ sich {ground} abbauen");
        Note("Abbauen im Lager abgewiesen");
        Shot("5023_geschuetzt");

        s.SetMapOpen(true);
        await Seconds(2.5);
        Shot("5024_karte");
        s.SetMapOpen(false);
        await Seconds(0.5);
    }
}

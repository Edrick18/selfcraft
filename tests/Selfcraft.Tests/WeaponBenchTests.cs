using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Waffenbank auf dem Server: Plan, Teile, Arbeit mit gehaltener Taste, Abbrechen, Speichern, Ausbessern, und was Mitspieler sehen.</summary>
public static class WeaponBenchTests
{
    private static readonly ushort Hammer = Tool(ToolKind.Hammer), Knife = Tool(ToolKind.Knife);

    private static ushort Tool(ToolKind kind) => ItemRegistry.All.First(d => d.Tool is { Tier: >= 2 } t && t.Kind == kind).Id;

    private static ItemStack Item(int id, int count = 1) => new((ushort)id, count);

    private sealed class Smith : IDisposable
    {
        private readonly GameServer _server;
        public GameClient Client { get; }
        public List<ClientEvent> Events { get; } = [];
        public string Name { get; }
        public BlockPos Bench { get; }

        public Smith(GameServer server, string name, bool build = true)
        {
            (_server, Name) = (server, name);
            Client = GameClient.Connect("127.0.0.1", server.Port, name, TimeSpan.FromSeconds(10));
            Until(() => Client.World.HasChunk(Client.StartPosition.ToBlockPos().Chunk), "Chunk da");
            Bench = Client.StartPosition.ToBlockPos().Offset(1, 0, 1);
            if (build) server.SetBlocks((Bench, BlockIds.WeaponBench));
            Until(() => WeaponBench.Is(Client.World.GetBlock(Bench)), "Bank steht");
        }

        public BenchView? View => Client.Benches.GetValueOrDefault(Bench);

        public void Until(Func<bool> done, string what) => Assert.Eventually(done, () => Client.Poll(Events.Add), $"{Name}: {what}");

        /// <summary>Diesen Stapel in die Hand nehmen.</summary>
        public void Hold(ItemStack stack)
        {
            Client.SelectSlot(0);
            _server.SetSlotForTest(Name, 0, stack);
            Until(() => Assert.Placed(Client.Inventory[0], stack) && Client.Inventory.Selected == 0, "in der Hand");
        }

        public void Click(bool sneak = false) => Client.UseBlock(Bench, sneak);

        public void Choose(int plan)
        {
            Client.Bench(BenchAction.Choose, Bench, plan);
            Until(() => View?.Plan == plan, "Plan liegt auf");
        }

        public void Lay(ItemStack part)
        {
            int before = View!.Laid.Sum(s => s.Count);
            Hold(part);
            Click();
            Until(() => View!.Laid.Sum(s => s.Count) > before, $"{ItemRegistry.Get(part.Id).Name} aufgelegt");
        }

        /// <summary>Die Taste halten, bis dieser Schritt fertig ist.</summary>
        public void Work(ushort tool)
        {
            int step = View!.Step;
            Hold(Item(tool));
            Client.Bench(BenchAction.Work, Bench);
            Until(() => View is null || View.Step > step, $"Schritt {step + 1} fertig");
            Client.Bench(BenchAction.Rest, Bench);
        }

        public bool Heard(string text) => Events.Any(e => e is ClientEvent.Chat c && c.Text.Contains(text));

        public void Dispose() => Client.Dispose();
    }

    private static ServerOptions Options(string dir) => new()
    {
        WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false,
    };

    private static void WithWorld(Action<string> body)
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try { body(dir); }
        finally
        {
            try { Directory.Delete(dir, true); } catch { /* der Server hält vielleicht noch eine Datei */ }
        }
    }

    [Test]
    public static void BuildsAGunFromTheLaidParts() => WithWorld(dir =>
    {
        using var server = new GameServer(Options(dir));
        server.Start();
        using var a = new Smith(server, "Anna");
        using var b = new Smith(server, "Bernd", build: false);

        // mit leerer Hand öffnet sich die Wahl, mit einer Schusswaffe das Umbauen
        a.Hold(ItemStack.Empty);
        a.Click();
        a.Until(() => a.Events.Any(e => e is ClientEvent.BenchOpened { Refit: false }), "Auswahl");
        a.Hold(Item(ItemIds.FlintPistol));
        a.Click();
        a.Until(() => a.Events.Any(e => e is ClientEvent.BenchOpened { Refit: true }), "Umbauen");

        a.Choose(ItemIds.FlintPistol);
        a.Hold(Item(Hammer));
        a.Client.Bench(BenchAction.Work, a.Bench);
        a.Until(() => a.Heard("Es fehlt"), "ohne Teile keine Arbeit");
        System.Threading.Thread.Sleep(2100); // Absagen kommen höchstens alle zwei Sekunden
        a.Hold(Item(ItemIds.LeadBall));
        a.Click();
        a.Until(() => a.Heard("gehört nicht"), "Fremdes wird abgelehnt");
        Assert.Equal(Item(ItemIds.LeadBall), a.Client.Inventory[0], "und bleibt in der Hand");

        // langer Lauf und Ebenholz: Die Pistole besteht aus dem, was aufliegt
        var ebony = GunWood.With(Item(ItemIds.PistolStock), (int)TreeKind.Ebony + 1);
        a.Lay(Item(ItemIds.PistolBarrel0 + 2));
        a.Lay(ebony);
        b.Until(() => b.Client.Benches.TryGetValue(a.Bench, out var v) && v.Laid[0].Id == ItemIds.PistolBarrel0 + 2 && v.Laid[1] == ebony, "sieht Lauf und Schaft");
        System.Threading.Thread.Sleep(2100);
        a.Hold(Item(Knife));
        a.Client.Bench(BenchAction.Work, a.Bench);
        a.Until(() => a.Heard("braucht es einen Hammer"), "falsches Werkzeug");
        Assert.True(a.View is { Step: 0, Progress: 0, Working: false }, "nichts geschehen");

        // Taste loslassen hält den Fortschritt an, der Hammer nutzt sich ab
        a.Hold(Item(Hammer));
        a.Client.Bench(BenchAction.Work, a.Bench);
        a.Until(() => a.View is { Progress: >= 3, Working: true }, "die Arbeit geht voran");
        b.Until(() => b.Client.Benches[a.Bench] is { Working: true, Progress: > 0 }, "sieht die Arbeit");
        a.Client.Bench(BenchAction.Rest, a.Bench);
        a.Until(() => a.View is { Working: false }, "losgelassen");
        int kept = a.View!.Progress;
        System.Threading.Thread.Sleep(500);
        a.Until(() => a.View!.Progress == kept, "steht still");
        a.Client.Bench(BenchAction.Work, a.Bench);
        a.Until(() => a.View!.Step == 1, "erster Schritt fertig");
        a.Until(() => a.View is { Working: false }, "das Schloss fehlt noch, die Arbeit ruht");
        a.Until(() => a.Client.Inventory[0] is { Data: > 0 } used && used.Id == Hammer, "der Hammer ist benutzt");

        a.Lay(Item(ItemIds.Flintlock));
        a.Lay(Item(ItemIds.IronPlate));
        a.Work(Hammer);
        a.Work(Hammer);
        a.Until(() => a.View is null && a.Client.Inventory.CountOf(ItemIds.FlintPistol) == 1, "fertig, die Bank ist frei");
        var gun = a.Client.Inventory.Snapshot().First(s => s.Id == ItemIds.FlintPistol);
        var build = a.Client.Guns.Of(gun)!;
        Assert.True(build[PartSlot.Barrel].Item == ItemIds.PistolBarrel0 + 2 && build[PartSlot.Stock] == FittedPart.Of(ebony) && gun.Data == 0, "aus genau diesen Teilen");
        b.Until(() => !b.Client.Benches.ContainsKey(a.Bench), "sieht die leere Bank");
    });

    [Test]
    public static void CancelBreakAndRestartLoseNoParts() => WithWorld(dir =>
    {
        BlockPos bench;
        using (var server = new GameServer(Options(dir)))
        {
            server.Start();
            using var a = new Smith(server, "Anna");
            bench = a.Bench;
            // Schaft: Der Stamm gibt die Holzart, zwei Zutaten auf einen Klick je Feld
            a.Choose(ItemIds.RifleStock);
            a.Lay(Item(BlockIds.BirchLog, 5));
            Assert.True(a.View!.Laid[0].Count == 1 && a.Client.Inventory[0].Count == 4, "nur so viel, wie der Plan braucht");
            a.Hold(ItemStack.Empty);
            a.Click();
            a.Until(() => a.View!.Laid[0].IsEmpty && a.Client.Inventory.CountOf(BlockIds.BirchLog) == 1, "zurückgenommen");
            a.Lay(Item(BlockIds.BirchLog));
            a.Lay(Item(ItemIds.Tallow));
            a.Hold(Item(Knife));
            a.Client.Bench(BenchAction.Work, a.Bench);
            a.Until(() => a.View!.Progress >= 2, "angefangen");
            a.Client.Bench(BenchAction.Rest, a.Bench);
            // Abbrechen: Die Teile kommen zurück, der Plan ist weg
            a.Hold(ItemStack.Empty);
            a.Click(sneak: true);
            a.Until(() => a.View is null && a.Client.Inventory.CountOf(BlockIds.BirchLog) == 1 && a.Client.Inventory.CountOf(ItemIds.Tallow) == 1, "alles zurück");

            // Bajonett: zwei Platten auf ein Feld, erster Schritt fertig, dann Neustart
            a.Choose(ItemIds.Bayonet);
            a.Lay(Item(ItemIds.IronPlate, 2));
            a.Work(Hammer);
            a.Hold(Item(ItemIds.GunFile));
            a.Client.Bench(BenchAction.Work, a.Bench);
            a.Until(() => a.View is { Step: 1, Progress: >= 4 }, "beim Schleifen");
            a.Client.Bench(BenchAction.Rest, a.Bench);
            a.Until(() => a.View is { Working: false }, "losgelassen");
            server.SaveForTest();
        }
        using (var server = new GameServer(Options(dir)))
        {
            server.Start();
            using var a = new Smith(server, "Anna", build: false);
            Assert.Equal(bench, a.Bench, "dieselbe Bank");
            a.Until(() => a.View is { Plan: ItemIds.Bayonet, Step: 1, Progress: >= 4 } v && v.Laid[0] == Item(ItemIds.IronPlate, 2), "Plan, Teile und Fortschritt sind noch da");
            a.Work(ItemIds.GunFile);
            a.Until(() => a.Client.Inventory.CountOf(ItemIds.Bayonet) == 1, "fertig geschliffen");
            // Bank abbauen: Aufgelegtes fällt heraus
            a.Choose(ItemIds.PoleStock);
            a.Lay(Item(BlockIds.PineLog));
            a.Client.RequestBreak(bench);
            a.Until(() => a.View is null && (a.Client.Inventory.CountOf(BlockIds.PineLog) == 1 || a.Client.Entities.Values.Any(e => e.Kind == EntityKind.Item && e.ItemId == BlockIds.PineLog)), "der Stamm fällt heraus");
        }
    });

    [Test]
    public static void FullListLeavesThePartsOnTheBench() => WithWorld(dir =>
    {
        using var server = new GameServer(Options(dir));
        server.Start();
        using var a = new Smith(server, "Anna");
        server.GunBuilds.Reserve(GunBook.Last); // keine Nummer für eine neue Bauart mehr frei
        a.Choose(ItemIds.HandCannon);
        a.Lay(Item(ItemIds.RoughBarrel0 + 2)); // langer Lauf: nicht die Grundausstattung
        a.Lay(Item(ItemIds.PoleStock));
        a.Lay(Item(ItemIds.IronPlate));
        a.Lay(Item(ItemIds.MatchCord));
        var laid = a.View!.Laid;
        a.Work(Hammer);
        a.Hold(Item(Hammer));
        a.Client.Bench(BenchAction.Work, a.Bench);
        a.Until(() => a.Heard("zu viele verschiedene Umbauten"), "abgelehnt");
        a.Until(() => a.View is { Working: false, Step: 1 } v && v.Laid.SequenceEqual(laid), "alle Teile liegen noch auf der Bank");
        Assert.Equal(0, a.Client.Inventory.CountOf(ItemIds.HandCannon), "keine Waffe entstanden");
        a.Hold(ItemStack.Empty);
        a.Click(sneak: true);
        a.Until(() => a.View is null && laid.All(s => a.Client.Inventory.CountOf(s.Id) == s.Count), "und kommen vollständig zurück");
    });

    [Test]
    public static void RepairKeepsBuildAndLoad() => WithWorld(dir =>
    {
        using var server = new GameServer(Options(dir));
        server.Start();
        using var a = new Smith(server, "Anna");
        foreach (var gun in GunItems.All) Assert.True(WeaponBench.Repair(gun.Item) is { IsRepair: true } r && WeaponBench.Plan(r.Id)!.Output == gun.Item, $"{gun.Name} lässt sich ausbessern");
        Assert.True(WeaponBench.Repair(ItemIds.RifleStock) is null && WeaponBench.Repair(ItemIds.Stick) is null && WeaponBench.Plan(int.MinValue) is null, "ein Schaft nutzt sich nicht ab");

        var worn = Hunting.WithLoad(server.GunForTest(ItemIds.Musket, Item(ItemIds.Bayonet)), ItemIds.LeadBall, 1) with { Data = 40 };
        a.Hold(Item(ItemIds.Musket));
        a.Client.Bench(BenchAction.Choose, a.Bench, -ItemIds.Musket);
        System.Threading.Thread.Sleep(500); // erst muss der Server die Absage erledigt haben, sonst nimmt er gleich die nächste Waffe
        a.Hold(worn);
        Assert.True(a.View is null, "eine neue Waffe nimmt die Bank nicht an");
        a.Choose(-ItemIds.Musket);
        a.Until(() => a.Client.Inventory[0].IsEmpty && a.View!.Laid[0] == worn, "die Waffe liegt auf der Bank");
        a.Lay(Item(ItemIds.IronPlate));
        a.Work(Hammer);
        a.Until(() => a.Client.Inventory.Snapshot().Contains(worn with { Data = 0 }), "wie neu, geladen, mit Bajonett");
    });
}

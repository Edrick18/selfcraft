using Selfcraft.Core.Meshing;
using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Umbausystem der Schusswaffen: Kaliber, Teile und ihre Wirkung, Bauarten mit Nummer (gleiche Teile, Speichern, Mitspieler), Teile wechseln.</summary>
public static class GunBuildTests
{
    private static ItemStack Stock(TreeKind wood, ushort item = ItemIds.RifleStock) => GunWood.With(new ItemStack(item, 1), (int)wood + 1);

    private static ItemStack Item(int id, int count = 1) => new((ushort)id, count);

    private const ushort SmoothShort = ItemIds.SmoothBarrel0, SmoothLong = ItemIds.SmoothBarrel0 + 2;

    // ---------------- Tabellen ----------------

    [Test]
    public static void EveryGunTakesOnlyItsCaliber()
    {
        void Takes(ushort gun, params ushort[] ammo)
        {
            var got = Calibers.All.Where(a => GunItems.Of(gun)!.Takes(a.Item)).Select(a => a.Item).Order();
            Assert.True(got.SequenceEqual(ammo.Order()), $"{GunItems.Of(gun)!.Name} nimmt {string.Join(", ", got.Select(i => ItemRegistry.Get(i).Name))}");
        }
        foreach (ushort gun in new[] { ItemIds.HandCannon, ItemIds.Matchlock, ItemIds.FlintRifle }) Takes(gun, ItemIds.LeadBall, ItemIds.PaperCartridge);
        Takes(ItemIds.Musket, ItemIds.LeadBall, ItemIds.PaperCartridge, ItemIds.LeadShot);
        Takes(ItemIds.FlintPistol, ItemIds.SmallBall, ItemIds.SmallCartridge);
        Takes(ItemIds.Blunderbuss, ItemIds.LeadShot);
        var pistol = Hunting.LauncherOf(ItemIds.FlintPistol)!;
        Assert.True(!Hunting.Fits(pistol, ItemIds.LeadBall) && Hunting.Fits(pistol, ItemIds.SmallBall) && !Hunting.Fits(pistol, ItemIds.IronBolt), "die große Kugel passt nicht in die Pistole");
        Assert.True(Hunting.NoAmmo(pistol).Contains("kleine Bleikugeln"), "die Absage nennt das Kaliber");
        // der Lauf merkt sich nichts, was nicht hineinpasst
        Assert.Equal(((ushort)0, 0), GunState.Loaded(GunState.WithLoad(Item(ItemIds.FlintPistol), ItemIds.LeadBall, 1)), "falsches Kaliber lädt nichts");
        // Patronen: je Kaliber genau eine Sorte Waffen, und die Hülse ist die eigene
        Takes(ItemIds.Revolver, ItemIds.RevolverCase + 1, ItemIds.RevolverCase + 2);
        Takes(ItemIds.HeavyRevolver, ItemIds.HeavyCase + 1, ItemIds.HeavyCase + 2);
        Takes(ItemIds.LeverRifle, ItemIds.LeverCase + 1, ItemIds.LeverCase + 2);
        foreach (ushort gun in new[] { ItemIds.DoubleShotgun, ItemIds.PumpShotgun, ItemIds.AutoShotgun }) Takes(gun, ItemIds.ShotShell, ItemIds.SlugShell);
        foreach (ushort gun in new[] { ItemIds.AutoPistol, ItemIds.Smg, ItemIds.ModernPistol }) Takes(gun, ItemIds.PistolCase + 1, ItemIds.PistolCase + 2);
        foreach (ushort gun in new[] { ItemIds.BoltRifle, ItemIds.SelfLoadingRifle, ItemIds.PrecisionRifle }) Takes(gun, ItemIds.RifleCase + 1, ItemIds.RifleCase + 2);
        Takes(ItemIds.AssaultRifle, ItemIds.ShortCase + 1, ItemIds.ShortCase + 2);
        Assert.True(GunItems.All.Count(g => g.Load == LoadKind.Muzzle) == 6 && GunItems.All.Count == 19, "sechs Vorderlader, dreizehn Waffen mit Patronen");
        Assert.True(GunItems.All.All(g => (g.Load == LoadKind.Muzzle) == (g.Case == 0) && (g.Epoch >= Epoch.Industry) == (g.Case != 0)), "Hülsen gibt es ab der Industrie");
        Assert.True(GunItems.All.All(g => g.Ammo.Length is > 0 and < 16 && g.Calibers.Length > 0), "vier Bit genügen für die Munition");
    }

    [Test]
    public static void StateKeepsBuildAmmoCountAndStep()
    {
        foreach (var gun in GunItems.All)
        foreach (int number in new[] { 0, 1, 517, GunBook.Last })
        {
            var s = GunState.WithBuild(Item(gun.Item), number);
            if (gun.Load != LoadKind.Muzzle)
            {
                foreach (var ammo in gun.Ammo)
                {
                    var full = GunState.WithLoad(GunState.WithLamp(s, true), ammo.Item, gun.Rounds);
                    Assert.True(GunState.Build(full) == number && GunState.Loaded(full) == (ammo.Item, gun.Rounds) && Muzzle.Stage(full) == Muzzle.Empty && GunState.LampOn(full) && full.Extra >= 0, $"{gun.Name}: voll");
                    Assert.Equal(GunState.WithLamp(s, true), GunState.WithLoad(full, 0, 0), "entladen ist wie vorher");
                }
                continue;
            }
            foreach (var ammo in gun.Ammo)
            {
                var full = GunState.WithLoad(s, ammo.Loaded, gun.Rounds);
                Assert.True(GunState.Build(full) == number && Hunting.Loaded(full) == (ammo.Loaded, gun.Rounds) && Muzzle.Stage(full) == Muzzle.Empty, $"{gun.Name}: geladen");
                Assert.Equal(s, Hunting.WithLoad(full, 0, 0), "entladen ist wie vorher");
                var half = Muzzle.WithStage(s, Muzzle.Balled, ammo.Loaded);
                Assert.True(Muzzle.Stage(half) == Muzzle.Balled && GunState.Loaded(half) == (ammo.Loaded, 0) && GunState.Build(half) == number, "Kugel im Lauf, noch nicht festgestoßen");
                Assert.True(Muzzle.Unloaded(half).SequenceEqual([Item(ammo.Loaded), Item(ItemIds.Gunpowder)]), "entladen gibt Kugel und Pulver");
                Assert.True(half.Extra >= 0, "das Vorzeichen bleibt frei");
            }
            Assert.True(Muzzle.Next(Muzzle.WithStage(s, Muzzle.Powdered), paper: false) == LoadStep.Ball && GunState.Build(Muzzle.WithStage(s, Muzzle.Powdered)) == number, "Pulver im Lauf");
        }
        // Armbrüste behalten ihre Kodierung
        Assert.Equal(ItemIds.IronBolt | 1 << 16, Hunting.WithLoad(Item(ItemIds.Crossbow), ItemIds.IronBolt, 1).Extra, "Armbrust wie bisher");
        Assert.Equal((ItemIds.IronBolt, 1), Hunting.Loaded(new ItemStack(ItemIds.Crossbow, 1, 0, ItemIds.IronBolt | 1 << 16)), "und lesbar");
    }

    [Test]
    public static void PartsFitAndKnowStuffAndGrade()
    {
        Assert.Equal(GunParts.All.Count, GunParts.Ids.Distinct().Count(), "jede Kennung einmal");
        foreach (var part in GunParts.All)
        {
            Assert.True(Modern.GroupOf(part.Item) is ModernGroup.GunMods or ModernGroup.GunFits && ItemRegistry.Get(part.Item).Name == part.Name, $"{part.Name}: eigener Gegenstand");
            Assert.True(part.Fits.Length > 0 && part.Fits.Any(g => GunItems.Of(g)!.Epoch <= part.Epoch) || part.Fits.All(g => GunItems.Of(g)!.Epoch >= part.Epoch), $"{part.Name}: passt an Waffen seiner Zeit");
            Assert.True(GunParts.MadeOf(part.Item) is not null && GunItems.Help(part.Item).Length > 20, $"{part.Name}: Werkstoff, Güte und Kurztext");
            // jede Wirkung hat ihren Nachteil: Was etwas verbessert, verschlechtert auch etwas
            if (part.Effect == PartEffect.None) continue;
            if (part.Scope || part.Lamp) continue; // der Vorteil steht nicht in den Zahlen: man sieht weiter; den Nachteil prüft ScopesAndLampsCostHandling
            var gunOf = GunBuild.Equipped(part.Fits[0]);
            var (was, now) = (GunStats.Of(gunOf)!.Rows(), GunStats.Of(gunOf.With(part.Slot, new(part.Item))!)!.Rows());
            if (was.Zip(now).All(x => x.First.Value == x.Second.Value)) continue; // sitzt schon ab Werk daran
            bool better = was.Zip(now).Any(x => x.Second.Value > x.First.Value == x.First.MoreIsBetter && x.Second.Value != x.First.Value);
            bool worse = was.Zip(now).Any(x => x.Second.Value > x.First.Value != x.First.MoreIsBetter && x.Second.Value != x.First.Value);
            Assert.True(better && worse, $"{part.Name}: Vorteil und Nachteil");
        }
        foreach (var gun in GunItems.All)
        {
            Assert.True(gun.Standard.All(p => GunParts.Of(p)!.Fits.Contains(gun.Item)) && GunParts.For(gun.Item, PartSlot.Barrel).Count() == 3, $"{gun.Name}: Grundausstattung passt, drei Läufe");
            var slots = GunParts.SlotsOf(gun.Item).ToList();
            Assert.True(slots.Contains(PartSlot.Barrel) && slots.Contains(PartSlot.Stock) && slots.Contains(PartSlot.Magazine) == (gun.Load == LoadKind.Magazine), $"{gun.Name}: Lauf, Schaft und nur beim Selbstlader ein Magazin");
            if (gun.Epoch < Epoch.Industry) Assert.Equal(gun.Item == ItemIds.Musket ? 3 : 2, slots.Count, $"{gun.Name}: Plätze");
            // Vorderlader und Revolver nehmen keinen Schalldämpfer, alle anderen Büchsen und Pistolen ab dem Strom schon
            bool quiet = GunParts.Fits(gun.Item, PartSlot.Muzzle, ItemIds.Silencer);
            Assert.True(!quiet || gun.Load is not (LoadKind.Muzzle or LoadKind.Cylinder or LoadKind.Breech), $"{gun.Name}: Schalldämpfer");
        }
        Assert.Equal(6, GunParts.SlotsOf(ItemIds.AssaultRifle).Count(), "am Sturmgewehr lässt sich alles wechseln");
        // Was genau gearbeitet sein muss, kommt weder vom Amboss noch von der Bank; ganze Waffen setzt die Bank nur zusammen (EachWeaponNeedsTheMachinesOfItsTime)
        foreach (var made in Forging.All.Select(f => f.Output.Id).Concat(WeaponBench.Plans.Select(p => p.Output)).Concat(Recipes.All.Select(r => r.Output.Id)).Where(id => !GunState.Has(id)))
            Assert.True(GunParts.MadeOf(made) is not { } m || m.Grade <= WeaponBench.BestGrade, $"{ItemRegistry.Get(made).Name}: höchstens sauber");
    }

    [Test]
    public static void PartsChangeTheValuesInOnePlace()
    {
        var plain = GunStats.Of(GunBuild.Standard(ItemIds.Musket))!;
        var gun = plain.Gun;
        Assert.True(plain.Spread == gun.Spread && plain.LoadSeconds == gun.LoadSeconds && plain.Kick == gun.Kick && plain.Aimed == gun.Spread * gun.AimedSpread, "die Tabelle gilt für die Grundausstattung");
        // auch bei Waffen, die ab Werk einen kurzen oder langen Lauf haben
        foreach (var g in GunItems.All) Assert.True(System.Math.Abs(GunStats.Of(GunBuild.Standard(g.Item))!.Raise - g.Raise) < 1e-9, g.Name);

        GunStats With(params ItemStack[] parts) => GunStats.Of(GunBuild.Of(ItemIds.Musket, parts.Select(FittedPart.Of)))!;
        GunStats brief = With(Item(SmoothShort)), far = With(Item(SmoothLong));
        var ball = Calibers.Of(ItemIds.LeadBall)!;
        Assert.True(brief.Raise < plain.Raise && brief.LoadSeconds < plain.LoadSeconds && brief.Aimed > plain.Aimed && brief.Shot(ball).Speed < plain.Shot(ball).Speed, "kurzer Lauf: handlich, aber ungenau");
        Assert.True(far.Raise > plain.Raise && far.LoadSeconds > plain.LoadSeconds && far.Aimed < plain.Aimed && far.Shot(ball).Speed > plain.Shot(ball).Speed, "langer Lauf: umgekehrt");
        GunStats heavy = With(Stock(TreeKind.Ebony)), light = With(Stock(TreeKind.Kapok));
        Assert.True(heavy.Kick < plain.Kick && heavy.Raise > plain.Raise && light.Kick > plain.Kick && light.Raise < plain.Raise, "schweres Holz schluckt Rückstoß, leichtes ist schneller");
        var stab = With(Item(ItemIds.Bayonet));
        Assert.True(stab.Stab == 3 && stab.Reach == 1 && plain.Stab == 0 && stab.LoadSeconds > plain.LoadSeconds, "Bajonett");

        // Schrot aus dem Trichter: mehr Körner, weiter gestreut; die Papierpatrone fliegt als Kugel und lädt schneller
        var shot = Calibers.Of(ItemIds.LeadShot)!;
        GunShot musket = plain.Shot(shot), funnel = GunStats.Of(GunBuild.Standard(ItemIds.Blunderbuss))!.Shot(shot);
        Assert.True(funnel.Pellets > musket.Pellets && funnel.Scatter > musket.Scatter && funnel.Total > musket.Total * 0.8f, "Donnerbüchse");
        Assert.Equal(plain.Shot(ball), plain.Shot(Calibers.Of(ItemIds.PaperCartridge)!), "Patrone und Kugel treffen gleich");
        Assert.True(plain.LoadTime(paper: true) < plain.LoadTime() && System.Math.Abs(plain.LoadTime() - (plain.StepSeconds(LoadStep.Powder) + plain.StepSeconds(LoadStep.Ball) + plain.StepSeconds(LoadStep.Ram))) < 1e-9, "Schritte ergeben das Ganze");
        Assert.True(plain.SpreadAt(0) == plain.Spread && plain.SpreadAt(1) == plain.Aimed && plain.AimAfter(plain.Raise) == 1 && plain.AimAfter(0) == 0, "Anlegen");
        var fork = GunStats.Of(GunBuild.Standard(ItemIds.Matchlock))!;
        Assert.True(fork.SpreadAt(1, sneaking: true) < fork.SpreadAt(1) * 0.6, "Stützgabel beim Schleichen");
    }

    [Test]
    public static void SamePartsShareOneNumber()
    {
        var book = new GunBook();
        var a = GunBuild.Of(ItemIds.Musket, [FittedPart.Of(Stock(TreeKind.Oak)), new(ItemIds.Bayonet)]);
        var b = GunBuild.Of(ItemIds.Musket, [new(ItemIds.Bayonet), FittedPart.Of(Stock(TreeKind.Oak))]);
        Assert.True(a.Equals(b) && a.GetHashCode() == b.GetHashCode(), "Reihenfolge ist egal");
        int first = book.NumberOf(a, out bool added);
        Assert.True(first > 0 && added && book.NumberOf(b, out bool again) == first && !again, "gleiche Teile, gleiche Nummer");
        int other = book.NumberOf(GunBuild.Of(ItemIds.Musket, [FittedPart.Of(Stock(TreeKind.Birch)), new(ItemIds.Bayonet)]), out _);
        Assert.True(other != first && other > 0, "andere Holzart, andere Nummer");
        Assert.Equal(0, book.NumberOf(GunBuild.Standard(ItemIds.Musket), out added), "die Grundausstattung braucht keine");
        Assert.True(!added && GunBuild.Of(ItemIds.Musket, []).IsStandard, "und wird nicht angelegt");

        // unbekannte Nummer, fremde Waffe, Unsinn: Grundausstattung, kein Absturz
        foreach (var odd in new[] { GunState.WithBuild(Item(ItemIds.Musket), 999), GunState.WithBuild(Item(ItemIds.FlintPistol), first), new ItemStack(ItemIds.Musket, 1, 0, int.MaxValue), new ItemStack(ItemIds.Musket, 1, 0, -1) })
            Assert.True(book.Of(odd) is { IsStandard: true } && GunStats.Of(odd, book) is not null && ItemRegistry.Describe(odd).Length > 0, "Grundausstattung");
        Assert.True(book.Of(Item(ItemIds.Crossbow)) is null && GunStats.Of(Item(ItemIds.Crossbow), book) is null, "die Armbrust hat keine Bauart");

        // was nicht passt, kommt gar nicht erst hinein
        Assert.True(a.With(PartSlot.Barrel, new(ItemIds.PistolBarrel0)) is null && a.With(PartSlot.Barrel, default) is null && a.With(PartSlot.Muzzle, new(SmoothLong)) is null, "falsches Teil, leerer Lauf, falscher Platz");
        Assert.True(GunBuild.Standard(ItemIds.AssaultRifle).With(PartSlot.Muzzle, new(ItemIds.Bayonet)) is null && GunBuild.Standard(ItemIds.Revolver).With(PartSlot.Muzzle, new(ItemIds.Silencer)) is null, "kein Schalldämpfer am Revolver");
        Assert.True(a.With(PartSlot.Muzzle, default) is { } bare && bare[PartSlot.Muzzle].IsEmpty && !a[PartSlot.Muzzle].IsEmpty, "das Bajonett geht ab, die alte Bauart bleibt, wie sie ist");
        Assert.True(GunBuild.Of(ItemIds.FlintPistol, [new(ItemIds.Bayonet), new(60000)]).IsStandard, "Fremdes und Unbekanntes fällt weg");

        Assert.Equal(a, ((GunBuildMsg)Protocol.Decode(Protocol.Encode(new GunBuildMsg(7, a)).AsSpan(4))).Build, "Nachricht hin und zurück");
        foreach (IMessage m in new IMessage[] { new GunPartMsg(3, PartSlot.Muzzle, GunPartMsg.Remove, new BlockPos(1, 2, 3)), new PlayerHeldMsg(2, ItemIds.Musket, 0, false, first) })
            Assert.Equal(m, Protocol.Decode(Protocol.Encode(m).AsSpan(4)), "Nachricht hin und zurück");
    }

    [Test]
    public static void PartsKeepOnlyCoarseStates()
    {
        // Ein fein gezählter Zustand gäbe mit jedem Schuss eine neue Nummer: höchstens vier Stufen je Teil, dazu die Holzart
        Assert.True(GunParts.MaxStates == 4 && GunParts.All.All(p => p.States is >= 1 and <= GunParts.MaxStates), "höchstens vier Stufen");
        foreach (var part in GunParts.All)
        {
            var seen = Enumerable.Range(0, 200).Select(n => GunParts.Coarse(new(part.Item, n)))
                .Concat(Enumerable.Range(0, 32).Select(w => GunParts.Coarse(new(part.Item, w << GunWood.Shift | 77)))).Distinct().Count();
            Assert.True(seen <= (part.Wooden ? Trees.All.Count + 1 : part.States), $"{part.Name}: {seen} Zustände");
        }
        var book = new GunBook();
        for (int n = 0; n < 500; n++) book.NumberOf(GunBuild.Of(ItemIds.Musket, [new(ItemIds.Bayonet, n), new(ItemIds.RifleStock, n)]), out _);
        for (int n = 0; n < 500; n++) book.NumberOf(GunBuild.Standard(ItemIds.Musket).With(PartSlot.Muzzle, new(ItemIds.Bayonet, n))!, out _);
        Assert.Equal(1, book.All.Count(), "alle diese Musketen teilen sich eine Nummer");

        // Liste voll: keine neue Nummer, die vorhandenen gelten weiter
        var known = GunBuild.Of(ItemIds.Musket, [new(ItemIds.Bayonet)]);
        book.Reserve(GunBook.Last);
        Assert.Equal(-1, book.NumberOf(GunBuild.Of(ItemIds.Musket, [new(SmoothLong)]), out bool added), "keine Nummer mehr frei");
        Assert.True(!added && book.NumberOf(known, out _) == 1 && book.NumberOf(GunBuild.Standard(ItemIds.Musket), out _) == 0, "Bekanntes geht weiter");
    }

    [Test]
    public static void FullListRefusesWithoutLosingParts() => WithWorld(dir =>
    {
        using var server = new GameServer(Options(dir));
        server.Start();
        using var a = new Someone(server, "Anna");
        var withBayonet = server.GunForTest(ItemIds.Musket, Item(ItemIds.Bayonet));
        server.GunBuilds.Reserve(GunBook.Last);
        var bench = a.Client.StartPosition.ToBlockPos().Offset(1, 0, 1);
        server.SetBlocks((bench, BlockIds.WeaponBench));
        a.Until(() => WeaponBench.Is(a.Client.World.GetBlock(bench)), "Bank steht");
        var loaded = Hunting.WithLoad(withBayonet, ItemIds.LeadBall, 1);
        a.Set(0, loaded);
        a.Set(1, Item(SmoothLong));
        a.Client.FitGunPart(0, PartSlot.Barrel, 1, bench);
        a.Until(() => a.Heard("zu viele verschiedene Umbauten"), "abgelehnt");
        Assert.True(a.Client.Inventory[0] == loaded && a.Client.Inventory[1] == Item(SmoothLong) && a.Client.Inventory.CountOf(ItemIds.LeadBall) == 0, "Waffe, Ladung und Teil unverändert");
        a.Client.FitGunPart(0, PartSlot.Muzzle, null); // zurück zur Grundausstattung geht immer
        a.Until(() => a.Client.Inventory.CountOf(ItemIds.Bayonet) == 1, "das Bajonett kommt zurück");
    });

    [Test]
    public static void EveryPlanCanBeBuiltFromPartsThatExist()
    {
        Assert.Equal(WeaponBench.Plans.Count, WeaponBench.Plans.Select(p => p.Id).Distinct().Count(), "Nummern der Pläne");
        foreach (var item in GunItems.All.Select(g => g.Item)) Assert.True(WeaponBench.For(item) is not null, $"{ItemRegistry.Get(item).Name}: Bauplan");
        // ein Teil kommt aus der Bank oder, was genau sein muss, aus einer Maschine; jedes von irgendwoher
        foreach (var part in GunParts.All)
        {
            bool bench = WeaponBench.For(part.Item) is not null, machine = Machining.All.Any(j => j.Output == part.Item);
            Assert.True(part.Grade > WeaponBench.BestGrade ? machine && !bench : bench, $"{part.Name} ({part.Grade}): Bank {bench}, Maschine {machine}");
            foreach (var job in Machining.All.Where(j => j.Output == part.Item && part.Grade > WeaponBench.BestGrade)) Assert.Equal((int)part.Grade, (int)job.Grade, $"{part.Name}: Güte des Programms");
        }
        foreach (var plan in WeaponBench.Plans)
        {
            string name = ItemRegistry.Get(plan.Output).Name;
            Assert.True(plan.Parts.Length is > 0 and <= WeaponBench.Slots && plan.Steps[0].Parts.Length > 0 && plan.Seconds > 3, $"{name}: Teile und Dauer");
            for (int i = 0; i < plan.Parts.Length; i++) Assert.True(plan.Accepts(i, plan.Parts[i].Item) && !plan.Accepts(i, ItemIds.Rot) && plan.PartName(i).Length > 0, $"{name}: nimmt seine Teile");
        }
        var musket = WeaponBench.For(ItemIds.Musket)!;
        ItemStack[] laid = [Item(SmoothLong), Stock(TreeKind.Purpleheart), Item(ItemIds.Flintlock), Item(ItemIds.IronPlate)];
        Assert.True(laid.Select((s, i) => musket.Accepts(i, s.Id)).All(ok => ok) && !musket.Accepts(0, ItemIds.RifledBarrel0), "jeder passende Lauf, kein fremder");
        var build = musket.Build(laid)!;
        Assert.True(build[PartSlot.Barrel].Item == SmoothLong && GunWood.Kind(GunWood.Of(build[PartSlot.Stock].Stack)) == TreeKind.Purpleheart, "die Waffe besteht aus dem, was auflag");
        var stock = WeaponBench.For(ItemIds.RifleStock)!.Result([Item(BlockIds.BirchLog), Item(ItemIds.Tallow)]);
        Assert.True(stock.Id == ItemIds.RifleStock && GunWood.Kind(GunWood.Of(stock)) == TreeKind.Birch && ItemRegistry.Describe(stock).Contains("Birke"), "der Schaft behält seine Holzart");
        Assert.True(WeaponBench.For(ItemIds.RifleStock)!.Build([]) is null, "ein Schaft ist keine Waffe");
    }

    // ---------------- Auf dem Server ----------------

    private sealed class Someone : IDisposable
    {
        private readonly GameServer _server;
        public GameClient Client { get; }
        public List<ClientEvent> Events { get; } = [];
        public string Name { get; }

        public Someone(GameServer server, string name)
        {
            (_server, Name) = (server, name);
            Client = GameClient.Connect("127.0.0.1", server.Port, name, TimeSpan.FromSeconds(10));
            Until(() => Client.World.HasChunk(Client.StartPosition.ToBlockPos().Chunk), "Chunk da");
        }

        public void Until(Func<bool> done, string what) => Assert.Eventually(done, () => Client.Poll(Events.Add), $"{Name}: {what}");

        public void Set(int slot, ItemStack stack)
        {
            _server.SetSlotForTest(Name, slot, stack);
            Until(() => Assert.Placed(Client.Inventory[slot], stack), "im Feld");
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
    public static void SwappingPartsReturnsTheOldOneAndOthersSeeIt() => WithWorld(dir =>
    {
        using var server = new GameServer(Options(dir));
        server.Start();
        using var a = new Someone(server, "Anna");
        using var b = new Someone(server, "Bernd");
        a.Client.SelectSlot(0);
        a.Set(0, Item(ItemIds.Musket));
        a.Set(1, Item(ItemIds.Bayonet));
        a.Set(2, Item(ItemIds.PistolBarrel0));
        a.Set(3, Item(SmoothLong));
        GunBuild Mine() => a.Client.Guns.Of(a.Client.Inventory[0])!;

        // unterwegs: die Mündung geht, der Lauf nicht
        a.Client.FitGunPart(0, PartSlot.Muzzle, 1);
        a.Until(() => a.Client.Inventory[1].IsEmpty && Mine()[PartSlot.Muzzle].Item == ItemIds.Bayonet, "das Bajonett sitzt");
        a.Client.FitGunPart(0, PartSlot.Barrel, 3);
        a.Until(() => a.Heard("Waffenbank"), "Läufe wechselt man an der Bank");
        Assert.True(a.Client.Inventory[3] == Item(SmoothLong) && Mine()[PartSlot.Barrel].Item == ItemIds.SmoothBarrel0 + 1, "nichts getauscht");
        b.Until(() => b.Client.HeldOf(a.Client.PlayerId) is { Id: ItemIds.Musket } held && b.Client.Guns.Of(held)![PartSlot.Muzzle].Item == ItemIds.Bayonet, "Bernd sieht das Bajonett");

        // an der Bank, geladen: Die Ladung kommt mit dem alten Lauf zurück
        var bench = a.Client.StartPosition.ToBlockPos().Offset(1, 0, 1);
        server.SetBlocks((bench, BlockIds.WeaponBench));
        a.Until(() => WeaponBench.Is(a.Client.World.GetBlock(bench)), "Bank steht");
        a.Set(0, Hunting.WithLoad(a.Client.Inventory[0], ItemIds.LeadBall, 1));
        double loadBefore = GunStats.Of(a.Client.Inventory[0], a.Client.Guns)!.LoadSeconds;
        a.Client.FitGunPart(0, PartSlot.Barrel, 2, bench);
        a.Until(() => a.Heard("passt nicht"), "der Pistolenlauf passt nicht");
        a.Client.FitGunPart(0, PartSlot.Barrel, 3, bench);
        a.Until(() => Mine()[PartSlot.Barrel].Item == SmoothLong, "langer Lauf");
        Assert.True(a.Client.Inventory.CountOf(ItemIds.SmoothBarrel0 + 1) == 1 && a.Client.Inventory.CountOf(SmoothLong) == 0, "der alte Lauf ist im Gepäck");
        Assert.True(Hunting.Loaded(a.Client.Inventory[0]).Count == 0 && a.Client.Inventory.CountOf(ItemIds.LeadBall) == 1 && a.Client.Inventory.CountOf(ItemIds.Gunpowder) == 1, "entladen, nichts verloren");
        Assert.True(Mine()[PartSlot.Muzzle].Item == ItemIds.Bayonet && GunStats.Of(a.Client.Inventory[0], a.Client.Guns)!.LoadSeconds > loadBefore, "das Bajonett bleibt, die Werte ändern sich");

        a.Client.FitGunPart(0, PartSlot.Barrel, null, bench);
        a.Until(() => a.Heard("Ohne Lauf"), "ganz ohne Lauf geht es nicht");
        a.Client.FitGunPart(0, PartSlot.Muzzle, null);
        a.Until(() => Mine()[PartSlot.Muzzle].IsEmpty && a.Client.Inventory.CountOf(ItemIds.Bayonet) == 1, "abgenommen, zurück im Gepäck");
        b.Until(() => b.Client.Guns.Of(b.Client.HeldOf(a.Client.PlayerId))![PartSlot.Barrel].Item == SmoothLong, "Bernd sieht den langen Lauf");
    });

    [Test]
    public static void BuildSurvivesChestGroundDeathAndSaving() => WithWorld(dir =>
    {
        ItemStack gun;
        BlockPos chest;
        ItemStack[] parts = [Item(SmoothShort), Stock(TreeKind.Ebony), Item(ItemIds.Bayonet)];
        void Check(GunBuild? build) =>
            Assert.True(build is not null && build.Equals(GunBuild.Of(ItemIds.Musket, parts.Select(FittedPart.Of))) && !build.IsStandard, "alle Teile noch daran");
        using (var server = new GameServer(Options(dir)))
        {
            server.Start();
            using var a = new Someone(server, "Anna");
            gun = Hunting.WithLoad(server.GunForTest(ItemIds.Musket, parts), ItemIds.LeadBall, 1) with { Data = 17 };
            a.Client.SelectSlot(0);
            a.Set(0, gun);
            Check(a.Client.Guns.Of(a.Client.Inventory[0]));
            // fallen lassen (vor die eigenen Füße) und aufheben
            a.Client.SendMove(a.Client.StartPosition, 0, -1.5f, false);
            a.Client.Drop(wholeStack: true);
            a.Until(() => a.Client.Inventory[0].IsEmpty && a.Client.Entities.Values.Any(e => e.Kind == EntityKind.Item && e.ItemId == ItemIds.Musket), "liegt am Boden");
            a.Until(() => a.Client.Inventory.Snapshot().Contains(gun), "aufgehoben, unverändert");
            // Truhe
            chest = a.Client.StartPosition.ToBlockPos().Offset(1, 0, 1);
            server.SetBlocks((chest, BlockIds.Chest));
            a.Until(() => a.Client.World.GetBlock(chest) == BlockIds.Chest, "Truhe steht");
            server.PutInContainerForTest(chest, 2, gun);
            a.Until(() => server.ContainerSlotsForTest(chest) is { Length: > 2 } slots && slots[2] == gun, "in der Truhe");
            // Tod: Die Waffe fällt mit allem anderen
            server.HurtPlayerForTest("Anna", 1000);
            a.Until(() => a.Client.IsDead, "gestorben");
            server.SaveForTest();
        }
        Assert.True(File.Exists(Path.Combine(dir, "guns.json")), "Bauarten im Spielstand");
        using (var server = new GameServer(Options(dir)))
        {
            server.Start();
            Check(server.GunBuilds.Of(gun));
            using var a = new Someone(server, "Anna");
            a.Until(() => server.ContainerSlotsForTest(chest) is { Length: > 2 } slots && slots[2] == gun, "die Truhe hält sie geladen und abgenutzt");
            Check(a.Client.Guns.Of(gun));
            // eine zweite gleiche Waffe bekommt nach dem Laden dieselbe Nummer
            Assert.Equal(GunState.Build(gun), GunState.Build(server.GunForTest(ItemIds.Musket, parts)), "dieselbe Nummer");
            // was beim Tod gefallen ist, liegt noch da
            if (a.Client.IsDead) a.Client.Respawn();
            a.Until(() => !a.Client.IsDead, "wieder da");
            a.Until(() => a.Client.Inventory.Snapshot().Contains(gun), "vom Boden aufgehoben, unverändert");
        }
    });

    /// <summary>Bild im Fach und Hovertext richten sich nach den Teilen; unbekannte Nummern zeigen die Grundausstattung.</summary>
    [Test]
    public static void IconAndTextShowTheParts()
    {
        var book = new GunBook();
        int birch = ((int)TreeKind.Birch + 1) << GunWood.Shift;
        book.Set(1, GunBuild.Of(ItemIds.Musket, [new FittedPart((ushort)(ItemIds.SmoothBarrel0 + 2)), new FittedPart(ItemIds.RifleStock, birch), new FittedPart(ItemIds.Bayonet)]));
        var plain = new ItemStack(ItemIds.Musket, 1);
        var built = new ItemStack(ItemIds.Musket, 1, 0, 1);
        Assert.True(BodyIcons.Image(ItemIds.Musket).AsSpan().SequenceEqual(BodyIcons.Render(plain, book)), "Grundausstattung wie das Bild der Waffe");
        Assert.True(BodyIcons.Image(ItemIds.Musket).AsSpan().SequenceEqual(BodyIcons.Render(new ItemStack(ItemIds.Musket, 1, 0, 99), book)), "unbekannte Nummer");
        Assert.True(!BodyIcons.Image(ItemIds.Musket).AsSpan().SequenceEqual(BodyIcons.Render(built, book)), "Umbau sieht anders aus");
        string text = GunText.Below(built, book);
        foreach (string word in (string[])["Birke", GunParts.Of(ItemIds.Bayonet)!.Name, GunParts.Of((ushort)(ItemIds.SmoothBarrel0 + 2))!.Name])
            Assert.True(text.Contains(word), $"{word} fehlt in: {text}");
        Assert.Equal("", GunText.Below(new ItemStack(ItemIds.IronPlate, 1), book), "kein Zusatz bei anderem");
    }

    /// <summary>
    /// Jedes Anbauteil einer Waffe mit Patronen sieht man ihr an, einzeln und zusammen, auch offen, ohne flimmernde Flächen. Nicht jede Mischung wird gebaut
    /// (das wären Tausende), aber jedes Teil an jeder Waffe und je Waffe eine mit allem daran.
    /// </summary>
    [Test]
    public static void EveryPartShowsOnEveryGun()
    {
        var wrong = new List<string>();
        foreach (var gun in GunItems.All.Where(g => g.Load != LoadKind.Muzzle))
        {
            var looks = new Dictionary<string, string>();
            void Try(string name, GunLook look, bool own = true)
            {
                var m = Models.GunMesh(look, inHand: false);
                string shape = string.Join(";", m.Positions.Select(v => v.ToString("0.000"))) + string.Join(";", m.Layers);
                if (own && !looks.TryAdd(shape, name)) wrong.Add($"{gun.Name}, {name} sieht aus wie {looks[shape]}");
                foreach (var hit in FlickerTests.Pairs(m, [.. Enumerable.Range(0, m.VertexCount / 24 * 6).Select(q => $"#{q / 6}")]).Take(1)) wrong.Add($"{gun.Name}, {name}: {hit}");
            }
            var plain = GunBuild.Equipped(gun.Item);
            var all = plain;
            Try("Grundausstattung", new GunLook(plain));
            foreach (var slot in GunParts.SlotsOf(gun.Item))
            {
                foreach (var part in GunParts.For(gun.Item, slot).Where(p => p.Item != plain[slot].Item))
                {
                    var build = plain.With(slot, new FittedPart(part.Item))!;
                    Try(part.Name, new GunLook(build));
                    all = all.With(slot, new FittedPart(part.Item))!;
                }
                if (slot == PartSlot.Magazine) Try("ohne Magazin", new GunLook(plain.With(slot, default)!));
            }
            Try("alles daran", new GunLook(all), own: false);
            if (GunParts.For(gun.Item, PartSlot.Stock).FirstOrDefault(p => p.Wooden) is { } wooden)
                Try("Birke", new GunLook(plain.With(PartSlot.Stock, new FittedPart(wooden.Item, (int)TreeKind.Birch + 1 << GunWood.Shift))!));
            // der Verschluss bewegt sich in Stufen; jede ist sauber, und ganz offen sieht man es
            for (byte open = 1; open <= GunLook.Steps; open++)
                Try($"offen {open}", new GunLook(plain) { Open = open, Filled = (byte)(gun.KeepsCases ? 1 : 0), Spent = (byte)(gun.KeepsCases ? 1 : 0) }, own: open == GunLook.Steps);
            Try("alles daran, offen", new GunLook(all) { Open = GunLook.Steps, Rested = true, Lit = true }, own: false);
            for (byte turn = 1; gun.Load == LoadKind.Cylinder && turn < 4; turn++) Try($"Trommel gedreht {turn}", new GunLook(plain) { Turn = turn });
        }
        Assert.True(wrong.Count == 0, $"{wrong.Count}:\n" + string.Join("\n", wrong.Take(25)));
    }

    /// <summary>Zielfernrohre und Lampen kosten Handlichkeit; jede andere Wirkung prüft <see cref="PartsFitAndKnowStuffAndGrade"/>.</summary>
    [Test]
    public static void WallAndShowcaseShowTheParts()
    {
        var book = new GunBook();
        book.Set(1, GunBuild.Equipped(ItemIds.AssaultRifle).With(PartSlot.Muzzle, new(ItemIds.FineSilencer))!.With(PartSlot.Sight, new(ItemIds.RedDot))!);
        foreach (ushort block in new[] { Shelves.ToolWall, Shelves.Showcase })
        {
            int Corners(int build, GunBook? guns)
            {
                var places = new ItemStack[Shelves.ShowPlaces];
                places[0] = new ItemStack(ItemIds.AssaultRifle, 1, 0, build);
                var m = new MeshData();
                Models.EmitShelved(m, block, places, 1, 0, guns);
                return m.VertexCount;
            }
            Assert.True(Corners(0, book) > 0 && Corners(1, book) > Corners(0, book), $"{ItemRegistry.Get(block).Name}: Visier und Schalldämpfer sind zu sehen");
            Assert.Equal(Corners(0, book), Corners(1, null), "ohne die Liste der Bauarten die Grundausstattung");
        }
    }

    /// <summary>
    /// Im Anschlag ist die Linie über Kimme und Korn frei: Schussbereit steht nichts vor dem Ziel, kein Hahn und kein Anbauteil, und das Erste, was man
    /// darunter in der Mitte sieht, ist das Korn. Mit Visier geht der Blick mitten hindurch.
    /// </summary>
    [Test]
    public static void NothingStandsInTheSightLine()
    {
        var faults = new List<string>();
        int seen = 0;
        foreach (var gun in GunItems.All)
        {
            var standard = GunBuild.Equipped(gun.Item);
            var builds = new List<(string Name, GunBuild Build)> { ("Grundausstattung", standard) };
            foreach (var part in GunParts.All.Where(p => GunParts.Fits(gun.Item, p.Slot, p.Item) && standard[p.Slot].Item != p.Item))
            {
                if (standard.With(part.Slot, new(part.Item)) is not { } one) continue;
                builds.Add((part.Name, one));
                // jedes Visier auch zusammen mit jedem anderen Teil
                foreach (var sight in GunParts.All.Where(p => p.Slot == PartSlot.Sight && part.Slot != PartSlot.Sight && GunParts.Fits(gun.Item, p.Slot, p.Item)))
                    if (one.With(PartSlot.Sight, new(sight.Item)) is { } two) builds.Add(($"{part.Name} und {sight.Name}", two));
            }
            foreach (var (name, build) in builds)
            {
                ushort sight = build[PartSlot.Sight].Item;
                if (GunParts.Of(sight) is { Scope: true }) continue; // durch das Fernrohr sieht man nur sein Bild
                seen++;
                var mesh = Models.GunMesh(new GunLook(build, Ready: true), inHand: false);
                float line = Models.SightLine(build), eye = -Models.EyeDistance(gun), rise = sight == 0 ? 0.38f : 0;
                float FirstAt(float x, float slope)
                {
                    float best = float.MaxValue;
                    for (int i = 0; i < mesh.Indices.Count; i += 3)
                        if ((int)mesh.Layers[mesh.Indices[i]] is var tile && !Glazing.IsGlassTile(tile) && tile != WeaponBench.Tile(WeaponBench.TileRedDot) && Hit(mesh, i, (x, eye, line + rise), (0, 1, slope)) is { } t && t < best) best = t;
                    return best == float.MaxValue ? best : best + eye;
                }
                foreach (float x in (float[])[-0.03f, 0.03f])
                    if (FirstAt(x, 0) is < 60 and var y) { faults.Add($"{gun.Name} ({name}): {y:0.0} steht vor dem Ziel"); break; }
                if (sight != 0) continue;
                float muzzle = Models.MuzzleOf(build).Y, breech = Models.GunAxis(gun.Item).Breech;
                for (float slope = 0; slope > -0.2f; slope -= 0.002f)
                    if (FirstAt(0.03f, slope) is < 60 and var first)
                    {
                        if (first < breech + (muzzle - breech) * 0.3f) faults.Add($"{gun.Name} ({name}): Unter der Linie steht zuerst etwas bei {first - breech:0.0} statt des Korns ({slope:0.000})");
                        break;
                    }
            }
        }
        Assert.True(faults.Count == 0, $"{faults.Count} von {seen}: " + string.Join("\n", faults.Take(60)));
        Assert.True(seen > 100, $"viele Bauarten geprüft ({seen})");
    }

    /// <summary>Wie weit ein Strahl fliegt, bis er dieses Dreieck trifft; null, wenn er es verfehlt.</summary>
    private static float? Hit(MeshData m, int index, (float X, float Y, float Z) from, (float X, float Y, float Z) way)
    {
        (float X, float Y, float Z) P(int i) => (m.Positions[m.Indices[i] * 3] * 16, m.Positions[m.Indices[i] * 3 + 1] * 16, m.Positions[m.Indices[i] * 3 + 2] * 16);
        static (float X, float Y, float Z) Minus((float X, float Y, float Z) a, (float X, float Y, float Z) b) => (a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        static (float X, float Y, float Z) Cross((float X, float Y, float Z) a, (float X, float Y, float Z) b) => (a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
        static float Dot((float X, float Y, float Z) a, (float X, float Y, float Z) b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        var (a, e, f) = (P(index), Minus(P(index + 1), P(index)), Minus(P(index + 2), P(index)));
        var h = Cross(way, f);
        float det = Dot(e, h);
        if (MathF.Abs(det) < 1e-7f) return null;
        var s = Minus(from, a);
        float u = Dot(s, h) / det;
        if (u is < 0 or > 1) return null;
        var q = Cross(s, e);
        float v = Dot(way, q) / det;
        if (v < 0 || u + v > 1) return null;
        return Dot(f, q) / det is > 0 and var t ? t : null;
    }

    [Test]
    public static void ScopesAndLampsCostHandling()
    {
        foreach (var part in GunParts.All.Where(p => p.Scope || p.Lamp))
        foreach (ushort item in part.Fits)
        {
            GunStats was = GunStats.Of(GunBuild.Equipped(item))!, now = GunStats.Of(GunBuild.Equipped(item).With(part.Slot, new(part.Item))!)!;
            Assert.True(now.Raise > was.Raise, $"{part.Name}: das Anlegen dauert länger");
            Assert.True(part.Lamp ? now.Lamp && !was.Lamp : now.Zoom < was.Zoom * 0.7 && now.Aimed < was.Aimed, $"{part.Name}: leuchtet oder holt heran");
        }
    }

    /// <summary>Jeder Vorderlader in jeder Zusammenstellung hat eine eigene Form, ohne flimmernde Flächen, und jedes Teil sieht man ihm an.</summary>
    [Test]
    public static void EveryBuildHasItsOwnShape()
    {
        var wrong = new List<string>();
        foreach (var gun in GunItems.All.Where(g => g.Load == LoadKind.Muzzle))
        {
            var looks = new Dictionary<string, string>();
            var barrels = GunParts.For(gun.Item, PartSlot.Barrel).ToList();
            foreach (var barrel in barrels)
            foreach (int wood in (int[])[0, (int)TreeKind.Birch + 1, (int)TreeKind.Ebony + 1])
            foreach (ushort muzzle in GunParts.For(gun.Item, PartSlot.Muzzle).Select(p => p.Item).Prepend((ushort)0))
            foreach (bool ready in (bool[])[false, true])
            {
                var stock = GunParts.For(gun.Item, PartSlot.Stock).First().Item;
                var build = GunBuild.Of(gun.Item, [new FittedPart(barrel.Item), new FittedPart(stock, wood << GunWood.Shift), new FittedPart(muzzle)]);
                var m = Models.GunMesh(new GunLook(build, ready), inHand: false);
                string name = $"{gun.Name}, {barrel.Name}, Holz {wood}, Mündung {muzzle}, {(ready ? "bereit" : "leer")}";
                string look = string.Join(";", m.Positions.Select(v => v.ToString("0.000"))) + string.Join(";", m.Layers);
                if (!looks.TryAdd(look, name)) wrong.Add($"{name} sieht aus wie {looks[look]}");
                int boxes = m.VertexCount / 24;
                foreach (var hit in FlickerTests.Pairs(m, [.. Enumerable.Range(0, boxes * 6).Select(q => $"#{q / 6}")]).Take(1)) wrong.Add($"{name}: {hit}");
            }
        }
        Assert.True(wrong.Count == 0, string.Join("\n", wrong.Take(12)));
        // unbekannte Teile oder Nummern: die Grundausstattung, kein Absturz
        Assert.True(!Models.Item(new ItemStack(ItemIds.Musket, 1, 0, 4711), new GunBook()).IsEmpty, "unbekannte Bauart");
        foreach (var part in GunParts.All) Assert.True(!Models.Item(new ItemStack(part.Item, 1), null).IsEmpty, part.Name);
        // Holzart am losen Schaft
        var plain = Models.Item(new ItemStack(ItemIds.RifleStock, 1), null);
        var birch = Models.Item(GunWood.With(new ItemStack(ItemIds.RifleStock, 1), (int)TreeKind.Birch + 1), null);
        Assert.True(!plain.Layers.SequenceEqual(birch.Layers), "Birke sieht anders aus");
    }
}

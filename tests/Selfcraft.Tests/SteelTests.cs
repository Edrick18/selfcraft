using System.Net;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Paket Steel: Kennungen, Regeln von Puddelofen, Konverter und Supraleiterkabel, Formen, dazu der Server in den Teilen Puddelofen und Konverter.</summary>
public static partial class SteelTests
{
    private static readonly ushort SteelIngot = Metals.Ingot(Metal.Steel);

    private sealed class Game : IDisposable
    {
        public readonly GameServer Server;
        public readonly GameClient Anna;
        public readonly BlockPos At;
        public string LastChat = "";
        private readonly string _dir;
        private readonly bool _keep;

        public Game(string? dir = null, BlockPos? at = null, double speed = 10)
        {
            _keep = dir is not null;
            _dir = dir ?? MechanicsTests.TempDir();
            Server = new GameServer(new ServerOptions
            {
                WorldDirectory = _dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback,
                ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false, QuickIgnite = true, FireSpeed = speed,
            });
            Server.Start();
            Anna = GameClient.Connect("127.0.0.1", Server.Port, "Anna", TimeSpan.FromSeconds(10));
            At = at ?? MechanicsTests.Area(Anna, Pump);
            Wait(() => Anna.World.HasChunk(At.Chunk) && Anna.World.HasChunk(At.Offset(6, 6, 4).Chunk) && Anna.World.HasChunk(At.Offset(-4, -4, -4).Chunk), "geladen");
        }

        public void Pump() => Anna.Poll(e => { if (e is ClientEvent.Chat c) LastChat = c.Text; });

        public void Wait(Func<bool> condition, string what, double seconds = 15)
        {
            long until = Server.TickForTest + (long)(seconds * GameServer.TicksPerSecond);
            bool ok = false;
            Assert.Eventually(() => (ok = condition()) || Server.TickForTest >= until, Pump, $"{what}: der Server steht", 600_000);
            Assert.True(ok, $"{what} (nach {seconds} s im Spiel nicht erfüllt; zuletzt „{LastChat}“)");
        }

        public void Ticks(int n)
        {
            long until = Server.TickForTest + n;
            Assert.Eventually(() => Server.TickForTest >= until, Pump, $"{n} Takte: der Server steht", 600_000);
        }

        public ushort Block(BlockPos p) => Anna.World.GetBlock(p);

        public void Set(params (BlockPos Pos, ushort Id)[] blocks)
        {
            Server.SetBlocks(blocks);
            Wait(() => blocks.All(b => SteelIds.ItemOf(Block(b.Pos)) == SteelIds.ItemOf(b.Id)), "aufgebaut");
        }

        public ItemStack Held => Anna.Inventory[0];

        public void Hand(ItemStack stack)
        {
            Server.SetSlotForTest("Anna", 0, stack);
            Anna.SelectSlot(0);
            Wait(() => Held.Id == stack.Id && Held.Count == stack.Count && Anna.Inventory.Selected == 0, "in der Hand");
        }

        public void Hand(ushort id, int count = 1) => Hand(id == 0 ? ItemStack.Empty : new ItemStack(id, count));

        /// <summary>Anna steht vor der Anlage und schaut in diese Richtung (0 Norden, 1 Osten, 2 Süden, 3 Westen).</summary>
        public void Stand(BlockPos feet, int look)
        {
            Server.SetBlocks((feet.Offset(0, -1, 0), BlockIds.Stone));
            var to = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
            Anna.SendChat(FormattableString.Invariant($"/tp {to.X} {to.Y} {to.Z}"));
            Wait(() => Server.PositionForTest("Anna") is { } p && (p - to).Length < 0.6, "Anna steht da");
            Anna.SendMove(to, Enumerable.Range(0, 4).Select(i => (float)(i * System.Math.PI / 2)).First(y => Doors.FacingFromYaw(y) == look), 0);
            Ticks(4);
        }

        public int Count(BlockPos p, ushort id) => Server.ContainerSlotsForTest(p).Where(s => s.Id == id).Sum(s => s.Count);
        public int Have(ushort id) => Anna.Inventory.CountOf(id) + Server.LooseItemCount(id) + (Anna.OffHand.Id == id ? Anna.OffHand.Count : 0);
        public void Put(BlockPos p, int slot, ushort id, int count) => Server.PutInContainerForTest(p, slot, new ItemStack(id, count));

        public void Dispose()
        {
            Anna.Dispose();
            Server.Dispose();
            if (!_keep) MechanicsTests.Cleanup(_dir);
        }
    }

    // ---------------- Kennungen und Formen ----------------

    [Test]
    public static void NumbersStay()
    {
        Assert.True(SteelIds.Cable == 51300 && SteelIds.Firebox == 51310 && SteelIds.Hearth == 51318 && SteelIds.Flue == 51326 && SteelIds.Stand == 51340 && SteelIds.Vessel == 51350 && SteelIds.Mold == 51370,
            "Blöcke stehen in Spielständen");
        Assert.True(SteelIds.Rabble == 29750 && SteelIds.EmptyLadle == 29751 && SteelIds.FullLadle == 29752, "Gegenstände auch");
        Assert.True((int)SteelIds.PuddlingKind == 237 && (int)SteelIds.ConverterKind == 238 && (int)SteelIds.MoldKind == 239, "Behälterarten");
        foreach (var def in BlockRegistry.All.Where(d => SteelIds.Is(d.Id)))
        {
            ushort item = SteelIds.ItemOf(def.Id);
            Assert.True(def.Drop == item, $"{def.Key}: gibt sich selbst");
            Assert.Equal(item == def.Id, ItemCatalog.Listed.Any(d => d.Id == def.Id), $"{def.Key}: genau einmal in der Liste");
            if (SteelIds.IsCable(def.Id)) continue;
            Assert.Equal(def.Id, Facings.Make(Facings.Base(def.Id), Facings.Of(def.Id)), $"{def.Key}: Richtung hin und zurück");
            Assert.True(Models.SteelBlock(def.Id) is { Count: > 2 } boxes, $"{def.Key}: hat einen Körper");
            Assert.True(SteelIds.Lit(def.Id, SteelIds.IsHot(def.Id)) == def.Id, $"{def.Key}: bleibt, was er ist");
        }
    }

    [Test]
    public static void MarkersCarryEverything()
    {
        var v = new PuddleView(PuddleFault.None, PuddleStep.Boiling, true, true, 1390, 8, 0.5, 0.12, new(ItemIds.Coal, 5), new(ItemIds.PigIron, 3), ItemStack.Empty, new(ItemIds.Slag, 2));
        Assert.Equal(v, Puddling.View(Puddling.Marker(v))!.Value, "Puddelofen");
        var b = new BlowView(true, true, false, false, 0.98, 48, 44, 1650, new(ItemIds.Coke, 3), new(ItemIds.PigIron, 9), new(ItemIds.Slag, 1));
        Assert.Equal(b, Converting.View(Converting.Marker(b))!.Value, "Birne");
        var m = new MoldView(12, 1590, new(SteelIngot, 2));
        Assert.Equal(m, Converting.ViewMold(Converting.Marker(m))!.Value, "Kokille");
        Assert.True(Puddling.View(null) is null && Converting.View([]) is null && Converting.ViewMold(null) is null, "ohne Meldung nichts");
    }

    // ---------------- Regeln ----------------

    [Test]
    public static void PuddlingNumbers()
    {
        for (int n = 1; n <= Puddling.Charge; n++)
        {
            Assert.Equal(n, Puddling.Blooms(n, 0), "gut gerührt geht nichts verloren");
            Assert.True(Puddling.Blooms(n, Puddling.MostWaste) is var least && least >= 1 && least <= n, "eine Luppe bleibt immer");
            Assert.True(Puddling.Slag(n, 0) >= 1, "Schlacke fällt immer an");
        }
        Assert.Equal(6, Puddling.Blooms(8, Puddling.MostWaste), "höchstens ein Viertel verbrennt");
        Assert.True(Puddling.Target(ItemIds.Coal, Puddling.ChimneyLeast) > Puddling.WorkTemperature && Puddling.Target(ItemIds.Charcoal, Puddling.ChimneyLeast) > Puddling.WorkTemperature, "Kohle genügt ohne Gebläse");
        Assert.True(Puddling.Target(ItemIds.Lignite, Puddling.ChimneyLeast) < Puddling.WorkTemperature && Puddling.Target(ItemIds.Lignite, Puddling.ChimneyMost) > Puddling.WorkTemperature, "Braunkohle braucht einen höheren Schornstein");
        // Neben dem Frischherd, nicht an seiner Stelle: schneller im Ganzen, dafür mit Arbeit
        double heat = Puddling.MeltSeconds + Puddling.StirTime(Puddling.Charge);
        Assert.True(heat / Puddling.Charge < Mechanics.FineryIronSeconds, $"je Barren {heat / Puddling.Charge:0.#} s statt {Mechanics.FineryIronSeconds:0.#} s");
        Assert.True(!Puddling.Fits(Puddling.PigSlot, ItemIds.Bloom) && Puddling.Fits(Puddling.PigSlot, ItemIds.PigIron) && Puddling.Fits(Puddling.FuelSlot, ItemIds.Coal) && !Puddling.Fits(Puddling.BloomSlot, ItemIds.Bloom), "was hineingeht");
    }

    [Test]
    public static void TippingAtTheRightMoment()
    {
        int n = Converting.Capacity;
        Assert.Equal((0, n, 0), Converting.Outcome(n, 0.2), "viel zu früh ist noch nichts geschehen");
        var good = Converting.Outcome(n, 1);
        Assert.True(good.Pig == 0 && good.Steel == 44, $"richtig gekippt: {good}");
        int last = -1;
        for (double x = Converting.Early; x <= 1; x += 0.02)
        {
            var o = Converting.Outcome(n, x);
            Assert.True(o.Steel >= last && o.Steel + o.Pig <= n && o.Steel + o.Pig >= n * 0.8, $"bei {x:0.00}: {o}");
            last = o.Steel;
        }
        for (double x = Converting.Late; x < 2; x += 0.05)
        {
            var o = Converting.Outcome(n, x);
            Assert.True(o.Pig == 0 && o.Steel <= good.Steel && o.Steel >= good.Steel / 2, $"überblasen bei {x:0.00}: {o}");
        }
        for (int k = 1; k <= n; k++) Assert.True(Converting.Outcome(k, 1).Steel is var s && s >= 1 && s <= k, $"{k} Barren");
        Assert.True(Converting.Flame(0.7) > 0.9 && Converting.Flame(1) < 0.4, "die Flamme zeigt den Augenblick");
        Assert.True((Converting.Late - Converting.Ready) * Converting.BlowSeconds(8) > 5, "Zeit genug zum Kippen, auch bei wenig Eisen");
        // viel Stahl in Minuten: mehr als der Frischherd in derselben Zeit
        Assert.True(good.Steel / Converting.BlowSeconds(n) > 3 / Mechanics.FinerySteelSeconds, "schneller als der Frischherd");
    }

    [Test]
    public static void LadlesKeepTheirIron()
    {
        var full = Ladle.Full(16, 1400);
        Assert.True(Ladle.Units(full) == 16 && Ladle.Temperature(full) == 1400 && !Ladle.Frozen(full), "voll und heiß");
        double t = 1400;
        int seconds = 0;
        while (!Ladle.Frozen(full) && seconds < 1000)
        {
            Assert.True(Heat.Cool(ref full, 1), "sie kühlt");
            Assert.True(Ladle.Temperature(full) < t && Ladle.Units(full) == 16, "das Eisen bleibt");
            t = Ladle.Temperature(full);
            seconds++;
        }
        Assert.True(seconds is > 30 and < 90, $"{seconds} s Zeit für den Weg");
        for (int i = 0; i < 3000; i++) Heat.Cool(ref full, 1);
        Assert.True(Ladle.Units(full) == 16 && ItemRegistry.Describe(full).Contains("16"), "auch kalt ist alles noch da");
        Assert.True(!Tongs.Burns(Ladle.Full(4, 1400)), "an den Stangen verbrennt man sich nicht");
    }

    /// <summary>Alle vier Richtungen: Böcke, Birne, Kokillen; gespiegelte Puddelöfen, und zwei in einer Reihe verwechseln ihre Teile nicht.</summary>
    [Test]
    public static void PartsFindEachOther()
    {
        for (int f = 0; f < 4; f++)
        {
            var map = new Dictionary<BlockPos, ushort>();
            ushort World(BlockPos p) => map.GetValueOrDefault(p);
            var foot = new BlockPos(0, 64, 0);
            var (ax, az) = Converting.Axis(f);
            foreach (int s in (int[])[1, -1])
            {
                Assert.True(!Converting.Hangs(World, foot, f), "erst mit beiden Böcken");
                map[foot.Offset(ax * s, 0, az * s)] = (ushort)(SteelIds.Stand + (f + (s > 0 ? 2 : 0) & 3)); // auch andersherum
                map[foot.Offset(ax * s, 1, az * s)] = (ushort)(SteelIds.StandTop + (f + (s > 0 ? 2 : 0) & 3));
            }
            Assert.True(Converting.Hangs(World, foot, f) && Converting.Hangs(World, foot, f + 2 & 3) && !Converting.Hangs(World, foot, f + 1 & 3), $"hängt quer {f}");
            map[foot] = (ushort)(SteelIds.Vessel + f);
            map[foot.Offset(0, 1, 0)] = (ushort)(SteelIds.VesselTop + f);
            foreach (var p in map.Keys.ToList()) Assert.Equal(foot, Converting.VesselOf(World, p), $"jeder Teil kennt die Birne {f}");
            var (dx, dz) = SteelIds.Front(f);
            Assert.True(Converting.Molds(World, foot, f).Count == 0, "keine Kokille");
            for (int i = 1; i <= 10; i++) map[foot.Offset(dx * i, -1, dz * i)] = SteelIds.Mold;
            var molds = Converting.Molds(World, foot, f);
            Assert.True(molds.Count == Converting.MoldReach && molds[0] == foot.Offset(dx, -1, dz), "eine Reihe Kokillen in der Grube, die erste vor der Mündung");

            // Puddelöfen: Feuerung Herd Fuchs | Fuchs Herd Feuerung
            var row = new Dictionary<BlockPos, ushort>();
            ushort[] parts = [SteelIds.Firebox, SteelIds.Hearth, SteelIds.Flue, SteelIds.Flue, SteelIds.Hearth, SteelIds.Firebox];
            for (int i = 0; i < parts.Length; i++) row[new BlockPos(ax * i, 64, az * i)] = (ushort)(parts[i] + f);
            for (int i = 0; i < parts.Length; i++)
            {
                var got = Puddling.Parts(p => row.GetValueOrDefault(p), new BlockPos(ax * i, 64, az * i));
                int h = i < 3 ? 1 : 4, fire = i < 3 ? 0 : 5, flue = i < 3 ? 2 : 3;
                BlockPos At(int k) => new(ax * k, 64, az * k);
                Assert.True(got.Hearth == At(h) && got.Firebox == At(fire) && got.Flue == At(flue), $"Richtung {f}, Teil {i}: {got}");
            }
        }
    }

    [Test]
    public static void NoLossInTheSuperconductor()
    {
        var kind = Cables.Kinds[^1];
        Assert.True(kind.First == SteelIds.Cable && kind.Loss == 0 && Cables.Kinds.SkipLast(1).All(k => k.Loss > 0 && k.MaxWatts < kind.MaxWatts), "ohne Verlust und stärker als das Starkstromkabel");
        foreach (ushort fitting in (ushort[])[BlockIds.CableDuct, BlockIds.PowerSwitch]) Assert.True(Cables.MaxWatts(fitting) >= kind.MaxWatts, $"{ItemRegistry.Get(fitting).Name} trägt ebenso viel");
        Assert.True(Overheads.MaxWatts > kind.MaxWatts, "der Mast trägt mehr als jedes Kabel");
        var r = ItemCatalog.RecipesFor(SteelIds.Cable).Single();
        Assert.True(r.Inputs.Contains(ItemIds.StainlessSheet) && r.Inputs.Contains(Metals.Ingot(Metal.Silver)) && r.Inputs.Contains(EpochIds.Ceramic), "aus späten Stoffen");
        Assert.True(Enumerable.Range(0, 6).All(d => Cables.Of(Cables.Make(kind, d)) == kind && Cables.MountDir(Cables.Make(kind, d)) == d), "an jeder Seite");
    }

    [Test]
    public static void SoundsAreDifferentAndSafe()
    {
        foreach (var s in (Sound[])[Sound.PuddleStir, Sound.PuddleBoil, Sound.ConverterRoar, Sound.SteelPour])
            for (int v = 0; v < Sounds.Info(s).Variants; v++)
            {
                var x = Synth.Render(s, v);
                Assert.True(x.Length > 2000 && x.All(float.IsFinite) && x.Max(MathF.Abs) is > 0.1f and <= 1, $"{s} {v}");
            }
    }
}

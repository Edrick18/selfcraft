using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Vintage-Treue 6, „Feuer sichtbar“: Töpferware, Topf und Tiegel als Modelle, Brenngrube in Schichten, wachsender Holzstapel.</summary>
public static class DisplayTests
{
    [Test]
    public static void ModelsShowWhatLies()
    {
        // Holzstapel: je vier Feuerholz eine Stufe, acht Stufen sind der volle Block; zu sehen ist ein Scheit für zwei
        Assert.Equal(BlockIds.FirewoodPile1, Piles.Block(1), "ein Scheit: eine Stufe");
        Assert.Equal(BlockIds.FirewoodPile1, Piles.Block(4), "vier Scheite: eine Stufe");
        Assert.Equal((ushort)(BlockIds.FirewoodPile1 + 1), Piles.Block(5), "fünf Scheite: zwei Stufen");
        Assert.Equal(BlockIds.FirewoodPile, Piles.Block(29), "29 Scheite: voll");
        Assert.Equal(BlockIds.FirewoodPile, Piles.Block(FireRules.PileMax), "32 Scheite: voll");
        for (int stage = 1; stage <= Piles.Stages; stage++)
        {
            ushort id = Piles.Block(stage * Piles.PerStage);
            var def = BlockRegistry.Get(id);
            Assert.True(Piles.Is(id) && Piles.Stage(id) == stage, $"Stufe {stage}: erkannt");
            Assert.True(def.Render == RenderKind.Model && def.Solid && ContainerRules.KindOf(id) == ContainerKind.FirewoodPile, $"Stufe {stage}: Modell, fest, Stapel");
            Assert.True(ItemCatalog.Listed.All(d => d.Id != id), $"Stufe {stage}: kein Gegenstand");
            var b = Models.Bounds(Models.Block(id)!);
            Assert.True(Near(b.Y1, Piles.Height(stage) / 16f) && b.X0 >= 0 && b.X1 <= 1 && b.Z0 >= 0 && b.Z1 <= 1, $"Stufe {stage}: {Piles.Height(stage)} Pixel hoch ({b})");
            Assert.Equal(stage * 2, Models.Block(id)!.Count, $"Stufe {stage}: vier Scheite je Lage, eine Lage sind zwei Stufen");
        }
        Assert.True(!Piles.Is(BlockIds.CharcoalPitLit) && !Piles.Is(BlockIds.Log), "Meiler und Stamm sind keine Stapel");
        Assert.True(GameServer.IgniteSeconds(Piles.Block(3)) == 0 && GameServer.IgniteSeconds(BlockIds.FirewoodPile) == 0, "ein Stapel lässt sich nicht selbst anzünden, das macht die Feuerstelle darauf");

        // Brenngrube: jede Schicht kommt dazu, brennend mit Flammen; alles im Block
        int grass = Models.Block(BlockIds.KilnGrass)!.Count, sticks = Models.Block(BlockIds.KilnSticks)!.Count;
        int wood = Models.Block(BlockIds.PitKiln)!.Count, lit = Models.Block(BlockIds.PitKilnLit)!.Count;
        Assert.True(grass > 0 && sticks > grass && wood > sticks && lit == wood, $"Schichten wachsen ({grass}, {sticks}, {wood}, {lit})");
        Assert.True(Flames.Of(BlockIds.PitKilnLit).Any(f => f.Look == FireLook.Flame), "brennende Grube hat Flammen (bewegt, vom Spiel gezeichnet)");
        Assert.True(Models.Block(BlockIds.PitKiln)!.All(p => p.Tile != BlockRegistry.TileCharred), "ungebrannt nicht verkohlt");
        foreach (var id in new[] { BlockIds.KilnGrass, BlockIds.KilnSticks, BlockIds.PitKiln, BlockIds.PitKilnLit })
        {
            Assert.Equal(RenderKind.Model, BlockRegistry.Get(id).Render, $"{BlockRegistry.Get(id).Name}: Modell");
            Assert.True(Inside(Models.Bounds(Models.Block(id)!)), $"{BlockRegistry.Get(id).Name}: im Block");
        }
        Assert.True(BlockRegistry.Get(BlockIds.GroundStorage).Render == RenderKind.Model && Models.Block(BlockIds.GroundStorage)!.Count == 0,
            "Abgestelltes hat kein eigenes Modell");

        // Am Boden: je Viertel ein Stück, das erste Feld vorn links, das vierte hinten rechts
        var pot = new ItemStack(ItemIds.CookingPot, 1);
        var first = Models.Bounds(Models.Shown(BlockIds.GroundStorage, [pot, default, default, default]));
        Assert.True(first.X1 <= 0.5f && first.Z1 <= 0.5f && Near(first.Y0, 0), $"erstes Feld im ersten Viertel ({first})");
        var last = Models.Bounds(Models.Shown(BlockIds.GroundStorage, [default, default, default, pot]));
        Assert.True(last.X0 >= 0.5f && last.Z0 >= 0.5f, $"viertes Feld im letzten Viertel ({last})");
        var inKiln = Models.Bounds(Models.Shown(BlockIds.PitKiln, [pot, default, default, default]));
        Assert.True(inKiln.Y0 > 0, "in der Grube auf dem Gras");
        // Jedes Stück, das man abstellen kann, bleibt in seinem Platz und im Block
        foreach (var def in ItemRegistry.All.Where(d => FireRules.GroundLayout(d.Id).Spots > 0))
        {
            var (spots, per) = FireRules.GroundLayout(def.Id);
            var stack = new ItemStack(def.Id, per);
            var shown = Models.Shown(BlockIds.GroundStorage, [stack, default, default, default]);
            Assert.True(shown.Count > 0 && Inside(Models.Bounds(shown)), $"{def.Name}: zu sehen und im Block");
            if (spots > 1) Assert.True(Models.Bounds(shown).X1 <= 0.5f, $"{def.Name}: bleibt im Viertel");
        }
        Assert.Equal(12, Models.Shown(BlockIds.PitKiln, [new ItemStack(ItemIds.RawBrick, 12), default, default, default]).Count, "zwölf Ziegel in der Grube");
        Assert.Equal(0, Models.Shown(BlockIds.GroundStorage, [new ItemStack(ItemIds.RawBrick, 5), default, default, default]).Count, "am Boden sind sie ein Haufen (Models.GroundHeaps.cs)");
        // Roh grau, gebrannt rötlich, gefüllt mit Mahlzeit oder Schmelze
        Assert.True(Models.Shown(BlockIds.GroundStorage, [new ItemStack(ItemIds.RawBowl, 1)]).All(p => p.Tile == BlockRegistry.TileClay), "rohe Schüssel grau");
        Assert.True(Models.Shown(BlockIds.GroundStorage, [new ItemStack(ItemIds.Bowl, 1)]).Any(p => p.Tile == BlockRegistry.TileFiredClay), "gebrannte Schüssel");
        Assert.True(Models.Shown(BlockIds.GroundStorage, [new ItemStack(ItemIds.PotMeal0, 1)]).Any(p => p.Tile == VesselForms.Tile(VesselForms.MeatStew)), "Topf mit Mahlzeit");

        // Feuerstelle: Topf oder Tiegel über dem Holz, Schmelze glüht; sonst etwas am Spieß
        var onFire = Models.Bounds(Models.Shown(BlockIds.CampfireLit, [pot]));
        Assert.True(onFire.Y0 > 0.3f && Inside(onFire) && Near(onFire.X1 - onFire.X0, first.X1 - first.X0), $"Topf über dem Feuer, so groß wie am Boden ({onFire})");
        Assert.True(Models.Shown(BlockIds.Campfire, [new ItemStack(ItemIds.CrucibleMolten, 1)]).Any(p => p.Tile == BlockRegistry.TileOvMolten), "Schmelze im Tiegel");
        var spit = Models.Shown(BlockIds.CampfireLit, [new ItemStack(ItemIds.RawMeat, 1)]);
        Assert.True(spit.Count == 1 && spit[0].Cross && spit[0].Tile == ItemRegistry.Get(ItemIds.RawMeat).Tile, "Fleisch am Spieß");
        Assert.Equal(0, Models.Shown(BlockIds.Campfire, [default]).Count, "leere Feuerstelle zeigt nichts");
    }

    [Test]
    public static void ServerShowsAndPilesGrow()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var options = new ServerOptions
            {
                WorldDirectory = dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback,
                ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false,
            };
            using var server = new GameServer(options);
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            int SlotOf(ushort id) => Array.FindIndex(a.Inventory.Snapshot(), s => s.Id == id);
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunks");
            // Eine ebene Granitfläche um den Startpunkt, darüber Luft
            for (int dz = -4; dz <= 4; dz++)
            for (int dx = -4; dx <= 4; dx++)
            {
                if (dx == 0 && dz == 0) continue;
                server.SetBlockForTest(feet.Offset(dx, -1, dz), BlockIds.Granite);
                server.SetBlockForTest(feet.Offset(dx, 0, dz), BlockIds.Air);
                server.SetBlockForTest(feet.Offset(dx, 1, dz), BlockIds.Air);
            }
            Assert.Eventually(() => a.World.GetBlock(feet.Offset(0, -1, 3)) == BlockIds.Granite, Pump, "Fläche liegt");

            // Abgestelltes: was im Behälter steht, sieht der Spieler; ändert es sich, sieht er das auch
            var spot = feet.Offset(2, 0, 0);
            var fire = feet.Offset(-2, 0, 0);
            server.SetBlocks((spot, BlockIds.GroundStorage), (fire, BlockIds.CampfireLit));
            server.PutInContainerForTest(spot, 0, new ItemStack(ItemIds.RawBowl, 1));
            Assert.Eventually(() => a.Displays.TryGetValue(spot, out var d) && d.Length == ContainerRules.GroundSlots && d[0].Id == ItemIds.RawBowl,
                Pump, "rohe Schüssel zu sehen");
            server.PutInContainerForTest(spot, 3, new ItemStack(ItemIds.RawCookingPot, 1));
            Assert.Eventually(() => a.Displays[spot][3].Id == ItemIds.RawCookingPot, Pump, "Topf dazu");
            server.PutInContainerForTest(fire, ContainerRules.InputSlot, new ItemStack(ItemIds.CookingPot, 1));
            Assert.Eventually(() => a.Displays.TryGetValue(fire, out var d) && d.Length == 1 && d[0].Id == ItemIds.CookingPot, Pump, "Topf auf dem Feuer");

            // Wer später kommt, sieht dasselbe
            using (var b = GameClient.Connect("127.0.0.1", server.Port, "Ben", TimeSpan.FromSeconds(10)))
            {
                Assert.Eventually(() => b.Displays.TryGetValue(spot, out var d) && d[3].Id == ItemIds.RawCookingPot && b.Displays.ContainsKey(fire),
                    () => b.Poll(_ => { }), "zweiter Spieler sieht Ware und Topf");
            }

            // Weggenommen oder Block weg: nichts mehr zu sehen
            server.PutInContainerForTest(fire, ContainerRules.InputSlot, ItemStack.Empty);
            Assert.Eventually(() => !a.Displays.ContainsKey(fire), Pump, "Topf weg");
            server.SetBlockForTest(spot, BlockIds.Air);
            Assert.Eventually(() => !a.Displays.ContainsKey(spot), Pump, "Abgestelltes weg");

            // Holzstapel wächst mit jedem vierten Scheit um eine Stufe und schrumpft beim Wegnehmen; je Klick zwei
            a.SendChat("/gib firewood 40");
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.Firewood) == 40, Pump, "Feuerholz");
            a.SelectSlot(SlotOf(ItemIds.Firewood));
            Pump();
            Thread.Sleep(30);
            Pump();
            var pile = feet.Offset(0, 0, 3);
            a.UseBlock(pile.Offset(0, -1, 0), sneak: true);
            Assert.Eventually(() => a.World.GetBlock(pile) == BlockIds.FirewoodPile1, Pump, "eine Stufe");
            for (int i = 1; i < 5; i++) a.UseBlock(pile, sneak: true);
            Assert.Eventually(() => Piles.Stage(a.World.GetBlock(pile)) == 3, Pump, "zehn Scheite: drei Stufen");
            for (int i = 5; i < FireRules.PileMax / 2; i++) a.UseBlock(pile, sneak: true);
            Assert.Eventually(() => a.World.GetBlock(pile) == BlockIds.FirewoodPile, Pump, "32 Scheite: voller Stapel");
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.Firewood) == 8, Pump, "das erste Feld ist leer");
            a.SelectSlot(SlotOf(ItemIds.Firewood));
            Pump();
            Thread.Sleep(30);
            Pump();
            a.UseBlock(pile, sneak: true);
            Assert.Eventually(() => a.World.GetBlock(pile.Offset(0, 1, 0)) == BlockIds.FirewoodPile1, Pump, "voll: der nächste kommt obendrauf");
            a.SelectSlot(Enumerable.Range(0, Inventory.HotbarSize).First(i => a.Inventory[i].IsEmpty));
            Pump();
            Thread.Sleep(30);
            Pump();
            for (int i = 0; i < 3; i++) a.UseBlock(pile);
            Assert.Eventually(() => server.ContainerSlotsForTest(pile)[0].Count == 26 && Piles.Stage(a.World.GetBlock(pile)) == 7, Pump,
                "sechs weggenommen: sieben Stufen");
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
        }
    }

    private static bool Inside((float X0, float Y0, float Z0, float X1, float Y1, float Z1) b) =>
        b.X0 >= -0.001f && b.Y0 >= -0.001f && b.Z0 >= -0.001f && b.X1 <= 1.001f && b.Y1 <= 1.001f && b.Z1 <= 1.001f;

    private static bool Near(float a, float b) => System.Math.Abs(a - b) < 0.002f;
}

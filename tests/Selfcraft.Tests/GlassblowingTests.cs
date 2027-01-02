using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Glasbläserei (Paket Kiln): Wege der Stücke, Hitze, Blasformen, Hafen und Farben, Kühlofen, Scherben.</summary>
public static class GlassblowingTests
{
    private sealed class Works : IDisposable
    {
        /// <summary>Feuer und Abkühlen in echter Geschwindigkeit, sonst wird das Glas an der Pfeife während des Handgriffs kalt.</summary>
        public readonly Rig Rig = new(dir => new ServerOptions
        {
            WorldDirectory = dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = System.Net.IPAddress.Loopback, ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false,
        });
        public readonly BlockPos Furnace, Marver, Lehr, Mold;

        public Works()
        {
            Rig.Server.AirTemperatureForTest = 15;
            Rig.Build([.. from x in Enumerable.Range(-2, 10) from z in Enumerable.Range(-3, 7) select (Rig.At(x, -1, z), BlockIds.Stone),
                .. from x in Enumerable.Range(-1, 8) from y in Enumerable.Range(0, 4) from z in Enumerable.Range(-2, 5) select (Rig.At(x, y, z), BlockIds.Air)]);
            (Furnace, Marver, Lehr, Mold) = (Rig.At(2), Rig.At(1, 0, 2), Rig.At(1, 0, -2), Rig.At(2, 0, 2));
            Rig.Server.BuildKilnForTest(Furnace, KilnPart.GlassFurnace, 1);
            Rig.Server.BuildKilnForTest(Marver, KilnPart.Marver, 2);
            Rig.Server.BuildKilnForTest(Lehr, KilnPart.Lehr, 0);
            Assert.Eventually(() => KilnIds.IsTop(Rig.Block(Furnace.Offset(0, 1, 0))) && KilnIds.IsLehr(Rig.Block(Lehr)), Rig.Pump, "Glashütte steht");
        }

        public ItemStack Hand => Rig.Client.Inventory[0];

        public void Give(ItemStack pipe)
        {
            Rig.Hold(pipe.Id, 1);
            Rig.Server.SetSlotForTest("Anna", 0, pipe);
            Assert.Eventually(() => Hand.Extra == pipe.Extra && Hand.Hue == pipe.Hue, Rig.Pump, "Pfeife in der Hand");
        }

        /// <summary>Ein Handgriff mit gehaltener Taste; die Pfeife ist vorher heiß.</summary>
        public void Do(BlockPos? at, GlassStep expect, bool heat = true)
        {
            if (heat && Hand.Id == KilnIds.LoadedPipe)
            {
                Rig.Server.SetSlotForTest("Anna", 0, Hand with { Data = 1100 });
                Assert.Eventually(() => Hand.Data > 1050, Rig.Pump, "heiß");
            }
            var before = Hand;
            var work = Glassworks.At(before, at is { } p ? Rig.Block(p) : BlockIds.Air);
            Assert.True(work.Possible && work.Step == expect, $"{expect} an {Glassworks.FormOf(before)} nach {Glassworks.Steps(before)}: {work}, Hand {before} ({string.Join(" | ", Rig.Chats)})");
            Rig.Client.SendContent(new GlassHandMsg(false, at));
            for (var until = DateTime.Now.AddSeconds(work.Seconds); DateTime.Now < until; Thread.Sleep(20)) Rig.Pump();
            Rig.Client.SendContent(new GlassHandMsg(true, at));
            Assert.Eventually(() => Hand.Id != before.Id || Hand.Extra != before.Extra || Hand.Data > before.Data + 100, Rig.Pump, $"{expect} getan (Hand {Hand}, {string.Join(" | ", Rig.Chats)})");
        }

        public BlockPos? Place(GlassStep step) => step switch
        {
            GlassStep.Gather or GlassStep.Reheat => Furnace, GlassStep.Marver or GlassStep.Shear or GlassStep.Handle => Marver, GlassStep.Done => Lehr, GlassStep.Mold => Mold, _ => null,
        };

        public void Heat(int color = 0, int units = 20)
        {
            Rig.Server.SetKilnForTest(Furnace, 1300, units, color);
            Rig.Server.SetKilnForTest(Lehr, Glassworks.LehrTarget);
        }

        public void Dispose() => Rig.Dispose();
    }

    // ---------------- Regeln ----------------

    [Test]
    public static void EveryPieceHasItsWayAndThePipeTellsHowFarItIs()
    {
        foreach (var form in Glassworks.Forms)
        {
            var way = Glassworks.Way(form);
            Assert.True(way[0] == GlassStep.Gather && way.Contains(GlassStep.Blow) && way.Contains(GlassStep.Reheat) && !way.Contains(GlassStep.Mold), $"{form}: aufnehmen, blasen, anwärmen");
            var pipe = Glassworks.Empty(form);
            for (int i = 0; i < way.Count; i++)
            {
                ushort block = way[i] switch { GlassStep.Gather or GlassStep.Reheat => KilnIds.Item(KilnPart.GlassFurnace), GlassStep.Marver or GlassStep.Shear or GlassStep.Handle => KilnIds.Item(KilnPart.Marver), _ => BlockIds.Air };
                Assert.True(Glassworks.Steps(pipe) == i && (i == 0 || Glassworks.Next(pipe) == way[i]), $"{form}: Schritt {i}");
                var work = Glassworks.At(pipe, block);
                Assert.True(work.Possible && work.Step == way[i] && work.Seconds > 1, $"{form}: {way[i]} ({work})");
                pipe = Glassworks.After(pipe, work, block, 1300, 6) with { Data = 1000 };
                Assert.True(Glassworks.FormOf(pipe) == form && pipe.Hue == 6, $"{form}: bleibt es und behält die Farbe");
                if (way[i] != GlassStep.Gather) Assert.True(!Glassworks.At(pipe with { Data = 600 }, Glassworks.Next(pipe) is GlassStep.Blow or GlassStep.Swing ? BlockIds.Air : KilnIds.Item(KilnPart.Marver)).Possible || Glassworks.Next(pipe) is GlassStep.Done, $"{form}: kaltes Glas lässt sich nicht formen");
            }
            Assert.True(Glassworks.Finished(pipe) && Glassworks.GathersOn(pipe) == Glassworks.Gathers(form) && Glassworks.At(pipe, KilnIds.Item(KilnPart.Lehr)).Possible, $"{form}: fertig für den Kühlofen");
            for (int c = 0; c < (form == BlownForm.Jar ? 1 : KilnIds.Colors); c++)
            {
                var piece = KilnIds.Piece(form, c);
                Assert.True(KilnIds.FormOf(piece.Id) == form && KilnIds.ColorOf(piece) == c, $"{form} in Farbe {c}");
                Assert.True(Models.GlassPiece(form, c) is { Count: >= 8 }, $"{form}: Modell");
            }
        }
        Assert.True(Models.GlassPiece(BlownForm.Jug, 0) != Models.GlassPiece(BlownForm.Jug, 1), "Farben sehen verschieden aus");
    }

    [Test]
    public static void AMoldGivesItsFormAndSavesSteps()
    {
        foreach (bool iron in new[] { false, true })
            foreach (var form in KilnIds.Molded)
            {
                ushort mold = KilnIds.Mold(form, iron);
                Assert.True(KilnIds.IsMold(mold) && KilnIds.IsIronMold(mold) == iron && KilnIds.MoldForm(mold) == form, $"{form} {iron}");
                byte hue = (byte)(form == BlownForm.Jar ? 0 : 2);
                if (form == BlownForm.Jar) Assert.True(Glassworks.At(Glassworks.Loaded(BlownForm.Vase, 4, 2, 1100), mold) is { Possible: false } no && no.ToString().Contains("klarem"), "Einmachglas nur aus klarem Glas");
                var pipe = Glassworks.Loaded(BlownForm.Vase, 1, hue, 1100);
                Assert.True(!Glassworks.At(pipe, mold).Possible, $"{form}: erst aufblasen");
                pipe = Glassworks.Loaded(BlownForm.Vase, 4, hue, 1100);
                var work = Glassworks.At(pipe, mold);
                Assert.True(work.Possible && work.Step == GlassStep.Mold, $"{form}: {work}");
                var got = Glassworks.After(pipe, work, mold, 0, 0);
                Assert.True(Glassworks.FormOf(got) == form && Glassworks.Molded(got) && Glassworks.Next(got) == GlassStep.Shear && got.Hue == hue, $"{form}: nur noch schneiden ({got})");
                // der Weg durch die Form ist kürzer als der freie
                double free = Glassworks.Way(form).Sum(Glassworks.Seconds);
                var way = Glassworks.Way(form);
                double molded = way.Take(way.ToList().IndexOf(GlassStep.Blow) + 1).Sum(Glassworks.Seconds) + work.Seconds + way.Skip(way.ToList().IndexOf(GlassStep.Shear)).Sum(Glassworks.Seconds);
                Assert.True(molded <= free + 0.5, $"{form}: {molded} statt {free} s");
            }
        Assert.True(!Glassworks.At(Glassworks.Loaded(BlownForm.Tumbler, 3, 0, 1100), KilnIds.Mold(BlownForm.Jug, true)).Possible, "zu wenig Glas für den Krug");
    }

    [Test]
    public static void OldWaysStayAndOxidesColor()
    {
        foreach (var d in Dyes.All) Assert.Equal((int)d + 1, Glassworks.Tints(ItemIds.DyeOf(d)), $"Farbe {d}");
        foreach (var (item, color) in Glassworks.Oxides) Assert.True(Glassworks.Tints(item) == (int)color + 1 && ItemRegistry.Exists(item) && !Glassworks.Melts(item), $"{item}");
        Assert.True(Glassworks.Fuels(ItemIds.Charcoal) && !Glassworks.Fuels(BlockIds.Planks) && !Glassworks.Fuels(ItemIds.Stick), "nur was heiß genug brennt");
        Assert.True(ItemCatalog.Processes().Count(p => p.Output == ItemIds.Glass) > 0 && Recipes.All.Any(r => r.Output.Id == ItemIds.GlassBatch), "Glas und Gemenge entstehen wie bisher");
        // was es schon gab, hat seine alten Rezepte neben den neuen
        foreach (var r in Recipes.All.Where(r => r.Id is >= KilnIds.FirstRecipe + 40 and < KilnIds.FirstRecipe + 50))
            Assert.True(Recipes.All.Any(o => o.Output.Id == r.Output.Id && (o.Id < KilnIds.FirstRecipe || o.Id >= KilnIds.FirstRecipe + KilnIds.Recipes)), ItemRegistry.Get(r.Output.Id).Name);
    }

    [Test]
    public static void EveryThingHasAWayALookAndASource()
    {
        var pack = ContentPacks.All.Single(p => p.Id == ContentId.Kiln);
        foreach (var d in pack.Items())
        {
            Assert.True(Recipes.All.Any(r => r.Output.Id == d.Id) || ItemCatalog.Processes().Any(p => p.Output == d.Id) || d.Id is KilnIds.LoadedPipe or KilnIds.Cullet, d.Name + ": Weg dorthin");
            Assert.True(pack.ItemForm(d.Id) is { Count: > 3 }, d.Name + ": Form");
        }
        foreach (var k in KilnIds.Kinds)
            for (int n = 0; n < k.High * 4; n++)
            {
                ushort id = (ushort)(k.First + n);
                Assert.True(Models.KilnBlock(id) is { Count: > 10 } && Facings.Of(id) == (n & 3), $"{k.Name} {n}: Modell");
                Assert.True(Flames.Of(id).Count > 0 == KilnIds.IsLit(id), $"{k.Name} {n}: Flammen nur, wenn es brennt");
            }
        // jede Pfeife in jedem Schritt zeigt ihr Glas
        foreach (var form in Glassworks.Forms)
            for (int step = 0, last = -1; step <= Glassworks.Way(form).Count; step++)
            {
                var boxes = Models.BlowPipe(step == 0 ? Glassworks.Empty(form) : Glassworks.Loaded(form, step, 0, 1000));
                Assert.True(boxes.Count > 4 && (step != 1 || boxes.Count > last), $"{form} {step}");
                last = boxes.Count;
            }
    }

    // ---------------- Auf dem Server ----------------

    [Test]
    public static void ABottleIsBlownFreeCooledSlowlyAndTaken()
    {
        using var w = new Works();
        w.Heat(color: 3, units: 2);
        w.Give(Glassworks.Empty(BlownForm.Bottle));
        w.Rig.Server.SetSlotForTest("Anna", 1, new ItemStack(ToolItems.ShearsOf(ToolItems.ToolMetals[0]), 1));
        foreach (var step in Glassworks.Way(BlownForm.Bottle)) w.Do(w.Place(step), step);
        Assert.True(Glassworks.Finished(w.Hand) && w.Hand.Hue == 3, $"fertig in der Farbe des Hafens: {w.Hand}");
        Assert.Equal(1, w.Rig.Server.KilnForTest(w.Furnace)!.Value.Units, "ein Posten verbraucht");
        w.Do(w.Lehr, GlassStep.Done);
        Assert.True(w.Hand.Id == KilnIds.Pipe && Glassworks.FormOf(w.Hand) == BlownForm.Bottle, "die Pfeife ist wieder frei und merkt sich das Stück");
        var lies = w.Rig.Server.KilnForTest(w.Lehr)!.Value.Slots[Glassworks.FirstPiece];
        Assert.True(lies.Id == KilnIds.Bottle && lies.Hue == 3 && lies.Data > 80, $"im Kühlofen: {lies}");
        w.Rig.Server.RunKilnForTest(w.Lehr, Glassworks.AnnealSeconds + 1);
        w.Rig.Hold(0, 0);
        w.Rig.Client.UseBlock(w.Lehr);
        Assert.Eventually(() => w.Rig.Client.Inventory.CountOf(KilnIds.Bottle) == 1, w.Rig.Pump, "langsam gekühlt bleibt es ganz");
        Assert.True(w.Rig.Client.Inventory[0] is { Hue: 3, Data: 0 }, "farbige Flasche ohne Rest vom Kühlen");
    }

    [Test]
    public static void TheJarComesFromTheMoldAndThePipeMenuChoosesTheForm()
    {
        using var w = new Works();
        w.Heat();
        ushort mold = KilnIds.Mold(BlownForm.Jar, false);
        w.Rig.Build((w.Mold, mold));
        w.Rig.Server.WoodMoldBreaksForTest = true;
        w.Give(Glassworks.Empty(BlownForm.Bottle));
        w.Rig.Client.SendContent(new PipeFormMsg((byte)BlownForm.Jar));
        Assert.Eventually(() => Glassworks.FormOf(w.Hand) == BlownForm.Jar, w.Rig.Pump, "Einmachglas gewählt");
        w.Heat(color: 3);
        w.Rig.Client.SendContent(new GlassHandMsg(false, w.Furnace));
        Assert.Eventually(() => w.Rig.Chats.Any(c => c.Contains("klarem Glas")), w.Rig.Pump, "farbiges Glas nicht");
        w.Heat();
        w.Do(w.Furnace, GlassStep.Gather);
        w.Do(w.Furnace, GlassStep.Gather);
        w.Do(w.Marver, GlassStep.Marver);
        w.Do(null, GlassStep.Blow);
        w.Do(w.Mold, GlassStep.Mold);
        Assert.Eventually(() => w.Rig.Block(w.Mold) == BlockIds.Air && w.Rig.Chats.Any(c => c.Contains("ausgebrannt")), w.Rig.Pump, "die Holzform brennt durch");
        // die Schere liegt auf der Platte
        var shears = new ItemStack(ToolItems.ShearsOf(ToolItems.ToolMetals[0]), 1);
        w.Rig.Client.SendContent(new GlassHandMsg(false, w.Marver));
        Assert.Eventually(() => w.Rig.Chats.Any(c => c.Contains("Schere")), w.Rig.Pump, "ohne Schere geht es nicht");
        w.Rig.Server.SetKilnForTest(w.Marver, 20, lit: false, slots: shears);
        w.Do(w.Marver, GlassStep.Shear);
        Assert.True(Glassworks.Finished(w.Hand) && Glassworks.FormOf(w.Hand) == BlownForm.Jar, $"{w.Hand}");
        Assert.True(w.Rig.Server.KilnForTest(w.Marver)!.Value.Slots[0].Id == shears.Id, "die Schere liegt noch da");
    }

    [Test]
    public static void ColdGlassStiffensAndCracks()
    {
        using var w = new Works();
        w.Heat();
        w.Give(Glassworks.Loaded(BlownForm.Tumbler, 2, 5, 650));
        w.Rig.Client.SendContent(new GlassHandMsg(false, null));
        Assert.Eventually(() => w.Rig.Chats.Any(c => c.Contains("zu steif")), w.Rig.Pump, "zu steif");
        w.Do(w.Furnace, GlassStep.Reheat, heat: false); // anwärmen bringt nur die Hitze zurück
    }

    [Test]
    public static void GlassOnThePipeCracksWhenItGetsCold()
    {
        using var w = new Works();
        w.Give(Glassworks.Loaded(BlownForm.Jug, 5, 5, 470));
        Assert.Eventually(() => w.Hand.Id == KilnIds.Pipe, w.Rig.Pump, "gesprungen, die Pfeife bleibt");
        Assert.Equal(2, w.Rig.Settled(KilnIds.Cullet), "zwei Posten sind zwei Scherben");
    }

    [Test]
    public static void TooEarlyOrWithoutFireItCracksInTheLehr()
    {
        using var w = new Works();
        var jar = KilnIds.Piece(BlownForm.Jar, 2) with { Data = 60 };
        w.Rig.Server.SetKilnForTest(w.Lehr, 500, 0, 0, true, new ItemStack(ItemIds.Charcoal, 4), jar, jar);
        w.Rig.Hold(0, 0);
        w.Rig.Client.UseBlock(w.Lehr);
        Assert.Eventually(() => w.Rig.Chats.Any(c => c.Contains("kühlt noch")), w.Rig.Pump, "Warnung");
        w.Rig.Client.UseBlock(w.Lehr, sneak: true);
        Assert.Eventually(() => w.Rig.Total(KilnIds.Cullet) == Glassworks.Gathers(BlownForm.Jar), w.Rig.Pump, "zu früh entnommen springt es");
        // Feuer aus: Der Ofen kühlt zu schnell
        w.Rig.Server.SetKilnForTest(w.Lehr, 300, 0, 0, false, ItemStack.Empty, ItemStack.Empty, jar);
        w.Rig.Server.RunKilnForTest(w.Lehr, 40);
        Assert.Equal(KilnIds.Cullet, w.Rig.Server.KilnForTest(w.Lehr)!.Value.Slots[2].Id, "ohne Feuer springt es im Ofen");
        // was durch ist, bleibt ganz, auch wenn der Ofen kalt wird oder abgebaut wird
        w.Rig.Server.SetKilnForTest(w.Lehr, 300, 0, 0, false, ItemStack.Empty, jar with { Data = 0 }, jar);
        w.Rig.Client.RequestBreak(w.Lehr);
        Assert.Eventually(() => w.Rig.Block(w.Lehr) == BlockIds.Air, w.Rig.Pump, "abgebaut");
        Assert.Equal(1, w.Rig.Settled(KilnIds.Jar), "das fertige ganz");
        Assert.Equal(2 * Glassworks.Gathers(BlownForm.Jar), w.Rig.Total(KilnIds.Cullet), "das unfertige in Scherben");
    }

    [Test]
    public static void ThePotMeltsBatchPanesAndCulletAndTakesOneColor()
    {
        using var w = new Works();
        var rig = w.Rig;
        rig.Hold(ItemIds.Stick, 3);
        rig.Client.UseBlock(w.Furnace);
        Assert.Eventually(() => rig.Chats.Any(c => c.Contains("nicht heiß genug")), rig.Pump, "Stöcke reichen nicht");
        rig.Hold(ItemIds.Charcoal, 5);
        rig.Client.UseBlock(w.Furnace.Offset(0, 1, 0)); // auch oben bedient man den Ofen
        Assert.Eventually(() => rig.Server.KilnForTest(w.Furnace)!.Value.Slots[Glassworks.FuelSlot].Count == 5, rig.Pump, "Brennstoff");
        rig.Hold(ItemIds.Glass, 2);
        rig.Client.UseBlock(w.Furnace);
        Assert.Eventually(() => rig.Server.KilnForTest(w.Furnace)!.Value.Slots[Glassworks.BatchSlot] is { Id: ItemIds.Glass, Count: 2 }, rig.Pump, "Glas");
        rig.Hold(ItemIds.DyeOf(Dye.Blue), 2);
        rig.Client.UseBlock(w.Furnace);
        Assert.Eventually(() => rig.Chats.Any(c => c.Contains("geschmolzen")), rig.Pump, "erst schmelzen");
        rig.Hold(BlockIds.Torch, 1);
        rig.Client.Ignite(w.Furnace, false);
        for (var until = DateTime.Now.AddSeconds(4.5); DateTime.Now < until; Thread.Sleep(20)) rig.Pump();
        rig.Client.Ignite(w.Furnace, true);
        Assert.Eventually(() => rig.Server.KilnForTest(w.Furnace)!.Value.Lit && KilnIds.IsLit(rig.Block(w.Furnace)) && KilnIds.IsLit(rig.Block(w.Furnace.Offset(0, 1, 0))), rig.Pump, "brennt in beiden Hälften");
        rig.Server.RunKilnForTest(w.Furnace, 75);
        var now = rig.Server.KilnForTest(w.Furnace)!.Value;
        Assert.True(now.Units == 2 * GlazingItems.BatchesPerPane && now.Slots[Glassworks.BatchSlot].IsEmpty && now.Temperature > GlazingItems.GlassMelts, $"geschmolzen: {now.Units}, {now.Temperature}");
        rig.Hold(ItemIds.DyeOf(Dye.Blue), 2);
        rig.Client.UseBlock(w.Furnace);
        Assert.Eventually(() => rig.Server.KilnForTest(w.Furnace)!.Value.Color == 1 + (int)Dye.Blue && rig.Client.Inventory[0].Count == 1, rig.Pump, "ein Pulver färbt den ganzen Hafen");
        // farbige Scherben nur zu derselben Farbe
        rig.Server.SetKilnForTest(w.Furnace, 1400, 4, 1 + (int)Dye.Blue, true, new ItemStack(ItemIds.Charcoal, 5), new ItemStack(KilnIds.Cullet, 3) { Hue = 1 + (int)Dye.Red });
        rig.Server.RunKilnForTest(w.Furnace, 12);
        Assert.Equal(4, rig.Server.KilnForTest(w.Furnace)!.Value.Units, "rote Scherben schmelzen nicht ins blaue Glas");
        rig.Server.SetKilnForTest(w.Furnace, 1400, 4, 1 + (int)Dye.Blue, true, new ItemStack(ItemIds.Charcoal, 5), new ItemStack(KilnIds.Cullet, 3) { Hue = 1 + (int)Dye.Blue });
        rig.Server.RunKilnForTest(w.Furnace, 12);
        now = rig.Server.KilnForTest(w.Furnace)!.Value;
        Assert.True(now.Units == 7, $"blaue schon: {now}, {string.Join(" ", now.Slots)}");
        rig.Client.RequestBreak(w.Furnace.Offset(0, 1, 0));
        Assert.Eventually(() => rig.Block(w.Furnace) == BlockIds.Air && rig.Block(w.Furnace.Offset(0, 1, 0)) == BlockIds.Air, rig.Pump, "beide Hälften weg");
        Assert.Equal(7, rig.Settled(KilnIds.Cullet), "das Glas im Hafen fällt als Scherben heraus");
        Assert.Equal(1, rig.Total(KilnIds.Item(KilnPart.GlassFurnace)), "ein Ofen");
    }

    [Test]
    public static void VasesHoldFlowers()
    {
        using var w = new Works();
        ushort vase = (ushort)(KilnIds.VaseFirst + 4), belly = KilnIds.Ware(WareForm.BellyVase, 2);
        ushort flower = BlockIds.Flower0;
        foreach (ushort id in new[] { vase, belly })
        {
            w.Rig.Build((w.Mold, id));
            w.Rig.Hold(flower, 2);
            w.Rig.Client.UseBlock(w.Mold);
            Assert.Eventually(() => w.Rig.Client.Inventory[0].Count == 1 && w.Rig.Client.Displays.TryGetValue(w.Mold, out var d) && d.Any(s => s.Id == flower), w.Rig.Pump, $"{BlockRegistry.Get(id).Name}: Blume steht darin");
            w.Rig.Build((w.Mold, BlockIds.Air));
        }
    }
}

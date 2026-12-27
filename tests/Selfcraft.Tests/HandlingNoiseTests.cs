using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Bedienung, Körper und Handgriffe: welcher Stoff wie klingt, wann etwas schweigt, und was der Server zu Garten, Deckel und Handwerk meldet.</summary>
public static class HandlingNoiseTests
{
    [Test]
    public static void ItemsSoundLikeTheirMaterial()
    {
        foreach (var (item, sound) in new (ushort, Sound)[]
        {
            (0, Sound.None), (ItemIds.Stick, Sound.ItemWood), (ItemIds.BucketWater, Sound.ItemWood), (ItemIds.BucketSlakedLime, Sound.ItemWood), (BlockIds.Planks, Sound.ItemWood),
            (BlockIds.Chest, Sound.ItemWood), (ItemIds.FireDrill, Sound.ItemWood), (ItemIds.Flint, Sound.ItemStone), (ItemIds.FlintKnifeBone, Sound.ItemStone),
            (ItemIds.IronOreChunk, Sound.ItemStone), (BlockIds.Stone, Sound.ItemStone), (BlockIds.MudBrick, Sound.ItemStone), (ItemIds.IronPlate, Sound.ItemMetal),
            (ItemIds.OreScanner, Sound.ItemMetal), (Metals.Tool(Metal.Copper, MetalTool.Pickaxe), Sound.ItemMetal), (ItemIds.Bowl, Sound.ItemClay), (ItemIds.WashPan, Sound.ItemClay),
            (BlockIds.Vessel, Sound.ItemClay), (Glazing.Block, Sound.ItemClay), (ItemIds.Egg, Sound.ItemClay), (ItemIds.RawBowl, Sound.ItemSoft), (ItemIds.ClayBall, Sound.ItemSoft),
            (ItemIds.CookedEgg, Sound.ItemSoft), (ItemIds.Hide, Sound.ItemSoft), (ItemIds.Bread, Sound.ItemSoft), (ItemIds.LinenShirt, Sound.ItemSoft), (BlockIds.Dirt, Sound.ItemSoft),
        })
            Assert.Equal(sound, HandlingNoise.Of(item), item == 0 ? "nichts" : ItemRegistry.Get(item).Name);
        foreach (var item in ItemRegistry.All) Assert.True(HandlingNoise.Of(item.Id) is >= Sound.ItemSoft and <= Sound.ItemClay, $"{item.Name} klingt nach etwas");

        var one = new ItemStack(ItemIds.Stick, 1);
        Assert.True(HandlingNoise.Pitch(one, true) > HandlingNoise.Pitch(one, false), "nehmen klingt heller als hinlegen");
        Assert.True(HandlingNoise.Pitch(one.WithCount(64), false) < HandlingNoise.Pitch(one, false), "ein Stapel klingt tiefer");
        Assert.Equal(Sound.WearMetal, HandlingNoise.Worn(Metals.Armor(Metal.Iron, ArmorPiece.Helmet)), "Helm");
        Assert.Equal(Sound.WearCloth, HandlingNoise.Worn(ItemIds.LinenShirt), "Hemd");
    }

    [Test]
    public static void FastClickingDoesNotRattle()
    {
        const double frame = 1 / 60.0;
        var noise = new HandlingNoise();
        int Heard(double seconds, Func<int, bool> clicks, Func<int, Sound> what, List<float>? gains = null)
        {
            int n = 0;
            for (int i = 0; i < seconds / frame; i++)
            {
                if (clicks(i)) noise.Want(what(i));
                if (noise.Step(frame) is not { } x) continue;
                n++;
                gains?.Add(x.Gain);
            }
            return n;
        }

        Assert.Equal(1, Heard(0.5, i => i == 0, _ => Sound.ItemWood), "ein Klick, ein Klang");
        Assert.Equal(2, Heard(1, i => i is 0 or 30, _ => Sound.ItemWood), "zwei ruhige Klicks sind beide zu hören");
        Heard(3, _ => false, _ => Sound.None);

        // jedes Bild ein Klick: derselbe Klang höchstens rund siebenmal je Sekunde, und immer leiser
        var gains = new List<float>();
        int same = Heard(2, _ => true, _ => Sound.ItemStone, gains);
        Assert.True(same <= 2 / HandlingNoise.SameGap + 1, $"derselbe Klang: {same} in 2 s");
        Assert.True(gains[^1] < gains[0] * 0.75f && gains.Min() >= HandlingNoise.Least, $"wird leiser: {gains[0]:0.00} bis {gains[^1]:0.00}");
        Heard(3, _ => false, _ => Sound.None);

        // auch bei wechselnden Stoffen rattert es nicht
        int mixed = Heard(2, _ => true, i => (Sound)((int)Sound.ItemSoft + i % 5));
        Assert.True(mixed <= 2 / HandlingNoise.Gap + 1, $"wechselnde Stoffe: {mixed} in 2 s");
        Heard(3, _ => false, _ => Sound.None);

        // Im selben Augenblick gewinnt das Bestimmtere, gleich in welcher Reihenfolge
        foreach (var order in new[] { new[] { Sound.WoodTap, Sound.ItemMetal, Sound.PageTurn }, [Sound.PageTurn, Sound.ItemMetal, Sound.WoodTap] })
        {
            foreach (var s in order) noise.Want(s);
            Assert.Equal(Sound.PageTurn, noise.Step(1)!.Value.Sound, "das Blatt geht vor");
        }
        noise.Want(Sound.ItemMetal);
        noise.Hush(0.2);
        Assert.True(noise.Step(frame) is null, "still, wenn schon in der Welt etwas klingt");
        noise.Want(Sound.ItemMetal);
        Assert.True(noise.Step(frame) is null, "auch gleich danach");
        noise.Step(0.3);
        noise.Want(Sound.ItemMetal);
        Assert.True(noise.Step(frame) is not null, "dann wieder zu hören");
    }

    [Test]
    public static void TheBodySpeaksOnlyWhenSomethingIsMissing()
    {
        static PlayerStatsMsg Stats(float satiety = 1000, float air = 40, float body = 37, float health = 15) => new(health, 15, satiety, [1, 1, 1, 1, 1], air, 40, 10, body);
        Dictionary<Sound, int> Hear(double seconds, PlayerStatsMsg stats, bool under = false, BodyNoise? body = null)
        {
            body ??= new BodyNoise(new Random(7));
            var heard = new Dictionary<Sound, int>();
            for (double t = 0; t < seconds; t += 0.1)
                if (body.Step(0.1, stats, under) is var (s, _, _)) heard[s] = heard.GetValueOrDefault(s) + 1;
            return heard;
        }

        Assert.Equal(0, Hear(600, Stats()).Count, "satt, warm, Luft genug: still");
        int hungry = Hear(600, Stats(satiety: 180)).GetValueOrDefault(Sound.Stomach), starving = Hear(600, Stats(satiety: 10)).GetValueOrDefault(Sound.Stomach);
        Assert.True(hungry is >= 4 and <= 11 && starving > hungry && starving <= 24, $"Magen in 10 min: {hungry} hungrig, {starving} leer");
        int cold = Hear(600, Stats(body: 34.5f)).GetValueOrDefault(Sound.Shiver), freezing = Hear(600, Stats(body: 32)).GetValueOrDefault(Sound.Shiver);
        Assert.True(cold is >= 15 and <= 36 && freezing > cold, $"Zittern in 10 min: {cold} kalt, {freezing} unterkühlt");
        Assert.Equal(0, Hear(600, Stats(satiety: 0, body: 30, health: 0)).Count, "tot ist still");

        // Auftauchen: nur mit knapper Luft und nur einmal
        var diver = new BodyNoise(new Random(7));
        Assert.Equal(0, Hear(5, Stats(air: 12), under: true, diver).Count, "unter Wasser atmet man nicht");
        Assert.Equal(1, Hear(5, Stats(air: 20), body: diver).GetValueOrDefault(Sound.Gasp), "nach Luft geschnappt");
        Hear(2, Stats(air: 35), under: true, diver);
        Assert.Equal(0, Hear(5, Stats(), body: diver).Count, "nach kurzem Tauchen nicht");
    }

    [Test]
    public static void DeedsPickTheirSound()
    {
        var knife = ItemRegistry.Tool(ItemIds.FlintKnife);
        Assert.Equal(Sound.Reap, Sounds.Broken(Farming.PlantedBy(ItemIds.WheatSeeds)!.RipeStage, null), "Korn");
        Assert.Equal(Sound.Reap, Sounds.Broken(BlockIds.TallGrass, knife), "Gras mit dem Messer");
        Assert.Equal(Sound.BreakLeaves, Sounds.Broken(BlockIds.TallGrass, null), "Gras von Hand");
        Assert.Equal(Sound.Pluck, Sounds.Broken(BlockIds.Flower0, null), "Blume");
        Assert.Equal(Sound.BreakLeaves, Sounds.Broken(BlockIds.Leaves, null), "Laub");
        Assert.Equal(Sound.BreakGlass, Sounds.Broken(Glazing.Block, null), "Glas");
        Assert.Equal(Sound.BreakIce, Sounds.Broken(BlockIds.Ice, null), "Eis");
        Assert.Equal(Sound.BreakStone, Sounds.Broken(BlockIds.Stone, null), "Stein");

        Assert.Equal(Sound.ArrowHit, Sounds.ShotInto(BlockIds.Log), "Pfeil im Stamm");
        Assert.Equal(Sound.ArrowClink, Sounds.ShotInto(BlockIds.Stone), "Pfeil am Fels");
        Assert.Equal(Sound.ArrowThud, Sounds.ShotInto(BlockIds.Dirt), "Pfeil im Boden");
        Assert.Equal((Sound.StepMetal, Sound.StepWood, Sound.StepCloth), (Sounds.Rung(LadderKind.Iron), Sounds.Rung(LadderKind.Stick), Sounds.Rung(LadderKind.Rope)), "Sprossen");

        Assert.True(Sounds.Falls(1) is null && Sounds.Falls(2) is null, "ein Stumpf stürzt nicht");
        var (small, big) = (Sounds.Falls(4)!.Value, Sounds.Falls(60)!.Value);
        Assert.True(big.Gain > small.Gain && big.Pitch < small.Pitch && big.Gain <= 1 && big.Pitch > 0.7f, "großer Baum lauter und tiefer");

        foreach (var kind in Enum.GetValues<ContainerKind>())
            if (Sounds.Lids(kind, BlockIds.Stone) is { } lid)
                Assert.True(lid.Open != Sound.None && lid.Close != Sound.None && lid.Gain is > 0.3f and <= 1 && lid.Pitch is > 0.7f and < 1.4f, $"{kind}");
        Assert.True(Sounds.Lids(ContainerKind.Campfire, BlockIds.Campfire) is null && !Sounds.Opens(ContainerKind.Mill, BlockIds.Stone), "offenes Feuer und Mühle haben keinen Deckel");
        Assert.True(Sounds.Opens(ContainerKind.Cupboard, BlockIds.Stone), "der Schrank meldet seine Türen selbst");

        // Loses hebt man auf, Ton zerspringt wie Ton
        foreach (ushort stone in new[] { BlockIds.LooseStones, BlockIds.LooseFlint, BlockIds.Pebbles }) Assert.Equal((Sound.StoneTake, Sound.StoneTake), (Sounds.Broken(stone, null), Sounds.Placed(stone)), BlockRegistry.Get(stone).Name);
        foreach (ushort stick in new[] { BlockIds.LooseSticks, BlockIds.FallenBranch, BlockIds.Driftwood }) Assert.Equal(Sound.StickTake, Sounds.Broken(stick, null), BlockRegistry.Get(stick).Name);
        Assert.Equal((Sound.BreakClay, Sound.PlaceClay), (Sounds.Broken(BlockIds.Vessel, null), Sounds.Placed(BlockIds.Vessel)), "Vorratsgefäß");
        Assert.Equal((Sound.PlaceStone, Sound.PlaceGlass, Sound.PlaceWood), (Sounds.Placed(BlockIds.Stone), Sounds.Placed(Glazing.Block), Sounds.Placed(BlockIds.Planks)), "Gebautes wie sein Stoff");

        // Kampf: womit, wogegen, wie schwer
        ToolInfo Of(ushort id) => ItemRegistry.Tool(id)!;
        ushort sword = Metals.Tool(Metal.Iron, MetalTool.Sword), hammer = Metals.Tool(Metal.Iron, MetalTool.Hammer);
        Assert.Equal((Sound.HitBlade, Sound.HitBlunt, Sound.Hit, Sound.HitBlade), (Sounds.Struck(Of(sword)), Sounds.Struck(Of(hammer)), Sounds.Struck(null), Sounds.Struck(null, stab: true)), "Schwert, Hammer, Faust, Bajonett");
        Assert.Equal(Sound.ShieldMetal, Sounds.Parried(ItemRegistry.Shield(Shields.Of(Metal.Bronze, ShieldSize.Round))!), "Bronzeschild");
        var (fist, blade) = (Sounds.Swung(ItemStack.Empty), Sounds.Swung(new ItemStack(sword, 1)));
        Assert.True(fist.Sound == Sound.Swing && blade.Sound == Sound.Swing && fist.Gain < blade.Gain && fist.Pitch > blade.Pitch, "die leere Hand rauscht kaum");

        // Fackel: brennt, wird gezogen und weggesteckt
        var (torch, stickInHand) = (new ItemStack(BlockIds.Torch, 1), new ItemStack(ItemIds.Stick, 1));
        Assert.True(Sounds.Burns(BlockIds.Torch) && !Sounds.Burns(ItemIds.Stick) && !Sounds.Burns(0), "nur die brennende Fackel brennt");
        Assert.Equal((Sound.TorchTake, Sound.TorchAway, Sound.None, Sound.ItemWood, Sound.None),
            (Sounds.Grabbed(ItemIds.Stick, torch).Sound, Sounds.Grabbed(BlockIds.Torch, stickInHand).Sound, Sounds.Grabbed(BlockIds.Torch, torch).Sound, Sounds.Grabbed(0, stickInHand).Sound, Sounds.Grabbed(ItemIds.Stick, ItemStack.Empty).Sound), "Griff zur Fackel");
        Assert.Equal(Sound.TorchTake, Sounds.Swung(torch).Sound, "eine geschwungene Fackel faucht");

        // Rüstung: was an den meisten Stellen sitzt; je mehr, desto lauter, aber unter dem Schritt
        ItemStack[] Worn(ArmorForm form, int n) => [.. Enumerable.Repeat(new ItemStack(ItemRegistry.All.First(i => ArmorParts.Info(i.Id)?.Form == form).Id, 1), n)];
        Assert.Equal((Sound.ArmorLeather, Sound.ArmorMail, Sound.ArmorPlate, Sound.None), (Sounds.ArmorStep(Worn(ArmorForm.Leather, 1)).Sound, Sounds.ArmorStep(Worn(ArmorForm.Chain, 1)).Sound,
            Sounds.ArmorStep(Worn(ArmorForm.Plate, 1)).Sound, Sounds.ArmorStep(Worn(ArmorForm.Padding, 3)).Sound), "Leder, Ketten, Platten, Polster");
        Assert.Equal(Sound.ArmorMail, Sounds.ArmorStep([.. Worn(ArmorForm.Chain, 4), .. Worn(ArmorForm.Plate, 2)]).Sound, "die Mehrheit klingt");
        Assert.True(Sounds.ArmorStep(Worn(ArmorForm.Plate, 8)).Gain > Sounds.ArmorStep(Worn(ArmorForm.Plate, 1)).Gain, "volle Rüstung lauter");
        foreach (var armor in new[] { Sound.ArmorLeather, Sound.ArmorMail, Sound.ArmorPlate }) Assert.True(Sounds.Level(armor) < Sounds.Level(Sound.StepStone), $"{armor} unter dem Schritt");
    }

    [Test]
    public static void ServerReportsDeeds()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using var server = new GameServer(MechanicsTests.Options(dir));
            server.Start();
            server.NoSightForTest = true; // greift auch durch Wände: hier geht es um anderes
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            var heard = new List<ClientEvent.SoundPlayed>();
            void Pump() => a.Poll(e => { if (e is ClientEvent.SoundPlayed s) heard.Add(s); });
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");

            void Put(BlockPos pos, ushort id, ushort below = BlockIds.Stone)
            {
                server.SetBlocks((pos.Offset(0, -1, 0), below), (pos, id));
                Assert.Eventually(() => a.World.GetBlock(pos) == id, Pump, $"{BlockRegistry.Get(id).Name} steht");
                heard.Clear();
            }
            void Hold(ItemStack stack)
            {
                server.ClearInventoryForTest("Anna");
                server.SetSlotForTest("Anna", 0, stack);
                a.SelectSlot(0);
                Assert.Eventually(() => a.Inventory[0].Id == stack.Id, Pump, "in der Hand");
                heard.Clear();
            }
            void Hears(Sound sound, string what, bool once = false)
            {
                Assert.Eventually(() => heard.Any(s => s.Sound == sound), Pump, what);
                if (once) Assert.Equal(1, heard.Count(s => s.Sound == sound), what + " genau einmal");
                heard.Clear();
            }
            BlockPos right = feet.Offset(2, 0, 0), left = feet.Offset(-2, 0, 0), front = feet.Offset(0, 0, 2), back = feet.Offset(0, 0, -2);
            server.SetBlocks((right.Offset(0, 1, 0), BlockIds.Air), (left.Offset(0, 1, 0), BlockIds.Air), (front.Offset(0, 1, 0), BlockIds.Air), (back.Offset(0, 1, 0), BlockIds.Air));

            // Deckel auf, Deckel zu
            foreach (var (block, open, close) in new[] { (BlockIds.Chest, Sound.Lid, Sound.LidClose), (BlockIds.Vessel, Sound.PotLid, Sound.PotLid) })
            {
                Put(right, block);
                a.UseBlock(right);
                Hears(open, BlockRegistry.Get(block).Name + " auf");
                Assert.Eventually(() => a.Container is not null, Pump, "Fenster offen");
                heard.Clear();
                a.CloseInventory();
                Hears(close, BlockRegistry.Get(block).Name + " zu", once: true);
            }

            // Garten: hacken, säen, düngen, pflücken, ernten
            Put(left, BlockIds.Dirt);
            Hold(new ItemStack(ItemIds.FlintHoe, 1));
            a.UseBlock(left);
            Hears(Sound.HoeTill, "gehackt");
            Assert.Eventually(() => Soil.IsFarmland(a.World.GetBlock(left)), Pump, "Acker");
            Hold(new ItemStack(ItemIds.WheatSeeds, 2));
            a.UseBlock(left);
            Hears(Sound.Strew, "gesät");
            Hold(new ItemStack(ItemIds.BoneMeal, 2));
            a.UseBlock(left);
            Hears(Sound.Strew, "gedüngt");
            server.ClearInventoryForTest("Anna");
            Put(front, BlockIds.BerryBushRipe, BlockIds.Dirt);
            a.UseBlock(front);
            Hears(Sound.Pluck, "Beeren gepflückt");
            Put(front, Farming.PlantedBy(ItemIds.WheatSeeds)!.RipeStage, BlockIds.Dirt);
            a.RequestBreak(front);
            Hears(Sound.Reap, "Dinkel geerntet");

            // Lose Steine aufheben, Gefäß setzen und zerbrechen, Feuerstein hinlegen
            Put(front, BlockIds.LooseStones);
            a.RequestBreak(front);
            Hears(Sound.StoneTake, "Stein aufgehoben");
            Put(front, BlockIds.Air);
            Hold(new ItemStack(BlockIds.Vessel, 1));
            a.RequestPlace(front);
            Hears(Sound.PlaceClay, "Gefäß gesetzt");
            a.RequestBreak(front);
            Hears(Sound.BreakClay, "Gefäß zerbrochen");
            Put(front, BlockIds.Air);
            Hold(new ItemStack(ItemIds.Flint, 2));
            a.UseBlock(front.Offset(0, -1, 0));
            Hears(Sound.KnapPlace, "Feuerstein hingelegt", once: true);
            server.ClearInventoryForTest("Anna");

            // Eimer am Wasser füllen, Eisentür, Fackel im Halter wird nass
            Put(back, BlockIds.Water);
            Hold(new ItemStack(ItemIds.Bucket, 1));
            a.UseBlock(back);
            Hears(Sound.BucketFill, "Eimer gefüllt");
            Put(back, BlockIds.Air);
            Hold(new ItemStack(BlockIds.IronDoor, 1));
            a.RequestPlace(back);
            Assert.Eventually(() => Doors.IsDoor(a.World.GetBlock(back)), Pump, "Eisentür steht");
            a.UseBlock(back);
            Hears(Sound.IronDoorOpen, "Eisentür auf");
            a.UseBlock(back);
            Hears(Sound.IronDoorClose, "Eisentür zu");
            Put(front, BlockIds.Air);
            ushort lit = TorchHolders.Make(TorchHolders.Kinds[0], HolderState.Lit, 0);
            server.SetBlocks((front.Offset(-1, 0, 0), BlockIds.Stone), (front.Offset(1, 0, 0), BlockIds.Stone), (front.Offset(0, 0, 1), BlockIds.Stone), (front.Offset(0, 0, -1), BlockIds.Stone));
            Put(front, lit);
            server.SetBlocks((front.Offset(0, 1, 0), BlockIds.Water));
            Hears(Sound.HissShort, "Fackel zischt");
            server.SetBlocks((front.Offset(0, 1, 0), BlockIds.Air), (front.Offset(0, 0, -1), BlockIds.Air));

            // Handwerken: Umschalt-Klick auf das Ergebnis macht alles auf einmal und klingt einmal
            server.ClearInventoryForTest("Anna");
            server.SetSlotForTest("Anna", 0, new ItemStack(ItemIds.FlaxFibers, 12));
            Assert.Eventually(() => a.Inventory[0].Id == ItemIds.FlaxFibers, Pump, "Fasern");
            a.ClickSlot(SlotArea.Inventory, 0, 0);
            var twine = Recipes.Get(2)!; // vier Fasern werden Zwirn: für drei Mal auf seine Felder verteilt
            a.SpreadSlots(false, [.. Enumerable.Range(0, twine.Inputs.Length).Select(i => (SlotArea.Grid, twine.SlotOf(i)))]);
            Assert.Eventually(() => a.GridRecipe?.Output.Id == ItemIds.Cordage, Pump, "Fasern im Raster");
            heard.Clear();
            a.ClickSlot(SlotArea.Output, 0, 2);
            Assert.Eventually(() => a.Grid.All(g => g.IsEmpty) && a.Inventory.CountOf(ItemIds.Cordage) == 3, Pump, "alles verarbeitet");
            Hears(Sound.CraftWork, "gewerkelt", once: true);

            // Anziehen, wegwerfen, zerbrechen
            Hold(new ItemStack(ItemIds.LinenShirt, 1));
            a.ClickSlot(SlotArea.Inventory, 0, 2);
            Hears(Sound.WearCloth, "Hemd angezogen", once: true);
            Hold(new ItemStack(ItemIds.Stick, 1));
            a.Drop(wholeStack: true);
            Hears(Sound.ItemWood, "Stock fallen gelassen");
            Put(right, BlockIds.Stone);
            ushort pick = Metals.Tool(Metal.Copper, MetalTool.Pickaxe);
            Hold(new ItemStack(pick, 1, ItemRegistry.Get(pick).Durability - 1));
            a.RequestBreak(right);
            Hears(Sound.ToolBreak, "Spitzhacke zerbricht");

            // Ein Baum fällt
            var trunk = Enumerable.Range(0, 5).Select(i => (right.Offset(0, i, 0), BlockIds.Log)).ToArray();
            server.SetBlocks([(right.Offset(0, -1, 0), BlockIds.Dirt), .. trunk]);
            Assert.Eventually(() => a.World.GetBlock(right.Offset(0, 4, 0)) == BlockIds.Log, Pump, "Baum steht");
            Hold(new ItemStack(Metals.Tool(Metal.Copper, MetalTool.Axe), 1));
            a.RequestBreak(right);
            Hears(Sound.TreeFall, "Baum fällt", once: true);

            // Ein Topf kocht: Die Anzeige trägt dann eine Eins, danach richtet sich das Blubbern
            var fire = front;
            Put(fire, BlockIds.Campfire);
            server.PutInContainerForTest(fire, ContainerRules.InputSlot, new ItemStack(ItemIds.CookingPot, 1));
            bool Bubbles() => a.Displays.TryGetValue(fire, out var shown) && shown is [{ Id: ItemIds.CookingPot, Extra: 1 }];
            Assert.Eventually(() => a.Displays.ContainsKey(fire), Pump, "Topf steht");
            Assert.True(!Bubbles(), "leer blubbert er nicht");
            server.PutInContainerForTest(fire, ContainerRules.FuelSlot, new ItemStack(ItemIds.Firewood, 20));
            server.PutInContainerForTest(fire, Casting.ContentFirst, new ItemStack(ItemIds.Hide, 2));
            server.PutInContainerForTest(fire, Casting.ContentFirst + 1, Barrels.Bucket(BlockIds.Water, 5));
            server.LightForTest(fire);
            Assert.Eventually(() => a.World.GetBlock(fire) == BlockIds.CampfireLit, Pump, "Feuer brennt");
            server.SetFireTemperatureForTest(fire, 300);
            Assert.Eventually(Bubbles, Pump, "er blubbert");

            // Kampf: Hammer und Faust klingen verschieden, der Schild fängt ab, am Ende der Tod
            int sheep = server.SpawnAnimalForTest(EntityKind.Sheep, Livestock.Female, back.Center);
            void Attack(ItemStack with, Sound sound, string what)
            {
                Hold(with);
                Assert.Eventually(() =>
                {
                    if (heard.Any(s => s.Sound == sound)) return true;
                    server.MoveAnimalForTest(sheep, a.StartPosition + new Vec3d(0, 0, -1));
                    a.Attack(sheep);
                    return false;
                }, Pump, what);
            }
            Attack(new ItemStack(BlockIds.Dirt, 1), Sound.Hit, "von Hand");
            Attack(new ItemStack(Metals.Tool(Metal.Copper, MetalTool.Hammer), 1), Sound.HitBlunt, "mit dem Hammer");
            Hold(new ItemStack(Shields.Of(Metal.Bronze, ShieldSize.Round), 1));
            a.SwapHands();
            Assert.Eventually(() => !a.OffHand.IsEmpty, Pump, "Schild in der Nebenhand");
            Assert.Eventually(() =>
            {
                a.SendMove(a.StartPosition, 0, 0, true);
                if (heard.Any(s => s.Sound == Sound.ShieldMetal)) return true;
                server.AttackPlayerForTest("Anna", 0.1f, a.StartPosition + new Vec3d(0, 0, -3));
                return false;
            }, Pump, "der Schild fängt ab");
            heard.Clear();
            server.HurtPlayerForTest("Anna", 1000);
            Hears(Sound.PlayerDeath, "gestorben", once: true);
        }
        finally { Directory.Delete(dir, recursive: true); }
    }
}

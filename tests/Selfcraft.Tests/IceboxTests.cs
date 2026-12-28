using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Kühlen ohne Strom: Eisklumpen und Schnee, ihr Schmelzen, Eistruhe, Eisschrank, Fass und Eimer mit Eis.</summary>
public static class IceboxTests
{
    private static readonly ToolInfo FlintShovel = ItemRegistry.All.Where(i => i.Tool?.Kind == ToolKind.Shovel).Select(i => i.Tool!).OrderBy(t => t.Tier).First();

    private static ItemStack S(ushort id, int count = 1, int data = 0) => new(id, count, data);

    private static bool Near(double a, double b, double by = 1e-6) => System.Math.Abs(a - b) <= by;

    // ---------------- Beute ----------------

    [Test]
    public static void IceGivesLumpsAndSnowNeedsAShovel()
    {
        var rng = new Random(5);
        List<ItemStack> Loot(ushort block, ToolInfo? tool) => BlockDrops.Roll(block, tool, rng);
        foreach (ushort ice in new[] { BlockIds.Ice, BlockIds.SnowyIce })
        {
            foreach (var tool in new[] { null, FlintShovel })
                Assert.True(Loot(ice, tool) is [{ Id: ItemIds.IceLump, Count: IceItems.LumpsPerBlock }], $"{BlockRegistry.Get(ice).Name}: Klumpen, auch von Hand");
            Assert.True(!BlockRegistry.Get(ice).NeedsTool && BlockDrops.BreakSeconds(BlockRegistry.Get(ice), null) < 12, "in der Steinzeit zu bekommen");
        }
        var floes = Enumerable.Range(0, 200).Select(_ => Loot(BlockIds.IceFloe, null).Single()).ToList();
        Assert.True(floes.All(f => f.Id == ItemIds.IceLump) && floes.Min(f => f.Count) == IceItems.LumpsPerFloe && floes.Max(f => f.Count) == IceItems.LumpsPerFloeMost, "Schollen geben weniger");
        foreach (var (block, count) in new[] { (BlockIds.SnowLayer, IceItems.SnowPerLayer), (BlockIds.Firn, IceItems.SnowPerFirn) })
        {
            Assert.Equal(0, Loot(block, null).Count, "von Hand nichts");
            Assert.Equal(0, Loot(block, ItemRegistry.All.First(i => i.Tool?.Kind == ToolKind.Pickaxe).Tool).Count, "mit der Spitzhacke auch nicht");
            foreach (var shovel in ItemRegistry.All.Where(i => i.Tool?.Kind == ToolKind.Shovel))
                Assert.True(Loot(block, shovel.Tool) is [{ Id: ItemIds.Snow } s] && s.Count == count, $"{BlockRegistry.Get(block).Name} mit {shovel.Name}");
        }
        Assert.True(!ItemRegistry.All.Any(i => i.Id is BlockIds.Ice or BlockIds.SnowyIce && Recipes.All.Any(r => r.Output.Id == i.Id)), "kein Eisblock zum Bauen");
    }

    [Test]
    public static void TheLookAtFieldNamesTheTool()
    {
        foreach (ushort snow in new[] { BlockIds.SnowLayer, BlockIds.Firn })
        {
            var need = BlockInfo.NeedOf(BlockRegistry.Get(snow), null);
            Assert.True(need.Text.Contains("Schnee nur mit Schaufel (Stufe 1)") && need.Tool != 0, need.Text);
        }
        foreach (ushort ice in new[] { BlockIds.Ice, BlockIds.SnowyIce, BlockIds.IceFloe })
            Assert.True(BlockInfo.NeedOf(BlockRegistry.Get(ice), null).Text is var text && text.Contains("Von Hand") && text.Contains("Stufe"), $"Eis: {text}");
        Assert.Equal(ItemIds.Snow, ItemRegistry.Find("Schnee")?.Id ?? 0, "„Schnee“ ist der Gegenstand");
    }

    // ---------------- Schmelzen ----------------

    [Test]
    public static void ItMeltsOneByOneWithTheWarmth()
    {
        foreach (var (id, hours) in new[] { (ItemIds.IceLump, 2.0), (ItemIds.Snow, 1.0) })
        {
            Assert.Equal(S(id, 20), Melting.After(S(id, 20), -0.5, 1e6), "bei Frost nie");
            Assert.Equal(S(id, 20), Melting.After(S(id, 20), 0, 1e6), "bei null Grad auch nicht");
            Assert.True(Near(Melting.Left(Melting.After(S(id, 20), 20, hours * 60 * 5)), 15, 1e-5), "je Stapel immer nur ein Stück auf einmal");
            Assert.True(Near(Melting.Left(Melting.After(S(id, 20), Farming.CellarTemperature, hours * 60 * 20)), 15, 1e-5), "im Keller hält es viermal so lange");
            Assert.True(Near(Melting.Left(Melting.After(S(id, 20), 30, hours * 60 * 2)), 17, 1e-5), "in der Hitze schneller");
            Assert.True(Melting.After(S(id, 3), 20, hours * 60 * 3.01).IsEmpty, "am Ende ist alles weg");
            var s = S(id, 20);
            for (int i = 0; i < 6000; i++) s = Melting.After(s, 20, hours * 60 * 5 / 6000);
            Assert.True(Near(Melting.Left(s), 15, 0.002), $"in kleinen Schritten dasselbe ({Melting.Left(s)})");
        }
        var half = Melting.After(S(ItemIds.IceLump, 1), 20, 60);
        Assert.Equal("Eisklumpen (zu 50 % geschmolzen)", ItemRegistry.Describe(half), "Name mit Zustand");
        Assert.True(ItemRegistry.Describe(Melting.After(S(ItemIds.IceLump, 8), 20, 60)).Contains("ein Stück zu 50 % geschmolzen"), "im Stapel");
        Assert.Equal(IceItems.Stack, ItemRegistry.MaxStack(ItemIds.IceLump), "Stapel");
        Assert.Equal(32, ItemRegistry.MaxStack(ItemIds.Snow), "Stapel");
    }

    [Test]
    public static void SplittingAndMergingNeitherMakesIceNorFreezesIt()
    {
        var rng = new Random(11);
        var inv = new Inventory(40);
        for (int i = 0; i < 10; i++) inv.SetSlot(i, Melting.After(S(ItemIds.IceLump, 1 + rng.Next(32)), 20, rng.Next(1, 119)));
        double Total() => Enumerable.Range(0, inv.Size).Sum(i => Melting.Left(inv[i]));
        double before = Total();
        var cursor = ItemStack.Empty;
        for (int i = 0; i < 4000; i++) // wahllos nehmen, teilen, ablegen
        {
            int slot = rng.Next(inv.Size);
            var s = inv[slot];
            Inventory.Click(ref s, ref cursor, rng.Next(2) == 1);
            inv.SetSlot(slot, s);
        }
        Assert.True(Near(before, Total() + Melting.Left(cursor), 0.001), $"vorher {before:0.0000}, nachher {Total() + Melting.Left(cursor):0.0000}");

        // Zwei halb geschmolzene Klumpen werden kein ganzer und zwei Stapel kein frischer
        var one = Melting.After(S(ItemIds.IceLump), 20, 60);
        Assert.True(Farming.Blends(ItemIds.IceLump) && Near(Farming.MergedData(one, one), Melting.Whole / 2, 1), "gemittelt nach Stückzahl");
        Assert.True(Near(Melting.Left(new ItemStack(ItemIds.IceLump, 32, Farming.MergedData(one, S(ItemIds.IceLump, 31)))), 31.5, 1e-4), "halb und ganz");
    }

    [Test]
    public static void AStoreOfIceLastsAsLongAsItSays()
    {
        static double Each(ushort id) => id == ItemIds.Snow ? 2 : 6;
        var slots = new[] { S(ItemIds.IceLump, 5), S(ItemIds.Snow, 4), ItemStack.Empty, Melting.After(S(ItemIds.IceLump, 3), 0.5) };
        double left = Melting.HoursLeft(slots, 0, 4, Each);
        Assert.True(Near(left, 5 * 6 + 4 * 2 + 2.5 * 6, 1e-4), $"{left} Stunden");
        double passed = 0;
        while (slots.Any(s => !s.IsEmpty) && passed < 100) passed += 0.25 - Melting.Drain(slots, 0, 4, 0.25, Each);
        Assert.True(Near(passed, left, 0.01), $"wirklich {passed}");
        slots[1] = S(ItemIds.Snow, 1);
        Assert.True(Near(Melting.Drain(slots, 0, 4, 10, Each), 8, 1e-6), "acht Stunden davon war kein Eis mehr da");
        Assert.Equal(double.PositiveInfinity, Melting.HoursAt(6, -3), "bei Frost reicht es ewig");
    }

    // ---------------- Fass und Eimer mit Eis: Regeln und Bild ----------------

    private static readonly IceVessels.Vessel[] Vessels = [IceVessels.Barrel, IceVessels.Bucket];

    private static BlockContainer Empty(IceVessels.Vessel v) => new(new BlockPos(0, 60, 0), v.Kind);

    [Test]
    public static void AVesselTakesOnlyAsMuchIceAsWaterFitsIn()
    {
        foreach (var v in Vessels)
        {
            string name = ContainerRules.Title(v.Kind);
            var c = Empty(v);
            var slots = c.Slots;
            Assert.True(ContainerRules.SlotCount(v.Kind) == slots.Length && ContainerRules.KindOf(v == IceVessels.Barrel ? BlockIds.Barrel : BlockIds.StandingBucket) == v.Kind, name);
            Assert.True(c.CanInsert(S(ItemIds.IceLump)) && c.CanInsert(S(ItemIds.Snow)) && !c.CanInsert(S(BlockIds.Stone)), $"{name}: nur Eis und Schnee");
            Assert.Equal(20, c.Insert(S(ItemIds.IceLump, v.Size + 20)).Count, $"{name}: ein Stück je Liter");
            Assert.True(!c.CanInsert(S(ItemIds.Snow)) && !c.CanInsert(S(ItemIds.IceLump)), $"{name}: voll");

            // Eis wird zu gleich viel Wasser, auch in kleinen Schritten
            int half = v.Size / 2;
            for (int i = 0; i < half * 10; i++) IceVessels.Melt(slots, v, 0, 0.2, 2);
            Assert.True(System.Math.Abs(IceVessels.LitersIn(slots, v) - half) <= 1 && IceVessels.LitersIn(slots, v) + IceVessels.Pieces(slots, v) == v.Size, $"{name}: halb geschmolzen, {IceVessels.LitersIn(slots, v)} l");
            Assert.True(!c.CanInsert(S(ItemIds.IceLump)), $"{name}: das Wasser ist noch darin, nichts geht hinein");
            Assert.True(Near(IceVessels.HoursLeft(slots, v, 2), 2 * (v.Size - half), 0.01), $"{name}: der Rest reicht noch {IceVessels.HoursLeft(slots, v, 2)} Stunden");
            IceVessels.Melt(slots, v, 0, 1e6, 2);
            Assert.True(slots[v.Liquid] == S(ItemIds.WaterLiquid, v.Size) && !IceVessels.HasIce(slots, v), $"{name}: voll Wasser");
            Assert.True(!c.CanInsert(S(ItemIds.IceLump)) && c.Insert(S(ItemIds.Snow, 3)).Count == 3 && IceVessels.Put(slots, v, S(ItemIds.IceLump, 5), 5) == 0, $"{name}: voll Wasser nimmt es nichts");

            // geleert nimmt es wieder etwas, halb leer nur den Rest
            slots[v.Liquid] = S(ItemIds.WaterLiquid, v.Size - 4);
            Assert.True(c.Insert(S(ItemIds.IceLump, 9)).Count == 5 && IceVessels.Free(slots, v) == 0, $"{name}: nur, was Platz hat");
            slots[v.Liquid] = ItemStack.Empty;
            Assert.True(IceVessels.Put(slots, v, S(ItemIds.Snow, 30), 1) == 1 && IceVessels.RoomFor(slots, v) == v.Size - 5, $"{name}: ein Stück auf einmal");
        }
        Assert.True(!Rooms.IsWall(BlockIds.StandingBucket) && !Rooms.IsWall(BlockIds.Barrel) && !ContainerRules.IsStorage(ContainerKind.Bucket) && !BlockRegistry.IsStorageNode(BlockIds.StandingBucket), "keine Wand, kein Lager");
        Assert.True(Recipes.All.All(r => r.Id != 2800) && Enum.GetValues<ContainerKind>().All(k => (int)k != 172), "die Nummern des Eisbottichs bleiben frei");
        Recipes.CheckDistinct();
    }

    [Test]
    public static void SnowLeavesAThirdAndMeltsThreeTimesAsFast()
    {
        foreach (var v in Vessels)
        {
            var slots = Empty(v).Slots;
            slots[v.Snow] = S(ItemIds.Snow, 10);
            slots[v.Ice] = S(ItemIds.IceLump, 2);
            if (v.Size == 10) (slots[v.Snow], slots[v.Ice]) = (S(ItemIds.Snow, 8), S(ItemIds.IceLump, 2));
            int snow = slots[v.Snow].Count, thirds = 0;
            for (int i = 0; i < snow; i++) thirds = IceVessels.Melt(slots, v, thirds, 1.00001, 3);
            Assert.True(slots[v.Snow].IsEmpty && slots[v.Ice].Count == 2, "der Schnee schmilzt zuerst, jede Stunde einer statt alle drei");
            Assert.True(IceVessels.LitersIn(slots, v) == snow / 3 && thirds == snow % 3, $"{snow} Schnee: {IceVessels.LitersIn(slots, v)} l und {thirds} Drittel");
        }
    }

    [Test]
    public static void NeitherIceNorWaterIsEverLost()
    {
        var rng = new Random(23);
        foreach (var v in Vessels)
        {
            var c = Empty(v);
            var slots = c.Slots;
            int thirds = 0, put = 0, taken = 0; // in Dritteln
            for (int i = 0; i < 4000; i++)
            {
                switch (rng.Next(5))
                {
                    case 0: int n = rng.Next(1, 20); put += 3 * (n - c.Insert(S(ItemIds.IceLump, n)).Count); break;
                    case 1: n = rng.Next(1, 20); put += n - c.Insert(S(ItemIds.Snow, n)).Count; break;
                    case 2 when !slots[v.Liquid].IsEmpty: n = rng.Next(1, slots[v.Liquid].Count + 1); slots[v.Liquid] = slots[v.Liquid].WithCount(slots[v.Liquid].Count - n); taken += 3 * n; break;
                    case 3: var ice = IceVessels.Grab(slots, v); taken += ice.Count * (ice.Id == ItemIds.Snow ? 1 : 3); break;
                    default: thirds = IceVessels.Melt(slots, v, thirds, rng.NextDouble() * 6, 2); break;
                }
                Assert.True(IceVessels.LitersIn(slots, v) + IceVessels.Pieces(slots, v) <= v.Size, "nie mehr, als hineinpasst");
            }
            Assert.Equal(put, taken + thirds + 3 * IceVessels.LitersIn(slots, v) + 3 * slots[v.Ice].Count + slots[v.Snow].Count, $"{ContainerRules.Title(v.Kind)}: nichts verschwindet");
        }
    }

    [Test]
    public static void IceNeedsClearWaterAndTheBarrelWaitsForIt()
    {
        var c = Empty(IceVessels.Barrel);
        foreach (var (slot, stack) in new[] { (Barrels.LiquidSlot, S(ItemIds.MilkLiquid, 5)), (Barrels.InputSlot, S(ItemIds.Malt, 2)), (Barrels.OutputSlot, S(ItemIds.Quark, 1)), (Larder.BarrelSaltSlot, S(ItemIds.Salt, 1)) })
        {
            c.Slots[slot] = stack;
            Assert.True(!c.CanInsert(S(ItemIds.IceLump)) && IceVessels.RoomFor(c.Slots, IceVessels.Barrel) == 0, $"nicht zu {stack.Id}");
            c.Slots[slot] = ItemStack.Empty;
        }
        // Rezepte und Lake ruhen, solange Eis darin liegt
        c.Slots[Barrels.LiquidSlot] = S(ItemIds.WaterLiquid, 10);
        Assert.True(c.Insert(S(ItemIds.IceLump, 1)).IsEmpty && c.Insert(S(ItemIds.Malt, 20)).IsEmpty && c.Insert(S(ItemIds.Salt, 20)).IsEmpty, "Zutaten dürfen dazu");
        Assert.True(!Barrels.Mix(c.Slots) && !Larder.MixBrine(c.Slots), "nichts geschieht");
        Assert.True(Barrels.UseBucket(c.Slots, Barrels.Bucket(ItemIds.MilkLiquid, 5)) is null, "keine andere Flüssigkeit");
        c.Slots[Barrels.LiquidSlot] = S(ItemIds.WaterLiquid, 44);
        Assert.True(Barrels.UseBucket(c.Slots, Barrels.Bucket(ItemIds.WaterLiquid, 10)) is { Id: ItemIds.BucketWater, Data: 5 }, "Wasser nur bis zum Rand");
        Assert.True(Barrels.UseBucket(c.Slots, Barrels.Bucket(ItemIds.WaterLiquid, 5)) is null, "dann ist es voll");
        Assert.True(Barrels.UseBucket(c.Slots, S(ItemIds.Bucket)) is { Id: ItemIds.BucketWater, Data: 10 } && c.Slots[Barrels.IceSlot].Count == 1, "Wasser schöpfen, das Eis bleibt");
        c.Slots[Barrels.LiquidSlot] = S(ItemIds.WaterLiquid, 10);
        c.Slots[Barrels.IceSlot] = c.Slots[Larder.BarrelSaltSlot] = ItemStack.Empty;
        Assert.True(Barrels.StandOf(c.Slots).Stand == BrewStand.Runs && Barrels.Convert(c.Slots) && c.Slots[Barrels.LiquidSlot] == S(ItemIds.WortLiquid, 10), "ohne Eis geht es weiter");
    }

    [Test]
    public static void TheBucketRemembersWhatIsInIt()
    {
        var rng = new Random(3);
        for (int i = 0; i < 3000; i++)
        {
            int lumps = rng.Next(0, 11), snow = rng.Next(lumps == 0 ? 1 : 0, 11 - lumps), liters = rng.Next(0, 11 - lumps - snow), thirds = rng.Next(3);
            ItemStack Part(ushort id, int n) => n == 0 ? ItemStack.Empty : S(id, n, rng.Next(Melting.Whole));
            ItemStack[] slots = [liters == 0 ? ItemStack.Empty : new ItemStack(ItemIds.WaterLiquid, liters, 0, rng.Next(2)), Part(ItemIds.IceLump, lumps), Part(ItemIds.Snow, snow)];
            var bucket = IceVessels.Pack(slots, thirds);
            Assert.True(bucket is { Id: ItemIds.IceBucket, Count: 1, Data: >= 0, Extra: >= 0 }, "ein Eimer mit Eis");
            var (back, rest) = IceVessels.Unpack(bucket);
            Assert.True(rest == thirds && back[0] == slots[0] && back.Zip(slots).Skip(1).All(x => x.First.Id == x.Second.Id && x.First.Count == x.Second.Count && System.Math.Abs(x.First.Data - x.Second.Data) <= 12), $"hin und zurück: {lumps} Eis, {snow} Schnee, {liters} l");
            Assert.Equal(bucket, IceVessels.Pack(back, rest), "ohne Drift");
        }
        // die gewöhnlichen Eimer bleiben, was sie sind
        foreach (var bucket in new[] { S(ItemIds.Bucket), Barrels.Bucket(ItemIds.MilkLiquid, 7), Larder.SeaBucket(4), Barrels.Bucket(ItemIds.TanLiquid, 10) })
        {
            var (slots, thirds) = IceVessels.Unpack(bucket);
            Assert.Equal(bucket, IceVessels.Pack(slots, thirds), ItemRegistry.Get(bucket.Id).Name);
        }
        // getragen schmilzt er an der Luft weiter und wird ein Eimer Wasser
        var full = IceVessels.Pack([S(ItemIds.WaterLiquid, 2), S(ItemIds.IceLump, 5), S(ItemIds.Snow, 3)], 0);
        Assert.Equal("Eimer mit Eis (5 Eis · 3 Schnee · 2 l Wasser)", ItemRegistry.Describe(full), "Name");
        double each = IceVessels.OpenAirHours(IceVessels.Bucket, 20);
        var s = full;
        for (int i = 0; i < 600; i++) s = IceVessels.After(s, 20, each * 60 * 4.01 / 600);
        Assert.Equal("Eimer mit Eis (2 Eis · 6 l Wasser)", ItemRegistry.Describe(s), "der Schnee ist weg und drei Klumpen auch");
        Assert.Equal(Barrels.Bucket(ItemIds.WaterLiquid, 8), IceVessels.After(s, 20, 1e6), "am Ende Wasser");
        Assert.Equal(full, IceVessels.After(full, -1, 1e6), "bei Frost nichts");

        // ins Fass gekippt: erst das Wasser, dann das Eis, der Rest bleibt
        var barrel = Empty(IceVessels.Barrel).Slots;
        barrel[Barrels.LiquidSlot] = S(ItemIds.WaterLiquid, 44);
        Assert.Equal("Eimer mit Eis (1 Eis · 3 Schnee)", ItemRegistry.Describe(IceVessels.PourInto(barrel, full)!.Value), "der Rest");
        Assert.True(barrel[Barrels.LiquidSlot].Count == 46 && barrel[Barrels.IceSlot].Count == 4 && IceVessels.PourInto(barrel, full) is null, "das Fass ist voll");
        Assert.True(IceVessels.PourInto(Empty(IceVessels.Barrel).Slots, full) is { Id: ItemIds.Bucket }, "ins leere Fass geht alles");
        barrel[Barrels.LiquidSlot] = S(ItemIds.MilkLiquid, 5);
        Assert.True(IceVessels.PourInto(barrel, full) is null, "zu Milch nicht");
        Assert.True(new[] { ItemIds.IceBucket, BlockIds.StandingBucket }.All(id => ItemCatalog.Listed.All(d => d.Id != id)) && Lexicon.HelpFor(ItemIds.IceBucket) == Lexicon.HelpFor(ItemIds.Bucket), "im Lexikon steht nur der Holzeimer");
    }

    /// <summary>Der hellste Punkt einer Kachel (Grün).</summary>
    private static int Brightest(int tile) => TextureAtlas.BuildTileRgba(tile).Where((_, i) => i % 4 == 1).Max();

    [Test]
    public static void OneSeesWaterAndIceInBarrelAndBucket()
    {
        int water = Modern.Tile(ModernGroup.Ice, Icebox.TileWater), snowTile = Modern.Tile(ModernGroup.Ice, Icebox.TileSnow);
        bool Ice(ModelBox b) => b.Tile == Modern.Tile(ModernGroup.Ice, Icebox.TileIce) || b.Tile == Modern.Tile(ModernGroup.Ice, Icebox.TileIceBroken);
        foreach (var v in Vessels)
        {
            ushort block = v == IceVessels.Barrel ? BlockIds.Barrel : BlockIds.StandingBucket;
            IReadOnlyList<ModelBox> Seen(int liters, int lumps, int snow = 0)
            {
                var slots = Empty(v).Slots;
                if (liters > 0) slots[v.Liquid] = S(ItemIds.WaterLiquid, liters);
                if (lumps > 0) slots[v.Ice] = S(ItemIds.IceLump, lumps);
                if (snow > 0) slots[v.Snow] = S(ItemIds.Snow, snow);
                ItemStack[] ice = lumps + snow > 0 ? IceVessels.Shown(slots, v, 2) : [];
                return Models.Shown(block, v == IceVessels.Barrel ? [.. slots.Take(4), ItemStack.Empty, .. ice] : [slots[0], .. ice]);
            }
            float Top(IReadOnlyList<ModelBox> boxes) => boxes.Max(b => b.Y1);
            Assert.True(Top(Seen(v.Size, 0)) > Top(Seen(v.Size / 2, 0)) && Top(Seen(v.Size / 2, 0)) > Top(Seen(1, 0)), "Wasser steht nach seiner Menge");
            Assert.True(Seen(0, v.Size).Count(Ice) >= 7 && Seen(v.Size / 2, v.Size / 2).Count(Ice) is >= 4 and <= 9 && Seen(v.Size - 1, 1).Count(Ice) == 1, "je weniger Eis, desto weniger Klumpen");
            Assert.True(Seen(0, 0, v.Size / 2).Any(b => b.Tile == snowTile) && !Seen(v.Size, 0).Any(b => Ice(b) || b.Tile == snowTile), "Schnee ist weiß, Wasser allein ist nur Wasser");
            Assert.True(Seen(v.Size / 2, v.Size / 2).Max(b => b.Y1) <= 16, "bleibt in seinem Block");
        }
        var pail = Models.Block(BlockIds.StandingBucket)!;
        Assert.True(pail.Count > 15 && pail.Min(b => b.Y0) >= -0.3f && !Models.Item(ItemIds.IceBucket).IsEmpty && !BlockRegistry.IsOpaque(BlockIds.StandingBucket), "der Eimer am Boden und in der Hand");
        // Wasser in Fass und Eimer ist ruhig: kein heller Fleck, den man für Eis halten könnte
        foreach (var boxes in new[] { Models.Shown(BlockIds.Barrel, [default, default, S(ItemIds.WaterLiquid, 50), default, default]), Models.Shown(BlockIds.StandingBucket, [S(ItemIds.WaterLiquid, 10)]), Models.ItemForm(ItemIds.BucketWater)! })
            Assert.True(boxes.Any(b => b.Tile == water) && boxes.All(b => b.Tile != VesselForms.Tile(VesselForms.Water)), "überall dieselbe Kachel");
        var (r, g, b) = TextureAtlas.AverageColor(water);
        Assert.True(b > r + 70 && b > g + 30, $"blau ({r}, {g}, {b})");
        Assert.True(Brightest(water) < g + 30 && Brightest(VesselForms.Tile(VesselForms.Water)) > g + 90, $"hellster Punkt {Brightest(water)}");

        string Line(ushort block, params ItemStack[] shown) => Larder.ContentText(block, shown)!;
        ItemStack Rest(double hours) => new(ItemIds.IceLump, 1, 0, Icebox.Shown(hours));
        Assert.Equal("12 Eis · 30 l Wasser · reicht noch 3 Tage", Line(BlockIds.Barrel, default, default, S(ItemIds.WaterLiquid, 30), default, default, S(ItemIds.IceLump, 12), default, Rest(72)), "Fass");
        Assert.Equal("50 l Wasser", Line(BlockIds.Barrel, default, default, S(ItemIds.WaterLiquid, 50), default, default), "nur noch Wasser");
        Assert.Equal("4 Eis · 2 Schnee · schmilzt nicht", Line(BlockIds.StandingBucket, default, S(ItemIds.IceLump, 4), S(ItemIds.Snow, 2), Rest(double.PositiveInfinity)), "Eimer im Frost");
        Assert.True(Line(BlockIds.StandingBucket, S(ItemIds.MilkLiquid, 7)) == "7 l Milch" && Line(BlockIds.StandingBucket) == "Leer", "Eimer mit Milch, leerer Eimer");
    }

    [Test]
    public static void TheLinesReadWell()
    {
        string Line(double hours, int kind = Icebox.HasLumps) => Icebox.IceLine(new IceView(false, 5, kind, 3, Icebox.Shown(hours)));
        Assert.Equal("Eis reicht noch 3 Tage", Line(71), "Tage");
        Assert.Equal("Eis reicht noch 2 Tage", Line(47.6), "zwei Tage");
        Assert.Equal("Eis reicht noch 47 Stunden", Line(47.2), "Stunden");
        Assert.Equal("Eis reicht noch 1 Stunde", Line(1.2), "Einzahl");
        Assert.Equal("Eis reicht noch keine halbe Stunde", Line(0.3), "gleich alle");
        Assert.Equal("Schnee reicht noch 5 Stunden", Line(5, Icebox.HasSnow), "Schnee");
        Assert.Equal("Eis schmilzt nicht", Line(double.PositiveInfinity), "Frost");
        Assert.Equal("Kein Eis", Line(0, 0), "leer");
    }

    // ---------------- Eistruhe und Eisschrank: Regeln und Bild ----------------

    [Test]
    public static void OnlyIceGoesIntoTheIceCompartment()
    {
        foreach (var (kind, block, food) in new[] { (ContainerKind.IceChest, BlockIds.IceChest, Icebox.ChestSlots), (ContainerKind.IceCabinet, BlockIds.IceCabinet, Icebox.CabinetSlots) })
        {
            string name = ContainerRules.Title(kind);
            Assert.True(ContainerRules.KindOf(block) == kind && ContainerRules.SlotCount(kind) == food + 1 && Icebox.IceSlot(kind) == food, $"{name}: {food} Felder und ein Eisfach");
            Assert.True(ContainerRules.SlotLabel(kind, food) == "Eis" && ContainerRules.SlotLabel(kind, 0) == "", "nur das Eisfach ist beschriftet");
            for (int i = 0; i <= food; i++)
            foreach (ushort id in new[] { ItemIds.IceLump, ItemIds.Snow, ItemIds.RawMeat, BlockIds.Stone, ItemIds.IceCream0 })
                Assert.Equal(i == food == Melting.Is(id), ContainerRules.Accepts(kind, i, id), $"{name}, Feld {i}: {ItemRegistry.Get(id).Name}");
            var c = new BlockContainer(new BlockPos(0, 60, 0), kind);
            Assert.True(c.Insert(S(ItemIds.IceLump, 40)).Count == 40 - IceItems.Stack && c.Slots[food].Count == IceItems.Stack, "Eis kommt ins Fach, der Rest zurück");
            Assert.True(c.Insert(S(ItemIds.RawMeat, 5)).IsEmpty && c.Slots[0].Count == 5, "Fleisch in die Felder");
            Assert.True(c.Take(ItemIds.IceLump, 5).IsEmpty && c.StoredOf(ItemIds.IceLump) == 0 && c.CountOf(ItemIds.IceLump) == IceItems.Stack, "das Lager nimmt das Eis nicht heraus");
            Assert.True(ContainerRules.OutputSlots(kind).Count() == food && !ContainerRules.OutputSlots(kind).Contains(food), "ein Greifer auch nicht");
            Assert.True(ContainerRules.IsStorage(kind) && ContainerRules.IsPantry(kind) && BlockRegistry.IsStorageNode(block) && Icebox.HasIce(c), "Lager, Herd und Leitungen kennen sie");
        }
        Recipe chest = Recipes.All.Single(r => r.Output.Id == BlockIds.IceChest), cabinet = Recipes.All.Single(r => r.Output.Id == BlockIds.IceCabinet);
        foreach (var r in IceItems.Recipes())
        {
            var grid = new ItemStack[Recipes.GridSize];
            for (int i = 0; i < r.Inputs.Length; i++) grid[r.SlotOf(i)] = S(r.Inputs[i], r.Amount(i));
            Assert.Equal(r.Id, Recipes.Match(grid)?.Id ?? 0, $"Rezept {r.Id} gibt im Raster {ItemRegistry.Get(r.Output.Id).Name}");
        }
        Assert.True(chest.Inputs.All(i => i == Recipes.AnyBoard || i == ItemIds.DryGrass), "so früh wie die Truhe: Bretter und Trockengras");
        Assert.True(cabinet.Inputs.Contains(ItemIds.IronPlate) && cabinet.Inputs.Contains(ItemIds.DryGrass), "der Schrank braucht Blech");
    }

    [Test]
    public static void TheLadderFromTheCellarToTheFreezer()
    {
        double cellar = Farming.PerishRate(Farming.CellarTemperature), chest = Icebox.Rate(ContainerKind.IceChest, 20, true), cabinet = Icebox.Rate(ContainerKind.IceCabinet, 20, true);
        Assert.True(Near(cellar, 0.5, 0.01) && Near(chest, 0.30, 0.01) && Near(cabinet, 0.16, 0.01), $"Keller {cellar:0.000}, Eistruhe {chest:0.000}, Eisschrank {cabinet:0.000}");
        Assert.True(Farming.FridgeRate < 0.7 * cabinet && Stainless.FreezerRate(Stainless.FreezerTemperature) < Farming.FridgeRate / 3, "Kühlschrank und Gefriertruhe bleiben klar besser");
        foreach (var kind in new[] { ContainerKind.IceChest, ContainerKind.IceCabinet })
        {
            foreach (double t in new[] { -12.0, 0, 3, 12, 20, 31 })
            {
                Assert.Equal(Farming.PerishRate(t), Icebox.Rate(kind, t, false), "ohne Eis eine gewöhnliche Truhe");
                Assert.Equal(t, Icebox.Inside(kind, t, false), "so warm wie ringsum");
                Assert.True(Icebox.Inside(kind, t, true) <= t && Icebox.Rate(kind, t, true) <= Farming.PerishRate(t), $"mit Eis nie schlechter ({t} Grad)");
            }
            Assert.Equal(-12.0, Icebox.Inside(kind, -12, true), "im Winter gilt die Kälte draußen");
            Assert.Equal(double.PositiveInfinity, Icebox.IceHours(kind, ItemIds.IceLump, -2), "bei Frost schmilzt nichts");
        }
        Assert.True(Icebox.IceHours(ContainerKind.IceChest, ItemIds.IceLump, 20) == 6 && Icebox.IceHours(ContainerKind.IceChest, ItemIds.Snow, 20) == 2, "sechs und zwei Stunden");
        Assert.True(Icebox.IceHours(ContainerKind.IceCabinet, ItemIds.IceLump, 20) == 12 && Icebox.IceHours(ContainerKind.IceChest, ItemIds.IceLump, 5) == 24, "im Schrank doppelt, im Keller viermal so lange");
        Assert.Equal("5 °C · Eis reicht noch 3 Tage", Icebox.BoxLine(new IceView(false, 5, Icebox.HasLumps, 3, 72)), "Zeile");
        Assert.Equal("−4 °C · Schnee schmilzt nicht", Icebox.BoxLine(new IceView(false, -4, Icebox.HasSnow, 3, Icebox.Forever)), "Frost");
        Assert.Equal("Kein Eis", Icebox.BoxLine(new IceView(false, 18, 0, 0, 0)), "leer");
    }

    [Test]
    public static void TheFurnitureHasItsOwnShape()
    {
        for (int f = 0; f < 4; f++)
        {
            foreach (ushort id in new[] { (ushort)(BlockIds.IceChest + f), (ushort)(BlockIds.IceCabinet + f), (ushort)(BlockIds.IceCabinetTop + f) })
            {
                var boxes = Models.Block(id)!;
                Assert.True(boxes.Count > 15 && boxes.Min(b => b.Y0) >= -0.01f && boxes.Max(b => b.Y1) <= 16.01f, $"{BlockRegistry.Get(id).Name} {f}: bleibt in seinem Block");
                Assert.True(!BlockRegistry.IsOpaque(id), "kein voller Würfel");
            }
            Assert.True(Icebox.IsPair((ushort)(BlockIds.IceCabinet + f), (ushort)(BlockIds.IceCabinetTop + f)) && !Icebox.IsPair((ushort)(BlockIds.IceCabinet + f), (ushort)(BlockIds.IceCabinetTop + (f + 1) % 4)), "ein Paar");
        }
        foreach (ushort id in new[] { BlockIds.IceChest, BlockIds.IceCabinet })
        {
            Assert.Equal(0, Models.IceboxIce(id, new IceView(true, 20, 0, 0, 0)).Count, "ohne Eis leer");
            float last = 0;
            foreach (int fill in new[] { 1, 3, 5, 8 })
            {
                float top = Models.IceboxIce(id, new IceView(true, 5, Icebox.HasLumps, fill, 40)).Max(b => b.Y1);
                Assert.True(top > last || last == 0, $"mehr Eis liegt höher ({fill})");
                last = top;
            }
            var goods = new MeshData();
            Models.EmitIceboxGoods(goods, id, [Icebox.Marker(id, default), S(ItemIds.RawMeat, 3), S(ItemIds.Carrot, 9)], 1, 1);
            Assert.True(!goods.IsEmpty && !Models.Item(id).IsEmpty && Models.Shown(id, [Icebox.Marker(id, default)]).Count == 0, "Vorräte, Form in der Hand");
        }
    }

    // ---------------- Am laufenden Server ----------------

    private sealed class Game : IDisposable
    {
        public readonly GameServer Server;
        public readonly GameClient Anna;
        public readonly BlockPos Feet;
        private readonly string _dir;
        private readonly bool _keep;

        public Game(string? dir = null)
        {
            (_dir, _keep) = (dir ?? MechanicsTests.TempDir(), dir is not null);
            Server = new GameServer(new ServerOptions
            {
                WorldDirectory = _dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback, ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false,
            });
            Server.Start();
            Anna = GameClient.Connect("127.0.0.1", Server.Port, "Anna", TimeSpan.FromSeconds(10));
            Feet = Anna.StartPosition.ToBlockPos();
            Wait(() => Anna.World.HasChunk(Feet.Chunk) && Server.PositionForTest("Anna") is not null, "Chunk");
            TestSite.ClearSky(Server, Anna, Feet, Pump);
            Server.AirTemperatureForTest = 20;
            if (dir is not null && Anna.World.GetBlock(Feet.Offset(0, -1, 0)) == BlockIds.Planks) return; // eine geladene Welt steht schon
            var blocks = new List<(BlockPos, ushort)>();
            for (int dz = -6; dz <= 6; dz++)
            for (int dx = -6; dx <= 8; dx++)
            {
                blocks.Add((Feet.Offset(dx, -1, dz), BlockIds.Planks));
                for (int dy = 0; dy <= 4; dy++) blocks.Add((Feet.Offset(dx, dy, dz), BlockIds.Air));
            }
            Server.SetBlocks([.. blocks]);
            Wait(() => Block(Feet.Offset(8, -1, 6)) == BlockIds.Planks && Block(Feet.Offset(0, 1, 0)) == BlockIds.Air, "Boden steht");
            Idle(2500); // die Uhr des Verderbens hat gestellt
        }

        public void Pump() => Anna.Poll(_ => { });
        public void Wait(Func<bool> condition, string what, int ms = 30000) => Assert.Eventually(condition, Pump, what, ms);

        public void Idle(int ms)
        {
            long end = Environment.TickCount64 + ms;
            while (Environment.TickCount64 < end) { Pump(); Thread.Sleep(20); }
        }

        public ushort Block(BlockPos pos) => Anna.World.GetBlock(pos);
        public ItemStack[] Slots(BlockPos pos) => Server.ContainerSlotsForTest(pos);
        public double Ice(BlockPos pos) => Slots(pos).Where(x => Melting.Is(x.Id)).Sum(Melting.Left);
        public int In(BlockPos pos, ushort id) => Slots(pos).Where(x => !x.IsEmpty && x.Id == id).Sum(x => x.Count);
        public void Put(BlockPos pos, int slot, ItemStack stack) => Server.PutInContainerForTest(pos, slot, stack);
        public double Climate(BlockPos pos) => Server.StoreClimateAt(pos)!.Value.Temperature;
        public IceView View(BlockPos pos) => Icebox.View(Anna.Displays.TryGetValue(pos, out var d) ? d : null);

        public void Set(params (BlockPos Pos, ushort Id)[] blocks)
        {
            Server.SetBlocks(blocks);
            Wait(() => blocks.All(b => Block(b.Pos) == b.Id), "Blöcke stehen");
        }

        /// <summary>So viele Spielstunden vergehen; danach hat das Schmelzen gerechnet.</summary>
        public void Hours(double hours)
        {
            Server.PassDaysForTest(hours / 24);
            Idle(2500);
        }

        public void Hold(ItemStack stack, int slot = 0)
        {
            Server.SetSlotForTest("Anna", slot, stack);
            Wait(() => Assert.Placed(Anna.Inventory[slot], stack), "im Feld");
            if (slot == 0) Anna.SelectSlot(0);
        }

        public void Dispose()
        {
            Anna.Dispose();
            Server.Dispose();
            if (!_keep) MechanicsTests.Cleanup(_dir);
        }
    }

    [Test]
    public static void BarrelAndBucketFillMeltAndAreSaved()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos tub, pail, floor;
            using (var g = new Game(dir))
            {
                tub = g.Feet.Offset(0, 0, -2);
                pail = g.Feet.Offset(2, 0, -2);
                floor = pail.Offset(0, -1, 0);
                var side = g.Feet.Offset(-2, 0, -2);
                g.Set((tub, BlockIds.Barrel));
                string Line(BlockPos at) => Larder.ContentText(g.Block(at), g.Anna.Displays.GetValueOrDefault(at))!;
                ItemStack Held() => g.Anna.Inventory[0];
                bool Has(BlockPos at, int liters, int lumps, int snow) => g.Server.IceVesselForTest(at) is { } x && x.Liters == liters && x.Lumps == lumps && x.Snow == snow;

                // Fass: ein Klick ein Stück, mit Umschalt so viele, wie passen
                g.Hold(S(ItemIds.IceLump, 32));
                g.Anna.UseBlock(tub);
                g.Wait(() => Has(tub, 0, 1, 0) && Held().Count == 31, "ein Klumpen");
                g.Anna.UseBlock(tub, sneak: true);
                g.Wait(() => Has(tub, 0, 32, 0) && Held().IsEmpty, "der ganze Stapel");
                g.Hold(S(ItemIds.Snow, 32));
                g.Anna.UseBlock(tub, sneak: true);
                g.Wait(() => Has(tub, 0, 32, 18) && Held().Count == 14, "der Rest bleibt in der Hand");
                var hopper = tub.Offset(0, 1, 0);
                g.Put(tub, Barrels.SnowSlot, ItemStack.Empty);
                g.Set((hopper, BlockIds.Hopper));
                g.Put(hopper, 0, S(ItemIds.Snow, 20));
                g.Wait(() => Has(tub, 0, 32, 18), "der Trichter füllt nach, bis es voll ist");
                g.Set((hopper, BlockIds.Air));

                // Fenster und Anschauen
                double t = g.Climate(tub);
                Assert.True(t > 3, $"es ist nicht zu kalt für die Probe ({t:0.0} Grad)");
                g.Wait(() => Line(tub).StartsWith("32 Eis · 18 Schnee · reicht noch "), Line(tub));
                g.Hold(S(BlockIds.Stone));
                g.Anna.UseBlock(tub);
                g.Wait(() => g.Anna.Container is { Kind: ContainerKind.Barrel } c && c.Info.StartsWith("32 Eis · 18 Schnee") && c.Info.EndsWith("Kein geschlossener Raum"), "die Zeile im Fenster");
                g.Anna.CloseInventory();

                // Schmelzen: der Schnee zuerst, dann vier Klumpen
                double lump = g.Server.IceVesselForTest(tub)!.Value.Hours;
                Assert.True(Near(lump, Melting.IceHours * 20 / t, 0.4), $"ein Klumpen hält {lump:0.00} Stunden");
                g.Hours(lump * 10.05);
                Assert.True(Has(tub, 6 + 4, 28, 0), $"sechs Liter vom Schnee, vier vom Eis: {g.Server.IceVesselForTest(tub)}");
                g.Wait(() => Line(tub).StartsWith("28 Eis · 10 l Wasser · reicht noch "), "man sieht es: " + Line(tub));

                // Schöpfen, Eis herausnehmen, ganz schmelzen lassen
                g.Hold(S(ItemIds.Bucket));
                g.Anna.UseBlock(tub);
                g.Wait(() => Held() is { Id: ItemIds.BucketWater, Data: 10 } && Has(tub, 0, 28, 0), "der Eimer schöpft das Wasser, das Eis bleibt");
                g.Anna.UseBlock(floor, many: true);
                // der volle Eimer gießt mit Strg eine Quelle (Vintage Story); wieder geschöpft, trocknet der Boden ab, und der Platz ist frei für den Eimer unten
                g.Wait(() => Held().Id == ItemIds.Bucket && g.Block(pail) == BlockIds.Water, "ausgekippt");
                g.Anna.UseBlock(pail);
                g.Wait(() => Held() is { Id: ItemIds.BucketWater, Data: 10 } && g.Block(pail) != BlockIds.Water, "zurückgeschöpft");
                g.Wait(() => g.Block(pail) == BlockIds.Air && g.Block(side) == BlockIds.Air, "der Boden ist wieder trocken");
                g.Hold(ItemStack.Empty);
                g.Anna.UseBlock(tub, sneak: true);
                g.Wait(() => g.Anna.Container is { Kind: ContainerKind.Barrel } c && c.Info.StartsWith("28 Eis"), "Umschalt und leere Hand: das Fenster");
                Assert.True(Has(tub, 0, 28, 0) && Held().IsEmpty, "das Eis bleibt darin");
                g.Anna.CloseInventory();
                g.Anna.UseBlock(tub);
                g.Wait(() => Has(tub, 0, 0, 0) && Held() is { Id: ItemIds.IceLump, Count: 28 }, "mit leerer Hand wieder heraus");
                g.Put(tub, Barrels.LiquidSlot, S(ItemIds.WaterLiquid, Barrels.Liters));
                g.Anna.UseBlock(tub, sneak: true);
                g.Idle(400);
                Assert.True(Has(tub, 50, 0, 0) && Held().Count == 28, "voll Wasser: das Eis bleibt in der Hand");
                g.Wait(() => Line(tub) == "50 l Wasser", Line(tub));

                // Fassrezept wartet auf das Schmelzen
                g.Put(tub, Barrels.LiquidSlot, S(ItemIds.WaterLiquid, 5));
                g.Put(tub, Barrels.IceSlot, S(ItemIds.IceLump, 1));
                g.Put(tub, Barrels.InputSlot, S(ItemIds.Malt, 10));
                g.Idle(500);
                Assert.True(g.Slots(tub)[Barrels.LiquidSlot] == S(ItemIds.WaterLiquid, 5) && g.Slots(tub)[Barrels.InputSlot].Count == 10, "mit Eis keine Würze");
                g.Hours(lump * 1.2);
                g.Wait(() => !IceVessels.HasIce(g.Slots(tub), IceVessels.Barrel), "geschmolzen");
                g.Idle(200);
                g.Hours(Barrels.MashHours * 1.05);
                g.Wait(() => g.Slots(tub)[Barrels.LiquidSlot] == S(ItemIds.WortLiquid, 6) && g.Slots(tub)[Barrels.InputSlot].Count == 4, "geschmolzen: sechs Liter Würze");

                // Eimer: hinstellen, füllen, aufheben, wieder hinstellen
                g.Hold(Barrels.Bucket(ItemIds.WaterLiquid, 3));
                g.Anna.UseBlock(floor, sneak: true);
                g.Wait(() => g.Block(pail) == BlockIds.StandingBucket && Held().IsEmpty && Line(pail) == "3 l Wasser", "der Eimer steht da");
                g.Hold(S(ItemIds.IceLump, 20));
                g.Anna.UseBlock(pail, sneak: true);
                g.Wait(() => Has(pail, 3, 7, 0) && Held().Count == 13, "sieben Klumpen passen");
                g.Hold(ItemStack.Empty);
                g.Anna.UseBlock(pail);
                g.Wait(() => g.Block(pail) == BlockIds.Air && Held().Id == ItemIds.IceBucket, "aufgehoben");
                Assert.True(ItemRegistry.Describe(Held()) == "Eimer mit Eis (7 Eis · 3 l Wasser)", ItemRegistry.Describe(Held()));
                g.Hours(IceVessels.OpenAirHours(IceVessels.Bucket, 20) * 2.02);
                g.Wait(() => ItemRegistry.Describe(Held()) == "Eimer mit Eis (5 Eis · 5 l Wasser)", "in der Hand schmilzt es weiter: " + ItemRegistry.Describe(Held()));
                g.Anna.UseBlock(floor, sneak: true);
                g.Wait(() => g.Block(pail) == BlockIds.StandingBucket && Has(pail, 5, 5, 0), "wieder hingestellt");
                g.Put(pail, IceVessels.Bucket.Snow, S(ItemIds.Snow, 1));
                g.Put(pail, IceVessels.Bucket.Ice, S(ItemIds.IceLump, 4));
                g.Hours(g.Server.IceVesselForTest(pail)!.Value.Hours * 0.5);
                Assert.True(g.Server.IceVesselForTest(pail) is { Liters: 5, Lumps: 4, Snow: 0, Thirds: 1 }, $"ein Drittel Liter vom Schnee: {g.Server.IceVesselForTest(pail)}");

                // Milch bleibt Milch und nimmt kein Eis; ausgekippt wird sie nicht
                g.Hold(Barrels.Bucket(ItemIds.MilkLiquid, 6));
                g.Anna.UseBlock(side.Offset(0, -1, 0));
                g.Idle(300);
                Assert.True(Barrels.LiquidIn(Held().Id) == ItemIds.MilkLiquid && Barrels.LitersIn(Held()) == 6, "Milch kippt man nicht aus Versehen weg"); // ihre Frist trägt der Server inzwischen ein
                g.Anna.UseBlock(side.Offset(0, -1, 0), sneak: true);
                g.Wait(() => Line(side) == "6 l Milch", "Milch steht da");
                g.Hold(S(ItemIds.IceLump, 3));
                g.Anna.UseBlock(side);
                g.Idle(300);
                Assert.True(Held().Count == 3 && Has(side, 6, 0, 0), "kein Eis in die Milch");
                g.Hold(ItemStack.Empty);
                g.Anna.RequestBreak(side);
                g.Wait(() => g.Block(side) == BlockIds.Air && (g.Anna.Entities.Values.Any(e => e.ItemId == ItemIds.BucketMilk) || Enumerable.Range(0, g.Anna.Inventory.Size).Any(i => g.Anna.Inventory[i] == Barrels.Bucket(ItemIds.MilkLiquid, 6))), "abgebaut fällt der volle Eimer heraus");
                g.Hold(S(ItemIds.Bucket));
                g.Anna.UseBlock(side.Offset(0, -1, 0), sneak: true);
                g.Wait(() => g.Block(side) == BlockIds.StandingBucket && Line(side) == "Leer", "ein leerer Eimer");
            }
            using (var g = new Game(dir))
            {
                g.Wait(() => g.Block(pail) == BlockIds.StandingBucket, "steht nach dem Laden");
                Assert.True(g.Server.IceVesselForTest(pail) is { Lumps: <= 4 and >= 3, Snow: 0, Thirds: 1 } x && x.Liters + x.Lumps == 9, $"Eis, Wasser und das Drittel sind noch da: {g.Server.IceVesselForTest(pail)}");
                g.Anna.RequestBreak(g.Feet.Offset(-2, -1, -2));
                g.Wait(() => g.Block(g.Feet.Offset(-2, 0, -2)) == BlockIds.Air && (g.Anna.Entities.Values.Any(e => e.ItemId == ItemIds.Bucket) || Enumerable.Range(0, g.Anna.Inventory.Size).Any(i => g.Anna.Inventory[i].Id == ItemIds.Bucket)), "ohne Boden fällt auch der leere Eimer herunter");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    [Test]
    public static void TheOldWaysWithABucketStay()
    {
        using var g = new Game();
        BlockPos tub = g.Feet.Offset(0, 0, -2), floor = g.Feet.Offset(2, -1, -2), pond = g.Feet.Offset(-2, -1, -2), fire = g.Feet.Offset(1, 0, -3);
        ItemStack Held() => g.Anna.Inventory[0];
        g.Set((tub, BlockIds.Barrel), (pond.Offset(0, -1, 0), BlockIds.Stone), (pond, BlockIds.Water));
        g.Hold(S(ItemIds.Bucket));
        g.Anna.UseBlock(pond);
        g.Wait(() => Held() is { Id: ItemIds.BucketWater, Data: 10 }, "am Wasser gefüllt");
        g.Anna.UseBlock(tub, sneak: true);
        g.Wait(() => Held().Id == ItemIds.Bucket && g.Slots(tub)[Barrels.LiquidSlot].Count == 10, "auch mit Umschalt gießt er ins Fass, statt darauf zu stehen");
        g.Anna.UseBlock(tub);
        g.Wait(() => Held().Id == ItemIds.BucketWater && g.Slots(tub)[Barrels.LiquidSlot].IsEmpty, "und schöpft wieder heraus");
        g.Set((fire, BlockIds.Log));
        g.Server.KindleForTest(fire, 0);
        g.Wait(() => Blazes.Is(g.Block(fire.Offset(0, 1, 0))), "es brennt");
        g.Anna.UseBlock(fire);
        g.Wait(() => g.Block(fire.Offset(0, 1, 0)) == BlockIds.Air && Held().Id == ItemIds.Bucket, "löscht ein Feuer");
        Assert.True(g.Block(fire) == BlockIds.Log && g.Server.BlazeCountForTest == 0, "und zwar wirklich");
        g.Set((fire, BlockIds.Air));
        g.Set((floor.Offset(0, 1, 0), BlockIds.Stone));
        g.Hold(Barrels.Bucket(ItemIds.WaterLiquid, 4));
        g.Anna.UseBlock(floor, sneak: true);
        g.Anna.UseBlock(floor);
        g.Idle(400);
        Assert.True(Held() == Barrels.Bucket(ItemIds.WaterLiquid, 4), "wo kein Platz ist, bleibt er in der Hand und voll");
        g.Hold(IceVessels.Pack([ItemStack.Empty, S(ItemIds.IceLump, 3), ItemStack.Empty], 0));
        g.Set((floor.Offset(0, 1, 0), BlockIds.Air));
        g.Anna.UseBlock(floor);
        g.Wait(() => Held().Id == ItemIds.Bucket && g.Anna.Entities.Values.Any(e => e.ItemId == ItemIds.IceLump), "ohne Wasser fällt das Eis heraus");
        g.Hold(IceVessels.Pack([S(ItemIds.WaterLiquid, 2), S(ItemIds.IceLump, 3), ItemStack.Empty], 0));
        g.Anna.UseBlock(tub);
        g.Wait(() => Held().Id == ItemIds.Bucket && g.Server.IceVesselForTest(tub) is { Liters: 2, Lumps: 3 }, "Eimer mit Eis ins Fass");
    }

    [Test]
    public static void ItMeltsInTheBackpackOfAWarmPlayer()
    {
        using var g = new Game();
        g.Hold(S(ItemIds.IceLump, 10), 5);
        g.Hold(S(ItemIds.Snow, 10), 6);
        g.Hours(4);
        g.Wait(() => g.Anna.Inventory[5].Count == 8 && g.Anna.Inventory[6].Count <= 6, "bei 20 Grad zwei Klumpen und vier Schnee");
        g.Server.AirTemperatureForTest = -5;
        g.Idle(2500);
        var (ice, snow) = (g.Anna.Inventory[5], g.Anna.Inventory[6]);
        g.Hours(24);
        Assert.True(g.Anna.Inventory[5] == ice && g.Anna.Inventory[6] == snow, "bei Frost bleibt alles, wie es ist");
    }

    [Test]
    public static void ShovelingUncoversThePlantAndHackedIceIsWaterAgain()
    {
        using var g = new Game();
        int Had(ushort id) => Enumerable.Range(0, g.Anna.Inventory.Size).Sum(i => g.Anna.Inventory[i].Id == id ? g.Anna.Inventory[i].Count : 0);
        void Gather(ushort id, int count, string what) => g.Wait(() =>
        {
            // Dorthin gehen, wo etwas liegt, auch hinunter ins Loch: Aufgesammelt wird nur, wo man am Ende eines Takts steht
            if (g.Anna.Entities.Values.FirstOrDefault(e => e.ItemId == id) is { } lies) g.Anna.SendMove(lies.Position, 0, 0);
            return Had(id) >= count;
        }, what);
        g.Server.ClearInventoryForTest("Anna");
        g.Anna.SendMove(new Vec3d(g.Feet.X + 0.5, g.Feet.Y, g.Feet.Z + 0.5), 0, 0); // Blick nach Norden
        g.Server.AirTemperatureForTest = -5;
        g.Anna.SendChat("/wetter regen");
        g.Wait(() => g.Anna.Weather is { Snowing: true }, "es schneit");
        BlockPos At(int dx, int dy = 0) => g.Feet.Offset(dx, dy, -2);
        ushort ripe = Farming.Flax.RipeStage;
        g.Set([.. Enumerable.Range(-1, 3).Select(dx => (At(dx, -1), BlockIds.Grass)), (At(3, -1), BlockIds.Grass)]);
        g.Set((At(-1), BlockIds.TallGrass), (At(0), BlockIds.TallGrass), (At(3), ripe));
        g.Server.SettleSnowForTest(g.Feet, 4);
        g.Wait(() => new[] { -1, 0, 1, 3 }.All(dx => g.Block(At(dx)) == BlockIds.SnowLayer), "alles liegt unter Schnee");

        g.Anna.RequestBreak(At(0));
        g.Wait(() => g.Block(At(0)) == BlockIds.TallGrass, "das Gras kommt wieder hervor");
        g.Idle(500);
        Assert.Equal(0, Had(ItemIds.Snow), "von Hand kein Schnee");
        g.Server.SettleSnowForTest(g.Feet, 4);
        g.Wait(() => g.Block(At(0)) == BlockIds.SnowLayer, "wieder zugeschneit");
        g.Hold(S(ItemIds.FlintShovel));
        g.Anna.RequestBreak(At(0));
        g.Wait(() => g.Block(At(0)) == BlockIds.TallGrass, "das Gras steht auch nach dem Schaufeln");
        Gather(ItemIds.Snow, 1, "eine Handvoll Schnee");
        g.Anna.SendMove(new Vec3d(g.Feet.X + 0.5, g.Feet.Y, g.Feet.Z + 0.5), 0, 0);
        g.Server.SettleSnowForTest(g.Feet, 4);
        g.Wait(() => g.Block(At(0)) == BlockIds.SnowLayer, "noch einmal");
        g.Hold(S(ToolForms.Of(Metal.Copper, ToolForm.BroadShovel)));
        int before = Had(ItemIds.Snow);
        g.Anna.RequestBreak(At(0));
        g.Wait(() => g.Block(At(-1)) == BlockIds.TallGrass && g.Block(At(0)) == BlockIds.TallGrass && g.Block(At(1)) == BlockIds.Air, "die Breitschaufel räumt drei");
        Gather(ItemIds.Snow, before + 3, "dreimal Schnee");

        // Fällt der Boden weg, fällt auch, was der Schnee zugedeckt hatte
        g.Anna.RequestBreak(At(3, -1));
        g.Wait(() => g.Block(At(3)) == BlockIds.Air, "der Schnee fällt mit");
        // Wild gibt Flachs nur ein Viertel der Fasern, also manchmal keine; ein Samen ist immer dabei
        g.Wait(() => g.Anna.Entities.Values.Any(e => e.ItemId == ItemIds.FlaxSeeds) || Had(ItemIds.FlaxSeeds) > 0, "Flachs liegt da");

        // Eis: Klumpen, und das Loch ist wieder Wasser
        g.Set((At(1, -2), BlockIds.Water), (At(2, -2), BlockIds.Water), (At(1, -1), BlockIds.Ice), (At(2, -1), BlockIds.IceFloe));
        g.Server.SetSlotForTest("Anna", 0, ItemStack.Empty);
        g.Anna.RequestBreak(At(1, -1));
        g.Wait(() => BlockRegistry.IsStillWater(g.Block(At(1, -1))), "ein Loch voll Wasser");
        g.Anna.RequestBreak(At(2, -1));
        g.Wait(() => BlockRegistry.IsStillWater(g.Block(At(2, -1))), "die Scholle ist heraus");
        Gather(ItemIds.IceLump, IceItems.LumpsPerBlock + IceItems.LumpsPerFloe, "Eisklumpen von Hand");
        Assert.True(Had(ItemIds.IceLump) <= IceItems.LumpsPerBlock + IceItems.LumpsPerFloeMost, "nicht mehr als das");
    }

    [Test]
    public static void FoodKeepsLongerWhileThereIsIceAndTheTimeLeftIsTrue()
    {
        using var g = new Game();
        BlockPos chest = g.Feet.Offset(-2, 0, -2), plain = g.Feet.Offset(-4, 0, -2), cabinet = g.Feet.Offset(1, 0, -2), bare = g.Feet.Offset(3, 0, -2);
        g.Set((chest, BlockIds.IceChest), (plain, BlockIds.Chest), (cabinet, BlockIds.IceCabinet), (cabinet.Offset(0, 1, 0), BlockIds.IceCabinetTop), (bare, BlockIds.IceChest));
        double t = g.Climate(chest);
        Assert.True(t > 6, $"warm genug für die Probe ({t:0.0} Grad)");
        g.Put(chest, Icebox.ChestSlots, S(ItemIds.IceLump, 30));
        g.Put(cabinet, Icebox.CabinetSlots, S(ItemIds.IceLump, 30));
        foreach (var p in new[] { chest, plain, cabinet, bare }) g.Put(p, 0, S(ItemIds.RawMeat, 4));
        g.Wait(() => new[] { chest, plain, cabinet, bare }.All(p => Farming.IsStamped(g.Slots(p)[0])), "alles hat ein Datum");
        int Stamp(BlockPos p) => g.Slots(p)[0].Data;
        var before = new[] { chest, plain, cabinet, bare }.ToDictionary(p => p, Stamp);

        // Das Datum rückt um den Teil der Zeit nach hinten, den die Kälte spart
        const double hours = 30;
        g.Climate(chest); // die Temperatur für den Sprung festhalten
        foreach (var p in new[] { plain, cabinet, bare }) g.Climate(p);
        double each = Icebox.IceHours(ContainerKind.IceChest, ItemIds.IceLump, t), promised = Melting.Left(g.Slots(chest)[Icebox.ChestSlots]) * each;
        g.Hours(hours);
        double Rate(BlockPos p) => 1 - (Stamp(p) - before[p]) / (hours * 60);
        Assert.True(Near(Rate(plain), Farming.PerishRate(t), 0.06) && Near(Rate(bare), Rate(plain), 0.02), $"ohne Eis wie die Truhe ({Rate(bare):0.00}, {Rate(plain):0.00})");
        Assert.True(Near(Rate(chest), Icebox.Rate(ContainerKind.IceChest, t, true), 0.04), $"Eistruhe {Rate(chest):0.000}");
        Assert.True(Near(Rate(cabinet), Icebox.Rate(ContainerKind.IceCabinet, t, true), 0.04), $"Eisschrank {Rate(cabinet):0.000}");
        Assert.True(Near(30 - g.Ice(chest), hours / each, 0.4) && Near(30 - g.Ice(cabinet), hours / each / 2, 0.4), $"verbraucht: {30 - g.Ice(chest):0.0} und {30 - g.Ice(cabinet):0.0}");
        g.Wait(() => g.View(chest) is { Degrees: 5, Kind: Icebox.HasLumps } && g.View(cabinet) is { Degrees: 4 } && g.View(bare).Kind == 0, "alle sehen es");
        Assert.True(g.Server.FurnaceInfoForTest(chest)!.StartsWith("5 °C · Eis reicht noch") && g.Server.FurnaceInfoForTest(bare) == "Kein Eis", g.Server.FurnaceInfoForTest(chest)!);

        // Kurz vor der versprochenen Zeit liegt noch Eis darin, danach keines mehr
        double kept = Melting.Left(g.Slots(chest)[Icebox.ChestSlots]);
        Assert.True(Near(kept * each, promised - hours, promised * 0.02), $"bei derselben Wärme noch {kept * each:0} Stunden, versprochen waren {promised:0}");
        double left = kept * Icebox.IceHours(ContainerKind.IceChest, ItemIds.IceLump, g.Climate(chest)); // inzwischen ist anderes Wetter
        g.Hours(left * 0.93);
        Assert.True(g.Ice(chest) > 0, "kurz davor noch Eis");
        g.Climate(chest);
        g.Hours(left * 0.07 + 12);
        Assert.True(g.Ice(chest) == 0 && g.Server.IceboxForTest(chest) is { View: { Kind: 0 } }, "danach keines mehr");

        // Ein langer Sprung: Nur solange Eis da war, war es kühl
        double now = g.Climate(chest);
        each = Icebox.IceHours(ContainerKind.IceChest, ItemIds.IceLump, now);
        g.Put(chest, 0, S(ItemIds.Carrot, 4));
        g.Put(chest, Icebox.ChestSlots, S(ItemIds.IceLump, 2));
        g.Wait(() => Farming.IsStamped(g.Slots(chest)[0]), "Karotten mit Datum");
        int from = Stamp(chest);
        g.Climate(chest);
        g.Hours(8 * each);
        double mixed = 0.25 * Icebox.Rate(ContainerKind.IceChest, now, true) + 0.75 * Farming.PerishRate(now), got = 1 - (Stamp(chest) - from) / (8 * each * 60);
        Assert.True(Near(got, mixed, 0.05), $"ein Viertel der Zeit gekühlt: {got:0.000} statt {mixed:0.000}");
    }

    [Test]
    public static void AnnaSetsOpensAndBreaksTheIceCabinet()
    {
        using var g = new Game();
        g.Anna.SendMove(new Vec3d(g.Feet.X + 0.5, g.Feet.Y, g.Feet.Z + 0.5), 0, 0); // Blick nach Norden
        var at = g.Feet.Offset(0, 0, -2);
        g.Set((at.Offset(0, 1, 0), BlockIds.Stone));
        g.Hold(S(BlockIds.IceCabinet));
        g.Anna.RequestPlace(at);
        g.Idle(600);
        Assert.True(g.Block(at) == BlockIds.Air && g.Anna.Inventory[0].Count == 1, "kein Platz für die obere Hälfte");
        g.Set((at.Offset(0, 1, 0), BlockIds.Air));
        g.Anna.RequestPlace(at);
        g.Wait(() => Icebox.IsPair(g.Block(at), g.Block(at.Offset(0, 1, 0))), "beide Hälften stehen");
        g.Server.SetSlotForTest("Anna", 0, ItemStack.Empty);
        Luggage.Wear(g.Server, g.Anna, g.Pump);
        g.Server.SetSlotForTest("Anna", Inventory.FirstContent, S(ItemIds.Snow, 20));
        g.Server.SetSlotForTest("Anna", Inventory.FirstContent + 1, S(ItemIds.Bread, 2));
        g.Wait(() => g.Anna.Inventory[Inventory.FirstContent + 1].Id == ItemIds.Bread, "im Rucksack");
        g.Anna.UseBlock(at.Offset(0, 1, 0)); // die obere Hälfte öffnet denselben Schrank
        g.Wait(() => g.Anna.Container is { Kind: ContainerKind.IceCabinet } c && c.Pos == at, "Fenster offen");
        g.Anna.ClickSlot(SlotArea.Inventory, Inventory.FirstContent, 2);
        g.Anna.ClickSlot(SlotArea.Inventory, Inventory.FirstContent + 1, 2);
        g.Wait(() => g.Slots(at)[Icebox.CabinetSlots].Id == ItemIds.Snow && g.Slots(at)[0].Id == ItemIds.Bread, "Umschalt-Klick: Schnee ins Eisfach, Brot in die Felder");
        g.Wait(() => g.View(at) is { Open: true, Kind: Icebox.HasSnow } && g.Anna.Displays[at].Length == 2, "die Türen stehen offen, man sieht hinein");
        g.Anna.CloseInventory();
        g.Wait(() => g.View(at) is { Open: false, Kind: Icebox.HasSnow } && g.Anna.Displays[at].Length == 1, "wieder zu");
        g.Anna.RequestBreak(at.Offset(0, 1, 0));
        g.Wait(() => g.Block(at) == BlockIds.Air && g.Block(at.Offset(0, 1, 0)) == BlockIds.Air, "beide Hälften weg, von Hand");
        int Had(ushort id) => Enumerable.Range(0, g.Anna.Inventory.Size).Sum(i => g.Anna.Inventory[i].Id == id ? g.Anna.Inventory[i].Count : 0);
        g.Wait(() =>
        {
            g.Anna.SendMove(new Vec3d(at.X + 0.5, at.Y, at.Z + 0.5), 0, 0);
            return Had(BlockIds.IceCabinet) == 1 && Had(ItemIds.Bread) == 2 && Had(ItemIds.Snow) >= 18;
        }, "ein Schrank und sein Inhalt liegen da");
        g.Idle(500);
        Assert.Equal(1, Had(BlockIds.IceCabinet), "nicht zwei");
    }

    [Test]
    public static void StorageHopperAndGrabberKnowTheIceCompartment()
    {
        using var g = new Game();
        BlockPos chest = g.Feet.Offset(-2, 0, -2), terminal = g.Feet.Offset(-1, 0, -2), box = g.Feet.Offset(0, 0, -2), fridge = g.Feet.Offset(-1, 1, -2);
        g.Set((chest, BlockIds.Chest), (terminal, BlockIds.Terminal1), (box, BlockIds.IceChest));
        Luggage.Wear(g.Server, g.Anna, g.Pump);
        void Store(params ItemStack[] stacks)
        {
            for (int i = 0; i < stacks.Length; i++) g.Server.SetSlotForTest("Anna", Inventory.FirstContent + i, stacks[i]);
            g.Wait(() => g.Anna.Inventory[Inventory.FirstContent - 1 + stacks.Length].Id == stacks[^1].Id, "im Rucksack");
            g.Anna.UseBlock(terminal);
            g.Wait(() => g.Anna.Terminal is not null, "Lagerzugriff offen");
            g.Anna.TerminalStoreAll();
            g.Wait(() => Enumerable.Range(Inventory.FirstContent, stacks.Length).All(i => g.Anna.Inventory[i].IsEmpty), "eingelagert");
        }
        Store(S(ItemIds.RawMeat, 5), S(ItemIds.Flint, 5));
        Assert.True(g.In(chest, ItemIds.RawMeat) == 5 && g.In(chest, ItemIds.Flint) == 5 && g.In(box, ItemIds.RawMeat) == 0, "ohne Eis kein kühler Platz");
        Store(S(ItemIds.IceLump, 20), S(ItemIds.IceLump, 20));
        Assert.True(g.Slots(box)[Icebox.ChestSlots] is { Id: ItemIds.IceLump, Count: 32 } && g.In(chest, ItemIds.IceLump) == 8, "Eis zuerst ins Eisfach, der Rest in die Truhe");
        g.Wait(() => g.Anna.Terminal is { } t && t.Entries.Where(e => e.ItemId == ItemIds.IceLump).Sum(e => e.Count) == 8, "das Lager zählt nur, was nicht kühlt");
        Store(S(ItemIds.Berries, 6), S(ItemIds.Flint, 2));
        Assert.True(g.In(box, ItemIds.Berries) == 6 && g.In(box, ItemIds.Flint) == 0, "mit Eis kommt Verderbliches hinein, Feuerstein nicht");
        g.Set((fridge, BlockIds.Fridge));
        Store(S(ItemIds.Carrot, 3), S(ItemIds.Flint, 1));
        Assert.True(g.In(fridge, ItemIds.Carrot) == 3, "der Kühlschrank geht vor");
        g.Anna.CloseInventory();

        var hopper = box.Offset(0, 1, 0);
        g.Set((hopper, BlockIds.Hopper));
        g.Server.PutInContainerForTest(box, Icebox.ChestSlots, ItemStack.Empty);
        g.Put(hopper, 0, S(ItemIds.Snow, 3));
        g.Put(hopper, 1, S(ItemIds.Bread, 2));
        g.Wait(() => g.Slots(box)[Icebox.ChestSlots] is { Id: ItemIds.Snow } && g.In(hopper, ItemIds.Snow) == 0 && g.In(box, ItemIds.Bread) == 2, "der Trichter füllt Eisfach und Felder");
    }

    [Test]
    public static void TheIceChestIsSaved()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos at;
            int data;
            using (var g = new Game(dir))
            {
                at = g.Feet.Offset(0, 0, -2);
                g.Set((at, BlockIds.IceChest));
                g.Put(at, Icebox.ChestSlots, Melting.After(S(ItemIds.IceLump, 9), 0.5));
                g.Put(at, 3, S(ItemIds.RawMeat, 2));
                g.Idle(300);
                data = g.Slots(at)[Icebox.ChestSlots].Data;
            }
            using (var g = new Game(dir))
            {
                g.Wait(() => g.Block(at) == BlockIds.IceChest && g.Slots(at).Length == Icebox.ChestSlots + 1, "steht nach dem Laden");
                var ice = g.Slots(at)[Icebox.ChestSlots];
                Assert.True(ice.Count == 9 && ice.Data >= data && ice.Data < data + Melting.Whole / 100 && g.Slots(at)[3].Id == ItemIds.RawMeat, $"das Eis ist so weit geschmolzen wie vorher ({ice})");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }
}

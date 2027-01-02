using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Stage = Selfcraft.Core.Content.SoapWorks.Stage;

namespace Selfcraft.Tests;

/// <summary>Paket Dyeing: Lauge, Seife sieden, gießen, schneiden, reifen, und was das Waschen nützt.</summary>
public static class SoapTests
{
    [Test]
    public static void LyeComesFromAshAndSoda()
    {
        foreach (ushort ash in new[] { ItemIds.WoodAsh, ItemIds.Potash, DyeingIds.Soda })
            Assert.Equal(DyeingIds.Lye, Barrels.For(ItemIds.WaterLiquid, ash)?.OutLiquid, $"{ItemRegistry.Get(ash).Name} im Wasserfass");
        Assert.Equal(DyeingIds.Lye, Barrels.LiquidIn(DyeingIds.BucketLye), "Lauge im Eimer");
        Assert.Equal(DyeingIds.Soda, Cooking.Single(ItemIds.DriedKelp).Output, "Soda aus Seetang");
    }

    [Test]
    public static void SoapIsBoiledPouredCutAndRipened()
    {
        using var rig = DyeingTests.OnFloor();
        var kettle = rig.At(1, 1, 0);
        var mould = rig.At(1, 0, 1);
        rig.Build([(rig.At(1, 0, 0), BlockIds.CampfireLit), (kettle, DyeingIds.Kettle), (mould, DyeingIds.Mould)]);
        MouldView Mould() => DyeWorks.Mould(rig.Client.Displays.GetValueOrDefault(mould));
        rig.UseDye(kettle, DyeingTests.Full(DyeingIds.Lye));
        rig.Sees(() => rig.Kettle(kettle).State.Brew == KettleBrew.Lye, "Lauge");
        rig.UseDye(kettle, DyeingTests.S(ItemIds.Tallow, 8));
        rig.Sees(() => rig.Kettle(kettle).Matter.Count == DyeKettle.FatPerKettle && rig.Client.Inventory[0].Count == 8 - DyeKettle.FatPerKettle, "Talg, nur so viel wie nötig");
        rig.UseDye(kettle, DyeingTests.S(ItemIds.HerbLavender, 2));
        rig.Sees(() => rig.Kettle(kettle).State.Scent == 1, "Lavendel");
        rig.Server.DyeingForTest(kettle, c => c.Temperature = 97);
        rig.Server.AdvanceDyeingForTest(kettle, DyeKettle.SoapSeconds + 2);
        rig.Sees(() => rig.Kettle(kettle).State.Brew == KettleBrew.Soap, "gesotten");
        rig.UseDye(kettle, DyeingTests.S(ItemIds.Bucket));
        rig.Sees(() => rig.Client.Inventory[0] is { Id: DyeingIds.BucketSoap, Extra: 1 }, "Seifenmasse mit Duft im Eimer");
        rig.Client.UseBlock(mould);
        rig.Sees(() => Mould() is { Stage: Stage.Poured, Scent: 1 }, "gegossen");
        rig.Server.AdvanceDyeingForTest(mould, 0, SoapWorks.SetHours + 0.1);
        rig.Sees(() => Mould().Stage == Stage.Firm, "fest");
        rig.UseDye(mould, DyeingTests.S(ItemIds.FlintKnife));
        rig.Sees(() => Mould() is { Stage: Stage.Cut, Bars: SoapWorks.Bars }, "geschnitten");
        rig.Server.AdvanceDyeingForTest(mould, 0, SoapWorks.RipeHours + 0.1);
        rig.Sees(() => Mould().Stage == Stage.Ripe, "gereift");
        rig.UseDye(mould, ItemStack.Empty);
        rig.Sees(() => rig.Client.Inventory.CountOf(DyeingIds.Soap + 1) == SoapWorks.Bars, "acht Lavendelseifen");
    }

    [Test]
    public static void FreshSoapAlsoRipensOnTheDryRack()
    {
        for (int s = 0; s < DyeingIds.Scents; s++)
            Assert.True(Larder.DryJobFor((ushort)(DyeingIds.FreshSoap + s)) is { } job && job.Dried == DyeingIds.Soap + s && job.Hours == SoapWorks.RipeHours, $"Duft {s}");
    }

    [Test]
    public static void WashedClothTakesAnotherStep()
    {
        using var rig = DyeingTests.OnFloor();
        var at = rig.At(1, 1, 0);
        rig.Build([(rig.At(1, 0, 0), BlockIds.CampfireLit), (at, DyeingIds.Kettle)]);
        rig.UseDye(at, DyeingTests.Full(ItemIds.WaterLiquid));
        rig.Sees(() => rig.Kettle(at).State.Liters == 10, "Wasser");
        rig.UseDye(at, DyeingTests.S(DyeingIds.FreshSoap));
        rig.Hears("reifen");
        rig.UseDye(at, DyeingTests.S(DyeingIds.Soap));
        rig.Sees(() => rig.Kettle(at).State.Brew == KettleBrew.Suds && rig.Client.Inventory[0].Id == DyeingIds.Soap && rig.Client.Inventory[0].Data > 0, "Seifenlauge, das Stück nutzt sich ab");
        rig.UseDye(at, DyeingTests.S(ItemIds.Linen, 4));
        rig.Sees(() => rig.Kettle(at).Goods.Count == 4, "eingelegt");
        rig.Server.DyeingForTest(at, c => c.Temperature = 80);
        rig.Server.AdvanceDyeingForTest(at, DyeKettle.WashSeconds + 1);
        var clean = rig.TakesOut(at, s => s.Id == ItemIds.Linen, "heraus");
        Assert.True(DyeGoods.IsClean(clean) && DyeGoods.WetOf(clean) == DyeGoods.Soaked, "gewaschen und nass");
    }

    [Test]
    public static void WashingIsAComfortAndNeverAPenalty()
    {
        var plain = new Vitals(new WorldSettings { HarshWinters = false });
        var input = new VitalsInput(0, false, 15);
        double hunger = plain.HungerModifier(input), healing = plain.HealingModifier(input);
        plain.Washed = (float)SoapWorks.FreshHours;
        Assert.Equal(hunger * SoapWorks.FreshHunger, plain.HungerModifier(input), "gewaschen zehrt man weniger");
        Assert.Equal(healing * SoapWorks.FreshHealing, plain.HealingModifier(input), "und heilt schneller");
        plain.Tick(1, input with { HoursPerSecond = 100 }, []);
        Assert.Equal((0f, hunger), (plain.Washed, plain.HungerModifier(input)), "danach ist alles wie vorher");
        var data = new MemoryStream();
        var msg = new PlayerStatsMsg(10, 15, 900, [1, 2, 3, 4, 5], 1, 1, 12, Washed: 7);
        using (var w = new BinaryWriter(data, System.Text.Encoding.UTF8, true)) msg.Write(w);
        data.Position = 0;
        Assert.Equal(7f, PlayerStatsMsg.Read(new BinaryReader(data)).Washed, "über das Netz");
    }

    [Test]
    public static void SoapWashesAtTheWater()
    {
        using var rig = DyeingTests.OnFloor();
        rig.Hold(DyeingTests.S(DyeingIds.Soap));
        rig.Client.SendContent(new SoapMsg(rig.At(1, -1, 0)));
        rig.Hears("braucht es Wasser");
        rig.Build([(rig.At(1, -1, 0), BlockIds.Water)]);
        rig.Client.SendContent(new SoapMsg(rig.At(1, -1, 0)));
        rig.Sees(() => rig.Server.WashedForTest("Anna") > SoapWorks.FreshHours - 0.5, "frisch gewaschen");
        rig.Sees(() => rig.Client.Inventory[0].Data == 1, "einmal abgenutzt");
        rig.Client.SendContent(new SoapMsg(rig.At(1, -1, 0)));
        rig.Hears("schon sauber");
        Assert.Equal(1, rig.Client.Inventory[0].Data, "zweimal hintereinander kostet nichts");
    }
}

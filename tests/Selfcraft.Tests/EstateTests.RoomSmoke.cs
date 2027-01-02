using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Rauch im geschlossenen Raum (<see cref="RoomSmoke"/>): Er sinkt von der Decke, und wer ihn atmet, dem geht die Luft aus.</summary>
public static partial class EstateTests
{
    [Test]
    public static void SmokeFillsRoomsFromTheCeiling()
    {
        // eine Kammer mit Giebel: oben eine Reihe, darunter zwei volle Lagen
        var cells = new List<BlockPos>();
        for (int x = 0; x < 3; x++)
        for (int z = 0; z < 3; z++)
        for (int y = 0; y < 3; y++)
            if (y < 2 || z == 1) cells.Add(new BlockPos(x, 100 + y, z));
        var (top, levels) = RoomSmoke.LevelsOf(cells);
        Assert.True(top == 102 && levels.SequenceEqual([3, 9, 9]), $"{top}: {string.Join(", ", levels)}");
        double At(double smoke) => RoomSmoke.Bottom(top, levels, smoke);
        Assert.True(At(0) == 103 && At(1.5) == 102.5 && At(3) == 102 && At(7.5) == 101.5 && At(21) == 100 && At(50) == 100, "erst der Giebel, dann Lage für Lage bis zum Boden");

        // Stube 5 × 3 × 5 mit einer Feuerstelle: Nach ein paar Minuten steht man im Rauch, durch einen Schornstein nie
        double head = RoomSmoke.SecondsTo(PlayerBody.EyeHeight, 25, 3, RoomSmoke.HearthRate, 0);
        Assert.True(head is > 100 and < 300, $"eine Feuerstelle braucht {head:0} s bis auf Kopfhöhe");
        Assert.True(double.IsPositiveInfinity(RoomSmoke.SecondsTo(PlayerBody.EyeHeight, 25, 3, RoomSmoke.HearthRate, 1)), "ein Schornstein reicht für eine Feuerstelle");
        Assert.True(RoomSmoke.SecondsTo(PlayerBody.EyeHeight, 25, 3, RoomSmoke.KilnRate, 1) > 2 * RoomSmoke.SecondsTo(PlayerBody.EyeHeight, 25, 3, RoomSmoke.KilnRate, 0), "einem Schmelzofen hilft er nur");
        Assert.True(System.Math.Abs(RoomSmoke.After(0, RoomSmoke.HearthRate, 0, 75, head) - (3 - PlayerBody.EyeHeight) * 25) < 0.01, "beide Rechnungen passen zusammen");

        // in Schritten gerechnet kommt dasselbe heraus wie auf einmal
        double steps = 0;
        for (int i = 0; i < 100; i++) steps = RoomSmoke.After(steps, 0.3, 0, 75, 1);
        Assert.True(System.Math.Abs(steps - RoomSmoke.After(0, 0.3, 0, 75, 100)) < 1e-9, "Schritte");
        Assert.True(RoomSmoke.After(0, 5, 0, 27, 1000) == 27 && RoomSmoke.After(20, 0, 0, 27, 2000) == 0, "voll ist voll, und ohne Feuer verzieht er sich ganz");
    }

    [Test]
    public static void TorchesHardlySmoke()
    {
        Assert.Equal(0.0, RoomSmoke.After(0, 2 * RoomSmoke.TorchRate, 0, 4, 1e6), "zwei Fackeln schaden auch im kleinsten Loch nie");
        double chamber = RoomSmoke.SecondsTo(PlayerBody.EyeHeight, 9, 3, 6 * RoomSmoke.TorchRate, 0);
        Assert.True(chamber is > 120 and < 1200, $"sechs Fackeln in einer Kammer 3 × 3 schon ({chamber:0} s)");
        Assert.True(double.IsPositiveInfinity(RoomSmoke.SecondsTo(PlayerBody.EyeHeight, 25, 3, 6 * RoomSmoke.TorchRate, 0)), "in der Stube nicht");

        foreach (ushort id in new[] { BlockIds.Torch, BlockIds.TorchWall, TorchHolders.Make(TorchHolders.Kinds[0], HolderState.Lit, 1) })
            Assert.Equal(RoomSmoke.TorchRate, RoomSmoke.Rate(id), BlockRegistry.Get(id).Name);
        foreach (ushort id in new[] { BlockIds.TorchUnlit, BlockIds.TorchBurnedOut, BlockIds.Campfire, BlockIds.Air, BlockIds.Granite, BlockIds.SmokePan })
            Assert.Equal(0.0, RoomSmoke.Rate(id), BlockRegistry.Get(id).Name);
        Assert.Equal(RoomSmoke.BoilerRate, Enumerable.Sum([false, true], rear => RoomSmoke.Rate(Steam.Boiler(1, rear, true))), "der Kessel raucht einmal, nicht je Hälfte");
        // Was mit offener Flamme oder Kohle heizt, raucht auch; Strom und Dampf nicht
        for (int i = 1; i < BlockRegistry.Count; i++)
        {
            ushort id = (ushort)i;
            if (!RoomHeat.IsHeater(id) || Steam.IsBoilerFront(id)) continue; // beim Kessel sitzt das Rohr auf der hinteren Hälfte
            if (Selfcraft.Core.Content.KilnIds.IsFurnace(id)) // der Glasmacherofen heizt unten und raucht oben, aber nur einmal
            {
                var half = Selfcraft.Core.Content.KilnIds.Of(id);
                ushort top = Selfcraft.Core.Content.KilnIds.Make(half.Kind.Part, 1, half.Facing);
                Assert.True(half.Row == 0 && !RoomSmoke.IsSmoky(id) && RoomSmoke.IsSmoky(top) && !RoomHeat.IsHeater(top), $"{BlockRegistry.Get(id).Name} ({id}): der Abzug sitzt oben");
                continue;
            }
            if (Selfcraft.Core.Content.Modes.ModeBlocks.IsGeothermalHeat(id)) continue; // Lava und heiße Quellen heizen ohne Rauch
            bool warmTile = Selfcraft.Core.Content.HearthIds.IsMass(id) && !Selfcraft.Core.Content.HearthIds.IsFirebox(id); // Ofenbank und Aufsatz geben nur Wärme ab, es raucht der Feuerraum
            Assert.True(RoomSmoke.IsSmoky(id) == !(Stoves.Of(id) is { HasFire: false } || Selfcraft.Core.Content.VariantIds.IsFanHeater(id) || warmTile), $"{BlockRegistry.Get(id).Name} ({id}) heizt: raucht es?");
        }
    }

    [Test]
    public static void SmokeStealsTheBreath()
    {
        var v = new Vitals(new WorldSettings());
        var smoke = new VitalsInput(0, false, 15, InSmoke: true);
        var damage = new List<(float Amount, DamageCause Cause)>();
        double seconds = 0;
        while (v.Air > 0 && seconds < 200) { v.Tick(0.05, smoke, damage); seconds += 0.05; }
        Assert.True(System.Math.Abs(seconds - v.MaxAir) < 0.2 && damage.Count == 0, $"so lange wie beim Tauchen: {seconds:0.0} s");
        for (int i = 0; i < 60; i++) v.Tick(0.05, smoke, damage);
        Assert.True(damage.Count is 2 or 3 && damage.All(d => d.Cause == DamageCause.Smoke), $"danach jede Sekunde Schaden ({damage.Count})");
        Assert.True(Vitals.CauseText(DamageCause.Smoke).Contains("Rauch"), "Todesmeldung");
        float low = v.Air;
        for (int i = 0; i < 20; i++) v.Tick(0.05, new VitalsInput(0, false, 15), damage);
        Assert.True(v.Air > low + 3, "an der frischen Luft holt man schnell wieder auf");

        var msg = new PlayerStatsMsg(10, 15, 900, [1, 2, 3, 4, 5], 12, 40, 20, 37, 20, Smoke: 131.5f);
        Assert.True(Protocol.Decode(Protocol.Encode(msg).AsSpan(4)) is PlayerStatsMsg back && back.Smoke == 131.5f && back.Equals(msg) && !back.Equals(msg with { Smoke = 0 }), "kommt heil an");
    }

    [Test]
    public static void ACampfireSmokesOutAClosedRoom()
    {
        using var g = new Game(fireSpeed: 10); // Feuer und Rauch im Zeitraffer
        var o = g.At.Offset(0, 1, 2);
        BlockPos fire = o, middle = o.Offset(2, 1, 2), door = o.Offset(2, 0, 5);
        void Door(bool open) => g.Build((door, Doors.Make(BlockIds.WoodDoor, 2, open, false)), (door.Offset(0, 1, 0), Doors.Make(BlockIds.WoodDoor, 2, open, true)));
        g.Build([.. Hall(o, 5, 3, 5, BlockIds.Planks, BlockIds.Planks), (fire, BlockIds.Campfire), (o.Offset(4, 0, 0), BlockIds.Torch), (o.Offset(0, 0, 4), BlockIds.Torch)]);
        Door(false);
        g.Stand(o.Offset(3, 0, 3));
        (double Smoke, double Bottom, int Flues, int Smokers) Room() => g.Server.RoomSmokeForTest(middle) ?? (-1, 0, 0, 0);
        (bool InSmoke, float Air) Breath() => g.Server.BreathForTest("Anna")!.Value;
        int coughs = 0;
        void Listen(int ticks, Func<bool>? until = null)
        {
            long end = g.Server.TickForTest + ticks;
            while (g.Server.TickForTest < end && until?.Invoke() != true)
            {
                g.Anna.Poll(m => { if (m is ClientEvent.SoundPlayed { Sound: Sound.Cough }) coughs++; });
                Thread.Sleep(5);
            }
        }

        // zwei Fackeln, das Feuer noch aus: kein Rauch
        g.Ticks(60);
        Assert.True(Room() is { Smoke: 0, Smokers: 2 } && g.Anna.Stats is { Smoke: 0 }, $"nur Fackeln: {Room()}");
        double full = Breath().Air;

        g.Put(fire, ContainerRules.FuelSlot, ItemIds.Charcoal, 64);
        g.Server.LightForTest(fire);
        Assert.True(g.Within(100, () => g.Anna.Stats is { Smoke: > 0 }), "der Rauch ist zu sehen");
        var early = Room();
        Assert.True(early.Smokers == 3 && early.Bottom < o.Y + 3 && early.Bottom > o.Y + PlayerBody.EyeHeight && !Breath().InSmoke, $"erst hängt er an der Decke: {early}");
        double want = RoomSmoke.SecondsTo(PlayerBody.EyeHeight, 25, 3, RoomSmoke.HearthRate + 2 * RoomSmoke.TorchRate, 0) / 10;
        long lit = g.Server.TickForTest;
        Assert.True(g.Within((int)(want * 20 * 1.5) + 40, () => Breath().InSmoke), $"nach {want:0} s auf Kopfhöhe, hier {Room()}");
        double took = (g.Server.TickForTest - lit) / 20.0;
        Assert.True(took > want * 0.6, $"nicht auf einen Schlag: {took:0.0} s von {want:0.0} s");

        Listen(200);
        Assert.True(Breath().Air < full - 5 && coughs is >= 1 and <= 4, $"die Luft geht aus ({Breath().Air:0.0} von {full:0.0} s), man hustet ({coughs})");
        Assert.True(g.Anna.Stats is { } st && st.Air < st.MaxAir - 3 && System.Math.Abs(st.Smoke - Room().Bottom) < 0.3, "der Spieler sieht es an der Anzeige");

        // Tür auf: Der Rauch ist weg, man atmet auf
        Door(true);
        Assert.True(g.Within(20 * 12, () => !Breath().InSmoke && g.Anna.Stats is { Smoke: 0 }), $"Tür offen: {Room()}");
        Assert.True(g.Within(400, () => Breath().Air == full), "wieder bei Atem");

        // Tür zu, Raum voller Rauch, Feuer aus: Er verzieht sich nach und nach
        Door(false);
        g.Build((fire, BlockIds.Air));
        Assert.True(g.Within(20 * 12, () => Room().Smoke >= 0), "wieder ein Raum");
        g.Server.SetRoomSmokeForTest(middle, 60);
        Assert.True(g.Within(60, () => Breath().InSmoke), "voller Rauch");
        Assert.True(g.Within(20 * 60, () => !Breath().InSmoke), $"ohne Feuer hebt er sich wieder: {Room()}");
    }

    /// <summary>Wozu das alles da ist: ein Feuer im geschlossenen Raum, das wärmt und nicht erstickt.</summary>
    [Test]
    public static void AChimneyLetsTheSmokeOutAndKeepsTheWarmth()
    {
        using var g = new Game(fireSpeed: 10);
        g.Server.AirTemperatureForTest = -10;
        var o = g.At.Offset(0, 1, 2);
        BlockPos under = o.Offset(1, 0, 1), aside = o.Offset(4, 0, 4), middle = o.Offset(2, 1, 2), hole = under.Offset(0, 3, 0), top = hole.Offset(0, 1, 0);
        // Loch im Dach, darum ein Kranz aus Steinen: zwei Blöcke Schacht
        g.Build([.. Hall(o, 5, 3, 5, BlockIds.Planks, BlockIds.Planks), (hole, BlockIds.Air), (under, BlockIds.Campfire),
            (top.Offset(1, 0, 0), BlockIds.Granite), (top.Offset(-1, 0, 0), BlockIds.Granite), (top.Offset(0, 0, 1), BlockIds.Granite), (top.Offset(0, 0, -1), BlockIds.Granite)]);
        g.Stand(o.Offset(3, 0, 1));
        (double Smoke, double Bottom, int Flues, int Smokers) Room() => g.Server.RoomSmokeForTest(middle) ?? (-1, 0, 0, 0);
        double Air() => g.Server.ClimateAtForTest(middle).Plant;
        void Burn(BlockPos fire)
        {
            g.Put(fire, ContainerRules.FuelSlot, ItemIds.Charcoal, 64);
            g.Server.LightForTest(fire);
            Assert.True(g.Within(60, () => g.Block(fire) == BlockIds.CampfireLit), "brennt");
        }

        Burn(under);
        double want = Thermal.FireMax; // eine kleine Hütte heizt das Feuer bis an seine Grenze
        Assert.True(g.Within(20 * 40, () => System.Math.Abs(Air() - want) < 0.2), $"es wird warm: {Air():0.0} von {want:0.0} °C");
        g.Ticks(20 * 20); // über drei Minuten Feuer
        Assert.True(Room() is { Smoke: 0, Flues: 1, Smokers: 0 }, $"der Rauch zieht genau nach oben ab: {Room()}");
        Assert.True(g.Server.BreathForTest("Anna") is { InSmoke: false } b && g.Anna.Stats is { } st && b.Air == st.MaxAir, "man atmet frei");

        // das Feuer steht woanders im Raum: Der Schornstein schafft auch das
        g.Build((under, BlockIds.Air), (aside, BlockIds.Campfire));
        Burn(aside);
        Assert.True(g.Within(20 * 12, () => Room().Smokers == 1), $"bemerkt: {Room()}");
        g.Ticks(20 * 15);
        Assert.True(Room() is { Smoke: 0, Flues: 1 }, $"eine Feuerstelle schafft er auch von der Seite: {Room()}");

        // zugesetzt: Der Raum läuft voll. Wieder offen: Er leert sich
        g.Build((top, BlockIds.Granite));
        Assert.True(g.Within(20 * 30, () => Room() is { Flues: 0, Smoke: > 5 }), $"ohne Zug sammelt sich der Rauch: {Room()}");
        double thick = Room().Smoke;
        g.Build((top, BlockIds.Air));
        Assert.True(g.Within(20 * 12, () => Room().Flues == 1), "der Zug ist wieder frei");
        thick = System.Math.Max(thick, Room().Smoke);
        g.Ticks(20 * 8);
        Assert.True(Room().Smoke < thick - 3, $"und der Rauch zieht ab: {thick:0.0} → {Room().Smoke:0.0}");
    }

    [Test]
    public static void SmokeWakesTheSleeper()
    {
        using var g = new Game();
        var o = g.At.Offset(0, 1, 2);
        BlockPos middle = o.Offset(2, 1, 2), bed = o.Offset(1, 0, 1);
        g.Build([.. Hall(o, 5, 3, 5, BlockIds.Planks, BlockIds.Planks), (bed, Facings.Make(BlockIds.StrawBed, 0)), (Sleeping.Partner(bed, Facings.Make(BlockIds.StrawBed, 0))!.Value.Pos, Facings.Make(BlockIds.StrawBedHead, 0))]);
        g.Stand(o.Offset(3, 0, 3));
        g.Anna.SendChat("/zeit 22");
        g.Ticks(20);
        g.Anna.UseBlock(bed);
        Assert.True(g.Within(200, () => g.Server.IsSleepingForTest("Anna")), "schläft");
        g.Server.SetRoomSmokeForTest(middle, 40); // hängt auf 1,4 Blöcken: über dem Bett ist noch Luft
        g.Ticks(50);
        Assert.True(g.Server.IsSleepingForTest("Anna"), "im Liegen ist man unter dem Rauch");
        g.Server.SetRoomSmokeForTest(middle, 70);
        Assert.True(g.Within(80, () => !g.Server.IsSleepingForTest("Anna")), "dann weckt der Rauch");
    }
}

using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Steinzeit: Fleisch und Fisch am Gestell trocknen. Es geht ohne Feuer, dafür hängt es am Wetter.</summary>
public static class DryingTests
{
    private static string Name(ushort id) => ItemRegistry.Get(id).Name;

    // ---------------- Regeln ----------------

    [Test]
    public static void RackIsMadeByHandFromStoneAgeThings()
    {
        // Was es ohne Metall, Leder und Werkbank gibt: Stöcke liegen im Wald, der Zwirn kommt aus wildem Flachs
        ushort[] gathered = [ItemIds.Stick, ItemIds.FlaxFibers];
        void ByHand(ushort id, int depth)
        {
            if (gathered.Contains(id)) return;
            Assert.True(depth < 4, $"{Name(id)}: nicht aus Gesammeltem zu machen");
            var ways = Recipes.All.Where(r => r.Output.Id == id).ToList();
            Assert.True(ways.Any(r => r.Tool == ToolKind.None), $"{Name(id)}: braucht ein Werkzeug oder hat kein Rezept");
            foreach (ushort input in ways.First(r => r.Tool == ToolKind.None).Inputs.Distinct()) ByHand(input, depth + 1);
        }
        ByHand(BlockIds.DryRack, 0);
        Assert.Equal(1, Recipes.All.Count(r => r.Output.Id == BlockIds.DryRack), "ein Rezept");
        Assert.True(!BlockRegistry.Get(BlockIds.DryRack).NeedsTool, "ohne Werkzeug wieder abzubauen");
    }

    [Test]
    public static void DriedKeepsLongerThanFriedButShorterThanSmoked()
    {
        static double Days(ushort id) => Farming.ShelfLifeDays(id);
        void Rising(params ushort[] ids)
        {
            for (int i = 1; i < ids.Length; i++)
                Assert.True(Days(ids[i]) > Days(ids[i - 1]) * 1.2, $"{Name(ids[i])} ({Days(ids[i]):0.#} Tage) hält klar länger als {Name(ids[i - 1])} ({Days(ids[i - 1]):0.#})");
        }
        Rising(ItemIds.RawMeat, ItemIds.CookedMeat, ItemIds.DriedMeat, ItemIds.SmokedMeat);
        Rising(ItemIds.RawPoultry, ItemIds.CookedPoultry, ItemIds.DriedMeat, ItemIds.SmokedPoultry);
        Rising(ItemIds.RawFillet, ItemIds.FriedFillet, ItemIds.DriedFish, ItemIds.SmokedFish);
        Assert.Equal(Days(ItemIds.SmokedFish), Days(ItemIds.CuredFish), "Räucherfisch hält wie Pökelfisch (Vintage Story)");
        Assert.Equal(Days(ItemIds.SmokedMeat), Days(ItemIds.CuredMeat), "Räucherfleisch wie Pökelfleisch");
        static float Fills(ushort id) => ItemRegistry.Get(id).Food!.Satiety;
        Assert.True(Fills(ItemIds.RawMeat) < Fills(ItemIds.DriedMeat) && Fills(ItemIds.DriedMeat) < Fills(ItemIds.CookedMeat), "sättigt etwas weniger als gebraten");
        Assert.True(Fills(ItemIds.RawFillet) < Fills(ItemIds.DriedFish) && Fills(ItemIds.DriedFish) < Fills(ItemIds.FriedFillet), "auch der Fisch");
        foreach (var job in Larder.DryJobs)
            Assert.True((Larder.JobFor(job.Raw) is not { } smoke || job.Hours > smoke.Hours) && Larder.DryJobFor(job.Dried) is null && Larder.JobFor(job.Dried) is null, $"{Name(job.Raw)}: dauert länger als Räuchern, und Getrocknetes hängt man nicht noch einmal auf");
        foreach (var fish in Fishes.All)
            Assert.True(Larder.DryJobFor(fish.Item) is { Dried: ItemIds.DriedFish } && Larder.DryLimit(fish.Item) == 1 && Larder.Dried(new ItemStack(fish.Item, 1)).Count >= 1, fish.Name + ": ein ganzer Fisch je Platz");
    }

    [Test]
    public static void WarmDryMovingAirIsFastest()
    {
        double At(double t, SmokeSpace space = SmokeSpace.Open, double rain = 0) => Larder.DryRate(space, t, rain);
        Assert.Equal(1d, At(Larder.DryTemperature), "gutes Wetter");
        Assert.True(System.Math.Abs(At(0) - 0.5) < 0.01 && System.Math.Abs(At(30) - 1.5) < 0.01, $"bei 0 °C halb so schnell ({At(0)}), bei 30 °C anderthalbmal ({At(30)})");
        for (int t = -40; t < 50; t++) Assert.True(At(t) > 0 && At(t + 1) >= At(t), $"{t} °C: nie ganz still, Wärme macht es nie langsamer");
        Assert.Equal(0d, At(20, SmokeSpace.Open, 0.1), "im Regen gar nicht");
        Assert.True(At(20, SmokeSpace.Roofed) == At(20) && At(20, SmokeSpace.Roofed, 1) is > 0 and var damp && damp < At(20), "ein Dach schadet nicht, bei Regen geht es darunter langsamer weiter");
        Assert.True(At(20, SmokeSpace.Closed) < At(20) && At(20, SmokeSpace.Closed) == At(20, SmokeSpace.Closed, 1), "stehende Luft ist langsamer, dort ist der Regen gleich");
    }

    [Test]
    public static void MessageAndTexts()
    {
        foreach (var sent in (DryStateMsg[])[new(new BlockPos(3, -7, 900), new DryView(DryStand.DampAir, 300, 3)), new(new BlockPos(3, -7, 900), new DryView(DryStand.Done, 0, 4, true)), new(new BlockPos(1, 2, 3), null)])
        {
            var bytes = new MemoryStream();
            using (var w = new BinaryWriter(bytes, System.Text.Encoding.UTF8, leaveOpen: true)) sent.Write(w);
            bytes.Position = 0;
            using var r = new BinaryReader(bytes);
            Assert.Equal(sent, DryStateMsg.Read(r), "Meldung");
        }
        Assert.Equal("Trocknet, noch 30 Stunden", Larder.DryText(new(DryStand.Drying, 30)), "Text");
        Assert.Equal("Trocknet, noch 1 Stunde, 2 fertig", Larder.DryText(new(DryStand.Drying, 1, 2)), "Text");
        Assert.Equal("Zu nass zum Trocknen", Larder.DryText(new(DryStand.Wet)), "Text");
        Assert.Equal("Fertig getrocknet", Larder.DryText(new(DryStand.Done, Done: 4)), "Text");
        Assert.Equal("Leer", Larder.DryText(default), "Text");
        for (int n = 0; n < BlockIds.DryRackEnd - BlockIds.DryRack; n++)
        {
            ushort id = (ushort)(BlockIds.DryRack + n);
            var (before, after) = Larder.DryRow(id);
            Assert.Equal(id, Larder.DryRack(Larder.DryAxis(id), before, after), "Kennung hin und zurück");
            Assert.Equal(ContainerKind.DryRack, ContainerRules.KindOf(id), "ein Behälter");
        }
    }

    [Test]
    public static void PiecesShrinkAndTheirEndsSwayOutdoors()
    {
        ItemStack[] Behang(int stage) => [.. new[] { new ItemStack(ItemIds.RawMeat, 2), new(ItemIds.RawFillet, 2), new(Fishes.ItemOf(FishKind.Trout), 1), new(ItemIds.RawPoultry, 2) }.Select(s => Larder.Hanging(s, stage))];
        float Low(MeshData m) => Enumerable.Range(0, m.Positions.Count / 3).Min(i => m.Positions[i * 3 + 1]);
        for (int axis = 0; axis < 2; axis++)
        {
            MeshData fresh = new(), inside = new(), dry = new();
            Models.EmitDrying(fresh, Larder.DryRack(axis), Behang(0), 1, 0, 1);
            Models.EmitDrying(inside, Larder.DryRack(axis), Behang(0), 1, 0, 0);
            Models.EmitDrying(dry, Larder.DryRack(axis), Behang(Larder.SmokeStages - 1), 1, 0, 1);
            int corners = fresh.Positions.Count / 3;
            Assert.Equal(corners, fresh.Wind.Count, "jede Ecke hat ihren Windanteil");
            Assert.True(fresh.Wind.Max() is > 0.2f and < 0.5f && fresh.Wind.Min() == 0, $"die Enden schwingen leicht ({fresh.Wind.Max():0.00}), oben hält es fest");
            for (int i = 0; i < corners; i++)
                if (fresh.Positions[i * 3 + 1] * 16 > 13.4f) Assert.Equal(0f, fresh.Wind[i], "über der Stange bewegt sich nichts");
            Assert.True(inside.Wind.All(w => w == 0), "im Haus hängt es still");
            Assert.True(Low(fresh) > 0 && Low(dry) > 0, "nichts steckt im Boden");
            Assert.True(Hangs(dry) < Hangs(fresh) * 0.75, $"es schrumpft ({Hangs(fresh):0.000} zu {Hangs(dry):0.000})");
        }

        // In der Hand sieht es aus wie fertig am Gestell: dieselben Kacheln, dazu nur die Schnur
        foreach (var (raw, dried) in ((ushort, ushort)[])[(ItemIds.RawMeat, ItemIds.DriedMeat), (ItemIds.RawFillet, ItemIds.DriedFish)])
        {
            MeshData hanging = new(), rack = new();
            Models.EmitDrying(hanging, Larder.DryRack(0), [Larder.Hanging(new ItemStack(raw, 2), Larder.SmokeStages - 1)], 1, 0, 1);
            Models.Emit(rack, Models.Block(Larder.DryRack(0))!, 0, 0, 0, 1, 0);
            var other = Models.Item(dried).Layers.Except(hanging.Layers).Except(rack.Layers).ToList();
            Assert.True(other.Count == 0, $"{Name(dried)} hat in der Hand andere Farben als am Gestell: {string.Join(", ", other)}");
        }

        // Fläche aller Seiten, als Maß für die Größe
        static double Hangs(MeshData m)
        {
            double sum = 0;
            for (int t = 0; t < m.Indices.Count; t += 3)
            {
                System.Numerics.Vector3 P(int k) => new(m.Positions[m.Indices[t + k] * 3], m.Positions[m.Indices[t + k] * 3 + 1], m.Positions[m.Indices[t + k] * 3 + 2]);
                sum += System.Numerics.Vector3.Cross(P(1) - P(0), P(2) - P(0)).Length() / 2;
            }
            return sum;
        }
    }

    // ---------------- Auf dem Server ----------------

    private static void Near(double expected, double actual, string what) => Assert.True(System.Math.Abs(expected - actual) < 0.4, $"{what}: {actual:0.00} statt {expected:0.00}");

    private static double[] Hours(SmokeTests.Rig rig, BlockPos at) => rig.Server.DryForTest(at)!.Value.Hours;
    private static ItemStack[] Slots(SmokeTests.Rig rig, BlockPos at) => rig.Server.DryForTest(at)!.Value.Slots;
    private static DryView View(SmokeTests.Rig rig, BlockPos at) => rig.Server.DryForTest(at)!.Value.View;
    private static int Hanging(SmokeTests.Rig rig, BlockPos at) => Slots(rig, at).Sum(s => s.IsEmpty ? 0 : s.Count);

    private static void Hang(SmokeTests.Rig rig, BlockPos rack, ItemStack stack)
    {
        rig.Hold("Anna", rig.Anna, stack);
        int before = Hanging(rig, rack);
        rig.Anna.UseBlock(rack, sneak: true);
        rig.Until(() => Hanging(rig, rack) == before + stack.Count, "hängt");
    }

    /// <summary>Ein Gestell am Boden, um (<paramref name="dx"/>, <paramref name="dz"/>): unter freiem Himmel, nur mit Dach oder ringsum zu.</summary>
    private static BlockPos Rack(SmokeTests.Rig rig, int dx, int dz, SmokeSpace space)
    {
        var at = rig.Feet.Offset(dx, 0, dz);
        var blocks = new List<(BlockPos, ushort)>();
        for (int x = -1; x <= 1; x++)
        for (int z = -1; z <= 1; z++)
        {
            if (space != SmokeSpace.Open) blocks.Add((at.Offset(x, 1, z), BlockIds.Planks));
            if (space == SmokeSpace.Closed && (x, z) != (0, 0)) blocks.Add((at.Offset(x, 0, z), BlockIds.Planks));
        }
        blocks.Add((at, BlockIds.DryRack));
        rig.Server.SetBlocks([.. blocks]);
        rig.Until(() => rig.Server.DryForTest(at)?.Space == space, "Gestell steht: " + space);
        return at;
    }

    [Test]
    public static void RainStopsItAndARoofHelps() => SmokeTests.In(dir =>
    {
        using var rig = new SmokeTests.Rig(dir);
        rig.Server.AirTemperatureForTest = Larder.DryTemperature;
        rig.Clear();
        var closed = Rack(rig, 3, 0, SmokeSpace.Closed);
        var roofed = Rack(rig, -2, -3, SmokeSpace.Roofed);
        var open = Rack(rig, -2, 3, SmokeSpace.Open);
        BlockPos[] all = [open, roofed, closed];
        Assert.Equal(DryStand.Empty, View(rig, open).Stand, "leer");
        foreach (var at in all)
        {
            Hang(rig, at, new ItemStack(ItemIds.RawMeat, 1));
            Hang(rig, at, new ItemStack(ItemIds.RawFillet, 2));
        }
        rig.Server.PassDaysForTest(0.5);
        Near(12, Hours(rig, open)[0], "trockene Luft, freier Himmel");
        Near(12, Hours(rig, roofed)[0], "trockene Luft, unter dem Dach");
        Near(6, Hours(rig, closed)[0], "stehende Luft im geschlossenen Raum");
        Assert.Equal(new DryView(DryStand.Drying, 24), View(rig, open), "die Filets sind als Nächstes fertig");
        Assert.Equal(new DryView(DryStand.StillAir, 60, Still: true), View(rig, closed), "drinnen dauert es doppelt so lang");
        rig.Until(() => rig.Anna.Drying.GetValueOrDefault(open) == new DryView(DryStand.Drying, 24), "Anna liest dasselbe");
        rig.Until(() => rig.Anna.Displays.GetValueOrDefault(open) is { } d && Larder.HangingStage(d[1]) == 1 && Larder.HangingStage(d[2]) == 0 && d[0].Id == ItemIds.RawMeat, "die Filets sehen schon anders aus");

        rig.Anna.SendChat("/wetter regen");
        rig.Until(() => rig.Server.WeatherForce == WeatherForce.Rain, "es regnet");
        double[] before = [.. all.Select(at => Hours(rig, at)[0])];
        int stamp = Slots(rig, open)[0].Data, dry = Slots(rig, roofed)[0].Data;
        rig.Server.PassDaysForTest(0.5);
        Near(before[0], Hours(rig, open)[0], "im Regen steht es still");
        Near(before[1] + 6, Hours(rig, roofed)[0], "unter dem Dach geht es langsamer weiter");
        Near(before[2] + 6, Hours(rig, closed)[0], "drinnen merkt es den Regen nicht");
        Assert.Equal(new DryView(DryStand.Wet), View(rig, open), "zu nass");
        Assert.Equal(DryStand.DampAir, View(rig, roofed).Stand, "unter dem Dach");
        double aged = 720 * Farming.PerishRate(Larder.DryTemperature), kept = Slots(rig, open)[0].Data - stamp;
        Assert.True(System.Math.Abs(kept - (720 - aged)) < 6, $"nass altert es wie im Behälter ({kept} statt {720 - aged:0} Minuten geschont)");
        Assert.True(System.Math.Abs(Slots(rig, roofed)[0].Data - dry - 720) < 6, "was trocknet, wird nicht älter");

        // Bleibt es nass, verdirbt das Fleisch; das unter dem Dach wird noch fertig
        rig.Server.PassDaysForTest(Farming.ShelfLifeDays(ItemIds.RawMeat) / Farming.PerishRate(Larder.DryTemperature) + 0.5);
        Assert.Equal(ItemIds.Rot, Slots(rig, open)[0].Id, "im Dauerregen verdorben");
        Assert.True(Slots(rig, roofed)[0].Id == ItemIds.DriedMeat && Slots(rig, roofed)[1] is { Id: ItemIds.DriedFish, Count: 2 }, "unter dem Dach fertig");
        Assert.Equal(new DryView(DryStand.Done, Done: 2), View(rig, roofed), "fertig");
        rig.Until(() => rig.Anna.Displays.GetValueOrDefault(roofed) is { } d && d[0].Id == ItemIds.RawMeat && Larder.HangingStage(d[0]) == Larder.SmokeStages - 1, "fertig ist es am dunkelsten");
        rig.Server.SetBlocks((open, BlockIds.Air));
        rig.Until(() => !rig.Anna.Drying.ContainsKey(open), "abgeräumt, kein Text mehr");
    });

    [Test]
    public static void NoWindBehindAClosedDoor() => SmokeTests.In(dir =>
    {
        using var rig = new SmokeTests.Rig(dir);
        rig.Clear();
        // eine Hütte wie im Spiel, innen drei mal drei, mit einer Tür: Durch die fällt Himmelslicht
        BlockPos at = rig.Feet.Offset(1, 0, 0), door = at.Offset(0, 0, 2);
        var hut = new List<(BlockPos, ushort)>();
        for (int x = -2; x <= 2; x++)
        for (int z = -2; z <= 2; z++)
        for (int y = 0; y <= 3; y++)
            if (x is -2 or 2 || z is -2 or 2 || y == 3) hut.Add((at.Offset(x, y, z), BlockIds.Planks));
        hut.Add((door, Doors.Make(BlockIds.WoodDoor, 0, false, false)));
        hut.Add((door.Offset(0, 1, 0), Doors.Make(BlockIds.WoodDoor, 0, false, true)));
        rig.Server.SetBlocks([.. hut, (at, BlockIds.DryRack)]);
        rig.Until(() => rig.Server.DryForTest(at)?.Space == SmokeSpace.Closed && Larder.IsDryRack(rig.Anna.World.GetBlock(at)), "die Hütte steht");
        rig.Anna.SendMove(at.Offset(-1, 0, 0).Center, 0, 0);
        ItemStack[] hung = [new(ItemIds.RawMeat, 2), new(ItemIds.RawFillet, 2)];
        rig.Server.HangForTest(at, hung);

        // so, wie es der Spieler zeichnet
        int Sky() => LightRegion.At(rig.Anna.World, at.X, at.Y, at.Z).Sky;
        float Sways()
        {
            var m = new MeshData();
            Models.EmitDrying(m, Larder.DryRack(0), hung, 1, 0, Models.DryWind(rig.Anna.Drying.GetValueOrDefault(at), Sky()));
            return m.Wind.Max();
        }
        rig.Until(() => rig.Anna.Drying.GetValueOrDefault(at).Stand == DryStand.StillAir, "es trocknet in stehender Luft");
        Assert.True(Sky() > 7, $"durch die Tür fällt Himmelslicht ({Sky()})");
        Assert.Equal(0f, Sways(), "hinter der geschlossenen Tür hängt es still");
        rig.Server.SetDriedForTest(at, 1);
        rig.Until(() => rig.Anna.Drying.GetValueOrDefault(at).Stand == DryStand.Done, "fertig");
        Assert.Equal(0f, Sways(), "auch wenn es fertig ist");
        rig.Anna.UseBlock(door);
        rig.Until(() => rig.Server.DryForTest(at) is not null && Sways() > 0.05f, "bei offener Tür zieht es"); // DryForTest sieht gleich nach dem Raum
    });

    [Test]
    public static void ColdTakesLongerAndDriedKeepsForWeeks() => SmokeTests.In(dir =>
    {
        using var rig = new SmokeTests.Rig(dir);
        rig.Clear();
        var rack = Rack(rig, 3, 0, SmokeSpace.Open);
        rig.Server.AirTemperatureForTest = 0;
        Hang(rig, rack, new ItemStack(ItemIds.RawMeat, 2));
        Hang(rig, rack, new ItemStack(ItemIds.RawPoultry, 2));
        rig.Server.PassDaysForTest(1);
        Near(12, Hours(rig, rack)[0], "bei 0 °C");
        rig.Server.AirTemperatureForTest = 30;
        rig.Server.PassDaysForTest(0.5);
        Near(12 + 18, Hours(rig, rack)[0], "bei 30 °C");
        rig.Server.AirTemperatureForTest = Larder.DryTemperature;
        rig.Server.PassDaysForTest(1); // fertig nach 18 von 24 Stunden
        var done = Slots(rig, rack);
        Assert.True(done[0] is { Id: ItemIds.DriedMeat, Count: 2 } && done[1] is { Id: ItemIds.DriedMeat, Count: 2 }, "Fleisch und Geflügel sind Trockenfleisch");
        void Left(double since, string what)
        {
            double left = Slots(rig, rack)[0].Data / Farming.MinutesPerDay - rig.Server.TotalDays, want = Larder.DriedMeatDays - since * Farming.PerishRate(Larder.DryTemperature);
            Assert.True(System.Math.Abs(left - want) < 0.05, $"{what}: noch {left:0.00} statt {want:0.00} Tage");
        }
        Left(0.25, "die Frist zählt ab dem Augenblick, in dem es fertig war");
        // Alle 40 Takte altert, was in Behältern liegt; davor und danach muss das einmal vorbeigekommen sein
        void Spoilage(long since) => rig.Until(() => rig.Server.TickForTest > since + 41, "der Takt fürs Verderben kam vorbei");
        Spoilage(0);
        rig.Server.PassDaysForTest(Larder.DriedMeatDays * 0.9);
        Spoilage(rig.Server.TickForTest);
        Left(0.25 + Larder.DriedMeatDays * 0.9, "danach altert es einmal, nicht doppelt");
        Assert.Equal(ItemIds.DriedMeat, Slots(rig, rack)[0].Id, "hängt noch Wochen am Gestell");

        // Mit leerer Hand abnehmen
        rig.Hold("Anna", rig.Anna, ItemStack.Empty);
        rig.Anna.UseBlock(rack);
        rig.Until(() => rig.Anna.Inventory.CountOf(ItemIds.DriedMeat) == 2 && Hanging(rig, rack) == 2, "ein Platz je Klick");
        rig.Anna.UseBlock(rack, sneak: true);
        rig.Until(() => rig.Anna.Inventory.CountOf(ItemIds.DriedMeat) == 4 && Hanging(rig, rack) == 0, "alles abgenommen");
    });

    /// <summary>War niemand da, zählt das Wetter der ganzen Zeit, nicht das bei der Rückkehr.</summary>
    [Test]
    public static void MissedDaysAreCaughtUpWithTheirWeather() => SmokeTests.In(dir =>
    {
        using var rig = new SmokeTests.Rig(dir, weather: true);
        rig.Server.AirTemperatureForTest = Larder.DryTemperature;
        rig.Clear();
        var rack = Rack(rig, 3, 0, SmokeSpace.Open);
        // Das Regen-Klima am Platz: aus einem Augenblick, in dem es nur ein wenig regnet
        double climate = -1;
        float Front(double time) => rig.Server.WeatherField.Front(rack.X, rack.Z, time);
        for (int i = 0; i < 1000 && climate < 0; i++)
        {
            rig.Server.PassDaysForTest(0.1);
            float rain = rig.Server.WeatherAt(rack.X, rack.Y, rack.Z).Precipitation, front = Front(rig.Server.TotalDays);
            if (rain is > 0.02f and < 0.98f) climate = (0.84 - (front - 0.2 * rain)) / 0.24;
        }
        Assert.True(climate is >= -0.05 and <= 1.05, $"Regen-Klima {climate:0.00}");
        bool Dry(double time) => Weather.At(Front(time), climate, Larder.DryTemperature).Precipitation <= 0;
        double DryHours(double from) => Enumerable.Range(0, 240).Count(i => Dry(from + i / 240.0)) / 10.0;
        // Ein Tag mit etwas Regen, der trocken anfängt und trocken aufhört
        double day = rig.Server.TotalDays + 0.5, last = day + 300;
        while (day < last && !(DryHours(day) is > 6 and < 18 && Enumerable.Range(-10, 20).All(i => Dry(day + i / 100.0) && Dry(day + 1 + i / 100.0)))) day += 0.05;
        Assert.True(day < last, "so ein Tag kommt vor");

        rig.Server.PassDaysForTest(day - rig.Server.TotalDays);
        Hang(rig, rack, new ItemStack(ItemIds.RawMeat, 2));
        double start = rig.Server.TotalDays, before = Hours(rig, rack)[0];
        rig.Server.PassDaysForTest(1);
        double got = Hours(rig, rack)[0] - before, want = DryHours(start);
        Assert.True(System.Math.Abs(got - want) < 1.3, $"{got:0.0} Stunden getrocknet, das Wetter ließ {want:0.0} zu");
        Assert.Equal(DryStand.Drying, View(rig, rack).Stand, "jetzt ist es trocken");
    });

    [Test]
    public static void DryingGoesOnAfterSavingInTheMiddle() => SmokeTests.In(dir =>
    {
        BlockPos rack;
        ItemStack fish = new(Fishes.Get(FishKind.Pike).Item, 1, 0, FishItems.Big);
        using (var rig = new SmokeTests.Rig(dir))
        {
            rig.Server.AirTemperatureForTest = Larder.DryTemperature;
            rig.Clear();
            rack = Rack(rig, 3, 0, SmokeSpace.Roofed);
            Hang(rig, rack, new ItemStack(ItemIds.RawMeat, 2));
            Hang(rig, rack, fish);
            rig.Server.PassDaysForTest(20 / 24.0);
            Near(20, Hours(rig, rack)[0], "mittendrin");
        }
        using (var rig = new SmokeTests.Rig(dir))
        {
            rig.Server.AirTemperatureForTest = Larder.DryTemperature;
            rig.Until(() => rig.Server.DryForTest(rack) is not null, "Gestell geladen");
            Near(20, Hours(rig, rack)[0], "Fleisch nach dem Laden");
            Near(20, Hours(rig, rack)[1], "Fisch nach dem Laden");
            Assert.True(Slots(rig, rack)[0] is { Id: ItemIds.RawMeat, Count: 2 } && Slots(rig, rack)[1].Extra == FishItems.Big, "Stücke wie vorher");
            rig.Until(() => rig.Anna.Drying.GetValueOrDefault(rack) is { Stand: DryStand.Drying, Hours: 15 or 16 }, "der Text ist nach dem Beitritt da");
            rig.Server.PassDaysForTest(17 / 24.0);
            Assert.True(Slots(rig, rack)[0].Id == ItemIds.RawMeat, "Fleisch braucht länger");
            Assert.True(Slots(rig, rack)[1].Id == ItemIds.DriedFish && Slots(rig, rack)[1].Count == FishItems.FilletsOf(fish) && FishItems.FilletsOf(fish) > 1, "aus einem großen Fisch werden mehrere Stücke");
            rig.Until(() => rig.Anna.Displays.GetValueOrDefault(rack) is { } d && d[1].Id == fish.Id && Larder.HangingStage(d[1]) == Larder.SmokeStages - 1, "am Gestell sieht er weiter aus wie ein Hecht, nur trocken");
        }
    });

    [Test]
    public static void TwoPlayersShareARowAndBreakingReturnsEverything() => SmokeTests.In(dir =>
    {
        using var rig = new SmokeTests.Rig(dir, two: true);
        rig.Clear();
        var bernd = rig.Bernd!;
        bernd.SendMove(rig.Feet.Center, 0, 0);
        BlockPos left = rig.Feet.Offset(2, 0, -1), rack = rig.Feet.Offset(2, 0, 0), right = rig.Feet.Offset(2, 0, 1);

        // Von Hand gesetzt, das mittlere zuletzt: Sie wachsen zu einem langen Gestell zusammen
        rig.Hold("Anna", rig.Anna, new ItemStack(BlockIds.DryRack, 3));
        void Look(float yaw) => rig.Anna.SendMove(rig.Feet.Center, yaw, 0);
        Look(MathF.PI / 2);
        rig.Anna.RequestPlace(rack.Offset(0, 2, 0));
        rig.Anna.RequestPlace(left);
        rig.Anna.RequestPlace(right);
        ushort At(BlockPos p) => rig.Anna.World.GetBlock(p);
        rig.Until(() => Larder.IsDryRack(At(left)) && Larder.IsDryRack(At(right)), "zwei stehen");
        int axis = Larder.DryAxis(At(left));
        Assert.True(axis == 1 && At(left) == Larder.DryRack(1) && At(right) == Larder.DryRack(1), "jedes für sich");
        Look(0);
        rig.Anna.RequestPlace(rack); // quer dazu gestellt, es fügt sich trotzdem in die Reihe
        rig.Until(() => At(rack) == Larder.DryRack(1, true, true) && At(left) == Larder.DryRack(1, false, true) && At(right) == Larder.DryRack(1, true), "eine Reihe mit gemeinsamen Pfosten");
        Assert.Equal(BlockIds.Air, At(rack.Offset(0, 2, 0)), "in der Luft hält es nicht");

        // Beide hängen gleichzeitig auf, Klick um Klick
        int full = Larder.Hooks * Larder.PerDryPlace;
        rig.Hold("Anna", rig.Anna, new ItemStack(ItemIds.RawMeat, 5));
        rig.Hold("Bernd", bernd, new ItemStack(ItemIds.RawMeat, 7));
        for (int i = 0; i < 7; i++)
        {
            rig.Anna.UseBlock(rack);
            bernd.UseBlock(rack);
        }
        rig.Until(() => Hanging(rig, rack) == full, "voll");
        rig.Until(() => rig.Anna.Inventory[0].Count + bernd.Inventory[0].Count == 12 - full, "keines doppelt, keines weg");
        Assert.True(Slots(rig, rack).All(s => s is { Id: ItemIds.RawMeat, Count: Larder.PerDryPlace }), "zwei an jedem Platz");
        rig.Until(() => rig.Anna.Drying.TryGetValue(rack, out var x) && bernd.Drying.TryGetValue(rack, out var y) && x == y && x.Stand == DryStand.Drying, "beide lesen dasselbe");

        // Beide nehmen gleichzeitig ab: jeder Platz nur einmal
        rig.Hold("Anna", rig.Anna, ItemStack.Empty);
        rig.Hold("Bernd", bernd, ItemStack.Empty);
        rig.Anna.UseBlock(rack);
        bernd.UseBlock(rack);
        rig.Until(() => Hanging(rig, rack) == full - 4, "zwei Plätze leer");
        rig.Until(() => rig.Anna.Inventory.CountOf(ItemIds.RawMeat) == 2 && bernd.Inventory.CountOf(ItemIds.RawMeat) == 2, "jeder hat zwei");

        // Abbauen: alles kommt heraus, auch Fertiges, und die Nachbarn haben wieder zwei Pfosten
        rig.Server.SetDriedForTest(rack, 1);
        Hang(rig, rack, new ItemStack(ItemIds.RawFillet, 2));
        int All(ushort id) => rig.Server.LooseItemCount(id) + rig.Anna.Inventory.CountOf(id) + bernd.Inventory.CountOf(id);
        rig.Anna.RequestBreak(rack);
        rig.Until(() => At(rack) == BlockIds.Air, "abgebaut");
        rig.Until(() => All(ItemIds.DriedMeat) == full - 4 && All(ItemIds.RawFillet) == 2 && All(BlockIds.DryRack) == 1, "alles wieder da");
        rig.Until(() => At(left) == Larder.DryRack(1) && At(right) == Larder.DryRack(1), "zwei einzelne Gestelle");
        // Ohne Boden fällt es samt Inhalt
        Hang(rig, left, new ItemStack(ItemIds.RawPoultry, 2));
        Grip.Pickaxe(rig.Server, rig.Anna, rig.Pump);
        rig.Anna.RequestBreak(left.Offset(0, -1, 0));
        rig.Until(() => At(left) == BlockIds.Air && All(ItemIds.RawPoultry) == 2 && All(BlockIds.DryRack) == 2, "der Boden ist weg, alles liegt da");
    });
}

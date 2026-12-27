using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Kochherde je Epoche: die fünf stehen in einer Reihe (Vorderseiten nach Süden) und kochen; Fotos bei Tag, bei Nacht und von jedem
/// aus der Nähe, dazu die Fenster (ein Topf, zwei Töpfe, Bratenwender, Dampfherd). Der Herd mit Bratenwender bekommt eine Welle zu
/// einer Dampfmaschine und eine Kiste und muss von allein einen vollen Topf dorthin stellen. Der Dampfherd hängt am Wasserrohr einer
/// zweiten Dampfmaschine, bis er kocht. Danach löscht der Regen die offenen Lehmherde, nicht die gemauerten, und in einem
/// geschlossenen Raum ist es weit weg vom Gemauerten Herd warm.
/// </summary>
public partial class Probe
{
    private sealed record ProbeStove(StoveKind Kind, BlockPos Pos)
    {
        public ushort Cold => Stoves.Make(Kind, false); // Richtung 0: Vorderseite nach Süden, Rückseite nach Norden
        public ushort Lit => Stoves.Make(Kind, true);
    }

    private async Task StovesByEpoch(GameSession s)
    {
        var server = s.Server!;
        var stand = s.Player.WorldPosition;
        var feet = stand.ToBlockPos();
        ushort At(BlockPos p) => s.Client.World.GetBlock(p);

        var stoves = Stoves.Kinds.Select(kind => new ProbeStove(kind, feet.Offset(-4 + 2 * (kind.Epoch - 1), 0, -3))).ToArray();
        ProbeStove Named(string key) => stoves.First(x => x.Kind.Key == key);
        ProbeStove clay = Named("clay_hearth"), twin = Named("twin_hearth"), brick = Named("brick_stove"),
            jack = Named("jack_range"), range = Named("kitchen_range");

        // Bratenwender: Kiste an der Westseite, hinter ihm (Norden) eine Achse zur Dampfmaschine, deren Rückseite nach Süden zeigt
        var chest = jack.Pos.Offset(-1, 0, 0);
        var axle = jack.Pos.Offset(0, 0, -1);
        var jackEngine = jack.Pos.Offset(0, 0, -2);
        // Dampfherd: hinter ihm ein Wasserrohr (kommt erst später), östlich davon eine Dampfmaschine mit dem Stutzen nach Westen
        var pipe = range.Pos.Offset(0, 0, -1);
        var rangeEngine = pipe.Offset(1, 0, 0);
        ushort engineBlock = Facings.Make(BlockIds.SteamEngine, 2);
        BlockPos[] engines = [jackEngine, rangeEngine];
        var waterHoles = engines.Select(e => e.Offset(0, -1, 0)).ToArray();

        var lookout = feet.Offset(-7, 1, 0); // Podest am Westende für die Übersicht
        var placed = new HashSet<BlockPos> { chest, axle, pipe, jackEngine, rangeEngine, lookout, lookout.Offset(0, -1, 0) };
        foreach (var st in stoves) placed.Add(st.Pos);

        void Look(Vec3d from, Vec3d to)
        {
            s.Player.Teleport(from);
            double x = to.X - from.X, y = to.Y - (from.Y + 1.62), z = to.Z - from.Z;
            s.Player.Body.Yaw = MathF.Atan2((float)-x, (float)-z);
            s.Player.Body.Pitch = Math.Atan2(y, Math.Sqrt(x * x + z * z));
        }
        var podium = new Vec3d(lookout.X + 0.5, lookout.Y + 1, lookout.Z + 0.5);
        void Overview() => Look(podium, new Vec3d(feet.X + 0.5, feet.Y + 0.3, feet.Z - 2.5));
        void Row() => Look(new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 1.5), new Vec3d(feet.X + 0.5, feet.Y + 0.4, feet.Z - 2.5));
        void CloseUp(ProbeStove st) => Look(new Vec3d(st.Pos.X + 0.95, st.Pos.Y, st.Pos.Z + 1.85),
            new Vec3d(st.Pos.X + 0.5, st.Pos.Y + 0.6, st.Pos.Z + 0.5));

        async Task SetHour(int hour)
        {
            s.Client.SendChat("/zeit " + hour);
            await Until(() => Math.Abs(s.Client.Calendar.HourOfDay - hour) < 1.0 || Math.Abs(s.Client.Calendar.HourOfDay - hour) > 23, 4, $"es ist {hour} Uhr");
        }

        // Warten, ohne den Probelauf abzubrechen: was bis zuletzt fehlt, wird als Fehler gemeldet
        async Task Expect(Func<bool> ok, double seconds, string what)
        {
            var end = DateTime.UtcNow.AddSeconds(seconds);
            while (!ok() && DateTime.UtcNow < end) await Seconds(0.25);
            if (!ok()) Fail($"{what} (nach {seconds} s)");
        }

        async Task OpenStove(ProbeStove st)
        {
            CloseUp(st);
            await Seconds(0.4);
            s.Client.UseBlock(st.Pos);
            await Until(() => s.InventoryScreen.IsOpen && s.Client.Container is { Kind: ContainerKind.Stove } c && c.Pos == st.Pos, 4,
                $"Fenster: {st.Kind.Name}");
        }

        // Das offene Fenster fotografieren; es muss ganz im Bild sein, ohne stark verkleinert zu werden
        async Task ShootWindow(ProbeStove st, string name)
        {
            await Seconds(1.0);
            var window = s.Client.Container!;
            var g = window.Gauges;
            Note($"{st.Kind.Name}: {g.Temperature:0} °C, Topf A {window.Progress * 100:0} %, Topf B {g.Progress2 * 100:0} % – "
                 + window.Info.Replace("\n", " / "));
            var (rect, scale) = s.InventoryScreen.FrameForProbe;
            var view = s.InventoryScreen.GetViewport().GetVisibleRect();
            if (!view.Grow(1).Encloses(rect) || scale < 0.75f)
                Fail($"{st.Kind.Name}: Fenster passt nicht ({rect.Size.X:0} × {rect.Size.Y:0} im Bild {view.Size.X:0} × {view.Size.Y:0}, verkleinert auf {scale * 100:0} %)");
            Shot(name);
            s.SetInventoryOpen(false);
            await Seconds(0.3);
        }

        async Task Window(ProbeStove st, string name)
        {
            await OpenStove(st);
            await ShootWindow(st, name);
        }

        void Fuel(BlockPos at, ushort fuel, int count) => server.PutInContainerForTest(at, Stoves.FuelSlot, new ItemStack(fuel, count));

        // Topf A: zwei Portionen Fleischeintopf, Topf B: zwei Portionen Gemüseeintopf (das Gericht zählt die belegten Felder, darum je
        // Topf zwei Felder derselben Gruppe)
        void FillPots(ProbeStove st)
        {
            for (int pot = 0; pot < st.Kind.Pots; pot++)
            {
                server.PutInContainerForTest(st.Pos, Stoves.PotInput(pot), new ItemStack(ItemIds.CookingPot, 1));
                server.PutInContainerForTest(st.Pos, Stoves.ContentFirst(pot), new ItemStack(pot == 0 ? ItemIds.RawMeat : ItemIds.Carrot, 2));
                server.PutInContainerForTest(st.Pos, Stoves.ContentFirst(pot) + 1, new ItemStack(pot == 0 ? ItemIds.RawPoultry : ItemIds.Onion, 2));
            }
        }

        server.ClearInventoryForTest("Probe");
        server.SetSatietyForTest("Probe", 1400);
        server.AirTemperatureForTest = 12;
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        server.RemoveCreaturesNearForTest(stand, 40);
        await SetHour(12);

        // ---------------- aufbauen: Bühne, fünf Herde, Kiste, Achse, zwei noch kalte Dampfmaschinen über Wasser ----------------
        var area = new Dictionary<BlockPos, ushort>();
        for (int x = -9; x <= 9; x++)
        for (int z = -8; z <= 8; z++)
        {
            area[feet.Offset(x, -2, z)] = BlockIds.Granite;
            area[feet.Offset(x, -1, z)] = BlockIds.Planks;
            for (int up = 0; up <= 4; up++) area[feet.Offset(x, up, z)] = BlockIds.Air;
        }
        foreach (var hole in waterHoles) area[hole] = BlockIds.Water;
        area[lookout.Offset(0, -1, 0)] = BlockIds.Stone;
        area[lookout] = BlockIds.Stone;
        foreach (var st in stoves) area[st.Pos] = st.Cold;
        area[chest] = BlockIds.Chest;
        area[axle] = BlockIds.AxleZ;
        foreach (var e in engines) area[e] = engineBlock;
        server.SetBlocks([.. area.Select(p => (p.Key, p.Value))]);
        await Until(() => stoves.All(st => At(st.Pos) == st.Cold) && At(chest) == BlockIds.Chest && engines.All(e => At(e) == engineBlock), 6,
            "Herde, Kiste und Dampfmaschinen stehen");

        // ---------------- der Bratenwender merkt sich, was der Spieler in seine Töpfe legt: darum von Hand einlegen ----------------
        (ushort Id, int Count, int Slot)[] pieces =
        [
            (ItemIds.CookingPot, 1, Stoves.PotInputA), (ItemIds.RawMeat, 2, Stoves.ContentFirstA), (ItemIds.RawPoultry, 2, Stoves.ContentFirstA + 1),
            (ItemIds.CookingPot, 1, Stoves.PotInputB), (ItemIds.RawMeat, 2, Stoves.ContentFirstB), (ItemIds.RawPoultry, 2, Stoves.ContentFirstB + 1),
        ];
        for (int i = 0; i < pieces.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(pieces[i].Id, pieces[i].Count));
        await Until(() => Enumerable.Range(0, pieces.Length).All(i => s.Client.Inventory[i].Id == pieces[i].Id && s.Client.Inventory[i].Count == pieces[i].Count),
            4, "Töpfe und Zutaten im Gepäck");
        // Trockengras brennt nur Sekunden: den weiteren Brennstoff muss er sich aus der Kiste holen
        Fuel(jack.Pos, ItemIds.DryGrass, 1);
        await OpenStove(jack);
        for (int i = 0; i < pieces.Length; i++)
        {
            var (id, _, slot) = pieces[i];
            s.Client.ClickSlot(SlotArea.Inventory, i, 0);
            await Until(() => s.Client.Cursor.Id == id, 3, $"{ItemRegistry.Get(id).Name} am Mauszeiger");
            s.Client.ClickSlot(SlotArea.Container, slot, 0);
            await Until(() => s.Client.Cursor.IsEmpty && s.Client.Container is { } c && slot < c.Slots.Length && c.Slots[slot].Id == id, 3,
                $"{ItemRegistry.Get(id).Name} im Herd mit Bratenwender");
        }
        await ShootWindow(jack, "herd_fenster_3a_bratenwender_ohne_kraft");

        // In der Kiste: zwei leere Kochtöpfe, Zutaten für weitere Mahlzeiten und Brennstoff
        ItemStack[] stock =
        [
            new(ItemIds.CookingPot, 1), new(ItemIds.CookingPot, 1), new(ItemIds.RawMeat, 8), new(ItemIds.RawPoultry, 8), new(ItemIds.Coal, 8),
        ];
        for (int i = 0; i < stock.Length; i++) server.PutInContainerForTest(chest, i, stock[i]);
        ItemStack[] InChest() => server.ContainerSlotsForTest(chest);
        int Stock(ushort id) => InChest().Where(x => x.Id == id).Sum(x => x.Count);

        // ---------------- die übrigen füllen und anzünden; der Dampfherd hat noch keinen Dampf ----------------
        foreach (var st in new[] { clay, twin, brick })
        {
            Fuel(st.Pos, ItemIds.Coal, 8);
            FillPots(st);
        }
        FillPots(range);
        foreach (var st in new[] { clay, twin, brick, jack }) server.LightForTest(st.Pos);
        foreach (var st in new[] { clay, twin, brick }) await Expect(() => At(st.Pos) == st.Lit, 6, $"{st.Kind.Name} brennt nicht");
        server.LightForTest(range.Pos);
        await Seconds(1.0);
        if (At(range.Pos) != range.Cold) Fail("Dampfherd lässt sich ohne Dampf anzünden");
        if (server.PowerAt(jack.Pos).Supply != 0) Fail("Herd mit Bratenwender hat Kraft, obwohl die Dampfmaschine kalt ist");
        await Window(range, "herd_fenster_4a_dampfherd_ohne_dampf");

        // ---------------- Rohr legen, Dampfmaschinen heizen ----------------
        server.SetBlocks((pipe, BlockIds.WaterPipe));
        foreach (var e in engines)
        {
            server.PutInContainerForTest(e, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coal, 24));
            server.LightForTest(e);
        }
        await Expect(() => server.PowerAt(jack.Pos).Supply > 0, 8, "Herd mit Bratenwender bekommt keine Kraft über die Achse");
        await Expect(() => At(range.Pos) == range.Lit, 10, "Dampfherd steht trotz Rohr und heißer Dampfmaschine nicht unter Dampf");
        await Expect(() => Stock(ItemIds.Coal) < 8 && At(jack.Pos) == jack.Lit, 30, "Herd mit Bratenwender holt keinen Brennstoff aus der Kiste");
        foreach (var st in new[] { clay, twin, brick, range, jack }) // der Elektroherd steht hier ohne Strom und leer da (Probeschritt Electricity)
            await Expect(() => s.Client.Displays.TryGetValue(st.Pos, out var shown) && shown.Length == Stoves.DisplayLength
                               && Enumerable.Range(0, st.Kind.Pots).All(pot => !shown[pot == 0 ? Stoves.DisplayPotA : Stoves.DisplayPotB].IsEmpty),
                6, $"{st.Kind.Name}: Töpfe nicht sichtbar");

        // ---------------- Fenster mit einem und mit zwei Töpfen, solange gekocht wird ----------------
        await Seconds(2);
        await Window(clay, "herd_fenster_1_ein_topf");
        await Window(twin, "herd_fenster_2_zwei_toepfe");

        // ---------------- alle bei Tag und Nacht, jeder aus der Nähe; erst wenn auch der Dampfherd heiß genug ist ----------------
        await Expect(() => server.StoveForTest(range.Pos) is { Temperature: >= Cooking.PotMinTemperature }, 60,
            "Dampfherd wird nicht heiß genug zum Kochen");
        Overview();
        await Seconds(1.2);
        Shot("herd_1_alle_tag");
        Row();
        await Seconds(0.8);
        Shot("herd_2_reihe_tag");
        await SetHour(0);
        server.RemoveCreaturesNearForTest(stand, 40);
        await Seconds(1.2);
        Shot("herd_3_reihe_nacht");
        await MeasureFps("Fünf Herde bei Nacht im Bild", 2, _ => { });
        Overview();
        await Seconds(0.8);
        Shot("herd_4_alle_nacht");
        await SetHour(12);
        foreach (var st in stoves)
        {
            CloseUp(st);
            await Seconds(0.8);
            Shot($"herd_nah_{st.Kind.Epoch}_{st.Kind.Key}");
        }

        // ---------------- der Bratenwender kocht von allein: ein voller Topf landet in der Kiste ----------------
        await Expect(() => InChest().Any(x => Cooking.IsPotMeal(x.Id) && Cooking.Servings(x) == 2), 120,
            "Herd mit Bratenwender: kein voller Topf in der Kiste");
        await Expect(() => Stock(ItemIds.RawMeat) <= 6 && Stock(ItemIds.RawPoultry) <= 6 && Stock(ItemIds.CookingPot) <= 1, 10,
            "Herd mit Bratenwender holt keinen neuen Topf und keine Zutaten aus der Kiste");
        var jackSlots = server.ContainerSlotsForTest(jack.Pos);
        var chestSlots = InChest();
        int cookingPots = jackSlots.Concat(chestSlots).Where(x => x.Id == ItemIds.CookingPot || Cooking.IsPotMeal(x.Id)).Sum(x => x.Count);
        if (cookingPots != 4) Fail($"Herd und Kiste haben zusammen {cookingPots} Kochtöpfe statt 4");
        Note("Kiste neben dem Bratenwender: " + string.Join(", ", chestSlots.Where(x => !x.IsEmpty).Select(x => $"{x.Count} × {ItemRegistry.Describe(x)}")));
        Look(new Vec3d(jack.Pos.X + 0.4, jack.Pos.Y + 0.6, jack.Pos.Z + 2.2), new Vec3d(jack.Pos.X, jack.Pos.Y + 0.5, jack.Pos.Z + 0.5));
        await Seconds(0.3);
        Shot("herd_5_bratenwender_kiste");
        await Window(jack, "herd_fenster_3b_bratenwender_kocht_selbst");

        // ---------------- der Dampfherd kocht, ohne eigenes Feuer; ohne Rohr wird er wieder kalt ----------------
        await Expect(() => server.ContainerSlotsForTest(range.Pos) is var slots && slots.Length == Stoves.SlotCount
                           && Cooking.IsPotMeal(slots[Stoves.PotOutput(0)].Id), 120, "Dampfherd kocht unter Dampf nicht");
        if (server.StoveForTest(range.Pos) is { } steamed) Note($"Dampfherd: {steamed.Temperature:0} °C unter Dampf");
        await Window(range, "herd_fenster_4b_dampfherd_unter_dampf");
        server.SetBlocks((pipe, BlockIds.Air));
        await Expect(() => At(range.Pos) == range.Cold, 10, "Dampfherd bleibt ohne Rohr unter Dampf");

        // ---------------- Regen: sechs offene Lehmherde und sechs Gemauerte unter freiem Himmel ----------------
        var open = Enumerable.Range(0, 6).Select(i => feet.Offset(-5 + 2 * i, 0, 3)).ToArray();
        var walled = open.Select(p => p.Offset(0, 0, 2)).ToArray();
        var sky = new List<(BlockPos, ushort)>();
        foreach (var p in open.Concat(walled))
        {
            placed.Add(p);
            for (int up = 1; up <= 48; up++) sky.Add((p.Offset(0, up, 0), BlockIds.Air));
        }
        server.SetBlocks([.. sky, .. open.Select(p => (p, clay.Cold)), .. walled.Select(p => (p, brick.Cold))]);
        await Until(() => open.All(p => At(p) == clay.Cold) && walled.All(p => At(p) == brick.Cold), 6, "Herde unter freiem Himmel stehen");
        foreach (var p in open.Concat(walled))
        {
            Fuel(p, ItemIds.Coal, 8);
            server.LightForTest(p);
        }
        await Until(() => open.All(p => At(p) == clay.Lit) && walled.All(p => At(p) == brick.Lit), 6, "Herde unter freiem Himmel brennen");
        server.WeatherForce = Selfcraft.Core.Time.WeatherForce.Storm;
        var rainStart = DateTime.UtcNow;
        await Expect(() => open.Count(p => At(p) == clay.Cold) >= 3, 120, "Regen löscht den Lehmherd nicht");
        Note($"Nach {(DateTime.UtcNow - rainStart).TotalSeconds:0} s Regen: {open.Count(p => At(p) == clay.Cold)} von 6 Lehmherden aus, "
             + $"{walled.Count(p => At(p) != brick.Lit)} von 6 Gemauerten");
        if (walled.Any(p => At(p) != brick.Lit)) Fail("Regen löscht den Gemauerten Herd");
        Look(podium, new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 4.5));
        await Seconds(1.2);
        Shot("herd_6_regen");
        server.WeatherForce = Selfcraft.Core.Time.WeatherForce.None;

        // ---------------- geschlossener Raum: weit weg vom Gemauerten Herd ist es warm ----------------
        // erst alles abräumen (der Inhalt verschwindet mit), dazu ringsum, was sonst noch wärmen könnte
        server.SetBlocks([.. placed.Select(p => (p, BlockIds.Air)), .. waterHoles.Select(p => (p, BlockIds.Planks))]);
        var hearth = feet.Offset(-6, 0, 0);
        var far = feet.Offset(6, 0, 0); // zwölf Blöcke vom Herd: weiter, als ein Feuer im Raum wärmt (neun)
        var room = new Dictionary<BlockPos, ushort>();
        for (int x = -10; x <= 18; x++)
        for (int z = -10; z <= 10; z++)
        for (int up = 0; up <= 9; up++)
            room[feet.Offset(x, up, z)] = BlockIds.Air;
        var shell = new List<BlockPos>();
        for (int x = -7; x <= 7; x++)
        for (int z = -2; z <= 2; z++)
        {
            room[feet.Offset(x, -1, z)] = BlockIds.Planks;
            shell.Add(feet.Offset(x, 3, z));
            if (Math.Abs(x) == 7 || Math.Abs(z) == 2)
                for (int up = 0; up <= 2; up++) shell.Add(feet.Offset(x, up, z));
        }
        foreach (var p in shell) room[p] = BlockIds.Planks;
        room[hearth] = brick.Cold;
        BlockPos[] torches = [feet.Offset(-3, 0, 1), feet.Offset(2, 0, -1), feet.Offset(5, 0, 1)]; // Fackeln wärmen nicht
        foreach (var p in torches) room[p] = BlockIds.Torch;
        server.SetBlocks([.. room.Select(p => (p.Key, p.Value))]);
        await Until(() => At(hearth) == brick.Cold && shell.All(p => At(p) == BlockIds.Planks), 6, "geschlossener Raum steht");

        server.AirTemperatureForTest = -5;
        server.SetWetnessForTest("Probe", 0); // vom Regentest davor noch nass: sonst fehlen ein paar gefühlte Grad
        Look(new Vec3d(far.X + 0.5, far.Y, far.Z + 0.5), new Vec3d(hearth.X + 0.5, hearth.Y + 0.6, hearth.Z + 0.5));
        await Seconds(2.5);
        var before = server.BodyForTest("Probe") ?? default;
        if (!before.InRoom) Fail("Der Raum mit dem Herd gilt nicht als geschlossen");
        if (before.NearHeat) Fail("Weit weg vom kalten Herd wärmt schon etwas, die Messung ist wertlos");
        Fuel(hearth, ItemIds.Coal, 8);
        server.LightForTest(hearth);
        await Expect(() => At(hearth) == brick.Lit, 6, "Gemauerter Herd im Raum brennt nicht");
        await Expect(() => server.BodyForTest("Probe") is { } now && now.Felt >= before.Felt + 2, 12,
            "weit weg vom Gemauerten Herd wird es im geschlossenen Raum nicht warm");
        server.SetRoomTemperatureForTest(hearth, Thermal.StoveTarget); // der Rest dauert sonst Minuten
        await Expect(() => server.BodyForTest("Probe") is { } now && now.Felt >= Thermal.StoveTarget - 1, 6, "Der Herd hält das Haus nicht warm");
        var warm = server.BodyForTest("Probe") ?? default;
        Note($"12 Blöcke vom Gemauerten Herd bei −5 °C Luft: kalt gefühlt {before.Felt:0} °C, brennend {warm.Felt:0} °C");
        Shot("herd_7_haus_warm");

        // eine Wand fehlt: kein Raum mehr, weit weg wärmt der Herd nicht
        var gap = feet.Offset(7, 1, 0);
        server.SetBlocks((gap, BlockIds.Air));
        await Expect(() => server.BodyForTest("Probe") is { InRoom: false } now && now.Felt < before.Felt + 5, 6,
            "Im offenen Haus wärmt der Gemauerte Herd noch in die Ferne");

        // ---------------- aufräumen ----------------
        server.SetBlocks([.. shell.Append(hearth).Concat(torches).Select(p => (p, BlockIds.Air))]);
        server.AirTemperatureForTest = null;
        server.SetBodyTemperatureForTest("Probe", Vitals.NormalBodyTemperature);
        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter natur");
        s.Player.Teleport(stand);
        s.Player.Body.Yaw = 0;
        s.Player.Body.Pitch = 0;
        await Seconds(0.3);
    }
}

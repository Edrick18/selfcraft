using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using ControlRules = Selfcraft.Core.World.Controls;
using GateRules = Selfcraft.Core.World.Gates;

namespace Selfcraft.Game;

/// <summary>
/// Moderne: Steuerkasten mit Fühlern und Beregner. Eine Wand mit je einem Kasten für jede Bedingung (Schaltuhr, Thermometer, Zählwerk über
/// einer Truhe, Dämmerungsschalter mit Hoflampe, Bewegungsmelder am Rolltor) und ein Feld, das der Feuchtefühler vom Beregner gießen lässt.
/// </summary>
public partial class Probe
{
    private async Task ControlsLook(GameSession s)
    {
        var server = s.Server!;
        var window = s.InventoryScreen;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        ushort At(BlockPos p) => s.Client.World.GetBlock(p);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        void Look(Vec3d from, Vec3d to)
        {
            s.Player.Teleport(from);
            double x = to.X - from.X, y = to.Y - (from.Y + 1.62), z = to.Z - from.Z;
            s.Player.Body.Yaw = MathF.Atan2((float)-x, (float)-z);
            s.Player.Body.Pitch = Math.Atan2(y, Math.Sqrt(x * x + z * z));
        }
        async Task Picture(string name, Vec3d from, Vec3d to, double wait = 0.9)
        {
            Look(from, to);
            await Seconds(wait);
            Shot(name);
        }
        async Task Expect(Func<bool> ok, double seconds, string what)
        {
            var end = DateTime.UtcNow.AddSeconds(seconds);
            while (!ok() && DateTime.UtcNow < end) await Seconds(0.05);
            if (!ok()) Fail($"{what} (nach {seconds} s)");
        }
        async Task SetHour(int hour)
        {
            s.Client.SendChat("/zeit " + hour);
            await Until(() => Math.Abs(s.Client.Calendar.HourOfDay - hour) is < 1.0 or > 23, 4, $"es ist {hour} Uhr");
        }

        server.ClearInventoryForTest("Probe");
        server.SetSatietyForTest("Probe", 1400);
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        server.AirTemperatureForTest = 16;
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 50);
        await SetHour(12);

        // ---------------- Gelände: Wiese, im Norden eine Ziegelwand ----------------
        const int down = 3, north = 5;
        CableKind copper = Cables.Kinds[0];
        var b = new Dictionary<BlockPos, ushort>();
        for (int x = -16; x <= 20; x++)
        for (int z = -13; z <= 14; z++)
        {
            for (int y = -4; y <= -2; y++) b[P(x, y, z)] = BlockIds.Granite;
            b[P(x, -1, z)] = Soil.Grass(2);
            for (int y = 0; y <= 14; y++) b[P(x, y, z)] = BlockIds.Air;
        }
        for (int x = -10; x <= 5; x++)
        for (int y = 0; y <= 3; y++) b[P(x, y, -5)] = BlockIds.BrickWall;
        BlockPos battery = P(-10, 0, -4), dusk = P(-8, 1, -4), clock = P(-6, 1, -4), thermo = P(-4, 1, -4), stock = P(-2, 1, -4), motion = P(0, 1, -4), chest = P(-2, 0, -4);
        b[battery] = BlockIds.Battery;
        b[P(-10, 1, -4)] = b[P(-10, 2, -4)] = Cables.Make(copper, north);
        for (int x = -9; x <= 0; x++) b[P(x, 2, -4)] = Cables.Make(copper, north);
        foreach (var p in new[] { dusk, clock, thermo, stock, motion }) b[p] = BlockIds.ControlBox;
        b[chest] = BlockIds.Chest;
        // Dämmerungsschalter: darunter die Leitung zur Hoflampe
        var yard = P(-8, 0, 0);
        for (int z = -4; z <= -1; z++) b[P(-8, 0, z)] = Cables.Make(copper, down);
        b[yard] = ElectricLamps.Kinds[3].First;
        b[yard.Offset(0, 1, 0)] = ElectricLamps.Make(ElectricLamps.Kinds[3], Mount.Floor, top: true);
        // Bewegungsmelder: gleich daneben ein Rolltor
        var gate = new List<BlockPos>();
        for (int y = 0; y <= 2; y++)
        for (int x = 1; x <= 3; x++)
        {
            gate.Add(P(x, y, -5));
            b[P(x, y, -5)] = GateRules.Lift(BlockIds.RollGate, 0, open: false, top: y == 2);
        }

        // ---------------- Feld: der Beregner auf dem Wasserrohr, davor der Weg mit dem Kabel ----------------
        BlockPos sprinkler = P(12, 0, 3), moist = P(5, 1, 3), field = P(9, -1, 1);
        var grain = Farming.Crops[0];
        for (int x = 7; x <= 17; x++)
        for (int z = -2; z <= 8; z++)
        {
            if (z == 3 && x < 12) b[P(x, -1, z)] = BlockIds.Gravel;
            else if (x == 12 && z >= 3) b[P(x, -1, z)] = BlockIds.WaterPipe;
            else
            {
                b[P(x, -1, z)] = BlockIds.Farmland;
                if (z % 2 == 0 && x != 12) b[P(x, 0, z)] = (ushort)(grain.FirstStage + (x > 12 ? grain.Stages - 2 : grain.Stages / 2));
            }
        }
        b[sprinkler] = BlockIds.Sprinkler;
        for (int x = 4; x <= 6; x++) b[P(x, 0, 2)] = b[P(x, 1, 2)] = BlockIds.Stone; // Kies könnte hier abrutschen
        var fieldBattery = P(3, 0, 3);
        b[fieldBattery] = BlockIds.Battery;
        b[P(4, 0, 3)] = b[P(6, 0, 3)] = Cables.Make(copper, down);
        b[P(4, 1, 3)] = b[P(6, 1, 3)] = Cables.Make(copper, north);
        b[moist] = BlockIds.ControlBox;
        for (int x = 7; x <= 11; x++) b[P(x, 0, 3)] = Cables.Make(copper, down);
        // Pumpe am Teich, ein Motor treibt sie von oben an
        BlockPos pump = P(12, -1, 9), pumpBattery = P(10, 0, 9);
        b[pump] = Facings.Make(BlockIds.Pump, 0);
        b[P(12, 0, 9)] = PowerNet.Gear(1, 3);
        b[P(11, 0, 9)] = Facings.Make(BlockIds.ElectricMotor, 1);
        b[pumpBattery] = BlockIds.Battery;
        for (int x = 11; x <= 13; x++)
        for (int z = 10; z <= 12; z++) b[P(x, -1, z)] = BlockIds.Water;
        server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
        await Until(() => ControlRules.IsBox(At(motion)) && ControlRules.IsSprinkler(At(sprinkler)) && At(chest) == BlockIds.Chest, 10, "Hof steht");
        server.SetBatteryForTest(battery, 1);
        server.PutInContainerForTest(chest, 0, new ItemStack(ItemIds.Flour, 40));
        server.SetControlRuleForTest(clock, new ControlRule(ControlCondition.Clock, Number: 18 * 2, Until: 6 * 2));
        server.SetControlRuleForTest(thermo, new ControlRule(ControlCondition.Temperature, Number: 18));
        server.SetControlRuleForTest(stock, new ControlRule(ControlCondition.Stock, Item: ItemIds.Flour, Number: 64));
        server.SetControlRuleForTest(motion, new ControlRule(ControlCondition.Motion));
        server.SetControlRuleForTest(moist, new ControlRule(ControlCondition.Moisture));
        var beds = b.Where(p => p.Value == BlockIds.Farmland).Select(p => p.Key).ToList();
        foreach (var p in beds) server.SetMoistureForTest(p, 0.2);

        // ---------------- 1. Die Kästen an der Wand ----------------
        Look(V(-4, 0, 6), V(-4, 1.2, -4));
        await Expect(() => Modern.IsOn(At(thermo)) && Modern.IsOn(At(stock)), 8, "Thermometer (16 °C) und Zählwerk (40 Mehl) schalten nicht ein");
        if (Modern.IsOn(At(dusk)) || Modern.IsOn(At(clock))) Fail("Dämmerungsschalter oder Schaltuhr sind am Mittag an");
        await Picture("steuer_01_wand", V(-4, 0, 0.6), V(-4, 1.3, -4), 1.5);
        await Picture("steuer_02_licht_uhr", V(-7, 0, -2.3), V(-7, 1.2, -4));
        await Picture("steuer_03_thermometer_zaehlwerk", V(-3, 0, -2.3), V(-3, 1.2, -4));
        await Picture("steuer_04_von_der_seite", V(-4.9, 0.2, -2.7), V(-3.9, 1.1, -4));

        // ---------------- 2. Bewegungsmelder und Tor ----------------
        await Expect(() => !Modern.IsOn(At(motion)) || (s.Player.WorldPosition - motion.Center).Length < 7, 3, "Bewegungsmelder");
        Look(V(1, 0, 6), V(1.5, 1.2, -4));
        await Expect(() => gate.All(p => !GateRules.IsOpen(At(p))) && !Modern.IsOn(At(motion)), 12, "das Tor ist nicht zu, obwohl niemand da ist");
        await Seconds(0.5);
        Shot("steuer_05_tor_zu");
        Look(V(1, 0, 0), V(1.2, 1.2, -4));
        await Expect(() => gate.All(p => GateRules.IsOpen(At(p))) && Modern.IsOn(At(motion)), 6, "das Tor geht nicht auf, obwohl jemand kommt");
        await Seconds(0.5);
        Shot("steuer_06_tor_auf");
        await Picture("steuer_07_bewegungsmelder", V(0.3, 0, -2.4), V(0, 1.3, -4));

        // ---------------- 3. Das Fenster ----------------
        async Task Window(BlockPos box, string sentence)
        {
            Look(new Vec3d(box.X + 0.5, feet.Y, box.Z + 2.2), box.Center);
            await Seconds(0.3);
            s.Client.UseBlock(box);
            await Until(() => window.IsOpen && s.Client.Container is { Kind: ContainerKind.ControlBox } c && c.Pos == box, 4, "Fenster des Steuerkastens");
            await Seconds(0.4);
            if (window.ControlSentence != sentence) Fail($"im Fenster steht „{window.ControlSentence}“ statt „{sentence}“");
        }
        void Fits(string what)
        {
            var (rect, scale) = window.FrameForProbe;
            var view = window.GetViewport().GetVisibleRect();
            Note($"{what}: {rect.Size.X:0} × {rect.Size.Y:0}, Maßstab {scale:0.00} bei {view.Size.X:0} × {view.Size.Y:0}");
            if (scale < 0.999f || !view.Encloses(rect)) Fail($"{what} passt nicht ins Bild");
        }
        async Task Shut()
        {
            window.Close();
            await Until(() => s.Client.Container is null, 3, "Fenster zu");
        }
        string Sentence(BlockPos box) => server.ControlRuleForTest(box).Sentence();
        server.SetSlotForTest("Probe", 0, new ItemStack(ItemIds.Flour, 12));
        server.SetSlotForTest("Probe", 1, new ItemStack(ItemIds.Bread, 3));
        server.SetSlotForTest("Probe", 2, new ItemStack(ItemIds.IronPlate, 8));

        await Window(stock, Sentence(stock));
        Fits("Vorrat");
        Shot("steuer_08_fenster_vorrat");
        window.OpenControlGap(3);
        await Seconds(0.3);
        Shot("steuer_09_fenster_gegenstand");
        window.ShowRecipeOf(ItemIds.Bread); // wie ein Klick in die Liste rechts
        await Expect(() => server.ControlRuleForTest(stock).Item == ItemIds.Bread && window.ControlSentence.Contains(ItemRegistry.Get(ItemIds.Bread).Name), 3, "der Gegenstand aus der Liste kommt nicht in den Satz");
        window.OpenControlGap(1);
        await Seconds(0.3);
        Fits("Auswahl der Bedingung");
        Shot("steuer_10_fenster_bedingung");
        s.Client.ControlEdit(ControlField.Condition, (int)ControlCondition.Clock * 2);
        window.OpenControlGap(0);
        await Expect(() => window.ControlSentence == "Wenn die Uhr zwischen 18:00 und 6:00 zeigt, dann an, sonst aus.", 3, "der Satz für die Uhrzeit steht nicht da");
        await Seconds(0.2);
        Shot("steuer_11_fenster_uhrzeit");
        await Shut();

        // auf einem kleinen Bildschirm
        var size = s.GetWindow().Size;
        s.GetWindow().Size = new Vector2I(1280, 720);
        await Window(thermo, Sentence(thermo));
        window.OpenControlGap(1);
        await Seconds(0.5);
        Fits("Fenster bei 1280 × 720");
        Shot("steuer_12_fenster_1280");
        window.OpenControlGap(2);
        await Seconds(0.3);
        Shot("steuer_12b_fenster_an_aus");
        await Shut();
        await Window(moist, Sentence(moist));
        Shot("steuer_12c_fenster_feuchte");
        await Shut();
        s.GetWindow().Size = size;
        server.ClearInventoryForTest("Probe");

        // ---------------- 4. Das Feld ----------------
        Look(V(6, 0, 7), V(12, 0, 3));
        await Seconds(1);
        if (ControlRules.IsRaining(At(sprinkler))) Fail("der Beregner läuft ohne Strom");
        await Picture("steuer_13_beregner_steht", V(10.4, 0, 5.4), V(12, 0.4, 3));
        server.SetBatteryForTest(fieldBattery, 1);
        server.SetBatteryForTest(pumpBattery, 1);
        await Expect(() => Modern.IsOn(At(moist)) && ControlRules.IsRaining(At(sprinkler)), 12, $"trockenes Feld: der Beregner läuft nicht (Wasser {server.WaterAt(sprinkler)}, Strom {server.GridAt(sprinkler)})");
        Look(V(5.4, 2.4, 9), V(12, 0, 2.6));
        await Seconds(2.2);
        float before = s.Sprinklers.AngleAt(sprinkler) ?? -1;
        Shot("steuer_14_beregner_laeuft");
        await Seconds(0.5);
        if (before < 0 || s.Sprinklers.AngleAt(sprinkler) is not { } after || after <= before) Fail("der Kopf dreht sich nicht");
        if (s.Sprinklers.Drops < 40) Fail($"es fliegen nur {s.Sprinklers.Drops} Tropfen");
        Shot("steuer_15_beregner_dreht");
        await Picture("steuer_16_beregner_nah", V(10.3, 0, 5), V(12, 0.7, 3));
        await Picture("steuer_17_feuchtefuehler", V(5.2, 0, 5), V(5, 1.1, 3));
        double wet = server.SoilDetailsAt(field)?.Moisture ?? 0;
        if (wet < 0.25) Fail($"der Acker wird nicht feucht ({wet:0.00})");
        Note($"Acker nach dem Beregnen: {wet * 100:0} % feucht");
        foreach (var p in beds) server.SetMoistureForTest(p, 1);
        await Expect(() => !Modern.IsOn(At(moist)) && !ControlRules.IsRaining(At(sprinkler)), 6, "das Feld ist nass, aber der Beregner läuft weiter");

        // ---------------- 5. Frost ----------------
        foreach (var p in beds) server.SetMoistureForTest(p, 0.2);
        server.AirTemperatureForTest = -6;
        await Expect(() => At(sprinkler) == ControlRules.SprinklerState(false, SprinklerWant.Warmth), 12, "bei Frost liegt kein Reif auf dem Beregner");
        await Picture("steuer_18_beregner_frost", V(10.6, 0, 4.6), V(12, 0.6, 3));
        server.AirTemperatureForTest = 16;

        // ---------------- 6. Nacht: die Hoflampe brennt ----------------
        await SetHour(23);
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 50);
        Look(V(-4.5, 0, 5), V(-7.4, 1.2, -4));
        await Expect(() => Modern.IsOn(At(dusk)) && Modern.IsOn(At(clock)) && ElectricLamps.IsOn(At(yard.Offset(0, 1, 0))), 8, "nachts brennt die Hoflampe nicht");
        await Seconds(1);
        Shot("steuer_19_nacht");
        await Picture("steuer_20_nacht_nah", V(-7, 0, -2.2), V(-7, 1.2, -4));
        await SetHour(12);

        // ---------------- 7. In der Hand und als Symbol ----------------
        server.SetSlotForTest("Probe", 0, new ItemStack(BlockIds.ControlBox, 1));
        server.SetSlotForTest("Probe", 1, new ItemStack(BlockIds.Sprinkler, 1));
        s.Client.SelectSlot(0);
        await Picture("steuer_21_hand_kasten", V(-4, 0, 3), V(-4, 1.2, -4), 1.2);
        s.Client.SelectSlot(1);
        await Picture("steuer_22_hand_beregner", V(-4, 0, 3), V(-4, 1.2, -4), 1.2);
        server.AirTemperatureForTest = null;
        server.ClearInventoryForTest("Probe");

        // ---------------- 8. Lexikon ----------------
        foreach (var (item, page) in new[] { (BlockIds.ControlBox, "guide:steuerkasten"), (BlockIds.Sprinkler, "guide:beregner") })
        {
            var help = Selfcraft.Core.Help.Lexicon.HelpFor(item);
            if (help != page) Fail($"das Fragezeichen führt zu {help} statt zu {page}");
            s.OpenLexicon(page);
            await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == page, 3, $"Artikel {page}");
            for (int part = 1; part <= 6; part++)
            {
                await Seconds(0.4);
                if (s.LexiconScreen.Overflow() is { } overflow) Fail($"{page}: {overflow}");
                Shot($"steuer_23_lexikon_{page[6..]}_{part}");
                if (!s.LexiconScreen.ScrollForProbe(620)) break;
            }
            s.CloseLexicon();
            await Until(() => !s.LexiconScreen.IsOpen, 3, "Lexikon schließt");
        }
    }
}

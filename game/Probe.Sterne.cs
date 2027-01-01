using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Paket Himmel: Sternhimmel, Fernrohr und Sternkarte, danach der Sandsturm.</summary>
public partial class Probe
{
    private async Task At(GameSession s, double days)
    {
        s.Server!.SetTotalDaysForTest(days);
        await Until(() => Math.Abs(s.Client.Calendar.TotalDays - days) < 0.02, 10, "Uhr gestellt");
        await Seconds(0.4);
    }

    private async Task StarLook(GameSession s)
    {
        var server = s.Server!;
        ClearDay(s);
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);
        server.ClearInventoryForTest("Probe");
        var feet = s.Player.WorldPosition.ToBlockPos();
        feet = new BlockPos(feet.X, Math.Max(feet.Y, server.Generator.SurfaceHeight(feet.X, feet.Z) + 12), feet.Z);
        var b = new List<(BlockPos, ushort)>();
        for (int x = -7; x <= 7; x++)
        for (int z = -7; z <= 7; z++)
        {
            b.Add((feet.Offset(x, -1, z), BlockIds.Planks));
            for (int y = 0; y <= 6; y++) b.Add((feet.Offset(x, y, z), BlockIds.Air));
        }
        for (int x = 2; x <= 5; x++)
        for (int y = 0; y <= 2; y++) b.Add((feet.Offset(x, y, -5), BlockIds.Planks));
        b.Add((feet.Offset(-2, 0, -3), SkyIds.Telescope));
        b.Add((feet.Offset(3, 1, -4), SkyIds.StarMap));
        server.SetBlocks([.. b]);
        var stand = Spot(feet, 0, 0.05, 1);
        s.Player.Teleport(stand);
        await Until(() => s.Client.World.GetBlock(feet.Offset(-2, 0, -3)) == SkyIds.Telescope, 20, "Terrasse");
        await Seconds(1);
        LookFrom(s, Spot(feet, 0.5, 0.05, 0.5), Spot(feet, 0.5, 0.8, -4));
        await Seconds(0.6);
        Shot("sterne_00_tag_terrasse");
        await Closeup(s, () => (s.Renderer.ToLocal(Spot(feet, -0.4, 1.5, -1.6)), s.Renderer.ToLocal(Spot(feet, -2, 0.9, -3))), "sterne_00_fernrohr", 45);
        await Closeup(s, () => (s.Renderer.ToLocal(Spot(feet, 3.3, 1.7, -2.7)), s.Renderer.ToLocal(Spot(feet, 3, 1.4, -4.4))), "sterne_00_karte", 45);

        // ---- Der Himmel in einer Herbstnacht ohne Mond
        var cal = s.Client.Calendar;
        double start = Math.Floor(cal.TotalDays), dark = Enumerable.Range(0, cal.DaysPerYear).Select(i => start + i + 23.0 / 24)
            .First(t => { var c = new GameCalendar(cal.DayLengthMinutes, cal.DaysPerMonth) { TotalDays = t }; return SkyCycle.ToMoon(c).Y < -0.2 && c.YearFraction is > 0.55 and < 0.85; });
        await At(s, dark);
        await Seconds(1);
        Note($"Sterne: {cal.DayOfMonth}. {cal.MonthName} {cal.ClockText}, Breite {s.Client.Latitude:0.0}, gezeigt {s.Skies.ShownLatitude:0.0}, Sicht {Stars.Seeing(cal, s.Client.Weather):0.00}, hoch stehen "
            + string.Join(", ", Stars.Above(s.Client.Latitude, cal, 25).Select(f => $"{f.Figure.Name} {f.Height:0}°")));
        foreach (var (name, yaw, pitch) in new[] { ("nord", 0.0, 0.72), ("ost", -Math.PI / 2, 0.5), ("sued", Math.PI, 0.5), ("west", Math.PI / 2, 0.5), ("oben", Math.PI, 1.45) })
            await FarShot(s, "sterne_01_" + name, yaw, pitch);
        double turn = Stars.Sidereal(cal);
        var bulge = Stars.ToWorld(Stars.Bulge, s.Skies.ShownLatitude, turn);
        await FarShot(s, "sterne_02_milchstrasse", Math.Atan2(-bulge.X, -bulge.Z), 0.6);
        // Der Pol steht so hoch wie die Breite
        var pole = Stars.ToWorld((Stars.Pole.X, Stars.Pole.Y, Stars.Pole.Z), s.Skies.ShownLatitude, turn);
        if (Math.Abs(Math.Asin(pole.Y) * 180 / Math.PI - s.Skies.ShownLatitude) > 2 || pole.Z > 0) Fail("Der Polarstern steht nicht im Norden");

        // ---- Sternschnuppe
        for (double t = dark; t < dark + 0.2; t += 0.00005)
        {
            var c = new GameCalendar(cal.DayLengthMinutes, cal.DaysPerMonth) { TotalDays = t };
            if (Stars.MeteorNow(c) is not { Light: > 0.8f, Share: < 0.1 } m) continue;
            (s.Player.Body.Yaw, s.Player.Body.Pitch) = (Math.Atan2(-(m.From.X + m.To.X), -(m.From.Z + m.To.Z)), Math.Asin((m.From.Y + m.To.Y) / 2));
            await At(s, t - 0.0008);
            bool seen = false;
            var end = DateTime.UtcNow.AddSeconds(6);
            while (!seen && DateTime.UtcNow < end)
            {
                await Frame();
                seen = Stars.MeteorNow(s.Client.Calendar) is { Share: > 0.4 and < 0.75, Light: > 0.8f };
            }
            Note($"Sternschnuppe gesehen: {seen}");
            Shot("sterne_03_sternschnuppe");
            break;
        }

        // ---- Fernrohr, mit der rechten Taste
        await At(s, dark);
        GunLook(s, Spot(feet, -2, 0.05, -1.4), Spot(feet, -2, 0.7, -3));
        await Seconds(0.5);
        Shot("sterne_04_vor_dem_fernrohr");
        RightMouse(true);
        await Seconds(0.08);
        RightMouse(false);
        await Until(() => s.TelescopeScreen.IsOpen, 3, "Fernrohr offen");
        await Seconds(0.3);
        if (!s.TelescopeScreen.IsOpen) Fail("Das Fernrohr schließt sich gleich wieder");
        void Aim((double X, double Y, double Z) d)
        {
            var w = Stars.ToWorld(d, s.Skies.ShownLatitude, Stars.Sidereal(s.Client.Calendar));
            s.Player.AimTelescope(Math.Atan2(-w.X, -w.Z), Math.Asin(w.Y));
        }
        var high = Stars.Above(s.Client.Latitude, cal, 15).ToArray();
        for (int i = 0; i < Math.Min(3, high.Length); i++)
        {
            Aim(high[i].Figure.Middle);
            s.TelescopeScreen.ZoomForTest(i == 0 ? 30 : 24);
            await Seconds(0.5);
            Shot($"sterne_05_rohr_{high[i].Figure.Key}");
            if (s.TelescopeScreen.NamesForTest == 0) Fail($"Fernrohr: kein Name bei {high[i].Figure.Name}");
        }
        foreach (var p in Stars.Planets)
        {
            // die nächste dunkle Stunde, in der er hoch genug steht
            var when = Enumerable.Range(0, cal.DaysPerYear * 12).Select(i => dark + i / 12.0).Cast<double?>().FirstOrDefault(t =>
            {
                var c = new GameCalendar(cal.DayLengthMinutes, cal.DaysPerMonth) { TotalDays = t!.Value };
                return c.SunElevation < -0.15 && Stars.ToWorld(Stars.At(p, c), s.Skies.ShownLatitude, Stars.Sidereal(c)).Y > 0.15;
            });
            if (when is not { } at) { Note($"{p.Name}: nicht zu sehen"); continue; }
            await At(s, at);
            Aim(Stars.At(p, s.Client.Calendar));
            s.TelescopeScreen.ZoomForTest(Ui.TelescopeScreen.Narrowest);
            await Seconds(0.4);
            Aim(Stars.At(p, s.Client.Calendar));
            await Seconds(0.15);
            Shot($"sterne_06_planet_{p.Key}");
        }
        await At(s, dark);
        GunMouse(MouseButton.WheelUp, true);
        GunMouse(MouseButton.WheelUp, false);
        await Seconds(0.2);
        Note($"Fernrohr nach einmal Drehen: {s.TelescopeScreen.Fov:0.0}°");
        Aim(high[0].Figure.Middle);
        s.TelescopeScreen.ZoomForTest(28);
        await InAllSizes("sterne_07_rohr", () => null);
        RightMouse(true);
        await Seconds(0.08);
        RightMouse(false);
        await Until(() => !s.TelescopeScreen.IsOpen && !s.Player.AtTelescope, 3, "Fernrohr zu");
        await Seconds(0.3);
        if (s.TelescopeScreen.IsOpen) Fail("Das Fernrohr geht gleich wieder auf");

        // ---- Karte zeichnen: vier Sekunden halten
        server.SetSlotForTest("Probe", 0, new ItemStack(SkyIds.BlankChart, 1));
        s.Client.SelectSlot(0);
        await Until(() => s.Client.Inventory[0].Id == SkyIds.BlankChart, 3, "leere Karte");
        s.Player.Teleport(stand);
        (s.Player.Body.Yaw, s.Player.Body.Pitch) = (0.4, 0.6);
        await Seconds(0.8);
        Shot("sterne_08_leere_karte_in_der_hand");
        RightMouse(true);
        await Seconds(2);
        Note($"Zeichnen nach 2 s: {s.Player.ChartProgress:0.00}");
        Shot("sterne_08_zeichnen");
        await Until(() => Enumerable.Range(0, 9).Any(i => s.Client.Inventory[i].Id == SkyIds.StarMap), 8, "Sternkarte gezeichnet");
        await Seconds(0.8);
        if (s.StarChartScreen.IsOpen) Fail("Die Sternkarte geht von selbst auf, solange die Taste noch gehalten wird");
        RightMouse(false);
        int slot = Enumerable.Range(0, 9).First(i => s.Client.Inventory[i].Id == SkyIds.StarMap);
        s.Client.SelectSlot(slot);
        await Seconds(0.6);
        Shot("sterne_09_karte_in_der_hand");
        RightMouse(true);
        await Seconds(0.08);
        RightMouse(false);
        await Until(() => s.StarChartScreen.IsOpen, 3, "Sternkarte offen");
        await Seconds(0.4);
        if (s.StarChartScreen.ShownForTest < 5) Fail($"Sternkarte: nur {s.StarChartScreen.ShownForTest} Bilder");
        Shot("sterne_10_karte");
        s.StarChartScreen.MarkForTest(Stars.Figures.ToList().IndexOf(high[0].Figure));
        await InAllSizes("sterne_11_karte", () => s.StarChartScreen.DiscForTest);
        await Tap(Key.Escape);
        await Until(() => !s.StarChartScreen.IsOpen, 3, "Sternkarte zu");

        foreach (string page in new[] { "sterne", "gezeiten", "sandsturm" })
        {
            s.OpenLexicon("guide:" + page);
            await Seconds(0.8);
            Shot("sterne_12_lexikon_" + page);
        }
        s.CloseLexicon();
        ClearDay(s);
        await Seconds(0.5);
    }

    private async Task SandLook(GameSession s)
    {
        var server = s.Server!;
        var home = s.Player.WorldPosition;
        ClearDay(s);
        s.Client.SendChat("/wetter natur");
        server.NaturalWeatherForTest = true;
        await Until(() => s.Client.NaturalWeather && s.Client.WeatherField is not null, 10, "natürliches Wetter");
        var (gen, field) = (server.Generator, server.WeatherField);
        int warm = ProbeScenery.Latitude(server.Climate, (int)home.X, (int)home.Z, 24);
        if (ProbeScenery.Overlook(gen, (int)home.X, warm, 6000, (x, z) => gen.ZoneAt(x, z) == ClimateZone.Desert, calm: true, lift: 4) is not { } view) { Fail("keine Wüste gefunden"); return; }
        var stand = new Vec3d(view.Feet.X + 0.5, view.Feet.Y, view.Feet.Z + 0.5);
        // ---- Die Wand kommt: ein Tag, an dem der Sturm hier mittags ankommt
        var cal = s.Client.Calendar;
        double first = Math.Floor(cal.TotalDays) + 1;
        double arrive = -1;
        for (int i = 0; i < 5 * 24 * 20 * cal.DaysPerYear && arrive < 0; i++)
        {
            double t = first + i / 480.0, hour = (t - Math.Floor(t)) * 24;
            if (hour is < 11 or > 15 || field.Front(view.Feet.X, view.Feet.Z, t) < 0.80 || Enumerable.Range(1, 12).Any(k => field.Front(view.Feet.X, view.Feet.Z, t - k / 96.0) > 0.76)) continue;
            arrive = t;
        }
        if (arrive < 0) { Fail("kein Sandsturm am Mittag gefunden"); return; }
        double yaw = WeatherField.Heading(arrive) + Math.PI;
        await At(s, arrive - 0.15);
        await ReachFar(s, stand);
        int n = 0;
        foreach (double hours in new[] { -2.5, -1.2, -0.5, -0.2, 0.0, 0.4 })
        {
            await At(s, arrive + hours / 24);
            await Seconds(1.2);
            s.Weather.SettleForTest();
            s.Weather.SettleSandForTest();
            await RainReady(s);
            s.Weather.SettleSandForTest();
            await Seconds(0.4);
            Note($"Sandsturm {hours:0.0} h: Front {field.Front(stand.X, stand.Z, cal.TotalDays):0.000}, Staub {s.Client.Weather.Dust:0.00}, Wand {s.FarRain.DustForTest}, Sicht {s.Skies.SightEnd:0}, {SkyNote(s)}");
            await FarShot(s, $"sand_0{++n}_wand", yaw, 0.1);
            if (n is 2 or 3) await FarShot(s, $"sand_0{n}_seite", yaw + 1.2, 0.1);
        }
        await At(s, arrive - 1.2 / 24);
        await Seconds(1);
        s.Weather.SettleSandForTest();
        await RainReady(s);
        await Compare(s, "Sandwand", yaw, 0.1, on => s.FarRain.HiddenForTest = !on);

        // ---- Mittendrin
        s.Client.SendChat("/wetter sandsturm");
        s.Client.SendChat("/zeit 12");
        server.RemoveCreaturesNearForTest(stand, 60);
        await Until(() => s.Client.Weather.Dust > 0.5f, 10, "Sandsturm");
        var feet = view.Feet.Offset(0, -4, 0);
        var b = new List<(BlockPos, ushort)>();
        for (int x = -6; x <= 6; x++)
        for (int z = -9; z <= 3; z++)
        {
            b.Add((feet.Offset(x, -1, z), x is >= -3 and <= 3 ? Paths.Stone : BlockIds.Sand));
            for (int y = 0; y <= 4; y++) b.Add((feet.Offset(x, y, z), BlockIds.Air));
        }
        for (int x = -3; x <= 3; x++)
        for (int y = 0; y <= 2; y++) b.Add((feet.Offset(x, y, -7), BlockIds.Planks));
        server.SetBlocks([.. b]);
        var near = Spot(feet, 0, 0.05, 1);
        s.Player.Teleport(near);
        await Until(() => s.Client.World.GetBlock(feet.Offset(0, 0, -7)) == BlockIds.Planks, 30, "Mauer");
        await Seconds(2);
        s.Weather.SettleSandForTest();
        GunLook(s, near, Spot(feet, 0, 1.2, -7));
        await Seconds(1.5);
        Shot("sand_10_mittendrin");
        await FarShot(s, "sand_11_weite", yaw, 0.02);
        await FarShot(s, "sand_11_himmel", yaw + 2, 0.6);
        await Compare(s, "Sand in der Luft", yaw, 0, on => s.Weather.SandHiddenForTest = !on);
        server.SetArmorForTest("Probe", Wardrobe.Info(SkyIds.SandGoggles)!.Slot, SkyIds.SandGoggles);
        await Seconds(1.5);
        await FarShot(s, "sand_12_mit_brille", yaw, 0.02);
        Note($"Sicht mit Brille {s.Skies.SightEnd:0}, Leben {s.Client.Stats?.Health:0.0}, Atem {server.SandBreathForTest("Probe"):0.0}");

        // ---- Sandlagen und Besen
        server.DriftForTest(feet.Offset(0, 0, -3), 6);
        await Seconds(1.5);
        int lie = b.Count(p => SkyIds.IsDrift(s.Client.World.GetBlock(p.Item1)));
        Note($"Sandlagen: {lie}");
        if (lie < 6) Fail("Der Sturm hat keinen Sand liegen lassen");
        GunLook(s, near, Spot(feet, 0, 0, -3.5));
        await Seconds(0.6);
        Shot("sand_13_lagen_im_sturm");
        s.Client.SendChat("/wetter klar");
        await Until(() => s.Client.Weather.Dust < 0.01f, 10, "klar");
        s.Weather.SettleSandForTest();
        server.SetSlotForTest("Probe", 0, new ItemStack(SkyIds.Broom, 1));
        s.Client.SelectSlot(0);
        await Seconds(1.2);
        Shot("sand_14_lagen_und_besen");
        var drift = b.Select(p => p.Item1).Where(p => SkyIds.IsDrift(s.Client.World.GetBlock(p)) && p.Z < feet.Z && p.Z > feet.Z - 4).OrderBy(p => Math.Abs(p.X - feet.X)).First();
        GunLook(s, near, new Vec3d(drift.X + 0.5, drift.Y, drift.Z + 0.5));
        await Seconds(0.3);
        RightMouse(true);
        await Seconds(0.08);
        RightMouse(false);
        await Seconds(0.12);
        Shot("sand_15_fegen");
        await Until(() => !SkyIds.IsDrift(s.Client.World.GetBlock(drift)), 4, "weggefegt");
        await Seconds(0.4);
        Shot("sand_16_gefegt");

        // ---- Die neuen Dinge am Boden und im Rucksack
        ushort[] things = [SkyIds.Broom, SkyIds.SandGoggles, SkyIds.Lugworm, SkyIds.BlankChart, SkyIds.StarMap, SkyIds.Telescope];
        for (int i = 0; i < things.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(things[i], 1));
        await Seconds(0.5);
        for (int i = 0; i < things.Length; i++)
        {
            s.Client.SelectSlot(i);
            await Seconds(0.7);
            Shot($"sand_17_hand_{i}");
        }
        s.SetInventoryOpen(true);
        await Seconds(0.8);
        Shot("sand_18_rucksack");
        s.SetInventoryOpen(false);
        for (int i = 0; i < things.Length; i++)
        {
            s.Client.SelectSlot(i);
            await Seconds(0.15);
            GunLook(s, Spot(feet, -2.5 + i, 0.05, 0), Spot(feet, -2.5 + i, 0.2, -2));
            await Seconds(0.15);
            s.Client.Drop(wholeStack: true);
        }
        await Seconds(0.9);
        await Closeup(s, () => (s.Renderer.ToLocal(Spot(feet, 0, 2.4, 0.4)), s.Renderer.ToLocal(Spot(feet, 0, 0, -2.6))), "sand_19_am_boden", 60);

        // ---- Nachts im Sturm
        s.Client.SendChat("/wetter sandsturm");
        s.Client.SendChat("/zeit 23");
        await Until(() => s.Client.Weather.Dust > 0.5f, 10, "Sandsturm");
        await Seconds(1);
        s.Weather.SettleSandForTest();
        await FarShot(s, "sand_20_nacht", yaw, 0.05);
        server.NaturalWeatherForTest = false;
        ClearDay(s);
        await ReachPlace(s, home);
    }
}

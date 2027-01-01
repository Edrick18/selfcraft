using System;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Paket Himmel: Ebbe und Flut, Sandsturm, Sternhimmel. Bilder zum Ansehen und Messwerte.</summary>
public partial class Probe
{
    /// <summary>Ein flacher Strand: je Himmelsrichtung, wie weit das Wasser bis drei Blöcke tief ist; der breiteste gewinnt.</summary>
    private static (int X, int Z, double Yaw, int Wide)? WideShore(TerrainGenerator gen, Vec3d home, int reach = 3000)
    {
        (int X, int Z, double Yaw, int Wide)? best = null;
        for (int dz = -reach; dz <= reach; dz += 60)
        for (int dx = -reach; dx <= reach; dx += 60)
        {
            int x = (int)home.X + dx, z = (int)home.Z + dz;
            if (!Flat(x, z)) continue;
            for (int k = 0; k < 8; k++)
            {
                double a = k * Math.PI / 4;
                var (sx, sz) = (Math.Cos(a), Math.Sin(a));
                int back = 0, wide = 0;
                while (back < 40 && Flat(x - (int)(sx * back), z - (int)(sz * back))) back++;
                var shore = gen.GroundAt(x - (int)(sx * back), z - (int)(sz * back));
                if (shore.Flooded || shore.Height > WorldConstants.SeaLevel + 3) continue;
                while (wide < 60 && Flat(x + (int)(sx * wide), z + (int)(sz * wide))) wide++;
                int deep = 0;
                for (int i = 0; i < 60; i++)
                    if (gen.GroundAt(x + (int)(sx * (wide + i)), z + (int)(sz * (wide + i))) is { Flooded: true }) deep++;
                if (deep < 58 || wide + back > 45 || best is { } b && wide + back <= b.Wide) continue;
                best = (x - (int)(sx * back), z - (int)(sz * back), Math.Atan2(-sx, -sz), wide + back);
            }
        }
        return best;

        bool Flat(int x, int z)
        {
            var g = gen.GroundAt(x, z);
            return g.Flooded && g.Water == WorldConstants.SeaLevel && g.Water - g.Height <= 2 && !gen.IsRiver(x, z)
                && gen.TideCornersOf(x >> 5, z >> 5).At((x & 31) + 0.5, (z & 31) + 0.5) is { Share: > 0.97, Mean: > 7 };
        }
    }

    /// <summary>Eine Stelle, an der ein Fluss auf Meereshöhe auf Meer trifft, das sinkt.</summary>
    private static (int X, int Z)? Mouth(Selfcraft.Core.Gen.TerrainGenerator gen, Vec3d home)
    {
        for (int ring = 0; ring < 6000; ring += 24)
        for (int k = 0; k < Math.Max(1, ring / 6); k++)
        {
            double a = k * Math.Tau / Math.Max(1, ring / 6);
            int x = (int)(home.X + Math.Cos(a) * ring), z = (int)(home.Z + Math.Sin(a) * ring);
            if (!gen.IsRiver(x, z) || gen.GroundAt(x, z) is not { Flooded: true, Water: WorldConstants.SeaLevel }) continue;
            for (int i = 0; i < 8; i++)
            {
                int wx = x + (int)(Math.Cos(i * Math.PI / 4) * 36), wz = z + (int)(Math.Sin(i * Math.PI / 4) * 36);
                if (gen.GroundAt(wx, wz) is { Flooded: true, Water: WorldConstants.SeaLevel } && !gen.IsRiver(wx, wz) && gen.TideCornersOf(wx >> 5, wz >> 5).At((wx & 31) + 0.5, (wz & 31) + 0.5).Share > 0.9) return (wx, wz);
            }
        }
        return null;
    }

    /// <summary>Stellt die Uhr auf den ersten Hoch- oder Niedrigstand einer Springtide nach <paramref name="from"/> Uhr.</summary>
    private async Task<double> SetTide(GameSession s, bool high, double from, double till)
    {
        var cal = s.Client.Calendar;
        double best = 0, level = high ? -9 : 9;
        for (double t = Math.Floor(cal.TotalDays) + 1; t < Math.Floor(cal.TotalDays) + 1 + cal.DaysPerMonth * 2; t += 0.004)
        {
            double hour = (t - Math.Floor(t)) * 24, now = Tides.DropAt(t, cal.DaysPerMonth);
            if (hour < from || hour > till || !(high ? now > level + 0.002 : now < level - 0.002)) continue;
            (best, level) = (t, now);
        }
        s.Server!.SetTotalDaysForTest(best);
        await Until(() => Math.Abs(s.Client.Calendar.TotalDays - best) < 0.01, 10, "Uhr gestellt");
        await Seconds(1);
        Note($"Gezeiten: {cal.DayOfMonth}. {cal.MonthName} {cal.ClockText}, gerechnet {level:0.00}, im Spiel {s.Client.World.Tide.Drop:0.00}, beim Server {s.Server!.TideForTest.Drop:0.00}, Frostgrenze {s.Client.World.Tide.Frost:0.0} °C");
        return level;
    }

    private async Task TideLook(GameSession s)
    {
        var gen = s.Server!.Generator;
        var home = s.Player.WorldPosition;
        ClearDay(s);
        if (WideShore(gen, home) is not { } shore) { Fail("Gezeiten: kein flacher Strand gefunden"); return; }
        Note($"Gezeiten: Strand bei ({shore.X}, {shore.Z}), Flachwasser {shore.Wide} Blöcke breit");
        var stand = new Vec3d(shore.X + 0.5 + Math.Sin(shore.Yaw) * 4, WorldConstants.SeaLevel + 6, shore.Z + 0.5 + Math.Cos(shore.Yaw) * 4);
        await ReachFar(s, stand);
        foreach (bool high in new[] { true, false })
        {
            string name = high ? "flut" : "ebbe";
            await SetTide(s, high, 9, 17);
            await FarShot(s, $"gezeiten_{name}", shore.Yaw, -0.28);
            await FarShot(s, $"gezeiten_{name}_seite", shore.Yaw + 1.1, -0.2);
            await FarShot(s, $"gezeiten_{name}_grund", shore.Yaw, -0.9);
            await ReachFar(s, stand + new Vec3d(0, 34, 0));
            await FarShot(s, $"gezeiten_{name}_oben", shore.Yaw, -0.5);
            await ReachFar(s, stand);
            double? level = Selfcraft.Core.World.Waters.SurfaceAt(s.Client.World, shore.X - Math.Sin(shore.Yaw) * (shore.Wide + 14), WorldConstants.SeaLevel, shore.Z - Math.Cos(shore.Yaw) * (shore.Wide + 14));
            Note($"Gezeiten {name}: Fläche draußen {level:0.00}");
        }
        // Auf dem Watt stehen
        var flat = new Vec3d(shore.X + 0.5 - Math.Sin(shore.Yaw) * (shore.Wide * 0.6), WorldConstants.SeaLevel + 0.2, shore.Z + 0.5 - Math.Cos(shore.Yaw) * (shore.Wide * 0.6));
        await ReachFar(s, flat);
        await FarShot(s, "watt_im", shore.Yaw, -0.2);
        await FarShot(s, "watt_boden", shore.Yaw + 2.4, -0.7);
        // Was unter dem Fadenkreuz liegt (der Rahmen muss zum Ding passen)
        foreach (double turn in new[] { 0, 2.4, 4.1 })
        {
            (s.Player.Body.Yaw, s.Player.Body.Pitch) = (shore.Yaw + turn, -0.7);
            await Seconds(0.4);
            if (s.Player.Target is { } t) Note($"Watt, Blick {turn:0.0}: {BlockRegistry.Get(s.Client.World.GetBlock(t.Block)).Name} ({s.Client.World.GetBlock(t.Block)}) bei {t.Block}, Füllung {Waters.Fill(s.Client.World, t.Block.X, t.Block.Y, t.Block.Z):0.00}");
        }
        // Funde, die die Ebbe freilegt
        var mid = flat.ToBlockPos();
        for (int i = 0; i < 12; i++) s.Server!.ShoreForTest(mid, 10);
        await Seconds(1.5);
        var finds = Enumerable.Range(-10, 21).SelectMany(x => Enumerable.Range(-10, 21).SelectMany(z => Enumerable.Range(-3, 5).Select(y => mid.Offset(x, y, z)))).Where(p => Selfcraft.Core.Content.SkyIds.IsFlotsam(s.Client.World.GetBlock(p))).ToArray();
        Note($"Funde im Watt: {finds.Length}");
        if (finds.Length == 0) Fail("Die Ebbe hat nichts freigelegt");
        foreach (var kind in finds.GroupBy(p => s.Client.World.GetBlock(p)))
        {
            var at = kind.MinBy(p => (p.Center - flat).Length);
            await Closeup(s, () => (s.Renderer.ToLocal(new Vec3d(at.X + 1.5, at.Y + 1.1, at.Z + 1.6)), s.Renderer.ToLocal(new Vec3d(at.X + 0.5, at.Y + 0.1, at.Z + 0.5))), $"watt_fund_{kind.Key}", 45);
        }
        await FarShot(s, "watt_funde", shore.Yaw, -0.35);
        // Unter Wasser bei Ebbe, dann eine Flussmündung
        var deep = new Vec3d(shore.X + 0.5 - Math.Sin(shore.Yaw) * (shore.Wide + 20), WorldConstants.SeaLevel - 4, shore.Z + 0.5 - Math.Cos(shore.Yaw) * (shore.Wide + 20));
        for (int i = 0; i < 80 && gen.GroundAt((int)deep.X, (int)deep.Z).Height > WorldConstants.SeaLevel - 6; i++) deep += new Vec3d(-Math.Sin(shore.Yaw), 0, -Math.Cos(shore.Yaw));
        deep = new Vec3d(deep.X, gen.GroundAt((int)deep.X, (int)deep.Z).Height + 1.1, deep.Z);
        await ReachFar(s, deep);
        await FarShot(s, "gezeiten_ebbe_tauchen", shore.Yaw + Math.PI, 0.25);
        if (Mouth(gen, home) is { } mouth)
        {
            Note($"Gezeiten: Mündung bei ({mouth.X}, {mouth.Z})");
            await ReachFar(s, new Vec3d(mouth.X + 0.5, WorldConstants.SeaLevel + 26, mouth.Z + 0.5));
            for (int k = 0; k < 4; k++) await FarShot(s, $"gezeiten_ebbe_muendung_{k}", k * Math.PI / 2, -0.8);
        }
        else Note("Gezeiten: keine Flussmündung in der Nähe");
        await ReachPlace(s, home);
    }
}

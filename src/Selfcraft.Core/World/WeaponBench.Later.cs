using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

public static partial class WeaponBench
{
    /// <summary>
    /// Waffen, Griffe und Patronen ab der Industrie. Die genauen Teile kommen fertig von den Maschinen (<see cref="GunMachining"/>); hier werden sie nur noch
    /// zusammengesetzt. Zeiten und Mengen vorläufig (Claude).
    /// </summary>
    private static IEnumerable<BenchPlan> Later()
    {
        // ---------------- Waffen ----------------
        static BenchStep Works(string name, double seconds, params ushort[] parts) => new(name, BenchTool.Hammer, seconds, [.. parts.Select(p => (p, 1))]);
        static BenchStep Close(int screws, int triggers = 1) => new("Abzug einsetzen und verschrauben", BenchTool.Hammer, 5, (ItemIds.TriggerGroup, triggers), (ItemIds.Screws, screws));
        static BenchPlan Steel(ushort gun, double seconds, params BenchStep[] rest) => Gun(gun, seconds, rest) with { RepairWith = ItemIds.SteelPlate };

        yield return Steel(ItemIds.Revolver, 5, Works("Trommel einsetzen", 6, ItemIds.SteelFrame, ItemIds.GunCylinder), Close(2));
        yield return Steel(ItemIds.HeavyRevolver, 5, Works("Trommel einsetzen", 7, ItemIds.SteelFrame, ItemIds.GunCylinder, ItemIds.SteelPlate), Close(4));
        yield return Steel(ItemIds.DoubleShotgun, 6, Works("Verschluss anpassen", 7, ItemIds.BreakBreech), Close(4, triggers: 2));
        yield return Steel(ItemIds.LeverRifle, 6, Works("Hebelwerk und Röhre einsetzen", 8, ItemIds.LeverWorks, ItemIds.SteelTube, ItemIds.LockSpring), Close(4));

        yield return Steel(ItemIds.BoltRifle, 6, Works("Verschluss einsetzen", 8, ItemIds.GunReceiver, ItemIds.BoltWorks), Close(4));
        yield return Steel(ItemIds.AutoPistol, 5, Works("Schlitten aufschieben", 7, ItemIds.SteelFrame, ItemIds.PistolSlide), Close(2));
        yield return Steel(ItemIds.PumpShotgun, 6, Works("Pumpwerk und Röhre einsetzen", 9, ItemIds.GunReceiver, ItemIds.PumpWorks, ItemIds.SteelTube), Close(4));
        yield return Steel(ItemIds.SelfLoadingRifle, 6, Works("Verschluss einsetzen", 9, ItemIds.GunReceiver, ItemIds.SelfBreech), Close(4));
        yield return Steel(ItemIds.Smg, 6, Works("Verschluss einsetzen", 8, ItemIds.GunReceiver, ItemIds.SelfBreech, ItemIds.SteelTube), Close(4));

        yield return Steel(ItemIds.ModernPistol, 5, Works("Schlitten aufschieben", 7, ItemIds.ModernReceiver, ItemIds.PistolSlide, ItemIds.PrecisionPart), Close(2));
        yield return Steel(ItemIds.AssaultRifle, 6, Works("Verschluss einsetzen", 9, ItemIds.ModernReceiver, ItemIds.RotaryBolt, ItemIds.PrecisionPart), Close(6));
        yield return Steel(ItemIds.AutoShotgun, 6, Works("Verschluss einsetzen", 9, ItemIds.ModernReceiver, ItemIds.RotaryBolt, ItemIds.SteelTube), Close(6));
        yield return Steel(ItemIds.PrecisionRifle, 7, Works("Verschluss einsetzen", 10, ItemIds.ModernReceiver, ItemIds.BoltWorks, ItemIds.PrecisionPart), Close(6));

        // ---------------- Griffe und einfache Anbauteile ----------------
        yield return Stock(ItemIds.RevolverGrip, Epoch.Industry, 6, oiled: true);
        yield return Stock(ItemIds.GripPanels, Epoch.Electric, 6, oiled: true);
        yield return Stock(ItemIds.Foregrip, Epoch.Electric, 6, oiled: true);
        yield return new(ItemIds.ModernGrip, ItemIds.ModernGrip, Epoch.Modern,
        [
            new("Griff formen", BenchTool.Hammer, 6, (ItemIds.StainlessSheet, 1)), new("Leder aufziehen", BenchTool.Knife, 6, (ItemIds.Leather, 1), (ItemIds.Screws, 2)),
        ]);
        yield return new(ItemIds.FlipSight, ItemIds.FlipSight, Epoch.Industry,
            [new("Blatt feilen", BenchTool.File, 7, (ItemIds.SteelPlate, 1)), new("Gelenk verschrauben", BenchTool.Hammer, 4, (ItemIds.Screws, 2))]);
        yield return new(ItemIds.Bipod, ItemIds.Bipod, Epoch.Electric,
            [new("Beine kürzen", BenchTool.File, 6, (ItemIds.SteelRod, 2)), new("Gelenk verschrauben", BenchTool.Hammer, 5, (ItemIds.SteelPlate, 1), (ItemIds.Screws, 4))]);
        yield return new(ItemIds.GunLamp, ItemIds.GunLamp, Epoch.Modern,
        [
            new("Gehäuse treiben", BenchTool.Hammer, 6, (ItemIds.SteelPlate, 1)),
            new("Birne einsetzen", BenchTool.Hammer, 5, (ElectricLamps.Kinds[0].First, 1), (ItemIds.CopperWire, 2), (ItemIds.Screws, 2)),
        ]);

        // ---------------- Patronen: dasselbe wie in der Hülsenpresse, nur langsamer ----------------
        foreach (var a in Calibers.All.Where(a => a.Case != 0))
        {
            var (empty, parts) = GunMachining.Recipe(a);
            yield return new BenchPlan(a.Item, a.Item, a.Epoch,
            [
                new("Zündhütchen setzen", BenchTool.Hammer, 5, (empty, GunMachining.RoundsPerRun), parts[0]),
                new("Pulver und Geschosse einsetzen", BenchTool.Hammer, 7, parts[1], parts[2]),
            ]) { Count = GunMachining.RoundsPerRun, RepairWith = 0 };
        }
    }
}

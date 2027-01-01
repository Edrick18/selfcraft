using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Glasbecken: Blöcke nebeneinander und übereinander sind ein Becken. Wasser verteilt sich darin von unten nach oben, Trübung und Futter gelten für alle gemeinsam.
/// Kein Tier stirbt darin: Ist das Wasser trüb oder fehlt Futter, werden sie nur träge (TankRenderer).
/// </summary>
public sealed partial class GameServer
{
    private List<BlockContainer> TankAt(BlockPos pos) => [.. LeisureRules.TankGroup(_world.GetBlock, pos).Select(ContainerAt).OfType<BlockContainer>()];

    /// <summary>Gleicht das Becken aus: Wasser sinkt auf die unterste Lage und steht überall gleich hoch, sauberes und trübes mischen sich.</summary>
    private void ShareTank(BlockPos pos)
    {
        var tank = TankAt(pos);
        int water = tank.Sum(c => c.Setting);
        double dirt = water == 0 ? 0 : tank.Sum(c => c.Progress * c.Setting) / water, fed = tank.Max(c => c.Timer);
        foreach (var layer in tank.GroupBy(c => c.Pos.Y).OrderBy(g => g.Key))
        {
            var cells = layer.ToList();
            int here = System.Math.Min(water, cells.Count * LeisureRules.TankFull);
            water -= here;
            for (int i = 0; i < cells.Count; i++)
            {
                int part = here / (cells.Count - i);
                here -= part;
                (cells[i].Setting, cells[i].Progress, cells[i].Timer) = (part, dirt, fed);
            }
        }
        foreach (var c in tank) ShowLeisure(c);
    }

    private bool UseTankBlock(PlayerSession s, BlockPos pos, ushort hand, bool sneak)
    {
        if (ContainerAt(pos) is not { } c || c.Kind != LeisureIds.TankKind) return false;
        var tank = TankAt(pos);
        int water = tank.Sum(x => x.Setting), room = tank.Count * LeisureRules.TankFull;
        bool Done(Sound sound, float pitch = 1)
        {
            ShareTank(pos);
            SendInventory(s);
            EmitSound(sound, pos.Center, 0.9f, pitch);
            return true;
        }
        void Use()
        {
            if (!Creative(s)) s.Inventory.Take(s.Inventory.Selected, 1);
        }
        bool dry = tank.Any(x => x.Slots.Any(y => !y.IsEmpty && LeisureRules.NeedsDry(y.Id)));

        if (hand == ItemIds.BucketWater)
        {
            var bucket = s.Inventory.SelectedStack;
            int had = Barrels.LitersIn(bucket), put = System.Math.Min(System.Math.Min(had, LitersPerClick(s)), (room - water + LeisureRules.UnitsPerLiter - 1) / LeisureRules.UnitsPerLiter);
            if (dry) return Reply(s, "Darin sitzt ein Falter: Er will es trocken.");
            if (put < 1)
            {
                if (c.Progress < 0.05) return Reply(s, "Das Becken ist voll, das Wasser ist klar.");
                // Wasserwechsel: Ein Eimer frisches Wasser verdrängt ebenso viel trübes
                int fresh = System.Math.Min(had, LitersPerClick(s));
                double left = System.Math.Max(0, 1 - fresh * LeisureRules.UnitsPerLiter / (double)System.Math.Max(1, water));
                foreach (var x in tank) x.Progress *= left;
                SwapOneHeld(s, Barrels.Left(bucket, had - fresh));
                Reply(s, left < 0.05 ? "Das Wasser ist wieder klar." : "Frisches Wasser dazu, trübes läuft ab.");
                return Done(Sound.Pour);
            }
            double dirt = water == 0 ? 0 : tank.Sum(x => x.Progress * x.Setting) / water;
            int more = System.Math.Min(put * LeisureRules.UnitsPerLiter, room - water);
            foreach (var x in tank) x.Progress = dirt * water / (water + more);
            foreach (var x in tank.OrderBy(x => x.Pos.Y)) // ShareTank verteilt es; hier muss es nur hinein
            {
                int in1 = System.Math.Min(more, LeisureRules.TankFull - x.Setting);
                x.Setting += in1;
                more -= in1;
            }
            SwapOneHeld(s, Barrels.Left(bucket, had - put));
            return Done(Sound.Pour);
        }
        if (hand == ItemIds.Bucket)
        {
            int take = System.Math.Min(LitersPerClick(s), water / LeisureRules.UnitsPerLiter), units = take * LeisureRules.UnitsPerLiter;
            if (take < 1) return Reply(s, "Darin ist kein Wasser.");
            if (water - units < tank.Count(x => x.Pos.Y == tank[0].Pos.Y) * LeisureRules.TankFull / 3 && tank.Any(x => x.Slots.Any(y => !y.IsEmpty && LeisureRules.NeedsWater(y.Id))))
                return Reply(s, "Die Tiere brauchen das Wasser. Fang sie erst mit dem Kescher heraus.");
            foreach (var x in tank.OrderByDescending(x => x.Pos.Y))
            {
                int out1 = System.Math.Min(units, x.Setting);
                x.Setting -= out1;
                units -= out1;
            }
            SwapOneHeld(s, Barrels.Bucket(ItemIds.WaterLiquid, take));
            return Done(Sound.BucketFill);
        }
        if (hand == ItemIds.ButterflyNet) // erst was in diesem Block lebt, dann im übrigen Becken
        {
            foreach (var x in tank.OrderBy(x => x.Pos != pos))
                for (int i = LeisureRules.AnimalSlot + LeisureRules.AnimalPlaces - 1; i >= LeisureRules.AnimalSlot; i--)
                {
                    if (x.Slots[i].IsEmpty) continue;
                    var caught = x.Slots[i];
                    x.Slots[i] = ItemStack.Empty;
                    WearSelected(s);
                    GiveOrDrop(s, caught with { Data = 0 }, pos.Center + new Vec3d(0, 0.8, 0)); // frisch aus dem Wasser
                    return Done(water > 0 ? Sound.FishRing : Sound.PlaceCloth);
                }
            return Reply(s, "Darin lebt nichts.");
        }
        if (hand == 0)
        {
            if (!sneak) return Reply(s, TankWords(tank, water));
            for (int i = LeisureRules.DecorSlot + LeisureRules.DecorPlaces - 1; i >= LeisureRules.GroundSlot; i--)
            {
                if (c.Slots[i].IsEmpty) continue;
                var taken = c.Slots[i];
                c.Slots[i] = ItemStack.Empty;
                GiveOrDrop(s, taken, pos.Center + new Vec3d(0, 0.8, 0));
                return Done(HandlingNoise.Of(taken.Id));
            }
            return Reply(s, "In diesem Feld liegt nichts.");
        }
        if (sneak) return false;
        var held = s.Inventory.SelectedStack;
        if (LeisureRules.IsAnimal(hand))
        {
            if (LeisureRules.NeedsDry(hand) && water > 0) return Reply(s, "Ein Falter gehört in ein trockenes Becken, mit Erde und Pflanzen.");
            if (LeisureRules.NeedsWater(hand))
            {
                if (dry) return Reply(s, "Darin sitzt ein Falter: Er will es trocken.");
                if (c.Setting < LeisureRules.TankFull / 3) return Reply(s, "Erst Wasser hinein: Ein Eimer füllt einen Block.");
            }
            if (Fishes.OfItem(hand) is { } fish)
            {
                int run = LeisureRules.TankRun([.. tank.Where(x => x.Setting >= LeisureRules.TankFull / 3).Select(x => x.Pos)]), need = (int)System.Math.Ceiling(fish.Length * LeisureRules.FishRoom);
                if (run < need) return Reply(s, $"{fish.Name}: Das Becken muss dafür {need} Blöcke lang sein.");
                if (Farming.IsStamped(held) && held.Data < _calendar.TotalDays * Farming.MinutesPerDay) return Reply(s, "Der Fisch ist nicht mehr frisch.");
            }
            int at = Enumerable.Range(LeisureRules.AnimalSlot, LeisureRules.AnimalPlaces).FirstOrDefault(i => c.Slots[i].IsEmpty, -1);
            if (at < 0) return Reply(s, "In diesem Feld leben schon drei Tiere.");
            c.Slots[at] = held.WithCount(1) with { Data = 0 };
            Use();
            return Done(c.Setting > 0 ? Sound.FishRing : Sound.PlaceCloth);
        }
        if (LeisureRules.IsFeed(hand) && !LeisureRules.IsDecor(hand))
        {
            if (!tank.Any(HasAnimals)) return Reply(s, "Darin lebt nichts, das fressen könnte.");
            if (c.Timer > GameHours + LeisureRules.FedHours / 2) return Reply(s, "Sie sind satt.");
            foreach (var x in tank) x.Timer = GameHours + LeisureRules.FedHours;
            Use();
            return Done(water > 0 ? Sound.FishRing : Sound.PlaceCloth, 1.3f);
        }
        if (LeisureRules.IsGround(hand))
        {
            if (!c.Slots[LeisureRules.GroundSlot].IsEmpty) return Reply(s, "Der Boden ist schon bedeckt. Mit Umschalt und leerer Hand holst du ihn heraus.");
            c.Slots[LeisureRules.GroundSlot] = held.WithCount(1);
            Use();
            return Done(HandlingNoise.Of(hand));
        }
        if (LeisureRules.IsDecor(hand))
        {
            int at = Enumerable.Range(LeisureRules.DecorSlot, LeisureRules.DecorPlaces).FirstOrDefault(i => c.Slots[i].IsEmpty, -1);
            if (at < 0) return Reply(s, "In diesem Feld stehen schon vier Zierstücke.");
            c.Slots[at] = held.WithCount(1);
            Use();
            return Done(HandlingNoise.Of(hand));
        }
        return false;
    }

    private static bool HasAnimals(BlockContainer c) => c.Slots.Skip(LeisureRules.AnimalSlot).Any(x => !x.IsEmpty);

    private string TankWords(List<BlockContainer> tank, int water)
    {
        var lives = tank.SelectMany(c => c.Slots.Skip(LeisureRules.AnimalSlot)).Where(x => !x.IsEmpty).GroupBy(x => x.Id).Select(g => g.Count() > 1 ? $"{g.Count()} × {ItemRegistry.Get(g.Key).Name}" : ItemRegistry.Get(g.Key).Name).ToList();
        double cloud = tank[0].Progress, hours = tank[0].Timer - GameHours;
        string level = water == 0 ? "Trocken." : $"{water / LeisureRules.UnitsPerLiter} von {tank.Count * LeisureRules.TankLiters} l Wasser, {(cloud >= LeisureRules.CloudyFrom ? "trüb: ein Eimer frisches Wasser hilft" : cloud > 0.2 ? "leicht trüb" : "klar")}.";
        return lives.Count == 0 ? level : $"{level} Darin: {string.Join(", ", lives)}. {(hours > 0 ? $"Satt für {System.Math.Max(1, (int)hours)} Stunden." : "Sie haben Hunger.")}";
    }

    private double _tanksAt = double.NaN;

    /// <summary>Alle paar Sekunden: Wasser mit Tieren wird mit der Zeit trüb, Pflanzen halten dagegen; im Regen füllt sich nichts, es hat ja Ränder.</summary>
    private void TickTanks()
    {
        double now = GameHours, hours = double.IsNaN(_tanksAt) ? 0 : System.Math.Clamp(now - _tanksAt, 0, 240);
        _tanksAt = now;
        var done = new HashSet<BlockPos>();
        foreach (var start in _active.Where(p => LeisureIds.IsTank(_world.GetBlock(p))).ToArray())
        {
            if (done.Contains(start)) continue;
            var tank = TankAt(start);
            foreach (var c in tank) done.Add(c.Pos);
            int animals = tank.Sum(c => c.Slots.Skip(LeisureRules.AnimalSlot).Count(x => !x.IsEmpty)), water = tank.Sum(c => c.Setting);
            int plants = tank.Sum(c => c.Slots.Skip(LeisureRules.DecorSlot).Take(LeisureRules.DecorPlaces).Count(x => !x.IsEmpty && LeisureRules.IsPlant(x.Id)));
            if (water > 0)
            {
                double more = hours * System.Math.Max(animals > 0 ? 0.15 * animals : 0, animals - plants * LeisureRules.PlantCleans) / LeisureRules.CloudHours / (water / (double)LeisureRules.TankFull);
                foreach (var c in tank) c.Progress = System.Math.Min(1, c.Progress + more);
            }
            foreach (var c in tank) ShowLeisure(c);
        }
    }
}

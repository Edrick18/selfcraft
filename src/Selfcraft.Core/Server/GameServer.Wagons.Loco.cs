using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Kessel der Grubenlok: Feuer, Wasser, Dampf und der Fahrhebel. Zahlen in <see cref="Wagons"/>.</summary>
public sealed partial class GameServer
{
    /// <summary>Wasserrohr neben dem Gleis: daneben oder eine Stufe höher.</summary>
    private static readonly (int X, int Y, int Z)[] Spouts = [(1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, -1), (1, 1, 0), (-1, 1, 0), (0, 1, 1), (0, 1, -1)];

    private void TickLoco(ServerEntity e, WagonRide ride)
    {
        var car = ride.Car;
        var slots = e.Loot!.Slots;
        double burn = Wagons.IdleBurn + (1 - Wagons.IdleBurn) * car.Work;
        if (ride.Lit && ride.BurnLeft <= 0 && !slots[0].IsEmpty && BoatEngine.FuelOf(slots[0].Id) is > 0 and var seconds)
        {
            slots[0] = slots[0].WithCount(slots[0].Count - 1);
            ride.BurnLeft = ride.BurnTotal = seconds;
            LootChanged(e);
        }
        bool burns = ride.Lit && ride.BurnLeft > 0, boils = burns && ride.Water > 0;
        if (burns)
        {
            ride.BurnLeft = System.Math.Max(0, ride.BurnLeft - burn * Dt);
            ride.Embers = Wagons.EmberSeconds;
        }
        else if (ride.Lit && (ride.Embers -= Dt) <= 0) ride.Lit = false;
        if (boils) ride.Water = System.Math.Max(0, ride.Water - Wagons.LitresPerMinute / 60 * burn * Dt);
        ride.Pressure = System.Math.Clamp(ride.Pressure + (boils ? Dt / Wagons.RaiseSeconds : -Dt / Wagons.SinkSeconds), 0, 1);
        car.Steam = ride.Pressure;
        car.Manned = ride.Rider != 0;
        if (_workTick - ride.WishedAt > WagonWishTicks) car.Wish = 0;
        if (car.Manned && car.Wish != 0) (car.Lever, ride.LastLever) = (0, car.Wish); // wer selbst fährt, nimmt den Hebel in die Hand
        if (car.Lever != 0) ride.LastLever = car.Lever;
        DrinkFromPipe(ride);
    }

    /// <summary>Steht die Lok neben einem Wasserrohr mit Wasser, läuft ihr Tank voll.</summary>
    private void DrinkFromPipe(WagonRide ride)
    {
        if (ride.Water >= Wagons.TankLitres || ride.Car.Train is null || System.Math.Abs(ride.Car.Speed) > Wagons.LoadSpeed || _water.Count == 0) return;
        var at = ride.Car.Spot.Pos;
        foreach (var (x, y, z) in Spouts)
        {
            var p = at.Offset(x, y, z);
            if (!_water.TryGetValue(p, out var w) || w.Supply <= 0 || !Loaded(p) || _world.GetBlock(p) != BlockIds.WaterPipe) continue;
            ride.Water = System.Math.Min(Wagons.TankLitres, ride.Water + Wagons.PipeLitres * Dt);
            Tracks.Touch(ride.Car);
            return;
        }
    }

    private void SetLever(ServerEntity e, WagonRide ride, int lever)
    {
        if (ride.Car.Lever == lever) return;
        ride.Car.Lever = lever;
        if (lever != 0) ride.LastLever = lever;
        EmitSound(Sound.WagonLever, e.Body.Position + new Vec3d(0, 0.8, 0), 1, lever == 0 ? 0.9f : 1.05f);
        ShowWagonState(e, ride, always: true);
        LootChanged(e);
    }

    /// <summary>Brennstoff, Wasser oder Feuer aus der Hand an die Lok; <c>true</c>, wenn der Klick damit verbraucht ist.</summary>
    private bool UseLoco(PlayerSession s, ServerEntity e, WagonRide ride)
    {
        var held = s.Inventory.SelectedStack;
        var door = Wagons.ToWorld(e.Body.Position, e.Yaw, ride.Pitch, Wagons.FireDoor);
        if (held.Id == ItemIds.BucketWater)
        {
            if (ride.Water > Wagons.TankLitres - Wagons.BucketLitres / 2) return true; // voll
            ride.Water = System.Math.Min(Wagons.TankLitres, ride.Water + Wagons.BucketLitres);
            SwapOneHeld(s, new ItemStack(ItemIds.Bucket, 1));
            SendInventory(s);
            EmitSound(Sound.Pour, door, 0.8f);
            ShowWagonState(e, ride);
            return true;
        }
        if (!held.IsEmpty && BoatEngine.FuelOf(held.Id) > 0)
        {
            if (!e.Loot!.CanInsert(held.WithCount(1))) return true;
            e.Loot.Insert(held.WithCount(1));
            s.Inventory.TakeOne(s.Inventory.Selected);
            SendInventory(s);
            EmitSound(Trees.IsLog(held.Id) || DeadWoodItems.IsFirewood(held.Id) || held.Id == DeadWood.DryLog ? Sound.BreakWood : Sound.BreakGravel, door, 0.7f, 1.15f);
            LootChanged(e);
            return true;
        }
        if (!BoatEngine.IsIgniter(held.Id) || ride.Lit) return false;
        if (ride.BurnLeft <= 0 && e.Loot!.IsEmpty)
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, "Es liegt kein Brennstoff darin."));
            return true;
        }
        LightLoco(s, e, ride, held.Id, door);
        return true;
    }

    /// <summary>Anzünden durch Halten wie an der Dampfmaschine: Das Spiel meldet sich beim Drücken und noch einmal nach der Haltezeit.</summary>
    private void LightLoco(PlayerSession s, ServerEntity e, WagonRide ride, ushort held, Vec3d door)
    {
        double need = _options.QuickIgnite ? 0 : FireRules.IgniteSecondsFire;
        double gone = ride.Kindling is { } k && k.Player == s.Id ? Now - k.Time : -1;
        if (need > 0 && (gone < need - 0.3 || gone > need + 1))
        {
            ride.Kindling = (s.Id, Now);
            return;
        }
        ride.Kindling = null;
        if (held == ItemIds.FireDrill)
        {
            WearSelected(s);
            if (need > 0 && _rng.NextDouble() >= FireRules.FireDrillChance)
            {
                s.Conn.Send(new ChatMsg(ChatKind.Reply, "Es hat nur geraucht."));
                return;
            }
        }
        ride.Lit = true;
        ride.Embers = Wagons.EmberSeconds;
        EmitSound(Sound.Ignite, door);
        ShowWagonState(e, ride);
    }

    /// <summary>Vorrat fürs Bild: was in der Feuerung brennt und was daneben liegt, gemessen an einem Stapel.</summary>
    private static double FuelShare(ServerEntity e, WagonRide ride)
    {
        var st = e.Loot?.Slots[0] ?? ItemStack.Empty;
        double lying = st.IsEmpty ? 0 : System.Math.Min(1, (double)st.Count / ItemRegistry.MaxStack(st.Id));
        return System.Math.Max(ride.BurnLeft > 0 ? 0.03 : 0, lying);
    }

    /// <summary>Das Fenster der Lok: Brennstoff, Feuer, Druck (Fortschritt), Hebel und Wasser (Einstellungen).</summary>
    private static ContainerMsg LocoState(ServerEntity e)
    {
        var ride = e.Wagon!;
        return new ContainerMsg(ContainerKind.MineLoco, default, (ItemStack[])e.Loot!.Slots.Clone(), ride.Lit, ride.BurnTotal > 0 ? (float)System.Math.Clamp(ride.BurnLeft / ride.BurnTotal, 0, 1) : 0,
            (float)ride.Pressure, "", "", ride.Car.Lever, (int)System.Math.Ceiling(ride.Water));
    }
}

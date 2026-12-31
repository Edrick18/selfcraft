using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Antrieb mit Vorrat (<see cref="BoatEngine"/>): Kessel heizen, Akkus leeren und laden, Scheinwerfer.</summary>
public sealed partial class GameServer
{
    /// <summary>Der gemeldete Schub ruckt mit den Nachrichten des Fahrers; so rasch folgt ihm der Verbrauch (Sekunden).</summary>
    private const double PushSeconds = 0.5;

    /// <summary>So viel muss sich ändern, bis es alle erfahren: Antrieb und Vorrat, je als Anteil.</summary>
    private const double PowerStep = 0.04, FuelStep = 0.01;

    /// <summary>In jedem Takt je fertigem Boot: Vorrat verbrauchen und <see cref="BoatRide.Power"/> stellen.</summary>
    private void TickEngine(ServerEntity e, BoatRide ride)
    {
        var def = ride.Def;
        if (!BoatEngine.Has(def)) return;
        double speed = System.Math.Abs(ride.Hull.Speed), now = BoatEngine.Push(def, ride.SpeedBefore, speed, Dt);
        ride.SpeedBefore = speed;
        ride.Push += (System.Math.Clamp(now, -2.5, 2.5) - ride.Push) * (Dt / PushSeconds);
        double push = ride.Driven ? System.Math.Clamp(ride.Push, 0, 1) : 0;
        if (def.Drive == BoatDrive.Steam) TickBoiler(ride, push);
        else
        {
            ride.Fuel = System.Math.Max(0, ride.Fuel - (BoatEngine.Watts(def, push, speed) + (ride.Driven ? BoatEngine.FanWatts(def) : 0)) * Dt);
            ride.Power = ride.Fuel > 0 ? 1 : 0;
            ride.Flags = ride.Fuel > 0 ? ride.Flags | BoatFlags.Lit : ride.Flags & ~(BoatFlags.Lit | BoatFlags.Lamp);
            if (ride.Cable is { } post && !StillMoored(ride, post)) Unplug(ride);
        }
        double top = BoatEngine.TopSpeed(def, ride.Power);
        ride.Top = System.Math.Max(top, BoatEngine.Coasting(def, ride.Top, Dt));
        ShowEngine(e, ride);
    }

    /// <summary>Feuer frisst Brennstoff und macht Dampf; ist er aus, glimmt die Glut noch eine Weile.</summary>
    private static void TickBoiler(BoatRide ride, double push)
    {
        bool lit = (ride.Flags & BoatFlags.Lit) != 0, burns = lit && ride.Fuel > 0;
        if (burns)
        {
            ride.Fuel = System.Math.Max(0, ride.Fuel - BoatEngine.Burn(push) * Dt);
            ride.Embers = BoatEngine.EmberSeconds;
        }
        else if (lit && (ride.Embers -= Dt) <= 0) ride.Flags &= ~BoatFlags.Lit;
        ride.Pressure = System.Math.Clamp(ride.Pressure + (burns ? Dt / BoatEngine.RaiseSeconds : -Dt / BoatEngine.SinkSeconds), 0, 1);
        ride.Power = ride.Pressure;
    }

    /// <summary>Allen, die das Boot kennen, den neuen Stand melden, sobald man einen Unterschied sieht.</summary>
    private void ShowEngine(ServerEntity e, BoatRide ride)
    {
        double fuel = FuelShare(ride);
        var (flags, power, stock, cable) = ride.EngineSent;
        if (flags == ride.Flags && cable == ride.Cable && System.Math.Abs(power - ride.Power) < PowerStep && System.Math.Abs(stock - fuel) < FuelStep
            && (power is > 0 and < 1) == (ride.Power is > 0 and < 1) && (stock > 0) == (fuel > 0)) return;
        ride.EngineSent = (ride.Flags, ride.Power, fuel, ride.Cable);
        SendToKnowing(e.Id, BoatStateOf(e));
    }

    /// <summary>Höchsttempo, das der Server diesem Boot jetzt glaubt.</summary>
    private static double BelievedTop(BoatRide ride) => BoatEngine.Has(ride.Def) ? ride.Top : Physics.BoatHelm.TopSpeed(ride.Def) * Physics.BoatHelm.Slack;

    // ---------------- Heizen ----------------

    /// <summary>Brennstoff oder Feuer aus der Hand an den Kessel; <c>true</c>, wenn der Klick damit verbraucht ist.</summary>
    private bool UseEngine(PlayerSession s, ServerEntity e, BoatRide ride)
    {
        ushort held = s.Inventory.SelectedStack.Id;
        if (!BoatEngine.Takes(ride.Def, ride.Flags, held)) return false;
        var fire = Boats.ToWorld(ride.Hull.Position, ride.Hull.Yaw, BoatEngine.FireDoor);
        double seconds = BoatEngine.FuelOf(held);
        if (seconds > 0)
        {
            if (ride.Fuel + seconds > BoatEngine.FireboxSeconds) return true; // voll
            s.Inventory.TakeOne(s.Inventory.Selected);
            SendInventory(s);
            ride.Fuel += seconds;
            EmitSound(Trees.IsLog(held) || DeadWoodItems.IsFirewood(held) || held == DeadWood.DryLog ? Sound.BreakWood : Sound.BreakGravel, fire, 0.7f, 1.15f);
            ShowEngine(e, ride);
            return true;
        }
        if (ride.Fuel <= 0) return false; // nichts da, was brennen könnte
        LightBoiler(s, e, ride, held, fire);
        return true;
    }

    /// <summary>
    /// Anzünden geht wie überall durch Halten: Das Spiel meldet sich beim Drücken und noch einmal nach der Haltezeit
    /// (<see cref="FireRules.IgniteSecondsFire"/>). Der Feuerbohrer nutzt sich ab und schafft es nicht immer, die Fackel bleibt.
    /// </summary>
    private void LightBoiler(PlayerSession s, ServerEntity e, BoatRide ride, ushort held, Vec3d fire)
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
        ride.Flags |= BoatFlags.Lit;
        ride.Embers = BoatEngine.EmberSeconds;
        EmitSound(Sound.Ignite, fire);
        ShowEngine(e, ride);
    }

    /// <summary>Vorrat fürs Bild (0 bis 1).</summary>
    private static double FuelShare(BoatRide ride) => BoatEngine.Room(ride.Def) is var room and > 0 ? System.Math.Min(1, ride.Fuel / room) : 0;

    /// <summary>Der Scheinwerfer des Dampfboots brennt immer, der eines Akkuboots nur mit Ladung.</summary>
    private void SwitchLamp(ServerEntity e, BoatRide ride)
    {
        bool on = (ride.Flags & BoatFlags.Lamp) == 0;
        if (!ride.Finished || on && ride.Def.Drive == BoatDrive.Battery && ride.Fuel <= 0) return;
        ride.Flags ^= BoatFlags.Lamp;
        EmitSound(Sound.SwitchClick, e.Body.Position + new Vec3d(0, ride.Def.Height, 0), 0.8f, on ? 1.05f : 0.92f);
        ShowEngine(e, ride);
    }

    // ---------------- Für Tests und den Probelauf ----------------

    /// <summary>
    /// Vorrat stellen (Anteil vom vollen); mit <paramref name="steam"/> brennt der Kessel und hat so viel Druck, <paramref name="embers"/>: So lange
    /// glimmt die Glut ohne Brennstoff noch.
    /// </summary>
    public void SetBoatFuelForTest(int id, double share, double? steam = null, double embers = BoatEngine.EmberSeconds) => RunOnTick(() =>
    {
        if (_entities.Get(id)?.Boat is not { } ride) return;
        Supply(ride, share, steam);
        ride.Embers = embers;
    });

    private static void Supply(BoatRide ride, double share, double? steam)
    {
        ride.Fuel = BoatEngine.Room(ride.Def) * share;
        if (ride.Def.Drive == BoatDrive.Battery) (ride.Power, ride.Flags) = share > 0 ? (1, ride.Flags | BoatFlags.Lit) : (0, ride.Flags & ~BoatFlags.Lit);
        if (ride.Def.Drive != BoatDrive.Steam) return;
        ride.Pressure = ride.Power = steam ?? 0;
        ride.Flags = steam is null ? ride.Flags & ~BoatFlags.Lit : ride.Flags | BoatFlags.Lit;
        ride.Embers = BoatEngine.EmberSeconds;
    }

    public BoatEngineInfo? BoatEngineForTest(int id)
    {
        BoatEngineInfo? info = null;
        RunOnTick(() => info = _entities.Get(id)?.Boat is { } r ? new BoatEngineInfo(r.Fuel, r.Pressure, r.Power, (r.Flags & BoatFlags.Lit) != 0, r.Cable, r.Top) : null);
        return info;
    }
}

/// <summary>Antrieb eines Boots auf dem Server, für Tests und den Probelauf.</summary>
public sealed record BoatEngineInfo(double Fuel, double Pressure, double Power, bool Lit, BlockPos? Cable, double Top);

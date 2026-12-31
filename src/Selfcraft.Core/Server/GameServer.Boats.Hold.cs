using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Wie schnell Essen an Bord gerade verdirbt (<see cref="BoatRide.Hold"/>).</summary>
internal sealed class HoldState
{
    /// <summary>Geschwindigkeit nach der Temperatur am Boot, und in welchem Takt sie gerechnet wurde; null: noch nie.</summary>
    public double Rate { get; set; }
    public long? Seen { get; set; }

    /// <summary>Angesammelte Bruchteile von Spielminuten.</summary>
    public double Carry { get; set; }
}

/// <summary>Verderben an Bord: Im Laderaum hält Essen so lange wie in einer Truhe an derselben Stelle, und der Fang im Netz, sobald er am Galgen hängt.</summary>
public sealed partial class GameServer
{
    /// <summary>
    /// Alle Boote, aus <see cref="TickSpoilage"/>. Die Temperatur merkt sich jedes Boot selbst so lange wie eine Truhe: Unterwegs steht es alle zwei
    /// Sekunden woanders, und die Suche nach einem Raum darum herum ist teuer.
    /// </summary>
    private void AgeBoats(double elapsed, AgeStack age)
    {
        foreach (var e in _entities.All)
        {
            if (e.Boat is not { } ride) continue;
            bool hangs = ride.Catch.Count > 0 && (ride.Flags & BoatFlags.Net) == 0; // im Wasser bleibt der Fang frisch
            bool aboard = ride.Fit.Cargo.Any(c => c?.Loot is { } load && load.Slots.Any(Spoils)); // Truhen und Körbe an Bord (Content/Animals)
            if (!(e.Loot is { } loot && loot.Slots.Any(Spoils)) && !(hangs && ride.Catch.Any(Spoils)) && !aboard) continue;

            var state = ride.Hold;
            if (state.Seen is not { } seen || _tickCount - seen >= StoreClimateSeconds * TicksPerSecond)
            {
                var at = (ride.Hull.Position + new Vec3d(0, ride.Def.Draft + 0.5, 0)).ToBlockPos(); // die Luft über dem Wasser
                (state.Rate, state.Seen) = (Farming.PerishRate(StoreClimate(at).Temperature), _tickCount);
                _storeClimate.Remove(at);
            }
            state.Carry += elapsed * (1 - state.Rate);
            int shift = (int)System.Math.Truncate(state.Carry);
            state.Carry -= shift;

            foreach (var store in ride.Fit.Cargo.Prepend(e))
            {
                if (store?.Loot is not { } hold) continue;
                bool changed = false;
                for (int i = 0; i < hold.Slots.Length; i++) changed |= age(ref hold.Slots[i], shift);
                if (changed) LootChanged(store);
            }
            if (!hangs) continue;
            bool rotten = false;
            for (int i = 0; i < ride.Catch.Count; i++)
            {
                var fish = ride.Catch[i];
                age(ref fish, shift);
                rotten |= fish.Id != ride.Catch[i].Id;
                ride.Catch[i] = fish;
            }
            if (!rotten) continue;
            ride.Load = BoatNet.Load(ride.Catch);
            SendToKnowing(e.Id, BoatStateOf(e));
        }
    }

    private static bool Spoils(ItemStack s) => !s.IsEmpty && Farming.IsPerishable(s.Id);
}

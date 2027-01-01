using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Kochherde je Epoche (Werte in <see cref="Stoves"/>): Takt, Anzünden, Füttern von außen und die Zeilen im Fenster. Die Kochstellen
/// teilen sich die Herde mit der Feuerstelle (<see cref="TickCookSpot"/>). Was Bratenwender, Dampfherd und Elektroherd von allein tun, steht in
/// GameServer.StoveRange.cs.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>
    /// Herd: Temperatur, Kochstellen, Brennstoff nachlegen, Glut. Welcher Herd es ist, sagt der Block. Wahr, wenn sich etwas
    /// Sichtbares geändert hat.
    /// </summary>
    private bool TickStove(BlockContainer c, double dt)
    {
        ushort block = _world.GetBlock(c.Pos);
        if (Stoves.Of(block) is not { } station) return false;
        c.Station = station;
        bool changed = ShedStoveContents(c, station);
        // Der Block zeigt, ob er brennt (oder unter Dampf oder Strom steht)
        if (Stoves.IsLit(block) != c.Lit)
        {
            SetContainerBlock(c, c.Lit ? Stoves.Lit(block) : Stoves.Cold(block));
            changed = true;
        }

        // Die Temperatur folgt dem Feuer; ein geschlossener Herd hält, solange die Glut glimmt, das Essen warm
        if (c.Temperature <= 0) c.Temperature = Heat.Ambient;
        double target = c.Lit ? StoveMaxTemperature(c) : station.Closed && c.Timer > 0 || station.Induction && HasElectricity(c.Pos) && Enumerable.Range(0, station.Pots).Any(i => !c.Slots[Stoves.PotOutput(i)].IsEmpty) ? Stoves.EmberTemperature : Heat.Ambient;
        c.Temperature = Heat.Approach(c.Temperature, target, dt, target > c.Temperature ? station.Induction ? 0.5 : Heat.FireHeatTau : station.CoolTau);
        // Die Annäherung bliebe sonst um Haaresbreite darunter stehen, und Bratgut, das genau die Dampfhitze braucht, garte nie
        if (System.Math.Abs(target - c.Temperature) < 0.01) c.Temperature = target;
        double t = System.Math.Max(c.Temperature, Heat.Ambient);

        bool nothing = NothingToCook(c, station), finished = false;
        for (int pot = 0; pot < station.Pots; pot++)
        {
            double progress = pot == 0 ? c.Progress : c.Progress2;
            // Bratenwender, Dampfherd und Elektroherd merken sich, was fertig geworden ist, um es selbst wieder aufzulegen
            var learn = station.Automatic ? Learnable(c, pot) : null;
            if (TickCookSpot(c, dt, t, Stoves.PotInput(pot), Stoves.PotOutput(pot), Stoves.ContentFirst(pot), ref progress,
                    station.CookSpeed, station.Servings))
            {
                changed = true;
                if (learn is not null) c.Memory[pot] = learn;
                finished |= learn is not null;
            }
            if (pot == 0) c.Progress = progress;
            else c.Progress2 = progress;
        }
        if (finished && station.Electric && RangeRuns(c, station))
        {
            // Gleich nachlegen: bis zum nächsten Takt der Mechanik stünde er sonst leer, also ohne Strom und kalt da
            c.RetryAt = 0;
            RunRange(c, station);
        }
        if (!station.HasFire) return changed; // an und aus macht der Dampf (TickStoveRange) oder der Strom (ServeElectricStove)

        if (!c.Lit)
        {
            // Glut wie an der Feuerstelle: neuer Brennstoff fängt von selbst Feuer, bis sie erloschen ist
            if (c.Timer <= 0) return changed;
            c.Timer -= dt;
            if (LightStove(c)) return true;
            if (c.Timer > 0) return changed;
            c.Timer = 0;
            return true;
        }

        // Ohne etwas zum Garen und schon fast heiß brennt der Brennstoff viermal langsamer; im besseren Herd hält er länger
        bool idle = nothing && !HeatsStill(c.Pos) && t > StoveMaxTemperature(c) - 50;
        c.BurnLeft -= (idle ? dt / 4 : dt) / station.FuelLasts;
        if (c.BurnLeft > 0) return changed;
        if (c.BurnTotal > 0 && _rng.NextDouble() < FireRules.AshChance(c.BurnTotal))
            DropAtMouth(c.Pos, new ItemStack(ItemIds.WoodAsh, 1));
        c.BurnTotal = 0;
        if (TakeStoveFuel(c)) return true;
        c.Lit = false;
        c.BurnLeft = 0;
        c.Timer = station.EmberHours * SecondsPerGameHour;
        SetContainerBlock(c, Stoves.Cold(_world.GetBlock(c.Pos)));
        return true;
    }

    /// <summary>So heiß wird der Herd gerade: nach seinem Brennstoff, mit Dampf oder Strom fest.</summary>
    private double StoveMaxTemperature(BlockContainer c) => StationOf(c) is { HasFire: false } ? Stoves.SteamTemperature : FireMaxTemperature(c);

    /// <summary>Was sich die Automatik an dieser Kochstelle merken würde, wenn jetzt fertig wird, was darauf steht.</summary>
    private static StoveMemory? Learnable(BlockContainer c, int pot)
    {
        var input = c.Slots[Stoves.PotInput(pot)];
        if (input.IsEmpty) return null;
        if (!Content.Cookware.IsPot(input.Id)) return new(input.Id, []);
        var recipe = c.Slots.Skip(Stoves.ContentFirst(pot)).Take(Stoves.ContentSlots)
            .Select(s => s.IsEmpty ? ItemStack.Empty : new ItemStack(s.Id, s.Count)).ToArray();
        return new(0, recipe);
    }

    /// <summary>
    /// Nimmt ein Spieler aus dem Feld „Garen“ etwas heraus (Topf oder Bratgut), vergisst die Automatik, was sie an dieser Kochstelle
    /// nachlegt. <paramref name="before"/> ist, was vor dem Klick darin lag.
    /// </summary>
    private static void ForgetTaken(BlockContainer c, int pot, ItemStack before)
    {
        var now = c.Slots[Stoves.PotInput(pot)];
        if (!before.IsEmpty && (now.Id != before.Id || now.Count < before.Count)) c.Memory[pot] = null;
    }

    /// <summary>
    /// Alte Spielstände: Was in einem Feld liegt, das der Herd nicht mehr hat (Backplätze, Brennstoff am Dampfherd), und Teig im Feld
    /// „Garen“ fällt vorn heraus, statt zu verschwinden.
    /// </summary>
    private bool ShedStoveContents(BlockContainer c, StoveKind station)
    {
        bool changed = c.Spill is not null;
        foreach (var stack in c.Spill ?? []) DropAtMouth(c.Pos, stack);
        c.Spill = null;
        for (int i = 0; i < c.Slots.Length; i++)
        {
            var s = c.Slots[i];
            if (s.IsEmpty || Stoves.UsesSlot(station, i) && !(Stoves.IsPotInput(i) && Baking.NotForStoves(s.Id))) continue;
            c.Slots[i] = ItemStack.Empty;
            DropAtMouth(c.Pos, s);
            changed = true;
        }
        return changed;
    }

    /// <summary>Steht in keiner Kochstelle etwas?</summary>
    private static bool NothingToCook(BlockContainer c, StoveKind station)
    {
        for (int pot = 0; pot < station.Pots; pot++)
            if (!c.Slots[Stoves.PotInput(pot)].IsEmpty) return false;
        return true;
    }

    /// <summary>Das nächste Stück Brennstoff auf den Rost. Falsch, wenn keiner mehr da ist.</summary>
    private static bool TakeStoveFuel(BlockContainer c)
    {
        var fuel = c.Slots[Stoves.FuelSlot];
        if (fuel.IsEmpty) return false;
        c.Slots[Stoves.FuelSlot] = fuel.WithCount(fuel.Count - 1);
        c.BurnLeft = c.BurnTotal = FireRules.FuelSeconds(fuel.Id);
        c.BurningFuel = fuel.Id;
        return true;
    }

    /// <summary>Den Herd mit dem nächsten Stück Brennstoff anzünden. Falsch, wenn keiner darin liegt oder er kein eigenes Feuer hat.</summary>
    private bool LightStove(BlockContainer c)
    {
        if (StationOf(c) is { HasFire: false } || !TakeStoveFuel(c)) return false;
        c.Lit = true;
        c.Timer = 0;
        SetContainerBlock(c, Stoves.Lit(_world.GetBlock(c.Pos)));
        return true;
    }

    /// <summary>Welcher Herd der Behälter ist (nach dem Block, falls noch nicht gesetzt).</summary>
    private StoveKind? StationOf(BlockContainer c) => c.Station ??= Stoves.Of(_world.GetBlock(c.Pos));

    /// <summary>Glimmt an dieser Stelle ein Herd? Am Block ist die Glut nicht zu sehen.</summary>
    private bool EmbersAt(BlockPos pos) => _containers.TryGetValue(pos, out var c) && c is { Kind: ContainerKind.Stove, Lit: false, Timer: > 0 };

    /// <summary>Umschalt + Rechtsklick auf einen Herd: ein Stück Brennstoff oder ein Stück zum Braten von außen hineinlegen.</summary>
    private bool FeedStove(PlayerSession s, BlockContainer c, ItemStack held)
    {
        if (held.IsEmpty || StationOf(c) is not { } station) return false;
        if (GrowBags.IsRaw(held.Id) && !GrowBags.Steams(station)) return false;
        int slot;
        if (FireRules.FuelSeconds(held.Id) > 0 && station.HasFire) slot = FreeFor(c, held, Stoves.FuelSlot);
        else if (FireRules.Cooked(held.Id) != 0 && !Baking.NotForStoves(held.Id) || Hardening.WantsTemper(held))
            slot = FreeFor(c, held, station.Pots == 2 ? [Stoves.PotInputA, Stoves.PotInputB] : [Stoves.PotInputA]);
        else return false;
        if (slot < 0) return true; // nichts mehr frei

        var put = held.WithCount(1);
        var target = c.Slots[slot];
        s.Inventory.Take(s.Inventory.Selected, 1);
        c.Slots[slot] = target.IsEmpty ? put : target.WithCount(target.Count + 1) with { Data = Farming.MergedData(target, put) };
        EmitPut(put.Id, c.Pos.Center);
        SendInventory(s);
        UpdateViewers(c);
        return true;
    }

    /// <summary>Das erste der Felder, auf das ein Stück passt: zuerst auf Gleiches, dann ein freies; −1, wenn keines.</summary>
    private static int FreeFor(BlockContainer c, ItemStack one, params int[] slots)
    {
        foreach (int i in slots)
            if (!c.Slots[i].IsEmpty && c.Slots[i].SameKind(one) && c.Slots[i].Count < c.LimitOf(i, one.Id)) return i;
        foreach (int i in slots)
            if (c.Slots[i].IsEmpty) return i;
        return -1;
    }

    /// <summary>Die erste Kochstelle (A, dann B) mit einer Mahlzeit, die sich mit <paramref name="held"/> (Schüssel, Tonbecher oder Steintopf) schöpfen lässt, −1, wenn keine.</summary>
    private static int ReadyPot(BlockContainer c, ItemStack held)
    {
        for (int pot = 0; pot < 2; pot++)
            if (PotIn(c, Stoves.PotInput(pot), Stoves.PotOutput(pot)) is var meal && Cooking.CanDraw(meal, held)) return pot;
        return -1;
    }

    /// <summary>Zeile im Fenster eines Herds: Feuer, Dampf oder Strom, jede Kochstelle, die Automatik.</summary>
    private string StoveInfo(BlockContainer c)
    {
        if (StationOf(c) is not { } station) return "";
        double t = System.Math.Max(c.Temperature, Heat.Ambient);
        var parts = new List<string>
        {
            station.Electric ? ElectricStoveText(c.Pos)
                : !station.Steam ? FireStateText(c) : c.Lit ? "unter Dampf"
                : "kein Dampf",
        };
        for (int pot = 0; pot < station.Pots; pot++)
        {
            string spot = CookSpotInfo(c, t, Stoves.PotInput(pot), Stoves.PotOutput(pot), Stoves.ContentFirst(pot),
                pot == 0 ? c.Progress : c.Progress2, station.Servings, station.Pots == 1 ? Content.Cookware.Of(c.Slots[Stoves.PotInput(pot)])?.Name ?? "Kochtopf" : pot == 0 ? "Topf A" : "Topf B",
                station.CookSpeed, station.HasFire ? station.FuelLasts : 0);
            parts.Add(spot);
        }
        if (station.Automatic) parts.Add(RangeText(c, station));
        return JoinInfo(parts.ToArray());
    }

    /// <summary>Für Tests und den Probelauf: Zustand eines Herds, null, wenn dort keiner steht.</summary>
    public (bool Lit, double Timer, double Temperature, double Progress, double Progress2, double BurnLeft)? StoveForTest(BlockPos pos)
    {
        (bool, double, double, double, double, double)? result = null;
        RunOnTick(() =>
        {
            if (ContainerAt(pos) is { Kind: ContainerKind.Stove } c) result = (c.Lit, c.Timer, c.Temperature, c.Progress, c.Progress2, c.BurnLeft);
        });
        return result;
    }
}

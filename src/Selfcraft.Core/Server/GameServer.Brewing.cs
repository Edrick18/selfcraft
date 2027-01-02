using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Fassrezepte, die Zeit brauchen (<see cref="Barrels.Recipe.Hours"/>). Gezählt wird nach dem Kalender wie beim Pökeln (<c>GameServer.Curing.cs</c>):
/// <see cref="BlockContainer.Timer"/> ist der Spieltag, seit dem es steht. Zutat und Flüssigkeit werden erst am Ende verbraucht.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>
    /// Läuft im Fass ein Rezept (dann ob sich etwas geändert hat), oder nicht (null)? <see cref="BlockContainer.Phase"/> merkt sich die Zutat und wie viele
    /// Ansätze davon seit <see cref="BlockContainer.Timer"/> reifen. Fehlt etwas (jemand hat Wasser nachgegossen oder Zutaten genommen), hält es an und geht
    /// danach weiter; kommt mehr dazu, rückt der Beginn anteilig nach. Von vorn beginnt es, wenn die Zutat oder die Flüssigkeit eine andere ist.
    /// </summary>
    private bool? TickBrew(BlockContainer c)
    {
        var input = c.Slots[Barrels.InputSlot];
        if (!Barrels.IsIngredient(input.Id)) return null; // was hier gereift ist und nun fehlt, räumt TickCure auf
        var tank = c.Slots[Barrels.LiquidSlot];
        var recipe = Barrels.For(tank.IsEmpty ? (ushort)0 : tank.Id, input.Id);
        bool cures = Larder.CureOf(input.Id) is not null;
        if (cures && recipe is null) return null; // Gemüse ohne Essig: Salz und Lake gehören TickCure
        // Gemüse kann in Essig oder in Lake liegen; die Marke trennt beides, damit der Fortschritt beim Wechsel nicht mitgeht
        int mark = input.Id | (cures ? 1 << 16 : 0);
        var (stand, batches, _) = Barrels.StandOf(c.Slots);
        int had = c.Phase >> 8 == mark ? c.Phase & 255 : 0;
        bool runs = stand is BrewStand.Runs or BrewStand.Blocked;
        if (recipe is not { Hours: > 0 } || !runs && had == 0)
        {
            if (c.Phase != 0) c.Timer = c.Progress = 0;
            c.Phase = 0;
            return null;
        }
        double now = _calendar.TotalDays, days = recipe.Hours / 24;
        if (!runs)
        {
            c.Timer = now - c.Progress * days; // der Beginn wandert mit: Die Pause zählt nicht
            return false;
        }
        if (had == 0) c.Timer = now;
        else if (batches > had) c.Timer = (c.Timer * had + now * (batches - had)) / batches;
        c.Phase = mark << 8 | System.Math.Min(batches, 255);
        c.Progress = System.Math.Clamp((now - c.Timer) / days, 0, 1);
        if (c.Progress < 1 || !Barrels.Convert(c.Slots)) return false;
        // War im Ergebnisfeld nicht für alles Platz, ist der Rest trotzdem reif
        int rest = recipe.OutItem != 0 ? Barrels.StandOf(c.Slots).Batches : 0;
        c.Phase = rest > 0 ? mark << 8 | System.Math.Min(rest, 255) : 0;
        if (rest == 0) c.Timer = c.Progress = 0;
        return true;
    }

    /// <summary>Das Rezept, das im Fass gerade läuft, sonst null.</summary>
    private static Barrels.Recipe? Brewing(BlockContainer c) =>
        Barrels.StandOf(c.Slots).Stand is BrewStand.Runs or BrewStand.Blocked
        && Barrels.For(c.Slots[Barrels.LiquidSlot] is { IsEmpty: false } tank ? tank.Id : (ushort)0, c.Slots[Barrels.InputSlot].Id) is { Hours: > 0 } r ? r : null;
}

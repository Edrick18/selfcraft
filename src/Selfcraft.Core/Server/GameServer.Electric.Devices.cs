using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Strom: Elektroofen, Kühlschrank, Ladestation und Elektroherd bei der Arbeit. Den Strom teilt GameServer.Electric.cs zu.</summary>
public sealed partial class GameServer
{
    /// <summary>
    /// Kommt an dieser Stelle Strom an? Wer gerade etwas braucht, muss es auch bekommen; wer nichts braucht, sieht nur, ob im Netz jemand
    /// etwas gibt.
    /// </summary>
    private bool HasElectricity(BlockPos p) => _grid.TryGetValue(p, out var g) && (g.Want > 0 ? g.Enough : g.Net.Made > 0 || g.Net.Stored > 0);

    // ---------------- Elektroofen ----------------

    /// <summary>Strom braucht er nur, wenn er auch schmelzen kann: genug im Eingang und Platz im Ergebnis.</summary>
    private double ElectricFurnaceWatts(BlockPos p) => ContainerAt(p) is { } c && (MachineRecipeNow(c) is not null || Reheats(c)) ? Electrics.FurnaceWatts : 0;

    /// <summary>Der Elektroofen schmilzt so schnell, wie Strom da ist.</summary>
    private void ServeElectricFurnace(BlockPos p, ushort id, GridShare share, double dt)
    {
        SetElectric(p, id, share.Want > 0 && share.Got > 0);
        if (ContainerAt(p) is { } c && (TickMachine(c, dt * share.Ratio) | TickReheat(c, dt * share.Ratio))) UpdateViewers(c);
    }

    // ---------------- Kühlschrank ----------------

    /// <summary>
    /// Ob er kühlt, merkt sich der Behälter (<see cref="BlockContainer.Lit"/>): Das Essen darin altert auch, während niemand in der Nähe
    /// ist, und dann bleibt es bei dem, was zuletzt war (<see cref="TickSpoilage"/>).
    /// </summary>
    private void ServeFridge(BlockPos p, ushort id, GridShare share)
    {
        SetElectric(p, id, share.Enough);
        if (ContainerAt(p) is not { } c || c.Lit == share.Enough) return;
        c.Lit = share.Enough;
        UpdateViewers(c);
    }

    // ---------------- Ladestation ----------------

    /// <summary>Ist im Feld ein Elektrowerkzeug, das nicht voll ist?</summary>
    private static bool NeedsCharge(ItemStack s) => ElectricItems.IsPowered(s.Id) && s.Data > 0;

    private double ChargerWatts(BlockPos p) => ContainerAt(p) is { } c && c.Slots.Any(NeedsCharge) ? Electrics.ChargerWatts : 0;

    /// <summary>Lädt ein Werkzeug nach dem anderen; mit weniger Strom entsprechend langsamer. Angefangene Schläge stehen in <see cref="BlockContainer.Progress"/>.</summary>
    private void ServeCharger(BlockPos p, ushort id, GridShare share, double dt)
    {
        SetElectric(p, id, share.Want > 0 && share.Got > 0);
        if (share.Got <= 0 || ContainerAt(p) is not { } c) return;
        c.Progress += ElectricItems.ChargePerSecond * dt * share.Ratio;
        int blows = (int)c.Progress;
        c.Progress -= blows;
        for (int i = 0; i < c.Slots.Length && blows > 0; i++)
        {
            if (!NeedsCharge(c.Slots[i])) continue;
            int n = System.Math.Min(blows, c.Slots[i].Data);
            c.Slots[i] = ElectricItems.Charged(c.Slots[i], n);
            blows -= n;
        }
    }

    // ---------------- Elektroherd ----------------

    /// <summary>Je Topf, der kocht oder kochen will und es bei dieser Hitze auch kann (Kalk bräuchte mehr und zöge ewig Strom); sonst nichts.</summary>
    private double ElectricStoveWatts(BlockPos p, ushort id)
    {
        if (ContainerAt(p) is not { Kind: ContainerKind.Stove } c || Stoves.Of(id) is not { } station) return 0;
        int pots = 0;
        for (int pot = 0; pot < station.Pots; pot++)
            if (PotHeat(c, station, pot) is > 0 and <= Stoves.SteamTemperature) pots++;
        if (HeatsStill(p)) pots++; // die Destille darauf
        return pots * station.WattsPerPot;
    }

    /// <summary>Heiß, solange genug Strom kommt; das Kochen selbst macht <see cref="TickStove"/>.</summary>
    private void ServeElectricStove(BlockPos p, ushort id, GridShare share, double dt)
    {
        if (ContainerAt(p) is not { Kind: ContainerKind.Stove } c || c.Lit == share.Enough) return;
        c.Lit = share.Enough;
        SetContainerBlock(c, c.Lit ? Stoves.Lit(id) : Stoves.Cold(id));
        UpdateViewers(c);
    }

    // ---------------- Anzeige ----------------

    /// <summary>Zeile des Herds zum Strom: nur, wenn etwas fehlt.</summary>
    private string ElectricStoveText(BlockPos p) =>
        HasElectricity(p) ? "" : _grid.TryGetValue(p, out var g) && g.Got > 0 ? $"zu wenig Strom: {Watts(g.Got)} von {Watts(g.Want)}" : "kein Strom";

    /// <summary>Was Elektroofen, Kühlschrank oder Ladestation gerade tun (die Zeile über dem Netz).</summary>
    private string DeviceText(BlockPos p, ushort id, GridShare g)
    {
        if (!_containers.TryGetValue(p, out var c)) return "Bereit";
        string power = g.Enough ? $"braucht {Watts(g.Want)}" : g.Got > 0 ? $"zu wenig Strom: {Watts(g.Got)} von {Watts(g.Want)}" : "kein Strom";
        switch (c.Kind)
        {
            case ContainerKind.Fridge:
                return g.Enough ? $"Kühlt auf {Farming.FridgeTemperature:0} °C, {power}" : $"Kühlt nicht: {power}";
            case ContainerKind.Charger:
                if (c.Slots.FirstOrDefault(NeedsCharge) is not { IsEmpty: false } tool) return c.IsEmpty ? "Leer" : "Alles geladen";
                return g.Want <= 0 ? "Bereit" : g.Got <= 0 ? "Lädt nicht: " + power
                    : $"Lädt {ItemRegistry.Get(tool.Id).Name}, voll in {Span(tool.Data / (ElectricItems.ChargePerSecond * g.Ratio))} · {power}";
            default:
                if (c.InputEmpty) return "Leer";
                if (MachineRecipeNow(c) is null)
                {
                    var input = ContainerRules.InputSlots(c.Kind).Select(i => c.Slots[i]).First(s => !s.IsEmpty);
                    if (Mechanics.RecipeFor(c.Kind, input.Id) is { } r && c.InputOf(input.Id) < r.InputCount)
                        return $"Wartet: {c.InputOf(input.Id)} von {r.InputCount} {(c.InputOf(input.Id) > input.Count && Ores.IsSharedChunk(input.Id) ? Ores.ChunkWord(input.Id) : ItemRegistry.Get(input.Id).Name)}";
                    if (Mechanics.RecipeFor(c.Kind, input.Id) is { } two && ExtraIn(c, two) < two.ExtraCount)
                        return $"Wartet: {ExtraIn(c, two)} von {two.ExtraCount} {ItemRegistry.Get(two.Extra).Name}";
                    return "Wartet: kein Platz für das Fertige";
                }
                return g.Want <= 0 ? "Bereit" : g.Got <= 0 ? "Schmilzt nicht: " + power : g.Enough ? "Schmilzt, " + power : "Schmilzt langsam: " + power;
        }
    }

    /// <summary>Was der Balken im Fenster zeigt: beim Strom Leistung (Erzeuger, Motor) oder Ladung (Akku, Werkzeug), sonst den Fortschritt.</summary>
    private double ShownProgress(BlockContainer c)
    {
        switch (c.Kind)
        {
            case ContainerKind.Generator:
                ushort id = _world.GetBlock(c.Pos);
                double max = Electrics.PartOf(id) == ElectricPart.Dynamo ? Electrics.DynamoMaxForce * Electrics.DynamoWattsPerForce
                    : Mechanics.SteamEnginePower * Electrics.SteamWattsPerForce;
                return GeneratorWatts(c.Pos, id) / max;
            case ContainerKind.SolarPanel: return SolarWatts(c.Pos, _world.GetBlock(c.Pos)) / Chips.SolarMaxWatts;
            case ContainerKind.Motor: return MotorForce(c.Pos) / (double)Electrics.MotorMaxForce;
            case ContainerKind.Charger:
                var tool = c.Slots.FirstOrDefault(NeedsCharge);
                if (tool.IsEmpty) tool = c.Slots.FirstOrDefault(s => !s.IsEmpty);
                return tool.IsEmpty ? 0 : ElectricItems.ChargeOf(tool) / (double)ElectricItems.FullCharge(tool.Id);
            default: return c.Progress;
        }
    }
}

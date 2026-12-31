using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Wasserräder und Windrotoren (Vintage-Treue 4): Segelsätze ansetzen, das Wasserrad in Stufen bauen und ausbauen, Segel brechen, wenn
/// etwas im Weg ist, und was beim Abbauen zurückkommt. Die Kraft selbst rechnet <see cref="Rotors.Power"/>.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Rechtsklick auf ein Rad oder einen Rotor mit Segeln oder Brettern. Wahr, wenn der Klick damit erledigt ist.</summary>
    private bool UseRotor(PlayerSession s, BlockPos pos, ushort id)
    {
        var st = Rotors.State(id);
        if (st.Kind == RotorKind.None) return false;
        var held = s.Inventory.SelectedStack;
        if (st.IsWind)
        {
            if (held.Id is not (ItemIds.Sail or ItemIds.LargeSail)) return false;
            ushort sail = st.Kind == RotorKind.WindSmall ? ItemIds.Sail : ItemIds.LargeSail;
            if (held.Id != sail)
                return Reply(s, st.Kind == RotorKind.WindSmall ? "An den Holzrotor passen nur Segel, keine großen Segel." : "An den großen Rotor passen nur große Segel.");
            if (st.Level >= Rotors.MaxLevel(st.Kind)) return Reply(s, "Mehr Segelsätze passen nicht an diesen Rotor.");
            if (s.Inventory.CountOf(sail) < Rotors.SailsPerSet) return Reply(s, $"Ein Segelsatz braucht {Rotors.SailsPerSet} Segel.");
            var next = st with { Level = st.Level + 1 };
            if (Rotors.Obstruction(_world, pos, next) is { } block)
                return Reply(s, $"Kein Platz für längere Segel: bei {block.X} {block.Y} {block.Z} ist etwas im Weg.");
            Take(s, sail, Rotors.SailsPerSet);
            SetRotor(pos, next);
            return true;
        }

        if (Rotors.IsBuilding(st)) return BuildWheel(s, pos, st, held.Id);

        // Wasserrad: mit Brettern zum großen Rad ausbauen (Vintage Story: in Stufen um das kleine Rad herum)
        if (!Boards.Is(held.Id)) return false; // Bretter jeder Holzart (Vintage-Treue 8, Teil 1)
        int stage = st.Kind == RotorKind.WaterSmall ? 1 : st.Level + 1;
        if (stage > Rotors.LargeWheelStages) return Reply(s, "Das große Wasserrad ist fertig.");
        int planks = Rotors.StagePlanks[stage - 1];
        if (s.Inventory.CountOf(held.Id) < planks)
            return Reply(s, $"Für {Rotors.StageNames[stage - 1]} (Stufe {stage} von {Rotors.LargeWheelStages}) braucht es {planks} Bretter.");
        var large = new RotorState(RotorKind.WaterLarge, st.Axis, stage);
        if (Rotors.Obstruction(_world, pos, large) is { } b)
            return Reply(s, $"Das große Rad braucht 5 × 5 Platz: bei {b.X} {b.Y} {b.Z} ist etwas im Weg.");
        Take(s, held.Id, planks);
        SetRotor(pos, large);
        return true;
    }

    /// <summary>Kleines Wasserrad: die nächste Stufe auf die Nabe setzen (Bretter oder Nägel in der Hand, Harz aus dem Gepäck).</summary>
    private bool BuildWheel(PlayerSession s, BlockPos pos, RotorState st, ushort held)
    {
        var stage = Rotors.SmallStages[st.Level - 1];
        bool nails = stage.Item == ItemIds.Nails0;
        if (!(nails ? Nails.Is(held) : Boards.Is(held))) return false;
        if (s.Inventory.CountOf(held) < stage.Count || s.Inventory.CountOf(ItemIds.Resin) < stage.Resin)
            return Reply(s, $"Für {stage.Name} (Stufe {st.Level} von {Rotors.SmallStages.Length}) braucht es {stage.Count} {(nails ? "Nägel und Bänder" : "Bretter")}{(stage.Resin > 0 ? $" und {stage.Resin} Harz" : "")}.");
        var next = st with { Level = st.Level == Rotors.SmallStages.Length ? 0 : st.Level + 1 };
        if (Rotors.Obstruction(_world, pos, next) is { } blocked)
            return Reply(s, $"Das Rad braucht 3 × 3 Platz: bei {blocked.X} {blocked.Y} {blocked.Z} ist etwas im Weg.");
        Take(s, held, stage.Count);
        if (stage.Resin > 0) Take(s, ItemIds.Resin, stage.Resin);
        SetRotor(pos, next);
        return true;
    }

    private void Take(PlayerSession s, ushort id, int count)
    {
        for (int i = 0; i < count; i++) s.Inventory.TakeOneOf(id, out _);
        SendInventory(s);
    }

    private void SetRotor(BlockPos pos, RotorState st)
    {
        ushort now = Rotors.Make(st);
        _world.SetByPlayer(pos, now);
        BroadcastBlock(pos, now);
    }

    /// <summary>Vintage Story: Trifft ein Segel auf einen festen Block, brechen alle Segel und fallen herunter.</summary>
    private void CheckSails()
    {
        foreach (var p in _active.ToList())
        {
            var st = Rotors.State(_world.GetBlock(p));
            if (!st.IsWind || st.Level == 0 || Rotors.Obstruction(_world, p, st) is null) continue;
            SetRotor(p, st with { Level = 0 });
            foreach (var drop in SailDrops(st)) DropFromBlock(p, drop);
        }
    }

    private static IEnumerable<ItemStack> SailDrops(RotorState st)
    {
        if (!st.IsWind || st.Level == 0) yield break;
        ushort sail = st.Kind == RotorKind.WindSmall ? ItemIds.Sail : ItemIds.LargeSail;
        int most = ItemRegistry.MaxStack(sail);
        for (int back = st.Level * Rotors.SailsPerSet; back > 0; back -= most) yield return new ItemStack(sail, System.Math.Min(back, most));
    }

    /// <summary>
    /// Was beim Abbauen außer der Nabe zurückkommt: alle Segel; vom Wasserrad etwa 80 % dessen, was in den fertigen Stufen steckt
    /// (Vintage Story). Nägel kommen als Kupfernägel zurück.
    /// </summary>
    private static IEnumerable<ItemStack> RotorExtraDrops(ushort id)
    {
        var st = Rotors.State(id);
        foreach (var d in SailDrops(st)) yield return d;
        if (!st.IsWater) yield break;
        var done = Rotors.SmallStages.Take(Rotors.IsBuilding(st) ? st.Level - 1 : Rotors.SmallStages.Length).ToArray();
        int planks = done.Where(x => x.Item == ItemIds.Board0).Sum(x => x.Count) + (st.Kind == RotorKind.WaterLarge ? Rotors.StagePlanks.Take(st.Level).Sum() : 0);
        foreach (var (item, count) in new[] { (ItemIds.Board0, planks), (ItemIds.Resin, done.Sum(x => x.Resin)), (ItemIds.Nails0, done.Where(x => x.Item == ItemIds.Nails0).Sum(x => x.Count)) })
        {
            int most = ItemRegistry.MaxStack(item);
            for (int back = (int)System.Math.Round(count * 0.8); back > 0; back -= most) yield return new ItemStack(item, System.Math.Min(back, most));
        }
    }

    /// <summary>Anzeige im Fenster eines Rads oder Rotors.</summary>
    private string RotorInfo(BlockPos p, ushort id)
    {
        var st = Rotors.State(id);
        int own = Rotors.Power(_world, p, id);
        string why;
        if (st.IsWater)
        {
            if (Rotors.IsBuilding(st))
            {
                var stage = Rotors.SmallStages[st.Level - 1];
                why = $"Im Bau: als Nächstes {stage.Name} mit {stage.Count} {(stage.Item == ItemIds.Nails0 ? "Nägeln und Bändern" : "Brettern")}{(stage.Resin > 0 ? $" und {stage.Resin} Harz" : "")}.";
            }
            else if (st.Kind == RotorKind.WaterLarge && st.Level < Rotors.LargeWheelStages)
                why = $"Im Bau: als Nächstes {Rotors.StageNames[st.Level]} mit {Rotors.StagePlanks[st.Level]} Brettern.";
            else if (Rotors.Obstruction(_world, p, st) is { } b)
                why = $"Steht still: bei {b.X} {b.Y} {b.Z} ist etwas im Weg.";
            else if (own == 0)
                why = "Steht still: keine Schaufel in fließendem Wasser.";
            else
                why = $"{Rotors.FlowingPaddles(_world, p, st)} Schaufelfelder in fließendem Wasser: gibt {own} Kraft.";
        }
        else if (st.Level == 0)
            why = ""; // „ohne Segel“ sagt schon der Name
        else if (!Rotors.OpenSky(_world, p))
            why = "Steht still: kein freier Himmel.";
        else if (own == 0 && Rotors.WindAt(_world, p.X, p.Z) < 0.2)
            why = "Steht still: Flaute.";
        else
            why = $"Gibt {own} Kraft{(Rotors.Turbulent(_world, p, st) ? " (halbiert durch einen anderen Rotor)" : "")}.";
        return Rotors.Describe(st) + "." + (why.Length > 0 ? " " + why : "") + " · " + PowerText(p);
    }
}

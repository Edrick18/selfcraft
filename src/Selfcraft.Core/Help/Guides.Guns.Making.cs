using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

/// <summary>Wie eine Schusswaffe im Spiel entsteht: welche Maschine welches Teil macht und was dann an der Waffenbank der Reihe nach kommt. Alles aus den Programmen und Bauplänen.</summary>
public static partial class Lexicon
{
    /// <summary>
    /// Wo ein Bauteil entsteht: an der Waffenbank (null) oder an der einfachsten Maschine, die genau genug arbeitet. Falsch, wenn beide es nicht machen; dann kommt es
    /// aus Walzwerk, Tiegel oder vom Amboss, und seine eigene Seite sagt mehr.
    /// </summary>
    private static bool MadeAt(ushort part, out MachineTool? tool)
    {
        tool = null;
        if (WeaponBench.For(part) is not null) return true;
        if (Machining.Making(part).OrderBy(j => j.Grade).FirstOrDefault() is not { } job) return false;
        tool = Machining.Tools.First(t => Machining.Can(t.Tool, job)).Tool;
        return true;
    }

    /// <summary>Die Maschinen, die an den Teilen dieser Waffe arbeiten, die einfachste zuerst.</summary>
    internal static MachineTool[] MachinesFor(ushort gun) =>
        [.. WeaponBench.For(gun)!.Parts.Select(p => MadeAt(p.Item, out var tool) ? tool : null).OfType<MachineTool>().Distinct().Order()];

    /// <summary>Die Reihenfolge der Fertigung, eine Zeile je Station.</summary>
    internal static string[] GunMaking(ushort gun)
    {
        var plan = WeaponBench.For(gun)!;
        string bench = GunWord(BlockIds.WeaponBench);
        var lines = new List<string>();
        var parts = plan.Parts.Select(p => p.Item).Distinct().ToList();
        string Names(IEnumerable<ushort> items) => string.Join(", ", items.Select(Recipes.IngredientName));
        foreach (var tool in MachinesFor(gun)) lines.Add($"{Machining.Info(tool).Name}: {Names(parts.Where(p => MadeAt(p, out var t) && t == tool))}");
        var byHand = parts.Where(p => MadeAt(p, out var t) && t is null).ToList();
        if (byHand.Count > 0) lines.Add($"{bench}: {Names(byHand)}");
        var rest = parts.Where(p => !MadeAt(p, out _)).ToList();
        if (rest.Count > 0) lines.Add($"Dazu: {Names(rest)}");
        lines.Add($"Zusammensetzen an der {bench}: {string.Join(", dann ", plan.Steps.Select(s => $"{s.Name} ({WeaponBench.ToolName(s.Tool)})"))}");
        return [.. lines.Select((l, i) => $"{i + 1}. {l}")];
    }

    /// <summary>Wie die Waffe lädt und nachlädt, in einem Wort.</summary>
    internal static string GunKind(Gun g) => g.Load switch
    {
        LoadKind.Muzzle => "Vorderlader",
        LoadKind.Cylinder => "Trommel",
        LoadKind.Breech => "Kipplauf",
        LoadKind.Magazine => g.Automatic ? "Magazin, Dauerfeuer" : g.Action == GunAction.Bolt ? "Magazin, Kammerhebel" : "Magazin",
        _ => g.Action switch { GunAction.Lever => "Bügel", GunAction.Pump => "Pumpgriff", _ => "Kammerhebel" },
    };

    /// <summary>Die Zeilen einer Waffe, eines Teils oder einer Patrone in der Wertetabelle ihrer Seite.</summary>
    private static IEnumerable<string> GunRows(ushort item)
    {
        if (GunItems.Of(item) is { } gun)
        {
            yield return $"Epoche|{RuinChests.EpochName(gun.Epoch)}";
            yield return $"Bauart|{GunKind(gun)}";
            yield return $"Munition|{Calibers.Names(gun.Calibers)}";
            if (GunStats.Of(GunBuild.Equipped(item)) is { Rounds: > 1 } stats) yield return $"Schuss je Ladung|{stats.Rounds}";
            if (MachinesFor(item) is { Length: > 0 } tools) yield return $"Maschinen|{string.Join(", ", tools.Select(t => Machining.Info(t).Name))}, zusammengesetzt an der {GunWord(BlockIds.WeaponBench)}";
        }
        else if (GunParts.Of(item) is { } part)
        {
            yield return $"Epoche|{RuinChests.EpochName(part.Epoch)}";
            yield return $"Platz|{GunParts.SlotName(part.Slot)}";
            yield return $"Passt an|{string.Join(", ", part.Fits.Select(GunWord))}";
            if (part.Capacity > 0) yield return $"Fasst|{part.Capacity} {Calibers.Names([part.Caliber])}";
        }
        else if (Calibers.Of(item) is { } ammo) yield return $"Epoche|{RuinChests.EpochName(ammo.Epoch)}";
    }
}

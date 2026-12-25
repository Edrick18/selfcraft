using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

/// <summary>
/// Was auf einer Waffenbank zu sehen ist: Bauplan, Schritt, Fortschritt darin (0 bis <see cref="Full"/>) und die aufgelegten Teile, je eines ein Feld wie in
/// <see cref="BenchPlan.Parts"/>. <paramref name="Working"/>: Gerade arbeitet jemand daran.
/// </summary>
public sealed record BenchView(int Plan, int Step, int Progress, bool Working, ItemStack[] Laid)
{
    public const int Full = 16;

    public bool Same(BenchView o) => Plan == o.Plan && Step == o.Step && Progress == o.Progress && Working == o.Working && Laid.AsSpan().SequenceEqual(o.Laid);

    /// <summary>Die Zeile beim Anschauen der Bank: nur, was gerade ist.</summary>
    public static string Line(BenchView? v)
    {
        if (v is null || WeaponBench.Plan(v.Plan) is not { } plan) return "Leer";
        string name = plan.IsRepair ? $"{ItemRegistry.Get(plan.Output).Name} ausbessern" : ItemRegistry.Get(plan.Output).Name;
        var missing = plan.Parts.Select((p, i) => (p.Count, i)).Where(x => x.i >= v.Laid.Length || v.Laid[x.i].Count < x.Count)
            .Select(x => (x.Count > 1 ? $"{(x.i < v.Laid.Length ? v.Laid[x.i].Count : 0)} von {x.Count} × " : "") + plan.PartName(x.i)).ToList();
        var step = plan.Steps[System.Math.Min(v.Step, plan.Steps.Length - 1)];
        return $"{name} · Schritt {v.Step + 1} von {plan.Steps.Length}: {step.Name} ({WeaponBench.ToolName(step.Tool)})" + (missing.Count > 0 ? "\nEs fehlt: " + string.Join(", ", missing) : "");
    }
}

/// <summary>Reiter in der Auswahl der Baupläne.</summary>
public enum BenchGroup : byte
{
    Guns,
    Bows,
    Barrels,
    Parts,
    Other,
    Ammo,
}

public static partial class WeaponBench
{
    /// <summary>Unter welchem Reiter ein Plan steht: Es entscheidet, was dabei herauskommt.</summary>
    public static BenchGroup GroupOf(BenchPlan plan) =>
        GunItems.Of(plan.Output) is not null ? BenchGroup.Guns
        : Hunting.LauncherOf(plan.Output) is not null ? BenchGroup.Bows
        : GunParts.Of(plan.Output) is { } part ? part.Slot == PartSlot.Barrel ? BenchGroup.Barrels : BenchGroup.Parts
        : Calibers.Of(plan.Output) is not null ? BenchGroup.Ammo
        : BenchGroup.Other;

    public static string GroupName(BenchGroup group) => group switch
    {
        BenchGroup.Guns => "Schusswaffen",
        BenchGroup.Bows => "Bögen und Armbrüste",
        BenchGroup.Barrels => "Läufe",
        BenchGroup.Parts => "Schäfte und Anbauteile",
        BenchGroup.Ammo => "Patronen",
        _ => "Sonstiges",
    };

    /// <summary>Höhe der Tischplatte in Pixeln.</summary>
    public const int Top = 14;

    /// <summary>So viele Sekunden Arbeit nutzen das Werkzeug einmal ab.</summary>
    public const double WearSeconds = 2;

    /// <summary>So oft klingt die Arbeit.</summary>
    public const double SoundSeconds = 0.5;

    /// <summary>Passt dieses Werkzeug zum Schritt?</summary>
    public static bool Fits(BenchTool tool, ItemStack held) => ItemRegistry.Tool(held) is { } t && tool switch
    {
        BenchTool.Knife => t.Kind == ToolKind.Knife,
        BenchTool.Hammer => t.Kind == ToolKind.Hammer,
        BenchTool.Drill => held.Id == ItemIds.SpoonBit,
        _ => held.Id == ItemIds.GunFile,
    };

    /// <summary>Gehört dieses Werkzeug an die Bank? Dann arbeitet die linke Maustaste, statt die Bank abzubauen.</summary>
    public static bool IsTool(ItemStack held) => Enum.GetValues<BenchTool>().Any(t => Fits(t, held));

    /// <summary>Das erste Teil, das bis zu diesem Schritt noch fehlt, −1 ohne.</summary>
    public static int Missing(BenchPlan plan, int step, IReadOnlyList<ItemStack> laid)
    {
        for (int i = 0; i < plan.Parts.Length; i++)
            if (plan.Parts[i].Step <= step && laid[i].Count < plan.Parts[i].Count) return i;
        return -1;
    }

    /// <summary>Auf welches Feld dieser Gegenstand als Nächstes gehört, −1, wenn auf keines.</summary>
    public static int PlaceFor(BenchPlan plan, ItemStack part, IReadOnlyList<ItemStack> laid)
    {
        if (part.IsEmpty) return -1;
        for (int i = plan.IsRepair ? 1 : 0; i < plan.Parts.Length; i++)
            if (plan.Accepts(i, part.Id) && laid[i].Count < plan.Parts[i].Count && (laid[i].IsEmpty || laid[i].WithCount(1) == part.WithCount(1))) return i;
        return -1;
    }

    /// <summary>Wie dieser Schritt klingt: nach dem, was er tut, sonst nach dem Werkzeug.</summary>
    public static (Sound Sound, float Gain, float Pitch) WorkSound(BenchStep step) => step.Own == Sound.None ? WorkSound(step.Tool) : (step.Own, 0.9f, 1);

    /// <summary>Wie die Arbeit mit diesem Werkzeug klingt.</summary>
    public static (Sound Sound, float Gain, float Pitch) WorkSound(BenchTool tool) => tool switch
    {
        BenchTool.Knife => (Sound.BenchCarve, 1, 1),
        BenchTool.Hammer => (Sound.AnvilHit, 0.45f, 1.5f),
        BenchTool.Drill => (Sound.BenchBore, 1, 1),
        _ => (Sound.BenchFile, 1, 1),
    };
}

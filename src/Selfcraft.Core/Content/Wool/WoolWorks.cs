using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content.Wool;

/// <summary>Ein Arbeitsgang an einem Gerät: so viele hinein, so viele heraus, so lange (Sekunden mit voller Kraft). Die Farbe geht mit.</summary>
public sealed record WoolStep(WoolPart Part, ushort In, int Need, ushort Out, int Gives, double Seconds);

/// <summary>Ein Handgriff mit dem Werkzeug in der Hand: rechte Taste halten, das Material liegt im Inventar.</summary>
public sealed record HandStep(ushort Tool, ushort In, int Need, ushort Out, double Seconds);

/// <summary>Was in einem Gerät liegt, wie es das Spiel zeichnet: Material, fertige Ware, Fortschritt (0 bis 99) und ob es gerade arbeitet.</summary>
public readonly record struct WoolView(ItemStack In, ItemStack Out, int Percent, bool Works)
{
    public bool IsEmpty => In.IsEmpty && Out.IsEmpty;
}

/// <summary>
/// Von der Wolle zum Tuch: die Arbeitsgänge an den Geräten und in der Hand. Vintage Story hat nur das Leinen; Mengen und Zeiten sind von Claude gesetzt und vorläufig,
/// ausgerichtet an der Leinenkette (vier Fäden ergeben ein Tuch).
/// </summary>
public static class WoolWorks
{
    public const int InSlot = 0, OutSlot = 1, Slots = 2;

    /// <summary>So viel Material liegt höchstens auf; so viel fertige Ware, dann wartet das Gerät.</summary>
    public const int MostIn = 32, MostOut = 32;

    public static readonly WoolStep[] Steps =
    [
        new(WoolPart.Wheel, WoolIds.Roving, 2, WoolIds.Yarn, 3, 5),
        new(WoolPart.Wheel, ItemIds.FlaxFibers, 6, ItemIds.Cordage, 2, 5),
        new(WoolPart.WeightLoom, WoolIds.Yarn, 4, WoolIds.Cloth, 1, 24),
        new(WoolPart.WeightLoom, ItemIds.Cordage, 4, ItemIds.Linen, 1, 24),
        new(WoolPart.TreadleLoom, WoolIds.Yarn, 4, WoolIds.Cloth, 1, 9),
        new(WoolPart.TreadleLoom, ItemIds.Cordage, 4, ItemIds.Linen, 1, 9),
        new(WoolPart.Carder, WoolIds.Washed, 2, WoolIds.Roving, 2, 2.5),
        new(WoolPart.SpinFrame, WoolIds.Roving, 4, WoolIds.Yarn, 8, 5),
        new(WoolPart.SpinFrame, ItemIds.FlaxFibers, 8, ItemIds.Cordage, 4, 5),
        new(WoolPart.PowerLoom, WoolIds.Yarn, 3, WoolIds.Cloth, 1, 4),
        new(WoolPart.PowerLoom, ItemIds.Cordage, 3, ItemIds.Linen, 1, 4),
        new(WoolPart.FullingMill, WoolIds.Cloth, 1, WoolIds.Felt, 1, 8),
        new(WoolPart.FullingMill, WoolIds.Roving, 3, WoolIds.Felt, 1, 12),
        new(WoolPart.Wheel, DyeingIds.RawSilk, 2, DyeingIds.SilkThread, 2, 5), // Seide (Paket Dyeing): zwirnen und weben wie Flachs
        new(WoolPart.SpinFrame, DyeingIds.RawSilk, 4, DyeingIds.SilkThread, 4, 4),
        new(WoolPart.WeightLoom, DyeingIds.SilkThread, 4, DyeingIds.SilkCloth, 1, 24),
        new(WoolPart.TreadleLoom, DyeingIds.SilkThread, 4, DyeingIds.SilkCloth, 1, 9),
        new(WoolPart.PowerLoom, DyeingIds.SilkThread, 3, DyeingIds.SilkCloth, 1, 4),
    ];

    /// <summary>In der Hand: mit den Handkarden kämmen, mit der Handspindel spinnen.</summary>
    public static readonly HandStep[] ByHand =
    [
        new(WoolIds.Cards, WoolIds.Washed, 1, WoolIds.Roving, 1.6),
        new(WoolIds.Spindle, WoolIds.Roving, 1, WoolIds.Yarn, 3),
        new(WoolIds.Spindle, ItemIds.FlaxFibers, 4, ItemIds.Cordage, 3),
        new(WoolIds.Spindle, DyeingIds.RawSilk, 1, DyeingIds.SilkThread, 3),
    ];

    public static WoolStep? StepFor(WoolPart part, ushort item) => item == 0 ? null : Array.Find(Steps, s => s.Part == part && s.In == item);

    /// <summary>Der Arbeitsgang für genau dieses Material: Er hängt bei kardierter Wolle an ihrer Feinheit.</summary>
    public static WoolStep? StepFor(WoolPart part, ItemStack input) => StepFor(part, input.Id) is { } step ? Graded(step, Fleece.GradeOf(input)) : null;

    /// <summary>
    /// Feine Wolle zieht sich an Spinnrad und Spinnmaschine zu mehr Garn aus, grobe zu weniger; dafür verfilzt grobe in der Walkmühle leichter und braucht ein Stück weniger.
    /// </summary>
    public static WoolStep Graded(WoolStep step, byte grade) => step.In != WoolIds.Roving ? step : (step.Part, grade) switch
    {
        (WoolPart.Wheel, Fleece.Fine) => step with { Gives = step.Gives + 1 },
        (WoolPart.Wheel, Fleece.Coarse) => step with { Gives = step.Gives - 1 },
        (WoolPart.SpinFrame, Fleece.Fine) => step with { Gives = step.Gives + 2 },
        (WoolPart.SpinFrame, Fleece.Coarse) => step with { Gives = step.Gives - 2 },
        (WoolPart.FullingMill, Fleece.Coarse) => step with { Need = step.Need - 1 },
        _ => step,
    };

    /// <summary>Was bei einem Arbeitsgang herauskommt: Die Farbe geht mit, die Feinheit nur bis zum Spinnen.</summary>
    public static ItemStack Made(WoolStep step, ItemStack input, int count) =>
        new(step.Out, count, 0, Fleece.HasGrade(step.Out) ? Fleece.GradeOf(input) : 0) { Hue = HueAfter(step, input) };

    public static bool Takes(WoolPart part, ushort item) => StepFor(part, item) is not null;

    /// <summary>Passt dieses Material zu dem, was schon aufliegt?</summary>
    public static bool Fits(WoolPart part, ItemStack held, ItemStack input) => Takes(part, held.Id) && (input.IsEmpty || input.Id == held.Id && input.Hue == held.Hue && input.Extra == held.Extra && input.Count < MostIn);

    /// <summary>Der Arbeitsgang, der jetzt läuft, wenn Kraft da ist: genug Material, und die fertige Ware ist dieselbe und hat noch Platz.</summary>
    public static WoolStep? Running(WoolPart part, ItemStack input, ItemStack output) =>
        StepFor(part, input) is { } step && input.Count >= step.Need && (output.IsEmpty || output.SameKind(Made(step, input, 1)) && output.Count + step.Gives <= MostOut) ? step : null;

    /// <summary>Die Farbe des Materials geht mit, außer an Leinen: Das trägt seine Farbe in der Kennung.</summary>
    public static byte HueAfter(WoolStep step, ItemStack input) => WoolIds.IsColoured(step.Out) ? input.Hue : (byte)0;

    /// <summary>Was mit diesem Werkzeug und diesem Inventar jetzt geht: der erste Handgriff, zu dem genug da ist, und das Feld.</summary>
    public static (HandStep Step, int Slot)? NextByHand(ushort tool, Func<int, ItemStack> slot, int slots)
    {
        foreach (var step in ByHand)
        {
            if (step.Tool != tool) continue;
            for (int i = 0; i < slots; i++)
                if (slot(i) is { IsEmpty: false } s && s.Id == step.In && s.Count >= step.Need) return (step, i);
        }
        return null;
    }

    public static bool IsHandTool(ushort id) => id is WoolIds.Cards or WoolIds.Spindle;

    /// <summary>Das fehlt, wenn kein Handgriff geht.</summary>
    public static string MissingText(ushort tool) => tool == WoolIds.Cards ? "Zum Kardieren brauchst du gewaschene Wolle im Inventar."
        : $"Zum Spinnen brauchst du kardierte Wolle oder {Array.Find(ByHand, h => h.In == ItemIds.FlaxFibers)!.Need} Flachsfasern im Inventar. Rohseide geht auch.";

    // ---------------- Anzeige ----------------

    /// <summary>Das dritte Stück der Anzeige trägt Fortschritt und ob es arbeitet; das Gerät selbst dient als Träger.</summary>
    public static ItemStack Marker(WoolPart part, int percent, bool works) => new(WoolIds.Item(part), 1, 0, percent << 1 | (works ? 1 : 0));

    public static WoolView View(IReadOnlyList<ItemStack>? shown) => shown is not { Count: 3 } ? default : new(shown[0], shown[1], shown[2].Extra >> 1, (shown[2].Extra & 1) != 0);

    /// <summary>Für das Infofeld: was aufliegt, was fertig ist und woran es hängt.</summary>
    public static string Line(ushort block, WoolView v)
    {
        var kind = WoolIds.Of(block).Kind;
        var lines = new List<string>();
        if (!v.In.IsEmpty) lines.Add($"Darauf: {v.In.Count} {ItemRegistry.Describe(v.In)}");
        if (!v.Out.IsEmpty) lines.Add($"Fertig: {v.Out.Count} {ItemRegistry.Describe(v.Out)}");
        if (lines.Count == 0) lines.Add("Leer");
        else if (Running(kind.Part, v.In, v.Out) is not null) lines.Add($"{v.Percent} %");
        else if (StepFor(kind.Part, v.In) is { } step && v.In.Count < step.Need) lines.Add($"Es fehlen noch {step.Need - v.In.Count}");
        return string.Join("\n", lines);
    }

    /// <summary>Was man zu einem Gerät hört, solange es arbeitet: Klang und alle wie viel Sekunden.</summary>
    public static (Sound Sound, double Every, float Pitch) Beat(WoolPart part) => part switch
    {
        WoolPart.Wheel => (Sound.Stringing, 0.9, 1.25f),
        WoolPart.WeightLoom => (Sound.CraftWork, 1.6, 0.8f),
        WoolPart.TreadleLoom => (Sound.ChurnStroke, 1.1, 1.3f),
        WoolPart.Carder => (Sound.Stringing, 1.3, 0.7f),
        WoolPart.SpinFrame => (Sound.Stringing, 0.7, 1.4f),
        WoolPart.PowerLoom => (Sound.ChurnStroke, 0.55, 1.5f),
        _ => (Sound.ChurnStroke, 0.8, 0.7f),
    };
}

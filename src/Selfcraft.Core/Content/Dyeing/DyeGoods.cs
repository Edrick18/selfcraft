using Selfcraft.Core.Content.Wool;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Was man färben und waschen kann: Stoff, Garn, Leder und Kleidung, und wie nass und wie sauber es ist. Beides steht in freien Bits von <see cref="ItemStack.Extra"/> (die Feinheit
/// der Wolle belegt die unteren). Nasses lässt sich weiter verarbeiten, nur der nächste Gang im Sud wartet, bis es an der Leine getrocknet ist.
/// </summary>
public static class DyeGoods
{
    private const int WetShift = 20, WetMask = 7 << WetShift, CleanBit = 1 << 23;

    /// <summary>Tropfnass; 0 ist trocken.</summary>
    public const int Soaked = 7;

    /// <summary>Alle Bits, die hier vergeben sind.</summary>
    public const int Flags = WetMask | CleanBit;

    public static int WetOf(ItemStack s) => s.IsEmpty || !Takes(s.Id) ? 0 : (s.Extra & WetMask) >> WetShift;
    public static ItemStack Wet(ItemStack s, int level = Soaked) => s with { Extra = s.Extra & ~WetMask | System.Math.Clamp(level, 0, Soaked) << WetShift };

    /// <summary>Mit Seife gewaschen: Fett und Schlichte sind heraus, die nächste Farbe zieht tiefer ein. Der nächste Farbgang verbraucht es.</summary>
    public static bool IsClean(ItemStack s) => !s.IsEmpty && Takes(s.Id) && (s.Extra & CleanBit) != 0;
    public static ItemStack Clean(ItemStack s, bool clean = true) => s with { Extra = clean ? s.Extra | CleanBit : s.Extra & ~CleanBit };

    /// <summary>Ohne Nässe und Seife, sonst dasselbe.</summary>
    public static ItemStack Plain(ItemStack s) => s with { Extra = s.Extra & ~Flags };

    // ---------------- Was sich färben lässt ----------------

    public static bool IsLinen(ushort id) => id is ItemIds.Linen or ItemIds.MordantLinen || DyeingIds.LinenHue(id) is not null;
    public static bool IsLeather(ushort id) => id == ItemIds.Leather || GlazeIds.IsDyedLeather(id);

    /// <summary>Alles, was in Sud, Küpe und Seifenlauge gehört: Leinen, Leder, Wolle ohne die ungewaschene, Seide und jedes Kleid, das Farbe trägt.</summary>
    public static bool Takes(ushort id) => id != 0 && (IsLinen(id) || IsLeather(id) || id != WoolIds.RawWool && Wardrobe.Carries(id));

    /// <summary>Tierische Faser nimmt Farbe leichter an als Pflanzenfaser: Wolle, Seide, Leder.</summary>
    public static bool IsAnimal(ushort id) => WoolIds.IsColoured(id) || DyeingIds.IsSilk(id) || IsLeather(id);

    /// <summary>So viele Stück auf einmal; das Kleinzeug (Vlies, Garn, Faden) zählt zu viert wie im Fass.</summary>
    public static int Most(ushort id) => id is WoolIds.Washed or WoolIds.Roving or WoolIds.Yarn or DyeingIds.RawSilk or DyeingIds.SilkThread ? 16 : System.Math.Min(8, ItemRegistry.MaxStack(id));

    /// <summary>So viel Farbe zieht ein Stapel aus dem Bad: je Stück Tuch eins, vier Garne eins.</summary>
    public static int Load(ItemStack s) => s.IsEmpty ? 0 : System.Math.Max(1, (s.Count * 8 + Most(s.Id) - 1) / System.Math.Max(1, Most(s.Id)));

    /// <summary>Die Farbe, die es hat; null: keine.</summary>
    public static Dye? ColorOf(ItemStack s) => s.IsEmpty ? null : IsLinen(s.Id) ? DyeingIds.LinenHue(s.Id)
        : s.Id == GlazeIds.PinkLeather ? Shades.Pink : GlazeIds.IsDyedLeather(s.Id) ? GlazeIds.LeatherDyes[s.Id - GlazeIds.LeatherFrom] : Wardrobe.DyeOf(s);

    /// <summary>Dasselbe Ding in dieser Farbe; Leder gibt es nur in den Grundfarben, und braunes ist gewöhnliches.</summary>
    public static ItemStack Colored(ItemStack s, Dye d) =>
        IsLinen(s.Id) ? s with { Id = DyeingIds.LinenOf(d) }
        : IsLeather(s.Id) ? s with { Id = d == Shades.Pink ? GlazeIds.PinkLeather : GlazeIds.LeatherOf(Shades.Base(d)) ?? ItemIds.Leather }
        : Wardrobe.Dyed(s, d);

    /// <summary>Hält die Farbe schon ohne Alaun im Bad: gebeiztes Leinen und Leder (der Gerbstoff beizt).</summary>
    public static bool IsMordanted(ushort id) => id == ItemIds.MordantLinen || IsLeather(id);

    // ---------------- Name ----------------

    /// <summary>„(nass)“, „(gewaschen)“, leer bei allem anderen.</summary>
    public static string Mark(ItemStack s) => WetOf(s) is var w && w > 0 ? w == Soaked ? "nass" : "feucht" : IsClean(s) ? "gewaschen" : "";

    /// <summary>Der Name mit der Nässe; steht schon etwas in Klammern, kommt sie dahinter.</summary>
    public static string Named(ItemStack s, string name) =>
        Mark(s) is not { Length: > 0 } mark ? name : name.EndsWith(')') ? $"{name[..^1]}, {mark})" : $"{name} ({mark})";
}

using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Wie ein Schneemann gerade aussieht: Größen seiner Kugeln (0–5, −1: noch keine), wie weit er geschmolzen ist (0–1) und was er trägt. Arme: 0 bis 2 Stöcke;
/// Kohle: 1 Augen, 2 dazu der Mund, 3 dazu die Knöpfe.
/// </summary>
public readonly record struct SnowmanLook(int Low, int Middle, int Head, double Melt, ushort Hat, ushort Scarf, bool Nose, int Coal, int Arms, ushort Tool)
{
    public static readonly SnowmanLook Plain = new(5, 3, 1, 0, 0, 0, true, 3, 2, 0);

    public int Balls => Low < 0 ? 0 : Middle < 0 ? 1 : Head < 0 ? 2 : 3;
}

/// <summary>Schneekugeln und Schneemänner: Größen, Plätze, Schmelze. Alle Zahlen sind vorläufig.</summary>
public static class Snowmen
{
    /// <summary>Plätze: Hut, Schal, Nase, Kohle, Arme, was er hält. Dahinter liegt beim Melden der Zustand selbst.</summary>
    public const int Hat = 0, Scarf = 1, Nose = 2, Coal = 3, Arms = 4, Tool = 5, Slots = 6;

    /// <summary>So viele Schneebälle gibt eine Kugel dieser Größe zurück.</summary>
    public static int Snowballs(int size) => 1 + size;

    /// <summary>Halbmesser einer Kugel in Pixeln.</summary>
    public static float Radius(int size) => 2.7f + size * 0.93f;

    // Setting: je Kugel vier Bit, Größe + 1
    public static int Pack(int low, int middle, int head) => low + 1 | middle + 1 << 4 | head + 1 << 8;
    public static (int Low, int Middle, int Head) Unpack(int setting) => ((setting & 15) - 1, (setting >> 4 & 15) - 1, (setting >> 8 & 15) - 1);

    /// <summary>Grad über null mal Stunden, bis er ganz weg ist; im Regen geht es dreimal so schnell. Fällt Schnee, bessert er ihn langsam aus.</summary>
    public const double MeltDegreeHours = 160, RainFactor = 3, MendPerHour = 0.04;

    /// <summary>Anteil, der je Spielstunde schmilzt (negativ: es schneit ihn wieder heil).</summary>
    public static double MeltPerHour(double temperature, bool rain, bool snow) =>
        temperature > 0 ? System.Math.Max(temperature, 1) / MeltDegreeHours * (rain ? RainFactor : 1) : snow ? -MendPerHour : 0;

    private const int HeadPlace = 3; // Feld der Garderobe

    public static bool IsHat(ushort id) => Wardrobe.Info(id) is { Slot: HeadPlace } || !BlockRegistry.Exists(id) && ItemRegistry.Armor(id) is { Piece: ArmorPiece.Helmet };

    public static bool IsScarf(ushort id) => Wardrobe.Info(id) is { Cut: GarbCut.Scarf };

    public static bool IsCoal(ushort id) => id is ItemIds.Charcoal or ItemIds.Coal or 3402;

    /// <summary>Was er in den Arm nimmt: jedes Werkzeug und jede Waffe, dazu Fackel und Laterne nicht, er schmölze ja.</summary>
    public static bool IsHeld(ushort id) => !BlockRegistry.Exists(id) && ItemRegistry.Exists(id) && ItemRegistry.Tool(id) is not null;

    /// <summary>Wohin dieses Ding am Schneemann gehört, −1: nirgends.</summary>
    public static int SlotFor(ushort id) =>
        id == 0 ? -1 : IsHat(id) ? Hat : IsScarf(id) ? Scarf : id == ItemIds.Carrot ? Nose : IsCoal(id) ? Coal : id == ItemIds.Stick ? Arms : IsHeld(id) ? Tool : -1;

    public static int Most(int slot) => slot switch { Coal => 3, Arms => 2, _ => 1 };

    // ---------------- Melden ----------------

    /// <summary>Alles für das Spiel: die Plätze, dahinter ein Stapel, dessen Extra Größen und Schmelze trägt (sieben Bit, damit nicht jede Kleinigkeit gemeldet wird).</summary>
    public static ItemStack[] Show(ItemStack[] slots, int setting, double melt) =>
        [.. slots, new ItemStack(LeisureIds.Snowman, 1, Extra: setting | (int)System.Math.Round(System.Math.Clamp(melt, 0, 1) * 64) << 12)];

    public static SnowmanLook? View(IReadOnlyList<ItemStack>? shown)
    {
        if (shown is null || shown.Count != Slots + 1 || shown[Slots].Id != LeisureIds.Snowman) return null;
        var (low, middle, head) = Unpack(shown[Slots].Extra & 0xfff);
        static ushort Id(ItemStack s) => s.IsEmpty ? (ushort)0 : s.Id;
        return new(low, middle, head, (shown[Slots].Extra >> 12 & 127) / 64.0, Id(shown[Hat]), Id(shown[Scarf]), !shown[Nose].IsEmpty,
            shown[Coal].IsEmpty ? 0 : shown[Coal].Count, shown[Arms].IsEmpty ? 0 : shown[Arms].Count, Id(shown[Tool]));
    }

    /// <summary>Mitten der Kugeln über dem Boden (Pixel) und ihre Halbmesser, geschmolzen: Sie sacken zusammen und werden kleiner.</summary>
    public static (float Y, float R)[] Stack(SnowmanLook look)
    {
        var all = new List<(float, float)>();
        float top = 0, shrink = (float)(1 - 0.62 * look.Melt);
        foreach (int size in (int[])[look.Low, look.Middle, look.Head])
        {
            if (size < 0) break;
            float r = Radius(size) * shrink, y = all.Count == 0 ? r * 0.94f : top + r * 0.8f;
            all.Add((y, r));
            top = y + r * 0.94f;
        }
        return [.. all];
    }

    /// <summary>Zeile beim Anschauen.</summary>
    public static string? Line(SnowmanLook? view) => view is not { } v ? null
        : v.Balls < 3 ? "Ihm fehlt noch eine Kugel"
        : v.Melt > 0.66 ? "Fast geschmolzen" : v.Melt > 0.3 ? "Schmilzt" : v.Melt > 0.06 ? "Taut an" : null;
}

using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Farbtöne hinter den zehn von <see cref="Dyes.All"/>, heller oder tiefer: Sie entstehen nur im Sud und in der Küpe, je nachdem, wie lange und wie oft ein Stück darin war. Sie
/// stehen wie die Grundfarben in <see cref="Items.ItemStack.Hue"/> (1 + Farbe) und stecken in Spielständen: nur hinten anfügen, und nie mehr als 15, denn die Aussehen-Kennungen
/// (<see cref="Wardrobe.LookOf"/>) haben je Stück 16 Plätze. Alles, was je Farbe eine eigene Kennung hat (Teppiche, Leder, Putz), nimmt die Grundfarbe dazu (<see cref="Base"/>).
/// </summary>
public static class Shades
{
    public const Dye Pink = (Dye)10, LightBlue = (Dye)11, PaleYellow = (Dye)12, DarkRed = (Dye)13, DarkBlue = (Dye)14;

    /// <summary>Grundfarben und Töne zusammen.</summary>
    public const int Count = 15;

    public static readonly Dye[] All = [.. Enumerable.Range(0, Count).Select(i => (Dye)i)];

    /// <summary>Nur die Töne, ohne die Grundfarben.</summary>
    public static IEnumerable<Dye> Extra => All.Skip(Dyes.Count);

    public static (byte R, byte G, byte B) Rgb(Dye d) => d switch
    {
        Pink => (196, 134, 138),
        LightBlue => (120, 157, 192),
        PaleYellow => (214, 192, 138),
        DarkRed => (118, 40, 40),
        _ => (46, 64, 112),
    };

    public static string Key(Dye d) => d switch { Pink => "pink", LightBlue => "light_blue", PaleYellow => "pale_yellow", DarkRed => "dark_red", _ => "dark_blue" };

    /// <summary>Eigenschaftswort ohne Endung wie bei <see cref="Dyes.Adjective"/>.</summary>
    public static string Adjective(Dye d) => d switch { Pink => "Rosafarben", LightBlue => "Hellblau", PaleYellow => "Blassgelb", DarkRed => "Dunkelrot", _ => "Dunkelblau" };

    /// <summary>Die Grundfarbe, der ein Ton am nächsten steht.</summary>
    public static Dye Base(Dye d) => d switch { Pink or DarkRed => Dye.Red, LightBlue or DarkBlue => Dye.Blue, PaleYellow => Dye.Yellow, _ => d };
}

using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

// Das geschneiderte Polsterwams (Gruppe Metall, Vintage Story: tailoredgambeson) in zwölf Farben: ungefärbt, die zehn Farben und Rosa. Die Farbe steht wie bei den
// Leinenkleidern in ItemStack.Hue; Rosa gibt es nur als Leinen, darum hat es hier eine eigene Stelle hinter den zehn.
public static partial class Wardrobe
{
    /// <summary>Rosa, die Farbe hinter der letzten von <see cref="Dyes.All"/>; nur das geschneiderte Polster trägt sie.</summary>
    public const Dye Pink = (Dye)Dyes.Count;

    /// <summary>Zwölf Farben: ungefärbt und elf gefärbte.</summary>
    public const int TailoredColors = Dyes.Count + 2;

    public static bool IsTailored(ushort id) => id >= MetalItems.Tailored0 && id < MetalItems.Tailored0 + ArmorParts.BodySpots;

    /// <summary>Alle zwölf Farben eines geschneiderten Polsters, ungefärbt zuerst.</summary>
    public static IEnumerable<ItemStack> TailoredSet(ushort id) => Enumerable.Range(0, TailoredColors).Select(i => new ItemStack(id, 1) { Hue = (byte)i });

    /// <summary>Name der Farbe als Hauptwort, auch für Rosa.</summary>
    public static string ColorName(Dye d) => d == Pink ? "Rosa" : Dyes.Noun(d);

    /// <summary>Farbton des Tuchs, auch für Rosa.</summary>
    public static (byte R, byte G, byte B) ToneOf(Dye d) => d == Pink ? ((byte)196, (byte)134, (byte)138) : Dyes.Rgb(d);

    /// <summary>Die Kachel des Polsters in dieser Farbe; null, wenn sie nicht zum geschneiderten Polster gehört.</summary>
    private static int? TailoredTile(int tile, Dye d) =>
        tile == ArmorFormTiles.Tile(ArmorFormTiles.Quilt0) || tile == ArmorFormTiles.Tile(ArmorFormTiles.QuiltTrim0) ? tile + 1 + (int)d : d == Pink ? tile : null;
}

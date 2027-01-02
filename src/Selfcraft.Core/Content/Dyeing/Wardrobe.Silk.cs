namespace Selfcraft.Core.Content;

/// <summary>Paket Dyeing: Kleider aus Seide. Zwei tragen jede Farbe, die übrigen ihre feste (Rezepte in Wardrobe.Ways.cs).</summary>
public static partial class Wardrobe
{
    /// <summary>Diese beiden sind ungefärbt weiß und nehmen Farbe an; nur hinten anfügen, die Stelle steckt in den Farbkennungen. Eine Eigenschaft, kein Feld: Sie wird gelesen, ehe die Felder dieser Datei gesetzt wären.</summary>
    public static ushort[] SilkWear => [Of("noble_shirt"), Of("silk_gloves")];
}

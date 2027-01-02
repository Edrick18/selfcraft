using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Was man einem Gegenstand von außen ansieht, obwohl es nicht in seiner Kennung steht: die Bauart einer Schusswaffe samt brennender Lampe, die Holzart eines Schafts oder Bogens,
/// ob Metall glüht oder gehärtet ist (<see cref="Hardening.Look"/>), wie voll ein Rähmchen ist, die Honigsorte, was im Wachstuch steckt
/// (<see cref="Meshing.HiveLooks"/>), die Farbe des Tons (<see cref="Clays"/>), die Rasse an Ei, Fell und Trophäe. Nur das melden wir den Mitspielern, nicht Ladung, Abnutzung oder genaue Temperatur.
/// </summary>
public static class HeldLook
{
    /// <summary>Das Sichtbare als Zahl: bei Waffen und Holz der Teil von <see cref="ItemStack.Extra"/>, bei Metall Glut und Zustand, bei der Imkerei der Zustand. 0: wie aus dem Katalog.</summary>
    public static int Extra(ItemStack s) => s.IsEmpty ? 0 : Clays.Carries(s.Id) ? (int)Clays.HueOf(s) << HueShift | Seen(s) : Content.Wardrobe.DyeOf(s) is not null ? s.Hue << HueShift
        : Content.Herdbook.BreedMarks.Of(s) is not null || Content.TinCups.IsFull(s) ? s.Hue << HueShift : Content.KilnIds.IsPipe(s.Id) || Content.KilnIds.IsTinted(s.Id) ? s.Hue << HueShift | (Content.KilnIds.IsPipe(s.Id) ? Content.Glassworks.Look(s) : 0) : Content.Bottles.IsFull(s.Id) ? s.Hue << HueShift | s.Extra & (1 << HueShift) - 1 : Content.Herdbook.Trophies.Is(s.Id) || Content.PreserveIds.IsFilled(s.Id) ? s.Extra : Seen(s);

    /// <summary>Die Farbe von Ton und Leinenkleidern steht in den obersten acht Bits.</summary>
    private const int HueShift = 24;

    private static int Seen(ItemStack s) => Meshing.HiveLooks.Has(s.Id) ? Meshing.HiveLooks.Seen(s) : Heat.CarriesHeat(s.Id) ? Hardening.Look(s)
        : s.Extra == 0 ? 0 : GunState.Has(s.Id) ? GunState.Look(s) : GunWood.Carries(s.Id) ? s.Extra & GunWood.Bits : 0;

    /// <summary>Aus Kennung und Zahl (<see cref="Extra"/>) wieder ein Gegenstand, der so aussieht.</summary>
    public static ItemStack Stack(ushort id, int look) => id == 0 ? ItemStack.Empty : (Clays.Carries(id) || Content.Wardrobe.Carries(id) || Content.Herdbook.BreedMarks.Carries(id) || look == Content.TinCups.Mark << HueShift && Content.TinCups.IsFull(new ItemStack(id, 1) { Hue = Content.TinCups.Mark }) || Content.KilnIds.IsTinted(id) || Content.Bottles.IsFull(id)) && look >> HueShift is > 0 and var hue ? Stack(id, look & (1 << HueShift) - 1) with { Hue = (byte)hue } : id == Content.KilnIds.LoadedPipe ? Content.Glassworks.Looking(id, look) : Heat.CarriesHeat(id) ? Hardening.Looking(id, (byte)look) : new ItemStack(id, 1, 0, look);

    /// <summary>Derselbe Gegenstand, nur mit dem, was man sieht: gleich Aussehendes ist damit gleich.</summary>
    public static ItemStack Of(ItemStack s) => s.IsEmpty ? ItemStack.Empty : Stack(s.Id, Extra(s));
}

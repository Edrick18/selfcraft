namespace Selfcraft.Core.Items;

/// <summary>
/// Was man einem Gegenstand von außen ansieht, obwohl es nicht in seiner Kennung steht: die Bauart einer Schusswaffe samt brennender Lampe, die Holzart eines Schafts oder Bogens,
/// ob Metall glüht oder gehärtet ist (<see cref="Hardening.Look"/>), wie voll ein Rähmchen ist, die Honigsorte, was im Wachstuch steckt
/// (<see cref="Meshing.HiveLooks"/>). Nur das melden wir den Mitspielern, nicht Ladung, Abnutzung oder genaue Temperatur.
/// </summary>
public static class HeldLook
{
    /// <summary>Das Sichtbare als Zahl: bei Waffen und Holz der Teil von <see cref="ItemStack.Extra"/>, bei Metall Glut und Zustand, bei der Imkerei der Zustand. 0: wie aus dem Katalog.</summary>
    public static int Extra(ItemStack s) => s.IsEmpty ? 0 : Meshing.HiveLooks.Has(s.Id) ? Meshing.HiveLooks.Seen(s) : Heat.CarriesHeat(s.Id) ? Hardening.Look(s)
        : s.Extra == 0 ? 0 : GunState.Has(s.Id) ? GunState.Look(s) : GunWood.Carries(s.Id) ? s.Extra & GunWood.Bits : 0;

    /// <summary>Aus Kennung und Zahl (<see cref="Extra"/>) wieder ein Gegenstand, der so aussieht.</summary>
    public static ItemStack Stack(ushort id, int look) => id == 0 ? ItemStack.Empty : Heat.CarriesHeat(id) ? Hardening.Looking(id, (byte)look) : new ItemStack(id, 1, 0, look);

    /// <summary>Derselbe Gegenstand, nur mit dem, was man sieht: gleich Aussehendes ist damit gleich.</summary>
    public static ItemStack Of(ItemStack s) => s.IsEmpty ? ItemStack.Empty : Stack(s.Id, Extra(s));
}

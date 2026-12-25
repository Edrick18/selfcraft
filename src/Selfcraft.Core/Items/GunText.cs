using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>Namen und Hovertexte zu Schusswaffen, ohne Oberfläche, damit sie sich prüfen lassen: Eine Waffe zählt ihre Teile auf.</summary>
public static class GunText
{
    /// <summary>Ein Teil mit seiner Holzart, etwa „Gewehrschaft aus Birke“.</summary>
    public static string PartName(FittedPart part) => GunParts.Of(part.Item) is not { } p ? ""
        : p.Wooden && GunWood.Kind(GunWood.Of(part.Stack)) is { } tree ? $"{p.Name} ({Trees.Name(tree)})" : p.Name;

    /// <summary>Alle Teile in einer Zeile.</summary>
    public static string Parts(GunBuild build) => string.Join(", ", build.Parts.Select(PartName));

    /// <summary>Was unter der Beschreibung steht: die Teile der Waffe und ihr Kaliber; leer für alles andere.</summary>
    public static string Below(ItemStack s, GunBook? book)
    {
        if (GunBook.BuildOf(s, book) is not { } build) return "";
        var gun = GunItems.Of(s.Id)!;
        string mode = gun.Automatic ? GunState.Auto(s) ? " · Dauerfeuer" : " · Einzelschuss" : "";
        string empty = gun.Load == LoadKind.Magazine && build[PartSlot.Magazine].IsEmpty ? " · ohne Magazin" : "";
        return $"\n{Parts(build)}\nLädt {Calibers.Names(gun.Calibers)}{mode}{empty}";
    }
}

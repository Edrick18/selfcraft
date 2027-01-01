using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Ui;

/// <summary>Rüstungs-Baukasten: Name, Bild und Beschreibung der einzelnen Teile und der zusammengebauten Stücke.</summary>
public static class ArmorUi
{
    /// <summary>Woraus die Schusswaffen dieser Welt bestehen (setzt <see cref="GameSession"/>): Danach richten sich ihr Bild und ihr Hovertext.</summary>
    public static GunBook? Guns { get; set; }

    /// <summary>Titel und Verfasser der beschriebenen Stücke (Paket Writing, setzt <see cref="GameSession"/>).</summary>
    public static IReadOnlyDictionary<int, Selfcraft.Core.Content.BookHead>? Books { get; set; }

    /// <summary>Titel, Verfasser und Tag der Bilder (Paket Writing, setzt <see cref="GameSession"/>).</summary>
    public static IReadOnlyDictionary<int, Selfcraft.Core.Content.PictureHead>? Pictures { get; set; }

    /// <summary>Kurzer Name, etwa „Körperrüstung (Eisen)“ (die Rechnung steht in <see cref="ArmorText.Name"/>).</summary>
    public static string Name(ItemStack s, ArmorBook book, double? nowMinutes = null) => Selfcraft.Core.Content.WritingNames.Name(s, Books, Pictures) ?? ArmorText.Name(s, book, nowMinutes);

    /// <summary>Das wichtigste Teil eines Stücks: außen im Hauptmaterial an der größten Stelle, oder null.</summary>
    private static ArmorPartInfo? Main(IReadOnlyList<ItemStack> parts) => ArmorText.MainPart(parts);

    /// <summary>Text unter der Maus: Teile und Stücke mit Schutz je Schadensart (<see cref="ArmorText.Tooltip"/>), alles andere wie <see cref="ItemRegistry.Describe"/>.</summary>
    public static string Tooltip(ItemStack s, ArmorBook book, double? nowMinutes = null) =>
        Selfcraft.Core.Content.WritingNames.Tooltip(s, Books, Pictures) ?? ArmorText.Tooltip(s, book, nowMinutes) + GunText.Below(s, Guns);

    /// <summary>
    /// Wessen Bild der Gegenstand zeigt: ein zusammengebautes Stück das seines wichtigsten äußeren Teils (im Hauptmaterial, an der
    /// größten Stelle), Rähmchen und Beuten das ihres Zustands, alles andere sein eigenes.
    /// </summary>
    public static ushort IconId(ItemStack s, ArmorBook? book)
    {
        if (!ArmorParts.IsAssembled(s.Id) || book?.Get(s.Extra) is not { } parts) return Selfcraft.Core.Meshing.HiveLooks.IdOf(s);
        return Main(parts) is { } main ? ArmorParts.Id(main.Spot, main.Form, main.Stuff) : s.Id;
    }

    public static Texture2D? Icon(ItemStack s, ArmorBook? book) => s.IsEmpty ? null
        : HeldLook.Extra(s) != 0 ? BlockMaterials.Icon(s, Guns) : BlockMaterials.Icon(IconId(s, book));

    /// <summary>Womit das Bild überzogen wird: Heißes, das noch nicht glüht oder kein glühendes Bild hat (der volle Tiegel), wird rötlich.</summary>
    public static Color Tint(ItemStack s)
    {
        if (s.IsEmpty || Hardening.SplitLook(Hardening.Look(s)).Glow > 0 && BlockMaterials.HasLookIcon(s.Id, Hardening.Look(s))) return Colors.White;
        var (r, g, b) = Heat.Tint(Heat.Of(s));
        return new Color(r, g, b);
    }

    /// <summary>Wie viel von der Haltbarkeit dieses Stücks übrig ist (0..1); null, wenn es neu ist oder sich nicht abnutzt.</summary>
    public static float? Left(ItemStack s) => s.Data > 0 && ItemRegistry.Durability(s) is > 0 and var lasts ? 1 - s.Data / (float)lasts : null;
}

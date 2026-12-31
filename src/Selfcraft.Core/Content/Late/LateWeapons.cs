using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Vier Nahkampfwaffen für Strom und Moderne. Keine schlägt einfach härter als ein Stahlschwert; jede kann etwas, das es sonst nicht gibt: betäuben,
/// Gestrüpp räumen, graben, ohne Mühe durch Panzer gehen. Werte vorläufig (Entwurf von Claude), abgeglichen in <c>LateWeaponTests</c>.
/// </summary>
public static class LateWeapons
{
    /// <summary>So oft trifft der Schlagstock mit einer Ladung (der letzte Punkt bleibt, wie bei allen Akkugeräten).</summary>
    public const int BatonCharge = 120;

    /// <summary>So lange steht ein kleines Tier nach einem Treffer still, und so lange danach wirkt der nächste Schlag nicht mehr betäubend.</summary>
    public const double StunSeconds = 2.4, StunPause = 5;

    /// <summary>Mehr Leben als das: Das Tier ist so schwer, dass der Schlag entsprechend kürzer wirkt.</summary>
    public const float StunHealth = 15;

    /// <summary>Weniger als das ist kein Stillstand mehr; große Gegner zucken nur.</summary>
    public const double ShortestStun = 0.8;

    /// <summary>Das Titanbeil ist so leicht: Ein Hieb kostet nur so viel vom üblichen Hunger.</summary>
    public const double TitanEffort = 0.4;

    /// <summary>So viele Pflanzen und Laubblöcke räumt ein Hieb der Machete über den ersten hinaus.</summary>
    public const int MacheteSweep = 6;

    private static readonly (string Key, string Name, ToolInfo Tool)[] Kinds =
    [
        ("stun_baton", "Elektroschlagstock", new(ToolKind.Sword, 1, BatonCharge, 2.4f, Tier: 5, Form: ToolForm.StunBaton) { Blow = new(3, 2.4, 0.8, 0.3) }),
        ("folding_spade", "Klappspaten", new(ToolKind.Shovel, 7.5f, 1800, 4.4f, Tier: 5, Form: ToolForm.FoldingSpade) { Blow = new(5, 2.4, 0.85, 0.36) }),
        ("machete", "Machete", new(ToolKind.Sword, 1, 1900, 4.1f, Tier: 5, Form: ToolForm.Machete) { Blow = new(5, 2.4, 0.62, 0.22), LeafSpeed = 14 }),
        ("titanium_axe", "Titanbeil", new(ToolKind.Axe, 7.5f, 2400, 4.4f, Tier: 5, Form: ToolForm.TitanAxe) { Blow = new(8, 2.4, 0.74, 0.3), LeafSpeed = 4 }),
    ];

    public static IEnumerable<ItemDef> Defs() =>
        Kinds.Select((k, i) => new ItemDef((ushort)(LateIds.StunBaton + i), k.Key, k.Name, LateTiles.Icon((ushort)(LateIds.StunBaton + i)), Tool: k.Tool));

    /// <summary>
    /// So lange steht dieses Tier nach einem Treffer mit dem geladenen Schlagstock still: kleine die volle Zeit, große im Verhältnis zu ihrem Leben kürzer,
    /// ganz große gar nicht (0).
    /// </summary>
    public static double StunOf(float maxHealth)
    {
        double s = StunSeconds * System.Math.Min(1, StunHealth / System.Math.Max(1, maxHealth));
        return s < ShortestStun ? 0 : s;
    }

    /// <summary>Was die Machete im Vorbeigehen mitnimmt: Laub, Lianen und Gestrüpp, keine Feldfrüchte.</summary>
    public static bool Clears(ushort id) => Trees.IsLeaves(id) || id == BlockIds.Vine || FloraIds.IsWildVine(id) || Farming.CropOf(id) is null && EpochTools.Mows(id);

    /// <summary>Was die Waffe anders macht, ein Satz für das Nachschlagewerk.</summary>
    public static string Note(ushort id) => id switch
    {
        LateIds.StunBaton => $"Elektroschlagstock: Ein Treffer lähmt kleine Gegner {StunSeconds:0.#} Sekunden, große kürzer; danach hilft der Strom {StunPause:0} Sekunden lang nicht noch einmal. "
                             + $"Schlägt schwach zu. Eine Ladung reicht für {BatonCharge - 1} Treffer",
        LateIds.Machete => $"Machete: der schnellste Hieb. Räumt Laub, Büsche und Gras, bis zu {MacheteSweep} Stück um den Treffer mit; mit Schleichen nur, worauf du zielst",
        LateIds.FoldingSpade => "Klappspaten: gräbt schneller als eine Schaufel aus Stahl und schlägt mit der geschärften Kante zu, auch durch Leder und Kette",
        LateIds.TitanAxe => $"Titanbeil: fällt Bäume und geht mit dem Dorn im Nacken durch Panzer. So leicht, dass ein Hieb {(1 - TitanEffort) * 100:0} % weniger hungrig macht",
        _ => "",
    };
}

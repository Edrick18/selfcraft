using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Verbände, Salben und der Verbandskasten (Kupferzeit bis Industrie): Gegenstände dieses Teils. Jede Zeit bringt etwas Besseres, das mehr
/// kostet: Leinenverband (Kupfer), Wundsalbe und Honigverband (Bronze), Gewachster Verband (Eisen), Verbandskasten (Mechanik), Steriler
/// Verband (Industrie). Alle Zahlen sind vorläufig, von Claude gesetzt.
/// </summary>
public static class HealingBandages
{
    /// <summary>Die Kachel des Symbols Nummer <paramref name="k"/> (0 bis 14) dieses Teils; gemalt in <c>TextureAtlas.HealingBandages.cs</c>.</summary>
    public static int Tile(int k) => BlockRegistry.TileHeal0 + BlockRegistry.HealHerbTiles + k;

    // Nummern der Symbole (Kachel k, siehe Tile)
    public const int TileLinenBandage = 0, TileWoundSalve = 1, TileHoneyBandage = 2, TileWaxedBandage = 3, TileFirstAidKit = 4, TileSterileBandage = 5;

    /// <summary>Wie oft sich ein Verbandskasten anwenden lässt (acht Verbände stecken darin).</summary>
    public const int KitUses = 8;

    /// <summary>Wo man die Dinge dieses Teils findet, falls nicht (nur) hergestellt; null, wenn es nicht diesen Teil betrifft. Alles hier stellt man her.</summary>
    public static string? Source(ushort id) => null;

    public static IEnumerable<ItemDef> Defs() =>
    [
        // Vorläufig, von Claude gesetzt. Je Zeit besser und teurer; die Anwendung wird mit der Zeit kürzer.
        // Abgeglichen (docs/Heilmittel-Zahlen.md): Gesamtheilung der Reihe Umschlag 5, Leinen 6,5, Honig 7,5, Gewachster 9,5, Kasten 11, Steril 12,5 (je Zeit
        // gut 1,5 mehr), davon höchstens die Hälfte sofort (die Wirkzeit gibt dem Gegner Raum); der Sofortteil wächst um 0,5, die Anwendung wird kürzer,
        // aber nie so, dass einer in Dauerfolge schneller heilt als der Bär ohne Rüstung zuschlägt (4,2 Leben/s). Nichts heilt das Grundleben (15) voll.
        // Kupferzeit: ein Leinenstreifen, gewickelt: 3 gleich, 3,5 über 16 Sekunden (vorher 3 + 2 in 10 s, nicht besser als der Umschlag)
        new(ItemIds.LinenBandage, "linen_bandage", "Leinenverband", Tile(TileLinenBandage), Stack: 16,
            Heal: new HealInfo(Instant: 3, Over: 3.5f, Seconds: 16, UseSeconds: 2.3f, Epoch: Epoch.Copper)),
        // Bronzezeit: die Salbe wirkt langsam, aber lange; die Schüssel bleibt. Vorher 2 + 8 in 30 s (10 gesamt, so viel wie der Gewachste der Eisenzeit);
        // jetzt 2 + 6: am meisten der Zeit, dafür am wenigsten sofort und am längsten anzulegen. Billig (kein Leinen), also gut zum Ausruhen
        new(ItemIds.WoundSalve, "wound_salve", "Wundsalbe", Tile(TileWoundSalve), Stack: 8,
            Heal: new HealInfo(Instant: 2, Over: 6, Seconds: 30, UseSeconds: 3, Leftover: ItemIds.Bowl, Epoch: Epoch.Bronze)),
        // Bronzezeit: Honig hält die Wunde rein und wirkt gleich: 3,5 + 4 in 15 s (vorher 4 + 4 in 20 s)
        new(ItemIds.HoneyBandage, "honey_bandage", "Honigverband", Tile(TileHoneyBandage), Stack: 16,
            Heal: new HealInfo(Instant: 3.5f, Over: 4, Seconds: 15, UseSeconds: 2.1f, Epoch: Epoch.Bronze)),
        // Eisenzeit: in Wachs getränkt und vernäht, hält fest und sitzt schnell: 4 + 5,5 in 14 s (vorher 5 + 5 in 20 s)
        new(ItemIds.WaxedBandage, "waxed_bandage", "Gewachster Verband", Tile(TileWaxedBandage), Stack: 16,
            Heal: new HealInfo(Instant: 4, Over: 5.5f, Seconds: 14, UseSeconds: 1.9f, Epoch: Epoch.Iron)),
        // Mechanik: ein Blechkasten mit acht Verbänden; nutzt sich ab (die Leiste zeigt den Rest) und ist nach der achten Anwendung leer.
        // 4,5 + 6,5 in 14 s je Anwendung (vorher 6 + 6 in 20 s, weniger als der Heiltrank der Eisenzeit)
        new(ItemIds.FirstAidKit, "first_aid_kit", "Verbandskasten", Tile(TileFirstAidKit),
            Heal: new HealInfo(Instant: 4.5f, Over: 6.5f, Seconds: 14, UseSeconds: 1.8f, Uses: KitUses, Epoch: Epoch.Mechanics)),
        // Industrie: keimfrei verpackt, mit Branntwein ausgewaschen: 5 + 7,5 in 14 s (vorher 8 + 8 in 20 s, mit 16 mehr als das Grundleben und
        // 5,3 Leben/s in Dauerfolge, mehr als der Bär austeilt)
        new(ItemIds.SterileBandage, "sterile_bandage", "Steriler Verband", Tile(TileSterileBandage), Stack: 8,
            Heal: new HealInfo(Instant: 5, Over: 7.5f, Seconds: 14, UseSeconds: 1.7f, Epoch: Epoch.Industry)),
    ];

    /// <summary>
    /// Rezeptnummern 1120–1149. Jedes Rezept braucht die Dinge seiner Zeit, das bessere Stück kostet mehr:
    /// 1120 Leinenverband (ein Leinen, mit dem Messer in vier Binden geschnitten), 1121 Wundsalbe (Schüssel, Fett, Schafgarbe, Bienenwachs), 1122 Honigverband (Leinenverband und Honigwabe),
    /// 1123 Gewachster Verband (2 Leinen und Bienenwachs, das Nähzeug bleibt und nutzt sich ab), 1124 Verbandskasten (Eisenblech und acht
    /// Gewachste Verbände: so viele Anwendungen hat er), 1125 Steriler Verband (zwei Gewachste Verbände und ein Becher Wodka geben zwei; der Becher geht verloren).
    /// Der Preis eines Stücks (in Leinen, Wachs und so weiter) wächst von Zeit zu Zeit: Leinenverband ¼, Honigverband 1¼, Gewachster Verband 3,
    /// Verbandskasten gut 3 je Anwendung, Steriler Verband 3,5 (ein Becher Wodka wäscht zwei Verbände aus, siehe 1125).
    /// </summary>
    public static IEnumerable<Recipe> Recipes() =>
    [
        // wie in Vintage Story: vier aus einem Leinen, das Messer liegt darüber
        new(1120, new ItemStack(ItemIds.LinenBandage, 4), [ItemIds.Linen], ToolKind.Knife) { Shape = "T/#" },
        new(1121, new ItemStack(ItemIds.WoundSalve, 1), [ItemIds.Bowl, ItemIds.Tallow, ItemIds.HerbYarrow, ItemIds.Beeswax]),
        new(1122, new ItemStack(ItemIds.HoneyBandage, 1), [ItemIds.LinenBandage, ItemIds.Honeycomb]),
        // Leinen links, Nähzeug in der Mitte, Wachs rechts
        new(1123, new ItemStack(ItemIds.WaxedBandage, 1), [ItemIds.Linen, ItemIds.Beeswax], ToolKind.Needle) { Shape = "#T#", Amounts = [2, 1] },
        // das Blech oben als Kasten, darunter acht Verbände in einem Feld (für acht Anwendungen)
        new(1124, new ItemStack(ItemIds.FirstAidKit, 1), [ItemIds.IronPlate, ItemIds.WaxedBandage]) { Shape = "#/#", Amounts = [1, KitUses] },
        // Abgeglichen: ein Liter Wodka kostet 50 Malz und 200 s an der Destille, etwa so viel wie zwei Leinen; wäre er für einen einzigen Verband,
        // läge der Preis mit gut 20 Aufwandspunkten doppelt so hoch wie der des Kastens je Anwendung (11). Jetzt: zwei Gewachste Verbände und ein Becher
        // Wodka geben zwei Sterile Verbände (der Becher geht verloren), gut 16 je Stück
        new(1125, new ItemStack(ItemIds.SterileBandage, 2), [ItemIds.WaxedBandage, ItemIds.CupVodka]) { Shape = "#/#", Amounts = [2, 1] },
    ];
}

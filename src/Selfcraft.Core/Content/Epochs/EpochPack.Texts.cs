using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Paket Epochs: Kurztexte für den Katalog und die Seiten im Lexikon.</summary>
public sealed partial class EpochPack
{
    public override string? Source(ushort id) => LateItems.Source(id) ?? VariantItems.Source(id) ?? id switch
    {
        EpochIds.RawRubber => $"Milchsaft aus Lianen: je {VinesPerRubber} Lianenstränge und 1 l Wasser im Fass, nach einem Tag geronnen. In der Moderne auch aus Anthrazit und Kalk im Elektroofen",
        EpochIds.RubberMix => "Rohkautschuk mit Schwefelpulver und Holzkohle verknetet. Erst die Hitze macht Gummi daraus",
        EpochIds.Rubber => "Kautschukmischung über der Feuerstelle oder im Elektroofen erhitzen",
        EpochIds.Grit => "Korund im Pochwerk zerstoßen",
        EpochIds.DiamondDust => "Diamanten im Pochwerk zerstoßen, je Stein vier",
        EpochIds.Flux => "Flussspat in der Mühle oder im Pochwerk mahlen",
        EpochIds.Crucible => "Ungebrannten Graphittiegel in der Brenngrube brennen",
        EpochIds.CastCrucible => "Beschickten Graphittiegel über Holzkohle, Koks oder Anthrazit bei 1300 °C ausschmelzen, später im Elektroofen",
        EpochIds.ManganesePlate => "Den Graphittiegel mit dem Hammer zerschlagen und den Block zu Blech schlagen. Manganstahl wird unter jedem Schlag härter",
        EpochIds.Ceramic => "Rohe Keramikplatte im Elektroofen brennen",
        EpochIds.WelderGlass => "Glasscheibe mit einem Peridot im Elektroofen. Das grüne Glas hält das grelle Licht des Lichtbogens ab",
        _ => null,
    };

    public override string? Uses(ushort id) => LateItems.Uses(id) ?? VariantItems.Uses(id) ?? id switch
    {
        ItemIds.VineStrand => $"Im Wasserfass gibt der Milchsaft von je {VinesPerRubber} Strängen einen Rohkautschuk",
        OreIds.Rhodochrosite => "Gibt im Graphittiegel dem Stahl das Mangan: Manganstahl",
        OreIds.Graphite => "Mit Feuerton zu einem Graphittiegel, der die Hitze von flüssigem Stahl aushält",
        OreIds.Corundum => "Im Pochwerk zu Schleifkorn, für Schleifscheiben und Keramikplatten",
        OreIds.Fluorite => "Gemahlen ist er Flussmittel für Tiegelstahl und zum Hartlöten",
        OreIds.Diamond => "Härter ist nichts: für Bohrkronen und, zerstoßen, für Trennscheiben",
        OreIds.Peridot => "Färbt Glas im Elektroofen zu Schweißglas",
        OreIds.SilverSolder => "Hartlot: hält Diamanten an Bohrkrone und Trennscheibe",
        OreIds.LeadSolder => $"Am Lötplatz und im Lötautomaten statt Zinn: Ein Barren reicht für {Soldering.PointsOf(OreIds.LeadSolder) / Soldering.PointsPerBoard} Platinen",
        OreIds.NickelIngot => "Für Akkublöcke",
        EpochIds.GrindingDisc => $"Der Winkelschleifer braucht sie auf, eine reicht für {CutsPerDisc} Schnitte",
        EpochIds.DiamondDisc => $"Der Winkelschleifer braucht sie auf, eine reicht für {CutsPerDiamondDisc} Schnitte",
        EpochIds.DiamondCrown => $"Der Akku-Kernbohrer braucht sie auf, eine reicht für {HolesPerCrown} Blöcke",
        EpochIds.Aramid => "Reißfest: für Schutzwesten und ihre Polster",
        EpochIds.Membrane => "Hält Regen ab und lässt Dampf hinaus: für Regenjacke und Steppjacke",
        EpochIds.BatteryPack => "Der Akku in jedem Akkugerät",
        _ => EpochClothes.Info(id) is null ? null : Wardrobe.Uses(id),
    };

    /// <summary>So viele Blöcke halten Scheiben und Krone im Mittel.</summary>
    public const int CutsPerDisc = 40, CutsPerDiamondDisc = 320, HolesPerCrown = 400;

    /// <summary>So oft steckt im alten Metall neben Schrott ein brauchbares Teil.</summary>
    public const double PartChance = 0.35;
}

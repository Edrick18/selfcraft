using Selfcraft.Core.Content;
using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

/// <summary>
/// Die späteren Fischarten (Punkt 17): Süßwasser, Meer und Riff. Arten und Temperaturgrenzen nach den Fischen in Vintage Story, Längen, Tempo,
/// Filets und Häufigkeit im Maß der ersten Arten; alle Zahlen vorläufig (Claude). Ihre Gegenstände liegen im Paket Water.
/// </summary>
public static partial class Fishes
{
    /// <summary>Ab dieser Art stehen die Zeilen hier, und so viele sind es.</summary>
    public const int LateFrom = 19, LateCount = 47;

    /// <summary>Die Gegenstände der späteren Arten liegen im Paket Water (docs/BEREICHE.md), ab seiner elften Kennung.</summary>
    public const ushort LateItems = (ushort)(ItemIds.SecondRowFrom + (int)ContentId.Water * ContentPacks.ItemsPerPack + 10);

    private static FightStyle Fight(double burst0, double burst1, double rest0, double rest1, double endurance, double dart) =>
        new((burst0, burst1), (rest0, rest1), endurance, dart);

    /// <summary>Die Zeilen von <see cref="LateFrom"/> an, in der Reihenfolge von <see cref="FishKind"/>. Als Methode, weil <see cref="All"/> in der anderen Datei steht.</summary>
    private static FishDef[] Later()
    {
        const FishWater Fresh = FishWater.Lake | FishWater.River, Sea = FishWater.Sea;
        BaitKind[] worm = [BaitKind.Worm], dough = [BaitKind.Dough], meat = [BaitKind.Meat], small = [BaitKind.SmallFish];
        BaitKind[] doughWorm = [BaitKind.Dough, BaitKind.Worm], wormSmall = [BaitKind.Worm, BaitKind.SmallFish], smallWorm = [BaitKind.SmallFish, BaitKind.Worm];
        BaitKind[] meatSmall = [BaitKind.Meat, BaitKind.SmallFish], smallMeat = [BaitKind.SmallFish, BaitKind.Meat], meatWorm = [BaitKind.Meat, BaitKind.Worm];
        BaitKind[] wormMeat = [BaitKind.Worm, BaitKind.Meat];
        var (night, reef, pack) = ((0.3, 1.2, 1.8), (1.0, 0.8, 0.2), (1.2, 1.2, 0.4));
        const FishTrait Hunts = FishTrait.Hunts, Grazes = FishTrait.Grazes, Home = FishTrait.KeepsHome, Ranger = FishTrait.Hunts | FishTrait.Roves;

        return
        [
            // ---------------- Süßwasser ----------------
            new(FishKind.Alewife, "Alse", Fresh, -25, 40, 0.35, 1.1, 3.6, 0.8f, 1, 8, 0.5)
                { Likes = worm, Thick = 0.17, Ending = "", Level = 0.3, Fight = Fight(0.3, 0.7, 0.6, 1.2, 3, 0.8),
                  Way = "Silbrige Scharen ziehen dicht unter der Fläche, auch durch kalte Flüsse." },
            new(FishKind.Chub, "Döbel", Fresh, -25, 40, 0.5, 0.9, 3.4, 1.3f, 1, 3, 0.6)
                { Likes = doughWorm, Thick = 0.17, Level = 0.4, Fight = Fight(0.6, 1.4, 1.0, 2.0, 7, 0.5),
                  Way = "Ein kräftiger Fisch mit breitem Kopf, der fast alles frisst." },
            new(FishKind.BlackCrappie, "Schwarzcrappie", Fresh, -10, 20, 0.3, 0.7, 3.0, 0.8f, 1, 5, 0.35)
                { Likes = smallWorm, Thick = 0.27, Level = 0.5, Chase = (0.6, 0.5), Fight = Fight(0.4, 0.9, 0.8, 1.5, 3.5, 0.5),
                  Way = "Hochrückig und schwarz gesprenkelt steht er in kleinen Trupps." },
            new(FishKind.WhiteCrappie, "Weißcrappie", Fresh, -10, 20, 0.3, 0.7, 3.0, 0.8f, 1, 5, 0.35)
                { Likes = wormSmall, Thick = 0.24, Level = 0.5, Fight = Fight(0.4, 0.9, 0.8, 1.5, 3.5, 0.55),
                  Way = "Silbern mit dunklen Querbändern, heller und schlanker als der Schwarzcrappie." },
            new(FishKind.YellowPerch, "Gelbbarsch", Fresh, -13, 17, 0.3, 0.9, 3.2, 0.9f, 1, 5, 0.4)
                { Likes = worm, Thick = 0.2, Level = 0.55, Chase = (0.8, 0.7), Fight = Fight(0.5, 1.1, 0.9, 1.7, 4, 0.5),
                  Way = "Goldgelb mit dunklen Streifen und orangen Flossen." },
            new(FishKind.BlackPiranha, "Schwarzpiranha", Fresh, 28, 40, 0.35, 1.1, 3.8, 1.2f, 1, 6, 0.6)
                { Likes = meat, Thick = 0.28, Level = 0.5, Bites = pack, Traits = Hunts, Chase = (0.4, 0.4), Fight = Fight(0.3, 0.8, 0.3, 0.7, 7, 0.9),
                  Way = "Dunkel und hochrückig mit kräftigem Unterkiefer; in Rudeln jagt er durch heiße Gewässer." },
            new(FishKind.RedPiranha, "Rotbauchpiranha", Fresh, 28, 40, 0.3, 1.1, 3.8, 1.2f, 1, 6, 0.6)
                { Likes = meat, Thick = 0.3, Level = 0.5, Bites = pack, Traits = Hunts, Chase = (0.4, 0.4), Fight = Fight(0.3, 0.7, 0.3, 0.7, 6, 0.9),
                  Way = "Grau glitzernd mit rotem Bauch zieht er in Trupps durch heiße Gewässer." },
            new(FishKind.RainbowTrout, "Regenbogenforelle", Fresh, -20, 3, 0.5, 1.3, 4.2, 1.5f, 2, 2, 0.6)
                { Likes = worm, Thick = 0.16, Ending = "", Level = 0.3, Chase = (1, 0.6), Fight = Fight(0.5, 1.2, 0.5, 1.1, 9, 0.95),
                  Way = "An den Flanken trägt sie ein rosa Band und überall dunkle Tupfen." },
            new(FishKind.LargemouthBass, "Forellenbarsch", Fresh, -1, 21, 0.55, 0.8, 4.0, 2.0f, 3, 1, 0.35)
                { Likes = smallWorm, Thick = 0.2, Level = 0.5, Traits = Hunts, Chase = (1, 0.9), Fight = Fight(0.9, 1.8, 1.0, 2.0, 12, 0.6),
                  Way = "Mit großem Maul lauert er zwischen Pflanzen auf kleine Fische." },
            new(FishKind.SmallmouthBass, "Schwarzbarsch", Fresh, -1, 21, 0.45, 0.9, 4.0, 1.7f, 2, 1, 0.35)
                { Likes = wormSmall, Thick = 0.2, Level = 0.6, Chase = (1, 0.8), Fight = Fight(0.8, 1.6, 0.8, 1.5, 11, 0.7),
                  Way = "Bronzefarben mit dunklen Bändern kämpft er zäh." },
            new(FishKind.GrassCarp, "Graskarpfen", Fresh, -2, 16, 0.75, 0.7, 2.6, 2.4f, 4, 2, 0.35)
                { Likes = dough, Thick = 0.16, Level = 0.75, Fight = Fight(2.0, 4.0, 1.2, 2.4, 18, 0.25),
                  Way = "Lang und groß weidet er nahe am Grund Wasserpflanzen ab." },
            new(FishKind.BlueCatfish, "Blauwels", Fresh, -3, 24, 1.0, 0.5, 2.8, 2.9f, 5, 1, 0.2)
                { Likes = meatSmall, Thick = 0.16, Level = 0.95, Bites = night, Fight = Fight(2.2, 4.4, 1.2, 2.4, 24, 0.2),
                  Way = "Der blaugraue Wels bleibt am Grund und beißt vor allem nachts." },
            new(FishKind.ChannelCatfish, "Gabelwels", Fresh, -16, 19, 0.7, 0.5, 2.8, 2.2f, 4, 2, 0.25)
                { Likes = meat, Thick = 0.13, Level = 0.95, Bites = night, Chase = (0.05, 0.1), Fight = Fight(1.6, 3.2, 1.2, 2.4, 15, 0.3),
                  Way = "Mit gegabelter Schwanzflosse und langen Barteln sucht er nachts den Grund ab." },
            new(FishKind.ChainPickerel, "Kettenhecht", Fresh, 0, 23, 0.55, 0.6, 4.4, 1.6f, 3, 1, 0.3)
                { Likes = small, Thick = 0.11, Level = 0.5, Traits = Hunts, Chase = (1, 0.8), Fight = Fight(0.9, 1.8, 1.4, 2.8, 10, 0.7),
                  Way = "Schlank wie ein Pfeil, mit dunklen Ketten auf den Flanken, lauert er auf kleine Fische." },
            new(FishKind.CohoSalmon, "Silberlachs", Fresh, -25, 0, 0.7, 1.4, 4.4, 2.1f, 4, 3, 0.4)
                { Likes = smallWorm, Thick = 0.14, Level = 0.4, Chase = (0.9, 0.8), Fight = Fight(1.2, 2.4, 0.8, 1.8, 18, 0.7),
                  Way = "Silbern mit dunklem Rücken zieht er in Gruppen durch eisige Flüsse." },
            new(FishKind.NileTilapia, "Niltilapia", Fresh, 26, 40, 0.4, 0.8, 3.0, 1.1f, 2, 6, 0.7)
                { Likes = dough, Thick = 0.24, Ending = "", Level = 0.6, Fight = Fight(0.6, 1.2, 0.8, 1.6, 6, 0.4),
                  Way = "Graugrün mit dunklen Bändern schwimmt sie in großen Trupps durch warme Gewässer." },
            new(FishKind.RedTilapia, "Rottilapia", Fresh, 26, 40, 0.35, 0.8, 3.0, 1.0f, 2, 6, 0.4)
                { Likes = dough, Thick = 0.24, Ending = "", Level = 0.6, Fight = Fight(0.6, 1.2, 0.8, 1.6, 5.5, 0.45),
                  Way = "Die rosarote Verwandte der Niltilapia, ebenfalls in warmen Gewässern." },
            new(FishKind.Walleye, "Glasaugenbarsch", Fresh, -17, 15, 0.6, 0.8, 3.6, 1.8f, 3, 2, 0.35)
                { Likes = smallWorm, Thick = 0.14, Level = 0.9, Bites = (0.6, 1.5, 1.4), Traits = Hunts, Chase = (0.6, 0.9), Fight = Fight(1.0, 2.0, 1.2, 2.4, 11, 0.4),
                  Way = "Mit großen, milchig glänzenden Augen jagt er in der Dämmerung nahe am Grund." },
            new(FishKind.Arapaima, "Arapaima", Fresh, 30, 40, 1.25, 0.8, 3.8, 3.6f, 10, 1, 0.25)
                { Likes = smallMeat, Thick = 0.12, Level = 0.35, Life = 24, Traits = Hunts, Chase = (0.4, 0.4), Fight = Fight(2.0, 4.0, 1.0, 2.0, 30, 0.5),
                  Way = "Ein riesiger Raubfisch der heißesten Gewässer, hinten rot gesäumt." },
            new(FishKind.GiantArapaima, "Riesenarapaima", Fresh, 30, 40, 1.38, 0.8, 3.8, 4.5f, 14, 1, 0.1)
                { Likes = smallMeat, Thick = 0.12, Level = 0.35, Life = 24, Traits = Hunts, Chase = (0.4, 0.4), Fight = Fight(2.4, 4.8, 1.0, 2.0, 36, 0.45),
                  Way = "Noch größer als der Arapaima und selten; eine schwache Schnur hält ihn nicht." },
            new(FishKind.WhiteSheatfish, "Weißwels", Fresh, -5, 20, 1.2, 0.5, 2.8, 3.2f, 6, 1, 0.08)
                { Likes = meatSmall, Thick = 0.1, Level = 0.95, Bites = night, Life = 12, Traits = Hunts, Chase = (0.08, 0.15), Fight = Fight(2.4, 4.8, 1.2, 2.6, 26, 0.2),
                  Way = "Blass und riesig liegt er am Grund tiefer Gewässer." },

            // ---------------- Meer ----------------
            new(FishKind.Bream, "Meerbrasse", Sea, -7, 27, 0.4, 0.8, 3.2, 1.0f, 2, 5, 0.5)
                { Likes = doughWorm, Thick = 0.24, Ending = "", Level = 0.7, Fight = Fight(0.5, 1.0, 0.8, 1.6, 5, 0.45),
                  Way = "Hochrückig und silbern mit dunklem Fleck hinter dem Kopf." },
            new(FishKind.Gurnard, "Knurrhahn", Sea, 4, 24, 0.4, 0.5, 2.8, 0.9f, 2, 1, 0.3)
                { Likes = wormMeat, Thick = 0.14, Level = 1.0, Fight = Fight(0.5, 1.1, 1.2, 2.2, 4, 0.25),
                  Way = "Rötlich, mit kantigem Kopf und breiten Brustflossen, liegt er auf dem Meeresboden." },
            new(FishKind.Haddock, "Schellfisch", Sea, -18, 11, 0.55, 0.8, 3.0, 1.4f, 3, 5, 0.5)
                { Likes = wormMeat, Thick = 0.14, Level = 0.9, Fight = Fight(0.8, 1.6, 1.2, 2.4, 9, 0.25),
                  Way = "Dem Kabeljau ähnlich, mit einem dunklen Fleck über der Brustflosse." },
            new(FishKind.Hake, "Seehecht", Sea, 6, 32, 0.6, 1.1, 4.0, 1.5f, 3, 4, 0.4)
                { Likes = smallMeat, Thick = 0.11, Level = 0.7, Chase = (0.4, 0.5), Fight = Fight(1.0, 2.0, 1.0, 2.0, 12, 0.5),
                  Way = "Schlank und silbergrau mit großem Maul." },
            new(FishKind.Pollock, "Seelachs", Sea, -11, 11, 0.55, 1.1, 3.6, 1.4f, 3, 7, 0.5)
                { Likes = smallWorm, Thick = 0.13, Level = 0.5, Chase = (0.5, 0.8), Fight = Fight(0.9, 1.8, 0.8, 1.6, 11, 0.6),
                  Way = "Dunkelgrün mit heller Seitenlinie zieht er in Schwärmen." },
            new(FishKind.Redfish, "Rotbarsch", Sea, -10, 15, 0.4, 0.6, 2.8, 1.1f, 2, 4, 0.4)
                { Likes = worm, Thick = 0.22, Level = 0.8, Fight = Fight(0.6, 1.2, 1.2, 2.2, 6, 0.2),
                  Way = "Leuchtend orangerot mit großen Augen und stachliger Rückenflosse." },
            new(FishKind.Barracuda, "Barrakuda", Sea, 4, 40, 1.0, 1.2, 6.0, 2.8f, 5, 1, 0.2)
                { Likes = small, Thick = 0.09, Level = 0.35, MinWater = 4, Bites = (1.1, 1.3, 0.4), Traits = Hunts, Chase = (0.9, 0.8), Fight = Fight(0.8, 1.8, 0.6, 1.4, 20, 0.8),
                  Way = "Lang und schmal mit einem Maul voller Zähne schießt er auf Fische los." },
            new(FishKind.Grouper, "Zackenbarsch", Sea, 6, 40, 1.0, 0.5, 3.2, 3.2f, 8, 1, 0.2)
                { Likes = meatSmall, Thick = 0.19, Level = 0.85, Traits = Hunts, Chase = (0.4, 0.4), Fight = Fight(2.0, 3.6, 1.4, 2.6, 24, 0.15),
                  Way = "Massig und gefleckt lauert er nahe am Meeresgrund." },
            new(FishKind.PinkSalmon, "Buckellachs", Sea, -11, 5, 0.6, 1.3, 4.4, 1.8f, 3, 4, 0.4)
                { Likes = smallWorm, Thick = 0.18, Level = 0.35, Chase = (0.7, 0.6), Fight = Fight(1.1, 2.2, 0.8, 1.6, 13, 0.7),
                  Way = "Mit hohem Buckel hinter dem Kopf und gefleckter Schwanzflosse." },
            new(FishKind.RedSnapper, "Rotschnapper", Sea, 15, 40, 0.65, 0.9, 3.6, 2.0f, 4, 3, 0.35)
                { Likes = meatSmall, Thick = 0.2, Level = 0.8, Fight = Fight(1.2, 2.4, 1.0, 2.0, 14, 0.3),
                  Way = "Rosarot mit silbrigem Bauch hält er sich nah am Grund." },
            new(FishKind.Wolffish, "Seewolf", Sea, -20, 6, 0.85, 0.5, 3.0, 2.2f, 4, 1, 0.2)
                { Likes = meat, Thick = 0.13, Level = 1.0, MinWater = 4, Traits = Hunts, Fight = Fight(1.2, 2.4, 1.4, 2.6, 14, 0.25),
                  Way = "Grau mit dunklen Streifen und kräftigen Zähnen knackt er Muschelschalen." },
            new(FishKind.Amberjack, "Gelbschwanzmakrele", Sea, 0, 40, 1.1, 2.0, 6.0, 3.6f, 6, 3, 0.2)
                { Likes = small, Thick = 0.14, Ending = "", Level = 0.45, MinWater = 6, Traits = Ranger, Chase = (0.8, 0.9), Fight = Fight(2.0, 4.0, 0.6, 1.4, 32, 0.5),
                  Way = "Schnell, mit gelbem Längsstreifen und gelbem Schwanz zieht sie durch die tiefe See." },
            new(FishKind.MahiMahi, "Goldmakrele", Sea, 4, 40, 1.0, 2.2, 6.5, 3.4f, 8, 3, 0.2)
                { Likes = small, Thick = 0.17, Ending = "", Level = 0.2, MinWater = 6, Traits = Ranger, Chase = (1, 0.8), Fight = Fight(1.2, 2.4, 0.4, 1.0, 26, 0.95),
                  Way = "Grün und golden mit hoher Stirn rast sie dicht unter der Fläche." },
            new(FishKind.Wreckfish, "Wrackbarsch", Sea, -15, 40, 1.1, 0.6, 3.0, 3.6f, 6, 1, 0.15)
                { Likes = meatSmall, Thick = 0.2, Level = 0.85, MinWater = 8, Fight = Fight(1.8, 3.6, 1.4, 2.6, 26, 0.15),
                  Way = "Grau und gedrungen steht er tief im offenen Meer." },
            new(FishKind.Coelacanth, "Quastenflosser", Sea, 15, 40, 1.15, 0.4, 2.0, 3.0f, 8, 1, 0.06)
                { Likes = meat, Thick = 0.17, Level = 0.95, MinWater = 8, Life = 12, Fight = Fight(1.6, 3.2, 1.8, 3.6, 22, 0.2),
                  Way = "Ein Urfisch mit fleischigen, gestielten Flossen; er ist sehr selten und bleibt tief." },
            new(FishKind.Sturgeon, "Stör", Sea, -10, 19, 1.3, 0.5, 2.6, 4.0f, 7, 1, 0.08)
                { Likes = meatWorm, Thick = 0.1, Level = 1.0, MinWater = 4, Life = 24, Fight = Fight(2.6, 5.0, 1.2, 2.4, 36, 0.2),
                  Way = "Mit spitzer Schnauze und Reihen von Knochenschildern liegt er am Grund." },

            // ---------------- Riff ----------------
            new(FishKind.BicolorAngelfish, "Zweifarben-Kaiserfisch", Sea, 20, 40, 0.22, 0.5, 2.8, 0.5f, 1, 2, 0.6)
                { Likes = worm, Thick = 0.3, Level = 0.75, Bites = reef, Traits = Grazes, Fight = Fight(0.3, 0.6, 0.7, 1.3, 2, 0.7),
                  Way = "Vorn gelb und hinten tiefblau zupft er an den Korallen." },
            new(FishKind.Forcepsfish, "Pinzettfisch", Sea, 20, 40, 0.22, 0.6, 3.0, 0.4f, 1, 2, 0.5)
                { Likes = worm, Thick = 0.34, Level = 0.75, Bites = reef, Traits = Grazes, Fight = Fight(0.3, 0.6, 0.7, 1.3, 2, 0.75),
                  Way = "Gelb mit langer, spitzer Schnauze holt er Futter aus den Spalten." },
            new(FishKind.TeardropButterflyfish, "Keilfleck-Falterfisch", Sea, 20, 40, 0.22, 0.6, 3.0, 0.5f, 1, 2, 0.5)
                { Likes = worm, Thick = 0.35, Level = 0.7, Bites = reef, Traits = Grazes, Fight = Fight(0.3, 0.6, 0.7, 1.3, 2, 0.7),
                  Way = "Weiß mit gelben Flossen und einem dunklen Keil auf den Flanken." },
            new(FishKind.SootyClownfish, "Rußclownfisch", Sea, 20, 40, 0.18, 0.6, 2.6, 0.4f, 1, 3, 0.2)
                { Likes = doughWorm, Thick = 0.26, Level = 1.0, Bites = reef, Traits = Home, Fight = Fight(0.2, 0.4, 0.8, 1.5, 1.2, 0.5),
                  Way = "Dunkelbraun mit weißen Binden bleibt er bei seiner Seeanemone." },
            new(FishKind.YellowStripeClownfish, "Gelbstreifen-Clownfisch", Sea, 20, 40, 0.2, 0.6, 2.6, 0.4f, 1, 3, 0.2)
                { Likes = doughWorm, Thick = 0.27, Level = 1.0, Bites = reef, Traits = Home, Fight = Fight(0.2, 0.4, 0.8, 1.5, 1.2, 0.5),
                  Way = "Mit orangem Bauch und zwei weißen Binden bleibt er bei seiner Seeanemone." },
            new(FishKind.Porcupinefish, "Igelfisch", Sea, 20, 40, 0.35, 0.4, 1.8, 0.8f, 1, 1, 0.35)
                { Likes = meat, Thick = 0.22, Level = 0.8, Bites = reef, Traits = Grazes, Fight = Fight(0.5, 1.0, 1.2, 2.2, 3, 0.2),
                  Way = "Rund und voller Stacheln schwimmt er gemächlich am Riff." },
            new(FishKind.LinedSurgeonfish, "Streifen-Doktorfisch", Sea, 20, 40, 0.3, 1.1, 3.8, 0.9f, 1, 6, 0.7)
                { Likes = doughWorm, Thick = 0.28, Level = 0.65, Bites = reef, Traits = Grazes, Fight = Fight(0.4, 0.9, 0.5, 1.0, 5, 0.8),
                  Way = "Blau und gelb längs gestreift weidet er mit den anderen das Riff ab." },
            new(FishKind.WhiteThroatSurgeonfish, "Weißkehl-Doktorfisch", Sea, 20, 40, 0.3, 1.1, 3.8, 0.9f, 1, 5, 0.6)
                { Likes = doughWorm, Thick = 0.3, Level = 0.6, Bites = reef, Traits = Grazes, Fight = Fight(0.4, 0.9, 0.5, 1.0, 5, 0.8),
                  Way = "Dunkel mit weißem Fleck an der Kehle." },
            new(FishKind.TitanTriggerfish, "Riesendrückerfisch", Sea, 20, 40, 0.6, 0.6, 3.0, 1.8f, 1, 1, 0.35)
                { Likes = meat, Thick = 0.25, Level = 0.7, Bites = reef, Traits = Grazes, Fight = Fight(1.2, 2.4, 0.8, 1.6, 12, 0.3),
                  Way = "Ein großer Drückerfisch, der Muscheln und Seeigel knackt." },
            new(FishKind.CreoleWrasse, "Kreolen-Lippfisch", Sea, 20, 40, 0.3, 1.0, 3.6, 0.7f, 1, 5, 0.7)
                { Likes = worm, Thick = 0.17, Level = 0.55, Bites = reef, Traits = Grazes, Fight = Fight(0.4, 0.8, 0.5, 1.1, 3.5, 0.8),
                  Way = "Schlank und violettrot mit gelbem Rücken schwärmt er über dem Riff." },
        ];
    }
}

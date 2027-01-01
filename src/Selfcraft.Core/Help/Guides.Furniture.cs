using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: Sitzmöbel und Tische.</summary>
public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> FurniturePages()
    {
        static string Rest(ushort seat) => Furniture.SeatOf(seat)!.Recovery switch { >= 1.45 => "am besten", >= 1.35 => "sehr gut", >= 1.25 => "gut", >= 1.18 => "etwas besser", _ => "ein wenig" };
        yield return new LexiconPage("guide:moebel", Life, "Sitzen und Tische",
            [
                LexiconPart.Text("Auf Hockern, Bänken, Stühlen und Sesseln kannst du dich hinsetzen. Im Sitzen heilen Wunden schneller, und du wirst langsamer hungrig."),
                LexiconPart.Heading("Hinsetzen und aufstehen"),
                LexiconPart.List(
                    "Rechtsklick auf das Möbel setzt dich hin. Umsehen und mit den Händen arbeiten geht weiter.",
                    "Loslaufen, Springen oder Umschalt: Du stehst auf und stehst neben dem Möbel, am liebsten in der Richtung, in die du laufen wolltest.",
                    "Auf jedem Möbel ist Platz für einen. Über dem Sitz muss Platz für Brust und Kopf sein.",
                    "Wirst du getroffen oder baut jemand das Möbel ab, stehst du sofort."),
                LexiconPart.Table(
                    "Möbel|Zeit|du erholst dich",
                    $"Baumstumpf-Hocker|Steinzeit|{Rest(Furniture.Stump)}",
                    $"Dreibein-Hocker|Kupfer|{Rest(Furniture.Tripod)}",
                    $"Bank|Bronze|{Rest(Furniture.Bench)}",
                    $"Stuhl|Eisen|{Rest(Furniture.Chair)}",
                    $"Ledersessel|Stahl und Dampf|{Rest(Furniture.Armchair)}",
                    $"Stahlrohrstuhl|Strom|{Rest(Furniture.TubeChair)}",
                    $"Drehstuhl|Strom|{Rest(Furniture.OfficeChair)}"),
                LexiconPart.Text($"Der Hunger sinkt auf jedem Sitz um {(1 - Furniture.SitHunger) * 100:0} von 100 Teilen langsamer als im Stehen. Ein gutes Bett heilt noch schneller als der beste Sessel."),
                LexiconPart.Recipes(Furniture.Stump, Furniture.Tripod, Furniture.Bench, Furniture.Chair, Furniture.Armchair, Furniture.TubeChair, Furniture.OfficeChair),
                .. Content.VariantPages.Seats(Rest),
                LexiconPart.Heading("Aufstellen"),
                LexiconPart.List(
                    "Ein Stuhl schaut beim Setzen zu dir. Steht ein Tisch daneben, schaut er zum Tisch.",
                    "Bänke hintereinander wachsen zu einer langen Bank zusammen. Neben einem Tisch stellt sich die Bank längs davor.",
                    "Holztische und Stahltische wachsen nebeneinander zu einer langen Tafel zusammen. Beine stehen nur an den Ecken der ganzen Tafel.",
                    "Alle Möbel brauchen festen Boden. Fehlt er, fallen sie herunter."),
                LexiconPart.Heading("Farbe und Fell"),
                LexiconPart.List(
                    "Rechtsklick mit gefärbtem Leinen auf einen Stuhl bezieht das Kissen neu. Den alten Bezug bekommst du zurück.",
                    "Rechtsklick mit Rohfell auf einen Baumstumpf legt das Fell darüber. Das sitzt sich weicher.",
                    "Beim Abbauen bekommst du das Möbel und den Bezug zurück."),
                LexiconPart.Heading("Auf dem Tisch"),
                LexiconPart.List(
                    "Auf jeder Tischplatte stehen Kerzen, Lampen und andere Blöcke wie auf festem Boden.",
                    "Umschalt und Rechtsklick oben auf die Platte stellt Töpfe, Krüge und andere kleine Dinge ab, bis zu vier auf einen Tisch.",
                    $"Der Schreibtisch hat Schubladen mit {Furniture.DeskSlots} Fächern. Rechtsklick öffnet sie.",
                    "Brennt ein Tisch oder wird er abgebaut, fällt herunter, was darauf stand."),
                LexiconPart.Recipes(Furniture.StoneTable, Furniture.WoodTable, Furniture.SideTable, Furniture.Desk, Furniture.SteelTable, Content.VariantIds.TripodTable, Content.VariantIds.GlassTable),
                LexiconPart.See("guide:schlafen", "guide:licht", "guide:heilen"),
            ],
            [.. Furniture.Kinds.Select(k => k.First), .. Content.VariantPages.SeatIds, .. Content.VariantPages.TableIds]);
    }
}

using System.Text.RegularExpressions;
using Selfcraft.Core.Items;

namespace Selfcraft.Tests;

/// <summary>Rüstungs-Baukasten Schritt 3: die Schutzzeilen nach Schadensart (Hieb, Stich, Wucht), Namen und Hovertexte.</summary>
public static class ArmorTextTests
{
    private const float Strike = 10; // so stark greift der Probelauf an

    /// <summary>Kopf und Brust aus Polster (Leinen) und einer Bauart, als zwei zusammengebaute Stücke angezogen (wie im Probelauf).</summary>
    private static (ItemStack[] Armor, ArmorBook Book) Wear(ArmorForm form, ArmorStuff stuff)
    {
        var book = new ArmorBook();
        ItemStack Piece(ArmorPiece zone, ArmorSpot spot) => new(ArmorParts.AssembledId(zone), 1, 0, book.Add(
        [
            new ItemStack(ArmorParts.Id(spot, ArmorForm.Padding, ArmorStuff.Linen), 1), new ItemStack(ArmorParts.Id(spot, form, stuff), 1),
        ]));
        var armor = new ItemStack[ArmorRules.Slots];
        armor[(int)ArmorPiece.Helmet] = Piece(ArmorPiece.Helmet, ArmorSpot.Helm);
        armor[(int)ArmorPiece.Chest] = Piece(ArmorPiece.Chest, ArmorSpot.Chest);
        return (armor, book);
    }

    private static float Damage(TypeShares shares, DamageType type) => Strike * (1 - shares[type]);

    [Test]
    public static void LinesNameTheThreeTypesInOrder()
    {
        var (armor, book) = Wear(ArmorForm.Chain, ArmorStuff.Iron);
        var shares = ArmorText.Worn(armor, book);
        var lines = ArmorText.Lines(shares);
        Assert.Equal(3, lines.Length, "drei Zeilen");
        string[] names = ["Hieb", "Stich", "Wucht"];
        for (int i = 0; i < 3; i++)
        {
            var m = Regex.Match(lines[i], @"^(\w+) (\d+) %$");
            Assert.True(m.Success, $"Zeile {i}: „{lines[i]}“");
            Assert.Equal(names[i], m.Groups[1].Value, "Reihenfolge Hieb, Stich, Wucht");
            Assert.Equal((int)System.Math.Round(shares[DamageTypes.All[i]] * 100), int.Parse(m.Groups[2].Value), $"Zahl der Zeile {names[i]}");
        }
        var compact = ArmorText.Compact(shares);
        Assert.True(Regex.IsMatch(compact, @"^Hieb \d+ %, Stich \d+ %, Wucht \d+ %$"), $"eine Zeile: „{compact}“");
        Assert.Equal(compact, string.Join(", ", lines), "eine Zeile ist die Summe der drei");
    }

    [Test]
    public static void WornTextShowsMeanThenOneLinePerTypeThenWarmth()
    {
        var (armor, book) = Wear(ArmorForm.Chain, ArmorStuff.Iron);
        var lines = ArmorText.WornText(armor, book).Split('\n');
        Assert.True(lines.Length == 5, $"Zeilen: {string.Join(" | ", lines)}");
        Assert.Equal($"Schutz {ArmorText.Percent(ArmorRules.Protection(armor, book))} %", lines[0], "erste Zeile: Schutz im Mittel");
        Assert.True(lines[1].StartsWith("Hieb ") && lines[2].StartsWith("Stich ") && lines[3].StartsWith("Wucht "), "dann Hieb, Stich, Wucht");
        Assert.True(lines.Any(l => l.StartsWith("wärmt um ")), "das Polster wärmt");
        Assert.True(!lines.Any(l => l.StartsWith("langsamer ") || l.StartsWith("Hunger ")), "Tempo und Hunger stehen nur in den Körperwerten");
        Assert.True(ArmorRules.BurdenOf(armor, book) is { Walk: > 0, Hunger: > 0 }, "obwohl die Kette bremst und zehrt");
        Assert.True(lines.Max(l => l.Length) <= 16, "schmal genug für die Spalte neben den Rüstungsfeldern: " + lines.OrderByDescending(l => l.Length).First());
        // ohne Rüstung: Nullen, keine Wärme, kein Gewicht
        var none = ArmorText.WornText(new ItemStack[ArmorRules.Slots], book).Split('\n');
        Assert.Equal(4, none.Length, "ohne Rüstung nur der Schutz");
        Assert.Equal("Schutz 0 %", none[0], "Schutz 0");
        Assert.Equal("Hieb 0 %", none[1], "Hieb 0");
    }

    [Test]
    public static void MeanOfTheTypesIsTheOldProtection()
    {
        foreach (var (form, stuff) in new[] { (ArmorForm.Chain, ArmorStuff.Iron), (ArmorForm.Brigandine, ArmorStuff.Steel), (ArmorForm.Leather, ArmorStuff.Leather) })
        {
            var (armor, book) = Wear(form, stuff);
            float mean = ArmorText.Worn(armor, book).Mean, plain = ArmorRules.Protection(armor, book);
            Assert.True(System.Math.Abs(mean - plain) < 0.0005f, $"{ArmorParts.FormName(form)}: Mittel {mean} gegen Schutz {plain}");
        }
    }

    [Test]
    public static void TheThreeProbeSetsHaveTheirOwnOrder()
    {
        // Kette (Eisen) und Polster: Hiebe halten sie besser als Stiche
        var (chainArmor, chainBook) = Wear(ArmorForm.Chain, ArmorStuff.Iron);
        var chain = ArmorText.Worn(chainArmor, chainBook);
        Assert.True(Damage(chain, DamageType.Slash) + 0.1f < Damage(chain, DamageType.Pierce), $"Kette: Hieb {Damage(chain, DamageType.Slash)} gegen Stich {Damage(chain, DamageType.Pierce)}");

        // Brigantine (Stahl) und Polster: Stiche halten sie besser als Hiebe
        var (brigArmor, brigBook) = Wear(ArmorForm.Brigandine, ArmorStuff.Steel);
        var brig = ArmorText.Worn(brigArmor, brigBook);
        Assert.True(Damage(brig, DamageType.Pierce) + 0.1f < Damage(brig, DamageType.Slash), $"Brigantine: Stich {Damage(brig, DamageType.Pierce)} gegen Hieb {Damage(brig, DamageType.Slash)}");

        // Leder und Polster: Wucht tut am wenigsten weh
        var (leatherArmor, leatherBook) = Wear(ArmorForm.Leather, ArmorStuff.Leather);
        var leather = ArmorText.Worn(leatherArmor, leatherBook);
        Assert.True(Damage(leather, DamageType.Blunt) + 0.1f < Damage(leather, DamageType.Slash)
                    && Damage(leather, DamageType.Blunt) + 0.1f < Damage(leather, DamageType.Pierce),
            $"Leder: Wucht {Damage(leather, DamageType.Blunt)} gegen Hieb {Damage(leather, DamageType.Slash)} und Stich {Damage(leather, DamageType.Pierce)}");

        // jeder Satz schützt spürbar
        foreach (var shares in new[] { chain, brig, leather })
            foreach (var type in DamageTypes.All)
                Assert.True(shares[type] > 0.02f && shares[type] <= 1, $"Schutz {shares[type]} gegen {DamageTypes.Name(type)}");
    }

    [Test]
    public static void StandTextSumsWhatSitsOnTheStand()
    {
        var slots = Enumerable.Repeat(ItemStack.Empty, ArmorParts.StandSlots).ToArray();
        Assert.Equal("Schutz am Ständer\nHieb 0 %\nStich 0 %\nWucht 0 %", ArmorText.StandText(slots), "leerer Ständer");

        // Kopf und Brust wie angezogen: dieselben Zahlen
        var (armor, book) = Wear(ArmorForm.Brigandine, ArmorStuff.Steel);
        foreach (var spot in new[] { ArmorSpot.Helm, ArmorSpot.Chest })
        {
            slots[ArmorParts.Slot(spot, ArmorLayer.Padding)] = new ItemStack(ArmorParts.Id(spot, ArmorForm.Padding, ArmorStuff.Linen), 1);
            slots[ArmorParts.Slot(spot, ArmorLayer.Outer)] = new ItemStack(ArmorParts.Id(spot, ArmorForm.Brigandine, ArmorStuff.Steel), 1);
        }
        var onStand = ArmorText.OnStand(slots);
        var worn = ArmorText.Worn(armor, book);
        foreach (var type in DamageTypes.All)
            Assert.True(System.Math.Abs(onStand[type] - worn[type]) < 0.0005f, $"{DamageTypes.Name(type)}: Ständer {onStand[type]} gegen angezogen {worn[type]}");
        var lines = ArmorText.StandText(slots).Split('\n');
        Assert.Equal("Schutz am Ständer", lines[0], "Überschrift");
        Assert.True(lines[1].StartsWith("Hieb ") && lines[2].StartsWith("Stich ") && lines[3].StartsWith("Wucht "), "Hieb, Stich, Wucht");

        // ein zerbrochenes Teil zählt nicht mehr
        int outer = ArmorParts.Slot(ArmorSpot.Chest, ArmorLayer.Outer);
        slots[outer] = slots[outer] with { Data = ArmorParts.Info(slots[outer].Id)!.Durability };
        Assert.True(ArmorText.OnStand(slots).Slash < onStand.Slash - 0.01f, "zerbrochene Brigantine schützt nicht");
    }

    [Test]
    public static void AFullSteelSetNeverHoldsEverything()
    {
        var slots = Enumerable.Repeat(ItemStack.Empty, ArmorParts.StandSlots).ToArray();
        for (int i = 0; i < ArmorParts.BodySpots; i++)
        {
            var spot = (ArmorSpot)i;
            slots[ArmorParts.Slot(spot, ArmorLayer.Padding)] = new ItemStack(ArmorParts.Id(spot, ArmorForm.Padding, ArmorStuff.Fur), 1);
            slots[ArmorParts.Slot(spot, ArmorLayer.Chain)] = new ItemStack(ArmorParts.Id(spot, ArmorForm.Chain, ArmorStuff.Steel), 1);
            slots[ArmorParts.Slot(spot, ArmorLayer.Outer)] = new ItemStack(ArmorParts.Id(spot, ArmorForm.Plate, ArmorStuff.Steel), 1);
        }
        slots[ArmorParts.Slot(ArmorSpot.Visor, ArmorLayer.Outer)] = new ItemStack(ArmorParts.Id(ArmorSpot.Visor, ArmorForm.Visor, ArmorStuff.Steel), 1);
        var shares = ArmorText.OnStand(slots);
        foreach (var type in DamageTypes.All)
            Assert.True(shares[type] is > 0.9f and < 1, $"{DamageTypes.Name(type)}: {shares[type]}, voller Stahl mit Visier hält fast alles ab, aber nie alles");
    }

    [Test]
    public static void PartTooltipShowsEachTypeWithItsShare()
    {
        var chest = new ItemStack(ArmorParts.Id(ArmorSpot.Chest, ArmorForm.Plate, ArmorStuff.Iron), 1);
        var lines = ArmorText.Tooltip(chest, null).Split('\n');
        Assert.Equal("Brustplatte aus Eisen", lines[0], "Name");
        Assert.Equal("Brust · Platte", lines[1], "Stelle und Bauart");
        string protection = lines.Single(l => l.StartsWith("Schutz"));
        Assert.True(Regex.IsMatch(protection, @"^Schutz hier: Hieb [\d.,]+ %, Stich [\d.,]+ %, Wucht [\d.,]+ %$"), $"Zeile: „{protection}“");
        Assert.True(lines.Contains("Abzug 1,7 · Schutzstufe 3"), "Abzug und Schutzstufe wie in Vintage Story");
        Assert.True(lines.Any(l => l.StartsWith("Haltbarkeit ")) && lines.Any(l => l.StartsWith("langsamer ")), "Haltbarkeit und Gewicht bleiben");

        // zerbrochen: Zerbrochen, und kein Schutz
        var broken = chest with { Data = ArmorParts.Info(chest.Id)!.Durability };
        var brokenLines = ArmorText.Tooltip(broken, null).Split('\n');
        Assert.True(brokenLines.Contains("Zerbrochen"), "zerbrochen");
        Assert.True(!brokenLines.Any(l => l.StartsWith("Schutz") || l.StartsWith("Abzug")), "ohne Schutz");

        // die Helmzier schützt nicht und nutzt sich nicht ab: keine Zeile
        var crest = new ItemStack(ArmorParts.Id(ArmorSpot.Crest, ArmorForm.Crest, ArmorStuff.Linen), 1);
        Assert.True(!ArmorText.Tooltip(crest, null).Contains("Schutz"), "Helmzier ohne Schutzzeile");
    }

    [Test]
    public static void PartShareFollowsTheTypeOfItsForm()
    {
        // am Ständer: Kettenhemd gegen Hieb besser als gegen Stich, Brigantine umgekehrt, Polster fängt Wucht
        TypeShares Of(ArmorForm form, ArmorStuff stuff) =>
            ArmorText.OfPiece([new ItemStack(ArmorParts.Id(ArmorSpot.Chest, form, stuff), 1)], ArmorPiece.Chest);
        var chain = Of(ArmorForm.Chain, ArmorStuff.Iron);
        Assert.True(chain.Slash > chain.Pierce + 0.01f, "Kette: Hieb vor Stich");
        var brigandine = Of(ArmorForm.Brigandine, ArmorStuff.Steel);
        Assert.True(brigandine.Pierce > brigandine.Slash + 0.01f, "Brigantine: Stich vor Hieb");
        var padding = Of(ArmorForm.Padding, ArmorStuff.Linen);
        Assert.True(padding.Blunt > padding.Slash && padding.Blunt > padding.Pierce, "Polster: Wucht vorn");
        var leather = Of(ArmorForm.Leather, ArmorStuff.Leather);
        Assert.True(leather.Blunt > leather.Slash && leather.Slash > leather.Pierce, "Leder: Wucht, dann Hieb, zuletzt Stich");
    }

    [Test]
    public static void PieceTooltipListsPartsAndTypes()
    {
        var (armor, book) = Wear(ArmorForm.Chain, ArmorStuff.Iron);
        var chest = armor[(int)ArmorPiece.Chest];
        var lines = ArmorText.Tooltip(chest, book).Split('\n');
        Assert.Equal("Körperrüstung (Eisen, Kette)", lines[0], "Name");
        Assert.True(lines.Any(l => l.StartsWith("  Kettenhemd aus Eisen")) && lines.Any(l => l.StartsWith("  Wams aus Leinen")), "Teile");
        string protection = lines.Single(l => l.StartsWith("Schutz"));
        Assert.True(Regex.IsMatch(protection, @"^Schutz: Hieb [\d.,]+ %, Stich [\d.,]+ %, Wucht [\d.,]+ %$"), $"Zeile: „{protection}“");
        Assert.True(protection.IndexOf("Hieb") < protection.IndexOf("Stich") && protection.IndexOf("Stich") < protection.IndexOf("Wucht"), "Reihenfolge");

        // ohne Teile (Gegenstandsliste): nur der Name
        Assert.Equal("Körperrüstung", ArmorText.Tooltip(new ItemStack(ItemIds.BodyArmor, 1), book), "ohne Teile");
    }

    [Test]
    public static void OldMetalArmorShowsTypesToo()
    {
        var helm = new ItemStack(Metals.Armor(Metal.Iron, ArmorPiece.Helmet), 1);
        var text = ArmorText.Tooltip(helm, null);
        Assert.True(Regex.IsMatch(text, @"\nSchutz: Hieb [\d.,]+ %, Stich [\d.,]+ %, Wucht [\d.,]+ %$"), $"alter Helm: {text}");
        Assert.True(text.StartsWith(ItemRegistry.Describe(helm)), "die frühere Beschreibung bleibt oben");
    }

    [Test]
    public static void LeatherPiecesAreNamedByTheirStuffOnly()
    {
        var (armor, book) = Wear(ArmorForm.Leather, ArmorStuff.Leather);
        Assert.Equal("Körperrüstung (Leder)", ArmorText.Name(armor[(int)ArmorPiece.Chest], book), "Körper aus Leder");
        Assert.Equal("Kopfrüstung (Leder)", ArmorText.Name(armor[(int)ArmorPiece.Helmet], book), "Kopf aus Leder");
        var (chainArmor, chainBook) = Wear(ArmorForm.Chain, ArmorStuff.Iron);
        Assert.Equal("Körperrüstung (Eisen, Kette)", ArmorText.Name(chainArmor[(int)ArmorPiece.Chest], chainBook), "Kette nennt die Bauart");
        var (brigArmor, brigBook) = Wear(ArmorForm.Brigandine, ArmorStuff.Steel);
        Assert.Equal("Körperrüstung (Stahl, Brigantine)", ArmorText.Name(brigArmor[(int)ArmorPiece.Chest], brigBook), "Brigantine nennt die Bauart");

        var part = new ItemStack(ArmorParts.Id(ArmorSpot.Chest, ArmorForm.Leather, ArmorStuff.Leather), 1);
        var lines = ArmorText.Tooltip(part, book).Split('\n');
        Assert.Equal("Lederharnisch", lines[0], "Teil heißt ohne „aus Leder“");
        Assert.Equal("Brust · Leder", lines[1], "Stelle und Bauart");
        Assert.True(!string.Join("\n", lines).Contains("aus Leder"), "nirgends „aus Leder“");
    }

    [Test]
    public static void LeatherNeedsOnlyPaddingInTheOuterColumn()
    {
        // dieselbe Regel, nach der das Fenster die Felder markiert (ArmorParts.CanPlace): Leder sitzt in der Spalte „Außen“, nur auf Polster
        Assert.Equal(ArmorLayer.Outer, ArmorParts.Info(ArmorParts.Id(ArmorSpot.Thighs, ArmorForm.Leather, ArmorStuff.Leather))!.Layer, "Spalte Außen");
        Assert.Equal("Außen", ArmorParts.LayerName(ArmorLayer.Outer), "Überschrift der Spalte");
        var slots = Enumerable.Repeat(ItemStack.Empty, ArmorParts.StandSlots).ToArray();
        ushort leather = ArmorParts.Id(ArmorSpot.Thighs, ArmorForm.Leather, ArmorStuff.Leather);
        Assert.Equal(ArmorFit.NeedsPadding, ArmorParts.CanPlace(slots, leather), "ohne Polster fehlt das Polster, nicht die Kette");
        slots[ArmorParts.Slot(ArmorSpot.Thighs, ArmorLayer.Padding)] = new ItemStack(ArmorParts.Id(ArmorSpot.Thighs, ArmorForm.Padding, ArmorStuff.Fur), 1);
        Assert.Equal(ArmorFit.Ok, ArmorParts.CanPlace(slots, leather), "auf Polster passt es");
        // mit Kette darunter sitzt es auch; liegt schon Leder da, ist das Feld belegt
        slots[ArmorParts.Slot(ArmorSpot.Thighs, ArmorLayer.Chain)] = new ItemStack(ArmorParts.Id(ArmorSpot.Thighs, ArmorForm.Chain, ArmorStuff.Iron), 1);
        Assert.Equal(ArmorFit.Ok, ArmorParts.CanPlace(slots, leather), "auch über der Kette");
        slots[ArmorParts.Slot(ArmorSpot.Thighs, ArmorLayer.Outer)] = new ItemStack(leather, 1);
        Assert.Equal(ArmorFit.Occupied, ArmorParts.CanPlace(slots, leather), "belegt");
    }

    [Test]
    public static void LongTooltipLinesBreakAtCommas()
    {
        string weapon = "Eisenspeer (150/150, Schaden 6, Schadensstufe 5, Stich; geworfen: Schaden 8, Schadensstufe 5, Stich)";
        string wrapped = TooltipText.Wrap(weapon, 50);
        var lines = wrapped.Split('\n');
        Assert.True(lines.Length >= 2, "umgebrochen");
        Assert.True(lines.All(l => l.Length <= 50), "keine Zeile über 50: " + string.Join(" | ", lines));
        Assert.True(lines[0].EndsWith(",") || lines[0].EndsWith(";"), $"an Komma oder Strichpunkt umbrochen: „{lines[0]}“");
        Assert.Equal(Regex.Replace(weapon, @"\s+", " "), Regex.Replace(wrapped, @"\s+", " "), "kein Wort geht verloren");
        string decimals = "Eisenhellebarde (210/300, Schaden 12,5, Schadensstufe 5, Hieb)";
        Assert.True(TooltipText.Wrap(decimals, 40).Contains("12,5"), "eine Dezimalzahl wird nicht zerrissen");

        // Kurzes bleibt, eingerückte Zeilen bleiben eingerückt, Zeilen ohne Umbruchstelle bleiben ganz
        Assert.Equal("Kurz\n  Eingerückt\nEnde", TooltipText.Wrap("Kurz\n  Eingerückt\nEnde", 50), "kurze Zeilen unverändert");
        string indented = "  " + weapon;
        Assert.True(TooltipText.Wrap(indented, 50).Split('\n').All(l => l.StartsWith("  ")), "Einrückung bleibt");
        string solid = new('x', 90);
        Assert.Equal(solid, TooltipText.Wrap(solid, 50), "ohne Leerzeichen bleibt die Zeile ganz");
    }

    [Test]
    public static void DecimalsAreOptionalInPercentText()
    {
        Assert.Equal("24", ArmorText.Percent(0.24f), "ganze Prozent");
        string one = ArmorText.Percent(0.0174f, "0.#");
        Assert.True(one is "1.7" or "1,7", $"eine Stelle: {one}");
        Assert.Equal("0", ArmorText.Percent(0f, "0.#"), "null ohne Stellen");
        Assert.Equal("Hieb +2 %, Stich +1 %, Wucht +0 %", ArmorText.Compact(new TypeShares(0.02f, 0.01f, 0.001f), "0", "+"), "mit Vorzeichen");
    }
}

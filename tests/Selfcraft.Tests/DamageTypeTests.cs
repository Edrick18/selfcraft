using Selfcraft.Core.Items;

namespace Selfcraft.Tests;

/// <summary>Rüstungs-Baukasten Schritt 3: Schadensarten (Hieb, Stich, Wucht) und Leder.</summary>
public static class DamageTypeTests
{
    [Test]
    public static void EveryFormAveragesOutOverTheThreeTypes()
    {
        foreach (var form in Enum.GetValues<ArmorForm>())
        {
            float sum = DamageTypes.All.Sum(t => ArmorParts.Resist(form, t));
            Assert.True(System.Math.Abs(sum - (form == ArmorForm.Crest ? 0 : 3)) < 0.001f, $"{ArmorParts.FormName(form)}: Summe der Faktoren {sum}");
        }
    }

    [Test]
    public static void UntypedProtectionIsTheAverageOfTheTypes()
    {
        foreach (var metal in ArmorParts.Metals_)
            foreach (var zone in new[] { ArmorPiece.Helmet, ArmorPiece.Chest, ArmorPiece.Legs })
            {
                var parts = ArmorParts.Legacy(metal, zone, 0);
                float plain = ArmorParts.PieceProtection(parts, zone);
                float mean = DamageTypes.All.Average(t => ArmorParts.PieceProtection(parts, zone, t));
                Assert.True(System.Math.Abs(plain - mean) < 0.0005f, $"{Metals.Name(metal)} {zone}: {plain} gegen Mittel {mean}");
            }
    }

    [Test]
    public static void FormsAreGoodAgainstDifferentTypes()
    {
        // Kette: Hieb ja, Stich nein; Platte: Hieb und Stich, Wucht nicht; Brigantine: Stich; Polster: Wucht; Leder: Hieb und Wucht
        Assert.True(ArmorParts.Resist(ArmorForm.Chain, DamageType.Slash) > ArmorParts.Resist(ArmorForm.Chain, DamageType.Pierce) + 0.5f, "Kette hält Hiebe, nicht Stiche");
        Assert.True(ArmorParts.Resist(ArmorForm.Plate, DamageType.Blunt) < 0.8f, "Platte gibt Wucht weiter");
        Assert.True(ArmorParts.Resist(ArmorForm.Brigandine, DamageType.Pierce) > ArmorParts.Resist(ArmorForm.Plate, DamageType.Pierce), "Brigantine hält Stiche am besten");
        Assert.True(ArmorParts.Resist(ArmorForm.Padding, DamageType.Blunt) > 1.4f, "Polster fängt Wucht");
        Assert.True(ArmorParts.Resist(ArmorForm.Leather, DamageType.Pierce) < 0.8f, "Leder ist gegen Stiche schwach");

        var steel = ArmorParts.Legacy(Metal.Steel, ArmorPiece.Chest, 0);
        float slash = ArmorParts.PieceProtection(steel, ArmorPiece.Chest, DamageType.Slash);
        float blunt = ArmorParts.PieceProtection(steel, ArmorPiece.Chest, DamageType.Blunt);
        Assert.True(slash > blunt + 0.02f, $"voller Stahlsatz: Hieb {slash} muss mehr sein als Wucht {blunt}");
    }

    [Test]
    public static void ArmorRulesReportProtectionPerType()
    {
        var book = new ArmorBook();
        var worn = new[] { new ItemStack(Metals.Armor(Metal.Steel, ArmorPiece.Chest), 1), ItemStack.Empty, ItemStack.Empty };
        float slash = ArmorRules.Protection(worn, book, DamageType.Slash);
        float pierce = ArmorRules.Protection(worn, book, DamageType.Pierce);
        float blunt = ArmorRules.Protection(worn, book, DamageType.Blunt);
        Assert.True(slash > pierce && pierce > blunt, $"Hieb {slash}, Stich {pierce}, Wucht {blunt}");
        Assert.True(System.Math.Abs((slash + pierce + blunt) / 3 - ArmorRules.Protection(worn, book)) < 0.001f, "Mittel stimmt mit dem Gesamtwert");
    }

    [Test]
    public static void LeatherPartsExistAndNeedOnlyPadding()
    {
        for (int s = 0; s < ArmorParts.BodySpots; s++)
        {
            var spot = (ArmorSpot)s;
            Assert.True(ArmorParts.Exists(spot, ArmorForm.Leather, ArmorStuff.Leather), $"Lederteil an {ArmorParts.SpotName(spot)}");
            Assert.Equal((ushort)(ItemIds.ArmorPart2 + s), ArmorParts.Id(spot, ArmorForm.Leather, ArmorStuff.Leather), "Kennung");
            Assert.Equal(ArmorLayer.Outer, ArmorParts.Info(ArmorParts.Id(spot, ArmorForm.Leather, ArmorStuff.Leather))!.Layer, "Leder sitzt außen");
        }
        var slots = Enumerable.Repeat(ItemStack.Empty, ArmorParts.StandSlots).ToArray();
        ushort leather = ArmorParts.Id(ArmorSpot.Chest, ArmorForm.Leather, ArmorStuff.Leather);
        Assert.Equal(ArmorFit.NeedsPadding, ArmorParts.CanPlace(slots, leather), "Leder braucht Polster");
        slots[ArmorParts.Slot(ArmorSpot.Chest, ArmorLayer.Padding)] = new ItemStack(ArmorParts.Id(ArmorSpot.Chest, ArmorForm.Padding, ArmorStuff.Linen), 1);
        Assert.Equal(ArmorFit.Ok, ArmorParts.CanPlace(slots, leather), "Leder auf Polster, ohne Kette");
        Assert.Equal("Leder", ArmorParts.StuffName(ArmorStuff.Leather), "Name des Stoffs");
        Assert.Equal("Lederharnisch", ArmorParts.PartName(ArmorSpot.Chest, ArmorForm.Leather), "Name des Teils");
        Assert.Equal(ItemIds.Leather, ArmorParts.RepairItem(ArmorParts.Info(leather)!), "geflickt wird mit Leder");
    }

    [Test]
    public static void LeatherIsLightAndCheapButWeakerThanMetal()
    {
        float leather = ArmorParts.Protection(ArmorForm.Leather, ArmorStuff.Leather);
        Assert.True(leather > 0.05f && leather < ArmorParts.Protection(ArmorForm.Scale, ArmorStuff.Copper), "Leder schützt weniger als Kupferschuppen");
        Assert.True(ArmorParts.LoadOf(ArmorForm.Leather) < ArmorParts.LoadOf(ArmorForm.Chain), "Leder bremst am wenigsten");
    }

    [Test]
    public static void WeaponsHaveADamageType()
    {
        Assert.Equal(DamageType.Slash, DamageTypes.Of(new ToolInfo(ToolKind.Sword, 1, 100, 5)), "Schwert");
        Assert.Equal(DamageType.Slash, DamageTypes.Of(new ToolInfo(ToolKind.Spear, 1, 100, 5, Form: ToolForm.Halberd)), "Hellebarde");
        Assert.Equal(DamageType.Pierce, DamageTypes.Of(new ToolInfo(ToolKind.Spear, 1, 100, 5)), "Speer");
        Assert.Equal(DamageType.Pierce, DamageTypes.Of(new ToolInfo(ToolKind.Sword, 1, 100, 5, Form: ToolForm.WarPick)), "Rabenschnabel");
        Assert.Equal(DamageType.Blunt, DamageTypes.Of(new ToolInfo(ToolKind.Sword, 1, 100, 5, Form: ToolForm.Mace)), "Streitkolben");
        Assert.Equal(DamageType.Blunt, DamageTypes.Of(new ToolInfo(ToolKind.Hammer, 1, 100, 5)), "Hammer");
        Assert.Equal(DamageType.Blunt, DamageTypes.Of((ToolInfo?)null), "Faust");
        Assert.Equal(DamageType.Slash, DamageTypes.Of(Hunting.AmmoKind.Broadhead), "Breitspitze");
        Assert.Equal(DamageType.Pierce, DamageTypes.Of(Hunting.AmmoKind.Arrow), "Pfeil");
    }
}

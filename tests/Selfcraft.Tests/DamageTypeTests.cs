using Selfcraft.Core.Entities;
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
        float slash = 1 - ArmorParts.ZoneProtection(steel, ArmorPiece.Chest, DamageType.Slash), blunt = 1 - ArmorParts.ZoneProtection(steel, ArmorPiece.Chest, DamageType.Blunt);
        Assert.True(blunt > 1.5f * slash, $"durch Stahlplatte kommt von Wucht ({blunt}) deutlich mehr als von Hieben ({slash})");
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

    /// <summary>Schutz, Abzug und Stufe je Bauart sind die Zahlen aus Vintage Story (armor.json: relativeProtection, flatDamageReduction, protectionTier).</summary>
    [Test]
    public static void GuardsComeFromVintageStory()
    {
        void Is(ArmorForm form, ArmorStuff stuff, double share, double flat, int level)
        {
            var g = ArmorParts.GuardOf(form, stuff);
            Assert.True(System.Math.Abs(g.Share - share) < 1e-6 && System.Math.Abs(g.Flat - flat) < 1e-6 && g.Level == level, $"{ArmorParts.FormName(form)}, {ArmorParts.StuffName(stuff)}: {g}");
        }
        Is(ArmorForm.Chain, ArmorStuff.Copper, 0.8, 1.1, 1);
        Is(ArmorForm.Chain, ArmorStuff.Iron, 0.84, 1.3, 3);
        Is(ArmorForm.Plate, ArmorStuff.Copper, 0.9, 1.5, 1);
        Is(ArmorForm.Plate, ArmorStuff.Steel, 0.97, 1.8, 4);
        Is(ArmorForm.Scale, ArmorStuff.Steel, 0.9, 1.6, 4);
        Is(ArmorForm.Leather, ArmorStuff.Leather, 0.6, 0.6, 1);
        Is(ArmorForm.Padding, ArmorStuff.Linen, 0.4, 0.25, 1);
    }

    [Test]
    public static void OnlyTheBestWholeLayerCounts()
    {
        ItemStack Part(ArmorSpot spot, ArmorForm form, ArmorStuff stuff) => new(ArmorParts.Id(spot, form, stuff), 1);
        ItemStack padding = Part(ArmorSpot.Chest, ArmorForm.Padding, ArmorStuff.Linen), chain = Part(ArmorSpot.Chest, ArmorForm.Chain, ArmorStuff.Steel),
            plate = Part(ArmorSpot.Chest, ArmorForm.Plate, ArmorStuff.Iron), lamellar = Part(ArmorSpot.Chest, ArmorForm.Lamellar, ArmorStuff.Copper);
        Guard At(params ItemStack[] parts) => ArmorParts.GuardAt(parts, ArmorSpot.Chest, DamageType.Slash);
        Assert.True(At() == new Guard(0) && At(Part(ArmorSpot.Knees, ArmorForm.Plate, ArmorStuff.Steel)) == new Guard(0), "leere Stelle: kein Schutz");
        Assert.True(At(padding, chain) == At(chain) && At(padding, chain, plate) == At(plate), "Polster darunter zählt nicht extra, unter der Platte auch die Kette nicht");
        Assert.True(At(padding, chain, lamellar).Share == At(chain).Share && At(chain, lamellar).Rest < At(chain).Rest, "die bessere Schicht zählt, die andere hält ein Zehntel vom Rest");
        var broken = plate with { Data = ArmorParts.Info(plate.Id)!.Durability };
        Assert.True(At(padding, chain, broken) == At(chain) && At(padding, broken) == At(padding), "zerbrochen: Es gilt, was darunter sitzt");

        ItemStack[] helm = [Part(ArmorSpot.Helm, ArmorForm.Plate, ArmorStuff.Iron), Part(ArmorSpot.Visor, ArmorForm.Visor, ArmorStuff.Iron)];
        double open = ArmorParts.GuardAt(helm[..1], ArmorSpot.Helm, DamageType.Pierce).Rest;
        foreach (var spot in new[] { ArmorSpot.Helm, ArmorSpot.Visor })
            Assert.True(System.Math.Abs(ArmorParts.GuardAt(helm, spot, DamageType.Pierce).Rest - 0.8 * open) < 1e-6, "mit Visier kommt am Kopf ein Fünftel weniger durch");
    }

    /// <summary>Was ein voller Satz kostet, wie dort (statModifiersByType, drei Stücke zusammen); die Heilung selbst bleibt ganz.</summary>
    [Test]
    public static void HeavyArmorCostsWhatItCostsThere()
    {
        Burden Full(ArmorForm form, bool chain)
        {
            var sum = default(Burden);
            foreach (var zone in new[] { ArmorPiece.Helmet, ArmorPiece.Chest, ArmorPiece.Legs })
                sum += ArmorParts.PieceBurden([.. ArmorParts.SpotsOf(zone).Where(s => !ArmorParts.OnHelm(s)).SelectMany(s => new[] { ArmorForm.Padding, ArmorForm.Chain, form }
                    .Where((f, i) => i != 1 || chain && !ArmorParts.PlateOnPadding(s)).Select(f => new ItemStack(ArmorParts.Id(s, f, f == ArmorForm.Padding ? ArmorStuff.Linen : ArmorStuff.Iron), 1)))]);
            return sum;
        }
        void Near(Burden got, Burden want, string what) => Assert.True(System.Math.Abs(got.Walk - want.Walk) + System.Math.Abs(got.Aim - want.Aim) + System.Math.Abs(got.AimPace - want.AimPace)
            + System.Math.Abs(got.Heal - want.Heal) + System.Math.Abs(got.Hunger - want.Hunger) < 1e-5, $"{what}: {got}");
        Near(Full(ArmorForm.Plate, chain: true), new Burden(0.42, 0.3, 0.6, 1, 0.72), "Platte über Kette");
        Near(Full(ArmorForm.Lamellar, chain: false), new Burden(0.09, 0.09, 0.21, 0.3, 0.24), "Lamellen");
        Near(Full(ArmorForm.Chain, chain: false), new Burden(0.09, 0.09, 0.18, 0.3, 0.225), "Kette");

        // Der Server merkt es sich, bis sich an der Rüstung etwas ändert: ein anderes Stück oder andere Teile unter derselben Nummer
        var book = new ArmorBook();
        ItemStack[] Parts(ArmorForm form) => [new(ArmorParts.Id(ArmorSpot.Chest, ArmorForm.Padding, ArmorStuff.Linen), 1), new(ArmorParts.Id(ArmorSpot.Chest, form, ArmorStuff.Iron), 1)];
        int handle = book.Add(Parts(ArmorForm.Lamellar));
        var armor = new ItemStack[ArmorRules.Slots];
        var memo = new BurdenMemo();
        void Same(string what) => Assert.True(memo.Of(armor, book) == ArmorRules.BurdenOf(armor, book) && memo.Of(armor, book) == ArmorRules.BurdenOf(armor, book), what);
        Same("nackt");
        armor[(int)ArmorPiece.Chest] = new ItemStack(ArmorParts.AssembledId(ArmorPiece.Chest), 1, 0, handle);
        Same("angezogen");
        double light = memo.Of(armor, book).Walk;
        book.Set(handle, [.. Parts(ArmorForm.Chain), new ItemStack(ArmorParts.Id(ArmorSpot.Chest, ArmorForm.Plate, ArmorStuff.Iron), 1)]);
        Same("umgebaut");
        Assert.True(light > 0 && memo.Of(armor, book).Walk > light, "Platte ist schwerer als Lamellen");
        armor[(int)ArmorPiece.Chest] = ItemStack.Empty;
        Same("wieder ausgezogen");

        var bandage = ItemRegistry.All.First(d => d.Heal is { UseSeconds: < 5 }).Heal!;
        Assert.True(Healing.UseSeconds(bandage) == bandage.UseSeconds && Healing.UseSeconds(bandage, 1) == 10
                    && Healing.UseSeconds(bandage, 0.3) > bandage.UseSeconds && Healing.UseSeconds(bandage, 0.3) < 10, "in Platte dauert ein Verband 10 s, in der Kette etwas länger als sonst");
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

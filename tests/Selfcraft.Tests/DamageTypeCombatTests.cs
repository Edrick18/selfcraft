using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;

namespace Selfcraft.Tests;

/// <summary>Rüstungs-Baukasten Schritt 3: Schadensarten im Kampf, Teil Tiere (Tabelle, Waffen, Texte). Die Prüfungen am Server stehen in <see cref="CombatTests"/>.</summary>
public static class DamageTypeCombatTests
{
    private static bool Close(float a, float b) => System.Math.Abs(a - b) < 0.001f;

    /// <summary>Womit jedes Tier zuschlägt; Hase und Huhn greifen nicht an.</summary>
    private static readonly (EntityKind Kind, DamageType? Attack)[] Attacks =
    [
        (EntityKind.Hare, null), (EntityKind.Chicken, null),
        (EntityKind.Deer, DamageType.Pierce), // Geweih
        (EntityKind.Wolf, DamageType.Pierce), // Biss
        (EntityKind.Bear, DamageType.Slash), // Pranken
        (EntityKind.Pig, DamageType.Pierce), // Hauer
        (EntityKind.Sheep, DamageType.Blunt), // Kopfstoß
        (EntityKind.Goat, DamageType.Blunt), // Hörner
        (EntityKind.Mudwalker, DamageType.Blunt), // Schlammarme
        (EntityKind.Crawler, DamageType.Slash), // Steinkrallen
        (EntityKind.Cattle, DamageType.Pierce), // Hörner
        (EntityKind.Spitter, DamageType.Pierce), // Dorn
        (EntityKind.Scurrier, DamageType.Pierce), // Splitterzähne
        (EntityKind.Hulk, DamageType.Blunt), // Stampfen
        (EntityKind.Crayfish, null), (EntityKind.ShoreCrab, null), (EntityKind.Frog, null), (EntityKind.Duck, null),
        (EntityKind.Jellyfish, DamageType.Pierce), // Nesselfäden
        (EntityKind.Dolphin, null), (EntityKind.Seal, null), (EntityKind.SeaTurtle, null), (EntityKind.Ray, null), (EntityKind.Octopus, null),
        (EntityKind.ReefShark, DamageType.Pierce), // Biss
        (EntityKind.Whale, null), (EntityKind.Gull, null), (EntityKind.Heron, null),
        (EntityKind.Fox, DamageType.Pierce), (EntityKind.Raccoon, DamageType.Pierce), (EntityKind.Hyena, DamageType.Pierce), // Biss
        (EntityKind.Gazelle, null), (EntityKind.Wapiti, DamageType.Pierce), // Geweih
        (EntityKind.Bogmaw, DamageType.Blunt), // Zunge
        (EntityKind.Duneplow, DamageType.Blunt), // Schar
        (EntityKind.Rimestilt, DamageType.Pierce), // Eisbein
        (EntityKind.Stumpling, DamageType.Blunt), // Äste
        (EntityKind.Palegill, DamageType.Pierce), // Glaszähne
        (EntityKind.Urnback, DamageType.Slash), // Scheren
        (EntityKind.Dog, DamageType.Pierce), // Biss
        (EntityKind.Cat, DamageType.Slash), // Krallen
        (EntityKind.Mouse, null),
    ];

    /// <summary>Was ein Treffer dieser Waffe an diesem Tier übrig lässt (Schadensart nach Bauform und Art der Waffe).</summary>
    private static float Dealt(ToolInfo tool, EntityKind kind) =>
        Combat.Through(tool.Damage, tool.Blow.Level, Creatures.Get(kind), DamageTypes.Of(tool));

    [Test]
    public static void EveryCreatureAttacksWithItsWeapon()
    {
        foreach (var (kind, attack) in Attacks)
        {
            var def = Creatures.Get(kind);
            if (attack is { } expected) Assert.Equal(expected, def.Attack, $"{def.Name}: Angriffsart");
            else Assert.True(def.Damage == 0, $"{def.Name} greift nicht an");
        }
        Assert.Equal(Creatures.All.Count, Attacks.Length, "jede Art ist geprüft");
    }

    [Test]
    public static void CreatureResistancesAreBalancedAndInRange()
    {
        foreach (var def in Creatures.All)
        {
            float sum = DamageTypes.All.Sum(def.Resist);
            Assert.True(Close(sum / DamageTypes.Count, 1), $"{def.Name}: Mittel der Faktoren {sum / 3:0.000}");
            foreach (var type in DamageTypes.All)
            {
                float factor = def.Resist(type);
                Assert.True(factor is >= 0.3f and <= 1.7f, $"{def.Name} gegen {DamageTypes.Name(type)}: Faktor {factor}");
                Assert.True(def.ArmorAgainst(type) is >= 0 and <= 0.9f, $"{def.Name} gegen {DamageTypes.Name(type)}: Rüstung {def.ArmorAgainst(type)}");
            }
            // Armor bleibt das Mittel über die drei Arten
            float mean = DamageTypes.All.Average(def.ArmorAgainst);
            Assert.True(Close(mean, def.Armor), $"{def.Name}: Rüstung im Mittel {mean:0.000} statt {def.Armor}");
            if (def.Armor == 0) Assert.True(DamageTypes.All.All(t => def.ArmorAgainst(t) == 0), $"{def.Name}: ohne Rüstung gegen nichts gepanzert");
        }
    }

    [Test]
    public static void CreaturesAreWeakWhereTheirBodyIs()
    {
        var crawler = Creatures.Get(EntityKind.Crawler);
        Assert.True(crawler.Resist(DamageType.Slash) > 1 && crawler.Resist(DamageType.Pierce) > 1 && crawler.Resist(DamageType.Blunt) < 0.5f,
            "Stein hält Klinge und Spitze und zerbricht unter Wucht");
        var mud = Creatures.Get(EntityKind.Mudwalker);
        Assert.True(mud.Resist(DamageType.Slash) < 1 && mud.Resist(DamageType.Pierce) < 1 && mud.Resist(DamageType.Blunt) > 1.5f,
            "Schlamm lässt sich schneiden und durchstechen und schluckt Wucht");
        var spitter = Creatures.Get(EntityKind.Spitter);
        Assert.True(spitter.Resist(DamageType.Slash) < 0.5f && spitter.Resist(DamageType.Pierce) > 1, "ein Gewächs schneidet man um, eine Spitze findet wenig Halt");
        var hulk = Creatures.Get(EntityKind.Hulk);
        Assert.True(hulk.ArmorAgainst(DamageType.Slash) > 0.7f && hulk.ArmorAgainst(DamageType.Pierce) > 0.7f && hulk.ArmorAgainst(DamageType.Blunt) < 0.3f,
            "am Erzrücken gleiten Klinge und Spitze ab, ein Hammer bricht ihn auf");
        var sheep = Creatures.Get(EntityKind.Sheep);
        Assert.True(sheep.Resist(DamageType.Slash) > sheep.Resist(DamageType.Pierce), "Wolle fängt Hiebe besser als Stiche");
        var pig = Creatures.Get(EntityKind.Pig);
        Assert.True(pig.Resist(DamageType.Pierce) < pig.Resist(DamageType.Blunt) && pig.Resist(DamageType.Blunt) < pig.Resist(DamageType.Slash),
            "die Schwarte hält Hiebe gut und Stiche schlecht");
        var bear = Creatures.Get(EntityKind.Bear);
        Assert.True(bear.Resist(DamageType.Slash) > bear.Resist(DamageType.Pierce) && bear.Resist(DamageType.Pierce) > bear.Resist(DamageType.Blunt),
            "Fell mit Speck hält Hiebe gut und gibt Wucht weiter");
        Assert.True(Close(Creatures.Get(EntityKind.Hare).Resist(DamageType.Blunt), 1), "wer keine Rüstung hat, hat den Standardfaktor");
    }

    [Test]
    public static void MaceBeatsSwordOnStoneAndLosesToItInMud()
    {
        ToolInfo sword = ItemRegistry.Tool(Metals.Tool(Metal.Iron, MetalTool.Sword))!;
        ToolInfo mace = ItemRegistry.Tool(ToolForms.Of(Metal.Iron, ToolForm.Mace))!;
        Assert.Equal(DamageType.Slash, DamageTypes.Of(sword), "Schwert haut");
        Assert.Equal(DamageType.Blunt, DamageTypes.Of(mace), "Streitkolben schlägt");
        Assert.True(Dealt(mace, EntityKind.Crawler) > Dealt(sword, EntityKind.Crawler), "Streitkolben gegen Klüftling mehr als Schwert");
        Assert.True(Dealt(sword, EntityKind.Mudwalker) > Dealt(mace, EntityKind.Mudwalker), "Schwert gegen Schlickgänger mehr als Streitkolben");
        // Ohne Rüstung zählt nur der Schaden der Waffe
        Assert.True(Close(Dealt(sword, EntityKind.Hare), sword.Damage) && Close(Dealt(mace, EntityKind.Chicken), mace.Damage), "am Hasen und am Huhn voll");
        // Und mit Spitze: Speer und Spitzhacke stechen, auch gegen Stein (hält Stiche gut)
        ToolInfo spear = ItemRegistry.Tool(ItemIds.FlintSpear)!;
        Assert.Equal(DamageType.Pierce, DamageTypes.Of(spear), "Speer sticht");
        Assert.True(Dealt(spear, EntityKind.Crawler) / spear.Damage < Dealt(sword, EntityKind.Mudwalker) / sword.Damage, "der Speer stößt am Stein auf mehr Rüstung als das Schwert im Schlamm");
    }

    [Test]
    public static void ShotsKnowTheirType()
    {
        foreach (var p in Hunting.Projectiles)
        {
            var expected = p.Kind == Hunting.AmmoKind.Broadhead ? DamageType.Slash : DamageType.Pierce;
            Assert.Equal(expected, DamageTypes.Of(p.Kind), ItemRegistry.Get(p.Item).Name);
            string text = Combat.Describe(ItemRegistry.Get(p.Item), new ItemStack(p.Item, 1)) ?? "";
            Assert.True(text.Contains($", {DamageTypes.Name(expected)}"), $"{ItemRegistry.Get(p.Item).Name}: {text}");
        }
        // Pfeil und Bolzen stechen, der geworfene Speer auch, die Breitspitze haut
        Assert.Equal(DamageType.Pierce, DamageTypes.Of(Hunting.ProjectileOf(ItemIds.IronBolt)!.Kind), "Bolzen");
        Assert.Equal(DamageType.Pierce, DamageTypes.Of(Hunting.ProjectileOf(Hunting.JavelinOf(Metal.Iron))!.Kind), "Wurfspeer");
        Assert.Equal(DamageType.Slash, DamageTypes.Of(Hunting.ProjectileOf(Hunting.BroadheadOf(Metal.Iron))!.Kind), "Jagdpfeil");
    }

    [Test]
    public static void TextNamesTheDamageType()
    {
        Assert.Equal("Schaden 6, Schadensstufe 2, Hieb", Combat.Text(6, 2, DamageType.Slash), "Hieb");
        Assert.Equal("Schaden 4,5, Schadensstufe 6, Stich", Combat.Text(4.5f, 6, DamageType.Pierce), "Stich");
        Assert.Equal("Schaden 5, Schadensstufe 0, Wucht", Combat.Text(5, 0, DamageType.Blunt), "Wucht");
    }

    [Test]
    public static void CreatureLineSaysHowItAttacksAndHowItIsArmored()
    {
        Assert.Equal("Greift nicht an.", Combat.CreatureLine(Creatures.Get(EntityKind.Hare)), "Hase");
        Assert.Equal("Greift nicht an.", Combat.CreatureLine(Creatures.Get(EntityKind.Chicken)), "Huhn");
        foreach (var def in Creatures.All.Where(d => d.Damage > 0))
        {
            string line = Combat.CreatureLine(def);
            Assert.True(line.StartsWith($"Greift an mit: {DamageTypes.Name(def.Attack)}."), line);
            if (def.Armor == 0) continue; // ohne Rüstung steht nichts davon da
            Assert.True(line.Contains($"Rüstung {def.Armor * 100:0} %"), line);
            foreach (var type in DamageTypes.All)
                Assert.True(line.Contains($"{DamageTypes.Name(type)} {def.ArmorAgainst(type) * 100:0} %"), line);
        }
        // das Beispiel: Wildschwein (Rüstung 30 %, Hieb 42 %, Stich 18 %, Wucht 30 %)
        Assert.Equal("Greift an mit: Stich. Rüstung 30 % (Hieb 42 %, Stich 18 %, Wucht 30 %)", Combat.CreatureLine(Creatures.Get(EntityKind.Pig)), "Wildschwein");
        Assert.Equal("Rüstung 30 % (Hieb 42 %, Stich 18 %, Wucht 30 %)", Combat.ArmorTextByType(Creatures.Get(EntityKind.Pig)), "Rüstung des Wildschweins");
        Assert.Equal("", Combat.ArmorTextByType(Creatures.Get(EntityKind.Hare)), "ohne Rüstung leer");
        // Ohne Unterschiede zwischen den Arten fällt die Klammer weg
        var plain = new CreatureDef(EntityKind.Deer, "Probe", CreatureCategory.Passive, 0.3, 1, 5, 1, 2, 1, 1, [], Armor: 0.2f);
        Assert.Equal("Greift an mit: Wucht. Rüstung 20 %", Combat.CreatureLine(plain), "gleich gut gegen alles");
    }
}

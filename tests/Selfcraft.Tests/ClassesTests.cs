using Selfcraft.Core.Content.Classes;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Figurenklassen (Paket Classes): Wahl beim ersten Beitritt, alte Figuren bleiben Bürger, Spielstand, Lebenspunkte und Hunger, eigene Rezepte,
/// die Regeln der Welt und die Werte selbst.
/// </summary>
public static class ClassesTests
{
    private static ItemStack S(ushort id, int count = 1, int data = 0) => new(id, count, data);

    /// <summary>Ein Spiel ist erst dann fertig, wenn der Server die Klasse genannt hat.</summary>
    internal static void Ready(BagServerTests.Game g) => g.Wait(() => g.A.Stats is not null && (g.A.MayChooseClass || g.A.ChosenClass != ClassId.Commoner), "Klasse bekannt");

    internal static void Choose(BagServerTests.Game g, ClassId id)
    {
        g.A.ChooseClass(id);
        g.Wait(() => g.A.ChosenClass == id && !g.A.MayChooseClass, $"{id} gewählt");
    }

    [Test]
    public static void ANewFigureChoosesOnce()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using (var g = new BagServerTests.Game(dir))
            {
                Ready(g);
                Assert.True(g.A.ChosenClass == ClassId.Commoner && g.A.MayChooseClass, "neu in der Welt: Bürger, darf wählen");
            }
            using (var g = new BagServerTests.Game(dir))
            {
                Ready(g);
                Assert.True(g.A.MayChooseClass, "wer noch nicht gewählt hat, darf es auch nach dem Neustart");
                Choose(g, ClassId.Hunter);
                g.A.ChooseClass(ClassId.Tailor);
                g.Idle(300);
                Assert.Equal(ClassId.Hunter, g.A.ChosenClass, "nur einmal");
            }
            using (var g = new BagServerTests.Game(dir))
            {
                g.Wait(() => g.A.ChosenClass == ClassId.Hunter, "die Klasse steht im Spielstand");
                Assert.True(!g.A.MayChooseClass, "ohne Fenster");
            }
        }
        finally
        {
            MechanicsTests.Cleanup(dir);
        }
    }

    [Test]
    public static void AFigureFromBeforeStaysACommonerWithoutAsking()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using (var before = new BagServerTests.Game(dir)) Ready(before);
            var storage = new WorldStorage(dir); // ein Spielstand von vor den Klassen: eine Figur ohne Eintrag des Pakets
            var saved = storage.LoadPlayer("Anna")!;
            saved.Content?.Remove("classes");
            saved.Health = 12;
            storage.SavePlayer("Anna", saved);
            using var g = new BagServerTests.Game(dir);
            g.Wait(() => g.A.Stats is not null, "Werte");
            g.Idle(300);
            Assert.True(g.A.ChosenClass == ClassId.Commoner && !g.A.MayChooseClass, "Bürger, keine Wahl");
            Assert.True(g.A.Stats!.Health < 13, $"sein Leben bleibt, {g.A.Stats.Health}");
            g.A.ChooseClass(ClassId.Blackguard);
            g.Idle(300);
            Assert.Equal(ClassId.Commoner, g.A.ChosenClass, "wählen darf er nicht");

            g.A.SendChat("/klasse neu");
            g.Wait(() => g.A.MayChooseClass, "der Admin erlaubt es");
            Choose(g, ClassId.Blackguard);
        }
        finally
        {
            MechanicsTests.Cleanup(dir);
        }
    }

    [Test]
    public static void HealthHungerAndTheRules()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            float health, hunger;
            using (var g = new BagServerTests.Game(dir))
            {
                Ready(g);
                (health, hunger) = (g.A.Stats!.MaxHealth, g.A.Stats.HungerRate);
                Choose(g, ClassId.Blackguard);
                g.Wait(() => g.A.Stats!.MaxHealth == health + 5 && g.A.Stats.Health == health + 5, "zäh: fünf mehr, und voll");
                g.Wait(() => Math.Abs(g.A.Stats!.HungerRate - hunger * 1.3f) < 0.01f, $"Vielfraß: {g.A.Stats!.HungerRate} statt {hunger}");

                g.A.SendChat("/regel klassen aus");
                g.Wait(() => !g.A.Rules.CharacterClasses && g.A.Stats!.MaxHealth == health && Math.Abs(g.A.Stats.HungerRate - hunger) < 0.01f, "ohne Klassen wie alle");
                Assert.Equal(ClassId.Commoner, g.A.ClassStats.Id, "auch im Spiel");
                g.A.SendChat("/regel klassen an");
                g.Wait(() => g.A.Stats!.MaxHealth == health + 5, "wieder da");
                g.Server.SetHealthForTest("Anna", health + 3);
                g.Wait(() => g.A.Stats!.Health > health + 2, "mehr, als ein Bürger haben kann");
            }
            using (var g = new BagServerTests.Game(dir))
            {
                g.Wait(() => g.A.Stats is { } s && s.MaxHealth == health + 5 && s.Health > health + 2, "das Leben über dem des Bürgers bleibt gespeichert");
                Assert.True(g.A.Stats!.Health < health + 4, $"und wird nicht aufgefüllt: {g.A.Stats.Health}");
            }
        }
        finally
        {
            MechanicsTests.Cleanup(dir);
        }
    }

    [Test]
    public static void AFrailClassLosesHealth()
    {
        using var g = new BagServerTests.Game();
        Ready(g);
        float health = g.A.Stats!.MaxHealth;
        Choose(g, ClassId.Malefactor);
        g.Wait(() => g.A.Stats!.MaxHealth == health - 2.5f && g.A.Stats.Health == health - 2.5f, "gebrechlich");
    }

    /// <summary>Die Zutaten von Hand ins Raster: ein Rezept, das der Server nicht füllen würde.</summary>
    private static void Lay(BagServerTests.Game g, Recipe recipe)
    {
        for (int i = 0; i < recipe.Inputs.Length; i++)
        {
            var (id, count, cell) = (recipe.Inputs[i], recipe.Amount(i), recipe.SlotOf(i));
            g.Set(0, S(id, count));
            g.Click(0);
            g.Wait(() => g.A.Cursor.Id == id, "am Zeiger");
            g.A.ClickSlot(SlotArea.Grid, cell, 0);
            g.Wait(() => g.A.Cursor.IsEmpty && g.A.Grid[cell].Id == id, $"Zelle {cell}");
        }
    }

    [Test]
    public static void ClassRecipesBelongToTheirClass()
    {
        var bow = Recipes.Get(ClassRecipes.SimpleBow)!;
        var rules = new WorldSettings();
        Assert.True(!ClassRecipes.Allowed(bow, ClassId.Commoner, rules) && ClassRecipes.Allowed(bow, ClassId.Hunter, rules), "nur der Jäger");
        Assert.True(ClassRecipes.Allowed(bow, ClassId.Commoner, rules with { ClassExclusiveRecipes = false }), "die Regel gibt es frei");
        Assert.True(ClassRecipes.Allowed(bow, ClassId.Commoner, rules with { CharacterClasses = false }), "ohne Klassen ist alles frei");
        // was wärmt, braucht man zum Überleben: das stellt jede Klasse her (auch in Vintage Story ist es frei)
        var warm = Recipes.All.Where(r => ItemRegistry.Armor(r.Output.Id) is { Warmth: > 0 }).ToList();
        Assert.True(warm.Any(r => r.Output.Id == ItemIds.Parka) && warm.Any(r => r.Output.Id == ItemIds.FurCoat), "die Mäntel sind dabei");
        foreach (var r in warm) Assert.True(ClassRecipes.TraitFor(r) is null, $"{ItemRegistry.Get(r.Output.Id).Name}: für alle");
        var kits = Recipes.All.Where(r => r.Output.Id == ItemIds.SewingKit).ToList();
        Assert.True(kits.Count == 2 && kits.Count(r => ClassRecipes.TraitFor(r) is null) == 1
            && kits.Single(r => ClassRecipes.TraitFor(r) is not null) is { } own && ClassRecipes.TraitFor(own) == TraitId.Clothier, "Nähzeug für alle, dazu der Weg des Schneiders");
        Assert.True(Recipes.All.Where(r => r.Output.Id == ItemIds.GuardShield).All(r => ClassRecipes.TraitFor(r) == TraitId.Merciless), "der Schild ist des Wächters");

        using var g = new BagServerTests.Game();
        Ready(g);
        g.Fresh();
        Lay(g, bow);
        g.Idle(200);
        Assert.True(g.A.GridRecipe is null, "der Bürger bekommt keinen Ausgang");
        g.A.ClickSlot(SlotArea.Output, 0, 0);
        g.Idle(300);
        Assert.True(g.A.Cursor.IsEmpty && g.A.Grid.Any(x => !x.IsEmpty), "und nichts entsteht");

        Choose(g, ClassId.Hunter);
        g.Wait(() => g.A.GridRecipe?.Id == bow.Id, "der Jäger schon");
        g.A.ClickSlot(SlotArea.Output, 0, 0);
        g.Wait(() => g.A.Cursor.Id == ItemIds.SimpleBow, "der Bogen");
        Assert.True(g.A.Cursor.Data > 0, "ein grober Bogen ist schon etwas abgenutzt");
    }

    /// <summary>Kein gewöhnliches Rezept mit denselben Zutaten verdeckt ein Klassenrezept (sonst bekäme dessen Klasse das falsche, die anderen nichts).</summary>
    [Test]
    public static void EveryClassRecipeComesOutOfItsOwnGrid()
    {
        var grid = Enumerable.Repeat(ItemStack.Empty, Recipes.GridSize).ToArray();
        foreach (var r in Recipes.All.Where(r => ClassRecipes.TraitFor(r) is not null))
        {
            Array.Fill(grid, ItemStack.Empty);
            for (int i = 0; i < r.Inputs.Length; i++) grid[r.SlotOf(i)] = S(Recipes.Variants(r.Inputs[i], r.Exact).First(), r.Amount(i));
            if (r.Tool != ToolKind.None) grid[r.ToolCell] = S(ItemRegistry.All.First(d => d.Tool?.Kind == r.Tool).Id);
            Assert.Equal(r.Id, Recipes.Match(grid)?.Id ?? -1, $"Raster von {ItemRegistry.Get(r.Output.Id).Name} (Rezept {r.Id})");
        }
    }

    [Test]
    public static void TheCraftingBookLeavesClassRecipesOut()
    {
        foreach (var r in Recipes.All)
        {
            if (ClassRecipes.TraitFor(r) is null) continue;
            Assert.True(!CraftBook.All.Any(x => x.Recipe.Id == r.Id), $"Rezept {r.Id} darf der Werkstattplan nicht kennen");
        }
    }

    [Test]
    public static void TheGuardsWeaponsAreExplainedInTheBag()
    {
        foreach (ushort id in new[] { ItemIds.GuardBlade, ItemIds.GuardShield })
        {
            Assert.True(ItemCatalog.Source(id).Length > 0 && ItemCatalog.RecipesFor(id).Any(), $"{id}: Herkunft und Rezept");
            Assert.Equal(ItemCatalog.Source(id), ItemCatalog.SourceNote(id), "ohne Vorwort, die Welt gibt sie nicht her");
        }
    }

    [Test]
    public static void ClassValues()
    {
        Assert.Equal(1.1f, ClassStats.Of(ClassId.Hunter).Factor(ClassStat.Walk), "flinke Füße");
        Assert.Equal(1.2f, ClassStats.Of(ClassId.Hunter).Factor(ClassStat.Ranged), "Fernkampf");
        Assert.Equal(1.3f, ClassStats.Of(ClassId.Blackguard).Factor(ClassStat.Melee), "Soldat");
        var armor = new Burden(0.2, 0.3, 0, 0, 0.1);
        var guard = ClassStats.Of(ClassId.Blackguard).Burden(armor);
        Assert.True(Math.Abs(guard.Walk - 0.15) < 1e-9 && Math.Abs(guard.Hunger - 0.4) < 1e-6, "Rüstung bremst weniger, gegessen wird mehr");
        var hunter = ClassStats.Of(ClassId.Hunter).Burden(armor);
        Assert.True(hunter.Aim < armor.Aim, "genauer");
        foreach (var c in CharacterClasses.All) Assert.True(c.Traits.All(t => t.Lines.Any()), $"{c.Name}: jede Eigenschaft sagt, was sie tut");
    }

    [Test]
    public static void AQuietFigureIsNoticedLater()
    {
        var temper = Temper.Of(EntityKind.Deer, 0)!;
        bool differs = false;
        for (double d = 1; d < 80; d += 0.5)
        {
            var loud = new Situation { Distance = d, Pace = Pace.Walk };
            var quiet = loud with { Keen = ClassStats.Of(ClassId.Malefactor).Factor(ClassStat.SeekRange) };
            var a = Temper.Next(temper, loud, Act.Ignore, 0.5);
            var b = Temper.Next(temper, quiet, Act.Ignore, 0.5);
            if (a != Act.Ignore && b == Act.Ignore) differs = true;
            Assert.True(a != Act.Ignore || b == Act.Ignore, "leiser ist nie auffälliger");
        }
        Assert.True(differs, "an manchem Abstand merkt es ihn später");
    }

    [Test]
    public static void MessagesSurviveTheWire()
    {
        foreach (IMessage m in new IMessage[] { new ClassMsg(ClassId.Tailor, true), new ClassMsg(ClassId.Commoner, false), new ChooseClassMsg(ClassId.Clockmaker) })
            Assert.Equal(m, Protocol.Decode(Protocol.Encode(m).AsSpan(4)), m.GetType().Name);
    }
}

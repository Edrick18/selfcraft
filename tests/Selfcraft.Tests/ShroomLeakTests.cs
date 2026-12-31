using Selfcraft.Core.Client;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Language;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Nichts darf verraten, was ein Pilz anrichtet, den man noch nicht gegessen hat, und nichts darf Namen aus einer anderen Welt nennen. Geprüft wird alles, was ein Spieler lesen kann.
/// </summary>
public static class ShroomLeakTests
{
    private static ShroomLore Unknown(long seed) => ShroomLore.Of(seed).Blind;

    private static readonly GameLanguage[] BothLanguages = [GameLanguage.German, GameLanguage.English];

    private static string Said(string text, GameLanguage language) => language == GameLanguage.English ? Phrasebook.English.Say(text) : text;

    /// <summary>Jeder Text, in dem ein Pilz vorkommen kann, so wie ihn der Client mit diesem Wissen in dieser Sprache zeigt.</summary>
    private static List<(string Where, string Text)> AllTexts(ShroomLore lore, GameLanguage language) => language == GameLanguage.German ? AllTexts(lore)
        : [.. AllTexts(lore).Where(t => t.Where != "Vorgang").Select(t => (t.Where, string.Join("\n", t.Text.Split('\n').Select(line => Said(line, language)))))];

    internal static List<(string Where, string Text)> AllTexts(ShroomLore lore)
    {
        using var here = ShroomLore.Enter(lore);
        var texts = new List<(string, string)>();
        foreach (var page in Lexicon.Pages)
            texts.Add(($"Lexikon {page.Id}", $"{page.Category}\n{page.Title}\n" + string.Join("\n", page.Parts.SelectMany(p => p.Lines.Append(string.Join(",", p.Ids))))));
        foreach (var d in ItemRegistry.All)
        {
            texts.Add(($"Gegenstand {d.Key}", $"{d.Name}\n{ItemCatalog.EntryName(d.Id)}\n{ItemRegistry.Describe(new ItemStack(d.Id, 1))}\n{ItemRegistry.Describe(new ItemStack(d.Id, 2, 90_000), 1000)}"));
            texts.Add(($"Herkunft und Nutzen {d.Key}", string.Join("\n", ItemCatalog.Source(d.Id), string.Join("\n", ItemCatalog.OtherUses(d.Id)))));
        }
        foreach (var b in BlockRegistry.All)
            if (b is not null) texts.Add(($"Block {b.Key}", MarkRules.OfBlock(b.Id) is { } look ? $"{b.Name}\n{look.Name}\n{look.Icon} {look.Rgb}" : b.Name));
        foreach (var p in ItemCatalog.Processes()) texts.Add(("Vorgang", p.ToString()));
        texts.Add(("Vorratsliste", string.Join("\n", Cooking.PantryNames)));
        foreach (var m in Mushrooms.All)
        {
            foreach (var kind in Enum.GetValues<MealKind>())
            {
                if (kind is not (MealKind.Soup or MealKind.VegetableStew or MealKind.MeatStew or MealKind.ScrambledEggs)) continue;
                int mix = Cooking.Mix([m.Id, ItemIds.Carrot, Mushrooms.All[(m.Index + 7) % Mushrooms.All.Count].Id]);
                foreach (ushort id in new[] { Cooking.BowlMeal(kind), Cooking.PotMeal(kind) })
                {
                    var meal = new ItemStack(id, 1, 0, mix);
                    var food = Cooking.NourishmentOf(meal);
                    texts.Add(($"{kind} mit {m.Key}", $"{Cooking.DishName(meal)}\n{ItemRegistry.Describe(meal)}\n{ItemRegistry.Describe(Cooking.EatFrom(meal, 100).Bowl)}\n{food.Satiety}|{string.Join(",", food.Groups)}"));
                }
            }
            ItemStack open = SpawnItems.Fill(new(ItemIds.Crock, 1), new(m.Id, 1), out _)!.Value, closed = SpawnItems.Seal(open);
            var farmed = new List<string> { ItemRegistry.Describe(SpawnItems.Of(m, 2)), ItemRegistry.Describe(open), ItemRegistry.Describe(closed), ItemRegistry.Describe(SpawnItems.Grow(closed, ShroomFarm.CrockMinutes)), ShroomFarm.Where(m) };
            foreach (ushort bag in new ushort[] { ItemIds.GrowBag, ItemIds.GrowBag + 1 })
            {
                farmed.Add($"{ItemRegistry.Describe(GrowBags.Plant(bag, m))}\n{GrowBags.WhyNot(bag, m)}");
                farmed.Add(ItemRegistry.Describe(GrowBags.Grow(GrowBags.Water(GrowBags.Plant(bag, m), 1), 60 * 24 * 4, 18, true, 0.5)));
            }
            foreach (ushort host in new[] { BlockIds.ShroomBox, BlockIds.NotchedLog0 }) // Brut eingelegt, aber noch nicht zugedeckt
            {
                var shown = new ItemStack[ShroomBeds.BoxSlots];
                shown[host == BlockIds.ShroomBox ? ShroomBeds.BoxSpawn : ShroomLogs.SpawnSlot] = SpawnItems.Of(m, 1);
                string filling = ShroomFarm.Filling(host, shown, null);
                Assert.True(filling.StartsWith(m.Name + ", noch"), $"{host}: {filling}");
                farmed.Add(filling);
            }
            foreach (var stage in Enum.GetValues<ShroomStage>()) farmed.Add(ShroomFarm.Text(new ShroomInfo(m.Id, stage, 3, ShroomStop.Dry | ShroomStop.Cold, 2, 4)));
            texts.Add(($"Zucht von {m.Key}", string.Join("\n", farmed)));
            texts.Add(($"Topf mit {m.Key}", Cooking.Evaluate([new(m.Id, 2), new(m.Id, 2), new(ItemIds.Carrot, 2)]).ToString()!));
        }
        return texts;
    }

    /// <summary>Ersetzt jeden Pilznamen dieser Welt durch die Nummer seiner Art: Zwei Welten sagen dasselbe, wenn danach dasselbe dasteht.</summary>
    private static string WithoutNames(string text, ShroomLore lore, GameLanguage language)
    {
        var names = new List<(string Name, int Kind)>();
        using (ShroomLore.Enter(lore))
            foreach (var m in Mushrooms.All) names.AddRange([(Said(m.Name, language), m.Index), (Said(m.With, language), m.Index)]);
        // Im Englischen stehen Namen mitten im Satz klein, und „a“ oder „an“ richtet sich nach ihnen
        var letters = language == GameLanguage.English ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        foreach (var (name, kind) in names.Distinct().OrderByDescending(n => n.Name.Length)) text = text.Replace(name, $"‹{kind}›", letters);
        return language == GameLanguage.English ? text.Replace("an ‹", "a ‹").Replace("An ‹", "A ‹") : text;
    }

    private static string Difference(string a, string b)
    {
        string[] x = a.Split('\n'), y = b.Split('\n');
        for (int i = 0; i < Math.Max(x.Length, y.Length); i++)
            if (x.ElementAtOrDefault(i) != y.ElementAtOrDefault(i)) return $"„{x.ElementAtOrDefault(i)}“ gegen „{y.ElementAtOrDefault(i)}“";
        return "";
    }

    /// <summary>
    /// Dieselbe Art, einmal harmlos und einmal tödlich: Solange man sie nicht gegessen hat, steht in beiden Welten überall dasselbe, nur ihr Name ist ein anderer. Das findet auch
    /// jeden Text, der eine Art beim festen Namen nennt, und jeden, der aus der vorigen Welt stehen geblieben ist.
    /// </summary>
    [Test]
    public static void UnknownKindsReadTheSameInEveryWorld()
    {
        long[] worlds = [11, 12, 13];
        foreach (var language in BothLanguages) SameInEveryWorld(worlds, language);
    }

    private static void SameInEveryWorld(long[] worlds, GameLanguage language)
    {
        var first = AllTexts(Unknown(worlds[0]), language);
        Assert.True(first.Count > 5000 && Mushrooms.All.All(m => worlds.Select(w => ShroomLore.Of(w).Effect(m)!.Value.Toxic).Any()), $"{first.Count} Texte");
        Assert.True(Mushrooms.All.Count(m => worlds.Select(w => ShroomLore.Of(w).Effect(m)!.Value.Toxic).Distinct().Count() == 2) > 15, "viele Arten sind in einer Welt giftig und in einer anderen nicht");
        var wrong = new List<string>();
        foreach (long world in worlds.Skip(1))
        {
            var other = AllTexts(Unknown(world), language);
            Assert.Equal(first.Count, other.Count, "gleich viele Texte");
            for (int i = 0; i < first.Count; i++)
            {
                string a = WithoutNames(first[i].Text, Unknown(worlds[0]), language), b = WithoutNames(other[i].Text, Unknown(world), language);
                if (first[i].Where != other[i].Where || a != b) wrong.Add($"{first[i].Where} / {other[i].Where}: {Difference(a, b)}");
            }
        }
        Assert.True(wrong.Count == 0, $"{language}: {wrong.Count} Texte verraten etwas oder nennen eine Art beim falschen Namen: {string.Join("; ", wrong.Take(12))}");
    }

    /// <summary>Und umgekehrt: Wer eine Art kennt, liest es überall, wo ihre Wirkung hingehört, und nur bei ihr.</summary>
    [Test]
    public static void KnownKindsSayWhatTheyDo()
    {
        var truth = ShroomLore.Of(11);
        var before = AllTexts(truth.Blind).ToArray();
        foreach (var m in new[] { Mushrooms.All.First(m => truth.Effect(m) is { Toxic: true }), Mushrooms.All.First(m => truth.Effect(m) == default(ShroomEffect)) })
        {
            var after = AllTexts(truth.Seen(new HashSet<int> { m.Index }));
            var changed = Enumerable.Range(0, before.Length).Where(i => before[i].Text != after[i].Text).Select(i => before[i].Where).ToList();
            foreach (string where in new[] { $"Lexikon {Lexicon.ItemPageId(m.Id)}", "Lexikon guide:pilze", $"Gegenstand {m.Key}" }) Assert.True(changed.Contains(where), $"{m.Key}: {where} nennt jetzt die Wirkung");
            string own = m.Key;
            var strange = changed.Where(w => !w.Contains(own) && w != "Lexikon guide:pilze" && w != $"Lexikon {Lexicon.ItemPageId(m.Id)}").ToList();
            Assert.True(strange.Count == 0, $"{m.Key}: sonst ändert sich nichts, aber {string.Join(", ", strange.Take(8))}");
        }
    }

    [Test]
    public static void SearchFindsTheNameOfThisWorldAndGivesNothingAway()
    {
        foreach (var language in BothLanguages)
        {
            Lang.Use(language);
            try { SearchGivesNothingAway(language); }
            finally { Lang.Use(GameLanguage.German); }
        }
    }

    private static void SearchGivesNothingAway(GameLanguage language)
    {
        string[] telling = language == GameLanguage.English ? ["poison", "poisonous", "toxic", "deadly", "intoxicating", "edible", "harmless", "effect", "unknown", "health"]
            : ["giftig", "Gift", "tödlich", "berauscht", "Rausch", "essbar", "harmlos", "Wirkung", "unbekannt", "Leben"];
        List<string>? found = null;
        foreach (long world in new long[] { 21, 22 })
        {
            using var here = ShroomLore.Enter(Unknown(world));
            foreach (var m in Mushrooms.All)
            {
                string name = Said(m.Name, language);
                Assert.Equal(Lexicon.ItemPageId(m.Id), Lexicon.Search(name)[0].Id, $"{name}: das Lexikon findet die Art, die hier so heißt");
                Assert.True(ItemCatalog.Find(name).Any(d => d.Id == m.Id) && (language == GameLanguage.English ? ItemRegistry.Find(name.Replace(' ', '_'), true) : ItemRegistry.Find(name))?.Id == m.Id, $"{name}: die Rezeptsuche und /gib auch");
                var byKey = ItemCatalog.Find(m.Key).ToList();
                Assert.True(byKey.All(d => d.Id != m.Id || Said(d.Name, language).Contains(m.Key, StringComparison.OrdinalIgnoreCase)), $"{m.Key}: Das Kennwort führt nicht zu seiner Art");
                Assert.True(Lexicon.Search(m.Key).All(p => p.Id != Lexicon.ItemPageId(m.Id) || Said(p.Title, language).Contains(m.Key.Replace('_', ' '), StringComparison.OrdinalIgnoreCase)), $"{m.Key}: auch im Lexikon nicht");
            }
            var now = telling.SelectMany(w => Lexicon.Search(w).Where(p => !Said(p.Title, language).Replace('ä', 'a').Contains(w, StringComparison.OrdinalIgnoreCase)).Select(p => $"{w}: {p.Id}")).ToList();
            if (found is null) found = now;
            else Assert.True(found.SequenceEqual(now), "Wer nach Gift sucht, findet in jeder Welt dasselbe");
            foreach (string word in telling)
            {
                var pages = Lexicon.Search(word).Select(p => p.Id).ToHashSet();
                // „Gift“ trifft den Gifthäubling und „Rausch“ den Träuschling: Das sind ihre Namen, und die sagen nichts
                var split = Mushrooms.All.Where(m => !Said(m.Name, language).Replace('ä', 'a').Contains(word, StringComparison.OrdinalIgnoreCase)).GroupBy(m => pages.Contains(Lexicon.ItemPageId(m.Id))).ToList();
                Assert.True(split.Count == 1, $"„{word}“ findet alle Pilze oder keinen, nicht nur {string.Join(", ", split.MinBy(g => g.Count())!.Select(m => m.Name))}");
            }
        }
    }

    /// <summary>Alle klingen, halten und nähren gleich: Auch daran erkennt man nichts.</summary>
    [Test]
    public static void AllKindsSoundLastAndFeedAlike()
    {
        Assert.Equal(1, Mushrooms.All.Select(m => (Core.Audio.HandlingNoise.Of(m.Id), Core.Audio.Sounds.Ground(m.Id), Farming.Perish(m.Id), ItemRegistry.Get(m.Id).Food, ItemRegistry.MaxStack(m.Id),
            ItemCategories.Of(m.Id), BlockRegistry.Get(m.Id).Hardness, Cooking.Value(m.Id)!.Satiety)).Distinct().Count(), "ein Klang, eine Frist, eine Sättigung für alle");
    }

    /// <summary>
    /// Was satt macht und nährt, steht schon vor dem ersten Bissen da und ist für alle gleich: roh, in jeder Mahlzeit, angebissen und auf dem Brot, in jeder Welt und auch für den, der die
    /// Wirkung kennt. Sonst wäre der giftige daran zu erkennen.
    /// </summary>
    [Test]
    public static void ToxicKindsFeedLikeEdibleOnes()
    {
        ItemStack Bread(int mix)
        {
            var plate = new ItemStack[9];
            plate[Sandwiches.BaseSlot] = new(ItemIds.BreadSlice, 1);
            plate[Sandwiches.FirstTopping] = new(Cooking.BowlMeal(MealKind.ScrambledEggs), 1, 0, mix);
            return Sandwiches.Compose(plate).Food;
        }
        string Food(Mushroom m)
        {
            var parts = new List<ItemStack> { new(m.Id, 1), Bread(Cooking.Mix([ItemIds.Egg, ItemIds.Egg, m.Id])) };
            foreach (var kind in new[] { MealKind.Soup, MealKind.VegetableStew, MealKind.MeatStew, MealKind.ScrambledEggs })
            {
                int mix = Cooking.Mix([m.Id, m.Id, kind == MealKind.ScrambledEggs ? ItemIds.Egg : ItemIds.Carrot]);
                var bowl = new ItemStack(Cooking.BowlMeal(kind), 1, 0, mix);
                parts.AddRange([bowl, Cooking.EatFrom(bowl, 100).Bowl, new(Cooking.PotMeal(kind), 1, 0, mix)]);
            }
            var pot = Cooking.Evaluate([new(m.Id, 2), new(m.Id, 2), new(ItemIds.Carrot, 2)]);
            return $"{ItemRegistry.Get(m.Id).Food}, im Topf {Cooking.Value(m.Id)}, {pot.Meal} × {pot.Servings}: "
                   + string.Join(" | ", parts.Select(p => Cooking.NourishmentOf(p)).Select(n => $"{n.Satiety:R} {string.Join(" ", n.Groups.Select(g => g.ToString("R")))}"));
        }
        var all = new HashSet<string>();
        foreach (long world in new long[] { 31, 32, 33 })
            foreach (var lore in new[] { ShroomLore.Of(world), Unknown(world) })
            {
                using var here = ShroomLore.Enter(lore);
                all.UnionWith(Mushrooms.All.Select(Food));
            }
        Assert.True(all.Count == 1, $"{all.Count} verschiedene Nährwerte: {string.Join(" gegen ", all.Take(2))}");
        Assert.True(!all.Single().Split(": ")[1].Split(" | ").Any(p => p.StartsWith("0 ")), $"jede Speise macht satt: {all.Single()}");
    }

    /// <summary>Die Wege, die keinen eigenen Text haben: Reihenfolge und Treffer in der Liste der Gegenstände und die Rezepte, in denen eine Art vorkommt.</summary>
    [Test]
    public static void ListAndRecipesTreatAllKindsAlike()
    {
        ushort[] order = [.. ItemCatalog.Listed.Select(d => d.Id)];
        foreach (long world in new long[] { 41, 42, 43 })
            foreach (var lore in new[] { Unknown(world), ShroomLore.Of(world) })
            {
                using var here = ShroomLore.Enter(lore);
                Assert.True(ItemCatalog.Find("").Select(d => d.Id).SequenceEqual(order), $"{world}: Die Liste steht in jeder Welt in derselben Reihenfolge");
                foreach (string search in new[] { "pilz", "ling", "er", "röhr", "a", "gift", "wirkung", "unbekannt" })
                {
                    var hits = ItemCatalog.Find(search).Select(d => d.Id).Where(Mushrooms.Is).ToList();
                    var expected = order.Where(id => Mushrooms.Of(id) is { } m && lore.Name(m).Contains(search, StringComparison.OrdinalIgnoreCase)).ToList();
                    Assert.True(hits.SequenceEqual(expected), $"{world}, „{search}“: genau die Arten, die so heißen, in der Reihenfolge der Liste");
                }
            }
        string Uses(Mushroom m) => $"{string.Join(",", ItemCatalog.RecipesFor(m.Id).Select(r => r.Id))}|{string.Join(",", ItemCatalog.RecipesUsing(m.Id).Select(r => r.Id))}|{ItemCatalog.ProcessesFor(m.Id).Count()}|"
            + ItemCatalog.Processes().Count(p => p.ToString().Contains($" {m.Id},"));
        var uses = Mushrooms.All.GroupBy(Uses).ToList();
        Assert.True(uses.Count == 1, $"alle stehen in denselben Rezepten, nicht {string.Join("; ", uses.Select(g => $"{g.Key}: {string.Join(" ", g.Take(5).Select(m => m.Key))}"))}");
    }

    /// <summary>
    /// Der Topf auf dem Feuer sagt voraus, was herauskommt, und die Todesmeldung liest auch, wer nie einen Pilz gegessen hat. Beides kommt vom Server, der die Wahrheit kennt.
    /// </summary>
    [Test]
    public static void PotAndDeathNoticeSayNothingAboutTheKind()
    {
        using var rig = new LampTests.Rig();
        var truth = rig.Server.ShroomsForTest;
        using var ben = GameClient.Connect("127.0.0.1", rig.Server.Port, "Ben", TimeSpan.FromSeconds(10));
        List<string> read = [], died = [];
        void Both()
        {
            rig.Client.Poll(e => { if (e is ClientEvent.Died d) died.Add(d.Text); });
            ben.Poll(e => { if (e is ClientEvent.Chat c) read.Add(c.Text); });
        }
        var toxic = Mushrooms.All.Where(m => truth.Effect(m) is { Harm: > 5 }).Take(2).ToArray();
        var plain = Mushrooms.All.First(m => truth.Effect(m) == default(ShroomEffect));

        var fire = rig.At(2);
        rig.Build((fire, BlockIds.Campfire));
        rig.Stand();
        rig.Server.PutInContainerForTest(fire, ContainerRules.InputSlot, new ItemStack(ItemIds.CookingPot, 1));
        rig.Server.PutInContainerForTest(fire, Casting.ContentFirst + 1, new ItemStack(ItemIds.Carrot, 2));
        var said = new List<string>();
        foreach (var m in toxic.Append(plain))
        {
            rig.Server.PutInContainerForTest(fire, Casting.ContentFirst, new ItemStack(m.Id, 2));
            rig.Client.UseBlock(fire);
            Assert.Eventually(() => rig.Client.Container is { } c && c.Slots[Casting.ContentFirst].Id == m.Id && c.Info.Contains('×'), Both, $"{truth.Name(m)}: Der Topf sagt, was er kocht, nicht „{rig.Client.Container?.Info}“");
            foreach (var language in BothLanguages) said.Add($"{language}: {WithoutNames(Said(rig.Client.Container!.Info, language), truth, language).Replace($"‹{m.Index}›", "‹›")}");
            rig.Client.CloseInventory();
            Assert.Eventually(() => rig.Client.Container is null, Both, "wieder zu");
        }
        Assert.True(said.Distinct().Count() == BothLanguages.Length, $"giftig oder nicht, der Topf sagt dasselbe: {string.Join(" / ", said)}");

        foreach (var m in toxic)
        {
            int before = died.Count;
            rig.Server.SetHealthForTest("Anna", 2);
            ShroomLoreTests.Eat(rig, new ItemStack(m.Id, 1));
            Assert.Eventually(() => died.Count > before && read.Count(t => t.Contains("gestorben")) > before, Both, $"{truth.Name(m)} bringt sie um", 20_000);
            rig.Client.Respawn();
            Assert.Eventually(() => rig.Client.Stats is { Health: > 0 }, Both, "wieder auf den Beinen");
        }
        Assert.True(died.Distinct().Count() == 1 && read.Contains(died[0]), $"Es heißt jedes Mal gleich, bei ihr und bei Ben: {string.Join(" / ", died.Concat(read))}");
        Assert.True(read.Concat(died).All(t => !Mushrooms.All.Any(m => t.Contains(truth.Name(m)) || t.Contains(m.Key))), $"und nennt keine Art: {string.Join(" / ", read)}");
        Assert.Equal(0, ben.Shrooms.Known.Count(), "Ben weiß danach nicht mehr als vorher");
    }

    /// <summary>Namen werden beim Zeichnen ständig gelesen: Die Abfrage legt nichts an, bei Pilzen so wenig wie bei allem anderen.</summary>
    [Test]
    public static void ReadingANameCostsNothing()
    {
        using var here = ShroomLore.Enter(Unknown(5));
        ItemDef[] items = [.. ItemRegistry.All];
        BlockDef[] blocks = [.. BlockRegistry.All.Where(b => b is not null)!];
        long Read(int rounds)
        {
            long letters = 0;
            for (int i = 0; i < rounds; i++)
            {
                foreach (var d in items) letters += d.Name.Length;
                foreach (var b in blocks) letters += b.Name.Length;
            }
            return letters;
        }
        Read(3);
        long before = GC.GetAllocatedBytesForCurrentThread();
        long read = Read(20);
        long made = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.True(read > 0 && made == 0, $"{made} Byte angelegt");
    }

    /// <summary>Was der Server schreibt, nennt die Pilze dieser Welt und sagt auch dem nichts über die Wirkung, der danach fragt.</summary>
    [Test]
    public static void ServerTextsUseTheNamesOfThisWorld()
    {
        using var rig = new LampTests.Rig();
        var truth = rig.Server.ShroomsForTest;
        foreach (var m in new[] { Mushrooms.All.First(m => truth.Effect(m) is { Harm: > 5 }), Mushrooms.All.First(m => truth.Effect(m) == default(ShroomEffect)) })
        {
            string name = truth.Name(m);
            rig.Chats.Clear();
            rig.Client.SendChat($"/gib {name} 3");
            Assert.Eventually(() => rig.Total(m.Id) == 3, rig.Pump, $"{name}: /gib versteht den Namen, den sie hier hat");
            string reply = rig.Server.RunCommand($"gib {m.Key} 2 Anna"); // Konsole des Servers
            Assert.Eventually(() => rig.Total(m.Id) == 5, rig.Pump, $"{m.Key}: auch das Kennwort");
            foreach (string text in rig.Chats.Append(reply))
                Assert.True(!text.Contains("giftig") && !text.Contains("Wirkung") && !text.Contains(m.Key) && !System.Text.RegularExpressions.Regex.IsMatch(text, @"\bPilz\b"), $"{name}: {text}");
            Assert.True(rig.Chats.Append(reply).Any(t => t.Contains(name)), $"{name} steht in der Antwort: {string.Join(" | ", rig.Chats.Append(reply))}");
        }
    }

    // ---------------- im Quelltext ----------------

    private static IEnumerable<(string File, string Text)> Sources(string part)
    {
        string root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "Selfcraft.csproj"))) root = Path.GetDirectoryName(root) ?? throw new Exception("Der Quelltext fehlt neben den Tests");
        return Directory.EnumerateFiles(Path.Combine(root, part), "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .Select(f => (Path.GetFileName(f), File.ReadAllText(f)));
    }

    /// <summary>
    /// Schreibt ein neuer Nebenfaden im Server Texte, heißen die Pilze darin nur „Pilz“. Wer hier eine Datei dazuschreibt, hat nachgesehen: Entweder nennt der Faden keine
    /// Gegenstände, oder er betritt zuerst die Welt (<see cref="ShroomLore.Enter"/>).
    /// </summary>
    [Test]
    public static void ServerThreadsThatWriteTextsKnowTheWorld()
    {
        string[] looked = ["FarDesk.cs", "GameServer.ClimateMap.cs", "GameServer.FarBuilt.cs", "GameServer.StartPlaces.cs", "GameServer.cs", "ServerWorld.cs", "WorldStorage.Safe.cs"]; // Safe: schreibt nur fertige Bytes und Dateinamen
        string[] starts = ["new Thread(", "Task.Run(", "QueueUserWorkItem(", "Task.Factory", "Parallel."];
        var found = Sources(Path.Combine("src", "Selfcraft.Core", "Server")).Where(f => starts.Any(f.Text.Contains)).Select(f => f.File).Order(StringComparer.Ordinal);
        Assert.Equal(string.Join(" ", looked), string.Join(" ", found), "Dateien im Server, die eigene Fäden starten");
    }

    /// <summary>Name und Wirkung aus der Tabelle sind nur zum Mischen da, und die ganze Wahrheit hat nur der Server.</summary>
    [Test]
    public static void OnlyTheMixReadsTheTable()
    {
        foreach (var (file, text) in Sources("src").Concat(Sources("game")))
        {
            if (file is not ("Mushrooms.cs" or "ShroomLore.cs")) Assert.True(!text.Contains("TableEffect"), $"{file}: liest die Wirkung aus der Tabelle");
            if (file is not ("Mushrooms.cs" or "ShroomLore.cs" or "Blocks.cs" or "BodyIcons.cs")) Assert.True(!text.Contains("TableName"), $"{file}: liest den Namen aus der Tabelle");
            if (file is not ("ShroomLore.cs" or "GameServer.ShroomLore.cs")) Assert.True(!text.Contains("ShroomLore.Of("), $"{file}: rechnet die ganze Wahrheit aus");
            if (file is not "GameServer.ShroomLore.cs" && !file.StartsWith("Probe.")) Assert.True(!text.Contains("ShroomsForTest"), $"{file}: fragt die Wahrheit für Tests");
        }
    }
}

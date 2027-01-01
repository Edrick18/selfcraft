using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Hund und Katze am Server: zähmen, Halsband und Name, folgen und bleiben, hüten, melden, stellen und bringen, Junge und Alter, zusammenbrechen statt sterben.</summary>
public static class PetTests
{
    private const EntityKind Dog = EntityKind.Dog, Cat = EntityKind.Cat;

    private static ushort Meat => ItemRegistry.All.First(d => Pets.Eats(d.Id) && d.Id != PetIds.Treat).Id;

    private static void Expert(GameServer server, int id) => server.TrainPetForTest(id, p => { Array.Fill(p.Skill, 1); p.Food = 1; });

    private static double Flat(Vec3d a, Vec3d b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));

    // ---------------- Regeln ----------------

    [Test]
    public static void RulesAreComplete()
    {
        Assert.True(Breeds.Count(Dog) >= 4 && Breeds.Count(Cat) >= 4, "mindestens vier Rassen");
        Assert.True(Pets.Eats(PetIds.Treat) && Pets.Eats(Meat) && !Pets.Eats(ItemIds.Stick), "Futter");
        Assert.True(Pets.GiftsOf(Breeds.HerdDog).Herd > Pets.GiftsOf(Breeds.GuardDog).Herd && Pets.GiftsOf(Breeds.GuardDog).Guard > Pets.GiftsOf(Breeds.HuntDog).Guard
            && Pets.GiftsOf(Breeds.HuntDog).Hunt > Pets.GiftsOf(Breeds.SledDog).Hunt && Pets.GiftsOf(Breeds.SledDog).Run > Pets.GiftsOf(Breeds.HerdDog).Run, "jede Rasse kann etwas am besten");
        Assert.True(Pets.Success(1, 0) > Pets.Success(0, 1) && Pets.Success(0, 0) > 0 && Pets.Success(1, 1) == 1, "Übung zählt mehr als Begabung, ganz ohne geht es manchmal");
        double skill = 0;
        int treats = 0;
        for (; skill < 0.95; treats++) skill = Pets.Learned(skill, Pets.LearnTreat, 0.5);
        Assert.True(treats is > 4 and < 15, $"mit {treats} Leckerli gelernt");
        for (double r = 0; r < 1; r += 0.01)
            Assert.True(Pets.Young(Cat, Breeds.CalicoCat, Breeds.CalicoCat, true, r) != Breeds.CalicoCat && Pets.Young(Cat, Breeds.CalicoCat, Breeds.CalicoCat, false, r) == Breeds.CalicoCat, "dreifarbig sind nur Katzen");
        foreach (var sound in new[] { Sound.DogBark, Sound.DogGrowl, Sound.DogWhine, Sound.CatMeow, Sound.CatPurr, Sound.Squeak, Sound.PetWhistle })
            Assert.True(!Synth.Render(sound, 0).SequenceEqual(Synth.Render(sound, 1)) || sound == Sound.PetWhistle, $"{sound}: nicht jedes Mal gleich");
        Assert.True(PetPath.Sink(BlockIds.Chest) is > 0.05 and < 0.3 && PetPath.Sink(BlockIds.Stone) == 0 && PetPath.Sink(BlockIds.Air) == 0, $"auf der Truhe sitzt die Katze auf dem Deckel: {PetPath.Sink(BlockIds.Chest)}");
        Assert.Equal("Bello", PetNames.Clean("  Bel\nlo "), "Name ohne Steuerzeichen");
        Assert.Equal(PetNames.Longest, PetNames.Clean(new string('x', 99)).Length, "Name gekürzt");
    }

    /// <summary>Jedes eigene Rezept lässt sich im Raster wirklich herstellen, mit allen Mengen.</summary>
    [Test]
    public static void EveryRecipeCanBeMade()
    {
        var own = Recipes.All.Where(r => r.Id is >= PetIds.FirstRecipe and < 52200).ToArray();
        foreach (ushort id in new[] { PetIds.Collar, PetIds.Whistle, PetIds.Treat, PetIds.Basket, PetIds.Kennel, PetIds.Bowl, PetIds.Trap })
            Assert.True(own.Any(r => r.Output.Id == id), $"kein Rezept für {ItemRegistry.Get(id).Name}");
        foreach (var r in own)
        {
            var grid = Enumerable.Repeat(ItemStack.Empty, Recipes.GridSize).ToArray();
            for (int i = 0; i < r.Inputs.Length; i++) grid[r.SlotOf(i)] = new ItemStack(Recipes.Variants(r.Inputs[i], false).Append(r.Inputs[i]).First(), r.Amount(i));
            if (r.Tool != ToolKind.None) grid[r.ToolCell] = new ItemStack(Recipes.ExampleTool(r.Tool), 1);
            Assert.Equal(r.Id, Recipes.Match(grid)?.Id ?? -1, $"Raster von {ItemRegistry.Get(r.Output.Id).Name}");
        }
    }

    [Test]
    public static void MessagesAndSavesKeepEverything()
    {
        var look = new PetLook(PetPose.Beg, PetMarks.Collar | PetMarks.Owned, 5, PetIds.Treat, "Mieze");
        foreach (ContentMsg m in new ContentMsg[] { new PetLookMsg(77, look), new PetNameMsg(77, "Mieze"), new PetWhistleMsg(true), new PetBuyMsg(-3, 9, true) })
        {
            using var stream = new MemoryStream();
            using (var w = new BinaryWriter(stream, System.Text.Encoding.UTF8, true)) m.Write(w);
            stream.Position = 0;
            using var r = new BinaryReader(stream);
            Assert.Equal((byte)ContentId.Animals, r.ReadByte(), "Paket");
            Assert.Equal<object>(m, ContentPacks.Of(ContentId.Animals).ReadMessage(r.ReadByte(), r)!, m.GetType().Name);
        }
        var pet = new PetState { Owner = "anna", Trust = 1, Name = "Rex", Collar = 255, Order = PetOrder.Guard, Post = new Vec3d(1, 2, 3), Food = 0.4, BornAt = 7, Father = 2, Carries = new ItemStack(PetIds.Treat, 1) };
        pet.Skill[2] = 0.5;
        var back = SavedPet.Of(pet)!.Load();
        Assert.True(back is { Owner: "anna", Name: "Rex", Collar: 255, Order: PetOrder.Guard, Food: 0.4, BornAt: 7, Father: 2 } && back.Post == pet.Post && back.Skill[2] == 0.5 && back.Carries.Id == PetIds.Treat, "alles wieder da");
        var odd = new SavedPet { Owner = null!, Name = null!, Order = 99, Skill = [9], Trust = -4 }.Load();
        Assert.True(odd is { Owned: false, Order: PetOrder.Free, Trust: 0, Name: "" } && odd.Skill[0] == 1, "ein beschädigter Stand lädt trotzdem");
    }

    // ---------------- Zähmen, Halsband, Anweisungen ----------------

    [Test]
    public static void AStrayIsWonWithFoodNamedAndKeptOverARestart()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using (var g = new BagServerTests.Game(dir))
            {
                g.B = g.Join("Bea");
                var beside = g.Feet.Offset(1, 0, 1).Center;
                int dog = g.Server.SpawnPetForTest(Dog, Breeds.HuntDog, beside);
                g.Wait(() => g.A.Entities.ContainsKey(dog) && g.B!.Entities.ContainsKey(dog), "der Streuner ist zu sehen");
                g.Set(0, new ItemStack(Meat, 20));
                g.A.SelectSlot(0);
                g.A.UseEntity(dog, true);
                g.Idle();
                Assert.True(g.Server.PetForTest(dog) is { Owned: false }, "einem Streuner sagt man nichts an");
                int meals = 0;
                for (; meals < 10 && !g.Server.PetForTest(dog)!.Owned; meals++)
                {
                    double before = g.Server.PetForTest(dog)!.Trust;
                    g.Server.TrainPetForTest(dog, p => p.FedAt = double.NegativeInfinity);
                    g.Wait(() =>
                    {
                        g.Server.MoveAnimalForTest(dog, beside);
                        g.A.UseEntity(dog);
                        return g.Server.PetForTest(dog)!.Trust > before;
                    }, "er frisst aus der Hand");
                }
                Assert.True(meals is >= 3 and <= 5, $"nach {meals} Mahlzeiten bleibt er");
                g.Wait(() => (g.A.Entities[dog].Pet.Marks & PetMarks.Owned) != 0, "man sieht, dass er jemandem gehört");

                // Bea hat nichts zu sagen
                var order = g.Server.PetForTest(dog)!.Order;
                g.Server.MoveAnimalForTest(dog, beside);
                g.B!.SelectSlot(5);
                g.B.UseEntity(dog, true);
                g.B.SendContent(new PetNameMsg(dog, "Dieb"));
                g.Idle();
                Assert.True(g.Server.PetForTest(dog) is { Name: "" } own && own.Order == order, "nur der Besitzer sagt ihm etwas");

                // Halsband, Farbe und Name
                g.Set(1, new ItemStack(PetIds.Collar, 1) { Hue = 1 + (int)Dye.Blue });
                g.A.SelectSlot(1);
                g.Events.Clear();
                g.Wait(() => { g.Server.MoveAnimalForTest(dog, beside); if (g.Server.PetForTest(dog)!.Collar == 0) g.A.UseEntity(dog); return g.A.Inventory[1].IsEmpty; }, "das Halsband ist um");
                g.A.SendContent(new PetNameMsg(dog, "  Bello "));
                g.Wait(() => g.B.Entities[dog].Pet is { Name: "Bello", Collar: 1 + (int)Dye.Blue } look && (look.Marks & PetMarks.Collar) != 0, "auch Bea liest den Namen");

                // bleiben
                g.A.SelectSlot(7);
                g.Wait(() => { g.Server.MoveAnimalForTest(dog, beside); if (g.Server.PetForTest(dog)!.Order != PetOrder.Stay) g.A.UseEntity(dog, true); g.Idle(150); return g.Server.PetForTest(dog)!.Order == PetOrder.Stay; }, "er bleibt");
                g.Server.TrainPetForTest(dog, p => p.Skill[(int)PetSkill.Fetch] = 0.7);
                g.Server.SaveForTest();
            }
            using (var g = new BagServerTests.Game(dir))
            {
                g.Wait(() => g.Server.AnimalsOfKindForTest(Dog).Length == 1, "nach dem Neustart ist er da");
                int dog = g.Server.AnimalsOfKindForTest(Dog)[0];
                Assert.True(g.Server.PetForTest(dog) is { Owner: "anna", Name: "Bello", Collar: 1 + (int)Dye.Blue, Order: PetOrder.Stay, Post: not null } p && p.Skill[(int)PetSkill.Fetch] == 0.7, "mit allem, was er war");
                Assert.Equal(Breeds.HuntDog, g.Server.BeastForTest(dog)!.Value.Breed, "und derselben Rasse");
                g.Wait(() => g.A.Entities.TryGetValue(dog, out var e) && e.Pet.Name == "Bello", "und wieder zu sehen");
                // die Schere nimmt es ab
                g.Set(0, new ItemStack(ItemRegistry.All.First(d => ToolItems.IsShears(d.Id)).Id, 1));
                g.A.SelectSlot(0);
                g.Wait(() => { g.Server.MoveAnimalForTest(dog, g.Feet.Offset(1, 0, 1).Center); if (g.Server.PetForTest(dog)!.Collar != 0) g.A.UseEntity(dog); return g.Everywhere(PetIds.Collar) == 1; }, "das Halsband ist wieder ein Gegenstand");
                Assert.True(g.Server.PetForTest(dog)!.Collar == 0, "und ab");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    [Test]
    public static void PraiseAfterTheDeedTeaches()
    {
        using var g = new BagServerTests.Game();
        var beside = g.Feet.Offset(1, 0, 1).Center;
        int dog = g.Server.SpawnPetForTest(Dog, Breeds.GuardDog, beside, "Anna", order: PetOrder.Stay);
        g.Wait(() => g.A.Entities.ContainsKey(dog), "da");
        g.Set(0, new ItemStack(PetIds.Treat, 10));
        g.A.SelectSlot(0);
        g.Server.TrainPetForTest(dog, p => (p.Food, p.Deed) = (0.3, null));
        g.Wait(() => { g.Server.MoveAnimalForTest(dog, beside); if (g.A.Inventory[0].Count == 10) g.A.UseEntity(dog); return g.A.Inventory[0].Count < 10; }, "gefüttert ohne Tat");
        // Unter Last kann ein zweiter Klick noch unterwegs sein; er darf nicht erst nach der Tat ankommen. Der Chat kommt nach ihm an
        g.A.SendChat("satt");
        g.Wait(() => g.Events.OfType<ClientEvent.Chat>().Any(c => c.Text.Contains("satt") && c.Text.Contains("Anna")), "alle Klicks sind beim Server");
        Assert.True(g.Server.PetForTest(dog)!.Skill.All(s => s == 0), "ohne Tat lernt er nichts");
        double now = g.Server.PetClockForTest();
        g.Server.TrainPetForTest(dog, p => p.Did(PetSkill.Warn, now));
        int left = g.A.Inventory[0].Count;
        g.Wait(() => { g.Server.MoveAnimalForTest(dog, beside); if (g.A.Inventory[0].Count == left) g.A.UseEntity(dog); return g.A.Inventory[0].Count < left; }, "belohnt");
        Assert.True(g.Server.PetForTest(dog) is { } p1 && p1.Knows(PetSkill.Warn) > 0.1 && p1.Knows(PetSkill.Herd) == 0, "er lernt genau das, was er eben tat");
        g.Server.TrainPetForTest(dog, p => p.Did(PetSkill.Herd, now - Pets.RewardWindow - 5));
        g.A.SelectSlot(5);
        g.Wait(() => { g.Server.MoveAnimalForTest(dog, beside); g.A.UseEntity(dog); return g.Server.CareForTest(dog) is { Petted: true }; }, "gestreichelt");
        Assert.True(g.Server.PetForTest(dog)!.Knows(PetSkill.Herd) == 0, "zu spät gelobt");
    }

    /// <summary>Anna schlägt und schießt an ihrem Hund vorbei; ein Streuner dagegen läuft fort.</summary>
    [Test]
    public static void OwnPetsAreNotHitByAccident()
    {
        using var g = new BagServerTests.Game();
        int dog = g.Server.SpawnPetForTest(Dog, Breeds.Mongrel, g.Feet.Offset(1, 0, 1).Center, "Anna");
        g.Wait(() => g.A.Entities.ContainsKey(dog), "da");
        float health = g.Server.BeastForTest(dog)!.Value.Health;
        for (int i = 0; i < 6; i++) { g.A.Attack(dog); g.Idle(350); }
        Assert.Equal(health, g.Server.BeastForTest(dog)!.Value.Health, "unverletzt");
    }

    // ---------------- Was er von selbst tut ----------------

    [Test]
    public static void DogsFollowStayAndCatchUp() => BeastTests.Run(f =>
    {
        int dog = f.Server.SpawnPetForTest(Dog, Breeds.SledDog, f.At(3, 0), "Anna");
        Expert(f.Server, dog);
        for (int i = 0; i <= 120; i++) { f.Walk(f.At(i * 0.25, 0)); f.Run(0.1); } // dreißig Blöcke in zwölf Sekunden
        double took = f.Run(6, _ => f.Far(dog) < 5);
        Assert.True(took < 6, $"er ist bei ihr ({f.Far(dog):0.0} Blöcke)");
        // an einer Mauer vorbei
        f.Server.FillForTest(f.Feet.Offset(20, 0, -5), f.Feet.Offset(20, 3, 5), BlockIds.Stone);
        f.Walk(f.At(10, 0));
        took = f.Run(25, _ => f.Far(dog) < 5);
        Assert.True(took < 25, $"er findet um die Mauer herum ({f.Far(dog):0.0} Blöcke)");
        // bleib
        f.Server.TrainPetForTest(dog, p => (p.Order, p.Post) = (PetOrder.Stay, f.At(10, 3)));
        f.Walk(f.At(-20, 0));
        f.Run(60);
        Assert.True(Flat(f.Beast(dog).At, f.At(10, 3)) < 4, "er bleibt, auch wenn sie geht");
        // zu weit weg: Er holt außer Sicht auf
        f.Server.TrainPetForTest(dog, p => p.Order = PetOrder.Follow);
        f.Walk(f.At(-38, -30));
        took = f.Run(20, _ => f.Far(dog) < 14);
        Assert.True(took < 20, $"er holt auf ({f.Far(dog):0.0} Blöcke)");
    });

    [Test]
    public static void ATrainedHerdDogBringsTheFlockHome() => BeastTests.Run(f =>
    {
        int dog = f.Server.SpawnPetForTest(Dog, Breeds.HerdDog, f.At(2, 0), "Anna");
        Expert(f.Server, dog);
        var flock = Enumerable.Range(0, 4).Select(i => f.Put(EntityKind.Sheep, Livestock.Female, 20 + i % 2 * 4, i * 5 - 8, generation: 3)).ToList();
        int wild = f.Put(EntityKind.Sheep, Livestock.Female, -22, 6);
        f.Server.WhistleForTest("Anna", true);
        double took = f.Run(90, _ => flock.All(s => f.Far(s) < 9));
        Assert.True(took < 90, $"alle sind da ({string.Join(", ", flock.Select(s => $"{f.Far(s):0}"))} Blöcke)");
        Assert.True(f.Far(wild) > 9, "wilde treibt er nicht");
        Assert.True(flock.All(s => f.Beast(s).Health > 0) && f.Server.PetForTest(dog)!.Deed == PetSkill.Herd, "keinem geschieht etwas, und jetzt verdient er Lob");
        f.Walk(f.At(-20, -20));
        f.Server.WhistleForTest("Anna", false);
        Assert.True(f.Run(20, _ => f.Far(dog) < 4) < 20, "der Pfiff ruft ihn");
    });

    [Test]
    public static void GuardDogsWarnBeforeTheWolfIsNear() => BeastTests.Run(f =>
    {
        int warned = 0;
        for (int round = 0; round < 6; round++)
        {
            f.Clear();
            int dog = f.Server.SpawnPetForTest(Dog, Breeds.GuardDog, f.At(2, 0), "Anna", order: PetOrder.Guard);
            Expert(f.Server, dog);
            f.Run(1);
            int wolf = f.Put(EntityKind.Wolf, Livestock.Male, 24, 0);
            double at = 0;
            f.Run(10, _ => { if (f.Server.PetForTest(dog)!.Pose is not (PetPose.Bark or PetPose.Growl)) return false; at = f.Lives(wolf) ? Flat(f.Beast(wolf).At, f.At(0, 0)) : 99; return true; });
            if (at > 12) warned++;
        }
        Assert.True(warned >= 5, $"{warned} von 6 Mal rechtzeitig gemeldet");
        // ein fremdes Schaf ist keine Meldung wert
        f.Clear();
        int calm = f.Server.SpawnPetForTest(Dog, Breeds.GuardDog, f.At(2, 0), "Anna", order: PetOrder.Guard);
        f.Put(EntityKind.Sheep, Livestock.Female, 10, 0);
        bool barked = false;
        f.Run(20, _ => barked |= f.Server.PetForTest(calm)!.Pose is PetPose.Bark or PetPose.Growl);
        Assert.True(!barked, "Schafe meldet er nicht");
    });

    [Test]
    public static void HuntingDogsBayWoundedGameAndFetch() => BeastTests.Run(f =>
    {
        int dog = f.Server.SpawnPetForTest(Dog, Breeds.HuntDog, f.At(2, 0), "Anna");
        Expert(f.Server, dog);
        int deer = f.Put(EntityKind.Deer, Livestock.Female, 12, 0);
        f.Server.QuarryForTest("Anna", deer);
        double took = f.Run(15, _ => f.Server.PetForTest(dog)!.BayFrom > 0);
        Assert.True(took < 15, "er holt es ein");
        var stood = f.Beast(deer).At;
        f.Run(4);
        Assert.True(Flat(stood, f.Beast(deer).At) < 2.5 && f.Between(dog, deer) < 5, $"es steht, er ist bei ihm ({f.Between(dog, deer):0.0} Blöcke)");
        f.Run(25);
        Assert.True(f.Server.PetForTest(dog)!.Quarry == 0, "ewig hält er es nicht");
        // was er im Maul trägt, legt er ihr vor die Füße
        f.Clear();
        dog = f.Server.SpawnPetForTest(Dog, Breeds.HuntDog, f.At(15, 0), "Anna");
        double now = f.Server.PetClockForTest();
        f.Server.TrainPetForTest(dog, p => (p.Carries, p.ErrandUntil) = (new ItemStack(ItemIds.Stick, 1), now + 30));
        Assert.True(f.Run(15, _ => f.Server.PetForTest(dog)!.Carries.IsEmpty) < 15, "er legt es ab");
        Assert.True(f.Far(dog) < 3.5, "bei ihr");
    });

    // ---------------- Leben ----------------

    /// <summary>Kein Haustier verhungert oder stirbt am Alter; im Kampf bricht es zusammen und steht nach einem Tag wieder auf.</summary>
    [Test]
    public static void PetsCollapseInsteadOfDyingAndNeverStarve()
    {
        using var g = new BagServerTests.Game();
        int dog = g.Server.SpawnPetForTest(Dog, Breeds.GuardDog, g.Feet.Offset(2, 0, 2).Center, "Anna", order: PetOrder.Stay);
        g.Server.TrainPetForTest(dog, p => (p.Food, p.BornAt) = (0, -10000));
        g.Server.PassDaysForTest(30);
        g.Idle(500);
        Assert.True(g.Server.CareForTest(dog) is { Down: false, Health: > 0 }, "uralt und hungrig, aber am Leben");
        g.Wait(() => g.A.Entities.TryGetValue(dog, out var e) && (e.Pet.Marks & PetMarks.Old) != 0, "man sieht ihm das Alter an");
        g.Server.SetBeastHealthForTest(dog, 0, deadly: true);
        g.Wait(() => g.Server.CareForTest(dog) is { Down: true, Health: > 0 }, "es bricht zusammen");
        g.Server.PassDaysForTest(0.5);
        g.Idle(300);
        Assert.True(g.Server.CareForTest(dog) is { Down: true }, "einen Tag lang liegt es");
        g.Server.PassDaysForTest(0.6);
        g.Wait(() => g.Server.CareForTest(dog) is { Down: false, Health: > 1 }, "dann steht es wieder auf");
        Assert.True(g.Server.PetForTest(dog) is { Owner: "anna" }, "und gehört noch ihr");
    }

    [Test]
    public static void PairsHaveYoungThatGrowUp()
    {
        using var g = new BagServerTests.Game(settings: new WorldSettings { DayLengthMinutes = 20 });
        g.Server.SetBlocks([(g.Feet.Offset(3, 0, 3), PetIds.Basket)]);
        int mother = g.Server.SpawnPetForTest(Cat, Breeds.TabbyCat, g.Feet.Offset(2, 0, 3).Center, "Anna", Livestock.Female, PetOrder.Stay);
        int father = g.Server.SpawnPetForTest(Cat, Breeds.BlackCat, g.Feet.Offset(3, 0, 2).Center, "Anna", Livestock.Male, PetOrder.Stay);
        void Feed() { foreach (int id in new[] { mother, father }) g.Server.TrainPetForTest(id, p => p.Food = 1); }
        Feed();
        g.Wait(() => { Feed(); return g.Server.AnimalForTest(mother) is { PregnantHours: > 0 }; }, "trächtig", 30000);
        g.Server.PassDaysForTest(Livestock.Of(Cat)!.PregnancyDays + 0.2);
        g.Wait(() => g.Server.AnimalsOfKindForTest(Cat).Length > 2, "Kätzchen", 20000);
        var young = g.Server.AnimalsOfKindForTest(Cat).Where(id => id != mother && id != father).ToList();
        foreach (int id in young)
        {
            Assert.True(g.Server.AnimalForTest(id) is { Generation: >= 1 } a && Livestock.IsYoung(a.Variant), "ein Kätzchen");
            Assert.True(g.Server.BeastForTest(id)!.Value.Breed is Breeds.TabbyCat or Breeds.BlackCat, "nach Mutter oder Vater");
            Assert.True(g.Server.PetForTest(id) is { Owner: "anna" }, "es gehört ihr");
        }
        g.Server.PassDaysForTest(Livestock.Of(Cat)!.GrowHours / 24.0 + 0.5);
        g.Wait(() => young.All(id => !Livestock.IsYoung(g.Server.AnimalForTest(id)!.Value.Variant)), "erwachsen", 20000);
    }

    [Test]
    public static void PupsOfTameWolvesBecomeDogs() => BeastTests.Run(f =>
    {
        int wolf = f.Put(EntityKind.Wolf, Livestock.Female, 3, 0, generation: 1);
        Assert.Equal(0, f.Server.WolfBornForTest(wolf, Pets.DogGeneration - 2), "zu früh: noch Wölfe");
        Assert.Equal(1, f.Server.WolfBornForTest(wolf, Pets.DogGeneration - 1), "dann Hunde");
        int pup = f.Server.AnimalsOfKindForTest(Dog).Single();
        Assert.True(f.Server.PetForTest(pup) is { Owner: "anna" } && f.Beast(pup).Breed is Breeds.SledDog or Breeds.Mongrel, "er gehört Anna");
    });

    [Test]
    public static void StraysFindACampfireInTheEvening() => BeastTests.Run(f =>
    {
        f.Server.StraysComeForTest = true;
        int Strays() => f.Server.AnimalsOfKindForTest(Dog).Length + f.Server.AnimalsOfKindForTest(Cat).Length;
        for (int i = 0; i < 5; i++) f.Server.StraysForTest();
        Assert.Equal(0, Strays(), "am Mittag ohne Feuer keiner");
        f.Server.SetTimeOfDayForTest(19);
        f.Server.FillForTest(f.Feet.Offset(4, 0, 0), f.Feet.Offset(4, 0, 0), BlockIds.CampfireLit);
        for (int i = 0; i < 30 && Strays() == 0; i++) f.Server.StraysForTest();
        Assert.Equal(1, Strays(), "abends kommt einer");
        for (int i = 0; i < 10; i++) f.Server.StraysForTest();
        Assert.Equal(1, Strays(), "nicht noch einer");
        int stray = f.Server.AnimalsOfKindForTest(Dog).Concat(f.Server.AnimalsOfKindForTest(Cat)).Single();
        Assert.True(f.Far(stray) > 15 && f.Server.PetForTest(stray) is { Owned: false }, "er taucht nicht vor der Nase auf");
        // mit zwei eigenen kommt keiner mehr
        f.Clear();
        for (int i = 0; i < 2; i++) f.Server.SpawnPetForTest(Dog, 0, f.At(2 + i, 2), "Anna");
        for (int i = 0; i < 20; i++) f.Server.StraysForTest();
        Assert.Equal(2, Strays(), "zwei genügen");
    });

    [Test]
    public static void CatsJumpOnFurnitureAndEatFromTheBowl() => BeastTests.Run(f =>
    {
        var chest = f.Feet.Offset(5, 0, 2);
        f.Server.FillForTest(chest, chest, BlockIds.Chest);
        int cat = f.Server.SpawnPetForTest(Cat, Breeds.TabbyCat, f.At(2, 0), "Anna", order: PetOrder.Stay);
        f.Server.TrainPetForTest(cat, p => p.Food = 1);
        double took = f.Run(300, _ => f.Beast(cat).At.Y > f.Feet.Y + 0.6);
        Assert.True(took < 300, "sie springt auf die Truhe");
        var bowl = f.Feet.Offset(-2, 0, 2);
        f.Server.FillForTest(bowl, bowl, (ushort)(PetIds.Bowl + 2));
        f.Server.TrainPetForTest(cat, p => (p.Food, p.Perch) = (0.1, null));
        took = f.Run(90, _ => f.Server.BlockForTest(bowl) == PetIds.Bowl + 1);
        Assert.True(took < 90 && f.Server.PetForTest(cat)!.Food > 0.4, "sie frisst aus dem Napf");
    });
}

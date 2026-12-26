using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Jede Welt mischt Namen und Wirkung der Pilze neu (<see cref="ShroomLore"/>), und was einer tut, weiß nur, wer ihn gegessen hat.</summary>
public static class ShroomLoreTests
{
    /// <summary>Jede Art heißt wie in der Tabelle, die Wirkung ist unbekannt: für Tests, die Namen brauchen.</summary>
    internal static readonly ShroomLore AsInTable = ShroomLore.Told([.. Enumerable.Range(0, Mushrooms.All.Count).Select(i => (byte)i)], []);

    private static ShroomLore Knowing(ShroomLore truth, params int[] kinds) => truth.Seen(kinds.ToHashSet());

    private static byte[] Bytes(IMessage msg)
    {
        using var stream = new MemoryStream();
        using (var w = new BinaryWriter(stream)) msg.Write(w);
        return stream.ToArray();
    }

    // ---------------- die Mischung ----------------

    [Test]
    public static void EveryWorldMixesNamesAndEffectsAnew()
    {
        var table = Mushrooms.All.Select(AsInTable.Name).Order().ToArray();
        var effects = Mushrooms.All.Select(m => ShroomLore.Of(1).Effect(m)!.Value).OrderBy(e => (e.Harm, e.High)).ToArray();
        for (long seed = -20; seed < 20; seed++)
        {
            var (lore, again) = (ShroomLore.Of(seed), ShroomLore.Of(seed));
            foreach (var m in Mushrooms.All) Assert.True(lore.Name(m) == again.Name(m) && lore.Effect(m) == again.Effect(m), $"{seed}, {m.Key}: dieselbe Weltzahl gibt dieselbe Welt");
            Assert.True(Mushrooms.All.Select(lore.Name).Order().SequenceEqual(table), $"{seed}: jeder Name genau einmal");
            Assert.True(Mushrooms.All.Select(m => lore.Effect(m)!.Value).OrderBy(e => (e.Harm, e.High)).SequenceEqual(effects), $"{seed}: jede Wirkung genau einmal");
            var other = ShroomLore.Of(seed + 1);
            Assert.True(Mushrooms.All.Count(m => lore.Name(m) != other.Name(m)) > 30, $"{seed}: die nächste Welt nennt sie anders");
            Assert.True(Mushrooms.All.Any(m => lore.Effect(m) != other.Effect(m)), $"{seed}: und verteilt die Wirkungen anders");
        }
    }

    /// <summary>Weder die Art noch ihr Name darf etwas über die Wirkung sagen, auch nicht im Mittel über viele Welten.</summary>
    [Test]
    public static void NeitherLooksNorNamesTellWhatAKindDoes()
    {
        const int worlds = 20_000;
        int n = Mushrooms.All.Count;
        int[] toxicKind = new int[n], toxicName = new int[n], headyKind = new int[n], headyName = new int[n];
        var named = new int[n, n];
        int toxic = 0, heady = 0;
        for (int seed = 0; seed < worlds; seed++)
        {
            var lore = ShroomLore.Of(seed * 7919L);
            byte[] names = lore.NameNumbers;
            (toxic, heady) = (0, 0);
            for (int i = 0; i < n; i++)
            {
                var effect = lore.Effect(Mushrooms.All[i])!.Value;
                named[i, names[i]]++;
                if (effect.Toxic) { toxic++; toxicKind[i]++; toxicName[names[i]]++; }
                if (effect.Heady) { heady++; headyKind[i]++; headyName[names[i]]++; }
            }
        }
        void Even(int[] counts, int perWorld, string what)
        {
            double p = perWorld / (double)n, sigma = Math.Sqrt(worlds * p * (1 - p));
            for (int i = 0; i < n; i++) Assert.True(Math.Abs(counts[i] - worlds * p) < 5 * sigma, $"{what} {i}: {counts[i]} von {worlds}, erwartet {worlds * p:0} ± {sigma:0}");
        }
        Even(toxicKind, toxic, "giftig je Art");
        Even(toxicName, toxic, "giftig je Name");
        Even(headyKind, heady, "berauschend je Art");
        Even(headyName, heady, "berauschend je Name");
        for (int i = 0; i < n; i++) Even([.. Enumerable.Range(0, n).Select(k => named[i, k])], 1, $"Name der Art {i}");
    }

    /// <summary>
    /// Kommen Arten dazu, darf sich in bestehenden Welten nichts ändern: Sie werden nur unter sich gemischt. Diese Zahlen stehen für jede Welt, die es schon gibt; wird der Test rot,
    /// heißen ihre Pilze plötzlich anders.
    /// </summary>
    [Test]
    public static void ExistingWorldsKeepTheirMushrooms()
    {
        Assert.Equal(Mushrooms.All.Count, ShroomLore.Batches.Sum(), "neue Arten: hinten eine neue Zahl in ShroomLore.Batches, die alten nie ändern");
        Assert.Equal(45, ShroomLore.Batches[0], "der erste Schub");
        var lore = ShroomLore.Of(4711);
        Assert.Equal("42 10 40 23 28 29 3 5 4 32 35 41 25 26 0 17 34 39 13 33 27 1 2 21 19 15 44 16 6 36 22 24 31 14 8 43 30 37 11 20 9 38 7 18 12", string.Join(" ", lore.NameNumbers.Take(45)), "Namen in der Welt 4711");
        Assert.Equal("0/0 0/0 0/0 10/0 10/0 0/0 0/0 0/0 0/0 0/2 0/0.8 0/0 0/0 0/0 0/0 0/0 0/0 6/0 0/0 0/0 0/0 0/1 0/0 1/0 0/0 7/0 7/0 0/0 2/0 8/0 0/0 50/0 0/0 20/0 0/0 0/0 0/0 0/0 10/0.6 40/0 6.5/0.4 2.5/0 0/0 0/0 0/1.4", string.Join(" ", Mushrooms.All.Take(45).Select(m => lore.Effect(m)!.Value).Select(e => FormattableString.Invariant($"{e.Harm}/{e.High}"))), "Wirkungen in der Welt 4711");
        Assert.True(lore.NameNumbers.Take(45).All(k => k < 45), "die ersten 45 bleiben unter sich");
    }

    // ---------------- wer was weiß ----------------

    [Test]
    public static void TheMessageSaysNothingAboutUnknownKinds()
    {
        var truth = ShroomLore.Of(99);
        int n = Mushrooms.All.Count;
        byte[] nothing = Bytes(ShroomsMsg.Of(truth.Blind));
        Assert.True(nothing.Length == n + 2 && nothing[^1] == 0 && nothing.Skip(1).Take(n).SequenceEqual(truth.NameNumbers), "nur die Namen, kein Byte mehr");
        int toxic = Mushrooms.All.First(m => truth.Effect(m)!.Value.Toxic).Index, plain = Mushrooms.All.First(m => truth.Effect(m) == default(ShroomEffect)).Index;
        foreach (int kind in new[] { toxic, plain })
        {
            byte[] one = Bytes(ShroomsMsg.Of(Knowing(truth, kind)));
            Assert.Equal(n + 2 + 9, one.Length, "genau eine Art mehr, gleich lang, ob giftig oder nicht");
            using var r = new BinaryReader(new MemoryStream(one));
            var msg = ShroomsMsg.Read(r);
            var told = ShroomLore.Told(msg.Names, msg.Known);
            foreach (var m in Mushrooms.All)
            {
                Assert.Equal(truth.Name(m), told.Name(m), "der Name kommt an");
                Assert.True(told.Effect(m) == (m.Index == kind ? truth.Effect(m) : null), $"{m.Key}: Wirkung nur, wenn er sie kennt");
            }
        }
    }

    [Test]
    public static void WithoutAWorldNobodyHasANameOrAnEffect()
    {
        Assert.True(ReferenceEquals(ShroomLore.Here, ShroomLore.None), "in den Tests läuft kein Spiel");
        foreach (var m in Mushrooms.All)
            Assert.True(m.Name == ShroomLore.Nobody && m.With == ShroomLore.Nobody && BlockRegistry.Get(m.Id).Name == ShroomLore.Nobody && ShroomLore.Here.Effect(m) is null, $"{m.Key}: Die Tabelle springt nicht ein");
        var (a, b) = (ShroomLore.Of(1), ShroomLore.Of(2));
        using (ShroomLore.Enter(a))
        {
            using (ShroomLore.Enter(b)) Assert.Equal(b.Name(Mushrooms.All[5]), Mushrooms.All[5].Name, "die innere Welt gilt");
            Assert.Equal(a.Name(Mushrooms.All[5]), ItemRegistry.Get(Mushrooms.All[5].Id).Name, "danach wieder die äußere");
            string elsewhere = "";
            var thread = new Thread(() => elsewhere = Mushrooms.All[5].Name);
            thread.Start();
            thread.Join();
            Assert.Equal(ShroomLore.Nobody, elsewhere, "ein anderer Faden steht nicht in dieser Welt");
        }
        Assert.Equal(ShroomLore.Nobody, Mushrooms.All[5].Name, "und am Ende keine mehr");
    }

    // ---------------- auf dem Server ----------------

    internal static void Eat(Rig rig, ItemStack food)
    {
        rig.Server.ClearInventoryForTest("Anna");
        rig.Server.SetSlotForTest("Anna", 0, food);
        rig.Server.SetSatietyForTest("Anna", 200);
        rig.Client.SelectSlot(0);
        Assert.Eventually(() => rig.Client.Inventory[0].Id == food.Id && rig.Client.Inventory[0].Extra == food.Extra, rig.Pump, "in der Hand");
        // Weiterbeißen, bis der Server es bestätigt: Zwischen zwei Bissen liegt eine Pause
        Assert.Eventually(() => { rig.Client.Eat(); return Cooking.Shrooms(food).All(m => rig.Client.Shrooms.Effect(m) is not null); }, rig.Pump, $"{string.Join(" ", Cooking.Shrooms(food).Select(m => m.Key))}: gegessen, also bekannt");
    }

    private static int[] Known(GameClient client) => [.. client.Shrooms.Known.Select(k => k.Kind).Order()];

    [Test]
    public static void EatingTeachesForeverAndOnlyTheEater()
    {
        using var rig = new Rig();
        var truth = rig.Server.ShroomsForTest;
        using var ben = GameClient.Connect("127.0.0.1", rig.Server.Port, "Ben", TimeSpan.FromSeconds(10));
        void Both() { rig.Pump(); ben.Poll(_ => { }); }
        Assert.True(Known(rig.Client).Length == 0 && Known(ben).Length == 0, "am Anfang weiß niemand etwas");
        Assert.True(Mushrooms.All.All(m => rig.Client.Shrooms.Name(m) == truth.Name(m) && ben.Shrooms.Name(m) == truth.Name(m)), "die Namen haben beide gleich beim Beitritt");

        var plain = Mushrooms.All.Where(m => truth.Effect(m) == default(ShroomEffect)).Take(3).ToArray();
        var toxic = Mushrooms.All.Where(m => truth.Effect(m)!.Value.Harm is > 0 and < 8).Take(2).ToArray();
        var deadly = Mushrooms.All.MaxBy(m => truth.Effect(m)!.Value.Harm)!;
        Eat(rig, new ItemStack(plain[0].Id, 1));
        Assert.Eventually(() => Known(rig.Client).SequenceEqual([plain[0].Index]), Both, "roh gegessen: Dass er harmlos ist, weiß man erst jetzt");
        Eat(rig, new ItemStack(Cooking.BowlMeal(MealKind.VegetableStew), 1, 0, Cooking.Mix([plain[1].Id, toxic[0].Id, ItemIds.Carrot])));
        int[] three = [.. new[] { plain[0].Index, plain[1].Index, toxic[0].Index }.Order()];
        Assert.Eventually(() => Known(rig.Client).SequenceEqual(three), Both, "aus dem Eintopf lernt man alle Arten darin");
        Assert.True(rig.Client.Shrooms.Effect(toxic[0]) == truth.Effect(toxic[0]), "und genau das, was sie tun");

        // Rührei mit Pilzen auf dem Brot
        var egg = new ItemStack(Cooking.BowlMeal(MealKind.ScrambledEggs), 1, 0, Cooking.Mix([ItemIds.Egg, ItemIds.Egg, toxic[1].Id]));
        var plate = new ItemStack[9];
        plate[Sandwiches.BaseSlot] = new(ItemIds.BreadSlice, 1);
        plate[Sandwiches.FirstTopping] = egg;
        var bread = Sandwiches.Compose(plate).Food;
        Assert.True(Cooking.Shrooms(bread).SequenceEqual([toxic[1]]), "der Pilz ist mit aufs Brot gekommen");
        rig.Server.SetHealthForTest("Anna", 20);
        Eat(rig, bread);
        Assert.True(Known(rig.Client).Contains(toxic[1].Index), "auch vom Brot lernt man");

        rig.Server.SetHealthForTest("Anna", 20);
        Eat(rig, new ItemStack(deadly.Id, 1));
        Assert.Eventually(() => rig.Client.Stats is { Health: <= 0 }, Both, "der giftigste bringt sie um", 20_000);
        rig.Client.Respawn();
        Assert.Eventually(() => rig.Client.Stats is { Health: > 0 }, Both, "wieder auf den Beinen");
        int[] all = Known(rig.Client);
        Assert.True(all.Contains(deadly.Index) && all.Length == 5, "auch was einen umbringt, weiß man danach");
        Assert.Equal(0, Known(ben).Length, "Ben hat nichts gegessen und weiß nichts");
        Assert.True(rig.Chats.Any(c => c.Contains("giftig")) && rig.Chats.All(c => !Mushrooms.All.Any(m => c.Contains(truth.Name(m)))), $"Der Chat meldet ihren Tod, aber nicht, welcher Pilz es war: {string.Join(" | ", rig.Chats)}");

        // Speichern, beenden, neu laden
        rig.Client.Dispose();
        rig.Server.Stop();
        using var server = new GameServer(MechanicsTests.Options(rig.Dir));
        server.Start();
        using var anna = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
        Assert.True(Known(anna).SequenceEqual(all), "nach dem Laden weiß Anna noch alles, gleich beim Beitritt");
        Assert.True(Mushrooms.All.All(m => anna.Shrooms.Name(m) == truth.Name(m)), "und die Pilze heißen wie vorher");
        using var back = GameClient.Connect("127.0.0.1", server.Port, "Ben", TimeSpan.FromSeconds(10));
        Assert.Equal(0, Known(back).Length, "Ben weiß noch immer nichts");
    }
}

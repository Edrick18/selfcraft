using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Beute der Monster: Jede Art hat ihren Stoff, daraus wird etwas Eigenes, und jedes Gerät tut im Spiel, was sein Text verspricht.</summary>
public static class MonsterLootTests
{
    [Test]
    public static void EveryMonsterHasItsStuffARecipeAndATrophy()
    {
        var monsters = Creatures.All.Where(c => c.Category == CreatureCategory.Monster).ToArray();
        Assert.True(monsters.Select(m => m.Kind).ToHashSet().SetEquals(MonsterLoot.Kinds), "jedes Monster steht in der Liste");
        foreach (var def in monsters)
        {
            ushort stuff = MonsterLoot.StuffOf(def.Kind), made = MonsterLoot.MadeFrom(def.Kind), trophy = MonsterLoot.TrophyOf(def.Kind);
            Assert.True(def.Drops.Any(d => d.Item == stuff), $"{def.Name} lässt seinen Stoff fallen");
            Assert.True(monsters.Count(m => m.Drops.Any(d => d.Item == stuff)) == 1, $"{ItemRegistry.Get(stuff).Name} gibt es nur von einer Art");
            Assert.True(def.Drops.Single(d => d.Item == trophy) is { Avg: MonsterLoot.TrophyChance }, $"{def.Name} hinterlässt selten seine Trophäe");
            Assert.True(Recipes.All.Any(r => r.Output.Id == made && r.Inputs.Contains(stuff)), $"aus {ItemRegistry.Get(stuff).Name} wird {ItemRegistry.Get(made).Name}");
            Assert.True(MonsterLoot.Source(made) is { Length: > 20 }, $"{ItemRegistry.Get(made).Name} ist erklärt");
            Assert.Equal(def.Kind, MonsterLoot.TrophyKind(trophy)!.Value, "und die Trophäe weiß, von wem sie ist");
        }
        Assert.Equal(monsters.Length, monsters.Select(m => MonsterLoot.MadeFrom(m.Kind)).Distinct().Count(), "aus jedem etwas anderes");
    }

    [Test]
    public static void TheIdsStayInTheirRange()
    {
        Assert.True(MonsterLoot.Defs().All(d => d.Id is >= 29800 and < 29880) && MonsterLoot.Recipes().All(r => r.Id is >= 54500 and < 54600), "Gegenstände und Rezepte");
        Assert.True(MonsterLoot.LastBlock < 51800 && BlockRegistry.Get(MonsterLoot.Caltrops).Key == "caltrops" && BlockRegistry.Get(MonsterLoot.LureUrn).Key == "clay_lure_urn", "Blöcke");
        Assert.True(MonsterLoot.Defs().Select(d => d.Id).All(id => ContentPacks.Owner(id)!.Id == ContentId.Wildlife), "gehören zum Paket Wildlife");
        Assert.True(Recipes.All.GroupBy(r => r.Id).All(g => g.Count() == 1), "keine Rezeptnummer doppelt");
    }

    /// <summary>Jeder Stoff, jedes Gerät und jede Trophäe hat eine eigene Form aus sauber gefügten Teilen, liegt auf dem Boden und hat ein Symbol, das niemand sonst hat.</summary>
    [Test]
    public static void EverythingHasAFormAndASymbolOfItsOwn()
    {
        var ids = MonsterLoot.Defs().Select(d => d.Id).ToArray();
        var icons = new HashSet<string>();
        foreach (ushort id in ids)
        {
            string name = ItemRegistry.Get(id).Name;
            var form = Models.ItemForm(id);
            Assert.True(form is { Count: >= 3 and <= 220 }, $"{name}: {form?.Count} Teile");
            var icon = BodyIcons.Image(id);
            int drawn = Enumerable.Range(0, icon.Length / 4).Count(i => icon[i * 4 + 3] > 0);
            Assert.True(drawn > icon.Length / 4 * 0.12, $"{name}: Das Symbol füllt {drawn} von {icon.Length / 4} Punkten");
            Assert.True(icons.Add(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(icon))), $"{name}: eigenes Symbol");
        }
    }

    [Test]
    public static void TrophiesHangOnTheMount()
    {
        foreach (var kind in MonsterLoot.Kinds) Assert.True(TrophyIds.Mountable(MonsterLoot.TrophyOf(kind)), $"{kind} hängt am Halter");
        Assert.True(!TrophyIds.Mountable(MonsterLoot.Slime), "ein Klumpen Schlick nicht");
    }

    // ---------------- Im Spiel ----------------

    private static void Use(MonsterLightTests.Hall h, BlockPos at = default, byte face = UseLootMsg.NoFace)
    {
        h.Watch(0.5, () => { }); // die Pause nach dem vorigen
        h.A.SendContent(new UseLootMsg(at, face));
    }

    /// <summary>Benutzt es und wartet auf die Antwort im Chat.</summary>
    private static string Answer(MonsterLightTests.Hall h, BlockPos at = default, byte face = UseLootMsg.NoFace)
    {
        Use(h, at, face);
        string? text = null;
        h.Until(() => text is not null, "eine Antwort", 5000, () => h.A.Poll(e => { if (e is ClientEvent.Chat { Kind: Selfcraft.Core.Net.ChatKind.Reply } c) text = c.Text; }));
        return text!;
    }

    /// <summary>Mit Schlick eingerieben bemerkt einen ein Monster erst aus der Nähe; Wasser wäscht ihn ab, und er überdauert das Speichern.</summary>
    [Test]
    public static void MudHidesFromAfarAndWaterWashesItOff() => MonsterLightTests.Run(h =>
    {
        h.Hold(MonsterLoot.MudCoat);
        Answer(h);
        Assert.True(h.Server.LootForTest("Anna").Muddy, "eingerieben");
        h.Until(() => h.A.Inventory[0].Id != MonsterLoot.MudCoat && Enumerable.Range(0, h.A.Inventory.Size).Any(i => h.A.Inventory[i].Id == ItemIds.Bowl), "verbraucht, die Schale bleibt");
        int id = h.Spawn(EntityKind.Mudwalker, 12, 0);
        h.Watch(1, () => Assert.True(h.Monster(id).Target is null || h.Distance(id) < MonsterLoot.MudSense + 1, "aus der Ferne bemerkt es einen nicht"));
        h.Server.MoveAnimalForTest(id, h.At(5, 0));
        h.Until(() => h.Monster(id).Target is not null, "aus der Nähe schon", 5000);
        h.Clear();
        h.Server.FillForTest(h.Feet, h.Feet.Offset(0, 1, 0), BlockIds.Water);
        h.Until(() => !h.Server.LootForTest("Anna").Muddy, "abgewaschen", 5000);
        h.Server.FillForTest(h.Feet, h.Feet.Offset(0, 1, 0), BlockIds.Air);
        id = h.Spawn(EntityKind.Mudwalker, 12, 0);
        h.Until(() => h.Monster(id).Target is not null, "ohne Schlick bemerkt es einen von dort", 5000);
    });

    [Test]
    public static void TheClawHearsHollowRock() => MonsterLightTests.Run(h =>
    {
        h.Go(MonsterLightTests.Hall.Half - 1, 0);
        h.Hold(MonsterLoot.TapClaw);
        var wall = h.Feet.Offset(MonsterLightTests.Hall.Half + 1, 1, 0);
        h.Server.FillForTest(wall, wall.Offset(14, 0, 0), BlockIds.Stone);
        Assert.True(Answer(h, wall, 1).Contains("massiv"), "voller Fels");
        h.Server.SetBlocks((wall.Offset(5, 0, 0), BlockIds.Air));
        Assert.True(Answer(h, wall, 1).Contains("5"), "fünf Blöcke tief ist es hohl");
        h.Until(() => h.Times(Sound.HollowKnock) > 0 || h.A.Inventory[0].Data != 0, "es klingt hohl, und die Klaue nutzt sich ab", 5000);
    });

    [Test]
    public static void TheTrumpetCountsMonstersAndTheStoneThrowsThemBack() => MonsterLightTests.Run(h =>
    {
        h.Hold(MonsterLoot.EarTrumpet);
        Assert.True(Answer(h).Contains("Nichts"), "niemand da");
        int id = h.Spawn(EntityKind.Crawler, 3, 0);
        string heard = Answer(h);
        Assert.True(heard.StartsWith("1 Monster"), heard);

        h.Hold(MonsterLoot.QuakeStone);
        h.Server.MoveAnimalForTest(id, h.At(1.5, 0));
        h.Watch(0.5, () => { });
        float before = h.Server.AnimalForTest(id)!.Value.Health;
        h.A.SendContent(new UseLootMsg(default, UseLootMsg.NoFace));
        h.Until(() => h.Distance(id) > 3.5, "es fliegt zurück", 4000);
        Assert.Equal(before, h.Server.AnimalForTest(id)!.Value.Health, "und ist unverletzt");
    });

    [Test]
    public static void TheHookPullsItemsAcrossAGap() => MonsterLightTests.Run(h =>
    {
        h.Server.FillForTest(h.Feet.Offset(3, -1, -2), h.Feet.Offset(5, -1, 2), BlockIds.Air); // ein Graben, zwei Blöcke breit, darunter Stein
        h.Server.DropItemForTest(h.At(7, 0) + new Vec3d(0, 0.3, 0), new ItemStack(ItemIds.Flint, 3));
        h.Hold(MonsterLoot.TongueHook);
        h.A.SendMove(h.At(0, 0), -MathF.PI / 2, -0.2f);
        h.Watch(0.6, () => { });
        Assert.True(!Enumerable.Range(0, h.A.Inventory.Size).Any(i => h.A.Inventory[i].Id == ItemIds.Flint), "liegt drüben");
        Use(h);
        h.Until(() => Enumerable.Range(0, h.A.Inventory.Size).Any(i => h.A.Inventory[i].Id == ItemIds.Flint), "herangeholt", 6000);
    });

    [Test]
    public static void RimeFreezesWaterForAWhile() => MonsterLightTests.Run(h =>
    {
        h.Server.FillForTest(h.Feet.Offset(2, -1, -3), h.Feet.Offset(8, -1, 3), BlockIds.Water);
        h.Hold(MonsterLoot.RimeStone);
        h.A.SendMove(h.At(0, 0), -MathF.PI / 2, -0.45f);
        h.Watch(0.3, () => { });
        Use(h);
        int Ice() => Enumerable.Range(2, 7).Sum(x => Enumerable.Range(-3, 7).Count(z => h.A.World.GetBlock(h.Feet.Offset(x, -1, z)) == BlockIds.Ice));
        h.Until(() => Ice() >= 9, "eine Scholle, die trägt", 6000);
        Assert.True(Ice() < 30, $"nicht der ganze Teich ({Ice()})");
        h.Server.ThawForTest();
        h.Until(() => Ice() == 0, "sie taut wieder", 6000);
        Assert.True(BlockRegistry.IsLiquid(h.A.World.GetBlock(h.Feet.Offset(3, -1, 0))), "darunter ist wieder Wasser");
    });

    [Test]
    public static void TheGillBagGivesAirUnderWater() => MonsterLightTests.Run(h =>
    {
        h.Hold(MonsterLoot.GillBag);
        Answer(h);
        h.Server.FillForTest(h.Feet.Offset(-1, 0, -1), h.Feet.Offset(1, 3, 1), BlockIds.Water);
        h.Watch(6, () => { });
        Assert.True(h.A.Stats is { } s && s.Air >= s.MaxAir * 0.95f, $"nach sechs Sekunden unter Wasser noch volle Luft ({h.A.Stats?.Air:0.0})");
    });

    [Test]
    public static void TheBrewMakesASaplingATree() => MonsterLightTests.Run(h =>
    {
        var at = h.Feet.Offset(3, 0, 0);
        h.Server.FillForTest(at.Offset(-4, 0, -4), at.Offset(4, 14, 4), BlockIds.Air);
        h.Server.SetBlocks((at.Offset(0, -1, 0), BlockIds.Dirt), (at, BlockIds.Sapling));
        h.Hold(MonsterLoot.GrowthBrew);
        Use(h, at, 2);
        h.Until(() => h.A.World.GetBlock(at) is var id && id != BlockIds.Air && !TreeSeeds.IsSapling(id), "ein Stamm", 6000);
        h.Until(() => h.A.Inventory[0].Id != MonsterLoot.GrowthBrew, "verbraucht", 5000);
    });

    /// <summary>Dornenstreu bremst und sticht, tötet aber nicht; wer schleicht, geht heil hindurch.</summary>
    [Test]
    public static void CaltropsWeakenButNeverKill() => MonsterLightTests.Run(h =>
    {
        h.Set(1, 0, 0, BlockIds.Torch); // es soll stehen bleiben, wo es ist, und niemanden jagen
        h.Server.SetBlocks((h.Feet.Offset(0, 0, 5), MonsterLoot.Caltrops));
        h.A.SendMove(h.At(0, 5), 0, 0, sneak: true);
        h.Watch(2.5, () => h.A.SendMove(h.At(0, 5), 0, 0, sneak: true));
        float health = h.A.Stats!.Health;
        Assert.True(health >= h.A.Stats.MaxHealth - 0.1f, "schleichend bleibt man heil");
        h.Watch(2.5, () => h.A.SendMove(h.At(0, 5), 0, 0));
        Assert.True(h.A.Stats!.Health < health - 0.5f, "aufrecht sticht sie");
        h.Go(0, 0);

        var trap = h.Feet.Offset(-10, 0, 0);
        h.Server.SetBlocks((trap, MonsterLoot.Caltrops));
        int id = h.Spawn(EntityKind.Crawler, -10, 0);
        float full = h.Server.AnimalForTest(id)!.Value.Health;
        long until = h.Server.TickForTest + GameServer.TicksPerSecond * 30;
        h.Until(() =>
        {
            h.Server.MoveAnimalForTest(id, h.At(-10, 0));
            return h.A.World.GetBlock(trap) != MonsterLoot.Caltrops || h.Server.TickForTest > until;
        }, "die Dornen sind platt getreten", 40000);
        Assert.True(h.Server.AnimalForTest(id) is { Health: > 0 } left && left.Health < full, "das Monster ist geschwächt, aber am Leben");
    });

    [Test]
    public static void MonstersSmashTheLureFirst() => MonsterLightTests.Run(h =>
    {
        var urn = h.Feet.Offset(8, 0, 4);
        h.Hold(MonsterLoot.LureUrn);
        h.Go(6, 4);
        h.A.SelectSlot(0);
        h.A.RequestPlace(urn);
        h.Until(() => h.A.World.GetBlock(urn) == MonsterLoot.LureUrn && h.Server.LootForTest("Anna", urn).Urn == MonsterLoot.LureBlows, "steht", 6000);
        h.Go(-6, 0);
        int id = h.Spawn(EntityKind.Mudwalker, 6, 0);
        h.Until(() => h.Server.LootForTest("Anna", urn).Urn is < MonsterLoot.LureBlows, "das Monster schlägt auf die Urne ein");
        Assert.Equal(0, h.Hurts, "nicht auf den Spieler");
        h.Until(() => h.A.World.GetBlock(urn) != MonsterLoot.LureUrn, "sie zerbricht", 60000);
        h.Until(() => h.Hurts > 0, "danach ist der Spieler dran");
        Assert.True(h.Monster(id).Target is not null, "es jagt ihn");
    });
}

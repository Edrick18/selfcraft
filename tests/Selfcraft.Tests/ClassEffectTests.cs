using Selfcraft.Core.Client;
using Selfcraft.Core.Content.Classes;
using Selfcraft.Core.Content.Trade;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Was die Klassenwerte im Spiel bewirken, am laufenden Server (Stichproben): Nahkampf, Fernkampf, Ausbeute aus Erz, Beute alter Truhen, Ausnehmen,
/// Abbautempo, und dass im Mehrspieler jeder nur für sich wählt.
/// </summary>
public static class ClassEffectTests
{
    private static BagServerTests.Game As(ClassId id)
    {
        var g = new BagServerTests.Game();
        ClassesTests.Ready(g);
        if (id != ClassId.Commoner) ClassesTests.Choose(g, id);
        g.Fresh();
        g.A.SelectSlot(0);
        return g;
    }

    private static Vec3d Near(BagServerTests.Game g, double dx, double dz = 0) => new(g.Feet.X + 0.5 + dx, g.Feet.Y, g.Feet.Z + 0.5 + dz);

    private static int Cow(BagServerTests.Game g, double dx)
    {
        int id = g.Server.SpawnAnimalForTest(EntityKind.Cattle, Livestock.Female, Near(g, dx), generation: 5);
        g.Wait(() => g.A.Entities.ContainsKey(id), "die Kuh ist zu sehen");
        return id;
    }

    private static float Health(BagServerTests.Game g, int id) => g.Server.AnimalForTest(id)!.Value.Health;

    /// <summary>So viel Leben nimmt ein Hieb mit der Wächterklinge der Kuh.</summary>
    private static float Blow(ClassId id)
    {
        using var g = As(id);
        g.Set(0, new ItemStack(ItemIds.GuardBlade, 1));
        int cow = Cow(g, 2);
        float before = Health(g, cow);
        g.Server.MoveAnimalForTest(cow, Near(g, 2));
        g.A.Attack(cow);
        g.Wait(() => Health(g, cow) < before, "getroffen");
        return before - Health(g, cow);
    }

    [Test]
    public static void MeleeFollowsTheClass()
    {
        var blade = ItemRegistry.Tool(ItemIds.GuardBlade)!;
        var def = Creatures.Get(EntityKind.Cattle);
        foreach (var (id, factor) in new[] { (ClassId.Commoner, 1f), (ClassId.Blackguard, 1.3f), (ClassId.Hunter, 0.85f) })
        {
            float want = Combat.Through(blade.Damage * factor, blade.Blow.Level, def, DamageTypes.Of(blade)), got = Blow(id);
            Assert.True(Math.Abs(got - want) < 0.01f, $"{id}: {got} statt {want}");
        }
    }

    /// <summary>So viel Leben nimmt ein Feuersteinpfeil aus dem einfachen Bogen.</summary>
    private static float Arrow(ClassId id)
    {
        using var g = As(id);
        g.Server.NoSpreadForTest = true;
        g.Set(0, new ItemStack(ItemIds.SimpleBow, 1));
        g.Set(1, new ItemStack(ItemIds.FlintArrow, 4));
        int cow = Cow(g, 4);
        float before = Health(g, cow);
        g.A.Shoot(false, -System.Math.PI / 2, -0.2);
        long until = Environment.TickCount64 + (long)(Hunting.LauncherOf(ItemIds.SimpleBow)!.Draw * 1000) + 400;
        while (Environment.TickCount64 < until)
        {
            g.Server.MoveAnimalForTest(cow, Near(g, 4));
            g.Idle(30);
        }
        g.Server.MoveAnimalForTest(cow, Near(g, 4));
        g.A.Shoot(true, -System.Math.PI / 2, -0.2);
        g.Wait(() => Health(g, cow) < before, "der Pfeil trifft");
        return before - Health(g, cow);
    }

    [Test]
    public static void RangedDamageFollowsTheClass()
    {
        var shot = Hunting.Of(ItemIds.FlintArrow)!;
        var def = Creatures.Get(EntityKind.Cattle);
        var type = DamageTypes.Of(Hunting.ProjectileOf(ItemIds.FlintArrow)!.Kind);
        foreach (var (id, factor) in new[] { (ClassId.Commoner, 1f), (ClassId.Hunter, 1.2f), (ClassId.Blackguard, 0.85f) })
        {
            float want = Combat.Through(Hunting.Damage(shot, Hunting.LauncherOf(ItemIds.SimpleBow)) * factor, shot.Level, def, type), got = Arrow(id);
            Assert.True(Math.Abs(got - want) < 0.01f, $"{id}: {got} statt {want}");
        }
    }

    /// <summary>So viele Dinge geben 60 abgebaute Kupfererze.</summary>
    private static int Ore(ClassId id)
    {
        using var g = As(id);
        var pick = ItemRegistry.All.Where(d => d.Tool is { Kind: ToolKind.Pickaxe }).OrderByDescending(d => d.Tool!.Durability).First();
        g.Set(0, new ItemStack(pick.Id, 1));
        var at = g.Feet.Offset(2, 0, 0);
        ushort ore = BlockIds.CopperOre;
        Assert.True(Minerals.IsOre(ore), "Kupfererz ist Erz");
        var drops = BlockDrops.Roll(ore, pick.Tool, new Random(1));
        ushort item = drops[0].Id;
        for (int i = 0; i < 60; i++)
        {
            g.Server.SetBlocks([(at, ore)]);
            g.Wait(() => g.Block(at) == ore, "Erz steht");
            g.A.RequestBreak(at);
            g.Wait(() => g.Block(at) == BlockIds.Air, "abgebaut");
        }
        g.Idle(300);
        return g.Everywhere(item);
    }

    [Test]
    public static void OreYieldFollowsTheClass()
    {
        int commoner = Ore(ClassId.Commoner), hunter = Ore(ClassId.Hunter);
        Assert.True(hunter < commoner && hunter > commoner * 0.65, $"Platzangst: {hunter} statt {commoner}");
    }

    /// <summary>Alle Plätze von zwölf alten Truhen, wie sie jemand dieser Klasse öffnet, neben dem, was ohne Klasse darin läge.</summary>
    private static List<(ItemStack Base, ItemStack Got)> Chests(ClassId id)
    {
        using var g = As(id);
        ushort block = RuinChests.Id(Epoch.Iron, true);
        var all = new List<(ItemStack, ItemStack)>();
        for (int i = 0; i < 12; i++)
        {
            var at = g.Feet.Offset(i % 4 - 2 + (i % 4 >= 2 ? 1 : 0), 0, i / 4 + 1);
            g.Server.SetBlocks([(at, block)]);
            g.Wait(() => g.Block(at) == block, "alte Truhe steht");
            var want = Loot.Fill(Epoch.Iron, true, 4711, at);
            g.A.UseBlock(at);
            g.Wait(() => g.Block(at) == BlockIds.Chest, "geöffnet");
            var slots = g.Server.ContainerSlotsForTest(at);
            for (int k = 0; k < want.Length; k++)
                if (!want[k].IsEmpty) all.Add((want[k], slots[k]));
        }
        return all;
    }

    [Test]
    public static void ChestLootFollowsTheClass()
    {
        foreach (var (id, loot, coins) in new[] { (ClassId.Commoner, 1.0, 1.0), (ClassId.Malefactor, 1.15, 1.1), (ClassId.Blackguard, 0.9, 1.0) })
        {
            double basis = 0, got = 0;
            foreach (var (was, now) in Chests(id))
            {
                if (ItemRegistry.MaxStack(was.Id) <= 1)
                {
                    Assert.True(now.Id == was.Id && now.Count == was.Count, $"{id}: Werkzeug und Waffen bleiben, wie sie sind");
                    continue;
                }
                double f = was.Id == TradeIds.Coin ? coins : loot;
                int max = ItemRegistry.MaxStack(was.Id), count = now.IsEmpty ? 0 : now.Count;
                Assert.True(count >= Math.Min(max, (int)Math.Floor(was.Count * f - 1e-4)) && count <= Math.Min(max, (int)Math.Ceiling(was.Count * f + 1e-4)),
                    $"{id}: {ItemRegistry.Get(was.Id).Name} {count} statt {was.Count} × {f}");
                basis += was.Count;
                got += count;
            }
            if (loot > 1) Assert.True(got > basis, $"{id}: mehr ({got} statt {basis})");
            else if (loot < 1) Assert.True(got < basis, $"{id}: weniger ({got} statt {basis})");
            else Assert.Equal(basis, got, "Bürger: unverändert");
        }
    }

    /// <summary>Ausnehmen mit dem Messer: nach so vielen Millisekunden losgelassen, gilt es?</summary>
    private static bool Butchers(BagServerTests.Game g, int carcass, int ms)
    {
        g.A.Butcher(carcass, false);
        g.Idle(ms);
        g.A.Butcher(carcass, true);
        g.Idle(500);
        return g.A.Container is { Kind: ContainerKind.Carcass };
    }

    private static (BagServerTests.Game, int) Carcass(ClassId id)
    {
        var g = As(id);
        g.Set(0, new ItemStack(ItemIds.FlintKnife, 1));
        g.Server.SpawnRemainsForTest(EntityKind.Carcass, EntityKind.Deer, Near(g, 2));
        int carcass = 0;
        g.Wait(() => (carcass = g.A.Entities.Values.FirstOrDefault(e => e.Kind == EntityKind.Carcass)?.Id ?? 0) != 0, "Kadaver");
        return (g, carcass);
    }

    [Test]
    public static void ButcheringTimeFollowsTheClass()
    {
        var (hunter, a) = Carcass(ClassId.Hunter);
        using (hunter) Assert.True(Butchers(hunter, a, 4200), "Ausweider: 3,75 statt 5 Sekunden");
        var (commoner, b) = Carcass(ClassId.Commoner);
        using (commoner) Assert.True(!Butchers(commoner, b, 4200), "der Bürger braucht 5 Sekunden");
        var (tailor, c) = Carcass(ClassId.Tailor);
        using (tailor)
        {
            Assert.True(!Butchers(tailor, c, 5200), "weichherzig: 6,25 Sekunden");
            Assert.True(Butchers(tailor, c, 6700), "dann aber doch");
        }
    }

    [Test]
    public static void MiningSpeedCountsForStoneOnly()
    {
        foreach (var (id, factor) in new[] { (ClassId.Commoner, 1.0), (ClassId.Blackguard, 1.1), (ClassId.Hunter, 0.9), (ClassId.Tailor, 0.9) })
        {
            using var g = As(id);
            Assert.True(Math.Abs(g.A.ClassMining(BlockRegistry.Get(BlockIds.Stone)) - factor) < 1e-6, $"{id}: Stein");
            Assert.Equal(1.0, g.A.ClassMining(BlockRegistry.Get(BlockIds.Dirt)), $"{id}: Erde");
            Assert.Equal(1.0, g.A.ClassMining(BlockRegistry.Get(BlockIds.Planks)), $"{id}: Holz");
        }
    }

    [Test]
    public static void ForagingDoesNotMultiplyWhatOnePutsDown()
    {
        using var g = As(ClassId.Malefactor);
        ushort shroom = Mushrooms.All[0].Id;
        var at = g.Feet.Offset(2, 0, 0);
        g.Server.SetBlocks([(at.Offset(0, -1, 0), BlockIds.Dirt)]); // Pilze stehen auf Erde
        g.Wait(() => g.Block(at.Offset(0, -1, 0)) == BlockIds.Dirt, "Erde");
        g.A.SelectSlot(8); // was er aufhebt, landet vorn und stört das Setzen nicht
        int gained = 0;
        for (int i = 0; i < 60; i++)
        {
            g.Set(8, new ItemStack(shroom, 1));
            int before = g.Everywhere(shroom);
            g.A.RequestPlace(at);
            g.Wait(() => g.Block(at) == shroom && g.A.Inventory[8].IsEmpty, "gesetzt");
            g.A.RequestBreak(at);
            g.Wait(() => g.Block(at) == BlockIds.Air && g.Everywhere(shroom) >= before, "gepflückt");
            gained += g.Everywhere(shroom) - before;
        }
        Assert.Equal(0, gained, "aus einem Pilz werden durch Setzen und Pflücken nicht mehr");
    }

    [Test]
    public static void EveryoneChoosesOnlyForHimself()
    {
        using var g = new BagServerTests.Game();
        ClassesTests.Ready(g);
        g.B = g.Join("Berta");
        g.Wait(() => g.B.MayChooseClass && g.B.Stats is not null, "Berta ist neu und darf wählen");
        ClassesTests.Choose(g, ClassId.Blackguard);
        Assert.True(g.B.MayChooseClass && g.B.ChosenClass == ClassId.Commoner, "Annas Wahl geht Berta nichts an");

        g.B.ChooseClass(ClassId.Tailor);
        g.Wait(() => g.B.ChosenClass == ClassId.Tailor && !g.B.MayChooseClass, "Berta wählt");
        Assert.Equal(ClassId.Blackguard, g.A.ChosenClass, "und Anna bleibt Wächter");

        // ohne Recht: weder noch einmal wählen noch sich oder anderen eine neue Wahl erlauben, noch die Regel umstellen
        g.B.ChooseClass(ClassId.Hunter);
        g.B.SendChat("/klasse neu");
        g.B.SendChat("/klasse neu Anna");
        g.B.SendChat("/regel klassenrezepte aus");
        g.Idle(600);
        Assert.True(g.B.ChosenClass == ClassId.Tailor && !g.B.MayChooseClass && !g.A.MayChooseClass && g.A.Rules.ClassExclusiveRecipes, "nichts davon geht");

        Assert.True(g.Server.RunCommand("klasse neu Berta").Contains("Berta"), "die Konsole des Servers darf es");
        g.Wait(() => g.B.MayChooseClass, "Berta darf neu wählen");
    }

    [Test]
    public static void UnknownClassesAreRefusedOnTheWire()
    {
        var bytes = Protocol.Encode(new ChooseClassMsg(ClassId.Tailor));
        bytes[^1] = 200;
        bool refused = false;
        try { Protocol.Decode(bytes.AsSpan(4)); }
        catch (InvalidDataException) { refused = true; }
        Assert.True(refused, "eine erfundene Klasse wird nicht gelesen");
    }
}

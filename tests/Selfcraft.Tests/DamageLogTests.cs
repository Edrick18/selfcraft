using Selfcraft.Core.Client;
using Selfcraft.Core.Content.Modes;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Das Schadensprotokoll (Content/Modes): was ankommt, was die Rüstung abhielt, was man austeilt.</summary>
public static class DamageLogTests
{
    private static List<DamageLogMsg> Hits(GameClient c) => [.. c.DamageLog.Lines.Select(l => l.Hit)];

    [Test]
    public static void HungerRunsTogetherAndBlowsDoNot()
    {
        var log = new DamageLog();
        DamageLogMsg M(float amount, DamageCause cause, string who = "") => new(true, amount, 0, cause, who, false, false);
        for (int i = 0; i < 20; i++) log.Add(M(0.1f, DamageCause.Hunger), i * 0.5);
        log.Add(M(2, DamageCause.Creature, "Wolf"), 10);
        log.Add(M(2, DamageCause.Creature, "Wolf"), 10.4);
        log.Add(M(0.1f, DamageCause.Hunger), 11);
        log.Add(M(0.1f, DamageCause.Hunger), 30);
        Assert.Equal(4, log.Lines.Count, "einmal Hunger, zwei Bisse, später noch einmal Hunger");
        Assert.True(MathF.Abs(log.Lines[0].Hit.Amount - 2.1f) < 0.01f && log.Lines[0].Times == 21, "der Hunger zählt sich zusammen");
        Assert.True(log.Lines[1].Text.StartsWith("Erlitten (Wolf): 2 Schaden", StringComparison.Ordinal), log.Lines[1].Text);
        Assert.True(log.Lines[0].Text.StartsWith("Erlitten (Hunger): ", StringComparison.Ordinal), log.Lines[0].Text);
        for (int i = 0; i < 400; i++) log.Add(M(1, DamageCause.Fall), 40 + i);
        Assert.Equal(DamageLog.MaxLines, log.Lines.Count, "mehr hebt es nicht auf");
        foreach (var cause in Enum.GetValues<DamageCause>()) Assert.True(DamageLog.NameOf(cause) is "Sonstiges" == (cause == DamageCause.Command), $"{cause} hat ein Wort");
    }

    [Test]
    public static void ArmorAndFallsAreCountedOut()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        var from = g.A.StartPosition + new Vec3d(0, 0, 2);
        g.Server.AttackPlayerForTest("Anna", 2, from);
        g.Wait(() => Hits(g.A) is [{ Mine: true, Amount: 2, Stopped: 0, Cause: DamageCause.Creature }], "ohne Rüstung der ganze Biss");
        void Wear(Func<IEnumerable<ItemDef>, ItemDef> pick)
        {
            foreach (int slot in new[] { 0, 1, 2 })
                g.Server.SetArmorForTest("Anna", slot, pick(ItemRegistry.All.Where(d => d.Armor is { Protection: > 0 } && ArmorRules.SlotOf(d.Id) == slot).OrderBy(d => d.Armor!.Protection)).Id);
        }
        Wear(all => all.First());
        g.Wait(() => g.A.Armor.Count(a => !a.IsEmpty) >= 3, "gerüstet");
        g.Idle(1200); // nach einem Treffer schützt kurz die Schonfrist
        g.Server.AttackPlayerForTest("Anna", 6, from);
        g.Wait(() => Hits(g.A).Count == 2, "der zweite Biss");
        var hit = Hits(g.A)[1];
        Assert.True(hit.Stopped > 0.1f && MathF.Abs(hit.Amount + hit.Stopped - 6) < 0.02f, $"was ankam und was die Rüstung hielt, ist zusammen der Biss ({hit.Amount} + {hit.Stopped})");
        Wear(all => all.Last());
        g.Idle(1200);
        g.Server.AttackPlayerForTest("Anna", 0.3f, from);
        g.Wait(() => Hits(g.A).Count == 3, "auch ein Biss, von dem nichts ankam, steht da");
        Assert.True(Hits(g.A)[2] is { Mine: true, Amount: 0, Stopped: > 0.29f }, $"die Rüstung hielt alles ({Hits(g.A)[2]})");
        g.Server.HurtPlayerForTest("Anna", 1);
        g.Wait(() => Hits(g.A).Count == 4 && Hits(g.A)[3] is { Cause: DamageCause.Fall, Who: "" }, "ein Sturz ohne Gegenüber");
    }

    [Test]
    public static void BothSidesOfAFightAreTold()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        int id = g.Server.SpawnWildForTest(EntityKind.Wolf, g.A.StartPosition + new Vec3d(0, 0, -1.6));
        g.Wait(() => g.A.Entities.ContainsKey(id), "ein Wolf");
        string wolf = Creatures.Get(EntityKind.Wolf).Name;
        long next = Environment.TickCount64 + 5000;
        g.Wait(() =>
        {
            g.Server.SetHealthForTest("Anna", 15);
            if (Environment.TickCount64 > next) // der erste ist geflohen oder tot: ein neuer
            {
                id = g.Server.SpawnWildForTest(EntityKind.Wolf, g.A.StartPosition + new Vec3d(0, 0, -1.6));
                next = Environment.TickCount64 + 5000;
            }
            if (g.A.Entities.TryGetValue(id, out var e))
            {
                var to = e.Position - g.A.StartPosition;
                g.A.SendMove(g.A.StartPosition, (float)System.Math.Atan2(-to.X, -to.Z), 0, true);
                g.A.Attack(id);
            }
            Thread.Sleep(50);
            return Hits(g.A).Any(h => h is { Mine: false, Amount: > 0 } && h.Who == wolf) && Hits(g.A).Any(h => h is { Mine: true, Amount: > 0 } && h.Who == wolf);
        }, "ausgeteilt und eingesteckt", 40_000);
        Assert.True(Hits(g.A).All(h => h.Amount >= 0 && h.Amount <= 30), "vernünftige Zahlen");
    }
}

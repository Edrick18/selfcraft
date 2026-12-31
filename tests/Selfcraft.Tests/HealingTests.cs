using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;

namespace Selfcraft.Tests;

/// <summary>Heilmittel: das Gerüst der Wirkung (Sofortheilung, Heilung über Zeit, Grenzen) und die Anwendung auf dem Server.</summary>
public static class HealingTests
{
    private static Vitals Hurt(float health)
    {
        var v = new Vitals(new WorldSettings { HealthRegenSpeed = 0 }); // die natürliche Heilung soll die Zahlen nicht stören
        v.Health = health;
        return v;
    }

    [Test]
    public static void InstantHealingHealsAtOnceAndNeverBeyondTheMaximum()
    {
        var v = Hurt(5);
        float got = v.ApplyHeal(new HealInfo(3, 0, 0, 2));
        Assert.True(System.Math.Abs(got - 3) < 0.001f && System.Math.Abs(v.Health - 8) < 0.001f, "drei sofort");
        v.ApplyHeal(new HealInfo(100, 0, 0, 2));
        Assert.Equal(v.MaxHealth, v.Health, "nie über das Höchstleben");
    }

    [Test]
    public static void HealingOverTimeGivesExactlyItsPoolAndThenStops()
    {
        var v = Hurt(2);
        v.ApplyHeal(new HealInfo(0, 6, 12, 2));
        var damage = new List<(float, DamageCause)>();
        for (int i = 0; i < 6; i++) v.Tick(1, new VitalsInput(0, false, 15), damage);
        Assert.True(System.Math.Abs(v.Health - 5) < 0.05f, $"nach der Hälfte der Zeit drei von sechs, hatte {v.Health}");
        for (int i = 0; i < 10; i++) v.Tick(1, new VitalsInput(0, false, 15), damage);
        Assert.True(System.Math.Abs(v.Health - 8) < 0.05f, $"am Ende alle sechs, hatte {v.Health}");
        Assert.True(v.RegenPool == 0 && v.RegenSeconds == 0, "danach ist die Wirkung zu Ende");
    }

    [Test]
    public static void SeveralApplicationsStackUpToTheCapAndLastAsLongAsTheLongest()
    {
        var v = Hurt(1);
        for (int i = 0; i < 10; i++) v.ApplyHeal(new HealInfo(0, 5, 10 + i, 2));
        Assert.Equal(Healing.PoolCap, v.RegenPool, "höchstens so viel wartet");
        Assert.Equal(19f, v.RegenSeconds, "die längste bestimmt die Dauer");
    }

    [Test]
    public static void WarmthRaisesBodyTemperatureOnlyUpToNormal()
    {
        var v = Hurt(3);
        v.BodyTemperature = 34;
        v.ApplyHeal(new HealInfo(0, 0, 0, 2, Warmth: 2));
        Assert.Equal(36f, v.BodyTemperature, "zwei Grad wärmer");
        v.ApplyHeal(new HealInfo(0, 0, 0, 2, Warmth: 5));
        Assert.Equal(Vitals.NormalBodyTemperature, v.BodyTemperature, "nicht über normal");
    }

    [Test]
    public static void RespawnClearsTheRegeneration()
    {
        var v = Hurt(2);
        v.ApplyHeal(new HealInfo(0, 8, 20, 2));
        v.Respawn();
        Assert.True(v.RegenPool == 0 && v.RegenSeconds == 0, "nach dem Tod keine Wirkung mehr");
    }

    [Test]
    public static void RegenIsSavedAndRestored()
    {
        var v = Hurt(2);
        v.ApplyHeal(new HealInfo(0, 8, 20, 2));
        var data = PlayerData.From(new Vec3d(0, 0, 0), 0, 0, new Inventory(), v);
        var w = Hurt(2);
        data.ApplyTo(new Inventory(), w);
        Assert.True(System.Math.Abs(w.RegenPool - 8) < 0.001f && System.Math.Abs(w.RegenSeconds - 20) < 0.001f, "Wirkung bleibt über das Speichern");
    }

    [Test]
    public static void HealingItemsAreRegisteredWithValidEffects()
    {
        var seen = new HashSet<ushort>();
        int count = 0;
        foreach (var def in ItemRegistry.All.Where(d => d.Heal is not null))
        {
            count++;
            var h = def.Heal!;
            Assert.True(def.Id >= ItemIds.HealFrom && def.Id <= ItemIds.HealTo || MeadowItems.Is(def.Id) || h.Epoch >= Epoch.Electric && (OutfitItems.Ids.Contains(def.Id) || Selfcraft.Core.Content.LateIds.IsItem(def.Id)), $"{def.Name}: Kennung {def.Id} im Heilmittel-Bereich");
            Assert.True(seen.Add(def.Id), $"{def.Name}: Kennung doppelt");
            Assert.True(h.Instant >= 0 && h.Over >= 0 && h.Total > 0, $"{def.Name}: bringt Leben");
            Assert.True(h.Over == 0 || h.Seconds > 0, $"{def.Name}: Heilung über Zeit braucht eine Dauer");
            Assert.True(h.UseSeconds is >= 0.5f and <= 6, $"{def.Name}: Anwendungsdauer");
            Assert.True(h.Total <= Healing.PoolCap, $"{def.Name}: nicht mehr als der Vorrat fasst");
            Assert.True(h.Leftover == 0 || ItemRegistry.Exists(h.Leftover), $"{def.Name}: Rest-Gegenstand existiert");
            Assert.True(h.Alcohol is >= 0 and <= 1, $"{def.Name}: Rausch");
            Assert.True(h.Uses >= 1, $"{def.Name}: Anwendungen");
            Assert.True(def.Food is null, $"{def.Name}: ein Heilmittel ist keine Nahrung");
        }
        Assert.True(count >= 1, "es gibt Heilmittel");
    }

    [Test]
    public static void AppliedItemHealsOnlyWhenHurtAndUsesTheItemUp()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-heal-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var server = new GameServer(MechanicsTests.Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            Assert.Eventually(() => a.World.HasChunk(a.StartPosition.ToBlockPos().Chunk) && a.Stats is not null, Pump, "Chunk und Werte");
            server.ClearInventoryForTest("Anna");
            server.SetSlotForTest("Anna", 0, new ItemStack(ItemIds.LinenBandage, 3));
            a.SelectSlot(0);
            Assert.Eventually(() => a.Inventory.SelectedStack.Count == 3, Pump, "Verbände da");
            a.Eat();
            Thread.Sleep(300);
            a.Poll(_ => { });
            Assert.Equal(3, a.Inventory.SelectedStack.Count, "bei vollem Leben bleibt er liegen");
            server.SetHealthForTest("Anna", 4);
            Assert.Eventually(() => a.Stats is { Health: < 4.6f }, Pump, "verletzt");
            // Wer beim Anlegen getroffen wird oder loslässt, verliert nichts: Erst der fertige Verband meldet sich beim Server
            server.AttackPlayerForTest("Anna", 0.5f, a.StartPosition);
            Assert.Eventually(() => a.Stats is { Health: < 4f }, Pump, "getroffen");
            Assert.Equal(3, a.Inventory.SelectedStack.Count, "der Treffer kostet keinen Verband");
            a.Eat();
            Assert.Eventually(() => a.Inventory.SelectedStack.Count == 2 && a.Stats is { Health: > 6.4f, Regen: > 1.5f }, Pump, "drei sofort, zwei warten");
            Thread.Sleep(1000); // Pause zwischen zwei Anwendungen
            a.Eat();
            Assert.Eventually(() => a.Inventory.SelectedStack.Count == 1 && a.Stats is { Regen: > 2.5f }, Pump, "zweiter Verband häuft sich");
        }
        finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
    }
}

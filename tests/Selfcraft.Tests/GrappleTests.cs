using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Wurfhaken: woran er hält, Flug, Klettern am Seil, Einholen, Landrechte und Spielstand.</summary>
public static class GrappleTests
{
    private static readonly Vec3d Eye = new(0.5, 41.62, 0.5);

    /// <summary>Boden bei 40, im Osten ab x = 6 eine Wand bis <paramref name="top"/> (oberster Block).</summary>
    private static ChunkMap Wall(int top, ushort id = BlockIds.Stone)
    {
        var map = SpanSite.Empty();
        SpanSite.Fill(map, -8, 39, -8, 20, 39, 8, BlockIds.Stone);
        SpanSite.Fill(map, 6, 40, -8, 12, top, 8, id);
        return map;
    }

    private static Vec3d Aim(double up) => new Vec3d(Math.Cos(up), Math.Sin(up), 0);

    /// <summary>Alle Würfe von flach bis steil, die Halt finden.</summary>
    private static List<HookRope> Catches(ChunkMap map)
    {
        var all = new List<HookRope>();
        for (double up = -0.3; up < 1.5; up += 0.01)
            if (HookRope.Throw(map, 1, Eye, Aim(up)).Hook is { } hook) all.Add(hook);
        return all;
    }

    [Test]
    public static void ItCatchesOnlyOnFirmTopEdges()
    {
        var map = Wall(46);
        var hooks = Catches(map);
        Assert.True(hooks.Count > 5 && hooks.TrueForAll(h => h.Edge == new BlockPos(6, 46, 0) && h.Facing == 1), $"immer an der Kante ({hooks.Count} Würfe)");
        Assert.True(hooks[0].Length == 7 && hooks[0].Top == new BlockPos(5, 46, 0), "das Seil reicht bis zum Boden");
        Assert.True(HookRope.Throw(map, 1, Eye, Aim(0)).Hook is null, "mitten in der Wand hält er nicht");
        foreach (ushort loose in (ushort[])[BlockIds.Leaves, BlockIds.Sand, BlockIds.Gravel, BlockIds.Chest]) Assert.True(Catches(Wall(46, loose)).Count == 0, $"{BlockRegistry.Get(loose).Name} gibt keinen Halt");
        // unter einem Vorsprung fehlt der Platz zum Hinaufsteigen
        SpanSite.Fill(map, 6, 48, -8, 12, 48, 8, BlockIds.Stone);
        Assert.True(Catches(map).TrueForAll(h => h.Edge.Y == 48), "unter dem Vorsprung nicht, obenauf schon");
        Assert.True(Catches(Wall(39 + HookRope.Rope + 4)).Count == 0, "zu hoch für das Seil");
        // in der Luft kehrt er am Ende des Seils um
        var (at, time, none) = HookRope.Throw(SpanSite.Empty(), 1, Eye, Aim(0.5));
        Assert.True(none is null && (at - Eye).Length <= HookRope.Rope && time is > 0.4 and < 3, "so lang ist das Seil");
    }

    [Test]
    public static void OneClimbsTheRopeUpAndDown()
    {
        foreach (int facing in Enumerable.Range(0, 4))
        {
            var map = SpanSite.Empty();
            SpanSite.Fill(map, -12, 39, -12, 12, 39, 12, BlockIds.Stone);
            var (dx, dz) = Facings.Dir(facing);
            var edge = new BlockPos(dx * 3, 47, dz * 3);
            SpanSite.Fill(map, edge.X - Math.Abs(dz) * 2 + Math.Min(0, dx * 3), 40, edge.Z - Math.Abs(dx) * 2 + Math.Min(0, dz * 3), edge.X + Math.Abs(dz) * 2 + Math.Max(0, dx * 3), 47, edge.Z + Math.Abs(dx) * 2 + Math.Max(0, dz * 3), BlockIds.Stone);
            var hook = HookRope.At(map, 1, edge, facing);
            Assert.True(hook is { Length: 8 }, $"{facing}: hängt bis zum Boden");
            map.Spans.Put(hook!);
            var body = new PlayerBody { Position = new(0.5, 40.01, 0.5), Yaw = Math.Atan2(-dx, -dz) };
            double seconds = 0;
            while (seconds < 20 && !(body.OnGround && body.Position.Y > 47.9 && map.Spans.Hooks.Count == 1)) { body.Step(map, new MoveInput(1, 0, false, false, false), 1.0 / 60); seconds += 1.0 / 60; }
            Assert.True(body.Position.Y >= 48 - 1e-6 && seconds is > 1.5 and < 15, $"{facing}: oben nach {seconds:0.0} s ({body.Position})");
            // rückwärts über die Kante: Er hält sich am Seil und lässt sich hinab, ohne zu fallen
            var down = new PlayerBody { Position = hook!.Top.Center with { Y = 46.5 }, Yaw = body.Yaw };
            double fastest = 0;
            for (int i = 0; i < 60 * 8 && !down.OnGround; i++)
            {
                down.Step(map, new MoveInput(0, 0, false, false, true), 1.0 / 60);
                fastest = Math.Min(fastest, down.Velocity.Y);
            }
            Assert.True(down.OnGround && Math.Abs(down.Position.Y - 40) < 0.02 && fastest > -6, $"{facing}: abgeseilt ({fastest:0.0}, {down.Position})");
        }
    }

    [Test]
    public static void MessagesCarryHookAndFlight()
    {
        var hook = new HookRope(3, new(-5, 70, 9), 2, 11);
        Assert.Equal(hook, SpanSite.Sent(new HookMsg(hook)).Hook, "Haken");
        var flight = new HookFlightMsg(2, new(1, 2, 3), new(0, 1, 0), 0.75f, true);
        Assert.Equal(flight, SpanSite.Sent(flight), "Flug");
    }

    // ---------------- Im Spiel ----------------

    /// <summary>Anna steht unten in der Schlucht, sechs Blöcke vor der Ostwand.</summary>
    private static Vec3d Below(SmokeTests.Rig rig)
    {
        SpanSite.Canyon(rig, 9);
        var at = new Vec3d(rig.Feet.X + 3.5, rig.Feet.Y - SpanSite.Deep, rig.Feet.Z + 0.5);
        rig.Anna.SendMove(at, 0, 0);
        rig.Until(() => rig.Server.PositionForTest("Anna") is { } p && (p - at).Length < 0.01, "unten");
        return at;
    }

    private static Vec3d Good(GameClient client, Vec3d feet)
    {
        for (double up = 0.2; up < 1.4; up += 0.01)
            if (HookRope.Throw(client.World, 1, feet + new Vec3d(0, PlayerBody.EyeHeight, 0), Aim(up)).Hook is not null && HookRope.Throw(client.World, 1, feet + new Vec3d(0, PlayerBody.EyeHeight, 0), Aim(up + 0.02)).Hook is not null) return Aim(up + 0.01);
        Assert.True(false, "ein Wurf, der hält");
        return default;
    }

    [Test]
    public static void ThrowClimbAndBringItIn() => SmokeTests.In(dir =>
    {
        using var rig = new SmokeTests.Rig(dir, two: true);
        var feet = Below(rig);
        var bernd = rig.Bernd!;
        rig.Hold("Anna", rig.Anna, new ItemStack(SpanIds.Grapple, 1));
        // ein Fehlwurf kommt zurück
        rig.Anna.SpanDo(SpanAct.Throw, look: new(0, 1, 0));
        rig.Until(() => rig.Anna.Inventory[0].IsEmpty && bernd.HookFlights.Count == 1, "er fliegt, auch bei Bernd");
        rig.Until(() => rig.Anna.Inventory[0].Id == SpanIds.Grapple, "und ist wieder da");
        rig.Anna.SpanDo(SpanAct.Throw, look: Good(rig.Anna, feet));
        rig.Until(() => rig.Anna.World.Spans.Hooks.Count == 1 && bernd.World.Spans.Hooks.Count == 1, "er hält");
        var hook = rig.Anna.World.Spans.Hooks.First();
        Assert.True(hook.Edge == rig.Feet.Offset(9, -1, 0) && hook.Length == SpanSite.Deep && rig.Anna.Inventory[0].IsEmpty, $"an der Kante ({hook})");

        var anna = new SpanSite.Walker(rig.Anna, feet);
        anna.Go(SpanSite.East);
        rig.Until(() => { anna.Step(); return anna.Body.Position.Y > feet.Y + 3; }, "am Seil hinauf");
        anna.Halt();
        // solange jemand daran hängt, holt ihn keiner ein
        bernd.SendMove(feet, 0, 0);
        rig.Until(() => { anna.Step(); return (rig.Server.PositionForTest("Bernd")!.Value - feet).Length < 0.01; }, "Bernd unten");
        double hangs = anna.Body.Position.Y;
        bernd.SpanDo(SpanAct.TakeHook, hook.Id);
        var until = DateTime.UtcNow.AddSeconds(0.6);
        rig.Until(() => { anna.Step(); return DateTime.UtcNow > until; }, "eine Weile");
        Assert.True(rig.Server.SpansForTest(s => s.Hooks.Count) == 1 && Math.Abs(anna.Body.Position.Y - hangs) < 0.05, "sie hängt, der Haken bleibt");
        anna.Go(SpanSite.East);
        rig.Until(() => { anna.Step(); return anna.Body.OnGround && anna.Body.Position.Y >= rig.Feet.Y - 0.01; }, "oben");
        Assert.True(rig.Anna.Stats is null || rig.Anna.Stats.Health >= rig.Anna.Stats.MaxHealth - 0.01f, "ohne Fallschaden");
        anna.Halt();
        rig.Until(() => { anna.Step(); return rig.Server.PositionForTest("Anna")!.Value.Y >= rig.Feet.Y - 0.01; }, "auch beim Server");
        rig.Anna.SpanDo(SpanAct.TakeHook, hook.Id);
        rig.Until(() => rig.Anna.Count(SpanIds.Grapple) == 1 && bernd.World.Spans.Hooks.Count == 0, "eingeholt");

        // zum Abseilen: den Block an der Kante anklicken, er sitzt sofort
        rig.Anna.SpanDo(SpanAct.Throw, look: (rig.Feet.Offset(9, -1, 0).Center with { Y = rig.Feet.Y } - anna.Body.Position - new Vec3d(0, PlayerBody.EyeHeight, 0)).Normalized());
        rig.Until(() => rig.Anna.World.Spans.Hooks.Count == 1, "von Hand eingehängt");
        // der Halt bricht weg: Der Haken fällt
        rig.Server.SetBlocks((rig.Anna.World.Spans.Hooks.First().Edge, BlockIds.Air));
        rig.Until(() => rig.Anna.World.Spans.Hooks.Count == 0 && rig.Server.LooseItemCount(SpanIds.Grapple) + rig.Anna.Count(SpanIds.Grapple) == 1, "ohne Kante fällt er");
    });

    [Test]
    public static void ItSurvivesARestartAndRespectsClaims() => SmokeTests.In(dir =>
    {
        HookRope hook;
        using (var rig = new SmokeTests.Rig(dir, two: true))
        {
            var feet = Below(rig);
            var bernd = rig.Bernd!;
            rig.Hold("Anna", rig.Anna, new ItemStack(SpanIds.Grapple, 1));
            rig.Anna.SpanDo(SpanAct.Throw, look: Good(rig.Anna, feet));
            rig.Until(() => rig.Anna.World.Spans.Hooks.Count == 1, "Annas Haken");
            hook = rig.Anna.World.Spans.Hooks.First();
            // Anna beansprucht das Ufer über sich
            var edge = rig.Feet.Offset(9, 0, 0);
            rig.Anna.SendMove(new(edge.X + 0.5, edge.Y, edge.Z + 0.5), 0, 0);
            rig.Until(() => rig.Server.PositionForTest("Anna")!.Value.ToBlockPos() == edge, "oben");
            foreach (string line in (string[])["/land claim new", "/land claim start", "/land claim end", "/land claim grow east 3", "/land claim grow west 1", "/land claim grow south 3", "/land claim grow north 3",
                         "/land claim grow up 4", "/land claim grow down 3", "/land claim add", "/land claim save Ufer"]) rig.Anna.SendChat(line);
            rig.Until(() => rig.Server.ClaimOwnerForTest(edge.Offset(0, -1, 2)) == "Anna", "beansprucht");
            var at = feet with { Z = feet.Z + 2 };
            bernd.SendMove(at, 0, 0);
            rig.Until(() => (rig.Server.PositionForTest("Bernd")!.Value - at).Length < 0.01, "Bernd unten");
            rig.Hold("Bernd", bernd, new ItemStack(SpanIds.Grapple, 1));
            bernd.SpanDo(SpanAct.Throw, look: Good(bernd, at));
            rig.Until(() => bernd.Inventory[0].IsEmpty, "er fliegt");
            rig.Until(() => bernd.Count(SpanIds.Grapple) == 1, "und rutscht auf fremdem Land ab");
            Assert.True(rig.Server.SpansForTest(s => s.Hooks.Count) == 1, "nur Annas Haken hängt");
            // wer mitten im Wurf geht, verliert ihn nicht
            bernd.SpanDo(SpanAct.Throw, look: new(0, 1, 0));
            rig.Until(() => bernd.Inventory[0].IsEmpty, "fliegt wieder");
            bernd.Dispose();
            rig.Until(() => rig.Server.PositionForTest("Bernd") is null, "Bernd ist weg");
        }
        using var server = new GameServer(MechanicsTests.Options(dir));
        server.Start();
        using var client = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10));
        Assert.Eventually(() => client.World.Spans.Hooks.Count == 1 && client.Count(SpanIds.Grapple) == 1, () => client.Poll(_ => { }), "Haken und Gepäck sind gespeichert", 15000);
        var again = client.World.Spans.Hooks.First();
        Assert.True((again.Edge, again.Facing, again.Length) == (hook.Edge, hook.Facing, hook.Length), "an derselben Stelle");
    });
}

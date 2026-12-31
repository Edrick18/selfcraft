using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using Game = Selfcraft.Tests.BagServerTests.Game;

namespace Selfcraft.Tests;

/// <summary>Die sechs Akkugeräte im Server: jedes tut seine eine Arbeit, kostet Ladung und nimmt mit Schleichen nur den getroffenen Block.</summary>
public static class EpochToolsTests
{
    private static ItemStack S(ushort id, int count = 1, int data = 0) => new(id, count, data);

    private static void Look(Game g, BlockPos feet, BlockPos at, bool sneak = false)
    {
        var from = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        g.A.SendChat(FormattableString.Invariant($"/tp {from.X} {from.Y} {from.Z}"));
        g.Wait(() => g.Server.PositionForTest("Anna") is { } p && (p - from).Length < 0.01, "steht dort");
        double x = at.X + 0.5 - from.X, y = at.Y + 0.5 - from.Y - 1.62, z = at.Z + 0.5 - from.Z;
        g.A.SendMove(from, MathF.Atan2((float)-x, (float)-z), (float)Math.Atan2(y, Math.Sqrt(x * x + z * z)), sneak);
        g.Idle(200);
    }

    private static void Hold(Game g, ushort tool, int used = 0, params ItemStack[] more)
    {
        g.Fresh();
        for (int i = 0; i < more.Length; i++) g.Set(5 + i, more[i]);
        g.Set(0, S(tool, 1, used));
        g.A.SelectSlot(0);
        g.Idle(150);
    }

    private static void Break(Game g, BlockPos at)
    {
        g.A.RequestBreak(at);
        g.Wait(() => g.Block(at) == BlockIds.Air, "abgebaut");
        g.Idle(300);
    }

    private static void Set(Game g, IEnumerable<(BlockPos At, ushort Id)> blocks)
    {
        var list = blocks.ToArray();
        g.Server.SetBlocks(list);
        g.Wait(() => list.All(b => g.Block(b.At) == b.Id), "gebaut");
    }

    private static IEnumerable<(BlockPos, ushort)> Wall(BlockPos middle, ushort id, int deep = 1) =>
        from x in Enumerable.Range(-1, 3) from y in Enumerable.Range(-1, 3) from z in Enumerable.Range(0, deep) select (middle.Offset(x, y, -z), id);

    private static int Left(Game g, IEnumerable<(BlockPos At, ushort Id)> blocks) => blocks.Count(b => g.Block(b.At) != BlockIds.Air);

    [Test]
    public static void SpadeDigsAWholeFace()
    {
        using var g = new Game();
        var at = g.Feet.Offset(0, 1, -3);
        var dirt = Wall(at, BlockIds.Dirt, 2).ToArray();
        Set(g, dirt);
        Hold(g, EpochIds.Spade);
        Look(g, g.Feet, at);
        Break(g, at);
        g.Wait(() => Left(g, dirt) == 9, "die vordere Fläche ist weg, die hintere steht");
        g.Wait(() => g.A.Inventory[0].Data == 9, "neun Schläge Ladung");
        // mit Schleichen nur der eine
        Set(g, dirt);
        Hold(g, EpochIds.Spade);
        Look(g, g.Feet, at, sneak: true);
        Break(g, at);
        Assert.Equal(17, Left(g, dirt), "mit Schleichen einer");
        // leer: nur noch die Hand
        Set(g, dirt);
        Hold(g, EpochIds.Spade, EpochTools.SpadeCharge);
        Look(g, g.Feet, at);
        g.A.RequestBreak(at);
        g.Idle(800);
        Assert.True(Left(g, dirt) >= 17 && g.A.Inventory[0] is { Id: EpochIds.Spade, Data: EpochTools.SpadeCharge }, "leer nimmt er nichts mit und bleibt ganz");
    }

    [Test]
    public static void BrushcutterMowsButLeavesYoungCrops()
    {
        using var g = new Game();
        var at = g.Feet.Offset(0, 0, -3);
        var field = (from x in Enumerable.Range(-2, 5) from z in Enumerable.Range(-2, 5) select (At: at.Offset(x, 0, z), Id: BlockIds.TallGrass)).ToArray();
        Set(g, field.Select(b => (b.At.Offset(0, -1, 0), BlockIds.Grass)));
        Set(g, field);
        Hold(g, EpochIds.Brushcutter);
        Look(g, g.Feet.Offset(0, 0, 1), at);
        g.A.RequestBreak(at);
        g.Wait(() => field.Count(b => g.Block(b.At) == BlockIds.TallGrass) == 4, "rund um den Treffer gemäht, nur die Ecken stehen");
        Assert.Equal(EpochIds.Brushcutter, g.A.Inventory[0].Id, "das Gerät bleibt in der Hand");
        g.Wait(() => g.A.Inventory[0].Data == 21, "jeder Büschel ein Schlag");
        var crop = Farming.Crops[0];
        Assert.True(EpochTools.Mows(crop.RipeStage) && !EpochTools.Mows((ushort)(crop.RipeStage - 1)), "nur reife Feldfrüchte");
    }

    [Test]
    public static void HedgeTrimmerTakesTheWholeBush()
    {
        using var g = new Game();
        var at = g.Feet.Offset(0, 1, -3);
        var bush = Wall(at, BlockIds.Leaves, 3).ToArray();
        Set(g, bush);
        Hold(g, EpochIds.HedgeTrimmer);
        Look(g, g.Feet, at);
        Break(g, at);
        int left = Left(g, bush);
        Assert.True(left <= 27 - 1 - ToolRules.ShearExtra - 3, $"mehr als die Schere, stehen noch {left}");
        Set(g, bush);
        Hold(g, EpochIds.HedgeTrimmer);
        Look(g, g.Feet, at, sneak: true);
        Break(g, at);
        Assert.Equal(26, Left(g, bush), "mit Schleichen eines");
    }

    [Test]
    public static void GrinderCutsWholeRockOnlyWithADisc()
    {
        using var g = new Game();
        var at = g.Feet.Offset(0, 1, -3);
        int Whole() => g.Server.LooseItemCount(BlockIds.Limestone) + g.A.Inventory.CountOf(BlockIds.Limestone);
        Set(g, [(at, BlockIds.Limestone)]);
        Hold(g, EpochIds.Grinder);
        Look(g, g.Feet, at);
        Break(g, at);
        Assert.Equal(0, Whole(), "ohne Scheibe zerfällt er");
        Set(g, [(at, BlockIds.Limestone)]);
        Hold(g, EpochIds.Grinder, 0, S(EpochIds.DiamondDisc));
        Look(g, g.Feet, at);
        Break(g, at);
        g.Wait(() => Whole() == 1, "mit Scheibe kommt der Block ganz heraus");
    }

    [Test]
    public static void DriverUnscrewsAndTurns()
    {
        using var g = new Game();
        var at = g.Feet.Offset(0, 0, -2);
        ushort engine = Facings.Make(BlockIds.SteamEngine, 0);
        Set(g, [(at, engine)]);
        Hold(g, EpochIds.Driver);
        Look(g, g.Feet, at, sneak: true);
        g.A.UseBlock(at, sneak: true);
        g.Wait(() => g.Block(at) == Facings.Make(BlockIds.SteamEngine, 1), "eine Vierteldrehung");
        Look(g, g.Feet, at);
        Break(g, at);
        g.Wait(() => g.Server.LooseItemCount(BlockIds.SteamEngine) + g.A.Inventory.CountOf(BlockIds.SteamEngine) == 1, "abgeschraubt");
        Assert.True(EpochTools.Unscrews(EpochIds.Induction) && EpochTools.Unscrews(EpochIds.RubberBelt) && !EpochTools.Unscrews(BlockIds.Stone), "löst Verschraubtes, keinen Fels");
        Assert.True(EpochTools.CanSpin(EpochIds.Induction) && !EpochTools.CanSpin(EpochIds.RubberUp), "Schrägen dreht er nicht");
    }

    [Test]
    public static void CoreDrillGoesDeepWithACrown()
    {
        using var g = new Game();
        // in den gewachsenen Fels unter dem Startplatz: eine Reihe ganz aus Gestein, gleich welcher Art
        var feet = g.Feet;
        g.A.SendChat(FormattableString.Invariant($"/tp {feet.X + 0.5} {feet.Y - 14} {feet.Z + 0.5}"));
        BlockPos? found = null;
        bool Rock(BlockPos p) => g.A.World.HasChunk(p.Chunk) && ElectricItems.Drills(g.Block(p));
        g.Wait(() =>
        {
            for (int dy = -20; dy <= -10 && found is null; dy++)
            for (int dz = -6; dz <= 6 && found is null; dz++)
            for (int dx = -6; dx <= 4 && found is null; dx++)
                if (Enumerable.Range(-1, 9).All(i => Rock(feet.Offset(dx + i, dy + 1, dz)))) found = feet.Offset(dx, dy, dz);
            return found is not null;
        }, "eine Reihe Fels");
        var stand = found!.Value;
        var first = stand.Offset(1, 1, 0);
        ushort[] was = [.. Enumerable.Range(0, 7).Select(i => g.Block(first.Offset(i, 0, 0)))];
        Set(g, [(stand, BlockIds.Air), (stand.Offset(0, 1, 0), BlockIds.Air), (stand.Offset(0, -1, 0), BlockIds.Planks)]);
        int Gone() => Enumerable.Range(0, 7).TakeWhile(i => g.Block(first.Offset(i, 0, 0)) == BlockIds.Air).Count();

        Hold(g, EpochIds.CoreDrill);
        Look(g, stand, first);
        Break(g, first);
        Assert.Equal(1, Gone(), "ohne Krone nur der eine");
        Set(g, was.Select((id, i) => (first.Offset(i, 0, 0), id)));
        Hold(g, EpochIds.CoreDrill, 0, S(EpochIds.DiamondCrown, 4));
        Look(g, stand, first);
        Break(g, first);
        g.Wait(() => Gone() == 1 + EpochTools.CoreDepth, "mit Krone fünf Blöcke weiter");
        Assert.Equal(1 + EpochTools.CoreDepth, g.A.Inventory[0].Data, "je Block ein Schlag");
    }
}

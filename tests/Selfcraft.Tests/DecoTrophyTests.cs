using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Paket Bauen und Deko, Teil „Trophy“: Geweihhalterung, Heuballen, Galionsfigur, ausgestopfte Fische.</summary>
public static class DecoTrophyTests
{
    private static ItemStack S(ushort id, int count = 1) => new(id, count);

    private static ItemStack[] Grid(params (int Slot, ItemStack Stack)[] cells)
    {
        var grid = new ItemStack[9];
        foreach (var (slot, stack) in cells) grid[slot] = stack;
        return grid;
    }

    private static ItemStack In(BagServerTests.Game g, BlockPos pos, int slot) => g.Server.ContainerSlotsForTest(pos)[slot];

    private static void Use(BagServerTests.Game g, BlockPos pos) => g.A.UseBlock(pos, false);

    private static ushort[] Listed() => [.. ItemCatalog.Listed.Select(d => d.Id)];

    // ---------------- Geweihhalterung ----------------

    [Test]
    public static void TheMountsAreMadeOfBoardsAndLeather()
    {
        var b = S(Recipes.AnyBoard);
        var l = S(ItemIds.Leather);
        Assert.Equal(S(TrophyIds.MountOf(0)), Recipes.Match(Grid((0, b), (2, b), (4, l), (6, b), (8, b)))?.Output ?? default, "eckig");
        Assert.Equal(S(TrophyIds.MountOf(1)), Recipes.Match(Grid((1, b), (3, b), (4, l), (5, b), (7, b)))?.Output ?? default, "Raute");
        Assert.Equal(S(TrophyIds.MountOf(2)), Recipes.Match(Grid((0, b), (2, b), (3, b), (4, l), (5, b)))?.Output ?? default, "Schild");

        var listed = Listed();
        for (int shape = 0; shape < TrophyIds.Shapes; shape++)
        {
            ushort id = TrophyIds.MountOf(shape);
            Assert.True(listed.Contains(id) && !listed.Contains((ushort)(id + 1)) && !listed.Contains((ushort)(id + 3)), "nur nach Norden im Katalog");
        }
        foreach (ushort id in new[] { ItemIds.Antler, ItemIds.Stick })
            Assert.Equal(id == ItemIds.Antler, TrophyIds.Mountable(id), ItemRegistry.Get(id).Name);
        Assert.True(ItemRegistry.All.Any(d => TrophyIds.Mountable(d.Id) && d.Shield is not null), "Schilde");
        Assert.True(ItemRegistry.All.Any(d => TrophyIds.Mountable(d.Id) && d.Tool is { Kind: ToolKind.Sword }), "Schwerter");
        Assert.True(ItemRegistry.All.Any(d => TrophyIds.Mountable(d.Id) && Hunting.IsBow(d.Id)), "Bögen");
        Assert.True(!ItemRegistry.All.Any(d => TrophyIds.Mountable(d.Id) && d.Tool is { Kind: ToolKind.Pickaxe }), "keine Spitzhacken");
    }

    [Test]
    public static void TheMountHoldsAPieceAndFallsWithItsWall()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        var wall = g.Feet.Offset(3, 0, -1);
        var pos = wall.Offset(0, 0, 1);
        g.Set(0, S(TrophyIds.MountOf(2)));
        g.A.SelectSlot(0);
        g.A.RequestPlace(pos);
        g.Idle();
        Assert.Equal(BlockIds.Air, g.Block(pos), "ohne Wand nicht");

        g.Server.SetBlocks([(wall, BlockIds.Planks)]);
        g.Wait(() => g.Block(wall) == BlockIds.Planks, "Wand steht");
        g.Set(0, S(TrophyIds.MountOf(2)));
        g.A.RequestPlace(pos, face: 4);
        g.Wait(() => g.Block(pos) == TrophyIds.MountOf(2), "hängt an der Nordwand");

        g.Set(0, S(ItemIds.Stick, 3));
        Use(g, pos);
        g.Idle();
        Assert.True(In(g, pos, 0).IsEmpty, "Stöcke kommen nicht daran");

        g.Set(0, S(ItemIds.Antler, 2));
        Use(g, pos);
        g.Wait(() => In(g, pos, 0).Id == ItemIds.Antler && g.A.Inventory[0].Count == 1, "ein Geweih hängt");
        g.Wait(() => g.A.Displays.TryGetValue(pos, out var shown) && shown[0].Id == ItemIds.Antler, "zu sehen");
        Assert.True(Models.Shown(g.Block(pos), [S(ItemIds.Antler)]).Count > 5, "Geweih als Körper");

        g.Set(0, default);
        Use(g, pos);
        g.Wait(() => In(g, pos, 0).IsEmpty && g.A.Inventory[0].Id == ItemIds.Antler, "wieder abgenommen");
        Use(g, pos);
        g.Wait(() => In(g, pos, 0).Id == ItemIds.Antler, "wieder daran");

        g.A.RequestBreak(wall);
        g.Wait(() => g.Block(pos) == BlockIds.Air, "ohne Wand fällt sie");
        g.Wait(() => g.Everywhere(TrophyIds.MountOf(2)) == 1 && g.Everywhere(ItemIds.Antler) == 1, "Halterung und Geweih");
    }

    // ---------------- Heuballen ----------------

    [Test]
    public static void HayBalesTakeTwiceTheGrassOfAStrawMatAndLieSideways()
    {
        var one = S(ItemIds.DryGrass);
        var two = S(ItemIds.DryGrass, 2);
        Assert.Equal(S(TrophyIds.Hay), Recipes.Match(Grid((0, two), (1, two), (3, two), (4, two)))?.Output ?? default, "zwei je Feld: Ballen");
        Assert.True(Recipes.Match(Grid((0, one), (1, one), (3, one), (4, one)))?.Output.Id == Decor.StrawMat, "eins je Feld: Schilfmatte");
        Assert.Equal(S(ItemIds.DryGrass, 8), Recipes.Match(Grid((4, S(TrophyIds.Hay))))?.Output ?? default, "zurück in acht");
        Assert.True(Listed().Contains(TrophyIds.Hay) && !Listed().Contains(TrophyIds.HayNs) && !Listed().Contains(TrophyIds.HayWe), "ein Eintrag");
        Assert.Equal(TrophyIds.HayWe, TrophyIds.HayPlaced(TrophyIds.Hay, 0), "an die Ostseite: Ost–West");
        Assert.Equal(TrophyIds.HayNs, TrophyIds.HayPlaced(TrophyIds.Hay, 4), "an die Südseite: Nord–Süd");
        Assert.Equal(TrophyIds.Hay, TrophyIds.HayPlaced(TrophyIds.Hay, 2), "oben drauf: aufrecht");

        using var g = new BagServerTests.Game();
        g.Fresh();
        var wall = g.Feet.Offset(3, 0, 0);
        g.Server.SetBlocks([(wall, BlockIds.Planks)]);
        g.Wait(() => g.Block(wall) == BlockIds.Planks, "Wand");
        var pos = wall.Offset(-1, 0, 0);
        g.Set(0, S(TrophyIds.Hay));
        g.A.SelectSlot(0);
        g.A.RequestPlace(pos, face: 1);
        g.Wait(() => g.Block(pos) == TrophyIds.HayWe, "liegt");
        g.A.RequestBreak(pos);
        g.Wait(() => g.Block(pos) == BlockIds.Air && g.Everywhere(TrophyIds.Hay) == 1, "abgebaut: ein Ballen");
    }

    // ---------------- Galionsfigur ----------------

    private static ushort ToolOf(ToolKind kind) => ItemRegistry.All.First(d => d.Tool is { } t && t.Kind == kind && d.Id != 0).Id;

    [Test]
    public static void FigureheadsAreCarvedWithFourToolsAndNotMirrored()
    {
        ushort a = ToolOf(ToolKind.Axe), s = ToolOf(ToolKind.Saw), h = ToolOf(ToolKind.Hammer), c = ToolOf(ToolKind.Chisel), log = BlockIds.Log;
        ItemStack[][] rows =
        [
            Row(s, h, a, c, 2), Row(a, h, s, c, 2), Row(h, a, c, s, 2), Row(a, h, c, s, 3), Row(h, s, c, a, 2),
        ];
        for (int k = 0; k < rows.Length; k++)
            Assert.Equal(S((ushort)(TrophyIds.Figurehead + k)), Recipes.Match(rows[k])?.Output ?? default, ItemRegistry.Get((ushort)(TrophyIds.Figurehead + k)).Name);
        Assert.True(Recipes.Match(Row(a, h, c, s, 2))?.Output.Id != TrophyIds.Figurehead + 3, "der Schädel braucht drei Stämme je Feld");
        var listed = Listed();
        for (ushort id = TrophyIds.Figurehead; id < TrophyIds.FigureheadEnd; id++)
        {
            Assert.True(listed.Contains(id), "im Katalog");
            Assert.True(Models.Shown(id, [S(id)]).Count > 100, "geschnitzt, nicht ein paar Klötze");
        }

        ItemStack[] Row(ushort top0, ushort top2, ushort low0, ushort low2, int logs) =>
            Grid((0, S(top0)), (1, S(log, logs)), (2, S(top2)), (3, S(low0)), (4, S(log, logs)), (5, S(low2)));
    }

    /// <summary>Das Vorstag läuft in der Bootsmitte von (14, −42) schräg hinauf zum Mast: Die Figur bleibt davor, auch mit Ohren und Haar.</summary>
    [Test]
    public static void NoFigureheadReachesIntoTheForestay()
    {
        var found = new List<string>();
        for (ushort id = TrophyIds.Figurehead; id < TrophyIds.FigureheadEnd; id++)
        {
            var m = Meshed(Models.FigureheadOnBow(id));
            float worst = float.MinValue, back = float.MinValue;
            string at = "";
            for (int q = 0; q < m.VertexCount / 4; q++)
                for (int i = 0; i <= 8; i++)
                for (int j = 0; j <= 8; j++)
                {
                    System.Numerics.Vector3 At(int c) => new System.Numerics.Vector3(m.Positions[(q * 4 + c) * 3], m.Positions[(q * 4 + c) * 3 + 1], m.Positions[(q * 4 + c) * 3 + 2]) * 16;
                    var p = System.Numerics.Vector3.Lerp(System.Numerics.Vector3.Lerp(At(0), At(1), i / 8f), System.Numerics.Vector3.Lerp(At(3), At(2), i / 8f), j / 8f)
                            + new System.Numerics.Vector3(8);
                    back = MathF.Max(back, p.Z);
                    if (MathF.Abs(p.X) < 1.2f && p.Y > 13.6f && p.Z - (-42 + (p.Y - 14) * 0.424f) > worst) { worst = p.Z - (-42 + (p.Y - 14) * 0.424f); at = $"bei ({p.X:0.0}, {p.Y:0.0}, {p.Z:0.0})"; }
                }
            if (worst > -0.2f) found.Add($"{ItemRegistry.Get(id).Name}: {worst:0.00} px hinter dem Stag {at}");
            if (back > -31) found.Add($"{ItemRegistry.Get(id).Name}: reicht bis {back:0.0} ins Deck");
        }
        Assert.True(found.Count == 0, string.Join("; ", found));
    }

    /// <summary>
    /// Die geschnitzten Formen haben viele kleine Teile: Am festen Block liegen keine zwei Flächen aufeinander; an Figur, Geweih, Fisch und Halmen
    /// höchstens Splitter bis anderthalb Pixel² (fast parallele Flossenstrahlen, die die Prüfung bei 1/16 Pixel Abstand schon mitzählt).
    /// </summary>
    [Test]
    public static void CarvedShapesDoNotFlicker()
    {
        var found = new List<string>();
        void Check(MeshData m, string what, float allowed = 1.5f)
        {
            var labels = Enumerable.Range(0, m.VertexCount / 4).Select(q => "#" + q / 6).ToList();
            var hits = FlickerTests.Pairs(m, labels).Where(h => Area(h) > allowed).ToList();
            if (hits.Count > 0) found.Add($"{what}: {hits.Count} Paare, z. B. {hits[0]}");
        }
        for (int shape = 0; shape < TrophyIds.Shapes; shape++)
        {
            ushort mount = TrophyIds.MountOf(shape);
            Check(Meshed(Models.Block(mount)!), $"Schild {shape}", 0);
            Check(Meshed([.. Models.Block(mount)!, .. Models.Shown(mount, [S(ItemIds.Antler)])]), $"Schild {shape} mit Geweih");
        }
        Check(Meshed(Models.Block(TrophyIds.Figurehead)!), "Sockel", 0);
        for (ushort id = TrophyIds.Figurehead; id < TrophyIds.FigureheadEnd; id++)
        {
            Check(Meshed([.. Models.Block(id)!, .. Models.Shown(id, [S(id)])]), ItemRegistry.Get(id).Name);
            Check(Meshed(Models.FigureheadOnBow(id)), ItemRegistry.Get(id).Name + " am Bug");
        }
        foreach (var fish in Fishes.All)
        {
            Check(Models.Item(TrophyIds.StuffedOf(fish.Kind)), fish.Name + " ausgestopft");
            Check(Meshed(Models.Shown(TrophyIds.MountOf(0), [S(TrophyIds.StuffedOf(fish.Kind))])), fish.Name + " an der Wand");
        }
        for (int side = 0; side < 6; side++)
            for (int variant = 0; variant < Models.HayVariants; variant++)
                Check(Meshed(Models.HayDressing(TrophyIds.Hay, side, variant)), $"Halme {side}/{variant}");
        Assert.True(found.Count == 0, $"{found.Count} Formen flimmern: {string.Join("; ", found.Take(12))}");
    }

    private static float Area(string hit) => float.Parse(System.Text.RegularExpressions.Regex.Match(hit, "Fläche ([0-9]+([,.][0-9]+)?)").Groups[1].Value.Replace(',', '.'),
        System.Globalization.CultureInfo.InvariantCulture);

    private static MeshData Meshed(IReadOnlyList<ModelBox> boxes)
    {
        var m = new MeshData();
        Models.Emit(m, boxes, -0.5f, -0.5f, -0.5f, 1, 0); // um die Blockmitte wie in FlickerTests
        return m;
    }

    [Test]
    public static void AFigureheadStandsOnTheGroundFacingItsPlacer()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        var pos = g.Feet.Offset(2, 0, 0);
        g.Set(0, S(TrophyIds.Figurehead));
        g.A.SelectSlot(0);
        g.A.RequestPlace(pos);
        g.Wait(() => g.Block(pos) == TrophyIds.Figurehead, "steht");
        g.Wait(() => g.A.Displays.TryGetValue(pos, out var shown) && shown.Length == 1 && shown[0].Id == TrophyIds.Figurehead, "die Figur ist zu sehen");
        Assert.True(g.A.Displays[pos][0].Extra is >= 0 and < 4, "mit Richtung");
        Assert.True(Models.Shown(TrophyIds.Figurehead, g.A.Displays[pos]).Count > 6, "als Körper");
        g.A.RequestBreak(pos);
        g.Wait(() => g.Block(pos) == BlockIds.Air && g.Everywhere(TrophyIds.Figurehead) == 1, "abgebaut: eine Figur");
        g.Wait(() => !g.A.Displays.ContainsKey(pos), "nichts bleibt stehen");
    }

    [Test]
    public static void ASailBoatCarriesAFigureheadAndGivesItBack()
    {
        ushort bear = TrophyIds.Figurehead, wolf = (ushort)(TrophyIds.Figurehead + 4);
        using var g = new BoatServerTests.Game();
        g.Stand();
        int id = g.Spawn(BoatKind.SailBoat, 0, -6);
        g.Hold(new ItemStack(bear, 1));
        g.A.UseEntity(id);
        g.Until(() => g.A.Figureheads.TryGetValue(id, out ushort at) && at == bear, "der Bär am Bug");
        Assert.True(g.A.Inventory[0].IsEmpty && g.A.Aboard is null, "aus der Hand, nicht eingestiegen");

        g.Hold(new ItemStack(wolf, 1));
        g.A.UseEntity(id);
        g.Until(() => g.A.Figureheads[id] == wolf && g.Count(bear) == 1, "getauscht, der Bär kommt zurück");

        g.Hold(new ItemStack(ItemIds.CrankSaw, 1)); // ein fertiges Boot zerlegt man mit der Säge
        g.A.Attack(id);
        g.Until(() => g.Server.BoatsForTest().Length == 0 && g.Server.CountForTest(wolf) == 1, "beim Zerlegen zurück"); // ins Gepäck oder daneben
    }

    // ---------------- Ausgestopfte Fische ----------------

    [Test]
    public static void AFishSoaksInBoraxForEighteenHoursAndKeepsItsSize()
    {
        foreach (var fish in Fishes.All)
        {
            ushort stuffed = TrophyIds.StuffedOf(fish.Kind);
            var recipe = Barrels.For(Selfcraft.Core.Content.Chemistry.ChemistryItems.BoraxLiquid, fish.Item);
            Assert.True(recipe is { OutItem: var made, Hours: 18 } && made == stuffed, fish.Name);
            Assert.True(TrophyIds.Mountable(stuffed) && Listed().Contains(stuffed), fish.Name + ": an die Halterung, im Katalog");
            Assert.True(Models.Item(stuffed).VertexCount > 100, fish.Name + ": mit Körper");
        }
        var barrel = Enumerable.Repeat(ItemStack.Empty, 3).ToArray();
        barrel[Barrels.LiquidSlot] = new ItemStack(Selfcraft.Core.Content.Chemistry.ChemistryItems.BoraxLiquid, 5);
        barrel[Barrels.InputSlot] = new ItemStack(Fishes.ItemOf(FishKind.Pike), 2, 0, FishItems.Huge);
        Assert.True(Barrels.Convert(barrel), "wird");
        var got = barrel[Barrels.OutputSlot];
        Assert.True(got.Id == TrophyIds.StuffedOf(FishKind.Pike) && got.Count == 2 && got.Extra == FishItems.Huge && barrel[Barrels.LiquidSlot].Count == 3, "zwei kapitale, zwei Liter weniger");
        barrel[Barrels.InputSlot] = new ItemStack(Fishes.ItemOf(FishKind.Pike), 1);
        Assert.True(!Barrels.Convert(barrel), "ein mittlerer passt nicht zu den kapitalen");
        Assert.True(TrophyIds.Describe(got).EndsWith("(kapital)") && TrophyIds.StuffedName(Fishes.All.First(f => f.Kind == FishKind.Trout)) == "Ausgestopfte Forelle", "Name mit Größe");
        var english = Selfcraft.Core.Language.Phrasebook.English;
        Assert.Equal("Stuffed pike (trophy)", english.Say(TrophyIds.Describe(got)), "englisch mit Größe");
        Assert.Equal("Stuffed trout", english.Say(ItemRegistry.Get(TrophyIds.StuffedOf(FishKind.Trout)).Name), "englisch");
        int big = Models.Shown(TrophyIds.MountOf(0), [got]).Count;
        Assert.True(big > 4, "an der Halterung zu sehen");
    }
}

using System.Text.Json;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Players;
using Selfcraft.Core.Server;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;
using Game = Selfcraft.Tests.HiveServerTests.Game;

namespace Selfcraft.Tests;

/// <summary>Statistik: was gezählt wird, wann eine Epoche erreicht ist, Speichern, Übertragung und die Seite.</summary>
public static class PlayerRecordTests
{
    [Test]
    public static void ThingsTellTheirEpoch()
    {
        foreach (var (item, epoch) in new (ushort, Epoch?)[]
                 {
                     (ToolMaterials.Id(Metal.Copper, MaterialPart.Pickaxe), Epoch.Copper), (ToolMaterials.Id(Metal.Bronze, MaterialPart.Ingot), Epoch.Bronze),
                     (ToolMaterials.Id(Metal.Iron, MaterialPart.Helmet), Epoch.Iron), (ToolMaterials.Id(Metal.Steel, MaterialPart.Pickaxe), Epoch.Industry),
                     (BlockIds.SteamEngine, Epoch.Industry), (BlockIds.Dynamo, Epoch.Electric), (BlockIds.CableDuct, Epoch.Electric), (ItemIds.ControlBoard, Epoch.Modern),
                     (BlockIds.Sawmill, Epoch.Mechanics), (BlockIds.LargeGear, Epoch.Mechanics), (BlockIds.Millstone, null),
                     (ItemIds.Stick, null), (BlockIds.Planks, null), (ItemIds.Bread, null), (0, null), (ToolMaterials.Id(Metal.Gold, MaterialPart.Ingot), null),
                 })
            Assert.Equal(epoch, PlayerRecord.EpochOf(item), $"{item} {(item == 0 ? "" : ItemRegistry.Get(item).Name)}");
        // jede Epoche nach der Steinzeit lässt sich mit etwas erreichen, das man selbst herstellt
        var made = Recipes.All.Select(r => r.Output.Id).Concat(ItemCatalog.Processes().Select(p => p.Output)).Select(PlayerRecord.EpochOf).ToHashSet();
        foreach (var epoch in Enum.GetValues<Epoch>().Skip(1)) Assert.True(made.Contains(epoch), $"{epoch} ist nicht zu erreichen");
    }

    [Test]
    public static void NothingFromTheStoneAgeCountsAsLater()
    {
        // Was sich im Raster ganz ohne Metall und Maschinen herstellen lässt, darf keine Epoche nach der Steinzeit auslösen
        var known = new HashSet<ushort> { ItemIds.Stick, ItemIds.Flint, ItemIds.DryGrass, BlockIds.Log, BlockIds.Dirt };
        for (bool more = true; more;)
        {
            more = false;
            foreach (var r in Recipes.All)
                if (r.Tools.Length == 0 && r.Inputs.All(i => i == 0 || known.Contains(i)) && known.Add(r.Output.Id)) more = true;
        }
        Assert.True(known.Count > 5, "es kommt etwas zusammen");
        foreach (ushort id in known) Assert.True(PlayerRecord.EpochOf(id) is null, $"{ItemRegistry.Get(id).Name}: {PlayerRecord.EpochOf(id)}");
    }

    [Test]
    public static void WaysAndEpochsAreKept()
    {
        var r = PlayerRecord.Begin(3);
        Assert.True(r.Reached(Epoch.Stone) is { Day: 3, Seconds: 0 }, "die Steinzeit gleich");
        r.Travel(TravelWay.Walk, 0.2);
        r.Travel(TravelWay.Walk, 0.3);
        r.Travel(TravelWay.Walk, 500);
        Assert.True(System.Math.Abs(r.Way(TravelWay.Walk) - 0.5) < 1e-9 && r.Way(TravelWay.Boat) == 0, "ein Versetzen ist kein Weg");
        r.Seconds = 90;
        Assert.True(r.Reach(Epoch.Copper, 5) && !r.Reach(Epoch.Copper, 9) && r.Reached(Epoch.Copper) is { Day: 5, Seconds: 90 }, "der erste Tag gilt");
        r.Died(DamageCause.Fall);
        r.Died(DamageCause.Fall);
        r.Killed(EntityKind.Pig);
        var back = JsonSerializer.Deserialize<PlayerRecord>(JsonSerializer.Serialize(r))!;
        Assert.Equal(JsonSerializer.Serialize(r), JsonSerializer.Serialize(back), "Speichern und Laden");
        Assert.True(back.Deaths["Fall"] == 2 && back.Reached(Epoch.Copper) == r.Reached(Epoch.Copper), "mit allem darin");
    }

    [Test]
    public static void RecordSurvivesTheWire()
    {
        var r = PlayerRecord.Begin(1.5);
        (r.Seconds, r.Days, r.Broken, r.Placed, r.Made, r.Fish, r.Harvested) = (4000, 2.25, 1, 2, 3, 4, 5);
        r.Travel(TravelWay.Ride, 1.25);
        r.Killed(EntityKind.Wolf);
        r.Died(DamageCause.Drowning);
        foreach (var m in new IMessage[] { new AskRecordMsg(), new RecordMsg(r) })
        {
            var bytes = Protocol.Encode(m);
            using var reader = new BinaryReader(new MemoryStream(bytes, 5, bytes.Length - 5));
            var back = Protocol.Read((MessageType)bytes[4], reader);
            Assert.Equal(reader.BaseStream.Length, reader.BaseStream.Position, $"{m.Type}: ganz gelesen");
            if (back is RecordMsg got) Assert.Equal(JsonSerializer.Serialize(r), JsonSerializer.Serialize(got.Record), "alles kam an");
            else Assert.True(back is AskRecordMsg, "die Frage");
        }
        Assert.True((int)MessageType.AskRecord == 58 && (int)MessageType.Record == 146, "die zugeteilten Nummern");
    }

    [Test]
    public static void ThePageShowsWhatHappened()
    {
        var calendar = new GameCalendar(48, 9);
        var r = PlayerRecord.Begin(0);
        string Text() => string.Join('\n', RecordPage.Of(r, calendar).SelectMany(p => p.Rows.Select(row => $"{p.Title}|{row.Name}|{row.Value}")));
        Assert.True(!Text().Contains("Tode|") && !Text().Contains("Zurückgelegt|") && Text().Contains("Epochen|Kupferzeit|noch nicht"), "am Anfang nur das Nötige");
        r.Seconds = 3 * 3600 + 5 * 60;
        r.Reach(Epoch.Copper, 1);
        r.Died(DamageCause.Fall);
        r.Killed(EntityKind.Wolf);
        r.Kills["GibtEsNicht"] = 4;
        for (int i = 0; i < 10; i++) r.Travel(TravelWay.Walk, 1.5);
        string text = Text();
        foreach (string row in new[] { "Überblick|Spielzeit|3 Std. 5 Min.", "Tode|zu tief gefallen|1", "Zurückgelegt|Gegangen|15 Blöcke", "Erlegte Tiere|" })
            Assert.True(text.Contains(row), $"„{row}“ fehlt in\n{text}");
        Assert.True(text.Contains($"Epochen|Kupferzeit|{RecordPage.DayText(1, calendar)}, nach 3 Std. 5 Min.") && !text.Contains("GibtEsNicht"), text);
        Assert.Equal("59 Min.", RecordPage.Duration(3599), "unter einer Stunde");
        foreach (var way in Enum.GetValues<TravelWay>()) Assert.True(RecordPage.NameOf(way).Length > 0, $"{way}");
    }

    // ---------------- Am Server ----------------

    private static PlayerRecord Asked(Game g)
    {
        int before = g.Anna.RecordVersion;
        g.Anna.AskRecord();
        g.Wait(() => g.Anna.RecordVersion > before, "die Statistik kommt");
        return g.Anna.Record!;
    }

    [Test]
    public static void TheServerCountsWhatOneDoes()
    {
        using var g = new Game(flowers: 0);
        Assert.True(Asked(g) is { Broken: 0, Placed: 0 } first && first.Reached(Epoch.Stone) is not null, "am Anfang nichts");

        g.Hold(new ItemStack(BlockIds.Planks, 5));
        var at = g.P(2, 0, 0);
        g.Anna.RequestPlace(at);
        g.Wait(() => g.Block(at) == BlockIds.Planks, "Bretter stehen");
        Assert.Equal(1L, Asked(g).Placed, "gesetzt");
        g.Anna.RequestPlace(at);
        g.Anna.RequestPlace(g.P(40, 0, 0));
        Assert.Equal(1L, Asked(g).Placed, "wo nichts hinpasst oder hinreicht, zählt nichts");

        g.Server.SetSlotForTest("Anna", 0, new ItemStack(ToolMaterials.Id(Metal.Copper, MaterialPart.Axe), 1));
        g.Anna.RequestBreak(at);
        g.Wait(() => g.Block(at) == BlockIds.Air, "abgebaut", 30);
        g.Anna.RequestBreak(at);
        var after = Asked(g);
        Assert.Equal(1L, after.Broken, "einmal abgebaut, Luft zählt nicht");
        Assert.True(after.Reached(Epoch.Copper) is null, "eine gefundene Kupferaxt macht keine Kupferzeit");
        Assert.True(after.Seconds > 0 && after.Days > 0, $"Zeit läuft: {after.Seconds} s, {after.Days} Tage");
    }

    [Test]
    public static void RipeCropsAndBushesAreHarvest()
    {
        using var g = new Game(flowers: 0);
        var crop = Farming.Crops[0];
        var at = g.P(2, 0, 0);
        g.Server.SetBlocks((at.Offset(0, -1, 0), BlockIds.Farmland), (at, crop.RipeStage));
        g.Wait(() => g.Block(at) == crop.RipeStage, "reif");
        g.Hold(ItemStack.Empty);
        g.Anna.RequestBreak(at);
        g.Wait(() => g.Block(at) != crop.RipeStage, "geerntet");
        Assert.True(Asked(g) is { Harvested: 1, Broken: 0 }, "Ernte, kein Abbau");
    }

    [Test]
    public static void FishAndBerriesCount()
    {
        using var g = new Game(flowers: 0);
        var pool = new List<(BlockPos, ushort)>();
        for (int x = 1; x <= 3; x++)
        for (int z = -1; z <= 1; z++) pool.AddRange([(g.P(x, -2, z), BlockIds.Water), (g.P(x, -1, z), BlockIds.Water)]);
        g.Server.SetBlocks([.. pool]);
        g.Wait(() => g.Block(g.P(2, -1, 0)) == BlockIds.Water, "ein Becken");
        g.Server.SetSlotForTest("Anna", 0, new ItemStack(ItemIds.FlintSpear, 1));
        g.Wait(() => g.Anna.Inventory[0].Id == ItemIds.FlintSpear, "Speer");
        int fish = g.Server.SpawnFishForTest(FishKind.Herring, new Vec3d(g.Feet.X + 2.5, g.Feet.Y - 0.6, g.Feet.Z + 0.5));
        Assert.Eventually(() => { g.Anna.Attack(fish); return g.Server.FishHealthForTest(fish) is null; }, () => { g.Pump(); Thread.Sleep(150); }, "erlegt", 20000);
        Assert.Equal(1L, Asked(g).Fish, "ein Fisch");

        var bush = g.P(0, 0, 2);
        g.Server.SetBlocks((bush.Offset(0, -1, 0), BlockIds.Dirt), (bush, BlockIds.GrapeVineRipe));
        g.Hold(ItemStack.Empty);
        g.Wait(() => g.Block(bush) == BlockIds.GrapeVineRipe, "reife Trauben");
        g.Anna.UseBlock(bush);
        g.Wait(() => g.Block(bush) != BlockIds.GrapeVineRipe, "gepflückt");
        Assert.True(Asked(g) is { Harvested: 1, Broken: 0 }, "eine Ernte");
    }

    [Test]
    public static void CraftingReachesAnEpoch()
    {
        using var g = new Game(flowers: 0);
        var recipe = Recipes.All.First(r => r.Tools.Length == 0 && PlayerRecord.EpochOf(r.Output.Id) == Epoch.Copper);
        g.Server.ClearInventoryForTest("Anna");
        int slot = 0;
        foreach (var part in recipe.Inputs.Select((id, i) => (id, i)).Where(p => p.id != 0).GroupBy(p => p.id))
            g.Server.SetSlotForTest("Anna", slot++, new ItemStack(part.Key, System.Math.Min(part.Sum(p => recipe.Amount(p.i)), ItemRegistry.MaxStack(part.Key))));
        g.Wait(() => !g.Anna.Inventory[slot - 1].IsEmpty, "Zutaten da");
        g.Anna.FillRecipe(recipe.Id);
        g.Wait(() => g.Anna.Grid.Any(s => !s.IsEmpty), "das Raster ist belegt");
        g.Anna.ClickSlot(SlotArea.Output, 0, 0);
        g.Wait(() => !g.Anna.Cursor.IsEmpty, "genommen");
        var r = Asked(g);
        Assert.True(r.Made == recipe.Output.Count && r.Reached(Epoch.Copper) is not null, $"{r.Made} hergestellt, Kupferzeit erreicht");
    }

    [Test]
    public static void KillsWaysAndDeathsSurviveSaving()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using (var g = new Game(dir, flowers: 0))
            {
                int pig = g.Server.SpawnWildForTest(EntityKind.Pig, g.P(3, 0, 0).Center);
                g.Server.HitFromAfarForTest("Anna", pig, 500);
                g.Wait(() => g.Server.RecordOf("Anna")!.Kills.GetValueOrDefault("Pig") == 1, "ein Schwein erlegt");
                for (int i = 1; i <= 12; i++)
                {
                    g.Anna.SendMove(new Vec3d(g.Feet.X + 0.5 + i * 0.15, g.Feet.Y, g.Feet.Z + 0.5), 0, 0);
                    Thread.Sleep(60);
                    g.Pump();
                }
                g.Wait(() => g.Server.RecordOf("Anna")!.Ways.Values.Sum() > 1, "ein kurzer Weg");
                g.Server.HurtPlayerForTest("Anna", 500);
                g.Wait(() => g.Server.RecordOf("Anna")!.Deaths.Values.Sum() == 1, "gestorben");
                double way = Asked(g).Ways.Values.Sum();
                Assert.True(way < 5, $"{way:0.0} Blöcke, nicht mehr");
            }
            using (var g = new Game(dir, flowers: 0))
            {
                var r = Asked(g);
                Assert.True(r.Kills["Pig"] == 1 && r.Deaths.Values.Sum() == 1 && r.Ways.Values.Sum() > 1 && r.Seconds > 0, "alles noch da");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    [Test]
    public static void OldSavesBeginCountingToday()
    {
        var old = JsonSerializer.Deserialize<PlayerData>("""{"Name":"Anna","X":1,"Y":2,"Z":3}""")!;
        Assert.True(old.Record is null, "ein Stand von früher hat keine und lädt trotzdem");
    }
}

using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Die Heimat der Inhaltspakete (docs/BEREICHE.md): die Bereiche, die zweite Gegenstandsreihe ab 20000, Nachrichten und Spielstand.</summary>
public static class ContentPackTests
{
    private const ushort Bar = ItemIds.SecondRowFrom, Coin = ItemIds.SecondRowFrom + 1;

    private static ItemStack S(ushort id, int count = 1) => new(id, count);

    /// <summary>Probepaket an der Stelle von Paket 0: zwei Gegenstände, absichtlich nicht nach Kennung geordnet.</summary>
    private sealed class ProbePack(params ItemDef[] extra) : ContentPack
    {
        public override ContentId Id => ContentId.Trade;

        public override IEnumerable<ItemDef> Items() =>
        [
            new(Coin, "probe_coin", "Probemünze", BlockRegistry.TileStick),
            new(Bar, "probe_bar", "Probebarren", BlockRegistry.TileStone),
            .. extra,
        ];
    }

    private sealed record ProbeMsg(int Number) : ContentMsg
    {
        public override ContentId Pack => ContentId.Trade;
        public override byte Kind => 7;
        protected override void WriteBody(BinaryWriter w) => w.Write(Number);
    }

    /// <summary>Probepaket an der Stelle von Paket 0, das jeden Haken mitschreibt.</summary>
    private sealed class HookPack : ContentPack
    {
        public override ContentId Id => ContentId.Trade;

        public int Ticks, Clicks, Saves, Coins = 12;
        public int? Received, Applied, LoadedWorld, LoadedPlayer;
        public bool FailWorld, FailPlayer, FailLeave, ListedWhenLeaving;
        public string Watch = "Anna";
        private readonly ConcurrentQueue<string> _news = new();
        private readonly ConcurrentDictionary<int, bool> _gone = new();

        public int Count(string what) => _news.Count(n => n == what);

        public override void PlayerJoined(GameServer server, int player) => _news.Enqueue("join");

        public override void PlayerDied(GameServer server, int player) => _news.Enqueue("died");

        public override void PlayerLeaves(GameServer server, int player)
        {
            ListedWhenLeaving = server.PositionForTest(Watch) is not null;
            _gone[player] = true;
            _news.Enqueue("leave");
            if (FailLeave) throw new InvalidOperationException("Absicht");
        }

        public override void Tick(GameServer server) => Ticks++;

        public override bool UseBlock(GameServer server, int player, BlockPos pos, ushort block, bool sneak)
        {
            if (block != BlockIds.Planks) return false;
            Clicks++;
            return true;
        }

        public override ContentMsg? ReadMessage(byte kind, BinaryReader r) => kind == 7 ? new ProbeMsg(r.ReadInt32()) : null;

        public override void Receive(GameServer server, int player, ContentMsg msg)
        {
            Received = ((ProbeMsg)msg).Number;
            server.SendContent(player, new ProbeMsg(Received.Value + 1));
        }

        public override void Apply(GameClient client, ContentMsg msg) => Applied = ((ProbeMsg)msg).Number;

        public override JsonNode? SaveWorld(GameServer server) => FailWorld ? throw new InvalidOperationException("Absicht") : new JsonObject { ["uses"] = Clicks };

        public override void LoadWorld(GameServer server, JsonElement data) => LoadedWorld = data.GetProperty("uses").GetInt32();

        public override JsonNode? SavePlayer(GameServer server, int player)
        {
            Saves++;
            return FailPlayer ? throw new InvalidOperationException("Absicht") : new JsonObject { ["coins"] = Coins, ["gone"] = _gone.ContainsKey(player) };
        }

        public override void LoadPlayer(GameServer server, int player, JsonElement data) => LoadedPlayer = data.GetProperty("coins").GetInt32();
    }

    [Test]
    public static void EveryHookOfAPackIsCalledOnARunningServer()
    {
        var pack = new HookPack();
        using var swapped = ContentPacks.UseForTest(pack);
        string dir = MechanicsTests.TempDir();
        try
        {
            using (var game = new BagServerTests.Game(dir))
            {
                game.Wait(() => pack.Ticks > 0, "Takt");
                game.A.UseBlock(game.Feet.Offset(0, -1, 0));
                game.Wait(() => pack.Clicks == 1, "Rechtsklick");
                game.A.SendContent(new ProbeMsg(41));
                game.Wait(() => pack.Applied == 42, "Nachricht hin und zurück");
                Assert.Equal(41, pack.Received, "am Server angekommen");
                Assert.True(game.Events.OfType<ClientEvent.ContentNews>().Any(e => e.Msg is ProbeMsg { Number: 42 }), "die Oberfläche erfährt davon");
            }
            Assert.True(pack.Saves > 0, "beim Abmelden gespeichert");
            using (var again = new BagServerTests.Game(dir))
                again.Wait(() => pack.LoadedWorld == 1 && pack.LoadedPlayer == 12, "Welt und Spieler geladen");
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    private static JsonElement? Kept(string dir, string name) =>
        new WorldStorage(dir).LoadPlayer(name)?.Content is { } all && all.TryGetValue("trade", out var own) ? own : null;

    [Test]
    public static void PlayersComingDyingAndLeavingReachThePacks()
    {
        var pack = new HookPack();
        using var swapped = ContentPacks.UseForTest(pack);
        string dir = MechanicsTests.TempDir();
        try
        {
            using (var game = new BagServerTests.Game(dir))
            {
                game.Wait(() => pack.Count("join") == 1, "gekommen, auch ohne Spielstand");
                Assert.True(pack.LoadedPlayer is null, "zu laden gab es nichts");
                game.Wait(() =>
                {
                    game.Server.AttackPlayerForTest("Anna", 1000, game.A.StartPosition + new Vec3d(2, 0, 0)); // wiederholt: kurz nach dem Start gilt noch die Schonfrist
                    return pack.Count("died") == 1;
                }, "gestorben");

                pack.Watch = "Bert";
                game.B = game.Join("Bert");
                game.Wait(() => pack.Count("join") == 2, "Bert ist da");
                pack.FailLeave = true; // wirft ein Paket beim Gehen, wird trotzdem gespeichert
                game.B.Dispose();
                game.B = null;
                game.Wait(() => Kept(dir, "Bert")?.GetProperty("gone").GetBoolean() == true, "erst der Haken, dann gespeichert");
                Assert.True(pack.Count("leave") == 1 && pack.ListedWhenLeaving, "er stand noch in der Liste");

                (pack.FailLeave, pack.Watch) = (false, "Anna");
                game.Server.Stop(); // Anna ist noch verbunden
                Assert.True(pack.Count("leave") == 2 && pack.ListedWhenLeaving, "auch beim Herunterfahren");
                Assert.True(Kept(dir, "Anna")?.GetProperty("gone").GetBoolean() == true, "und vor dem Speichern");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    [Test]
    public static void AThrowingPackKeepsItsOldStateAndStopsNothing()
    {
        var pack = new HookPack();
        using var swapped = ContentPacks.UseForTest(pack);
        string dir = MechanicsTests.TempDir();
        try
        {
            using var game = new BagServerTests.Game(dir);
            var log = new ConcurrentQueue<string>();
            game.Server.Log += log.Enqueue;
            var storage = new WorldStorage(dir);
            int World() => storage.LoadContent()["trade"].GetProperty("uses").GetInt32();
            int Player() => Kept(dir, "Anna")!.Value.GetProperty("coins").GetInt32();

            (pack.Clicks, pack.Coins) = (5, 30);
            game.Server.Save();
            Assert.Equal(5, World(), "Welt");
            Assert.Equal(30, Player(), "Spieler");

            (pack.Clicks, pack.Coins, pack.FailWorld) = (9, 40, true);
            game.Server.Save();
            Assert.Equal(5, World(), "die Welt behält den alten Stand des Pakets");
            Assert.Equal(40, Player(), "die Spieler werden trotzdem gespeichert");
            Assert.True(log.Any(l => l.Contains("trade") && l.Contains("SaveWorld")), "gemeldet");

            (pack.FailWorld, pack.FailPlayer, pack.Coins) = (false, true, 50);
            game.Set(0, S(ItemIds.Stick, 3));
            game.Server.Save();
            Assert.Equal(9, World(), "die Welt ist wieder neu");
            Assert.Equal(40, Player(), "der Spieler behält den alten Stand des Pakets");
            Assert.True(storage.LoadPlayer("Anna")!.Slots.Any(x => x.Id == ItemIds.Stick && x.Count == 3), "alles andere von ihm ist gespeichert");
            Assert.True(log.Any(l => l.Contains("SavePlayer")), "gemeldet");
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    private sealed class BlockPack(params BlockDef[] blocks) : ContentPack
    {
        public override ContentId Id => ContentId.Trade;
        public override IEnumerable<BlockDef> Blocks() => blocks;
    }

    [Test]
    public static void DoubleBlockKeysAreRefused()
    {
        const int first = BlockIds.ContentFrom;
        static BlockDef B(int id, string key) => new((ushort)id, key, "Probeblock", RenderKind.Opaque, true, 1, BlockIds.Air, BlockRegistry.TileStone, BlockRegistry.TileStone, BlockRegistry.TileStone);
        var taken = BlockRegistry.All.Select(d => d.Key).ToList();
        Assert.Equal(2, ContentPacks.BlocksOf([new BlockPack(B(first, "probe_a"), B(first + 1, "probe_a_1"))], taken).Length, "Zustände mit Nummer gehen");
        Refused(() => ContentPacks.BlocksOf([new BlockPack(B(first, "probe_a"), B(first + 1, "probe_a"))], taken), "zweimal im Paket");
        Refused(() => ContentPacks.BlocksOf([new BlockPack(B(first, "stone"))], taken), "ein Kennwort aus dem Bestand");
        Refused(() => ContentPacks.BlocksOf([new BlockPack(B(first, "probe_a"), B(first, "probe_b"))], taken), "Kennung doppelt");
    }

    private static void Refused(Action act, string what)
    {
        try { act(); }
        catch (Exception e) when (e is InvalidOperationException or InvalidDataException or ArgumentOutOfRangeException) { return; }
        Assert.True(false, $"{what}: sollte abgewiesen werden");
    }

    [Test]
    public static void EveryPackHasItsOwnRanges()
    {
        Assert.Equal(Enum.GetValues<ContentId>().Length, ContentPacks.All.Count, "je Nummer ein Paket");
        for (int i = 0; i < ContentPacks.All.Count; i++)
        {
            var p = ContentPacks.All[i];
            Assert.Equal((ContentId)i, p.Id, "Reihenfolge");
            if (p.Id == ContentId.Epochs) // ebenso
            {
                Assert.True(p is { FirstItem: 28400, ItemSpan: 400, FirstBlock: 61000, BlockSpan: 196, FirstRecipe: 50000, RecipeSpan: 1000, FirstProbe: 9800 }, "Epochs: Bereiche");
                Assert.True(p.Items().All(d => ContentPacks.Owner(d.Id) == p) && p.Blocks().All(b => ContentPacks.Owner(b.Id) == p && b.Id >= p.FirstBlock && b.Id < p.FirstBlock + p.BlockSpan)
                    && p.Recipes().All(r => r.Id >= p.FirstRecipe && r.Id < p.FirstRecipe + p.RecipeSpan && r.Id <= ushort.MaxValue), "Epochs: alles darin");
                continue;
            }
            if (p.Id == ContentId.Games) // ebenso
            {
                Assert.True(p is { FirstItem: 25450, ItemSpan: 150, FirstBlock: 61196, BlockSpan: 154, FirstRecipe: 57300, RecipeSpan: 200, FirstProbe: 12500 }, "Games: Bereiche");
                Assert.True(p.Items().All(d => ContentPacks.Owner(d.Id) == p) && p.Blocks().All(b => ContentPacks.Owner(b.Id) == p && b.Id >= p.FirstBlock && b.Id < p.FirstBlock + p.BlockSpan)
                    && p.Recipes().All(r => r.Id >= p.FirstRecipe && r.Id < p.FirstRecipe + p.RecipeSpan && r.Id <= ushort.MaxValue), "Games: alles darin");
                continue;
            }
            if (p.Id == ContentId.Modes) // nur die Gegenstände liegen anderswo (Bauwerkzeuge), der Rest wie gerechnet
            {
                Assert.True(p is { FirstItem: 23700, ItemSpan: 50, FirstBlock: 18600, FirstRecipe: 13600, FirstProbe: 6800 }, "Modes: Bereiche");
                Assert.True(p.Items().Any() && p.Items().All(d => ContentPacks.Owner(d.Id) == p && d.Id >= p.FirstItem && d.Id < p.FirstItem + p.ItemSpan) && p.Blocks().All(b => ContentPacks.Owner(b.Id) == p && b.Id >= p.FirstBlock && b.Id < p.FirstBlock + p.BlockSpan)
                    && p.Recipes().All(r => r.Id >= p.FirstRecipe && r.Id < p.FirstRecipe + p.RecipeSpan), "Modes: alles darin");
                continue;
            }
            if (p.Id == ContentId.Steel) // ebenso
            {
                Assert.True(p is { FirstItem: 29750, ItemSpan: 50, FirstBlock: 51300, BlockSpan: 200, FirstRecipe: 54400, RecipeSpan: 100, FirstProbe: 11000 }, "Steel: Bereiche");
                Assert.True(p.Items().All(d => ContentPacks.Owner(d.Id) == p) && p.Blocks().All(b => ContentPacks.Owner(b.Id) == p && b.Id >= p.FirstBlock && b.Id < p.FirstBlock + p.BlockSpan)
                    && p.Recipes().All(r => r.Id >= p.FirstRecipe && r.Id < p.FirstRecipe + p.RecipeSpan), "Steel: alles darin");
                continue;
            }
            if (p.Id == ContentId.Pantry) // ebenso
            {
                Assert.True(p is { FirstItem: 27000, ItemSpan: 150, FirstBlock: 56500, BlockSpan: 250, FirstRecipe: 56100, RecipeSpan: 200, FirstProbe: 12200 }, "Pantry: Bereiche");
                Assert.True(p.Items().All(d => ContentPacks.Owner(d.Id) == p) && p.Blocks().All(b => ContentPacks.Owner(b.Id) == p && b.Id >= p.FirstBlock && b.Id < p.FirstBlock + p.BlockSpan)
                    && p.Recipes().All(r => r.Id >= p.FirstRecipe && r.Id < p.FirstRecipe + p.RecipeSpan), "Pantry: alles darin");
                continue;
            }
            if (p.Id == ContentId.Leisure) // ebenso
            {
                Assert.True(p is { FirstItem: 27800, ItemSpan: 100, FirstBlock: 56000, BlockSpan: 500, FirstRecipe: 55200, RecipeSpan: 200, FirstProbe: 11500 }, "Leisure: Bereiche");
                Assert.True(p.Items().All(d => ContentPacks.Owner(d.Id) == p) && p.Blocks().All(b => ContentPacks.Owner(b.Id) == p && b.Id >= p.FirstBlock && b.Id < p.FirstBlock + p.BlockSpan)
                    && p.Recipes().All(r => r.Id >= p.FirstRecipe && r.Id < p.FirstRecipe + p.RecipeSpan), "Leisure: alles darin");
                continue;
            }
            if (p.Id == ContentId.Dyeing) // ebenso
            {
                Assert.True(p is { FirstItem: 25900, ItemSpan: 200, FirstBlock: 55500, BlockSpan: 500, FirstRecipe: 55900, RecipeSpan: 200, FirstProbe: 12150 }, "Dyeing: Bereiche");
                Assert.True(p.Items().All(d => ContentPacks.Owner(d.Id) == p) && p.Blocks().All(b => ContentPacks.Owner(b.Id) == p && b.Id >= p.FirstBlock && b.Id < p.FirstBlock + p.BlockSpan)
                    && p.Recipes().All(r => r.Id >= p.FirstRecipe && r.Id < p.FirstRecipe + p.RecipeSpan && r.Id <= ushort.MaxValue), "Dyeing: alles darin");
                continue;
            }
            if (p.Id == ContentId.Preserves) // ebenso
            {
                Assert.True(p is { FirstItem: 27150, ItemSpan: 150, FirstBlock: 56750, BlockSpan: 250, FirstRecipe: 56300, RecipeSpan: 200, FirstProbe: 12250 }, "Preserves: Bereiche");
                Assert.True(p.Items().All(d => ContentPacks.Owner(d.Id) == p) && p.Blocks().All(b => ContentPacks.Owner(b.Id) == p && b.Id >= p.FirstBlock && b.Id < p.FirstBlock + p.BlockSpan)
                    && p.Recipes().All(r => r.Id >= p.FirstRecipe && r.Id < p.FirstRecipe + p.RecipeSpan), "Preserves: alles darin");
                continue;
            }
            if (p.Id == ContentId.Relics) // ebenso
            {
                Assert.True(p is { FirstItem: 25312, ItemSpan: 138, FirstBlock: 60700, BlockSpan: 300, FirstRecipe: 57100, RecipeSpan: 200, FirstProbe: 12450 }, "Relics: Bereiche");
                Assert.True(p.Items().All(d => ContentPacks.Owner(d.Id) == p) && p.Blocks().All(b => ContentPacks.Owner(b.Id) == p && b.Id >= p.FirstBlock && b.Id < p.FirstBlock + p.BlockSpan)
                    && p.Recipes().All(r => r.Id >= p.FirstRecipe && r.Id < p.FirstRecipe + p.RecipeSpan && r.Id <= ushort.MaxValue), "Relics: alles darin");
                continue;
            }
            if (p.Id == ContentId.Animals) // ebenso
            {
                Assert.True(p is { FirstItem: 29100, ItemSpan: 200, FirstBlock: 62000, BlockSpan: 500, FirstRecipe: 52000, RecipeSpan: 500, FirstProbe: 10000 }, "Animals: Bereiche");
                Assert.True(p.Items().All(d => ContentPacks.Owner(d.Id) == p) && p.Blocks().All(b => ContentPacks.Owner(b.Id) == p && b.Id >= p.FirstBlock && b.Id < p.FirstBlock + p.BlockSpan) && p.Recipes().All(r => r.Id >= p.FirstRecipe && r.Id < p.FirstRecipe + p.RecipeSpan && r.Id <= ushort.MaxValue), "Animals: alles darin");
                continue;
            }
            if (p.Id == ContentId.Homeware) // ebenso
            {
                Assert.True(p is { FirstItem: 27300, ItemSpan: 200, FirstBlock: 52000, BlockSpan: 1552, FirstRecipe: 46000, RecipeSpan: 1000, FirstProbe: 9200 }, "Homeware: Bereiche");
                Assert.True(p.Items().All(d => ContentPacks.Owner(d.Id) == p) && p.Blocks().All(b => ContentPacks.Owner(b.Id) == p && b.Id >= p.FirstBlock && b.Id < p.FirstBlock + p.BlockSpan)
                    && p.Recipes().All(r => r.Id >= p.FirstRecipe && r.Id < p.FirstRecipe + p.RecipeSpan && r.Id <= ushort.MaxValue), "Homeware: alles darin");
                continue;
            }
            if (p.Id == ContentId.Spans) // ebenso
            {
                Assert.True(p is { FirstItem: 27500, ItemSpan: 100, FirstBlock: 54000, BlockSpan: 500, FirstRecipe: 55000, RecipeSpan: 200, FirstProbe: 11450 }, "Spans: Bereiche");
                Assert.True(p.Items().All(d => ContentPacks.Owner(d.Id) == p) && p.Blocks().All(b => ContentPacks.Owner(b.Id) == p && b.Id >= p.FirstBlock && b.Id < p.FirstBlock + p.BlockSpan)
                    && p.Recipes().All(r => r.Id >= p.FirstRecipe && r.Id < p.FirstRecipe + p.RecipeSpan && r.Id <= ushort.MaxValue), "Spans: alles darin");
                continue;
            }
            if (p.Id == ContentId.Hearth) // ebenso
            {
                Assert.True(p is { FirstItem: 25010, ItemSpan: 90, FirstBlock: 53552, BlockSpan: 448, FirstRecipe: 56500, RecipeSpan: 200, FirstProbe: 12300 }, "Hearth: Bereiche");
                Assert.True(p.Items().All(d => ContentPacks.Owner(d.Id) == p) && p.Blocks().All(b => ContentPacks.Owner(b.Id) == p && b.Id >= p.FirstBlock && b.Id < p.FirstBlock + p.BlockSpan)
                    && p.Recipes().All(r => r.Id >= p.FirstRecipe && r.Id < p.FirstRecipe + p.RecipeSpan && r.Id <= ushort.MaxValue), "Hearth: alles darin");
                continue;
            }
            if (p.Id == ContentId.Music) // ebenso
            {
                Assert.True(p is { FirstItem: 28226, ItemSpan: 174, FirstBlock: 61350, BlockSpan: 150, FirstRecipe: 57500, RecipeSpan: 200, FirstProbe: 12550 }, "Music: Bereiche");
                Assert.True(p.Items().All(d => ContentPacks.Owner(d.Id) == p) && p.Blocks().All(b => ContentPacks.Owner(b.Id) == p && b.Id >= p.FirstBlock && b.Id < p.FirstBlock + p.BlockSpan)
                    && p.Recipes().All(r => r.Id >= p.FirstRecipe && r.Id < p.FirstRecipe + p.RecipeSpan && r.Id <= ushort.MaxValue), "Music: alles darin");
                continue;
            }
            if (p.Id == ContentId.Kiln) // ebenso
            {
                Assert.True(p is { FirstItem: 25700, ItemSpan: 200, FirstBlock: 54500, BlockSpan: 500, FirstRecipe: 55700, RecipeSpan: 200, FirstProbe: 12100 }, "Kiln: Bereiche");
                Assert.True(p.Items().All(d => ContentPacks.Owner(d.Id) == p) && p.Blocks().All(b => ContentPacks.Owner(b.Id) == p && b.Id >= p.FirstBlock && b.Id < p.FirstBlock + p.BlockSpan)
                    && p.Recipes().All(r => r.Id >= p.FirstRecipe && r.Id < p.FirstRecipe + p.RecipeSpan && r.Id <= ushort.MaxValue), "Kiln: alles darin");
                continue;
            }
            if (p.Id == ContentId.Pipeline) // ebenso
            {
                Assert.True(p is { FirstItem: 25100, ItemSpan: 100, FirstBlock: 61508, BlockSpan: 492, FirstRecipe: 56700, RecipeSpan: 200, FirstProbe: 12350 }, "Pipeline: Bereiche");
                Assert.True(p.Items().All(d => ContentPacks.Owner(d.Id) == p) && p.Blocks().All(b => ContentPacks.Owner(b.Id) == p && b.Id >= p.FirstBlock && b.Id < p.FirstBlock + p.BlockSpan)
                    && p.Recipes().All(r => r.Id >= p.FirstRecipe && r.Id < p.FirstRecipe + p.RecipeSpan && r.Id <= ushort.MaxValue), "Pipeline: alles darin");
                continue;
            }
            if (p.Id == ContentId.House) // ebenso
            {
                Assert.True(p is { FirstItem: 27900, ItemSpan: 300, FirstBlock: 57000, BlockSpan: 2000, FirstRecipe: 48000, RecipeSpan: 1000, FirstProbe: 9600 }, "House: Bereiche");
                Assert.True(p.Items().All(d => ContentPacks.Owner(d.Id) == p) && p.Blocks().All(b => ContentPacks.Owner(b.Id) == p && b.Id >= p.FirstBlock && b.Id < p.FirstBlock + p.BlockSpan)
                    && p.Recipes().All(r => r.Id >= p.FirstRecipe && r.Id < p.FirstRecipe + p.RecipeSpan && r.Id <= ushort.MaxValue), "House: alles darin");
                continue;
            }
            if (p.Id == ContentId.Wool) // ebenso, dazu die Wollkleider ab 26432 im Bereich der Kleider
            {
                Assert.True(p is { FirstItem: 29650, ItemSpan: 50, FirstBlock: 51000, BlockSpan: 200, FirstRecipe: 54100, RecipeSpan: 200, FirstProbe: 10900 }, "Wool: Bereiche");
                Assert.True(p.Items().All(d => ContentPacks.Owner(d.Id) == p) && p.Blocks().All(b => ContentPacks.Owner(b.Id) == p && b.Id >= p.FirstBlock && b.Id < p.FirstBlock + p.BlockSpan)
                    && p.Recipes().All(r => r.Id >= p.FirstRecipe && r.Id < p.FirstRecipe + p.RecipeSpan && r.Id <= ushort.MaxValue), "Wool: alles darin");
                continue;
            }
            if (p.Id == ContentId.Herdbook) // ebenso, ohne Blöcke
            {
                Assert.True(p is { FirstItem: 29980, ItemSpan: 20, BlockSpan: 0, FirstRecipe: 54900, RecipeSpan: 50, FirstProbe: 11200 }, "Herdbook: Bereiche");
                Assert.True(p.Items().All(d => ContentPacks.Owner(d.Id) == p) && !p.Blocks().Any() && p.Recipes().All(r => r.Id >= p.FirstRecipe && r.Id < p.FirstRecipe + p.RecipeSpan && r.Id <= ushort.MaxValue), "Herdbook: alles darin");
                continue;
            }
            if (p.Id == ContentId.Travel) // eigene Bereiche, ohne Blöcke
            {
                Assert.True(p is { FirstItem: 25200, ItemSpan: 100, BlockSpan: 0, FirstRecipe: 56900, RecipeSpan: 200, FirstProbe: 12400 }, "Travel: Bereiche");
                Assert.True(p.Items().All(d => ContentPacks.Owner(d.Id) == p) && !p.Blocks().Any() && p.Recipes().All(r => r.Id >= p.FirstRecipe && r.Id < p.FirstRecipe + p.RecipeSpan && r.Id <= ushort.MaxValue), "Travel: alles darin");
                continue;
            }
            if (p.Id == ContentId.Garden) // ebenso
            {
                Assert.True(p is { FirstItem: 28200, ItemSpan: 200, FirstBlock: 59000, BlockSpan: 1700, FirstRecipe: 49000, RecipeSpan: 1000, FirstProbe: 9700 }, "Garden: Bereiche");
                Assert.True(p.Items().All(d => ContentPacks.Owner(d.Id) == p) && p.Blocks().All(b => ContentPacks.Owner(b.Id) == p && b.Id >= p.FirstBlock && b.Id < p.FirstBlock + p.BlockSpan)
                    && p.Recipes().All(r => r.Id >= p.FirstRecipe && r.Id < p.FirstRecipe + 800 && r.Id <= ushort.MaxValue), "Garden: alles darin, ab 49800 die Treppen und Halbblöcke");
                continue;
            }
            if (p.Id == ContentId.Furnish) // hat eigene, größere Bereiche hinter allen anderen
            {
                Assert.True(p is { FirstItem: 25300, ItemSpan: 150, FirstBlock: 42000, BlockSpan: 2000, FirstRecipe: 41000, RecipeSpan: 1000, FirstProbe: 8500 }, "Furnish: Bereiche");
                Assert.True(p.Items().All(d => ContentPacks.Owner(d.Id) == p) && p.Blocks().All(b => ContentPacks.Owner(b.Id) == p && b.Id >= p.FirstBlock && b.Id < p.FirstBlock + p.BlockSpan)
                    && p.Recipes().All(r => r.Id >= p.FirstRecipe && r.Id < p.FirstRecipe + p.RecipeSpan && r.Id <= ushort.MaxValue), "Furnish: alles darin");
                continue;
            }
            if (p.Id == ContentId.Handcraft) // ebenso
            {
                Assert.True(p is { FirstItem: 29300, ItemSpan: 200, FirstBlock: 62500, BlockSpan: 2500, FirstRecipe: 52500, RecipeSpan: 1000, FirstProbe: 10100 }, "Handcraft: Bereiche");
                Assert.True(p.Items().All(d => ContentPacks.Owner(d.Id) == p) && p.Blocks().All(b => ContentPacks.Owner(b.Id) == p && b.Id >= p.FirstBlock && b.Id < p.FirstBlock + p.BlockSpan)
                    && p.Recipes().All(r => r.Id >= p.FirstRecipe && r.Id < p.FirstRecipe + p.RecipeSpan && r.Id <= ushort.MaxValue), "Handcraft: alles darin");
                continue;
            }
            Assert.Equal(20000 + i * 200, p.FirstItem, $"{p.Key}: Gegenstände");
            Assert.Equal(15000 + i * 200, p.FirstBlock, $"{p.Key}: Blöcke");
            Assert.Equal(i < ContentPacks.ItemPacks ? 10000 + i * 200 : 16000 + (i - ContentPacks.ItemPacks) * 200, p.FirstRecipe, $"{p.Key}: Rezepte");
            Assert.Equal(5000 + i * 100, p.FirstProbe, $"{p.Key}: Proben");
            Assert.True(p.FirstItem + ContentPacks.ItemsPerPack <= ItemIds.SecondRowEnd && p.FirstBlock + ContentPacks.BlocksPerPack <= BlockIds.ContentEnd, $"{p.Key}: passt in die Reihen");
            Assert.True(p.FirstRecipe + ContentPacks.RecipesPerPack <= short.MaxValue, $"{p.Key}: Rezeptnummern gehen als zwei Byte über das Netz");
            // Ab Paket 20 sind die gerechneten Zahlen für Wesen und Behälter aufgebraucht (ein Byte): Wer dort eines braucht, nimmt eine freie Zahl.
            Assert.True((p.FirstEntity + ContentPacks.EntitiesPerPack - 1 <= byte.MaxValue || p.Id >= ContentId.Deco) && (p.Id >= ContentId.Deco || p.FirstContainer + ContentPacks.ContainersPerPack - 1 <= byte.MaxValue || !p.Blocks().Any()) // ohne Blöcke keine Behälter
                && p.FirstToolKind + ContentPacks.ToolKindsPerPack - 1 <= byte.MaxValue && p.FirstSound + ContentPacks.SoundsPerPack - 1 <= ushort.MaxValue, $"{p.Key}: Zahlen der Aufzählungen passen in ihren Typ");
            Assert.True(((int)p.Id >= ContentPacks.ItemPacks ? !p.Items().Any() : ContentPacks.Owner(p.FirstItem) == p)
                && ContentPacks.Owner((ushort)(p.FirstBlock + ContentPacks.BlocksPerPack - 1)) == p, $"{p.Key}: Besitzer");
        }
        // Was nicht aus einem Paket kommt, steht in keinem Paketbereich
        var made = ContentPacks.Recipes().Concat(ShapeItems.Recipes().Where(r => r.Id >= ShapeItems.FirstRecipe3)).Select(r => r.Id).ToHashSet(); // Treppen aus Beton: im Bereich von Garden
        foreach (var r in Recipes.All) Assert.True(made.Contains(r.Id) || !ContentPacks.All.Any(p => r.Id >= p.FirstRecipe && r.Id < p.FirstRecipe + p.RecipeSpan), $"Rezept {r.Id} liegt in einem Paketbereich");
        int coreFrom = ItemIds.SecondRowFrom + ContentPacks.ItemPacks * ContentPacks.ItemsPerPack; // darüber hat der Kern Gegenstände (docs/BEREICHE.md)
        foreach (var d in ItemRegistry.All.Where(d => ItemRegistry.IsSecondRow(d.Id) && d.Id < coreFrom))
            Assert.True(ContentPacks.Owner(d.Id)!.Items().Any(x => x.Id == d.Id), $"{d.Key} ({d.Id}) gehört keinem Paket");
        var twice = ItemRegistry.All.GroupBy(d => d.Key).Where(g => g.Count() > 1 && g.Any(d => ContentPacks.Owner(d.Id) is not null)).Select(g => g.Key);
        Assert.Equal("", string.Join(", ", twice), "kein Kennwort eines Pakets gibt es zweimal, auch nicht Block und Gegenstand");
        for (int id = BlockIds.ContentFrom; id < BlockIds.ContentEnd; id++)
            if (BlockRegistry.Exists((ushort)id)) Assert.True(ContentPacks.Owner((ushort)id)!.Blocks().Any(b => b.Id == id), $"Block {id} gehört keinem Paket");
    }

    [Test]
    public static void TheSecondRowIsAnItemRow()
    {
        Assert.True(!ItemRegistry.Exists(Bar), "vorher leer");
        using (ItemRegistry.UseContentItemsForTest(new ProbePack()))
        {
            Assert.True(ItemRegistry.IsSecondRow(Bar) && !ItemRegistry.IsBlockId(Bar), "ein Gegenstand, kein Block");
            Assert.True(ItemRegistry.Exists(Bar) && ItemRegistry.Exists(Coin) && ItemRegistry.Known(Coin), "bekannt");
            Assert.Equal("probe_bar", ItemRegistry.Get(Bar).Key, "nach Kennung");
            Assert.True(!ItemRegistry.Get(Bar).IsBlock, "kein Block");
            Assert.Equal(64, ItemRegistry.MaxStack(Bar), "ohne Zeile volle Stapel");
            Assert.True(ItemRegistry.All.Count(d => d.Id is Bar or Coin) == 2, "in der Liste");
            Assert.Equal(Coin, ItemRegistry.Find("probe_coin")!.Id, "nach dem Kennwort");
            Assert.True(!ItemRegistry.Exists(Bar + 2), "die Lücke dahinter ist leer");
            Refused(() => ItemRegistry.Get(Bar + 2), "leere Kennung");
            // Die Nachbarn bleiben Blöcke: davor der Bereich der Paketblöcke, dahinter alles Weitere
            Assert.True(ItemRegistry.IsBlockId(ItemIds.SecondRowFrom - 1) && ItemRegistry.IsBlockId(ItemIds.SecondRowEnd) && ItemRegistry.IsBlockId(BlockIds.ExtraFrom), "Blockkennungen");
            Assert.True(!ItemRegistry.IsBlockId(ItemIds.FirstItem) && !ItemRegistry.Exists(WoodVariants.End), "die erste Reihe wie bisher");
        }
        Assert.True(!ItemRegistry.Exists(Bar), "nachher wieder leer");
    }

    [Test]
    public static void WrongItemsAreRefused()
    {
        Refused(() => ContentPacks.ItemsOf([new ProbePack(new ItemDef(Bar + 200, "probe_far", "Probeding", BlockRegistry.TileStick))], []), "außerhalb des Bereichs");
        Refused(() => ContentPacks.ItemsOf([new ProbePack(new ItemDef(Bar, "probe_twice", "Probeding", BlockRegistry.TileStick))], []), "Kennung doppelt");
        Refused(() => ItemRegistry.UseContentItemsForTest(new ProbePack(new ItemDef(Bar + 2, "stick", "Probeding", BlockRegistry.TileStick))), "Kennwort eines alten Gegenstands");
    }

    [Test]
    public static void TheSecondRowGoesOverTheNet()
    {
        using var row = ItemRegistry.UseContentItemsForTest(new ProbePack());
        var sent = new InventoryUpdateMsg([S(Bar, 5), ItemStack.Empty], 0, S(Coin, 2), [S(Coin, 64)], [], S(Bar)) { Layout = 3 };
        var back = (InventoryUpdateMsg)Protocol.Decode(Protocol.Encode(sent).AsSpan(4));
        Assert.True(back.Equals(sent), "Inventar hin und zurück");
    }

    [Test]
    public static void TheSecondRowIsSavedAndLoaded()
    {
        using var row = ItemRegistry.UseContentItemsForTest(new ProbePack());
        string dir = MechanicsTests.TempDir();
        try
        {
            using (var game = new BagServerTests.Game(dir))
            {
                game.Set(0, S(Bar, 5));
                game.Set(1, S(Coin, 33));
            }
            using (var again = new BagServerTests.Game(dir))
                again.Wait(() => again.A.Inventory[0] == S(Bar, 5) && again.A.Inventory[1] == S(Coin, 33), "nach dem Neustart noch im Inventar");
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    [Test]
    public static void TheSecondRowHasAnIcon()
    {
        using var row = ItemRegistry.UseContentItemsForTest(new ProbePack());
        Assert.Equal(ItemLook.Flat, Models.LookOf(Bar), "kein Block, also aus der Kachel");
        Assert.True(Models.Item(Bar).Positions.Count > 0, "Form in der Hand");
        Assert.Equal((ushort)0, BodyIcons.Subject(Bar), "im Fach das gemalte Bild");
        var tile = TextureAtlas.BuildTileRgba(ItemRegistry.Get(Bar).Tile);
        Assert.True(Enumerable.Range(0, tile.Length / 4).Any(i => tile[i * 4 + 3] > 0), "und das ist nicht leer");
    }

    [Test]
    public static void PackMessagesTravelInOneEnvelope()
    {
        Assert.Equal((byte)248, (byte)MessageType.Content, "vereinbarte Nummer");
        var frame = Protocol.Encode(new ProbeMsg(42));
        Assert.True(frame.Length == 11 && frame[4] == 248 && frame[5] == (byte)ContentId.Trade && frame[6] == 7 && BitConverter.ToInt32(frame, 7) == 42, "Paket, Unterart, Inhalt");
        Refused(() => Protocol.Decode(frame.AsSpan(4)), "eine Unterart, die das Paket nicht kennt");
        Refused(() => Protocol.Decode([248, 200, 0]), "ein Paket, das es nicht gibt");
    }

    [Test]
    public static void PackStateIsSaved()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            var storage = new WorldStorage(dir);
            storage.SaveContent(new());
            Assert.True(!File.Exists(Path.Combine(dir, "content.json")), "ohne Inhalt keine Datei");
            var state = new Dictionary<string, JsonElement> { ["trade"] = JsonSerializer.SerializeToElement(new { coins = 3 }) };
            storage.SaveContent(state);
            Assert.Equal(3, storage.LoadContent()["trade"].GetProperty("coins").GetInt32(), "Welt");
            storage.SavePlayer("Anna", new PlayerData { Content = state });
            Assert.Equal(3, storage.LoadPlayer("Anna")!.Content!["trade"].GetProperty("coins").GetInt32(), "Spieler");
            storage.SaveContent(new());
            Assert.Equal(0, storage.LoadContent().Count, "geleert");
        }
        finally { MechanicsTests.Cleanup(dir); }
    }
}

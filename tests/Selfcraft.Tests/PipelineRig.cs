using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Server mit Anna (und auf Wunsch Ben) auf einem freien Bauplatz, für die Prüfungen des Pakets Pipeline.</summary>
internal sealed class PipelineRig : IDisposable
{
    public readonly GameServer Server;
    public readonly GameClient Anna;
    public GameClient? Ben;
    public readonly BlockPos At;
    public readonly string Dir;
    public readonly List<string> Chats = [];
    public bool Keep;

    public PipelineRig(string? dir = null, BlockPos? at = null)
    {
        Dir = dir ?? MechanicsTests.TempDir();
        Server = new GameServer(MechanicsTests.Options(Dir));
        Server.Start();
        Anna = Join("Anna");
        At = at ?? MechanicsTests.Area(Anna, Pump);
        Wait(() => Anna.World.HasChunk(At.Chunk) && Anna.World.HasChunk(P(4, 3, 4).Chunk) && Anna.World.HasChunk(P(-3, -1, -4).Chunk), "Bauplatz geladen");
    }

    public GameClient Join(string name) => GameClient.Connect("127.0.0.1", Server.Port, name, TimeSpan.FromSeconds(10));

    public void Pump()
    {
        Anna.Poll(e => { if (e is ClientEvent.Chat c) Chats.Add(c.Text); });
        Ben?.Poll(_ => { });
    }

    public void Wait(Func<bool> condition, string what, int ms = 30000) => Assert.Eventually(condition, Pump, what, ms);

    public void Ticks(int n)
    {
        long to = Server.TickForTest + n;
        Wait(() => Server.TickForTest >= to, "Takte vergehen");
        Pump();
    }

    public BlockPos P(int x, int y = 0, int z = 0) => At.Offset(x, y, z);

    public void Build(params (BlockPos Pos, ushort Id)[] parts)
    {
        Server.SetBlocks(parts);
        Wait(() => parts.All(p => Anna.World.GetBlock(p.Pos) == p.Id || p.Id != BlockIds.Air && Anna.World.GetBlock(p.Pos) != BlockIds.Air), "aufgestellt");
    }

    public void Stand(GameClient who, string name, BlockPos feet)
    {
        var to = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        Server.SetBlocks((feet.Offset(0, -1, 0), BlockIds.Stone));
        Anna.SendChat(FormattableString.Invariant($"/tp {to.X} {to.Y} {to.Z} {name}"));
        Wait(() => Server.PositionForTest(name) is { } p && (p - to).Length < 0.01, $"{name} steht dort");
        who.SendMove(to, 0, 0, false);
        Ticks(3);
    }

    public ushort Block(BlockPos pos) => Anna.World.GetBlock(pos);

    public ItemStack[] Slots(BlockPos pos) => Server.ContainerSlotsForTest(pos);

    public int In(BlockPos pos, ushort id) => Slots(pos).Where(x => !x.IsEmpty && x.Id == id).Sum(x => x.Count);

    public void Put(BlockPos pos, int slot, ItemStack stack) => Server.PutInContainerForTest(pos, slot, stack);

    public void Give(string name, int slot, ItemStack stack)
    {
        Server.SetSlotForTest(name, slot, stack);
        var who = name == "Anna" ? Anna : Ben!;
        Wait(() => who.Inventory[slot].Id == stack.Id, "im Gepäck");
    }

    public void OpenBoard(GameClient who, BlockPos board)
    {
        who.UseBlock(board);
        Wait(() => who.Terminal is not null, "Lagerfenster offen");
    }

    /// <summary>So viele Liter davon stehen in allen Gefäßen in Händen und Gepäck dieser Spieler.</summary>
    public static long Carried(ushort liquid, params GameClient[] who)
    {
        long n = 0;
        foreach (var c in who)
        foreach (var s in Enumerable.Range(0, c.Inventory.Size).Select(i => c.Inventory[i]).Append(c.Cursor))
            if (!s.IsEmpty && Selfcraft.Core.Content.Scoops.Is(s) && Selfcraft.Core.Content.Scoops.AsBucket(s) is var b && Barrels.LiquidIn(b.Id) == liquid) n += Barrels.LitersIn(b) * (long)s.Count;
        return n;
    }

    public void Dispose()
    {
        Ben?.Dispose();
        Anna.Dispose();
        Server.Dispose();
        if (!Keep) MechanicsTests.Cleanup(Dir);
    }
}

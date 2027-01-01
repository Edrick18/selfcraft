using System.Diagnostics;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Eine Schlucht für die Tests zu Brücken, Seilbahnen und Wurfhaken: im Spiel um Annas Füße herum, oder ohne Server in einer leeren Welt.</summary>
internal static class SpanSite
{
    /// <summary>Tiefe der Schlucht unter dem Ufer.</summary>
    public const int Deep = 6;

    /// <summary>Nach Osten schauen und gehen.</summary>
    public const double East = -Math.PI / 2, West = Math.PI / 2;

    /// <summary>Ufer bis x = 0 und ab x = <paramref name="length"/>, dazwischen geht es <see cref="Deep"/> Blöcke hinunter; alles auf Höhe von Annas Füßen.</summary>
    public static void Canyon(SmokeTests.Rig rig, int length)
    {
        var f = rig.Feet;
        TestSite.Clear(rig.Server, rig.Anna, f.Offset(-7, -Deep, -5), f.Offset(length + 6, 9, 5), rig.Pump);
        var stone = new List<(BlockPos, ushort)>();
        for (int x = -7; x <= length + 6; x++)
        for (int z = -5; z <= 5; z++)
            if (x <= 0 || x >= length) for (int y = -Deep; y < 0; y++) stone.Add((f.Offset(x, y, z), BlockIds.Stone));
            else stone.Add((f.Offset(x, -Deep - 1, z), BlockIds.Stone));
        rig.Server.SetBlocks([.. stone]);
        rig.Until(() => stone.All(s => rig.Anna.World.GetBlock(s.Item1) == BlockIds.Stone), "die Schlucht");
    }

    /// <summary>Eine leere, geladene Welt um den Ursprung, <paramref name="wide"/> Chunks nach jeder Seite.</summary>
    public static ChunkMap Empty(int wide = 2)
    {
        var map = new ChunkMap();
        for (int x = -wide; x <= wide; x++)
        for (int z = -wide; z <= wide; z++)
        for (int y = 0; y < 3; y++) map.PutChunk(new Chunk(new ChunkPos(x, y, z)));
        return map;
    }

    public static void Fill(ChunkMap map, int x0, int y0, int z0, int x1, int y1, int z1, ushort id)
    {
        for (int x = x0; x <= x1; x++)
        for (int y = y0; y <= y1; y++)
        for (int z = z0; z <= z1; z++) map.SetBlock(new BlockPos(x, y, z), id);
    }

    /// <summary>Netz und zurück: Es kommt an, was geschickt wurde.</summary>
    public static T Sent<T>(T msg) where T : ContentMsg => (T)Protocol.Decode(Protocol.Encode(msg).AsSpan(4));

    /// <summary>Ein Spieler mit eigenem Körper, wie das Spiel ihn führt.</summary>
    public sealed class Walker(GameClient client, Vec3d at)
    {
        public readonly PlayerBody Body = new() { Position = at };
        public MoveInput Input;
        public double Lowest = double.MaxValue;
        private long _last = Stopwatch.GetTimestamp();

        public void Step()
        {
            double dt = Math.Min(0.1, Stopwatch.GetElapsedTime(_last).TotalSeconds);
            if (dt < 0.004) return;
            _last = Stopwatch.GetTimestamp();
            client.GlideSpans(dt, [(client.PlayerId, Body.Position, 1)]);
            if (client.CarSeatOf(client.PlayerId) is var (car, line, seat)) (Body.Position, Body.Velocity) = (car.Seat(line, car.D, seat), Vec3d.Zero);
            else for (double left = dt; left > 1e-9; left -= 1.0 / 60) Body.Step(client.World, Input, Math.Min(left, 1.0 / 60));
            Lowest = Math.Min(Lowest, Body.Position.Y);
            client.SendMove(Body.Position, (float)Body.Yaw, 0);
        }

        public void Go(double yaw) => (Body.Yaw, Input) = (yaw, new MoveInput(1, 0, false, false, false));

        public void Halt() => Input = default;
    }

    /// <summary>Was im Gepäck ist, samt der Hand.</summary>
    public static int Count(this GameClient who, ushort id) => who.Inventory.CountOf(id);
}

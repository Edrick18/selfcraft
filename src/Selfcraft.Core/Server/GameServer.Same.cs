using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Für Tests: Sieht dieses Spiel dasselbe, was der Server hat? Verglichen wird in einem Takt, in dem nichts mehr unterwegs ist.</summary>
public sealed partial class GameServer
{
    /// <summary>Jeder Unterschied in Chunks, Blöcken, Dingen, Gepäck und Booten; leer: alles gleich. Nur im Takt (<see cref="HoldForTest"/>), das Spiel steht solange.</summary>
    public List<string> DifferencesForTest(string name, GameClient client)
    {
        var wrong = new List<string>();
        if (_players.Values.FirstOrDefault(p => p.Name == name) is not { } s) return ["ist nicht da"];
        foreach (var pos in s.Sent.Where(p => !client.World.HasChunk(p)).Take(3)) wrong.Add($"Chunk {pos} fehlt");
        foreach (var chunk in client.World.All)
        {
            if (!s.Sent.Contains(chunk.Pos)) { wrong.Add($"Chunk {chunk.Pos} zu viel"); continue; }
            if (_world.GetChunk(chunk.Pos) is not { } real) { wrong.Add($"Chunk {chunk.Pos} beim Server nicht geladen"); continue; }
            int blocks = 0;
            for (int y = 0; y < WorldConstants.ChunkSize; y++)
            for (int z = 0; z < WorldConstants.ChunkSize; z++)
            for (int x = 0; x < WorldConstants.ChunkSize; x++)
            {
                ushort want = real.Get(x, y, z), have = chunk.Get(x, y, z);
                if (want != have && blocks++ < 2) wrong.Add($"Block {chunk.Pos.Origin.Offset(x, y, z)}: Server {BlockRegistry.Get(want).Name} ({want}), Spiel {BlockRegistry.Get(have).Name} ({have})");
            }
            if (blocks > 2) wrong.Add($"Chunk {chunk.Pos}: {blocks} Blöcke anders");
        }

        foreach (int id in s.KnownEntities)
        {
            if (_entities.Get(id) is not { Removed: false } e) continue;
            string what = $"{e.Kind} {id}";
            if (!client.Entities.TryGetValue(id, out var seen)) { wrong.Add($"{what} fehlt"); continue; }
            if (seen.Kind != e.Kind) wrong.Add($"{what} ist im Spiel {seen.Kind}");
            if (e.Kind == EntityKind.Item && (seen.ItemId != e.Item.Id || seen.Count != e.Item.Count)) wrong.Add($"{what}: Server {e.Item.Id} × {e.Item.Count}, Spiel {seen.ItemId} × {seen.Count}");
            double off = (seen.Position - e.Body.Position).Length;
            if (off > 1.5) wrong.Add($"{what}: {off:0.0} Blöcke daneben");
            if (e.Boat is { } ride && client.Boats.TryGetValue(id, out var boat))
                for (int i = 0; i < boat.Def.Seats.Length; i++)
                    if ((i < ride.Riders.Length ? ride.Riders[i] : 0) != (i < boat.Riders.Length ? boat.Riders[i] : 0)) wrong.Add($"{what}: auf Platz {i} sitzt ein anderer");
        }
        foreach (var seen in client.Entities.Values)
            if (!s.KnownEntities.Contains(seen.Id) || _entities.Get(seen.Id) is null or { Removed: true }) wrong.Add($"{seen.Kind} {seen.Id} gibt es beim Server nicht");

        for (int i = 0; i < s.Inventory.Size; i++)
            if (i >= client.Inventory.Size || client.Inventory[i] != s.Inventory[i]) wrong.Add($"Gepäck {i}: Server {s.Inventory[i].Id} × {s.Inventory[i].Count}, Spiel {(i < client.Inventory.Size ? client.Inventory[i].Id : 0)} × {(i < client.Inventory.Size ? client.Inventory[i].Count : 0)}");
        if (client.Cursor != s.Cursor) wrong.Add("Mauszeiger");
        if (client.IsDead != s.Dead) wrong.Add($"Server sagt tot: {s.Dead}");
        if (client.Sleeping is null != s.SleepPos is null) wrong.Add("schläft nur auf einer Seite");
        foreach (var other in _players.Values)
            if (other.Id != s.Id && client.OthersSleeping.ContainsKey(other.Id) != other.SleepPos is not null) wrong.Add($"{other.Name} schläft nur auf einer Seite");
        return wrong;
    }

    /// <summary>Für Tests: wird vor jeder Nachricht (Name, Nachricht) und am Ende jedes Taktes (beides null) gerufen und darf werfen.</summary>
    public Action<string?, Net.IMessage?>? FaultForTest { get; set; }

    /// <summary>Für Tests: schickt diesem Spieler so viele Bytes Unnützes und nennt, wie viele Nachrichten danach warten.</summary>
    public int StuffLineForTest(string name, int bytes)
    {
        int waiting = 0;
        RunOnTick(() =>
        {
            var conn = _players.Values.First(p => p.Name == name).Conn;
            for (int sent = 0; sent < bytes; sent += 2000) conn.Send(new Net.ChatMsg(Net.ChatKind.System, new string('x', 2000)));
            waiting = conn.PendingSends;
        });
        return waiting;
    }

    /// <summary>Für Tests: so lange dauert es gerade, bis eine Nachricht beim Spieler ist und die Antwort wieder hier (ms; −1 unbekannt).</summary>
    public int LagForTest(string name) => _players.Values.FirstOrDefault(p => p.Name == name) is { } s ? s.Together.AskedAt is not 0 and var at ? System.Math.Max(s.Together.Ping, Milliseconds(at)) : s.Together.Ping : -1;

    /// <summary>Für Tests: die Wasserfläche an dieser Stelle, null im Trockenen.</summary>
    public double? SurfaceForTest(Vec3d p) => Waters.SurfaceAt(_world, p.X, p.Y, p.Z);

    /// <summary>Für Tests: Mittel und längster Takt seit der letzten Frage (ms), und wie viele Takte seither gerechnet wurden.</summary>
    public (double Mean, double Longest, long Ticks) PaceForTest()
    {
        var result = (AverageTickMs, _slowestTickMs, _tickCount);
        _slowestTickMs = 0;
        return result;
    }
}

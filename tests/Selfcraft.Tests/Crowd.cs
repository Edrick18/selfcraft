using System.Diagnostics;
using System.Net;
using System.Text.Json;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Ein Mitspieler ohne Bild: eine echte Verbindung, ein echter Körper (<see cref="PlayerBody"/>) in der Welt, die sein Spiel kennt, und ein Programm, das
/// Bild für Bild weiterläuft wie jemand an der Tastatur.
/// </summary>
internal sealed class Visitor : IDisposable
{
    private readonly GameServer _server;
    private readonly BadLine? _line;
    private long _last = Stopwatch.GetTimestamp();
    private double _sendIn;
    private Vec3d _sent;
    private float _sentYaw;

    public Visitor(GameServer server, string name, LineQuality? quality, int seed)
    {
        (_server, Name, Rng) = (server, name, new Random(seed));
        Quality = quality ?? LineQuality.Good;
        if (quality is not null) _line = new BadLine(server.Port, quality, seed);
        Client = Connect();
        Body = new PlayerBody { Position = Client.StartPosition };
    }

    public string Name { get; }
    public LineQuality Quality { get; }
    public BadLine? Line => _line;
    public GameClient Client { get; private set; }
    public PlayerBody Body { get; private set; }
    public MoveInput Input;
    public HelmWish Helm;
    public Random Rng { get; }
    public readonly List<string> Said = [];
    public readonly List<string> Trouble = [];
    public readonly Dictionary<string, int> Done = [];
    public readonly List<int> Lags = [];
    public string Lag => Lags.Count == 0 ? "?" : $"{Lags.Order().ElementAt(Lags.Count / 2)}/{Lags.Order().ElementAt(Lags.Count * 95 / 100)}/{Lags.Max()} ms (Mitte/95 %/höchster)";
    public int Teleports, Deaths, Joins, Jumps;
    public string? Lost;

    /// <summary>Das laufende Programm; null: Er steht da und wartet.</summary>
    public IEnumerator<bool>? Plan;
    public string Doing = "";

    private GameClient Connect() => GameClient.Connect("127.0.0.1", _line?.Port ?? _server.Port, Name, TimeSpan.FromSeconds(15));

    private void Hear(ClientEvent e)
    {
        switch (e)
        {
            case ClientEvent.Chat c: Said.Add(c.Text); break;
            case ClientEvent.Teleported t:
                Teleports++;
                (Body.Position, Body.Velocity) = (t.Position, Vec3d.Zero);
                break;
            case ClientEvent.Died: Deaths++; break;
            case ClientEvent.Disconnected d: Lost = d.Reason; break;
        }
    }

    /// <summary>Ein Bild: zuhören, das Programm einen Schritt weiter, sich bewegen, melden.</summary>
    public void Frame()
    {
        if (Away) { if (Plan is not null && !Plan.MoveNext()) Plan = null; return; }
        Client.Poll(Hear);
        double dt = Math.Min(0.1, Stopwatch.GetElapsedTime(_last).TotalSeconds);
        _last = Stopwatch.GetTimestamp();
        if (Plan is not null && !Plan.MoveNext()) (Plan, Input, Helm) = (null, default, default);
        if (Away) return;
        Client.Drive(Helm, dt);
        Client.GlideBoats(dt);
        Client.GlideElevators(dt);
        Client.GlideSpans(dt, [(Client.PlayerId, Body.Position, 1)]);
        Client.Pictures.Update(dt);
        if (Client.Aboard is { } aboard) (Body.Position, Body.Velocity) = (aboard.Boat.SeatAt(aboard.Seat), Vec3d.Zero);
        else if (Client.CarSeatOf(Client.PlayerId) is var (car, line, seat)) (Body.Position, Body.Velocity) = (car.Seat(line, car.D, seat), Vec3d.Zero);
        else if (!Client.IsDead && Client.Sleeping is null && Client.World.HasChunk(Body.Position.ToBlockPos().Chunk))
            for (double left = dt; left > 1e-9; left -= 1.0 / 60) Body.Step(Client.World, Input, Math.Min(left, 1.0 / 60));
        _sendIn -= dt;
        if (_sendIn > 0 || Client.IsDead || (Body.Position, (float)Body.Yaw) == (_sent, _sentYaw)) return;
        _sendIn = 0.05;
        (_sent, _sentYaw) = (Body.Position, (float)Body.Yaw);
        Client.SendMove(Body.Position, (float)Body.Yaw, 0, Input.Sneak);
    }

    public bool Away { get; private set; }

    // ---------------- Bausteine der Programme ----------------

    public void Bad(string what) { if (Trouble.Count < 60) Trouble.Add($"{Name} ({Doing}): {what}"); }

    public IEnumerable<bool> Pause(double seconds)
    {
        long from = Stopwatch.GetTimestamp();
        while (Stopwatch.GetElapsedTime(from).TotalSeconds < seconds) yield return true;
    }

    /// <summary>Ob das letzte <see cref="Till"/> eintrat.</summary>
    public bool Ok;

    public IEnumerable<bool> Till(Func<bool> done, double seconds, string? what = null)
    {
        long from = Stopwatch.GetTimestamp();
        seconds += Quality.Stall * 3 + Quality.Delay * 8;
        while (!(Ok = done()))
        {
            if (Stopwatch.GetElapsedTime(from).TotalSeconds > seconds)
            {
                if (what is not null) Bad(what);
                yield break;
            }
            yield return true;
        }
    }

    /// <summary>Zu Fuß dorthin, springt an Stufen hoch. Kommt er nicht an, macht er einen Satz.</summary>
    public IEnumerable<bool> Go(Vec3d to, double seconds = 20, bool leap = true)
    {
        long from = Stopwatch.GetTimestamp();
        Vec3d Way() => to - Body.Position;
        while (Way() is var w && Math.Sqrt(w.X * w.X + w.Z * w.Z) > 0.35)
        {
            if (Client.IsDead) yield break;
            if (Stopwatch.GetElapsedTime(from).TotalSeconds > seconds)
            {
                if (!leap) yield break;
                Jumps++;
                foreach (var _ in Leap(to)) yield return true;
                break;
            }
            Body.Yaw = Math.Atan2(-w.X, -w.Z);
            Input = new MoveInput(1, 0, Body.BlockedSideways || Body.InWater, Rng.Next(2) == 0, false);
            yield return true;
        }
        Input = default;
    }

    /// <summary>In Sätzen unter vierzig Blöcken hinüber, wie es der Server noch glaubt.</summary>
    public IEnumerable<bool> Leap(Vec3d to)
    {
        int most = 20 + (int)((to - Body.Position).Length / 20);
        for (int i = 0; i < most && (to - Body.Position).Length > 0.01; i++)
        {
            var way = to - Body.Position;
            Body.Position = way.Length > 20 ? Body.Position + way * (20 / way.Length) : to;
            Body.Velocity = Vec3d.Zero;
            foreach (var _ in Pause(0.12)) yield return true;
        }
    }

    /// <summary>Geht aus der Welt und kommt nach einer Weile wieder.</summary>
    public IEnumerable<bool> LeaveAndReturn(double seconds)
    {
        Away = true;
        var old = Client;
        var gone = Task.Run(old.Dispose);
        foreach (var _ in Pause(seconds)) yield return true;
        while (!gone.IsCompleted) yield return true;
        Task<GameClient>? back = null;
        for (int tries = 0; tries < 40; tries++)
        {
            back = Task.Run(Connect);
            while (!back.IsCompleted) yield return true;
            if (back.IsCompletedSuccessfully) break;
            foreach (var _ in Pause(0.5)) yield return true;
        }
        if (back is not { IsCompletedSuccessfully: true }) { Bad("kommt nicht wieder herein: " + back?.Exception?.InnerException?.Message); yield break; }
        Client = back.Result;
        (Body, Away, Lost) = (new PlayerBody { Position = Client.StartPosition }, false, null);
        _last = Stopwatch.GetTimestamp();
        Joins++;
        foreach (var _ in Till(() => Client.World.HasChunk(Body.Position.ToBlockPos().Chunk), 20, "nach dem Wiederkommen fehlt der Boden")) yield return true;
    }

    public int Count(ushort id) => Client.Inventory.CountOf(id);

    public int? Slot(Func<ItemStack, bool> which)
    {
        for (int i = 0; i < Inventory.HotbarSize; i++) if (Client.Inventory[i] is { IsEmpty: false } s && which(s)) return i;
        return null;
    }

    public void Dispose()
    {
        if (!Away) Client.Dispose();
        _line?.Dispose();
    }
}

/// <summary>Was alles gleich sein muss: die Welt des Servers gegen die jedes Spiels, und der gespeicherte Stand gegen sich selbst.</summary>
internal static class Same
{
    /// <summary>Jeder Unterschied zwischen dem Server und diesem Spiel; leer: alles gleich.</summary>
    public static List<string> Differences(GameServer server, IReadOnlyList<Visitor> all)
    {
        var wrong = new List<string>();
        server.HoldForTest(() =>
        {
            foreach (var v in all)
            {
                foreach (string line in server.DifferencesForTest(v.Name, v.Client)) wrong.Add($"{v.Name}: {line}");
            }
        });
        // Was allen gemeldet wird, sehen alle gleich
        var first = all[0];
        foreach (var v in all.Skip(1))
        {
            void Equal<T>(string what, IEnumerable<T> a, IEnumerable<T> b)
            {
                var (more, less) = (a.Except(b).ToList(), b.Except(a).ToList());
                if (more.Count + less.Count > 0) wrong.Add($"{what}: {first.Name} sieht {string.Join(", ", more.Take(3))}, {v.Name} sieht {string.Join(", ", less.Take(3))}");
            }
            Equal("Anzeige", Shown(first), Shown(v));
            Equal("Schild", first.Client.SignTexts.Select(s => (s.Key, s.Value)), v.Client.SignTexts.Select(s => (s.Key, s.Value)));
            Equal("Brücke", first.Client.World.Spans.Bridges.Select(b => (b.Id, string.Concat(b.Planks))), v.Client.World.Spans.Bridges.Select(b => (b.Id, string.Concat(b.Planks))));
            Equal("Seil", first.Client.World.Spans.Cables.Select(b => b.Id), v.Client.World.Spans.Cables.Select(b => b.Id));
            Equal("Gondel", first.Client.World.Spans.Cars.Select(b => (b.Id, string.Join(",", b.Riders))), v.Client.World.Spans.Cars.Select(b => (b.Id, string.Join(",", b.Riders))));
            Equal("Amboss", first.Client.Anvils.Select(a => a.Key), v.Client.Anvils.Select(a => a.Key));
            Equal("Sitz", first.Client.Seated.Select(s => (s.Key, s.Value)), v.Client.Seated.Select(s => (s.Key, s.Value)));
        }
        return wrong;

        static IEnumerable<string> Shown(Visitor v) => v.Client.Displays.Where(d => d.Value.Any(s => !s.IsEmpty)).Select(d => $"{d.Key}: {string.Join("|", d.Value.Select(s => $"{s.Id}x{s.Count}"))}");
    }

    /// <summary>Alle Gegenstände eines gespeicherten Standes nach Kennung, wo immer sie liegen: in jeder Datei jedes Objekt mit „Id“ und „Count“.</summary>
    public static SortedDictionary<int, long> Census(string directory)
    {
        var found = new SortedDictionary<int, long>();
        foreach (string file in Directory.EnumerateFiles(directory, "*.json", SearchOption.AllDirectories))
        {
            if (Path.GetRelativePath(directory, file).Split(Path.DirectorySeparatorChar)[0] == WorldFiles.Backups) continue;
            using var doc = JsonDocument.Parse(File.ReadAllBytes(file));
            Walk(doc.RootElement);
        }
        return found;

        void Walk(JsonElement e)
        {
            if (e.ValueKind == JsonValueKind.Array) foreach (var v in e.EnumerateArray()) Walk(v);
            if (e.ValueKind != JsonValueKind.Object) return;
            JsonElement? id = null, count = null;
            foreach (var p in e.EnumerateObject())
            {
                if (p.Name.Equals("Id", StringComparison.OrdinalIgnoreCase)) id = p.Value;
                else if (p.Name.Equals("Count", StringComparison.OrdinalIgnoreCase)) count = p.Value;
                Walk(p.Value);
            }
            if (id is { ValueKind: JsonValueKind.Number } i && count is { ValueKind: JsonValueKind.Number } c && i.TryGetInt32(out int which) && c.TryGetInt64(out long many))
                found[which] = found.GetValueOrDefault(which) + many;
        }
    }
}

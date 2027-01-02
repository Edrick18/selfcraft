using System.Security.Cryptography;
using Selfcraft.Core.Content;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Players;

namespace Selfcraft.Core.Server;

/// <summary>Zusammen spielen: Ping und Spielerliste, Privatnachrichten. Gesten und geteilte Marker stehen in den Dateien daneben.</summary>
public sealed partial class GameServer
{
    /// <summary>So oft fragt der Server nach einem Lebenszeichen (Sekunden).</summary>
    private const double PingEvery = 2;

    /// <summary>Ein Vorrat, der sich mit der Zeit wieder füllt: Wer schneller ist, wird überhört.</summary>
    private sealed class Allowance(double most, double perSecond)
    {
        private readonly double _most = most;
        private double _left = most;
        private long _tick;

        public bool Take(long tick)
        {
            _left = System.Math.Min(_most, _left + (tick - _tick) * perSecond / TicksPerSecond);
            _tick = tick;
            if (_left < 1) return false;
            _left--;
            return true;
        }
    }

    /// <summary>Was der Server zu einem Spieler für das Zusammenspielen weiß; nichts davon steht im Spielstand.</summary>
    private sealed class TogetherState
    {
        // Ping
        public int Nonce;
        public long AskedAt; // Stopwatch, 0: keine Frage offen
        public DateTime NextPing;
        public int Ping = -1;
        public readonly Allowance Lists = new(5, 3);

        // Privatnachrichten: wem /r antwortet
        public string? LastPartner;
        public readonly Allowance Whispers = new(8, 1);

        // Geste
        public Gesture Gesture;
        public long GestureEnds;
        public Vec3d GestureAt;
        public readonly Allowance Gestures = new(Players.Gestures.Burst, Players.Gestures.PerSecond);

        // Marker
        public readonly List<MarkOffer> Offers = [];
        public int NextOffer = 1;
        public GroupMark[] GroupMarksSent = [];
    }

    private void TickTogether()
    {
        var now = DateTime.UtcNow;
        foreach (var s in _players.Values)
        {
            var t = s.Together;
            if (now >= t.NextPing)
            {
                t.NextPing = now + TimeSpan.FromSeconds(PingEvery);
                // Eine Frage ist noch offen: Der Ping ist mindestens so hoch, wie sie schon wartet
                if (t.AskedAt != 0) t.Ping = System.Math.Max(t.Ping, Milliseconds(t.AskedAt));
                else
                {
                    (t.Nonce, t.AskedAt) = (RandomNumberGenerator.GetInt32(int.MaxValue), System.Diagnostics.Stopwatch.GetTimestamp());
                    s.Conn.Send(new PingMsg(t.Nonce));
                }
            }
            TickGesture(s);
        }
        if (_groupMarksChanged || _tickCount % TicksPerSecond == 0) SendGroupMarks(); // jede Sekunde nachsehen: Wer kommt, geht oder hinausfliegt, ändert, was er sieht
    }

    /// <summary>Auf die letzte Frage kam seit Sekunden keine Antwort: Die Leitung ist wohl abgerissen.</summary>
    private static bool GoneSilent(PlayerSession s) => s.Conn.IsClosed || s.Together.AskedAt != 0 && Milliseconds(s.Together.AskedAt) > 3000;

    private static int Milliseconds(long since) => (int)System.Math.Min(99_999, System.Diagnostics.Stopwatch.GetElapsedTime(since).TotalMilliseconds);

    private void HandleTogether(PlayerSession s, IMessage msg)
    {
        switch (msg)
        {
            case PongMsg pong when s.Together.AskedAt != 0 && pong.Nonce == s.Together.Nonce:
                // was die Antwort hier auf den Takt gewartet hat, gehört nicht zum Weg
                s.Together.Ping = System.Math.Max(0, Milliseconds(s.Together.AskedAt) - (int)(s.Conn.Waited * 1000));
                s.Together.AskedAt = 0;
                break;
            case PlayerListAskMsg when s.Together.Lists.Take(_tickCount):
                s.Conn.Send(PlayerListFor(s));
                break;
            case GestureMsg g:
                DoGesture(s, g.Gesture);
                break;
            case ShareMarkMsg share:
                HandleShareMark(s, share);
                break;
            case AnswerMarkMsg answer:
                AnswerMark(s, answer.OfferId, answer.Keep);
                break;
            case EditGroupMarkMsg edit:
                HandleGroupMark(s, edit);
                break;
        }
    }

    // ---------------- Spielerliste ----------------

    /// <summary>Alle, die da sind. Gruppen stehen nur dabei, wenn der Fragende selbst darin ist: Wer sonst zu welcher gehört, geht ihn nichts an.</summary>
    private PlayerListMsg PlayerListFor(PlayerSession s)
    {
        string me = Low(s.Name);
        var mine = _protection.Groups.Where(g => g.Has(me)).ToList();
        return new([.. _players.Values.OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
            .Select(p => new PlayerRow(p.Id, p.Name, p.Together.Ping, RoleOfName(p.Name), [.. mine.Where(g => g.Has(Low(p.Name))).Select(g => g.Name)]))],
            (ushort)System.Math.Clamp(_options.MaxPlayers, 0, ushort.MaxValue));
    }

    // ---------------- Befehle ----------------

    private static bool IsTogetherCommand(string cmd) => cmd is "pm" or "msg" or "w" or "r" or "geste" or "emote" or "marker";

    private string TogetherCommand(PlayerSession? sender, string cmd, string line)
    {
        if (sender is null) return "Nur im Spiel.";
        string rest = After(line);
        return cmd switch
        {
            "pm" or "msg" or "w" => Whisper(sender, FirstWord(rest), After(rest)),
            "r" => sender.Together.LastPartner is { } partner ? Whisper(sender, partner, rest) : "Dir hat noch niemand geschrieben.",
            "marker" => MarkerCommand(sender, FirstWord(rest).ToLowerInvariant(), After(rest)),
            _ => GestureCommand(sender, rest),
        };
    }

    private static string FirstWord(string text) => text.TrimStart().Split(' ', 2)[0];

    /// <summary>Was nach dem ersten Wort kommt, mit allen Leerzeichen darin.</summary>
    private static string After(string text) => text.TrimStart().Split(' ', 2) is [_, var rest] ? rest.Trim() : "";

    /// <summary>Nur die beiden sehen sie, sonst niemand; auch im Protokoll des Servers steht sie nicht.</summary>
    private string Whisper(PlayerSession s, string name, string text)
    {
        if (name.Length == 0 || text.Length == 0) return "So geht es: /pm <Name> <Text>, antworten mit /r <Text>";
        if (!NamePattern.IsMatch(name) || FindPlayer(name) is not { } other) return "Diesen Spieler gibt es hier gerade nicht.";
        if (other == s) return "Das bist du selbst.";
        if (!s.Together.Whispers.Take(_tickCount)) return "Nicht so schnell.";
        s.Together.LastPartner = other.Name;
        other.Together.LastPartner = s.Name;
        other.Conn.Send(new PrivateChatMsg(s.Name, false, text));
        s.Conn.Send(new PrivateChatMsg(other.Name, true, text));
        return "";
    }

    /// <summary>Für Tests: der gemessene Ping eines Spielers, −1: noch keiner.</summary>
    public int PingForTest(string name)
    {
        int ping = -1;
        RunOnTick(() => ping = FindPlayer(name)?.Together.Ping ?? -1);
        return ping;
    }
}

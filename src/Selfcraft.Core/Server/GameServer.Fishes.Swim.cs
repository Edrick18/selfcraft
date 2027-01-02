using Selfcraft.Core.Audio;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Wie Fische schwimmen: Ziele im Wasser, Schwarm, Flucht, Zappeln an Land. Ein Schritt geschieht nur, wenn der Fisch dort in jeder Drehung
/// Platz hat (<see cref="FishHabitat.Fits"/>), so steckt er nie in Blöcken und kommt nie aus dem Wasser. Nachdenken tut er nur alle
/// <see cref="FishThinkTicks"/> Takte.
/// </summary>
public sealed partial class GameServer
{
    private const int FishThinkTicks = 4;

    private const double FishThink = FishThinkTicks * Dt;

    /// <summary>Drehung in Bogenmaß je Sekunde: gemächlich, auf der Flucht oder an der Schnur.</summary>
    private const double FishTurn = 2.6, FishTurnFast = 9;

    /// <summary>So nahe lässt ein Fisch einen Spieler im Wasser heran: schleichend, ruhig, und je Block Tempo dazu.</summary>
    private const double FishShySneak = 1.6, FishShyStill = 2.5, FishShySpeed = 0.5, FishShyMost = 5.5;

    /// <summary>So nahe lässt er ein fahrendes Boot heran (zur halben Bootslänge dazu); langsamer als das zweite treibt es nur.</summary>
    private const double FishShyBoat = 2.6, FishBoatSpeed = 0.6;

    /// <summary>Wie lange er flieht, und so weit steckt sein Schreck den Schwarm an.</summary>
    private const double FishFleeSeconds = 1.8, FishAlarm = 6;

    /// <summary>So lange zappelt ein Fisch auf dem Trockenen, bis er verendet.</summary>
    private const double FishDrySeconds = 6;

    /// <summary>
    /// Zappeln: So schnell schnellt er hoch (Blöcke je Sekunde, das hebt ihn 0,4 bis 0,7 Blöcke), so weit lässt das bis zum Ende nach, und so lange
    /// liegt er dazwischen still.
    /// </summary>
    private const double FishFlopFrom = 5.6, FishFlopTo = 7, FishFlopTires = 0.3, FishFlopRestFrom = 0.1, FishFlopRestTo = 0.55;

    /// <summary>So oft macht ein Fisch dicht unter der Fläche Ringe oder springt (je Sekunde), in der Dämmerung öfter; Anteil der Sprünge.</summary>
    private const double FishRises = 0.012, FishDuskRises = 3, FishJumps = 0.3;

    /// <summary>Ab dieser Länge (Blöcke) schlägt ein springender Fisch schwer aufs Wasser: Thunfisch, Wels, ein großer Hecht.</summary>
    private const double BigFish = 0.95;

    /// <summary>Nur aus dieser Tiefe kommt er dafür hoch.</summary>
    private const double FishRiseDepth = 2.2;

    /// <summary>
    /// Am Tag zieht die eine Hälfte flach dahin, so weit unter der Fläche, damit man sie vom Ufer und vom Boot aus sieht, ein weiterer Teil in halber
    /// Höhe, damit auch der Taucher ringsum welche hat, der Rest in der Tiefe, die die Art mag; Grundfische bleiben unten
    /// (<see cref="FishHabitat.IsBottom"/>).
    /// </summary>
    private const double FishSunny = 0.5, FishSunnyFrom = 0.5, FishSunnyTo = 1.5, FishMiddle = 0.35, FishMiddleTo = 9;

    /// <summary>Tiefer als dieser Teil des Wassers geht, wer flach oder in halber Höhe zieht, nicht.</summary>
    private const double CruiseShare = 0.7;

    /// <summary>Näher als das erste rechnet ein Fisch in jedem Takt, näher als das zweite in jedem zweiten, sonst in jedem vierten.</summary>
    private const double FishPaceNear = 22, FishPaceFar = 36;

    /// <summary>
    /// Fische sind neugierig: Aus dieser Entfernung kommen sie zu einem Taucher und ziehen in diesem Abstand um ihn herum, so oft bei einem neuen Ziel.
    /// </summary>
    private const double FishCurious = 30, FishCircleNear = 4, FishCircleFar = 9, FishCuriosity = 0.7;

    /// <summary>
    /// Raubfische: Jagden je Sekunde, so weit sehen sie Beute, so lange setzen sie nach, und so erschreckt es die Kleinen ringsum. Sie fressen sie nicht,
    /// sonst nähme der Bestand von selbst ab.
    /// </summary>
    private const double FishHunts = 0.07, FishHuntRange = 7, FishHuntSeconds = 1.3, FishHuntScare = 2.8;

    /// <summary>So oft zerfällt ein Schwarm ab dieser Größe, wenn ihn etwas erschreckt; und so nahe finden zwei der gleichen Art zusammen.</summary>
    private const double ShoalSplits = 0.35, ShoalJoins = 4;
    private const int ShoalSplitsFrom = 7, ShoalJoinsTo = 14;

    /// <summary>So viel Abstand mehr, als ihn erschrecken würde, hält ein Fisch beim Umherschwimmen von Spielern im Wasser.</summary>
    private const double FishBerth = 0.6;

    /// <summary>Führende Fische je Schwarm, in jedem Takt neu gesucht.</summary>
    private readonly Dictionary<int, ServerEntity> _shoals = [];

    /// <summary>Fahrende Boote, Delfine, Haie, Robben und Möwen im Sturz: Mitte und Schreckweite; und wo jedes Boot zuletzt war.</summary>
    private readonly List<(Vec3d At, double Reach)> _fishBoats = [];
    private readonly Dictionary<int, Vec3d> _fishBoatsSeen = [];

    private static Vec3d FishAhead(ServerEntity e) => new(-System.Math.Sin(e.Yaw), 0, -System.Math.Cos(e.Yaw));

    private void SwimFishes()
    {
        _shoals.Clear();
        foreach (var e in _fishes)
            if (e.Fish!.Shoal != 0 && (!_shoals.TryGetValue(e.Fish.Shoal, out var lead) || e.Id < lead.Id)) _shoals[e.Fish.Shoal] = e;
        if (_fishClock % FishThinkTicks == 0)
        {
            WatchBoats();
            WatchEbb();
            _divers.Clear();
            foreach (var s in _players.Values)
                if (!s.Dead && IsDiving(s)) _divers.Add(s);
        }

        foreach (var e in _fishes)
        {
            if (e.Removed) continue;
            var f = e.Fish!;
            var m = f.Mind;
            if ((_fishClock + e.Id) % FishThinkTicks == 0) m.Every = PaceFish(e, f);
            if (m.Every > 1 && (_fishClock + e.Id) % m.Every != 0) continue;
            var p = e.Body.Position;
            var b = p.ToBlockPos();
            if (!_world.IsLoaded(b.X, b.Y, b.Z)) continue;
            if (!Waters.Contains(_world, p))
            {
                FishOnLand(e, f);
                continue;
            }
            m.Dry = 0;
            if ((_fishClock + e.Id) % FishThinkTicks == 0) ThinkFish(e, f);
            SwimFish(e, f, Dt * m.Every);
        }
    }

    /// <summary>
    /// In jedem wievielten Takt dieser Fisch rechnet (<see cref="FishMind.Every"/>): nur wer umherschwimmt und weit genug weg ist, darf Takte auslassen.
    /// </summary>
    private int PaceFish(ServerEntity e, FishState f)
    {
        if (f.LuredBy is not null || f.Mood != FishMood.Roam || f.Mind.FleeTime > 0 || f.Mind.HuntTime > 0 || f.Mind.Dry > 0) return 1;
        double near = double.MaxValue;
        foreach (var s in _players.Values)
        {
            double dx = s.Position.X - e.Body.Position.X, dz = s.Position.Z - e.Body.Position.Z;
            near = System.Math.Min(near, dx * dx + dz * dz);
        }
        return near < FishPaceNear * FishPaceNear ? 1 : near < FishPaceFar * FishPaceFar ? 2 : 4;
    }

    /// <summary>Spieler mit den Augen unter Wasser.</summary>
    private readonly List<PlayerSession> _divers = [];

    private void WatchBoats()
    {
        _fishBoats.Clear();
        foreach (var e in _entities.All)
        {
            if (WaterCreatures.HuntsFish(e.Kind) is > 0 and var reach && !e.Removed) _fishBoats.Add((e.Body.Position + FishAhead(e) * (reach * 0.4), reach));
            else if (e.Brain?.Sea?.Mood == SeaMood.Swoop) _fishBoats.Add((e.Body.Position, 2.2));
            if (e.Boat is not { } boat) continue;
            // Gemessen statt gefragt: so ist es gleich, ob das Boot treibt, geschoben wird oder einen Fahrer hat
            bool moves = _fishBoatsSeen.TryGetValue(e.Id, out var last) && (e.Body.Position - last).Length > FishBoatSpeed * FishThink;
            _fishBoatsSeen[e.Id] = e.Body.Position;
            if (moves && !boat.Def.Quiet) _fishBoats.Add((e.Body.Position, FishShyBoat + boat.Def.HalfLength));
        }
        if (_fishBoatsSeen.Count > 64) _fishBoatsSeen.Clear(); // längst abgebaute Boote vergessen
    }

    // ---------------- Nachdenken ----------------

    private void ThinkFish(ServerEntity e, FishState f)
    {
        var m = f.Mind;
        if (f.LuredBy is { } angler)
        {
            if (!_players.ContainsKey(angler)) ReleaseFish(e, scared: false);
            return; // solange führt ihn die Angel
        }
        m.GoalTime -= FishThink;
        m.FleeTime -= FishThink;
        m.Alone -= FishThink;
        m.HuntTime -= FishThink;

        if (FishThreat(e.Body.Position) is { } from) ScareFish(e, from);
        if (m.FleeTime > 0)
        {
            if (m.GoalTime <= 0 || (f.Goal - e.Body.Position).Length < 0.4) FleeGoal(e, f);
            return;
        }
        f.Mood = FishMood.Roam;
        if (LeaveWithEbb(e, f)) return; // GameServer.Fishes.Ebb.cs
        if (HuntFish(e, f)) return;
        if (!FollowShoal(e, f))
        {
            RoamFish(e, f);
            if (f.Shoal != 0 && _rng.Next(8) == 0) JoinShoals(e, f);
        }
        RiseFish(e, f);
    }

    /// <summary>Ab und zu schießt ein Raubfisch auf einen kleinen los; der und alle ringsum stieben davon. Solange er nachsetzt: <c>true</c>.</summary>
    private bool HuntFish(ServerEntity e, FishState f)
    {
        var m = f.Mind;
        if (!FishHabitat.Hunts(f.Def.Kind)) return false;
        var p = e.Body.Position;
        if (m.HuntTime > 0)
        {
            if (_entities.Get(m.Prey) is not { Removed: false, Fish: { } } prey || (prey.Body.Position - p).Length > FishHuntRange * 1.5)
            {
                m.HuntTime = 0;
                return false;
            }
            var ahead = prey.Body.Position + FishAhead(prey) * 0.4;
            var (half, high) = FishHabitat.Extent(f.Def, f.Size);
            double way = (ahead - p).Length, free = way < 0.01 ? 0 : FishHabitat.Reach(_world, p, ahead, half, high);
            if (free < 0.3 || PassesSwimmer(p, ahead)) m.HuntTime = 0;
            else f.Goal = p + (ahead - p) * (free / way);
            f.Pace = f.Def.Flee * 0.9;
            m.GoalTime = 0.3;
            return m.HuntTime > 0;
        }
        if (_rng.NextDouble() >= FishHunts * FishThink) return false;
        ServerEntity? best = null;
        double near = FishHuntRange;
        foreach (var other in _fishes)
        {
            if (other.Removed || other.Fish is not { LuredBy: null, Mood: FishMood.Roam } o || !FishHabitat.IsPrey(f.Def, o.Def)) continue;
            double dist = (other.Body.Position - p).Length;
            if (dist < near) (best, near) = (other, dist);
        }
        if (best is null) return false;
        (m.Prey, m.HuntTime, m.GoalTime) = (best.Id, FishHuntSeconds, 0.3);
        foreach (var other in _fishes)
            if (!other.Removed && other.Fish is { LuredBy: null } o && FishHabitat.IsPrey(f.Def, o.Def) && (other.Body.Position - best.Body.Position).Length < FishHuntScare) ScareFish(other, p);
        return true;
    }

    /// <summary>Zwei kleine Schwärme derselben Art, die sich begegnen, ziehen zusammen weiter.</summary>
    private void JoinShoals(ServerEntity e, FishState f)
    {
        foreach (var (id, lead) in _shoals)
        {
            if (id == f.Shoal || lead.Removed || lead.Fish is not { Mood: FishMood.Roam } other || other.Def != f.Def || other.Shoal != id
                || (lead.Body.Position - e.Body.Position).Length > ShoalJoins) continue;
            int both = 0;
            foreach (var x in _fishes)
                if (x.Fish!.Shoal == id || x.Fish.Shoal == f.Shoal) both++;
            if (both > ShoalJoinsTo) continue;
            int gone = f.Shoal;
            foreach (var x in _fishes)
                if (x.Fish!.Shoal == gone) x.Fish.Shoal = id;
            return;
        }
    }

    /// <summary>Wovor ein Fisch hier flieht: ein Spieler im Wasser oder ein fahrendes Boot, das zu nahe ist.</summary>
    private Vec3d? FishThreat(Vec3d p)
    {
        foreach (var s in _players.Values)
        {
            if (Unseen(s) || System.Math.Abs(s.Position.X - p.X) > FishShyMost || System.Math.Abs(s.Position.Z - p.Z) > FishShyMost) continue;
            if ((FishSwimmer(s, p) - p).Length < FishShy(s) && InFishWater(s)) return s.Position;
        }
        foreach (var (at, reach) in _fishBoats)
            if ((at - p).Length < reach) return at;
        return null;
    }

    /// <summary>So nahe lässt ein Fisch diesen Spieler heran.</summary>
    private static double FishShy(PlayerSession s) => s.Sneaking ? FishShySneak : System.Math.Min(FishShyMost, FishShyStill + s.Speed * FishShySpeed);

    /// <summary>Die Stelle des Spielers, die einem Fisch in dieser Höhe am nächsten ist: vom ganzen Körper aus, nicht nur von den Füßen.</summary>
    private static Vec3d FishSwimmer(PlayerSession s, Vec3d p) => s.Position with { Y = System.Math.Clamp(p.Y, s.Position.Y, s.Position.Y + 1.6) };

    /// <summary>Steht oder schwimmt er im Wasser? Unten kann eine Wasserpflanze oder eine Stufe sein, darum zählt auch die Hüfte.</summary>
    private bool InFishWater(PlayerSession s) => Waters.Contains(_world, s.Position + new Vec3d(0, 0.2, 0)) || Waters.Contains(_world, s.Position + new Vec3d(0, 0.9, 0));

    /// <summary>
    /// Führt der gerade Weg zu nahe an einem Spieler im Wasser vorbei? Sonst kehrte ein versprengter Fisch nach der Flucht mitten durch ihn zu
    /// seinem Schwarm zurück.
    /// </summary>
    private bool PassesSwimmer(Vec3d from, Vec3d to)
    {
        const double Near = 12;
        foreach (var s in _players.Values)
        {
            if (Unseen(s) || System.Math.Abs(s.Position.X - from.X) > Near || System.Math.Abs(s.Position.Z - from.Z) > Near) continue;
            var body = FishSwimmer(s, (from + to) * 0.5);
            if (Closest(from, to, body) < FishShy(s) + FishBerth && InFishWater(s)) return true;
        }
        return false;
    }

    /// <summary>Kleinster Abstand der Strecke von einem Punkt.</summary>
    private static double Closest(Vec3d from, Vec3d to, Vec3d at)
    {
        var way = to - from;
        double length = way.X * way.X + way.Y * way.Y + way.Z * way.Z;
        var off = at - from;
        double t = length < 1e-9 ? 0 : System.Math.Clamp((off.X * way.X + off.Y * way.Y + off.Z * way.Z) / length, 0, 1);
        return (off - way * t).Length;
    }

    /// <summary>Erschreckt einen Fisch und, was von seinem Schwarm in der Nähe ist. Einen, den die Angel führt, lässt das kalt.</summary>
    private void ScareFish(ServerEntity e, Vec3d from)
    {
        if (e.Fish is not { LuredBy: null } f) return;
        bool fresh = f.Mind.FleeTime <= 0;
        Startle(e, f, from);
        if (!fresh || f.Shoal == 0) return;
        int mates = 1;
        foreach (var other in _fishes)
            if (other != e && !other.Removed && other.Fish is { LuredBy: null } mate && mate.Shoal == f.Shoal)
            {
                mates++;
                if (mate.Mind.FleeTime <= 0 && (other.Body.Position - e.Body.Position).Length < FishAlarm) Startle(other, mate, from);
            }
        if (mates < ShoalSplitsFrom || _rng.NextDouble() >= ShoalSplits) return;
        // Der Schreck fährt mitten hindurch: Wer auf der einen Seite ist, gehört danach zu einem neuen Schwarm
        var way = (e.Body.Position - from) with { Y = 0 };
        int old = f.Shoal, half = _nextShoal++;
        foreach (var other in _fishes)
            if (!other.Removed && other.Fish is { LuredBy: null } mate && mate.Shoal == old
                && (other.Body.Position.X - from.X) * way.Z - (other.Body.Position.Z - from.Z) * way.X > 0) mate.Shoal = half;
    }

    private void Startle(ServerEntity e, FishState f, Vec3d from)
    {
        bool fresh = f.Mind.FleeTime <= 0;
        f.Mood = FishMood.Flee;
        f.Mind.FleeTime = FishFleeSeconds * (0.8 + _rng.NextDouble() * 0.6);
        f.Mind.FleeFrom = from;
        f.Mind.HuntTime = 0;
        f.Mind.Every = 1;
        if (fresh) FleeGoal(e, f);
    }

    /// <summary>
    /// Weg von der Gefahr: dorthin, wo er am weitesten von ihr wegkommt, ohne ihr auf dem Weg näher zu kommen, und etwas tiefer. Steht er mit
    /// dem Rücken zum Ufer, schießt er am Ufer entlang oder schräg an ihr vorbei.
    /// </summary>
    private void FleeGoal(ServerEntity e, FishState f)
    {
        const double Far = 7;
        var p = e.Body.Position;
        if (f.Mind.Home is { } home && (home.Center - p).Length < Far) // mitten hinein, die Nesselfäden tun ihm nichts
        {
            (f.Goal, f.Pace, f.Mind.GoalTime) = (home.Center + new Vec3d((_rng.NextDouble() - 0.5) * 0.3, 0, (_rng.NextDouble() - 0.5) * 0.3), f.Def.Flee, 1.2);
            return;
        }
        var way = p - f.Mind.FleeFrom;
        double away = System.Math.Atan2(-way.X, -way.Z);
        var (half, high) = FishHabitat.Extent(f.Def, f.Size);
        double best = double.MinValue, near = way.Length;
        for (int i = 0; i < 11; i++)
        {
            // erst geradeaus weg, dann abwechselnd links und rechts immer weiter zur Seite
            double turn = (i + 1) / 2 * 0.45 * (i % 2 == 0 ? 1 : -1) + (_rng.NextDouble() - 0.5) * 0.3;
            double yaw = away + turn;
            var goal = p + new Vec3d(-System.Math.Sin(yaw) * Far, -_rng.NextDouble() * 1.5, -System.Math.Cos(yaw) * Far);
            double free = FishHabitat.Reach(_world, p, goal, half, high);
            if (free < 0.5)
            {
                goal = goal with { Y = p.Y };
                free = FishHabitat.Reach(_world, p, goal, half, high);
            }
            goal = p + (goal - p).Normalized() * free;
            double worth = (goal - f.Mind.FleeFrom).Length - (near - Closest(p, goal, f.Mind.FleeFrom)) * 2;
            bool hides = f.Def.Length <= FishHabitat.HidingLength && free > 2 && Waterlife.Sways(_world.GetBlock(goal.ToBlockPos())); // zwischen Pflanzen sieht ihn keiner
            if (hides) worth += 4;
            if (worth <= best) continue;
            best = worth;
            f.Goal = goal;
            if (free >= Far * 0.8 && (hides || i > 2 || f.Def.Length > FishHabitat.HidingLength)) break;
        }
        f.Pace = f.Def.Flee * (0.85 + _rng.NextDouble() * 0.3);
        f.Mind.GoalTime = 1.2;
    }

    /// <summary>Mit dem Schwarm: neben dem führenden Fisch her. <c>false</c>, wenn er selbst führt, allein ist oder nicht hinkommt.</summary>
    private bool FollowShoal(ServerEntity e, FishState f)
    {
        if (f.Shoal == 0 || f.Mind.Home is not null || f.Mind.Alone > 0 || !_shoals.TryGetValue(f.Shoal, out var lead) || lead == e || lead.Removed) return false;
        var leader = lead.Fish!;
        if (leader.LuredBy is not null || leader.Mind.Dry > 0) return false;
        var p = e.Body.Position;
        var (half, high) = FishHabitat.Extent(f.Def, f.Size);
        var ahead = FishAhead(lead);
        var place = lead.Body.Position + f.Mind.Place;
        var gap = place - p;
        double dist = gap.Length;
        var goal = dist < 2 ? place + ahead * 1.6 : place; // nah dran schwimmt er gleichauf in dieselbe Richtung
        if (FishHabitat.Reach(_world, p, goal, half, high) < (goal - p).Length - 0.6)
        {
            goal = lead.Body.Position;
            if (FishHabitat.Reach(_world, p, goal, half, high) < (goal - p).Length - 0.6)
            {
                f.Mind.Alone = 2;
                return false;
            }
        }
        if (PassesSwimmer(p, goal))
        {
            f.Mind.Alone = 1;
            return false;
        }
        double along = gap.X * ahead.X + gap.Z * ahead.Z;
        double pace = dist < 2 ? leader.Mind.Speed + along * 0.8 : f.Def.Swim * 1.5 + (dist - 2) * 0.3;
        f.Goal = goal;
        f.Pace = System.Math.Clamp(pace, 0.12, f.Def.Flee * 0.8);
        f.Mind.GoalTime = 0.5;
        return true;
    }

    /// <summary>Umherschwimmen: ab und zu ein neues Ziel, meist ungefähr voraus und in der Tiefe, die die Art mag; dazwischen steht er fast.</summary>
    private void RoamFish(ServerEntity e, FishState f)
    {
        var m = f.Mind;
        var p = e.Body.Position;
        bool roves = FishWays.Roves(f.Def.Kind);
        if (roves && (f.Goal - p).Length < 1.5) m.GoalTime = 0; // immer in Fahrt
        if (m.GoalTime > 0)
        {
            if ((f.Goal - p).Length < 0.5 && f.Pace > 0.2) f.Pace = f.Def.Swim * 0.25;
            return;
        }
        if (FollowWay(e, f)) return;
        var here = p.ToBlockPos();
        if (m.Cruise < 0 || _rng.Next(6) == 0) m.Cruise = FishCruise(f.Def, here.X, here.Y, here.Z);
        var visit = CuriousAbout(p, f.Def.Length * f.Size);
        var (half, high) = FishHabitat.Extent(f.Def, f.Size);
        double best = 0;
        bool middle = _rng.Next(3) == 0; // jedes dritte Mal genau in die Mitte einer Blockspalte: So treffen sie auch schmale Gräben und Bäche
        for (int i = 0; i < 5; i++)
        {
            // je öfter es misslingt, desto weiter dreht er ab
            double yaw = e.Yaw + (_rng.NextDouble() - 0.5) * (1.6 + i * 1.2);
            double far = roves ? 7 + _rng.NextDouble() * 8 : 2.5 + _rng.NextDouble() * 6;
            var goal = p + new Vec3d(-System.Math.Sin(yaw) * far, 0, -System.Math.Cos(yaw) * far);
            if (visit is { } there && i < 3)
            {
                goal = there + new Vec3d((_rng.NextDouble() - 0.5) * 3, 0, (_rng.NextDouble() - 0.5) * 3);
                far = System.Math.Min((goal - p).Length, 9);
                if (far < 0.5) continue;
                goal = p + (goal - p).Normalized() * far;
            }
            if (middle) goal = goal.ToBlockPos().Center with { Y = p.Y };
            goal = goal with { Y = visit is { } v && i < 3 ? System.Math.Clamp(v.Y, p.Y - 3, p.Y + 3) : FishDepthAt(f, goal, p.Y) };
            double free = FishHabitat.Reach(_world, p, goal, half, high);
            if (free <= best) continue;
            goal = p + (goal - p).Normalized() * free;
            if (PassesSwimmer(p, goal)) continue;
            best = free;
            f.Goal = goal;
            if (free >= far * 0.7) break;
        }
        if (best <= 0) f.Goal = p;
        f.Pace = f.Def.Swim * (roves ? 0.85 + _rng.NextDouble() * 0.3 : 0.55 + _rng.NextDouble() * 0.6) * (IsCold(here) ? FishHabitat.ColdPace : 1);
        // bis dahin, und manchmal bleibt er danach noch stehen
        m.GoalTime = best / f.Pace + (!roves && _rng.NextDouble() < 0.4 ? 1 + _rng.NextDouble() * 3 : 0.2);
    }

    /// <summary>
    /// Eine Stelle neben einem Taucher in der Nähe, zu der ein Fisch aus Neugier zieht, oder null: Er kommt nicht auf ihn zu, sondern zieht in Sichtweite
    /// an ihm vorbei.
    /// </summary>
    private Vec3d? CuriousAbout(Vec3d p, double length)
    {
        if (_divers.Count == 0 || _rng.NextDouble() >= FishCuriosity) return null;
        foreach (var s in _divers)
        {
            var way = p - s.Position;
            double far = System.Math.Sqrt(way.X * way.X + way.Z * way.Z);
            if (far > FishCurious || far < 0.5) continue;
            // ein Stück weiter um ihn herum, aus der Richtung, aus der er kommt
            double at = System.Math.Atan2(way.Z, way.X) + (_rng.Next(2) == 0 ? -1 : 1) * (0.3 + _rng.NextDouble() * 0.9), share = System.Math.Clamp(length / 0.3, 0.45, 1);
            double wide = System.Math.Max(FishShyStill + FishBerth, FishCircleNear * share) + _rng.NextDouble() * (FishCircleFar - FishCircleNear) * share; // kleine kommen näher
            return new Vec3d(s.Position.X + System.Math.Cos(at) * wide, s.Position.Y + 1.4 + (_rng.NextDouble() - 0.6) * 5, s.Position.Z + System.Math.Sin(at) * wide);
        }
        return null;
    }

    /// <summary>Ist das Wasser hier gerade so kalt, dass Fische träge werden und tief stehen?</summary>
    private bool IsCold(BlockPos p) => AirTemperature(p.X, p.Y, p.Z) < FishHabitat.ColdWater;

    /// <summary>Wie tief er die nächste Zeit zieht (<see cref="FishMind.Cruise"/>): nachts und im Winter dort, wo die Art gern ist.</summary>
    private double FishCruise(FishDef def, int x, int y, int z)
    {
        if (_calendar.HourOfDay is <= 6 or >= 18 || FishHabitat.IsBottom(def.Kind)) return 0;
        double roll = _rng.NextDouble();
        if (IsCold(new BlockPos(x, y, z))) roll += FishSunny * 0.7;
        if (roll < FishSunny) return FishSunnyFrom + _rng.NextDouble() * (FishSunnyTo - FishSunnyFrom);
        return roll < FishSunny + FishMiddle ? FishSunnyTo + _rng.NextDouble() * (FishMiddleTo - FishSunnyTo) : 0;
    }

    /// <summary>Die Höhe, in der er an dieser Stelle gern schwimmt; je Ziel ändert sie sich um höchstens zwei Blöcke.</summary>
    private double FishDepthAt(FishState f, Vec3d at, double now)
    {
        if (Waters.SurfaceAt(_world, at.X, now, at.Z, 1, 4) is not { } top) return now;
        int x = (int)System.Math.Floor(at.X), z = (int)System.Math.Floor(at.Z);
        int depth = FishHabitat.DepthBelow(_world, x, (int)System.Math.Floor(top), z, 16);
        double share = System.Math.Clamp(FishHabitat.Depth(f.Def.Kind) + (_rng.NextDouble() - 0.5) * 0.4, 0, 1);
        var (_, high) = FishHabitat.Extent(f.Def, f.Size);
        double y = top - System.Math.Clamp(f.Mind.Cruise > 0 ? System.Math.Min(f.Mind.Cruise, System.Math.Max(FishSunnyTo, depth * CruiseShare)) : share * depth, high + 0.08, System.Math.Max(high + 0.08, depth - high - FishWays.AboveGround(f.Def.Kind)));
        return System.Math.Clamp(y, now - 2, now + 2);
    }

    /// <summary>Ab und zu springt ein Fisch oder macht Ringe an der Oberfläche; daran erkennt man, wo welche stehen.</summary>
    private void RiseFish(ServerEntity e, FishState f)
    {
        double often = FishRises * FishThink;
        if (_rng.NextDouble() >= often * FishDuskRises) return; // erst billig würfeln, dann genauer hinsehen
        double hour = _calendar.HourOfDay;
        bool dusk = System.Math.Min(System.Math.Abs(hour - 6), System.Math.Abs(hour - 18)) < 1.5;
        if (!dusk && _rng.NextDouble() * FishDuskRises >= 1) return;
        var p = e.Body.Position;
        if (Waters.SurfaceAt(_world, p.X, p.Y, p.Z, 0, 0) is not { } top || top - p.Y > FishRiseDepth) return;
        int x = (int)System.Math.Floor(p.X), y = (int)System.Math.Floor(top), z = (int)System.Math.Floor(p.Z);
        if (_world.GetBlock(x, y + 1, z) != BlockIds.Air || _world.GetBlock(x, y + 2, z) != BlockIds.Air) return; // Eis, Seerose, Steg
        ShowRise(e, f, new Vec3d(p.X, top, p.Z), _rng.NextDouble() < FishJumps);
    }

    /// <summary>Der Sprung ist nur ein Bild (<see cref="EntityStrikeMsg"/>): Auf dem Server bleibt der Fisch im Wasser.</summary>
    private void ShowRise(ServerEntity e, FishState f, Vec3d surface, bool jump)
    {
        double length = f.Def.Length * f.Size; // große platschen lauter und etwas tiefer
        float pitch = (float)System.Math.Clamp(1.2 - length * 0.3, 0.82, 1.2), gain = (float)System.Math.Clamp(0.55 + length * 0.4, 0.55, 1);
        if (jump) SendToKnowing(e.Id, new EntityStrikeMsg(e.Id));
        if (jump && length > BigFish) EmitSound(Sound.BigSplash, surface, 1, (float)System.Math.Clamp(1.1 - (length - BigFish) * 0.25, 0.9, 1.1));
        else EmitSound(jump ? Sound.FishJump : Sound.FishRing, surface, gain, pitch);
    }

    // ---------------- Bewegung ----------------

    private void SwimFish(ServerEntity e, FishState f, double dt)
    {
        var m = f.Mind;
        var p = e.Body.Position;
        var (half, high) = FishHabitat.Extent(f.Def, f.Size);
        if (!FishHabitat.Fits(_world, p, half, high))
        {
            SqueezeFish(e, f, half, high, dt);
            return;
        }
        m.Room = null;

        var way = f.Goal - p;
        double level = System.Math.Sqrt(way.X * way.X + way.Z * way.Z), dist = way.Length;
        double pace = System.Math.Min(f.Pace, dist * 3); // sanft ankommen
        double turned = 0;
        if (level > 0.08)
        {
            double want = System.Math.Atan2(-way.X, -way.Z);
            double turn = (f.Mood is FishMood.Flee or FishMood.Hooked || m.HuntTime > 0 ? FishTurnFast : FishTurn) * dt;
            double off = System.Math.IEEERemainder(want - e.Yaw, System.Math.Tau);
            e.Yaw = (float)System.Math.IEEERemainder(e.Yaw + System.Math.Clamp(off, -turn, turn), System.Math.Tau);
            turned = System.Math.Abs(off);
        }
        // Solange er noch dreht, kommt er kaum voran, sonst zöge er große Kreise um sein Ziel
        double ahead = level > 0.08 ? pace * System.Math.Max(0.1, System.Math.Cos(turned)) : 0;
        m.Speed += (ahead - m.Speed) * System.Math.Min(1, (f.Mood == FishMood.Roam && m.HuntTime <= 0 ? 3 : 10) * dt);
        double rise = System.Math.Clamp(way.Y * 1.5, -f.Pace * 0.6, f.Pace * 0.6);
        var go = FishAhead(e) * (m.Speed * dt) + new Vec3d(0, rise * dt, 0);

        if (go.Length < 1e-6 || TryFishStep(e, p + go, half, high)) return; // er steht, oder der Weg ist frei
        // Angestoßen: an der Wand entlang, sonst wenigstens auf oder ab
        bool slid = TryFishStep(e, p + go with { Z = 0 }, half, high) || TryFishStep(e, p + go with { X = 0 }, half, high)
            || TryFishStep(e, p + go with { Y = 0 }, half, high) || TryFishStep(e, p + go with { X = 0, Y = 0 }, half, high)
            || TryFishStep(e, p + go with { Z = 0, Y = 0 }, half, high) || TryFishStep(e, p + go with { X = 0, Z = 0 }, half, high);
        if (!slid) m.Speed *= 0.5;
        if (f.LuredBy is null) m.GoalTime = System.Math.Min(m.GoalTime, 0.3); // bald ein neues Ziel
    }

    private bool TryFishStep(ServerEntity e, Vec3d to, double half, double high)
    {
        if ((to - e.Body.Position).Length < 1e-9 || !FishHabitat.Fits(_world, to, half, high)) return false;
        e.Body.Position = to;
        return true;
    }

    /// <summary>
    /// Um ihn ist es zu eng geworden (jemand hat gebaut, Eis, sinkendes Wasser): Er rettet sich an die nächste Stelle mit Platz. Gibt es keine,
    /// bleibt er, wo er mit weniger Freiraum noch hineinpasst.
    /// </summary>
    private void SqueezeFish(ServerEntity e, FishState f, double half, double high, double dt)
    {
        var m = f.Mind;
        var p = e.Body.Position;
        m.Speed = 0;
        if (m.Room is not { } room || (_fishClock + e.Id) % FishThinkTicks == 0)
        {
            m.Room = FishHabitat.RoomNear(_world, p, half, high) ?? FishHabitat.RoomNear(_world, p, half * 0.5, high * 0.7)
                ?? FishHabitat.RoomNear(_world, p, 0.08, 0.06);
            if (m.Room is not { } found) return;
            room = found;
        }
        var way = room - p;
        double step = System.Math.Min(way.Length, f.Def.Flee * dt);
        if (way.Length < 1e-6) return;
        var to = p + way.Normalized() * step;
        if (Waters.Contains(_world, to)) e.Body.Position = to;
        else if (Waters.Contains(_world, room)) e.Body.Position = room;
        if (f.LuredBy is null) m.GoalTime = 0;
    }

    /// <summary>
    /// Sein Wasser ist weg. Ist nebenan noch welches, rettet er sich hinein; sonst fällt er, zappelt eine Weile und verendet: Dann liegt er als
    /// Gegenstand da.
    /// </summary>
    private void FishOnLand(ServerEntity e, FishState f)
    {
        var m = f.Mind;
        var (half, high) = FishHabitat.Extent(f.Def, f.Size);
        if (m.Dry <= 0 && (FishHabitat.RoomNear(_world, e.Body.Position, half, high) ?? FishHabitat.RoomNear(_world, e.Body.Position, 0.1, 0.08)) is { } wet)
        {
            e.Body.Position = wet;
            return;
        }
        m.Dry += Dt;
        m.Speed = 0;
        if (m.Dry >= FishDrySeconds)
        {
            var item = CatchFish(e);
            SpawnDroppedItem(e.Body.Position, item, Vec3d.Zero, 0.5);
            return;
        }
        // Der Körper rechnet von der Unterseite aus, der Fisch von der Mitte
        var down = new Vec3d(0, e.Body.Height / 2, 0);
        e.Body.Position -= down;
        if (e.Body.OnGround && (m.Rest -= Dt) <= 0)
        {
            double up = (FishFlopFrom + _rng.NextDouble() * (FishFlopTo - FishFlopFrom)) * (1 - FishFlopTires * m.Dry / FishDrySeconds);
            e.Body.Velocity = new Vec3d((_rng.NextDouble() - 0.5) * 3, up, (_rng.NextDouble() - 0.5) * 3);
            m.Rest = FishFlopRestFrom + _rng.NextDouble() * (FishFlopRestTo - FishFlopRestFrom);
            e.Yaw = (float)System.Math.IEEERemainder(e.Yaw + (_rng.NextDouble() - 0.5) * 2, System.Math.Tau);
        }
        e.Body.Step(_world, 0, 0, 0, false, Dt, friction: 4);
        e.Body.Position += down;
    }

    /// <summary>Ein Block hat sich geändert: Verschwindet er oder wird einer gesetzt, erschrecken die Fische daneben. Fließendes Wasser nicht.</summary>
    private void FishesBlockChanged(BlockPos pos, ushort id)
    {
        if (_fishes.Count == 0 || BlockRegistry.IsLiquid(id)) return;
        double reach = id == BlockIds.Air ? FishBreakScare : FishPlaceScare;
        var at = pos.Center;
        foreach (var e in _fishes)
            if (!e.Removed && (e.Body.Position - at).Length < reach) ScareFish(e, at);
    }

    // ---------------- Für Tests und Probelauf ----------------

    private long _fishTime, _fishTicks;

    private void TimeFishes(long from)
    {
        _fishTime += System.Diagnostics.Stopwatch.GetTimestamp() - from;
        _fishTicks++;
    }

    /// <summary>Für Tests: wie lange die Fische im Mittel je Takt gebraucht haben (Millisekunden), seit dem letzten Fragen.</summary>
    public double FishCostForTest()
    {
        double cost = 0;
        RunOnTick(() =>
        {
            cost = _fishTicks == 0 ? 0 : System.Diagnostics.Stopwatch.GetElapsedTime(0, _fishTime).TotalMilliseconds / _fishTicks;
            _fishTime = _fishTicks = 0;
        });
        return cost;
    }

    /// <summary>
    /// Für Tests: so viele Takte nur der Fische auf einmal, ohne auf die Uhr zu warten. <paramref name="each"/> sieht nach jedem Takt alle Fische
    /// und die Welt.
    /// </summary>
    public void TickFishesForTest(int ticks, Action<FishView[], IBlockAccess>? each = null) => RunOnTick(() =>
    {
        for (int i = 0; i < ticks; i++)
        {
            TickFishes();
            each?.Invoke(ViewFishes(), _world);
        }
    });

    private FishView[] ViewFishes()
    {
        CollectFishes();
        return [.. _fishes.Select(e => new FishView(e.Id, e.Fish!.Def.Kind, e.Body.Position, e.Yaw, e.Fish.Size, e.Fish.Shoal, e.Fish.Mood.ToString(), e.Fish.LuredBy))];
    }

    /// <summary>Für Tests und Probelauf: setzt einen Fisch genau hierhin; gibt seine Kennung zurück.</summary>
    public int SpawnFishForTest(FishKind kind, Vec3d at, double size = 1, int shoal = 0, float? yaw = null)
    {
        int id = 0;
        RunOnTick(() =>
        {
            var e = AddFish(Fishes.Get(kind), at, size, shoal);
            e.Yaw = yaw ?? e.Yaw;
            id = e.Id;
        });
        return id;
    }

    /// <summary>Für Tests und Probelauf: alle Fische mit Ort, Schwarm und dem, was sie gerade tun.</summary>
    public FishView[] FishesForTest()
    {
        FishView[] all = [];
        RunOnTick(() => all = ViewFishes());
        return all;
    }

    /// <summary>Für Tests: so viele Sekunden Erscheinen auf einmal, ohne dass die Fische dazwischen schwimmen.</summary>
    public void SpawnFishesForTest(int seconds) => RunOnTick(() =>
    {
        for (int i = 0; i < seconds; i++)
        {
            CollectFishes();
            SpawnFishes();
        }
    });

    /// <summary>Für Tests und Probelauf: nimmt alle Fische aus der Welt.</summary>
    public void RemoveFishesForTest() => RunOnTick(() =>
    {
        CollectFishes();
        foreach (var e in _fishes) _entities.Remove(e);
    });

    /// <summary>Für Tests: fragt wie die Angel nach einem Fisch, der den Köder nimmt; belegt ihn für den Spieler.</summary>
    public int? FishForTest(Vec3d bait, double range, BaitKind kind, int? playerId = null)
    {
        int? id = null;
        RunOnTick(() =>
        {
            CollectFishes();
            if (FishFor(bait, range, kind) is not { } e) return;
            e.Fish!.LuredBy = playerId;
            id = e.Id;
        });
        return id;
    }

    /// <summary>Für Tests: fragt so viele Takte lang alle <paramref name="every"/> Takte wie die Angel; gibt die Kennungen aller Fische zurück, die bissen.</summary>
    public int[] BitesForTest(Vec3d bait, double range, BaitKind kind, int ticks, int every)
    {
        var bites = new List<int>();
        RunOnTick(() =>
        {
            for (int i = 0; i < ticks; i++)
            {
                TickFishes();
                if (i % every == 0 && FishFor(bait, range, kind) is { } e) bites.Add(e.Id);
            }
        });
        return [.. bites];
    }

    /// <summary>
    /// Für Tests: Takte, bis an dieser Montage der erste Fisch anbeißen will, jeden Takt gefragt wie von der Angel; null, wenn in
    /// <paramref name="most"/> Takten keiner kommt.
    /// </summary>
    public int? FirstTakerForTest(AnglingRig rig, Vec3d bait, BaitKind kind, int most)
    {
        int? came = null;
        RunOnTick(() =>
        {
            for (int i = 0; i < most && came is null; i++)
            {
                TickFishes();
                if (rig switch
                    {
                        AnglingRig.Float => FishFor(bait, Angling.BaitRange, kind),
                        AnglingRig.Ground => GroundTaker(bait, kind),
                        _ => SpinnerTaker(bait, kind),
                    } is not null) came = i;
            }
        });
        return came;
    }

    /// <summary>Für Tests: führt einen Fisch wie die Angel an ein Ziel.</summary>
    public void LureFishForTest(int id, int playerId, Vec3d goal, double pace, bool hooked) => RunOnTick(() =>
    {
        if (_entities.Get(id)?.Fish is not { } f) return;
        (f.LuredBy, f.Goal, f.Pace, f.Mood) = (playerId, goal, pace, hooked ? FishMood.Hooked : FishMood.Curious);
    });

    public void ReleaseFishForTest(int id, bool scared) => RunOnTick(() =>
    {
        if (_entities.Get(id) is { } e) ReleaseFish(e, scared);
    });

    public ItemStack CatchFishForTest(int id)
    {
        var item = ItemStack.Empty;
        RunOnTick(() =>
        {
            if (_entities.Get(id) is { } e) item = CatchFish(e);
        });
        return item;
    }

    /// <summary>Für Tests: ein Boot, das der Test selbst bewegt.</summary>
    public TestBoat SpawnBoatForFishTest(BoatKind kind, Vec3d at)
    {
        ServerEntity? e = null;
        RunOnTick(() => e = _entities.SpawnBoat(kind, at, 0));
        return new TestBoat(e!.Body);
    }

    public sealed class TestBoat(EntityBody body)
    {
        public void Move(Vec3d by) => body.Position += by;
    }

    /// <summary>Für den Probelauf: Der Fisch springt jetzt oder macht Ringe.</summary>
    public void RiseFishForTest(int id, bool jump) => RunOnTick(() =>
    {
        if (_entities.Get(id) is { Fish: { } f } e && Waters.SurfaceAt(_world, e.Body.Position.X, e.Body.Position.Y, e.Body.Position.Z, 0, 0) is { } top)
            ShowRise(e, f, e.Body.Position with { Y = top }, jump);
    });
}

/// <summary>Ein Fisch, wie ihn Tests und Probelauf sehen.</summary>
public sealed record FishView(int Id, FishKind Kind, Vec3d At, float Yaw, double Size, int Shoal, string Mood, int? LuredBy);

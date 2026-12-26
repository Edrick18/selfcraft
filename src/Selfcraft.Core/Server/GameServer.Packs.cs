using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Raubtiere ziehen zu, auch wenn das Land schon voller Weidetiere ist: Wer lange an einem Ort bleibt, sähe sonst nie wieder welche. In Land, das jemand
/// eben erst betritt, kommen sie wie bisher mit den übrigen Tieren.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Was ein Spieler zuletzt von Raubtieren um sich hatte.</summary>
    private sealed class PackWatch
    {
        public Vec3d? Place;       // hier fing die Zeit an
        public double Since;       // seit diesem Tag ist keines mehr da
        public bool Fresh;         // seitdem war hier noch keines: Das Land füllt sich gerade
        public double Asked;       // Tag der letzten Frage
        public bool Coming;        // eines ist unterwegs und sucht nur noch einen Platz
    }

    /// <summary>Jede Sekunde je Spieler: Kommen jetzt neue Raubtiere dazu? <paramref name="hunters"/> sind schon da.</summary>
    private bool PackComes(PlayerSession s, int hunters)
    {
        var w = s.Pack;
        double now = _calendar.TotalDays, passed = now - w.Asked;
        w.Asked = now;
        bool moved = w.Place is not { } place || HorizontalDistance(place, s.Position) > CountDistance;
        if (hunters > 0 || moved) (w.Place, w.Since, w.Fresh, w.Coming) = (s.Position, now, hunters == 0, false);
        else if (!w.Coming)
            w.Coming = Packs.Arrives(now - w.Since, passed, _players.Values.Count(p => !p.Dead && HorizontalDistance(p.Position, s.Position) <= CountDistance), _rng.NextDouble());
        return w.Coming;
    }

    /// <summary>In einer neuen Welt erscheint noch kein Raubtier, damit sich jeder erst einrichten kann.</summary>
    private bool TooEarlyForHunters => InstinctsForTest && _calendar.TotalDays - _calendar.StartTime < Packs.QuietDays;

    /// <summary>Dürfen Raubtiere hier mit den übrigen Tieren erscheinen? Nur, solange sich das Land zum ersten Mal füllt.</summary>
    private bool HuntersFill(PlayerSession s) => !InstinctsForTest || !TooEarlyForHunters && s.Pack.Fresh && _calendar.TotalDays - s.Pack.Since <= Packs.QuietDays;

    /// <summary>
    /// Taucht ein Raubtier hier auf? Nicht vor der Nase eines Spielers, nicht im Schein seiner Lampen und nicht in einem Pferch. Unter Dächern erscheint
    /// ohnehin kein Tier (<see cref="Surface"/> sieht von oben).
    /// </summary>
    private bool HunterMayAppear(EntityKind kind, byte breed, Vec3d spot)
    {
        var (x, y, z) = spot.ToBlockPos();
        return !TooNearForHunter(kind, breed, spot)
            && LightRegion.At(_world, x, y, z).Block <= Packs.MostLight && OutOfPen(x, y, z) != false; // GameServer.Pens.cs
    }

    private bool TooNearForHunter(EntityKind kind, byte breed, Vec3d spot)
    {
        double least = Packs.LeastDistance(kind, breed, AirAt(spot)); // bei Kälte wittert der Wolf weiter
        return _players.Values.Any(p => HorizontalDistance(p.Position, spot) < least);
    }

    // ---------------- Für Tests ----------------

    public bool HunterMayAppearForTest(EntityKind kind, BlockPos at, byte breed = 0)
    {
        bool may = false;
        RunOnTick(() => may = HunterMayAppear(kind, breed, new Vec3d(at.X + 0.5, at.Y, at.Z + 0.5)));
        return may;
    }

    /// <summary>
    /// Für Tests: So viele Tage lang verschwindet jedes Raubtier, sobald es da ist, und niemand läuft. Gibt an, nach wie vielen Tagen Ruhe jeweils das nächste
    /// kam, wer und wie viele, und wie weit vom nächsten Spieler.
    /// </summary>
    public (double After, EntityKind Kind, byte Breed, int Count, double Far)[] PacksForTest(double days, double stepSeconds)
    {
        var came = new List<(double, EntityKind, byte, int, double)>();
        RunOnTick(() =>
        {
            SpawnAndDespawn();
            foreach (var e in _entities.All.Where(IsWildHunter).ToList()) _entities.Remove(e);
            double last = _calendar.TotalDays;
            for (double end = last + days; _calendar.TotalDays < end; _calendar.TotalDays += stepSeconds * _calendar.DaysPerSecond)
            {
                SpawnAndDespawn();
                var here = _entities.All.Where(e => !e.Removed && IsWildHunter(e)).ToList();
                if (here.Count == 0) continue;
                came.Add((_calendar.TotalDays - last, here[0].Kind, here[0].Breed, here.Count, here.Min(e => _players.Values.Min(p => HorizontalDistance(p.Position, e.Body.Position)))));
                SpawnAndDespawn(); // jetzt weiß auch der Spieler, dass sie da waren
                foreach (var e in here) _entities.Remove(e);
                last = _calendar.TotalDays;
            }
        });
        return [.. came];
    }
}

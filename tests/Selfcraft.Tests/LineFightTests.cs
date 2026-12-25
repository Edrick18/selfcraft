using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Der Kampf an der Schnur gegen jede Art: Wer dem Fisch bei jedem Schub nachgibt und in den Pausen einholt, landet die meisten; wer nur
/// zieht oder nur nachgibt, verliert die großen. Gezählt werden Anteile gelandeter Fische mit festem Zufall.
/// </summary>
public static class LineFightTests
{
    private const double Dt = 0.05;
    private const int Fish = 300;

    private static readonly RodDef Rod = Angling.Rods[0];

    /// <summary>Eine Spielweise: was die Hand tut, nach dem, was man <c>delay</c> Schritte zuvor sehen konnte.</summary>
    private delegate ReelInput Hand(Seen seen, Random rng, int step);

    private readonly record struct Seen(double Load, bool Surging);

    private static (double Landed, double Snapped, double Slipped, double Seconds) Play(FishKind kind, Hand hand, int delay, double size = 0, RodDef? rod = null, double from = 0)
    {
        var def = Fishes.Get(kind);
        int landed = 0, snapped = 0, slipped = 0;
        double seconds = 0;
        for (int n = 0; n < Fish; n++)
        {
            var rng = new Random(1000 * (int)kind + n);
            double distance = 4 + rng.NextDouble() * 3;
            if (from > 0) distance = from;
            var fight = new LineFight(rod ?? Rod, def, size > 0 ? size : 0.7 + rng.NextDouble() * 0.6, distance, rng);
            var past = new Queue<Seen>();
            for (int i = 0; ; i++)
            {
                past.Enqueue(new Seen(fight.Load, fight.Surging));
                var seen = past.Count > delay ? past.Dequeue() : new Seen(0.5, false);
                var end = fight.Step(Dt, hand(seen, rng, i), distance);
                distance = System.Math.Max(0.5, distance + fight.Speed * Dt);
                if (end == FightEnd.None && i < 20 * 300) continue;
                if (end == FightEnd.Landed) { landed++; seconds += i * Dt; }
                if (end == FightEnd.Snapped) snapped++;
                if (end == FightEnd.Slipped) slipped++;
                break;
            }
        }
        return ((double)landed / Fish, (double)snapped / Fish, (double)slipped / Fish, landed == 0 ? 0 : seconds / landed);
    }

    /// <summary>Gut: eine Viertelsekunde Schrecksekunde, bei jedem Schub nachgeben, sonst einholen.</summary>
    private static ReelInput Good(Seen s, Random rng, int step) => s.Surging || s.Load > 0.9 ? ReelInput.Slack : ReelInput.Pull;

    /// <summary>Nur ziehen, was auch kommt.</summary>
    private static ReelInput Yank(Seen s, Random rng, int step) => ReelInput.Pull;

    /// <summary>Nur nachgeben.</summary>
    private static ReelInput Timid(Seen s, Random rng, int step) => ReelInput.Slack;

    /// <summary>Hastig: im Halbsekundentakt drücken und loslassen, ohne hinzusehen.</summary>
    private static ReelInput Blind(Seen s, Random rng, int step) => step / 10 % 2 == 0 ? ReelInput.Pull : ReelInput.Slack;

    /// <summary>Kleine Fische gelingen mit dem Angelstock jedem, der überhaupt einholt; wer nur nachgibt, verliert auch sie.</summary>
    [Test]
    public static void SmallFishAreEasy()
    {
        foreach (var kind in new[] { FishKind.Perch, FishKind.Trout, FishKind.Herring, FishKind.CaveFish })
        {
            string name = Fishes.Get(kind).Name;
            var good = Play(kind, Good, 5);
            Assert.True(good.Landed >= 0.98, $"{name}, gut gespielt: {good.Landed:P0}");
            Assert.True(good.Seconds is > 3 and < 15, $"{name}: dauert {good.Seconds:0.0} s");
            Assert.True(Play(kind, Yank, 0).Landed >= 0.9, $"{name}: nur ziehen genügt meist");
            var timid = Play(kind, Timid, 0);
            Assert.True(timid.Slipped > timid.Snapped, $"{name}: ohne Einholen schüttelt er meist den Haken ab ({timid.Slipped:P0}, gerissen {timid.Snapped:P0})");
        }
        foreach (var kind in Enum.GetValues<FishKind>())
            Assert.Equal(0.0, Play(kind, Timid, 0).Landed, $"{Fishes.Get(kind).Name}: ohne Einholen landet keiner"); // der große reißt am Ende der Schnur ab
    }

    /// <summary>Große Fische verlangen Gefühl: Wer jedem Schub nachgibt, landet die meisten Hechte, wer nur zieht, dem reißt die Schnur.</summary>
    [Test]
    public static void BigFishNeedFeeling()
    {
        foreach (var (kind, least, late, yank) in new[] { (FishKind.Carp, 0.95, 1.0, 0.6), (FishKind.Cod, 0.95, 0.97, 0.4), (FishKind.Pike, 0.85, 0.7, 0.15), (FishKind.Salmon, 0.75, 0.8, 0.2) })
        {
            string name = Fishes.Get(kind).Name;
            var good = Play(kind, Good, 5);
            Assert.True(good.Landed >= least, $"{name}, gut gespielt: {good.Landed:P0}");
            Assert.True(good.Seconds is > 14 and < 60, $"{name}: dauert {good.Seconds:0.0} s");
            Assert.True(Play(kind, Good, 16).Landed <= late, $"{name}, zu spät nachgegeben: {Play(kind, Good, 16).Landed:P0}");
            var only = Play(kind, Yank, 0);
            Assert.True(only.Landed <= yank && only.Slipped == 0, $"{name}, nur gezogen: {only.Landed:P0}");
        }
        Assert.True(Play(FishKind.Pike, Blind, 0).Landed is > 0.25 and < 0.65, $"Hecht, blind gedrückt: {Play(FishKind.Pike, Blind, 0).Landed:P0}");
        Assert.True(Play(FishKind.Pike, Good, 5, 0.75).Landed > Play(FishKind.Pike, Good, 5, 1.4).Landed, "ein kleiner Hecht ist leichter als ein großer");
    }

    /// <summary>Den Wels hält der Angelstock fast nie; eine längere, festere Schnur (spätere Ruten sind nur Zeilen der Tabelle) schafft ihn.</summary>
    [Test]
    public static void CatfishIsNearlyHopelessWithAStick()
    {
        var stick = Play(FishKind.Catfish, Good, 5);
        Assert.True(stick.Landed <= 0.08 && stick.Snapped >= 0.9, $"Wels am Angelstock: {stick.Landed:P0} gelandet, {stick.Snapped:P0} gerissen");
        var better = Play(FishKind.Catfish, Good, 5, rod: Rod with { Line = 20, Strength = 4.5, Reel = 2.2 });
        Assert.True(better.Landed >= 0.8, $"Wels an einer guten Rute: {better.Landed:P0}");
    }

    /// <summary>Vor dem Reißen warnt die Rute: Zwischen starkem Zug und dem Riss bleibt Zeit zum Nachgeben.</summary>
    [Test]
    public static void TheLineWarnsBeforeItSnaps()
    {
        for (int n = 0; n < 50; n++)
        {
            double distance = 6;
            var fight = new LineFight(Rod, Fishes.Get(FishKind.Pike), 1.2, distance, new Random(n));
            int warned = -1, i = 0;
            FightEnd end;
            while ((end = fight.Step(Dt, ReelInput.Pull, distance)) == FightEnd.None && i < 4000)
            {
                if (fight.Load < 0.85) warned = -1;
                else if (warned < 0) warned = i;
                distance = System.Math.Max(0.5, distance + fight.Speed * Dt);
                i++;
            }
            if (end != FightEnd.Snapped) continue;
            Assert.True(warned >= 0 && (i - warned) * Dt >= 0.2, $"Kampf {n}: nur {(i - warned) * Dt:0.00} s zwischen starkem Zug und Riss");
        }
    }

    /// <summary>Am Ende der Schnur hilft kein Nachgeben mehr, und wer dabei weggeht, zieht selbst am Fisch.</summary>
    [Test]
    public static void EndOfTheLineAndWalkingAway()
    {
        var fight = new LineFight(Rod, Fishes.Get(FishKind.Carp), 1, 8.8, new Random(5));
        double most = 0;
        double distance = 8.8;
        for (int i = 0; i < 30; i++)
        {
            fight.Step(Dt, ReelInput.Slack, distance);
            distance += fight.Speed * Dt;
            most = System.Math.Max(most, fight.Load);
            Assert.True(fight.Line <= Rod.Line, "die Schnur wird nicht länger als sie ist");
        }
        Assert.True(most > 0.6, $"an der ganzen Schnur zieht er mit {most:0.00}");

        var walking = new LineFight(Rod, Fishes.Get(FishKind.Perch), 1, 5, new Random(5));
        distance = 5;
        FightEnd end = FightEnd.None;
        for (int i = 0; i < 100 && end == FightEnd.None; i++)
        {
            distance += 4.3 * Dt; // der Angler rennt davon
            end = walking.Step(Dt, ReelInput.Rest, distance);
            distance += walking.Speed * Dt;
        }
        Assert.Equal(FightEnd.Snapped, end, "wer mit dem Fisch an der Schnur davonläuft, reißt sie ab");
    }

    /// <summary>Auch nach dem weitesten Wurf bleibt Schnur zum Nachgeben; am Ende der Schnur sähe es schlecht aus.</summary>
    [Test]
    public static void TheLongestCastLeavesLineToGive()
    {
        double flat = Angling.Reach(Rod, 1, -0.3) + 0.7, down = Angling.CastDrop + 1; // der Fisch steht hinter dem Köder und tiefer
        double from = System.Math.Sqrt(flat * flat + down * down);
        double Landed(FishKind kind, double at) => Play(kind, Good, 5, from: at).Landed;
        Assert.True(Landed(FishKind.Perch, from) >= 0.98, "Barsch");
        Assert.True(Landed(FishKind.Carp, from) >= 0.9, $"Karpfen: {Landed(FishKind.Carp, from):P0}");
        Assert.True(Landed(FishKind.Pike, from) >= 0.7, $"Hecht: {Landed(FishKind.Pike, from):P0}");
        Assert.True(Landed(FishKind.Pike, Rod.Line - 0.1) < 0.5, "ohne Reserve reißt ein Hecht meist ab");
    }

    /// <summary>Gleicher Zufall, gleicher Kampf; gerechnet wird nie mit etwas Unendlichem.</summary>
    [Test]
    public static void IsRepeatable()
    {
        string Trace(int seed)
        {
            var fight = new LineFight(Rod, Fishes.Get(FishKind.Salmon), 1.1, 6, new Random(seed));
            double distance = 6;
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < 200; i++)
            {
                if (fight.Step(Dt, i / 15 % 2 == 0 ? ReelInput.Pull : ReelInput.Slack, distance) != FightEnd.None) break;
                distance = System.Math.Max(0.5, distance + fight.Speed * Dt);
                Assert.True(double.IsFinite(fight.Tension) && fight.Tension >= 0 && fight.Stamina is >= 0 and <= 1, "endliche Werte");
                sb.Append(fight.Tension.ToString("0.000")).Append(' ');
            }
            return sb.ToString();
        }
        Assert.Equal(Trace(3), Trace(3), "gleicher Zufall");
        Assert.True(Trace(3) != Trace(4), "anderer Zufall, anderer Kampf");
    }
}

using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Angeln, dritter Teil: was ohne Schwimmer an der Schnur hängt. Der Blinker sinkt, wenn man innehält, und steigt beim Einholen; Raubfische ziehen ihm
/// nach und packen zu, wenn er nach einem Zug kurz stockt. Das Senkblei liegt am Grund, mit ihm der Köder. Alle Zahlen vorläufig.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>So schnell sinkt das Senkblei (Blöcke je Sekunde); so dicht über dem Boden liegt es und so dicht unter der Fläche bleibt, was man einholt.</summary>
    private const double SinkerFall = 3.2, SunkLies = 0.08, SunkBelow = 0.28;

    /// <summary>So tief darf es noch hängen, wenn man es neben sich aus dem Wasser hebt.</summary>
    private const double SunkPickUp = 0.7;

    /// <summary>So weit sitzt der Haken hinter dem Senkblei, und so lang ist ein Blinker von der Öse bis zum Haken.</summary>
    private const double SunkLeader = 0.62, SpinnerLong = 0.35;

    /// <summary>So weit riechen die Fische einen Köder am Grund, und so weit sehen sie einen Blinker blitzen.</summary>
    private const double GroundRange = 13, SpinnerRange = 10;

    /// <summary>Annahme eines Blinkers in Bewegung bei einer Art, die ihn liebt; gefragt wird jeder Fisch höchstens jede Sekunde.</summary>
    private const double SpinnerTakes = 0.65;

    /// <summary>So oft muss man höchstens innehalten, bis der Verfolger zupackt. Steht der Blinker länger als so viele Sekunden, ist er uninteressant.</summary>
    private const int SpinnerPauses = 2;
    private const double SpinnerBoring = 1.6;

    /// <summary>So weit bleibt der Verfolger hinter dem Blinker; so nah muss er sein, damit ihn ein Innehalten reizt.</summary>
    private const double SpinnerGap = 0.7, SpinnerNear = 1.9, SpinnerKeen = 1.8, SpinnerLead = 1 / 3.0;

    /// <summary>So lange behält er den Blinker im Maul (dazu etwas nach der Größe): In dieser Zeit muss der Anschlag kommen.</summary>
    private const double SpinnerBite = 0.55, SpinnerBiteBySize = 0.35;

    /// <summary>
    /// Blinker oder Senkblei im Wasser: sinkt, kommt beim Einholen näher und dabei hoch, gleitet über Kanten am Grund und wird am Ende der Schnur
    /// mitgezogen. <c>false</c>, wenn eingeholt wird.
    /// </summary>
    private bool TickSunk(FishingLine l)
    {
        var b = l.Bobber.Body;
        var p = b.Position;
        bool pulling = l.Input == ReelInput.Pull, lead = l.Rig == AnglingRig.Ground;
        if (Waters.SurfaceAt(_world, p.X, p.Y, p.Z) is not { } top) return Reeled(l);

        // waagerecht: Zug der Hand, Ende der Schnur, Strömung (das Blei hält ihr stand)
        var flow = Waters.CurrentAt(_world, p) * BobberDrift;
        var to = lead ? p : p + flow * Dt;
        var tip = RodTip(l.Owner, to);
        var toward = (tip - to) with { Y = 0 };
        double level = toward.Length, height = tip.Y - to.Y, near = ((l.Owner.Position - p) with { Y = 0 }).Length;
        double slant = System.Math.Max(0.01, System.Math.Sqrt(level * level + height * height)), rise = 0;
        bool pulled = pulling;
        if (pulling)
        {
            // Das Blei kommt schräg an der Schnur herauf, der Blinker läuft lange in seiner Tiefe; vor den Füßen geht es bei beiden steil hoch
            double flat = lead ? level / slant : 1;
            rise = lead || near < BobberPickUp ? l.Rod.Reel * System.Math.Max(0.15, height / slant) : Angling.SpinnerRun(l.Float.Bait).Rise;
            if (level > 1e-3) to += toward * (System.Math.Min(level, l.Rod.Reel * flat * Dt) / level);
        }
        double reach = System.Math.Sqrt(System.Math.Max(0.25, l.Rod.Line * l.Rod.Line - height * height));
        if (level > reach)
        {
            to += toward * ((level - reach) / level);
            pulled = true;
        }
        l.Towed = System.Math.Max(0, l.Towed + System.Math.Max(0, level - reach) - System.Math.Max(BobberDrift, flow.Length) * Dt);

        // Unter einem Rumpf liegt es frei; nur was höher als der Kiel hängt, stößt an
        bool aboard = false;
        if (HullOver(to, HullRim) is { } hull && to.Y > hull.Hull.Position.Y - 0.1)
        {
            aboard = pulling && hull == l.Owner.Boat?.Boat && top - p.Y < SunkPickUp;
            to = BesideHull(hull, to);
        }

        to = to with { Y = p.Y };
        if (!Waters.Contains(_world, to))
        {
            // Vor einer Kante am Grund gleitet es an ihr hoch; ist dahinter kein Wasser mehr, ist dort das Ufer
            bool over = Waters.SurfaceAt(_world, to.X, top, to.Z, 0, 1) is not null, stuck = p.Y >= top - SunkBelow;
            if (pulled && (!over || stuck)) return Reeled(l);
            to = p;
            if (pulled) rise = l.Rod.Reel;
        }
        else if (Waters.SurfaceAt(_world, to.X, to.Y, to.Z) is { } there) top = there;
        double y = rise > 0 ? System.Math.Max(to.Y, System.Math.Min(top - SunkBelow, to.Y + rise * Dt))
            : Settled(to, to.Y - (lead ? SinkerFall : Angling.SpinnerRun(l.Float.Bait).Sink) * Dt);
        if (Waters.Contains(_world, to with { Y = y })) to = to with { Y = y };
        b.Position = to;

        near = ((l.Owner.Position - to) with { Y = 0 }).Length;
        if (aboard || l.Towed > TowMost || pulling && near < BobberPickUp && top - to.Y < SunkPickUp) return Reeled(l);
        l.Tension = pulled ? lead ? 0.24f : 0.18f : lead ? 0.05f : 0;
        return true;
    }

    private bool Reeled(FishingLine l)
    {
        LoseFish(l, scared: false);
        Return(l);
        return false;
    }

    /// <summary>So tief kann es sinken: höchstens bis auf den Block darunter.</summary>
    private double Settled(Vec3d p, double y)
    {
        var below = new Vec3d(p.X, y - SunkLies, p.Z).ToBlockPos();
        return BlockRegistry.IsLiquid(_world.GetBlock(below)) ? y : System.Math.Min(p.Y, below.Y + 1 + SunkLies);
    }

    // ---------------- Wer kommt ----------------

    /// <summary>
    /// Der nächste freie Fisch in der Nähe, der jetzt zugreifen will und hinkommt, sonst null. Wie <see cref="FishFor"/> fragt es jeden höchstens einmal je
    /// Sekunde; wie gern er will, sagt <paramref name="chance"/>.
    /// </summary>
    private ServerEntity? TakerNear(Vec3d bait, double range, Func<FishState, double> chance)
    {
        ServerEntity? taker = null;
        double best = double.MaxValue, share = -1;
        foreach (var e in _fishes)
        {
            if (e.Removed || e.Fish is not { LuredBy: null, Mood: FishMood.Roam } f || f.Mind.Dry > 0 || _fishClock < f.Mind.NextLook) continue;
            double dist = (e.Body.Position - bait).Length;
            if (dist > range) continue;
            f.Mind.NextLook = _fishClock + TicksPerSecond;
            if (share < 0) share = FishShare(bait, range);
            if (dist >= best || _rng.NextDouble() >= chance(f) * share * (f.Mind.Puddle ? PuddleBite : 1)) continue;
            var (half, high) = FishHabitat.Extent(f.Def, f.Size);
            var mouth = bait + new Vec3d(0, high, 0);
            if ((e.Body.Position - mouth).Length - FishHabitat.Reach(_world, e.Body.Position, mouth, half, high) > half + FishBaitGap) continue;
            (taker, best) = (e, dist);
        }
        return taker;
    }

    /// <summary>Wer den Köder am Grund nimmt (<see cref="Angling.GroundTaste"/>).</summary>
    private ServerEntity? GroundTaker(Vec3d bait, BaitKind kind) =>
        TakerNear(bait, GroundRange, f => System.Math.Min(0.9, FishAppetite(f.Def, kind) * Angling.GroundTaste(f.Def, f.Size)));

    /// <summary>Wer dem Blinker nachzieht (<see cref="Angling.Chases"/>).</summary>
    private ServerEntity? SpinnerTaker(Vec3d lure, BaitKind kind) =>
        TakerNear(lure, SpinnerRange, f => SpinnerTakes * Angling.Chases(f.Def.Kind, kind) * FishHabitat.Bites(f.Def, _calendar.HourOfDay));

    // ---------------- Blinker ----------------

    /// <summary>
    /// Der Fisch hinter dem Blinker: Er zieht ihm nach, ohne ihn einzuholen; hält die Hand inne, rückt er auf, und beim ersten oder zweiten Mal schießt er
    /// darauf zu. Zupfen gibt es nicht. Zieht die Hand gerade, wenn er zupackt, hängt er von allein.
    /// </summary>
    private void TickSpin(FishingLine l)
    {
        bool moving = l.Input == ReelInput.Pull, paused = !moving && l.Still <= 0;
        l.Still = moving ? 0 : l.Still + Dt;
        var lure = l.Bobber.Body.Position;
        if (l.Fish is null)
        {
            if (!moving || SpinnerTaker(lure, l.Float.Bait) is not { } taker) return;
            Lure(l, taker);
            l.Nibbles = 1 + _rng.Next(SpinnerPauses);
        }
        if (l.Fish is not { Removed: false, Fish: { } f } fish || f.LuredBy != l.Owner.Id)
        {
            l.Fish = null;
            l.Tasting = false;
            if (l.Phase != FishingPhase.Waiting) SetPhase(l, FishingPhase.Waiting);
            return;
        }

        double half = f.Def.Length * f.Size / 2, off = (fish.Body.Position - lure).Length;
        var behind = (lure - l.Owner.Position) with { Y = 0 };
        behind = behind.Length > 0.05 ? behind.Normalized() : Hunting.Direction(l.Owner.Yaw, 0);
        if (l.Phase == FishingPhase.Bite)
        {
            l.Tension = 0.5f;
            // Er hält es quer im Maul, wo er es gepackt hat
            var from = fish.Body.Position - lure;
            f.Goal = lure + (from.Length > 0.05 ? from.Normalized() : behind) * (half + SpinnerLong);
            f.Pace = f.Def.Swim * 0.4;
            if (_tickCount >= l.Next) LoseFish(l, scared: true); // gemerkt, dass das Metall ist
            return;
        }
        if (!l.Tasting && l.Still > SpinnerBoring || (_tickCount - l.Since) * Dt > CuriousSeconds)
        {
            LoseFish(l, scared: false);
            return;
        }
        if (paused && off < half + SpinnerNear && --l.Nibbles <= 0) l.Tasting = true;
        f.Mood = FishMood.Curious;
        if (!l.Tasting)
        {
            double gap = half + SpinnerLong + (moving ? SpinnerGap : SpinnerGap / 2);
            // Fische kommen sanft an ihrem Ziel an und hängen einem, das davonzieht, nach: Das Ziel liegt um so viel weiter vorn
            f.Goal = lure + behind * (moving ? gap - l.Rod.Reel * SpinnerLead : gap);
            // Je weiter er zurückliegt, desto mehr legt er sich ins Zeug; dran ist er so schnell wie der Blinker
            f.Pace = moving || off > gap + 1 ? System.Math.Clamp(l.Rod.Reel + (off - gap) * SpinnerKeen, 0.3, System.Math.Max(f.Def.Swim * 1.6, l.Rod.Reel * 1.8)) : f.Def.Swim * 0.5;
            return;
        }
        f.Goal = lure;
        f.Pace = f.Def.Flee;
        if (off > half + SpinnerLong + 0.1) return;
        f.Mood = FishMood.Nibble;
        SetPhase(l, FishingPhase.Bite);
        l.Next = _tickCount + (long)((SpinnerBite + SpinnerBiteBySize * System.Math.Min(1, 2 * half)) * TicksPerSecond);
        l.Tension = 0.5f;
        if (moving) Strike(l);
        else EmitSound(Sound.FishFlap, lure, 0.8f);
    }
}

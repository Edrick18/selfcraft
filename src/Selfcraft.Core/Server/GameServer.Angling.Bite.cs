using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Angeln, zweiter Teil: Ein Fisch sieht den Köder, kommt, zupft und beißt; im richtigen Augenblick angeschlagen, kämpft er an der Schnur
/// (<see cref="LineFight"/>), bis er müde an Land gezogen wird oder loskommt. Welcher Fisch kommt und wie er schwimmt, entscheidet
/// GameServer.Fishes.cs; hier stehen nur Stimmung, Ziel und Tempo.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>So oft zupft er höchstens, so lange dauert ein Zupfer, und so lange wartet er dazwischen (kürzeste und längste Zeit).</summary>
    private const int NibblesMost = 4;
    private const double NibbleSeconds = 0.35, NibbleWaitLeast = 0.45, NibbleWaitMost = 1.7;

    /// <summary>So lange bleibt der Schwimmer unten: In dieser Zeit muss der Anschlag kommen, kleine Fische lassen eher los.</summary>
    private const double BiteLeast = 0.9, BiteBySize = 0.7;

    /// <summary>Länger sucht ein Fisch den Köder nicht.</summary>
    private const double CuriousSeconds = 20;

    /// <summary>So tief hängt der Köder unter dem Schwimmer, wenn das Wasser tief genug ist.</summary>
    private const double BaitDepth = 0.7;

    /// <summary>Bis zum Angler fliegt der zappelnde Fisch so lange durch die Luft.</summary>
    private const double LandSeconds = 1.5;

    /// <summary>Reißt die Schnur, sind Haken und Vorfach weg: So viel nutzt sich die Rute dabei ab (ein gelandeter Fisch kostet eins).</summary>
    private const int SnapWear = 6;

    // ---------------- Biss ----------------

    private void TickBite(FishingLine l)
    {
        var bait = BaitPoint(l);
        if (l.Fish is null)
        {
            // Wer gerade einholt, zieht den Köder weg; sonst fragt die Angel jeden Takt, ob einer kommt
            if (l.Input == ReelInput.Pull || (l.Rig == AnglingRig.Ground ? GroundTaker(bait, l.Float.Bait) : FishFor(bait, Angling.BaitRange, l.Float.Bait)) is not { } taker) return;
            Lure(l, taker);
        }
        if (l.Fish is not { Removed: false, Fish: { } f } fish || f.LuredBy != l.Owner.Id)
        {
            l.Fish = null;
            l.Tasting = false;
            if (l.Phase != FishingPhase.Waiting) SetPhase(l, FishingPhase.Waiting);
            return;
        }

        // Er steht mit dem Maul am Köder; liegt der am Grund, senkt er den Kopf darüber
        if (l.Rig == AnglingRig.Ground) bait += new Vec3d(0, FishHabitat.Extent(f.Def, f.Size).High, 0);
        var away = fish.Body.Position - bait;
        double half = f.Def.Length * f.Size / 2, off = away.Length;
        var side = (away with { Y = 0 }).Length > 0.05 ? (away with { Y = 0 }).Normalized() : new Vec3d(1, 0, 0);
        f.Goal = bait + side * half;
        f.Pace = f.Def.Swim * (off > half + 1.5 ? 1.3 : 0.6);

        if (!l.Tasting)
        {
            f.Mood = FishMood.Curious;
            if (off <= half + 0.4)
            {
                l.Tasting = true;
                l.Nibbles = 1 + _rng.Next(NibblesMost);
                l.Next = _tickCount + NibbleWait();
            }
            else if ((_tickCount - l.Since) * Dt > CuriousSeconds) LoseFish(l, scared: false); // kommt nicht heran
            return;
        }
        if (_tickCount < l.Next)
        {
            if (l.Phase == FishingPhase.Nibble) l.Tension = 0.1f;
            else if (l.Phase == FishingPhase.Bite) l.Tension = 0.3f;
            return;
        }
        switch (l.Phase)
        {
            case FishingPhase.Waiting when l.Nibbles > 0:
                l.Nibbles--;
                f.Mood = FishMood.Nibble;
                SetPhase(l, FishingPhase.Nibble);
                l.Next = _tickCount + (long)(NibbleSeconds * TicksPerSecond);
                Twitch(l, Sound.BobberNibble, Sound.BellSoft);
                break;
            case FishingPhase.Nibble:
                SetPhase(l, FishingPhase.Waiting);
                l.Next = _tickCount + NibbleWait();
                break;
            case FishingPhase.Waiting:
                f.Mood = FishMood.Nibble;
                SetPhase(l, FishingPhase.Bite);
                l.Next = _tickCount + (long)((BiteLeast + BiteBySize * System.Math.Min(1, f.Def.Length * f.Size)) * TicksPerSecond);
                l.Tension = 0.3f;
                Twitch(l, Sound.BobberDive, Sound.BellLoud);
                break;
            default: // zu spät: Er hat den Köder abgezogen und ist weg
                TakeBait(l);
                LoseFish(l, scared: false);
                break;
        }
    }

    /// <summary>Was man vom Zupfen und vom Biss hört: den Schwimmer im Wasser oder das Glöckchen an der Spitze der Grundrute.</summary>
    private void Twitch(FishingLine l, Sound floating, Sound bell)
    {
        if (l.Rig == AnglingRig.Ground) EmitSound(bell, RodTip(l.Owner, l.Bobber.Body.Position));
        else EmitSound(floating, l.Bobber.Body.Position);
    }

    private long NibbleWait() => (long)((NibbleWaitLeast + _rng.NextDouble() * (NibbleWaitMost - NibbleWaitLeast)) * TicksPerSecond);

    /// <summary>Wo der Köder hängt: unter dem Schwimmer, in flachem Wasser entsprechend höher.</summary>
    private Vec3d BaitPoint(FishingLine l)
    {
        var p = l.Bobber.Body.Position;
        if (l.Rig == AnglingRig.Ground) return p + new Vec3d(0, 0.1, 0); // neben dem Senkblei
        double depth = Waters.DepthAt(_world, p.X, p.Y, p.Z, 3);
        return p - new Vec3d(0, System.Math.Min(BaitDepth, depth * 0.55), 0);
    }

    private void Lure(FishingLine l, ServerEntity fish)
    {
        if (fish.Fish is not { } f) return;
        f.LuredBy = l.Owner.Id;
        f.Mood = FishMood.Curious;
        l.Fish = fish;
        l.Tasting = false;
        l.Since = _tickCount;
    }

    /// <summary>Der Köder ist weg, am Haken hängt nichts mehr.</summary>
    private void TakeBait(FishingLine l)
    {
        l.Bait = ItemStack.Empty;
        if (l.Float.Bait == BaitKind.None) return;
        l.Float.Bait = BaitKind.None;
        ResendEntity(l.Bobber);
    }

    /// <summary>Der Fisch schwimmt wieder frei; der Schwimmer liegt ruhig auf dem Wasser.</summary>
    private void LoseFish(FishingLine l, bool scared)
    {
        if (l.Fish is { Removed: false } fish && fish.Fish?.LuredBy == l.Owner.Id) ReleaseFish(fish, scared);
        l.Fish = null;
        l.Fight = null;
        l.Tasting = false;
        if (l.Phase is FishingPhase.Nibble or FishingPhase.Bite or FishingPhase.Fight) SetPhase(l, FishingPhase.Waiting);
    }

    /// <summary>Der Anschlag: Beim Biss hängt er, vorher verscheucht der Ruck ihn.</summary>
    private void Strike(FishingLine l)
    {
        if (l.Fish is not { Removed: false, Fish: { } f } fish || l.Phase == FishingPhase.Fight) return;
        if (l.Phase != FishingPhase.Bite)
        {
            if (l.Rig != AnglingRig.Spinner) LoseFish(l, scared: l.Tasting); // den Blinker holt man ja in Zügen ein
            return;
        }
        if (l.Rig != AnglingRig.Spinner) TakeBait(l);
        f.Mood = FishMood.Hooked;
        l.Fight = new LineFight(l.Rod, f.Def, f.Size, (fish.Body.Position - RodTip(l.Owner, fish.Body.Position)).Length, _rng);
        SetPhase(l, FishingPhase.Fight);
        EmitSound(Sound.FishFlap, l.Bobber.Body.Position, 0.7f);
    }

    // ---------------- Kampf ----------------

    private void TickFight(FishingLine l)
    {
        var s = l.Owner;
        if (l.Fish is not { Removed: false, Fish: { } f } fish || f.LuredBy != s.Id || l.Fight is not { } fight)
        {
            LoseFish(l, scared: false);
            return;
        }
        var p = fish.Body.Position;
        var tip = RodTip(s, p);
        var line = p - tip;
        double distance = line.Length, half = f.Def.Length * f.Size / 2;
        var along = line.Normalized();
        var level = (p - s.Position) with { Y = 0 };
        var outward = level.Length > 0.05 ? level.Normalized() : Hunting.Direction(s.Yaw, 0);

        bool surged = fight.Surging;
        var end = fight.Step(Dt, l.Input, distance, AtBank(s, p, outward, half, level.Length));
        l.Tension = (float)System.Math.Min(1.1, fight.Load);

        f.Mood = FishMood.Hooked;
        var way = along * fight.Speed;
        if (fight.Surging && !fight.Tired)
        {
            // quer zur Schnur und dabei nach unten; an der straffen Schnur schwenkt er im Bogen
            var across = new Vec3d(-outward.Z, 0, outward.X);
            way += across * (fight.Side * f.Def.Flee * 0.5) - new Vec3d(0, f.Def.Flee * 0.12, 0);
        }
        else if (fight.Tired) way += new Vec3d(0, 0.35, 0); // müde kommt er an die Oberfläche
        double pace = way.Length;
        f.Pace = System.Math.Max(0.1, pace);
        f.Goal = pace < 0.05 ? p : p + way * (System.Math.Max(1, pace) / pace);

        if (l.Rig == AnglingRig.Ground && fight.Surging && !surged) EmitSound(Sound.BellSoft, tip); // jeder Ruck läutet

        // Der Schwimmer sitzt ein Stück vor dem Fisch an der Schnur und wird unter Wasser gezogen. Den Haken des Blinkers hat er im Maul, das Senkblei
        // sitzt eine Hakenlänge davor
        var at = l.Rig switch
        {
            AnglingRig.Spinner => p + FishAhead(fish) * half - along * SpinnerLong,
            AnglingRig.Ground => p + FishAhead(fish) * half - along * System.Math.Min(distance * 0.5, SunkLeader),
            _ => p - along * System.Math.Min(distance * 0.5, half + 0.6),
        };
        if (HullOver(at, HullRim) is { } hull) at = BesideHull(hull, at);
        double top = Waters.SurfaceAt(_world, at.X, p.Y, at.Z, 2, 2) ?? at.Y;
        l.Bobber.Body.Position = at with { Y = System.Math.Min(System.Math.Max(at.Y, p.Y), top - 0.12 * System.Math.Min(1, fight.Load)) };

        switch (end)
        {
            case FightEnd.Snapped:
                EmitSound(Sound.LineSnap, tip);
                if (s.Inventory.SelectedStack is var rod && rod.Id == l.Rod.Item)
                {
                    s.Inventory.SetSlot(s.Inventory.Selected, Worn(rod, SnapWear));
                    if (s.Inventory.SelectedStack.IsEmpty) s.Broken = (s.Inventory.Selected, rod); // Nachrücken
                }
                SendInventory(s);
                LoseFish(l, scared: true);
                TakeBait(l); // auch ein Blinker ist weg
                EndLine(l, FishingPhase.Lost);
                break;
            case FightEnd.Slipped:
                LoseFish(l, scared: false);
                break;
            case FightEnd.Landed:
                Land(l, fish, f);
                break;
        }
    }

    /// <summary>
    /// Kann der Fisch nicht näher zum Angler schwimmen, weil dort das Ufer oder dessen Boot ist? Nur auf den letzten Metern, nicht an einer Insel weit
    /// draußen.
    /// </summary>
    private bool AtBank(PlayerSession s, Vec3d p, Vec3d outward, double half, double away)
    {
        if (away > 5.5) return false;
        var next = p - outward * (half + 0.6);
        if (s.Boat?.Boat is { } own && HullGap(own, next) < 0.1) return true;
        return Waters.DepthAt(_world, next.X, p.Y + 0.5, next.Z, 3) < 0.5;
    }

    private void Land(FishingLine l, ServerEntity fish, FishState f)
    {
        l.From = fish.Body.Position;
        l.Float.Catch = f.Def.Kind;
        l.Float.CatchSize = f.Size;
        l.Catch = CountFish(l.Owner, CatchFish(fish));
        l.Fish = null;
        l.Fight = null;
        l.Tension = (float)System.Math.Clamp(0.2 + f.Def.Length * f.Size * 0.5, 0.25, 0.8);
        SetPhase(l, FishingPhase.Landed);
        ResendEntity(l.Bobber);
        EmitSound(Sound.FishFlap, l.From);
        WearSelected(l.Owner);
    }

    private void TickLanding(FishingLine l)
    {
        double t = (_tickCount - l.Since) * Dt / LandSeconds;
        if (t >= 1)
        {
            EndLine(l);
            return;
        }
        var hand = RodTip(l.Owner, l.From) - new Vec3d(0, 0.35, 0);
        double ease = t * t * (3 - 2 * t);
        l.Bobber.Body.Position = l.From + (hand - l.From) * ease + new Vec3d(0, 0.9 * System.Math.Sin(System.Math.PI * t) + 0.5 * ease, 0);
        if ((_tickCount - l.Since) % 7 == 6) EmitSound(Sound.FishFlap, l.Bobber.Body.Position, 0.8f);
    }

    // ---------------- Für Tests und Probelauf ----------------

    /// <summary>Für Tests: wie es um die Angel eines Spielers steht; null, wenn keine Schnur draußen ist.</summary>
    public (FishingPhase Phase, float Tension, Vec3d Bobber, int Fish, BaitKind Bait, double Stamina, bool Surging, bool Returning)? LineForTest(string name)
    {
        (FishingPhase, float, Vec3d, int, BaitKind, double, bool, bool)? result = null;
        RunOnTick(() =>
        {
            if (_lines.Values.FirstOrDefault(l => l.Owner.Name == name) is { } l)
                result = (l.Phase, l.Tension, l.Bobber.Body.Position, l.Fish?.Id ?? 0, l.Float.Bait, l.Fight?.Stamina ?? 1, l.Fight?.Surging ?? false, l.Returning);
        });
        return result;
    }

    /// <summary>Für Tests und den Probelauf: die Schnur im Kampf; null, wenn keiner dran ist.</summary>
    public (double Line, double Load, double Strain, bool Slipping)? FightForTest(string name)
    {
        (double, double, double, bool)? result = null;
        RunOnTick(() =>
        {
            if (_lines.Values.FirstOrDefault(l => l.Owner.Name == name)?.Fight is { } f) result = (f.Line, f.Load, f.Strain, f.Slipping);
        });
        return result;
    }

    /// <summary>
    /// Für Tests und den Probelauf: Dieser Fisch hat den Köder gesehen, auch wenn er schon von allein gekommen ist. <c>false</c>, wenn er anderswo
    /// beschäftigt ist, ein anderer am Köder ist oder keine Schnur liegt.
    /// </summary>
    public bool LureForTest(string name, int fish)
    {
        bool done = false;
        RunOnTick(() =>
        {
            var l = _lines.Values.FirstOrDefault(x => x.Owner.Name == name);
            done = l?.Fish is { Removed: false } on && on.Id == fish;
            if (l is not { Phase: FishingPhase.Waiting, Fish: null }
                || _entities.Get(fish) is not { Removed: false, Fish.LuredBy: null } e) return;
            Lure(l, e);
            if (l.Rig == AnglingRig.Spinner) l.Nibbles = 1;
            done = true;
        });
        return done;
    }

    /// <summary>Für Tests und den Probelauf: das in die Nebenhand.</summary>
    public void SetOffHandForTest(string name, ItemStack stack) => RunOnTick(() =>
    {
        if (_players.Values.FirstOrDefault(p => p.Name == name) is not { } s) return;
        s.OffHand = stack;
        SendInventory(s);
    });

    /// <summary>Für den Probelauf: den Fisch an der Schnur müde machen (1 frisch, 0 am Ende).</summary>
    public void TireFishForTest(string name, double stamina) => RunOnTick(() =>
        _lines.Values.FirstOrDefault(l => l.Owner.Name == name)?.Fight?.TireForTest(stamina));
}

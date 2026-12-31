using Selfcraft.Core.Audio;
using Selfcraft.Core.Content.Wool;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Server;

// Schafe scheren (Content/Wool): die Schere in der Hand, rechte Taste am lebenden Schaf halten, wie beim Melken.
public sealed partial class GameServer
{
    private double FleeceLength(ServerEntity e) => Fleece.Length(e.Care.ShornAt, GameHours);

    /// <summary>Was man vom Vlies dieses Schafs sieht (<see cref="Fleece.LookOf"/>).</summary>
    private byte FleeceLook(ServerEntity e, CreatureBrain b) => Fleece.LookOf(FleeceLength(e), b.Generation, e.Breed);

    private void HandleShear(PlayerSession s, ServerEntity e, LivestockDef def, CreatureBrain b, bool finish)
    {
        if ((e.Body.Position - s.Position).Length > PlayerAttackReach + 1 || !WithHim(s, e) && !MayHandle(s, e.Body.Position, Content.ClaimRight.Use)) return;
        void Say(string text) => s.Conn.Send(new ChatMsg(ChatKind.Reply, text));
        string name = Livestock.Name(def.Kind, b.Variant);
        if (!Fleece.Grows(e.Kind, b.Variant)) { if (!finish) Say("Ein Lamm wird noch nicht geschoren."); return; }
        double length = FleeceLength(e);
        if (length < Fleece.ShearFrom) { if (!finish) Say($"Zu kurz: {Fleece.Describe(length)}."); return; }
        double clock = (double)_tickCount / TicksPerSecond;
        if (!finish)
        {
            if (b.Sleep <= 0 && _rng.NextDouble() < Livestock.MilkAggroChance(b.Generation) * (e.Care.PetUntil > GameHours ? Content.Animals.Care.PettedMilkUnrest : 1))
            {
                s.ButcherTarget = -1;
                b.Provoked = true;
                b.TargetPlayer = s.Id;
                b.FightTime = def.FightSeconds;
                Say($"{(b.Variant == Livestock.Male ? "Der" : "Das")} {name} wehrt sich.");
                return;
            }
            s.ButcherTarget = e.Id;
            s.ButcherStart = clock;
            return;
        }
        if (s.ButcherTarget != e.Id || clock - s.ButcherStart < Fleece.Seconds - 0.5) return; // Spielraum für Bildrate und Laufzeit
        s.ButcherTarget = -1;
        var wool = Fleece.Wool(e.Breed, Fleece.WearsWool(e.Breed, b.Generation), Fleece.Yield(e.Breed, e.Nutrition, b.Generation, length));
        e.Care.ShornAt = GameHours;
        WearSelected(s);
        GiveOrDrop(s, wool, e.Body.Position + new Vec3d(0, 0.6, 0));
        EmitSound(Sound.WearCloth, e.Body.Position + new Vec3d(0, 0.6, 0), 0.7f, 0.9f); // das Vlies fällt
        SendInventory(s);
        ShowMarks(e);
    }

    /// <summary>Für Tests und den Probelauf: vor so vielen Spieltagen geschoren; null: noch nie.</summary>
    public void SetShornForTest(int entity, double? daysAgo) => RunOnTick(() =>
    {
        if (_entities.Get(entity) is not { } e) return;
        e.Care.ShornAt = daysAgo is { } d ? GameHours - 24 * d : null;
        ShowMarks(e);
    });

    /// <summary>Für Tests: Länge des Vlieses und was man davon sieht; null ohne Vlies.</summary>
    public (double Length, byte Look)? FleeceForTest(int entity)
    {
        (double, byte)? found = null;
        RunOnTick(() =>
        {
            if (_entities.Get(entity) is { Removed: false, Brain: { } b } e && Fleece.Grows(e.Kind, b.Variant)) found = (FleeceLength(e), FleeceLook(e, b));
        });
        return found;
    }
}

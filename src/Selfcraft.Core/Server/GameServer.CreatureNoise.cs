using Selfcraft.Core.Audio;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Server;

/// <summary>Klänge der Tiere und Monster, die der Server kennt: drohen, zuschlagen, klagen, vergehen, auf dem Nest gurren. Ihre Rufe und Schritte spielt jedes Spiel selbst.</summary>
public sealed partial class GameServer
{
    /// <summary>Im Rudel knurrt so lange kein zweiter, und so lange fallen gleiche Schläge und Tode zusammen (Sekunden).</summary>
    private const double GrowlGap = 1.8, StrikeGap = 0.12, DyingGap = 0.15, CryGap = 0.35;

    private readonly SoundSpacing _creatureNoise = new();

    private bool MayNoise(Sound sound, Vec3d at, double gap, double radius) => _creatureNoise.Allow(sound, at, (double)_tickCount / TicksPerSecond, gap, radius);

    private static float Vary() => 0.94f + 0.12f * System.Random.Shared.NextSingle();

    /// <summary>Wolf und Bär drohen, sobald sie ein Ziel haben, und auf der Jagd ab und zu wieder; nicht mitten im Biss.</summary>
    private void EmitGrowl(ServerEntity e, CreatureDef def, CreatureBrain b)
    {
        if (b.NoiseWait > 0 || b.SinceStrike < 0.8 || CreatureNoise.Growl(e.Kind, e.Breed) is var growl && growl == Sound.None) return;
        var at = e.Body.Position + new Vec3d(0, def.Height * 0.7, 0);
        bool free = MayNoise(growl, at, GrowlGap, 20);
        b.NoiseWait = free ? 8 + System.Random.Shared.NextDouble() * 6 : 0.5 + System.Random.Shared.NextDouble();
        if (free) EmitSound(growl, at, 1, Vary());
    }

    /// <summary>Es holt aus: Der Klang läuft bis zum Treffer mit, auch wenn der ins Leere geht.</summary>
    private void EmitStrike(ServerEntity e)
    {
        var (sound, pitch) = CreatureNoise.Strike(e.Kind);
        var at = e.Body.Position + new Vec3d(0, 0.6, 0);
        if (sound != Sound.None && MayNoise(sound, at, StrikeGap, 12)) EmitSound(sound, at, 1, pitch * Vary());
    }

    /// <summary>
    /// Es ist getroffen, der Schaden ist schon abgezogen: Alle sehen den Treffer, und solange es lebt, klagt es. Beim tödlichen Treffer klagt es
    /// nicht mehr, dann hört man nur sein Ende (<see cref="EmitDying"/>).
    /// </summary>
    private void TellHurt(ServerEntity e)
    {
        SendToKnowing(e.Id, new EntityHurtMsg(e.Id));
        if (e.Health <= 0) return;
        var (cry, pitch) = CreatureNoise.Cry(e.Kind, e.Brain?.Variant ?? 0, e.Breed); // Krebse und Quallen sind stumm
        var at = e.Body.Position + new Vec3d(0, 0.6, 0);
        if (cry != Sound.None && MayNoise(cry, at, CryGap, 1.5)) EmitSound(cry, at, 1, pitch * CreatureVoices.Own(e.Id));
    }

    /// <summary>Wolf, Bär oder Monster sterben; was im Tageslicht vergeht (<paramref name="gain"/> kleiner), tut es leiser.</summary>
    private void EmitDying(ServerEntity e, CreatureDef def, float gain = 1)
    {
        var at = e.Body.Position + new Vec3d(0, def.Height / 2, 0);
        var (sound, pitch) = CreatureNoise.Dying(e.Kind, e.Brain?.Variant ?? 0, e.Breed);
        if (sound != Sound.None && MayNoise(sound, at, DyingGap, 12)) EmitSound(sound, at, gain, pitch * Vary());
    }

    /// <summary>Die Henne sitzt auf dem Nest und gurrt ab und zu vor sich hin.</summary>
    private void EmitRoost(ServerEntity e, CreatureBrain b)
    {
        if (b.NoiseWait > 0) return;
        var at = e.Body.Position + new Vec3d(0, 0.4, 0);
        bool free = MayNoise(Sound.ChickRoost, at, 3, 12);
        b.NoiseWait = free ? 10 + System.Random.Shared.NextDouble() * 12 : 2;
        if (free) EmitSound(Sound.ChickRoost, at, 1, Vary());
    }
}

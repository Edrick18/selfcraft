using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.Audio;

/// <summary>Welcher Klang zu welchem Tier oder Monster gehört: drohen, zuschlagen, laufen, rufen, klagen.</summary>
public static class CreatureNoise
{
    /// <summary>So droht es, wenn es jemanden bemerkt oder gereizt wird.</summary>
    public static Sound Growl(EntityKind kind, byte breed = 0) => kind switch
    {
        EntityKind.Wolf or EntityKind.Hyena => Sound.WolfGrowl,
        EntityKind.Dog => Sound.DogGrowl,
        EntityKind.Bear => BearVoices.Growl(breed), // jede Bärenart droht anders
        _ => Sound.None,
    };

    /// <summary>
    /// Sein Schlag oder Biss. Der Klang beginnt mit dem Ausholen, <see cref="Figures.AnimalMotion.StrikeLead"/> vor dem Treffer. Dornspucker und Erzrücken
    /// haben eigene Klänge (<see cref="Sound.ThornSpit"/>, <see cref="Sound.HulkQuake"/>).
    /// </summary>
    public static (Sound Sound, float Pitch) Strike(EntityKind kind) => kind switch
    {
        EntityKind.Wolf => (Sound.WolfBite, 1),
        EntityKind.Hyena => (Sound.WolfBite, 0.9f),
        EntityKind.Fox => (Sound.WolfBite, 1.15f),
        EntityKind.Dog => (Sound.WolfBite, 1.06f),
        EntityKind.Raccoon => (Sound.WolfBite, 1.18f),
        EntityKind.Bear => (Sound.BearSwipe, 1),
        EntityKind.Mudwalker => (Sound.MonsterStrike, 0.85f),
        EntityKind.Crawler => (Sound.MonsterStrike, 1.05f),
        EntityKind.Scurrier => (Sound.MonsterStrike, 1.35f),
        EntityKind.Bogmaw => (Sound.TongueLash, 1),
        EntityKind.Duneplow => (Sound.PlowHeave, 1),
        EntityKind.Rimestilt => (Sound.LanceStab, 1),
        EntityKind.Stumpling => (Sound.BranchFlail, 1),
        EntityKind.Palegill => (Sound.GillGulp, 1),
        EntityKind.Urnback => (Sound.ClawSnip, 1),
        _ => (Sound.None, 1),
    };

    /// <summary>Tonhöhe, in der ein Monster vergeht: der Huscher hell, der Erzrücken tief.</summary>
    public static float DyingPitch(EntityKind kind) => kind switch
    {
        EntityKind.Scurrier => 1.45f,
        EntityKind.Crawler => 1.15f,
        EntityKind.Mudwalker => 0.92f,
        EntityKind.Hulk => 0.72f,
        EntityKind.Bogmaw => 0.8f,
        EntityKind.Duneplow => 0.88f,
        EntityKind.Rimestilt => 1.3f,
        EntityKind.Stumpling => 0.76f,
        EntityKind.Palegill => 1.22f,
        EntityKind.Urnback => 1.38f,
        _ => 1,
    };

    /// <summary>So stirbt es: Wolf, Bär und jedes Monster hörbar, die übrigen Tiere still.</summary>
    public static (Sound Sound, float Pitch) Dying(EntityKind kind, byte variant, byte breed = 0) => kind switch
    {
        EntityKind.Wolf => (Sound.WolfDie, Sounds.CallPitch(kind, variant)),
        EntityKind.Hyena => (Sound.WolfDie, 1.15f),
        EntityKind.Bear => (Sound.BearDie, BearVoices.DyingPitch(breed)),
        _ => Creatures.TryGet(kind)?.Category == CreatureCategory.Monster ? (Sound.MonsterDie, DyingPitch(kind)) : (Sound.None, 1),
    };

    /// <summary>Ein Tritt: Pfote, Huf oder schwerer Schritt. Hasen und Vögel sind zu leicht, die übrigen Monster gleiten oder huschen.</summary>
    public static (Sound Sound, float Gain, float Pitch) Step(EntityKind kind, byte variant)
    {
        bool young = Livestock.IsYoungOf(kind, variant);
        var (sound, gain, pitch) = kind switch
        {
            EntityKind.Wolf => (Sound.PawStep, 0.9f, 1f),
            EntityKind.Hyena => (Sound.PawStep, 0.9f, 0.95f),
            EntityKind.Fox => (Sound.PawStep, 0.5f, 1.07f),
            EntityKind.Raccoon => (Sound.PawStep, 0.4f, 1.07f),
            EntityKind.Dog => (Sound.PawStep, 0.45f, 1.05f), // eine Katze hört man nicht kommen
            EntityKind.Gazelle => (Sound.HoofStep, 0.5f, 1.07f),
            EntityKind.Wapiti => (Sound.HoofStep, 0.75f, 0.95f),
            EntityKind.Deer => (Sound.HoofStep, 0.6f, 1.05f),
            EntityKind.Goat => (Sound.HoofStep, 0.6f, 1.07f),
            EntityKind.Sheep => (Sound.HoofStep, 0.55f, 1f),
            EntityKind.Pig => (Sound.HoofStep, 0.65f, 0.92f),
            EntityKind.Bear => (Sound.HeavyStep, 0.8f, 1f),
            EntityKind.Cattle => young ? (Sound.HoofStep, 0.9f, 0.82f) : (Sound.HeavyStep, 0.6f, 1.1f),
            EntityKind.Hulk => (Sound.HeavyStep, 1.2f, 0.78f),
            EntityKind.Stumpling => (Sound.HeavyStep, 0.5f, 1.05f),
            _ => (Sound.None, 0f, 1f),
        };
        return young ? (sound, gain * 0.6f, pitch * 1.1f) : (sound, gain, pitch);
    }

    /// <summary>Um diese Stunden kräht der Hahn; am übrigen Tag nur ab und zu, nachts nie.</summary>
    public const double CrowFrom = 4.5, CrowUntil = 8.5;

    private static bool Morning(double hour) => hour is >= CrowFrom and < CrowUntil;

    /// <summary>
    /// Womit es sich gerade meldet: Küken piepsen, der Hahn kräht am Morgen, Wölfe heulen nachts, sonst der Ruf der Art.
    /// <paramref name="chance"/>: Zufall von 0 bis 1.
    /// </summary>
    public static Sound Voice(EntityKind kind, byte variant, double hour, bool night, double chance, byte breed = 0) => kind switch
    {
        EntityKind.Chicken when variant == Chickens.Chick => Sound.ChickPeep,
        EntityKind.Chicken when variant == Chickens.Rooster && chance < (Morning(hour) ? 0.8 : night ? 0 : 0.04) => Sound.RoosterCrow,
        EntityKind.Wolf when night && chance < 0.5 => Sound.Howl,
        EntityKind.Wapiti when variant == Livestock.Male && chance < 0.5 => Sound.WapitiBugle,
        _ => Sounds.Call(kind, breed),
    };

    /// <summary>Alle wie viele Sekunden es sich im Mittel meldet.</summary>
    public static double Every(EntityKind kind, byte variant, double hour) =>
        kind == EntityKind.Chicken && variant == Chickens.Rooster && Morning(hour) ? 15 : Sounds.CallEvery(kind);

    /// <summary>Tonhöhe einer Stimme: Küken und Hahn haben ihre eigenen Aufnahmen, die übrigen Rufe richten sich nach Alter und Geschlecht.</summary>
    public static float Pitch(Sound voice, EntityKind kind, byte variant) => voice is Sound.ChickPeep or Sound.RoosterCrow ? 1 : Sounds.CallPitch(kind, variant);

    /// <summary>So klagt es, wenn es getroffen wird: mit einem eigenen kurzen Laut, sonst mit seinem Ruf, höher als gewöhnlich.</summary>
    public static (Sound Sound, float Pitch) Cry(EntityKind kind, byte variant, byte breed = 0)
    {
        var own = kind switch
        {
            EntityKind.Wolf or EntityKind.Hyena => Sound.WolfHurt,
            EntityKind.Dog => Sound.DogWhine,
            EntityKind.Cat => Sound.CatHiss,
            EntityKind.Mouse => Sound.Squeak,
            EntityKind.Pig => Sound.PigHurt,
            EntityKind.Sheep => Sound.SheepHurt,
            EntityKind.Chicken when variant != Chickens.Chick => Sound.ChickenHurt,
            _ => Sound.None,
        };
        if (own != Sound.None) return (own, Sounds.CallPitch(kind, variant));
        if (kind == EntityKind.Bear) return (BearVoices.Growl(breed), 1.1f);
        if (kind == EntityKind.Fox) return (Sound.FoxBark, 1.15f);
        if (kind == EntityKind.Hare) return (Sound.Squeak, 1);
        var voice = kind == EntityKind.Chicken ? Sound.ChickPeep : Sounds.Call(kind);
        return (voice, Sounds.Natural(voice, Pitch(voice, kind, variant) * 1.08f));
    }
}

/// <summary>
/// Abstand zwischen gleichen Klängen: Ein Rudel knurrt nacheinander, nicht im Chor. Merkt sich, wann und wo ein Klang zuletzt kam.
/// </summary>
public sealed class SoundSpacing
{
    private readonly List<(Sound Sound, Vec3d At, double Time)> _recent = [];

    /// <summary>Darf der Klang jetzt kommen? Nicht, wenn derselbe vor weniger als <paramref name="gap"/> Sekunden näher als <paramref name="radius"/> erklang.</summary>
    public bool Allow(Sound sound, Vec3d at, double now, double gap, double radius)
    {
        _recent.RemoveAll(r => now - r.Time > 10 || r.Time > now);
        foreach (var r in _recent)
            if (r.Sound == sound && now - r.Time < gap && (r.At - at).Length < radius) return false;
        _recent.Add((sound, at, now));
        return true;
    }
}

/// <summary>
/// Schritte der Tiere: Wer nah ist, geht vor, je Sekunde ist nur eine begrenzte Zahl zu hören, und je mehr es sind, desto leiser ist jeder: Eine Herde
/// trappelt, sie rattert nicht.
/// </summary>
public sealed class AnimalSteps
{
    /// <summary>So viele Tritte dürfen auf einmal kommen, und so viele je Sekunde nachrücken.</summary>
    public const double Most = 4, PerSecond = 7;

    /// <summary>Ruhigster Abstand zweier Tritte desselben Tiers im Schritt und im Galopp: Im Galopp fallen die Beinpaare zusammen.</summary>
    private const double WalkGap = 0.24, RunGap = 0.1;

    private readonly Dictionary<int, double> _last = new();
    private double _left = Most, _clock;

    /// <summary>
    /// Das Tier <paramref name="id"/> setzt einen Fuß auf; was davon zu hören ist, sonst null. <paramref name="run"/>: 0 im Schritt, 1 im Galopp.
    /// </summary>
    public (Sound Sound, float Gain, float Pitch)? Fall(int id, EntityKind kind, byte variant, double run, double distance, double now)
    {
        var (sound, gain, pitch) = CreatureNoise.Step(kind, variant);
        if (sound == Sound.None) return null;
        double far = distance / Sounds.Info(sound).Range;
        if (far > 1 || _last.TryGetValue(id, out double last) && now - last < WalkGap + (RunGap - WalkGap) * run) return null;
        _left = System.Math.Min(Most, _left + System.Math.Max(0, now - _clock) * PerSecond);
        _clock = now;
        if (_left < 1 + (Most - 2) * far) return null; // was übrig ist, gehört den Nahen
        double room = _left / Most;
        _left--;
        if (_last.Count > 64)
            foreach (int gone in _last.Where(p => now - p.Value > 5).Select(p => p.Key).ToList()) _last.Remove(gone);
        _last[id] = now;
        return (sound, gain * (float)((0.8 + 0.5 * run) * (0.6 + 0.4 * room)), pitch);
    }
}

/// <summary>
/// Tiere und Wesen in der Nähe melden sich ab und zu, jedes nach seinem eigenen Takt; Jungtiere höher. Ohne Godot, damit es sich prüfen lässt.
/// </summary>
public sealed class CreatureVoices(Random rng)
{
    private const double Reach = 36, Look = 0.3;

    /// <summary>Pause nach einem Ruf in derselben Gruppe; mit jedem Tier derselben Art in Hörweite länger, damit ein voller Stall nicht dauernd ruft.</summary>
    private const double Pause = 1.4, MorePause = 0.4, LongestPause = 6;

    private readonly Dictionary<int, double> _next = new();
    private readonly Dictionary<Sound, double> _quiet = new();
    private readonly List<(Sound Sound, Vec3d At, float Gain, float Pitch)> _said = [];
    private readonly Dictionary<EntityKind, int> _near = new();
    private double _now, _timer;

    /// <summary>Jedes Tier hat seine eigene Stimmlage, bis zu 8 % höher oder tiefer als seine Art.</summary>
    public static float Own(int id) => 0.92f + 0.16f * ((uint)id * 2654435769u >> 16) / 65535f;

    /// <summary>Ein Bild weiter; wer sich jetzt meldet.</summary>
    public IReadOnlyList<(Sound Sound, Vec3d At, float Gain, float Pitch)> Step(double dt, IReadOnlyCollection<ClientEntity> around, Vec3d here, double hour, bool night)
    {
        _said.Clear();
        _now += dt;
        _timer -= dt;
        if (_timer > 0) return _said;
        _timer = Look;
        _near.Clear();
        foreach (var e in around)
            if ((e.Position - here).Length < Reach) _near[e.Kind] = _near.GetValueOrDefault(e.Kind) + 1;
        foreach (var e in around)
        {
            if (Sounds.Call(e.Kind) == Sound.None) continue;
            byte variant = (byte)e.ItemId;
            double every = CreatureNoise.Every(e.Kind, variant, hour);
            if (!_next.TryGetValue(e.Id, out double due))
            {
                _next[e.Id] = _now + rng.NextDouble() * every; // nicht alle zugleich
                continue;
            }
            if (_now < due) continue;
            _next[e.Id] = _now + every * (0.5 + rng.NextDouble());
            var voice = CreatureNoise.Voice(e.Kind, variant, hour, night, rng.NextDouble(), e.Breed);
            double range = Sounds.Info(voice).Range;
            if (voice is not (Sound.CallWhale or Sound.CallGull or Sound.RoosterCrow)) range = System.Math.Min(Reach, range);
            if (voice != Sound.Howl && (e.Position - here).Length > range) continue;
            if (e.Kind == EntityKind.Frog && !night) continue; // Frösche quaken am Abend und in der Nacht, dann viele zugleich
            var group = voice == Sound.Howl ? Sound.CallWolf : voice;
            if (e.Kind != EntityKind.Frog && _quiet.GetValueOrDefault(group) > _now) continue; // eine Herde redet nicht durcheinander
            _quiet[group] = _now + (voice == Sound.RoosterCrow ? 3 : System.Math.Min(LongestPause, Pause + MorePause * System.Math.Max(0, _near.GetValueOrDefault(e.Kind) - 1))); // ein Hahn antwortet dem anderen erst, wenn der fertig ist
            _said.Add((voice, e.Position + new Vec3d(0, 0.6, 0), 0.65f + 0.35f * rng.NextSingle(), CreatureNoise.Pitch(voice, e.Kind, variant) * Own(e.Id)));
        }
        if (_next.Count > around.Count + 64)
        {
            var alive = around.Select(e => e.Id).ToHashSet();
            foreach (int gone in _next.Keys.Where(id => !alive.Contains(id)).ToList()) _next.Remove(gone);
        }
        return _said;
    }
}

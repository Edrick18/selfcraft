using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Feuerwerk: steigende Raketen mit Funkenschweif, Sterne in sechs Bildern, Leuchtkugeln, Fontänen, Feuerräder und glimmende Lunten. Der Server sagt nur, was wo losgeht
/// und mit welcher Zahl; jeder Funke folgt daraus und aus der Zeit. Der Knall kommt so viel später an, wie der Schall braucht.
/// </summary>
public partial class FireworkRenderer : Node3D
{
    /// <summary>So lange leuchten die Sterne jedes Bilds (Sekunden).</summary>
    private static float LifeOf(BurstShape shape) => shape switch { BurstShape.Willow => 4.2f, BurstShape.Palm => 2.9f, BurstShape.Crackle => 2.8f, _ => 2.3f };

    private sealed record Flight(Vec3d From, int Seed, float Rise, float Climb, int Color, BurstShape Shape, double Start, float Size, bool Star);

    private sealed record Burst(Vec3d At, int Seed, int Color, BurstShape Shape, double Start, float Size);

    private sealed class Ground
    {
        public required BlockPos Pos;
        public required FireworkAct Act;
        public int Color, Seed, Fired;
        public double Start, Total;
    }

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly SpeckField _sparks = new(SpeckField.Look.Spark), _smoke = new(SpeckField.Look.Smoke);
    private readonly List<Flight> _flights = [];
    private readonly List<Burst> _bursts = [];
    private readonly Dictionary<BlockPos, Ground> _ground = new();
    private readonly Dictionary<BlockPos, (double At, int Seed)> _fuses = new();
    private readonly Dictionary<BlockPos, (MeshInstance3D Node, ushort Id)> _wheels = new();
    private readonly List<(double At, Sound Sound, Vec3d Where, float Volume, float Pitch)> _sounds = [];
    private double _time;

    public required Func<Vec3d> Listener { get; init; }
    public float Daylight { get; set; } = 1;

    /// <summary>Wie frei die Kamera steht (0–1): In der Höhle hellt kein Stern am Himmel die Wände auf.</summary>
    public float OpenAir { get; set; } = 1;

    private readonly List<(Vector3 At, float Range, Vector3 Tone)> _lamps = [];

    /// <summary>Ein Klang ist angekommen: welcher, wo, wie laut, wie hoch.</summary>
    public event Action<Sound, Vec3d, float, float>? Heard;

    public FireworkRenderer(GameClient client, WorldRenderer renderer)
    {
        (_client, _renderer) = (client, renderer);
        AddChild(_smoke);
        AddChild(_sparks);
    }

    /// <summary>Für den Probelauf: Funken im Bild, was fliegt, was am Himmel steht, und wann (Sekunden) der nächste Knall ankommt.</summary>
    public int Sparks => _sparks.Count;
    public int Flying => _flights.Count;
    public int Bursting => _bursts.Count;
    public int Burning => _ground.Count;
    public int Banged { get; private set; }
    public double? NextBang => _sounds.Count == 0 ? null : _sounds.Min(s => s.At) - _time;

    /// <summary>Was gerade sprüht, für den Dauerklang.</summary>
    public IEnumerable<BlockPos> Hissing => _ground.Where(g => g.Value.Act is FireworkAct.Fountain or FireworkAct.Wheel).Select(g => g.Key);

    public override void _Ready() => _renderer.OriginShifted += Reposition;

    public override void _ExitTree() => _renderer.OriginShifted -= Reposition;

    /// <summary>Nur das brennende Feuerrad hat ein eigenes Teil; das stille gehört zum Block.</summary>
    public static bool Wants(ushort id) => LeisureIds.IsWheel(id) && id >= LeisureIds.WheelLit;

    public void OnChunkUnloaded(ChunkPos cp)
    {
        foreach (var pos in _wheels.Keys.Where(p => p.Chunk == cp).ToList()) RemoveWheel(pos);
    }

    public void Refresh(BlockPos pos)
    {
        ushort id = _client.World.GetBlock(pos);
        if (!Wants(id))
        {
            RemoveWheel(pos);
            if (_ground.TryGetValue(pos, out var g) && !LeisureIds.IsFirework(id)) _ground.Remove(pos); // abgebaut oder abgebrannt
            _fuses.Remove(pos);
            return;
        }
        if (_wheels.ContainsKey(pos)) return;
        var light = LightSpots.Of(_client.World).At(pos.X, pos.Y, pos.Z);
        var m = new MeshData();
        Models.Emit(m, Models.FireWheel(), -0.5f, -0.5f, -0.5f, light.Sky / 15f, 1);
        var mesh = new ArrayMesh();
        BlockMaterials.AddSurfaces(mesh, m);
        var node = new MeshInstance3D { Mesh = mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(node);
        _wheels[pos] = (node, id);
        Spin(pos, node, id);
    }

    private void RemoveWheel(BlockPos pos)
    {
        if (_wheels.Remove(pos, out var w)) w.Node.QueueFree();
    }

    private void Reposition()
    {
        foreach (var (pos, w) in _wheels) Spin(pos, w.Node, w.Id);
    }

    /// <summary>Wie weit das Rad gedreht ist: kommt in zwei Sekunden auf Touren und läuft am Ende aus.</summary>
    private double TurnOf(BlockPos pos)
    {
        if (!_ground.TryGetValue(pos, out var g)) return _time * 2;
        double t = _time - g.Start;
        return 13 * (t < 2 ? t * t / 4 : t - 1);
    }

    private void Spin(BlockPos pos, MeshInstance3D node, ushort id) =>
        node.Transform = new Transform3D(new Basis(Vector3.Up, -LeisureIds.Facing(id) * Mathf.Pi / 2) * new Basis(Vector3.Back, (float)(TurnOf(pos) % Math.Tau)), _renderer.ToLocal(pos) + Vector3.One * 0.5f);

    // ---------------- Meldungen ----------------

    public void Take(FireworkMsg msg)
    {
        var mouth = new Vec3d(msg.Pos.X + 0.5, msg.Pos.Y + 0.6, msg.Pos.Z + 0.5);
        switch (msg.Act)
        {
            case FireworkAct.Spark:
                _fuses[msg.Pos] = (_time, msg.Seed);
                return;
            case FireworkAct.Rocket:
                _fuses.Remove(msg.Pos);
                Launch(mouth, msg.Seed, msg.Rise, (float)Fireworks.RocketClimb, msg.Color, msg.Shape, 1, false);
                return;
            case FireworkAct.Bang:
                _fuses.Remove(msg.Pos);
                _bursts.Add(new(mouth, msg.Seed, 6, BurstShape.Crackle, _time, 0.1f));
                Later(Sound.FireworkBang, mouth, 0.8f, 1.35f);
                return;
            case FireworkAct.Stop:
                _ground.Remove(msg.Pos);
                return;
        }
        _fuses.Remove(msg.Pos);
        if (_ground.ContainsKey(msg.Pos)) return;
        double total = msg.Act switch { FireworkAct.Fountain => Fireworks.FountainSeconds, FireworkAct.Candle => Fireworks.CandleSeconds, FireworkAct.Wheel => Fireworks.WheelSeconds, _ => Fireworks.BatterySeconds };
        double passed = Math.Clamp(total - msg.Rise, 0, total);
        var g = new Ground { Pos = msg.Pos, Act = msg.Act, Color = msg.Color, Seed = msg.Seed, Start = _time - passed, Total = total };
        if (msg.Act is FireworkAct.Candle or FireworkAct.Battery) g.Fired = Fireworks.Shots(msg.Act, msg.Color, msg.Seed).Count(s => s.At < passed - 0.3); // wer später dazukommt, sieht nur, was noch kommt
        _ground[msg.Pos] = g;
    }

    private void Launch(Vec3d from, int seed, float rise, float climb, int color, BurstShape shape, float size, bool star)
    {
        _flights.Add(new(from, seed, rise, climb, color, shape, _time, size, star));
        Later(star ? Sound.PowderPour : Sound.RocketLaunch, from, star ? 1 : 0.9f * MathF.Max(0.6f, size), star ? 0.7f : 0.92f + 0.2f * (float)Hashing.Unit(50, seed, 0, 0));
    }

    /// <summary>Meldet den Klang, sobald der Schall hier ist.</summary>
    private void Later(Sound sound, Vec3d at, float volume, float pitch) => _sounds.Add((_time + (at - Listener()).Length / Fireworks.SoundSpeed, sound, at, volume, pitch));

    // ---------------- Jedes Bild ----------------

    public override void _Process(double delta)
    {
        _time += delta;
        _sparks.Begin();
        _smoke.Begin();
        for (int i = _flights.Count - 1; i >= 0; i--)
        {
            var f = _flights[i];
            float age = (float)(_time - f.Start);
            if (age < f.Climb)
            {
                Fly(f, age);
                continue;
            }
            _flights.RemoveAt(i);
            if (f.Star) continue; // die Leuchtkugel verlischt einfach
            var top = Fireworks.Top(f.From, f.Seed, f.Rise);
            _bursts.Add(new(top, f.Seed, f.Color, f.Shape, f.Start + f.Climb, f.Size));
            Banged++;
            Later(Sound.FireworkBang, top, f.Size, (f.Size < 1 ? 1.2f : 1) * (0.92f + 0.16f * (float)Hashing.Unit(51, f.Seed, 0, 0)));
            if (f.Shape is BurstShape.Crackle or BurstShape.Willow) _sounds.Add((_time + 0.75 + (top - Listener()).Length / Fireworks.SoundSpeed, Sound.FireworkCrackle, top, f.Shape == BurstShape.Crackle ? 1 : 0.5f, 1));
        }
        for (int i = _bursts.Count - 1; i >= 0; i--)
        {
            var b = _bursts[i];
            float age = (float)(_time - b.Start);
            if (age > LifeOf(b.Shape) + 1.6f) _bursts.RemoveAt(i);
            else Bloom(b, age);
        }
        foreach (var (pos, g) in _ground.ToArray())
        {
            double age = _time - g.Start;
            if (age > g.Total + 0.5)
            {
                _ground.Remove(pos);
                continue;
            }
            switch (g.Act)
            {
                case FireworkAct.Fountain: Sprinkle(g, (float)age); break;
                case FireworkAct.Wheel: Whirl(g, (float)age); break;
                default: Shoot(g, age); break;
            }
        }
        foreach (var (pos, fuse) in _fuses.ToArray())
            if (_time - fuse.At > 0.6) _fuses.Remove(pos);
            else Glimmer(pos, fuse.Seed);
        foreach (var (pos, w) in _wheels) Spin(pos, w.Node, w.Id);
        _smoke.End();
        _sparks.End();
        Shine();
        for (int i = _sounds.Count - 1; i >= 0; i--)
        {
            if (_sounds[i].At > _time) continue;
            var s = _sounds[i];
            _sounds.RemoveAt(i);
            Heard?.Invoke(s.Sound, s.Where, s.Volume, s.Pitch);
        }
    }

    /// <summary>Wirft das Licht der hellsten Sterne und Fontänen auf das Land; am Tag geht es unter.</summary>
    private void Shine()
    {
        _lamps.Clear();
        float night = 1 - 0.8f * Daylight;
        foreach (var b in _bursts)
        {
            float age = (float)(_time - b.Start), life = LifeOf(b.Shape);
            if (age > life || b.Size < 0.2f) continue;
            float power = (age < 0.15f ? 1.5f : 0.85f * MathF.Exp(-1.1f * age) + 0.12f) * MathF.Min(1, (life - age) * 2) * b.Size * night * OpenAir;
            _lamps.Add((_renderer.ToLocal(b.At), 80, Tone(b.Shape == BurstShape.Willow ? 7 : b.Color, age < 0.15f ? 0.6f : 0.15f) * power));
        }
        foreach (var f in _flights)
            if (f.Star) _lamps.Add((_renderer.ToLocal(f.From) + Vector3.Up * (float)(f.Rise * Fireworks.Climb((_time - f.Start) / f.Climb)), 13, Tone(f.Color, 0.1f) * 0.7f * night));
        foreach (var g in _ground.Values)
        {
            float left = (float)(g.Total - (_time - g.Start)), flick = 0.85f + 0.15f * Roll(95, g.Seed, (int)(_time * 18), 0);
            if (left < 0 || g.Act is FireworkAct.Candle or FireworkAct.Battery) continue;
            _lamps.Add((_renderer.ToLocal(g.Pos) + new Vector3(0.5f, 1.3f, 0.5f), 11, Tone(g.Act == FireworkAct.Wheel ? 7 : g.Color, 0.15f) * (0.8f * flick * night * MathF.Min(1, left))));
        }
        var me = _renderer.ToLocal(Listener());
        if (_lamps.Count > 1) _lamps.Sort((a, b) => Weight(b).CompareTo(Weight(a)));
        BlockMaterials.SetFireLamps(_lamps);
        float Weight((Vector3 At, float Range, Vector3 Tone) l) => l.Tone.Length() * l.Range / (l.Range + (l.At - me).Length());
    }

    private static Vector3 Tone(int color, float white)
    {
        var c = Tint(color, 1);
        return new Vector3(c.R, c.G, c.B).Lerp(Vector3.One, white);
    }

    private static Color Tint(int color, float bright)
    {
        var (r, g, b) = Fireworks.Glow[Math.Clamp(color, 0, Fireworks.Glow.Length - 1)];
        return new Color(r, g, b, bright);
    }

    private static readonly Color Gold = new(1, 0.62f, 0.2f);

    private static float Roll(int a, int b, int c, int d) => (float)Hashing.Unit(a, b, c, d);

    /// <summary>Rakete oder Leuchtkugel im Steigen: heller Kopf, dahinter fallen Funken.</summary>
    private void Fly(Flight f, float age)
    {
        var from = _renderer.ToLocal(f.From);
        var (lx, lz) = Fireworks.Lean(f.Seed, f.Rise);
        Vector3 At(float t)
        {
            double share = t / f.Climb;
            return from + new Vector3((float)(lx * share), (float)(f.Rise * Fireworks.Climb(share)), (float)(lz * share));
        }
        var here = At(age);
        var v = here - At(MathF.Max(0, age - 0.05f));
        if (f.Star)
        {
            float fade = MathF.Min(1, (f.Climb - age) * 5);
            _sparks.Add(here, v, 0.42f, 0.5f, Tint(f.Color, 1.1f * fade));
            _sparks.Add(here, v, 0.16f, 0.2f, new Color(1, 1, 1, fade));
        }
        else
        {
            _sparks.Add(here, v, 0.3f * f.Size, 0.55f * f.Size, Gold);
            _sparks.Add(here, v, 0.12f, 0.2f, new Color(1, 0.95f, 0.8f, 1.2f));
        }
        int n = f.Star ? 18 : 56;
        for (int i = 0; i < n; i++)
        {
            float back = 0.75f * i / n, born = age - back;
            if (born < 0) break;
            float drift = Roll(61, f.Seed, i, (int)(born * 40)) - 0.5f, side = Roll(62, f.Seed, i, (int)(born * 40)) - 0.5f, flick = Roll(63, f.Seed, i, (int)(_time * 24));
            var p = At(born) + new Vector3(drift * back * 1.4f, -back * (0.6f + back * 2), side * back * 1.4f);
            var run = At(born) - At(MathF.Max(0, born - 0.75f / n)); // so lang, dass sich die Funken zur Spur schließen
            _sparks.Add(p, run + Vector3.Up * 0.01f, 0.07f + 0.05f * (1 - back / 0.75f), MathF.Max(0.14f, run.Length() * 1.3f), Gold with { A = (1 - back / 0.75f) * (0.35f + 0.65f * flick) });
        }
        if (f.Star) return;
        float light = 0.2f + 0.6f * Daylight;
        for (int i = 0; i < 16; i++) // Rauchfahne
        {
            float born = age - i * 0.11f;
            if (born < 0) break;
            _smoke.Add(At(born) + Vector3.Up * i * 0.02f, Vector3.Up, 0.35f + i * 0.09f, 1, new Color(light, light, light, 0.2f * (1 - i / 16f)));
        }
    }

    /// <summary>Die Sterne nach dem Knall: fliegen aus, werden von der Luft gebremst und sinken.</summary>
    private void Bloom(Burst b, float age)
    {
        var at = _renderer.ToLocal(b.At);
        float life = LifeOf(b.Shape), far = (_renderer.ToLocal(Listener()) - at).Length(), thick = 1 + far / 130; // von weitem bleiben sie sichtbar
        if (age < 0.16f) // Blitz
        {
            _sparks.Add(at, Vector3.Up, 24 * b.Size * (1 - age / 0.2f), 24 * b.Size * (1 - age / 0.2f), new Color(1, 0.96f, 0.85f, 0.55f));
            _sparks.Add(at, Vector3.Up, 5 * b.Size, 5 * b.Size, new Color(1, 1, 1, 1));
        }
        if (b.Shape == BurstShape.Double)
        {
            Stars(b, at, age, 100, 21f, 2.1f, life, b.Color, 0, thick);
            Stars(b, at, age, 56, 10.5f, 2.1f, life * 0.9f, (b.Color + 3) % LeisureIds.Colors, 700, thick);
        }
        else
        {
            var (n, speed, drag) = b.Shape switch { BurstShape.Ring => (66, 21f, 2.1f), BurstShape.Palm => (18, 17f, 1.45f), BurstShape.Willow => (84, 14.5f, 1.45f), BurstShape.Crackle => (110, 18f, 2.1f), _ => (150, 21f, 2.1f) };
            Stars(b, at, age, b.Size < 0.2f ? 26 : n, speed, drag, life * (b.Size < 0.2f ? 0.3f : 1), b.Color, 0, thick);
        }
        float light = 0.16f + 0.62f * Daylight, old = age / (life + 1.6f);
        for (int i = 0; i < 12; i++) // Rauchwolke, die der Wind mitnimmt
        {
            var dir = Direction(b.Seed, 900 + i);
            var (wx, wz) = _client.Wind.Toward;
            float drift = (float)_client.Wind.Strength * age * 1.2f;
            _smoke.Add(at + dir * b.Size * (1.2f + 2.6f * (1 - MathF.Exp(-age * 1.6f))) + new Vector3((float)wx * drift, 0.1f * age, (float)wz * drift), Vector3.Up, b.Size * (2.2f + 2.6f * old * 2), 1,
                new Color(light, light, light * 1.02f, 0.14f * MathF.Min(1, age * 4) * (1 - old)));
        }
    }

    private static Vector3 Direction(int seed, int i)
    {
        float y = Roll(71, seed, i, 0) * 2 - 1, a = Roll(72, seed, i, 0) * MathF.Tau, r = MathF.Sqrt(1 - y * y);
        return new Vector3(MathF.Cos(a) * r, y, MathF.Sin(a) * r);
    }

    /// <summary>So viel weiter fliegen die Sterne der Raketen: Eine Kugel misst gut dreißig Blöcke und füllt von unten gesehen den Himmel.</summary>
    private const float Spread = 1.6f;

    private void Stars(Burst b, Vector3 at, float age, int n, float speed, float drag, float life, int color, int salt, float thick)
    {
        if (age > life) return;
        float fall = b.Shape switch { BurstShape.Willow => 2.4f, BurstShape.Palm => 3.2f, _ => 1.9f };
        int tail = b.Shape switch { BurstShape.Willow => 12, BurstShape.Palm => 14, _ => 7 };
        float gap = b.Shape is BurstShape.Willow or BurstShape.Palm ? 0.085f : 0.045f;
        var tilt = Basis.FromEuler(new Vector3((Roll(73, b.Seed, 0, 0) - 0.5f) * 1.9f, Roll(74, b.Seed, 0, 0) * MathF.Tau, 0)); // der Ring liegt jedes Mal anders
        for (int i = 0; i < n; i++)
        {
            int k = i + salt;
            Vector3 dir;
            float go = speed * b.Size * (b.Size < 0.2f ? 1 : Spread);
            switch (b.Shape)
            {
                case BurstShape.Ring:
                    float a = i * MathF.Tau / n;
                    dir = i < 50 ? tilt * new Vector3(MathF.Cos(a * n / 50), 0, MathF.Sin(a * n / 50)) : Direction(b.Seed, k) * 0.28f; // außen der Ring, innen ein Kern
                    break;
                case BurstShape.Palm: // wenige dicke Wedel, die meisten nach oben und außen
                    float b1 = i * 2.4f;
                    dir = new Vector3(MathF.Cos(b1), 0.35f + 0.75f * Roll(75, b.Seed, k, 0), MathF.Sin(b1)).Normalized();
                    break;
                default:
                    // gleichmäßig über die Kugel verteilt (Goldener Winkel), dazu ein wenig Streuung
                    float y = 1 - 2 * (i + 0.5f) / n, r = MathF.Sqrt(1 - y * y), g = i * 2.39996f + b.Seed;
                    dir = new Vector3(MathF.Cos(g) * r, y, MathF.Sin(g) * r);
                    break;
            }
            go *= 0.93f + 0.14f * Roll(76, b.Seed, k, 0);
            float own = life * (0.72f + 0.28f * Roll(77, b.Seed, k, 0));
            if (age > own) continue;
            Vector3 At(float t) => at + dir * (go * (1 - MathF.Exp(-drag * t)) / drag) + Vector3.Down * (fall * t * t / 2 * b.Size);
            float fade = MathF.Min(1, (own - age) / (own * 0.45f)), flick = age > own * 0.55f ? 0.55f + 0.45f * Roll(78, k, (int)(_time * 22), 0) : 1;
            bool crackles = b.Shape == BurstShape.Crackle && age > own * 0.5f;
            var tone = Tint(color, fade * flick);
            if (b.Shape is BurstShape.Willow) tone = tone.Lerp(Gold with { A = tone.A }, Math.Clamp(age / own * 1.4f, 0, 0.75f));
            var here = At(age);
            var v = here - At(MathF.Max(0, age - 0.03f));
            float wide = (b.Shape is BurstShape.Palm ? 0.46f : 0.36f) * thick * MathF.Max(0.35f, b.Size) * (b.Size < 0.2f ? 1 : 1.3f);
            if (crackles) // zerplatzt in weiße Blitze
            {
                if (Roll(79, k, (int)(_time * 16), b.Seed) > 0.62f)
                {
                    var off = Direction(k + b.Seed, (int)(_time * 16)) * 0.5f;
                    _sparks.Add(here + off, Vector3.Up, wide * 1.15f, wide * 1.15f, new Color(1, 0.9f, 0.66f, 0.95f));
                }
                continue;
            }
            _sparks.Add(here, v, wide, MathF.Max(wide, v.Length() * 1.4f), tone);
            for (int q = 1; q <= tail; q++)
            {
                float t = age - q * gap;
                if (t < 0.02f) break;
                var p = At(t);
                var w = At(t + gap * 0.5f) - At(t - gap * 0.5f);
                float weak = fade * flick * (1 - q / (tail + 1f));
                _sparks.Add(p, w, wide * 0.62f, MathF.Max(wide * 0.6f, w.Length() * 1.15f), tone with { A = weak * 0.55f });
            }
        }
    }

    /// <summary>Feuerfontäne: ein Strauß aus Funken, der anschwillt und am Ende zusammensinkt.</summary>
    private void Sprinkle(Ground g, float age)
    {
        float left = (float)g.Total - age, power = MathF.Min(1, age * 1.2f) * Math.Clamp(left / 1.6f, 0.15f, 1);
        if (left < 0) return;
        var mouth = _renderer.ToLocal(g.Pos) + new Vector3(0.5f, 0.68f, 0.5f);
        const float life = 1.15f;
        for (int i = 0; i < 170; i++)
        {
            double phase = _time / life + i / 170.0;
            int turn = (int)Math.Floor(phase);
            float t = (float)(phase - turn) * life;
            if (t > age) continue;
            float a = Roll(81, g.Seed, i, turn) * MathF.Tau, r = Roll(82, g.Seed, i, turn), lift = (5.4f + 2.6f * Roll(83, g.Seed, i, turn)) * (0.55f + 0.45f * power), out1 = (0.25f + 1.15f * r * r);
            var v = new Vector3(MathF.Cos(a) * out1, lift - 8.5f * t, MathF.Sin(a) * out1);
            var p = mouth + new Vector3(v.X * t, lift * t - 4.25f * t * t, v.Z * t);
            if (p.Y < mouth.Y - 0.62f) continue;
            float fade = (1 - t / life) * power;
            var c = Tint(g.Color, fade);
            _sparks.Add(p, v, 0.075f, 0.1f + v.Length() * 0.02f, i % 5 == 0 ? new Color(1, 0.95f, 0.8f, fade) : c);
        }
        _sparks.Add(mouth + Vector3.Up * 0.12f, Vector3.Up, 0.75f * power, 1.1f * power, Tint(g.Color, 0.6f + 0.25f * Roll(84, g.Seed, (int)(_time * 20), 0)));
        Puff(mouth + Vector3.Up * 1.2f, g.Seed, 7, 0.1f);
    }

    /// <summary>Feuerrad: aus vier Hülsen sprüht es quer zur Drehung, die Funken fliegen in Spiralen davon.</summary>
    private void Whirl(Ground g, float age)
    {
        if (age > g.Total) return;
        ushort id = _client.World.GetBlock(g.Pos);
        if (!LeisureIds.IsWheel(id)) return;
        var face = new Basis(Vector3.Up, -LeisureIds.Facing(id) * Mathf.Pi / 2);
        var hub = _renderer.ToLocal(g.Pos) + Vector3.One * 0.5f + face * new Vector3(0, 0, -5.5f / 16);
        double now = TurnOf(g.Pos), rate = MathF.Min(13, age * 6.5f);
        float power = Math.Clamp((float)(g.Total - age), 0.2f, 1);
        const float life = 0.75f;
        for (int i = 0; i < 200; i++)
        {
            double phase = _time / life + i / 200.0;
            int turn = (int)Math.Floor(phase);
            float t = (float)(phase - turn) * life;
            if (t > age) continue;
            float a = (float)(now - rate * t) + (i % 4) * MathF.PI / 2 + MathF.PI / 4, r = 0.36f, spread = Roll(86, g.Seed, i, turn) - 0.5f;
            var rim = new Vector3(MathF.Cos(a), MathF.Sin(a), 0);
            var back = new Vector3(rim.Y, -rim.X, 0); // gegen die Drehung
            var v = (back * (3.6f + 1.4f * Roll(87, g.Seed, i, turn)) + rim * (1.2f + spread) + new Vector3(0, 0, 0.5f * spread)) * power;
            var p = hub + face * (rim * r + back * 0.17f + v * t) + Vector3.Down * (2.5f * t * t);
            _sparks.Add(p, face * v, 0.07f, 0.17f, i % 4 is 0 or 2 ? Gold with { A = (1 - t / life) * power } : Tint((g.Seed + i % 4 * 2) % LeisureIds.Colors, (1 - t / life) * power));
        }
        _sparks.Add(hub, Vector3.Up, 1.1f, 1.1f, Gold with { A = 0.35f });
        Puff(hub + Vector3.Up * 0.5f, g.Seed, 5, 0.08f);
    }

    /// <summary>Römisches Licht und Batterie: ein Schuss nach dem anderen.</summary>
    private void Shoot(Ground g, double age)
    {
        bool battery = g.Act == FireworkAct.Battery;
        int k = 0;
        foreach (var shot in Fireworks.Shots(g.Act, g.Color, g.Seed))
        {
            if (k++ < g.Fired || shot.At > age) continue;
            g.Fired = k;
            double x = battery ? 0.25 + 0.14 * (k % 4) : 0.5, z = battery ? 0.25 + 0.14 * (k / 4 % 4) : 0.5;
            var from = new Vec3d(g.Pos.X + x, g.Pos.Y + (battery ? 0.6 : 0.9), g.Pos.Z + z);
            double rise = Fireworks.Free(_client.World, g.Pos, battery ? Fireworks.BatteryRise : Fireworks.CandleRise);
            Launch(from, shot.Seed, (float)rise, (float)(battery ? Fireworks.BatteryClimb : Fireworks.CandleClimb), shot.Color, shot.Shape, battery ? 0.55f : 1, !battery);
            break;
        }
        var mouth = _renderer.ToLocal(g.Pos) + new Vector3(0.5f, battery ? 0.55f : 0.92f, 0.5f);
        for (int i = 0; i < 14; i++) // glimmt dazwischen weiter
        {
            double phase = _time / 0.4 + i / 14.0;
            int turn = (int)Math.Floor(phase);
            float t = (float)(phase - turn) * 0.4f, a = Roll(88, g.Seed, i, turn) * MathF.Tau;
            _sparks.Add(mouth + new Vector3(MathF.Cos(a) * 0.5f * t, 1.6f * t - 4 * t * t, MathF.Sin(a) * 0.5f * t), Vector3.Up, 0.045f, 0.07f, Gold with { A = 0.8f * (1 - t / 0.4f) });
        }
        Puff(mouth, g.Seed, 4, 0.09f);
    }

    /// <summary>Lunte: ein tanzender Glutpunkt mit kurzen Funken.</summary>
    private void Glimmer(BlockPos pos, int seed)
    {
        ushort id = _client.World.GetBlock(pos);
        bool cord = LeisureIds.IsCord(id) || id == BlockIds.Air;
        float high = LeisureIds.IsFount(id) ? 0.78f : LeisureIds.IsCandle(id) ? 0.98f : LeisureIds.IsRocket(id) ? 0.2f : id == LeisureIds.Battery ? 0.58f : LeisureIds.IsWheel(id) ? 0.5f : id == LeisureIds.Banger ? 0.5f : 0.06f;
        var at = _renderer.ToLocal(pos) + new Vector3(0.5f, high, LeisureIds.IsRocket(id) ? 0.66f : 0.5f);
        float beat = Roll(89, seed, (int)(_time * 25), 0);
        _sparks.Add(at, Vector3.Up, 0.22f + 0.1f * beat, 0.22f + 0.1f * beat, new Color(1, 0.75f, 0.35f, 0.9f));
        int n = cord ? 30 : 18;
        for (int i = 0; i < n; i++)
        {
            double phase = _time / 0.35 + i / (double)n;
            int turn = (int)Math.Floor(phase);
            float t = (float)(phase - turn) * 0.35f, a = Roll(90, seed + pos.X, i, turn) * MathF.Tau, go = 0.5f + 1.3f * Roll(91, seed + pos.Z, i, turn);
            var v = new Vector3(MathF.Cos(a) * go, 1.5f - 8 * t, MathF.Sin(a) * go);
            _sparks.Add(at + new Vector3(v.X * t, 1.5f * t - 4 * t * t, v.Z * t), v, 0.035f, 0.09f, Gold with { A = 1 - t / 0.35f });
        }
    }

    private void Puff(Vector3 at, int seed, int n, float dense)
    {
        float light = 0.16f + 0.62f * Daylight;
        var (wx, wz) = _client.Wind.Toward;
        float wind = (float)_client.Wind.Strength;
        for (int i = 0; i < n; i++)
        {
            double phase = _time / 2.6 + i / (double)n;
            int turn = (int)Math.Floor(phase);
            float t = (float)(phase - turn), a = Roll(92, seed, i, turn) * MathF.Tau;
            _smoke.Add(at + new Vector3(MathF.Cos(a) * 0.3f * t + (float)wx * wind * t * 2, 1.9f * t, MathF.Sin(a) * 0.3f * t + (float)wz * wind * t * 2), Vector3.Up, 0.5f + 1.5f * t, 1,
                new Color(light, light, light, dense * MathF.Min(1, t * 5) * (1 - t)));
        }
    }
}

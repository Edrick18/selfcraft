using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Effects;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;
using Selfcraft.Game.Audio;
using Selfcraft.Game.Player;

namespace Selfcraft.Game.World;

/// <summary>
/// Angeln im Bild, für die eigene Schnur und die der Mitspieler: der Schwimmer mit Haken und Köder, die Schnur von der Rutenspitze bis zu
/// ihm (schlaff liegt sie auf dem Wasser, unter Zug ist sie gerade und zittert), Ringe und Spritzer, der zappelnde Fisch auf dem Weg an Land.
/// Blinker und Senkblei hängen ohne Schwimmer im Wasser, die Schnur läuft schräg zu ihnen hinab (AnglingRenderer.Sunk.cs).
/// Dazu Knarren und Singen, Surren der Bremse und Klicken der Zahnräder: Davon weiß der Server nichts, es folgt aus dem Zug, den er meldet. Läuft nach dem Spieler, damit die
/// Schnur an der Spitze sitzt, wo sie in diesem Bild ist.
/// </summary>
public partial class AnglingRenderer : Node3D
{
    private const float LineAtTip = 0.1f / 16, LineAtFloat = 0.16f / 16;

    /// <summary>Ab diesem Zug knarrt die Rute, ab diesem singt die Schnur.</summary>
    private const double CreakFrom = 0.42, SingFrom = 0.68;

    /// <summary>
    /// In der eigenen Sicht kommt in der Luft nichts näher als so viele Blöcke an die Kamera, und der Fang an der Schnur nimmt höchstens diesen Teil
    /// der Bildhöhe ein: Ein großer hängt entsprechend weiter weg.
    /// </summary>
    private const float OwnNear = 2.1f, CatchShare = 0.21f;

    /// <summary>Dieser Teil eines großen Fangs hängt über der Wasserfläche, wenn die Rute ihn so hoch heben kann.</summary>
    private const float OutOfWater = 0.85f;

    /// <summary>So weit (Steigung im Bild) bleibt er dabei unter der Rutenspitze; im Boot sitzt man tiefer und braucht jedes Stück Höhe.</summary>
    private const float UnderTip = 0.08f, UnderTipAboard = 0.04f;

    /// <summary>So weit bleibt der Schwimmer eines Mitspielers mit dem Fang daran unter der Rutenspitze.</summary>
    private const float TipGap = 0.15f;

    /// <summary>So viel Luft (Bogenmaß) bleibt im Bild zwischen Rute und Fang, dazu etwas für einen großen, der sich dreht.</summary>
    private const float RodAside = 0.11f;

    /// <summary>So lange braucht der Schwimmer von der Rutenspitze in seine Flugbahn, und so lange der Fang aus dem Wasser an die Rute.</summary>
    private const double LeaveSeconds = 0.22, SwingInSeconds = 0.7;

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly ParticleRenderer _particles;
    private readonly SoundPlayer _audio;
    private readonly Random _rng = new();
    private readonly Dictionary<int, Line> _lines = new();
    private readonly List<int> _gone = new();
    private double _time;

    /// <summary>Wo die Spitze der Rute dieses Spielers gerade ist (Godot-Raum); null: nicht zu sehen.</summary>
    public required Func<int, Vector3?> TipOf { get; init; }

    /// <summary>Die Rute in der eigenen Hand: Der Fang hängt neben ihr.</summary>
    public Func<RodRig?>? OwnRod { get; init; }

    public AnglingRenderer(GameClient client, WorldRenderer renderer, ParticleRenderer particles, SoundPlayer audio) =>
        (_client, _renderer, _particles, _audio) = (client, renderer, particles, audio);

    private sealed class Line
    {
        public required Node3D Float { get; init; }
        public required MeshInstance3D Body { get; init; }
        public required MeshInstance3D Hook { get; init; }
        public required MeshInstance3D Strand { get; init; }
        public Node3D? Fish;
        public MeshInstance3D? FishMesh;
        public int Look = -1;
        public required RodDef Rod { get; init; }
        public required AnglingRig Rig { get; init; }
        public bool Sunk => Rig != AnglingRig.Float;
        public double Top = double.MinValue, Wobble, Flash, Long, Running, Surr, Click; // unter der Fläche, Lauf des Blinkers, Lauf der Schnur
        public Vector3 Nose = Vector3.Up;
        public FishingPhase Phase;
        public Vec3d At;
        public double Dip, DipSpeed, Lean, LeanSpeed, Sag = 0.4, Tension, Creak, Sing, Ring, Since;
        public Vector3 Toward = Vector3.Forward, Off;
        public bool Fresh;          // gerade ausgeworfen, noch an der Rutenspitze
        public double Leave;        // 1: noch an der Spitze, 0: in der Flugbahn
        public Vec3d LandFrom;
        public double LandTop;      // Höhe der Wasserfläche dort
        public float FishLength;
        public (int Sky, int Block) Light = (15, 0), TipLight = (15, 0);
        public double LightAge;
    }

    /// <summary>Für den Probelauf: Ort und Tiefe des Schwimmers, Durchhang der Schnur, ob ein Fisch daran hängt.</summary>
    public (Vec3d At, double Dip, double Sag, bool Fish)? Shown(int player) =>
        _lines.TryGetValue(player, out var l) ? (l.At, l.Dip, l.Sag, l.Fish is not null) : null;

    /// <summary>Für den Probelauf: wo der Schwimmer gezeichnet ist (Godot-Raum) und wie lang der Fang daran ist; null, solange er nicht zu sehen ist.</summary>
    public (Vector3 At, float Fish)? Drawn(int player) =>
        _lines.TryGetValue(player, out var l) && l.Float.Visible ? (l.Float.GlobalPosition, l.FishLength) : null;

    /// <summary>Für den Probelauf: welcher Teil des gelandeten Fangs über der Wasserfläche hängt (0 bis 1); null ohne Fang.</summary>
    public float? CatchOut(int player) =>
        _lines.TryGetValue(player, out var l) && l is { Phase: FishingPhase.Landed, Fish: { } fish }
            ? Math.Clamp((fish.GlobalPosition.Y - _renderer.ToLocal(l.LandFrom with { Y = l.LandTop }).Y) / l.FishLength, 0, 1) : null;

    /// <summary>Eine Angel ist in einer neuen Phase: Der Schwimmer zuckt, taucht ab, taucht auf.</summary>
    public void OnPhase(FishingPhase before, FishingStateMsg now)
    {
        if (now.Phase == FishingPhase.Lost && _lines.TryGetValue(now.PlayerId, out var torn)) _particles.OnSplash(torn.At, 14, 1.6f);
        if (!_lines.TryGetValue(now.PlayerId, out var l)) return;
        if (l.Sunk && now.Phase != FishingPhase.Landed && !(now.Phase == FishingPhase.Waiting && before == FishingPhase.Flying))
        {
            // Was in der Tiefe geschieht, sieht man oben nicht; dicht unter der Fläche spritzt es
            if (now.Phase is FishingPhase.Bite or FishingPhase.Fight && l.Top - l.At.Y < ShallowSplash)
            {
                _particles.OnSplash(l.At with { Y = l.Top }, now.Phase == FishingPhase.Bite ? 10 : 16, 1.3f);
                Ring(l.At, 1);
            }
            return;
        }
        switch (now.Phase)
        {
            case FishingPhase.Waiting when before == FishingPhase.Flying:
                if (!l.Sunk) (l.Dip, l.DipSpeed) = (-0.05, -2.4);
                _particles.OnSplash(l.At, 9, 1);
                Ring(l.At, 0.85f);
                break;
            case FishingPhase.Nibble:
                l.DipSpeed -= 1.9;
                l.LeanSpeed += (_rng.Next(2) * 2 - 1) * 5;
                _particles.OnSplash(l.At, 2, 0.5f);
                Ring(l.At, 0.5f);
                break;
            case FishingPhase.Bite:
                l.DipSpeed -= 4;
                _particles.OnSplash(l.At, 8, 0.9f);
                Ring(l.At, 0.95f);
                break;
            case FishingPhase.Fight:
                _particles.OnSplash(l.At, 16, 1.5f);
                Ring(l.At, 1.2f);
                break;
            case FishingPhase.Waiting: // wieder frei: Er schnellt hoch
                l.DipSpeed += 1.5;
                Ring(l.At, 0.6f);
                break;
            case FishingPhase.Landed:
                _particles.OnSplash(l.At, 20, 1.8f);
                Ring(l.At, 1.4f);
                break;
        }
    }

    public override void _Process(double delta)
    {
        _time += delta;
        foreach (var id in _lines.Keys)
            if (!_client.Fishing.TryGetValue(id, out var m) || !_client.Entities.ContainsKey(m.BobberId) || TipOf(id) is null) _gone.Add(id);
        foreach (int id in _gone)
        {
            var l = _lines[id];
            l.Float.QueueFree();
            l.Strand.QueueFree();
            _lines.Remove(id);
        }
        _gone.Clear();
        foreach (var (id, m) in _client.Fishing)
            if (_client.Entities.TryGetValue(m.BobberId, out var e) && TipOf(id) is { } tip) Show(id, m, e, tip, delta);
    }

    private void Show(int id, FishingStateMsg m, ClientEntity e, Vector3 tip, double delta)
    {
        if (!_lines.TryGetValue(id, out var l)) _lines[id] = l = Create(e, m.Phase == FishingPhase.Flying);
        if (l.Phase != m.Phase)
        {
            if (m.Phase == FishingPhase.Landed) (l.LandFrom, l.LandTop) = (l.At, Waters.SurfaceAt(_client.World, l.At.X, l.At.Y, l.At.Z) ?? l.At.Y);
            (l.Phase, l.Since) = (m.Phase, 0);
        }
        l.Since += delta;
        if (l.Look != e.Count) Dress(l, e.Count);
        bool air = m.Phase is FishingPhase.Flying or FishingPhase.Landed;
        var before = l.At;
        l.At += (e.Position - l.At) * Math.Min(1, delta * (air ? 22 : 12));
        l.Tension += (m.Tension - l.Tension) * Math.Min(1, delta * 14);

        // Licht: an der Wasserfläche und an der Rutenspitze
        l.LightAge -= delta;
        if (l.LightAge <= 0)
        {
            l.LightAge = 0.25;
            l.Light = LightAt(l.At + new Vec3d(0, 0.3, 0));
            l.TipLight = LightAt(World(tip));
            foreach (var part in (GeometryInstance3D?[])[l.Body, l.Hook, l.FishMesh])
                if (part is not null) ItemMeshes.SetLight(part, l.Light.Sky, l.Light.Block);
            if (l.Sunk) Under(l);
        }

        // Der Schwimmer: wippt auf den Wellen, zuckt und taucht ab; unter Zug legt er sich zur Rute hin
        double rest = air || l.Sunk ? 0 : m.Phase switch
        {
            FishingPhase.Bite => -0.6 + 0.06 * Math.Sin(_time * 9),
            FishingPhase.Fight => -0.05,
            _ => 0.018 * Math.Sin(_time * 1.9 + id) + 0.01 * Math.Sin(_time * 3.1 + id * 2),
        };
        double quick = m.Phase == FishingPhase.Bite ? 11 : 13;
        Spring(ref l.Dip, ref l.DipSpeed, rest, quick, 0.32, delta);
        double lean = m.Phase == FishingPhase.Landed ? 0.12 : air ? 0.5 : m.Phase == FishingPhase.Fight ? 1.15 : Math.Min(0.75, l.Tension * 3.2) + 0.06 * Math.Sin(_time * 1.3 + id);
        Spring(ref l.Lean, ref l.LeanSpeed, lean, 11, 0.35, delta);

        var at = _renderer.ToLocal(l.At) + new Vector3(0, (float)l.Dip, 0);
        var eye = id == _client.PlayerId ? GetViewport().GetCamera3D() : null;
        if (l.Fresh)
        {
            // Die eigene Rute schwingt noch nach vorn: Erst dort löst sich der Schwimmer von der Spitze
            bool behind = eye is not null && l.Since < 0.4 && (tip - eye.GlobalPosition).Dot(-eye.GlobalBasis.Z) < 1;
            l.Float.Visible = l.Strand.Visible = !behind;
            if (behind) return;
            (l.Fresh, l.Off, l.Leave) = (false, tip - at, 1);
        }
        at += l.Off * (float)(l.Leave * l.Leave);
        l.Leave = Math.Max(0, l.Leave - delta / LeaveSeconds);
        if (eye is not null && air)
        {
            if (m.Phase == FishingPhase.Landed) at = BesideTheRod(l, tip, eye);
            var way = at - eye.GlobalPosition;
            if (way.Length() is > 0.05f and < OwnNear and var near) at = eye.GlobalPosition + way * (OwnNear / near);
        }
        else if (m.Phase == FishingPhase.Landed && l.Rod.Rings) // auch beim Mitspieler kommt ein großer aus dem Wasser, höchstens bis unter die Spitze
            at.Y = Math.Max(at.Y, Mathf.Lerp(_renderer.ToLocal(l.LandFrom).Y, Math.Min(ClearOfWater(l), tip.Y - TipGap), SwungIn(l)));
        var toward = (tip - at) with { Y = 0 };
        if (toward.LengthSquared() > 0.01f) l.Toward = toward.Normalized();
        if (l.Sunk && !air) PoseSunk(l, m, tip, at, (l.At - before).Length / Math.Max(delta, 1e-4), delta);
        else
        {
            l.Float.Transform = new Transform3D(new Basis(l.Toward.Cross(Vector3.Up).Normalized() * -1, (float)l.Lean), at);
            if (l.Sunk) l.Hook.Transform = Transform3D.Identity;
        }

        if (l.Fish is not null) Wriggle(l, delta);
        DrawLine(l, m, tip, at);
        Noises(l, m, tip, delta);

        // Im Kampf zieht die Schnur eine Spur durchs Wasser
        double moved = (l.At - before).Length / Math.Max(delta, 1e-4);
        l.Ring -= delta * (0.4 + moved);
        if (l.Sunk && !air && l.Top - l.At.Y > ShallowSplash) return;
        if (m.Phase == FishingPhase.Fight && l.Ring <= 0 && moved > 0.25)
        {
            l.Ring = 0.45;
            Ring(l.At, 0.35f + (float)Math.Min(0.8, moved * 0.25));
            _particles.OnSplash(l.At, (int)Math.Min(10, 2 + moved * 2.5), 0.7f + (float)l.Tension * 0.8f);
        }
        else if (l.Ring <= 0 && !air && moved > 0.4)
        {
            l.Ring = 0.4;
            Ring(l.At, 0.3f);
        }
    }

    /// <summary>
    /// Der eigene Fang schwingt aus dem Wasser an die Rute und baumelt links neben ihr unter der Spitze. Weil die Rute in der eigenen Sicht näher
    /// ist als in der Welt, zählt hier das Bild: Richtung der Spitze, Abstand nach seiner Länge.
    /// </summary>
    private Vector3 BesideTheRod(Line l, Vector3 tip, Camera3D eye)
    {
        var from = eye.GlobalPosition;
        var flat = (tip - from) with { Y = 0 };
        if (flat.Length() < 0.4f) flat = (-eye.GlobalBasis.Z with { Y = 0 }).Normalized() * 0.4f;
        float far = Math.Max(OwnNear + 0.3f, l.FishLength / (2 * Mathf.Tan(Mathf.DegToRad(eye.Fov) / 2) * CatchShare));
        float steep = (tip.Y - from.Y) / flat.Length(), rise = Math.Clamp(steep, -0.3f, 0.7f) - 0.2f;
        float swing = 0.12f + 0.03f * Mathf.Sin((float)_time * 4.2f);
        var ahead = eye.GlobalBasis.Z;
        double yaw = Math.Atan2(ahead.X, ahead.Z);
        bool crowded = false;
        if (_client.Aboard is { } on && PlayerController.AmongRiders(on.Boat, on.Seat, yaw, RodMotion.InTheWay) > 0)
        {
            // im Boot steht die Rute steil über dem Vordermann: Der Fang hängt neben ihm im Blick
            crowded = true;
            flat = -ahead with { Y = 0 };
            swing += (float)PlayerController.AmongRiders(on.Boat, on.Seat, yaw, RodMotion.Past);
            rise = Math.Min(rise, 0.12f);
        }
        if (l.Rod.Rings) // die Ruten mit Ringen heben auch einen großen fast ganz aus dem Wasser, höchstens bis unter die Spitze
        {
            rise = Math.Max(rise, Math.Min((ClearOfWater(l) - from.Y) / far, steep - (_client.Aboard is null ? UnderTip : UnderTipAboard)));
            if (!crowded) swing = Math.Max(swing, PastTheRod(from, flat, rise) + RodAside + 0.2f * l.FishLength / far);
        }
        var side = flat.Normalized().Rotated(Vector3.Up, swing);
        var hang = from + side * far + new Vector3(0, rise * far, 0);
        float t = (float)Math.Min(1, l.Since / SwingInSeconds);
        return _renderer.ToLocal(l.LandFrom).Lerp(hang, SwungIn(l)) + new Vector3(0, 0.5f * Mathf.Sin(MathF.PI * t), 0);
    }

    /// <summary>Wie weit der Fang schon aus dem Wasser an die Rute geschwungen ist (0 bis 1).</summary>
    private static float SwungIn(Line l)
    {
        float t = (float)Math.Min(1, l.Since / SwingInSeconds);
        return t * t * (3 - 2 * t);
    }

    /// <summary>So hoch (Godot-Raum) hängt, woran der Fang hängt, wenn nur noch sein Schwanz im Wasser ist (<see cref="OutOfWater"/>).</summary>
    private float ClearOfWater(Line l) =>
        _renderer.ToLocal(l.LandFrom with { Y = l.LandTop }).Y + (l.Rig == AnglingRig.Spinner ? SpinnerHook : Models.HookDepth) / 16 + OutOfWater * l.FishLength;

    /// <summary>
    /// Wie weit links von dieser Richtung die Rute im Bild reicht (Bogenmaß), so weit sie unter dem Haken verläuft: Biegt sie sich nach rechts, steht ihr
    /// Schaft weiter links als die Spitze und verdeckte den Fang.
    /// </summary>
    private float PastTheRod(Vector3 eye, Vector3 flat, float rise)
    {
        float most = 0;
        foreach (var p in OwnRod?.Invoke()?.Along ?? [])
        {
            var way = p - eye;
            float level = new Vector2(way.X, way.Z).Length();
            if (level < 0.05f || way.Y / level > rise + 0.05f) continue;
            most = Math.Max(most, Mathf.Wrap(Mathf.Atan2(-way.X, -way.Z) - Mathf.Atan2(-flat.X, -flat.Z), -Mathf.Pi, Mathf.Pi));
        }
        return most;
    }

    /// <summary>Der Fang hängt mit dem Maul am Haken, schlägt und dreht sich.</summary>
    private void Wriggle(Line l, double delta)
    {
        float t = (float)_time, wild = 1 - 0.45f * (float)Math.Min(1, l.Since / 1.1);
        l.Fish!.GlobalBasis = new Basis(Vector3.Up, t * 3.1f + Mathf.Sin(t * 13) * 0.5f) * new Basis(Vector3.Back, Mathf.Sin(t * 27) * 0.42f * wild);
    }

    private void DrawLine(Line l, FishingStateMsg m, Vector3 tip, Vector3 at)
    {
        var from = World(tip);
        var end = World(l.Float.Transform * new Vector3(0, l.Sunk ? 0 : Models.FloatEye / 16, 0));
        double length = (end - from).Length;
        // Schlaff hängt sie durch und liegt auf dem Wasser, unter Zug ist sie gerade; kurz vor dem Reißen zittert sie
        double want = m.Phase switch
        {
            FishingPhase.Flying => 0.05 * length,
            FishingPhase.Landed => 0.01 * length,
            FishingPhase.Fight => (l.Sunk ? 0.1 : 0.3) * length * Math.Pow(1 - Math.Min(1, l.Tension * 1.6), 2),
            _ => l.Rig switch { AnglingRig.Ground => 0.012, AnglingRig.Spinner => 0.025, _ => 0.11 } * length * (1 - Math.Min(1, l.Tension * 4.5)),
        };
        l.Sag += (want - l.Sag) * Math.Min(1, GetProcessDeltaTime() * (want < l.Sag ? 16 : 5));
        double sag = l.Sag + (l.Tension > SingFrom ? Math.Sin(_time * 170) * 0.022 * (l.Tension - SingFrom) / (1 - SingFrom) : 0);
        double floor = l.Sunk || m.Phase is FishingPhase.Flying or FishingPhase.Landed ? double.MinValue : l.At.Y + 0.015;
        var origin = end.ToBlockPos();
        var data = new MeshData();
        Models.EmitLine(data, from, end, sag, floor, origin, (l.TipLight.Sky / 15f, l.TipLight.Block / 15f), (l.Light.Sky / 15f, l.Light.Block / 15f), LineAtTip, LineAtFloat);
        l.Strand.Mesh = WireRenderer.ToMesh(data);
        l.Strand.Position = _renderer.ToLocal(origin);
    }

    /// <summary>Je stärker der Zug, desto öfter und höher: Die Rute knarrt, dann singt die Schnur.</summary>
    private void Noises(Line l, FishingStateMsg m, Vector3 tip, double delta)
    {
        Reeling(l, m, tip, delta);
        if (m.Phase != FishingPhase.Fight) return;
        l.Creak -= delta * (0.4 + l.Tension);
        l.Sing -= delta;
        if (l.Tension > CreakFrom && l.Creak <= 0 && l.Rod.Look is not (RodLook.Ledger or RodLook.Power or RodLook.Carbon)) // Stahl und Faser knarren nicht
        {
            l.Creak = 0.55;
            _audio.Play(Sound.RodCreak, World(tip), 0.35f + (float)l.Tension * 0.75f, 0.85f + (float)l.Tension * 0.3f);
        }
        if (l.Tension > SingFrom && l.Sing <= 0)
        {
            l.Sing = 0.24;
            float over = (float)((l.Tension - SingFrom) / (1 - SingFrom));
            _audio.Play(Sound.LineSing, World(tip), 0.4f + over * 0.8f, 0.82f + over * 0.4f);
        }
    }

    private Line Create(ClientEntity e, bool thrown)
    {
        var node = new Node3D();
        MeshInstance3D Part(ArrayMesh? mesh)
        {
            var part = new MeshInstance3D { Mesh = mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            node.AddChild(part);
            return part;
        }
        var rod = Angling.RodOf(e.ItemId) ?? Angling.Rods[0];
        var bait = Angling.BaitIn(e.Count);
        var rig = Angling.RigOf(rod, bait);
        var l = new Line
        {
            Rod = rod, Rig = rig, Float = node, Body = Part(BodyOf(rig, bait)), Hook = Part(null),
            Strand = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }, At = e.Position, Fresh = thrown,
        };
        AddChild(node);
        AddChild(l.Strand);
        if (l.Sunk)
            foreach (var part in (GeometryInstance3D[])[l.Body, l.Hook, l.Strand]) part.MaterialOverlay = BlockMaterials.TackleVeil;
        return l;
    }

    private static readonly Dictionary<BaitKind, ArrayMesh> Hooks = new();

    /// <summary>Köder am Haken oder der Fang: Der hängt mit dem Kopf nach oben unter dem Schwimmer.</summary>
    private static void Dress(Line l, int look)
    {
        l.Look = look;
        l.LightAge = 0;
        var bait = Angling.BaitIn(look);
        if (!Hooks.TryGetValue(bait, out var mesh)) Hooks[bait] = mesh = RodRig.MeshOf(Models.HookWith(bait));
        l.Hook.Mesh = l.Rig == AnglingRig.Spinner ? null : mesh; // der Blinker ist Köder und Haken in einem
        l.Fish?.QueueFree();
        l.Fish = l.FishMesh = null;
        if (Angling.CatchIn(look) is not { } fish) return;
        if (l.Rig != AnglingRig.Spinner) l.Hook.Mesh = Hooks.TryGetValue(BaitKind.None, out var bare) ? bare : Hooks[BaitKind.None] = RodRig.MeshOf(Models.HookWith(BaitKind.None));
        var def = Fishes.Get(fish.Kind);
        var item = ItemMeshes.Get(def.Item);
        var box = item.GetAabb();
        l.FishLength = (float)(def.Length * fish.Size);
        float scale = (float)(def.Length * fish.Size) / Math.Max(0.1f, box.Size.X);
        l.Fish = new Node3D { Position = new Vector3(0, -(l.Rig == AnglingRig.Spinner ? SpinnerHook : Models.HookDepth) / 16, 0) };
        // die Form des Gegenstands liegt längs der X-Achse, das Maul links
        l.FishMesh = new MeshInstance3D
        {
            Mesh = item, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Transform = new Transform3D(new Basis(Vector3.Back, -MathF.PI / 2).Scaled(Vector3.One * scale), Vector3.Zero)
                * new Transform3D(Basis.Identity, -new Vector3(box.Position.X, box.GetCenter().Y, box.GetCenter().Z)),
        };
        l.Fish.AddChild(l.FishMesh);
        l.Float.AddChild(l.Fish);
    }

    private Vec3d World(Vector3 p) => new(p.X + _renderer.Origin.X, p.Y + _renderer.Origin.Y, p.Z + _renderer.Origin.Z);

    private (int Sky, int Block) LightAt(Vec3d p)
    {
        var b = p.ToBlockPos();
        return _client.World.IsLoaded(b.X, b.Y, b.Z) ? LightRegion.At(_client.World, b.X, b.Y, b.Z) : (15, 0);
    }

    private static void Spring(ref double at, ref double speed, double goal, double quick, double damping, double delta)
    {
        for (delta = Math.Min(delta, 0.25); delta > 1e-9; delta -= 1.0 / 120)
        {
            double dt = Math.Min(delta, 1.0 / 120);
            speed += (quick * quick * (goal - at) - 2 * damping * quick * speed) * dt;
            at += speed * dt;
        }
    }

    /// <summary>Ringe im Wasser um den Schwimmer; sie laufen im Wasser selbst (<see cref="Ripples"/>).</summary>
    private void Ring(Vec3d at, float force)
    {
        if (Waters.SurfaceAt(_client.World, at.X, at.Y, at.Z) is { } top) Ripples.Add(at with { Y = top }, force);
    }
}

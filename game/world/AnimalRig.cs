using System;
using Godot;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Figures;

namespace Selfcraft.Game.World;

/// <summary>
/// Ein Tier oder Monster im Spiel: das geteilte Netz seiner Art (<see cref="AnimalMeshes"/>) an einem eigenen Gerüst aus Gelenken, bewegt nach
/// <see cref="AnimalMotion"/>.
/// </summary>
internal sealed partial class AnimalRig
{
    private readonly AnimalMeshes.Entry _entry;
    private readonly Skeleton3D _skeleton;
    private readonly MeshInstance3D _mesh;
    private readonly AnimalPose _pose = new();
    private double _phase, _speed, _air, _waiting;
    private double _strike = double.PositiveInfinity, _flinch = double.PositiveInfinity; // Sekunden seit dem letzten Angriff und Treffer
    private readonly double _lead; // so lange holt diese Art aus
    private int _side = 1;
    private AnimalPose? _start; // Haltung, in der das Tier starb
    private readonly System.Numerics.Vector3[] _shift; // Verschiebung, die jeder Knochen gerade hat
    private System.Numerics.Vector3 _squash = System.Numerics.Vector3.One;
    private double _fall = 1;
    private Vector2 _light = new(-1, -1);

    private AnimalRig(AnimalMeshes.Entry entry, EntityKind kind, byte variant, byte breed)
    {
        _entry = entry;
        _who = (kind, variant, breed);
        _lead = Creatures.TryGet(kind)?.StrikeLead ?? AnimalMotion.StrikeLead;
        _skeleton = new Skeleton3D();
        var joints = entry.Figure.Joints;
        _shift = new System.Numerics.Vector3[joints.Length];
        for (int i = 0; i < joints.Length; i++)
        {
            var (joint, parent, pivot) = joints[i];
            _skeleton.AddBone(joint.ToString());
            var from = System.Numerics.Vector3.Zero;
            if (parent is { } p)
            {
                int at = entry.Figure.IndexOf(p);
                _skeleton.SetBoneParent(i, at);
                from = joints[at].Pivot;
            }
            _skeleton.SetBoneRest(i, new Transform3D(Basis.Identity, AnimalMeshes.ToGodot(pivot - from) * entry.Figure.Scale));
        }
        _skeleton.ResetBonePoses();
        _mesh = new MeshInstance3D { Mesh = entry.Mesh, Skin = entry.Skin, Skeleton = new NodePath("..") };
        _skeleton.AddChild(_mesh);
    }

    /// <summary>Gerüst mit Netz, der Ursprung liegt am Boden zwischen den Füßen.</summary>
    public Node3D Node => _skeleton;

    /// <summary>Drehpunkt des Rumpfs in der stehenden Figur, und wo er gerade ist: Damit geht ein Punkt am stehenden Rumpf mit (Geschirr).</summary>
    public Vector3 BodyPivot => AnimalMeshes.ToGodot(_entry.Figure.Joints[_entry.Figure.IndexOf(Joint.Body)].Pivot) * _entry.Figure.Scale;

    public Transform3D BodyTransform => _skeleton.GlobalTransform * _skeleton.GetBoneGlobalPose(_entry.Figure.IndexOf(Joint.Body)) * new Transform3D(Basis.Identity, -BodyPivot);

    /// <summary>Zieht es einen Pflug oder Karren? Dann stemmt es sich im Schritt ins Geschirr und fällt auch bei Eile nicht in Galopp.</summary>
    public bool Pulling { get; set; }

    /// <summary>Schaf mit kurzem Vlies: Sein Geschirr sitzt enger.</summary>
    public bool Shorn { get; private set; }

    private const double PullingGait = 3.1; // Gang wie bei diesem Tempo

    /// <summary>Größe gegen die Maße der Figur; Junge sind klein.</summary>
    public float Scale => _entry.Figure.Scale;

    /// <summary>Halbe Breite des Rumpfs: so hoch liegt ein Kadaver auf der Seite.</summary>
    public float HalfWidth => _entry.HalfWidth;

    public static AnimalRig? Create(EntityKind kind, byte variant, byte breed = 0, byte antlers = Selfcraft.Core.Content.Animals.AntlerGrowth.Full)
    {
        if (kind == EntityKind.Sheep) antlers = Selfcraft.Core.Content.Wool.Fleece.Drawn(antlers, variant); // Vlies statt Geweih (Content/Wool)
        bool shorn = kind == EntityKind.Sheep && (antlers & 7) < Selfcraft.Core.Content.Wool.Fleece.Half;
        bool full = antlers == Selfcraft.Core.Content.Animals.AntlerGrowth.Full;
        if ((full ? AnimalMeshes.Get(kind, variant, breed) : AnimalMeshes.WithoutAntlers(kind, variant, breed)) is not { } entry) return null;
        var rig = new AnimalRig(entry, kind, variant, breed);
        rig.Shorn = shorn;
        if (!full && AnimalMeshes.Antlers(kind, variant, breed, antlers) is { } sprouts) rig._sprouts = rig.Dress(sprouts);
        return rig;
    }

    /// <summary>
    /// Einen Augenblick weiter. <paramref name="speed"/> waagerecht und <paramref name="air"/> senkrecht in Blöcken je Sekunde,
    /// <paramref name="distance"/> zur Kamera: ferne Tiere bewegen ihre Gelenke seltener. <paramref name="pain"/> 0 bis 1: So sehr quält das
    /// Licht ein Monster (<see cref="Darkness"/>). <paramref name="wet"/>: 1, wenn es schwimmt.
    /// </summary>
    public void Animate(double speed, double air, double delta, double time, int seed, float distance, float pain = 0, float wet = 0, float turn = 0)
    {
        Pain += (pain - Pain) * (float)Math.Min(1, delta / 0.13); // duckt sich in etwa 0,3 s
        // Die Lage kommt in kleinen Rucken vom Server; das Tempo für den Gang ist geglättet
        double soft = Math.Min(1, delta * 9);
        _speed += (speed - _speed) * soft;
        _air += (air - _air) * soft;
        _wet += (wet - _wet) * (float)soft;
        _turn += (turn - _turn) * (float)Math.Min(1, delta * 4); // es neigt sich langsamer in die Kurve
        double own = _speed / _entry.Figure.Scale; // Junge machen kleine, schnelle Schritte
        double hurry = Pulling ? Math.Max(1, own / PullingGait) : 1; // schnellere statt längere Schritte
        own /= hurry;
        double before = _phase;
        _phase += AnimalMotion.Advance(_entry.Figure.Gait, own, delta) * hurry;
        Footfalls = own > 0.25 && _wet < 0.5f && Math.Abs(_air) < 1.5 ? AnimalMotion.Footfalls(_entry.Figure.Gait, before, _phase, own) : 0;
        Running = AnimalMotion.Run(own);
        _strike += delta;
        _flinch += delta;
        _waiting += delta;
        if (_waiting < (distance < 24 ? 0 : distance < 48 ? RenderTuning.AnimalPause.Middle : RenderTuning.AnimalPause.Far)) return;
        double passed = _waiting;
        _waiting = 0;
        // nach einem Angriff bleibt es noch kampfbereit, bis der nächste kommt oder das Ziel weg ist; beim ersten nimmt es die Haltung in 0,15 s ein
        float alert = _alert = Math.Min((float)Math.Clamp((AlertSeconds - _strike) / 0.5, 0, 1), _alert + (float)(_strike < 0.2 ? passed / 0.15 : 1));
        // Ein wütendes Monster kämpft auch im Licht: Rund um seine Schläge richtet es sich auf, statt sich zu ducken; der Rauch bleibt
        float bold = (float)Math.Clamp((BoldSeconds - _strike) / 0.4, 0, 1) * alert;
        _mood.Towards(Mood, passed);
        AnimalMotion.Set(_pose, _entry.Figure.Gait, _phase, own, time, seed, (float)_air, alert, Pain * (1 - 0.8f * bold), _wet, _turn);
        AnimalMotion.Moods(_pose, _entry.Figure.Gait, _mood, own, time, seed); // AnimalMotion.Moods.cs
        Posturing(own, time, passed, seed); // Hund und Katze (content/Animals.Pets.cs)
        AnimalMotion.Strike(_pose, _entry.Figure.Gait, (float)AnimalMotion.Paced(_entry.Figure.Gait.Strike, Math.Min(_strike, 99), _lead), _side);
        AnimalMotion.Flinch(_pose, _entry.Figure.Gait, (float)Math.Min(_flinch, 99), _side);
        Enjoy(passed); // gestreichelt (Content/Animals)
        CarryRider(); // Content/Riding
        Apply();
    }

    /// <summary>So viele Füße haben in diesem Bild aufgesetzt, und ob es dabei geht (0) oder rennt (1).</summary>
    public int Footfalls { get; private set; }

    public float Running { get; private set; }

    /// <summary>Wie sehr es sich gerade vor dem Licht schützt, 0 bis 1.</summary>
    public float Pain { get; private set; }

    /// <summary>Stimmung vom Server; die Haltung gleitet hinüber.</summary>
    public Mood Mood { get; set; }

    private MoodMix _mood;

    private const double AlertSeconds = 2.5, BoldSeconds = 1.9;
    private float _alert, _wet, _turn;

    /// <summary>Holt zum Schlag aus; Pranke, Hauer und Kopf wechseln jedes Mal die Seite.</summary>
    public void Strike()
    {
        _strike = 0;
        _side = -_side;
    }

    /// <summary>Zuckt unter einem Treffer. Ein Moorschlund, der gerade mit der Zunge ausholt, klappt dabei das Maul zu: Der Schlag ist abgebrochen.</summary>
    public void Flinch()
    {
        _flinch = 0;
        if (_entry.Figure.Gait.Strike == StrikeKind.Lash && _strike < _lead) _strike = AnimalMotion.LashLead + 0.45;
    }

    private bool _tucked;

    /// <summary>Beginnt umzufallen, aus der Haltung heraus, in der <paramref name="alive"/> gerade war (es selbst oder das Tier zu diesem Kadaver).</summary>
    public void StartFall(AnimalRig? alive)
    {
        _start = null;
        if (alive is not null) (_start = new AnimalPose()).MixFrom(alive._pose, 0);
        _fall = alive is { Falling: true } ? alive._fall : 0; // es fiel schon, bevor der Kadaver gemeldet wurde
        if (alive is { _doze: > 0 }) (_fall, _start) = (alive._doze, null); // es schlief und lag schon
    }

    /// <summary>Fällt es noch? Danach liegt es still.</summary>
    public bool Falling => _fall < 1;

    /// <summary>Fällt weiter; liefert die Neigung zur Seite in Rad.</summary>
    public float Fall(double delta)
    {
        var gait = _entry.Figure.Gait;
        _fall = Math.Min(1, _fall + delta / AnimalMotion.FallSeconds(gait, _entry.Figure.Scale));
        float p = (float)_fall, roll = AnimalMotion.Fall(_pose, gait, p);
        if (_start is not null && p < 0.2f) _pose.MixFrom(_start, p / 0.2f);
        else _start = null;
        Apply();
        _mesh.Put("dead", p);
        _sprouts?.Put("dead", p);
        return roll;
    }

    private double _doze;

    /// <summary>Wie weit das betäubte Tier liegt: 0 steht, 1 schläft auf der Seite.</summary>
    public double Dozing => _doze;

    /// <summary>
    /// Betäubt: Es legt sich langsamer als im Tod auf dieselbe Weise auf die Seite und atmet ruhig; wach kommt es denselben Weg hoch.
    /// Liefert die Neigung zur Seite in Rad.
    /// </summary>
    public float Doze(bool asleep, double delta, double time)
    {
        var gait = _entry.Figure.Gait;
        if (_doze <= 0) (_start = new AnimalPose()).MixFrom(_pose, 0);
        _doze = Math.Clamp(_doze + (asleep ? 1 : -1) * delta / (AnimalMotion.FallSeconds(gait, _entry.Figure.Scale) * 1.7), 0, 1);
        float p = (float)_doze, roll = AnimalMotion.Fall(_pose, gait, p);
        if (_start is not null && p < 0.2f) _pose.MixFrom(_start, p / 0.2f);
        float breath = p >= 1 ? (float)Math.Sin(time * 1.7) * 0.022f : 0; // die Flanke hebt und senkt sich (liegend ist oben die Seite)
        _pose.Squash = new System.Numerics.Vector3(1 + breath, 1, 1);
        Apply();
        return roll;
    }

    /// <summary>Haltung eines Kadavers, ohne Bewegung.</summary>
    public void Lie(bool butchered)
    {
        AnimalMotion.Lying(_pose, _entry.Figure.Gait);
        Apply();
        _mesh.Put("dead", butchered ? 2f : 1f);
        _sprouts?.Put("dead", 1f);
    }

    private void Apply()
    {
        var joints = _entry.Figure.Joints;
        for (int i = 0; i < joints.Length; i++)
        {
            var q = _pose.RotationOf(joints[i].Joint);
            _skeleton.SetBonePoseRotation(i, new Quaternion(q.X, q.Y, q.Z, q.W));
            if (joints[i].Joint == Joint.Eyes || _pose.Tuck > 0 || _tucked) _skeleton.SetBonePoseScale(i, AnimalMeshes.ToGodot(_pose.ScaleOf(joints[i].Joint)));
            if (joints[i].Parent is null) _skeleton.SetBonePosePosition(i, AnimalMeshes.ToGodot(joints[i].Pivot + _pose.Offset) * _entry.Figure.Scale);
            else if (_pose.ShiftOf(joints[i].Joint) is var shift && shift != _shift[i])
            {
                _shift[i] = shift;
                _skeleton.SetBonePosePosition(i, AnimalMeshes.ToGodot(joints[i].Pivot - joints[_entry.Figure.IndexOf(joints[i].Parent!.Value)].Pivot + shift) * _entry.Figure.Scale);
            }
        }
        _tucked = _pose.Tuck > 0; // der Urnenkriecher zieht seine Glieder ein
        if (_pose.Squash == _squash) return;
        _squash = _pose.Squash;
        _skeleton.Scale = AnimalMeshes.ToGodot(_squash); // der Ursprung liegt am Boden
    }

    /// <summary>Licht an der Stelle (Himmel, Fackel 0..1), gleitet beim Gehen von Block zu Block über; <paramref name="hurt"/>: Treffer.</summary>
    public void SetLight(float sky, float block, bool hurt, double delta)
    {
        var target = new Vector2(sky, block);
        _light = _light.X < 0 ? target : _light.Lerp(target, (float)Math.Min(1, delta * 6));
        _mesh.Put("item_light", _light);
        _mesh.Put("hurt", hurt ? 0.6f : 0f);
        _halter?.Put("item_light", _light);
        _sprouts?.Put("item_light", _light);
        _sprouts?.Put("hurt", hurt ? 0.6f : 0f);
        foreach (var piece in _tack.Values) piece.Put("item_light", _light); // Sattelzeug (Content/Riding)
        _blanket?.Put("item_light", _light);
        LightGear(); // Halter und Bettrolle (Content/Animals)
        LightPet(); // Halsband
    }
}

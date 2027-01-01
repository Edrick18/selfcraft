using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Zeigt die Dinge, die der Server meldet: liegende Gegenstände als kleine, schwebende Bildchen,
/// Tiere und Monster als Figuren aus schrägen Quadern mit Gelenken (<see cref="AnimalRig"/>), Karren und Knochen aus Klötzchen. Helligkeit folgt dem
/// Licht an ihrer Stelle.
/// </summary>
public partial class EntityRenderer : Node3D
{
    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly Dictionary<int, Visual> _visuals = new();
    private readonly Queue<int> _lightQueue = new();
    private double _time;

    public EntityRenderer(GameClient client, WorldRenderer renderer)
    {
        _client = client;
        _renderer = renderer;
    }

    /// <summary>Tageshelligkeit 0..1 (vom Himmel).</summary>
    public float Daylight { get; set; } = 1;

    /// <summary>Fackeln und Lampen in den Händen der Spieler: Ort der Füße und Lichtstärke. Monster scheuen auch dieses Licht.</summary>
    public List<(Vec3d At, int Level)> HandLights { get; } = new();

    /// <summary>Für den Probelauf: Monster stehen da, als wäre es so hell (0 dunkel, 1 quälend hell); null: nach dem Licht der Stelle.</summary>
    public float? PainForTest { get; set; }

    /// <summary>Wie sehr sich ein Monster gerade vor dem Licht schützt, 0 bis 1 (für den Probelauf).</summary>
    public float PainOf(int id) => _visuals.TryGetValue(id, out var v) ? v.Animal?.Pain ?? 0 : 0;

    public int Count => _visuals.Count;

    /// <summary>Uhr der Bewegungen in Sekunden (für den Probelauf).</summary>
    public double Time => _time;

    public void Add(ClientEntity e)
    {
        if (_visuals.Remove(e.Id, out var old)) old.Node.QueueFree(); // neu gemeldet, weil sich etwas Sichtbares geändert hat
        var v = e.Kind switch
        {
            EntityKind.Item => Visual.ForItem(e, _client.Guns),
            EntityKind.Projectile => Visual.ForShot(e),
            EntityKind.Carcass => CreatureModels.BuildCarcass((EntityKind)e.ItemId, Remains.UnpackVariant(e.Count), Remains.UnpackButchered(e.Count), e.Breed, e.Antlers),
            EntityKind.Bones => CreatureModels.BuildBones((EntityKind)e.ItemId, e.Breed),
            EntityKind.Boat => ForBoat(e), // EntityRenderer.Boats.cs
            EntityKind.MineCart or EntityKind.MineLoco => ForWagon(e), // EntityRenderer.Wagons.cs
            EntityKind.Fish => FishVisual(e), // EntityRenderer.Fishes.cs
            EntityKind.Butterfly => ForButterfly(e), // Content/Wildlife
            _ when Selfcraft.Core.Content.Thrown.ThrownKinds.Is(e.Kind) => ForThrown(e), // Content/Thrown
            _ => CreatureModels.Build(e.Kind, (byte)e.ItemId, e.Breed, e.Antlers),
        };
        v.Current = e.Position;
        v.Yaw = e.Yaw;
        if (old is not null && e.Kind == EntityKind.Item) (v.Current, v.SkyLight, v.BlockLight) = (old.Current, old.SkyLight, old.BlockLight); // Stapel gewachsen: kein Sprung, kein Aufblitzen
        if (e.Kind == EntityKind.Carcass && !Remains.UnpackButchered(e.Count) && TakeDying((EntityKind)e.ItemId, Remains.UnpackVariant(e.Count), e.Position) is { } last)
        {
            // eben noch am Leben: Es fällt von dort um, wo man es zuletzt sah
            v.Current = last.Current;
            (v.SkyLight, v.BlockLight) = (last.SkyLight, last.BlockLight);
            v.HurtTime = last.HurtTime;
            v.Animal?.StartFall(last.Animal);
            v.Tip(0);
        }
        else if (v.Animal is not null && !Remains.Is(e.Kind)) v.Species = (e.Kind, (byte)e.ItemId, e.Breed);
        if (v.IsShot && _time - _impactTime < 0.3 && (e.Position - _impactAt).Length < 3) v.Wobble = 0.6;
        AddChild(v.Node);
        _visuals[e.Id] = v;
        _lightQueue.Enqueue(e.Id);
    }

    // wo und wann zuletzt ein fliegendes Geschoss verschwunden ist: taucht dort gleich eines steckend auf, zittert es nach
    private Vec3d _impactAt;
    private double _impactTime = -10;

    public void Remove(int id)
    {
        if (!_visuals.Remove(id, out var v)) return;
        if (v.IsShot && v.Velocity.Length > 1) (_impactAt, _impactTime) = (v.Current, _time);
        if (v.IsShot && v.Thorn && v.Velocity.Length > 1) ThornGone?.Invoke(v.Current);
        // Ein eben getroffenes Tier verschwindet: Es ist tot. Gleich folgt sein Kadaver und übernimmt das Umfallen; Junge, Küken und Monster
        // lassen keinen zurück, sie fallen selbst um und sind danach weg. Was im Tageslicht vergeht (Schlickgänger, Dornspucker, Huscher), fällt auch ohne Treffer.
        if (v.Species is { } who && !v.Buried && (v.HurtTime > 0 || Creatures.TryGet(who.Kind) is { Fades: true } && InSight(v)))
        {
            if (v.IsMonster) MonsterFell?.Invoke(who.Kind, v.Current);
            v.Rest = 0;
            _dying.Add(v);
            return;
        }
        v.Node.QueueFree();
    }

    /// <summary>Ein fliegender Dorn endet hier: Er trifft oder welkt im Licht.</summary>
    public event Action<Vec3d>? ThornGone;

    /// <summary>Ein Tier setzt einen Fuß auf: Nummer, Art, Variante, Ort und Gang (0 Schritt, 1 Galopp).</summary>
    public event Action<int, EntityKind, byte, Vec3d, float>? Stepped;

    /// <summary>Ein Monster zerfließt oder zerfällt an dieser Stelle.</summary>
    public event Action<EntityKind, Vec3d>? MonsterFell;

    private bool InSight(Visual v) => GetViewport().GetCamera3D() is { } eye && (_renderer.ToLocal(v.Current) - eye.GlobalPosition).Length() < 48;

    private readonly List<Visual> _dying = new();
    private const double LieSeconds = 1.2; // so lange bleibt ein Jungtier nach dem Umfallen liegen

    /// <summary>Von einem Monster, das im Licht steht, steigt etwas Rauch auf.</summary>
    public event Action<EntityKind, Vec3d>? MonsterSmokes;

    private const double SmokeEvery = 0.22, LightEvery = 0.5;

    /// <summary>Wie sehr das Licht ein Monster an seiner Stelle quält, nach derselben Regel wie auf dem Server.</summary>
    private float PainAt(Visual v)
    {
        if (PainForTest is { } set) return set;
        double light = Darkness.Light(v.SkyLight, _client.Calendar.Daylight, v.BlockLight);
        foreach (var (at, level) in HandLights) light = Math.Max(light, Darkness.HandLight(level, (at - v.Current).Length));
        return Darkness.Pain(light);
    }

    /// <summary>Ein Monster sieht öfter nach dem Licht, auch wenn es steht: Eine Fackel daneben soll es gleich spüren. Im Licht raucht es.</summary>
    private float TickMonster(int id, Visual v, double delta, float distance)
    {
        v.LightAge += delta;
        if (v.LightAge > LightEvery)
        {
            v.LightAge = 0;
            if (!_lightQueue.Contains(id)) _lightQueue.Enqueue(id);
        }
        if (v.Animal!.Pain > 0.3f && distance < 32 && (v.Smoke += delta) > SmokeEvery)
        {
            v.Smoke = 0;
            MonsterSmokes?.Invoke(v.Species!.Value.Kind, v.Current);
        }
        return PainAt(v);
    }

    /// <summary>Für den Probelauf: sofort weg, ohne umzufallen oder zu zerfließen.</summary>
    public void Forget(int id)
    {
        if (_visuals.Remove(id, out var v)) v.Node.QueueFree();
    }

    /// <summary>Für den Probelauf: Tiere und Monster, die gerade ohne Kadaver umfallen, und ob dieser Kadaver noch fällt.</summary>
    public int DyingCount => _dying.Count;

    public Vec3d? DyingPosition(int index) => index < _dying.Count ? _dying[index].Current : null;

    public bool IsFalling(int id) => _visuals.TryGetValue(id, out var v) && v.Animal is { Falling: true };

    /// <summary>Das Tier, das hier eben gestorben ist und zu dessen Kadaver wird; null, wenn der Kadaver schon länger liegt.</summary>
    private Visual? TakeDying(EntityKind kind, byte variant, Vec3d at)
    {
        bool Same(Visual v) => v.Species is { } was && (was.Kind, was.Variant) == (kind, variant) && (v.Current - at).Length < 3;
        var gone = _dying.Find(v => v.Rest < 0.3 && Same(v));
        if (gone is not null)
        {
            _dying.Remove(gone);
            gone.Node.QueueFree();
            return gone;
        }
        // falls der Kadaver vor dem Verschwinden des Tiers gemeldet wird
        foreach (var v in _visuals.Values)
            if (v.HurtTime > 0 && !v.Buried && Same(v))
            {
                v.Buried = true;
                v.Node.Visible = false;
                return v;
            }
        return null;
    }

    /// <summary>Tote Jungtiere und Monster: umfallen (zerfließen, zerfallen), kurz liegen, dann schrumpfen sie weg.</summary>
    private void TickDying(double delta)
    {
        for (int i = _dying.Count - 1; i >= 0; i--)
        {
            var v = _dying[i];
            if (v.Rest == 0)
            {
                v.LayDown();
                // der letzte Treffer hebt es oft in die Luft: Es fällt noch zu Boden, der Server kennt es nicht mehr
                v.Body = new EntityBody(0.15, 0.3) { Position = v.Current };
            }
            v.Rest += delta;
            v.Body!.Step(_client.World, 0, 0, 0, false, Math.Min(delta, 0.05));
            v.Current = v.Body.Position;
            if (v.Animal!.Falling) v.Tip(delta);
            else if (v.Rest > LieSeconds + 0.6)
            {
                float left = 1 - (float)((v.Rest - LieSeconds - 0.6) / 0.25);
                if (left <= 0.02f)
                {
                    v.Node.QueueFree();
                    _dying.RemoveAt(i);
                    continue;
                }
                v.Node.Scale = Vector3.One * left;
            }
            v.Node.Position = _renderer.ToLocal(v.Current);
            if (v.HurtTime > 0) v.HurtTime -= delta;
            v.ApplyColor(BlockMaterials.FigureLight(v.SkyLight, v.BlockLight, v.Current.Y + 0.5, Daylight), delta);
        }
    }

    /// <summary>Ein Tier holt zum Schlag aus.</summary>
    public void Strike(int id)
    {
        StrikeCount++;
        if (!_visuals.TryGetValue(id, out var v)) return;
        v.Animal?.Strike();
        v.Fish?.Jump(); // bei Fischen ist es der Sprung aus dem Wasser
    }

    /// <summary>Für den Probelauf: wie oft ein Tier ausgeholt hat.</summary>
    public int StrikeCount { get; private set; }

    public void Hurt(int id)
    {
        if (!_visuals.TryGetValue(id, out var v)) return;
        v.HurtTime = 0.35;
        v.Animal?.Flinch();
    }

    public override void _Process(double delta)
    {
        AnimalMeshes.Tend();
        _time += delta;
        var eye = GetViewport().GetCamera3D()?.GlobalPosition ?? Vector3.Zero;
        foreach (var (id, v) in _visuals)
        {
            if (!_client.Entities.TryGetValue(id, out var e)) continue;
            if (v.IsShot)
            {
                FlyShot(v, e, delta);
                continue;
            }
            var before = v.Current;
            bool rides = v.Boat is not null || v.Wagon is not null;
            bool own = OwnMount(id, v); // das eigene Reittier (Content/Riding)
            if (RidesBoat(id, v)) (own, before) = (true, v.Current); // angebunden an Bord: steht still auf dem Boot (game/content/Animals.Boats.cs)
            float facing = v.Yaw;
            if (!rides && !own)
            {
                double share = v.Gliding.Step(e.Position, e.Yaw, delta);
                v.Current = before + (e.Position - before) * share;
                v.Yaw = LerpAngle(v.Yaw, e.Yaw, (float)share);
            }

            if (rides) { } // steht schon (ShowBoats, ShowWagons)
            else if (v.IsItem)
            {
                // Schwebt leicht auf und ab und dreht sich (Teil 7: als 3D-Form).
                v.Node.Position = _renderer.ToLocal(_client.OnElevator(v.Current) + _client.SwayAt(v.Current)) + new Vector3(0, 0.2f + 0.05f * (float)Math.Sin(_time * 2.5 + id), 0);
                v.Node.Rotation = new Vector3(0, (float)(_time * 1.2 + id), 0);
            }
            else
            {
                v.Node.Position = _renderer.ToLocal((own ? v.Current : _client.OnElevator(v.Current)) + _client.SwayAt(v.Current));
                v.Node.Rotation = new Vector3(0, v.Yaw, 0);
                double dx = v.Current.X - before.X, dz = v.Current.Z - before.Z;
                double speed = Math.Sqrt(dx * dx + dz * dz) / Math.Max(delta, 1e-4);
                if (v.Fish is not null) SwimFish(id, v, before, facing, delta, (v.Node.GlobalPosition - eye).Length()); // EntityRenderer.Fishes.cs
                else if (e.Kind == EntityKind.Butterfly) Flap(v, id); // Content/Wildlife
                else if (Doze(v, e, delta, _time)) { } // betäubt: liegt und atmet (EntityRenderer.Leash.cs)
                else if (v.Animal is { } animal && !Remains.Is(e.Kind))
                {
                    float distance = (v.Node.GlobalPosition - eye).Length();
                    animal.Mood = e.Mood;
                    animal.Animate(speed, (v.Current.Y - before.Y) / Math.Max(delta, 1e-4), delta, _time, id, distance, v.IsMonster ? TickMonster(id, v, delta, distance) : 0, WaterCreatures.Is(e.Kind) ? WetOf(v, e, distance) : 0,
                        WaterCreatures.Is(e.Kind) ? (float)(Math.IEEERemainder(v.Yaw - facing, Math.Tau) / Math.Max(delta, 1e-4)) : 0);
                    if (animal.Footfalls > 0 && e.Harness?.Work != DraftWork.Gin) Stepped?.Invoke(id, e.Kind, (byte)e.ItemId, v.Current, animal.Running); // am Göpel klingt der Huftritt schon (GinRenderer)
                }
                else if (v.Animal is { Falling: true }) v.Tip(delta);
                else if (v.HurtTime > 0 && e.Kind == Selfcraft.Core.Content.Thrown.ThrownKinds.Dummy) v.Node.Rotation += new Vector3(0, 0, 0.25f * (float)(Math.Sin(v.HurtTime * 40) * v.HurtTime)); // die Puppe wackelt
            }

            var bp = v.Current.ToBlockPos();
            if (bp != v.LightPos && !(v.Fish is not null && LitAlike(bp, v.LightPos, v.LightKnown)) && !_lightQueue.Contains(id)) _lightQueue.Enqueue(id);
            if (v.HurtTime > 0) v.HurtTime -= delta;
            v.ApplyColor(BlockMaterials.FigureLight(v.SkyLight, v.BlockLight, v.Current.Y + 0.5, Daylight), delta);
        }

        TickDying(delta);
        ShowLeashes();
        ShowHalters(); // EntityRenderer.Halter.cs
        ShowTack(); // Sattelzeug (Content/Riding)
        ShowPetting(); // Content/Animals
        ShowPets(eye); // content/Animals.Pets.cs
        ShowTeams(delta, eye); // EntityRenderer.Plow.cs
        ShowCarts(eye); // EntityRenderer.Cart.cs
        Ripples.Step(delta, _renderer);

        RefreshLight();
    }

    /// <summary>Höchstens so viele Stellen je Auftrag nebenher: Was in der Schlange weiter hinten steht, wartete sonst zu lange.</summary>
    private const int LightBatch = 32;

    private System.Threading.Tasks.Task<(int Sky, int Block)[]>? _lightJob;
    private readonly List<Visual> _lightAsked = []; // die Figuren zum laufenden Auftrag, in seiner Reihenfolge (nicht ihre Nummern: Eine neu gemeldete Figur behält ihre)

    /// <summary>
    /// Licht an der Stelle neu bestimmen. Eine Suche kostet bis zu 3 ms und lief bei vielen Tieren in jedem Bild: Sie rechnet nun nebenher.
    /// Nur eine Figur, die noch gar kein Licht hat (eben erschienen), bekommt es sofort, sonst stünde sie ein paar Bilder lang im Dunkeln.
    /// </summary>
    private void RefreshLight()
    {
        if (_lightJob is { IsCompleted: true } done)
        {
            _lightJob = null;
            if (done.IsCompletedSuccessfully)
            {
                for (int i = 0; i < _lightAsked.Count; i++) (_lightAsked[i].SkyLight, _lightAsked[i].BlockLight) = done.Result[i];
            }
            else GD.PushError($"Licht an den Figuren: {done.Exception?.GetBaseException().Message}");
            _lightAsked.Clear();
        }
        long begun = System.Diagnostics.Stopwatch.GetTimestamp();
        int atOnce = 0;
        List<BlockPos>? places = null;
        for (int left = _lightQueue.Count; left > 0; left--)
        {
            int id = _lightQueue.Dequeue();
            if (!_visuals.TryGetValue(id, out var v)) continue;
            bool first = !v.LightKnown;
            if (first ? atOnce >= 4 || atOnce > 0 && System.Diagnostics.Stopwatch.GetElapsedTime(begun).TotalMilliseconds > 0.8
                    : _lightJob is not null || places?.Count >= LightBatch)
            {
                _lightQueue.Enqueue(id); // nächstes Bild
                continue;
            }
            (v.LightPos, v.LightKnown) = (v.Current.ToBlockPos(), true);
            var p = (v.Current + new Vec3d(0, v.Boat is { } boat ? boat.Def.Draft + 0.5 : 0.3, 0)).ToBlockPos(); // beim Boot über dem Wasser
            if (!_client.World.IsLoaded(p.X, p.Y, p.Z)) continue;
            if (first)
            {
                atOnce++;
                (v.SkyLight, v.BlockLight) = LightRegion.At(_client.World, p.X, p.Y, p.Z);
                continue;
            }
            (places ??= []).Add(p);
            _lightAsked.Add(v);
        }
        if (places is not null) _lightJob = LightRegion.AtLater(_client.World, places);
    }

    /// <summary>
    /// Jagd: Pfeil oder Speer. Er ist zu schnell zum Nachziehen: zwischen zwei Meldungen fliegt er mit dem zuletzt gemessenen
    /// Tempo weiter, der Schaft zeigt in die Flugrichtung. Steckt er, bleibt die gemeldete Richtung.
    /// </summary>
    private void FlyShot(Visual v, ClientEntity e, double delta)
    {
        v.Since += delta;
        if (e.Position != v.Seen)
        {
            var moved = e.Position - v.Seen;
            v.Velocity = moved * (1 / Math.Max(v.Since, 0.05));
            // die Harpune kommt an der Leine rückwärts zurück, die Spitze zeigt weiter von der Hand weg
            bool reeled = e.Mark == Selfcraft.Core.Net.EntityMark.Line && HandOf?.Invoke(e.MarkPlayer) is { } hand && Towards(hand - e.Position, moved);
            v.Heading = moved.Normalized() * (reeled ? -1 : 1);
            v.Seen = e.Position;
            v.Since = 0;
        }
        else if (v.Since > 0.1) v.Velocity = Vec3d.Zero;
        v.Current = v.Seen + v.Velocity * Math.Min(v.Since, 0.05);
        v.Node.Position = _renderer.ToLocal(v.Current);
        var dir = new Vector3((float)v.Heading.X, (float)v.Heading.Y, (float)v.Heading.Z);
        v.Node.Basis = new Basis(new Quaternion(Vector3.Up, dir.Normalized()));
        // eingeschlagen: der Schaft wippt um die Spitze (sie liegt im Ursprung) und kommt zur Ruhe
        if (v.Wobble > 0)
        {
            v.Wobble = Math.Max(0, v.Wobble - delta);
            float swing = (float)(Math.Sin(v.Wobble * 48) * v.Wobble * v.Wobble * 0.5);
            v.Node.Basis *= Basis.FromEuler(new Vector3(swing, 0, swing * 0.4f));
        }

        var bp = v.Current.ToBlockPos();
        if (bp != v.LightPos && !_lightQueue.Contains(e.Id)) _lightQueue.Enqueue(e.Id);
        v.ApplyColor(BlockMaterials.FigureLight(v.SkyLight, v.BlockLight, v.Current.Y + 0.5, Daylight), delta);
    }

    private static bool Towards(Vec3d way, Vec3d moved) => way.X * moved.X + way.Y * moved.Y + way.Z * moved.Z > 0;

    /// <summary>Für den Probelauf: Richtung der Spitze eines Geschosses, oder null.</summary>
    public Vec3d? ShotHeading(int id) => _visuals.TryGetValue(id, out var v) && v.IsShot ? v.Heading : null;

    private static float LerpAngle(float a, float b, float t)
    {
        float d = (b - a) % MathF.Tau;
        if (d > MathF.PI) d -= MathF.Tau;
        if (d < -MathF.PI) d += MathF.Tau;
        return a + d * t;
    }

    /// <summary>Darstellung eines Dings und was zum Färben und Bewegen gebraucht wird.</summary>
    internal sealed class Visual
    {
        public Visual(Node3D node, bool isItem)
        {
            Node = node;
            IsItem = isItem;
        }

        public Node3D Node { get; private set; }
        public bool IsItem { get; }

        // Jagd: Geschosse
        public bool IsShot { get; private init; }
        public bool Thorn { get; private init; } // ein Dorn des Dornspuckers
        public double Wobble;
        public Vec3d Seen { get; set; }
        public Vec3d Velocity { get; set; }
        public Vec3d Heading { get; set; } = new(0, 1, 0);
        public double Since { get; set; }
        public Vec3d Current { get; set; }
        public float Yaw { get; set; }
        /// <summary>Führt <see cref="Current"/> und <see cref="Yaw"/> den Meldungen des Servers nach.</summary>
        public Gliding Gliding { get; } = new(0.1);
        public BlockPos LightPos { get; set; } = new(int.MinValue, 0, 0);
        public bool LightKnown { get; set; }
        public int SkyLight { get; set; } = 15;
        public int BlockLight { get; set; }
        public double HurtTime { get; set; }
        public bool Wet { get; set; } // ein Wassertier schwimmt gerade (EntityRenderer.WaterCreatures.cs)
        public List<(ShaderMaterial Mat, Color Base)> Materials { get; } = new();


        /// <summary>Nur bei Booten.</summary>
        public BoatRig? Boat { get; init; }

        /// <summary>Nur bei Lore und Grubenlok.</summary>
        public WagonRig? Wagon { get; init; }

        /// <summary>Tiere, Monster und Kadaver: Figur mit Gelenken; null bei allem anderen.</summary>
        public AnimalRig? Animal { get; init; }

        public FishRig? Fish { get; init; }

        /// <summary>Nur beim Karren.</summary>
        public CartRig? Cart { get; init; }

        /// <summary>Lebendes Tier: Art und Variante, daran findet der Kadaver das eben gestorbene Tier.</summary>
        public (EntityKind Kind, byte Variant, byte Breed)? Species { get; set; }

        public bool IsMonster => Species is { } s && Creatures.Get(s.Kind).Category == CreatureCategory.Monster;

        /// <summary>Monster: Sekunden seit der letzten Frage nach dem Licht und seit dem letzten Rauch.</summary>
        public double LightAge { get; set; }

        public double Smoke { get; set; }

        /// <summary>Sekunden seit dem Tod eines Tiers ohne Kadaver; 0: eben erst verschwunden.</summary>
        public double Rest { get; set; }

        /// <summary>Körper eines toten Tiers ohne Kadaver, solange es fällt und liegt.</summary>
        public EntityBody? Body { get; set; }

        /// <summary>Sein Kadaver liegt schon da.</summary>
        public bool Buried { get; set; }

        /// <summary>Wohin das liegende Tier gegen seinen Standpunkt verschoben ist (seitlich, Höhe).</summary>
        public Vector2 Side { get; set; }

        /// <summary>Fällt weiter um: Das Tier kippt über seine Füße auf die Seite.</summary>
        public void Tip(double delta)
        {
            float roll = Animal!.Fall(delta);
            Animal.Node.Rotation = new Vector3(0, 0, roll);
            Animal.Node.Position = new Vector3(Side.X, Side.Y, 0) * MathF.Sin(roll);
        }

        /// <summary>Lebt es (Tier oder Monster, kein Kadaver)?</summary>
        public bool IsAlive => Species is not null;

        public double Height => Species is { } s ? Creatures.Get(s.Kind).Height * (Animal?.Scale ?? 1) : 0.4;

        /// <summary>Ein lebendes Tier beginnt zu fallen.</summary>
        public void LayDown()
        {
            Hold();
            Animal!.StartFall(Animal);
        }

        /// <summary>Zum Kippen einen Halter: Die Figur eines lebenden Tiers ist sonst selbst der Knoten in der Welt.</summary>
        public void Hold()
        {
            if (Node != Animal!.Node) return;
            var parent = Node.GetParent();
            var (at, turn) = (Node.Position, Node.Rotation);
            parent.RemoveChild(Node);
            var holder = new Node3D { Position = at, Rotation = turn };
            Animal.Node.Rotation = Vector3.Zero;
            Animal.Node.Position = Vector3.Zero;
            holder.AddChild(Animal.Node);
            parent.AddChild(holder);
            Node = holder;
            Side = CreatureModels.LyingAt(Species!.Value.Kind, Animal);
        }

        public List<MeshInstance3D> Pieces { get; } = new(); // Teil 7: Gegenstand als 3D-Form, bei Stapeln mehrere

        /// <summary>Alles bewegt sich, Teil 7: liegender Gegenstand als 3D-Form (ausgestanzt, Würfel oder Modell) statt als Bildchen.</summary>
        public static Visual ForItem(ClientEntity e, GunBook guns)
        {
            var node = new Node3D();
            var v = new Visual(node, true);
            float scale = ItemMeshes.DroppedScale(e.ItemId);
            int copies = e.Count > 16 ? 3 : e.Count > 1 ? 2 : 1;
            for (int i = 0; i < copies; i++)
            {
                // Bei Stapeln weitere Stücke leicht versetzt und gedreht
                var piece = ItemMeshes.Create(e.Item, guns, scale);
                piece.Position = new Vector3(0.07f * i, 0.05f * i, 0.04f * i);
                piece.Rotation = new Vector3(0, 0.5f * i, 0);
                node.AddChild(piece);
                v.Pieces.Add(piece);
            }
            return v;
        }

        /// <summary>Jagd: Pfeil oder Speer. Die Anfangsrichtung steht in Drehung und „Anzahl“ (Neigung).</summary>
        public static Visual ForShot(ClientEntity e)
        {
            var node = new Node3D();
            var v = new Visual(node, false) { IsShot = true, Thorn = e.ItemId == ItemIds.Thorn, Seen = e.Position, Heading = Hunting.Direction(e.Yaw, Hunting.UnpackPitch((ushort)e.Count)) };
            var piece = Selfcraft.Core.Content.Thrown.ThrownItems.IsThrowable(e.ItemId) || e.ItemId == ItemIds.StoneChunk // Wurfgeschosse (Content/Thrown)
                ? ItemMeshes.Create(e.ItemId, 0.5f)
                : new MeshInstance3D { Mesh = ItemMeshes.Projectile(e.ItemId, e.Look), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            node.AddChild(piece);
            v.Pieces.Add(piece);
            return v;
        }

        public void ApplyColor(float brightness, double delta)
        {
            Boat?.SetLight(SkyLight, BlockLight);
            Wagon?.SetLight(SkyLight, BlockLight);
            Cart?.SetLight(SkyLight, BlockLight);
            if (Animal is not null)
            {
                Animal.SetLight(SkyLight / 15f, BlockLight / 15f, HurtTime > 0, delta);
                return;
            }
            if (Fish is not null)
            {
                Fish.SetLight(SkyLight / 15f, BlockLight / 15f, HurtTime > 0, delta);
                return;
            }
            float hurt = HurtTime > 0 ? 0.6f : 0;
            if (Pieces.Count > 0)
            {
                // Licht über den Shader wie bei Blöcken (Tageshelligkeit rechnet er selbst)
                foreach (var piece in Pieces) ItemMeshes.SetLight(piece, SkyLight, BlockLight);
                return;
            }
            foreach (var (mat, _) in Materials) FigureMaterial.SetLight(mat, brightness, hurt);
        }
    }
}

/// <summary>Figuren der Tiere und Monster (<see cref="AnimalRig"/>), der Karren und die Knochen aus Klötzchen. Vorne ist −Z.</summary>
internal static partial class CreatureModels
{
    public static EntityRenderer.Visual Build(EntityKind kind, byte variant = 0, byte breed = 0, byte antlers = Selfcraft.Core.Content.Animals.AntlerGrowth.Full)
    {
        if (AnimalRig.Create(kind, variant, breed, antlers) is { } animal) return new EntityRenderer.Visual(animal.Node, false) { Animal = animal };
        var root = new Node3D();
        return new EntityRenderer.Visual(root, false) { Cart = kind == EntityKind.Cart ? new EntityRenderer.CartRig(root) : null };
    }

    /// <summary>
    /// Kadaver: die Figur des Tiers auf der Seite liegend, Beine starr, Farben dunkler und matter. Ausgenommen ist er dunkelrot.
    /// </summary>
    public static EntityRenderer.Visual BuildCarcass(EntityKind species, byte variant, bool butchered, byte breed = 0, byte antlers = Selfcraft.Core.Content.Animals.AntlerGrowth.Full)
    {
        var lying = new Node3D();
        if (AnimalRig.Create(species, variant, breed, antlers) is not { } rig) return new EntityRenderer.Visual(lying, false); // nur Tiere hinterlassen Kadaver
        rig.Lie(butchered);
        var side = LyingAt(species, rig);
        rig.Node.Rotation = new Vector3(0, 0, MathF.PI / 2);
        rig.Node.Position = new Vector3(side.X, side.Y, 0);
        lying.AddChild(rig.Node);
        return new EntityRenderer.Visual(lying, false) { Animal = rig, Side = side };
    }

    /// <summary>Verschiebung einer liegenden Figur: seitlich, damit ihre Mitte am Standpunkt bleibt, und so hoch, wie ihr Rumpf halb breit ist.</summary>
    public static Vector2 LyingAt(EntityKind species, AnimalRig rig) => new((float)(Creatures.TryGet(species)?.Height ?? 0.6) * 0.45f * rig.Scale, rig.HalfWidth);

    /// <summary>Knochen: Schädel, Wirbelsäule und ein paar Rippen, nach der Größe des Tiers.</summary>
    public static EntityRenderer.Visual BuildBones(EntityKind species, byte breed = 0)
    {
        var root = new Node3D();
        var v = new EntityRenderer.Visual(root, false);
        double height = Creatures.TryGet(species) is null ? 0.6 : Breeds.Def(species, breed).Height;
        float s = Math.Clamp((float)height * 0.9f, 0.45f, 1.3f);
        var bone = new Color(0.88f, 0.85f, 0.76f);
        Box(v, root, new Vector3(0.07f, 0.06f, 0.75f) * s, new Vector3(0, 0.04f * s, 0.05f * s), bone);
        Box(v, root, new Vector3(0.2f, 0.16f, 0.24f) * s, new Vector3(0.02f * s, 0.08f * s, -0.42f * s), bone.Lightened(0.05f));
        Box(v, root, new Vector3(0.06f, 0.04f, 0.06f) * s, new Vector3(-0.05f * s, 0.12f * s, -0.5f * s), new Color(0.2f, 0.18f, 0.16f));
        for (int i = 0; i < 4; i++)
        {
            float z = (-0.18f + i * 0.11f) * s;
            Box(v, root, new Vector3(0.36f, 0.04f, 0.04f) * s, new Vector3(0, 0.03f * s, z), bone.Darkened(0.06f * (i % 2)));
        }
        Box(v, root, new Vector3(0.05f, 0.05f, 0.32f) * s, new Vector3(0.2f * s, 0.03f * s, 0.32f * s), bone.Darkened(0.04f));
        Box(v, root, new Vector3(0.05f, 0.05f, 0.3f) * s, new Vector3(-0.22f * s, 0.03f * s, 0.25f * s), bone.Darkened(0.08f));
        if (species == EntityKind.Cattle) CattleSkull(v, root, s, bone);
        return v;
    }

    private static void Box(EntityRenderer.Visual v, Node3D parent, Vector3 size, Vector3 pos, Color color)
    {
        var mat = FigureMaterial.Create(color, size);
        v.Materials.Add((mat, color));
        parent.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size, Material = mat }, Position = pos });
    }
}

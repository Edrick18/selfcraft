using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Effects;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Players;
using Selfcraft.Core.World;
using Selfcraft.Game.World;
using OutfitRules = Selfcraft.Core.World.Outfit;

namespace Selfcraft.Game.Player;

/// <summary>
/// Andere Spieler als einfache Figuren mit Namensschild und zwei Armen; was sie in Haupt- und Nebenhand halten, hängt als 3D-Form
/// an der Hand (Schritt 3 nach „Alles bewegt sich“), ein Schild außen am Arm oder beim Blocken vor dem Körper. Bewegungen werden
/// weich nachgezogen. Körper und Gegenstände bekommen das Licht an ihrer Stelle, wie Tiere und liegende Gegenstände.
/// </summary>
public partial class RemotePlayers : Node3D
{
    private readonly WorldRenderer _renderer;
    private readonly ChunkMap _world;
    private readonly ArmorBook _builds; // woraus die zusammengebauten Rüstungsstücke bestehen (GameClient.Builds)
    private readonly Dictionary<int, Figure> _figures = new();

    public RemotePlayers(WorldRenderer renderer, ChunkMap world, ArmorBook builds)
    {
        _renderer = renderer;
        _world = world;
        _builds = builds;
    }

    public int Count => _figures.Count;

    private bool _labels = true;

    /// <summary>Die Namensschilder über den Figuren; ohne sie ist die Oberfläche ausgeblendet (F4).</summary>
    public bool ShowLabels
    {
        get => _labels;
        set
        {
            if (_labels == value) return;
            _labels = value;
            foreach (var f in _figures.Values) f.Label.Visible = value;
        }
    }

    /// <summary>Die Figur steht genau dort, wo sie gemeldet ist, ohne nachzugleiten: für den eigenen Körper in der Außenansicht.</summary>
    public bool Exact { get; init; }

    /// <summary>Wie weit die rechte Hand dieses Spielers gerade ausholt (0 bis 1); ohne Angabe holt keine aus.</summary>
    public Func<int, float>? SwingOf { get; set; }

    /// <summary>Wo die Mitspieler gerade gezeigt werden, wohin sie schauen und wie sie heißen (für die Karte).</summary>
    public IEnumerable<(Vec3d At, float Yaw, string Name)> Shown => _figures.Where(p => !_hidden.Contains(p.Key)).Select(p => (p.Value.Current, p.Value.Yaw, p.Value.Label.Text));

    /// <summary>Tageshelligkeit 0..1 (für den Körper; die Gegenstände rechnen sie im Shader).</summary>
    public float Daylight { get; set; } = 1;

    /// <summary>Was die Figur dieses Spielers gerade zeigt (für den Probelauf).</summary>
    public (ushort Main, ushort Off) HeldShown(int id) =>
        _figures.TryGetValue(id, out var f) ? (f.Main.Shown, f.Off.Shown) : ((ushort)0, (ushort)0);

    /// <summary>Ob es dabei glüht oder gehärtet ist (für den Probelauf).</summary>
    public (byte Main, byte Off) HeldLookShown(int id) => _figures.TryGetValue(id, out var f) ? (f.Main.Look, f.Off.Look) : ((byte)0, (byte)0);

    /// <summary>Legt Ort und Stärke der Fackeln und Lampen in den Händen der Mitspieler und ihrer Stirnlampen in die Liste.</summary>
    public void AddHandLights(System.Collections.Generic.List<(Vec3d At, int Level)> into)
    {
        foreach (var (who, f) in _figures)
        {
            if (_hidden.Contains(who)) continue;
            int head = f.Worn.Count > OutfitRules.HeadlampSlot && f.Worn[OutfitRules.HeadlampSlot] == ItemIds.HeadlampLit ? OutfitRules.HeadlampLight : 0;
            head = System.Math.Max(head, f.Main.GunLight);
            if (System.Math.Max(head, System.Math.Max(PlayerController.LightOf(f.Main.Shown), PlayerController.LightOf(f.Off.Shown))) is > 0 and var level) into.Add((f.Current, level));
        }
    }

    /// <summary>Ungefähr wo die rechte Hand dieses Spielers ist (Weltkoordinaten): Dort endet die Leine, die er hält.</summary>
    public Vec3d? HandAt(int id) =>
        _figures.TryGetValue(id, out var f) ? f.Current + new Vec3d(-Math.Sin(f.Yaw) * 0.6 + Math.Cos(f.Yaw) * 0.34, 1.15, -Math.Cos(f.Yaw) * 0.6 - Math.Sin(f.Yaw) * 0.34) : null;

    /// <summary>Wo die Hauptgegenstand-Form gerade ist (Godot-Raum), für den Probelauf.</summary>
    public Vector3? MainItemPosition(int id) =>
        _figures.TryGetValue(id, out var f) && f.Main.Item.Visible ? f.Main.Item.GlobalPosition : null;

    /// <summary>Ein Mitspieler hat einen Schritt getan: Ort seiner Füße, was seine Rüstung dazugibt, wie laut und wie hoch (<see cref="Sounds.Footfall"/>).</summary>
    public event System.Action<Vec3d, (Sound Sound, float Gain), float, float>? Stepped;

    /// <summary>Schneller als das läuft er (Blöcke je Sekunde).</summary>
    private const double Runs = (PlayerBody.WalkSpeed + PlayerBody.SprintSpeed) / 2;

    public void Add(int id, string name, Vec3d pos, float yaw, Appearance look = default)
    {
        Remove(id);
        var f = new Figure(name, look) { Target = pos, Current = pos, Yaw = yaw };
        f.Label.Visible = _labels;
        f.Node.Visible = !_hidden.Contains(id);
        AddChild(f.Node);
        _figures[id] = f;
        Place(f);
    }

    public void Move(int id, Vec3d pos, float yaw)
    {
        if (!_figures.TryGetValue(id, out var f)) return;
        f.Target = pos;
        f.Yaw = yaw;
    }

    /// <summary>
    /// Rüstung und Kleidung an der Figur (Felder wie ArmorRules, 0 = leer); <paramref name="builds"/>: die Nummern der drei
    /// Rüstungsstücke, deren Teile im <see cref="ArmorBook"/> stehen.
    /// </summary>
    public void SetWorn(int id, ushort[] worn, int[] builds)
    {
        if (!_figures.TryGetValue(id, out var f)) return;
        f.Builds = builds;
        Dress(f, worn);
    }

    /// <summary>Die Taschen, die er trägt (PlayerModel.Bags.cs).</summary>
    public void SetBags(int id, ushort[] bags)
    {
        if (!_figures.TryGetValue(id, out var f)) return;
        f.Carry(bags);
        f.LightTimer = 0;
    }

    /// <summary>Für den Probelauf: welche Taschen an seiner Figur zu sehen sind.</summary>
    public IReadOnlyList<ushort> BagsShown(int id) => _figures.TryGetValue(id, out var f) ? f.Carried : [];

    /// <summary>Ein zusammengebautes Stück hat neue Teile: wer es trägt, sieht anders aus.</summary>
    public void RefreshBuild(int handle)
    {
        foreach (var f in _figures.Values)
            if (handle != 0 && Array.IndexOf(f.Builds, handle) >= 0) Dress(f, f.Worn);
    }

    private void Dress(Figure f, IReadOnlyList<ushort> worn)
    {
        var armor = new ItemStack[ArmorRules.ArmorSlots];
        for (int i = 0; i < armor.Length; i++)
            armor[i] = i < worn.Count && worn[i] != 0 ? new ItemStack(worn[i], 1, 0, i < f.Builds.Length ? f.Builds[i] : 0) : ItemStack.Empty;
        var parts = ArmorRules.Parts(armor, _builds);
        f.Wear(worn, parts);
        f.Clink = Sounds.ArmorStep(parts);
        f.LightTimer = 0;
    }

    /// <summary>Was die Figur dieses Spielers trägt (für den Probelauf).</summary>
    public System.Collections.Generic.IReadOnlyList<ushort> WornShown(int id) => _figures.TryGetValue(id, out var f) ? f.Worn : [];

    /// <summary>Die Bauarten der Schusswaffen dieser Welt.</summary>
    public GunBook? Guns { get; set; }

    public void SetHeld(int id, ushort main, ushort off, bool blocking = false) => SetHeld(id, new ItemStack(main, 1), new ItemStack(off, 1), blocking);

    /// <summary>Was die Figur in den Händen hält, samt Bauart und Holzart (<see cref="HeldLook"/>).</summary>
    public void SetHeld(int id, ItemStack main, ItemStack off, bool blocking = false)
    {
        if (!_figures.TryGetValue(id, out var f)) return;
        f.Main.Show(main, Guns);
        f.Off.Show(off, Guns);
        f.Off.Guard = blocking;
        f.LightTimer = 0;
    }

    /// <summary>
    /// Der Server meldet, wie voll das Leben dieses Mitspielers ist (<see cref="HealingOthers.FractionByte"/>: 0 = tot, 255 = voll). Das Spiel merkt es sich je
    /// Figur, damit das Fadenkreuz beim Verarzten nur einen verletzten Mitspieler als Ziel nimmt (<see cref="PickWounded"/>).
    /// </summary>
    public void SetHealth(int id, byte fraction)
    {
        if (_figures.TryGetValue(id, out var f)) f.Health = fraction;
    }

    /// <summary>Wie voll das Leben dieses Mitspielers laut letzter Meldung ist (255 = voll, auch solange nichts gemeldet ist; für den Probelauf).</summary>
    public byte HealthOf(int id) => _figures.TryGetValue(id, out var f) ? f.Health : HealingOthers.FullFraction;

    /// <summary>Hält die Figur dieses Spielers ihren Schild gerade vor sich (für den Probelauf)?</summary>
    public bool GuardShown(int id) => _figures.TryGetValue(id, out var f) && f.Off.Guard && ItemRegistry.Shield(f.Off.Shown) is not null;

    /// <summary>Ist die Figur dieses Spielers hingelegt, und wohin zeigt ihr Kopf (für den Probelauf)?</summary>
    public (bool Lying, int Facing) LyingState(int id) =>
        _figures.TryGetValue(id, out var f) ? (f.Lying, f.LieFacing) : (false, 0);

    /// <summary>Wo die Mitte des liegenden Körpers ist (Godot-Raum), für den Probelauf.</summary>
    public Vector3? BodyCenter(int id) => _figures.TryGetValue(id, out var f) ? f.Body.ToGlobal(new Vector3(0, 0.95f, 0)) : null;

    /// <summary>
    /// Ein Mitspieler legt sich auf seinen Schlafplatz (Kopf in Richtung <paramref name="facing"/>) oder steht auf. Die Figur liegt auf dem Rücken
    /// auf der Liegefläche dieses Schlafplatzes, Arme und Beine gestreckt, nichts in den Händen.
    /// </summary>
    public void SetSleeping(int id, bool sleeping, int facing)
    {
        if (!_figures.TryGetValue(id, out var f)) return;
        f.Lying = sleeping;
        f.LieFacing = facing;
        f.Main.Rest = f.Off.Rest = sleeping;
        if (sleeping)
        {
            f.LieTop = SurfaceUnder(f, Sleeping.Spots[3].Surface / 16f); // ist der Schlafplatz noch nicht geladen, gilt ein mittleres Bett (später genauer)
            f.Current = f.Target; // er springt aufs Bett, statt hinüberzugleiten
        }
        f.LightTimer = 0;
        Place(f);
    }

    public void Remove(int id)
    {
        if (_figures.Remove(id, out var f)) f.Node.QueueFree();
    }

    private readonly HashSet<int> _hidden = new();

    /// <summary>Zuschauer sind nicht zu sehen (Content/Modes), weder als Figur noch auf der Karte, und man hört sie nicht.</summary>
    public void SetHidden(int id, bool hidden)
    {
        if (hidden) _hidden.Add(id);
        else _hidden.Remove(id);
        if (_figures.TryGetValue(id, out var f)) f.Node.Visible = !hidden;
    }

    /// <summary>Für den Probelauf: Ist diese Figur ausgeblendet?</summary>
    public bool IsHidden(int id) => _hidden.Contains(id);

    /// <summary>
    /// Welcher verletzte Mitspieler steht auf dem Blickstrahl (<paramref name="eye"/>, Richtung <paramref name="dir"/>) innerhalb von <paramref name="reach"/> Blöcken?
    /// Gibt seine Kennung und den Abstand bis zum Eintritt in seinen Quader zurück; der nächste gewinnt (<see cref="HealingOthers.Nearest"/>). Wer volles Leben hat
    /// (oder tot ist), zählt nicht und verdeckt auch niemanden hinter sich: dann streckt sich die Hand nicht zu ihm. Gezählt wird dort, wo die Figur gezeigt wird;
    /// der Quader ist etwas großzügig (wie bei Tieren, <see cref="Selfcraft.Core.Client.GameClient.PickCreature"/>), und wer liegt, hat einen langen flachen.
    /// </summary>
    public (int Id, double Distance)? PickWounded(Vec3d eye, Vec3d dir, double reach) => HealingOthers.Nearest(Hits(eye, dir, reach));

    /// <summary>Alle Figuren auf dem Blickstrahl innerhalb von <paramref name="reach"/> Blöcken: Kennung, Abstand bis zum Eintritt in den Quader, gemeldetes Leben.</summary>
    private IEnumerable<(int Id, double Distance, byte Fraction)> Hits(Vec3d eye, Vec3d dir, double reach)
    {
        const double Slack = 0.1;
        foreach (var (id, f) in _figures)
        {
            if (_hidden.Contains(id)) continue;
            double half = Selfcraft.Core.Physics.PlayerBody.HalfWidth + Slack;
            Vec3d lo, hi;
            if (f.Lying)
            {
                // der Körper liegt vom Fußende (LieBack hinter der Mitte des Kopfteils) bis kurz hinter die Mitte, flach auf der Liegefläche
                var (dx, dz) = Facings.Dir(f.LieFacing);
                double x0 = f.Current.X - Figure.LieBack * dx, x1 = f.Current.X + 0.35 * dx;
                double z0 = f.Current.Z - Figure.LieBack * dz, z1 = f.Current.Z + 0.35 * dz;
                double floor = f.Current.Y + f.LieTop;
                lo = new Vec3d(System.Math.Min(x0, x1) - half, floor, System.Math.Min(z0, z1) - half);
                hi = new Vec3d(System.Math.Max(x0, x1) + half, floor + 0.8, System.Math.Max(z0, z1) + half);
            }
            else
            {
                lo = new Vec3d(f.Current.X - half, f.Current.Y, f.Current.Z - half);
                hi = new Vec3d(f.Current.X + half, f.Current.Y + Selfcraft.Core.Physics.PlayerBody.Height + Slack, f.Current.Z + half);
            }
            if (Selfcraft.Core.Client.GameClient.RayBox(eye, dir, lo, hi) is { } d && d <= reach) yield return (id, d, f.Health);
        }
    }

    public override void _Process(double delta)
    {
        foreach (var (id, f) in _figures)
        {
            var before = f.Current;
            bool aboard = PlaceInBoat(id, f, delta) || PlaceInWagon(id, f, delta) || PlaceOnMount(id, f, delta) || PlaceOnChair(id, f, delta) || PlaceOnFloor(id, f, delta) || PlaceInGondola(id, f, delta) || PlaceInBalloon(id, f, delta) || PlaceOnTrolley(f, delta) || PlaceOnSkis(id, f, delta); // RemotePlayers.Boat.cs, RemotePlayers.Wagon.cs, content/Riding.Others.cs, RemotePlayers.Chair.cs
            if (!aboard)
            {
                f.Current = Exact ? f.Target : f.Current + (f.Target - f.Current) * f.Gliding.Step(f.Target, f.Yaw, delta);
                Place(f);
            }
            // Teil 8: Beine im Gang, freie Arme schwingen gegengleich; wer liegt, rührt sich nicht
            double dx = f.Current.X - before.X, dz = f.Current.Z - before.Z;
            double speed = f.Lying || aboard ? 0 : System.Math.Sqrt(dx * dx + dz * dz) / System.Math.Max(delta, 1e-4);
            float leg = aboard ? 0 : f.Lying ? f.Rest() : f.Walk(speed, delta);
            // Ton: man hört die anderen gehen
            double moved = speed * delta;
            f.Stride = moved < 0.001 || moved > 2 ? Sounds.Stride * 0.6 : f.Stride + moved;
            bool runs = speed > Runs;
            if (f.Stride >= (runs ? Sounds.RunStride : Sounds.Stride))
            {
                f.Stride = 0;
                f.Left = !f.Left;
                var (gain, pitch, _) = Sounds.Footfall(false, runs, f.Left);
                if (!_hidden.Contains(id)) Stepped?.Invoke(f.Current, f.Clink, gain, pitch);
            }
            if (!aboard)
            {
                f.Main.Lift(delta, -leg * 0.8f);
                f.Off.Lift(delta, leg * 0.8f);
                HoldPlow(id, f); // RemotePlayers.Plow.cs
                HoldGun(f, delta); // RemotePlayers.Guns.cs
                if (SwingOf?.Invoke(id) is > 0 and var swing) f.Main.Shoulder.Rotation += new Vector3(swing * 1.1f, 0, 0);
                if (Throws?.Invoke(id) == true) f.Main.Shoulder.Rotation = new Vector3(1.25f, 0, 0); // Paket Spans: der Arm am Seil des Wurfhakens
            }

            PlayInstrument(id, f); // RemotePlayers.Music.cs
            PlayGesture(f, delta); // RemotePlayers.Gestures.cs

            // Licht an der Brust, nicht jedes Bild
            f.LightTimer -= delta;
            if (f.LightTimer <= 0)
            {
                f.LightTimer = 0.2;
                if (f.Lying) f.LieTop = SurfaceUnder(f, f.LieTop); // der Schlafplatz kann erst jetzt geladen sein
                var p = (f.Current + new Vec3d(0, 1.2, 0)).ToBlockPos();
                if (_world.IsLoaded(p.X, p.Y, p.Z)) (f.Sky, f.Block) = LightRegion.At(_world, p.X, p.Y, p.Z);
            }
            f.ApplyBrightness(BlockMaterials.FigureLight(f.Sky, f.Block, f.Current.Y + 1.2, Daylight));
        }
        TickRods(delta);
    }

    /// <summary>Höhe der Liegefläche des Schlafplatzes, auf dem die Figur liegt (Blöcke); <paramref name="fallback"/>, solange er nicht geladen ist.</summary>
    private float SurfaceUnder(Figure f, float fallback)
    {
        var at = f.Target.ToBlockPos();
        return Sleeping.Here(_world.GetBlock(at.X, at.Y, at.Z)) is { } spot ? spot.Surface / 16f : fallback;
    }

    private void Place(Figure f)
    {
        if (f.Lying)
        {
            // Auf dem Rücken, den Kopf in Richtung des Kopfendes: die Mitte des Körpers liegt zwischen den beiden Blöcken (der Spieler
            // steht auf dem Kopfteil), die Füße also gut eine Körperlänge dahinter, und der Körper ruht auf der Liegefläche
            var (dx, dz) = Facings.Dir(f.LieFacing);
            f.Node.Position = _renderer.ToLocal(new Vec3d(f.Current.X - Figure.LieBack * dx, f.Current.Y + f.LieTop + Figure.LieLift, f.Current.Z - Figure.LieBack * dz));
            f.Node.Rotation = Vector3.Zero;
            f.Body.Rotation = new Vector3(MathF.PI / 2, MathF.Atan2(dx, dz), 0);
            f.Label.Position = new Vector3((float)(dx * 0.95), 0.9f, (float)(dz * 0.95)); // über der Mitte des Körpers
        }
        else
        {
            f.Node.Position = _renderer.ToLocal(DeckOf?.Invoke(f.Current) ?? f.Current); // Aufzug
            f.Node.Rotation = Vector3.Zero;
            f.Body.Rotation = new Vector3(0, f.Yaw, 0);
            f.Label.Position = new Vector3(0, 2.16f, 0); // über den höchsten Frisuren
        }
    }

    /// <summary>
    /// Ein Arm mit Gelenk an der Schulter; hält er etwas, hebt er sich nach vorn (lokal −Z ist vorn, wie bei der Kamera).
    /// Flache Dinge (Werkzeuge) stehen mit dem Stiel in der Hand und zeigen nach vorn, Blöcke liegen als kleiner Würfel darin.
    /// </summary>
    private sealed partial class Arm
    {
        /// <summary>Winkel nach vorn, wenn der Arm etwas hält (Rad).</summary>
        private readonly float _raised;
        private float _angle;

        public Arm(Node3D shoulder, float raised)
        {
            _raised = raised;
            Shoulder = shoulder;
            Item = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false };
            Shoulder.AddChild(Item);
        }

        public Node3D Shoulder { get; }
        public MeshInstance3D Item { get; }
        public ushort Shown { get; private set; }

        /// <summary>Glühend, abgeschreckt oder gehärtet (<see cref="Hardening.Look"/>).</summary>
        public byte Look { get; private set; }

        /// <summary>Wer schläft, hält nichts und lässt die Arme hängen.</summary>
        public bool Rest
        {
            get => _rest;
            set
            {
                _rest = value;
                Item.Visible = Shown != 0 && !Away;
                ShowRod();
            }
        }

        private bool _rest;
        private float _guard;

        /// <summary>Blockt die Figur gerade mit dem Schild in diesem Arm?</summary>
        public bool Guard { get; set; }

        private bool HoldsShield => Shown != 0 && ItemRegistry.Shield(Shown) is not null;

        /// <summary>Um so viel trägt, was am Arm sitzt, auf (Ärmel, Panzer).</summary>
        public float Bulk { get; set; }

        public void Show(ItemStack s, GunBook? guns)
        {
            Shown = !s.IsEmpty && ItemRegistry.Exists(s.Id) ? s.Id : (ushort)0;
            Look = Hardening.Look(s);
            Item.Visible = Shown != 0 && !Away;
            ShowRod(); // RemotePlayers.Angling.cs
            ShowGun(s, guns); // RemotePlayers.Guns.cs
            if (Shown == 0 || Gun is not null) return;
            Item.Mesh = ItemMeshes.Get(s, guns);
            if (HoldsShield) { PlaceShield(); return; }
            bool flat = Selfcraft.Core.Meshing.Models.LookOf(Shown) == Selfcraft.Core.Meshing.ItemLook.Flat;
            // Im Rahmen der Schulter hängt der Arm nach −Y, vorn ist −Z, die Hand sitzt bei Hand.
            // Bild der flachen Dinge: x nach rechts, y nach oben (−0,5..0,5); es steht in der Ebene der Körperseite (Normale ±X).
            Basis basis;
            Vector3 grip;
            float scale;
            float c = MathF.Cos(_raised), sn = MathF.Sin(_raised);
            if (flat && ItemRegistry.Tool(Shown) is not null)
            {
                // Werkzeug: Stiel unten links im Bild, Kopf oben rechts; die Diagonale zeigt aus der Hand nach vorn
                var forward = new Vector3(0, 0, -1);
                var up = new Vector3(0, 1, 0);
                // Elektrowerkzeuge liegen waagerecht in der Welt, nicht quer zum gehobenen Arm
                if (Selfcraft.Core.Effects.Motion.Level(ItemRegistry.Tool(Shown)!)) (forward, up) = (new Vector3(0, -sn, -c), new Vector3(0, c, -sn));
                // Bild-x + Bild-y (Stiel → Kopf) zeigt nach vorn, Bild-y − Bild-x nach oben
                basis = new Basis((forward - up) / Mathf.Sqrt2, (forward + up) / Mathf.Sqrt2, forward.Cross(up));
                // Griffpunkt der Werkzeugform (im Bild unten links); den Bogen hält man in der Mitte
                float at = ItemRegistry.Tool(Shown)!.Kind == ToolKind.Bow ? 0 : Selfcraft.Core.Meshing.Models.ToolGrip / 16f;
                grip = new Basis(Vector3.Back, Mathf.DegToRad(Selfcraft.Core.Meshing.Models.ToolTurn)) * new Vector3(0, at, 0);
                scale = 0.6f;
            }
            else if (Shown is Selfcraft.Core.World.BlockIds.Torch or Selfcraft.Core.World.BlockIds.TorchUnlit)
            {
                // Fackel aufrecht in der Faust, am unteren Teil des Stiels gefasst
                var worldUp = new Vector3(0, c, -sn);
                var forward = new Vector3(0, -sn, -c);
                basis = new Basis(forward, worldUp, new Vector3(1, 0, 0));
                scale = 0.55f;
                var box = Item.Mesh.GetAabb();
                grip = new Vector3(0, box.Position.Y + box.Size.Y * 0.2f, 0);
            }
            else if (flat)
            {
                // anderes Flaches (Stock, Feder): aufrecht in der Welt, unteres Ende in der Hand
                var worldUp = new Vector3(0, c, -sn);
                var x = new Vector3(0, -sn, -c);
                basis = new Basis(x, worldUp, new Vector3(1, 0, 0));
                grip = new Vector3(0, -0.3f, 0);
                scale = 0.5f;
            }
            else if (Selfcraft.Core.World.Lamps.Is(Shown) || Selfcraft.Core.Content.LateIds.StandsOnHand(Shown) || Selfcraft.Core.Content.VariantIds.StandsOnHand(Shown) || Selfcraft.Core.Content.HouseIds.Is(Shown) || Selfcraft.Core.World.TorchHolders.Is(Shown) || Selfcraft.Core.World.Gates.Is(Shown) || Selfcraft.Core.World.BigGates.Is(Shown) || Selfcraft.Core.World.Fences.Is(Shown) || Selfcraft.Core.World.Graves.Is(Shown) || Selfcraft.Core.World.Glazing.IsThin(Shown) || Selfcraft.Core.World.Decor.HasBody(Shown) || Selfcraft.Core.World.Shelves.Is(Shown) || Selfcraft.Core.World.Rails.Is(Shown))
            {
                // Lampen, Fackelhalter, Falltüren, Tore, Zäune, Fenster, Schmuck, Ablagen und Gleise aufrecht auf der Hand, etwas davor: mittig in der Hand steckten die schmalen Formen darin
                var worldUp = new Vector3(0, c, -sn);
                var forward = new Vector3(0, -sn, -c);
                basis = new Basis(forward, worldUp, new Vector3(1, 0, 0));
                scale = 0.32f;
                grip = new Vector3(0, Item.Mesh.GetAabb().Position.Y, 0) - new Vector3(0.04f, 0.07f, 0) / scale;
            }
            else
            {
                // Block: kleiner Würfel, etwas gedreht, Mitte in der Hand
                basis = new Basis(new Vector3(0, 1, 0), Mathf.DegToRad(30));
                grip = Vector3.Zero;
                scale = 0.26f;
            }
            Item.Transform = new Transform3D(basis.Scaled(new Vector3(scale, scale, scale)), Hand - basis * (grip * scale));
        }

        /// <summary>Wo die Hand im Rahmen der Schulter sitzt (Ende des Arms, etwas nach vorn).</summary>
        private static readonly Vector3 Hand = new(0, -0.7f, -0.06f);

        /// <summary>Den Arm weich heben oder senken; ohne Gegenstand schwingt er mit dem Gang (<paramref name="sway"/>).</summary>
        public void Lift(double delta, float sway = 0)
        {
            _guard = Mathf.MoveToward(_guard, Guard && HoldsShield && !_rest ? 1f : 0f, (float)delta * 7);
            float target = _rest ? 0 : HoldsShield ? Mathf.Lerp(0.15f + sway * 0.3f, 0.9f, _guard) : Shown != 0 ? _raised + RodRaise : Leads > 0 ? 0.62f + sway * 0.25f : sway;
            Leads -= delta;
            _angle += (target - _angle) * (float)System.Math.Min(1, delta * 8);
            Shoulder.Rotation = new Vector3(_angle, 0, 0);
            if (HoldsShield) PlaceShield();
        }

        /// <summary>
        /// Der Schild hängt im Rahmen des Körpers, nicht schief am Arm: in Ruhe außen an der Seite, die Vorderseite (+Z im Netz) nach
        /// außen, beim Blocken vor der Brust nach vorn.
        /// </summary>
        private void PlaceShield()
        {
            float side = Shoulder.Position.X < 0 ? -1 : 1;
            float up = Mathf.SmoothStep(0, 1, _guard);
            // außen am Arm: bei schlanker Statur sitzen die Schultern enger
            var at = new Vector3(side * (MathF.Abs(Shoulder.Position.X) + 0.145f + Bulk), 0.84f, -0.1f).Lerp(new Vector3(side * 0.13f, 1.14f, -0.6f), up);
            var turn = new Basis(Vector3.Up, side * Mathf.Lerp(MathF.PI / 2, MathF.PI, up));
            const float size = 0.85f;
            Item.Transform = Shoulder.Transform.AffineInverse() * new Transform3D(turn.Scaled(new Vector3(size, size, size)), at);
        }

        public void SetBrightness(float brightness)
        {
            if (Item.Visible) ItemMeshes.SetHeldLight(Item, brightness);
        }
    }

    private sealed partial class Figure
    {
        private readonly PlayerModel _model;
        private double _phase;
        public double Stride;
        public bool Left;

        /// <summary>So weit liegen die Füße hinter der Mitte des Kopfteils (Blöcke), und so weit hebt sich der Körper über die Liegefläche.</summary>
        public const double LieBack = 1.45, LieLift = 0.17;

        public Figure(string name, Appearance look)
        {
            // Die Figur selbst baut PlayerModel; sie hängt an einem eigenen Gelenk, damit sie sich hinlegen kann, das Namensschild bleibt oben.
            Node = new Node3D();
            _model = new PlayerModel(look);
            Body = _model;
            Node.AddChild(Body);
            Main = new Arm(_model.ShoulderRight, 0.75f);   // rechts (lokal +X)
            Off = new Arm(_model.ShoulderLeft, 0.45f);     // links
            Label = new Label3D
            {
                Layers = PlayerController.NameTags,
                Text = name,
                AutoTranslateMode = Godot.Node.AutoTranslateModeEnum.Disabled,
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                Position = new Vector3(0, 2.16f, 0),
                PixelSize = 0.01f,
                FontSize = 32,
                OutlineSize = 8,
            };
            Node.AddChild(Label);
        }

        public Node3D Node { get; }

        /// <summary>Der Körper mit Armen und Beinen: dreht sich mit dem Blick und legt sich zum Schlafen auf den Rücken.</summary>
        public Node3D Body { get; }
        public Label3D Label { get; }
        public Arm Main { get; }
        public Arm Off { get; }

        /// <summary>Liegt die Figur auf einem Schlafplatz, wohin der Kopf zeigt (Richtung 0 bis 3) und wie hoch die Liegefläche ist (Blöcke).</summary>
        public bool Lying { get; set; }
        public int LieFacing { get; set; }
        public float LieTop { get; set; }

        /// <summary>Wie voll das Leben ist laut letzter Meldung des Servers (255 = voll, 0 = tot); solange nichts gemeldet ist, gilt er als gesund.</summary>
        public byte Health { get; set; } = HealingOthers.FullFraction;

        public Vec3d Target { get; set; }
        public Vec3d Current { get; set; }
        /// <summary>Führt <see cref="Current"/> den Meldungen über <see cref="Target"/> nach.</summary>
        public Gliding Gliding { get; } = new(0.05);
        public float Yaw { get; set; }
        public double LightTimer { get; set; }
        public int Sky { get; set; } = 15;
        public int Block { get; set; }

        /// <summary>Die Nummern der getragenen Rüstungsstücke (0 = keines).</summary>
        public int[] Builds { get; set; } = [];

        /// <summary>Was die Rüstung zu jedem Schritt dazugibt.</summary>
        public (Sound Sound, float Gain) Clink { get; set; }

        public void Wear(IReadOnlyList<ushort> worn, IReadOnlyList<ItemStack> parts)
        {
            _model.SetWorn(worn, parts);
            Main.Bulk = Off.Bulk = _model.ArmBulk;
        }
        public System.Collections.Generic.IReadOnlyList<ushort> Worn => _model.Worn;
        public void Carry(IReadOnlyList<ushort> bags) => _model.SetBags(bags);
        public IReadOnlyList<ushort> Carried => _model.BagsShown;

        public void ApplyBrightness(float brightness)
        {
            _model.SetBrightness(_brightness = brightness);
            Main.SetBrightness(brightness);
            Off.SetBrightness(brightness);
        }

        /// <summary>Sitzt in einem Boot (RemotePlayers.Boat.cs).</summary>
        public bool Aboard { get; set; }
        public bool OnWagon { get; set; } // RemotePlayers.Wagon.cs

        /// <summary>Der Sitz des Möbels unter der Figur (RemotePlayers.Chair.cs).</summary>
        public SeatDef? Chair { get; set; }

        public void Sit(SeatDef seat, bool handsFree) => _model.PoseChair(seat, handsFree);
        public void SitInTub(SeatDef seat, bool handsFree) => _model.PoseTub(seat, handsFree);
        public void SitOnGround(bool handsFree) => _model.PoseFloor(handsFree);
        public void Sit(BoatDrive drive, bool driver, float stroke, float rudder) => _model.PoseSeat(drive, driver, stroke, rudder);
        public void SitInCrow(float turn) => _model.PoseCrow(turn);

        /// <summary>Beide Hände am Pflug (RemotePlayers.Plow.cs).</summary>
        public bool Plowing { get; set; }

        public void Grasp(Vector3 right, Vector3 left) => _model.Grasp(right, left);
        public void LetGo() => _model.LetGo();

        /// <summary>Liegen: die Beine gestreckt, keine Schritte; gibt den Beinwinkel 0 zurück.</summary>
        public float Rest()
        {
            _model.SetLegs(0);
            _model.CarryBags(false);
            return 0;
        }

        /// <summary>Beine im Gang schwingen lassen; gibt den Beinwinkel zurück (die Arme schwingen gegengleich).</summary>
        public float Walk(double speed, double delta)
        {
            var pose = Motion.Creature(_phase += delta * (4 + speed * 2.2), System.Math.Min(1, speed / 3), 0, 0);
            _model.SetLegs(pose.Leg);
            Node.Position += new Vector3(0, pose.Bob * 0.6f + _model.GearRise, 0);
            return pose.Leg;
        }
    }
}

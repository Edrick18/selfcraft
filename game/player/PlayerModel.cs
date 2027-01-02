using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Players;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Player;

/// <summary>
/// Die Spielerfigur nach ihrem <see cref="Appearance"/> und dem, was sie trägt (<see cref="SetWorn"/>): Füße im Ursprung, Blick nach −Z,
/// gut 1,85 Blöcke hoch. Arme und Beine hängen
/// an Gelenken, die Unterschenkel an Kniegelenken. Die Form steht in <see cref="PlayerShapes"/>. Mitspieler, die Vorschau im Hauptmenü
/// und die eigene Hand nutzen dieselbe Figur bzw. dieselben Farben.
/// Die Hand sitzt 0,7 Blöcke unter dem Schultergelenk und 0,06 davor; dort hängt, was die Figur hält.
/// </summary>
public sealed partial class PlayerModel : Node3D
{
    private readonly Dictionary<(Vector3 Size, Color Color, float Grain, FigurePattern Pattern, RoundShape? Shape), Mesh> _boxes = new();
    private readonly List<ShaderMaterial> _materials = new();
    private readonly List<Node> _meshes = new();
    private readonly Node3D[] _bones = new Node3D[Enum.GetValues<Bone>().Length];
    private float _brightness = 1;

    private readonly bool _mannequin; // nur die Rüstung, ohne Körper: auf dem Rüstungsständer

    /// <param name="mannequin">Nur die Teile der Rüstung zeigen (Rüstungsständer), in denselben Formen wie an der Figur.</param>
    public PlayerModel(Appearance look, bool mannequin = false)
    {
        _mannequin = mannequin;
        AddChild(_trunk);
        _bones[(int)Bone.Body] = _trunk;
        ShoulderRight = Joint(Bone.ShoulderRight, _trunk); // rechts ist lokal +X
        ShoulderLeft = Joint(Bone.ShoulderLeft, _trunk);
        HangElbows();
        Joint(Bone.KneeRight, Joint(Bone.HipRight, this));
        Joint(Bone.KneeLeft, Joint(Bone.HipLeft, this));
        HangAnkles(); // PlayerModel.Travel.cs
        Joint(Bone.SkirtRight, this); // Rockbahnen des Kittels
        Joint(Bone.SkirtLeft, this);
        Joint(Bone.CloakRight, this);
        Joint(Bone.CloakLeft, this);
        Joint(Bone.CloakSeat, this); // der Umhang unter der Hüfte, nur im Stehen und Gehen
        Apply(look);
    }

    public Appearance Look { get; private set; }

    private ushort[] _worn = new ushort[Selfcraft.Core.Items.ArmorRules.Slots];
    private System.Collections.Generic.List<Selfcraft.Core.Items.ItemStack> _parts = []; // Teile der Rüstung (Rüstungs-Baukasten)

    /// <summary>Getragene Rüstung und Kleidung, je Feld aus ArmorRules die Kennung (0 = leer).</summary>
    public System.Collections.Generic.IReadOnlyList<ushort> Worn => _worn;

    /// <summary>Rüstung und Kleidung anziehen; baut die Figur nur bei einer Änderung neu.</summary>
    /// <param name="parts">
    /// Rüstungs-Baukasten: alle Teile der getragenen Rüstung (<see cref="Selfcraft.Core.Items.ArmorRules.Parts"/>); die Rüstung wird
    /// nach ihnen gezeichnet. Ohne Angabe gelten nur frühere Metallrüstungen in <paramref name="worn"/> (als voller Satz).
    /// </param>
    public void SetWorn(System.Collections.Generic.IReadOnlyList<ushort> worn, System.Collections.Generic.IReadOnlyList<Selfcraft.Core.Items.ItemStack>? parts = null)
    {
        parts ??= Selfcraft.Core.Items.ArmorRules.Parts(
            [.. System.Linq.Enumerable.Select(worn, id => id == 0 ? Selfcraft.Core.Items.ItemStack.Empty : new Selfcraft.Core.Items.ItemStack(id, 1))], null);
        bool same = _parts.Count == parts.Count;
        for (int i = 0; same && i < parts.Count; i++) same = _parts[i].Id == parts[i].Id;
        for (int i = 0; i < _worn.Length; i++) same &= _worn[i] == (i < worn.Count ? worn[i] : (ushort)0);
        if (same) return;
        _parts = [.. parts];
        for (int i = 0; i < _worn.Length; i++) _worn[i] = i < worn.Count ? worn[i] : (ushort)0;
        Apply(Look);
    }

    public Node3D ShoulderRight { get; }
    public Node3D ShoulderLeft { get; }

    /// <summary>Aus wie vielen Klötzchen die Figur gerade besteht.</summary>
    public int PieceCount => _meshes.Count;

    /// <summary>Um wie viel Kleidung und Rüstung den Arm breiter machen: so weit rückt ein Schild nach außen.</summary>
    public float ArmBulk { get; private set; }

    /// <summary>Farbe eines Farb-Merkmals als Godot-Farbe.</summary>
    public static Color ColorOf(Appearance look, Feature feature) => PlayerShapes.ColorOf(look, feature);

    /// <summary>Alle Teile neu bauen; die Gelenke bleiben (und mit ihnen, was an ihnen hängt), rücken aber nach der Statur.</summary>
    public void Apply(Appearance look)
    {
        Look = look;
        foreach (var mesh in _meshes)
        {
            mesh.GetParent().RemoveChild(mesh);
            mesh.QueueFree();
        }
        _meshes.Clear();
        _materials.Clear();
        _boxes.Clear();
        _jointed = GearOn != 0; // Ski oder Kufen: PlayerModel.Travel.cs

        for (int i = 1; i < _bones.Length; i++) _bones[i].Position = PlayerShapes.JointAt((Bone)i, look.Build);
        float bare = PlayerShapes.ArmHalf(look.Build), bulk = 0;
        var shape = _mannequin ? PlayerShapes.Mannequin(look.Build, _parts, _worn) : PlayerShapes.Build(look, _worn, _parts);
        foreach (var part in shape)
        {
            if (part.Bone == Bone.ShoulderRight) bulk = MathF.Max(bulk, MathF.Max(-part.Min.X, part.Max.X) - bare);
            Place(part);
        }
        ArmBulk = bulk;
        HangBags(shape); // PlayerModel.Bags.cs
        HangGear();
        ShowHalo();
    }

    /// <summary>Beine im Gang: die Hüften gegengleich um <paramref name="angle"/> (Bogenmaß), die Knie beugen mit.</summary>
    public void SetLegs(float angle)
    {
        Unseat();
        CarryBags(true);
        Swing(Bone.HipLeft, Bone.KneeLeft, Bone.SkirtLeft, angle);
        Swing(Bone.HipRight, Bone.KneeRight, Bone.SkirtRight, -angle);
        WalkCloak(angle);
        LevelFeet(); // PlayerModel.Travel.cs
    }

    public void SetBrightness(float brightness)
    {
        _brightness = brightness;
        foreach (var mat in _materials) FigureMaterial.SetLight(mat, brightness);
        foreach (var bag in _hung) ItemMeshes.SetHeldLight(bag, brightness);
        LightGear();
    }

    private void Swing(Bone hip, Bone knee, Bone skirt, float angle)
    {
        _bones[(int)hip].Rotation = new Vector3(angle, 0, 0);
        _bones[(int)knee].Rotation = new Vector3(PlayerShapes.KneeBend(angle), 0, 0);
        _bones[(int)skirt].Rotation = new Vector3(angle * PlayerShapes.SkirtSwing, 0, 0);
    }

    private Node3D Joint(Bone bone, Node3D parent)
    {
        var joint = new Node3D();
        parent.AddChild(joint);
        _bones[(int)bone] = joint;
        return joint;
    }

    private void Piece(Cuboid part, Node3D bone)
    {
        // auf Zehntelmillimeter gerundet: Plättchen gleicher Größe teilen sich so Netz und Stoff (und damit einen Zeichenaufruf)
        var size = (part.Max - part.Min).Snapped(Vector3.One * 0.0001f);
        var key = (size, part.Color, part.Grain, part.Pattern, part.Shape);
        if (!_boxes.TryGetValue(key, out var box))
        {
            var mat = FigureMaterial.Create(part.Color, size, part.Grain, part.Pattern);
            if (part.Pattern != FigurePattern.Glow) // die Linse der Stirnlampe leuchtet selbst, auch im Dunkeln
            {
                FigureMaterial.SetLight(mat, _brightness);
                _materials.Add(mat);
            }
            if (part.Shape is { } shape)
            {
                var round = shape.Mesh(size);
                round.SurfaceSetMaterial(0, mat);
                box = round;
            }
            else box = new BoxMesh { Size = size, Material = mat };
            _boxes[key] = box;
        }
        var mesh = new MeshInstance3D { Mesh = box, Position = (part.Min + part.Max) / 2 };
        // Kleinkram (Gesicht, Knöpfe) wirft keinen eigenen Schatten
        if (MathF.Max(size.X, MathF.Max(size.Y, size.Z)) < 0.13f) mesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        bone.AddChild(mesh);
        _meshes.Add(mesh);
    }
}

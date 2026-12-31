using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;

namespace Selfcraft.Game.World;

// Was ein Reittier vorn in seinen Haltern und hinten als Bettrolle trägt (Content/Animals/Holders.cs)
internal sealed partial class AnimalRig
{
    private static readonly Dictionary<(EntityKind, byte, AnimalFigures.HolderLoad, AnimalFigures.HolderLoad), AnimalMeshes.Entry> HolderMeshes = new();
    private static readonly Dictionary<(EntityKind, byte, ushort), AnimalMeshes.Entry> BedrollMeshes = new();

    private (ItemStack Right, ItemStack Left, ushort Bedroll) _gear;
    private readonly List<MeshInstance3D> _gearNodes = new(); // Gurte und Rolle, sie leuchten mit dem Tier
    private readonly List<MeshInstance3D> _hung = new();
    private BoneAttachment3D? _hooks;

    /// <summary>Was gerade zu sehen ist (Probelauf).</summary>
    public (ItemStack Right, ItemStack Left, ushort Bedroll) Gear => _gear;

    public void Carry((ItemStack Right, ItemStack Left, ushort Bedroll) gear, GunBook? guns)
    {
        if (gear == _gear) return;
        _gear = gear;
        foreach (var node in _gearNodes) node.QueueFree();
        foreach (var node in _hung) node.QueueFree();
        _gearNodes.Clear();
        _hung.Clear();
        if (gear.Bedroll != 0)
        {
            var key = (_who.Kind, _who.Variant, gear.Bedroll);
            if (!BedrollMeshes.TryGetValue(key, out var roll)) BedrollMeshes[key] = roll = AnimalMeshes.Build(AnimalFigures.BedrollFor(_who.Kind, _who.Variant, gear.Bedroll));
            _gearNodes.Add(Dress(roll));
        }
        static AnimalFigures.HolderLoad Load(ItemStack s) => s.IsEmpty ? AnimalFigures.HolderLoad.None : Holders.IsPot(s.Id) ? AnimalFigures.HolderLoad.Pot : AnimalFigures.HolderLoad.Tool;
        var (right, left) = (Load(gear.Right), Load(gear.Left));
        if (right == AnimalFigures.HolderLoad.None && left == AnimalFigures.HolderLoad.None) return;
        var belt = (_who.Kind, _who.Variant, right, left);
        if (!HolderMeshes.TryGetValue(belt, out var straps)) HolderMeshes[belt] = straps = AnimalMeshes.Build(AnimalFigures.HolderFor(_who.Kind, _who.Variant, right, left));
        _gearNodes.Add(Dress(straps));
        if (_hooks is null) _skeleton.AddChild(_hooks = new BoneAttachment3D { BoneName = nameof(Joint.Body) });
        if (!gear.Right.IsEmpty) Hang(gear.Right, 1, guns);
        if (!gear.Left.IsEmpty) Hang(gear.Left, -1, guns);
    }

    private void Hang(ItemStack s, int side, GunBook? guns)
    {
        var (spot, _) = AnimalFigures.HolderSpot(_who.Kind, _who.Variant);
        var at = AnimalMeshes.ToGodot(spot with { X = spot.X * side });
        var mesh = ItemMeshes.Get(s, guns);
        var box = mesh.GetAabb();
        Basis basis;
        Vector3 grip;
        float scale;
        if (Holders.IsPot(s.Id))
        {
            (basis, scale) = (Basis.Identity, 0.34f);
            grip = new Vector3(box.GetCenter().X, box.End.Y, box.GetCenter().Z);
            at += new Vector3(side * 0.075f, 0.03f, 0);
        }
        else
        {
            // der Stiel steht schräg, das obere Ende nach vorn; Klingen stecken mit der Spitze nach unten
            var up = new Vector3(0, MathF.Cos(AnimalFigures.HolderLean), -MathF.Sin(AnimalFigures.HolderLean));
            if (ItemRegistry.Tool(s.Id) is { Kind: ToolKind.Sword or ToolKind.Knife or ToolKind.Saw }) up = -up;
            var across = new Vector3(side, 0, 0).Cross(up);
            if (Models.LookOf(s.Id) == ItemLook.Flat && !GunState.Has(s.Id))
            {
                // Bild der Werkzeuge: Stiel unten links, Kopf oben rechts
                basis = new Basis((up - across) / Mathf.Sqrt2, (up + across) / Mathf.Sqrt2, ((up - across) / Mathf.Sqrt2).Cross((up + across) / Mathf.Sqrt2));
                scale = 0.6f;
            }
            else
            {
                // sonst: die längste Seite des Körpers wird der Stiel, die dünnste zeigt zum Tier
                var size = box.Size;
                int far = size.X >= size.Y && size.X >= size.Z ? 0 : size.Y >= size.Z ? 1 : 2, thin = far == 0 ? size.Y < size.Z ? 1 : 2 : far == 1 ? size.X < size.Z ? 0 : 2 : size.X < size.Y ? 0 : 1;
                var axes = new Vector3[3];
                axes[far] = up;
                axes[thin] = new Vector3(side, 0, 0);
                int rest = 3 - far - thin;
                axes[rest] = axes[(rest + 1) % 3].Cross(axes[(rest + 2) % 3]);
                basis = new Basis(axes[0], axes[1], axes[2]);
                scale = Math.Min(0.6f, 0.95f / Math.Max(0.01f, size[far]));
            }
            grip = box.GetCenter();
        }
        var node = new MeshInstance3D { Mesh = mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        node.Transform = new Transform3D(basis.Scaled(new Vector3(scale, scale, scale)), at - BodyPivot - basis * (grip * scale));
        node.Put("item_light", _light);
        _hooks!.AddChild(node);
        _hung.Add(node);
    }

    private void LightGear()
    {
        foreach (var node in _gearNodes) node.Put("item_light", _light);
        foreach (var node in _hung) node.Put("item_light", _light);
    }
}

using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Eine Sämaschine oder Mähmaschine im Bild, hinter dem Rind oder am Seil der Feldwinde: der Rahmen, dazu alles, was sich bewegt. Räder, Säwalzen und Haspel drehen sich
/// nach dem Weg, das Messer gleitet hin und her, Säschare und Kette heben sich unterwegs; im Kasten liegt das Saatgut, auf dem Tisch liegen die Garben. Der Ursprung ist am
/// Boden unter der Schar, vorn −Z (Models.Fields.cs).
/// </summary>
public partial class FieldGear : Node3D
{
    private readonly bool _drill;
    private readonly MeshInstance3D _body, _wheels, _tools, _reel, _load;
    private (ushort Item, int Level) _shown;
    private float _reelTurn;
    private double _way = double.NaN;
    private static readonly Dictionary<(ushort Item, int Level), ArrayMesh> Loads = new();
    private static readonly Dictionary<string, ArrayMesh> Meshes = new();

    public FieldGear(ushort implement, bool rope = false)
    {
        _drill = implement == FieldItems.Drill;
        AddChild(_body = _drill ? Part("drill", () => Models.DrillBody) : Part(rope ? "reaper_rope" : "reaper_body", () => Models.ReaperBody(rope)));
        AddChild(_wheels = _drill ? Part("drill_wheels", () => Models.DrillWheels) : Part("reaper_wheels", () => Models.ReaperWheels));
        AddChild(_tools = _drill ? Part("drill_tools", () => Models.DrillTools) : Part("reaper_knife", () => Models.ReaperKnife));
        AddChild(_reel = _drill ? new MeshInstance3D() : Part("reel", () => Models.ReaperReel));
        AddChild(_load = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
    }

    /// <summary>Für den Probelauf: Winkel der Haspel (Bogenmaß) und was gerade auf der Maschine liegt.</summary>
    public float ReelTurn => _reelTurn;
    public (ushort Item, int Level) Shown => _shown;

    /// <summary><paramref name="way"/>: gefahrene Blöcke (rückwärts weniger), <paramref name="lift"/>: 0 arbeitet, 1 ausgehoben.</summary>
    public void Step(double way, float lift, ItemStack load, int sky, int block)
    {
        double moved = double.IsNaN(_way) ? 0 : way - _way;
        _way = way;
        float up = _drill ? Models.DrillWheelUp : Models.ReaperWheelUp, back = _drill ? Models.DrillWheelBack : Models.ReaperWheelBack;
        _wheels.Transform = new Transform3D(new Basis(Vector3.Right, (float)(-way * 16 / up % Math.Tau)), new Vector3(0, up, back) / 16);
        if (_drill) _tools.Position = new Vector3(0, lift * Models.FieldToolLift / 16, 0);
        else
        {
            // Die Haspel legt die Halme über das Messer auf den Tisch, etwas schneller als die Fahrt; ausgehoben oder rückwärts steht sie
            if (lift < 0.5f && moved > 0) _reelTurn = (_reelTurn + (float)moved * 16 / Models.ReelRadius * 1.25f) % MathF.Tau;
            _reel.Transform = new Transform3D(new Basis(Vector3.Right, -_reelTurn), new Vector3(0, Models.ReelUp, -Models.ReelAhead) / 16);
            _tools.Position = new Vector3(Models.KnifeStroke / 16 * MathF.Sin(_reelTurn * 7), 0, 0);
        }
        int level = load.IsEmpty ? 0 : _drill ? Math.Clamp(1 + load.Count * 4 / FieldMachines.SeedBox, 1, 4) : Math.Min(load.Count, FieldMachines.TableSheaves);
        var now = level == 0 ? default : (load.Id, level);
        if (now != _shown)
        {
            _shown = now;
            _load.Mesh = level == 0 ? null : LoadMesh(load.Id, level);
        }
        foreach (var part in (MeshInstance3D[])[_body, _wheels, _tools, _reel, _load])
            if (part.Mesh is not null) ItemMeshes.SetLight(part, sky, block);
    }

    private ArrayMesh LoadMesh(ushort item, int level)
    {
        if (Loads.TryGetValue((item, level), out var mesh)) return mesh;
        return Loads[(item, level)] = Build(_drill ? Models.DrillSeeds(level, item) : Models.ReaperSheaves(Math.Max(0, FieldItems.IndexOf(item)), level));
    }

    private static MeshInstance3D Part(string key, Func<IReadOnlyList<ModelBox>> boxes)
    {
        if (!Meshes.TryGetValue(key, out var mesh)) Meshes[key] = mesh = Build(boxes());
        return new MeshInstance3D { Mesh = mesh };
    }

    private static ArrayMesh Build(IReadOnlyList<ModelBox> boxes)
    {
        var m = new MeshData();
        Models.Emit(m, boxes, 0, 0, 0, 1, 0);
        var mesh = new ArrayMesh();
        BlockMaterials.AddSurfaces(mesh, m);
        return mesh;
    }
}

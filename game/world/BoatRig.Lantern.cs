using Godot;
using Selfcraft.Core.Meshing;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>Die Laterne vorn am Mast des Segelboots, in ihrem Metall, mit ihrem Futter und in ihrer Größe.</summary>
public sealed partial class BoatRig
{
    private MeshInstance3D? _lantern;
    private ushort _lanternItem;
    private (int Sky, int Block) _lanternLight = (-1, -1);

    /// <summary>Die Laterne, die der Server für dieses Boot genannt hat; 0: keine.</summary>
    public void ShowLantern(ushort item)
    {
        if (item != _lanternItem)
        {
            _lanternItem = item;
            _lantern?.QueueFree();
            _lantern = null;
            if (item != 0)
            {
                var data = new MeshData();
                Models.Emit(data, Models.LanternOnMast(item), 0, 0, 0, 1, 0);
                _body.AddChild(_lantern = new MeshInstance3D { Mesh = BlockMaterials.BoatMesh(data) });
                _lanternLight = (-1, -1);
            }
        }
        if (_lantern is null || _lanternLight == (_sky, _block)) return;
        _lanternLight = (_sky, _block);
        ItemMeshes.SetLight(_lantern, _sky, _block);
    }
}

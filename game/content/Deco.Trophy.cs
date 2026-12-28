using Godot;
using Selfcraft.Core.Meshing;
using Selfcraft.Game.World;

// Die Spielseite von Bauen und Deko, Teil „Trophy“: die Galionsfigur am Bug des Segelboots.

namespace Selfcraft.Game
{
    public sealed partial class BoatRig
    {
        private MeshInstance3D? _figurehead;
        private ushort _figureItem;
        private (int Sky, int Block) _figureLight = (-1, -1);

        /// <summary>Die Figur, die der Server für dieses Boot genannt hat; 0: keine.</summary>
        public void ShowFigurehead(ushort item)
        {
            if (item != _figureItem)
            {
                _figureItem = item;
                _figurehead?.QueueFree();
                _figurehead = null;
                if (item != 0)
                {
                    var data = new MeshData();
                    Models.Emit(data, Models.FigureheadOnBow(item), 0, 0, 0, 1, 0);
                    _body.AddChild(_figurehead = new MeshInstance3D { Mesh = BlockMaterials.BoatMesh(data) });
                    _figureLight = (-1, -1);
                }
            }
            if (_figurehead is null || _figureLight == (_sky, _block)) return;
            _figureLight = (_sky, _block);
            ItemMeshes.SetLight(_figurehead, _sky, _block);
        }
    }
}

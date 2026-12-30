using System.Linq;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Game.Player;

namespace Selfcraft.Game.World;

/// <summary>
/// Schneiderpuppe: Kleidung und Rüstung, die sie trägt. Der Leinenkörper steckt im Chunk-Netz (Content/Furnish/Models.Furnish.cs); der Server meldet die
/// vierzehn Felder und dahinter die Teile der Rüstung, gezeichnet werden sie mit denselben Formen wie an der Spielerfigur.
/// </summary>
public partial class DisplayRenderer
{
    private void ShowDummy(BlockPos pos, Shown s, ushort block, ItemStack[] items)
    {
        if (s.Stand is null)
        {
            s.Stand = new PlayerModel(default, mannequin: true);
            s.Node.AddChild(s.Stand);
        }
        s.StandItems = items;
        s.Stand.Position = new Vector3(0.5f, Models.DummyLift(FurnishIds.PartOf(block)) / 16f, 0.5f);
        s.Stand.Rotation = new Vector3(0, Mathf.Pi - FurnishIds.Facing(block) * Mathf.Pi / 2, 0); // sie schaut den an, der sie hingestellt hat
        s.Stand.SetBrightness(StandBrightness(s.Light));
        s.Stand.SetWorn([.. items.Take(ArmorRules.Slots).Select(Core.World.Outfit.WornId)], [.. items.Skip(ArmorRules.Slots)]);
        s.Parts = s.Stand.PieceCount;
        s.Node.Mesh = null;
        s.Node.Position = _renderer.ToLocal(pos);
    }
}

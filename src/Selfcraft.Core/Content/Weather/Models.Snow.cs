using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

// Paket Weather: die Schneeschaufel, in den Maßen der Werkzeuge (Models.Tools.cs, um die Mitte, die Faust bei ToolGrip)
public static partial class Models
{
    /// <summary>Langer Stiel mit Quergriff, gegabelt in ein breites helles Blatt mit aufgebogenen Rändern.</summary>
    private static List<ModelBox> SnowShovelShape()
    {
        const int wood = BlockRegistry.TileToolWood, blade = BlockRegistry.TilePlanks1; // Blatt aus hellem Holz, damit man es vom Stiel unterscheidet
        int leather = BlockRegistry.TileToolLeather;
        return
        [
            new(-2, -11.25f, -0.8f, 2, -10.25f, 0.8f, wood),
            new(-0.8f, -10.25f, -0.8f, 0.8f, 1, 0.8f, wood),
            new(-0.95f, -8, -0.95f, 0.95f, -6, 0.95f, leather),
            // die Gabel vom Stiel zum Blatt
            new(-0.55f, 0, -0.6f, 0.55f, 4.6f, 0.6f, wood, RotZ: 40, Oy: 0.5f),
            new(-0.55f, 0, -0.55f, 0.55f, 4.6f, 0.55f, wood, RotZ: -40, Oy: 0.5f),
            // Blatt mit Rücken, Seitenwänden und vorderer Kante; über Eck bleibt es so groß wie die anderen Werkzeuge (MotionTests.ItemsIn3D)
            new(-4.75f, 2.8f, -0.4f, 4.75f, 7.6f, 0.4f, blade),
            new(-4.75f, 2, -0.45f, 4.75f, 2.8f, 1.2f, wood),
            new(-5.5f, 2, -0.4f, -4.75f, 7.7f, 1.7f, blade),
            new(4.75f, 2, -0.4f, 5.5f, 7.7f, 1.7f, blade),
            new(-4.75f, 7.6f, -0.3f, 4.75f, 8.4f, 0.3f, wood),
        ];
    }
}

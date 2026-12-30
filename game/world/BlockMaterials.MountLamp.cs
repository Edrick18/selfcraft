using Godot;

namespace Selfcraft.Game.World;

/// <summary>Licht der nächsten Laterne an einem Reittier (Content/Riding) oder am Mast eines Segelboots: rundum wie eine Fackel in der Hand, nur dort, wo sie hängt.</summary>
public static partial class BlockMaterials
{
    private const string MountLampCode = """
        uniform vec4 mount_lamp = vec4(0.0);
        float mount_glow(vec3 p, vec3 n) {
            if (mount_lamp.w <= 0.0) return 0.0;
            vec3 d = mount_lamp.xyz - p;
            float dist = length(d);
            float b = mount_lamp.w - dist / 15.0;
            if (b <= 0.0) return 0.0;
            float facing = 0.55 + 0.45 * clamp(dot(n, d / max(dist, 0.001)), 0.0, 1.0);
            return 0.975 * pow(b, torch_falloff) * facing;
        }

        """;

    /// <summary>Die Laterne an diese Stelle (Raum von Godot) mit dieser Lichtstärke (0: aus).</summary>
    public static void SetMountLamp(Vector3 at, int level) => SetAll("mount_lamp", level > 0 ? new Vector4(at.X, at.Y, at.Z, level / 15f) : Vector4.Zero);
}

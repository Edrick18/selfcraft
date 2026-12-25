using Godot;

namespace Selfcraft.Game.World;

/// <summary>
/// Rauch, Dampf und Funken aus Godots eigenen Teilchen (Feuer, Öfen, Maschinen, Schüsse). Will der Spieler weniger davon, bekommt jede Quelle einen Teil ihrer
/// Zahl, auch jede neue. Bei der Vorgabe schaut hier niemand hin.
/// </summary>
public static class Puffs
{
    private static readonly StringName Full = "full_amount";
    private static float _share = 1;

    public static void Thin(SceneTree tree, float share)
    {
        if (share == _share) return;
        if (_share == 1) tree.NodeAdded += OnAdded;
        else if (share == 1) tree.NodeAdded -= OnAdded;
        _share = share;
        foreach (var node in tree.Root.FindChildren("*", "CPUParticles3D", true, false))
            if (node is CpuParticles3D p) Set(p);
    }

    private static void OnAdded(Node node)
    {
        if (node is CpuParticles3D p) Set(p);
    }

    private static void Set(CpuParticles3D p)
    {
        if (!p.HasMeta(Full)) p.SetMeta(Full, p.Amount);
        p.Amount = System.Math.Max(1, Mathf.RoundToInt((int)p.GetMeta(Full) * _share));
    }
}

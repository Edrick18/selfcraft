using Godot;

namespace Selfcraft.Game.World;

/// <summary>Tropfen vom Schleppnetz (<see cref="BoatRig"/>); Stellen im Rahmen der Szene, Licht vom Boot wie bei den Riemen.</summary>
public partial class ParticleRenderer
{
    /// <summary>Ein Tropfen irgendwo unten aus dem Sack, der im Ursprung von <paramref name="bag"/> am Hals hängt (Maße in Blöcken).</summary>
    public void NetDrip(in Transform3D bag, (byte Sky, byte Block) light)
    {
        float low = _rng.NextSingle();
        low = 1 - low * low; // die meisten ganz unten
        WaterDrop(bag * new Vector3(R(-0.3f, 0.3f), -0.7f - 0.68f * low, R(-0.3f, 0.3f)), new Vector3(R(-0.12f, 0.12f), R(-0.5f, 0), R(-0.12f, 0.12f)), R(0.014f, 0.032f), 1.1f, light);
    }

    /// <summary>Der Sack bricht durch die Wasserfläche.</summary>
    public void NetBreaks(Vector3 at, (byte Sky, byte Block) light)
    {
        for (int i = 0; i < 42; i++)
            WaterDrop(at + new Vector3(R(-0.5f, 0.5f), 0.05f, R(-0.5f, 0.5f)), new Vector3(R(-1.1f, 1.1f), R(1, 2.8f), R(-1.1f, 1.1f)), R(0.016f, 0.042f), 0.9f, light);
    }
}

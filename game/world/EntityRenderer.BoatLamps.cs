using Godot;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Scheinwerfer der Boote und Laternen der Grubenloks, eigene wie fremde: Die nächsten beleuchten Wasser, Ufer und Strecke
/// (<see cref="BlockMaterials.SetBoatLamp"/>).
/// </summary>
public partial class EntityRenderer
{
    /// <summary>So weit reicht der Strahl, und so weit weg sucht man noch nach Lampen (Blöcke).</summary>
    private const float LampRange = 52, LampSight = 90;

    /// <summary>Die Laterne der Grubenlok ist kleiner: Reichweite und Stärke.</summary>
    private const float LanternRange = 24, LanternPower = 0.55f;

    private readonly record struct Beam(Vector3 At, Vector3 Ahead, float Range, float Power);

    /// <summary>In jedem Bild nach den Booten und Loks.</summary>
    private void ShowBoatLamps()
    {
        Beam? first = null, second = null;
        float near = LampSight * LampSight, next = near;
        var eye = GetViewport().GetCamera3D()?.GlobalPosition ?? default;
        foreach (var b in _client.Boats.Values)
        {
            if ((b.Flags & BoatFlags.Lamp) == 0 || !_visuals.TryGetValue(b.Id, out var v) || v.Boat is not { } rig) continue;
            float far = rig.Node.Position.DistanceSquaredTo(eye);
            if (far >= next) continue;
            var (at, ahead, power) = rig.Lamp();
            Take(new Beam(at, ahead, LampRange, power), far);
        }
        foreach (var w in _client.Wagons.Values)
        {
            if (!w.Lit || w.Def.Kind != WagonKind.Loco || !_visuals.TryGetValue(w.Id, out var v) || v.Wagon is not { } rig) continue;
            float far = rig.Node.Position.DistanceSquaredTo(eye);
            if (far >= next) continue;
            var (at, ahead) = rig.Lamp();
            Take(new Beam(at, ahead, LanternRange, LanternPower), far);
        }
        int most = GameSettings.Options.Int(Core.Client.GameOptions.MovingLights);
        Light(0, most > 0 ? first : null);
        Light(1, most > 1 ? second : null);

        void Take(Beam beam, float far)
        {
            if (far < near) (second, next, first, near) = (first, near, beam, far);
            else (second, next) = (beam, far);
        }

        static void Light(int index, Beam? beam)
        {
            if (beam is not { } b) BlockMaterials.SetBoatLamp(index, default, Vector3.Forward, 0);
            else BlockMaterials.SetBoatLamp(index, b.At, b.Ahead, b.Range, b.Power);
        }
    }
}

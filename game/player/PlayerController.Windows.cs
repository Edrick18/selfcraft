using Godot;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;

namespace Selfcraft.Game.Player;

/// <summary>Was der Spieler tut, während das Inventar offen ist: weitergehen und den nächsten Behälter danebenstellen.</summary>
public sealed partial class PlayerController
{
    /// <summary>
    /// Das Inventar ist offen, und nichts hindert am Gehen (GameSession.Windows.cs). Schleichen gibt es dabei nicht: Umschalt gehört dem Fenster, und in
    /// Boot und Lore stiege man damit aus.
    /// </summary>
    public bool WalksBehindWindow { get; set; }

    /// <summary>Rechtsklick auf die Welt neben den Fenstern: Behälter oder Fahrzeug unter dem Mauszeiger öffnen, oder schließen, wenn es offen ist.</summary>
    public void OpenBeside(Vector2 screen)
    {
        var ray = _camera.ProjectRayNormal(screen);
        var look = new Vec3d(ray.X, ray.Y, ray.Z);
        var block = VoxelRaycast.Cast(_client.World, _body.Eye, look, Reach, VoxelRaycast.IsSelectable);
        if (_client.PickCreature(_body.Eye, look, AttackReach) is { } thing && (block is not { } wall || thing.Distance < wall.Distance)) _client.OpenBeside(default, thing.Id);
        else if (block is { } hit) _client.OpenBeside(hit.Block);
    }
}

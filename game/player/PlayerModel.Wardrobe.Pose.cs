using System;
using Godot;

namespace Selfcraft.Game.Player;

/// <summary>Lange Umhänge (<c>loden_cloak</c>, <c>noble_mantle</c>) in Bewegung: im Gang gehen sie mit den Beinen, im Sitzen nicht unter die Schenkel.</summary>
public sealed partial class PlayerModel
{
    private Node3D[] Cloaks => [_bones[(int)Bone.CloakRight], _bones[(int)Bone.CloakLeft]];

    private void WalkCloak(float angle)
    {
        for (int i = 0; i < 2; i++)
        {
            var bone = Cloaks[i];
            bone.Position = PlayerShapes.JointAt(i == 0 ? Bone.CloakRight : Bone.CloakLeft, Look.Build);
            bone.Rotation = new Vector3((i == 0 ? -angle : angle) * PlayerShapes.SkirtSwing, 0, 0);
            bone.Visible = true;
        }
        _bones[(int)Bone.CloakSeat].Visible = true;
    }

    /// <summary>Auf Stuhl, Bank und Boden: Der Rückenteil reicht bis zur Sitzfläche, der Rest ist untergeschlagen.</summary>
    private void TuckCloak()
    {
        foreach (var bone in Cloaks) bone.Visible = false;
        _bones[(int)Bone.CloakSeat].Visible = false;
    }

    /// <summary>Im Sattel liegt der Umhang hinten auf der Kruppe.</summary>
    private void DrapeCloak(float hip)
    {
        _bones[(int)Bone.CloakSeat].Visible = false;
        for (int i = 0; i < 2; i++)
        {
            var bone = Cloaks[i];
            bone.Position = PlayerShapes.JointAt(i == 0 ? Bone.CloakRight : Bone.CloakLeft, Look.Build) with { Y = hip - 0.24f };
            bone.Rotation = new Vector3(-1.25f, 0, 0);
            bone.Visible = true;
        }
    }
}

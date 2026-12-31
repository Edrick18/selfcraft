using System;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Player;

/// <summary>Was der Spieler an seiner Sicht einstellt: Sichtfeld, Sichtweite, Rahmen am Block.</summary>
public partial class PlayerController
{
    private const float HandsFov = 75; // für dieses Sichtfeld sind Arme und Gehaltenes gebaut

    /// <summary>Alles, was der Spieler vor sich hält. Der Knoten gleicht das Sichtfeld aus, damit die Hände bei jedem gleich groß an derselben Stelle stehen.</summary>
    private Node3D _hands = null!;

    private int _optionsSeen;

    /// <summary>So weit (Blöcke) sieht man gerade (<see cref="World.SkyController.SightEnd"/>).</summary>
    public float SightEnd { get; set; }

    /// <summary>Wie sehr das Bild gerade vom Rausch schwankt, 0 bis 1 (für den Probelauf).</summary>
    public double Tipsy
    {
        get => _drunk;
        set => _drunk = value;
    }

    public Camera3D Camera => _camera;

    public MeshInstance3D Outline => _selection;

    private static float BaseFov => GameSettings.Options.Float(GameOptions.Fov);

    /// <summary>Vor den Händen wächst mit dem Sichtfeld, was in der Breite und Höhe ins Bild passt; um so viel müssen sie mitwachsen.</summary>
    private static float HandsStretch => BaseFov == HandsFov ? 1 : Mathf.Tan(Mathf.DegToRad(BaseFov) / 2) / Mathf.Tan(Mathf.DegToRad(HandsFov) / 2);

    private void FollowOptions()
    {
        float far = Math.Max(_client.ViewDistance * WorldConstants.ChunkSize, SightEnd) * SightSpare;
        if (_camera.Far != far) _camera.Far = far;
        if (_optionsSeen == GameSettings.Version) return;
        _optionsSeen = GameSettings.Version;
        _hands.Scale = new Vector3(HandsStretch, HandsStretch, 1);
        int width = GameSettings.Options.Int(GameOptions.OutlineWidth);
        _selection.Mesh = width == 0 ? null : TargetFrame.Build(FrameColor(GameSettings.Options.Int(GameOptions.OutlineColor)), width);
    }

    /// <summary>In der Pause steht die Figur; Sichtfeld und Rahmen am Block zeigt sie trotzdem gleich.</summary>
    public void ShowOptions()
    {
        FollowOptions();
        _camera.Fov = BaseFov - (float)_zoom;
    }

    private static Color FrameColor(int choice) => choice switch
    {
        1 => new Color(1, 1, 1, 0.8f),
        2 => new Color(1, 0.85f, 0.2f, 0.9f),
        3 => new Color(0.9f, 0.12f, 0.08f, 0.9f),
        4 => new Color(0.2f, 0.45f, 1, 0.9f),
        _ => new Color(0, 0, 0, 0.7f),
    };
}

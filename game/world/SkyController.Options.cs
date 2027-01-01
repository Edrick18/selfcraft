using System;
using Godot;
using Selfcraft.Core.Client;

namespace Selfcraft.Game.World;

/// <summary>Himmel und Licht, Teil Einstellungen: übernimmt aus <see cref="GameSettings.Options"/>, was sich geändert hat.</summary>
public partial class SkyController
{
    private CornerShade _corners = null!;
    private Vignette _vignette = null!;
    private int _optionsSeen;
    private float _optionsSight;

    // Vorgaben: alles, wie es ohne eigene Wahl aussieht
    private bool _clouds = true, _fogLight = true;
    private float _glint = 1, _sway = 1, _color = 1;

    /// <summary>So viele Chunks weit wird gezeichnet, dort endet die Sicht im Dunst.</summary>
    public int ViewDistance { get; set; }

    /// <summary>So weit (Blöcke) reicht das Fernland, 0 ohne.</summary>
    public int FarSight { get; set; }

    /// <summary>So viel vom Dunst liegt bei klarem Wetter vor Land in mittlerer Entfernung (1: so viel wie ohne Fernland). Wirkt nur mit Fernland.</summary>
    public static float AirShare { get; set; } = 0.5f;

    /// <summary>So weit (Blöcke) sieht man gerade: mit Fernland bis an dessen Rand, bei Regen und Schnee weniger.</summary>
    public float SightEnd { get; private set; }

    /// <summary>So weit (Blöcke) reichen die Schatten gerade, nie weiter als die Sicht; 0: aus.</summary>
    public int ShadowReach { get; private set; }

    private void FollowOptions()
    {
        if (_optionsSeen == GameSettings.Version && _optionsSight == ViewDistance) return;
        (_optionsSeen, _optionsSight) = (GameSettings.Version, ViewDistance);
        _setAt = 0; // UpdateSky soll nicht warten, bis es wieder dran ist
        var o = GameSettings.Options;
        SetShadows(o.Int(GameOptions.Shadows));
        _corners.Set(o.Int(GameOptions.CornerShade), ViewDistance * Core.World.WorldConstants.ChunkSize);
        _vignette.Set(o.Int(GameOptions.Vignette));
        _env.GlowEnabled = o.On(GameOptions.Glow);
        if (_env.GlowEnabled) _env.GlowIntensity = o.Float(GameOptions.Glow);
        _fogLight = o.On(GameOptions.FogLight);
        _rays.Samples = o.Int(GameOptions.SunRays) switch { 0 => 0, 1 => 16, 2 => SunRays.Default, _ => 80 };
        BlockMaterials.SetReflection(o.Int(GameOptions.Reflection));
        _glint = o.Float(GameOptions.Glint);
        _sway = o.Float(GameOptions.Sway);
        _clouds = o.On(GameOptions.Clouds);
        _sky.Put("cloud_layers", o.Int(GameOptions.Clouds) == 1 ? 3 : 5);
        _sky.Put("aurora_steps", o.Int(GameOptions.Clouds) switch { 0 => 8, 1 => 11, _ => 18 });
        _env.AdjustmentBrightness = o.Float(GameOptions.Brightness);
        _env.AdjustmentContrast = Contrast * o.Float(GameOptions.Contrast);
        float sepia = o.Float(GameOptions.Sepia);
        _color = o.Float(GameOptions.Saturation) * (1 - sepia);
        _env.AdjustmentColorCorrection = Tone(o.Float(GameOptions.Gamma), sepia);
        DressPhoto(o); // SkyController.Photo.cs
    }

    /// <summary>Tonkurve je Farbe: Gamma hebt die Mitten, Sepia macht helle Stellen gelblich und dunkle braun (die Farben selbst nimmt die Sättigung heraus).</summary>
    private static Texture2D? Tone(float gamma, float sepia)
    {
        if (gamma == 1 && sepia == 0) return null;
        const int fine = 1024;
        var curve = Image.CreateEmpty(fine, 1, false, Image.Format.Rgbh);
        for (int i = 0; i < fine; i++)
        {
            float v = Mathf.Pow(i / (fine - 1f), 1 / gamma);
            curve.SetPixel(i, 0, new Color(v, v, v).Lerp(new Color(Mathf.Pow(v, 0.8f), Mathf.Pow(v, 1.02f) * 0.95f, Mathf.Pow(v, 1.3f) * 0.8f), sepia));
        }
        return ImageTexture.CreateFromImage(curve);
    }

    /// <summary>Schatten der Sonne, Stufe 0 (aus) bis 5; die Zahlen je Stufe stehen in <see cref="RenderTuning.ShadowAt"/>.</summary>
    private void SetShadows(int level)
    {
        var look = RenderTuning.ShadowAt(level);
        ShadowReach = Math.Min(look.Reach, ViewDistance * Core.World.WorldConstants.ChunkSize);
        WorldRenderer.ShadowChunks = level == 0 ? 0 : (int)Math.Ceiling((double)ShadowReach / Core.World.WorldConstants.ChunkSize) + 1;
        if (level > 0) _sunLight.DirectionalShadowMaxDistance = ShadowReach;
        if (level == ShadowLevel) return;
        ShadowLevel = level;
        _sunLight.ShadowEnabled = level > 0;
        if (level == 0) return;
        _sunLight.ShadowNormalBias = look.Lift;
        _sunLight.DirectionalShadowMode = look.Cascades == 2 ? DirectionalLight3D.ShadowMode.Parallel2Splits : DirectionalLight3D.ShadowMode.Parallel4Splits;
        RenderingServer.DirectionalShadowAtlasSetSize(look.MapSize, true);
        RenderingServer.DirectionalSoftShadowFilterSetQuality(look.Edge);
    }
}

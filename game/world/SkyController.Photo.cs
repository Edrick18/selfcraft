using Godot;
using Selfcraft.Core.Client;

namespace Selfcraft.Game.World;

/// <summary>Himmel und Licht, Teil Fotomodus: Helligkeit und Farbstimmung nur für das Bild, obendrauf auf die Einstellungen.</summary>
public partial class SkyController
{
    private (float Light, PhotoCamera.Mood Mood)? _photo;

    /// <summary>null: kein Fotomodus, alles wie eingestellt.</summary>
    public (float Light, PhotoCamera.Mood Mood)? Photo
    {
        get => _photo;
        set
        {
            if (value == _photo) return;
            _photo = value;
            _optionsSeen = -1; // FollowOptions stellt alles neu
        }
    }

    private void DressPhoto(OptionValues o)
    {
        if (_photo is not var (light, mood)) return;
        _env.AdjustmentBrightness *= light;
        _env.AdjustmentContrast *= mood.Contrast;
        _color *= mood.Color;
        float gamma = o.Float(GameOptions.Gamma), sepia = Mathf.Max(o.Float(GameOptions.Sepia), mood.Sepia);
        _env.AdjustmentColorCorrection = mood.Warmth == 0 ? Tone(gamma, sepia) : Warm(gamma, mood.Warmth);
    }

    /// <summary>Wärmer: mehr Rot, weniger Blau, die Enden bleiben schwarz und weiß; kühler umgekehrt.</summary>
    private static ImageTexture Warm(float gamma, float warmth)
    {
        const int fine = 1024;
        var curve = Image.CreateEmpty(fine, 1, false, Image.Format.Rgbh);
        for (int i = 0; i < fine; i++)
        {
            float v = Mathf.Pow(i / (fine - 1f), 1 / gamma);
            curve.SetPixel(i, 0, new Color(Mathf.Pow(v, 1 - 0.18f * warmth), Mathf.Pow(v, 1 - 0.03f * warmth), Mathf.Pow(v, 1 + 0.22f * warmth)));
        }
        return ImageTexture.CreateFromImage(curve);
    }
}

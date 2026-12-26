using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Language;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Painting;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Der Zettel zum Geologenhammer am linken Rand: oben ein Punkt je Probe, nach der dritten darunter die Erze der Gegend mit fünf Kästchen für ihre
/// Stufe. Er kommt nur nach eigenem Klopfen und nur, solange der Hammer in der Hand ist; weggesteckt ist der Zettel fort (das Ergebnis steht
/// auf der Karte). Ohne Sätze: Prallt der Hammer ab, wackeln die Punkte, wird die Zeit knapp oder die Gegend zu weit, verblassen sie.
/// </summary>
public partial class OreNote : Control
{
    private const float Wide = 200, Pad = 12, Head = 24, Row = 26, Sign = 20, Box = 10, BoxGap = 4;
    private const float LeftEdge = 14, TopEdge = 96;
    private const double ShakeSeconds = 0.4, BounceShown = 1.6;

    private static readonly StyleBox Slip = UiTheme.Card(8);
    private static readonly ImageTexture Struck = PaintedBox.Texture(Glyphs.Dab(true)), Open = PaintedBox.Texture(Glyphs.Dab(false)),
        Full = PaintedBox.Texture(Glyphs.Tally(true)), Empty = PaintedBox.Texture(Glyphs.Tally(false));

    private BlockPos[] _samples = [];
    private byte[] _levels = [];
    private bool _stale; // ein altes Ergebnis, während schon die nächsten Proben laufen
    private double _age, _shake, _bounced;
    private float _shown;
    private float _pale = 1;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Position = new Vector2(LeftEdge, TopEdge);
        Visible = false;
    }

    /// <summary>Für den Probelauf: so viele Proben sind angezeigt, und so stehen die Zeilen da („Kupfer 3“); leer, wenn der Zettel nicht zu sehen ist.</summary>
    public int Dots => Visible ? _samples.Length : 0;
    public IReadOnlyList<string> Lines => Visible ? [.. Found().Select(f => $"{OreScan.Kinds[f.Ore].Name} {f.Level}")] : [];
    public bool Stale => _stale;

    /// <summary>Der Server hat einen Schlag gewertet, oder die Reihe ist verfallen.</summary>
    public void Show(HammerStateMsg m)
    {
        _samples = m.Samples;
        _age = 0;
        if (m.Bounced) (_shake, _bounced) = (ShakeSeconds, BounceShown);
        if (m.Levels.Length > 0) (_levels, _stale) = (m.Levels, false);
        else if (m.Samples.Length > 0) _stale = true;
        QueueRedraw();
    }

    /// <summary>Jedes Bild: ein- und ausblenden, verblassen, wackeln.</summary>
    public void Step(double delta, bool hammerInHand, Vec3d player)
    {
        if (!hammerInHand && _levels.Length > 0) // weggesteckt: Das Ergebnis ist fort, angefangene Proben zählen weiter
        {
            if (!_stale) _samples = [];
            _levels = [];
        }
        _age += delta;
        _shake = Math.Max(0, _shake - delta);
        _bounced = Math.Max(0, _bounced - delta);
        bool wanted = hammerInHand && (_samples.Length > 0 || _levels.Length > 0 || _bounced > 0);
        _shown = Mathf.MoveToward(_shown, wanted ? 1 : 0, (float)delta * (hammerInHand ? 4 : 10));
        Visible = _shown > 0;
        if (!Visible) return;
        Modulate = new Color(1, 1, 1, _shown);
        bool open = _samples.Length > 0 && _samples.Length < Prospecting.HammerSamples;
        bool near = !open || Prospecting.InSpread(_samples[0], player.X, player.Z);
        float pale = !open ? 1 : near ? Mathf.Lerp(1, 0.4f, (float)Math.Min(1, _age / Prospecting.SampleWait)) : 0.3f;
        if (Math.Abs(pale - _pale) > 0.01f || _shake > 0) QueueRedraw();
        _pale = pale;
    }

    /// <summary>Die gefundenen Erze, die stärksten zuerst.</summary>
    private IEnumerable<(int Ore, int Level)> Found() => Enumerable.Range(0, Math.Min(_levels.Length, OreScan.Kinds.Length))
        .Where(i => _levels[i] is > 0 and <= OreTraces.MaxLevel).OrderByDescending(i => _levels[i]).ThenBy(i => i).Select(i => (i, (int)_levels[i]));

    public override void _Draw()
    {
        var found = Found().ToArray();
        int rows = _levels.Length > 0 ? Math.Max(1, found.Length) : 0;
        float high = Pad * 2 + Head - 8 + rows * Row + (rows > 0 ? 6 : 0);
        Size = new Vector2(Wide, high);
        DrawStyleBox(Slip, new Rect2(0, 0, Wide, high));

        // je Probe ein Punkt: gefüllt = geschlagen
        float sway = _shake > 0 ? 4 * Mathf.Sin((float)(_shake / ShakeSeconds * Math.PI * 5)) * (float)(_shake / ShakeSeconds) : 0;
        for (int i = 0; i < Prospecting.HammerSamples; i++)
        {
            var at = new Vector2(Wide / 2 + (i - (Prospecting.HammerSamples - 1) / 2f) * 24 + sway - 7, Pad + 1).Round();
            DrawTexture(Open, at);
            if (i < _samples.Length) DrawTexture(Struck, at, new Color(1, 1, 1, _pale));
        }
        if (rows == 0) return;

        float strong = _stale ? 0.45f : 1; // das alte Ergebnis steht blass da, bis das neue kommt
        var font = GetThemeDefaultFont();
        float y = Pad + Head;
        DrawStyleBox(UiTheme.RowQuiet, new Rect2(Pad, y - 4, Wide - 2 * Pad, 4));
        y += 4;
        if (found.Length == 0) DrawString(font, new Vector2(Pad, y + 17), Lang.Say(OreTraces.LevelNames[0]), HorizontalAlignment.Center, Wide - Pad * 2, 14, UiTheme.InkSoft with { A = strong });
        foreach (var (ore, level) in found)
        {
            if (BlockMaterials.Icon(Prospecting.HammerSign(ore)) is { } sign)
                DrawTextureRect(sign, new Rect2(Pad, y + (Row - Sign) / 2, Sign, Sign), false, new Color(1, 1, 1, strong));
            DrawString(font, new Vector2(Pad + Sign + 6, y + 17), Lang.Say(OreScan.Kinds[ore].Name), HorizontalAlignment.Left, -1, 14, UiTheme.Ink with { A = strong });
            for (int k = 0; k < OreTraces.MaxLevel; k++)
            {
                var at = new Vector2(Wide - Pad - (OreTraces.MaxLevel - k) * (Box + BoxGap) + BoxGap, y + (Row - Box) / 2);
                DrawTexture(k < level ? Full : Empty, at, new Color(1, 1, 1, strong));
            }
            y += Row;
        }
    }
}

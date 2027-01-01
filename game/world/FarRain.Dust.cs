using System;
using System.Runtime.InteropServices;
using Godot;
using Selfcraft.Core.Client;

namespace Selfcraft.Game.World;

/// <summary>
/// Der Sandsturm, den man kommen sieht: eine Wand aus Staub, die am Horizont steht und mit den Wetterlagen heranzieht. Je Richtung steht in einer Tabelle, wie weit
/// ihre Vorderseite weg ist und wie dicht sie ist; alles Land dahinter verschwindet in ihr.
/// </summary>
public sealed partial class FarRain
{
    /// <summary>So weit (Blöcke) sucht man die Wand, und so nah am Spieler beginnt die Suche.</summary>
    private const double DustFar = 3200, DustNear = 30;
    private const int DustSteps = 40, DustBlur = 4;

    private readonly float[] _dustFresh = new float[RainPanorama.Azimuths * 2], _dustShown = new float[RainPanorama.Azimuths * 2]; // Dichte, Entfernung in Blöcken
    private readonly float[] _dustSoft = new float[RainPanorama.Azimuths * 2];
    private readonly byte[] _dustBytes = new byte[RainPanorama.Azimuths * 8];
    private ImageTexture _dustTable = null!;
    private float _dustiest;

    /// <summary>Für den Probelauf: die dichteste Stelle der Wand und ihre Entfernung.</summary>
    public (float Dust, float Far) DustForTest
    {
        get
        {
            var best = (Dust: 0f, Far: 0f);
            for (int i = 0; i < _dustShown.Length; i += 2) if (_dustShown[i] > best.Dust) best = (_dustShown[i], _dustShown[i + 1]);
            return best;
        }
    }

    private void ReadyDust()
    {
        using var empty = Image.CreateEmpty(RainPanorama.Azimuths, 1, false, Image.Format.Rgf);
        _dustTable = ImageTexture.CreateFromImage(empty);
        _material.SetShaderParameter("dust_table", _dustTable);
    }

    /// <summary>Im Hintergrund, nach den Regenschleiern.</summary>
    private void BuildDust(RainField field, double x, double z, double far, float share)
    {
        const int n = RainPanorama.Azimuths;
        far = Math.Min(far, DustFar);
        for (int i = 0; i < n; i++)
        {
            double phi = (i + 0.5) / n * Math.Tau, sin = Math.Sin(phi), cos = Math.Cos(phi), before = DustNear;
            float most = 0, last = 0, front = 0;
            for (int k = 0; field.AnyDust && k <= DustSteps; k++)
            {
                double s = DustNear * Math.Pow(far / DustNear, k / (double)DustSteps);
                float here = field.Dust(x + sin * s, z + cos * s);
                if (front <= 0 && here > 0.25f) front = (float)(here > last ? before + (s - before) * Math.Clamp((0.25 - last) / (here - last), 0, 1) : s);
                if (front > 0 && s > front * 2 + 300) break; // was weit dahinter liegt, sieht man nicht
                (most, last, before) = (Math.Max(most, here), here, s);
            }
            (_dustFresh[i * 2], _dustFresh[i * 2 + 1]) = front > 0 ? (most, front) : (0, 0);
        }
        // Wo keine Wand steht, gilt die Entfernung der nächsten daneben: Zum Rand hin wird sie dann dünner statt zu springen
        for (int pass = 0; pass < 2; pass++)
        {
            for (int i = 0; i < n * 2; i++) Borrow(i % n, (i + n - 1) % n);
            for (int i = n * 2 - 1; i >= 0; i--) Borrow(i % n, (i + 1) % n);
        }
        void Borrow(int to, int from)
        {
            if (_dustFresh[to * 2 + 1] <= 0) _dustFresh[to * 2 + 1] = _dustFresh[from * 2 + 1];
        }
        // Zur Seite hin läuft sie aus; Lücken und einzelne Säulen der groben Wetterkarte verschwinden
        for (int pass = 0; pass < 3; pass++)
        {
            for (int i = 0; i < n; i++)
            {
                float sum = 0, weights = 0, near = 0;
                for (int k = -DustBlur; k <= DustBlur; k++)
                {
                    int at = (i + k + n) % n * 2;
                    float weight = _dustFresh[at] + 0.02f;
                    sum += _dustFresh[at];
                    if (_dustFresh[at + 1] > 0) (weights, near) = (weights + weight, near + weight / _dustFresh[at + 1]);
                }
                _dustSoft[i * 2] = sum / (2 * DustBlur + 1);
                _dustSoft[i * 2 + 1] = near > 0 ? weights / near : 0;
            }
            _dustSoft.AsSpan().CopyTo(_dustFresh);
        }

        for (int i = 0; i < n; i++)
        {
            bool known = _dustShown[i * 2 + 1] > 0 && _dustFresh[i * 2 + 1] > 0;
            _dustShown[i * 2] += (_dustFresh[i * 2] - _dustShown[i * 2]) * share;
            _dustShown[i * 2 + 1] = known ? _dustShown[i * 2 + 1] + (_dustFresh[i * 2 + 1] - _dustShown[i * 2 + 1]) * share : Math.Max(_dustFresh[i * 2 + 1], _dustShown[i * 2 + 1]);
        }
        _dustShown.AsSpan().CopyTo(MemoryMarshal.Cast<byte, float>(_dustBytes.AsSpan()));
    }

    private void TakeDust()
    {
        using (var image = Image.CreateFromData(RainPanorama.Azimuths, 1, false, Image.Format.Rgf, _dustBytes)) _dustTable.Update(image);
        _dustiest = 0;
        for (int i = 0; i < _dustShown.Length; i += 2) _dustiest = Math.Max(_dustiest, _dustShown[i]);
    }

    /// <summary>Steht man selbst im Staub, ist von der Wand nichts mehr zu sehen: Dann ist sie überall.</summary>
    private void ShowDust(SkyController sky)
    {
        _material.SetShaderParameter("dust_show", _dustiest > 0.02f ? (1 - Mathf.SmoothStep(0.25f, 0.8f, sky.Dust)) * (1 - Mathf.SmoothStep(0.3f, 0.7f, sky.Haze)) : 0);
        _material.SetShaderParameter("dust_light", Vec(sky.Sand.Light));
        _material.SetShaderParameter("dust_dark", Vec(sky.Sand.Dark));
    }

    private const string DustCode = """

        uniform sampler2D dust_table : filter_linear, repeat_enable; // Richtung: Dichte, Entfernung in Blöcken
        uniform float dust_show = 0.0;
        uniform vec3 dust_light = vec3(0.8, 0.62, 0.42);
        uniform vec3 dust_dark = vec3(0.5, 0.36, 0.22);

        // Die Sandwand: unten dicht, oben quellend ausgefranst; was hinter ihrer Vorderseite liegt, steckt darin
        vec4 dust_at(float phi, float slope, vec2 ahead, float reach) {
            float turn = phi / TAU;
            vec2 wobble = textureLod(puffs, vec2(turn * 9.0 + TIME * 0.0009, slope * 1.3), 2.0).gb - 0.5;
            vec2 w = textureLod(dust_table, vec2(turn + wobble.x * 0.03, 0.5), 0.0).xy; // der Rand quillt, statt senkrecht abzufallen
            if (w.x < 0.02 || w.y < 1.0) return vec4(0.0);
            float y = slope * w.y; // über den Augen
            float high = (70.0 + 150.0 * w.x) * mix(0.75, 1.0, smoothstep(100.0, 900.0, w.y)) * smoothstep(0.0, 0.4, w.x);
            if (high < 1.0) return vec4(0.0);
            if (y > high * 1.7) return vec4(0.0);
            float size = 260.0, around = max(3.0, floor(TAU * 700.0 / size));
            float rise = slope * 700.0 / size;
            float lod = max(0.0, log2(max(fwidth(slope), 1e-6) * 700.0 / size * 512.0));
            vec4 big = textureLod(puffs, vec2(turn * around + TIME * 0.0016, -rise + TIME * 0.0045), lod);
            vec4 small = textureLod(puffs, vec2(turn * (around * 3.0 + 1.0) - TIME * 0.0031, -rise * 3.1 + TIME * 0.011), lod + 1.6);
            vec4 huge = textureLod(puffs, vec2(turn * 5.0 + 0.4 + TIME * 0.0007, -rise * 0.31 + TIME * 0.0019), 1.0); // die großen Schwaden
            float crown = textureLod(puffs, vec2(turn * max(1.0, floor(around * 0.4)) + TIME * 0.0007, 0.37), 2.5).a;
            float shape = huge.r * 0.45 + big.r * 0.4 + small.r * 0.15;
            float top = high * mix(0.5, 1.25, smoothstep(0.2, 0.8, crown));
            float body = smoothstep(0.0, 0.55, (top - y) / (high * 0.55) + (shape - 0.55) * 1.5);
            // je tiefer der Blick hineingeht, desto weniger kommt durch
            float into = max(0.0, reach - w.y * (0.94 + 0.12 * shape));
            body *= (1.0 - exp(-into / mix(90.0, 26.0, w.x))) * smoothstep(0.02, 0.35, w.x);
            if (body < 0.004) return vec4(0.0);
            vec2 lean = (huge.gb - 0.5) * 4.0 + (big.gb - 0.5) * 2.2 + (small.gb - 0.5) * 0.8;
            vec3 sun = vec3(dot(sun_flat.xz, vec2(ahead.y, -ahead.x)), sun_flat.y, -dot(sun_flat.xz, ahead));
            float toward = -lean.x * sun.x + lean.y * (sun.y * 0.8 + 0.25);
            float lit = clamp(0.5 + 0.5 * toward / sqrt(1.0 + toward * toward) + 0.12 * sun.z, 0.0, 1.0);
            float height = clamp(y / max(top, 1.0), 0.0, 1.0);
            vec3 col = mix(dust_dark, dust_light, clamp(lit * mix(0.45, 1.1, height) + 0.1 * height - 0.3 * (0.6 - huge.r), 0.0, 1.0));
            col = mix(col, haze_color, 0.5 * (1.0 - exp(-w.y / 2600.0)));
            return vec4(col, body * 0.98 * dust_show);
        }
        """;
}

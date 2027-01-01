using System;
using System.Runtime.InteropServices;
using Godot;
using Selfcraft.Core.Time;

namespace Selfcraft.Game.World;

/// <summary>Bringt den festen Sternhimmel (<see cref="Stars"/>) in den Himmelsshader und dreht ihn nach Uhr, Jahreszeit und Breite.</summary>
public sealed partial class SkyController
{
    /// <summary>Breite hier in Grad (vom Server); gezeigt wird sie gleitend, damit der Himmel beim Reisen nicht ruckt.</summary>
    public double Latitude { get; set; } = Stars.HomeLatitude;

    /// <summary>Wie weit man am Fernrohr ist (0 bis 1): Dann kommen schwache Sterne dazu.</summary>
    public float Telescope { get; set; }

    private double _latitude = double.NaN;
    private ulong _latitudeAt;

    /// <summary>Die Breite, für die der Himmel gerade gezeichnet wird.</summary>
    public double ShownLatitude => double.IsNaN(_latitude) ? Latitude : _latitude;

    private static readonly Color[] PlanetColors = [new(1, 0.98f, 0.9f), new(1, 0.52f, 0.3f), new(1, 0.9f, 0.74f), new(0.98f, 0.86f, 0.6f)];

    private void ReadyStars()
    {
        const int wide = Stars.Cells * Stars.Faces;
        var table = new float[wide * Stars.Cells * 4];
        for (int face = 0; face < Stars.Faces; face++)
        for (int v = 0; v < Stars.Cells; v++)
        for (int u = 0; u < Stars.Cells; u++)
        {
            if (Stars.InCell(face, u, v) is not (>= 0 and var i)) continue;
            var star = Stars.All[i];
            var at = Stars.Cell(star.X, star.Y, star.Z);
            int o = (v * wide + face * Stars.Cells + u) * 4;
            (table[o], table[o + 1], table[o + 2], table[o + 3]) = ((float)(at.U - u), (float)(at.V - v), star.Light, star.Warmth);
        }
        using var image = Image.CreateFromData(wide, Stars.Cells, false, Image.Format.Rgbaf, MemoryMarshal.AsBytes(table.AsSpan()).ToArray());
        _sky.Put("star_table", ImageTexture.CreateFromImage(image));
        _sky.Put("galaxy", ToVec(Stars.Galaxy));
        _sky.Put("bulge", ToVec(Stars.Bulge));
        var looks = new Godot.Collections.Array();
        for (int i = 0; i < Stars.Planets.Length; i++) looks.Add(new Vector4(PlanetColors[i].R, PlanetColors[i].G, PlanetColors[i].B, Stars.Planets[i].Radius));
        _sky.Put("planet_looks", looks);
    }

    private void StepStars(GameCalendar calendar, float night)
    {
        ulong now = Time.GetTicksMsec();
        double by = (now - _latitudeAt) / 1000.0 * 0.4;
        _latitudeAt = now;
        // Nach einem Sprung in eine andere Gegend gleich, sonst höchstens ein knappes halbes Grad je Sekunde
        _latitude = double.IsNaN(_latitude) || Math.Abs(Latitude - _latitude) > 6 ? Latitude : _latitude + Math.Clamp(Latitude - _latitude, -by, by);
        if (night <= 0.01f) return;
        double turn = Stars.Sidereal(calendar);
        var (x, y, pole) = Stars.Frame(_latitude, turn);
        _sky.Put("star_x", ToVec(x));
        _sky.Put("star_y", ToVec(y));
        _sky.Put("star_pole", ToVec(pole));
        if (GetViewport() is { } view && view.GetCamera3D() is { } camera)
            _sky.Put("star_pixel", Mathf.DegToRad(camera.Fov) / Math.Max(1, view.GetVisibleRect().Size.Y * view.Scaling3DScale * Scale2D(view)));
        _sky.Put("star_deep", Telescope);
        var planets = new Godot.Collections.Array();
        foreach (var p in Stars.Planets)
        {
            var at = ToVec(Stars.ToWorld(Stars.At(p, calendar), _latitude, turn));
            planets.Add(new Vector4(at.X, at.Y, at.Z, p.Light));
        }
        _sky.Put("planets", planets);
        if (Stars.MeteorNow(calendar) is { } m)
        {
            Vector3 from = ToVec(m.From), to = ToVec(m.To);
            _sky.Put("meteor_from", new Vector4(from.X, from.Y, from.Z, m.Light));
            _sky.Put("meteor_to", new Vector4(to.X, to.Y, to.Z, (float)m.Share));
        }
        else _sky.Put("meteor_from", Vector4.Zero);
    }

    /// <summary>Die Oberfläche kann größer gezeichnet werden als das Fenster gerechnet ist: Bildpunkte je Einheit.</summary>
    private static float Scale2D(Viewport view) => view.GetFinalTransform().Scale.Y;
}

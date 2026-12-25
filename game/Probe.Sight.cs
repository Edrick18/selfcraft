using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;

namespace Selfcraft.Game;

public partial class Probe
{
    /// <summary>
    /// Was man nicht sieht, wird nicht gezeichnet; dann darf sich das Bild auch nicht ändern, wenn man es doch zeichnet. An Stellen mit Bergen, Schluchten
    /// und Höhlen je drei Bilder dicht nacheinander: alles, nur Sichtbares, wieder alles. Verglichen werden Felder von 16 mal 16 Punkten, damit wehendes
    /// Laub nicht zählt; das erste und das dritte Bild sagen, wie viel sich von selbst ändert.
    /// </summary>
    private async Task SightLook(GameSession s)
    {
        var gen = s.Server!.Generator;
        var home = s.Player.WorldPosition;
        int hx = (int)home.X, hz = (int)home.Z;
        s.SetInventoryOpen(false);
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 9");
        await Seconds(0.5);
        Viewpoint? Land(LandformKind kind, int lift) =>
            ProbeScenery.Overlook(gen, hx, hz, 6000, (x, z) => gen.LandformAt(x, z) is var f && f.Kind == kind && f.Weight > 0.7, lift: lift);
        foreach (var (at, what, name) in new (Viewpoint?, string, string)[]
        {
            (new Viewpoint(home.ToBlockPos(), 2.4 + Math.PI, -0.1, false), "Wiese am Start", "start"), (Land(LandformKind.Alpine, 2), "Hochgebirge", "gebirge"),
            (Land(LandformKind.Canyon, 2), "Schlucht", "schlucht"), (Land(LandformKind.Karst, 14), "Karst von oben", "karst"),
            (ProbeScenery.Entrance(gen, hx, hz, 900, sinkhole: false), "Höhleneingang", "eingang"), (ProbeScenery.Entrance(gen, hx, hz, 1500, sinkhole: true), "Einsturztrichter", "trichter"),
            (ProbeScenery.Hall(gen, hx, hz, 6, lake: false), "Halle", "halle"),
        })
        {
            if (!await TravelTo(s, at, what, "sicht_" + name)) continue;
            int few = s.Renderer.MeshCount;
            var (_, seen, known) = s.Renderer.SightForTest;
            s.Renderer.ShowAllForTest = true;
            await Until(() => s.Renderer.UnfinishedForTest == 0, 60, $"{what}: alles gebaut");
            await Seconds(1);
            var all = await Picture();
            s.Renderer.ShowAllForTest = false;
            var only = await Picture();
            s.Renderer.ShowAllForTest = true;
            var again = await Picture();
            s.Renderer.ShowAllForTest = false;
            double lost = Changed(all, only), noise = Changed(all, again);
            Note($"Sicht, {what}: {seen} von {known} Chunks im Blick, {few} statt {s.Renderer.MeshCount} Netze; anders {lost * 100:0.00} % der Felder, von selbst {noise * 100:0.00} %");
            if (lost <= noise + 0.002) continue;
            Fail($"Sicht, {what}: Es fehlt etwas, das man sieht ({lost * 100:0.0} % der Felder anders)");
            all.SavePng(System.IO.Path.Combine(_dir, $"sicht_{name}_alles.png"));
            only.SavePng(System.IO.Path.Combine(_dir, $"sicht_{name}_nur.png"));
        }
        s.Client.SendChat($"/tp {home.X} {home.Y + 0.2} {home.Z}".Replace(',', '.'));
        await Seconds(2);
    }

    /// <summary>Ein Bild, nachdem die Änderung von eben wirklich gezeichnet ist.</summary>
    private async Task<Image> Picture()
    {
        for (int i = 0; i < 3; i++) await Frame();
        return GetViewport().GetTexture().GetImage();
    }

    /// <summary>Anteil der Felder von 16 mal 16 Punkten, deren mittlere Farbe deutlich anders ist.</summary>
    private static double Changed(Image a, Image b)
    {
        const int field = 16;
        var (small, other) = ((Image)a.Duplicate(), (Image)b.Duplicate());
        int w = a.GetWidth() / field, h = a.GetHeight() / field, changed = 0;
        small.Resize(w, h, Image.Interpolation.Trilinear);
        other.Resize(w, h, Image.Interpolation.Trilinear);
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            Color p = small.GetPixel(x, y), q = other.GetPixel(x, y);
            if (Math.Abs(p.R - q.R) + Math.Abs(p.G - q.G) + Math.Abs(p.B - q.B) > 0.06f) changed++;
        }
        return (double)changed / (w * h);
    }
}

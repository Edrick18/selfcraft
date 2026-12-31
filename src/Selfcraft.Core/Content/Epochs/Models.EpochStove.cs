using T = Selfcraft.Core.Content.EpochTiles;

namespace Selfcraft.Core.Meshing;

public static partial class Models
{
    /// <summary>
    /// Induktionsherd: ein flacher Kasten aus gebürstetem Stahl unter einer durchgehenden schwarzen Glasplatte, darauf nur zwei aufgedruckte Kochfelder
    /// (<see cref="RangePots"/>) und ein Fadenkreuz. Vorn schräg die Bedienleiste mit Anzeige, darunter zwei Schubladen mit Griffmulde und ein Lüftungsgitter
    /// im Sockel, hinten eine niedrige Glaswand mit Bord. Eingeschaltet leuchten Ringe und Anzeige; heiß wird nur der Topf.
    /// </summary>
    private static void InductionRange(List<ModelBox> l, bool on)
    {
        int steel = Et(T.Brushed), glass = Et(T.Hob), dark = Et(T.Vent), chrome = Et(T.Chrome), ring = Et(on ? T.HobOn : T.Manganese);
        // Sockel, zurückgesetzt, mit Lüftung
        l.Add(new(1.4f, 0, 1.6f, 14.6f, 1.6f, 12.8f, dark));
        // Korpus mit senkrechten Eckleisten
        l.Add(new(0.7f, 1.6f, 1, 15.3f, 9.3f, 13.2f, steel));
        foreach (float x in (float[])[0.5f, 14.7f]) l.Add(new(x, 1.5f, 12.4f, x + 0.8f, 9.2f, 13.6f, chrome));
        // zwei Schubladen: Blende, Griffmulde, Griffleiste
        foreach (var (y0, y1) in new[] { (1.9f, 4.5f), (4.8f, 7.3f) })
        {
            l.Add(new(1.5f, y0, 13.2f, 14.5f, y1, 13.7f, steel));
            l.Add(new(3.2f, y1 - 0.75f, 13.7f, 12.8f, y1 - 0.45f, 13.95f, dark));
            l.Add(new(3, y1 - 0.5f, 13.7f, 13, y1 - 0.15f, 14.35f, chrome));
        }
        // Bedienleiste: schräg nach oben zum Koch geneigt
        l.Add(new(0.9f, 7.55f, 13, 15.1f, 9.4f, 13.75f, steel));
        l.Add(new(1.5f, 7.75f, 13.45f, 14.5f, 9.35f, 14, Et(on ? T.PanelOn : T.Panel), RotX: -14, Ox: 8, Oy: 7.75f, Oz: 13.6f));
        l.Add(new(7.6f, 7.9f, 13.95f, 8.4f, 8.2f, 14.25f, Et(on ? T.Led : T.Mask)));
        // Glasplatte mit Stahlrahmen
        l.Add(new(0.3f, 9.3f, 0.7f, 15.7f, 10.15f, 14.3f, chrome));
        l.Add(new(0.55f, 10.1f, 0.95f, 15.45f, 10.45f, 14.05f, glass));
        foreach (var pot in RangePots)
        {
            foreach (var (r, w) in ((float, float)[])[(3.05f, 0.3f), (1.25f, 0.2f)])
                for (int k = 0; k < 8; k++) // jedes zweite Stück eine Spur tiefer, sonst flimmern die Stöße
                    l.Add(new(pot.X - r * 0.4142f, 10.3f, pot.Z + r - w, pot.X + r * 0.4142f, pot.Y - 0.04f - k % 2 * 0.09f, pot.Z + r, ring, RotY: k * 45, Ox: pot.X, Oz: pot.Z));
            foreach (float s in (float[])[-1, 1]) // vier Striche des Fadenkreuzes
            {
                l.Add(new(pot.X + s * 2.05f - 0.55f, 10.4f, pot.Z - 0.1f, pot.X + s * 2.05f + 0.55f, pot.Y - 0.08f, pot.Z + 0.1f, ring));
                l.Add(new(pot.X - 0.1f, 10.4f, pot.Z + s * 2.05f - 0.55f, pot.X + 0.1f, pot.Y - 0.08f, pot.Z + s * 2.05f + 0.55f, ring));
            }
        }
        for (int i = 0; i < 5; i++) // Schieberegler vorn auf dem Glas
            l.Add(new(6 + i * 0.85f, 10.5f, 13, 6.5f + i * 0.85f, 10.62f, 13.4f, Et(on && i < 4 ? T.HobOn : T.Manganese)));
        // Glaswand, Bord und Dunstschlitz
        l.Add(new(0.8f, 10.5f, 1, 15.2f, 14.6f, 1.6f, glass));
        foreach (float x in (float[])[0.6f, 14.8f]) l.Add(new(x, 10.5f, 0.85f, x + 0.6f, 15, 1.85f, chrome));
        l.Add(new(0.5f, 14.6f, 0.8f, 15.5f, 15.2f, 2.9f, steel));
        l.Add(new(3, 14.75f, 2.9f, 13, 15.05f, 3, dark));
        // Kabel hinten
        l.Add(new(6.6f, 2.4f, 0.5f, 9.4f, 4.6f, 1, dark));
        l.Add(new(7.4f, 2.9f, 0, 8.6f, 4.1f, 0.6f, Et(T.Rubber)));
    }
}

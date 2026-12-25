using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Rutsche, Trichter und Greifer als Modelle: die Rutsche eine Holzrinne mit Seitenbrettern, Eisenrand und -spangen auf einem Holzbock,
/// dessen Beine mit dem Gefälle kürzer werden; der Trichter eine Stufenpyramide aus Dauben mit Eisenreifen, Rahmen oben und Auslauf
/// unten; der Greifer ein Arm mit Drehkranz, Ellbogen aus Eisen und Messing und Zangenbacken auf einem Sockel mit Getriebekasten.
/// Maße in Pixeln ab Blockmitte (wie <see cref="Models"/> Teil 5; +Z zeigt in Laufrichtung). Kacheln in TextureAtlas.Hand.cs. Nur das
/// Aussehen: Auswahlkasten, Anschlüsse, Bewegung (Schwenk) und Boden der Rutsche (<see cref="Chutes.Floor"/>) bleiben.
/// </summary>
public static partial class Models
{
    /// <summary>
    /// Rutsche im lokalen Rahmen. Der erste Kasten ist der Boden und liegt genau, wo <see cref="Chutes.Floor"/> ihn verlangt: oben auf der
    /// Ebene durch (0, −1,5, 0), hinten 10, vorn 3 Pixel hoch. Alles Schräge dreht um diesen Punkt um dieselbe Neigung.
    /// </summary>
    private static List<ModelBox> HandChute(int dir)
    {
        int pine = BlockRegistry.TileHandPine, beam = BlockRegistry.TileHandBeam, up = BlockRegistry.TileHandBeamUp,
            end = BlockRegistry.TileRotorTimberEnd, iron = BlockRegistry.TileHandIron;
        int floor = dir is 0 or 1 ? BlockRegistry.TileHandFloorX : BlockRegistry.TileHandFloor; // Maserung längs der Rinne
        float a = Chutes.SlopeDegrees;
        ModelBox Slope(float x0, float y0, float z0, float x1, float y1, float z1, int tile, int endTile = -1, int top = -1) =>
            new(x0, y0, z0, x1, y1, z1, tile, endTile, RotX: a, Ox: 0, Oy: -1.5f, Oz: 0, TopTile: top);
        var list = new List<ModelBox>
        {
            Slope(-5.5f, -3, -8, 5.5f, -1.5f, 8, pine, end, floor),                 // Boden
            Slope(-7, -4, -7.6f, -5.5f, 2.5f, 6.9f, pine, end, beam),               // Seitenbretter
            Slope(5.5f, -4, -7.6f, 7, 2.5f, 6.9f, pine, end, beam),
            Slope(-7.05f, 2.5f, -7.6f, -5.45f, 2.9f, 6.5f, iron),                   // Eisenleiste auf jedem Rand
            Slope(5.45f, 2.5f, -7.6f, 7.05f, 2.9f, 6.5f, iron),
        };
        // zwei Spangen unter und um die Rinne
        foreach (float z in new[] { -3.6f, 3.6f })
        {
            list.Add(Slope(-7.45f, -4.5f, z - 0.6f, 7.45f, -4.1f, z + 0.6f, iron));
            list.Add(Slope(-7.45f, -4.5f, z - 0.6f, -7.05f, 2.7f, z + 0.6f, iron));
            list.Add(Slope(7.05f, -4.5f, z - 0.6f, 7.45f, 2.7f, z + 0.6f, iron));
        }
        // hinten ein Brett als Anschlag, mit zwei Eisenstreifen auf der Rückseite
        list.Add(new ModelBox(-7, -4, -7.8f, 7, 5.4f, -6.5f, pine, end, TopTile: beam));
        list.Add(new ModelBox(-6.2f, -3.8f, -8, -5.4f, 5.2f, -7.8f, iron));
        list.Add(new ModelBox(5.4f, -3.8f, -8, 6.2f, 5.2f, -7.8f, iron));
        // Holzbock: Beine unter den Seitenbrettern, hinten hoch, vorn kurz (Oberkanten wie das Gefälle), dazu zwei Querhölzer
        foreach (float x in new[] { -7f, 5.5f })
        {
            list.Add(new ModelBox(x, -8, -6.5f, x + 1.5f, -1.2f, -5, up, end));
            list.Add(new ModelBox(x, -8, -0.75f, x + 1.5f, -3.9f, 0.75f, up, end));
            list.Add(new ModelBox(x, -8, 3.6f, x + 1.5f, -5.8f, 5.1f, up, end));
        }
        list.Add(new ModelBox(-5.5f, -5.4f, -6.3f, 5.5f, -4, -5.2f, beam, end));
        list.Add(new ModelBox(-5.5f, -7, -0.6f, 5.5f, -5.8f, 0.6f, beam, end));
        return list;
    }

    /// <summary>
    /// Trichter: vier Stufen aus Dauben (von oben nach unten schmaler), oben ein Rahmen aus vier Brettern um die Öffnung, darin dunkel
    /// das Innere, drei Eisenreifen, Eisenwinkel an den Ecken des Rahmens, unten der Auslauf aus Eisen mit Flansch. Der Block reicht
    /// von 2 bis 16 Pixel (wie der Auswahlkasten).
    /// </summary>
    private static List<ModelBox> HandHopper()
    {
        int staves = BlockRegistry.TileHandStaves, beam = BlockRegistry.TileHandBeam, end = BlockRegistry.TileRotorTimberEnd,
            inside = BlockRegistry.TileHandFunnelIn, iron = BlockRegistry.TileHandIron;
        var list = new List<ModelBox>
        {
            new(-1.5f, -6, -1.5f, 1.5f, -2.5f, 1.5f, iron),                              // Auslauf
            new(-2.6f, -3.8f, -2.6f, 2.6f, -3, 2.6f, iron),                              // Flansch
            new(-2.6f, -3, -2.6f, 2.6f, -1, 2.6f, staves, TopTile: end),                 // Stufen
            new(-3.8f, -1, -3.8f, 3.8f, 1.2f, 3.8f, staves, TopTile: end),
            new(-5.2f, 1.2f, -5.2f, 5.2f, 3.4f, 5.2f, staves, TopTile: end),
            new(-6.6f, 3.4f, -6.6f, 6.6f, 5.6f, 6.6f, staves, TopTile: inside),         // oben dunkel: das Innere
            new(-7, 5.6f, -7, 7, 8, -5, beam, end, TopTile: beam),                       // Rahmen: hinten, vorn, links, rechts
            new(-7, 5.6f, 5, 7, 8, 7, beam, end, TopTile: beam),
            new(-7, 5.6f, -5, -5, 8, 5, beam, end, TopTile: beam),
            new(5, 5.6f, -5, 7, 8, 5, beam, end, TopTile: beam),
            new(-2.95f, -2.4f, -2.95f, 2.95f, -1.6f, 2.95f, iron),                       // Reifen
            new(-5.55f, 1.8f, -5.55f, 5.55f, 2.8f, 5.55f, iron),
            new(-6.95f, 3.8f, -6.95f, 6.95f, 4.8f, 6.95f, iron),
        };
        // Eisenwinkel an den vier Ecken des Rahmens: zwei Streifen je Ecke, 0,15 Pixel dick
        foreach (float sx in new[] { -1f, 1f })
        foreach (float sz in new[] { -1f, 1f })
        {
            list.Add(Corner(sx, sz, 6.5f, 7.15f, 4.4f, 7.15f));
            list.Add(Corner(sx, sz, 4.4f, 7.15f, 6.5f, 7.15f));
        }
        return list;

        static ModelBox Corner(float sx, float sz, float x0, float x1, float z0, float z1) =>
            new(sx > 0 ? x0 : -x1, 5.8f, sz > 0 ? z0 : -z1, sx > 0 ? x1 : -x0, 7.8f, sz > 0 ? z1 : -z0, BlockRegistry.TileHandIron);
    }

    /// <summary>
    /// Sockel und Säule des Greifers: Holzkreuz, darauf eine Gusstrommel als Achteck (zwei gegeneinander gedrehte Kästen) zwischen zwei
    /// Eisenflanschen, vorn und hinten ein Messinglager, darüber die Säule mit Messingbunden. Alles bleibt innerhalb von 5,6 Pixeln
    /// um die Säule, damit der Arm mit seinen Backen (ab 5,9) beim Schwenken nirgends durchstößt.
    /// </summary>
    private static List<ModelBox> HandGrabberBody()
    {
        int beam = BlockRegistry.TileHandBeam, end = BlockRegistry.TileRotorTimberEnd, iron = BlockRegistry.TileHandIron,
            cast = BlockRegistry.TileHandCast, brass = BlockRegistry.TileBrass;
        return
        [
            new(-4.6f, -8, -3.2f, 4.6f, -6.2f, 3.2f, beam, end, TopTile: beam),             // Sockel als Kreuz
            new(-3.2f, -8, -4.6f, 3.2f, -6.2f, 4.6f, beam, end, TopTile: beam),
            new(-3.6f, -6.2f, -3.6f, 3.6f, -5.5f, 3.6f, iron),                              // unterer Flansch
            new(-2.7f, -5.5f, -2.7f, 2.7f, -2.5f, 2.7f, cast),                              // Gusstrommel als Achteck
            new(-2.7f, -5.45f, -2.7f, 2.7f, -2.55f, 2.7f, cast, RotY: 45, Ox: 0, Oz: 0),
            new(-3.6f, -2.5f, -3.6f, 3.6f, -1.8f, 3.6f, iron),                              // oberer Flansch
            new(-1.5f, -4.8f, 2.7f, 1.5f, -3.2f, 3.4f, brass),                              // Messinglager vorn und hinten
            new(-1.5f, -4.8f, -3.4f, 1.5f, -3.2f, -2.7f, brass),
            new(-1.5f, -1.8f, -1.5f, 1.5f, 4.5f, 1.5f, iron),                               // Säule als Achteck
            new(-1.5f, -1.75f, -1.5f, 1.5f, 4.45f, 1.5f, iron, RotY: 45, Ox: 0, Oz: 0),
            new(-2.2f, -1.8f, -2.2f, 2.2f, -1, 2.2f, brass),                                // Messingbund am Fuß der Säule
            new(-2.2f, 3, -2.2f, 2.2f, 3.8f, 2.2f, brass),                                  // und unter dem Lager
        ];
    }

    /// <summary>
    /// Der bewegte Arm des Greifers (ruht zur Seite, +X): Drehkranz mit Messingring, Oberarm aus Holz mit zwei Eisenspangen, Ellbogen aus
    /// Eisen mit zwei Messingscheiben als Gelenkbolzen, Unterarm aus Holz, Handgelenk und vier Zangenbacken, die unten einwärts greifen.
    /// Der letzte Kasten ist eine Backe (Test: sie greift hinten und legt vorn ab).
    /// </summary>
    private static ModelBox[] HandGrabberArm()
    {
        int beam = BlockRegistry.TileHandBeam, end = BlockRegistry.TileRotorTimberEnd, iron = BlockRegistry.TileHandIron, brass = BlockRegistry.TileBrass;
        return
        [
            new(-2.6f, -1, -2.6f, 2.6f, 1, 2.6f, iron),                 // Drehkranz
            new(-1.9f, 1, -1.9f, 1.9f, 1.6f, 1.9f, brass),
            new(2.6f, -0.8f, -1.2f, 6.2f, 1.6f, 1.2f, beam, end),       // Oberarm
            new(3.2f, -1, -1.45f, 3.9f, 1.8f, 1.45f, iron),             // Spangen
            new(5, -1, -1.45f, 5.7f, 1.8f, 1.45f, iron),
            new(6, -1.4f, -1.7f, 7.9f, 2, 1.7f, iron),                  // Ellbogen
            new(6.5f, -0.4f, -2.2f, 7.4f, 0.9f, -1.7f, brass),          // Gelenkbolzen
            new(6.5f, -0.4f, 1.7f, 7.4f, 0.9f, 2.2f, brass),
            new(6.2f, -5, -0.9f, 7.7f, -1.4f, 0.9f, beam, end),         // Unterarm
            new(5.9f, -6.1f, -1.8f, 8, -5, 1.8f, iron),                 // Handgelenk
            new(6, -7.2f, -1.8f, 7.9f, -6.1f, -1.1f, iron),             // Backen
            new(6, -7.2f, 1.1f, 7.9f, -6.1f, 1.8f, iron),
            new(6, -7.9f, -1.1f, 7.9f, -7.2f, -0.4f, iron),             // Spitzen greifen einwärts
            new(6, -7.9f, 0.4f, 7.9f, -7.2f, 1.1f, iron),
        ];
    }

    /// <summary>Quader, aus denen das Symbol von Rutsche, Trichter oder Greifer gezeichnet wird (der Greifer samt Arm in Ruhe und Wellenstummel).</summary>
    internal static IReadOnlyList<ModelBox> HandIconShape(ushort id)
    {
        var list = new List<ModelBox>(Block(id)!);
        if (Facings.Base(id) != BlockIds.Grabber) return list;
        int dir = BodyDir(id);
        foreach (var part in Driven(id)) list.AddRange(part.Boxes.Select(b => Lay(b, dir)));
        foreach (var part in Spinning(id)) list.AddRange(part.Boxes.Select(b => Lay(b, part.Dir)));
        return list;
    }
}

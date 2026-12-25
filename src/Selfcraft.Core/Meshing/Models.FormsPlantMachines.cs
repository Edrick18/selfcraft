using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Maschinenteile als Gegenstand (Gruppe „Pflanzen, Samen und lose Dinge“, siehe <c>Models.FormsPlant.cs</c>): Achse, kleines Wasserrad, Windrotor aus Holz, großer
/// Windrotor aus Eisen, Winkelgetriebe und großes Zahnrad. Das sind die Stücke, die man in der Hand hält und setzt; ihre Zustände in der Welt (Achsrichtung, Segelsätze, Ausbaustufen,
/// Paare von Seiten) sind eigene Blockkennungen und kommen nie als Gegenstand vor. Es sind Miniaturen aus denselben Stoffen wie die Modelle in der Welt
/// (Eichenholz, Eisen, Segeltuch), im Ursprung gebaut (Rad in der X-Y-Ebene, Welle entlang Z) und in die Mitte gerückt.
/// </summary>
public static partial class Models
{
    /// <summary>Holzachse: eine gedrechselte Welle mit Jahresringen an den Enden und drei Eisenmuffen.</summary>
    private static List<ModelBox> PfAxle()
    {
        int iron = BlockRegistry.TileRotorWrought, end = BlockRegistry.TileLogTop;
        return
        [
            PB(1.5f, 6.0f, 6.0f, 14.5f, 10.0f, 10.0f, BlockRegistry.TileAxle, end),
            PB(3.4f, 5.6f, 5.6f, 4.8f, 10.4f, 10.4f, iron),
            PB(7.3f, 5.6f, 5.6f, 8.7f, 10.4f, 10.4f, iron),
            PB(11.2f, 5.6f, 5.6f, 12.6f, 10.4f, 10.4f, iron),
        ];
    }

    /// <summary>
    /// Kleines Wasserrad: Welle, achteckige Nabe aus Eichenholz mit Eisenplatten, sechs Speichen (drei Latten quer durch), ein Kranz aus acht Stücken und acht Schaufeln,
    /// die über den Kranz hinausstehen; das Rad steht in der X-Y-Ebene, die Welle läuft entlang Z.
    /// </summary>
    private static List<ModelBox> PfWaterWheel()
    {
        int wood = BlockRegistry.TileRotorTimber, up = BlockRegistry.TileRotorTimberUp, end = BlockRegistry.TileRotorTimberEnd, iron = BlockRegistry.TileRotorWrought;
        var w = new List<ModelBox> { new(-1.0f, -1.0f, -4.6f, 1.0f, 1.0f, 4.6f, BlockRegistry.TileAxle, end) };
        Octagon(w, 2.5f, -2.0f, 2.0f, wood, end, wood);
        for (int k = 0; k < 3; k++) w.Add(new ModelBox(-0.55f, -4.8f, -1.1f, 0.55f, 4.8f, 1.1f, up, end).Spun(k * 60));
        const float rimIn = 4.2f, rimOut = 5.2f, chord = 2.05f;
        for (int k = 0; k < 8; k++)
        {
            w.Add(new ModelBox(-chord, rimIn, -2.0f, chord, rimOut, 2.0f, wood, end, TopTile: wood).Spun(k * 45 + 22.5f));
            w.Add(new ModelBox(-0.55f, rimOut - 0.4f, -2.0f, 0.55f, 6.1f, 2.0f, up, end).Spun(k * 45));
        }
        w.Add(new ModelBox(-1.5f, -1.5f, 2.0f, 1.5f, 1.5f, 2.5f, iron));
        w.Add(new ModelBox(-1.5f, -1.5f, -2.5f, 1.5f, 1.5f, -2.0f, iron));
        var list = new List<ModelBox>();
        Place(list, w, 8, 8, 8, 1);
        return list;
    }

    /// <summary>
    /// Windrotor: Welle, Nabe, vier Ruten, an jeder ein angestelltes Segel aus Segeltuch (um die Rute gedreht, wie die Segel in der Welt). Der kleine (Holz) hat
    /// einen achteckigen Eichenkopf mit Eisenplatte und schmale Segel; der große (Eisen) eine gegossene Nabe mit Nasenkappe, Eisenruten und breitere Segel.
    /// </summary>
    private static List<ModelBox> PfWindRotor(bool large)
    {
        int wood = BlockRegistry.TileRotorTimber, up = BlockRegistry.TileRotorTimberUp, end = BlockRegistry.TileRotorTimberEnd, iron = BlockRegistry.TileRotorWrought,
            cloth = BlockRegistry.TileSailCloth;
        var w = new List<ModelBox> { new(-0.9f, -0.9f, -3.6f, 0.9f, 0.9f, large ? 3.6f : 4.0f, BlockRegistry.TileAxle, end) };
        if (large)
        {
            Octagon(w, 2.5f, -1.8f, 2.0f, iron);
            w.Add(new ModelBox(-1.4f, -1.4f, 2.0f, 1.4f, 1.4f, 3.2f, iron));
            w.Add(new ModelBox(-0.8f, -0.8f, 3.2f, 0.8f, 0.8f, 4.2f, iron));
        }
        else
        {
            Octagon(w, 2.2f, -1.8f, 2.0f, wood, end, wood);
            w.Add(new ModelBox(-1.5f, -1.5f, 2.0f, 1.5f, 1.5f, 2.6f, iron));
        }
        float rod = large ? 6.3f : 5.8f, width = large ? 4.2f : 3.2f, pitch = large ? 18 : 22;
        for (int k = 0; k < 4; k++)
        {
            w.Add(new ModelBox(-0.5f, 1.8f, -0.55f, 0.5f, rod, 0.55f, large ? iron : up, end).Spun(k * 90));
            w.Add(new ModelBox(0.5f, 2.4f, -0.25f, 0.5f + width, rod - 0.3f, 0.25f, cloth, RotY: pitch).Spun(k * 90));
        }
        var list = new List<ModelBox>();
        Place(list, w, 8, 8, 8, 1);
        return list;
    }

    /// <summary>
    /// Winkelgetriebe: zwei Zahnräder aus Eichenholz im rechten Winkel (das eine steht in der X-Y-Ebene, das andere in der Y-Z-Ebene), jedes auf einer Welle, die Zähne greifen an
    /// der Ecke ineinander.
    /// </summary>
    private static List<ModelBox> PfAngledGear()
    {
        int planks = BlockRegistry.TilePlanks, axle = BlockRegistry.TileAxle, end = BlockRegistry.TileLogTop;
        var g = new List<ModelBox>
        {
            new(-3.4f, -3.4f, -3.9f, 3.4f, 3.4f, -2.1f, planks),
            new(-3.4f, -3.4f, -3.9f, 3.4f, 3.4f, -2.1f, planks, RotZ: 45),
            new(-1.0f, -1.0f, -2.1f, 1.0f, 1.0f, 3.4f, axle, end),
            new(2.1f, -3.4f, -3.4f, 3.9f, 3.4f, 3.4f, planks),
            new(2.1f, -3.4f, -3.4f, 3.9f, 3.4f, 3.4f, planks, RotX: 45),
            new(3.9f, -1.0f, -1.0f, 6.4f, 1.0f, 1.0f, axle, end),
        };
        for (int k = 0; k < 8; k++)
        {
            g.Add(new ModelBox(-0.8f, 3.2f, -3.9f, 0.8f, 5.2f, -2.1f, planks, RotZ: k * 45 + 22.5f));
            g.Add(new ModelBox(2.1f, 3.2f, -0.8f, 3.9f, 5.2f, 0.8f, planks, RotX: k * 45 + 22.5f));
        }
        var list = new List<ModelBox>();
        Place(list, g, 8, 8, 8, 1);
        return list;
    }

    /// <summary>Großes Zahnrad: waagerecht, eine achteckige Scheibe aus Eichenbrettern mit zwölf Zähnen, eine Nabe und die Welle senkrecht durch die Mitte (oben und unten heraus).</summary>
    private static List<ModelBox> PfLargeGear()
    {
        int planks = BlockRegistry.TilePlanks, axle = BlockRegistry.TileAxle, end = BlockRegistry.TileLogTop;
        const float r = 4.4f, half = r * 0.4142f;
        var g = new List<ModelBox> { new(-0.9f, -5.4f, -0.9f, 0.9f, 5.4f, 0.9f, axle, end) };
        for (int k = 0; k < 4; k++) g.Add(new ModelBox(-r, -0.9f, -half, r, 0.9f, half, planks, RotY: k * 45));
        for (int k = 0; k < 12; k++) g.Add(new ModelBox(-0.85f, -0.9f, r - 0.3f, 0.85f, 0.9f, r + 1.4f, planks, RotY: k * 30));
        g.Add(new ModelBox(-1.7f, -2.2f, -1.7f, 1.7f, 2.2f, 1.7f, planks));
        g.Add(new ModelBox(-1.7f, -2.2f, -1.7f, 1.7f, 2.2f, 1.7f, planks, RotY: 45));
        var list = new List<ModelBox>();
        Place(list, g, 8, 8, 8, 1);
        return list;
    }
}

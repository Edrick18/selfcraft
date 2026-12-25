using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Alte Truhen (<see cref="RuinChests"/>) als Modelle. Jede Epoche baut anders, damit man schon an der Form sieht, wie alt ein Fund ist:
/// Steinzeit eine Kiste aus gespaltenen Stämmen, mit Fellbändern und Bastknoten gebunden; Kupfer- und Bronzezeit die Truhe mit
/// gewölbtem Deckel und Metallbändern (Bronze mit breiteren Bändern und Nagelreihe); Eisenzeit mit schweren Eckwinkeln und Riegel;
/// Mechanik mit Doppelbändern, großen Nieten und Fassscharnieren; Industrie ein Kasten aus Stahlblech mit flachem Deckel, Winkelstahl,
/// Tragegriffen und Vorhängeschloss. Die reiche Truhe trägt den blanken Beschlag (Platte vorn, Eckkappen) in der Kachel
/// <see cref="RuinChests.FittingTile"/>. Maße in Pixeln (0–16), Vorderseite ist +Z (Süden); Kacheln in TextureAtlas.RuinChests.cs, wo die
/// Bänder auf den Bohlen (Spalten 8–11 und 21–24) dieselbe Lage haben wie hier.
/// </summary>
public static partial class Models
{
    private static List<ModelBox> RuinChestModel(ushort id)
    {
        var epoch = RuinChests.EpochOf(id);
        bool rich = RuinChests.RichOf(id);
        int wall = RuinChests.WallTile(epoch), lid = RuinChests.LidTile(epoch), band = RuinChests.BandTile(epoch), fit = RuinChests.FittingTile(epoch);
        var b = new List<ModelBox>();
        switch (epoch)
        {
            case Epoch.Stone: RuinStoneChest(b, wall, lid, band, rich ? fit : -1); break;
            case Epoch.Industry: RuinSteelChest(b, wall, lid, band, rich ? fit : -1); break;
            default: RuinBoundChest(b, epoch, wall, lid, band, rich ? fit : -1); break;
        }
        return b;
    }

    /// <summary>Platte vorn mit dem Zeichen (Mitte bei x = 8, y = 6,5) und vier Eckkappen am Kasten, alles in der Kachel des Beschlags.</summary>
    private static void RuinFittings(List<ModelBox> b, int fit, float top, float caps)
    {
        b.Add(new ModelBox(5.2f, 3.6f, 13.5f, 10.8f, 9.4f, 14.2f, fit));
        foreach (float x in new[] { 0.8f, 13.4f })
        foreach (float z in new[] { 1.8f, 12.2f })
            b.Add(new ModelBox(x, top - caps, z, x + 1.8f, top, z + 2f, fit));
    }

    /// <summary>Steinzeit: Kiste aus gespaltenen Stämmen, mit zwei Fellbändern rundum gebunden und Bastknoten; ein Strick hält den Deckel.</summary>
    private static void RuinStoneChest(List<ModelBox> b, int wall, int lid, int band, int fit)
    {
        int rope = BlockRegistry.TileRope;
        b.Add(new ModelBox(1.6f, 0.6f, 2.6f, 14.4f, 9, 13.4f, wall, TopTile: BlockRegistry.TilePlanks));
        b.Add(new ModelBox(1.3f, 0, 2.2f, 2.6f, 2.2f, 3.6f, wall)); // grobe Eckpfosten, unten übergehend
        b.Add(new ModelBox(13.4f, 0, 2.2f, 14.7f, 2.2f, 3.6f, wall));
        b.Add(new ModelBox(1.3f, 0, 12.4f, 2.6f, 2.2f, 13.8f, wall));
        b.Add(new ModelBox(13.4f, 0, 12.4f, 14.7f, 2.2f, 13.8f, wall));
        b.Add(new ModelBox(1.3f, 9, 2.3f, 14.7f, 10.6f, 13.7f, wall, TopTile: lid)); // Deckel, nur leicht gewölbt: zwei Lagen
        b.Add(new ModelBox(1.6f, 10.6f, 3.2f, 14.4f, 11.9f, 12.8f, wall, TopTile: lid));
        foreach (float x in new[] { 4.2f, 10.6f })
        {
            b.Add(new ModelBox(x, 1.3f, 2.3f, x + 1.4f, 9, 13.7f, band)); // Fellband um den Kasten
            b.Add(new ModelBox(x, 9, 2.1f, x + 1.4f, 10.7f, 13.9f, band)); // und über den Deckel
            b.Add(new ModelBox(x, 10.6f, 3, x + 1.4f, 12, 13, band));
            b.Add(new ModelBox(x - 0.3f, 7.2f, 13.7f, x + 1.7f, 9, 14.6f, rope)); // Bastknoten vorn
            b.Add(new ModelBox(x + 0.1f, 5.4f, 13.7f, x + 0.9f, 7.2f, 14.3f, rope)); // das lose Ende
        }
        b.Add(new ModelBox(6.6f, 9.6f, 13.4f, 9.4f, 10.8f, 14.4f, rope)); // Strick über die Kante
        if (fit < 0) return;
        b.Add(new ModelBox(5.2f, 3.6f, 13.7f, 10.8f, 9.4f, 14.3f, fit)); // Knochenplatte mit Ochsersonne
        foreach (float x in new[] { 0.9f, 13.5f })
            b.Add(new ModelBox(x, 7.6f, 12.4f, x + 1.6f, 10, 14.2f, fit)); // zwei Knochenkappen vorn
    }

    /// <summary>Kupfer-, Bronze-, Eisenzeit und Mechanik: der Bohlenkasten mit gewölbtem Deckel und Metallbändern.</summary>
    private static void RuinBoundChest(List<ModelBox> b, Epoch epoch, int wall, int lid, int band, int fit)
    {
        bool bronze = epoch == Epoch.Bronze, iron = epoch == Epoch.Iron, machine = epoch == Epoch.Mechanics;
        float corner = iron || machine ? 1.8f : 1.4f, strap = bronze ? 1.6f : machine ? 2.4f : 1.2f, rim = bronze || iron ? 1.6f : machine ? 2 : 1.2f;
        b.Add(new ModelBox(1.4f, 0.6f, 2.4f, 14.6f, 9, 13.6f, wall, TopTile: BlockRegistry.TilePlanks));
        foreach (float x in new[] { 1f, 15f - corner })
        foreach (float z in new[] { 2f, 14f - corner })
            b.Add(new ModelBox(x, 0, z, x + corner, 9.2f, z + corner, band)); // Eckwinkel, zugleich die Füße
        b.Add(new ModelBox(1.1f, 0.2f, 2.1f, 14.9f, 1.3f, 13.9f, band)); // Fußband
        b.Add(new ModelBox(1, 9.4f - rim / 2, 2, 15, 9.4f + rim / 2, 14, band)); // Band am Deckelrand
        if (machine)
        {
            b.Add(new ModelBox(1.3f, 9.8f, 2.3f, 14.7f, 11.2f, 13.7f, wall, TopTile: lid)); // Deckel: zwei Stufen, flacher
            b.Add(new ModelBox(1.3f, 11.2f, 3.4f, 14.7f, 12.6f, 12.6f, wall, TopTile: lid));
        }
        else
        {
            b.Add(new ModelBox(1.3f, 10, 2.3f, 14.7f, 11.6f, 13.7f, wall, TopTile: lid)); // Deckel in drei Stufen
            b.Add(new ModelBox(1.3f, 11.6f, 3.2f, 14.7f, 12.8f, 12.8f, wall, TopTile: lid));
            b.Add(new ModelBox(1.3f, 12.8f, 4.8f, 14.7f, 13.7f, 11.2f, wall, TopTile: lid));
        }
        float top = machine ? 12.6f : 13.7f;
        foreach (float x in new[] { 4.2f, 10.6f })
        {
            float w = strap;
            float x0 = x - (w - 1.2f) / 2;
            b.Add(new ModelBox(x0, 1.3f, 2.1f, x0 + w, 8.8f, 13.9f, band)); // Band am Kasten, vorn und hinten
            if (machine)
            {
                b.Add(new ModelBox(x0, 9.8f, 2, x0 + w, 11.4f, 14, band));
                b.Add(new ModelBox(x0, 11.4f, 3.1f, x0 + w, top, 12.9f, band));
                for (float y = 2.4f; y < 8.4f; y += 2.2f) // große Nieten vorn
                    b.Add(new ModelBox(x0 + w / 2 - 0.5f, y, 13.9f, x0 + w / 2 + 0.5f, y + 1, 14.5f, band));
            }
            else
            {
                b.Add(new ModelBox(x0, 10, 2, x0 + w, 11.9f, 14, band)); // und über die Stufen des Deckels
                b.Add(new ModelBox(x0, 11.9f, 2.9f, x0 + w, 13.1f, 13.1f, band));
                b.Add(new ModelBox(x0, 13.1f, 4.5f, x0 + w, 14, 11.5f, band));
                if (bronze) // Nagelreihe auf dem Band
                    for (float y = 2.2f; y < 8.2f; y += 2)
                        b.Add(new ModelBox(x0 + w / 2 - 0.4f, y, 13.9f, x0 + w / 2 + 0.4f, y + 0.8f, 14.4f, band));
            }
            float hinge = machine ? 1.2f : 0.4f; // Scharniere hinten, bei der Mechanik als dicke Fässer
            b.Add(new ModelBox(x0 - hinge, 8.4f, machine ? 0.8f : 1.2f, x0 + w + hinge, 10.8f, 2.4f, band));
        }
        // Griffhalter durch den Kasten und Griffe an den Seiten
        b.Add(new ModelBox(0.9f, 5.2f, 5.2f, 15.1f, 7.2f, 6.2f, band));
        b.Add(new ModelBox(0.9f, 5.2f, 9.8f, 15.1f, 7.2f, 10.8f, band));
        b.Add(new ModelBox(0.3f, 5.6f, 5.6f, 15.7f, 6.6f, 10.4f, band));
        if (fit >= 0)
        {
            RuinFittings(b, fit, 9.6f, 2.2f);
            b.Add(new ModelBox(7.2f, 9.2f, 14, 8.8f, 11.4f, 14.8f, band)); // Riegel über der Platte
            return;
        }
        // Schlossblech mit Überfalle und Schlüsselloch (bei Eisen und Mechanik größer)
        float lw = iron || machine ? 2.1f : 1.7f;
        b.Add(new ModelBox(8 - lw, 5.4f, 13.5f, 8 + lw, 9.6f, 14.4f, band));
        b.Add(new ModelBox(7.3f, 8.2f, 14, 8.7f, 11.2f, 14.8f, band));
        b.Add(new ModelBox(7.6f, 6.4f, 14.2f, 8.4f, 7.6f, 14.7f, BlockRegistry.TileStoreIron));
    }

    /// <summary>Industrie: Kasten aus Stahlblech mit flachem Deckel, Winkelstahl an den Kanten, Tragegriffen und Vorhängeschloss.</summary>
    private static void RuinSteelChest(List<ModelBox> b, int wall, int lid, int band, int fit)
    {
        b.Add(new ModelBox(1, 0.6f, 2, 15, 9.4f, 14, wall, TopTile: lid));
        b.Add(new ModelBox(0.8f, 9.4f, 1.8f, 15.2f, 11.6f, 14.2f, wall, TopTile: lid)); // Deckel, flach, ragt über
        b.Add(new ModelBox(0.6f, 9.1f, 1.6f, 15.4f, 9.9f, 14.4f, band)); // Deckelrand
        foreach (float x in new[] { 0.7f, 14.3f }) // Winkelstahl an den senkrechten Kanten
        foreach (float z in new[] { 1.7f, 13.3f })
            b.Add(new ModelBox(x, 0, z, x + 1, 9.4f, z + 1, band));
        b.Add(new ModelBox(0.8f, 0, 1.8f, 15.2f, 1.2f, 14.2f, band)); // Sockelwinkel
        b.Add(new ModelBox(7.2f, 9.9f, 2, 8.8f, 11.9f, 14, band)); // Rippe über den Deckel
        foreach (float x in new[] { 3.2f, 12.8f }) // Tragegriffe seitlich
        {
            b.Add(new ModelBox(0.2f, 6.4f, x - 0.5f, 1.2f, 7.4f, x + 0.5f, band));
            b.Add(new ModelBox(0.2f, 5.4f, x - 0.5f, 0.8f, 7.6f, x + 0.5f, band));
            b.Add(new ModelBox(14.8f, 6.4f, x - 0.5f, 15.8f, 7.4f, x + 0.5f, band));
            b.Add(new ModelBox(15.2f, 5.4f, x - 0.5f, 15.8f, 7.6f, x + 0.5f, band));
        }
        if (fit >= 0)
        {
            RuinFittings(b, fit, 9.4f, 1.8f);
            b.Add(new ModelBox(7.2f, 9.2f, 14.1f, 8.8f, 11.4f, 14.9f, band)); // Riegel
            return;
        }
        b.Add(new ModelBox(6.3f, 7, 14, 9.7f, 10, 14.7f, band)); // Riegelblech
        b.Add(new ModelBox(7, 4.6f, 14.7f, 9, 7, 15.4f, BlockRegistry.TileStoreIron)); // Vorhängeschloss
        b.Add(new ModelBox(7.5f, 6.9f, 14.7f, 8.5f, 8.2f, 15.1f, band)); // Bügel
    }
}

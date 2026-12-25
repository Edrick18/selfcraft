using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

public static partial class Models
{
    /// <summary>
    /// Schlaf, Teil 1: ein Schlafsack, flach ausgebreitet, zwei Blöcke lang. Nach Norden gebaut: das Kopfteil mit Kapuze und Kissen liegt bei
    /// z = 0, das Fußteil dahinter (der Block südlich davon) läuft über die gemeinsame Kante weiter und endet rund; beide drehen mit der
    /// Richtung. Je besser der Sack, desto dicker ist er.
    /// </summary>
    private static ModelBox[] Bedroll(ushort block)
    {
        var spot = Sleeping.Of(block)!;
        if (spot.Epoch > 0) return EpochSleeper(block, spot); // Betten je Epoche (Models.SleepEpoch.cs)
        if (spot.SetsSpawn) return Bed(block, spot.Key == "feather_bed" ? 1 : 0);
        int tier = Array.IndexOf(Sleeping.Spots, spot);
        int body = tier switch { 0 => BlockRegistry.TileStrawMat, 1 => BlockRegistry.TileFurPelt, _ => BlockRegistry.TileQuilt };
        int pillow = tier switch { 0 => BlockRegistry.TileStrawMat, 1 => BlockRegistry.TileQuilt, _ => BlockRegistry.TileQuilt };
        float h = spot.Surface;
        int band = BlockRegistry.TileSkepHole; // ein dunkles Band um den Sack
        if (Sleeping.IsHead(block))
            return TurnBoxes(Facings.Of(block),
            [
                new(2, 0, 5, 14, h, 16, body),                          // der Sack
                new(3.5f, h - 0.6f, 1, 12.5f, h + 1.2f, 6, pillow),     // das Kissen am Kopfende
                new(2.4f, 0, 1.5f, 13.6f, h - 0.6f, 5, pillow),         // die Kapuze, etwas flacher
            ]);
        return TurnBoxes(Facings.Of(block),
        [
            new(2, 0, 0, 14, h, 13.5f, body),                           // der Sack läuft weiter
            new(2.8f, 0, 13.5f, 13.2f, h - 0.8f, 15.2f, body),          // das Fußende, abgerundet
            new(2, h, 7.5f, 14, h + 0.4f, 8.3f, band),                  // ein Band um die Mitte, dunkel
        ]);
    }

    /// <summary>
    /// Schlaf, Teil 2: ein Bett aus zwei Blöcken. Nach Norden gebaut: das Kopfteil liegt bei z = 0 und trägt Kopfbrett und Kissen, das Fußteil
    /// dahinter (der Block südlich davon) das Fußbrett; beide drehen mit der Richtung und gehen an der Blockkante ineinander über. Das Strohbett
    /// ist ein niedriger Rahmen aus Ästen (ohne Säge, also ohne Bretter) mit Strohmatratze, das Federbett hat ein hohes Kopfbrett, eine Federmatratze und eine Fellecke als Decke.
    /// </summary>
    private static ModelBox[] Bed(ushort block, int kind)
    {
        int plank = kind == 1 ? BlockRegistry.TilePlanks : BlockRegistry.TileLogSide, quilt = BlockRegistry.TileQuilt, straw = BlockRegistry.TileStrawMat, fur = BlockRegistry.TileFurPelt, cord = BlockRegistry.TileRope;
        bool feather = kind == 1, head = Sleeping.IsHead(block);
        var parts = new List<ModelBox>();
        // zwei Pfosten am äußeren Ende und der Rahmen über die ganze Länge des Blocks
        float legZ0 = head ? 0.5f : 13.5f;
        parts.Add(new(0.5f, 0, legZ0, 2.5f, 4, legZ0 + 2, plank));
        parts.Add(new(13.5f, 0, legZ0, 15.5f, 4, legZ0 + 2, plank));
        parts.Add(new(0.5f, 4, head ? 0.5f : 0, 15.5f, 6, head ? 16 : 15.5f, plank));
        if (feather)
        {
            parts.Add(new(0.5f, 6, head ? 1.2f : 0, 15.5f, 11, head ? 16 : 14.8f, quilt));    // dicke Federmatratze
            if (head) parts.Add(new(1.5f, 11, 1.8f, 14.5f, 12.4f, 7, quilt));                  // Kissen
            else parts.Add(new(0.5f, 11, 0, 15.5f, 11.8f, 10, fur));                           // die Decke liegt auf der unteren Hälfte
            parts.Add(head ? new(0.5f, 6, 0, 15.5f, 16, 1.2f, plank) : new(0.5f, 6, 14.8f, 15.5f, 10, 16, plank)); // hohes Kopfbrett, niedriges Fußbrett
        }
        else
        {
            // eine dicke Strohmatratze, oben lose aufgeschüttet und schmaler (wie ein Sack, der sich wölbt), quer von zwei Schnüren gehalten
            parts.Add(new(1.2f, 6, head ? 1.5f : 0, 14.8f, 9.6f, head ? 16 : 14.5f, straw));
            parts.Add(new(2.2f, 9.6f, head ? 2.4f : 0, 13.8f, 10.8f, head ? 16 : 13.6f, straw));
            parts.Add(new(1.1f, 7.4f, head ? 8 : 5, 14.9f, 8.0f, head ? 8.8f : 5.8f, cord));
            if (head) parts.Add(new(3, 10.8f, 2.8f, 13, 12.4f, 8, straw));                    // Strohkissen
            parts.Add(head ? new(0.5f, 6, 0.5f, 15.5f, 10, 1.5f, plank) : new(0.5f, 6, 14.5f, 15.5f, 9, 15.5f, plank));
        }
        return TurnBoxes(Facings.Of(block), parts);
    }
}

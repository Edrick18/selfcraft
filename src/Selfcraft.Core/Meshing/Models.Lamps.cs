using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Lampen je Epoche (siehe <see cref="Lamps"/>). Gebaut wird mit der Wand im Norden (z = 0), gedreht mit <see cref="TurnBoxes"/>; die
/// Flammen zeichnet das Spiel bewegt darüber (<see cref="LampFlames"/> gibt die Fußpunkte, passend zu den Dochten hier).
/// </summary>
public static partial class Models
{
    /// <summary>Eine Kerze mit Docht: Fuß bei (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>), die Flamme sitzt bei y + Höhe + 0,8.</summary>
    private static void Candle(List<ModelBox> list, float x, float y, float z, float height, float width = 2)
    {
        float h = width / 2;
        list.Add(new(x - h, y, z - h, x + h, y + height, z + h, BlockRegistry.TileWax));
        list.Add(new(x - 0.3f, y + height, z - 0.3f, x + 0.3f, y + height + 0.8f, z + 0.3f, BlockRegistry.TileCharred));
    }

    private static void Slab(List<ModelBox> list, float x0, float y0, float z0, float x1, float y1, float z1, int tile) =>
        list.Add(new(x0, y0, z0, x1, y1, z1, tile));

    /// <summary>Vier dünne Stäbe an den Ecken eines Gehäuses (Laterne).</summary>
    private static void Cage(List<ModelBox> list, float x0, float y0, float z0, float x1, float y1, float z1, int tile, float bar = 0.7f)
    {
        foreach (var x in new[] { x0, x1 - bar })
        foreach (var z in new[] { z0, z1 - bar })
            Slab(list, x, y0, z, x + bar, y1, z + bar, tile);
    }

    /// <summary>Laternengehäuse mit Boden, Stäben, Deckel und Aufsatz, Mitte bei (<paramref name="cz"/>), Boden bei <paramref name="y"/>.</summary>
    private static void Lantern(List<ModelBox> list, float y, float cz, int metal, Lining lining = Lining.None)
    {
        if (lining != Lining.None)
        {
            // Futterblech: innen am Boden und unter dem Deckel, dazu ein niedriger Rand ringsum zwischen den Stäben
            int sheet = Lanterns.TileOf(Lanterns.MetalOf(lining));
            Slab(list, 5.9f, y + 1, cz - 2.1f, 10.1f, y + 1.3f, cz + 2.1f, sheet);
            Slab(list, 5.3f, y + 6.6f, cz - 2.7f, 10.7f, y + 7, cz + 2.7f, sheet);
            foreach (float side in new[] { cz - 2.6f, cz + 2.2f }) Slab(list, 5.9f, y + 1, side, 10.1f, y + 2.6f, side + 0.4f, sheet);
            foreach (float side in new[] { 5.4f, 10.2f }) Slab(list, side, y + 1, cz - 2.1f, side + 0.4f, y + 2.6f, cz + 2.1f, sheet);
            Slab(list, 7.2f, y + 9, cz - 0.8f, 8.8f, y + 9.4f, cz + 0.8f, sheet); // Kappe
        }
        Slab(list, 5, y, cz - 3, 11, y + 1, cz + 3, metal);
        Cage(list, 5.2f, y + 1, cz - 2.8f, 10.8f, y + 7, cz + 2.8f, metal);
        Slab(list, 5, y + 7, cz - 3, 11, y + 8, cz + 3, metal);
        Slab(list, 6.5f, y + 8, cz - 1.5f, 9.5f, y + 9, cz + 1.5f, metal);
        Candle(list, 8, y + 1, cz, 2.6f); // niedrig, sonst steckt die Flamme im Deckel
    }

    /// <summary>
    /// Kleine Laterne: Fußring, schmale Bodenplatte, vier dünne Stäbe mit einem Reif auf halber Höhe, gestuftes Dach mit Rauchloch. Sechseinhalb Pixel hoch.
    /// </summary>
    private static void SmallLantern(List<ModelBox> list, float y, float cz, int metal, Lining lining)
    {
        Slab(list, 6.7f, y, cz - 1.3f, 9.3f, y + 0.5f, cz + 1.3f, metal);
        Slab(list, 6, y + 0.5f, cz - 2, 10, y + 1.2f, cz + 2, metal);
        Cage(list, 6.1f, y + 1.2f, cz - 1.9f, 9.9f, y + 4.6f, cz + 1.9f, metal, 0.45f);
        foreach (float z in new[] { cz - 1.95f, cz + 1.65f }) Slab(list, 6.55f, y + 2.9f, z, 9.45f, y + 3.2f, z + 0.3f, metal); // Reif
        foreach (float x in new[] { 6.05f, 9.65f }) Slab(list, x, y + 2.9f, cz - 1.45f, x + 0.3f, y + 3.2f, cz + 1.45f, metal);
        Slab(list, 5.7f, y + 4.6f, cz - 2.3f, 10.3f, y + 5.2f, cz + 2.3f, metal);
        Slab(list, 6.6f, y + 5.2f, cz - 1.4f, 9.4f, y + 5.9f, cz + 1.4f, metal);
        Slab(list, 7.3f, y + 5.9f, cz - 0.7f, 8.7f, y + 6.5f, cz + 0.7f, metal);
        if (lining != Lining.None)
        {
            // Futterblech: innen am Boden, als niedriger Rand und unter dem Dach
            int sheet = Lanterns.TileOf(Lanterns.MetalOf(lining));
            Slab(list, 6.6f, y + 1.2f, cz - 1.4f, 9.4f, y + 1.4f, cz + 1.4f, sheet);
            foreach (float z in new[] { cz - 1.8f, cz + 1.5f }) Slab(list, 6.6f, y + 1.2f, z, 9.4f, y + 2.3f, z + 0.3f, sheet);
            foreach (float x in new[] { 6.2f, 9.5f }) Slab(list, x, y + 1.2f, cz - 1.4f, x + 0.3f, y + 2.3f, cz + 1.4f, sheet);
            Slab(list, 6.6f, y + 4.3f, cz - 1.4f, 9.4f, y + 4.6f, cz + 1.4f, sheet);
            Slab(list, 6.9f, y + 5.9f, cz - 1.1f, 9.1f, y + 6.15f, cz + 1.1f, sheet);
        }
        Candle(list, 8, y + 1.2f, cz, 1.3f, 1.4f);
    }

    /// <summary>Grubenlampe: Ölbehälter, enges Schutzgitter, Kamin; der Docht kommt aus dem Behälter.</summary>
    private static void MinerLamp(List<ModelBox> list, float y, float cz, int metal)
    {
        Slab(list, 5, y, cz - 3, 11, y + 3, cz + 3, metal);
        Cage(list, 5.5f, y + 3, cz - 2.5f, 10.5f, y + 9, cz + 2.5f, metal, 0.6f);
        foreach (var (x, z) in new[] { (7.7f, cz - 2.5f), (7.7f, cz + 1.9f), (5.5f, cz - 0.3f), (9.9f, cz - 0.3f) })
            Slab(list, x, y + 3, z, x + 0.6f, y + 9, z + 0.6f, metal);
        Slab(list, 5, y + 6, cz - 3, 11, y + 6.5f, cz - 2.5f, metal); // Reif vorn und hinten
        Slab(list, 5, y + 6, cz + 2.5f, 11, y + 6.5f, cz + 3, metal);
        Slab(list, 5, y + 9, cz - 3, 11, y + 10, cz + 3, metal);
        Slab(list, 6.5f, y + 10, cz - 1.5f, 9.5f, y + 11, cz + 1.5f, metal);
        Slab(list, 7.6f, y + 3, cz - 0.4f, 8.4f, y + 4, cz + 0.4f, BlockRegistry.TileCharred);
    }

    /// <summary>Bügel über einer stehenden Laterne.</summary>
    private static void Bail(List<ModelBox> list, float y, float cz, int metal, float half = 1.6f)
    {
        Slab(list, 8 - half, y, cz - 0.4f, 8 - half + 0.6f, y + 2, cz + 0.4f, metal);
        Slab(list, 8 + half - 0.6f, y, cz - 0.4f, 8 + half, y + 2, cz + 0.4f, metal);
        Slab(list, 8 - half, y + 2, cz - 0.4f, 8 + half, y + 2.6f, cz + 0.4f, metal);
    }

    private static IReadOnlyList<ModelBox> Lamp(ushort id)
    {
        var kind = Lamps.Of(id)!;
        var (mount, facing, top) = Lamps.Placement(id);
        var list = new List<ModelBox>();
        int metal = Lamps.TileOf(kind);
        int wax = BlockRegistry.TileWax, charred = BlockRegistry.TileCharred;
        switch (kind.Shape, mount)
        {
            case ("candle", _) when Lamps.IsBunch(id):
                foreach (var (x, z, height) in Lamps.BunchSpots.Take(Lamps.BunchCount(id)))
                {
                    Slab(list, x - 1.4f, 0, z - 1.4f, x + 1.4f, 0.5f, z + 1.4f, wax); // jede in ihrem Wachsfleck
                    Candle(list, x, 0.5f, z, height, 1.8f);
                }
                break;
            case ("candle", _):
                Slab(list, 6.4f, 0, 6.4f, 9.6f, 0.6f, 9.6f, wax); // Wachsfleck
                Candle(list, 8, 0.6f, 8, 5.6f);
                break;

            case ("candlestick", Mount.Floor):
                Slab(list, 5, 0, 5, 11, 1, 11, metal);
                Slab(list, 7.3f, 1, 7.3f, 8.7f, 5, 8.7f, metal);
                Slab(list, 6.3f, 5, 6.3f, 9.7f, 6, 9.7f, metal);
                Slab(list, 9.7f, 2.4f, 7.6f, 12, 3.2f, 8.4f, metal); // Griff
                Slab(list, 11.2f, 0.6f, 7.6f, 12, 2.4f, 8.4f, metal);
                Candle(list, 8, 6, 8, 4);
                break;

            case ("candlestick", _):
                Slab(list, 6, 3, 0, 10, 11, 0.8f, metal); // Wandblech
                Slab(list, 7.3f, 6, 0.8f, 8.7f, 7, 4.5f, metal);
                Slab(list, 6.3f, 7, 3.3f, 9.7f, 8, 6.7f, metal);
                Candle(list, 8, 8, 5, 4);
                break;

            case ("copper_lamp", Mount.Floor):
                Slab(list, 5.5f, 0, 6, 10, 0.8f, 10, metal);           // Fuß und Stiel
                Slab(list, 7, 0.8f, 7.2f, 8.6f, 2.2f, 8.8f, metal);
                Slab(list, 4.5f, 2.2f, 5.6f, 11, 4.8f, 10.4f, metal);  // Bauch mit Deckel und Knauf
                Slab(list, 5.8f, 4.8f, 6.4f, 9.6f, 5.6f, 9.6f, metal);
                Slab(list, 7.2f, 5.6f, 7.4f, 8.4f, 6.6f, 8.6f, metal);
                Slab(list, 11, 3, 7, 13, 4.4f, 9, metal);              // Schnabel, ansteigend
                Slab(list, 13, 3.8f, 7.3f, 14.8f, 5.2f, 8.7f, metal);
                Slab(list, 2.2f, 2.6f, 7.4f, 3, 6, 8.6f, metal);       // Henkel
                Slab(list, 3, 5.2f, 7.4f, 4.6f, 6, 8.6f, metal);
                Slab(list, 3, 2.6f, 7.4f, 4.5f, 3.4f, 8.6f, metal);
                Slab(list, 13.6f, 5.2f, 7.6f, 14.4f, 6.2f, 8.4f, charred);
                break;

            case ("copper_lamp", _):
                Slab(list, 4.5f, 4, 4.5f, 11.5f, 7, 11.5f, metal);
                Slab(list, 6, 3, 6, 10, 4, 10, metal);
                foreach (var x in new[] { 4.8f, 10.6f }) Slab(list, x, 7, 7.7f, x + 0.6f, 11, 8.3f, metal); // Ketten
                Slab(list, 4.8f, 11, 7.7f, 11.2f, 11.6f, 8.3f, metal);
                Slab(list, 7.6f, 11.6f, 7.6f, 8.4f, 16, 8.4f, metal);
                Slab(list, 7.6f, 7, 7.6f, 8.4f, 8.2f, 8.4f, charred);
                break;

            case ("sconce", _):
                Slab(list, 5, 4, 0, 11, 12, 0.8f, metal); // Schild
                Slab(list, 6, 3, 0, 10, 4, 0.8f, metal);
                Slab(list, 6, 12, 0, 10, 13, 0.8f, metal);
                Slab(list, 7.3f, 5, 0.8f, 8.7f, 6, 4.5f, metal);
                Slab(list, 5.5f, 6, 2.5f, 10.5f, 7, 7, metal); // Schale
                Candle(list, 8, 7, 4.7f, 4);
                break;

            case ("candelabrum", _):
                Slab(list, 4.5f, 0, 4.5f, 11.5f, 1.2f, 11.5f, metal);
                Slab(list, 7.2f, 1.2f, 7.2f, 8.8f, 10, 8.8f, metal);
                Slab(list, 2.5f, 6.5f, 7.4f, 13.5f, 7.6f, 8.6f, metal); // Arme
                foreach (var x in new[] { 3.1f, 12.9f })
                {
                    Slab(list, x - 0.6f, 7.6f, 7.4f, x + 0.6f, 8.8f, 8.6f, metal);
                    Slab(list, x - 1.2f, 8.8f, 6.8f, x + 1.2f, 9.5f, 9.2f, metal);
                    Candle(list, x, 9.5f, 8, 3, 1.6f);
                }
                Slab(list, 6.8f, 10, 6.8f, 9.2f, 10.7f, 9.2f, metal);
                Candle(list, 8, 10.7f, 8, 3, 1.6f);
                break;

            case ("iron_lantern", Mount.Floor):
                Lantern(list, 0, 8, metal, kind.Lining);
                Bail(list, 9, 8, metal);
                break;

            case ("iron_lantern", Mount.Wall):
                Slab(list, 6.5f, 11, 0, 9.5f, 15.5f, 0.8f, metal);
                Slab(list, 7.5f, 13, 0.8f, 8.5f, 14, 5.5f, metal); // Arm
                Slab(list, 7.6f, 12, 4.6f, 8.4f, 13, 5.4f, metal);
                Lantern(list, 3, 5, metal, kind.Lining);
                break;

            case ("iron_lantern", _):
                Lantern(list, 4, 8, metal, kind.Lining);
                Slab(list, 7.6f, 13, 7.6f, 8.4f, 16, 8.4f, metal);
                break;

            case (LampKind.SmallLantern, Mount.Floor):
                SmallLantern(list, 0, 8, metal, kind.Lining);
                foreach (var x in new[] { 6.7f, 8.9f }) Slab(list, x, 5.9f, 7.8f, x + 0.4f, 8, 8.2f, metal); // Bügel
                Slab(list, 6.7f, 8, 7.8f, 9.3f, 8.4f, 8.2f, metal);
                break;

            case (LampKind.SmallLantern, Mount.Wall):
                Slab(list, 7, 9.4f, 0, 9, 12.8f, 0.6f, metal);
                Slab(list, 7.6f, 11.4f, 0.6f, 8.4f, 12.1f, 4.4f, metal); // Arm
                Slab(list, 7.7f, 9.8f, 3.6f, 8.3f, 11.4f, 4.2f, metal);
                SmallLantern(list, 3.4f, 3.9f, metal, kind.Lining);
                break;

            case (LampKind.SmallLantern, _):
                SmallLantern(list, 6.5f, 8, metal, kind.Lining);
                Slab(list, 7.7f, 13, 7.7f, 8.3f, 16, 8.3f, metal);
                break;

            case ("chandelier", _):
                Slab(list, 7.6f, 9, 7.6f, 8.4f, 16, 8.4f, metal);
                Slab(list, 6.8f, 7.4f, 6.8f, 9.2f, 9, 9.2f, metal);
                Slab(list, 3, 7.8f, 7.6f, 13, 8.6f, 8.4f, metal); // Speichen
                Slab(list, 7.6f, 7.8f, 3, 8.4f, 8.6f, 13, metal);
                Slab(list, 2, 7, 2, 14, 8, 3, metal);             // Reif
                Slab(list, 2, 7, 13, 14, 8, 14, metal);
                Slab(list, 2, 7, 3, 3, 8, 13, metal);
                Slab(list, 13, 7, 3, 14, 8, 13, metal);
                foreach (var (x, z) in ChandelierCandles.Take(Lamps.CandlesOn(id))) Candle(list, x, 8, z, 3, 1.6f);
                break;

            case ("reflector_lamp", _):
                Slab(list, 3, 4, 0, 13, 12, 1, metal);   // Hohlspiegel, achteckig
                Slab(list, 5, 12, 0, 11, 14, 1, metal);
                Slab(list, 5, 2, 0, 11, 4, 1, metal);
                Slab(list, 4.5f, 5.5f, 1, 11.5f, 11.5f, 1.4f, ToolMaterials.SurfaceTile(Items.Metal.Iron));
                Slab(list, 7.3f, 3, 1, 8.7f, 4, 6, metal);
                Slab(list, 5.8f, 4, 3.8f, 10.2f, 5, 8, metal);
                Candle(list, 8, 5, 5.8f, 3.2f);
                break;

            case ("clockwork_lamp", _):
                Slab(list, 4, 0, 4, 12, 3, 12, metal);
                int brass = ToolMaterials.SurfaceTile(Items.Metal.Copper);
                Slab(list, 3.4f, 0.4f, 5.6f, 4, 2.6f, 10.4f, brass); // Zahnräder an den Seiten
                Slab(list, 12, 0.4f, 5.6f, 12.6f, 2.6f, 10.4f, brass);
                Slab(list, 12.6f, 1.1f, 7.6f, 14.4f, 1.9f, 8.4f, brass); // Aufzugschlüssel
                Slab(list, 13.6f, 0.2f, 7.6f, 14.4f, 2.8f, 8.4f, brass);
                Slab(list, 7, 3, 7, 9, 6, 9, metal);
                Slab(list, 4.6f, 6, 4.6f, 11.4f, 7, 11.4f, brass);
                Cage(list, 5, 7, 5, 11, 12.5f, 11, metal);
                Slab(list, 4.6f, 12.5f, 4.6f, 11.4f, 13.5f, 11.4f, brass);
                Slab(list, 7.3f, 13.5f, 7.3f, 8.7f, 14.5f, 8.7f, metal);
                Candle(list, 8, 7, 8, 2.6f);
                break;

            case ("miner_lamp", Mount.Floor):
                MinerLamp(list, 0, 8, metal);
                Bail(list, 11, 8, metal, 2);
                break;

            case ("miner_lamp", Mount.Wall):
                Slab(list, 6.5f, 11, 0, 9.5f, 15.5f, 0.8f, metal);
                Slab(list, 7.5f, 14.4f, 0.8f, 8.5f, 15.2f, 5.5f, metal);
                Slab(list, 7.6f, 13, 4.6f, 8.4f, 14.4f, 5.4f, metal);
                MinerLamp(list, 2, 5, metal);
                break;

            case ("miner_lamp", _):
                MinerLamp(list, 2, 8, metal);
                Slab(list, 7.6f, 13, 7.6f, 8.4f, 16, 8.4f, metal);
                break;

            case ("street_lamp", _) when !top:
                Slab(list, 5.5f, 0, 5.5f, 10.5f, 2, 10.5f, metal);
                Slab(list, 7, 2, 7, 9, 16, 9, metal);
                Slab(list, 6.5f, 9, 6.5f, 9.5f, 10, 9.5f, metal);
                break;

            default: // Kopf der Gaslaterne
                Slab(list, 7, 0, 7, 9, 5, 9, metal);
                Slab(list, 4.5f, 5, 4.5f, 11.5f, 6, 11.5f, metal);
                Cage(list, 4.8f, 6, 4.8f, 11.2f, 12.5f, 11.2f, metal, 0.8f);
                Slab(list, 3.5f, 12.5f, 3.5f, 12.5f, 13.5f, 12.5f, metal);
                Slab(list, 5.5f, 13.5f, 5.5f, 10.5f, 14.5f, 10.5f, metal);
                Slab(list, 7.3f, 14.5f, 7.3f, 8.7f, 16, 8.7f, metal);
                Slab(list, 7.2f, 6, 7.2f, 8.8f, 7.5f, 8.8f, charred);
                break;
        }
        return mount == Mount.Wall ? TurnBoxes(facing, list) : list;
    }

    private static readonly (float X, float Z)[] ChandelierCandles = // erst die vier Speichenenden, dann die Ecken des Reifs
        [(8, 2.5f), (13.5f, 8), (8, 13.5f), (2.5f, 8), (2.5f, 2.5f), (13.5f, 2.5f), (13.5f, 13.5f), (2.5f, 13.5f)];

    /// <summary>Kleine feste Flamme auf einem Docht, wo das Spiel keine bewegte zeichnet: in der Hand, am Boden, am Mast.</summary>
    private static IEnumerable<ModelBox> StillFlame(FireSpot f)
    {
        float w = f.Width * 0.35f;
        yield return new ModelBox(f.X - w, f.Y, f.Z - w, f.X + w, f.Y + f.Height * 0.55f, f.Z + w, BlockRegistry.TileLampFlame);
        yield return new ModelBox(f.X - w / 2, f.Y + f.Height * 0.55f, f.Z - w / 2, f.X + w / 2, f.Y + f.Height, f.Z + w / 2, BlockRegistry.TileLampFlame);
    }

    /// <summary>
    /// Die Laterne vorn am Mast des Segelboots, in Pixeln des Boots: wie an der Wand, der Mast (Halbmesser 1,15 um z = −14) ist die Wand. Sie hängt über
    /// dem Vorstag und unter dem Wimpel (<see cref="Rig"/>), dort kommt kein Segel vorbei.
    /// </summary>
    public static IReadOnlyList<ModelBox> LanternOnMast(ushort item)
    {
        ushort id = Lamps.Make(Lamps.Of(item)!, Mount.Wall, 2);
        const float up = 76, back = -31.1f; // tiefer steckte sie im Vorstag, höher streifte sie der Wimpel, der bei Flaute hängt
        return Separate([.. Lamp(id).Concat(LampFlames(id).SelectMany(StillFlame)).Select(b => b with
        {
            X0 = b.X0 - 8, X1 = b.X1 - 8, Y0 = b.Y0 + up, Y1 = b.Y1 + up, Z0 = b.Z0 + back, Z1 = b.Z1 + back,
        })]);
    }

    /// <summary>
    /// Form des Gegenstands in der Hand und am Boden: die ganze Lampe in die Mitte gerückt und, weil die meisten schmal und niedrig sind,
    /// vergrößert (sonst verdeckt die Hand sie).
    /// </summary>
    private static IReadOnlyList<ModelBox> LampItem(ushort id)
    {
        var item = LampWhole(Lamps.Of(id)!).ToList();
        // In der Hand und am Boden gibt es keine bewegten Flammen: kleine feste Flammen auf den Dochten
        foreach (var f in LampWholeFlames(Lamps.Of(id)!)) item.AddRange(StillFlame(f));
        // Die Flammen zählen mit, sonst ragten sie vergrößert über den Block hinaus und bekämen fremde Kacheln
        float x0 = item.Min(b => b.X0), x1 = item.Max(b => b.X1), y0 = item.Min(b => b.Y0), y1 = item.Max(b => b.Y1),
            z0 = item.Min(b => b.Z0), z1 = item.Max(b => b.Z1);
        float scale = System.MathF.Min(1.6f, 15 / System.MathF.Max(x1 - x0, System.MathF.Max(y1 - y0, z1 - z0)));
        float cx = (x0 + x1) / 2, cy = (y0 + y1) / 2, cz = (z0 + z1) / 2;
        return [.. item.Select(b => b with
        {
            X0 = 8 + (b.X0 - cx) * scale, X1 = 8 + (b.X1 - cx) * scale, Y0 = 8 + (b.Y0 - cy) * scale, Y1 = 8 + (b.Y1 - cy) * scale,
            Z0 = 8 + (b.Z0 - cz) * scale, Z1 = 8 + (b.Z1 - cz) * scale,
        })];
    }

    /// <summary>Flammen passend zu <see cref="LampWhole"/>; bei der hohen Gaslaterne sitzt die eine im verkleinerten Kopf.</summary>
    public static IReadOnlyList<FireSpot> LampWholeFlames(LampKind kind) =>
        kind.Tall ? [new FireSpot(FireLook.Flame, 8, 11.7f, 8, 1.5f, 2.3f, false)] : LampFlames(kind.First);

    /// <summary>Kleinster Kasten um das Modell einer gesetzten Lampe, in Pixeln (für den Umriss).</summary>
    public static ((float X, float Y, float Z) Lo, (float X, float Y, float Z) Hi) LampBounds(ushort id)
    {
        var boxes = Lamp(id);
        return ((boxes.Min(b => b.X0), boxes.Min(b => b.Y0), boxes.Min(b => b.Z0)), (boxes.Max(b => b.X1), boxes.Max(b => b.Y1), boxes.Max(b => b.Z1)));
    }

    /// <summary>Die ganze Lampe im Maß des Blocks (stehend, sonst an der Wand, sonst hängend), für Symbol und Gegenstand; die Gaslaterne halb so groß.</summary>
    public static IReadOnlyList<ModelBox> LampWhole(LampKind kind)
    {
        if (!kind.Tall) return Lamp(kind.First);
        static ModelBox Half(ModelBox b, float lift) => b with
        {
            X0 = 8 + (b.X0 - 8) / 2, X1 = 8 + (b.X1 - 8) / 2, Y0 = (b.Y0 + lift) / 2, Y1 = (b.Y1 + lift) / 2,
            Z0 = 8 + (b.Z0 - 8) / 2, Z1 = 8 + (b.Z1 - 8) / 2,
        };
        return [.. Lamp(kind.First).Select(b => Half(b, 0)), .. Lamp(Lamps.Make(kind, Mount.Floor, top: true)).Select(b => Half(b, 16))];
    }

    /// <summary>Fußpunkte der Flammen (Pixel im Block) passend zu den Dochten der Modelle.</summary>
    public static IReadOnlyList<FireSpot> LampFlames(ushort id)
    {
        var kind = Lamps.Of(id)!;
        var (mount, facing, top) = Lamps.Placement(id);
        FireSpot Spot(float x, float y, float z, float width = 1.5f, float height = 2.8f)
        {
            if (mount == Mount.Wall) (x, z) = Anvils.Turn(facing, x, z);
            return new FireSpot(FireLook.Flame, x, y, z, width, height, false);
        }
        return kind.Shape switch
        {
            "candle" when Lamps.IsBunch(id) => [.. Lamps.BunchSpots.Take(Lamps.BunchCount(id)).Select(c => Spot(c.X, c.Height + 1.2f, c.Z, 1.2f, 2.4f))],
            "candle" => [Spot(8, 6.9f, 8)],
            "candlestick" => mount == Mount.Floor ? [Spot(8, 10.7f, 8)] : [Spot(8, 12.7f, 5)],
            "copper_lamp" => mount == Mount.Floor ? [Spot(14, 6.1f, 8, 1.9f, 3.4f)] : [Spot(8, 8.1f, 8, 1.9f, 3.4f)],
            "sconce" => [Spot(8, 11.7f, 4.7f)],
            "candelabrum" => [Spot(3.1f, 13.2f, 8), Spot(8, 14.4f, 8), Spot(12.9f, 13.2f, 8)],
            "iron_lantern" => mount switch
            {
                Mount.Floor => [Spot(8, 4.3f, 8)],
                Mount.Wall => [Spot(8, 7.3f, 5)],
                _ => [Spot(8, 8.3f, 8)],
            },
            LampKind.SmallLantern => mount switch
            {
                Mount.Floor => [Spot(8, 3, 8, 1, 1.7f)],
                Mount.Wall => [Spot(8, 6.4f, 3.9f, 1, 1.7f)],
                _ => [Spot(8, 9.5f, 8, 1, 1.7f)],
            },
            "chandelier" => [.. ChandelierCandles.Take(Lamps.CandlesOn(id)).Select(c => Spot(c.X, 11.7f, c.Z))],
            "reflector_lamp" => [Spot(8, 8.9f, 5.8f, 2.2f, 4)],
            "clockwork_lamp" => [Spot(8, 10.3f, 8, 2, 3.2f)],
            "miner_lamp" => mount switch
            {
                Mount.Floor => [Spot(8, 3.9f, 8, 2.2f, 3.6f)],
                Mount.Wall => [Spot(8, 5.9f, 5, 2.2f, 3.6f)],
                _ => [Spot(8, 5.9f, 8, 2.2f, 3.6f)],
            },
            _ => top ? [Spot(8, 7.4f, 8, 3, 4.6f)] : [],
        };
    }
}

using System.Numerics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Zierat unter Tage (Clutter.Depths.cs): Loren, Haspel, Gezähe und Grubenlampe, Steinsarg, Urnen und Schädel, Wein- und Lagerregal, dazu Handkarren und Ruderboot
/// der Händler. Gebaut wie in Models.Clutter.cs bei Blickrichtung 0: vorn ist +Z, hinten die Wand.
/// </summary>
public static partial class Models
{
    /// <summary>Kasten einer Lore, um den Ursprung: Blechwanne, oben weiter als unten, mit Kanten, Nieten und zwei Achsen; 14 lang (Z), Räder unten bei y = 0.</summary>
    private static void PitCart(List<ModelBox> l)
    {
        const int iron = Clutter.TileIron, rust = Clutter.TileRust;
        foreach (float z in new[] { -4.4f, 4.4f }) // Radsätze
        {
            RollAlongX(l, -5.6f, 5.6f, 1.7f, z, 0.55f, iron);
            foreach (float x in new[] { -5.5f, 4.3f })
            {
                RollAlongX(l, x, x + 1.2f, 1.7f, z, 1.7f, rust);
                RollAlongX(l, x < 0 ? x + 1.1f : x - 0.3f, x < 0 ? x + 1.5f : x + 0.1f, 1.7f, z, 2.1f, iron); // Spurkranz innen
            }
        }
        foreach (float x in new[] { -3.4f, 2.2f }) Cb(l, x, 2.3f, -7, x + 1.2f, 3.6f, 7, Clutter.TileDark, 2); // Rahmen
        foreach (float z in new[] { -7.6f, 6.4f }) Cb(l, -3.9f, 2.45f, z, 3.9f, 3.75f, z + 1.2f, Clutter.TileDark, 0);
        Cb(l, -4, 3.7f, -6, 4, 4.4f, 6, rust);
        foreach (float s in new[] { -1f, 1f })
        {
            Slat(l, V(s * 4, 4, -6.2f), V(s * 4, 4, 6.2f), V(s, -0.2f, 0), 0.6f, 0.5f, iron);
            Slat(l, V(s * 4.9f, 8, -6.7f), V(s * 4.9f, 8, 6.7f), V(s, -0.23f, 0), 8, 0.55f, rust);
            Slat(l, V(-4.9f, 7.9f, s * 6.4f), V(4.9f, 7.9f, s * 6.4f), V(0, -0.1f, s), 7.8f, 0.55f, rust);
            Cb(l, s * 5.8f - 0.45f, 11.6f, -7, s * 5.8f + 0.45f, 12.5f, 7, iron); // Rand
            Cb(l, -5.4f, 11.7f, s * 6.9f - 0.4f, 5.4f, 12.4f, s * 6.9f + 0.4f, iron);
            foreach (float z in new[] { -5.2f, 0f, 5.2f }) Slat(l, V(s * 4.55f, 4.4f, z), V(s * 5.75f, 11.6f, z), V(s, -0.18f, 0), 0.9f, 0.5f, iron); // Bänder
        }
        foreach (float s in new[] { -1f, 1f }) RimXY(l, 0, 3.1f, s * 8 - 0.35f, s * 8 + 0.35f, 1.1f, 0.5f, iron); // Kupplungsring
    }

    /// <summary>Bauchige Urne mit Deckel um (cx, cz), Halbmesser r, Höhe h.</summary>
    private static void UrnShape(List<ModelBox> l, float cx, float y, float cz, float r, float h, int tile, int band, bool lid = true)
    {
        Turned(l, cx, cz, y, tile, (h * 0.08f, r * 0.62f), (h * 0.1f, r * 0.5f), (h * 0.16f, r * 0.82f), (h * 0.22f, r), (h * 0.12f, r * 0.86f), (h * 0.1f, r * 0.58f));
        Disk(l, cx, cz, y + h * 0.4f, y + h * 0.48f, r + 0.12f, band);
        RimXZ(l, cx, cz, y + h * 0.77f, y + h * 0.83f, r * 0.78f, r * 0.3f, tile);
        if (!lid) { Disk(l, cx, cz, y + h * 0.7f, y + h * 0.79f, r * 0.5f, Clutter.TileDark); return; }
        Disk(l, cx, cz, y + h * 0.83f, y + h * 0.9f, r * 0.7f, tile);
        Disk(l, cx, cz, y + h * 0.9f, y + h, r * 0.26f, band);
    }

    private static bool DepthShape(List<ModelBox> l, string key, bool lit)
    {
        const int oak = Clutter.TileOak, dark = Clutter.TileDark, pale = Clutter.TilePale, iron = Clutter.TileIron, rust = Clutter.TileRust, stone = Clutter.TileStone;
        switch (key)
        {
            case "mine_cart":
                At(l, 8, 0, 8, PitCart);
                Cb(l, 3.6f, 9, 2, 12.4f, 10, 14, Clutter.TileRubble); // Ladung: Haufwerk mit ein paar Erzbrocken
                At(l, 0, 9.4f, 0, m => Scatter(m, 811, 15, 3.4f, 1.9f, 12.6f, 14.1f, 2.2f, 3.8f, 2.2f, Clutter.TileRubble, Clutter.TileCopperOre, Clutter.TileRubble, Clutter.TileIronOre));
                break;
            case "mine_cart_tipped":
                At(l, 13.2f, 5.9f, 8, PitCart, rz: 84);
                Scatter(l, 812, 9, 0, 1, 7, 15, 1.6f, 3.4f, 1, Clutter.TileRubble, Clutter.TileRubble, Clutter.TileIronOre);
                break;
            case "windlass":
                foreach (float x in new[] { 1.6f, 12.8f })
                {
                    Cb(l, x, 0, 2.2f, x + 1.6f, 1.4f, 13.8f, dark, 2); // Schwelle
                    Rod3(l, x + 0.8f, 1, 3.4f, x + 0.8f, 13, 8.4f, 1.4f, oak);
                    Rod3(l, x + 0.8f, 1, 12.6f, x + 0.8f, 12.7f, 7.5f, 1.5f, oak);
                    Cb(l, x - 0.1f, 5, 5, x + 1.5f, 6.2f, 11, pale, 2);
                }
                Cb(l, 3, 0.1f, 11.6f, 13, 1.3f, 12.8f, dark, 0);
                RollAlongX(l, 0.6f, 15.4f, 11.6f, 8, 0.7f, iron);
                RollAlongX(l, 3.4f, 12.6f, 11.6f, 8, 2, oak, Clutter.TileButt);
                for (int i = 0; i < 6; i++) RollAlongX(l, 4.6f + i * 1.15f, 5.65f + i * 1.15f, 11.6f, 8, 2.35f + i % 2 * 0.12f, Clutter.TileRope);
                Cb(l, 10.6f, 1.2f, 9.8f, 11.2f, 11.4f, 10.4f, Clutter.TileRope, 1); // das Seil hängt herab
                RimXY(l, 10.9f, 1.4f, 9.7f, 10.4f, 1.1f, 0.4f, iron);
                foreach (float s in new[] { -1f, 1f }) // Kurbeln, gegeneinander versetzt
                {
                    float x = s < 0 ? 0.3f : 14.9f;
                    Cb(l, x, s < 0 ? 11.2f : 8.2f, 7.5f, x + 0.8f, s < 0 ? 15 : 12, 8.5f, iron, 1);
                    Cb(l, s < 0 ? -1.2f : 15, s < 0 ? 14 : 8.1f, 7.4f, s < 0 ? 1 : 17.2f, s < 0 ? 15.2f : 9.3f, 8.6f, pale, 0);
                }
                break;
            case "ore_heap":
                Ct(l, 4, 0, 4, 12, 2.6f, 12, Clutter.TileRubble, ry: 18);
                Scatter(l, 813, 26, 0.8f, 0.8f, 15.2f, 15.2f, 1.8f, 4.4f, 4.4f, Clutter.TileRubble, Clutter.TileStone, Clutter.TileRubble, Clutter.TileRubble, Clutter.TileIronOre);
                break;
            case "miners_tools":
                Rod3(l, 4, 0.2f, 4.6f, 5.2f, 12.6f, 1, 0.95f, pale); // Keilhaue
                Bow(l, iron, 1.3f, 0.6f, V(5.1f, 12.2f, 1.2f), V(8, 12.4f, 1.4f), V(10.2f, 11.2f, 1.6f));
                Bow(l, iron, 1.3f, 1, V(5.3f, 12.2f, 1.2f), V(3.2f, 12, 1.2f));
                Rod3(l, 11.6f, 0.2f, 5, 10.6f, 9.4f, 1.2f, 1, pale); // Fäustel
                Cb(l, 8.7f, 8.6f, 0.4f, 12.5f, 10.8f, 2.2f, rust);
                Ct(l, 1.4f, 0, 5.4f, 6.6f, 0.9f, 6.3f, rust, ry: 24); // Bergeisen am Boden
                Ct(l, 8, 0, 6.2f, 12.4f, 0.8f, 7, iron, ry: -16);
                RimXZ(l, 13, 3.6f, 0, 1, 2.1f, 0.8f, Clutter.TileRope);
                RimXZ(l, 13.2f, 3.5f, 0.95f, 1.8f, 1.9f, 0.8f, Clutter.TileRope);
                break;
            case "pit_lamp":
                Cb(l, 7.6f, 14.4f, 7.7f, 8.4f, 16, 8.3f, iron); // Haken
                RimXY(l, 8, 13.4f, 7.7f, 8.3f, 1.5f, 0.45f, iron);
                Turned(l, 8, 8, 3.2f, rust, (0.5f, 2.6f), (1.7f, 2.4f), (0.4f, 2.7f));
                Disk(l, 8, 8, 5.8f, 6.3f, 0.5f, Clutter.TileRope); // Docht
                Disk(l, 8, 8, 5.9f, 8.9f, 2, lit ? Clutter.TileGlow : Clutter.TileGlass);
                for (int i = 0; i < 6; i++)
                {
                    float a = i * MathF.Tau / 6;
                    Cb(l, 8 + 2.35f * MathF.Cos(a) - 0.2f, 5.7f, 8 + 2.35f * MathF.Sin(a) - 0.2f, 8 + 2.35f * MathF.Cos(a) + 0.2f, 9.2f, 8 + 2.35f * MathF.Sin(a) + 0.2f, iron);
                }
                Turned(l, 8, 8, 9, rust, (0.6f, 2.7f), (1, 2.1f), (0.8f, 1.4f), (0.5f, 0.8f));
                break;
            case "sarcophagus":
                Cb(l, 2.2f, 0, -13.2f, 13.8f, 1.6f, 15.6f, stone);
                Cb(l, 3, 1.6f, -12.4f, 13, 7.6f, 14.8f, Clutter.TileCarved);
                foreach (float z in new[] { -12.7f, -3.6f, 5.4f, 13.1f }) // Pfeiler an den Langseiten
                {
                    Cb(l, 2.5f, 1.7f, z, 3.4f, 7.5f, z + 2, stone);
                    Cb(l, 12.6f, 1.7f, z, 13.5f, 7.5f, z + 2, stone);
                }
                At(l, 8, 7.6f, 1.2f, m => // der Deckel sitzt schief
                {
                    Cb(m, -6, 0, -14.4f, 6, 1.4f, 14.4f, stone);
                    Cb(m, -4.8f, 1.4f, -13.2f, 4.8f, 2.3f, 13.2f, Clutter.TileCarved);
                    Cb(m, -0.6f, 2.3f, -10, 0.6f, 2.8f, 6, stone); // Kreuz auf dem Deckel
                    Cb(m, -3, 2.3f, -6.4f, 3, 2.75f, -5.2f, stone);
                }, ry: 4);
                Scatter(l, 814, 5, 0.4f, 9, 4, 15.6f, 1, 2.2f, 0, stone);
                break;
            case "urn":
                UrnShape(l, 8, 0, 8, 4.2f, 11.6f, Clutter.TileTerra, dark);
                break;
            case "urn_row":
                Cb(l, 0.2f, 0, 0.3f, 15.8f, 1.8f, 6.6f, stone);
                UrnShape(l, 3, 1.8f, 3.4f, 2.4f, 7.8f, Clutter.TileTerra, dark);
                UrnShape(l, 8, 1.8f, 3.6f, 2.6f, 9, Clutter.TilePainted, Clutter.TileTerra, false);
                UrnShape(l, 13, 1.8f, 3.3f, 2.3f, 7, Clutter.TileTerra, Clutter.TileGlaze);
                break;
            case "skull_stack":
                (float X, float Y, float Z, float Turn)[] heads =
                [
                    (2.6f, 0, 3.6f, 9), (6.2f, 0, 3.4f, -6), (9.8f, 0, 3.7f, 4), (13.3f, 0, 3.4f, -12),
                    (4.4f, 3.9f, 3.1f, -8), (8, 3.9f, 3.3f, 5), (11.6f, 3.9f, 3, 14), (6.3f, 7.7f, 2.8f, 7), (10, 7.7f, 2.9f, -9),
                ];
                foreach (var (x, y, z, turn) in heads) At(l, x, y, z, ManSkull, ry: turn);
                LongBone(l, V(1, 0.6f, 6.4f), V(7.4f, 0.7f, 7), 0.8f);
                LongBone(l, V(8.6f, 0.6f, 7.1f), V(15, 0.7f, 6.3f), 0.8f);
                break;
            case "grave_tablet":
                Cb(l, 2, 2, 0, 14, 13, 1.1f, stone);
                Cb(l, 3.4f, 13, 0.05f, 12.6f, 14.2f, 1, stone);
                Cb(l, 2.8f, 2.8f, 1.1f, 13.2f, 12.2f, 1.5f, Clutter.TileSlab);
                for (int i = 0; i < 4; i++) Cb(l, 4, 8.6f - i * 1.5f, 1.5f, i == 3 ? 8.4f : 12 - i % 2 * 1.3f, 9.1f - i * 1.5f, 1.72f, dark); // Zeilen
                Cb(l, 7.6f, 9.8f, 1.5f, 8.4f, 11.8f, 1.8f, stone);
                Cb(l, 6.8f, 10.6f, 1.5f, 9.2f, 11.2f, 1.78f, stone);
                foreach (float x in new[] { 2.4f, 13 }) foreach (float y in new[] { 2.5f, 11.9f }) Cb(l, x, y, 1.05f, x + 0.6f, y + 0.6f, 1.7f, rust);
                break;
            case "votive_bowl":
                Bowl(l, 8, 0, 8, 5, 3, Clutter.TileTerra, Clutter.TileAsh);
                foreach (var (x, z, h) in new[] { (6f, 7f, 3.4f), (10, 7.2f, 4.2f), (8.2f, 10.2f, 2.6f) }) Candle(l, x, 1.9f, z, h - 0.6f, 1.7f);
                Ct(l, 4.6f, 1.9f, 9, 6.4f, 2.6f, 10.4f, Clutter.TileBone, ry: 30);
                Disk(l, 12.6f, 3.4f, 0, 0.5f, 0.9f, Clutter.TileGold); // eine Münze daneben, aus Goldblech
                break;
            case "wine_rack":
                foreach (float x in new[] { 0.3f, 14.5f }) foreach (float z in new[] { 2.4f, 12.4f }) Cb(l, x, 0, z, x + 1.2f, 16, z + 1.2f, dark, 1);
                foreach (float y in new[] { 1, 5.6f, 10.2f, 14.8f })
                    foreach (float z in new[] { 2.7f, 12.1f }) Cb(l, 0.5f, y, z, 15.5f, y + 1, z + 1, oak, 0);
                Cb(l, 0.9f, 14.9f, 3.2f, 15.1f, 15.7f, 12.6f, oak, 0);
                for (int row = 0; row < 3; row++)
                    for (int i = 0; i < 4; i++)
                    {
                        if (row * 4 + i is 3 or 6) continue; // leere Fächer
                        float cx = 3 + i * 3.35f, cy = 3.6f + row * 4.6f;
                        int glass = (row + i) % 3 == 0 ? Clutter.TileLiquidRed : Clutter.TileGlass;
                        RollAlongZ(l, cx, cy, 3.4f, 10.6f, 1.45f, glass == Clutter.TileGlass ? Clutter.TileGreens : Clutter.TileLiquidRed);
                        RollAlongZ(l, cx, cy, 10.5f, 13.6f, 0.6f, Clutter.TileGreens);
                        RollAlongZ(l, cx, cy, 13.4f, 14.3f, 0.66f, Clutter.TileCork);
                    }
                break;
            case "cask_rack":
                foreach (float z in new[] { 3, 11.4f })
                {
                    Cb(l, 0.2f, 0, z, 15.8f, 1.6f, z + 1.6f, dark, 0);
                    Cb(l, 0.4f, 8.2f, z + 0.1f, 15.6f, 9.2f, z + 1.5f, dark, 0);
                }
                foreach (var (cx, cy, r) in new[] { (4.2f, 5f, 3.5f), (11.8f, 5f, 3.5f), (8f, 12.4f, 3.3f) })
                {
                    SteamRound(l, 2, 1.6f, 3.4f, cx, cy, r - 0.45f, Ck(oak), Ck(Clutter.TileButt));
                    SteamRound(l, 2, 3.3f, 12.7f, cx, cy, r, Ck(oak));
                    SteamRound(l, 2, 12.6f, 14.4f, cx, cy, r - 0.45f, Ck(oak), Ck(Clutter.TileButt));
                    foreach (float z in new[] { 2.2f, 4.2f, 11, 13 }) SteamRound(l, 2, z, z + 0.7f, cx, cy, (z is < 3 or > 12 ? r - 0.45f : r) + 0.2f, Ck(iron));
                    Cb(l, cx - 0.5f, cy - r + 1.1f, 14.3f, cx + 0.5f, cy - r + 2.1f, 15.3f, Clutter.TileBrass);
                    Cb(l, cx - 0.9f, cy - r + 2.05f, 14.6f, cx + 0.9f, cy - r + 2.45f, 15.1f, dark);
                }
                break;
            case "storage_rack":
                foreach (float x in new[] { 0.2f, 14.4f }) foreach (float z in new[] { 1, 13.4f }) Cb(l, x, 0, z, x + 1.4f, 28.6f, z + 1.4f, dark, 1);
                foreach (float y in new[] { 1.4f, 10.4f, 19.4f, 27 }) Cb(l, 0.5f, y, 1.4f, 15.5f, y + 1, 14.4f, oak, 0);
                foreach (float x in new[] { 0.7f, 14.9f }) Rod3(l, x, 2, 2, x, 18.6f, 13.8f, 0.6f, pale); // Streben
                CrateBox(l, 2, 2.4f, 3, 9, 8.2f, 12.6f);
                SackShape(l, 12, 2.4f, 8, 2.1f, 6, 3.4f, 8);
                CrateBox(l, 7.4f, 11.4f, 3.2f, 14, 16.6f, 12.4f, true);
                At(l, 0, 13.6f, 0, m => Scatter(m, 815, 6, 8.2f, 4, 13.2f, 11.6f, 1.6f, 2.8f, 0.8f, rust, Clutter.TileRope, Clutter.TileCanvas));
                Pot(l, 4.4f, 11.4f, 5.4f, 2, 5, Clutter.TileTerra);
                Pot(l, 4.6f, 11.4f, 10.4f, 2.1f, 5.6f, Clutter.TileGlaze);
                Folded(l, 4.8f, 20.4f, 7.6f, 6, 2.2f, 8, Clutter.TileCanvas);
                Folded(l, 4.8f, 22.7f, 7.4f, 5.6f, 1.8f, 7.6f, Clutter.TileBlue, 4);
                RollAlongZ(l, 11, 22.6f, 3, 13.4f, 2.1f, Clutter.TileBrownCloth);
                break;
            case "hand_truck":
                foreach (float x in new[] { 4.2f, 11 })
                {
                    Rod3(l, x + 0.4f, 1.6f, 4.8f, x + 0.4f, 15.4f, 1.1f, 1, oak);
                    Rod3(l, x + 0.4f, 15, 1.2f, x + 0.4f, 15.6f, 3.6f, 0.9f, dark); // Griff
                }
                foreach (var (y, z) in new[] { (4f, 4.1f), (8, 3.05f), (12, 2) }) Cb(l, 4.6f, y, z - 0.35f, 11.4f, y + 1, z + 0.35f, pale, 0);
                Cb(l, 3.8f, 0.2f, 4.6f, 12.2f, 0.9f, 9, iron); // Schaufel
                RollAlongX(l, 2.6f, 13.4f, 2, 3.8f, 0.45f, iron);
                foreach (float x in new[] { 2.6f, 12.3f }) RollAlongX(l, x, x + 1.1f, 2, 3.8f, 2, rust);
                break;
            case "handcart":
                foreach (float x in new[] { -0.45f, 16.45f }) // Räder mit Speichen
                    At(l, x, 5.4f, 8, m =>
                    {
                        RimXY(m, 0, 0, -0.55f, 0.55f, 5.4f, 1.1f, oak);
                        for (int i = 0; i < 4; i++) m.Add(new(-0.4f, -4.6f, -0.3f, 0.4f, 4.6f, 0.3f, Ck(pale), RotZ: i * 45 + 10, Grain: 1));
                        RollAlongZ(m, 0, 0, -0.95f, 0.95f, 1.1f, dark);
                    }, ry: 90);
                RollAlongX(l, -0.6f, 16.6f, 5.4f, 8, 0.6f, iron);
                foreach (float x in new[] { 2.4f, 12.4f }) Cb(l, x, 5.9f, 0.2f, x + 1.2f, 7.1f, 28.8f, dark, 2); // Holme bis zu den Griffen
                foreach (float x in new[] { 2.1f, 12.1f }) Cb(l, x, 5.7f, 26, x + 1.8f, 7.3f, 28.4f, Clutter.TileLeather);
                Cb(l, 3.6f, 6.1f, 24.2f, 12.4f, 6.9f, 25.2f, pale, 0);
                for (int i = 0; i < 4; i++) Cb(l, 1.6f + i * 3.25f, 7.1f, 0.4f + i % 2 * 0.2f, 4.7f + i * 3.25f, 7.8f, 15.4f, oak, 2); // Ladefläche
                foreach (float x in new[] { 1.3f, 14 }) Cb(l, x, 7.8f, 0.5f, x + 0.7f, 10.8f, 15.5f, pale, 2);
                Cb(l, 2, 7.8f, 0.3f, 14, 10.8f, 1, pale, 0);
                foreach (float x in new[] { 3, 12 }) Cb(l, x, 0, 17.4f, x + 1, 6, 18.4f, dark, 1); // Stützen
                SackShape(l, 5.4f, 7.8f, 5, 2.6f, 5, 2.4f, 12);
                CrateBox(l, 8.2f, 7.8f, 2.4f, 13.6f, 11.8f, 8);
                RollAlongX(l, 3, 13, 9.4f, 11.8f, 1.6f, Clutter.TileGreenCloth);
                break;
            case "rowboat":
            {
                var hull = new List<ModelBox>();
                RowHull(hull);
                foreach (float x in new[] { 10f, 22, 34 }) // Ruderbänke
                {
                    float wide = HullAt(x).Beam - 0.5f;
                    Cb(hull, x, 5.6f, 8 - wide, x + 3, 6.4f, 8 + wide, pale, 2);
                }
                for (int i = 0; i < 3; i++) Cb(hull, 5, 1.5f, 5.4f + i * 1.8f, 38, 2.1f, 7 + i * 1.8f, Clutter.TileGreyWood, 0); // Bodenbretter
                foreach (float s in new[] { -1f, 1f })
                {
                    Rod3(hull, 7, 7.2f, 8 + s * 3.4f, 36, 7.8f, 8 + s * 2.4f, 0.8f, pale); // Riemen, eingelegt
                    Ct(hull, 35, 7.4f, 8 + s * 2.4f - 0.9f, 41, 8, 8 + s * 2.4f + 0.9f, pale, rz: 1);
                    foreach (float x in new[] { 26f, 27.4f }) Cb(hull, x, HullAt(x).Sheer - 0.2f, 8 + s * 6.5f - 0.3f, x + 0.5f, HullAt(x).Sheer + 1.5f, 8 + s * 6.5f + 0.3f, iron); // Dollen
                }
                l.AddRange(Shifted(hull, -16));
                break;
            }
            default: return false;
        }
        return true;
    }

    /// <summary>Ein ganzes Boot: dieselben Linien wie das Wrack am Strand (<see cref="HullAt"/>), aber jede Planke ist da.</summary>
    private static void RowHull(List<ModelBox> l)
    {
        const float step = 16f / 3, end = 48.6f;
        for (int part = 0; part < 10; part++)
        {
            float a = part * step, b = System.Math.Min(a + step, end);
            if (b - a < 0.5f) break;
            foreach (float s in new[] { -1f, 1f })
            {
                for (int k = 0; k < 4; k++)
                {
                    Vector3 a0 = HullPoint(a, k, s), a1 = HullPoint(a, k + 1, s), b0 = HullPoint(b, k, s), b1 = HullPoint(b, k + 1, s);
                    var (p, q) = ((a0 + a1) / 2, (b0 + b1) / 2);
                    float width = System.Math.Max((a1 - a0).Length(), (b1 - b0).Length()) + 0.7f + part % 2 * 0.45f; // auch die Schmalkanten zweier Stöße nicht
                    if (width < 0.9f || (q - p).Length() < 0.5f) continue;
                    var normal = Vector3.Cross(q - p, a1 - a0) * s;
                    if (normal.LengthSquared() < 0.001f) continue;
                    normal = Vector3.Normalize(normal);
                    var lap = normal * (k * 0.12f + part % 2 * 0.17f); // auch zwei Stöße hintereinander liegen nicht in einer Ebene
                    var on = Vector3.Normalize(q - p) * (0.08f + k * 0.19f + part % 3 * 0.05f);
                    Slat(l, p + lap - on, q + lap + on, normal, width, 0.65f, k == 3 ? Clutter.TileBlue : k == 0 ? Clutter.TileTarWood : Clutter.TileOak);
                }
                if (HullAt(b).Beam > 1) Slat(l, HullPoint(a, 4, s), HullPoint(b, 4, s), V(0, 1, 0), 1.9f, 0.9f, Clutter.TilePale);
            }
            Rod3(l, a, HullAt(a).Keel + 0.35f, 8, b, HullAt(b).Keel + 0.35f, 8, 1.3f, Clutter.TileTarWood);
        }
        var (beam, sheer, keel) = HullAt(0);
        for (int i = 0; i < 3; i++) // Heckspiegel
        {
            float y0 = keel + i * (sheer - keel) / 3, wide = beam * (0.62f + i * 0.2f);
            Cb(l, -0.8f, y0, 8 - wide, 0.1f + i * 0.08f, y0 + (sheer - keel) / 3 + 0.2f, 8 + wide, i == 2 ? Clutter.TileBlue : Clutter.TileOak, 2);
        }
        Bow(l, Clutter.TileTarWood, 1.7f, 1.5f, V(40, 1, 8), V(45, 2.2f, 8), V(48.4f, 5, 8), V(50, 9, 8), V(50.6f, 12.6f, 8));
    }
}

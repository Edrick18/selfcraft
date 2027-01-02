using Selfcraft.Core.Gen;
using Selfcraft.Core.Content;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Erzeugt die Texturen aller Blöcke im Code. Jede Kachel ist eine eigene Ebene
/// (in Godot ein Texture2DArray je Stapel, siehe <see cref="TileStacks"/>), damit es auch in der Ferne keine Farbsäume zwischen Kacheln gibt.
/// Grundzeichnung im 16er-Raster (<see cref="Pixel"/>); die Texturen sind seit Grafik, Teil 5 32 × 32 (<see cref="PixelHi"/>).
/// </summary>
public static partial class TextureAtlas
{
    public const int TileSize = 32; // Grafik-Plan, Teil 5 (vorher 16)

    /// <summary>Eine Kachel als RGBA8-Bytes, Zeile für Zeile von oben.</summary>
    public static byte[] BuildTileRgba(int tile)
    {
        var data = new byte[TileSize * TileSize * 4];
        for (int y = 0; y < TileSize; y++)
        for (int x = 0; x < TileSize; x++)
        {
            var (r, g, b, a) = PixelHi(tile, x, y);
            int i = (y * TileSize + x) * 4;
            data[i] = r; data[i + 1] = g; data[i + 2] = b; data[i + 3] = a;
        }
        return data;
    }

    /// <summary>Durchschnittsfarbe einer Kachel.</summary>
    public static (byte R, byte G, byte B) AverageColor(int tile)
    {
        long r = 0, g = 0, b = 0;
        for (int y = 0; y < TileSize; y++)
        for (int x = 0; x < TileSize; x++)
        {
            var p = PixelHi(tile, x, y);
            r += p.R; g += p.G; b += p.B;
        }
        const int n = TileSize * TileSize;
        return ((byte)(r / n), (byte)(g / n), (byte)(b / n));
    }

    /// <summary>Farbe eines Pixels (0–255 je Kanal, Alpha 0 = durchsichtig).</summary>
    public static (byte R, byte G, byte B, byte A) Pixel(int tile, int x, int y)
    {
        tile = BaseTile(tile); // Abwandlungen (Teil 5) haben die Grundzeichnung ihres Grundbilds
        if (WoodVariants.Source(tile) is var (oak, wood)) return InWood(Pixel(oak, x, y), wood, x * 2, y * 2, GrainOf(oak)); // Möbel in anderen Hölzern
        if (MeadowTexel(tile, x * 2, y * 2) is { } meadow) return meadow; // Kräuter, Waldboden (TextureAtlas.Meadow.cs)
        if (WareTexel(tile, x * 2, y * 2) is { } ware) return ware; // Bretterdächer, farbige Keramik, Laternen (TextureAtlas.Wares.cs)
        if (OverlayTexel(tile, x * 2, y * 2) is { } over) return over; // Auflagen auf Blockflächen (TextureAtlas.Overlays.cs)
        if (FindTexel(tile, x * 2, y * 2) is { } find) return find; // weiterer Zierat (TextureAtlas.ClutterFinds.cs)
        if (BigGates.IsIconTile(tile)) return ModelIconCoarse(tile, x, y); // Symbole der großen Holztore
        if (ContentPacks.Texel(tile, x * 2, y * 2) is { } own) return own; // Inhaltspakete
        if (FurnishPack.OwnTexel(tile, x * 2, y * 2) is { } furnish) return furnish; // Möbel und Metall
        if (HomePack.OwnTexel(tile, x * 2, y * 2) is { } home) return home; // Textilien und Einrichtung
        if (HandcraftTexel(tile, x * 2, y * 2) is { } work) return work; // Bauen und Handwerk
        if (HousePack.OwnTexel(tile, x * 2, y * 2) is { } house) return house; // Küche, Bad, Wohnen
        if (GardenPack.OwnTexel(tile, x * 2, y * 2) is { } garden) return garden; // Beton und Garten
        if (EpochCoarse(tile, x, y) is { } late) return late; // späte Epochen (Content/Epochs)
        if (LateCoarse(tile, x, y) is { } second) return second; // zweite Ausführungen (Content/Late)
        if (VariantCoarse(tile, x, y) is { } variant) return variant; // weitere Ausführungen (Content/Variants)
        if (SteelCoarse(tile, x, y) is { } steel) return steel; // Puddelofen, Konverter (Content/Steel)
        if (GlassworksTexel(tile, x * 2 + 1, y * 2 + 1) is { } glass) return glass; // Glas, Marmor, Schlicker (Content/Kiln)
        if (HearthTexel(tile, x * 2 + 1, y * 2 + 1) is { } hearth) return hearth; // Parkett (Content/Hearth)
        if (TurfEdges.IsTile(tile)) return TurfEdge(tile - BlockRegistry.TileTurf0, x * 2, y * 2); // Rand der Wiese (TextureAtlas.Turf.cs)
        if (LeisureCoarse(tile, x, y) is { } leisure) return leisure; // Springbrunnen, Feuerwerk, Schnee (Content/Leisure)
        if (NatureCoarse(tile, x, y) is { } natural) return natural; // Natur (TextureAtlas.Nature.cs)
        double n = Hashing.Unit(tile * 7919, x, y, 1) * 2 - 1;      // -1..1 pro Pixel
        double n2 = Hashing.Unit(tile * 7919, x / 2, y / 2, 2) * 2 - 1; // gröber
        if (ArmorCoarse(tile, x, y) is { } armor) return armor; // Rüstungs-Baukasten (TextureAtlas.ArmorParts.cs), hinter allen anderen Kacheln
        if (HealingCoarse(tile, x, y) is { } healing) return healing; // Heilmittel (TextureAtlas.Healing*.cs), ganz hinten
        if (RuinChestCoarse(tile, x, y) is { } ruinChest) return ruinChest; // Alte Truhen (TextureAtlas.RuinChests.cs), ganz hinten
        if (ClothingCoarse(tile, x, y, n) is { } cloth) return cloth; // Kleidung (TextureAtlas.Clothing.cs)
        if (TorchCoarse(tile, x, y) is { } torch) return torch; // Fackel (TextureAtlas.Torch.cs)
        if (HolderCoarse(tile, x, y) is { } holder) return holder; // Fackelhalter (TextureAtlas.Holders.cs), vor den Herden
        if (StoveCoarse(tile, x, y) is { } stove) return stove; // Kochherde (TextureAtlas.Stoves.cs)
        if (SteamCoarse(tile, x, y) is { } steam) return steam; // Dampfmaschine, Pumpe, Blasebalg, Rohre (TextureAtlas.Steam.cs)
        if (BandCoarse(tile, x, y) is { } bandTexel) return bandTexel; // Förderband als Bahn (TextureAtlas.Band.cs), vor den Symbolen: deren Bereich reicht bis hierher
        if (LadderCoarse(tile, x, y) is { } ladder) return ladder; // Leitern (TextureAtlas.Ladder.cs)
        if (SleepEpochCoarse(tile, x, y) is { } sleeper) return sleeper; // Betten je Epoche (TextureAtlas.SleepEpoch.cs)
        if (IsModelIcon(tile)) return ModelIconCoarse(tile, x, y); // Werkzeuge, Geschosse, Bögen: aus ihren Körpern
        if (HandCoarse(tile, x, y) is { } hand) return hand; // Rutsche, Trichter, Greifer (TextureAtlas.Hand.cs), vor den Öfen: deren Bereich reicht bis TileMaterials0
        if (ProcCoarse(tile, x, y) is { } proc) return proc; // Mühle, Sägewerk, Drahtzieherei (TextureAtlas.Proc.cs)
        if (StorageCoarse(tile, x, y) is { } store) return store; // Lagerblöcke (TextureAtlas.Storage.cs)
        if (RotorTexel(tile, x * 2, y * 2) is { } rotor) return rotor; // Räder und Rotoren: die feine Zeichnung, vergröbert
        if (TransCoarse(tile, x, y) is { } trans) return trans; // Kraftübertragung (TextureAtlas.Trans.cs)
        if (MaterialCoarse(tile, x, y) is { } material) return material; // Werkstoffe: die feine Zeichnung, vergröbert
        if (OvenCoarse(tile, x, y) is { } oven) return oven; // Öfen (TextureAtlas.Ovens)
        if (tile >= BlockRegistry.TileMaterials0) return MaterialPixel(tile, x, y, n); // neue Werkzeugmaterialien
        switch (tile)
        {
            case BlockRegistry.TileBedrock:
                return Shade(58, 58, 62, n * 22 + n2 * 14);
            case BlockRegistry.TileStone:
                return Shade(124, 124, 128, n * 9 + n2 * 10 - (n2 < -0.85 ? 22 : 0));
            case BlockRegistry.TileDirt:
                return Shade(121, 86, 58, n * 12 + n2 * 8);
            case BlockRegistry.TileGrassTop:
                return Shade(92, 152, 54, n * 12 + n2 * 8);
            case BlockRegistry.TileGrassSide:
            {
                int edge = 3 + (int)(Hashing.Unit(4242, x, 0, 0) * 3);
                return y < edge ? Shade(92, 152, 54, n * 12) : Shade(121, 86, 58, n * 12 + n2 * 8);
            }
            case BlockRegistry.TileGrassBank: // Grafik-Plan, Teil 34 (16er-Zeichnung)
                return y > 12 && n2 > 0.6 ? Shade(121, 86, 58, n * 12) : Shade(92, 152, 54, n * 12 - y * 1.2);
            case BlockRegistry.TileSand:
                return Shade(218, 205, 160, n * 7 + n2 * 4);
            case BlockRegistry.TileSnow: // Grafik-Plan, Teil 9
                return Shade(236, 241, 248, n * 4 + n2 * 4);
            case BlockRegistry.TileGravel:
            {
                bool stone = n2 > 0.1;
                return stone ? Shade(150, 140, 138, n * 14) : Shade(105, 98, 96, n * 12);
            }
            case BlockRegistry.TileWater:
            {
                var c = Shade(52, 98, 196, n * 6 + n2 * 6);
                return (c.R, c.G, c.B, 175);
            }
            case BlockRegistry.TileLogSide:
            {
                double stripe = (x % 4 == 0 ? -18 : 0) + Hashing.Unit(777, x, y / 3, 0) * 10;
                return Shade(104, 80, 50, stripe + n * 6);
            }
            case BlockRegistry.TileLogTop:
            {
                double dx = x - 7.5, dy = y - 7.5;
                double ring = System.Math.Sqrt(dx * dx + dy * dy);
                if (ring > 6.6) return Shade(104, 80, 50, n * 8);
                return Shade(170, 136, 86, ((int)ring % 2 == 0 ? -14 : 0) + n * 5);
            }
            case BlockRegistry.TileLeaves:
                return Shade(56, 116, 40, n * 16 + (n2 > 0.55 ? -26 : 0));
            case BlockRegistry.TileTorch:
                if (x < 7 || x > 8 || y < 6) return Clear;
                if (y <= 7) return y == 6 ? Shade(255, 226, 120, 0) : Shade(255, 150, 40, 0);
                return Shade(112, 82, 46, x == 7 ? 8 : -8);
            case BlockRegistry.TileBerryBush:
            case BlockRegistry.TileBerryBushRipe:
            {
                if (y >= 13) return x is 7 or 8 ? Shade(92, 66, 40, n * 8) : Clear;
                double ex = (x - 7.5) / 7.2, ey = (y - 7.0) / 6.6;
                if (ex * ex + ey * ey > 1 || Hashing.Unit(31, x, y, 3) < 0.12) return Clear;
                if (tile == BlockRegistry.TileBerryBushRipe && Hashing.Unit(57, x / 2, y / 2, 4) < 0.22 && (x + y) % 2 == 0)
                    return Shade(196, 34, 52, n * 10);
                return Shade(48, 104, 40, n * 16 + n2 * 8);
            }
            case BlockRegistry.TileFern: // Grafik-Plan, Teil 11 (16er-Zeichnung)
            {
                double ex = (x - 7.5) / 7.5, ey = (y - 15) / 12;
                return ex * ex + ey * ey < 1 && (x + y) % 3 != 0 ? Shade(66, 126, 44, n * 14 - (16 - y) * 0.8) : Clear;
            }
            case BlockRegistry.TileGrassBlade: // Grafik-Plan, Teil 24 (16er-Zeichnung): Halm je Spalte, zur Spitze heller
                return Shade(72, 130, 46, (Hashing.Unit(24, x, 3, 60) - 0.5) * 20 - y * 1.4 + 8);
            case BlockRegistry.TileGrassFringe: // Grafik-Plan, Teil 15 (16er-Zeichnung): herabhängende Halme
            {
                int len = 4 + (int)(Hashing.Unit(35, x / 2, 0, 3) * 7) + (x % 2 == 0 ? 2 : 0);
                return y < len ? Shade(72, 130, 46, n * 12 - y * 1.2) : Clear;
            }
            case BlockRegistry.TileShrub:
            {
                double ex = (x - 7.5) / 7.5, ey = (y - 8.5) / 7.5;
                return ex * ex + ey * ey <= 1 && Hashing.Unit(33, x, y, 3) > 0.1 ? Shade(44, 96, 38, n * 16 + n2 * 8) : Clear;
            }
            case BlockRegistry.TileBigLeaf: // Grafik-Plan, Teil 31 (16er-Zeichnung)
            {
                double ex = (x - 7.5) / 7.5, ey = (y - 7) / 6;
                return ex * ex + ey * ey < 1 ? Shade(52, 112, 44, n * 12 + (x == 7 || x == 8 ? 14 : 0)) : y > 9 && x is 7 or 8 ? Shade(70, 108, 48, n * 6) : Clear;
            }
            case BlockRegistry.TileBromeliad:
            {
                if (x is 7 or 8 && y is >= 6 and <= 11) return Shade(204, 52, 72, n * 8);
                double ex = (x - 7.5) / 7.5, ey = (y - 15) / 9;
                return ex * ex + ey * ey < 1 && (x + y) % 2 == 0 ? (y < 10 ? Shade(160, 60, 50, n * 10) : Shade(62, 118, 48, n * 10)) : Clear;
            }
            case BlockRegistry.TileCrystalQuartz or BlockRegistry.TileCrystalAmethyst: // Grafik-Plan, Teil 33 (16er-Zeichnung): Flächen als Bänder
            {
                int band = x / 3 % 3;
                double d = (band == 0 ? 18 : band == 1 ? 0 : -18) + n * 6;
                return tile == BlockRegistry.TileCrystalAmethyst ? Shade(168, 116, 206, d) : Shade(222, 228, 236, d);
            }
            case >= BlockRegistry.TileStain0 and < BlockRegistry.TileStain0 + 6:
            {
                var (r, g, b, a) = Pixel(BlockRegistry.StainedRockTiles[tile - BlockRegistry.TileStain0], x, y);
                return Hashing.Unit(88, x, y, 5) < 0.2 ? Shade(170, 72, 30, n * 10) : ((byte)(r * 0.6 + 14), (byte)(g * 0.55 + 8), (byte)(b * 0.5 + 4), a);
            }
            case >= BlockRegistry.TileMossSide0 and < BlockRegistry.TileToolWood: // Grafik-Plan, Teil 42 (16er-Zeichnung, Abwandlungen wie ihr Grundbild)
            {
                int off = tile - BlockRegistry.TileMossSide0, k = off % 6, kind = off / (6 * BlockRegistry.MossVariants);
                var (r, g, b, a) = Pixel(BlockRegistry.StainedRockTiles[k], x, y);
                bool moss = kind == 0 ? y < 4 + Hashing.Unit(89, x / 2, 0, 5) * 3 : kind == 1 && Hashing.Unit(90, x / 3, y / 3, 5) < 0.6;
                if (moss) return Shade(62, 96, 34, n * 10);
                double grey = (r + g + b) / 3.0;
                return ((byte)((r + grey) * 0.43), (byte)((g + grey) * 0.435), (byte)((b + grey) * 0.44), a);
            }
            case BlockRegistry.TileVine:
                return x is 3 or 8 or 13 || (x is 2 or 4 or 7 or 9 or 12 or 14 && y % 3 == 0) ? Shade(58, 116, 46, n * 10) : Clear;
            case >= BlockRegistry.TileMushroom0 and < BlockRegistry.TileMushroom0 + BlockIds.MushroomKinds: // Grafik-Plan, Teil 29 (16er-Zeichnung)
            {
                bool fly = tile == BlockRegistry.TileMushroom0 + 1;
                double ex = (x - 7.5) / 4.5, ey = (y - 10.5) / 3;
                if (ey < 0.4 && ex * ex + ey * ey < 1) return fly && (x + y * 3) % 5 == 0 ? Shade(232, 228, 216, n * 6) : fly ? Shade(186, 38, 28, n * 10) : Shade(122, 76, 40, n * 10);
                return y >= 11 && x is 7 or 8 ? Shade(214, 204, 180, n * 6) : Clear;
            }
            case >= BlockRegistry.TileFlower0 and < BlockRegistry.TileFlower0 + BlockIds.FlowerKinds:
            {
                (int R, int G, int B)[] petals = [(188, 46, 38), (76, 108, 214), (240, 238, 228), (244, 204, 44), (150, 112, 192), (236, 232, 214)];
                var p = petals[tile - BlockRegistry.TileFlower0];
                bool head = y is >= 3 and <= 5 && x % 5 is >= 1 and <= 3;
                if (head) return Shade(p.R, p.G, p.B, n * 8);
                return y > 5 && x % 5 == 2 ? Shade(66, 118, 42, n * 10) : Clear;
            }
            case BlockRegistry.TileTallGrass:
            {
                int height = 5 + (int)(Hashing.Unit(91, x, 0, 5) * 10);
                bool blade = Hashing.Unit(92, x, 0, 6) < 0.7;
                return blade && 16 - y <= height ? Shade(86, 146, 52, n * 14 - (16 - y) * 1.5) : Clear;
            }
            case BlockRegistry.TileMeat:
            {
                double dx = (x - 7.5) / 6.5, dy = (y - 8) / 4.8;
                if (dx * dx + dy * dy > 1) return Clear;
                return dy < -0.55 ? Shade(236, 214, 200, n * 6) : Shade(178, 44, 48, n * 14);
            }
            case BlockRegistry.TilePoultry:
            {
                if (x >= 3 && x <= 5 && y >= 10 && y <= 13) return Shade(236, 228, 214, n * 6);
                double dx = (x - 9) / 5.0, dy = (y - 6.5) / 4.6;
                return dx * dx + dy * dy <= 1 ? Shade(232, 164, 150, n * 12) : Clear;
            }
            case BlockRegistry.TileBerries:
            {
                foreach (var (bx, by) in BerryDots)
                {
                    int ddx = x - bx, ddy = y - by;
                    if (ddx * ddx + ddy * ddy <= 4) return ddx == -1 && ddy == -1 ? Shade(255, 170, 170, 0) : Shade(190, 28, 48, n * 10);
                }
                return Clear;
            }
            case BlockRegistry.TileHide:
            {
                double dx = (x - 7.5) / 6.8, dy = (y - 7.5) / 6.2;
                if (dx * dx + dy * dy + Hashing.Unit(5, x / 3, y / 3, 7) * 0.35 > 1.1) return Clear;
                return Shade(128, 92, 62, n * 12 + n2 * 10);
            }
            case BlockRegistry.TileFeather:
            {
                int d = x - (15 - y);   // Abstand zur Diagonale
                if (y < 2 || y > 14) return Clear;
                if (d == 0) return Shade(150, 140, 130, 0);
                return System.Math.Abs(d) <= 2 && y < 12 ? Shade(236, 236, 230, n * 8) : Clear;
            }
            case BlockRegistry.TileStick:
                return Seg(x, y, 3, 13, 12, 2) <= 0.9 ? Shade(122, 88, 52, n * 10 + (x + y) % 3 * -6) : Clear;
            case BlockRegistry.TileFiber:
            {
                for (int k = 0; k < 4; k++)
                {
                    double cx = 5 + k * 2 + System.Math.Sin(y * 0.45 + k) * 1.2;
                    if (System.Math.Abs(x - cx) < 0.6 && y >= 2 + k % 2 && y <= 14) return Shade(150, 170, 80, n * 14 - k * 6);
                }
                return Clear;
            }
            case BlockRegistry.TileCordage:
            {
                double dx = x - 7.5, dy = y - 7.5;
                double r = System.Math.Sqrt(dx * dx + dy * dy);
                if (r < 2.5 || r > 6.8) return Clear;
                double angle = System.Math.Atan2(dy, dx);
                return Shade(186, 160, 108, ((int)((angle * 4 + r) * 1.5) % 2 == 0 ? -22 : 0) + n * 6);
            }
            case BlockRegistry.TileSapling:
            {
                if (x is 7 or 8 && y >= 8) return Shade(96, 70, 42, n * 8);
                foreach (var (lx, ly) in SaplingLeaves)
                {
                    double dx = x - lx, dy = y - ly;
                    if (dx * dx + dy * dy <= 4.2) return Shade(64, 132, 46, n * 14);
                }
                return Clear;
            }
            case BlockRegistry.TileClay:
                return Shade(146, 148, 164, n * 8 + n2 * 7 + (n2 > 0.7 ? 10 : 0));
            case BlockRegistry.TileClayBall:
            {
                double dx = (x - 7.5) / 5.6, dy = (y - 8.5) / 4.9;
                double d = dx * dx + dy * dy + Hashing.Unit(23, x, y, 9) * 0.12;
                if (d > 1) return Clear;
                return Shade(146, 148, 166, n * 8 - (dx + dy) * 14);
            }
            case BlockRegistry.TileCampfire:
            case BlockRegistry.TileCampfireLit:
            {
                if (tile == BlockRegistry.TileCampfireLit)
                {
                    // Flamme: unten breit, oben spitz
                    double half = (y - 3) * 0.32;
                    if (y >= 4 && y <= 13 && System.Math.Abs(x - 7.5) <= half + Hashing.Unit(41, x, y, 10) * 0.8)
                    {
                        double core = System.Math.Abs(x - 7.5) / System.Math.Max(0.5, half);
                        return core < 0.45 && y > 7 ? Shade(255, 232, 140, n * 6) : y < 8 ? Shade(255, 120, 30, n * 10) : Shade(255, 170, 50, n * 10);
                    }
                }
                if (y >= 14 && (x < 3 || x > 12 || x % 4 == 1)) return Shade(110, 110, 116, n * 14);   // Steinkreis
                if (Seg(x, y, 2, 15, 9, 5) <= 0.8 || Seg(x, y, 13, 15, 6, 5) <= 0.8 || Seg(x, y, 7.5, 15, 7.5, 6) <= 0.7)
                    return Shade(112, 80, 46, n * 10 + (tile == BlockRegistry.TileCampfireLit && y > 11 ? -30 : 0));
                return Clear;
            }
            case BlockRegistry.TileKilnTop:
            {
                bool log = (y / 4) % 2 == 0 && Hashing.Unit(61, x / 5, y / 4, 11) < 0.5;
                return log ? Shade(104, 80, 50, n * 8 + (x % 5 == 0 ? -18 : 0)) : Shade(196, 172, 96, n * 16 + n2 * 8);
            }
            case BlockRegistry.TileKilnSide:
                return y < 12 ? Shade(190, 166, 92, n * 16) : Shade(121, 86, 58, n * 12 + n2 * 8);
            case BlockRegistry.TileKilnLit:
            {
                double glow = Hashing.Unit(67, x / 2, y / 2, 12);
                if (glow > 0.55) return Shade(255, 140 + (int)(glow * 80), 40, n * 12);
                return glow > 0.3 ? Shade(150, 50, 20, n * 14) : Shade(48, 40, 36, n * 10);
            }
            case BlockRegistry.TileRawVessel:
            {
                bool body = ((x - 7.5) / 6.0) * ((x - 7.5) / 6.0) + ((y - 9.5) / 5.6) * ((y - 9.5) / 5.6) <= 1;
                bool neck = y >= 2 && y <= 5 && System.Math.Abs(x - 7.5) <= 3;
                if (!body && !neck) return Clear;
                return y == 2 ? Shade(170, 172, 186, 0) : Shade(146, 148, 164, n * 8 - x * 1.5);
            }
            case BlockRegistry.TileMudBrick:
            {
                int row = y / 4;
                int off = row % 2 == 0 ? 0 : 4;
                bool mortar = y % 4 == 3 || (x + off) % 8 == 7;
                return mortar ? Shade(196, 176, 136, n * 6) : Shade(168, 128, 82, n * 10 + n2 * 8);
            }
            case BlockRegistry.TileWattleDaub:
            {
                bool post = x is 0 or 15;
                bool weave = Hashing.Unit(71, x / 3, y, 13) < 0.08 && ((x / 3 + y / 3) % 2 == 0);
                if (post) return Shade(104, 80, 50, n * 8);
                return weave ? Shade(126, 96, 60, n * 10) : Shade(184, 160, 120, n * 9 + n2 * 9);
            }
            case BlockRegistry.TileCookedMeat:
            {
                double dx = (x - 7.5) / 6.5, dy = (y - 8) / 4.8;
                if (dx * dx + dy * dy > 1) return Clear;
                return dy < -0.55 ? Shade(226, 200, 170, n * 6) : Shade(124, 64, 36, n * 14 + (Hashing.Unit(73, x, y, 14) > 0.8 ? -24 : 0));
            }
            case BlockRegistry.TileCookedPoultry:
            {
                if (x >= 3 && x <= 5 && y >= 10 && y <= 13) return Shade(236, 228, 214, n * 6);
                double dx = (x - 9) / 5.0, dy = (y - 6.5) / 4.6;
                return dx * dx + dy * dy <= 1 ? Shade(196, 132, 60, n * 12) : Clear;
            }
            case BlockRegistry.TileFarmland:
                return Shade(92, 62, 40, n * 10 + n2 * 6 + (y % 4 == 1 ? -18 : y % 4 == 2 ? 8 : 0));
            case >= BlockRegistry.TileWheat0 and < BlockRegistry.TileWheat0 + 4:
            {
                int stage = tile - BlockRegistry.TileWheat0;
                int height = 4 + stage * 3 + (int)(Hashing.Unit(97, x, 0, 15) * 2);
                bool stalk = x % 3 != 1 && Hashing.Unit(98, x, 0, 16) < 0.85;
                if (!stalk || 16 - y > height) return Clear;
                bool ear = stage >= 2 && 16 - y > height - 3;
                if (ear) return stage == 3 ? Shade(222, 184, 92, n * 14) : Shade(150, 170, 70, n * 12);
                return stage == 3 ? Shade(196, 170, 90, n * 12) : Shade(84, 150, 52, n * 12 - (16 - y) * 1.2);
            }
            case >= BlockRegistry.TileCarrot0 and < BlockRegistry.TileCarrot0 + 4:
            {
                int stage = tile - BlockRegistry.TileCarrot0;
                int height = 3 + stage * 2;
                // Kraut in Büscheln
                bool leaf = (x is >= 3 and <= 5 || x is >= 10 and <= 12) && 16 - y <= height && Hashing.Unit(99, x, y, 17) < 0.75;
                if (leaf) return Shade(70, 140, 50, n * 14);
                if (stage == 3 && y >= 13 && (x is 4 or 11)) return Shade(230, 120, 30, n * 10);
                return Clear;
            }
            case BlockRegistry.TileWheatSeeds:
            {
                foreach (var (bx, by) in SeedDots)
                {
                    double dx = (x - bx) / 1.6, dy = (y - by) / 1.0;
                    if (dx * dx + dy * dy <= 1) return Shade(196, 164, 92, n * 12);
                }
                return Clear;
            }
            case BlockRegistry.TileWheatItem:
                if (Seg(x, y, 4, 15, 9, 4) <= 0.6 || Seg(x, y, 7, 15, 10, 5) <= 0.6 || Seg(x, y, 10, 15, 11, 6) <= 0.6) return Shade(190, 166, 90, n * 10);
                if (Seg(x, y, 9, 4, 10, 1) <= 1.3 || Seg(x, y, 10, 5, 12, 2) <= 1.3 || Seg(x, y, 11, 6, 13, 3) <= 1.2) return Shade(226, 190, 100, n * 14);
                return Clear;
            case BlockRegistry.TileRoastedGrain:
            {
                double dx = (x - 7.5) / 6.5, dy = (y - 10) / 4.0;
                if (dx * dx + dy * dy > 1) return Clear;
                return Hashing.Unit(101, x, y, 18) < 0.6 ? Shade(150, 96, 44, n * 14) : Shade(110, 70, 34, n * 10);
            }
            case BlockRegistry.TileCarrotItem:
                if (Seg(x, y, 4, 13, 10, 6) <= 1.9 - Seg(x, y, 10, 6, 10, 6) * 0.15) return Shade(232, 122, 30, n * 10 + (x + y) % 4 * -5);
                if (Seg(x, y, 10, 6, 13, 2) <= 0.7 || Seg(x, y, 10, 6, 14, 5) <= 0.7) return Shade(70, 140, 50, n * 10);
                return Clear;
            case BlockRegistry.TileEgg:
            {
                double dx = (x - 7.5) / 4.6, dy = (y - 8.5) / (y < 8 ? 6.0 : 5.0);
                return dx * dx + dy * dy <= 1 ? Shade(232, 214, 186, n * 6 - dx * 12) : Clear;
            }
            case BlockRegistry.TileCookedEgg:
            {
                double dx = (x - 7.5) / 6.8, dy = (y - 8) / 5.6;
                double d = dx * dx + dy * dy + Hashing.Unit(103, x / 2, y / 2, 19) * 0.2;
                if (d > 1) return Clear;
                double yx = (x - 7) / 2.6, yy = (y - 7.5) / 2.6;
                return yx * yx + yy * yy <= 1 ? Shade(244, 176, 40, n * 6) : Shade(246, 242, 230, n * 4);
            }
            case BlockRegistry.TileRot:
            {
                double dx = (x - 7.5) / 6.4, dy = (y - 9) / 5.0;
                if (dx * dx + dy * dy + Hashing.Unit(105, x / 2, y / 2, 20) * 0.3 > 1) return Clear;
                return Hashing.Unit(106, x, y, 21) < 0.3 ? Shade(110, 130, 60, n * 10) : Shade(70, 60, 44, n * 12);
            }
            case BlockRegistry.TileBone:
            {
                (double X, double Y)[] knobs = [(3.6, 10.6), (5.4, 12.4), (10.6, 3.6), (12.4, 5.4)];
                if (knobs.Any(k => (x + 0.5 - k.X) * (x + 0.5 - k.X) + (y + 0.5 - k.Y) * (y + 0.5 - k.Y) <= 2.6)) return Shade(236, 230, 212, n * 8);
                return Seg(x, y, 4.5, 11.5, 11.5, 4.5) <= 1.2 ? Shade(222, 214, 192, n * 8 - 6) : Clear;
            }
            case BlockRegistry.TileBoneMeal:
                return Pile(tile, x, y, n, (234, 230, 216), (204, 198, 180), 0.15);
            case BlockRegistry.TileManure:
            {
                (double X, double Y, double R)[] lumps = [(5, 11.5, 3.2), (10.5, 11.5, 3.0), (7.8, 7.5, 2.8)];
                foreach (var (lx, ly, lr) in lumps)
                {
                    double dx = x + 0.5 - lx, dy = y + 0.5 - ly;
                    if (dx * dx + dy * dy > lr * lr) continue;
                    return Hashing.Unit(107, x, y, 22) < 0.12 ? Shade(120, 120, 60, n * 8) : Shade(98, 70, 42, n * 12 - dy * 6);
                }
                return Clear;
            }
            case BlockRegistry.TileWoodAsh:
                return Pile(tile, x, y, n, (150, 148, 144), (70, 66, 62), 0.12);
            case BlockRegistry.TilePotash:
                return Pile(tile, x, y, n, (206, 202, 212), (246, 246, 250), 0.25);
            case BlockRegistry.TileFertilizer:
            {
                var p = Pile(tile, x, y, n, (88, 64, 42), (226, 222, 206), 0.12);
                return p.A > 0 && Hashing.Unit(109, x, y, 25) < 0.1 ? Shade(140, 138, 134, n * 8) : p;
            }
            case >= BlockRegistry.TileSoil0 and < BlockRegistry.TileSoil0 + 12:
            {
                int k = (tile - BlockRegistry.TileSoil0) / 3, kind = (tile - BlockRegistry.TileSoil0) % 3;
                int tier = k < 2 ? k : k + 1;
                var (r, g, b) = SoilColor(tier);
                if (kind == 1)
                {
                    int edge = 3 + (int)(Hashing.Unit(4242, x, 0, 0) * 3);
                    return y < edge ? Shade(92, 152, 54, n * 12) : Shade(r, g, b, n * 12 + n2 * 8);
                }
                if (kind == 2)
                    return Shade(r * 76 / 100, g * 72 / 100, b * 69 / 100, n * 10 + n2 * 6 + (y % 4 == 1 ? -18 : y % 4 == 2 ? 8 : 0));
                // Fruchtbare Erde hat helle Krümel, karge Erde kleine Steinchen.
                double speck = Hashing.Unit(tile * 31, x, y, 7);
                if (tier >= 3 && speck < 0.05) return Shade(r + 40, g + 30, b + 18, 0);
                if (tier <= 1 && speck < 0.08) return Shade(150, 146, 138, n * 10);
                return Shade(r, g, b, n * 12 + n2 * 8);
            }
            default:
                return MetalAgePixel(tile, x, y, n, n2);
        }
    }

    private static readonly (byte, byte, byte, byte) Clear = (0, 0, 0, 0);

    /// <summary>Ein Häufchen Pulver (Knochenmehl, Asche, Dünger) mit eingestreuten Körnchen einer zweiten Farbe.</summary>
    private static (byte R, byte G, byte B, byte A) Pile(int tile, int x, int y, double n, (int R, int G, int B) color, (int R, int G, int B) speck, double speckShare)
    {
        double dx = (x + 0.5 - 8) / 6.6, dy = (y + 0.5 - 11.5) / (y + 0.5 < 11.5 ? 6.2 : 3.2);
        if (dx * dx + dy * dy + Hashing.Unit(tile * 13, x / 2, y / 2, 23) * 0.18 > 1) return Clear;
        if (Hashing.Unit(tile * 17, x, y, 24) < speckShare) return Shade(speck.R, speck.G, speck.B, n * 8);
        return Shade(color.R, color.G, color.B, n * 10 - (y - 11) * 3);
    }

    /// <summary>Grundfarbe der Erde je Fruchtbarkeitsstufe: karg hell und graubraun, fruchtbar dunkel. Blasser, als Erde aussieht: Das Sonnenlicht macht sie im Spiel wärmer.</summary>
    private static (int R, int G, int B) SoilColor(int tier) => tier switch
    {
        0 => (150, 133, 112),
        1 => (130, 107, 87),
        3 => (86, 66, 52),
        4 => (60, 46, 37),
        _ => (112, 88, 70),
    };

    private static readonly (int X, int Y)[] SaplingLeaves = [(5, 7), (10, 6), (7, 4), (9, 10), (5, 11)];

    /// <summary>Abstand des Pixels (Mitte) zur Strecke von (x0, y0) bis (x1, y1).</summary>
    private static double Seg(int px, int py, double x0, double y0, double x1, double y1)
    {
        double x = px + 0.5, y = py + 0.5, dx = x1 - x0, dy = y1 - y0;
        double len2 = dx * dx + dy * dy;
        double t = len2 == 0 ? 0 : System.Math.Clamp(((x - x0) * dx + (y - y0) * dy) / len2, 0, 1);
        double ex = x0 + t * dx - x, ey = y0 + t * dy - y;
        return System.Math.Sqrt(ex * ex + ey * ey);
    }

    private static readonly (int X, int Y)[] SeedDots = [(5, 5), (10, 4), (7, 8), (4, 11), (11, 10), (8, 13)];

    private static readonly (int X, int Y)[] BerryDots = [(5, 6), (10, 5), (8, 9), (4, 11), (11, 11), (7, 13)];

    private static (byte R, byte G, byte B, byte A) Shade(int r, int g, int b, double delta) =>
        (Clamp(r + delta), Clamp(g + delta), Clamp(b + delta), 255);

    private static byte Clamp(double v) => (byte)System.Math.Clamp((int)System.Math.Round(v), 0, 255);
}

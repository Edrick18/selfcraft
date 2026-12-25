using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Kacheln von Meilenstein 4: Erze, Metalle, Gussformen, Werkzeuge und Rüstungen aus Metall, Lager, Öfen, Türen.</summary>
public static partial class TextureAtlas
{
    /// <summary>Grundfarbe eines Metalls: stumpf und erdig, damit Barren, Platten und Rüstung zu den Blöcken passen (Vintage-Ton).</summary>
    public static (int R, int G, int B) MetalColor(Metal m) => m switch
    {
        Metal.Tin => (178, 178, 173),
        Metal.CastIron => (84, 82, 80),
        Metal.Gold => (204, 168, 92),
        Metal.Stainless => StainlessLook.Body,
        Metal.Brass => (188, 148, 72),
        Metal.Glass => (176, 208, 200),
        _ => ToolMaterials.Get(m).Color,
    };

    /// <summary>Kacheln der Materialien, die später dazukamen: dieselben Maler wie für die alten, mit ihrer Farbe.</summary>
    private static (byte R, byte G, byte B, byte A) MaterialPixel(int tile, int x, int y, double n)
    {
        var (m, part, edge) = ToolMaterials.TileContent(tile);
        var c = m.Color;
        if (part is not { } p) return Clear; // Flächen und Schneiden zeichnet MaterialTexel
        return p switch
        {
            MaterialPart.Ingot => IngotPixel(c, x, y, n),
            MaterialPart.Plate => PlatePixel(c, x, y, n),
            MaterialPart.Piece => PiecePixel(c, x, y, n),
            >= MaterialPart.Helmet and <= MaterialPart.Legs => ArmorPixel((ArmorPiece)(p - MaterialPart.Helmet), c, x, y, n),
            _ => Clear, // Werkzeuge und Geschosse zeichnet schon Pixel aus ihren Körpern
        };
    }

    private static (byte R, byte G, byte B, byte A) PlatePixel((int R, int G, int B) c, int x, int y, double n) =>
        x < 2 || x > 13 || y < 4 || y > 12 ? Clear : Shade(c.R, c.G, c.B, n * 5 + (y == 4 ? 30 : y == 12 ? -24 : 0) + (x == 2 ? -12 : 0));

    /// <summary>Angefangenes Schmiedestück: flacher, unregelmäßig ausgeschmiedeter Fladen mit Hammerspuren.</summary>
    private static (byte R, byte G, byte B, byte A) PiecePixel((int R, int G, int B) c, int x, int y, double n)
    {
        double dx = (x - 7.5) / 6.2, dy = (y - 8.5) / 4.2;
        double edge = dx * dx + dy * dy + (System.Math.Sin(x * 1.7) + System.Math.Cos(y * 2.3)) * 0.06;
        if (edge > 1) return Clear;
        bool dent = (x * 7 + y * 3) % 9 == 0;
        return Shade(c.R, c.G, c.B, n * 8 + (y < 7 ? 22 : y > 10 ? -20 : 0) + (dent ? -26 : 0));
    }

    private static (byte R, byte G, byte B, byte A) MetalAgePixel(int tile, int x, int y, double n, double n2)
    {
        switch (tile)
        {
            case >= BlockRegistry.TileOre0 and < BlockRegistry.TileOre0 + 5:
                return OrePixel(tile - BlockRegistry.TileOre0, tile, x, y, n, n2, OreGrade.Medium);
            case >= BlockRegistry.TileGradedOre0 and < BlockRegistry.TileGradedOre0 + 9:
            {
                int i = tile - BlockRegistry.TileGradedOre0;
                return OrePixel(i / 3, tile, x, y, n, n2, (i % 3) switch { 0 => OreGrade.Poor, 1 => OreGrade.Rich, _ => OreGrade.Bountiful });
            }
            case BlockRegistry.TileLimestone:
                return Shade(196, 190, 170, n * 8 + n2 * 6 + (y % 5 == 0 ? -14 : 0) + (Hashing.Unit(201, x, y, 30) < 0.05 ? -30 : 0));
            case BlockRegistry.TileCharcoal:
                return Lump(tile, x, y, n, (40, 38, 38), (90, 88, 86), 0.18, 0);
            case BlockRegistry.TileCopperNugget:
                return Lump(tile, x, y, n, (178, 146, 74), (96, 150, 104), 0.12, 0);
            case BlockRegistry.TileCassiterite:
                return Lump(tile, x, y, n, (70, 52, 42), (180, 170, 160), 0.15, 1);
            case BlockRegistry.TileIronOreChunk:
                return Lump(tile, x, y, n, (132, 66, 46), (64, 48, 44), 0.25, 2);
            case BlockRegistry.TileSaltpeter:
                return Pile(tile, x, y, n, (238, 238, 232), (200, 200, 190), 0.3);
            case BlockRegistry.TilePhosphorite:
                return Lump(tile, x, y, n, (126, 112, 92), (200, 186, 120), 0.12, 3);
            case BlockRegistry.TileQuicklime:
                return Pile(tile, x, y, n, (244, 242, 236), (214, 212, 204), 0.2);
            case BlockRegistry.TileMortar:
                return Pile(tile, x, y, n, (176, 172, 164), (120, 116, 110), 0.18);
            case BlockRegistry.TileRawBrick:
            case BlockRegistry.TileBrick:
            {
                if (x < 2 || x > 13 || y < 5 || y > 11) return Clear;
                bool raw = tile == BlockRegistry.TileRawBrick;
                double edge = y == 5 ? 14 : y == 11 ? -18 : 0;
                return raw ? Shade(146, 148, 164, n * 8 + edge) : Shade(170, 74, 52, n * 12 + edge);
            }
            case BlockRegistry.TileBloom:
            {
                var p = Lump(tile, x, y, n, (82, 78, 80), (40, 34, 34), 0.3, 4);
                return p.A > 0 && Hashing.Unit(211, x, y, 31) < 0.06 ? Shade(220, 110, 40, 0) : p;
            }
            case BlockRegistry.TileTallow:
                return Lump(tile, x, y, n, (232, 222, 170), (250, 246, 220), 0.15, 5);
            case BlockRegistry.TileBlisterSteel:
            {
                // Vintage-Treue 7, Teil 4c: Stahlbarren mit dunklen Blasen und Schlacke
                var px = IngotPixel(MetalColor(Metal.Steel), x, y, n);
                if (px.A == 0) return px;
                return Hashing.Unit(355, x, y, 7) < 0.22 ? Shade(58, 56, 60, n * 6) : px;
            }
            case >= BlockRegistry.TileIngot0 and < BlockRegistry.TileIngot0 + Metals.MetalCount:
                return IngotPixel(MetalColor((Metal)(tile - BlockRegistry.TileIngot0)), x, y, n);
            case >= BlockRegistry.TileRawMold0 and < BlockRegistry.TileRawMold0 + Metals.ShapeCount:
                return MoldPixel((MoldShape)(tile - BlockRegistry.TileRawMold0), raw: true, x, y, n);
            case BlockRegistry.TileRawAnvilMold:
                return MoldPixel(MoldShape.Anvil, raw: true, x, y, n);
            case BlockRegistry.TileAnvilMold:
                return MoldPixel(MoldShape.Anvil, raw: false, x, y, n);
            case BlockRegistry.TileRawPotMold or BlockRegistry.TilePotMold:
                return MoldPixel(MoldShape.Pot, raw: tile == BlockRegistry.TileRawPotMold, x, y, n);
            case BlockRegistry.TileRawGearMold or BlockRegistry.TileGearMold:
                return MoldPixel(MoldShape.Gear, raw: tile == BlockRegistry.TileRawGearMold, x, y, n);
            case BlockRegistry.TileRawPipeMold or BlockRegistry.TilePipeMold:
                return MoldPixel(MoldShape.Pipe, raw: tile == BlockRegistry.TileRawPipeMold, x, y, n);
            case BlockRegistry.TileCastGear:
                return Workpieces.GearCavity(x, y) && !(System.Math.Abs(x - 7.5) < 1.2 && System.Math.Abs(y - 7.5) < 1.2)
                    ? Shade(86, 84, 88, n * 10 + (y < 7 ? 12 : -6)) : Clear;
            case BlockRegistry.TileCastPipe:
                return y is >= 5 and <= 10 && x is >= 1 and <= 14
                    ? Shade(86, 84, 88, n * 8 + (y == 5 ? 18 : y == 10 ? -18 : 0) + (x is 1 or 2 or 13 or 14 ? 10 : 0)) : Clear;
            case >= BlockRegistry.TileMold0 and < BlockRegistry.TileMold0 + Metals.ShapeCount:
                return MoldPixel((MoldShape)(tile - BlockRegistry.TileMold0), raw: false, x, y, n);
            case >= BlockRegistry.TileArmor0 and < BlockRegistry.TileArmor0 + 4 * Metals.ArmorCount:
            {
                int i = tile - BlockRegistry.TileArmor0;
                return ArmorPixel((ArmorPiece)(i % Metals.ArmorCount), MetalColor(Metals.ToolMetals[i / Metals.ArmorCount]), x, y, n);
            }
            case BlockRegistry.TileCart:
            {
                double wx = x + 0.5 - 5, wy = y + 0.5 - 12.5;
                double w = wx * wx + wy * wy;
                if (w <= 9) return w <= 1.2 ? Shade(60, 50, 40, 0) : Shade(110, 80, 48, n * 8);
                if (x >= 1 && x <= 14 && y >= 5 && y <= 10) return Shade(150, 112, 66, n * 8 + (x % 4 == 0 ? -16 : 0) + (y == 5 ? 14 : 0));
                if (Seg(x, y, 14, 7, 15.5, 3) <= 0.7) return Shade(110, 80, 48, 0);
                return Clear;
            }
            case BlockRegistry.TilePlanks:
                return Shade(170, 132, 82, n * 6 + (y % 4 == 3 ? -26 : 0) + Hashing.Unit(221, x / 5 + (y / 4) * 3, y / 4, 32) * 12);
            case BlockRegistry.TileBellowsTop:
                return Shade(150, 112, 66, n * 6 + (x % 4 == 3 ? -18 : 0));
            case BlockRegistry.TileBellowsSide:
            {
                if (y < 3 || y > 12) return Shade(150, 112, 66, n * 6);
                return Shade(120, 84, 56, n * 8 + ((y - 3) % 3 == 0 ? -26 : 6));
            }
            case BlockRegistry.TileBrickWall:
                return BrickPixel(x, y, n, n2, (166, 70, 50));
            case BlockRegistry.TileSmelterTop:
            {
                double dx = x - 7.5, dy = y - 7.5;
                return dx * dx + dy * dy < 12 ? Shade(36, 30, 28, n * 6) : Shade(168, 140, 108, n * 10 + n2 * 6);
            }
            case BlockRegistry.TileSmelterSide:
            case BlockRegistry.TileSmelterLit:
            {
                bool mouth = x >= 5 && x <= 10 && y >= 10 && y <= 14;
                if (mouth) return tile == BlockRegistry.TileSmelterLit ? Shade(255, 140 + (int)(Hashing.Unit(231, x, y, 33) * 90), 40, n * 8) : Shade(36, 30, 28, n * 6);
                return Shade(168, 140, 108, n * 10 + n2 * 6 + (Hashing.Unit(232, x / 3, y / 2, 34) < 0.1 ? -18 : 0));
            }
            case BlockRegistry.TileBloomeryTop:
            {
                double dx = x - 7.5, dy = y - 7.5;
                return dx * dx + dy * dy < 10 ? Shade(30, 26, 24, n * 6) : BrickPixel(x, y, n, n2, (150, 70, 52));
            }
            case BlockRegistry.TileBloomerySide:
            case BlockRegistry.TileBloomeryLit:
            {
                bool mouth = x >= 6 && x <= 9 && y >= 11 && y <= 14;
                if (mouth) return tile == BlockRegistry.TileBloomeryLit ? Shade(255, 120 + (int)(Hashing.Unit(233, x, y, 35) * 100), 30, n * 8) : Shade(30, 26, 24, 0);
                return BrickPixel(x, y, n, n2, (150, 70, 52));
            }
            case BlockRegistry.TileForgeSide:
                return BrickPixel(x, y, n, n2, (150, 76, 56));
            case BlockRegistry.TileAnvilTop:
                // Amboss-Umbau, Teil A: blank geschliffene Bahn mit feinen Schleifspuren
                return Shade(104, 108, 116, n * 4 + (y % 4 == 1 ? 8 : 0) + (Hashing.Unit(356, x, y, 3) < 0.05 ? -18 : 0));
            case BlockRegistry.TileAnvilSide:
                // geschmiedetes Eisen, dunkel mit Hammerschlag
                return Shade(58, 60, 66, n * 7 + (Hashing.Unit(357, x / 2, y / 2, 5) < 0.18 ? -10 : 0));
            case >= BlockRegistry.TileCopperAnvilTop and < BlockRegistry.TileCopperAnvilTop + 6:
            {
                // Teil D: gegossener Kupfer- und Bronzeamboss; Bahn blank, Körper dunkler mit Gusshaut
                int k = tile - BlockRegistry.TileCopperAnvilTop;
                var c = MetalColor(k < 3 ? Metal.Copper : Metal.Bronze);
                switch (k % 3)
                {
                    case 0:
                        return Shade(c.R, c.G, c.B, n * 4 + (y % 4 == 1 ? 10 : 0) + (Hashing.Unit(356, x, y, 3) < 0.05 ? -18 : 0));
                    case 1:
                        return Shade(c.R * 70 / 100, c.G * 70 / 100, c.B * 70 / 100, n * 7 + (Hashing.Unit(358, x / 2, y / 2, 5) < 0.2 ? -8 : 0));
                    default:
                        if (!AnvilSilhouette(x, y)) return Clear;
                        return y == 4 ? Shade(c.R, c.G, c.B, n * 4 + 10) : Shade(c.R * 70 / 100, c.G * 70 / 100, c.B * 70 / 100, n * 6 + (x == 2 || x == 12 ? -8 : 0));
                }
            }
            case BlockRegistry.TileAnvilItem:
            {
                // Seitenansicht: Fuß, Taille, Körper mit Bahn, Horn nach rechts, Ferse links
                if (!AnvilSilhouette(x, y)) return Clear;
                return y == 4 ? Shade(150, 154, 162, n * 4) : Shade(66, 68, 76, n * 6 + (x == 2 || x == 12 ? -8 : 0));
            }
            case BlockRegistry.TileOilLamp:
            {
                // Vintage-Treue 7, Teil 4: flache Schale aus gebranntem Ton (Seiten = untere Zeilen), oben Fett und die Flamme in der Mitte
                if (y >= 12) return Shade(176, 100, 62, n * 8 + (y == 12 ? 18 : 0));
                double r = System.Math.Sqrt((x + 0.5 - 8) * (x + 0.5 - 8) + (y + 0.5 - 8) * (y + 0.5 - 8));
                if (r <= 1.3) return Shade(255, 226, 130, 0);
                if (r <= 2.2) return Shade(96, 66, 34, n * 6);
                return Shade(176, 100, 62, n * 8 + 10);
            }
            case BlockRegistry.TileOilLampItem:
            case BlockRegistry.TileRawOilLamp:
            case BlockRegistry.TileOilLampEmpty:
            {
                bool lit = tile == BlockRegistry.TileOilLampItem;
                var (r, g, b) = tile == BlockRegistry.TileRawOilLamp ? (146, 148, 164) : (176, 100, 62);
                if (lit && Seg(x, y, 7.5, 2, 7.5, 5) <= 1.0) return Shade(255, 200, 90, 0);
                double dx = (x + 0.5 - 8) / 5.5, dy = (y + 0.5 - 10) / 3.2;
                if (dx * dx + dy * dy <= 1) return Shade(r, g, b, n * 8 - dy * 14);
                if (Seg(x, y, 13, 9, 15, 7) <= 0.8) return Shade(r * 85 / 100, g * 85 / 100, b * 85 / 100, 0);
                return y == 6 && x >= 6 && x <= 9 ? Shade(r * 70 / 100, g * 70 / 100, b * 70 / 100, 0) : Clear;
            }
            case BlockRegistry.TileBucket:
            case BlockRegistry.TileBucketWater:
            case BlockRegistry.TileBucketLime:
            case BlockRegistry.TileBucketMilk:
            case BlockRegistry.TileBucketJuice0:
            case BlockRegistry.TileBucketJuice0 + 1:
            case BlockRegistry.TileBucketJuice0 + 2:
            case BlockRegistry.TileBucketWine0:
            case BlockRegistry.TileBucketWine0 + 1:
            case BlockRegistry.TileBucketWine0 + 2:
            case BlockRegistry.TileBucketBrew0:
            case BlockRegistry.TileBucketBrew0 + 1:
            case BlockRegistry.TileBucketBrew0 + 2:
            case BlockRegistry.TileBucketBrew0 + 3:
            case BlockRegistry.TileBucketBrew0 + 4:
                // Vintage-Treue 7, Teil 4b: Holzeimer von schräg oben, Henkel aus Zwirn, gefüllt blau oder weiß
                return WoodenBucket(x, y, n, tile switch
                {
                    BlockRegistry.TileBucketWater => Shade(64, 110, 200, n * 10),
                    BlockRegistry.TileBucketLime => Shade(226, 226, 214, n * 8),
                    BlockRegistry.TileBucketMilk => Shade(244, 240, 226, n * 5),
                    >= BlockRegistry.TileBucketJuice0 and < BlockRegistry.TileBucketJuice0 + 3 => Juice(tile - BlockRegistry.TileBucketJuice0, n * 8),
                    >= BlockRegistry.TileBucketWine0 and < BlockRegistry.TileBucketWine0 + 3 => Juice(3 + tile - BlockRegistry.TileBucketWine0, n * 8),
                    BlockRegistry.TileBucketBrew0 => Juice(6, n * 8),
                    BlockRegistry.TileBucketBrew0 + 1 => Foam(n),
                    BlockRegistry.TileBucketBrew0 + 2 => Juice(8, n * 8),
                    BlockRegistry.TileBucketBrew0 + 3 => Juice(9, n * 8),
                    BlockRegistry.TileBucketBrew0 + 4 => Juice(10, n * 8),
                    _ => Shade(70, 48, 30, n * 6),
                });
            case BlockRegistry.TileWaterLiquid:
            case BlockRegistry.TileSlakedLime:
            case BlockRegistry.TileMilkLiquid:
            {
                // Flüssigkeit im Fass als Tropfen
                double dx = (x + 0.5 - 8) / 4.5, dy = (y + 0.5 - 10) / 4.5;
                bool drop = dx * dx + dy * dy <= 1 || y >= 3 && y < 10 && System.Math.Abs(x + 0.5 - 8) <= (y - 3) * 0.6;
                if (!drop) return Clear;
                return tile switch
                {
                    BlockRegistry.TileWaterLiquid => Shade(64, 110, 200, n * 10 - dy * 12),
                    BlockRegistry.TileMilkLiquid => Shade(246, 243, 232, n * 5 - dy * 8),
                    _ => Shade(226, 226, 214, n * 8 - dy * 10),
                };
            }
            case BlockRegistry.TileJuice0:
            case BlockRegistry.TileJuice0 + 1:
            case BlockRegistry.TileJuice0 + 2:
            case BlockRegistry.TileWine0:
            case BlockRegistry.TileWine0 + 1:
            case BlockRegistry.TileWine0 + 2:
            case BlockRegistry.TileBrew0:
            case BlockRegistry.TileBrew0 + 1:
            case BlockRegistry.TileBrew0 + 2:
            case BlockRegistry.TileBrew0 + 3:
            case BlockRegistry.TileBrew0 + 4:
            {
                // Getränke: Saft als Tropfen
                double dx = (x + 0.5 - 8) / 4.5, dy = (y + 0.5 - 10) / 4.5;
                bool drop = dx * dx + dy * dy <= 1 || y >= 3 && y < 10 && System.Math.Abs(x + 0.5 - 8) <= (y - 3) * 0.6;
                return drop ? Juice(DrinkColor(tile, BlockRegistry.TileJuice0, BlockRegistry.TileWine0, BlockRegistry.TileBrew0), n * 8 - dy * 14) : Clear;
            }
            case BlockRegistry.TileJuiceTop0:
            case BlockRegistry.TileJuiceTop0 + 1:
            case BlockRegistry.TileJuiceTop0 + 2:
            case BlockRegistry.TileWineTop0:
            case BlockRegistry.TileWineTop0 + 1:
            case BlockRegistry.TileWineTop0 + 2:
            case BlockRegistry.TileBrewTop0:
            case BlockRegistry.TileBrewTop0 + 3:
            case BlockRegistry.TileBrewTop0 + 4:
                return Juice(DrinkColor(tile, BlockRegistry.TileJuiceTop0, BlockRegistry.TileWineTop0, BlockRegistry.TileBrewTop0), n * 7 + n2 * 6);
            case BlockRegistry.TileBrewTop0 + 2: // Wodka: klar, mit einem hellen Glanz
                return Juice(8, n * 5 + (x + y is 10 or 11 ? 16 : 0));
            case BlockRegistry.TileStillWater:
                return Shade(64, 110, 200, n * 10 + n2 * 8);
            case BlockRegistry.TileStillItem:
                return StillPixel(x, y, n);
            case BlockRegistry.TileCupVodka:
                return CupPixel(x, y, n, 8, raw: false);
            case BlockRegistry.TileCupMead:
                return CupPixel(x, y, n, 10, raw: false);
            case >= BlockRegistry.TileFurPelt and <= BlockRegistry.TileStrawMat: // Schlafen: Pelz, Steppstoff, Symbole
                return BedPixel(tile, x, y, n, n2);
            case >= BlockRegistry.TileHive and <= BlockRegistry.TileBeeswax: // Teil 5: Bienen
                return BeePixel(tile, x, y, n, n2);
            case BlockRegistry.TileBrewTop0 + 1: // Bier: Schaum mit durchscheinendem Gold
                return Hashing.Unit(441, x, y, 3) < 0.22 ? Juice(7, n * 8) : Foam(n + n2 * 0.6);
            case BlockRegistry.TileCupJuice0:
            case BlockRegistry.TileCupJuice0 + 1:
            case BlockRegistry.TileCupJuice0 + 2:
            case BlockRegistry.TileCupWine0:
            case BlockRegistry.TileCupWine0 + 1:
            case BlockRegistry.TileCupWine0 + 2:
                return CupPixel(x, y, n, tile >= BlockRegistry.TileCupWine0 ? 3 + tile - BlockRegistry.TileCupWine0 : tile - BlockRegistry.TileCupJuice0, raw: false);
            case BlockRegistry.TileCupBeer:
                return CupPixel(x, y, n, 7, raw: false);
            case BlockRegistry.TileSoakedGrain: // helles Korn mit grünen Keimen
                return Pile(tile, x, y, n, (222, 196, 126), (128, 172, 76), 0.16);
            case BlockRegistry.TileMalt: // gedarrt, braun
                return Pile(tile, x, y, n, (168, 112, 54), (112, 70, 32), 0.3);
            case BlockRegistry.TileCup:
                return CupPixel(x, y, n, -1, raw: false);
            case BlockRegistry.TileRawCup:
                return CupPixel(x, y, n, -1, raw: true);
            case BlockRegistry.TileCrudeDoor:
            {
                // Vintage-Treue 7, Teil 4: grobe Stangen nebeneinander, oben und unten mit Zwirn gebunden
                if (y is 2 or 3 or 12 or 13) return Shade(150, 128, 84, n * 10 + (x % 2 == 0 ? -10 : 0));
                int col = x % 4;
                return col == 3 ? Shade(58, 42, 28, n * 6) : Shade(112, 82, 52, n * 14 + (col == 0 ? 12 : 0) + (Hashing.Unit(347, x, y / 3, 5) < 0.2 ? -18 : 0));
            }
            case BlockRegistry.TileCrudeDoorItem:
            {
                if (x < 4 || x > 11 || y < 1 || y > 14) return Clear;
                if (y is 3 or 12) return Shade(150, 128, 84, n * 10);
                return (x - 4) % 3 == 2 ? Shade(58, 42, 28, n * 6) : Shade(112, 82, 52, n * 14);
            }
            case BlockRegistry.TileWoodDoor:
            {
                // der Griff ist am Modell (Teil 8), nicht mehr aufgemalt
                bool frame = x is 0 or 15 || y is 0 or 15 || y == 7;
                return frame ? Shade(110, 80, 48, n * 6) : Shade(160, 122, 74, n * 6 + (x % 4 == 3 ? -18 : 0));
            }
            case BlockRegistry.TileIronDoor:
            {
                bool rivet = (x is 2 or 13) && (y is 2 or 13 or 7);
                if (rivet) return Shade(200, 200, 206, 0);
                return Shade(128, 130, 138, n * 6 + (x is 0 or 15 || y is 0 or 15 ? -20 : 0) + (y == 7 ? -12 : 0));
            }
            case BlockRegistry.TileWoodDoorItem:
            case BlockRegistry.TileIronDoorItem:
            {
                if (x < 4 || x > 11 || y < 1 || y > 14) return Clear;
                bool iron = tile == BlockRegistry.TileIronDoorItem;
                if (x == 10 && y == 8) return Shade(40, 40, 44, 0);
                bool frame = x is 4 or 11 || y is 1 or 14 || y == 7;
                return iron ? Shade(128, 130, 138, n * 6 + (frame ? -20 : 0)) : Shade(160, 122, 74, n * 6 + (frame ? -30 : 0));
            }
            default:
                return MechanicPixel(tile, x, y, n, n2);
        }
    }

    /// <summary>Erz: Stein mit Flecken des Minerals.</summary>
    private static (byte R, byte G, byte B, byte A) OrePixel(int k, int tile, int x, int y, double n, double n2, OreGrade grade)
    {
        double blob = Hashing.Unit(241 + k, x / 3, y / 3, 38) + Hashing.Unit(242 + k, x, y, 39) * 0.35;
        // Güte: armes Erz zeigt weniger Einsprengsel, ergiebiges viel mehr
        if (blob > 1.0 + (1 - (int)grade) * 0.12)
        {
            return k switch
            {
                0 => Hashing.Unit(243, x, y, 40) < 0.3 ? Shade(80, 150, 110, n * 10) : Shade(206, 118, 60, n * 14),
                1 => Shade(64, 46, 38, n * 12 + (Hashing.Unit(244, x, y, 41) < 0.2 ? 60 : 0)),
                2 => Shade(150, 70, 44, n * 12),
                3 => Shade(236, 236, 228, n * 8),
                _ => Shade(150, 128, 96, n * 10 + (Hashing.Unit(245, x, y, 42) < 0.2 ? 40 : 0)),
            };
        }
        return Shade(124, 124, 128, n * 9 + n2 * 10 - (n2 < -0.85 ? 22 : 0));
    }

    /// <summary>Ein unregelmäßiger Brocken mit Einsprengseln.</summary>
    private static (byte R, byte G, byte B, byte A) Lump(int tile, int x, int y, double n, (int R, int G, int B) color, (int R, int G, int B) speck, double speckShare, int salt)
    {
        double dx = (x + 0.5 - 8) / 5.8, dy = (y + 0.5 - 9) / 4.8;
        double d = dx * dx + dy * dy + Hashing.Unit(251 + salt, x / 2, y / 2, 43) * 0.35;
        if (d > 1.05) return Clear;
        if (Hashing.Unit(252 + salt, x, y, 44) < speckShare) return Shade(speck.R, speck.G, speck.B, n * 8);
        return Shade(color.R, color.G, color.B, n * 12 - (dx + dy) * 16);
    }

    private static (byte R, byte G, byte B, byte A) IngotPixel((int R, int G, int B) c, int x, int y, double n)
    {
        if (y < 6 || y > 12) return Clear;
        int inset = (12 - y) / 2;
        if (x < 2 + inset || x > 13 - inset) return Clear;
        double light = y == 6 ? 36 : y <= 8 ? 16 : -10 - (y - 9) * 6;
        return Shade(c.R, c.G, c.B, n * 5 + light + (x == 2 + inset ? -14 : 0));
    }

    /// <summary>Gussform: flacher Tonblock mit der Vertiefung der Form.</summary>
    /// <summary>Seitenansicht des Ambosses fürs Inventarbild: Fuß, Taille, Körper mit Bahn, Horn nach rechts, Ferse links.</summary>
    private static bool AnvilSilhouette(int x, int y)
    {
        bool foot = y >= 13 && x >= 3 && x <= 12;
        bool waist = y >= 9 && y < 13 && x >= 5 && x <= 10;
        bool body = y >= 4 && y < 9 && x >= 2 && x <= 12;
        bool horn = y >= 4 && x > 12 && x <= 15 && y < 4 + (16 - x) * 0.9;
        bool heel = y >= 4 && y < 6 && x >= 0 && x < 2;
        return foot || waist || body || horn || heel;
    }

    private static (byte R, byte G, byte B, byte A) MoldPixel(MoldShape shape, bool raw, int x, int y, double n)
    {
        if (x < 1 || x > 14 || y < 3 || y > 13) return Clear;
        var (r, g, b) = raw ? (146, 148, 164) : (182, 104, 66);
        bool cavity = MoldCavity(shape, x, y);
        if (cavity) return Shade(r * 55 / 100, g * 55 / 100, b * 55 / 100, n * 6);
        return Shade(r, g, b, n * 8 + (y == 3 ? 16 : y == 13 ? -16 : 0));
    }

    private static bool MoldCavity(MoldShape shape, int x, int y) => shape switch
    {
        MoldShape.Ingot => x >= 4 && x <= 11 && y >= 6 && y <= 10,
        MoldShape.Pickaxe => Seg(x, y, 3, 9, 8, 5.5) <= 1.0 || Seg(x, y, 8, 5.5, 12, 9) <= 1.0,
        MoldShape.Axe => Seg(x, y, 4, 8, 9, 8) <= 0.9 || (x >= 9 && x <= 12 && y >= 5 && y <= 11),
        MoldShape.Shovel => (x >= 7 && x <= 11 && y >= 5 && y <= 11) || Seg(x, y, 3, 8, 7, 8) <= 0.7,
        MoldShape.Hoe => Seg(x, y, 3, 9, 10, 9) <= 0.8 || (x >= 10 && x <= 12 && y >= 6 && y <= 11),
        MoldShape.Knife => Seg(x, y, 4, 9, 11, 7) <= 0.9,
        MoldShape.Sword => Seg(x, y, 2, 8, 12, 8) <= 0.9 || (x == 4 && y >= 6 && y <= 10),
        MoldShape.Anvil => Workpieces.AnvilCavity(x, y) && y >= 4 && y <= 12,
        MoldShape.Pot => Workpieces.PotCavity(x, y),
        MoldShape.Gear => Workpieces.GearCavity(x, y),
        MoldShape.Pipe => Workpieces.PipeCavity(x, y),
        MoldShape.Pane => Workpieces.PaneCavity(x, y),
        // acht Mulden in zwei Reihen, dazwischen die Gießrinne
        MoldShape.Ball => y is 7 or 8 && x is >= 2 and <= 13 || x is 2 or 3 or 5 or 6 or 9 or 10 or 12 or 13 && y is 4 or 5 or 10 or 11 || x is 3 or 6 or 9 or 12 && y is 6 or 9,
        _ => (x >= 8 && x <= 12 && y >= 5 && y <= 10) || Seg(x, y, 3, 8, 8, 8) <= 0.7,
    };

    private static (byte R, byte G, byte B, byte A) ArmorPixel(ArmorPiece piece, (int R, int G, int B) c, int x, int y, double n)
    {
        bool inside = piece switch
        {
            ArmorPiece.Helmet => (x - 7.5) * (x - 7.5) / 36 + (y - 9.0) * (y - 9.0) / 36 <= 1 && y <= 11 && !(y >= 8 && x >= 5 && x <= 10 && y <= 9),
            ArmorPiece.Chest => y >= 2 && y <= 14 && (x >= 4 && x <= 11 || y <= 6 && x >= 1 && x <= 14) && !(y <= 3 && x >= 6 && x <= 9),
            ArmorPiece.Legs => y >= 2 && y <= 14 && x >= 3 && x <= 12 && !(y >= 6 && x >= 7 && x <= 8),
            _ => y >= 8 && y <= 14 && (x >= 2 && x <= 6 || x >= 9 && x <= 13) && !(y <= 11 && (x is 2 or 9)),
        };
        if (!inside) return Clear;
        double band = piece == ArmorPiece.Chest && y == 9 ? -24 : piece == ArmorPiece.Legs && y == 2 ? -24 : 0;
        return Shade(c.R, c.G, c.B, n * 8 + band - (x + y) * 0.8 + 10);
    }

    /// <summary>Holzeimer von schräg oben mit Henkel aus Zwirn; <paramref name="contents"/> ist die Farbe der Füllung (Eimer und Eimer mit …).</summary>
    private static (byte R, byte G, byte B, byte A) WoodenBucket(int x, int y, double n, (byte R, byte G, byte B, byte A) contents)
    {
        if (y is >= 2 and <= 4 && System.Math.Abs(System.Math.Sqrt((x + 0.5 - 8) * (x + 0.5 - 8) + (y + 0.5 - 6) * (y + 0.5 - 6) * 4) - 5.2) < 0.7)
            return Shade(150, 128, 84, 0);
        if (y < 5 || y > 14) return Clear;
        double half = 5.5 - (y - 5) * 0.18;
        if (System.Math.Abs(x + 0.5 - 8) > half) return Clear;
        if (y <= 6) return System.Math.Abs(x + 0.5 - 8) > half - 1.2 ? Shade(96, 66, 42, n * 6) : contents;
        if (y is 8 or 12) return Shade(70, 70, 74, n * 6);
        return Shade(150, 112, 70, n * 10 + ((int)(x + 0.5 - 8 + 8) % 3 == 0 ? -14 : 0));
    }

    private static (byte R, byte G, byte B, byte A) BrickPixel(int x, int y, double n, double n2, (int R, int G, int B) c)
    {
        int row = y / 4;
        int off = row % 2 == 0 ? 0 : 4;
        bool mortar = y % 4 == 3 || (x + off) % 8 == 7;
        return mortar ? Shade(190, 184, 172, n * 6) : Shade(c.R, c.G, c.B, n * 10 + n2 * 8);
    }
}

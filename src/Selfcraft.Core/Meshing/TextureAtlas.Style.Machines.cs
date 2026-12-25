using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Vintage-Ton, zweiter Teil der Metalle: Tore, Strom und die Maschinen der Moderne. Sie sind fast sauber: stumpfer Lack in erkennbaren
/// Farben (Maschinengrün, Blau, Ocker, Elfenbein) mit feiner Narbung und einzelnen Kratzern, gebrochen weißes Email, matter Kunststoff. Was leuchtet, bleibt bei seinen alten Malern; Muster, die am Modell sitzen (Skalen,
/// Tafeln, Platinen, Solarzellen), behalten ihre Lage.
/// </summary>
public static partial class TextureAtlas
{
    // Lacke der Moderne: gedämpft, aber jede Farbe bleibt erkennbar
    private static readonly (int R, int G, int B)
        MachineGrey = (110, 123, 130), MachineGreen = (86, 103, 89), MachineOchre = (170, 132, 70), MachineRust = (160, 98, 60), MachineIvory = (192, 186, 168),
        MachineBlue = (74, 100, 120), Soot = (54, 53, 52);

    // ---------------- Tore ----------------

    private static Texel? GateStyle(int k, int x, int y)
    {
        switch (k)
        {
            case 3: return Beaten(8121, x, y, IronLook);
            case 4: return Beaten(8125, x, y, IronLook with { Body = (98, 98, 97), Dull = (80, 80, 80) }, 0, 0.6);
            case 9:
            {
                // Lamellen, je acht Bildpunkte hoch: oben rund und hell, zur Fuge hin dunkler
                double fold = (y & 7) switch { 0 => 5, 1 => 11, 2 => 6, 3 => 2, 4 => 0, 5 => -5, 6 => -11, _ => -30 };
                return Rolled(8151, x, y, ZincLook, fold, 0.5);
            }
            case 10: return Lacquer(8161, x, y, MachineGreen, 0.15);
            case 11: return Rolled(8171, y, x, IronLook with { Body = (112, 112, 112) });
            case 12: return Moulded(8181, x, y, Soot, (x & 7) is 2 or 5 ? -12 : 2);
            default: return null;
        }
    }

    // ---------------- Strom ----------------

    private static Texel? ElectricStyle(int k, int x, int y)
    {
        if (k >= BlockRegistry.ElectricSurfaceTiles) return null; // Symbole entstehen aus den Modellen
        int seed = 21200 + k * 10;
        switch (k)
        {
            case 0: // Kupferlitze: schräg verdrillt, in beiden Richtungen gleich, weil die Stränge überallhin laufen
                return Rolled(seed, x, y, CopperLook, ((x + y) & 3) switch { 0 => 12, 1 => 4, 2 => -17, _ => -3 }, 0.4);
            case 1: return ClothCable(seed, x, y);
            case 2: return Moulded(seed, x, y, (62, 58, 54), System.Math.Sin((x + y) * System.Math.PI / 8) * 4);
            case 3: return Winding(seed, y, x);
            case Models.ElCoilAcross: return Winding(21230, x, y);
            case 4: return Lacquer(seed, x, y, MachineGreen, 0.15, 0, CastLook);
            case 5: return Rolled(seed, x, y, BrassLook);
            case 6: return Enamel(seed, x, y, (190, 184, 168)); // Porzellan
            case 7: return Aged(seed, x, y, ElectricLineTexel(k, x, y)!.Value, 0.2, 0.8, 0.7);
            case 9: return Board(seed, x, y, (112, 80, 56), 8, false);
            case 10: return Moulded(seed, x, y, (54, 64, 54), (x + y) % 6 == 0 ? 20 : 0, 0.2);
            case 12: return Enamel(seed, x, y, (206, 202, 188));
            case 13: return Aged(seed, x, y, ElectricMachineTexel(k, x, y)!.Value, 0.12, 0.95);
            case 15: return Aged(seed, x, y, ElectricMachineTexel(k, x, y)!.Value, 0.04, 0.84, 0.7);
            case 16: return Aged(seed, x, y, ElectricMachineTexel(k, x, y)!.Value, 0.16, 0.82);
            case 17: return Beaten(seed, x, y, IronLook with { Body = (88, 89, 91), Dull = (76, 77, 79) }, Plated(x, y, 2), 0.35);
            case 18: return DuctSleeve(seed, x, y);
            case 19: return Aged(seed, x, y, ElectricLineTexel(k, x, y)!.Value, 0.16, 0.84); // Stoffschirm
            case 21: return Aged(seed, x, y, ElectricMachineTexel(k, x, y)!.Value, 0.1, 1);
            case 23: return Moulded(seed, x, y, Soot, (x & 3) == 0 || (y & 3) == 0 ? -9 : 4);
            case Models.ElLensOff: return Moulded(seed, x, y, (58, 76, 58), ((x + y) & 7) < 2 ? 18 : 0, 0.2);
            case Models.ElPlateOff: return Aged(seed, x, y, ElectricMachineTexel(k, x, y)!.Value, 0.12, 1.05);
            case Models.ElGrille: return Perforated(seed, x, y);
            case Models.ElPaint: return Lacquer(seed, x, y, MachineRust);
            case Models.ElChain: return Beaten(seed, x, y, IronLook with { Crusted = 0.05 });
            default: return null; // Leuchtendes
        }
    }

    /// <summary>Gewebekabel: gewachstes Leinen, über Kreuz geflochten, mit einem umlaufenden Faden in Krapprot.</summary>
    private static Texel ClothCable(int seed, int x, int y)
    {
        int a = (x + y) & 31, b = (x - y) & 31;
        bool over = ((a >> 2) + (b >> 2) & 1) == 0; // welcher der beiden schrägen Fäden obenauf liegt
        int across = over ? a & 3 : b & 3;
        double light = (over ? 4 : -5) + (across is 0 ? -13 : across is 3 ? -6 : 4) + Fbm(seed, x + 0.5, y + 0.5, 8) * 9 + (Hashing.Unit(seed, x, y, 1) - 0.5) * 8;
        return MetalLit((a & 15) < 3 ? (124, 68, 56) : (156, 138, 108), light);
    }

    /// <summary>Wicklung aus lackiertem Kupferdraht, je vier Bildpunkte ein Draht; <paramref name="across"/> zählt quer zu den Drähten.</summary>
    private static Texel Winding(int seed, int across, int along)
    {
        double own = (Hashing.Unit(seed, across >> 2, 0, 3) - 0.5) * 14;
        var c = CopperLook with { Body = (146, 92, 68), Dull = (114, 74, 58), Crusted = 0 };
        return Rolled(seed, along, across, c, own + (across & 3) switch { 0 => -46, 1 => 6, 2 => 14, _ => -6 }, 0.5);
    }

    /// <summary>Durchführung: das Mauerwerk der Ziegelmauer, in der Mitte eine Porzellanhülse mit Schraubring und dunklem Loch (Mitte Pixel 16 | 16).</summary>
    private static Texel DuctSleeve(int seed, int px, int py)
    {
        double dx = px + 0.5 - 16, dy = py + 0.5 - 16, d = System.Math.Sqrt(dx * dx + dy * dy), lit = -(dx + dy);
        if (d < 3.3) return Moulded(seed, px, py, (42, 37, 33), System.Math.Max(0, -lit) * 4, 0);
        if (d < 7.4) return Enamel(seed, px, py, (176, 168, 150), lit * (d < 4.6 ? -3 : 2) + (d is > 4.6 and < 5.4 ? -16 : 0));
        var wall = Drawn(BlockRegistry.TileBrickWall, px, py);
        double shade = d < 8.6 ? lit > 0 ? 0.78 : 0.62 : d < 9.8 && lit < 0 ? 0.82 : 1; // Fuge um die Hülse, ihr Schatten unten rechts
        return Rgb(wall.R * shade, wall.G * shade, wall.B * shade);
    }

    /// <summary>Lochblech: Löcher alle vier Bildpunkte, versetzt; darunter ein heller Grat.</summary>
    private static Texel Perforated(int seed, int px, int py)
    {
        int gx = (px + ((py >> 2) & 1) * 2) & 3, gy = py & 3;
        if (gx is 1 or 2 && gy is 1 or 2) return Moulded(seed, px, py, (48, 45, 42), gy == 1 ? -8 : 4, 0.3);
        return Rolled(seed, px, py, SteelLook with { Body = (128, 129, 130) }, gy == 3 && gx is 1 or 2 ? 9 : gy == 0 ? -7 : 0, 0.4);
    }

    // ---------------- Moderne ----------------

    private static Texel? ModernStyle(int tile, int x, int y)
    {
        int n = tile - BlockRegistry.TileModern0, k = n % Modern.GroupTiles, seed = 23000 + n * 7;
        if (k >= Modern.GroupSurfaces && (ModernGroup)(n / Modern.GroupTiles) != ModernGroup.Furniture) return null; // Symbole entstehen aus den Modellen
        return (ModernGroup)(n / Modern.GroupTiles) switch
        {
            ModernGroup.Glazing => k switch
            {
                Glazing.TileBrass => Rolled(seed, x, y, BrassLook),
                Glazing.TileHinge => Beaten(seed, x, y, IronLook),
                Glazing.TileGold => Rolled(seed, x, y, GoldLook, 0, 0.6),
                Glazing.TileGoldEdge => Rolled(seed, x, y, GoldLook with { Body = (214, 184, 118), Dull = (196, 162, 92) }, 0, 0.6),
                _ => null,
            },
            ModernGroup.Larder => k switch
            {
                Larder.TilePanCopper => Beaten(seed, x, y, CopperLook, 0, 0.7),
                Larder.TilePanBronze => Beaten(seed, x, y, BronzeLook, 0, 0.7),
                Larder.SmokeTiles + Larder.SmokeBronze => Beaten(seed, x, y, BronzeLook, 0, 0.8),
                _ => null,
            },
            ModernGroup.Chips => ChipsStyle(seed, k, x, y),
            ModernGroup.Controls => ControlsStyle(seed, k, x, y),
            ModernGroup.Estate => EstateStyle(seed, k, x, y),
            ModernGroup.Cells => CellsStyle(seed, k, x, y),
            ModernGroup.Harbor => ShoreStyle(seed, k, x, y),
            ModernGroup.Furniture => k switch
            {
                Furniture.TileChrome => Rolled(seed, x, y, TinLook, (y & 7) switch { 0 => 9, 1 => 5, 2 => -5, 3 => -16, 4 => -10, 5 => 0, 6 => 6, _ => 9 }, 0.5),
                Furniture.TileSteel => Rolled(seed, x, y, SteelLook),
                Furniture.TileBrass => Rolled(seed, x, y, BrassLook),
                Furniture.TileCopper => Beaten(seed, x, y, CopperLook, 0, 0.5),
                Furniture.TileBronze => Beaten(seed, x, y, BronzeLook, 0, 0.5),
                Furniture.TileIron => Beaten(seed, x, y, IronLook),
                Furniture.TilePlastic => Moulded(seed, x, y, (64, 61, 58)),
                Furniture.TileMesh => Moulded(seed, x, y, (92, 90, 86), (x & 1) == 0 && (y + (x >> 1 & 1) & 1) == 0 ? -24 : 3),
                _ => null,
            },
            _ => null,
        };
    }

    /// <summary>Elektronik, Umspanner, Solarzelle und der Fertigungsroboter.</summary>
    private static Texel? ChipsStyle(int seed, int k, int x, int y) => k switch
    {
        Models.ChLampOn or Models.ChHot or Models.ChRobotInOn or Models.ChHighOn or Models.ChGlare => null, // leuchtet oder ist Glas
        Models.ChGold => Rolled(seed, x, y, GoldLook, (y & 1) == 0 ? 10 : -20, 0.5),
        Models.ChEpoxy => Moulded(seed, x, y, (62, 60, 58)),
        Models.ChTin => Rolled(seed, x, y, TinLook),
        Models.ChBoardEdge => Rolled(seed, x, y, new((136, 116, 82), (116, 96, 68), (96, 80, 58)), (y & 1) == 0 ? 6 : -9, 0.6),
        Models.ChPad => Rolled(seed, x, y, CopperLook, 6, 0.5),
        Models.ChLampOff => Enamel(seed, x, y, (166, 160, 142)),
        Models.ChCork => Casting(seed, x, y, new((150, 120, 84), (132, 102, 72), (96, 72, 52), 0.05)),
        Models.ChCells => SolarStyle(seed, x, y),
        Models.ChCellsTurned => SolarStyle(seed, y, x),
        Models.ChFrame => Rolled(seed, x, y, ZincLook),
        Models.ChRobot => Enamel(seed, x, y, MachineIvory, Plated(x, y, 1) * 0.5),
        Models.ChRobotStripe => Lacquer(seed, x, y, (66, 104, 106)),
        Models.ChRobotIn => Lacquer(seed, x, y, (76, 77, 78), 0.1, (x & 7) == 0 ? -10 : 0),
        Models.ChTank => Lacquer(seed, x, y, MachineGreen, 0.25, (y & 15) == 0 ? -12 : (y & 15) == 1 ? 6 : 0),
        Models.ChHighOff => Moulded(seed, x, y, (92, 64, 50), ((x + y) & 7) < 2 ? 14 : 0, 0.2),
        Models.ChWound => Rolled(seed, y, x, TinLook, (x & 1) == 0 ? 8 : -20, 0.4),
        // sitzen am Modell: Aufdruck, Leiterbahnen, Raster, Schild
        Models.ChSilicon or Models.ChWafer => Aged(seed, x, y, ChipsTexel(k, x, y)!.Value, 0.1, 0.9, 0.5),
        Models.ChMark or Models.ChChipsItem or Models.ChChipsTable => Aged(seed, x, y, ChipsTexel(k, x, y)!.Value, 0.16, 0.92),
        Models.ChBoardItem or Models.ChBoardTable => Aged(seed, x, y, ChipsTexel(k, x, y)!.Value, 0.16, 0.86),
        Models.ChPlate => Aged(seed, x, y, ChipsTexel(k, x, y)!.Value, 0.24, 0.8),
        Models.ChMat or Models.ChBlob or Models.ChOil => Aged(seed, x, y, ChipsTexel(k, x, y)!.Value, 0.16, 0.9),
        _ => null,
    };

    /// <summary>
    /// Solarzellen: vier Spalten zu 3,5 und vier Reihen zu 3 Pixeln, wie das Modell sie teilt. Dunkler Schiefer mit einem Hauch Blau, jede Zelle aus eigenen
    /// Kristallen, längs zwei matte Bahnen, darüber Staub.
    /// </summary>
    private static Texel SolarStyle(int seed, int px, int py)
    {
        int gx = (px + 5) % 7, gy = (py + 2) % 6; // 0 = Fuge
        double grit = (Hashing.Unit(seed, px, py, 1) - 0.5) * 8;
        if (gx == 0 || gy == 0) return MetalLit((102, 103, 104), grit + (gx == 0 && gy == 0 ? 22 : 0));
        double own = Hashing.Unit(seed, (px + 5) / 7, (py + 2) / 6, 3) * 14 - 7, grain = Hashing.Unit(seed, Cells(seed, px + 0.5, py + 0.5, 4).Id, 0, 4) * 16 - 8;
        var c = Blend((38, 47, 78), (100, 98, 96), 0.02 + System.Math.Max(0, Fbm(seed, px + 0.5, py + 0.5, 16)) * 0.12);
        return MetalLit(c, own + grain + grit + (gx is 2 or 5 ? 11 : 0));
    }

    /// <summary>Steuerkasten, Fühler, Anzeigen und Beregner.</summary>
    private static Texel? ControlsStyle(int seed, int k, int x, int y)
    {
        switch (k)
        {
            case Controls.TileCase: // Hammerschlaglack: kleine Buckel
            {
                var cell = Cells(seed, x + 0.5, y + 0.5, 4);
                return Lacquer(seed, x, y, MachineGreen, 0.1, (cell.D2 - cell.D1) * 4 - 6);
            }
            case Controls.TileRim: return Rolled(seed, x, y, IronLook with { Body = (100, 101, 102) });
            case Controls.TileLampOff: return Moulded(seed, x, y, (54, 70, 56), (x + y) % 5 == 0 ? 18 : 0, 0.2);
            case Controls.TileFlagOff: return Enamel(seed, x, y, (146, 72, 56));  // Schauzeichen: Ziegelrot = aus
            case Controls.TileFlagOn: return Enamel(seed, x, y, (84, 118, 78));   // Moosgrün = an
            case Controls.TileCast: return Lacquer(seed, x, y, MachineBlue, 0.2, (y & 7) == 0 ? 8 : 0, CastLook);
            case Controls.TileHead: return Rolled(seed, x, y, BrassLook, y % 3 == 0 ? -12 : 4, 0.6);
            case Controls.TileNozzle: return Casting(seed, x, y, BronzeLook with { Body = (104, 84, 60), Dull = (82, 68, 52) }, (x & 3) == 0 ? 9 : 0);
            case Controls.TileLampOn: return null;
            case Controls.TilePanel or Controls.TilePhoto or Controls.TileMercury: return Aged(seed, x, y, ControlsTexel(k, x, y)!.Value, 0.12, 0.95);
            case Controls.TileRime: return Aged(seed, x, y, ControlsTexel(k, x, y)!.Value, 0.05, 0.84, 0.7);
            default: return ControlsTexel(k, x, y) is { } old ? Aged(seed, x, y, old, 0.18, 0.82, 0.6) : null; // Skalen, Ziffern, Uhr, Glas
        }
    }

    /// <summary>Ernte-Portal, Klimagerät und Schiene; Erde und Kiste bleiben, wie sie sind.</summary>
    private static Texel? EstateStyle(int seed, int k, int x, int y) => k switch
    {
        Estate.TileRail => Rolled(seed, x, y, SteelLook with { Body = (140, 140, 140), Dull = (112, 106, 100), Crusted = 0.08 }),
        Estate.TilePaint => Lacquer(seed, x, y, MachineOchre, 0.22),
        Estate.TilePaintEnd => (x / 2 + y / 2) % 3 == 0 ? Lacquer(seed, x, y, MachineOchre, 0.1, -10) : Moulded(seed, x, y, (64, 56, 46)),
        Estate.TileSteel => Rolled(seed, x, y, SteelLook),
        Estate.TileHazard => Lacquer(seed, x, y, Wrap(x + y, 8) < 4 ? MachineOchre : (62, 60, 57), 0.25),
        Estate.TileCabinet => Lacquer(seed, x, y, (76, 98, 82), 0.12),
        Estate.TileCabinetDoor => Lacquer(seed, x, y, (94, 114, 96), 0.12),
        Estate.TileLampOff => Moulded(seed, x, y, (70, 82, 66), 0, 0.2),
        Estate.TileLampIdle => Moulded(seed, x, y, (100, 100, 96), 0, 0.2),
        Estate.TileCasing => Enamel(seed, x, y, MachineIvory),
        Estate.TileCasingSide => Rolled(seed, x, y, ZincLook, (Hashing.Unit(seed, Cells(seed, x + 0.5, y + 0.5, 4).Id, 0, 1) - 0.5) * 12, 0.3), // Zinkblumen
        Estate.TileLouver => Enamel(seed, x, y, MachineIvory, (y & 3) switch { 0 => 2, 1 => -10, 2 => -58, _ => -72 }),
        Estate.TileBlade => Rolled(seed, x, y, ZincLook, System.Math.Sin((x + y * 0.6) * System.Math.PI / 8) * 5, 0.7),
        Estate.TileDark => Moulded(seed, x, y, Soot),
        Estate.TileClaw => Beaten(seed, x, y, IronLook with { Body = (104, 105, 107), Dull = (84, 85, 87) }),
        Estate.TileContact => Rolled(seed, x, y, CopperLook with { Crusted = 0.2 }),
        Estate.TileTread => Casting(seed, x, y, CastLook with { Body = (84, 84, 84) }, ((x + y) & 3) == 0 ? 9 : -2),
        Estate.TileScale => Enamel(seed, x, y, (178, 170, 148)),
        _ => null,
    };

    /// <summary>Denkendes Lager und Fertiger: Laufwerk, Regler, Rahmen, Werkzeugköpfe.</summary>
    private static Texel? CellsStyle(int seed, int k, int x, int y)
    {
        switch (k)
        {
            case Models.ClShell: return Lacquer(seed, x, y, MachineGrey, 0.06, Plated(x, y, 1) * 0.6);
            case Models.ClDark: return Lacquer(seed, x, y, (58, 63, 69), 0.06);
            case Models.ClCell: return Moulded(seed, x, y, (62, 98, 102), (x & 3) switch { 0 => -13, 1 => 5, _ => 0 });
            case Models.ClContacts: return (x & 3) is 1 or 2 ? Rolled(seed, y, x, GoldLook, (x & 3) == 1 ? 4 : -8, 0.4) : Moulded(seed, x, y, (62, 70, 58));
            case Models.ClLampOff: return Moulded(seed, x, y, (66, 72, 66), ((x + y) & 7) < 2 ? 14 : 0, 0.2);
            case Models.ClScreenOff: return Moulded(seed, x, y, (54, 57, 56), ((x + y) & 15) < 2 ? 10 : 0, 0.5);
            case Models.ClVent: return Lacquer(seed, x, y, MachineGrey, 0.05, (y & 3) switch { 0 => -66, 1 => -58, 2 => 6, _ => -4 });
            case Models.ClGrid: // Werkplatte mit dem Raster 3 × 3, geritzt bei 3, 6⅓, 9⅔ und 13 Blockpixeln
            {
                bool line = x is 5 or 6 or 25 or 26 || x is 12 or 18 or 19 || y is 5 or 6 or 25 or 26 || y is 12 or 18 or 19;
                return Rolled(seed, x, y, SteelLook, line ? -34 : 0, 0.8);
            }
            case Models.ClHazard: return Lacquer(seed, x, y, ((x + y) & 7) < 4 ? MachineOchre : (62, 60, 57), 0.15);
            case Models.ClRack: return Rolled(seed, x, y, SteelLook, (x & 3) == 0 || (y & 3) == 0 ? -34 : (x & 3) == 1 ? 6 : 0, 0.5);
            case Models.ClHead: return Lacquer(seed, x, y, MachineRust);
            case Models.ClKeys:
            {
                bool key = (x & 3) != 0 && (y & 3) != 0;
                return Moulded(seed, x, y, key ? (164, 161, 152) : (60, 60, 60), key ? (y & 3) == 1 ? 7 : -4 : 0);
            }
            case Models.ClGrip: return Moulded(seed, x, y, (142, 116, 76), (x & 3) is 1 or 2 && (y & 3) is 1 or 2 ? 7 : -9);
            case Models.ClLabel: return Aged(seed, x, y, CellsTexel(k, x, y)!.Value, 0.24, 0.8);
            default: return null; // Leuchtendes
        }
    }

    /// <summary>Ladesäule am Steg.</summary>
    private static Texel? ShoreStyle(int seed, int k, int x, int y) => k switch
    {
        ShorePower.TileCase => Lacquer(seed, x, y, MachineBlue, 0.32),
        ShorePower.TileTrim => Rolled(seed, y, x, ZincLook),
        ShorePower.TileCable => Moulded(seed, x, y, (134, 88, 62), (y & 3) switch { 0 => -26, 1 => 3, 2 => 9, _ => 0 }),
        ShorePower.TileLampFree => Moulded(seed, x, y, (128, 130, 124), (x & 3) is 1 or 2 ? 8 : -8, 0.4),
        ShorePower.TileSocket => Aged(seed, x, y, ShorePostTexel(k, x, y)!.Value, 0.14, 0.92),
        ShorePower.TileFoot => Casting(seed, x, y, CastLook with { Body = (82, 82, 82), Dull = (68, 68, 68), Crusted = 0.05 }),
        _ => null, // Leuchtringe
    };
}

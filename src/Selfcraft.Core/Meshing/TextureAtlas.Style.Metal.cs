using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Vintage-Ton: Metalle, Ambosse, Maschinen aller Epochen (Regeln in TextureAtlas.Style.cs). Hier stehen die Werkstoffe: Jedes Metall hat seine blanke Farbe,
/// eine stumpfe Haut und einen Belag (Rost, Grünspan), damit Kupfer, Bronze, Messing, Eisen und Stahl nebeneinander verschieden bleiben. Die Maschinen der
/// Moderne tragen gedämpften Lack (<see cref="Lacquer"/>); welche Kachel woraus ist, steht in TextureAtlas.Style.Machines.cs.
/// </summary>
public static partial class TextureAtlas
{
    /// <summary>Ein Metall: blank gescheuert, stumpf angelaufen, darauf Rost oder Grünspan; <paramref name="Crusted"/> ist der Anteil des Belags (0–1).</summary>
    private sealed record MetalLook((int R, int G, int B) Body, (int R, int G, int B) Dull, (int R, int G, int B) Crust, double Crusted = 0.1);

    // Kupfer rotbraun, Bronze goldbraun (gelber als ein Holzstiel), Messing heller und gelber; Eisen dunkelgrau, Guss fast schwarz, Stahl hellgrau, Zinn hell und stumpf. Eisen und Stahl
    // sind hier ganz neutral: Die Sonne macht sie im Spiel von selbst wärmer, mit einem braunen Grundton sähen sie aus wie Lehm.
    private static readonly MetalLook
        CopperLook = new((170, 102, 63), (118, 75, 52), (104, 122, 106), 0.12),
        BronzeLook = new((176, 133, 54), (130, 98, 44), (96, 110, 80), 0.1),
        BrassLook = new((192, 164, 90), (166, 140, 80), (112, 104, 74), 0.08),
        IronLook = new((85, 87, 89), (67, 69, 71), (102, 80, 66), 0.02),
        CastLook = new((69, 70, 71), (57, 58, 59), (92, 74, 62), 0.02),
        SteelLook = new((154, 155, 156), (132, 133, 134), (120, 104, 92), 0),
        TinLook = new((172, 173, 170), (148, 149, 146), (126, 124, 118), 0.02),
        ZincLook = new((150, 152, 152), (134, 136, 136), (124, 114, 104), 0),
        GoldLook = new((222, 180, 84), (194, 154, 70), (140, 106, 62), 0.03),
        SilverLook = new((204, 208, 214), (174, 178, 184), (112, 108, 96), 0.03), // Paket Erze
        BlackBronzeLook = new((104, 84, 72), (82, 66, 58), (86, 96, 80), 0.05),
        BismuthBronzeLook = new((164, 148, 118), (134, 120, 100), (122, 100, 106), 0.05),
        MeteorLook = new((112, 116, 130), (88, 90, 102), (120, 86, 66), 0.04),
        RustLook = new((122, 80, 58), (90, 66, 54), (140, 96, 64), 0.3);

    private static MetalLook LookOf(Items.Metal metal) => metal switch
    {
        Items.Metal.Copper => CopperLook,
        Items.Metal.Bronze => BronzeLook,
        Items.Metal.Iron => IronLook,
        Items.Metal.Steel => SteelLook,
        Items.Metal.Tin => TinLook,
        Items.Metal.CastIron => CastLook,
        Items.Metal.Gold => GoldLook,
        Items.Metal.Silver => SilverLook,
        Items.Metal.BlackBronze => BlackBronzeLook,
        Items.Metal.BismuthBronze => BismuthBronzeLook,
        Items.Metal.MeteoricIron => MeteorLook,
        _ => SteelLook,
    };

    // ---------------- Werkstoffe ----------------

    /// <summary>Farbe heller oder dunkler im Verhältnis: Dunkles wird dabei nicht grau.</summary>
    private static Texel MetalLit((int R, int G, int B) c, double light)
    {
        double k = 1 + light / 130;
        return Rgb(c.R * k, c.G * k, c.B * k);
    }

    /// <summary>Blank gescheuert (Schneide, Ambossbahn): dieselbe Farbe, nur heller. An diesen Stellen erkennt man das Metall am besten.</summary>
    private static (int R, int G, int B) Bare(MetalLook m) => ((int)(m.Body.R * 1.2 + 24), (int)(m.Body.G * 1.2 + 24), (int)(m.Body.B * 1.2 + 24));

    /// <summary>Zwei Farben gemischt, <paramref name="t"/> 0 = <paramref name="a"/>, 1 = <paramref name="b"/>.</summary>
    private static (int R, int G, int B) Blend((int R, int G, int B) a, (int R, int G, int B) b, double t)
    {
        t = System.Math.Clamp(t, 0, 1);
        return ((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
    }

    /// <summary>
    /// Feines Korn für alle Werkstoffe dieser Gruppe: kurze Striche längs der Zeile, weiche Flecken von zwei Bildpunkten, einzelne Körner. Liefert nur das Licht
    /// (Streuung etwa ±8); wie stark es wirkt, bestimmt der Werkstoff.
    /// </summary>
    private static double MetalGrain(int seed, int px, int py)
    {
        int run = Wrap(px + (int)(Hashing.Unit(seed, py, 0, 21) * 32), 32) / 3;
        return (Hashing.Unit(seed, px, py, 22) - 0.5) * 16 + (Hashing.Unit(seed, run, py, 23) - 0.5) * 21 + Value(seed + 24, px + 0.5, py + 0.5, 2) * 9;
    }

    /// <summary>
    /// Geschmiedetes oder getriebenes Metall: Hammerschlag neben Hammerschlag, angelaufene Wolken, dunkler Zunder, Belag in kleinen Nestern, kurze Schrammen.
    /// Kein Glanzstreifen: Den macht im Spiel das Licht, und auf einem Block stünde er als schräger Balken.
    /// </summary>
    /// <param name="light">Zuschlag für Kanten, Niete und Fugen, die der Aufrufer darauf setzt.</param>
    /// <param name="dents">Wie tief die Dellen sind (0 = glatt gezogen).</param>
    private static Texel Beaten(int seed, int px, int py, MetalLook m, double light = 0, double dents = 1)
    {
        double x = px + 0.5, y = py + 0.5, wx = x + Value(seed + 10, x, y, 4) * 0.8;
        var (d1, d2, id, cx, cy) = Cells(seed + 11, wx, y, 8);
        double bowl = System.Math.Clamp((d2 - d1) / 2.4, 0, 1), side = wx - cx + (y - cy); // am Grat zwischen zwei Dellen 0, damit keine Schuppen entstehen
        light += dents * (side * 4.6 * bowl + (Hashing.Unit(seed, id, 0, 5) - 0.5) * 24 + (d2 - d1 < 0.9 ? side < 0 ? 20 : -10 : 0)) + MetalGrain(seed, px, py) * 0.5;
        double fleck = Hashing.Unit(seed, px / 2, py, 6), scratch = Hashing.Unit(seed, Wrap(py + px / 4, 32), px / 8, 3);
        if (fleck < 0.025) light -= 22;                                               // Zunder
        if (scratch < 0.03) light += 17; else if (scratch > 0.98) light -= 15;        // Schrammen
        double dull = 0.42 + Fbm(seed + 13, x, y, 16) * 1.5, crust = Fbm(seed + 14, x, y, 8) * 0.8 + (Hashing.Unit(seed, px, py, 4) - 0.5) * 0.5;
        var c = Blend(m.Body, m.Dull, dull);
        double much = (crust - 0.62 + m.Crusted * 1.6) * 3;
        return MetalLit(much > 0 ? Blend(c, m.Crust, System.Math.Min(much, 0.75)) : c, light);
    }

    /// <summary>Gewalztes oder geschliffenes Metall: feine Striche längs (<paramref name="along"/>), matte Wolken, Flecken und Kerben.</summary>
    private static Texel Rolled(int seed, int along, int across, MetalLook m, double light = 0, double strokes = 1)
    {
        double x = along + 0.5, y = across + 0.5;
        int run = Wrap(along + (int)(Hashing.Unit(seed, across, 0, 5) * 32), 32) / 11;
        light += ((Hashing.Unit(seed, across, run, 1) - 0.5) * 18 + (Hashing.Unit(seed, across, 0, 2) - 0.5) * 17) * strokes + MetalGrain(seed, along, across) * 0.75
            + Value(seed + 12, x, y, 16) * 7 + Value(seed + 15, x, y, 8) * 11;           // matter Widerschein, breit und weich
        double nick = Hashing.Unit(seed, along / 2, across, 6);
        if (nick < 0.02) light -= 20; else if (nick > 0.985) light += 14;
        double dull = 0.38 + Fbm(seed + 13, x, y, 8) * 1.1, crust = Fbm(seed + 14, x, y, 8) * 0.8 + (Hashing.Unit(seed, along, across, 4) - 0.5) * 0.5;
        var c = Blend(m.Body, m.Dull, dull);
        double much = (crust - 0.66 + m.Crusted * 1.6) * 3;
        return MetalLit(much > 0 ? Blend(c, m.Crust, System.Math.Min(much, 0.7)) : c, light);
    }

    /// <summary>Guss: narbige Haut wie Orangenschale, mit Sandlöchern und blank gestoßenen Buckeln.</summary>
    private static Texel Casting(int seed, int px, int py, MetalLook m, double light = 0)
    {
        double x = px + 0.5, y = py + 0.5, pit = Hashing.Unit(seed, px, py, 1);
        double h(double a, double b) => Value(seed + 11, a, b, 4) * 0.6 + Value(seed + 15, a, b, 2) * 0.8;
        light += Relief(h, x, y) * 14 + (Hashing.Unit(seed, px, py, 2) - 0.5) * 24 + Fbm(seed + 12, x, y, 16) * 16;
        if (pit < 0.06) light -= 28; else if (pit > 0.96) light += 22;
        double much = (Fbm(seed + 14, x, y, 8) * 0.8 + pit * 0.3 - 0.72 + m.Crusted * 1.6) * 3;
        var c = Blend(m.Body, m.Dull, 0.42 + Fbm(seed + 13, x, y, 16) * 0.9);
        return MetalLit(much > 0 ? Blend(c, m.Crust, System.Math.Min(much, 0.7)) : c, light);
    }

    /// <summary>
    /// Lack auf Blech oder Guss: feine Narbung, leicht ungleich ausgeblichen, einzelne Kratzer; an wenigen Stoßstellen abgeplatzt (dunkler Rand, darunter Metall).
    /// Erst alter Lack (<paramref name="wear"/> über 0,3) blättert mehr und bekommt Rostfahnen.
    /// </summary>
    /// <param name="wear">Wie mitgenommen er ist: 0 neu, 1 alt. Moderne um 0,1, Dampfzeit um 0,35.</param>
    /// <param name="under">Was unter dem Lack liegt.</param>
    private static Texel Lacquer(int seed, int px, int py, (int R, int G, int B) color, double wear = 0.1, double light = 0, MetalLook? under = null)
    {
        double x = px + 0.5, y = py + 0.5, grit = Hashing.Unit(seed, px, py, 1) - 0.5;
        double chalk = Fbm(seed + 12, x, y, 16), chip = Fbm(seed + 13, x, y, 8) + grit * 0.2, bare = 0.86 - wear * 0.34;
        if (chip > bare) return MetalLit(Blend((under ?? IronLook).Dull, (under ?? IronLook).Body, (chip - bare) * 5), grit * 22 + light * 0.6);
        light += grit * 28 + Value(seed + 11, x, y, 2) * 7 + (Hashing.Unit(seed, px, py / 3, 2) - 0.5) * 21 + chalk * (9 + wear * 36);
        if (chip > bare - 0.05) return MetalLit(color, light - 26);                                                     // Rand der Abplatzung
        double run = Hashing.Unit(seed, px, 0, 6), nick = Hashing.Unit(seed, Wrap(py + px / 3, 32), px / 6, 9);
        var c = color;
        if (wear > 0.3 && run < wear * 0.12)                                                                             // Rostfahne: oben kräftig, nach unten vergehend
        {
            int d = Wrap(py - (int)(Hashing.Unit(seed, px, 1, 7) * 32), 32), length = 5 + (int)(Hashing.Unit(seed, px, 2, 8) * 9);
            if (d < length) c = Blend(c, (110, 80, 60), (1 - (double)d / length) * 0.5);
        }
        if (nick < 0.02) light -= 18; else if (nick > 0.985) light += 14;                                           // Kratzer
        return MetalLit(c, light);
    }

    /// <summary>Matter Kunststoff, Harz und Gummi: feines Korn, staubige Wolken, helle Scheuerstellen; keine Abplatzer.</summary>
    private static Texel Moulded(int seed, int px, int py, (int R, int G, int B) color, double light = 0, double dust = 0.25)
    {
        double x = px + 0.5, y = py + 0.5, cloud = Fbm(seed + 12, x, y, 16);
        light += MetalGrain(seed, px, py) * 1.25;
        if (Hashing.Unit(seed, px / 3, py, 3) < 0.03) light += 16;
        return MetalLit(Blend(color, (138, 128, 112), (0.08 + System.Math.Max(0, cloud) * 0.6) * dust), light + cloud * 10);
    }

    /// <summary>
    /// Bleche von acht Blockpixeln: an den Stößen eine Lasche (<paramref name="lap"/> Bildpunkte nach jeder Seite) mit Nieten. Liefert nur das Licht; in beiden
    /// Richtungen gleich, weil die Maschinen in allen vier Richtungen stehen.
    /// </summary>
    private static double Plated(int px, int py, int lap)
    {
        int mx = px & 15, my = py & 15, ex = System.Math.Min(mx, 15 - mx), ey = System.Math.Min(my, 15 - my);
        double light = ex < lap || ey < lap ? 7 : 0;
        if (ex >= lap && ey >= lap)
        {
            if (mx == lap || my == lap) light -= 30;                    // Schatten der Lasche
            else if (mx == 15 - lap || my == 15 - lap) light += 12;
        }
        else if (ex == lap - 1 && ey >= lap || ey == lap - 1 && ex >= lap) light += mx == lap - 1 || my == lap - 1 ? -4 : 14;
        return light + Rivet(ex, ey, mx, my);
    }

    /// <summary>Nietköpfe von zwei Bildpunkten auf den Stoßlinien, alle acht Bildpunkte einer: oben links hell, unten rechts dunkel.</summary>
    private static double Rivet(int ex, int ey, int mx, int my)
    {
        bool upright = ex == 0 && ((my + 1) & 7) < 2, lying = ey == 0 && ((mx + 1) & 7) < 2;
        if (!upright && !lying) return 0;
        int a = (mx + 1) & 7, b = (my + 1) & 7;
        return 44 - (a + b) * 36;
    }

    /// <summary>
    /// Eine ältere Zeichnung, deren Muster an seinem Platz bleiben muss (Skalen, Tafeln, Fenster): dieselbe Form, nur vergilbt, blasser und verstaubt, die
    /// Gegensätze näher beieinander.
    /// </summary>
    /// <param name="blue">Wie viel von einem blauen Stich bleibt: Früher war hier jedes Eisen blau, jetzt nur noch, was es sein soll (Glas, Eis, Wasser).</param>
    private static Texel Aged(int seed, int px, int py, Texel t, double dust = 0.22, double bright = 0.86, double blue = 0.25)
    {
        if (t.A == 0) return t;
        double grey = t.R * 0.299 + t.G * 0.587 + t.B * 0.114, keep = t.B > t.R ? blue : 0.7, x = px + 0.5, y = py + 0.5;
        double much = System.Math.Clamp(dust + Fbm(seed + 12, x, y, 16) * 0.2, 0, 0.6), light = (Hashing.Unit(seed, px, py, 1) - 0.5) * 7 + Value(seed + 11, x, y, 4) * 3;
        double part(double v, double d) { v = (grey + (v - grey) * keep) * bright; return v + (d - v) * much + light; }
        return Rgb(part(t.R, 112), part(t.G, 102), part(t.B, 88)) with { A = t.A };
    }

    // ---------------- Handwerk ----------------

    private static Texel? MetalStyle(int tile, int x, int y)
    {
        if (tile >= BlockRegistry.TileFormMaterial0 && tile < BlockRegistry.TileFormMaterial0 + MaterialFormParts.Count) return IngotStyle(tile - BlockRegistry.TileFormMaterial0, x, y);
        int armor = tile - BlockRegistry.TileFormArmor0;
        if (ArmorFormTiles.MetalOf(armor) is >= 0 and var worn && armor - ArmorFormTiles.MetalAt(worn) == ArmorFormTiles.Plate) return ArmorPlateStyle(Items.ArmorParts.AllMetals[worn], x, y);
        if (armor == ArmorFormTiles.Brass) return Rolled(9300, x, y, BrassLook);
        if (tile >= BlockRegistry.TileModern0) return ModernStyle(tile, x, y);
        if (tile >= BlockRegistry.TileGate0) return GateStyle(tile - BlockRegistry.TileGate0, x, y);
        if (tile >= BlockRegistry.TileElectric0) return ElectricStyle(tile - BlockRegistry.TileElectric0, x, y);
        switch (tile)
        {
            // Ambosse: oben blank gehämmert, an den Seiten narbig und angelaufen
            case BlockRegistry.TileAnvilTop: return AnvilFace(1900, x, y, IronLook);
            case BlockRegistry.TileAnvilSide: return Beaten(1910, x, y, IronLook with { Body = (74, 75, 76), Dull = (59, 60, 61) });
            case BlockRegistry.TileCopperAnvilTop: return AnvilFace(4800, x, y, CopperLook);
            case BlockRegistry.TileCopperAnvilTop + 1: return Beaten(4810, x, y, CopperLook);
            case BlockRegistry.TileBronzeAnvilTop: return AnvilFace(4830, x, y, BronzeLook);
            case BlockRegistry.TileBronzeAnvilTop + 1: return Beaten(4840, x, y, BronzeLook);
            case BlockRegistry.TileIronDoor: return IronDoorStyle(x, y);
            case BlockRegistry.TileWaterPipe: return Beaten(2260, x, y, CopperLook);

            // Grundkacheln der Maschinen: Man sieht sie nur als Splitter beim Abbauen, die Körper tragen ihre eigenen Werkstoffe
            case BlockRegistry.TileSteamTop or BlockRegistry.TileSteamSide or BlockRegistry.TileSteamLit:
                return Lacquer(tile * 10, x, y, (80, 100, 82), tile == BlockRegistry.TileSteamLit ? 0.5 : 0.35, Plated(x, y, tile == BlockRegistry.TileSteamTop ? 2 : 3));
            case BlockRegistry.TilePumpTop or BlockRegistry.TilePumpSide: return Casting(tile * 10, x, y, CastLook with { Body = (76, 76, 75) });
            case BlockRegistry.TileIrrigator: return Rolled(tile * 10, x, y, BrassLook);
            case BlockRegistry.TileIrrigatorWet: return Rolled(tile * 10, x, y, BrassLook, -15);
            case BlockRegistry.TileWireTop or BlockRegistry.TileWireSide: return Beaten(tile * 10, x, y, IronLook);
            case >= BlockRegistry.TileGrabber0 and <= BlockRegistry.TileGrabberSide: return Beaten(tile * 10, x, y, IronLook, 0, 0.8);

            // Werkzeugflächen und Schneiden: dieselben Metalle, blanker
            case >= BlockRegistry.TileToolMetal0 and < BlockRegistry.TileToolMetal0 + 4:
                return ToolFace(LookOf((Items.ToolMaterials.All[tile - BlockRegistry.TileToolMetal0]).Metal), x, y, edge: false);
            case >= BlockRegistry.TileToolEdge0 + 2 and < BlockRegistry.TileToolEdge0 + 6:
                return ToolFace(LookOf((Items.ToolMaterials.All[tile - BlockRegistry.TileToolEdge0 - 2]).Metal), x, y, edge: true);

            // Beschläge der Truhen, Lager und Kraftteile
            case BlockRegistry.TileStoreIron: return Strap(1020, x, y);
            case BlockRegistry.TileBrass: return Rolled(1022, x, y, BrassLook);
            case BlockRegistry.TilePortMouth: return PortMouthStyle(x, y);
            case BlockRegistry.TileCupboard0 + 3: return Aged(1032, x, y, CupboardFront(4, x, y), 0.16, 0.84);
            case BlockRegistry.TileTerminal4: return Aged(241, x, y, StockBoard(4, x, y), 0.2, 0.84);
            case BlockRegistry.TileTerminal4Top: return Lacquer(242, x, y, (108, 112, 114), 0.15, Plated(x, y, 2));
            case BlockRegistry.TileStoragePort: return PortCrateStyle(x, y);
            case BlockRegistry.TileRotorIron: return Beaten(3510, x, y, IronLook);
            case BlockRegistry.TileRotorWrought: return Wrought(1051, x, y);
            case BlockRegistry.TileHandIron: return Beaten(1095, x, y, IronLook);
            case BlockRegistry.TileHandCast: return Casting(1096, x, y, CastLook);
            case BlockRegistry.TileProcSteel: return SawBlade(x, y);
            case BlockRegistry.TileTransIron: return Beaten(1112, x, y, IronLook, dents: 0.7);
            case BlockRegistry.TileTransBrass: return Rolled(1113, x, y, BrassLook);

            // Öfen und Herde
            case BlockRegistry.TileOvIron: return Beaten(1060, x, y, IronLook);
            case BlockRegistry.TileOvPlate: return Casting(1061, x, y, CastLook);
            case BlockRegistry.TileOvCopper: return Beaten(1066, x, y, CopperLook);
            case BlockRegistry.TileOvCopperDark: return Beaten(1067, x, y, CopperLook with { Body = (122, 82, 64), Dull = (94, 66, 54) });
            case BlockRegistry.TileFireBrickFace: // Schamotte: Futter des Elektroofens und der einzelne Ziegel
                return Casting(3720, x, y, new((156, 134, 106), (134, 112, 88), (112, 86, 66), 0.06));
            case BlockRegistry.TileStove0 + 1: return Casting(1197, x, y, BronzeLook);
            case BlockRegistry.TileStove0 + 4: return Rolled(1200, x, y, SteelLook with { Body = (110, 111, 112), Dull = (94, 95, 96) });
            case BlockRegistry.TileStove0 + 7: return Beaten(1203, x, y, IronLook);
            case BlockRegistry.TileStove0 + 8: return Casting(1204, x, y, CastLook);
            case BlockRegistry.TileStove0 + 9: return Rolled(1205, x, y, BrassLook);
            case BlockRegistry.TileStove0 + 10: return Rolled(1206, x, y, SteelLook);
            case BlockRegistry.TileStove0 + 11: return Enamel(1207, x, y, (194, 187, 168));
            case BlockRegistry.TileStove0 + 12: return Rolled(1208, x, y, CastLook with { Body = (98, 98, 98), Dull = (72, 72, 72) });
            case BlockRegistry.TileStove0 + 13: return Board(1209, y, x, (108, 82, 60), 8, false);
            case BlockRegistry.TileStove0 + 14: return Beaten(1210, x, y, BronzeLook with { Body = (112, 92, 64), Dull = (82, 70, 52) });
            case BlockRegistry.TileStove0 + 15: return Lacquer(1211, x, y, (134, 66, 54), 0.3);

            // Fackelhalter
            case World.TorchHolders.TileTin: return Rolled(1226, x, y, TinLook);
            case World.TorchHolders.TileRust: return Beaten(1227, x, y, RustLook);
            case World.TorchHolders.TileCopper: return Beaten(1228, x, y, CopperLook, dents: 0.6);
            case World.TorchHolders.TileBronze: return Beaten(1229, x, y, BronzeLook, dents: 0.6);
            case World.TorchHolders.TileIron: return Beaten(1230, x, y, IronLook with { Body = (104, 104, 103), Dull = (82, 82, 82) });
        }
        return tile >= BlockRegistry.TileSteam0 && tile < BlockRegistry.TileSteamIcon0 ? SteamStyle(tile, x, y) : null;
    }

    /// <summary>
    /// Ambossbahn: eben geschliffen und vom Schmieden blank, in der Mitte heller poliert, längs feine Schleifzüge, einige Schrammen und Hammermale;
    /// anders als der gehämmerte Körper ohne Dellen.
    /// </summary>
    private static Texel AnvilFace(int seed, int px, int py, MetalLook m)
    {
        var c = Blend(m.Body, Bare(m), 0.45);
        double x = px + 0.5, y = py + 0.5;
        double light = MetalGrain(seed, px, py) * 0.28 + Fbm(seed + 3, x, y, 16) * 9;
        light += (Hashing.Unit(seed, py, px / 11, 31) - 0.5) * 11;                                      // Schleifzüge
        light += System.Math.Max(0, 1 - ((x - 14) * (x - 14) / 110 + (y - 16) * (y - 16) / 36)) * 12; // Glanz, wo am meisten geschlagen wird
        if (Hashing.Unit(seed, (px + py * 3) / 6, py, 32) < 0.03) light += 20;                         // Schrammen
        double ding = Hashing.Unit(seed, px / 2, py / 2, 33);
        if (ding < 0.02) light += py % 2 == 0 ? -20 : 10;                                               // Hammermale: oben Schatten, unten Kante
        if (Fbm(seed + 5, x, y, 8) * 1.5 - 0.75 + m.Crusted * 2 > 0) c = Blend(c, m.Crust, 0.25);        // wenig Belag
        return MetalLit(c, light);
    }

    /// <summary>
    /// Die Ambosse der Inhaltspakete: 0 Bahn, 1 Körper, 2 Bild des Gegenstands (Seitenansicht). Geschmiedete aus Eisenmetall sind am Körper dunkler als
    /// die Bahn, wie der Eisenamboss; gegossene haben eine Farbe.
    /// </summary>
    internal static Texel AnvilPart(Items.Metal metal, int part, int x, int y)
    {
        var look = LookOf(metal);
        int seed = 4900 + (int)metal * 20;
        if (part == 0) return AnvilFace(seed, x, y, look);
        bool forged = metal is Items.Metal.MeteoricIron or Items.Metal.Steel;
        var body = forged ? look with { Body = Blend(look.Body, (30, 30, 32), 0.2), Dull = Blend(look.Dull, (30, 30, 32), 0.2) } : look;
        if (part == 1) return Beaten(seed + 10, x, y, body);
        if (!AnvilSilhouette(x / 2, y / 2)) return default;
        return y / 2 == 4 ? AnvilFace(seed, x, y, look) : Beaten(seed + 10, x, y, body, x / 2 is 2 or 12 ? -12 : -4);
    }

    /// <summary>Werkzeugfläche oder Schneide: gescheuertes Metall; die Schneide ist frisch geschliffen, mit Schliff quer und einzelnen Scharten.</summary>
    private static Texel ToolFace(MetalLook m, int px, int py, bool edge)
    {
        var bare = Bare(m);
        var worn = m with { Body = Blend(m.Body, bare, edge ? 0.9 : 0.2), Dull = edge ? Blend(m.Body, bare, 0.4) : Blend(m.Dull, m.Body, 0.35), Crusted = edge ? 0 : m.Crusted * 0.5 };
        int seed = 7590 + m.Body.R + (edge ? 400 : 0);
        return edge ? Rolled(seed, py, px, worn, Hashing.Unit(seed, px, py / 2, 9) < 0.03 ? -16 : 0, 0.8) : Beaten(seed, px, py, worn, 0, m == SteelLook ? 0.6 : 0.8);
    }

    /// <summary>Platten der Rüstung als Gegenstand: getriebenes Blech, flacher gehämmert als ein Amboss und mit dem hellen Ton, den auch die getragene Rüstung hat.</summary>
    private static Texel ArmorPlateStyle(Items.Metal metal, int x, int y)
    {
        var c = MetalColor(metal);
        var look = LookOf(metal);
        return Beaten(9200 + (int)metal * 10, x, y, look with { Body = c, Dull = Blend(c, look.Dull, 0.5), Crusted = look.Crusted * 0.5 }, 0, 0.6);
    }

    /// <summary>Metalle, die nur als Rohstoff vorkommen (Zinn, Roheisen, Blasenstahl, Gusseisen, Gold, Kupferdraht).</summary>
    private static Texel? IngotStyle(int part, int x, int y) => part switch
    {
        MaterialFormParts.TinSurface => ToolFace(TinLook, x, y, edge: false),
        MaterialFormParts.TinEdge => ToolFace(TinLook, x, y, edge: true),
        MaterialFormParts.PigIron => Casting(9101, x, y, CastLook with { Body = (90, 87, 84), Dull = (70, 68, 67), Crusted = 0.12 }),
        MaterialFormParts.Blister => Casting(9111, x, y, SteelLook with { Body = (126, 125, 124), Dull = (90, 85, 81) }, Value(9112, x + 0.5, y + 0.5, 4) > 0.45 ? 20 : 0),
        MaterialFormParts.CastIron => Casting(9121, x, y, CastLook with { Body = (84, 84, 83) }),
        MaterialFormParts.Gold => Beaten(9131, x, y, GoldLook, 0, 0.7),
        MaterialFormParts.WireCopper => Rolled(9151, x, y, CopperLook, ((x + y * 2) % 6) switch { 0 => 18, 1 => 9, 4 => -36, _ => -2 }, 0.4),
        _ => null,
    };

    /// <summary>Eisentür: zwei Platten in einem Rahmen, quer darüber zwei breite Bänder mit Nieten; unter den Nieten der Bänder ein Hauch Rost.</summary>
    private static Texel IronDoorStyle(int px, int py)
    {
        int ex = System.Math.Min(px, 31 - px), band = py >= 16 ? py - 21 : py - 5;
        bool frame = ex < 3, strap = band is >= 0 and < 6;
        double light = 0;
        if (strap) light += band == 0 ? 46 : band == 5 ? -8 : 24;                        // liegt auf Rahmen und Platten
        else if (band == 6) light -= 30;                                                 // Schatten unter dem Band
        else if (frame) light += ex == 2 ? (px < 16 ? -34 : 26) : ex == 0 ? (px < 16 ? 26 : -14) : 14;
        else if (px == 15) light -= 26; else if (px == 16) light += 16;                   // Stoß der beiden Platten
        // Niete: zwei Bildpunkte, oben links hell, unten rechts dunkel, darunter ihr Schatten
        int rx = (px + 1) & 7, ry = strap ? band - 2 : ((py + 1) & 15) - 1;
        bool stud = rx < 2 && (strap || ex < 2);
        if (stud && ry is 0 or 1) light = 104 - (rx + ry) * 38;
        else if (stud && ry == 2) light -= 40;
        double rust = stud && band is > 5 and < 11 ? (11 - band) * 0.09 : 0;
        var look = IronLook with { Body = (98, 101, 104), Dull = (84, 86, 89) };
        if (rust > 0) look = look with { Body = Blend(look.Body, look.Crust, rust), Dull = Blend(look.Dull, look.Crust, rust) };
        return Beaten(1940, px, py, look, light, 0.35);
    }

    /// <summary>Truhenband: längs geschmiedetes Eisen, an den Bandkanten (Spalten der Modelle) Niete.</summary>
    private static Texel Strap(int seed, int px, int py)
    {
        double light = 0;
        if (px is 3 or 8 or 24 or 28) light = (py & 7) switch { 3 => 38, 4 => -36, _ => 0 };
        return Beaten(seed, px, py, IronLook, light, 0.7);
    }

    /// <summary>Radeisen und Leitern: geschmiedet, in der Mitte der Beschläge (Spalte 0) alle acht Bildpunkte ein Niet.</summary>
    private static Texel Wrought(int seed, int px, int py)
    {
        double light = (px & 7) is 0 or 7 ? (py & 7) switch { 2 => 38, 3 => 16, 4 => -34, _ => 0 } : 0;
        return Beaten(seed, px, py, IronLook, light);
    }

    /// <summary>Sägeblatt: Schliff im Kreis um die Nabe (Pixel 30 | 28), Nabenloch, Bund, Rille und blanke Fase am Rand.</summary>
    private static Texel SawBlade(int px, int py)
    {
        double dx = px + 0.5 - 30, dy = py + 0.5 - 28;
        dx -= 32 * System.Math.Round(dx / 32);
        dy -= 32 * System.Math.Round(dy / 32);
        double r = System.Math.Sqrt(dx * dx + dy * dy), light = System.Math.Sin(r * 2.1) * 12 + (r < 2.4 ? -34 : r < 3.4 ? 12 : r > 8.6 ? 9 : r is > 6.2 and < 6.9 ? -10 : 0);
        return Rolled(1102, px, py, SteelLook, light, 0.35);
    }

    /// <summary>Öffnung des Lagerzugangs: Eisenplatte mit vier Schrauben, Messingwulst, dunkles Loch in der Mitte.</summary>
    private static Texel PortMouthStyle(int px, int py)
    {
        double dx = px + 0.5 - 16, dy = py + 0.5 - 16, r = System.Math.Sqrt(dx * dx + dy * dy);
        if (r < 3.6) return Moulded(1028, px, py, (38, 32, 28), dy > 0 ? r * 3 : 0, 0);
        if (r < 5.4) return Rolled(1028, px, py, BrassLook, -(dx + dy) * 4.5, 0.4);
        return Beaten(1028, px, py, IronLook, px is 11 or 20 && py is 11 or 20 ? 22 : r < 6.4 ? -14 : 0);
    }

    /// <summary>
    /// Kiste des Lagerzugangs: Bretter mit gemalten Zeichen wie an den Annahme- und Ausgabekisten. Oben das moosgrüne Brett (hier hinein), unten zwei krapprote
    /// Streifen (hier heraus); die Farbe ist abgegriffen.
    /// </summary>
    private static Texel PortCrateStyle(int px, int py)
    {
        var wood = Board(243, px, py + 4, (124, 92, 62), 6, false);
        bool into = py is >= 3 and <= 7, off = py is 21 or 22 or 24 or 25;
        double worn = Fbm(2431, px + 0.5, py + 0.5, 8) + (Hashing.Unit(2432, px, py, 1) - 0.5) * 0.9;
        if (!into && !off || worn > 0.42) return wood;
        var (r, g, b) = into ? (86, 104, 62) : (142, 62, 46);
        double k = 0.72 + (wood.R + wood.G + wood.B) / 278.0 * 0.28; // Brett scheint durch
        return Rgb(r * k + (wood.R - r) * 0.2, g * k + (wood.G - g) * 0.2, b * k + (wood.B - b) * 0.2);
    }

    /// <summary>Email: gebrochenes Weiß, glatt mit feiner Narbung, wenigen Haarrissen und selten einem Abplatzer.</summary>
    private static Texel Enamel(int seed, int px, int py, (int R, int G, int B) color, double light = 0)
    {
        double x = px + 0.5, y = py + 0.5, grit = Hashing.Unit(seed, px, py, 1) - 0.5, chip = Fbm(seed + 13, x, y, 8) + grit * 0.12;
        if (chip > 0.84) return MetalLit((88, 84, 80), grit * 14);
        var cell = Cells(seed, x, y, 16);
        light += grit * 17 + Value(seed + 11, x, y, 2) * 3 + Fbm(seed + 12, x, y, 16) * 6 - (cell.D2 - cell.D1 < 0.25 ? 7 : 0) - (chip > 0.79 ? 16 : 0);
        return MetalLit(color, light);
    }

    // ---------------- Dampf ----------------

    private static Texel? SteamStyle(int tile, int x, int y)
    {
        switch (tile)
        {
            case BlockRegistry.TileSteamPlate: return Lacquer(1120, x, y, (80, 100, 82), 0.35, Plated(x, y, 3));
            case BlockRegistry.TileSteamBrass: return Rolled(1121, x, y, BrassLook, 0, 0.8);
            case BlockRegistry.TileSteamCast: return Casting(1122, x, y, CastLook with { Body = (76, 76, 76), Dull = (62, 62, 62) });
            case BlockRegistry.TileSteamSoot: return Casting(1123, x, y, new((66, 63, 61), (50, 48, 47), (92, 70, 58), 0.08));
            case BlockRegistry.TileSteamGasket: return Moulded(1125, x, y, (58, 55, 52), ((x + y) & 3) switch { 0 => 9, 2 => -9, _ => 0 });
            case BlockRegistry.TileSteamLeather:
            {
                // Balgleder: Falten alle vier Bildpunkte, darin Stiche
                double fold = (y & 3) switch { 0 => -24, 1 => 3, 2 => 11, _ => -3 };
                return MetalLit(Blend((110, 80, 60), (88, 66, 52), 0.5 + Fbm(1126, x + 0.5, y + 0.5, 8)), fold + (Hashing.Unit(1127, x, y, 1) - 0.5) * 12 + ((y & 3) == 0 && (x & 3) < 2 ? -8 : 0));
            }
            case BlockRegistry.TileSteamDial: return Enamel(1127, x, y, (194, 187, 166));
            case BlockRegistry.TileSteamBrassWet:
            {
                // nasses Messing: dunkler, mit einzelnen Tropfen
                double drop = Hashing.Unit(1130, x, y, 5);
                return drop < 0.035 ? Rgb(150, 160, 162) : Rolled(1121, x, y, BrassLook, drop < 0.08 ? -24 : -15, 0.8);
            }
            case BlockRegistry.TileSteamFlange:
            {
                // Eisenplatte mit vier Schraubenköpfen; von den flachen Seiten sieht man nur die Mitte (Pixel 10 bis 21)
                double dx = System.Math.Abs(x - 15.5) - 3, dy = System.Math.Abs(y - 15.5) - 3, d = System.Math.Sqrt(dx * dx + dy * dy), light = 0;
                int edge = System.Math.Max(System.Math.Abs(2 * x - 31), System.Math.Abs(2 * y - 31)); // 11 = Rand der Platte, 13 = Fuge darum
                if (edge == 13) light = -16; else if (edge == 11) light = 8;
                if (d < 1.5) light = 16 - (x - (x < 16 ? 13 : 19) + y - (y < 16 ? 13 : 19)) * 8; else if (d < 2.3) light = -12;
                return Beaten(1124, x, y, IronLook, light, 0.6);
            }
            case BlockRegistry.TileSteamRose:
            case BlockRegistry.TileSteamRoseWet:
                return Aged(1128, x, y, SteamRose(1128, x, y, Hashing.Unit(1128, x, y, 1) * 2 - 1, tile == BlockRegistry.TileSteamRoseWet), 0.16, 0.86, 0.6);
            default: return null;
        }
    }
}

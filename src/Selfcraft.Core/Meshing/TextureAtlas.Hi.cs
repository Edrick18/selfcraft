using Selfcraft.Core.Gen;
using Selfcraft.Core.Content;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Grafik-Plan, Teil 5: Die Texturen sind 32 × 32 groß. Die Gelände-Kacheln (Gestein, Erde, Gras, Sand, Kies, Ton, Eichenholz und -laub)
/// sind dafür neu gezeichnet: nahtlos, mit einem Höhenbild, das von links oben beleuchtet wird, damit Körner, Klumpen, Halme und Rinde
/// Tiefe bekommen. Sie haben je zwei weitere Abwandlungen (<see cref="VariantTile"/>), und der Flächenbau dreht und spiegelt sie je Block
/// (<see cref="Orientation"/>), damit keine Kachelmuster entstehen. Alle übrigen Kacheln zeigen ihre Zeichnung im 16er-Raster
/// (<see cref="Pixel"/>) verdoppelt; das 16er-Raster bleibt Grundlage für die Formen der Gegenstände.
/// </summary>
public static partial class TextureAtlas
{
    /// <summary>Raster der Grundzeichnung (<see cref="Pixel"/>, Formen der Gegenstände): 16 × 16.</summary>
    public const int GridSize = 16;

    /// <summary>Kacheln mit zwei weiteren Abwandlungen; deren Kennungen liegen ab <see cref="BlockRegistry.TileVariant0"/> je zwei hintereinander.</summary>
    public static readonly int[] VariedTiles =
    [
        BlockRegistry.TileStone, BlockRegistry.TileGranite, BlockRegistry.TileSandstone, BlockRegistry.TileSlate, BlockRegistry.TileBasalt,
        BlockRegistry.TileDirt, BlockRegistry.TileGrassTop, BlockRegistry.TileSand, BlockRegistry.TileGravel, BlockRegistry.TileClay,
        BlockRegistry.TileRedClay, BlockRegistry.TileSoil0, BlockRegistry.TileSoil0 + 3, BlockRegistry.TileSoil0 + 6, BlockRegistry.TileSoil0 + 9,
    ];

    /// <summary>Kachel der Abwandlung 0 (das Grundbild), 1 oder 2; Kacheln ohne Abwandlungen bleiben.</summary>
    public static int VariantTile(int tile, int variant)
    {
        if (variant == 0) return tile;
        // Teil 42: Moos und verwitterter Fels haben je Gestein BlockRegistry.MossVariants Abwandlungen, 6 Kacheln auseinander
        if (tile >= BlockRegistry.TileMossSide0 && tile < BlockRegistry.TileToolWood && MossVariantOf(tile) == 0)
            return tile + System.Math.Min(variant, BlockRegistry.MossVariants - 1) * 6;
        if (World.Glazing.IsVeinTile(tile)) return World.Glazing.VeinVariant(tile, variant); // Moderne: Quarzgang
        if (World.Larder.IsRockSaltTile(tile)) return World.Larder.RockSaltVariant(variant); // Vorrat: Steinsalz
        if (StoneWalls.Variant(tile, variant) is { } wall) return wall; // Paket Masonry: Mauern je Gestein
        if (MoreBlocks.Variant(tile, variant) is { } more) return more; // weitere Baustoffe
        if (World.Masonry.Variant(tile, variant) is { } dressed) return dressed; // Baustoffe: Quader, polierter Stein
        if (World.Rocks.Variant(tile, variant) is { } rock) return rock; // Gestein: die neuen, roh und bearbeitet
        if (World.Earthen.Variant(tile, variant) is { } earth) return earth; // Bauen mit Erde
        int i = System.Array.IndexOf(VariedTiles, tile);
        return i < 0 ? tile : BlockRegistry.TileVariant0 + i * 2 + variant - 1;
    }

    private static int MossVariantOf(int tile) => (tile - BlockRegistry.TileMossSide0) % (6 * BlockRegistry.MossVariants) / 6;

    /// <summary>Grundbild einer Abwandlung.</summary>
    public static int BaseTile(int tile)
    {
        if (WallPanels.IsPart(tile)) return WallPanels.Owner(tile).Tile;
        if (tile >= BlockRegistry.TileMossSide0 && tile < BlockRegistry.TileToolWood) return tile - MossVariantOf(tile) * 6; // Teil 42
        return tile >= BlockRegistry.TileVariant0 && tile < BlockRegistry.TileVariantEnd ? VariedTiles[(tile - BlockRegistry.TileVariant0) / 2] : tile;
    }

    private static int VariantOf(int tile) =>
        tile >= BlockRegistry.TileMossSide0 && tile < BlockRegistry.TileToolWood ? MossVariantOf(tile)
        : tile >= BlockRegistry.TileVariant0 && tile < BlockRegistry.TileVariantEnd ? (tile - BlockRegistry.TileVariant0) % 2 + 1 : 0;

    /// <summary>Wie der Flächenbau die Kachel je Block wenden darf: 0 gar nicht, 1 nur waagerecht spiegeln, 2 drehen und spiegeln, 3 geschichtet (Abwandlung und Kopfstand nach der Höhe, damit Bänder von Block zu Block durchlaufen), 4 nur abwandeln (Mauerwerk mit Fugen), 5 nur drehen und abwandeln (Fels: gespiegelte Nachbarn ergäben Klecksbilder wie ein gefaltetes Blatt).</summary>
    public static int Orientation(int tile)
    {
        tile = BaseTile(tile);
        if (RockTurns(tile) is { } rock) return rock; // Gestein, Erze und Gänge
        if (Meadow.Turns(tile) is { } litter) return litter; // Streu des Waldbodens
        if (System.Array.IndexOf(VariedTiles, tile) >= 0) return 2;
        if (World.Larder.RockSaltTurns(tile) is { } turns) return turns; // Vorrat: Steinsalz
        if (StoneWalls.Turns(tile) is { } set) return set; // Paket Masonry
        if (AlsoTurned.Value.TryGetValue(tile, out int also)) return also; // Hirnholz, frischer Beton, einzelne Böden (TextureAtlas.Panels.cs)
        if (MoreBlocks.Turns(tile) is { } more) return more; // weitere Baustoffe
        if (World.Masonry.Turns(tile) is { } laid) return laid; // Baustoffe
        if (World.Rocks.Turns(tile) is { } bedded) return bedded; // Gestein: die neuen
        if (World.Earthen.Turns(tile) is { } rammed) return rammed; // Bauen mit Erde
        if (World.Waterlife.Turns(tile) is { } reef) return reef; // Korallenfels und Schlotgestein
        if (tile >= BlockRegistry.TileClimate0 && tile < BlockRegistry.TileClimate0 + BlockRegistry.ClimateTiles) return ClimateOrientation(tile - BlockRegistry.TileClimate0);
        if (Peat.IsTile(tile)) return PeatOrientation(tile - BlockRegistry.TilePeat0);
        if (tile >= BlockRegistry.TileStain0 && tile < BlockRegistry.TileStain0 + 6) return 2; // Teil 33
        if (tile >= BlockRegistry.TileMossTop0 && tile < BlockRegistry.TileWeathered0 + 6) return 2; // Teil 42
        if (tile >= BlockRegistry.TileMossSide0 && tile < BlockRegistry.TileMossSide0 + 6) return 1;
        if (tile is BlockRegistry.TileGrassSide or BlockRegistry.TileLogSide or BlockRegistry.TileGrassBank || IsGrassSide(tile)) return 1;
        if (Woods.Value.TryGetValue(tile, out var wood)) return wood.Kind is WoodKind.Bark or WoodKind.BirchBark ? 1 : wood.Kind == WoodKind.Planks ? 0 : 2; // Teil 6
        return 0;
    }

    private static bool IsGrassSide(int tile) =>
        tile == BlockRegistry.TileGrassSide
        || (tile >= BlockRegistry.TileSoil0 && tile < BlockRegistry.TileSoil0 + 12 && (tile - BlockRegistry.TileSoil0) % 3 == 1);

    /// <summary>Die Kachel, wie sie gezeichnet ist, ohne den gemeinsamen Ton (<see cref="PixelHi"/>).</summary>
    private static (byte R, byte G, byte B, byte A) Drawn(int tile, int x, int y)
    {
        if (WallPanels.IsPart(tile)) return PanelTexel(tile, x, y); // große Bilder für Wände und Böden (TextureAtlas.Panels.cs)
        int b = BaseTile(tile);
        if (World.WoodVariants.Source(b) is var (oak, wood)) return InWood(Drawn(oak, x, y), wood, x, y, GrainOf(oak)); // Möbel in anderen Hölzern
        if (World.BigGates.IsIconTile(b)) return ModelIconPixel(b, x, y); // Symbole der großen Holztore
        if (ContentPacks.Texel(b, x, y) is { } own) return own; // Inhaltspakete
        if (FurnishPack.OwnTexel(b, x, y) is { } furnish) return furnish; // Möbel und Metall
        if (HomePack.OwnTexel(b, x, y) is { } home) return home; // Textilien und Einrichtung
        if (HandcraftTexel(b, x, y) is { } hand) return hand; // Bauen und Handwerk
        if (HousePack.OwnTexel(b, x, y) is { } house) return house; // Küche, Bad, Wohnen
        if (GardenPack.OwnTexel(b, x, y) is { } garden) return garden; // Beton und Garten
        if (EpochTexel(b, x, y) is { } late) return late; // späte Epochen (Content/Epochs)
        if (LateTexel(b, x, y) is { } second) return second; // zweite Ausführungen (Content/Late)
        if (VariantTexel(b, x, y) is { } variant) return variant; // weitere Ausführungen (Content/Variants)
        if (SteelTexel(b, x, y) is { } steel) return steel; // Puddelofen, Konverter (Content/Steel)
        if (GlassworksTexel(b, x, y) is { } glass) return glass; // Glas, Marmor, Schlicker (Content/Kiln)
        if (HearthTexel(b, x, y) is { } hearth) return hearth; // Parkett (Content/Hearth)
        if (TurfEdges.IsTile(b)) return TurfEdge(b - BlockRegistry.TileTurf0, x, y); // Rand der Wiese (TextureAtlas.Turf.cs)
        if (LeisureTexel(b, x, y) is { } leisure) return leisure; // Springbrunnen, Feuerwerk, Schnee (Content/Leisure)
        if (MoreTexel(b, x, y) is { } more) return more; // weitere Baustoffe (TextureAtlas.More.cs)
        if (BuildBlockTexel(b, x, y) is { } build) return build; // Baublöcke (TextureAtlas.BuildBlocks.cs)
        if (NatureTexel(b, x, y) is { } natural) return natural; // Natur (TextureAtlas.Nature.cs)
        if (WareTexel(b, x, y) is { } ware) return ware; // Bretterdächer, farbige Keramik, Laternen (TextureAtlas.Wares.cs)
        if (OverlayTexel(b, x, y) is { } over) return over; // Auflagen auf Blockflächen (TextureAtlas.Overlays.cs)
        if (WoolTexel(b, x, y) is { } wool) return wool; // Wolle und Tuch (Content/Wool)
        if (DeadWoodTexel(b, x, y) is { } dead) return dead; // abgestorbene Bäume (TextureAtlas.DeadWood.cs)
        if (MeadowTexel(b, x, y) is { } meadow) return meadow; // Kräuter, Waldboden (TextureAtlas.Meadow.cs)
        if (FindTexel(b, x, y) is { } find) return find; // weiterer Zierat (TextureAtlas.ClutterFinds.cs)
        if (Styled(b, x, y) is { } styled) return styled; // Vintage-Ton: neu gezeichnete Blöcke (TextureAtlas.Style.cs)
        if (ArmorTexel(b, x, y) is { } armor) return armor; // Rüstungs-Baukasten (TextureAtlas.ArmorParts.cs)
        if (HealingTexel(b, x, y) is { } healing) return healing; // Heilmittel (TextureAtlas.Healing*.cs), ganz hinten
        if (RuinChestTexel(b, x, y) is { } ruinChest) return ruinChest; // Alte Truhen (TextureAtlas.RuinChests.cs), ganz hinten
        if (TorchTexel(b, x, y) is { } torch) return torch; // Fackel (TextureAtlas.Torch.cs)
        if (HolderTexel(b, x, y) is { } holder) return holder; // Fackelhalter (TextureAtlas.Holders.cs), vor den Herden: in deren freiem Bereich
        if (StoveTexel(b, x, y) is { } stove) return stove; // Kochherde (TextureAtlas.Stoves.cs)
        if (SteamTexel(b, x, y) is { } steam) return steam; // Dampfmaschine, Pumpe, Blasebalg, Rohre (TextureAtlas.Steam.cs)
        if (BandTexel(b, x, y) is { } bandTexel) return bandTexel; // Förderband als Bahn, vor den Symbolen: deren Bereich reicht bis hierher
        if (LadderTexel(b, x, y) is { } ladder) return ladder; // Leitern, aus den Modellen gezeichnet
        if (SleepEpochTexel(b, x, y) is { } sleeper) return sleeper; // Betten je Epoche: Stoffe und Symbole
        if (IsModelIcon(b)) return ModelIconPixel(b, x, y); // Jagd, Teil 2: aus den Modellen gezeichnet, in voller Feinheit
        return HandTexel(b, x, y) ?? ProcTexel(b, x, y) ?? OvenTexel(b, x, y) ?? MaterialTexel(b, x, y) ?? StorageTexel(b, x, y) ?? RotorTexel(b, x, y) ?? TransTexel(b, x, y) ?? Terrain(b, VariantOf(tile), x, y) ?? Pixel(b, x / 2, y / 2);
    }

    /// <summary>
    /// Grafik-Plan, Teil 33 (Vintage Story: Höhlenwände mit dunklen, rostrot gesprenkelten Blöcken): das Gestein abgedunkelt und warm
    /// getönt, darin in Nestern rostrote, orange und ockerfarbene Körner, stellenweise eine ockerfarbene Kruste.
    /// </summary>
    private static (byte R, byte G, byte B, byte A) StainedHi(int seed, int px, int py, int k)
    {
        var (r, g, b, _) = Drawn(BlockRegistry.StainedRockTiles[k], px, py);
        double x = px + 0.5, y = py + 0.5;
        double patch = Fbm(seed, x, y, 16) * 0.65 + Fbm(seed + 1, x, y, 4) * 0.35;
        double dark = 0.5 + 0.18 * patch;
        double cr = r * dark + 26, cg = g * dark + 14, cb = b * dark + 6;
        if (patch > 0.35)
        {
            double crust = System.Math.Min(0.55, (patch - 0.35) * 2.2);
            cr += (128 - cr) * crust; cg += (92 - cg) * crust; cb += (62 - cb) * crust;
        }
        double nest = Value(seed + 2, x, y, 8);
        if (Hashing.Unit(seed, px, py, 9) < 0.11 + 0.1 * nest)
        {
            double c = Hashing.Unit(seed, px, py, 10), v = (Hashing.Unit(seed, px, py, 11) - 0.5) * 22;
            (cr, cg, cb) = c < 0.45 ? (150.0, 98.0, 66.0) : c < 0.8 ? (112.0, 66.0, 52.0) : (150.0, 126.0, 86.0); // gedämpft, sonst sucht man darin nach Erz
            cr += v; cg += v * 0.7; cb += v * 0.4;
        }
        return Rgb(cr, cg, cb);
    }

    /// <summary>
    /// Grafik-Plan, Teil 42 (achter Vergleich: Felswände wie Schichtkuchen; in Vintage Story ist Fels draußen grau, fleckig und bemoost):
    /// das Gestein verwittert (grauer, etwas dunkler), darauf Moospolster. An Seiten wächst das Moos von der Oberkante her und läuft in
    /// einzelnen Zungen nach unten, auf Oberseiten deckt es den Fels in Flecken. Das Moos ist grün, damit der Shader es wie Gras nach
    /// Klima und Jahreszeit färbt.
    /// </summary>
    private enum MossKind { Side, Top, Bare }

    /// <summary>
    /// Teil 42, neunter Vergleich: drei Moosbilder je Gestein (Kennung, Tiefe der Bärte an Seiten, Deckung auf Oberseiten, Grünton), die der
    /// Flächenbau je Block mischt: eine breite Mulde, ein welliges Band mit kurzen Büscheln, eine lange Zunge. Das Bild ist auf allen Gesteinen gleich, damit
    /// keines kahl bleibt (Kennungen nach Probebildern gewählt, vorläufig von Claude).
    /// </summary>
    private static readonly (int Seed, double Reach, double Cover, (double R, double G, double B) Green)[] MossStyles =
    [
        (4711, 0.30, 0.60, (62, 96, 34)), // eine breite Mulde
        (10, 0.34, 0.55, (68, 98, 38)),   // ein welliges Band mit kurzen Büscheln, lichter
        (74, 0.30, 0.58, (58, 92, 32)),   // eine lange Zunge, dichter
    ];

    private static (byte R, byte G, byte B, byte A) MossyHi(int variant, int px, int py, int k, MossKind kind)
    {
        var style = MossStyles[variant % MossStyles.Length];
        // auch der Fels darunter wechselt mit der Abwandlung (die Gesteine haben selbst zwei Abwandlungen, Teil 5)
        var (r, g, b, _) = Drawn(VariantTile(BlockRegistry.StainedRockTiles[k], variant), px, py);
        double x = px + 0.5, y = py + 0.5;
        int ms = style.Seed;
        double grey = (r + g + b) / 3.0;
        // verwittert: grauer, mit dunkleren Flecken (Flechten, Schmutz)
        double patch = Fbm(ms + 7, x, y, 16) * 0.6 + Fbm(ms + 8, x, y, 4) * 0.4;
        double dim = 0.94 - System.Math.Max(0, patch) * 0.1;
        double cr = (r + (grey - r) * 0.5) * dim, cg = (g + (grey - g) * 0.5) * (dim + 0.01), cb = (b + (grey - b) * 0.5) * (dim + 0.02);
        if (kind == MossKind.Bare) return Rgb(cr, cg, cb);
        double moss;
        if (kind == MossKind.Top) moss = patch * 0.8 + style.Cover; // Rauschen von −1 bis 1: etwa drei Fünftel bedeckt
        else
        {
            // Moos hängt in einzelnen Bärten verschieden tief von der Oberkante (etwa die Hälfte der Breite bleibt frei, damit aus der
            // Ferne keine durchgehende grüne Linie an jedem Sims entsteht), dazu einzelne Flecken weiter unten
            double t = y / TileSize;
            double edge = Value(ms + 9, x, 0, 8) * 0.55 + Value(ms + 11, x, 0, 4) * 0.2 + (Hashing.Unit(ms, px, 0, 12) - 0.5) * 0.12
                          + patch * 0.25 + style.Reach;
            moss = t < edge ? 0.5 + (edge - t) : patch > 0.42 ? 0.5 + (patch - 0.42) : 0.5 - (t - edge) * 1.5;
        }
        if (moss < 0.5)
        {
            if (moss > 0.44) { cr *= 0.82; cg *= 0.84; cb *= 0.8; } // dunkler Saum um die Polster
            return Rgb(cr, cg, cb);
        }
        double tone = Fbm(ms + 10, x, y, 8) * 16 + (Hashing.Unit(ms, px, py, 13) - 0.5) * 14 + System.Math.Min(moss - 0.5, 0.3) * 30;
        return Rgb(style.Green.R + tone * 0.8, style.Green.G + tone, style.Green.B + tone * 0.4);
    }

    /// <summary>Die 16er-Grundzeichnung als RGBA8 (für die Formen der Gegenstände).</summary>
    public static byte[] BuildGridRgba(int tile)
    {
        var data = new byte[GridSize * GridSize * 4];
        for (int y = 0; y < GridSize; y++)
        for (int x = 0; x < GridSize; x++)
        {
            var c = Pixel(tile, x, y);
            var (r, g, b, a) = c.A == 0 || KeepsItsColor(tile) ? c : Earthy(c);
            int i = (y * GridSize + x) * 4;
            data[i] = r; data[i + 1] = g; data[i + 2] = b; data[i + 3] = a;
        }
        return data;
    }

    // ---- Werkzeuge: nahtloses Rauschen und Zellen mit der Periode einer Kachel ----

    private static int Wrap(int v, int p) => ((v % p) + p) % p;

    private static double Lattice(int seed, int ix, int iy, int cell)
    {
        int p = TileSize / cell;
        return Hashing.Unit(seed, Wrap(ix, p * (1 + _moreX)), Wrap(iy, p * (1 + _moreY)), cell) * 2 - 1;
    }

    /// <summary>Wertrauschen −1..1 mit Zellgröße <paramref name="cell"/> (Teiler von 32), nahtlos.</summary>
    private static double Value(int seed, double x, double y, int cell)
    {
        double fx = x / cell, fy = y / cell;
        int ix = (int)System.Math.Floor(fx), iy = (int)System.Math.Floor(fy);
        double tx = fx - ix, ty = fy - iy;
        tx = tx * tx * (3 - 2 * tx);
        ty = ty * ty * (3 - 2 * ty);
        double a = Lattice(seed, ix, iy, cell), b = Lattice(seed, ix + 1, iy, cell);
        double c = Lattice(seed, ix, iy + 1, cell), d = Lattice(seed, ix + 1, iy + 1, cell);
        return a + (b - a) * tx + (c - a) * ty + (a - b - c + d) * tx * ty;
    }

    /// <summary>Mehrere Lagen Rauschen, etwa −1..1.</summary>
    private static double Fbm(int seed, double x, double y, int largest = 16) =>
        largest switch
        {
            >= 16 => Value(seed, x, y, 16) * 0.45 + Value(seed + 1, x, y, 8) * 0.28 + Value(seed + 2, x, y, 4) * 0.17 + Value(seed + 3, x, y, 2) * 0.1,
            8 => Value(seed + 1, x, y, 8) * 0.5 + Value(seed + 2, x, y, 4) * 0.32 + Value(seed + 3, x, y, 2) * 0.18,
            _ => Value(seed + 2, x, y, 4) * 0.6 + Value(seed + 3, x, y, 2) * 0.4,
        };

    /// <summary>Zellen um verschobene Punkte: Abstand zum nächsten und zweitnächsten Punkt, Kennung und Mitte der nächsten Zelle.</summary>
    private static (double D1, double D2, int Id, double Cx, double Cy) Cells(int seed, double x, double y, int cell)
    {
        int p = TileSize / cell * (1 + _moreX), q = TileSize / cell * (1 + _moreY);
        int ix = (int)System.Math.Floor(x / cell), iy = (int)System.Math.Floor(y / cell);
        double d1 = 1e9, d2 = 1e9, bx = 0, by = 0;
        int id = 0;
        for (int dy = -1; dy <= 1; dy++)
        for (int dx = -1; dx <= 1; dx++)
        {
            int cx = ix + dx, cy = iy + dy, wx = Wrap(cx, p), wy = Wrap(cy, q);
            double px = (cx + 0.15 + Hashing.Unit(seed, wx, wy, 11) * 0.7) * cell;
            double py = (cy + 0.15 + Hashing.Unit(seed, wx, wy, 12) * 0.7) * cell;
            double d = System.Math.Sqrt((x - px) * (x - px) + (y - py) * (y - py));
            if (d < d1) { d2 = d1; d1 = d; id = wy * p + wx; bx = px; by = py; }
            else if (d < d2) d2 = d;
        }
        return (d1, d2, id, bx, by);
    }

    /// <summary>Licht von links oben auf ein Höhenbild: positiv auf der beleuchteten Seite.</summary>
    private static double Relief(System.Func<double, double, double> height, double x, double y) =>
        height(x - 0.7, y - 0.7) - height(x + 0.7, y + 0.7);

    private static (byte R, byte G, byte B, byte A) Rgb(double r, double g, double b) => (Clamp(r), Clamp(g), Clamp(b), 255);

    private static (byte R, byte G, byte B, byte A) Tone((int R, int G, int B) c, double light) => Rgb(c.R + light, c.G + light, c.B + light);

    /// <summary>Gezeichnete 32er-Gelände-Kacheln; null für alle anderen.</summary>
    private static (byte R, byte G, byte B, byte A)? Terrain(int tile, int variant, int px, int py)
    {
        double x = px + 0.5, y = py + 0.5;
        int seed = tile * 101 + variant * 7919;
        switch (tile)
        {
            // Naturgestein: TextureAtlas.Style.Ore.cs
            case BlockRegistry.TileStone: return StoneHi(seed, x, y);
            case BlockRegistry.TileGranite: return GraniteHi(seed, x, y);
            case BlockRegistry.TileSandstone: return SandstoneHi(seed, x, y);
            case BlockRegistry.TileSlate: return SlateHi(seed, x, y);
            case BlockRegistry.TileBasalt: return BasaltHi(seed, x, y);
            case BlockRegistry.TileDirt:
                return SoilHi(seed, x, y, SoilColor(Soil.DefaultTier), Soil.DefaultTier);
            case >= BlockRegistry.TileSoil0 and < BlockRegistry.TileSoil0 + 12 when (tile - BlockRegistry.TileSoil0) % 3 == 0:
            {
                int k = (tile - BlockRegistry.TileSoil0) / 3, tier = k < 2 ? k : k + 1;
                return SoilHi(seed, x, y, SoilColor(tier), tier);
            }
            case BlockRegistry.TileGrassTop:
                return GrassTop(seed, x, y);
            case BlockRegistry.TileGrassSide:
                return GrassSide(tile, x, y, SoilColor(Soil.DefaultTier), Soil.DefaultTier);
            case >= BlockRegistry.TileSoil0 and < BlockRegistry.TileSoil0 + 12 when (tile - BlockRegistry.TileSoil0) % 3 == 1:
            {
                int k = (tile - BlockRegistry.TileSoil0) / 3, tier = k < 2 ? k : k + 1;
                return GrassSide(tile, x, y, SoilColor(tier), tier);
            }
            case BlockRegistry.TileSand:
            {
                double ripple(double a, double b) => System.Math.Sin((b + Fbm(seed, a, b, 16) * 5 + a * 0.15) * System.Math.PI / 4) * 0.5 + Fbm(seed + 2, a, b, 8) * 0.3;
                double grain = (Hashing.Unit(seed, px, py, 5) - 0.5) * 38 + Value(seed + 9, x, y, 2) * 8 + Value(seed + 10, x, y, 4) * 6;
                double speck = Hashing.Unit(seed, px, py, 6) < 0.035 ? -34 : Hashing.Unit(seed, px, py, 7) < 0.03 ? 18 : 0;
                // Teil 19: gedämpfter (vorher 216 | 202 | 158), feineres Korn, Rippeln etwas schwächer
                return Tone((188, 177, 148), Relief(ripple, x, y) * 9 + ripple(x, y) * 4 + grain + speck);
            }
            case BlockRegistry.TileGravel:
                return GravelHi(seed, x, y);
            case BlockRegistry.TileClay:
                return ClayHi(seed, x, y, (142, 143, 156));
            case BlockRegistry.TileRedClay:
                return ClayHi(seed, x, y, (134, 101, 88));
            case BlockRegistry.TileSnow:
            {
                // Teil 9: Schnee, weiß mit bläulichen Mulden und einzelnen glitzernden Körnern
                double h(double a, double b) => Fbm(seed, a, b, 16) * 0.7 + Fbm(seed + 3, a, b, 4) * 0.3;
                double light = Relief(h, x, y) * 22 + h(x, y) * 10;
                double glint = Hashing.Unit(seed, px, py, 5) < 0.025 ? 18 : 0;
                double blue = System.Math.Max(0, -h(x, y)) * 16;
                return Rgb(208 + light - blue + glint, 216 + light - blue * 0.6 + glint, 230 + light + glint);
            }
            case BlockRegistry.TileLogSide:
                return Bark(seed, x, y, (98, 74, 46));
            case BlockRegistry.TileLogTop:
                return LogCut(seed, x, y, (172, 138, 88), (92, 70, 44));
            case BlockRegistry.TilePlanks:
                return WoodBoard(seed, px, py, WoodFigures[0], Seasoned((168, 130, 80)));
        }
        // Teil 6: Gras und Sträucher feiner
        switch (tile)
        {
            case BlockRegistry.TileTallGrass:
                return Blades(seed, x, y, count: 26, minHeight: 12, maxHeight: 31, (78, 136, 48), seedHeads: 0.25); // Teil 23: dichter, jeder vierte Halm mit reifer Spitze
            case BlockRegistry.TileGrassCut:
                return Blades(seed, x, y, count: 19, minHeight: 4, maxHeight: 11, (110, 140, 60));
            case BlockRegistry.TileBerryBush:
            case BlockRegistry.TileBerryBushRipe:
                return Bush(seed, x, y, tile == BlockRegistry.TileBerryBushRipe);
            case BlockRegistry.TileFern: // Teil 11
                return Fern(seed, x, y);
            case BlockRegistry.TileShrub:
                return Shrub(seed, x, y);
            case BlockRegistry.TileGrassBlade: // Teil 24
                return GrassBlade(x, y);
            case BlockRegistry.TileGrassFringe: // Teil 15
                return GrassFringe(seed, x, y);
            case >= BlockRegistry.TileFlower0 and < BlockRegistry.TileFlower0 + BlockIds.FlowerKinds:
                return Flowers(seed, x, y, tile - BlockRegistry.TileFlower0);
            case >= BlockRegistry.TileMushroom0 and < BlockRegistry.TileMushroom0 + BlockIds.MushroomKinds:
                return Mushrooms(seed, x, y, tile - BlockRegistry.TileMushroom0);
            case BlockRegistry.TileBigLeaf: // Teil 31
                return BigLeaves(seed, x, y);
            case BlockRegistry.TileBromeliad:
                return Bromeliad(seed, x, y);
            case BlockRegistry.TileVine:
                return Vine(seed, x, y);
            case BlockRegistry.TileGrassBank: // Teil 34
                return GrassBank(x, y);
            case BlockRegistry.TileCrystalQuartz or BlockRegistry.TileCrystalAmethyst: // Teil 33
                return CrystalHi(seed, x, y, tile == BlockRegistry.TileCrystalAmethyst);
            case >= BlockRegistry.TileStain0 and < BlockRegistry.TileStain0 + 6:
                return StainedHi(seed, px, py, tile - BlockRegistry.TileStain0);
            case >= BlockRegistry.TileMossSide0 and < BlockRegistry.TileMossSide0 + 6: // Teil 42 (Grundbild; die Abwandlung steht in variant)
                return MossyHi(variant, px, py, tile - BlockRegistry.TileMossSide0, MossKind.Side);
            case >= BlockRegistry.TileMossTop0 and < BlockRegistry.TileMossTop0 + 6:
                return MossyHi(variant, px, py, tile - BlockRegistry.TileMossTop0, MossKind.Top);
            case >= BlockRegistry.TileWeathered0 and < BlockRegistry.TileWeathered0 + 6:
                return MossyHi(variant, px, py, tile - BlockRegistry.TileWeathered0, MossKind.Bare);
        }
        // Teil 6: alle Holz- und Laubarten in der Farbe ihrer 16er-Zeichnung
        if (Woods.Value.TryGetValue(tile, out var wood))
            return wood.Kind switch
            {
                WoodKind.Bark => Bark(seed, x, y, wood.Color),
                WoodKind.BirchBark => BirchBark(seed, x, y, wood.Color),
                WoodKind.Cut => LogCut(seed, x, y, wood.Color, wood.Bark),
                WoodKind.Planks => Board(seed, px, py, Seasoned(wood.Color), 8),
                _ => LeafCutout(seed, x, y, wood.Color, wood.Bark, wood.Kind),
            };
        return null;
    }

    /// <summary>Grafik-Plan, Teil 6: Art der Holz- und Laubkacheln, aus den Blöcken gelesen.</summary>
    private enum WoodKind { Bark, BirchBark, Cut, Planks, Leaves, Needles, Branchy }

    private static readonly System.Lazy<Dictionary<int, (WoodKind Kind, (int R, int G, int B) Color, (int R, int G, int B) Bark)>> Woods = new(() =>
    {
        var map = new Dictionary<int, (WoodKind, (int, int, int), (int, int, int))>();
        for (int i = 0; i < BlockRegistry.Count; i++)
        {
            var d = BlockRegistry.Get((ushort)i);
            if (d.Render != RenderKind.Opaque) continue;
            string key = d.Key;
            if (d.Material == BlockMaterial.Leaves)
            {
                var kind = key.Contains("branchy") ? WoodKind.Branchy
                    : d.Name.Contains("nadel", System.StringComparison.OrdinalIgnoreCase) || key.Contains("pine") || key.Contains("larch")
                      || key.Contains("cypress") || key.Contains("redwood") ? WoodKind.Needles : WoodKind.Leaves;
                map.TryAdd(d.TileSide, (kind, Average16(d.TileSide), (78, 58, 38)));
            }
            else if (d.Material == BlockMaterial.Wood && (key is "log" or "log_placed" || key.EndsWith("_log") || key.EndsWith("_log_placed")))
            {
                var bark = Average16(d.TileSide);
                map.TryAdd(d.TileSide, (key.Contains("birch") ? WoodKind.BirchBark : WoodKind.Bark, bark, bark));
                map.TryAdd(d.TileTop, (WoodKind.Cut, Average16(d.TileTop), bark));
            }
            else if (key.EndsWith("planks"))
                map.TryAdd(d.TileSide, (WoodKind.Planks, Average16(d.TileSide), (0, 0, 0)));
        }
        return map;
    });

    /// <summary>Mittlere Farbe der deckenden Pixel einer 16er-Zeichnung.</summary>
    private static (int R, int G, int B) Average16(int tile) => MeanOnce(tile, 0, MeanOf16);

    private static (int R, int G, int B) MeanOf16(int tile)
    {
        long r = 0, g = 0, b = 0, n = 0;
        for (int y = 0; y < GridSize; y++)
        for (int x = 0; x < GridSize; x++)
        {
            var p = Pixel(tile, x, y);
            if (p.A < 128) continue;
            r += p.R; g += p.G; b += p.B; n++;
        }
        return n == 0 ? (128, 128, 128) : ((int)(r / n), (int)(g / n), (int)(b / n));
    }

    /// <summary>Rinde: senkrechte Borkenrippen mit tiefen Furchen.</summary>
    private static (byte, byte, byte, byte) Bark(int seed, double x, double y, (int R, int G, int B) c)
    {
        double h(double a, double b)
        {
            double warp = a + Fbm(seed, a * 0.5, b, 16) * 3;
            double rib = System.Math.Abs(System.Math.Sin(warp * System.Math.PI / 4));
            return rib * 0.7 + Fbm(seed + 3, a, b * 0.5, 8) * 0.3;
        }
        double hv = h(x, y);
        return Tone(c, (hv - 0.5) * 44 + Relief(h, x, y) * 30 + Value(seed + 7, x, y, 2) * 5);
    }

    /// <summary>Schnittfläche: Jahresringe, Riss, Rinde am Rand.</summary>
    private static (byte, byte, byte, byte) LogCut(int seed, double x, double y, (int R, int G, int B) c, (int R, int G, int B) bark)
    {
        double dx = x - 16, dy = y - 16;
        double r = System.Math.Sqrt(dx * dx + dy * dy) + Fbm(seed, x, y, 8) * 1.4;
        if (r > 13.6) return Tone(bark, Fbm(seed + 3, x, y) * 16 + (r > 15.2 ? -10 : 0));
        double ring = System.Math.Sin(r * System.Math.PI / 1.6);
        double crack = System.Math.Abs(System.Math.Atan2(dy, dx) - 0.7) < 0.05 && r > 4 ? -30 : 0;
        return Tone(c, ring * 9 - r * 0.9 + Value(seed + 5, x, y, 2) * 4 + crack);
    }

    /// <summary>
    /// Teil 6: Laub mit Lücken (durchsichtig) und Zweigen: Blätter als beleuchtete Zellen oder Nadeln als kurze Striche, dazwischen
    /// Schatten; durch die Lücken sieht man Zweige und das Laub dahinter. Verzweigtes Laub hat mehr und dickere Äste.
    /// </summary>
    private static (byte, byte, byte, byte) LeafCutout(int seed, double x, double y, (int R, int G, int B) c, (int R, int G, int B) twig, WoodKind kind)
    {
        // Zweige: einige Strecken quer durch die Kachel, zum Rand hin dicker
        int twigs = kind == WoodKind.Branchy ? 4 : 2;
        for (int k = 0; k < twigs; k++)
        {
            double x0 = Hashing.Unit(seed, k, 0, 40) * 32, y0 = Hashing.Unit(seed, k, 1, 40) * 32;
            double ang = Hashing.Unit(seed, k, 2, 40) * System.Math.PI * 2, len = 10 + Hashing.Unit(seed, k, 3, 40) * 12;
            double x1 = x0 + System.Math.Cos(ang) * len, y1 = y0 + System.Math.Sin(ang) * len;
            double vx = x1 - x0, vy = y1 - y0, t = System.Math.Clamp(((x - x0) * vx + (y - y0) * vy) / (len * len), 0, 1);
            double qx = x0 + vx * t - x, qy = y0 + vy * t - y;
            double width = (kind == WoodKind.Branchy ? 1.3 : 0.8) * (1 - t * 0.5);
            if (qx * qx + qy * qy < width * width)
                return Tone(twig, (t - 0.5) * -12 + Value(seed + 41, x, y, 2) * 6);
        }
        if (kind != WoodKind.Needles) return SmallLeaves(seed, x, y, c, kind == WoodKind.Branchy ? 0.3 : 0.2);
        double deep = Fbm(seed + 5, x, y, 8);
        if (deep < HoleThreshold(seed + 5, 0.26)) return Clear;
        if (kind == WoodKind.Needles)
        {
            // Nadeln: Büschel kurzer Striche, die schräg vom Zweig abstehen, hell zur Spitze; dazwischen Schatten
            double best = Strokes(seed + 44, x, y, 4, 3, 3, 5);
            double lit = deep * 20 + (Hashing.Unit(seed, (int)x, (int)y, 43) - 0.5) * 8;
            return best > 0
                ? Rgb(c.R * (0.85 + best * 0.3) + lit, c.G * (0.9 + best * 0.3) + lit, c.B * (0.85 + best * 0.2) + lit * 0.6)
                : Rgb(c.R * 0.55 + lit * 0.4, c.G * 0.62 + lit * 0.4, c.B * 0.55);
        }
        return Leaves(seed, x, y, c);
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<(int, double), double> Holes = new();

    /// <summary>Schwelle, unter der der gewünschte Anteil der Kachel im Rauschen liegt (gleich viele Lücken in jeder Laubart).</summary>
    private static double HoleThreshold(int seed, double share) => Holes.GetOrAdd((seed, share), key =>
    {
        var values = new double[TileSize * TileSize];
        for (int i = 0; i < values.Length; i++) values[i] = Fbm(key.Item1, i % TileSize + 0.5, i / TileSize + 0.5, 8);
        System.Array.Sort(values);
        return values[(int)(values.Length * key.Item2)];
    });

    /// <summary>
    /// Teil 6: Halme von unten: jeder mit eigener Höhe, Neigung und Farbe, unten dunkler, zur Spitze schmal und hell; außen durchsichtig.
    /// </summary>
    private static (byte, byte, byte, byte) Blades(int seed, double x, double y, int count, int minHeight, int maxHeight, (int R, int G, int B) c,
        double seedHeads = 0)
    {
        double fromBottom = 32 - y;
        for (int k = 0; k < count; k++)
        {
            double h = minHeight + Hashing.Unit(seed, k, 0, 60) * (maxHeight - minHeight);
            if (fromBottom > h) continue;
            double t = fromBottom / h;                                      // 0 unten, 1 Spitze
            double x0 = 1.5 + (k + 0.15 + Hashing.Unit(seed, k, 1, 60) * 0.7) / count * 29, lean = (Hashing.Unit(seed, k, 2, 60) - 0.5) * 12;
            double bx = x0 + lean * t * t;                                   // gebogen
            double width = 0.9 * (1 - t) + 0.4;
            if (System.Math.Abs(x - bx) > width) continue;
            double shade = (Hashing.Unit(seed, k, 3, 60) - 0.5) * 26 - (1 - t) * 26 + t * 10;
            // Teil 23: reife Halme werden zur Spitze strohgelb (bleibt bei der Klimafärbung, die nur Grünes umfärbt)
            if (seedHeads > 0 && Hashing.Unit(seed, k, 4, 60) < seedHeads && t > 0.68)
            {
                double ripe = System.Math.Min(1, (t - 0.68) / 0.25) * 0.8;
                return Rgb(c.R + shade * 0.8 + (158 - c.R) * ripe, c.G + shade + (150 - c.G) * ripe, c.B + shade * 0.5 + (84 - c.B) * ripe);
            }
            return Rgb(c.R + shade * 0.8, c.G + shade, c.B + shade * 0.5);
        }
        return Clear;
    }

    /// <summary>
    /// Grafik-Plan, Teil 24: Farbe eines einzelnen Halms. Jede Spalte ist ein Halm (der Flächenbau nimmt eine Spalte je Halm), unten
    /// dunkel, zur Spitze heller; jede vierte Spalte reift zur Spitze strohfarben. Ohne Lücken, die Form gibt die Fläche.
    /// </summary>
    private static (byte, byte, byte, byte) GrassBlade(double x, double y)
    {
        int col = (int)x;
        double t = (32 - y) / 32;                                               // 0 Fuß .. 1 Spitze
        double shade = (Hashing.Unit(24, col, 3, 60) - 0.5) * 26 - (1 - t) * 30 + t * 12;
        double r = 78 + shade * 0.8, g = 136 + shade, b = 48 + shade * 0.5;
        if (Hashing.Unit(24, col, 4, 60) < 0.25 && t > 0.62)
        {
            double ripe = System.Math.Min(1, (t - 0.62) / 0.3) * 0.8;
            r += (158 - r) * ripe; g += (150 - g) * ripe; b += (84 - b) * ripe;
        }
        return Rgb(r, g, b);
    }

    /// <summary>Teil 6: Strauch: Blattbüschel in einer Kugel mit Lücken, Zweige vom Stamm, beim reifen Strauch runde Beeren mit Glanzpunkt.</summary>
    private static (byte, byte, byte, byte) Bush(int seed, double x, double y, bool ripe)
    {
        if (y > 26) return System.Math.Abs(x - 16) < 1.2 ? Tone((86, 62, 40), Value(seed, x, y, 2) * 6) : Clear;
        double ex = (x - 16) / 15, ey = (y - 14) / 13;
        double edge = ex * ex + ey * ey + Fbm(seed + 3, x, y, 8) * 0.5;
        if (edge > 1) return Clear;
        if (ripe)
        {
            var (d1, _, id, cx, cy) = Cells(seed + 7, x, y, 8);
            if (Hashing.Unit(seed, id, 0, 61) < 0.55 && d1 < 1.9)
                return (cx - x) + (cy - y) > 1.4 && d1 < 1.1 ? Rgb(236, 120, 130) : Rgb(176 - d1 * 20, 28, 44);
        }
        var p = LeafCutout(seed, x, y, (52, 104, 40), (86, 62, 40), WoodKind.Leaves);
        return p;
    }

    /// <summary>Teil 11: Farn: sieben gebogene Wedel aus der Mitte des Fußes, mit Fiedern, die zur Spitze kürzer werden.</summary>
    private static (byte, byte, byte, byte) Fern(int seed, double x, double y)
    {
        const int fronds = 7, steps = 28;
        for (int k = 0; k < fronds; k++)
        {
            double spread = (k - (fronds - 1) / 2.0) / ((fronds - 1) / 2.0);              // −1 links .. 1 rechts
            double angle = -System.Math.PI / 2 + spread * 1.2 + (Hashing.Unit(seed, k, 0, 62) - 0.5) * 0.3;
            double len = 20 + Hashing.Unit(seed, k, 1, 62) * 8 - System.Math.Abs(spread) * 3;
            double droop = 0.5 + System.Math.Abs(spread) * 1.1;                        // äußere Wedel hängen mehr
            double px = 16, py = 31.5, dx = System.Math.Cos(angle), dy = System.Math.Sin(angle);
            for (int s = 0; s < steps; s++)
            {
                double t = (double)s / steps, seg = len / steps;
                double ndx = -dy, ndy = dx;                                             // quer zum Wedel
                double ox = x - px, oy = y - py;
                double along = ox * dx + oy * dy, across = ox * ndx + oy * ndy;
                double leaflet = 0.8 + 6.2 * (1 - t) * System.Math.Min(1, t * 6);
                if (along > -0.2 && along < seg + 0.2)
                {
                    if (System.Math.Abs(across) < 0.55) return Rgb(58, 92, 34);           // Stiel
                    double phase = (along + s * seg) / 1.5 - System.Math.Abs(across) * 0.35; // Fiedern schräg nach vorn
                    if (System.Math.Abs(across) < leaflet && phase - System.Math.Floor(phase) < 0.72)
                    {
                        double shade = (across > 0 ? 8 : -10) - System.Math.Abs(across) / leaflet * 14 + t * 14 + (Hashing.Unit(seed, k, s, 63) - 0.5) * 10;
                        return Rgb(70 + shade * 0.7, 132 + shade, 46 + shade * 0.4);
                    }
                }
                px += dx * seg; py += dy * seg;
                // der Wedel biegt sich nach unten
                dy += droop * 0.045; double n = System.Math.Sqrt(dx * dx + dy * dy); dx /= n; dy /= n;
            }
        }
        return Clear;
    }

    /// <summary>
    /// Grafik-Plan, Teil 31: Großblatt: vier große, herzförmige Blätter an Stielen aus der Mitte, mit heller Mittelrippe und Adern, zum Rand
    /// hin dunkler; die hinteren zuerst gezeichnet.
    /// </summary>
    private static (byte, byte, byte, byte) BigLeaves(int seed, double x, double y)
    {
        // Mitte des Blatts, Halbachsen, Neigung: das Blatt hängt am Stiel (Ansatz oben an der Kerbe), die Spitze zeigt schräg nach unten außen
        (double X, double Y, double Rx, double Ry, double Tilt)[] leaves =
            [(8.5, 11.5, 6.2, 8.2, 0.75), (23.5, 10.5, 6.0, 8.0, -0.8), (12.0, 19.5, 6.6, 8.4, 0.35), (20.5, 20.5, 6.4, 8.2, -0.4)];
        (byte, byte, byte, byte) hit = Clear;
        for (int k = 0; k < leaves.Length; k++)
        {
            var (cx, cy, rx, ry, tilt) = leaves[k];
            double ca = System.Math.Cos(tilt), sa = System.Math.Sin(tilt);
            double dx = x - cx, dy = y - cy;
            double u = dx * ca + dy * sa, v = -dx * sa + dy * ca; // u quer, v längs (v < 0 zum Stiel, v > 0 zur Spitze)
            double vn = v / ry, un = u / rx;
            // Herzform: breit am Ansatz mit Kerbe, spitz zur Spitze hin
            double width = vn < 0 ? System.Math.Sqrt(System.Math.Max(0, 1 - vn * vn)) : (1 - vn) * (1 + vn * 0.6);
            bool notch = vn < -0.55 && System.Math.Abs(un) < 0.18 * (1 + vn * 1.4 + 0.77);
            if (System.Math.Abs(un) < width && vn > -1 && vn < 1 && !notch)
            {
                double rib = System.Math.Abs(u) < 0.55 ? 26 : 0;
                double vein = System.Math.Abs(System.Math.Sin((v - System.Math.Abs(u) * 0.8) * 1.1)) < 0.16 && System.Math.Abs(un) < width * 0.85 ? 12 : 0;
                double edge = -System.Math.Pow(System.Math.Abs(un) / System.Math.Max(width, 0.01), 3) * 22;
                double light = rib + vein + edge - k * 3 + (Hashing.Unit(seed, (int)x, (int)y, 80 + k) - 0.5) * 6 - vn * 6;
                hit = Rgb(50 + light * 0.7, 112 + light, 44 + light * 0.5);
                continue;
            }
            // Stiel vom Boden (Mitte) zum Blattansatz (u = 0, v = −ry)
            double baseX = cx + ry * sa, baseY = cy - ry * ca;
            double t = (y - baseY) / System.Math.Max(32 - baseY, 0.01);
            if (y >= baseY && y <= 32 && t >= 0)
            {
                double sx = baseX + (16 - baseX) * t;
                if (System.Math.Abs(x - sx) < 0.6) hit = Rgb(70 - t * 8, 110 - t * 12, 48);
            }
        }
        return hit;
    }

    /// <summary>
    /// Grafik-Plan, Teil 31: Bromelie: Rosette aus steifen, spitzen Blättern, die vom Fuß fächerförmig ausstrahlen, grün mit roten Spitzen
    /// und Streifen; in der Mitte ein roter Blütenstand mit gelben Punkten.
    /// </summary>
    private static (byte, byte, byte, byte) Bromeliad(int seed, double x, double y)
    {
        double ox = x - 16, oy = 31 - y; // Fuß unten in der Mitte, oy nach oben
        // Blütenstand
        if (System.Math.Abs(ox) < 2.2 - oy * 0.06 && oy > 6 && oy < 19)
            return Hashing.Unit(seed, (int)x, (int)y, 90) < 0.2 ? Rgb(236, 206, 70) : Rgb(204 - oy, 52, 72 + oy);
        (byte, byte, byte, byte) hit = Clear;
        const int count = 9;
        // erst die äußeren (flachen) Blätter, zuletzt die aufrechten in der Mitte
        int[] order = [0, 8, 1, 7, 2, 6, 3, 5, 4];
        foreach (int k in order)
        {
            double ang = (k / (double)(count - 1) - 0.5) * 2.5 + (Hashing.Unit(seed, k, 1, 91) - 0.5) * 0.15; // von links unten bis rechts unten
            double len = 17 + Hashing.Unit(seed, k, 2, 91) * 4 - System.Math.Abs(ang) * 2.5;
            double dxl = System.Math.Sin(ang), dyl = System.Math.Cos(ang);
            double along = ox * dxl + oy * dyl, across = ox * dyl - oy * dxl;
            // Blätter biegen sich nach außen leicht nach unten
            across += along * along * 0.012 * System.Math.Sign(ang) * (System.Math.Abs(ang) > 0.3 ? 1 : 0);
            if (along < 0 || along > len) continue;
            double t = along / len, half = 3.3 * (1 - t * t) + 0.3;
            if (System.Math.Abs(across) > half) continue;
            bool stripe = t > 0.2 && System.Math.Abs(System.Math.Sin(along * 0.9 + k)) < 0.12;
            double red = System.Math.Clamp((t - 0.62) / 0.3, 0, 1);
            double shade = -System.Math.Abs(across) / half * 14 + (across > 0 ? -8 : 4) - (count / 2 - System.Math.Abs(k - count / 2)) * 1.5;
            hit = stripe
                ? Rgb(150 + shade, 46 + shade, 50 + shade)
                : Rgb(62 + red * 110 + shade, 118 - red * 60 + shade, 48 + shade);
        }
        return hit;
    }

    /// <summary>
    /// Grafik-Plan, Teil 31: Liane: drei hängende Stränge mit kleinen Blättern abwechselnd links und rechts; oben und unten nahtlos, damit
    /// übereinander hängende Blöcke einen Strang bilden.
    /// </summary>
    private static (byte, byte, byte, byte) Vine(int seed, double x, double y)
    {
        double[] at = [7, 17, 26];
        for (int k = 0; k < at.Length; k++)
        {
            double sx = at[k] + System.Math.Sin((y / 32 + k * 0.37) * System.Math.PI * 2) * 1.6;
            // Blatt alle 5 Punkte, abwechselnd links und rechts
            double ly = y + k * 2.3, idx = System.Math.Floor(ly / 5);
            double side = ((int)idx & 1) == 0 ? -1 : 1, fy = ly - idx * 5 - 2.5;
            double lx = sx + side * 2.2, ex = (x - lx) / 2.1, ey = fy / 1.6;
            if (ex * ex + ey * ey < 1)
                return Rgb(58 - ex * side * 10 + k * 4, 116 - ex * side * 12, 46);
            if (System.Math.Abs(x - sx) < 0.55) return Rgb(84, 92, 50);
        }
        return Clear;
    }

    /// <summary>
    /// Grafik-Plan, Teil 29: eine Gruppe aus drei Pilzen verschiedener Größe. Steinpilz: dicker heller Stiel, brauner gewölbter Hut mit
    /// hellerem Rand; Fliegenpilz: weißer Stiel, roter Hut mit weißen Tupfen. Gewölbt beleuchtet von oben links.
    /// </summary>
    private static (byte, byte, byte, byte) Mushrooms(int seed, double x, double y, int kind)
    {
        bool fly = kind == 1;
        (int R, int G, int B) cap = fly ? (186, 38, 28) : (122, 76, 40), stem = fly ? (226, 222, 210) : (208, 192, 158);
        // von hinten nach vorn: der kleinste zuletzt, damit er vorne liegt
        (double X, double H, double R)[] shrooms = [(9.5, 13, 6.2), (21.5, 10, 5.0), (15.5, 6, 3.4)];
        (byte, byte, byte, byte) hit = Clear;
        for (int k = 0; k < shrooms.Length; k++)
        {
            var (bx, h, r) = shrooms[k];
            bx += (Hashing.Unit(seed, k, kind, 70) - 0.5) * 2;
            double capY = 32 - h, ox = x - bx, oy = y - capY;
            // Hut: Halbkugel über capY, unten leicht gewölbt
            double e = ox * ox / (r * r) + oy * oy / (oy < 0 ? r * r * 0.55 : 2.2);
            if (e < 1 && oy < 1.4)
            {
                double light = -ox * 3 - oy * 4 - e * 14;
                if (fly && Hashing.Unit(seed, (int)System.Math.Floor(x / 2), (int)System.Math.Floor(y / 2), 71 + k) < 0.16 && e < 0.8 && oy < 0)
                    hit = Rgb(236 + light * 0.3, 232 + light * 0.3, 222 + light * 0.3);
                else if (!fly && e > 0.72 && oy > -1.5)
                    hit = Rgb(cap.R + 40 + light, cap.G + 34 + light, cap.B + 24 + light); // heller Rand
                else
                    hit = Rgb(cap.R + light, cap.G + light * 0.7, cap.B + light * 0.6);
                continue;
            }
            // Stiel
            double half = fly ? r * 0.26 : r * 0.36 + (y - capY) * 0.08;
            if (y > capY && y <= 32 && System.Math.Abs(ox) < half)
                hit = Rgb(stem.R - ox * 6 - (y - capY) * 1.5, stem.G - ox * 6 - (y - capY) * 1.5, stem.B - ox * 6 - (y - capY) * 1.5);
        }
        return hit;
    }

    /// <summary>Kurze Striche in Zellen (nahtlos): 0 außerhalb, sonst 0,35..1 vom Ansatz zur Spitze.</summary>
    private static double Strokes(int seed, double x, double y, int cell, int perCell, double minLen, double maxLen)
    {
        double best = 0;
        int p = TileSize / cell, ix = (int)System.Math.Floor(x / cell), iy = (int)System.Math.Floor(y / cell);
        int reach = (int)System.Math.Ceiling(maxLen / cell);
        for (int dy = -reach; dy <= reach; dy++)
        for (int dx = -reach; dx <= reach; dx++)
        for (int k = 0; k < perCell; k++)
        {
            int cx = ix + dx, cy = iy + dy, wx = Wrap(cx, p), wy = Wrap(cy, p);
            double ox = (cx + Hashing.Unit(seed, wx, wy, 20 + k)) * cell, oy = (cy + Hashing.Unit(seed, wx, wy, 30 + k)) * cell;
            double angle = Hashing.Unit(seed, wx, wy, 40 + k) * System.Math.PI * 2, len = minLen + Hashing.Unit(seed, wx, wy, 50 + k) * (maxLen - minLen);
            double vx = System.Math.Cos(angle) * len, vy = System.Math.Sin(angle) * len;
            double t = System.Math.Clamp(((x - ox) * vx + (y - oy) * vy) / (len * len), 0, 1);
            double qx = ox + vx * t - x, qy = oy + vy * t - y;
            if (qx * qx + qy * qy < 0.4) best = System.Math.Max(best, 0.35 + 0.65 * t);
        }
        return best;
    }

    /// <summary>
    /// Birkenrinde: hell, mit dunklen waagerechten Strichen (Lentizellen) und dunklen Narben. Grafik-Plan, Teil 30 (fünfter Vergleich mit
    /// Vintage Story: hier waren Birkenstämme große, flache Flächen mit groben schwarzen Strichen): Striche dünn (ein Punkt hoch), 2 bis 6
    /// lang und grau statt schwarz, in unregelmäßigen Zeilen; Narben kleiner mit grauem Saum; der Grund leicht warm oder kühl gefleckt mit
    /// feiner Faser und Körnung.
    /// </summary>
    private static (byte, byte, byte, byte) BirchBark(int seed, double x, double y, (int R, int G, int B) c)
    {
        int px = (int)System.Math.Floor(x), py = (int)System.Math.Floor(y);
        double light = Fbm(seed, x, y) * 8 + Relief((a, b) => Fbm(seed + 3, a, b * 0.35, 8), x, y) * 10 + (Hashing.Unit(seed, Wrap(px, 32), Wrap(py, 32), 5) - 0.5) * 7;
        double warm = Value(seed + 12, x, y, 16);
        double r = c.R + warm * 7, g = c.G + warm * 3, b = c.B - warm * 9;
        double scar = Value(seed + 9, x, y, 8) * 0.7 + Value(seed + 10, x, y, 4) * 0.3;
        if (scar > 0.66) return Rgb(56 + light * 0.4, 50 + light * 0.4, 46 + light * 0.4);
        if (scar > 0.6) return Rgb(r - 70 + light * 0.5, g - 72 + light * 0.5, b - 66 + light * 0.5);
        int band = Wrap(py, 32);
        if (Hashing.Unit(seed, band, 0, 6) < 0.3)
        {
            int seg = Wrap((int)System.Math.Floor(x / 8), 4);
            double within = x - System.Math.Floor(x / 8) * 8;
            double start = Hashing.Unit(seed, band, seg, 7) * 3, len = 2 + Hashing.Unit(seed, band, seg, 8) * 4;
            if (Hashing.Unit(seed, band, seg, 9) < 0.55 && within >= start && within < start + len)
                return Rgb(r - 56 + light * 0.5, g - 58 + light * 0.5, b - 52 + light * 0.5);
        }
        return Rgb(r + light + 6, g + light + 6, b + light + 6);
    }

    /// <summary>Erde: Klumpen mit Licht oben links und Schatten in den Spalten, karge Erde mit Steinchen, fruchtbare mit Krümeln.</summary>
    private static (byte, byte, byte, byte) SoilHi(int seed, double x, double y, (int R, int G, int B) c, int tier)
    {
        // Klumpen auf verzerrten Zellen, damit kein Pflaster entsteht
        double wx = x + Fbm(seed + 8, x, y, 8) * 3, wy = y + Fbm(seed + 9, x, y, 8) * 3;
        var (d1, d2, id, cx, cy) = Cells(seed, wx, wy, 4);
        double clod = 1 - System.Math.Clamp(d1 / 3.2, 0, 1);
        double gap = d2 - d1 < 0.45 ? -9 : 0;
        double light = ((cx - wx) + (cy - wy)) * 4.2 * clod + (Hashing.Unit(seed, id, 0, 2) - 0.5) * 16 + Fbm(seed + 5, x, y) * 14 + gap
            + (Hashing.Unit(seed, (int)x, (int)y, 6) - 0.5) * 8;
        if (tier <= 1) light *= 1.4; // helle Erde wirkt sonst glatt
        double speck = Hashing.Unit(seed, (int)x, (int)y, 7);
        if (tier <= 1 && speck < 0.05) return Tone((146, 142, 134), light * 0.6);
        if (tier >= 3 && speck < 0.05) return Tone((c.R + 40, c.G + 30, c.B + 18), 0);
        if (speck > 0.965) return Tone(c, -26); // kleine dunkle Löcher und Wurzelreste
        return Tone(c, light);
    }

    /// <summary>
    /// Grafik-Plan, Teil 17: Laub aus vielen kleinen Blättern (Zellen von etwa 4 Pixeln, leicht verzerrt), jedes
    /// mit eigenem Ton und Licht von oben links; statt großer Löcher fehlt etwa jedes fünfte Blatt (im verzweigten Laub, wo Zweige viel
    /// verdecken, fast jedes dritte), und zwischen dichten Blättern liegt
    /// Schatten. So sieht man viele kleine Durchblicke statt weniger großer Flecken.
    /// </summary>
    private static (byte, byte, byte, byte) SmallLeaves(int seed, double x, double y, (int R, int G, int B) c, double missing)
    {
        double wx = x + Fbm(seed + 8, x, y, 8) * 2.5, wy = y + Fbm(seed + 9, x, y, 8) * 2.5;
        var (d1, d2, id, cx, cy) = Cells(seed + 2, wx, wy, 4); // 4 teilt die Kachel ohne Naht
        double clump = Fbm(seed + 5, x, y, 16); // dichte und lichte Stellen
        if (Hashing.Unit(seed, id, 5, 33) < missing) return Clear; // fehlendes Blatt
        if (d2 - d1 < 0.35) return clump < -0.3 ? Clear : Rgb(c.R * 0.6, c.G * 0.66, c.B * 0.56); // Rand zwischen den Blättern (Teil 20: heller, vorher 0,42 | 0,5 | 0,42)
        double k = (Hashing.Unit(seed, id, 0, 31) - 0.5) * 26;
        // Licht von oben links über das Blatt, die Mittelrippe etwas heller
        double lit = ((cx - wx) + (cy - wy)) * 5 + clump * 14 + (d1 < 0.5 ? 6 : 0);
        return Rgb(c.R + k + lit, c.G + k * 1.3 + lit * 1.2, c.B + k * 0.6 + lit * 0.6);
    }

    /// <summary>Laub: Blätter als beleuchtete Zellen, dazwischen tiefe Schatten.</summary>
    private static (byte, byte, byte, byte) Leaves(int seed, double x, double y, (int R, int G, int B) c)
    {
        double wx = x + Fbm(seed + 8, x, y, 8) * 4, wy = y + Fbm(seed + 9, x, y, 8) * 4;
        var (d1, d2, id, cx, cy) = Cells(seed, wx, wy, 4);
        double deep = Fbm(seed + 5, x, y);
        if (d2 - d1 < 0.5 || deep < -0.38) return Rgb(c.R * 0.45, c.G * 0.52, c.B * 0.45);
        double k = (Hashing.Unit(seed, id, 0, 31) - 0.5) * 22;
        double lit = ((cx - wx) + (cy - wy)) * 3.5 + deep * 18 + (Hashing.Unit(seed, (int)x, (int)y, 32) - 0.5) * 10;
        return Rgb(c.R + k + lit, c.G + k * 1.3 + lit * 1.2, c.B + k * 0.6 + lit * 0.6);
    }
}

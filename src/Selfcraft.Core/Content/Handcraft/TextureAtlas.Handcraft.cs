using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Kacheln des Pakets Handcraft (<see cref="BlockRegistry.TileWork0"/>): Ziegelverbände, gebeilter Balken, Mühlsteine, gestampfte Erde, genähtes Leder, Wurzel, Fisch.</summary>
public static partial class TextureAtlas
{
    private static Texel? HandcraftTexel(int tile, int x, int y)
    {
        if (!HandcraftPack.IsTile(tile)) return null;
        int k = tile - BlockRegistry.TileWork0;
        if (k < HandcraftPack.TileHewn)
        {
            ushort id = (ushort)(HandIds.Course + k);
            return CoursePattern(BrickPatterns.ColourOf(id), BrickPatterns.LayOf(id), BrickPatterns.IsSmall(id), x, y);
        }
        if (k == HandcraftPack.TileHewn) return HewnBeam(x, y);
        if (k < HandcraftPack.TileEarth) return QuernStone(k - HandcraftPack.TileQuern, x, y);
        if (k < HandcraftPack.TileLeather) return MoreRammed(k - HandcraftPack.TileEarth, x, y);
        return k == HandcraftPack.TileLeather ? StitchedLeather(x, y) : k == HandcraftPack.TileRoot ? RootSkin(x, y) : k == HandcraftPack.TileRootCut ? RootCut(x, y)
            : k == HandcraftPack.TileFish ? CrispFish(x, y) : k == HandcraftPack.TileFishFin ? CrispFin(x, y) : BrewSurface(k - HandcraftPack.TileBrew, x, y);
    }

    // ---------------- Ziegelverbände ----------------

    /// <summary>
    /// Wie <see cref="BrickCourse"/> in Farbe und Fuge. Das Kleinformat hat halb so große Steine; Fuge und Fase bleiben einen Pixel breit, darum sind die Kanten dort sanfter.
    /// </summary>
    private static Texel CoursePattern(int colour, BrickPatterns.Lay lay, bool small, int x, int y)
    {
        bool standing = lay is BrickPatterns.Lay.Soldier or BrickPatterns.Lay.SoldierOff, head = lay is BrickPatterns.Lay.Header or BrickPatterns.Lay.HeaderOff;
        int wide = head || standing ? 8 : 16, high = standing ? 16 : 8;
        if (small) (wide, high) = (wide / 2, high / 2);
        int row = y / high, shift = lay switch
        {
            BrickPatterns.Lay.Running => (row & 1) * wide / 2,
            BrickPatterns.Lay.RunningOff => (row + 1 & 1) * wide / 2,
            BrickPatterns.Lay.RunningLeft => row * wide / 4,
            BrickPatterns.Lay.RunningRight => (32 - row * wide / 4) & 31,
            BrickPatterns.Lay.SoldierOff or BrickPatterns.Lay.HeaderOff => (row & 1) * wide / 2,
            _ => 0,
        };
        int shifted = (x + shift) % 32, col = shifted / wide, bx = shifted % wide, by = y % high, seed = 15200 + colour * 31 + (int)lay * 3 + (small ? 17 : 0);
        double grit = Hashing.Unit(seed, x, y, 1) - 0.5;
        if (bx == 0 || by == high - 1)
        {
            double m = grit * 16 + Fbm(9855, x + 0.5, y + 0.5, 8) * 10 - (by == high - 1 ? 6 : 0);
            return colour == 3 ? Rgb(146 + m, 138 + m, 128 + m) : Rgb(178 + m, 170 + m, 154 + m);
        }
        var c = CourseColours[colour];
        double edge = small ? 0.6 : 1, light = (Hashing.Unit(seed, col, row, 2) - 0.5) * (small ? 46 : 40) + grit * 13 + Fbm(seed + 1, x + 0.5, y + 0.5, 8) * 13;
        if (by == 0) light += 20 * edge;
        else if (by == high - 2) light -= 22 * edge;
        if (bx == 1) light += 11 * edge;
        else if (bx == wide - 1) light -= 14 * edge;
        if (Hashing.Unit(seed, x, y, 3) < 0.03) light -= 24;
        double f = 1 + light / 130, warm = (Hashing.Unit(seed, col, row, 5) - 0.5) * 0.07; // jeder Stein einen Hauch anders gebrannt
        return Rgb(c.R * f * (1 + warm), c.G * f, c.B * f * (1 - warm));
    }

    // ---------------- Balken im gemeißelten Fachwerk ----------------

    /// <summary>Gebeilte Eiche, die Maserung liegt waagerecht: lange Jahresringe, flache Beilkerben, vereinzelte Trockenrisse.</summary>
    private static Texel HewnBeam(int x, int y)
    {
        const int seed = 15700;
        double px = x + 0.5, py = y + 0.5, wave = Value(seed, px, py, 16) * 2.2;
        double ring = System.Math.Sin((py + wave) * 1.35) * 7 + System.Math.Sin((py + wave) * 3.1 + Value(seed + 1, px, 0.5, 16) * 2) * 4;
        double light = ring + (Hashing.Unit(seed, x / 3, y, 2) - 0.5) * 12 + Fbm(seed + 3, px, py, 8) * 10;
        int cut = (int)(Hashing.Unit(seed, x / 11, y / 6, 4) * 5);
        if (x % 11 == cut) light -= 9;
        else if (x % 11 == cut + 1) light += 6;
        if (Value(seed + 6, px * 0.35, py * 3, 8) > 0.62) light -= 26;
        double k = 1 + light / 120;
        return Rgb(104 * k, 74 * k, 48 * k);
    }

    // ---------------- Mühlsteine ----------------

    private static readonly (double R, double G, double B)[] QuernRock = [(78, 78, 84), (136, 134, 134), (92, 108, 78)];

    /// <summary>Bodenstein (gerade) und Läufer (ungerade) der alten Mühle, in Farbe und Korn des Gesteins.</summary>
    private static Texel QuernStone(int k, int x, int y)
    {
        var p = Drawn(k % 2 == 0 ? BlockRegistry.TileQuernStone : BlockRegistry.TileProcRunnerTop, x, y);
        int rock = k / 2, seed = 15800 + rock * 9;
        double light = (p.R * 0.3 + p.G * 0.59 + p.B * 0.11) / 128, grain = Hashing.Unit(seed, x, y, 1);
        var c = QuernRock[rock];
        double fleck = rock switch
        {
            0 => grain < 0.05 ? -0.2 : grain > 0.95 ? 0.16 : 0,          // Basalt: dicht, feine Poren
            1 => grain < 0.1 ? -0.28 : grain > 0.9 ? 0.24 : 0,           // Andesit: helle und dunkle Einsprenglinge
            _ => Value(seed + 2, x + 0.5, y + 0.5, 4) > 0.35 ? 0.16 : grain < 0.08 ? -0.25 : 0, // Peridotit: Olivinnester
        };
        double f = light * (1 + fleck);
        return Rgb(c.R * f, c.G * f * (rock == 2 && fleck > 0 ? 1.06 : 1), c.B * f);
    }

    // ---------------- Gestampfte Erde ----------------

    /// <summary>Kachel 0–5 (dunkel, dann hell, je ohne Lagen, dünne und dicke dunkle Lagen), jede in drei Abwandlungen.</summary>
    private static Texel MoreRammed(int k, int px, int py)
    {
        int variant = k % 3, kind = k / 3;
        bool light = kind >= 3;
        var layers = (EarthLayers)((int)EarthLayers.Plain + kind % 3);
        int seed = 15900 + kind * 40 + variant * 7919;
        return layers == EarthLayers.Plain ? PlainRammed(seed, px + 0.5, py + 0.5, light) : RammedLifts(seed, 15960 + kind, px + 0.5, py + 0.5, layers, light);
    }

    /// <summary>In einem Guss gestampft: keine Lagen, nur weiche Wolken, Steinchen und ein paar Löcher vom Schalbrett.</summary>
    private static Texel PlainRammed(int seed, double x, double y, bool light)
    {
        int px = (int)x, py = (int)y;
        (double R, double G, double B) c = light ? (182, 152, 114) : (122, 96, 73);
        double tone = Grain(seed, px, py) * 0.8 + Fbm(seed + 2, x, y, 16) * 13 + Fbm(seed + 3, x, y, 8) * 6;
        var stone = Cells(seed + 7, x, y, 8);
        double size = 0.6 + Hashing.Unit(seed, stone.Id, 0, 8) * 1.2, pick = Hashing.Unit(seed, stone.Id, 0, 9);
        if (stone.D1 < size && pick < 0.3)
        {
            double lit = (stone.Cx - x + stone.Cy - y) * 9 + (Hashing.Unit(seed, px, py, 10) - 0.5) * 8, up = light ? 24 : 0;
            return Rgb(140 + up + lit, 128 + up + lit, 113 + up * 0.8 + lit);
        }
        if (stone.D1 < 0.9 && pick > 0.93) tone -= 30;
        double k = 1 + tone / 125;
        return Rgb(c.R * k, c.G * k, c.B * k);
    }

    // ---------------- Genähtes Leder ----------------

    /// <summary>Vier Lederfelder, an den Stößen eingeschlagen und mit hellem Garn im Sattlerstich vernäht. Die Naht läuft über den Blockrand weiter.</summary>
    private static Texel StitchedLeather(int x, int y)
    {
        const int seed = 16100;
        double px = x + 0.5, py = y + 0.5;
        int hx = x % 16, hy = y % 16, field = x / 16 + y / 16 * 2;
        // das Feld ist gepolstert: von der Naht her gewölbt, das Licht kommt von links oben
        double wx = (hx - 8) / 8.0, wy = (hy - 8) / 8.0, bulge = (1 - wx * wx * wx * wx) * (1 - wy * wy * wy * wy);
        double slope = -(wx * wx * wx + wy * wy * wy);
        double tone = (Hashing.Unit(seed, field, 0, 1) - 0.5) * 14 + Fbm(seed + 2, px, py, 16) * 16 + Fbm(seed + 3, px, py, 8) * 8 + (Hashing.Unit(seed, x, y, 4) - 0.5) * 6 + bulge * 14 + slope * 15 - 8;
        var pore = Cells(seed + 5, px, py, 4);
        double rim = pore.D2 - pore.D1;
        tone += rim < 0.5 ? -9 : rim > 2 ? 4 : 0; // Narbe des Leders
        if (Value(seed + 7, px * 0.8 + py * 0.5, py * 0.4, 8) > 0.72) tone -= 8; // eine Falte
        if (hx == 0 || hy == 0) return Rgb(50 + tone * 0.2, 35 + tone * 0.15, 25 + tone * 0.1); // Naht zwischen zwei Stücken
        int left = hx, top = hy, right = 16 - hx, low = 16 - hy, edge = System.Math.Min(System.Math.Min(left, right), System.Math.Min(top, low));
        if (edge == 1) tone -= 14; // zur Naht hin eingezogen
        if (edge == 2)
        {
            int along = System.Math.Min(left, right) == 2 ? hy : hx;
            if (along % 3 == 1) return Rgb(170 + tone * 0.5, 143 + tone * 0.45, 102 + tone * 0.4); // gewachster Faden
            tone -= along % 3 == 0 ? 13 : 7; // Stichloch
        }
        double k = 1 + tone / 125;
        return Rgb(116 * k, 80 * k, 54 * k);
    }

    // ---------------- Papyruswurzel ----------------

    /// <summary>Braune, schuppige Haut des Wurzelstocks mit Ringen und Faserresten.</summary>
    private static Texel RootSkin(int x, int y)
    {
        const int seed = 16200;
        int ring = (y + (int)(Value(seed, x + 0.5, 0.5, 8) * 2) + 32) % 8;
        double light = (ring == 0 ? -26 : ring == 1 ? 14 : 0) + (Hashing.Unit(seed, x, y / 2, 1) - 0.5) * 20 + Fbm(seed + 2, x + 0.5, y + 0.5, 8) * 12;
        double k = 1 + light / 120;
        return Hashing.Unit(seed, x, y / 5, 3) < 0.06 ? Rgb(178 * k, 150 * k, 104 * k) : Rgb(120 * k, 82 * k, 52 * k);
    }

    /// <summary>Schnittfläche: heller, stärkehaltiger Kern mit Fasern.</summary>
    private static Texel RootCut(int x, int y)
    {
        const int seed = 16210;
        double dx = x - 15.5, dy = y - 15.5, r = System.Math.Sqrt(dx * dx + dy * dy), light = (Hashing.Unit(seed, x, y, 1) - 0.5) * 14 + System.Math.Sin(r * 1.5) * 6;
        if (Hashing.Unit(seed, x / 2, y / 2, 2) < 0.1) light -= 22;
        double k = 1 + light / 120;
        return r > 14 ? Rgb(150 * k, 110 * k, 70 * k) : Rgb(226 * k, 206 * k, 164 * k);
    }

    // ---------------- Ganzer Fisch vom Feuer ----------------

    /// <summary>Knusprige Haut: goldbraune Schuppen, der Rücken dunkler, schräge Röststreifen vom Spieß.</summary>
    private static Texel CrispFish(int x, int y)
    {
        const int seed = 16220;
        int row = y / 4, sx = (x + (row & 1) * 2) % 4, sy = y % 4;
        double light = (sx == 0 || sy == 3 ? -16 : sy == 0 ? 12 : 0) + (Hashing.Unit(seed, (x + (row & 1) * 2) / 4, row, 1) - 0.5) * 22 + (Hashing.Unit(seed, x, y, 2) - 0.5) * 12;
        light += y < 10 ? -26 + y * 1.6 : y > 22 ? 14 : 0;
        if ((x + y) % 16 is 4 or 5) light -= 44;
        double k = 1 + light / 120;
        return Rgb(186 * k, 128 * k, 66 * k);
    }

    /// <summary>Flossen und Schwanz: dunkel geröstet, mit Strahlen.</summary>
    private static Texel CrispFin(int x, int y)
    {
        const int seed = 16230;
        double k = 1 + ((x % 4 == 0 ? 26 : x % 4 == 2 ? -18 : 0) + (Hashing.Unit(seed, x, y, 1) - 0.5) * 22) / 120.0;
        return Rgb(126 * k, 80 * k, 44 * k);
    }

    // ---------------- Bier, Maische und Brand ----------------

    /// <summary>Spiegel eines Gebräus: Brand und Wein klar mit Glanzfleck, auf dem Bier Schaumblasen, auf der Maische quillt der Schrot.</summary>
    private static Texel BrewSurface(int k, int x, int y)
    {
        var ((r, g, b), foam, grist) = GrainBrews.SurfaceOf(k);
        int seed = 16300 + k;
        double n = Hashing.Unit(seed, x, y, 1), h = Hashing.Unit(seed, x / 2, y / 2, 2), wave = Fbm(seed + 3, x + 0.5, y + 0.5, 8);
        bool shine = y is 13 or 14 && x is >= 13 and <= 16 || y == 15 && x is 14 or 15;
        if (foam)
        {
            if (shine) return Rgb(255, 253, 244);
            if (h < 0.17) return Rgb(r + n * 14, g + n * 14, b + n * 10); // zwischen den Blasen schimmert das Bier
            double light = h > 0.78 ? 1.05 : 0.93 + n * 0.12;
            return Rgb((226 + r * 0.1) * light, (212 + g * 0.1) * light, (188 + b * 0.1) * light);
        }
        if (grist)
        {
            if (h > 0.86) return Rgb(r * 0.62, g * 0.58, b * 0.52);                          // Schale
            if (h < 0.2) return Rgb(r * 1.12 + 10, g * 1.12 + 10, b * 1.12 + 12);            // aufgequollener Schrot
            if (Hashing.Unit(seed, x / 3, y / 3, 4) > 0.9 && (x % 3 != 1 || y % 3 != 1)) return Rgb(r + 34, g + 34, b + 34); // Gärblase
            double v = 0.92 + wave * 0.2 + n * 0.08;
            return Rgb(r * v, g * v, b * v);
        }
        if (shine) return Rgb(255, 255, 250);
        double tone = 0.94 + wave * 0.16 + n * 0.05 - ((x - y + 64) % 19 < 2 ? 0.05 : 0);
        return Rgb(r * tone, g * tone, b * tone);
    }
}

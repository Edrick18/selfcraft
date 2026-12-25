using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Kacheln der Gruppe „Ausrüstung“: 0–39 Oberflächen, ab 40 Symbole (nur, wo das aus dem Modell gezeichnete nicht reicht).</summary>
public static partial class TextureAtlas
{
    private static Texel? OutfitTexel(int k, int px, int py)
    {
        double x = px + 0.5, y = py + 0.5;
        int seed = 9400 + k * 173;
        double n = Hashing.Unit(seed, px, py, 1) * 2 - 1;
        switch (k)
        {
            case Outfit.TileCase: // Kunststoff, sandfarben, fein genarbt
                return Tone((206, 194, 164), Fbm(seed, x, y, 8) * 5 + n * 3.5 + ((px + py * 3) % 5 == 0 ? -4 : 0));
            case Outfit.TileCaseDark: // Kunststoff, anthrazit
                return Tone((56, 59, 66), Fbm(seed, x, y, 8) * 4 + n * 3 + ((px * 3 + py) % 7 == 0 ? 5 : 0));
            case Outfit.TileRubber: // Gummi mit Riffeln
                return Tone((37, 36, 38), n * 2.5 + ((py >> 1) % 2 == 0 ? 8 : -5) + ((px & 7) == 0 ? -6 : 0));
            case Outfit.TileSeam: // Naht ohne Strom: dunkles Garn
                return Tone((84, 44, 42), n * 4 + ((px + py) % 4 < 2 ? 14 : -6));
            case Outfit.TileScreen:
                return OutfitScreen(seed, x, y, n);
            case Outfit.TileAccent: // Signalorange, matt
                return Tone((188, 110, 62), Fbm(seed, x, y, 8) * 6 + n * 5 + ((px ^ py) % 9 == 0 ? 7 : 0));
            case Outfit.TileSteel: // gebürsteter Edelstahl, Schliff längs
                return Tone((168, 174, 180), (Hashing.Unit(seed, px, 0, 3) - 0.5) * 26 + Value(seed, x, y, 16) * 8 + n * 4);
            case Outfit.TileLens: // Linse: Glas mit Facetten; leuchten sieht man sie nur an der Figur (PlayerModel.Headlamp.cs)
            {
                double facet = ((px >> 1) + (py >> 1)) % 2 == 0 ? 1 : -1, glint = (px - py + 64) % 16 < 2 ? 1 : 0;
                return Rgb(126 + facet * 10 + glint * 70 + n * 4, 146 + facet * 10 + glint * 66 + n * 4, 160 + facet * 9 + glint * 60 + n * 4);
            }
            case Outfit.TileStrap: // Gummiband, gewebt, in der Mitte ein oranger Streifen
            {
                double weave = ((px + (py >> 1)) & 3) < 2 ? 7 : -5;
                int my = py & 3;
                return py is >= 15 and < 17 ? Tone((214, 112, 40), weave + n * 4) : Tone((60, 66, 78), weave + n * 3 + (my == 0 ? -5 : 0));
            }
            case Outfit.TileBlanket: // Wolldecke, weinrot mit eingewebten Rauten
            {
                int d = (System.Math.Abs((px & 15) - 8) + System.Math.Abs((py & 15) - 8)) & 7;
                return Woven(seed, px, py, d == 0 ? (164, 118, 96) : (126, 67, 60), twill: true);
            }
            case Outfit.TileSeamLit: // derselbe Draht, warm: glüht orange
                return Rgb(255, 150 + System.Math.Sin(x * System.Math.PI / 4) * 14 + n * 10, 62 + n * 12);
            case Outfit.TileMattress: // Drell: blaue Streifen auf Weiß, längs und quer gleich breit
                return Ticking(seed, px, py);
            case Outfit.TileSheet: // Laken: feines, helles Gewebe
                return Woven(seed, px, py, (220, 213, 196), wear: 0.7);
            case Outfit.TileBedWood: // helle Eiche, geölt
            {
                double line = y + Value(seed + 1, x, y, 16) * 2.2;
                double fibre = (Hashing.Unit(seed, Wrap((int)System.Math.Floor(line * 1.6), 51), 0, 4) - 0.5) * 24;
                return Rgb(188 + fibre + n * 4, 150 + fibre * 0.9 + n * 4, 102 + fibre * 0.7 + n * 3);
            }
            case Outfit.TileComfort: // Polsterstoff, salbeigrün meliert
                return Tone((126, 142, 122), n * 9 + (((px + py) & 3) == 0 ? 10 : ((px - py) & 3) == 0 ? -8 : 0) + Fbm(seed, x, y, 8) * 4);
            case Outfit.TileComfortFrame: // Bezug des Gestells, grobes Leinen in Schiefer
                return Tone((84, 92, 98), n * 6 + ((px & 1) == 0 ? 6 : -6) + ((py & 3) == 0 ? -6 : 2));
            case Outfit.TileDialOff: // Skala des Reglers, dunkel
            case Outfit.TileDialOn:
            {
                bool lit = k == Outfit.TileDialOn, mark = (px % 4 == 1 && (py & 3) < 2);
                return lit ? mark ? Rgb(120, 40, 14) : Rgb(255, 186 + n * 8 - (py & 7) * 5, 92 + n * 8) : mark ? Rgb(214, 208, 190) : Tone((64, 58, 56), n * 4);
            }
            case Outfit.TileShade: // Lampenschirm, cremefarbenes Leinen
            case Outfit.TileShadeLit:
            {
                bool lit = k == Outfit.TileShadeLit;
                double weave = ((px & 1) == 0 ? 4 : -4) + ((py & 1) == 0 ? 3 : -3);
                return lit ? Rgb(255, 232 + weave, 176 + weave * 2 + n * 5) : Rgb(208 + weave + n * 4, 196 + weave + n * 4, 168 + weave + n * 4);
            }
            case Outfit.TileGauge: // Zifferblatt der Druckanzeige: weiß, Teilstriche im Kreis, ein roter Bogen
            {
                double dx = (px + 16) % 32 + 0.5 - 16, dy = py + 0.5 - 4.1, d = System.Math.Sqrt(dx * dx + dy * dy);
                if (d is > 0.9 and < 1.5 && dx > 0.3 && dy < 0) return Rgb(204, 54, 40);
                return Tone((238, 236, 224), n * 3 - d * 1.2 + (((px + py) & 7) == 0 ? -26 : 0));
            }
            case Outfit.TileHose: // Druckschlauch: rotes Gummi mit Stoffeinlage
                return Tone((150, 44, 38), n * 4 + (((px + py) % 6) < 2 ? 22 : 0) + (((px - py + 36) % 6) < 1 ? -18 : 0));
            case Outfit.TileLine: // gelbe geflochtene Leine
            {
                int m = (px + py * 2) & 7;
                return Tone((230, 190, 52), n * 5 + (m < 2 ? -46 : m < 4 ? 10 : 0));
            }
            case Outfit.TileStock: // Nussbaum, geölt, mit Fischhaut
            {
                double line = x + Value(seed + 1, x, y, 16) * 2.6;
                double fibre = (Hashing.Unit(seed, Wrap((int)System.Math.Floor(line * 1.4), 45), 0, 4) - 0.5) * 26;
                return Rgb(118 + fibre + n * 4, 76 + fibre * 0.8 + n * 3, 46 + fibre * 0.6 + n * 3);
            }
            case Outfit.TileDartGlass: // Glaskolben mit türkisem Mittel und Teilstrichen
                return (py & 3) == 0 && (px & 3) < 2 ? Rgb(232, 244, 240) : Rgb(74 + n * 5, 188 + n * 6 + (px & 7) * 3, 182 + n * 6);
            case Outfit.TileTuft: // Wollbüschel, rot und orange
                return Tone(Hashing.Unit(seed, px, py >> 2, 5) < 0.35 ? (242, 138, 44) : (212, 52, 40), n * 14);
            case Outfit.TileGelHem: // Leinensaum mit Steppnaht
            {
                bool stitch = (px & 7) is 3 or 4 && (py & 7) is 3 or 4;
                return stitch ? Rgb(92, 128, 140) : Tone((214, 214, 200), n * 5 + ((px & 1) == (py & 1) ? 4 : -4));
            }
            case Outfit.TileGel: // Gel, warm: türkis und klar, mit Bläschen
            case Outfit.TileGelCold: // durchgekühlt: heller, Eisblumen
            {
                var cell = Cells(seed, x, y, 8);
                if (k == Outfit.TileGelCold)
                {
                    double ray = System.Math.Abs(System.Math.Sin(System.Math.Atan2(y - cell.Cy, x - cell.Cx) * 3)), ice = ray < 0.28 && cell.D1 < 5 ? 34 : 0;
                    return Tone((176, 214, 236), ice + n * 6 - cell.D1 * 2.5);
                }
                double bubble = cell.D1 < 1.3 ? 46 : cell.D1 < 1.9 ? -14 : 0;
                return Tone((66, 162, 166), bubble + Fbm(seed, x, y, 16) * 12 + n * 3);
            }
            case Outfit.TileCan: // weiß lackiertes Blech
                return Tone((232, 234, 232), Value(seed, x, y, 16) * 4 + n * 1.6 + ((px & 15) == 3 ? 8 : (px & 15) == 12 ? -10 : 0));
            case Outfit.TileCanLabel: // Schriftband: grün, darauf ein weißes Kreuz (Mitte des Modells: 16 | 19)
            {
                double dx = System.Math.Abs(x - 16), dy = System.Math.Abs(y - 19);
                if (dx < 1.1 && dy < 3.2 || dy < 1.1 && dx < 3.2) return Rgb(246, 248, 242);
                if (py is 14 or 24) return Rgb(214, 232, 212);
                return Tone((46, 138, 92), n * 4 + Fbm(seed, x, y, 8) * 4);
            }
            case Outfit.TileCap: // Sprühkopf, blaugrün
                return Tone((36, 104, 112), n * 3 + ((px & 3) == 0 ? -12 : 5));
            case Outfit.TileLed: // Leuchtdiode, grün
                return Rgb(126 + n * 14, 255, 122 + n * 14 + (((px + py) & 3) == 0 ? 60 : 0));
            case Outfit.TileBrassRing: // Messing, gedreht
                return Tone((206, 166, 82), ((py & 1) == 0 ? 10 : -10) + n * 5 + Value(seed, x, y, 8) * 8);
            case Outfit.TilePillow: // Kissen: weiß mit feinem blauen Rand-Karo
                return Woven(seed, px, py, (px & 15) == 7 || (py & 15) == 7 ? (180, 184, 186) : (222, 217, 204), wear: 0.7);
            case Outfit.TileClock: // Ziffern des Weckers
                return Rgb(120 + n * 10, 236 + n * 8, 255);
            case Outfit.TileClockOff: // sein dunkles Glas
                return Tone((20, 26, 34), n * 2 + ((px - py + 64) % 16 < 3 ? 14 : 0));
            case Outfit.TileTank: // Druckflasche: Petrol, mit gelbem Band
            {
                int band = (py + 6) & 15;
                return band < 2 ? Tone((232, 188, 56), n * 5) : Tone((34, 102, 122), n * 4 + Fbm(seed, x, y, 8) * 6 + ((px & 15) == 9 ? 26 : 0));
            }
            default: return null;
        }
    }

    /// <summary>
    /// Der Schirm des Erzscanners, wie er in Bildern und in fremden Händen aussieht: grüne Ringe und ein paar Punkte. In der eigenen Hand liegt der
    /// echte Schirm darüber. Mitte des Schirms auf der Kachel: 16 | 11,4 (<see cref="Models.ScannerScreen"/>).
    /// </summary>
    private static Texel OutfitScreen(int seed, double x, double y, double n)
    {
        double dx = x - 16, dy = y - 11.4, d = System.Math.Sqrt(dx * dx + dy * dy);
        foreach (var (px, py, r, g, b) in ((double, double, int, int, int)[])[(13.5, 8.5, 255, 146, 70), (19.5, 9.5, 255, 214, 90), (18.5, 14.5, 120, 200, 255)])
            if (System.Math.Abs(x - px) < 0.9 && System.Math.Abs(y - py) < 0.9) return Rgb(r, g, b);
        if (d < 0.9) return Rgb(214, 255, 220);
        double ring = System.Math.Abs(d - 3) < 0.45 || System.Math.Abs(d - 5.8) < 0.5 ? 1 : 0;
        return Rgb(12 + ring * 34 + n * 2, 40 + ring * 96 + n * 3, 30 + ring * 56 + n * 2);
    }
}

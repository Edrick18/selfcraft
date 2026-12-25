using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Kacheln der Gruppe „Angeln“: 0–39 Oberflächen, ab 40 Symbole (nur, wo das aus dem Modell gezeichnete nicht reicht).</summary>
public static partial class TextureAtlas
{
    private static Texel? AnglingTexel(int k, int px, int py)
    {
        double x = px + 0.5, y = py + 0.5;
        int seed = 9800 + k * 191;
        double n = Hashing.Unit(seed, px, py, 1) * 2 - 1;
        switch (k)
        {
            case Angling.TileWicker: // geschälte Weide, honigfarben, hier und da ein Auge
            case Angling.TileWickerRim: // Weide mit Rinde, rötlich braun
            case Angling.TileWickerInside: // im Schatten des Korbs
            {
                var tone = k == Angling.TileWicker ? (158, 131, 94) : k == Angling.TileWickerRim ? (118, 89, 65) : (84, 66, 48);
                double bud = Cells(seed, x, y, 16).D1;
                return Tone(tone, Fbm(seed, x, y, 8) * 18 + n * 11 + (((px + py) & 3) == 0 ? -15 : 5) + (bud < 1.4 ? -40 : bud < 2.4 ? 14 : 0));
            }
            case Angling.TileCork: // Kork mit dunklen Poren
            {
                var pore = Cells(seed, x, y, 8);
                return Tone((198, 150, 98), Fbm(seed, x, y, 8) * 12 + n * 7 + (pore.D1 < 1.5 ? -52 : pore.D1 < 2.3 ? -14 : 0));
            }
            case Angling.TileFloatCap: // Ocker, an den Kanten schon abgerieben
            {
                double worn = Fbm(seed, x, y, 8);
                return worn > 0.36 ? Tone((206, 140, 102), n * 6) : Tone((192, 46, 32), worn * 14 + n * 6);
            }
            case Angling.TileLine: // gedrehte Schnur aus Bast
                return Tone((214, 200, 162), n * 5 + (((px + py * 2) & 7) < 2 ? -44 : ((px + py * 2) & 7) < 5 ? 8 : -6));
            case Angling.TileRodWood: // Haselrinde: glatt, mit hellen Tupfen quer
            {
                double line = x + Value(seed + 1, x, y, 16) * 2.2, fibre = (Hashing.Unit(seed, Wrap((int)System.Math.Floor(line * 1.4), 45), 0, 4) - 0.5) * 16;
                bool lenticel = Hashing.Unit(seed, px >> 2, py, 7) < 0.09;
                return Tone((132, 92, 58), fibre + n * 5 + Fbm(seed, x, y, 16) * 10 + (lenticel ? 44 : 0));
            }
            case Angling.TileRodEnd: // frisch geschnittenes Holz
            {
                double d = System.Math.Sqrt((x % 8 - 4) * (x % 8 - 4) + (y % 8 - 4) * (y % 8 - 4));
                return Tone((222, 190, 138), n * 5 + (d % 1.6 < 0.7 ? -16 : 4));
            }
            case Angling.TileBinding: // Bast, eng gewickelt
                return Tone((186, 156, 104), n * 6 + ((py & 1) == 0 ? 10 : -26) + (((px + (py >> 1) * 3) & 7) == 0 ? -12 : 0));
            case Angling.TileWorm: // rosig, mit Ringen
                return Tone((196, 108, 102), n * 6 + (px % 3 == 0 ? -30 : px % 3 == 1 ? 12 : 0) + Value(seed, x, y, 16) * 8);
            case Angling.TileWormBand: // der hellere Gürtel
                return Tone((226, 154, 134), n * 5 + (px % 4 == 0 ? -14 : 4));
            case Angling.TileHook: // Knochen, poliert
                return Tone((232, 222, 194), n * 4 + Fbm(seed, x, y, 8) * 8 + ((px * 5 + py) % 13 == 0 ? -20 : 0));
            case Angling.TileFeather: // Gänsefeder: Fahne mit Strichen schräg zum Kiel
                return Tone((238, 236, 228), n * 3 + (((px * 2 + py) & 3) == 0 ? -22 : 3));
            case Angling.TileFeatherTip: // Spitze, rot gefärbt
                return Tone((232, 78, 30), n * 6 + (((px * 2 + py) & 3) == 0 ? -26 : 6));
            case Angling.TileCopper: // Reif aus Kupfer, stellenweise grün
            {
                double patina = Fbm(seed, x, y, 8);
                return patina > 0.3 ? Tone((98, 142, 116), n * 7) : Tone((190, 104, 62), patina * 18 + n * 6 + ((px * 3 + py) % 11 == 0 ? 26 : 0));
            }
            case Angling.TileFishSide: // helle Schuppen, sie heben sich im Wasser ab
                return Tone((240, 232, 200), n * 5 + (((px & 3) == ((py >> 1) & 1) * 2) ? -24 : 6) + (py % 2 == 0 ? 8 : 0));
            case Angling.TileFishBack: // dunkler Rücken, braun
                return Tone((74, 62, 40), n * 6 + (((px & 3) == ((py >> 1) & 1) * 2) ? -14 : 4));
            case Angling.TileDough:
                return Tone((232, 212, 168), n * 4 + Fbm(seed, x, y, 8) * 9);
            case Angling.TileMeat: // rohes Fleisch mit Fettadern
                return Value(seed + 5, x, y, 8) > 0.42 ? Tone((226, 180, 160), n * 5) : Tone((166, 48, 42), n * 6 + Fbm(seed, x, y, 8) * 12);
            case Angling.TileStone: // Feldstein
                return Tone((122, 122, 116), Fbm(seed, x, y, 16) * 22 + n * 9 + (Cells(seed, x, y, 8).D1 < 1 ? -22 : 0));
            case Angling.TileAsh: // geschabte Esche: hell, die Maserung läuft längs
            {
                double fibre = (Hashing.Unit(seed, Wrap((int)System.Math.Floor((x + Value(seed + 1, x, y, 16) * 1.6) * 1.2), 39), 0, 4) - 0.5) * 20;
                return Tone((212, 184, 134), fibre + n * 4 + Fbm(seed, x, y, 16) * 8);
            }
            case Angling.TileThread: // rotes Garn, Windung an Windung
                return Tone((158, 34, 30), n * 6 + ((py & 1) == 0 ? 16 : -28) + (((px + py * 3) & 7) == 0 ? 14 : 0));
            case Angling.TileBrightCopper: // blankes Kupfer mit hellen Kratzern
                return Tone((214, 122, 74), Fbm(seed, x, y, 8) * 16 + n * 5 + ((px * 5 + py * 2) % 13 == 0 ? 30 : 0) + (((px + py) & 7) < 2 ? 12 : -4));
            case Angling.TileCane: // gesplisstes Rohr, lackiert: Leimfugen längs, darauf ein Glanzstreif
            {
                int strip = px % 8;
                return Tone((196, 142, 62), n * 5 + Fbm(seed, x, y, 16) * 12 + (strip == 0 ? -46 : strip is 3 or 4 ? 26 : 0));
            }
            case Angling.TileCaneKnot:
                return Tone((116, 72, 32), n * 7 + ((py & 3) == 0 ? 18 : -6));
            case Angling.TileBrass: // gegossene Bronze, von Händen poliert
                return Tone((194, 150, 70), Fbm(seed, x, y, 8) * 18 + n * 5 + ((px * 3 + py * 7) % 17 == 0 ? 34 : 0));
            case Angling.TileGear: // Eisen, in den Ecken Öl
            {
                double oil = Fbm(seed, x, y, 8);
                return Tone((116, 118, 126), oil * 20 + n * 7 + (oil < -0.3 ? -34 : 0) + (((px + py * 2) & 7) == 0 ? 22 : 0));
            }
            case Angling.TileReelSide: // Platte der Rolle: gebürstete Bronze mit eingravierten Bögen
            {
                double d = System.Math.Sqrt((x % 16 - 8) * (x % 16 - 8) + (y % 16 - 8) * (y % 16 - 8));
                return Tone((178, 132, 60), n * 5 + (d % 4 < 0.9 ? -40 : d % 4 < 1.8 ? 18 : 0) + (((px + py) & 3) == 0 ? 6 : 0));
            }
            case Angling.TileFineLine: // feine, geölte Schnur, dicht gewickelt
                return Tone((84, 92, 70), n * 5 + ((px & 1) == 0 ? 16 : -18) + ((py & 7) == 0 ? 10 : 0));
            case Angling.TileSteel: // blau angelassener Stahl, an den Kanten strohgelb
            {
                double heat = Value(seed, x, y, 16);
                return heat > 0.52 ? Tone((118, 96, 92), n * 5) : Tone((58, 72, 108), heat * 26 + n * 5 + (((px * 3 + py) & 15) == 0 ? 26 : 0));
            }
            case Angling.TileSteelBright: // blanker Stahl, geschliffen
                return Tone((178, 186, 194), n * 5 + ((py & 3) == 0 ? -18 : 5) + ((px * 5 + py * 3) % 19 == 0 ? 30 : 0));
            case Angling.TileSinker: // stumpfes Zinn mit Dellen
            {
                var dent = Cells(seed, x, y, 8);
                return Tone((142, 146, 150), Fbm(seed, x, y, 8) * 16 + n * 6 + (dent.D1 < 1.4 ? -36 : dent.D1 < 2.4 ? 14 : 0));
            }
            case Angling.TileBell: // helle Glockenbronze
                return Tone((226, 178, 72), Fbm(seed, x, y, 8) * 14 + n * 4 + ((py & 7) == 0 ? -38 : 0) + ((px * 3 + py) % 11 == 0 ? 24 : 0));
            case Angling.TileBellMouth:
                return Tone((52, 38, 20), n * 6);
            case Angling.TileLeather: // dunkles Leder, schräg gewickelt
                return Tone((92, 56, 36), n * 6 + Fbm(seed, x, y, 8) * 10 + (((px + py * 2) & 7) == 0 ? -34 : ((px + py * 2) & 7) == 1 ? 18 : 0));
            case Angling.TileSpinner: // getriebenes Kupfer, spiegelblank: jeder Hammerschlag ein Lichtfleck
            case Angling.TileSpinnerBronze:
            {
                var blow = Cells(seed, x, y, 8);
                return Tone(k == Angling.TileSpinner ? (232, 132, 78) : (222, 174, 84), n * 4 + (blow.D1 < 1.3 ? 46 : blow.D1 < 2.6 ? 12 : -16));
            }
            case Angling.TileTuft: // rot gefärbte Federfasern
                return Tone((204, 34, 32), n * 8 + ((px & 1) == 0 ? 14 : -22));
            default: return null;
        }
    }
}

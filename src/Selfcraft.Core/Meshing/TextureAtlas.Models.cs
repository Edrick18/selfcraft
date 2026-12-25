using Selfcraft.Core.Gen;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Bilder aus Vintage-Treue 4 und 5: Segeltuch, Segel, Leinen, Eisen für den großen Rotor, Asche, Flammen, Glut, verkohltes Holz, Mühlstein.</summary>
public static partial class TextureAtlas
{
    private static (byte R, byte G, byte B, byte A) ModelPixel(int tile, int x, int y, double n, double n2)
    {
        switch (tile)
        {
            case BlockRegistry.TileSailCloth:
                // Leinen: hell, feines Gewebe aus Kett- und Schussfäden
                return Shade(224, 214, 188, n * 6 + ((x + y) % 2 == 0 ? 6 : -4) + (y % 4 == 0 ? -8 : 0));
            case BlockRegistry.TileSailItem:
            case BlockRegistry.TileLargeSailItem:
            {
                // Segel am Holm: Holz links, Tuch rechts; große Segel breiter mit Randholm
                bool large = tile == BlockRegistry.TileLargeSailItem;
                int right = large ? 14 : 12;
                if (y < 1 || y > 14) return Clear;
                if (x is 2 or 3) return Shade(150, 110, 66, n * 8);
                if (x < 4 || x > right) return Clear;
                if (large && x == right) return Shade(150, 110, 66, n * 8);
                if (y % 5 == 2) return Shade(140, 102, 60, n * 8);
                return Shade(224, 214, 188, n * 6 + ((x + y) % 2 == 0 ? 6 : -4));
            }
            case BlockRegistry.TileLinen:
            {
                // gefaltetes Tuch
                if (y < 4 || y > 12 || x < 2 || x > 13) return Clear;
                return Shade(222, 210, 180, n * 6 + (y == 4 || y == 8 ? 14 : 0) + (y == 7 || y == 12 ? -18 : 0) + (x + y) % 2 * 4);
            }
            case BlockRegistry.TileQuernStone:
            {
                // Mühlstein (Vintage-Treue 5): grauer, körniger Stein mit eingehauenen Mahlrillen
                bool groove = (x + 2 * y) % 7 == 0;
                return Shade(114, 110, 105, n * 14 + n2 * 8 + (groove ? -24 : 0));
            }
            case BlockRegistry.TileQuernRunner:
            {
                // Läuferstein: heller als der Bodenstein, grob gepickt
                bool pit = Hashing.Unit(402, x, y, 1) < 0.1;
                return Shade(170, 164, 153, n * 12 + n2 * 8 + (pit ? -30 : 0));
            }
            case BlockRegistry.TileQuernGrain:
                return Shade(214, 172, 80, n * 18 + n2 * 10 + ((x + y * 2) % 3 == 0 ? -36 : 0));
            case BlockRegistry.TileQuernFlour:
                return Shade(236, 228, 204, n * 7 + n2 * 5);
            case BlockRegistry.TileRotorIron:
            {
                // dunkles, geschmiedetes Eisen mit Nieten
                bool rivet = x % 8 == 2 && y % 8 == 2;
                return Shade(76, 74, 78, n * 10 + n2 * 6 + (rivet ? 40 : 0) + (x % 8 == 0 || y % 8 == 0 ? -12 : 0));
            }
            case BlockRegistry.TileAsh:
                return Shade(118, 114, 110, n * 14 + n2 * 8 + (Hashing.Unit(401, x, y, 3) < 0.08 ? -40 : 0));
            case BlockRegistry.TileFlame:
            {
                // Flamme von der Seite: unten breit und gelb, oben schmal und rot, ausgefranst
                double height = 1 - y / 15.0;                     // 0 oben, 1 unten
                double half = 1.5 + 6 * height * (1.1 - height) * 2.2;
                double flicker = (Hashing.Unit(402, x, y / 2, 4) - 0.5) * 2.2;
                if (System.Math.Abs(x - 7.5) > half + flicker || y < 1) return Clear;
                double core = 1 - System.Math.Abs(x - 7.5) / System.Math.Max(1, half);
                int r = 255, g = (int)(90 + 150 * core * height), b = (int)(30 + 60 * core * height * height);
                return Shade(r, g, b, n * 6);
            }
            case BlockRegistry.TileWindmillLargeItem:
            {
                // Eisennabe mit vier Flügeln und breiten Segeln
                int dx = x - 8, dy = y - 8;
                if (System.Math.Abs(dx) <= 1 && System.Math.Abs(dy) <= 1) return Shade(80, 78, 84, n * 8);
                bool armV = System.Math.Abs(dx) == 0 || System.Math.Abs(dx) == 1 && dx < 0;
                bool armH = System.Math.Abs(dy) == 0 || System.Math.Abs(dy) == 1 && dy < 0;
                if (armV || armH) return Shade(140, 102, 60, n * 8);
                bool sail = (dy < -1 && dx > 1 && dx < 7) || (dy > 1 && dx < -1 && dx > -7) || (dx > 1 && dy > 1 && dy < 7) || (dx < -1 && dy < -1 && dy > -7);
                return sail ? Shade(224, 214, 188, n * 6) : Clear;
            }
            case BlockRegistry.TileEmberBed:
            {
                // Asche mit glühenden Stellen
                double glow = Hashing.Unit(403, x, y, 5);
                return glow < 0.3 ? Shade(236, 96 + (int)(glow * 300), 34, n * 10) : Shade(92, 84, 80, n * 14);
            }
            case BlockRegistry.TileCharred:
            {
                // verkohlte Rinde mit Rissen und etwas Glut
                bool crack = (x * 3 + y * 5) % 7 == 0;
                if (crack && Hashing.Unit(404, x, y, 6) < 0.5) return Shade(220, 92, 30, n * 10);
                return Shade(44, 38, 34, n * 12 + (x % 4 == 0 ? -8 : 0));
            }
            // Vintage-Treue 6: Flächen für Töpferware als Modell
            case BlockRegistry.TileFireClayFace:
                // Feuerton roh: hell gelblich-grau
                return Shade(200, 188, 160, n * 8 + n2 * 6 + (y % 5 == 0 ? -6 : 0));
            case BlockRegistry.TileFireBrickFace:
                // Feuerziegel gebrannt: hell ocker, wenige dunkle Körner
                return Shade(224, 196, 138, n * 10 + n2 * 8 + (Hashing.Unit(422, x, y, 7) < 0.08 ? -40 : 0) + (y % 5 == 0 ? -8 : 0));
            case BlockRegistry.TileFiredClay:
                // gebrannter Ton: rötlich, mit dunkleren Brandflecken aus der Grube
                return Shade(170, 98, 62, n * 10 + n2 * 8 + (Hashing.Unit(405, x / 2, y / 2, 7) < 0.12 ? -34 : 0) + (y % 5 == 0 ? -6 : 0));
            case BlockRegistry.TileMealTop:
            {
                // Eintopf oder Brei: braun mit hellen Stücken
                double h = Hashing.Unit(406, x, y, 8);
                return h < 0.18 ? Shade(214, 170, 96, n * 10) : h > 0.9 ? Shade(96, 120, 52, n * 8) : Shade(136, 86, 42, n * 14);
            }
            case BlockRegistry.TileMoltenTop:
            {
                // flüssiges Metall: hell glühend mit dunkler Schlackenhaut
                double h = Hashing.Unit(407, x, y, 9);
                return h < 0.1 ? Shade(120, 70, 40, n * 8) : Shade(255, 176 + (int)(h * 60), 70, n * 10);
            }
            // Vintage-Treue 6, Teil 2: Bilder für das Inventar
            case BlockRegistry.TileLargeGearItem:
            {
                // großes Holzrad mit Zähnen und Speichen
                double dx = x - 7.5, dy = y - 7.5, r = System.Math.Sqrt(dx * dx + dy * dy);
                double a = System.Math.Atan2(dy, dx);
                bool tooth = r >= 6.4 && r < 7.8 && System.Math.Cos(a * 12) > 0.2;
                bool rim = r >= 5 && r < 6.4, hub = r < 1.8;
                bool spoke = r < 5 && (System.Math.Abs(dx) < 0.8 || System.Math.Abs(dy) < 0.8);
                if (hub) return Shade(110, 76, 44, n * 8);
                return rim || tooth || spoke ? Shade(166, 124, 76, n * 10 + (tooth ? -10 : 0)) : Clear;
            }
            case BlockRegistry.TileBrakeItem:
            {
                // Gestell mit Querholz, darunter zwei dunkle Backen um eine Achse
                bool post = (x is 3 or 4 or 11 or 12) && y >= 3 && y <= 14;
                bool bar = y is 2 or 3 && x >= 2 && x <= 13;
                bool shoe = (y is 6 or 7 or 10 or 11) && x >= 5 && x <= 10;
                bool axle = y is 8 or 9 && x >= 1 && x <= 14;
                if (shoe) return Shade(48, 42, 38, n * 8);
                if (axle) return Shade(150, 116, 70, n * 8);
                return post || bar ? Shade(120, 86, 52, n * 10) : Clear;
            }
            case BlockRegistry.TileClutchItem:
            {
                // Sockel mit schrägem Hebel und Eisenknauf
                bool socket = y >= 11 && y <= 14 && x >= 3 && x <= 12;
                double lx = 7.5 + (10.5 - y) * 0.45;
                bool lever = y >= 2 && y <= 10 && System.Math.Abs(x - lx) < 1;
                bool knob = y >= 1 && y <= 3 && System.Math.Abs(x - (7.5 + 8.5 * 0.45)) < 1.6;
                if (knob) return Shade(80, 78, 84, n * 8);
                if (lever) return Shade(120, 86, 52, n * 10);
                return socket ? Shade(166, 124, 76, n * 10) : Clear;
            }
            case BlockRegistry.TileDistributorItem:
            {
                // Alles bewegt sich, Teil 3: Holzrahmen, in der Mitte ein Zahnrad, an allen vier Seiten ein Wellenstummel
                double dx = x - 7.5, dy = y - 7.5, r = System.Math.Sqrt(dx * dx + dy * dy);
                bool frame = (x is 2 or 13 && y >= 2 && y <= 13) || (y is 2 or 13 && x >= 2 && x <= 13);
                bool stub = (x is 7 or 8 && (y < 2 || y > 13)) || (y is 7 or 8 && (x < 2 || x > 13));
                bool gear = r < (System.Math.Cos(System.Math.Atan2(dy, dx) * 6) > 0.2 ? 5.2 : 4.2) && r >= 1.4;
                if (stub) return Shade(150, 116, 70, n * 8);
                if (frame) return Shade(120, 86, 52, n * 10);
                return gear ? Shade(166, 124, 76, n * 8 + (r > 4.2 ? 12 : 0)) : Clear;
            }
            case BlockRegistry.TileTransmissionItem:
            {
                // Bretterkasten, durch den die Achse läuft, mit Eisenring
                bool box = x >= 3 && x <= 12 && y >= 3 && y <= 12;
                bool axle = y is 7 or 8 && (x < 3 || x > 12);
                bool ring = x is 7 or 8 && y >= 4 && y <= 11;
                if (ring) return Shade(80, 78, 84, n * 8);
                if (axle) return Shade(150, 116, 70, n * 8);
                return box ? Shade(166, 124, 76, n * 10 + (y % 3 == 0 ? -14 : 0)) : Clear;
            }
            case BlockRegistry.TileCalcinedFlint:
            {
                // Feuerstein, durchs Brennen weißlich und rissig
                double dx = (x - 7.5) / 5.8, dy = (y - 8) / 4.4;
                double rx = dx * 0.8 + dy * 0.6, ry = -dx * 0.6 + dy * 0.8;
                double d = rx * rx + ry * ry * 1.6 + Hashing.Unit(17, x, y, 8) * 0.15;
                if (d > 1) return Clear;
                bool crack = Hashing.Unit(419, x, y, 5) < 0.1;
                return crack ? Shade(150, 146, 150, n * 8) : Shade(216, 212, 206, n * 12 - (d > 0.7 ? 18 : 0));
            }
            case BlockRegistry.TileFlintPowder:
            {
                // Häufchen hellgraues Pulver
                double dx = (x - 7.5) / 6.5, dy = (y - 11) / 4.0;
                if (y < 6 || dx * dx + dy * dy > 1 || y < 11 && System.Math.Abs(x - 7.5) > (y - 5) * 1.3) return Clear;
                return Shade(196, 194, 198, n * 10 + (Hashing.Unit(420, x, y, 3) < 0.2 ? -22 : 0));
            }
            case BlockRegistry.TileFireClay:
            {
                // Klumpen wie Ton, heller und gelblich
                double dx = (x - 7.5) / 5.6, dy = (y - 8.5) / 4.9;
                double d = dx * dx + dy * dy + Hashing.Unit(23, x, y, 9) * 0.12;
                if (d > 1) return Clear;
                return Shade(204, 190, 158, n * 8 - (dx + dy) * 14 + (Hashing.Unit(421, x, y, 2) < 0.08 ? -26 : 0));
            }
            case BlockRegistry.TileRawFireBrick:
            case BlockRegistry.TileFireBrick:
            {
                if (x < 2 || x > 13 || y < 5 || y > 11) return Clear;
                double edge = y == 5 ? 14 : y == 11 ? -18 : 0;
                return tile == BlockRegistry.TileRawFireBrick ? Shade(204, 190, 158, n * 8 + edge) : Shade(222, 196, 140, n * 12 + edge);
            }
            case BlockRegistry.TileLime:
            {
                // Häufchen weißes Pulver
                double dx = (x - 7.5) / 6.5, dy = (y - 11) / 4.0;
                if (y < 6 || dx * dx + dy * dy > 1 || y < 11 && System.Math.Abs(x - 7.5) > (y - 5) * 1.3) return Clear;
                return Shade(232, 230, 220, n * 10 + (Hashing.Unit(408, x, y, 3) < 0.15 ? -18 : 0));
            }
            default:
                return LifePixel(tile, x, y, n, n2);
        }
    }
}

using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Items
{
    /// <summary>
    /// Flächen der Stoffe aus der Natur (<c>Models.Stuffs.cs</c>). Sie liegen im freien Ende der Stoffkacheln
    /// (<see cref="BlockRegistry.FormMaterialTiles"/>), weit hinter den schon gemalten.
    /// </summary>
    public static class StuffParts
    {
        /// <summary>Erste Nummer im Bereich der Stoffkacheln.</summary>
        public const int From = 96;

        public const int Rope = 0, RopeEnd = 1, VineStem = 2, VineLeaf = 3, Resin = 4, ResinBark = 5, ResinScar = 6, Pitch = 7,
            ReedStub = 8, ReedCut = 9, RootSkin = 10, RootRing = 11, RootFlesh = 12, RootRoast = 13,
            Compost = 14, LinseedOil = 15, DryLeaf = 16, Linseed = 17, OilBucket = 18;

        /// <summary>So viele Kacheln hat die Gruppe; dahinter ist der Bereich frei.</summary>
        public const int Count = OilBucket + 1;

        public static int Tile(int k) => BlockRegistry.TileFormMaterial0 + From + k;

        /// <summary>Liegt halb durchsichtig auf der Fläche eines Blocks, statt sie auszuschneiden (Harz auf der Rinde).</summary>
        public static bool IsCover(int tile) => tile == Tile(ResinBark) || tile == Tile(ResinScar);
    }
}

namespace Selfcraft.Core.Meshing
{
    using Selfcraft.Core.Items;

    public static partial class TextureAtlas
    {
        private static Texel? StuffTexel(int k, int x, int y) => k switch
        {
            StuffParts.Rope => RopeTexel(x, y),
            StuffParts.RopeEnd => RopeEndTexel(x, y),
            StuffParts.VineStem => VineStemTexel(x, y),
            StuffParts.VineLeaf => VineLeafTexel(x, y),
            StuffParts.Resin => ResinTexel(x, y),
            StuffParts.ResinBark => ResinBarkTexel(x, y),
            StuffParts.ResinScar => ResinScarTexel(x, y),
            StuffParts.Pitch => PitchTexel(x, y),
            StuffParts.ReedStub => ReedStubTexel(x, y),
            StuffParts.ReedCut => ReedCutTexel(x, y),
            StuffParts.RootSkin => RootSkinTexel(x, y),
            StuffParts.RootRing => RootRingTexel(x, y),
            StuffParts.RootFlesh => RootFleshTexel(x, y),
            StuffParts.RootRoast => RootRoastTexel(x, y),
            StuffParts.Compost => CompostTexel(x, y),
            StuffParts.LinseedOil => PartLiquid(x, y, (206, 150, 30), (168, 114, 16), (250, 222, 130), 9821),
            StuffParts.DryLeaf => DryLeafTexel(x, y),
            StuffParts.Linseed => FdKernels(x, y, 9841, 4, (126, 90, 58), (98, 68, 44), (166, 134, 96), 2.1, 1.5, 1),
            StuffParts.OilBucket => HealDoubled(9851, x, y, (gx, gy, n, _) => WoodenBucket(gx, gy, n, Rgb(206 + n * 8, 156 + n * 8, 40))),
            _ => null,
        };

        /// <summary>Gedrehtes Seil: schräge Litzen, jede in der Mitte hell und zur Kerbe hin dunkel, darauf feine Fasern. Die Kachel läuft an den Rändern ohne Naht weiter.</summary>
        private static Texel RopeTexel(int x, int y)
        {
            int strand = x + y >> 2 & 7; // vier Bildpunkte je Litze: eine Windung ist auf dem Körper nur drei breit
            double round = (x + y & 3) switch { 0 => -44, 1 => 4, 2 => 22, _ => 0 };
            double fibre = MfNoise(9701, x - y + 32 & 31, strand) * 12 + MfNoise(9702, x, y) * 12;
            if (MfUnit(9703, x, y, 2) < 0.03) fibre += 26; // abstehende Faser
            double v = round + fibre;
            return Rgb(166 + v, 138 + v * 0.96, 94 + v * 0.86);
        }

        /// <summary>Das abgeschnittene Ende: drei Litzen dicht beieinander, ausgefranst.</summary>
        private static Texel RopeEndTexel(int x, int y)
        {
            double v = MfNoise(9711, x, y) * 34 + Value(9712, x, y, 4) * 16;
            return Rgb(150 + v, 124 + v, 84 + v);
        }

        /// <summary>Lianenblatt: mattes Dunkelgrün mit hellerer Ader.</summary>
        private static Texel VineLeafTexel(int x, int y)
        {
            double v = MfNoise(9731, x, y) * 16 + Fbm(9732, x + 0.5, y + 0.5, 8) * 14;
            if (x % 8 == 4 || (x + y) % 8 == 0) v += 14;
            return Rgb(74 + v, 98 + v, 48 + v * 0.8);
        }

        /// <summary>Welkes Laub: rostbraun, mit hellerer Ader und dunklen Flecken.</summary>
        private static Texel DryLeafTexel(int x, int y)
        {
            double v = MfNoise(9831, x, y) * 14 + Fbm(9832, x + 0.5, y + 0.5, 8) * 18;
            if (x % 8 == 4 || (x + y) % 8 == 0) v += 18;
            if (Value(9833, x, y, 5) > 0.62) v -= 26;
            return Rgb(150 + v, 82 + v * 0.8, 30 + v * 0.5);
        }

        /// <summary>Harzklumpen: trüber Bernstein, dunkel und satt, mit hellen Schlieren, wo das Licht hindurchscheint, und wenigen eingeschlossenen Rindenkrümeln.</summary>
        private static Texel ResinTexel(int x, int y)
        {
            double v = Fbm(9741, x + 0.5, y + 0.5, 10) * 46 + MfNoise(9742, x, y) * 8;
            if (MfUnit(9743, x, y, 1) < 0.012) return Rgb(96 + v * 0.4, 56 + v * 0.3, 26);
            double glow = Value(9744, x, y * 0.6, 7); // Schlieren laufen quer
            if (glow > 0.5) v += (glow - 0.5) * 90;
            return Rgb(190 + v, 112 + v * 1.05, 24 + v * 0.7);
        }

        /// <summary>Pech: schwarzbraun und zäh verlaufen, mit weichen Glanzstreifen wie auf Teer.</summary>
        private static Texel PitchTexel(int x, int y)
        {
            double fold = Fbm(9771, x + 0.5, y * 1.7 + 0.5, 11), v = fold * 16 + MfNoise(9772, x, y) * 4, shine = Value(9773, x * 0.7, y * 1.6, 6);
            if (shine > 0.34) v += System.Math.Min(1, (shine - 0.34) * 4) * 70;
            return Rgb(40 + v, 24 + v * 0.92, 14 + v * 0.82);
        }

        /// <summary>Stoppel des Rohrkolbens: unten blass, nach oben grün, mit feinen Längsrippen und einem trockenen Saum am Schnitt.</summary>
        private static Texel ReedStubTexel(int x, int y)
        {
            double v = MfNoise(9781, x, y / 3) * 12 + (x % 3 == 0 ? -16 : 5), up = System.Math.Clamp((22 - y) / 14.0, 0, 1); // y 0 ist oben
            return Rgb(166 - up * 62 + v, 160 - up * 26 + v, 104 - up * 44 + v * 0.8);
        }

        /// <summary>Schnittfläche einer Stoppel: helles, luftiges Mark mit kleinen Kammern.</summary>
        private static Texel ReedCutTexel(int x, int y)
        {
            double v = MfNoise(9785, x, y) * 14 - ((x + y) % 3 == 0 ? 26 : 0);
            return Rgb(202 + v, 196 + v, 146 + v);
        }

        /// <summary>Haut des Wurzelstocks: rötlich braun, längs faserig, mit hellen Stellen, an denen der Schlamm abgerieben ist.</summary>
        private static Texel RootSkinTexel(int x, int y)
        {
            double v = MfNoise(9791, x, y / 4) * 20 + Fbm(9792, x + 0.5, y + 0.5, 8) * 16;
            return Value(9793, x, y * 0.5, 7) > 0.35 ? Rgb(196 + v, 158 + v, 112 + v * 0.9) : Rgb(148 + v, 104 + v, 70 + v * 0.9);
        }

        /// <summary>Knoten zwischen den Gliedern und die feinen Wurzelfäden: dunkler und schuppig.</summary>
        private static Texel RootRingTexel(int x, int y)
        {
            double v = MfNoise(9795, x, y) * 18 + (y % 4 == 0 ? -20 : 4);
            return Rgb(116 + v, 80 + v, 54 + v * 0.9);
        }

        /// <summary>Das Innere der Wurzel: weiß und mehlig mit ein paar Fasern.</summary>
        private static Texel RootFleshTexel(int x, int y)
        {
            double v = MfNoise(9797, x, y) * 9 - (MfUnit(9798, x / 2, y, 0) < 0.08 ? 28 : 0);
            return Rgb(228 + v, 214 + v, 178 + v);
        }

        /// <summary>Geröstet: goldbraun mit dunklen Stellen, wo sie in der Glut lag.</summary>
        private static Texel RootRoastTexel(int x, int y)
        {
            double burnt = Value(9801, x, y, 4), v = MfNoise(9802, x, y / 2) * 14 + Fbm(9803, x + 0.5, y + 0.5, 6) * 14;
            return burnt > 0.36 ? Rgb(74 + v, 44 + v * 0.8, 26 + v * 0.6) : burnt > 0.12 ? Rgb(124 + v, 70 + v, 32 + v * 0.8) : Rgb(168 + v, 100 + v, 46 + v * 0.8);
        }

        /// <summary>Reifer Kompost: dunkle, krümelige Erde mit halb verrotteten Halmen, Blattresten und hellen Eierschalen.</summary>
        private static Texel CompostTexel(int x, int y)
        {
            double crumb = MfUnit(9811, x / 2, y / 2, 0), v = (crumb - 0.5) * 26 + MfNoise(9812, x, y) * 9 + Fbm(9813, x + 0.5, y + 0.5, 9) * 14;
            if (crumb < 0.12) v -= 16; // Fugen zwischen den Krümeln
            if (MfUnit(9814, x, y, 1) < 0.003) return Rgb(176 + v, 160 + v, 128 + v);
            if (MfUnit(9815, x / 4, y, 2) < 0.05) return Rgb(150 + v, 112 + v, 54 + v * 0.8); // Halme
            if (MfUnit(9816, x / 3, y / 2, 3) < 0.05) return Rgb(124 + v, 72 + v, 30 + v * 0.8); // Laub
            return Rgb(84 + v, 48 + v * 0.8, 20 + v * 0.5);
        }

        /// <summary>
        /// Wie dick das Harz an dieser Stelle der Rinde sitzt (0 gar nicht, 1 am dicksten): ein Klumpen an der Wunde und drei Tränen, die daran herunterlaufen und
        /// unten in einem Tropfen enden. Ragt nirgends bis an den Rand der Kachel.
        /// </summary>
        private static double ResinDepth(int x, int y)
        {
            double px = x + 0.5 + Value(9751, x, y, 6) * 0.9, py = y + 0.5, best = 0;
            void Drop(double cx, double cy, double rx, double ry)
            {
                double dx = (px - cx) / rx, dy = (py - cy) / ry;
                best = System.Math.Max(best, 1 - (dx * dx + dy * dy));
            }
            Drop(15.2, 8.6, 4.4, 3.4);
            Drop(18.4, 10.2, 3.2, 2.6);
            Drop(16.4, 13, 4, 4.4);
            foreach (var (cx, end, wide) in ((double, double, double)[])[(12.4, 18.5, 1.1), (16.4, 27, 1.35), (20.4, 21.5, 0.95)])
            {
                if (py > 9 && py < end) best = System.Math.Max(best, (1 - System.Math.Pow((px - cx - System.Math.Sin(py * 0.45 + cx) * 0.5) / wide, 2)) * 0.8);
                Drop(cx + System.Math.Sin(end * 0.45 + cx) * 0.5, end - 0.4, wide + 0.7, 2.3);
            }
            return System.Math.Clamp(best, 0, 1);
        }

        /// <summary>Harz auf der Rinde: am Rand dunkel und dünn, in der Mitte heller Honig mit einem Glanzpunkt; daneben ist nichts.</summary>
        private static Texel ResinBarkTexel(int x, int y)
        {
            double d = ResinDepth(x, y);
            if (d <= 0) return ResinEdge(x, y) ? ((byte)58, (byte)42, (byte)28, (byte)150) : ((byte)0, (byte)0, (byte)0, (byte)0);
            var (r, g, b, _) = ResinTexel(x, y);
            double v = d * 40 - 44;
            if (ResinDepth(x + 1, y + 1) > d + 0.12) v += 34; // links oben fängt es das Licht
            if (ResinDepth(x - 1, y - 1) > d + 0.12) v -= 14; // rechts unten liegt es im Schatten
            return ((byte)Clamp(r + v), (byte)Clamp(g + v), (byte)Clamp(b + v * 0.7), (byte)(d < 0.2 ? 205 : 244));
        }

        /// <summary>Ein Bildpunkt neben dem Harz: Dort ist die Rinde feucht und dunkel.</summary>
        private static bool ResinEdge(int x, int y) =>
            ResinDepth(x - 1, y) > 0 || ResinDepth(x + 1, y) > 0 || ResinDepth(x, y - 1) > 0 || ResinDepth(x, y + 1) > 0;

        /// <summary>Abgesammelt: die Wunde liegt offen, helles Holz mit dunklem Rand, darunter nur noch matte Spuren.</summary>
        private static Texel ResinScarTexel(int x, int y)
        {
            double px = (x + 0.5 - 16 + Value(9761, x, y, 5) * 1.4) / 4.4, py = (y + 0.5 - 10) / 3.6, d = px * px + py * py, n = MfNoise(9762, x / 2, y) * 16;
            if (d < 0.7) return ((byte)Clamp(158 + n), (byte)Clamp(120 + n), (byte)Clamp(76 + n), (byte)236);
            if (d < 1.35) return ((byte)Clamp(74 + n), (byte)Clamp(52 + n), (byte)Clamp(34 + n), (byte)220);
            return ResinDepth(x, y) > 0.35 && MfUnit(9763, x, y, 1) < 0.72 ? ((byte)Clamp(132 + n), (byte)Clamp(92 + n), (byte)Clamp(46 + n), (byte)120) : ((byte)0, (byte)0, (byte)0, (byte)0);
        }

        /// <summary>Lianenstrang: graubraune, längs gefurchte Rinde mit ein wenig Grün darin.</summary>
        private static Texel VineStemTexel(int x, int y)
        {
            int wob = (int)(Value(9721, x, y, 16) * 2);
            double v = MfNoise(9722, x, y / 2) * 18 + Fbm(9723, x + 0.5, y + 0.5, 8) * 12;
            if ((x + wob + 64) % 6 == 1) v -= 30;
            else if ((x + wob + 64) % 6 == 4) v += 16;
            return Value(9724, x, y, 8) > 0.45 ? Rgb(86 + v, 96 + v, 54 + v * 0.8) : Rgb(108 + v, 88 + v, 60 + v * 0.9);
        }
    }
}

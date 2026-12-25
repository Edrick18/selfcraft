using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Items
{
    /// <summary>Flächen der Gerbkette (<c>Models.Tannery.cs</c>) und des gebeizten Leinens, im freien Teil der Stoffkacheln (<see cref="BlockRegistry.FormMaterialTiles"/>).</summary>
    public static class TanneryParts
    {
        /// <summary>Bereich in den Stoffkacheln; ab 96 folgen die Stoffe aus der Natur.</summary>
        public const int From = 72, To = 96;

        public const int WetHair = 0, WetFlesh = 1, Bare = 2, HalfTanned = 3, BarkInside = 4, MordantCloth = 5, MordantHem = 6;

        /// <summary>So viele sind gemalt.</summary>
        public const int Count = 7;

        public static int Tile(int k) => BlockRegistry.TileFormMaterial0 + From + k;
    }
}

namespace Selfcraft.Core.Meshing
{
    using Selfcraft.Core.Items;

    public static partial class TextureAtlas
    {
        private static Texel? TanneryTexel(int k, int x, int y) => k switch
        {
            TanneryParts.WetHair => WetHairTexel(x, y),
            TanneryParts.WetFlesh => WetFleshTexel(x, y),
            TanneryParts.Bare => BareHideTexel(x, y),
            TanneryParts.HalfTanned => HalfTannedTexel(x, y),
            TanneryParts.BarkInside => BarkInsideTexel(x, y),
            TanneryParts.MordantCloth => MordantTexel(x, y, hem: false),
            TanneryParts.MordantHem => MordantTexel(x, y, hem: true),
            _ => null,
        };

        /// <summary>Haarseite nach dem Kalk: nasses, dunkles Haar in Strähnen, dazwischen kahle, weißliche Stellen, wo es schon abgeht.</summary>
        private static Texel WetHairTexel(int x, int y)
        {
            double bald = Fbm(9811, x + 0.5, y + 0.5, 9), v = MfNoise(9812, x, y) * 12;
            if (bald > 0.12) return Rgb(214 + v, 204 + v, 184 + v);
            if (bald > 0.02) return Rgb(168 + v, 148 + v, 118 + v);
            return MfUnit(9813, x, y / 4, 2) < 0.4 ? Rgb(66 + v, 52 + v, 40 + v) : Rgb(96 + v, 78 + v, 58 + v);
        }

        /// <summary>Fleischseite nach dem Kalk: aufgequollen, fahl weißrosa, mit Kalkschlieren.</summary>
        private static Texel WetFleshTexel(int x, int y)
        {
            double f = Fbm(9821, x + 0.5, y + 0.5, 8), v = MfNoise(9822, x, y) * 8;
            if (f > 0.3) return Rgb(238 + v, 234 + v, 224 + v);
            return f < -0.35 ? Rgb(196 + v, 166 + v, 156 + v) : Rgb(220 + v, 202 + v, 190 + v);
        }

        /// <summary>Geschabt: glatte, cremeweiße Blöße mit feinen Schabespuren.</summary>
        private static Texel BareHideTexel(int x, int y)
        {
            double v = Fbm(9831, x + 0.5, y + 0.5, 10) * 14 + MfNoise(9832, x, y) * 6;
            if ((x + y * 3) % 17 == 0 && MfUnit(9833, x / 5, y, 2) < 0.6) v -= 16;
            return Rgb(232 + v, 220 + v, 194 + v);
        }

        /// <summary>Angegerbt: hellbraun und fleckig, die Brühe ist noch nicht überall durch.</summary>
        private static Texel HalfTannedTexel(int x, int y)
        {
            double f = Fbm(9841, x + 0.5, y + 0.5, 9), v = MfNoise(9842, x, y) * 10;
            if (f > 0.25) return Rgb(218 + v, 186 + v, 140 + v);
            return f < -0.2 ? Rgb(170 + v, 126 + v, 82 + v) : Rgb(194 + v, 154 + v, 106 + v);
        }

        /// <summary>Bast an der Innenseite der Rinde: rotbraun, glatt, in Längsfasern.</summary>
        private static Texel BarkInsideTexel(int x, int y)
        {
            double v = MfNoise(9851, x, y / 6) * 26 + MfNoise(9852, x, y) * 8;
            return Rgb(168 + v, 104 + v * 0.9, 66 + v * 0.8);
        }

        /// <summary>Gebeiztes Leinen: dasselbe Gewebe, vom Gerbstoff sandfarben und leicht wolkig; am Saum zwei dunklere Nähte.</summary>
        private static Texel MordantTexel(int x, int y, bool hem)
        {
            double cloud = Fbm(9861, x + 0.5, y + 0.5, 11) * 0.09;
            (int, int, int) tan = ((int)(208 * (1 + cloud)), (int)(182 * (1 + cloud)), (int)(136 * (1 + cloud)));
            if (hem && x is 20 or 24 && y % 4 != 3) return BandageMul((138, 100, 62), 0.92 + PartNoise(7736, x, y) * 0.1);
            return PartCloth(x, y, tan, 3, 1.0);
        }
    }
}

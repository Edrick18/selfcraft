using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Kacheln der Eisschollen (<see cref="IceFloes"/>).</summary>
public static partial class TextureAtlas
{
    private static Texel? IceFloeTexel(int k, int x, int y)
    {
        double px = x + 0.5, py = y + 0.5;
        int seed = 91400 + k * 131;
        switch (k)
        {
            case IceFloes.TileFloe:
            {
                // heller als die geschlossene Decke: voller Luft und feiner Sprünge, an der Luft weißlich angelaufen
                var ice = IceHi(seed, px, py);
                double rime = System.Math.Clamp(0.42 + Fbm(seed + 2, px, py, 8) * 0.5, 0.15, 0.8);
                return Rgb(ice.R + (226 - ice.R) * rime, ice.G + (238 - ice.G) * rime, ice.B + (244 - ice.B) * rime);
            }
            case IceFloes.TileEdge:
            {
                // Bruchkante: glasig blaugrün, oben hell, mit schrägen Muschelbrüchen
                double facet = System.Math.Abs(((px * 0.7 + py * 1.3 + Fbm(seed, px, py, 16) * 9) % 9 + 9) % 9 - 4.5) / 4.5;
                double light = facet * 26 + Fbm(seed + 1, px, py, 8) * 14;
                double glint = Hashing.Unit(seed, x, y, 3) < 0.04 ? 30 : 0;
                return Rgb(122 + light + glint, 186 + light * 0.8 + glint, 204 + light * 0.6 + glint);
            }
            case IceFloes.TileSnow:
            {
                // Schnee auf der Scholle, am Rand abgeplatzt: dort schaut das Eis durch
                var snow = FirnHi(seed, px, py, 0);
                double bare = System.Math.Clamp((Fbm(seed + 9, px, py, 16) - 0.3) / 0.12, 0, 1);
                return Rgb(snow.R - bare * 60, snow.G - bare * 32, snow.B - bare * 16);
            }
            case IceFloes.TileSkin:
            {
                // junges Eis: glatt und dunkel, das Wasser scheint durch, mit Schlieren und Reifnadeln
                double deep = Fbm(seed, px, py, 16);
                double vein = System.Math.Abs(Fbm(seed + 3, px * 1.3, py * 0.8, 16)) < 0.035 ? 34 : 0;
                double needle = Hashing.Unit(seed, x, y, 5) < 0.05 ? 20 : 0;
                return Rgb(84 + deep * 20 + vein + needle, 124 + deep * 20 + vein + needle, 142 + deep * 16 + vein * 0.8 + needle);
            }
            default: return null;
        }
    }
}

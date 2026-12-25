using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

public static partial class Models
{
    /// <summary>
    /// Feste Flammen für ein Bild (<see cref="BodyIcons"/>): In der Welt zeichnet sie der FireRenderer bewegt über den Block, im Bild fehlten sie,
    /// und Brennendes sähe aus wie Erloschenes. Glut und Rauch haben keine: Glut malt schon die Kachel, Rauch sähe man im Fach nicht.
    /// </summary>
    private static IEnumerable<ModelBox> IconFlames(ushort id) => Flames.Of(id).Where(f => f.Look == FireLook.Flame).SelectMany(f => f.Width < 4 ? Wick(f) : Blaze(f));

    /// <summary>Flamme auf einem Docht oder einer Fackel: unten breit, oben schmal.</summary>
    private static IEnumerable<ModelBox> Wick(FireSpot f)
    {
        float w = f.Width * 0.35f, mid = f.Y + f.Height * 0.55f;
        yield return new(f.X - w, f.Y, f.Z - w, f.X + w, mid, f.Z + w, BlockRegistry.TileLampFlame);
        yield return new(f.X - w / 2, mid, f.Z - w / 2, f.X + w / 2, f.Y + f.Height, f.Z + w / 2, BlockRegistry.TileLampFlame);
    }

    /// <summary>
    /// Zungen einer großen Flamme: Fuß, halbe Breite und wie weit die Spitze zur Seite weht (Anteile der Breite), Höhe (Anteil der Höhe). Die in
    /// der Mitte ist die höchste und innen hell, die am Rand sind klein und orange.
    /// </summary>
    private static readonly (float X, float Z, float Half, float High, float Lean)[] Tongues =
        [(0, 0, 0.2f, 1, 0.05f), (-0.27f, 0.12f, 0.12f, 0.6f, -0.05f), (0.27f, -0.14f, 0.12f, 0.68f, 0.05f), (0.12f, 0.3f, 0.1f, 0.38f, 0.04f), (-0.1f, -0.29f, 0.11f, 0.55f, -0.04f), (0.31f, 0.18f, 0.08f, 0.3f, 0.05f)];

    /// <summary>Eine Zunge von unten nach oben: Höhe, bis zu der die Schicht reicht, und ihre Breite.</summary>
    private static readonly (float To, float Wide)[] TongueLayers = [(0.14f, 0.7f), (0.4f, 1), (0.6f, 0.78f), (0.78f, 0.52f), (0.91f, 0.3f), (1, 0.14f)];

    private static IEnumerable<ModelBox> Blaze(FireSpot f)
    {
        var (wallX, wallZ) = f.Wall;
        for (int t = 0; t < Tongues.Length; t++)
        {
            var (x, z, half, high, lean) = Tongues[t];
            if (wallX != 0) x = -wallX * (0.14f + x * 0.3f); // an der Wand stehen die Zungen flach davor
            if (wallZ != 0) z = -wallZ * (0.14f + z * 0.3f);
            float from = 0;
            for (int i = 0; i < TongueLayers.Length; i++)
            {
                var (to, wide) = TongueLayers[i];
                float w = half * wide * f.Width, cx = f.X + (x + lean * i) * f.Width * (1 - 0.12f * i * high), cz = f.Z + z * f.Width * (1 - 0.12f * i * high); // die Spitzen neigen sich zur Mitte
                int tile = t == 0 ? i < 3 ? BlockRegistry.TileTorchFlame : i < 5 ? BlockRegistry.TileLampFlame : BlockRegistry.TileOvGlow
                    : i < 1 ? BlockRegistry.TileLampFlame : i < 4 ? BlockRegistry.TileOvGlow : BlockRegistry.TileTorchEmber;
                yield return new(cx - w, f.Y + from * high * f.Height, cz - w, cx + w, f.Y + to * high * f.Height, cz + w, tile);
                from = to;
            }
        }
    }
}

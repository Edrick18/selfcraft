using Selfcraft.Core.Entities;

namespace Selfcraft.Core.Content.Herdbook;

/// <summary>Die Kacheln des Pakets Herdbook: Fell je Rasse, Eischalen und die Fellfarben der Trophäen.</summary>
public static class HerdbookTiles
{
    public const int Furs = 12, Shells = Furs, FertileShells = Shells + BreedMarks.EggKinds, Tones = FertileShells + BreedMarks.EggKinds;

    /// <summary>Farbtöne der Trophäen: Jeder Würfel des Kopfs bekommt den nächsten davon.</summary>
    public static readonly int[] Palette =
    [
        0x17130F, 0x2A211B, 0x3D3027, 0x55402F, 0x6E5138, 0x8A6443, 0xA67C53, 0xC19A6B, 0xD8BC92, 0xEBDCC0, 0xF6F1E4, // schwarz über braun bis cremeweiß
        0x24262A, 0x3E4146, 0x605F5C, 0x84827C, 0xA9A69D, 0xCBC8BE, // grau
        0x5A2A1A, 0x8E4524, 0xB0622F, 0xCB8A48, 0xE0A63E, // rotbraun bis gold
        0xB3261E, 0x7A1E18, 0xD98E84, 0x4FA6A8, 0x2F5246, 0x18221F, // nackte Haut, Ohrscheiben, schillernde Federn
    ];

    public static int Count => Tones + Palette.Length;

    public static int Tile(int k) => ContentPacks.Of(ContentId.Herdbook).FirstTile + k;

    public static int Fur(byte coat) => Tile(coat - 1);

    public static int Shell(byte breed, bool fertile) => Tile((fertile ? FertileShells : Shells) + breed - 1);

    /// <summary>Die Kachel, die dieser Farbe am nächsten kommt (0 bis 1 je Kanal; Grün zählt am meisten, wie im Auge).</summary>
    public static int Nearest(System.Numerics.Vector3 color)
    {
        int best = 0;
        float least = float.MaxValue;
        for (int i = 0; i < Palette.Length; i++)
        {
            var d = Figures.Coat.Rgb(Palette[i]) - color;
            float tint = d.X - d.Z, far = 0.6f * d.X * d.X + d.Y * d.Y + 0.5f * d.Z * d.Z + 1.5f * tint * tint; // Braun soll nicht grau werden
            if (far < least) (best, least) = (i, far);
        }
        return Tile(Tones + best);
    }

    public static (byte R, byte G, byte B, byte A) Texel(int index, int x, int y)
    {
        if (index < Furs) return FurTexel(index, x, y);
        if (index < Tones)
        {
            bool fertile = index >= FertileShells;
            var habits = HenHabits.Of((byte)((index - Shells) % BreedMarks.EggKinds + 1));
            // glatte Schale mit feinen Poren, am dunklen Brahma-Ei gesprenkelt; befruchtet mit rötlichen Flecken, auf der dunklen Schale mit hellen
            if (fertile && Unit(x / 3, y / 3, 191) < 0.2 && Unit(x, y, 92) < 0.8) return Shade(habits.Breed == Breeds.Brahma ? 0xE2B98C : 0x9C4A36, 0.92 + 0.16 * Unit(x, y, 93));
            if (habits.Breed == Breeds.Brahma && Unit(x / 2, y / 2, 94) < 0.1) return Shade(0x6E3A20, 1);
            return Shade(habits.Shell, 0.95 + 0.07 * Unit(x, y, 95) - (Unit(x, y, 96) < 0.05 ? 0.08 : 0));
        }
        return Shade(Palette[index - Tones], 0.93 + 0.14 * Unit(x, y / 3, index));
    }

    private static (byte, byte, byte, byte) FurTexel(int coat, int x, int y)
    {
        var (kind, breed) = BreedMarks.Coats[coat];
        double hair = 0.84 + 0.3 * Unit(x, (y + (int)(9 * Unit(x, 0, coat))) / 4, coat + 11), soft = Soft(x, y, 7, coat + 40);
        int Mix(int a, int b, double t)
        {
            t = System.Math.Clamp(t, 0, 1);
            int C(int shift) => (int)((a >> shift & 255) * (1 - t) + (b >> shift & 255) * t) << shift;
            return C(16) | C(8) | C(0);
        }
        // Locken eines Schafs: Wirbel aus Hell und Dunkel
        double Curl(double size) => System.Math.Sin((x + 5 * soft) * size) * System.Math.Sin((y + 5 * Soft(x, y, 6, coat + 60)) * size);
        switch (kind)
        {
            case EntityKind.Raccoon when breed == Breeds.CrabEater:
                return Shade(Mix(0x8A5F3C, 0x3A271B, soft * 1.5 - 0.35), hair);
            case EntityKind.Raccoon:
                return Shade(y > 25 ? 0xDF9E38 : Mix(0xBFB6A4, 0x8F8778, soft * 1.3 - 0.2), hair); // graubeige mit goldenem Schwanz
            case EntityKind.Hyena when breed == Breeds.Striped:
            {
                double wave = (x + 2.5 * soft) / 8.0;
                return Shade(wave - System.Math.Floor(wave) < 0.3 ? 0x2A231D : 0xC2B497, hair);
            }
            case EntityKind.Hyena:
                return Shade(y < 9 + 5 * soft ? 0xC6B187 : Unit(x, y / 7, 77) > 0.8 ? 0x8A6D50 : 0x45332A, hair); // heller Kragen über dem dunklen Mantel
            case EntityKind.Gazelle when breed == Breeds.Dorcas:
                return Shade(Mix(0xDCC197, 0xF3EAD5, y > 24 ? 0.8 : soft * 0.3), 0.92 + (hair - 0.84) * 0.5);
            case EntityKind.Gazelle:
                return Shade(y < 13 + 6 * soft ? 0x9A4E2B : 0xF0EADD, 0.92 + (hair - 0.84) * 0.5); // rostrot und weiß
            case EntityKind.Wapiti when breed == Breeds.Roosevelt:
                return Shade(Mix(0x6E4E33, 0x2A1D15, soft * 1.4 - 0.2), hair);
            case EntityKind.Wapiti:
                return Shade(Mix(0xCBB08A, 0xE2D0AC, soft), hair);
        }
        double curl = Curl(breed == Breeds.Karakul ? 1.05 : 0.78);
        return breed switch
        {
            Breeds.Merino => Shade(Mix(0xF1EADB, 0xCDBB9C, 0.5 - curl * 0.7), 0.97 + 0.06 * Unit(x, y, 5)),
            Breeds.HeathSheep => Shade(Unit(x, 0, 6) < 0.3 ? 0x55565B : 0x9A9BA0, hair), // lange graue Grannen
            Breeds.Karakul => Shade(Mix(0x1C1817, 0x6A625E, curl * 1.2 - 0.25), 1),
            _ => Shade(Mix(0xD2A56C, 0x93602F, 0.45 - curl * 0.7), 0.96 + 0.08 * Unit(x, y, 5)),
        };
    }

    private static (byte, byte, byte, byte) Shade(int rgb, double f)
    {
        byte C(int shift) => (byte)System.Math.Clamp((rgb >> shift & 255) * f, 0, 255);
        return (C(16), C(8), C(0), 255);
    }

    private static double Unit(int x, int y, int seed) => Figures.Coat.Hash(x, y, seed + 7000);

    /// <summary>Weiche Flecken, an den Rändern der Kachel nahtlos.</summary>
    private static double Soft(int x, int y, int size, int seed)
    {
        int cells = System.Math.Max(1, 32 / size);
        double fx = x * cells / 32.0, fy = y * cells / 32.0;
        int cx = (int)fx, cy = (int)fy;
        double tx = fx - cx, ty = fy - cy;
        (tx, ty) = (tx * tx * (3 - 2 * tx), ty * ty * (3 - 2 * ty));
        double At(int dx, int dy) => Unit((cx + dx) % cells, (cy + dy) % cells, seed);
        return (At(0, 0) * (1 - tx) + At(1, 0) * tx) * (1 - ty) + (At(0, 1) * (1 - tx) + At(1, 1) * tx) * ty;
    }
}

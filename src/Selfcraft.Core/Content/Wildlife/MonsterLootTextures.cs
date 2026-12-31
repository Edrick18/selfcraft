using System.Numerics;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Meshing;

namespace Selfcraft.Core.Content;

/// <summary>
/// Farben der Monsterbeute, selbst gemalt: jede Kachel trägt 16 Farbfelder von 8 × 8 Punkten, jedes mit feiner Maserung. Ein Quader nimmt sich über
/// <see cref="ModelBox.Du"/> und <see cref="ModelBox.Dv"/> sein Feld (<see cref="Models.LootSwatch"/>). Zwei Kacheln für Stoffe und Geräte, dahinter für jede Trophäe
/// acht Felder mit den Farben des Kopfs, von dem sie stammt; am Ende der gebundene Sand.
/// </summary>
internal static class MonsterLootTextures
{
    public const int Mud = 0, MudLight = 1, MudWet = 2, Stone = 3, StoneLight = 4, StonePale = 5, Skin = 6, SkinPink = 7, Fur = 8, Rock = 9, Ember = 10, EmberBright = 11,
        TongueDark = 12, Tongue = 13, TonguePale = 14, AmberDark = 15,
        Amber = 16, AmberLight = 17, Ice = 18, IceLight = 19, IceWhite = 20, Root = 21, RootLight = 22, Sap = 23, Gill = 24, GillBright = 25, Glaze = 26, Clay = 27,
        Wood = 28, Cord = 29, Leather = 30, Thorn = 31;

    /// <summary>Farben und wie stark sie gemasert sind (0 glatt, 1 rau); in der Reihenfolge der Felder.</summary>
    private static readonly (int Rgb, float Rough)[] Loot =
    [
        (0x463C2C, 0.8f), (0x675839, 0.8f), (0x8F7F56, 0.5f), (0x4C5056, 1), (0x777C84, 1), (0xB4B8BC, 0.6f), (0x84695E, 0.6f), (0xC4968A, 0.5f),
        (0x46382F, 1), (0x544E48, 1), (0xB4622B, 0.8f), (0xF2A74E, 0.5f), (0x973B50, 0.5f), (0xCC6779, 0.5f), (0xE8A7A4, 0.4f), (0xA2641B, 0.4f),
        (0xD59433, 0.4f), (0xF2CA70, 0.3f), (0x6A9EC0, 0.4f), (0xA6D0E4, 0.35f), (0xE2F3F9, 0.3f), (0x553A24, 1), (0x866038, 0.9f), (0x97BF46, 0.5f),
        (0x2C9F98, 0.4f), (0x88EFD9, 0.3f), (0x2D5C89, 0.35f), (0xAC5F3A, 0.7f), (0x765230, 0.9f), (0xBEA474, 0.9f), (0x874F30, 0.7f), (0x6B7A38, 0.7f),
    ];

    public static (byte R, byte G, byte B, byte A) Texel(int index, int x, int y)
    {
        if (index == MonsterLoot.SandTile) return Sand(x, y);
        int field = index * 16 + y / 8 * 4 + x / 8;
        if (index < MonsterLoot.LootTiles)
        {
            var (rgb, rough) = Loot[field];
            return Grained(new Vector3(rgb >> 16, rgb >> 8 & 255, rgb & 255), rough, x, y, field);
        }
        field -= MonsterLoot.LootTiles * 16;
        int kind = field / TrophyFields;
        return kind < MonsterLoot.Kinds.Length ? Grained(TrophyColors(kind)[field % TrophyFields] * 255, 0.7f, x, y, field) : Grained(new(90, 80, 70), 1, x, y, field);
    }

    /// <summary>Farbfelder je Trophäe.</summary>
    public const int TrophyFields = 8;

    private static readonly Vector3[]?[] Palettes = new Vector3[]?[MonsterLoot.Kinds.Length];

    /// <summary>
    /// Die acht Farben (0 bis 1), die den Kopf dieses Monsters am besten treffen. Beginnt mit der häufigsten und nimmt dann immer die, die am weitesten von allen
    /// bisherigen entfernt ist; danach rückt jede in die Mitte ihrer Teile.
    /// </summary>
    public static Vector3[] TrophyColors(int kind)
    {
        lock (Palettes)
        {
            if (Palettes[kind] is { } known) return known;
            var parts = Models.TrophyParts(MonsterLoot.Kinds[kind]);
            var fields = new List<Vector3> { parts.MaxBy(p => p.Size).Color };
            while (fields.Count < TrophyFields) fields.Add(parts.MaxBy(p => fields.Min(f => Vector3.DistanceSquared(f, p.Color))).Color);
            for (int round = 0; round < 6; round++)
                for (int k = 0; k < fields.Count; k++)
                {
                    var mine = parts.Where(p => Nearest(fields, p.Color) == k).ToList();
                    float all = mine.Sum(p => p.Size);
                    if (all > 0) fields[k] = mine.Aggregate(Vector3.Zero, (sum, p) => sum + p.Color * p.Size) / all;
                }
            return Palettes[kind] = [.. fields];
        }
    }

    public static int Nearest(IReadOnlyList<Vector3> fields, Vector3 color)
    {
        int best = 0;
        for (int k = 1; k < fields.Count; k++)
            if (Vector3.DistanceSquared(fields[k], color) < Vector3.DistanceSquared(fields[best], color)) best = k;
        return best;
    }

    private static (byte, byte, byte, byte) Grained(Vector3 c, float rough, int x, int y, int seed)
    {
        // feine Körnung und darüber weiche Flecken, damit eine große Fläche nicht glatt wie Kunststoff wirkt
        float grain = Noise(x, y, seed) % 101 / 100f - 0.5f, patch = Noise(x / 3, y / 2, seed + 50) % 101 / 100f - 0.5f;
        float light = 1 + rough * (0.13f * grain + 0.13f * patch);
        return Rgb(c * light);
    }

    /// <summary>Gewöhnlicher Sand, dunkler und mit dünnen Fäden aus Harz: Neben losem Sand sieht man, was hält.</summary>
    private static (byte, byte, byte, byte) Sand(int x, int y)
    {
        float grain = Noise(x, y, 7) % 101 / 100f - 0.5f, patch = Noise(x / 4, y / 3, 9) % 101 / 100f - 0.5f;
        var c = new Vector3(205, 184, 132) * (1 + 0.11f * grain + 0.06f * patch);
        // die Fäden laufen über den Rand der Kachel weiter
        double wave = System.Math.Sin((x + 3 * System.Math.Sin(y * System.Math.PI / 8)) * System.Math.PI / 8) + System.Math.Sin((y + 3 * System.Math.Sin(x * System.Math.PI / 16)) * System.Math.PI / 8);
        if (System.Math.Abs(wave) < 0.2) c = Vector3.Lerp(c, new Vector3(188, 142, 74), 0.6f);
        return Rgb(c);
    }

    private static (byte, byte, byte, byte) Rgb(Vector3 c) => (Byte(c.X), Byte(c.Y), Byte(c.Z), 255);

    private static byte Byte(float v) => (byte)System.Math.Clamp(v, 0, 255);

    private static int Noise(int x, int y, int seed)
    {
        uint h = unchecked((uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)((seed + 1) * 83492791));
        h ^= h >> 13;
        h *= 0x5bd1e995;
        h ^= h >> 15;
        return (int)(h & 0x7fffffff);
    }
}

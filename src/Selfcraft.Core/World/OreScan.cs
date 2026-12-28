using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>
/// Ein Leuchtpunkt auf dem Schirm des Erzscanners: welches Erz (<see cref="OreScan.Kinds"/>), in welcher Himmelsrichtung (Schritte
/// von <see cref="OreScan.SectorDegrees"/> Grad), wie weit (Ringe von zwei Blöcken) und wie deutlich (1 schwach bis 4 stark). Mehr
/// verrät er nicht: weder den Block noch die Höhe.
/// </summary>
public readonly record struct OreDot(byte Kind, byte Sector, byte Ring, byte Strength);

/// <summary>
/// Der Erzscanner (Moderne): Er horcht in Blickrichtung in den Fels und fasst zusammen, was er an Erz findet. Der Server rechnet,
/// das Spiel bekommt nur die Punkte. Alle Zahlen vorläufig (Entwurf von Claude).
/// </summary>
public static class OreScan
{
    /// <summary>Reichweite in Blöcken, und wie weit der Kegel um die Blickrichtung offen ist (Grad zu jeder Seite).</summary>
    public const int Range = 16;
    public const double ConeDegrees = 60;

    public const int Sectors = 24, RingBlocks = 2, Rings = Range / RingBlocks, MaxStrength = 4;
    public const double SectorDegrees = 360.0 / Sectors;

    /// <summary>So viel schwächer wird ein Punkt mit der Entfernung und mit der Tiefe unter den Füßen (Anteil bei voller Reichweite).</summary>
    public const double FadeByDistance = 0.35, FadeByDepth = 0.5;

    /// <summary>Ein Erz auf dem Schirm: Name und Farbe seines Leuchtpunkts (RGB).</summary>
    public sealed record Kind(string Name, int Rgb);

    /// <summary>In der Reihenfolge der Punkte (<see cref="OreDot.Kind"/>); neue nur hinten anfügen.</summary>
    public static readonly Kind[] Kinds =
    [
        new("Kupfer", 0xFF8A3C), new("Zinn", 0xD8E4EE), new("Eisen", 0xE0503C), new("Kohle", 0x9A8CFF), new("Salpeter", 0xF4F0A0),
        new("Phosphorit", 0x6EE06A), new("Gold", 0xFFD21E), new("Salz", 0xFF9EC8), new("Zink", 0xC89A5A), new("Wismut", 0x6FD8D0),
        new("Chrom", 0x4C9AFF), new("Schwefel", 0xC8E030), new("Blei", 0x7E8CA8),
        new("Silber", 0xF2F6FF), new("Nickel", 0xD9B878), // Paket Erze
    ];

    public const int Copper = 0, Tin = 1, Iron = 2, Coal = 3, Saltpeter = 4, Phosphorite = 5, Gold = 6, Salt = 7, Zinc = 8, Bismuth = 9, Chrome = 10, Sulfur = 11, Lead = 12, Silver = 13, Nickel = 14;

    /// <summary>Welches Erz dieser Block ist, oder −1.</summary>
    public static int KindOf(ushort id)
    {
        if (id == BlockIds.Air) return -1;
        id = Content.GradedOres.BaseOf(id); // jede Güte ist dasselbe Erz
        if (Ores.Of(id) is { } ore) return ore.Kind switch { Ores.Lead => Lead, Ores.Pyrite => Sulfur, var old => old };
        return id switch
        {
            BlockIds.CoalOre or Minerals.LigniteOre or Minerals.AnthraciteOre => Coal,
            Minerals.ZincOre => Zinc,
            Minerals.BismuthOre => Bismuth,
            Minerals.ChromiteOre => Chrome,
            Minerals.SulfurCrust => Sulfur, // wie Pyrit: Wer Schwefel sucht, will beides wissen
            BlockIds.SaltpeterOre => Saltpeter,
            BlockIds.PhosphoriteOre => Phosphorite,
            Glazing.GoldVein => Gold, // der taube Quarzgang zählt nicht
            Larder.RockSalt => Salt,
            Content.OreIds.SilverQuartz or Content.OreIds.SilverGalena => Silver, // Paket Erze
            Content.OreIds.NickelOre => Nickel,
            _ => -1,
        };
    }

    /// <summary>Himmelsrichtung eines Versatzes als Sektor; 0 ist Norden (−Z), weiter im Uhrzeigersinn über Osten (+X).</summary>
    public static int SectorOf(double dx, double dz) =>
        (int)System.Math.Round(System.Math.Atan2(dx, -dz) * 180 / System.Math.PI / SectorDegrees + Sectors) % Sectors;

    public static int RingOf(double horizontal) => System.Math.Clamp((int)(horizontal / RingBlocks), 0, Rings - 1);

    /// <summary>Wie deutlich ein Erz in dieser Entfernung und so viele Blöcke unter den Augen erscheint (1 bis 4).</summary>
    public static byte StrengthOf(double distance, double below) => (byte)System.Math.Clamp((int)System.Math.Ceiling(MaxStrength
        * (1 - FadeByDistance * distance / Range) * (1 - FadeByDepth * System.Math.Clamp(below / Range, 0, 1)) - 0.25), 1, MaxStrength);

    /// <summary>
    /// Alle Erze höchstens <see cref="Range"/> Blöcke um <paramref name="eye"/> im Kegel der Blickrichtung, zu Punkten zusammengefasst.
    /// Nicht geladene Teile der Welt fehlen einfach.
    /// </summary>
    public static List<OreDot> Scan(IBlockAccess world, Vec3d eye, Vec3d look)
    {
        double cone = System.Math.Cos(ConeDegrees * System.Math.PI / 180);
        double length = look.Length;
        if (length < 1e-6) return [];
        look *= 1 / length;
        var best = new Dictionary<(int Kind, int Sector, int Ring), byte>();
        var at = eye.ToBlockPos();
        for (int dy = -Range; dy <= Range; dy++)
        {
            int y = at.Y + dy;
            if (!WorldConstants.IsInsideHeight(y)) continue;
            for (int dz = -Range; dz <= Range; dz++)
            for (int dx = -Range; dx <= Range; dx++)
            {
                if (dx * dx + dy * dy + dz * dz > (Range + 1) * (Range + 1)) continue;
                int kind = KindOf(world.GetBlock(at.X + dx, y, at.Z + dz));
                if (kind < 0) continue;
                var way = new Vec3d(at.X + dx + 0.5, y + 0.5, at.Z + dz + 0.5) - eye;
                double distance = way.Length;
                if (distance > Range || distance > 1.5 && (way.X * look.X + way.Y * look.Y + way.Z * look.Z) / distance < cone) continue;
                var key = (kind, SectorOf(way.X, way.Z), RingOf(System.Math.Sqrt(way.X * way.X + way.Z * way.Z)));
                byte strength = StrengthOf(distance, -way.Y);
                if (strength > best.GetValueOrDefault(key)) best[key] = strength;
            }
        }
        return [.. best.OrderBy(b => b.Key).Select(b => new OreDot((byte)b.Key.Kind, (byte)b.Key.Sector, (byte)b.Key.Ring, b.Value))];
    }
}

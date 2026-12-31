using Selfcraft.Core.Gen;
using Selfcraft.Core.Time;

namespace Selfcraft.Core.World;

/// <summary>
/// Schnee, Firn und Eis auf dem Fernland. Eine Kachel nennt den aufgetauten Boden und je Zelle in einer Zahl (<see cref="FarTile.Frost"/>), ab welcher Kälte
/// sie weiß wird; welcher Tag ist, weiß der Zeichner. Es gelten dieselben Regeln wie für Chunks (<c>GameServer.Seasons.cs</c>), darum reißt die Schneegrenze
/// am Übergang nicht ab. Neuschnee, den das Wetter um die Spieler legt, gibt es in der Ferne nicht.
/// </summary>
public static class FarSeasons
{
    // Land: 1 + Abstand der Schneegrenze von ihrer Regel (0,2 Blöcke genau) × 256 + Schwelle der Schneeflecken. Feiner sähe es niemand, und es packte schlecht
    private const int Lines = 66, Patches = 32;
    private const double MostOff = 13; // Blöcke: Ausfransung und der Rundungsfehler der Temperatur

    // Wasser: 1 + Kälte, ab der es friert (1000 Schritte) × 2 + verschneites Eis
    private const int Colds = 1000;
    private const double Coldest = -13, Mildest = -3;

    /// <summary>
    /// Zahl für Land, auf dem es weiß werden kann. <paramref name="off"/>: So viele Blöcke liegt die Schneegrenze hier über der Regel für das Jahresmittel, das
    /// in der Kachel steht (<see cref="MeanOf"/>). <paramref name="patch"/>: Schwelle der Schneeflecken (0 bis 1).
    /// </summary>
    public static ushort Snow(double off, double patch) =>
        (ushort)(1 + (Step((off + MostOff) / (2 * MostOff), Lines) << 8) + Step(patch, Patches));

    /// <summary>Zahl für Wasser, das unter diesem Ersatz für das Jahresmittel friert (<see cref="SeasonFrost.Ice"/>).</summary>
    public static ushort Ice(double cold, bool snowy) => (ushort)(1 + Step((cold - Coldest) / (Mildest - Coldest), Colds) * 2 + (snowy ? 1 : 0));

    private static int Step(double part, int steps) => (int)System.Math.Round(System.Math.Clamp(part, 0, 1) * (steps - 1));

    /// <summary>Jahresmittel in °C aus dem Byte einer Kachel (<see cref="FarTile.Temperature"/>).</summary>
    public static double MeanOf(byte temperature) =>
        (temperature - 1) / 254.0 * (ColumnClimate.MaxTemperature - ColumnClimate.MinTemperature) + ColumnClimate.MinTemperature;

    /// <summary>
    /// Was heute oben liegt, für alle Zellen samt Rand in der Reihenfolge von <see cref="FarTile.At"/>. Land: Firn, Schneeschicht oder der Boden der Kachel;
    /// Wasser: das Eis, 0 wo es offen ist, auch unter überhängenden Ästen; Land unter einer Krone: deren Laub, es trägt in der Ferne keinen Schnee, oder was heute auf dem
    /// Felsbogen oder Dach liegt (<see cref="FarTile.IsSolid"/>).
    /// </summary>
    /// <param name="frost">Stand im Jahr, null in einer Welt ohne Jahreszeiten.</param>
    public static void Today(FarTile tile, SeasonFrost? frost, Span<ushort> top)
    {
        double line = 0, ice = 0, air = 0; // Schneegrenze, Ersatz fürs Jahresmittel und Tagesmittel zu dieser Temperatur
        int last = -1;
        for (int i = 0; i < tile.Top.Length; i++)
        {
            bool water = tile.Water[i] > 0;
            bool rock = tile.Crown[i] > 0 && FarTile.IsSolid(tile.Leaves[i]); // Fels und Dächer tragen Schnee
            if (tile.Crown[i] > 0 && !water) top[i] = tile.Leaves[i];
            else top[i] = water ? (ushort)0 : tile.Top[i];
            if (tile.Crown[i] > 0 && !water && !rock) continue;
            int code = tile.Frost[i] - 1;
            if (code < 0) continue;
            if (tile.Temperature[i] != last)
            {
                last = tile.Temperature[i];
                double mean = MeanOf(tile.Temperature[i]);
                line = WorldConstants.SeaLevel + TerrainGenerator.SnowLine(frost?.Firn(mean) ?? mean);
                ice = frost?.Ice(mean, 0) ?? mean;
                air = frost?.Air(mean) ?? double.PositiveInfinity; // ohne Jahreszeiten bleibt es beim Stand der Erzeugung
            }
            if (water)
            {
                double cooling = frost is null ? 0 : Climate.HeightCooling(tile.Water[i]);
                if (ice - cooling < Coldest + (code >> 1) / (Colds - 1.0) * (Mildest - Coldest)) top[i] = (code & 1) != 0 ? BlockIds.SnowyIce : BlockIds.Ice;
                continue;
            }
            int h = tile.Ground[i] + (rock ? tile.Crown[i] : 0);
            double above = h - line - ((code >> 8) / (Lines - 1.0) * 2 - 1) * MostOff;
            bool glacier = tile.Top[i] == Content.FloraIds.GlacierIce; // darauf liegt nur eine Schicht Schnee, an den Seiten schaut das Eis heraus
            if (above > 0) top[i] = glacier ? BlockIds.SnowLayer : BlockIds.Firn;
            else if (above > -(code & 255) / (Patches - 1.0) * TerrainGenerator.SnowPatches || air - Climate.HeightCooling(h + 1) <= Weather.MeltAbove) top[i] = BlockIds.SnowLayer;
        }
    }
}

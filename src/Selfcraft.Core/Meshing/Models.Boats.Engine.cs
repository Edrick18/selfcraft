using System.Numerics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Was man am Antrieb der Boote abliest (<see cref="BoatEngine"/>): Kohlenhaufen und Druckmesser am Kessel, Leuchtfelder für den Akku, Steckdosen.</summary>
public static partial class Models
{
    /// <summary>So weit liegt der Brennstoff bei voller Feuerung höher als beim letzten Stück (Pixel).</summary>
    public const float FuelPileRise = 4.4f;

    /// <summary>Ausschlag des Zeigers nach beiden Seiten (Bogenmaß): ohne Druck links unten, bei vollem rechts unten.</summary>
    public const float GaugeSwing = 2.2f;

    /// <summary>Teile der Leuchtfelder am Steuerstand, vom ersten Viertel der Ladung bis zum letzten.</summary>
    public static readonly BoatMover[] ChargeCells = [BoatMover.Charge1, BoatMover.Charge2, BoatMover.Charge3, BoatMover.Charge4];

    /// <summary>Mitte der Linse des Scheinwerfers (Pixel); beim Tragflügelboot liegt sie zwischen den beiden Lampen.</summary>
    public static Vector3 BoatLamp(BoatKind kind) => kind switch
    {
        BoatKind.Steamer => new(0, 20.8f, -50.4f),
        BoatKind.Electric => new(0, 14.6f, -34.8f),
        BoatKind.Hover => new(0, 16.4f, -33.2f), // Content/Late
        _ => new(0, 15.5f, -31.8f),
    };

    /// <summary>Zwei offene Kohlenkästen neben dem Kessel; der Haufen darin (<see cref="BoatMover.FuelPile"/>) sinkt mit dem Vorrat.</summary>
    private static void FuelBins(Shipyard y, float floor)
    {
        const float x0 = 8.4f, x1 = 13, z0 = 5, z1 = 15.6f, wall = 0.7f;
        int tar = BoatTiles.Pitch, wood = BoatTiles.Lagging, steel = BoatTiles.Riveted;
        y.Pair(x0 + 0.2f, floor - 0.1f, z0 + 0.2f, x1 - 0.2f, floor + 0.4f, z1 - 0.2f, tar);
        y.Pair(x0, floor - 0.2f, z0, x0 + wall, floor + 5.4f, z1, wood, grain: 2);
        y.Pair(x1 - wall, floor - 0.2f, z0, x1, floor + 5.4f, z1, wood, grain: 2);
        y.Pair(x0 + 0.1f, floor - 0.15f, z0 + 0.1f, x1 - 0.1f, floor + 5.3f, z0 + wall, wood, grain: 0);
        y.Pair(x0 + 0.1f, floor - 0.15f, z1 - wall, x1 - 0.1f, floor + 4.4f, z1 - 0.1f, wood, grain: 0); // vorn niedriger, dort greift die Schaufel hinein
        foreach (float x in (float[])[x0 - 0.25f, x1 - wall - 0.2f]) y.Pair(x, floor + 5.2f, z0 - 0.2f, x + wall + 0.45f, floor + 6, z1 + 0.2f, steel, grain: 2);
        y.Pair(x0 + 0.5f, floor + 5.15f, z0 - 0.3f, x1 - 0.5f, floor + 5.95f, z0 + wall + 0.2f, steel, grain: 0);
        y.Pair(x0 - 0.15f, floor + 1.2f, z1 - 0.05f, x0 + 0.9f, floor + 5.25f, z1 + 0.35f, steel, grain: 1);
        y.Pair(x1 - 0.9f, floor + 1.2f, z1 - 0.05f, x1 + 0.15f, floor + 5.25f, z1 + 0.35f, steel, grain: 1);

        y.On(BoatMover.FuelPile, new Vector3(0, floor + 0.5f, 0));
        foreach (int side in (int[])[1, -1])
        {
            float a = side > 0 ? x0 : -x1, b = side > 0 ? x1 : -x0;
            y.Box(a + 0.4f, 0, z0 + 0.4f, b - 0.4f, 0.7f, z1 - 0.3f, Foreign(OvCoal));
            for (int i = 0; i < 14; i++) // Brocken, zur Mitte hin höher
            {
                float x = a + 1.35f + i * 5 % 7 * 0.32f, z = z0 + 1.6f + i * 0.58f, s = 0.55f + i * 5 % 3 * 0.2f, mid = 1 - MathF.Abs(i - 6.5f) / 7;
                y.Add(Spun(new(x - s, 0.2f + i * 0.007f, z - s, x + s, 0.95f + mid * 0.7f + i % 3 * 0.24f, z + s, OvCoal, Du: i * 0.13f, Dv: i * 0.21f), i * 37 + 11, x, z));
            }
        }
        y.On(BoatMover.Hull);
    }

    /// <summary>Großer Druckmesser auf einem Rohr am Kessel, dem Steuermann zugewandt: weißes Blatt im Messingring, am Ende der Teilung rot.</summary>
    private static void SteamGauge(Shipyard y, float floor)
    {
        const float r = 2.5f, z = 16.6f;
        const int ring = 12, marks = 9;
        float x = -5.4f, h = floor + 12.9f;
        int brass = BoatTiles.Brass, dark = BoatTiles.Pitch;
        y.Spar(new Vector3(-3, floor + 8.6f, z - 0.95f), new Vector3(x, h - 2.7f, z - 0.95f), 0.8f, 0.7f, brass);
        y.Spar(new Vector3(x, h - 3, z - 0.9f), new Vector3(x, h - 1.6f, z - 0.9f), 0.9f, 0.55f, brass);
        y.Box(x - 0.75f, h - 2.95f, z - 1.6f, x + 0.75f, h - 2.35f, z - 0.2f, BoatTiles.Riveted);
        y.Round(2, z - 1, z, x, h, r, brass, brass);
        y.Round(2, z - 0.6f, z + 0.2f, x, h, r * 0.86f, BoatTiles.White, BoatTiles.White);
        for (int k = 0; k < ring; k++)
        {
            float a = k * MathF.Tau / ring, b = (k + 1.06f) * MathF.Tau / ring;
            y.Spar(new Vector3(x + MathF.Cos(a) * r, h + MathF.Sin(a) * r, z + 0.1f), new Vector3(x + MathF.Cos(b) * r, h + MathF.Sin(b) * r, z + 0.1f), 0.5f, 0.9f, brass);
        }
        for (int k = 0; k < marks; k++) // Teilung, die letzten beiden Striche rot
        {
            float deg = Deg(GaugeSwing) * (1 - 2f * k / (marks - 1));
            bool red = k >= marks - 2, big = k % 2 == 0;
            y.Add(new(x - (red ? 0.26f : 0.15f), h + (big ? 1.3f : 1.55f), z, x + (red ? 0.26f : 0.15f), h + 2, z + 0.3f + k * 0.002f, BoatTiles.Of(red ? BoatTiles.RivetedRed : dark), RotZ: deg, Ox: x, Oy: h));
        }
        y.On(BoatMover.GaugeNeedle, new Vector3(x, h, z + 0.42f));
        y.Box(-0.17f, -0.75f, 0, 0.17f, 1.6f, 0.16f, dark, grain: 1);
        y.Box(-0.34f, -0.34f, -0.05f, 0.34f, 0.34f, 0.3f, brass);
        y.On(BoatMover.Hull);
    }

    /// <summary>
    /// Aufsatz mit vier Feldern auf dem Steuerstand: So viele leuchten, wie der Akku noch Viertel hat. <paramref name="low"/>, <paramref name="z"/>:
    /// Unterkante und Vorderseite; er steht so hoch, dass man ihn über das Steuerrad hinweg sieht.
    /// </summary>
    private static void ChargePanel(Shipyard y, float x, float low, float z, int housing, int trim)
    {
        const float pitch = 1.75f, half = 0.6f;
        float mid = low + 1.35f;
        y.Box(x - 3.7f, low - 0.2f, z - 1.3f, x + 3.7f, low + 2.5f, z, housing, grain: 0);
        y.Box(x - 4, low + 2.35f, z - 1.5f, x + 4, low + 2.95f, z + 0.65f, trim, grain: 0); // Blende gegen die Sonne
        for (int k = 0; k < ChargeCells.Length; k++)
        {
            float at = x + (k - 1.5f) * pitch;
            y.Box(at - half, mid - half, z - 0.2f, at + half, mid + half, z + 0.2f, Foreign(Electrics.TileCellOff));
            y.On(ChargeCells[k], new Vector3(at, mid, z));
            y.Box(-half - 0.15f, -half - 0.15f, -0.1f, half + 0.15f, half + 0.15f, 0.35f, Foreign(Electrics.TileCellOn));
            y.On(BoatMover.Hull);
        }
    }

    /// <summary>Steckdosen für die Ladesäule (<see cref="ShoreSocket"/>) an beiden Bordkanten: Kragen aus Messing mit aufgeklapptem Deckel.</summary>
    private static void ShoreSockets(Shipyard y)
    {
        y.Free();
        foreach (int s in (int[])[1, -1])
        {
            var at = ShoreSocket(y.Def.Kind, s);
            y.Box(at.X - 1.1f, at.Y - 1.5f, at.Z - 1.2f, at.X + 1.1f, at.Y - 0.7f, at.Z + 1.2f, BoatTiles.Riveted);
            y.Box(at.X - 0.8f, at.Y - 0.8f, at.Z - 0.8f, at.X + 0.8f, at.Y - 0.1f, at.Z + 0.8f, BoatTiles.Brass);
            y.Box(at.X - 0.5f, at.Y - 0.4f, at.Z - 0.5f, at.X + 0.5f, at.Y, at.Z + 0.5f, BoatTiles.Rubber);
            y.Add(new(at.X - 0.85f, at.Y - 0.3f, at.Z + 0.85f, at.X + 0.85f, at.Y + 1.5f, at.Z + 1.2f, BoatTiles.Of(BoatTiles.Riveted), RotX: 18, Ox: at.X, Oy: at.Y - 0.4f, Oz: at.Z + 1));
        }
    }
}

namespace Selfcraft.Core.Maps;

/// <summary>Grenzen und Vorgaben der Karte: Größe und Zoom, die man einstellen kann. Das Lexikon nennt sie von hier.</summary>
public static class MapRules
{
    /// <summary>Zoom in Bildpunkten je Block: große Karte und kleine Karte.</summary>
    public const double MinZoom = 1 / 16.0, MaxZoom = 8, StartZoom = 2;
    public const double MinMiniZoom = 1 / 4.0, MaxMiniZoom = 4, StartMiniZoom = 1;

    /// <summary>Ein Rasten des Mausrads oder ein Druck auf „+“.</summary>
    public const double ZoomStep = 1.25;

    /// <summary>Kantenlänge der kleinen Karte in Bildpunkten.</summary>
    public const int MinMiniSize = 140, MaxMiniSize = 480, MiniSizeStep = 20, StartMiniSize = 220;

    /// <summary>Größe des großen Kartenfensters in Prozent des Bildschirms.</summary>
    public const int MinWindow = 40, MaxWindow = 100, WindowStep = 10, StartWindow = 80;

    public static double ClampZoom(double zoom) => System.Math.Clamp(zoom, MinZoom, MaxZoom);
    public static double ClampMiniZoom(double zoom) => System.Math.Clamp(zoom, MinMiniZoom, MaxMiniZoom);
    public static int ClampMiniSize(int size) => System.Math.Clamp(size, MinMiniSize, MaxMiniSize);
    public static int ClampWindow(int percent) => System.Math.Clamp(percent, MinWindow, MaxWindow);
}

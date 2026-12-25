using Godot;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Ausschnitt einer Karte: welcher Ort der Welt in der Mitte liegt, wie viele Bildpunkte ein Block hat und wie groß das Feld ist. Norden (−Z)
/// ist oben. Große und kleine Karte rechnen damit, ebenso alles, was darauf gezeichnet oder angeklickt wird.
/// </summary>
public readonly record struct MapView(double CenterX, double CenterZ, double Scale, Vector2 Size)
{
    public Vector2 ToScreen(double x, double z) => new((float)((x - CenterX) * Scale + Size.X / 2), (float)((z - CenterZ) * Scale + Size.Y / 2));

    public (double X, double Z) ToWorld(Vector2 at) => ((at.X - Size.X / 2) / Scale + CenterX, (at.Y - Size.Y / 2) / Scale + CenterZ);
}

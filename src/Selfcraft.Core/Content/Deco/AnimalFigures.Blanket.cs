using System.Collections.Concurrent;
using System.Numerics;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Riding;
using Selfcraft.Core.Entities;

namespace Selfcraft.Core.Figures;

// Die Satteldecke am Reittier (Paket Deco): liegt unter dem Sattel, reicht weiter als dessen eigenes Kissen und hängt tiefer.
public static partial class AnimalFigures
{
    private static readonly ConcurrentDictionary<(EntityKind Kind, byte Variant, byte Code), Figure?> Blankets = new();

    public static Figure? BlanketFor(EntityKind kind, byte variant, byte code) =>
        Blankets.GetOrAdd((kind, variant, code), k => DecoBlankets.ByCode(k.Code) is { } look ? BlanketFigure(k.Kind, k.Variant, look) : null);

    private static Figure BlanketFigure(EntityKind kind, byte variant, Blanket look)
    {
        var (deer, b, top) = OnDeer(kind, variant);
        // nach vorn nur bis hinter die Schulter: Der Vorderlauf stünde sonst beim Gehen durch das Tuch
        const float Z = Mounts.SaddleZ + 0.015f, half = 0.215f, drop = 0.34f;
        var hull = Girth(deer, Z, 0.17f);
        bool fur = look.Look == BlanketLook.Hide;
        var (body, hem, trim) = (Cloth(look.Body, fur ? 0.3f : 0.12f), Cloth(look.Hem, fur ? 0.28f : 0.12f), Cloth(look.Trim, fur ? 0.3f : 0.1f));

        // Saum: ein Tuch in Saumfarbe, darauf etwas kleiner das Feld; so bleibt ringsum ein Rand stehen
        Drape(b, hull, Z, half, top - drop, 0.002f, 0.01f, hem);
        Drape(b, hull, Z, half - 0.024f, top - drop + 0.035f, 0.0045f, 0.01f, body);

        // Verzierung: je höher die Lage, desto weiter vorn liegt sie, damit nichts flimmert
        void Across(float at, float wide, Paint paint, float lift = 0.007f) => Drape(b, hull, Z + at, wide, top - drop + 0.035f, lift, 0.01f, paint);
        void Along(float height, float tall, Paint paint)
        {
            foreach (int s in (int[])[-1, 1])
                b.Box(Joint.Body, new((Flank(hull, height) + 0.012f) * s, height, Z), new(0.006f, tall, (half - 0.03f) * 2), paint);
        }
        void Diamonds(float height, float size, Paint paint)
        {
            foreach (int s in (int[])[-1, 1])
            foreach (float at in (float[])[-0.13f, -0.044f, 0.044f, 0.13f])
                b.Box(Joint.Body, new((Flank(hull, height) + 0.014f) * s, height, Z + at), new(0.006f, size, size), paint, pitch: 0.785f);
        }
        void Fringe(Paint paint, float tall)
        {
            float low = top - drop;
            foreach (int s in (int[])[-1, 1])
                for (int i = -4; i <= 4; i++)
                    b.Box(Joint.Body, new((Flank(hull, low) + 0.006f) * s, low - tall / 2 + 0.006f, Z + i * 0.046f), new(0.008f, tall + (i & 1) * 0.008f, 0.016f), paint);
        }

        switch (look.Look)
        {
            case BlanketLook.Hide:
                Fringe(hem, 0.04f);
                foreach (float at in (float[])[-0.095f, 0.08f]) Across(at, 0.032f, trim); // hellere Stellen im Fell
                break;
            case BlanketLook.Plain:
                Across(-half + 0.05f, 0.006f, trim);
                Across(half - 0.05f, 0.006f, trim);
                break;
            case BlanketLook.Banded:
                Along(top - 0.2f, 0.07f, trim);
                Along(top - 0.265f, 0.014f, trim);
                break;
            case BlanketLook.Plaid:
                foreach (float at in (float[])[-0.12f, 0, 0.12f]) Across(at, 0.013f, trim);
                Along(top - 0.17f, 0.022f, trim);
                Along(top - 0.26f, 0.022f, trim);
                break;
            case BlanketLook.Embroidered:
                Along(top - 0.29f, 0.016f, trim);
                Diamonds(top - 0.235f, 0.034f, trim);
                Across(half - 0.045f, 0.008f, trim);
                Across(-half + 0.045f, 0.008f, trim);
                break;
            case > BlanketLook.Fringed: // Content/Homeware
                MoreBlanket(b, hull, look, top, half, drop, body, hem, trim, Across, Along);
                break;
            default:
                Along(top - 0.2f, 0.022f, hem);
                Along(top - 0.245f, 0.03f, trim);
                Along(top - 0.29f, 0.014f, hem);
                Fringe(trim, 0.045f);
                break;
        }
        return b.Build(deer.Gait, deer.Scale);
    }
}

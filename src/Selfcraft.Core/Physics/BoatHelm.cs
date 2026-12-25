using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Physics;

/// <summary>
/// Was der Spieler am Steuer drückt: <paramref name="Forward"/> und <paramref name="Turn"/> (rechts positiv) von −1 bis 1,
/// <paramref name="Hard"/>: kräftig rudern. <paramref name="Paddle"/>: Er hat ein Paddel in Haupt- oder Nebenhand.
/// </summary>
public readonly record struct HelmWish(double Forward, double Turn, bool Hard = false, bool Paddle = false);

/// <summary>Macht aus den Tasten des Fahrers den Antrieb des Boots. Dieselben Grenzen gelten beim Server. Zahlen vorläufig.</summary>
public static class BoatHelm
{
    /// <summary>Kräftig rudern: so viel mehr Schub, und so viel schneller kommen die Züge.</summary>
    public const double HardPush = 1.35, HardPace = 1.2;

    /// <summary>Ein Segelboot von Hand bewegen (gerefft oder bei Flaute): dieser Anteil vom Schub.</summary>
    public const double SailHand = 0.16;

    /// <summary>Schneller als dieses Vielfache des Reisetempos fährt kein Boot, auch nicht mit Sturm oder kräftigen Zügen. Der Server gibt noch <see cref="Slack"/> dazu.</summary>
    public const double TopShare = 1.3, Slack = 1.15;

    /// <summary>Hat, wer Haupt- und Nebenhand so gefüllt hat, ein Paddel?</summary>
    public static bool HasPaddle(ItemStack main, ItemStack off) => main.Id == ItemIds.Paddle || off.Id == ItemIds.Paddle;

    /// <summary>
    /// Antrieb für diesen Augenblick. <paramref name="engine"/>: was Kessel oder Akku hergeben (0 bis 1), <paramref name="load"/>: Fang im
    /// Schleppnetz (0 bis 1).
    /// </summary>
    public static BoatInput Input(BoatDef def, BoatFlags flags, double yaw, in HelmWish wish, in Wind wind, double engine = 1, double load = 0) =>
        Drive(def, flags, yaw, wish, wind, engine) with { Drag = def.Trawls ? BoatNet.Drag(flags, load) : 0 };

    private static BoatInput Drive(BoatDef def, BoatFlags flags, double yaw, in HelmWish wish, in Wind wind, double engine)
    {
        switch (def.Drive)
        {
            case BoatDrive.Paddle when !wish.Paddle:
                return new BoatInput(0, 0, 0); // ohne Paddel treibt es nur
            case BoatDrive.Paddle or BoatDrive.Oars:
                return wish.Hard ? new BoatInput(wish.Forward, wish.Turn, HardPush, HardPace) : new BoatInput(wish.Forward, wish.Turn);
            case BoatDrive.Sail:
            {
                double hand = wish.Hard ? SailHand * HardPush : SailHand;
                if ((flags & BoatFlags.Sail) == 0) return new BoatInput(wish.Forward, wish.Turn, hand);
                // Mit gesetztem Segel zieht der Wind, ohne dass man etwas drückt; rückwärts lässt die Schot los und bremst von Hand
                if (wish.Forward < 0) return new BoatInput(wish.Forward, wish.Turn, hand);
                double push = Winds.SailPush(wind.From(yaw), wind.Strength);
                if (wind.Strength <= Winds.Calm && wish.Forward > 0) push = hand;
                return new BoatInput(1, wish.Turn, System.Math.Max(push, 0.005));
            }
            default:
                return new BoatInput(wish.Forward, wish.Turn, System.Math.Max(engine, BoatEngine.PolePower(def, wish.Hard))); // ohne Dampf und Strom mit der Stange
        }
    }

    /// <summary>Höchstes Tempo dieses Boots (ohne die Reserve des Servers).</summary>
    public static double TopSpeed(BoatDef def) => def.Speed * TopShare;
}

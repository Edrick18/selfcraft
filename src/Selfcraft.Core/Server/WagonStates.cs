using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Ein Fahrzeug der Lorenbahn auf dem Server (an <see cref="ServerEntity.Wagon"/>). Den Inhalt trägt <see cref="ServerEntity.Loot"/>.</summary>
internal sealed class WagonRide(RailCar car)
{
    /// <summary>Wo es steht und wie es fährt (<see cref="Railway"/>).</summary>
    public RailCar Car { get; } = car;
    public WagonDef Def => Car.Def;

    /// <summary>Neigung (die Richtung steht am Ding selbst), positiv nach vorn ansteigend.</summary>
    public double Pitch { get; set; }

    /// <summary>Spieler darin, 0 ist frei; wann er zuletzt Vor oder Zurück gedrückt hielt.</summary>
    public int Rider { get; set; }
    public long WishedAt { get; set; } = -1000;

    /// <summary>Wohin die Lok zuletzt fuhr: Dorthin legt sich der Fahrhebel wieder um.</summary>
    public int LastLever { get; set; } = 1;

    // Lore: wie voll und wovon am meisten
    public double Fill { get; set; }
    public ushort Cargo { get; set; }

    // Kessel (GameServer.Wagons.Loco.cs)
    public bool Lit { get; set; }
    public double BurnLeft { get; set; }
    public double BurnTotal { get; set; }
    public double Embers { get; set; }
    public double Pressure { get; set; }
    public double Water { get; set; }
    public (int Player, double Time)? Kindling { get; set; }

    /// <summary>Zuletzt verschickt: Zustand, und Lage und Tempo mit dem Takt dazu.</summary>
    public WagonStateMsg? StateSent { get; set; }
    public (Vec3d At, double Along, double Speed, long Tick)? MoveSent { get; set; }
}
